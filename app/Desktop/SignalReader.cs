using System.Globalization;
namespace Tide;
internal sealed class SignalMeter {
    private WeakReference<BitmapSource>? frame;
    private int? hint;
    private long seen;
    public int? Verified{get;private set;}
    // Keep the same active lifetime as LiveWallet. Expiration must also
    // invalidate the first half of a future pair, without touching notes.
    internal bool Expire(long now){
        if(Verified==null||now-seen is >=0 and <=15000)return false;
        Verified=null;hint=null;
        return true;
    }

    public bool Observe(BitmapSource? next,bool sameView,bool window,long now){
        int? old=Verified;
        int? number=SignalReader.Read(next);
        Verified=window&&sameView&&number.HasValue&&number==hint&&now-seen is >=0 and <=12000?number:null;
        frame=next==null?null:new(next);hint=window?number:null;seen=now;
        return Verified!=old;
    }
    public (int? Value,bool Agree) Get(BitmapSource? image){
        if(image==null)return (null,false);
        if(frame!=null&&frame.TryGetTarget(out var last)&&ReferenceEquals(last,image)&&hint.HasValue)return (hint,Verified!=null);
        return (SignalReader.Read(image),false);
    }
    public static int? Budget(Run run,Board board,int? number,bool agreed){
        if(board.source is not ("窗口 · 可见节点" or "导入 · 可见节点"))return SamiRoute.Budget(run);
        if(agreed&&number.HasValue)return number;
        if(ReferenceEquals(run.Map,board)&&run.Floor==board.floor&&board.source=="窗口 · 可见节点"&&
           run.AutoNumber("抗干扰指数") is int meter&&number==meter)return meter;
        // A resource recorded before this map is no longer proof of payment.
        // On a map with a single, conflicting reading require an explicit choice.
        if(!ReferenceEquals(run.Map,board)||run.Floor!=board.floor)return null;
        var log=run.Steps.LastOrDefault();
        int? manual=SamiRoute.Budget(run);
        return log!=null&&log.text.StartsWith("校正资源 · ")&&log.text.Contains("抗干扰指数 ")&&
               (number==null||number==manual)?manual:null;
    }
}
// Only the number in the dark gauge at the top of a confirmed Sami map.
// No frame or crop goes into the journal, predictor or user counters.
internal static class SignalReader {
#if TIDE_STUDY_PREVIEW
    internal static string Detail="";
#endif
    record Glyph(int Value,double Aspect,float[] Ink,int W,int H,int X,int Y);
    static readonly Lazy<Glyph[]> samples=new(Draw);
    const int cols=14,rows=18;
    static Glyph? Normalize(byte[] pixels,int stride,int x,int y,int w,int h,int threshold,int baseline,int id){
        int left=w,right=-1,top=h,bottom=-1;
        for(int j=0;j<h;j++)for(int i=0;i<w;i++){
            if(pixels[(y+j)*stride+x+i]<threshold)continue;
            left=Math.Min(left,i);right=Math.Max(right,i);
            top=Math.Min(top,j);bottom=Math.Max(bottom,j);
        }
        int width=right-left+1,height=bottom-top+1;
        if(width<4||height<15)return null;
        var vec=new float[rows*cols];
        for(int j=top;j<=bottom;j++)for(int i=left;i<=right;i++){
            float z=Math.Max(0,pixels[(y+j)*stride+x+i]-baseline);
            if(z<1)continue;
            double px=(i-left+.5)*cols/width-.5,py=(j-top+.5)*rows/height-.5;
            int a=(int)Math.Floor(px),b=(int)Math.Floor(py);
            for(int u=a;u<=a+1;u++)for(int v=b;v<=b+1;v++)if(u>=0&&u<cols&&v>=0&&v<rows)
                vec[v*cols+u]+=z*(float)((1-Math.Abs(px-u))*(1-Math.Abs(py-v)));
        }
        float mean=vec.Average(),norm=MathF.Sqrt(vec.Sum(p=>(p-mean)*(p-mean)));
        if(norm<1)return null;
        for(int i=0;i<vec.Length;i++)vec[i]=(vec[i]-mean)/norm;
        return new(id,width/(double)height,vec,width,height,left,top);
    }
    static Glyph[] Draw(){
        var known=new List<Glyph>();
        foreach(string family in new[]{"Century Gothic","Arial","Segoe UI","Bahnschrift","Microsoft YaHei","Calibri"})
        foreach(var weight in new[]{FontWeights.Normal,FontWeights.Bold}){
            var face=new Typeface(new FontFamily(family),FontStyles.Normal,weight,FontStretches.Normal);
            if(!face.TryGetGlyphTypeface(out _))continue;
            var paper=new DrawingVisual();
            using(var g=paper.RenderOpen()){
                g.DrawRectangle(Brushes.Black,null,new Rect(0,0,580,82));
                for(int i=0;i<10;i++){
                    var text=new FormattedText(i.ToString(),CultureInfo.InvariantCulture,FlowDirection.LeftToRight,face,46,Brushes.White,1);
                    g.DrawText(text,new Point(i*58+4,1));
                }
            }
            var bmp=new RenderTargetBitmap(580,82,96,96,PixelFormats.Pbgra32);bmp.Render(paper);
            var data=new byte[580*82];new FormatConvertedBitmap(bmp,PixelFormats.Gray8,null,0).CopyPixels(data,580,0);
            for(int i=0;i<10;i++){
                if(Normalize(data,580,i*58,0,58,82,118,38,i)is {} sample)known.Add(sample);
            }
        }
        return known.ToArray();
    }
    // A flat cap and an open lower-left bowl distinguish the HUD's 5 from
    // the rounded, closed 6. Keep the old thresholds for all other pairs.
    // A new acceptance requires independent stroke evidence at both cuts.
    private static bool OpenFive(byte[] g,Glyph a,int cut){
        if(a.Aspect is <.58 or >.84)return false;
        bool Ink(int x,int y)=>g[(5+a.Y+y)*92+25+a.X+x]>=cut;
        double Fill(int x0,int y0,int x1,int y1){
            int lit=0,count=0;
            for(int y=0;y<a.H;y++)for(int x=0;x<a.W;x++){
                int u=100*(2*x+1)/(2*a.W),v=100*(2*y+1)/(2*a.H);
                if(u<x0||u>=x1||v<y0||v>=y1)continue;
                count++;if(Ink(x,y))lit++;
            }
            return lit/(double)Math.Max(1,count);
        }
        int bars=0;
        for(int y=0;y<a.H/4;y++){
            int run=0;
            for(int x=0;x<a.W;x++){
                run=Ink(x,y)?run+1:0;
                if(run*100>=a.W*58){bars++;break;}
            }
        }
        return bars>=2&&Fill(11,19,39,36)>.37&&Fill(58,19,96,35)<.15&&
            Fill(21,42,69,52)>.40&&Fill(0,63,28,75)<.26&&Fill(71,58,100,80)>.4;
    }
    internal static int? Read(BitmapSource? image){
#if TIDE_STUDY_PREVIEW
        Detail="";
#endif
        if(image==null||image.PixelWidth<640||image.PixelHeight<360||image.PixelWidth/(double)image.PixelHeight is <1.74 or >1.81)return null;
        try{
            int w=image.PixelWidth,h=image.PixelHeight;
            int x=(int)Math.Round(w*612d/1280),wide=(int)Math.Round(w*92d/1280),high=(int)Math.Round(h*48d/720);
            var roi=new CroppedBitmap(image,new Int32Rect(x,0,wide,high));
            var scaled=new TransformedBitmap(roi,new ScaleTransform(92d/wide,48d/high));
            var g=new byte[92*48];new FormatConvertedBitmap(scaled,PixelFormats.Gray8,null,0).CopyPixels(g,92,0);
            int left=0,right=0;
            for(int j=12;j<34;j++)for(int u=0;u<8;u++){
                if(g[j*92+u+17]<105)left++;
                if(g[j*92+u+67]<105)right++;
            }
#if TIDE_STUDY_PREVIEW
            Detail=$"{left} {right} ";
#endif
            if(left<150||right<150)return null;
            bool clipped=false;
            int? clippedLeader=null;
            int? ReadBox(int height){
              int? value=null;
              bool needShape=false,both=true;
              foreach(int cut in new[]{136,175}){
                // Leave the bright rim outside the measurement. The PC
                // layout with an inset squad ends its gauge near y=39.
                var a=Normalize(g,92,25,5,42,height,cut,76,-1);
#if TIDE_STUDY_PREVIEW
                Detail+=$"{a?.W}x{a?.H} {a?.X},{a?.Y} ";
#endif
                if(height==32&&a is {Y:>=3 and <=6}&&a.Y+a.H==32)clipped=true;
                if(a==null||a.W>32||Math.Abs(a.X*2+a.W-42)>9)return null;
                if(height==32){
                    if(a.H is <26 or >32||Math.Abs(a.Y*2+a.H-32)>6)return null;
                }else if(a.H is <28 or >34||a.Y is <3 or >6||a.H+a.Y is <34 or >37)return null;
                var rank=Enumerable.Repeat(-1d,10).ToArray();
                foreach(var sample in samples.Value){
                    double distance=Math.Abs(Math.Log(a.Aspect/sample.Aspect));
                    if(distance>.43)continue;
                    double corr=0;
                    for(int k=0;k<a.Ink.Length;k++)corr+=a.Ink[k]*sample.Ink[k];
                    rank[sample.Value]=Math.Max(rank[sample.Value],corr-distance*.28);
                }
                int[] order=Enumerable.Range(0,10).OrderByDescending(i=>rank[i]).ToArray();
                int best=order[0];
                if(height==32&&cut==136&&clipped)clippedLeader=best;
#if TIDE_STUDY_PREVIEW
                Detail+=$"{best}:{rank[best]:F3}/{order[1]}:{rank[order[1]]:F3} ";
#endif
                if(value.HasValue&&value!=best)return null;
                double margin=rank[best]-rank[order[1]];
                if(best==5)both&=OpenFive(g,a,cut);
#if TIDE_STUDY_PREVIEW
                if(best==5)Detail+=both?"open ":"no ";
#endif
                if(height>32&&best!=5){
                    // A shift must confirm the original leading digit. Use
                    // stricter scores in both passes for a new non-5.
                    if(best!=clippedLeader||rank[best]<.72||margin<.12)return null;
                }else if(rank[best]<.64||margin<.092){
                    if(best!=5||order[1]!=6||rank[best]<.68||margin<.025||!both)return null;
                    needShape=true;
                }
                value=best;
              }
              return needShape&&!both?null:value;
            }
            var normal=ReadBox(32);
            if(normal.HasValue||!clipped)return normal;
            // Older PC captures put the bottom of the digit just below the
            // usual box. Reinspect only a clipped glyph with a dark gap
            // before the rim. No accepted digit can be replaced.
            return ReadBox(38);
        }catch{return null;}
    }
}
