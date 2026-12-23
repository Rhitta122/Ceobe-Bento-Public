namespace Tide;
public static partial class Entry {
 [STAThread] public static int Main(string[] args){
#if TIDE_STUDY_PREVIEW
    if(args.Length==1&&args[0]=="--study-recall-pipe")return RouteReplay.Recall();
    if(args.Length==1&&args[0]=="--study-route-pipe")return RouteReplay.Run();
    if(args.Length==1&&args[0] is "--study-roster-pipe" or "--study-roster-stream" or "--study-board-stream" or "--study-meter-stream"){
        try{
            Catalog.Set(true);
            using var input=Console.OpenStandardInput();
            using var output=Console.OpenStandardOutput();
            bool multi=args[0].EndsWith("-stream");
            using var reader=new BinaryReader(input);
            do{
                using var stream=new MemoryStream();
                if(multi){
                    int len=reader.ReadInt32();
                    if(len==0)break;
                    if(len<16||len>34000000)return 3;
                    stream.Write(reader.ReadBytes(len));
                }else input.CopyTo(stream);
                stream.Position=0;
                var img=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                img.Freeze();
                var watch=Stopwatch.StartNew();
                if(args[0]=="--study-meter-stream"){
                    output.Write(JsonSerializer.SerializeToUtf8Bytes(new{signal=SignalReader.Read(img),SignalReader.Detail}));
                    output.WriteByte(10);output.Flush();continue;
                }
                if(args[0]=="--study-board-stream"){
                    var read=Task.Run(()=>Scanner.ReadAsync(img,0,false)).GetAwaiter().GetResult();
                    long elapsed=watch.ElapsedMilliseconds;
                    var old=IceReading.Detect(img,read.Words,"",read.Anchors);
                    var second=Task.Run(()=>SamiScale.Retry(img,read)).GetAwaiter().GetResult();
                    output.Write(JsonSerializer.SerializeToUtf8Bytes(new{w=img.PixelWidth,h=img.PixelHeight,read.Map,read.Floor,elapsed,plain=old.Map,signal=SignalReader.Read(img),scaled=second.Map}));
                    output.WriteByte(10);output.Flush();continue;
                }
                var words=Task.Run(()=>LocalVision.Read(img)).GetAwaiter().GetResult();
                long ocr=watch.ElapsedMilliseconds;
                var test=Task.Run(()=>RosterReader.ReadFrame(img,words,true)).GetAwaiter().GetResult();
                long ms=watch.ElapsedMilliseconds;
                var json=JsonSerializer.SerializeToUtf8Bytes(new{w=img.PixelWidth,h=img.PixelHeight,words,test,ocr,ms});
                output.Write(json);
                if(multi){output.WriteByte(10);output.Flush();}
            }while(multi);
            return 0;
        }catch(Exception e){Console.OpenStandardError().Write(Encoding.UTF8.GetBytes(e.Message));return 2;}
    }
#endif
    if(args.Length==3 && args[0]=="--ocr"){
        try {var pic=LocalVision.Load(args[1]); var boxes=Task.Run(()=>LocalVision.Read(pic)).GetAwaiter().GetResult();
        File.WriteAllText(args[2],JsonSerializer.Serialize(boxes));return 0;}
        catch(Exception e){File.WriteAllText(args[2],e.ToString());return 1;}
    }
    if(args.Length==2&&args[0]=="--probe-game"){
        if(!UseStatement.Accepted(UpdateSlots.Home))return 25;
        string summary;int result=0;
        try{
            var t=WindowsList.Auto()??throw new InvalidOperationException("当前没有可用的官服窗口");
            if(WindowsList.IsIconic(t.Handle))throw new InvalidOperationException("游戏已最小化，未恢复或切换窗口");
            IntPtr foreground=WindowsList.GetForegroundWindow();
            using var capture=new GameCapture();
            var pic=capture.GrabAsync(t.Handle).GetAwaiter().GetResult()??throw new InvalidOperationException("窗口尚无画面");
            var plane=new FormatConvertedBitmap(pic,PixelFormats.Gray8,null,0);
            var bytes=new byte[plane.PixelWidth*plane.PixelHeight];plane.CopyPixels(bytes,plane.PixelWidth,0);
            int contrast=bytes.Max()-bytes.Min();
            if(contrast<10)throw new InvalidOperationException("窗口采集接近纯色");
            var words=Task.Run(()=>LocalVision.Read(pic)).GetAwaiter().GetResult();
            summary=$"官服进程窗口匹配，WGC 获取 {pic.PixelWidth} × {pic.PixelHeight} 非纯色客户区，系统 OCR 返回 {words.Length} 段。采集前后前台窗口相同 {foreground==WindowsList.GetForegroundWindow()}。";
        }catch(Exception e){result=2;summary=e.Message;}
        File.WriteAllText(args[1],summary);return result;
    }
    return Start(args);
 }
}

