// SPDX-License-Identifier: AGPL-3.0-only
#nullable enable
using System;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;

namespace Tide;
internal sealed record AssetProgress(int Done,int Total,string Message);
internal sealed record AssetResult(bool Ready,int Missing,string Message);
internal static partial class FirstAssets
{
    // A build pins both the exact inventory and (only for a cleared release) the immutable art package or versioned set of original images.
    internal sealed record Source(string Manifest,string Url,string Archive,long Size) { internal Origin[]? Direct {get;init;} }
    internal sealed record Row(string Name,long Size,string Hash) {
        internal bool Image => Name.EndsWith(".png",StringComparison.Ordinal);
    }
    internal static readonly Source Channel=FirstAssetSource.Current();
    static readonly SemaphoreSlim Gate=new(1,1);
    internal static bool Needed(string root) => Channel.Manifest.Length!=0;
    internal static Task<AssetResult> PrepareAsync(string root,bool offline,string? localDirectory,
        IProgress<AssetProgress>? progress,CancellationToken ct) =>
        Task.Run(()=>Prepare(root,offline,localDirectory,progress,ct,Channel),ct);

    static void Check(bool ok){if(!ok)throw new InvalidDataException("资源未通过本版校验。");}
    static string Sum(Stream s){using var h=SHA256.Create();return Convert.ToHexString(h.ComputeHash(s)).ToLowerInvariant();}
    static string Sum(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    static bool Hash(string x)=>x.Length==64&&x.All(c=>c is >= 'a' and <= 'f' or >= '0' and <= '9');
    static void NoLinks(string path){
        for(string? p=path;p!=null;p=Path.GetDirectoryName(p)){
            try{Check((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0);}
            catch(FileNotFoundException){}
            catch(DirectoryNotFoundException){}
        }
    }
    static string Folder(string name){
        var p=Path.TrimEndingDirectorySeparator(Path.GetFullPath(name));
        Check(Path.IsPathFullyQualified(name)&&!p.StartsWith(@"\\",StringComparison.Ordinal));
        if(OperatingSystem.IsWindows())Check(new DriveInfo(Path.GetPathRoot(p)!).DriveType!=DriveType.Network);
        NoLinks(p);Check(Directory.Exists(p));return p;
    }
    static string FileAt(string root,string name){
        Check((name.StartsWith("data/",StringComparison.Ordinal)||name.StartsWith("vision/",StringComparison.Ordinal)) &&
            !name.Contains(':')&&!name.Contains('\\')&&name.Split('/').All(s=>s.Length>0&&!s.EndsWith('.')&&!s.EndsWith(' ')));
        var f=Path.GetFullPath(Path.Combine(root,name));
        Check(f.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase));
        return f;
    }
    internal static Row[] Rows(string root,Source src){
        var f=Path.Combine(root,"Bento.Resources.json");
        NoLinks(f);
        Check(Hash(src.Manifest)&&new FileInfo(f).Length is >0 and <=4194304);
        byte[] bytes=File.ReadAllBytes(f);
        Check(Sum(bytes)==src.Manifest);
        using var doc=JsonDocument.Parse(bytes);
        var rows=new List<Row>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var kv in doc.RootElement.GetProperty("files").EnumerateObject()){
            var r=new Row(kv.Name,kv.Value.GetProperty("bytes").GetInt64(),kv.Value.GetProperty("sha256").GetString()!);
            Check(seen.Add(r.Name)&&r.Size is >=0 and <=67108864&&Hash(r.Hash));
            FileAt(root,r.Name); rows.Add(r);
        }
        Check(rows.Count is >0 and <=10000&&rows.Count==doc.RootElement.GetProperty("count").GetInt32());
        return rows.ToArray();
    }
    static bool Valid(string path, Row r){
        if(!File.Exists(path)||new FileInfo(path).Length!=r.Size)return false;
        using var fs=File.OpenRead(path);return Sum(fs)==r.Hash;
    }
    static Dictionary<string,string> Find(string root,Row[] rows,List<Row> missing,CancellationToken ct){
        var seen=new Dictionary<string,string>();var dirs=new HashSet<string>();
        NoLinks(root);
        foreach(var r in rows){
            ct.ThrowIfCancellationRequested();
            var p=FileAt(root,r.Name);var parent=Path.GetDirectoryName(p)!;
            if(dirs.Add(parent))NoLinks(parent);
            try{Check((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0);}
            catch(FileNotFoundException){missing.Add(r);continue;}
            catch(DirectoryNotFoundException){missing.Add(r);continue;}
            if(!Valid(p,r))missing.Add(r);else if(r.Image)seen.TryAdd(r.Hash,p);
        }
        return seen;
    }
    static void Import(string other,Row[] rows,Dictionary<string,string> files,HashSet<string> need,CancellationToken ct){
        var checkedDirs=new HashSet<string>();
        foreach(var r in rows.Where(r=>r.Image&&need.Contains(r.Hash)&&!files.ContainsKey(r.Hash))){
            ct.ThrowIfCancellationRequested();var path=FileAt(other,r.Name);
            if(checkedDirs.Add(Path.GetDirectoryName(path)!))NoLinks(Path.GetDirectoryName(path)!);
            if(!File.Exists(path))continue;
            Check((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0);
            if(Valid(path,r))files[r.Hash]=path;
        }
    }
    internal static async Task<AssetResult> Prepare(string root,bool offline,string? localDirectory,IProgress<AssetProgress>? progress,CancellationToken ct,Source src){
        int count=-1;await Gate.WaitAsync(ct).ConfigureAwait(false);
        try{
            root=Folder(root);
            progress?.Report(new(0,0,"正在核对四主题图鉴、识图资料与模型"));
            var rows=Rows(root,src);
            var missing=new List<Row>();
            var have=Find(root,rows,missing,ct);count=missing.Count;
            if(count==0)return new(true,0,"四主题资源已就绪");
            if(missing.Any(r=>!r.Image))return new(false,count,"模型或程序资料不完整，请重新解压同版本完整包。");
            var need=missing.Select(r=>r.Hash).ToHashSet();
            if(!string.IsNullOrWhiteSpace(localDirectory))Import(Folder(localDirectory),rows,have,need,ct);
            int unresolved=missing.Count(r=>!have.ContainsKey(r.Hash));
            if(unresolved!=0){
                if(!string.IsNullOrWhiteSpace(localDirectory))
                    return new(false,unresolved,"所选目录未能补齐本版图片。请选择含 data 和 vision 的完整目录。");
                if(offline)return new(false,unresolved,"严格离线，本次未联网。可选择本机完整资源目录。");
                if(src.Url.Length==0&&src.Direct is not { Length:>0 })return new(false,unresolved,"本版未配置图片下载源。请选择本机完整资源目录。");
            }
            string stage=Path.Combine(root,".bento-prep-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try{
                NoLinks(stage);
                if(unresolved>0&&src.Direct is {Length:>0}){
                    Check(src.Url.Length==0&&src.Archive.Length==0&&src.Size==0);
                    await PullOrigins(src,rows,stage,need,have,progress,ct).ConfigureAwait(false);
                }else if(unresolved>0){
                    var archive=await Fetch(src,progress,ct).ConfigureAwait(false);
                    try{Unpack(archive,stage,rows,need,have,ct);}
                    finally{archive.Dispose();}
                }
                Check(need.All(k=>have.ContainsKey(k)));
                var work=new List<(string file,string ready,string backup)>();
                for(int i=0;i<count;i++){
                    ct.ThrowIfCancellationRequested();
                    var r=missing[i];string path=FileAt(root,r.Name);
                    var tmp=Path.Combine(stage,"new-"+i);
                    NoLinks(have[r.Hash]);File.Copy(have[r.Hash],tmp);
                    Check(Valid(tmp,r));
                    work.Add((path,tmp,Path.Combine(stage,"old-"+i)));
                    if(i%48==0||i+1==count)progress?.Report(new(i+1,count,"正在核对并准备本机图片"));
                }
                ct.ThrowIfCancellationRequested();
                // No cancellation in the short commit. Never install a partially verified download.
                var committed=new List<(string file,string? backup)>();
                try{
                    foreach(var w in work){
                        NoLinks(w.file);
                        var dir=Path.GetDirectoryName(w.file)!;
                        Directory.CreateDirectory(dir);
                        if(File.Exists(w.file)){
                            File.Replace(w.ready,w.file,w.backup);
                            committed.Add((w.file,w.backup));
                        }else{
                            File.Move(w.ready,w.file);
                            committed.Add((w.file,null));
                        }
                    }
                    var bad=new List<Row>();Find(root,rows,bad,CancellationToken.None);Check(bad.Count==0);
                }catch{
                    for(int j=committed.Count-1;j>=0;j--){
                        var c=committed[j];NoLinks(c.file);
                        if(c.backup!=null)File.Move(c.backup,c.file,true);
                        else File.Delete(c.file);
                    }
                    throw;
                }
                foreach(var c in committed)if(c.backup!=null)File.Delete(c.backup);
                if(src.Direct!=null)ClearOriginCache(src,need);
                return new(true,0,"资源已补齐，四个主题通过校验");
            }finally{
                // Leave rollback files intact if an external file lock prevented recovery.
                try{
                    NoLinks(stage);
                    foreach(var f in Directory.EnumerateFiles(stage))if(!Path.GetFileName(f).StartsWith("old-",StringComparison.Ordinal))File.Delete(f);
                    if(!Directory.EnumerateFileSystemEntries(stage).Any())Directory.Delete(stage);
                }catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
            }
        }catch(OperationCanceledException)when(ct.IsCancellationRequested){throw;}
        catch(Exception e)when(e is IOException or HttpRequestException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException or OperationCanceledException or InvalidOperationException){
            return new(false,Math.Max(1,count),"资源未就绪。请检查磁盘、下载来源和版本，或选择本机完整目录。");
        }finally{Gate.Release();}
    }

    static void Unpack(Stream stream,string temp,Row[] rows,HashSet<string> need,Dictionary<string,string> have,CancellationToken ct){
        using var zip=new ZipArchive(stream,ZipArchiveMode.Read,true);
        var accepted=rows.Where(r=>r.Image).GroupBy(r=>r.Hash).ToDictionary(g=>g.Key+".png",g=>g.First());
        Check(zip.Entries.Count is >0 and <=4096);
        foreach(var e in zip.Entries){
            ct.ThrowIfCancellationRequested();
            Check(accepted.Remove(e.FullName,out var row)&&e.Length==row!.Size);
            if(!need.Contains(row!.Hash)||have.ContainsKey(row.Hash))continue;
            var p=Path.Combine(temp,row.Hash+".png");
            using(var entry=e.Open()){
                byte[] data=new byte[checked((int)row.Size)];int pos=0;
                while(pos<data.Length){var n=entry.Read(data,pos,data.Length-pos);Check(n>0);pos+=n;}
                Check(entry.ReadByte()==-1&&Sum(data)==row.Hash);
                using var f=new FileStream(p,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                f.Write(data,0,data.Length);
            }
            have[row.Hash]=p;
        }
    }

    static async Task<Stream> Fetch(Source src,IProgress<AssetProgress>? progress,CancellationToken ct){
        Check(Hash(src.Archive)&&src.Size is >0 and <=268435456);
        var url=new Uri(src.Url,UriKind.Absolute);
        bool valid=url.Scheme==Uri.UriSchemeHttps;
#if BENTO_ASSET_LOOPBACK
        valid=valid||(url.Scheme=="http"&&url.Host=="127.0.0.1");
#endif
        Check(valid&&url.UserInfo.Length==0&&url.Query.Length==0&&url.Fragment.Length==0);
        string cache=Path.Combine(Path.GetTempPath(),"CeobeBento-asset-"+src.Archive+".part");
        NoLinks(cache);
        using var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false,AutomaticDecompression=DecompressionMethods.None};
        using var http=new HttpClient(handler){Timeout=TimeSpan.FromMinutes(4)};
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(6));var token=timeout.Token;
        var data=new MemoryStream((int)src.Size);
        try{
            if(File.Exists(cache)){
                using var old=new FileStream(cache,FileMode.Open,FileAccess.Read,FileShare.Read);
                if(old.Length>0&&old.Length<src.Size)old.CopyTo(data);
            }
            using var req=new HttpRequestMessage(HttpMethod.Get,url);
            if(data.Length>0)req.Headers.Range=new RangeHeaderValue(data.Length,null);
            using var resp=await http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
            if(resp.StatusCode==HttpStatusCode.OK){data.SetLength(0);data.Position=0;}
            else{
                var rg=resp.Content.Headers.ContentRange;
                Check(resp.StatusCode==HttpStatusCode.PartialContent&&data.Length>0&&rg?.From==data.Length&&rg.To==src.Size-1&&rg.Length==src.Size);
            }
            Check(resp.Content.Headers.ContentLength==src.Size-data.Length);
            var block=new byte[65536];long next=0;
            try{
                using var net=await resp.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                while(data.Length<src.Size){
                    int n=await net.ReadAsync(block.AsMemory(0,(int)Math.Min(block.Length,src.Size-data.Length)),token).ConfigureAwait(false);
                    if(n==0)throw new IOException("下载中断");
                    data.Write(block,0,n);
                    if(data.Length>=next||data.Length==src.Size){
                        progress?.Report(new((int)data.Length,(int)src.Size,"正在下载本版图像资源"));
                        next=data.Length+1048576;
                    }
                }
            }catch(Exception e)when(e is IOException or HttpRequestException or OperationCanceledException){
                if(data.Length>0&&data.Length<src.Size){
                    string pending=cache+"."+Guid.NewGuid().ToString("N");
                    try{
                        using(var f=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None))data.WriteTo(f);
                        File.Move(pending,cache,true);
                    }finally{if(File.Exists(pending))File.Delete(pending);}
                }
                throw;
            }
            NoLinks(cache);File.Delete(cache);
            data.Position=0;Check(Sum(data)==src.Archive);data.Position=0;
            return data;
        }catch{data.Dispose();throw;}
    }
}
