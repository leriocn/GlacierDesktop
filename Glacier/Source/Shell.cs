using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Linq;
using Microsoft.Win32;

namespace Glacier {
  internal static class Shell {
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] internal static extern IntPtr FindWindowEx(IntPtr p, IntPtr prev,string cls,string title);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] internal static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool ClientToScreen(IntPtr h,ref Point origin);
    [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int ht,uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect v);
    [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] internal static extern IntPtr GetWindow(IntPtr h,int cmd);
    [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] internal static extern IntPtr SendMessage(IntPtr h, int m, int w, int l);
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h,uint id,ref Guid g,[MarshalAs(UnmanagedType.Interface)] out object a);
    [StructLayout(LayoutKind.Sequential)] struct Rect {internal int l,t,r,b;}
    public static Rectangle Bounds(IntPtr h){
      Rect r; return GetWindowRect(h,out r)?Rectangle.FromLTRB(r.l,r.t,r.r,r.b):Rectangle.Empty;
    }
    public static IntPtr Find(IntPtr parent,string cls){return FindWindowEx(parent,IntPtr.Zero,cls,null);}
    internal static IntPtr Folder(){
      IntPtr desktop=Find(IntPtr.Zero,"Progman");
      IntPtr v=Find(desktop,"SHELLDLL_DefView");
      for(IntPtr w=IntPtr.Zero;v==IntPtr.Zero;) {
        w=FindWindowEx(IntPtr.Zero,w,"WorkerW",null);if(w==IntPtr.Zero)break;
        v=Find(w,"SHELLDLL_DefView");
      }
      return v==IntPtr.Zero?IntPtr.Zero:Find(v,"SysListView32");
    }
    public static List<IntPtr> Bars(){
      var l=new List<IntPtr>(); IntPtr h=Find(IntPtr.Zero,"Shell_TrayWnd");
      if(h!=IntPtr.Zero) l.Add(h);
      h=IntPtr.Zero;
      while((h=FindWindowEx(IntPtr.Zero,h,"Shell_SecondaryTrayWnd",null))!=IntPtr.Zero)l.Add(h);
      return l;
    }
    public static List<Rectangle> Buttons(IntPtr tray){
      var rs=new List<Rectangle>(); var area=Bounds(tray);
      var root=AutomationElement.FromHandle(tray);
      var frame=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,"TaskbarFrame"));
      if(frame==null)return rs;
      var f=frame.Current.BoundingRectangle;
      if(f.IsEmpty||f.Width<1||f.Height<1)return rs;
      double sx=area.Width/f.Width, sy=area.Height/f.Height;
      var match=new OrCondition(new PropertyCondition(AutomationElement.AutomationIdProperty,"StartButton"),
          new PropertyCondition(AutomationElement.AutomationIdProperty,"SearchButton"),
          new PropertyCondition(AutomationElement.ClassNameProperty,"Taskbar.TaskListButtonAutomationPeer"));
      {
        var req=new CacheRequest();
        req.Add(AutomationElement.BoundingRectangleProperty);
        req.Add(AutomationElement.AutomationIdProperty);
        bool startFound=false;
        using(req.Activate()){
          foreach(AutomationElement a in frame.FindAll(TreeScope.Descendants,match)){
            var b=a.Cached.BoundingRectangle; if(b.IsEmpty)continue;
            Rectangle r=Rectangle.Round(new RectangleF((float)((b.Left-f.Left)*sx),(float)((b.Top-f.Top)*sy),(float)(b.Width*sx),(float)(b.Height*sy)));
            if(r.Width>12 && r.Height>12 && r.Left>=-1 && r.Top>=-1 && r.Right<=area.Width+1 && r.Bottom<=area.Height+1){
              if(a.Cached.AutomationId=="StartButton"){rs.Insert(0,r);startFound=true;}else rs.Add(r);
            }
          }
        }
        if(!startFound)rs.Clear();
      }
      return rs;
    }
    internal class Spot {
      public Rectangle Box; public string Name; public Entry Item;
      public override string ToString(){return Name+Box;}
    }
    internal static List<Spot> Places(IntPtr folder,List<Entry> apps){
      var result=new List<Spot>();object o;
      var id=typeof(Accessibility.IAccessible).GUID;
      if(AccessibleObjectFromWindow(folder,0xfffffffc,ref id,out o)!=0)return result;
      try{
        var list=(Accessibility.IAccessible)o;
        int count=Math.Min(list.accChildCount,2500);
        var pool=new List<Entry>(apps);
        for(int i=1;i<=count;i++){
          try {
            int x,y,w,h;list.accLocation(out x,out y,out w,out h,i);
            if(w<12||h<12)continue;
            string name=list.get_accName(i);
            Entry entry=pool.Find(e=>string.Equals(e.Name,name,StringComparison.OrdinalIgnoreCase)||string.Equals(Path.GetFileName(e.Path),name,StringComparison.OrdinalIgnoreCase));
            if(entry!=null)pool.Remove(entry);
            result.Add(new Spot{Name=name,Box=new Rectangle(x,y,w,h),Item=entry});
          }catch(ArgumentException){}catch(COMException){}
        }
      }finally{if(Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
      return result;
    }
    static string Background {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Microsoft\Windows\Themes\TranscodedWallpaper");}}
    internal static string Stamp(){return File.GetLastWriteTimeUtc(Background).Ticks+"|"+Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop","WallPaper","");}
    internal static Bitmap Wall(Screen screen){
      var b=screen.Bounds;
      var res=new Bitmap(b.Width,b.Height,PixelFormat.Format32bppPArgb);
      using(var g=Graphics.FromImage(res)){
        g.Clear(SystemColors.Desktop);
        string path=Background;
        if(!File.Exists(path))path=(string)Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop","WallPaper","");
        try{
          using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
          using(var src=Image.FromStream(f)){
            string mode=Convert.ToString(Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop","WallpaperStyle","10"));
            float sx=(float)b.Width/src.Width,sy=(float)b.Height/src.Height;
            float scale=mode=="6"?Math.Min(sx,sy):mode=="0"?1:Math.Max(sx,sy);
            int w=mode=="2"?b.Width:(int)Math.Round(scale*src.Width);
            int h=mode=="2"?b.Height:(int)Math.Round(scale*src.Height);
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
            g.DrawImage(src,new Rectangle((b.Width-w)/2,(b.Height-h)/2,w,h));
          }
        }catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex.Message);}
      }
      return res;
    }
  }

  // Independent child surfaces. Nothing is written to the shell process or shortcuts.
  internal sealed class Surface : NativeWindow, IDisposable {
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr h);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr h);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr o);
    [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dc,IntPtr dst,ref Size sz,IntPtr src,ref Point pt,uint key,ref int blend,uint flags);
    public readonly IntPtr Parent;
    public readonly bool Passive;
    readonly bool owned;
    public Action<Point, bool> Click;
    public Action<int> Pointer;
    public Func<Point,bool> Hot;
    public Rectangle Area;
    public Surface(IntPtr parent,string name,bool passive){
      if(parent==IntPtr.Zero||!Shell.IsWindow(parent))throw new InvalidOperationException("桌面尚未就绪");
      Parent=parent; Passive=passive;
      owned=name=="Overflow"||name.StartsWith("Panel.",StringComparison.Ordinal);
      var cp=new CreateParams { Caption="Glacier."+name,Parent=parent,Style=owned?unchecked((int)0x80000000):0x44000000,ExStyle=0x08080080|(passive?32:0),Width=1,Height=1 };
      CreateHandle(cp);
    }
    // Reuse the premultiplied bitmap across Explorer windows. The DC is local
    // to one upload and never shared between the worker and the UI thread.
    internal sealed class Texture : IDisposable {
      internal IntPtr Bits;
      internal readonly Size Size;
      public Texture(Bitmap image){
        Size=image.Size;Bits=image.GetHbitmap(Color.FromArgb(0));
      }
      public void Dispose(){
        if(Bits!=IntPtr.Zero){DeleteObject(Bits);Bits=IntPtr.Zero;}
      }
    }
    public void Set(Bitmap image,Point screen){
      using(var texture=new Texture(image))SetTexture(texture,screen,false);
    }
    internal void SetClient(Texture texture){
      SetTexture(texture,Point.Empty,true);
    }
    void SetTexture(Texture image,Point screen,bool atOrigin){
      Point box=Point.Empty;if(!owned&&!atOrigin)Shell.ClientToScreen(Parent,ref box);
      Area=new Rectangle(screen,image.Size);
      IntPtr dc=CreateCompatibleDC(IntPtr.Zero),old=SelectObject(dc,image.Bits);
      try {
        Size sz=image.Size; Point zero=Point.Empty; int blend=0x01ff0000;
        if(!UpdateLayeredWindow(Handle,IntPtr.Zero,IntPtr.Zero,ref sz,dc,ref zero,0,ref blend,2))
          throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        Shell.SetWindowPos(Handle,IntPtr.Zero,screen.X-box.X,screen.Y-box.Y,sz.Width,sz.Height,0x0050);
      }finally{SelectObject(dc,old);DeleteDC(dc);}
    }
    public bool Attached { get {return !owned||Shell.GetWindow(Handle,4)==Parent;} }
    protected override void WndProc(ref Message m){
      if(m.Msg==0x84 && Passive){m.Result=(IntPtr)(-1);return;}
      if(m.Msg==0x21){m.Result=(IntPtr)3;return;}
      if(!Passive){
        if(Pointer!=null&&(m.Msg==0x200||m.Msg==0x201||m.Msg==0x202||m.Msg==0x2a3||m.Msg==0x215))
          Pointer(m.Msg);
        Point p=Cursor.Position;p.Offset(-Area.Left,-Area.Top);
        if(m.Msg==0x20 && Hot!=null && Hot(p)){Cursor.Current=Cursors.Hand;m.Result=(IntPtr)1;return;}
        if(m.Msg==0x202||m.Msg==0x205){if(Click!=null)Click(p,m.Msg==0x205);return;}
      }
      base.WndProc(ref m);
    }
    public void Dispose(){if(Handle!=IntPtr.Zero)DestroyHandle();}
  }
}
