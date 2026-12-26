// SPDX-License-Identifier: AGPL-3.0-only
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Tide;
internal static partial class FirstAssets {
    internal sealed record Origin(string Hash,string Address);
    // All addresses are built into this version, never read from a file in the install directory.
    static Uri Address(Origin pin) {
        Uri u=new(pin.Address,UriKind.Absolute);
        bool valid=u.Scheme==Uri.UriSchemeHttps&&u.IsDefaultPort&&!u.IsLoopback&&u.HostNameType==UriHostNameType.Dns;
#if BENTO_ASSET_LOOPBACK
        valid=u.Scheme==Uri.UriSchemeHttp&&u.Host=="127.0.0.1";
#endif
        Check(valid&&u.AbsolutePath.EndsWith(".png",StringComparison.OrdinalIgnoreCase)
            &&u.UserInfo.Length==0&&u.Fragment.Length==0
            &&(u.Query.Length==0||(u.Host=="media.prts.wiki"&&u.Query.StartsWith("?v=",StringComparison.Ordinal)
            &&u.Query.Length==34&&u.Query.Skip(3).All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'z'))));
        return u;
    }
    static async Task PullOrigins(Source src, Row[] rows, string stage, HashSet<string> need,
       Dictionary<string,string> have,IProgress<AssetProgress>? progress,CancellationToken ct) {
        var targets=rows.Where(r=>r.Image).GroupBy(r=>r.Hash).ToDictionary(g=>g.Key,g=>g.First());
        var pins=new Dictionary<string,Uri>(StringComparer.Ordinal);
        var unique=new HashSet<string>(StringComparer.Ordinal);
        foreach(var item in src.Direct!) {
            Check(targets.ContainsKey(item.Hash)&&Hash(item.Hash));
            var uri=Address(item);
            Check(pins.TryAdd(item.Hash,uri)&&unique.Add(uri.AbsoluteUri));
        }
        // Never begin a partial, unusable installation.
        var todo=need.Where(h=>!have.ContainsKey(h)).OrderBy(h=>h,StringComparer.Ordinal).ToArray();
        Check(todo.Length>0&&todo.All(pins.ContainsKey));
        var cache=Path.Combine(Path.GetTempPath(),"CeobeBento-Image-"+src.Manifest);
        NoLinks(cache);Directory.CreateDirectory(cache);NoLinks(cache);
        using var handler=new HttpClientHandler {
            AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false,
            AutomaticDecompression=DecompressionMethods.None,MaxConnectionsPerServer=1,
            MaxResponseHeadersLength=32
        };
#if BENTO_ASSET_LOOPBACK
        handler.UseProxy=false;
#endif
        using var http=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(35)};
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Ceobe-Bento/0.36.0");
        int count=0;
        var timer=System.Diagnostics.Stopwatch.StartNew();
        var last=new Dictionary<string,long>();
        foreach(var hash in todo) {
            ct.ThrowIfCancellationRequested();
            var uri=pins[hash];var row=targets[hash];
            var file=Path.Combine(cache,hash+".png");
            NoLinks(file);
            if(!Valid(file,row)) {
#if !BENTO_ASSET_LOOPBACK
                if(last.TryGetValue(uri.Host,out long previous)) {
                    long remain=previous+500-timer.ElapsedMilliseconds;
                    if(remain>0)await Task.Delay((int)remain,ct).ConfigureAwait(false);
                }
                last[uri.Host]=timer.ElapsedMilliseconds;
#endif
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(80));var token=timeout.Token;
                using var msg=new HttpRequestMessage(HttpMethod.Get,uri);
                using var resp=await http.SendAsync(msg,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
                // No automatic retries, no redirects or mixed response bodies. Exact digest is mandatory.
                var type=resp.Content.Headers.ContentType?.MediaType?.ToLowerInvariant();
                Check(resp.StatusCode==HttpStatusCode.OK&&resp.Content.Headers.ContentEncoding.Count==0
                    &&(type==null||type=="image/png"||type=="application/octet-stream")
                    &&(resp.Content.Headers.ContentLength is not long n||n==row.Size));
                using var body=await resp.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                byte[] data=new byte[checked((int)row.Size+1)];
                int pos=0;
                while(pos<data.Length){
                    var nr=await body.ReadAsync(data.AsMemory(pos,data.Length-pos),token).ConfigureAwait(false);
                    if(nr==0)break;
                    pos+=nr;
                }
                Check(pos==row.Size&&pos>=8&&data[0]==137&&data[1]==80&&data[2]==78&&data[3]==71);
                using(var captured=new MemoryStream(data,0,pos,false))Check(Sum(captured)==hash);
                var pending=file+"."+Guid.NewGuid().ToString("N");
                try{
                    using(var output=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                        await output.WriteAsync(data.AsMemory(0,pos),token).ConfigureAwait(false);
                    ct.ThrowIfCancellationRequested();NoLinks(file);File.Move(pending,file,true);
                }finally{if(File.Exists(pending))File.Delete(pending);}
            }
            var local=Path.Combine(stage,hash+".png");
            NoLinks(file);File.Copy(file,local,false);
            Check(Valid(local,row));have[hash]=local;
            ++count;
            if(count==1||count==todo.Length||count%8==0)
                progress?.Report(new(count,todo.Length,"正在逐张核对并下载本版图片"));
        }
    }
    static void ClearOriginCache(Source src,IEnumerable<string> hashes) {
        // Only our verified files. Ignore occupied files and never delete unrelated content.
        try {
            var folder=Path.Combine(Path.GetTempPath(),"CeobeBento-Image-"+src.Manifest);
            NoLinks(folder);
            if(!Directory.Exists(folder))return;
            foreach(var h in hashes) {
                if(!Hash(h))continue;
                var f=Path.Combine(folder,h+".png");NoLinks(f);
                if(File.Exists(f))File.Delete(f);
            }
            if(!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder);
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or InvalidDataException){}
    }
}
