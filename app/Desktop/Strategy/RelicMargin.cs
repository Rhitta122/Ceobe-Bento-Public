// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using System;
using System.Linq;
using System.Collections.Generic;

namespace Bento.Strategy;

// Compare resolved, distinct sources for one actor. An attribute on an enemy,
// a timed ability, and a voucher recipient are not squad collection runes.
internal static class RelicMargin
{
    static bool Known(Influence power,BuffPart part)
    {
        if(part.Has("roguelike_final_scale_layer_first")||part.IsEnemy||part.IsEquipment)return false;
        if(part.key=="char_attribute_add")return true;
        var item=power.Source;
        decimal points=part.N("attack_speed");
        if(part.key=="layer_char_attribute_add"&&part.blackboard.Length==3&&
           part.S("stack_by_res")=="rogue_"+item.Theme+"_gold"&&part.N("stack_by_res_cnt")==5){
            return (item.Theme,item.Id,points) switch{
                (3,"rogue_3_relic_legacy_158",7) or (4,"rogue_4_relic_legacy_146",7) or
                (5,"rogue_5_relic_legacy_41",7) or (6,"rogue_6_relic_legacy_60",7) or
                (4,"rogue_4_relic_legacy_174",3) or (4,"rogue_4_relic_legacy_175",5)=>true,
                _=>false
            };
        }
        if(part.key!="char_squad_attribute_add"||part.blackboard.Length!=2||points!=6)return false;
        return (item.Theme,item.Id,part.S("selector.profession")) switch{
            (3,"rogue_3_relic_legacy_7","medic|sniper") or (4,"rogue_4_relic_legacy_6","medic|sniper") or
            (3,"rogue_3_relic_legacy_9","caster|special") or (4,"rogue_4_relic_legacy_8","caster|special")=>true,
            _=>false
        };
    }

    internal static bool Additive(Influence power)
    {
        if(power.Mode!=Channel.Direct||power.Partial||power.Source.Grant!=0)return false;
        var parts=power.Source.Parts.Where(p=>p.Has("attack_speed")).ToArray();
        return parts.Length>0&&parts.All(p=>Known(power,p));
    }

    internal static bool Pending(IEnumerable<Influence> rows)=>rows.Any(x=>x.Partial&&
        x.Source.Parts.Any(p=>p.IsPeople&&p.Has("attack_speed")&&!p.IsEnemy&&!p.IsEquipment));

    static decimal? SpeedSum(Influence[] values)
    {
        if(Pending(values))return null;
        var rows=values.Where(x=>x.Amount(Stat.Speed)!=0).DistinctBy(x=>x.Source.Id).ToArray();
        return rows.All(Additive)?rows.Sum(r=>r.Amount(Stat.Speed)):null;
    }

    // If both readings are known, use the *net* change. Otherwise keep the
    // raw difference conditional; even a minimum-speed body caps at +580.
    internal static decimal? Speed(Influence[] before,Influence[] now,Bench result)
    {
        if(result.Before.Speed is decimal a&&result.After.Speed is decimal b)return b-a;
        if(SpeedSum(before) is not decimal x||SpeedSum(now) is not decimal y)return null;
        return Math.Min(580,y)-Math.Min(580,x);
    }

    internal static decimal? Attack(Influence[] before,Influence[] now)
    {
        if(!before.Any(x=>x.Amount(Stat.Attack)>0)||!RelicMath.Combine(Stat.Attack,now)||
           !RelicMath.Combine(Stat.Attack,before))return null;
        bool Direct(Influence x)=>x.Amount(Stat.Attack)==0||FieldLinks.SquadScale(x,Stat.Attack)||!x.Partial&&x.Mode==Channel.Direct&&
            x.Source.Parts.Any(p=>p.key=="char_attribute_mul"&&p.Has("atk")&&!p.Has("roguelike_final_scale_layer_first"));
        if(!before.All(Direct)||!now.All(Direct))return null;
        decimal Basis(Influence[] src)=>100m+src.DistinctBy(x=>x.Source.Id).Sum(x=>x.Amount(Stat.Attack));
        decimal a=Basis(before),b=Basis(now);
        // This is relative to the previous collection layer, never the damage multiplier.
        return a>100&&b>a?100*(b-a)/a:null;
    }

    internal static string[] Explain(Influence[] before,Influence[] now,OutputView a,OutputView b)
    {
        var lines=new List<string>();
        if(SpeedSum(before) is decimal old&&SpeedSum(now) is decimal sum&&old!=sum){
            decimal net=sum-old;
            var label="攻速词条 "+Delta.Sign(old)+" → "+Delta.Sign(sum);
            if(a.Speed is decimal from&&b.Speed is decimal to){
                if(to==600&&net>to-from)
                    lines.Add(label+"，受 600 上限影响，本次有效 "+Delta.Sign(to-from)+"，溢出 "+Delta.Fmt(net-(to-from)));
                else if(old!=0||now.Count(x=>x.Amount(Stat.Speed)!=0)>1)
                    lines.Add(label+"，净变化 "+Delta.Sign(to-from));
            }else if(old>=580&&sum>=580)
                lines.Add(label+"，在本次同区假设下已达 600 上限");
            else lines.Add(label+"，净变化 "+Delta.Sign(net)+"（未填基础攻速，未计上限）");
        }
        if(Attack(before,now) is decimal delta)
            lines.Add("相较原有加成，攻击力再增 "+Delta.Fmt(delta)+"%（只算同类词条）");
        return lines.ToArray();
    }

    internal static decimal QuotePoints(Influence x,decimal? basis,Bench result)
    {
        decimal speed=x.Amount(Stat.Speed);
        if(speed<=0)return speed;
        // The draft takes a maximum rather than summing aliases. Bound each
        // positive signal by the known headroom without rewriting item text.
        if(basis is decimal s&&result.After.Speed is decimal after)
            return Math.Min(speed,Math.Max(0,after-s));
        return Math.Min(580,speed);
    }

    internal static bool Summary(string text)=>text.StartsWith("攻速词条 ",StringComparison.Ordinal)||
        text.StartsWith("相较原有加成",StringComparison.Ordinal);

    internal static Influence? Hand(Benefit row,ActorSpec who,Situation env)
    {
        bool chain=row.Theme==3&&row.Id=="rogue_3_relic_legacy_133";
        bool time=row.Theme==4&&row.Id=="rogue_4_relic_hand_4"||
            row.Theme==5&&row.Id=="rogue_5_relic_return_34";
        if(!chain&&!time)return null;
        var part=row.Parts.FirstOrDefault();
        if(part==null||part.key!="global_buff_normal")return null;
        Influence Explain(string message,Channel lane=Channel.Trigger)=>new(row,lane,Array.Empty<Delta>(),
            message==""?Array.Empty<string>():new[]{message},lane==Channel.Check);
        bool? match=who.Qualifies(part);
        if(match!=true)return match==false?Explain("",Channel.Excluded):Explain("请核对职业分支",Channel.Check);
        var actor=env.At?.Who==who.Name&&who.Name!=""?env.At:null;
        if(chain){
            if(part.Effect!="hit_to_add_sp"||part.N("sp")!=2||
               part.S("selector.sub_profession")!="fortress|chain|blastcaster")return null;
            string amount=actor?.DealtEvents is >=0 and <=999?
                "按 "+actor.DealtEvents+" 次有效伤害，理论回复 "+(2*actor.DealtEvents)+" 点技力":
                "每对一个目标造成伤害，回复 2 点技力";
            return Explain(amount+"。另核技力上限和锁技，不能据此判断会自动开技。");
        }
        if(part.Effect!="rogue_4_special_hand[time]"||part.N("atk")!=.25m||
           part.N("max_stack_cnt")!=5||part.N("interval")!=30||
           part.S("selector.sub_profession")!="stalker|merchant|geek")return null;
        bool both=row.Theme==4&&env.ResidenceBook&&row.Parts.Any(p=>p.Effect=="rogue_4_special_hand[pair]"&&
            p.S("reliance_relics")=="rogue_4_relic_book_4"&&p.N("max_stack_cnt_override")==8);
        int cap=both?8:5;
        string note=both?"配套上限 8 层。第 180 秒才比单件多一层。":
            row.Theme==4?"单件上限 5 层。配套后第 180 秒才有额外增幅。":"界园上限 5 层，锈刃不扩层。";
        if(actor?.DeployedSeconds is not (>=0 and <=9999))return Explain("本人每连续在场 30 秒，攻击 +25%。"+note);
        int sec=actor.DeployedSeconds.Value,layers=Math.Min(cap,sec/30);
        string next=layers==cap?"已叠满。":"距下一层 "+(30-sec%30)+" 秒。";
        return Explain("连续在场 "+sec+" 秒，"+layers+"/"+cap+" 层，攻击 "+Delta.Sign(25*layers)+
            "%。"+next+note+"单列观察，未并入技能和伤害。");
    }

    internal static int Flask(Benefit row)
    {
        int n=(row.Theme,row.Id) switch{(5,"rogue_5_relic_legacy_12")=>1,(6,"rogue_6_relic_legacy_1")=>2,_=>0};
        return n!=0&&row.Name=="热水壶"&&row.Parts.Length==2&&RelicEconomy.Read(row) is {} d&&d.Hope==n&&d.Cap==n?n:0;
    }
    internal static string Repeat(Benefit row,int? count)
    {
        int n=Flask(row);
        if(n==0)return "";
        if(count is null or <0 or >999)return "请先核对本局已有多少个热水壶。";
        if(count>=100)return "已到 100 个。再拿不增加目标生命上限、希望或藏品数，别为此付费。";
        return count+" → "+(count+1)+" 个  ·  目标生命上限 +"+n+"，希望 +"+n+
            "。当前生命也随上限 +"+n+"，原来的缺口不变。领取成本另算，先核对是否要交生命。";
    }
}
