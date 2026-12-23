using System.Globalization;
using System.Threading;
using System.Threading.Channels;
using System.Security.Cryptography;

namespace Tide;

internal static partial class ReplayImport {
    const int W=1280,H=720;
    // Newer FFmpeg builds require the per-stream spelling. Both modes preserve
    // original timestamps, without filling gaps with duplicates.
    internal static bool UseFrameMode {get;set;}
    internal static string? Decoder(){
        var configured=Environment.GetEnvironmentVariable("TIDE_FFMPEG");
        if(configured!=null&&Local(configured))return configured;
        // On this PC an installed media package already supplies FFmpeg. Only
        // use the exact verified build, after the user chooses a local video.
        var bundled=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Programs\OhMyGame\resources\app.asar.unpacked\node_modules\ffmpeg-static\ffmpeg.exe");
        if(Local(bundled)){
            try{
                using var stream=File.OpenRead(bundled);
                using var sha=SHA256.Create();
                if(Convert.ToHexString(sha.ComputeHash(stream))=="04E1307997530F9CF2FE35CBA2CA7E8875CA91DA02F89D6C7243DF819C94AD00")return bundled;
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        foreach(var dir in new[]{AppContext.BaseDirectory,Path.Combine(AppContext.BaseDirectory,"tools")}
                .Concat((Environment.GetEnvironmentVariable("PATH")??"").Split(';'))){
            var file=Path.Combine(dir.Trim('"'),"ffmpeg.exe");
            if(Local(file))return file;
        }
        return null;
    }
    internal static bool Local(string path){
        try{
            return Path.IsPathFullyQualified(path)&&path.Length>3&&path[1]==':'&&
                new DriveInfo(path[..3]).DriveType!=DriveType.Network&&File.Exists(path);
        }catch{return false;}
    }
    static Process Start(string exe,string path,params string[] args)=>Launch(exe,path,args,0,0,null);
    static Process Launch(string exe,string path,string[] args,int start,int length,Channel<int>? times,bool strict=false){
        if(!Local(exe)||!Local(path))throw new IOException("请选本机文件");
        var psi=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=AppContext.BaseDirectory};
        // Never interpret playlists, network URLs, scripts or arbitrary container formats.
        string format=Path.GetExtension(path).ToLowerInvariant() switch{
            ".mp4" or ".mov" or ".m4v"=>"mov",".mkv" or ".webm"=>"matroska",
            _=>throw new InvalidDataException("仅支持 MP4、MOV、M4V、MKV、WebM")
        };
        var options=new List<string>{"-v",times==null?"error":"info","-protocol_whitelist","file,pipe"};
        if(!string.Equals(Path.GetFileName(exe),"ffprobe.exe",StringComparison.OrdinalIgnoreCase))
            options.AddRange(new[]{"-nostdin","-threads","2","-filter_threads","2"});
        if(times!=null){
            options.AddRange(new[]{"-hide_banner","-nostats"});
            if(strict)options.Add("-xerror");
            if(start!=0||!strict)options.AddRange(new[]{"-ss",start.ToString(CultureInfo.InvariantCulture)});
            if(length>0)options.AddRange(new[]{"-t",length.ToString(CultureInfo.InvariantCulture)});
        }
        foreach(var a in options.Concat(new[]{"-f",format,"-i",path}).Concat(args))
            psi.ArgumentList.Add(a);
        var p=Process.Start(psi)??throw new IOException("未能启动本机解码器");
        if(times!=null)p.ErrorDataReceived+=(_,e)=>{
            if(e.Data==null){times.Writer.TryComplete();return;}
            // showinfo comes after settb=1/FPS. Keep only its numeric time bucket,
            // not file metadata, decoder logs or a copy of the frame.
            if(!e.Data.StartsWith("[Parsed_showinfo_",StringComparison.Ordinal))return;
            int at=e.Data.IndexOf(" pts:",StringComparison.Ordinal);
            int end=e.Data.IndexOf(" pts_time:",StringComparison.Ordinal);
            if(at>=0&&end>at+5&&int.TryParse(e.Data.AsSpan(at+5,end-at-5),NumberStyles.Integer,
                CultureInfo.InvariantCulture,out int stamp))times.Writer.TryWrite(stamp);
        };
        p.BeginErrorReadLine(); // Drain, without displaying or logging file metadata.
        return p;
    }
    static void Stop(Process proc){try{if(!proc.HasExited)proc.Kill();}catch{}}
    internal static async Task<int> Duration(string exe,string path,CancellationToken token){
        string probe=Path.Combine(Path.GetDirectoryName(exe)!,"ffprobe.exe");
        if(!Local(probe))return 0;
        try{
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(12));
            using var p=Start(probe,path,"-show_entries","format=duration","-of","csv=p=0");
            using var stop=timeout.Token.Register(()=>Stop(p));
            var output=await p.StandardOutput.ReadToEndAsync();
            await p.WaitForExitAsync(timeout.Token);
            if(p.ExitCode==0&&double.TryParse(output,NumberStyles.Float,CultureInfo.InvariantCulture,out double n)
                &&n>0&&n<int.MaxValue)return (int)Math.Ceiling(n);
        }catch{token.ThrowIfCancellationRequested();}
        return 0;
    }
    internal static async Task<int> Frames(string exe,string path,Func<BitmapSource,int,Task> visit,CancellationToken token,
        int fps=0,int start=0,int length=0,bool strict=false){
        token.ThrowIfCancellationRequested();
        var times=fps==0?null:Channel.CreateUnbounded<int>();
        // Select distinct input frames, never duplicate them to reach the requested
        // rate. Retain gaps for sparse/VFR recordings so they break frame stability.
        string filter=fps==0?@"select=isnan(prev_selected_t)+gte(t-prev_selected_t\,0.98)":
            $@"select=isnan(prev_selected_t)+gt(floor(t*{fps}+0.0001)\,floor(prev_selected_t*{fps}+0.0001)),setpts=floor(PTS*TB*{fps}+0.0001)/TB/{fps},settb=1/{fps},showinfo=checksum=0";
        using var proc=Launch(exe,path,new[]{"-map","0:v:0","-an","-sn","-dn",
            "-vf",filter+",scale=1280:720:force_original_aspect_ratio=decrease,pad=1280:720:(ow-iw)/2:(oh-ih)/2",
            "-threads","2",UseFrameMode?"-fps_mode":"-vsync",UseFrameMode?"passthrough":"0","-f","rawvideo","-pix_fmt","bgra","pipe:1"},start,length,times,strict);
        using var stop=token.Register(()=>Stop(proc));
        var stream=proc.StandardOutput.BaseStream;
        int tick=0;
        var raw=new byte[W*H*4];
        try{
            while(true){
                token.ThrowIfCancellationRequested();
                int offset=0;
                while(offset<raw.Length){
                    int n=await stream.ReadAsync(raw.AsMemory(offset),token);
                    if(n==0)break;
                    offset+=n;
                }
                token.ThrowIfCancellationRequested();
                if(offset==0)break;
                if(offset!=raw.Length)throw new InvalidDataException("录像尾帧不完整");
                var frame=BitmapSource.Create(W,H,96,96,PixelFormats.Bgra32,null,raw,W*4);
                frame.Freeze();
                tick++;
                int index=times==null?tick:checked(start*fps+1+await times.Reader.ReadAsync(token).AsTask()
                    .WaitAsync(TimeSpan.FromSeconds(15),token));
                await visit(frame,index);
            }
            await proc.WaitForExitAsync(token);
            if(proc.ExitCode!=0||tick==0&&times==null)throw new InvalidDataException("解码失败，请检查录像与 FFmpeg");
            if(strict&&times!=null&&times.Reader.TryRead(out _))throw new InvalidDataException("解码帧和时间戳数量不同");
            return tick;
        }finally{Stop(proc);}
    }
    internal static async Task<List<Pairing>> Scan(string[] paths,string? exe,
        Action<int,int,int> progress,CancellationToken token){
        var collector=new Collector();
        int total=exe==null?paths.Length:await Duration(exe,paths[0],token);
        async Task Visit(BitmapSource image,int tick){
            token.ThrowIfCancellationRequested();
            progress(tick,total,collector.Pairs.Count);
            // Skip combat and menu frames using the cheap region-anchor pre-pass.
            // Independent full-frame OCR still has to pass twice for each view.
            if(!Catalog.Sami)throw new InvalidOperationException("已离开萨米主题");
            Board? map=null;
            if((await SamiVision.Extra(image)).Length>0){
                token.ThrowIfCancellationRequested();
                map=(await Scanner.ReadAsync(image,0,false)).Map;
            }
            collector.Add(tick,map);
            token.ThrowIfCancellationRequested();
        }
        if(exe!=null)await Frames(exe,paths[0],Visit,token);
        else{
            var hashes=new HashSet<string>();
            for(int i=0;i<paths.Length;i++){
                token.ThrowIfCancellationRequested();
                string file=paths[i];
                if(!Local(file))throw new IOException("请选本机截图");
                using(var input=File.OpenRead(file)){
                    using var sha=SHA256.Create();
                    var hash=Convert.ToHexString(await sha.ComputeHashAsync(input,token));
                    if(!hashes.Add(hash))continue; // Copies are not independent frames.
                }
                await Visit(LocalVision.Load(file),i+1);
            }
        }
        return collector.Pairs;
    }
    // Offline smoke test: ffmpeg -f lavfi -i color=c=black:s=1280x720:r=10:d=5
    //   -c:v mpeg4 -y smoke.mp4     then await ReplayImport.CheckVideo(path).
    internal static async Task CheckVideo(string path){
        var decoder=Decoder()??throw new FileNotFoundException("未找到 FFmpeg");
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(40));
        int count=await Frames(decoder,path,(img,n)=>{
            if(!img.IsFrozen||img.PixelWidth!=W||img.PixelHeight!=H)throw new InvalidDataException("帧尺寸错误");
            return Task.CompletedTask;
        },timeout.Token);
        if(count<4)throw new InvalidDataException("解码帧数不足");
        int last=0;
        int sliced=await Frames(decoder,path,(_,tick)=>{
            if(tick<=last||tick>4)throw new InvalidDataException("录像采样时钟异常");
            last=tick;
            return Task.CompletedTask;
        },timeout.Token,2,0,2);
        if(sliced==0)throw new InvalidDataException("录像分片读取失败");
        using var cancel=new CancellationTokenSource();
        try{
            await Frames(decoder,path,(_,_)=>{cancel.Cancel();return Task.CompletedTask;},cancel.Token);
            throw new InvalidDataException("未能停止解码");
        }catch(OperationCanceledException) when(cancel.IsCancellationRequested){}
    }
}
