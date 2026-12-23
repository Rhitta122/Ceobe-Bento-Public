using System.Globalization;
using System.Threading;
namespace Tide;

// Local label matching, restricted to the operator name strips in the squad
// screen. Prototypes are drawn at runtime using installed system fonts. No
// portrait, screenshot or font file is shipped or retained.
internal static class SquadLabels {
    // Different OCR thresholds and alternate forms never become extra people.
    internal static string[] Independent(IEnumerable<string> names)=>names
        .Where(BossGuide.Actors.ContainsKey).Distinct(StringComparer.Ordinal)
        .GroupBy(BossGuide.Identity).Where(g=>g.Count()==1).Select(g=>g.Single()).ToArray();
    internal record Vote(string Name,double Score,double Gap,string Runner);
    sealed record Sample(string Name,double Aspect,float[] Vec);
    static readonly Lazy<Task<Sample[]>> FontSet=new(()=>Start(false));
    static readonly Lazy<Task<Sample[]>> ArrivalSet=new(()=>Start(true));
    static Task<Sample[]> Start(bool serif){
        var done=new TaskCompletionSource<Sample[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var t=new Thread(()=>{
            try{done.SetResult(Draw(serif));}
            catch(Exception){done.TrySetResult(Array.Empty<Sample>());}
            finally{Dispatcher.CurrentDispatcher.InvokeShutdown();}
        }){IsBackground=true,Name="Tide label comparison"};
        t.SetApartmentState(ApartmentState.STA);t.Start();return done.Task;
    }
    static Sample[] Draw(bool serif){
        const int sw=214,sh=42,nx=6,ny=32;
        var items=new List<Sample>();
        string[] names=BossGuide.Actors.Keys.ToArray();
        foreach(string font in serif?new[]{"Noto Serif SC","SimSun","STZhongsong"}:new[]{"Microsoft YaHei","Noto Sans SC","DengXian"}){
            foreach(bool bold in new[]{false,true}){
                var face=new Typeface(new FontFamily(font),FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
                if(!face.TryGetGlyphTypeface(out _))continue;
                foreach(var group in names.Chunk(nx*ny)){
                    var visual=new DrawingVisual();
                    using(var c=visual.RenderOpen()){
                        c.DrawRectangle(Brushes.Black,null,new Rect(0,0,nx*sw,ny*sh));
                        for(int i=0;i<group.Length;i++){
                            var txt=new FormattedText(group[i],CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,face,23,Brushes.White,1);
                            if(txt.Width>sw-5)continue;
                            c.DrawText(txt,new Point(i%nx*sw+2,i/nx*sh+1));
                        }
                    }
                    var image=new RenderTargetBitmap(nx*sw,ny*sh,96,96,PixelFormats.Pbgra32);image.Render(visual);
                    var pixels=new byte[nx*sw*ny*sh];var img=new FormatConvertedBitmap(image,PixelFormats.Gray8,null,0);
                    img.CopyPixels(pixels,nx*sw,0);
                    for(int i=0;i<group.Length;i++){
                        var sample=Raster(pixels,nx*sw,i%nx*sw,i/nx*sh,sw,sh,group[i],85);
                        if(sample!=null)items.Add(sample);
                    }
                }
            }
        }
        return items.ToArray();
    }
    static Sample? Raster(byte[] data,int stride,int x,int y,int w,int h,string name,int cut){
        int l=w,r=-1,t=h,b=-1;
        for(int v=0;v<h;v++){
            int line=y*stride+x+stride*v;
            for(int u=0;u<w;u++){
                if(data[line+u]<cut)continue;
                if(u<l)l=u;if(u>r)r=u;if(v<t)t=v;if(v>b)b=v;
            }
        }
        int width=r-l+1,height=b-t+1;
        if(width<8||height<8||width/(double)height>10)return null;
        int rh=10,rw=width<height*1.45?10:36;
        var vec=new float[rh*rw];
        for(int v=t;v<=b;v++)for(int u=l;u<=r;u++){
            float z=Math.Max(0,data[(v+y)*stride+x+u]-cut*.42f);
            if(z<1)continue;
            double fx=(u-l+.5)*rw/width-.5,fy=(v-t+.5)*rh/height-.5;
            int ax=(int)Math.Floor(fx),ay=(int)Math.Floor(fy);
            for(int j=ay;j<=ay+1;j++)for(int i=ax;i<=ax+1;i++){
                if(i<0||j<0||i>=rw||j>=rh)continue;
                vec[j*rw+i]+=z*(float)((1-Math.Abs(fx-i))*(1-Math.Abs(fy-j)));
            }
        }
        float avg=vec.Average();
        float norm=MathF.Sqrt(vec.Sum(z=>(z-avg)*(z-avg)));
        if(norm<1)return null;
        for(int i=0;i<vec.Length;i++)vec[i]=(vec[i]-avg)/norm;
        return new(name,width/(double)height,vec);
    }
    internal static async Task<Vote> Compare(byte[] data,int stride,int x,int y,int w,int h,bool serif=false){
        var set=await (serif?ArrivalSet:FontSet).Value.ConfigureAwait(false);
        var scores=new Dictionary<string,double>();
        foreach(int cut in serif?new[]{207,228,240}:new[]{100,128,156}){
            var sample=Raster(data,stride,x,y,w,h,"",cut);if(sample==null)continue;
            foreach(var test in set){
                if(sample.Vec.Length!=test.Vec.Length)continue;
                double dist=Math.Abs(Math.Log(sample.Aspect/test.Aspect));
                if(dist>.27)continue;
                float dot=0;
                for(int i=0;i<test.Vec.Length;i++)dot+=sample.Vec[i]*test.Vec[i];
                double confidence=dot-.52*dist;
                if(confidence>scores.GetValueOrDefault(test.Name))scores[test.Name]=confidence;
            }
        }
        var sorted=scores.OrderByDescending(p=>p.Value).Take(2).ToArray();
        if(sorted.Length<2)return new("",0,0,"");
        return new(sorted[0].Key,Math.Round(sorted[0].Value,3),Math.Round(sorted[0].Value-sorted[1].Value,3),sorted[1].Key);
    }
}
