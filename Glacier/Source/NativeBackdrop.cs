using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Glacier {
  // Neither compositor backgrounds nor the Explorer wallpaper texture change
  // the host's extended style, per-window alpha, fonts or icon resources.
  internal sealed class NativeBackdrop {
    const int SystemBackdrop=38, Mica=2, Acrylic=3;
    const int ExStyle=-20, Layered=0x80000, NoRedirection=0x00200000;
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h,int index);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int size);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
    sealed class Record {
      internal string Class;
      internal int Pid,Slot,ViewPid,Original,Applied,Preference;
      internal IntPtr View;
      internal bool Owns,Yielded;
      internal ExplorerGlass Glass;
      internal void Release(){
        if(Glass!=null){Glass.Dispose();Glass=null;}
      }
    }
    readonly Dictionary<IntPtr,Record> ours=new Dictionary<IntPtr,Record>();
    readonly List<IntPtr> snapshot=new List<IntPtr>();
    DateTime nextWindows;
    internal int PollMilliseconds=1500;
    internal Func<Screen,Bitmap> Wallpaper;
    readonly ExplorerGlass.Cache textures=new ExplorerGlass.Cache();
    internal void Warm(int mask){
      if((mask&(1<<11))==0||Transparency.Values[11]!=2||SystemInformation.HighContrast){
        textures.Dispose();return;
      }
      textures.Warm(Wallpaper);
    }
    void PaintExplorer(IntPtr h,Record r){
      if(r.Slot!=11||r.Preference!=2||Wallpaper==null){
        r.Release();return;
      }
      try{
        if(r.Glass==null)r.Glass=new ExplorerGlass(h,textures,Wallpaper);
        r.Glass.Update();
      }catch(Exception e){
        r.Release();System.Diagnostics.Trace.WriteLine(e.Message);
      }
    }
    static bool Read(IntPtr h,out int value){
      return DwmGetWindowAttribute(h,SystemBackdrop,out value,4)==0&&value>=0&&value<=4;
    }
    static bool Same(IntPtr h,Record r){
      return Panels.Pid(h)==r.Pid&&Panels.ClassOf(h)==r.Class;
    }
    static bool Eligible(IntPtr h,int slot,int original){
      int style=GetWindowLongW(h,ExStyle);
      if((style&Layered)!=0)return false;
      // A transparent XAML island can occupy the whole work area even when
      // only a small popup is drawn inside it. Avoid frosting the empty space.
      if((style&NoRedirection)!=0&&original<2&&slot!=3&&slot!=11){
        var box=Shell.Bounds(h);var area=Screen.FromHandle(h).WorkingArea;
        if(box.Width>=area.Width*.96||box.Height>=area.Height*.96)return false;
      }
      return !SystemInformation.HighContrast;
    }
    static void Apply(IntPtr h,Record r,int current){
      r.Preference=Transparency.Values[r.Slot];
      int target=r.Preference==1?Mica:Acrylic;
      if(current==target)return;
      if(!Same(h,r)||!Eligible(h,r.Slot,r.Original)||
         DwmSetWindowAttribute(h,SystemBackdrop,ref target,4)!=0){r.Yielded=true;return;}
      r.Applied=target;r.Owns=target!=r.Original;
      int actual;
      if(Read(h,out actual)&&actual!=target){r.Owns=false;r.Yielded=true;}
    }
    void Add(IntPtr h,string cls,int mask){
      int pid=Panels.Pid(h);
      if(pid==0)return;
      IntPtr view;int slot=Panels.Slot(h,cls,out view),original;
      if(slot==0||(mask&(1<<slot))==0||!Read(h,out original)||!Eligible(h,slot,original))return;
      var r=new Record{Pid=pid,Class=cls,Slot=slot,Original=original,Applied=original,
                       View=view,ViewPid=Panels.Pid(view)};
      if(view!=IntPtr.Zero&&r.ViewPid==0)return;
      Apply(h,r,original);
      ours[h]=r;
      PaintExplorer(h,r);
    }
    void RefreshOne(IntPtr h,Record r,int mask){
      if(!Same(h,r)){r.Release();ours.Remove(h);return;}
      bool restore=(mask&(1<<r.Slot))==0||!Panels.Visible(h)||SystemInformation.HighContrast;
      if(!restore&&r.View!=IntPtr.Zero)
        restore=Shell.Find(h,Panels.Core)!=r.View||Panels.Pid(r.View)!=r.ViewPid;
      if(restore)r.Release();
      if(r.Yielded&&!r.Owns&&r.Preference==Transparency.Values[r.Slot]){
        if(restore)ours.Remove(h);
        else if(r.Slot==11&&r.Glass==null)PaintExplorer(h,r);
        return;
      }
      int now;
      if(!Read(h,out now))return;
      if(now!=r.Applied){
        // Windows or another owner changed the background. Don't fight it or
        // restore over its choice. A new user selection can start a new record.
        // Explorer sometimes resets its own caption when its first tab loads.
        // Leave that choice alone. The client texture has a separate lifetime.
        r.Owns=false;r.Yielded=true;r.Original=r.Applied=now;
      }
      if(restore){
        if(r.Owns&&now==r.Applied&&Same(h,r)){
          int value=r.Original;
          if(DwmSetWindowAttribute(h,SystemBackdrop,ref value,4)!=0)return;
        }
        ours.Remove(h);return;
      }
      if(Transparency.Values[r.Slot]!=r.Preference){
        if(!r.Owns)r.Original=r.Applied=now;
        r.Yielded=false;
        Apply(h,r,now);
        PaintExplorer(h,r);
      }else if(r.Slot==11&&r.Glass==null)PaintExplorer(h,r);
    }
    // Return true if Windows posted the event before the window was ready.
    internal bool Changed(IntPtr h,int mask,bool hiding){
      Record r;
      if(ours.TryGetValue(h,out r)){
        RefreshOne(h,r,mask);
        if(ours.ContainsKey(h)){
          return hiding;
        }
      }
      if(hiding)return false;
      string cls=Panels.ClassOf(h);
      int candidates;
      if(!Panels.Classes.TryGetValue(cls,out candidates)||(candidates&mask)==0)return false;
      // Some show events precede a window's first layout or DWM uncloaking.
      // Retry this HWND on the next frame, without delaying normal first paint.
      var box=Shell.Bounds(h);
      if(!Panels.Visible(h)||box.Width<1||box.Height<1||
         (cls==Panels.Core&&(box.Width<120||box.Height<90)))return true;
      Add(h,cls,mask);
      return cls==Panels.Frame&&!ours.ContainsKey(h);
    }
    void Scan(int slots){
      foreach(var entry in Panels.Classes){
        if((slots&entry.Value)==0)continue;
        IntPtr h=IntPtr.Zero;
        while((h=Shell.FindWindowEx(IntPtr.Zero,h,entry.Key,null))!=IntPtr.Zero)
          if(!ours.ContainsKey(h)&&Panels.Visible(h))Add(h,entry.Key,slots);
      }
    }
    void Refresh(int mask){
      if(ours.Count==0)return;
      snapshot.Clear();snapshot.AddRange(ours.Keys);
      foreach(var h in snapshot)RefreshOne(h,ours[h],mask);
    }
    internal void Invalidate(){nextWindows=DateTime.MinValue;}
    internal void Recheck(int mask,int newlyEnabled){
      Refresh(mask);
      if(newlyEnabled!=0)Scan(newlyEnabled);
      if((mask&(1<<11))==0||Transparency.Values[11]!=2)textures.Dispose();
    }
    internal void Update(int mask){
      foreach(var item in ours)
        if(item.Value.Glass!=null)PaintExplorer(item.Key,item.Value);
      if(DateTime.UtcNow<nextWindows)return;
      nextWindows=DateTime.UtcNow.AddMilliseconds(PollMilliseconds);
      Refresh(mask);
      Scan(mask);
    }
    internal void Clear(){Refresh(0);textures.Dispose();Invalidate();}
  }
}
