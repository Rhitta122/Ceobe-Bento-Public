using System.Threading;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
namespace Tide;

// The base directory owns the only writable profiles. Version slots hold immutable application files.
// All selections and backups run under the player's existing single-instance mutex, before opening a journal.
internal sealed class UpdateSlots {
    internal const string Store="便当版本";
    internal record Slot(Version Number,string Sum,bool Anchor=false);
    internal record State(Slot Active,Slot? Previous=null,Slot? Pending=null,bool Scheduled=false,bool Trial=false,string Message="",Version? PauseThrough=null);
    const string SlotFlag=".bento-slot";
    const string TrialKey="CEOBE_PENDING_SLOT";
    internal static readonly string Running=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    internal static string Home=>Owner(Running);
    internal static UpdateSlots Player=>new(Home);
    readonly string root;
    internal string Folder=>Path.Combine(root,Store);
    string Index=>Path.Combine(Folder,"版本状态.json");
    internal static bool Restart;
    static void Require(bool valid){if(!valid)throw new InvalidDataException("版本状态不完整，请从原便携目录启动。");}
    static void Plain(string path){Require((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0);}
    internal static string Owner(string program){
        var parent=Directory.GetParent(program);
        if(!BentoReleases.Same(parent?.Name??"",Store)){
            Require(!Directory.Exists(Path.Combine(program,SlotFlag)));
            return program;
        }
        string root=parent!.Parent!.FullName;
        Plain(root);Plain(parent.FullName);Plain(program);
        Require(File.Exists(Path.Combine(root,"Bento.Unified"))&&File.Exists(Path.Combine(parent.FullName,"版本状态.json")));
        return root;
    }
    internal UpdateSlots(string home){root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(home));}
    internal string Dir(Slot slot)=>slot.Anchor?root:Path.Combine(Folder,"v"+slot.Number.ToString(3));
    internal State? Read(){
        if(!Directory.Exists(Folder)){Require(!File.Exists(Folder));return null;}
        Plain(Folder);
        if(!File.Exists(Index)){Require(!Directory.Exists(Index));return null;}
        Plain(Index);Require(new FileInfo(Index).Length is >0 and <8192);
        var r=JsonSerializer.Deserialize<State>(File.ReadAllBytes(Index))??throw new InvalidDataException();
        foreach(var slot in new[]{r.Active,r.Previous,r.Pending}.OfType<Slot>()){
            Require(slot.Number.Build>=0&&slot.Number.Revision<0&&BentoReleases.TrustedDigest(slot.Sum));
        }
        Require(r.Active!=null&&(!r.Scheduled||r.Pending!=null)&&(!r.Trial||r.Previous!=null&&r.Pending==null));
        Require(r.Active!=r.Pending&&r.Active!=r.Previous);
        return r;
    }
    internal bool AllowAutomatic(Version target){
        var state=Read();
        return state==null||!state.Trial&&state.Pending==null&&(state.PauseThrough==null||target>state.PauseThrough);
    }
    void Save(State state){
        Plain(Folder);var tmp=Index+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                JsonSerializer.Serialize(output,state);output.Flush(true);
            }
            File.Move(tmp,Index,true);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal static void CheckProtocol(string path){
        using var file=File.OpenRead(Path.Combine(path,"Tide.dll"));
        using var pe=new PEReader(file);
        var metadata=pe.GetMetadataReader();
        Require(metadata.TypeDefinitions.Any(h=>{
            var type=metadata.GetTypeDefinition(h);
            return metadata.GetString(type.Namespace)=="Tide"&&metadata.GetString(type.Name)==nameof(UpdateSlots);
        }));
    }
    void Verify(Slot slot,bool strict=false,CancellationToken ct=default){
        var path=Dir(slot);Plain(path);
        if(!slot.Anchor)Plain(Folder);
        CheckProtocol(path);
        BentoReleases.VerifyInstalled(path,slot.Number,slot.Sum,strict,ct);
    }
    internal void Create(){
        Plain(root);Directory.CreateDirectory(Folder);Plain(Folder);
    }
    internal Slot Prepare(string program,BentoReleases.Build build,Stream zip,CancellationToken ct,IProgress<string>? progress=null){
        ct.ThrowIfCancellationRequested();Create();
        var state=Read()??new State(new Slot(BentoReleases.Current,BentoReleases.Hash(Path.Combine(root,BentoReleases.Table)),true));
        Require(!state.Trial&&state.Active.Number==BentoReleases.Current&&BentoReleases.Same(Dir(state.Active),program)&&build.Version>state.Active.Number);
        string stage=Path.Combine(Folder,"准备-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try{
            var sum=BentoReleases.Prepare(program,stage,build,zip,ct,progress);
            CheckProtocol(stage);
            var slot=new Slot(build.Version,sum);
            ct.ThrowIfCancellationRequested();
            if(Directory.Exists(Dir(slot))){
                // An interrupted stage or the previous version after a rollback. Never overwrite it.
                try{Verify(slot,true,ct);}catch(OperationCanceledException){throw;}catch{throw new BentoReleases.TargetConflict();}
            }else Directory.Move(stage,Dir(slot));
            ct.ThrowIfCancellationRequested();
            Directory.CreateDirectory(Path.Combine(Dir(slot),SlotFlag));
            Save(state with{Pending=slot,Scheduled=false,Message=""});
            return slot;
        }finally{if(Directory.Exists(stage)){try{Plain(stage);Directory.Delete(stage,true);}catch(IOException){}catch(UnauthorizedAccessException){}}}
    }
    internal void Schedule(bool on,bool rollback=false){
        var state=Read()??throw new InvalidDataException();
        var slot=rollback?state.Previous:state.Pending;
        Require(!state.Trial&&slot!=null&&slot!=state.Active);
        Save(state with{Pending=slot,Scheduled=on,Message=""});
    }
    // Called once the previous process has closed, never when download finishes.
    internal State? Select(string current,string? handoff=null){
        var state=Read();
        if(state==null){Require(BentoReleases.Same(current,root));return null;}
        if(state.Trial&&(!BentoReleases.Same(current,Dir(state.Active))||handoff!=state.Active.Sum)){
            return Restore(state);
        }
        if(!state.Scheduled)return state;
        var next=state.Pending!;
        try{
            Verify(next,!next.Anchor);
            var suffix=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..10];
            var staging=Path.Combine(Folder,"未完成备份-"+suffix);
            Directory.CreateDirectory(staging);
            Plain(staging);
            BentoReleases.CopyRecords(root,staging);
            Directory.Move(staging,Path.Combine(Folder,"备份-"+suffix));
            var back=next.Number<state.Active.Number;
            var pause=back?state.Active.Number:null;
            if(back&&state.PauseThrough!=null&&state.PauseThrough>pause)pause=state.PauseThrough;
            state=new State(next,state.Active,null,false,true,PauseThrough:pause);
        }catch(Exception){
            state=state with{Pending=null,Scheduled=false,PauseThrough=next.Number,Message="版本校验或备份失败，已保留当前版本和存档。请检查剩余空间、记录目录及程序文件。"};
        }
        Save(state);return state;
    }
    internal State Restore(State state){
        Require(state.Trial&&state.Previous!=null);
        Verify(state.Previous!);
        var old=new State(state.Previous!,Message:"切换未完成，已退回原程序。存档仍在原位置。",PauseThrough:state.Active.Number);
        Save(old);return old;
    }
    // Declining a first-read screen is not a failed upgrade. Do not certify a shell
    // that never ran, or silently fall back to an older build on the next attempt.
    internal void DeferUnconfirmedLaunch(string path){
        if(Read() is not {Trial:true,Previous:{} old} state)return;
        Require(BentoReleases.Same(Dir(state.Active),path));
        Save(new State(old,Pending:state.Active,Scheduled:true,PauseThrough:state.PauseThrough));
    }
    internal void Healthy()=>HealthyAt(Running,BentoReleases.Current);
    internal void HealthyAt(string path,Version number){
        if(Read() is {Trial:true} state){
            Require(BentoReleases.Same(Dir(state.Active),path)&&state.Active.Number==number);
            Save(state with{Trial=false,Message="已启用 v"+state.Active.Number+"，继续使用原便携目录的记录。"+
                (state.PauseThrough==null?"":"暂停自动安装至 v"+state.PauseThrough+"（含），仍可手动更新。")});
        }
    }
    internal bool Redirect(string[] args){
        var handoff=Environment.GetEnvironmentVariable(TrialKey);
        Environment.SetEnvironmentVariable(TrialKey,null);
        var state=Select(Running,handoff);
        if(state==null)return false;
        var active=state.Active;var path=Dir(active);
        if(BentoReleases.Same(path,Running)){
            Require(active.Number==BentoReleases.Current);return false;
        }
        try{
            // Receipt binds the destination and its full program payload, not a path from a configuration file.
            Plain(path);
            // Full verification runs before selection. On normal launches recheck the entry points
            // against the saved manifest without hashing the entire offline runtime on each boot.
            BentoReleases.CheckEntry(path,active.Sum);
            Start(path,args,state.Trial?active.Sum:null);
            return true;
        }catch{
            if(!state.Trial)throw;
            var fallback=Restore(state);
            if(BentoReleases.Same(Dir(fallback.Active),Running))return false;
            Start(Dir(fallback.Active),args);return true;
        }
    }
    internal static void Start(string path,string[] args,string? trial=null){
        var info=new ProcessStartInfo(Path.Combine(path,"小刻的肉鸽便当.exe")){WorkingDirectory=path,UseShellExecute=false};
        if(trial!=null)info.Environment[TrialKey]=trial;
        info.ArgumentList.Add("--after-update");info.ArgumentList.Add(Environment.ProcessId.ToString());
        foreach(var arg in args)if(arg is "--sami" or "--sui" or "--sarkaz" or "--blackflow" or "--map" or "--background" or "--arm" or "--offline")info.ArgumentList.Add(arg);
        using var child=Process.Start(info)??throw new IOException("未能启动便当。");
    }
}
