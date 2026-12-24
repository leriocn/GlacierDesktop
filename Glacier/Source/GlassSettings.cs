using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Glacier {
  internal sealed class GlassSettings : Form {
    static readonly int[] Limits=Transparency.Maximum;
    static readonly int[] Slots=JoinSlots();
    static int[] JoinSlots(){
      int[] slots=new int[Transparency.DesktopSlots.Length+Transparency.SystemSlots.Length];
      Transparency.DesktopSlots.CopyTo(slots,0);Transparency.SystemSlots.CopyTo(slots,Transparency.DesktopSlots.Length);return slots;
    }
    static readonly string[] Labels={"任务栏","桌面信息卡和搜索栏","开始菜单","Windows 设置","接管 Win 徽标键和开始按钮","任务栏玻璃效果","托盘面板","系统窗口","快速设置","通知与日历","小组件","文件资源管理器","音量合成器","托盘面板","系统搜索"};
    static readonly string[] Modes={"信息卡和搜索","极简桌面","原生桌面"};
    static readonly Color Blue=Color.FromArgb(39,145,250), Sky=Color.FromArgb(148,222,255),
      Ink=Color.White, Muted=Color.FromArgb(216,230,244);
    const TextFormatFlags LeftText=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.Left;
    readonly int[] defaults;
    int[] values;
    readonly Action<int[]> apply;
    readonly Action<int> setMode;
    readonly Action<bool> setLogin;
    readonly Action refresh;
    readonly Func<Screen,Bitmap> wallpaperFor;
    readonly Control[] sliders=new Control[Slots.Length];
    readonly Option[] tabs=new Option[3],toggles=new Option[5],layouts=new Option[3];
    readonly Option footer,minimize,close;
    int page,mode;
    bool starts,sizing,busy,pending,loaded;
    float scale=1;
    Bitmap plate;
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    int Px(int n){return (int)Math.Round(n*scale);}
    Rectangle R(int x,int y,int w,int h){return Rectangle.FromLTRB(Px(x),Px(y),Px(x+w),Px(y+h));}
    Font Face(float size,bool bold){return new Font("Microsoft YaHei UI",size*scale,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    public GlassSettings(int[] initial,int[] standard,Action<int[]> update,int desktopMode,Action<int> layout,bool startup,Action<bool> login,Action reload,Func<Screen,Bitmap> getWallpaper=null){
      wallpaperFor=getWallpaper;
      defaults=(int[])standard.Clone();values=(int[])initial.Clone();apply=update;
      setMode=layout;mode=desktopMode;setLogin=login;starts=startup;refresh=reload;
      Text="液态玻璃设置";AutoScaleMode=AutoScaleMode.None;
      FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;MaximizeBox=false;
      BackColor=Color.FromArgb(19,41,63);DoubleBuffered=true;
      tabs[0]=AddOption("常规",0,0,0);tabs[1]=AddOption("桌面效果",0,1,1);tabs[2]=AddOption("系统材质",0,2,2);
      for(int i=0;i<5;i++)toggles[i]=AddOption(i==4?"登录时启动":Labels[i+4],1,i+4,i+3);
      for(int i=0;i<3;i++)layouts[i]=AddOption(Modes[i],2,i,i+8);
      for(int i=0;i<Slots.Length;i++){
        int slot=Slots[i];
        sliders[i]=slot<2?(Control)new Slider(this,slot):new MaterialPicker(this,slot);
        sliders[i].TabIndex=i+3;
        Controls.Add(sliders[i]);
      }
      footer=AddOption("刷新图标和壁纸",3,0,14);
      minimize=AddOption("最小化",3,1,15);
      close=AddOption("关闭",3,2,16);CancelButton=close;
      SetPage(0);
      var area=Screen.FromPoint(Cursor.Position).WorkingArea;
      LayoutFor(96,area,true);
    }
    Option AddOption(string label,int kind,int index,int tab){
      var opt=new Option(this,label,kind,index,tab);Controls.Add(opt);return opt;
    }
    void SetPage(int value){
      page=value;
      for(int i=0;i<sliders.Length;i++)sliders[i].Visible=page==(i<Transparency.DesktopSlots.Length?1:2);
      foreach(var o in toggles)o.Visible=page==0;
      foreach(var o in layouts)o.Visible=page==0;
      footer.Text=footer.AccessibleName=page==0?"刷新图标和壁纸":"恢复本页默认";
      if(plate!=null)PaintPanel();
      Invalidate(true);
    }
    void Change(int index,int value){
      int next=Math.Max(0,Math.Min(Limits[index],value));
      if(values[index]==next)return;
      var copy=(int[])values.Clone();copy[index]=next;UpdateValues(copy);
    }
    void UpdateValues(int[] next){
      if(busy)return;
      busy=true;
      try{apply(next);values=next;}
      catch(Exception ex){
        foreach(var control in sliders)control.Capture=false;
        Problem(ex);
      }finally{busy=false;Invalidate(true);}
    }
    void Problem(Exception ex){
      MessageBox.Show(this,"未能应用设置。"+Environment.NewLine+ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
    }
    void Choose(int kind,int index){
      if(busy)return;
      try{
        if(kind==0){SetPage(index);return;}
        if(kind==1){
          if(index==8){setLogin(!starts);starts=!starts;}
          else Change(index,1-values[index]);
        }else if(kind==2){
          if(mode!=index){setMode(index);mode=index;}
        }else if(index==1)WindowState=FormWindowState.Minimized;
        else if(index==2){Close();return;}
        else if(page==0){refresh();RefreshBackdrop(true);}
        else{var next=(int[])values.Clone();foreach(int i in page==1?Transparency.DesktopSlots:Transparency.SystemSlots)next[i]=defaults[i];UpdateValues(next);}
        Invalidate(true);
      }catch(Exception ex){Problem(ex);}
    }
    protected override void OnLoad(EventArgs e){
      base.OnLoad(e);
      loaded=true;
      SyncFrame(true);
    }
    protected override void OnShown(EventArgs e){
      base.OnShown(e);
      ScheduleLayout();
    }
    void SyncFrame(bool center){
      if(!loaded||!IsHandleCreated||IsDisposed||Disposing||WindowState==FormWindowState.Minimized)return;
      var screen=Screen.FromHandle(Handle);
      LayoutFor(GetDpiForWindow(Handle),screen.WorkingArea,center);
    }
    void ScheduleLayout(){
      if(!loaded||pending||sizing||!IsHandleCreated||IsDisposed||Disposing)return;
      pending=true;
      BeginInvoke((MethodInvoker)delegate{pending=false;SyncFrame(false);});
    }
    protected override void OnClientSizeChanged(EventArgs e){base.OnClientSizeChanged(e);ScheduleLayout();}
    protected override void WndProc(ref Message m){
      base.WndProc(ref m);
      if(m.Msg==0x84&&m.Result==(IntPtr)1&&IsHandleCreated){
        Point p=PointToClient(Cursor.Position);
        if(p.Y<Px(56)&&p.X<Px(398))m.Result=(IntPtr)2;
      }
      if(m.Msg==0x2e0||m.Msg==0x232||m.Msg==0x7e||m.Msg==0x1a)ScheduleLayout();
    }
    void LayoutFor(uint dpi,Rectangle area,bool center){
      if(sizing||footer==null)return;
      sizing=true;SuspendLayout();
      try{
        scale=Math.Max(.5f,Math.Min(dpi==0?1f:dpi/96f,Math.Min((area.Width-32)/504f,(area.Height-32)/568f)));
        int w=Px(504),h=Px(568);
        int x=center?area.Left+(area.Width-w)/2:Math.Max(area.Left,Math.Min(Left,area.Right-w));
        int y=center?area.Top+(area.Height-h)/2:Math.Max(area.Top,Math.Min(Top,area.Bottom-h));
        Bounds=new Rectangle(x,y,w,h);
        scale=Math.Min(scale,Math.Min(ClientSize.Width/504f,ClientSize.Height/568f));
        for(int i=0;i<3;i++)tabs[i].Bounds=R(24+152*i,62,152,32);
        toggles[0].Bounds=R(22,112,460,68);
        for(int i=1;i<5;i++)toggles[i].Bounds=R(23,196+(i-1)*50,458,50);
        for(int i=0;i<3;i++)layouts[i].Bounds=R(36+144*i,449,144,37);
        for(int i=0;i<Transparency.DesktopSlots.Length;i++)sliders[i].Bounds=R(39,139+i*106,426,56);
        for(int i=0;i<Transparency.SystemSlots.Length;i++)
          sliders[i+Transparency.DesktopSlots.Length].Bounds=R(39+230*(i%2),125+84*(i/2),196,60);
        footer.Bounds=R(342,0,142,34);footer.Top=ClientSize.Height-Px(17)-footer.Height;
        minimize.Bounds=R(409,13,32,32);close.Bounds=R(452,13,32,32);
      }finally{ResumeLayout(false);sizing=false;}
      if(IsHandleCreated){
        WindowEdges.Round(this,Px(9));
        RefreshBackdrop();
      }
    }
    Rectangle lastRect;
    void RefreshBackdrop(bool force=false){
      if(sizing||WindowState==FormWindowState.Minimized||IsDisposed||Disposing||ClientSize.Width<2||ClientSize.Height<2)return;
      var src=RectangleToScreen(ClientRectangle);var screen=Screen.FromRectangle(src);
      if(!force&&lastRect==src&&baseGlass!=null)return;
      lastRect=src;
      src.Offset(-screen.Bounds.X,-screen.Bounds.Y);
      Bitmap image;
      if(wallpaperFor!=null)image=Lens.Make(wallpaperFor(screen),src,0,false,true);
      else using(var wallpaper=Shell.Wall(screen))image=Lens.Make(wallpaper,src,0,false,true);
      var old=baseGlass;baseGlass=image;if(old!=null)old.Dispose();
      PaintPanel();
    }
    Bitmap baseGlass;
    void PaintPanel(){
      if(baseGlass==null)return;
      var image=(Bitmap)baseGlass.Clone();
      using(var g=Graphics.FromImage(image)){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var wash=new LinearGradientBrush(ClientRectangle,Color.FromArgb(119,5,29,56),Color.FromArgb(158,3,19,36),59f))
          g.FillRectangle(wash,ClientRectangle);
        foreach(var rect in page==0?new[]{R(20,59,464,38),R(20,110,464,72),R(20,193,464,206),R(20,410,464,92)}:
                                     new[]{R(20,59,464,38),R(20,110,464,392)}){
          using(var shape=Board.Round(rect,Px(11)))
          using(var line=new Pen(Color.FromArgb(54,226,250,255),Math.Max(1,scale*.65f)))
          using(var fill=new LinearGradientBrush(rect,Color.FromArgb(43,213,240,255),Color.FromArgb(16,182,216,245),51f)){
            g.FillPath(fill,shape);g.DrawPath(line,shape);
          }
        }
        if(page!=0){
          using(var p=new Pen(Color.FromArgb(35,255,255,255))){
            for(int i=1;i<=(page==1?2:3);i++){
              int y=page==1?114+i*106:113+i*84;
              g.DrawLine(p,Px(39),Px(y),Px(465),Px(y));
            }
          }
        }
        if(page==0){
          using(var p=new Pen(Color.FromArgb(38,255,255,255)))for(int y=246;y<396;y+=50)g.DrawLine(p,Px(40),Px(y),Px(464),Px(y));
          using(var panel=Board.Round(R(34,447,436,41),Px(9)))using(var shade=new SolidBrush(Color.FromArgb(45,6,21,41)))g.FillPath(shade,panel);
        }
      }
      var old=plate;plate=image;if(old!=null)old.Dispose();Invalidate(true);
    }
    void Back(Graphics g,Control control){
      g.Clear(BackColor);
      if(plate!=null)g.DrawImageUnscaled(plate,-control.Left,-control.Top);
    }
    protected override void Dispose(bool disposing){
      if(disposing){
        if(plate!=null){plate.Dispose();plate=null;}
        if(baseGlass!=null){baseGlass.Dispose();baseGlass=null;}
      }
      base.Dispose(disposing);
    }
    protected override void OnPaint(PaintEventArgs e){
      var g=e.Graphics;
      if(plate!=null)g.DrawImageUnscaled(plate,0,0);
      g.SmoothingMode=SmoothingMode.AntiAlias;
      using(var title=Face(19,true))using(var head=Face(14,true))using(var detail=Face(12.5f,false)){
        TextRenderer.DrawText(g,Text,title,R(24,8,360,42),Ink,LeftText);
        if(page==0)TextRenderer.DrawText(g,"桌面布局",head,R(39,417,260,24),Sky,LeftText);
        else if(page==1){
          string hint=values[5]==0&&values[6]==0?"任务栏与托盘效果已关闭，可在常规中开启":values[5]==0?"任务栏效果已关闭，可在常规中开启":values[6]==0?"托盘效果已关闭，可在常规中开启":"向右拖动滑块，提高任务栏或桌面信息卡的透明度";
          TextRenderer.DrawText(g,hint,detail,R(39,449,426,35),Muted,LeftText);
        }else{
          string hint=values[7]==0?"系统窗口效果已关闭，可在常规中开启":"文件资源管理器选「玻璃」，整窗融合模糊壁纸";
          TextRenderer.DrawText(g,hint,detail,R(39,448,426,21),Muted,LeftText);
          TextRenderer.DrawText(g,"其他系统窗口只调整支持背景材质的区域",detail,R(39,469,426,21),Muted,LeftText);
        }
        int cy=footer.Top+footer.Height/2;
        using(var p=new Pen(Color.FromArgb(125,247,206),scale*1.65f)){
          p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
          g.DrawLines(p,new[]{new Point(Px(27),cy),new Point(Px(31),cy+Px(4)),new Point(Px(40),cy-Px(5))});
        }
        TextRenderer.DrawText(g,"更改立即生效并自动保存",detail,new Rectangle(Px(49),footer.Top,Px(272),footer.Height),Muted,LeftText);
      }
    }
    static GraphicsPath Rounded(RectangleF r,float radius){
      var path=new GraphicsPath();float d=radius*2;
      path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);
      path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
      path.CloseFigure();return path;
    }
    sealed class MaterialPicker : Control {
      static readonly string[] Names={"原样","云母","磨砂"};
      string Choice(int i){return index==11&&i==2?"玻璃":Names[i];}
      readonly GlassSettings host;
      readonly int index;
      int hover=-1;
      public MaterialPicker(GlassSettings owner,int slot){
        host=owner;index=slot;
        TabStop=true;BackColor=host.BackColor;
        AccessibleRole=AccessibleRole.Grouping;
        AccessibleDescription="使用方向键切换原样、云母或"+Choice(2)+"，空格键切换到下一项。";
        SetStyle(ControlStyles.Selectable|ControlStyles.Opaque|ControlStyles.UserPaint|
          ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        Describe();
      }
      void Describe(){
        string name=Labels[index]+"材质，"+Choice(host.values[index]);
        if(AccessibleName!=name)AccessibleName=name;
      }
      Rectangle Rail {
        get{
          int h=host.Px(34);
          if(index==13){
            int w=host.Px(207);
            return new Rectangle(Width-w,(Height-h)/2,w,h);
          }
          return new Rectangle(0,Height-h,Width,h);
        }
      }
      int Hit(Point p){
        Rectangle rail=Rail;
        return rail.Contains(p)?(p.X-rail.Left)*3/rail.Width:-1;
      }
      void Pick(int item){
        host.Change(index,item);
        Describe();Invalidate();
      }
      protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left)return;
        int item=Hit(e.Location);if(item<0)return;
        Focus();Pick(item);
      }
      protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        int item=Hit(e.Location);
        if(hover!=item){hover=item;Cursor=hover<0?Cursors.Default:Cursors.Hand;Invalidate();}
      }
      protected override void OnMouseLeave(EventArgs e){
        base.OnMouseLeave(e);hover=-1;Cursor=Cursors.Default;Invalidate();
      }
      protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
      protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
      protected override bool IsInputKey(Keys key){
        switch(key&Keys.KeyCode){
          case Keys.Home:case Keys.End:case Keys.Left:case Keys.Right:
          case Keys.Up:case Keys.Down:case Keys.Space:case Keys.Enter:return true;
          default:return base.IsInputKey(key);
        }
      }
      protected override void OnKeyDown(KeyEventArgs e){
        int n=host.values[index];
        switch(e.KeyCode){
          case Keys.Left:case Keys.Up:n=Math.Max(0,n-1);break;
          case Keys.Right:case Keys.Down:n=Math.Min(2,n+1);break;
          case Keys.Home:n=0;break;
          case Keys.End:n=2;break;
          case Keys.Space:case Keys.Enter:n=(n+1)%3;break;
          default:base.OnKeyDown(e);return;
        }
        e.SuppressKeyPress=true;Pick(n);
      }
      protected override void OnPaint(PaintEventArgs e){
        Describe();
        var g=e.Graphics;host.Back(g,this);g.SmoothingMode=SmoothingMode.AntiAlias;
        float s=host.scale;
        Rectangle rail=Rail;
        bool tray=index==13,focus=Focused&&ShowFocusCues;
        using(var title=host.Face(14.5f,false))
          TextRenderer.DrawText(g,Labels[index],title,host.R(0,tray?3:0,185,23),Ink,LeftText);
        if(tray)using(var detail=host.Face(12.5f,false))
          TextRenderer.DrawText(g,"选「原样」使用系统默认背景",detail,host.R(0,28,208,22),Muted,LeftText);
        var outer=new RectangleF(rail.X+s,rail.Y+s,rail.Width-2*s,rail.Height-2*s);
        using(var path=Rounded(outer,8*s))
        using(var shadow=new SolidBrush(Color.FromArgb(68,2,16,36)))
        using(var outline=new Pen(focus?Sky:Color.FromArgb(50,225,245,255),Math.Max(1,s*(focus?1.25f:.65f)))){
          g.FillPath(shadow,path);g.DrawPath(outline,path);
        }
        using(var regular=host.Face(13,false))
        using(var bold=host.Face(13,true))
        for(int i=0;i<3;i++){
          int x=rail.Left+(rail.Width*i+2)/3;
          int end=rail.Left+(rail.Width*(i+1)+2)/3;
          bool on=host.values[index]==i;
          var box=new RectangleF(x+2.6f*s,rail.Y+3*s,end-x-5.2f*s,rail.Height-6*s);
          if(on||hover==i){
            using(var path=Rounded(box,6*s))
            using(var fill=new LinearGradientBrush(box,on?Color.FromArgb(222,52,162,244):Color.FromArgb(45,220,240,255),
              on?Color.FromArgb(204,22,107,204):Color.FromArgb(25,185,220,255),62f))
            using(var pen=new Pen(Color.FromArgb(on?92:32,216,245,255),Math.Max(1,.65f*s))){
              g.FillPath(fill,path);g.DrawPath(pen,path);
            }
          }
          var text=Rectangle.FromLTRB(x,rail.Top,end,rail.Bottom);
          TextRenderer.DrawText(g,Choice(i),on?bold:regular,text,on||hover==i?Ink:Muted,LeftText|TextFormatFlags.HorizontalCenter);
        }
      }
    }

        private sealed class Slider : Control
        {
            private readonly GlassSettings host;
            private readonly int index;
            public Slider(GlassSettings form, int i)
            {
                host = form; index = i;
                TabIndex = i + 1;
                TabStop = true;
                AccessibleRole = AccessibleRole.Slider;
                AccessibleName = Labels[i];
                BackColor = host.BackColor;
                SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw | ControlStyles.UserPaint |
                    ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            }

            private void Seek(int x)
            {
                int margin = host.Px(10);
                double fraction = (x - margin) / (double)Math.Max(1, Width - 2 * margin);
                host.Change(index, (int)Math.Round(fraction * Limits[index]));
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left) return;
                Focus();
                Capture = e.Y >= host.Px(24);
                if (Capture) Seek(e.X);
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                Cursor = e.Y >= host.Px(24) || Capture ? Cursors.Hand : Cursors.Default;
                if (Capture && e.Button == MouseButtons.Left) Seek(e.X);
            }
            protected override void OnMouseUp(MouseEventArgs e) { Capture = false; base.OnMouseUp(e); }
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
            protected override bool IsInputKey(Keys keyData)
            {
                switch (keyData & Keys.KeyCode)
                {
                    case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down:
                    case Keys.Home: case Keys.End: case Keys.PageUp: case Keys.PageDown: return true;
                }
                return base.IsInputKey(keyData);
            }
            protected override void OnKeyDown(KeyEventArgs e)
            {
                int n = host.values[index];
                switch (e.KeyCode)
                {
                    case Keys.Right: case Keys.Up: n++; break;
                    case Keys.Left: case Keys.Down: n--; break;
                    case Keys.Home: n = 0; break;
                    case Keys.End: n = Limits[index]; break;
                    case Keys.PageUp: n += 5; break;
                    case Keys.PageDown: n -= 5; break;
                    default: base.OnKeyDown(e); return;
                }
                e.SuppressKeyPress = true;
                host.Change(index, n);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                host.Back(g,this);
                int value = host.values[index];
                Rectangle label = new Rectangle(0, 0, Width, host.Px(23));
                using (Font body = host.Face(14.5f, false))
                using (Font number = host.Face(14, true))
                {
                    TextRenderer.DrawText(g, Labels[index], body, label, Ink, LeftText);
                    TextRenderer.DrawText(g, value + "%", number, label, Sky, LeftText | TextFormatFlags.Right);
                }
                float s = host.scale, left = host.Px(10), right = Width - left, y = host.Px(39);
                float x = left + (right - left) * value / Limits[index];
                using (Pen track = new Pen(Color.FromArgb(61, 230, 245, 255), 5 * s))
                using (LinearGradientBrush fill = new LinearGradientBrush(new PointF(left, y), new PointF(right, y),
                    Color.FromArgb(91, 224, 245), Color.FromArgb(53, 154, 255)))
                using (Pen active = new Pen(fill, 5 * s))
                using (SolidBrush thumb = new SolidBrush(Blue))
                using (SolidBrush halo = new SolidBrush(Color.FromArgb(52, Blue)))
                {
                    track.StartCap = track.EndCap = active.StartCap = active.EndCap = LineCap.Round;
                    g.DrawLine(track, left, y, right, y);
                    if (value > 0) g.DrawLine(active, left, y, x, y);
                    if (Focused) g.FillEllipse(halo, x - 10 * s, y - 10 * s, 20 * s, 20 * s);
                    g.FillEllipse(thumb, x - 8 * s, y - 8 * s, 16 * s, 16 * s);
                    g.FillEllipse(Brushes.White, x - 6 * s, y - 6 * s, 12 * s, 12 * s);
                }
            }
        }


    sealed class Option:Button {
      readonly GlassSettings host;
      readonly int kind,index;
      bool hover;
      public Option(GlassSettings owner,string title,int type,int position,int tab){
        host=owner;kind=type;index=position;Text=AccessibleName=title;
        TabIndex=tab;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
        UseVisualStyleBackColor=false;Cursor=Cursors.Hand;
        SetStyle(ControlStyles.Opaque|ControlStyles.UserPaint|ControlStyles.ResizeRedraw|
          ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
        Click+=delegate{host.Choose(kind,index);};
      }
      protected override void OnMouseEnter(EventArgs e){hover=true;base.OnMouseEnter(e);Invalidate();}
      protected override void OnMouseLeave(EventArgs e){hover=false;base.OnMouseLeave(e);Invalidate();}
      protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;host.Back(g,this);g.SmoothingMode=SmoothingMode.AntiAlias;
        float s=host.scale;
        bool active=kind==0&&host.page==index||kind==2&&host.mode==index;
        bool focus=Focused&&ShowFocusCues;
        var box=new RectangleF(.7f,.7f,Width-1.4f,Height-1.4f);
        using(var shape=Rounded(box,8*s)){
          if(active||hover||kind==3){
            Color from=active?Color.FromArgb(184,53,164,243):Color.FromArgb(hover?50:21,222,242,255);
            Color to=active?Color.FromArgb(154,26,111,220):Color.FromArgb(hover?33:13,184,222,255);
            if(kind==3&&index==2&&hover)from=to=Color.FromArgb(205,216,67,81);
            using(var wash=new LinearGradientBrush(box,from,to,64f))g.FillPath(wash,shape);
          }
          if(active||focus||kind==3)
            using(var outline=new Pen(Color.FromArgb(focus?168:active?84:38,215,245,255),Math.Max(1,s*.7f)))g.DrawPath(outline,shape);
        }
        if(kind==1){DrawSwitch(g,s);return;}
        if(kind==3&&index>0){
          float x=Width*.5f,y=Height*.5f,a=5*s;
          using(var pen=new Pen(Ink,1.4f*s)){
            pen.StartCap=pen.EndCap=LineCap.Round;
            if(index==1)g.DrawLine(pen,x-a,y,x+a,y);
            else{g.DrawLine(pen,x-a,y-a,x+a,y+a);g.DrawLine(pen,x-a,y+a,x+a,y-a);}
          }
          return;
        }
        using(var face=host.Face(13.5f,active))
          TextRenderer.DrawText(g,Text,face,ClientRectangle,active||hover||kind==3?Ink:Muted,LeftText|TextFormatFlags.HorizontalCenter);
      }
      void DrawSwitch(Graphics g,float s){
        bool on=index==8?host.starts:host.values[index]!=0;
        bool primary=index==4;
        if(primary){
          var icon=new RectangleF(16*s,16*s,36*s,36*s);
          using(var shape=Rounded(icon,8*s))
          using(var blue=new LinearGradientBrush(icon,Color.FromArgb(61,185,255),Color.FromArgb(17,107,245),58f))
            g.FillPath(blue,shape);
          for(int y=0;y<2;y++)for(int x=0;x<2;x++)
            g.FillRectangle(Brushes.White,(25+x*10)*s,(25+y*10)*s,8*s,8*s);
          using(var sub=host.Face(12.5f,false))
            TextRenderer.DrawText(g,on?"单按 Win 键或点击开始按钮，打开应用中心":"已恢复 Windows 原生开始菜单",sub,host.R(64,35,316,23),Muted,LeftText);
        }
        using(var body=host.Face(14.5f,primary))
          TextRenderer.DrawText(g,Text,body,primary?host.R(64,9,320,24):host.R(17,0,335,50),Ink,LeftText);
        var track=new RectangleF(Width-61*s,(Height-23*s)/2,43*s,23*s);
        using(var path=Rounded(track,11.5f*s))
        using(var tint=new LinearGradientBrush(track,on?Color.FromArgb(57,180,255):Color.FromArgb(130,188,210,235),
                                                    on?Color.FromArgb(14,119,252):Color.FromArgb(108,157,181,210),90f))
          g.FillPath(tint,path);
        float cx=track.Left+s*(on?31.5f:11.5f),cy=Height*.5f;
        g.FillEllipse(Brushes.White,cx-9*s,cy-9*s,18*s,18*s);
      }
    }
  }
}
