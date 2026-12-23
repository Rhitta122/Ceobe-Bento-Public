using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;

namespace Tide;
internal static partial class BentoReleases {
    internal static Build? Match(Build? full,string path)=>MatchesAsset(full?.Patch,path)?full!.Patch:MatchesAsset(full,path)?full:null;
    static long Id(JsonElement asset)=>asset.TryGetProperty("id",out var p)&&p.TryGetInt64(out var id)&&id>0?id:0;
    static Build AttachDelta(Build full,JsonElement release,JsonElement asset,string repo){
        string name=DeltaName(Current,full.Version);
        var list=release.GetProperty("assets").EnumerateArray().Where(a=>Str(a,"name")==name).Take(2).ToList();
        string notes=Str(release,"body").Trim();
        full=full with{AssetId=Id(asset),Notes=notes.Length<=340?notes:notes[..340]+"…"};
        if(list.Count!=1)return full;
        var x=list[0];var digest=Str(x,"digest");
        if(Str(x,"state")!="uploaded"||!digest.StartsWith("sha256:",StringComparison.Ordinal)||!TrustedDigest(digest[7..])||
           !x.TryGetProperty("size",out var size)||size.ValueKind!=JsonValueKind.Number||!size.TryGetInt64(out long bytes)||bytes<=0||bytes>=full.Bytes||
           !Uri.TryCreate(Str(x,"browser_download_url"),UriKind.Absolute,out var url)||!Allowed(url,0)||url.Host!="github.com"||url.Query!=""||
           url.AbsolutePath!=$"/{repo}/releases/download/v{full.Version}/{name}")return full;
        return full with{Patch=new Build(full.Version,Names[0],url,bytes,digest[7..]){IsDelta=true,AssetId=Id(x)}};
    }
    internal static bool ValidAccess(string token)=>token.Length==0||System.Text.RegularExpressions.Regex.IsMatch(token,@"\Agithub_pat_[A-Za-z0-9_]{20,220}\z");
    static void Authorize(HttpRequestMessage req,string token){
        if(token.Length==0)return;
        Ensure(ValidAccess(token)&&req.RequestUri is Uri uri&&Secure(uri)&&uri.Host=="api.github.com"&&
            uri.AbsolutePath.StartsWith("/repos/"+Repository+"/releases",StringComparison.Ordinal));
        req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
    }
    internal static string NetworkHint(HttpRequestException e)=>e.StatusCode switch{
        HttpStatusCode.NotFound=>"找不到发布记录或没有仓库权限。私有仓库请用只读令牌检查，或登录 GitHub 后拖入更新包。",
        HttpStatusCode.Unauthorized=>"GitHub 授权无效或已过期。请重新授权，或使用本地包。",
        HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests=>"访问受限。请检查仓库权限或稍后再试。",
        _=>"连接中断。可重新下载以续传，或选择本地包。"
    };
    internal static async Task Transfer(HttpClient http,Build file,FileStream to,string token,IProgress<string>? progress,CancellationToken ct,IProgress<double>? meter=null){
        int source=Array.IndexOf(Names,file.Source);
        Ensure(source>=0&&file.Url!=null&&Allowed(file.Url,source)&&TrustedDigest(file.Digest)&&file.Bytes>0&&file.Bytes<=Max);
        bool auth=source==0&&token!="";
        Ensure(!auth||file.AssetId>0);
        var link=auth?new Uri($"https://api.github.com/repos/{Repository}/releases/assets/{file.AssetId}"):file.Url!;
        if(to.Length>=file.Bytes)to.SetLength(0);
        to.Position=to.Length;
        for(int hop=0;hop<5;hop++){
            using var q=new HttpRequestMessage(HttpMethod.Get,link);
            if(auth&&hop==0){
                Authorize(q,token);q.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
            }else Ensure(Allowed(link,source));
            if(to.Position!=0)q.Headers.Range=new RangeHeaderValue(to.Position,null);
            using var response=await http.SendAsync(q,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false);
            if((int)response.StatusCode is >=300 and <400&&response.Headers.Location!=null){
                link=new Uri(link,response.Headers.Location);continue;
            }
            if(response.StatusCode==HttpStatusCode.RequestedRangeNotSatisfiable&&to.Position>0){to.SetLength(0);to.Position=0;throw new IOException("Range rejected");}
            response.EnsureSuccessStatusCode();
            if(response.StatusCode==HttpStatusCode.PartialContent){
                var r=response.Content.Headers.ContentRange;
                Ensure(r!=null&&r.Unit=="bytes"&&r.From==to.Position&&r.To==file.Bytes-1&&r.Length==file.Bytes);
            }else {Ensure(response.StatusCode==HttpStatusCode.OK);to.SetLength(0);to.Position=0;}
            var offset=to.Position;
            if(response.Content.Headers.ContentLength is long length)Ensure(length==file.Bytes-offset);
            using var input=await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            var watch=Stopwatch.StartNew();long last=-300;
            var buffer=new byte[81920];int count;
            while((count=await input.ReadAsync(buffer,ct).ConfigureAwait(false))>0){
                Ensure(to.Position+count<=file.Bytes);
                await to.WriteAsync(buffer.AsMemory(0,count),ct).ConfigureAwait(false);
                if(watch.ElapsedMilliseconds-last>=300||to.Position==file.Bytes){
                    meter?.Report(100d*to.Position/file.Bytes);
                    last=watch.ElapsedMilliseconds;var rate=(to.Position-offset)/Math.Max(0.1,watch.Elapsed.TotalSeconds);
                    progress?.Report($"{(file.IsDelta?"增量":"完整")}包   {100d*to.Position/file.Bytes:0}%   ·   {to.Position/1048576d:0.0} / {file.Bytes/1048576d:0.0} MiB   ·   {rate/1048576d:0.00} MiB/s   ·   约 {(file.Bytes-to.Position)/Math.Max(1,rate):0} 秒");
                }
            }
            if(to.Position!=file.Bytes)throw new EndOfStreamException();
            return;
        }
        throw new InvalidDataException();
    }
    internal static async Task<string> Download(Build file,string token,string directory,IProgress<string>? progress,CancellationToken ct,IProgress<double>? meter=null){
        Ensure(TrustedDigest(file.Digest));Local(directory);
        var temp=Path.Combine(directory,file.Digest.ToLowerInvariant()+".part");
        if(File.Exists(temp))Local(temp);
        using var http=Client();
        try{
            using var stream=new FileStream(temp,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,81920,true);
            await Transfer(http,file,stream,token,progress,ct,meter).ConfigureAwait(false);
        }catch(InvalidDataException){File.Delete(temp);throw;}
        return temp;
    }
}
