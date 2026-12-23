using K=Tide.KeyNodes;
namespace Tide;

// Display scoped, observed co-occurrence. This class is never used to generate a vote,
// determine a destination, label a row, or weaken route feasibility requirements.
internal static class SameFloor {
    internal record Relation(string given,string seek,int total,int both,int works){
        public bool Valid=>total>0&&both>=0&&both<=total&&works>0&&works<=total;
    }
    internal record Sample(int schema,int increment,string plan,int complete,int strict,int works,Relation[] relations,Relation[] confirmed);
    static readonly Lazy<Sample?> sample=new(()=>{
        try{
            var m=Catalog.Read<Sample>("data/sami/floor-observations.json");
            if(m.schema!=1||m.increment is <1 or >54||m.works>m.complete||m.strict>m.complete||
               m.plan!="79ae28f053f5c395b108f6cf9e782db4382661454586689d873c22d8b224be42"||
               m.relations.Length!=3||m.confirmed.Length!=3||
               !m.relations.All(q=>q.Valid&&q.total<=m.complete&&q.works<=m.works)||
               !m.confirmed.All(q=>q.Valid&&q.total<=m.strict&&m.relations.Any(r=>q.given==r.given&&q.seek==r.seek&&q.total<=r.total&&q.both<=r.both)))return null;
            return m;
        }catch(Exception e)when(e is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException or NullReferenceException){return null;}
    });
    internal static Sample? Set=>sample.Value;
    internal static bool Inbound(Board b,int at){
        var n=b.nodes[at];
        foreach(var e in b.edges){
            if(!e.Contains(at)||SamiLinks.IsVertical(b,e))continue;
            var other=b.nodes[e[0]==at?e[1]:e[0]];
            if(Math.Abs(n.x-other.x-PublicRoutes.DX)<.04&&other.col<n.col)return true;
        }
        return false;
    }
    internal static bool Middle(Board m,string label)=>Enumerable.Range(0,m.nodes.Count).Any(i=>m.nodes[i].type==label&&Inbound(m,i));
    internal static string Watch(Board b,Board[] history,int difficulty){
        if(difficulty!=15||b.floor is <2 or >5||!SamiMemory.Trusted(b,b.floor)||b.inferred is not {Count:0}||
           !b.nodes.Any(n=>n.type==K.Mystery)||Set==null)return "";
        var eligible=history.Where(q=>SamiMemory.Trusted(q,b.floor)&&q.inferred is {Count:0}&&
             (b.time-q.time).TotalSeconds>=1).ToArray();
        var shown=eligible.Append(b).SelectMany(x=>x.nodes).Select(n=>n.type).ToHashSet();
        string source=eligible.Any(p=>Middle(p,K.Tree))?K.Tree:eligible.Any(p=>Middle(p,"不期而遇"))?"不期而遇":"";
        if(source=="")return "";
        string goal=source==K.Tree?(b.floor is 2 or 4?K.Scout:K.Lost):K.Tree;
        if(shown.Contains(goal))return "";
        var rule=Set.relations.FirstOrDefault(q=>q.given==source&&q.seek==goal);
        var check=Set.confirmed.FirstOrDefault(q=>q.given==source&&q.seek==goal);
        if(rule==null||check==null||rule.both*2<=rule.total||check.both*2<=check.total)return "";
        string floors=goal==K.Tree?"二至五层":goal==K.Scout?"二、四层":"三、五层";
        return $"同层留意{goal} · {floors}含{source}的录像样本中，{rule.total} 层有 {rule.both} 层同时出现。位置未定。";
    }
}
