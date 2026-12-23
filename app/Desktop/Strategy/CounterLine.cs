// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Linq;
using System.Collections.Generic;
using System.Numerics;
namespace Bento.Strategy;

// A simultaneous assignment is a conservative preparation option. Covering
// two labels with one skill never creates another body on the opposite lane.
internal static class CounterLine
{
    internal sealed record Report(Role[] Posts,string[] Hands)
    {
        internal int Filled=>Hands.Count(n=>n.Length!=0);
        internal int Score=>Filled*16+Hands.Select((name,i)=>name.Length>0?8>>i:0).Sum();
        internal Role Gap=>Array.FindIndex(Hands,n=>n.Length==0) is int i&&i>=0?Posts[i]:Role.None;
        internal bool Keeps(Report before)=>Posts.SequenceEqual(before.Posts)&&
            !Hands.Where((n,i)=>n.Length==0&&before.Hands[i].Length>0).Any();
        internal Role Added(Report before)=>Posts.Where((_,i)=>Hands[i].Length>0&&before.Hands[i].Length==0).FirstOrDefault();
    }
    internal static Report Assign(Role[] posts,IReadOnlyDictionary<string,Ability> skills,ISet<string>? excluded=null)
    {
        int size=posts.Length;
        if(size<1||size>4||posts.Any(p=>p==Role.None||!Enum.IsDefined(typeof(Role),p)))throw new ArgumentException(nameof(posts));
        int count=1<<size;
        var slide=new string[count][];
        slide[0]=Enumerable.Repeat("",size).ToArray();
        foreach(var pair in skills.OrderBy(v=>v.Key,StringComparer.Ordinal)){
            if(string.IsNullOrEmpty(pair.Key)||excluded?.Contains(pair.Key)==true||pair.Value.Slot<=0)continue;
            int eligible=0;
            for(int i=0;i<size;i++)if((pair.Value.Primary&posts[i])!=0)eligible|=1<<i;
            if(eligible==0)continue;
            // A destination mask is always larger, so descend to avoid reusing one operator.
            for(int mask=count-2;mask>=0;mask--){
                if(slide[mask]==null)continue;
                for(int bits=eligible&~mask;bits!=0;bits&=bits-1){
                    int bit=bits&-bits,after=bit|mask;
                    if(slide[after]!=null)continue;
                    var chosen=(string[])slide[mask].Clone();
                    chosen[BitOperations.TrailingZeroCount((uint)bit)]=pair.Key;slide[after]=chosen;
                }
            }
        }
        var best=new Report(posts,slide[0]);
        foreach(var row in slide)if(row!=null){
            var line=new Report(posts,row);
            if(line.Score>best.Score)best=line;
        }
        return best;
    }
    internal static bool Protects(Plan reference,Plan candidate)
    {
        foreach(Role role in new[]{Role.Heal,Role.Block,Role.Air})
            if(reference.Skills.Any(m=>m.Value.Coverage(role)==2)&&!candidate.Skills.Any(m=>m.Value.Coverage(role)==2))return false;
        return true;
    }
}
