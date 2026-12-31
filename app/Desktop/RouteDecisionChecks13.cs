namespace Tide;

// Run under the active test catalogue. These boards never enter a journal.
internal static class RouteDecisionChecks13
{
    internal static void Check(Action<bool,string> ok){
        if(Catalog.Sui)Garden(ok);
        if(Catalog.Sarkaz)Story(ok);
        if(Catalog.Sami)Ice(ok);
    }
    static void Garden(Action<bool,string> ok){
        var b=GardenData.Read<Board[]>("illustrations")[0];
        b.edges=new(){new[]{4,5}};
        b.Garden!.Paid=new[]{new[]{4,5}};b.Garden.Prices=new[]{4};
        b.nodes[4].type="紧急作战";
        var r=new Run{Difficulty=18};r.Take(b);
        var g=GardenData.Info(r);g.OverLife=2;g.Bound=true;g.Reserve=4;r.HudStats["票券"]="7";
        var before=JsonSerializer.Serialize(r);
        var advice=GardenPlan.Compare(r,b);
        ok(b.Valid()&&GardenPlan.Explain(r,b,4,3).Value==9&&GardenReach.Find(r,b,4).At(0)?.Fee==3&&
            advice.Caution&&advice.Notice.Contains("可达")&&advice.Notice.Contains("紧急作战")&&
            advice.Choices.Count==0&&GardenPlan.Best(r,b).Count==0&&before==JsonSerializer.Serialize(r),
            "界园 · 低生命唯一纵移仍可查路，低收益不列推荐，不写档");
        void Blocked(string reason){
            var report=GardenPlan.Compare(r,b);
            ok(report.Choices.Count==0&&!report.Caution&&report.Notice.Contains(reason)&&
                GardenReach.Find(r,b,4).Routes.Length==0,"界园 · 拦截原因 "+reason);
        }
        r.HudStats["票券"]="6";Blocked("预留");
        r.HudStats["票券"]="2";Blocked("不足");
        g.Bound=false;Blocked("余额待核");g.Bound=true;r.HudStats["票券"]="7";
        b.Garden.Paid=Array.Empty<int[]>();Blocked("待核 ×3");
        b.Garden.Paid=new[]{new[]{4,5}};b.nodes[4].type="未知";Blocked("未看清");
        b.nodes[4].type="紧急作战";g.OverLife=8;
        ok(GardenPlan.Compare(r,b) is {Caution:false,Choices.Count:1,Notice:""},"界园 · 风险解除后恢复正常纵移推荐");
        g.Aim="先保命";var safe=GardenPlan.Compare(r,b);g.Aim="均衡";
        ok(safe.Caution&&safe.Notice.Contains("先保命")&&!safe.Notice.Contains("生命偏紧"),"界园 · 手选保命不虚报当前低生命");
        g.OverLife=2;b.edges.Add(new[]{5,9});b.nodes[9].type="作战";
        ok(b.Valid()&&GardenPlan.Compare(r,b) is {Caution:true} mixed&&mixed.Choices.Single().First==9,
            "界园 · 免费出路和可达低收益纵移同时存在，保留原推荐");
        b.edges=new(){new[]{4,7}};b.Garden.Paid=Array.Empty<int[]>();
        ok(b.Valid()&&GardenPlan.Compare(r,b).Notice.Contains("未见可走的出边"),"界园 · 当前格无出边，请求补读");
        var inner=GardenData.Read<Board[]>("illustrations")[4];r.Take(inner);g.Candles=0;
        ok(inner.floor>8&&GardenPlan.Compare(r,inner) is {Caution:false,Choices.Count:0} dark&&dark.Notice.Contains("烛火"),
            "界园 · 残识与普通地图的通行条件分开");
    }
    static void Story(Action<bool,string> ok){
        var r=new Run{Floor=4,Difficulty=-1,Sarkaz=new(){Life=5}};
        var b=new Board{ok=true,template="sarkaz",floor=4,MindMap=new(){Meter=new(null,10,50)}};
        for(int i=0;i<5;i++)b.nodes.Add(new(){col=i,row=3,x=.1+.18*i,y=.5,type="作战",current=i==0});
        for(int i=0;i<4;i++)b.edges.Add(new[]{i,i+1});
        var full=SarkazRoute.Find(r,b);
        var limited=SarkazRoute.FindBounded(r,b,1);
        ok(full.Best?.Steps.Length==4&&!full.Truncated&&full.WithLimit("正常")=="正常"&&
            limited.Truncated&&limited.Best?.Steps.Length==2&&limited.Warnings.Length>=3&&
            limited.Warnings.Last()==SarkazOptions.LimitNotice&&limited.OtherWarnings("").Count()==2&&
            !limited.OtherWarnings("").Contains(SarkazOptions.LimitNotice)&&limited.WithLimit("后续").StartsWith(SarkazOptions.LimitNotice),
            "萨卡兹 · 实际压低搜索上限，保留两条资源提醒并在首条方案单列截断");
        var empty=SarkazRoute.FindBounded(r,b,1,destination:4);
        ok(empty.Truncated&&empty.Best==null&&empty.WithLimit(empty.Summary(b)).StartsWith(SarkazOptions.LimitNotice)&&
            !empty.OtherWarnings(empty.Summary(b)).Contains(empty.Summary(b)),"萨卡兹 · 截断没找到指定目标时保留警告且不重复摘要");
    }
    static void Ice(Action<bool,string> ok){
        // The short visible hedge from the map inspector's lab-pin fixture.
        var b=new Board{ok=true,template="sami",floor=3,source="本地试算"};
        void Add(double x,double y,int col,string name)=>b.nodes.Add(new(){
            col=col,row=y<.5?0:1,x=x,y=y,type=name,current=b.nodes.Count==0});
        Add(.14,.46,0,"作战");Add(.49,.32,1,KeyNodes.Tree);
        Add(.49,.59,1,KeyNodes.Mystery);Add(.84,.59,2,"安全的角落");
        b.edges=new(){new[]{0,1},new[]{0,2},new[]{2,3}};
        var r=new Run{Floor=3,Difficulty=15};
        SamiRoute.Result Plan(int? points)=>SamiRoute.Solve(b,r,new(),0,4,points,false);
        var before=JsonSerializer.Serialize(r);
        var routes=Plan(1);var rows=routes.Readings(4);
        ok(routes.LeadWithTarget(4)&&rows.Length==2&&rows[0].Route is {First:1,Entries:1} direct&&direct.Balance(1)==0&&
            rows[0].Scope.Contains("另核")&&rows[1].Route.First==2&&rows[1].Scope.Contains("全段")&&
            rows.All(q=>!q.Explanation.Contains(SamiRoute.NoTarget))&&routes.Readings(0)[0].Route==routes.Main&&
            before==JsonSerializer.Serialize(r),"萨米 · 显式树篱先显示已见目标，按全段比较时保留原主线与各自解释");
        ok(new int?[]{0,null}.All(budget=>Plan(budget).Readings(4).All(p=>p.Route.Entries==0&&p.Label!="去目标")),
            "萨米 · 未核余额或余额不足不显示入洞短路");
        var duplicate=routes with{Alternate=routes.ToVisible!.Route with{Value=123}};
        ok(duplicate.Readings(4).Length==2,"萨米 · 相同走法去重，不按评分差重复列出");
        b.edges.Add(new[]{1,3});var joined=Plan(1);
        ok(joined.ToVisible==null&&joined.Main?.Entries==1&&joined.Readings(4)[0].Route==joined.Main,
            "萨米 · 补齐连线后全段已过树篱，不再另列短路");
    }
}
