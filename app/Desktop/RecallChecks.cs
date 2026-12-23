namespace Tide;
public sealed partial class Shell {
    void CheckRecall(Action<bool,string> check,Action<string,int,int> paint,Action<string> tap){
        // Only the isolated, generated example uses a fixed clock. Real board timestamps are not modified.
        check(testing&&example,"示例档隔离");
        var original=run.Map!;
        original.time=new DateTime(2026,12,17,18,12,30);
        var first=RecallMaps.Frames(run);
        check(first.Length>0&&first[^1].Map==original,"演示档原有地图可直接读取");
        var second=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(original))!;
        second.time=original.time.AddSeconds(11);
        second.source="识别验证";
        Change(r=>{r.Take(second);r.Log("进入战斗");});
        var list=RecallMaps.Frames(run);
        check(list.Length==first.Length+1&&list[^1].Map==second,"新增地图与战斗日志分离");
        using(var other=new Journal(db.Root)){
            var saved=RecallMaps.Frames(other.Current);
            check(saved.Length==list.Length&&saved[^1].Map.Signature()==second.Signature()&&
                saved[^2].Map.Signature()==original.Signature(),"重新打开 SQLite 可恢复前后两张的节点和连线");
        }
        var owner=run;
        Nav(0);paint("entry",1366,768);paint("entry-small",960,580);
        string before=JsonSerializer.Serialize(owner);
        RecallSurface Surface()=>ThemeElements<RecallSurface>(page.Child).Single();
        tap("地图回看");paint("map",1366,768);paint("small",960,580);
        var canvas=Surface();var state=deskRecall!;
        check(state.Selected==second&&canvas.ActualWidth>480&&canvas.ActualHeight>200&&!canvas.Children[0].IsHitTestVisible,"默认最近一张，历史层不接收改起点事件");
        var mid=new Point(canvas.ActualWidth*.5,canvas.ActualHeight*.5);
        var anchor=new Point(mid.X*.7,mid.Y*.8);
        var wheel=new MouseWheelEventArgs(Mouse.PrimaryDevice,Environment.TickCount,120){RoutedEvent=UIElement.PreviewMouseWheelEvent};
        canvas.RaiseEvent(wheel);
        check(wheel.Handled&&state.Zoom>1,"真实 WPF 滚轮路由");
        canvas.Fit();canvas.ZoomAt(anchor,2);
        check(Math.Abs(state.X+(anchor.X-mid.X)/(canvas.WidthOfMap*state.Zoom)-.35)<.001,"缩放不偏离指针");
        var x=state.X;var y=state.Y;
        canvas.Begin(mid);canvas.MoveTo(mid-new Vector(72,52));canvas.End(mid-new Vector(72,52));
        check(state.X>x&&state.Y>y&&state.Selected==second,"双轴平移不换图");
        canvas.Begin(mid);canvas.End(new Point(-3000,4000));
        check(state.X<=1&&state.Y>=0&&state.Selected==second,"放大时不会拖飞或误翻页");
        tap("全图");check(Math.Abs(state.X-.5)<.001&&Math.Abs(state.Y-.5)<.001,"一键复位");
        canvas.Begin(mid);canvas.End(mid+new Vector(270,0));
        check(state.Selected==original,"向右拖到边缘回到上一张");
        paint("prior",1366,768);
        tap("下一张");check(state.Selected==second,"向前翻页");
        tap("上一张");tap("最新");check(state.Selected==second,"回到最新");
        tap("返回地图");check(deskRecall==null&&run==owner&&JsonSerializer.Serialize(owner)==before,"退出回看未更改地图、路线、阵容和足迹");
        Demo();TogglePanel("地图");paint("hud-entry",1600,900);
        tap("地图回看");paint("hud",1600,900);
        tap("上一张");tap("＋");
        var shown=hudRecall!;
        RefreshHud();paint("hud-zoom",1600,900);
        check(shown==hudRecall&&shown.Selected==original&&shown.Zoom>1,"战斗浮栏刷新时保持图和缩放");
        tap("返回地图");check(hudRecall==null&&mode=="地图","返回浮栏实时地图");
        TogglePanel("地图");Demo();
        check(JsonSerializer.Serialize(run)==before,"浮栏操作未写入本局");
        // A reducer or a test journal may reuse a Board object in two separate steps.
        // Navigation follows the selected step even while newer observations arrive.
        Nav(0);tap("地图回看");tap("＋");
        var pinned=deskRecall!;
        var held=pinned.SelectedStep;
        Change(r=>r.Log("再次观察",second));
        paint("pinned",950,580);
        check(ReferenceEquals(pinned,deskRecall)&&pinned.SelectedStep==held&&pinned.Zoom>1&&
            RecallMaps.Frames(run).Length==list.Length+1,"新读数到达不抢走历史位置与缩放");
        var more=JsonSerializer.Serialize(run);
        tap("最新");
        check(pinned.SelectedStep>held&&pinned.Zoom==1,"相同地图对象也按记录序号跳到最新");
        var end=pinned.SelectedStep;
        tap("上一张");paint("same-step",950,580);tap("下一张");
        check(pinned.SelectedStep==end&&end>held&&JsonSerializer.Serialize(run)==more,"同一对象的两个时点仍可往返");
        tap((list.Length-1).ToString("D2"));
        check(pinned.Selected==original&&pinned.SelectedStep==first[^1].StepIndex,"序号跳转到指定时刻");
        tap("最新");tap("返回地图");
        if(Catalog.Sami)CheckStitch(check,paint,tap);
        Nav(0);tap("地图回看");
        check(deskRecall!=null,"新局前仍在查看旧记录");
        db.NewRun();Nav(0);check(RecallMaps.Frames(run).Length==0&&deskRecall==null,"新局不会串图");
        check(!RecallEntry(false,1).IsEnabled,"空白局提示尚未记录");
        Reading Picture(Board? map)=>new(map,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),map?.floor??0,1920,1080);
        Board Next(){
            var n=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(original))!;
            n.auto=true;n.source="窗口识别";n.time=DateTime.Now;return n;
        }
        autoPrev=lastMap="";reading=null;
        // Exercise the real acceptance path without taking a screenshot or connecting to a process.
        if(Catalog.Sarkaz)Apply(Picture(Next()),true,false);
        else{
            Apply(Picture(Next()),false,false);
            check(run.Map==null,"单帧未确认不进回看");
            Apply(Picture(Next()),false,false);
        }
        var accepted=run.Map;
        check(accepted!=null&&RecallMaps.Frames(run).Length==1,"通过识别结果入口保存首图");
        Apply(Picture(Next()),Catalog.Sarkaz,false);Apply(Picture(null),false,false);
        check(run.Map==accepted&&RecallMaps.Frames(run).Length==1,"重复画面和战斗空读没有重复入图或覆盖");
        using(var again=new Journal(db.Root)){
            check(RecallMaps.Frames(again.Current).Length==1&&again.Current.Map?.Signature()==accepted!.Signature(),"识别入库后重启恢复");
        }
    }
    void CheckStitch(Action<bool,string> check,Action<string,int,int> paint,Action<string> tap){
        db.NewRun();ResetSami();
        Board Example(int start,int floor=1){
            var b=new Board{template="sami",floor=floor,auto=true,ok=true,source="窗口 · 可见节点",
                time=new DateTime(2026,12,17,18,14,40).AddSeconds(-start*7)};
            string[] names={"度假村冤魂","作战","诡意行商","紧急作战","不期而遇","先行一步","凶戾的预感","失与得"};
            for(int i=0;i<5;i++)b.nodes.Add(new Spot{x=.1+i*.2,y=.46,row=1,col=i,type=names[i+start],current=i==1});
            b.nodes.Add(new Spot{x=.1+(3-start)*.2,y=.75,row=2,col=3-start,type="诡秘的预感"});
            for(int j=0;j<4;j++)b.edges.Add(new[]{j,j+1});
            b.edges.Add(new[]{3-start,5});
            return b;
        }
        var right=Example(3);var center=Example(1);var left=Example(0);
        autoPrev="";reading=null;
        foreach(var chart in new[]{right,center,left}){
            var sample=new Reading(chart,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),1,1920,1080);
            Apply(sample,false,false);Apply(sample,false,false);
        }
        Apply(new Reading(null,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),0),false,false);
        check(run.Map==left&&RecallMaps.Frames(run).Length==3,"先向后看再回到起点，进入战斗仍保留三段地图");
        var frames=RecallMaps.Frames(run);
        var original=JsonSerializer.Serialize(run);
        var all=RecallMaps.Project(run,frames,2);
        check(all.Count==3&&all.Map.nodes.Count==9&&all.Map.edges.Count==8&&all.Map.nodes.Count(n=>n.current)==1&&
            all.Map.nodes.Any(n=>n.type=="失与得")&&all.Map.edges.Count(e=>SamiLinks.IsVertical(all.Map,e))==1,"三张重叠图复原远端，纵线去重，仅保留选中时刻的位置");
        check(RecallMaps.Project(run,frames,0).Count==1,"历史图不引用此后识别的内容");
        Nav(0);tap("地图回看");paint("joined",1366,768);
        tap("全图");paint("full",1366,768);
        tap("查看单张");paint("single",1366,768);tap("拼接视野");tap("返回地图");
        check(JsonSerializer.Serialize(run)==original,"拼接和拆开均未改动原始记录");
        var longArchive=new Run();
        longArchive.Take(Example(0,2));longArchive.Take(Example(1,2));longArchive.Take(Example(0,3));
        var regions=RecallMaps.Frames(longArchive);
        check(RecallMaps.Latest(regions,2)==1&&RecallMaps.Latest(regions,3)==2&&RecallMaps.Latest(regions,1)<0,
            "按层跳转到本层最近一张，无图楼层不猜");
        var older=Example(1);var newer=Example(0);
        var guarded=new Run();guarded.Take(older);guarded.Take(newer);
        bool Guard()=>RecallMaps.Project(guarded,RecallMaps.Frames(guarded),1).Count==1;
        var duplicate=older.edges[1];older.edges[1]=new[]{1,0};
        check(Guard(),"反向重复的同一条线不能凑够两条共边");older.edges[1]=duplicate;
        older.nodes[0].current=true;check(Guard(),"两个当前位置不参与拼图");older.nodes[0].current=false;
        older.nodes[0].manual=true;check(Guard(),"手工改点不参与拼接");older.nodes[0].manual=false;
        older.inferred.Add(new[]{0,1});check(Guard(),"带有推测连线时保留单张");older.inferred.Clear();
        guarded.IgnoredAreas=new(){1};check(Guard(),"排除学习的层不做拼接");guarded.IgnoredAreas=null;
        var intervening=Example(0);intervening.source="构型预览";
        guarded.Steps.Insert(1,new Step(intervening.time,"预览",1,"",intervening));
        check(Guard()&&RecallMaps.Frames(guarded).Length==2,"过滤掉的中间图也会截断拼接");
        guarded.Steps[1]=new Step(intervening.time,"战斗日志",1,"");
        check(!Guard(),"同层普通战斗日志不会截断地图");
        guarded.Steps[1]=new Step(intervening.time,"改道到另一层",2,"");
        check(Guard(),"经过其他楼层时不跨层相接");
        // Nine visible jump buttons at the minimum width, including a three-digit serial.
        for(int i=1;i<=98;i++){
            var next=Example(i%2);
            next.time=left.time.AddSeconds(i*4);
            run.Log("模拟滚动",next);
        }
        Nav(0);tap("地图回看");paint("timeline",950,580);
        var nine=ThemeElements<Button>(page.Child).Where(z=>int.TryParse(System.Windows.Automation.AutomationProperties.GetName(z),out _)).ToArray();
        check(nine.Length==9&&nine.All(o=>o.ActualWidth>16&&o.ActualHeight>18),"窄窗三位序号和九个可见跳转入口");
        tap("100");check(deskRecall!.SelectedStep==RecallMaps.Frames(run)[99].StepIndex,"第 100 张可直接定位");
        tap("返回地图");
        var test=new Run();test.Take(center);test.Take(left);
        bool Apart()=>RecallMaps.Project(test,RecallMaps.Frames(test),1).Count==1;
        center.nodes[2].type="得偿所愿";check(Apart(),"名称冲突不拼");
        center.nodes[2].type="紧急作战";center.floor=2;check(Apart(),"跨层不拼");center.floor=1;
        center.source="导入 · 可见节点";check(Apart(),"导入与实战分开");center.source="窗口 · 可见节点";
        center.rewrite=true;check(Apart(),"重绘后不拼");center.rewrite=false;
        center.edges.RemoveAt(0);check(Apart(),"共用连线不相符不拼");center.edges.Insert(0,new[]{0,1});
        test.Steps.Insert(1,new Step(DateTime.Now,IceChange.Boundary,1,""));check(Apart(),"已标识的节点改动前后分开");
    }
}
