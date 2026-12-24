using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Glacier {
  // One catalog backs the launcher, search results and desktop shortcuts.
  internal sealed class Library : Form {
    readonly Groups data;
    readonly List<Entry> recent;
    bool home;
    DateTime confirmClear;
    bool HomeVisible{get{return home&&String.IsNullOrWhiteSpace(query.Text);}}
    Rectangle ClearBox{get{return HomeVisible&&recent.Count>0&&scroll==0?R(945,85,85,35):Rectangle.Empty;}}
    readonly Func<Entry,int,Bitmap> icon;
    readonly Action<string> changed;
    readonly Bitmap glass;
    sealed class Backdrop { public Rectangle Source; public Bitmap Image; }
    static readonly ConditionalWeakTable<Bitmap,Backdrop> backdrops=new ConditionalWeakTable<Bitmap,Backdrop>();
    readonly float u;
    readonly Font title,head,regular,label,small;
    readonly TextBox query=new TextBox();
    readonly Rectangle field,cancel,exit,nav,grid,create;
    readonly List<Tile> tiles=new List<Tile>();
    readonly List<Heading> headings=new List<Heading>();
    readonly Timer toastTimer=new Timer{Interval=2200};
    readonly Timer outside=new Timer{Interval=16};
    readonly Rectangle startSlot;
    MouseButtons priorButtons;
    readonly Timer motion=new Timer{Interval=15};
    readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
    readonly Rectangle dock;
    readonly Point vector;
    bool closing;
    double progress;
    readonly ToolTip tip=new ToolTip{InitialDelay=530,ReshowDelay=280,AutoPopDelay=3000};
    class Tile { public Rectangle Rect; public Entry Item; public int Row,Col; }
    class Heading { public int Y,Count;public string Section; }
    const int Cols=7;
    int scroll,maxScroll,sideOffset,selected=-1,hover=-1,hoverNav=-1;
    bool editing,launching,drag,slider,keys;
    int press=-1,startY,startScroll;
    string current,toast;
    Point down,at;
    readonly Color white=Color.White,muted=Color.FromArgb(218,238,248,255);
    readonly Color[] palette={Color.FromArgb(90,229,189),Color.FromArgb(99,188,255),Color.FromArgb(165,155,255),Color.FromArgb(255,196,111),Color.FromArgb(187,216,234),Color.FromArgb(255,144,170),Color.FromArgb(156,229,236),Color.FromArgb(213,200,221)};
    [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern IntPtr SendMessageW(IntPtr h,int message,IntPtr w,string s);
    int D(float x){return (int)Math.Round(u*x);}
    Rectangle R(float x,float y,float w,float h){return new Rectangle(D(x),D(y),D(w),D(h));}
    Font F(float px,bool bold=false){return new Font("Microsoft YaHei UI",u*px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    Bitmap BackgroundFor(Bitmap wallpaper,Rectangle source){
      // Desktop reuses each screen's wallpaper until the wallpaper or display
      // changes. The cache follows its lifetime and never stores app contents.
      Backdrop cached=backdrops.GetValue(wallpaper,key=>new Backdrop());
      if(cached.Image!=null&&cached.Source==source)return (Bitmap)cached.Image.Clone();
      var image=Lens.Make(wallpaper,source,0,false,true);
      using(var g=Graphics.FromImage(image)){
        using(var tint=new SolidBrush(Color.FromArgb(76,4,18,33)))g.FillRectangle(tint,ClientRectangle);
        using(var tint=new SolidBrush(Color.FromArgb(43,2,14,33)))g.FillRectangle(tint,R(0,0,218,674));
      }
      if(cached.Image!=null)cached.Image.Dispose();
      cached.Image=image;cached.Source=source;
      return (Bitmap)image.Clone();
    }
    public Library(Groups groups,string filter,Bitmap wallpaper,Screen screen,float scale,Func<Entry,int,Bitmap> get,Action<string> updated,Rectangle bar=default(Rectangle),Rectangle start=default(Rectangle)){
      data=groups;icon=get;changed=updated;current=filter;
      recent=RecentApps.Read(data);home=filter==null;
      startSlot=start;
      outside.Tick+=delegate{CheckOutsidePress();};
      AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;
      ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;DoubleBuffered=true;
      BackColor=Color.FromArgb(29,53,69);Text="应用中心";
      var side=bar.IsEmpty?BarArt.Side.Bottom:BarArt.Position(bar,screen.Bounds);
      var area=UsableArea(screen.WorkingArea,bar,side);
      u=Math.Min(scale,Math.Min(area.Width/1132f,area.Height/743f));
      Size sz=R(0,0,1060,674).Size;
      dock=DockBounds(screen.Bounds,area,bar,start,sz,D(13));
      // Slide only through the gap to the taskbar. Changing the window region
      // every frame would force aliased edges and disable DWM corner clipping.
      vector=side==BarArt.Side.Left?new Point(area.Left-dock.Left,0):
             side==BarArt.Side.Right?new Point(area.Right-dock.Right,0):
             side==BarArt.Side.Top?new Point(0,area.Top-dock.Top):new Point(0,area.Bottom-dock.Bottom);
      Bounds=dock;
      if(SystemInformation.IsMenuAnimationEnabled)Opacity=.14;
      motion.Tick+=delegate{Animate();};
      var source=dock;source.Offset(-screen.Bounds.X,-screen.Bounds.Y);
      glass=BackgroundFor(wallpaper,source);
      title=F(20,true);head=F(16,true);regular=F(14);label=F(12);small=F(11.5f);
      field=R(319,18,434,39);cancel=R(718,24,26,26);exit=R(1000,19,36,36);
      nav=R(16,88,187,490);grid=R(234,79,799,538);create=R(16,593,187,46);
      query.Font=regular;query.BorderStyle=BorderStyle.None;
      query.ForeColor=Color.FromArgb(25,43,63);query.BackColor=Color.FromArgb(241,246,250);
      query.Width=field.Width-D(78);query.Left=field.Left+D(39);
      query.Top=field.Y+(field.Height-query.PreferredHeight)/2;
      query.AccessibleName="搜索应用和桌面文件";query.TabIndex=0;
      query.HandleCreated+=delegate{SendMessageW(query.Handle,0x1501,(IntPtr)1,"搜索应用和桌面文件");};
      query.TextChanged+=delegate{Rebuild();};
      Controls.Add(query);
      toastTimer.Tick+=delegate{toastTimer.Stop();toast=null;Invalidate();};
      Rebuild();Reveal();
    }
    public int VisibleEntries{get{return tiles.Count;}}
    void AddSection(string name,List<Entry> entries,ref int y,ref int row){
        headings.Add(new Heading{Y=y,Count=entries.Count,Section=name});
        y+=D(40);
        if(entries.Count==0){y+=D(43);return;}
        for(int j=0;j<entries.Count;j++){
          int col=j%Cols;var box=Rectangle.FromLTRB(grid.X+grid.Width*col/Cols,y,grid.X+grid.Width*(col+1)/Cols,y+D(113));
          tiles.Add(new Tile{Item=entries[j],Rect=box,Row=row,Col=col});
          if(col==Cols-1||j==entries.Count-1){row++;y+=D(114);}
        }
        y+=D(13);
    }
    void Rebuild(){
      tiles.Clear();headings.Clear();scroll=0;selected=hover=-1;keys=false;confirmClear=DateTime.MinValue;
      string[] terms=query.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
      int row=0,y=D(6);
      if(HomeVisible){
        AddSection("最近使用",recent,ref y,ref row);
        var rest=data.All.Except(recent).ToList();
        if(rest.Count!=0)AddSection("全部应用",rest,ref y,ref row);
      }else{
        IEnumerable<string> names=data.Names;
        if(terms.Length==0&&current!=null)names=new[]{current};
        if(terms.Length>0)names=names.OrderBy(n=>data.In(n).Any(e=>e.Name=="Windows 设置"&&terms.All(s=>e.Name.IndexOf(s,StringComparison.CurrentCultureIgnoreCase)>=0))?0:1);
        foreach(string name in names){
          var entries=data.In(name).Where(e=>terms.All(s=>AppNames.Matches(e,s))).ToList();
          if(terms.Length>0)entries=entries.OrderBy(e=>e.Name=="Windows 设置"?0:1).ToList();
          if(entries.Count!=0)AddSection(name,entries,ref y,ref row);
        }
      }
      maxScroll=Math.Max(0,y-grid.Height);if(tiles.Count>0)selected=0;Invalidate();
    }
    int NavCapacity { get{return Math.Max(1,nav.Height/D(43));} }
    void Reveal(){
      int i=home?0:current==null?1:data.Names.IndexOf(current)+2;
      sideOffset=Math.Max(0,Math.Min(Math.Max(0,data.Names.Count+2-NavCapacity),Math.Max(i-NavCapacity+1,Math.Min(sideOffset,i))));
    }
    void Choose(string name,bool useHome=false){
      home=useHome;current=name;query.Clear();Rebuild();Reveal();query.Focus();
    }
    void Notify(string s){toast=s;toastTimer.Stop();toastTimer.Start();Invalidate();}
    void Edited(string name){
      changed(name);Choose(name);Notify(name==null?"分组已更新":"已更新  ·  "+name);
    }
    void RightMenu(string name,Entry item){
      editing=true;
      try{GroupActions.Menu(this,data,name,item,Cursor.Position,Edited,delegate{editing=false;if(!IsDisposed)query.Focus();});}
      catch{editing=false;throw;}
    }
    void NewGroup(Entry e){
      editing=true;try{GroupActions.Create(this,data,e,Edited);}finally{editing=false;if(!IsDisposed)query.Focus();}
    }
    void MoveItem(Entry e,int group){
      if(group<2||group>data.Names.Count+1)return;
      var name=data.Names[group-2];if(e.Group==name)return;
      try{data.Move(e,name);Edited(name);}catch(Exception ex){Notify(ex.Message);}
    }
    void Launch(int i){
      if(launching||i<0||i>=tiles.Count)return;
      var item=tiles[i].Item;
      launching=true;Hide();
      try{if(item.Open())RecentApps.Remember(item);}finally{Close();}
    }
    internal static Rectangle UsableArea(Rectangle area,Rectangle bar,BarArt.Side side){
      // Auto-hide and non-standard taskbars may overlap the reported work area.
      var overlap=Rectangle.Intersect(area,bar);
      if(overlap.Width<=0||overlap.Height<=0)return area;
      if(side==BarArt.Side.Left&&overlap.Left==area.Left&&overlap.Width<area.Width/2)
        return Rectangle.FromLTRB(overlap.Right,area.Top,area.Right,area.Bottom);
      if(side==BarArt.Side.Right&&overlap.Right==area.Right&&overlap.Width<area.Width/2)
        return Rectangle.FromLTRB(area.Left,area.Top,overlap.Left,area.Bottom);
      if(side==BarArt.Side.Top&&overlap.Top==area.Top&&overlap.Height<area.Height/2)
        return Rectangle.FromLTRB(area.Left,overlap.Bottom,area.Right,area.Bottom);
      if(side==BarArt.Side.Bottom&&overlap.Bottom==area.Bottom&&overlap.Height<area.Height/2)
        return Rectangle.FromLTRB(area.Left,area.Top,area.Right,overlap.Top);
      return area;
    }
    internal static Rectangle DockBounds(Rectangle screen,Rectangle area,Rectangle bar,Rectangle start,Size sz,int pad){
      var side=bar.IsEmpty?BarArt.Side.Bottom:BarArt.Position(bar,screen);
      bool vertical=side==BarArt.Side.Left||side==BarArt.Side.Right;
      bool centred=!start.IsEmpty&&(vertical?start.Top-bar.Top>bar.Width*1.5:start.Left-bar.Left>bar.Height*1.5);
      int x=area.Left+pad,y=area.Top+pad;
      if(vertical&&centred)y=area.Top+(area.Height-sz.Height)/2;
      if(!vertical&&centred)x=area.Left+(area.Width-sz.Width)/2;
      if(side==BarArt.Side.Right)x=area.Right-pad-sz.Width;
      if(side==BarArt.Side.Bottom)y=area.Bottom-pad-sz.Height;
      return new Rectangle(Math.Max(area.Left,Math.Min(x,area.Right-sz.Width)),Math.Max(area.Top,Math.Min(y,area.Bottom-sz.Height)),sz.Width,sz.Height);
    }
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int button);
    // Only sample current mouse button states while the launcher is visible.
    // Control.MouseButtons can be stale for clicks routed to another thread.
    static MouseButtons PressedButtons(){
      MouseButtons b=MouseButtons.None;
      bool swapped=SystemInformation.MouseButtonsSwapped;
      if(GetAsyncKeyState(1)<0)b|=swapped?MouseButtons.Right:MouseButtons.Left;
      if(GetAsyncKeyState(2)<0)b|=swapped?MouseButtons.Left:MouseButtons.Right;
      if(GetAsyncKeyState(4)<0)b|=MouseButtons.Middle;
      if(GetAsyncKeyState(5)<0)b|=MouseButtons.XButton1;
      if(GetAsyncKeyState(6)<0)b|=MouseButtons.XButton2;
      return b;
    }
    // A click on a non-activating taskbar or desktop surface does not always
    // deactivate the form. Only consider the start of a new mouse press.
    internal static bool OutsidePress(Rectangle window,Rectangle trigger,Point cursor,
                                      MouseButtons previous,MouseButtons current,bool interacting){
      var down=current&~previous;
      if(interacting||down==MouseButtons.None||window.Contains(cursor))return false;
      // The Start surface already toggles the launcher on left button release.
      return down!=MouseButtons.Left||!trigger.Contains(cursor);
    }
    bool Interacting {get{return editing||drag||slider||press>=0||Capture||query.Capture;}}
    void CheckOutsidePress(){
      if(closing||launching||!Visible||IsDisposed||Disposing)return;
      var previous=priorButtons;
      priorButtons=PressedButtons();
      if((priorButtons&~previous)==MouseButtons.None)return;
      if(OutsidePress(Bounds,startSlot,Cursor.Position,previous,priorButtons,Interacting))Dismiss();
    }
    protected override void OnVisibleChanged(EventArgs e){
      base.OnVisibleChanged(e);
      if(!Visible||closing||launching||Disposing||IsDisposed){outside.Stop();return;}
      priorButtons=PressedButtons();
      outside.Start();
    }
    protected override void OnLoad(EventArgs e){
      base.OnLoad(e);
      if(Opacity<1)Location=new Point(dock.X+vector.X,dock.Y+vector.Y);
      WindowEdges.Round(this,D(9));
    }
    protected override void OnShown(EventArgs e){
      base.OnShown(e);SetForegroundWindow(Handle);Activate();query.Focus();
      if(Opacity<1){clock.Restart();Animate();motion.Start();}
    }
    void Animate(){
      double t=Math.Min(1,clock.Elapsed.TotalMilliseconds/(closing?110.0:165.0));
      progress=closing?1-t*t:1-Math.Pow(1-t,3.4);
      double part=1-progress;
      var pos=new Point(dock.X+(int)Math.Round(vector.X*part),dock.Y+(int)Math.Round(vector.Y*part));
      Location=pos;
      if(t<1){Opacity=closing?Math.Max(.01,progress):.14+.86*progress;return;}
      motion.Stop();
      if(closing){Close();return;}
      Opacity=1;AllowTransparency=false;
      WindowEdges.Round(this,D(9));
    }
    public void Dismiss(){
      if(closing||IsDisposed)return;
      outside.Stop();
      if(!SystemInformation.IsMenuAnimationEnabled||Opacity<.9){Close();return;}
      closing=true;clock.Restart();motion.Start();
    }
    protected override void OnDeactivate(EventArgs e){
      base.OnDeactivate(e);
      if(launching||closing||!IsHandleCreated||Disposing||Interacting)return;
      if((PressedButtons()&MouseButtons.Left)!=0&&startSlot.Contains(Cursor.Position))return;
      BeginInvoke((MethodInvoker)delegate{
        if(!IsDisposed&&Visible&&!closing&&!launching&&!Interacting&&!ContainsFocus&&ActiveForm!=this)Dismiss();
      });
    }
    Rectangle At(Tile t){var r=t.Rect;r.Offset(0,grid.Top-scroll);return r;}
    int Hit(Point p){if(!grid.Contains(p))return -1;return tiles.FindIndex(x=>At(x).Contains(p));}
    int NavHit(Point p){
      if(!nav.Contains(p))return -1;
      int local=(p.Y-nav.Top)/D(43);int n=sideOffset+local;
      return n<=data.Names.Count+1&&local<NavCapacity?n:-1;
    }
    void ScrollTo(int y){scroll=Math.Max(0,Math.Min(y,maxScroll));hover=-1;tip.SetToolTip(this,null);Invalidate();}
    void SelectApp(int index){
      if(tiles.Count==0)return;
      keys=true;selected=Math.Max(0,Math.Min(tiles.Count-1,index));
      var r=tiles[selected].Rect;
      if(r.Top<scroll)ScrollTo(r.Top-D(40));else if(r.Bottom>scroll+grid.Height)ScrollTo(r.Bottom-grid.Height);
      Invalidate();
    }
    void StepRow(int delta){
      if(selected<0)return;
      var t=tiles[selected];
      int next=tiles.FindLastIndex(q=>q.Row==t.Row+delta&&q.Col<=t.Col);
      if(next>=0)SelectApp(next);
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k){
      switch(k){
        case Keys.Escape: if(query.Text.Length>0)query.Clear();else Dismiss();return true;
        case Keys.Enter:Launch(selected);return true;
        case Keys.Up:StepRow(-1);return true;
        case Keys.Down:StepRow(1);return true;
        case Keys.Left:if(query.TextLength==0){SelectApp(selected-1);return true;}break;
        case Keys.Right:if(query.TextLength==0){SelectApp(selected+1);return true;}break;
        case Keys.Tab:SelectApp(selected+1);return true;
        case Keys.Shift|Keys.Tab:SelectApp(selected-1);return true;
        case Keys.PageUp:SelectApp(selected-Cols*4);return true;
        case Keys.PageDown:SelectApp(selected+Cols*4);return true;
        case Keys.Control|Keys.F:query.Focus();query.SelectAll();return true;
        case Keys.Control|Keys.N:NewGroup(null);return true;
        case Keys.F2:if(current!=null)RightMenu(current,null);return true;
      }
      return base.ProcessCmdKey(ref m,k);
    }
    protected override void OnMouseWheel(MouseEventArgs e){
      if(nav.Contains(e.Location)){
        sideOffset=Math.Max(0,Math.Min(data.Names.Count+2-NavCapacity,sideOffset-Math.Sign(e.Delta)*2));Invalidate();
      }else ScrollTo(scroll-Math.Sign(e.Delta)*D(114));
      base.OnMouseWheel(e);
    }
    Rectangle Thumb(){
      if(maxScroll==0)return Rectangle.Empty;
      int h=Math.Max(D(32),(int)((double)grid.Height*grid.Height/(grid.Height+maxScroll)));
      return new Rectangle(D(1042),grid.Y+(int)((double)scroll*(grid.Height-h)/maxScroll),D(5),h);
    }
    protected override void OnMouseDown(MouseEventArgs e){
      base.OnMouseDown(e);
      at=down=e.Location;int i=Hit(at),n=NavHit(at);
      if(e.Button==MouseButtons.Right){
        if(i>=0)RightMenu(tiles[i].Item.Group,tiles[i].Item);
        else if(n>1)RightMenu(data.Names[n-2],null);
        else if(n>=0)RightMenu(null,null);
        else RightMenu(current,null);
        return;
      }
      if(e.Button!=MouseButtons.Left)return;
      if(maxScroll>0&&Rectangle.Inflate(Thumb(),D(6),0).Contains(at)){
        slider=true;startY=e.Y;startScroll=scroll;Capture=true;return;
      }
      if(i>=0){press=i;Capture=true;}
    }
    protected override void OnMouseMove(MouseEventArgs e){
      base.OnMouseMove(e);at=e.Location;
      if(slider){ScrollTo(startScroll+(int)((at.Y-startY)*(double)maxScroll/(grid.Height-Thumb().Height)));return;}
      if(press>=0&&!drag&&Math.Abs(at.X-down.X)+Math.Abs(at.Y-down.Y)>D(6)){
        drag=true;tip.SetToolTip(this,null);
      }
      int n=NavHit(at),i=Hit(at);
      if(drag){hoverNav=n;Cursor=n>1||create.Contains(at)?Cursors.Hand:Cursors.SizeAll;Invalidate();return;}
      Cursor=i>=0||n>=0||exit.Contains(at)||create.Contains(at)||cancel.Contains(at)||ClearBox.Contains(at)?Cursors.Hand:Cursors.Default;
      if(hover!=i||hoverNav!=n){
        hover=i;hoverNav=n;
        tip.SetToolTip(this,i>=0?AppNames.Title(tiles[i].Item):n>1?data.Names[n-2]:null);
        Invalidate();
      }
    }
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);if(!drag){hoverNav=hover=-1;Invalidate();}}
    protected override void OnMouseUp(MouseEventArgs e){
      base.OnMouseUp(e);
      if(e.Button!=MouseButtons.Left)return;
      int i=press;press=-1;bool moved=drag;drag=false;Capture=false;
      if(slider){slider=false;return;}
      var p=e.Location;int n=NavHit(p);
      if(moved&&i>=0&&i<tiles.Count){
        var app=tiles[i].Item;
        if(create.Contains(p))NewGroup(app);else MoveItem(app,n);
        Cursor=Cursors.Default;Invalidate();return;
      }
      if(i>=0){if(Hit(p)==i)Launch(i);return;}
      if(exit.Contains(p)){Dismiss();return;}
      if(cancel.Contains(p)&&query.TextLength!=0){query.Clear();query.Focus();return;}
      if(create.Contains(p)){NewGroup(null);return;}
      if(n>=0){Choose(n<2?null:data.Names[n-2],n==0);return;}
      if(ClearBox.Contains(p)&&ClearBox.Contains(down)){
        if(DateTime.UtcNow>confirmClear){
          confirmClear=DateTime.UtcNow.AddMilliseconds(2200);
          Notify("再次点击即可清空最近使用记录，应用会保留");
        }else{
          RecentApps.Clear();recent.Clear();Rebuild();Notify("最近使用记录已清空");
        }
        return;
      }
      if(field.Contains(p))query.Focus();
    }
    void Txt(Graphics g,string text,Font f,Rectangle box,Color color,StringAlignment align=StringAlignment.Near,bool wrap=false){
      using(var format=new StringFormat{Alignment=align,LineAlignment=wrap?StringAlignment.Near:StringAlignment.Center,
         Trimming=StringTrimming.EllipsisCharacter,FormatFlags=wrap?StringFormatFlags.LineLimit:StringFormatFlags.NoWrap})
      using(var b=new SolidBrush(color))g.DrawString(text,f,b,box,format);
    }
    void Fill(Graphics g,Rectangle box,int radius,Color c){
      using(var p=Board.Round(box,D(radius)))using(var b=new SolidBrush(c))g.FillPath(b,p);
    }
    void Cross(Graphics g,Rectangle r,Color color,bool plus){
      int x=r.Left+r.Width/2,y=r.Top+r.Height/2,k=D(plus?6:5);
      using(var p=new Pen(color,Math.Max(1,u*1.7f))){
        p.StartCap=p.EndCap=LineCap.Round;
        if(plus){g.DrawLine(p,x-k,y,x+k,y);g.DrawLine(p,x,y-k,x,y+k);}
        else{g.DrawLine(p,x-k,y-k,x+k,y+k);g.DrawLine(p,x-k,y+k,x+k,y-k);}
      }
    }
    protected override void OnPaint(PaintEventArgs e){
      var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
      g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImageUnscaled(glass,0,0);
      using(var p=new Pen(Color.FromArgb(48,white),Math.Max(1,u*.63f))){
        g.DrawLine(p,D(218),0,D(218),Height);
        g.DrawLine(p,D(246),D(72),D(1032),D(72));
        g.DrawLine(p,D(246),D(625),D(1032),D(625));
      }
      Txt(g,"应用中心",title,R(27,17,167,42),white);
      Fill(g,field,10,query.BackColor);
      HubArt.Search(g,R(332,29,17,17),false);
      if(query.TextLength!=0)Cross(g,cancel,Color.FromArgb(90,104,118),false);
      using(var b=new SolidBrush(Color.FromArgb(30,white)))g.FillEllipse(b,exit);
      Cross(g,exit,white,false);
      Txt(g,"共 "+data.All.Count+" 项",small,R(818,19,159,36),muted,StringAlignment.Far);
      for(int i=sideOffset;i<Math.Min(sideOffset+NavCapacity,data.Names.Count+2);i++){
        var box=new Rectangle(nav.Left,nav.Top+(i-sideOffset)*D(43),nav.Width,D(39));
        string name=i==0?"最近使用":i==1?"全部应用":data.Names[i-2];
        bool active=query.TextLength==0&&(i==0?home:i==1?!home&&current==null:current==name);
        if(active||i==hoverNav){
          Fill(g,box,9,drag&&hoverNav==i&&i>1?Color.FromArgb(164,34,143,232):Color.FromArgb(active?48:25,white));
        }
        int sy=box.Top+box.Height/2;
        if(i==0){
          int cx=box.Left+D(21),r=D(7);
          using(var pen=new Pen(white,Math.Max(1,u*1.35f))){
            pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
            g.DrawEllipse(pen,cx-r,sy-r,r*2,r*2);
            g.DrawLines(pen,new[]{new Point(cx,sy-D(4)),new Point(cx,sy),new Point(cx+D(3),sy+D(2))});
          }
        }else if(i==1){
          for(int k=0;k<4;k++)Fill(g,new Rectangle(box.X+D(14+8*(k%2)),sy-D(7)+D(8*(k/2)),D(6),D(6)),1,white);
        }else{
          var color=palette[(i-2)%palette.Length];
          using(var b=new SolidBrush(color))g.FillEllipse(b,new Rectangle(box.Left+D(16),sy-D(4.5f),D(9),D(9)));
        }
        Txt(g,name,regular,new Rectangle(box.Left+D(37),box.Top,D(111),box.Height),white);
        Txt(g,(i==0?recent.Count:i==1?data.All.Count:data.In(name).Count).ToString(),small,
          new Rectangle(box.Right-D(47),box.Top,D(36),box.Height),muted,StringAlignment.Far);
      }
      if(sideOffset>0||data.Names.Count+2>NavCapacity)
        Txt(g,"滚动查看更多分组",small,R(27,563,176,23),muted);
      Fill(g,create,9,Color.FromArgb(drag?55:24,white));
      Cross(g,R(24,599,34,34),white,true);Txt(g,"新建分组",regular,R(60,597,132,38),white);
      var save=g.Save();g.SetClip(grid);
      foreach(var h in headings){
        int y=grid.Top+h.Y-scroll;
        if(y<grid.Top-D(40)||y>=grid.Bottom)continue;
        string s=h.Section;
        Txt(g,s,head,new Rectangle(grid.Left+D(10),y,D(606),D(35)),white);
        if(HomeVisible&&h==headings[0]){
          if(recent.Count==0)Txt(g,"从应用中心打开的应用会显示在这里",label,new Rectangle(grid.Left+D(10),y+D(35),D(680),D(32)),muted);
          else if(!ClearBox.IsEmpty)Txt(g,DateTime.UtcNow<=confirmClear?"确认清空":"清空记录",label,ClearBox,Color.FromArgb(169,225,255),StringAlignment.Center);
        }else if(!HomeVisible)
          Txt(g,h.Count+" 个",small,new Rectangle(grid.Right-D(117),y,D(103),D(35)),muted,StringAlignment.Far);
      }
      int size=D(54);
      for(int i=0;i<tiles.Count;i++){
        var t=tiles[i];var r=At(t);
        if(!r.IntersectsWith(grid)||!r.IntersectsWith(e.ClipRectangle))continue;
        if((hover==i&&!drag)||(selected==i&&keys))Fill(g,Rectangle.Inflate(r,-D(3),-D(2)),10,Color.FromArgb(37,white));
        var image=icon(t.Item,size);
        if(image!=null)g.DrawImageUnscaled(image,r.Left+(r.Width-size)/2,r.Top+D(6));
        Txt(g,AppNames.Title(t.Item),label,new Rectangle(r.Left+D(3),r.Top+D(65),r.Width-D(6),D(44)),white,StringAlignment.Center,true);
      }
      if(tiles.Count==0)Txt(g,query.TextLength!=0?"没有找到匹配的应用":"将应用拖到左侧分组，或右键选择移动",regular,grid,muted,StringAlignment.Center);
      g.Restore(save);
      if(maxScroll>0)Fill(g,Thumb(),2,Color.FromArgb(111,white));
      Txt(g,toast??(drag?"松开鼠标，移入目标分组":"拖到左侧分组即可移动应用，右键可编辑分组"),small,R(245,631,548,29),muted);
      Txt(g,"Enter  打开      Esc  收回",small,R(794,631,233,29),muted,StringAlignment.Far);
      if(drag&&press>=0&&press<tiles.Count)g.DrawImageUnscaled(icon(tiles[press].Item,D(36)),at.X+D(7),at.Y+D(7));
    }
    protected override void Dispose(bool disposing){
      if(disposing){
        outside.Dispose();motion.Dispose();tip.Dispose();toastTimer.Dispose();
        if(glass!=null)glass.Dispose();
        foreach(var f in new[]{title,head,regular,label,small})if(f!=null)f.Dispose();
      }
      base.Dispose(disposing);
    }
  }
}
