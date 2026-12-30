using Bento.Strategy;
namespace Tide;

// A heading anchors regular lists. In Sui and Blackflow a scrolled page can
// be verified by aligned rows, footer and independent, complete item names.
// Other screens keep their existing candidates; no purchase or award is inferred.
internal sealed record HeldSheet(Item[] Items,int Unread){
    // Ephemeral only. A cropped status badge must not be interpreted as unused.
    internal string[] CroppedStatus { get; init; }=Array.Empty<string>();
    // A complete name and icon establish identity, not current usability.
    internal bool ReviewOnly {get;init;}
    // Informational only. A shared icon cannot put a grade in the candidate set.
    internal string UnresolvedSeries {get;init;}="";
    internal bool Visit {get;init;}
    internal bool OutOfOrder {get;init;}
    internal long VisitId {get;init;}
    internal int Parts {get;init;}
    internal string[] Separate {get;init;}=Array.Empty<string>();
    internal DrawerPage? Drawer {get;init;}
    internal string[] Earlier {get;init;}=Array.Empty<string>();
    internal string Key=>(ReviewOnly?"verify|":"")+Unread+"|"+string.Join("|",Items.Select(i=>i.id))+
        (Visit?"|scroll"+VisitId+":"+Parts+"|"+string.Join("|",Separate):"")+
        (Earlier.Length==0?"":"|seen:"+string.Join("|",Earlier))+
        (UnresolvedSeries.Length==0?"":"|series:"+UnresolvedSeries)+
        (CroppedStatus.Length==0?"":"|?"+string.Join("|",CroppedStatus));
    internal string Summary=>(ReviewOnly?"背包候选 ":"已持有 ")+Items.Length+" 件"+(Unread>0?" · "+Unread+" 待辨":"");
}
internal static class HeldReader {
    internal static bool HasHeader(IEnumerable<Box> words,int w,int h)=>w>0&&h>0&&words.Any(t=>
        t.x/w is >.08 and <.34&&t.y/h is >=0 and <.14&&t.h/h is >.011 and <.050&&
        RelicNames.Fold(t.text) is "已持有的战术道具" or "已持有的收藏品" or "已获得的收藏品" or "已持有的藏品");
    // Some 720p headers lose 品 in the full pass. Re-read the whole heading
    // including the next cells. A prefix, or a title followed by more words, is insufficient.
    static async Task<bool> ConfirmHeading(BitmapSource src,Box[] words){
        int w=src.PixelWidth,h=src.PixelHeight;
        var word=words.FirstOrDefault(t=>t.x/w is >.08 and <.34&&t.y/h is >=0 and <.14&&
            t.h/h is >.011 and <.050&&t.w/t.h is >4 and <8&&
            RelicNames.Fold(t.text) is "已持有的收藏" or "已获得的收藏");
        if(word==null)return false;
        double step=word.w/6;
        int x=(int)(word.x-2),y=(int)(word.y-3),cw=(int)(step*8.75),ch=(int)(word.h+6);
        if(x<0||y<0||cw<12||ch<8||x+cw>w||y+ch>h)return false;
        try{
            var buf=new byte[cw*ch*4];src.CopyPixels(new Int32Rect(x,y,cw,ch),buf,cw*4,0);
            const int gap=3;
            int pad=ch/2,stride=cw+2*pad+10*gap;
            var gray=Enumerable.Repeat((byte)255,stride*(ch+pad*2)).ToArray();
            for(int j=0;j<ch;j++)for(int i=0;i<cw;i++){
                int k=(j*cw+i)*4;
                int lum=Math.Min(buf[k],Math.Min(buf[k+1],buf[k+2]));
                int offset=i+pad+gap*Math.Max(0,(int)((i-2)/step));
                gray[(j+pad)*stride+offset]=(byte)(255-Math.Clamp((lum-45)*2,0,255));
            }
            var img=BitmapSource.Create(stride,ch+pad*2,96,96,PixelFormats.Gray8,null,gray,stride);
            img.Freeze();
            var text=await LocalVision.Read(img).ConfigureAwait(false);
            return RelicNames.Fold(string.Concat(text.OrderBy(b=>b.x).Select(b=>b.text)))==RelicNames.Fold(word.text)+"品";
        }catch(Exception e)when(e is not OutOfMemoryException){return false;}
    }
    internal static Item? Resolve(string raw){
        var key=RelicNames.Fold(raw).Replace("纟合","给");
        if(key.Length is <2 or >30)return null;
        var matches=RelicBridge.Names(new[]{key}).Where(i=>i.type=="收藏品"&&i.id!=""&&
            RelicBridge.Match(i.id,i.name)!=null).DistinctBy(i=>i.id).ToArray();
        return matches.Length==1?matches[0]:null;
    }
    // Split by physical line and strip the translucent map, captions and price text.
    // All coordinates are relative to the capture, not the Windows display scale.
    static IEnumerable<Int32Rect> Bands(BitmapSource frame){
        int w=frame.PixelWidth,h=frame.PixelHeight;
        int gap=Math.Max(2,h/270);
        foreach(double start in new[]{.174,.448,.722}){
            int x0=(int)((start-.016)*w),y0=(int)(.032*h);
            int width=(int)(.211*w),height=(int)(.861*h);
            var buf=new byte[width*height*4];
            frame.CopyPixels(new Int32Rect(x0,y0,width,height),buf,width*4,0);
            int begin=-1,last=-1,left=width,right=0;
            for(int y=0;y<=height+gap;y++){
                int a=width,b=0,n=0;
                if(y<height)for(int x=0;x<width;x++){
                    int p=(y*width+x)*4;
                    if(!Cyan(buf,p))continue;
                    if(x<.067*w)n++;
                    a=Math.Min(a,x);b=x;
                }
                if(n>=Math.Max(2,w/670)){
                    if(begin<0)begin=y;
                    last=y;left=Math.Min(left,a);right=Math.Max(right,b);
                }else if(begin>=0&&y-last>gap){
                    if(last-begin+1>=h*.016&&last-begin+1<h*.036&&right-left>=.017*w&&left<.041*w)
                        yield return new Int32Rect(x0+left,y0+begin,right-left+1,last-begin+1);
                    begin=-1;left=width;right=0;
                }
            }
        }
    }
    static bool Cyan(byte[] buf,int p)=>buf[p]>110&&buf[p+1]>110&&
        Math.Min(buf[p],buf[p+1])-buf[p+2]>46&&Math.Abs(buf[p]-buf[p+1])<56;
    static async Task<Item?> Reread(BitmapSource src,Int32Rect band,string pageText){
        static bool SandTable(string text){
            string folded=RelicNames.Fold(text);
            return folded.Length is >=2 and <=4&&folded.StartsWith("沙盘",StringComparison.Ordinal);
        }
        bool sandTable=SandTable(pageText);
        int w=band.Width,h=band.Height,pad=h/2+3;
        var pixels=new byte[w*h*4];src.CopyPixels(band,pixels,w*4,0);
        var clean=new byte[(w+2*pad)*(h+2*pad)];
        Array.Fill(clean,(byte)255);
        for(int j=0;j<h;j++)for(int i=0;i<w;i++){
            int p=(j*w+i)*4;
            if(Cyan(pixels,p))clean[(j+pad)*(w+2*pad)+i+pad]=(byte)Math.Max(0,255-(pixels[p+1]-pixels[p+2])*2);
        }
        var image=BitmapSource.Create(w+2*pad,h+2*pad,96,96,PixelFormats.Gray8,null,clean,w+2*pad);
        image.Freeze();
        var labels=await LocalVision.Read(image).ConfigureAwait(false);
        var line=string.Concat(labels.OrderBy(b=>b.x).Select(b=>b.text));
        sandTable|=SandTable(line);
        var result=Resolve(line);
        if(result!=null)return result;
        var padded=new Int32Rect(band.X-pad,band.Y-pad,Math.Min(src.PixelWidth-band.X+pad,w+pad*2),h+pad*2);
        if(padded.X<0||padded.Y<0||padded.Y+padded.Height>src.PixelHeight)return null;
        var crop=new CroppedBitmap(src,padded);crop.Freeze();
        foreach(double factor in new[]{1d,31d/h}){
            var alt=new TransformedBitmap(crop,new ScaleTransform(factor,factor));alt.Freeze();
            var retry=await LocalVision.Read(alt).ConfigureAwait(false);
            var name=string.Concat(retry.OrderBy(t=>t.x).Select(t=>t.text));
            if(Resolve(name) is {} exact)return exact;
            sandTable|=SandTable(name);
        }
        // This fallback requires both the title and independent evidence in the
        // final printed glyph. A missing or ambiguous suffix is never filled in.
        if(sandTable&&Catalog.Topic=="blackflow"){
            var mark=new byte[w*h];
            for(int i=0;i<mark.Length;i++){
                int p=i*4;
                if(Cyan(pixels,p))mark[i]=(byte)Math.Clamp((pixels[p+1]-pixels[p+2])*255/186,0,255);
            }
            if(SandTableMark.Read(mark,w,h) is {} full)return Resolve(full);
            return null;
        }
        // Very small Han glyphs can touch in the OCR input. Make one more pass
        // at the actual pixels with narrow gutters. Never complete a partial
        // name from a dictionary prefix or infer a roman/Greek grade.
        if(src.PixelHeight<=900&&h is >=10 and <=23){
            int cells=(int)Math.Round(w/(double)h);
            if(cells is >=2 and <=10){
                const int gap=3;
                int margin=Math.Max(5,h/3),stride=w+margin*2+gap*(cells-1);
                var spaced=new byte[stride*(h+margin*2)];
                Array.Fill(spaced,(byte)255);
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                    int p=(y*w+x)*4;
                    int contrast=Math.Min(pixels[p],pixels[p+1])-pixels[p+2]-9;
                    int offset=x+gap*(x*cells/w);
                    spaced[(y+margin)*stride+margin+offset]=(byte)(255-Math.Clamp(contrast*255/177,0,255));
                }
                var plane=BitmapSource.Create(stride,h+margin*2,96,96,PixelFormats.Gray8,null,spaced,stride);
                plane.Freeze();
                var enlarged=new TransformedBitmap(plane,new ScaleTransform(30d/h,30d/h));enlarged.Freeze();
                var pass=await LocalVision.Read(enlarged).ConfigureAwait(false);
                var name=string.Concat(pass.OrderBy(b=>b.x).Select(b=>b.text));
                if(Resolve(name) is {} match&&match.name.Length==cells&&
                   match.name.All(c=>c is >= '\u4e00' and <= '\u9fff'))return match;
            }
        }
        return null;
    }
    // A faint red label or an incomplete use stamp may disqualify a
    // same-cell match in either reader. This cannot retire an earlier item.
    internal static bool StatusBand(BitmapSource src,Box[] words,int left,double mid,double pitch,byte[]? full=null){
        if(!Catalog.Sarkaz||pitch<20)return false;
        int w=src.PixelWidth,h=src.PixelHeight;
        string tag=string.Concat(words.Where(b=>Math.Abs(b.y+b.h*.5-mid)<.155*pitch&&
            b.x>=left+pitch&&b.x+b.w<=left+2.2*pitch&&b.h>=.045*pitch&&b.h<=.23*pitch)
            .OrderBy(b=>b.x).Select(b=>RelicNames.Fold(b.text)));
        if(tag.Contains("使用")||tag.Contains("已用")||tag.Contains("消耗"))return true;
        int x=left+(int)(1.28*pitch),end=Math.Min(w,left+(int)(2.06*pitch));
        int y=(int)(mid-.057*pitch),height=(int)(.115*pitch);
        if(x<0||end<=x||height<4||y<0||y+height>h)return false;
        int width=end-x,step=w,offset=y*w+x;
        if(full==null){
            step=width;offset=0;
            full=new byte[width*height*4];
            src.CopyPixels(new Int32Rect(x,y,width,height),full,width*4,0);
        }
        int run=0,span=0;
        for(int i=0;i<width;i++){
            int red=0;
            for(int j=0;j<height;j++){
                int p=4*(offset+step*j+i),rr=full[p+2];
                if(rr>=40&&rr-full[p+1]>=18&&rr-full[p]>=10)red++;
            }
            run=red*2>=height?run+1:0;
            // A thin isolated mark is not a badge. A horizontal occlusion
            // can leave only the upper and lower strips across its width.
            span=red*4>=height?span+1:0;
            if(run>=.18*pitch||span>=.32*pitch)return true;
        }
        return false;
    }
    internal static async Task<HeldSheet?> Read(BitmapSource src,Box[] words){
        int w=src.PixelWidth,h=src.PixelHeight;
        bool explicitHeading=HasHeader(words,w,h);
        bool shelf=!Catalog.Sami&&words.Any(t=>t.y>.89*h&&t.x<w*.35&&t.text=="收起")&&
            words.Any(t=>t.y>.89*h&&t.x>w*.45&&t.text is "编队" or "干员");
        if(w<800||h<390)return null;
        // A transaction button is not inventory evidence, even over the old grid.
        if(Catalog.Sarkaz&&words.Any(b=>b.text.Replace(" ","") is
            "付款" or "支付" or "确认付款" or "结账" or "买下" or "交易成功" or "购买成功" or "立即支付" or "收银台"))return null;
        if(Catalog.Sarkaz&&w/(double)h is >=2.14 and <=2.30){
            // Landscape mobile inventory has a centered, height-scaled grid.
            // Never fall back to the 16:9 heading-only path on ambiguous pages.
            try{return SarkazWideBag.Read(src,words);}
            catch(Exception ex)when(ex is not (OutOfMemoryException or OperationCanceledException)){return null;}
        }
        bool wideSui=Catalog.Sui&&w/(double)h is >=1.9 and <=2.45;
        if(!wideSui&&(h<430||Math.Abs(w/(double)h-16d/9)>.055))return null;
        if(Catalog.Sarkaz&&(words.Length>=14||explicitHeading||shelf)){
            // A shifted three-column inventory can also carry a normal
            // header. Never silently fall through to a single detected column.
            try{
                if(SarkazInventoryGrid.TryRead(src,words,explicitHeading||shelf,out var story))return story;
            }catch(Exception ex)when(ex is not (OutOfMemoryException or OperationCanceledException)){return null;}
        }
        bool scrolled=(Catalog.Sui||Catalog.Topic=="blackflow")&&words.Length>=16&&!words.Any(t=>t.text.Contains("确认")||t.text.Contains("请选择"));
        if(!explicitHeading&&!shelf&&!scrolled&&!words.Any(t=>t.y<.14*h&&t.text.Contains("收藏")))return null;
        if(src.Format!=PixelFormats.Bgra32&&src.Format!=PixelFormats.Pbgra32&&src.Format!=PixelFormats.Bgr32){
            src=new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0);src.Freeze();
        }
        // Wide recordings need the full grid veto even with a recognized caption.
        if(wideSui){
            if(!scrolled||!explicitHeading&&!shelf&&!words.Any(t=>t.y>.89*h&&(t.text is "通宝" or "干员" or "编队" or "收起")))return null;
            try{
                if(await ScrollPage(src,words).ConfigureAwait(false) is {} direct)return direct;
                var viewport=StallReader.CenterField(src);
                if(viewport is {} area){
                    var local=await LocalVision.Read(area).ConfigureAwait(false);
                    if(local.Length>=16&&await ScrollPage(area,local).ConfigureAwait(false) is {} found)return found;
                }
                return null;
            }catch(Exception ex)when(ex is not OutOfMemoryException){return null;}
        }
        if(!explicitHeading)explicitHeading=await ConfirmHeading(src,words).ConfigureAwait(false);
        if(!explicitHeading&&!shelf)return scrolled?await ScrollPage(src,words).ConfigureAwait(false):null;
        bool blocked=false;
        var list=new List<Item>();
        int missed=0,retries=0;
        foreach(var band in Bands(src).OrderBy(t=>t.Y*20/h).ThenBy(t=>t.X).Take(24)){
            if(StatusBand(src,words,band.X,band.Y+.5*band.Height,w*.0985)){blocked=true;missed++;continue;}
            var labels=words.Where(b=>Math.Abs(b.y+b.h*.5-band.Y-band.Height*.5)<h*.013&&
                b.x>=band.X-.012*w&&b.x<band.X+band.Width&&b.h>=h*.010).OrderBy(b=>b.x).ToArray();
            string key=string.Concat(labels.Select(b=>b.text));
            var item=Resolve(key);
            if(item==null&&retries++<8){
                try{item=await Reread(src,band,key).ConfigureAwait(false);}
                catch(Exception ex)when(ex is not OutOfMemoryException){/* no confident label */ }
            }
            if(item==null)missed++;
            else if(!list.Any(i=>i.id==item.id))list.Add(item);
        }
        if(blocked)return new HeldSheet(list.Count>=(explicitHeading?1:2)?list.ToArray():Array.Empty<Item>(),missed){ReviewOnly=true};
        if(list.Count>=(explicitHeading?1:2))return new HeldSheet(list.ToArray(),missed);
        return !explicitHeading&&scrolled?await ScrollPage(src,words).ConfigureAwait(false):null;
    }
    static async Task<HeldSheet?> ScrollPage(BitmapSource src,Box[] words){
        int w=src.PixelWidth,h=src.PixelHeight;
        Int32Rect[] scrolling;
        try{scrolling=BagGrid.Scrolled(src,words);}
        catch(Exception ex)when(ex is not OutOfMemoryException){return null;}
        if(scrolling.Length<6)return null;
        int retries=0;
        var bands=scrolling;
        string Line(Int32Rect band){
            var labels=words.Where(b=>Math.Abs(b.y+b.h*.5-band.Y-band.Height*.5)<h*.013&&
                b.x>=band.X-.012*w&&b.x<band.X+band.Width&&b.h>=h*.010).OrderBy(b=>b.x).ToArray();
            return string.Concat(labels.Select(b=>b.text));
        }
        // Large inventories can lose a whole column in the first pass. Retry
        // every missing cyan strip in one OCR image before spending the single-line budget.
        var keys=bands.Select(Line).ToArray();
        var known=keys.Select(Resolve).ToArray();
        var missing=Enumerable.Range(0,bands.Length).Where(i=>known[i]==null).ToArray();
        if(missing.Length>=2){
            var lines=await LabelSheet.Read(src,missing.Select(i=>bands[i]).ToArray(),true).ConfigureAwait(false);
            for(int j=0;j<lines.Length;j++){
                int i=missing[j];
                var match=Resolve(lines[j]);
                if(match!=null&&(!RelicNames.Fold(keys[i]).StartsWith("沙盘")||
                    RelicNames.Fold(lines[j])==RelicNames.Fold(keys[i])))known[i]=match;
            }
        }
        // Require a unique title even on the bright pass.
        if(scrolling.Length>=6){
            var left=missing.Where(i=>known[i]==null).ToArray();
            var bright=await LabelSheet.Read(src,left.Select(i=>bands[i]).ToArray(),true,true).ConfigureAwait(false);
            for(int j=0;j<bright.Length;j++){
                int i=left[j];
                if(RelicNames.Fold(keys[i]).StartsWith("沙盘"))continue;
                if(Resolve(bright[j]) is {} exact){known[i]=exact;continue;}
            }
        }
        for(int n=0;n<bands.Length;n++){
            var band=bands[n];string key=keys[n];var item=known[n];
            if(item==null&&retries++<8){
                try{item=await Reread(src,band,key).ConfigureAwait(false);}
                catch(Exception ex)when(ex is not OutOfMemoryException){/* no confident label */ }
            }
            known[n]=item;
        }
        if(known.OfType<Item>().DistinctBy(i=>i.id).Take(4).Count()<4)return null;
        if(Catalog.Topic=="blackflow"&&known.Any(i=>i==null)){
            try{await TinyTitles(src,bands,known,keys).ConfigureAwait(false);}
            catch(Exception ex)when(ex is not (OutOfMemoryException or OperationCanceledException)){ /* keep original titles */ }
        }
        return new HeldSheet(known.OfType<Item>().DistinctBy(i=>i.id).ToArray(),known.Count(i=>i==null));
    }

    // Only after a scrolled collection is independently confirmed. Tiny cyan
    // strokes survive in green even when chroma subsampling washes out G - R.
    // Pack two renderings of each unresolved strip into one bounded OCR call.
    static async Task TinyTitles(BitmapSource src,Int32Rect[] bands,Item?[] known,string[] keys){
        const int column=384,width=column*2,pitch=66;
        int[] missing=Enumerable.Range(0,bands.Length).Where(i=>known[i]==null&&
            bands[i].Height is >=10 and <=19&&bands[i].Width is >=20 and <=132&&
            !RelicNames.Fold(keys[i]).StartsWith("沙盘",StringComparison.Ordinal)).ToArray();
        if(missing.Length is <1 or >20)return;
        int height=missing.Length*pitch;
        var page=new byte[height*width];Array.Fill(page,(byte)255);
        for(int row=0;row<missing.Length;row++){
            var band=bands[missing[row]];
            int w=band.Width,h=band.Height;
            var raw=new byte[w*h*4];
            src.CopyPixels(band,raw,w*4,0);
            int Green(int x,int y)=>raw[(Math.Clamp(y,0,h-1)*w+Math.Clamp(x,0,w-1))*4+1];
            for(int side=0;side<2;side++){
                double scale=side==0?1.5:2.5;
                var ink=new float[w*h];
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                    float g=Green(x,y);
                    float detail=g-(Green(x-1,y)+Green(x+1,y)+Green(x,y-1)+Green(x,y+1))*.25f;
                    float value=side==0?(g+3*detail-37)*1.65f:(g+1.5f*detail-22)*1.7f;
                    ink[y*w+x]=Math.Clamp(value,0,255);
                }
                float At(int x,int y)=>ink[Math.Clamp(y,0,h-1)*w+Math.Clamp(x,0,w-1)];
                int tw=(int)Math.Round(scale*w),th=(int)Math.Round(scale*h);
                int origin=(row*pitch+(pitch-th)/2)*width+side*column+16;
                for(int v=0;v<th;v++)for(int u=0;u<tw;u++){
                    double a=(u+.5)/scale-.5,b=(v+.5)/scale-.5;
                    int x=(int)Math.Floor(a),y=(int)Math.Floor(b);
                    a-=x;b-=y;
                    double intensity=(At(x,y)*(1-a)+At(x+1,y)*a)*(1-b)+(At(x,y+1)*(1-a)+At(x+1,y+1)*a)*b;
                    page[origin+v*width+u]=(byte)Math.Round(255-intensity);
                }
            }
        }
        var image=BitmapSource.Create(width,height,96,96,PixelFormats.Gray8,null,page,width);image.Freeze();
        var words=await LocalVision.Read(image).ConfigureAwait(false);
        string Line(int row,int side){
            var hits=words.Where(b=>b.x>=side*column+2&&b.x+b.w<=(side+1)*column-2&&
                b.y>=row*pitch+2&&b.y+b.h<=(row+1)*pitch-2&&b.h>=8).OrderBy(b=>b.x).ToArray();
            if(hits.Length==0||hits.Max(b=>b.y+b.h/2)-hits.Min(b=>b.y+b.h/2)>8)return "";
            return string.Concat(hits.Select(b=>b.text));
        }
        for(int row=0;row<missing.Length;row++){
            var match=TinyMatch(Line(row,0),Line(row,1));
            if(match!=null&&!known.Any(i=>i?.id==match.id))known[missing[row]]=match;
        }
    }
    static Item? TinyMatch(string first,string second){
        var a=Resolve(first);var b=Resolve(second);
        if(a!=null&&b!=null&&a.id!=b.id)return null;
        if((a??b) is not {} match)return null;
        string label=RelicNames.Fold(match.name);
        // No inferred suffix or level. The specialized sand-table check stays
        // in Reread. Refuse ambiguous and truncated title variants.
        if(label.StartsWith("沙盘",StringComparison.Ordinal)||RelicNames.Series(label)!=label)return null;
        static string Full(string text)=>RelicNames.Fold(text).Replace('．','-').Replace('·','-');
        return Full(first)==label||Full(second)==label?match:null;
    }
}
