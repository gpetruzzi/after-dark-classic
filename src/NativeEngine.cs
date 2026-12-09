using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
namespace AfterDarkClassic {
 // Launch the installed image and its installed DLLs, preserving all path-based
 // configuration lookup. Only two synchronization names in private process memory
 // change, before any of the engine's startup code runs. Disk files stay untouched.
 static class NativeEngineLauncher {
  const string SupportedHash="aa4935076a0694cf0207296a694a54916934fa40fb4b48bc0ffbe10ba04609ac";
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Startup {
   public int Size;public string Reserved,Desktop,Title;public uint X,Y,Width,Height,CharsX,CharsY,Fill,Flags;public ushort Show,ReservedSize;public IntPtr ReservedData,Input,Output,Error;
  }
  [StructLayout(LayoutKind.Sequential)] struct ProcessInfo {public IntPtr Process,Thread;public uint ProcessId,ThreadId;}
  [StructLayout(LayoutKind.Sequential)] struct BasicInfo {public IntPtr Reserved1,Peb,Reserved2,Reserved3,ProcessId,Reserved4;}
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcess(string application,StringBuilder command,IntPtr processAttributes,IntPtr threadAttributes,bool inherit,uint flags,IntPtr environment,string directory,ref Startup startup,out ProcessInfo info);
  [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr process,int kind,ref BasicInfo data,int size,out int returned);
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool ReadProcessMemory(IntPtr process,IntPtr address,byte[] data,UIntPtr count,out UIntPtr read);
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool WriteProcessMemory(IntPtr process,IntPtr address,byte[] data,UIntPtr count,out UIntPtr written);
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool VirtualProtectEx(IntPtr process,IntPtr address,UIntPtr size,uint protection,out uint old);
  [DllImport("kernel32.dll",SetLastError=true)] static extern uint ResumeThread(IntPtr thread);
  [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr process,uint code);
  [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
  internal static Process Start(string file,IntPtr parent,EngineJob job,bool privateData=false,string moduleFolder=null) {
   if(!privateData)return StartCore(file,parent,job,false,moduleFolder);
   Process result=null;Exception error=null;
   using(var ready=new ManualResetEvent(false)) {
    var thread=new Thread(()=>{
     try{result=StartCore(file,parent,job,true,moduleFolder);}catch(Exception ex){error=ex;}finally{ready.Set();}
     if(result!=null)EnginePrivateData.Run(result,file);
    });thread.IsBackground=true;thread.Name="After Dark native loader";thread.Start();ready.WaitOne();
   }
   if(error!=null)throw new IOException("Could not start the isolated engine loader.",error);
   return result;
  }
  static Process StartCore(string file,IntPtr parent,EngineJob job,bool debug,string moduleFolder) {
   byte[] image=File.ReadAllBytes(file);
   using(var sha=SHA256.Create())if(BitConverter.ToString(sha.ComputeHash(image)).Replace("-","").ToLowerInvariant()!=SupportedHash)throw new IOException("The installed After Dark engine is not supported by this multi-monitor host.");
   var start=new Startup();start.Size=Marshal.SizeOf(start);ProcessInfo info;
   if(!CreateProcess(file,new StringBuilder(Paths.Quote(file)+" /p "+parent.ToInt64()),IntPtr.Zero,IntPtr.Zero,false,debug?6u:4u,IntPtr.Zero,Path.GetDirectoryName(file),ref start,out info))throw new Win32Exception(Marshal.GetLastWin32Error());
   Process result=null;
   try {
    result=Process.GetProcessById((int)info.ProcessId);job.Add(result);
    if(IntPtr.Size!=4)throw new IOException("The native engine launcher must run as x86.");
    var basic=new BasicInfo();int returned;
    if(NtQueryInformationProcess(info.Process,0,ref basic,Marshal.SizeOf(basic),out returned)!=0)throw new IOException("Could not locate the native engine image.");
    byte[] address=new byte[4];UIntPtr read;
    if(!ReadProcessMemory(info.Process,IntPtr.Add(basic.Peb,8),address,(UIntPtr)4,out read)||read.ToUInt32()!=4)throw new Win32Exception(Marshal.GetLastWin32Error());
    long imageBase=BitConverter.ToUInt32(address,0);string token=Guid.NewGuid().ToString("N");
    Rename(info.Process,image,imageBase,"After Dark Runner Thread",token);
    Rename(info.Process,image,imageBase,"ADModuleLoaded",token);
    if(moduleFolder!=null) {
     if(moduleFolder.Length!=7||!System.Text.RegularExpressions.Regex.IsMatch(moduleFolder,"^M[0-9a-f]{6}$"))throw new ArgumentException("Invalid private module folder.");
     Rename(info.Process,image,imageBase,Paths.Legacy+@"\Folders",Paths.Legacy+"\\"+moduleFolder);
     MonitorDiagnostics.Log("Private module selection key: "+moduleFolder);
    }
    if(ResumeThread(info.Thread)==uint.MaxValue)throw new Win32Exception(Marshal.GetLastWin32Error());
    MonitorDiagnostics.Log("Isolated installed engine in memory; original path preserved: "+file);
    return result;
   }catch{TerminateProcess(info.Process,1);if(result!=null){try{result.WaitForExit(1500);}catch{}result.Dispose();}throw;}
   finally{CloseHandle(info.Thread);CloseHandle(info.Process);}
  }
  static void Rename(IntPtr process,byte[] image,long imageBase,string name,string token) {
   byte[] marker=Encoding.ASCII.GetBytes(name+"\0");int found=-1;
   for(int i=0;i<=image.Length-marker.Length;i++){int j=0;while(j<marker.Length&&image[i+j]==marker[j])j++;if(j==marker.Length){if(found>=0)throw new IOException("Ambiguous native synchronization name.");found=i;}}
   if(found<0)throw new IOException("Missing native synchronization name.");
   int pe=BitConverter.ToInt32(image,60),optional=pe+24,sections=optional+BitConverter.ToUInt16(image,pe+20);long rva=-1;
   for(int i=0;i<BitConverter.ToUInt16(image,pe+6);i++){int entry=sections+40*i;uint raw=BitConverter.ToUInt32(image,entry+20),size=BitConverter.ToUInt32(image,entry+16);if(found>=raw&&found+marker.Length<=raw+size)rva=found-raw+BitConverter.ToUInt32(image,entry+12);}
   if(rva<0)throw new IOException("Invalid native synchronization location.");
   var location=new IntPtr(imageBase+rva);byte[] original=new byte[marker.Length];UIntPtr count;
   if(!ReadProcessMemory(process,location,original,(UIntPtr)original.Length,out count)||count.ToUInt32()!=original.Length)throw new Win32Exception(Marshal.GetLastWin32Error());
   for(int i=0;i<marker.Length;i++)if(original[i]!=marker[i])throw new IOException("Unexpected native image data.");
   byte[] replacement=Encoding.ASCII.GetBytes(token.Substring(0,name.Length));uint protection;
   if(!VirtualProtectEx(process,location,(UIntPtr)replacement.Length,8,out protection))throw new Win32Exception(Marshal.GetLastWin32Error());
   try{if(!WriteProcessMemory(process,location,replacement,(UIntPtr)replacement.Length,out count)||count.ToUInt32()!=replacement.Length)throw new Win32Exception(Marshal.GetLastWin32Error());}
   finally{uint ignored;VirtualProtectEx(process,location,(UIntPtr)replacement.Length,protection,out ignored);}
  }
 }
}
