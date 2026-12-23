using static Tide.V2;
namespace Tide;

// A route preview is scoped to one displayed capture. Changing the draft cannot
// change the journal, flag a price as confirmed, or feed a refresh observation.
internal sealed class StoryBalanceTrial {
    internal Board Original {get;}
    readonly string signature;
    internal bool WasHeld {get;}
    internal bool Hud {get;}
    internal string OldNote {get;}
    internal Mind Draft {get;private set;}
    internal bool Unpaid {get;private set;}
    internal StoryBalanceTrial(Board b,bool held,bool game,string note){
        Original=b;signature=b.Signature();WasHeld=held;Hud=game;OldNote=note;Draft=b.MindMap!.Meter;
    }
    internal bool Matches(Board? b)=>ReferenceEquals(b,Original)&&b!.Signature()==signature;
    internal void Try(Mind value,bool unpaid){
        if(!value.Valid||!value.Complete)throw new ArgumentOutOfRangeException(nameof(value));
        Draft=value;Unpaid=unpaid;
    }
    internal Board Copy(){
        var sample=SarkazMemory.Copy(Original);
        sample.MindMap!.Meter=Draft;sample.MindMap.ManualMeter=true;
        return sample;
    }
    internal static bool Parse(string ideas,string load,string cap,out Mind value){
        static int? Read(string t)=>t.Length is >0 and <=3&&t.All(c=>c is >= '0' and <= '9')&&int.TryParse(t,out var n)?n:null;
        value=new Mind(Read(ideas),Read(load),Read(cap));
        return value.Valid&&value.Complete;
    }
}

public sealed partial class Shell {
    StoryBalanceTrial? storyTrial;
    void EndTrial(){
        if(storyTrial is not { } t)return;
        storyTrial=null;
        storyHold=t.WasHeld;storyNote=t.OldNote;
        storyTrace.Reset();epoch++;live=null;
    }
    void BeginTrial(Board b,bool game){
        if(!ReferenceEquals(b,run.Map)||run.Done)return;
        EndTrial();
        storyTrial=new(b,storyHold,game,storyNote);
        storyEditing=false;storyLink=-1;storyHold=true;storyNote="";
        epoch++;live=null;storyTrace.Reset();
        RedrawStory(game);
    }
    void SaveTrial(bool game,StoryBalanceTrial t){
        if(storyTrial!=t||!t.Matches(run.Map)||run.Done||!t.Draft.Complete||!t.Draft.Valid)return;
        var next=t.Draft;
        EndTrial();
        CorrectMap(game,"校准 · "+next.Label+"，恢复跟随后重读",(_,s)=>{s.Meter=next;s.ManualMeter=true;});
    }
    UIElement TrialDesk(bool game,StoryBalanceTrial trial,Board board,SarkazOptions routes,int dest){
        void Back(){
            if(storyTrial!=trial)return;
            EndTrial();RedrawStory(game);
        }
        var header=Pair(FieldTitle("核对读数","CHECK"),Pill("取消",Back,false,true,27,8));
        TextBox Field(int? current,string hint){
            var v=Input(current?.ToString()??"",hint);
            v.Width=74;v.MaxLength=3;
            System.Windows.Automation.AutomationProperties.SetName(v,hint);
            return v;
        }
        var m=trial.Draft;
        TextBox ideas=Field(m.Ideas,"构想"),load=Field(m.Weight,"负荷"),cap=Field(m.Capacity,"临界点");
        UIElement Label(string name,TextBox field)=>MarginOf(V(T(name,12,Sub,false,M(0,0,0,3)),field),M(0,0,9));
        var fields=H(Label("构想",ideas),Label("负荷",load),Label("临界点",cap));
        var status=WrapText("",12,Sub,M(0,3,0,5));
        bool Current()=>storyTrial==trial&&trial.Matches(run.Map)&&!run.Done;
        bool Value(out Mind q)=>StoryBalanceTrial.Parse(ideas.Text.Trim(),load.Text.Trim(),cap.Text.Trim(),out q);
        void Apply(bool only){
            if(!Current()||!Value(out var q))return;
            trial.Try(q,only);RedrawStory(game);
        }
        var all=Pill("试算",()=>Apply(false),!trial.Unpaid,true,29,9);
        var skip=Pill("不花构想",()=>Apply(true),trial.Unpaid,true,29,9);
        var commit=Pill("保存并锁定",()=>{
            if(Value(out var q)&&q==trial.Draft&&Current())SaveTrial(game,trial);
        },false,true,29,8);
        var commands=H(all,MarginOf(skip,M(5,0)),MarginOf(commit,M(5,0)));
        var details=V();
        void Update(){
            bool ok=Value(out var q);bool same=ok&&q==trial.Draft;
            all.IsEnabled=skip.IsEnabled=ok;
            commit.IsEnabled=same;
            status.Text=!ok?"三项都要填整数，临界点至少为 1。":
                !same?"改好后点试算，地图仍按上次读数显示。":"试算未写入本局。保存后暂停自动更新。";
            status.Foreground=C(same?Sub:Amber);
            details.Visibility=same?Visibility.Visible:Visibility.Collapsed;
        }
        foreach(var f in new[]{ideas,load,cap})f.TextChanged+=(_,_)=>Update();
        Update();
        if(trial.Unpaid)details.Children.Add(WrapText("只走前进线，不刷新，事件选项留给你。",12,Amber));
        if(routes.Best is not SarkazPath path){
            details.Children.Add(WrapText(routes.Warnings.FirstOrDefault()??"没有可用走法",13,Amber,M(0,5)));
            if(dest>=0)details.Children.Add(WrapText("可在左图点当前格，取消指定目标。",12,Sub,M(0,4)));
        }else{
            details.Children.Add(WrapText(path.First.Caption(board),15,Mint,M(0,4)));
            details.Children.Add(WrapText(path.First.Payment.Detail,12,Ink,M(0,2)));
            if(path.Steps.Length>1)details.Children.Add(WrapText("随后　"+string.Join(" → ",path.Steps.Skip(1).Select(s=>s.Caption(board))),12,Ink,M(0,4)));
            details.Children.Add(WrapText(path.Account(routes.Reserve)+"预计余 "+path.End.Label,12,Sub,M(0,4)));
            if(path.Steps.Any(s=>s.Payment.Confusion))details.Children.Add(WrapText("途中仍有混乱，留意耐久和部署费用。",12,Amber,M(0,4)));
            if(path.Steps.Skip(1).Any(s=>s.Vertical))details.Children.Add(WrapText("后续纵移到格再看价签。",12,Amber,M(0,4)));
            foreach(string s in routes.Warnings.Where(s=>s.StartsWith("分支较多")||s.StartsWith("选定难度")))
                details.Children.Add(WrapText(s,12,Amber,M(0,4)));
        }
        return V(header,Gap(5),fields,Gap(6),commands,status,Rule(5),details);
    }
}
