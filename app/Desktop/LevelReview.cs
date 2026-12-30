namespace Tide;

// All additional evidence is local to a single frame. Never turn a candidate
// into an observation unless the caller has confirmed a map or map fragment.
internal sealed partial class HeaderGlyphs {
    [Flags]
    internal enum Dispute { None=0, Ingot=1, Level=2, Life=4, Shield=8 }
    bool reviewBlack,allowSupplement,checkHopeOnly,reviewLimit;
    Dispute disputed;
    internal static Dictionary<string,string> ReadForScene(BitmapSource frame,bool confirmed,bool fragment,
                                     out bool obscured,out bool hopeConflict,out Dispute blocks,bool evidence=false,bool reviewPartialLimit=false){
        var values=ReadLiveScene(null,frame,confirmed,fragment,out obscured,out hopeConflict,out blocks,evidence,reviewPartialLimit,out bool counting);
        if(counting)values.Remove("源石锭");
        return values;
    }
    internal static Dictionary<string,string> ReadLiveScene(Reading? observed,BitmapSource frame,bool confirmed,bool fragment,
                                     out bool obscured,out bool hopeConflict,out Dispute blocks,bool evidence,bool reviewPartialLimit,out bool counting){
        obscured=hopeConflict=counting=false;blocks=Dispute.None;
        if(Catalog.Topic=="blackflow"&&(confirmed||fragment)&&
           frame.PixelWidth/(double)frame.PixelHeight is >=1.34 and <1.54&&
           FramedLevel(frame,confirmed) is {} inset)return new(){{"指挥等级",inset}};
        if(frame.PixelHeight<360||frame.PixelWidth/(double)frame.PixelHeight is <1.54 or >2.56)return new();
        var reader=new HeaderGlyphs(frame) {
            reviewVitals=true,
            reviewLimit=confirmed||reviewPartialLimit,
            choice=observed,
            checkHopeOnly=evidence&&!confirmed&&!fragment,
            reviewBlack=Catalog.Topic=="blackflow",
            allowSupplement=Catalog.Topic=="blackflow"&&(confirmed||fragment)
        };
        var values=reader.Parse(confirmed||fragment);
        obscured=reader.obscuredLife;hopeConflict=reader.conflictHope;blocks=reader.disputed;counting=reader.countingCoins;
        if(reader.allowSupplement&&values.Count==0&&!obscured&&!hopeConflict&&blocks==Dispute.None&&
           FramedLevel(frame,confirmed) is {} framed)values["指挥等级"]=framed;
        return values;
    }
    // One template for the command label, one prototype per represented recording
    // and digit. A corrupt/missing optional resource disables the extra read.
    sealed record LevelBank(int[] Keys,float[] Samples,float[] Tag,float Anchor,float Confidence,float Lead);
    static readonly Lazy<LevelBank?> levelBank=new(LoadLevel);
    static LevelBank? LoadLevel() {
        using var s=typeof(HeaderGlyphs).Assembly.GetManifestResourceStream("Tide.LevelDigits");
        if(s==null||s.Length<20||s.Length>65536)return null;
        using var br=new BinaryReader(s);
        if(br.ReadInt32()!=0x394C564C)return null;
        int count=br.ReadInt32();
        float anchor=br.ReadSingle(),confidence=br.ReadSingle(),lead=br.ReadSingle();
        if(count is <3 or >64||s.Length!=20+4*416+count*(4+144*4)||
           anchor is not (>=.60f and <=1)||confidence is not (>=.85f and <=1)||lead is not (>=.07f and <=1))return null;
        float[] tag=new float[416],a=new float[count*144];int[] keys=new int[count];
        bool Vector(Span<float> dst){
            double total=0;
            for(int j=0;j<dst.Length;j++){float v=br.ReadSingle();dst[j]=v;total+=v*v;}
            return total is >=.998 and <=1.002;
        }
        if(!Vector(tag))return null;
        for(int i=0;i<count;i++) {
            keys[i]=br.ReadInt32();
            if(keys[i] is <1 or >9||!Vector(a.AsSpan(144*i,144)))return null;
        }
        if(keys.Distinct().Count()<3)return null;
        return new(keys,a,tag,anchor,confidence,lead);
    }
    // Project a small monochrome region in HUD units. This is independent of
    // the display DPI and horizontal map pan. The source is never retained.
    bool Patch(Span<byte> dst,int width,int height,double x0,double y0,double z){
        if(z<=0||!double.IsFinite(z)||x0<0||y0<0||x0+(width-1)*z>=w-1||y0+(height-1)*z>=h-1)return false;
        for(int j=0;j<height;j++)for(int i=0;i<width;i++){
            double px=x0+i*z,py=y0+j*z;
            int ix=(int)px,iy=(int)py,p=iy*w+ix;
            double Lin(int u)=>Ink(u,0)*(ix+1-px)+Ink(u+1,0)*(px-ix);
            dst[j*width+i]=(byte)Math.Clamp((int)Math.Round(Lin(p)*(iy+1-py)+Lin(p+w)*(py-iy)),0,255);
        }
        return true;
    }
    static bool LevelVector(ReadOnlySpan<byte> patch,int start,int stride,int width,int height,Span<float> v,bool digit){
        int t=0;double sum=0,squares=0,max=0;
        for(int j=0;j<height;j+=2)for(int i=0;i<width;i+=2){
            int p=start+j*stride+i;
            float s=(patch[p]+patch[p+1]+patch[p+stride]+patch[p+stride+1])*.25f;
            sum+=s;squares+=s*s;max=Math.Max(max,s);v[t++]=s;
        }
        double mean=sum/t,magnitude=squares-sum*mean;
        if(magnitude<t*(digit?1024:36)||digit&&max<170)return false;
        double inv=1/Math.Sqrt(magnitude);
        for(int i=0;i<t;i++)v[i]=(float)((v[i]-mean)*inv);
        return true;
    }
    static double Correlate(ReadOnlySpan<float> f,ReadOnlySpan<float> bank) {
        double total=0;for(int i=0;i<f.Length;i++)total+=f[i]*bank[i];return total;
    }
    int? LevelGlyph(int sx,double z,int quality,double ay,out bool anchored,out int leader,bool vetoOnly=false) {
        anchored=false;leader=0;
        if(quality<12||levelBank.Value is not {} bank||z is <1.04 or >1.68)return null;
        double x0=sx+97*z,y0=ay+14.4*z-34*z;
        // Match the title independently before considering the digit. The
        // shield and life values can be overlaid by a live-stream watermark.
        Span<byte> patch=stackalloc byte[64*26];
        Span<float> features=stackalloc float[416];
        if(!Patch(patch,64,26,x0+108*z,y0,z)||!LevelVector(patch,0,64,64,26,features,false)
           ||Correlate(features,bank.Tag)<bank.Anchor){
            // Without the title, a separate digit reading is allowed to
            // reject an existing field. It is never allowed to supply one.
            if(!vetoOnly)return null;
        }else anchored=true;
        if(!Patch(patch,35,28,x0+68*z,y0+17*z,z))return null;
        Span<double> ranks=stackalloc double[10];ranks.Fill(-1);
        var f=features[..144];
        for(int y=0;y<=4;y++)for(int x=0;x<=11;x++){
            if(!LevelVector(patch,y*35+x,35,24,24,f,true))continue;
            for(int j=0;j<bank.Keys.Length;j++){
                double score=Correlate(f,bank.Samples.AsSpan(144*j,144));
                int key=bank.Keys[j];ranks[key]=Math.Max(ranks[key],score);
            }
        }
        int best=0;double runner=-1;
        for(int k=1;k<10;k++)if(ranks[k]>ranks[best]){runner=ranks[best];best=k;}else runner=Math.Max(runner,ranks[k]);
        if(best>0&&ranks[best]>=bank.Confidence)leader=best;
        return best>0&&ranks[best]>=bank.Confidence&&ranks[best]-runner>=bank.Lead?best:null;
    }
    // LV 10 is wider than a solo numeral. At a smaller HUD size its zero
    // can touch the old sampling boundary. Inspect both glyphs together
    // inside the medal, never extend this search to an arbitrary counter.
    // An overlaid graphic may cover the life tower that normally validates
    // the level. In that case require the two small LV strokes above a
    // cleared 1 and 0, with the dark gap and both side margins intact.
    bool TenMedal(double mid,double y,double z) {
        Span<byte> patch=stackalloc byte[32*15];
        if(!Patch(patch,32,15,mid-16*z,y-27*z,z))return false;
        int l=0,v=0,surround=0,peakL=0,peakV=0;
        for(int row=0;row<15;row++)for(int col=0;col<32;col++){
            int ink=patch[row*32+col];
            if(row>=12||col<=4||col>=28){
                if(ink>=96)surround++;
            }else if(col is >=6 and <=13){
                if(ink>=88)l++;
                peakL=Math.Max(peakL,ink);
            }else if(col is >=15 and <=25){
                if(ink>=88)v++;
                peakV=Math.Max(peakV,ink);
            }
        }
        return surround<=4&&l is >=5 and <=51&&v is >=7 and <=74&&peakL>=113&&peakV>=113;
    }
    bool ClearTen(int sx,double z,double cy,double center,bool verifyMedal) {
        int left=(int)(sx+149*z),right=(int)(sx+208*z),hits=0;
        if(left<0||right>=w||cy-14*z<0||cy+14*z>=h)return false;
        foreach(int cut in new[]{194,184,204,215,175}){
            var pair=Lines(left,right,cy,20*z,0,cut);
            if(pair.Count!=2)continue;
            var a=pair[0];var b=pair[1];
            if(a.X<=left||b.R>=right||Math.Abs(a.M-cy)>3.8*z||Math.Abs(b.M-cy)>3.8*z||
               Math.Abs(a.M-b.M)>1.75*z||Math.Abs(a.H-b.H)>3*z||
               a.H<15*z||a.H>24*z||b.H<15*z||b.H>24*z||
               a.W<4*z||a.W>10.5*z||b.W<11*z||b.W>21*z||
               b.X-a.R<1||b.X-a.R>6*z||Math.Abs((a.X+b.R)*.5-center)>3*z)continue;
            // A subtitle, clipped leading mark or filled decoration is not a 10.
            if(Digit(a,0,cut)!=1||Digit(b,0,cut)!=0)continue;
            int x=(int)b.C,y=(int)b.M;
            if(Ink(y*w+x,0)>=cut-40||Ink((y-2)*w+x,0)>=cut-40||Ink((y+2)*w+x,0)>=cut-40)continue;
            if(verifyMedal&&!TenMedal((a.X+b.R)*.5,(a.M+b.M)*.5,z))continue;
            if(++hits>=(verifyMedal?3:2))return true;
        }
        return false;
    }
    // A remaining left stem after the zero is covered can still match
    // the font of a 1. Check it against the title, not the clipped digit.
    int TitleOffset(int sx,double z,double ay) {
        if(levelBank.Value is not {} bank)return 0;
        Span<byte> patch=stackalloc byte[64*26];
        Span<float> features=stackalloc float[416];
        int offset=0;double highest=-1;
        for(int i=-6;i<=6;i++){
            if(!Patch(patch,64,26,sx+(205+i)*z,ay-19.6*z,z)||
               !LevelVector(patch,0,64,64,26,features,false))continue;
            double score=Correlate(features,bank.Tag);
            if(score>highest){highest=score;offset=i;}
        }
        return offset;
    }
    bool OffCenter(int sx,double z,double cy,double center,bool one,bool weak) {
        int bad=0;
        // A dim diagonal of a 4 may disappear before the stem at 175.
        // The extra pass can only veto suppression, never add a new numeral.
        foreach(int cut in new[]{194,175,204,170}){
            var parts=Lines((int)(sx+157*z),(int)(sx+205*z),cy,20*z,0,cut);
            if(parts.Count is 0 or >2)continue;
            var a=parts[0];var b=parts[^1];
            double width=(b.R-a.X)/z;
            if(width>20)continue;
            if(a.H<14*z||b.H<14*z){
                // Lines accepts glyphs as short as 13 units. A weak font
                // match on only the top of a glyph is not a complete read.
                if(weak)bad++;
                continue;
            }
            double dx=Math.Abs((.5*(a.X+b.R)-center)/z+(one ? .8 : 0));
            if(dx<=(one?2.1:2.9)&&(one?width<9.4:width>=10.5)){
                if(!weak)return false;
                // A fractional glyph or a bright stroke across the middle
                // is particularly unsafe when the two readers disagree.
                double ink=(a.Area+(parts.Count==1?0:b.Area))/(z*z);
                if(!one&&width>=11.6&&ink<=135&&a.H<=22.5*z&&b.H<=22.5*z)return false;
            }
            bad++;
        }
        return bad>=2||(weak&&bad>0);
    }
    void SupportLevel(Dictionary<string,string> values,int sx,double z,int best,double ay) {
        if(!allowSupplement||(disputed&Dispute.Level)!=0)return;
        const string key="指挥等级";
        values.TryGetValue(key,out string? current);
        var digit=LevelGlyph(sx,z,best,ay,out bool anchored,out int leader,current=="7");
        int dx;
        // The crest separation is quantized in the input pixels. Use
        // the command title at the same height to check the horizontal
        // registration, never a larger search for a numeral alone.
        if(!anchored&&best>=35*z&&!conflictHope&&(dx=TitleOffset(sx,z,ay))!=0){
            int origin=sx+(int)Math.Round(dx*z);
            var proposal=LevelGlyph(origin,z,best,ay,out bool matched,out int vote);
            if(matched){
                sx=origin;anchored=true;digit=proposal;leader=vote;
            }
        }
        levelTitle=anchored;
        if(digit.HasValue&&current!=null&&current!=digit.Value.ToString()){
            values.Remove(key);disputed|=Dispute.Level;return;
        }
        if(!anchored)return;
        string? choice=current??digit?.ToString();
        // Confirmed multi-stroke templates already pass the title, score
        // and margin tests. A dim stroke can disappear in binary masks.
        // Always check a 1: one stroke may be a partially hidden 10.
        if(anchored&&choice!="10"&&(digit==null||digit==1)){
            double center=sx+(183+TitleOffset(sx,z,ay))*z,cy=ay+14.4*z;
            if(choice==null){
                bool weakTower=best<35*z;
                bool corroborated=leader==0&&values.ContainsKey("源石锭")&&!conflictHope;
                if((!weakTower||corroborated)&&ClearTen(sx,z,cy,center,weakTower))values[key]="10";
                return;
            }
            if(OffCenter(sx,z,cy,center,choice=="1",choice!=leader.ToString())){
                values.Remove(key);disputed|=Dispute.Level;return;
            }
        }
        if(choice!=null)values[key]=choice;
    }
}
