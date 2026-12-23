namespace Tide;

internal static class IceChangeTest {
    // Two distinct maps with no rewrite flag in the scanner. Input points are the first
    // two full columns at 1280×720, not inferred connections or labels from a prediction.
    // BV18p4y1T7KT 5617 → 5663. BV1Da4y1B7b8 6616 → 6641 at 2 fps.
    static Board Frame(int f,bool shop){
        bool a=f==4;
        var b=new Board{template="sami",ok=true,auto=true,observed=true,floor=f,
            time=DateTime.UnixEpoch.AddSeconds(.5*((a?5617:6616)+(shop?(a?46:25):0)-1)),source="窗口 · 可见节点"};
        void N(int x,int y,int row,int col,string name)=>b.nodes.Add(new(){x=x/1280d,y=y/720d,row=row,col=col,type=name});
        void Edge(int i,int j)=>b.edges.Add(new[]{i,j});
        const string any="诡秘的预感",combat="凶戾的预感",encounter="不期而遇",store="诡意行商";
        if(a){
            N(209,204,1,0,"作战");N(210,shop?325:326,3,0,shop?store:encounter);N(210,447,5,0,encounter);
            N(660,204,1,1,any);N(660,325,3,1,any);N(661,447,5,1,combat);
            Edge(0,3);Edge(1,4);Edge(2,5);Edge(3,4);
        }else{
            N(215,446,5,0,"作战");N(216,205,1,0,encounter);N(216,shop?325:326,3,0,shop?store:encounter);
            N(666,144,0,1,any);N(666,265,2,1,any);N(667,386,4,1,combat);N(667,507,6,1,combat);
            Edge(0,6);Edge(1,3);Edge(1,4);Edge(2,5);Edge(4,5);
        }
        return b;
    }
    internal static void RunChecks(Action<bool,string> test){
        foreach(int floor in new[]{4,5}){
            var a=Frame(floor,false);var b=Frame(floor,true);
            int where=floor==4?1:2;
            string tag="第 "+floor+" 层 · ";
            var run=new Run{Floor=floor,Id=3,Difficulty=15};
            FogAudit.Observe(run,a,new());run.Take(a);
            int n=run.Forecasts.Count;
            test(n==2&&run.Forecasts.All(q=>!q.Excluded)&&!a.rewrite&&!b.rewrite,tag+"原始两方框，尚无改写横幅");
            int Cut(Board after)=>IceChange.Cut(run,floor,1,after);
            test(Cut(b)==1&&Cut(Frame(floor,false))<0,tag+"识别可见不期变成行商");
            FogAudit.Observe(run,b,new());
            test(n==run.Forecasts.Count&&run.Forecasts.All(q=>q.Excluded&&!q.Known)&&
                !b.rewrite&&b.nodes[where].type=="诡意行商",tag+"只暂停学习，保留已看见的行商");
            var after=Frame(floor,false);after.nodes[3].type="诡意行商";after.time=b.time;
            test(Cut(after)<0,tag+"真正方框揭晓行商可配对");
            var manual=Frame(floor,true);manual.nodes[where].manual=true;
            var assumed=Frame(floor,true);assumed.inferred.Add(assumed.edges[0]);
            var gap=Frame(floor,true);gap.time=a.time.AddSeconds(150.01);
            var now=Frame(floor,true);now.time=a.time;
            var weak=Frame(floor,true);weak.edges.RemoveAll(q=>q.Contains(where));
            test(new[]{manual,assumed,gap,now,weak,Frame(9-floor,true)}.All(x=>Cut(x)<0),tag+"排除手选、推测、过期、逆序、断边和异层");
            var shifted=Frame(floor,true);foreach(var v in shifted.nodes)v.x+=.18;
            test(Cut(shifted)==1,tag+"横向拖动后按相邻列核对");
            run.Take(b);
            var later=Frame(floor,true);later.time=b.time.AddSeconds(200);later.nodes[3].type="失与得";
            FogAudit.Observe(run,later,new());run.Take(later);
            var report=SamiMemory.Analyze(run,later,Array.Empty<Run>(),true);
            test(report.Altered&&report.Watch==""&&report.Hints.Values.All(q=>q.Total==0&&q.Lead==""&&q.Film=="")&&
                !run.ActiveForecasts.Any(x=>x.Known)&&IceChange.Cut(run,floor,run.Steps.Count,first:true)==1,
                tag+"跨改写不投票、不训练、不当成额外失与得");
            var replay=new ReplayImport.Collector(2);
            void Feed(Board map,int tick){
                map.source="可见节点";replay.Add(tick-1,map);replay.Add(tick,map);
            }
            var changed=Frame(floor,true);var same=Frame(floor,true);same.nodes[3].type="失与得";
            Feed(Frame(floor,false),5);Feed(changed,30);Feed(same,51);
            test(replay.Pairs.Count==0,tag+"导入录像也排除漏读横幅的变更");
            var watch=new IceChange.Live();
            var dragged=Frame(floor,false);foreach(var p in dragged.nodes)p.x-=.09;
            var moved=Frame(floor,true);foreach(var p in moved.nodes)p.x+=.13;
            bool CheckPair(long runId,Board frame,int ms)=>watch.Observe(runId,frame,ms);
            test(!CheckPair(1,a,100)&&!CheckPair(1,dragged,600)&&!CheckPair(1,b,20500)&&
                CheckPair(1,moved,21000)&&CheckPair(1,b,26000)&&!CheckPair(2,b,27000),
                tag+"改写两边各需两个同形视角，允许水平拖动，开新局清除");
            watch.Clear();
            test(!CheckPair(1,a,101)&&!CheckPair(1,b,600)&&!CheckPair(1,moved,1110),
                tag+"只看过一次旧节点，不推断改写");
            watch.Clear();
            test(!CheckPair(1,a,100)&&!CheckPair(1,dragged,8000)&&!CheckPair(1,b,18000)&&!CheckPair(1,moved,18200),
                tag+"旧视角间隔超过复核期时放弃");
            watch.Clear();
            test(!CheckPair(1,a,100)&&!CheckPair(1,dragged,600)&&!CheckPair(1,after,20500)&&!CheckPair(1,after,21000),
                tag+"移动复核也保留方框自然揭晓");
            watch.Clear();
            test(!CheckPair(1,a,100)&&!CheckPair(1,dragged,600)&&!CheckPair(1,moved,20500)&&!CheckPair(1,weak,21000),
                tag+"改写后连线不匹配不作结论");
            watch.Clear();
            var probe=new IceChange.Probe();
            test(!CheckPair(1,a,100)&&watch.NeedsCheck,tag+"新视角只申请一次额外复核");
            probe.Plan(watch,1,a,100,230);
            test(probe.Take(1,599)==0&&probe.Take(1,600)==floor&&probe.Take(1,700)==0&&
                !IceChange.Probe.Inspect(watch,1,floor,dragged,600)&&!watch.NeedsCheck,
                tag+"首次半秒旁读，仅传给隔离判断");
            test(!CheckPair(1,b,20500)&&watch.NeedsCheck,tag+"可见事件替换触发再核");
            probe.Plan(watch,1,b,20500,20700);
            test(probe.Take(1,21000)==floor&&!IceChange.Probe.Inspect(watch,1,9-floor,moved,21000)&&
                IceChange.Probe.Inspect(watch,1,floor,moved,21000)&&!watch.NeedsCheck&&CheckPair(1,b,22500),
                tag+"拒绝异层复核，后续主读取保留隔离");
            watch.Clear();CheckPair(1,a,100);
            probe.Plan(watch,1,a,100,210);
            test(probe.Take(2,600)==0&&probe.Take(1,605)==0,tag+"换局撤销待核帧");
            probe.Plan(watch,1,a,100,210);bool stale=probe.Take(1,1001)==0;
            probe.Plan(watch,1,a,100,780);
            test(stale&&probe.Take(1,910)==0,tag+"不补过期或高延迟的帧");
            var quarantine=new Run{Id=55,Floor=floor,Difficulty=15};
            FogAudit.Observe(quarantine,a,new());quarantine.Take(a);
            var unverified=Frame(floor,true);unverified.observed=false;
            IceChange.Live.Mark(quarantine,unverified);
            test(quarantine.Steps.Count==1,tag+"未复核画面本身不能写入存档");
            IceChange.Live.Mark(quarantine,later);IceChange.Live.Mark(quarantine,later);
            FogAudit.Observe(quarantine,later,new());quarantine.Take(later);
            var roundtrip=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(quarantine))!;
            test(roundtrip.Steps.Count==3&&IceChange.Cut(roundtrip,floor,3,first:true)==1&&
                roundtrip.Forecasts.Count==2&&roundtrip.Forecasts.All(q=>!q.Known&&q.Excluded)&&
                !roundtrip.Map!.rewrite&&SamiMemory.Analyze(roundtrip,roundtrip.Map!,Array.Empty<Run>()).Altered,
                tag+"改写隔离记录只存一次，重开存档保留真实原图");
            var moving=new ReplayImport.Collector(2);
            void Add(int tick,Board raw){raw.source="可见节点";moving.Add(tick,raw);}
            Add(10,Frame(floor,false));Add(11,Frame(floor,false));Add(30,Frame(floor,true));Add(31,moved);
            Add(50,same);Add(51,same);
            test(moving.Pairs.Count==0,tag+"拖动后没有静止改写帧也能中止跨帧导入");
            replay.Barrier();Feed(changed,80);Feed(same,103);
            test(replay.Pairs.Count>0,tag+"独立片段可重新学习，不永久封锁关卡");
        }
    }
}
