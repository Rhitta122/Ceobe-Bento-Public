using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
[assembly:AssemblyTitle("Tide Tab")]
[assembly:AssemblyDescription("潮迹 · 官服前台 Tab 快捷键")]

namespace Tide {
    // No files, network, keyboard hooks or messages to other windows. The only
    // output is a signal to an already-open, per-session event owned by Tide.
    internal static class TideTab {
        const int Id=0x5441;
        [StructLayout(LayoutKind.Sequential)]
        struct Message {
            public IntPtr window;public uint number;public IntPtr param,data;
            public uint time;public int x,y;public uint extra;
        }
        [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr window,int id,uint mods,uint key);
        [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr window,int id);
        [DllImport("user32.dll")]static extern bool PeekMessageW(out Message message,IntPtr window,uint min,uint max,uint remove);
        [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
        [DllImport("user32.dll")]static extern short GetAsyncKeyState(int vk);
        static bool Down(int vk){return GetAsyncKeyState(vk)<0;}
        static bool Modified(){return Down(0x10)||Down(0x11)||Down(0x12)||Down(0x5B)||Down(0x5C);}
        static bool Owns(IntPtr hwnd,int id){
            uint pid;return GetWindowThreadProcessId(hwnd,out pid)!=0&&pid==id;
        }
        static bool Active(IntPtr hwnd,int pid){
            return GetForegroundWindow()==hwnd&&!IsIconic(hwnd)&&Owns(hwnd,pid);
        }
        static int Main(string[] args){
            try{
                int tideId,gameId;long window;Guid session;
                if(args.Length!=4||!int.TryParse(args[0],out tideId)||!int.TryParse(args[1],out gameId)||
                    !long.TryParse(args[2],out window)||!Guid.TryParseExact(args[3],"N",out session))return 2;
                IntPtr hwnd=new IntPtr(window);
                if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))return 3;
                string name=@"Local\Tide.Tab."+session.ToString("N")+".";
                using(var tide=Process.GetProcessById(tideId))
                using(var game=Process.GetProcessById(gameId))
                using(var ready=EventWaitHandle.OpenExisting(name+"ready"))
                using(var press=EventWaitHandle.OpenExisting(name+"press"))
                using(var stop=EventWaitHandle.OpenExisting(name+"stop"))
                using(var reserved=EventWaitHandle.OpenExisting(name+"reserved")){
                    int desktop=Process.GetCurrentProcess().SessionId;
                    if(tide.ProcessName!="Tide"||!String.Equals(game.ProcessName,"Arknights",StringComparison.OrdinalIgnoreCase)||
                        tide.SessionId!=desktop||game.SessionId!=desktop||!Owns(hwnd,gameId))return 4;
                    if(!String.Equals(Path.GetFullPath(tide.MainModule.FileName),
                        Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Tide.exe"),StringComparison.OrdinalIgnoreCase))return 5;
                    bool first;
                    using(var single=new Mutex(true,@"Local\Tide.Tab.Session."+tideId,out first)){
                        if(!first)return 6;
                        var clock=Stopwatch.StartNew();
                        var gate=new TabGate();
                        bool focused=false,claimed=false;
                        try{
                            ready.Set();
                            while(!stop.WaitOne(0)&&Owns(hwnd,gameId)&&!tide.HasExited&&!game.HasExited){
                                if(!Active(hwnd,gameId)){
                                    if(claimed){UnregisterHotKey(IntPtr.Zero,Id);claimed=false;reserved.Reset();}
                                    if(focused){gate.Reset();press.Reset();focused=false;}
                                    stop.WaitOne(24);continue;
                                }
                                if(!focused){
                                    focused=true;
                                    claimed=RegisterHotKey(IntPtr.Zero,Id,0x4000,9);
                                    if(claimed)reserved.Set();
                                }
                                // RegisterHotKey is only a reservation. Never turn a
                                // WM_HOTKEY (including a delayed repeat) into an action.
                                Message ignored;
                                while(PeekMessageW(out ignored,IntPtr.Zero,0x312,0x312,1)){}
                                if(!Active(hwnd,gameId))continue;
                                bool down=Down(9);
                                if(gate.Sample(clock.ElapsedMilliseconds,down,down&&Modified())&&
                                    Active(hwnd,gameId)&&!stop.WaitOne(0))press.Set();
                                stop.WaitOne(5);
                            }
                        }finally{
                            if(claimed)UnregisterHotKey(IntPtr.Zero,Id);
                            reserved.Reset();ready.Reset();press.Reset();
                        }
                    }
                }
                return 0;
            }catch{return 7;}
        }
    }
}
