namespace Tide;

// When only part of the banner survives a panel or the top arc, a third of
// the caption can fail the ordinary light-pixel gate. Check all six glyphs
// together at +/- 3 px around the old anchor. This can veto a sample only.
internal static class IceNotice {
    const int W=1280,H=720,Cols=47,Rows=9,N=Cols*Rows;
    // Quantized, centred luminance coefficients estimated from two visible
    // captions on a development map. No map label, time or node type as input.
    static readonly sbyte[] Weights={
        7,7,4,4,7,8,9,11,11,12,7,6,11,11,11,11,11,10,7,10,12,12,11,10,10,8,7,7,6,9,10,10,8,6,7,5,9,9,9,9,7,3,6,6,2,4,6,
        -4,-4,-9,-9,-3,-4,3,10,8,9,-2,-6,8,10,11,10,6,1,-7,3,7,6,8,13,14,2,1,4,-2,12,14,14,3,-5,-3,-4,7,10,10,9,0,-9,1,3,-7,0,6,
        -8,-6,-12,-11,-9,-10,-3,2,-7,-10,-11,-13,-10,-9,1,4,-6,-14,-15,-8,-8,-5,2,9,5,-5,-5,-1,-7,3,7,10,-8,-17,-14,-17,-8,-5,3,4,-9,-14,-10,-6,-15,-13,-5,
        -6,-6,-9,-10,-7,-7,2,10,0,-10,1,2,-11,-5,9,11,0,-10,3,0,-5,7,12,8,-5,-8,-12,-8,-15,-9,4,4,-7,1,-5,-10,2,4,9,4,-8,-1,-10,-14,-11,-11,-5,
        -10,-14,-16,-11,-7,-6,2,13,11,-3,-3,0,-7,8,14,7,-11,-8,3,-8,-13,-1,9,9,-6,-8,-6,-3,-12,4,13,11,1,0,-8,-13,-2,2,9,3,-8,-7,-10,-13,-13,-11,0,
        -9,-5,-7,-8,0,4,9,14,14,6,-13,-15,1,14,14,4,-12,-5,5,-8,-13,-1,9,10,-6,-8,-2,1,-6,11,12,13,7,-2,-11,-15,-5,0,8,11,0,-18,-5,6,-12,-13,5,
        -6,0,-4,-7,1,-5,8,11,6,-2,-11,-13,-6,4,11,12,-1,-4,11,-1,-7,7,13,7,-9,-12,-8,-4,-8,4,-2,7,9,8,-2,-9,5,7,9,9,-4,-14,-8,1,-13,-13,3,
        -5,-8,-10,-11,-10,-9,6,4,-8,-6,5,7,-2,-8,1,12,2,-6,-2,-9,-11,-6,2,2,-13,-12,-7,-3,-8,-8,-4,2,-5,-6,-10,-12,-7,-7,-1,1,-4,3,0,-8,-6,-6,-5,
        5,3,3,3,1,3,8,6,3,8,11,11,10,5,7,12,9,4,4,4,3,3,5,6,3,7,10,11,6,3,9,8,3,2,3,2,2,1,4,5,6,9,6,1,5,4,0,
    };
    static readonly int Total=Weights.Sum(v=>(int)v);
    static readonly double Energy=Weights.Sum(v=>v*v)-(double)Total*Total/N;
    // A menu or the arc at the top may cover one end. Require the whole
    // line and the exposed three glyphs to agree at the very same offset.
    // Never combine evidence from two nodes or neighboring video frames.
    internal const double LineThreshold=.56,MinSupport=.30,HalfThreshold=.75;
    public static bool Match(byte[] pixels,int x,int y){
        var line=Measure(pixels,x,y,out double side,out double faded);
        return line>=LineThreshold||side>=HalfThreshold||faded>=FadeThreshold;
    }
    static double Half(ReadOnlySpan<int> values,int stride,int start,int first){
        const int count=23*Rows;
        int sum=0,dot=0,offset=0,energy=0;
        long square=0;
        for(int row=0;row<Rows;row++){
            int at=start+2*(row*stride+first);
            for(int c=0;c<23;c++){
                int a=values[at+c*2];
                int w=Weights[row*Cols+first+c];
                sum+=a;square+=a*a;dot+=a*w;offset+=w;energy+=w*w;
            }
        }
        if(sum<90*16*count||sum>224*16*count)return 0;
        double v=square-(double)sum*sum/count;
        if(v<160*160*count)return 0;
        double cov=dot-(double)sum*offset/count;
        return cov<=0?0:cov/Math.Sqrt(v*(energy-(double)offset*offset/count));
    }
    // A translucent detail panel often darkens a caption from left to right.
    // Compare the vertical strokes after removing each column's mean. Four
    // adjacent glyphs must agree at one offset. A blank band supplies no vote.
    internal const double FadeThreshold=.70;
    static double Strokes(ReadOnlySpan<int> values,int stride,int start,int first){
        long energy=0,cov=0;
        int refEnergy=0,sum=0;
        for(int c=first;c<first+15;c++){
            int a=0,w=0,aa=0,ww=0,aw=0;
            for(int r=0;r<Rows;r++){
                int u=values[start+2*(r*stride+c)],v=Weights[r*Cols+c];
                a+=u;w+=v;aa+=u*u;ww+=v*v;aw+=u*v;
            }
            sum+=a;
            energy+=Rows*aa-a*a;refEnergy+=Rows*ww-w*w;
            cov+=Rows*aw-a*w;
        }
        if(sum<16*72*Rows*15||sum>16*228*Rows*15||energy<Rows*Rows*15*80*80||refEnergy<=0||cov<=0)return 0;
        return cov/Math.Sqrt((double)energy*refEnergy);
    }
    internal static double Measure(byte[] pixels,int x,int y,out double side)=>
        Measure(pixels,x,y,out side,out _);
    internal static double Measure(byte[] pixels,int x,int y,out double side,out double faded){
        side=0;faded=0;
        if(pixels.Length!=W*H*4||x<50||x>W-50||y<51||y>=H)return 0;
        // Precompute each 2x2 sum. 100x24 is the complete search region.
        const int Stride=99;
        Span<int> values=stackalloc int[Stride*23];
        Span<int> prev=stackalloc int[Stride];
        for(int j=0;j<24;j++){
            int start=((y-51+j)*W+x-50)*4;
            int left=pixels[start]+2*pixels[start+1]+pixels[start+2];
            for(int i=0;i<Stride;i++){
                int k=start+4*(i+1);
                int right=pixels[k]+2*pixels[k+1]+pixels[k+2];
                int h=left+right;
                if(j>0)values[(j-1)*Stride+i]=h+prev[i];
                prev[i]=h;left=right;
            }
        }
        double best=0;
        for(int top=0;top<=6;top++)for(int left=0;left<=6;left++){
            int count=0,sum=0,dot=0;
            long square=0;
            for(int r=0;r<Rows;r++){
                int at=(top+2*r)*Stride+left;
                for(int c=0;c<Cols;c++){
                    int a=values[at+c*2];
                    sum+=a;square+=a*a;dot+=a*Weights[count++];
                }
            }
            if(sum<90*16*N||sum>224*16*N)continue;
            double var=square-(double)sum*sum/N;
            if(var<160*160*N)continue;
            double cov=dot-(double)sum*Total/N;
            if(cov<=0)continue;
            double score=cov/Math.Sqrt(var*Energy);
            best=Math.Max(best,score);
            if(score<.20||score>=LineThreshold)continue;
            int start=top*Stride+left;
            double center=Strokes(values,Stride,start,16);
            if(center>.50)
                faded=Math.Max(faded,Math.Min(center,Math.Max(Strokes(values,Stride,start,0),Strokes(values,Stride,start,32))));
            if(score<MinSupport)continue;
            side=Math.Max(side,Math.Max(Half(values,Stride,start,0),Half(values,Stride,start,Cols-23)));
        }
        return best;
    }
}
