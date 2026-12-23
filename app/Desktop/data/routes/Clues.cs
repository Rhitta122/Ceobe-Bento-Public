using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Tide;

/// <summary>Pure local reference lookups. See sources.txt for units and exclusions.</summary>
public static class Clues
{
    private sealed record Band(int from, int? until, int[] except, int? limit, Dictionary<int, int> counts)
    {
        public bool Includes(int n) => n >= from && (until == null || n <= until) && !except.Contains(n);
    }
    private sealed record Encounter(string name, int count);
    private sealed record Facts(Dictionary<string, Band?[]> bands, Encounter[][] events);
    private sealed record Shape(Layout Template, Dictionary<(int,int), int> Steps, HashSet<(int,int)> End);
    private static readonly Facts? Source = Load();
    private static readonly Lazy<Dictionary<string,Shape>> Shapes = new(() => Catalog.Maps.ToDictionary(m=>m.id, Describe));
    private const string Mystery = "未知的诡秘", Combat = "未知的凶戾", EncounterType = "不期而遇";
    private static readonly string[] Secrets = { "不期而遇", "得偿所愿", "先行一步", "诡意行商", "秘境行商", "安全的角落", "狭路相逢", "失与得", "应急助力", "误入奇境", "险路小径" };
    private static readonly string[] Fights = { "作战", "紧急作战", "“居民”据点" };
    private static readonly Dictionary<int, string[]> Sunset = new()
    {
        [3] = new[] { "作战","紧急作战","不期而遇","安全的角落","得偿所愿" },
        [4] = new[] { "作战","作战","紧急作战","不期而遇","安全的角落","得偿所愿" },
        [5] = new[] { "作战","紧急作战","紧急作战","不期而遇","得偿所愿","失与得","诡意行商","狭路相逢" }
    };
    private static Facts? Load()
    {
        try { return Catalog.Read<Facts>("data/routes/observations.json"); }
        catch(Exception e) when(e is IOException || e is UnauthorizedAccessException || e is JsonException) {return null;}
    }
    private static bool InBounds(Board? b,int i) => b?.nodes!=null && i>=0 && i<b.nodes.Count && b.floor is >=1 and <=5;
    private static Shape? Template(Board b) => !String.IsNullOrWhiteSpace(b.template) && Shapes.Value.TryGetValue(b.template,out var s)
        && s.Template.floor==b.floor ? s : null;
    private static bool OnRight(Shape s,Spot n) => s.Template.floor is >=3 and <=5
        && n.col>s.Template.columns && n.col<=s.Template.columns+3 && n.row>=0 && n.row<s.Template.rows;
    private static string Normal(string name) => name switch
    {
        "据点" or "居民据点" or "「居民」据点" => "“居民”据点",
        "普通作战" => "作战",
        _ => name
    };
    // Lùbiāo uses distance from the initial spawn, with one-step links between
    // neighbours of the same danger-end. Do not apply this rule to boss cells.
    private static Shape Describe(Layout layout)
    {
        static (int,int) Pair(int[] p) => (p[0],p[1]);
        var adj=new Dictionary<(int,int), HashSet<(int,int)>>();
        void Connect((int,int) a,(int,int) b)
        {
            if(!adj.TryGetValue(a,out var near)) adj[a]=near=new();
            near.Add(b);
        }
        foreach(var e in layout.edges)
        {
            Connect(Pair(e[0]),Pair(e[1])); Connect(Pair(e[1]),Pair(e[0]));
        }
        var ends=layout.terminals.Select(Pair).ToHashSet();
        if(layout.floor is 1 or 2 or 4)
            foreach(var exit in ends)
                if(adj.TryGetValue(exit,out var around))
                {
                    var cells=around.ToArray();
                    foreach(var a in cells)foreach(var b in cells)if(a!=b)Connect(a,b);
                }
        var start=Pair(layout.start);
        var steps=new Dictionary<(int,int),int>{{start,0}};
        var queue=new Queue<(int,int)>();queue.Enqueue(start);
        while(queue.Count!=0)
        {
            var p=queue.Dequeue();if(!adj.TryGetValue(p,out var next))continue;
            foreach(var n in next)if(steps.TryAdd(n,steps[p]+1))queue.Enqueue(n);
        }
        return new Shape(layout,steps,ends);
    }
    public static int? Distance(Board map,int index)
    {
        if(!InBounds(map,index)||Template(map) is not Shape s)return null;
        var n=map.nodes[index];
        return s.Steps.TryGetValue((n.row,n.col),out int d)?d:null;
    }
    private static Band? Bounds(int floor,string type)
    {
        int position=floor==5?5:floor-1;  // Standard IV. The alternate IV column is never pooled.
        return Source!=null && Source.bands.TryGetValue(Normal(type),out var row) && position<row.Length ? row[position] : null;
    }
    private static int LeftSeen(Board map,Shape s,string type) =>
        map.nodes.Count(n=>s.Steps.ContainsKey((n.row,n.col))&&Normal(n.type)==type);
    private static IEnumerable<string> Choices(Board map,int index)
    {
        if(!InBounds(map,index)||Template(map) is not Shape s)yield break;
        var n=map.nodes[index];
        if(n.type is not (Mystery or Combat or "未知"))yield break;
        bool secret=n.type!=Combat, battle=n.type!=Mystery;
        if(OnRight(s,n))
        {
            var remaining=Sunset[map.floor].ToList();
            foreach(var observed in map.nodes.Where(k=>OnRight(s,k)))remaining.Remove(Normal(observed.type));
            foreach(var type in remaining.Distinct())
                if(Fights.Contains(type)?battle:secret)yield return type;
            yield break;
        }
        if(!s.Steps.TryGetValue((n.row,n.col),out var d)||d==0||s.End.Contains((n.row,n.col)))yield break;
        bool Can(string type)
        {
            if(Bounds(map.floor,type) is not Band b||!b.Includes(d))return false;
            return b.limit is not int cap||LeftSeen(map,s,type)<cap;
        }
        if(secret&&Can(Mystery))
            foreach(var type in Secrets)
                if(!(map.floor==1&&type=="诡意行商")&&Can(type))yield return type;
        if(battle&&Can(Combat))
            foreach(var type in Fights)
                if(Can(type))yield return type;
    }
    public static string[] Candidates(Board map,int index)=>Choices(map,index).ToArray();
    private static string Ratio(int count,int total)
    {
        if(total<=0||count<=0)return "";
        if(count*1000L<total)return "<0.1%";
        return (100d*count/total).ToString("0.#",CultureInfo.InvariantCulture)+"%";
    }
    /// <summary>Fraction of same-type observations at this floor and start distance. No normalization across types.</summary>
    public static string Frequency(Board map,int index,string type)
    {
        if(String.IsNullOrWhiteSpace(type)||Distance(map,index) is not int d||Bounds(map.floor,type) is not Band row)return "";
        type=Normal(type);
        if(Normal(map.nodes[index].type)!=type&&!Choices(map,index).Contains(type))return "";
        return row.counts.TryGetValue(d,out int count)?Ratio(count,row.counts.Values.Sum()):"";
    }
    private static Encounter[] Observations(Board map,int index)
    {
        if(Source==null||Distance(map,index) is null)return Array.Empty<Encounter>();
        return map.nodes[index].type==EncounterType||Choices(map,index).Contains(EncounterType)
            ? Source.events[map.floor-1] : Array.Empty<Encounter>();
    }
    public static string[] Events(Board map,int index)=>Observations(map,index).Select(x=>x.name).ToArray();
    public static string EventFrequency(Board map,int index,string name)
    {
        var row=Observations(map,index);
        return Ratio(row.FirstOrDefault(e=>e.name==name)?.count??0,row.Sum(e=>e.count));
    }
    public static string[] For(Board map,int index)
    {
        if(!InBounds(map,index))return Array.Empty<string>();
        var spot=map.nodes[index];var shape=Template(map);
        bool right=shape!=null&&OnRight(shape,spot);
        string first=Distance(map,index) is int d?$"距起点 {d} 步":right?"熄日余径":"起点未确认";
        string current=map.Distance(index) is int now?$"距当前 {now} 步":"当前距离未知";
        var lines=new List<string>{first+"  ·  "+current};
        var choices=Candidates(map,index);
        if(choices.Length>0)
        {
            if(spot.type=="未知")lines.Add("若为隐藏节点，合并两类候选");
            lines.Add(right?"候选节点 · 右区剩余名额":"候选节点 · 同类步数频率");
            foreach(string name in choices)
            {
                var freq=Frequency(map,index,name);
                lines.Add(freq.Length==0?name:name+"    "+freq);
            }
        }
        var events=Observations(map,index);
        if(events.Length>0)
        {
            lines.Add("本层不期而遇 · 观测占比");
            foreach(var e in events)lines.Add(e.name+"    "+Ratio(e.count,events.Sum(x=>x.count)));
        }
        if(!right&&(choices.Length>0||events.Length>0))
            lines.Add(map.floor==4?"普通四层参考，频率非本格概率":"频率非本格概率");
        return lines.ToArray();
    }
}
