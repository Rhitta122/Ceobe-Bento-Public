using BG=Tide.BossGuide;
namespace Tide;

// Capacity shown on the map already includes the currently assigned operators.
// Only the change between two confirmed selections can be added to that value.
internal static class SarkazBearers
{
    internal sealed record Slot(string Name,int Size,bool Active,bool Known,bool Fighting);
    internal sealed record Change(string[] Drop,string[] Add,int Gain){
        public string Text=>(Drop.Length>0?"让"+string.Join("、",Drop)+"停止分担，":"")+
            (Add.Length>0?"改由"+string.Join("、",Add)+"分担，":"")+
            (Gain==0?"临界点不变":"临界点 "+(Gain>0?"+":"")+Gain);
    }
    internal static int Size(SarkazEffects e,string name,int stars,int rank){
        int common=SarkazEffects.Bearer(stars,rank);
        if(stars is >=4 and <=6&&e.Difficulty>=9&&e.Settings.Foresight)common++;
        if(stars is 4 or 5&&e.Settings.Desensitized)common++;
        if(name=="锡人"&&rank>=1)common+=(rank==2?9:3)+(e.Settings.TinThree?1:0);
        return common;
    }
    internal static Slot[] Members(Run r,SarkazEffects e){
        var active=e.Settings.Bearers;
        var team=r.Team.Select(BG.Identity).ToHashSet();
        return BG.Members(r).Where(BG.Actors.ContainsKey).Select(n=>{
            var a=BG.Actors[n];int rank=BG.Rank(r,n);
            return new Slot(n,Size(e,n,a.stars,rank),active.Contains(n),a.stars<=3||rank>=0,team.Contains(BG.Identity(n)));
        }).OrderByDescending(z=>z.Size).ThenByDescending(z=>z.Active).ThenBy(z=>z.Name,StringComparer.Ordinal).ToArray();
    }
    internal static string Stamp(SarkazEffects e,Slot[] all){
        var slots=all.Where(s=>s.Active).ToArray();
        if(slots.Length!=e.Settings.Bearers.Count||slots.Length>3||slots.Any(s=>!s.Known))return "";
        return string.Join("/",e.Difficulty,e.Settings.Foresight,e.Settings.Desensitized,e.Settings.TinThree,
            string.Join(",",slots.Select(s=>s.Name+"+"+s.Size)));
    }
    // The curse applies to the bearers, including ones who already have
    // their assignment. Protect as many fielded operators as possible
    // without leaving the clear state. A replacement may give less capacity.
    internal static Change? Protect(Run r,SarkazEffects e,Mind m){
        if(!e.Has("未叙魔王残片")||r.Team.Count==0||!m.Complete||!m.Valid||m.Status!="清晰"||
            e.Settings.ConfirmedBearers=="")return null;
        var all=Members(r,e);
        if(Stamp(e,all)!=e.Settings.ConfirmedBearers||all.Where(s=>s.Active).Sum(s=>s.Size)>m.Capacity)return null;
        var field=all.Where(x=>x.Active&&x.Fighting).OrderBy(x=>x.Size).ToArray();
        var bench=all.Where(x=>!x.Active&&!x.Fighting&&x.Known).ToArray();
        int spare=3-e.Settings.Bearers.Count;
        for(int i=field.Length;i>0;i--){
            var release=field.Take(i).ToArray();
            var add=bench.Take(spare+i).ToArray();
            int gain=add.Sum(x=>x.Size)-release.Sum(x=>x.Size);
            if(m.Capacity+gain>=m.Weight&&m.Capacity+gain is >0 and <=999)
                return new(release.Select(x=>x.Name).ToArray(),add.Select(x=>x.Name).ToArray(),gain);
        }
        return null;
    }
    internal static Change[] Upgrades(Run r,SarkazEffects e,Mind m){
        if(e.Settings.ConfirmedBearers==""||!m.Complete||m.Status=="清晰")return Array.Empty<Change>();
        var all=Members(r,e);
        if(Stamp(e,all)!=e.Settings.ConfirmedBearers)return Array.Empty<Change>();
        bool debuff=e.Has("未叙魔王残片");
        if(debuff&&r.Team.Count==0)return Array.Empty<Change>();
        var held=all.Where(x=>x.Active).OrderBy(v=>v.Size).ThenByDescending(v=>v.Fighting).ToArray();
        if(held.Sum(x=>x.Size)>m.Capacity)return Array.Empty<Change>();
        var free=all.Where(x=>!x.Active&&x.Known&&(!debuff||!x.Fighting)).Take(3).ToArray();
        var result=new List<Change>();
        // For each number of replacements, the largest gain takes the strongest
        // eligible newcomers and drops the weakest bearers only if slots are full.
        for(int i=1;i<=free.Length;i++){
            var drop=held.Take(Math.Max(0,i+held.Length-3)).ToArray();
            var add=free.Take(i).ToArray();
            int delta=add.Sum(x=>x.Size)-drop.Sum(x=>x.Size);
            if(delta<=(result.LastOrDefault()?.Gain??0)||m.Capacity+delta>999)break;
            result.Add(new(drop.Select(x=>x.Name).ToArray(),add.Select(x=>x.Name).ToArray(),delta));
        }
        return result.ToArray();
    }
}
