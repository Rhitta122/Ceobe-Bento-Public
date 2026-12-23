namespace Tide;

// A query about a chosen fog cell. This is deliberately separate from
// GardenPlan.Best, forecasts, the diary and actual resource spending.
internal static class GardenLight
{
    internal sealed record Line(int[] Steps,int[] Adjacent,int Fire){
        internal int First=>Steps[0];
        internal int Reveal=>Steps.Length-1;
        internal int Through=>Steps.Length;
        internal string Coordinates(Board b)=>string.Join(" › ",Steps.Select(i=>GardenData.Pos(b.nodes[i])));
        internal string Entry(Board b)=>GardenData.At(b,First);
        internal string Budget()=>Fire<Reveal?$"开路还差 {Reveal-Fire} 点，算上目标差 {Through-Fire} 点。":
            Fire==Reveal?"刚够开路，再进此格还差 1 点。":$"算上目标要 {Through} 点，余 {Fire-Through}。";
        internal string Brief(Board b)=>"从 "+Entry(b)+$" 起，试算 {Reveal} 点揭开。"+Budget();
        internal bool Has(int i,int j){
            int k=Array.IndexOf(Steps,i);
            return k>=0&&(k>0&&Steps[k-1]==j||k+1<Steps.Length&&Steps[k+1]==j);
        }
    }
    internal sealed record Result(Line[] Lines,string Why){
        internal Line? At(int before)=>Lines.FirstOrDefault(q=>q.First==before)??Lines.FirstOrDefault();
    }

    static int Address(Board b,int i)=>7*b.nodes[i].row+b.nodes[i].col;
    // Only orthogonal strokes actually present in the input. Fog on a
    // colored line is contradictory, as is an uncertain cell at either end.
    static bool Fog(Board b,int i)=>b.nodes[i].type=="未明"&&!b.Garden!.Weak.Contains(i)&&!b.Garden.Lit.Any(e=>e.Contains(i));
    static IEnumerable<int> Next(Board b,int i)=>b.edges.Where(e=>e.Contains(i)).Select(e=>e[0]+e[1]-i)
        .Where(j=>Fog(b,j)).OrderBy(j=>Address(b,j));
    // A lighted icon implies a potential first step, not confirmed completion.
    // Use connected bright cells. Neither isolated glyphs nor the original
    // entry can act as the current position. Weak cells cannot be shortcuts.
    internal static int[] Neighboring(Board b,int i){
        if(!b.Valid()||b.floor<9||b.rewrite||b.Garden is not {Notice:false} g||
            g.Weak.Contains(g.Origin)||!GardenPlan.LitOptions(b).Contains(i))return Array.Empty<int>();
        return Next(b,i).ToArray();
    }

    internal static Result Find(Run r,Board b,int goal){
        Result Stop(string why)=>new(Array.Empty<Line>(),why);
        if(!b.Valid()||b.floor<9||goal<0||goal>=b.nodes.Count||b.nodes[goal].type!="未明")return Stop("");
        var g=b.Garden!;
        if(r.Done||b.floor!=r.Floor||b.Signature()!=r.Map?.Signature()||g.Notice||b.rewrite)
            return Stop("请切回本局当前残识图，等画面稳定。");
        if(g.Weak.Contains(g.Origin)||!Fog(b,goal))return Stop("先核对起点、目标轮廓与亮线。");
        if(GardenData.Candle(r,b) is not int fire||fire is <1 or >99)return Stop("需要有效烛火余额才能试算。");
        var choices=GardenPlan.Best(r,b).OrderByDescending(v=>v.Value).ThenBy(v=>Address(b,v.First)).ToArray();
        if(choices.Length==0)return Stop("没有能确认的起步格。先核对亮线、伺烛客和资源。");
        var all=new List<Line>();
        foreach(var first in choices.Select(v=>v.First)){
            var adjacent=Next(b,first).ToArray();
            if(adjacent.Length==0)continue;
            var prev=new Dictionary<int,int>{{first,-1}};
            var queue=new Queue<int>();queue.Enqueue(first);
            while(queue.TryDequeue(out int i)){
                if(i==goal){
                    var path=new List<int>();
                    for(int j=i;j!=-1;j=prev[j])path.Add(j);
                    path.Reverse();
                    all.Add(new(path.ToArray(),adjacent,fire));
                    break;
                }
                foreach(int j in Next(b,i))if(prev.TryAdd(j,i))queue.Enqueue(j);
            }
        }
        if(all.Count==0)return Stop("没有读到从可选亮格连到此处的完整灰线。缺线也可能是画面没读清。");
        // Stable sorting keeps base resource/roster preferences on equal routes.
        return new(all.OrderBy(v=>v.Reveal).ThenByDescending(v=>v.Adjacent.Length).ToArray(),"");
    }
}
