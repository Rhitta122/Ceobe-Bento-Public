namespace Tide;
public sealed partial class Shell {
    // Off-screen only, with an isolated demo journal. Optional screenshot inputs
    // exercise the HUD parser, not automatic detection of the map under the overlay.
    void CheckPanorama(Action<bool,string> ok,Action<string,int,int> paint,Action<string> tap,string folder,string[] args){
        ok(testing&&example&&target==null,"独立测试档，无游戏连接");
        var before=JsonSerializer.Serialize(run);
        int total=Catalog.Sami?54:Catalog.Sui?44:50;
        ok(CommandForecast.Until(1,0,10,false)==(Catalog.Sami?455:490,total),"1 到 10 级经验与希望总额");
        ok(CommandForecast.Until(1,9,3,false)==(25,8)&&CommandForecast.Until(3,36,4,false)==(0,0),"跨级、已得经验和溢出拒收");
        ok(CommandForecast.Until(10,0,15,true)==(Catalog.Sui?(475,32):(0,0)),"界园扩展上限独立");
        ok(CommandForecast.Until(10,0,11,false)==(0,0)&&CommandForecast.Gain(2)==4,"常规上限和首级");
        CheckLevelBounds(ok,paint,tap);
        Nav(0);paint("map-entry",1366,768);paint("map-narrow",950,580);
        tap("升级希望");paint("level",1366,768);paint("level-small",950,580);
        ok(onDesk!=null,"桌面希望入口");
        onDesk!.Level=1;onDesk.XP=6;onDesk.Money=1;
        Nav(0);tap("试算至 4 级");paint("hope",1366,768);
        ok(ThemeElements<TextBlock>(page.Child).Any(t=>t.Text.Contains("64 经验")&&t.Text.Contains("14")&&t.Text.Contains("+13")),"跨级试算按当前余额叠加");
        tap("返回地图");ok(onDesk==null&&before==JsonSerializer.Serialize(run),"希望表不提前入账");
        Demo();TogglePanel("地图");tap("升级希望");paint("hud-hope",1600,900);
        ok(onHud!=null&&onDesk==null,"浮栏独立希望试算");tap("返回地图");TogglePanel("地图");Demo();
        Nav(1);tap("窗口关闭选项");paint("close",1366,768);
        ok(exitChoice!=null&&!closed,"从关卡页关闭先询问");
        tap("取消关闭");ok(exitChoice==null&&!closed&&page.Child!=null,"取消继续使用");
        tap("窗口关闭选项");tap("最小化到任务栏");
        ok(!closed&&WindowState==WindowState.Minimized&&exitChoice==null,"可收至任务栏");WindowState=WindowState.Normal;
        ok(before==JsonSerializer.Serialize(run),"窗口选择不改档");
        if(Catalog.Sami){
            PreviewSweep();
            ok(deskRecall!=null&&FloorSnapshot(deskRecall.Selected).Map.nodes.Count==10,"独立演示直达整层预览");
            paint("preview",1366,768);tap("返回地图");
            CheckFogSweep(ok,paint,tap,folder,args);
            CheckAutoFloor(ok,paint,tap);
            SamiDetailChecks.Run(ok);
            SamiConfluenceChecks.Run(ok);
            SamiEventGuard.Run(ok);
            CompactStallChecks.Run(ok);
        }
        tap("窗口关闭选项");tap("确认退出小刻");ok(closed,"主动确认后退出");
    }

    void CheckLevelBounds(Action<bool,string> ok,Action<string,int,int> paint,Action<string> tap){
        // Synthetic OCR coordinates only. No game window, live roster or images.
        Reading Header(int width,int floor,string level,string ratio){
            double s=width/3840d;
            Box Cell(string text,int x,int y,int w)=>new(text,x*s,y*s,w*s,50*s);
            var words=new[]{Cell("指挥等级",1000,40,198),Cell(level,896,85,45),Cell(ratio,1000,101,123)};
            return new(new Board{ok=true,floor=floor},null,false,"",words,Array.Empty<Item>(),floor,width,width*9/16);
        }
        foreach(int w in new[]{1280,1920,2560,3840}){
            var input=Header(w,run.Floor,"1","O／IO");
            ok(CommandForecast.Read(input) is {Level:1,Xp:0,Goal:10},w+" 坐标归一及经验去歧义");
            ok(CommandForecast.Read(Header(w,run.Floor,"2","0/10"))==null&&
                CommandForecast.Read(Header(w,run.Floor,"1","10/10"))==null,w+" 等级与经验矛盾不录入");
        }
        var sample=Header(1920,run.Floor,"1","2/10");
        ClearLevelReadings();ObserveLevel(sample,false);ResetIceWindow();ObserveLevel(sample,false);
        ok(ActiveLevel()==null,"重新连接后不能借用上一窗口的单帧");
        ObserveLevel(sample,false);ok(ActiveLevel() is {Level:1,Xp:2},"同窗口两次一致可试算");
        ObserveLevel(Header(1920,run.Floor+1,"1","2/10"),false);ObserveLevel(sample,false);
        ok(ActiveLevel()==null,"切层往返不借旧单帧");
        ObserveLevel(sample,true);ObserveLevel(sample,false);
        ok(ActiveLevel()==null,"手动截图不能给自动读取凑帧");
        ClearLevelReadings();
        var ten=Header(3840,run.Floor,"10","34/95");
        ok(!new ForecastEdit(run,10,null).Extended,"仅手填 10 级不默认扩展");
        if(!Catalog.Sui){ok(CommandForecast.Read(ten)==null,"非界园不越过 10 级");return;}
        ok(CommandForecast.Read(Header(3840,run.Floor,"","34/95"))==null,"界园未辨出等级不能仅凭 95 推断");
        ObserveLevel(ten,false);ObserveLevel(ten,false);
        ok(ActiveLevel() is {Level:10,Xp:34,Goal:95},"界园已确认 10 级经验进度");
        Nav(0);tap("升级希望");paint("garden-extended",1366,768);
        ok(onDesk is {Level:10,XP:34,Extended:true,Target:11}&&
            ThemeElements<TextBlock>(page.Child).Any(t=>t.Text.Contains("61 经验")&&t.Text.Contains("希望 +8")),
            "界园十级已读 34/95 不清零，升 11 级差 61 经验加 8 希望");
        tap("试算至 15 级");
        ok(ThemeElements<TextBlock>(page.Child).Any(t=>t.Text.Contains("441 经验")&&t.Text.Contains("希望 +32")),
            "界园十级到十五级扣除已有经验且不提前加希望");
        tap("返回地图");
        // Exercise the actual ticket view too. The future amount is explanatory
        // and never part of the current voucher's affordability checks.
        var field=LunchCoach.Diagnose(run,null);
        var slate=LunchCoach.Compare(run,field,"");
        string Budget(Bento.Strategy.HopeBudget.Horizon horizon){
            var view=(System.Windows.Controls.Panel)HopeView(field,slate,new(horizon),new(),_=>{},out _);
            return view.Children.OfType<TextBlock>().Single(x=>x.Uid=="留希望 · 门槛").Text;
        }
        var available=LunchCoach.Hope(run);
        ok(available.HasValue&&Budget(Bento.Strategy.HopeBudget.Horizon.Open).Contains($"升到 11 级 +8，不花费预计 {available+8}（未入账）")&&
            LunchCoach.Hope(run)==available,"界园券面与地图的十级预估一致，当前可用希望保持原数");
        ok(!Budget(Bento.Strategy.HopeBudget.Horizon.Last).Contains("升到")&&
           !Budget(Bento.Strategy.HopeBudget.Horizon.BeforeReset).Contains("升到"),"末券及点墨前不借未来升级收益");
        ClearLevelReadings();
        ok(CommandForecast.NextGain(10,null)==0&&CommandForecast.NextGain(15,null)==0,"清除现场读数后十级不显示额外希望");
    }
    static Board SweepExampleMap(int left,int right,double shift=0,int f=1){
        var map=new Board{floor=f,template="sami",ok=true,auto=true,source="窗口 · 可见节点"};
        double[][] rows={new[]{.355,.523},new[]{.270,.438,.606},new[]{.355,.523},new[]{.439},new[]{.355,.523}};
        int pos=0;
        for(int c=0;c<rows.Length;c++)for(int j=0;j<rows[c].Length;j++,pos++){
            if(c<left||c>right)continue;
            map.nodes.Add(new(){x=.16+(c-left)*.352+shift,y=rows[c][j],row=j,col=c-left,
                type=pos is 0 or 2 or 3 or 8?"凶戾的预感":"诡秘的预感"});
        }
        int first=rows.Take(left).Sum(r=>r.Length);
        foreach(var (u,v) in new[]{(0,1),(0,2),(0,3),(0,4),(1,4),(3,4),(2,5),(3,6),(4,6),(5,7),(6,7),(7,8),(7,9),(8,9)})
            if(u>=first&&v<first+map.nodes.Count)map.edges.Add(new[]{u-first,v-first});
        return map;
    }
    // Optional local demo. Never attach example maps to the player's journal.
    internal void PreviewSweep(){
        if(!example||!Catalog.Sami)return;
        if(run.Map?.source!="窗口 · 可见节点"){
            foreach(var b in new[]{SweepExampleMap(0,2),SweepExampleMap(1,2),SweepExampleMap(1,3),SweepExampleMap(2,4)})run.Take(b);
        }
        if(run.Map is {} last)SetRecall(false,new RecallCursor(run,last));
    }
    void CheckFogSweep(Action<bool,string> ok,Action<string,int,int> paint,Action<string> tap,string folder,string[] args){
        Reading InputMap(Board? b,params Box[] labels)=>new(b,null,false,"",labels,Array.Empty<Item>(),b?.floor??0,3840,2160);
        var left=SweepExampleMap(0,2);var middle=SweepExampleMap(1,2);var right=SweepExampleMap(1,3);var end=SweepExampleMap(2,4);
        var meterSample=InputMap(left,new("指挥等级",1000,40,198,54),new("1",896,85,45,48),new("0/10",1000,101,123,51));
        ok(CommandForecast.Read(meterSample) is {Level:1,Xp:0},"4K 顶栏等级与经验");
        var pass=InputMap(left,new("指挥等级",1000,40,198,54),new("45/75",1000,101,123,51));
        ok(CommandForecast.Read(pass) is {Level:8,Xp:45},"由唯一经验上限匹配高等级");
        ok(CommandForecast.Read(pass with{Map=null})==null&&CommandForecast.Read(pass with{Ambiguous=true})==null,"非地图与不明确画面不试算");
        ObserveLevel(meterSample,false);ok(lastMeter==null,"首帧不入账");
        ObserveLevel(meterSample,false);ok(lastMeter is {Level:1,Xp:0},"第二帧一致才用于试算");
        ObserveLevel(pass,false);ok(lastMeter==null,"经验变化不沿用旧值");
        ok(CommandForecast.Read(meterSample with{Words=meterSample.Words.Append(new Box("8/10",1000,106,122,50)).ToArray()})==null,
            "冲突经验不预测");
        foreach(var file in args.Skip(2).Where(s=>s.EndsWith(".png",StringComparison.OrdinalIgnoreCase))){
            var image=LocalVision.Load(file);
            var words=Task.Run(()=>LocalVision.Read(image)).GetAwaiter().GetResult();
            var snap=InputMap(left,words) with{Width=image.PixelWidth,Height=image.PixelHeight};
            var screen=new TransformedBitmap(image,new ScaleTransform(1440d/image.PixelWidth,1440d/image.PixelWidth));
            screen.Freeze();
            var numbers=CommandForecast.Read(snap with{Frame=screen});
            var shot=SamiScale.WithMeter(snap with{Frame=screen},image);
            var native=shot.CommandMeter;
            if(args.Contains("check-header")){
                int expected=file==args.Last(s=>s.EndsWith(".png",StringComparison.OrdinalIgnoreCase))?3:1;
                ok(ReferenceEquals(shot.Frame,screen)&&native is {Level:1,Xp:0}&&native.Balance==expected&&native.Cap==expected+5,
                    "原分辨率读数不替换缩略图 "+expected+" / "+(expected+5));
            }
            string top=string.Join(" ",words.Where(t=>t.y<image.PixelHeight*.09&&
                (t.x>image.PixelWidth*.205&&t.x<image.PixelWidth*.35||t.x>image.PixelWidth*.7&&t.x<image.PixelWidth*.81))
                .Select(t=>t.text+"@"+(int)t.x));
            File.AppendAllText(Path.Combine(folder,"header.txt"),$"{image.PixelWidth} {numbers} {native} {top}\n");
        }
        ok(left.nodes.Count==7&&left.edges.Count==9&&middle.nodes.Count==5&&middle.edges.Count==4,"复建两次回看所示 7/9 → 5/4");
        db.NewRun();ResetSami();autoPrev="";reading=null;
        Change(r=>{r.Take(left);r.Take(middle);},false);
        var projection=FloorSnapshot(middle);
        ok(projection.Count==2&&projection.Map.nodes.Count==7&&projection.Map.edges.Count==9&&
            projection.Map.edges.Count(e=>SamiLinks.IsVertical(projection.Map,e))==2,"全雾子视野保留两列竖线、分叉和七格");
        Nav(0);tap("地图回看");paint("same-floor",1366,768);tap("返回地图");
        Change(r=>{r.Take(right);r.Take(end);r.Log("已在作战");},false);
        var chart=FloorSnapshot(end);
        ok(chart.Map.nodes.Count==10&&chart.Map.edges.Count==14&&chart.Map.Valid()&&chart.Span>1.5,"远端新增位置与纵线合并");
        ok(RecallMaps.Project(run,RecallMaps.Frames(run),0).Map.nodes.Count==7,"过去不看未来");
        var archive=JsonSerializer.Serialize(run);
        Nav(0);tap("地图回看");paint("wide",1366,768);paint("wide-min",950,580);
        var canvas=ThemeElements<RecallSurface>(page.Child).Single();
        ok(deskRecall!.Zoom<1,"默认整层适配");
        var snow=canvas.Children.OfType<IceBoard>().Single();
        ok(Math.Abs(snow.ActualHeight*deskRecall.Zoom-canvas.ActualHeight)<1.1,"窄窗合图利用可用高度显示竖向分支");
        bool HitsAll(){
            return chart.Map.nodes.Select((n,i)=>{
                var local=new Point(n.x*snow.ActualWidth,n.y*snow.ActualHeight);
                var pos=snow.TranslatePoint(local,canvas);
                return snow.Locate(canvas.TranslatePoint(pos,snow))==i;
            }).All(hit=>hit);
        }
        var cursor=new Point(canvas.ActualWidth*.43,canvas.ActualHeight*.40);
        double before=canvas.TranslatePoint(cursor,snow).Y/snow.ActualHeight;
        ok(HitsAll(),"合图所有节点悬停落点可定位");
        canvas.ZoomAt(cursor,1.25);canvas.UpdateLayout();
        ok(HitsAll()&&Math.Abs(canvas.TranslatePoint(cursor,snow).Y/snow.ActualHeight-before)<.005,
            "全图到局部的滚轮锚点与纵向命中一致");
        canvas.Fit();canvas.UpdateLayout();
        canvas.Begin(new Point(500,110));canvas.End(new Point(2400,110));
        ok(deskRecall.Selected==end&&deskRecall.Zoom>.99&&deskRecall.X<.5,"拖动展开，合图边缘不翻页");
        canvas.Fit();ok(deskRecall.Zoom<1&&deskRecall.X==.5,"复位全图");
        tap("查看单张");ok(!deskRecall.Joined,"回原图");tap("拼接视野");tap("返回地图");
        ok(archive==JsonSerializer.Serialize(run),"只读合图不改历史或足迹");
        var fragment=SweepExampleMap(4,4);
        Change(r=>r.Take(fragment),false);
        Nav(0);tap("地图回看");ok(deskRecall?.Selected==fragment&&FloorSnapshot(fragment).Count==1,"末端重叠不足时保留单张");
        tap("上次合图");ok(deskRecall?.Selected==end&&deskRecall.Joined,"一键跳回此前合图");
        tap("返回地图");
        var repeat=SweepExampleMap(0,2);repeat.nodes.ForEach(n=>n.type="诡秘的预感");
        repeat.edges.Clear();repeat.edges.AddRange(new[]{new[]{0,2},new[]{2,5}});
        ok(FloorUnion.Align(repeat,repeat)==null,"无区分力的直线问号弃权");
        var bad=SweepExampleMap(1,2);bad.edges.RemoveAt(0);
        ok(FloorUnion.Align(bad,left)==null,"共边矛盾不拼");
        var edited=SweepExampleMap(1,2);edited.nodes[1].type="诡意行商";
        ok(FloorUnion.Align(edited,left)==null,"节点突变不强行复用");
        var anchor=new Run();anchor.Take(SweepExampleMap(0,2));
        var moving=new FloorSweep();
        moving.Track(anchor,SweepExampleMap(1,3),100,false);
        moving.Track(anchor,SweepExampleMap(1,3,-.085),350,false);
        moving.Track(anchor,SweepExampleMap(2,4),650,false);
        var captured=moving.Finish(anchor,SweepExampleMap(2,4),950);
        ok(captured is {Nodes.Length:10,Lines.Length:14},"首帧已移出第一列仍保留确认过的起点");
        var newcomer=new FloorSweep();
        var empty=new Run();
        newcomer.Track(empty,SweepExampleMap(0,2),100,false);
        newcomer.Track(empty,SweepExampleMap(1,2),300,false);
        ok(newcomer.Finish(empty,SweepExampleMap(1,2),500)==null,"只出现过一次的起点及连线不采信");
        moving.Track(anchor,SweepExampleMap(1,3),1200,false);
        moving.Track(anchor,SweepExampleMap(1,3,-.08),1300,false);
        ok(moving.Finish(new Run(),SweepExampleMap(1,3,-.08),1400)==null,"换局丢弃滚动中的临时帧");
        moving.Track(anchor,SweepExampleMap(1,3),1500,false);
        moving.Track(anchor,SweepExampleMap(1,3,-.08),1600,false);
        ok(moving.Finish(anchor,SweepExampleMap(1,3,-.08),9000)==null,"长时间中断不沿用拖动帧");
        moving.Track(anchor,SweepExampleMap(1,3),9200,false);
        moving.Track(anchor,SweepExampleMap(1,3,-.08),9500,false);
        var nextFloor=SweepExampleMap(1,3,-.08,2);
        ok(moving.Finish(anchor,nextFloor,9700)==null&&moving.Length==0&&FloorUnion.Align(nextFloor,left)==null,
            "升层相同格位不合并，已清拖动缓存");
        var special=SweepExampleMap(0,2,0,8);var other=SweepExampleMap(1,2,0,8);other.time=special.time.AddMinutes(2);
        ok(FloorUnion.Align(other,special)==null,"深埋迷境重复入口隔离");
        db.NewRun();ResetSami();autoPrev="";reading=null;
        bool originalExample=example,oldLearn=learnMaps;
        try{
            example=false;learnMaps=false;
            Board Raw(Board b){b.source="可见节点";return b;}
            // Temporarily enable the normal confirmation path for this isolated journal.
            learnMaps=true;
            foreach(var segment in new[]{SweepExampleMap(0,2,.03),SweepExampleMap(0,2,-.09),SweepExampleMap(1,3,.03),SweepExampleMap(1,3,-.07),SweepExampleMap(2,4,.08),SweepExampleMap(2,4,0)})
                Apply(InputMap(Raw(segment)),false,false);
            ok(run.Map==null,"滚动帧不直接提交");
            var last=SweepExampleMap(2,4);
            Apply(InputMap(Raw(last)),false,false);
            ok(run.Map==last&&last.sweep!=null&&run.Steps.Count(s=>s.board!=null)==1,"停稳一次才入库，滚动不增加训练样本");
            Apply(InputMap(Raw(SweepExampleMap(2,4))),false,false);
            Apply(InputMap(null),false,false);
            var pan=FloorSnapshot(last);
            ok(pan.Map.nodes.Count==10&&pan.Map.edges.Count==14&&run.Steps.Count(s=>s.board!=null)==1,"扫图、重复和切战斗仍保持十格十四线");
            using(var db2=new Journal(db.Root)){
                var frames=RecallMaps.Frames(db2.Current);
                var restored=RecallMaps.Project(db2.Current,frames,0);
                ok(restored.Map.nodes.Count==10&&restored.Map.edges.Count==14&&restored.Map.Valid(),"SQLite 关闭重读合图完整");
            }
            Nav(0);paint("sweep-entry",1366,768);tap("地图回看");paint("sweep-result",1366,768);tap("返回地图");
            db.NewRun();ResetSami();autoPrev="";reading=null;learnMaps=true;
            Board Drag(int first,double x)=>Raw(SweepExampleMap(first,first+2,x));
            var path=new[]{Drag(0,.024),Drag(0,.012),Drag(0,0),Drag(0,-.012),Drag(0,-.058),
                Drag(1,.036),Drag(1,.020),Drag(1,.004),Drag(1,-.008),Drag(1,-.066),
                Drag(2,.040),Drag(2,.025),Drag(2,.010),Drag(2,0)};
            foreach(var part in path)Apply(InputMap(part),false,false);
            ok(run.Map==null,"连续慢拖 1% 横移不拆成一串停稳视野");
            var tail=Drag(2,0);
            Apply(InputMap(tail),false,false);
            var sheet=FloorSnapshot(tail);
            ok(run.Map==tail&&run.Steps.Count(x=>x.board!=null)==1&&sheet.Map.nodes.Count==10&&sheet.Map.edges.Count==14,
                "慢扫 14 帧加一次停稳，整层十格十四线，无额外样本");
            var root=sheet.Map.nodes.FindIndex(n=>n.col==0&&n.row==0);
            var trial=SamiRoute.Solve(sheet.Map,run,new MemoryReport(),root,0,5);
            ok(trial.Main!=null&&trial.Main.Steps.Any(e=>sheet.Map.nodes[e.To].col==4),
                "内部试算由第一列贯通右端，非当前视野局部");
            // Eight overlapping viewports. Only neighbours share evidence.
            // The first and last observations have no common node.
            var longSweep=new FloorSweep();var longRun=new Run();Board? terminal=null;
            for(int j=1;j<=8;j++){
                for(int scanIndex=0;scanIndex<2;scanIndex++){
                    var t=new Board{floor=1,template="sami",source="可见节点",ok=true,auto=true};
                        for(int k=0;k<3;k++)for(int y=0;y<2;y++){
                            int u=t.nodes.Count;
                            t.nodes.Add(new Spot{x=.15+k*.35-scanIndex*.015,y=.32+y*.19,type="点"+(j+k)+"-"+y,row=y,col=k});
                            if(y>0)t.edges.Add(new[]{u-1,u});
                            if(k>0)t.edges.Add(new[]{u-2,u});
                        }

                    longSweep.Track(longRun,t,5000+j*460+scanIndex*175,false);
                    terminal=t;
                }
            }
            var final=SarkazMemory.Copy(terminal!);final.source="窗口 · 可见节点";
            var strip=longSweep.Finish(longRun,final,9100);
            ok(strip is {Nodes.Length:20,Lines.Length:28},"八个连续视野连接十列，首尾无直接重叠");
            // The left edge was fully observed before a cropped stop. All
            // positions survive in the strip but the leftmost roads are lost.
            var firstView=SweepExampleMap(0,2);
            firstView.nodes[0].type="安全的角落";firstView.nodes[2].type="诡意行商";firstView.nodes[5].type="先行一步";
            var cropView=SweepExampleMap(0,0);cropView.nodes[0].type=firstView.nodes[0].type;
            var edgeView=SweepExampleMap(1,2);edgeView.nodes[0].type=firstView.nodes[2].type;edgeView.nodes[3].type=firstView.nodes[5].type;
            var missingRoad=SarkazMemory.Copy(firstView);
            missingRoad.nodes.ForEach(n=>n.x-=.352);
            edgeView.sweep=new PanStrip(missingRoad.nodes.ToArray(),missingRoad.edges.Where(e=>!e.Contains(0)).ToArray(),3);
            var stitched=new Run();
            foreach(var item in new[]{firstView,cropView,edgeView})
                stitched.Steps.Add(new Step(item.time,"",1,"",item));
            RecallMaps.View Replay()=>RecallMaps.Project(stitched,RecallMaps.Frames(stitched),2);
            string unchanged=JsonSerializer.Serialize(stitched);
            var rejoined=Replay();
            ok(rejoined.Map.nodes.Count==7&&rejoined.Map.edges.Count==9&&rejoined.Geometry?.edges.Count==9&&
               JsonSerializer.Serialize(stitched)==unchanged,"短暂停顿漏线，按整片锚点补回已见道路，不改档");
            cropView.nodes[0].type="不期而遇";
            ok(Replay().Map.edges.Count==5,"中间裁切点名冲突不恢复");
            cropView.nodes[0].type=firstView.nodes[0].type;
            firstView.edges.Add(new[]{2,6});
            ok(Replay().Map.edges.Count==5,"不连接两个都有道路的点");
            firstView.edges.RemoveAt(firstView.edges.Count-1);
            firstView.time=edgeView.time.AddSeconds(-21);
            ok(Replay().Map.edges.Count==5,"不跨过期画面补路");
            firstView.time=cropView.time;
            firstView.floor=2;
            ok(Replay().Map.edges.Count==5,"不跨层补路");
            var raw=JsonSerializer.Serialize(run);
            Nav(0);paint("floor-route",1366,768);
            tap("规划路线");paint("floor-start",1100,670);
            tap("原视野");paint("original-frame",1366,768);
            tap("本层合图 · 10 格");paint("floor-restored",1366,768);
            ok(JsonSerializer.Serialize(run)==raw,"合图规划和原视野来回切换不改档");
            var lanes=Drag(0,0);var panned=Drag(0,-.018);
            foreach(var lane in new[]{lanes,panned}){
                lane.nodes.ForEach(n=>n.type="诡秘的预感");
                lane.edges=new(){new[]{0,2},new[]{1,3}};
            }
            ok(FloorUnion.Align(panned,lanes)==null&&FloorUnion.Align(panned,lanes,true) is double motion&&
               Math.Abs(motion+.018)<.0001,"短时平移可追踪两条平行边，离散直线不凭空接图");
            ok(!FloorSweep.Settled(lanes,panned)&&FloorSweep.Settled(lanes,lanes),"静止和小幅横移有别");
            var single=Drag(0,-.015);single.nodes[2].type="安全的角落";
            ok(FloorUnion.Align(single,Drag(0,0),true)==null,"滚动时也不拼同位置节点冲突");
        }finally{example=originalExample;learnMaps=oldLearn;}
    }
}
