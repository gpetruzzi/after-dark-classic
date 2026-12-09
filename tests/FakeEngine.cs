using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
class FakeEngine {
 [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr child,IntPtr parent);
 [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr window,int index,int value);
 [STAThread] static void Main(string[] args) {
  var parent=new IntPtr(long.Parse(args[1]));var f=new Form{FormBorderStyle=FormBorderStyle.None,Size=new Size(400,300),BackColor=Color.DarkBlue};
  SetWindowLong(f.Handle,-16,0x50000000);SetParent(f.Handle,parent);f.Location=Point.Empty;
  var t=new Timer{Interval=100};int i=0;t.Tick+=(s,e)=>{f.BackColor=(i++%2==0)?Color.DarkBlue:Color.DarkRed;};t.Start();
  Application.Run(f);
 }
}
