namespace Tide;
public sealed partial class Shell {
    static void CheckPartialChoice(Action<bool,string> ok){
        void Verify(bool value,string name)=>ok(value,"残图保留 · "+name);
        Board Pick(bool allow=true,Action<Board>? alter=null,bool automatic=false,string chosen=""){
            var temp=AtlasWindow(0);
            temp.auto=false;temp.ok=false;temp.source="局部回看";temp.template="floor-2-example";
            alter?.Invoke(temp);
            return BlackFrames.SelectReading(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new {
                ok=true,auto=automatic,floor=2,template=chosen,message="手动读数",replay=temp
            }),allow);
        }
        bool Ignored(Action<Board> edit)=>Pick(alter:edit).message=="手动读数";
        var seen=Pick();
        Verify(!seen.ok&&!seen.auto&&seen is {source:"局部回看",floor:2}&&seen.nodes.Count==12&&seen.edges.Count==17,"只接已配准的局部道路");
        Verify(Pick(false).message=="手动读数","手动读取保留原图");
        Verify(Pick(automatic:true).message=="手动读数","自动地图优先");
        Verify(Pick(chosen:"floor-2-03").message=="手动读数","保留已有构型");
        Verify(Ignored(x=>x.floor=4),"楼层冲突拒绝");
        Verify(Ignored(x=>x.template="floor-4-03"),"模板楼层冲突拒绝");
        Verify(Ignored(x=>x.nodes.ForEach(n=>n.current=false)),"缺人拒绝");
        Verify(Ignored(x=>x.nodes[0].current=true),"双人拒绝");
        Verify(Ignored(x=>x.edges.RemoveRange(4,13)),"线不足拒绝");
        Verify(Ignored(x=>x.edges.Add(new[]{0,11})),"跨区假线拒绝");
        Verify(Ignored(x=>x.edges.Add(x.edges[0])),"重复线拒绝");
        Verify(Ignored(x=>x.rewrite=true),"不接改写");
        Verify(Ignored(x=>x.observed=true),"不能作为训练证据");
        Verify(Ignored(x=>x.auto=true),"不能提升为路线");
        Verify(Ignored(x=>x.gold=9),"不能携带余额");
        Verify(Ignored(x=>x.resources["希望"]="4"),"不能携带资源");
        Verify(Ignored(x=>x.inferred.Add(new[]{0,2})),"不补推测边");
    }
    static Board AtlasWindow(int left,bool sky=false){
        bool sea=Catalog.Topic=="blackflow";
        int width=sky?5:sea?4:3,height=sky||sea?3:2;
        var b=new Board{ok=true,auto=true,source="窗口识别",floor=sky?9:2,
            template=sea?"atlas-example":Catalog.Topic};
        if(Catalog.Sui)b.Garden=new(){Mode=854};
        if(Catalog.Sarkaz)b.MindMap=new(){UiMode=854};
        string[] labels={"作战","不期而遇","失与得","诡意行商","紧急作战","安全的角落","得偿所愿","命运所指"};
        for(int c=0;c<width;c++)for(int j=0;j<height;j++){
            int p=c+left,i=b.nodes.Count;bool start=sky&&p==3&&j==1;
            if(start)b.Garden!.Origin=i;
            b.nodes.Add(new Spot{col=sky?p:c,row=sky?j+1:sea?j:2*j+2,x=(c+.5)/width,y=(j+.5)/height,
                type=sky?(start?"起点":GardenData.Inner[(p*3+j)%9]):labels[(p*3+j+(p==0?2:0))%labels.Length],current=!sky&&j==0&&c==1});
            if(c>0)b.edges.Add(new[]{i-height,i});
            if(j>0)b.edges.Add(new[]{i-1,i});
        }
        return b;
    }
    internal void PreviewAtlas(){
        if(!example||Catalog.Sami)return;
        if(run.Map?.source!="窗口识别")for(int i=0;i<3;i++)run.Take(AtlasWindow(i));
        if(run.Map is {} last)SetRecall(false,new RecallCursor(run,last));
    }
    void CheckAtlas(Action<bool,string> ok,Action<string,int,int> paint,Action<string> tap,string folder,string[] args){
        if(Catalog.Sami)return;
        ok(testing&&example&&target==null,"隔离演示档");
        bool sea=Catalog.Topic=="blackflow";
        Board Copy(Board b)=>SarkazMemory.Copy(b);
        void Fresh(){
            db.NewRun();if(Catalog.Sui)ResetGarden();if(Catalog.Sarkaz){ResetStory();run.Sarkaz??=new();}
            atlasSweep.Reset();autoPrev=lastMap="";reading=null;deskRecall=hudRecall=null;Nav(0);
        }
        void Feed(Board? b){
            if(Catalog.Sarkaz){
                // A separate observation must use a distinct monotonic tick.
                // Sleep(3) can wake in the same OS clock interval.
                long before=Environment.TickCount64;
                if(!System.Threading.SpinWait.SpinUntil(()=>Environment.TickCount64>before,1000))
                    throw new TimeoutException("模拟拖动的系统时钟没有前进");
            }
            bool part=b?.source=="局部回看";
            Apply(new Reading(part?null:b,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),b?.floor??0,1280,720)
                {Glimpse=part?b:null},false,false);
        }
        RecallMaps.View Last(Run r){
            var list=RecallMaps.Frames(r);
            if(list.Length==0)throw new InvalidOperationException("没有确认地图 "+Catalog.Topic);
            return RecallMaps.Project(r,list,list.Length-1);
        }
        string Roads(Board b){
            string Code(int i)=>b.nodes[i].col.ToString()+b.nodes[i].row;
            return string.Join(" ",b.edges.Select(e=>string.Concat(e.Select(Code).OrderBy(x=>x))).OrderBy(s=>s));
        }
        if(args.Contains("forest-scout")&&sea){Fresh();CheckForestScout(ok,paint,tap,folder);return;}
        if(args.Contains("label-audit")&&sea){
            foreach(string file in Directory.EnumerateFiles(args.Last(),"*.png").OrderBy(v=>v)){
                var reading=Task.Run(()=>SamiScale.ReadAsync(LocalVision.Load(file),0,false)).GetAwaiter().GetResult();
                File.AppendAllText(Path.Combine(folder,"observations.jsonl"),JsonSerializer.Serialize(
                    new{file=Path.GetFileName(file),reading.Message,board=reading.Map??reading.Glimpse})+"\n");
            }
            ok(File.Exists(Path.Combine(folder,"observations.jsonl")),"已输出逐帧识别结果供盲标比对");
            return;
        }
        if(args.Contains("field")||args.Contains("samples")||args.Contains("records")){
            string sampleDir=Path.Combine(args.Last(),Catalog.Sui?"garden-frames":Catalog.Sarkaz?"story-alt":args.Contains("wider")?"sea-wide":"sea-frames");
            if(args.Contains("field"))sampleDir=args.Last();
            Fresh();
            void Observe(string file,Board? candidate,string msg,Reading? exact=null){
                File.AppendAllText(Path.Combine(folder,"observations.jsonl"),JsonSerializer.Serialize(new{file,msg,board=candidate})+"\n");
                if(exact!=null)Apply(exact,false,false);else Feed(candidate);
                var list=RecallMaps.Frames(run);
                var v=list.Length==0?null:Last(run);
                if(args.Contains("field"))File.AppendAllText(Path.Combine(folder,"snap.jsonl"),JsonSerializer.Serialize(new{file,count=list.Length,views=v?.Count,view=v?.Map})+"\n");
                File.AppendAllText(Path.Combine(folder,"projection.tsv"),$"{file}\t{list.Length}\t{v?.Count}\t{v?.Map.nodes.Count}\t{v?.Map.edges.Count}\t{(v==null?"":Roads(v.Map))}\n");
            }
            if(args.Contains("samples")||args.Contains("field")&&!args.Contains("records")){
                foreach(var file in Directory.EnumerateFiles(sampleDir,args.Contains("field")?"BV*.png":"*.png").OrderBy(f=>f)){
                    var result=Task.Run(()=>SamiScale.ReadAsync(LocalVision.Load(file),0,false)).GetAwaiter().GetResult();
                    if(args.Contains("field")&&(result.Map??result.Glimpse) is {} image&&
                        int.TryParse(Path.GetFileNameWithoutExtension(file).Split('-').Last(),out int tenth))
                        image.time=DateTime.Today.AddMilliseconds(tenth*100L);
                    Observe(Path.GetFileName(file),result.Map??result.Glimpse,result.Message,args.Contains("field")?result:null);
                }
            }else foreach(string line in File.ReadLines(Path.Combine(args.Last(),Catalog.Topic+".jsonl"))){
                var j=JsonDocument.Parse(line).RootElement;
                Observe(j.GetProperty("file").GetString()!,j.GetProperty("board").Deserialize<Board>(),"");
            }
            var merged=Last(run);var chart=merged.Map;
            if(args.Contains("field")&&Catalog.Sui){
                var snapshots=RecallMaps.Frames(run);
                if(snapshots.Length>=9){
                    Nav(0);tap("地图回看");
                    foreach(int i in new[]{8,3}){
                        for(int step=0;step<snapshots.Length&&deskRecall!=null&&deskRecall.Selected!=snapshots[i].Map&&
                            Array.FindIndex(snapshots,p=>p.Map==deskRecall.Selected)>i;step++)tap("上一张");
                        ok(deskRecall?.Selected==snapshots[i].Map,"回看选择对应境内帧 "+i);
                        paint(i==3?"sky9":"sky10",1366,768);
                    }
                    tap("返回地图");deskRecall=null;
                }
            }
            Nav(0);tap("地图回看");paint("recorded",1366,768);tap("返回地图");
            if(args.Contains("field"))CheckFieldReplay(ok,chart,merged.Count,sampleDir,Roads);
            else if(sea&&args.Contains("wider")){
                ok(run.Map==null&&merged.Count>1&&chart.nodes.Count==19&&chart.edges.Count==28&&chart.Here==null&&chart.floor==0&&
                    Roads(chart)=="0001 0010 0102 0111 0203 0212 0313 1011 1020 1112 1121 1213 1222 1323 2021 2030 2122 2131 2232 2333 3031 3132 3141 3233 3242 3343 4142 4243",
                    "斜向扩图逐线核对，不补缺口，不沿用已移出视野的人物，不猜楼层");
            }else if(sea)ok(run.Map==null&&chart.nodes.Count==12&&chart.edges.Count==12&&RecallMaps.Frames(run).Length==1,"放大局部只读去重，遮挡不变更路线");
            else {
                var expected=Catalog.Sui?"0111 0313 0515 1113 1121 1315 1323 1525 2131 2325 2333 2535 3133 3140 3335 3342 3544 3546":"0311 0313 0315 1113 1122 1322 1524 2224 2231 2233 2435 3133 3335";
                ok(merged.Count>1&&chart.nodes.Count==(Catalog.Sui?16:9)&&Roads(chart)==expected,"逐条核对往返全图节点与连线");
            }
            using(var reopened=new Journal(db.Root))ok(Roads(Last(reopened.Current).Map)==Roads(chart),"录像回放重开");
            return;
        }
        Fresh();
        var a=AtlasWindow(0);var b=AtlasWindow(1);var c=AtlasWindow(2);
        int count=sea?18:10,links=sea?27:13;
        ok(new[]{a,b,c}.All(AtlasUnion.Accept),"窗口均可识别");
        if(Catalog.Sui){
            Board StripCase(bool clipped){
                var view=new Board{ok=true,auto=true,observed=true,source="窗口识别",floor=4,
                    template="sui",Garden=new(){Mode=854},time=DateTime.UnixEpoch.AddSeconds(clipped?10:13)};
                string[] types={"安全的角落","指点迷津","得偿所愿","作战","作战","紧急作战","失与得","诡意行商","误入奇境"};
                for(int i=0;i<(clipped?9:6);i++){
                    view.nodes.Add(new Spot{col=i/3,row=i%3*2+1,x=(clipped?.035:.30)+i/3*.331,y=.27+i%3*.167,
                        type=clipped&&i<3?"未知":types[i]});
                    if(i>=3)view.edges.Add(new[]{i-3,i});
                }
                if(!clipped)view.edges.Add(new[]{0,1});
                view.edges.Add(new[]{1,2});view.edges.Add(new[]{4,5});
                if(clipped){view.edges.Add(new[]{6,7});view.edges.Add(new[]{7,8});}
                return view;
            }
            var old=StripCase(true);var now=StripCase(false);
            var union=new AtlasUnion(now);
            ok(AtlasUnion.Accept(old)&&AtlasUnion.Accept(now)&&union.Include(old)&&
                Roads(union.Draw().Map)=="0103 0111 0305 0313 0515 1121 1315 1323 1525 2123 2325",
                "边列复读 · 贴边漏读后只保留两帧实有的十一条路");
            ok(now.nodes.Count==6&&now.edges.Count==6&&old.edges.Count==10&&now.atlas==null,
                "边列复读 · 不更改当前图和历史");
            void Deny(Action<Board,Board> change,string label){
                var prior=StripCase(true);var current=StripCase(false);change(prior,current);
                var proof=new AtlasUnion(current);
                ok(!proof.Include(prior)&&proof.Export()==null,"边列复读 · "+label);
            }
            Deny((p,q)=>p.nodes.Take(3).ToList().ForEach(v=>v.x=.14),"可见列不同路");
            Deny((p,q)=>p.nodes[0].type="安全的角落","旧图已经具名");
            Deny((p,q)=>p.nodes[1].current=true,"旧图当前位置");
            Deny((p,q)=>p.nodes[3].type="诡意行商","相邻名称冲突");
            Deny((p,q)=>p.nodes[4].x+=.06,"同屏横移量冲突");
            Deny((p,q)=>p.nodes[5].y+=.05,"行位置错位");
            Deny((p,q)=>p.edges.RemoveAt(0),"同时缺少横路");
            Deny((p,q)=>p.edges.Add(new[]{3,4}),"旧图另有相反证据");
            Deny((p,q)=>q.nodes[1].type="失与得","普通节点不补");
            Deny((p,q)=>q.Garden!.Weak=new[]{1},"未读清标题不补");
            Deny((p,q)=>p.time=q.time.AddMilliseconds(1),"未来画面不用");
            Deny((p,q)=>p.time=q.time.AddSeconds(-16),"过期不接");
            Deny((p,q)=>p.floor=3,"不跨层");
            Deny((p,q)=>p.Garden!.Mode=820,"不跨视图");
            Deny((p,q)=>q.nodes[5].type=p.nodes[5].type="作战","单一类型不足");
        }
        var pulse=new DragTail();
        var mapRead=new Reading(a,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),2,1280,720);
        bool Due(long time,bool down,Reading? read,bool busy=false,int key=1,long id=7,bool enabled=true)=>
            pulse.Sample(time,id,key,enabled,down,read,false,busy,900);
        ok(!Due(1000,true,mapRead,true)&&Due(1240,false,null)&&Due(1700,false,mapRead)&&!Due(2450,false,null),
            "忙时拖动松手后仍补读，丢帧不续期");
        ok(Due(2700,true,mapRead)&&!Due(2900,false,null,key:2)&&!Due(3100,false,null),"换窗口清除补读");
        ok(Due(3300,true,mapRead)&&!Due(3600,false,mapRead,id:8)&&!Due(3800,false,null),"换局不续读");
        ok(Due(4000,true,mapRead)&&!Due(4300,false,mapRead,enabled:false)&&!Due(4500,false,null),"关闭跟随后停采");
        ok(Due(4700,true,mapRead)&&!Due(5000,false,mapRead with{CoveredTitle=true})&&!Due(5200,false,null),"进入详情终止补读");
        if(Catalog.Sui){
            var moved=Copy(a);
            moved.nodes.ForEach(p=>p.x+=.065);
            moved.edges.Reverse();moved.nodes[0].type="未知";moved.Garden!.Hope=7;
            var strip=GardenSlide.Confirm(a,moved,340);
            ok(strip!=null&&strip.nodes[0].type=="未知"&&strip.edges.Count==a.edges.Count&&
                !strip.auto&&!strip.observed&&strip.Here==null&&strip.Garden!.Hope==null&&
                AtlasUnion.Accept(strip)&&!GardenAudit.Trust(strip),"平移保留重复实线，缺名不推测，不读希望和位置");
            ok(GardenSlide.Confirm(a,a,310)==null&&GardenSlide.Confirm(a,moved,1201)==null,"同帧与切镜间隔不补图");
            var wrong=Copy(moved);wrong.nodes[^1].x+=.04;
            ok(GardenSlide.Confirm(a,wrong,300)==null,"局部错位拒绝");
            wrong=Copy(moved);wrong.nodes[3].type="紧急作战";
            if(wrong.nodes[3].type==a.nodes[3].type)wrong.nodes[3].type="作战";
            ok(GardenSlide.Confirm(a,wrong,300)==null,"节点冲突拒绝");
            wrong=Copy(moved);wrong.edges.RemoveAt(0);
            ok(GardenSlide.Confirm(a,wrong,300)==null,"缺线拒绝");
            Feed(Copy(a));gardenSeen=Environment.TickCount64-340;Feed(Copy(moved));
            ok(run.Map==null&&RecallMaps.Frames(run).SingleOrDefault()?.Map.source==GardenSlide.Source,"连续滑动不必停稳即可在回看看到双帧图");
            Feed(Copy(b));Feed(Copy(b));Feed(Copy(c));Feed(Copy(c));
            ok(Last(run).Map.nodes.Count==count&&Last(run).Map.edges.Count==links&&run.Map!.nodes.Count==6,
                "滚动保留的首屏接到稳定中屏和尾屏，未替换实时图");
            Fresh();
            var fit=new[]{Copy(a),Copy(b),Copy(c)};
            foreach(var v in fit){var g=v.Garden!;g.Mode=820;g.DeskFit=true;g.Life=g.Hope=null;}
            var other=Copy(fit[0]);other.Garden!.DeskFit=false;
            ok(fit.All(AtlasUnion.Accept)&&!AtlasUnion.Compatible(other,fit[0]),"校正窗口隔离原生比例");
            foreach(var v in fit){Feed(Copy(v));Feed(Copy(v));}
            var reference=new AtlasUnion(c);reference.Include(b);reference.Include(a);
            var shown=Last(run).Map;
            ok(shown.nodes.Count==count&&Roads(shown)==Roads(reference.Draw().Map)&&
                run.Map!.nodes.Count==6&&run.Map.Garden is {Life:null,Hope:null,Eligible:false}&&
                !GardenAudit.Trust(run.Map),"界园校正宽度三屏合图且不引入资源或训练");
            Fresh();
        }
        Change(r=>{r.Take(a);r.Take(b);r.Take(c);},false);
        var original=JsonSerializer.Serialize(run);
        var frames=RecallMaps.Frames(run);
        var united=Last(run);
        ok(united.Count>1&&united.Map.nodes.Count==count&&united.Map.edges.Count==links,"三张拼图无重复");
        ok(united.Map.nodes.Count(n=>n.current)==1&&united.Map.nodes.Single(n=>n.current).col==3,"只留所选帧位置");
        ok(RecallMaps.Project(run,frames,0).Map.nodes.Count==a.nodes.Count,"不读未来");
        ok(Last(run).Map.nodes.Select(x=>(x.row,x.col)).Distinct().Count()==count,"格位唯一");
        Nav(0);tap("地图回看");paint("wide",1366,768);
        var connected=new FloorNetwork(united.Map);
        ok(connected.Components==1&&connected.Trace(connected.Columns[0][0],connected.Columns[^1][0]).Length==(sea?6:5),
            "内部合图首末列贯通，未借未见边");
        tap("整层路线");paint("full-path",1366,768);tap("返回合图");
        var canvas=ThemeElements<RecallSurface>(page.Child).Single();
        canvas.Begin(new Point(520,120));canvas.End(new Point(340,120));
        ok(deskRecall!.X>.5&&deskRecall.Selected==c,"直接拖动展开且不翻页");
        canvas.Fit();canvas.Begin(new Point(500,210));canvas.End(new Point(500,90));
        ok(deskRecall.Y>.5,"竖向拖动展开");canvas.Fit();
        tap("查看单张");paint("one",1366,768);tap("拼接视野");tap("返回地图");
        ok(JsonSerializer.Serialize(run)==original,"回看不改对局");
        Demo();TogglePanel("地图");paint("hud-entry",1600,900);tap("地图回看");paint("hud",1600,900);
        ok(hudRecall!=null&&hudRecall.Joined&&hudRecall.Selected==c,"Tab 浮栏同一张合图");
        tap("查看单张");tap("拼接视野");tap("返回地图");TogglePanel("地图");Demo();
        using(var reopened=new Journal(db.Root))ok(Last(reopened.Current).Map.nodes.Count==count,"重开恢复");
        var backward=new Run();foreach(var view in new[]{Copy(c),Copy(b),Copy(a),Copy(b),Copy(c)})backward.Take(view);
        ok(Roads(Last(backward).Map)==Roads(united.Map),"反向扫描与重访等价");
        var conflict=Copy(b);foreach(var node in conflict.nodes)node.type="未知";
        ok(!new AtlasUnion(c).Include(conflict),"无辨识特征不拼");
        conflict=Copy(b);conflict.nodes[0].manual=true;
        ok(!AtlasUnion.Accept(conflict),"手改隔离");
        conflict=Copy(b);conflict.floor=3;
        ok(!AtlasUnion.Compatible(c,conflict),"楼层隔离");
        var isolate=new Run();isolate.Take(Copy(a));isolate.Take(conflict);isolate.Take(Copy(b));
        ok(Last(isolate).Count==1,"换层后不跨回");
        var imported=Copy(a);imported.source="截图导入";
        ok(!AtlasUnion.Accept(imported),"导入隔离");
        var trail=new AtlasSweep();var final=Copy(c);
        foreach(var m in new[]{a,a,b,b,c,c})trail.Observe(run,m,false);
        trail.Finish(run,final);
        ok(final.atlas!=null&&final.atlas.Cells.Length==count,"拖动时双帧补齐");
        var stored=new Run();stored.Take(Copy(final));
        ok(Last(stored).Map.nodes.Count==count&&stored.Map!.nodes.Count==c.nodes.Count,"原图与额外几何分开");
        var loop=new Run();loop.Take(Copy(a));
        foreach(var v in new[]{b,b,a,a})trail.Observe(loop,v,false);
        var kept=trail.RoundTrip(loop,a);
        ok(kept?.atlas!=null&&kept.atlas.Cells.Length>a.nodes.Count&&loop.Map?.atlas==null,"扫回原地也能补图且原图不变");
        loop.Steps.Add(new Step(DateTime.Now,"",2,""){glimpse=kept});
        foreach(var v in new[]{b,b,a,a})trail.Observe(loop,v,false);
        ok(trail.RoundTrip(loop,a)==null,"同一往返不反复入档");
        var once=Copy(c);foreach(var m in new[]{b,c,c})trail.Observe(run,m,false);
        trail.Finish(run,once);ok(once.atlas==null,"单帧不扩图");
        foreach(var m in new[]{a,a,b,b})trail.Observe(run,m,false);
        trail.Observe(run,null,false);trail.Finish(run,once);ok(once.atlas==null,"非地图截断");
        foreach(var m in new[]{a,a,b,b})trail.Observe(run,m,false);
        trail.Finish(new Run(),once);ok(once.atlas==null,"新局隔离");
        final.atlas=new(new[]{new AtlasCell(0,0,"未知"),new AtlasCell(0,1,"未知")},new[]{new[]{0,9}});
        var safe=new AtlasUnion(final);safe.Import(final);ok(safe.Export()==null,"越界证据忽略");
        if(Catalog.Sui){
            var x=AtlasWindow(0,true);var y=AtlasWindow(2,true);
            var fixedMap=new AtlasUnion(y);
            ok(AtlasUnion.Accept(x)&&AtlasUnion.Accept(y)&&fixedMap.Include(x)&&fixedMap.Draw().Map.nodes.Count==21,"树洞按固定坐标合图");
            x.time=y.time.AddSeconds(-60);ok(!AtlasUnion.Compatible(y,x),"另一次树洞隔离");
        }
        if(sea){
            var fragment=Copy(b);fragment.template="zoom-grid";fragment.auto=false;fragment.floor=0;
            fragment.source="局部回看";fragment.nodes.ForEach(n=>n.current=false);
            var pending=Copy(fragment);pending.time=pending.time.AddSeconds(16);
            ok(AtlasUnion.Accept(fragment)&&!AtlasUnion.Compatible(fragment,pending),"未知层按短时段隔离");
            var dim=Copy(fragment);dim.nodes[0].type="未知";
            var history=new AtlasUnion(dim);
            ok(history.Include(fragment,false)&&history.Draw().Map.nodes[0].type=="未知","单帧不能补名");
            ok(history.Include(fragment)&&history.Draw().Map.nodes[0].type==fragment.nodes[0].type&&
               dim.nodes[0].type=="未知"&&history.Export()==null,"确认的旧格仅用于显示");
            var dispute=Copy(fragment);dispute.nodes[0].type="羽瞰点";
            ok(history.Include(dispute)&&history.Draw().Map.nodes[0].type=="未知","冲突留空");
            var later=Copy(fragment);later.time=dim.time.AddSeconds(1);
            var past=new AtlasUnion(dim);
            ok(past.Include(later)&&past.Draw().Map.nodes[0].type=="未知","不倒填未来揭晓");
            var blanks=Copy(fragment);var blanks2=Copy(fragment);
            blanks.nodes.ForEach(n=>n.type="空节点");blanks2.nodes.ForEach(n=>n.type="空节点");
            blanks.nodes[0].type="作战";blanks.nodes[1].type="诡意行商";blanks2.nodes[0].type=blanks2.nodes[1].type="未知";
            ok(!new AtlasUnion(blanks).Include(blanks2),"空格与单边名称不能定位");
            var other=Copy(b);other.template="different";
            ok(!AtlasUnion.Compatible(c,other),"黑流构型隔离");
            var split=Copy(b);split.edges.RemoveAll(e=>split.nodes[e[0]].col!=split.nodes[e[1]].col&&split.nodes[e[0]].col==0);
            var islands=new AtlasUnion(c);
            ok(islands.Include(split)&&!islands.Draw().Map.edges.Any(e=>islands.Draw().Map.nodes[e[0]].col!=islands.Draw().Map.nodes[e[1]].col&&islands.Draw().Map.nodes[e[0]].col==0),"断开的区域不补桥");
        }
        Fresh();
        foreach(var view in new[]{a,a,b,b,c,c})Feed(Copy(view));
        ok(Last(run).Map.nodes.Count==count,"窗口确认流程可拼整层");
        if(sea){
            var prior=run.Map;var piece=Copy(a);piece.auto=false;piece.source="局部回看";
            int oldCount=RecallMaps.Frames(run).Length;
            Feed(piece);ok(RecallMaps.Frames(run).Length==oldCount,"一张局部不记入回看");
            Feed(Copy(piece));ok(RecallMaps.Frames(run).Length==oldCount+1&&run.Map==prior,"局部回看不改现行规划");
            Feed(null);Feed(Copy(piece));Feed(Copy(piece));
            ok(RecallMaps.Frames(run).Length==oldCount+1,"相同局部不重复记");
            CheckPartialChoice(ok);
        }
        Fresh();PreviewAtlas();ok(deskRecall!=null&&Last(run).Map.nodes.Count==count,"演示直达");
    }
}
