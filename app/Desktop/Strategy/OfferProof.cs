using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Bento.Strategy;

// No training scores here. One pinned Blackflow edition: changing any
// description with the same ID requires another review of the binding.
internal static class OfferProof
{
    [Flags] internal enum Attribute{Atk=1,Def=2,Speed=4,Life=8,DP=16,SP=32,Hit=64,Cost=128,Time=256,Aura=512,Arts=1024}
    internal enum Form{Held,Buying,Preview}
    internal sealed record Rule(string Suffix,string Name,string Job,Attribute Stat,string Gate=""){
        internal string Id=>"rogue_6_relic_"+Suffix;
    }
    internal static readonly Rule[] Rules={
        new("legacy_64","钝爪-屡战","pioneer",Attribute.Atk|Attribute.Def),
        new("legacy_65","钝爪-百战","pioneer",Attribute.Atk|Attribute.Def,"开场 60 秒内"),
        new("legacy_66","折戟-锋刃","warrior",Attribute.Atk),
        new("legacy_67","折戟-浴血","warrior",Attribute.Hit,"实际攻击后才回技"),
        new("legacy_68","铁卫-侵掠","tank",Attribute.Atk),
        new("legacy_69","铁卫-整固","tank",Attribute.Life|Attribute.Def),
        new("legacy_70","残弩-突破","sniper",Attribute.DP|Attribute.Life),
        new("legacy_71","残弩-神速","sniper",Attribute.Speed),
        new("legacy_72","断杖-突破","caster",Attribute.DP|Attribute.Life),
        new("legacy_73","断杖-波纹","caster",Attribute.Arts,"仅在场术师供层，法伤受益另核"),
        new("legacy_74","医者-自医","medic",Attribute.SP),
        new("legacy_75","医者-妙手","medic",Attribute.Speed),
        new("legacy_76","锈刃-突破","special",Attribute.DP|Attribute.Life),
        new("legacy_77","锈刃-可视静谧","special",Attribute.Time),
        new("legacy_78","支柱-突破","support",Attribute.DP|Attribute.Life),
        new("legacy_79","支柱-援护","support",Attribute.Aura,"核实部署、朝向和范围内队友"),
        new("legacy_80","支柱-勤奋","support",Attribute.Cost),
        new("book_7","锈刃-研磨","special",Attribute.Speed|Attribute.Atk),
        new("legacy_19","银餐叉","ranged",Attribute.Atk),
        new("legacy_2","香草沙士汽水","",Attribute.SP),
        new("legacy_3","羽兽肝酱","",Attribute.SP)
    };
    internal static readonly IReadOnlyDictionary<string,Rule> ById=Rules.ToDictionary(p=>p.Id,StringComparer.Ordinal);
    internal static bool Matches(Benefit[] table){
        var entries=table.Where(t=>t.Theme==6&&ById.ContainsKey(t.Id)).OrderBy(t=>t.Id,StringComparer.Ordinal).ToArray();
        if(entries.Length!=Rules.Length||entries.Any(t=>t.Name!=ById[t.Id].Name))return false;
        string data=string.Join("|",entries.Select(t=>t.Id+"/"+t.Name+"/"+t.Text));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(data))).Equals(
            "140ccb929a3cb1b3c57f61a153d4629c639ea1c68184925b69dc4265b00afe8e",StringComparison.OrdinalIgnoreCase);
    }
    internal static bool Fits(Rule r,Growth actor)=>r.Job==""||
        (r.Job=="ranged"?actor.Tile=="ranged":r.Job==actor.Job);
    internal sealed record Finding(Rule Rule,Form At,string Reason,bool Comparable){
        internal string Id=>Rule.Id;
    }
    internal static Finding Check(Rule rule,Growth actor,int phase,int? slot,Form at,bool active,
        bool skillVerified,bool purchase=false)
    {
        Finding Hold(string message)=>new(rule,at,message,false);
        if(!Fits(rule,actor))return Hold("职业或部署属性不符");
        if(at==Form.Preview||at==Form.Buying&&!purchase||!Enum.IsDefined(typeof(Form),at))return Hold("未持有或仅预览");
        if(!active)return Hold("未核这场能用");
        if(phase<0||phase>=actor.Levels.Length)return Hold("精英阶段待核");
        if(rule.Stat is Attribute.SP or Attribute.Cost or Attribute.Hit){
            if(!skillVerified||slot is not >0||slot.Value>actor.Skills.Length)return Hold("核对所带技能");
            var skill=actor.Skills[slot.Value-1];
            if(phase<skill.Phase)return Hold("精英阶段不足");
            if(rule.Stat==Attribute.SP&&skill.Type!="INCREASE_WITH_TIME")return Hold("所选技能非自然回复");
            if(skill.Type is not ("INCREASE_WITH_TIME" or "INCREASE_WHEN_ATTACK" or "INCREASE_WHEN_TAKEN_DAMAGE"))return Hold("技力机制待核");
        }
        if(rule.Gate!="")return Hold(rule.Gate);
        return new(rule,at,rule.Stat==Attribute.SP?"所选技能自然回复":"适用",true);
    }
    internal static Finding[] Separate(IEnumerable<Finding> items){
        var rows=items.ToArray();
        return rows.Select((a,i)=>a.Comparable&&rows.Where((b,j)=>i!=j&&
            b.At!=Form.Preview&&b.Reason!="职业或部署属性不符").Any(b=>(a.Rule.Stat&b.Rule.Stat)!=0)?
            a with{Comparable=false,Reason="同类叠加待核"}:a).ToArray();
    }
}
