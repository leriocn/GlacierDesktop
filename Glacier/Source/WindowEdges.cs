using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Glacier {
  internal static class WindowEdges {
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
    internal static void Round(Control window,int radius){
      if(!window.IsHandleCreated||window.ClientSize.Width<2||window.ClientSize.Height<2)return;
      // A GDI region cuts a one-bit silhouette and prevents DWM antialiasing.
      int corner=2,none=unchecked((int)0xfffffffe);
      if(DwmSetWindowAttribute(window.Handle,33,ref corner,4)==0){
        if(window.Region!=null)window.Region=null;
        DwmSetWindowAttribute(window.Handle,34,ref none,4);
        return;
      }
      int d=Math.Min(Math.Min(window.ClientSize.Width,window.ClientSize.Height),2*Math.Max(1,radius));
      int x=window.ClientSize.Width-d,y=window.ClientSize.Height-d;
      using(var shape=new GraphicsPath()){
        shape.AddArc(0,0,d,d,180,90);shape.AddArc(x,0,d,d,270,90);
        shape.AddArc(x,y,d,d,0,90);shape.AddArc(0,y,d,d,90,90);
        shape.CloseFigure();
        window.Region=new Region(shape);
      }
    }
  }
}
