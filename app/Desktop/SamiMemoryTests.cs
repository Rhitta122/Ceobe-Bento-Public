namespace Tide;

// Independent of the live client and the user's journal. The middle node is the query.
internal static class SamiMemoryTests
{
    public static void Check(Action<bool,string> test){
        const string fog="凶戾的预感", mystery="诡秘的预感", moss="苔手", night="死囚之夜";
        Board Map(string label,double dx=0,int floor=1){
            var map=new Board{template="sami",floor=floor,ok=true,auto=true,observed=true,source="窗口 · 可见节点"};
            void Node(int col,int row,double y,string name)=>map.nodes.Add(new Spot{
                x=.15+col*.35+dx,y=y,type=name,row=row,col=col
            });
            Node(0,0,.416,"度假村冤魂");
            Node(1,0,.332,"诡意行商");
            Node(1,1,.500,label);
            Node(2,0,.584,"待宰的兽群");
            return map;
        }
        Run Game(int id,params Board[] views){
            var r=new Run{Id=id,Difficulty=12};
            foreach(var b in views)r.Take(b);
            return r;
        }
        MemoryHint? Hint(Run current,params Run[] history){
            var board=current.Map!;
            return SamiMemory.Analyze(current,board,history).Hints.GetValueOrDefault(2);
        }
        bool Blank(MemoryHint? h)=>h==null||h.Recall==""&&h.Lead==""&&h.Votes.Count==0;

        var current=Game(20,Map(fog,-.10));
        var prior=Game(1,Map(moss,.10),Map(moss),Map(moss,-.05));
        test(Blank(Hint(current)),"冷启动没有历史票或本局回填");
        var one=Hint(current,prior);
        test(one!=null&&one.Votes.Count==1&&one.Votes.GetValueOrDefault(moss)==1&&one.Lead==""&&one.Recall=="",
            "横移对齐，历史同局三帧只计一票，单局不报领先");
        var second=Game(2,Map(moss,.05));
        var third=Game(3,Map(night));
        var lead=Hint(current,prior,second,third);
        test(lead!=null&&lead.Lead==moss&&lead.Votes.GetValueOrDefault(moss)==2&&lead.Votes.GetValueOrDefault(night)==1,
            "相似布局按独立局次领先，保留少数候选");
        var tie=Hint(current,prior,second,third,Game(4,Map(night,.02)));
        test(tie!=null&&tie.Votes.Count==2&&tie.Lead=="","两票对两票保留候选但不报领先");
        test(Blank(Hint(current,Game(5,Map(moss),Map(night)))),"同局同位置的关名冲突不投票");
        test(current.Map!.nodes[2].type==fog&&current.Steps.Count==1&&Blank(Hint(Game(21,Map(fog)),current)),
            "推测不写入本局，也不回流为下一局的训练标签");

        var mismatch=Game(6,Map(moss));mismatch.Difficulty=9;
        test(Blank(Hint(current,Game(7,Map(moss,0,2)),mismatch,Game(20,Map(moss)),Game(21,Map(moss)))),
            "排除异层、不同已知难度、当前及未来局次");
        var old=Map(moss);old.observed=false;
        var file=Map(moss);file.observed=false;file.source="导入 · 可见节点";
        test(Blank(Hint(current,Game(8,old),Game(9,file))),"未复核的旧版地图和导入图不参与学习");
        var stray=Game(10,Map(fog));stray.StageId="ro3_n_1_3";stray.Log("选择关卡 · 苔手 · 普通");
        test(Blank(Hint(current,stray)),"未定位到节点的历史关卡选择不作标签");
        var weak=Map(moss);weak.nodes.RemoveAt(3);weak.nodes.RemoveAt(1);
        var wrong=Map(moss);wrong.nodes[2].y=.753;
        test(Blank(Hint(current,Game(11,weak),Game(12,wrong))),"单锚点及相同行列但纵坐标不符的诱饵不匹配");

        var eventRun=Game(13,Map("不期而遇"));
        var secret=Hint(Game(20,Map(mystery)),prior,eventRun);
        test(secret!=null&&secret.Votes.Count==1&&secret.Votes.GetValueOrDefault("不期而遇")==1&&Blank(Hint(current,eventRun)),
            "诡秘只提示非战斗，凶戾不使用非战斗标签");
        test(Blank(Hint(Game(20,Map(night)),prior,second)),"已经显示的关名不由历史覆盖");

        var seen=Game(20,Map(moss,.10),Map(fog,-.10));
        test(Hint(seen)?.Recall==moss,"本局先揭晓后隐藏，平移后仍能回想关名");
        // BV1cm421K7p8 p1, 2837 s then 3045 s, checked independently at
        // 3211.5 s. Replay only the first two sets of icon/edge detections.
        Board LostAgain(bool later){
            var b=new Board{template="sami",floor=5,ok=true,auto=true,observed=true,source="窗口 · 可见节点"};
            void Put(int x,int y,string name)=>b.nodes.Add(new Spot{
                x=x/1280d,y=y/720d,col=(x-60)/450,row=(y-140)/120,type=name
            });
            if(!later){
                Put(104,263,"作战");Put(104,384,"作战");
                Put(555,263,"作战");Put(555,384,"作战");Put(555,505,"作战");Put(556,142,"不期而遇");
                Put(1005,142,"紧急作战");Put(1006,263,"安全的角落");Put(1006,384,KeyNodes.Lost);Put(1006,505,KeyNodes.Tree);
                b.edges=new(){new[]{0,1},new[]{1,2},new[]{2,3},new[]{2,7},new[]{3,8},new[]{7,8}};
            }else{
                Put(409,263,"作战");Put(409,384,"作战");
                Put(860,263,mystery);Put(860,384,mystery);Put(860,505,mystery);Put(861,142,fog);
                b.edges=new(){new[]{0,1},new[]{0,2},new[]{1,3},new[]{2,3}};
            }
            return b;
        }
        var beforeDrop=LostAgain(false);var afterDrop=LostAgain(true);
        var witness=Game(218,beforeDrop,afterDrop);
        var historyOnly=SamiMemory.Analyze(witness,afterDrop,Array.Empty<Run>(),true);
        test(historyOnly.Hints.GetValueOrDefault(3)?.Recall==KeyNodes.Lost&&
            historyOnly.Hints.GetValueOrDefault(2)?.Recall=="安全的角落"&&afterDrop.nodes[3].type==mystery&&
            SamiRoute.Solve(afterDrop,witness,historyOnly,0,2,2).Main is {Targets:1,Vertical:1}&&
            SamiRoute.Solve(afterDrop,witness,historyOnly,0,2,0).Main?.Targets==0,
            "五层 3 降至 2 后横移地图，两个问号分别回忆为安全和失与得。仍需一次纵移，不能改写原图");
        var cutOff=Game(219,beforeDrop);
        cutOff.Log("密文宣告 · 眼睛 ＋ 惊讶 · 普通");cutOff.Take(afterDrop);
        test(SamiMemory.Analyze(cutOff,afterDrop,Array.Empty<Run>(),true).Hints.GetValueOrDefault(3)?.Recall=="",
            "同一组五层画面之间若已宣告改写，旧失与得作废");
        // BV1mk4y1Q7hD p1 at 3267 s and 3487 s. Coordinates measured
        // separately at each time. The latter capture simulates a stable
        // live pair only for testing the in-run comparison logic.
        Board FadedShop(bool after,string value=KeyNodes.Shop){
            var b=new Board{template="sami",floor=4,ok=true,auto=true,observed=true,source="窗口 · 可见节点"};
            void Add(double x,double y,string type){
                int id=b.nodes.Count;
                b.nodes.Add(new Spot{x=x,y=y,type=type,col=id/2,row=id%2});
            }
            if(after){
                Add(.31875,.28333,"作战");Add(.3148,.4521,"作战");
                Add(.671875,.19861,mystery);Add(.672656,.36806,fog);
            }else{
                Add(.25469,.28333,"杂音干扰");Add(.25469,.45139,"作战");
                Add(.60781,.19861,value);Add(.60703,.36667,"作战");
            }
            b.edges=new(){new[]{0,1},new[]{0,2},new[]{2,3}};
            return b;
        }
        var lit=FadedShop(false);var faded=FadedShop(true);
        var click=Game(80,lit,faded);
        var localTrace=SamiMemory.Analyze(click,faded,Array.Empty<Run>(),true);
        test(localTrace.Hints[2] is {Trace:KeyNodes.Shop,Recall:"",Lead:"",Film:""}&&
            localTrace.Hints[2].Summary.Contains("待核")&&SamiMemory.Align(lit,2,faded)<0&&
            SamiRoute.Solve(faded,click,localTrace,0,3,0).Main?.Targets==0,
            "杂音干扰打完后设备归零，三条连线仍吻合。行商只列本局待核，不给路线加分");
        var solitary=Game(81,FadedShop(false));
        FogAudit.Observe(solitary,faded,new());
        test(solitary.Forecasts.Count==0&&Hint(Game(83,faded),solitary)?.Trace==""&&
            Hint(Game(83,lit,FadedShop(false,KeyNodes.Lost),faded))?.Trace=="",
            "本局待核不做新预测，不跨局复用。两个不同揭晓不能二选一");
        var broken=FadedShop(true);broken.edges.RemoveAt(2);
        var uncertain=FadedShop(true);uncertain.inferred.Add(new[]{0,2});
        var unstable=FadedShop(true);unstable.observed=false;
        test(new[]{broken,uncertain,unstable}.All(a=>Hint(Game(85,lit,a))?.Trace==""),
            "缺竖线、靠推断补线、单帧读数任一不稳定，都不能挂出待核标记");
        var fifth=FadedShop(false,"兴致盎然");fifth.floor=5;
        fifth.nodes[0].type="乐理之灾";
        var afterRewrite=FadedShop(true);afterRewrite.floor=5;
        var postSpell=Game(84,fifth);
        postSpell.Log("密文宣告 · 眼睛 ＋ 惊讶 · 普通");
        postSpell.Take(afterRewrite);
        test(Hint(Game(83,fifth,afterRewrite))?.Trace=="兴致盎然"&&
            Hint(postSpell) is {Trace:"",Recall:"",Lead:""}&&afterRewrite.nodes[2].type==mystery,
            "五层宣告行商后，兴致盎然作废，不能回填旧答案或直接认定已改出的节点");
        // BV1sGVmzoEwn P1, 1343 → 1495 → 1673 → 1811. Coordinates
        // and links are from each scan separately, with no later labels
        // supplied while assessing 1495. Treat them as stable pairs here.
        Board Tape((int x,int y,string label)[] nodes,params (int a,int z)[] links){
            var b=new Board{template="sami",floor=3,ok=true,auto=true,observed=true,source="窗口 · 可见节点"};
            int left=nodes.Min(n=>n.x);
            foreach(var s in nodes)b.nodes.Add(new Spot{x=s.x/1280d,y=s.y/720d,type=s.label,
                col=(int)Math.Round((s.x-left)/451d),row=(int)Math.Round((s.y-142)/121d)});
            foreach(var e in links)b.edges.Add(new[]{e.a,e.z});
            return b;
        }
        var gallery=Tape(new[]{(221,263,"作战"),(221,384,"作战"),(671,263,"紧急作战"),(671,384,"作战"),
             (672,505,"安全的角落"),(1122,384,"作战"),(1123,263,KeyNodes.Shop),(1124,505,"兴致盎然")},
             (0,1),(0,2),(1,2),(2,3),(2,6),(3,4),(3,5),(4,7),(5,7));
        var dim=Tape(new[]{(129,384,"作战"),(579,263,"紧急作战"),(580,384,"作战"),(580,505,"安全的角落"),
             (1031,142,fog),(1031,263,mystery),(1031,505,mystery),(1032,384,fog)},
             (0,1),(1,2),(1,5),(2,3),(2,7),(3,6),(7,6));
        var replay=Game(230,gallery,dim);replay.Difficulty=15;
        var remembered=SamiMemory.Analyze(replay,dim,Array.Empty<Run>(),true);
        test(remembered.Hints.GetValueOrDefault(5)?.Recall==KeyNodes.Shop&&
             remembered.Hints.GetValueOrDefault(6)?.Recall=="兴致盎然"&&
             SamiRoute.Solve(dim,replay,remembered,0,3,2).Main is {Targets:1,Vertical:0}&&
             dim.nodes[5].type==mystery,
             "三层纵移打弄假成真，视野从三降到二。后列已知的行商还能从紧急横走到，骰子不能冒充另一家店");
        var again=Tape(new[]{(388,263,"紧急作战"),(389,384,"作战"),(389,505,"安全的角落"),
             (839,142,"紧急作战"),(839,384,"作战"),(841,263,KeyNodes.Shop),(841,506,"兴致盎然")},
             (0,1),(0,5),(1,2),(1,4),(2,6),(4,6));
        replay.Take(again);
        var low=Tape(new[]{(277,384,"作战"),(277,505,"安全的角落"),(728,384,"作战"),(729,506,"兴致盎然")},
             (0,2),(1,3),(2,3));
        replay.Take(low);
        test(SamiRoute.Solve(low,replay,SamiMemory.Analyze(replay,low,Array.Empty<Run>(),true),0,3,1).Main?.Targets==0,
             "三层再向下打作战，已走的紧急被屏蔽，地图上的旧店不再可达");
        var first=Map(fog);
        var future=Game(20,first,Map(moss));
        test(Blank(SamiMemory.Analyze(future,first,Array.Empty<Run>()).Hints.GetValueOrDefault(2)),
            "回看较早地图时不泄露后续才揭晓的关名");
        var restored=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(seen))!;
        test(Hint(restored)?.Recall==moss,"结构化存档重新加载后保留学习依据");
        restored.Steps.RemoveAt(0);
        test(Blank(Hint(restored)),"撤销唯一观测后重新分析，不沿用先前答案");
        var edited=Game(20,Map(moss));
        edited.Log("密文宣告 · 伤痕 ＋ 惊讶 · 普通");edited.Take(Map(fog));
        test(Blank(Hint(edited)),"记录密文改写后不再用旧图回填本局");
        test(!SamiMemory.Analyze(edited,edited.Steps[0].board!,Array.Empty<Run>()).Altered,
            "回看宣告前的地图不使用后来才发生的密文记录");
        var query=Game(20,Map(fog));query.Map!.edges.Add(new[]{1,2});
        var vertical=Game(1,Map(moss,.1));vertical.Map!.edges.Add(new[]{1,2});
        var wrongPath=Game(2,Map(night,-.05));wrongPath.Map!.edges.Add(new[]{0,2});
        var topology=Hint(query,vertical,wrongPath);
        test(topology?.Votes.Count==1&&topology.Votes.ContainsKey(moss),"同样位置和名称但历史连线不同，筛除不匹配分支");

        var onlyFight=new Run{Id=30};FogAudit.Observe(onlyFight,Map(fog),new());
        test(onlyFight.Forecasts.Count==0&&SamiMemory.Analyze(onlyFight,Map("作战"),new[]{prior},focus:true).Hints.Count==0,
            "正式模式跳过隐藏作战关名预测，保留邻点用于对齐");
        var holdout=new Run{Id=30,Difficulty=12};
        var past=new List<Run>{Game(1,Map(fog),Map(moss,.05)),Game(2,Map(fog,-.03),Map(moss)),
            Game(3,Map(night)),Game(4,Map(night)),Game(5,Map(night)),Game(31,Map(night))};
        void Record(Run r,Board b){FogAudit.Observe(r,b,past,focus:false);r.Take(b);}
        Record(holdout,Map(fog));
        var q=holdout.Forecasts.Single();
        test(q.Guess==moss&&q.Old==night&&q.Votes==5&&!q.Known&&q.Evidence.Contains("揭晓配对"),
            "整局留出 · 合成对照中两组直接揭晓优先于三组未配对样本，排除未来局");
        Record(holdout,Map(fog,-.065));Record(holdout,Map("作战",.05));
        test(holdout.Forecasts.Count==1&&!q.Known&&FogAudit.Evidence(holdout)=="","反复横移不重计，作战标签不当关名");
        Record(holdout,Map(moss,-.08));
        test(q.Hit&&q.Reveal==3&&q.Step==0&&q.Old!=q.Answer&&holdout.Steps[0].board!.nodes[2].type==fog,
            "冻结首次预测，同一揭晓分别核对新版与旧投票，原地图仍隐藏");
        Record(holdout,Map(fog));
        test(holdout.Forecasts.Count==1&&q.Hit,"再次遮蔽不重复计分");
        holdout.Log("私人备注");holdout.StoreNote="隐私";holdout.Bag.Add(new("私有","笔记"));
        var payload=FogAudit.Evidence(holdout);
        test(payload=="","战斗关名不进入重点复盘");
        var privateRun=Game(11,Map(mystery));privateRun.StoreNote="私人笔记";privateRun.Log("私人输入");
        privateRun.Forecasts.Add(new(){Fog=mystery,Area=1,Step=0,Node=2,Guess=KeyNodes.Shop,Answer=KeyNodes.Tree,Reveal=1,Evidence="私人数据"});
        string data=FogAudit.Evidence(privateRun);
        test(data.Contains(KeyNodes.Shop)&&data.Contains(KeyNodes.Tree)&&!data.Contains("私人"),"重点复盘仅交白名单字段，不含私有数据");
        FocusTests.Check(test);
        var conflict=new Run{Id=30};Record(conflict,Map(fog));Record(conflict,Map(moss));Record(conflict,Map(night));
        test(conflict.Forecasts.Single().Excluded&&!conflict.Forecasts[0].Known,"后续出现冲突真值，整例排除");
        var changed=new Run{Id=30};Record(changed,Map(fog));var cipher=Map(moss);cipher.rewrite=true;Record(changed,cipher);
        test(changed.Forecasts.Single().Excluded&&!changed.Forecasts[0].Known,"密文生效画面不能充当真值");
        var guessed=new Run{Id=30};Record(guessed,Map(fog));guessed.Log("密文宣告 · 伤痕 ＋ 惊讶 · 普通");Record(guessed,Map(night));
        test(guessed.Forecasts.Single().Excluded,"密文宣告隔开改造前后的观测");
        var unresolved=new Run{Id=1};Record(unresolved,Map(fog));Record(unresolved,Map(moss));
        test(unresolved.Forecasts.Single().Known&&FogAudit.Stats(unresolved.Forecasts).Contains("覆盖 0/1")&&
            FogAudit.Stats(unresolved.Forecasts).Contains("命中 —"),"不作答进入覆盖率分母，零预测不显示虚假准确率");
        test(PublicRoutes.Data.areas.Length==8&&PublicRoutes.Data.areas.Sum(a=>a.Length)==16&&
            Math.Abs(PublicRoutes.DX-.351)<.002&&Math.Abs(PublicRoutes.DY-.168)<.002&&PublicRoutes.Vertical>=3,
            "公开模板覆盖八个区域，实图校准连线间距");
        var starter=Map(mystery);starter.nodes[1].type="诡秘的预感";starter.nodes[3].type="诡意行商";
        var inside=PublicRoutes.Infer(starter,2);
        test(inside.Unique==""&&!inside.Permits("先行一步")&&!inside.Permits("失与得")&&inside.Permits("不期而遇"),
            "初霜湖泽自然路线排除跨层标签，视野右端不强判为末列");
        var fixedRoute=Map(mystery,0,2);
        fixedRoute.nodes[0].type="先行一步";fixedRoute.nodes[1].type="得偿所愿";
        fixedRoute.nodes.RemoveAt(3);fixedRoute.edges.Add(new[]{0,2});
        var ending=PublicRoutes.Infer(fixedRoute,2);
        test(ending.Unique=="","两列不足以唯一确定终点");
        fixedRoute.nodes.Insert(0,new Spot{x=.05,y=.42,type="先行一步",col=0});
        fixedRoute.nodes[1].x=.40;fixedRoute.nodes[1].col=1;
        fixedRoute.nodes[2].x=fixedRoute.nodes[3].x=.75;fixedRoute.nodes[2].col=fixedRoute.nodes[3].col=2;
        fixedRoute.edges=new(){new[]{1,3}};
        test(PublicRoutes.Infer(fixedRoute,3).Unique=="得偿所愿"&&
             SamiMemory.Analyze(new Run{Id=1},fixedRoute,Array.Empty<Run>()).Hints[3].Lead=="得偿所愿",
            "零历史时公开结构可唯一定位密静林地末列，提供路线推测");
        fixedRoute.edges.Clear();
        test(PublicRoutes.Infer(fixedRoute,3).Unique=="","缺少横向连线时不据结构报唯一答案");
        test(SamiMemory.Pool(7).Count>0&&SamiMemory.Pool(7).SetEquals(SamiMemory.Pool(6)),"永恒之尘常规战斗参考第六层关池");
        var lv=Game(-1,Map(fog),Map(moss));var lv2=Game(-2,Map(fog),Map(moss));
        test(Blank(Hint(current,lv,lv2)),"负编号但无录像来源标记不得入样");
        foreach(var s in lv.Steps.Concat(lv2.Steps))s.board!.source=ReplayImport.Source;
        var loose=Game(-3,Map(moss));loose.Map!.source=ReplayImport.Source;
        test(Blank(Hint(current,loose)),"录像中未经隐藏和揭晓配对的其他节点不能提供额外选票");
        var video=Hint(current,lv,lv,lv2);
        test(video?.Lead==moss&&video.Paired==2&&video.Legacy=="","已复核录像可供预测，重复编号不叠票，不纳入旧投票");
    }
}
