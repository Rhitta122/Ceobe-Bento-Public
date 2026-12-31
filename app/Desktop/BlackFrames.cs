using System.Threading;
namespace Tide;

// One local child for the current BlackFlow view. Only anonymous pipes, no
// frame/word files. Every read uses fresh pixels and an independent serial.
// See vision/frame_bridge.py for the little-endian protocol.
internal static class BlackFrames
{
    static readonly SemaphoreSlim gate=new(1,1);
    static Session? current;
    const int Idle=60_000;
    static readonly Timer timer=new(_=>Expire(),null,Timeout.Infinite,Timeout.Infinite);
    static long last;
    internal static int Starts{get;private set;}
    internal static int Reads{get;private set;}
    internal static int Runs{get;private set;}
    internal static int Recoveries{get;private set;}

    internal static bool Provisional(Reading read,string previous){
        if(read.Ambiguous)return false;
        if(read.Map is {} map)return map.auto&&map.Valid()&&map.Signature()!=previous;
        return read.Match is {} stage&&stage.id!=previous;
    }

    static void Drop(){
        timer.Change(Timeout.Infinite,Timeout.Infinite);
        var old=current;
        current=null;
        old?.Dispose();
    }
    static void Expire(){
        if(!gate.Wait(0))return;
        try{
            if(current==null)return;
            long remain=Idle-(Environment.TickCount64-last);
            if(remain<=0)Drop();
            else timer.Change((int)remain,Timeout.Infinite);
        }finally{gate.Release();}
    }
    internal static async Task Close(){
        await gate.WaitAsync().ConfigureAwait(false);
        try{if(current!=null)await Task.Run(Drop).ConfigureAwait(false);}
        finally{gate.Release();}
    }
    internal static Task<Board> Read(BitmapSource input,Box[] words,int hint,bool portable=false)=>
        ReadScene(input,words,hint,portable,false);

    sealed record Extra(Board? replay);
    internal static Board SelectReading(ReadOnlySpan<byte> bytes,bool allowReplay){
        var first=JsonSerializer.Deserialize<Board>(bytes)??throw new InvalidDataException();
        // Manual reads keep the exact original result. A secondary reading
        // cannot become an automatic map or inject prices and projections.
        if(allowReplay&&first is {ok:true,auto:false,template:"",floor:>=1 and <=5}&&
           JsonSerializer.Deserialize<Extra>(bytes)?.replay is
             {source:"局部回看",ok:false,auto:false,rewrite:false} piece&&
           piece.floor==first.floor&&piece.template is {Length:>0}&&
           piece.template.StartsWith($"floor-{first.floor}-",StringComparison.Ordinal)&&
           piece.nodes is {Count:>=6 and <140}&&piece.nodes.Count(n=>n?.current==true)==1&&
           piece.resources is {Count:0}&&piece.inferred is {Count:0}&&
           piece is {atlas:null,sweep:null,meters:null,gold:null,savedGold:null,observed:false,auditVersion:0}){
            piece.ok=true;
            bool valid=AtlasUnion.Accept(piece);
            piece.ok=false;
            if(valid)return piece;
        }
        return first;
    }
    internal static async Task<Board> ReadScene(BitmapSource input,Box[] words,int hint,bool portable,bool allowReplay){
        if(!File.Exists(Scanner.Runtime))throw new IOException("请在完整的助手目录中运行，缺少地图组件。");
        int w=input.PixelWidth,h=input.PixelHeight;
        if(w<=0||h<=0||(long)w*h>33_554_432L)throw new InvalidDataException("图片尺寸超出地图读取范围。");
        // Copy active rows in strips. A live frame is already frozen, and a
        // local import is frozen at the loader boundary.
        if(!input.IsFrozen){
            input=input.Clone();
            input.Freeze();
        }
        var meta=JsonSerializer.SerializeToUtf8Bytes(words.Take(1024).ToArray());
        if(meta.Length>4*1024*1024)throw new InvalidDataException("文字标记过多，请重读。");
        await gate.WaitAsync().ConfigureAwait(false);
        try{
            var root=Catalog.Base;var exe=Scanner.Runtime;
            return await Task.Run(()=>{
                if(current!=null&&!current.CanReuse(root,exe))Drop();
                var worker=current??=new Session(root,exe);
                using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(16));
                using var reg=limit.Token.Register(worker.Abort);
                try{
                    var result=worker.Exchange(input,meta,hint,portable,allowReplay);
                    if(limit.IsCancellationRequested)throw new TimeoutException();
                    Reads++;
                    return result;
                }catch(Exception ex)when(ex is not OutOfMemoryException){
                    if(limit.IsCancellationRequested)throw new TimeoutException("地图读取超时，稍后重试。");
                    throw new InvalidDataException("本次读图未完成，请重读完整地图。",ex);
                }
            }).ConfigureAwait(false);
        }catch{Drop();throw;}
        finally{
            if(current!=null){last=Environment.TickCount64;timer.Change(Idle,Timeout.Infinite);}
            gate.Release();
        }
    }

    sealed class Session : IDisposable
    {
        readonly string root,exe;
        readonly Process child;
        readonly BinaryReader receive;
        readonly BinaryWriter send;
        readonly byte[] work=new byte[BlackCorridors.Batch*BlackCorridors.Features*4];
        BlackCorridors? engine;
        bool tried;
        uint serial;

        internal Session(string root,string exe){
            this.root=root;this.exe=exe;
            var info=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
                WorkingDirectory=root,RedirectStandardInput=true,RedirectStandardOutput=true,
                StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=new UTF8Encoding(false)};
            foreach(var s in new[]{"-B","-X","utf8",Path.Combine(root,"vision","frame_bridge.py")})info.ArgumentList.Add(s);
            ModelResources.Attach(info);
            child=Process.Start(info)??throw new IOException("无法启动地图组件。");
            send=new BinaryWriter(child.StandardInput.BaseStream,Encoding.UTF8,true);
            receive=new BinaryReader(child.StandardOutput.BaseStream,Encoding.UTF8,true);
            Starts++;
        }
        internal bool CanReuse(string folder,string program)=>root==folder&&exe==program&&!child.HasExited;
        void Native(){
            if(tried)return;
            tried=true;
            // Older systems may lack the ONNX opset or the bounded-thread
            // interface. All unsupported loads use the bundled OpenCV path.
            if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,22621))return;
            try{engine=new BlackCorridors(Path.Combine(root,"vision","corridor.onnx"));}
            catch(Exception ex)when(ex is not OutOfMemoryException){engine=null;}
        }
        void ReadExact(byte[] data,int count){
            for(int offset=0;offset<count;){
                int n=receive.Read(data,offset,count-offset);
                if(n==0)throw new EndOfStreamException();
                offset+=n;
            }
        }
        void Rows(BitmapSource source){
            BitmapSource rgb=source.Format==PixelFormats.Bgr24?source:new FormatConvertedBitmap(source,PixelFormats.Bgr24,null,0);
            int stride=checked(source.PixelWidth*3);
            if(stride>work.Length)throw new InvalidDataException();
            int block=Math.Min(256,work.Length/stride);
            for(int y=0;y<source.PixelHeight;y+=block){
                int height=Math.Min(block,source.PixelHeight-y);
                rgb.CopyPixels(new Int32Rect(0,y,source.PixelWidth,height),work,stride,0);
                send.Write(work,0,stride*height);
            }
        }
        internal Board Exchange(BitmapSource picture,byte[] meta,int floor,bool portable,bool allowReplay){
            if(!portable)Native();
            bool accelerated=!portable&&engine!=null;
            if(++serial==0)serial=1;
            try{
                send.Write(0x31464D42u); // BMF1
                send.Write(serial);send.Write(picture.PixelWidth);send.Write(picture.PixelHeight);
                send.Write(floor);send.Write(meta.Length);send.Write(accelerated?1:0);
                send.Write(meta);
                Rows(picture);send.Flush();
                // Bounded conversation: a few fixed-size batches on each lattice
                // and then one JSON board. No stale reply on termination.
                for(int i=0;i<72;i++){
                    if(receive.ReadUInt32()!=0x31524D42u||receive.ReadUInt32()!=serial)throw new InvalidDataException();
                    int n=receive.ReadInt32();
                    if(n<0&&n>=-1024*1024){
                        ReadExact(work,-n);
                        return SelectReading(work.AsSpan(0,-n),allowReplay);
                    }
                    if(!accelerated||engine==null||n is <1 or >BlackCorridors.Batch)throw new InvalidDataException();
                    ReadExact(work,n*BlackCorridors.Features*4);
                    float[]? result=null;
                    try{result=engine.Scores(work,n);Runs++;}
                    catch(Exception ex)when(ex is not OutOfMemoryException){
                        engine.Dispose();engine=null;accelerated=false;Recoveries++;
                    }
                    send.Write(result?.Length??0);
                    if(result!=null)foreach(float v in result)send.Write(v);
                    send.Flush();
                }
                throw new InvalidDataException();
            }finally{Array.Clear(work);}
        }
        internal void Abort(){
            try{if(!child.HasExited)child.Kill();}
            catch(Exception e)when(e is InvalidOperationException or System.ComponentModel.Win32Exception){}
        }
        public void Dispose(){
            try{
                if(!child.HasExited){
                    child.StandardInput.Close();
                    if(!child.WaitForExit(550))Abort();
                }
            }catch(Exception e)when(e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception){Abort();}
            finally{engine?.Dispose();child.Dispose();}
        }
    }
}
