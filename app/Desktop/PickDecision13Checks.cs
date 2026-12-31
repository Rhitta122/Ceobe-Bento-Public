// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using P=Tide.PickDecision13;
namespace Tide;

// Call under each loaded Catalog. These scores are wiring fixtures, never packaged policy.
internal static class PickDecision13Checks
{
    internal static void Run(Action<bool,string> check)
    {
        const string pair="安赛尔=0 闪灵=7";
        var r=new Run{Floor=4,Difficulty=12,HudStats=new(){{"希望","8/14"},{"目标生命值","8/10"},{"护盾","0"}},
            Sarkaz=Catalog.Sarkaz?new():null,Garden=Catalog.Sui?new():null};
        void Add(string name)
        {
            if(!Meal.AddMember(r,name,1))throw new InvalidOperationException(name);
            r.Team.Add(name);
        }
        Add("米格鲁");
        var settings=Meal.Edit(r);
        settings.Capacity=6;
        P Prefer(string? name)=>new(Catalog.Topic,(_,a)=>a.Name==name?new(9,10,"胜出"):new(0,1,"其他"));
        Meal.Slate Try(P? p,string text=pair,Meal.Voucher kind=Meal.Voucher.Normal)=>
            p==null?Meal.Compare(r,Meal.Diagnose(r,null),text,kind):Meal.Compare13(r,Meal.Diagnose(r,null),text,p,kind);
        string? Pick(Meal.Slate s)=>s.Options.FirstOrDefault(q=>q.Spend)?.Name;
        void Assert(bool ok,string note,P? p=null)=>check(ok,"抓位对照 · "+Catalog.Topic+" · "+note+
            (ok||p?.Last==null?"":" / "+p.Last.Reason+" / "+string.Join(",",p.Last.Rows.Select(x=>x.Action.Name+"="+x.Blocked))));
        var old=Try(null);
        string snapshot=JsonSerializer.Serialize(r);
        var probe=new P(Catalog.Topic);
        Assert(Pick(old)=="安赛尔"&&Pick(Try(probe))=="安赛尔"&&probe.Last?.Reason=="未注入策略","默认结果与只读观察一致",probe);
        var spend=Prefer("闪灵");
        var selected=Try(spend);
        Assert(selected.Options[0].Name=="闪灵"&&selected.Options[0].Spend&&selected.Options[0].Result.Left==1&&
            spend.Last is {Reason:"调整首选",Rows.Count:3,Input:{Complete:false,Stage:null}}&&
            spend.Last.Rows.Single(x=>x.Action.Save).Score!=null,"跨价与留希望共同打分，未见整券和目标保留未知",spend);
        var hold=Prefer(null);
        Assert(!Try(hold).Options.Any(q=>q.Spend)&&hold.Last?.Reason=="改为留希望","明确留希望须清掉所有可花首选",hold);
        Assert(Pick(Try(null))==Pick(old)&&JsonSerializer.Serialize(r)==snapshot,"撤回后恢复原序且原局未改");
        var overlap=new P(Catalog.Topic,(_,a)=>a.Save?new(1,2,"不定"):new(2,3,"相交"));
        Assert(Pick(Try(overlap))==Pick(old)&&overlap.Last?.Reason=="区间重叠","不确定不改选",overlap);
        var partial=new P(Catalog.Topic,(_,a)=>a.Save?null:new(9,9,"缺留希望"));
        Assert(Pick(Try(partial))==Pick(old)&&partial.Last?.Reason=="策略缺证或区间无效","缺行动分支不改选",partial);
        var fail=new P(Catalog.Topic,(_,_)=>throw new InvalidOperationException());
        Assert(Pick(Try(fail))==Pick(old)&&fail.Last?.Reason=="策略异常","策略异常退回原判",fail);
        var other=new P(Catalog.Sami?"sui":"sami",(_,_)=>throw new InvalidOperationException());
        Assert(Pick(Try(other))==Pick(old)&&other.Last?.Reason=="主题不符","异主题策略不运行",other);
        var denied=new P(Catalog.Topic,(_,_)=>throw new InvalidOperationException());
        void Block(string text,string why,Meal.Voucher kind=Meal.Voucher.Normal)
        {
            var before=Try(null,text,kind);
            var returned=Try(denied,text,kind);
            Assert(Pick(returned)==Pick(before)&&denied.Last is {} log&&
                (log.Reason==why||log.Rows.Any(x=>x.Blocked==why))&&log.Rows.All(x=>x.Score==null)&&
                log.Reason!="策略异常",text+" "+why,denied);
        }
        Block("","无候选");
        Block("闪灵","券价待核");
        Block("闪灵=9","超支");
        Block("闪灵=7 闪灵=5 安赛尔=0","券面有遗漏或冲突");
        Block("闪灵=7",Catalog.Sui?"特殊券":"无候选",Meal.Voucher.Candle);
        r.CoachTicket="狙击";
        Block("闪灵=7","资格或身份冲突");
        r.CoachTicket="";
        settings.ReserveHope=2;
        Block("闪灵=7","预留");
        settings.ReserveHope=0;
        r.HudStats.Remove("希望");
        Block("闪灵=7","余额待核");
        r.HudStats["希望"]="8/14";
        settings.Capacity=0;
        Block("闪灵=7","编队或容量待核");
        settings.Capacity=6;
        r.Team.Clear();
        Block("闪灵=7","编队或容量待核");
        r.Team.Add("米格鲁");
        var outdated=Meal.Diagnose(r,null);
        settings.ReserveHope=1;
        Meal.Compare13(r,outdated,pair,denied);
        Assert(denied.Last?.Reason=="编队或容量待核","旧编队的预留与本次不符",denied);
        settings.ReserveHope=0;
        r.Bag.Add(Meal.Black?new("零食盒","收藏品",id:"rogue_6_relic_assign_13"):
            Catalog.Sui?new("临渊符","收藏品",id:"rogue_5_relic_res_1"):new("未核收藏品","收藏品"));
        Block("闪灵=7","藏品归属或附加效果待核");
        r.Bag.Clear();
        Add("安赛尔");
        var paid=Try(spend,"闪灵=7");
        Assert(Pick(paid)=="闪灵"&&spend.Last?.Reason=="改为招募"&&
            spend.Last.Rows[0].Action is {Net:<0,Original:Actionability.Save},"旧负净分也能进入独立对照",spend);
        var free=Prefer("芙蓉");
        Assert(Pick(Try(free,"芙蓉=0"))=="芙蓉"&&free.Last?.Reason=="改为招募"&&
            Pick(Try(hold,"芙蓉=0"))==null,"免费零增益可选也可留",free);
        Add("闪灵");
        Assert(Pick(Try(spend,"闪灵=3"))=="闪灵"&&spend.Last?.Rows[0].Action.Promotion==true,
            "按本局精一比较进阶",spend);
        Block("*闪灵","资格或身份冲突");
    }
}
