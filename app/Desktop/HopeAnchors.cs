namespace Tide;

// Frame-local candidate. It requires BOTH pointers. No retained images or past numbers.
internal sealed partial class HeaderGlyphs {
    const int RegionWidth=164, RegionHeight=26;
    sealed record AnchorModel(float Cut,float[] Arrow,int[] Keys,float[] Weights);
    static readonly Lazy<AnchorModel?> modelHope=new(LoadHope);
    static AnchorModel? LoadHope(){
        using var s=typeof(HeaderGlyphs).Assembly.GetManifestResourceStream("Tide.HopeDigits");
        if(s==null||s.Length<4||s.Length>1000000)return null;
        using var br=new BinaryReader(s);
        if(br.ReadInt32()!=0x31444F48||s.Length<12)return null;
        int n=br.ReadInt32();float min=br.ReadSingle();
        if(n<10||n>2000||min is not (>=.60f and <=1.0f)||s.Length!=12+209*4+n*(4+108*4))return null;
        float[] arrow=new float[209],bank=new float[n*108];int[] keys=new int[n];
        for(int i=0;i<arrow.Length;i++)arrow[i]=br.ReadSingle();
        for(int i=0;i<n;i++){
            keys[i]=br.ReadInt32();if(keys[i]<0||keys[i]>9)return null;
            for(int j=0;j<108;j++)bank[i*108+j]=br.ReadSingle();
        }
        return new(min,arrow,keys,bank);
    }
    static (int X,int Y,double Score) Pointer(ReadOnlySpan<byte> a,float[] template,bool limit){
        int start=limit?43:2,stop=(limit?142:104)-11;
        double best=0;int bx=0,by=0;
        for(int j=0;j<=RegionHeight-19;j++)for(int i=start;i<=stop;i++){
            int sum=0,squares=0,k=0;double dot=0;
            for(int y=0;y<19;y++){
                int p=(y+j)*RegionWidth+i;
                for(int x=0;x<11;x++){
                    int val=a[p+x];sum+=val;squares+=val*val;dot+=template[k++]*val;
                }
            }
            double norm=squares-sum*(double)sum/209;
            if(norm<209*36||dot<=0)continue;
            double score=dot/Math.Sqrt(norm);
            if(score>best){best=score;bx=i+5;by=j+9;}
        }
        return (bx,by,best);
    }
    // Area-weighted 14x22 to 9x12. Unknown trailing strokes invalidate the number.
    static int Symbol(ReadOnlySpan<byte> pixels,double center,int cy,AnchorModel model,ref double quality){
        if(center+4>=RegionWidth)return -1;
        Span<float> block=stackalloc float[14*22];Span<float> vec=stackalloc float[108];vec.Clear();
        double left=center-6.5,top=cy-11.25;
        int ix=(int)Math.Floor(left),iy=(int)Math.Floor(top);
        double dx=left-ix,dy=top-iy;
        double sum=0,squares=0,core=0,coreSquares=0;
        for(int y=0;y<22;y++)for(int x=0;x<14;x++){
            int x0=Math.Clamp(ix+x,0,RegionWidth-1),x1=Math.Clamp(ix+x+1,0,RegionWidth-1);
            int a=Math.Clamp(iy+y,0,RegionHeight-1)*RegionWidth,b=Math.Clamp(iy+y+1,0,RegionHeight-1)*RegionWidth;
            double v=(pixels[a+x0]*(1-dx)+pixels[a+x1]*dx)*(1-dy)+(pixels[b+x0]*(1-dx)+pixels[b+x1]*dx)*dy;
            block[y*14+x]=(float)v;sum+=v;squares+=v*v;
            if(x>=4&&x<10){core+=v;coreSquares+=v*v;}
        }
        double lvl=coreSquares/132-Math.Pow(core/132,2),variance=squares/308-Math.Pow(sum/308,2);
        if(lvl<81)return lvl>36&&variance>169?-2:-1;
        if(variance<144||lvl<121)return -2;
        for(int y=0;y<22;y++)for(int x=0;x<14;x++){
            float v=(float)(block[y*14+x]-sum/308);
            for(int j=y*12/22;j*22<(y+1)*12;j++)for(int i=x*9/14;i*14<(x+1)*9;i++)
                vec[j*9+i]+=v*(Math.Min((i+1)*14,(x+1)*9)-Math.Max(i*14,x*9))*(Math.Min((j+1)*22,(y+1)*12)-Math.Max(j*22,y*12));
        }
        double length=0;foreach(float v in vec)length+=v*v;
        if(length<.0001)return -2;
        float inverse=(float)(1/Math.Sqrt(length));
        Span<float> ranks=stackalloc float[10];ranks.Fill(-1f);
        for(int k=0;k<model.Keys.Length;k++){
            float dot=0;int offset=k*108;
            for(int j=0;j<108;j++)dot+=model.Weights[offset+j]*vec[j];
            int d=model.Keys[k];ranks[d]=Math.Max(ranks[d],dot*inverse);
        }
        int digit=0;float first=-2,second=-2;
        for(int i=0;i<10;i++){
            if(ranks[i]>first){second=first;first=ranks[i];digit=i;}
            else second=Math.Max(second,ranks[i]);
        }
        quality=Math.Min(quality,Math.Min(first,.5+1.5*(first-second)));
        return digit;
    }
    static string? ReadAt(ReadOnlySpan<byte> a,int x,int y,AnchorModel model,ref double quality){
        string result="";
        for(int j=0;j<3;j++){
            int d=Symbol(a,x+12.4+13.6*j,y,model,ref quality);
            if(d==-1)break;
            if(d<0)return null;
            result+=(char)('0'+d);
        }
        return result==""||result.Length>1&&result[0]=='0'?null:result;
    }
    void AnchorHope(Dictionary<string,string> values,double cx,double ay,double scale){
        var model=modelHope.Value;
        if(model==null||scale<.8||scale>2.1)return;
        Span<byte> left=stackalloc byte[RegionWidth*RegionHeight];
        Span<byte> right=stackalloc byte[RegionWidth*RegionHeight];
        left.Clear();right.Clear();
        double x0=cx+20*scale,y0=ay-4*scale;
        for(int j=0;j<RegionHeight;j++)for(int i=0;i<RegionWidth;i++){
            double dx=x0+i*scale,dy=y0+j*scale;
            int x=(int)Math.Floor(dx),y=(int)Math.Floor(dy);
            if(x<0||x+1>=w||y<0||y+1>=h)continue;
            int n=y*w+x;
            for(int ch=0;ch<=1;ch++){
                double u=Ink(n,ch)*(1-dx+x)+Ink(n+1,ch)*(dx-x);
                double v=Ink(n+w,ch)*(1-dx+x)+Ink(n+w+1,ch)*(dx-x);
                byte val=(byte)Math.Clamp((int)Math.Round(u*(1-dy+y)+v*(dy-y)),0,255);
                if(ch==1)left[j*RegionWidth+i]=val;else right[j*RegionWidth+i]=val;
            }
        }
        var (a,b,c)=Pointer(left,model.Arrow,false);var (d,e,f)=Pointer(right,model.Arrow,true);
        if(Math.Min(c,f)<.8||Math.Abs(b-e)>2||d-a<20||b<10||e<10)return;
        double quality=1;
        string? have=ReadAt(left,a,b,model,ref quality);
        if(have==null||d-a<13*have.Length+5||quality<.60)return;
        string? limit=ReadAt(right,d,e,model,ref quality);
        if(limit==null||limit=="0"||int.Parse(have)>int.Parse(limit)||quality<.60)return;
        string pair=have+"/"+limit;
        if(values.TryGetValue("希望",out string? old)&&old!=have&&old!=pair){
            values.Remove("希望");conflictHope=true;return;
        }
        if(quality>=model.Cut)values["希望"]=pair;
    }
    bool conflictHope;
}
