namespace Tide;
public sealed partial class Shell {
    // Generated geometry. No capture, sample files or personal history.
    void CheckAutoFloor(Action<bool,string> ok,Action<string,int,int> paint,Action<string> tap){
        if(!testing||!example||target!=null)throw new InvalidOperationException();
        ok(RetryFrame(true,new InvalidOperationException()),"采集被拒时可等新帧，弃用本帧");
        ok(!RetryFrame(false,new InvalidOperationException()),"文字识别和地图处理异常不触发提前补采");
        ok(!RetryFrame(true,new OperationCanceledException())&&!RetryFrame(true,new System.IO.IOException()),
            "取消和其他异常不触发提前补采");
        db.NewRun();ResetSami();autoPrev="";reading=null;
        Board Crop(int left,int right,double x){
            var m=new Board{floor=1,template="sami",auto=true,ok=true,source="窗口 · 可见节点"};
            int[] cols={0,0,1,1,1,2,2,3,3};
            int first=Array.IndexOf(cols,left);
            for(int i=first;i<cols.Length&&cols[i]<=right;i++){
                int c=cols[i],row=i-Array.IndexOf(cols,c);
                m.nodes.Add(new(){col=c-left,row=row,x=x+(c-left)*.35,y=(c==1?.28:.36)+.17*row,
                    type=i switch{0=>"不期而遇",1=>"作战",2 or 3 or 6=>"凶戾的预感",_=>"诡秘的预感"}});
            }
            foreach(var (a,b) in new[]{(0,2),(1,3),(1,4),(2,3),(2,5),(3,5),(3,6),(4,6),(5,6),(5,7),(6,8)})
                if(a>=first&&b<first+m.nodes.Count)m.edges.Add(new[]{a-first,b-first});
            return m;
        }
        var whole=Crop(0,3,-.54);var tail=Crop(2,3,.16);var left=Crop(0,2,.18);
        tail.sweep=new PanStrip(whole.nodes.ToArray(),whole.edges.ToArray(),3);
        void Add(Board b){Change(r=>r.Take(b),false);Nav(0);}
        Add(tail);tap("地图回看");
        foreach(var b in new[]{left,Crop(2,3,.32),Crop(2,3,.17)}){
            Add(b);var view=FloorSnapshot(b);
            ok(view.Map.nodes.Count==9&&view.Map.edges.Count==11&&view.Map.nodes.Select(n=>n.col).Distinct().Count()==4&&
               view.Map.edges.Count(e=>SamiLinks.IsVertical(view.Map,e))==2,"左右往返后自动保留四列与两条纵路");
            ok(deskRecall?.Follow==true&&deskRecall.Selected==b,"打开回看时自动跟随");
            ok(view.Map.nodes.Take(b.nodes.Count).Select(n=>n.type).SequenceEqual(b.nodes.Select(n=>n.type)),"当前视野索引不变");
        }
        paint("continuous",1366,768);tap("上一张");var pinned=deskRecall?.Selected;
        Add(Crop(2,3,.19));ok(deskRecall?.Selected==pinned&&deskRecall?.Follow==false,"手动翻看期间不跳页");
        var saved=JsonSerializer.Serialize(run);
        tap("最新");ok(deskRecall is {Follow:true}&&deskRecall.Selected==run.Map,"最新恢复自动跟随");
        tap("查看单张");ok(deskRecall?.Follow==false&&!deskRecall.Joined,"保留原视野");
        tap("最新");tap("返回地图");
        ok(JsonSerializer.Serialize(run)==saved,"跟随与翻看不改记录");
        var endPair=Crop(2,3,.16);
        endPair.nodes.RemoveAt(3);endPair.nodes.RemoveAt(1);
        endPair.nodes[1].type="失与得";endPair.edges.Clear();endPair.edges.Add(new[]{0,1});
        Add(endPair);var beforeHold=JsonSerializer.Serialize(run);paint("short-main",1366,768);
        bool Seen(string s)=>ThemeElements<TextBlock>(page.Child).Any(t=>t.Text.Contains(s));
        ok(Seen("当前位置待确认")&&Seen("最新视野")&&Seen("上次合图"),"普通地图直接区分两次视野");
        tap("原视野");ok(!Seen("当前位置待确认"),"允许手动返回最新两点");
        tap("地图回看");paint("short",1366,768);
        var reviewFrames=RecallMaps.Frames(run);
        int newest=reviewFrames.Length-1,older=RecallMaps.PriorSweep(run,reviewFrames,newest);
        var over=RecallMaps.EarlierOverview(run,reviewFrames,newest,older);
        ok(over is {Geometry:null,Map.nodes.Count:>=4}&&over.Map.nodes.All(n=>!n.current)
            &&!ThemeElements<Button>(page.Child).Any(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="整层路线"),
            "旧合图清除当前位置和可操作路线");
        var isolated=reviewFrames.ToArray();
        var island=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(endPair))!;
        island.floor=8;isolated[newest]=isolated[newest] with{Map=island};
        ok(RecallMaps.PriorSweep(run,isolated,newest)<0&&RecallMaps.EarlierOverview(run,isolated,newest,older)==null,
            "独立区域不借常规层合图");
        ok(Seen("当前位置待确认")&&deskRecall is {HeldOverview:true}&&FloorSnapshot(endPair).Map.nodes.Count==2,
           "窄视野只在回看附上旧图，实时路线不冒用旧位置");
        tap("查看单张");ok(!Seen("当前位置待确认")&&deskRecall is {Joined:false},"可检查未拼入的原始画面");
        tap("恢复跟随");ok(Seen("当前位置待确认")&&deskRecall is {Follow:true},"可恢复自动跟随");
        ok(JsonSerializer.Serialize(run)==beforeHold,"保留上次合图不改本局");
        var nextFloor=Crop(2,3,.19);nextFloor.floor=2;Add(nextFloor);
        ok(!Seen("当前位置待确认")&&deskRecall?.Selected==nextFloor,"切层立即撤下旧合图");
        tap("返回地图");
        var last=Crop(2,3,.2);
        var wrong=Crop(2,3,.2);wrong.nodes[0].type="作战";
        var lost=Crop(2,3,.2);lost.edges.RemoveAt(0);
        var repeated=Crop(2,3,.2);repeated.nodes.AddRange(Crop(2,3,1.1).nodes);
        repeated.edges.AddRange(last.edges.Select(e=>new[]{e[0]+4,e[1]+4}));
        ok(FloorUnion.PlaceInside(repeated,last)==null&&FloorUnion.PlaceInside(whole,lost)==null&&
           FloorUnion.PlaceInside(whole,wrong)==null,"拒绝重复平移、缺线及冲突节点");
        int Project(Board stop){
            var demo=new Run();demo.Take(tail);demo.Take(stop);var end=Crop(2,3,.19);demo.Take(end);
            var frames=RecallMaps.Frames(demo);return RecallMaps.Project(demo,frames,frames.Length-1).Map.nodes.Count;
        }
        var other=Crop(0,2,.2);other.floor=2;
        var file=Crop(0,2,.2);file.source="导入 · 可见节点";
        ok(Project(other)==4&&Project(file)==4&&Project(wrong)==4,"换层、手动导入、冲突截断旧图");
        var fragment=Crop(2,3,.20);fragment.edges.RemoveAll(e=>e.Contains(2)||e.Contains(3));
        ok(SamiFragment.Partial(tail,fragment)&&!SamiFragment.Partial(tail,last)&&
           !SamiFragment.Partial(other,fragment)&&!SamiFragment.Partial(tail,Crop(2,2,.16)),
           "同层横线全失时保护已有路线，不误拦完整图、跨层或单列");
        var room=Catalog.Stages.First(s=>s.kind=="普通"&&SamiMemory.InRegion(s,4));
        Board Revealed(bool before){
            var b=new Board{ok=true,auto=true,template="sami",floor=4,source="窗口 · 可见节点"};
            string[] names={"作战","先行一步","作战","作战",before?"作战":room.name,"树篱之途","紧急作战","作战"};
            for(int i=0;i<names.Length;i++){
                int col=(i+1)/3,row=i<2?i:(i-2)%3;
                b.nodes.Add(new(){col=col,row=row,x=.08+.35*col+(before?.26:0),
                    y=(i<2?.53:.28)+.17*row,type=names[i]});
            }
            foreach(var (u,v) in new[]{(0,4),(2,3),(2,5),(3,4),(3,6),(4,7),(5,6)})b.edges.Add(new[]{u,v});
            if(before){
                b.nodes.Add(new(){col=-1,row=0,x=-.01,y=.36,type="作战"});
                b.edges.Add(new[]{8,0});b.edges.Add(new[]{1,4});
            }
            return b;
        }
        var strip=Revealed(true);var current=Revealed(false);
        ok(FloorUnion.AfterReveal(strip,current) is {Map.nodes.Count:9,Map.edges.Count:9} restored&&
           restored.Map.nodes[4].type==room.name&&strip.nodes[4].type=="作战","靠边裁切保留已见路线，只细化当前作战关名");
        current.edges.RemoveAt(2);
        ok(FloorUnion.AfterReveal(strip,current)==null,"内部缺路不沿用揭示前的路线");
        current=Revealed(false);current.nodes[6].type="不期而遇";
        ok(FloorUnion.AfterReveal(strip,current)==null,"关名以外的节点冲突拒绝沿用");
    }
}
