// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using System;
using System.Linq;
using System.Collections.Generic;
using static Bento.Strategy.RelicLadder;

namespace Bento.Strategy;

// A trigger identifies an opportunity, never a guaranteed hit, payout or permanent stat.
// Use the selected skill. The player can check it in either direction without consuming it.
internal sealed record SkillUse(string Name,int Phase,bool Manual,bool Passive,bool Ammo,bool Timed);
internal sealed record SkillSet(string Name,string Job,string Branch,string Tile,SkillUse[] Moves)
{
    internal bool Same(ActorSpec a)=>Name==a.Name&&Job==a.Job&&Branch==a.Branch&&Tile==a.Tile;
}
internal static class FieldTriggers
{
    internal enum Gate { None,Print,Haste,Book,Poems,Cloud,Mural,Star,Ice,Pet,River,Cycle }
    const string Careers="warrior|sniper|tank|medic|support|caster|special|pioneer";
    internal static Gate Read(Benefit b)
    {
        if(b.Theme!=6||b.Type!="收藏品"||!b.Id.StartsWith("rogue_6_relic_",StringComparison.Ordinal))return Gate.None;
        var p=b.Parts;
        bool Term(int at,string effect,int fields,bool jobs=false)=>
            at<p.Length&&p[at].key=="global_buff_normal"&&p[at].Effect==effect&&
            p[at].blackboard.Length==fields&&(!jobs||p[at].S("selector.profession")==Careers);
        bool Ammo(decimal fraction)=>p.Length==1&&Term(0,"add_remaining_ammo_by_max_ratio",4,true)&&
            p[0].N("ammo_max_ratio")==.3m&&p[0].N("ammo_add_ratio")==fraction;
        bool Lift(int damage)=>p.Length==2&&Term(0,"enemy_get_damage[levitateandmassloss]",2)&&p[0].N("value")==damage;
        return (b.Id,b.Name) switch{
            ("rogue_6_relic_legacy_137","传芳雕版") when p.Length==1&&Term(0,"atk_up_when_atk_in_ammo_skill_state",4,true)&&
                p[0].N("atk")==.02m&&p[0].N("max_stack_cnt")==30=>Gate.Print,
            ("rogue_6_relic_legacy_138","三尺万象") when p.Length==1&&Term(0,"ammo_skill_start_attri_up",4,true)&&
                p[0].N("attack_speed")==100&&p[0].N("duration")==15=>Gate.Haste,
            ("rogue_6_relic_legacy_139","《炎国字汇》") when Ammo(.3m)=>Gate.Book,
            ("rogue_6_relic_legacy_140","《雅集》") when Ammo(.5m)=>Gate.Poems,
            ("rogue_6_relic_legacy_119","天穹尘埃") when p.Length==1&&Term(0,"rogue_3_levitate[whenmanulskill]",4,true)&&
                p[0].N("levitate_duration")==5&&p[0].S("selector.buildable")=="ranged"=>Gate.Cloud,
            ("rogue_6_relic_legacy_120","古老壁画") when Lift(1000)&&Term(1,"enemy_silence[levitateandmassloss]",2)&&
                p[1].N("silence")==10=>Gate.Mural,
            ("rogue_6_relic_legacy_121","万星园之辉") when Lift(2000)&&Term(1,"enemy_weak[levitateandmassloss]",3)&&
                p[1].N("damage_scale")==1.3m&&p[1].N("weak[limit]")==10=>Gate.Star,
            ("rogue_6_relic_fight_21","冰中火") when p.Length==2&&Term(0,"enemy_damage_scale[ep]",2)&&
                p[0].N("ep_damage_scale")==1.75m&&Term(1,"enemy_take_element_damage_up[fix]",2)&&
                p[1].N("damage_scale")==1.75m=>Gate.Ice,
            ("rogue_6_relic_legacy_104","“阿猛”") when p.Length==1&&Term(0,"enemy_take_element_damage_up[fix]",2)&&
                p[0].N("damage_scale")==2m=>Gate.Pet,
            ("rogue_6_relic_fight_22","河谷祭祈") when p.Length==4&&Term(0,"rogue_6_enemy_ep_break_fix[dark]",3)&&
                p[0].N("damage_scale")==2.5m&&p[0].N("atk")==.7m&&Term(1,"rogue_6_enemy_ep_break_fix[fire]",3)&&
                p[1].N("damage_scale")==3.8m&&p[1].N("magic_resistance")==-20&&
                Term(2,"rogue_6_enemy_ep_break_fix[sanity]",4)&&p[2].N("damage_scale")==2&&
                p[2].N("damage")==1000&&p[2].N("interval")==1&&Term(3,"rogue_6_enemy_ep_break_fix[water]",5)&&
                p[3].N("damage")==1500&&p[3].N("trig_cnt")==10&&p[3].N("def")==-120&&p[3].N("interval")==.03m=>Gate.River,
            ("rogue_6_relic_fight_28","第一法则") when p.Length==1&&Term(0,"rogue_6_sp_skill_end",3,true)&&p[0].N("sp")==4=>Gate.Cycle,
            _=>Gate.None
        };
    }

    static bool Rounds(Gate gate)=>gate is Gate.Print or Gate.Haste or Gate.Book or Gate.Poems;
    static bool Cast(ActorSpec who,SkillUse skill)=>who.Tile=="ranged"&&skill.Manual;
    // Activation alone doesn't prove any damage instances, or that a fixed timer can speed up.
    static bool FollowUpOnly(string name,int slot,Gate gate)=> (name,slot,gate) switch{
        ("流明",3,Gate.Print) or ("望",3,Gate.Print or Gate.Haste) or
        ("蕾缪安",3,Gate.Print or Gate.Haste) => true,
        _=>false
    };
    static string Extra(string name,int slot,Gate gate)
    {
        var refill=gate is Gate.Book or Gate.Poems;
        return (name,slot) switch{
            ("凯尔希·思衡托",2) when refill=>"若上限为 10 发，首次余 3 补 "+(gate==Gate.Book?3:5)+"，提前停技可能吃不到",
            ("新约能天使",2)=>"成功偷取攻速才另得 5 发，注意被偷速的队友",
            ("新约能天使",3)=>"每次攻击消耗 5 发，发数不等于攻击次数",
            ("望",3) when gate==Gate.Print=>"主动期间停止攻击，棋子伤害归属待核，不预叠层",
            ("望",3) when gate==Gate.Haste=>"停止普攻，攻速不等于棋子部署频率",
            ("蕾缪安",3) when gate==Gate.Print=>"停止普攻，结束时才轰炸，暂不计叠层",
            ("蕾缪安",3) when gate==Gate.Haste=>"每秒消耗 1 发锁定，不假设攻速能加快锁定",
            ("流明",3) when gate==Gate.Print=>"治疗不是伤害，单靠治疗不能叠攻击",
            ("机械师",2) when gate==Gate.Haste=>"普攻加快，破盾才补盾，攻速不加快补盾",
            ("维伊",3)=>"发射储存能量扣 1 发，转置能量扣 3 发",
            ("圣约送葬人",2)=>"近战闪避可能补弹，触发线随余弹变化",
            ("新约能天使",1)=>"主动停技会一次打出余弹，可能错过补弹线",
            ("信仰搅拌机",3)=>"停止主动攻击，先看是否受击和反击间隔",
            ("望",3)=>"额外部署棋子消耗弹药，棋子库存与剩余弹药分开看",
            ("机械师",2)=>"破盾后耗弹续盾，不按普攻计数",
            ("流明",3)=>"治疗异常目标时耗弹，不是每次治疗都扣弹",
            ("克莱门莎",3)=>"侵蚀爆发时耗弹，先看能否触发",
            ("信仰搅拌机",2)=>"抵挡致命伤害会额外耗弹",
            ("烛煌",3)=>"灼燃爆发还会补弹，注意持续失血",
            ("假日威龙陈",2)=>"先核是否蓄力，弹量不同",
            ("假日威龙陈",3)=>"每次攻击消耗 2 发",
            ("号角",2)=>"过载后主动关闭会失血",
            ("蕾缪安",3)=>"先消耗子弹锁定，技能结束才轰炸",
            _=>""
        };
    }
    static string Rule(Gate gate)=>gate switch{
        Gate.Book=>"每次开技首次余 30% 弹药时补上限的 30%",
        Gate.Poems=>"每次开技首次余 30% 弹药时补上限的 50%",
        Gate.Print=>"开弹药技后每次造成伤害攻击 +2%，最多 30 层，首击不按满层",
        Gate.Haste=>"开弹药技后 15 秒攻速 +100，快打可能提早耗光弹药",
        Gate.Cloud=>"远程手动开技时范围内浮空 5 秒，核对免疫和重量",
        Gate.Mural=>"进出浮空或失重时各 1000 法伤并沉默 10 秒，先核免疫",
        Gate.Star=>"进出浮空或失重时各 2000 法伤、10 秒内承伤 +30%，不预叠加",
        Gate.Ice=>"敌方所受元素损伤和元素伤害 +75%，普通物法伤害不变",
        Gate.Pet=>"只加敌方所受元素伤害 100%，不加积条速度",
        Gate.River=>"需要敌方实际进入对应损伤爆发，积条本身不增强",
        Gate.Cycle=>"技能结束才回 4 技力，首开不提前，先核能否再开",
        _=>""
    };

    // Only direct sources of the two states count. A landing hit or stun alone cannot start one.
    static string Lift(string n,int slot,int? rank)=>(n,slot) switch{
        ("奥达",2)=>"溅射到重量 ≤3 的目标",
        ("艾丽妮",2)=>"限重量 ≤3 的地面目标",
        ("艾丽妮",1 or 3) or ("岳羽由加莉",1) or ("雪绒",2)=>"命中可浮空目标",
        ("重岳",2)=>"第一天赋生效的目标才被托起",
        ("霍尔海雅",1)=>"只打到一个目标时浮空",
        ("霍尔海雅",2)=>"多段概率浮空",
        ("霍尔海雅",3)=>"旋风首个命中目标浮空",
        ("安洁莉娜",3)=>"技能内全场失重",
        // 极速送达在精零也能起飞，但让范围内敌人失重的天赋在精一才解锁。
        ("予愿安洁莉娜",1) when rank is 1 or 2=>"部署后立刻起飞，天赋使攻击范围内的敌人失重",
        ("予愿安洁莉娜",2)=>"起飞时范围内失重，滑翔掠过的地面敌人浮空，不预叠加",
        ("予愿安洁莉娜",3)=>"起飞后范围内失重",
        ("遥",3)=>"敌人攻击我方浮泡时浮空",
        ("阿罗玛",_) when rank>=1=>"天赋首次攻击同一敌人浮空，落地追伤本身不提供浮空",
        _=>""
    };
    // A buildup source and an elemental damage packet are two different things.
    static string Buildup(string n,int slot,int? rank)=>(n,slot) switch{
        ("酒神",2)=>"攻击及召唤触发后可造成神经损伤，核对诱导与到达",
        ("酒神",3)=>"先施加神经损伤再持续积条",
        ("酒神",1)=>"攻击附带神经损伤，束缚期增强",
        ("聆音",1) or ("真言",1 or 2) or ("Miss.Christine",1)=>"命中附带神经损伤",
        ("响石",2)=>"周围地面敌人持续受神经损伤",
        ("响石",_) when rank>=1=>"须实际阻挡才由天赋造成神经损伤",
        ("妮芙",1 or 2) or ("折光",1) or ("凛视",1 or 2)=>"命中附带凋亡损伤",
        ("塑心",_)=>"天赋在范围内持续造成凋亡损伤",
        ("菲莱",2)=>"受击时对周围地面敌人附带凋亡损伤",
        ("烛煌",1 or 2) or ("波卜",1 or 2) or ("温米",1)=>"技能可造成灼燃损伤",
        ("塔露拉",_)=>"天赋造成法伤时附带灼燃损伤",
        ("余",1)=>"受到攻击时造成灼燃损伤",
        ("余",3)=>"其他友方穿过火墙的法伤附带灼燃损伤",
        ("余",_) when rank>=1=>"阻挡时天赋持续造成灼燃损伤",
        ("克莱门莎",1 or 3) or ("伯塔尼",1 or 2)=>"命中附带侵蚀损伤",
        ("克莱门莎",2)=>"漩涡覆盖时造成侵蚀损伤",
        ("裂响",2)=>"带增益受击后对地面敌人造成侵蚀损伤",
        ("珊比",2)=>"队友对胶内敌人造成物伤时附带侵蚀损伤",
        ("珊比",_) when rank>=1=>"天赋造成物伤时附带侵蚀损伤",
        _=>""
    };
    static string ElementHit(string n,int slot,int? rank)=>(n,slot) switch{
        ("聆音",2) or ("真言",1 or 2) or ("Miss.Christine",2)=>"仅看神经爆发期间的元素伤害",
        ("真言",3)=>"麻痹溢出才有跳跃元素伤害",
        ("妮芙",1 or 3) or ("折光",1 or 2)=>"仅看凋亡爆发期间的元素伤害",
        ("温米",2) or ("烛煌",3) or ("塔露拉",3)=>"仅看灼燃爆发期间的元素伤害",
        ("克莱门莎",3)=>"侵蚀爆发后额外的元素伤害",
        ("妮芙",_) when rank>=1=>"天赋需攻击凋亡爆发中的目标",
        ("真言" or "Miss.Christine",_) when rank>=1=>"天赋需敌人触发麻痹",
        ("烛煌" or "温米",_) when rank>=1=>"天赋需灼燃爆发开始",
        _=>""
    };
    // An operator can receive a barrier from another operator. Keep this separate
    // from the caster-only triggers above. A shield charge, the objective's shield
    // and elemental protection aren't evidence of a live personal barrier.
    internal static bool Vest(Benefit b)=>b is {Theme:6,Type:"收藏品",Id:"rogue_6_relic_fight_9",Name:"战术背心"}&&
        b.Parts.Length==1&&b.Parts[0] is {key:"global_buff_normal",blackboard.Length:3} p&&p.Effect=="rogue_6_char_shield_damage_scale"&&
        p.S("selector.profession")==Careers&&p.N("damage_scale")==1.4m;
    static int SourceOfBarrier(Benefit b)
    {
        if(b.Theme!=6||b.Type!="收藏品"||b.Parts.Length!=1||b.Parts[0] is not {key:"global_buff_normal",blackboard.Length:4} p||
           p.S("selector.profession")!=Careers)return 0;
        return (b.Id,b.Name,p.Effect) switch{
            ("rogue_6_relic_fight_10","赐福新生","rogue_6_char_first_shield")
                when p.N("scale")==3m&&p.N("atk_scale")==.5m=>1,
            ("rogue_6_relic_fight_13","液体化肥","rogue_6_shield_when_attack")
                when p.N("value")==50m&&p.N("add_shield")==100m=>2,
            _=>0
        };
    }
    internal static string BarrierPair(Owned item,RelicShelf shelf)
    {
        if(shelf.Scene.Theme!=6||!Good(item)||shelf.Missing.Length!=0)return "";
        int pair=0;
        if(Vest(item.Item)){
            foreach(var held in shelf.Held)if(Good(held))pair|=SourceOfBarrier(held.Item);
        }else if(shelf.Held.Any(h=>Good(h)&&Vest(h.Item)))pair=SourceOfBarrier(item.Item);
        return pair switch{
            1=>"赐福新生只给首位部署者屏障。战术背心看持屏障期间谁在打伤害",
            2=>"液体化肥每次攻击失去 50 生命，至少留 1 点，换 100 屏障。先保生存，再看战术背心的覆盖期",
            3=>"首位有赐福新生，其他人也可能靠液体化肥获得屏障。后者每次攻击失去 50 生命，先保生存",
            _=>""
        };
    }
    const string VestRule="有屏障的干员伤害为原来的 140%，屏障消失即失效";
    // 2 is an immediate personal window worth inspecting. 1 is conditional.
    // 0 supplies someone else. None of them add attack to a permanent panel.
    readonly record struct BarrierCue(int Window,string Why);
    static BarrierCue? Barrier(ActorSpec who,SkillUse skill,int slot,int rank)
    {
        if(rank is <0 or >2||rank<skill.Phase||!ActorSpec.Contains(Careers,who.Job))return null;
        return (who.Name,slot,skill.Name) switch{
            ("机械师",2,"协防术式")=>new(2,"开技给自己屏障，破盾补盾要耗弹药"),
            ("斥罪",3,"披荆斩棘")=>new(2,"开技给自己屏障，注意攻速与承伤"),
            ("斥罪",2,"坚心苦修")=>new(1,"天赋给自己屏障，开技停普攻，核对范围伤害时屏障是否仍在"),
            ("新约能天使",2,"开火成瘾症")=>new(2,"先核偷取目标，自己与目标的屏障都会衰减"),
            ("电弧",1,"律动线")=>new(2,"开技给自己屏障，最多算到技能结束，不外推召唤物"),
            ("左乐",2,"行险")=>new(1,"开技失血换屏障，先确认能活到输出"),
            ("左乐",3,"佑序有炎")=>new(1,"回血转成屏障后才核对后续伤害"),
            ("摩根",2,"无畏招架")=>new(1,"失血后获得衰减屏障，核对输出窗口"),
            ("砾",2,"鼠群")=>new(1,"落地屏障持续衰减，先看能否打出伤害"),
            ("傀影",1,"暗夜魅影")=>new(1,"核对物理屏障剩余时间和输出"),
            ("摆渡人",2,"同胞的意志")=>new(1,"生命回复溢出后才转成屏障"),
            ("响石",2,"震撼型指路")=>new(2,"开技给自己短时屏障，先核剩余量"),
            ("凛御银灰",1,"周旋的谋略")=>new(0,"看靠近风雪之眼的减费干员落地后能否带屏障输出"),
            ("娜斯提",2,"“执行”")=>new(0,"看装置前方的干员，娜斯提开技有屏障但会停攻"),
            ("冻河",1,"一无所有之人")=>new(0,"被施加效果的干员受击才获得衰减屏障"),
            ("图耶",1,"水流环") or ("闪灵",2,"自动掩护")=>new(0,"看接受治疗的干员能否带屏障输出"),
            ("深律",2,"沉音宁神") or ("夜莺",2,"法术护盾")=>new(0,"给治疗目标法术屏障，核对目标的输出时间"),
            ("机械师",_,_) when rank==2=>new(2,"精二落地自带屏障，先看接敌时是否还在"),
            ("斥罪",_,_)=>new(2,"落地自带屏障，先看接敌时是否还在"),
            ("休谟斯",_,_) when rank>=1=>new(1,"溢出回复才能转成屏障"),
            ("信仰搅拌机",_,_) when rank==2=>new(1,"一段时间不主动攻击才得屏障，核对再出手时机"),
            ("珊比",_,_) when rank==2=>new(1,"伤害过的敌人触发侵蚀爆发时才得屏障"),
            ("医生",_,_) when rank>=1=>new(0,"溢出治疗给目标衰减屏障，看谁实际输出"),
            ("凯瑟琳",_,_)=>new(0,"先确认装置给了哪名干员屏障"),
            ("莎草",_,_)=>new(0,"治疗给目标短时屏障，看谁实际输出"),
            _=>null
        };
    }
    static Influence? VestUse(Owned owned,ActorSpec who,Situation state)
    {
        var at=state.At is {} a&&a.Who==who.Name&&who.Name!=""?a.Shielded:null;
        if(who.Uses==null&&state.Skill==null&&at==null&&Good(owned))return null;
        Influence Tip(string text,Channel mode=Channel.Trigger)=>new(owned.Item,mode,Array.Empty<Delta>(),new[]{text},true);
        if(!Good(owned))return Tip("先核对层数和归属",Channel.Check);
        if(at.HasValue)return Tip(at.Value?VestRule:"本人当前没有屏障，暂不计增伤");
        if(!ActorSpec.Contains(Careers,who.Job)||Selected(who,state.Skill) is not {} m||
           state.KnownRank is not (>=0 and <=2)||state.KnownRank<m.Phase||Assigned(state,who,10))
            return Tip("先确认技能能否使用，再核对本人屏障。"+VestRule,Channel.Check);
        int slot=state.Skill!.Value;
        return Barrier(who,m,slot,state.KnownRank.Value) is {} via?
            Tip("S"+slot+" "+m.Name+" · "+via.Why+"。"+VestRule):
            Tip("先找能给本人屏障的来源，护盾和加防不算。"+VestRule);
    }
    static Line CompareVest(Line line,RelicShelf shelf,bool clean)
    {
        var o=line.Pick.Entry;
        if(!clean||line.Pick.Why!=line.Reason||!Good(o.Candidate))return line;
        string pair=BarrierPair(o.Candidate,shelf);
        var paths=new List<(int window,string text)>();
        foreach(var a in shelf.Roster.Where(r=>r.Lineup&&!r.Away)){
            var who=shelf.Find(a.Name);
            if(Selected(who,a.Skill) is not {} skill||Assigned(shelf.Scene,who,10)||
               Barrier(who,skill,a.Skill!.Value,a.UpgradeRank) is not {} cue)continue;
            paths.Add((cue.Window,a.Name+" S"+a.Skill+"（"+cue.Why+"）"));
        }
        bool inspect=paths.Any(x=>x.window==2);
        string lead=paths.Count==0?(pair==""?"先核主力的屏障来源，护盾和加防不算。":""):
            "先看"+string.Join("、",paths.OrderByDescending(x=>x.window).Take(2).Select(x=>x.text))+"。";
        if(pair!="")lead+=pair+"。";
        return line with{Inspect=inspect,Reason=lead+VestRule+"。"+line.Reason};
    }

    internal static bool Good(Owned x)=>x.Stacks==null&&x.Owners is { Length:0 };
    internal static SkillUse? Selected(ActorSpec who,int? slot)
        =>who.Uses is {} set&&set.Same(who)&&slot is >0&&slot<=set.Moves.Length?set.Moves[slot.Value-1]:null;
    static bool Assigned(Situation state,ActorSpec who,int grant)
        =>state.TriggerBag.Any(x=>x.Item.Grant==grant&&(!Owned.Safe(x.Item.Id,x.Owners)||x.Owners.Length==0||x.Assigned(who.Name)));
    static bool Other(Situation state,Gate which)=>state.TriggerBag.Any(x=>Good(x)&&Read(x.Item)==which);
    static string Path(Gate gate,ActorSpec who,SkillUse m,int slot,int? rank,Situation env)
    {
        if(Rounds(gate))return m.Ammo?"弹药技":"";
        string n=who.Name;
        if(gate==Gate.Cycle)return m.Passive?"":m.Timed||m.Ammo?"核对结束点":"持续或瞬发，先核结束判定";
        if(gate==Gate.Cloud)return Cast(who,m)?"远程手动":"";
        if(gate is Gate.Mural or Gate.Star){
            string direct=Lift(n,slot,rank);
            if(direct!="")return direct;
            return Cast(who,m)&&!Assigned(env,who,13)&&Other(env,Gate.Cloud)?"须通过已持天穹尘埃手动开技":"";
        }
        string buildup=Buildup(n,slot,rank),hit=ElementHit(n,slot,rank);
        return gate switch{
            Gate.River=>buildup,
            Gate.Ice=>buildup==""?hit:hit==""?buildup:buildup+"，"+hit,
            Gate.Pet=>hit,
            _=>""
        };
    }
    internal static Influence? Resolve(Owned owned,ActorSpec who,Situation state)
    {
        if(state.Theme!=6)return null;
        if(Vest(owned.Item))return VestUse(owned,who,state);
        var gate=Read(owned.Item);
        if(gate==Gate.None)return null;
        // A scope-only lookup supplies neither the skill table nor a selected slot.
        // Preserve the catalogue's full targeting / role description in this case.
        if(who.Uses==null&&state.Skill==null&&Good(owned))return null;
        Influence Say(Channel mode,string text="")=>new(owned.Item,mode,Array.Empty<Delta>(),
            text.Length>0?new[]{text}:Array.Empty<string>(),mode!=Channel.Excluded);
        if(!Good(owned))return Say(Channel.Check,"请先核对层数和归属，不推定叠加");
        if(who.Uses is not {} book||!book.Same(who))
            return Say(Channel.Check,"职业或技能资料待核，先确认所用技能");
        if(book.Moves.Length==0)return Say(Channel.Excluded);
        if(Assigned(state,who,10))return Say(Channel.Check,"先核指中狼归属，禁用技能时不预支开技收益");
        if(gate==Gate.Cloud&&Assigned(state,who,13))return Say(Channel.Check,"先核零食盒归属，自动开技不按手动触发");
        var slot=state.Skill;
        bool flying=who.Name=="予愿安洁莉娜"&&gate is Gate.Mural or Gate.Star;
        if(Selected(who,slot) is not {} skill){
            if(slot is >0)return Say(Channel.Check,"技能序号待核");
            if(flying){
                if(state.KnownRank==0)return Say(Channel.Excluded);
                var options=state.KnownRank==1?"S1/S2":"S1/S2/S3";
                return Say(Channel.Check,"待确认出战技能 "+options+" 和精英阶段。精一解锁起飞失重，暂不计入收益");
            }
            var may=book.Moves.Select((m,index)=>Path(gate,who,m,index+1,null,state)!=""?"S"+(index+1):"")
                .Where(x=>x!="").ToArray();
            return may.Length==0?Say(Channel.Excluded):Say(Channel.Trigger,"待确认出战技能 "+string.Join("/",may)+" 和精英阶段，暂不计入收益");
        }
        if(state.KnownRank is >=0&&state.KnownRank<skill.Phase)return Say(Channel.Check,"精英阶段不足，先确认技能是否可用");
        if(flying&&state.KnownRank is null or <0 or >2)
            return Say(Channel.Check,"先核精英阶段，精一才解锁起飞失重，暂不计入收益");
        int index=slot!.Value;
        string path=Path(gate,who,skill,index,state.KnownRank,state);
        if(path=="")return Say(Channel.Excluded);
        string note="S"+index+" "+skill.Name+" · "+path+"。"+Rule(gate);
        string more=Rounds(gate)?Extra(who.Name,index,gate):"";
        if(more!="")note+="。"+more;
        if((gate==Gate.Book&&Other(state,Gate.Poems))||(gate==Gate.Poems&&Other(state,Gate.Book)))
            note+="。两项补弹触发顺序待核，别直接相加";
        if((gate==Gate.Ice&&Other(state,Gate.Pet))||(gate==Gate.Pet&&Other(state,Gate.Ice)))
            note+="。另有同类元素增益，叠加待核";
        if(state.KnownRank is null or <0 or >2)note+="。精英阶段待确认";
        return Say(Channel.Trigger,note);
    }

    internal static Line? Compare(Line line,RelicShelf shelf,bool clean)
    {
        var o=line.Pick.Entry;
        if(Vest(o.Candidate.Item))return CompareVest(line,shelf,clean);
        var gate=Read(o.Candidate.Item);
        if(gate==Gate.None)return null;
        if(!clean||line.Reason!=line.Pick.Why||!Good(o.Candidate)||line.Pick.Priority!=TeamRelics.Tier.Check||line.Grade!=Band.Check||
            shelf.Has(o.Candidate.Item)||shelf.Item(o.Candidate.Item.Id)!=o.Candidate.Item)return line;
        // A saved calculation profile is not a confirmation of this fight's chosen skill.
        var team=shelf.Roster.Where(r=>r.Lineup&&!r.Away).ToArray();
        var known=new List<string>();
        foreach(var a in team){
            var who=shelf.Find(a.Name);
            if(Selected(who,a.Skill) is not {} skill||a.UpgradeRank<skill.Phase||a.UpgradeRank>2||Assigned(shelf.Scene,who,10)||
                gate==Gate.Cloud&&Assigned(shelf.Scene,who,13))continue;
            string reason=Path(gate,who,skill,a.Skill!.Value,a.UpgradeRank,shelf.Scene);
            if(reason.Length==0||FollowUpOnly(who.Name,a.Skill!.Value,gate))continue;
            known.Add(a.Name+" S"+a.Skill+(gate is Gate.River or Gate.Ice or Gate.Pet or Gate.Star or Gate.Mural?"（"+reason+"）":""));
        }
        if(known.Count==0)return line;
        bool conflict=(gate==Gate.Book&&Other(shelf.Scene,Gate.Poems))||(gate==Gate.Poems&&Other(shelf.Scene,Gate.Book))||
            (gate==Gate.Ice&&Other(shelf.Scene,Gate.Pet))||(gate==Gate.Pet&&Other(shelf.Scene,Gate.Ice));
        bool special=gate is not Gate.Cycle;
        var main=string.Join("、",known.Take(3))+(known.Count>3?"等 "+known.Count+" 人":"");
        var why=(special?"编队触发候选 · ":"先看第二轮 · ")+main+"。"+Rule(gate)+"。"+
            (conflict?"叠加顺序待核。":"")+(o.Price>0?"先核触发再花锭。":"确认下一战能触发再选。");
        // Same 'check' tier and budget guards. Never let the cue buy an item on its own.
        return line with{Inspect=special&&!conflict,Reason=why+line.Reason};
    }

    internal static string ForBid(RelicShelf shelf,string name,int? slot,int grade,bool already,bool quoted=false)
    {
        if(shelf.Scene.Theme!=6||shelf.Missing.Length!=0||grade<0||grade>2)return "";
        var who=shelf.Find(name);
        if(Selected(who,slot) is not {} skill||grade<skill.Phase||Assigned(shelf.Scene,who,10))return "";
        var paths=new List<string>();
        foreach(var owned in shelf.Held){
            if(Vest(owned.Item)&&Good(owned)){
                if(quoted&&Barrier(who,skill,slot!.Value,grade) is {} viaShield)
                    paths.Add("战术背心 · "+viaShield.Why+"，仅在实际输出者有屏障时增伤");
                continue;
            }
            Gate gate=Read(owned.Item);
            if(gate is Gate.None or Gate.Cycle||gate==Gate.Cloud&&Assigned(shelf.Scene,who,13)||!Good(owned))continue;
            string via=Path(gate,who,skill,slot!.Value,grade,shelf.Scene);
            if(via!=""&&!FollowUpOnly(name,slot!.Value,gate))paths.Add(owned.Item.Name+" · "+via);
        }
        if(paths.Count==0)return "";
        return "若上阵用 S"+slot+"，"+string.Join("，",paths.Take(2))+(paths.Count>2?"等 "+paths.Count+" 件":"")+
            (already?"。进阶不重复计旧增益":"。先补队伍缺口，按实际触发核对");
    }
}
