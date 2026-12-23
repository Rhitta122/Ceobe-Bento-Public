using static Tide.AnnualStudy;
namespace Tide;

// A prior over a floor, never a label for a location. Excludes terminal rewards,
// automatic matches, and anything first seen at or after the decision.
internal static class FloorStudy {
    internal record Row(string Film,int Floor,int Label,int Seen);
    internal record Level(double[] Prior,int Films);
    internal record Metrics(int Bv,int N,int Targets,int Earlier,double Brier,double EqualBvBrier,int TopTwo,int TopOne);
    internal record Test(Metrics Baseline,Metrics Context){
        public bool Passed=>Baseline.Bv>=5&&Baseline.Targets>=12&&Baseline.Earlier>0&&
            Context.EqualBvBrier<Baseline.EqualBvBrier&&Context.Brier<=Baseline.Brier&&Context.TopTwo>=Baseline.TopTwo;
    }
    internal record Model(Level[] Levels,Test Dev,Test? Locked){
        public bool Enabled=>Dev.Passed&&Locked is {Passed:true};
    }
    static readonly Lazy<Model?> Cache=new(Train);
    internal static Model? Current=>Cache.Value;
    static int ClassIndex(string s){
        int k=Array.IndexOf(Priority,s);
        return k>=0?k:4;
    }
    static int Mask(IEnumerable<string> names)=>names.Where(KeyNodes.Important).Aggregate(0,(state,n)=>state|(1<<ClassIndex(n)));
    internal static Row[] Clean(Part[] parts)=>parts.SelectMany(p=>p.rows
        .Where(c=>c.@checked&&!(c.area==2&&c.col==4||c.area==4&&c.col==5))
        .Select(c=>new Row(p.bv,c.area,ClassIndex(c.label),
            Mask(p.seen.Where(a=>a.area==c.area&&a.time<=c.before-1).Select(a=>a.label))))).ToArray();
    static Level Fit(IEnumerable<Row> rows,double[] seed,int weight){
        var counts=seed.Select(x=>x*weight).ToArray();
        int units=0;
        foreach(var g in rows.GroupBy(a=>a.Film)){
            units++;
            foreach(var a in g)counts[a.Label]+=1d/g.Count();
        }
        return new(counts.Select(c=>c/(units+weight)).ToArray(),units);
    }
    static Level[] Learn(Row[] data){
        var all=Fit(data,Enumerable.Repeat(.2,5).ToArray(),2);
        return Enumerable.Range(2,4).Select(k=>Fit(data.Where(a=>a.Floor==k),all.Prior,4)).ToArray();
    }
    internal static double[] Adjust(Level level,int seen){
        var p=level.Prior.Select((x,k)=>(seen&(1<<k))!=0?x*.25:x).ToArray();
        double total=p.Sum();
        return p.Select(x=>x/total).ToArray();
    }
    static int[] Two(double[] p)=>Enumerable.Range(0,5).OrderByDescending(i=>p[i]).Take(2).ToArray();
    static Test Evaluate(Row[] set,Func<string,Level[]> train){
        var errors=new List<(string Film,double Base,double Adjusted)>();
        var hits=new int[2];var single=new int[2];
        foreach(var g in set.GroupBy(a=>a.Film)){
            var model=train(g.Key);
            foreach(var row in g){
                var l=model[row.Floor-2];
                double Check(double[] p,int k){
                    if(row.Label<4){
                        var order=Two(p);
                        if(order.Contains(row.Label))hits[k]++;
                        if(order[0]==row.Label)single[k]++;
                    }
                    return p.Select((q,i)=>q-(i==row.Label?1:0)).Sum(x=>x*x);
                }
                errors.Add((row.Film,Check(l.Prior,0),Check(Adjust(l,row.Seen),1)));
            }
        }
        var by=errors.GroupBy(x=>x.Film).ToArray();
        Metrics M(int k){
            double Loss((string Film,double Base,double Adjusted) x)=>k==0?x.Base:x.Adjusted;
            return new(by.Length,set.Length,set.Count(x=>x.Label<4),set.Count(x=>x.Seen!=0),
                Math.Round(errors.Average(Loss),6),Math.Round(by.Average(g=>g.Average(Loss)),6),hits[k],single[k]);
        }
        return new(M(0),M(1));
    }
    static Model? Train(){
        if(Data is not {} book)return null;
        var set=Clean(book.parts);
        var dev=set.Where(a=>!book.holdout.Contains(a.Film)).ToArray();
        var locked=set.Where(a=>book.holdout.Contains(a.Film)).ToArray();
        if(dev.Select(a=>a.Film).Distinct().Count()<5)return null;
        var levels=Learn(dev);
        return new(levels,Evaluate(dev,bv=>Learn(dev.Where(a=>a.Film!=bv).ToArray())),
            book.final&&locked.Length>0?Evaluate(locked,_=>levels):null);
    }
    internal static string Watch(Board b,Board[] prior,Model? model){
        if(model is not {Enabled:true}||b.floor is <2 or >5||!SamiMemory.Trusted(b,b.floor)||
            !b.nodes.Any(n=>n.type==KeyNodes.Mystery))return "";
        var level=model.Levels[b.floor-2];
        if(level.Films<5)return "";
        int known=Mask(prior.Where(a=>SamiMemory.Trusted(a,b.floor)&&(b.time-a.time).TotalSeconds>=1)
            .SelectMany(a=>a.nodes).Select(n=>n.type));
        if(known==0)return "";
        var present=b.nodes.Select(n=>n.type).ToHashSet();
        var options=Two(Adjust(level,known)).Where(i=>i<4)
            .Select(i=>((known&(1<<i))!=0||present.Contains(Priority[i])?"另一处":"")+Priority[i]).ToArray();
        return options.Length==0?"":$"同层参考 · 留意{string.Join("、",options)}。依据 {level.Films} 稿，不能定位到格。";
    }
}
