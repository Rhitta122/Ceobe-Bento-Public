using Bento.Strategy;
using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;
namespace Tide;

public sealed partial class Shell
{
    UIElement LunchBattle(bool game,Meal.Field full,Meal.Field v)
    {
        var waveHost=new Grid();
        var target=v.Target;
        var draft=Meal.Preview(run);
        var label=Meal.GoalCaption(run,target);
        string note=target==null?"点右上角选一关，或回地图设置目标结局。":
            "根据本局记录预排。变体、部署位、敌方阶段与当前词条以现场为准。";
        var left=V(LunchHeading("FIELD    /    "+(target?.id??Catalog.Theme),label,note));
        if(Meal.StatusHint(run,v) is {Length:>0} rosterWarning)
            left.Children.Add(WrapText(rosterWarning,13,Skin.Second,M(0,2,0,6)));
        bool partial=lunchTrial!=null;
        var right=V(LunchHeading(partial?"TRIAL    /    本阶段试算":"SKILLS    /    技能预排",
            partial&&v.Active.Length==0?"先选这阶段能用的人":Meal.Solo(v)?"先核对手，再选一人":v.Gap,
            partial?"名单和手选技能仅本页有效。切页后恢复目标关备战，实际冷却和费用看现场。":
            "每人只用一个技能。点右侧可指定技能，作用于本局的"+(target==null?"未选关预案":"当前目标关")+"。技力差按基础面板，实战看技力条。"));
        if(target!=null&&full.Active.Length>0&&!run.Done&&storyTrial==null)TrialTools(right,game,full);
        if(draft is {Options.Length:>1}){
            left.Children.Add(WrapText(target==null?"未确定分支，先按共有需求准备。选中关卡可查看专项打法。":
                "当前按已知条件预排，实际分支待核。点选关卡可锁定预案。",13,Skin.Second,M(0,0,0,6)));
            var picks=new WrapPanel();
            foreach(var item in draft.Options){
                var button=LunchButton(item.Label,()=>LunchSet(game,s=>s.Target=item.id),item==target,"预案 · "+item.id);
                button.IsEnabled=!run.Done&&storyTrial==null;picks.Children.Add(button);
            }
            left.Children.Add(MarginOf(picks,M(0,0,0,6)));
        }else if(target==null)left.Children.Add(LunchButton("选择目标关",()=>LunchTurn(game,4),true));
        if(target!=null&&!partial&&!run.Done&&storyTrial==null)
            left.Children.Add(WaveEntry(waveHost,full,new Meal.Slate(Array.Empty<Meal.Quote>(),Array.Empty<string>(),""),default,game,false));
        int order=0;
        foreach(var t in v.Tactics){
            var n=Boxed(T((++order).ToString("00"),12,Skin.InkOnAccent,true),Skin.Tab,0,6);
            n.VerticalAlignment=VerticalAlignment.Top;
            left.Children.Add(MarginOf(Left(n,WrapText(t,14,Skin.Light,M(11))),M(0,0,0,10)));
        }
        if(target!=null){
            string linePlan=Meal.PressureHint(v);
            if(linePlan!="")left.Children.Add(LunchLine("接线",linePlan,true));
            if(Catalog.Sami&&BG.Routes.FirstOrDefault(q=>q.id==target.id) is {} ice){
                left.Children.Add(LunchLine("接敌",ice.brief,true));
                left.Children.Add(LunchLine("变招",ice.danger));
                left.Children.Add(LunchLine("缺人",ice.fallback));
            }
            if(Catalog.Sarkaz&&!partial){
                var plan=StoryCoach.Match(run,target,v.TeamOnly,advisor:true);
                if(plan.Missing.Length>0)left.Children.Add(LunchLine("专项缺口",string.Join("、",plan.Missing.Take(4)),true));
                foreach(var q in plan.Picks.Take(3))left.Children.Add(LunchLine(q.Person.name,q.Label+" · "+q.Tip));
            }
            if(Catalog.Sui){
                var gaps=GardenStudy.Missing(run,target,v.Active);
                left.Children.Add(LunchLine("出战",GardenStudy.Scope(run,target)));
                foreach(string text in GardenEnding.Brief(run,target)){
                    if(v.Conditions.Any(rule=>text.StartsWith(rule.Item+"会",StringComparison.Ordinal)))continue;
                    left.Children.Add(WrapText(text,13,Skin.Light,M(0,6)));
                }
                if(gaps.Length>0)left.Children.Add(LunchLine("专项缺口",string.Join("、",gaps.Take(4)),true));
            }
            if(v.Reasons.Length>0){
                left.Children.Add(Rule());left.Children.Add(T(Meal.Solo(v)?"对手备查    /    仅看选中的一位":"配置线索    /    只列相关敌人",12,Skin.Accent,true));
                foreach(string line in v.Reasons)left.Children.Add(WrapText(line,13,Skin.Light,M(0,5)));
                left.Children.Add(WrapText("数量按本关配置上下界。能力含条件触发，召唤、临时变化和高难加成另看机制。",12,Skin.Ghost,M(0,7)));
            }else if(v.Tactics.Length==0)
                left.Children.Add(WrapText("本关没有已核对的额外触发提示。先看首波费用、接线人数和本局缺口。",13,Skin.Dim));
            if(Meal.Black){
                var guides=Meal.Examples.Value.Where(x=>x.stage==target.id)
                    .OrderByDescending(x=>x.fit).ThenByDescending(x=>x.crew.Count(y=>v.Active.Contains(y.name))).ToArray();
                if(guides.Length>0){
                    left.Children.Add(Rule());
                    left.Children.Add(T("影语集    /    同关公开打法",12,Skin.Accent,true));
                    foreach(var guide in guides){
                        bool Own(Meal.ExampleActor a)=>v.Active.Contains(a.name);
                        var extra=guide.crew.Where(c=>!Own(c)).Select(c=>c.name);
                        string Line(Meal.ExampleActor c)=>c.name+" S"+c.skill+(string.IsNullOrEmpty(c.module)?"":" "+c.module);
                        var launch=LunchButton("原作 ↗",()=>Link("https://www.bilibili.com/video/"+guide.bv+"/?t=0","核对同关公开打法。"));
                        launch.IsEnabled=!offline&&!game;launch.ToolTip=guide.bv;
                        left.Children.Add(Pair(T(guide.author+"   ·   N"+guide.difficulty,13,Skin.Light,true),launch));
                        left.Children.Add(WrapText(string.Join("  /  ",guide.crew.Select(Line)),13,Skin.Dim));
                        if(guide.condition!="")left.Children.Add(WrapText("条件   "+guide.condition,12,Skin.Second));
                        string[] verify=guide.crew.Where(c=>Own(c)&&BG.Rank(run,c.name)<c.phase).Select(c=>c.name).ToArray();
                        if(verify.Length>0)left.Children.Add(WrapText("阶段待核   "+string.Join("、",verify),12,Skin.Second));
                        string fit=extra.Any()?"未在可用名单   "+string.Join("、",extra):"名单有交集，请另核练度和模组。";
                        left.Children.Add(WrapText(fit,12,Skin.Dim,M(0,2,0,9)));
                    }
                    left.Children.Add(WrapText("攻略阵容只供对照，不能据此推断本局招募、地图或胜率。",12,Skin.Ghost));
                }
            }
            if(!game){
                left.Children.Add(Rule());
                var website=LunchButton("PRTS 关卡 ↗",()=>Link("https://prts.wiki/w/"+Uri.EscapeDataString(target.name),"查看该关的公开机制。"));
                website.IsEnabled=!offline;
                left.Children.Add(website);
            }
        }
        if(v.Active.Length==0&&!partial)right.Children.Add(WrapText("本局还没有可核对的出战成员。",13,Skin.Second));
        if(Meal.Solo(v))
            right.Children.Add(WrapText("搏杀  /  下方是可选干员的技能预案。按当前亮牌核对一人，不把全队的能力加在一起。",13,Skin.Light,M(0,3,0,8)));
        else if(Meal.Duo(v))
            right.Children.Add(WrapText("共斗  /  先看预选人数上限。下方是候选技能，只有进场手牌亮起的人才能部署。",13,Skin.Light,M(0,3,0,8)));
        else if(v.Fit.Capacity>0){
            var spare=v.Active.Where(n=>!v.Plan.Skills.ContainsKey(BG.Identity(n))).ToArray();
            right.Children.Add(WrapText("可带 "+v.Fit.Capacity+" 人。"+(spare.Length==0?"按当前缺口分配技能。":
                "本战候补  "+string.Join("、",spare)+"。"),13,Skin.Second,M(0,1,0,8)));
        }
        if(Meal.Preselect(v)==0&&Meal.CrewIncome(run,v) is {Length:>0} gain)
            right.Children.Add(WrapText(gain,12,Skin.Second,M(0,1,0,6)));
        if(Meal.Launchable(run,v) is {Length:>0} availableNow)
            right.Children.Add(LandingPanel(v,partial&&target?.id=="ro4_b_7",availableNow));
        foreach(string name in v.Active){
            if(!v.Plan.Skills.TryGetValue(BG.Identity(name),out var skill))continue;
            var tags=v.Fit.Needs.Where(n=>n.Coverage(skill)>0)
                .Select(n=>(n.Role==Role.Flurry?skill.Coverage(Role.Flurry)>0?"高频输出":"单人挡四":Meal.Title(n.Role))+
                    (n.Coverage(skill)==1?"＊":"")).Distinct().Take(3);
            int rank=BG.Rank(run,name);
            int pin=lunchTrial?.Slots.GetValueOrDefault(name,Meal.Pinned(run,target,name))??Meal.Pinned(run,target,name);
            var person=Meal.Member(name,rank);
            int[] available=person.Options.Select(o=>o.Slot).Where(i=>i>0).ToArray();
            var local=lunchTrial;
            var choose=Pick(pin>0?"指定 "+pin+" 技":"自动分配",new[]{"恢复自动分配"}.Concat(available.Select(i=>Meal.Skill(name,i))),i=>{
                if(i<0||i>available.Length||!ReferenceEquals(local,lunchTrial))return;
                int slot=i==0?0:available[i-1];
                if(local!=null){
                    if(local.View!=TrialStamp(game,full)||!local.Selected.Contains(name))return;
                    local.Slots[name]=slot;LunchRefresh(game);return;
                }
                LunchSave(game,r=>{if(!Meal.FixSkill(r,target,name,slot))Say("关卡或阶段已改变，请重新核对。");});
            },114);
            Named(choose,"参谋 · 技能 "+name);
            choose.IsEnabled=!run.Done&&storyTrial==null&&available.Length>0;
            var head=Pair(Left(T(name+"   ",15,Skin.Light,true),T(Meal.Phase(rank),12,Skin.Second)),choose);
            var tag=string.Join("、",tags);
            var block=V(head,WrapText(Meal.Skill(name,skill.Slot)+(tag==""?"":"   /   "+tag),13,Skin.Accent,M(0,4)));
            PickArt.Lead(block,PickArt.Face(name,46,skill.Slot),2);
            if(pin==0&&Meal.CompareSkills(name,v.Fit.EquivalentSlots(v.Plan,person)) is {Length:>0} more)
                block.Children.Add(WrapText(more,12,Skin.Dim,M(0,3)));
            string cost=Meal.ClockText(name,skill.Slot);
            if(cost!="")block.Children.Add(WrapText(cost,12,Skin.Dim,M(0,3)));
            if(!Meal.ChainLocked(run)&&!Meal.VerifyFirst(run)&&Meal.CallFor(run,name,rank,skill.Slot) is {} deploy)
                block.Children.Add(CallPanel(deploy));
            string recovery=Meal.Recovery(name,skill.Slot);
            if(recovery!="")block.Children.Add(WrapText(recovery,12,Skin.Second,M(0,4)));
            right.Children.Add(Boxed(block,Skin.Tile,0,10,M(0,0,0,7)));
        }
        if(v.Plan.Limited)right.Children.Add(WrapText("分支较多，仅展示限量搜索下的预案。",12,Skin.Second));
        if(v.Active.Length>0)right.Children.Add(WrapText("＊ 只在特定条件下补位。未知精英阶段仅看基础分支。",12,Skin.Dim,M(0,2,0,8)));
        right.Children.Add(LunchButton(partial?"结束试算，按目标关比较招募":Meal.Solo(v)?"按队伍长期缺口比较招募":"按缺口比较招募",()=>LunchTurn(game,1),true));
        right.Children.Add(LunchButton("核对干员和阶段",()=>LunchTurn(game,3)));
        waveHost.Children.Add(LunchBlock(Scroll(left),Scroll(right),56));
        return waveHost;
    }
}
