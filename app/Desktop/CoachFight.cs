using static Tide.V2;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell {
    void CoachGoal(bool game,string id){
        ClearCommunity();
        coachAlbum="";coachHistory=false;coachView=0;
        Change(r=>{r.BossGoal=id;r.Log("首领目标 · "+BG.Labels[Array.IndexOf(BG.Goals,id)]);},!game);
    }
    UIElement CoachFight(bool game,BG.Plan? plan,BG.Target? target){
        var left=V();var right=V();
        var roster=BG.Available(run);
        var toggle=H(Pill("已招 "+roster.Length,()=>{coachTeam=false;OpenCoach(game);},plan?.TeamOnly!=true,true,27,8));
        if(run.Team.Count>0)toggle.Children.Add(Pill("编队 "+run.Team.Count,()=>{coachTeam=true;OpenCoach(game);},plan?.TeamOnly==true,true,27,8));
        left.Children.Add(MarginOf(Pair(toggle,Pill("编辑名单",()=>OpenCoach(game,1),false,true,27,8)),M(0,0,0,8)));
        if(plan!=null){
            int cap=SamiCombos.Cap(run);
            var limits=new[]{"部署位待核"}.Concat(Enumerable.Range(1,15).Select(k=>"部署上限 "+k)).ToArray();
            var choose=Pick(limits[cap],limits,i=>Change(r=>r.DeploymentLimit=i,!game),120);
            choose.ToolTip="按关卡同时可部署数填写。与编队人数、本局招募人数分开。";
            var constraints=new WrapPanel();
            constraints.Children.Add(choose);
            if(SamiCombos.Sentinel(plan.Target)){
                var pressure=Pill(run.SentinelPressure?"左路受压 ✓":"左路受压",()=>Change(r=>r.SentinelPressure=!r.SentinelPressure,!game),run.SentinelPressure,true,28,8);
                pressure.ToolTip="当追击首领时左边持续漏怪，点此再比较接防人选。只作用于本局哨兵。";
                constraints.Children.Add(MarginOf(pressure,M(6,0,0,0)));
            }
            left.Children.Add(MarginOf(constraints,M(0,0,0,8)));
        }
        if(roster.Length==0){
            left.Children.Add(CoachStrip(V(CoachLabel("先登记本局干员",Mint,16),Gap(5),
                WrapText("进入编队页面，点右上角「识别名单」。检查读到的姓名，点选确认，或直接手填。"),
                Gap(9),Pill(coachInbox.Count>0?$"核对 {coachInbox.Count} 个候选  ›":"登记干员  ›",()=>OpenCoach(game,1),true,true)),true));
        }else if(plan==null){
            left.Children.Add(CoachStrip(V(CoachLabel("本局名单",Mint),WrapText(CoachJoin(roster),13,Ink,M(0,5)))));
        }
        if(plan!=null&&roster.Length>0){
            var gaps=plan.Missing(4);var limited=plan.Fragile(3);
            var asks=V(CoachLabel(gaps.Length>0?"待补  ·  "+CoachJoin(gaps):"主要职责已有对应人选",Amber,14));
            if(limited.Length>0)asks.Children.Add(WrapText("仅过渡  ·  "+CoachJoin(limited),12,Sub,M(0,5)));
            if(plan.Unknown>0)asks.Children.Add(WrapText($"{plan.Unknown} 人精英阶段未核对，先按精一。请在「本局干员」更正。",12,Sub,M(0,5)));
            if(plan.Unrated.Length>0)asks.Children.Add(WrapText("未评估  ·  "+CoachJoin(plan.Unrated),12,Sub,M(0,5)));
            if(plan.TeamOnly){
                var stand=BG.Build(run,plan.Target);
                var alt=stand.Needs.Where(n=>stand.Cover(n.Key)>plan.Cover(n.Key))
                    .SelectMany(n=>stand.Names(n.Key).Where(x=>!run.Team.Select(BG.Canon).Contains(x))
                        .Take(1).Select(x=>x+"补"+n.Key)).Distinct().Take(3).ToArray();
                if(alt.Length>0)asks.Children.Add(WrapText("先看替补  ·  "+CoachJoin(alt),13,Mint,M(0,6)));
            }
            asks.Children.Add(Gap(6));asks.Children.Add(Pill("比较下一张券  ›",()=>OpenCoach(game,2),true,true,27,8));
            left.Children.Add(CoachStrip(asks,true));
            left.Children.Add(MarginOf(CoachLabel(plan.TeamOnly?"当前编队  /  建议技能":"本局可选  /  建议技能",Sub,13),M(1,3,0,6)));
            var picks=plan.Selected.Values.OrderBy(p=>plan.Needs.ToList().FindIndex(n=>p.roles.Contains(n.Key)))
                .ThenByDescending(p=>BG.Actors[p.name].stars);
            foreach(var p in picks){
                var a=BG.Actors[p.name];int rank=BG.Rank(run,p.name);
                string tag=rank>=0?BG.Levels[rank]:BG.Top(a)>=2?"待核":"";
                var title=Pair(CoachLabel(p.name,Ink),T(tag,12,Sub));
                var roles=CoachJoin(p.roles);
                left.Children.Add(CoachStrip(V(title,WrapText(p.Title+"  ·  "+roles,12,Mint,M(0,2)),WrapText(p.tip,12,Sub,M(0,4))),false,8));
            }
        }
        if(target?.Exact is { } focused&&IceIntel.Find(focused.id) is { } intel)right.Children.Add(IntelCoach(intel,game,plan));
        if(target==null){
            right.Children.Add(CoachStrip(V(CoachLabel("这局准备打哪条线？",Mint,17),
                WrapText("先选结局。确认关名后，二、三结局模式会跟随本局同线首领。选具体关名可锁定查看。",13,Ink,M(0,5)),Gap(10),
                H(Pill("二结局  ·  木裂",()=>CoachGoal(game,"2"),true,true),Pill("三结局  ·  克雷松",()=>CoachGoal(game,"3"),false,true))),true,14));
        }
        if(target!=null&&!target.Known){
            right.Children.Add(CoachStrip(V(CoachLabel("关名未定，先保共同需求",Mint,15),Gap(4),
                WrapText(target.Wood?"接力位与冲刺后爆发两张图都要。看到虚无之偶多留对空和接炮位，萨米之熵优先提前清虫。":"主阵先备爆发、治疗和另一侧的守线位。为哨兵预留对空、反隐和短爆发。",13,Ink)),true));
        }
        if(plan!=null&&roster.Length>0){
            var entries=TacticLibrary.ForTeam(plan,run);
            if(entries.Length>0){
                var item=entries.FirstOrDefault(e=>db.Setting(TacticLibrary.StarKey(e))=="1")??entries[0];
                item=TacticAddons.Load(db).Approved(item);
                var open=Pill("战术详情  ›",()=>ShowTactic(game,item,0),true,true,26,7);
                var title=CoachLabel(item.stage+"   ·   "+item.actor+" / "+item.Action,Mint,14);
                right.Children.Add(CoachStrip(V(Pair(title,open),WrapText(item.Summary,13,Ink,M(0,4)),
                    WrapText("录像个案  ·  "+item.Meters,12,Sub,M(0,5))),true));
            }
            var hints=SamiCombos.Hints(plan,run);
            if(hints.Length>0){
                var notes=V(CoachLabel("本局配合",Mint,15));
                foreach(var hint in hints)notes.Children.Add(WrapText(hint,13,Ink,M(0,4)));
                right.Children.Add(CoachStrip(notes,true));
            }
            var steps=BossTactics.Sequence(plan);
            if(steps.Length>0){
                var headline=Pair(CoachLabel((plan.TeamOnly?"按编队":"按已招")+"  /  "+plan.Target.Name,Mint,15),
                    Pill("看实战  ›",()=>OpenCoach(game,3),false,true,26,8));
                var actions=V(headline,Gap(4));
                foreach(var item in steps){
                    var cue=CoachLabel(item.Cue,Ink,12);cue.Width=93;cue.VerticalAlignment=VerticalAlignment.Top;
                    actions.Children.Add(MarginOf(StyleKit.Left(cue,WrapText(item.Text,13,Sub)),M(1,4,0,3)));
                }
                right.Children.Add(CoachStrip(actions,true,12));
            }
            right.Children.Add(CoachAssignments(plan));
        }
        foreach(var route in BG.Routes.Where(p=>target==null||target.Ending==p.ending&&target.May(p.id))){
            if(target?.Known!=true){
                var choose=Pill("看打法  ›",()=>CoachGoal(game,route.id),false,true,27,9);
                right.Children.Add(CoachStrip(V(Pair(CoachLabel(route.title,Ink,16),choose),WrapText(route.brief,13,Sub,M(0,3)))));
                continue;
            }
            var actions=H(Pill("看实战  ›",()=>OpenCoach(game,3),false,true,26),
                Pill("机制  ↗",()=>Link("https://prts.wiki/w/"+Uri.EscapeDataString(route.refs[0])),false,true,26));
            right.Children.Add(MarginOf(Pair(CoachLabel(route.title+"  /  操作顺序",Ink,16),actions),M(0,1,0,8)));
            right.Children.Add(CoachStrip(WrapText(route.brief,14,Mint),true,9));
            int n=1;
            foreach(var step in route.sequence){
                right.Children.Add(CoachStrip(V(CoachLabel($"{n++:00}    "+step[0],Snow),WrapText(step[1],13,Sub,M(0,3)))));
            }
            right.Children.Add(CoachStrip(V(CoachLabel("翻车点",Amber),WrapText(route.danger,13,Ink,M(0,3)),WrapText(route.fallback,13,Sub,M(0,6)))));
            var links=new WrapPanel();
            foreach(string source in route.refs.Skip(1))links.Children.Add(Pill(source+" ↗",()=>Link("https://prts.wiki/w/"+Uri.EscapeDataString(source)),false,true,25,7));
            right.Children.Add(links);
        }
        var column=Scroll(left);column.Width=game?358:310;column.Margin=M(0,0,13);
        return StyleKit.Left(column,Scroll(right));
    }
    UIElement CoachAssignments(BG.Plan plan){
        string[] duty=plan.Target.Wood?new[]{"开局","前排","续航","对空","截冲","爆发","法伤","解冻","救场"}:
            new[]{"开局","前排","续航","对空","反隐","爆发","抗法","跨路","救场"};
        var lines=V(CoachLabel(plan.TeamOnly?"按编队分工":"按已招分工  ·  出战前核对位置",Mint,15),Gap(5));
        foreach(string job in duty){
            var need=plan.Needs.FirstOrDefault(n=>n.Key==job);if(need==null)continue;
            var names=plan.Names(job).Take(3).Select(n=>n+" "+plan.Selected[n].Short).ToArray();
            string extra=plan.Cover(job)==1?"（过渡）":"";
            if(names.Length==0&&job is "救场" or "抗法" or "解冻" or "跨路")continue;
            var tag=CoachLabel(job,names.Length==0?Amber:Mint,12);tag.Width=49;
            var detail=WrapText(names.Length==0?need.Advice:CoachJoin(names)+extra,13,names.Length==0?Sub:Ink);
            lines.Children.Add(StyleKit.Left(tag,detail));
        }
        lines.Children.Add(WrapText("同一人只配一项技能，兼任时要错开时机。这里没有核算站位、藏品和实际伤害。",12,Sub,M(0,6)));
        return CoachStrip(lines,true,12);
    }
}
