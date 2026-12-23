namespace Tide;
// A conditional preference for a visible event. Never change the event label,
// the graph or a forecast on the strength of a player's inventory alone.
internal sealed record CampaignGates(HashSet<int> Nodes,string Text,int Via=-1){
    internal bool Uses(SamiRoute.Path p){
        int previous=p.From;
        foreach(var leg in p.Steps){
            if(Nodes.Contains(leg.To)&&(Via<0||previous==Via))return true;
            previous=leg.To;
        }
        return false;
    }
    // A rewritten fight can still lead into the original event. Only remind
    // the player to check it. Never set a gate, inherit a label or score a path.
    internal static string CheckShop(Board b,Run r,int at,SamiRoute.Aim goal,int picked,RouteChanges? trial){
        if(at<0||at>=b.nodes.Count||b.floor is <3 or >5||r.Floor!=b.floor||r.Ignores(b.floor)||
           picked+1!=b.floor||!goal.Want.Contains("悲观者囚笼")||!Clear(b)||b.nodes[at].type!="诡意行商"||
           !b.nodes[at].current||b.nodes.Count(n=>n.current)!=1||
           trial!=null&&trial.For(b)&&(trial.Skipped>0||trial.Count>0||trial.Marked>0))return "";
        bool Clear(Board m)=>m.inferred is {Count:0}&&m.nodes.Count<=36&&m.edges.Count<=90&&SamiMemory.Trusted(m,b.floor);
        // Only an interior, bottom, unbranched pair with an observed exit.
        // No vertical movement into/out of the two nodes or alternate entry.
        static bool Pair(Board m,int a,out Spot? z){
            z=null;
            bool Low(Spot s)=>!m.nodes.Any(n=>s!=n&&s.col==n.col&&n.y>=s.y-.02);
            var x=m.nodes[a];
            if(!Low(x))return false;
            var g=SamiRoute.Graph(m);
            if(g[a].Length!=1||g[a][0].Vertical)return false;
            int j=g[a][0].To;
            var fate=m.nodes[j];
            if(fate.type!="命运所指"||fate.col!=x.col+1||Math.Abs(fate.y-x.y)>.026||!Low(fate)||
               g.Count(k=>k.Any(t=>t.To==j))!=1||g[j].Length==0||
               g[j].Any(t=>t.Vertical||m.nodes[t.To].col!=fate.col+1||m.nodes[t.To].type=="险路恶敌"))return false;
            z=fate;return true;
        }
        if(!Pair(b,at,out var now))return "";
        var shop=b.nodes[at];
        foreach(var row in r.Steps.AsEnumerable().Reverse().Take(32)){
            if(row.floor!=b.floor)break;
            if(row.board is not Board old||old==b)continue;
            if(old.time>=b.time||old.floor!=b.floor)return "";
            if(old.rewrite)continue; // never rely on the transitional view
            if(!Clear(old))return "";
            var matches=new List<string>();
            for(int i=0;i<old.nodes.Count;i++){
                var prev=old.nodes[i];
                if(Math.Abs(prev.y-shop.y)>=.026||!Pair(old,i,out var then)||Math.Abs(then!.y-now!.y)>=.026)continue;
                // Horizontal panning changes the column numbers. Match clear
                // landmarks relative to the two locations, including a side event.
                int shift=prev.col-shop.col;
                var common=b.nodes.Where(n=>n!=shop&&n!=now&&(n.type is "失与得" or "得偿所愿" or "作战" or "不期而遇" or
                    "诡意行商" or "先行一步" or "安全的角落" or "树篱之途" or "命运所指"))
                    .Where(n=>old.nodes.Count(x=>x.type==n.type&&x.col==n.col+shift&&Math.Abs(x.y-n.y)<.026)==1).ToArray();
                if(common.Length>=3&&common.Select(x=>x.col).Distinct().Count()>=2&&
                   common.Any(x=>x.type is not ("作战" or "命运所指")&&Math.Abs(x.col-shop.col)<=1))matches.Add(prev.type);
            }
            if(matches.Count!=1)return "";
            if(matches[0]=="诡意行商")continue;
            return matches[0]=="紧急作战"
                ?"底路紧急疑似改成了商店。下一格仍是命运，先核对是否为悲观者囚笼，捧花后再确认赠礼。":"";
        }
        return "";
    }

    // No event is inferred here. Offer the no-cost way to *inspect* an
    // unrevealed fight only while it still leads to a distinct lower fork.
    internal static int ScoutFight(Board b,(int To,bool Vertical)[][] graph){
        var ids=Enumerable.Range(0,b.nodes.Count).ToArray();
        bool Low(int i)=>!ids.Any(j=>j!=i&&b.nodes[j].col==b.nodes[i].col&&b.nodes[j].y>=b.nodes[i].y-.02);
        int found=-1;
        foreach(int i in ids){
            if(b.nodes[i].type!="凶戾的预感"||!Low(i)||graph[i].Length!=1||graph[i][0].Vertical)continue;
            int to=graph[i][0].To;
            var fate=b.nodes[to];
            if(fate.type!="命运所指"||fate.col!=b.nodes[i].col+1||!Low(to)||graph[to].Any(e=>e.Vertical)||
               graph.Count(g=>g.Any(e=>e.To==to))!=1||
               !ids.Any(j=>j!=to&&b.nodes[j].col==fate.col&&b.nodes[j].type=="命运所指"))continue;
            if(found>=0)return -1;
            found=i;
        }
        return found;
    }

    internal static CampaignGates Find(Board b,Run r,int start,SamiRoute.Aim goal,
        (int To,bool Vertical)[][] graph,int declared,int picked){
        var empty=new CampaignGates(new(),"");
        if(b.floor is <2 or >5||r.Floor!=b.floor||r.Ignores(b.floor)||b.rewrite||b.inferred is not {Count:0})return empty;
        var ids=Enumerable.Range(0,b.nodes.Count).Where(i=>!b.nodes[i].manual).ToArray();
        bool Fate(int i)=>b.nodes[i].type=="命运所指";
        bool Bottom(int i)=>!ids.Any(j=>b.nodes[j].col==b.nodes[i].col&&b.nodes[j].y>b.nodes[i].y);
        bool Side(int i)=>graph[i].Any(e=>e.Vertical);
        if(goal.Want.Contains("悲观者囚笼")&&picked>=2&&picked+1==b.floor){
            // A route on a cropped map may only resemble this event.
            var pairs=(from a in ids where b.nodes[a].type=="紧急作战"&&Bottom(a)&&!Side(a)
                from e in graph[a] where !e.Vertical&&Fate(e.To)&&Bottom(e.To)&&!Side(e.To)
                    &&b.nodes[e.To].col==b.nodes[a].col+1 select (a,e.To)).ToArray();
            if(pairs.Length==1)return new(new(){pairs[0].To},"优先保留底路紧急接命运。确认两格都无纵线，再核对悲观者囚笼。",pairs[0].a);
        }
        if(!goal.Want.Contains("木裂前兆")||declared!=b.floor)return empty;
        var named=ids.Where(i=>b.nodes[i].type=="木裂前兆").ToHashSet();
        if(named.Count>0)return new(named,"优先去木裂前兆。");
        if(start<0||start>=b.nodes.Count)return empty;
        var adjacent=graph[start].Where(e=>!e.Vertical&&Fate(e.To)&&b.nodes[e.To].col==b.nodes[start].col+1)
            .Select(e=>e.To).ToArray();
        // The pre-existing event just before the 5F boss is not proof of a
        // declaration. Do not divert there or infer a new label on that basis.
        if(adjacent.Length!=1||b.floor==5&&(!graph[adjacent[0]].Any(e=>!e.Vertical)||
            graph[adjacent[0]].Any(e=>!e.Vertical&&b.nodes[e.To].type=="险路恶敌")))return empty;
        return new(new(){adjacent[0]},"右侧有一处命运，先核对是否为刚改出的木裂前兆。",start);
    }
}

