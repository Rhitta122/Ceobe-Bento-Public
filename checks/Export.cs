// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using Bento.Strategy;
internal static class Export
{
    internal static object Rules()
    {
        var origin=new Cell(0,0,Place.Clear);
        return Enum.GetValues<Gear>().Skip(1).Select(g=>new {
            id=(int)g, name=g.ToString(), capacity=Travel.Capacity(g), cost=Travel.Price(g,1,false),
            places=Enum.GetValues<Place>().Where(k=>Travel.CanJump(g,origin,new Cell(1,0,k),k)).Select(k=>k.ToString()).ToArray(),
            deltas=(from a in Enumerable.Range(-4,9) from b in Enumerable.Range(-4,9)
                where Enum.GetValues<Place>().Any(k=>Travel.CanJump(g,origin,new Cell(a,b,k),k)) select new[]{a,b}).ToArray()
        }).ToArray();
    }
}
