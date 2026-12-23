// SPDX-License-Identifier: AGPL-3.0-only
using BG=Tide.BossGuide;
using Bento.Strategy;
namespace Tide;

internal static partial class LunchCoach
{
    // This is a feasibility note, never another source of rank points.
    static bool ExactFight(Run r,Field f,Pursuit p)=>
        !r.Done&&p.Certain&&p.CanGuide&&p.Stage==f.Target?.id&&
        !ChainLocked(r)&&!VerifyFirst(r)&&!f.TeamOnly;

    static bool ReadyFor(Run r,Field f,Pursuit p,string name)=>
        f.Active.Contains(name)&&!p.Excluded.Contains(BG.Identity(name))&&!BG.Away(r,name)&&
        BattleAllowed(r,name)&&!OneBattle(r,name);

    internal static string PrepTransfer(Run r,Field f,Pursuit p)
    {
        if(!ExactFight(r,f,p))return "";
        if(Black){
            var info=OnVoucher(r);
            if(info.Next.Length==0)return "";
            if(info.Single is not {} gift)return "下位藏品归属待核。别预支到首领战。";
            return gift.Row.Grant switch{
                10=>"若指中狼仍待触发，先别用依赖技能的决战位接手。连自动技能也会被禁用。",
                12=>"若发泡胶仍待触发，先确认清杂和攻回能否接受攻速 −50。",
                13=>"若零食盒仍待触发，要手动对齐首领阶段的干员先别接。招募页可试算技能。",
                _=>"若"+gift.Row.Name+"仍待触发，先核接手人能否上阵。别为一件藏品拆掉必要分工。"
            };
        }
        if(Catalog.Sarkaz){
            var gifts=r.Bag.Where(x=>x.type=="收藏品"&&!x.used&&x.name is "投币玩具" or "金酒之杯")
                .Select(x=>TicketItem(x,4)).OfType<Benefit>().Where(x=>x.Id is "rogue_4_relic_legacy_174" or "rogue_4_relic_legacy_146").ToArray();
            if(gifts.Length==0)return "";
            if(gifts.Length>1)return "多件持锭攻速效果，分开核对。先看随身锭，别把投资余额相加。";
            if(Gold(r) is not int money||money is <0 or >9999)return "持锭影响攻速，先确认随身锭和结局预留。";
            var g=gifts[0];int gain=g.Id.EndsWith("_174",StringComparison.Ordinal)?3:7;
            string text=g.Name+"  ·  随身 "+money+" 锭，单件攻速 +"+(money/5*gain)+"。";
            return text+(money<5?"距第一档差 "+(5-money)+" 锭。":
                "再花 "+(money%5+1)+" 锭就少 "+gain+" 攻速。先核救场和硬预留。");
        }
        if(Catalog.Sui&&p.Stage=="ro5_b_4"&&ReadyFor(r,f,p,"酒神")&&CanCall("酒神",2,BG.Rank(r,"酒神"),"skchr_phatm2_2")){
            bool equipped=f.Plan.Skills.TryGetValue("酒神",out var plan)&&plan.Slot==2;
            if(Pinned(r,f.Target,"酒神") is >0 and not 2)return "";
            return equipped?"酒神二技能开后，核对中路可达格和两侧清梁。别拿对杂兵的诱导代替承伤。":
                "想用酒神处理沿途杂兵，先核编队和二技能。击梁与扛首领另看。";
        }
        if(!Catalog.Sami||p.Stage!="ro3_b_4"||!CanCall("艾雅法拉",3,2,"skchr_amgoat_3"))return "";
        if(!BG.Members(r).Contains("艾雅法拉"))return "";
        if(!ReadyFor(r,f,p,"艾雅法拉"))return "艾雅法拉暂不可用，按当前队伍另找清障手。";
        int rank=BG.Rank(r,"艾雅法拉");
        if(rank<1)return "先核精英阶段，精二才有火山。";
        if(Pinned(r,f.Target,"艾雅法拉") is >0 and not 3)return "艾雅法拉锁了其他技能，本战不要按火山算清障。";
        if(rank<2)return "艾雅法拉还没开火山。先看能否进阶，没有合适券就另找人清积雪。";
        if(!f.Plan.Skills.TryGetValue("艾雅法拉",out var action)||action.Slot!=3)
            return "若用火山清积雪，先核艾雅法拉能否进编队带三技能，不能同时算点燃。";
        return "火山清障  ·  先从右侧可用高台覆盖要开的格。目标随机，看到积雪消失再落人。若撤退换位，另等再部署和技力。";
    }
    internal static string SnowPrep(Run r,Field f,Quote q)
    {
        if(!Catalog.Sami||f.Prep is not {Stage:"ro3_b_4"} p||!ExactFight(r,f,p)||
           q.Name!="艾雅法拉"||!q.Fits||!q.Result.Bid.Eligible||!q.Result.Bid.CanField||
           q.Result.Status is not (Actionability.Take or Actionability.Save)||q.Result.Limited||
           q.Price is not int fee||FreeHope(r) is not int spend||fee>spend||!q.Quoted||q.Returning||
           q.Ticket.Temporary||!CanCall(q.Name,3,2,"skchr_amgoat_3"))return "";
        if(q.Own&&(!ReadyFor(r,f,p,q.Name)||Pinned(r,f.Target,q.Name) is >0 and not 3))return "";
        if(q.Grade==2)return "若要清积雪，可核火山和落点。技能一次随机选目标，先看实际空位。";
        if(q.Grade!=1||q.Own||q.Ticket.Direct||r.CoachPrice!=0)return "";
        if(SnowPrice(r,6,true) is not int cost)return "";
        int left=spend-fee,need=Math.Max(0,cost-left);
        return "首招精一还没有火山。扣除手动预留后可用 "+left+"，普通进阶约需 "+cost+
            (need>0?"，仍差 "+need+"。先核下一张券和希望。":"，还得有合适的券。");
    }
}
