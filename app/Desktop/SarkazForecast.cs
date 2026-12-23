namespace Tide;

public sealed record SarkazCounts(double[] v,int n,int groups);
public sealed record SarkazLayer(int[] cols,int smooth,Dictionary<string,SarkazCounts> rows);
public sealed record SarkazModel(string task,int n,int groups,SarkazLayer[] tables,bool upgraded,int held,int heldBV);
public sealed record SarkazBundle(int schema,int grade,string source,SarkazModel roll,SarkazModel mask);
public sealed record SarkazGuess(double[] P,int N,int Groups,string Note){
    public int[] Rank=>Enumerable.Range(1,P.Length-1).Where(i=>P[i]>0).OrderByDescending(i=>P[i]).ThenBy(i=>i).ToArray();
    public string Top(int count=2)=>string.Join("　",Rank.Take(count).Select(i=>$"{SarkazData.Name(i)} {P[i]:P0}"));
}

public static class SarkazForecast
{
    static readonly Lazy<SarkazBundle?> stored=new(()=>{
        try{
            var x=SarkazData.Read<SarkazBundle>("prior");
            return x is {schema:1,grade:18}&&x.roll?.task=="roll"&&x.mask?.task=="mask"?x:null;
        }catch(Exception e)when(e is IOException or JsonException or UnauthorizedAccessException){return null;}
    });
    public static SarkazBundle? Source=>stored.Value;
    public static int[] Profile(int zone,int key,int squad,bool free,int[] recent){
        var last=recent.TakeLast(8).ToArray();
        int n=last.Length,a=last.Count(t=>t==2);
        int rhythm=n<3?0:a*3<n?1:a*3>=2*n?3:2;
        return new[]{zone,key,squad,free?1:0,rhythm,zone is 1 or 2 or 9?zone:3};
    }
    public static int[] Grid(Board b,int i){
        var p=b.nodes[i];
        var ys=b.nodes.Where(q=>q.col==p.col).Select(q=>q.row).OrderBy(r=>r).ToArray();
        var linked=b.edges.Where(e=>e.Contains(i)).Select(e=>b.nodes[e[0]==i?e[1]:e[0]]).ToArray();
        return new[]{b.floor,p.row,ys.Length,Array.IndexOf(ys,p.row),Math.Min(3,linked.Count(q=>q.col<p.col)),
            Math.Min(3,linked.Count(q=>q.col>p.col)),linked.Count(q=>q.col==p.col),Math.Min(p.row,6-p.row)};
    }
    public static int[] Allowed(int area,int key){
        // The guaranteed first shop is resolved by SarkazEffects.Refresh.
        int[] pool=area==1?new[]{1,2,3,10}:new[]{1,2,3,4,6,9,10};
        return pool.Where(j=>j!=key).ToArray();
    }
    // Same capped counts, grouping and smoothing as the held-out replay.
    // All labels are masked for Grid. Missing rows back off to a coarser layer.
    public static SarkazGuess? Evaluate(SarkazModel? model,int[] feature){
        if(model==null||model.tables==null||feature[0] is <1 or >9)return null;
        var keys=model.task=="mask"?Enumerable.Range(1,14).ToArray():Allowed(feature[0],feature[1]);
        var p=new double[15];
        foreach(int i in keys)p[i]=1d/keys.Length;
        int n=0,groups=0;
        foreach(var layer in model.tables){
            if(layer.cols.Any(t=>t<0||t>=feature.Length))return null;
            string key=string.Join(",",layer.cols.Select(j=>feature[j].ToString(System.Globalization.CultureInfo.InvariantCulture)));
            if(!layer.rows.TryGetValue(key,out var row)||row.groups<2||row.v.Length!=15)continue;
            double mass=keys.Sum(k=>row.v[k]);
            if(mass<=0)continue;
            foreach(int k in keys)p[k]=(p[k]*layer.smooth+row.v[k])/(mass+layer.smooth);
            n=row.n;groups=row.groups;
        }
        if(n==0||p.Any(x=>!double.IsFinite(x)||x<0)||Math.Abs(p.Sum()-1)>.00001)return null;
        return new(p,n,groups,model.task=="mask"?"遮住图标后的结构参考":"N18 录像混合统计"+(model.upgraded?"":" · 基础频率"));
    }
    public static SarkazGuess? Mask(Board b,int i){
        if(!SarkazTravel.Valid(b)||i<0||i>=b.nodes.Count||!b.edges.Any(e=>e.Contains(i)))return null;
        return Evaluate(Source?.mask,Grid(b,i));
    }
    public static int[] Recent(SarkazRun settings)=>settings.History.Where(x=>x.Rule=="普通").TakeLast(8).Select(x=>x.After).ToArray();
    public static string Context(SarkazEffects e)=>string.Join("、",new[]{"希望时代的涂鸦","死仇时代的恨意","美愿时代的留恋"}.Where(e.Has));
    public static string Note(SarkazEffects e){
        var notes=new List<string>();
        if(e.Difficulty!=18)notes.Add("该难度未单独验证");
        if(e.Zone==9)notes.Add("断章种类影响结果池");
        if(e.Has("希望时代的涂鸦"))notes.Add("涂鸦排除紧急");
        if(e.Has("死仇时代的恨意"))notes.Add("恨意更易出紧急");
        if(e.Has("美愿时代的留恋"))notes.Add("留恋更易出得偿所愿");
        if(e.Settings.BandId=="")notes.Add("请先选分队核对免费次数");
        return string.Join("，",notes);
    }
    public static SarkazGuess? Roll(SarkazEffects e,int key,bool free){
        if(e.Difficulty!=18||e.Horn||key is <1 or 7 or >11||free&&e.Squad==2)return null;
        var f=Profile(e.Zone,key,e.Squad,free,Recent(e.Settings));
        var g=Evaluate(Source?.roll,f);
        if(g==null)return null;
        if(e.Has("希望时代的涂鸦")){
            var v=g.P.ToArray();v[2]=0;
            var mass=v.Sum();if(mass<=0)return null;
            g=g with{P=v.Select(u=>u/mass).ToArray(),Note=g.Note+" · 已排除紧急"};
        }
        return g;
    }
    public static string Local(IEnumerable<Run> runs,SarkazEffects e,int key,bool free){
        var tag=Context(e);
        var q=runs.SelectMany(r=>r.Sarkaz?.History??Enumerable.Empty<SarkazObservation>())
            .Where(t=>t.Area==e.Zone&&t.Difficulty==e.Difficulty&&t.Squad==e.Squad&&t.Context==tag&&
                 t.Rule=="普通"&&t.Before==key&&t.Free==free).ToArray();
        if(q.Length==0)return "本机相同条件暂无记录";
        var top=q.GroupBy(t=>t.After).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key).Take(3);
        return $"本机同条件 {q.Length} 次　"+string.Join("  ",top.Select(g=>$"{SarkazData.Name(g.Key)} {g.Count()} 次"));
    }
    public static string Audit(IEnumerable<SarkazObservation> rows){
        var list=rows.ToArray();
        var eligible=list.Where(x=>x.Rule=="普通"&&x.Forecast?.Length==15).ToArray();
        int hit=0,two=0;
        foreach(var v in eligible){
            var rank=new SarkazGuess(v.Forecast,0,0,"").Rank;
            if(rank.FirstOrDefault()==v.After)hit++;
            if(rank.Take(2).Contains(v.After))two++;
        }
        string tally=eligible.Length==0?"还没有可检验的事前估计":$"首选 {hit}/{eligible.Length}　前二 {two}/{eligible.Length}";
        return $"已核对刷新 {list.Length} 次　"+tally;
    }
}
