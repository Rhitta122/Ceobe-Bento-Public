namespace Tide;
internal static class RouteChecks {
    internal static Board EntrySurvey()=>Surveys.List[0].Map();
    internal static Board Cross(){
        var b=new Board{floor=4,ok=true,template="sami",gold=15,source="本地测试"};
        void At(int c,int r,string key)=>b.nodes.Add(new Spot{col=c,row=r,x=.15+.35*c,y=.35+.168*r,type=key});
        At(0,1,"作战");At(1,0,KeyNodes.Lost);At(1,1,KeyNodes.Tree);At(1,2,"不期而遇");
        At(2,0,"得偿所愿");At(2,2,"得偿所愿");
        b.edges=new(){new[]{2,0},new[]{0,3},new[]{2,1},new[]{1,4},new[]{2,5},new[]{3,5}};
        return b;
    }
    // BV122euzrEtk P1 at 1624 s, two visible columns only. The roster,
    // inventory and alternative connections below are separate test inputs.
    static void CheckNetworkTrail(Action<bool,string> ok){
        var b=new Board{floor=3,template="sami",ok=true,source="本地测试"};
        void Node(int x,int row,string key)=>b.nodes.Add(new Spot{
            x=x/1280.0,y=.18+.095*row,col=x<600?2:3,row=row,type=key});
        Node(362,2,"先行一步");Node(362,4,"作战");Node(362,6,"紧急作战");Node(363,0,"诡意行商");
        Node(812,6,"命运所指");Node(814,0,"诡秘的预感");Node(814,2,"凶戾的预感");Node(814,4,"诡秘的预感");
        b.edges=new(){new[]{3,0},new[]{0,6},new[]{1,7},new[]{2,4},new[]{3,5},new[]{5,6},new[]{6,7}};
        var r=new Run{Floor=3,Difficulty=15};
        var original=b.Signature();
        SamiRoute.Result At(int n=2,int option=7)=>SamiRoute.Solve(b,r,new(),n,option,0);
        bool Kept()=>At().Note.Contains("悲观者囚笼");
        ok(!Kept(),"三区实景的紧急接命运不能反推持有路网");
        r.Bag.Add(new("路网","收藏品"));
        ok(!Kept(),"只有背包没有获得层数，不把底路排到最前");
        r.Floor=2;r.Log("获得收藏品 · 路网");r.Floor=3;
        ok(Kept()&&At().Main is {First:4,Targets:0,Cost:0}&&At().Goal.Note.Contains("纵向")&&
            At(1).Note.Contains("补图")&&!At(2,6).Note.Contains("悲观者囚笼"),
            "三区有路网记录才保留三结局线，隔壁普战走不到，命运格不算确认目标");
        foreach(var link in new[]{new[]{1,2},new[]{4,7}}){
            b.edges.Add(link);ok(!Kept(),"紧急或命运任一格有纵线都排除，即使抗干扰为零");
            b.edges.Remove(link);
        }
        b.inferred.Add(new[]{4,2});
        ok(!Kept(),"推测连线不作结局证据");
        b.inferred.Clear();b.rewrite=true;
        ok(!Kept(),"改写画面不按原始地形推断路网");
        b.rewrite=false;
        var linkOut=b.edges[3];b.edges.RemoveAt(3);
        ok(!Kept(),"底格相邻但无连线时不猜结局");
        b.edges.Insert(3,linkOut);
        r.Bag.Add(new("无垠赠礼","收藏品"));
        ok(!Kept()&&b.Signature()==original,"获得无垠赠礼后结束追踪，不改写地图与事件");
    }
    static void CheckCredit(Action<bool,string> ok){
        var r=new Run{Difficulty=15,Floor=4};
        r.ActiveChaos.Add("rogue_3_chaos_8");
        var b=Cross();
        b.edges=new(){new[]{0,2},new[]{1,2},new[]{2,5}};
        var trial=new RouteChanges(b);
        var raw=b.Signature();
        SamiRoute.Result Try(int at,int? balance,int option=4,Board? other=null)=>
            SamiRoute.Solve(other??b,r,new(),at,option,balance,false,trial);
        ok(!trial.Mark(-1,SamiCredit.Migration)&&!trial.Mark(4,SamiCredit.Full)&&
            !trial.Mark(3,(SamiCredit)23)&&Try(0,0).Main?.Targets==0&&trial.Mark(2,SamiCredit.Full),
            "回满试算只标已见树篱，普通树篱不白送抗干扰");
        var zero=Try(0,0);
        ok(zero.Main is {Entries:1,Cost:1,Targets:1} entry&&entry.Balance(0)==5&&
            entry.Bill(0).Contains("迁徙协语回至 6，入迷境 −1 余 5")&&zero.Note.Contains("上限合计减 1")&&
            !zero.Note.Contains("降至")&&Try(1,0).Main==null&&Try(0,null).Main?.Entries==0,
            "迁徙回满的树篱允许零点横向进入，未核余额不计，零点无法先纵移");
        var one=Try(1,1);
        ok(one.Main is {Entries:1,Vertical:1,Cost:2} step&&step.Balance(1)==5&&
            step.Bill(1).Contains("纵移 −1 余 0，迁徙协语回至 6，入迷境 −1 余 5")&&
            one.Note.Contains("上限合计减 2")&&Try(0,0,4,Cross()).Main?.Entries==0&&
            trial.Count==0&&trial.Marked==1&&b.Signature()==raw&&r.HudStats.Count==0,
            "先付再回再进洞，只作用在本张图，路线支出计两次，原图与手记未改");
        trial.ClearMarks();
        ok(Try(0,0).Main?.Targets==0&&trial.Mark(2,SamiCredit.Migration)&&Try(0,0).Main is {Targets:1} single&&
            single.Balance(0)==0&&single.Bill(0).Contains("普通迁徙 +1 余 1")&&
            trial.Mark(2,SamiCredit.None)&&trial.Marked==0,"单独迁徙只加一点并可撤回");
        b.nodes[2].type=KeyNodes.Lost;b.nodes[1].type=KeyNodes.Shop;
        b.edges=new(){new[]{3,2},new[]{2,1},new[]{1,4},new[]{2,5}};
        b.nodes[3].current=true;
        var unmarked=Try(3,1,3);
        ok(!trial.Mark(3,SamiCredit.Plunder)&&unmarked.Main?.Targets==0&&trial.Mark(2,SamiCredit.Plunder)&&
            trial.Mark(1,SamiCredit.Plunder)&&Try(3,0,3).Main==null,"只有一分走不到两段竖线，当前位置不会重复回补");
        var twice=Try(3,1,3);
        ok(twice.Main is {Vertical:2,Cost:2,Targets:1} both&&both.Balance(1)==1&&
            both.Ids.SequenceEqual(new[]{3,2,1,4})&&both.Bill(1).Split("掠夺协语 +1").Length==3&&
            twice.Note.Contains("进店预计余 1 点")&&twice.Note.Contains("上限合计减 2"),
            "掠夺协语逐格标记，模拟失与得后上行到行商。到店读数和实际扣费次数分开");
        r.Bag.Add(new("琥珀伤痕","收藏品"));
        ok(trial.Mark(1,SamiCredit.None)&&Try(3,1,3).Main is {} plain&&plain.Balance(1)==0&&
            Try(3,4,3).Main?.Balance(4)==3,"清除行商一处回补后不能按两次加点");
        trial.ClearMarks();b.nodes[2].type=KeyNodes.Tree;
        // Isolate the two charges at the hedge. Continuing to the reachable
        // shop afterwards can be worth a third charge at this budget.
        var toShop=b.edges[1];b.edges.RemoveAt(1);
        ok(trial.Mark(2,SamiCredit.Full)&&trial.Mark(2,SamiCredit.Migration,true)&&
            Try(3,1).Main is {Entries:1,Vertical:1} full&&full.Balance(1)==6&&full.Cost==2&&
            full.Bill(1).Contains("迁徙协语回至 6，普通迁徙 +1 余 7，入迷境 −1 余 6")&&
            Try(3,0).Main==null&&Try(3,0).Note.Contains("还差 1 点")&&trial.RemoveLast(2)&&Try(3,1).Main?.Balance(1)==5&&
            trial.Mark(2,SamiCredit.Migration)&&trial.Mark(2,SamiCredit.Full,true)&&Try(3,1).Main?.Balance(1)==5,
            "琥珀伤痕改变叠加结果，先回满再加一点与反序不同。仍须先付纵移费用");
        b.edges.Insert(1,toShop);trial.ClearMarks();b.nodes[2].type="作战";
        ok(trial.Mark(2,SamiCredit.Migration)&&Try(3,1,3).Main is {Targets:1} battle&&
            battle.Bill(1).Contains("若战后领取")&&Try(3,1,3).Note.Contains("密文遗赠")&&Try(3,0,3).Main==null&&
            trial.RemoveLast(2)&&Try(3,1,3).Main?.Targets==0,"战后领取才有点数向上，不能先借密文遗赠进场");
    }
    static void StackedForks(Action<bool,string> ok){
        // Compact regression for FsCheck seed 1372635, n=10000, case 9129.
        // The first hedge may be skipped. The second follows a refund
        // that pays both for the vertical move and for entering the maze.
        var b=new Board{template="sami",ok=true,floor=4};
        void Add(int col,int row,string title)=>b.nodes.Add(new Spot{type=title,col=col,row=row,
            x=.1+col*.35,y=.4+row*.18,current=b.nodes.Count==0});
        Add(0,0,"作战");Add(1,0,KeyNodes.Tree);Add(2,1,KeyNodes.Lost);Add(2,0,KeyNodes.Tree);
        b.edges=new(){new[]{0,1},new[]{1,2},new[]{2,3}};
        var session=new Run{Floor=4,Difficulty=15};var edit=new RouteChanges(b);
        SamiRoute.Result Try()=>SamiRoute.Solve(b,session,new(),0,4,0,false,edit);
        edit.Mark(2,SamiCredit.Migration);
        ok(Try().Note.Contains("还差 1 点"),"下个树篱 · 一次回补仅能纵移，入洞仍差一点");
        edit.Mark(2,SamiCredit.Migration,true);
        var result=Try();var way=SamiReach.Scan(b,session,0,0,edit).Best(0);
        ok(result.Main is {Entries:1,Vertical:1,Targets:1} road&&road.Balance(0)==0&&
            !road.Steps[0].EnterTree&&road.Steps[^1].EnterTree&&!result.Note.Contains("还差")&&
            way is {Count:2,Need:0},"下个树篱 · 横走跳过第一个入口，回补两点后纵移进第二个");
        edit.ClearMarks();
        ok(Try().Note.Contains("还差 1 点")&&SamiReach.Scan(b,session,0,0,edit).Best(0)?.Count==1,
            "下个树篱 · 清除试算回补后恢复最小花费");
        // Artificial multi-column map beyond the old depth-first visit limit.
        const int columns=7;
        var dense=new Board{template="sami",ok=true,floor=4};
        var edits=new RouteChanges(dense);
        session.Bag.Add(new("琥珀伤痕","收藏品"));
        for(int x=0;x<columns;x++)for(int y=0;y<4;y++){
            int id=x*4+y;
            string key=x==columns-1?KeyNodes.Lost:new[]{"安全的角落","作战",KeyNodes.Tree,KeyNodes.Mystery}[y];
            dense.nodes.Add(new Spot{col=x,row=y,x=.1+.8*x/(columns-1),y=.17+.18*y,type=key});
            if(y>0)dense.edges.Add(new[]{id-1,id});
            if(x>0)dense.edges.Add(new[]{id-4,id});
            if(x>0&&y>0)dense.edges.Add(new[]{id-5,id});
            if((y+x)%3==0)edits.Mark(id,y==2?SamiCredit.Full:SamiCredit.Migration);
        }
        var route=SamiRoute.Solve(dense,session,new(),SamiRoute.Entrances,2,9,false,edits);
        var four=SamiReach.Scan(dense,session,SamiRoute.Entrances,9,edits);
        ok(route.Main is {Depth:columns} p&&route.Alternate is {Depth:columns} q&&p.First!=q.First&&
            p.Balance(9)>=0&&q.Balance(9)>=0&&p.Ids.Distinct().Count()==p.Ids.Length&&
            four.Error==""&&four.Best(9)?.Count==2,"合成七列图 · 保留不同入口及低估问号的方案，重点连走可达两类");
    }
    internal static void Check(Action<bool,string> ok){
        StackedForks(ok);
        SamiPassage.Check(ok);
        CheckCredit(ok);
        CheckNetworkTrail(ok);
        ProbeCollision.Check(ok);
        var b=Cross();var r=new Run{Difficulty=15,Floor=4};var hints=new MemoryReport();
        var directions=SamiEnvironment.Directions(b,1);
        ok(directions.Contains("下行   树篱之途   −1")&&directions.Contains("另付 1 点")&&
            !SamiEnvironment.Directions(b,0).Contains("纵移")&&SamiEnvironment.Directions(b,-1)=="",
            "浮栏直接提示每段纵移的消耗，右行到树篱只提示另付入洞费");
        var fan=Surveys.List[0].Map();
        foreach(var dot in fan.nodes.Where(x=>x.col is 1 or 2))dot.x=dot.col==1?.515:.867;
        fan.edges=new(){new[]{3,9},new[]{3,8},new[]{4,9},new[]{3,7}};
        var flagged=new RouteChanges(fan);
        ok(flagged.CheckDiagonal(3,9)&&!flagged.CheckDiagonal(3,8)&&!flagged.CheckDiagonal(9,3)&&
            flagged.Toggle(3,9)&&!flagged.CheckDiagonal(3,9)&&fan.edges.Count==4,
            "长斜线两侧都有近邻岔路时核对，排除后撤销提示，不改原图");
        var fullName=new SquadLabels.Vote("纯烬艾雅法拉",.897,.406,"荒芜拉普兰德");
        ok(RosterReader.FullLabel("艾拉",1,fullName)==fullName.Name&&RosterReader.FullLabel("艾拉",2,fullName)=="艾拉"&&
            RosterReader.FullLabel("艾拉",1,fullName with{Gap=.13})=="艾拉","短名只在单次残字且整块名牌强匹配时校正，不混淆艾拉和纯烬艾雅法拉");
        var screen=Cross();screen.source="窗口 · 可见节点";
        var ledger=new Run();ledger.HudStats["抗干扰指数"]="6";ledger.Take(screen);
        ok(SamiRoute.SignalStatus(ledger,0)==IceData.Info.vision[0].status&&SamiRoute.Budget(ledger)==6,
            "视野文字跟随该图读数，不覆盖手记");
        ok(SignalMeter.Budget(ledger,screen,0,true)==0&&SignalMeter.Budget(ledger,screen,0,false)==null&&
            SignalMeter.Budget(ledger,screen,null,false)==null&&SamiRoute.Budget(ledger)==6,
            "纵移后不借上张图余额，保留手记。单帧未核时不自动花点");
        ledger.Log("校正资源 · 抗干扰指数 6");
        ok(SignalMeter.Budget(ledger,screen,null,false)==6&&SignalMeter.Budget(ledger,screen,2,false)==null,
            "当前图手填可用，单帧冲突先求核对");
        SamiRoute.Result Go(int start,int option=2,int? budget=2)=>SamiRoute.Solve(b,r,hints,start,option,budget);
        ok(!Go(-1).Has&&!Go(4).Has&&!Go(5).Has,"未选起点不给导航。右侧节点不倒走横线");
        ok(Go(0).Main is {Vertical:1,Targets:1} p&&p.Ids.SequenceEqual(new[]{0,2,1,4})&&p.Cost<=2,
            "逆序存边可向右走，纵线可上行，按目标找失与得");
        ok(Go(0,2,0).Main is {Vertical:0,Entries:0,Cost:0,Targets:0}&&Go(0,2,null).Main is {Cost:0,Targets:0},
            "抗干扰未知或不足时不会沿纵线去追失与得");
        ok(Go(1,4,2).Main is {Vertical:1,Cost:2,Entries:1,Targets:1}&&Go(1,4,1).Main is {Targets:0},
            "下行与进入深埋迷境各留一点，不能重复花最后一点");
        ok(Go(1,4,2).Main is {} deep&&deep.Bill(2).Contains("纵移 −1 余 1，入迷境 −1 余 0")&&
            deep.Bill(2).Contains("仅预感")&&deep.Steps[0].Fee==2,
            "下行进树篱，先付纵移再付迷境，最后一点扣掉后只剩预感");
        r.Bag.Add(new("指路藤偶","收藏品"));r.Bag.Add(new("琥珀伤痕","收藏品"));
        r.Bag.Add(new("北方拓荒者拐杖","收藏品"));r.Bag.Add(new("仪式铃","收藏品"));
        var extra=Go(1,4,8);var atFour=Go(1,4,4);
        ok(extra.Main is {Cost:2}eight&&eight.Bill(8).Contains("8 → 6")&&extra.Note.Contains("超出 6 的点数还剩 0")&&
            extra.Note.Contains("三成")&&Go(1,4,1).Main?.Targets==0,"超过六点时按实数付费，不预支指路藤偶的随机免单");
        ok(atFour.Note.Contains("拐杖")&&atFour.Note.Contains("仪式铃")&&atFour.Note.Contains("前三步降至下一步"),
            "四点下行进树篱，核对拐杖门槛、仪式铃与视野缩减");
        ok(extra.Note.Contains("16% 变为 0%")&&extra.Note.Contains("最多回 2")&&
            Go(1,4,5).Note.Contains("共加 2 锭")&&!atFour.Note.Contains("共加")&&
            extra.Main!.CompareBill(8)=="纵移 1，入洞 1 · 余 6",
            "拐杖在纵移之后入迷境之前核阈值，琥珀按超出部分计加成，备选列出相同起点的开销");
        r.Bag.Clear();
        var trip=new Run{Difficulty=15,SamiTeam=2,ThirdBonus=2};
        var fog=new Run{Difficulty=15};fog.HudStats["坍缩值"]="14";
        fog.Bag.Add(new("流浪术师的怀乡","收藏品"));
        ok(SamiEnvironment.Collapse(fog,4,"测试").Contains("3 → 5 级")&&
            SamiRoute.Solve(b,fog,hints,1,4,2).Note.Contains("14 → 11，3 → 2 级")&&
            !SamiRoute.Solve(b,fog,hints,1,4,1).Note.Contains("怀乡")&&fog.HudStats["坍缩值"]=="14",
            "进入迷境才减三，N15 当前 14 选加四会跨两个阈值，不改本局坍缩值");
        fog.Difficulty=0;
        ok(SamiEnvironment.Collapse(fog,4,"测试").Contains("3 → 4 级")&&
            SamiEnvironment.Collapse(trip,4,"测试")=="","N0 使用自身阈值，未知坍缩不编造读数");
        var hint=SamiEnvironment.Travel(trip,2,0);
        ok(hint.Contains("N12 起 −1")&&hint.Contains("强化 +1")&&hint.Contains("科学主义 +2")&&
            SamiEnvironment.Travel(trip,4,0).Contains("溢出")&&SamiEnvironment.Travel(trip,5,0).Contains("六层")&&
            SamiEnvironment.Travel(trip,1,0).Contains("重设为 0")&&SamiEnvironment.Travel(trip,7,0).Contains("不触发")&&
            !SamiEnvironment.Travel(trip,8,0).Contains("+2"),"N15 科学主义、三层强化与主层扣点逐项显示，两个特殊区域不套用主层加点");
        var before=SamiRoute.Solve(b,trip,hints,1,4,1);
        ok(before.Main?.Targets==0&&before.Budget==1&&!SamiEnvironment.Travel(new Run{Difficulty=11},4,1).Contains("N12"),
            "明确的加点只在下一层生效，不能借给本层，也不重复扣本层");
        trip.ActiveChaos.Add("rogue_3_chaos_8_a");
        var constrained=SamiRoute.Solve(b,trip,hints,1,4,2);
        ok(constrained.Main?.Cost==2&&constrained.Note.Contains("上限合计减 4")&&
            !SamiEnvironment.Travel(trip,4,0).Contains("生命上限"),"趋同性缺失只按实际掉点次数预警，纵移入迷境标出两次");
        trip.ActiveChaos.Clear();trip.ActiveChaos.Add("rogue_3_chaos_8");
        trip.Bag.Add(new("芽棍","收藏品"));
        var guard=SamiRoute.Solve(b,trip,hints,1,4,2);
        ok(guard.Note.Contains("上限合计减 2")&&guard.Note.Contains("芽棍")&&guard.Main!.Cost==2,
            "趋同性消耗逐次减一上限，芽棍的护盾不能抵通行费");
        trip.ActiveChaos.Clear();trip.ActiveChaos.Add("rogue_3_chaos_5_a");
        trip.Bag.Clear();trip.Bag.Add(new("维度流质","收藏品"));
        ok(SamiEnvironment.Travel(trip,5,0).Contains("重构")&&!SamiEnvironment.Travel(trip,5,0).Contains("+2"),
            "走永恒之尘要核对重构选项，不把科学主义的加点带过去");
        var dust=new Run{Floor=7,Difficulty=15};dust.Bag.Add(new("无垠赠礼","收藏品"));dust.HudStats["希望"]="11/95";
        var warning=SamiEnvironment.Rebuild(dust,1,16);
        ok(warning.Contains("过载还差 2 点")&&warning.Contains("锭还差 34")&&warning.Contains("希望还差 9")&&
           warning.Contains("无垠赠礼")&&SamiEnvironment.Rebuild(dust,3,null).Contains("付后余 0 点"),
           "永恒之尘先核对三项资源，16 锭和 11 希望不能预支商店补给");
        b=Cross();b.edges=new(){new[]{1,2},new[]{2,3},new[]{3,5}};b.nodes[3].type=KeyNodes.Shop;
        var cart=SamiRoute.Solve(b,trip,hints,1,3,2);
        ok(cart.Note.Contains("泛文明悖论")&&cart.Note.Contains("宁静泉流")&&cart.Note.Contains("维修台")&&
            cart.Main?.Balance(2)==0,"行商加价时核对实际货架，分清两种回补的副作用，不提前加点");
        ok(Go(1,3,2).Main is {Vertical:2,Cost:2,Entries:0,Targets:1} two&&two.Ids.SequenceEqual(new[]{1,2,3,5})&&
            two.Bill(2).Contains("纵移 −1 余 1，纵移 −1 余 0")&&Go(1,3,1).Main?.Targets!=1&&Go(1,3,0).Main==null,
            "连走两段竖线花两点，经过树篱可不进入迷境，只有一点不能跨两格");
        b=Cross();
        var plain=b.Signature();
        for(int goal=0;goal<SamiRoute.Goals.Length;goal++)for(int start=0;start<6;start++)for(int money=0;money<=6;money++){
            var solve=Go(start,goal,money);
            foreach(var path in new[]{solve.Main,solve.Alternate}.OfType<SamiRoute.Path>()){
                var ids=path.Ids;
                if(ids.Distinct().Count()!=ids.Length||path.Cost>money||path.Cost!=path.Entries+path.Vertical||path.Cost!=path.Steps.Sum(s=>s.Fee)||
                   path.From!=start||path.Steps.Any(s=>s.EnterTree&&b.nodes[s.To].type!=KeyNodes.Tree))
                    throw new Exception("bad budget or cycle");
                for(int k=1;k<ids.Length;k++){
                    var a=ids[k-1];var z=ids[k];var prev=b.nodes[a];var next=b.nodes[z];
                    if(next.x<prev.x||!b.edges.Any(e=>e.Contains(a)&&e.Contains(z))||path.Steps[k-1].Vertical!=(next.col==prev.col))
                        throw new Exception("unseen link");
                }
            }
        }
        ok(b.Signature()==plain&&r.Steps.Count==0&&b.Here==null,"420 组目标、起点、资源组合逐步核对方向与费用，不写入地图或足迹");
        b.nodes[2].type=b.nodes[3].type=KeyNodes.Mystery;
        hints.Hints[3]=new MemoryHint{Lead=KeyNodes.Lost,Basis="相似记录",Film=KeyNodes.Shop};
        var unsure=Go(0,2,0);
        ok(unsure.Tied&&unsure.Main?.Targets==0&&unsure.Alternate?.Targets==0&&unsure.Main.First!=unsure.Alternate.First,
            "相似录像不计已知收益。同分的两种走法都能看");
        hints.Hints[3].Recall=KeyNodes.Lost;
        ok(Go(0,2,0).Main is {First:3,Targets:1},"可区分同局曾经看清的失与得");
        b.rewrite=true;
        ok(Go(0,2,0).Main?.Targets==0,"密文改变后不沿用旧揭晓");
        b=Cross();b.edges.RemoveAll(e=>e.Contains(1)&&e.Contains(2));
        ok(Go(0).Main?.Targets==0,"相邻一行但无竖线不能上行");
        b.edges.Add(new[]{0,99});ok(!Go(0).Has,"损坏的连线数据不生成路线");
        b=Cross();b.nodes[2].type=KeyNodes.Lost;b.nodes[3].type=KeyNodes.Scout;
        ok(Go(0,6,0).Main?.First==2&&Go(0,7,0).Main?.First==3,"二结局找失与得，三结局找先行一步");
        var scout=Go(0,5,0);
        ok(scout.Main is {Cost:0} free&&free.Balance(0)==0&&scout.Note.Contains("归队时才补")&&
            !scout.Note.Contains("触发归队")&&!Go(0,6,0).Note.Contains("归队时才补"),"先行一步不垫付点数，未走该节点不提示派遣");
        var scoutTree=Cross();
        scoutTree.nodes[1].type=KeyNodes.Scout;
        scoutTree.edges=new(){new[]{0,1},new[]{1,2},new[]{2,5}};
        var down=SamiRoute.Solve(scoutTree,r,new(),0,4,2);
        ok(down.Main is {Vertical:1,Entries:1} scoutPath&&scoutPath.Balance(2)==0&&down.Note.Contains("先付入洞费用")&&
            SamiRoute.Solve(scoutTree,r,new(),0,4,1).Main?.Entries==0,
            "派出锏再下移进迷境，两点先花完，归队不垫最后一点");
        scoutTree.edges=new(){new[]{0,1},new[]{1,4}};
        scoutTree.nodes[4].type=KeyNodes.Tree;
        var direct=SamiRoute.Solve(scoutTree,r,new(),0,4,1);
        ok(direct.Main is {Vertical:0,Entries:1} walk&&walk.Balance(1)==0&&direct.Note.Contains("触发归队")&&
            !SamiRoute.Solve(scoutTree,r,new(),0,4,0).Note.Contains("触发归队"),
            "派出焰影苇草后实线进迷境，一点够用。只过树篱不能假定已归队");
        r.Bag.Add(new("路网","收藏品"));
        ok(!Go(0,7).Goal.Want.Contains(KeyNodes.Scout)&&Go(0,7).Goal.Note.Contains("悲观者囚笼"),"路网到手后切换到下一层命运所指提示");
        r.Bag.Add(new("空无","密文板"));r.Bag.Add(new("伤痕","密文板"));
        ok(!Go(0,6).Goal.Want.Contains(KeyNodes.Lost)&&Go(0,6).Goal.Note.Contains("宣告"),"空无与伤痕齐备后先宣告");
        b.nodes[3].type="紧急作战";b.nodes[2].type="安全的角落";r.HudStats["目标生命值"]="1/9";
        ok(Go(0,1,0).Main?.First==2,"低耐久时先保命，路径不靠未知奖励加分");
        var alert=Go(0,1,0);
        ok(!alert.Note.Contains("紧急作战")&&alert.AlternateNote.Contains("紧急作战"),"查看备选时单独提示该分支的紧急作战风险");
        b.nodes[1].type=KeyNodes.Mystery;b.nodes[2].type=b.nodes[3].type=KeyNodes.Mystery;
        hints=new MemoryReport();
        ok(Go(0,2,1).Main is {First:2,Vertical:0,Targets:0}&&Go(0,2,1).Note.Contains("纵连问号")&&
            Go(0,4,1).Tied&&!Go(0,4,2).Tied,"有余量才优先保留纵移选择，追树篱额外留一点且不预支");
        b.nodes[2].type="作战";r.HudStats.Clear();
        ok(Go(0,2,1).Main?.First==3,"同样只有一个问号可查时，先去不需要纵移的一格");
        b=EntrySurvey();r=new Run{Floor=3,Difficulty=15};string saved=JsonSerializer.Serialize(b);
        const int entry=SamiRoute.Entrances;
        var take=Go(entry,6,0);var tree=Go(entry,4,6);
        ok(take.Main is {First:2,Targets:1,Cost:0} bottom&&bottom.Ids.SequenceEqual(new[]{2,6,10,14,15})&&
            take.Alternate?.First!=2,"年度三层实图，预算为零时走下方入口经失与得、得偿所愿到先行一步");
        ok(tree.Main is {First:0,Targets:1,Entries:1} upper&&upper.Ids.Contains(8)&&!upper.Ids.Contains(6)&&
            tree.Note.Contains("全层")&&tree.Note.Contains("前三步"),"同一张图追树篱走上方入口，预留进迷境费用，提示失去全层视野");
        ok(Go(entry,3,0).Main is {First:1,Targets:1,Risk:1} center&&center.Ids.Contains(9)&&
            Go(entry,3,1).Main is {First:2,Targets:1,Vertical:1} via&&via.Ids.Take(4).SequenceEqual(new[]{2,6,5,9}),
            "同图找行商，有一点可从失与得上行，零点改走中间紧急作战");
        ok(saved==JsonSerializer.Serialize(b)&&r.Steps.Count==0,"逐个比较入口不会生成虚假节点和通路");
        b.nodes[0].current=true;ok(!Go(entry).Has,"识别出当前位置后不再假定任意入口可选");
        b.nodes[0].current=false;b.nodes[1].manual=true;ok(!Go(entry).Has,"手填位置不会被当作自由入口");
        ok(Enumerable.Range(0,7).Select(SamiRoute.View).SequenceEqual(new[]{"仅预感","下一步","下一步","前两步","前三步","前三步","全层"}),
            "常规勘察范围按各档变化");
        foreach(var s in Surveys.List){
            var map=s.Map();var paths=SamiRoute.Graph(map);
            ok(map.Valid()&&s.Walk.Zip(s.Walk.Skip(1)).All(k=>paths[k.First].Any(t=>t.To==k.Second))&&
                s.Marks.Zip(s.Marks.Skip(1)).All(k=>k.First.T<k.Second.T),"实走片段只通过入口能见的连线，原片时间递增 · "+s.Floor);
            for(int cash=0;cash<=Math.Max(6,s.Budget);cash++)for(int goal=1;goal<=9;goal++){
                int origin=SamiRoute.CanCompare(map)?SamiRoute.Entrances:s.Begin;
                var result=s.Compare(map,goal,cash,origin);
                if(!result.Has)throw new Exception($"试走不可达 {s.Bv} {origin} {cash} {goal}");
                foreach(var path in new[]{result.Main,result.Alternate}.OfType<SamiRoute.Path>()){
                    if(path.Ids.Distinct().Count()!=path.Ids.Length||(origin<0?map.nodes[path.First].col!=0:path.Ids[0]!=origin)||
                        path.Ids.Zip(path.Ids.Skip(1)).Any(k=>!paths[k.First].Any(t=>t.To==k.Second))||
                        path.Balance(cash)<0||(!path.Replenished&&path.Cost>cash)||path.Vertical+path.Entries!=path.Cost)throw new Exception("入口复盘越界");
                }
            }
        }
        var climb=Surveys.List[11];var aShop=Surveys.List[12];
        ok(climb.Ledger().Select(x=>x.After).SequenceEqual(new[]{1,2,1,0})&&
            climb.Compare(climb.Map(),5,0,0).Main is {Targets:1,Cost:0}&&
            SamiReach.Scan(climb.Map(),new Run(),0,2).Next(2) is {Need:3,Count:2},
            "洞内回补不提前借给上行，进洞与先行连走至少要留 3 点。只走先行免费");
        ok(aShop.Ledger().Select(x=>x.After).SequenceEqual(new[]{5,4})&&
            aShop.Compare(aShop.Map(),2,1,1).Main is {Targets:1,Cost:1} cheap&&cheap.Ids.SequenceEqual(new[]{1,0,3}),
            "从作战上行进店后，1 点预算绕开紧急直取失与得。录像多打紧急再下行共花 2 点");
        var payUp=Surveys.List[13];
        ok(payUp.Compare(payUp.Map(),4,3,1).Main is {Vertical:1,Entries:1} twice&&twice.Balance(3)==1&&
            payUp.Compare(payUp.Map(),4,1,1).Main is {Vertical:0,Entries:0,First:3}&&
            payUp.Ledger().Select(t=>t.After).SequenceEqual(new[]{2,1}),
            "上行到普通树篱并进迷境，3 点要花 2 点。只有 1 点直走命运，不能借用别局的迁徙效果");
        var pair=Surveys.List[9];var doubleTree=pair.Map();
        ok(pair.Compare(doubleTree,4,1,1).Main is {Vertical:1,Entries:1} doublePay&&doublePay.Balance(1)==5&&
            pair.Compare(doubleTree,4,1,1,false).Main?.Entries==0&&pair.Compare(doubleTree,4,0,1).Main?.Vertical==0&&
            pair.Ledger().Select(t=>t.After).SequenceEqual(new[]{5,6,5}),"双树篱起点不重领。上行需一点，回满后进迷境，未宣告时需两点");
        var back=Surveys.List[8];var home=back.Map();
        var chase=Surveys.List[10];var fifthAfterShop=chase.Map();
        var rest=chase.Compare(fifthAfterShop,2,1,1);
        ok(chase.Ledger().Select(x=>x.After).SequenceEqual(new[]{2,3,2})&&
            chase.Compare(fifthAfterShop,2,2,1).Main is {Vertical:2,Targets:1} found&&found.Balance(2)==0&&
            found.Ids.Take(4).SequenceEqual(chase.Walk)&&rest.Main is {First:4,Cost:0}&&rest.Note.Contains("还差 1 点"),
            "五层行商往失与得要两次上行，试算拒绝预支实录里的战后 +1，只有一点时建议去安全的角落");
        var walked=new RouteChanges(home);
        var encoded=home.Signature();
        ok(walked.Mark(1,SamiCredit.Migration)&&walked.Skip(1)&&walked.Credit(1)==SamiCredit.None&&
            !walked.Mark(1,SamiCredit.Full)&&!walked.Toggle(0,2)&&!walked.Toggle(1,2)&&
            !walked.Skip(-1)&&!walked.Skip(7)&&walked.Skipped==1&&
            SamiRoute.Graph(home,walked)[1].Length==0&&SamiRoute.Graph(home,walked)[2].All(x=>x.To!=1)&&
            !SamiRoute.Solve(home,new Run{Floor=2},new(),1,4,3,false,walked).Has&&
            SamiRoute.Solve(home,new Run{Floor=2},new(),0,4,3,false,walked).Main?.Entries==0&&
            SamiEnvironment.Directions(home,1,walked).Contains("已走过")&&
            walked.Skip(1,false)&&walked.Skipped==0&&home.Signature()==encoded,
            "已走格周围连线双向排除，不重复回补、不隔格跨越、不改原图");
        var shortOne=back.Compare(home,4,2,0);
        ok(back.Ledger().Select(t=>t.After).SequenceEqual(new[]{2,1,0,1})&&
            back.Compare(home,4,3,0).Main is {Cost:3,Vertical:2,Entries:1} paidThree&&
            paidThree.Balance(3)==0&&shortOne.Main?.Entries==0&&shortOne.Note.Contains("还差 1 点")&&
            shortOne.Note.Contains("纵移 2 次")&&back.Compare(home,4,0,0).Note.Contains("还差 3 点")&&
            !back.Compare(home,4,0,3).Note.Contains("还差"),
            "二层先行下行两格再进迷境至少三点。归队在扣款之后，已越过的树篱不提示补差");
        var circuit=Surveys.List[7];var original=circuit.Map();var afterChange=circuit.Map(true);
        var afterWalk=circuit.Compare(afterChange,8,3,1).Main;
        ok(original.nodes[3].type=="兴致盎然"&&afterChange.nodes[3].type==KeyNodes.Scout&&
            circuit.Compare(original,8,4,0).Main?.Targets==1&&afterWalk is {Targets:2,Cost:1}&&
            afterWalk.Ids.SequenceEqual(new[]{1,3,2})&&circuit.Compare(afterChange,8,0,1).Main?.Targets==1&&
            circuit.Ledger().Select(q=>q.After).SequenceEqual(new[]{3,2})&&
            !circuit.Compare(afterChange,8,3,0).Has,
            "三层绕路从安全的角落开始改写，听凛视拿路网后上行接失与得。宣告前不预支先行一步");
        var fourMoves=Surveys.List[6];var grid=fourMoves.Map();var receipts=fourMoves.Ledger().ToArray();
        ok(receipts.Select(r=>r.After).SequenceEqual(new[]{4,3,4,3,2,3,2})&&
            receipts.All(r=>fourMoves.Marks.Any(m=>m.T==r.Event.Time)&&fourMoves.Walk.Contains(r.Event.Node))&&
            fourMoves.Walk.Zip(fourMoves.Walk.Skip(1)).Where(z=>grid.nodes[z.First].col==grid.nodes[z.Second].col)
                .Select(z=>z.Second).SequenceEqual(new[]{1,0,5,9}),"三层实录按先后核对两次上行、两次下行、一次入迷境和两次补点");
        var shortTrip=fourMoves.Compare(grid,4,2,fourMoves.Begin);
        ok(shortTrip.Main is {Cost:2,Vertical:1,Entries:1} paid&&paid.Ids.Contains(8)&&!paid.Ids.Contains(9)&&
            shortTrip.Note.Contains("进店预计余 0 点")&&shortTrip.Note.Contains("12 锭"),"两点进迷境后不能预支回层或店内补给，行商按到店余额提示");
        ok(!SamiRoute.Solve(grid,new Run{Floor=3,Difficulty=15,MerchantGone=true},new MemoryReport(),2,4,2,false).Note.Contains("设备维护装置")&&
            !SamiRoute.Solve(grid,new Run{Floor=3,Difficulty=15},new MemoryReport(),5,3,6,false).Note.Contains("设备维护装置"),"行商已走或到店满点时不建议买设备");
        var chain=Surveys.List[3];var over=chain.Map();
        var lossShop=Surveys.List[5];var exit=lossShop.Map();
        ok(lossShop.Compare(exit,3,1,0).Main is {Targets:1,Cost:1,Vertical:1} both&&both.Ids.SequenceEqual(new[]{0,2,3})&&
            lossShop.Compare(exit,3,0,0).Main is {Targets:1,Cost:0} straight&&straight.Ids.SequenceEqual(new[]{0,3})&&
            lossShop.Compare(exit,3,0,1).Main?.Targets==0,"五层上路留一点连走失与得、行商，零点只能直达，走到下路不可凭空跨过去");
        var hedge=Surveys.List[4];var descent=hedge.Map();
        var local=new RouteChanges(descent);var intact=descent.Signature();
        bool Paid(int k)=>SamiRoute.Solve(descent,new Run{Floor=2},new MemoryReport(),1,4,k,true,local).Main?.Entries==1;
        ok(Paid(2)&&local.Toggle(2,1)&&!Paid(2)&&local.Toggle(1,2)&&Paid(2)&&
            !local.Toggle(-1,0)&&!local.Toggle(1,1)&&!local.Toggle(0,2)&&!local.Toggle(1,5)&&
            intact==descent.Signature(),"排除误判竖线双向有效，恢复后不跨格，不补斜线，不污染原图");
        descent.edges.RemoveAll(e=>e.SequenceEqual(new[]{1,2}));var missing=descent.Signature();
        ok(!Paid(2)&&local.Toggle(1,2)&&!Paid(1)&&Paid(2)&&local.Added(2,1)&&
            SamiRoute.Graph(hedge.Map(),local)[1].Count(l=>l.To==2)==1&&
            missing==descent.Signature(),"只为当前图补相邻竖线，仍扣纵移与迷境两笔，不写回");
        local.Reset();ok(!Paid(2)&&local.Count==0,"恢复识别后移除手补的通路");
        descent=hedge.Map();
        ok(hedge.Compare(descent,hedge.Goal,2,hedge.Begin).Main is {First:2,Cost:2,Entries:1,Vertical:1}&&
            hedge.Compare(descent,hedge.Goal,1,hedge.Begin).Main?.Entries==0,"二层下行进迷境按录像实耗两点，一点不预支");
        ok(chain.Compare(over,2,8).Main is {First:0,Targets:1} rich&&rich.Ids.Take(4).SequenceEqual(new[]{0,3,4,7})&&
           chain.Compare(over,2,0).Main is {First:1,Targets:1,Vertical:0} poor&&poor.Ids.Take(3).SequenceEqual(new[]{1,4,7}),
           "四层行商下接失与得，再往右接先行一步，零抗干扰改走中路");
        var five=Surveys.List[2];var split=five.Map();
        ok(five.Compare(split,2,4).Main is {First:1,Targets:1}&&five.Compare(split,3,4).Main is {First:1,Targets:1}&&
           five.Compare(split,4,0).Main is {Targets:0},"五层同分先保留三条出路，不能预支树篱费用");
        b=split;r=new Run{Floor=5,StoreNote="本来想洗劫，最后没打"};
        ok(Go(entry,3,4).Note.Contains("自然条款")&&Go(entry,3,4).Main?.Targets==1,"低锭行商提示商店战斗代价，不从自由备注猜状态");
        r.MerchantGone=true;var closed=Go(entry,3,4);
        ok(closed.Main?.Targets==0&&closed.Goal.Note.Contains("已离开")&&
            Go(5,4,4).Main?.Targets==1,"行商离开后只按通路处理，后面的树篱仍可走");
        b=Cross();r=new Run{Floor=3,Difficulty=15};r.Bag.Add(new("路网","收藏品"));
        r.Log("获得收藏品 · 路网");r.Floor=4;
        b.nodes[2].type=KeyNodes.Shop;b.nodes[3].type="紧急作战";b.nodes[5].type="命运所指";
        b.edges.RemoveAll(e=>e.Contains(1));b.edges.Add(new[]{2,4});
        var gate=Go(0,7,0);
        ok(gate.Main is {First:3,Targets:0}&&gate.Note.Contains("底路")&&gate.AlternateNote.Contains("断线")&&
            b.nodes[5].type=="命运所指","路网次层沿底部紧急保留命运候选，不把候选计为已确认事件");
        ok(Go(0,1,0).Main?.First==2&&Go(0,6,0).Main?.First==2,"稳健与二结局不会被三结局的候选引走");
        b.edges.Add(new[]{2,3});
        ok(!Go(0,7,0).Note.Contains("底路"),"紧急节点存在纵向通道时不套底路规则");
        b.edges.RemoveAt(b.edges.Count-1);
        r.Steps.Clear();r.Log("获得收藏品 · 路网");
        ok(Go(0,7,0).Main?.First==2,"刚拿路网的本层不提前锁定下层事件");
        r.Bag.Add(new("伤痕","密文板"));r.Bag.Add(new("空无","密文板"));
        ok(Shell.DeclareTotems(r,"伤痕","空无")&&!Go(0,6,0).Goal.Want.Contains(KeyNodes.Lost),
            "宣告会消耗密文板，已用的组合不会令规划退回找失与得");
        b.nodes[3].type="命运所指";b.nodes[5].type="得偿所愿";
        ok(Go(0,6,0).Main is {First:3,Targets:0}&&Go(0,6,0).Note.Contains("刚改出"),"宣告后右侧唯一的命运只作候选");
        r.Bag.Add(new("树痕之盔","收藏品"));
        ok(Go(0,6,0).Main?.First==2&&Go(0,6,0).Goal.Note.Contains("戴上头盔"),"拿盔后不再追已经处理的命运");
    }
}
