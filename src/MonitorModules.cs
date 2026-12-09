using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;
namespace AfterDarkClassic {
 static class MonitorModules {
  internal const string Settings=Paths.Modern+@"\MonitorModules";
  internal static Module Resolve(List<Module> modules,string device,string fallback,Func<string,string> read) {
   string requested=read(device);var match=modules.Find(m=>string.Equals(m.Name,requested,StringComparison.OrdinalIgnoreCase));
   if(match!=null)return match;
   match=modules.Find(m=>string.Equals(m.Name,fallback,StringComparison.OrdinalIgnoreCase));
   if(match==null&&modules.Count>0)match=modules[0];
   if(match==null)throw new InvalidOperationException("No installed screensaver modules are available.");
   return match;
  }
  internal static string Saved(string device){return Convert.ToString(Paths.Read(Settings,device,""));}
 }
 // Each process receives its own folder-selection key. Only the engine's private
 // string points to it; the user's global selection and per-module settings stay put.
 sealed class ModuleFolder:IDisposable {
  internal string Alias {get;private set;}
  internal ModuleFolder(string module) {
   for(int i=0;i<32;i++) {
    string alias="M"+Guid.NewGuid().ToString("N").Substring(0,6);
    using(var existing=Registry.CurrentUser.OpenSubKey(Paths.Legacy+"\\"+alias))if(existing!=null)continue;
    Alias=alias;
    try{using(var key=Registry.CurrentUser.CreateSubKey(Paths.Legacy+"\\"+Alias))key.SetValue("After Dark 4.0",module,RegistryValueKind.String);}catch{Dispose();throw;}
    return;
   }
   throw new InvalidOperationException("Could not create a private module selection.");
  }
  public void Dispose(){if(Alias==null)return;try{Registry.CurrentUser.DeleteSubKey(Paths.Legacy+"\\"+Alias,false);}finally{Alias=null;}}
 }
 sealed class MonitorModulesForm:Form {
  internal readonly Dictionary<string,string> Values=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,ComboBox> choices=new Dictionary<string,ComboBox>();
  internal MonitorModulesForm(List<Module> modules,string fallback,Dictionary<string,string> pending) {
   Text="Screensaver per monitor";Font=UI.Font;BackColor=Color.Silver;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.CenterParent;
   var screens=Screen.AllScreens;ClientSize=new Size(560,Math.Min(480,130+screens.Length*70));
   UI.Label(this,"Choose a module for each display. Each module uses its saved settings.",12,12,535,28);
   var panel=new Panel{Bounds=new Rectangle(12,44,536,ClientSize.Height-105),AutoScroll=true,BackColor=Color.Silver};Controls.Add(panel);
   for(int i=0;i<screens.Length;i++) {
    var screen=screens[i];string device=screen.DeviceName;
    UI.Label(panel,"Monitor "+(i+1)+(screen.Primary?" (primary)":"")+" — "+device+" — "+screen.Bounds.Width+" × "+screen.Bounds.Height,0,i*70,510,20);
    var combo=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Bounds=new Rectangle(0,i*70+23,500,24)};
    foreach(var module in modules)combo.Items.Add(module);
    Module selected=MonitorModules.Resolve(modules,device,fallback,d=>pending.ContainsKey(d)?pending[d]:MonitorModules.Saved(d));
    combo.SelectedItem=selected;panel.Controls.Add(combo);choices.Add(device,combo);
   }
   int bottom=ClientSize.Height-43;
   UI.Label(this,"Used in: Different module per display.",12,bottom-16,340,18);
   var ok=UI.Button(this,"OK",366,bottom+6,85,(s,e)=>{foreach(var pair in choices)Values[pair.Key]=((Module)pair.Value.SelectedItem).Name;DialogResult=DialogResult.OK;Close();});
   var cancel=UI.Button(this,"Cancel",461,bottom+6,85,(s,e)=>{DialogResult=DialogResult.Cancel;Close();});AcceptButton=ok;CancelButton=cancel;
  }
 }
}
