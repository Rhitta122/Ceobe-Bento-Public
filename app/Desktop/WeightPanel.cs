using static Tide.V2;
using BG=Tide.BossGuide;
using KB=Tide.TacticLibrary;
using Learn=Tide.TacticTrainer;
namespace Tide;
public sealed partial class Shell {
    int weightTab;
    int weightPage;
    UIElement FeedbackCard(bool game,BG.Plan plan,string name,Learn model,Action refresh){
        string stage=plan.Target.Name;
        var x=model.Labels.SingleOrDefault(v=>v.Actor==name&&v.Stage==stage&&v.Run==run.Id);
        var now=model.Get(stage,name,run.Id);var next=model.Get(stage,name);
        var note=WrapText(x==null?"只评价本局实际部署过的干员。":$"已记录「{(x.Value==1?"有帮助":"没帮上")}」  ·  下局调整 {next.Signed} 分",12,x==null?Sub:Mint,M(0,4));
        var left=V(CoachLabel(name+"   /   "+stage+"  ·  本局实测",Ink,14),note);
        if(!model.Enabled||example){
            note.Text=example?"演示模式不记录反馈。":model.Broken?"记录校验失败，已恢复原评分。":"学习已暂停。";
            return CoachStrip(left);
        }
        void Save(int value){
            if(Learn.Rate(db,run,plan,name,value))refresh();
            else note.Text="未写入，请核对本局、目标、精英与反馈记录。";
        }
        var yes=Pill("有帮助",()=>Save(1),x?.Value==1,true,28,8);
        var no=Pill("没帮上",()=>Save(-1),x?.Value==-1,true,28,8);
        yes.IsEnabled=x?.Value!=1;no.IsEnabled=x?.Value!=-1;
        var actions=H(yes,MarginOf(no,M(5)));
        if(x!=null)actions.Children.Add(MarginOf(Pill("撤回反馈",()=>{if(Learn.Remove(db,x))refresh();},false,true,28,6),M(5)));
        actions.ToolTip=$"本局沿用 {now.Signed} 分。每局每关每人记一次，改选会替换原记录。";
        return CoachStrip(Pair(left,actions),x!=null);
    }
    UIElement LearningWeights(bool game,BG.Plan? plan){
        // A settled run may still be reviewed before starting the next one.
        // Keep the actual recruitment and recommendation paths closed.
        if(run.Done&&run.Difficulty==15&&BG.Resolve(run) is {Exact:not null} goal)plan=BG.Build(run,goal,run.Team.Count>0);
        var m=Learn.Load(db);var source=Learn.Public;
        void Draw()=>OpenCoach(game,6);
        var buttons=H();
        string[] sections={"权重总览","本局实测","反馈记录"};
        for(int i=0;i<sections.Length;i++){
            int index=i;
            buttons.Children.Add(MarginOf(Pill(sections[i],()=>{weightTab=index;weightPage=0;Draw();},i==weightTab,true,29,9),M(0,0,5)));
        }
        var toggle=Pill(m.Paused?"恢复学习":"暂停学习",()=>{Learn.Pause(db,!m.Paused);Draw();},false,true,29,9);
        toggle.IsEnabled=!m.Broken&&!example&&source.Rows.Length>0;
        var top=Pair(buttons,H(Pill("查看券面  ›",()=>OpenCoach(game,2),false,true,29,8),MarginOf(toggle,M(6))));
        string status=m.Broken?"反馈校验失败，已保留原记录并恢复原评分":source.Rows.Length==0?"没有可用训练资料，沿用原评分":
            m.Paused?"学习已暂停，沿用原评分":example?"演示 · 只读权重":"自动调分已开启";
        var line=WrapText($"{status}    /    {source.Rows.Select(r=>r.Bv).Distinct().Count()} 稿  ·  {source.Rows.Length} 个部署样本  ·  {m.Labels.Length} 条个人反馈",
            13,m.Enabled?Mint:Amber,M(0,7,0,9));
        var body=V();
        if(weightTab==1){
            var actors=Learn.Eligible(run,plan);
            body.Children.Add(WrapText((run.Done?"本局已结算，可在开始新局前补评。":"")+"选定实际打过的首领，核对本局干员和精英阶段。没上场就留空。",13,Ink,M(0,0,0,8)));
            if(actors.Length==0)body.Children.Add(CoachStrip(Pair(
                WrapText("暂时没有可评价的干员。请选择 N15 哨兵、萨米之熵或虚无之偶，确认技能和编队。",13,Sub),
                Pill("编辑干员",()=>OpenCoach(game,1),false,true,26,8))));
            foreach(var actor in actors)body.Children.Add(FeedbackCard(game,plan!,actor,m,Draw));
        }else if(weightTab==2){
            var history=m.Labels.OrderByDescending(x=>x.Run).ToArray();
            if(history.Length==0)body.Children.Add(CoachStrip(V(CoachLabel("暂无实测反馈",Mint,15),Gap(5),
                WrapText("在「本局实测」或匹配的战术详情里打分。这里可以逐条撤回，下一次计算时会移除它的影响。",13,Ink))));
            int pages=Math.Max(1,(history.Length+19)/20);
            weightPage=Math.Clamp(weightPage,0,pages-1);
            if(pages>1){
                var prev=Pill("上一页",()=>{weightPage--;Draw();},false,true,26,7);prev.IsEnabled=weightPage>0;
                var next=Pill("下一页",()=>{weightPage++;Draw();},false,true,26,7);next.IsEnabled=weightPage+1<pages;
                body.Children.Add(MarginOf(H(prev,T($"  {weightPage+1} / {pages}  ",12,Sub),next),M(0,0,0,5)));
            }
            foreach(var x in history.Skip(20*weightPage).Take(20)){
                var cancel=Pill("撤回反馈",()=>{if(Learn.Remove(db,x))Draw();},false,true,27,8);cancel.IsEnabled=!example;
                body.Children.Add(CoachStrip(Pair(H(CoachLabel(x.Actor,Ink),T($"    {x.Stage}    /    第 {x.Run} 局    ·    ",13,Sub),
                    T(x.Value==1?"有帮助":"没帮上",13,x.Value==1?Mint:Amber,true)),cancel)));
            }
        }else{
            string primary=plan?.Target.Name??"";
            var stages=KB.Stages.Skip(1).OrderByDescending(s=>s==primary);
            foreach(var stage in stages){
                var fit=source.Folds.FirstOrDefault(f=>f.Stage==stage);
                var names=source.Weights.Where(w=>w.Stage==stage).Select(w=>w.Actor).Concat(m.Labels.Where(x=>x.Stage==stage).Select(x=>x.Actor)).Distinct();
                var weights=names.Select(name=>m.Get(stage,name)).OrderByDescending(w=>w.Points).ThenByDescending(w=>w.Support).ThenBy(w=>w.Actor,StringComparer.Ordinal).ToArray();
                if(weights.Length==0)continue;
                var title=CoachLabel(stage+(stage==primary?"   ·   当前目标":""),Mint,16);
                var evidence=fit==null?"仅个人反馈":$"{fit.Videos} 稿  /  {fit.Samples} 个样本  ·  "+(fit.Pass?"公开权重可用":fit.Videos<5?"不足 5 稿，公开权重停用":"未优于通用模型");
                var head=Pair(title,T(evidence,12,Sub));
                if(fit!=null)head.ToolTip=$"按整稿逐次留出，预测复盘中出现的干员。平均对数损失越低越好。通用 {fit.PooledLoss:F3}，分关 {fit.StageLoss:F3}。";
                var group=V(head,Rule(6));
                foreach(var w in weights){
                    var seen=KB.All.FirstOrDefault(e=>e.tag=="slot"&&e.stage==w.Stage&&e.actor==w.Actor&&
                        source.Rows.Any(o=>o.Bv==e.bv&&o.Actor==w.Actor&&o.Stage==w.Stage));
                    var right=H();
                    int current=m.Get(stage,w.Actor,run.Id).Points;
                    string score=m.Enabled?(current==w.Points?w.Signed+" 分":$"本局 {current:+0;-0;0}  →  下局 {w.Signed}"):"停用";
                    right.Children.Add(T(score,13,w.Points>0?Mint:w.Points<0?Amber:Sub,true,M(7,3,10)));
                    if(seen!=null)right.Children.Add(Pill("看依据",()=>ShowTactic(game,seen,6),false,true,24,7));
                    var detail=H(WidthLabel(w.Actor,136),WrapText(w.Reason,12,Sub));
                    group.Children.Add(MarginOf(Pair(detail,right),M(0,2,0,2)));
                    if(w.Good+w.Bad>0)group.Children.Add(WrapText(w.Check.Text,12,w.Check.Hold?Amber:Sub,M(136,0,0,4)));
                }
                body.Children.Add(CoachStrip(group,stage==primary));
            }
            body.Children.Add(WrapText($"模型 {source.Version}    /    已确认的部署按投稿、关卡、干员去重，同关至少两稿出现才考虑公开加分。每新增 8 次同关同人的实测反馈，旧反馈的影响减半。",12,Sub,M(0,2,0,5)));
        }
        var footer=WrapText("实测反馈每局每关每人一次，下一局生效。只微调同职业、同价且能支付的实际券面，幅度最多 ±16 分。",12,Sub,M(0,6,0,0));
        return Area(V(top,line),Scroll(body),footer);
    }
    static TextBlock WidthLabel(string actor,double width){
        var t=CoachLabel(actor,Ink,13);t.Width=width;return t;
    }
}
