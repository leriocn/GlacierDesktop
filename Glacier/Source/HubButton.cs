using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Glacier {
  // The real Start mark stays visible. Limit the new click surface to its slot.
  internal sealed class HubButton : IDisposable {
    readonly Surface button;
    bool hover,pressed,selected;
    int shown=-1;
    [StructLayout(LayoutKind.Sequential)]
    struct Tracking{public int Size,Flags;public IntPtr Window;public int Time;}
    [DllImport("user32.dll")] static extern bool TrackMouseEvent(ref Tracking v);
    public Rectangle Bounds {get{return button.Area;}}
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte code,uint flags,UIntPtr extra);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    public HubButton(IntPtr tray, Action open) {
      button=new Surface(tray,"AppCenter",false);
      button.Pointer=Pointer;
      button.Click=(p,right)=>{
        if(right){PowerMenu();return;}
        open();
      };
    }
    static void PowerMenu(){
      if(Control.ModifierKeys!=Keys.None||GetAsyncKeyState(0x5B)<0||GetAsyncKeyState(0x5C)<0)return;
      // Windows' built-in Win+X opens the original system shortcuts menu.
      keybd_event(0x5B,0,1,UIntPtr.Zero);
      try {keybd_event(0x58,0,0,UIntPtr.Zero);keybd_event(0x58,0,2,UIntPtr.Zero);}
      finally {keybd_event(0x5B,0,3,UIntPtr.Zero);}
    }
    void Pointer(int message){
      if(message==0x2a3){hover=false;pressed=false;}
      else if(message==0x215){pressed=false;}
      else{
        if(!hover){
          var tracking=new Tracking{Size=Marshal.SizeOf(typeof(Tracking)),Flags=2,Window=button.Handle};
          TrackMouseEvent(ref tracking);hover=true;
        }
        if(message==0x201)pressed=true;
        if(message==0x202)pressed=false;
      }
      Paint(Bounds);
    }
    public void Select(bool value){
      if(selected==value)return;
      selected=value;Paint(Bounds);
    }
    public void Place(Rectangle slot){Paint(slot);}
    void Paint(Rectangle slot){
      if(button.Handle==IntPtr.Zero||slot.Width<1||slot.Height<1)return;
      int state=pressed?2:selected?3:hover?1:0;
      if(state==shown&&slot==Bounds)return;
      shown=state;
      using(var image=Feedback(slot.Size,state))button.Set(image,slot.Location);
    }
    internal static Bitmap Feedback(Size size,int state){
      var image=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
      using(var g=Graphics.FromImage(image)){
        g.Clear(Color.FromArgb(1,128,128,128));
        if(state==0)return image;
        int w=size.Width,h=size.Height,thickness=Math.Min(w,h);
        int x=w/2,y=h/2;
        if(h>w*1.05)y=h-(int)Math.Round(thickness*22/48.0);
        if(w>h*1.05)x=w-(int)Math.Round(thickness*22/48.0);
        int z=(int)Math.Round(thickness*(state==2?.735:.80));
        var r=new Rectangle(x-z/2,y-z/2,z,z);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        int alpha=state==2?190:state==3?154:90;
        using(var path=Board.Round(r,Math.Max(3,thickness/12)))
        using(var glow=new PathGradientBrush(path)){
          // Keep the underlying Windows glyph crisp. Only the glass beside it
          // brightens. There is no outline, shadow or fill in the idle state.
          glow.CenterPoint=new PointF(x,y);
          glow.CenterColor=Color.FromArgb(1,255,255,255);
          glow.SurroundColors=new[]{state==2?Color.FromArgb(alpha,171,219,255):Color.FromArgb(alpha,255,255,255)};
          glow.Blend=new Blend{Positions=new[]{0f,.14f,.40f,1f},Factors=new[]{0f,.19f,.97f,1f}};
          g.FillPath(glow,path);
          using(var edge=new Pen(Color.FromArgb(alpha/2,255,255,255),1f))g.DrawPath(edge,path);
        }
        if(state==3){
          int len=Math.Max(9,thickness/4);
          bool vertical=size.Height>size.Width;
          using(var pen=new Pen(Color.FromArgb(235,0,122,218),Math.Max(2,thickness*.048f))){
            pen.StartCap=pen.EndCap=LineCap.Round;
            if(vertical)g.DrawLine(pen,r.Left+1,y-len/2,r.Left+1,y+len/2);
            else g.DrawLine(pen,x-len/2,r.Bottom-1,x+len/2,r.Bottom-1);
          }
        }
      }
      return image;
    }
    public void Dispose(){button.Dispose();}
  }
}
