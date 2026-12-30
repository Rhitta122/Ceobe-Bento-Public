namespace Tide;
public sealed partial class Shell {
    // Generated maps only. Exercise the actual journal notifications, desktop
    // viewer and independent Tab viewer, including a replay-only append.
    void CheckRecallSweep(Action<bool,string> ok,Action<string,int,int> paint,Action<string> tap){
        if(!testing||!example||target!=null)throw new InvalidOperationException("仅限隔离演示档");
        db.NewRun();ResetSami();ResetStory();ResetGarden();deskRecall=hudRecall=null;
        if(Catalog.Sarkaz)run.Sarkaz??=new();
        var origin=new DateTime(2026,12,17,18,12,30);
        Board Sample(int p,int sec){
            var b=Catalog.Sami?SweepExampleMap(p,p+2):AtlasWindow(p);
            b.observed=true;b.time=origin.AddSeconds(sec);
            return b;
        }
        void Add(Board b)=>Change(r=>r.Take(b),false);
        bool Seen(string text)=>ThemeElements<TextBlock>(page.Child).Any(b=>b.Text.Contains(text));
        var first=Sample(0,0);var middle=Sample(1,1);var last=Sample(2,2);
        Add(first);Nav(0);tap("地图回看");Add(middle);
        ok(deskRecall is {Follow:true}&&deskRecall.Selected==middle,"首张后无需手动打开下一张");
        tap("上一张");Add(last);
        ok(deskRecall is {Follow:false}&&deskRecall.Selected==first,"明确翻页不被新图抢走");
        tap("最新");
        ok(deskRecall is {Follow:true}&&deskRecall.Selected==last,"最新恢复跟随");
        paint("auto-recall",1366,768);
        tap("＋");ok(deskRecall is {Follow:false}&&Seen("暂停跟随"),"缩放立即暂停，可直接恢复");
        tap("最新");
        var extra=Sample(2,3);
        Change(r=>r.Steps.Add(new Step(extra.time,"仅供回看",extra.floor,""){glimpse=extra}),false);
        ok(deskRecall is {Follow:true}&&deskRecall.Selected==extra&&run.Map==last,"仅回看补录也会刷新，规划地图保持原样");
        tap("返回地图");
        Demo();TogglePanel("地图");tap("地图回看");
        var another=Sample(2,4);
        Add(another);
        ok(hudRecall is {Follow:true}&&hudRecall.Selected==another,"Tab 独立跟随新图");
        tap("上一张");var pinned=hudRecall?.Selected;
        Add(Sample(2,5));
        ok(hudRecall is {Follow:false}&&hudRecall.Selected==pinned,"Tab 手动翻页保持原位置");
        tap("返回地图");TogglePanel("地图");Demo();
        if(!Catalog.Sarkaz)return;
        db.NewRun();ResetStory();run.Sarkaz??=new();
        first=Sample(0,0);middle=Sample(1,1);last=Sample(2,2);
        last.MindMap!.Meter=new Mind(2,3,10);last.MindMap.Visited.Add(0);
        last.MindMap.Prices.Add(3);last.MindMap.Selected=2;
        Add(first);Add(middle);Add(last);Nav(0);tap("地图回看");
        var crop=Sample(2,3);
        crop.nodes=crop.nodes.Where(n=>n.col==1).ToList();
        foreach(var n in crop.nodes)n.col=0;
        crop.edges.Clear();crop.MindMap!.Selected=0;
        Add(crop);
        var frames=RecallMaps.Frames(run);int newest=frames.Length-1;
        var saved=JsonSerializer.Serialize(run);
        var prior=RecallMaps.PriorSweep(run,frames,newest);
        var old=RecallMaps.EarlierOverview(run,frames,newest,prior);
        ok(prior==newest-1&&old is {Map.nodes.Count:10,Map.edges.Count:13,Map.Here:null,Map.auto:false,Geometry:null}&&
           old.Map.MindMap is {Selected:-1,Visited.Count:0,Prices.Count:0,Meter.Ideas:null}&&
           old.Map.resources.Count==0&&old.Map.savedGold==null,"旧合图只取十格十三线，清除人物、构想、票价与足迹");
        ok(deskRecall is {Follow:true,HeldOverview:true}&&deskRecall.Selected==crop&&Seen("上次合图")&&Seen("当前位置待确认")&&
            !ThemeElements<Button>(page.Child).Any(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="整层路线")&&
            RecallMaps.Project(run,frames,newest).Map==crop&&run.Map==crop,"残列单独保存，不接管路线或伪造现场");
        paint("story-column",1366,768);paint("story-column-small",960,580);
        tap("查看单张");ok(deskRecall is {Joined:false,HeldOverview:false}&&!Seen("当前位置待确认"),"原视野可核");
        tap("恢复跟随");ok(deskRecall is {Follow:true,HeldOverview:true},"恢复上次合图");
        ok(JsonSerializer.Serialize(run)==saved,"回看与切换未改记录");
        void Reject(Action<Board> edit,string why){
            var f=frames.ToArray();var bad=SarkazMemory.Copy(crop);edit(bad);
            f[newest]=f[newest] with{Map=bad};
            ok(RecallMaps.PriorSweep(run,f,newest)<0&&RecallMaps.EarlierOverview(run,f,newest,prior)==null,why);
        }
        Reject(b=>b.nodes[1].type=b.nodes[0].type,"两个同名节点不能定位");
        int Resumed(int end,bool changed){
            var state=new SarkazMemory();
            Board Full(int i){
                var b=Sample(i,0);b.MindMap!.Meter=new Mind(2,3,10);return b;
            }
            var patch=Full(0);patch.nodes=patch.nodes.Take(2).ToList();patch.edges.Clear();
            if(changed)patch.MindMap!.Meter=new Mind(3,3,10);
            state.Observe(Full(0),run,100);
            state.Observe(Full(0),run,400);
            state.Observe(patch,run,1200);
            state.Observe(patch,run,1500);
            state.Observe(Full(1),run,end-300);
            var found=state.Observe(Full(1),run,end);
            return found.Map?.nodes.Count??0;
        }
        ok(Resumed(2200,false)==8,"短时残列不覆盖完整参考，回到地图恢复接续");
        ok(Resumed(6200,false)==6&&Resumed(2200,true)==6,"残列不延长锚点寿命，不跨余额变化");
        Reject(b=>b.floor=3,"不同区域不得保留");
        Reject(b=>b.MindMap!.UiMode=820,"不同缩放不得保留");
        Reject(b=>b.MindMap!.Changed=true,"刷新改格不得保留");
        Reject(b=>b.rewrite=true,"改写后不得保留");
        Reject(b=>b.MindMap!.Unclear.Add(1),"模糊单列不得保留");
        Reject(b=>b.nodes[0].type="险路恶敌","名称冲突不得保留");
        Reject(b=>b.time=origin.AddMinutes(1),"超时不得保留");
        Reject(b=>b.source="截图导入","导入不得保留");
        var repeat=SarkazMemory.Copy(crop);repeat.time=origin.AddSeconds(4);Add(repeat);
        ok(deskRecall is {HeldOverview:true},"连续相同残列可保留");
        var changed=SarkazMemory.Copy(crop);changed.MindMap!.Changed=true;Add(changed);
        var later=SarkazMemory.Copy(crop);later.time=origin.AddSeconds(6);Add(later);
        ok(deskRecall is {HeldOverview:false}&&deskRecall.Selected==later,"不跨刷新串接两次残列");
        Add(last);var next=Sample(0,7);next.floor=3;Add(next);
        ok(deskRecall is {HeldOverview:false}&&deskRecall.Selected==next&&!Seen("当前位置待确认"),"切区立即撤旧图");
        tap("返回地图");
        // Two identical labels alone still cannot be aligned. With the
        // observed current tile and two roads, keep an older overview
        // available without turning its extra cells into live observations.
        db.NewRun();ResetStory();run.Sarkaz??=new();deskRecall=hudRecall=null;
        Board Strip(int lo,int hi,int sec){
            var b=new Board{observed=true,ok=true,auto=true,source="窗口识别",floor=2,
                time=origin.AddSeconds(sec),template="sarkaz",
                MindMap=new(){UiMode=1020,Meter=new Mind(2,14,30)}};
            int[][] symbols={new[]{13},new[]{3,3},new[]{1,3,1},new[]{1,2,6},new[]{12}};
            int[] firstSpot=new int[5];
            for(int c=lo;c<=hi;c++){
                firstSpot[c]=b.nodes.Count;
                for(int j=0;j<symbols[c].Length;j++){
                    int row=4-symbols[c].Length+2*j;
                    b.nodes.Add(new(){col=c-lo,row=row,x=(c-lo+.5)/(hi-lo+1),y=.2+.085*row,
                        type=SarkazData.Name(symbols[c][j])});
                }
            }
            void EdgeAt(int c,int a,int dc,int z){
                if(c>=lo&&c+dc<=hi)b.edges.Add(new[]{firstSpot[c]+a,firstSpot[c+dc]+z});
            }
            EdgeAt(0,0,1,0);EdgeAt(0,0,1,1);EdgeAt(1,0,0,1);EdgeAt(1,0,1,0);
            EdgeAt(1,1,1,0);EdgeAt(1,1,1,1);EdgeAt(1,1,1,2);EdgeAt(2,0,0,1);
            EdgeAt(2,0,1,0);EdgeAt(2,0,1,1);EdgeAt(2,1,1,1);EdgeAt(2,2,1,2);
            EdgeAt(3,0,0,1);EdgeAt(3,1,0,2);
            for(int j=0;j<3;j++)EdgeAt(3,j,1,0);
            return b;
        }
        var extent=Strip(0,4,0);var steady=Strip(1,3,8);var detail=Strip(0,1,12);
        detail.nodes[0].current=true;detail.MindMap!.Selected=2;
        Add(extent);Add(steady);Nav(0);tap("地图回看");Add(detail);
        var cuts=RecallMaps.Frames(run);int end=cuts.Length-1;
        var snap=JsonSerializer.Serialize(run);
        var past=RecallMaps.EarlierOverview(run,cuts,end,end-1);
        ok(end==2&&past is {Map.nodes.Count:10,Map.edges.Count:17,Map.Here:null,Map.auto:false,Geometry:null}&&
           past.Map.MindMap is {Selected:-1,Meter.Ideas:null,Prices.Count:0,Visited.Count:0}&&
           RecallMaps.Project(run,cuts,end).Map==detail&&run.Map==detail,"详情还原为只读历史，现场三格和所选不变");
        ok(deskRecall is {HeldOverview:true,Follow:true}&&Seen("仅回看旧路线")&&
           !ThemeElements<Button>(page.Child).Any(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="整层路线"),
           "两列旧图不提供当前路线规划");
        paint("story-detail-held",1366,768);paint("story-detail-small",960,580);
        tap("查看单张");ok(deskRecall is {Joined:false,HeldOverview:false}&&run.Map!.Here!=null&&
           run.Map.MindMap!.Selected==2,"单张显示所在格和选择");
        paint("story-detail-now",1366,768);
        tap("恢复跟随");ok(deskRecall is {HeldOverview:true}&&JsonSerializer.Serialize(run)==snap,"切回跟随不改数据");
        void NoHold(Action<Board> change,string label){
            var f=cuts.ToArray();var bad=SarkazMemory.Copy(detail);bad.observed=true;change(bad);f[end]=f[end] with{Map=bad};
            ok(RecallMaps.EarlierOverview(run,f,end,end-1)==null,label);
        }
        NoHold(b=>b.MindMap!.Selected=-1,"无选中标志不覆盖地图");
        NoHold(b=>b.MindMap!.Selected=0,"选中自身不沿用历史");
        NoHold(b=>b.nodes[0].current=false,"未定位脚下不沿用两列");
        NoHold(b=>b.MindMap!.Changed=true,"换牌不沿用两列");
        NoHold(b=>b.MindMap!.Unclear.Add(1),"看不清一格时不沿用两列");
        NoHold(b=>b.MindMap!.Meter=new Mind(2,15,30),"负荷变化不沿用两列");
        NoHold(b=>b.MindMap!.Meter=new Mind(null,14,30),"构想缺失不沿用两列");
        NoHold(b=>b.MindMap!.Prices.Add(1),"有报价不沿用两列");
        NoHold(b=>b.edges.RemoveAt(2),"竖向标志改变不沿用两列");
        NoHold(b=>b.edges.RemoveAt(0),"缺分支不沿用两列");
        NoHold(b=>b.nodes[0].type="作战","完全不同的邻格不沿用");
        NoHold(b=>b.nodes[1].manual=true,"手改不沿用两列");
        NoHold(b=>b.MindMap!.UiMode=1080,"模式变化不沿用两列");
        NoHold(b=>b.time=origin.AddSeconds(13.501),"超过五秒半不延长历史");
        NoHold(b=>b.time=origin.AddSeconds(8),"同一时刻不能充作新观察");
        NoHold(b=>b.storyBreak=true,"换窗或换牌边界不沿用");
        NoHold(b=>b.floor=3,"另一层的同名格不沿用");
        NoHold(b=>b.source="截图导入","截图不沿用两列");
        Demo();TogglePanel("地图");tap("地图回看");
        ok(hudRecall is {HeldOverview:true,Follow:true},"Tab 独立跟随详情前的整图");
        tap("查看单张");ok(hudRecall is {HeldOverview:false}&&deskRecall is {HeldOverview:true},
            "切换 Tab 不改变主窗回看模式");
        tap("返回地图");TogglePanel("地图");Demo();tap("返回地图");
        // Opening a drawer after a pan can hide all but one identically
        // labelled column. It may hold the drawing, never a live position.
        db.NewRun();ResetStory();run.Sarkaz??=new();deskRecall=hudRecall=null;
        Board LastPan(bool repeat){
            var p=new Board{observed=true,ok=true,auto=true,source="窗口识别",floor=4,template="sarkaz",
                time=origin.AddSeconds(21),MindMap=new(){Captured=true,UiMode=820,Meter=new Mind(3,31,30)}};
            int[][] ids={new[]{3,3,3},new[]{4,6,5},new[]{1,2,1},repeat?new[]{3,3,3}:new[]{1,1,2}};
            var all=new List<AtlasCell>();var paths=new List<int[]>();
            for(int j=0;j<ids.Length;j++)for(int i=0;i<3;i++){
                var sym=SarkazData.Name(ids[j][i]);
                all.Add(new(j,2*i+1,sym));
                if(j>0)paths.Add(new[]{(j-1)*3+i,3*j+i});
                if(j==3)continue;
                p.nodes.Add(new(){col=j,row=2*i+1,type=sym,x=.11+.35*j,y=.28+i/6d});
                if(j>0)p.edges.Add(new[]{(j-1)*3+i,3*j+i});
            }
            p.atlas=new(all.ToArray(),paths.ToArray());return p;
        }
        var recent=LastPan(false);var drawer=SarkazMemory.Copy(recent);
        drawer.observed=true;drawer.time=recent.time.AddSeconds(2);drawer.atlas=null;
        drawer.nodes.RemoveRange(3,6);drawer.edges.Clear();drawer.MindMap!.Selected=1;
        foreach(var n in drawer.nodes)n.x=.31;
        Add(recent);Nav(0);tap("地图回看");Add(drawer);
        var same=RecallMaps.Frames(run);var stableCopy=JsonSerializer.Serialize(run);
        var held=RecallMaps.EarlierOverview(run,same,1,0);
        ok(same.Length==2&&RecallMaps.PriorSweep(run,same,1)==0&&
           held is {Map.nodes.Count:12,Map.edges.Count:9,Map.auto:false,Map.Here:null,Geometry:null}&&
           held.Map.MindMap is {Selected:-1,Captured:false,Meter.Ideas:null,Meter.Weight:null,Meter.Capacity:null,
               Visited.Count:0,Prices.Count:0}&&held.Map.atlas==null&&held.Map.resources.Count==0&&
           held.Map.gold==null&&held.Map.savedGold==null,
           "同名首列只保留十二格九线旧图，不借用定位和余额");
        // A single column cannot locate the player. The separate two-column
        // test above covers the drawer with an observed current tile.
        bool HeldFirstColumn()=>Seen("上次合图")&&Seen("自动跟随")&&Seen("12 格 / 9 线")&&
            Seen("3 个节点未拼入")&&Seen("当前位置待确认")&&Seen("纵移费待核")&&
            !ThemeElements<Button>(page.Child).Any(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="整层路线");
        ok(deskRecall is {HeldOverview:true,Follow:true}&&deskRecall.Selected==drawer&&HeldFirstColumn(),
           "同名首列明确显示上次合图、未拼入和位置待确认，不开放整层路线");
        ok(RecallMaps.Project(run,same,1).Map==drawer&&run.Map==drawer&&drawer.nodes.Count==3&&
           drawer.Here==null&&drawer.MindMap.Selected==1&&drawer.MindMap.Meter==new Mind(3,31,30),
           "同名首列的三格、选择和构想只取当前单张");
        paint("story-first-held",1366,768);
        tap("查看单张");
        ok(deskRecall is {HeldOverview:false,Joined:false}&&run.Map==drawer&&drawer.MindMap.Selected==1,
           "同名单列可直接查看本次三格");
        tap("恢复跟随");
        ok(deskRecall is {HeldOverview:true,Follow:true}&&HeldFirstColumn()&&stableCopy==JsonSerializer.Serialize(run),
           "恢复同名首列回看不改数据");
        void NoRepeat(Action<Board,Board> mutate,string label,bool twin=false){
            var f=same.ToArray();var prev=LastPan(twin);var d=SarkazMemory.Copy(drawer);d.observed=true;
            mutate(prev,d);f[0]=f[0] with{Map=prev};f[1]=f[1] with{Map=d};
            ok(RecallMaps.PriorSweep(run,f,1)<0&&RecallMaps.EarlierOverview(run,f,1,0)==null,label);
        }
        NoRepeat((a,c)=>{},"两处相同三格不能匹配",true);
        NoRepeat((a,c)=>c.MindMap!.Selected=-1,"无选中同名单列不跟随");
        NoRepeat((a,c)=>c.nodes[0].current=true,"同名前列有当前位置时只显示当前");
        NoRepeat((a,c)=>a.nodes[1].current=true,"不跨上一张主角位置");
        NoRepeat((a,c)=>c.MindMap!.Meter=new Mind(4,31,30),"同名单列构想变化不沿用");
        NoRepeat((a,c)=>a.MindMap!.Meter=new Mind(3,31,31),"同名单列容量变化不跟随");
        NoRepeat((a,c)=>c.MindMap!.Meter=new Mind(3,null,30),"同名单列读不清负荷不跟随");
        NoRepeat((a,c)=>c.MindMap!.Captured=false,"未验证来源的残列不跟随");
        NoRepeat((a,c)=>a.MindMap!.ManualMeter=true,"前图手改构想不跟随");
        NoRepeat((a,c)=>a.MindMap!.Selected=0,"不跨选中切换沿用同名列");
        NoRepeat((a,c)=>c.MindMap!.Changed=true,"同名首列刷新后撤回旧图");
        NoRepeat((a,c)=>c.storyBreak=true,"不跨同名首列的窗口中断");
        NoRepeat((a,c)=>c.MindMap!.Prices.Add(0),"不带入同名首列报价");
        NoRepeat((a,c)=>c.time=a.time.AddMilliseconds(3001),"同名首列不能延长展示时限");
        NoRepeat((a,c)=>c.nodes[1].x+=.035,"同名首列错位不保持");
        NoRepeat((a,c)=>c.nodes[2].y+=.07,"同名首列上下错位不保持");
        NoRepeat((a,c)=>a.edges.RemoveAt(1),"同名首列若缺离开路线就不跟随");
        NoRepeat((a,c)=>a.atlas=null,"不把单张当成同名首列的旧合图");
        NoRepeat((a,c)=>c.MindMap!.UiMode=1020,"不同缩放的同名首列不跟随");
        NoRepeat((a,c)=>c.floor=3,"另一层同名首列不跟随");
        NoRepeat((a,c)=>c.edges.Add(new[]{0,1}),"新增竖线不与同名首列匹配");
        var gap=same.ToArray();gap[1]=gap[1] with{StepIndex=gap[1].StepIndex+1};
        ok(RecallMaps.EarlierOverview(run,gap,1,0)==null,"有其他记录隔开不延用同名首列");
        Demo();TogglePanel("地图");tap("地图回看");
        ok(hudRecall is {HeldOverview:true,Follow:true}&&HeldFirstColumn()&&run.Map==drawer,"Tab 只读同名首列历史");
        StoryWindowChecks.Exercise(ok);
        tap("返回地图");TogglePanel("地图");Demo();tap("返回地图");
    }
}
internal static class StoryWindowChecks {
    // Never seed an atlas or a break flag. Exercise both capture buffers,
    // including the path where the visible viewport did not change.
    internal static void Exercise(Action<bool,string> ok){
        var origin=new DateTime(2026,1,1);
        var trace=new SarkazMemory();
        var sweep=new AtlasSweep();
        var r=new Run{Id=1,Sarkaz=new()};
        bool reroute=false;
        Board Raw(int t,int left,double x,bool alternate=false,bool detached=false){
            int count=left<0?1:3;
            var b=new Board{ok=true,auto=true,source="窗口识别",template="sarkaz",time=origin.AddMilliseconds(t),floor=4,
                MindMap=new(){Captured=true,UiMode=820,Selected=left<0?1:-1,Meter=new(3,31,30)}};
            int[] first={3,3,3,4,6,5,1,2,1,2,7,5};
            for(int col=0;col<count;col++)for(int y=0;y<3;y++){
                int c=col+Math.Max(0,left);
                int k=c==3&&alternate?8+y:first[c*3+y];
                b.nodes.Add(new(){col=col,row=1+2*y,type=SarkazData.Name(k),x=x+.343*col,y=(135+80*y)/480d});
                if(col!=0&&!(c==3&&detached))b.edges.Add(new[]{3*col+y-3,3*col+y});
            }
            if(left==1&&reroute){
                b.edges.RemoveAll(e=>e[0]==4&&e[1]==7);
                b.edges.Add(new[]{3,7});b.edges.Add(new[]{4,8});
            }
            return b;
        }
        bool Feed(Board b){
            sweep.Observe(r,b,false);
            var hit=trace.Observe(b,r,100000+(long)(b.time-origin).TotalMilliseconds);
            if(hit.Map is not {} map)return false;
            if(r.Map?.Signature()!=map.Signature()){
                sweep.Finish(r,map);r.Take(map);
            }else if(sweep.RoundTrip(r,map) is {} cut)
                r.Steps.Add(new Step(map.time,"仅回看",map.floor,""){glimpse=cut});
            return true;
        }
        bool Pan(int t,bool alt=false,bool detached=false)=>
            !Feed(Raw(t,1,.142,alt,detached))&&!Feed(Raw(t+240,1,.172,alt,detached))&&
            !Feed(Raw(t+485,0,.121))&&Feed(Raw(t+725,0,.121));
        bool Pair(int t)=>!Feed(Raw(t,-1,.313))&&Feed(Raw(t+350,-1,.313));
        bool View(int want){
            var frames=RecallMaps.Frames(r);int i=frames.Length-1;
            if(i<0||r.Map is not {nodes.Count:3,edges.Count:0,MindMap.Selected:1} live)return false;
            var before=JsonSerializer.Serialize(r);
            int previous=RecallMaps.PriorSweep(r,frames,i);
            var old=RecallMaps.EarlierOverview(r,frames,i,previous)?.Map;
            if(!ReferenceEquals(live,RecallMaps.Project(r,frames,i).Map)||before!=JsonSerializer.Serialize(r)||
               r.Sarkaz!.History.Count!=0||live.MindMap.Meter!=new Mind(3,31,30))return false;
            return want<0?previous<0&&old==null:old is {nodes.Count:12,edges.Count:9,Here:null,auto:false,
                MindMap:{Selected:-1,Prices.Count:0,Meter.Ideas:null}}&&
                old.nodes.Any(n=>n.col==3&&n.row==1&&SarkazData.Key(n.type)==want);
        }
        void Fresh(){r=new Run{Id=r.Id+1,Sarkaz=new()};trace=new();sweep=new();}
        ok(Pan(0)&&Pair(1250)&&View(2),"连续拖动后同名首列可回看原四列");
        Fresh();ok(Pan(0,true)&&Pair(1250)&&View(8),"另一套末列可独立确认");
        Fresh();ok(Pan(0,false,true)&&Pair(1250)&&View(-1),"孤立尾列不作为已拼接路线");
        Fresh();Pan(0);trace.Reset();sweep.Reset();
        ok(Pair(1250)&&View(-1),"换窗清理后不沿用先前首列");
        Fresh();Pan(0);trace=new();sweep=new();
        ok(Pair(1250)&&View(-1),"新读取器不借上次运行的合图");
        Fresh();Pan(0);trace.Prompt("open",r,100915);sweep.Reset();
        ok(Pair(1250)&&View(-1),"纵移确认隔开两次观察，未付款不记账");
        Fresh();Pan(0);bool stopped=!Feed(Raw(1100,-1,.313));trace.InterruptCapture(sweep);
        ok(stopped&&!Feed(Raw(1450,-1,.313))&&r.Steps.Count==1,"采集异常后不能和中断前的帧凑对");
        ok(Feed(Raw(1800,-1,.313))&&View(-1),"异常后两张新帧确认当前视野，不沿用断开前的历史");
        ok(Pan(2300,true)&&Pair(3400)&&View(8),"重新完整拖图后恢复独立新合图");
        foreach(bool backwards in new[]{false,true}){
            Fresh();Pan(0,backwards);trace.Reset();sweep.Reset();
            ok(Pan(980,!backwards)&&r.Steps.Last().glimpse?.atlas!=null&&Pair(2050)&&View(-1),
                "切窗后相同可见列不能掩盖相反末列 · "+(backwards?"回拖":"正拖"));
        }
        Fresh();Pan(0);trace.Reset();sweep.Reset();
        ok(Pan(980)&&Pair(2050)&&View(2),"切窗后独立重扫一致的四列允许恢复");
        Fresh();Pan(0);
        ok(Pan(980,true)&&Pair(2050)&&View(-1),"未触发换窗通知时也不能拼入相反末列");
        Fresh();Pan(0);reroute=true;
        ok(Pan(980)&&Pair(2050)&&View(-1),"相同格位的隐藏连线发生冲突，不叠加两套道路");
        reroute=false;
        bool Still(int t)=>!Feed(Raw(t,0,.121))&&Feed(Raw(t+250,0,.121));
        Fresh();Pan(0);trace.Gap(100925);sweep.Reset();
        ok(Still(1000)&&r.Steps.Count==1,"原视野缺帧后重现，不额外写入第一个重复步骤");
        trace.Gap(101450);sweep.Reset();
        ok(Still(1500)&&r.Steps.Count==1,"反复缺帧不产生重复回看");
        ok(Pair(2000)&&View(-1)&&r.Steps.Count==2,"重复视野没有核到画外道路，进入详情仍拒绝借旧图");
        Fresh();Pan(0);trace.InterruptCapture(sweep);
        ok(Still(1000)&&r.Steps.Count==1&&Pair(1500)&&View(-1),"取窗中断后仅重读相同视野不能恢复旧尾列");
        Fresh();Pan(0);trace.InterruptCapture(sweep);
        ok(Still(1000)&&r.Steps.Count==1&&Pan(1450)&&Pair(2400)&&View(2),"重复视野后独立重扫一致道路才恢复历史");
        Fresh();Pan(0);trace.InterruptCapture(sweep);
        ok(Still(1000)&&r.Steps.Count==1&&Pan(1450,true)&&Pair(2400)&&View(-1),"重复视野后若末列相反，依然拒绝借图");
    }
}
