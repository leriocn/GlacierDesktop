using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Glacier {
  sealed class Desktop : IDisposable {
    public List<Entry> Items=Catalog.Desktop();
    public Groups CatalogView;
    readonly Dictionary<string,Bitmap> icons=new Dictionary<string,Bitmap>();
    readonly Queue<Entry> ahead=new Queue<Entry>();
    readonly HashSet<int> prepared=new HashSet<int>();
    Task<List<Entry>> refreshing;
    public Bitmap Paper;
    readonly Dictionary<string,Bitmap> secondary=new Dictionary<string,Bitmap>();
    // Borrowed on the UI thread. Reload and monitor changes clear all screens.
    internal Bitmap WallpaperFor(Screen screen){
      if(screen.Primary)return Paper??(Paper=Shell.Wall(screen));
      Bitmap image;
      if(!secondary.TryGetValue(screen.DeviceName,out image))
        secondary[screen.DeviceName]=image=Shell.Wall(screen);
      return image;
    }
    public Board BoardView;
    public Surface Cards;
    readonly List<Surface> marks=new List<Surface>();
    void ClearMarks(){foreach(var layer in marks)layer.Dispose();marks.Clear();}
    public bool ShowBar=true,UseStart=true;
    bool previewBar,previewCard;
    // 0 = clock, calendar and search, 1 = wallpaper only, 2 = original Explorer layout.
    public int Mode {get;private set;}
    public float Scale=1;
    public Action ShowMenu;
    DateTime lastMinute,lastLoad;
    string signature="",backdrop="";
    public IntPtr Folder;
    internal Library library;
    IntPtr selectedBar;
    void SelectBar(IntPtr handle){
      selectedBar=handle;
      foreach(var pair in bars)if(pair.Value.Button!=null)pair.Value.Button.Select(pair.Key==handle);
    }
    readonly Dictionary<IntPtr,Bar> bars=new Dictionary<IntPtr,Bar>();
    Task<string> weatherRead;
    string weather;
    DateTime weatherNext,weatherSeen;
    sealed class Bar:IDisposable{
      public Surface Layer; public Rectangle Bounds;public string Id;
      public Bitmap Paper;public HubButton Button;public List<Rectangle> Buttons;
      public void Dispose(){if(Button!=null)Button.Dispose();if(Layer!=null)Layer.Dispose();if(Paper!=null)Paper.Dispose();}
    }
    public Desktop(){
      Mode=Math.Min(2,Math.Max(0,Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\GlacierDesktop","DesktopMode",0))));
      ReadApps();
    }
    void ReadApps(){
      AcceptApps(Catalog.AllApps());
    }
    void AcceptApps(List<Entry> apps){
      CatalogView=new Groups(Items,apps);lastLoad=DateTime.UtcNow;
      ahead.Clear();prepared.Clear();
      var recent=new HashSet<Entry>(RecentApps.Read(CatalogView));
      foreach(var app in recent)ahead.Enqueue(app);
      foreach(var app in CatalogView.All.Take(35))if(recent.Add(app))ahead.Enqueue(app);
      foreach(string group in CatalogView.Names){
        foreach(var entry in CatalogView.In(group)){
          if(recent.Add(entry))ahead.Enqueue(entry);
          if(ahead.Count>=60)return;
        }
      }
    }
    void Prepare(){
      if(library!=null&&!library.IsDisposed)return;
      if(refreshing!=null&&refreshing.IsCompleted){
        var task=refreshing;refreshing=null;
        if(task.Status==TaskStatus.RanToCompletion&&task.Result.Count!=0)AcceptApps(task.Result);
      }
      if(refreshing==null&&DateTime.UtcNow-lastLoad>TimeSpan.FromMinutes(2)){
        lastLoad=DateTime.UtcNow;
        refreshing=Task.Run(()=>Catalog.AllApps());
      }
      if(ahead.Count==0)return;
      if(prepared.Count==0)foreach(var h in Shell.Bars()){
        var area=Screen.FromHandle(h).WorkingArea;
        float u=Math.Min(Math.Max(.8f,Shell.GetDpiForWindow(h)/96f),Math.Min(area.Width/1132f,area.Height/743f));
        prepared.Add((int)Math.Round(54*u));
      }
      for(int n=0;n<2&&ahead.Count>0;n++){
        var item=ahead.Dequeue();
        foreach(int size in prepared)IconFor(item,size);
      }
    }
    public void ChangeMode(int value){
      if(value<0||value>2)return;
      Registry.SetValue(@"HKEY_CURRENT_USER\Software\GlacierDesktop","DesktopMode",value,RegistryValueKind.DWord);
      Mode=value;Refresh();
    }
    public Bitmap IconFor(Entry item,int size){
      string key=item.Path+"|"+size;Bitmap b;
      if(icons.TryGetValue(key,out b))return b;
      using(var src=item.LoadIcon(Math.Max(128,size)))b=AppArt.Render(src,size);
      icons.Add(key,b);return b;
    }
    public void Open(string name){OpenOn(name,Screen.FromPoint(Cursor.Position));}
    public void OpenOn(string name,Screen screen){
      if(library!=null&&!library.IsDisposed){
        if(name==Board.All&&Screen.FromHandle(library.Handle).DeviceName==screen.DeviceName){library.Dismiss();return;}
        library.Close();
      }
      if(Paper==null)Refresh();
      var wallpaper=WallpaperFor(screen);
      float scale=Scale;var bar=Shell.Bars().FirstOrDefault(h=>Screen.FromHandle(h).DeviceName==screen.DeviceName);
      if(bar!=IntPtr.Zero)scale=Math.Max(.8f,Shell.GetDpiForWindow(bar)/96f);
      Bar view;
      var edge=bar==IntPtr.Zero?Rectangle.Empty:Shell.Bounds(bar);
      var start=bars.TryGetValue(bar,out view)&&view.Button!=null?view.Button.Bounds:Rectangle.Empty;
      library=new Library(CatalogView,name==Board.All?null:name,wallpaper,screen,scale,IconFor,Changed,edge,start);
      library.FormClosed+=(sender,e)=>{if(ReferenceEquals(sender,library))SelectBar(IntPtr.Zero);};
      SelectBar(bar);
      library.Show();library.BringToFront();library.Activate();
    }
    static void Reset(ref Surface layer){if(layer!=null)layer.Dispose();layer=null;}
    void ClearBoard(){
      Reset(ref Cards);
      if(BoardView!=null)BoardView.Dispose();BoardView=null;
    }
    public void Clear(){
      ClearBoard();ClearMarks();
      foreach(var bar in bars.Values)bar.Dispose();bars.Clear();
      if(library!=null&&!library.IsDisposed)library.Close();
      if(Paper!=null)Paper.Dispose();Paper=null;
      foreach(var image in secondary.Values)image.Dispose();secondary.Clear();
      foreach(var b in icons.Values)b.Dispose();icons.Clear();
      signature="";
    }
    public void Dispose(){Clear();}
    public void Reload(){Clear();weatherNext=DateTime.MinValue;Items=Catalog.Desktop();ReadApps();Refresh();}
    public void PaintTime(){
      if(BoardView==null||Cards==null||Cards.Handle==IntPtr.Zero)return;
      lastMinute=DateTime.Now;
      using(var b=BoardView.Render(lastMinute,weather))Cards.Set(b,BoardView.Bounds.Location);
    }
    public void Preview(int index){if(index==0)previewBar=true;else if(index==1)previewCard=true;}
    public void ApplyPreview(){
      if(previewBar)UpdateBars();
      if(previewCard){previewCard=false;PaintTime();}
    }
    public void Time(){
      Prepare();
      if(Cards==null||Cards.Handle==IntPtr.Zero)return;
      if(previewCard){previewCard=false;PaintTime();}
      if(DateTime.Now.Minute!=lastMinute.Minute||DateTime.Now.Hour!=lastMinute.Hour||DateTime.Now.Date!=lastMinute.Date)PaintTime();
      if(weatherRead!=null&&weatherRead.IsCompleted){
        if(weatherRead.Status==TaskStatus.RanToCompletion&&!String.IsNullOrWhiteSpace(weatherRead.Result)){
          weatherSeen=DateTime.UtcNow;
          if(weather!=weatherRead.Result){weather=weatherRead.Result;PaintTime();}
        }else if(weather!=null&&DateTime.UtcNow-weatherSeen>TimeSpan.FromMinutes(20)){
          weather=null;PaintTime();
        }
        weatherRead=null;
      }
      if(weatherRead==null&&DateTime.UtcNow>=weatherNext){
        weatherNext=DateTime.UtcNow.AddSeconds(weather==null?15:120);
        weatherRead=Task.Run(()=>Weather.Read());
      }
    }
    public void Changed(string name){
      // Group edits are applied to the open library immediately.
      lastLoad=DateTime.UtcNow;
    }
    void Click(Point point,bool right){
      if(BoardView==null)return;
      if(right){if(ShowMenu!=null)ShowMenu();return;}
      var hit=BoardView.At(point);
      if(hit==Board.Today){
        BoardView.Pick(point,DateTime.Today,PaintTime);
      }else if(hit==Board.All)OpenOn(Board.All,Screen.PrimaryScreen);
    }
    public void Refresh(){
      var folder=Shell.Folder();var s=Screen.PrimaryScreen;
      string fresh=Shell.Stamp()+string.Join(";",Screen.AllScreens.Select(d=>d.Bounds+" "+d.WorkingArea))+"|"+Shell.GetDpiForWindow(folder);
      if(fresh!=backdrop||folder!=Folder){Clear();backdrop=fresh;Folder=folder;}
      if(Paper==null)Paper=Shell.Wall(s);
      if(folder==IntPtr.Zero)return;
      var top=Shell.GetParent(folder);if(top==IntPtr.Zero)return;
      Scale=Math.Max(.8f,Shell.GetDpiForWindow(folder)/96f);
      bool visible=Shell.IsWindowVisible(folder);
      var places=Shell.Places(folder,Items);
      string sig=Mode+"_"+visible+"_"+string.Join(";",places);
      if(sig==signature&&(Cards==null||Cards.Handle!=IntPtr.Zero)&&marks.All(m=>m.Handle!=IntPtr.Zero))return;
      var latest=Catalog.Desktop();
      if(!Items.Select(a=>a.Path).SequenceEqual(latest.Select(a=>a.Path))){
        if(library!=null&&!library.IsDisposed)library.Close();
        Items=latest;ReadApps();places=Shell.Places(folder,Items);
      }
      ClearMarks();ClearBoard();
      if(Mode==2){signature=sig;return;}
      if(Mode==0)BoardView=new Board(Paper,s.WorkingArea,Scale);
      if(visible){
        foreach(var monitor in Screen.AllScreens){
          if(!places.Any(q=>monitor.Bounds.IntersectsWith(q.Box)))continue;
          Rectangle cover;var paper=monitor.Primary?Paper:Shell.Wall(monitor);
          try{
            using(var bmp=Veil.Make(places,monitor,paper,out cover)){
              if(bmp!=null){
                var layer=new Surface(top,"DesktopFilter",false);marks.Add(layer);
                layer.Click=delegate(Point p,bool right){if(right&&ShowMenu!=null)ShowMenu();};
                layer.Set(bmp,cover.Location);
              }
            }
          }finally{if(paper!=Paper)paper.Dispose();}
        }
      }
      if(BoardView!=null){
        Cards=new Surface(top,"Cards",false);
        Cards.Click=Click;Cards.Hot=p=>BoardView!=null&&BoardView.At(p)!=null;
        PaintTime();
      }
      signature=sig;
    }
    Task<Dictionary<IntPtr,List<Rectangle>>> gathering;
    DateTime next=DateTime.MinValue;
    public void UpdateBars(){
      if(!ShowBar&&!UseStart){foreach(var b in bars.Values)b.Dispose();bars.Clear();next=DateTime.MinValue;return;}
      if(previewBar){
        previewBar=false;
        foreach(var pair in bars.ToList()){
          var b=pair.Value;b.Id=null;
          if(b.Buttons!=null)PaintBar(pair.Key,b.Buttons);
        }
      }
      if(gathering!=null){
        if(!gathering.IsCompleted)return;
        var finished=gathering;gathering=null;
        if(finished.Status==TaskStatus.RanToCompletion){
          var found=finished.Result;
          foreach(var key in bars.Keys.Where(k=>!found.ContainsKey(k)).ToList()){bars[key].Dispose();bars.Remove(key);}
          foreach(var t in found)PaintBar(t.Key,t.Value);
        }
      }
      if(DateTime.UtcNow<next)return;
      next=DateTime.UtcNow.AddMilliseconds(2100);
      gathering=Task.Run(()=>{
        var result=new Dictionary<IntPtr,List<Rectangle>>();
        foreach(var h in Shell.Bars()){
          try{result[h]=Shell.Buttons(h);}catch{result[h]=new List<Rectangle>();}
        }
        return result;
      });
    }
    void PaintBar(IntPtr h,List<Rectangle> buttons){
      if(!Shell.IsWindow(h))return;
      var box=Shell.Bounds(h); var s=Screen.FromHandle(h); var sb=s.Bounds;
      if(!sb.Contains(box)||box.Width<8||box.Height<8||Math.Min(box.Width,box.Height)>230)return;
      Bar bar;
      if(!bars.TryGetValue(h,out bar)||bar.Bounds!=box||bar.Layer.Handle==IntPtr.Zero){
        if(bar!=null)bar.Dispose();
        bar=new Bar{Bounds=box,Layer=new Surface(h,"Taskbar",true)};
        bars[h]=bar;
        Rectangle crop=box;crop.Offset(-sb.X,-sb.Y);
        bar.Paper=WallpaperFor(s).Clone(crop,PixelFormat.Format32bppPArgb);
      }
      if(buttons.Count==0&&bar.Id!=null)return;
      var side=BarArt.Position(box,sb);
      var sig=side+"|"+UseStart+"|"+ShowBar+"|"+Transparency.Values[0]+"|"+string.Join(";",buttons);
      if(sig==bar.Id)return;
      bar.Buttons=buttons;
      using(var image=ShowBar?BarArt.Paint(box.Size,bar.Paper,buttons,side):new Bitmap(box.Width,box.Height))bar.Layer.Set(image,box.Location);
      if(UseStart&&buttons.Count>0){
        var slot=Rectangle.Intersect(new Rectangle(Point.Empty,box.Size),buttons[0]);
        slot.Offset(box.Location);
        if(bar.Button==null)bar.Button=new HubButton(h,()=>OpenOn(Board.All,Screen.FromHandle(h)));
        bar.Button.Select(h==selectedBar);
        if(!slot.IsEmpty)bar.Button.Place(slot);
      }else if(bar.Button!=null){bar.Button.Dispose();bar.Button=null;}
      bar.Id=sig;
    }
  }
}
