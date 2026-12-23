// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;

namespace Bento.Strategy;

// The evaluation is per item ID. Knock-on effects, economy and triggers have
// their own lane. They do not claim a personal stat increase.
public enum Channel { Direct, Target, Trigger, Support, Price, Utility, Check, Excluded }
public enum Stat
{
    Attack, Hp, Defence, Armour, Resist, Speed, Cost, CostRate, Respawn, SkillCost, Block,
    Penetration, StartSp, Recovery, Regen, RegenRate, FoeDef, FoeHp, FoeAttack, Physical, Arts, Pure, TakenPhysical, FoeSpeed, FlowDp, HealTaken, ElementWard, EvadePhys, EvadeArts, EvadeBoth, ArtsOut, FoeMass, EnemySpeed, FoeDamage, FoeResist, FoeResistPct
}
public sealed record Delta(Stat Key,decimal Value)
{
    public static string Fmt(decimal n)=>n.ToString("0.##",CultureInfo.InvariantCulture);
    public static string Sign(decimal n)=>(n>0?"+":"")+Fmt(n);
    public static string Tag(Stat k)=>k switch{
        Stat.Hp=>"生命上限",Stat.Attack=>"攻击",Stat.Defence or Stat.Armour=>"防御",Stat.Resist=>"法抗",
        Stat.Speed=>"攻速",Stat.Cost or Stat.CostRate=>"部署费",Stat.Respawn=>"再部署",Stat.SkillCost=>"技力消耗",
        Stat.Block=>"阻挡",Stat.Penetration=>"无视防御",Stat.StartSp=>"初始技力",Stat.Recovery=>"自回技力/秒",
        Stat.Regen=>"生命/秒",Stat.RegenRate=>"每秒回复最大生命",Stat.FoeDef=>"敌防",Stat.FoeHp=>"敌生命上限",
        Stat.FoeAttack=>"敌攻击",Stat.Physical=>"敌方物理承伤",Stat.Arts=>"敌方法术承伤",Stat.Pure=>"敌方真实承伤",
        Stat.HealTaken=>"受治疗与生命回复",Stat.ElementWard=>"元素损伤减免",Stat.EvadePhys=>"物理闪避",
        Stat.EvadeArts=>"法术闪避",Stat.EvadeBoth=>"物法闪避",Stat.ArtsOut=>"法术增伤",Stat.FoeMass=>"敌重量",Stat.EnemySpeed=>"敌攻速",Stat.FoeDamage=>"敌人造成伤害",Stat.FoeResist or Stat.FoeResistPct=>"敌法抗",
        Stat.TakenPhysical=>"我方物理承伤",Stat.FoeSpeed=>"敌人移速",Stat.FlowDp=>"费用/3秒",_=>"未核数值"
    };
    public bool Percent=>Key is not (Stat.Armour or Stat.Resist or Stat.FoeResist or Stat.Speed or Stat.Cost or Stat.Block or Stat.Regen or Stat.StartSp or Stat.Recovery or Stat.FlowDp or Stat.FoeMass or Stat.EnemySpeed);
    public bool Downside=>Key switch{
        Stat.Cost or Stat.CostRate or Stat.Respawn or Stat.SkillCost or Stat.FoeDef or Stat.FoeHp or Stat.FoeAttack or Stat.TakenPhysical or Stat.FoeSpeed or Stat.FoeMass or Stat.EnemySpeed or Stat.FoeDamage or Stat.FoeResist or Stat.FoeResistPct=>Value>0,
        _=>Value<0
    };
    public string Caption=>Tag(Key)+Sign(Value)+(Percent?"%":"");
}
public sealed record Influence(Benefit Source,Channel Mode,Delta[] Terms,string[] Conditions,bool Partial=false)
{
    internal decimal? HitLimit {get;init;}
    public bool Relevant=>Mode!=Channel.Excluded;
    public decimal Amount(Stat stat)=>Terms.Where(x=>x.Key==stat).Sum(x=>x.Value);
    public bool Adverse=>Terms.Any(x=>x.Downside)||Source.Grant==10&&Terms.Length>0;
    public string Lane=>Mode switch{
        Channel.Direct=>"直接",Channel.Target=>"敌方",Channel.Support=>"间接",Channel.Trigger=>"触发",Channel.Price=>"券面",
        Channel.Utility=>"资源",Channel.Check=>"待核",_=>"不适用"
    };
    public string Value=>string.Join("，",Terms.Select(t=>t.Caption));
    public string Action=>string.Join(" · ",Conditions.Distinct());
    public string Summary=>Lane+"  "+Source.Name+"  "+(Terms.Length>0?Value+(Action==""?"":" · "+Action):Action);
}
public static class RelicEffect
{
    static int Limit(Benefit b)
    {
        var set=b.Parts.Where(p=>p.key.StartsWith("layer_",StringComparison.Ordinal)&&p.N("max")>0).ToArray();
        if(set.Length==1)return (int)Math.Min(999m,set[0].N("max"));
        return b.Name switch{"圆石祭坛"=>10,"Friston.P" or "惊堂木" or "兵锋" or "米诺斯颂诗"=>15,_=>999};
    }
    public static Influence Resolve(Owned owned,ActorSpec op,Situation env)
    {
        var rule=owned.Item;var notes=new List<string>();var d=new List<Delta>();
        bool affected=false,unclear=false,active=false,enemy=false,indirect=false,price=false,unknown=false;
        Influence Result(Channel lane)=>new(rule,lane,d.ToArray(),notes.Where(w=>w!="").Distinct().ToArray(),unclear);
        void Note(string note,bool partial=false){notes.Add(note);unclear|=partial;}
        void Add(Stat key,decimal amount){if(amount!=0)d.Add(new(key,Math.Round(amount,5)));}
        if(rule.Theme!=env.Theme)return Result(Channel.Excluded);
        if(rule.Tool||rule.OnlyFlow){
            Note(rule.Tool?"支援道具须另行使用":"按资源与路线处理");
            return Result(Channel.Utility);
        }
        if(rule.Type=="区域限定"&&!env.Secret){
            Note("仅限诡谲断章，当前未确认");return Result(Channel.Check);
        }
        if(Conditional.Test(owned,op,env) is {} conditional)return conditional;
        if(rule.Dunes)
        {
            int? count=env.Tanks;
            if(count is >=0){
                int n=Math.Min(count.Value,8);Add(Stat.TakenPhysical,-10*n);
                Note("已确认在场重装 "+n+" 名 · 上限 8");
            }else Note("需确认实际在场的重装人数");
            if(op.Job=="tank")Note("部署后才参与计数");
            return Result(op.Job=="tank"?Channel.Trigger:Channel.Support);
        }
        if(rule.Parts.Any(p=>p.Effect=="rogue_3_relic_fight_34")){
            if(env.At?.Who==op.Name&&env.At.RecoveryAge is >=0 and <15)Add(Stat.Attack,60);
            Note("本人异常结束后 15 秒内攻击提升并获得抵抗");return Result(Channel.Trigger);
        }
        if(rule.Parts.Any(p=>p.key=="rand_gain_char_buff")){
            Note("取得时随机指定干员，需核对实际对象",true);return Result(Channel.Check);
        }
        foreach(var p in rule.Parts)
        {
            if(p.Flow)continue;
            if(p.key=="global_buff_override_blackboard")continue;
            if(p.key is "layer_pass_stage" or "layer_relic_owned" && rule.Layered)continue;
            if(p.Effect is "rogue_2_relic_mark[king_suit]" or "rogue_4_relic_mark[lordoffiends_suit]")continue;
            if(p.IsEquipment){Note(p.S("selector.profession")=="token"?"仅召唤物":"装置或指定目标，不能计为干员面板");indirect=true;continue;}
            bool? ok=op.Qualifies(p);
            if(ok==false)continue;
            if(ok==null){Note("先核对职业、分支或部署位",true);unknown=true;continue;}
            if(p.key is "recruit_cost" or "direct_upgrade")
            {
                price=true;Note("先看实际券价，不重复扣减");continue;
            }
            if(p.key=="global_buff_normal"||p.key=="global_buff_stack"){
                var category=p.Effect;
                var facts=env.At?.Who==op.Name?env.At:null;
                if(category is "evade[physical]" or "evade[magical]" or "evade[non_pure]"){
                    active=true;
                    Add(category=="evade[physical]"?Stat.EvadePhys:category=="evade[magical]"?Stat.EvadeArts:Stat.EvadeBoth,p.N("prob")*100);
                    Note("概率另列，按未闪避试算");continue;
                }
                if(category=="heal_scale"){active=true;Add(Stat.HealTaken,(p.N("heal_scale")-1)*100);Note("只影响受治疗者");continue;}
                if(category is "hp_recovery_per_sec[mul]" or "hp_recovery_per_sec_by_max_hp_ratio[mul]"){
                    if(!rule.Parts.Any(v=>v.Effect=="heal_scale"))Note("回复倍率另核",true);
                    continue;
                }
                if(category=="element_resistance"){active=true;Add(Stat.ElementWard,p.N("ep_damage_resistance")*100);continue;}
                if(category=="damage_scale[caster]"){active=true;Add(Stat.ArtsOut,(p.N("damage_scale")-1)*100);continue;}
                if(category=="enemy_lighter"&&!p.Has("selector.enemy_level_type")){enemy=true;Add(Stat.FoeMass,p.N("mass_level"));continue;}
                if(category=="enemy_attack_speed_down"&&!p.Has("selector.enemy_level_type")&&!p.Has("selector.enemy")){
                    enemy=true;Add(Stat.EnemySpeed,p.N("attack_speed"));continue;
                }
                if(category is "modify_sp[warrior]" or "modify_sp[tank]"){
                    affected=true;Note((category=="modify_sp[warrior]"?"攻击后":"受到攻击后")+"回 "+Delta.Fmt(p.N("sp"))+" 技力，另核技力锁");continue;
                }
                if(category is "damage_block[stack]" or "rogue_3_damage_block[stack]"){
                    affected=true;Note("部署时 "+rule.Parts.Count(v=>v.Effect==category)+" 层护盾，承伤按护盾耗尽试算");continue;
                }
                if(category is "modify_sp_recover[normal]" or "modify_sp_recover[medic]" or "modify_sp_recover[caster]"){
                    bool? eligible=Conditional.Natural(op,env.Skill);
                    if(eligible==false)continue;
                    affected=true;
                    if(eligible==true&&env.Skill is >0){active=true;Add(Stat.Recovery,p.N("sp_recovery_per_sec"));Note("仅自然回技");}
                    else Note("自然回复技能每秒 +"+Delta.Fmt(p.N("sp_recovery_per_sec"))+"，核对所选技能");
                    continue;
                }
                if(category=="modify_sp[attack_or_damage]"){
                    if(Conditional.Natural(op,env.Skill)==true)continue;
                    affected=true;Note("仅攻回或受击回技，每 "+Delta.Fmt(p.N("interval"))+" 秒额外 "+Delta.Fmt(p.N("sp"))+" 点");continue;
                }
                if(category=="rogue_3_increasemaxhpwhenhavingshield"){
                    affected=true;
                    if(env.InitialShields is >0){Add(Stat.Hp,100*p.N("max_hp"));Note("已确认开战时有护盾值");}
                    else Note("待核开战时关卡护盾值，干员屏障不计");
                    continue;
                }
                if(category=="attri_up_filter_level_cost"){
                    affected=true;
                    if(env.At?.CurrentDp>=p.N("cost")){Add(Stat.Hp,100*p.N("max_hp"));Add(Stat.Block,p.N("block_cnt"));}
                    Note("仅当前部署费用达到 "+Delta.Fmt(p.N("cost"))+" 时");continue;
                }
                if(category=="rogue_5_attribute_up_when_take_damage"){
                    affected=true;
                    if(facts?.DamageCount is >=0)Add(Stat.Speed,p.N("attack_speed")*Math.Min(facts.DamageCount.Value,p.N("max_stack_cnt")));
                    Note("按本人确认受伤次数");continue;
                }
                if(category=="rogue_5_character_in_candle_holder_common_buff"){
                    affected=true;
                    if(facts?.Candle==true){
                        Add(Stat.Hp,100*p.N("max_hp"));Add(Stat.Defence,p.N("def")*100);Add(Stat.Attack,p.N("atk")*100);
                        Note("本人已确认为伺烛客");
                    }else Note("仅伺烛客的额外部分未计",facts?.Candle==null);
                    continue;
                }
            }
            if(Conditional.Context(p.Effect) is {} scope){
                Note(scope.detail);affected|=scope.category==Channel.Trigger;
                enemy|=scope.category==Channel.Target;indirect|=scope.category==Channel.Support;
                if(scope.category==Channel.Utility)return Result(Channel.Utility);
                continue;
            }
            if(p.IsEnemy)
            {
                enemy=true;
                if(p.Has("selector.enemy")||p.Has("selector.enemy_level_type")){Note("需核实对应敌人或品阶",true);continue;}
                decimal Mult(string k){decimal n=p.N(k);return 100*(n>=1?n-1:n);}
                if(p.key=="global_buff_normal"&&p.Effect is "enemy_def_down" or "enemy_atk_down" or "enemy_max_hp_down"){
                    if(p.Effect=="enemy_def_down")Add(Stat.FoeDef,Mult("def"));
                    if(p.Effect=="enemy_atk_down")Add(Stat.FoeAttack,Mult("atk"));
                    if(p.Effect=="enemy_max_hp_down")Add(Stat.FoeHp,Mult("max_hp"));
                    continue;
                }
                if(p.key=="global_buff_stack_base_one"&&p.N("damage_scale")>0)
                {
                    var amp=(p.N("damage_scale")-1)*100;
                    if(p.Effect=="enemy_damage_scale[phy]"){Add(Stat.Physical,amp);continue;}
                    if(p.Effect=="enemy_damage_scale[mag]"){Add(Stat.Arts,amp);continue;}
                    if(p.Effect=="enemy_damage_scale[pure]"){Add(Stat.Pure,amp);continue;}
                }
                Note("敌方触发或状态，需另行核实",true);continue;
            }
            bool actor=p.IsPeople||p.Targeted||p.key=="global_buff_stack";
            affected|=actor;
            if(p.Has("reliance_relics")||p.Has("reliance_relic")){Note("需另核成套藏品",true);continue;}
            if(p.Has("condition_key"))
            {
                if(p.S("condition_key")=="fullstomach"&&env.Inspired is bool used)
                {
                    if((p.S("condition_value")=="true")!=used){Note("当前灵感条件不满足");continue;}
                    Note(used?"本战确认消耗灵感":"本战确认未消耗灵感");
                }
                else {Note("需核对本战灵感",true);continue;}
            }
            if(p.Has("validator.roguelike_event_type"))
            {
                bool boss=p.S("validator.roguelike_event_type")=="battle_boss";
                if(boss?!env.Boss:!env.Duel){Note(boss?"首领战另有加成":"狭路相逢另有加成");continue;}
                Note(boss?"按首领战":"按狭路相逢");
            }
            int stack=1;
            if(p.key.StartsWith("layer_char_",StringComparison.Ordinal))
            {
                int? num=owned.Stacks;
                if(rule.Parts.Any(x=>x.key=="layer_relic_owned"&&x.S("sub_type")=="secret")&&env.Chapters.HasValue)num=env.Chapters;
                if(p.N("stack_by_res_cnt")>=1)
                {
                    string resource=p.S("stack_by_res");
                    int? resources=resource=="rogue_"+rule.Theme+"_gold"?env.Coins:
                        rule.Theme==4&&resource=="rogue_4_fragment"?env.Fragments:null;
                    decimal step=p.N("stack_by_res_cnt");
                    // A cached layer can predate spending. Only use the current resource.
                    num=resources is >=0&&step<=int.MaxValue&&decimal.Truncate(step)==step?resources.Value/(int)step:null;
                }
                if(!num.HasValue||num<0||p.Has("divine_type")){Note("层数或触发未核，不按持有件数叠加",true);continue;}
                stack=Math.Min(num.Value,Limit(rule));Note("按已核 "+stack+" 层");
            }
            if(p.key.StartsWith("char_squad_attribute_",StringComparison.Ordinal))
            {
                if(env.Team==null||env.Team.Any(r=>string.IsNullOrEmpty(r.Job))){Note("需要当前实编名单",true);continue;}
                var distinct=env.Team.GroupBy(t=>t.Name).Select(g=>g.First()).ToArray();
                stack=p.key.EndsWith("_ex",StringComparison.Ordinal)?distinct.Select(t=>t.Job).Distinct().Count():
                    distinct.Count(t=>t.Qualifies(p)==true);
                Note("按已确认编队 "+stack+" 份，未把新招算作入队");
            }
            bool mul=p.key is "char_attribute_mul" or "char_squad_attribute_mul" or "char_squad_attribute_mul_ex" or "layer_char_attribute_mul";
            bool add=p.key is "char_attribute_add" or "char_squad_attribute_add" or "layer_char_attribute_add";
            if(mul||add)
            {
                active=true;
                if(mul){
                    Add(Stat.Hp,p.N("max_hp")*100*stack);Add(Stat.Attack,p.N("atk")*100*stack);
                    Add(Stat.Defence,p.N("def")*100*stack);Add(Stat.CostRate,p.N("cost")*100*stack);
                    Add(Stat.Respawn,p.N("respawn_time")*100*stack);
                }
                else{
                    Add(Stat.Armour,p.N("def")*stack);Add(Stat.Resist,p.N("magic_resistance")*stack);
                    Add(Stat.Speed,p.N("attack_speed")*stack);Add(Stat.Block,p.N("block_cnt")*stack);
                    Add(Stat.Cost,p.N("cost")*stack);Add(Stat.Penetration,p.N("def_penetrate")*100*stack);
                    Add(Stat.Regen,p.N("hp_recovery_per_sec")*stack);Add(Stat.RegenRate,p.N("hp_recovery_per_sec_by_max_hp_ratio")*100*stack);
                    if(p.Has("base_force_level")||p.Has("one_minus_status_resistance"))Note("力道或异常状态另核",true);
                }
                continue;
            }
            if(p.key=="char_skill_cost_mul"&&p.N("scale")>0){
                active=true;Add(Stat.SkillCost,100*(p.N("scale")-1));continue;
            }
            if(p.key=="global_buff_stack"&&p.Effect=="modify_sp[born]"){
                active=true;Add(Stat.StartSp,p.N("sp"));continue;
            }
            if(p.key.Contains("random_target")){Note("目标随机，不能提前分给个人");unknown=true;continue;}
            if(!actor)unknown=true;
            Note(actor?"另有条件见说明":"另有机制，见说明",true);
        }
        if(d.Count>0)return Result(active?Channel.Direct:enemy?Channel.Target:Channel.Support);
        if(affected)return Result(Channel.Trigger);
        if(enemy)return Result(Channel.Target);
        if(price)return Result(Channel.Price);
        if(unknown)return Result(Channel.Check);
        if(indirect)return Result(Channel.Support);
        return Result(Channel.Excluded);
    }
}
