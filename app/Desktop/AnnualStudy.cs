using System.Security.Cryptography;
using System.Text.RegularExpressions;
namespace Tide;

// A read-only set of public observations. No access to the journal, no retraining
// on displayed suggestions, no external requests. Unknown lines remain unknown.
internal static class AnnualStudy{
    public record Cell(int area,int row,string shape,string vertical,string left,string right,string label,
        double before,double after,bool @checked,int? col=null){
        public FilmStudy.Pattern Pattern=>new(area,shape,vertical,left,right);
    }
    public record Choice(string ticket,string selected,string decision,int? cost,bool? temporary,bool @checked,
                         double before,double after,bool? support=null);
    public record Seen(int area,string label,double time);
    public record Part(string bv,int part,long cid,string date,string title,string partTitle,string sha,
        int seconds,int frames,bool removed,bool reachedEof,int gaps,Cell[] rows,Choice[] draft,Seen[] seen){
        public string Url(double time)=>$"https://www.bilibili.com/video/{bv}/?p={part}&t={(int)time}";
        public string Location=>bv+"  P"+part;
    }
    public record Totals(int parts,int bvCount,int seconds,int frames,int removed,int pairs,int checkedPairs,
        int choices,int checkedChoices,int promotions,int temporary,int seen,int hasMaps,int hasChoices,int hasSeen);
    public record Book(int schema,string study,string scope,int uid,string[] interval,bool final,string group,
        bool trainingReferenceOnly,string[] holdout,Totals stats,Part[] parts);
    public record Example(Part Source,Cell Cell);
    public record Selection(Part Source,Choice Event);
    internal static readonly string[] Priority={KeyNodes.Lost,KeyNodes.Shop,KeyNodes.Tree,KeyNodes.Scout};
    static readonly string[] NonCombat={"不期而遇","得偿所愿","兴致盎然","安全的角落","迷雾重重"};
    static readonly string[] Jobs={"特种","先锋","医疗","近卫","狙击","术师","辅助","重装"};
    const string Other="其他非战斗";
    internal static string Digest {get;private set;}="";
    public static readonly Book? Data=Load();
    public static readonly Part[] Parts=Data?.parts??Array.Empty<Part>();
    public static readonly Example[] Rows=Parts.SelectMany(p=>p.rows.Select(r=>new Example(p,r))).ToArray();
    public static readonly Selection[] Draft=Parts.SelectMany(p=>p.draft.Select(r=>new Selection(p,r))).ToArray();
    public static readonly (string Bv,int Floor,HashSet<string> Labels)[] Areas=Parts.SelectMany(p=>
        p.seen.GroupBy(e=>e.area).Select(g=>(p.bv,g.Key,g.Select(e=>e.label).ToHashSet()))).ToArray();
    public static readonly bool Ready=Data!=null;
    internal static string Time(double seconds){
        int s=(int)seconds;
        return (s>=3600?$"{s/3600}:{s/60%60:00}":$"{s/60:00}")+":"+
            (seconds%60).ToString("00.##",System.Globalization.CultureInfo.InvariantCulture);
    }
    static Book? Load(){
        try{
            var file=Path.Combine(AppContext.BaseDirectory,"data","sami","year-study.json");
            if(!File.Exists(file)||new FileInfo(file).Length>8000000)return null;
            byte[] body=File.ReadAllBytes(file);
            var sig=File.ReadAllText(Path.ChangeExtension(file,"sha256")).Trim();
            string stamp=Convert.ToHexString(SHA256.HashData(body));
            if(!string.Equals(stamp,sig,StringComparison.OrdinalIgnoreCase))return null;
            var d=JsonSerializer.Deserialize<Book>(body);
            if(d==null||!Valid(d))return null;
            Digest=stamp;
            return d;
        }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException
          or NullReferenceException or NotSupportedException or InvalidOperationException or OverflowException){return null;}
    }
    internal static bool Valid(Book d){
        var p=d.parts;var t=d.stats;
        if(d.schema!=1||d.study!="sami-public-08"||d.uid!=1544225||d.scope!="N15"||d.group!="bv"||
           !d.trainingReferenceOnly||d.interval.Length!=2||p.Length<1||p.Length>79)return false;
#if !TIDE_STUDY_PREVIEW
        if(!d.final)return false;
#endif
        if(d.final&&(p.Length!=79||t.bvCount!=76||t.seconds!=493903||d.holdout.Length!=14||
            d.holdout.Any(b=>!p.Any(a=>a.bv==b))))return false;
        if(t.parts!=p.Length||p.Select(x=>x.bv).Distinct().Count()!=t.bvCount||
            p.Select(x=>(x.bv,x.part)).Distinct().Count()!=p.Length||p.Select(x=>x.cid).Distinct().Count()!=p.Length||
            p.Select(x=>x.sha).Distinct().Count()!=p.Length||d.holdout.Distinct().Count()!=d.holdout.Length||
            t.frames!=p.Sum(x=>x.frames)||t.seconds!=p.Sum(x=>x.seconds)||t.removed!=p.Length||
            t.pairs!=p.Sum(x=>x.rows.Length)||t.checkedPairs!=p.Sum(x=>x.rows.Count(r=>r.@checked))||
            t.choices!=p.Sum(x=>x.draft.Length)||t.checkedChoices!=p.Sum(x=>x.draft.Count(r=>r.@checked))||
            t.promotions!=p.Sum(x=>x.draft.Count(r=>r.decision=="promotion"))||
            t.temporary!=p.Sum(x=>x.draft.Count(r=>r.temporary==true))||
            t.seen!=p.Sum(x=>x.seen.Length)||t.hasMaps!=p.Count(x=>x.rows.Length>0)||
            t.hasChoices!=p.Count(x=>x.draft.Length>0)||t.hasSeen!=p.Count(x=>x.seen.Length>0))return false;
        foreach(var a in p){
            if(!Regex.IsMatch(a.bv,@"\ABV[A-Za-z0-9]{10}\z")||!Regex.IsMatch(a.sha,@"\A[0-9A-F]{64}\z")||
                a.part is <1 or >3||a.cid<1||a.seconds is <=0 or >99999||Math.Abs(a.seconds*2-a.frames)>2||
                !a.removed||!a.reachedEof||a.gaps!=0||a.title.Length>200||
                !DateTime.TryParseExact(a.date,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None,out var posted)||
                string.CompareOrdinal(a.date,d.interval[0])<0||string.CompareOrdinal(a.date,d.interval[1])>0)return false;
            bool Times(double b,double e)=>0<=b&&b<e&&e<a.frames*.5;
            foreach(var r in a.rows){
                int n=r.shape.Length;
                if(r.area is <2 or >5||n is <2 or >4||r.vertical.Length!=n-1||r.left.Length!=n||r.right.Length!=n||
                    r.row<1||r.row>n||r.shape[r.row-1]!='?'||r.shape.Any(c=>!"战?命".Contains(c))||
                    r.shape.Contains('命')&&r.area<4||r.vertical.Any(c=>!"01?".Contains(c))||
                    (r.left+r.right).Any(c=>!"01234?".Contains(c))||!Times(r.before,r.after)||
                    !(KeyNodes.Important(r.label)||NonCombat.Contains(r.label)))return false;
            }
            if(a.seen.Any(s=>s.area is <2 or >5||!KeyNodes.Important(s.label)||s.time<0||s.time>=a.frames*.5)||
               a.draft.Any(s=>!Jobs.Contains(s.ticket)||s.selected.Length is <1 or >26||
                  !BossGuide.Actors.TryGetValue(s.selected,out var actor)||actor.job!=s.ticket||
                  s.decision is not ("recruit" or "promotion")||!Times(s.before,s.after)||s.cost is <0 or >30||
                  s.support==true&&(s.temporary==true||s.decision!="recruit")||
                  !s.@checked&&(s.cost!=null||s.temporary!=null||s.support!=null)))return false;
        }
        return true;
    }
    static int Match(FilmStudy.Pattern observed,Cell s,int row){
        if(s.area!=observed.Floor||s.shape!=observed.Shape||s.row!=row+1)return -1;
        string a=observed.Vertical+observed.Left+observed.Right;
        string b=s.vertical+s.left+s.right;
        int score=0;bool incident=false;
        int n=s.shape.Length;
        for(int k=0;k<a.Length;k++){
            if(a[k]=='?'||b[k]=='?')continue;
            if(a[k]!=b[k])return -1;
            if(k==n-1+row||k==2*n-1+row)incident=true;
            score++;
        }
        return incident&&score>=2?score:-1;
    }
    internal static FilmStudy.Hint? Query(IEnumerable<Example> train,FilmStudy.Pattern x,int row,PublicRoutes.Prior allowed){
        int n=x.Shape.Length;
        if(x.Floor is <2 or >5||n is <2 or >4||x.Left.Length!=n||x.Right.Length!=n||x.Vertical.Length!=n-1||
           row<0||row>=n||x.Shape[row]!='?'||allowed.Unique!="")return null;
        var fits=train.Select(e=>(e,rank:Match(x,e.Cell,row))).Where(p=>p.rank>=2).ToArray();
        if(fits.Length==0)return null;
        int best=fits.Max(p=>p.rank);
        // Adjacent recordings in the same submission may share a run. A BV
        // has at most one vote and a disagreement cannot win by repetition.
        var votes=fits.Where(p=>p.rank>=best-1).GroupBy(p=>p.e.Source.bv).Select(g=>{
            int top=g.Max(p=>p.rank);
            var group=g.Where(p=>p.rank==top).Select(p=>p.e).ToArray();
            string[] labels=group.Select(e=>KeyNodes.Important(e.Cell.label)?e.Cell.label:Other).Distinct().ToArray();
            return (label:labels.Length==1?labels[0]:Other,top,example:group.OrderByDescending(e=>e.Cell.@checked).First());
        }).ToArray();
        var preferred=votes.Where(v=>KeyNodes.Important(v.label)&&allowed.Permits(v.label))
            .GroupBy(v=>v.label).OrderByDescending(g=>g.Count()).ThenBy(g=>Array.IndexOf(Priority,g.Key)).ToArray();
        int total=votes.Length;
        if(preferred.Length==0)return new("","同型录像未给出重点格的有效参考。");
        int win=preferred[0].Count();
        var reference=preferred[0].OrderByDescending(v=>v.example.Cell.@checked).ThenByDescending(v=>v.top).First().example;
        string name=preferred[0].Key;
        if(win>=2&&3*win>=2*total)
            return new(name,$"同型 {total} 稿中 {win} 稿出现{name}，待揭晓。",reference);
        if(preferred.Length>=2&&preferred[1].Count()>=2&&(win+preferred[1].Count())*5>=total*4){
            string pair=name+"、"+preferred[1].Key;
            return new(pair,$"同型 {total} 稿有两种主要结果，不能确定是哪一种。",reference);
        }
        return new("",total==1?"同型仅见 1 稿，保留原片作参考。":$"同型 {total} 稿的结果不集中，暂不定位。",reference);
    }
    internal static string Watch(int floor,string[] seen){
        if(!Ready||seen.Length==0)return "";
        var by=Areas.Where(a=>a.Floor==floor&&seen.Any(a.Labels.Contains)).ToArray();
        int n=by.Select(a=>a.Bv).Distinct().Count();
        var hits=Priority.Except(seen).Select(label=>(label,
            count:by.Where(a=>a.Labels.Contains(label)).Select(a=>a.Bv).Distinct().Count()))
            .Where(p=>p.count>=2).Take(2).Select(p=>p.label+" "+p.count+" 稿").ToArray();
        return hits.Length==0?"":$"同层对照 {n} 稿，另见"+string.Join("、",hits)+"。位置未定。";
    }
}
