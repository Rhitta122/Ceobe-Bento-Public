using System.IO.Compression;
using System.Diagnostics;
using D=Bento.Strategy.DecisionReview;
namespace Tide;

// One process keeps one immutable generation. The working directory, executable
// search path, save DB and the bundled resource tree are never changed.
internal static class ModelResources {
    internal sealed record Asset(string path,string sha256);
    static Pantry.View? snapshot;
    internal static Pantry.View? Active=>snapshot;
    internal static void Install(Pantry.View? view){snapshot=view;D.Register(Enabled,Rank);}
    internal static void Boot(string folder){
        var store=new Pantry(folder,BentoReleases.Current,()=>false,official:ResourceSource.Official);
        if(store.Pending)store.StartNext();
        Install(store.Current);
    }
    internal static string FilePath(string key,string original)=>
        snapshot!=null&&snapshot.Files.TryGetValue(key,out var asset)?asset.path:original;
    internal static string Digest(string key,string fallback)=>
        snapshot!=null&&snapshot.Files.TryGetValue(key,out var asset)?asset.sha256.ToUpperInvariant():fallback;
    internal static void Attach(ProcessStartInfo info){
        const string name="TIDE_VISION_MODELS";
        info.Environment.Remove(name);
        var assets=snapshot?.Files.Where(x=>x.Key.StartsWith("vision/",StringComparison.Ordinal))
            .ToDictionary(x=>x.Key,x=>x.Value);
        if(assets?.Count>0)info.Environment[name]=JsonSerializer.Serialize(assets);
    }
    // Rankings have no pass intercept. The old guards on skill, attendance,
    // money and reserves run first. Incomplete coverage means abstention.
    static bool Has(string theme,string kind)=>snapshot?.Meta.Packs.Any(x=>x.Theme==theme&&x.Kind==kind)==true;
    internal static double? Score(string theme,string kind,string? id,int benefit,int cost){
        if(snapshot==null||id==null||!snapshot.Data.TryGetValue((theme,kind,id),out var e)||
            e.Weights is not {Length:3} w)return null;
        return w[0]+w[1]*(double)benefit-w[2]*(double)cost;
    }
    internal static PickDecision13? Ticket(string theme)=>Has(theme,"recruit")?
        PickDecision13.Budgeted(theme,(c,q)=>Score(theme,"recruit",q.Name,q.Benefit,q.Cost??0)):null;
    internal static bool Enabled(int theme,D.Task kind)=>theme is >=3 and <=6&&kind!=D.Task.Route&&
        Has(Pantry.Themes[theme-3],kind==D.Task.Store?"store":"reward");
    internal static double[]? Rank(D.Frame f)=>Bento.Strategy.WalletBudget16.Shelf(f,
        o=>Score(Pantry.Themes[f.Theme-3],f.Kind==D.Task.Store?"store":"reward",o.Key,o.Coverage,o.Cost));

    static Dictionary<string,(long size,string header)> Layout(byte[] bytes){
        using var ms=new MemoryStream(bytes,false);
        using var z=new ZipArchive(ms,ZipArchiveMode.Read);
        var result=new Dictionary<string,(long,string)>();
        Pantry.Guard(z.Entries.Count is >0 and <=512&&z.Entries.Sum(e=>e.Length)<=64*1024*1024);
        foreach(var e in z.Entries){
            Pantry.Guard(e.FullName==e.Name&&e.Name.EndsWith(".npy",StringComparison.Ordinal)&&e.Length>=10);
            using var input=e.Open();
            using var br=new BinaryReader(input);
            Pantry.Guard(br.ReadBytes(6).SequenceEqual(new byte[]{147,78,85,77,80,89}));
            int v=br.ReadByte();Pantry.Guard(v is 1 or 2 or 3&&br.ReadByte()==0);
            int n=v==1?br.ReadUInt16():br.ReadInt32();
            Pantry.Guard(n is >0 and <=16384);
            var header=br.ReadBytes(n);
            Pantry.Guard(header.Length==n&&result.TryAdd(e.Name,(e.Length,Pantry.Sum(header))));
            long size=0;var buf=new byte[8192];int read;
            while((read=input.Read(buf,0,buf.Length))>0){size+=read;Pantry.Guard(size<=e.Length);}
            Pantry.Guard(size+n+(v==1?10:12)==e.Length);
        }
        return result;
    }
    internal static void Check(Pantry.Part part,byte[] bytes){
        var name=part.Kind;
        var original=File.ReadAllBytes(ResourceSource.Original(name));
        if(bytes.SequenceEqual(original))return;
        if(name.EndsWith(".npz",StringComparison.Ordinal)){
            var a=Layout(original);var b=Layout(bytes);
            Pantry.Guard(a.Count==b.Count&&a.All(e=>b.TryGetValue(e.Key,out var v)&&v==e.Value));
        }else if(name.EndsWith(".onnx",StringComparison.Ordinal)){
            Pantry.Guard(BlackCorridors.Compatible(bytes));
        }else{
            // Annual rollouts are coupled to the installed supplemental ledger.
            // Replacing its identity requires a new compatible program build.
            Pantry.Guard(name!="data/sami/year-study.json");
            using var orig=JsonDocument.Parse(original);using var next=JsonDocument.Parse(bytes);
            var a=orig.RootElement;var b=next.RootElement;
            Pantry.Guard(b.ValueKind==JsonValueKind.Object&&a.EnumerateObject().Count()==b.EnumerateObject().Count()&&
                a.EnumerateObject().All(e=>b.TryGetProperty(e.Name,out var v)&&e.Value.ValueKind==v.ValueKind));
            foreach(string k in new[]{"schema","labels","training","source","theme","difficulty","sources","edition"})
                if(a.TryGetProperty(k,out var v))Pantry.Guard(v.GetRawText()==b.GetProperty(k).GetRawText());
            if(name=="data/sami/tactics-v1.json")Pantry.Guard(TacticLibrary.Read(bytes).Length>0);
        }
    }
    internal static void ValidateGroup(Pantry.View view){
        if(view.Files.ContainsKey("data/sami/sami-coach-082.json")||view.Files.ContainsKey("data/sami/upgrade11.json"))
            Pantry.Guard(TrainedCoach.Compatible(view));
    }
}