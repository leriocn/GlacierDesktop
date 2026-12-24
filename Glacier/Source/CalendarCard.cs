using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace Glacier {
  internal sealed partial class Board {
    static readonly Color Frost=Color.FromArgb(177,227,255),Rose=Color.FromArgb(255,163,166);
    static readonly CultureInfo Chinese=CultureInfo.GetCultureInfo("zh-CN");
    static DateTime FirstCell(DateTime month){
      var first=new DateTime(month.Year,month.Month,1);
      return first.AddDays(-(((int)first.DayOfWeek+6)%7));
    }
    Rectangle Cell(int n){return Rectangle.FromLTRB(D(31+n%7*64),D(189+n/7*50),D(95+n%7*64),D(239+n/7*50));}
    void Box(Graphics g,Rectangle box,int radius,Color tint,Color outline){
      using(var path=Round(box,D(radius))){
        using(var b=new SolidBrush(tint))g.FillPath(b,path);
        if(outline.A>0)using(var p=new Pen(outline,Math.Max(1,1.25f*k)))g.DrawPath(p,path);
      }
    }
    void Drop(Graphics g,string value,int x,int width){
      Box(g,R(x,124,width,32),7,Color.FromArgb(27,255,255,255),Color.Transparent);
      Write(g,value,13,R(x+3,125,width-21,30),false,true,255);
      int end=x+width-13;
      using(var pen=new Pen(Color.FromArgb(215,251,254,255),1.25f*k)){
        pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;
        g.DrawLines(pen,new[]{new Point(D(end-3),D(139)),new Point(D(end),D(142)),new Point(D(end+3),D(139))});
      }
    }
    void Badge(Graphics g,float x,float y,string text,Color fill){
      Box(g,R(x,y,15,15),4,fill,Color.Transparent);
      Write(g,text,10,R(x,y-.4f,15,15),true,true,255);
    }
    void DrawCalendar(Graphics g,DateTime now,string weather){
      DateTime today=now.Date,day=selected??today,first=FirstCell(day);
      Write(g,now.ToString("HH:mm"),44,R(32,20,178,64),false,false,255,"Segoe UI Light");
      Write(g,now.ToString("M月d日   dddd",Chinese),14,R(38,78,211,26),true,false,255);
      if(!String.IsNullOrWhiteSpace(weather)){
        using(var face=new Font("Microsoft YaHei UI",15*k,FontStyle.Bold,GraphicsUnit.Pixel)){
          float w=Math.Min(185,g.MeasureString(weather,face).Width/k+4);
          Weather.Draw(g,R(471-w-36,37,28,28),weather,now);
          Write(g,weather,15,R(471-w,33,w+5,35),true,false,255);
        }
      }else Write(g,"暂无天气数据",13,R(382,35,100,30),false,true,213);
      Write(g,ChineseDates.Lunar(today),12.5f,R(178,78,140,26),false,true,245);
      Write(g,ChineseDates.Term(today),12.5f,R(321,78,159,26),false,true,245,null,Frost);
      using(var p=new Pen(Color.FromArgb(53,255,255,255),Math.Max(1,k*.6f)))g.DrawLine(p,D(35),D(112),D(475),D(112));
      Drop(g,"假期",33,69);Drop(g,day.Year+"年",151,91);Drop(g,day.Month+"月",252,74);
      using(var pen=new Pen(Color.White,1.6f*k)){
        pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;
        g.DrawLines(pen,new[]{new Point(D(133),D(135)),new Point(D(128),D(140)),new Point(D(133),D(145))});
      }
      Arrow(g,346,140);
      Box(g,R(411,124,66,32),7,Color.FromArgb(39,139,218,255),Color.Transparent);
      Write(g,"今天",13,R(411,124,66,32),false,true,255,null,Frost);
      for(int col=0;col<7;col++)Write(g,"一二三四五六日"[col].ToString(),12,R(31+64*col,162,64,27),false,true,226,null,col>4?Rose:Color.White);
      for(int n=0;n<42;n++){
        var date=first.AddDays(n);
        int status=HolidayCalendar.Status(date);
        bool pick=day==date,nowCell=today==date,off=status>0,work=status<0;
        float x=31+n%7*64,y=189+n/7*50;
        bool same=day.Month==date.Month;
        int alpha=(same||off||work||nowCell)?255:110;
        Color color=pick||nowCell?Frost:work?Color.White:off||n%7>4?Rose:Color.White;
        if(pick||off||work||nowCell){
          Color fill=pick||nowCell?Color.FromArgb(62,53,165,255):off?Color.FromArgb(39,248,92,108):Color.FromArgb(26,211,232,255);
          Box(g,R(x+4,y+2,56,46),8,fill,pick?Color.FromArgb(220,142,213,255):Color.Transparent);
        }
        Write(g,date.Day.ToString(),17.5f,R(x+3,y+1,58,26),pick||nowCell,true,alpha,"Segoe UI",color);
        var caption=HolidayCalendar.Caption(date);
        Write(g,caption,caption.Length>3?10.3f:11.2f,R(x,y+24,64,21),false,true,(int)(alpha*.94f),null,color);
        if(nowCell)Badge(g,x+47,y,"今",Color.FromArgb(46,141,245));
        if(status!=0)Badge(g,nowCell?x+1:x+47,y,off?"休":"班",off?Color.FromArgb(228,64,81):Color.FromArgb(82,112,143));
      }
      Box(g,R(33,499,444,56),9,Color.FromArgb(50,8,24,45),Color.Transparent);
      string lunar=ChineseDates.Lunar(day);
      string festival=HolidayCalendar.Festival(day);
      string statusName=HolidayCalendar.Status(day)>0?"放假":HolidayCalendar.Status(day)<0?"调休上班":"";
      string solar=ChineseDates.TermOn(day);
      string note=String.Join("  ·  ",new[]{day.ToString("M月d日 dddd",Chinese),lunar,festival,festival.StartsWith(solar)?null:solar,statusName}.Where(v=>!String.IsNullOrEmpty(v)));
      Write(g,note,12.5f,R(45,502,421,25),true,false,255);
      string countdown=HolidayCalendar.Countdown(day);
      if(day!=today&&countdown.StartsWith("今天是"))countdown=day.ToString("M月d日")+"是"+countdown.Substring(3);
      Write(g,String.IsNullOrWhiteSpace(countdown)?ChineseDates.Term(day):countdown,11.8f,R(45,526,420,23),false,false,245,null,Frost);
    }
    void SelectDay(DateTime next,DateTime today,Action paint){
      if(next.Year<1902||next.Year>2099)return;
      selected=next.Date==today.Date?(DateTime?)null:next.Date;
      paint();
    }
    internal void Pick(Point p,DateTime today,Action paint){
      today=today.Date;
      DateTime day=selected??today;
      if(R(31,189,448,300).Contains(p)){
        for(int n=0;n<42;n++)if(Cell(n).Contains(p)){
          SelectDay(FirstCell(day).AddDays(n),today,paint);return;
        }
        return;
      }
      if(R(405,122,75,36).Contains(p)){SelectDay(today,today,paint);return;}
      if(R(111,122,37,36).Contains(p)){SelectDay(day.AddMonths(-1),today,paint);return;}
      if(R(330,122,37,36).Contains(p)){SelectDay(day.AddMonths(1),today,paint);return;}
      bool breaks=R(31,122,74,36).Contains(p),years=R(150,122,94,36).Contains(p);
      if(!breaks&&!years&&!R(250,122,78,36).Contains(p))return;
      if(choices!=null)choices.Dispose();
      var menu=choices=new ContextMenuStrip();
      Action<ToolStripItemCollection,string,DateTime,bool> add=(items,label,target,active)=>{
        var item=new ToolStripMenuItem(label){Checked=active};
        item.Click+=delegate{SelectDay(target,DateTime.Today,paint);};
        items.Add(item);
      };
      if(breaks){
        int year=day.Year;
        var periods=HolidayCalendar.Breaks(year);
        if(periods.Count==0)menu.Items.Add(new ToolStripMenuItem(year+" 年暂无安排"){Enabled=false});
        foreach(var pair in periods.OrderBy(r=>r.Value))
          add(menu.Items,pair.Key+"   "+pair.Value.ToString("M月d日"),pair.Value,day==pair.Value);
        foreach(int y in new[]{2025,2026,2027}){
          if(year==y)continue;
          var other=new ToolStripMenuItem(y+" 年假期");
          foreach(var pair in HolidayCalendar.Breaks(y).OrderBy(r=>r.Value))
            add(other.DropDownItems,pair.Key+"   "+pair.Value.ToString("M月d日"),pair.Value,false);
          menu.Items.Add(other);
        }
      }else if(years){
        int start=Math.Max(1902,Math.Min(2089,day.Year-5));
        for(int i=start;i<start+11;i++)add(menu.Items,i+" 年",day.AddYears(i-day.Year),i==day.Year);
      }else{
        for(int i=1;i<=12;i++)add(menu.Items,i+" 月",day.AddMonths(i-day.Month),i==day.Month);
      }
      GlassMenu.Style(menu);
      menu.Show(new Point(Bounds.X+D(breaks?33:years?151:252),Bounds.Y+D(160)));
    }
  }
}
