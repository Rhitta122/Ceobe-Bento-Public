using System.Windows.Automation;
namespace Tide;
public sealed partial class Shell {
    // Synthetic observations and their button events must share a clock.
    // Keep the override local to a single synchronous test click.
    long? sweepCheckAt;
    void CheckSweepGuide(Action<bool,string> ok,Action<FrameworkElement,int,int,string,int> paint,Action<string,int,int> pageShot,Action<string> tap){
        if(!testing||!example||target!=null)throw new InvalidOperationException("仅限隔离演示档");
        db.NewRun();ResetSami();ResetStory();ResetGarden();deskRecall=hudRecall=null;
        if(Catalog.Sarkaz)run.Sarkaz??=new();
        var origin=new DateTime(2026,12,17,18,12,30);
        Board Sample(int p){
            var b=Catalog.Sami?SweepExampleMap(p,p+2):AtlasWindow(p);
            if(Catalog.Sami&&p==2)b.nodes[0].current=true;
            b.observed=true;b.time=origin.AddSeconds(p);
            return b;
        }
        var first=Sample(0);var middle=Sample(1);var last=Sample(2);
        Reading Read(Board? b)=>new(b,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),b?.floor??first.floor);
        const long clock=100000;
        void See(int tick,Reading frame,bool commit=false,Board? current=null){
            int before=run.Steps.Count;
            if(commit)Change(r=>r.Take(frame.Map!),false);
            sweepGuide.Observe(run,epoch,clock+tick,frame,before,!guideLearned,commit?frame.Map:current);
        }
        SweepGuide.Picture View(int tick)=>sweepGuide.Show(clock+tick);
        FrameworkElement Shot(SweepGuide.Picture state,string label,bool dock=true){
            var art=SweepCard(state,dock,false);
            paint(art,(int)art.Width,(int)art.Height,label,144);
            ok(ThemeElements<TextBlock>(art).All(x=>x.ActualWidth<=art.Width),"提示文字未越界 "+label);
            return art;
        }
        void Click(FrameworkElement art,string name,int? tick=null){
            var button=ThemeElements<Button>(art).Single(b=>AutomationProperties.GetName(b)==name);
            if(sweepCheckAt.HasValue)throw new InvalidOperationException("测试事件未结束");
            try {
                sweepCheckAt=clock+tick;
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            } finally { sweepCheckAt=null; }
        }
        SetupGuide(true,true);Nav(0);Demo();
        See(0,Read(first),true);
        var intro=View(0);
        ok(intro.Phase==SweepPhase.Intro&&!intro.Complete,"首次确认后引导");
        var passive=Shot(intro,"auto",false);
        ok(!ThemeElements<Button>(passive).Any()&&!GuideControls(intro.Phase,false),"未呼出时不拦点击");
        var tutorial=Shot(intro,"intro");
        var body=(Canvas)SweepCard(intro,true,false);
        var keys=SplitKeys(body);
        ok(!body.Children.OfType<Button>().Any()&&keys is {Height:27,Width:207}&&keys.Children.Count==2,"仅按钮行接收鼠标");
        Click(tutorial,"知道了");
        ok(View(40).Phase==SweepPhase.Quiet&&!guideLearned,"临时收起");
        SetupGuide(true,true);See(50,Read(first),false,first);
        Click(tutorial,"不再提示");
        ok(guideLearned&&db.Setting("sweep-learned")=="1"&&guideEnabled,"跳过教学仍可识别");
        bool autoWas=autoScan;SetupGuide(false);ok(!guideEnabled&&autoScan==autoWas&&db.Setting("sweep-tips")=="0","关闭提示");
        SetupGuide(true,true);See(100,Read(first),false,first);
        ok(View(100).Phase==SweepPhase.Intro,"重看引导");
        var shift=SarkazMemory.Copy(first);
        foreach(var n in shift.nodes)n.x-=.045;
        See(230,Read(shift));
        var draw=View(230);
        ok(draw.Phase==SweepPhase.Drawing&&!GuideControls(draw.Phase,true),"拖动时只读");
        Shot(draw,"drawing");
        ok(View(1400).Phase==SweepPhase.Drawing&&View(2800).Phase==SweepPhase.Slow,"无新确认时不报告成功");
        See(280,Read(null) with {CoveredTitle=true});
        ok(View(280).Phase==SweepPhase.Hidden,"单帧遮挡不告警");
        See(400,Read(null) with {CoveredTitle=true});
        var covered=View(400);
        ok(covered.Phase==SweepPhase.Covered&&!covered.CanAdvise,"遮挡时暂停指路");
        Shot(covered,"covered");
        See(550,Read(middle),true);See(740,Read(last),true);
        var joined=View(1800);
        ok(joined.Phase==SweepPhase.Joined&&joined.Merged&&!joined.Complete&&joined.Map!.nodes.Count>last.nodes.Count,
           $"三屏接续，仅报告可见范围 {joined.Phase} {joined.Map?.nodes.Count}");
        var saved=JsonSerializer.Serialize(run);
        var joinedCard=Shot(joined,"joined");
        var quiet=View(7250);
        ok(quiet.Phase==SweepPhase.Quiet,"自动收起");
        var compact=Shot(quiet,"quiet");
        ok(SplitKeys((Canvas)SweepCard(quiet,true,false)) is {Width:53,Height:26},"收起后仍有回看入口");
        Shot(joined,"passive",false);
        var onBar=Hud();var position=GuidePosition(last,true,1600,900,408,119);
        V2.Put(onBar,SweepCard(joined,true,false),position.x,position.y);
        foreach(var (width,height) in new[]{(640,360),(1366,768),(1600,900),(3840,2160)}){
            double scale=Math.Clamp(Math.Min(width/1600d,height/900d),.84,2.25);
            int w=(int)Math.Ceiling(408*scale),h=(int)Math.Ceiling(119*scale);
            var p=GuidePosition(last,true,width,height,w,h);
            ok(p.x>=0&&p.y>0&&p.x+w<=width&&p.y+h<=height,"提示不越界 "+width);
        }
        var player=last.Here!;
        ok(!(player.x*1600>=position.x&&player.x*1600<position.x+408&&
             player.y*900>=position.y&&player.y*900<position.y+119),"避让示例当前位置");
        paint(onBar,1600,900,"guide-hud",96);
        var crop=SarkazMemory.Copy(last);crop.edges.Clear();
        See(7300,Read(crop));See(7500,Read(crop));
        var gap=View(8200);
        ok(gap.Phase==SweepPhase.Gap&&!gap.CanAdvise&&gap.Map==joined.Map,"缺线保留合图但不指路");
        Shot(gap,"gap");
        var sheet=new Canvas{Width=888,Height=436,Background=C(Skin.Canvas)};
        V2.Put(sheet,T(Skin.Name+"    /    地图扫描提示",19,Skin.Light,true),24,16);
        var stages=new[]{intro,joined,draw,covered,gap,quiet};
        for(int i=0;i<stages.Length;i++)V2.Put(sheet,SweepCard(stages[i],true,false),24+i%2*432,i<2?64:i<4?202:304);
        paint(sheet,888,436,"guide",144);
        See(8300,Read(last),false,last);
        ok(View(8310).Merged&&View(8310).CanAdvise,"回到有效地图才给路线");
        ok(saved==JsonSerializer.Serialize(run),"引导未改写本局");
        // At exactly 8.2 seconds, none of the old buttons may act. The
        // rejected events must not mutate the following in-time scenario.
        var beforeMode=mode;var beforeLunch=lunchTab;
        Click(compact,"查看合图",16500);
        Click(joinedCard,"查路线",16500);
        Click(joinedCard,"推荐路线",16500);
        if(hudRecall!=null||mode!=beforeMode||lunchTab!=beforeLunch||sweepCheckAt.HasValue)
            throw new InvalidOperationException("过期引导仍可操作");
        Click(compact,"查看合图",8310);
        ok(hudRecall is {Follow:true}&&hudRecall.Selected==last,"查看合图打开最新回看");
        pageShot("guide-map",1366,768);
        tap("返回地图");TogglePanel("地图");
        Click(joinedCard,"查路线",8320);
        ok(hudRecall is {Trace:true}&&hudRecall.Selected==last,"进入查路线");
        pageShot("guide-trace",1366,768);tap("返回合图");
        tap("返回地图");TogglePanel("地图");
        Click(joinedCard,"推荐路线",16499);
        ok(lunchTab==0&&mode=="参谋","进入本局参谋");
        See(8500,Read(null) with {Event="事件"});
        ok(View(8510).Phase==SweepPhase.Hidden&&sweepGuide.Selected==null,"切换场景隐藏");
        See(8600,Read(last),false,last);
        ok(!sweepGuide.IsCurrent(run,epoch+1)&&View(18000).Phase==SweepPhase.Hidden,"切换窗口或超时阻止过时提示");
        var alternate=SarkazMemory.Copy(last);alternate.floor=last.floor+1;
        See(8700,Read(alternate));
        ok(View(8800).Phase==SweepPhase.Hidden&&sweepGuide.Selected==null,"换层不留旧合图");
        var unlocated=Sample(2);foreach(var spot in unlocated.nodes)spot.current=false;
        See(9000,Read(unlocated),true);
        ok(!View(9300).CanAdvise,"未定位不提供推荐路线");
        var imported=Sample(1);imported.source="截图导入";
        See(9400,Read(imported),true);
        ok(View(9500).Phase==SweepPhase.Hidden,"导入不作实况提示");
        if(Catalog.Topic=="blackflow"){
            var full=Board.Preview(Catalog.Maps.First(m=>m.floor==2));
            full.auto=full.observed=true;full.source="窗口识别";
            foreach(var spot in full.nodes){
                spot.current=spot.type=="起点";
                spot.type=spot.current?"空节点":spot.type=="终点"?"险路尽头":"作战";
            }
            sweepGuide.TeachAgain();
            See(9800,Read(full),true);
            ok(View(9800) is {Complete:true,Phase:SweepPhase.Joined},"仅模板、道路、定位与出口全部核准时确认整层");
            Shot(View(9800),"complete");
            var missing=SarkazMemory.Copy(full);
            missing.edges.RemoveAt(missing.edges.Count-1);See(9900,Read(missing),true);
            ok(!View(10000).Complete,"黑流漏一条线即取消整层确认");
            var cut=SarkazMemory.Copy(full);cut.edges.Clear();
            See(10100,Read(cut));
            ok(!View(11000).Complete&&!View(11000).CanAdvise,"缺线不沿用整层或定位");
        }
        Nav(5);tap("设置 · 识图与浮栏");pageShot("guide-settings",1440,900);
        tap("地图扫描提示，已开启");
        ok(!guideEnabled&&autoScan==autoWas,"关闭引导不改自动读取");
        tap("重看引导");ok(guideEnabled&&!guideLearned,"设置能够重新启用引导");
        pageShot("guide-small",950,580);
    }
}
