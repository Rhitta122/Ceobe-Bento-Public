using System.Security.Cryptography;
using System.Threading;

namespace Tide;
internal static partial class BentoReleases {
    internal const string Table="SHA256SUMS.txt", DeltaMeta="Bento.delta.json";
    internal static string DeltaName(Version from,Version to)=>$"Ceobe-Bento-v{from}-to-v{to}-win-x64.delta.zip";
    internal static string Hash(string path){
        Local(path);
        using var f=File.OpenRead(path);using var h=SHA256.Create();
        return Convert.ToHexString(h.ComputeHash(f));
    }
    internal static bool Same(string a,string b)=>String.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    static string SafeFile(string root,string key){
        var segments=key.Split('/');
        Ensure(!Same(segments[0],".bento-slot")&&!segments[0].EndsWith("记录")&&!Same(segments[0],UpdateSlots.Store)&&!Preferences.Contains(segments[0],StringComparer.OrdinalIgnoreCase));
        string path=root;Local(root);
        foreach(var part in segments){
            Ensure(part.Length is >0 and <241 && part==part.Trim()&&!part.EndsWith('.')&&!IsDiagnostic(part)&&
              part.IndexOfAny(Path.GetInvalidFileNameChars())<0&&!System.Text.RegularExpressions.Regex.IsMatch(part,
               @"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase));
            path=Path.Combine(path,part);
            if(Directory.Exists(path)||File.Exists(path))Local(path);
        }
        return path;
    }
    static Dictionary<string,string> Rows(string root){
        var table=SafeFile(root,Table);
        Ensure(new FileInfo(table).Length is >0 and <=8388608);
        var rows=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var row in File.ReadLines(table)){
            Ensure(row.Length>66&&row[64..66]=="  "&&TrustedDigest(row[..64]));
            var name=row[66..];Ensure(!Same(name,Table)&&!Same(name,DeltaMeta)&&rows.TryAdd(name,row[..64])&&rows.Count<65000);
        }
        return rows;
    }
    // A delta reconstructs a fresh, complete distribution. Never clone the user's installation tree.
    static void Rebuild(string source,string output,Version from,Version to,CancellationToken ct){
        var meta=SafeFile(output,DeltaMeta);
        Ensure(new FileInfo(meta).Length is >0 and <=1024);
        using var doc=JsonDocument.Parse(File.ReadAllBytes(meta));var data=doc.RootElement;
        Ensure(data.GetProperty("format").GetInt32()==1&&Str(data,"base")==from.ToString()&&Str(data,"target")==to.ToString());
        Ensure(Same(Hash(SafeFile(source,Table)),Str(data,"sourceSha"))&&Same(Hash(SafeFile(output,Table)),Str(data,"targetSha")));
        File.Delete(meta);
        var prev=Rows(source);var desired=Rows(output);
        long total=0;
        foreach(var (key,expected) in desired){
            ct.ThrowIfCancellationRequested();
            var dest=SafeFile(output,key);
            if(!File.Exists(dest)){
                Ensure(prev.TryGetValue(key,out var existing)&&Same(existing,expected));
                var path=SafeFile(source,key);
                Ensure(new FileInfo(path).Length<=Max);
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.Copy(path,dest,false);
            }
            Ensure((total+=new FileInfo(dest).Length)<=Max*3);
        }
    }
    internal static void CheckEntry(string root,string expected){
        Ensure(TrustedDigest(expected)&&Same(Hash(SafeFile(root,Table)),expected));
        var hashes=Rows(root);
        foreach(var key in new[]{"小刻的肉鸽便当.exe","Tide.dll","Tide.exe","Tide.deps.json","Tide.runtimeconfig.json","dotnet/dotnet.exe"}){
            Ensure(hashes.TryGetValue(key,out var sha)&&Same(Hash(SafeFile(root,key)),sha));
        }
    }
    internal static void VerifyInstalled(string path,Version version,string tableHash,bool strict,CancellationToken ct)=>
        VerifyPayload(path,version,tableHash,strict,false,ct);
    static FirstAssets.Source? VerifyPayload(string path,Version version,string tableHash,bool strict,bool packed,CancellationToken ct){
        Ensure(TrustedDigest(tableHash)&&Same(Hash(SafeFile(path,Table)),tableHash));
        var rows=Rows(path);
        var plan=ValidateDistribution(path,rows);
        foreach(var name in new[]{"小刻的肉鸽便当.exe","Tide.exe","Tide.dll","Tide.runtimeconfig.json","Tide.deps.json","Tide.Tab.exe","dotnet/dotnet.exe",
            "data/stages.json","data/sami/stages.json","data/sarkaz/stages.json","data/sui/stages.json"})Ensure(rows.ContainsKey(name));
        if(strict)VerifyContents(path,ct,plan,packed);
        else foreach(var (name,digest) in rows){
            ct.ThrowIfCancellationRequested();
            Ensure(Same(Hash(SafeFile(path,name)),digest));
        }
        Ensure(System.Reflection.AssemblyName.GetAssemblyName(Path.Combine(path,"Tide.dll")).Version!.ToString(3)==version.ToString());
        return plan==null?null:LocalPlan(rows);
    }
    internal static string Prepare(string source,string work,Build build,Stream stream,CancellationToken ct,IProgress<string>? report=null){
        ct.ThrowIfCancellationRequested();
        report?.Report("正在核对安装包并解压");
        Extract(build,stream,work,ct);
        if(build.IsDelta){
            report?.Report("正在核对基准版本并补齐未变文件");
            Rebuild(source,work,Current,build.Version,ct);
        }
        report?.Report("正在校验新版全部文件");
        string digest=Hash(Path.Combine(work,Table));
        var plan=VerifyPayload(work,build.Version,digest,true,true,ct);
        if(plan!=null)ReuseImages(source,work,plan,ct,report);
        return digest;
    }
}
