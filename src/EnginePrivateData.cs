using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
namespace AfterDarkClassic {
 // Some original Borland DLLs and .ad modules mark writable DATA as shared.
 // Receive loader events before DllMain, restore pristine relocated DATA on
 // copy-on-write pages, then let each process initialize its own module state.
 // Installed files and Windows settings are never changed.
 static class EnginePrivateData {
  [StructLayout(LayoutKind.Sequential)] struct DebugEvent {public uint Code,ProcessId,ThreadId;[MarshalAs(UnmanagedType.ByValArray,SizeConst=84)]public byte[] Data;}
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool WaitForDebugEvent(out DebugEvent data,uint timeout);
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool ContinueDebugEvent(uint process,uint thread,uint status);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern uint GetFinalPathNameByHandle(IntPtr file,StringBuilder path,uint length,uint flags);
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool VirtualProtectEx(IntPtr process,IntPtr address,UIntPtr size,uint protection,out uint old);
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool WriteProcessMemory(IntPtr process,IntPtr address,byte[] bytes,UIntPtr length,out UIntPtr written);
  [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
  [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr process,uint exitCode);
  internal static void Run(Process process,string engine) {
   IntPtr handle;
   try{handle=process.Handle;}catch{return;}
   string root=Path.GetFullPath(Path.GetDirectoryName(engine))+Path.DirectorySeparatorChar;
   try {
    for(;;) {
     DebugEvent e;
     if(!WaitForDebugEvent(out e,1000)){if(Marshal.GetLastWin32Error()==121)continue;throw new Win32Exception(Marshal.GetLastWin32Error());}
     uint status=0x10002;bool exit=e.Code==5;
     try {
      if(e.Code==3) { // CREATE_PROCESS_DEBUG_EVENT
       try{Privatize(handle,engine,BitConverter.ToUInt32(e.Data,12));}finally{CloseFile(e.Data);}
      }else if(e.Code==6) { // LOAD_DLL_DEBUG_EVENT
       try {
        IntPtr file=new IntPtr(BitConverter.ToInt32(e.Data,0));
        if(file!=IntPtr.Zero) {
         var name=new StringBuilder(32768);uint n=GetFinalPathNameByHandle(file,name,(uint)name.Capacity,0);
         if(n==0||n>=name.Capacity)throw new Win32Exception(Marshal.GetLastWin32Error());
         string path=name.ToString();if(path.StartsWith(@"\\?\"))path=path.Substring(4);
         if(Path.GetFullPath(path).StartsWith(root,StringComparison.OrdinalIgnoreCase))Privatize(handle,path,BitConverter.ToUInt32(e.Data,4),true);
        }
       }finally{CloseFile(e.Data);}
      }else if(e.Code==1) { // Normal exceptions retain native handling; only loader breakpoints are consumed.
       uint code=BitConverter.ToUInt32(e.Data,0);status=code==0x80000003?0x10002u:0x80010001u;
      }
     }finally{ContinueDebugEvent(e.ProcessId,e.ThreadId,status);}
     if(exit)break;
    }
   }catch(Exception ex){MonitorDiagnostics.Log("Native loader isolation failure: "+ex);TerminateProcess(handle,0xE0000001);}
  }
  static void CloseFile(byte[] data){IntPtr file=new IntPtr(BitConverter.ToInt32(data,0));if(file!=IntPtr.Zero&&file!=new IntPtr(-1))CloseHandle(file);}
  internal static void Privatize(IntPtr process,string file,uint imageBase,bool beforeRelocations=false) {
   byte[] image=File.ReadAllBytes(file);if(image.Length<64||image[0]!=77||image[1]!=90)return;
   int pe=BitConverter.ToInt32(image,60);if(pe<0||pe+24>image.Length||BitConverter.ToUInt32(image,pe)!=0x4550)return;
   int optional=pe+24;if(BitConverter.ToUInt16(image,optional)!=0x10b)throw new IOException("Only x86 native modules are supported.");
   int count=BitConverter.ToUInt16(image,pe+6),sections=optional+BitConverter.ToUInt16(image,pe+20);
   uint preferred=BitConverter.ToUInt32(image,optional+28);uint delta=beforeRelocations?0:unchecked(imageBase-preferred);
   for(int i=0;i<count;i++) {
    int entry=sections+40*i;uint flags=BitConverter.ToUInt32(image,entry+36);
    if((flags&0x90000000)!=0x90000000)continue; // writable + shared only
    int virtualSize=checked((int)BitConverter.ToUInt32(image,entry+8)),rawSize=checked((int)BitConverter.ToUInt32(image,entry+16)),raw=checked((int)BitConverter.ToUInt32(image,entry+20));uint rva=BitConverter.ToUInt32(image,entry+12);
    int size=Math.Max(virtualSize,rawSize);if(size==0)continue;var pristine=new byte[size];Array.Copy(image,raw,pristine,0,rawSize);
    // Reconstruct HIGHLOW relocations in this DATA section from disk, because an
    // already-mapped shared section may contain another process's live pointers.
    uint reloc=BitConverter.ToUInt32(image,optional+136),relocSize=BitConverter.ToUInt32(image,optional+140);
    if(delta!=0&&relocSize==0)throw new IOException("Native DATA requires unavailable relocations.");
    if(relocSize!=0) {
     int cursor=FileOffset(image,sections,count,reloc),end=checked(cursor+(int)relocSize);
     while(cursor+8<=end) {
      uint page=BitConverter.ToUInt32(image,cursor);int block=checked((int)BitConverter.ToUInt32(image,cursor+4));if(block<8||cursor+block>end)throw new IOException("Invalid native relocation block.");
      for(int offset=cursor+8;offset<cursor+block;offset+=2) {
       ushort fix=BitConverter.ToUInt16(image,offset);uint target=page+(uint)(fix&4095);if(target<rva||target>=rva+size||fix>>12==0)continue;
       if(fix>>12!=3||target+4>rva+size)throw new IOException("Unsupported shared DATA relocation.");
       int index=(int)(target-rva);byte[] value=BitConverter.GetBytes(unchecked(BitConverter.ToUInt32(pristine,index)+delta));Array.Copy(value,0,pristine,index,4);
      }
      cursor+=block;
     }
    }
    var location=new IntPtr((long)imageBase+rva);uint old;
    if(!VirtualProtectEx(process,location,(UIntPtr)size,8,out old))throw new Win32Exception(Marshal.GetLastWin32Error());
    try{UIntPtr written;if(!WriteProcessMemory(process,location,pristine,(UIntPtr)size,out written)||written.ToUInt32()!=size)throw new Win32Exception(Marshal.GetLastWin32Error());}
    finally{uint ignored;VirtualProtectEx(process,location,(UIntPtr)size,old,out ignored);}
    MonitorDiagnostics.Log("Private native DATA: "+file+" RVA=0x"+rva.ToString("X")+" bytes="+size);
   }
  }
  static int FileOffset(byte[] image,int sections,int count,uint rva){for(int i=0;i<count;i++){int p=sections+40*i;uint start=BitConverter.ToUInt32(image,p+12),size=BitConverter.ToUInt32(image,p+16);if(rva>=start&&rva<start+size)return checked((int)(rva-start+BitConverter.ToUInt32(image,p+20)));}throw new IOException("Invalid native RVA.");}
 }
}
