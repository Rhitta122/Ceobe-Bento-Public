using System.Numerics;
namespace Tide;

// Model inputs stop at the pre-move observation. No source IDs, future
// labels, absolute map columns or ticket/route decisions are inputs.
internal static class NodeKernel {
    internal sealed record View(int area,int row,string shape,string vertical,string left,string right,
        int known,int curr,int unknown,int count,Dictionary<string,int> span);
    internal sealed record Weights(string mode,double[][] bias,Dictionary<string,double[]> weights);
    internal static readonly string[] Variants={"original","frequency","screen","prior","column","geometry",
        "density","nearby","mix","compact","span","joint","blend","mild"};
    internal static bool Valid(Weights m){
        int n=m.mode is "compact" or "joint" or "span"?8:4;
        bool Row(double[]? r)=>r!=null&&r.Length==n&&r.All(x=>double.IsFinite(x)&&Math.Abs(x)<60);
        return m.mode is "frequency" or "prior" or "column" or "geometry" or "density" or "nearby" or "compact" or "span" or "joint"
            && m.bias is {Length:4}&&m.bias.All(Row)&&m.weights is {Count:<1024}&&m.weights.Values.All(Row);
    }
    internal static bool Suitable(View v)=>v.area is >=2 and <=5&&v.shape is {Length:>=2 and <=4}
        &&v.row>=1&&v.row<=v.shape.Length&&v.shape[v.row-1]=='?'&&v.shape.All(x=>"?命战".Contains(x))
        &&v.left.Length==v.shape.Length&&v.right.Length==v.shape.Length&&v.vertical.Length==v.shape.Length-1
        &&v.known is >=0 and <16&&v.curr is >=0 and <256&&v.unknown is >=0 and <=9&&v.count is >=0 and <=12;
    internal static string Need(string variant)=>variant switch{
        "mix"=>"nearby","blend"=>"joint","mild"=>"span","original" or "screen"=>"",_=>variant};
    static double Logistic(double z)=>1/(1+Math.Exp(-Math.Clamp(z,-32,32)));
    static double Logit(double x)=>Math.Log(x/(1-x));
    static int Flag(bool cond)=>cond?1:0;
    static bool Has(int flags,int j)=>(flags&(1<<j))!=0;
    static void Local(View v,List<string> cues){
        int i=v.row-1,n=v.shape.Length;
        var s=v.shape;
        cues.Add(i==0?"u":i==n-1?"d":"mid");cues.Add("id"+i);
        if("1234".Contains(v.left[i]))cues.Add("l"+v.left[i]);
        if("1234".Contains(v.right[i]))cues.Add("r"+v.right[i]);
        bool up=i>0&&v.vertical[i-1]=='1',dn=i+1<n&&v.vertical[i]=='1';
        if(up)cues.Add("up");if(dn)cues.Add("dn");
        if(up&&s[i-1]=='?'||dn&&s[i+1]=='?')cues.Add("fogLink");
        if(i>0&&s[i-1]=='?')cues.Add("adjUp");if(i+1<n&&s[i+1]=='?')cues.Add("adjDown");
    }
    static IEnumerable<string> Keys(View v,string mode,bool multi){
        if(mode is "frequency" or "prior")return Array.Empty<string>();
        int n=v.shape.Length,h=v.shape.Count(c=>c=='?'),b=(v.known|v.curr)&15;
        int q=Math.Min(3,BitOperations.PopCount((uint)b));
        var cues=new List<string>();
        if(multi){
            cues.Add("others"+q);cues.Add("cells"+h);cues.Add("length"+n);
            for(int j=0;j<4;j++)if(Has(b,j))cues.Add("given"+j);
            if(mode!="compact")foreach(var p in v.span)cues.Add("h|"+p.Key+p.Value);
            if(mode=="joint")Local(v,cues);
        }else{
            cues.Add("n"+n);cues.Add("h"+h);cues.Add("q"+q);cues.Add("m"+Flag(v.shape.Contains('命')));
            if(mode is "geometry" or "nearby")Local(v,cues);
            if(mode is "density" or "nearby"){
                for(int j=0;j<4;j++)if(Has(b,j))cues.Add("s"+j);
                for(int j=4;j<8;j++)if(Has(v.curr,j))cues.Add("c"+j);
                if(v.count>=n)cues.Add("more"+Math.Clamp(v.unknown-h,0,3));
            }
        }
        return cues.Concat(cues.Select(k=>"f"+v.area+"|"+k)).Distinct().OrderBy(v=>v,StringComparer.Ordinal);
    }
    static double Partial(View v,Weights m,int j){
        int seen=v.curr|v.known;
        bool multi=m.mode is "joint" or "compact" or "span";
        double[] a=(double[])m.bias[v.area-2].Clone();
        if(m.mode=="frequency")return Logistic(a[j]);
        for(int i=0;i<a.Length;i++)if(Has(seen,i)){
            double pct=multi?i switch{2=>.14,4=>1,5 or 6=>.26,7=>v.area is 3 or 5?.32:1,_=>.055}:
             i switch{2=>.18,3=>.055,_=>.045};
            a[i]+=Math.Log(pct);
        }
        foreach(string f in Keys(v,m.mode,multi)){
            if(!m.weights.TryGetValue(f,out var w))continue;
            for(int i=0;i<a.Length;i++)a[i]+=w[i];
        }
        if(!multi)return Logistic(a[j]);
        double top=a.Max();
        return Math.Exp(a[j]-top)/a.Sum(x=>Math.Exp(x-top));
    }
    internal static double Score(View v,string mode,int label,double baseline,Dictionary<string,Weights> bank){
        if(label is <0 or >3||!Suitable(v)||baseline is <=0 or >=1||!double.IsFinite(baseline)||mode=="original")return baseline;
        double screen=baseline*(Has(v.curr,label)&&!Has(v.known,label)?.25:1);
        if(mode=="screen")return screen;
        string k=Need(mode);
        if(!bank.TryGetValue(k,out var m)||m.mode!=k)return baseline;
        double p=Partial(v,m,label);
        double mix=mode switch{"mix"=>.5,"blend"=>.58,"mild"=>.25,_=>1};
        return mix==1?p:Logistic((1-mix)*Logit(screen)+mix*Logit(p));
    }
}
