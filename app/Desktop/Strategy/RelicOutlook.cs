// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Linq;
using System.Collections.Generic;
using static Bento.Strategy.RelicLadder;
using static Bento.Strategy.TeamRelics;
namespace Bento.Strategy;

// Current step, not an automatic claim that an encounter, inventory change or payment happened.
public sealed record RouteNeed(string Name,string Branch,string Step,string Delay);
public sealed record RelicOutlook(int Theme,int Floor,RouteNeed[] Needs,int? Elites=null,bool FinalFocus=false)
{
    internal int Keep {get;init;}
    internal int LifeNeeded {get;init;}
    internal int? RecordedLevel {get;init;}
    public static RelicOutlook Empty(int theme)=>new(theme,0,Array.Empty<RouteNeed>());
}

internal static class ExpeditionAdvice
{
    // Fitted on paired hypothetical preferences; the discounted value is never a stat.
    internal static decimal Forecast(int n,decimal per,bool final)
        =>n*per*(final?0.7m:0.5m);
    static string N(decimal n)=>Delta.Fmt(n);
    static string Describe(string x)=>x.Trim('“','”');
    static bool HasUnknownChange(Pick p)=>p.Notices.Any(x=>x.Contains("原藏品会变动")||x.Contains("同类叠加"));
    static Line Note(Line row,string text)=>row with{Reason=text+" · "+row.Reason};
    static Line AssessGrowth(Line row,RelicShelf shelf,RelicOutlook plan)
    {
        var i=row.Pick.Entry.Candidate.Item;
        var parts=i.Parts;
        if(i.Theme is not (3 or 4)||parts.Length!=2||parts[0].key!="layer_after_battle_node"||
            parts[0].S("node")!="battle_elite"||parts[0].S("src")!=i.Id||
            parts[0].N("max")!=15||parts[0].N("init",-1)!=0||parts[1].Targeted||
            parts[1].blackboard.Length!=1||row.Pick.Entry.Candidate.Stacks.HasValue)return row;
        bool speed=parts[1].key=="layer_char_attribute_add"&&parts[1].N("attack_speed")==5;
        bool hp=parts[1].key=="layer_char_attribute_mul"&&parts[1].N("max_hp") is 0.03m or 0.05m;
        if(!speed&&!hp)return row;
        decimal per=speed?5:parts[1].N("max_hp")*100;
        string unit=speed?"攻速":"干员生命上限",suffix=speed?"":"%";
        string step="每过一场紧急，"+unit+" +"+N(per)+suffix+"，首场不生效";
        if(plan.Elites==null)return row with{Reason=step+"。可填关键战前预计通过的紧急数"};
        int n=plan.Elites.Value;
        if(n==0)return row with{Grade=Band.T3,Reason="计划中关键战前没有紧急，届时不会新增层数"};
        string projection="假设先过 "+n+" 场紧急，关键战"+unit+" +"+N(n*per)+suffix+"。首场无加成";
        if(shelf.Scene.Hearts is null or <=1||shelf.Scene.Team is not {Length:>0})
            return row with{Grade=Band.Check,Reason=projection+"。先核对编队与余命，不追投"};
        if(HasUnknownChange(row.Pick))return Note(row,projection);
        var focus=speed?Damage:Defence;
        bool useful=shelf.Roster.Any(x=>x.Lineup&&!x.Away&&(x.Work&focus)!=0);
        if(!useful)return row with{Grade=Band.Check,Reason=projection+"。先确认承担相应职责的干员"};
        decimal value=Forecast(n,per,plan.FinalFocus);
        decimal scale=speed?6m:7.75m;
        // Cap at T2: a plan is not a confirmed combat effect.
        return row with{Grade=Band.T2,Order=value/scale,ProjectedGrowth=true,
            Reason=projection+"。"+(plan.FinalFocus?"偏重决战":"全程均衡")+"，同价取舍参考约等于常驻 +"+N(value)+suffix+"（非面板）"};
    }

    static Line Survival(Line row,RelicShelf s)
    {
        var item=row.Pick.Entry.Candidate.Item;
        var prefix="rogue_"+item.Theme+"_";
        if(item.Name=="立体艺术装置"&&item.Theme is 3 or 4 or 5){
            int capBonus=item.Theme==5?2:0;
            int heal=item.Theme==5?5:7;
            int Count(string kind,string name,int amount)=>item.Parts.Count(p=>p.key==kind&&p.blackboard.Length==2&&
                p.S("id")==prefix+name&&p.N("count")==amount);
            if(item.Parts.Length!=(capBonus==0?2:3)||Count("immediate_reward","hp",heal)!=1||
                Count("battle_extra_reward","hp",1)!=1||capBonus!=0&&Count("immediate_reward","hpmax",capBonus)!=1)return row;
            if(s.Scene.Hearts is not int hp||s.Scene.Ceiling is not int max||hp<=0||hp>max||max>999)
                return row with{Grade=Band.Check,Reason="核对目标生命和上限，战后回复不能救下当前一战"};
            if(RelicEconomy.Life(hp,max,capBonus,heal) is not {} next)return row;
            int add=next.Current-hp;
            string line=$"目标生命 {hp}/{max} → {next.Current}/{next.Limit}"+
                (capBonus>0?"，上限和当前各 +2":"")+$"，即时回复 {next.Restored}。每战后另回 1，未提前计入";
            if(s.Held.Any(v=>v.Item.Text.Contains("目标生命")||v.Item.Text.Contains("满生命")))
                return row with{Grade=Band.Check,Reason=line+"。先核对持有物的生命条件"};
            return row with{Grade=hp==1&&add>0?Band.T1:Band.T2,Reason=line};
        }
        if(item.Name=="湖中神盾"&&item.Parts.Length==2&&item.Parts[0].key=="immediate_reward"&&
           item.Parts[0].S("id")==prefix+"shield"&&item.Parts[0].N("count")==1&&
           item.Parts[1].Effect=="rogue_3_increasemaxhpwhenhavingshield"&&item.Parts[1].N("max_hp")==0.6m)
            return row with{Grade=Band.T2,Reason="先得 1 点关卡护盾。开战仍有护盾才加 60% 干员生命上限，不能抵扣结局交血"};
        return row;
    }
    static Line Money(Line row,RelicShelf s)
    {
        var p=row.Pick;
        if(s.Scene.Coins is not int before||p.Remaining is not int after||before==after)return row;
        var notes=new List<string>();
        RelicEconomy.GoldBands(s.Held,before,after,notes);
        if(notes.Count==0)return row;
        string bands=string.Join("；",notes);
        if(p.Entry.Price is >0 and var cost&&RelicEconomy.RevealGold(p.Entry.Candidate.Item) is >0 and var reward&&
           after==before-cost+reward){
            bands="按到账后余额试算，"+bands;
            if(after<before)return row with{Grade=Band.Check,Reason=bands+"。"};
        }
        if(after<before)return row with{Grade=Band.Check,Reason=bands+"。核对付款后净收益"};
        var g=RelicEconomy.Read(p.Entry.Candidate.Item);
        if(g==null||g.Gold<=0||after-before!=g.Gold-(p.Entry.Price??0))return Note(row,bands);
        bool Improved(NameTag actor){
            var who=s.Find(actor.Name);
            var basis=s.Scene with{Skill=s.Slot(actor.Name)};
            var next=basis.With(s.Held.Append(p.Entry.Candidate)) with{Coins=after};
            var old=RelicMath.Apply(s.Held,who,basis);
            var paid=RelicMath.Apply(s.Held,who,next);
            if(!RelicMath.Combine(Stat.Speed,old)||!RelicMath.Combine(Stat.Speed,paid))return false;
            var sheet=s.Cache.Saved(actor.Name)?.Body;
            if(sheet!=null&&(!sheet.Safe||sheet.Slot!=0&&sheet.Slot!=basis.Skill))return false;
            if(RelicMargin.Pending(old)||RelicMargin.Pending(paid))return false;
            decimal speed=sheet?.Speed??100;
            decimal Rate(Influence[] effects)=>Math.Clamp(speed+effects.Sum(x=>x.Amount(Stat.Speed)),20m,600m);
            return Rate(paid)>Rate(old);
        }
        bool active=s.Scene.Team is {Length:>0}&&s.Roster.Any(r=>r.Lineup&&!r.Away&&(r.Work&Damage)!=0&&
            (s.Cache.Main.Contains(r.Name)||(r.Work&s.Need&Damage)!=0)&&Improved(r));
        bool safe=g.Cap+g.Hp+g.Slots+g.Deployment+g.Shields+g.Vision+g.Purify+g.Weight==0&&
            !s.Held.Any(h=>h.Item.Text.Contains("源石锭")&&!h.Item.Text.Contains("攻击速度"))&&
            !p.Notices.Any(x=>x.Contains("同类叠加"));
        bool plain=s.Held.All(h=>h.Item.Parts.All(b=>b.key=="layer_char_attribute_add"&&
            b.S("stack_by_res")=="rogue_"+h.Item.Theme+"_gold"&&b.N("stack_by_res_cnt")==5&&b.N("attack_speed")>0));
        string gain="净得 "+(after-before)+" 锭"+(g.Hope>0?"、希望 +"+g.Hope:"");
        if(!s.Roster.Any(r=>r.Lineup&&!r.Away&&s.Cache.Saved(r.Name)?.Body?.Speed!=null))
            gain+="（按基础攻速 100 试算）";
        return row with{Grade=active&&safe&&plain&&notes.Count==1?Band.T1:row.Grade,
            Reason=gain+"。"+bands+"。花到档位以下会回落"+(safe&&plain&&notes.Count==1?"":"，叠加或其他条件待核")};
    }

    // A hand and its book must be found in the same theme. Character matching uses
    // the branch selector, never the broader profession. No triggering event is assumed.
    static Line Combo(Line row,RelicShelf shelf)
    {
        var item=row.Pick.Entry.Candidate.Item;
        if(item.Theme is not (4 or 6))return row;
        foreach(var held in shelf.Held){
            Benefit hand,book;
            bool IsHand(Benefit i)=>i.Id.StartsWith("rogue_"+i.Theme+"_relic_hand_",StringComparison.Ordinal);
            if(IsHand(item)){hand=item;book=held.Item;}
            else if(IsHand(held.Item)){hand=held.Item;book=item;}
            else continue;
            if(!book.Id.StartsWith("rogue_"+item.Theme+"_relic_book_",StringComparison.Ordinal)||
                !hand.Text.Contains("拥有"+book.Name+"时"))continue;
            var branches=hand.Parts.SelectMany(b=>b.S("selector.sub_profession").Split('|'))
                .Where(x=>x!="").Distinct().ToArray();
            if(branches.Length==0)continue;
            var text=hand.Name+" ＋ "+book.Name;
            var matches=shelf.Roster.Where(r=>r.Lineup&&!r.Away&&branches.Contains(shelf.Find(r.Name).Branch)).ToArray();
            if(matches.Length==0)return Note(row,text+"，未确认对应分支出战");
            string bonus=hand.Text.Split("拥有"+book.Name+"时",StringSplitOptions.None).Last().TrimStart('，',',');
            string line=text+" · "+string.Join("、",matches.Take(3).Select(r=>r.Name))+" · "+bonus+"（按触发条件）";
            if(hand.Id=="rogue_4_relic_hand_4")line+="。连续在场满 180 秒才比单件多一层。";
            var outRow=Note(row,line);
            if(row.Grade==Band.Check&&!HasUnknownChange(row.Pick)&&shelf.Held.Length==1){
                bool reliable=hand.Id switch{
                    "rogue_4_relic_hand_3"=>matches.Any(m=>(m.Work&Damage)!=0),
                    "rogue_4_relic_hand_1"=>matches.Any(m=>Conditional.Natural(shelf.Find(m.Name),shelf.Slot(m.Name))==true),
                    _=>false
                };
                if(reliable)return row with{Grade=Band.T2,Synergy=true,Reason=line+"。仅按配套词条，未估算其他收益"};
            }
            if(hand.Id=="rogue_6_relic_hand_1"&&shelf.Scene.Team?.Length==1)
                return Note(row,"仅自己出战，不能把给其他干员的技力算给自己");
            return outRow with{Synergy=true};
        }
        if(item.Name=="赐福新生"&&FieldTriggers.BarrierPair(row.Pick.Entry.Candidate,shelf) is {Length:>0} first)
            return Note(row,first);
        return row;
    }
    // Only explain a conditional benefit. Keep grades, balances and eligible picks unchanged.
    static Line ForestChoice(Line row,RelicShelf shelf,RelicOutlook plan)
    {
        var offer=row.Pick.Entry;
        var item=offer.Candidate.Item;
        if(plan.Theme!=6||item.Theme!=6||row.Grade!=Band.Check||!offer.Confirmed||offer.RequiredForGoal||
            offer.Price is not int cost||cost<0||shelf.Has(item)||shelf.Item(item.Id)!=item||
            offer.Candidate.Stacks.HasValue||HasUnknownChange(row.Pick)||row.GoalReview)return row;
        var parts=item.Parts;
        if(parts.Length==0)return row;
        var part=parts[0];
        if(item.Id=="rogue_6_relic_legacy_93"&&item.Name=="失落之钥"&&parts.Length==2&&
            part.key=="up_reward"&&part.blackboard.Length==3&&part.S("id")=="rogue_6_exp"&&
            part.N("up")==.3m&&part.S("mask")=="battle"&&parts[1].key=="player_level_rewards"&&
            parts[1].blackboard.Length==3&&parts[1].N("level")==10&&parts[1].N("count")==50&&
            parts[1].S("id")=="rogue_6_gold"){
            string tip=plan.RecordedLevel switch{
                10=>"按记录已到 10 级。满级后取得也有补发 50 锭的战例，先核实到账和下一处用途。",
                >=1 and <10=>"战斗指挥经验 +30%。若能升到 10 级再看 50 锭，先核对还要打几场。",
                _=>"先核指挥等级。未满级可加 30% 战斗经验，10 级的 50 锭要看实际到账。"
            };
            if(cost>0&&shelf.Scene.Coins is int coins&&coins>=cost&&row.Pick.Remaining==coins-cost){
                int left=coins-cost;
                tip+=$"先付 {cost} 锭，余 {left}。";
                if(plan.RecordedLevel==10)tip+=$"若实收 50 锭才有 {(long)left+50}。";
            }
            return row with{Reason=tip+"未到账不计入可用余额。"};
        }
        if(parts.Length!=1)return row;
        if(item.Id=="rogue_6_relic_legacy_123"&&item.Name=="Blaze的电锯"&&part.key=="global_buff_normal"&&
            part.blackboard.Length==4&&part.Effect=="rogue_6_damage_scale_by_distance"&&
            part.N("damage_scale")==1&&part.N("min_dist",-1)==0&&part.N("max_dist")==4)
            return row with{Reason="主力能贴近敌人持续输出时再优先看电锯。按伤害来源与敌人的距离算，远处输出不能按最高增伤 100% 估。"};
        if(item.Id=="rogue_6_relic_legacy_52"&&item.Name=="几丁质刺刃"&&part.key=="char_random_target_attribute"&&
            part.blackboard.Length==5&&part.N("cnt")==1&&part.N("multiplier@atk")==1&&part.N("multiplier@max_hp")==1&&
            part.S("effect")=="relic_1_m17_buff_01_start"&&part.S("selector.profession")=="warrior|sniper|tank|medic|support|caster|special|pioneer")
            return row with{Reason="开战时随机一名干员攻击、生命各 +100%。多人能接战时再看，不能指望必给核心或靠它补固定生存缺口。"};
        return row;
    }

    internal static Line Apply(Line row,RelicShelf shelf,RelicOutlook plan)
    {
        if(row.Grade==Band.Blocked||shelf.Missing.Length!=0)return row;
        var i=row.Pick.Entry.Candidate.Item;
        var goals=plan.Needs.Where(g=>g.Name==Describe(i.Name)).ToArray();
        string goal=string.Join("；",goals.Select(g=>g.Branch+" · "+g.Step+(g.Delay==""?"，需手动确认":"，"+g.Delay)));
        if(row.Grade==Band.Risk){
            if(i.Name=="液体化肥"&&FieldTriggers.BarrierPair(row.Pick.Entry.Candidate,shelf) is {Length:>0} cost)
                row=Note(row,cost);
            return goal==""?row:Note(row,goal);
        }
        if(row.Grade==Band.T0){
            if(row.Pick.Priority==Tier.Goal&&goals.Length>0&&goals.All(g=>g.Delay!=""))
                return row with{Grade=Band.Check,Reason="手动前置与当前进度冲突，先核对。"+goal};
            return goal==""?row:Note(row,goal);
        }
        if(goal!=""){
            bool now=goals.Any(g=>g.Delay=="");
            return row with{Grade=Band.Check,GoalReview=now,Reason=goal+"。仅提示，不记为已取得"};
        }
        if(plan.Keep>0&&row.Pick.Entry.Price>0&&row.Pick.Remaining<plan.Keep&&row.Pick.Remaining<shelf.Scene.Coins)
            return row with{Grade=Band.Check,Reason="购后不足 "+plan.Keep+" 锭，先核对结局的原价开支和折扣"};
        if(row.Pick.Entry.Price>0&&row.Pick.Remaining<shelf.Scene.Coins){
            var money=Money(row,shelf);
            if(money!=row)return money;
        }
        if(!HasUnknownChange(row.Pick)){
            row=AssessGrowth(row,shelf,plan);
            row=Survival(row,shelf);
        }
        if(row.Pick.Remaining>shelf.Scene.Coins)row=Money(row,shelf);
        row=Combo(row,shelf);
        row=ForestChoice(row,shelf,plan);
        var g=RelicEconomy.Read(i);
        if(plan.Keep>0&&shelf.Scene.Coins<plan.Keep&&row.Pick.Remaining>=plan.Keep&&g?.Gold>0&&
            row.Grade is Band.T1 or Band.T2)
            row=Note(row with{Grade=Band.T1},"正好能备齐结局需要的 "+plan.Keep+" 锭");
        if(plan.LifeNeeded>0&&shelf.Scene.Hearts is int hp&&hp>0&&hp<plan.LifeNeeded&&
           shelf.Scene.Ceiling is int max&&max>=hp&&row.Grade is Band.T1 or Band.T2){
            bool art=i.Name=="立体艺术装置"&&i.Id=="rogue_5_relic_legacy_129";
            int add=art?5:g?.Hp??0,cap=art?2:g?.Cap??0;
            if(RelicEconomy.Life(hp,max,cap,add) is {} healed&&healed.Current>=plan.LifeNeeded)
                row=Note(row with{Grade=Band.T1},"取得后够付长盒的 5 点生命并存活，护盾不抵扣");
        }
        bool rescue=row.Grade==Band.T1&&shelf.Scene.Hearts==1&&(g?.Hp>0||g?.Cap>0||i.Name=="立体艺术装置");
        return row with{Rescue=rescue};
    }
}
