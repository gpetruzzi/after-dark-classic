using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Text;
using System.Security.Cryptography;

namespace AfterDarkClassic {
 static class DisplayLayout {
  internal static int ReadMode(){int mode=Paths.Int(Paths.Modern,"DisplayMode",Paths.Int(Paths.Modern,"AllMonitors",1)==0?0:2);return mode>=0&&mode<=3?mode:2;}
  internal static string Name(int mode){return mode==0?"Primary display only":mode==1?"One instance per display":mode==3?"Different module per display":"Span all displays (one animation)";}
  internal static Rectangle[] Create(Rectangle[] displays,Rectangle primary,int mode) {
   if(displays==null||displays.Length==0)throw new ArgumentException("No displays are available.");
   foreach(var display in displays)if(display.Width<=0||display.Height<=0)throw new ArgumentException("Invalid display bounds.");
   if(mode==0)return new[]{primary};
   if(mode==1||mode==3)return (Rectangle[])displays.Clone();
   if(mode!=2)throw new ArgumentOutOfRangeException("mode");
   Rectangle desktop=displays[0];for(int i=1;i<displays.Length;i++)desktop=Rectangle.Union(desktop,displays[i]);
   return new[]{desktop};
  }
 }
 // Each native engine runs inside a host window: one per display or one spanning
 // the complete virtual desktop, according to the chosen layout.
 sealed class MonitorSession:ApplicationContext {
  readonly string engineFile;
  readonly Rectangle[] bounds;
  readonly bool changePreviewSetting,fullScreen;
  readonly Func<uint> inputStamp;
  readonly List<Form> windows=new List<Form>();
  readonly List<Process> engines=new List<Process>();
  readonly Timer timer=new Timer{Interval=80};
  EngineJob job;
  object oldPreview;
  RegistryValueKind oldKind;
  bool settingChanged,stopped,cursorHidden,subscribed,loggedModules;
  uint lastInput;
  int started;
  public Exception Failure {get;private set;}
  internal IList<Form> Windows {get{return windows.AsReadOnly();}}
  internal IList<Process> Engines {get{return engines.AsReadOnly();}}
  internal bool Stopped {get{return stopped;}}
  internal Func<int,string> EnginePath {get;set;}
  internal bool IsolateNativeEngine {get;set;}
  internal bool PrivateNativeData {get;set;}
  internal string[] ModuleFolders {get;set;}
  internal MonitorSession(string engine,Rectangle[] monitors,bool manageSettings,Func<uint> readInput,bool fullscreen) {
   engineFile=engine;bounds=(Rectangle[])monitors.Clone();changePreviewSetting=manageSettings;fullScreen=fullscreen;inputStamp=readInput??ReadInput;
   timer.Tick+=(s,e)=>Poll();
  }
  public void Start() {
   try {
    if(bounds.Length==0)throw new IOException("No displays are available.");
    job=new EngineJob();
    if(changePreviewSetting) {
     using(var key=Registry.CurrentUser.CreateSubKey(Paths.Legacy)) {
      oldPreview=key.GetValue("AnimatedMiniPreview",null);
      if(oldPreview!=null)oldKind=key.GetValueKind("AnimatedMiniPreview");
      key.SetValue("AnimatedMiniPreview",1,RegistryValueKind.DWord);settingChanged=true;
     }
    }
    foreach(var rect in bounds) {
     if(rect.Width<=0||rect.Height<=0)throw new ArgumentException("Invalid monitor bounds.");
     var window=new MonitorWindow{TopMost=fullScreen};windows.Add(window);window.Bounds=rect;
     window.FormClosed+=(s,e)=>Stop();window.Session=this;window.Show();
     window.Bounds=rect; // Prevent initial WinForms DPI autoscaling from moving the host.
    }
    foreach(var window in windows) {
     string instance=EnginePath==null?engineFile:EnginePath(engines.Count);
     var process=IsolateNativeEngine?NativeEngineLauncher.Start(instance,window.Handle,job,PrivateNativeData,ModuleFolders==null?null:ModuleFolders[engines.Count]):Process.Start(new ProcessStartInfo(instance,"/p "+window.Handle.ToInt64()) {UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(engineFile)});
     engines.Add(process);if(!IsolateNativeEngine)job.Add(process);
     MonitorDiagnostics.Log("Started engine "+engines.Count+" pid="+process.Id+" bounds="+window.Bounds);
    }
    lastInput=inputStamp();started=Environment.TickCount;
    SystemEvents.DisplaySettingsChanged+=DisplaysChanged;subscribed=true;
    if(fullScreen){Cursor.Hide();cursorHidden=true;}
    timer.Start();
   }catch {Stop();throw;}
  }
  static uint ReadInput() {
   var data=new Native.LASTINPUTINFO();data.size=(uint)Marshal.SizeOf(data);
   if(!Native.GetLastInputInfo(ref data))throw new Win32Exception(Marshal.GetLastWin32Error());
   return data.tick;
  }
  [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window,uint command);
  void Poll() {
   if(stopped)return;
   try {
    uint stamp=inputStamp();
    // Absorb the input that launched Preview, then close on any new input.
    if(unchecked((uint)(Environment.TickCount-started))<400)lastInput=stamp;
    else if(stamp!=lastInput){Stop();return;}
    foreach(var p in engines)if(p.HasExited)throw new IOException("After Dark engine PID "+p.Id+" stopped with exit code 0x"+unchecked((uint)p.ExitCode).ToString("X8")+". All displays were closed.");
    if(!loggedModules&&unchecked((uint)(Environment.TickCount-started))>2000) {
     loggedModules=true;
     foreach(var p in engines)try{foreach(ProcessModule module in p.Modules)if(module.FileName.EndsWith(".ad",StringComparison.OrdinalIgnoreCase))MonitorDiagnostics.Log("Engine "+p.Id+" module: "+module.FileName);}catch(Exception ex){MonitorDiagnostics.Log("Module inspection: "+ex.Message);}
    }
    if(unchecked((uint)(Environment.TickCount-started))>12000)
     foreach(var window in windows)if(GetWindow(window.Handle,5)==IntPtr.Zero)throw new IOException("An After Dark engine did not initialize its display. All displays were closed.");
   }catch(Exception ex){Failure=ex;MonitorDiagnostics.Log(ex.ToString());Stop();}
  }
  void DisplaysChanged(object sender,EventArgs args) {
   if(stopped||windows.Count==0)return;
   try{windows[0].BeginInvoke(new Action(Stop));}catch(InvalidOperationException){}
  }
  internal void Stop() {
   if(stopped)return;stopped=true;timer.Stop();
   if(subscribed){SystemEvents.DisplaySettingsChanged-=DisplaysChanged;subscribed=false;}
   // The job also kills engines if Windows terminates this managed wrapper.
   if(job!=null){job.Dispose();job=null;}
   foreach(var p in engines){try{if(!p.HasExited)p.Kill();p.WaitForExit(1500);}catch{}finally{p.Dispose();}}
   foreach(var window in windows)window.Dispose();
   if(cursorHidden){Cursor.Show();cursorHidden=false;}
   try {
    if(settingChanged)using(var key=Registry.CurrentUser.CreateSubKey(Paths.Legacy)) {
     // Preserve a concurrent user change.
     if(Convert.ToString(key.GetValue("AnimatedMiniPreview",""))=="1") {
      if(oldPreview==null)key.DeleteValue("AnimatedMiniPreview",false);else key.SetValue("AnimatedMiniPreview",oldPreview,oldKind);
     }
    }
   }catch(Exception ex){if(Failure==null)Failure=ex;}
   ExitThread();
  }
  protected override void Dispose(bool disposing){if(disposing){Stop();timer.Dispose();}base.Dispose(disposing);}
  sealed class MonitorWindow:Form {
   internal MonitorSession Session;
   internal MonitorWindow(){AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;BackColor=Color.Black;ShowInTaskbar=false;}
   protected override void WndProc(ref Message m) {
    if(m.Msg==0x112&&((long)m.WParam&0xfff0)==0xf140)return;
    if(m.Msg==0x20&&Session!=null&&Session.fullScreen){SetCursor(IntPtr.Zero);m.Result=(IntPtr)1;return;}
    base.WndProc(ref m);
   }
   [DllImport("user32.dll")] static extern IntPtr SetCursor(IntPtr cursor);
  }
 }
 static class MonitorDiagnostics {
  internal static string LogFile {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AfterDarkClassic","Diagnostics","last-multimonitor.txt");}}
  internal static string Summary() {
   var text=new StringBuilder();text.AppendLine("After Dark "+System.Reflection.Assembly.GetExecutingAssembly().GetName().Version);text.AppendLine("Installed folder: "+Paths.Root);
   var screens=Screen.AllScreens;text.AppendLine("Displays detected: "+screens.Length);
   foreach(var screen in screens)text.AppendLine(screen.DeviceName+" "+screen.Bounds+(screen.Primary?" (primary)":""));
   foreach(string name in new[]{"AfterDarkControl.exe","After Dark.scr","After Dark Engine.scr"}) {
    string file=Path.Combine(Paths.Root,name);text.AppendLine(name+": "+(File.Exists(file)?FileVersionInfo.GetVersionInfo(file).FileVersion:"missing"));
   }
   text.AppendLine("Selected folder: "+Convert.ToString(Paths.Read(Paths.Legacy,"SelectedFolder","missing")));text.AppendLine("Selected module: "+Convert.ToString(Paths.Read(Paths.Legacy+@"\Folders","After Dark 4.0","missing")));text.AppendLine("Randomizer: "+Paths.Int(Paths.Modern,"Randomizer",0));text.AppendLine("Display mode: "+DisplayLayout.Name(DisplayLayout.ReadMode()));text.AppendLine("All monitors: "+(Paths.Int(Paths.Modern,"AllMonitors",1)!=0?"enabled":"disabled"));return text.ToString();
  }
  internal static void Begin(){try{System.IO.Directory.CreateDirectory(Path.GetDirectoryName(LogFile));File.WriteAllText(LogFile,DateTime.Now.ToString("s")+"\r\n"+Summary());}catch{}}
  internal static void Log(string message){try{File.AppendAllText(LogFile,DateTime.Now.ToString("s")+" "+message+"\r\n");}catch{}}
 }
 sealed class EngineJob:IDisposable {
  IntPtr handle;
  [StructLayout(LayoutKind.Sequential)] struct BasicLimits {public long ProcessTime,JobTime;public uint Flags;public UIntPtr MinWorkingSet,MaxWorkingSet;public uint ActiveProcesses;public UIntPtr Affinity;public uint Priority,Scheduling;}
  [StructLayout(LayoutKind.Sequential)] struct Counters {public ulong ReadOperations,WriteOperations,OtherOperations,ReadBytes,WriteBytes,OtherBytes;}
  [StructLayout(LayoutKind.Sequential)] struct Limits {public BasicLimits Basic;public Counters IO;public UIntPtr ProcessMemory,JobMemory,PeakProcessMemory,PeakJobMemory;}
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateJobObject(IntPtr security,string name);
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetInformationJobObject(IntPtr job,int info,ref Limits limits,uint size);
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
  [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
  internal EngineJob() {
   handle=CreateJobObject(IntPtr.Zero,null);if(handle==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
   var limits=new Limits();limits.Basic.Flags=0x2000;
   if(!SetInformationJobObject(handle,9,ref limits,(uint)Marshal.SizeOf(limits))){int error=Marshal.GetLastWin32Error();Dispose();throw new Win32Exception(error);}
  }
  internal void Add(Process process){if(!AssignProcessToJobObject(handle,process.Handle))throw new Win32Exception(Marshal.GetLastWin32Error());}
  public void Dispose(){if(handle!=IntPtr.Zero){CloseHandle(handle);handle=IntPtr.Zero;}}
 }
}
