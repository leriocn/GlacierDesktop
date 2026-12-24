using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Windows.Automation;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

namespace Glacier {
  sealed class TrayGlass {
    public bool Enabled=true;
    public Surface Layer;
    public IntPtr Target;
    DateTime next;
    Task<List<Rectangle>> reading;
    string signature="";
    public void Clear(){
      if(Layer!=null)Layer.Dispose();Layer=null;Target=IntPtr.Zero;reading=null;signature="";
    }
    static List<Rectangle> Rects(IntPtr hwnd){
      var a=AutomationElement.FromHandle(hwnd);var req=new CacheRequest();
      req.Add(AutomationElement.BoundingRectangleProperty);
      var result=new List<Rectangle>();
      using(req.Activate()){
        var rows=a.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,"NotifyItemIcon"));
        foreach(AutomationElement e in rows){
          var r=e.Cached.BoundingRectangle;
          if(!r.IsEmpty&&r.Width>14&&Math.Abs(r.Height-r.Width)<4)
            result.Add(Rectangle.Round(new RectangleF((float)r.Left,(float)r.Top,(float)r.Width,(float)r.Height)));
        }
      }
      return result;
    }
    public void Update(Bitmap paper){
      if(!Enabled)return;
      IntPtr target=Shell.Find(IntPtr.Zero,"TopLevelWindowForOverflowXamlIsland");
      if(target==IntPtr.Zero)target=Shell.Find(IntPtr.Zero,"NotifyIconOverflowWindow");
      if(target==IntPtr.Zero||!Panels.Visible(target)){if(Target!=IntPtr.Zero)Clear();return;}
      if(target!=Target||Layer!=null&&Layer.Handle==IntPtr.Zero){
        Clear();
        if(Panels.Name(target)!="explorer")return;
        Target=target;next=DateTime.UtcNow.AddMilliseconds(130);
      }
      if(reading!=null){
        if(!reading.IsCompleted)return;
        var task=reading;reading=null;
        if(task.Status==TaskStatus.RanToCompletion)Paint(target,paper,task.Result);
      }
      if(DateTime.UtcNow>=next){next=DateTime.UtcNow.AddMilliseconds(800);reading=Task.Run(()=>Rects(target));}
    }
    void Paint(IntPtr h,Bitmap paper,List<Rectangle> buttons){
      float s=Shell.GetDpiForWindow(h)/96f;
      var bounds=Shell.Bounds(h);
      if(bounds.Width<30||bounds.Height<30||bounds.Width*bounds.Height>3000000)return;
      string sig=bounds+string.Join("|",buttons);if(sig==signature)return;
      int surround=buttons.Count>0?(int)Math.Round(13*s):2;
      var body=bounds;body.Inflate(-surround,-surround);
      if(body.Width<26||body.Height<26)return;
      var icons=new List<Rectangle>();
      foreach(var r in buttons){
        int size=(int)Math.Round(r.Width*.51f);
        icons.Add(new Rectangle(r.Left-body.Left+(r.Width-size)/2,r.Top-body.Top+(r.Height-size)/2,size,size));
      }
      var screen=Screen.FromRectangle(bounds);
      var bg=screen.Primary?paper:Shell.Wall(screen);
      try{
        var crop=body;crop.Offset(-screen.Bounds.X,-screen.Bounds.Y);
        if(!new Rectangle(Point.Empty,bg.Size).Contains(crop))return;
        using(var glass=Lens.Make(bg,crop,(int)Math.Round(9*s)))
        using(var trim=PanelArt.Paint(body.Size,s,"Flyout",icons,null,glass))
        using(var mixed=new Bitmap(body.Width,body.Height,PixelFormat.Format32bppPArgb)){
          using(var g=Graphics.FromImage(mixed))
          using(var blend=new ImageAttributes()){
            var m=new ColorMatrix();m.Matrix33=.27f;blend.SetColorMatrix(m);
            g.DrawImage(glass,new Rectangle(Point.Empty,glass.Size),0,0,glass.Width,glass.Height,GraphicsUnit.Pixel,blend);
            // Allow notification details, brand marks and status badges through.
            g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            foreach(var r in icons){
              var face=r;face.Inflate((int)Math.Round(.125*r.Width),(int)Math.Round(.125*r.Height));
              using(var path=Board.Round(face,Math.Max(2,(int)(4*s))))
              using(var film=new SolidBrush(Color.FromArgb(18,229,246,255)))g.FillPath(film,path);
            }
            g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceOver;
            g.DrawImageUnscaled(trim,0,0);
          }
          if(Layer==null)Layer=new Surface(h,"Overflow",true);
          Layer.Set(mixed,body.Location);signature=sig;
        }
      }finally{if(bg!=paper)bg.Dispose();}
    }
  }
}
