using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
[assembly:AssemblyTitle("液态玻璃桌面")]
[assembly:AssemblyProduct("液态玻璃桌面")]
[assembly:AssemblyVersion("1.6.3.0")]
[assembly:AssemblyFileVersion("1.6.3.0")]
namespace Glacier {
 sealed class Session : ApplicationContext {
    readonly EventWaitHandle quit,open;
    readonly Desktop desk=new Desktop();
    readonly Panels panel=new Panels();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=180};
    readonly System.Windows.Forms.Timer preview=new System.Windows.Forms.Timer{Interval=32};
    readonly Icon symbol=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    DateTime next;
    GlassSettings settings;
    StartShortcut shortcut;
    void Takeover(bool enabled){
      if(enabled&&shortcut==null)shortcut=new StartShortcut(()=>desk.Open(Board.All));
      if(!enabled&&shortcut!=null){shortcut.Dispose();shortcut=null;}
      desk.UseStart=enabled;
    }
    void ApplyEffects(int[] values){
      desk.ShowBar=values[5]!=0;
      panel.Recheck();
    }
    void ApplySettings(int[] values){
      bool before=desk.UseStart, should=values[4]!=0;
      bool bars=values[0]!=Transparency.Values[0],cards=values[1]!=Transparency.Values[1];
      bool rebuild=before!=should||desk.ShowBar!=(values[5]!=0);
      bool panels=false;
      for(int i=2;i<values.Length;i++)if(i!=4&&i!=5&&values[i]!=Transparency.Values[i])panels=true;
      try{
        // Check that routing can be enabled before committing the preference.
        if(!before&&should)Takeover(true);
        Transparency.Save(values);
      }catch{
        if(desk.UseStart!=before)Takeover(before);
        throw;
      }
      if(before&&!should)Takeover(false);
      desk.ShowBar=values[5]!=0;
      if(panels)panel.Recheck();
      if(bars||rebuild)desk.Preview(0);
      if(cards)desk.Preview(1);
      if(bars||cards)preview.Start();
      if(rebuild)try{desk.UpdateBars();}catch(Exception e){desk.Preview(0);Warn(e);}
    }
    bool busy;
    const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Key="GlacierDesktop";
    static string Launch{get{return "\""+Application.ExecutablePath+"\"";}}
    static bool Starts(){return string.Equals(Registry.GetValue("HKEY_CURRENT_USER\\"+Run,Key,"") as string,Launch,StringComparison.OrdinalIgnoreCase);}
    static void Login(bool enabled){
      using(var reg=Registry.CurrentUser.CreateSubKey(Run)){
        if(reg.GetValue(Key)!=null&&!Starts())throw new IOException("同名启动项已被其他程序使用。");
        if(enabled)reg.SetValue(Key,Launch,RegistryValueKind.String);else reg.DeleteValue(Key,false);
      }
    }
    void Warn(Exception ex){
      tray.ShowBalloonTip(2400,"液态玻璃桌面",ex.Message,ToolTipIcon.Info);
    }
    void OpenSettings(){
      if(settings!=null&&!settings.IsDisposed){
        settings.WindowState=FormWindowState.Normal;settings.BringToFront();settings.Activate();return;
      }
      settings=new GlassSettings(Transparency.Values,Transparency.Defaults,ApplySettings,
        desk.Mode,desk.ChangeMode,Starts(),Login,desk.Reload,desk.WallpaperFor);
      settings.Show();settings.Activate();
    }
    public Session(EventWaitHandle q,EventWaitHandle show){
      quit=q;open=show;
      menu.Items.Add("打开应用中心",null,delegate{desk.Open(Board.All);});
      menu.Items.Add("设置",null,delegate{OpenSettings();});
      menu.Items.Add(new ToolStripSeparator());
      menu.Items.Add("退出并恢复桌面",null,delegate{ExitThread();});
      GlassMenu.Style(menu);
      tray.Icon=symbol;tray.Text="液态玻璃桌面";tray.ContextMenuStrip=menu;
      tray.MouseDoubleClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)desk.Open(Board.All);};
      desk.ShowMenu=delegate{menu.Show(Cursor.Position);};
      tray.Visible=true;
      ApplyEffects(Transparency.Values);
      try{Takeover(Transparency.Values[4]==1);}
      catch(Exception e){Takeover(false);Transparency.Values[4]=0;Warn(e);}
      preview.Tick+=delegate{
        preview.Stop();
        try{desk.ApplyPreview();}catch(Exception e){Trace.WriteLine(e.Message);}
      };
      timer.Tick+=Tick;timer.Start();
    }
    void Tick(object sender,EventArgs args){
      if(busy)return;
      busy=true;
      try{
        if(quit.WaitOne(0)){ExitThread();return;}
        if(DateTime.UtcNow>=next){
          next=DateTime.UtcNow.AddSeconds(4);
          try{desk.Refresh();}catch(Exception e){Trace.WriteLine(e.Message);}
            try{
              panel.Wallpaper=desk.WallpaperFor;
              panel.WarmExplorer();
            }catch(Exception e){Trace.WriteLine(e.Message);}
        }
        try{panel.Update();}catch(Exception e){panel.Clear();Trace.WriteLine(e.Message);}
        if(desk.Paper==null)return;
        if(open.WaitOne(0))desk.Open(Board.All);
        try{desk.Time();desk.UpdateBars();}catch(Exception e){Trace.WriteLine(e.Message);}
      }finally{busy=false;}
    }
    protected override void Dispose(bool disposing){
      if(disposing){
        preview.Dispose();timer.Stop();timer.Dispose();if(settings!=null&&!settings.IsDisposed)settings.Dispose();
        if(shortcut!=null)shortcut.Dispose();
        tray.Visible=false;tray.Dispose();menu.Dispose();
        panel.Dispose();desk.Dispose();symbol.Dispose();
      }
      base.Dispose(disposing);
    }
    [STAThread] static int Main(string[] args){
      bool owner;
      using(var single=new Mutex(true,@"Local\GlacierDesktop.Instance.v1",out owner))
      using(var quit=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\GlacierDesktop.Quit.v1"))
      using(var open=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\GlacierDesktop.Show.v1")){
        if(!owner){if(args.Length>0&&args[0]=="/exit")quit.Set();else open.Set();return 0;}
        if(args.Length>0&&args[0]=="/exit")return 0;
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException+=delegate(object s,ThreadExceptionEventArgs e){Trace.WriteLine(e.Exception);Application.ExitThread();};
        try{using(var session=new Session(quit,open))Application.Run(session);return 0;}
        catch(Exception e){MessageBox.Show(e.Message,"液态玻璃桌面",MessageBoxButtons.OK,MessageBoxIcon.Information);return 1;}
      }
    }
 }
}
