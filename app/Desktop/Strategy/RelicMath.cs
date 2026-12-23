// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;

namespace Bento.Strategy;

public enum Element { Unset, Physical, Arts, Pure }
public sealed class TestBody
{
    // The caller supplies stats before this set of relics, not the in-combat panel with relics.
    public decimal? Hp {get;set;}
    public decimal? Atk {get;set;}
    public decimal? Def {get;set;}
    public decimal? Res {get;set;}
    public decimal? Speed {get;set;}
    public decimal? EnemyHp {get;set;}
    public decimal? EnemyDef {get;set;}
    public decimal? EnemyRes {get;set;}
    public decimal? EnemyAtk {get;set;}
    public Element Hit {get;set;}
    public Element Incoming {get;set;}
    public decimal? Buff {get;set;}
    public decimal? Scale {get;set;}
    public int? Hits {get;set;}
    public decimal? Seconds {get;set;}
    public int Slot {get;set;} // 0 = no skill-specific assumption
    public bool Safe=>Slot is >=0 and <=3&&Hit is >=Element.Unset and <=Element.Pure&&Incoming is >=Element.Unset and <=Element.Pure&&
        Hp is null or >0 and <=100000000&&Atk is null or >=0 and <=10000000&&Def is null or >=0 and <=10000000&&
        Res is null or >=-100 and <=100&&Speed is null or >=20 and <=600&&EnemyHp is null or >0 and <=1000000000&&
        EnemyDef is null or >=0 and <=10000000&&EnemyRes is null or >=-100 and <=100&&EnemyAtk is null or >=0 and <=10000000&&
        Buff is null or >=-100 and <=5000&&Scale is null or >0 and <=10000&&Hits is null or >0 and <=10000&&Seconds is null or >=.1m and <=86400;
}
public sealed record OutputView(decimal? Life,decimal? Attack,decimal? Defence,decimal? Resistance,decimal? Speed,
    decimal? Hit,decimal? Total,decimal? Average,decimal? Hurt,decimal? Remains,decimal? Survives,decimal? EnemyLife,decimal? EnemyArmour);
public sealed record Bench(OutputView Before,OutputView After,string[] Changes,string[] Caveats)
{
    public decimal? Percent=>Before.Hit is >0&&After.Hit!=null?100*(After.Hit/Before.Hit-1):null;
    public bool Lost=>Before.Remains is >0&&After.Remains==0;
}
public static class RelicMath
{
    public static decimal? Damage(Element k,decimal? n,decimal? armor,decimal? resistance)
    {
        if(n is not decimal v||v<0)return null;
        return k switch {
            Element.Physical when armor is decimal d=>Math.Max(v*.05m,v-Math.Max(0,d)),
            Element.Arts when resistance is decimal r=>Math.Max(v*.05m,v*(1-Math.Max(0,r)/100)),
            Element.Pure=>v,_=>null
        };
    }
    public static decimal? Value(decimal? x,decimal pct)=>x*Math.Max(0,1+pct/100);
    // Collection runes of one known class add within that class. Effects
    // applied after the rune layer (or attached to skills) are not interchangeable.
    public static bool Combine(Stat key,IEnumerable<Influence> powers)
    {
        var effects=powers.Where(p=>p.Terms.Any(t=>t.Key==key)).GroupBy(y=>y.Source.Id)
            .Select(g=>g.First()).ToArray();
        if(effects.Length<2)return true;
        if(key==Stat.Speed)return effects.All(p=>p.Source.Theme==effects[0].Source.Theme&&RelicMargin.Additive(p));
        string column=key switch {Stat.Attack=>"atk",Stat.Hp=>"max_hp",Stat.Defence or Stat.Armour=>"def",
            Stat.Speed=>"attack_speed",Stat.Resist=>"magic_resistance",Stat.Cost or Stat.CostRate=>"cost",Stat.Block=>"block_cnt",_=>""};
        bool pct=key is Stat.Attack or Stat.Hp or Stat.Defence or Stat.CostRate;
        if(column=="")return false;
        string tag=pct?"char_attribute_mul":"char_attribute_add";
        return effects.All(p=>p.Source.Theme==effects[0].Source.Theme&&(FieldLinks.SquadScale(p,key)||
            !p.Partial&&p.Mode==Channel.Direct&&p.Source.Parts.Any(x=>x.key==tag&&x.Has(column))&&
            p.Source.Parts.Where(x=>x.Has(column)).All(x=>
                x.key==tag&&!x.Has("roguelike_final_scale_layer_first")||
                key==Stat.Attack&&x.key=="global_buff_normal"&&x.Effect=="enemy_atk_down"&&
                x.blackboard.Length==2&&p.Amount(Stat.FoeAttack)!=0)));
    }
    public static OutputView Compute(TestBody sheet,IEnumerable<Influence> powers,ICollection<string> warns)
    {
        if(!sheet.Safe)throw new ArgumentOutOfRangeException(nameof(sheet));
        var source=powers.GroupBy(x=>x.Source.Id,StringComparer.Ordinal).Select(g=>g.First()).ToArray();
        var values=new Dictionary<Stat,decimal?>();
        foreach(var group in source.SelectMany(r=>r.Terms.Select(v=>(id:r.Source.Id,v))).GroupBy(x=>x.v.Key))
        {
            bool conflict=group.Select(x=>x.id).Distinct().Count()>1&&!Combine(group.Key,source);
            if(conflict)warns.Add(Delta.Tag(group.Key)+"有多件同类来源，叠加待核");
            values[group.Key]=conflict?null:group.Sum(x=>x.v.Value);
        }
        decimal? N(Stat k)=>values.TryGetValue(k,out var x)?x:0;
        decimal? Scaled(decimal? x,Stat k)=>N(k) is decimal n?Value(x,n):null;
        decimal? hp=Scaled(sheet.Hp,Stat.Hp),atk=Scaled(sheet.Atk,Stat.Attack);
        decimal? def=Scaled(sheet.Def+N(Stat.Armour),Stat.Defence);
        decimal? res=sheet.Res+N(Stat.Resist);
        if(res is >100)res=100;
        decimal? speed=sheet.Speed+N(Stat.Speed);
        if(RelicMargin.Pending(source)){
            speed=null;warns.Add("有攻速条件待核，先确认余额、编队或触发条件");
        }
        if(speed.HasValue)speed=Math.Max(20,Math.Min(600,speed.Value));
        decimal? enemyHp=Scaled(sheet.EnemyHp,Stat.FoeHp);
        decimal? armor=Scaled(sheet.EnemyDef,Stat.FoeDef);
        var effective=armor*(1-N(Stat.Penetration)/100);
        var enemyRes=Scaled(sheet.EnemyRes+N(Stat.FoeResist),Stat.FoeResistPct);
        bool noSkill=source.Any(p=>p.Source.Grant==10&&p.Terms.Length>0);
        bool blocked=noSkill&&(sheet.Slot>0||sheet.Buff is not (null or 0)||sheet.Scale is not (null or 100));
        if(blocked)warns.Add("指中狼禁用技能。清空技能序号及技能加成后可比较普通单击");
        var strike=blocked?null:Damage(sheet.Hit,Value(atk,sheet.Buff??0)*(sheet.Scale??100)/100,effective,enemyRes);
        decimal? dmg=sheet.Hit switch {
            Element.Physical=>Scaled(strike,Stat.Physical),Element.Arts=>Scaled(Scaled(strike,Stat.Arts),Stat.ArtsOut),
            Element.Pure=>Scaled(strike,Stat.Pure),_=>null
        };
        var total=noSkill?null:dmg*sheet.Hits;
        var hurt=Scaled(Damage(sheet.Incoming,Scaled(sheet.EnemyAtk,Stat.FoeAttack),def,res),Stat.FoeDamage);
        if(sheet.Incoming==Element.Physical)hurt=Scaled(hurt,Stat.TakenPhysical);
        if(source.Any(p=>p.HitLimit.HasValue)){
            if(hp is >0&&hurt!=null){
                hurt=Math.Min(hurt.Value,hp.Value*source.Where(p=>p.HitLimit.HasValue).Min(p=>p.HitLimit!.Value));
                warns.Add("按单次受击上限对照，连续多段及额外结算另核");
            }else if(hp is not >0){hurt=null;warns.Add("缺少有效生命上限，不能核算单次受击上限");}
        }
        decimal? remain=hp-hurt;
        if(remain<0)remain=0;
        decimal? lives=hp is >0&&hurt is >0?Math.Ceiling(hp.Value/hurt.Value)-1:null;
        return new(hp,atk,def,res,speed,dmg,total,total/sheet.Seconds,hurt,remain,lives,enemyHp,armor);
    }
    public static Bench Compare(TestBody sheet,Influence[] baseline,Influence[] current)
    {
        var notes=new List<string>();var rows=new List<string>();
        var a=Compute(sheet,baseline,notes);var b=Compute(sheet,current,notes);
        rows.AddRange(RelicMargin.Explain(baseline,current,a,b));
        void Line(string k,decimal? before,decimal? after)
        {
            if(!before.HasValue||!after.HasValue||after==before)return;
            rows.Add(k+" "+Delta.Fmt(before.Value)+" → "+Delta.Fmt(after.Value));
        }
        Line("生命上限",a.Life,b.Life);Line("攻击",a.Attack,b.Attack);Line("防御",a.Defence,b.Defence);
        Line("法抗",a.Resistance,b.Resistance);Line("攻速",a.Speed,b.Speed);
        Line("单击",a.Hit,b.Hit);Line("等额总伤",a.Total,b.Total);Line("区间 DPS",a.Average,b.Average);
        // Repeated equal damage only. This compares hit counts, never elapsed
        // time, skill coverage, simultaneous hits or an actual kill guarantee.
        if(sheet.Safe && a.Hit is decimal oldHit && b.Hit is decimal newHit &&
           a.EnemyLife is decimal oldHp && b.EnemyLife is decimal newHp &&
           oldHit>0 && newHit>0 && oldHp>0 && newHp>0 &&
           (oldHit!=newHit || oldHp!=newHp) && notes.Count==0 &&
           !baseline.Concat(current).Any(v=>v.Partial || v.Source.Grant==13) &&
           oldHit>=oldHp/9999m && newHit>=newHp/9999m){
            var needBefore=Math.Ceiling(oldHp/oldHit);
            var needAfter=Math.Ceiling(newHp/newHit);
            rows.Add("满血敌人按等额伤害、不计回复 · "+
                (needBefore==needAfter?"仍需 "+needAfter+" 击":needBefore+" → "+needAfter+" 击"));
        }
        Line("承伤",a.Hurt,b.Hurt);Line("满血受击后",a.Remains,b.Remains);Line("可存活次数",a.Survives,b.Survives);
        Line("敌防",a.EnemyArmour,b.EnemyArmour);Line("敌生命上限",a.EnemyLife,b.EnemyLife);
        if(current.Any(v=>v.Source.Grant==13&&v.Terms.Length>0))notes.Add("自动触发，固定时长无法推算实际技能覆盖");
        if(current.Any(v=>v.Partial))notes.Add("有触发或对象待核，只比较已知项");
        if(sheet.Atk==null)notes.Add("未填攻击");
        if(sheet.Hp==null)notes.Add("未填生命上限");
        if(sourceHasGuard(current))notes.Add("护盾、闪避与屏障未抵减本次承伤");
        static bool sourceHasGuard(Influence[] powers)=>powers.Any(x=>x.Terms.Any(t=>t.Key is Stat.EvadeBoth or Stat.EvadePhys or Stat.EvadeArts)
              ||x.Action.Contains("屏障")||x.Action.Contains("护盾"));
        if(sheet.Hit==Element.Unset)notes.Add("未选单击类型");
        if(sheet.Hit==Element.Physical&&sheet.EnemyDef==null)notes.Add("未填敌防");
        if(sheet.Hit==Element.Arts&&sheet.EnemyRes==null)notes.Add("未填敌法抗");
        if(sheet.Incoming==Element.Unset||sheet.EnemyAtk==null)notes.Add("未设受击条件");
        else if(sheet.Incoming==Element.Physical&&sheet.Def==null||sheet.Incoming==Element.Arts&&sheet.Res==null)notes.Add("防御或法抗待补");
        if(sheet.Hits==null||sheet.Seconds==null)notes.Add("总伤与 DPS 需要等额段数和时长");
        if(current.Any(x=>x.Amount(Stat.Speed)!=0)&&sheet.Hits!=null)notes.Add("段数按手填固定，未从攻速推算技能次数");
        return new(a,b,rows.Distinct().ToArray(),notes.Distinct().ToArray());
    }
    public static Influence[] Apply(IEnumerable<Owned> entries,ActorSpec who,Situation context)
        =>entries.Where(b=>b.Item.Theme==context.Theme)
            .GroupBy(b=>b.Item.Id,StringComparer.Ordinal).Select(g=>RelicEffect.Resolve(g.First(),who,context))
            .Where(r=>r.Relevant).ToArray();
    public static RelicDraft.Estimate? ForTicket(Owned[] held,ActorSpec who,Situation env,TestBody? sheet,int? slot)
    {
        var powers=Apply(held,who,env).Where(x=>x.Mode!=Channel.Utility&&
            (x.Mode!=Channel.Check||x.Source.Actors||x.Source.Foe||x.Source.Name=="未叙魔王残片")).ToArray();
        if(powers.Length==0)return null;
        bool matched=sheet!=null&&sheet.Safe&&(sheet.Slot==0||sheet.Slot==slot);
        var compare=Compare(matched?sheet!:new TestBody(),Array.Empty<Influence>(),powers);
        var entries=powers.Select(p=>new RelicDraft.Insight(p.Source.Id,p.Source.Name,
            p.Summary+(p.Terms.Length==0||p.Partial?" · "+p.Source.Text:""),
            p.Mode==Channel.Direct&&!p.Partial,p.Amount(Stat.Attack),p.Amount(Stat.Hp),p.Amount(Stat.Defence),
            p.Amount(Stat.Resist),RelicMargin.QuotePoints(p,matched?sheet!.Speed:null,compare),-p.Amount(Stat.Cost))).ToArray();
        var clashes=compare.Caveats.Where(s=>s.Contains("叠加待核")||s.Contains("攻速条件待核")).ToArray();
        bool doubt=clashes.Length>0||powers.Any(p=>p.Partial&&p.Mode is Channel.Direct or Channel.Target||
            p.Mode==Channel.Check&&p.Source.Actors);
        var changes=compare.Changes.Concat(clashes).ToList();
        if(!matched)changes.Add(sheet==null?"未设个人面板，仅对照明示加成":"所选技能或参数不同，不套用旧面板");
        return new(entries,changes.ToArray(),matched?compare.Percent:null,matched&&compare.Lost,doubt);
    }
}
