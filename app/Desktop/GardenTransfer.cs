namespace Tide;

// Only an inspection budget. Price tags prove the step FROM the current
// location. Following a chain of dotted links is never an available action.
internal sealed record GardenTransfer(int[] Path,int[] Charges,int VerifyAt,int? Balance,int Reserve)
{
    internal int Fee=>3*Charges.Length;
    internal bool Funded=>Balance is int n&&n>=Reserve+Fee;
    internal string Codes(Board b)=>string.Join("  ›  ",Path.Select(i=>GardenData.Pos(b.nodes[i])));
    internal string Caption=>$"纵移 {Charges.Length} 次   ·   预算 {Fee} 票";
    internal string Budget(){
        if(Balance is not int n)return $"先核票券。含预留 {Reserve}，需 {Fee+Reserve} 票。";
        if(n<Fee)return $"现有 {n}，仅纵移就差 {Fee-n} 票。"+(Reserve>0?$"保留 {Reserve} 票还差 {Fee+Reserve-n}。":"");
        if(n<Reserve+Fee)return $"走完余 {n-Fee}，会占预留 {Reserve+Fee-n} 票。";
        string sums=string.Join(" → ",Enumerable.Range(0,Charges.Length+1).Select(j=>n-j*3));
        return sums+" 票"+(Reserve>0?$"。留 {Reserve} 后可用 {n-Reserve-Fee}。":"。");
    }
    internal string Caution(Board b){
        string here=GardenData.Pos(b.nodes[Path[VerifyAt-1]]),there=GardenData.Pos(b.nodes[Path[VerifyAt]]);
        return $"抵达 {here} 后，再核 {there} 的 ×3 价签。每次移动都要重读。";
    }

    // Use only known endpoints and actual links. Forward arcs are directed.
    // For equal costs, prefer fewer unpriced transitions, then board order.
    // At most 3 columns of 7 nodes, no need to enumerate simple paths.
    internal static GardenTransfer? Quote(Run r,Board b,int target){
        if(r.Done||!b.Valid()||b.rewrite||b.floor>8||b.Garden!.Notice||
            r.Floor!=b.floor||r.Map?.Signature()!=b.Signature()||b.Here==null||
            target<0||target>=b.nodes.Count||b.nodes[target].type=="未知"||b.Here.col>b.nodes[target].col)return null;
        int start=b.nodes.IndexOf(b.Here);
        if(start==target)return null;
        bool Side(int a,int z)=>GardenPlan.Side(b,a,z);
        var settled=new HashSet<int>();
        var queue=new PriorityQueue<int[],(int Fee,int Wait,string Key)>(
            Comparer<(int Fee,int Wait,string Key)>.Create((l,h)=>
                l.Fee!=h.Fee?l.Fee.CompareTo(h.Fee):l.Wait!=h.Wait?l.Wait.CompareTo(h.Wait):string.CompareOrdinal(l.Key,h.Key)));
        queue.Enqueue(new[]{start},(0,0,""));
        while(queue.TryDequeue(out var steps,out var weight)){
            int at=steps[^1];
            if(!settled.Add(at))continue;
            if(at==target){
                if(weight.Wait==0)return null;
                int[] charges=Enumerable.Range(1,steps.Length-1).Where(j=>Side(steps[j-1],steps[j])).ToArray();
                int pending=charges.First(j=>j>1);
                return new(steps,charges,pending,GardenData.Ticket(r),Math.Clamp(r.Garden?.Reserve??0,0,999));
            }
            foreach(var edge in b.edges){
                bool across=Side(edge[0],edge[1]);
                if(across?!edge.Contains(at):edge[0]!=at)continue;
                int next=edge[0]+edge[1]-at;
                if(settled.Contains(next)||b.nodes[next].type=="未知"||b.nodes[next].col>b.nodes[target].col)continue;
                if(across&&at==start&&!GardenMap.Has(b.Garden.Paid,at,next))continue;
                queue.Enqueue(steps.Append(next).ToArray(),(weight.Fee+(across?3:0),weight.Wait+(across&&at!=start?1:0),
                    weight.Key+GardenData.Pos(b.nodes[next])));
            }
        }
        return null;
    }
}
