using System.Threading;
namespace Tide;

// One isolated child process per active theme. The local pipe carries the
// selected game's client pixels, not file names or external requests.
internal static class StoryVision
{
    static readonly SemaphoreSlim gate=new(1,1);
    static readonly Process?[] pool=new Process?[2];
    static Process Open(int slot){
        if(pool[slot] is {HasExited:false} ready)return ready;
        pool[slot]?.Dispose();pool[slot]=null;
        if(!File.Exists(Scanner.Runtime))throw new FileNotFoundException("缺少本地运行环境");
        var info=new ProcessStartInfo(Scanner.Runtime){
            UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
            WorkingDirectory=Catalog.Base,RedirectStandardInput=true,RedirectStandardOutput=true,
            StandardOutputEncoding=new UTF8Encoding(false),StandardInputEncoding=new UTF8Encoding(false)
        };
        foreach(var s in new[]{"-B","-X","utf8",Path.Combine(Catalog.Base,"vision",slot==1?"sui":"sarkaz",slot==1?"scaled.py":"live.py"),"--frames"})info.ArgumentList.Add(s);
        return pool[slot]=Process.Start(info)??throw new IOException("无法启动地图组件");
    }
    static void DisposeWorker(int slot){
        var p=pool[slot];pool[slot]=null;
        if(p==null)return;
        try{
            if(!p.HasExited){p.StandardInput.Close();if(!p.WaitForExit(550))p.Kill();}
        }catch(Exception e)when(e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception){}
        finally{p.Dispose();}
    }
    public static async Task Close(){
        await gate.WaitAsync().ConfigureAwait(false);
        try{if(pool.Any(p=>p!=null))await Task.Run(()=>{DisposeWorker(0);DisposeWorker(1);}).ConfigureAwait(false);}finally{gate.Release();}
    }
    public static async Task<Board> Parse(BitmapSource src,bool garden=false){
        int slot=garden?1:0;
        int w=src.PixelWidth,h=src.PixelHeight;
        if(!Emulation.WithinBudget(w,h))throw new InvalidDataException("图像尺寸不适合识图");
        // A full 8K window fits capture but exceeds both readers' input contract.
        // Keep the complete field and leave HUD OCR on the original image.
        bool scaled=(long)w*h>26_000_000;
        if(scaled){
            src=new TransformedBitmap(src,new ScaleTransform(.5,.5));
            w=src.PixelWidth;h=src.PixelHeight;
        }
        BitmapSource bgr=src.Format==PixelFormats.Bgr24?src:new FormatConvertedBitmap(src,PixelFormats.Bgr24,null,0);
        var bytes=new byte[w*h*3+8];
        BitConverter.TryWriteBytes(bytes.AsSpan(0,4),w);
        BitConverter.TryWriteBytes(bytes.AsSpan(4,4),h);
        bgr.CopyPixels(bytes,3*w,8);
        await gate.WaitAsync().ConfigureAwait(false);
        try{
            using var budget=new CancellationTokenSource(TimeSpan.FromSeconds(9));
            var proc=Open(slot);
            await proc.StandardInput.BaseStream.WriteAsync(bytes.AsMemory(),budget.Token).ConfigureAwait(false);
            await proc.StandardInput.BaseStream.FlushAsync(budget.Token).ConfigureAwait(false);
            string? reply=await proc.StandardOutput.ReadLineAsync().WaitAsync(budget.Token).ConfigureAwait(false);
            if(string.IsNullOrEmpty(reply)||reply.Length>100000)throw new InvalidDataException("地图组件没有返回有效读数");
            var board=JsonSerializer.Deserialize<Board>(reply)??throw new InvalidDataException("没有地图读数");
            if(board.MindMap!=null)board.MindMap.Captured=!scaled;
            if(scaled&&board.ok){
                board.auto=false;
                if(board.Garden is {} gardenMap){
                    gardenMap.Eligible=gardenMap.Anchor=false;
                    gardenMap.Forecast=Array.Empty<GardenGuess>();
                }
                board.message+="  ·  超大画面已等比缩小，按 F5 核对预览";
            }
            return board;
        }catch{
            if(pool[slot] is {} worker){try{if(!worker.HasExited)worker.Kill();}catch(InvalidOperationException){}}
            DisposeWorker(slot);throw;
        }finally{gate.Release();}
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
    public static async Task<Reading> Detect(BitmapSource image,Box[] words,int hint,bool force,string warning,bool useOcr=false){
        Board? raw=null;
        try{raw=await Parse(image,Catalog.Sui).ConfigureAwait(false);}
        catch(Exception ex)when(ex is not OutOfMemoryException){warning+="地图组件暂不可用，可导入或手动录入。";}
        int w=image.PixelWidth,h=image.PixelHeight;
        var hintMap=raw?.MindMap;
        if(hintMap?.Prompt is {Length:>0} price)
            return new(null,null,false,raw!.message,words,Array.Empty<Item>(),0,w,h){Prompt=price};
        if(raw is {ok:true}&&raw.template==Catalog.Topic&&raw.Valid()&&(raw.auto||force)){
            if(raw.floor==0&&hint>0&&hint<=9&&force){raw.floor=hint;raw.message=SarkazData.Area(hint)+" · 手动指定区域";}
            return new(raw,null,false,warning+raw.message,words,Array.Empty<Item>(),raw.floor,w,h);
        }
        if(useOcr){
            try{words=await LocalVision.Read(image).ConfigureAwait(false);}
            catch{warning+="中文 OCR 未能启动，可手动选关。";}
        }
        var names=words.Select(z=>z.text.Trim()).ToHashSet();
        var goods=RelicBridge.Names(names,true);
        string? title=hintMap?.Caption;
        Stage? stage=Resolve(words,title,out bool ambiguous);
        if(Catalog.Sui&&stage!=null&&stage.kind is "普通" or "紧急"){
            bool hard=names.Contains("紧急")||names.Contains("紧急作战");
            bool soft=names.Contains("作战")||names.Contains("普通作战");
            if(hard&&soft||hard&&stage.kind!="紧急"||soft&&stage.kind!="普通"){stage=null;ambiguous=true;}
        }
        if(!string.IsNullOrEmpty(title)&&!words.Any(z=>z.text.Trim()==title))
            words=words.Append(new Box(title,.42*w,.62*h,.16*w,.09*h)).ToArray();
        string note=ambiguous?"关名有多个变体，请按实战条件确认":stage!=null?"已定位 "+stage.Label:
            goods.Length>0?"读到物品名称，请在藏品页核对":ExplainMiss(raw,Catalog.Sui);
        var result=new Reading(null,stage,ambiguous,warning+note,words,goods,stage?.floors.Length==1?stage.floors[0]:0,w,h);
        if(stage==null&&!ambiguous){
            try{result=result with{RosterCandidates=await RosterReader.ReadFrame(image,words,force).ConfigureAwait(false)};}
            catch(Exception e)when(e is not OutOfMemoryException){}
        }
        return result;
    }
}
