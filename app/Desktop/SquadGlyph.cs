using System.Globalization;
using System.Threading;
namespace Tide;

// A narrow, open-set second opinion for short labels. Templates are rendered
// from installed fonts in RAM. No video pixels, learned glyphs or user data.
internal static class SquadGlyph
{
    internal static bool Target(string n)=>n is "珊比" or "铃兰" or "余" or "豆苗";
    internal static int Slot(int x,int y){
        int col=x switch{>=342 and <=439=>0,>=777 and <=891=>1,>=1205 and <=1360=>2,_=>-1};
        if(col<0)return -1;
        int start=col==1?4:col==2?9:0;
        int bottom=y+24;
        for(int at=start;at<start+(col==1?5:4);at++)
            if(Math.Abs(SquadGrid.Corner(at).B*900d/480-bottom)<=18)return at;
        return -1;
    }
    sealed record Print(string Name,float[] Vector);
    static readonly Lazy<Task<Print[]>> system=new(()=>{
        var done=new TaskCompletionSource<Print[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var names=BossGuide.Actors.Keys.Where(n=>n.Length is 1 or 2).Distinct(StringComparer.Ordinal).ToArray();
        var t=new Thread(()=>{
            try{
                var set=new List<Print>();
                foreach(var face in new[]{"Microsoft YaHei","DengXian","SimHei"})foreach(bool heavy in new[]{false,true}){
                    foreach(int phase in new[]{0,2})Draw(names,face,heavy,(n,band)=>{
                        if(Vector(band,out var f)&&f.Length==n.Length*100)set.Add(new(n,f));
                    },phase);
                }
                done.TrySetResult(set.ToArray());
            }catch(Exception e)when(e is not OutOfMemoryException){done.TrySetResult(Array.Empty<Print>());}
            finally{Dispatcher.CurrentDispatcher.InvokeShutdown();}
        }){IsBackground=true,Name="Bento short label comparison"};
        t.SetApartmentState(ApartmentState.STA);t.Start();return done.Task;
    });
    // Render only text and keep the normalized name features. Use a 4x grid
    // to cover slight pixel phase differences after scaling to the game plane.
    internal static void Draw(string[] names,string family,bool heavy,Action<string,byte[]> accept,int phase=0)
    {
        var font=new Typeface(new FontFamily(family),FontStyles.Normal,heavy?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
        if(!font.TryGetGlyphTypeface(out _))return;
        const int width=280,height=56,columns=5;
        foreach(var block in names.Chunk(75)){
            int w=width*columns,h=height*((block.Length+columns-1)/columns);
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen()){
                dc.DrawRectangle(Brushes.Black,null,new Rect(0,0,w,h));
                for(int i=0;i<block.Length;i++){
                    var label=new FormattedText(block[i],CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,font,40,Brushes.White,1);
                    int x=i%columns*width,y=i/columns*height;
                    dc.PushClip(new RectangleGeometry(new Rect(x,y,width,height)));
                    dc.DrawText(label,new Point(x+8+phase,y-2));dc.Pop();
                }
            }
            var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(visual);
            var gray=new FormatConvertedBitmap(bmp,PixelFormats.Gray8,null,0);
            var pixels=new byte[w*h];gray.CopyPixels(pixels,w,0);
            for(int i=0;i<block.Length;i++){
                var row=new byte[700];
                for(int y=0;y<10;y++)for(int x=0;x<70;x++){
                    int p=(i/columns*height+6+y*4)*w+i%columns*width+x*4;
                    int v=0;
                    for(int a=0;a<4;a++)for(int b=0;b<4;b++)v+=pixels[p+a*w+b];
                    row[y*70+x]=(byte)(33+v*212/(255*16));
                }
                accept(block[i],row);
            }
        }
    }
    static bool Vector(byte[] strip,out float[] vec){
        vec=Array.Empty<float>();
        if(strip.Length!=700)return false;
        int left=70,right=-1,lights=0;
        for(int x=0;x<70;x++){
            int n=0;
            for(int y=0;y<10;y++)if(strip[y*70+x]>=125)n++;
            lights+=n;
            if(n>=2){left=Math.Min(left,x);right=Math.Max(right,x);}
        }
        int w=right-left+1;
        if(left>6||right>25||w<6||w is 14 or 15||lights<13||lights>220)return false;
        int length=w<14?1:2;
        if(lights<length*11||w>length*12)return false;
        int top=10,bottom=-1,tail=0;
        for(int y=0;y<10;y++){
            int n=0;
            for(int x=left;x<=right;x++)if(strip[y*70+x]>111)n++;
            if(n>=2){top=Math.Min(top,y);bottom=Math.Max(bottom,y);}
            // Look past the last strong strokes, including faint suffixes.
            for(int x=right+2;x<=right+12;x++)if(strip[y*70+x]>=104)tail++;
        }
        int h=bottom-top+1;
        if(h<6||tail>4||w/(double)h<(length==1?.57:1.52)||w/(double)h>(length==1?1.49:2.8))return false;
        int ncols=10*length;
        var z=new float[10*ncols];
        for(int y=top;y<=bottom;y++)for(int x=left;x<=right;x++){
            float value=Math.Clamp((strip[70*y+x]-82)/117f,0,1);
            double fx=(x-left+.5)*ncols/w-.5,fy=(y-top+.5)*10/h-.5;
            int ax=(int)Math.Floor(fx),ay=(int)Math.Floor(fy);
            for(int v=ay;v<=ay+1;v++)for(int u=ax;u<=ax+1;u++)
                if(v>=0&&u>=0&&v<10&&u<ncols)z[v*ncols+u]+=value*(float)((1-Math.Abs(u-fx))*(1-Math.Abs(v-fy)));
        }
        float mean=z.Average(),power=0;
        for(int i=0;i<z.Length;i++){z[i]-=mean;power+=z[i]*z[i];}
        if(power<1)return false;
        float norm=MathF.Sqrt(power);
        for(int i=0;i<z.Length;i++)z[i]/=norm;
        vec=z;return true;
    }
    internal static async Task<string> Resolve(byte[] strip){
        if(!Vector(strip,out var v))return "";
        var examples=await system.Value.ConfigureAwait(false);
        if(examples.Length<120)return "";
        string best="";float first=0,second=0;
        foreach(var p in examples){
            var w=p.Vector;
            if(w.Length!=v.Length)continue;
            float x=0;
            for(int i=0;i<v.Length;i++)x+=v[i]*w[i];
            if(x>first){
                if(best!=p.Name)second=first;
                first=x;best=p.Name;
            }else if(best!=p.Name&&second<x)second=x;
        }
        return first>=.87&&first-second>=.10&&Target(best)?best:"";
    }
    internal static async Task<SquadEvidence.Label[]> Read(byte[] plane,SquadEvidence.Sample sample){
        var names=new List<SquadEvidence.Label>();
        if(plane.Length!=854*480||!sample.Cells.Sure||sample.Popup||sample.Wide||sample.Mask||sample.Transitional)
            return names.ToArray();
        for(int i=0;i<13;i++){
            if((sample.Cells.Occupied&(1<<i))==0)continue;
            var (r,b)=SquadGrid.Corner(i);
            var strip=new byte[700];
            for(int y=0;y<10;y++)Buffer.BlockCopy(plane,(b-13+y)*854+r-78,strip,70*y,70);
            string name=await Resolve(strip).ConfigureAwait(false);
            if(name!="")names.Add(new(i,name));
        }
        return names.ToArray();
    }
}
