namespace Tide;

// Same-run Sami ticket restrictions from the CN topic table. A pair on a voucher
// does not imply a squad discount, nor does it imply that an operator was offered.
internal static class IceVouchers {
    internal record Card(string key,string name,string[] jobs,string[] reserves,string squad) {
        public bool Dual=>jobs.Length==2;
        public string Label=>Dual?name+"  ·  "+string.Join(" / ",jobs):name;
        public bool Allows(BossGuide.Actor actor)=>actor.name.StartsWith("预备干员-",StringComparison.Ordinal)
            ?reserves.Contains(actor.name):jobs.Contains(actor.job);
    }
    internal record Pack(string theme,string source,string characters,Card[] items);
    static Card[] Load(){
        try{
            var p=Catalog.Read<Pack>("data/sami/vouchers.json");
            if(p.theme!="sami"||p.items is not {Length:12}||
               p.source!="091ddd66954b7dbb51b9306c8a13c86810544041d03841c202ae7cda8ffcf79c"||
               p.characters!="2da6efabc403692b2d1275071323b5e3c96173a24df42de6ff3da38a36f099af")return Array.Empty<Card>();
            var all=p.items;
            var roles=BossGuide.Jobs.ToHashSet();
            if(all.Select(c=>c.name).Distinct().Count()!=12||all.Select(c=>c.key).Distinct().Count()!=12||
                all.Any(c=>!c.key.StartsWith("rogue_3_recruit_ticket_",StringComparison.Ordinal)||c.jobs.Length is <1 or >2||
                  c.jobs.Distinct().Count()!=c.jobs.Length||c.jobs.Any(j=>!roles.Contains(j))||
                  c.reserves.Any(n=>!n.StartsWith("预备干员-",StringComparison.Ordinal)||!BossGuide.Actors.TryGetValue(n,out var a)||!a.loan||a.stars!=3)||
                  (c.Dual?c.name.Length!=4||!c.name.EndsWith("协议",StringComparison.Ordinal)||c.squad!=c.name[..2]+"战术分队"
                    :c.name!=c.jobs[0]||c.squad!=""))||
               all.Count(c=>c.Dual)!=4||!roles.SetEquals(all.Where(c=>c.Dual).SelectMany(c=>c.jobs)))return Array.Empty<Card>();
            return all;
        }catch(Exception e)when(e is IOException or JsonException or ArgumentException or UnauthorizedAccessException or NullReferenceException){
            return Array.Empty<Card>();
        }
    }
    internal static readonly Card[] Cards=Load();
    internal static Card? Find(string filter)=>Cards.FirstOrDefault(c=>c.name==filter);
    internal static bool Known(string filter)=>filter==""||BossGuide.Jobs.Contains(filter)||Find(filter)!=null;
    internal static bool Allows(string filter,BossGuide.Actor actor)=>filter==""||(Find(filter)?.Allows(actor)??filter==actor.job);
    internal static string[] Choices=>BossGuide.Jobs.Concat(Cards.Where(c=>c.Dual).Select(c=>c.name)).ToArray();
}
