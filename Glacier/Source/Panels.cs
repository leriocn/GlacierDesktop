using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Glacier {
  // A host can own many unrelated windows, including the desktop and taskbar.
  // Always require a top-level class AND a matching shell process.
  internal sealed class Panels : IDisposable {
    internal const string Core="Windows.UI.Core.CoreWindow",Frame="ApplicationFrameWindow";
    const string Quick="ControlCenterWindow",Dashboard="WindowsDashboard",Cabinet="CabinetWClass";
    const string Volume="NativeHWNDHost",Dialog="#32770";
    const string Overflow="TopLevelWindowForOverflowXamlIsland",LegacyOverflow="NotifyIconOverflowWindow";
    const int Start=2,Settings=3,Control=8,Notifications=9,Widgets=10,Explorer=11,Mixer=12,Tray=13,Search=14;
    internal static readonly Dictionary<string,int> Classes=new Dictionary<string,int>{
      {Core,(1<<Start)|(1<<Search)|(1<<Settings)|(1<<Notifications)},
      {Frame,1<<Settings},{Quick,1<<Control},{Dashboard,1<<Widgets},{Cabinet,1<<Explorer},
      {Volume,1<<Mixer},{Dialog,1<<Mixer},{Overflow,1<<Tray},{LegacyOverflow,1<<Tray}
    };
    internal static int Mask(){
      var v=Transparency.Values;
      int mask=v[6]!=0&&v[Tray]>0?1<<Tray:0;
      if(v[7]!=0)foreach(int slot in Transparency.SystemSlots)
        if(v[slot]>0)mask|=1<<slot;
      return mask;
    }
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder b,int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int s);
    internal static string ClassOf(IntPtr h){
      var b=new StringBuilder(96);
      return GetClassName(h,b,b.Capacity)>0?b.ToString():"";
    }
    internal static int Pid(IntPtr h){
      int pid;
      return h!=IntPtr.Zero&&GetWindowThreadProcessId(h,out pid)!=0?pid:0;
    }
    internal static string Name(IntPtr h){
      int pid=Pid(h);
      if(pid==0)return "";
      try{using(var p=Process.GetProcessById(pid))return p.ProcessName;}catch{return "";}
    }
    internal static bool Visible(IntPtr h){
      int cloaked;
      return Shell.IsWindowVisible(h)&&!IsIconic(h)&&(DwmGetWindowAttribute(h,14,out cloaked,4)!=0||cloaked==0);
    }
    internal static int Slot(IntPtr h,string cls,out IntPtr settingsView){
      settingsView=IntPtr.Zero;
      var bounds=Shell.Bounds(h);
      if(bounds.Width<1||bounds.Height<1)return 0;
      if(cls==Core&&(bounds.Width<120||bounds.Height<90))return 0;
      string host=Name(h);
      switch(cls){
        case Core:
          if(host=="StartMenuExperienceHost")return Start;
          if(host=="SearchHost"||host=="SearchApp")return Search;
          if(host=="SystemSettings")return Settings;
          if(host=="ShellExperienceHost"){
            // The notification and calendar container can be as tall as
            // the monitor. Leave full-screen shell surfaces alone.
            var screen=Screen.FromHandle(h).Bounds;
            if(bounds.Width<screen.Width*.90||bounds.Height<screen.Height*.90)return Notifications;
          }
          break;
        case Frame:
          if(host=="ApplicationFrameHost"){
            settingsView=Shell.Find(h,Core);
            if(Name(settingsView)=="SystemSettings")return Settings;
          }
          break;
        case Quick:
          if(host=="ShellHost"||host=="ShellExperienceHost")return Control;
          break;
        case Dashboard:
          if(host=="WidgetBoard"||host=="Widgets")return Widgets;
          break;
        case Cabinet:
          if(string.Equals(host,"explorer",StringComparison.OrdinalIgnoreCase))return Explorer;
          break;
        case Overflow:
        case LegacyOverflow:
          if(string.Equals(host,"explorer",StringComparison.OrdinalIgnoreCase))return Tray;
          break;
        case Volume:
        case Dialog:
          if(string.Equals(host,"SndVol",StringComparison.OrdinalIgnoreCase))return Mixer;
          break;
      }
      return 0;
    }

    // These callbacks are delivered on the installing UI thread. Observe only
    // window lifecycle events; no injected code, input or accessibility reads.
    const uint Foreground=3,Show=0x8002,Hide=0x8003,Cloaked=0x8017,Uncloaked=0x8018;
    const uint OutOfContext=0,SkipOwnProcess=2,Root=2;
    delegate void WinEventProc(IntPtr hook,uint evt,IntPtr h,int obj,int child,uint thread,uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,WinEventProc proc,uint pid,uint tid,uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
    readonly NativeBackdrop backdrop=new NativeBackdrop();
    internal Func<Screen,Bitmap> Wallpaper{set{backdrop.Wallpaper=value;}}
    internal void WarmExplorer(){if(!disposed)backdrop.Warm(mask);}
    readonly WinEventProc callback;
    readonly IntPtr[] hooks=new IntPtr[3];
    readonly Timer retry=new Timer{Interval=16};
    readonly Dictionary<IntPtr,int> pending=new Dictionary<IntPtr,int>();
    bool disposed,busy,started;
    int mask;
    public Panels(){callback=Changed;retry.Tick+=Retry;}
    void Retry(object sender,EventArgs args){
      if(busy||disposed)return;
      busy=true;
      try{
        foreach(var handle in new List<IntPtr>(pending.Keys)){
          if(!Shell.IsWindow(handle)||!backdrop.Changed(handle,mask,false)||--pending[handle]<=0)
            pending.Remove(handle);
        }
      }catch(Exception e){pending.Clear();backdrop.Invalidate();Trace.WriteLine(e.Message);}
      finally{busy=false;if(pending.Count==0)retry.Stop();}
    }
    void Listen(){
      hooks[0]=SetWinEventHook(Foreground,Foreground,IntPtr.Zero,callback,0,0,OutOfContext|SkipOwnProcess);
      hooks[1]=SetWinEventHook(Show,Hide,IntPtr.Zero,callback,0,0,OutOfContext|SkipOwnProcess);
      hooks[2]=SetWinEventHook(Cloaked,Uncloaked,IntPtr.Zero,callback,0,0,OutOfContext|SkipOwnProcess);
      backdrop.PollMilliseconds=Array.IndexOf(hooks,IntPtr.Zero)<0?1500:300;
    }
    void Unlisten(){
      retry.Stop();pending.Clear();
      for(int i=0;i<hooks.Length;i++){
        if(hooks[i]!=IntPtr.Zero)UnhookWinEvent(hooks[i]);
        hooks[i]=IntPtr.Zero;
      }
      GC.KeepAlive(callback);
    }
    void Changed(IntPtr hook,uint evt,IntPtr h,int obj,int child,uint thread,uint time){
      if(disposed||mask==0||obj!=0||child!=0||h==IntPtr.Zero)return;
      if(busy){backdrop.Invalidate();return;}
      busy=true;
      try{
        var root=GetAncestor(h,Root);
        if(root!=h){
          // The Settings CoreWindow may arrive after its frame was shown.
          if(root==IntPtr.Zero||evt==Hide||evt==Cloaked||(mask&(1<<Settings))==0||
             ClassOf(h)!=Core||ClassOf(root)!=Frame)return;
          h=root;
        }
        if(backdrop.Changed(h,mask,evt==Hide||evt==Cloaked)){
          pending[h]=4;retry.Start();
        }else pending.Remove(h);
      }catch(Exception e){backdrop.Invalidate();Trace.WriteLine(e.Message);}
      finally{busy=false;}
    }
    public void Recheck(){
      if(disposed)return;
      started=true;
      int before=mask;
      mask=Mask();
      if(mask==0){Unlisten();backdrop.Clear();return;}
      if(before==0)Listen();
      busy=true;
      try{backdrop.Recheck(mask,mask&~before);}
      finally{busy=false;}
    }
    public void Clear(){
      started=false;mask=0;
      Unlisten();
      backdrop.Clear();
    }
    public void Dispose(){
      if(disposed)return;
      disposed=true;
      Clear();
      retry.Dispose();
    }
    public void Update(){
      if(disposed)return;
      if(!started){Recheck();return;}
      if(mask==0||busy)return;
      busy=true;
      try{backdrop.Update(mask);}
      finally{busy=false;}
    }
  }
}
