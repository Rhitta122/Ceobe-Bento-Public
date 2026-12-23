namespace Tide;

// Each record represents one distinct run. A blank answer means unobserved,
// never a negative. Visible-only observations may teach co-occurrence, never a row.
internal static class FilmStudy {
    internal record Column(int floor,int before,int after,string shape,string vertical,string left,string right,string[] answers,string note);
    internal record Seen(int floor,int time,string[] labels);
    internal record Film(string bv,string opening,int seconds,string team,Column[] columns,Seen[] seen,int part=0,string? author=null){
        public string Url(int time)=>"https://www.bilibili.com/video/"+bv+"/?"+(part>1?"p="+part+"&":"")+"t="+time;
    }
    internal static readonly Film[] Films=Catalog.Read<Film[]>("data/sami/films.json");
    internal static readonly string[] Answers=Films.SelectMany(f=>f.columns).SelectMany(c=>c.answers).Where(x=>x!="").ToArray();
    internal static string Time(int s)=>$"{s/60:00}:{s%60:00}";
    internal record Hint(string Candidate="",string Note="",AnnualStudy.Example? Evidence=null);
    internal record Pattern(int Floor,string Shape,string Vertical,string Left,string Right);
    record Example(string Video,Pattern Layout,int Row,string Label);
    static Pattern Shape(Column c)=>new(c.floor,c.shape,c.vertical,c.left,c.right);
    static IEnumerable<Example> Fit(IEnumerable<Film> films){
        foreach(var film in films.DistinctBy(f=>f.bv))
        foreach(var c in film.columns)
        for(int row=0;row<c.answers.Length;row++)
            if(c.answers[row]!="")yield return new(film.bv,Shape(c),row,c.answers[row]);
    }
    static readonly Example[] Samples=Fit(Films).ToArray();
    // Both source and query use '?' for an unread branch count. A missing line
    // cannot establish that it is absent. A positive but different count vetoes a match.
    static Hint Query(Example[] training,Pattern x,int row,PublicRoutes.Prior allowed){
        if(x.Shape[row]!='?'||allowed.Unique!="")return new();
        var nearby=training.Where(e=>e.Layout.Floor==x.Floor).ToArray();
        int Match(Example e){
            if(e.Row!=row||x.Shape!=e.Layout.Shape)return -1;
            string observed=x.Vertical+x.Left+x.Right,known=e.Layout.Vertical+e.Layout.Left+e.Layout.Right;
            int score=0;
            for(int i=0;i<observed.Length;i++){
                if(observed[i]=='?'||known[i]=='?')continue;
                if(observed[i]!=known[i])return -1;
                score++;
            }
            return score;
        }
        var fits=nearby.Select(e=>(e,score:Match(e))).Where(p=>p.score>=2).ToArray();
        if(fits.Length>0){
            var best=fits.Where(p=>p.score==fits.Max(f=>f.score)).Select(p=>p.e).ToArray();
            string[] labels=best.Select(p=>p.Label).Distinct().ToArray();
            if(labels.Length!=1||!KeyNodes.Important(labels[0])||!allowed.Permits(labels[0]))return new();
            return new(labels[0],$"录像相似位 · {labels[0]}（{best.Select(p=>p.Video).Distinct().Count()} 局）。连线相似，仍待揭晓。");
        }
        // Adjoining mystery nodes often swap order. A matched pair can yield a
        // set of two candidates, but has no authority to assign their positions.
        if(!Touch(x,row))return new();
        var pairs=nearby.Where(e=>Touch(e.Layout,e.Row)).ToArray();
        var names=pairs.Select(p=>p.Label).Distinct().OrderBy(n=>n,StringComparer.Ordinal).ToArray();
        if(names.Length!=2||!names.All(n=>KeyNodes.Important(n)&&allowed.Permits(n)))return new();
        string group=string.Join("、",names);
        return new(group,"录像同层纵连 · "+group+"，上下未定。");
    }
    static bool Touch(Pattern p,int i)=>i>0&&p.Vertical[i-1]=='1'&&p.Shape[i-1]=='?'||
        i+1<p.Shape.Length&&p.Vertical[i]=='1'&&p.Shape[i+1]=='?';
    internal static Pattern? Observed(Board b,int at,int difficulty,out int row){
        row=-1;
        if(at<0||at>=b.nodes.Count||difficulty is >=0 and <15||b.floor>5||b.rewrite||b.nodes.Any(n=>n.manual)||b.nodes[at].type!=KeyNodes.Mystery)return null;
        var indexes=Enumerable.Range(0,b.nodes.Count).Where(i=>b.nodes[i].col==b.nodes[at].col).OrderBy(i=>b.nodes[i].y).ToArray();
        int count=indexes.Length;row=Array.IndexOf(indexes,at);
        if(count is <2 or >4||!b.edges.Any(e=>e.Contains(at)&&!SamiLinks.IsVertical(b,e)))return null;
        var pool=SamiMemory.Pool(b.floor);
        string shape="",vertical="",left="",right="";
        for(int k=0;k<count;k++){
            int i=indexes[k];var n=b.nodes[i];
            string type=n.type;
            if(type==KeyNodes.Mystery)shape+="?";
            else if(type=="命运所指"&&b.floor is 4 or 5)shape+="命";
            else if(type=="凶戾的预感"||SamiMemory.Generic(type)||pool.Contains(type))shape+="战";
            else return null;
            if(k>0){
                if(Math.Abs(n.y-b.nodes[indexes[k-1]].y-PublicRoutes.DY)>.028)return null;
                vertical+=b.edges.Any(e=>e.Contains(i)&&e.Contains(indexes[k-1]))?"1":"?";
            }
            var side=b.edges.Where(e=>e.Contains(i)&&!SamiLinks.IsVertical(b,e))
                .Select(e=>e[0]==i?e[1]:e[0]).Distinct().Select(j=>b.nodes[j].x-n.x)
                .Where(dx=>Math.Abs(Math.Abs(dx)-PublicRoutes.DX)<.043).ToArray();
            char Count(int n)=>n is >0 and <=4?(char)('0'+n):'?';
            left+=Count(side.Count(dx=>dx<0));right+=Count(side.Count(dx=>dx>0));
        }
        return new Pattern(b.floor,shape,vertical,left,right);
    }
    internal static Hint Infer(Board b,int at,int difficulty,PublicRoutes.Prior allowed){
        var pattern=Observed(b,at,difficulty,out int row);
        if(pattern==null)return new();
        if(AnnualStudy.Ready&&difficulty==15){
            var annual=AnnualStudy.Query(AnnualStudy.Rows,pattern,row,allowed);
            if(annual!=null)return annual;
        }
        return Query(Samples,pattern,row,allowed);
    }

    // A floor can be partially visible. Learn only positive co-occurrences.
    // Do not use the absence of an observation as evidence against a label.
    static readonly (int Floor,HashSet<string> Labels)[] Floors=Films.SelectMany(v=>Enumerable.Range(1,6)
        .Select(f=>(f,v.columns.Where(c=>c.floor==f).SelectMany(c=>c.answers)
            .Concat(v.seen.Where(c=>c.floor==f).SelectMany(c=>c.labels)).Where(KeyNodes.Important).ToHashSet()))).ToArray();
    internal static string Watch(Board b,Board[] prior,int difficulty){
        if(difficulty is >=0 and <15||b.floor is <2 or >5||b.nodes.Any(n=>n.manual)||!b.nodes.Any(n=>n.type==KeyNodes.Mystery))return "";
        var seen=prior.Append(b).SelectMany(m=>m.nodes).Select(n=>n.type).Where(KeyNodes.Important).Distinct().ToArray();
        if(difficulty==15&&!b.rewrite){
            string context=FloorStudy.Watch(b,prior,FloorStudy.Current);
            if(context!="")return context;
            string extra=AnnualStudy.Watch(b.floor,seen);
            if(extra!="")return extra;
        }
        var other=KeyNodes.Names.Except(seen).Select(n=>(name:n,count:Floors.Count(f=>f.Floor==b.floor&&f.Labels.Contains(n)&&seen.Any(f.Labels.Contains))))
            .OrderByDescending(g=>g.count).FirstOrDefault();
        return other.count<2?"":$"录像中 {other.count} 局同层还见过{other.name}，位置未定。";
    }
    internal static Hint Baseline(Pattern pattern,int row,string exclude="")=>
        Query(exclude==""?Samples:Samples.Where(e=>e.Video!=exclude).ToArray(),pattern,row,new());
    internal static void Check(Action<bool,string> test,string folder){
        test(Films.Length==5&&Films.Select(f=>f.bv).Distinct().Count()==5&&Films.All(v=>v.columns.All(c=>
            c.after>c.before&&c.after<v.seconds&&c.shape.Length==c.answers.Length&&c.vertical.Length+1==c.answers.Length&&
            c.left.Length==c.answers.Length&&c.right.Length==c.answers.Length&&c.answers.Select((a,i)=>a==""||
                c.shape[i]=='?'&&SamiMemory.CanReveal(KeyNodes.Mystery,a,new())).All(ok=>ok))&&
            v.seen.All(s=>s.time<v.seconds&&s.labels.All(KeyNodes.Important))),"五局公开录像 · 来源、时间、列形与标签");
        test(Answers.Length==13&&Answers.Count(KeyNodes.Important)==10&&KeyNodes.Names.All(Answers.Contains)&&Samples.Length==Answers.Length,
            "十三格配对含十格重点，空标签、明牌和重复画面不加票");
        var split=Films.Single(f=>f.part==2);
        test(!Touch(Shape(split.columns[0]),0)&&split.Url(0).EndsWith("?p=2&t=0"),"分 P 直链保留集号，隔战斗的两个问号不视为相邻");
        var a=new Board{template="sami",floor=2,ok=true,auto=true,observed=true,source="窗口 · 可见节点"};
        void Add(int col,int row,string label)=>a.nodes.Add(new Spot{col=col,row=row,x=.14+.352*col,y=.28+.168*row,type=label});
        Add(0,0,"不期而遇");Add(0,1,"不期而遇");Add(1,0,KeyNodes.Mystery);Add(1,1,KeyNodes.Mystery);
        for(int r=0;r<3;r++)Add(2,r,"凶戾的预感");
        a.edges=new(){new[]{0,2},new[]{1,3},new[]{2,3},new[]{2,4},new[]{2,5},new[]{3,6}};
        // Check the original five-film fallback independently. The annual
        // N15 model may abstain when only a single BV supports an answer.
        var legacy=new Run{Difficulty=-1};
        var report=SamiMemory.Analyze(legacy,a,Array.Empty<Run>(),true);
        test(report.Hints[2].Film==KeyNodes.Scout&&report.Hints[3].Film==KeyNodes.Tree&&
            report.Hints.Values.All(h=>h.Total==0&&h.Lead=="")&&a.nodes[2].type==KeyNodes.Mystery,
            "双问号、上分叉 · 输出录像参考，不改地图，不当作个人预测");
        FogAudit.Observe(legacy,a,new());
        test(legacy.Forecasts.Any(q=>q.Film==KeyNodes.Tree&&q.Guess=="")&&KeyNodes.Evaluate(legacy.Forecasts).Guesses==0,"录像提示单独冻结，不混入精确命中");
        a.edges.Clear();test(Infer(a,2,15,new()).Candidate=="","缺连线不定位");
        a.edges.AddRange(new[]{new[]{0,2},new[]{1,3},new[]{2,3},new[]{2,5},new[]{3,6}});
        test(Infer(a,2,-1,new()).Candidate.Contains('、')&&Infer(a,2,14,new()).Candidate=="","分叉冲突退回纵连组合，非 N15 不套用");
        a.rewrite=true;test(Infer(a,2,15,new()).Candidate=="","密文改写不查录像");
        a.rewrite=false;a.nodes[2].type=KeyNodes.Tree;
        test(Watch(a,Array.Empty<Board>(),-1).Contains(KeyNodes.Scout),"不同视频同层共现仅给寻找方向");
        int one=0,hit=0,two=0,covered=0;
        var log=new List<string>{"按 BV 留整局，输入仅使用揭晓前的列形与相邻连线。缺失值不等于没有连线。"};
        foreach(var v in Films){
            var rest=Fit(Films.Where(t=>t.bv!=v.bv)).ToArray();
            test(rest.All(e=>e.Video!=v.bv),"留出整局，不混入同片帧 · "+v.opening);
            foreach(var e in Samples.Where(e=>e.Video==v.bv)){
                string candidate=Query(rest,e.Layout,e.Row,new()).Candidate;
                if(candidate.Contains('、')){two++;if(candidate.Split('、').Contains(e.Label))covered++;}
                else if(candidate!=""){one++;if(candidate==e.Label)hit++;}
                log.Add($"{v.bv}   {e.Layout.Floor} 层 {e.Row+1} 行   {(candidate==""?"未报":candidate)} → {e.Label}");
            }
        }
        log.Add($"单项报出 {one}，报对 {hit}。双候选报出 {two}，其中含正确类型 {covered}。总计 {Samples.Length} 格。");
        File.WriteAllLines(Path.Combine(folder,"film-checks.txt"),log);
    }
}
