// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Linq;
using static Bento.Strategy.TeamRelics;
using static Bento.Strategy.RelicLadder;

namespace Bento.Strategy;

internal static class MarketContext19
{
    // Only a verified paid, class-wide modifier for medics whose ordinary
    // action heals. A healing duty alone does not establish how a skill works.
    internal static bool Healing(Teammate actor,Offer offer,Influence effect,decimal? net){
        var b=offer.Candidate.Item;
        if(offer.Price is not (>=1 and <=999)||offer.RequiredForGoal||offer.Candidate.Stacks!=null||
           offer.Candidate.Owners?.Length>0||net is not >=6||effect.Mode!=Channel.Direct||effect.Partial||
           effect.Terms.Length!=1||actor.Active!=true||(actor.Duties&Role.Heal)==0||
           actor.Person.Job!="medic"||actor.Person.Branch is not
             ("physician" or "ringhealer" or "healer" or "wandermedic" or "chainhealer")||
           b.Type!="收藏品"||!MarketMargin.Known(b)||b.Parts.Length!=1||b.Grant!=0)return false;
        var part=b.Parts[0];
        return part.key=="char_attribute_add"&&part.blackboard.Length==2&&part.S("selector.profession")=="medic"&&
            part.N("attack_speed")==effect.Amount(Stat.Speed)&&net<=part.N("attack_speed")&&
            b.Text=="所有【医疗】干员的攻击速度+"+Delta.Fmt(part.N("attack_speed"));
    }

    // Hope already being sufficient does not erase a second, verified effect.
    // Count the resource once, through the existing budget comparison.
    internal static bool VerifiedBuffer(RelicShelf s,Benefit b){
        var d=RelicEconomy.Read(b);
        if(d==null||d.Hope<=0||ShopChoice.LifeRisk(s,b))return false;
        return d.Shields>0||d.Cap>0&&RelicEconomy.Life(s.Scene.Hearts,s.Scene.Ceiling,d.Cap,0) is {Limit:<=999};
    }

    static string Tradeoff(RelicShelf shelf,Benefit b){
        if(b.Theme!=6||b.Type!="收藏品"||!MarketMargin.Known(b))return "";
        var p=b.Parts;
        if(b.Grant is >=9 and <=14&&p.Length==1&&p[0].key=="next_recruit_upgrade_char_buff"&&
           p[0].blackboard.Length==1&&p[0].S("char_buff")=="rogue_6_from_relic_"+b.Grant&&
           b.Text.StartsWith("下一个招募或进阶的干员",StringComparison.Ordinal))
            return b.Text+"。"+(b.Grant==13&&b.Text.Contains("自动开启")?"要手动留技就跳过。":"先核对下一位人选。")+"未确认归属前不算进现队。";
        if(p.Length!=3)return "";
        if(p[0].key=="global_buff_normal"&&p[0].blackboard.Length==3&&p[0].Effect=="rogue_6_enemy_prob_max_hp"&&
           p[0].N("prob")==.03m&&p[0].N("max_hp")==1&&
           p[1].key=="char_attribute_mul"&&p[1].blackboard.Length==1&&p[1].N("max_hp")==.3m&&
           p[2].key=="char_attribute_mul"&&p[2].blackboard.Length==1&&p[2].N("atk")==.3m&&
           b.Text=="我方单位的生命和攻击力+30%，敌人出现时有3%概率生命+100%")
            return "我方生命和攻击各加 30%，但敌人出现时有 3% 概率生命翻倍。关键敌人翻倍也能处理时再考虑。";
        if(p[0].key=="char_attribute_add"&&p[0].blackboard.Length==1&&p[0].N("cost") is 2 or 3&&
           p[1].key=="unlock_node"&&p[1].blackboard.Length==1&&p[1].S("node")=="story,story_hidden"&&
           p[2].key=="immediate_reward_on_collection_complete"&&p[2].blackboard.Length==3&&
           p[2].S("id")=="rogue_6_end_2_trigger_1"&&p[2].N("count")==1&&
           p[2].S("ids")=="rogue_6_relic_final_1,rogue_6_relic_final_2"){
            var ids=p[2].S("ids").Split(',');
            if(!ids.Contains(b.Id)||shelf.Item(ids.Single(x=>x!=b.Id)) is not {} other)return "";
            var cost=Delta.Fmt(p[0].N("cost"));
            if(b.Text!=$"我方单位部署费用+{cost}，让探索开启不同的方向，同时持有【{other.Name}】可以揭示源阶方的所在位置")return "";
            return $"若想找源阶方，先核对路线。部署费用 +{cost}。"+
                (shelf.Has(other)?$"已持有{other.Name}，两件集齐后再核对位置。":$"未见{other.Name}，单件不能揭示位置。");
        }
        return "";
    }

    // Conditions never enter the price, the model's options or the inventory.
    internal static string Conditions(RelicShelf shelf,Line[] rows,Line? primary,int money,int hold,int? hope,int hard){
        if(rows.Any(l=>l.Pick.Entry is not {Confirmed:true,RequiredForGoal:false,Price:>=1 and <=999,Candidate:{Stacks:null}}||
           l.Pick.Entry.Candidate.Owners?.Length>0||l.GoalReview||l.Rescue||l.Grade==Band.T0||
           shelf.Item(l.Pick.Entry.Candidate.Item.Id)!=l.Pick.Entry.Candidate.Item))return "";
        foreach(var line in rows.Where(l=>l!=primary).OrderBy(l=>l.Pick.Entry.Price)
                     .ThenBy(l=>l.Pick.Entry.Candidate.Item.Id,StringComparer.Ordinal)){
            var b=line.Pick.Entry.Candidate.Item;
            int price=line.Pick.Entry.Price!.Value,left=money-price;
            if(shelf.Has(b)||line.Grade==Band.Blocked||line.ProjectedGrowth||line.Promotion||line.Inspect||
               line.Pick.Remaining!=left||left<hold||ShopChoice.Loss(shelf,money,left)!=""||ShopChoice.LifeRisk(shelf,b))continue;
            if(primary==null&&line.Grade is Band.Check or Band.Risk&&Tradeoff(shelf,b) is {Length:>0} text)
                return $"先留钱。{b.Name}标价 {price} 锭。{text}";
            if(primary==null||line.Grade!=Band.T2||line.Pick.Priority!=Tier.Check||hope is not (>=0 and <=999)||
               hope-hard<4||price>=primary.Pick.Entry.Price||RelicEconomy.Read(b) is not
               {Hope:>0,Cap:>0,Gold:0,Hp:0,Slots:0,Deployment:0,Shields:0,Weight:0,Vision:0,Purify:0} gain||
               hope+gain.Hope>999)continue;
            return $"若更缺容错，可改看{b.Name}（{price} 锭，余 {left}），目标生命上限 +{gain.Cap}、希望 +{gain.Hope}。"+
                   (VerifiedBuffer(shelf,b)?"只比较单买。":"先核对当前生命和上限，不合购。");
        }
        return "";
    }
}
