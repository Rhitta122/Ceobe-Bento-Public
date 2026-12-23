using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace Tide;
public sealed partial class Shell
{
    sealed record PastLight(int Zone,int Fire,int Start,int[][] Cells,int[] Bright,int[][] Strokes,int[] Adjacent,int[] Opened){
        internal int M(int k)=>Array.FindIndex(Cells,x=>x[0]==k);
        internal int[] Pair(int[] e)=>new[]{M(e[0]),M(e[1])};
        internal Board Rebuild()=>new Board{ok=true,template="sui",floor=Zone,source="回放前帧",
            nodes=Cells.Select(u=>new Spot{row=u[0]/7,col=u[0]%7,type=GardenData.Inner[u[1]-1],x=(u[0]%7+1)/8d,y=(u[0]/7+1)/6d}).ToList(),
            edges=Strokes.Select(Pair).ToList(),
            Garden=new(){Mode=854,Candle=Fire,Origin=Array.FindIndex(Cells,u=>u[1]==11),
                Bright=Bright.Select(M).ToArray(),Lit=Strokes.Where(e=>e[2]==1).Select(Pair).ToArray()}};
    }
    static void CheckLightFrames(string path,Action<bool,string> check){
        const string want="20A49D7C7189CDB78E9F869ACC1B34FF3A2AD2830FBA40F7C522FC739671239E";
        if(new FileInfo(path).Length>1200000)throw new InvalidDataException("开路测试包大小异常");
        var bytes=File.ReadAllBytes(path);
        if(Convert.ToHexString(SHA256.HashData(bytes))!=want)throw new InvalidDataException("开路测试包版本不一致");
        var samples=JsonSerializer.Deserialize<PastLight[]>(bytes)!;
        if(samples.Length!=547)throw new InvalidDataException();
        for(int i=0;i<samples.Length;i++){
            var s=samples[i];var b=s.Rebuild();
            bool supports=b.Valid()&&GardenPlan.LitOptions(b).OrderBy(q=>q).SequenceEqual(s.Opened.Select(s.M).OrderBy(q=>q))&&
                GardenLight.Neighboring(b,s.M(s.Start)).SequenceEqual(s.Adjacent.Select(s.M));
            check(supports&&AllLightPaths(b),$"残识前帧 {i+1} 可选亮格、相邻问号及逐格预算");
        }
    }
    static Run LightRun(Board b){
        var r=new Run{Difficulty=18};r.Take(b);
        GardenData.Info(r).OverLife=8;
        return r;
    }
    // Independent reverse distance search. A new probe can start at
    // any eligible light. Only the undecided segment is counted.
    static bool AllLightPaths(Board b){
        Run r=LightRun(b);
        int[] open=GardenPlan.Best(r,b).Select(q=>q.First).ToArray();
        var g=b.Garden!;
        var fog=Enumerable.Range(0,b.nodes.Count).Where(i=>b.nodes[i].type=="未明"&&!g.Weak.Contains(i)&&!g.Lit.Any(e=>e.Contains(i))).ToArray();
        int n=b.nodes.Count;
        int[,] d=new int[n,n];
        for(int i=0;i<n;i++)for(int j=0;j<n;j++)d[i,j]=i==j?0:99;
        foreach(var e in b.edges){d[e[0],e[1]]=d[e[1],e[0]]=1;}
        foreach(int k in fog)for(int i=0;i<n;i++)for(int j=0;j<n;j++)
            if(d[i,k]+d[k,j]<d[i,j])d[i,j]=d[i,k]+d[k,j];
        foreach(int t in fog){
            var paths=GardenLight.Find(r,b,t).Lines;
            var roots=open.Where(x=>d[t,x]<99).OrderBy(x=>x);
            if(!roots.SequenceEqual(paths.Select(p=>p.First).OrderBy(x=>x)))return false;
            int prior=-1,adj=0;
            foreach(var p in paths){
                if(p.Reveal!=d[t,p.First]||p.Reveal<prior||p.Reveal==prior&&p.Adjacent.Length>adj||
                    p.Steps[^1]!=t||p.Steps.Distinct().Count()!=p.Through||p.Through!=p.Reveal+1||p.Fire!=g.Candle||
                    p.Steps.Skip(1).Any(i=>!fog.Contains(i))||p.Steps.Zip(p.Steps.Skip(1)).Any(e=>!GardenMap.Has(b.edges,e.First,e.Second)))return false;
                prior=p.Reveal;adj=p.Adjacent.Length;
            }
        }
        return true;
    }
    static void CheckLight(Action<bool,string> check){
        var b=GardenExample(3);var r=LightRun(b);
        GardenLight.Line[] Lines(int goal=14)=>GardenLight.Find(r,b,goal).Lines;
        var keep=JsonSerializer.Serialize(r);
        var q=Lines().Single();
        check(q.First==17&&q.Steps.SequenceEqual(new[]{17,16,15,14})&&q.Reveal==3&&q.Through==4&&q.Fire==10,"A4 直接从亮格 D4 开始，揭开和进入分开计费");
        check(Lines(7).Length==2&&Lines(7).All(x=>x.Reveal==1&&x.Adjacent.Length==2),"E2 可从两格起步，分别只需打通一格");
        check(Lines(20).Length==0&&Lines(11).Length==0&&Lines(-1).Length==0&&Lines(26).Length==0&&
            Lines(19).Length==0,"缺线、起点、无效编号、孤立亮格不推路");
        check(keep==JsonSerializer.Serialize(r)&&AllLightPaths(b),"不写地图、实读、余额或对局，入口与逐格独立距离一致");
        var g=r.Garden!;var map=b.Garden!;
        foreach(int candle in new[]{1,2,3,4,10}){
            g.Candles=candle;var a=Lines().Single();
            check(a.Fire==candle&&a.Budget().Contains(candle<3?"还差 "+(3-candle):candle==3?"刚够":"余 "+(candle-4))&&g.Candles==candle,"临界点烛火 "+candle);
        }
        g.Candles=0;check(Lines().Length==0,"没有烛火不试算");
        g.Candles=10;g.OverLife=1;check(Lines().Length==0,"不可负担的商店不能作为起步建议");
        g.OverLife=8;
        map.Weak=new[]{15};check(Lines().Length==0,"穿过待核问号则不出线");
        map.Weak=new[]{14};check(Lines().Length==0,"目标待核不出线");
        map.Weak=new[]{11};check(Lines().Length==0,"起点待核不出线");
        map.Weak=Array.Empty<int>();map.Notice=true;check(Lines().Length==0,"遮挡时不出线");
        map.Notice=false;b.rewrite=true;check(Lines().Length==0,"改写不出线");
        b.rewrite=false;r.Done=true;check(Lines().Length==0,"结算只回看");r.Done=false;
        var altered=GardenExample(3);altered.Garden!.Candle=9;
        check(GardenLight.Find(r,altered,14).Lines.Length==0,"不在别的画面上挪用余额");
        b=GardenExample(3);r=LightRun(b);
        b.Garden!.Forecast=new[]{new GardenGuess(15,"祸乱",99),new GardenGuess(14,"杂疑",91)};
        check(Lines().Single().Coordinates(b)==q.Coordinates(b)&&r.Garden!.Guests.Count==0,"假设的类型不删路、不改收益");
        b.Garden.Forecast=Array.Empty<GardenGuess>();b.Garden.Lit=b.Garden.Lit.Append(new[]{16,17}).ToArray();
        check(Lines().Length==0,"未明格与亮线冲突不试算");
        b=GardenExample(5);r=LightRun(b);
        check(GardenPlan.LitOptions(b).Any(i=>b.nodes[i].type=="祸乱")&&Enumerable.Range(0,b.nodes.Count).SelectMany(i=>Lines(i)).All(p=>b.nodes[p.First].type!="祸乱"),"没有伺烛客时不由祸乱开路");
        foreach(int sample in new[]{3,4,5})check(AllLightPaths(GardenExample(sample)),"演示图全部候选和独立距离 "+sample);
    }
}
