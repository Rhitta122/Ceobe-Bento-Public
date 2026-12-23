namespace Tide;

// Fit geometry from annotated public edges. A changed node may inform spacing,
// never a hidden name. Rule templates have no run id and cannot vote as games.
internal static class PublicRoutes {
    public record Plan(string reference,string[][] areas);
    internal record Prior(string Note="",string Unique="",HashSet<string>? Choices=null){
        public bool Permits(string label)=>Choices==null||Choices.Contains(label);
    }
    internal static readonly Plan Data=Catalog.Read<Plan>("data/sami/routes.json");
    internal static readonly double DX,DY;
    public static readonly int Samples,Edges,Vertical;
    internal static readonly double[] Thresholds;
    static PublicRoutes(){
        var calibration=Catalog.Read<JsonElement>("data/sami/route-samples.json");
        Thresholds=calibration.GetProperty("thresholds").EnumerateArray().Select(x=>x.GetDouble()).ToArray();
        var docs=calibration.GetProperty("samples").EnumerateArray().ToArray();
        var x=new List<double>();var y=new List<double>();
        Samples=docs.Length;
        foreach(var sample in docs){
            var points=sample.GetProperty("nodes");
            foreach(var e in sample.GetProperty("edges").EnumerateArray()){
                var a=points[e[0].GetInt32()];var b=points[e[1].GetInt32()];
                double dx=Math.Abs(a[0].GetDouble()-b[0].GetDouble()),dy=Math.Abs(a[1].GetDouble()-b[1].GetDouble());
                if(dx<.02&&dy is >.14 and <.20)y.Add(dy);
                else if(dx is >.30 and <.40)x.Add(dx);
            }
        }
        static double Median(List<double> v,double fallback){
            if(v.Count==0)return fallback;v.Sort();return (v[v.Count/2]+v[(v.Count-1)/2])/2;
        }
        DX=Median(x,.352);DY=Median(y,.168);Vertical=y.Count;Edges=x.Count+y.Count;
    }
    // A small, high contrast strip above a card, learned from positive and negative
    // patches in both public maps. Only suppress a sample, never infer an answer.
    internal static bool HasBanner(byte[] pixels,int x,int y){
        if(x<46||x>1234||y<48||y>=720)return false;
        for(int k=0;k<3;k++){
            double sum=0,sq=0,edge=0;int white=0;
            for(int row=y-47;row<y-31;row++){
                double last=0;
                for(int u=0;u<30;u++){
                    int off=(row*1280+x-45+30*k+u)*4;
                    double v=(pixels[off]+2*pixels[off+1]+pixels[off+2])*.25;
                    sum+=v;sq+=v*v;if(v>=202)white++;
                    if(u!=0)edge+=Math.Abs(v-last);
                    last=v;
                }
            }
            double mean=sum/480;
            if(edge/464<Thresholds[0]||sq/480-mean*mean<Thresholds[1]*Thresholds[1]||white/480.0<Thresholds[2])return false;
        }
        return true;
    }
    static readonly string[] non={"安全的角落","不期而遇","兴致盎然","迷雾重重","得偿所愿","失与得","先行一步","诡意行商","树篱之途"};
    // Each pair encodes maximum visible rows then allowed class. Cropped columns
    // may contain unseen rows. Never assert that the right edge is the exit.
    static string[] Allowed(char kind,int f)=>kind switch{
        'B'=>new[]{"战斗"},'S'=>new[]{"诡意行商"},'R'=>new[]{"得偿所愿"},'D'=>new[]{"命运所指"},'X'=>new[]{"险路恶敌"},
        'E'=>new[]{"战斗","不期而遇"},'L'=>new[]{"不期而遇","失与得"},'C'=>new[]{"不期而遇","兴致盎然"},
        'I'=>new[]{"不期而遇"},'N'=>non,_=>non.Where(n=>f!=1||n is not ("失与得" or "先行一步")).Append("战斗").ToArray()
    };
    static bool Fits(string type,string[] choices){
        if(type=="诡秘的预感")return choices.Any(non.Contains);
        if(type=="凶戾的预感"||SamiMemory.Generic(type)||Catalog.Stages.Any(s=>s.name==type&&s.kind is "普通" or "紧急"))
            return choices.Contains("战斗");
        return choices.Contains(type);
    }
    internal static Prior Infer(Board b,int i){
        int f=b.floor;
        if(f is <1 or >8||b.rewrite||i<0||i>=b.nodes.Count||!SamiMemory.Target(b.nodes[i].type)||
            b.nodes.Any(n=>n.manual)||b.nodes.Count<2)return new();
        bool battle=b.nodes[i].type!="诡秘的预感";
        var groups=b.nodes.GroupBy(n=>n.col).OrderBy(g=>g.Average(n=>n.x)).ToArray();
        if(groups.Length<2)return new();
        double left=groups[0].Average(n=>n.x);
        int[] offsets=groups.Select(g=>(int)Math.Round((g.Average(n=>n.x)-left)/DX)).ToArray();
        if(offsets.Distinct().Count()!=groups.Length||groups.Where((g,j)=>g.Any(n=>Math.Abs(n.x-left-DX*offsets[j])>.034)).Any())return new();
        int target=Array.FindIndex(groups,g=>g.Contains(b.nodes[i]));
        var options=new HashSet<string>();var columns=new SortedSet<int>();
        foreach(var layout in Data.areas[f-1]){
            var cells=layout.Split(' ');
            for(int start=0;start+offsets.Last()<cells.Length;start++){
                bool valid=true;
                for(int g=0;g<groups.Length;g++){
                    string cell=cells[start+offsets[g]];
                    var allowed=Allowed(cell[1],f);
                    if(groups[g].Count()>cell[0]-'0'||groups[g].Any(n=>!Fits(n.type,allowed))){valid=false;break;}
                }
                if(!valid)continue;
                int col=start+offsets[target];
                columns.Add(col+1);
                options.UnionWith(Allowed(cells[col][1],f).Where(non.Contains));
            }
        }
        if(columns.Count==0)return new();
        string pos="常规路线 · 第 "+string.Join(" / ",columns)+" 列";
        if(battle){
            var pool=SamiMemory.Pool(f);
            return new(pos+(pool.Count==0?"。战斗关名待揭晓。":$"。本区有 {pool.Count} 个常规候选，未区分紧急。"));
        }
        if(options.Count==0)return new();
        if(options.Count==1){
            string name=options.First();
            // At least one actual incoming or outgoing edge connects this column.
            bool linked=b.edges.Any(e=>e.Contains(i)&&!SamiLinks.IsVertical(b,e));
            return new(pos+"，仅匹配"+name+(linked?"。":"，缺少连线佐证。"),linked?name:"",options);
        }
        string note=options.Count<=3?"，候选"+string.Join("、",options):
            f==1?"。自然生成可排除失与得、先行一步。":"。仍有多种非战斗节点。";
        return new(pos+note,"",options);
    }
}
