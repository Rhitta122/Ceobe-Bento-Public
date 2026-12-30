// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
namespace Bento.Strategy;

// Only a declared, unconditional payout can affect this preview. No inventory writes.
internal static class RelicEconomy
{
    internal sealed record Delta(int Gold,int Hope,int Hp,int Cap,int Shields,int Slots,int Deployment,int Vision,int Weight,int Purify);
    static int Count(BuffPart p,string field){
        decimal n=p.N(field);
        return n>=1&&n<=999&&decimal.Truncate(n)==n?(int)n:0;
    }
    internal static Delta? Read(Benefit i){
        if(i.Tool||i.Initial||i.Type=="负面项"||i.Parts.Length is 0 or >8||
           i.Text.Length==0||new[]{"随机","有概率","每次","探索开启","非战斗节点","进入区域","区域内","消耗","每有","获胜后","战斗结束"}.Any(x=>i.Text.Contains(x)))return null;
        var vals=new Dictionary<string,int>();
        string prefix="rogue_"+i.Theme+"_";
        foreach(var p in i.Parts){
            string k;int n;
            if(p.key=="level_char_limit_add"&&p.blackboard.Length==1){k="deployment";n=Count(p,"value");}
            else if(p.key=="immediate_reward"&&p.blackboard.Length==2&&p.S("id").StartsWith(prefix,StringComparison.Ordinal)){
                k=p.S("id").Substring(prefix.Length);n=Count(p,"count");
                if(k is not ("gold" or "population" or "hp" or "hpmax" or "shield" or "squad_capacity" or "vision" or "max_weight" or "chaos_purify"))return null;
                if((k is "vision" or "chaos_purify")&&i.Theme!=3||k=="max_weight"&&i.Theme is not (4 or 6))return null;
            }else return null;
            if(n==0||vals.ContainsKey(k))return null;
            vals.Add(k,n);
        }
        int V(string k)=>vals.TryGetValue(k,out var x)?x:0;
        return new(V("gold"),V("population"),V("hp"),V("hpmax"),V("shield"),V("squad_capacity"),V("deployment"),V("vision"),V("max_weight"),V("chaos_purify"));
    }
    // Two non-monetary parts reveal existing shop nodes. Only the explicit,
    // unconditional ingots enter a hypothetical preview, never a shopping budget.
    internal static int RevealGold(Benefit b){
        if(b.Theme!=6||b.Type!="收藏品"||!MarketMargin.Known(b)||b.Parts.Length!=3)return 0;
        var reward=b.Parts.FirstOrDefault(p=>p.key=="immediate_reward");
        if(reward==null||reward.blackboard.Length!=2||reward.S("id")!="rogue_6_gold")return 0;
        int n=Count(reward,"count");
        if(n==0||b.Text!=$"源石锭+{n}，诡意行商和秘境行商节点直接揭露视野")return 0;
        bool Reveal(string key,string slot)=>b.Parts.Any(p=>p.key==key&&p.blackboard.Length==1&&
            p.S(slot)=="battle_shop,scrap_shop");
        return Reveal("map_gen_delta","force_clear_node_types")&&Reveal("immediate_zone_clear","node")?n:0;
    }

    internal static bool RedCargo(Benefit b){
        if(b.Theme!=6||b.Type!="收藏品"||b.Id!="rogue_6_relic_cargo_2"||b.Name!="悲伤的红"||
           b.Text!="零件箱中每有1个零件，所有干员的生命和攻击力+8%"||
           !MarketMargin.Known(b)||b.Parts.Length!=2)return false;
        var layer=b.Parts[0];var buff=b.Parts[1];
        return layer.key=="layer_scrap_owned"&&layer.blackboard.Length==1&&Count(layer,"max")==99&&
            buff.key=="global_buff_normal"&&buff.Effect=="rogue_6_relic_inventory"&&buff.blackboard.Length==4&&
            buff.N("atk")==0.08m&&buff.N("max_hp")==0.08m&&
            buff.S("selector.profession")=="warrior|sniper|tank|medic|support|caster|special|pioneer";
    }
    internal static int RedBonus(int count)=>Math.Clamp(count,0,99)*8;

    internal static string WarehouseLife(Benefit b,long? total,int? lost){
        if(b.Theme!=6||b.Type!="收藏品"||!MarketMargin.Known(b)||b.Parts.Length!=1)return "";
        var p=b.Parts[0];
        if(p.key!="global_buff_normal"||p.Effect!="rogue_6_relic_inventory_value"||p.blackboard.Length!=5||
           p.S("selector.profession")!="warrior|sniper|tank|medic|support|caster|special|pioneer")return "";
        int step=Count(p,"value"),limit=Count(p,"cnt_max");
        decimal hp=p.N("max_hp");
        if(step==0||limit==0||hp is <=0 or >1)return "";
        decimal rate=hp*100m;
        if(rate!=decimal.Truncate(rate))return "";
        if(b.Text!=$"零件仓库每有{step}点估值，干员生命上限+{rate:0.##}%（最多+{limit*rate:0.##}%）")return "";
        if(total==null||lost is not (>=0 and <=99999)||total<lost)
            return $"核对{b.Name}前，先核实箱内件数、编号与逐件估价。";
        long before=total.Value,after=before-lost.Value;
        decimal Bonus(long value)=>Math.Min(value/step,limit)*rate;
        var a=Bonus(before);var z=Bonus(after);
        string effect=a==z?$"干员生命上限词条仍为 +{z:0.##}%":
            $"干员生命上限词条 +{a:0.##}%→+{z:0.##}%，卖前先核对下一击能否扛住";
        return $"若只移走这件，{b.Name}按仓库估值 {before}→{after} 试算，{effect}。";
    }
    // Raising the limit moves current life by the same amount. Ordinary heals
    // can only repair the original gap. Neither operation spends a shield.
    internal static (int Current,int Limit,int Restored)? Life(int? hp,int? max,int capGain,int heal){
        if(hp is not int h||max is not int top||h<=0||h>top||capGain<0||heal<0||
            top>int.MaxValue-capGain)return null;
        int real=Math.Min(top-h,heal);
        return (h+capGain+real,top+capGain,real);
    }
    internal static string LifeWarning(Situation env,Owned[] held,Benefit a,Benefit? b=null){
        if(env.Theme==6)return "";
        static bool RequiresOne(Benefit item)=>item.Id is
            "rogue_3_relic_legacy_164" or "rogue_3_relic_legacy_168" or "rogue_3_relic_legacy_169" or
            "rogue_3_relic_legacy_170" or "rogue_4_relic_legacy_150" or "rogue_4_relic_legacy_154" or
            "rogue_4_relic_fight_8" or "rogue_5_relic_return_23" or "rogue_5_relic_return_25" or
            "rogue_5_relic_return_26";
        static bool RequiresFull(Benefit item)=>item.Theme is 4 or 5&&
            item.Name is "魔王的旗帜" or "魔王的床榻" or "魔王的祭器";
        static bool Gain(Benefit item,int? h,int? top)=>item.Parts.Any(p=>p.key=="immediate_reward"&&
            (p.S("id")=="rogue_"+item.Theme+"_hpmax"||
             p.S("id")=="rogue_"+item.Theme+"_hp"&&(!top.HasValue||!h.HasValue||h<top))&&p.N("count")>0);
        static bool Cost(Benefit i)=>i.Id is "rogue_4_relic_fight_7" or "rogue_5_relic_return_24"||
            i.Parts.Any(p=>p.key=="immediate_cost"&&p.S("id")=="rogue_"+i.Theme+"_hp");
        Benefit? Match(Func<Benefit,bool> test)=>test(a)?a:b!=null&&test(b)?b:held.Select(x=>x.Item).FirstOrDefault(test);
        bool known=env.Hearts>0&&env.Ceiling>=env.Hearts;
        if((env.Hearts is null or <=1)&&(Gain(a,env.Hearts,env.Ceiling)||b!=null&&Gain(b,env.Hearts,env.Ceiling))&&
            Match(RequiresOne) is {} king)
            return (known?"当前生命将高于 1，":"先核对当前生命和上限，")+"「"+king.Name+"」只在 1 生命时生效。比较容错和失去的加成，别主动漏怪。";
        if((!known||env.Hearts==env.Ceiling)&&(Cost(a)||b!=null&&Cost(b))&&Match(RequiresFull) is {} lord)
            return "扣除或转化生命可能中断「"+lord.Name+"」的满生命效果。请另核护盾。";
        return "";
    }
    // The movement budget is a reading, not a guessed maximum. Do not apply it
    // twice when previewing two purchases or assume a change of visibility.
    internal static string Signal(Situation env,int extra){
        if(env.Theme!=3||extra<=0)return "";
        return env.RecordedSignal is >=0 and <=99?
            "当前抗干扰 "+env.RecordedSignal+(env.RecordedSignal>=6?"，常规视野已覆盖本层":"")+
            "。标注 +"+extra+"，看实收再算纵移和树篱，别预支。":
            "有纵向路线时核对当前抗干扰上限与移动消耗";
    }
    internal static Situation Project(Situation before,Delta? d,int? paid,List<string> notes){
        var after=before with{Coins=paid};
        if(d==null)return after;
        int? Add(int? n,int add)=>n>=0&&n<=int.MaxValue-add?n+add:null;
        int? net=Add(paid,d.Gold),cap=Add(before.Ceiling,d.Cap);
        int? hp=before.Hearts;
        var parts=new List<string>();
        void Put(string title,int n){if(n>0)parts.Add(title+"+"+n);}
        Put("源石锭",d.Gold);Put("希望",d.Hope);Put("编队位",d.Slots);Put("同时部署位",d.Deployment);
        Put("目标生命上限",d.Cap);Put("护盾",d.Shields);Put("抗干扰指数标注",d.Vision);
        Put(before.Theme==4?"负荷临界点":"零件箱容量",d.Weight);
        if(d.Purify>0)parts.Add("坍缩值−"+d.Purify);
        if(d.Hp>0||d.Cap>0){
            var life=Life(hp,before.Ceiling,d.Cap,d.Hp);
            hp=life?.Current;
            if(d.Cap>0)parts.Add("当前生命随上限 +"+d.Cap);
            if(d.Hp>0)parts.Add(life is {} x?"目标生命实回+"+x.Restored+"（标注 "+d.Hp+"）":"回复"+d.Hp+"，实际回复待核");
            if(life==null)parts.Add("核对目标生命和上限，暂不判断满生命条件");
        }
        notes.Add("即时资源 · "+string.Join("，",parts));
        if(d.Gold>0)notes.Add(net.HasValue?"到账后预计 "+net+" 锭":"余额待核，不推算攻速档位");
        if((d.Cap>0||d.Hp>0)&&before.Hearts>=0&&before.Ceiling>0&&before.Hearts<=before.Ceiling&&cap>0&&hp>=0)
            notes.Add("目标生命 "+before.Hearts+"/"+before.Ceiling+" → "+hp+"/"+cap+"，与干员生命分开计算");
        if(d.Slots+d.Deployment>0)notes.Add("编队人数与同时部署上限分别核对，未算作干员属性");
        if(d.Vision>0){notes.Add(Signal(before,d.Vision));after=after with{RecordedSignal=null};}
        return after with{Coins=net,Hearts=hp,Ceiling=cap};
    }
    internal static void GoldBands(Owned[] held,int? was,int? now,List<string> notes){
        if(was==null||now==null||was==now)return;
        foreach(var item in held){
            if(item.Item.Parts.Length!=1)continue;
            var p=item.Item.Parts[0];
            if(p.key!="layer_char_attribute_add"||p.S("stack_by_res")!="rogue_"+item.Item.Theme+"_gold"||
               p.blackboard.Length!=3||p.Targeted)continue;
            int step=Count(p,"stack_by_res_cnt"),speed=Count(p,"attack_speed");
            if(step==0||speed==0)continue;
            long a=was.Value/step,b=now.Value/step;
            if(a!=b)notes.Add(item.Item.Name+" · "+a+"→"+b+" 档，攻速词条 "+((b-a)*speed).ToString("+0;-0;0")+"，未计上限");
        }
    }
}
