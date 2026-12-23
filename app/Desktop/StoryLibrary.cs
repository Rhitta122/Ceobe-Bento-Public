using BG=Tide.BossGuide;
namespace Tide;

// Public replays are examples, never current-run state. Competitive and
// challenge pools cannot vote for a pick in a standard run.
internal static class StoryLibrary
{
    internal record Point(double t,string note);
    internal record Unit(string name,string move,int number,int phase,string module);
    internal record Clip(string id,string stage,string variant,string bv,int part,long cid,int difficulty,
        string url,string publisher,string date,string context,Unit[] team,string take,string limit,
        Point[] points,string outcome,bool simulated,bool historical);
    internal record Scene(string stage,string variant,double from,double to,double squadAt,string[] roster,string[] notes,
        string advice,double[] checks,string outcome=""){
        public bool Interrupted=>!string.IsNullOrWhiteSpace(outcome);
    }
    internal record Decision(double t,string type,double[] before,double[] after,string notes);
    internal record Recruit(double t,string name,string action,int zone);
    internal record RunVideo(string key,string pool,string bv,int part,long cid,string title,string url,string date,
        string player,string band,int difficulty,string opening,string context,string draft,string path,
        int? gameScore,decimal? eventScore,string status,string restrictions,string session,
        Scene[] fights,Decision[] decisions,Recruit[] actions);
    internal record Archive(bool complete,int pages,int submissions,long seconds,long frames,int boards,
        int refreshes,int held,int training,RunVideo[] videos);
    internal static readonly Lazy<Clip[]> Clips=new(()=>SarkazData.Read<Clip[]>("community"));
    internal static readonly Lazy<Archive> Films=new(()=>SarkazData.Read<Archive>("replays"));
    internal static string Clock(double sec)=>TimeSpan.FromSeconds(Math.Floor(sec)).ToString(@"hh\:mm\:ss");
    internal static string At(string url,double sec)=>url+"&t="+Math.Max(0,(int)sec-1);
    internal static string Id(string name)=>BG.Identity(BG.Canon(name));
    internal static int Overlap(HashSet<string> party,IEnumerable<string> names)
        =>names.Select(BG.Canon).Distinct().Count(party.Contains);
    internal static double Coverage(int shared,int count)=>count==0?0:(double)shared/count;
    internal record Source(RunVideo Video,double Time,string Text);
    internal record Frequency(Source[] Taken,Source[] Advanced,Source[] Fought);
    static Dictionary<string,Frequency> BuildCounts(){
        var grabs=new Dictionary<string,List<Source>>();
        var ups=new Dictionary<string,List<Source>>();
        var turns=new Dictionary<string,List<Source>>();
        foreach(var p in Films.Value.videos.Where(p=>p.pool=="年度开发")){
            void Add(Dictionary<string,List<Source>> store,string name,double t,string what){
                var k=Id(name);
                if(!store.TryGetValue(k,out var list))store[k]=list=new();
                if(!list.Any(h=>h.Video.bv==p.bv))list.Add(new(p,t,what));
            }
            foreach(var v in p.actions){
                if(v.action=="recruit")Add(grabs,v.name,v.t,"首招");
                if(v.action=="promotion")Add(ups,v.name,v.t,"进阶");
            }
            foreach(var v in p.fights.Where(g=>!g.Interrupted))foreach(string n in v.roster)Add(turns,n,v.squadAt,v.stage+"编队");
        }
        return grabs.Keys.Concat(ups.Keys).Concat(turns.Keys).Distinct().ToDictionary(n=>n,n=>new Frequency(
            grabs.GetValueOrDefault(n)?.ToArray()??Array.Empty<Source>(),
            ups.GetValueOrDefault(n)?.ToArray()??Array.Empty<Source>(),
            turns.GetValueOrDefault(n)?.ToArray()??Array.Empty<Source>()));
    }
    internal static readonly Lazy<Dictionary<string,Frequency>> Counts=new(BuildCounts);
}

