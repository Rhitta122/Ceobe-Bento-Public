namespace Tide;
public sealed partial class Shell {
    static Run TrialBag(params string[] pieces){
        var r=new Run{Floor=4,Difficulty=15};
        foreach(string s in pieces)r.Bag.Add(new Goods(s,BoardKind,id:FindTablet(s)!.id));
        return r;
    }
    static void TestTabletRoutes(Action<bool,string> ok){
        // BV18DNveWER3, 3190.5 to 3214. The target can be selected
        // manually on the only rightward branch. 0.8's baseline is retained.
        var b=new Board{template="sami",floor=4,ok=true,gold=16};
        b.nodes.Add(new Spot{col=0,row=0,x=.22,y=.27,type="紧急作战"});
        b.nodes.Add(new Spot{col=0,row=1,x=.22,y=.45,type="紧急作战"});
        b.nodes.Add(new Spot{col=1,row=0,x=.61,y=.36,type="得偿所愿"});
        b.edges.AddRange(new[]{new[]{0,1},new[]{0,2},new[]{1,2}});
        var c=new RouteChanges(b);c.Skip(0);
        var r=TrialBag("水面","惊讶");
        TabletPaths Options(int key=3,int? points=4,bool all=false,int pin=-1,int start=1)=>
            PlanTablets(b,r,start,key,points,c,all,pin);
        string Snapshot()=>JsonSerializer.Serialize(new{b,r});
        var original=Snapshot();var a=Options().Choices.Single();
        ok(a.At==2&&a.Sync&&a.Held&&a.Way.Need==0&&a.Way.Route.Balance(4)==4&&a.Way.Kinds=="行商"&&
            a.PairName=="水面 ＋ 惊讶"&&a.Effect.Contains("减半")&&Snapshot()==original&&
            SamiReach.Scan(b,r,1,4,c).Single(3)==null,
            "四层横进得偿，水面配惊讶提前看半价店。原图没有这家店，原板和原图都不变");
        r.MerchantGone=true;
        ok(!Options().Choices.Any()&&!Options(all:true).Choices.Any(),"行商已离开时缺板试配也不凭空恢复商店");
        r.MerchantGone=false;r.Bag[0]=r.Bag[0]with{used=true};
        ok(!Options().Choices.Any()&&Options(all:true,pin:2).Choices.Any(x=>x.BoardName=="水面"&&
            !x.Held&&x.Missing.SequenceEqual(new[]{"水面"})),"已用的板只在缺板试配里出现");
        // BV15z421z7Ho, 2870 to 2877. The hidden tile becomes a scout.
        b.nodes[1].type=KeyNodes.Lost;b.nodes[2].type=KeyNodes.Mystery;
        r=TrialBag("到来","繁衍","水面");
        var q=Options(1,0).Choices.Single();
        ok(q.BoardName=="到来"&&q.Sync&&q.Way.Route.Balance(0)==0&&q.Way.Kinds=="先行"&&
           Options(1,0,false,2).Choices.Length==2&&b.nodes[2].type==KeyNodes.Mystery&&
           !Options(1,null).Choices.Any(),"零点从失与得横走。到来配繁衍改出先行，原问号仍隐藏，未知点数不当零点");
        r=TrialBag("水面","迁徙");
        ok(!Options(2,0).Choices.Any(),"不同色普通迁徙只加一点，不能改出树篱");
        r=TrialBag("源石","迁徙");
        var tree=Options(2,0).Choices.Single();
        ok(tree.Way.Need==0&&tree.Way.Route.Entries==1&&tree.Way.Route.Balance(0)==5,
            "横走到迁徙协语，零点回满再付入迷境的一点");
        c.Restore();c.Skip(2);
        var v=Options(2,0).Choices.Single();
        ok(v.At==0&&v.Way.Need==1&&v.Way.Route.Balance(1)==5&&v.Way.Route.Cost==2&&
            !Options(2,1,false,2).Choices.Any(),"纵移到迁徙协语要先有一点。回满不能借给纵移，走过的明牌不参与");
        r=TrialBag("猎手","疑惑");
        ok(Options(0,1).Choices.Single()is{At:0,Sync:false}&&
           Options(0,1).Choices.Single().Way.Route.Balance(1)==0,
           "猎手能将作战改成失与得，普通宣告不算协语");
        r=TrialBag("眼睛","疑惑");
        ok(!Options(0,1).Choices.Any(),"同列竖线不能当作眼睛要求的右侧邻近");
        c.Restore();c.Mark(2,SamiCredit.Plunder);
        ok(!Options(0,1).Choices.Any(),"已有回补的格子不在未核叠加顺序时改写");
        c.ClearMarks();
        ok(Options(0,0).Choices.Single() is {At:2,Sync:true},"眼睛选向右直连格，疑惑协语降两点坍缩");
        r=TrialBag("源石","到来","惊讶");
        b.nodes[2].type=KeyNodes.Shop;
        ok(!Options().Choices.Any(x=>x.At==2)&&Options(3,1,false,2).Choices.Single()is {Sync:true,BoardName:"到来"},
           "手动点中诡意行商可试协语打折，不自动消耗板去改原店，不接受普通改店");
        string[] protect={KeyNodes.Scout,KeyNodes.Lost,KeyNodes.Tree,"命运所指","险路恶敌",
            "哨兵","木裂前兆","未知",""};
        bool safe=true;
        foreach(string t in protect){
            b.nodes[2].type=t;
            safe&=!Options(3,1,true,2).Choices.Any();
        }
        ok(safe,"重点明牌、固定剧情、首领和未识别空格不建议覆盖");
        b.nodes[0].type="紧急作战";b.nodes[2].type="命运所指";
        r.Bag.Add(new Goods("路网","收藏品"));
        ok(!Options(3,1,true,0).Choices.Any(),"本局拿到路网，紧急接命运的候选底路不拿来改店");
        r=TrialBag("离去","拱门","砂石","光芒","兽类","灌木","人类","惊讶");
        b.nodes[2].type="不期而遇";
        ok(!Options().Choices.Any(),"不把随机和多点宣告按单格规划，避免把其他沿途收益重复算进去");
        r=TrialBag("源石","惊讶");b.nodes[2].type="作战";b.nodes[1].type=KeyNodes.Shop;
        var no=Options(3,0,false,2,0).Choices.Single();
        ok(no.Way.Route.Ids.Contains(2)&&no.Way.Route.Balance(0)==0&&no.Way.Count==1,
           "同一主题的已知店和改出来的店只算一类，金线必须经过试改格");
        b.nodes[1].type=KeyNodes.Lost;b.nodes[2].type="作战";
        var through=Options(3,1,false,2,0).Choices.Single();
        ok(through.Way.Kinds=="失与得 → 行商"&&through.Way.Route.Balance(1)==0&&
           through.Way.Route.Ids.SequenceEqual(new[]{0,1,2}),
           "有一点选择竖线先拿失与得，再横进试改的商店");
    }
}
