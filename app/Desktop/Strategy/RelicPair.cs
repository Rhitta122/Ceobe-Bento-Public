// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using static Bento.Strategy.RelicLadder;
using static Bento.Strategy.TeamRelics;

namespace Bento.Strategy;

// One confirmed wearer must benefit from both halves. A future example comes
// only from this theme's table, never from another option in the same choice.
internal sealed class RelicPair
{
    readonly RelicShelf shelf;
    readonly HashSet<string> excluded;
    readonly Dictionary<Stat,Benefit[]> examples=new();
    RelicPair(RelicShelf shelf,HashSet<string> excluded){
        this.shelf=shelf;this.excluded=excluded;
    }

    internal static RelicPair? For(RelicShelf s,Offer[] options,int? gap,RelicOutlook plan){
        if(gap.HasValue||plan.Keep>0||plan.LifeNeeded>0||s.Missing.Length!=0||s.Scene.Coins is <0 or >999||
           s.Scene.Team is not {Length:>0 and <=24} team||team.Any(x=>!ActorSpec.Roles.Skip(1).Contains(x.Job))||
           options.Length is <1 or >12)return null;
        var seen=s.Held.Select(x=>x.Item.Id).ToHashSet(StringComparer.Ordinal);
        foreach(var o in options){
            var b=o.Candidate.Item;
            if(!o.Confirmed||o.RequiredForGoal||o.Price is not (>=0 and <=999)||
               o.Price>0&&s.Scene.Coins is not (>=0 and <=999)||
               o.Candidate.Stacks!=null||o.Candidate.Owners?.Length>0||
               s.Item(b.Id)!=b||!seen.Add(b.Id))return null;
        }
        return new(s,seen);
    }

    static string Attr(Stat k)=>k switch{
        Stat.Attack=>"atk",Stat.Speed=>"attack_speed",Stat.Defence=>"def",Stat.Hp=>"max_hp",_=>""
    };
    // A class-specific fee reduction alongside HP is not another combat bonus.
    static bool WithFee(Benefit b)=>b.Parts.Length==2&&
        b.Parts[0] is {key:"char_attribute_add"} fee&&fee.blackboard.Length==2&&fee.N("cost")<0&&
        b.Parts[1] is {key:"char_attribute_mul"} life&&life.blackboard.Length==2&&life.N("max_hp")>0&&
        fee.S("selector.profession")!=""&&fee.S("selector.profession")==life.S("selector.profession");
    // Restrict scoring to a single, resolved panel modifier. Timers, summons,
    // assigned recipients, random effects and conditional triggers stay separate.
    static bool Simple(Benefit b)=>b.Type=="收藏品"&&MarketMargin.Known(b)&&b.Grant==0&&
        (WithFee(b)||b.Parts.Length==1&&b.Parts[0].key is "char_attribute_add" or "char_attribute_mul"
            or "char_squad_attribute_add" or "char_squad_attribute_mul" or "layer_char_attribute_add");
    static bool Certain(Influence x,Stat k){
        if(!Simple(x.Source)||x.Mode!=Channel.Direct||x.Partial||x.Amount(k)<=0)return false;
        if(WithFee(x.Source))return k==Stat.Hp&&x.Terms.Length==2&&x.Amount(Stat.Cost)<0;
        if(x.Terms.Length!=1)return false;
        var p=x.Source.Parts[0];
        if(p.key=="layer_char_attribute_add")return k==Stat.Speed&&RelicMargin.Additive(x);
        if(p.key=="char_squad_attribute_mul")return FieldLinks.SquadScale(x,k);
        if(p.key=="char_squad_attribute_add")return k==Stat.Speed&&RelicMargin.Additive(x);
        string key=Attr(k);
        return p.key==(k==Stat.Speed?"char_attribute_add":"char_attribute_mul")&&
            p.blackboard.All(v=>v.key==key||v.key is "selector.profession" or "selector.buildable" or "selector.sub_profession");
    }

    string Later(Stat want,ActorSpec who,Situation local){
        if(!examples.TryGetValue(want,out var pool)){
            string attr=Attr(want);
            pool=shelf.Catalog.Where(b=>!excluded.Contains(b.Id)&&Simple(b)&&
                b.Parts[0].key is "char_attribute_mul" or "char_attribute_add"&&b.Parts[^1].N(attr)>0)
                .OrderByDescending(b=>b.Parts[0].Has("selector.profession"))
                .ThenBy(b=>b.Id,StringComparer.Ordinal).ToArray();
            examples.Add(want,pool);
        }
        foreach(var b in pool){
            if(who.Qualifies(b.Parts[0])!=true||!Certain(RelicEffect.Resolve(new(b),who,local),want))continue;
            string when=want is Stat.Hp or Stat.Defence?"要扛物理伤害":"能持续普攻";
            return $"若以后遇到{b.Name}，{who.Name}仍出战且{when}时再看{Delta.Tag(want)}搭配。";
        }
        return "";
    }

    // Where a physical hit is specified, the DEF half must actually lower
    // damage. A percentage increase on a zero base or at the damage floor fails.
    static bool Helps(TestBody sheet,Influence[] old,Influence add){
        var both=old.Append(add).ToArray();
        var once=RelicMath.Compare(sheet,both.Where(x=>x.Amount(Stat.Defence)==0).ToArray(),both);
        return once.After.Hurt<once.Before.Hurt&&once.After.Remains!=0;
    }

    internal Line Explain(Line row){
        var pick=row.Pick;
        var offer=pick.Entry.Candidate;
        if(row.Grade is not (Band.T1 or Band.T2)||row.Rescue||row.GoalReview||row.Promotion||row.Inspect||
           row.Minor||row.Synergy||row.ProjectedGrowth||pick.Priority is not (Tier.Focus or Tier.Core or Tier.Useful)||
           !Simple(offer.Item)||ShopChoice.LifeRisk(shelf,offer.Item))return row;
        var basis=shelf.Scene.With(shelf.Held.Append(offer)) with{Coins=pick.Remaining};
        string later="",why="";
        decimal bonus=0;
        foreach(var link in pick.People.Where(x=>x.Contributes&&x.Place is "主力" or "出战")
                     .OrderByDescending(x=>x.Place=="主力").ThenBy(x=>x.Name,StringComparer.Ordinal)){
            var actor=shelf.Roster.First(x=>x.Name==link.Name);
            if(!actor.Lineup||actor.Away)continue;
            var who=shelf.Find(actor.Name);
            var local=basis with{Skill=shelf.Slot(actor.Name),KnownRank=actor.UpgradeRank};
            var add=RelicEffect.Resolve(offer,who,local);
            Stat own=add.Amount(Stat.Attack)>0?Stat.Attack:add.Amount(Stat.Speed)>0?Stat.Speed:
                add.Amount(Stat.Hp)>0?Stat.Hp:Stat.Defence;
            Stat want=own switch{Stat.Attack=>Stat.Speed,Stat.Speed=>Stat.Attack,Stat.Hp=>Stat.Defence,_=>Stat.Hp};
            if(!Certain(add,own)||own==Stat.Speed&&link.SpeedGain is not >0)continue;
            var body=shelf.Cache.Saved(actor.Name)?.Body;
            bool guard=own is Stat.Hp or Stat.Defence;
            if(guard){
                if((actor.Work&Defence)==0||who.Branch=="crusher"||body?.Def==0||
                    body?.Incoming is Element.Arts or Element.Pure)continue;
            }else if((actor.Work&Damage)==0||body?.Atk==0||body?.Speed>=600)continue;
            var old=RelicMath.Apply(shelf.Held,who,local);
            if(!guard&&RelicMargin.Pending(old)||old.Any(x=>x.Amount(own)!=0||
               x.Partial&&x.Source.Parts.Any(p=>p.Has(Attr(own))||p.Has(Attr(want))))||
               !RelicMath.Combine(want,old))continue;
            var matches=old.Where(x=>x.Amount(want)!=0).ToArray();
            if(matches.Length==0){
                if(later.Length==0)later=Later(want,who,local);
                continue;
            }
            if(matches.Any(x=>!Certain(x,want)||!x.Source.Layered&&shelf.Held.Any(h=>h.Item.Id==x.Source.Id&&h.Stacks is not (null or 1))))continue;
            if(guard&&body is {Incoming:Element.Physical,Def:>0,EnemyAtk:not null}&&!Helps(body,old,add))continue;
            var held=matches.OrderByDescending(x=>x.Amount(want)).ThenBy(x=>x.Source.Id,StringComparer.Ordinal).First();
            // Small same-tier preference, once per confirmed contributor, with a
            // ceiling below one ordinary teammate. No DPS or proc rate inferred.
            bonus+=link.Place=="主力"?.25m:.125m;
            if(why=="")why=$"{who.Name}已有{held.Source.Name}的{Delta.Tag(want)}加成，这件补{Delta.Tag(own)}。"+
                (guard?"适合承受物理伤害，能否扛住还要看敌人。":"按持续普攻考虑，技能另核。");
        }
        if(bonus>0){
            bonus=Math.Min(.25m,bonus);
            return row with{Order=row.Order+bonus,ComboBonus=bonus,Reason=row.Reason+" · "+why};
        }
        return later.Length==0?row:row with{FollowUp=later,Reason=row.Reason+" · "+later};
    }
}
