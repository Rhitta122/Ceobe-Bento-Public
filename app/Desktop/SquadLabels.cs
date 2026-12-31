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
    // Reuse the same lazily built, local typeface samples. No previous frame or OCR result is cached.
    internal static void PrepareNames(){ _=FontSet.Value; }
    // Reuse the normal background font builder. A cold automatic scan can
    // return its direct names without waiting for any prototypes to render.
    internal static Task PrepareTicketFont()=>FontSet.Value;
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
    // A good full-line correlation may be dominated by one glyph. Require
    // each half to defeat names with a different corresponding character.
    // Keep all alternatives, including those with a different first character.
    internal static async Task<bool> BothEnds(byte[] gray, int stride,int x,int y,int len,string name)
    {
        if(name.Length!=2||name.Any(c=>c<0x4e00||c>0x9fff)||
           len is <26 or >32||stride<=0||x<1||x+len+7>stride||y<0||y+20>gray.Length/stride)return false;
        for(int i=len;i<len+6;i++){
            int n=0;
            for(int j=2;j<18;j++)if(gray[(y+j)*stride+x+i]>=112)n++;
            if(n>1)return false;
        }
        int count=0;
        var fonts=await FontSet.Value.ConfigureAwait(false);
        foreach(int cut in new[]{100,128,156}){
            var q=Raster(gray,stride,x,y,len,20,"",cut);
            if(q==null||q.Vec.Length!=360||q.Aspect is <1.65 or >2.4)continue;
            bool passed=true;
            for(int side=0;side<2;side++){
                double expected=-1,next=-1;
                foreach(var z in fonts){
                    if(z.Name.Length!=2||z.Vec.Length!=360)continue;
                    double a=0,b=0,v=0;
                    for(int j=0;j<10;j++){
                        int l=36*j+side*18;
                        for(int t=l;t<l+18;t++){
                            double e=q.Vec[t],f=z.Vec[t];a+=e*e;b+=f*f;v+=e*f;
                        }
                    }
                    if(a<.16||b<.16)continue;
                    v/=Math.Sqrt(a*b);
                    if(z.Name==name)expected=Math.Max(v,expected);
                    else if(z.Name[side]!=name[side])next=Math.Max(v,next);
                }
                if(expected<.75||next<=0||expected-next<.045){passed=false;break;}
            }
            if(passed&&++count>=2)return true;
        }
        return false;
    }
    // The common prefix overwhelms an ordinary full-label vote for a reserve
    // operator. Keep full-name evidence and independently check the role.
    // No role is inferred from a voucher class or from the selected sidebar.
    internal static async Task<bool> ConfirmReserve(byte[] g,int w,int left,int y,int len,int height,Vote vote,string[] reads){
        static bool Family(string s)=>s.Length==7&&s.StartsWith("预备干员-",StringComparison.Ordinal);
        if(!Family(vote.Name)||!Family(vote.Runner)||vote.Runner==vote.Name||vote.Score<.82||
           !BossGuide.Actors.ContainsKey(vote.Name)||!BossGuide.Actors.ContainsKey(vote.Runner))return false;
        bool printed=false;
        foreach(string text in reads){
            // Normalize only the separator in an otherwise complete registry name.
            string label=text;
            if(label.Length==7&&label[4] is '·' or '•' or '．' or '、' or '－')
                label=label[..4]+"-"+label[5..];
            if(!Family(label)&&!BossGuide.Actors.ContainsKey(label))continue;
            if(label!=vote.Name)return false;
            printed=true;
        }
        if(!printed)return false;
        return await Suffix(g,w,left,y,len,height,vote,Family).ConfigureAwait(false);
    }
    // A short local read can miss one character of the prefix. Never mend
    // a suffix by guessing its job. Both the complete and suffix templates
    // must agree and at least one OCR crop must end with the exact job.
    internal static async Task<bool> ReviewTail(byte[] g,int w,int left,int y,int len,Vote vote,string[] reads){
        static bool Family(string s)=>s.Length==7&&s.StartsWith("预备干员-",StringComparison.Ordinal);
        if(!Family(vote.Name)||!Family(vote.Runner)||vote.Name==vote.Runner||vote.Score<.865||
           !BossGuide.Actors.ContainsKey(vote.Name)||!BossGuide.Actors.ContainsKey(vote.Runner))return false;
        string role=vote.Name[^2..];
        if(!reads.Any(s=>s.Length>=6&&s.Contains("备干员")&&s.EndsWith(role,StringComparison.Ordinal)))return false;
        foreach(string s in reads){
            if(BossGuide.Actors.ContainsKey(s)&&s!=vote.Name)return false;
            if(s.Length>=5&&BossGuide.Actors.Keys.Where(Family).Any(a=>a!=vote.Name&&s.EndsWith(a[^2..],StringComparison.Ordinal)))return false;
        }
        return await Suffix(g,w,left,y,len,20,vote,Family).ConfigureAwait(false);
    }
    static async Task<bool> Suffix(byte[] g,int w,int left,int y,int len,int height,Vote vote,Func<string,bool> Family){
        var set=await FontSet.Value.ConfigureAwait(false);
        var choices=BossGuide.Actors.Keys.Where(Family).ToHashSet();
        if(choices.Count<5)return false;
        foreach(int cut in new[]{100,128,156}){
            var sample=Raster(g,w,left,y,len,height,"",cut);
            if(sample?.Vec.Length!=360)return false;
            var best=new Dictionary<string,double>();
            foreach(var other in set){
                if(other.Vec.Length!=360||!choices.Contains(other.Name))continue;
                double aa=0,bb=0,ab=0;
                for(int row=0;row<10;row++)for(int i=36*row+25;i<36*(row+1);i++){
                    double a=sample.Vec[i],b=other.Vec[i];
                    aa+=a*a;bb+=b*b;ab+=a*b;
                }
                if(aa*bb<1e-6)continue;
                best[other.Name]=Math.Max(best.GetValueOrDefault(other.Name),ab/Math.Sqrt(aa*bb));
            }
            if(best.Count!=choices.Count||best[vote.Name]<.82||
               best.Any(x=>x.Key!=vote.Name&&best[vote.Name]-x.Value<.18))return false;
        }
        return true;
    }
    // Check the actual last glyph against other three-character endings. This is one strip,
    // even when it survives multiple thresholds. No completion from a shared prefix.
    internal static async Task<bool> ConfirmEnd(byte[] g,int w,int left,int y,int len,int height,string name){
        if(name.Length!=3||!name.All(c=>c is >= '一' and <= '鿿'))return false;
        var set=await FontSet.Value.ConfigureAwait(false);
        int strong=0;
        foreach(int cut in new[]{100,128,156}){
            var sample=Raster(g,w,left,y,len,height,"",cut);
            if(sample?.Vec.Length!=360)continue;
            double own=0,other=0;
            foreach(var refName in set){
                if(refName.Name.Length!=3||refName.Vec.Length!=360)continue;
                if(refName.Name!=name&&refName.Name[2]==name[2])continue;
                if(!refName.Name.All(c=>c is >= '一' and <= '鿿'))continue;
                double xx=0,yy=0,xy=0;
                for(int row=0;row<10;row++)for(int i=row*36+24;i<(row+1)*36;i++){
                    double a=sample.Vec[i],b=refName.Vec[i];
                    xx+=a*a;yy+=b*b;xy+=a*b;
                }
                if(xx*yy<=1e-6)continue;
                double sim=xy/Math.Sqrt(xx*yy);
                if(refName.Name==name)own=Math.Max(own,sim);
                else other=Math.Max(other,sim);
            }
            if(other>=own&&other>=.65)return false;
            if(own>=.80&&own-other>=.18)strong++;
        }
        return strong>=2;
    }
}
