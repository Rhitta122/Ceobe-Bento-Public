// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜
using System;
using System.Collections.Generic;
using System.Linq;
using static Bento.Strategy.RelicDraft;

namespace Bento.Strategy;

// Advisory only. Call with the real voucher, selected next fight and confirmed options.
// A roster entry is not a deployed operator. No file access, API or collection mutation.
public static class TeamRelics
{
    // Same single support slot in all four catalogues. Match both the
    // theme-qualified identifier and the title, never a “支援” substring.
    static readonly string[] Devices={"支援补给站","支援地雷组","支援轰隆隆","支援起重机","支援防暴桩","支援雾机"};
    internal static bool Tool(Benefit b){
        if(b.Theme is <3 or >6||b.Type!="支援道具")return false;
        int k=Array.IndexOf(Devices,b.Name);
        return k>=0&&b.Id==$"rogue_{b.Theme}_active_tool_{k+1}";
    }
    internal static string ToolNote(Benefit b,IEnumerable<Owned> bag){
        if(!Tool(b))return "";
        var found=bag.Select(x=>x.Item).Where(x=>x.Theme==b.Theme&&Tool(x)).ToArray();
        if(found.Length>1)return "支援道具只能留一件。已有多条记录，请先核对背包。";
        if(found.Length==0)return "支援道具只能留一件。先核对当前道具和下场的部署位置。";
        var old=found[0];
        if(old.Id==b.Id)return "支援道具已在用，同类不叠加。";
        return "确认获得会替换"+old.Name+"，两件不能同时生效。";
    }

    public const Role Damage=Role.Air|Role.Burst|Role.Area|Role.Flurry|Role.Arts;
    public const Role Defence=Role.Block|Role.Guard|Role.HoldThree|Role.HoldFour;

    // Pick an operator. Preserve the baseline evidence and damp only favourable adjustments.
    public static Row[] Draft(Roster team,Review[] baseline,Func<Review,Estimate?> preview)
    {
        var raw=Order(baseline,preview).OrderBy(x=>x.OldRank).ToArray();
        var accepted=new List<Row>();
        foreach(var row in raw)
        {
            var q=row.Base;
            if(row.Change<=0||row.Effect==null){accepted.Add(row);continue;}
            var skill=q.Bid.Member.Options.Single(s=>s.Slot==q.Slot);
            Role live=q.Improves.Aggregate(Role.None,(a,r)=>a|(r&skill.Primary));
            bool output=(live&Damage)!=0, defence=(live&Defence)!=0, deploy=(live&Role.Income)!=0;
            var effect=row.Effect;
            var relevant=effect with{
                SingleHitPct=output?effect.SingleHitPct:null,
                Items=effect.Items.Select(i=>i with{
                    AttackPct=output?i.AttackPct:Math.Min(0,i.AttackPct),
                    SpeedPoints=output?i.SpeedPoints:Math.Min(0,i.SpeedPoints),
                    HpPct=defence?i.HpPct:Math.Min(0,i.HpPct),
                    DefPct=defence?i.DefPct:Math.Min(0,i.DefPct),
                    Res=defence?i.Res:Math.Min(0,i.Res),
                    DeploymentSaved=deploy?i.DeploymentSaved:Math.Min(0,i.DeploymentSaved)
                }).ToArray()};
            int score=q.Gain<=0?0:Math.Max(0,Math.Min(row.Change,Order(new[]{q},_=>relevant)[0].Change));
            string why=score==0?"能吃到加成，但没有证据表明能补上当前短板":row.Why;
            // A secondary damage boost cannot displace a different, higher-priority answer.
            // An explicitly failed survival check on the other choice still matters.
            foreach(var ahead in accepted.Where(x=>x.Base.Status==Actionability.Take&&x.Effect?.LostSurvival!=true))
            {
                if(q.Utility+score<=ahead.Adjusted)continue;
                var other=ahead.Base;
                bool missing=other.Improves.Any(r=>team.Before.Missing.Contains(r)&&!q.Improves.Contains(r));
                bool different=!other.Improves.Intersect(q.Improves).Any();
                if(missing||different||other.Gain>q.Gain&&other.Improves.Except(q.Improves).Any()){
                    score=0;
                    why="保留更紧迫的补位，不为这件藏品改队";
                }
            }
            accepted.Add(row with{Change=score,Why=why});
        }
        var take=accepted.Where(x=>x.Base.Status==Actionability.Take)
            .OrderByDescending(x=>x.Adjusted).ThenBy(x=>x.OldRank).ToArray();
        int n=0;
        return accepted.Select((r,i)=>r.Base.Status==Actionability.Take?take[n++] with{Rank=i+1}:r).ToArray();
    }

    // Pick a relic. Slot refers to the actual selected skill, not an unlocked alternative.
    public sealed record Teammate(ActorSpec Person,Role Duties,bool? Active=null,bool Core=false,
        TestBody? Sheet=null,int? Slot=null)
    {
        internal int? KnownRank {get;init;}
    }
    public sealed record Offer(Owned Candidate,int? Price=0,bool Confirmed=true,bool RequiredForGoal=false);
    public enum Tier { Goal, Survival, Finish, Focus, Core, Useful, ProjectedFocus, ProjectedCore, Projected, Check, Bench, Unmatched, Risk, Blocked }
    public sealed record Link(string Name,string Place,string Detail,string[] Changes,bool Contributes=false)
    {
        internal decimal? SpeedGain {get;init;}
        internal decimal? RelativeAttack {get;init;}
    }
    public sealed record Pick(Offer Entry,Tier Priority,string Why,Link[] People,string[] Notices,int? Remaining)
    {
        public string Caption=>Entry.Candidate.Item.Name+" · "+Why;
        public int CoreCount=>People.Count(p=>p.Contributes&&p.Place=="主力");
        public int Coverage=>People.Count(p=>p.Contributes);
        public bool Immediate=>Priority is Tier.Goal or Tier.Survival or Tier.Finish or Tier.Focus or Tier.Core or Tier.Useful;
    }

    // Use only the current focus. A power shown on a sheet is not automatically a tactical gain.
    public static Pick[] Choose(Situation env,Teammate[] recruits,Owned[] held,Offer[] offers,
        Role focus=Role.None,int reserve=0)
    {
        if(env.Theme is <3 or >6||reserve<0||env.Coins<0||
           recruits.Any(x=>string.IsNullOrWhiteSpace(x.Person.Name))||
           recruits.GroupBy(x=>x.Person.Name).Any(g=>g.Count()!=1)||
           held.Any(x=>x.Item.Theme!=env.Theme)||held.GroupBy(x=>x.Item.Id).Any(g=>g.Count()>1))
            throw new ArgumentException("请先核对主题、重复名单、资源和已持有藏品");
        var confirmed=env.Team?.Select(x=>x.Name).ToArray();
        if(confirmed!=null&&(confirmed.Distinct().Count()!=confirmed.Length||
           confirmed.Except(recruits.Select(z=>z.Person.Name)).Any()||
           recruits.Any(z=>z.Active.HasValue&&z.Active!=confirmed.Contains(z.Person.Name))))
            throw new ArgumentException("已确认编队与招募名单冲突");
        var roster=recruits.Select(z=>z with{Active=confirmed?.Contains(z.Person.Name)??z.Active}).ToArray();
        bool project=roster.Any(x=>x.Active==null)&&!roster.Any(x=>x.Active==true);
        var before=env.With(held) with{Team=roster.All(x=>x.Active.HasValue)?
            roster.Where(x=>x.Active==true).Select(x=>x.Person).ToArray():null};
        var repeats=offers.GroupBy(x=>x.Candidate.Item.Id).Where(g=>g.Distinct().Skip(1).Any())
            .Select(g=>g.Key).ToArray();
        Pick Score(Offer o)
        {
            var item=o.Candidate.Item;
            var hits=new List<Link>();var warnings=new List<string>();
            int? left=o.Price>=0?before.Coins-o.Price:null;
            bool healing=false;
            Pick End(Tier tier,string why){
                if(healing&&tier is Tier.Focus or Tier.Core or Tier.Useful)
                    why+="。普通治疗可加快，技能期间另核，不按攻速等比折算治疗量";
                return new(o,tier,why,hits.ToArray(),warnings.Distinct().ToArray(),left);
            }
            if(item.Theme!=env.Theme||!o.Confirmed||repeats.Contains(item.Id))return End(Tier.Blocked,"候选或主题待确认");
            if(held.Any(x=>x.Item.Id==item.Id))return End(Tier.Blocked,"已经持有，不重复算");
            if(o.Price==null||o.Price<0||o.Price>0&&left==null)return End(Tier.Blocked,"请核对实际标价与余额");
            if(o.Price>0&&left<reserve)return End(Tier.Blocked,left<0?"余额不足":"会动用预留源石锭");
            if(Tool(item)){
                RelicEconomy.GoldBands(held,before.Coins,left,warnings);
                return End(Tier.Check,ToolNote(item,held));
            }
            var resources=RelicEconomy.Read(item);
            if(o.Price>0&&RelicEconomy.RevealGold(item) is >0 and var payout){
                if(left>999-payout){
                    left=null;
                    warnings.Add("确认实际到账后再算持锭档位。");
                }else resources=new(payout,0,0,0,0,0,0,0,0,0);
            }
            var after=RelicEconomy.Project(before.With(held.Concat(new[]{o.Candidate})),resources,left,warnings);
            var lifeCost=RelicEconomy.LifeWarning(before,held,item);
            if(lifeCost!="")warnings.Add(lifeCost);
            left=after.Coins;
            RelicEconomy.GoldBands(held,before.Coins,left,warnings);
            bool risk=item.Type=="负面项"||item.Id is "rogue_6_relic_fight_13" or "rogue_6_relic_fight_26",check=false,bench=false,use=false,core=false,goal=false,saves=false,finish=false;
            if(item.Id=="rogue_6_relic_fight_26")warnings.Add("精英生命 +10%，先核对能否击杀。战后 +40% 不计作现款");
            if(item.Id=="rogue_5_relic_fight_3")warnings.Add("仅作用于召唤物，不给召唤者加面板");
            if(item.Id=="rogue_3_relic_fight_17")warnings.Add("阻挡上限不代表触发，须实际同时挡三，持续 30 秒");
            if(item.Id=="rogue_4_relic_fight_6")warnings.Add("核对主力站位，只有蓝点周围八格内可用");
            if(project)warnings.Add("仅按已招名单推演，未假定实际编队或在场人数");
            if(o.RequiredForGoal)warnings.Add("已标记为本局目标的必要条件，先核对前置");
            foreach(var actor in roster)
            {
                var who=actor.Person;
                var local=after with{Skill=actor.Slot,KnownRank=actor.KnownRank};
                var old=RelicMath.Apply(held,who,before with{Skill=actor.Slot,KnownRank=actor.KnownRank});
                var paid=RelicMath.Apply(held,who,local);
                var add=RelicEffect.Resolve(o.Candidate,who,local);
                bool active=actor.Active==true, potential=project&&actor.Active==null;
                bool changed=old.Any(x=>!paid.Any(y=>y.Source.Id==x.Source.Id&&y.Terms.SequenceEqual(x.Terms)))||
                    paid.Any(x=>old.All(y=>y.Source.Id!=x.Source.Id));
                if(changed&&actor.Active!=false){
                    check=true;
                    warnings.Add(who.Name+" · 选择后原藏品会变动，核对净收益");
                }
                if(!add.Relevant&&!changed)continue;
                var now=add.Relevant?paid.Concat(new[]{add}).ToArray():paid;
                var sheet=actor.Sheet;
                bool valid=sheet!=null&&sheet.Safe&&(sheet.Slot==0||sheet.Slot==actor.Slot);
                var calc=RelicMath.Compare(valid?sheet!:new TestBody(),old,now);
                decimal? speed=add.Amount(Stat.Speed)>0?RelicMargin.Speed(old,now,calc):null;
                bool uncertainSpeed=add.Amount(Stat.Speed)>0&&RelicMargin.Pending(now);
                bool clash=add.Terms.Any(t=>!RelicMath.Combine(t.Key,now))||uncertainSpeed;
                bool doubt=add.Partial||clash||add.Terms.Length==0||
                    add.Mode is Channel.Check or Channel.Price or Channel.Utility||
                    !valid&&sheet!=null;
                var details=add.Relevant?add.Summary:"影响原有藏品";
                if(changed)details+=" · "+string.Join("，",old.Select(x=>x.Value))+" → "+string.Join("，",paid.Select(x=>x.Value));
                if(uncertainSpeed)details+=" · 攻速条件待核，先确认余额、编队或触发条件";
                else if(clash)details+=" · 同类叠加待核";
                if(!valid&&sheet!=null)details+=" · 技能或面板待核";
                if(!changed&&add.Mode is (Channel.Utility or Channel.Price)){check=true;continue;}
                hits.Add(new(who.Name,actor.Active==null?"已招待定":!active?"替补":actor.Core?"主力":"出战",details,calc.Changes){
                    SpeedGain=speed,RelativeAttack=add.Amount(Stat.Attack)>0?RelicMargin.Attack(old,now):null
                });
                if(!active&&!potential){if(actor.Active==null)check=true;else bench=true;continue;}
                if(calc.Lost){risk=true;warnings.Add(who.Name+" · 受击后将倒下");}
                if(add.Adverse){risk=true;warnings.Add(who.Name+" · 有负面效果");}
                if(doubt){
                    // A known non-recipient (e.g. an attack-charge skill) cannot invalidate
                    // a separately confirmed beneficiary. Conflicting stacks still stop promotion.
                    if(clash||add.Partial||!valid&&sheet!=null)check=true;
                    warnings.Add(who.Name+" · 仅按已确认效果判断，另看触发条件");
                    continue;
                }
                var a=calc.Before;var b=calc.After;
                if(add.Mode==Channel.Trigger&&add.Source.Id is "rogue_5_relic_fight_13" or "rogue_3_relic_book_8" or "rogue_5_relic_legacy_53"&&Conditional.Natural(who,actor.Slot)!=true)continue;
                if(active&&a.Remains==0&&b.Remains>0){
                    if(old.Concat(now).Any(x=>x.Partial&&(x.Mode is Channel.Direct or Channel.Target ||x.Source.Actors||x.Source.Foe))){
                        check=true;warnings.Add(who.Name+" · 仍有影响承伤的条件待核，不保证存活");
                    }else saves=true;
                }
                bool offense=calc.Percent>0||add.Amount(Stat.Attack)>0&&calc.Percent==null||
                    add.Amount(Stat.Speed)>0&&(speed is >0||speed==null&&a.Speed==null);
                bool defence=b.Remains>a.Remains||add.Amount(Stat.Hp)>0||add.Amount(Stat.Block)>0||
                    (a.Hurt==null&&(add.Amount(Stat.Defence)>0||add.Amount(Stat.Armour)>0||add.Amount(Stat.Resist)>0));
                bool sp=add.Amount(Stat.Recovery)>0||add.Amount(Stat.StartSp)>0||add.Amount(Stat.SkillCost)<0;
                var roles=(offense?Damage:Role.None)|(defence?Defence:Role.None)|
                    (add.Amount(Stat.Cost)<0?Role.Income:Role.None)|(sp?actor.Duties:Role.None);
                if(active&&MarketContext19.Healing(actor,o,add,speed)){
                    roles|=Role.Heal;
                    healing=true;
                }
                var benefits=roles&actor.Duties;
                if(active&&(actor.Duties&Damage)!=0&&a.Hit<a.EnemyLife&&b.Hit>=b.EnemyLife&&b.EnemyLife>0)finish=true;
                bool measured=calc.Percent>0||b.Remains>a.Remains;
                if(benefits==Role.None&&!(actor.Duties==Role.None&&measured)){
                    warnings.Add(who.Name+(speed is <=0?" · 这次没有净增攻速，保留原方案":" · 属性与当前职责的关系待核"));
                    continue;
                }
                hits[hits.Count-1]=hits[hits.Count-1] with{Contributes=true};
                use=true;core|=actor.Core;goal|=(benefits&focus)!=0;
            }
            if(lifeCost!="")return End(Tier.Risk,lifeCost);
            if(risk)return End(Tier.Risk,"有代价，先核对生存与负面效果");
            if(o.RequiredForGoal)return End(Tier.Goal,"本局已选目标的前置");
            if(resources!=null){
                // Never displace an urgent combat option with a generic currency reward.
                if(resources.Hp>0&&resources.Cap==0&&before.Hearts==before.Ceiling&&before.Hearts>0&&
                   item.Parts.Length==1)return End(Tier.Check,"已满生命，核对是否有溢出转化");
                if(resources.Gold>0&&left!=null&&before.Coins!=null)
                    return End(Tier.Check,"源石锭净变化 "+(left.Value-before.Coins.Value).ToString("+0;-0;0")+"，结合下一站取舍");
                return End(Tier.Check,"即时资源与队伍需求分开核对");
            }
            if(check||item.Tool||item.OnlyFlow||item.Career||roster.Length==0)
                return End(Tier.Check,"条件或净收益待核，暂不直接推荐");
            if(saves)return End(Tier.Survival,"本次对照能多扛下这一击");
            if(finish)return End(Tier.Finish,"本次对照单击能达到敌方生命上限");
            if(project&&use)return End(goal?Tier.ProjectedFocus:core?Tier.ProjectedCore:Tier.Projected,
                goal?"已招干员可补当前重点，待确认编队":core?"已招主力可能受益，待确认编队":"已招干员可能受益，待确认编队");
            if(goal)return End(Tier.Focus,"能补当前重点");
            if(core)return End(Tier.Core,"增强当前主力");
            if(use)return End(Tier.Useful,"有出战干员能用");
            if(warnings.Count>0&&hits.Any(x=>x.Place!="替补"))return End(Tier.Check,"收益与职责尚待核对");
            if(bench)return End(Tier.Bench,"仅替补可能受益，暂不改队");
            return End(Tier.Unmatched,"与当前阵容不匹配");
        }
        return offers.GroupBy(x=>x.Candidate.Item.Id).Select(g=>Score(g.First()))
            .OrderBy(x=>x.Priority).ThenByDescending(x=>x.CoreCount)
            .ThenByDescending(x=>x.Coverage).ThenBy(x=>x.Entry.Price).ToArray();
    }
}
