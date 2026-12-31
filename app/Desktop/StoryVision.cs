using System.Threading;
namespace Tide;

// One isolated child process per active theme. The local pipe carries the
// selected game's client pixels, not file names or external requests.
internal static class StoryVision
{
    static readonly object scopeGate=new();
    static Worker[] workers={new("sarkaz",Task.CompletedTask),new("sui",Task.CompletedTask)};
    static readonly TimeSpan firstReadGrace=TimeSpan.FromMilliseconds(1200);
    static readonly TimeSpan startupLimit=TimeSpan.FromSeconds(90);
    static readonly TimeSpan readLimit=TimeSpan.FromSeconds(9);
    const int RetryDelayMs=5000, AutomaticAttempts=2;
    // Both Python readers reject tiny frames before normal image processing.
    // Exercise their 854x480 path once under the startup deadline. The black
    // BGR probe has no game pixels and its reply never leaves Warm.
    static byte[] WarmupPacket(){
        const int width=854,height=480;
        var packet=new byte[8+width*height*3];
        BitConverter.TryWriteBytes(packet.AsSpan(0,4),width);
        BitConverter.TryWriteBytes(packet.AsSpan(4,4),height);
        return packet;
    }
    sealed class PreparingException:Exception{}
    sealed class UnavailableException:IOException{}

    static Process Open(string topic){
        if(!File.Exists(Scanner.Runtime))throw new FileNotFoundException("缺少本地运行环境");
        var info=new ProcessStartInfo(Scanner.Runtime){
            UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
            WorkingDirectory=Catalog.Base,RedirectStandardInput=true,RedirectStandardOutput=true,
            StandardOutputEncoding=new UTF8Encoding(false),StandardInputEncoding=new UTF8Encoding(false)
        };
        foreach(var s in new[]{"-B","-X","utf8",Path.Combine(Catalog.Base,"vision",topic,topic=="sui"?"scaled.py":"live.py"),"--frames"})info.ArgumentList.Add(s);
        ModelResources.Attach(info);
        return Process.Start(info)??throw new IOException("无法启动地图组件");
    }
    static void Kill(Process p){
        try{if(!p.HasExited){p.Kill();p.WaitForExit(1000);}}
        catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
        finally{p.Dispose();}
    }
    static async Task<string> Exchange(Process proc,byte[] packet,CancellationToken stop){
        async Task<string> Pipe(){
            await proc.StandardInput.BaseStream.WriteAsync(packet.AsMemory(),stop).ConfigureAwait(false);
            await proc.StandardInput.BaseStream.FlushAsync(stop).ConfigureAwait(false);
            string? reply=await proc.StandardOutput.ReadLineAsync().ConfigureAwait(false);
            if(string.IsNullOrEmpty(reply)||reply.Length>100000)throw new InvalidDataException("地图组件没有返回有效读数");
            return reply;
        }
        var pending=Pipe();
        try{return await pending.WaitAsync(stop).ConfigureAwait(false);}
        catch(OperationCanceledException)when(stop.IsCancellationRequested){
            // Windows pipe I/O can outlive cancellation. Its caller destroys
            // this process before another frame is allowed to use the pipe.
            _=pending.ContinueWith(t=>{_=t.Exception;},CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted|TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
            throw;
        }
    }

    sealed class Worker
    {
        readonly string topic;
        readonly Task predecessor;
        readonly CancellationTokenSource lifetime=new();
        Task<Process>? startup;
        bool primed;
        volatile bool waitingForFresh;
        int failures;
        long retryAfter,startupDeadline;
        internal readonly SemaphoreSlim Gate=new(1,1);
        internal readonly CancellationToken Stop;

        internal Worker(string topic,Task predecessor){
            this.topic=topic;
            this.predecessor=predecessor;
            Stop=lifetime.Token;
        }

        async Task<Process> Warm(long deadline){
            long remaining=deadline-Environment.TickCount64;
            if(remaining<=0)throw new TimeoutException("地图组件准备超时");
            using var budget=CancellationTokenSource.CreateLinkedTokenSource(Stop);
            budget.CancelAfter(TimeSpan.FromMilliseconds(remaining));
            await predecessor.WaitAsync(budget.Token).ConfigureAwait(false);
            budget.Token.ThrowIfCancellationRequested();
            var proc=Open(topic);
            try{
                var reply=await Exchange(proc,WarmupPacket(),budget.Token).ConfigureAwait(false);
                var ack=JsonSerializer.Deserialize<Board>(reply);
                if(ack is not {ok:false,auto:false,floor:0,Garden:null,MindMap:null,nodes:{Count:0},edges:{Count:0}}||
                   ack.template!=topic||string.IsNullOrWhiteSpace(ack.message)||
                   ack.message.StartsWith("图像分析失败 · ",StringComparison.Ordinal)||
                   ack.message.StartsWith("读图失败 · ",StringComparison.Ordinal))
                    throw new InvalidDataException("地图组件未通过初始化检查");
                budget.Token.ThrowIfCancellationRequested();
                return proc;
            }catch{Kill(proc);throw;}
        }

        // All state except lifetime cancellation is owned under Gate.
        void Start(){
            var deadline=Environment.TickCount64+(long)startupLimit.TotalMilliseconds;
            startupDeadline=deadline;
            startup=Task.Run(()=>Warm(deadline));
        }

        internal void TryPrime(){
            if(!Gate.Wait(0))return;
            try{
                // A live focus event may run before the first sample. Start
                // only the normal black handshake, never a read or a retry.
                if(Stop.IsCancellationRequested||startup!=null||failures!=0)return;
                Start();
                primed=true;
                // A foreground change may mean nobody calls Ready for a while.
                // Observe failure without consuming it or clearing the backoff.
                _=startup!.ContinueWith(t=>{_=t.Exception;},CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted|TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
            }finally{Gate.Release();}
        }

        // A miss can request one NEW capture after startup, never a replay.
        // No image, UI object or continuation is kept here. The foreground
        // loop still owns all checks, including manual mode and size pauses.
        internal void MissedLiveFrame()=>waitingForFresh=startup!=null;

        internal void Captured()=>waitingForFresh=false;

        internal bool TakeFresh(){
            if(!waitingForFresh||!Gate.Wait(0))return false;
            try{
                if(!waitingForFresh||Stop.IsCancellationRequested||
                   startup is not {IsCompletedSuccessfully:true})return false;
                waitingForFresh=false;
                return true;
            }finally{Gate.Release();}
        }

        internal async Task<Process> Ready(bool manual,bool single,long deadlineMs){
            if(startup is {IsCompletedSuccessfully:true}&&startup.Result.HasExited||
               manual&&startup is {IsCompleted:true,IsCompletedSuccessfully:false})
                await Fail().ConfigureAwait(false);
            bool first=startup==null||primed;
            primed=false;
            if(startup==null){
                if(!manual&&(failures>=AutomaticAttempts||Environment.TickCount64<retryAfter))
                    throw new UnavailableException();
                Stop.ThrowIfCancellationRequested();
                Start();
            }
            var pending=startup!;
            if(!pending.IsCompleted){
                // A one-shot input cannot rely on another automatic frame. Preserve
                // its normal wait on F5, imports and direct diagnostic reads, even
                // when a previous automatic read already started this worker.
                var grace=single||first?TimeSpan.FromMilliseconds(Math.Max(0L,deadlineMs-Environment.TickCount64)):TimeSpan.Zero;
                if(grace==TimeSpan.Zero||
                   await Task.WhenAny(pending,Task.Delay(grace,Stop)).ConfigureAwait(false)!=pending){
                    Stop.ThrowIfCancellationRequested();
                    if(Environment.TickCount64>=startupDeadline)throw new UnavailableException();
                    throw new PreparingException();
                }
            }
            try{return await pending.ConfigureAwait(false);}
            catch(Exception ex)when(ex is not OutOfMemoryException){
                Stop.ThrowIfCancellationRequested();
                await Fail().ConfigureAwait(false);
                Stop.ThrowIfCancellationRequested();
                throw new UnavailableException();
            }
        }

        async Task Discard(){
            var pending=startup;
            startup=null;
            primed=false;waitingForFresh=false;
            if(pending==null)return;
            Process proc;
            try{proc=await pending.ConfigureAwait(false);}
            catch(Exception ex)when(ex is not OutOfMemoryException){return;}
            await Task.Run(()=>Kill(proc)).ConfigureAwait(false);
        }

        internal async Task Fail(){
            await Discard().ConfigureAwait(false);
            failures=Math.Min(failures+1,AutomaticAttempts);
            retryAfter=Environment.TickCount64+RetryDelayMs;
        }

        internal void Succeeded(){
            failures=0;
            waitingForFresh=false;
        }

        internal Task Retire(){
            lifetime.Cancel();
            return Task.Run(async()=>{
                await Gate.WaitAsync().ConfigureAwait(false);
                try{await Discard().ConfigureAwait(false);}
                finally{Gate.Release();}
                await predecessor.ConfigureAwait(false);
            });
        }
    }

    // The UI never waits for a current read, shutdown or process launch.
    // A skipped hint leaves startup to the ordinary first reader.
    internal static void PrimeLive(string topic){
        if(topic is not ("sarkaz" or "sui")||!System.Threading.Monitor.TryEnter(scopeGate))return;
        try{workers[topic=="sui"?1:0].TryPrime();}
        finally{System.Threading.Monitor.Exit(scopeGate);}
    }

    // A newer verified capture supersedes an earlier request, even if a
    // shop or inventory is recognised before the map reader is called.
    // A new map miss can still request its own replacement sample.
    internal static void CapturedLive(string topic){
        if(topic is not ("sarkaz" or "sui"))return;
        lock(scopeGate)workers[topic=="sui"?1:0].Captured();
    }

    internal static bool TakeLiveRefresh(string topic){
        if(topic is not ("sarkaz" or "sui")||!Monitor.TryEnter(scopeGate))return false;
        try{return workers[topic=="sui"?1:0].TakeFresh();}
        finally{Monitor.Exit(scopeGate);}
    }

    public static Task Close(){
        lock(scopeGate){
            var story=workers[0].Retire();
            var garden=workers[1].Retire();
            workers=new[]{new Worker("sarkaz",story),new Worker("sui",garden)};
            return Task.WhenAll(story,garden);
        }
    }

    static byte[] Pack(BitmapSource src,int w,int h){
        BitmapSource bgr=src.Format==PixelFormats.Bgr24?src:new FormatConvertedBitmap(src,PixelFormats.Bgr24,null,0);
        var bytes=new byte[w*h*3+8];
        BitConverter.TryWriteBytes(bytes.AsSpan(0,4),w);
        BitConverter.TryWriteBytes(bytes.AsSpan(4,4),h);
        bgr.CopyPixels(bytes,3*w,8);
        return bytes;
    }

    public static Task<Board> Parse(BitmapSource src,bool garden=false)=>Read(src,garden,false,true);
    internal static Task<Board> ParseLive(BitmapSource src,bool garden=false)=>Read(src,garden,false,false);

    static async Task<Board> Read(BitmapSource src,bool garden,bool manual,bool single){
        // Waiting for another read is part of preparing this input. Expired
        // pictures must never reach a worker that became ready later.
        LiveFrameDeadline.CheckActive();
        long deadlineMs=LiveFrameDeadline.Limit(Environment.TickCount64+(long)(single?readLimit:firstReadGrace).TotalMilliseconds);
        Worker worker;
        lock(scopeGate)worker=workers[garden?1:0];
        int w=src.PixelWidth,h=src.PixelHeight;
        if(!Emulation.WithinBudget(w,h))throw new InvalidDataException("图像尺寸不适合识图");
        // A full 8K window fits capture but exceeds both readers' input contract.
        // Keep the complete field and leave HUD OCR on the original image.
        bool scaled=(long)w*h>26_000_000;
        bool canBindCounter=garden&&!scaled&&src.IsFrozen;
        if(scaled){
            src=new TransformedBitmap(src,new ScaleTransform(.5,.5));
            w=src.PixelWidth;h=src.PixelHeight;
        }
        // Only dispatcher-owned images need to be copied before awaiting.
        var bytes=src.IsFrozen?null:Pack(src,w,h);
        int remaining=(int)Math.Max(0L,deadlineMs-Environment.TickCount64);
        if(!await worker.Gate.WaitAsync(remaining,worker.Stop).ConfigureAwait(false)){
            worker.Stop.ThrowIfCancellationRequested();
            throw new PreparingException();
        }
        try{
            worker.Stop.ThrowIfCancellationRequested();
            if(Environment.TickCount64>=deadlineMs)throw new PreparingException();
            var proc=await worker.Ready(manual,single,deadlineMs).ConfigureAwait(false);
            worker.Stop.ThrowIfCancellationRequested();
            if(Environment.TickCount64>=deadlineMs)throw new PreparingException();
            bytes??=Pack(src,w,h);
            worker.Stop.ThrowIfCancellationRequested();
            if(Environment.TickCount64>=deadlineMs)throw new PreparingException();
            using var budget=CancellationTokenSource.CreateLinkedTokenSource(worker.Stop);
            budget.CancelAfter(readLimit);
            string reply;
            Board board;
            // Refuse a stale packet before starting the exchange. Once sent,
            // keep the original pipe budget and drain the reply while serialized.
            LiveFrameDeadline.CheckActive();
            try{
                reply=await Exchange(proc,bytes,budget.Token).ConfigureAwait(false);
                board=JsonSerializer.Deserialize<Board>(reply)??throw new InvalidDataException("没有地图读数");
                if(board.template!=(garden?"sui":"sarkaz"))throw new InvalidDataException("地图组件返回了错误主题");
                worker.Stop.ThrowIfCancellationRequested();
            }catch(Exception ex)when(ex is not OutOfMemoryException){
                worker.Stop.ThrowIfCancellationRequested();
                await worker.Fail().ConfigureAwait(false);
                worker.Stop.ThrowIfCancellationRequested();
                throw new UnavailableException();
            }
            worker.Succeeded();
            LiveFrameDeadline.CheckActive();
            if(board.Garden is {} g){
                if(garden&&!scaled&&g.Framed&&g.HudFit)g.HeaderViewport=g.VerifiedViewport;
                g.VerifiedViewport=null;
                if(canBindCounter&&g.HudFit&&board.floor is 9 or 10&&board.ok){
                    using var envelope=JsonDocument.Parse(reply);
                    if(envelope.RootElement.TryGetProperty("CounterHint",out var field)&&
                        field.ValueKind==JsonValueKind.Number&&field.TryGetInt32(out int digit)&&digit is >=1 and <=9)
                        g.FrameCounter=(new(src),digit);
                }
            }
            if(board.MindMap!=null)board.MindMap.Captured=!scaled;
            if(scaled&&board.ok){
                board.auto=false;
                if(board.Garden is {} gardenMap){
                    gardenMap.Eligible=gardenMap.Anchor=false;
                    gardenMap.Forecast=Array.Empty<GardenGuess>();
                }
                board.message+="  ·  超大画面已等比缩小，按 F5 核对预览";
            }
            worker.Stop.ThrowIfCancellationRequested();
            return board;
        }catch(PreparingException){
            if(!single)worker.MissedLiveFrame();
            throw;
        }finally{worker.Gate.Release();}
    }

    public static Stage? Resolve(Box[] words,string? caption,out bool ambiguous){
        string clean(string s)=>string.Concat(s.Where(c=>char.IsLetterOrDigit(c)||c=='·'));
        var all=words.Select(w=>clean(w.text)).Where(s=>s.Length>1).ToHashSet();
        if(caption is {Length:>0})all.Add(clean(caption));
        var choices=Catalog.Stages.Where(x=>all.Contains(clean(x.name))&&clean(x.name).Length>1).ToArray();
        ambiguous=choices.Length>0;
        if(choices.Length==0)return null;
        // 朝谒 is also the suffix of 魂灵朝谒. Prefer a distinct complete OCR title.
        if(choices.Any(x=>x.name=="魂灵朝谒")&&caption=="朝谒")
            choices=choices.Where(x=>x.name!="朝谒").ToArray();
        if(choices.Select(x=>x.name).Distinct().Count()!=1)return null;
        if(choices.Length>1){
            bool emergency=all.Contains("紧急作战")||all.Contains("紧急");
            bool normal=all.Contains("普通作战")||all.Contains("作战");
            if(normal==emergency)return null;
            choices=choices.Where(x=>x.kind==(emergency?"紧急":"普通")).ToArray();
        }
        if(choices.Length!=1)return null;
        ambiguous=false;return choices[0];
    }
    // The old vision message can be returned by a low-confidence fire
    // caption on a fully exposed board. A menu is only one possible cause.
    // Never change the board or the recognition flow for this display hint.
    internal static string ExplainMiss(Board? seen,bool garden){
        if(garden&&seen is {ok:false,template:"sui",message:"请合上残识菜单"})
            return "右上烛火未读清。请露出完整地图与数值，画面缩放也可能影响识别。";
        return seen?.message??"未定位地图";
    }
    // Both preview buttons have already been measured in physical pixels.
    // A dim boss or inside encounter still needs its own exact panel title.
    internal static bool ConfirmWideCaption(Stage? stage,Box[] words,int width,int height){
        if(stage==null||width<814||height<376||width/(double)height is <2.04 or >2.4||
           !(stage.kind=="首领"||stage.kind.StartsWith("祸乱",StringComparison.Ordinal)))return false;
        return words.Count(v=>v.text.Trim()==stage.name&&v.w>0&&v.h>0&&
            (v.x+.5*v.w)/width is >.73 and <.89&&
            (v.y+.5*v.h)/height is >.22 and <.34)==1;
    }

    // A menu obscures the road. Preserve a genuine battle detail only when
    // the exact OCR title and both preview controls occupy the same panel.
    internal static bool ConfirmSuiMenu(Stage? stage,Box[] words,int width,int height){
        if(stage==null||width<=0||height<=0)return false;
        bool In(Box b,double left,double right,double top,double bottom)=>
            b.w>0&&b.h>0&&(b.x+b.w*.5)/width>=left&&(b.x+b.w*.5)/width<=right&&
            (b.y+b.h*.5)/height>=top&&(b.y+b.h*.5)/height<=bottom;
        var titles=words.Where(b=>b.text.Trim()==stage.name&&In(b,.70,.93,.18,.40)).ToArray();
        var foes=words.Where(b=>b.text.Trim()=="敌方情报"&&In(b,.62,.78,.35,.67)).ToArray();
        var maps=words.Where(b=>b.text.Trim()=="地图"&&In(b,.74,.92,.35,.67)).ToArray();
        if(titles.Length!=1)return false;
        if(foes.Length==0&&maps.Length==0&&stage.kind=="首领"){
            // On a dark panel Windows OCR can return the two magnifier
            // pictograms instead of the captions. Only keep a resolved boss
            // with an exact caption above two aligned, similar-size icons.
            var icons=words.Where(v=>v.text.Trim()=="Q"&&In(v,.62,.92,.43,.66))
                .OrderBy(v=>v.x).ToArray();
            if(icons.Length!=2)return false;
            var l=icons[0];var r=icons[1];var boss=titles[0];
            double x0=(l.x+.5*l.w)/width,x1=(r.x+.5*r.w)/width,mid=(boss.x+.5*boss.w)/width;
            return x0<mid&&mid<x1&&x1-x0 is >.074 and <.126&&
                Math.Abs(l.y+.5*l.h-r.y-.5*r.h)<.014*height&&
                (l.y+.5*l.h-boss.y-.5*boss.h)/height is >.14 and <.36&&
                icons.All(v=>v.h/height is >.032 and <.068&&v.w/v.h is >.54 and <1.28)&&
                Math.Abs(l.h-r.h)<.18*l.h&&Math.Abs(l.w-r.w)<.18*l.w;
        }
        if(foes.Length!=1||maps.Length!=1)return false;
        var a=foes[0];var b=maps[0];var t=titles[0];
        double gap=(b.x+.5*b.w-a.x-.5*a.w)/width;
        double step=(a.y+.5*a.h-t.y-.5*t.h)/height;
        return gap is >.068 and <.145&&step is >.08 and <.38&&
            Math.Abs(a.y+.5*a.h-b.y-.5*b.h)<.024*height;
    }
    // A map node labelled “×作战” can be several columns away from a red
    // emergency detail. Only the caption and the crossed swords in that detail
    // can resolve the two otherwise identical titles. No click or map edits.
    internal static (Stage? Match,bool HasTitle) SuiBattleTitle(BitmapSource image,Box[] words){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(!Catalog.Sui||w<600||h<350||w/(double)h is <1.5 or >2.4)return default;
        var names=Catalog.Stages.Where(a=>a.kind is "普通" or "紧急").ToLookup(a=>a.name);
        var titles=words.Where(b=>b.x/w is >.69 and <.855&&b.y/h is >.18 and <.335&&
            b.h/h is >.027 and <.055&&b.w>0&&b.x+b.w<=w&&names.Contains(b.text.Trim())).ToArray();
        if(titles.Length==0)return default;
        if(titles.Length!=1||!image.IsFrozen)return (null,true);
        var t=titles[0];string name=t.text.Trim();
        if(name.Length<2)return (null,true);
        // Measure x and y separately: a resized video and the actual UI layout
        // need not share an aspect ratio. Read just this patch, never the desktop.
        double sx=t.w/name.Length/19,sy=t.h/19;
        if(sx/sy is <.74 or >1.25)return (null,true);
        int X(int i)=>(int)Math.Round(t.x+i*sx);int Y(int i)=>(int)Math.Round(t.y+i*sy);
        int l=X(-81),u=Y(-17),r=X(39)+1,bottom=Y(22)+1;
        if(l<0||u<0||r>w||bottom>h||r<=l||bottom<=u)return (null,true);
        var rect=new System.Windows.Int32Rect(l,u,r-l,bottom-u);
        int stride=3*rect.Width;var bytes=new byte[stride*rect.Height];
        BitmapSource rgb=image.Format==PixelFormats.Bgr24?image:
            new FormatConvertedBitmap(image,PixelFormats.Bgr24,null,0);
        rgb.CopyPixels(rect,bytes,stride,0);
        int hot=0,cold=0,core=0,tail=0,stem=0,label=0;
        var red=new int[4];var violet=new int[4];
        for(int x=-81;x<40;x++){
            int run=0;
            for(int y=-17;y<=22;y++){
                int i=(Y(y)-u)*stride+3*(X(x)-l);
                int blue=bytes[i],green=bytes[i+1],redValue=bytes[i+2];
                if(x< -57&&y>=-16&&y<21){
                    if(redValue>64&&redValue-blue>32&&redValue-green>30)hot++;
                    if(blue>88&&blue-green>13&&blue-redValue>7)cold++;
                }
                if(x>=0&&y< -1){
                    if(redValue>95&&redValue-blue>62&&redValue-green>67)red[x/10]++;
                    if(blue>94&&redValue>67&&blue-green>25&&blue-redValue>9)violet[x/10]++;
                }
                if(Math.Min(blue,Math.Min(redValue,green))<=143)continue;
                if(x>=0&&x<32&&y>=0&&y<19)label++;
                if(x>=-45&&x< -21&&y>=-12&&y<6)core++;
                if(x>=-43&&x< -25){
                    if(y>=14)tail++;
                    if(y>=3&&y<22)run++;
                }
            }
            stem=Math.Max(stem,run);
        }
        if(label<85||core<125)return (null,true);
        bool urgent=hot>470&&cold<55&&red[0]>=18&&red[1]>=15&&red[2]>=6&&red[3]>=6&&
            red.Max()<135&&violet.Sum()<=10&&tail>=30&&stem>=16;
        bool plain=cold>235&&hot<45&&violet[0]>=17&&violet[1]>=15&&violet[3]<=4&&
            violet.Max()<130&&red.Sum()<=10&&tail<=20&&stem<=14;
        if(plain==urgent)return (null,true);
        // Contradictory OCR immediately above the same name vetoes a read.
        foreach(var word in words){
            double dy=(t.y-word.y-.5*word.h)/sy;
            if(dy is <0 or >23||Math.Abs(word.x-t.x)>9*sx)continue;
            string s=word.text.Trim();
            if(urgent&&(s=="作战"||s=="普通作战"||s=="普通")||
               plain&&(s=="紧急"||s=="紧急作战"))return (null,true);
        }
        var matches=names[name].Where(a=>a.kind==(urgent?"紧急":"普通")).ToArray();
        return (matches.Length==1?matches[0]:null,true);
    }
    // Route OCR mixes visible nodes. The kind of a neighbouring node is
    // not evidence that the selected operation is normal or emergency.
    internal static bool RejectRouteTitle(BitmapSource image,Box[] words,Stage? candidate){
        int w=image.PixelWidth,h=image.PixelHeight;
        bool Has(string text)=>words.Any(t=>t.text.Contains(text,StringComparison.Ordinal));
        bool bottom=words.Any(t=>t.y>.74*h&&(t.text.Contains("思绪")||t.text.Contains("思维负荷")||
            t.text.Contains("收藏品")||t.text.Contains("编队")||t.text.Contains("负荷干员")));
        bool gauge=words.Any(t=>t.y<.21*h&&t.text.Contains("指挥等级"));
        bool operation=Has("刷新本节点")||Has("是否消耗")&&Has("构想");
        // A compact crossed-swords label on a route is not a battle title,
        // even with both HUD rails cropped out or hidden by a streamer.
        bool node=words.Any(t=>t.text.TrimStart().StartsWith("×",StringComparison.Ordinal)&&
            t.y>.12*h&&t.y<.84*h&&t.h<.043*h);
        bool route=node||bottom&&(gauge||Has("出发前往")||Has("思维负荷")||Has("思绪"))||
                   gauge&&Has("出发前往");
        if(!route&&!operation)return false;
        if(operation||candidate==null)return true;
        double X(Box t)=>(t.x+.5*t.w)/w;
        double Y(Box t)=>(t.y+.5*t.h)/h;
        bool enter=words.Any(t=>X(t)>.72&&Y(t) is >.55 and <.88&&
            (t.text.Contains("出发前往")||t.text.Trim()=="READYTO"));
        bool info=words.Any(t=>X(t)>.56&&Y(t) is >.34 and <.69&&
            (t.text.Trim()=="敌方情报"||t.text.Trim()=="地图"));
        if(!enter||!info)return true;
        string name=candidate.name;
        // Occasionally the OCR box includes the swords to the left of the label.
        // Only tolerate their glyphs, never an arbitrary name suffix.
        var captions=words.Where(t=>X(t) is >.66 and <.95&&Y(t) is >.15 and <.39&&t.h/h>.024&&
            t.text.Trim().TrimStart('冫','〈','《','×')==name).ToArray();
        if(captions.Length!=1)return true;
        if(candidate.kind is not ("普通" or "紧急"))return false;
        if(!image.IsFrozen)return true;
        var title=captions[0];
        double unit=title.w/title.text.Trim().Length;
        if(unit<7||unit/h is <.016 or >.069||title.h/unit is <.56 or >2.2)return true;
        double x=title.x+title.w-name.Length*unit,y=title.y+title.h;
        int l=(int)Math.Floor(x-3.8*unit),r=(int)Math.Ceiling(x-.3*unit);
        int top=(int)Math.Floor(y-1.9*unit),end=(int)Math.Ceiling(y+.1*unit);
        if(l<0||r>w||top<0||end>h||r<=l||end<=top)return true;
        var area=new System.Windows.Int32Rect(l,top,r-l,end-top);
        int stride=3*area.Width;
        var data=new byte[stride*area.Height];
        BitmapSource bgr=image.Format==PixelFormats.Bgr24?image:new FormatConvertedBitmap(image,PixelFormats.Bgr24,null,0);
        bgr.CopyPixels(area,data,stride,0);
        int hot=0,cold=0,pixels=area.Width*area.Height;
        for(int i=0;i<data.Length;i+=3){
            int b=data[i],g=data[i+1],r0=data[i+2];
            if(r0>65&&r0-b>35&&r0-g>28)hot++;
            if(b>56&&b-r0>13&&b-g>14)cold++;
        }
        return candidate.kind=="紧急"?hot<.38*pixels||cold>.13*pixels:
            cold<.30*pixels||hot>.13*pixels||words.Any(t=>X(t)>.65&&Y(t)>.4&&t.text.Contains("攻击力和生命值提升"));
    }
    public static async Task<Reading> Detect(BitmapSource image,Box[] words,int hint,bool force,string warning,bool useOcr=false){
        Board? raw=null;
        string? mapNote=null;
        try{raw=await Read(image,Catalog.Sui,force,force).ConfigureAwait(false);}
        catch(PreparingException){mapNote="地图组件正在准备。自动读取会继续，也可稍后按 F5。";}
        catch(Exception ex)when(ex is not(OutOfMemoryException or OperationCanceledException)){
            mapNote="地图组件暂不可用，可按 F5 重试或手动录入。";
        }
        LiveFrameDeadline.CheckActive();
        int w=image.PixelWidth,h=image.PixelHeight;
        if(Catalog.Sui&&raw is {ok:false,template:"sui",message:
                "界园地图 · 画面还在切换，请露出左上角返回键并停稳"})
            return new(null,null,false,warning+raw.message,words,Array.Empty<Item>(),0,w,h){CoveredTitle=true};
        var hintMap=raw?.MindMap;
        if(hintMap?.Prompt is {Length:>0} price)
            return new(null,null,false,raw!.message,words,Array.Empty<Item>(),0,w,h){Prompt=price};
        // An active operation is not a title screen. Keep its background out
        // of manual stage navigation even if OCR sees valid stage names there.
        if(Catalog.Sarkaz&&raw is {ok:false,template:"sarkaz",MindMap:not null,
                message:"节点操作中，等画面稳定"}){
            return new(null,null,false,warning+raw.message,Array.Empty<Box>(),Array.Empty<Item>(),0,w,h){CoveredTitle=true};
        }
        if(raw is {ok:true}&&raw.template==Catalog.Topic&&raw.Valid()&&(raw.auto||force)){
            if(raw.floor==0&&hint>0&&hint<=9&&force){raw.floor=hint;raw.message=SarkazData.Area(hint)+" · 手动指定区域";}
            return new(raw,null,false,warning+raw.message,words,Array.Empty<Item>(),raw.floor,w,h);
        }
        if(useOcr){
            try{words=await LocalVision.Read(image).ConfigureAwait(false);}
            catch{warning+="中文 OCR 未能启动，可手动选关。";}
        }
        LiveFrameDeadline.CheckActive();
        var names=words.Select(z=>z.text.Trim()).ToHashSet();
        var goods=RelicBridge.Names(names,true);
        string? title=hintMap?.Caption;
        Stage? stage=Resolve(words,title,out bool ambiguous);
        var detail=SuiBattleTitle(image,words);
        if(detail.HasTitle){
            stage=detail.Match;ambiguous=stage==null;
            goods=Array.Empty<Item>();
        }else if(Catalog.Sui&&stage!=null&&stage.kind is "普通" or "紧急"){
            bool hard=names.Contains("紧急")||names.Contains("紧急作战");
            bool soft=names.Contains("作战")||names.Contains("普通作战");
            if(hard&&soft||hard&&stage.kind!="紧急"||soft&&stage.kind!="普通"){stage=null;ambiguous=true;}
        }
        if(Catalog.Sui&&detail.Match==null&&raw is {ok:false,template:"sui",message:
                "界园地图 · 关卡详情挡住相邻列，请收起详情再读"})
            return new(null,null,false,warning+raw.message,words,Array.Empty<Item>(),0,w,h){CoveredTitle=true};
        const string previews="界园地图 · 关卡详情已展开，请收起后再读路线";
        if(Catalog.Sui&&raw is {ok:false,template:"sui",message:"界园地图 · 右侧面板挡住路线，请收起后再读" or previews}){
            if(ambiguous||(detail.Match==null&&!ConfirmSuiMenu(stage,words,w,h)&&
                           !(raw.message==previews&&ConfirmWideCaption(stage,words,w,h))))
                return new(null,null,false,warning+raw.message,words,Array.Empty<Item>(),0,w,h){CoveredTitle=true};
            goods=Array.Empty<Item>();
        }
        if(!string.IsNullOrEmpty(title)&&!words.Any(z=>z.text.Trim()==title))
            words=words.Append(new Box(title,.42*w,.62*h,.16*w,.09*h)).ToArray();
        if(Catalog.Sarkaz&&(stage!=null||ambiguous)&&RejectRouteTitle(image,words,stage)){
            return new(null,null,false,warning+(mapNote??"地图中有多个节点，请展开目标关卡详情后再读。"),
                Array.Empty<Box>(),Array.Empty<Item>(),0,w,h){CoveredTitle=true};
        }
        // Several battle titles are normal on the route. While the map
        // worker is busy or unavailable, keep the real failure actionable.
        if(Catalog.Sarkaz&&mapNote!=null&&stage==null&&words.Any(t=>t.y<h*.18&&t.text.Contains("指挥等级"))&&
           words.Any(t=>t.y>h*.76&&t.text.Contains("思维负荷"))&&
           words.Any(t=>t.y>h*.76&&(t.text.Contains("待编入负荷干员")||t.text.Trim()=="思绪"))){
            return new(null,null,false,warning+mapNote,Array.Empty<Box>(),Array.Empty<Item>(),0,w,h){CoveredTitle=true};
        }
        string note=ambiguous?"关名有多个变体，请按实战条件确认":stage!=null?"已定位 "+stage.Label:
            goods.Length>0?"读到物品名称，请在藏品页核对":mapNote??ExplainMiss(raw,Catalog.Sui);
        var result=new Reading(null,stage,ambiguous,warning+note,words,goods,stage?.floors.Length==1?stage.floors[0]:0,w,h);
        if(stage==null&&!ambiguous){
            try{result=result with{RosterCandidates=await RosterReader.ReadFrame(image,words,force).ConfigureAwait(false)};}
            catch(Exception e)when(e is not OutOfMemoryException){}
        }
        return result;
    }
}
