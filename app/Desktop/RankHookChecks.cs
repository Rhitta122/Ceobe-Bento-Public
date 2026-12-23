namespace Tide;
// Use a hand-built board: no player history, recorded answer, or sampled clip.
internal static class RankHookChecks {
    internal static void Run(Action<bool,string> test){
        var b=SamiCoachChecks.Fixture();
        var empty=new Run{Id=1,Difficulty=15};
        MemoryHint Snapshot()=>SamiMemory.Analyze(empty,b,Array.Empty<Run>(),true).Hints[1];
        var old=Snapshot();
        string saved=JsonSerializer.Serialize(b);
        test(old.ScoutScores is {Length:5}&&old.ScoutCuts==null,"增量 · 没有同帧图标沿用原版");
        var spec=TrainedCoach.Upgrade;
        test(spec!=null&&spec.methods.Any(x=>x!="original"),"增量 · 哈希、四项目标和实际权重一致");
        if(spec==null)return;
        if(spec.methods[3]=="density"){
            var column=new MemoryReport();
            for(int i=1;i<=3;i++)column.Hints[i]=new(){ScoutScores=new[]{.05,.05,.05,.48,.37},
                ScoutCuts=(double[])spec.thresholds.Clone()};
            var tip=TrainedCoach.Scout(b,column,0,1,5,1,new RouteChanges(b),i=>"位"+i);
            test(tip.Contains("先行一步")&&tip.Contains("同分")&&tip.Contains("不能定位")&&
                !tip.Contains("位1")&&!tip.Contains("位2")&&!tip.Contains("位3")&&
                tip.Contains("实线纵移")&&JsonSerializer.Serialize(b)==saved,
                "增量 · 仅列级信号不靠固定行序或纵移出口点名某一格");
        }
        var observed=new List<SamiLattice.Hit>();
        void At(int column,int row,string kind)=>observed.Add(new(216+column*427,145+row*57,row,kind,920,252));
        At(0,3,KeyNodes.Shop);
        for(int i=0;i<3;i++){At(1,i*2+1,KeyNodes.Mystery);At(2,i*2+1,"凶戾的预感");}
        b.ScoutSight=SamiLattice.Describe(observed);
        test(b.ScoutSight.Length==7&&b.ScoutSight[0]==new NodeSight.Icon(216,3,KeyNodes.Shop,920,252)&&
            JsonSerializer.Serialize(b)==saved&&JsonSerializer.Deserialize<Board>(saved)!.ScoutSight==null,
            "增量 · 当帧图标不随存档保存，旧局不回填");
        var same=Snapshot();
        var shape=FilmStudy.Observed(b,1,15,out int row)!;
        var state=new NodeKernel.View(3,1,"???","?1","11?","111",0,0,0,0,new());
        test(row==0&&shape==new FilmStudy.Pattern(3,state.shape,state.vertical,state.left,state.right)&&
             NodeSight.Context(state,b.ScoutSight).curr==2,"增量 · 当前列从一计行，邻列可见行商不算已到过");
        var numeric=(double[])old.ScoutScores!.Clone();
        bool active=spec.Apply(state,b.ScoutSight,numeric);
        test(active&&same.ScoutScores!.SequenceEqual(numeric)&&same.ScoutCuts!.SequenceEqual(spec.thresholds)
            &&Enumerable.Range(0,4).All(i=>TrainedCoach.Gate(same,i)==spec.thresholds[i])
            &&same.ScoutScores![4]==old.ScoutScores[4]&&Enumerable.Range(0,4).All(i=>spec.methods[i]!="original"||
               same.ScoutScores[i]==old.ScoutScores[i]&&TrainedCoach.Gate(old,i)==TrainedCoach.Gate(same,i)),
             "增量 · 分目标原样接入，未通过的分值与门槛均不变");
        test(same.Total==0&&same.Lead==""&&b.nodes[1].type==KeyNodes.Mystery&&
              ProbeReview.Record(empty,b,1,same) is {Model:110},"增量 · 只留过线记录，不写答案");
        var before=JsonSerializer.Deserialize<Board>(saved)!;
        before.nodes[4].type=KeyNodes.Shop;
        before.time=b.time.AddSeconds(-3);
        var restricted=TrainedCoach.Node(b,1,new[]{before},new("","",new(){KeyNodes.Tree}),new());
        var origin=TrainedCoach.Predict(shape,row,2);
        spec.Apply(state with{known=2},b.ScoutSight,origin);
        test(restricted is {Length:5}&&restricted[0]==-1&&restricted[1]==-1&&restricted[2]==origin[2]&&restricted[3]==-1&&
             TrainedCoach.Node(b,1,Array.Empty<Board>(),new("",KeyNodes.Tree),new())==null,
             "增量 · 先前见过与本帧可见分离，不能越过公开规则或固定格");
        before.time=b.time.AddSeconds(1);
        test(TrainedCoach.Node(b,1,new[]{before},new(),new())!.SequenceEqual(numeric),
             "增量 · 后续揭晓对当前得分无影响");
        b.inferred.Add(new[]{2,3});
        test(TrainedCoach.Node(b,1,Array.Empty<Board>(),new(),new())==null,"增量 · 缺线推测不生效");
        b.inferred.Clear();
        b.rewrite=true;
        test(TrainedCoach.Node(b,1,Array.Empty<Board>(),new(),new())==null,"增量 · 排除密文改写");
        b.rewrite=false;
        b.ScoutSight=Enumerable.Repeat(b.ScoutSight[0],129).ToArray();
        var invalid=Snapshot();
        test(invalid.ScoutCuts==null&&invalid.ScoutScores!.SequenceEqual(old.ScoutScores!),
             "增量 · 超出图标上限时四类一起回落至旧方案");
    }
}
