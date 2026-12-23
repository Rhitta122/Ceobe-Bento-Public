// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    // The comparison is scoped to this render. Keep the ordinary ranking
    // and its spending decision separate from a fixed-skill substitution.
    internal sealed record SeatBid(Quote Offer,SeatTable Data,SeatTest Move,bool Special,Role Takes)
    {
        internal int Review=>(Move.HasInvestment?2:0)+(Move.CheckStart?1:0);
        internal string Gain=>Special?(Move.Slot==2?"落猫改道":"束缚本体"):Title(Takes);
        internal string Detail=>Offer.Name+" "+Move.Slot+" 技 · "+Gain;
        internal string Pay=>"花 "+Offer.Price+"，余 "+Data.Left+" 希望";
        internal string Cost=>(Move.CheckStart?"先核开局。":"")+(Move.HasInvestment?"先核原位投入。":"");
        internal string Alternative=>Move.VerifyLoss?"有换位代价，先核实再动希望。":
            "若换下"+Move.Out+"，可用 "+Move.Slot+" 技"+Gain+"。";
    }
    internal sealed record SeatVerdict(string Name,string Out,int Slot,int Fee,int Left,int Floor,int Seen,
        string Summary,string Against,string Compare,string Secondary,string Depart,int ExtraSlot,int Saved,bool Same,bool Economy)
    {
        internal SeatBid Top {get;init;}=null!;
        internal SeatBid? Runner {get;init;}
        internal SeatBid? For(Quote q)=>ReferenceEquals(q,Top.Offer)?Top:ReferenceEquals(q,Runner?.Offer)?Runner:null;
        // Tell the player about lost backup before they expand either row.
        // These are redundant roles on the recorded skills, not a DPS estimate.
        internal string TradeOff(SeatBid bid)
        {
            var roles=bid.Move.Thinner;
            if(roles.Length==0)return "";
            return "换下"+bid.Move.Out+"后，"+Join(roles)+(roles.Length>3?"等":"")+"少一份余量。";
        }
        internal string Advice(Quote q)
        {
            if(For(q) is not {} bid)return q.Advice;
            if(q.Result.Status==Actionability.Save)
                return (bid.Move.VerifyLoss?"":"不换人就先存希望。")+bid.Alternative;
            string which=bid.Move.Slot==q.Result.Slot?"":"自动排阵 · ";
            return which+q.Advice.TrimEnd('。')+"。满编试换用 "+bid.Move.Slot+" 技。";
        }
    }

    // A reserve is evaluated before this single recruit. Unknown conditions
    // stay out, including missing quotes, off-class cards and alternate legs.
    internal static string ReserveGap(Run r,Field f,Slate s,HopeBudget.Aim aim)
    {
        if(f.Prep is not {Certain:true,CanGuide:true} p||p.Stage!=f.Target?.id||r.Done||
            Life(r) is not >3||(!Wood(p.Stage)&&!AtCore(p))||VerifyFirst(r)||ChainLocked(r)||
            aim.Here!=null||!aim.Valid||s.Hire!=null||s.Skipped.Length!=0||
            aim.Mode==HopeBudget.Horizon.BeforeReset&&ResetAt(r)!=Window.Considering||
            s.Options.Any(q=>q.Fits&&q.Result.Bid.Eligible&&!q.Quoted)||
            s.Options.FirstOrDefault(q=>q.Name=="酒神") is not {Quoted:true,Fits:true,Own:false,Grade:>=1,Price:>0} q||
            q.Verb=="应急"||q.Returning||!q.Result.Bid.Eligible||!q.Result.Bid.CanField||q.Result.Limited||
            q.Impact?.Change<0||q.Impact?.Effect?.LostSurvival==true||LockRisk(r,q.Name,true)||
            !BattleAllowed(r,q.Name)||OneBattle(r,q.Name)||BG.Away(r,q.Name)||BG.Members(r).Contains(q.Name))
            return "";
        bool wood=Wood(p.Stage);
        if(wood){
            if(!CanCall(q.Name,2,q.Grade,"skchr_phatm2_2")||
               p.Stage=="ro3_b_5_b"&&!f.Plan.Skills.Values.Any(a=>a.Coverage(Role.Air)==2)||
               f.Active.Contains("圣聆初雪")&&CanCall("圣聆初雪",3,BG.Rank(r,"圣聆初雪"),"skchr_sbell2_3"))return "";
        }else if(!EchoMatches()||p.Gap!=Role.None)return "";
        if(HopeBudget.Account(Hope(r),Math.Clamp(Read(r).ReserveHope,0,999),q.Price,aim) is not {} bill||
           bill.Left!=q.Result.Left||bill.ExtraShort<=0&&bill.Allowed)return "";
        string who=wood?"酒神二技能改道":"酒神一技能束缚";
        string rest=bill.Left<0?"现有 "+bill.Hope+"，还差 "+(-bill.Left):
            "花 "+bill.Price+" 余 "+bill.Left+"，要留 "+bill.Floor+"，还差 "+bill.Short;
        return who+"   /   "+rest+" 希望。先存，不预支后续收入。";
    }

    // Only call two trades the same assignment when they remove the same
    // person and every surviving post has the same owner. A unique mechanic
    // cannot be replaced by a generic role tag, even when the latter is free.
    static bool SameSeat(SeatBid a,SeatBid b)
    {
        if(a.Special||b.Special||b.Move.VerifyLoss||b.Move.Safety>a.Move.Safety||
           a.Move.NewPost!=b.Move.NewPost||a.Move.Out!=b.Move.Out||
           a.Move.Hands.Length==0||a.Move.Hands.Length!=b.Move.Hands.Length)return false;
        string x=a.Offer.Result.Bid.Member.Id,y=b.Offer.Result.Bid.Member.Id;
        if(x==y||!a.Move.Hands.Contains(x)||!b.Move.Hands.Contains(y))return false;
        for(int i=0;i<a.Move.Hands.Length;i++){
            string left=a.Move.Hands[i],right=b.Move.Hands[i];
            if((left==x?y:left)!=right)return false;
        }
        return true;
    }

    // A cheap card can be considered first for this particular vacancy,
    // never on a different skill, charge, pending opening or lost investment.
    static bool EconomySeat(SeatBid a,SeatBid b)
    {
        if(a.Move.VerifyLoss||b.Move.Safety!=0||!a.Offer.Spend||!b.Offer.Spend||
           a.Offer.Result.Slot!=a.Move.Slot||b.Offer.Result.Slot!=b.Move.Slot||
           a.Offer.Impact?.Change>0||a.Offer.Counter?.Clean==true&&b.Offer.Counter?.Clean!=true||
           a.Move.Start==null||b.Move.Start==null)return false;
        var high=a.Move.Start.Compare();
        var low=b.Move.Start.Compare();
        for(int i=0;i<high.Length;i++){
            var x=high[i].After;var y=low[i].After;
            if(x.Pending||y.Pending||x.Fee is int old&&(y.Fee==null||y.Fee>old))return false;
        }
        return true;
    }

    internal static SeatVerdict? SeatChoice(Run r,Field f,Slate ticket,HopeBudget.Aim wish)
    {
        if(f.Fit.Capacity==0||f.Plan.Skills.Count!=f.Fit.Capacity||f.Prep is not {Certain:true,Comparing:true} p||
           ticket.Hire!=null||ticket.Skipped.Length!=0||f.TeamOnly||wish.Here!=null||!wish.Valid||
           f.Target==null||r.Done||VerifyFirst(r)||ChainLocked(r)||
           ticket.Options.Any(q=>q.Result.Bid.Eligible&&q.Fits&&!q.Quoted))return null;
        bool focus=Wood(p.Stage)||AtCore(p);
        var all=new List<SeatBid>();
        Field? fixedTeam=null;
        Field Snapshot()=>fixedTeam??=r.Team.Count>0?Diagnose(r,f.Target,true):f;
        int seen=0;
        foreach(var q in ticket.Options){
            if(!FullBench(f,q))continue;
            bool special=focus&&q.Name=="酒神";
            if(!special&&p.Gap==Role.None)continue;
            seen++;
            if(TrialSeat(r,f,ticket,q,wish,Snapshot) is not {Rows.Length:>0} table)continue;
            foreach(var move in table.Rows){
                if(!move.Opens||move.HasInvestment&&!special)continue;
                int i=Array.IndexOf(move.Hands,q.Result.Bid.Member.Id);
                if(!special&&(i<0||i>=p.Match.Posts.Length))continue;
                all.Add(new(q,table,move,special,special?Role.None:p.Match.Posts[i]));
            }
        }
        if(all.Count==0)return null;
        // Stable order retains the original list on a tie. Utility, damage,
        // skill assignments, and eligibility are not re-fitted here.
        var ordered=all.OrderByDescending(x=>x.Special).ThenBy(x=>x.Review)
            .ThenByDescending(x=>x.Move.NewPost==p.Gap).ThenByDescending(x=>x.Offer.Counter?.Clean==true)
            .ThenByDescending(x=>x.Offer.Spend).ThenByDescending(x=>Math.Max(0,x.Offer.Impact?.Change??0))
            .ThenBy(x=>x.Move.Safety).ToArray();
        var top=ordered[0];
        var seat=top.Move;
        int cost=top.Offer.Price!.Value,left=top.Data.Left!.Value;
        int floor=wish.Floor(Math.Clamp(Read(r).ReserveHope,0,999));
        var other=ordered.Where(b=>!ReferenceEquals(b.Offer,top.Offer)&&b.Offer.Price<cost&&b.Review==0)
            .OrderByDescending(b=>SameSeat(top,b)).ThenBy(b=>b.Offer.Price).FirstOrDefault();
        bool same=other!=null&&SameSeat(top,other);
        string pace=same?RelayDifference(EntryCosts.For(r),top,other!):"";
        if(same&&top.Takes==Role.Relief&&pace==""&&ClockCaveat(p.Stage,EntryCosts.For(r))!="")
            pace="另核现场能否退场再接，不按秒数定人";
        bool economy=same&&pace.Length==0&&EconomySeat(top,other!);
        int diff=other==null?0:cost-other.Offer.Price!.Value;
        string lead=(top.Data.Live?"已录满编":"拟编满员")+" · 只换一人   /   "+top.Detail+"   ·   "+top.Pay+"。"+top.Cost;
        string trade=seat.VerifyLoss?"核实后再考虑换下"+seat.Out:"试换下"+seat.Out;
        if(!top.Special&&seat.Reason!="")trade+="，"+seat.Reason.TrimEnd('。');
        else if(top.Special)trade+=seat.Slot==2?"，猫另需基础 5 费和可达格":"，要持续打到本体才能攻回";
        string balance=left<floor?"零希望也占券，后手仍差 "+(floor-left)+"。":
            cost==0?"零希望也占券。":floor==0?"":floor==left?"刚够留 "+floor+"。":"预留 "+floor+" 后还可用 "+(left-floor)+"。";
        int miss=Array.IndexOf(seat.Hands,"");
        string gap=miss>=0&&miss<p.Match.Posts.Length?"还缺"+Title(p.Match.Posts[miss])+"。":"";
        string at=trade+"。"+gap+balance+"不招则保留 "+(left+cost)+" 希望。";
        string alt="";
        if(other!=null){
            string delta=same?"同一人下场、首领分工相同，强度另核":
                "试换下"+other.Move.Out+(top.Special?"，不能替代"+top.Gain:"，另核换位代价");
            if(pace.Length>0)delta+="。"+pace;
            string how=economy?"只补这岗先看 ":"";
            alt="省 "+diff+" 希望   /   "+how+other.Detail+"，花 "+other.Offer.Price+" 余 "+other.Data.Left+"。"+delta+"。";
        }
        return new(top.Offer.Name,seat.Out,seat.Slot,cost,left,floor,seen,lead,at,alt,
            other?.Offer.Name??"",other?.Move.Out??"",other?.Move.Slot??0,diff,same,economy){Top=top,Runner=other};
    }
}
