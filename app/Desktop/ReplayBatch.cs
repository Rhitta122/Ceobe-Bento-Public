using System.Security.Cryptography;
using System.Threading;
using static Tide.ReplayImport;

namespace Tide;

// A read-only, headless decoder. No Shell, Journal, API, window capture, or
// promotion of candidates into the user's history. Tick 1 is video time zero.
internal static partial class ReplayBatch {
    // Optional observer in the isolated study worker. Await it before a checkpoint
    // is committed so resume cannot skip unprocessed recruitment observations.
    internal static Func<BitmapSource,int,Task>? InspectFrame {get;set;}
    // The study process may prepare independent OCR passes in parallel. The action
    // returned for each frame only mutates state on the single ordered consumer.
    internal static Func<BitmapSource,int,Task<Action>>? PrepareStudyFrame {get;set;}
    internal static Func<BitmapSource,int,int,Action>? PrepareStudyMap {get;set;}
    internal static int StudyDepth {get;set;}=1;
    const int Version=1,ChunkSeconds=90;
    static readonly string[] Extensions={".mp4",".m4v",".mov",".mkv",".webm"};
    static readonly JsonSerializerOptions Json=new(){
        PropertyNamingPolicy=JsonNamingPolicy.CamelCase,
        Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    record Point(int Tick,int Floor,bool Rewrite,View? Map);
    record Chunk(int Schema,string Hash,int Fps,int Start,int Length,int Frames,List<Point> Points,int LastTick=0,bool Final=false,bool ReachedEof=false);
    record Item(double BeforeSeconds,double AfterSeconds,View Before,View After,Reveal[] Events);
    record Review(string Id,int Segment,Item[] Candidates);
    record Envelope(int Schema,bool ReviewOnly,string Hash,int Fps,int Segment,string Id,Item[] Candidates);
    internal static Clip LoadReview(string path,CancellationToken token){
        try{
            token.ThrowIfCancellationRequested();
            if(!Local(path)||!string.Equals(Path.GetExtension(path),".json",StringComparison.OrdinalIgnoreCase)||
                (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
            using var stream=File.OpenRead(path);
            if(stream.Length is <100 or >4194304)throw new InvalidDataException();
            return ParseReview(stream,token);
        }catch(OperationCanceledException){throw;}
        catch{throw new InvalidDataException("批量结果无效或与当前规则不符。请选 review 目录中未经修改的单局 JSON。");}
    }
    static Clip ParseReview(Stream stream,CancellationToken token){
        var doc=JsonSerializer.Deserialize<Envelope>(stream,Json);
        if(doc==null||doc.Schema!=Version||!doc.ReviewOnly||!Digest(doc.Hash)||!Digest(doc.Id)||
           doc.Fps is <1 or >8||doc.Segment<1||doc.Candidates is not {Length:>0 and <=256})
            throw new InvalidDataException();
        var views=new Dictionary<int,string>();
        var shapes=new HashSet<string>();
        var pairs=new List<Pairing>();
        void Verify(View view,double seconds){
            if(view==null||view.Tick<2||!double.IsFinite(seconds)||
               Math.Abs(seconds-(view.Tick-1)/(double)doc.Fps)>.000001||
               !Usable(view.ToBoard())||view.Nodes.Any(n=>n.current)||
               view.Nodes.DistinctBy(n=>(n.col,n.row)).Count()!=view.Nodes.Count||
               view.Edges.Any(e=>e[0]==e[1]))throw new InvalidDataException();
            var value=JsonSerializer.Serialize(view,Json);
            if(views.TryGetValue(view.Tick,out var existing)&&value!=existing)throw new InvalidDataException();
            views[view.Tick]=value;
        }
        foreach(var item in doc.Candidates){
            token.ThrowIfCancellationRequested();
            Verify(item.Before,item.BeforeSeconds);Verify(item.After,item.AfterSeconds);
            var pair=new Pairing(item.Before,item.After);
            int gap=pair.After.Tick-pair.Before.Tick;
            if(gap<2||gap>900*doc.Fps||!shapes.Add(pair.Shape()))throw new InvalidDataException();
            var actual=Matches(pair.Before.ToBoard(),pair.After.ToBoard()).OrderByDescending(m=>m.Priority).ToArray();
            if(actual.Length==0||item.Events==null||!actual.SequenceEqual(item.Events))throw new InvalidDataException();
            pairs.Add(pair);
        }
        string id=Fingerprint(pairs);
        if(id!=doc.Id)throw new InvalidDataException();
        // The declared hash is a deduplication hint, never proof of an observation.
        return new Clip(id,DateTime.Now,pairs){SourceHash=doc.Hash.ToUpperInvariant(),Segment=doc.Segment,Fps=doc.Fps};
    }
    record SourceResult(int Input,string Hash,string Status,int Frames,int MapFrames,int Rewrites,
        int CachedChunks,int DuplicateSegments,string[] Reviews,int LastTick,double? LastSeconds,
        int TimelineGaps,bool ReachedEof,int Decodes);
    record Settings(string Output,int Fps,int Start,int End,int[] Cuts,List<string> Files,bool Sequential);
    static Settings Parse(string[] args){
        if(args.Length<3||args[0]!="--replay-batch")throw new ArgumentException();
        int fps=2,start=0,end=0;bool sequential=false;
        var files=new List<string>();var cuts=new SortedSet<int>();
        static string Resolve(string path){
            var full=Path.GetFullPath(path);
            if(full.Length<3||full[1]!=':'||new DriveInfo(full[..3]).DriveType==DriveType.Network)
                throw new ArgumentException();
            return full;
        }
        for(int i=2;i<args.Length;i++){
            var arg=args[i];
            if(arg=="--sequential"){sequential=true;continue;}
            if(arg.StartsWith("--",StringComparison.Ordinal)){
                if(++i>=args.Length||!int.TryParse(args[i],out int n)||n<0||n>10000000)throw new ArgumentException();
                switch(arg){
                    case "--fps":fps=n;break;
                    case "--start":start=n;break;
                    case "--end":end=n;break;
                    case "--cut":cuts.Add(n);break;
                    default:throw new ArgumentException();
                }
            }else{
                string path=Resolve(arg);
                if(Directory.Exists(path)){
                    files.AddRange(Directory.EnumerateFiles(path)
                        .Where(f=>Extensions.Contains(Path.GetExtension(f),StringComparer.OrdinalIgnoreCase))
                        .OrderBy(f=>f,StringComparer.OrdinalIgnoreCase));
                }else files.Add(path);
            }
        }
        if(fps is <1 or >8||end>0&&end<=start||files.Count==0)throw new ArgumentException();
        return new(Resolve(args[1]),fps,start,end,cuts.ToArray(),files,sequential);
    }
    static void Write<T>(string path,T value){
        // A torn write is never a checkpoint. A future run can safely ignore .part.
        string temp=path+".part";
        using(var file=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
            JsonSerializer.Serialize(file,value,Json);
        File.Move(temp,path,true);
    }
    static Chunk? Cached(string path,string hash,int fps,int start,int length){
        if(!File.Exists(path))return null;
        try{
            using var stream=File.OpenRead(path);
            if(stream.Length>16*1024*1024)return null;
            var c=JsonSerializer.Deserialize<Chunk>(stream,Json);
            if(c==null||c.Hash!=hash||c.Schema!=Version||c.Fps!=fps||c.Start!=start||c.Length!=length||
               c.Frames<0||c.Frames>fps*length||c.Points.Count>c.Frames)return null;
            int tick=start*fps;
            foreach(var p in c.Points){
                if(p.Tick<=tick||p.Tick>(start+length)*fps||p.Floor is <1 or >8)return null;
                if(p.Map!=null&&(p.Rewrite||p.Map.Floor!=p.Floor||p.Map.Tick!=p.Tick||
                    !Usable(p.Map.ToBoard())||p.Map.Nodes.Any(n=>n.current)))return null;
                tick=p.Tick;
            }
            return c;
        }catch{return null;}
    }
    static async Task ReadPoint(BitmapSource img,int tick,List<Point> points,CancellationToken ct){
        var anchors=await SamiVision.Extra(img);
        if(anchors.Length==0)return;
        ct.ThrowIfCancellationRequested();
        // Same two OCR passes as Scanner.ReadAsync, reusing the region pass
        // already needed to skip menus and battles in long recordings.
        var words=await LocalVision.Read(img);
        var map=IceReading.Detect(img,anchors.Concat(words).Distinct().ToArray(),"",anchors).Map;
        if(map==null||map.source!="可见节点"||map.floor is <1 or >8)return;
        points.Add(new(tick,map.floor,map.rewrite,Usable(map)?View.From(tick,map):null));
    }
    static async Task<Chunk> Decode(string exe,string path,string hash,int fps,int start,int length,CancellationToken ct){
        var points=new List<Point>();
        int last=start*fps;
        async Task Visit(BitmapSource img,int tick){
            if(tick<=last||tick>(start+length)*fps)throw new InvalidDataException("时间戳不连续");
            last=tick;
            await ReadPoint(img,tick,points,ct);
        }
        int frames=await Frames(exe,path,Visit,ct,fps,start,length);
        return new(Version,hash,fps,start,length,frames,points,frames>0?last:0);
    }

    // One decoder for all unscanned buckets. Commit a checkpoint only when
    // the next interval starts, and mark the last one only on clean decoder exit.
    // Long VFR gaps can produce empty intervals in the middle of a valid movie.
    static async Task Continuous(Settings cfg,string? exe,string file,string hash,string cache,
        Action<Chunk,bool> accept,Action started,CancellationToken ct){
        int from=cfg.Start,fps=cfg.Fps;
        int Length()=>cfg.End>0?Math.Min(ChunkSeconds,cfg.End-from):ChunkSeconds;
        string PathForPart()=>Path.Combine(cache,$"{hash}.{Version}.{fps}.{from}.{Length()}.seq.json");
        while(cfg.End==0||from<cfg.End){
            ct.ThrowIfCancellationRequested();
            var c=Cached(PathForPart(),hash,fps,from,Length());
            if(c==null||c.Frames==0&&c.LastTick!=0||c.Frames>0&&
                (c.LastTick<from*fps+c.Frames||c.LastTick>(from+c.Length)*fps||c.Points.Any(p=>p.Tick>c.LastTick)))break;
            // A bounded run ending at this exact interval cannot certify EOF
            // for a subsequent, longer request. Its full chunks can be reused.
            if(c.Final&&!c.ReachedEof&&cfg.End!=from+c.Length)break;
            accept(c,true);
            if(c.Final)return;
            from=checked(from+c.Length);
        }
        if(cfg.End>0&&from>=cfg.End)return;
        if(exe==null)throw new FileNotFoundException();
        int last=from*fps,count=0,lastInPart=0;
        var points=new List<Point>();
        void Flush(bool final){
            ct.ThrowIfCancellationRequested();
            var c=new Chunk(Version,hash,fps,from,Length(),count,points!,lastInPart,final,final&&cfg.End==0);
            Write(PathForPart(),c);accept(c,false);
            from=checked(from+c.Length);count=lastInPart=0;points=new();
        }
        var ordered=new Queue<(int Tick,Task<(Action Commit,List<Point> FramePoints)> Work)>();
        int scheduled=last;
        void CommitTick(int tick){
            while(tick>checked((from+Length())*fps))Flush(false);
            last=lastInPart=tick;count++;
        }
        async Task Consume(){
            var next=ordered.Dequeue();
            var result=await next.Work.ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            CommitTick(next.Tick);
            result.Commit();
            points.AddRange(result.FramePoints);
        }
        async Task Visit(BitmapSource image,int tick){
            if(tick<=scheduled||tick>10000000*fps||cfg.End>0&&tick>cfg.End*fps)throw new InvalidDataException("采样时钟异常");
            scheduled=tick;
            if(PrepareStudyFrame is {} prepare){
                if(!image.IsFrozen)throw new InvalidDataException("异步识别要求只读帧");
                var work=Task.Run(async ()=>{
                    ct.ThrowIfCancellationRequested();
                    var framePoints=new List<Point>(1);
                    var commit=await prepare(image,tick).ConfigureAwait(false);
                    await ReadPoint(image,tick,framePoints,ct).ConfigureAwait(false);
                    var supplemental=PrepareStudyMap?.Invoke(image,tick,framePoints.FirstOrDefault()?.Floor??-1);
                    if(supplemental!=null)commit+=supplemental;
                    return (commit,framePoints);
                },ct);
                ordered.Enqueue((tick,work));
                if(ordered.Count>=Math.Clamp(StudyDepth,1,12))await Consume();
                return;
            }
            CommitTick(tick);
            if(InspectFrame!=null)await InspectFrame(image,tick);
            await ReadPoint(image,tick,points,ct);
        }
        started();
        try{
            await Frames(exe,file,Visit,ct,fps,from,cfg.End==0?0:cfg.End-from,true);
            while(ordered.Count>0)await Consume();
        }finally{
            while(ordered.Count>0){try{await ordered.Dequeue().Work;}catch{/* preserve original exception */}}
        }
        Flush(true);
    }

    // A segment is a *possible* run for manual review. An explicit cut is the
    // only reliable boundary for edited videos restarting on the same floor.
    sealed class Sequence {
        readonly int fps;
        readonly Queue<int> cuts;
        Collector collector;
        int tick,floor,lastRegular,segment=1;
        public readonly List<Review> Results=new();
        public Sequence(int rate,int[] cutsSeconds){
            fps=rate;collector=new(fps);cuts=new(cutsSeconds.Select(t=>t*rate+1));
        }
        public void Finish(){
            if(collector.Pairs.Count!=0){
                var items=collector.Pairs.Select(pair=>new Item((pair.Before.Tick-1)/(double)fps,
                    (pair.After.Tick-1)/(double)fps,pair.Before,pair.After,
                    Matches(pair.Before.ToBoard(),pair.After.ToBoard()).OrderByDescending(m=>m.Priority).ToArray()))
                    .OrderByDescending(item=>item.Events.Any(e=>e.Priority))
                    .ThenByDescending(item=>item.Events.Any(e=>e.Hidden==KeyNodes.Mystery))
                    .ThenBy(item=>item.Before.Tick).ToArray();
                Results.Add(new(Fingerprint(collector.Pairs),segment,items));
            }
            collector=new(fps);lastRegular=0;tick=floor=0;segment++;
        }
        public void Add(Point point){
            while(cuts.TryPeek(out int boundary)&&point.Tick>=boundary){
                cuts.Dequeue();if(tick>0)Finish();
            }
            // An excursion to the optional maze is not a floor reset. Still
            // break matching so the same maze cannot leak into another visit.
            if(tick>0&&(point.Tick-tick>900*fps||point.Floor<8&&point.Floor<lastRegular))Finish();
            if(point.Floor!=floor||point.Rewrite)collector.Barrier();
            if(point.Tick!=tick+1)collector.Add(point.Tick-1,null);
            floor=point.Floor;tick=point.Tick;
            if(floor!=8)lastRegular=floor;
            if(point.Map==null){collector.Add(tick,null);return;}
            var b=point.Map.ToBoard();b.source="可见节点";b.observed=false;
            collector.Add(tick,b);
        }
    }

    public static int Run(string[] args){
        try{
            var options=Parse(args);
            Catalog.Set(true);
            return Task.Run(()=>Batch(options,CancellationToken.None)).GetAwaiter().GetResult();
        }catch(ArgumentException){return 2;}
        catch{return 1;}
    }
    static async Task<int> Batch(Settings cfg,CancellationToken token){
        Directory.CreateDirectory(cfg.Output);
        string cache=Path.Combine(cfg.Output,"cache"),reviews=Path.Combine(cfg.Output,"review");
        Directory.CreateDirectory(cache);Directory.CreateDirectory(reviews);
        var results=new List<SourceResult>();
        var seenFiles=new HashSet<string>();var seenReviews=new HashSet<string>();
        var priority=KeyNodes.Names.ToDictionary(s=>s,_=>0);int pairs=0;
        void Report(string status,int source=0,int nextSecond=0)=>Write(Path.Combine(cfg.Output,"summary.json"),
            new{schema=Version,status,reviewOnly=true,cfg.Fps,cfg.Start,cfg.End,cfg.Cuts,cfg.Sequential,
                total=cfg.Files.Count,source,nextSecond,pairs,priority,sources=results});
        Report("running");
        string? exe=Decoder();
        bool failed=false;
        for(int i=0;i<cfg.Files.Count;i++){
            string file=cfg.Files[i],hash="";
            int input=i+1,frames=0,maps=0,rewrites=0,reused=0,duplicate=0;
            var written=new List<string>();int lastTick=0,decodes=0;bool reachedEof=false;
            void Record(string status)=>results.Add(new(input,hash,status,frames,maps,rewrites,reused,duplicate,written.ToArray(),
                lastTick,lastTick==0?null:(lastTick-1)/(double)cfg.Fps,Math.Max(0,lastTick-cfg.Start*cfg.Fps-frames),reachedEof,decodes));
            try{
                token.ThrowIfCancellationRequested();
                if(!Local(file)||!Extensions.Contains(Path.GetExtension(file),StringComparer.OrdinalIgnoreCase))
                    throw new InvalidDataException();
                using var data=File.OpenRead(file);
                using(var sha=SHA256.Create())hash=Convert.ToHexString(await sha.ComputeHashAsync(data,token));
                if(seenFiles.Contains(hash)){Record("duplicateFile");continue;}
                var sequence=new Sequence(cfg.Fps,cfg.Cuts);
                int limit=cfg.End>0?cfg.End:int.MaxValue;
                void Accept(Chunk chunk,bool cached){
                    if(cached)reused++;
                    frames+=chunk.Frames;maps+=chunk.Points.Count;rewrites+=chunk.Points.Count(p=>p.Rewrite);
                    lastTick=Math.Max(lastTick,chunk.LastTick);
                    reachedEof=cfg.Sequential&&cfg.End==0&&chunk.Final&&chunk.ReachedEof;
                    foreach(var point in chunk.Points)sequence.Add(point);
                    Report("running",input,chunk.Final?(lastTick+cfg.Fps-1)/cfg.Fps:chunk.Start+chunk.Length);
                }
                if(cfg.Sequential)await Continuous(cfg,exe,file,hash,cache,Accept,()=>decodes++,token);
                else for(int from=cfg.Start;from<limit;){
                    int length=Math.Min(ChunkSeconds,limit-from);
                    string checkpoint=Path.Combine(cache,$"{hash}.{Version}.{cfg.Fps}.{from}.{length}.json");
                    var chunk=Cached(checkpoint,hash,cfg.Fps,from,length);
                    bool cached=chunk!=null;
                    if(chunk==null){
                        if(exe==null)throw new FileNotFoundException();
                        decodes++;
                        chunk=await Decode(exe,file,hash,cfg.Fps,from,length,token);
                        Write(checkpoint,chunk);
                    }
                    if(chunk.Frames==0)break;
                    Accept(chunk,cached);
                    from=checked(from+length);
                }
                if(cfg.Sequential&&frames==0)failed=true;
                sequence.Finish();
                foreach(var review in sequence.Results){
                    if(seenReviews.Contains(review.Id)){duplicate++;continue;}
                    string name=$"{hash}.{cfg.Fps}.{review.Segment}.{review.Id}.json";
                    Write(Path.Combine(reviews,name),new{schema=Version,reviewOnly=true,hash,cfg.Fps,review.Segment,
                        review.Id,review.Candidates});
                    written.Add(name);seenReviews.Add(review.Id);
                    pairs+=review.Candidates.Length;
                    foreach(var item in review.Candidates.SelectMany(c=>c.Events).Where(e=>e.Priority))priority[item.Answer]++;
                }
                seenFiles.Add(hash);
                Record(frames==0?"noFrames":written.Count>0?"review":duplicate>0?"duplicateSegment":"noPairs");
            }catch(OperationCanceledException){throw;}
            catch{failed=true;Record(exe==null?"decoderMissing":"scanFailed");}
            finally{Report("running");}
        }
        Report(failed?"partial":"complete");
        return failed?1:0;
    }

    internal static void Check(){
        static Point Make(int tick,string label,int floor=2,bool dirty=false){
            var nodes=new List<Spot>{
                new(){x=.15,y=.41,type="诡意行商"},new(){x=.40,y=.33,col=1,type="作战"},
                new(){x=.40,y=.50,col=1,row=1,type=label},new(){x=.65,y=.58,col=2,type="紧急作战"}
            };
            return new(tick,floor,dirty,dirty?null:new View(tick,floor,nodes,new(){new[]{0,1},new[]{1,2},new[]{2,3}}));
        }
        static Sequence Build(int[] cuts,params Point[] points){
            var s=new Sequence(2,cuts);
            foreach(var p in points)s.Add(p);
            s.Finish();return s;
        }
        var a=Make(1,KeyNodes.Mystery);var b=Make(2,KeyNodes.Mystery);
        var c=Make(3,KeyNodes.Scout);var d=Make(4,KeyNodes.Scout);var none=Array.Empty<int>();
        var review=Build(none,a,b,c,d).Results.Single();
        var item=review.Candidates.Single();
        var envelope=new Envelope(Version,true,new string('B',64),2,1,review.Id,review.Candidates);
        static Clip Load(Envelope input){
            using var data=new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(input,Json));
            return ParseReview(data,CancellationToken.None);
        }
        static void Reject(Envelope input){
            try{Load(input);}catch(InvalidDataException){return;}
            throw new InvalidDataException("篡改后的候选未被拒绝");
        }
        var original=Load(envelope);
        var late=item with{After=item.After with{Tick=1802},AfterSeconds=900.5};
        var loaded=Load(envelope with{Candidates=new[]{late}});
        var history=History(Read(JsonSerializer.Serialize(new[]{loaded}))).Single();
        if(history.Steps.First().time!=DateTime.UnixEpoch.AddMilliseconds(500)||
           history.Steps.Last().time-history.Steps.First().time!=TimeSpan.FromSeconds(900)||
           original.Fps!=2||original.SourceHash!=envelope.Hash||original.Segment!=1)
            throw new InvalidDataException("批量结果时钟或去重信息丢失");
        Reject(envelope with{Id=new string('0',64)});
        Reject(envelope with{Candidates=new[]{item with{AfterSeconds=99}}});
        Reject(envelope with{Candidates=new[]{item with{Events=new[]{item.Events[0] with{Answer=KeyNodes.Shop}}}}});
        Reject(envelope with{Candidates=new[]{item with{After=item.After with{Tick=1803},AfterSeconds=901}}});
        var first=new Chunk(Version,"demo",2,0,1,2,new(){a,b});
        var second=first with{Start=1,Points=new(){c,d}};
        var resumed=new Sequence(2,none);
        foreach(var chunk in new[]{first,second}){
            var saved=JsonSerializer.Deserialize<Chunk>(JsonSerializer.Serialize(chunk,Json),Json)!;
            foreach(var p in saved.Points)resumed.Add(p);
        }
        resumed.Finish();
        if(resumed.Results.Single().Id!=review.Id||Build(none,a,b).Results.Any())
            throw new InvalidDataException("批处理分片续接或空样本异常");
        foreach(var label in KeyNodes.Names){
            var hit=Build(none,a,b,Make(3,label),Make(4,label)).Results.Single()
                .Candidates.Single().Events.Single();
            if(!hit.Priority||hit.Answer!=label)throw new InvalidDataException("重点诡秘候选异常");
        }
        if(!item.Events.Single().Priority||item.BeforeSeconds!=.5||item.AfterSeconds!=1.5||
           Build(new[]{1},a,b,c,d).Results.Any()||Build(none,a,Make(4,KeyNodes.Mystery),Make(5,KeyNodes.Scout),Make(6,KeyNodes.Scout)).Results.Any()||
           Build(none,a,b,Make(3,"",2,true),d,Make(5,KeyNodes.Scout)).Results.Any())
            throw new InvalidDataException("批处理切点、时钟或密文边界异常");
        var both=Build(none,a,b,c,d,Make(5,KeyNodes.Mystery,1),Make(6,KeyNodes.Mystery,1),
            Make(7,KeyNodes.Shop,1),Make(8,KeyNodes.Shop,1));
        if(both.Results.Count!=2||both.Results[1].Candidates.Single().Events.Single().Answer!=KeyNodes.Shop)
            throw new InvalidDataException("批处理跨局配对异常");
    }
}
