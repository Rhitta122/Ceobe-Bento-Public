// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using Bento.Strategy;
internal static partial class SelfTest
{
    private static void TravelChecks()
    {
        Expedition Line(int ap, params Place[] p) => new() {
            Floor=3,Energy=ap,Coins=12,Life=8,Shield=1,Hope=2,HopeCap=4,
            Cells=p.Select((z,n)=>new Cell(0,n,z)).ToArray(),
            Roads=Enumerable.Range(1,p.Length-1).Select(i=>new Road(i-1,i)).ToArray()
        };
        Expedition Kit(Expedition e,Gear g,int n=1)=>e with{Parts=new[]{new Stock(g,n)}};
        Journey Plan(Expedition q)=>RoutePlanner.Plan(q).Best;
        var l=Line(1,Place.Clear,Place.Scout,Place.Exit);
        Require(Plan(l) is {End:Stop.Depart, EndEnergy:0},"Scout funds last step");
        Require(Plan(l with{Energy=0}).End==Stop.Pursuit,"AP zero");
        Require(Plan(l with{Energy=null}).End==Stop.Unknown,"AP unknown");
        Require(Plan(l with{Reroll=true}) is {End:Stop.Scout, Steps.Length:1},"refresh");
        Require(Plan(l with{Here=2,Energy=0}).End==Stop.AlreadyThere,"exit before pursuit");
        Require(Plan(l with{Overloaded=true}).End==Stop.Overload,"parts limit");
        Require(Plan(l with{Roads=new[]{new Road(0,2)}}).End==Stop.Depart,"explicit edge");
        Require(Plan(l with{Roads=new[]{new Road(2,0,false)}}).End==Stop.None,"directed edge");
        Require(Plan(l with{Cells=new[]{l.Cells[0],l.Cells[1],l.Cells[1]}}).End==Stop.BadMap,"duplicate positions");
        Require(Plan(l with{Roads=new[]{new Road(42,7)}}).End==Stop.BadMap,"invalid link");
        Require(Plan(l with{Here=-1}).End==Stop.BadMap,"missing start");
        Require(Plan(l with{Hope=5}).End==Stop.BadMap,"bad amount");
        Require(Plan(Kit(l,Gear.Remote,2)).End==Stop.BadMap,"too many charges");
        Require(Plan(Kit(l,Gear.Jet,0)).End==Stop.BadMap,"zero charges");
        var noRenew=l with{Cells=new[]{l.Cells[0],l.Cells[1] with{Done=true},l.Cells[2]}};
        Require(!Plan(noRenew).ReachesExit,"completed scout doesn't renew");
        Require(Plan(l with{Cells=new[]{l.Cells[0],l.Cells[1] with{Occupied=true},l.Cells[2]}}).Fights==1,"occupied scout");
        var loop=Line(5,Place.Clear,Place.Scout,Place.Wish,Place.Exit);
        var walk=Plan(loop);
        Require(walk.Steps.Sum(m=>m.Restore)==1 && walk.Steps.Length==3,"no looping for free rewards");
        var split=Line(2,Place.Clear,Place.Tunnel,Place.Tunnel,Place.Exit) with{Roads=new[]{new Road(0,1),new Road(2,3)}};
        Require(Plan(split).Steps[0] is {To:1,Land:2,Energy:1},"single tunnel cost");
        Require(!Plan(split with{Floor=2}).ReachesExit,"early tunnel");
        Require(!Plan(split with{Cells=split.Cells.Append(new Cell(3,2,Place.Tunnel)).ToArray()}).ReachesExit,"ambiguous tunnel");
        Require(Plan(split with{Here=1}).Steps[0] is {From:1,To:1,Land:2,Price:1},"reenter door");
        var blank=Line(1,Place.Clear,Place.Clear,Place.Exit) with{Roads=Array.Empty<Road>()};
        Require(!Plan(blank).ReachesExit,"broken");
        Require(!Plan(Kit(blank,Gear.Randomizer)).ReachesExit,"random is never directed");
        Require(Plan(Kit(blank,Gear.Wheels)).ReachesExit,"wheel straight");
        Require(Plan(Kit(blank,Gear.Seat)).ReachesExit,"seat exit");
        Require(Plan(Kit(blank,Gear.Snow)).End!=Stop.Depart,"snow not exit");
        Require(Plan(Kit(blank,Gear.Jet) with{Energy=0}).End==Stop.Pursuit,"free gear after zero");
        Require(Plan(Kit(blank,Gear.Spring)).EndEnergy==1,"spring free");
        Require(Plan(Kit(blank,Gear.Wheels) with{LastFree=true}).EndEnergy==1,"last free");
        Require(Plan(Kit(blank,Gear.Suit,2) with{LastFree=true}).EndEnergy==0,"first costs");
        var e=Line(2,Place.Clear,Place.Wish,Place.Guardian) with{Roads=Array.Empty<Road>()};
        Require(Plan(Kit(e,Gear.Engine,2)) is {End:Stop.Fight,EndEnergy:0},"two uses");
        Require(!Plan(Kit(e,Gear.Engine,2) with{Breaks=true}).ReachesExit,"breakage");
        var w=Line(1,Place.Clear,Place.Encounter,Place.Exit) with{Roads=new[]{new Road(1,2)}};
        Require(Plan(Kit(w,Gear.Remote)).Steps[0] is {Price:0,Restore:3,Energy:4},"remote restores");
        Require(Plan(Kit(w with{Energy=2},Gear.Snow)).Steps[0] is {Hope:4},"snow and hope");
        Require(Plan(Kit(w with{Energy=2,Hope=3},Gear.Snow)).Steps[0] is {Hope:4},"hope cap");
        Require(Plan(Kit(w with{Energy=2},Gear.Express)).Steps[0] is {Kind:Place.Merchant},"conversion");
        var shop=Line(2,Place.Clear,Place.Merchant,Place.Exit) with{Roads=new[]{new Road(1,2)}};
        Require(Plan(Kit(shop,Gear.Tendril,2)).Steps[0] is {Coins:16},"tendril bonus");
        Require(!Plan(Kit(shop,Gear.Express)).ReachesExit,"wrong destination");
        var rescue=Line(2,Place.Clear,Place.Merchant,Place.Exit) with{Drain=1,Priority=1,Rescue=true,Reserve=10};
        rescue.Cells[2]=rescue.Cells[2] with{Target=1};
        Require(Plan(rescue).Targets==1,"coins reserved");
        Require(Plan(rescue with{Coins=11}).Targets==0,"coin drain");
        Require(Plan(rescue with{Coins=null}).Targets==0,"unknown coins");
        var branch=Line(1,Place.Clear,Place.Shortcut,Place.Exit) with{Roads=new[]{new Road(0,1),new Road(0,2)},Priority=1};
        branch.Cells[2]=branch.Cells[2] with{Target=1};
        Require(Plan(branch).End==Stop.Depart,"objective over shortcut");
        Require(Plan(branch with{Priority=0}).End==Stop.Carry,"no objective");
        Require(Plan(Line(3,Place.Clear,Place.Shortcut,Place.Wish,Place.Exit)).Steps.Length==1,"do not walk through terminal");
        var source=Line(1,Place.Clear,Place.Elite,Place.Exit);
        source.Cells[1]=source.Cells[1] with{Source=true,Affected=true};
        Require(!Plan(source).ReachesExit,"ordinary source");
        Require(Plan(source with{Civilization=true}).EndEnergy==1,"civilization source");
        Require(!Plan(source with{Charge=Toll.Life,Life=1,Energy=2}).ReachesExit,"lethal toll");
        Require(!Plan(source with{Charge=Toll.Life,Life=null,Energy=2}).ReachesExit,"unverified life");
        source.Cells[2]=source.Cells[2] with{Affected=true};
        Require(Plan(source with{Energy=2,Charge=Toll.Coin}).Steps[^1].Coins==10,"source suppression");
        Require(Plan(Line(2,Place.Clear,Place.UnknownEvent,Place.Guardian)).Fog==1,"unresolved risk");
        Require(Plan(Line(2,Place.Clear,Place.UnconfirmedExit)).End==Stop.Hint,"no subtype from hint");
        Require(Plan(Line(1,Place.Clear,Place.Wish)).End==Stop.Pursuit,"must warn on pursuit");
        Require(RoutePlanner.Plan(l,new(Trials:1)).Limited,"limit visible");
        bool stopped=false;
        try {RoutePlanner.Plan(l,null,new CancellationToken(true));}catch(OperationCanceledException){stopped=true;}
        Require(stopped,"cancellation");
        var here=new Cell(0,0,Place.Clear);
        foreach(var gear in Enum.GetValues<Gear>().Skip(1))
            for(int y=-4;y<=4;y++) for(int x=-4;x<=4;x++)
            {
                var dest=new Cell(y,x,Place.Clear);
                bool reach=Travel.CanJump(gear,here,dest,Place.Clear);
                if(x==0&&y==0)Require(!reach,"no self-jump");
                else Require(reach==Travel.CanJump(gear,here,new Cell(-x,y,Place.Clear),Place.Clear),"rotation");
            }
    }
}
