// SPDX-License-Identifier: AGPL-3.0-only
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Threading;

namespace Tide;

internal static partial class BentoReleases
{
    const string Inventory="Bento.Resources.json";
    const string ImagePlan="Tide.FirstAssets.v1.json";

    const string ReaderPlan="Tide.FirstAssets.inputs.json";

    // These scripts belong to the program. They are deliberately not in the
    // art manifest. Do not treat a missing recognizer as an importable picture.
    static void CheckReaders(Stream stream,Func<string,string> expected)
    {
        using var doc=JsonDocument.Parse(stream);
        var scripts=doc.RootElement.GetProperty("visionScripts");
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var row in scripts.EnumerateObject()){
            Ensure(names.Add(row.Name)&&row.Name.StartsWith("vision/",StringComparison.Ordinal)
                &&row.Name.EndsWith(".py",StringComparison.Ordinal)&&names.Count<=512);
            string digest=row.Value.GetString()??"";
            Ensure(TrustedDigest(digest)&&Same(expected(row.Name),digest));
        }
        Ensure(names.Contains("vision/scan.py"));
    }

    internal static void CheckReaders(string root)
    {
        if(!Path.IsPathFullyQualified(root)||root.StartsWith(@"\\",StringComparison.Ordinal)
            ||new DriveInfo(Path.GetPathRoot(root)!).DriveType==DriveType.Network)
            throw new InvalidDataException();
        using var plan=typeof(AssetStartup).Assembly.GetManifestResourceStream(ReaderPlan)??throw new InvalidDataException();
        CheckReaders(plan,k=>Hash(SafeFile(root,k)));
    }

    internal static void CheckInventory(string root)
    {
        // AppContext.BaseDirectory includes a trailing separator; FileAt adds its own.
        CheckReaders(root);
        root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        foreach(var row in FirstAssets.Rows(root,FirstAssets.Channel)){
            var path=SafeFile(root,row.Name);
            Ensure(new FileInfo(path).Length==row.Size&&Same(Hash(path),row.Hash));
        }
    }

    // Only the executable in the checked target can declare a split package.
    // Inspect the manifest through PE metadata. Never load or run the new assembly here.
    static bool HasAssetPlan(string root,Dictionary<string,string> hashes,out HashSet<string> retained)
    {
        retained=new(StringComparer.Ordinal);
        string dll=SafeFile(root,"Tide.dll");
        Ensure(hashes.TryGetValue("Tide.dll",out var expected)&&Same(Hash(dll),expected));
        using var input=File.OpenRead(dll);
        using var pe=new PEReader(input);
        var md=pe.GetMetadataReader();
        byte[]? Embedded(string name){
            var tags=md.ManifestResources.Select(md.GetManifestResource)
                .Where(a=>md.GetString(a.Name)==name).ToArray();
            if(tags.Length==0)return null;
            Ensure(tags.Length==1&&tags[0].Implementation.IsNil&&pe.PEHeaders.CorHeader!=null);
            var table=pe.PEHeaders.CorHeader!.ResourcesDirectory;
            var offset=checked((int)tags[0].Offset);
            Ensure(offset>=0&&offset<=table.Size-4);
            var bytes=pe.GetSectionData(table.RelativeVirtualAddress).GetReader(offset,table.Size-offset);
            int size=bytes.ReadInt32();
            Ensure(size is >0 and <=4194304&&size<=bytes.RemainingBytes);
            return bytes.ReadBytes(size);
        }
        var plan=Embedded(ImagePlan);
        if(plan==null)return false;
        var digest=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(plan));
        Ensure(hashes.TryGetValue(Inventory,out var expectedPlan)&&Same(digest,expectedPlan));
        using var readers=new MemoryStream(Embedded(ReaderPlan)??throw new InvalidDataException(),false);
        CheckReaders(readers,k=>hashes.TryGetValue(k,out var h)?h:"");
        readers.Position=0;
        using var doc=JsonDocument.Parse(readers);
        // The permitted split is part of the target assembly, never a loose file.
        // An older zero-image plan has no firstRunIncluded field.
        if(doc.RootElement.TryGetProperty("firstRunIncluded",out var kept)){
            Ensure(kept.ValueKind==JsonValueKind.Object);
            foreach(var row in kept.EnumerateObject()){
                Ensure(retained.Add(row.Name)&&row.Name.EndsWith(".png",StringComparison.Ordinal));
                var wanted=row.Value.GetString()??"";
                Ensure(TrustedDigest(wanted)&&hashes.TryGetValue(row.Name,out var h)&&Same(h,wanted));
            }
        }
        return true;
    }

    // SHA256SUMS describes shipped bytes and remains unchanged after first launch.
    // The inventory is either complete or has exactly the declared set of deferred images.
    // No model, strategy, script or other file may take the second path.
    static Dictionary<string,FirstAssets.Row>? ValidateDistribution(string root,Dictionary<string,string> hashes)
    {
        var files=hashes.Keys.ToHashSet(StringComparer.Ordinal);
        if(!HasAssetPlan(root,hashes,out var retained)){
            Ensure(PlayerAssets(files));
            return null;
        }
        var rows=FirstAssets.Rows(root,LocalPlan(hashes));
        var absent=new Dictionary<string,FirstAssets.Row>(StringComparer.Ordinal);
        var images=new HashSet<string>(StringComparer.Ordinal);
        foreach(var row in rows){
            if(row.Image)Ensure(images.Add(row.Name));
            if(files.Contains(row.Name)){
                Ensure(Same(hashes[row.Name],row.Hash));
                continue;
            }
            Ensure(row.Image&&absent.TryAdd(row.Name,row));
        }
        Ensure(retained.IsSubsetOf(images));
        var included=files.Where(s=>s.EndsWith(".png",StringComparison.OrdinalIgnoreCase));
        Ensure((absent.Count==0?images:retained).SetEquals(included));
        files.UnionWith(absent.Keys);
        Ensure(PlayerAssets(files));
        return absent.Count==0?null:absent;
    }

    static FirstAssets.Source LocalPlan(Dictionary<string,string> rows)=>
        new(rows[Inventory].ToLowerInvariant(),"","",0L);

    static void CheckPrepared(string root,Dictionary<string,string> extras,
        Dictionary<string,FirstAssets.Row>? plan,CancellationToken ct)
    {
        if(extras.Count==0)return;
        Ensure(plan!=null);
        foreach(var name in extras.Keys){
            ct.ThrowIfCancellationRequested();
            if(!plan!.TryGetValue(name,out var row))throw new InvalidDataException();
            string path=SafeFile(root,name);
            Ensure(new FileInfo(path).Length==row.Size&&Same(Hash(path),row.Hash));
        }
    }

    static void ReuseImages(string source,string target,FirstAssets.Source plan,CancellationToken ct,IProgress<string>? report)
    {
        // VerifyInstalled already checked the exact embedded inventory. Import only
        // prior images with matching content; a partial source never becomes a full install.
        report?.Report("正在核对原版本可复用的图片");
        var result=Task.Run(()=>FirstAssets.Prepare(target,true,source,null,ct,plan),ct).GetAwaiter().GetResult();
        ct.ThrowIfCancellationRequested();
        if(!AssetStartup.Complete(result))report?.Report("新版首次启动时将继续核对并补齐图片。");
    }
}
