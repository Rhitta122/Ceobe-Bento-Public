// Last-resort check for the unhyphenated Greek markers in 黑流. The OCR
// evidence for 沙盘 is required separately. Never use a bare stem as a grade.
namespace Tide;
internal static class SandTableMark {
    const int W=14,H=20;
    sealed record Shape(char Letter,double Aspect,byte[] Mask);
    static readonly Lazy<List<Shape>> Bank=new(Build);
    static List<Shape> Build(){
        var candidates=new List<Shape>();
        foreach(var name in new[]{"Microsoft YaHei","SimHei","SimSun","DengXian","Segoe UI"})
        foreach(var weight in new[]{FontWeights.Normal,FontWeights.Bold}){
            var face=new Typeface(new FontFamily(name),FontStyles.Normal,weight,FontStretches.Normal);
            if(!face.TryGetGlyphTypeface(out var type))continue;
            foreach(char ch in "αβγ阝卩aAbBoO0d6pρßδ89S"){
                if(!type.CharacterToGlyphMap.TryGetValue(ch,out ushort index)||index==0)continue;
                var path=type.GetGlyphOutline(index,100,100);var bounds=path.Bounds;
                if(bounds.IsEmpty||bounds.Width<=0||bounds.Height<=0)continue;
                var values=new byte[W*H];
                for(int j=0;j<H;j++)for(int i=0;i<W;i++){
                    var pt=new Point(bounds.X+(i+.5)*bounds.Width/W,bounds.Y+(j+.5)*bounds.Height/H);
                    if(path.FillContains(pt))values[j*W+i]=255;
                }
                candidates.Add(new Shape(ch,bounds.Width/bounds.Height,values));
            }
        }
        return candidates;
    }
    internal static string? Read(byte[] ink,int width,int height){
        if(width<28||height<13||ink.Length!=width*height||width<2.12*height||width>3.3*height)return null;
        // Split only on a near-empty column. A few dim pixels can bridge
        // a one-pixel gap in small captures.
        int x0=-1;
        for(int x=(int)(width*.87);x>=width*.66;x--){
            int score=0;
            for(int y=0;y<height;y++)score+=ink[y*width+x];
            if(score<=184){x0=x+1;break;}
        }
        if(x0<0)return null;
        int left=width,top=height,right=-1,bottom=-1;
        for(int y=0;y<height;y++)for(int x=x0;x<width;x++){
            if(ink[y*width+x]<65)continue;
            left=Math.Min(x,left);right=Math.Max(x,right);top=Math.Min(y,top);bottom=Math.Max(y,bottom);
        }
        int w=right-left+1,h=bottom-top+1;
        if(w<6||h<7||left<1.78*height||left>2.65*height||left<.72*width||left>.88*width)return null;
        double aspect=w/(double)h;
        bool alpha=h>=height*.42&&h<=height*.69&&top>=height*.22&&bottom+1<=height*.95&&aspect is >=.78 and <=1.27;
        bool beta=h>=height*.82&&top<=height*.17&&bottom+1>=height*.93&&aspect is >=.38 and <=.7;
        if(!alpha&&!beta)return null;
        var sample=new double[W*H];
        for(int y=0;y<H;y++)for(int x=0;x<W;x++){
            double x1=x*(double)w/W,x2=(x+1)*(double)w/W,y1=y*(double)h/H,y2=(y+1)*(double)h/H;
            for(int j=(int)y1;j<y2;j++)for(int i=(int)x1;i<x2;i++)
                sample[y*W+x]+=ink[(j+top)*width+left+i]*(Math.Min(x2,i+1)-Math.Max(x1,i))*(Math.Min(y2,j+1)-Math.Max(y1,j))*W*H/(w*h);
        }
        double best=1,other=1;
        char expected=alpha?'α':'β';
        foreach(var shape in Bank.Value){
            double total=0;
            for(int i=0;i<sample.Length;i++){
                var d=sample[i]-shape.Mask[i];total+=d*d;
            }
            var error=total/(255*255*W*H)+.18*Math.Abs(aspect-shape.Aspect);
            if(shape.Letter==expected)best=Math.Min(best,error);
            else other=Math.Min(other,error);
        }
        return best<.185&&other-best>.032?"沙盘"+expected:null;
    }
}
