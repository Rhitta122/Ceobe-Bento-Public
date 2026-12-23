using BG=Tide.BossGuide;
namespace Tide;
internal static class SamiCoachChecks {
    internal static Board Fixture(){
        var b=new Board{template="sami",floor=3,auto=true,ok=true,observed=true,source="窗口 · 可见节点"};
        void Add(int col,int r,string name)=>b.nodes.Add(new Spot{col=col,row=r,type=name,x=.16+PublicRoutes.DX*col,y=.23+PublicRoutes.DY*r});
        Add(0,1,"凶戾的预感");b.nodes[0].current=true;
        for(int i=0;i<3;i++)Add(1,i,KeyNodes.Mystery);
        for(int i=0;i<3;i++)Add(2,i,"凶戾的预感");
        b.edges=new(){new[]{0,1},new[]{0,2},new[]{2,3},new[]{1,4},new[]{2,5},new[]{3,6}};
        return b;
    }
    // Independent interval oracle for a single approach. No path search or
    // probabilities in the oracle. Use a single controlled score, compare only
    // the reachable set and fee against the oriented, potentially partial chain.
    static void CheckSideAccess(Action<bool,string> test){
        int cases=0;
        for(int n=2;n<=4;n++)
        for(int mask=0;mask<1<<(n-1);mask++)
        for(int entry=0;entry<n;entry++)
        foreach(bool reverse in new[]{false,true}){
            var b=new Board{template="sami",floor=3,auto=true,ok=true,observed=true,source="窗口 · 可见节点"};
            double Y(int i)=>.22+PublicRoutes.DY*i;
            b.nodes.Add(new Spot{x=.14,y=Y(entry),col=0,row=0,current=true,type="凶戾的预感"});
            b.edges.Add(new[]{0,entry+1});
            for(int i=0;i<n;i++){
                b.nodes.Add(new Spot{col=1,row=i,x=.14+PublicRoutes.DX,y=Y(i),type=KeyNodes.Mystery});
                if((mask>>i&1)==1)b.edges.Add(reverse?new[]{i+2,i+1}:new[]{i+1,i+2});
            }
            var trial=new RouteChanges(b);string signature=b.Signature();
            for(int dest=0;dest<n;dest++){
                int min=Math.Min(entry,dest),steps=Math.Abs(entry-dest);
                int required=((1<<steps)-1)<<min;
                var report=new MemoryReport();
                for(int j=0;j<n;j++){
                    double v=j==dest?.44:.001;
                    report.Hints[j+1]=new(){ScoutScores=new[]{.01,v,v,.01,.98-2*v}};
                }
                foreach(int? money in new int?[]{null,0,1,2,3,4,5})
                foreach(int target in new[]{3,4}){
                    int total=steps+(target==4?1:0);
                    bool eligible=(mask&required)==required&&(money??0)>=total;
                    string t=TrainedCoach.Scout(b,report,0,entry+1,target,money,trial,i=>"候选位"+i);
                    if(t.Contains("弱线索")!=eligible||
                        eligible&&(!t.Contains("候选位"+(dest+1))||steps>0&&!t.Contains($"纵移需 {steps} 点")||
                        target==4&&steps>0&&!t.Contains($"共需 {total} 点"))||b.Signature()!=signature)
                        throw new InvalidOperationException($"单入口核对失败 {n}/{mask}/{entry}/{dest}/{target}/{money} · {t}");
                    cases++;
                }
            }
        }
        test(cases==4816,"专项 · 单入口上下行、所有断线组合、逐点扣费及树篱预留共 4816 组，无试算写回");
    }
    internal static void Check(Action<bool,string> test){
        test(TrainedCoach.Ready,"专项 · 训练摘要、62 稿与原年度库吻合，14 稿未进入训练");
        var p=TrainedCoach.Predict(new FilmStudy.Pattern(3,"??战?","110","123?","1211"),1,5);
        var answer=new[]{.060211866430,.097127058692,.056696254717,.092849391898,.693115428262};
        test(p.Length==5&&p.Zip(answer).All(t=>Math.Abs(t.First-t.Second)<1e-10),"专项 · 运行分值与 Python 五类结果逐项一致");
        CheckSideAccess(test);
        var b=Fixture();
        var r=new Run{Difficulty=15};
        var live=SamiMemory.Analyze(r,b,Array.Empty<Run>(),true);
        test(live.Hints[1].ScoutScores?.Length==5&&live.Hints[1].Total==0&&live.Hints[1].Lead==""&&b.nodes[1].type==KeyNodes.Mystery,
            "专项 · 实际识图入口接入探查分，不加票、不改格");
        r.Difficulty=14;
        test(SamiMemory.Analyze(r,b,Array.Empty<Run>(),true).Hints.Values.All(h=>h.ScoutScores==null),"专项 · 其他难度保留既有策略");
        var prev=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(b))!;
        prev.nodes[4].type=KeyNodes.Shop;
        double[] At(double seconds){prev.time=b.time.AddSeconds(seconds);return TrainedCoach.Node(b,1,new[]{prev},new())!;}
        test(At(1).SequenceEqual(At(-.5))&&At(-1)[1]<At(1)[1]&&
             TrainedCoach.Node(b,1,new[]{prev},new("",KeyNodes.Tree))==null&&
             TrainedCoach.Node(b,1,new[]{prev},new("","",new(){KeyNodes.Tree}))![1]<0,
             "专项 · 排除同帧、事后与固定格，保留公开路线限制");
        var report=new MemoryReport();
        for(int i=1;i<=3;i++)report.Hints[i]=new(){ScoutScores=new[]{.05,.05,.05,.05,.8}};
        report.Hints[3].ScoutScores=new[]{.05,.33,.39,.05,.18};
        var changes=new RouteChanges(b);
        string Tip(int? cash,int option=3)=>TrainedCoach.Scout(b,report,0,1,option,cash,changes,i=>"位"+i);
        test(Tip(null).Contains("暂时")&&Tip(0).Contains("暂时")&&Tip(1).Contains("位2")&&Tip(1).Contains("位3")&&Tip(1).Contains("纵移需 1")&&Tip(1).Contains("第2格可接第3格"),
             "专项 · 抗干扰未核与零点不能纵移，实线可接第三格");
        test(Tip(1,2).Contains("暂时")&&Tip(1,2).Contains("实线纵移")&&!Tip(null,2).Contains("实线纵移"),
             "专项 · 模型没有线索时仍列出实线备选，不透支未核点数");
        test(Tip(1,4).Contains("暂时")&&Tip(2,4).Contains("进迷境另留 1")&&Tip(2,1)=="","专项 · 树篱另留进洞点，常规路线不启用定向推测");
        // Edge-only cases. Only an explicit inspection may add weak guidance
        // for a single approach. No target is ever added to the route itself.
        {
            var linear=Fixture();linear.edges.RemoveAt(1);linear.edges.Add(new[]{1,2});
            var trial=new RouteChanges(linear);
            string Inspect(int? n,int goal=4,int target=1)=>TrainedCoach.Scout(linear,report,0,target,goal,n,trial,i=>"位"+i);
            string old=linear.Signature();
            test(Inspect(3).Contains("第3格")&&Inspect(3).Contains("纵移需 2")&&Inspect(3).Contains("进迷境另留 1")&&
                 !Inspect(2).Contains("第3格")&&!Inspect(2).Contains("位3"),"专项 · 仅一条前路时三点可连做两次纵移再入洞，两点不够");
            test(Inspect(2,3).Contains("第3格")&&!Inspect(1,3).Contains("第3格")&&
                !Inspect(null,3).Contains("实线纵移")&&!Inspect(100,3).Contains("实线纵移")&&linear.Signature()==old,
                "专项 · 只试算已核余额，不凭推测改格，不预扣");
            test(Inspect(3,4,-1)==""&&Inspect(3,4,0)=="","专项 · 单独入口需主动选中才展示弱提示");
            linear.edges.RemoveAt(linear.edges.Count-1);
            test(!Inspect(4).Contains("第3格")&&!Inspect(4).Contains("位3"),"专项 · 缺首段竖线时不跨越相邻格");
            linear.edges[0]=new[]{0,3};linear.edges.Add(new[]{2,1});
            (report.Hints[1],report.Hints[3])=(report.Hints[3],report.Hints[1]);
            test(Inspect(3,4,3).Contains("位1")&&Inspect(3,4,3).Contains("共需 3 点")&&!Inspect(2,4,3).Contains("位1"),
                "专项 · 从下往上反向连接，每次扣一点，另留入洞");
            (report.Hints[1],report.Hints[3])=(report.Hints[3],report.Hints[1]);
        }
        b.edges.RemoveAt(2);
        test(!Tip(2).Contains("位3"),"专项 · 删除实线后不能跨格");
        b.edges.Add(new[]{2,3});b.nodes[1].type=KeyNodes.Shop;
        test(Tip(2)=="","专项 · 可达明牌优先");
        b.nodes[1].type=KeyNodes.Mystery;b.rewrite=true;
        test(Tip(2)==""&&TrainedCoach.Node(b,1,new[]{prev},new())==null,"专项 · 密文改写不作原图");
        b.rewrite=false;changes.Skip(2,true);
        test(Tip(2)=="","专项 · 跳过格与手改线停用");
        r.Difficulty=15;r.BossGoal="2";r.Team=new(){"伊内丝"};r.HudStats["希望"]="12";
        var all=BG.Build(r,BG.Resolve(r)!);
        var options=BG.RankTicket(r,all,"近卫",0,new[]{new BG.Ticket("玛恩纳"),new BG.Ticket("锏")});
        var raw=options.First(x=>x.Person.name=="玛恩纳");
        var pick=raw with{Score=10,Gains=new[]{"补输出"},Lost=Array.Empty<string>(),Cost=6,Budget=12};
        test(TrainedCoach.Pairing(r,pick).Contains("已有伊内丝时，37 稿中有 32 稿随后首招玛恩纳"),
             "专项 · 同券共现以先有队友为条件，每稿只计一次");
        test(new[]{pick with{Temporary=true},pick with{Direct=true},pick with{Budget=4},pick with{Budget=null},
            pick with{Lost=new[]{"续航"}},pick with{Promote=true}}.All(x=>TrainedCoach.Pairing(r,x)==""),
            "专项 · 临招、直升、希望不足或未核、损失能力及未核进阶不套首招");
        var other=pick with{Person=BG.Actors["锏"]};
        test(TrainedCoach.TieBreak(r,new[]{other,pick})[0]==pick&&
             TrainedCoach.TieBreak(r,new[]{other with{Score=11},pick})[0].Score==11&&
             TrainedCoach.TieBreak(r,new[]{other with{Cost=5},pick})[0].Cost==5,"专项 · 同分同费可作参考，不越过分数与价格");
        r.Difficulty=13;
        test(TrainedCoach.Pairing(r,pick)==""&&TrainedCoach.TieBreak(r,new[]{other,pick})[0]==other,"专项 · N13 不使用 N15 同券排序");
    }
}
