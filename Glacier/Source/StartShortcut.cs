using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Glacier {
  // Only a lone Win release is remapped. Key combinations pass through, and
  // a combined press cancels the candidate without retaining the other key.
  sealed class StartShortcut : IDisposable {
    const int Left=0x5b,Right=0x5c;
    delegate IntPtr Callback(int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookExW(int type,Callback fn,IntPtr module,uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern uint SendInput(uint n,[In] Input[] input,int size);
    [DllImport("user32.dll")] static extern bool PostThreadMessageW(uint id,int msg,IntPtr w,IntPtr l);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string name);
    // Win64 INPUT includes a 32-byte union aligned to eight bytes.
    [StructLayout(LayoutKind.Explicit,Size=40)]
    struct Input {
      [FieldOffset(0)] public uint Type;
      [FieldOffset(8)] public ushort Key;
      [FieldOffset(12)] public uint Flags;
    }
    readonly Callback callback;
    readonly Control dispatch=new Control();
    readonly Action open;
    readonly Thread thread;
    readonly ManualResetEvent ready=new ManualResetEvent(false);
    uint threadId;
    int error,held;
    bool solo;
    volatile bool stopping;
    public StartShortcut(Action toggle){
      open=toggle;callback=Handle;
      dispatch.CreateControl();
      thread=new Thread(Listen){IsBackground=true,Name="Glacier.StartShortcut"};
      thread.SetApartmentState(ApartmentState.STA);thread.Start();
      ready.WaitOne();
      if(error!=0){Dispose();throw new Win32Exception(error,"无法启用 Win 徽标键，已保留原生开始菜单。");}
    }
    void Listen(){
      IntPtr hook=IntPtr.Zero;
      try{
        using(var pump=new Control()){
          pump.CreateControl();
          threadId=GetCurrentThreadId();
          hook=SetWindowsHookExW(13,callback,GetModuleHandleW(null),0);
          if(hook==IntPtr.Zero)error=Math.Max(1,Marshal.GetLastWin32Error());
          ready.Set();
          if(hook!=IntPtr.Zero&&!stopping)Application.Run();
        }
      }catch(Exception){error=1;if(!stopping)ready.Set();}
      finally{if(hook!=IntPtr.Zero)UnhookWindowsHookEx(hook);}
    }
    static bool Plain(){
      return GetAsyncKeyState(0x10)>=0&&GetAsyncKeyState(0x11)>=0&&GetAsyncKeyState(0x12)>=0&&
             GetAsyncKeyState(1)>=0&&GetAsyncKeyState(2)>=0;
    }
    internal static bool ReleaseAlone(int win){
      // End the held modifier as a neutral chord, so Explorer will not also
      // open Start. Keep the physical down event for native shortcuts.
      var sequence=new[]{new Input{Type=1,Key=0xe8},new Input{Type=1,Key=0xe8,Flags=2},
                         new Input{Type=1,Key=(ushort)win,Flags=3}};
      return SendInput(3,sequence,Marshal.SizeOf(typeof(Input)))==3;
    }
    IntPtr Handle(int code,IntPtr message,IntPtr data){
      if(code>=0&&!stopping){
        try{
          int key=Marshal.ReadInt32(data);
          if(key==Left||key==Right){
            int bit=key==Left?1:2;
            if(message==(IntPtr)0x100||message==(IntPtr)0x104){
              if((held&bit)==0){solo=held==0&&Plain();held|=bit;}
            }else if(message==(IntPtr)0x101||message==(IntPtr)0x105){
              bool toggle=solo&&held==bit;
              held&=~bit;solo=false;
              if(toggle&&Plain()&&ReleaseAlone(key)){
                dispatch.BeginInvoke((MethodInvoker)delegate{if(!stopping)open();});
                return (IntPtr)1;
              }
            }
          }else if(held!=0)solo=false;
        }catch(Exception){held=0;solo=false;}
      }
      return CallNextHookEx(IntPtr.Zero,code,message,data);
    }
    public void Dispose(){
      if(stopping)return;
      stopping=true;
      if(threadId!=0)PostThreadMessageW(threadId,0x12,IntPtr.Zero,IntPtr.Zero);
      if(thread.IsAlive)thread.Join(600);
      dispatch.Dispose();ready.Dispose();
    }
  }
}
