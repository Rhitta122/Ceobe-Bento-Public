using static Tide.V2;
using I=Tide.IceIntel;
namespace Tide;

// An ephemeral manual bookmark. A user browsing a route cannot mutate a run, map label or saved squad.
// No wall-clock subtraction. Fragment targets and invisible waits are not combat windows.
internal sealed class IceBookmark {
    internal record Waypoint(int op,string text);
    internal readonly I.StageData Stage;
    internal readonly I.Foe Unit;
    internal readonly I.Spawn Spawn;
    internal readonly Waypoint[] Entries;
    internal readonly bool Waits;
    internal readonly bool Manual;
    internal int Index{get;private set;}
    internal bool Located{get;private set;}
    internal IceBookmark(I.StageData stage,I.Foe who,I.Spawn route,int op,bool manual=true){
        Stage=stage;Unit=who;Spawn=route;Manual=manual;
        var motion=new IceMotion(stage,who,route);
        Waits=motion.Stops.Count>0&&!who.Immobile;
        if(Waits)Entries=motion.Stops.Select(q=>new Waypoint(q.op,q.Label)).ToArray();
        else{
            var list=new List<Waypoint>{new(-1,I.Cell(motion.Route.start))};
            if(!who.Immobile){
                list.AddRange(motion.Route.Steps.Select((q,i)=>
                    new Waypoint(i,q.cmd=="MOVE"?I.Cell(q.at!):q.cmd=="DISAPPEAR"?"消失":q.cmd=="APPEAR_AT_POS"?"现 "+I.Cell(q.at!):I.Describe(q))));
                if(!who.Blink&&list[^1].text!=I.Cell(motion.Route.end))list.Add(new(motion.Route.Steps.Length,"终 "+I.Cell(motion.Route.end)));
            }
            Entries=list.ToArray();
        }
        Index=Array.FindIndex(Entries,t=>t.op>=op);if(Index<0)Index=Entries.Length-1;
        Located=manual&&op>=0&&Entries[Index].op==op;
    }
    internal int Order=>Entries[Index].op;
    IceTempo last;
    readonly IceOrbit.Pair observations=new();
    long lastRead;
    internal bool Confirmed{get;set;}
    // A single optional second look. Unlike routine sightings both images must
    // independently pass the counter check and have the same speed and count.
    // The original 2 s observer never consumes this frame as a new first sample.
    int rapid;
    long generation;
    internal sealed record Recheck(IceBookmark Owner,long Revision,long RunId,long Start,long Due,int Spot,IceTempo Speed,int Count){
        public bool Current(IceBookmark? mark,long run,long now)=>Owner==mark&&Owner.Confirmed&&Owner.generation==Revision&&
            RunId==run&&now>=Due&&now<=Start+900;
        public bool Finish(IceBookmark? mark,long run,long taken,long finished,Reading r){
            if(!Current(mark,run,taken)||finished<taken||finished-Start>1450)return false;
            if(!Suitable(r)||r.OrbitSpot!=Spot||r.Tempo!=Speed||IcePulse.Counter(r)!=(Count,118)){
                Owner.ResetReading();return false;
            }
            Owner.generation++;Owner.rapid=Spot;
            Owner.lastRead=finished;Owner.Signal=$"复核 {IcePulse.Label(Speed)} {Count}/118";
            return true;
        }
    }
    static bool Suitable(Reading r)=>r.OrbitSpot is >=1 and <=3&&r.Tempo is IceTempo.Normal or IceTempo.Double&&
        r.Map==null&&r.Event==""&&!r.Ambiguous&&r.RosterCandidates?.Eligible!=true&&r.Match==null;
    internal Recheck? Plan(Reading r,long run,long started,long finished){
        if(!Confirmed||Stage.id!=I.Sentinel||Unit.id!="enemy_2056_smedzi"||Spawn.route!=4||
            !Suitable(r)||Suggestion!=0||Located&&Index==r.OrbitSpot||finished<started||finished-started>500||
            IcePulse.Counter(r) is not (var count,118))return null;
        return new(this,generation,run,started,Math.Max(started+500,finished+80),r.OrbitSpot,r.Tempo,count);
    }
    internal int Suggestion=>rapid!=0?rapid:observations.Suggestion;
    internal void ResetReading(){
        generation++;rapid=0;observations.Clear();lastRead=0;Signal="";last=IceTempo.None;
    }
    internal bool Expire(long now){
        if(Signal.Length==0&&Suggestion==0||now>=lastRead&&now-lastRead<=(rapid==0?5200:1800))return false;
        ResetReading();return true;
    }
    internal bool Accept(int code,long now){
        if(Expire(now)||code<=0||Suggestion!=code||code>=Entries.Length||!Entries[code].text.StartsWith(IceOrbit.Cells[code]+" ",StringComparison.Ordinal))return false;
        Move(code);return true;
    }
    internal string Signal{get;private set;}="";
    internal void Observe(Reading r,long? stamp=null){
        long now=stamp??Environment.TickCount64;
        Expire(now);lastRead=now;generation++;rapid=0;
        var prior=last;last=r.Tempo;
        Signal="";
        if(last==IceTempo.None){ResetReading();return;}
        var count=IcePulse.Counter(r);
        int input=0;
        if(Confirmed&&Stage.id==I.Sentinel&&Unit.id=="enemy_2056_smedzi"&&Spawn.route==4&&r.OrbitSpot>0){
            var digits=IcePulse.Digits(r.Words.Concat(r.BattleBoxes).Concat(r.BattleProof),r.Width,r.Height);
            // No conflict allowed. A missing reading can only be paired with an independently confirmed total.
            if(digits.Count==0||count.HasValue&&digits.Count==1&&count.Value.Item2==118)input=r.OrbitSpot;
        }
        observations.Observe(input,last,count,now);
        if(count is (var killed,var total)&&
           (Stage.id==I.Sentinel&&total!=118||Stage.id==I.Wood&&total!=75)){
            Signal="计数有出入，复核关名";last=IceTempo.None;return;
        }
        string info=count is (var k,var t)?$" {k}/{t}":"";
        string text=last==IceTempo.Paused||prior==last?IcePulse.Label(last):"速度待核";
        Signal="上帧 "+text+info;
    }
    internal static IceBookmark? Default(I.StageData z){
        var a=Shell.ListRoutes(z);
        var x=a.FirstOrDefault(x=>x.unit.id==z.Primary.id&&!x.spawn.Optional)??a.FirstOrDefault(x=>!x.spawn.Optional)??a.FirstOrDefault();
        return x==null?null:new(z,x.unit,x.spawn,-1,false);
    }
    internal void Move(int value){
        generation++;rapid=0;observations.Clear();Index=Math.Clamp(value,0,Entries.Length-1);Located=true;
    }
    internal string Heading=>Stage.name+"  ·  "+(Located?"手动定位":Manual?"手选预览":"路线预览")+"  "+Spawn.Number+(Spawn.Optional?" 可选":"");
    internal string Row(int n)=>n<0||n>=Entries.Length?"":$"{n+1:00}   {Entries[n].text}";
    internal string Footer=>Unit.Immobile?"自缚 · 只看起点":Waits?"配置等待  ·  不作倒计时":"路线点  ·  按画面对齐";
}
public sealed partial class Shell{
    IceBookmark? iceMark;
    string iceHidden="";
    void ClearIcePins(){iceMark=null;iceHidden="";}
    void ArmIce(I.StageData z){
        if(iceMark?.Stage.id==z.id||iceHidden==z.id)return;
        iceMark=IceBookmark.Default(z);
        iceHidden="";
    }
    void PinIce(I.StageData z,I.Foe who,I.Spawn spawn,int op,bool game){
        bool verified=iceMark?.Stage.id==z.id&&iceMark.Confirmed;
        iceMark=new IceBookmark(z,who,spawn,op){Confirmed=verified};iceHidden="";
        if(game)mode="";
        else Say("已放入 Tab 路线预览  ·  "+z.name+"   "+spawn.Number+"   ·   按实战手动定位");
        RefreshHud();
    }
    void ObserveIceHUD(Reading r,bool confirmed,bool file){
        if(file||run.Done){ClearIcePins();return;}
        if(r.Map!=null||r.Event!=""||r.Ambiguous||r.RosterCandidates?.Eligible==true){ClearIcePins();return;}
        if(r.Match!=null&&iceMark?.Stage.id!=r.Match.id)iceMark=null;
        if(confirmed&&r.Match!=null&&I.Find(r.Match.id) is {} z){
            ArmIce(z);
            if(iceMark!=null)iceMark.Confirmed=true;
        }
        iceMark?.Observe(r);
    }
    UIElement IceOverlayLab(){
        var marked=iceMark;
        if(marked!=null)return Practice(marked.Stage,true,0,marked);
        var list=Catalog.Stages.Where(s=>I.Find(s.id)!=null).ToArray();
        var plates=new WrapPanel();
        foreach(var s in list){
            var open=Pill(s.Label,()=>{if(I.Find(s.id) is {} z){iceMark=IceBookmark.Default(z);iceHidden="";RefreshHud();}},run.StageId==s.id,true,32,10);
            plates.Children.Add(MarginOf(open,M(0,0,4,5)));
        }
        var hint=V(T("选择要预览的关卡",18,Ink,true),WrapText("本次浏览不改变本局记录。确认关名后选敌人、波次和路线，再把当前位置放进 Tab。",13,Sub,M(0,6,0,16)));
        return Boxed(Area(hint,Scroll(plates)),StyleKit.Panel,0,18);
    }
    void IceStops(Canvas canvas){
        if(iceMark is not {} mark||run.Done)return;
        var body=new Border{Width=330};
        void Draw(){
            int n=mark.Index;
            Button Go(string title,Action action,bool active=false){
                var b=Pill(title,action,active,true,25,7);
                b.Focusable=false;b.Margin=M(3,0,0,0);return b;
            }
            var back=Go("‹",()=>{mark.Move(n-1);Draw();});
            var next=Go("›",()=>{mark.Move(n+1);Draw();},true);
            back.IsEnabled=n>0;next.IsEnabled=n+1<mark.Entries.Length;
            back.ToolTip="上一个参考点";next.ToolTip="下一个参考点";
            var hide=Go("收起",()=>{iceHidden=mark.Stage.id;iceMark=null;RefreshHud();});
            var open=Go("展开",()=>TogglePanel("推演"));
            var title=Pair(T(mark.Heading,12,Mint,true),H(back,next,open,hide));
            var lane=V();
            var who=mark.Unit.name+"   /   "+mark.Footer;
            var hero=T(who,11,Sub);
            var sensor=T(mark.Signal,11,Amber,false,M(4));
            var path=H();
            for(int j=n;j<Math.Min(n+3,mark.Entries.Length);j++){
                int i=j;
                var btn=Go(mark.Row(j),()=>{mark.Move(i);Draw();},j==n);
                btn.Margin=M(0,0,4,0);btn.ToolTip=who+"   ·   手动对齐第 "+(i+1)+" 处";
                path.Children.Add(btn);
            }
            lane.Children.Add(title);lane.Children.Add(MarginOf(Pair(hero,sensor),M(0,3,0,5)));
            lane.Children.Add(new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=path,HorizontalAlignment=HorizontalAlignment.Left,Height=25});
            int spot=mark.Suggestion;
            if(spot>0&&(!mark.Located||spot!=n)){
                var align=Go("疑似 "+IceOrbit.Cells[spot]+"  ·  对齐预览",()=>{
                    mark.Accept(spot,Environment.TickCount64);Draw();
                });
                align.ToolTip="上两次画面在此处出现球体特征。确认实际格位后点按。不会自动切换阶段或推算时长。";
                lane.Children.Add(MarginOf(Pair(align,T("先核位置和设施",11,Sub)),M(0,4,0,0)));
            }
            var bg=Boxed(lane,"#EF111D25",0,8);
            bg.BorderBrush=C(Mint);bg.BorderThickness=M(2,0,0,0);
            body.Child=bg;
        }
        Draw();Put(canvas,body,20,154);
    }
}
