using System.Threading;
using System.Security.Cryptography;
using WL=Tide.WindowsList;
namespace Tide;

// Only the small helper asks for elevation. Tide owns all events and consumes
// them on its existing window timer, including when a map capture is in flight.
internal sealed class TabSession : IDisposable {
    readonly string token=Guid.NewGuid().ToString("N");
    readonly EventWaitHandle ready,press,stop,reserved;
    internal readonly WL.Target Game;
    static int opening;
    internal readonly TabInvitation Invite;
    internal volatile TabFault Fault;
    internal bool FailureReported;
    static bool PromptOpen=>Volatile.Read(ref opening)!=0;
    internal TabFault CurrentFault=>Fault==TabFault.Busy&&!PromptOpen?TabFault.Unavailable:Fault;
    long launchTime=-1;
    internal long LaunchTime=>Volatile.Read(ref launchTime);
    internal static bool Same(WL.Target a,WL.Target b)=>a.Handle==b.Handle&&a.Pid==b.Pid;
    internal static bool IsGame(string title,string name)=>title.Trim() is "明日方舟" or "Arknights" &&
        name.Equals("Arknights",StringComparison.OrdinalIgnoreCase);
    internal static bool Eligible(WL.Target game){
        if(!WL.Alive(game))return false;
        try{
            using var p=Process.GetProcessById((int)game.Pid);
            return IsGame(game.Title,p.ProcessName);
        }catch{return false;}
    }
    volatile bool disposed;
    internal bool Ready=>ready.WaitOne(0);
    internal bool Reserved=>reserved.WaitOne(0);
    internal bool TakePress()=>press.WaitOne(0);
    internal string Prefix=>@"Local\Tide.Tab."+token+".";
    internal TabSession(WL.Target game,bool manual=false){
        Game=game;Invite=new(manual);
        ready=new EventWaitHandle(false,EventResetMode.ManualReset,Prefix+"ready");
        press=new EventWaitHandle(false,EventResetMode.AutoReset,Prefix+"press");
        stop=new EventWaitHandle(false,EventResetMode.ManualReset,Prefix+"stop");
        reserved=new EventWaitHandle(false,EventResetMode.ManualReset,Prefix+"reserved");
    }
    internal static bool MatchesBuild(Stream file){
        using var expected=typeof(TabSession).Assembly.GetManifestResourceStream("Tide.Tab.exe");
        using var hash=SHA256.Create();
        return expected!=null&&file.Length==expected.Length&&
            CryptographicOperations.FixedTimeEquals(hash.ComputeHash(file),hash.ComputeHash(expected));
    }
    internal static string HelperPath=>Path.Combine(AppContext.BaseDirectory,"Tide.Tab.exe");
    int started;
    internal void Launch(){
        if(disposed||!Invite.Sent||Interlocked.Exchange(ref started,1)!=0)return;
        if(Interlocked.CompareExchange(ref opening,1,0)!=0){Fault=TabFault.Busy;return;}
        _=Task.Run(()=>{
            bool gated=true;
            try{
                using var file=new FileStream(HelperPath,FileMode.Open,FileAccess.Read,FileShare.Read);
                if(!MatchesBuild(file)){Fault=TabFault.Mismatch;return;}
                if(disposed)return;
                if(!Eligible(Game)){Fault=TabFault.WrongGame;return;}
                var info=new ProcessStartInfo(HelperPath){
                    UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden,
                    WorkingDirectory=Environment.SystemDirectory,
                    Arguments=FormattableString.Invariant($"{Environment.ProcessId} {Game.Pid} {Game.Handle.ToInt64()} {token}")
                };
                if(disposed)return;
                using var process=Process.Start(info);
                gated=false;Volatile.Write(ref opening,0);
                if(process==null){Fault=TabFault.Unavailable;return;}
                Volatile.Write(ref launchTime,Environment.TickCount64);
                process.WaitForExit();
                if(!disposed)Fault=TabNotice.Exit(process.ExitCode);
            }catch(Exception e){if(!disposed)Fault=TabNotice.Error(e);}
            finally{if(gated)Volatile.Write(ref opening,0);}
        });
    }
    public void Dispose(){
        if(disposed)return;
        disposed=true;stop.Set();
        ready.Dispose();press.Dispose();reserved.Dispose();stop.Dispose();
    }
}

public sealed partial class Shell {
    // A theme switch recreates Shell. Reuse both the session and the answer
    // to this game's automatic request, including a refusal or a dismissal.
    static TabSession? tabSession;
    static readonly HashSet<uint> tabOffered=new();
    bool tabEligible;
    // Only the isolated --check-ui driver injects a target. It never runs
    // the launch worker, never selects a player window and cannot grant UAC.
    WL.Target? tabFixture;
    int simulatedStarts;
    bool SkipLink=>example||testing&&tabFixture==null;
    bool ValidLink(WL.Target t)=>testing?tabFixture==t:TabSession.Eligible(t);
    int registrationError;
    long tabFront=-1;
    bool tabUnclaimed;
    void SyncTabSession(){
        if(SkipLink)return;
        var game=target;
        tabEligible=game!=null&&emulator==null&&TabNotice.Supported(false,hotkey=="Tab"&&ValidLink(game),hotkey);
        registrationError=0;tabFront=-1;tabUnclaimed=false;
        if(!tabEligible||game==null){
            EndTabSession();SetTabAid(default);return;
        }
        if(tabSession==null||!TabSession.Same(tabSession.Game,game)){
            EndTabSession();
            CreateLink(game,!tabOffered.Add(game.Pid));
        }
        RefreshTabAid(false);
    }
    void CreateLink(WL.Target game,bool manual){
        try{tabSession=new TabSession(game,manual);}
        catch{
            EndTabSession();
            Track(Signal.TabHelperFailed);
            SetTabAid(TabNotice.Describe(TabFault.Unavailable,false,false,false,false,false,false,true));
        }
    }
    internal static void EndTabSession(){
        tabSession?.Dispose();tabSession=null;
    }
    void StartHelper(TabSession s){
        PauseKey();
        tabUnclaimed=false;registrationError=0;tabFront=-1;
        lastHudResult=lastTabRoute=shortcutNotice.Text="";
        TabRoute("Tab · 等待权限确认");
        if(testing){simulatedStarts++;return;}
        if(!example)s.Launch();
    }
    void RetryHelper(bool later){
        if(SkipLink||closed||!tabEligible||hotkey!="Tab"||target is not {} t||emulator!=null)return;
        var old=tabSession;
        if(old!=null&&!TabSession.Same(old.Game,t))return;
        if(later){
            old?.Invite.Later();RefreshTabAid(false);return;
        }
        RefreshTabAid(false);
        if(!tabAid.MayRetry)return;
        if(!ValidLink(t)){
            SetTabAid(TabNotice.Describe(TabFault.WrongGame,false,false,false,false,false,false,true));
            return;
        }
        PauseKey();
        EndTabSession();CreateLink(t,true);
        if(tabSession is {} fresh&&fresh.Invite.Request(Environment.TickCount64,true,true)){
            StartHelper(fresh);RefreshTabAid(false);
        }
    }
    void RefreshTabAid(bool advance=true){
        if(SkipLink||!tabEligible||closed||hotkey!="Tab"||target is not {} t||
            tabSession is not {} s||!TabSession.Same(t,s.Game))return;
        long now=Environment.TickCount64;
        if(!testing&&deskWindow!=null&&!WL.Alive(t)){
            SetTabAid(TabNotice.Describe(TabFault.WrongGame,false,false,false,false,false,false,false));
            return;
        }
        if(!s.Invite.Sent&&advance){
            // No UAC while the game is in front, the app is in the tray,
            // or another dialog is covering the explanation.
            bool visible=deskWindow==null&&IsActive&&IsVisible&&WindowState!=WindowState.Minimized&&
                tabBanner.IsVisible&&tabBanner.ActualHeight>0;
            if(s.Invite.Request(now,visible))StartHelper(s);
        }
        var fault=s.CurrentFault;
        bool ready=fault==TabFault.None&&s.Ready;
        bool front=ready&&WL.GetForegroundWindow()==t.Handle&&!WL.IsIconic(t.Handle);
        if(!front)tabFront=-1;
        else{
            if(tabFront<0)tabFront=now;
            if(s.Reserved)tabUnclaimed=false;
            else if(now-tabFront>=500)tabUnclaimed=true;
        }
        long at=s.LaunchTime;
        var note=TabNotice.Describe(fault,s.Invite.Sent,at>=0,ready,front,tabUnclaimed,at>=0&&now-at>=10000,
            s.Invite.ManualOnly,registrationError);
        if(fault!=TabFault.None&&!s.FailureReported){
            s.FailureReported=true;Track(Signal.TabHelperFailed);TabStatus(note.Head);
            lastHudResult=lastTabRoute="";shortcutNotice.Text="Tab · 普通检测     ";
        }
        if(ready&&tabAid.State is not (TabState.Ready or TabState.Passive)){
            registrationError=0;lastHudResult=lastTabRoute="";TabRoute("Tab · 辅助程序已就绪");
        }
        SetTabAid(note);
    }
    bool ReadTab(WL.Target game,out bool pressed){
        pressed=false;
        if(SkipLink||!tabEligible||hotkey!="Tab"||tabSession is not { } s||
            !TabSession.Same(s.Game,game)||s.CurrentFault!=TabFault.None||!s.Invite.Sent)return false;
        bool online=s.Ready;
        pressed=s.TakePress()&&online;
        if(online){
            if(watcher!=null)PauseKey();
            TabRoute("Tab · 辅助程序已就绪");
        }
        // Never run two competing handlers while a request is in flight.
        return true;
    }
}
