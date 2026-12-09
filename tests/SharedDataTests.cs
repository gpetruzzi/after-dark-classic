using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Text;
using System.Collections.Generic;
namespace AfterDarkClassic {
 class SharedDataTests {
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadLibrary(string file);
  [DllImport("kernel32.dll",CharSet=CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr module,string name);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint ReadValue();
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void WriteValue(uint value);
  static string root=AppDomain.CurrentDomain.BaseDirectory;
  static List<Thread> threads=new List<Thread>();
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Startup {public int Size;public string Reserved,Desktop,Title;public uint X,Y,Width,Height,CharsX,CharsY,Fill,Flags;public ushort Show,ReservedSize;public IntPtr ReservedData,Input,Output,Error;}
  [StructLayout(LayoutKind.Sequential)] struct Info {public IntPtr Process,Thread;public uint ProcessId,ThreadId;}
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcess(string file,StringBuilder command,IntPtr a,IntPtr b,bool inherit,uint flags,IntPtr environment,string directory,ref Startup startup,out Info info);
  [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
  static Process Launch(string token,bool debug) {
   string exe=typeof(SharedDataTests).Assembly.Location;if(!debug)return Process.Start(new ProcessStartInfo(exe,token){UseShellExecute=false});
   Process child=null;Exception error=null;using(var ready=new ManualResetEvent(false)) {
    var thread=new Thread(()=>{try{var startup=new Startup();startup.Size=Marshal.SizeOf(startup);Info info;if(!CreateProcess(exe,new StringBuilder(Paths.Quote(exe)+" "+token+" debug"),IntPtr.Zero,IntPtr.Zero,false,2,IntPtr.Zero,root,ref startup,out info))throw new Exception("Debug fixture CreateProcess failed");child=Process.GetProcessById((int)info.ProcessId);CloseHandle(info.Thread);CloseHandle(info.Process);}catch(Exception ex){error=ex;}finally{ready.Set();}if(child!=null)EnginePrivateData.Run(child,exe);});thread.IsBackground=true;threads.Add(thread);thread.Start();ready.WaitOne();
   }if(error!=null)throw error;return child;
  }
  static void Check(bool value,string message){if(!value)throw new Exception(message);}
  static int Main(string[] args) {
   try {
    if(args.Length>0) {
     IntPtr reserve=LoadLibrary(Path.Combine(root,"ReserveFixture.dll"));Check(reserve!=IntPtr.Zero,"Reserve fixture did not load");
     string path=Path.Combine(root,"SharedFixture.dll");IntPtr module=LoadLibrary(path);Check(module!=IntPtr.Zero,"Shared fixture did not load: "+Marshal.GetLastWin32Error());
     Check(module!=new IntPtr(0x10000000),"Relocation fixture stayed at preferred address");
     if(args.Length<2)EnginePrivateData.Privatize(Process.GetCurrentProcess().Handle,path,unchecked((uint)module.ToInt32()));
     var read=(ReadValue)Marshal.GetDelegateForFunctionPointer(GetProcAddress(module,"Get"),typeof(ReadValue));
     var write=(WriteValue)Marshal.GetDelegateForFunctionPointer(GetProcAddress(module,"Set"),typeof(WriteValue));
     Check(read()==7,"Private DATA did not start with pristine relocated values");uint value=uint.Parse(args[0]);write(value);
     File.WriteAllText(Path.Combine(root,"ready-"+value),"ready");Thread.Sleep(2200);
     Check(read()==value,"Another process overwrote private DATA");return 0;
    }
    foreach(bool debug in new[]{false,true}) {
    foreach(string marker in new[]{"ready-111","ready-222"})if(File.Exists(Path.Combine(root,marker)))File.Delete(Path.Combine(root,marker));
    using(var first=Launch("111",debug)) {
     var watch=Stopwatch.StartNew();while(!File.Exists(Path.Combine(root,"ready-111"))&&watch.ElapsedMilliseconds<5000)Thread.Sleep(20);
     Check(File.Exists(Path.Combine(root,"ready-111")),"First fixture did not initialize");
     using(var second=Launch("222",debug)) {
      Check(first.WaitForExit(7000)&&second.WaitForExit(7000),"Fixture timed out");Check(first.ExitCode==0&&second.ExitCode==0,"Private shared-DATA isolation failed");
     }
    }
    foreach(var thread in threads)Check(thread.Join(3000),"Native loader thread did not exit");threads.Clear();
    Console.WriteLine("PASS: "+(debug?"loader-event isolation before DLL initialization":"direct private DATA reconstruction"));
    }
    Console.WriteLine("PASS: two processes retained different DATA values; pristine initialization and relocated DATA pointers verified.");return 0;
   }catch(Exception ex){Console.WriteLine(ex);return 1;}
  }
 }
}
