using System;
using System.Drawing;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Glacier {
  // A passive child follows the original client area's clipping, stacking and
  // minimization. Its only source is the user's wallpaper, never screen pixels.
  internal sealed class ExplorerGlass : IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct Rect {public int L,T,R,B;}
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Rect r);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int v,int cb);
    readonly IntPtr window;
    readonly int pid;
    Surface skin;
    static double Unit(double d){return d<0?0:d>1?1:d;}
    static double Ease(double v){v=Unit(v);return v*v*(3-2*v);}
    static int Premul(double color,int a){return (int)(a*Unit(color)+.5);}

    // Diffuse the desktop first. Keep colour-dependent transmission low on
    // top of ink and avoid a bright covering over Explorer's small glyphs.
    internal static Bitmap Render(Bitmap paper,Rectangle crop,float dpi,bool night){
      return Prepare(paper,crop,dpi,night)();
    }
    static Func<Bitmap> Prepare(Bitmap paper,Rectangle crop,float dpi,bool night){
      int w=crop.Width,h=crop.Height;
      int step=Math.Max(7,(int)Math.Round(dpi*6));
      int sw=Math.Max(2,(w+step-1)/step),sh=Math.Max(2,(h+step-1)/step);
      int[] px=new int[sw*sh];
      Sample(paper,crop,px,sw,sh);
      return ()=>Build(px,w,h,sw,sh,dpi,night);
    }
    static Bitmap Build(int[] px,int w,int h,int sw,int sh,float dpi,bool night){
      int[] blurred=new int[px.Length];
      Blur(px,blurred,sw,sh);Blur(blurred,px,sw,sh);Blur(px,blurred,sw,sh);
      for(int y=0;y<sh;y++)for(int x=0;x<sw;x++){
        double u=(x+.5)/sw,v=(y+.5)/sh;
        // Compress a band of neighbouring colours toward each free edge.
        double lensX=1-Ease(Math.Min(u,1-u)*w/(dpi*52));
        double lensY=1-Ease(Math.Min(v,1-v)*h/(dpi*52));
        int sx=Math.Max(0,Math.Min(sw-1,(int)(x+.5+(u<.5?1:-1)*lensX*2.5)));
        int sy=Math.Max(0,Math.Min(sh-1,(int)(y+.5+(v<.5?1:-1)*lensY*2.5)));
        int c=blurred[sy*sw+sx];
        double r=((c>>16)&255)/255.0,g=((c>>8)&255)/255.0,b=(c&255)/255.0;
        double light=.23*r+.67*g+.10*b;
        double rim=Math.Max(lensX,lensY);
        double gleam=1-Ease(Math.Abs(v-.67*u+.16)*3.6);
        double strength=.225-.143*light+.015*Math.Sin(5.0*u+2.3*v)-.030*gleam+.019*rim;
        int a=(int)Math.Round(255*Math.Max(.052,Math.Min(.238,strength)));
        double red=.052+.23*light+(r-light)*.84;
        double green=.16+.29*light+(g-light)*.91;
        double blue=.26+.29*light+(b-light)*.81;
        if(night){
          a=(int)Math.Round(255*(.078+.087*light+.02*gleam));
          red+=.09;green+=.08;blue+=.16;
        }
        px[y*sw+x]=(a<<24)|(Premul(red,a)<<16)|(Premul(green,a)<<8)|Premul(blue,a);
      }
      return Expand(px,sw,sh,w,h);
    }
    static int Clamp(int x,int end){return x<0?0:x>=end?end-1:x;}
    static void Sample(Bitmap paper,Rectangle crop,int[] px,int w,int h){
      var row=new int[paper.Width];var index=new int[w*2];var sums=new int[w];
      for(int i=0;i<index.Length;i++)index[i]=Clamp(crop.Left+(int)((i+.5)*crop.Width/index.Length),paper.Width);
      var data=paper.LockBits(new Rectangle(Point.Empty,paper.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
      try{
        for(int y=0;y<h;y++){
          for(int tap=0;tap<2;tap++){
            int iy=Clamp(crop.Top+(int)((y+(tap==0?.25:.75))*crop.Height/h),paper.Height);
            Marshal.Copy(IntPtr.Add(data.Scan0,iy*data.Stride),row,0,row.Length);
            for(int x=0;x<w;x++){
              int p=((row[index[2*x]]&0xfcfcfc)>>2)+((row[index[2*x+1]]&0xfcfcfc)>>2);
              if(tap==0)sums[x]=p;else px[y*w+x]=p+sums[x];
            }
          }
        }
      }finally{paper.UnlockBits(data);}
    }
    // Linear interpolation on premultiplied pixels. Each product uses two
    // independent 16-bit lanes, avoiding GDI+ scaling a full screen on every move.
    static int Mix(int p,int q,int t){
      const int mask=0xff00ff;
      unchecked{
        int rb=((p&mask)*(256-t)+(q&mask)*t)>>8;
        int ag=((p>>8)&mask)*(256-t)+((q>>8)&mask)*t;
        return (rb&mask)|(ag&~mask);
      }
    }
    static Bitmap Expand(int[] src,int sw,int sh,int w,int h){
      int[] line=new int[w],rows=new int[sh*w];
      for(int x=0;x<w;x++){
        double at=Math.Max(0,(x+.5)*sw/w-.5);int lo=(int)at,hi=Math.Min(sw-1,lo+1),t=(int)((at-lo)*256);
        for(int y=0;y<sh;y++)rows[y*w+x]=Mix(src[y*sw+lo],src[y*sw+hi],t);
      }
      var full=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
      var data=full.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,full.PixelFormat);
      try{
        for(int y=0;y<h;y++){
          double at=Math.Max(0,(y+.5)*sh/h-.5);int lo=(int)at,hi=Math.Min(sh-1,lo+1),t=(int)((at-lo)*256);
          int i=lo*w,j=hi*w;
          for(int x=0;x<w;x++)line[x]=Mix(rows[i+x],rows[j+x],t);
          Marshal.Copy(line,0,IntPtr.Add(data.Scan0,y*data.Stride),w);
        }
      }finally{full.UnlockBits(data);}
      return full;
    }
    static void Blur(int[] src,int[] dst,int w,int h){
      for(int y=0;y<h;y++)for(int x=0;x<w;x++){
        int r=0,g=0,b=0,n=0;
        for(int yy=Math.Max(0,y-2);yy<=Math.Min(h-1,y+2);yy++)
          for(int xx=Math.Max(0,x-2);xx<=Math.Min(w-1,x+2);xx++){
            int color=src[yy*w+xx];r+=(color>>16)&255;g+=(color>>8)&255;b+=color&255;n++;
          }
        dst[y*w+x]=((r/n)<<16)|((g/n)<<8)|(b/n);
      }
    }
    // Each window displays a fixed sheet from its client origin. Windows clips
    // child pixels at the client bounds, including during an interactive resize.
    // Never key a texture by the moving window's position or its current width.
    internal sealed class Cache : IDisposable {
      sealed class Sheet {
        public Bitmap Source;
        public Size Size;
        public Task<Surface.Texture> Work;
        public void Retire(){
          if(Work.IsCompleted)Release(Work);
          else Work.ContinueWith(Release,TaskScheduler.Default);
        }
        static void Release(Task<Surface.Texture> job){
          if(job.Status==TaskStatus.RanToCompletion)job.Result.Dispose();
          else if(job.IsFaulted)System.Diagnostics.Trace.WriteLine(job.Exception);
        }
      }
      readonly Dictionary<string,Sheet> sheets=new Dictionary<string,Sheet>();
      internal Surface.Texture Get(Screen screen,Bitmap wall,Size required,float dpi,bool night){
        string key=screen.DeviceName+(night?"-D":"-L");
        // Overscan accommodates invisible frame margins when maximizing.
        Sheet current;
        if(sheets.TryGetValue(key,out current)){
          if(current.Source==wall&&current.Size.Width>=required.Width&&current.Size.Height>=required.Height){
            if(!current.Work.IsCompleted)return null;
            if(current.Work.Status==TaskStatus.RanToCompletion)return current.Work.Result;
            sheets.Remove(key);current.Retire();
            throw new InvalidOperationException("玻璃纹理未能生成",current.Work.Exception);
          }
          sheets.Remove(key);current.Retire();
        }
        int w=Math.Max(screen.Bounds.Width+32,wall.Width);
        int h=Math.Max(screen.Bounds.Height+32,wall.Height);
        if(required.Width>w||required.Height>h){
          // Spanned windows grow in screen-size steps, not one pixel per event.
          if(required.Width>w)w=Math.Max(required.Width,SystemInformation.VirtualScreen.Width+32);
          if(required.Height>h)h=Math.Max(required.Height,SystemInformation.VirtualScreen.Height+32);
        }
        if((long)w*h>16588800){
          w=Math.Max(required.Width,screen.Bounds.Width);
          h=Math.Max(required.Height,screen.Bounds.Height);
          if((long)w*h>16588800)throw new InvalidOperationException("窗口尺寸超出玻璃纹理限制");
        }
        // Copy just the small sample grid while the desktop still owns the
        // source. The worker never touches live desktop images or an HWND.
        var size=new Size(w,h);
        var build=Prepare(wall,new Rectangle(Point.Empty,size),dpi,night);
        sheets[key]=new Sheet{Source=wall,Size=size,Work=Task.Run(()=>{
          using(var bitmap=build())return new Surface.Texture(bitmap);
        })};
        return null;
      }
      internal void Warm(Func<Screen,Bitmap> wallpaper){
        if(wallpaper==null||SystemInformation.HighContrast)return;
        var screens=Screen.AllScreens;
        var stale=new List<string>(sheets.Keys);
        bool night=Convert.ToInt32(Microsoft.Win32.Registry.GetValue(
          @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0;
        foreach(var screen in screens){
          var paper=wallpaper(screen);
          if(paper==null)continue;
          foreach(var suffix in new[]{"-D","-L"}){
            string key=screen.DeviceName+suffix;Sheet sheet;
            if(sheets.TryGetValue(key,out sheet)&&sheet.Source==paper)stale.Remove(key);
          }
          Get(screen,paper,Size.Empty,Math.Max(1,screen.Bounds.Width/1700f),night);
          stale.Remove(screen.DeviceName+(night?"-D":"-L"));
        }
        foreach(string key in stale){sheets[key].Retire();sheets.Remove(key);}
      }
      public void Dispose(){
        foreach(var sheet in sheets.Values)sheet.Retire();
        sheets.Clear();
      }
    }

    readonly Cache cache;
    readonly Func<Screen,Bitmap> paper;
    readonly Timer ready=new Timer{Interval=15};
    Surface.Texture shown;
    public ExplorerGlass(IntPtr h,Cache textures,Func<Screen,Bitmap> wallpaper){
      window=h;pid=Panels.Pid(h);cache=textures;paper=wallpaper;
      ready.Tick+=delegate{
        try{Update();}
        catch(Exception e){Clear();System.Diagnostics.Trace.WriteLine(e.Message);}
      };
    }
    public void Update(){
      if(pid==0||Panels.Pid(window)!=pid||!Panels.Visible(window)||SystemInformation.HighContrast){
        Clear();return;
      }
      Rect rc;
      if(!GetClientRect(window,out rc)||rc.R<200||rc.B<100||(long)rc.R*rc.B>16588800){Clear();return;}
      var screen=Screen.FromHandle(window);
      var wall=paper(screen);int isDark;
      if(wall==null){Clear();return;}
      bool night=DwmGetWindowAttribute(window,20,out isDark,4)==0&&isDark!=0;
      var texture=cache.Get(screen,wall,new Size(rc.R,rc.B),Math.Max(1,Shell.GetDpiForWindow(window)/96f),night);
      if(texture==null){ready.Start();return;}
      ready.Stop();
      if(skin!=null&&skin.Handle!=IntPtr.Zero&&shown==texture)return;
      if(Panels.Pid(window)!=pid||!Panels.Visible(window))return;
      if(skin==null||skin.Handle==IntPtr.Zero){
        Clear();skin=new Surface(window,"ExplorerGlass",true);
      }
      skin.SetClient(texture);shown=texture;
    }
    void Clear(){
      ready.Stop();
      if(skin!=null){skin.Dispose();skin=null;}shown=null;
    }
    public void Dispose(){
      Clear();ready.Dispose();
    }
  }
}
