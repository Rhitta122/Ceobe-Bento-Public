using System.Security.Cryptography;
using System.Threading;

namespace Tide;

internal static partial class ReplayBatch {
    // A sink for already-rendered, continuous player frames. The caller owns
    // the media clock and must observe playback ending before calling Finish.
    // A URL never reaches the local file decoder. No image bytes are persisted.
    internal sealed class PlayerSink {
        const int Fps=2;
        readonly string root,bv,hash;
        readonly int part,duration,target;
        readonly long cid;
        readonly Sequence sequence=new(Fps,Array.Empty<int>());
        readonly List<Point> pending=new();
        readonly Dictionary<string,int> priority=KeyNodes.Names.ToDictionary(s=>s,_=>0);
        readonly List<string> reviews=new();
        int from,accepted,maps,rewrites,reused,pairs,duplicate,busy;
        bool finished,failed;

        internal int NextTick=>Volatile.Read(ref accepted)+1;
        internal int MapFrames=>Volatile.Read(ref maps);

        internal PlayerSink(string output,string bv,int part,long cid,int duration){
            if(string.IsNullOrWhiteSpace(output)||bv==null||
                !System.Text.RegularExpressions.Regex.IsMatch(bv,@"\ABV[A-Za-z0-9]{10}\z")||
                part<1||cid<1||duration is <1 or >10000000)throw new ArgumentException("录像身份或时长无效");
            if(!Catalog.Sami)throw new InvalidOperationException("尚未加载萨米资料");
            var path=Path.GetFullPath(output);
            if(path.Length<3||path[1]!=':'||new DriveInfo(path[..3]).DriveType==DriveType.Network)
                throw new ArgumentException("请选择本机扫描目录");
            this.bv=bv;this.part=part;this.cid=cid;this.duration=duration;target=duration*Fps;
            root=Path.Combine(path,"scan",bv,"p"+part);
            // This identifier is a source key, not a hash of the video bytes.
            var key=FormattableString.Invariant($"bilibili-player|{bv}|{part}|{cid}|{duration}");
            hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
            Directory.CreateDirectory(Path.Combine(root,"cache"));
            Directory.CreateDirectory(Path.Combine(root,"review"));
            // Only a contiguous chain of completely sampled intervals counts.
            // Restore the original sequence so pairs can straddle a checkpoint.
            while(from<duration){
                var c=Cached(Checkpoint,hash,Fps,from,Length);
                bool tail=from+Length==duration;
                if(c==null||c.Frames!=Length*Fps||c.LastTick!=(from+Length)*Fps||
                    c.Final!=tail||c.ReachedEof!=tail)break;
                foreach(var p in c.Points)sequence.Add(p);
                maps+=c.Points.Count;rewrites+=c.Points.Count(p=>p.Rewrite);
                accepted=c.LastTick;from+=c.Length;reused++;
            }
            if(accepted==target)Publish();
            else Report(false);
        }
        int Length=>Math.Min(ChunkSeconds,duration-from);
        string Checkpoint=>Path.Combine(root,"cache",$"{hash}.{Version}.{Fps}.{from}.{Length}.seq.json");

        void Enter(){
            if(Interlocked.CompareExchange(ref busy,1,0)!=0)throw new InvalidOperationException("播放器帧必须逐个等待处理");
        }
        internal async Task Add(BitmapSource frame,int tick){
            Enter();
            try{
                if(failed)throw new InvalidOperationException("请从完整断点重启");
                if(finished||tick!=NextTick||tick>target)
                    throw new InvalidDataException($"播放器应提交第 {NextTick} 个时间桶，实际收到 {tick}");
                if(frame==null||frame.PixelHeight<450||Math.Abs((double)frame.PixelWidth/frame.PixelHeight-16d/9)>.022)
                    throw new InvalidDataException("需要完整的 16:9 播放器画面");
                var source=frame.IsFrozen?frame:(BitmapSource)frame.GetAsFrozen();
                int previous=pending.Count;
                try{
                    // Run both the temperature pass and the ordinary OCR path off
                    // the presenter thread. Never parallelize ticks within a movie.
                    await Task.Run(()=>ReadPoint(source,tick,pending,CancellationToken.None)).ConfigureAwait(false);
                    if(pending.Count>previous){
                        maps++;
                        if(pending[^1].Rewrite)rewrites++;
                    }
                    Volatile.Write(ref accepted,tick);
                    // Never certify the last window, even when exactly 90 s long,
                    // until the caller has independently observed the media end.
                    if(tick<target&&tick==(from+Length)*Fps){Commit(false);Report(false);}
                }catch{failed=true;throw;}
            }finally{Volatile.Write(ref busy,0);}
        }
        void Commit(bool final){
            int span=Length;
            if(span<1||accepted!=(from+span)*Fps||final!=(accepted==target))
                throw new InvalidDataException("存在未采集的时间桶");
            var c=new Chunk(Version,hash,Fps,from,span,span*Fps,pending,accepted,final,final);
            Write(Checkpoint,c);
            foreach(var point in pending)sequence.Add(point);
            pending.Clear();from+=span;
        }
        internal Task Finish(){
            Enter();
            try{
                if(finished)return Task.CompletedTask;
                if(failed||accepted!=target)throw new InvalidDataException($"播放器覆盖不足，已读 {accepted}/{target} 个时间桶");
                try{Commit(true);Publish();}catch{failed=true;throw;}
                return Task.CompletedTask;
            }finally{Volatile.Write(ref busy,0);}
        }
        void Publish(){
            sequence.Finish();
            var seen=new HashSet<string>();
            foreach(var r in sequence.Results){
                if(!seen.Add(r.Id)){duplicate++;continue;}
                string name=$"{hash}.{Fps}.{r.Segment}.{r.Id}.json";
                Write(Path.Combine(root,"review",name),new Envelope(Version,true,hash,Fps,r.Segment,r.Id,r.Candidates));
                reviews.Add(name);pairs+=r.Candidates.Length;
                foreach(var e in r.Candidates.SelectMany(c=>c.Events).Where(e=>e.Priority))priority[e.Answer]++;
            }
            Report(true);finished=true;
        }
        void Report(bool done){
            var result=new SourceResult(1,hash,!done?"running":pairs>0?"review":"noPairs",
                accepted,maps,rewrites,reused,duplicate,reviews.ToArray(),accepted,
                accepted==0?null:(accepted-1)/(double)Fps,0,done,0);
            Write(Path.Combine(root,"summary.json"),new{
                schema=Version,status=done?"complete":"running",reviewOnly=true,fps=Fps,start=0,end=0,
                cuts=Array.Empty<int>(),sequential=true,total=1,source=done?0:1,nextSecond=from,
                mediaSource="bilibili-player",bv,part,cid,duration,expectedTicks=target,
                noMapDetected=done&&maps==0,pairs,priority,sources=new[]{result}
            });
        }
    }
}
