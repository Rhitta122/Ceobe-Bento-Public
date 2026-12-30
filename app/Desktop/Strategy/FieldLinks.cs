// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using static Bento.Strategy.RelicLadder;
namespace Bento.Strategy;

// Share one match between a held relic viewed from a voucher and an unbought
// relic viewed from a squad. No stack, DPS or state change is inferred.
internal static class FieldLinks
{
    internal sealed record Match(string Who,string Effect,string Codes,bool Branch,string Stat="",int Each=0,string Unit=""){
        internal string Layers(RelicShelf shelf,string candidate="",bool promote=false){
            if(Each==0)return "";
            var live=shelf.Scene.Team?.DistinctBy(a=>a.Name).ToArray();
            if(live==null||live.Length is 0 or >24||live.Any(a=>Fit(a)==null))
                return "编队待核。"+Effect;
            int n=live.Count(a=>Fit(a)==true);
            string gain(int k)=>Stat+" +"+(Each*k)+Unit;
            string here="按已录编队 "+n+" 人，"+gain(n)+"。";
            if(candidate==""||promote||live.Any(a=>a.Name==candidate))return here+"只算编队内的"+Who+"。";
            return here+(n<24?"若净增一名"+Who.Replace("和","或")+"，变为"+gain(n+1)+"。":"")+
                "同类换人不增层，招到后以实编重算。";
        }
        internal bool? Fit(ActorSpec actor){
            string code=Branch?actor.Branch:actor.Job;
            return code==""?null:ActorSpec.Contains(Codes,code);
        }
    }
    // Team protocols count a union in the selected lineup. A purchase,
    // a promotion or a swap within that union does not create another slot.
    static Match? Protocol(Benefit item){
        if(item.Theme is not (3 or 4)||item.Parts.Length!=1)return null;
        var p=item.Parts[0];
        if(p.blackboard.Length!=2)return null;
        string pair=p.S("selector.profession");
        var (label,offset)=pair switch{
            "pioneer|warrior"=>("先锋和近卫",1),"tank|support"=>("重装和辅助",3),
            "medic|sniper"=>("医疗和狙击",5),"caster|special"=>("术师和特种",7),_=>("",0)
        };
        if(offset==0)return null;
        bool mul=p.key=="char_squad_attribute_mul";
        var (key,num,unit,extra)=mul&&p.N("atk")==.08m?("攻击力",8,"%",0):
            mul&&offset<5&&p.N("def")==.10m?("防御力",10,"%",1):
            p.key=="char_squad_attribute_add"&&offset>4&&p.N("attack_speed")==6?("攻击速度",6,"",1):("",0,"",0);
        string[] protocols={"","突击协议-利刃","突击协议-散兵","堡垒协议-方阵","堡垒协议-固守",
            "远程协议-遥击","远程协议-克敌","破坏协议-消除","破坏协议-压制"};
        if(num==0||item.Name!=protocols[offset+extra]||item.Id!=$"rogue_{item.Theme}_relic_legacy_{offset+extra+(item.Theme==3?1:0)}"||
            item.Text!=$"战斗编队中每有一名{label}干员，所有{label}干员的{key}+{num}{unit}")return null;
        return new(label,item.Text,pair,false,key,num,unit);
    }
    // Only explicitly matched squad rune multipliers share the additive
    // collection layer. Never combine an unconfirmed lineup or a skill buff.
    internal static bool SquadScale(Influence effect,Stat key){
        if(key is not (Stat.Attack or Stat.Defence)||effect.Mode!=Channel.Direct||effect.Partial||
            effect.Source.Grant!=0||effect.Terms.Length!=1||effect.Terms[0].Key!=key||
            Protocol(effect.Source) is not {Unit:"%"} p||p.Each<=0)return false;
        decimal n=effect.Terms[0].Value/p.Each;
        return effect.Source.Parts[0].Has(key==Stat.Attack?"atk":"def")&&n is >=1 and <=24&&n==decimal.Truncate(n);
    }
    // Isolate named attack-speed modifiers, before caps or block/attack timing.
    // Recruit and operator counts are not a substitute for the selected team.
    static bool ValidCup(Benefit b)=>b.Theme is 3 or 4&&b.Name=="金酒之杯"&&
        b.Id==(b.Theme==3?"rogue_3_relic_legacy_158":"rogue_4_relic_legacy_146")&&
        b.Text=="每有5源石锭，所有我方单位的攻击速度+7"&&b.Parts.Length==1&&
        b.Parts[0] is {key:"layer_char_attribute_add"} p&&p.blackboard.Length==3&&
        p.S("stack_by_res")=="rogue_"+b.Theme+"_gold"&&p.N("stack_by_res_cnt")==5&&p.N("attack_speed")==7;
    static bool Torch(Benefit b)=>b.Theme==3&&b.Id=="rogue_3_relic_fight_20"&&b.Name=="不灭的火炬"&&
        b.Text=="所有干员周围4格每有一名干员，攻击速度+30"&&b.Parts.Length==1&&
        b.Parts[0] is {key:"global_buff_normal"} p&&p.blackboard.Length==3&&p.N("attack_speed")==30&&
        p.Effect=="rogue_3_rangedatkspeedup"&&
        p.S("selector.profession")=="warrior|sniper|tank|medic|support|caster|special|pioneer";
    internal static string SpeedTrade(RelicShelf shelf,Benefit item,int? price,int? paired=null){
        if(price is not (>0 and <=999)||shelf.Scene.Coins is not int coins||coins is <0 or >999||
           paired is <=0 or >999||shelf.Missing.Length>0||shelf.Reserve<0||
           !shelf.Held.Any(x=>ValidCup(x.Item)&&x.Stacks is null or 1)||
           shelf.Item(item.Id)!=item||shelf.Has(item)||item.Grant!=0)return "";
        int after=coins-price.Value-(paired??0);
        if(after<shelf.Reserve)return "";
        int fall=(coins/5-after/5)*7;
        if(fall<=0)return "";
        static string Sign(int x)=>x>0?"+"+x:x.ToString();
        string end="攻速词条，未计上限。";
        string header="余 "+after+" 锭，金酒少 "+fall+"。";
        if(Torch(item)&&paired==null&&shelf.Held.Any(x=>x.Item.Name=="极速之手"))
            return header+"同一人贴邻才吃火炬，极速之手需要四邻空，不能同时计两项。";
        if(Torch(item)&&paired==null)return header+"火炬看上下左右。孤立 −"+fall+"，邻 1 人 "+Sign(30-fall)+"。"+end;
        var team=shelf.Scene.Team;
        if(Protocol(item) is not {Stat:"攻击速度",Each:6} effect||team==null||team.Length is 0 or >24||
            team.Any(a=>effect.Fit(a)==null))return "";
        int n=team.Count(a=>effect.Fit(a)==true);
        if(n==0)return header+"实编未见"+effect.Who+"，没有协议补偿。";
        int net=n*effect.Each-fall;
        if(paired!=null)return "若两件共付 "+(price.Value+paired.Value)+" 锭，"+header+effect.Who+
            "无邻位时合计 "+Sign(net)+"，邻 1 人 "+Sign(net+30)+"。其他人无邻位 −"+fall+"。"+end;
        return header+effect.Who+" "+n+" 人各净变 "+Sign(net)+(n<team.Length?"，其他人 −"+fall:"")+"。"+end;
    }
    internal static string SpeedPair(RelicShelf shelf,Line[] rows,int hold){
        if(shelf.Scene.Theme!=3||rows.Length>64||hold<shelf.Reserve)return "";
        bool Safe(Line l)=>l.Grade is not (Band.Risk or Band.Blocked)&&!l.GoalReview&&
            l.Pick.Entry is {Confirmed:true,Price:>0 and <=999,RequiredForGoal:false,Candidate:{Stacks:null}}&&
            !shelf.Has(l.Pick.Entry.Candidate.Item)&&shelf.Item(l.Pick.Entry.Candidate.Item.Id)==l.Pick.Entry.Candidate.Item;
        var torches=rows.Where(l=>Torch(l.Pick.Entry.Candidate.Item)).ToArray();
        if(torches.Length!=1||!Safe(torches[0])||shelf.Held.Any(x=>x.Item.Name=="极速之手"))return "";
        var cost=torches[0].Pick.Entry.Price;
        foreach(var row in rows.Where(Safe)){
            var item=row.Pick.Entry.Candidate.Item;
            if(Protocol(item) is not {Stat:"攻击速度"}||rows.Count(r=>r.Pick.Entry.Candidate.Item.Id==item.Id)!=1||
               shelf.Scene.Coins-row.Pick.Entry.Price-cost<hold)continue;
            string trade=SpeedTrade(shelf,item,row.Pick.Entry.Price,cost);
            if(trade!="")return item.Name+" ＋ 不灭的火炬。"+trade+"按单个干员的实际相邻人数核对，未计别的支出。";
        }
        return "";
    }
    internal static string SharedTip(Benefit item){
        if(item.Theme==4&&item.Id=="rogue_4_relic_fight_18"&&item.Name=="统帅肖像"&&
           item.Text=="所有我方单位的攻击力、最大生命值+10%，在险路恶敌中，攻击力、最大生命值额外+20%"&&
           item.Parts.Length==2&&item.Parts.All(p=>p.key=="char_attribute_mul")&&
           item.Parts.Any(p=>p.blackboard.Length==2&&p.N("atk")==.10m&&p.N("max_hp")==.10m)&&
           item.Parts.Any(p=>p.blackboard.Length==3&&p.N("atk")==.20m&&p.N("max_hp")==.20m&&p.S("validator.roguelike_event_type")=="battle_boss"))
            return "全队攻、最大生命平时各 +10%，险路恶敌各 +30%。看已有加成后的净增，不用换队。";
        if(item.Theme is 3 or 4&&item.Name=="精神治疗录像带"&&item.Parts.Length==1&&
           item.Parts[0].key=="enemy_attribute_add"&&item.Parts[0].blackboard.Length==1&&
           item.Parts[0].N("one_minus_status_resistance")==1.5m)
            return "先核实眩晕、寒冷等单次控制和敌方免疫。不能据此延长所有技能。";
        return "";
    }
    static bool IsBlade(Benefit b)=>b.Theme is 3 or 4&&
        b.Id==(b.Theme==3?"rogue_3_relic_legacy_109":"rogue_4_relic_legacy_104")&&b.Name=="折戟-破釜沉舟"&&
        b.Text=="所有【近卫】干员的防御力-40%，但攻击力+40%，攻击速度+30"&&b.Parts.Length==2&&
        b.Parts.All(p=>p.S("selector.profession")=="warrior")&&
        b.Parts.Any(p=>p.blackboard.Length==3&&p.key=="char_attribute_mul"&&p.N("atk")==.40m&&p.N("def")==-.40m)&&
        b.Parts.Any(p=>p.blackboard.Length==2&&p.key=="char_attribute_add"&&p.N("attack_speed")==30);
    static string Risks(ActorSpec person)=>person.Job=="warrior"&&person.Branch=="crusher"?
        "若防御基数确为 0，这项减防仍是 0。额外加防另核。":"注意减防后的承伤。";
    static Match? Card(Benefit b){
        if(b.Theme is not (3 or 4))return null;
        bool Legacy(int n,int m)=>b.Id=="rogue_"+b.Theme+"_relic_legacy_"+(b.Theme==3?n:m);
        if(b.Name=="铁卫-突破"&&Legacy(110,105)&&b.Text=="所有【重装】干员的部署费用-3，生命+40%"&&
           b.Parts.Length==2&&b.Parts.All(t=>t.blackboard.Length==2&&t.S("selector.profession")=="tank")&&
           b.Parts.Any(t=>t.key=="char_attribute_add"&&t.N("cost")==-3)&&
           b.Parts.Any(t=>t.key=="char_attribute_mul"&&t.N("max_hp")==.40m))
            return new("重装","部署费用 −3，生命 +40%。最低费用和承伤按实战核对。","tank",false);
        if(IsBlade(b))return new("近卫","攻击力 +40%、攻速 +30，同时防御力 −40%。","warrior",false);
        if(b.Parts.Length!=1)return null;
        var p=b.Parts[0];
        if(b.Theme==3&&b.Id=="rogue_3_relic_legacy_134"&&b.Name=="极速之手"&&
           b.Text=="【处决者】、【伏击客】和【傀儡师】相邻四格内没有我方单位时，攻击速度+120"&&
           p.key=="char_ability_new"&&p.Effect=="rogue_2_attack_speed_up[no_ally_in_range]"&&
           p.blackboard.Length==3&&p.N("attack_speed")==120&&p.S("selector.sub_profession")=="executor|stalker|dollkeeper")
            return new("处决者、伏击客和傀儡师","上下左右四格没有我方单位时攻速 +120。","executor|stalker|dollkeeper",true);
        string role=p.S("selector.profession");
        if(Legacy(123,119)&&b.Name=="支柱-援护"&&b.Text=="所有【辅助】干员使攻击范围内的我方单位攻击力+20%"&&
           p.blackboard.Length==3&&p.key=="char_ability_new"&&p.Effect=="rogue_2_atk_up_in_range"&&role=="support"&&p.N("atk")==.20m)
            return new("辅助","辅助是提供者。站在其攻击范围内的我方单位攻击力 +20%，要让主力吃到，先核朝向和落点。多处覆盖不重复估算。",role,false);
        if(p.blackboard.Length!=2)return null;
        if(Legacy(107,102)&&b.Name=="折戟-锋刃"&&b.Text=="所有【近卫】干员的攻击力+25%"&&
           role=="warrior"&&p.key=="char_attribute_mul"&&p.N("atk")==.25m)
            return new("近卫","近卫攻击力 +25%。有破釜沉舟仍要看减防代价，别把攻击加成当最终伤害。",role,false);
        if(Legacy(130,126)&&b.Name=="锈刃-研磨"&&b.Text=="所有【特种】干员的攻击速度+30"&&
           role=="special"&&p.key=="char_attribute_add"&&p.N("attack_speed")==30)
            return new("特种","特种攻速 +30。落地技能先核攻击方式，攻速不缩短再部署时间。",role,false);
        if(Legacy(114,110)&&b.Name=="残弩-百步穿杨"&&b.Text=="所有【狙击】干员的攻击力+20%"&&
           role=="sniper"&&p.key=="char_attribute_mul"&&p.N("atk")==.20m)
            return new("狙击","狙击攻击力 +20%，看已有加成和敌方防御。",role,false);
        if(Legacy(127,123)&&b.Name=="医者-妙手"&&b.Text=="所有【医疗】干员的攻击速度+50"&&
           role=="medic"&&p.key=="char_attribute_add"&&p.N("attack_speed")==50)
            return new("医疗","医疗攻速 +50。不把攻速点数直接换算成治疗量。",role,false);
        if(Legacy(131,127)&&b.Name=="锈刃-可视静谧"&&b.Text=="所有【特种】干员的再部署时间-35%"&&
           role=="special"&&p.key=="char_attribute_mul"&&p.N("respawn_time")==-.35m)
            return new("特种","特种再部署时间 −35%。先核同一人能否赶上下次接敌。",role,false);
        return null;
    }
    static string Spacing(RelicShelf shelf,Benefit b){
        if(b.Id!="rogue_3_relic_legacy_134")return "";
        var nearby=shelf.Held.Where(a=>a.Item is {Theme:3} t&&(
            t.Id=="rogue_3_relic_fight_19"&&t.Name=="岩角号"&&t.Text=="所有干员周围4格每有一名干员，攻击力+20%"||
            t.Id=="rogue_3_relic_fight_20"&&t.Name=="不灭的火炬"&&t.Text=="所有干员周围4格每有一名干员，攻击速度+30"))
            .Select(a=>a.Item.Name).ToArray();
        return nearby.Length==0?"":"同一人同时吃不到"+string.Join("、",nearby)+"的邻位加成。";
    }
    // Trigger only after both the encounter and the active item are confirmed.
    // No status duration, damage stack or phase is inferred from the stage name.
    internal static string Cresson(Benefit[] owned,bool sentinel){
        const string all="warrior|sniper|tank|medic|support|caster|special|pioneer";
        var text="";
        if(owned.Any(b=>b.Theme==3&&b.Name=="猎人的洞察"&&b.Id=="rogue_3_relic_fight_1"&&
           b.Text=="所有干员攻击【坍缩体】时无视50%的防御力和法术抗性，并使其停顿0.5秒"&&
           b.Parts.Length==1&&b.Parts[0] is {key:"global_buff_normal"} p&&
           p.blackboard.Length==6&&p.Effect=="rogue_3_dmg_penetrate[filter_tag]"&&p.S("tag")=="collapsal"&&
           p.N("def_penetrate")==.5m&&p.N("magic_resist_penetrate")==.5m&&p.N("sluggish")==.5m&&p.S("selector.profession")==all))
            text+=" 克雷松属坍缩体。猎人的洞察让干员攻击他时无视 50% 防御和法抗，仍要先解除无敌。";
        if(owned.Any(b=>b.Theme==3&&b.Name=="“永夜的窥视”"&&b.Id=="rogue_3_relic_fight_6"&&
           b.Text=="所有干员的攻击力+25%，攻击速度+25，但每秒流失25生命值"&&
           b.Parts.Length==3&&b.Parts.All(p=>p.S("selector.profession")==all)&&
           b.Parts.Any(p=>p.key=="char_attribute_mul"&&p.blackboard.Length==2&&p.N("atk")==.25m)&&
           b.Parts.Any(p=>p.key=="char_attribute_add"&&p.blackboard.Length==2&&p.N("attack_speed")==25)&&
           b.Parts.Any(p=>p.key=="global_buff_normal"&&p.blackboard.Length==3&&p.Effect=="rogue_3_losshp"&&p.N("value")==25)))
            text+=" 永夜的窥视每秒损失 25 生命，"+(sentinel?"持续 5 秒合计 125":"持续 10 秒合计 250")+"。先留治疗，实际余血看场上。";
        return text;
    }
    internal static Match? Rule(Benefit item){
        if(Card(item) is {} extra)return extra;
        if(item.Parts.Length==0)return null;
        if(Protocol(item) is {} squad)return squad;
        if(item.Theme==3&&item.Id=="rogue_3_relic_book_2"&&item.Name=="锈刃-锋芒发硎"&&
            item.Text=="所有【特种】干员的攻击力+40%，力度+2"&&item.Parts.Length==2&&
            item.Parts.All(p=>p.S("selector.profession")=="special"&&p.blackboard.Length==2)&&
            item.Parts.Any(p=>p.key=="char_attribute_mul"&&p.N("atk")==.40m)&&
            item.Parts.Any(p=>p.key=="char_attribute_add"&&p.N("base_force_level")==2))
            return new("特种","特种攻击力 +40%。力度 +2 要看推拉效果，不能直接折作伤害。","special",false);
        if(item.Theme==3&&item.Id.StartsWith("rogue_3_relic_book_",StringComparison.Ordinal)&&item.Parts.Length==1){
            if(!item.Text.StartsWith("场上每有一名",StringComparison.Ordinal))return null;
            var p=item.Parts[0];
            string job=p.S("selector.profession");
            if(item.Id=="rogue_3_relic_book_5"&&item.Dunes&&p.Effect==item.Id&&job=="")job="tank";
            int slot=Array.IndexOf(ActorSpec.Roles,job);
            if(slot<=0)return null;
            string label=ActorSpec.Titles[slot];
            if(!item.Text.StartsWith("场上每有一名"+label+"干员，",StringComparison.Ordinal))return null;
            if(item.Id=="rogue_3_relic_book_7"&&(item.Name!="断杖-和声"||job!="caster"||p.N("damage_scale_factor")!=.12m||
                p.N("damage_scale_base")!=1||p.N("max_value")!=1.96m))return null;
            return new(label,"按实部署供层。"+item.Text,job,false);
        }
        if(item.Theme==4&&item.Parts.Length==1){
            var d=item.Parts[0];
            if(item.Id=="rogue_4_relic_book_2"&&item.Name=="折戟-裂岩"&&d.key=="char_ability_new"&&
                d.blackboard.Length==4&&d.Effect=="rogue_3_relic_book_4"&&d.S("selector.profession")=="warrior"&&
                d.N("atk")==.08m&&d.N("max_valid_stack_cnt")==8&&
                item.Text=="场上每有一名近卫干员，所有我方单位的攻击力+8%（最多叠加8层）")
                return new("近卫","只按实部署的近卫供层。0 人无加成，1 人我方单位攻击 +8%，2 人 +16%，上限 8 层。","warrior",false);
            if(item.Id=="rogue_4_relic_book_3"&&item.Name=="断杖-波纹"&&d.key=="global_buff_normal"&&
                d.blackboard.Length==5&&d.Effect=="rogue_3_relic_book_7"&&d.S("selector.profession")=="caster"&&
                d.N("damage_scale_factor")==.12m&&d.N("damage_scale_base")==1&&d.N("max_value")==1.96m&&
                item.Text=="场上每有一名术师干员，所有敌人受到的法术伤害+12%（最多叠加8层）")
                return new("术师","只按实部署的术师供层。每人使敌人受到的法术伤害 +12%，上限 8 层。法伤来源不限术师。","caster",false);
        }
        if(item.Theme==4&&item.Id.StartsWith("rogue_4_relic_hand_",StringComparison.Ordinal)){
            var p=item.Parts[0];string keys=p.S("selector.sub_profession");
            if(keys==""||keys.Split('|').Any(string.IsNullOrWhiteSpace)||item.Parts.Any(t=>t.S("selector.sub_profession")!=keys))return null;
            if(item.Id=="rogue_4_relic_hand_6"&&(item.Name!="轰鸣之手"||keys!="aoesniper|phalanx|bombarder"||
                p.N("atk")!=.15m||p.N("max_stack_cnt")!=10||p.N("duration")!=5||item.Parts.Length!=1||
                p.key!="global_buff_normal"||p.blackboard.Length!=5||p.Effect!="rogue_2_atk_up_on_output_damage[stack]"||
                item.Text!="【炮手】【阵法术师】【投掷手】每对一个单位造成伤害就使自身攻击力+15%，最高+150%，5秒未造成伤害则使加成清空"))return null;
            if(item.Id=="rogue_4_relic_hand_3"&&(item.Name!="波纹之手"||keys!="splashcaster|chain|funnel"||
                item.Parts.Length!=2||item.Parts.Any(a=>a.key!="global_buff_normal")||p.blackboard.Length!=3||
                p.Effect!="hit_to_add_sp"||p.N("sp")!=2||item.Parts[1].Effect!="rogue_4_caster_hand[pair]"||
                item.Parts[1].blackboard.Length!=4||item.Parts[1].S("reliance_relics")!="rogue_4_relic_book_3"||
                item.Parts[1].N("attack_speed")!=20||
                item.Text!="【扩散术师】【链术师】【驭械术师】每对一个单位造成伤害就回复2点技力值，拥有断杖-波纹时，攻击速度+20"))return null;
            int cut=item.Text.LastIndexOf('】');
            if(cut<=0||cut>=item.Text.Length-1||!item.Text.StartsWith("【",StringComparison.Ordinal))return null;
            string names=item.Text[1..cut].Replace("】【","、");
            if(names.Split('、').Length!=keys.Split('|').Length)return null;
            return new(names,item.Text[(cut+1)..],keys,true);
        }
        return null;
    }
    internal static string ForBid(RelicShelf shelf,string name,bool alreadyHere){
        if(shelf.Scene.Theme is not (3 or 4))return "";
        var person=shelf.Find(name);
        var notes=new List<string>();
        foreach(var own in shelf.Held){
            var item=own.Item;
            if(item.Theme!=shelf.Scene.Theme||Rule(item) is not {} r)continue;
            var fit=r.Fit(person);
            if(item.Id=="rogue_4_relic_hand_5"&&name is "医疗阿米娅" or "近卫阿米娅"){
                notes.Add(item.Name+" · 当前形态不吃加成。进阶券的职业不会切换形态。");
                continue;
            }
            if(fit==true){
                if(IsBlade(item)){
                    notes.Add(item.Name+" · "+r.Effect+Risks(person));
                    continue;
                }
                string cost=alreadyHere?"已招，晋升不新增适配人数。":"先补队伍缺口。";
                notes.Add(item.Name+" · "+cost+(item.Id=="rogue_4_relic_hand_5"&&name=="阿米娅"?"仅按术师形态计算，请核对编队。":r.Branch?"分支适用。":"")+(r.Each>0?r.Layers(shelf,name,alreadyHere):r.Effect)+Spacing(shelf,item));
            }
            else if(fit==null)notes.Add(item.Name+" · 核对"+r.Who+"，暂不计收益。");
            else if(item.Id=="rogue_4_relic_hand_6"&&person.Job is "caster" or "sniper" or "warrior")
                notes.Add(item.Name+" · 仅"+r.Who+"，本分支不吃加成。");
        }
        return string.Join("　",notes.OrderBy(s=>s.Contains("不吃加成")||s.Contains("暂不计")).Take(2));
    }

    static bool Front(Benefit b)=>b.Theme is 3 or 4&&b.Name=="钝爪-爆发"&&
        b.Id==(b.Theme==3?"rogue_3_relic_legacy_103":"rogue_4_relic_legacy_98")&&
        b.Text=="所有【先锋】干员的初始技力+15"&&b.Parts.Length==1&&b.Parts[0] is {key:"global_buff_stack"} p&&
        p.Effect=="modify_sp[pioneer]"&&p.blackboard.Length==3&&p.N("sp")==15&&p.S("selector.profession")=="pioneer";
    static int Bonus(Benefit b){
        int i=b.Name switch{"古高卢银币"=>1,"高卢银行支票"=>2,"《第二经济改革法》"=>3,_=>0};
        int amount=6*i;
        return i>0&&b.Theme is 3 or 4&&b.Id=="rogue_"+b.Theme+"_relic_legacy_"+((b.Theme==3?137:127)+i)&&
            b.Text=="所有干员的初始技力+"+amount&&b.Parts.Length==1&&b.Parts[0] is {key:"global_buff_stack"} p&&
            p.Effect=="modify_sp[born]"&&p.N("sp")==amount&&p.blackboard.Length==3&&
            p.S("selector.profession")=="warrior|sniper|tank|medic|support|caster|special|pioneer"?amount:0;
    }
    // First bar only. Charge storage, talents, DP, time to deploy and SP recovery are separate questions.
    static string FirstBar(RelicShelf shelf,Growth g,int? pick,int? grade){
        if(g.Job!="pioneer"||shelf.Find(g.Name).Job!=g.Job)return "";
        if(g.Skills is not {Length:>0})return g.Name+" 没有可充能技能，不计首动。";
        if(grade is not (1 or 2))return g.Name+" 先核精英阶段和已解锁技能。";
        var other=shelf.Held.Where(x=>!Front(x.Item)&&
            (x.Item.Text.Contains("初始技力")||x.Item.Parts.Any(p=>p.Effect=="modify_sp[born]"||
             p.key=="char_skill_cost_mul"&&(p.S("selector.profession")==""||ActorSpec.Contains(p.S("selector.profession"),"pioneer"))))).ToArray();
        if(shelf.Missing.Length!=0||other.Length>1||other.Any(x=>Bonus(x.Item)==0||x.Stacks is not (null or 1)))
            return g.Name+" 的初始或技力消耗另有修正，先核叠加与取整。";
        int extra=other.Length==0?0:Bonus(other[0].Item);
        var output=new List<string>();
        for(int slot=1;slot<=g.Skills.Length;slot++){
            if(pick>0&&pick!=slot)continue;
            var m=g.Skills[slot-1];
            if(m==null||m.Type is not ("INCREASE_WITH_TIME" or "INCREASE_WHEN_ATTACK" or "INCREASE_WHEN_TAKEN_DAMAGE")||
               m.Phase<0||m.Phase>grade||m.Prices is not {Length:7 or 10})continue;
            string Example(int row){
                var p=m.Prices[row];
                if(p==null||p.Length<2||p[0]<0||p[1]<=0||p[1]>999||p[0]>p[1]||
                    decimal.Truncate(p[0])!=p[0]||decimal.Truncate(p[1])!=p[1])return "";
                int before=Math.Max(0,(int)(p[1]-p[0])-extra);
                return (row==6?"七级":"专三")+before+"→"+Math.Max(0,before-15);
            }
            string early=Example(6),maxed=m.Prices.Length==10&&grade==2?Example(9):"";
            if(early!="")output.Add("S"+slot+" "+early+(maxed!=""?"、"+maxed:""));
        }
        return output.Count==0?g.Name+" 先核技能和精英阶段，特殊或被动不算。":
            g.Name+(extra>0?"（已计初始 +"+extra+"）":"")+" 首次开技还缺 "+string.Join("，",output)+"。";
    }
    const string FirstRule="只比技能表与已录初始技力，按技力点算，未计天赋与模组。";
    internal static string FrontBid(RelicShelf shelf,Growth[] growth,string name,int? slot,int grade,bool already){
        if(shelf.Scene.Theme is not (3 or 4)||shelf.Find(name).Job!="pioneer"||
           shelf.Held.FirstOrDefault(x=>Front(x.Item)) is not {} boost)return "";
        if(boost.Stacks is not (null or 1))return "钝爪-爆发 · 先核层数。";
        var model=growth.FirstOrDefault(x=>x.Name==name);
        if(model==null)return "";
        string note=FirstBar(shelf,model,slot,grade);
        return note==""?"":"钝爪-爆发 · "+(already?"晋升按新技能试算，不重复领取。":"入队并上场才计。")+note+FirstRule;
    }
    // Only a fixed deployment limit and the unconditional defence component.
    // Never use the number recruited or selected as the number deployed.
    internal static (int Slots,int Hope,string Note)? FreeSpace(Benefit item){
        if(item.Theme is not (3 or 4)||item.Initial||item.Tool||item.Grant!=0)return null;
        bool ice=item.Theme==3;var parts=item.Parts;
        if(ice&&item.Id=="rogue_3_relic_legacy_22_c"&&item.Name=="红色蝴蝶结-γ"&&
            item.Text=="希望+4，可同时部署人数+1，非战斗节点进行的战斗可同时部署人数额外+2"&&
            parts.Length==3&&MarketMargin.Direct(item)==4&&
            parts.Any(p=>p.key=="level_char_limit_add"&&p.blackboard.Length==1&&p.N("value")==1)&&
            parts.Any(p=>p.key=="level_char_limit_add"&&p.blackboard.Length==2&&p.N("value")==2&&
                p.S("validator.roguelike_event_type")=="events"))
            return (1,4,"希望 +4，同时部署 +1。仅非战斗节点内的战斗再加 2，常规决战不算这 2 位。");
        bool camp=item.Name=="林间夜话-γ";
        if(!camp&&item.Name!="地形图-γ")return null;
        int id=(ice?16:15)+(camp?2:0),slots=camp?2:1,def=(ice?6:8)+(camp?2:0);
        if(item.Id!="rogue_"+item.Theme+"_relic_legacy_"+id+"_c"||parts.Length!=(ice?3:2)||
            item.Text!="可同时部署人数+"+slots+"，所有我方单位的防御力+"+def+"%"+
            (ice?"，场上每有一个我方单位防御力额外+0.5%":"")||
            !parts.Any(p=>p.key=="level_char_limit_add"&&p.blackboard.Length==1&&p.N("value")==slots)||
            !parts.Any(p=>p.key=="char_attribute_mul"&&p.blackboard.Length==1&&p.N("def")==def/100m)||
            ice&&!parts.Any(p=>p.key=="char_ability_new"&&p.blackboard.Length==2&&
                p.Effect=="rogue_3_defincreaseaura"&&p.N("def")==.005m))return null;
        return (slots,0,"同时部署 +"+slots+"，我方单位防御 +"+def+"%。"+
            (ice?"每有一名我方单位在场再加 0.5%，不按已招或编队人数算。":""));
    }
    // Secondary ordering only. A known trigger for a confirmed member can
    // outrank a confirmed mismatch, never override a cost or promise a purchase.
    static bool ClearEvidence(Line l,RelicShelf s){
        var o=l.Pick.Entry;
        return l.Grade==Band.Check&&!l.GoalReview&&!l.ProjectedGrowth&&!l.Synergy&&!l.Rescue&&
            o.Confirmed&&!o.RequiredForGoal&&o.Price!=null&&o.Candidate.Stacks==null&&
            o.Candidate.Owners is {Length:0}&&s.Missing.Length==0&&
            !l.Pick.Notices.Any(x=>x.Contains("原藏品会变动")||x.Contains("同类叠加"))&&
            l.Pick.Priority==TeamRelics.Tier.Check&&s.Item(o.Candidate.Item.Id)==o.Candidate.Item&&
            !s.Has(o.Candidate.Item);
    }
    static bool King(Benefit b){
        if(b.Id!="rogue_4_relic_fight_8"||b.Name!="国王的延伸"||
            b.Text!="目标生命为1时，所有干员每2秒额外回复1点技力和3%的生命值"||b.Parts.Length!=3)return false;
        var tag=b.Parts[0];var sp=b.Parts[1];var hp=b.Parts[2];
        bool All(BuffPart p)=>p.key=="char_ability_new"&&p.N("interval")==2&&
            p.S("selector.profession")=="warrior|sniper|tank|medic|support|caster|special|pioneer";
        return tag.key=="global_buff_normal"&&tag.Effect=="rogue_2_relic_mark[king_suit]"&&tag.blackboard.Length==1&&
            All(sp)&&sp.Effect=="rogue_2_block_cnt[life_point]"&&sp.blackboard.Length==5&&sp.N("sp")==1&&sp.N("block_cnt",-1)==0&&
            All(hp)&&hp.Effect=="rogue_4_recover_hp[life_point]"&&hp.blackboard.Length==4&&hp.N("hp_ratio")==.03m;
    }
    static bool WishGold(Benefit b)=>b.Id=="rogue_4_relic_explore_6"&&b.Name=="美愿时代的留恋"&&
        b.Text=="源石锭+10，刷新节点时更容易出现得偿所愿，在得偿所愿中会发挥奇妙的效果"&&
        b.Parts.Length==2&&b.Parts[0].key=="immediate_reward"&&b.Parts[0].S("id")=="rogue_4_gold"&&
        b.Parts[0].blackboard.Length==2&&b.Parts[0].N("count")==10&&
        b.Parts[1].key=="set_node_refresh_weight"&&b.Parts[1].S("node_type")=="wish"&&
        b.Parts[1].blackboard.Length==2&&b.Parts[1].N("weight")==100;
    static bool Graffiti(Benefit b)=>b.Id=="rogue_4_relic_explore_2"&&b.Name=="希望时代的涂鸦"&&
        b.Text=="希望+3，刷新节点时不再会出现紧急作战，在不期而遇中会发挥奇妙的效果"&&
        b.Parts.Length==2&&MarketMargin.Direct(b)==3&&b.Parts[1].key=="set_node_refresh_weight"&&
        b.Parts[1].S("node_type")=="battle_elite"&&b.Parts[1].blackboard.Length==2&&b.Parts[1].N("weight",-1)==0;
    internal static Line Opportunity(Line l,RelicShelf s,int? need){
        var o=l.Pick.Entry;var b=o.Candidate.Item;
        if(s.Scene.Theme!=4||b.Theme!=4||!ClearEvidence(l,s))return l;
        bool free=o.Price==0;
        Line Explain(string text,bool inspect=false,bool usable=false)=>l with{
            Grade=free&&usable?Band.T2:Band.Check,
            Inspect=inspect,
            Reason=text+(free?"":" "+l.Reason)};
        if(free&&Graffiti(b)){
            string part=need==null?"正缺希望再选":need<=3?"能补足这张券的希望缺口":"招募仍差 "+(need-3)+" 希望";
            return Explain("希望 +3，"+part+"。刷新不再出紧急，想刷紧急时别拿它。",true,need is >0 and <=3);
        }
        if(free&&WishGold(b)){
            var old=s.Scene.Coins;
            string money=old is >=0 and <=989?$"随身锭 {old} → {old+10}":"源石锭 +10";
            return Explain(money+"。刷新更易出得偿所愿，不能保证。加选项先看已招六星能用的分支之手，实际收益看出战。",true);
        }
        if(King(b)){
            var hp=s.Scene.Hearts;
            if(hp is not (>=1 and <=999)||s.Scene.Ceiling<hp)
                return Explain("先核对目标生命，护盾不计入。只有 1 点时才回技回生命。");
            if(hp!=1)return Explain("当前目标生命 "+hp+"，未满足 1 点。不要为触发冒险漏怪。");
            var active=s.Roster.Where(x=>x.Lineup&&!x.Away&&ActorSpec.Roles.Skip(1).Contains(s.Find(x.Name).Job)).ToArray();
            string who=active.Length==0?"先核编队":string.Join("、",active.Take(3).Select(x=>x.Name))+(active.Length>3?" 等":"");
            return Explain("目标生命 1，护盾另算。"+who+" · 在场干员每 2 秒额外回 1 技力、3% 生命。锁技看实际，目标生命回升后重算。",
                active.Length!=0,active.Length!=0);
        }
        if(b.Id=="rogue_4_relic_legacy_152"&&b.Name=="“小格兰法洛”"&&
            b.Text=="每次敌人进入保护目标点时，立刻对全场所有敌人造成5秒晕眩"&&
            b.Parts.Length==1&&b.Parts[0].key=="global_buff_normal"&&b.Parts[0].blackboard.Length==2&&
            b.Parts[0].Effect=="stun_on_reach_exit"&&b.Parts[0].N("stun")==5){
            bool camera=s.Held.Any(x=>x.Stacks==null&&x.Item.Id=="rogue_4_relic_legacy_140"&&
                x.Item.Name=="高闪相机"&&x.Item.Parts.Length==1&&x.Item.Parts[0].key=="enemy_attribute_add"&&
                x.Item.Parts[0].blackboard.Length==1&&x.Item.Parts[0].N("one_minus_status_resistance")==1.1m);
            return Explain("敌人进点后才晕全场，基础 5 秒，拦不住第一漏。"+
                (camera?"已持高闪相机，可延长一次性晕眩。":"")+"先核免疫和抵抗，别主动放漏。",camera);
        }
        return l;
    }
    internal static Line ForOffer(Line line,RelicShelf shelf,IReadOnlyDictionary<string,Growth>? models=null){
        var o=line.Pick.Entry;var item=o.Candidate.Item;
        if(shelf.Scene.Theme!=item.Theme||!o.Confirmed||o.Price==null||o.RequiredForGoal||
            shelf.Has(item)||line.Grade==Band.Blocked||line.GoalReview||
            line.Rescue)return line;
        if(item.Theme==6&&FieldTriggers.Compare(line,shelf,ClearEvidence(line,shelf)) is {} trigger)return trigger;
        if(Front(item)&&models!=null&&o.Candidate.Stacks is null or 1){
            var lines=shelf.Roster.Where(a=>a.Lineup&&!a.Away&&shelf.Find(a.Name).Job=="pioneer")
                .OrderByDescending(a=>shelf.Slot(a.Name)>0)
                .Select(a=>models.TryGetValue(a.Name,out var g)?FirstBar(shelf,g,shelf.Slot(a.Name),a.UpgradeRank):"")
                .Where(s=>s!="").ToArray();
            if(lines.Length>0)return line with{Reason=string.Join(" ",lines.Take(3))+
                (lines.Length>3?" 等 "+lines.Length+" 人。":"")+FirstRule+" "+line.Reason};
        }
        if(IsBlade(item)){
            var eligible=shelf.Roster.Where(a=>!a.Away&&a.Lineup&&shelf.Find(a.Name).Job=="warrior").ToArray();
            var crusher=eligible.Where(a=>shelf.Find(a.Name).Branch=="crusher").Select(a=>a.Name).ToArray();
            var rest=eligible.Select(a=>a.Name).Except(crusher).ToArray();
            string note=crusher.Length==0?"":string.Join("、",crusher)+" "+Risks(shelf.Find(crusher[0]));
            if(rest.Length>0)note+=string.Join("、",rest.Take(4))+" 另核减防后的承伤。";
            return note==""?line:line with{Reason=line.Reason+" "+note};
        }
        if(line.Grade==Band.Risk)return line;
        if(o.Candidate.Stacks is null&&FreeSpace(item) is {} space)
            return line with{Reason=space.Note+" "+line.Reason};
        if(item.Theme==3&&RelicEconomy.Read(item) is {Vision:>0} extra&&shelf.Scene.RecordedSignal!=null)
            return line with{Reason=RelicEconomy.Signal(shelf.Scene,extra.Vision)+" "+line.Reason};
        string speed=SpeedTrade(shelf,item,o.Price);
        if(speed!=""&&Torch(item))return line with{Reason=speed+" "+line.Reason};
        string shared=SharedTip(item);
        if(shared!="")return line with{Reason=shared+" "+line.Reason};
        if(Rule(item) is not {} rule)return line;
        var known=shelf.Roster.Where(a=>!a.Away).Select(a=>(actor:a,fit:rule.Fit(shelf.Find(a.Name)))).ToArray();
        var fit=known.Where(t=>t.fit==true).Select(t=>t.actor).ToArray();
        var field=fit.Where(t=>t.Lineup).ToArray();
        bool unclear=known.Length==0||known.Any(t=>t.fit==null);
        string people=string.Join("、",(field.Length>0?field:fit).Take(3).Select(x=>x.Name));
        string what=field.Length>0?"编队可用 · "+people:fit.Length>0?"已招 "+people+"，待核上阵":
            unclear?"名单未齐，先核"+rule.Who:"可用名单未见"+rule.Who+"，别为单件转队";
        string detail=what+"。"+(fit.Length>0?(rule.Each>0?rule.Layers(shelf):rule.Effect)+Spacing(shelf,item):o.Price==0?"先核人选。":"留资源等能补缺的选择。");
        if(field.Length>0&&ClearEvidence(line,shelf)&&
            item.Id is "rogue_4_relic_hand_6" or "rogue_4_relic_hand_3" or "rogue_4_relic_book_2" or "rogue_4_relic_book_3"){
            string caveat=item.Id switch{
                "rogue_4_relic_hand_6"=>"。首击别按满层，断伤超时后重新叠层。",
                "rogue_4_relic_hand_3"=>"。锁技期间能否回技要另核。",
                _=>"未部署和已撤退都不供层。"
            };
            if(o.Price==0)return line with{Inspect=true,Reason=detail+caveat+"先核触发，不算稳定收益。"};
            line=line with{Inspect=true};
            detail+=caveat;
        }
        if(item.Id=="rogue_4_relic_hand_5"&&known.Any(k=>k.actor.Name is "阿米娅" or "医疗阿米娅" or "近卫阿米娅"))
            detail+=" 阿米娅仅术师形态适用，按编队核对，不能按券种判断。";
        if(speed!="")detail+=" "+speed;
        else if(o.Price>0&&line.Pick.Remaining is int left)detail+=" 买后余 "+left+" 锭。";
        // Keep all existing cost, risk, and synergy gates ahead of descriptive matches.
        if(rule.Each==0&&Card(item)==null&&item.Id!="rogue_3_relic_book_2"&&line.Grade==Band.Check&&shelf.Missing.Length==0&&fit.Length==0&&!unclear&&
            line.Pick.Priority is TeamRelics.Tier.Bench or TeamRelics.Tier.Unmatched&&
            !line.Synergy&&!line.ProjectedGrowth)
            return line with{Grade=Band.T3,Reason=detail+" "+line.Reason};
        return line with{Reason=(line.Grade==Band.Check?detail+" "+line.Reason:line.Reason+" · "+detail)};
    }
}
