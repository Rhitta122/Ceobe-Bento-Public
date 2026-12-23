using System.Diagnostics;
using System.Windows.Threading;
using static Tide.V2;
using I=Tide.IceIntel;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell{
    string labStage="";
    const int AnyWave=-2;
    static string LabWave(int i)=>i==AnyWave?"所有波次":i==-1?"触发分支":"第 "+(i+1)+" 波";
    internal record RouteChoice(I.Foe unit,I.Spawn spawn,int seq);
    internal static RouteChoice[] ListRoutes(I.StageData z,int wave=AnyWave,string unit="",bool includeOptions=true){
        var sorted=z.entries.SelectMany(p=>p.schedule.SelectMany(x=>x.Unroll()).Select(x=>(p,x)))
            .Where(q=>includeOptions||!q.x.Optional)
            .OrderBy(q=>q.x.Extra).ThenBy(q=>q.x.wave).ThenBy(q=>q.x.Start??double.PositiveInfinity)
            .ThenBy(q=>q.x.fragment).ThenBy(q=>q.x.index).ThenBy(q=>q.x.Instance).ThenBy(q=>q.p.id,StringComparer.Ordinal);
        return sorted.Select((q,n)=>new RouteChoice(q.p,q.x,n+1)).Where(x=>(wave==AnyWave||x.spawn.wave==wave)&&(unit==""||unit==x.unit.id)).ToArray();
    }
    internal static IceMotion[] CoPaths(I.StageData z,I.Foe p,I.Spawn s,bool conditional=false){
        if(s.Extra)return Array.Empty<IceMotion>();
        return ListRoutes(z,s.wave,"",conditional).Where(e=>e.spawn!=s&&e.spawn.fromWave.HasValue)
            .Where(e=>!s.Road||!e.spawn.Optional||e.spawn.Road)
            .Where(e=>s.group==null||e.spawn.group!=s.group||s.fragment!=e.spawn.fragment||s.index==e.spawn.index||
                s.pack!=null&&s.pack==e.spawn.pack)
            .Select(e=>new IceMotion(z,e.unit,e.spawn)).ToArray();
    }
    // All selectors and replay state belong to this panel. Nothing here changes the run.
    UIElement Practice(I.StageData z,bool game=false,int startPanel=0,IceBookmark? initial=null){
        var host=new Border{Background=C(StyleKit.Panel)};
        string resumePair="";IcePosition.Pose? pendingPose=null;
        var road=IceRoad.Applies(z)?ListRoutes(z).Where(q=>q.spawn.Road).ToArray():Array.Empty<RouteChoice>();
        int wave=AnyWave,tab=startPanel,speed=1;bool conditional=true,bundle=false;
        if(initial?.Stage.id!=z.id)initial=null;
        string filter=initial?.Unit.id??z.Primary.id;I.Spawn? previous=initial?.Spawn;
        var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(40)};
        var watch=new Stopwatch();IceRouteView? view=null;Action? redraw=null;
        void Stop(){
            timer.Stop();watch.Reset();
            view?.Clock.Pause();
        }
        host.Unloaded+=(_,_)=>Stop();
        host.IsVisibleChanged+=(_,e)=>{if(!(bool)e.NewValue){Stop();redraw?.Invoke();}};
        timer.Tick+=(_,_)=>{
            var v=view;
            if(v==null||!host.IsVisible||!v.Clock.Playing){Stop();return;}
            double dt=watch.Elapsed.TotalSeconds;watch.Restart();
            v.Clock.Tick(Math.Min(.25,dt));
            if(!v.Clock.Playing)Stop();redraw?.Invoke();
        };
        void Refresh(){
            Stop();redraw=null;
            var all=ListRoutes(z,wave,"",conditional);
            if(all.Length==0){wave=AnyWave;all=ListRoutes(z,wave,"",conditional);}
            if(all.Length==0){conditional=true;all=ListRoutes(z,wave,"",true);}
            var candidates=all.Where(q=>filter.Length==0||q.unit.id==filter).ToArray();
            if(candidates.Length==0){filter="";candidates=all;}
            var current=candidates.FirstOrDefault(e=>e.spawn==previous)??candidates[0];
            var p=current.unit;var s=current.spawn;
            int? resume=initial?.Located==true&&initial.Spawn==s?initial.Order:null;
            if(s.Extra)bundle=false;
            previous=s;initial=null;
            var graph=new IceRouteView(z,p,s){Large=true,Height=double.NaN,VerticalAlignment=VerticalAlignment.Stretch,MinHeight=150};
            view=graph;var clock=graph.Clock;clock.Speed=speed;
            if(resume.HasValue)graph.Seek(resume.Value);
            graph.Others=bundle?CoPaths(z,p,s,conditional):Array.Empty<IceMotion>();
            var state=new IceReach.Study(z,clock);graph.Study=state;
            var title=T("行进预览    /    "+z.name+"   ·   "+z.kind,16,Mint,true);
            var back=Pill(game?"收起推演":"返回关卡",()=>{
                Stop();if(game){mode="";RefreshHud();}else{labStage="";Nav(1);}
            },false,true,29);
            var pin=Pill("放进 Tab",()=>{Stop();redraw?.Invoke();PinIce(z,p,s,clock.Order,game);},false,true,29);
            pin.ToolTip="在游戏浮栏显示这条路线的位置和接下来两处参考点。实战节奏请手动校正。";
            var titleBtns=H(pin);
            if(SamiVariants.Find(z.id)!=null)titleBtns.Children.Add(MarginOf(VariantKey(z.id,game,"分支打法",Stop),M(5)));
            if(game)titleBtns.Children.Add(MarginOf(Pill("换关",()=>{Stop();iceMark=null;iceHidden=z.id;RefreshHud();},false,true,29),M(5)));
            titleBtns.Children.Add(MarginOf(back,M(5)));var titleRow=Pair(title,titleBtns);
            var options=new WrapPanel();
            var foes=all.Select(v=>v.unit).DistinctBy(t=>t.id).ToArray();
            var foeRows=foes.Select(t=>t.name+" "+t.DisplayCount).Prepend("全部敌人").ToArray();
            var waves=ListRoutes(z,AnyWave,"",conditional).Select(x=>x.spawn.wave).Distinct().Prepend(AnyWave).ToArray();
            void Opt(FrameworkElement u)=>options.Children.Add(MarginOf(u,M(0,0,6,5)));
            Opt(Pick(LabWave(wave),waves.Select(LabWave),i=>{wave=waves[i];previous=null;Refresh();},108));
            Opt(Pick(filter==""?"全部敌人":foeRows[Array.FindIndex(foes,q=>q.id==filter)+1],foeRows,i=>{filter=i==0?"":foes[i-1].id;previous=null;Refresh();},188));
            string SpawnLabel(RouteChoice q)=>$"#{q.seq}   {q.spawn.Number}  {q.unit.name}  {q.spawn.Member}  ·  {q.spawn.Scope}";
            Opt(Pick($"#{current.seq}   {s.Number}  "+(s.count>1?s.Member:s.Scope),candidates.Select(SpawnLabel),i=>{previous=candidates[i].spawn;Refresh();},168));
            Action? toggle=null;
            var group=Pill(bundle?"同波路线 ✓":"同波路线",()=>toggle?.Invoke(),bundle,true,31,8);
            group.IsEnabled=!s.Extra;Opt(group);
            Opt(Pill(conditional?"含可选 ✓":"只看固定",()=>{conditional=!conditional;previous=null;Refresh();},conditional,true,31,8));
            if(road.Length>0){
                int at=Array.FindIndex(road,r=>r.spawn==s);
                var label=at<0?(IceRoad.Holds(run)?"本局路网":"试看路网"):road.Length>1?$"路网 {at+1}/{road.Length} ›":"路网 ✓";
                var focus=Pill(label,()=>{
                    var chosen=road[(at+1)%road.Length];
                    wave=chosen.spawn.wave;filter=chosen.unit.id;previous=chosen.spawn;
                    conditional=true;bundle=true;tab=0;Refresh();
                },at>=0||IceRoad.Holds(run),true,31,8);
                focus.ToolTip="逐只查看持有路网时的额外出敌，同时叠加同波固定路线。其他条件分支不叠加。";
                Opt(focus);
            }
            var zone=graph.Exposure;
            var caption=WrapText("",12,zone.Profile?.Tint??Sub,M(0,2,0,2));
            Button? risk=null,aim=null,swap=null;
            var line=T("",14,Ink,true);var detail=WrapText("",12,Sub);var next=T("",12,Mint);
            var track=new ProgressBar{Height=7,Cursor=System.Windows.Input.Cursors.Hand,ToolTip="拖动预览进度 · 松开后保持暂停",Minimum=0,Maximum=Math.Max(.0001,clock.Length),Foreground=C(Mint),Background=C(Line),BorderThickness=M(),Margin=M(0,4,0,6)};
            var controls=new WrapPanel();var right=new Border();
            var rightTitle=new WrapPanel();
            Button play=null!,before=null!,after=null!;
            Action? read=null;
            void Seek(int i){Stop();graph.Seek(i);redraw?.Invoke();}
            void Display(){
                zone.Align();
                graph.InvalidateVisual();line.Text=clock.Summary;
                caption.Visibility=zone.Enabled?Visibility.Visible:Visibility.Collapsed;
                caption.Text=zone.Caption(graph.Study);
                if(risk?.Content is TextBlock highlight){
                    risk.Background=C(zone.Enabled?Mint:Lift);
                    highlight.Foreground=C(zone.Enabled?Bg:Ink);highlight.Text=zone.Enabled?"收起范围":"敌方范围";
                }
                if(swap?.Content is TextBlock toggle&&zone.Other is {} other){
                    swap.Visibility=zone.Enabled?Visibility.Visible:Visibility.Collapsed;
                    toggle.Text="改看"+other.Title;caption.Foreground=C(zone.Profile?.Tint??Sub);
                }
                if(aim?.Content is TextBlock choice){
                    aim.Visibility=zone.Tracks?Visibility.Visible:Visibility.Collapsed;
                    aim.IsEnabled=zone.Center!=null&&!clock.Playing;
                    choice.Text=zone.Targeted?"清除假设":zone.Aiming?"取消选格":"假设目标";
                }
                detail.Text=graph.StyleText+"  ·  "+(clock.End?"末尾":clock.Order<0?"起始":clock.Order>=graph.Route.Steps.Length?"前往终点":$"指令 {Math.Min(clock.Order+1,graph.Route.Steps.Length)}/{graph.Route.Steps.Length}")+"   /   "+(clock.Playing?"播放中":clock.End?"结束":"已暂停");
                var upcoming=p.Immobile||clock.End?Array.Empty<IceMotion.Stop>():clock.Ahead();
                next.Text=upcoming.Length==0?(p.Immobile?"自缚 · 不推算离场时间":clock.Stops.Count==0?"未配置停留  ·  以实际接敌和阻挡为准":"后续无配置停留"):string.Join("   →   ",upcoming.Select(q=>$"{clock.Stops.IndexOf(q)+1:00}   {q.Label}"));
                track.Value=clock.Time;
                if(play.Content is TextBlock label)label.Text=clock.Playing?"暂停":clock.End?"重播":"播放";
                before.IsEnabled=clock.Order>=0;
                after.IsEnabled=!clock.End&&clock.Order<(clock.Legs.LastOrDefault()?.op??-1);
                if(tab!=1)state.Realign();
                read?.Invoke();
            }
            void Scrub(double x){
                if(track.ActualWidth<1||clock.Length<=0)return;
                Stop();clock.Scrub(x/track.ActualWidth);Display();
            }
            track.MouseLeftButtonDown+=(_,e)=>{track.CaptureMouse();Scrub(e.GetPosition(track).X);e.Handled=true;};
            track.MouseMove+=(_,e)=>{if(track.IsMouseCaptured&&e.LeftButton==System.Windows.Input.MouseButtonState.Pressed)Scrub(e.GetPosition(track).X);};
            track.MouseLeftButtonUp+=(_,e)=>{if(!track.IsMouseCaptured)return;track.ReleaseMouseCapture();Scrub(e.GetPosition(track).X);e.Handled=true;};
            redraw=Display;graph.AfterAim=Display;
            void Add(Button b)=>controls.Children.Add(MarginOf(b,M(0,0,3,3)));
            play=Pill("播放",()=>{
                if(clock.Playing)Stop();
                else{clock.Play();if(clock.Playing){watch.Restart();timer.Start();}}
                Display();
            },true,true,30,11);play.IsEnabled=clock.Length>0;
            before=Pill("上一步",()=>Seek(clock.Order-1),false,true,30,7);
            after=Pill("下一步",()=>Seek(clock.Order+1),false,true,30,7);
            Add(play);
            int[] multipliers={1,2,4,8,16,32};
            Add(Pick(speed+"×",multipliers.Select(x=>x+"×"),i=>{speed=multipliers[i];clock.Speed=speed;
                if(controls.Children[1] is Button b&&b.Content is TextBlock text)text.Text=speed+"×  ▾";
                Display();},70));
            Add(before);Add(after);
            if(clock.Stops.Count>0)Add(Pill("下次停留",()=>Seek(clock.NextStop()),false,true,30,7));
            Add(Pill("重置",()=>Seek(-1),false,true,30,7));
            if(zone.Profile!=null){
                risk=Pill("敌方范围",()=>{zone.Switch();Display();},false,true,30,7);
                risk.ToolTip=zone.Profile.Title+"。跟随所选路线，按配置参数与格心距离显示，不计算实际命中。";
                Opt(risk);
                if(zone.Other!=null){
                    swap=Pill("改看"+zone.Other.Title,()=>{zone.Swap();Display();},false,true,30,6);
                    swap.ToolTip="切换两种作用范围，阶段和技能释放需由实战确认。";
                    Opt(swap);
                }
                if(zone.Profile.TakesPoint){
                    aim=Pill("假设目标",()=>{
                        if(zone.Targeted)zone.Clear();
                        else{graph.BeforeAim?.Invoke();zone.Choose();}
                        Display();
                    },false,true,30,6);
                    Opt(aim);
                }
            }
            var legend=WrapText("浅色高台  ·  红入口  ·  蓝保护点  ·  叉为禁放  ·  左下 A1  ·  点秒数定位",11,Sub,M(0,4));
            var lower=V(legend,track,controls,line,next,detail,caption);
            var top=V(MarginOf(titleRow,M(0,0,0,6)),options);
            var scroll=Scroll(right);var secondary=Area(rightTitle,scroll);secondary.Width=game?408:Math.Clamp(Width*.325,286,370);
            secondary.Margin=M(13,0,0,0);
            var baseRow=Pair(Area(V(),graph,lower),secondary);
            var cue=WrapText(s.Head+"   /   "+s.Scope+"   ·   "+s.Timing,12,s.Optional?Amber:Ink,M(0,0,0,6));
            top.Children.Add(cue);
            string Foot()=>bundle&&s.Road?"路网对照  ·  仅叠加本波固定路线和路网额外出敌。其余条件、随机包与触发分支另看。":
                bundle?"同波参考  ·  浅蓝为其他路线，黄色含可选分支。多个候选可能互斥，圆点仅按相对时间推算。":
                "仅预览  ·  行进与等待不会跟随游戏。点路径格手动定位，重复点同格切换到访次数。地面途经格可点选，暂停与阶段按画面核对。";
            var bottom=WrapText(Foot(),12,Muted,M(0,6,0,0));
            toggle=()=>{
                bundle=!bundle;
                graph.Others=bundle?CoPaths(z,p,s,conditional):Array.Empty<IceMotion>();
                if(group.Content is TextBlock t){t.Text=bundle?"同波路线 ✓":"同波路线";t.Foreground=C(bundle?Bg:Ink);}
                group.Background=C(bundle?Mint:Lift);bottom.Text=Foot();
                Display();
            };
            host.Child=Boxed(Area(top,baseRow,bottom),StyleKit.Panel,0,13);
            void Side(){
                zone.Clear();read=null;rightTitle.Children.Clear();graph.OnTile=null;graph.BeforeAim=null;graph.OnWait=tab==1?null:Seek;scroll.ScrollToTop();
                graph.Study=tab==1?state:null;
                legend.Text="浅色高台  ·  红入口  ·  蓝保护点  ·  叉为禁放  ·  左下 A1"+(tab==1?"  ·  点格试放":clock.Stops.Count>0&&!p.Immobile?"  ·  点秒数定位":"");
                var names=BossFilms.Cases.Any(c=>c.Data.stage==z.name)||IceExamples.List.Any(e=>e.stageId==z.id)?new[]{"次序","站位","对策","实录"}:new[]{"次序","站位","对策"};
                for(int i=0;i<names.Length;i++){int n=i;rightTitle.Children.Add(Chip(names[i],tab==i,()=>{tab=n;Side();Display();}));}
                var info=V();
                if(tab!=1)graph.OnTile=cell=>{
                    if(clock.Giant&&clock.InBody(cell))Seek(0);
                    else if(clock.Locate(cell) is int at)Seek(at);
                    else if(clock.LocateTravel(cell)){Stop();Display();}
                    else detail.Text=I.Cell(cell)+"   ·   这里没有可定位的路线指令。";
                };
                if(tab==0){
                    info.Children.Add(WrapText(p.name+"  /  "+p.Basic,13,Ink,M(0,0,0,6)));
                    info.Children.Add(WrapText(I.Hint(z,p),13,Sub));
                    if(clock.Giant)info.Children.Add(WrapText(clock.BodyHint,13,Amber,M(0,6)));
                    info.Children.Add(SpawnTotals(z,s.Road));
                    if(s.Road)RoadSequence(info,z,s);
                    else if(s.Optional)info.Children.Add(WrapText("条件出场，遇到后再核对次序。",12,Amber,M(0,5)));
                    bool hasWait=clock.Stops.Count>0;bool allSteps=false;
                    var binding=new Dictionary<Button,int>();var lines=V();var head=T("",13,Mint,true);
                    void Fill(){
                        lines.Children.Clear();binding.Clear();
                        if(hasWait&&!allSteps){
                            head.Text="配置停留   /   "+clock.Stops.Count+" 次";
                            for(int n=0;n<clock.Stops.Count;n++){
                                var q=clock.Stops[n];var label=q.hidden?$"{n+1:00}     消失中    /    {IceText(q.seconds)} 秒":$"{n+1:00}     {q.Cell}    ·    第 {q.visit} 次    /   "+(q.absolute?"段至 ":"")+IceText(q.seconds)+" 秒";
                                var b=B(label,()=>Seek(q.op),Bg,Ink,30,null,9);
                                binding[b]=q.op;b.HorizontalContentAlignment=HorizontalAlignment.Left;
                                lines.Children.Add(b);
                            }
                        }else{
                            head.Text="路线指令   /   "+graph.Route.Steps.Length;
                            for(int n=0;n<graph.Route.Steps.Length;n++){
                                int j=n;var op=graph.Route.Steps[j];
                                var text=I.Describe(op);if(p.Blink&&op.cmd=="MOVE")text="闪现至 "+I.Cell(op.at!);
                                var b=B($"{j+1:00}     {text}",()=>Seek(j),Bg,Ink,30,null,9);
                                binding[b]=j;b.HorizontalContentAlignment=HorizontalAlignment.Left;
                                lines.Children.Add(b);
                            }
                            if(lines.Children.Count==0)lines.Children.Add(WrapText("没有中途指令。请看入口和目标格。"));
                        }
                    }
                    int last=int.MinValue;
                    if(graph.Route.spread.Any(v=>v!=0))info.Children.Add(WrapText("入口有随机偏移，预览采用中心位置。",12,Sub,M(0,4)));
                    if(hasWait)info.Children.Add(MarginOf(Pair(head,Pill("切换指令",()=>{allSteps=!allSteps;Fill();last=int.MinValue;Display();},false,true,25,7)),M(0,9,0,6)));
                    else info.Children.Add(MarginOf(head,M(0,9,0,5)));
                    Fill();info.Children.Add(lines);
                    read=()=>{
                        if(last==clock.Order)return;last=clock.Order;
                        foreach(Button b in lines.Children.OfType<Button>()){
                            bool now=binding[b]==last;
                            if(now&&b.IsArrangeValid&&scroll.ViewportHeight>0){
                                double offset=b.TranslatePoint(new Point(),right).Y,top=scroll.VerticalOffset;
                                if(offset<top||offset+b.ActualHeight>top+scroll.ViewportHeight)
                                    scroll.ScrollToVerticalOffset(Math.Max(0,offset-scroll.ViewportHeight*.36));
                            }else if(now&&b.IsLoaded)b.BringIntoView();
                            b.Background=C(now?Slate:Bg);if(b.Content is TextBlock t)t.Foreground=C(now?Mint:Ink);
                        }
                    };
                }else if(tab==1){
                    graph.Study=state;
                    read=ReachPanel(info,state,graph,Display);
                }else if(tab==3){
                    bool twin=(z.id is I.Sand or I.Eternal)&&p.rank=="BOSS";
                    if(!twin&&p.id!=z.Primary.id){
                        info.Children.Add(WrapText("实录按关卡展示。切到首领路线后，可以在图上定位实录提及的参考格。",12,Sub,M(0,3,0,4)));
                        info.Children.Add(MarginOf(Pill("切到首领路线",()=>{
                            Stop();wave=AnyWave;previous=null;filter=z.Primary.id;bundle=false;Refresh();
                        },false,true,27,7),M(0,0,0,9)));
                    }
                    void LocateExample(string name){
                        if(twin){
                            // Both leaders enter the same goal from different sides. Only rebind to the
                            // verified final dwell, preserving the open comparison, never the live bookmark.
                            foreach(var choice in ListRoutes(z).Where(r=>r.unit.rank=="BOSS"&&!r.spawn.Optional)){
                                var check=new IceMotion(z,choice.unit,choice.spawn);
                                var last=check.Stops.LastOrDefault();
                                if(last==null||last.hidden||last.absolute||last.Cell!=name||last.seconds!=10)continue;
                                if(choice.unit.id==p.id&&choice.spawn==s){Seek(last.op);return;}
                                var pick=IceExamples.Pairs.FirstOrDefault(k=>k.Stage==z.id&&k.Cells.Contains(name));
                                if(pick==null)return;
                                Stop();wave=AnyWave;filter=choice.unit.id;previous=choice.spawn;bundle=false;
                                initial=new IceBookmark(z,choice.unit,choice.spawn,last.op);
                                resumePair=pick.Label;Refresh();return;
                            }
                            return;
                        }
                        if(p.id!=z.Primary.id)return;
                        var stop=clock.Stops.FirstOrDefault(x=>!x.hidden&&x.Cell==name);
                        int op=stop?.op??Array.FindIndex(clock.Route.Steps,q=>q.at!=null&&I.Cell(q.at)==name);
                        if(op>=0)Seek(op);
                    }
                    void Preview(IceReach.Study? demo){
                        if(demo!=null)Stop();
                        graph.Study=demo;
                        legend.Text=demo==null?"浅色高台  ·  红入口  ·  蓝保护点  ·  叉为禁放  ·  左下 A1"+(clock.Stops.Count>0&&!p.Immobile?"  ·  点秒数定位":""):
                            "录像试摆   "+demo.Unit?.name+"   "+I.Cell(demo.Tile!)+"  "+IceReach.Faces[demo.Direction]+"    /    "+(demo.Second.Cell==null?"蓝格为本体范围":demo.Second.Ray?"蓝格本体 · 绿框临时索敌":"蓝格选人 · 橙框仅比距离")+"，未改本局";
                        Display();
                    }
                    void ApplyPose(IceReach.Study trial){
                        Stop();state=trial;tab=1;Side();Display();
                    }
                    void Rebind(IcePosition.Pose q){
                        if(!twin||q.Resolve(z,clock) is not {} linked||q.Try(z,linked)==null||linked.Spawn==s)return;
                        Stop();wave=AnyWave;filter=linked.Foe.id;previous=linked.Spawn;
                        pendingPose=q;bundle=false;Refresh();
                    }
                    var requested=pendingPose;pendingPose=null;
                    info.Children.Add(IceCompare(z,twin||p.id==z.Primary.id?LocateExample:null,resumePair,clock,Preview,ApplyPose,Rebind,requested));
                    resumePair="";
                }else{
                    info.Children.Add(WrapText(I.Hint(z,p),14,Ink,M(0,0,0,7)));
                    void Trial(IceContact.Choice choice){
                        if(run.Done||!BossGuide.Available(run).Contains(choice.Name)||BossGuide.Rank(run,choice.Name)!=choice.Rank)return;
                        Stop();
                        var trial=new IceReach.Study(z,clock){Team=BossGuide.Available(run,true).Contains(choice.Name)};
                        trial.Select(run,choice.Name,choice.Slot);
                        if(trial.Unit==null||choice.Slot>0&&trial.Action?.slot!=choice.Slot)return;
                        state=trial;tab=1;Side();Display();
                    }
                    info.Children.Add(IceSquad(z,p,game,null,Trial));
                    info.Children.Add(Rule(10));
                    info.Children.Add(IceMechanics(z,p));
                }
                right.Child=info;
            }
            Side();Display();
        }
        Refresh();return host;
    }
}

