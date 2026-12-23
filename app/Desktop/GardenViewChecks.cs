namespace Tide;

public sealed partial class Shell
{
    static void CheckViewRoutes(Action<bool,string> check)
    {
        var r=new Run{Difficulty=18};
        var b=GardenExample(1);
        b.nodes[0].type="作战";b.nodes[7].type="误入奇境";
        r.Take(b);
        GardenBand.Change(r,1);
        r.Garden!.Aim=GardenBand.Seek;
        SetTickets(r,7,4);
        GardenPlan.Option First()=>GardenPlan.Best(r,b).First();
        var path=First();
        check(path is {First:0,Next:3,Third:7,Cost:3}&&path.Ahead(b).Contains("C1")&&
              path.Follows(0,3)&&path.Follows(3,7)&&!path.Follows(0,7)&&GardenBand.Tier(r,b,path)==1,
              "入境 · 先纵移再前进两步，连线与目标一致");
        check(GardenReach.Find(r,b,7).At(0)?.Nodes.SequenceEqual(new[]{1,0,3,7})==true,
              "入境 · 与指定终点的独立选路一致");
        SetTickets(r,6,4);
        check(GardenPlan.Best(r,b).All(q=>q.Third<0&&GardenBand.Tier(r,b,q)==0),"入境 · 目标在第三步也不动预留");
        SetTickets(r,7,4);b.nodes[3].type="未知";
        check(GardenPlan.Best(r,b).All(q=>GardenBand.Tier(r,b,q)==0),"入境 · 不穿过未知，也不借另一条待核纵线");
        b.nodes[3].type="指点迷津";b.nodes[9].type="误入奇境";
        check(First() is {First:4,Next:9,Cost:0,Third:-1},"入境 · 两步直达优于绕路三步");
        b.nodes[0].type="误入奇境";
        check(First() is {First:0,Cost:3,Next:-1},"入境 · 不重复计入另一处入口收益");
        var stale=GardenExample(1);
        check(GardenPlan.Best(r,stale).Count==0&&LunchCoach.ForMap(r,stale)==null,"入境 · 同层旧图无沿途建议");
        int boards=0,extended=0;
        foreach(var clip in GardenForks.All){
            var map=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(clip.Entry))!;
            var run=new Run{Difficulty=18};run.Take(map);
            int origin=map.nodes.IndexOf(map.Here!);
            foreach(var (cash,reserve) in new (int?,int)[]{(null,0),(2,0),(7,4),(7,5)}){
                SetTickets(run,cash,reserve);
                string before=JsonSerializer.Serialize(run);
                var delta=LunchCoach.ForMap(run,map);
                var plans=GardenPlan.Best(run,map,delta);
                var onPage=GardenPlan.Best(run,map,LunchCoach.Adjust(run,
                    LunchCoach.OnRoad(run,LunchCoach.Diagnose(run,LunchCoach.Target(run))),map));
                bool Legal(GardenPlan.Option q){
                    int at=origin;
                    int fees=0;
                    foreach(int v in new[]{q.First,q.Next,q.Third}.Where(n=>n>=0)){
                        if(map.nodes[v].type=="未知")return false;
                        if(map.nodes[at].col==map.nodes[v].col){
                            if(at!=origin||!GardenMap.Has(map.Garden!.Paid,at,v)||cash==null)return false;
                            fees+=3;
                        }else if(!map.edges.Any(e=>e[0]==at&&e[1]==v))return false;
                        at=v;
                    }
                    return q.Cost==fees&&(fees==0||cash>=fees+reserve);
                }
                if(plans.Any(q=>q.Third>=0))extended++;
                check(plans.All(Legal)&&plans.SequenceEqual(onPage)&&before==JsonSerializer.Serialize(run),
                    $"界园分岔 {boards+1} · 实线、价签和两处提示一致 · 票 {cash} 留 {reserve}");
            }
            boards++;
        }
        check(boards>=31&&extended>0,"界园既有分岔可触达第三步，不使用原选作为最优标签");
    }
}
