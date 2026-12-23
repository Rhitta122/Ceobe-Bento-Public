namespace Tide;
internal static class KeyNodes {
    internal const string Mystery="诡秘的预感",Lost="失与得",Scout="先行一步",Tree="树篱之途",Shop="诡意行商";
    internal static readonly string[] Names={Lost,Scout,Tree,Shop};
    internal static bool Important(string label)=>label is Lost or Scout or Tree or Shop;
    internal static string Brief(string label)=>label switch{Tree=>"树洞",Scout=>"先行",Shop=>"行商",Lost=>"失与得",_=>label};
    internal static string Best(MemoryHint h)=>h.Recall!=""?h.Recall:h.Lead;
    internal static int Rank(MemoryHint h)=>Important(Best(h))||Important(h.Trace)?0:h.Votes.Keys.Any(Important)||h.Film!=""?1:Best(h)==""?2:3;
    // Community observation, not a deterministic rule. It can suggest what to
    // search for on this floor, never an individual tile or a training label.
    internal static string Watch(Board b,IEnumerable<Board> previous){
        if(b.floor==1)return "初霜湖泽末列有两处行商。";
        if(b.floor is not (2 or 3 or 4 or 5))return "";
        var maps=previous.Append(b).Where(m=>m.floor==b.floor&&!m.rewrite&&!m.nodes.Any(n=>n.manual)).ToArray();
        bool Seen(string label)=>maps.Any(m=>m.nodes.Any(n=>n.type==label));
        bool middle=maps.Any(m=>m.nodes.Any(n=>n.type=="不期而遇"&&
            m.nodes.Any(a=>a.x<n.x-.25)&&m.nodes.Any(a=>a.x>n.x+.25)));
        bool tree=Seen(Tree);
        if(!tree&&!middle)return "";
        var seek=new List<string>();
        if(!tree&&middle)seek.Add(Tree);
        string other=b.floor is 2 or 4?Scout:Lost;
        if(!Seen(other))seek.Add(other);
        if(seek.Count==0)return "";
        return "同层经验 · 留意"+string.Join("、",seek)+"，位置未定。";
    }
    internal static FogTrial[] Events(IEnumerable<FogTrial> rows)=>rows.Where(t=>t.Fog==Mystery).ToArray();
    internal readonly record struct Score(int Guesses,int Actual,int Hits){
        public string Precision=>Rate(Hits,Guesses);
        public string Recall=>Rate(Hits,Actual);
        static string Rate(int hits,int n)=>n==0?"—":$"{(double)hits/n:P0}";
        public string Counts=>$"报对 {Hits}    误报 {Guesses-Hits}    漏判 {Actual-Hits}";
    }
    internal static Score Evaluate(IEnumerable<FogTrial> source,string label="",bool legacy=false){
        int guesses=0,actual=0,hits=0;
        bool Match(string s)=>label==""?Important(s):s==label;
        foreach(var q in source){
            if(!q.Known||q.Fog!=Mystery)continue;
            string guess=legacy?q.Old:q.Guess;
            if(Match(guess))guesses++;
            if(Match(q.Answer)){
                actual++;
                if(q.Answer==guess)hits++;
            }
        }
        return new Score(guesses,actual,hits);
    }
    internal static string Review(IEnumerable<FogTrial> source){
        var rows=Events(source);
        if(rows.Length==0)return "等待诡秘的预感。揭晓前后各停留两次扫描，尽量保留两个已知邻点。";
        var score=Evaluate(rows);
        var wrong=rows.LastOrDefault(t=>t.Known&&!t.Hit&&(Important(t.Answer)||Important(t.Guess)));
        string summary=score.Counts+"    已排除 "+rows.Count(t=>t.Excluded)+"。";
        if(wrong!=null)return summary+"最近在"+Catalog.IceAreas[wrong.Area]+"，"+(wrong.Guess==""?"未报答案":"预判"+wrong.Guess)+"，实为"+wrong.Answer+"。";
        return summary+(rows.Any(t=>t.Known)?"按具体类型核对，战斗和普通事件不会增加命中数。":"尚无已揭晓的诡秘，暂不计算成绩。");
    }
}
