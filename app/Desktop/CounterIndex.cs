// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    internal sealed record Tool(BG.Actor Actor,int Grade,Ability Skill,string Key);
    // One record per currently available skill at each relevant elite stage.
    // Cached by game data, never by a player's roster, target or preferences.
    internal static readonly Lazy<Tool[]> CounterPool=new(BuildCounterPool);
    static Tool[] BuildCounterPool()
    {
        var rows=new List<Tool>();
        foreach(var a in BG.Actors.Values){
            if(!People.Value.TryGetValue(a.name,out var source))continue;
            for(int level=Math.Min(1,BG.Top(a));level<=BG.Top(a);level++)
                foreach(var ability in Member(a.name,level).Options){
                    if(ability.Slot<=0||ability.Slot>source.skills.Length)continue;
                    var data=source.skills[ability.Slot-1];
                    if(data.phase<=level)rows.Add(new(a,level,ability,data.key));
                }
        }
        return rows.ToArray();
    }

    // The examples search the full current roster, including promotions.
    // Only stable answers to the missing post are eligible. Offer prices and
    // a player's actual unlocks are checked later, never inferred from here.
    internal static string[] Leads(Run r,Field f,Pursuit p)
    {
        if(!p.CanGuide||p.Gap==Role.None||f.Target?.name is "谋岁者" or "末狩"||
           Catalog.Sui&&r.Floor>8)return Array.Empty<string>();
        var own=BG.Members(r).Select(BG.Identity).ToHashSet();
        var open=p.Match.Posts.Where((_,i)=>p.Line.Hands[i]=="").Distinct().ToArray();
        var need=f.Fit.Needs.Where(n=>f.Plan.Strength[n.Role]<n.Count*2).ToArray();
        var options=CounterPool.Value.Where(z=>!z.Actor.loan&&z.Actor.stars>=3&&
             !own.Contains(BG.Identity(z.Actor.name))&&z.Skill.Coverage(p.Gap)==2)
            .Select(x=>(Card:x,
                Fit:open.Count(y=>x.Skill.Coverage(y)==2),
                Other:need.Where(d=>d.Role!=p.Gap).Sum(d=>d.Weight*d.Coverage(x.Skill)),
                Specific:Instruction(p,x.Key)!=""))
            .OrderByDescending(x=>x.Specific).ThenByDescending(x=>x.Fit)
            .ThenByDescending(x=>x.Other).ThenBy(x=>x.Card.Grade)
            .ThenByDescending(x=>x.Card.Actor.stars)
            .ThenBy(x=>x.Card.Actor.name,StringComparer.Ordinal).ThenBy(x=>x.Card.Skill.Slot)
            .Select(x=>x.Card).ToArray();
        var primary=options.FirstOrDefault();
        if(primary==null)return Array.Empty<string>();
        var rest=options.Where(x=>BG.Identity(x.Actor.name)!=BG.Identity(primary.Actor.name)).ToArray();
        var alternate=rest.FirstOrDefault(x=>x.Grade<=1&&x.Actor.stars<=4)??
            rest.FirstOrDefault(x=>x.Grade<=1)??rest.FirstOrDefault();
        string Describe(Tool z)=>z.Actor.name+" "+Phase(z.Grade)+(p.Gap==Role.Reveal?"天赋":" "+z.Skill.Slot+"技");
        return alternate==null?new[]{Describe(primary)}:new[]{Describe(primary),Describe(alternate)};
    }

    // A case to check, not an automatic promotion or a claim about win rates.
    // Match by skill ID so a new form, similarly named actor or locked skill
    // cannot inherit the tip. Check the precise branch before suggesting it.
    internal static string Instruction(Pursuit p,string id)
    {
        if(!p.Certain||!p.Comparing)return "";
        return (p.Stage,id) switch{
            ("ro6_b_4" or "ro6_b_4_b","skchr_hsgma2_2")=>
                "分摊痛吼后用盾牌清身边猎犬。进我执后不能指望队友直接治疗。",
            ("ro6_b_5" or "ro6_b_5_b" or "ro6_b_6","skchr_agoat2_3")=>
                "全场治疗留给分路掉血或转阶段。开技外还要有人接续。",
            ("ro6_b_5_b" or "ro6_b_6" or "ro3_b_6_b","skchr_angel2_1")=>
                "开技优先打空中单位，核实弹药与自身失血。不能代替另一路常驻火力。",
            ("ro6_b_7" or "ro3_b_5","skchr_aphris_2")=>
                "用直线光束覆盖后半程。先看友军会不会把光束折向别处。",
            ("ro5_b_4_b" or "ro5_b_9_d" or "ro5_b_9_e","skchr_mantra_3")=>
                "秘使进射程后开技破隐，另留人接第一击。技能外不算常驻反隐。",
            ("ro5_b_5" or "ro5_b_5_b" or "ro4_b_7" or "ro4_b_8","skchr_closur_2")=>
                "重新铺场前开技。在战术点范围内下人可返费，先备足落地费用。",
            ("ro5_b_10" or "ro5_b_10_b","skchr_dminon_2")=>
                "先清身形再让二技能覆盖朔壳，给队友防闪避。不能解除本体不可选中。",
            ("ro5_b_10" or "ro5_b_10_b","skchr_lemuen_2")=>
                "先等朔壳被通缉。无视闪避只算瞄准狙击，普通射击不算。",
            ("ro4_b_5" or "ro4_b_5_b" or "ro4_b_5_c" or "ro4_b_5_d","skchr_agoat2_3")=>
                "双王拉开后再用全场治疗稳两路，收招前安排接续。",
            ("ro4_b_6","skchr_hsgma2_2")=>
                "贴身承伤后用盾牌处理靠近的敌人。保留接替位，别把我执当永久免死。",
            ("ro4_b_7" or "ro4_b_8","skchr_oxi_3")=>
                "开技前先看方向和接线位，引导簇火时停止普攻。换场后重核能否上阵。",
            ("ro3_b_5" or "ro3_b_5_b","skchr_sbell2_3")=>
                "初雪三技能能在自身附近诱导，先看通路和技能时机，再决定是否另抓酒神。",
            _=>""
        };
    }
    internal static string TechCard(Run r,Field view,Pursuit p,string? candidate=null,int grade=-1,int? selected=null)
    {
        if(!p.CanGuide||!p.Certain||view.TeamOnly||!p.Comparing||
            Catalog.Sui&&(r.Floor>8||view.Target?.name is "谋岁者" or "末狩"))return "";
        var members=BG.Members(r);
        var picks=new List<(int sort,string text)>();
        foreach(var o in CounterPool.Value){
            var name=o.Actor.name;
            if(candidate!=null&&name!=candidate||o.Actor.loan)continue;
            string detail=Instruction(p,o.Key);
            if(detail=="")continue;
            bool owned=members.Contains(name);
            if(owned&&(!view.Active.Contains(name)||p.Excluded.Contains(BG.Identity(name))))continue;
            if(candidate==null&&!owned&&p.Gap==Role.None)continue;
            int slot=o.Skill.Slot;
            int required=People.Value[name].skills[slot-1].phase;
            int actual=candidate!=null?grade:owned?BG.Rank(r,name):o.Grade;
            if(candidate!=null&&actual<required||actual<0||o.Grade!=Math.Max(1,required))continue;
            int pin=owned?Pinned(r,view.Target,name):0;
            bool usingIt=candidate!=null?selected==slot:owned&&view.Plan.Skills.TryGetValue(BG.Identity(name),out var chosen)&&chosen.Slot==slot;
            bool matches=o.Skill.Coverage(p.Gap)>0||p.Gap==Role.None;
            if(candidate==null&&!owned&&!matches)continue;
            string lead=candidate!=null?(usingIt?"对策":"另选"):
                !owned?(required==2?"精二备选":"遇券留意"):
                actual<required?"进阶后再看":pin>0&&pin!=slot?"已锁别技":usingIt?"本局已选":"已招可核";
            string text=lead+"   "+name+(required>0?" "+Phase(required):"")+" "+slot+"技   ·   "+detail;
            picks.Add(((usingIt?0:owned?2:5)+(matches?0:1),text));
        }
        return picks.OrderBy(o=>o.sort).ThenBy(o=>o.text,StringComparer.Ordinal).Select(o=>o.text).FirstOrDefault()??"";
    }
}
