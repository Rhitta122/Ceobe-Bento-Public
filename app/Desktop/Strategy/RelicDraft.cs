// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bento.Strategy;

// Adapter over the current ticket, after the normal feasibility and skill evaluation.
// All figures refer to the same candidate, skill and target with vs without held effects.
public static class RelicDraft
{
    public sealed record Insight(string Id, string Name, string Detail, bool Effective,
        decimal AttackPct=0, decimal HpPct=0, decimal DefPct=0, decimal Res=0,
        decimal SpeedPoints=0, decimal DeploymentSaved=0);
    public sealed record Estimate(Insight[] Items, string[] Changes, decimal? SingleHitPct=null,
        bool LostSurvival=false, bool Incomplete=false);
    public sealed record Row(Review Base, int OldRank, int Rank, int Change, Estimate? Effect, string Why)
    {
        public int Adjusted => Base.Utility + Change;
        public string Caption => $"第 {OldRank} → {Rank} 位  ·  抓位分 {Base.Utility} → {Adjusted}";
    }

    // Advisory points only. No effect can change price, reserve, role coverage or eligibility.
    // Collapse equal source IDs, never re-award an existing passive for promoting its owner.
    public static Row[] Order(IEnumerable<Review> baseline, Func<Review, Estimate?> forecast)
    {
        var rows=baseline.Select((q,i)=>{
            var estimate=q.Status==Actionability.Invalid||q.Bid.Member==null?null:forecast(q);
            Row Keep(string why,int points=0)=>new(q,i+1,i+1,points,estimate,why);
            if(estimate==null||estimate.Items.Length==0)return Keep("没有已确认的适用加成");
            if(q.Status!=Actionability.Take||q.Slot==null||q.Utility<=0)return Keep("保留原有资格、费用和席位判断");
            if(q.Bid.Promotion)return Keep("已享有的加成不作为进阶的新收益");
            if(q.Limited||q.Loses.Length>0||estimate.Incomplete)return Keep("条件未核全或会丢失职责，仅展示");
            var on=estimate.Items.Where(x=>x.Effective&&!string.IsNullOrWhiteSpace(x.Id)).ToArray();
            if(on.Length==0&&!estimate.SingleHitPct.HasValue)return Keep("条件未确认或仅影响队友，不提前加分");
            if(on.GroupBy(x=>x.Id,StringComparer.Ordinal).Any(g=>g.Distinct().Skip(1).Any()))
                return Keep("同一来源信息不一致，先核对");
            on=on.Distinct().ToArray();
            var skill=q.Bid.Member!.Options.FirstOrDefault(x=>x.Slot==q.Slot);
            if(skill==null)return Keep("先核实本次选择的技能");
            bool needs(Role r)=>(r&skill.Primary)!=0&&q.Improves.Any(x=>(x&r)!=0);
            bool tank=needs(Role.Guard|Role.Block|Role.HoldThree|Role.HoldFour);
            bool damage=needs(Role.Burst|Role.Air|Role.Area|Role.Flurry|Role.Arts);
            bool attack=damage||needs(Role.Heal);
            // Bound same-stat contributions when the game stacking formula is not known.
            // These are heuristic inputs, never displayed as cumulative percentage gains.
            decimal Signal(Func<Insight,decimal> pick)
            {
                var s=on.Select(pick).DefaultIfEmpty(0m).ToArray();
                return Math.Max(0,s.Max())+Math.Min(0,s.Min());
            }
            decimal a=Signal(x=>x.AttackPct), hp=Signal(x=>x.HpPct), armor=Signal(x=>x.DefPct);
            decimal speed=Signal(x=>x.SpeedPoints), res=Signal(x=>x.Res);
            decimal dp=Signal(x=>x.DeploymentSaved);
            decimal hit=estimate.SingleHitPct??0;
            decimal output=damage&&estimate.SingleHitPct.HasValue?
                Math.Max(-8m,Math.Min(8m,hit/12m)):a/(attack?7m:20m);
            decimal health=hp/(tank?9m:17m)+armor/(tank?15m:35m)+res/(tank?12m:30m);
            decimal value=output+health+speed/(attack?14m:30m)+dp/2m;
            if(estimate.LostSurvival)value=Math.Min(-5m,value);
            int change=(int)Math.Round(Math.Max(-10m,Math.Min(10m,value)),MidpointRounding.AwayFromZero);
            // Keep Take positive. A lethal matchup gets an explicit warning even at the floor.
            change=Math.Max(change,1-q.Utility);
            return Keep(estimate.LostSurvival?"受到这次攻击会倒下，优先核对生存":
                change==0?"已展示效果，原顺序可保留":"按本券所补职责微调，分数不代表伤害或胜率",change);
        }).ToArray();
        if(rows.All(r=>r.Change==0))return rows;
        // Never move a Take past another status, even for a caller using custom group ordering.
        var take=rows.Where(r=>r.Base.Status==Actionability.Take)
            .OrderByDescending(r=>r.Adjusted).ThenBy(r=>r.OldRank).ToArray();
        int n=0;
        return rows.Select((r,i)=>r.Base.Status==Actionability.Take?
            take[n++] with{Rank=i+1}:r).ToArray();
    }
}
