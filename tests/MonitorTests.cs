using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Text;
using Microsoft.Win32;
namespace AfterDarkClassic {
 class MonitorTests {
  [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr handle,uint kind);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr handle,out Rect rect);
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr handle,IntPtr dc,uint flags);
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool ReadProcessMemory(IntPtr process,IntPtr address,byte[] bytes,UIntPtr size,out UIntPtr read);
  static string ReadFolderPath(Process process,string engine) {
   byte[] image=File.ReadAllBytes(engine),needle=Encoding.ASCII.GetBytes(Paths.Legacy+@"\Folders"+"\0");int found=-1;
   for(int i=0;i<=image.Length-needle.Length;i++){int j=0;while(j<needle.Length&&image[i+j]==needle[j])j++;if(j==needle.Length){Check(found==-1,"Duplicate folder-path marker");found=i;}}
   Check(found>=0,"Folder-path marker missing");int pe=BitConverter.ToInt32(image,60),sections=pe+24+BitConverter.ToUInt16(image,pe+20),rva=-1;
   for(int i=0;i<BitConverter.ToUInt16(image,pe+6);i++){int p=sections+40*i;int raw=BitConverter.ToInt32(image,p+20),size=BitConverter.ToInt32(image,p+16);if(found>=raw&&found<raw+size)rva=found-raw+BitConverter.ToInt32(image,p+12);}
   Check(rva>=0,"Folder-path RVA missing");byte[] data=new byte[needle.Length];UIntPtr read;
   Check(ReadProcessMemory(process.Handle,IntPtr.Add(process.MainModule.BaseAddress,rva),data,(UIntPtr)data.Length,out read)&&read.ToUInt32()==data.Length,"Could not inspect native selection path");
   return Encoding.ASCII.GetString(data).TrimEnd('\0');
  }
  [StructLayout(LayoutKind.Sequential)] struct Rect {public int Left,Top,Right,Bottom;public override string ToString(){return Left+","+Top+","+Right+","+Bottom;}}
  static string root=AppDomain.CurrentDomain.BaseDirectory;
  static Rectangle[] layout={new Rectangle(25,25,240,170),new Rectangle(290,25,280,190)};
  static void Check(bool value,string message){if(!value)throw new Exception(message);}
  static Bitmap Capture(Form window) {
   var image=new Bitmap(window.Width,window.Height);
   using(var g=Graphics.FromImage(image)){IntPtr dc=g.GetHdc();try{Check(PrintWindow(window.Handle,dc,2),"Native window capture failed");}finally{g.ReleaseHdc(dc);}}
   return image;
  }
  static string Fingerprint(Bitmap image) {
   using(var data=new MemoryStream())using(var sha=System.Security.Cryptography.SHA256.Create()){image.Save(data,System.Drawing.Imaging.ImageFormat.Png);return Convert.ToBase64String(sha.ComputeHash(data.ToArray()));}
  }
  static void NotBlack(Bitmap image) {
   int colored=0;for(int y=0;y<image.Height;y+=4)for(int x=0;x<image.Width;x+=4)if((image.GetPixel(x,y).ToArgb()&0xffffff)!=0)colored++;
   Check(colored>20,"A native engine window remained black");
  }
  static void Pump(int milliseconds){var watch=Stopwatch.StartNew();while(watch.ElapsedMilliseconds<milliseconds){Application.DoEvents();Thread.Sleep(15);}}
  static void Gone(int[] ids){foreach(int id in ids){try{using(var p=Process.GetProcessById(id)){Check(p.WaitForExit(3000),"Orphan engine: "+id);}}catch(ArgumentException){}}}
  static void Ready(MonitorSession session) {
   var watch=Stopwatch.StartNew();
   while(watch.ElapsedMilliseconds<8000&&!session.Stopped&&session.Windows.Any(w=>GetWindow(w.Handle,5)==IntPtr.Zero))Pump(30);
   Check(!session.Stopped,"Session stopped: "+session.Failure);
   Check(session.Windows.All(w=>GetWindow(w.Handle,5)!=IntPtr.Zero),"Missing embedded child window");
  }
  [STAThread] static int Main(string[] args) {
   try {
    string fake=Path.Combine(root,"FakeEngine.exe");
    if(args.Length>0&&args[0]=="/native-diagnose") {
     using(var key=Registry.LocalMachine.OpenSubKey(Paths.Machine)) {
      string native=Path.Combine(Convert.ToString(key.GetValue("Path")),"After Dark Engine.scr");
      using(var s=new MonitorSession(native,args.Length>1?layout:Screen.AllScreens.Select(x=>x.Bounds).ToArray(),false,()=>1,true)) {
       s.IsolateNativeEngine=true;s.PrivateNativeData=true;
       s.Start();Ready(s);Pump(2500);var lines=new System.Collections.Generic.List<string>();
       for(int i=0;i<s.Windows.Count;i++) {
        var w=s.Windows[i];Rect r;IntPtr child=GetWindow(w.Handle,5);GetWindowRect(child,out r);lines.Add("Host "+i+" "+w.Bounds+" child "+r);
        using(var image=new Bitmap(w.Width,w.Height))using(var g=Graphics.FromImage(image)){IntPtr dc=g.GetHdc();try{PrintWindow(w.Handle,dc,2);}finally{g.ReleaseHdc(dc);}image.Save(Path.Combine(root,"native-monitor-"+i+".png"));}
       }
       File.WriteAllLines(Path.Combine(root,"native-diagnose.txt"),lines);s.Stop();
      }
     }return 0;
    }
    if(args.Length>0&&args[0]=="/p"){Thread.Sleep(30000);return 0;}
    if(args.Length>0&&args[0]=="/owner") {
     using(var s=new MonitorSession(fake,layout,false,()=>1,false)){s.Start();File.WriteAllLines(Path.Combine(root,"owner-pids.tmp"),s.Engines.Select(p=>p.Id.ToString()).ToArray());File.Move(Path.Combine(root,"owner-pids.tmp"),Path.Combine(root,"owner-pids.txt"));Application.Run(s);}return 0;
    }
    var report=new System.Collections.Generic.List<string>();uint input=1;
    var catalog=new System.Collections.Generic.List<Module>{new Module{Name="Flying Toasters!"},new Module{Name="Bad Dog!"}};
    var assigned=new System.Collections.Generic.Dictionary<string,string>{{"DISPLAY-A","Bad Dog!"},{"DISPLAY-B","Flying Toasters!"}};
    Check(MonitorModules.Resolve(catalog,"DISPLAY-A","Flying Toasters!",d=>assigned[d]).Name=="Bad Dog!","Display A assignment ignored");
    Check(MonitorModules.Resolve(catalog,"DISPLAY-B","Bad Dog!",d=>assigned[d]).Name=="Flying Toasters!","Display B assignment ignored");
    Check(MonitorModules.Resolve(catalog,"DISPLAY-C","Bad Dog!",d=>"removed module").Name=="Bad Dog!","Missing module fallback failed");
    report.Add("PASS: distinct choices follow display identifiers, not primary/order position; missing assignments use the current available module.");
    var arrangement=new[]{new Rectangle(-320,0,320,240),new Rectangle(0,0,320,200),new Rectangle(0,-300,160,300)};
    var spanning=DisplayLayout.Create(arrangement,arrangement[1],2);
    Check(spanning.Length==1&&spanning[0]==new Rectangle(-320,-300,640,540),"Span did not cover the full virtual desktop");
    Check(DisplayLayout.Create(arrangement,arrangement[1],0)[0]==arrangement[1],"Primary-display layout changed");
    Check(DisplayLayout.Create(arrangement,arrangement[1],1).Length==3,"Independent mode lost displays");
    Check(DisplayLayout.Create(arrangement,arrangement[1],3).Length==3,"Assigned mode lost displays");
    using(var s=new MonitorSession(fake,spanning,false,()=>input,false)) {
     s.Start();Ready(s);Check(s.Engines.Count==1&&s.Windows.Count==1,"Spanning mode created more than one engine");
     Check(s.Windows[0].Bounds==spanning[0],"Spanning host bounds changed");int[] ids=s.Engines.Select(p=>p.Id).ToArray();Pump(500);input++;Pump(250);Check(s.Stopped,"Spanning session did not exit on input");Gone(ids);
    }
    report.Add("PASS: one engine and one host for a spanning desktop, negative coordinates, portrait placement, exact union bounds and input cleanup.");
    using(var s=new MonitorSession(fake,layout,false,()=>input,false)) {
     s.Start();Ready(s);Check(s.Engines.Count==2,"Expected two engines");Check(s.Windows.Select(w=>w.Handle).Distinct().Count()==2,"Distinct parent windows required");
     for(int i=0;i<layout.Length;i++)Check(s.Windows[i].Bounds==layout[i],"Incorrect monitor bounds");
     int[] ids=s.Engines.Select(p=>p.Id).ToArray();Pump(500);input++;Pump(250);Check(s.Stopped,"Input did not close session");Check(s.Failure==null,"Input reported an engine error");Gone(ids);
    }
    report.Add("PASS: distinct embedded engine per display, exact bounds, shared input closes both, no orphan processes.");
    var mixed=new[]{new Rectangle(-320,0,320,240),new Rectangle(0,-300,160,300),new Rectangle(0,0,320,200)};
    using(var s=new MonitorSession(fake,mixed,false,()=>1,false)) {
     s.Start();Ready(s);for(int i=0;i<mixed.Length;i++)Check(s.Windows[i].Bounds==mixed[i],"Negative or portrait monitor bounds changed");
     int[] ids=s.Engines.Select(p=>p.Id).ToArray();s.Stop();Gone(ids);
    }
    report.Add("PASS: three independent displays, negative desktop coordinates, portrait layout and unequal resolutions.");
    using(var s=new MonitorSession(fake,layout,false,()=>1,false)) {
     s.Start();Ready(s);int[] ids=s.Engines.Select(p=>p.Id).ToArray();s.Engines[0].Kill();Pump(300);Check(s.Stopped&&s.Failure!=null,"Engine failure did not close all displays");Gone(ids);
    }
    report.Add("PASS: one failed native process closes all hosts and remaining engines.");
    using(var s=new MonitorSession(Application.ExecutablePath,new[]{layout[0]},false,()=>1,false)) {
     s.Start();int[] ids=s.Engines.Select(p=>p.Id).ToArray();var watch=Stopwatch.StartNew();
     while(!s.Stopped&&watch.ElapsedMilliseconds<14500)Pump(50);
     Check(s.Stopped&&s.Failure!=null,"An engine without a child window left a blank host open");Gone(ids);
    }
    report.Add("PASS: an engine that never creates a child window times out and closes the blank host.");
    using(var s=new MonitorSession(fake,new[]{layout[0],new Rectangle(0,0,0,1)},false,()=>1,false)) {
     try{s.Start();throw new Exception("Expected startup failure");}catch(ArgumentException){}
     Check(s.Stopped&&s.Windows.All(w=>w.IsDisposed),"Partial startup leaked windows");
    }
    report.Add("PASS: partial startup failure cleans existing windows.");
    string marker=Path.Combine(root,"owner-pids.txt");if(File.Exists(marker))File.Delete(marker);
    using(var owner=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"/owner"){UseShellExecute=false})) {
     var watch=Stopwatch.StartNew();while(!File.Exists(marker)&&watch.ElapsedMilliseconds<8000)Pump(30);
     Check(File.Exists(marker),"Crash test owner did not initialize");int[] ids=File.ReadAllLines(marker).Select(int.Parse).ToArray();owner.Kill();owner.WaitForExit(3000);Gone(ids);
    }
    report.Add("PASS: forcibly terminating the wrapper kills all child engines through a Windows job.");
    using(var key=Registry.LocalMachine.OpenSubKey(Paths.Machine)) {
     string installed=key==null?"":Convert.ToString(key.GetValue("Path",""));string native=Path.Combine(installed,"After Dark Engine.scr");
     if(!File.Exists(native))native=Path.GetFullPath(Path.Combine(root,@"..\..\package\After Dark Engine.scr"));
     if(File.Exists(native)) {
      object before=Paths.Read(Paths.Legacy,"AnimatedMiniPreview",null);
      string originalHash;using(var sha=System.Security.Cryptography.SHA256.Create())originalHash=Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(native)));

      using(var s=new MonitorSession(native,Screen.AllScreens.Select(x=>x.Bounds).ToArray(),false,()=>1,true)) {
       s.IsolateNativeEngine=true;s.PrivateNativeData=true;s.Start();Ready(s);Pump(1800);Check(!s.Stopped,"Native engine exited: "+s.Failure);int[] ids=s.Engines.Select(p=>p.Id).ToArray();
       foreach(var process in s.Engines)Check(string.Equals(Path.GetFullPath(process.MainModule.FileName),Path.GetFullPath(native),StringComparison.OrdinalIgnoreCase),"Engine was launched from a different path");
       var fingerprints=new string[s.Windows.Count];
       for(int i=0;i<s.Windows.Count;i++)using(var image=Capture(s.Windows[i])){NotBlack(image);fingerprints[i]=Fingerprint(image);image.Save(Path.Combine(root,"corrected-native-monitor-"+i+".png"));}
       Pump(1200);
       for(int i=0;i<s.Windows.Count;i++)using(var image=Capture(s.Windows[i])){NotBlack(image);Check(Fingerprint(image)!=fingerprints[i],"Native display "+i+" did not animate");}
       s.Stop();Gone(ids);Check(s.Failure==null,"Native cleanup failed: "+s.Failure);
      }
      using(var sha=System.Security.Cryptography.SHA256.Create())Check(originalHash==Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(native))),"Installed original engine changed");
      Check(object.Equals(before,Paths.Read(Paths.Legacy,"AnimatedMiniPreview",null)),"Preview preference was not restored");
      report.Add("PASS: installed-path engine launch with in-memory isolation rendered changing frames on all "+Screen.AllScreens.Length+" physical displays; original file hash unchanged. This renderer check uses the sandbox test account's default settings. The user's chosen module, registry-setting restoration and sound still need destination testing.");
      var physical=Screen.AllScreens.Select(x=>x.Bounds).ToArray();var span=DisplayLayout.Create(physical,Screen.PrimaryScreen.Bounds,2);
      using(var s=new MonitorSession(native,span,false,()=>1,true)) {
       s.IsolateNativeEngine=true;s.PrivateNativeData=true;s.Start();Ready(s);Pump(1800);
       Check(s.Engines.Count==1&&s.Windows[0].Bounds==span[0],"Native span did not use one full-desktop host");
       string frame;using(var image=Capture(s.Windows[0])) {
        frame=Fingerprint(image);image.Save(Path.Combine(root,"native-spanning-desktop.png"));
        foreach(var display in physical)using(var crop=image.Clone(new Rectangle(display.Left-span[0].Left,display.Top-span[0].Top,display.Width,display.Height),image.PixelFormat))NotBlack(crop);
       }
       Pump(1200);using(var image=Capture(s.Windows[0]))Check(Fingerprint(image)!=frame,"Native spanning canvas did not animate");
       int[] ids=s.Engines.Select(p=>p.Id).ToArray();s.Stop();Gone(ids);
      }
      report.Add("PASS: one native engine rendered a changing full-desktop canvas with non-black content in both physical display regions. Sandbox default renderer only; user-selected modules need destination testing.");
      using(var s=new MonitorSession(native,layout,false,()=>1,false)) {
       s.IsolateNativeEngine=true;s.PrivateNativeData=true;s.ModuleFolders=new[]{"M000001","M000002"};s.Start();Ready(s);
       Check(ReadFolderPath(s.Engines[0],native)==Paths.Legacy+@"\M000001","First native instance used the global folder selection");
       Check(ReadFolderPath(s.Engines[1],native)==Paths.Legacy+@"\M000002","Second native instance did not receive its private selection");
       int[] ids=s.Engines.Select(p=>p.Id).ToArray();s.Stop();Gone(ids);
      }
      report.Add("PASS: native process memory contains different private module-selection paths; installed engine file remains untouched. Actual per-user registry bridge and different .ad modules need destination testing.");
     } else report.Add("SKIP: installed native engine not found; test on destination computer required.");
    }
    File.WriteAllLines(Path.Combine(root,"results.txt"),report);Console.WriteLine(string.Join("\r\n",report));return 0;
   }catch(Exception ex){File.WriteAllText(Path.Combine(root,"failure.txt"),ex.ToString());Console.WriteLine(ex);return 1;}
  }
 }
}
