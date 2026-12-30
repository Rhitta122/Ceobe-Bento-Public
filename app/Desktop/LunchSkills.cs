using BG=Tide.BossGuide;
using Bento.Strategy;

namespace Tide;

internal static partial class LunchCoach
{
    internal sealed record Condition(string note,string adjust);
    internal static readonly Lazy<Dictionary<string,Condition>> Conditions=new(()=>
    {
        var entries=Catalog.Read<Dictionary<string,Condition>>("data/advisor/conditions.json");
        // Correct just the wording of the existing entry. Keep the packaged
        // snapshot and the original role adjustment for this and every skill.
        if(entries.TryGetValue("skchr_phatm2_2",out var call))
            entries["skchr_phatm2_2"]=call with{note=SummonEnd};
        // The third skill changes its target cap at mastery I. The player
        // may be viewing either breakpoint. Keep the role adjustment intact.
        if(entries.TryGetValue("skchr_hsgma2_3",out var guard))
            entries["skchr_hsgma2_3"]=guard with{note=
                "未专精最多打 2 名，专精后最多打 3 名。主动关技后，替攻击范围内的友方干员承受致命伤害，11 秒后强制退场。先留人接线。"};
        return entries;
    });

    // A rotation question, not an extra vote for spending hope. Never use
    // the final lineup or an assumed skill level to rank a live offer.
    internal static string BreachPreview(Run r,Field f,Slate slate,Quote q)
    {
        const string who="斩业星熊";
        if(!Black||r.Done||f.TeamOnly||slate.Skipped.Length!=0||
            f.Target is {} target&&target.id!="ro6_b_7"||
            q.Name!=who||q.Verb!="进阶"||q.Grade!=2||!q.Own||q.Returning||!q.Fits||
            q.Note!=""||!q.Quoted||q.Price is not >0||!q.Result.Bid.Eligible||!q.Result.Bid.CanField||
            q.Result.Status is not (Actionability.Save or Actionability.Take)||
            q.Result.Left is not int left||left<Math.Clamp(Read(r).ReserveHope,0,999)||
            !f.Active.Contains(who)||BG.Rank(r,who)!=1||Pinned(r,f.Target,who)!=0)return "";
        return "若为三技进阶，先确认她能上场，攻击范围能覆盖队友。主动关技后可代承致命伤，11 秒后强制退场，提前安排换防。";
    }
    static void ApplyCondition(MoveInfo? move,ref Role stable,ref Role conditional)
    {
        if(move==null||!Conditions.Value.TryGetValue(move.key,out var row)||row.adjust==".")return;
        if(row.adjust=="~F"){
            if((stable&Role.Air)!=0)conditional|=Role.Air;
            stable&=~Role.Air;
            return;
        }
        bool remove=row.adjust.StartsWith('-');
        foreach(char tag in row.adjust){
            var role=tag switch{'A'=>Role.Area,'D'=>Role.Arts,'H'=>Role.Heal,'C'=>Role.Control,'R'=>Role.Reach,_=>Role.None};
            if(remove){stable&=~role;conditional&=~role;}
            else conditional|=role;
        }
    }

    static string KeyFor(Stage? target,string name)=>(target?.id??"_")+"/"+People.Value[name].key;
    internal static int Pinned(Run r,Stage? target,string name)
    {
        if(!People.Value.TryGetValue(name,out var p)||Read(r).Skills is not {} pins||
            !pins.TryGetValue(KeyFor(target,name),out int slot) || slot<=0 || slot>p.skills.Length)return 0;
        return p.skills[slot-1].phase<=BG.Rank(r,name)?slot:0;
    }
    internal static bool FixSkill(Run r,Stage? target,string name,int slot)
    {
        if(r.Done||!People.Value.TryGetValue(name,out var p)||!BG.Members(r).Contains(name)
            ||slot<0||slot>p.skills.Length||target?.id!=Target(r)?.id)return false;
        if(slot!=0&&p.skills[slot-1].phase>BG.Rank(r,name))return false;
        var store=Edit(r).Skills??=new();
        var key=KeyFor(target,name);
        if(slot==0)store.Remove(key);else store[key]=slot;
        return true;
    }
    internal static Member Equipped(Run r,Stage? target,string name,int level,TrialCrew? trial=null)
    {
        var m=Member(name,level);
        int slot=trial?.Slots.GetValueOrDefault(name,Pinned(r,target,name))??Pinned(r,target,name);
        var fixedMove=slot==0?null:m.Options.FirstOrDefault(s=>s.Slot==slot);
        return fixedMove==null?(trial==null?WoodEquip(target,m):m):m with {Options=new[]{fixedMove}};
    }
    internal static void PruneSkills(Run r,string name,int level)
    {
        if(Read(r).Skills is not {Count:>0} pins||!People.Value.TryGetValue(name,out var p))return;
        foreach(var pair in pins.Where(x=>x.Key.EndsWith("/"+p.key,StringComparison.Ordinal)).ToArray())
            if(pair.Value<=0 || pair.Value>p.skills.Length || p.skills[pair.Value-1].phase>level)
                pins.Remove(pair.Key);
    }
    internal static string CompareSkills(string name,int[] slots)
    {
        if(slots.Length<2||slots.Any(x=>x<=0))return "";
        string Use(int n)=> (name,n) switch{
            ("维什戴尔",1)=>"余震短晕",("维什戴尔",2)=>"多路快打",("维什戴尔",3)=>"等聚怪打大溅射",
            ("酒神",1)=>"攻回束缚，别指望截冲",("酒神",2)=>"猫落在可达地格改道",("酒神",3)=>"另核爆发与技力",
            ("圣聆初雪",1)=>"推开近敌",("圣聆初雪",2)=>"铺雪持续打地面",("圣聆初雪",3)=>"诱导聚怪接爆发",
            ("莫菲丝",1)=>"充能群伤",("莫菲丝",2)=>"多目标概率沉睡",("莫菲丝",3)=>"铺卡尔顿分伤",
            ("伊内丝",1)=>"按攻击回费",("伊内丝",2)=>"扩大范围隐匿回费",("伊内丝",3)=>"留哨再部署",
            ("夜莺",1)=>"加治疗量",("夜莺",2)=>"减轻间歇法伤",("夜莺",3)=>"接大范围法伤",
            ("纯烬艾雅法拉",1)=>"长线元素回复",("纯烬艾雅法拉",2)=>"提前铺元素屏障",("纯烬艾雅法拉",3)=>"全图救多路",
            ("斩业星熊",1)=>"长期受击反伤",("斩业星熊",2)=>"近身环盾回复",("斩业星熊",3)=>"短时承接致命伤",
            ("新约能天使",1)=>"优先对空",("新约能天使",2)=>"借友军攻速快速打空弹药",("新约能天使",3)=>"投递支援爆发",
            ("逻各斯",1)=>"持续清低血敌人",("逻各斯",2)=>"锁单体叠伤减速",("逻各斯",3)=>"多目标并处理弹道",
            ("玛恩纳",1)=>"兼顾防御",("玛恩纳",2)=>"对单二连击",("玛恩纳",3)=>"范围爆发",
            ("望",1)=>"放棋停顿补伤",("望",2)=>"利用棋子减速",("望",3)=>"在敌人脚下布棋",
            ("Mon3tr",1)=>"增加治疗跳数",("Mon3tr",2)=>"优先治疗重构体",("Mon3tr",3)=>"换位接线自疗",
            _=>""
        };
        if(slots.All(i=>Use(i)!=""))return "职责相同    "+string.Join("，",slots.Select(i=>i+" 技"+Use(i)))+"。";
        return "同样能补位    "+string.Join(" / ",slots)+" 技。再看站位与回转。";
    }
}
