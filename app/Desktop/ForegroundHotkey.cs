using System.Threading;
namespace Tide;

// The registration belongs to a dedicated message queue. A slow render or map
// scan must not delay releasing the shortcut when another app takes focus.
internal sealed class ForegroundHotkey : IDisposable {
    const uint Hotkey=0x312,NoRepeat=0x4000,ForegroundEvent=3;
    internal const int Id=0x5441;
    [StructLayout(LayoutKind.Sequential)]
    struct Message {
        public IntPtr Window;
        public uint Number;
        public IntPtr Param,Data;
        public uint Time;
        public int X,Y;
        public uint Private;
    }
    delegate void ForegroundChanged(IntPtr hook,uint evt,IntPtr window,int obj,int child,uint thread,uint time);
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")]static extern bool PeekMessageW(out Message msg,IntPtr hwnd,uint first,uint last,uint remove);
    [DllImport("user32.dll")]static extern uint MsgWaitForMultipleObjectsEx(uint count,IntPtr handles,uint ms,uint mask,uint flags);
    [DllImport("user32.dll")]static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,ForegroundChanged callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")]static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();
    readonly Func<bool> active;
    readonly Action fire;
    readonly Action<int> report;
    readonly uint key,modifiers;
    readonly Thread thread;
    volatile bool stopped;
    internal uint ThreadId {get;private set;}
    internal ForegroundHotkey(Func<bool> active,Action fire,Action<int> report,uint key=9,uint modifiers=0){
        this.active=active;this.fire=fire;this.report=report;this.key=key;this.modifiers=modifiers;
        thread=new Thread(Run){IsBackground=true,Name="Tide foreground shortcut"};
    }
    internal void Start()=>thread.Start();
    void Run(){
        ThreadId=GetCurrentThreadId();
        bool owned=false;
        void Release(){
            if(owned){UnregisterHotKey(IntPtr.Zero,Id);owned=false;}
        }
        // Observe foreground changes only. No keyboard hook or code in the game.
        ForegroundChanged changed=(_,_,_,_,_,_,_)=>{if(stopped||!active())Release();};
        var hook=SetWinEventHook(ForegroundEvent,ForegroundEvent,IntPtr.Zero,changed,0,0,0);
        try{
            while(!stopped){
                if(!active())Release();
                else if(!owned){
                    // Discard any message left in this queue before re-entering the game.
                    while(PeekMessageW(out _,IntPtr.Zero,Hotkey,Hotkey,1)){}
                    if(stopped||!active())continue;
                    if(!RegisterHotKey(IntPtr.Zero,Id,NoRepeat|modifiers,key)){
                        int error=Marshal.GetLastWin32Error();
                        report(error==0?-1:error);return;
                    }
                    owned=true;
                    if(stopped||!active()){Release();continue;}
                    report(0);
                }
                while(!stopped&&PeekMessageW(out var msg,IntPtr.Zero,Hotkey,Hotkey,1)){
                    long packed=msg.Data.ToInt64();
                    if(owned&&msg.Number==Hotkey&&msg.Param.ToInt64()==Id&&
                       ((packed>>16)&0xffff)==key&&(packed&15)==modifiers&&active())fire();
                }
                // Wake on a hotkey or a foreground notification. The short timeout
                // also covers desktops on which foreground events are unavailable.
                MsgWaitForMultipleObjectsEx(0,IntPtr.Zero,8,0x48,4);
            }
        }finally{
            Release();
            if(hook!=IntPtr.Zero)UnhookWinEvent(hook);
            GC.KeepAlive(changed);
        }
    }
    public void Dispose(){
        stopped=true;
        if(thread.IsAlive&&thread!=Thread.CurrentThread)thread.Join(150);
    }
}
