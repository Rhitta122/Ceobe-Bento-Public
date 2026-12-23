namespace Tide;
public sealed partial class Shell
{
    static void CheckReach(Action<bool,string> check){
        var r=new Run{Difficulty=18};
        var board=GardenExample(0);r.Take(board);
        var g=GardenData.Info(r);g.OverLife=9;
        GardenReach.Result Plan(int i)=>GardenReach.Find(r,board,i);
        check(Plan(7).At(0)==null&&Plan(7).Why.Contains("余额待核")&&Plan(9).At(0)?.Fee==0,"未记票券只可以向前");
        SetTickets(r,6,4);
        check(Plan(7).At(0)==null&&Plan(7).Why.Contains("预留"),"去远处先行一步不能挪用四票保底");
        SetTickets(r,7,4);
        var toAlt=Plan(7);
        check(toAlt.At(0) is {Fee:3} side&&side.Nodes.SequenceEqual(new[]{5,4,7})&&side.Cost(r).Contains("可用 0")&&
            side.Includes(4,5)&&side.Includes(7,4)&&!side.Includes(5,7),"付费纵移后前进，保留预算与线段方向");
        check(Plan(6).Routes.Length==0&&Plan(3).Routes.Length==0&&Plan(2).Routes.Length==0&&Plan(5).Routes.Length==0,"不连续纵移，不回走，不把当前格设为目标");
        var price=board.Garden!.Paid;board.Garden.Paid=Array.Empty<int[]>();
        check(Plan(7).Why.Contains("待核 ×3")&&!Plan(7).Routes.Any(),"没有实际价签不描路线");board.Garden.Paid=price;
        var saved=board.nodes[4].type;board.nodes[4].type="未知";
        check(Plan(7).Why.Contains("未确认格")&&Plan(7).At(0)==null&&Plan(4).At(0)==null,"不穿过未知格，不规划未知目标");
        board.nodes[4].type="安全的角落";
        check(GardenPlan.Explain(r,board,4).Value==54&&GardenPlan.Explain(r,board,4,3).Value==62,
              "到达时使用扣除纵移和预留后的可用余额");
        board.nodes[4].type=saved;
        board.rewrite=true;
        check(Plan(9).At(0)==null&&GardenPlan.Best(r,board).Count==0,"变动中的图不标线路");board.rewrite=false;
        board.Garden.Notice=true;check(Plan(9).At(0)==null,"遮挡不规划");board.Garden.Notice=false;
        board.edges.Add(new[]{5,7});
        check(Plan(7).Routes.Select(x=>x.Fee).SequenceEqual(new[]{0,3}),"同一目标优先省票，可查看绕行");
        board.edges.RemoveAt(board.edges.Count-1);
        var other=GardenExample(1);r.Take(other);
        check(Plan(9).Routes.Length==0,"读到新图后不沿用旧图路线");board=other;
        check(Plan(10).Routes.Length==2&&Plan(10).Routes.All(x=>x.Fee==0&&x.Nodes.Length==3),"无票券也可比较两条通往行商的连线");
        SetTickets(r,5,2);var indirect=Plan(10);
        check(indirect.Routes.Length==3&&indirect.Routes[2].Fee==3&&indirect.Routes[2].Nodes.SequenceEqual(new[]{1,0,4,10}),
            "可见三列内首步纵移后向前两次，另有两条免费路线");
        r.Done=true;check(Plan(10).Routes.Length==0,"结算后不显示即时规划");r.Done=false;
        int options=0,sideCount=0;
        foreach(var clip in GardenForks.All){
            var shot=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(clip.Entry))!;
            r.Take(shot);int at=shot.nodes.IndexOf(shot.Here!);SetTickets(r,7,4);
            foreach(int target in clip.Options){
                var paid=shot.nodes[target].col==shot.nodes[at].col;
                var result=GardenReach.Find(r,shot,target);
                if(!result.Routes.Any(z=>z.Nodes.SequenceEqual(new[]{at,target})&&z.Fee==(paid?3:0)))throw new InvalidDataException(clip.Key+" "+target+" "+result.Why);
                SetTickets(r,6,4);
                var reduced=GardenReach.Find(r,shot,target);
                if(reduced.Routes.Any(z=>z.Fee>0)||reduced.Routes.Any(z=>z.Nodes.Length==2)==paid)throw new InvalidDataException("reserve "+clip.Key);
                options++;sideCount+=paid?1:0;SetTickets(r,7,4);
            }
        }
        check(options==65&&sideCount==24,"31 段实战 65 个落点逐项对照，24 条付费与 41 条前向各测充足和不足");
        // Independent oracle. Enumerate every subset of the 10 usable links and each
        // possible chain of zero to two forward steps, after at most one paid link.
        int comparisons=0;
        board=GardenExample(1);r.Take(board);var original=board.edges;var actual=board.Garden!.Paid;
        // Two links on another row, and two vertical links with no
        // current price, stay on screen even when the usable subset is empty.
        var distractors=new[]{8,9,12,13}.Select(i=>original[i]).ToArray();
        var links=original.Except(distractors).ToList();
        check(links.Count==10&&original.Count==14,"示例二有十条相关边和四条干扰边");
        for(int mask=0;mask<(1<<links.Count);mask++)foreach(bool allow in new[]{false,true}){
            board.edges=links.Where((_,i)=>(mask&(1<<i))!=0).Concat(distractors).ToList();
            board.Garden.Paid=actual.Where(x=>GardenMap.Has(board.edges,x[0],x[1])).ToArray();
            SetTickets(r,allow?4:3,1);
            var reachable=new HashSet<string>();
            bool Link(int i,int j)=>board.edges.Any(x=>x[0]==i&&x[1]==j);
            var seeds=new List<int[]>{new[]{1}};
            if(allow&&Link(0,1)){seeds.Add(new[]{1,0});reachable.Add("1,0");}
            foreach(var seq in seeds)foreach(int k in new[]{3,4,5}){
                if(!Link(seq.Last(),k))continue;
                reachable.Add(string.Join(",",seq.Append(k)));
                foreach(int z in new[]{7,8,9,10})if(Link(k,z))reachable.Add(string.Join(",",seq.Append(k).Append(z)));
            }
            var found=Enumerable.Range(0,11).SelectMany(i=>Plan(i).Routes).Select(z=>string.Join(",",z.Nodes)).ToArray();
            if(reachable.Count!=found.Length||!reachable.SetEquals(found))throw new InvalidDataException("route mask "+mask);
            comparisons++;
        }
        check(comparisons==2048,"独立枚举 2048 个缺线与预留组合，比较所有可达路径");
    }
}
