namespace Tide;
internal sealed partial class HeaderGlyphs {
    // If a long subtitle or streamer label crosses the bottom edge of the
    // wallet, the tens can disappear while an isolated unit still looks good.
    // Check the normally empty leading space AND continuation below the bar.
    void CheckClutter(Dictionary<string,string> values,double ax,double ay,double z) {
        if(!reviewBlack||!values.TryGetValue("源石锭",out string? s)||s.Length>2)return;
        Span<byte> pixels=stackalloc byte[90*28];
        if(!Patch(pixels,90,28,ax+53*z,ay,z))return;
        int stray=0,under=0;
        for(int j=0;j<19;j++)for(int i=6;i<(s.Length==1?58:37);i++)
            if(pixels[90*j+i]>145)stray++;
        for(int j=21;j<28;j++)for(int i=8;i<86;i++)
            if(pixels[90*j+i]>145)under++;
        if(stray<12||under<55)return;
        disputed|=Dispute.Ingot;
        values.Remove("源石锭");
    }
    // Compression may leave only the right stem of a 4 at high thresholds.
    // A repeated 1 from the same pixels is not independent evidence.
    static int StemDisagreement(string seen,string other){
        if(seen.Length!=other.Length)return -1;
        int pos=-1;
        for(int k=0;k<seen.Length;k++){
            if(seen[k]==other[k])continue;
            if(pos!=-1||seen[k]!='1'||other[k]!='4')return -1;
            pos=k;
        }
        return pos;
    }
    // For a very narrow valley neighboring digits can merge at the next cut.
    // Retain the split measured at the first complete reading and retest each
    // side separately. A new reading must explain every original digit.
    bool StableSplit(List<Part> glyphs,string value,int at,double height){
        if(glyphs.Count<2)return false;
        for(int i=1;i<glyphs.Count;i++){
            int gap=glyphs[i].X-glyphs[i-1].R;
            if(gap<1||gap>.23*height)return false;
        }
        foreach(int offset in new[]{-9,-5,0,3}){
            for(int i=0;i<glyphs.Count;i++){
                if(Digit(glyphs[i],0,at+offset)!=value[i]-'0')return false;
            }
        }
        return true;
    }
    bool HasBar(Part p,int threshold,double height) {
        if(p.W<.56*height||p.W>.89*height||p.H<.83*height||p.H>1.16*height)return false;
        int widest=0,lastBar=-1;
        for(int j=0;j<p.H;j++){
            if(j*10<p.H*5||j*10>p.H*8)continue;
            int run=0;
            for(int i=0;i<p.W;i++){
                run=Ink((p.Y+j)*w+p.X+i,0)>threshold-15?run+1:0;
                widest=Math.Max(widest,run);
                if(run>=.78*p.W)lastBar=j;
            }
        }
        if(widest<.78*p.W)return false;
        // Require bright lower-right stem and a dark lower-left corner.
        int left=0,right=0;
        for(int j=Math.Max(lastBar+1,p.H*4/5);j<p.H;j++)for(int i=0;i<p.W;i++){
            if(Ink((p.Y+j)*w+p.X+i,0)<=threshold-12)continue;
            if(i*2<p.W)left++;else right++;
        }
        return right>=.40*p.H&&left*3<right;
    }
    string? ReviewStem(string? seen,int cut,double x1,double x2,double cy,double size,Func<int,string?> attempt) {
        if(seen==null||!seen.Contains('1'))return seen;
        int votes=0,min=int.MaxValue,max=0;
        bool undecided=false,split=false;
        string? broad=null;
        for(int t=cut-3;t>=cut-43;t-=2){
            string? s=attempt(t);
            if(s==null||s==seen)continue;
            int index=StemDisagreement(seen,s);
            if(index<0){undecided=true;continue;}
            var a=Lines((int)x1,(int)x2,cy,size,0,t);
            if(a.Count!=s.Length)continue;
            if(broad!=null&&broad!=s)undecided=true;
            broad=s;
            if(!HasBar(a[index],t,size))continue;
            if(StableSplit(a,s,t,size))split=true;
            votes++;min=Math.Min(min,t);max=Math.Max(max,t);
        }
        if(broad==null)return seen;
        if(allowSupplement&&!undecided&&(votes>=3&&max-min>=4||votes>=2&&split))return broad;
        disputed|=cut==154?Dispute.Ingot:Dispute.Level;
        return null;
    }
}
