using System.Text.Json.Serialization;
namespace Tide;

// Coordinates are references into the journal, not future answers stored on the map.
public sealed class FogTrial{
    public int Step{get;set;} public int Node{get;set;} public int Area{get;set;}
    public int Reveal{get;set;}=-1; public int RevealedNode{get;set;}=-1;
    public string Fog{get;set;}="";
    public string Guess{get;set;}=""; public string Old{get;set;}="";
    public string Evidence{get;set;}="";
    public string Film{get;set;}="";
    public int Votes{get;set;}
    public bool Excluded{get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ProbeMark? Search{get;set;}
    public string Answer{get;set;}="";
    [JsonIgnore]public bool Known=>!Excluded&&Reveal>Step&&Answer!="";
    [JsonIgnore]public bool Hit=>Known&&Guess==Answer;
}
internal static class FogAudit{
    internal static void Observe(Run r,Board now,List<Run> history,bool focus=true){
        if(!Catalog.Sami||!now.observed||now.source!="窗口 · 可见节点")return;
        now.auditVersion=6;
        int f=now.floor;
        if(f==8||r.Ignores(f))return;
        if(now.rewrite||IceChange.Cut(r,f,r.Steps.Count,now)>=0){
            foreach(var q in r.Forecasts.Where(q=>q.Area==f&&!q.Known))q.Excluded=true;
            return;
        }
        if(!SamiMemory.Trusted(now,f))return;
        var tracked=new HashSet<int>();
        var pool=SamiMemory.Pool(f);
        var matches=new List<(FogTrial q,int at)>();
        foreach(var q in r.Forecasts.Where(q=>q.Area==f&&!q.Excluded)){
            var first=r.Steps.ElementAtOrDefault(q.Step)?.board;
            if(!SamiMemory.Trusted(first,f)||q.Node<0||q.Node>=first!.nodes.Count||first.nodes[q.Node].type!=q.Fog){q.Excluded=true;continue;}
            int at=SamiMemory.Align(first,q.Node,now);
            if(at<0)continue;
            tracked.Add(at);matches.Add((q,at));
        }
        foreach(var group in matches.GroupBy(x=>x.at)){
            if(group.Count()!=1){foreach(var (item,_) in group)if(!item.Known)item.Excluded=true;continue;}
            var (q,at)=group.First();
            string value=now.nodes[at].type;
            if(!SamiMemory.CanReveal(q.Fog,value,pool)||SamiMemory.Generic(value))continue;
            if(q.Known){
                if(q.Answer!=value)q.Excluded=true;
                continue;
            }
            q.Answer=value;q.Reveal=r.Steps.Count;q.RevealedNode=at;
        }
        if(!now.nodes.Any(n=>focus?n.type==KeyNodes.Mystery:SamiMemory.Hidden(n.type)))return;
        var report=SamiMemory.Analyze(r,now,history,focus);
        foreach(var (i,hint) in report.Hints){
            var n=now.nodes[i];
            if(!SamiMemory.Hidden(n.type)||tracked.Contains(i)||hint.Recall!=""||hint.Trace!=""||now.nodes.Count(s=>s!=n&&!SamiMemory.Hidden(s.type)&&s.type!="未知")<2)continue;
            r.Forecasts.Add(new FogTrial{Step=r.Steps.Count,Node=i,Area=f,Fog=n.type,Guess=hint.Lead,
                Old=SamiMemory.Generic(hint.Legacy)?"":hint.Legacy,Evidence=hint.Basis,Film=hint.Film,Votes=hint.Total,
                Search=focus?ProbeReview.Record(r,now,i,hint):null});
        }
    }
    public static string Stats(IEnumerable<FogTrial> source,bool baseline=false){
        var known=source.Where(t=>t.Known).ToArray();
        var called=known.Where(t=>(baseline?t.Old:t.Guess)!="").ToArray();
        int n=called.Length,hits=called.Count(t=>(baseline?t.Old:t.Guess)==t.Answer);
        return (n==0?"命中 —":$"命中 {hits}/{n}（{(double)hits/n:P0}）")+
            "    "+(known.Length==0?"未揭晓":$"覆盖 {n}/{known.Length}");
    }
    public static string Review(IEnumerable<FogTrial> source)=>KeyNodes.Review(source);
    // Never serialize user-entered data, OCR text, inventory, names of files, or IDs.
    public static string Evidence(Run r){
        var names=Catalog.IceNodes.Concat(Catalog.Stages.Select(s=>s.name)).ToHashSet();
        string Safe(string s)=>names.Contains(s)?s:"—";
        var rows=KeyNodes.Events(r.ActiveForecasts).Where(q=>q.Known&&q.Area is >=1 and <=7&&SamiMemory.Hidden(q.Fog)&&names.Contains(q.Answer)).ToArray();
        if(rows.Length==0)return "";
        var sb=new StringBuilder("本局已揭晓的诡秘节点。横线表示未预测。\n");
        foreach(string name in KeyNodes.Names)sb.AppendLine(name+"  本版 "+KeyNodes.Evaluate(rows,name).Counts+"，旧投票 "+KeyNodes.Evaluate(rows,name,true).Counts);
        sb.AppendLine("至多 36 条核对，优先列出重点节点的偏差。");
        foreach(var q in rows.Reverse().OrderByDescending(t=>KeyNodes.Important(t.Guess)||KeyNodes.Important(t.Answer)).ThenBy(t=>t.Hit).Take(36)){
            var b=r.Steps.ElementAtOrDefault(q.Step)?.board;
            if(b==null||!b.Valid()||q.Node<0||q.Node>=b.nodes.Count)continue;
            var edges=b.edges.Where(e=>e.Contains(q.Node)).ToList();
            sb.AppendLine($"{Catalog.IceAreas[q.Area]} {q.Fog} 相邻线{edges.Count} 其中纵向{edges.Count(e=>SamiLinks.IsVertical(b,e))} 历史候选局{q.Votes} 预测{Safe(q.Guess)} 旧版{Safe(q.Old)} 揭晓{Safe(q.Answer)}");
        }
        return sb.ToString();
    }
}
