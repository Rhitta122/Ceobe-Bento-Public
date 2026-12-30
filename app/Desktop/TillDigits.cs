namespace Tide;

// Small price digits are frequently dropped by page OCR. Compare the white ink
// at two thresholds with locally installed typefaces. Keep disagreement unknown.
internal static class TillDigits {
    const int W=13,H=20;
    static readonly Lazy<List<(int digit,bool[] mask)>> Bank=new(Build);
    internal static IReadOnlyList<(int digit,bool[] mask)> DigitMasks=>Bank.Value;
    static List<(int,bool[])> Build(){
        var bank=new List<(int,bool[])>();
        foreach(string font in new[]{"Segoe UI","Arial","Bahnschrift","Calibri","Microsoft YaHei UI"})
        foreach(var weight in new[]{FontWeights.Normal,FontWeights.Bold}){
            var type=new Typeface(new FontFamily(font),FontStyles.Normal,weight,FontStretches.Normal);
            if(!type.TryGetGlyphTypeface(out var glyph))continue;
            for(int i=0;i<=9;i++){
                var g=glyph.GetGlyphOutline(glyph.CharacterToGlyphMap['0'+i],100,100);
                var b=g.Bounds;
                var mask=new bool[W*H];
                for(int j=0;j<H;j++)for(int k=0;k<W;k++)
                    mask[j*W+k]=g.FillContains(new Point(b.X+(k+.5)*b.Width/W,b.Y+(j+.5)*b.Height/H));
                bank.Add((i,mask));
            }
        }
        return bank;
    }
    // A second, independent reading for the thin, slashed digits in the top bar.
    // Use the bundled game counters only in this region, never for item prices.
    static readonly Lazy<Dictionary<int,double[]>> Profiles=new(()=>{
        try{
            var path=Path.Combine(Catalog.Base,"vision","meter-shapes.json");
            using var src=JsonDocument.Parse(File.ReadAllBytes(path));
            var p=src.RootElement.GetProperty("counter").Deserialize<Dictionary<int,double[]>>()!;
            if(!p.ContainsKey(9)&&p.TryGetValue(6,out var six))p[9]=new[]{six[0]}.Concat(six.Skip(1).Reverse()).ToArray();
            return p;
        }catch(Exception ex)when(ex is not OutOfMemoryException){return new();}
    });
    static int? Profile(byte[] buf,int stride,int x,int y,int w,int h,bool nativeCheck=false){
        double[] vec=new double[70];
        for(int v=0;v<10;v++)for(int u=0;u<7;u++){
            double l=u*w/7d,t=v*h/10d,r=(u+1)*w/7d,b=(v+1)*h/10d;
            double cell=0;
            for(int i=(int)l;i<r;i++)for(int j=(int)t;j<b;j++){
                int k=((y+j)*stride+x+i)*4;
                double lum=Math.Min(buf[k],Math.Min(buf[k+1],buf[k+2]));
                cell+=Math.Clamp((lum-137)/133,-.5,.5)*(Math.Min(r,i+1)-Math.Max(l,i))*(Math.Min(b,j+1)-Math.Max(t,j));
            }
            vec[v*7+u]=cell*70/(w*h);
        }
        double norm=Math.Sqrt(vec.Sum(t=>t*t));
        if(norm<.1)return null;
        var rank=Profiles.Value.Where(i=>i.Value.Length==71).Select(i=>(digit:i.Key,
            score:vec.Select((v,j)=>v*i.Value[j+1]).Sum()/norm-(nativeCheck ? .6 : 1.3)*Math.Abs(w/(double)h-i.Value[0])))
            .OrderByDescending(i=>i.score).ToArray();
        if(rank.Length!=10)return null;
        var best=rank[0];double lead=best.score-rank[1].score;
        if(nativeCheck)return best.score>=.66&&lead>=.12?best.digit:null;
        return best.score>=.87&&lead>.1||best.digit==0&&h<=15&&best.score>=.81&&lead>.28?best.digit:null;
    }
    // The two readers can agree on a suffix when a banner hides the leading
    // digit. Check the native plate, including its boundary with the stage.
    // An indeterminate face cannot supply a new amount.
    internal enum CounterFace { Unclear, Clear, Obscured }
    internal static CounterFace InspectCounter(BitmapSource frame){
        int w=frame.PixelWidth,h=frame.PixelHeight;
        int x0=1158*w/1280,y0=14*h/720;
        int margin=1178*w/1280-x0;
        var box=new Int32Rect(x0,y0,1248*w/1280-x0,56*h/720-y0);
        int width=box.Width,height=box.Height;
        int top=26*h/720-y0,end=41*h/720-y0;
        if(margin<8||end-top<6||frame.Format.BitsPerPixel!=32)return CounterFace.Unclear;
        var data=new byte[4*height*width];frame.CopyPixels(box,data,4*width,0);
        int Low(int x,int y){
            int p=4*(y*width+x);
            return Math.Min(data[p],Math.Min(data[p+1],data[p+2]));
        }
        // The plate sample can itself be covered. Check continuing
        // strokes before trusting either native digits or OCR.
        if(Catalog.Topic=="blackflow"&&HeaderGlyphs.CrossesCounter(data,width,height,0,width,
           36*h/720-y0,44*h/720-y0,height))return CounterFace.Obscured;
        var mid=new int[height];
        var sample=new int[margin];
        for(int y=0;y<height;y++){
            for(int x=0;x<margin;x++)sample[x]=Low(x,y);
            Array.Sort(sample);
            mid[y]=sample[margin/2];
        }
        int level=mid[(top+end)/2];
        if(level is <26 or >100)return CounterFace.Unclear;
        for(int y=top;y<end;y++)if(Math.Abs(level-mid[y])>12)return CounterFace.Unclear;
        // A translucent prefix in the same line can be accepted even
        // by two digit readers. Compare the two ends of a multi-digit
        // imprint on the plate. This can only withhold a balance.
        if(Catalog.Topic=="blackflow"){
            int left=width,right=-1,span=Math.Max(2,12*w/1280);
            int crest=Math.Max(125,level+62);
            int lo=23*h/720-y0,hi=43*h/720-y0;
            for(int x=0;x<width;x++)
            for(int y=lo;y<hi;y++)if(Low(x,y)>=crest){
                left=Math.Min(left,x);right=x;break;
            }
            if(right-left+1>=span*2&&right+x0>=1228*w/1280){
                int leading=0,trailing=0;
                for(int dx=0;dx<span;dx++)
                for(int y=lo;y<hi;y++){
                    leading=Math.Max(leading,Low(left+dx,y));
                    trailing=Math.Max(trailing,Low(right-dx,y));
                }
                int peak=Math.Max(leading,trailing);
                if(peak>=level+120&&Math.Min(leading,trailing)>=level+74&&
                   6*Math.Abs(leading-trailing)>=peak-level)return CounterFace.Obscured;
            }
        }
        // Examine the first two rows beyond a visible lower edge. A neutral
        // sticker can match the plate yet extend through this edge.
        int side=end;
        while(side+1<height&&(mid[side]>level-16||mid[side+1]>level-16))side++;
        bool edge=side+1<height;
        int last=-1,shadowSpan=0,tintSpan=0,seamSpan=0,limit=Math.Max(2,w/480);
        for(int x=margin;x<width;x++){
            int body=0,dark=0,glare=0;
            for(int y=top;y<end;y++){
                int p=4*(y*width+x);
                int lo=Low(x,y);
                int hi=Math.Max(data[p],Math.Max(data[p+1],data[p+2]));
                if(lo>=130)last=x;
                if((lo*5<level*3&&hi*5<level*4)||hi-lo>52)dark++;
                if(lo>level+18&&hi<128)glare++;
                if(Math.Abs(lo-level)<=10)body++;
            }
            int rows=end-top;
            bool seam=edge&&body*4>=rows*3&&Low(x,side)>=level-9&&Low(x,side+1)>=level-9;
            // Consecutive columns must show the same sort of interruption.
            // A narrow digit may have a bright side and a dark side.
            shadowSpan=dark*5>=rows*3?shadowSpan+1:0;
            tintSpan=glare*4>=rows*3?tintSpan+1:0;
            seamSpan=seam?seamSpan+1:0;
            if(shadowSpan>=limit||tintSpan>=limit||seamSpan>=limit)return CounterFace.Obscured;
        }
        return edge&&last+x0>=1228*w/1280?CounterFace.Clear:CounterFace.Unclear;
    }
    // Additional, strictly local evidence for a disputed ordinary shop balance.
    // Reuse the existing counter profiles at native resolution. Adjacent or
    // clipped shapes, inconsistent cuts and weak leads do not confirm a digit.
    internal static bool CheckCounter(BitmapSource frame,int expected){
        int w=frame.PixelWidth,h=frame.PixelHeight;
        int x0=(int)Math.Floor(1130d*w/1280),y0=(int)Math.Floor(13d*h/720);
        var rect=new Int32Rect(x0,y0,(int)Math.Ceiling(1255d*w/1280)-x0,(int)Math.Ceiling(50d*h/720)-y0);
        w=rect.Width;h=rect.Height;
        if(h<19||w<50||expected is <0 or >999)return false;
        var ink=new byte[w*h*4];frame.CopyPixels(rect,ink,w*4,0);
        int? Scan(int cut){
            int start=-1,top=h,bottom=-1,last=-1,value=0,n=0;
            for(int x=0;x<=w;x++){
                bool hit=false;
                if(x<w)for(int y=0;y<h;y++){
                    int p=(y*w+x)*4;
                    if(Math.Min(ink[p],Math.Min(ink[p+1],ink[p+2]))<cut)continue;
                    if(start<0)start=x;
                    hit=true;top=Math.Min(top,y);bottom=Math.Max(bottom,y);
                }
                if(hit||start<0)continue;
                int width=x-start,height=bottom-top+1;
                if(height>=h*.30){
                    if(height<h*.37||height>h*.73||width<2||width<height*.18||width>height*1.05||
                       start==0||x==w||Math.Abs((top+bottom+1)*.5-.60*h)>.17*h||
                       last>=0&&start-last>.30*h||++n>3||n>1&&value==0||
                       Profile(ink,w,start,top,width,height,true) is not int digit)return null;
                    value=value*10+digit;last=x;
                }
                start=-1;top=h;bottom=-1;
            }
            return n==0||w-last>h*.56?null:value;
        }
        int hits=0;
        for(int cut=117;cut<=194;cut+=11){
            if(Scan(cut) is not int n)continue;
            if(n!=expected)return false;
            hits++;
        }
        return hits>=3;
    }
    internal static int? Read(BitmapSource src,Int32Rect rect,int maxCount,bool dimPrice=false){
        int w=rect.Width,h=rect.Height;
        var buf=new byte[w*h*4];src.CopyPixels(rect,buf,w*4,0);
        int? At(int cut,bool meter=false){
            bool Ink(int x,int y){
                int p=(w*y+x)*4;
                return Math.Min(Math.Min(buf[p],buf[p+1]),buf[p+2])>=cut;
            }
            int start=-1,last=-1,top=h,bottom=-1,value=0,n=0;
            for(int x=0;x<=w;x++){
                bool exists=false;
                if(x<w)for(int y=0;y<h;y++)if(Ink(x,y)){
                    if(start<0)start=x;
                    last=x;top=Math.Min(top,y);bottom=Math.Max(bottom,y);exists=true;
                }
                if(exists||start<0)continue;
                int a=last-start+1,b=bottom-top+1;
                if(b>=h*(meter ? .36 : .42)){
                    if(b>h*.97||a<2||a>b*1.09||start==0||last==w-1||++n>maxCount)return null;
                    if(meter){
                        if(Profile(buf,w,start,top,a,b) is not int key||n>1&&value==0)return null;
                        value=value*10+key;start=-1;top=h;bottom=-1;continue;
                    }
                    var mask=new bool[W*H];
                    for(int j=0;j<H;j++)for(int k=0;k<W;k++)
                        mask[j*W+k]=Ink(start+(int)((k+.5)*a/W),top+(int)((j+.5)*b/H));
                    var diff=Enumerable.Repeat(W*H,10).ToArray();
                    foreach(var sample in Bank.Value){
                        int bad=0;
                        for(int p=0;p<mask.Length;p++)if(mask[p]!=sample.mask[p])bad++;
                        diff[sample.digit]=Math.Min(diff[sample.digit],bad);
                    }
                    var ranks=Enumerable.Range(0,10).OrderBy(k=>diff[k]).ToArray();
                    int best=ranks[0];
                    if(diff[best]>61||diff[ranks[1]]-diff[best]<7||n>1&&value==0)return null;
                    value=value*10+best;
                }
                start=-1;top=h;bottom=-1;
            }
            return n==0?null:value;
        }
        var a=At(dimPrice?72:143);var b=At(dimPrice?91:180);
        int? font=a==b?a:null;
        if(maxCount!=4)return font;
        var list=new[]{At(121,true),At(132,true),At(142,true),At(146,true),At(154,true)}.OfType<int>().ToArray();
        if(list.Distinct().Count()>1)return null;
        if(list.Length<2)return font;
        return font.HasValue&&font!=list[0]?null:list[0];
    }
}
