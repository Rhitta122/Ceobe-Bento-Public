using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Bento.Strategy;

public static partial class RoutePlanner
{
    private static Journey Unroll(Choice result)
    {
        var tip = result.N;
        var moves = new Move[tip.Length];
        for (Node? t=tip; t?.Step!=null; t=t.Prev) moves[t.Length-1]=t.Step;
        return new(result.End,moves,result.Score,tip.K.Targets,tip.K.Fog,tip.Fights);
    }

    private static int Rank(Stop stop, Expedition e) => stop switch {
        Stop.Depart or Stop.Fight or Stop.Carry => 5,
        Stop.Pursuit => e.Mode==Intent.Pursuit && !e.Rescue ? 6 : 1,
        Stop.Hint => 4,
        Stop.Scout => 3,
        _ => 0
    };

    private static bool Better(Choice a, Choice b, Expedition e, bool quick=false)
    {
        var p=a.N;var q=b.N;
        int tier=Rank(a.End,e)-Rank(b.End,e);
        if (tier!=0) return tier>0;
        int goals=Rewards.Objectives(e,p.K.Targets)-Rewards.Objectives(e,q.K.Targets);
        if(goals!=0)return goals>0;
        if(e.Reserve > 0 && p.K.Coins!=null && q.K.Coins!=null &&
          (p.K.Coins>=e.Reserve)!=(q.K.Coins>=e.Reserve))return p.K.Coins>=e.Reserve;
        if ((p.K.Fog==0)!=(q.K.Fog==0)) return p.K.Fog==0;
        if (quick || e.Mode==Intent.Rush)
        {
            if (p.Length!=q.Length)return p.Length<q.Length;
            if (p.K.AP!=q.K.AP)return p.K.AP>q.K.AP;
        }
        if (e.Mode==Intent.Preserve && p.Fights!=q.Fights)return p.Fights<q.Fights;
        if (a.Score!=b.Score)return a.Score>b.Score;
        if (p.K.Fog!=q.K.Fog)return p.K.Fog<q.K.Fog;
        if (p.Length!=q.Length)return p.Length<q.Length;
        if (p.K.AP!=q.K.AP)return p.K.AP>q.K.AP;
        return p.Fights<q.Fights;
    }

    private static int Estimate(Graph g,Node n)
    {
        var k=n.K;int dist=g.Distance[k.At];
        bool hasBridge=(k.Charges & g.Bridges)!=0;
        int shortfall=k.Charges==0 ? Math.Clamp(dist-k.AP,0,8) : 0;
        int target=Rewards.Objectives(g.E,k.Targets);
        return n.Value + target*50 - 15*shortfall - 2*Math.Min(hasBridge?2:9,dist)
            + Math.Min(k.AP,9)*3 - Math.Min(k.Fog,5)*4;
    }

    private static List<Node> Beam(Graph g, Dictionary<Key,Node> input, int width, SearchLimit limits)
    {
        if(width==0 || input.Count<=width)return input.Values.ToList();
        // Preserve a corridor to an exit as well as a set of higher-payoff detours.
        int keep = Math.Clamp(width/6,1,Math.Min(g.E.Cells.Length,width));
        var direct=input.Values.GroupBy(n=>n.K.At)
            .Select(z=>z.OrderByDescending(n=>Rewards.Objectives(g.E,n.K.Targets))
                .ThenBy(n=>n.K.Fog).ThenByDescending(n=>n.K.AP).ThenByDescending(n=>n.Value).First())
            .OrderBy(n=>g.Distance[n.K.At]).ThenByDescending(n=>n.K.AP).Take(keep).ToList();
        var pinned=direct.Select(n=>n.K).ToHashSet();
        bool use=limits.UseRanker&&g.PlainWalk;
        var guide=limits.UseRanker && UseGuide(g.E) ? (g.Guide ??= new GearGuide(g)) : null;
        // Keep one affordable escape corridor even if reaching it scores poorly.
        // This is not proof of reachability; every hop still goes through Next.
        if(guide?.Corridor(input.Values) is Node escape && !pinned.Contains(escape.K))
        {
            if(direct.Count==width){pinned.Remove(direct[^1].K);direct.RemoveAt(direct.Count-1);}
            direct.Add(escape);pinned.Add(escape.K);
        }
        direct.AddRange(input.Values.Where(n=>!pinned.Contains(n.K)).OrderByDescending(n=>use?Learned(g,n):guide?.Score(n)??Estimate(g,n)).Take(width-direct.Count));
        return direct;
    }

    public static Advice Plan(Expedition board, SearchLimit? limits=null, CancellationToken cancel=default)
    {
        ArgumentNullException.ThrowIfNull(board);
        cancel.ThrowIfCancellationRequested();
        var e=board; var lim=limits??new();
        if(lim.Width<0 || lim.Trials<1 || lim.Horizon<1)throw new ArgumentOutOfRangeException(nameof(limits));
        Advice Halt(Stop s,string msg) => new(new(s,Array.Empty<Move>(),0,0,0,0),null,false,0,msg);
        string problem=Validate(e);
        if(problem!="")return Halt(Stop.BadMap,problem);
        if(e.Overloaded)return Halt(Stop.Overload,"capacity");
        if(e.Life==0)return Halt(Stop.Unknown,"life");
        if(e.Cells[e.Here].Type.IsExit())return Halt(Stop.AlreadyThere,"current");
        if(e.Energy==null)return Halt(Stop.Unknown,"energy");
        if(e.Energy==0)return Halt(Stop.Pursuit,"no-energy");
        var g=new Graph(e);
        var layer=new List<Node>{new(g.Start,0,0,0,null,null)};
        var options=new Dictionary<(int,int),Choice>();
        int trials=0;
        bool limited=false,full=false;
        Choice? best=null,quickest=null;
        void Register(Node n,Stop end)
        {
            var k=n.K;var step=n.Step!;
            int total=n.Value + Rewards.Exit(e,step.Kind,k.AP,k.Hope,k.Coins,(k.Charges & g.Bridges)!=0);
            var a=new Choice(n,end,total);
            if(best==null || Better(a,best.Value,e))best=a;
            if(quickest==null || Better(a,quickest.Value,e,true))quickest=a;
            var first=n;while(first.Length>1)first=first.Prev!;
            var tag=(first.Step!.To,first.Step.Land);
            if(!options.TryGetValue(tag,out var old) || Better(a,old,e))options[tag]=a;
        }
        for(int depth=0;layer.Count>0;depth++)
        {
            if(depth>=lim.Horizon){limited=true;break;}
            var next=new Dictionary<Key,Node>();
            foreach(var n in layer)
            {
                cancel.ThrowIfCancellationRequested();
                int at=n.K.At;
                void Visit(int j,int dest,int slot,Gear part)
                {
                    if(full)return;
                    var a=Next(g,n,j,dest,slot,part);
                    if(a==null)return;
                    if(++trials>=lim.Trials)full=limited=true;
                    var stop=a.Step!.Kind switch {
                        Place.Exit=>Stop.Depart, Place.Shortcut=>Stop.Carry, Place.Guardian=>Stop.Fight,
                        Place.UnconfirmedExit when a.K.AP>0=>Stop.Hint,
                        _ when a.K.AP==0=>Stop.Pursuit,
                        _=>Stop.None
                    };
                    if(stop!=Stop.None){Register(a,stop);return;}
                    if(depth==0)Register(a,Stop.Scout);
                    if(e.Reroll)return;
                    if(!next.TryGetValue(a.K,out var old) ||
                        e.Mode==Intent.Preserve && a.Fights!=old.Fights && a.Fights<old.Fights ||
                        (e.Mode!=Intent.Preserve || a.Fights==old.Fights) &&
                        (a.Value>old.Value || a.Value==old.Value && a.Fights<old.Fights))
                        next[a.K]=a;
                }
                void Add(int j,int slot,Gear via)
                {
                    Visit(j,j,slot,via);
                    if(g.Twin(j) is int dest && dest!=at) Visit(j,dest,slot,via);
                }
                foreach(int j in g.Roads[at])Add(j,-1,Gear.Walk);
                if (g.Twin(at) is int far) Visit(at,far,-1,Gear.Walk);
                ulong tested=0;
                foreach(int slot in g.Active)
                {
                    if(full)break;
                    int left=(int)(n.K.Charges>>(slot*2)&3);
                    if(left==0) continue;
                    var via=e.Parts[slot].Type;
                    ulong flag=1UL<<(3*((int)via-1)+left-1);
                    if((tested&flag)!=0)continue;
                    tested|=flag;
                    foreach(int j in g.Ordered)
                    {
                        if(full)break;
                        if(j!=at)Add(j,slot,via);
                    }
                }
                if(full)break;
            }
            if(full)break;
            if(lim.Width>0 && next.Count>lim.Width)limited=true;
            layer=Beam(g,next,lim.Width,lim);
        }
        if(best==null)return new(new(Stop.None,Array.Empty<Move>(),0,0,0,0),null,limited,trials,"disconnected");
        // Compare completed exits even on a tiny board where the beam never fired.
        // Keep the exact end kind, objectives, crossing reserve and confirmed ledger.
        var incumbent=best.Value;
        var finalists=new List<Choice>{incumbent};
        foreach(var v in options.Values)if(!ReferenceEquals(v.N,incumbent.N))finalists.Add(v);
        RouteEconomy.Rank(6,finalists,e.Reroll||e.Rescue||e.Mode is Intent.Rush or Intent.Pursuit
            ||incumbent.End is not (Stop.Depart or Stop.Carry or Stop.Fight),v=>{
            var k=v.N.K;var prior=incumbent.N.K;
            if(v.End!=incumbent.End||k.Targets!=prior.Targets||k.Fog!=0||k.Life<prior.Life||
                k.Shield<prior.Shield||k.Coins<prior.Coins||k.Hope<prior.Hope||k.AP<prior.AP||
                e.NeedCrossing&&(k.Charges&g.Bridges)==0&&(prior.Charges&g.Bridges)!=0)return null;
            var path=Unroll(v).Steps;
            var seq=new RouteEconomy.Sequence();
            foreach(var m in path){
                if(e.Reserve>0&&!(m.Coins>=e.Reserve))return null;
                var p=m.Kind;
                bool supply=m.First&&(p is Place.Rest or Place.Wish ||
                    p==Place.Merchant&&m.Coins-e.Reserve>=6&&e.MissingShopSlots==0);
                seq.Visit(p.IsBattle(),p is Place.Elite or Place.Guardian or Place.Stronghold or Place.Duel,
                    supply,m.First&&p==Place.Dispatch);
            }
            return seq.Finish(path[0].To,v.Score,1,e.Risk>=2||e.Mode==Intent.Preserve||
                e.Life+(e.Shield??0)<=3,k.AP==0&&e.Hope<Math.Max(e.SaveHope,3),"转化前行动力");
        });
        best=finalists[0];
        if(DecisionReview.On(6,DecisionReview.Task.Route)){
            var original=best.Value;
            if(!Unroll(original).ReachesExit||e.Reroll||e.Mode==Intent.Rush||e.Rescue)
                DecisionReview.Skip(6,DecisionReview.Task.Route,"exit-or-intent-protected");
            else{
                // The beam still determines reachability. Only compare checked exits grouped
                // by actual first move. Preserve selected objectives and confirmed reserves.
                var available=new List<Choice>{original};
                available.AddRange(options.Values.Where(v=>!ReferenceEquals(v.N,original.N)));
                DecisionReview.Path(6,available,v=>Rank(v.End,e)==Rank(original.End,e)&&
                    v.N.K.Fog==0&&(v.N.K.Targets&original.N.K.Targets)==original.N.K.Targets&&
                    (e.Reserve<=0||v.N.K.Coins>=e.Reserve)&&
                    (e.Mode!=Intent.Preserve||v.N.Fights<=original.N.Fights),v=>{
                        var path=Unroll(v);
                        return new(string.Join("/",path.Steps.Select(m=>$"{m.To}:{m.Land}:{m.Slot}")),
                            "walk",path.Steps.Sum(m=>m.Price),v.Score,v.N.K.Coins,
                            Risk:v.N.Fights,Energy:v.N.K.AP,Detail:string.Join("/",path.Steps.Select(m=>m.Kind)));
                    },e.Mode.ToString(),e.Floor,limited);
                best=available[0];
            }
        }
        var primary=Unroll(best.Value);
        Journey? backup=null;
        if(quickest!=null && Rank(quickest.Value.End,e)==Rank(best.Value.End,e) && quickest.Value.N!=best.Value.N)
            backup=Unroll(quickest.Value);
        if(backup==null)
        {
            Choice? other=null;
            foreach(var option in options.Values)
                if(Rank(option.End,e)==Rank(best.Value.End,e) && option.N!=best.Value.N &&
                    (other==null || Better(option,other.Value,e)))other=option;
            if(other!=null)backup=Unroll(other.Value);
        }
        return new(primary,backup,limited,trials,e.Reroll?"changing":primary.ReachesExit?"ok":"partial");
    }
}
