using I=Tide.IceIntel;
namespace Tide;

// Relative preview time only. No wall-clock alignment with an active client, even when the user
// chooses x1. Discontinuous movements get a short visual transition, not a simulated walk.
internal sealed class IceMotion {
    internal record Leg(int op,double begin,double end,int[] from,int[] to,bool hidden,bool jump,bool dwell,bool scripted,Point Origin,Point Target){
        internal Point PointAt(double t){
            double w=jump||end<=begin?1:Math.Clamp((t-begin)/(end-begin),0,1);
            return Origin+(Target-Origin)*w;
        }
    }
    internal record Stop(int op,int[] tile,double seconds,bool absolute,int visit,bool hidden,Point Center){
        public string Cell=>I.Cell(tile);
        public string Label=>(hidden?"消失中":Cell)+" "+(absolute?"段至 ":"")+Ice(seconds)+"s";
        static string Ice(double x)=>x.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture);
    }
    // Keep tile identity for pathfinding and visits. Fixed sub-tile displacements
    // use x right, y up. Never sample the unknown random spawn range.
    internal static Point Place(int[] at,double[]? offset=null)=>offset is {Length:2}?
        new(at[1]+offset[0],at[0]+offset[1]):new(at[1],at[0]);
    internal Point SpawnPoint=>Place(Route.start,Route.offset);
    internal static string Displacement(Point center,int[] tile){
        var delta=center-Place(tile);
        string x=Math.Abs(delta.X)<.0001?"":(delta.X>0?"右":"左")+Math.Abs(delta.X).ToString("0.###");
        string y=Math.Abs(delta.Y)<.0001?"":(delta.Y>0?"上":"下")+Math.Abs(delta.Y).ToString("0.###");
        return x==""&&y==""?"":"  ·  格内"+x+y;
    }
    // Both local layouts place the immobile origin at F7, one row below
    // the centre of the 2.95-square hit box. Match both IDs to prevent borrowing
    // the shape in other modes. Covered cells are a geometry check, not damage.
    public bool Giant{get;}
    public int Reduction{get;}
    public bool InBody(int[] cell)=>Giant&&cell.Length==2&&Math.Abs(cell[0]-6)<=1&&Math.Abs(cell[1]-6)<=1;
    public string BodyHint=>!Giant?"":$"金框 F6–H8 为受击区，F7 是配置原点。生命低于一半后物法减伤 {Reduction}%，并多打一列。"+
        (Reduction==70?"本关改为周期性暴风雪，留意全场寒冷。":"自然涌动可晕眩干员。错列部署，留人守两边。");
    public readonly I.Foe Foe;
    public readonly I.Spawn Spawn;
    public readonly I.Route Route;
    public readonly List<Leg> Legs=new();
    public readonly List<Stop> Stops=new();
    public double Length=>Legs.Count==0?0:Legs[^1].end;
    public double Time{get;private set;}
    public int Order{get;private set;}=-1;
    public bool Playing{get;private set;}
    public int Speed{get;set;}=1;
    public bool End=>Length>0&&Time>=Length;
    public bool Estimated{get;private set;}
    public bool AllowPath=>!Foe.Immobile&&!Foe.Blink&&Route.motion!="FLY"&&!Foe.Air&&Route.walk is {Length:>1}&&Route.Transfers==0;
    public bool UseSections=>!Foe.Immobile&&!Foe.Blink&&!HasAir&&Route.sections is {Length:>0};
    public bool HasAir=>Foe.Air||Route.motion=="FLY";
    public IceMotion(I.StageData z,I.Foe p,I.Spawn s){
        Foe=p;Spawn=s;Route=z.Terrain.Path(s);
        Giant=Foe.Immobile&&!s.Extra&&s.route==1&&Route.start.SequenceEqual(new[]{5,6})&&
            (z.id,z.layout,Foe.id) is (I.Will,"level_rogue3_b-4","enemy_2054_smdeer") or
            (I.Statue,"level_rogue3_b-4-b","enemy_2054_smdeer_b");
        Reduction=Giant?(z.id==I.Statue?70:60):0;
        var pos=Route.start;Point center=SpawnPoint;bool hidden=false;int walk=0;
        var seen=new Dictionary<string,int>();
        double seconds=0;
        void Append(int op,int[] target,double duration,bool jump=false,bool dwell=false,bool scripted=false,Point? next=null){
            var leg=new Leg(op,seconds,seconds+Math.Max(duration,0.0001),pos,target,hidden,jump,dwell,scripted,center,next??center);
            Legs.Add(leg);seconds=leg.end;pos=target;center=leg.Target;
        }
        void Travel(int op,int[] destination,double[]? offset=null){
            void Part(int[] target,bool direct=true){
                var point=Place(target,target.SequenceEqual(destination)?offset:null);
                if(Foe.Blink||Foe.Immobile||Foe.local.speed<=0||(!direct&&!HasAir)){
                    Append(op,target,.4,true,next:point);Estimated=true;return;
                }
                double d=(point-center).Length;
                // Every layout in this data version carries moveMultiplier 0.5. Combat/steering are omitted.
                Append(op,target,d<.000001?.05:d/(.5*Foe.local.speed),next:point);
            }
            if(UseSections&&!hidden&&Route.sections!.FirstOrDefault(s=>s.op==op)?.points is {Length:>0} segment&&
                segment[0].SequenceEqual(pos)&&segment[^1].SequenceEqual(destination)){
                if(segment.Length==1){Part(destination);return;}
                for(int j=1;j<segment.Length;j++)Part(segment[j]);
                return;
            }
            if(AllowPath){
                var cells=Route.walk!;
                int last=Array.FindIndex(cells,walk,q=>q.SequenceEqual(destination));
                if(last>walk){while(walk<last)Part(cells[++walk]);return;}
                if(last==walk){Part(destination);return;}
            }
            Part(destination,false);
        }
        for(int i=0;i<Route.Steps.Length;i++){
            I.Order op=Route.Steps[i];
            if(op.cmd.StartsWith("WAIT")){
                double sec=op.time??0;
                bool abs=op.cmd=="WAIT_CURRENT_FRAGMENT_TIME";
                int visit=seen.GetValueOrDefault(I.Cell(pos))+1;seen[I.Cell(pos)]=visit;
                Stops.Add(new(i,pos,sec,abs,visit,hidden,center));
                double d=abs?Math.Max(0,sec-Spawn.delay-Spawn.Lag-seconds):sec;
                if(abs||hidden)Estimated=true;
                Append(i,pos,d,false,true,abs);continue;
            }
            if(op.cmd=="DISAPPEAR"){hidden=true;Append(i,pos,.15,true);Estimated=true;continue;}
            if(op.cmd=="APPEAR_AT_POS"){hidden=false;Append(i,op.at!,.15,true,next:Place(op.at!));Estimated=true;continue;}
            if(op.cmd=="MOVE")Travel(i,op.at!,op.random?null:op.offset);
        }
        if(!Foe.Blink&&!Foe.Immobile&&!hidden&&!pos.SequenceEqual(Route.end))Travel(Route.Steps.Length,Route.end);
    }
    public Leg? At(double t)=>Legs.FirstOrDefault(q=>q.end>t)??Legs.LastOrDefault();
    public Point? View(double time){
        if(time<0||time>Length||At(time) is not Leg q||q.hidden)return null;
        return q.PointAt(time);
    }
    // Seek and LocateTravel keep the clock just inside the selected leg, so
    // At(Time) still names it. Distance checks must use the exact endpoint
    // (including fixed offsets) when paused there, even on a diagonal step.
    public Point? Position{
        get{
            if(Order<0)return SpawnPoint;
            if(!Playing&&At(Time) is {} leg&&!leg.hidden&&!leg.dwell&&leg.op==Order&&Math.Abs(leg.end-Time-.00001)<1e-8)
                return leg.Target;
            return View(Time);
        }
    }
    public void Play(){
        if(Length<=0)return;
        if(End)Seek(-1);
        Playing=true;
    }
    public void Pause()=>Playing=false;
    public void Seek(int op){
        Pause();Order=Math.Clamp(op,-1,Route.Steps.Length);
        if(op==Route.Steps.Length&&op>=0&&Length>0){Scrub(1);return;}
        var item=Legs.FirstOrDefault(q=>q.op==Order);
        if(item==null){Time=0;Order=-1;return;}
        Time=item.dwell?item.begin:Math.Max(item.begin,Legs.Last(q=>q.op==Order).end-.00001);
    }
    public void Scrub(double fraction){
        if(!double.IsFinite(fraction))return;
        Pause();
        if(fraction<=0||Length<=0){Time=0;Order=-1;return;}
        Time=Length*Math.Min(1,fraction);Order=At(Time)?.op??-1;
    }
    public void Tick(double dt){
        if(!Playing||dt<=0||!double.IsFinite(dt))return;
        Time=Math.Min(Length,Time+dt*Math.Clamp(Speed,1,32));Order=At(Time)?.op??-1;
        if(End)Pause();
    }
    // Manual alignment prefers a visible dwell, not the movement into the same tile.
    // Repeated clicks deliberately cycle through every occurrence (including back-to-back visits).
    // Only contiguous, visible unit steps supported by local ground pathfinding.
    // Never infer intervening cells across a transfer, a blink or a straight-line fallback.
    public bool Footstep(Leg leg)=>!HasAir&&!Foe.Immobile&&!Foe.Blink&&!leg.hidden&&!leg.jump&&!leg.dwell&&
        (AllowPath||UseSections)&&Math.Max(Math.Abs(leg.from[0]-leg.to[0]),Math.Abs(leg.from[1]-leg.to[1]))==1;
    public Leg[] Passage(HashSet<(int r,int c)> area){
        if(End||area.Count==0||HasAir||Foe.Immobile||Foe.Blink||Order>=0&&At(Time)?.hidden==true)return Array.Empty<Leg>();
        var hits=new List<Leg>();
        foreach(var leg in Legs){
            if(leg.end<=Time)continue;
            if(Footstep(leg)&&area.Contains((leg.to[0],leg.to[1])))hits.Add(leg);
            else if(hits.Count>0)break;
        }
        return hits.ToArray();
    }
    public bool LocateTravel(int[] cell){
        if(cell.Length!=2)return false;
        var points=Legs.Where(q=>Footstep(q)&&q.to.SequenceEqual(cell)).ToArray();
        if(points.Length==0)return false;
        var dest=points.FirstOrDefault(p=>p.end>Time+.00002)??points[0];
        Pause();Time=dest.end-.00001;Order=dest.op;
        return true;
    }
    public int? Locate(int[] cell){
        if(cell.Length!=2)return null;
        var ops=Stops.Where(x=>!x.hidden&&x.tile.SequenceEqual(cell)).Select(x=>x.op).ToArray();
        if(ops.Length==0)ops=Route.Steps.Select((v,i)=>(v,i)).Where(a=>a.v.at?.SequenceEqual(cell)==true).Select(a=>a.i).ToArray();
        if(ops.Length==0&&Route.start.SequenceEqual(cell))return -1;
        if(ops.Length==0&&!Foe.Immobile&&!Foe.Blink&&Route.end.SequenceEqual(cell))return Route.Steps.Length;
        if(ops.Length==0)return null;
        int next=Array.FindIndex(ops,x=>x>Order);
        return next<0?ops[0]:ops[next];
    }
    public int NextStop(int dir=1){
        if(Stops.Count==0)return -1;
        return dir<0?(Stops.LastOrDefault(x=>x.op<Order)??Stops[^1]).op:(Stops.FirstOrDefault(x=>x.op>Order)??Stops[0]).op;
    }
    public Stop[] Ahead(int limit=3)=>Stops.Where(x=>x.op>=Order).Take(limit).ToArray();
    public int StopNumber=>Stops.FindIndex(x=>x.op==Order)+1;
    public string Marker=>Foe.Immobile?"驻":End?"终":Order<0?"起":StopNumber>0?StopNumber.ToString():Stops.Count>0?(Foe.Blink?"闪":"移"):Order>=Route.Steps.Length?"行":(Order+1).ToString();
    public string Summary{
        get{
            if(Giant)return "F7  自缚  ·  受击区 F6–H8";
            if(Foe.Immobile)return "自缚 · 长等待不能用作击倒期限";
            if(End)return "已到预览末尾";
            if(Order<0)return "入口  "+I.Cell(Route.start)+Displacement(SpawnPoint,Route.start);
            if(At(Time) is {} walk&&Footstep(walk)&&Time>=walk.end-.00002)
                return "途经 "+I.Cell(walk.to)+"  ·  预览路径，非停留"+Displacement(walk.Target,walk.to);
            if(Order>=Route.Steps.Length)return "前往目标  "+I.Cell(Route.end);
            var q=Route.Steps[Order];
            var stop=Stops.FirstOrDefault(x=>x.op==Order);
            if(stop?.hidden==true)return "消失中  ·  配置等待 "+stop.seconds.ToString("0.###")+" 秒";
            if(stop!=null)return stop.Cell+"  第 "+stop.visit+" 次  ·  "+(stop.absolute?"等至片段 ":"配置停留 ")+stop.seconds.ToString("0.###")+" 秒"+Displacement(stop.Center,stop.tile);
            return q.cmd=="MOVE"?(Foe.Blink?"闪现 ":"前往 ")+I.Cell(q.at!)+(q.random?"  ·  随机偏移":Displacement(Place(q.at!,q.offset),q.at!)):I.Describe(q);
        }
    }
    public static string[] Codes(I.StageData z,I.Foe p,I.Spawn s){
        var m=new IceMotion(z,p,s);
        if(!m.Stops.Any())return m.Route.Steps.Select((q,i)=>q.at==null?I.Describe(q):I.Cell(q.at)).ToArray();
        return m.Stops.Select(q=>q.Label).ToArray();
    }
}

