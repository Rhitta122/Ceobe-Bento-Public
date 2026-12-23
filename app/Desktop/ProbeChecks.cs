using System.IO;
using System.Text.Json;
namespace Tide;

public sealed partial class Shell{
    void CheckProbes(string path,Action<bool,string> test,Action<UIElement,string,int,int> render,Action<Shell,string> tap){
        static Run Copy(Run r)=>JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(r))!;
        RankHookChecks.Run(test);
        CheckQuestionClock(path,test,render);
        var board=SignalBoard();var answer=SignalBoard(true);
        var r=new Run{Id=1,Difficulty=15};var h=new MemoryHint{ScoutScores=new[]{.10,.14,.199,.32,.241}};
        var save=ProbeReview.Record(r,board,2,h);
        test(save is {Model:82,Mask:15,Flags:10}&&AnnualStudy.Priority.SequenceEqual(new[]{"失与得","诡意行商","树篱之途","先行一步"}),"探路线索 · 四类与探路顺序一致，等于门槛即过线");
        r.MerchantGone=true;test(ProbeReview.Record(r,board,2,h)is {Mask:13,Flags:8},"探路线索 · 行商已离开时仅移除行商");
        r.MerchantGone=false;h.ScoutScores[0]=-1;
        test(ProbeReview.Record(r,board,2,h)is {Mask:14,Flags:10},"探路线索 · 公开规则排除不当作没过线");
        h.ScoutCuts=new[]{.15,.15,.15,.33};test(ProbeReview.Record(r,board,2,h)is {Model:110,Mask:14,Flags:4},"探路线索 · 单独门槛和版本，不沿用旧结果");
        h.ScoutScores[1]=double.NaN;test(ProbeReview.Record(r,board,2,h)==null,"探路线索 · 损坏数值不落档");
        h.ScoutScores[1]=.81;h.Lead=KeyNodes.Shop;test(ProbeReview.Record(r,board,2,h)==null,"探路线索 · 不重复记录已采纳预测");
        h.Lead="";r.Difficulty=14;test(ProbeReview.Record(r,board,2,h)==null,"探路线索 · 只保留 N15");
        r.Difficulty=15;board.rewrite=true;test(ProbeReview.Record(r,board,2,h)==null,"探路线索 · 密文改写不记录");
        board.rewrite=false;
        FogAudit.Observe(r,board,new());r.Take(board);
        var initial=ProbeReview.Read(r).ToArray();
        test(initial.Length>0&&initial.All(e=>e.After==null)&&r.Forecasts.All(x=>x.Guess=="")&&FogAudit.Evidence(r)=="","探路线索 · 首图只记过线与否，不生标签");
        var marks=initial.Select(x=>x.Mark).ToArray();
        FogAudit.Observe(r,answer,new());r.Take(answer);
        var later=ProbeReview.Read(r).ToArray();
        test(later.Any(e=>e.After!=null)&&marks.SequenceEqual(later.Select(e=>e.Mark))&&r.Forecasts.All(x=>x.Guess==""),"探路线索 · 平移揭晓后不改首次记录");
        var legacy=Copy(r);foreach(var row in legacy.Forecasts)row.Search=null;
        test(!ProbeReview.Read(legacy).Any()&&FogAudit.Evidence(r)==FogAudit.Evidence(legacy)&&FogAudit.Stats(r.Forecasts)==FogAudit.Stats(legacy.Forecasts)&&
            !JsonSerializer.Serialize(legacy.Forecasts).Contains("\"Search\""),"探路线索 · 旧档不补猜、不改计分或外发复盘");
        var dir=Path.Combine(path,"signal-test");
        using(var store=new Journal(dir)){
            var a=store.Current;a.Difficulty=15;a.Take(board);a.Take(answer);
            var first=a.Steps.FindIndex(t=>t.board==board);var last=a.Steps.FindIndex(t=>t.board==answer);
            test(first>=0&&last>first,"探路线索 · 对照两帧位置独立");
            for(int i=1;i<=3;i++){
                var q=new FogTrial{Step=first,Node=i,Area=3,Fog=KeyNodes.Mystery,Search=new(82,15,i==2?0:2)};
                if(i<3){q.Reveal=last;q.RevealedNode=i;q.Answer=answer.nodes[i].type;}
                a.Forecasts.Add(q);
            }
            store.Save();
        }
        using var opened=new Journal(dir);var game=opened.Current;
        var logs=ProbeReview.Read(game).ToArray();
        test(logs.Length==3&&ProbeReview.Count(logs,1)==new ProbeReview.Summary(3,2,0,1,1,1,1),"探路线索 · SQLite 重开后误报、漏报、未核分别一格");
        test(ProbeReview.Count(logs,0).Missed==1&&ProbeReview.Count(logs,3).Missed==0,"探路线索 · 行商与先行绝不串位");
        var changed=Copy(game);changed.SetIgnored(3,true);
        test(!ProbeReview.Read(changed).Any(),"探路线索 · 整层排除");
        changed.SetIgnored(3,false);test(ProbeReview.Read(changed).Count()==3,"探路线索 · 恢复保留首次分组");
        changed.Forecasts[0].Excluded=true;changed.Forecasts[1].Search=new ProbeMark(82,1,8);
        changed.Forecasts[2].Search=new ProbeMark(123,15,2);
        test(!ProbeReview.Read(changed).Any(),"探路线索 · 排除冲突、未知版本和坏标记");
        changed=Copy(game);changed.Forecasts[0].Answer="不期而遇";changed.Forecasts[1].RevealedNode=3;
        test(ProbeReview.Read(changed).Count()==1,"探路线索 · 错位和错误实读不计入");
        changed=Copy(game);changed.Forecasts.Add(changed.Forecasts[0]);
        test(ProbeReview.Read(changed).Count()==2,"探路线索 · 重复记录两份都排除");
        var ui=new Shell(opened,true);
        ui.learnMaps=true;ui.iceTab=5;ui.learnTab=0;ui.Nav(0);
        var original=JsonSerializer.Serialize(ui.run);
        tap(ui,"探路线索核对");
        void Shot(string id,int w=1190,int height=783)=>render((UIElement)ui.Content,id,w,height);
        void Press(string name){
            var btn=Desc<Button>((UIElement)ui.Content).Single(b=>b.Name==name);
            if(!btn.IsEnabled)throw new InvalidDataException(name+" 不可用");
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));var el=(UIElement)ui.Content;el.UpdateLayout();
        }
        bool Label(string word)=>Desc<TextBlock>((UIElement)ui.Content).Any(x=>x.Name=="ProbeSelected"&&x.Text.Contains(word));
        Shot("signal-false");test(Label("实读 失与得")&&Label("诡意行商过线"),"探路线索 · 误报能回到揭晓图");
        Press("ProbeMap2");Shot("signal-zoom");
        test(Desc<IceBoard>((UIElement)ui.Content).Count()==1,"探路线索 · 单图查看");
        Press("ProbeOpposite");test(Desc<Button>((UIElement)ui.Content).Any(b=>b.Name=="ProbeMap1"),"探路线索 · 放大后还是同一条记录");
        Press("ProbePair");Press("ProbeFilter1");Shot("signal-missed",950,580);
        test(Label("未到诡意行商门槛")&&Label("实读 诡意行商"),"探路线索 · 漏报能核首图");
        Press("ProbeFilter3");Shot("signal-pending");
        test(Label("仍未揭晓"),"探路线索 · 未揭晓没有答案");
        Press("ProbeFilter4");Press("ProbeNext");Press("ProbePrev");Press("ProbeKind0");Press("ProbeOne");Shot("signal-lost");
        test(Label("实读 失与得")&&Label("未到失与得门槛"),"探路线索 · 按类型与所选局筛选");
        Press("ProbeClose");test(!ui.reviewingSignals&&JsonSerializer.Serialize(ui.run)==original,"探路线索 · 查看和退出不改原图或记录");
        ui.Close();
        using var dev=new Journal(Path.Combine(path,"probe-demo"));
        var demo=new Shell(dev,true,true);
        demo.iceTab=5;demo.learnTab=0;demo.Nav(0);
        string snapshot=JsonSerializer.Serialize(dev.Current);
        tap(demo,"探路线索核对");render((UIElement)demo.Content,"signal-demo",1010,680);
        test(Desc<TextBlock>((UIElement)demo.Content).Any(t=>t.Name=="ProbeSelected")&&
           dev.Current.Forecasts.Count==0&&JsonSerializer.Serialize(dev.Current)==snapshot,"探路线索 · 独立演示的三格不写进任何档案");
        demo.Close();
    }
}
