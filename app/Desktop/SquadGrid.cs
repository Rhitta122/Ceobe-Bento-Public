using System.Runtime.CompilerServices;
using System.Threading;
namespace Tide;

// The secondary measurement plane is 854 x 480. The legacy OCR plane is
// left untouched. All image data expires when ReadFrame returns.
internal static class SquadGrid
{
    internal sealed record Stamp(long Serial,long Time);
    static long serial;
    static readonly ConditionalWeakTable<BitmapSource,Stamp> source=new();
    internal static Stamp Mark(BitmapSource frame)=>source.GetValue(frame,_=>
        new(Interlocked.Increment(ref serial),Environment.TickCount64));
    internal const int Width=854,Height=480;
    internal static (int R,int B) Corner(int slot,bool wide=false)
    {
        int col=slot<4?0:slot<9?1:2;
        int row=slot-(col==0?0:col==1?4:9);
        return wide?(col==0?262:col==1?529:816,(int)Math.Round((col==1?109:153)+row*82.4)):
            (col==0?276:col==1?515:770,(int)Math.Round((col==1?123:162)+row*73.8));
    }
    internal static bool Dialog(IEnumerable<Box> words)=>words.Any(x=>{
        var t=x.text.Replace(" ","").Replace("　","");
        return t.Contains("无法出战")||t.Contains("不可出战")||t.Contains("不能出战")||
            t.Contains("战后离开")||t.Contains("战后离队")||t.Contains("本次行动后")||
            t.Contains("确认出战")||t.Contains("是否继续")||t.Contains("正在提交反馈");
    });
    internal static SquadEvidence.Sample Read(BitmapSource image,Stamp mark)=>Read(image,mark,out _);
    internal static SquadEvidence.Sample Read(BitmapSource image,Stamp mark,out byte[] plane)
    {
        var scale=new TransformedBitmap(image,new ScaleTransform((double)Width/image.PixelWidth,(double)Height/image.PixelHeight));
        var pixels=new FormatConvertedBitmap(scale,PixelFormats.Bgra32,null,0);
        if(pixels.PixelWidth!=Width||pixels.PixelHeight!=Height)throw new InvalidOperationException("编队预览比例");
        var bytes=new byte[4*Width*Height];pixels.CopyPixels(bytes,4*Width,0);
        var g=plane=new byte[Width*Height];
        for(int i=0;i<g.Length;i++){
            int k=i*4;
            g[i]=(byte)((1868*bytes[k]+9617*bytes[k+1]+4899*bytes[k+2]+8192)>>14);
        }
        // A centered dark dialogue and a cyan action bar warrant abstention.
        // They never identify a restriction or the name of an expiring hire.
        int cyan=0;
        for(int y=308;y<332;y++)for(int x=444;x<784;x++){
            int k=(y*Width+x)*4;
            if(bytes[k+1]-bytes[k+2]>50&&bytes[k]-bytes[k+2]>28&&bytes[k+1]>94)cyan++;
        }
        bool popup=cyan>24*340*.60&&Mean(g,340,168,212,92)<70;
        return Analyze(g,mark,popup);
    }

    static double Mean(byte[] g,int x,int y,int width,int height)
    {
        int sum=0;
        for(int j=y;j<y+height;j++)for(int i=x;i<x+width;i++)sum+=g[j*Width+i];
        return sum/(double)(width*height);
    }
    static double Edge(byte[] g,int r,int b)
    {
        double side=Mean(g,r+3,b-17,7,13)-Mean(g,r-20,b-17,10,13);
        double lower=Mean(g,r-70,b+3,55,4)-Mean(g,r-70,b-6,55,4);
        return Math.Clamp(Math.Min(side,lower),0,160);
    }
    internal static double Cell(byte[] g,int r,int b,out bool dim)
    {
        int dark=0,sum=0,square=0,texture=0,strip=0,left=0;
        for(int y=b-58;y<b-7;y++)for(int x=r-175;x<r-16;x++){
            int k=y*Width+x,v=g[k];
            sum+=v;square+=v*v;
            if(v<109)dark++;
            if(x>r-175&&Math.Abs(v-g[k-1])>22)texture++;
        }
        for(int y=b-13;y<b-3;y++)for(int x=r-74;x<r-12;x++)
            if(g[y*Width+x]<110)strip++;
        for(int y=b-49;y<b-16;y++)for(int x=r-188;x<r-146;x++)
            if(g[y*Width+x]<110)left++;
        const double area=51*159;
        double mu=sum/area,sigma=Math.Sqrt(Math.Max(0,square/area-mu*mu));
        double score=SquadEvidence.Presence(dark/area,sigma/100,strip/620d,left/(33d*42),texture/(51d*158));
        dim=false;
        if(score>.85){
            int light=0,center=0;sum=square=0;
            for(int y=b-56;y<b-13;y++)for(int x=r-178;x<r-27;x++){
                int v=g[y*Width+x];sum+=v;square+=v*v;
                if(v>145){light++;if(y>=b-45&&y<b-24)center++;}
            }
            double avg=sum/(43d*151);
            dim=avg<70&&square/(43d*151)-avg*avg<45*45&&light is >=70 and <=400&&center>=.7*light;
        }
        return score;
    }
    internal static SquadEvidence.Sample Analyze(byte[] g,Stamp mark,bool popup=false)
    {
        if(g.Length!=Width*Height)throw new ArgumentException("编队格位尺寸");
        double normal=0,wide=0;bool dim=false;
        Span<double> values=stackalloc double[13];
        int borders=0;
        for(int i=0;i<13;i++){
            var (r,b)=Corner(i);
            values[i]=Cell(g,r,b,out bool mask);dim|=mask;
            double edge=Edge(g,r,b);
            if(values[i]>.85&&edge>=30)borders++;
            if(i<9){
                var (a,c)=Corner(i,true);
                normal+=edge;wide+=Edge(g,a,c);
            }
        }
        var slots=SquadEvidence.Classify(values);
        bool outer=wide>normal+80;
        // Weak geometry keeps the first reader only. No assumptions about
        // consecutive slots: users may leave gaps or fill the right column first.
        if(!outer&&borders<2)slots=slots with{Unknown=8191};
        return new(mark.Serial,mark.Time,slots,Array.Empty<string>(),popup,outer,dim);
    }

    // Normalize each column on a separate copy with the original OCR scale.
    // Delta is in 854 px units. Reading from the immutable source avoids
    // double-shifting when adjacent destination intervals touch.
    internal static byte[] Align(byte[] gray)
    {
        const int stride=1600;
        if(gray.Length!=stride*900)throw new ArgumentException("名牌尺寸");
        byte[] result=(byte[])gray.Clone();
        int X(int x)=>(int)Math.Round(x*stride/(double)Width);
        for(int y=96;y<791;y++){
            int k=stride*y;
            foreach(var (a,b,offset) in shifts){
                int left=X(a),n=X(b)-left;
                Array.Fill(result,(byte)210,k+left,n);
                Buffer.BlockCopy(gray,k+left,result,k+left+X(offset),n);
            }
        }
        return result;
    }
    static readonly (int,int,int)[] shifts={(56,286,6),(302,539,-3),(550,787,-12)};
}
