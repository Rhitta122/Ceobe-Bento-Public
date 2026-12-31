using BG=Tide.BossGuide;
using System.Security.Cryptography;
using System.Globalization;
namespace Tide;

// Public observations, generated summaries and private annotations have separate lifetimes.
internal static class TacticLibrary {
    internal sealed record Entry(int number,string bv,int part,long cid,string sha,string stage,string actor,string tag,
        double before,double at,int cost1,int cost2,int free1,int free2,bool opening,string capture,
        string seen,string lesson,string limit,string quick,string caution){
        internal string Id=>cid.ToString(CultureInfo.InvariantCulture)+"."+at.ToString("R",CultureInfo.InvariantCulture)+"."+actor+"."+tag;
        internal string Action=>tag switch{"slot"=>"部署","rotate"=>"撤回","preview"=>"取消预览",_=>"待核"};
        internal bool Brief=>quick.Length>0;
        internal string Clock=>AnnualStudy.Time(at);
        internal string Summary=>Brief?quick.TrimEnd('。')+"。"+caution.TrimEnd('。')+"。":lesson;
        internal string Meters=>$"费用 {cost1} → {cost2}    ·    剩余部署位 {free1} → {free2}";
        internal bool Is(ReplayHints.Cue c)=>number==c.number&&cid==c.cid&&sha==c.sha&&bv==c.bv&&part==c.part&&
            at==c.at&&stage==c.stage&&actor==c.actor&&tag==c.tag;
        internal bool Has(ReplayHints.Fact f)=>cost1==f.cost1&&cost2==f.cost2&&free1==f.free1&&free2==f.free2&&opening==f.opening;
        internal bool Matches(string query,string note){
            var haystack=string.Join(" ",stage,actor,Action,opening?"开局":"",seen,lesson,limit,quick,caution,bv,Clock,note);
            return query.Split(new[]{' ','　','、','\t'},StringSplitOptions.RemoveEmptyEntries)
                .All(s=>haystack.Contains(s,StringComparison.OrdinalIgnoreCase)||actor.Equals(BG.Canon(s),StringComparison.OrdinalIgnoreCase));
        }
    }
    internal sealed record Pack(int schema,string theme,int difficulty,string[] sources,Entry[] records);
    static readonly Lazy<Entry[]> active=new(()=>Read());
    internal static Entry[] All=>active.Value;
    internal static readonly string[] Stages={"全部关卡","哨兵","萨米之熵","虚无之偶"};
    internal static readonly string[] Actions={"全部动作","部署","撤回","取消预览"};
    internal static readonly string[] Modes={"全部记录","本局可用","内置速读","已收藏","有笔记","待核速读","已采用"};
    static string Digest(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
    internal static Entry[] Read(byte[]? candidate=null){
        var none=Array.Empty<Entry>();
        try{
            if(!AnnualStudy.Ready)return none;
            string dir=Path.Combine(AppContext.BaseDirectory,"data","sami");
            byte[] FileBytes(string filename){
                var file=Path.Combine(dir,filename);
                if(new FileInfo(file).Length is <2 or >1024000)throw new InvalidDataException();
                return File.ReadAllBytes(file);
            }
            var asset=ModelResources.Active?.Files.GetValueOrDefault("data/sami/tactics-v1.json");
            var data=candidate??(asset==null?FileBytes("tactics-v1.json"):File.ReadAllBytes(asset.path));
            if(candidate==null&&(asset?.sha256.ToUpperInvariant()??Encoding.ASCII.GetString(FileBytes("tactics-v1.sha256")).Trim())!=Digest(data))return none;
            var pack=JsonSerializer.Deserialize<Pack>(data);
            var src=new[]{"verified","hints","facts"}.Select(k=>FileBytes("replay-"+k+".json")).ToArray();
            if(pack==null||pack.sources==null||!pack.sources.SequenceEqual(src.Select(Digest)))return none;
            return Validate(pack,ReplayHints.Parse(src[0],src[1],src[2]));
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidDataException or InvalidOperationException){return none;}
    }
    internal static Entry[] Validate(Pack pack,ReplayHints archive){
        var none=Array.Empty<Entry>();
        if(pack.schema!=1||pack.theme!="sami"||pack.difficulty!=15||pack.records is not {Length:>0 and <=1500})return none;
        var pairs=archive.VerifiedPairs().ToArray();
        var used=new HashSet<string>();
        static bool Clean(string? s,int max)=>!string.IsNullOrWhiteSpace(s)&&s.Length<=max&&!s.Any(char.IsControl);
        foreach(var e in pack.records){
            if(e==null||!Clean(e.seen,300)||!Clean(e.lesson,300)||!Clean(e.limit,300)||
                !(e.quick==""&&e.caution==""||Clean(e.quick,80)&&Clean(e.caution,80))||
                e.capture is not ("live" or "late" or "supplement")||e.tag is not ("slot" or "rotate" or "preview")||
                !double.IsFinite(e.before)||e.before<0||e.before>=e.at||!used.Add(e.Id)||
                !pairs.Any(p=>e.Is(p.cue)&&e.Has(p.fact))||
                !AnnualStudy.Parts.Any(s=>s.cid==e.cid&&s.sha==e.sha&&s.bv==e.bv&&s.part==e.part&&s.removed&&s.reachedEof&&s.gaps==0&&e.at<s.seconds))
                return none;
        }
        return pack.records;
    }
    internal static IEnumerable<Entry> Link(IEnumerable<ReplayHints.Cue> cues){
        var valid=cues.ToArray();
        return All.Where(e=>valid.Any(e.Is));
    }
    internal static Entry[] ForTeam(BG.Plan? plan,Run run){
        if(plan==null||run.Done||run.Difficulty!=15||plan.Target.Exact==null||All.Length==0)return Array.Empty<Entry>();
        var archive=ReplayHints.Open(plan,run);
        return Link(archive.TeamCues(plan,run)).OrderBy(e=>e.tag=="slot"?0:1)
            .ThenByDescending(e=>e.Brief).ThenByDescending(e=>e.opening).ThenBy(e=>e.at).ToArray();
    }
    internal static Entry? Ticket(ReplayHints replay,BG.Plan plan,Run r,BG.Pick pick){
        if(r.Done||r.Difficulty!=15||pick.Temporary||pick.Direct||pick.Score<=0||pick.Lost.Length!=0||
            pick.Gains.Length==0||pick.Check||!pick.Enough||pick.Promote&&!BG.Available(r).Contains(pick.Person.name))return null;
        return Link(replay.TicketCues(plan,r,pick)).Where(e=>e.tag=="slot")
            .OrderByDescending(e=>e.Brief).ThenByDescending(e=>e.opening).FirstOrDefault();
    }
    internal static string NoteKey(Entry e)=>"sami-tactic.note."+e.Id;
    internal static string StarKey(Entry e)=>"sami-tactic.star."+e.Id;
}
