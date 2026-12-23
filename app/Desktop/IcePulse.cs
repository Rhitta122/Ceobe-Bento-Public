namespace Tide;

// A deliberately narrow visual cue. A frame is not a clock, encounter phase or map label.
// Only aggregate shape/colour counts are used. Layouts that cannot be identified get no speed.
internal enum IceTempo { None, Unclear, Paused, Normal, Double }
internal static class IcePulse{
    internal sealed record Signals(int[] hud,int[] center,int[] rows,int[] columns);
    internal static IceTempo Classify(Signals p){
        var a=p.hud;var b=p.center;var row=p.rows;var c=p.columns;
        if(a.Length!=3||b.Length!=12||row.Length!=9||c.Length!=10)return IceTempo.None;
        if(a[0]<110||a[1]<100||a[2]<26)return IceTempo.None;
        // A centered pause title spans five letters. A skill flash in one region cannot match it.
        if(b.Min()>60&&b.Sum() is >2350 and <4000&&b.Max()<600&&b[0]>b[2]&&b[3]>b[4]&&b[8]>b[9]&&b[10]>b[11])return IceTempo.Paused;
        if(row[1]+row[2]+row[3]+row[4] is <106 or >272||row[5]>22||c.Take(3).Sum()>12)return IceTempo.Unclear;
        if(c.Sum() is >=82 and <155&&c[4]>=13&&c[7]>=15&&row[7]>=48)return IceTempo.Double;
        if(c.Sum() is >=39 and <=74&&c[3]+c[4]<=5&&c[5]+c[6]>=26&&row[7] is >=25 and <=46)return IceTempo.Normal;
        return IceTempo.Unclear;
    }
    public static string Label(IceTempo value)=>value switch{
        IceTempo.Unclear=>"速度待核",IceTempo.Paused=>"暂停",IceTempo.Normal=>"1×",IceTempo.Double=>"2×",_=>""};
    internal static IceTempo Read(BitmapSource source)=>Read(source,out _);
    internal static IceTempo Read(BitmapSource source,out int spot){
        spot=0;
        int w=source.PixelWidth,h=source.PixelHeight;
        if(h<448||Math.Abs(w/(double)h-16d/9)>.018)return IceTempo.None;
        try{
            const int width=854,height=480;
            BitmapSource norm=w==width&&h==height?source:new TransformedBitmap(source,new ScaleTransform(width/(double)w,height/(double)h));
            if(norm.PixelWidth<width||norm.PixelHeight<height)return IceTempo.None;
            if(norm.Format!=PixelFormats.Bgra32)norm=new FormatConvertedBitmap(norm,PixelFormats.Bgra32,null,0);
            var speed=Classify(Measure(norm));
            if(speed is IceTempo.Normal or IceTempo.Double)spot=IceOrbit.Classify(IceOrbit.Measure(norm));
            return speed;
        }catch(Exception e)when(e is ArgumentException or InvalidOperationException or NotSupportedException or System.Runtime.InteropServices.COMException){
            return IceTempo.None;
        }
    }
    internal static Signals Measure(BitmapSource src){
        // Same normalised reference canvas for game captures and offline replay tests.
        int[] hud=new int[3],mid=new int[12],rows=new int[9],cols=new int[10];
        var chunks=new byte[204*53*4];
        void Region(int x,int y,int w,int h,Action<int,int,int,int,int> dot){
            src.CopyPixels(new Int32Rect(x,y,w,h),chunks,4*w,0);
            for(int j=0;j<h;j++)for(int i=0;i<w;i++){
                int k=4*(j*w+i);
                dot(x+i,y+j,chunks[k+2],chunks[k+1],chunks[k]);
            }
        }
        Region(327,6,32,26,(x,y,r,g,b)=>{if(r-b>85&&r>136)hud[0]++;});
        Region(451,9,24,23,(x,y,r,g,b)=>{if(Math.Min(r,Math.Min(g,b))>163)hud[1]++;if(b-r>66)hud[2]++;});
        if(hud[0]<110||hud[1]<100||hud[2]<26)return new(hud,mid,rows,cols);
        Region(326,214,204,53,(x,y,r,g,b)=>{if(Math.Min(r,Math.Min(g,b))>186)mid[(x-326)/17]++;});
        Region(713,17,34,36,(x,y,r,g,b)=>{
            if(Math.Min(r,Math.Min(g,b))<=186)return;
            rows[(y-17)/4]++;
            if(x>=715&&x<745&&y>=38&&y<51)cols[(x-715)/3]++;
        });
        return new(hud,mid,rows,cols);
    }
    internal static HashSet<(int,int)> Digits(IEnumerable<Box> boxes,int width,int height){
        if(width<=0||height<=0)return new();
        HashSet<(int,int)> found=new();
        foreach(var b in boxes){
            double x=(b.x+b.w*.5)/width,y=(b.y+b.h*.5)/height;
            if(x is <.38 or >.51||y is <.005 or >.093)continue;
            var t=b.text.Replace(" ","").Replace('／','/').Split('/');
            if(t.Length==2&&t.All(k=>k.Length is >=1 and <=3&&k.All(char.IsDigit))&&
                int.TryParse(t[0],out var n)&&int.TryParse(t[1],out var m)&&n>=0&&n<=m&&m>0)found.Add((n,m));
        }
        return found;
    }
    internal static (int,int)? Counter(Reading r){
        if(r.Tempo==IceTempo.None)return null;
        // Retry using an inverted luminance curve. The two crops must agree, and any readable
        // full-frame result can veto their interpretation. Never vote across unrelated regions.
        var primary=Digits(r.BattleBoxes,r.Width,r.Height);
        if(primary.Count!=1||!primary.SetEquals(Digits(r.BattleProof,r.Width,r.Height)))return null;
        return Digits(r.Words,r.Width,r.Height).IsSubsetOf(primary)?primary.First():null;
    }
}
