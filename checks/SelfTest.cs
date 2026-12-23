// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using Bento.Strategy;
internal static partial class SelfTest
{
    private static int passed;
    static void Require(bool ok,string name)
    {
        if(!ok)throw new InvalidOperationException(name);
        passed++;
    }
    public static void Check()
    {
        var line=new Expedition{Floor=3,Energy=2,Cells=new[]{new Cell(0,0,Place.Clear),
            new Cell(0,1,Place.Scout),new Cell(0,2,Place.Exit)},Roads=new[]{new Road(0,1),new Road(1,2)}};
        var result=RoutePlanner.Plan(line);
        Require(result.Best is {End:Stop.Depart,EndEnergy:1},"Scout");
        TravelChecks();
        RosterChecks();
        Console.WriteLine($"{passed} checks passed");
    }
}
