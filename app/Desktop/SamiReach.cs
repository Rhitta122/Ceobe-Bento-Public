using System.Numerics;
using static Tide.SamiRoute;

namespace Tide;

// A second question from the main planner. Which distinct priority types
// can I visit on ONE path, and what is the smallest starting balance?
// Ignore speculative identities and stop at the last requested node.
internal static class SamiReach {
    sealed record Prefix(ulong Seen,(int Cost,int Hard,int Fog,int Length) Quality,byte[] Cash);
    internal record Way(int Mask,int Need,SamiRoute.Path Route){
        internal int Count=>BitOperations.PopCount((uint)Mask);
        internal string Kinds=>string.Join(" → ",Route.Steps.Where(s=>KeyNodes.Important(s.Name)&&
            (Mask&(1<<Array.IndexOf(KeyNodes.Names,s.Name)))!=0&&(s.Name!=KeyNodes.Tree||s.EnterTree))
            .Select(s=>KeyNodes.Brief(s.Name)).Distinct());
    }
    internal record Result(Way[] Options,string Error){
        internal Way? Single(int key)=>Options.Where(w=>(w.Mask&(1<<key))!=0)
            .OrderBy(w=>w.Need).ThenBy(w=>w.Route.Cost).ThenBy(w=>w.Route.Risk)
            .ThenBy(w=>w.Route.Uncertain).ThenBy(w=>w.Route.Steps.Length).FirstOrDefault();
        internal Way? Best(int? budget)=>Options.FirstOrDefault(w=>w.Need<=(budget??0));
        internal Way? Next(int? budget){
            int k=Best(budget)?.Count??0;
            return Options.Where(w=>w.Count>k).OrderBy(w=>w.Need).FirstOrDefault();
        }
    }
    // Explicit what-if only. Keep b (the unmodified observation) intact,
    // and require a route to actually take the chosen, changed node.
    internal sealed record Conversion(int At,string Label);
    internal static Result Scan(Board b,Run r,int start,int? money,RouteChanges? trial=null,Conversion? convert=null){
        Result Error(string why)=>new(Array.Empty<Way>(),why);
        if(!b.Valid()||b.template!="sami"||b.nodes.Count>36||b.edges.Count>90)return Error("请核对地图和连线。");
        if(trial!=null&&!trial.For(b))trial=null;
        if(money is <0 or >99)return Error("请核对抗干扰。");
        if(convert!=null&&(start<0||start==convert.At||convert.At<0||convert.At>=b.nodes.Count||
            !KeyNodes.Important(convert.Label)||convert.Label==KeyNodes.Shop&&r.MerchantGone||
            trial?.Credit(convert.At)>SamiCredit.None||trial?.Passed(convert.At)==true))
            return Error("这个落点不能单独试算改路。");
        var graph=Graph(b,trial);
        int root=start;
        if(start==Entrances&&CanCompare(b)){
            root=graph.Length;
            int col=b.nodes.Min(n=>n.col);
            graph=graph.Append(Enumerable.Range(0,root).Where(i=>b.nodes[i].col==col&&trial?.Passed(i)!=true)
                .Select(i=>(To:i,Vertical:false)).ToArray()).ToArray();
        }else if(start<0||start>=b.nodes.Count||b.nodes[start].manual||trial?.Passed(start)==true)
            return Error("先选起点或比较入口。");
        bool amber=r.Bag.Any(x=>!x.used&&x.name=="琥珀伤痕");
        int visits=0;
        var used=new bool[graph.Length];used[root]=true;
        var trail=new List<Leg>();
        var ways=new Dictionary<int,Way>();
        var startBalances=Balances(b.nodes.Count);
        var frontier=new Dictionary<(int at,int mask,bool changed),List<Prefix>>();
        static bool Dominates(Prefix x,Prefix y){
            if((x.Seen&y.Seen)!=x.Seen||x.Quality.CompareTo(y.Quality)>0)return false;
            return AtLeast(x.Cash,y.Cash);
        }
        void Save(int mask,Prefix label){
            int need=Array.FindIndex(label.Cash,x=>x!=0);
            if(need<0)return;
            var d=label.Quality;
            if(ways.TryGetValue(mask,out var old)){
                var p=old.Route;
                if(need>old.Need||need==old.Need&&d.CompareTo((p.Cost,p.Risk,p.Uncertain,p.Steps.Length))>=0)return;
            }
            ways[mask]=new(mask,need,new SamiRoute.Path(start,trail.ToArray(),0,d.Fog,d.Cost,
                trail.Count(x=>!x.Vertical),BitOperations.PopCount((uint)mask),d.Hard));
        }
        void Walk(int at,int mask,Prefix label){
            if(visits>24000)return;
            var state=(at,mask,convert==null||used[convert.At]);
            if(!frontier.TryGetValue(state,out var group))frontier[state]=group=new();
            foreach(var old in group)if(Dominates(old,label))return;
            group.RemoveAll(old=>Dominates(label,old));
            group.Add(label);
            if(++visits>24000)return;
            foreach(var (next,side) in graph[at]){
                if(used[next])continue;
                bool changed=convert?.At==next;
                string name=changed?convert!.Label:b.nodes[next].type;
                bool unknown=SamiMemory.Hidden(name)||name==""||name=="未知";
                int key=Array.IndexOf(KeyNodes.Names,name);
                if(name==KeyNodes.Shop&&r.MerchantGone)key=-1;
                int bit=key<0?0:1<<key;
                bool enter=name==KeyNodes.Tree&&(changed||(mask&bit)==0);
                var credit=money.HasValue&&trial!=null?trial.Credit(next):SamiCredit.None;
                if(changed&&enter)credit=SamiCredit.Full;
                used[next]=true;
                for(int j=changed&&enter?1:0;j<=(enter?1:0);j++){
                    int after=mask|(name!=KeyNodes.Tree||j==1?bit:0);
                    var leg=new Leg(next,side,j==1,unknown?"未揭晓":name,unknown,0,0,credit,amber,
                        credit==SamiCredit.None||changed?null:trial!.Extra(next),credit!=SamiCredit.None&&!changed&&trial!.OnVictory(next));
                    trail.Add(leg);
                    bool ready=convert==null||used[convert.At];
                    var d=label.Quality;
                    var nextPrefix=new Prefix((side?label.Seen:0UL)|(1UL<<next),
                        (d.Cost+leg.Fee,d.Hard+(name=="紧急作战"?1:0),d.Fog+(unknown?1:0),trail.Count),
                        Pay(label.Cash,leg));
                    if(ready&&(after!=mask||changed))Save(after,nextPrefix);
                    if(after!=15||!ready)Walk(next,after,nextPrefix);
                    trail.RemoveAt(trail.Count-1);
                    if(visits>24000)return;
                }
                used[next]=false;
            }
        }
        Walk(root,0,new Prefix(1UL<<root,default,startBalances));
        if(visits>24000)return Error("可选路线过多，先选一个入口或缩小范围再比较。");
        var paths=ways.Values.OrderByDescending(x=>x.Count).ThenBy(x=>x.Need).ThenBy(x=>x.Route.Cost)
            .ThenBy(x=>x.Route.Risk).ThenBy(x=>x.Route.Uncertain).ThenBy(x=>x.Route.Steps.Length).ToArray();
        return new(paths,"");
    }

    internal static void Check(Action<bool,string> ok){
        // BV1xg4y1y7QY, lower two lanes, columns 2–4. Seen at 3021.5,
        // 3247.5, 3638, 3888. Compare only after the labels are supplied.
        var b=new Board{template="sami",floor=5,ok=true};
        string[] labels={"不期而遇","不期而遇",KeyNodes.Shop,KeyNodes.Lost,"作战",KeyNodes.Tree};
        for(int i=0;i<labels.Length;i++)b.nodes.Add(new Spot{col=i/2,row=i%2,x=.15+.35*(i/2),y=.534+.168*(i%2),type=labels[i]});
        b.edges=new(){new[]{0,1},new[]{0,2},new[]{1,3},new[]{2,3},new[]{2,4},new[]{3,5},new[]{4,5}};
        var r=new Run();var a=Scan(b,r,1,2);
        ok(a.Error==""&&a.Best(0)?.Kinds=="失与得"&&a.Single(3)?.Need==1&&a.Single(2)?.Need==1&&
            a.Best(2)?.Count==2&&a.Next(2)?.Need==3&&a.Best(3) is {Count:3,Need:3} w&&w.Route.Balance(3)==0,
            "失与得上行去店，战后下行进树篱。分开能到不代表可以连走，三类走全至少三点");
        var edits=new RouteChanges(b);edits.Mark(5,SamiCredit.Full);
        var z=Scan(b,r,1,2,edits);
        ok(z.Best(2)?.Count==3&&z.Best(1)?.Count==2&&z.Single(2)?.Need==0&&
            Scan(b,r,1,null,edits).Best(null)?.Count==1,
            "只按明示回补降低连走所需点数。到树篱后能回满仍要预付下行，读数未核不借回补");
        edits.Skip(3);
        ok(Scan(b,r,1,5,edits).Single(0)==null&&Scan(b,new Run{MerchantGone=true},1,4).Single(3)==null,
            "已走过的失与得、已经离开的行商都不计收益");
        b.nodes[3].type=KeyNodes.Mystery;b.nodes[2].type=KeyNodes.Scout;
        var hidden=Scan(b,r,1,3);
        ok(hidden.Single(0)==null&&hidden.Single(1)?.Need==1&&Scan(b,r,2,3).Single(1)==null,
            "只数起点以外的明牌。不把隐藏格、起点或猜测充当新增收获");
        b.edges.RemoveAll(e=>e[0]==e[1]-1&&e[0]%2==0);
        var split=Scan(b,r,Entrances,6);
        ok(split.Best(6)?.Count==1&&split.Single(1)?.Need==0&&split.Single(2)?.Need==1,
            "互斥入口不能拼成同一路径。直接走到树篱仍须付入迷境的一点");
        // Independent forward enumeration at each starting balance. Do not
        // use Graph, Leg.Payment, Minimum or any of the ranking functions.
        int checks=0;
        foreach(var ex in Surveys.List){
            var m=ex.Map();
            var trial=new RouteChanges(m);
            foreach(var k in ex.FullTrees??Array.Empty<int>())if(k!=ex.Begin)trial.Mark(k,SamiCredit.Full);
            var plans=Scan(m,new Run(),ex.Begin,0,trial);
            for(int coins=0;coins<=8;coins++){
                var states=new Queue<(int At,int Cash,int Mask,ulong Seen)>();
                if(ex.Begin>=0)states.Enqueue((ex.Begin,coins,0,1UL<<ex.Begin));
                else states.Enqueue((-1,coins,0,0));
                var masks=new HashSet<int>{0};
                while(states.TryDequeue(out var v)){
                    for(int next=0;next<m.nodes.Count;next++){
                        ulong flag=1UL<<next;
                        if((v.Seen&flag)!=0)continue;
                        var node=m.nodes[next];int cash=v.Cash;
                        if(v.At<0){
                            if(node.col!=0)continue;
                        }else{
                            int delta=node.col-m.nodes[v.At].col;
                            if(delta<0||!m.edges.Any(e=>e.Contains(v.At)&&e.Contains(next)))continue;
                            if(delta==0&&--cash<0)continue;
                        }
                        if(ex.FullTrees?.Contains(next)==true)cash=Math.Max(cash,6);
                        int mask=v.Mask;
                        int k=Array.IndexOf(KeyNodes.Names,node.type);
                        if(k>=0&&node.type!=KeyNodes.Tree)mask|=1<<k;
                        masks.Add(mask);
                        states.Enqueue((next,cash,mask,v.Seen|flag));
                        if(node.type==KeyNodes.Tree&&cash>0){
                            mask|=1<<k;masks.Add(mask);
                            states.Enqueue((next,cash-1,mask,v.Seen|flag));
                        }
                    }
                }
                var actual=plans.Options.Where(w=>w.Need<=coins).ToArray();
                if(plans.Error!=""||!masks.SetEquals(actual.Select(w=>w.Mask).Append(0))||
                    actual.Any(w=>w.Route.Ids.Distinct().Count()!=w.Route.Ids.Length||w.Route.Balance(coins)<0))
                    throw new InvalidDataException($"连走复算不符 {ex.Bv} {ex.Floor} 层 {coins} 点");
                checks++;
            }
        }
        ok(checks>=99,$"四类连走逐条对照 {Surveys.List.Length} 张实录图的 0 至 8 点起步，共 {checks} 组。可走类型组合一致");
    }
}
