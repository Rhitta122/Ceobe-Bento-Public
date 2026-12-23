using Bento.Strategy;
namespace Tide;

// A heading anchors regular lists. In Sui and Blackflow a scrolled page can
// be verified by aligned rows, footer and independent, complete item names.
// Other screens keep their existing candidates; no purchase or award is inferred.
internal sealed record HeldSheet(Item[] Items,int Unread){
    internal string Key=>Unread+"|"+string.Join("|",Items.Select(i=>i.id));
    internal string Summary=>"已持有 "+Items.Length+" 件"+(Unread>0?" · "+Unread+" 待辨":"");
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
    internal static async Task<HeldSheet?> Read(BitmapSource src,Box[] words){
        int w=src.PixelWidth,h=src.PixelHeight;
        bool explicitHeading=HasHeader(words,w,h);
        bool shelf=!Catalog.Sami&&words.Any(t=>t.y>.89*h&&t.x<w*.35&&t.text=="收起")&&
            words.Any(t=>t.y>.89*h&&t.x>w*.45&&t.text is "编队" or "干员");
        if(w<800||h<390)return null;
        bool wideSui=Catalog.Sui&&w/(double)h is >=1.9 and <=2.45;
        if(!wideSui&&(h<430||Math.Abs(w/(double)h-16d/9)>.055))return null;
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
        var list=new List<Item>();
        int missed=0,retries=0;
        foreach(var band in Bands(src).OrderBy(t=>t.Y*20/h).ThenBy(t=>t.X).Take(24)){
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
        if(list.Count>=(explicitHeading?1:2))return new HeldSheet(list.ToArray(),missed);
        return !explicitHeading&&scrolled?await ScrollPage(src,words).ConfigureAwait(false):null;
    }
    static async Task<HeldSheet?> ScrollPage(BitmapSource src,Box[] words){
        int w=src.PixelWidth,h=src.PixelHeight;
        Int32Rect[] scrolling;
        try{scrolling=BagGrid.Scrolled(src,words);}
        catch(Exception ex)when(ex is not OutOfMemoryException){return null;}
        if(scrolling.Length<6)return null;
        var list=new List<Item>();
        int missed=0,retries=0;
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
            if(item==null)missed++;
            else if(!list.Any(i=>i.id==item.id))list.Add(item);
        }
        return list.Count<4?null:new HeldSheet(list.ToArray(),missed);
    }
}
