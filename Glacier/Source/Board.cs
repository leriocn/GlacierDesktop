using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Globalization;

namespace Glacier {
  internal sealed partial class Board : IDisposable {
    public Rectangle Bounds;
    readonly Bitmap wall;
    readonly float k;
    readonly Bitmap basis,diffuse;
    public const string All="\u0001所有应用";
    public const string Today="\u0001日历";
    int D(float x){return (int)Math.Round(x*k);}
    Rectangle R(float x,float y,float w,float h){return new Rectangle(D(x),D(y),D(w),D(h));}
    public Board(Bitmap paper,Rectangle area,float scale){
      wall=paper;
      k=Math.Min(scale,Math.Min(area.Height/676f,area.Width/534f));
      var size=new Size(D(510),D(651));
      int margin=D(12);
      Bounds=new Rectangle(area.Right-size.Width-margin,area.Top+margin,size.Width,size.Height);
      basis=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
      diffuse=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
      using(Graphics g=Graphics.FromImage(basis)){
        Prepare(g);
        Panel(g,R(15,15,480,555),12);
        Panel(g,R(15,584,480,52),10);
      }
    }
    void DrawSearch(Graphics g){
        using(var p=new Pen(Color.FromArgb(242,255,255,255),2.0f*k)){
          p.StartCap=p.EndCap=LineCap.Round;
          g.DrawEllipse(p,R(36,601,16,16));g.DrawLine(p,D(50),D(615),D(56),D(621));
        }
        Write(g,"搜索应用和桌面文件",15,R(68,589,360,42),false,false,255);
        Arrow(g,467,610);
    }
    static void Prepare(Graphics g){
      g.SmoothingMode=SmoothingMode.AntiAlias;
      g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
      g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    }
    public string At(Point p){
      if(R(15,584,480,52).Contains(p))return All;
      return R(31,123,448,35).Contains(p)||R(31,189,448,300).Contains(p)?Today:null;
    }
    void Arrow(Graphics g,float x,float y){
      using(var pen=new Pen(Color.FromArgb(205,255,255,255),k*1.8f)){
        pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
        g.DrawLines(pen,new[]{new Point(D(x-3),D(y-5)),new Point(D(x+2),D(y)),new Point(D(x-3),D(y+5))});
      }
    }
    public static GraphicsPath Round(Rectangle r,int radius){
      int d=2*radius;var path=new GraphicsPath();
      path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);
      path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);
      path.CloseFigure();return path;
    }
    void Panel(Graphics g,Rectangle r,int radius){
      for(int i=1;i<=12;i++){
        var shadow=r;shadow.Offset(0,D(4));shadow.Inflate(D(i*.87f),D(i*.87f));
        using(var path=Round(shadow,D(radius+i*.87f)))
        using(var b=new SolidBrush(Color.FromArgb(7-i/2,3,16,29)))g.FillPath(b,path);
      }
      var absolute=r;absolute.Offset(Bounds.Location);
      using(var b=Lens.Make(wall,absolute,D(radius),true))g.DrawImageUnscaled(b,r.Left,r.Top);
      // Keep fine wallpaper details from showing through the small lunar text.
      // The tint above this diffuse wallpaper still follows the card slider.
      using(var coarse=new Bitmap(Math.Max(2,r.Width/23),Math.Max(2,r.Height/23)))
      using(var under=Graphics.FromImage(diffuse)){
        using(var low=Graphics.FromImage(coarse)){
          low.InterpolationMode=InterpolationMode.HighQualityBilinear;
          low.DrawImage(wall,new Rectangle(Point.Empty,coarse.Size),absolute,GraphicsUnit.Pixel);
        }
        using(var scaled=new Bitmap(r.Width,r.Height))
        using(var full=Graphics.FromImage(scaled))
        using(var attr=new ImageAttributes()){
          full.InterpolationMode=InterpolationMode.Bilinear;
          attr.SetWrapMode(WrapMode.TileFlipXY);
          full.DrawImage(coarse,new Rectangle(Point.Empty,r.Size),0,0,coarse.Width,coarse.Height,GraphicsUnit.Pixel,attr);
          using(var shade=new SolidBrush(Color.FromArgb(90,3,26,45)))full.FillRectangle(shade,0,0,r.Width,r.Height);
          using(var tx=new TextureBrush(scaled))
          using(var shape=Round(r,D(radius))){
            tx.TranslateTransform(r.Left,r.Top);under.SmoothingMode=SmoothingMode.AntiAlias;
            under.FillPath(tx,shape);
          }
        }
      }
    }
    void Write(Graphics g,string s,float size,Rectangle r,bool bold,bool center,int alpha,string font=null,Color? tint=null){
      bool latin=s.All(c=>c<128);
      using(var f=new Font(font??(latin?"Segoe UI":"Microsoft YaHei UI"),size*k,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
      using(var fmt=new StringFormat{Alignment=center?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
      using(var b=new SolidBrush(Color.FromArgb(alpha,tint??Color.White)))
      using(var shadow=new SolidBrush(Color.FromArgb(120,0,17,34))){
        var sr=r;sr.Offset(0,Math.Max(1,D(1)));g.DrawString(s,f,shadow,sr,fmt);g.DrawString(s,f,b,r,fmt);
      }
    }
    public Bitmap Render(DateTime now,string weather){
      var bmp=new Bitmap(basis.Width,basis.Height,PixelFormat.Format32bppPArgb);
      using(var g=Graphics.FromImage(bmp)){
        using(var attr=new ImageAttributes()){
          var matrix=new ColorMatrix();
          matrix.Matrix33=.88f;attr.SetColorMatrix(matrix);
          g.DrawImage(diffuse,new Rectangle(Point.Empty,diffuse.Size),0,0,diffuse.Width,diffuse.Height,GraphicsUnit.Pixel,attr);
          matrix.Matrix33=1-Transparency.Values[1]/100f;
          attr.SetColorMatrix(matrix);
          g.DrawImage(basis,new Rectangle(Point.Empty,basis.Size),0,0,basis.Width,basis.Height,GraphicsUnit.Pixel,attr);
        }
        Prepare(g);
        DrawSearch(g);
        DrawCalendar(g,now,weather);
      }
      return bmp;
    }
    private DateTime? selected;
    private ContextMenuStrip choices;
    public void Dispose(){if(choices!=null)choices.Dispose();basis.Dispose();diffuse.Dispose();}
  }
}
