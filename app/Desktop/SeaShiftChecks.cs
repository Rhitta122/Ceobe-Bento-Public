namespace Tide;

public sealed partial class Shell {
    void TraceSeaShift(Action<bool,string> ok,string folder,string input){
        if(Catalog.Topic!="blackflow")return;
        ok(testing&&example&&target==null,"平移序列 · 独立离屏档");
        db.NewRun();atlasSweep.Reset();autoPrev=lastMap="";reading=null;deskRecall=hudRecall=null;
        Nav(0);
        var paths=Directory.GetFiles(input,"*.png").OrderBy(f=>f,StringComparer.Ordinal).ToArray();
        ok(paths.Length is >=2 and <=512,"平移序列 · 有界连续采样");
        int last=-1;
        foreach(var path in paths){
            string file=Path.GetFileName(path);
            if(!int.TryParse(Path.GetFileNameWithoutExtension(file).Split('-').Last(),out int tenth)||
               tenth<=last||tenth>864000)throw new InvalidDataException("采样编号须按十分之一秒严格递增");
            last=tenth;
            var read=Task.Run(()=>SamiScale.ReadAsync(LocalVision.Load(path),0,false)).GetAwaiter().GetResult();
            var candidate=read.Map??read.Glimpse;
            if(candidate!=null)candidate.time=DateTime.Today.AddMilliseconds(tenth*100L);
            File.AppendAllText(Path.Combine(folder,"observations.jsonl"),
                JsonSerializer.Serialize(new{file,msg=read.Message,board=candidate})+"\n");
            Apply(read,false,false);
            var list=RecallMaps.Frames(run);
            var v=list.Length==0?null:RecallMaps.Project(run,list,list.Length-1);
            File.AppendAllText(Path.Combine(folder,"snap.jsonl"),
                JsonSerializer.Serialize(new{file,count=list.Length,views=v?.Count,view=v?.Map})+"\n");
            ok(read.Map==null&&run.Map==null&&(candidate==null||AtlasUnion.Fragment(candidate))
                &&list.All(t=>AtlasUnion.Fragment(t.Map)),"平移序列 · 未接管规划 "+tenth);
        }
        using var reopened=new Journal(db.Root);
        var saved=RecallMaps.Frames(reopened.Current);
        var actual=RecallMaps.Frames(run);
        ok(actual.Length>0&&actual.Length==saved.Length&&reopened.Current.Map==null,
            "平移序列 · 重开保留只读轨迹");
        for(int i=0;i<actual.Length;i++){
            var orig=RecallMaps.Project(run,actual,i);
            var check=RecallMaps.Project(reopened.Current,saved,i);
            ok(orig.Count==check.Count&&JsonSerializer.Serialize(orig.Map)==JsonSerializer.Serialize(check.Map),
                "平移序列 · 重开逐格逐线一致 "+i);
        }
    }
    void CheckSeaShift(Action<bool,string> ok){
        ok(testing&&example&&target==null,"黑流平移 · 只在独立测试档运行");
        if(Catalog.Topic!="blackflow")return;
        db.NewRun();
        Board Grid(int left,int ms,double pan=0,double tilt=0){
            var g=AtlasWindow(left);
            g.template="zoom-grid";g.floor=5;g.source="局部回看";g.auto=false;
            g.time=DateTime.UnixEpoch.AddMilliseconds(ms);
            foreach(var n in g.nodes){
                n.current=false;
                n.x=.31+n.col*.134+pan;n.y=.24+n.row*.238+tilt;
            }
            return g;
        }
        Board? Pair(Board a,Board b,bool block=false){
            var buffer=new AtlasSweep();
            buffer.Observe(run,a,false);
            if(buffer.ConfirmPartial(run,a)!=null)throw new InvalidOperationException("单张不得写进回看");
            buffer.Observe(run,b,block);
            return buffer.ConfirmPartial(run,b);
        }
        var first=Grid(0,1000);
        var second=Grid(1,1250,.012,-.04);
        var a=Pair(first,second);
        ok(a!=null&&a.nodes.Count==9&&a.edges.Count==12&&a.atlas==null&&
            a.nodes.All(t=>t.col<3)&&!a.auto&&a.source=="局部回看","平移确认 · 三列共有，裁掉两侧单次读数");
        ok(Pair(first,second,true)==null,"平移确认 · 导入图与弹层不做窗口双确认");
        foreach(int dir in new[]{-1,1})
        foreach(int distance in new[]{3,7,12,17,20}){
            double dx=dir*distance*.01;
            var g=Grid(0,1250,dx);
            ok(Pair(first,g) is {nodes.Count:12,edges.Count:17,auto:false},
                $"平移确认 · 列号不变时仍要求同向位移 {dir}/{distance}");
            g.nodes[0].x+=.023;
            ok(Pair(first,g)==null,$"平移拒绝 · 单点漂移 {dir}/{distance}");
        }
        foreach(int ms in new[]{0,750,1000,1032,2500,18000}){
            var other=Grid(1,ms,.012,-.04);
            ok(Pair(first,other)==null,"平移拒绝 · 时间错位 "+ms);
        }
        void Reject(string name,Action<Board> mutate){
            var g=Grid(1,1250,.012,-.04);mutate(g);
            ok(Pair(first,g)==null,"平移拒绝 · "+name);
        }
        Reject("切层",b=>b.floor=4);
        Reject("未核准层号",b=>b.floor=0);
        Reject("改图",b=>b.rewrite=true);
        Reject("单侧人物",b=>b.nodes[4].current=true);
        Reject("同格异名",b=>b.nodes[2].type="未知的诡秘");
        Reject("屏幕跨度不符",b=>b.nodes[2].y+=.038);
        Reject("平移太快",b=>{foreach(var n in b.nodes)n.x-=.15;});
        Reject("缺道路",b=>b.edges.Clear());
        var uniform=Grid(0,1000);
        foreach(var n in uniform.nodes)n.type=n.row==0?"作战":"空节点";
        var copy=SarkazMemory.Copy(uniform);
        copy.time=copy.time.AddMilliseconds(180);
        foreach(var n in copy.nodes)n.x+=.08;
        ok(Pair(uniform,copy)==null,"平移拒绝 · 重复纹理与单个同名点不能定位");
        var erased=Grid(1,1250,.012,-.04);
        erased.edges.RemoveAt(1);
        var limited=Pair(first,erased);
        ok(limited is {edges.Count:11}&&limited.atlas==null,"平移确认 · 只保留两张都有的道路");
        var cold=Grid(0,1250,.1);
        cold.nodes[0].type="未知";
        ok(Pair(first,cold)?.nodes.First(q=>q.row==0&&q.col==0).type=="未知","平移确认 · 单次读名暂留未知");
        var stationary=Grid(0,1250);
        ok(Pair(first,stationary) is {nodes.Count:12,edges.Count:17},"平移确认 · 停稳时仍用既有双读");
        void Feed(Board g){
            Apply(new Reading(null,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),g.floor,1280,720){Glimpse=g},false,false);
        }
        atlasSweep.Reset();
        Feed(first);
        ok(RecallMaps.Frames(run).Length==0&&run.Map==null,"平移窗口 · 首张不写");
        Feed(second);
        var saved=RecallMaps.Frames(run);
        ok(saved.Length==1&&saved[0].Map.nodes.Count==9&&saved[0].Map.edges.Count==12&&run.Map==null,
            "平移窗口 · 已写共有格线，不接管规划");
        var third=Grid(2,1500,.017,.04);
        Feed(third);
        saved=RecallMaps.Frames(run);
        ok(saved.Length==2&&run.Map==null&&saved.All(f=>AtlasUnion.Fragment(f.Map)),"平移窗口 · 第三屏继续且仅供回看");
        var projected=RecallMaps.Project(run,saved,1);
        ok(!projected.Map.auto&&run.Map==null&&projected.Map.nodes.Count>=9,"平移窗口 · 展开旧图不写当前地点");
        db.NewRun();atlasSweep.Reset();
        Board Half(int ms,int floor=5,string reason="详情遮挡"){
            var crop=Grid(0,ms);
            crop.floor=floor;crop.message=reason+" · 仅回看左侧已见格线";
            crop.nodes.RemoveRange(9,3);crop.edges.RemoveAll(e=>e.Any(i=>i>=9));
            return crop;
        }
        ok(Pair(Half(1000),Half(1250)) is {nodes.Count:9,auto:false},"详情残图 · 没有旧图仍可独立回看");
        var full=Grid(0,500);full.template="atlas-example";full.nodes[1].current=true;
        run.Steps.Add(new Step(full.time,"补全地图 · 仅供回看",full.floor,run.StageId){glimpse=full});
        ok(Pair(Half(1000),Half(1250))==null,"详情残图 · 留下最近完整视野");
        ok(Pair(Half(1000,0,"控件未确认，仅取左侧"),Half(1250,0,"控件未确认，仅取左侧"))==null,"详情残图 · 楼层被遮不覆盖");
        ok(Pair(Half(1000,3),Half(1250,3))!=null,"详情残图 · 换层独立记录");
        ok(Pair(Half(15250),Half(15500))==null&&Pair(Half(15251),Half(15501))!=null,"详情残图 · 时限之外重新记图");
        ok(Pair(Half(1000,5,"放大地图"),Half(1250,5,"放大地图"))!=null,"详情残图 · 收起后新视野照常进入");
        var left=Grid(0,1000);var right=Grid(0,1250);
        left.message=right.message="详情遮挡";
        ok(Pair(left,right)!=null,"详情残图 · 等大新视野不抑制");
        Feed(Half(1000));Feed(Half(1250));
        ok(RecallMaps.Frames(run).Length==1&&run.Map==null&&run.Steps.Last().glimpse==full,
            "详情残图 · 两帧后旧图保持只读，不开规划");
        var prior=AtlasWindow(0);
        var clip=SarkazMemory.Copy(prior);
        clip.nodes[0].type="未知";
        clip.nodes.RemoveRange(9,3);clip.edges.RemoveAll(e=>e.Any(i=>i>=9));
        ok(AtlasSweep.AlreadyShown(prior,clip),"详情残图 · 同位置子图缺名不重复");
        void Distinct(string why,Action<Board> change){
            var fresh=SarkazMemory.Copy(clip);change(fresh);
            ok(!AtlasSweep.AlreadyShown(prior,fresh),"详情残图 · 不压掉"+why);
        }
        Distinct("新线",v=>v.edges[0]=new[]{0,4});
        Distinct("新格",v=>v.nodes[0].col=8);
        Distinct("地点变化",v=>{v.nodes[3].current=false;v.nodes[4].current=true;});
        Distinct("新揭示",v=>v.nodes[0].type="命运所指");
        Distinct("换区",v=>v.template="other");
        Distinct("双位置冲突",v=>v.nodes[1].current=true);
        db.NewRun();atlasSweep.Reset();
        var origin=Grid(0,1000);
        origin.nodes[3].current=true;
        var pan=Grid(0,1250,.04);var again=Grid(0,1450,.08);
        foreach(var slide in new[]{pan,again}){
            foreach(var node in slide.nodes)node.col++;
            slide.nodes[3].current=true;
        }
        run.Steps.Add(new Step(origin.time,"补全地图 · 仅供回看",origin.floor,run.StageId){glimpse=origin});
        ok(Pair(pan,again)==null&&new AtlasUnion(again).ZoomMotion(origin) is {dx:1,dy:0},
            "详情残图 · 平移改列号且格线全同不重复");
        origin.nodes[1].type="未知";
        ok(Pair(pan,again) is {auto:false,nodes.Count:12},"详情残图 · 平移确实补名仍记录");
        origin.nodes[1].type=again.nodes[1].type;
        origin.edges.RemoveAt(0);
        ok(Pair(pan,again) is {auto:false,edges.Count:17},"详情残图 · 平移补线仍记录");
        var detailName=new Box("不解之缘",872,113,95,23);
        var common=new Box("作战",872,96,27,13);
        var urgent=new Box("紧急作战",872,96,54,13);
        var neighbour=new Box("紧急作战",694,210,51,12);
        var wrong=Scanner.CardDifficulty(detailName,new[]{neighbour});
        ok(wrong is (null,true,true),"黑流关卡 · 隔壁紧急不能给标题定难度");
        ok(Scanner.CardDifficulty(detailName,new[]{neighbour,common}).match?.id=="ro6_n_7_2","黑流关卡 · 标题上的普通作战优先");
        ok(Scanner.CardDifficulty(detailName,new[]{common with{x=350,y=410},urgent}).match?.id=="ro6_e_7_2","黑流关卡 · 保住标题上的紧急作战");
        ok(Scanner.CardDifficulty(detailName,new[]{urgent,common}) is (null,true,false),"黑流关卡 · 同位冲突不猜");
        ok(Scanner.CardDifficulty(detailName,new[]{common with{x=899}}).ambiguous,"黑流关卡 · 紧急后两字不作普通");
        ok(Scanner.CardDifficulty(detailName,new[]{common with{w=54}}).ambiguous,"黑流关卡 · 过宽的缩略字拒判");
        ok(Scanner.CardDifficulty(detailName,new[]{urgent with{text="紧急",w=26}}).ambiguous,"黑流关卡 · 残字不直接定难度");


    }
}
