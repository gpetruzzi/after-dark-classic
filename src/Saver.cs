using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using System.Collections.Generic;
namespace AfterDarkClassic {
 static class SaverProgram {
  [STAThread] static void Main(string[] args) {
   try {
    string command=args.Length==0?"/c":args[0].ToLowerInvariant();
    if(command.StartsWith("/c")){Process.Start(Path.Combine(Paths.Root,"AfterDarkControl.exe"));return;}
    if(command.StartsWith("/a"))return;
    string engine=Path.Combine(Paths.Root,"After Dark Engine.scr");
    if(!File.Exists(engine))throw new IOException("The original After Dark engine was not found.");
    if(command=="/s") {
     using(var mutex=new Mutex(false,@"Local\AfterDarkClassic.SaverSession")) {
      bool owned=false;
      try {
       try{owned=mutex.WaitOne(0);}catch(AbandonedMutexException){owned=true;}
       if(!owned)return;
       int mode=DisplayLayout.ReadMode();
       bool selectedPreview=args.Length>1&&args[1].Equals("/selected",StringComparison.OrdinalIgnoreCase);
       if(mode!=3&&!selectedPreview&&Paths.Int(Paths.Modern,"Randomizer",0)!=0) {
        var modules=Catalog.Load();
        if(modules.Count>0){var chosen=modules[new Random().Next(modules.Count)];Paths.Write(Paths.Legacy,"SelectedFolder","After Dark 4.0");Paths.Write(Paths.Legacy+@"\Folders","After Dark 4.0",chosen.Name);}
       }
       MonitorDiagnostics.Begin();
       var screens=Screen.AllScreens;var displays=new Rectangle[screens.Length];
       for(int i=0;i<screens.Length;i++)displays[i]=screens[i].Bounds;
       var bounds=DisplayLayout.Create(displays,Screen.PrimaryScreen.Bounds,mode);
       MonitorDiagnostics.Log("Native engine count: "+bounds.Length+"; mode: "+DisplayLayout.Name(mode));
       var selections=new List<ModuleFolder>();
       try {
       using(var session=new MonitorSession(engine,bounds,true,null,true)) {
        session.IsolateNativeEngine=true;
        session.PrivateNativeData=true;
        if(mode==3) {
         var available=Catalog.Load();string fallback=Convert.ToString(Paths.Read(Paths.Legacy+@"\Folders","After Dark 4.0",""));session.ModuleFolders=new string[screens.Length];
         for(int i=0;i<screens.Length;i++) {
          var module=MonitorModules.Resolve(available,screens[i].DeviceName,fallback,MonitorModules.Saved);
          var selection=new ModuleFolder(module.Name);selections.Add(selection);session.ModuleFolders[i]=selection.Alias;
          MonitorDiagnostics.Log("Assigned "+screens[i].DeviceName+": "+module.Name);
         }
        }
        session.Start();Application.Run(session);if(session.Failure!=null)throw session.Failure;
       }
       }finally{foreach(var selection in selections)try{selection.Dispose();}catch(Exception ex){MonitorDiagnostics.Log("Selection cleanup: "+ex.Message);}}
      }finally{if(owned)mutex.ReleaseMutex();}
     }
     return;
    }
    using(var p=Process.Start(new ProcessStartInfo(engine,string.Join(" ",args)){UseShellExecute=false,WorkingDirectory=Paths.Root})){p.WaitForExit();Environment.ExitCode=p.ExitCode;}
   }catch(Exception ex){MonitorDiagnostics.Log(ex.ToString());UI.Error(ex);Environment.ExitCode=1;}
  }
 }
}
