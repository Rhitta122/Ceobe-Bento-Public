// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
using MatchCost=Bento.Strategy.ChainBudget;
namespace Tide;

// A read-only rehearsal. No on-screen title, offer, speculative resource or
// trial assignment may update the player's progress, roster or inventory.
internal static partial class LunchCoach
{
    internal sealed class ForkInput
    {
        internal int? Coins,Hope,Life,Cap,Steps,Out,Back,Price,Ideas,Load,Limit,Refresh;
        internal bool Side,InPlace,Shadow,TruthOnMap,LastOnly;
        internal string Send="";
        // null = the player hasn't said if the repair event is over.
        internal bool? PastRepairs;
        internal int First=1;
        internal Reconstruction.Priority Priority;
        internal bool VerticalKnown;
        internal bool KeepLove;
        internal int? CarryLimit,MustBring,MinimumLife,LovePrice;
        internal Reconstruction.Bounds Bounds=>new(CarryLimit,MustBring,Cap,MinimumLife);
        internal int TuningStep=1,Prefer;
        internal bool KeyConfirmed;
        internal static ForkInput From(Run r){
            var m=Catalog.Sarkaz&&r.Floor==r.Map?.floor?r.Map?.MindMap?.Meter:null;
            return new(){
                Coins=Gold(r),Hope=LunchCoach.Hope(r),Life=LunchCoach.Life(r),
                Cap=Catalog.Sui?r.Garden?.LifeCap:Stat(r,"目标生命值",true),
                Steps=Black&&!VerifyFirst(r)?Stat(r,"行动力"):Catalog.Sami?SamiRoute.Budget(r):null,
                Out=Catalog.Sami?0:null,
                CarryLimit=Catalog.Sami&&Read(r).Capacity is >0 and <=24?Read(r).Capacity:null,
                Ideas=m?.Ideas,Load=m?.Weight,Limit=m?.Capacity
            };
        }
    }
    internal enum ForkRisk { Plain, Window, Caution, Check, Stop }
    internal sealed record ForkLine(string Key,string Title,string Move,string Why,string Fallback,ForkRisk State,int Order);
    internal sealed class Junction
    {
        internal readonly List<ForkLine> Lines=new();
        internal ForkLine[] Sorted=>Lines.OrderBy(x=>x.Order).ToArray();
        internal ForkLine Head=>Sorted.First();
        internal readonly Run Run;
        internal readonly ForkInput H;
        internal readonly int[] Goals;
        internal readonly int Floor;
        internal readonly int Hold,HoldHope;
        readonly HashSet<string> bag;
        internal bool Current=>!Run.Done&&Goals.Length>0;
        internal int Step(int id)=>EndingRoute.Progress(Run,EndingBook.All[id-1]);
        internal bool Is(int id)=>Goals.Contains(id);
        internal bool Got(string name)=>bag.Contains(name);
        internal bool Live(int id)=>Is(id)&&EndingRoute.Block(Run,EndingBook.All[id-1])=="";
        internal int? Spendable=>H.Coins is >=0 and <=9999?Math.Max(0,H.Coins.Value-Hold):null;
        internal bool Reset=>Catalog.Sui&&Floor!=8&&!(SceneNow(this,5)&&Run.StageId=="ro5_b_8")&&Live(5)&&Step(5)==0&&ResetAt(Run)!=Window.Used;
        internal bool LateSami=>Catalog.Sami&&Current&&(Floor==7||Floor==6&&EndingScene(Run,4)!=null)&&Live(4)&&Step(4)<4;
        // Both keys and exact display names occur in manual selections and imports.
        // These only trigger a question. They never advance the ending or debit the run.
        static bool RepairBoss(string? value)=>value is "ro3_b_7" or "ro3_b_7_b" or "时光之沙" or "迈入永恒";
        internal int PaidStep=>Catalog.Sami&&Current&&Live(4)&&Step(4)<4?
            Got("深度灼痕")?3:Got("空间碎片")?2:Got("坍缩之种")?1:0:0;
        internal bool Paid=>PaidStep==3||(LateSami||PaidStep>0)&&H.PastRepairs==true;
        internal bool AskRepairs=>!Paid&&(PaidStep>0?H.First<=PaidStep:LateSami&&!H.PastRepairs.HasValue&&
            (RepairBoss(Run.StageId)||RepairBoss(Read(Run).Target)||RepairBoss(Run.BossGoal)));
        internal Reconstruction.Stock? Repairs;
        internal Reconstruction.Allocation[] Plans=Array.Empty<Reconstruction.Allocation>();
        internal TripCost.Stop? Trip;
        internal TripCost.Ink? Ink;
        internal bool LastCheck=>Catalog.Sarkaz&&Floor is 6 or 7&&Live(5)&&Step(5)<3&&!Got("无终之钥")&&
            !Got("终结的骨架")&&!Got("终结的躯体")&&!Got("终结的实相");
        internal SarkazPayment? Payment;
        internal ForkTeam? Team;
        internal Tuning? Ritual;
        internal void Add(string key,string title,string move,string why,string alternative,ForkRisk status,int order){
            Lines.Add(new(key,title,move,why,alternative,status,order));
        }
        internal Junction(Run r,ForkInput h,int wish=0){
            Run=r;H=h;Floor=r.Floor;Goals=EndingRoute.Selected(r);Hold=GoldReserve(r);
            HoldHope=Math.Max(Math.Clamp(Read(r).ReserveHope,0,999),Math.Clamp(wish,0,1023));
            bag=r.Bag.Where(p=>!p.used&&p.type is "收藏品" or "遗愿" or "密文板")
                .Select(p=>RelicLabel(p.name)).ToHashSet();
        }
    }
    internal static Junction Fork(Run r,ForkInput h,int wish=0)
    {
        var x=new Junction(r,h,wish);
        if(!x.Current){
            x.Add("idle",r.Done?"本局已结算":"还没有计划中的路线",r.Done?"回看原记录，不再安排花费。":"先在「结局」加入本局想打的首领。",
                "点开分支和看到选项都不会记成完成。","可以保持仅提醒，先按眼前的关卡补人。",ForkRisk.Check,0);
            return x;
        }
        if(x.Floor<1||x.Floor>(Black?6:Catalog.Sui?10:Catalog.Sarkaz?9:8)){
            x.Add("zone","所在层待核","先核对层数和区域，再算去向。","特殊区域有独立入口。","当前先看编队，不跨区使用读数。",ForkRisk.Check,0);
            return x;
        }
        foreach(int id in x.Goals){
            var b=EndingBook.All[id-1];
            if(EndingRoute.Block(r,b) is {Length:>0} block)
                x.Add("conflict"+id,b.Title+" · 冲突","先核对已经发生的选择。",block,
                    "记错可更正。实际选过的互斥分支不能靠改计划撤销。",ForkRisk.Stop,-5);
        }
        if(x.Goals.Any(a=>x.Goals.Any(b=>EndingRoute.Pair(a,b)))){
            x.Add("exclusive","路线互斥","先在结局页选定其中一条。","同一局不能按这两条路线一起规划。","保留可达的目标，核对背包和记录后再算。",ForkRisk.Stop,-6);
            return x;
        }
        if(Black)ForestFork(x);
        else if(Catalog.Sui)GardenFork(x);
        else if(Catalog.Sarkaz)StoryFork(x);
        else IceFork(x);
        if(x.Lines.Count==0)x.Add("normal","按当前路线收尾",EndingRoute.Next(r,x.Floor),
            "以现有进度和实物为准。","先保当前战，别预支下层的回报。",ForkRisk.Plain,60);
        return x;
    }

    internal sealed record Seats(string[] Names,string[] At,Role[] Tasks,Role[] Gaps,int Unclear,int Selected)
    {
        internal string Summary {get{
            var rows=Tasks.Select((z,i)=>Title(z)+" "+(At[i]==""?"待补":At[i]));
            return string.Join("　",rows);
        }}
    }
    internal sealed record ForkTeam(Seats Current,Seats Next,Seats? Return,string Title,string[] Candidates,string Moving,
        Role[] Lost,Role[] Gained,bool Incomplete=false);

    // Take a maximum matching, not a sum of role badges. To keep the matching
    // bounded, at most k different witnesses per role suffice for k duties.
    internal static Seats BranchSeats(Run r,Stage? stage,IEnumerable<string> people,params Role[] jobs)
        =>FitCrew(r,stage,people,out _,jobs);
    static Seats FitCrew(Run r,Stage? stage,IEnumerable<string> people,out List<MatchCost.Person> stableCrew,params Role[] jobs)
    {
        var names=people.DistinctBy(BG.Identity).ToArray();
        var crew=new List<MatchCost.Person>();stableCrew=crew;int unknown=0;
        foreach(var n in names){
            if(!People.Value.ContainsKey(n)||BG.Rank(r,n)<0){unknown++;continue;}
            var skills=Equipped(r,stage,n,BG.Rank(r,n)).Options;
            if(skills.Length==0){unknown++;continue;}
            Role stable=skills[0].Primary;
            foreach(var move in skills.Skip(1))stable&=move.Primary;
            if(stable!=Role.None)crew.Add(new(n,stable));
        }
        int cap=Read(r).Capacity;
        var places=jobs.Take(cap is >=1 and <=24?cap:jobs.Length).ToArray();
        var pool=places.SelectMany(z=>crew.Where(c=>(c.Stable&z)!=0).Take(places.Length))
            .DistinctBy(c=>c.Id).ToArray();
        var fit=MatchCost.Match(pool,places);
        var slots=fit.Assigned.Concat(jobs.Skip(places.Length).Select(_=>"")).ToArray();
        return new(names,slots,jobs,fit.Gaps.Concat(jobs.Skip(places.Length)).ToArray(),unknown,names.Count(n=>OnTeam(r,n)));
    }
    static string[] Routable(Run r,Stage? stage,bool now=false)=>Ready(r,stage,Read(r).TeamOnly)
        .Where(n=>now||!OneBattle(r,n)).DistinctBy(BG.Identity).ToArray();
    static Role[] CoreSeats=>new[]{Role.Block,Role.Heal};
    static void NextWatch(Junction x,string caption,string[] start,string[] end,Stage? here,Stage? there,
                          Role[] jobs,string[]? returning=null,Stage? last=null)
    {
        var r=x.Run;
        var present=BranchSeats(r,here,start,CoreSeats);
        var next=BranchSeats(r,there,end,jobs);
        var after=returning==null?null:BranchSeats(r,last,returning,CoreSeats);
        bool canSend=Catalog.Sui?x.Live(4)&&!x.Got("云与漆")&&x.Step(4) is 1 or 2&&
            (x.Floor<=5||x.Floor==10)&&r.Stage?.name!="末狩":
            Black&&x.Live(3)&&x.Floor is >=2 and <=4&&x.Step(3)==0;
        var pool=canSend?start.Where(n=>!OneBattle(r,n)&&BattleAllowed(r,n)&&BG.Rank(r,n)>=0&&People.Value.ContainsKey(n)).ToArray():Array.Empty<string>();
        string move=pool.Contains(x.H.Send)?x.H.Send:"";
        var a=move==""?present:BranchSeats(r,here,start.Where(n=>n!=move),CoreSeats);
        var b=move==""||Black?next:BranchSeats(r,there,end.Append(move),jobs);
        var missing=a.Gaps.Except(present.Gaps).ToArray();
        var newCover=next.Gaps.Except(b.Gaps).ToArray();
        x.Team=new(a,b,after,caption,pool,move,missing,newCover);
        if(move!=""){
            string cost=missing.Length>0?"送出后失去"+Join(missing):a.Gaps.Length>0?"沿途仍缺"+Join(a.Gaps):"沿途接线、治疗仍有候选";
            string gain=Black?"下层确认回队后才计入，不提前加希望":
                newCover.Length!=0?"卷内新增"+Join(newCover):"当前没补到卷内的接线或治疗缺口";
            bool risk=a.Gaps.Length>0;
            x.Add("move","试送 · "+move,risk?"先补沿途阵容，暂缓送走。":"可以核对送出后的两队。",cost+"。"+gain+"。",
                risk?"优先比较重复岗位或先补替代。":"还要核对输出、出场资格和精英，试选不会派人。",risk?ForkRisk.Stop:ForkRisk.Caution,risk?1:14);
        }
    }

    internal sealed record ForkBid(string Name,int Price,int Left,string Fills,int Missing,string Alternative,bool Goal,int Floor,string Reason);
    internal static string TurnAside(Junction x,Field f)
    {
        if(!x.Current||ChainLocked(x.Run)||VerifyFirst(x.Run))return "";
        if(x.Head.Key is "zone" or "exclusive"||x.Head.Key.StartsWith("conflict",StringComparison.Ordinal))
            return "先核对分支。等目标确定，再为这条线留专用券。";
        if(x.Team is {Moving.Length:>0} pair)
            return pair.Current.Gaps.Length>0?"送出后沿途缺"+Join(pair.Current.Gaps)+"，先核对替补和这张券。":
                "送出只是试排。换人后回招募页，按实际在队的人复核原分工。";
        if(f.Active.Length==0||f.Unverified+f.Unknown.Length>0||f.Plan.Limited)
            return "先核实本局名单、实际可出战和精英阶段。未读出的能力不按缺口抓人。";
        var posts=f.Fit.Needs.Where(z=>z.Role is Role.Block or Role.Heal)
            .OrderByDescending(z=>z.Weight).Where(z=>!f.Plan.Skills.Values.Any(a=>z.Coverage(a)==2))
            .Select(z=>z.Role).Distinct().ToArray();
        if(posts.Length>0)
            return "目标牌没来，先核"+Title(posts[0])+"。留意"+TicketFor(posts[0])+"券。已有条件补位要核对生效时机。";
        if(f.Prep is {} p){
            string when=p.Certain?p.Label+" · ":"变体未定 · ";
            return when+CounterHint(x.Run,f,p);
        }
        return f.Gap+"。按当前券和可用技能补位，没看到目标牌不先花这笔希望。";
    }
    internal static ForkBid? RehearseBid(Junction x,Field f,Slate slate,HopeBudget.Aim aim)
    {
        var r=x.Run;
        if(!x.Current||x.AskRepairs||x.Team is {Moving.Length:>0}||x.Head.Key is "zone" or "exclusive"||x.Head.Key.StartsWith("conflict",StringComparison.Ordinal)||
           ChainLocked(r)||VerifyFirst(r)||x.H.Hope!=Hope(r)||!aim.Valid||
           slate.Skipped.Length>0||slate.Options.Length==0||OnVoucher(r).Next.Length>0)return null;
        var pick=LookAhead(r,f,slate,aim);
        var option=pick.What==HopeBudget.Intent.Bridge?pick.Alternative:
            pick.What is HopeBudget.Intent.Free or HopeBudget.Intent.Use or HopeBudget.Intent.Trade?pick.Pick:null;
        if(option is not {Exact:true,Risk:false}||option.Quote.Loses.Length>0)return null;
        var q=slate.Options.FirstOrDefault(p=>p.Name==option.Name);
        if(q is not {Quoted:true,Price:int price,Spend:true,Result.Left:int left}||q.Verb=="应急"||
            price<0||left<Math.Clamp(Read(r).ReserveHope,0,999)||price+left!=Hope(r)||q.Result.Limited||
            q.Impact?.Effect?.LostSurvival==true)return null;
        var after=GoalAfter(q,aim);
        int floor=after.Floor(Math.Clamp(Read(r).ReserveHope,0,999));
        var add=q.Result.Improves;
        var reason=pick.Why.TrimEnd('。')+"。";
        if(pick.Other is {} cheap&&pick.Alternative is {} alt&&pick.Budget is {} full&&
            alt.Exact&&!alt.Risk&&cheap.Allowed&&alt.Quote.Loses.Length==0&&pick.Pick!=null){
            reason+="同券看"+(pick.What==HopeBudget.Intent.Bridge?pick.Pick.Name+"要 "+full.Price+" 希望":
                alt.Name+"花 "+cheap.Price+" 余 "+cheap.Left)+"，差 "+(full.Price-cheap.Price)+" 希望。";
        }
        if(q.Counter is {Clean:true} evidence)reason+=evidence.Change+"。";
        if(pick.What==HopeBudget.Intent.Trade)reason+="若当前能过，可保留希望。";
        reason+=ExplainForkBid(x,f,q,left,floor);
        bool keep=aim.Here.HasValue&&after.Goal<aim.Goal;
        string caption=pick.What switch{
            HopeBudget.Intent.Trade=>"先比较得失",HopeBudget.Intent.Bridge=>"可先过渡",
            HopeBudget.Intent.Free=>"零希望也占券",_=>"核对这张券"};
        return new(q.Name,price,left,add.Length>0?"试补"+q.Gains():"核对技能和对策",Math.Max(0,floor-left),
            caption,keep,floor,reason);
    }
}
