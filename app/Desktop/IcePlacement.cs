using I=Tide.IceIntel;
namespace Tide;

// Invert the operator's rotated footprint at one explicitly selected point.
// This is a geometry comparison, never a damage, targeting or survival estimate.
internal static class IcePlacement {
    internal record Slot(int[] Tile,int Face,double Distance,bool? Inside,int Inbound,int Ahead,int Later){
        public string Id=>I.Cell(Tile);
        public string Describe(int[] goal,int rank,int size){
            string ring=Inside==null?"":Inside==true?" · 圈内":" · 圈外";
            string more=Inbound+Ahead>0?$"。相连路段另覆盖来路 {Inbound} 格、去路 {Ahead} 格":"";
            if(Later>0)more+="。还覆盖后续 "+Later+" 次停留";
            return $"本格 {I.Cell(goal)}   /   站位 {rank}/{size}   {Id} {IceReach.Faces[Face]}。格心距 {Distance:0.##} 格"+ring+more+"。";
        }
    }
    internal static string Blocked(IceReach.Study s){
        if(s.Motion.Playing)return "请先暂停预览。";
        if(s.Motion.End)return "已到路线末尾。";
        if(s.Unit==null)return "先选择本局干员。";
        if(s.Motion.Giant)return "九格受击区请用「试找位置」。";
        if(s.TargetLimitation!="")return s.TargetLimitation;
        if(s.Action?.note.StartsWith("位移")==true||s.Unit.name=="麒麟R夜刀"&&s.Action?.slot==3)return "位移技能先核对实际落点。";
        if(s.Motion.Foe.Blink&&(s.SentinelPhase==1||s.Attacking))return "等克雷松结束重生或攻击，重新停稳后再定位。";
        if(s.SelectedCell==null)return s.Motion.Foe.Blink?"定位实际停留，闪现经过的格子不参与。":"请定位可见格心，格间或偏移位置不试算。";
        return "";
    }
    // The nearest previous and next grid centres before a wait, transfer, jump
    // or invisible leg. Do not estimate time or attacks from the count of tiles.
    static List<int[]> Neighbors(IceMotion m,int[] goal,bool behind){
        var path=new List<int[]>();var current=goal;
        if(m.Order<0&&behind)return path;
        var legs=behind?m.Legs.AsEnumerable().Reverse():m.Legs.AsEnumerable();
        foreach(var p in legs){
            if(behind?p.end>m.Time+.00002:p.begin<m.Time-.00002)continue;
            if(!m.Footstep(p))break;
            int[] start=behind?p.to:p.from,stop=behind?p.from:p.to;
            if(!start.SequenceEqual(current)||p.Origin!=IceMotion.Place(p.from)||p.Target!=IceMotion.Place(p.to))break;
            if(p.op<m.Route.Steps.Length&&m.Route.Steps[p.op] is {random:true} or {distance:>0})break;
            if(behind&&p.begin==0&&m.Route.spread.Any(v=>v!=0))break;
            path.Add(stop);current=stop;
        }
        return path;
    }
    internal static bool Compare(IceThreat.Field? effect)=>effect?.Kind is IceThreat.Mode.Shot or IceThreat.Mode.Slow or
        IceThreat.Mode.Cold or IceThreat.Mode.Death or IceThreat.Mode.Aura or IceThreat.Mode.IceBomb or
        IceThreat.Mode.Shell or IceThreat.Mode.Bomb or IceThreat.Mode.Chain;
    internal static Slot[] At(IceReach.Study s,IceThreat.Field? field){
        if(Blocked(s)!=""||s.SelectedCell is not {} goal)return Array.Empty<Slot>();
        var motion=s.Motion;
        var prior=Neighbors(motion,goal,true);var next=Neighbors(motion,goal,false);
        bool Anchored(IceMotion.Stop w){
            if(w.op<=motion.Order||w.hidden||w.absolute||w.Center!=IceMotion.Place(w.tile))return false;
            var prev=motion.Route.Steps.Take(w.op).LastOrDefault(o=>o.at!=null);
            return prev!=null?!prev.random&&!(prev.distance>0):motion.Route.spread.All(v=>v==0);
        }
        var visits=motion.Stops.Where(Anchored).Take(2).ToArray();
        var options=new List<Slot>();
        for(int face=0;face<4;face++){
            var hint=s.Coverage(new[]{0,0},face);
            foreach(var relative in hint){
                int[] tile={goal[0]-relative.r,goal[1]-relative.c};
                if(!s.CanPlace(tile))continue;
                bool Contains(int[] pt)=>hint.Contains((pt[0]-tile[0],pt[1]-tile[1]));
                double d=Math.Sqrt(relative.r*relative.r+relative.c*relative.c);
                bool? within=Compare(field)?d<=field!.Range+1e-8:null;
                options.Add(new(tile,face,d,within,prior.TakeWhile(Contains).Count(),
                    next.TakeWhile(Contains).Count(),visits.Count(q=>Contains(q.tile))));
            }
        }
        // Exactly one orientation per cell. Prefer avoiding the displayed direct
        // effect, then earlier contact along the continuous part of the route.
        return options.OrderBy(q=>q.Inside==true).ThenByDescending(q=>q.Inbound)
            .ThenByDescending(q=>q.Later).ThenByDescending(q=>q.Ahead).ThenByDescending(q=>q.Distance)
            .ThenBy(q=>q.Tile[0]).ThenBy(q=>q.Tile[1]).ThenBy(q=>q.Face).DistinctBy(q=>q.Id).ToArray();
    }
}
