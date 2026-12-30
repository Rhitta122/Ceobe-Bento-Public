namespace Tide;

// On some PC captures only the HUD and card strips shrink. Recheck the
// header in its own coordinate space. Map centers and links always use the
// original frame. The extra anchors cannot replace an existing valid map.
internal static class SamiScale {
    internal static bool LooksInset(BitmapSource src){
        int w=src.PixelWidth,h=src.PixelHeight;
        if(h<450||Math.Abs((double)w/h-16d/9)>.022)return false;
        var crop=new CroppedBitmap(src,new Int32Rect((int)Math.Round(w*618/1280d),0,
            (int)Math.Round(w*80/1280d),(int)Math.Round(h*46/720d)));
        var target=new TransformedBitmap(crop,new ScaleTransform(80d/crop.PixelWidth,46d/crop.PixelHeight));
        var bytes=new byte[80*46];
        new FormatConvertedBitmap(target,PixelFormats.Gray8,null,0).CopyPixels(bytes,80,0);
        int dark=0,white=0;
        for(int y=12;y<31;y++){
            int z=80*y;
            for(int x=11;x<18;x++)if(bytes[z+x]<105&&bytes[z+79-x]<105)dark++;
            for(int x=21;x<58;x++)if(bytes[z+x]>179)white++;
        }
        return dark>=112&&white>=29;
    }
    internal static async Task<Reading> Retry(BitmapSource src,Reading first){
        if(first.Held!=null||first.Shop!=null||first.CoveredTitle||first.Ambiguous||!Catalog.Sami||first.Map!=null||first.Match!=null||first.Event!=""||first.RosterCandidates?.Eligible==true)return first;
        try{
            if(!LooksInset(src))return first;
            int w=src.PixelWidth,h=src.PixelHeight;
            const int W=1280,H=720;
            BitmapSource Zoom(BitmapSource data){
                var tmp=new TransformedBitmap(data,new ScaleTransform(W/(double)data.PixelWidth,H/(double)data.PixelHeight));
                return new FormatConvertedBitmap(tmp,PixelFormats.Bgra32,null,0);
            }
            var frame=new byte[W*H*4];
            Zoom(src).CopyPixels(frame,4*W,0);
            int pad=(int)Math.Round(w*.05);
            var inset=new CroppedBitmap(src,new Int32Rect(pad,0,w-pad*2,(int)Math.Round(h*.9)));
            Zoom(inset).CopyPixels(new Int32Rect(0,0,W,87),frame,W*4,0);
            var head=BitmapSource.Create(W,H,96,96,PixelFormats.Bgra32,null,frame,4*W);
            head.Freeze();
            var boxes=await SamiVision.Extra(head).ConfigureAwait(false);
            var keys=boxes.Where(a=>a.y<86&&Catalog.IceAreas.Skip(1).Take(5).Contains(a.text)).ToArray();
            if(keys.Length!=1)return first;
            int floor=Array.IndexOf(Catalog.IceAreas,keys[0].text);
            if(first.Floor>0&&floor!=first.Floor)return first;
            // The ingot number has its own right-aligned position. Never
            // reuse a reading from the transformed header for it.
            double sx=(double)w/W,sy=(double)h/H;
            var anchors=boxes.Where(x=>x.y>=90||x==keys[0])
                .Select(x=>new Box(x.text,x.x*sx,x.y*sy,x.w*sx,x.h*sy)).ToArray();
            var words=anchors.Concat(first.Words).Distinct().ToArray();
            var retry=IceReading.Detect(src,words,"",anchors,icons:true);
            if(retry.Map is not { } b||!b.Valid()||b.floor!=floor||b.nodes.Count<4||b.edges.Count<2||
               b.nodes.Select(n=>n.col).Distinct().Count()<2)return first;
            // An inset HUD retry can recover the floor behind an open drawer.
            // Validate this candidate just like the primary reading.
            if(await SamiPane.Filter(src,retry).ConfigureAwait(false) is {} pane)return pane;
            if(Scanner.SamiCombatDetail(retry) is {} detail)return detail;
            var guarded=SamiEventGuard.Apply(retry);
            if(!ReferenceEquals(guarded,retry))return first;
            return retry with{Message=retry.Message+"  ·  已复核缩放标题"};
        }catch(Exception ex)when(ex is not OutOfMemoryException){return first;}
    }
    internal static async Task<Reading> ReadAsync(BitmapSource image,int hint,bool force){
        var first=await Scanner.ReadAsync(image,hint,force).ConfigureAwait(false);
        if(Catalog.Sami&&first.Tempo!=IceTempo.None&&first.Map==null&&first.Match==null){
            // Reading this small region cannot make a battle a map or affect roster recognition.
            var detail=await IceCount.Panel(image).ConfigureAwait(false);
            if(IcePulse.Digits(detail,first.Width,first.Height).Count!=1)return first;
            var proof=await IceCount.Panel(image,true).ConfigureAwait(false);
            return first with{BattleBoxes=detail,BattleProof=proof};
        }
        var result=Catalog.Sarkaz?first:await Retry(image,first).ConfigureAwait(false);
        return WithMeter(result,image);
    }
    internal static Reading WithMeter(Reading result,BitmapSource image){
        if(result.Map==null)return result;
        // The stored preview is capped at 1440px. Keep that cap and only read
        // the numeric header at original resolution on the capture worker.
        try{return result with{CommandMeter=CommandForecast.Read(result with{Frame=image})};}
        catch(Exception e)when(e is not OutOfMemoryException){return result;}
    }
}
