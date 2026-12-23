namespace Tide;

// Small price digits are frequently dropped by page OCR. Compare the white ink
// at two thresholds with locally installed typefaces. Keep disagreement unknown.
internal static class TillDigits {
    const int W=13,H=20;
    static readonly Lazy<List<(int digit,bool[] mask)>> Bank=new(Build);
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
    static int? Profile(byte[] buf,int stride,int x,int y,int w,int h){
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
            score:vec.Select((v,j)=>v*i.Value[j+1]).Sum()/norm-1.3*Math.Abs(w/(double)h-i.Value[0])))
            .OrderByDescending(i=>i.score).ToArray();
        if(rank.Length!=10)return null;
        var best=rank[0];double lead=best.score-rank[1].score;
        return best.score>=.87&&lead>.1||best.digit==0&&h<=15&&best.score>=.81&&lead>.28?best.digit:null;
    }
    internal static int? Read(BitmapSource src,Int32Rect rect,int maxCount){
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
        var a=At(143);var b=At(180);
        int? font=a==b?a:null;
        if(maxCount!=4)return font;
        var list=new[]{At(121,true),At(132,true),At(142,true),At(146,true),At(154,true)}.OfType<int>().ToArray();
        if(list.Distinct().Count()>1)return null;
        if(list.Length<2)return font;
        return font.HasValue&&font!=list[0]?null:list[0];
    }
}
