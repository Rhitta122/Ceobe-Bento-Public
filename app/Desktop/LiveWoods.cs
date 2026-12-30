namespace Tide;

// The movement counter travels with the HUD, not with the panned or zoomed map.
// Return a frame-local observation only. Never grant a fragment MapMeters status.
internal static class LiveWoods
{
    static readonly Lazy<Dictionary<int,double[]>> Profiles=new(()=>{
        try {
            using var file=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Catalog.Base,"vision","meter-shapes.json")));
            var ap=file.RootElement.GetProperty("ap").Deserialize<Dictionary<int,double[]>>();
            if(ap!=null&&Enumerable.Range(5,5).All(i=>ap.TryGetValue(i,out var v)&&v is {Length:71}))return ap;
        } catch(Exception e) when(e is not OutOfMemoryException){}
        return new();
    });

    internal static void Read(Reading read,BitmapSource frame,Dictionary<string,string> values){
        if(Catalog.Topic!="blackflow"||read.Held!=null||read.Shop!=null)return;
        int w=frame.PixelWidth,h=frame.PixelHeight;
        if(h<320||w<1.5*h||w>2.65*h||(long)w*h>34000000)return;
        if(frame.Format!=PixelFormats.Bgra32&&frame.Format!=PixelFormats.Bgr32)
            frame=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);
        // Retain the top-right corner only, including the hope emblem to the left.
        int x0=w*2/5,width=w-x0,height=h*3/10;
        var pixels=new byte[width*height*4];
        frame.CopyPixels(new Int32Rect(x0,0,width,height),pixels,width*4,0);
        int At(int x,int y)=>(x+y*width)*4;
        int White(int x,int y){
            int k=At(x,y);return Math.Min(pixels[k],Math.Min(pixels[k+1],pixels[k+2]));
        }
        bool Coin(int x,int y){
            int k=At(x,y),b=pixels[k],g=pixels[k+1],r=pixels[k+2];
            return g>115&&b>82&&r<93&&g-r>75&&b-r>49&&b<g+12;
        }
        var marks=Parts(w*3/5-x0,0,width,h/12,Coin).Where(t=>
            t.W>=h*.034&&t.W<=h*.064&&t.H>=h*.03&&t.H<=h*.057&&
            t.W>t.H&&t.W<t.H*1.32&&t.N>.21*t.W*t.H&&t.N<.63*t.W*t.H).Take(2).ToArray();
        if(marks.Length!=1)return;
        var mark=marks[0];
        // Offsets in units of a 480-line field, derived from the coin triangle.
        double s=(mark.W/23d+mark.H/20d)/2;
        int X(int d)=>(int)Math.Round(mark.Cx+s*d);
        int Y(int d)=>(int)Math.Round(mark.Cy+s*d);
        if(X(-140)<0||Y(85)>height||X(50)>width||Y(32)<0)return;
        int yellow=0,feet=0;
        for(int y=Math.Max(0,Y(-13));y<Y(11);y++)for(int x=X(-140);x<X(-117);x++){
            int k=At(x,y),b=pixels[k],g=pixels[k+1],r=pixels[k+2];
            if(r>148&&g>90&&r-b>84&&g-b>49)yellow++;
        }
        for(int y=Y(31);y<Y(49);y++)for(int x=X(-5);x<X(13);x++)if(White(x,y)>173)feet++;
        if(yellow<95*s*s||feet<22*s*s||feet>102*s*s)return;
        int? Attempt(int cut){
            var glyphs=Parts(X(2),Y(51),X(40),Y(84),(x,y)=>White(x,y)>cut)
                .Where(t=>Math.Abs(t.Cy-Y(67))<=5*s&&t.H>=16.8*s&&t.H<=24.5*s&&
                    t.W>=3.2*s&&t.W<18*s&&t.N>=24*s*s&&t.X>X(2)&&t.X+t.W<X(40))
                .OrderBy(t=>t.X).ToArray();
            if(glyphs.Length is <1 or >2)return null;
            if(Math.Abs((glyphs[0].X+glyphs[^1].X+glyphs[^1].W)/2d-X(21))>3.3*s)return null;
            if(glyphs.Length==2&&((glyphs[1].Cx-glyphs[0].Cx)/s is <9 or >19||
               Math.Abs(glyphs[1].Cy-glyphs[0].Cy)>1.8*s))return null;
            int value=0;
            foreach(var t in glyphs){
                if(Digit(t,White,cut) is not int n||glyphs.Length>1&&n==0&&value==0)return null;
                value=10*value+n;
            }
            return value;
        }
        var results=new[]{Attempt(150),Attempt(165),Attempt(180)}.OfType<int>().ToArray();
        if(results.Length<2||results.Any(t=>t!=results[0]))return;
        int ap=results[0];
        if(MapMeters.For(read.Map)?.At("行动力") is int previous&&ap!=previous)return;
        if(read.Width>0&&read.Height>0)foreach(var word in read.Words){
            double cx=(word.x+word.w/2)*w/read.Width,cy=(word.y+word.h/2)*h/read.Height;
            if(Math.Abs(cx-x0-X(21))<7*s&&Math.Abs(cy-Y(67))<5*s&&word.h*h/read.Height>15*s&&
               int.TryParse(word.text,out int n)&&n!=ap)return;
        }
        values["行动力"]=ap.ToString();
    }

    readonly record struct Part(int X,int Y,int W,int H,int N){
        internal double Cx=>X+W*.5;
        internal double Cy=>Y+H*.5;
    }
    static IEnumerable<Part> Parts(int left,int top,int right,int bottom,Func<int,int,bool> test){
        int w=right-left,h=bottom-top;
        var ink=new bool[w*h];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)ink[y*w+x]=test(x+left,y+top);
        var q=new Queue<int>();
        for(int i=0;i<ink.Length;i++){
            if(!ink[i])continue;
            int minX=w,minY=h,maxX=0,maxY=0,count=0;
            q.Enqueue(i);ink[i]=false;
            while(q.Count>0){
                int j=q.Dequeue(),x=j%w,y=j/w;count++;
                minX=Math.Min(minX,x);minY=Math.Min(minY,y);maxX=Math.Max(maxX,x);maxY=Math.Max(maxY,y);
                for(int v=Math.Max(0,y-1);v<=Math.Min(y+1,h-1);v++)
                    for(int u=Math.Max(0,x-1);u<=Math.Min(x+1,w-1);u++){
                        int k=v*w+u;
                        if(ink[k]){ink[k]=false;q.Enqueue(k);}
                    }
            }
            yield return new(left+minX,top+minY,maxX-minX+1,maxY-minY+1,count);
        }
    }

    static int? Digit(Part t,Func<int,int,int> white,int cut){
        int w=t.W,h=t.H;
        double aspect=w/(double)h,coverage=t.N/(double)(w*h);
        if(aspect is <.22 or >.83||coverage is <.14 or >.55)return null;
        bool Ink(int x,int y)=>white(t.X+x,t.Y+y)>cut;
        bool Bar(double a,double b,double length){
            for(int y=(int)(a*h);y<b*h;y++){
                int count=0;
                for(int x=0;x<w;x++)if(Ink(x,y))count++;
                if(count>=length*w)return true;
            }
            return false;
        }
        bool Stroke(double x1,double x2,double y1,double y2){
            for(int y=(int)(y1*h);y<y2*h;y++)
                for(int x=(int)(x1*w);x<x2*w;x++)if(Ink(x,y))return true;
            return false;
        }
        // The supplied AP profiles omit 1-4. Require distinctive strokes in the
        // correct bands; in particular a 3 has a diagonal where 5 has a left stem.
        if(aspect<.46){
            for(int y=h/5;y<h*4/5;y++)
                if(!Enumerable.Range(w/3,(w+2)/3).Any(x=>Ink(x,y)))return null;
            return Bar(.85,1,.66)&&Stroke(0,.3,0,.2)&&!Stroke(0,.14,.28,.76)?1:null;
        }
        if(aspect<.52)return null;
        if(Bar(.49,.68,.79)&&Stroke(.49,.75,.04,.25)&&Stroke(.4,.73,.78,.98)&&!Stroke(0,.29,.7,.99))return 4;
        if(Bar(.83,1,.73)&&Stroke(.69,1,.15,.34)&&Stroke(.13,.48,.65,.86)&&!Stroke(0,.32,.27,.55))return 2;
        if(Bar(0,.14,.45)&&Stroke(.54,.78,.10,.23)&&Stroke(.78,1,.5,.76)&&Stroke(0,.24,.69,.95)
           &&!Stroke(0,.31,.17,.38))return 3;
        var profile=Profiles.Value;
        if(profile.Count==0)return null;
        // Same area-normalized 7 x 10 density features as vision/field_values.py.
        var vec=new double[70];
        for(int j=0;j<10;j++)for(int i=0;i<7;i++){
            double l=i*w/7d,r=(i+1)*w/7d,a=j*h/10d,b=(j+1)*h/10d;
            for(int y=(int)a;y<b;y++)for(int x=(int)l;x<r;x++)
                vec[7*j+i]+=Math.Clamp((white(t.X+x,t.Y+y)-165)/133d,-.5,.5)*
                    (Math.Min(x+1,r)-Math.Max(x,l))*(Math.Min(y+1,b)-Math.Max(y,a));
        }
        double norm=Math.Sqrt(vec.Sum(v=>v*v));
        if(norm<.01)return null;
        var rank=Enumerable.Range(5,5).Select(k=>(key:k,score:
            vec.Select((v,i)=>v*profile[k][i+1]).Sum()/norm-1.3*Math.Abs(aspect-profile[k][0])))
            .OrderByDescending(q=>q.score).ToArray();
        var best=rank[0];
        if(best.score<.855||best.score-rank[1].score<.13)return null;
        if(best.key==5&&(!Stroke(0,.32,.16,.37)||Stroke(.56,.85,.15,.24)))return null;
        return best.key;
    }
}
