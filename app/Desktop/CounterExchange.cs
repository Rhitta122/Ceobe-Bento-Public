// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    // The global optimizer may move several people at once. This comparison
    // freezes all retained skills and buys exactly one fresh offer. Formation
    // membership, field DP, target locks and the hope ledger never change.
    internal sealed record SeatTest(string Out,int Slot,int Old,bool Opens,string Reason,Role[] Lost,
        Role NewPost,string[] Hands,int Safety,bool PinnedOut,bool VerifyLoss,string Note)
    {
        internal Opening? Start {get;init;}
        internal bool CheckStart {get;init;}
        internal bool HasInvestment {get;init;}
        internal Role[] Thinner {get;init;}=Array.Empty<Role>();
    }
    internal sealed record SeatTable(bool Live,string Caption,int? Left,SeatTest[] Rows);
    internal static bool FullBench(Field f,Quote q)=>f.Prep is not null&&!f.TeamOnly&&
        f.Fit.Capacity>0&&f.Plan.Skills.Count==f.Fit.Capacity&&q.Verb!="应急"&&!q.Own&&!q.Result.Bid.Promotion&&
        q.Result.Bid.Eligible&&q.Result.Bid.CanField&&q.Fits;
    // Keep the spending advice intact. Elevate one verified alternative for
    // the encounter only if a fixed-skill switch preserves the hard limits.
    internal static (Quote Offer,SeatTable Data)? SeatLead(Run r,Field f,Slate ticket,HopeBudget.Aim wish)
    {
        var menu=SeatChoice(r,f,ticket,wish);
        if(menu==null)return null;
        return (menu.Top.Offer,menu.Top.Data);
    }
    static int DutyUnits(Need n,IEnumerable<Ability> skills)
    {
        int total=0;
        foreach(var a in skills)total=n.Coverage(a) switch{2=>total+2,1=>total|1,_=>total};
        return Math.Min(n.Count*2,total);
    }
    static readonly Role[] CoverRoad={Role.Heal,Role.Block,Role.Income,Role.Air,Role.Relief,Role.Guard};
    internal static SeatTable? Exchange(Run r,Field f,Slate ticket,Quote q,HopeBudget.Aim wish)
        =>TrialSeat(r,f,ticket,q,wish,()=>r.Team.Count>0?Diagnose(r,f.Target,true):f);

    // Use a single immutable baseline for every candidate on the same voucher.
    static SeatTable? TrialSeat(Run r,Field f,Slate ticket,Quote q,HopeBudget.Aim wish,Func<Field> beforeSwap)
    {
        if(!FullBench(f,q)||f.Target==null||f.Prep==null||r.Done||VerifyFirst(r)||ChainLocked(r))return null;
        bool actual=r.Team.Count>0;
        SeatTable Stop(string text)=>new(actual,text,null,Array.Empty<SeatTest>());
        if(!wish.Valid||wish.Mode==HopeBudget.Horizon.BeforeReset&&ResetAt(r)!=Window.Considering||
            ticket.Skipped.Length!=0||ticket.Hire!=null||!ticket.Options.Contains(q)||q.Returning||OneBattle(r,q.Name))
            return Stop("券面、接替条件或留希望计划待核。先不换人。");
        if(!q.Quoted||q.Price==null||q.Result.Left==null||!q.Result.Bid.Eligible||
            q.Result.Status is not (Actionability.Take or Actionability.Save))
            return Stop("先核对这张券的实价和可用希望。付不起时不试换。");
        if(!f.Prep.Certain||!f.Prep.Comparing||f.Prep.Stage!=f.Target.id||f.Target.id!=Target(r)?.id)
            return Stop("目标关或变体待核。请先选定要打的首领。");
        if(wish.Here!=null){
            var award=Targets(r,f,ticket,wish).SingleOrDefault(x=>x.Tag==wish.Here);
            if(award==null||!ReferenceEquals(award.Offer,q))return Stop("这笔希望已点名给其他选项，先核对。");
            wish=HopeBudget.Remaining(wish,wish.Here.Value);
        }
        var account=HopeBudget.Account(Hope(r),Math.Clamp(Read(r).ReserveHope,0,999),q.Price,wish);
        if(account is not {} cash||cash.Left!=q.Result.Left||!cash.Allowed||cash.ExtraShort>0)
            return Stop("这笔会挤占预留或后续目标。先留希望。");
        if(Life(r) is not >3||f.Risk>=2||q.Impact?.Change<0||q.Impact?.Effect?.LostSurvival==true)
            return Stop("先稳住当前生存和沿途战斗，别按首领换人。");
        if(LockRisk(r,q.Name,true)||!BattleAllowed(r,q.Name)||BG.Away(r,q.Name)||BG.Members(r).Any(n=>BG.Identity(n)==BG.Identity(q.Name)))
            return Stop("先确认技能限制、入队状态和能否上场。");
        if(f.Unverified>0||f.Unknown.Length>0||q.Result.Limited||f.Plan.Limited||
            f.Active.Any(n=>Status(r,n) is Duty.Waiting or Duty.Last or Duty.Verify))
            return Stop("先核精英、技能和临时干员。名单待核或编队搜索受限。");
        if(actual){
            var team=r.Team.Select(n=>BG.Identity(BG.Canon(n))).ToHashSet();
            if(team.Count!=r.Team.Count||team.Count!=f.Fit.Capacity||
               !team.SetEquals(Ready(r,f.Target,true).Select(BG.Identity)))
                return Stop("已录编队和可用的满编名单不一致，请核实编队上限、人员与暂离。");
        }
        var baseTeam=beforeSwap();
        var p=baseTeam.Prep;
        if(p==null||!p.Comparing||!p.Certain||p.Excluded.Count!=0||p.GuardRoad||baseTeam.Plan.Limited||
            baseTeam.Plan.Skills.Count!=f.Fit.Capacity||baseTeam.Unverified!=0||baseTeam.Unknown.Length!=0||
            baseTeam.Risk>=2||!actual&&!p.CanGuide)
            return Stop("先保接线和治疗。请核对实际阵容、精英和后续出战限制。");
        var skills=baseTeam.Plan.Skills;
        var names=baseTeam.Active.ToDictionary(BG.Identity,n=>n);
        if(!skills.Keys.All(names.ContainsKey))return Stop("核实名单与出战形态后再比较。");
        var book=p.Match.Posts;
        var current=p.Line;
        var tagged=BG.Identity(q.Name);
        if(tagged!=q.Result.Bid.Member.Id||skills.ContainsKey(tagged)||q.Result.Bid.Member.Options.Length==0||
           q.Grade<0||!People.Value.ContainsKey(q.Name))
            return Stop("先核对候选身份和可用技能。");
        bool cat=Wood(p.Stage)&&q.Name=="酒神"&&CanCall(q.Name,2,q.Grade,"skchr_phatm2_2");
        bool echo=AtCore(p)&&q.Name=="酒神"&&EchoMatches()&&q.Grade>=1;
        bool hasLure=Wood(p.Stage)&&f.Active.Any(n=>n=="圣聆初雪"&&
            CanCall(n,3,BG.Rank(r,n),"skchr_sbell2_3")&&!p.Excluded.Contains(n));
        bool airFirst=p.Stage=="ro3_b_5_b"&&!skills.Values.Any(s=>s.Coverage(Role.Air)==2);
        if(cat&&(airFirst||hasLure))return Stop(airFirst?"先补实际对空和炮火中枢处理人，再看改道。":
            "先看已招圣聆初雪的三技能和通路，再比较远处落猫的价值。");
        if(echo&&current.Gap!=Role.None)return Stop("先分好承伤、对空和两路治疗，再核对束缚。");
        var gains=q.Result.Bid.Member.Options.Where(a=>cat?a.Slot==2:echo?a.Slot==1:true).ToArray();
        if(gains.Length==0)return Stop("券上这个阶段还没解锁目标技能。");
        string upcoming=Following(r,p);
        var next=Next(r);int index=Array.FindIndex(next,x=>x.Options.Any(z=>z.id==p.Stage));
        var later=index<0||index+1>=next.Length?Array.Empty<Role[]>():next[index+1].Options
            .Select(z=>CounterBook(z.id,r.Difficulty)?.Posts).OfType<Role[]>().ToArray();
        var laterCoverage=later.Select(x=>CounterLine.Assign(x,skills)).ToArray();
        var ordinary=Anchors(r,names,skills);
        var priceSheet=EntryCosts.For(r);
        string cheaper=SwapFirst(r,baseTeam,p);
        SeatTest Test(string id,Ability move){
            var resident=names[id];
            var before=skills[id];
            var after=skills.ToDictionary(k=>k.Key,k=>k.Value);
            after.Remove(id);after.Add(tagged,cat?CatOwner(move):move);
            var cover=CounterLine.Assign(book,after);
            var newPost=cover.Added(current);
            var set=after.Values;
            var dropped=baseTeam.Fit.Needs.Where(n=>DutyUnits(n,set)<DutyUnits(n,skills.Values)).Select(n=>n.Role);
            var road=CoverRoad.Where(z=>before.Coverage(z)==2&&!set.Any(s=>s.Coverage(z)==2));
            var failed=dropped.Concat(road).Distinct().ToArray();
            bool pinned=Pinned(r,f.Target,resident)>0;
            bool open=false;
            string reason="";
            if(r.Cabinet?.Main?.Any(n=>BG.Identity(BG.Canon(n))==id)==true)reason="已标为主力，保留原位。";
            else if(failed.Length!=0)reason="换下会削弱"+Join(failed)+"，保留原位。";
            else if(!cover.Keeps(current))reason="会拆掉已有的首领分工，先留原位。";
            else if(later.Where((posts,i)=>!CounterLine.Assign(posts,after).Keeps(laterCoverage[i])).Any())
                reason="后续结局会丢分工，先核对下一战接替。";
            else if(Wood(p.Stage)&&(id=="酒神"&&before.Slot==2||id=="圣聆初雪"&&before.Slot==3))
                reason="会换掉当前改道人手。先看能否继续用原来的诱导。";
            else if(AtCore(p)&&id=="酒神"&&before.Slot==1)reason="会换掉本体束缚，先保现有窗口。";
            else if(!cat&&!echo&&move.Slot<=0)reason="没有可核实的技能，先看原阵容。";
            else if(cat){open=true;reason="增加落猫改道。猫基础 5 费，先核可达格，冲刺减伤结束再开火。";}
            else if(echo){open=true;reason="可加攻回束缚。朝本体来路，别让杂兵吃掉攻击。";}
            else if(newPost!=Role.None&&cover.Filled>current.Filled&&cover.Hands.Contains(tagged)){
                if(cheaper!=""&&cash.Price>0)reason=cheaper;
                else{open=true;reason=Transfer(baseTeam,current,cover,tagged,q.Name)+"。";}
            }
            else reason="没有新增独立的首领分工，先保留希望。";
            var thinner=CoverRoad.Concat(baseTeam.Fit.Needs.Select(n=>n.Role)).Concat(book)
                .Distinct().Where(z=>before.Coverage(z)==2&&after[tagged].Coverage(z)!=2).ToArray();
            string note=thinner.Length>0&&failed.Length==0?"少一份"+Join(thinner)+"余量。":"";
            if(pinned&&open)note+="原位有指定技能，先核对安排。";
            // A role count is not an estimate of damage. Never preselect a
            // higher investment, an assigned relic or a pinned operator.
            bool invested=BG.Actors[resident].stars==6||BG.Rank(r,resident)>q.Grade||
                BG.Actors[resident].stars>=5&&BG.Actors[resident].stars>BG.Actors[q.Name].stars;
            bool linked=r.Bag.Any(g=>!g.used&&g.Layers is not <=0&&g.Recipients is {Length:>0} list&&
                list.Any(n=>!string.IsNullOrWhiteSpace(n)&&BG.Identity(BG.Canon(n))==id));
            if(invested&&open)note+="原位是六星或练度、星级更高，先核伤害和技能。";
            if(linked&&open)note+="有指定归属的藏品，换人后请重核。";
            if(cover.Gap!=Role.None&&open)note+="还缺"+Title(cover.Gap)+"。";
            if(open&&q.Result.Slot!=move.Slot&&q.Impact!=null)note+="这里改用不同技能，请重核藏品收益。";
            var start=open?SwapOpening(ordinary,resident,q.Name,q.Grade,move.Slot) with{Sheet=priceSheet}:null;
            bool checkStart=start!=null&&start.Compare().Any(line=>line.Review||line.After.Pending||line.Before.Pending);
            bool verifyLoss=pinned||invested||linked||checkStart;
            int safety=thinner.Sum(z=>z is Role.Heal or Role.Income or Role.Air or Role.Block?3:1);
            return new(resident,move.Slot,before.Slot,open,reason,failed,newPost,cover.Hands,safety,pinned,verifyLoss,note){Start=start,CheckStart=checkStart,HasInvestment=pinned||invested||linked,Thinner=thinner};
        }
        var rows=skills.Keys.Select(id=>gains.Select(a=>Test(id,a))
            .OrderByDescending(y=>y.Opens).ThenBy(z=>z.Lost.Length).ThenBy(z=>z.Safety)
            .ThenByDescending(z=>z.Slot==q.Result.Slot).ThenBy(z=>z.Slot).First())
            .OrderByDescending(z=>z.Opens).ThenBy(z=>z.VerifyLoss).ThenBy(z=>z.Safety).ThenBy(z=>z.Out,StringComparer.Ordinal).ToArray();
        string lead=actual?"已录编队":"拟编名单";
        string cost="花 "+cash.Price+" 希望，余 "+cash.Left+"，预留目标 "+cash.Floor;
        return new(actual,lead+" · "+p.Label+"   /   "+cost+"。只换一人，其余人技能不变。"+
            (upcoming.Length==0?"":upcoming),cash.Left,rows);
    }
}
