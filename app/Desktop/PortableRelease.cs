using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
namespace Tide;

internal static partial class BentoReleases {
    internal static string Filename(Version v)=>$"Ceobe-Bento-v{v}-win-x64.zip";
    internal static string FullName(Version v)=>$"小刻的肉鸽便当-v{v}-Windows-x64.zip";
    // The two accepted spellings identify an asset, not its capabilities.
    // An online checksum must belong to this exact file, even when the version agrees.
    internal static bool MatchesAsset(Build? build,string path)=>build?.Url is Uri url&&
        build.Source==Names[0]&&(DesktopName(Path.GetFileName(path),build.Version)||(build.IsDelta&&Path.GetFileName(path)==DeltaName(Current,build.Version)))&&
        Path.GetFileName(Uri.UnescapeDataString(url.AbsolutePath))==Path.GetFileName(path);
    static bool DesktopName(string name,Version v)=>name==Filename(v)||name==FullName(v);
    internal static Version LocalVersion(string path){
        var file=Path.GetFileName(path);
        var delta=Regex.Match(file,@"\ACeobe-Bento-v([0-9.]{5,17})-to-v([0-9.]{5,17})-win-x64\.delta\.zip\z");
        if(delta.Success){
            var target=Stable(delta.Groups[2].Value);
            Ensure(target>Current&&file==DeltaName(Current,target));return target;
        }
        var m=Regex.Match(file,@"\A(?:Ceobe-Bento|小刻的肉鸽便当)-v([0-9.]{5,17})-(?:win|Windows)-x64\.zip\z");
        Ensure(m.Success);
        var version=Stable(m.Groups[1].Value);
        Ensure(DesktopName(file,version)&&version>Current);
        return version;
    }
    internal static bool TrustedDigest(string digest)=>Regex.IsMatch(digest,@"\A[0-9A-Fa-f]{64}\z");
    internal static Build LocalBuild(string path,string digest,Build? online){
        var version=LocalVersion(path);
        var f=new FileInfo(path);
        Ensure(f.Exists&&f.Length is >0 and <=Max);
        Local(path);
        if(online!=null&&online.Version==version){
            Ensure(MatchesAsset(online,path));
            Ensure(online.Bytes==f.Length&&TrustedDigest(online.Digest));
            return online;
        }
        Ensure(TrustedDigest(digest));
        return new(version,"本机 ZIP",null,f.Length,digest){IsDelta=Path.GetFileName(path)==DeltaName(Current,version)};
    }
    static string CheckTarget(string home,Version next){
        Ensure(next>Current);
        string parent=Directory.GetParent(home)?.FullName??throw new InvalidDataException();
        string target=Path.Combine(parent,"小刻的肉鸽便当-v"+next);
        if(Directory.Exists(target)||File.Exists(target))throw new TargetConflict();
        return target;
    }
    internal sealed class TargetConflict:IOException{}
    // Exclude strategy, gallery, source-only releases and test builds before comparing versions.
    internal static Build? DesktopFeed(string json,out int count){
        using var doc=JsonDocument.Parse(json);
        var list=doc.RootElement;
        count=list.GetArrayLength();
        Version best=Current;
        JsonElement chosen=default;
        foreach(var release in list.EnumerateArray()){
            var tag=Str(release,"tag_name");
            if(!Regex.IsMatch(tag,@"\Av(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\z")||
               release.GetProperty("draft").GetBoolean()||release.GetProperty("prerelease").GetBoolean())continue;
            var v=Stable(tag);
            if(v<=best||!release.GetProperty("assets").EnumerateArray().Any(x=>DesktopName(Str(x,"name"),v)))continue;
            best=v;chosen=release;
        }
        return best==Current?null:Parse(chosen.GetRawText(),0,Repository);
    }
    static async Task<Build?> GithubDesktop(HttpClient http,CancellationToken ct,string token="",Action<string>? installedNotice=null){
        Build? best=null;
        for(int page=1;page<=5;page++){
            var address=$"https://api.github.com/repos/{Repository}/releases?per_page=30&page={page}";
            using var query=new HttpRequestMessage(HttpMethod.Get,address);
            Authorize(query,token);
            using var response=await http.SendAsync(query,ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var json=await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var next=DesktopFeed(json,out int count);
            if(installedNotice!=null&&InstalledBulletin(json) is {} text)installedNotice(text);
            if(next!=null&&(best==null||next.Version>best.Version))best=next;
            if(count<30)break;
        }
        return best;
    }
    // The digest comes from the configured release feed or an independently supplied hash.
    // An internal file list checks completeness, never publisher identity on its own.
    // The player interface and its local engines form a single update contract.
    // Never replace the unified client with an update that omits the
    // model inputs or the player-visible record and replay indexes.
    internal static IEnumerable<string> RequiredAdviceFiles(){
        yield return "data/sami/boss-cases.json";
        yield return "data/sami/sami-coach-082.json";
        yield return "data/sami/tactics-extra.json";
        yield return "data/sami/tactics-v1.json";
        yield return "data/sami/upgrade11.json";
        yield return "data/sami/year-study.json";
        yield return "data/sami/year-study.sha256";
        yield return "data/sarkaz/prior.json";
        yield return "data/sarkaz/replays.json";
        yield return "data/sui/paths.json";
        yield return "data/sui/transfers.json";
        yield return "vision/corridor.onnx";
        yield return "vision/detectors.npz";
        yield return "vision/sarkaz/bank.npz";
        yield return "vision/sarkaz/duo.npz";
        yield return "vision/sarkaz/meter.npz";
        yield return "vision/sarkaz/selection.npz";
        yield return "vision/sarkaz/verbs.npz";
        yield return "vision/sui/bank.npz";
        yield return "vision/sui/cloud.npz";
        yield return "vision/sui/extra.npz";
        yield return "vision/sui/extra2.npz";
        yield return "vision/sui/north.npz";
        yield return "vision/sui/resource.npz";
        yield return "vision/sui/resource2.npz";
    }
    internal static IEnumerable<string> RequiredPlayerFiles(){
        foreach(var file in RequiredAdviceFiles())yield return file;
        foreach(var path in new[]{"Bento.Unified","Bento.Full","Tide.Tab.exe","data/meal/effects.json","data/meal/people.json",
                "data/themes/sami-night.png","vision/scan.py","runtime/python.exe"})
            yield return path;
        foreach(var key in new[]{"sami","sarkaz","sui","blackflow"})
            foreach(var prefix in new[]{"","guide-","ceobe/","ceobe/alt-"})
                yield return "data/themes/"+prefix+key+".png";
        foreach(var image in new[]{"mark","pigeon","empty","feast"})yield return "data/themes/bento/"+image+".png";
        foreach(var face in CeobeFace.Expressions)yield return "data/themes/ceobe/"+face.Id+".png";
    }
    internal static bool PlayerAssets(ISet<string> files)=>
        !files.Contains("Bento.Public")&&RequiredPlayerFiles().All(files.Contains);
    static void VerifyContents(string pending,CancellationToken ct,Dictionary<string,FirstAssets.Row>? plan=null,bool packed=false){
        string manifest=Path.Combine(pending,"SHA256SUMS.txt");
        Ensure(File.Exists(manifest)&&new FileInfo(manifest).Length is >0 and <=8388608);
        var paths=Directory.EnumerateFiles(pending,"*",SearchOption.AllDirectories)
            .ToDictionary(f=>Path.GetRelativePath(pending,f).Replace('\\','/'),StringComparer.Ordinal);
        Ensure(paths.Remove("SHA256SUMS.txt")&&paths.ContainsKey("Tide.deps.json")&&
               paths.ContainsKey("runtime/python.exe")&&paths.ContainsKey("vision/scan.py")&&
               paths.ContainsKey("dotnet/dotnet.exe")&&paths.Keys.Any(k=>k.StartsWith("dotnet/shared/Microsoft.NETCore.App/")&&k.EndsWith("/coreclr.dll"))&&
               paths.Keys.Any(k=>k.StartsWith("dotnet/shared/Microsoft.WindowsDesktop.App/")&&k.EndsWith("/PresentationFramework.dll")));
        Ensure((plan!=null||PlayerAssets(paths.Keys.ToHashSet(StringComparer.Ordinal)))&&
               paths.TryGetValue("Bento.Unified",out var shared)&&new FileInfo(shared).Length<128&&
               File.ReadAllText(shared).Trim()=="Ceobe-Bento/player/1");
        Ensure(paths.TryGetValue("Bento.Full",out var id)&&new FileInfo(id).Length<128&&
               File.ReadAllText(id).Trim()=="Ceobe-Bento/local-full/1"&&!paths.ContainsKey("Bento.Public"));
        foreach(var row in File.ReadLines(manifest)){
            ct.ThrowIfCancellationRequested();
            Ensure(row.Length>66&&row[64..66]=="  "&&TrustedDigest(row[..64]));
            if(!paths.Remove(row[66..],out var path))throw new InvalidDataException();
            using var file=File.OpenRead(path);
            using var hash=SHA256.Create();
            Ensure(Convert.ToHexString(hash.ComputeHash(file)).Equals(row[..64],StringComparison.OrdinalIgnoreCase));
        }
        if(packed||plan==null)Ensure(paths.Count==0);
        else CheckPrepared(pending,paths,plan,ct);
    }
}
