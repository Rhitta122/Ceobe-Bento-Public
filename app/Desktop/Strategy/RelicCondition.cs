// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;

namespace Bento.Strategy;

// Only for the current what-if panel. Never persisted or reused for another run.
// Owner-specific switches are always bound to an explicit operator name.
public sealed class StageFacts
{
    public string Who {get;set;}="";
    public int? Snipers,Supports,Guards,Medics,Casters,Pioneers,Specialists;
    public int? DeployedSeconds,LeftSpent,DamageCount,CurrentDp,DealtEvents;
    public bool? EnemyAtExit;
    public int? UserCasts,ArtsMarks;
    public bool? GuardWindow,ByExit,FirstScroll,SecondScroll;
    public bool? OwnFirst,Nearby,Carrying,InRange;
    public int? TeamCandles,BattleCandles,IdleClock,RecoveryAge;
    public bool? Candle,Abnormal,Blocked,SarkazTarget,Anger;
    public bool? AllyManual,OwnSummon,First,Shielded,Alone,Emergency,Resident,HitSarkaz;
    public int? Count(string job)=>job switch{
        "sniper"=>Snipers,"support"=>Supports,"warrior"=>Guards,"medic"=>Medics,
        "caster"=>Casters,"pioneer"=>Pioneers,"special"=>Specialists,_=>null
    };
}
public static class Conditional
{
    public static bool? Natural(ActorSpec p,int? slot)
    {
        if(p.Charge==null||p.Charge.Length==0)return null;
        var all=p.Charge.Select(c=>c switch{"INCREASE_WITH_TIME"=>(bool?)true,
            "INCREASE_WHEN_ATTACK" or "INCREASE_WHEN_TAKEN_DAMAGE" or "8"=>false,_=>null}).ToArray();
        if(slot is >0)return slot>all.Length?null:all[slot.Value-1];
        return all.Distinct().Count()==1?all[0]:null;
    }
    // Triggers without a stable personal amount. Keep random assignments and
    // position-dependent effects out of the score until the affected unit is known.
    internal static (Channel category,string detail)? Context(string kind)
    {
        return kind switch{
            "stun_on_reach_exit" or "damage_on_reach_exit"=>(Channel.Target,"敌人进入保护目标后触发，不能作为常态输出"),
            "rogue_1_damage_scale_by_distance" or "rogue_5_enemy_damage_scale_by_distance" or "rogue_6_damage_scale_by_distance"
                =>(Channel.Target,"看伤害来源与敌人的实时距离，不按上限套算"),
            "rogue_4_enemy_weak[levitateunbalancemasslossenter]"=>(Channel.Target,"需确认敌人进入对应状态及之后的 10 秒窗口"),
            "rogue_3_relic_fight_30"=>(Channel.Target,"空中目标被击败后，对附近敌人另结算物理伤害"),
            "rogue_5_finaldefense[end_tile]"=>(Channel.Target,"高部署费用时，仅影响保护点附近的敌人"),
            "rogue_5_attri_down[unbalance]"=>(Channel.Target,"核实失衡后的 10 秒与敌方抗性"),
            "rogue_3_relic_fight_31"=>(Channel.Target,"指定敌人首次攻击时触发，另看冻结免疫"),
            "rogue_3_blackfog[random_tile]"=>(Channel.Target,"仅影响国度内敌人"),
            "rogue_3_respwanspeedup"=>(Channel.Support,"漏怪后从再部署对象中随机选人"),
            "rogue_6_char_first_summon_enemy"=>(Channel.Trigger,"需炎国干员首次部署，核对所属和部署位置"),
            "rogue_6_enemy_ep_break_fix[dark]" or "rogue_6_enemy_ep_break_fix[fire]" or "rogue_6_enemy_ep_break_fix[sanity]" or
              "rogue_6_enemy_ep_break_fix[water]"=>(Channel.Trigger,"需我方触发对应的元素爆发，非普通物法伤害"),
            "rogue_5_relic_legacy_140[camouflage]" or "rogue_5_relic_legacy_141[modify_sp]" or "rogue_5_relic_legacy_142[recovery]" or
              "rogue_5_relic_farmer_1[cost]" or "rogue_3_spchain" or "rogue_3_camouflagrange"=>(Channel.Support,"先确认本战随机格、部署位置与周围范围"),
            "rogue_2_attr_up[evade]"=>(Channel.Trigger,"触发闪避后 6 秒内生效，试算不预设闪避"),
            "rogue_5_next_atk_up[evade_or_block]"=>(Channel.Trigger,"需先闪避或抵挡，效果限下一击"),
            "rogue_5_extra_aoe_damage[skill_start]"=>(Channel.Trigger,"本人开技时另算范围伤害"),
            "rogue_1_enable_es_modifier_flag" or "rogue_1_damage_via_es"=>(Channel.Support,"溢出治疗量和附近目标需另核，不能拿治疗面板代替"),
            "rogue_4_inherit_skzams_hp" or "rogue_4_relic_encounter_5"=>(Channel.Utility,"影响关卡或额外出怪"),
            _=>null
        };
    }
    public static Influence? Test(Owned owned,ActorSpec op,Situation env)
    {
        var b=owned.Item;var at=env.At;var actor=at!=null&&at.Who==op.Name&&op.Name!=""?at:null;
        var known=new List<Delta>();
        void Sum(Stat k,decimal v){if(v!=0)known.Add(new(k,v));}
        Influence Note(string note,Channel c=Channel.Trigger,bool unclear=false)
            =>new(b,c,known.ToArray(),note==""?Array.Empty<string>():new[]{note},unclear);
        if(b.Theme!=env.Theme)return Note("",Channel.Excluded);
        if(FieldTriggers.Resolve(owned,op,env) is {} cue)return cue;
        if(RelicMargin.Hand(b,op,env) is {} hand)return hand;
        if(b.Grant>0)
        {
            if(b.Grant is >=9 and <=14&&owned.Stacks is not (null or 1))
                return Note("已暂停下张券的加成，先核对游戏里的使用标记和领取者",Channel.Check,true);
            if(!Owned.Safe(b.Id,owned.Owners))return Note("请重新核对实际归属",Channel.Check,true);
            if(!b.Fits(op))return op.Job==""?Note("核对进阶职业",Channel.Check):Note("",Channel.Excluded);
            if(!owned.Assigned(op.Name)){
                if(owned.Owners.Length>=b.MaxOwners)return Note("",Channel.Excluded);
                return Note(b.Grant switch{
                    <=8=>"仅限本件实际进阶者，确认后再算",
                    15=>"仅随机得到加成的两人，确认结果后再算",
                    10=>"仅下一个招募或进阶者，禁用技能，先核对是否适合",
                    _=>"下一个招募或进阶者，实际归属未确认"
                });
            }
            switch(b.Grant){
                case 1:
                    if(actor?.UserCasts is >=0)Sum(Stat.Attack,10*Math.Min(actor.UserCasts.Value,6));
                    return Note("仅本人，按本战开技次数叠加，最多六层");
                case 2:
                    if(at?.ArtsMarks is >=0)Sum(Stat.FoeResist,-5*Math.Min(at.ArtsMarks.Value,5));
                    return Note("按该目标已受本效果的层数，首次攻击不预设减抗",Channel.Target);
                case 3:return Note("仅本人首次倒下可恢复满血，未并入可承受次数");
                case 4:return Note("仅本人受击时回复 2 技力");
                case 5:Sum(Stat.Penetration,50);return Note("仅本人攻击",Channel.Direct);
                case 6:return Note("本人治疗时，治疗对象获得 2 技力",Channel.Support);
                case 7:Sum(Stat.Respawn,-50);return Note("仅本人",Channel.Direct);
                case 8:
                    if(at?.InRange==true){Sum(Stat.FoeDef,-40);Sum(Stat.FoeResistPct,-40);}
                    return Note("仅本人的攻击范围内敌人，范围待主动确认",Channel.Target);
                case 9:Sum(Stat.Speed,50);return Note("仅本人",Channel.Direct);
                case 10:
                    Sum(Stat.Speed,50);Sum(Stat.Attack,100);
                    return Note("技能禁用，含自动技能。只核对基础属性和普攻",Channel.Trigger);
                case 11:
                    if(actor?.OwnFirst==true)Sum(Stat.Attack,50);
                    return Note("仅本人首次部署，不限全队第一个");
                case 12:
                    Sum(Stat.Speed,-50);Sum(Stat.Attack,120);
                    return Note("攻速降低，固定段数不代表真实输出频率",Channel.Direct);
                case 13:Sum(Stat.SkillCost,-20);return Note("本人自动开技，注意留技窗口");
                case 14:return Note("每 3 秒为本人攻击范围内的干员补 1 技力，核对朝向与位置",Channel.Support);
                case 15:
                    if(Natural(op,env.Skill)==true)Sum(Stat.Recovery,.8m);
                    return Note("限已确认抽中的本人，先核对自然回复方式");
            }
        }
        var role=b.Id switch{
            "rogue_3_relic_book_6" or "rogue_5_relic_legacy_51"=>"sniper",
            "rogue_3_relic_book_8" or "rogue_5_relic_legacy_53"=>"support",
            "rogue_3_relic_book_9" or "rogue_5_relic_legacy_85"=>"medic",
            "rogue_3_relic_book_3"=>"pioneer","rogue_3_relic_book_4"=>"warrior",
            "rogue_3_relic_book_7" or "rogue_4_relic_book_3" or "rogue_5_relic_legacy_47" or "rogue_6_relic_legacy_73"=>"caster","rogue_3_relic_book_10" or "rogue_4_relic_book_4" or "rogue_5_relic_legacy_49"=>"special",_=>""
        };
        if(role!=""){
            var lane=op.Job==role?Channel.Trigger:Channel.Support;
            string unit=ActorSpec.Titles[Array.IndexOf(ActorSpec.Roles,role)];
            string personal=lane==Channel.Trigger?" · 部署后才计数":"";
            int? amount=at?.Count(role);
            string need=role=="support"?"仅自然回复技能 · ":"";
            if(amount is not >=0)return Note(need+"待确认在场"+unit+"人数"+personal,lane);
            int n=Math.Min(8,amount.Value);
            string label="在场"+unit+" "+n+" 名 · 上限 8"+personal;
            switch(role){
                case "sniper":Sum(Stat.Speed,12*n);break;
                case "warrior":Sum(Stat.Attack,8*n);break;
                case "medic":Sum(Stat.Respawn,-5*n);break;
                case "caster":Sum(Stat.Arts,12*n);break;
                case "special":Sum(Stat.FoeSpeed,-5*n);break;
                case "pioneer":Sum(Stat.FlowDp,n);break;
                case "support":
                    bool? natural=Natural(op,env.Skill);
                    if(natural!=true)return Note(label+(natural==false?" · 所选技能不自回":" · 需核对自回技能"),lane);
                    Sum(Stat.Recovery,.2m*n);break;
            }
            return Note(label,lane);
        }
        switch(b.Id)
        {
            case "rogue_3_relic_fight_17":
                if(actor?.GuardWindow!=true)return Note("须实际同时阻挡至少 3 名并确认仍在 30 秒内，阻挡上限不算触发");
                Sum(Stat.Speed,80);Sum(Stat.EvadeBoth,50);
                return Note("已确认本人触发窗口，闪避不折算成必定存活");
            case "rogue_3_relic_fight_2":
                if(op.Tile=="melee")return Note("",Channel.Excluded);
                return Note("远程攻击或治疗时随机命中一名范围内敌人，150 法伤不能当作指定击杀",Channel.Check);
            case "rogue_4_relic_fight_6":
                if(actor?.ByExit!=true)return Note("核对本人位置，须在蓝色目标点周围 8 格内");
                Sum(Stat.Hp,50);Sum(Stat.Block,2);
                return Note("已确认本人部署在目标点周围 8 格");
            case "rogue_4_relic_fight_14":case "rogue_5_relic_return_27":
            case "rogue_4_relic_fight_15":case "rogue_5_relic_return_28":
            {
                bool flag=b.Id is "rogue_4_relic_fight_15" or "rogue_5_relic_return_28";
                int speed=env.Theme==4?30:50;
                bool Part(string key,decimal value)=>b.Parts.Count(p=>p.key=="char_ability_new"&&
                    p.Effect=="rogue_4_"+key+"_up[life_point]"&&p.N(key)==value&&p.blackboard.Length==3&&
                    p.S("selector.profession")=="warrior|sniper|tank|medic|support|caster|special|pioneer")==1;
                if(env.Theme is not (4 or 5)||!b.Id.StartsWith("rogue_"+env.Theme+"_",StringComparison.Ordinal)||
                   b.Name!=(flag?"魔王的旗帜":"魔王的床榻")||b.Parts.Length!=(flag?2:3)||
                   !b.Parts.Any(p=>p.key=="global_buff_normal"&&p.Effect=="rogue_4_relic_mark[lordoffiends_suit]")||
                   !(flag?Part("attack_speed",speed):Part("def",.2m)&&Part("magic_resistance",10)))
                    return Note("核对本主题满生命效果",Channel.Check,true);
                if(!ActorSpec.Roles.Skip(1).Contains(op.Job))return Note("核对干员职业",Channel.Check,true);
                if(env.Ceiling is not >0||env.Hearts is not >0||env.Hearts>env.Ceiling)
                    return Note("先核对目标生命及上限，护盾不计入目标生命");
                if(env.Hearts!=env.Ceiling)return Note("目标生命未满，护盾不补足条件");
                if(flag)Sum(Stat.Speed,speed);
                else{Sum(Stat.Defence,20);Sum(Stat.Resist,10);}
                return Note("当前目标生命已满，单纯提高上限仍满，漏怪后重算");
            }
            case "rogue_5_relic_fight_3":
                return Note("仅召唤物享受费用、再部署与攻击增益，不能给召唤者加面板",Channel.Support);
            case "rogue_5_relic_richg_5":
                if(!b.ExitZone)return Note("请核对当前版本的费用和生效范围",Channel.Check,true);
                if(at?.CurrentDp==null)return Note("部署费用上限 +15。请填写当前费用，达到 99 后再核对敌人位置",Channel.Check,true);
                if(at.CurrentDp<99)return Note("上限 +15，当前部署费用未到 99，反隐和命中率降低尚未触发",Channel.Check);
                if(at.EnemyAtExit==false)return Note("费用达标，敌人在蓝点周围 12 格外，不受反隐和命中率降低影响",Channel.Check);
                if(at.EnemyAtExit!=true)return Note("费用达标，还需核对敌人是否在蓝点周围 12 格内",Channel.Support,true);
                return Note("范围内敌人失去隐匿，物理与法术命中率下降 35%。承伤试算仍按本次命中计算",Channel.Support);
            case "rogue_5_relic_richg_7":
                if(at?.CurrentDp is not >=99)return Note("须核对当前部署费用达到 99，部署费用上限不计入",Channel.Check);
                return Note("费用达标，每 10 秒对全场敌人造成 3000 点法术伤害和 2 秒晕眩。另核法抗和免疫，不计入干员单击",Channel.Support);
            case "rogue_5_relic_cardg_1":
                if(actor?.FirstScroll!=true)return Note("先确认本人获得四方绘料的单次增益，不能仅按当前人数推算");
                Sum(Stat.Hp,50);Sum(Stat.Defence,50);Sum(Stat.Block,5);
                return Note("四方绘料已确认归属本人，本场不可再次分配");
            case "rogue_5_relic_cardg_2":
                if(actor?.SecondScroll!=true)return Note("先确认本人获得四时丹青毫的单次增益，不能复用已消耗的触发");
                Sum(Stat.Attack,50);Sum(Stat.ElementWard,50);
                return Note("四时丹青毫已确认归属本人，抵抗另看控制类型");
            case "rogue_6_relic_book_5":
                if(op.Job!="caster")return Note("",Channel.Excluded);
                if(at?.Casters is not >0)return Note("请核对技能结束时场上术师人数，未部署不计");
                return Note("技能结束时本人回复 "+(at.Casters.Value*3L)+" 技力，不能计作持续自回");
            case "rogue_6_relic_cargo_17":
                if(op.Tile=="ranged")return Note("",Channel.Excluded);
                if(op.Tile!="melee")return Note("须确认本人为地面干员",Channel.Check);
                Sum(Stat.Hp,20);
                return Note("按新生命上限的 60% 限制单次承伤，连续多段请拆开核对",Channel.Direct) with{HitLimit=.60m};
            case "rogue_6_relic_fight_26":
                return Note("精英生命增加 10%，先核对击杀窗口。战后收益不能当作当前余额",Channel.Check,true);
            case "rogue_5_relic_explore_6":
                if(actor?.Candle==true&&at?.TeamCandles is >=0)Sum(Stat.Speed,5*Math.Min(10,at.TeamCandles.Value));
                return Note("仅本人为伺烛客时有效，按实际编队伺烛客人数");
            case "rogue_5_relic_speg_1":
                if(actor?.Candle==true&&at?.BattleCandles is >=0){
                    int n=Math.Min(4,at.BattleCandles.Value);Sum(Stat.Attack,n*40);Sum(Stat.Respawn,-4*n);
                    return Note("确认 "+n+" 层 · 部署后回 "+(4*n)+" 费，不直接减部署费用");
                }
                return Note("仅伺烛客受益，按通过作战成为伺烛客的确认层数");
            case "rogue_5_relic_custog_12":
                if(actor?.Candle==true&&at?.BattleCandles is >=0&&actor.DeployedSeconds is >=0){
                    int window=10+5*Math.Min(15,at.BattleCandles.Value);
                    if(actor.DeployedSeconds<window)Sum(Stat.Attack,100);
                    return Note("仅本人部署后 "+window+" 秒内");
                }
                return Note("先核对伺烛客、战斗成烛层数和本人部署秒数");
            case "rogue_5_relic_legacy_156":
                if(actor?.IdleClock is >=0)Sum(Stat.Speed,Math.Min(40,actor.IdleClock.Value));
                return Note("按未开技完整秒数，开技期间不计，技能结束清空");
            case "rogue_5_relic_legacy_163":
                if(actor?.Abnormal==true){Sum(Stat.Armour,1200);Sum(Stat.Resist,30);}
                return Note("仅本人处于寒冷、冻结或晕眩时");
            case "rogue_4_relic_fight_3":
                if(at?.SarkazTarget==true){Sum(Stat.Physical,50);Sum(Stat.Arts,50);}
                return Note("仅限萨卡兹目标，真实伤害不受益",Channel.Target);
            case "rogue_4_relic_curse_5":
                if(actor?.Carrying==true)Sum(Stat.Attack,-30);
                return Note("仅对确认负荷者减攻");
            case "rogue_4_relic_encounter_8":
                if(actor?.Nearby==false)Sum(Stat.Speed,50);
                return Note(actor?.Nearby==true?"本人周围有干员，需注意持续损血":"仅当周围八格无其他干员，不能套用四邻条件");
            case "rogue_6_relic_fight_23":
                if(actor?.Anger==true)Sum(Stat.Speed,50);
                return Note("仅本人处于狂躁爆发期，另免除该爆发的持续伤害");
            case "rogue_6_relic_fight_24":
                if(at?.Blocked==true)Sum(Stat.FoeDamage,-30);
                return Note("仅当该敌人已被阻挡",Channel.Target);
            case "rogue_6_start_3":
                if(env.Region is 1 or 2)Sum(Stat.FoeHp,-50);
                return Note("仅前两个探索区域，按本次选择的区域判断",Channel.Target);
            case "rogue_5_relic_fight_13":
                if(at?.AllyManual==true)return Note("已有干员手动开技，全队失效");
                if(Natural(op,env.Skill)==false)return Note("当前不是自然回复技能，不提高攻回或受击回技");
                if(at?.AllyManual!=false||Natural(op,env.Skill)==null)
                    return Note("自然回复技能受益，任一干员手动开技后失效，自动释放不终止");
                Sum(Stat.Recovery,1);return Note("已核对自然回复，全队尚未手动开技，自动释放不终止");
            case "rogue_4_relic_legacy_160": case "rogue_3_relic_fight_18":
                if(actor?.OwnSummon==true)Sum(Stat.Attack,60);
                return Note("召唤物自身生命、攻击各 +30% · "+(actor?.OwnSummon==true?"所属召唤物在场":
                    actor?.OwnSummon==false?"本人没有召唤物在场":"仅所属召唤物在场时，主人攻击 +60%"),Channel.Support);
            case "rogue_5_relic_legacy_78":
                if(op.Job=="")return Note("核对重装职业",Channel.Check);
                if(op.Job!="tank")return Note("",Channel.Excluded);
                if(actor?.DeployedSeconds is not >=0)return Note("仅部署后前 20 秒，按本人部署计时");
                if(actor.DeployedSeconds>=20)return Note("本人前 20 秒已过");
                Sum(Stat.Attack,100);Sum(Stat.Defence,100);Sum(Stat.Block,1);
                return Note("本人部署 "+actor.DeployedSeconds+" 秒，20 秒结束");
            case "rogue_6_relic_cargo_2":
                if(!RelicEconomy.RedCargo(b))return Note("请核对悲伤的红的效果",Channel.Check);
                if(env.Box is not >=0)return Note("待核零件箱当前件数，加工品也计入");
                int redBonus=RelicEconomy.RedBonus(env.Box.Value);Sum(Stat.Attack,redBonus);Sum(Stat.Hp,redBonus);
                return Note("已确认零件 "+env.Box.Value+" 件，含加工品，最多计 99 件",Channel.Direct);
            case "rogue_6_relic_cargo_10":
                if(actor?.Emergency==true){Sum(Stat.Attack,40);Sum(Stat.Hp,40);Sum(Stat.Defence,40);}
                return Note("仅应急干员 · 折扣仅限应急助力，按券面实际价格");
            case "rogue_6_relic_cargo_11":
                if(at?.Resident==true)Sum(Stat.FoeHp,-40);
                if(owned.Stacks is >=0)Sum(Stat.Speed,10*Math.Min(99,owned.Stacks.Value));
                return Note((at?.Resident==true?"本战对居民":"仅对居民减血")+" · "+(owned.Stacks is >=0?"按此前确认的获胜层数":"获胜层数待核"));
            case "rogue_6_relic_fight_10":
                return Note(actor?.First==false?"并非首名部署，无本件屏障":
                    actor?.First==true?"首位部署获得三倍最大生命屏障 · "+(actor.Shielded==true?"有屏障，攻击附带攻击力一半的法伤":
                        actor.Shielded==false?"已无屏障，不计额外法伤":"需确认当前屏障"):"仅首名部署，屏障与生命分开计算");
            case "rogue_6_relic_fight_13":
                return Note("每次攻击失血 50，至少保留 1 · 获得屏障 100，本件屏障不超最大生命，不抵作生命上限");
            case "rogue_5_relic_cardg_4":
                return Note(at?.LeftSpent is >=0?"从最左侧部署，全场各得 "+at.LeftSpent+" 技力":"只看本次是否从待部署区最左侧部署和实际消耗，全员获益",Channel.Support);
            case "rogue_4_relic_fight_2":
                return Note(actor?.HitSarkaz==true?"本次由本人伤害萨卡兹，回复 2 技力":"仅伤害萨卡兹的本人回复技力，不给队友");
            case "rogue_5_relic_return_29":case "rogue_4_relic_fight_28":
                if(env.Hearts==null||env.Ceiling is not >0)return Note("先核对关卡目标生命与上限，与干员当前血量无关");
                if(env.Hearts!=env.Ceiling)return Note("目标生命未满");
                if(env.Lords==null)return Note("魔王套装数量待核");
                bool bonus=env.Lords>=3;
                Sum(Stat.Hp,b.Theme==5?(bonus?120:60):(bonus?200:80));
                return Note("目标生命已满 · 魔王套装 "+env.Lords+" 件");
            case "rogue_3_relic_legacy_164":case "rogue_4_relic_legacy_150":case "rogue_5_relic_return_23":
                if(env.Hearts==1)Sum(Stat.Speed,50);
                return Note(env.Hearts==1?"已核关卡目标生命为 1":"仅限关卡目标生命为 1");
            case "rogue_3_relic_legacy_134":
                if(op.Branch=="")return Note("需核对分支",Channel.Check);
                if(op.Branch is not ("executor" or "stalker" or "dollkeeper"))return Note("",Channel.Excluded);
                if(actor?.Alone==true)Sum(Stat.Speed,120);
                return Note(actor?.Alone==true?"相邻四格无友军":"需相邻四格无我方单位");
        }
        return null;
    }
}
