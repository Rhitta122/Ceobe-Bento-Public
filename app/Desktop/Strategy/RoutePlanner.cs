using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Bento.Strategy;

public sealed record SearchLimit(int Width = 180, int Trials = 80000, int Horizon = 26, bool UseRanker=true);

/// <summary>A bounded, deterministic search. All successor states are derived from the input snapshot.</summary>
public static partial class RoutePlanner
{
    private readonly record struct Visits(ulong A, ulong B, ushort C)
    {
        public bool Has(int n) => n < 64 ? (A & (1UL << n)) != 0 :
            n < 128 ? (B & (1UL << (n-64))) != 0 : (C & (1 << (n-128))) != 0;
        public Visits Add(int n) => n < 64 ? this with { A = A | (1UL << n) } :
            n < 128 ? this with { B = B | (1UL << (n-64)) } :
            this with { C = (ushort)(C | (1 << (n-128))) };
    }

    private readonly record struct Key(int At, int AP, ulong Charges, Visits Seen, int? Coins, int? Hope, int? Life,
        int? Shield, int Targets, bool SourceClear, int Fog);
    private sealed record Node(Key K, int Value, int Fights, int Length, Node? Prev, Move? Step);
    private readonly record struct Choice(Node N, Stop End, int Score);
    private sealed class Graph
    {
        public readonly Expedition E;
        public readonly int[][] Roads;
        public readonly int[] Doors;
        public readonly int[] Distance;
        public readonly ulong Bridges;
        public readonly Key Start;
        public readonly int[] Ordered;
        public readonly int[] Active;
        public GearGuide? Guide;
        public readonly bool PlainWalk;
        public Graph(Expedition e)
        {
            E = e;
            var cells = e.Cells;
            int size = cells.Length;
            var forward = Enumerable.Range(0,size).Select(_ => new HashSet<int>()).ToArray();
            foreach (var road in e.Roads)
            {
                forward[road.From].Add(road.To);
                if (road.BothWays) forward[road.To].Add(road.From);
            }
            Doors = Enumerable.Range(0,size).Where(i => cells[i].Type == Place.Tunnel && !cells[i].Occupied).ToArray();
            if (e.Floor is 1 or 2 or 6 || cells.Count(c => c.Type == Place.Tunnel) != 2) Doors = Array.Empty<int>();
            var backwards = Enumerable.Range(0,size).Select(_ => new List<int>()).ToArray();
            for (int i=0; i<size; ++i)
                foreach (var j in forward[i])
                {
                    backwards[j].Add(i);
                    if (Twin(j) is int k) backwards[k].Add(i);
                }
            var frontier = new Queue<int>();
            Distance = Enumerable.Repeat(1000,size).ToArray();
            for(int i=0;i<size;i++)
                if(cells[i].Type.IsExit()) { Distance[i]=0; frontier.Enqueue(i); }
            while(frontier.Count>0)
            {
                int dst=frontier.Dequeue();
                foreach(var src in backwards[dst])
                    if(Distance[src]>Distance[dst]+1)
                    {
                        Distance[src]=Distance[dst]+1;
                        frontier.Enqueue(src);
                    }
            }
            Roads = forward.Select(v=>v.OrderBy(i=>Distance[i]).ThenBy(i=>i).ToArray()).ToArray();
            Ordered = Enumerable.Range(0,size).OrderBy(i=>Distance[i]).ThenBy(i=>i).ToArray();
            var visited = new Visits().Add(e.Here);
            for (int i=0;i<size;i++) if (cells[i].Done) visited=visited.Add(i);
            ulong charges = 0;
            for (int i=0;i<e.Parts.Length;i++)
            {
                var part = e.Parts[i];
                if (part.Type == Gear.Randomizer) continue;
                charges |= (ulong)part.Left << (2*i);
                if (Travel.CanCross(part.Type)) Bridges |= 3UL << (2*i);
            }
            Active = Enumerable.Range(0,e.Parts.Length).Where(i=>e.Parts[i].Type != Gear.Randomizer)
                .OrderBy(i=>e.Parts[i].Type).ThenBy(i=>e.Parts[i].Left).ThenBy(i=>i).ToArray();
            PlainWalk = e.Mode==Intent.Balance && e.Priority==0 && e.Charge==Toll.None &&
                e.Floor is >=1 and <=5 && e.Drain==0 && e.Reserve==0 && e.SaveHope==0 && !e.Rescue &&
                !e.Reroll && !e.BonusCoin && e.Parts.Length==0 && e.Roads.All(r=>r.BothWays) &&
                cells.All(c=>!c.Type.IsUncertain() && c.Type is not (Place.Tunnel or Place.Portal or Place.Destiny) &&
                    !c.Affected && !c.Source && !c.Occupied && c.Bonus==0);
            Start = new(e.Here,e.Energy!.Value,charges,visited,e.Coins,e.Hope,e.Life,e.Shield,0,
                cells.Any(x=>x.Source && x.Done),0);
        }
        public int? Twin(int i) => Doors.Length!=2 ? null : Doors[0]==i ? Doors[1] : Doors[1]==i ? Doors[0] : null;
    }

    private static string Validate(Expedition b)
    {
        if (b.Cells == null || b.Cells.Length is < 1 or > 140 || (uint)b.Here >= b.Cells.Length ||
            b.Roads == null || b.Roads.Length > 2048 || b.Parts == null || b.Parts.Length > 32) return "board";
        bool Point(int p) => (uint)p < b.Cells.Length;
        if (b.Cells.Any(c=> c == null || (int)c.Type < 0 || c.Type > Place.UnconfirmedExit ||
            c.Target < 0 || c.Bonus is < -100 or > 100 || c.Source && c.Type != Place.Elite ||
            c.Occupied && (c.Type.CanRevisit() || c.Type.IsExit() || c.Type==Place.Stronghold || c.Done))) return "cell";
        if (b.Cells.Count(c=>c.Source)>1 ||
            b.Cells.Select(c=>(c.Row,c.Column)).Distinct().Count()!=b.Cells.Length) return "coordinates";
        if (b.Roads.Any(r => r == null || !Point(r.From) || !Point(r.To) || r.From == r.To)) return "edge";
        if (b.Parts.Any(x=>x == null || x.Left < 1 || x.Left > Travel.Capacity(x.Type))) return "charges";
        if (b.Energy is <0 or >99 || b.Life is <0 or >999 || b.Shield is <0 or >999 ||
            b.Coins is <0 or >9999 || b.Hope is <0 or >999 || b.HopeCap is <0 or >999 || b.HopeCap < b.Hope ||
            b.Reserve is <0 or >9999 || b.SaveHope is <0 or >999 || b.Drain is <0 or >99 ||
            b.Risk is <0 or >3 || b.Stored is <0 or >99 || b.Priority < 0 || b.Floor is <0 or >6 ||
            b.Difficulty is <-1 or >99 || b.Mode is <Intent.Balance or >Intent.Pursuit ||
            b.Charge is < Toll.None or > Toll.Appraisal || b.PolicyExempt && !b.Civilization ||
            b.MissingShopSlots is <0 or >3) return "budget";
        return "";
    }

    private static Place Actual(Cell c, bool first)
    {
        // Occupation replaces the reward, even when a travel item can still
        // target the original icon. Resolve movement separately in CanJump.
        if (c.Occupied) return first ? Place.UnknownFight : Place.Clear;
        return first || c.Type.CanRevisit() || c.Type.IsExit() ||
            c.Type == Place.UnconfirmedExit ? c.Type : c.Type.IsUncertain() ? Place.Fog : Place.Clear;
    }

    private static Node? Next(Graph g, Node n, int to, int land, int slot, Gear gear)
    {
        var e=g.E; var k=n.K; var c=e.Cells[to]; var charges=k.Charges;
        bool first=!k.Seen.Has(to);
        var kind = Actual(c,first);
        if (slot>=0 && !Travel.CanJump(gear,e.Cells[k.At],c,kind)) return null;
        if (gear==Gear.Express) kind=Place.Merchant;
        int left = slot<0 ? 0 : (int)(charges>>(2*slot)&3);
        int price=Travel.Price(gear,left,e.LastFree);
        if (price>k.AP || k.AP<=0 || slot>=0 && left==0) return null;
        if (slot>=0) charges -= (ulong)(e.Breaks ? left : 1) << (2*slot);
        bool occupied = c.Occupied && first;
        // The first landing on a scout restores 1 even under occupation.
        // Actual still controls combat, goals and all other rewards. Charge
        // movement first, and never grant the refund to a return visit.
        int restore = (gear == Gear.Remote ? 3 : 0) + (first && c.Type==Place.Scout ? 1 : 0)
            + (first && !occupied && c.Source && e.Civilization ? 2 : 0);
        int ap = k.AP-price+restore;
        int? coins = Travel.Gain(k.Coins,-e.Drain), life=k.Life, shield=k.Shield;
        if(c.Affected && !k.SourceClear && !e.PolicyExempt)
        {
            switch(e.Charge)
            {
                case Toll.Coin: coins=Travel.Gain(coins,-2);break;
                case Toll.Shield: shield=Travel.Gain(shield,-1);break;
                case Toll.Life:
                    if(life is null or <=1)return null;
                    life--; break;
            }
        }
        int? hope = Travel.Gain(k.Hope,gear==Gear.Snow ? 2 : 0);
        if (gear==Gear.Tendril) coins=Travel.Gain(coins,4);
        if (first && !occupied && kind==Place.Trade && e.BonusCoin) coins=Travel.Gain(coins,5);
        int count = occupied || first && (kind.IsBattle() || kind==Place.UnknownFight) ? 1 : 0;
        bool fog=kind.IsUncertain() || occupied || first && kind==Place.Portal;
        int target = !occupied && gear != Gear.Express && (first || kind.CanRevisit() || kind.IsExit()) ?
            c.Target & e.Priority : 0;
        if (e.Rescue && kind == Place.Exit && coins is not >= 10) target = 0;
        int score = Rewards.Value(e,kind,gear,first,coins,k.Hope,life,shield,occupied)
            + (first && !occupied && gear!=Gear.Express ? c.Bonus : 0) - 1;
        // Relative opportunity only. Even the upgraded squad still sees fewer shop columns.
        if(first && c.Affected && !k.SourceClear && kind.IsShop() && e.MissingShopSlots>0)
            score-=Math.Min(Math.Max(0,score),e.MissingShopSlots);
        if(life < k.Life)score-=18;
        if(shield < k.Shield)score-=5;
        if(coins < k.Coins)score -= Math.Min(4,k.Coins!.Value-coins!.Value);
        var state = new Key(land,ap,charges,k.Seen.Add(to).Add(land),coins,hope,life,shield,k.Targets|target,
            k.SourceClear || !occupied && c.Source,k.Fog+(fog ? 1 : 0));
        var step = new Move(k.At,to,land,slot,gear,price,restore,ap,coins,hope,life,shield,score,target,first,fog,kind);
        return new Node(state,n.Value+score,n.Fights+count,n.Length+1,n,step);
    }
}
