using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
namespace Tide;

// Format 1 is text only. Format 2 also admits specifically enumerated data files.
// A release is trusted by its pinned signer AND repository, including offline.
internal sealed class Pantry {
    internal sealed record Pref(string Repo="",string Pin="",bool Auto=false);
    internal sealed record Envelope(string Body,string Key,string Signature);
    internal sealed record Part(string Kind,string Theme,string Hash,int Size);
    internal sealed record Index(int Format,string Repo,string Version,string Min,string Max,string Changes,Part[] Packs,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]string? Snapshot=null);
    internal sealed record Entry(string Id,string Text,int[]? Weights=null);
    internal sealed record Pack(string Kind,string Theme,Entry[] Rows);
    sealed record State(string Active="",string Previous="",string Pending="",string High="",bool Paused=false,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]bool Reset=false);
    internal sealed record View(Index Meta,Dictionary<(string,string,string),Entry> Data){
        internal readonly Dictionary<string,ModelResources.Asset> Files=new(StringComparer.Ordinal);
        internal bool Cold=>Meta.Packs.Any(ResourceSource.Special);
    }
    internal sealed record Plan(byte[] Manifest,Index Meta,Part[] Changed);
    internal static readonly string[] Kinds={"operator","relic","map","enemy","guide","model"};
    internal static readonly string[] Themes={"sami","sarkaz","sui","blackflow"};
    internal static readonly JsonSerializerOptions Json=new(){MaxDepth=10};
    const int MaxManifest=65536,MaxPart=8388608;
    readonly string root;
    readonly Version client;
    readonly Func<bool> network;
    readonly Func<Uri,int,CancellationToken,Task<byte[]>> fetch;
    internal Pref Source{get;private set;}=new();
    State state=new();
    string restoreId="";
    internal View? Current{get;private set;}
    internal bool Pending=>state.Pending!=""||state.Reset;
    internal bool Cold=>Current?.Cold==true||pendingCold;
    bool pendingCold;
    internal bool Bundled(Plan plan)=>Current==null&&!Pending&&plan.Changed.Length==0&&plan.Meta.Packs.All(ResourceSource.IsFile)
        &&plan.Meta.Packs.All(x=>BuiltIn(x));
    internal bool Same(Plan plan)=>state.Active==Sum(plan.Manifest)||state.Pending==Sum(plan.Manifest);
    internal bool Previous=>state.Previous!="";
    internal bool Paused=>state.Paused;
    internal bool Recovered{get;private set;}
    internal string Text(string theme,string kind,string id)=>Current!=null&&Current.Data.TryGetValue((theme,kind,id),out var line)?line.Text:"";
    internal string Prediction(string theme,string id,int floor,int members){
        if(Current==null||!Current.Data.TryGetValue((theme,"model",id),out var row)||row.Weights is not {Length:3} w)return "";
        int margin=w[0]+w[1]*Math.Clamp(floor,0,10)+w[2]*Math.Clamp(members,0,60);
        return margin>0?"条件提示 · "+row.Text:"";
    }
    internal static void Guard(bool pass){if(!pass)throw new InvalidDataException("资源来源、格式或校验不符");}
    static bool Hash(string? s)=>s!=null&&Regex.IsMatch(s,@"\A[a-f0-9]{64}\z");
    internal static string Sum(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    static void Repo(string s)=>Guard(s!=null&&Regex.IsMatch(s,@"\A[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9_][A-Za-z0-9_.-]{0,99}\z")&&!s.Contains(".."));
    static Version Ver(string s){
        var v=Version.Parse(s);Guard(v.Build>=0&&v.Revision<0&&v.ToString()==s);return v;
    }
    static void Plain(string s,int max)=>Guard(!string.IsNullOrWhiteSpace(s)&&s.Length<=max&&!s.Any(char.IsControl)&&
        !s.Contains('<')&&!s.Contains('>')&&!s.Contains("://")&&!s.Contains('\u202e'));
    internal static T Decode<T>(byte[] b) where T:class {
        // Reject duplicate, unexpected and case-confusable keys by requiring
        // the same canonical JSON as the official packer.
        var v=JsonSerializer.Deserialize<T>(b,Json)??throw new InvalidDataException();
        Guard(b.SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(v,Json)));return v;
    }
    internal static Index Verify(byte[] raw,Pref pref,Version client){
        Guard(raw.Length<=MaxManifest&&Hash(pref.Pin));Repo(pref.Repo);
        var envelope=Decode<Envelope>(raw);
        var key=Convert.FromBase64String(envelope.Key);
        var bytes=Convert.FromBase64String(envelope.Body);
        Guard(Sum(key)==pref.Pin);
        using var ec=ECDsa.Create();ec.ImportSubjectPublicKeyInfo(key,out int used);
        Guard(used==key.Length&&ec.KeySize==256&&ec.VerifyData(bytes,Convert.FromBase64String(envelope.Signature),HashAlgorithmName.SHA256));
        var idx=Decode<Index>(bytes);
        Guard(idx.Repo==pref.Repo&&idx.Format is 1 or 2&&Ver(idx.Min)<=client&&client<=Ver(idx.Max));
        Ver(idx.Version);Plain(idx.Changes,460);
        Guard(idx.Packs.Length>0&&idx.Packs.Length<=(idx.Format==1?24:60)&&idx.Packs.Sum(p=>(long)p.Size)<=(idx.Format==1?16:48)*1024*1024);
        if(idx.Format==2)Guard(pref.Repo==ResourceSource.Repo&&pref.Pin==ResourceSource.Pin);
        if(idx.Snapshot!=null)Guard(idx.Format==2&&Regex.IsMatch(idx.Snapshot,@"\A[a-f0-9]{40}\z"));
        var seen=new HashSet<(string,string)>();
        foreach(var p in idx.Packs)Guard(p.Size>0&&p.Size<=(idx.Format==2&&ResourceSource.IsFile(p)?MaxPart:2097152)&&Hash(p.Hash)&&Themes.Contains(p.Theme)&&(Kinds.Contains(p.Kind)||idx.Format==2&&ResourceSource.Special(p))&&seen.Add((p.Theme,p.Kind)));
        return idx;
    }
    internal static Pack Check(Part p,byte[] raw){
        Guard(raw.Length==p.Size&&Sum(raw)==p.Hash);
        if(ResourceSource.IsFile(p)){ModelResources.Check(p,raw);return new(p.Kind,p.Theme,Array.Empty<Entry>());}
        var x=Decode<Pack>(raw);
        Guard(x.Kind==p.Kind&&x.Theme==p.Theme&&x.Rows.Length is >0 and <=6000);
        var seen=new HashSet<string>();
        foreach(var r in x.Rows){
            Plain(r.Id,96);Plain(r.Text,350);Guard(seen.Add(r.Id));
            Guard(p.Kind=="model"||ResourceSource.Ranking(p.Kind)?r.Weights is {Length:3} weights&&weights.All(v=>v is >=-100 and <=100):r.Weights==null);
        }
        return x;
    }
    static void SafeDirectory(string path){
        for(var p=new DirectoryInfo(path);p!=null;p=p.Parent)
            if(p.Exists)Guard((p.Attributes&FileAttributes.ReparsePoint)==0);
    }
    string FileFor(string leaf){
        Guard(Path.GetFileName(leaf)==leaf);
        SafeDirectory(root);
        var f=Path.Combine(root,leaf);
        if(File.Exists(f))Guard((File.GetAttributes(f)&FileAttributes.ReparsePoint)==0);
        return f;
    }
    static byte[] Local(string f,int limit){
        using var input=File.OpenRead(f);
        Guard(input.Length>0&&input.Length<=limit);
        return Read(input,(int)input.Length);
    }
    static byte[] Read(Stream input,int length){
        byte[] b=new byte[length];int pos=0;
        while(pos<length){int n=input.Read(b,pos,length-pos);Guard(n>0);pos+=n;}
        Guard(input.ReadByte()==-1);return b;
    }
    void Put(string leaf,byte[] b){
        string f=FileFor(leaf);Directory.CreateDirectory(root);SafeDirectory(root);
        string tmp=FileFor(Guid.NewGuid().ToString("N")+".tmp");
        using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            output.Write(b);output.Flush(true);
        }
        File.Move(tmp,f,true);
    }
    void Save(State s){Put("state.json",JsonSerializer.SerializeToUtf8Bytes(s));state=s;}
    internal Pantry(string folder,Version version,Func<bool> allowed,Func<Uri,int,CancellationToken,Task<byte[]>>? get=null,Pref? official=null){
        Source=official??new();
        root=Path.GetFullPath(folder);client=version;network=allowed;fetch=get??Download;
        try{
            if(File.Exists(FileFor("source.json"))){
                var pref=Decode<Pref>(Local(FileFor("source.json"),4096));
                Repo(pref.Repo);Guard(Hash(pref.Pin));Source=pref;
            }
            if(File.Exists(FileFor("state.json"))){
                var saved=Decode<State>(Local(FileFor("state.json"),4096));
                Guard(new[]{saved.Active,saved.Previous,saved.Pending}.All(id=>id==""||Hash(id)));
                if(saved.High!="")Ver(saved.High);
                state=saved;
            }
            if(state.Active!="")Current=Open(state.Active);
            if(state.Pending!=""){
                try{pendingCold=Open(state.Pending).Cold;}
                catch(Exception e)when(e is not OutOfMemoryException){
                    Recovered=true;restoreId=state.Pending;state=state with{Pending="",Paused=true};
                }
            }
        }catch(Exception e)when(e is not OutOfMemoryException){
            Recovered=true;
            restoreId=state.Active;
            try{
                Current=Open(state.Previous);
                state=state with{Active=state.Previous,Previous="",Pending="",Paused=true,Reset=false};
            }catch(Exception ex)when(ex is not OutOfMemoryException){state=new(High:state.High,Paused:true);Current=null;}
        }
    }
    internal void Configure(Pref next){
        Repo(next.Repo);Guard(Hash(next.Pin));
        if(state.Active!=""||Pending||Previous)Guard(next.Repo==Source.Repo&&next.Pin==Source.Pin);
        Put("source.json",JsonSerializer.SerializeToUtf8Bytes(next));Source=next;
    }
    View Open(string hash){
        Guard(Hash(hash));var raw=Local(FileFor(hash+".json"),MaxManifest);Guard(Sum(raw)==hash);
        var idx=Verify(raw,Source,client);
        var map=new Dictionary<(string,string,string),Entry>();var view=new View(idx,map);
        foreach(var p in idx.Packs){
            string path=BuiltIn(p)?ResourceSource.Original(p.Kind):FileFor(p.Hash+".json");
            var pack=Check(p,Local(path,p.Size));
            if(ResourceSource.IsFile(p))view.Files.Add(p.Kind,new(path,p.Hash));
            foreach(var r in pack.Rows)map.Add((p.Theme,p.Kind,r.Id),r);
        }
        ModelResources.ValidateGroup(view);
        return view;
    }
    static bool BuiltIn(Part p){
        if(!ResourceSource.IsFile(p))return false;
        try{return Sum(Local(ResourceSource.Original(p.Kind),p.Size))==p.Hash;}
        catch(Exception ex)when(ex is IOException or InvalidDataException or UnauthorizedAccessException){return false;}
    }
    bool Cached(Part p){
        if(BuiltIn(p))return true;
        try{return Sum(Local(FileFor(p.Hash+".json"),p.Size))==p.Hash;}
        catch(IOException){return false;}
        catch(InvalidDataException){return false;}
    }
    Plan PlanFor(byte[] raw){
        var idx=Verify(raw,Source,client);
        bool same=Sum(raw)==state.Active||Sum(raw)==state.Pending;
        // After local corruption allow the identical signed manifest to repair its files.
        // A different manifest at the same version still cannot replace the accepted one.
        if(!same&&state.High!=""&&!(Sum(raw)==state.Previous&&idx.Version==state.High))Guard(Ver(idx.Version)>Ver(state.High)
            ||(idx.Version==state.High&&Sum(raw)==restoreId));
        return new(raw,idx,idx.Packs.Where(p=>!Cached(p)).ToArray());
    }
    static async Task<byte[]> Download(Uri uri,int max,CancellationToken cancel){
        using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false}){Timeout=TimeSpan.FromSeconds(30)};
        using var response=await client.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,cancel).ConfigureAwait(false);
        Guard(response.StatusCode==System.Net.HttpStatusCode.OK&&!(response.Content.Headers.ContentLength>max));
        using var body=await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
        using var mem=new MemoryStream();
        var buf=new byte[16384];
        while(true){
            int n=await body.ReadAsync(buf.AsMemory(),cancel).ConfigureAwait(false);
            if(n==0)break;Guard(mem.Length+n<=max);mem.Write(buf,0,n);
        }
        return mem.ToArray();
    }
    async Task<byte[]> Get(string leaf,int size,CancellationToken token,string? snapshot=null){
        token.ThrowIfCancellationRequested();Guard(network());Repo(Source.Repo);
        var uri=new Uri("https://raw.githubusercontent.com/"+Source.Repo+(snapshot==null?"/main/bento/v1/":"/"+snapshot+"/app/Desktop/")+leaf);
        var b=await fetch(uri,size,token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();Guard(network()&&b.Length<=size);return b;
    }
    internal async Task<Plan> Query(CancellationToken token)=>PlanFor(await Get("manifest.json",MaxManifest,token).ConfigureAwait(false));
    internal async Task Stage(Plan plan,CancellationToken token){
        var verified=PlanFor(plan.Manifest);
        foreach(var part in verified.Changed){
            string? snapshot=ResourceSource.IsFile(part)?verified.Meta.Snapshot:null;
            var bytes=await Get(snapshot==null?part.Hash+".json":part.Kind,part.Size,token,snapshot).ConfigureAwait(false);
            Check(part,bytes);token.ThrowIfCancellationRequested();Put(part.Hash+".json",bytes);
        }
        token.ThrowIfCancellationRequested();Guard(network());Queue(verified);
    }
    void Queue(Plan plan){
        string id=Sum(plan.Manifest);
        if(state.Active==id||state.Pending==id)return;
        Put(id+".json",plan.Manifest);pendingCold=Open(id).Cold;
        Save(state with{Pending=id,High=plan.Meta.Version,Paused=false,Reset=false});restoreId="";
    }
    internal void Import(string file){
        using var stream=File.OpenRead(file);Guard(stream.Length is >0 and <=52000000);
        using var zip=new ZipArchive(stream,ZipArchiveMode.Read);
        Guard(zip.Entries.Count is >=2 and <=61);
        var all=zip.Entries.ToDictionary(e=>e.FullName,StringComparer.Ordinal);
        byte[] Load(string name,int limit){
            Guard(all.TryGetValue(name,out var e)&&e!=null&&e.Length>0&&e.Length<=limit&&e.Name==name);
            using var input=e!.Open();return Read(input,(int)e.Length);
        }
        var plan=PlanFor(Load("manifest.json",MaxManifest));
        Guard(all.Count==plan.Meta.Packs.Length+1);
        foreach(var p in plan.Meta.Packs){
            string name=p.Hash+".json";
            var b=Load(name,p.Size);Check(p,b);if(!Cached(p))Put(name,b);
        }
        Queue(plan);
    }
    internal void StartNext(){
        try{Activate(false,false,true);}catch(Exception e)when(e is not OutOfMemoryException){Recovered=true;}
    }
    internal bool Activate(bool occupied,bool rollback=false,bool starting=false){
        if(occupied)return false;
        if(starting&&state.Reset||rollback&&!Previous&&!Pending&&Current!=null){
            if(!starting&&Cold){Save(state with{Reset=true,Paused=true});return true;}
            Save(state with{Active="",Previous=state.Active,Pending="",Paused=true,Reset=false});
            pendingCold=false;Current=null;return true;
        }
        string id=rollback?state.Previous:state.Pending;
        if(id=="")return false;
        var next=Open(id);
        if(!starting&&(next.Cold||Current?.Cold==true)){
            if(!rollback)return false;
            Save(state with{Pending=id,Paused=true});pendingCold=true;return true;
        }
        Save(state with{Active=id,Previous=state.Active,Pending="",Paused=rollback||state.Paused});pendingCold=false;Current=next;return true;
    }
}
