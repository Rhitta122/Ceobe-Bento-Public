// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;

namespace Bento.Strategy;

// Minimal read-only projection. No artwork, drop pools or captured pixels.
public sealed class TopicInput
{
    public Dictionary<string,TopicRows>? details {get;set;}
    public static readonly string[] Chapters={"","", "", "萨米","萨卡兹","界园","黑流"};
    public Benefit[] Build()
    {
        var rows=new List<Benefit>();
        for(int theme=3;theme<=6;theme++)
        {
            string key="rogue_"+theme;
            if(details==null||!details.TryGetValue(key,out var set)||set.items==null||set.relics==null)
                throw new FormatException("缺少当前四主题。");
            foreach(var pair in set.items)
            {
                var i=pair.Value;
                if(i.type is not ("ACTIVE_TOOL" or "RELIC"))continue;
                if(i.id!=pair.Key||!i.id.StartsWith(key+"_",StringComparison.Ordinal)||
                    !set.relics.TryGetValue(i.id,out var relic)||relic.buffs==null||
                    !Allowed(i.name,66)||!Allowed(i.usage,1800))throw new FormatException("藏品与效果未对齐。");
                var kind=i.type=="ACTIVE_TOOL"?"支援道具":i.id.StartsWith(key+"_start_",StringComparison.Ordinal)?"初始项":
                    i.subType=="SECRET"?"区域限定":i.subType=="CURSE"?"负面项":"收藏品";
                var row=new Benefit(theme,i.id,i.name!,i.usage!.Trim(),kind,i.unlockCondDesc??"",relic.buffs);
                rows.Add(row);
            }
        }
        if(rows.GroupBy(i=>i.Id).Any(g=>g.Count()>1)||rows.GroupBy(i=>i.Theme+" "+i.Name).Any(g=>g.Count()>1))
            throw new FormatException("同主题条目存在歧义。");
        return rows.ToArray();
    }
    static bool Allowed(string? text,int cap)=>!string.IsNullOrWhiteSpace(text)&&text!.Length<=cap;
}
public sealed class TopicRows
{
    public Dictionary<string,TopicItem>? items {get;set;}
    public Dictionary<string,TopicBuff>? relics {get;set;}
}
public sealed class TopicItem
{
    public string? id {get;set;}
    public string? name {get;set;}
    public string? type {get;set;}
    public string? subType {get;set;}
    public string? usage {get;set;}
    public string? unlockCondDesc {get;set;}
}
public sealed class TopicBuff { public BuffPart[]? buffs {get;set;} }
public sealed class BuffPart
{
    public string key {get;set;}="";
    public BuffValue[] blackboard {get;set;}=Array.Empty<BuffValue>();
    internal bool Has(string name)=>blackboard.Any(a=>a.key.Trim()==name);
    internal decimal N(string name,decimal alt=0)=>blackboard.FirstOrDefault(a=>a.key.Trim()==name)?.value??alt;
    internal string S(string name)=>blackboard.FirstOrDefault(a=>a.key.Trim()==name)?.valueStr?.Trim().ToLowerInvariant()??"";
    internal string Effect=>S("key");
    internal bool IsPeople=>key.StartsWith("char_",StringComparison.Ordinal)||key.StartsWith("layer_char_",StringComparison.Ordinal);
    internal bool Targeted=>Job!=""||Has("selector.profession")||Has("selector.sub_profession")||Has("selector.buildable");
    internal bool IsEnemy=>key.StartsWith("enemy_",StringComparison.Ordinal)||Effect.StartsWith("enemy_",StringComparison.Ordinal)||
        Has("selector.enemy")||Has("selector.enemy_level_type")||S("selector.side")=="enemy";
    internal bool IsEquipment=>Has("selector.char")||S("selector.profession") is "trap" or "token" or "none"||
        key is "misc_insert_token_card" or "deck_card_buff";
    internal bool Flow=>key is "immediate_reward" or "immediate_cost" or "level_char_limit_add" or "level_init_cost_add" or
        "level_max_cost_add" or "zone_into_reward" or "battle_extra_recruit_ticket" or "zone_clear_reward" or
        "battle_extra_reward" or "shop_discount_item" or "shop_discount_rarity" or "up_reward" or
        "level_hidden_group_enable" or "level_hidden_group_disable" or "extra_gold_from_chest" or "unlock_node" or
        "map_gen_delta" or "battle_extra_relic" or "change_stage" or "level_cost_increase_time_mul" or "relic_layer_reward" or
        "layer_after_battle_data" or "layer_after_perfect_battle" or "layer_after_battle_node" or "layer_zone_end_battle" or
        "layer_pass_sky_battle" or "layer_relic_owned" or "layer_copper_owned" or "layer_select_choice" or
        "layer_portal_change_layer" or "layer_battle_get_candle" or "layer_pass_stage" or "layer_meet_node_types" or
        "player_level_rewards" or "secret_into_reward" or "secret_into_reward_once" or "battle_extra_drop" or
        "copper_draw_reward_lucky_level" or "node_into_reward" or "node_finish_all_reward" or "move_reward" or
        "gift_on_buy" or "gift_on_sacrifice" or "condition_node_into_reward" or "extra_gain_on_cost" or "battle_fail_protect" or
        "count_a_to_b" or "misc_shuffle_deck_cost" or "change_fragment_type_weight" or "set_node_refresh_weight" or
        "next_recruit_upgrade_char_buff" or "zone_into_buff" or "immediate_reward_on_collection_complete" or "push_message" or
        "zone_into_node_attach_buff" or "immediate_reward_on_vehicle_broken" or "vehicle_move_no_ap_cost" or "scrap_fill_up" or
        "layer_meet_node_types" or "drop_extra_pool" or "scrap_discard_reward" or "map_gen_delta" or "immediate_zone_clear" or
        "battle_extra_gold_per_layer" or "layer_node_in" or "relic_layer_reward" or "recruit_extra_prob" or "game_pass_count_item_to_bank" or
        "misc_random_insert_token_card" or "copper_gain_reward" or "spzone_battle_temp_char" or "secret_into_reward_once" or
        "shop_discount_rarity" or "unlock_system" or "portal_teleport" or "level_init_cost_add_by_layer" or "item_rand_multiply" or
        "battle_extra_exp_copper_draw" or "wrath_pacify" or "copper_pop_out_prob_base" or "memory_reward" or "gain_on_perfect" or
        "inspiration_extra_reward" or "add_node_refresh_count" or "alchemy_extra_reward" or "set_force_reroll_type" or "disaster_rate_up" or
        "level_life_point_modify_scale" or "layer_portal_change_layer" or "level_hidden_group_enable" or "zone_into_cost" or
        "expedition_extra_random_reward" or "battle_extra_relic" or "set_choice_dynamic_param" or "chaos_player_exp_up" or "add_totem_drop" or
        "force_path_gen" or "set_dynamic_param" or "level_max_cost_add";
    internal string Job=>Effect switch{
        "modify_sp[warrior]"=>"warrior","modify_sp[tank]"=>"tank","modify_sp_recover[medic]"=>"medic",
        "modify_sp_recover[caster]" or "damage_scale[caster]"=>"caster",_=>""
    };
}
public sealed class BuffValue
{
    public string key {get;set;}="";
    public decimal? value {get;set;}
    public string? valueStr {get;set;}
}
public sealed record Benefit(int Theme,string Id,string Name,string Text,string Type,string Unlock,BuffPart[] Parts)
{
    public bool Tool=>Type=="支援道具";
    public bool Initial=>Type=="初始项";
    public string Access=>Type+(Unlock==""?" · 未核实当前可获取性":" · 解锁条件 "+Unlock);
    // Blackflow receipts belong to specific operators. Recruitment or promotion
    // and the item's recipient must be confirmed independently of owning it.
    public int Grant=>Theme==6&&Id.StartsWith("rogue_6_relic_assign_",StringComparison.Ordinal)&&
        int.TryParse(Id.Substring("rogue_6_relic_assign_".Length),NumberStyles.None,CultureInfo.InvariantCulture,out int n)&&
        n is >=1 and <=15?n:0;
    public int MaxOwners=>Grant==15?2:Grant==0?0:1;
    public string RecipientJob=>Grant switch{
        1=>"pioneer",2=>"caster",3=>"warrior",4=>"tank",5=>"sniper",6=>"medic",7=>"special",8=>"support",_=>""
    };
    public bool Fits(ActorSpec player)=>RecipientJob==""||player.Job==RecipientJob;
    public bool OnlyFlow=>Grant==0&&!Tool&&(Name is "国王的铠甲" or "王命凡形" or "“国王的护戒”" or "“国王的水晶”" or "预言显像" or "预示之谜"||Parts.Length>0&&Parts.All(p=>p.Flow));
    public bool Career=>Parts.Any(p=>p.key is "recruit_cost" or "direct_upgrade");
    public bool Gear=>Parts.Any(p=>p.IsEquipment);
    public bool ExitZone=>Theme==5&&Id=="rogue_5_relic_richg_5"&&
        Parts.Any(p=>p.key=="level_max_cost_add"&&p.N("max_cost")==15&&p.N("max_cost_ceil")==15)&&
        Parts.Any(p=>p.Effect=="rogue_5_finaldefense[end_tile]"&&p.N("cost")==99&&
            p.N("damage_hitrate_physical")==-.35m&&p.N("damage_hitrate_magical")==-.35m);
    public bool Foe=>ExitZone||Parts.Any(p=>p.IsEnemy);
    public bool Dunes=>Name=="铁卫-垒沙"&&Theme is 3 or 5;
    public bool Actors=>Parts.Any(p=>p.Targeted&&!p.IsEquipment||p.IsPeople&&!p.IsEquipment);
    public bool Layered=>Parts.Any(p=>p.key.StartsWith("layer_char_",StringComparison.Ordinal));
    public string Scope=>Grant>0?(Grant==15?"已抽中的两名干员":Grant<9?"指定职业进阶一人":"下次招募或进阶一人"):Tool?"支援道具 · 需使用":Dunes?"在场重装触发 · 我方单位受益":
        ExitZone?"当前费用 ≥ 99 · 蓝点周围 12 格内的敌人":
        OnlyFlow?"路线 / 资源 / 席位":Career?"招募条件 · 以实际券面为准":
        Actors&&Foe?"我方与敌方":Foe?"敌方条件 · 间接影响":Actors?"干员 / 编队条件":
        Gear?"召唤物或装置":Initial?"初始效果":"请核对触发说明";
}
public sealed record ActorSpec(string Name,string Job="",string Branch="",string Tile="",int Stars=0,string[]? Charge=null)
{
    internal SkillSet? Uses {get;init;}
    public static readonly string[] Roles={"","pioneer","warrior","tank","sniper","caster","medic","support","special"};
    public static readonly string[] Titles={"职业待核","先锋","近卫","重装","狙击","术师","医疗","辅助","特种"};
    public static string Code(string title)
    {
        int i=Array.IndexOf(Titles,title);
        return i>0?Roles[i]:Roles.Contains(title.ToLowerInvariant())?title.ToLowerInvariant():"";
    }
    public string RoleName=>Titles[Math.Max(0,Array.IndexOf(Roles,Job))];
    public string Summary=>Name+" · "+RoleName;
    internal static bool Contains(string selector,string code)=>selector.Split('|',',').Contains(code,StringComparer.OrdinalIgnoreCase);
    // null means missing facts, never "not applicable".
    internal bool? Qualifies(BuffPart p)
    {
        string allowed=p.S(p.key=="recruit_cost"?"profession":"selector.profession");
        if(allowed=="")allowed=p.Job;
        if(allowed!=""&&!Roles.Skip(1).All(k=>Contains(allowed,k)))
        {
            if(Job=="")return null;
            if(!Contains(allowed,Job))return false;
        }
        string branch=p.S("selector.sub_profession");
        if(branch!="")
        {
            if(Branch=="")return null;
            if(!Contains(branch,Branch))return false;
        }
        string tile=p.S("selector.buildable");
        if(tile!="")
        {
            if(Tile is not ("melee" or "ranged"))return null;
            if(!Contains(tile,Tile))return false;
        }
        if(p.key=="recruit_cost"&&p.S("rarity")!="")
        {
            if(Stars==0)return null;
            if(!Contains(p.S("rarity"),"tier_"+Stars))return false;
        }
        return true;
    }
}
public sealed record Owned(Benefit Item,int? Stacks=null)
{
    public string[] Owners {get;init;}=Array.Empty<string>();
    public bool Assigned(string name)=>Owners.Contains(name,StringComparer.OrdinalIgnoreCase);
    public static bool Safe(string key,string[]? people)=>people!=null&&
        people.Length<=(key=="rogue_6_relic_assign_15"?2:key.StartsWith("rogue_6_relic_assign_",StringComparison.Ordinal)?1:0)&&
        people.All(s=>!string.IsNullOrWhiteSpace(s)&&s.Length<=48&&s==s.Trim()&&!s.Any(char.IsControl))&&
        people.Distinct(StringComparer.OrdinalIgnoreCase).Count()==people.Length;
}
public sealed record Situation(int Theme,int? Coins=null,ActorSpec[]? Team=null,int? Tanks=null,int? Fragments=null,
    bool Boss=false,bool Duel=false,bool Secret=false,bool? Inspired=null)
{
    internal int? RecordedSignal {get;init;}
    public int? InitialShields {get;init;}
    public int? Region {get;init;}
    public int? Hearts {get;init;}
    public int? Ceiling {get;init;}
    public int? Box {get;init;}
    public int? Skill {get;init;}
    internal int? KnownRank {get;init;}
    internal Owned[] TriggerBag {get;private init;}=Array.Empty<Owned>();
    public int? Lords {get;init;}
    public int? Kings {get;init;}
    public int? Chapters {get;init;}
    public StageFacts? At {get;init;}
    internal bool ResidenceBook {get;private init;}
    public Situation With(IEnumerable<Owned> items)
    {
        var projected=items.Where(x=>x.Item.Theme==Theme).ToArray();
        var b=projected.Select(x=>x.Item).GroupBy(x=>x.Id).Select(g=>g.First()).ToArray();
        int Marks(string token)=>b.Count(r=>r.Parts.Any(p=>p.Effect==token));
        return this with {
            TriggerBag=Theme==6?projected:Array.Empty<Owned>(),
            Lords=Marks("rogue_4_relic_mark[lordoffiends_suit]"),Kings=Marks("rogue_2_relic_mark[king_suit]"),
            ResidenceBook=Theme==4&&b.Any(x=>x.Id=="rogue_4_relic_book_4"&&x.Name=="锈刃-久居"&&
                x.Parts.Any(p=>p.Effect=="rogue_3_relic_book_10"&&p.N("move_speed")==-.05m)),
            Chapters=b.Count(r=>r.Type=="区域限定")
        };
    }
}
