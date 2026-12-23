using System;
using System.Linq;

namespace Bento.Strategy;

public static partial class RoutePlanner
{
    // Calibrated on procedurally generated maps with known charges. The transition, ledger and terminal objective are independent.
    private static bool UseGuide(Expedition e) =>
        e.Mode==Intent.Balance && e.Floor is >=3 and <=5 && e.Energy is >=3 and <=8 &&
        e.Parts.Length is >=1 and <=3 && e.Cells.Length<=50 && e.Drain==0 &&
        e.Parts.All(p=>p.Type is Gear.Wheels or Gear.Engine or Gear.Prosthesis or Gear.Seat or Gear.Suit or
            Gear.Jet or Gear.Tendril or Gear.Horn or Gear.Spring) && e.Parts.Sum(p=>p.Left)<=4 &&
        !e.LastFree && !e.Breaks && !e.NeedCrossing && !e.Rescue && !e.Reroll &&
        e.Roads.All(a=>a.BothWays) && e.Cells.Any(c=>c.Type.IsExit());

    private sealed class GearGuide
    {
        private readonly Graph map;
        private readonly int[][] distance;
        private readonly int[] utility;
        private readonly (int goal, int[][] costs)[] objectives;
        private readonly int[][][] reach;
        public GearGuide(Graph g)
        {
            map=g;
            var e=g.E; var cells=e.Cells;
            utility=cells.Select(c=>c.Done || c.Occupied || c.Type.IsUncertain() ? 0 :
                Math.Clamp(Rewards.Value(e,c.Type,Gear.Walk,true,e.Coins,e.Hope,e.Life,e.Shield,false)+c.Bonus,0,20)
                +(c.Type==Place.Scout ? 5 : e.Civilization && c.Source ? 9 : 0)).ToArray();
            reach=e.Parts.Select(p=>cells.Select(c=>g.Ordered.Where(j=>
                Travel.CanJump(p.Type,c,cells[j],Actual(cells[j],!cells[j].Done))).ToArray()).ToArray()).ToArray();
            distance=new int[1<<(2*e.Parts.Length)][];
            distance[0]=g.Distance;
            int start=(int)g.Start.Charges;
            Compute(start,distance,0);
            // Long layouts may need a low-paying detour before an exit. Calculate
            // separate lower-cost itineraries through each active marked objective.
            int wanted=e.Priority;
            var goals=new System.Collections.Generic.List<(int,int[][])>();
            if(cells.Length>24)
                while(wanted!=0 && goals.Count<4)
                {
                    int bit=wanted&-wanted;
                    wanted^=bit;
                    if(!cells.Any(c=>(c.Target&bit)!=0 && !c.Occupied && (!c.Done || c.Type.CanRevisit() || c.Type.IsExit())))continue;
                    var costs=new int[distance.Length][];
                    Compute(start,costs,bit);
                    goals.Add((bit,costs));
                }
            objectives=goals.ToArray();
        }
        // Directed costs of jumping with a charge, then walking on actual, bidirectional roads.
        // Ignores refunds, tolls and combat. Only used for the order of pruning.
        private int[] Compute(int mask,int[][] costs,int goal)
        {
            if(costs[mask]!=null)return costs[mask];
            var best=(int[])map.Distance.Clone();
            var cells=map.E.Cells;
            if(goal!=0)
                for(int i=0;i<best.Length;i++)
                {
                    var c=cells[i];
                    bool ok=(c.Target&goal)!=0 && !c.Occupied && (!c.Done || c.Type.CanRevisit() || c.Type.IsExit());
                    best[i]=ok?distance[mask][i]:1000;
                }
            foreach(int slot in map.Active)
            {
                int left=mask>>(2*slot)&3;
                if(left==0)continue;
                int[] later=Compute(mask-(1<<(2*slot)),costs,goal);
                int cost=Travel.Price(map.E.Parts[slot].Type,left,false);
                for(int i=0;i<best.Length;i++) if(!cells[i].Type.IsExit())
                    foreach(int j in reach[slot][i])
                    {
                        int rest=map.Twin(j) is int far && far!=i ? Math.Min(later[j],later[far]) : later[j];
                        best[i]=Math.Min(best[i],cost+rest);
                    }
            }
            bool changed;
            do
            {
                changed=false;
                for(int i=0;i<best.Length;i++) if(!cells[i].Type.IsExit())
                    foreach(int j in map.Roads[i])
                        {
                        int rest=map.Twin(j) is int far && far!=i ? Math.Min(best[j],best[far]) : best[j];
                        if(rest+1<best[i]){best[i]=rest+1;changed=true;}
                    }
            }while(changed);
            return costs[mask]=best;
        }

        private int Progress(Key k)
        {
            if(objectives.Length==0)return 0;
            int credit=0;
            foreach(var (bit,costs) in objectives)
            {
                int need=costs[(int)k.Charges][k.At];
                // A stage label never sets a bit. Only Next records an actual visit.
                credit+=(k.Targets&bit)!=0 ? 52 : need<=k.AP ? 48 : need==k.AP+1 ? 16 : 0;
            }
            return credit-(k.Fog>0?22:0);
        }

        public Node? Corridor(System.Collections.Generic.IEnumerable<Node> nodes)
        {
            Node? result=null;int best=1000;int score=int.MinValue;
            foreach(var n in nodes)
            {
                var k=n.K;
                int d=distance[(int)k.Charges][k.At];
                if(d>k.AP || d>best)continue;
                int reward=Rewards.Objectives(map.E,k.Targets)*400 - Math.Min(k.Fog,2)*80 + k.AP*4 + n.Value;
                if(d<best || reward>score){result=n;best=d;score=reward;}
            }
            return result;
        }

        public double Score(Node n)
        {
            var k=n.K;var e=map.E;var w=Coefficients;
            int d=Math.Min(10,distance[(int)k.Charges][k.At]);
            int spare=Math.Max(0,k.AP-d);
            int one=0,total=0,access=0,free=0,stock=0,near=0;
            foreach(int j in map.Roads[k.At])
            {
                if(k.Seen.Has(j))continue;
                one=Math.Max(one,utility[j]);total+=utility[j];
                if((e.Cells[j].Target&e.Priority&~k.Targets)!=0)near=1;
            }
            foreach(int slot in map.Active)
            {
                int left=(int)(k.Charges>>(2*slot)&3);
                if(left==0)continue;
                stock+=left;
                if(Travel.Price(e.Parts[slot].Type,left,false)==0)free++;
                foreach(int j in reach[slot][k.At])
                    if(!k.Seen.Has(j))access=Math.Max(access,utility[j]);
            }
            return n.Value + Progress(k) + w[0]*k.AP + w[1]*spare - w[2]*Math.Max(d-k.AP,0)
                + w[3]*free + w[4]*stock + w[5]*one + w[6]*total + w[7]*access
                + w[8]*Rewards.Objectives(e,k.Targets) + w[9]*near - w[10]*Math.Min(k.Fog,2)
                + (e.Reserve>0 && k.Coins>=e.Reserve ? w[11] : 0);
        }
    }
    private static readonly double[] Coefficients = { 4.72, 1.44, 10.95, 3.45, 3.04, 0.12, 0.13, 0.19, 8.69, 4.25, 5.1, 12.92 };
}
