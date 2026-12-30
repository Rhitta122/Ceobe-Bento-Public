namespace Tide;

// Optional map-only supplement. Never assume current HP equals its cap.
// The white reading ends before the shield area. All evidence is local.
internal sealed partial class HeaderGlyphs {
    bool LimitSlash(Part p,int cut) {
        if(p.H<9||p.W<.23*p.H||p.W>.85*p.H)return false;
        double top=0,bottom=0,least=p.R;
        int above=0,below=0,gap=0;
        for(int y=0;y<p.H;y++){
            int count=0,sum=0;
            for(int x=p.X;x<p.R;x++){
                if(Ink((p.Y+y)*w+x,0)<=cut)continue;
                count++;sum+=x;
            }
            if(count==0){if(++gap>.20*p.H)return false;continue;}
            gap=0;
            double centre=(double)sum/count;
            if(count>.55*p.H||centre-least>.15*p.H)return false;
            least=Math.Min(least,centre);
            if(y<p.H/3){top+=centre;above++;}
            if(y>=p.H-p.H/3){bottom+=centre;below++;}
        }
        return above>=2&&below>=2&&top/above-bottom/below>=.16*p.H;
    }

    // Only accept a six with a narrow rising head and an intact lower loop.
    bool LimitClearSix(Part p,int cut) {
        int bar=0,left=0,closed=0,loop=0;
        int band=p.W/3;
        if(band<2||p.H<10)return false;
        for(int y=0;y<p.H;y++){
            int l=0,r=0,mid=255,run=0;
            for(int x=0;x<p.W;x++){
                int v=Ink((p.Y+y)*w+p.X+x,0);
                if(y<p.H/4){
                    run=v>cut?run+1:0;
                    bar=Math.Max(bar,run);
                    if(x<p.W/5&&v>cut)left++;
                }
                if(x<band)l=Math.Max(l,v);
                else if(x>=p.W-band)r=Math.Max(r,v);
                else mid=Math.Min(mid,v);
            }
            if(y<p.H/2||y>=p.H*4/5)continue;
            int weaker=Math.Min(l,r);
            closed=weaker>cut&&mid<=cut&&weaker-mid>=10?closed+1:0;
            if(l<=cut&&r>cut&&r-l>=12)return false;
            loop=Math.Max(loop,closed);
        }
        return bar<=.50*p.W&&left==0&&loop>=2;
    }

    // A faint units digit can vanish before the slash and tens do. Look
    // for residual stroke contrast directly after a lone white glyph.
    bool LimitTail(Part p,int right,double size) {
        int start=p.R+Math.Max(1,(int)(.08*size));
        int stop=Math.Min(right,p.R+(int)(.95*size));
        if(p.Y<2||p.Y+p.H+1>=h||stop-start<.45*size)return true;
        int rows=0;
        for(int y=p.Y;y<p.Y+p.H;y++){
            for(int x=start;x<stop;x++){
                int background=Math.Min(Ink((p.Y-2)*w+x,0),Ink((p.Y+p.H+1)*w+x,0));
                if(Ink(y*w+x,0)<=background+8)continue;
                rows++;
                break;
            }
        }
        return rows>=.35*p.H;
    }

    string? ReadWhiteLimit(int n,int sx,double sy,double z) {
        double cy=sy+14*z,size=11*z;
        int guide=(int)(sx+(34+n*12)*z),left=(int)(guide-.60*size),right=(int)(sx+81*z);
        if(left<0||right>w||size<10||cy<size||cy+size>h)return null;
        int first=-1,last=-1,observed=0,count=0;
        string? seen=null;
        for(int cut=44;cut<=148;cut+=2){
            var parts=Lines(left,right,cy,size,0,cut);
            if(parts.Count<2)continue;
            var slash=parts[0];
            if(slash.X<=left||slash.C<guide-.25*size||slash.C>guide+.53*size||
               slash.H>1.25*size||!LimitSlash(slash,cut))continue;
            if(parts.Count>3)return null;
            observed=Math.Max(observed,parts.Count-1);
            if(parts.Count-1<n)continue;
            int value=0;
            bool valid=true;
            for(int i=1;i<parts.Count;i++){
                var a=parts[i-1];var b=parts[i];
                if(b.R>=right||b.X-a.R>.50*size||b.C-a.C<.40*size||b.C-a.C>1.10*size||
                   Math.Abs(a.Y+a.H-b.Y-b.H)>.28*size||Math.Abs(b.M-cy)>.32*size||
                   b.H<.68*size||b.H>1.20*size||b.W<.16*b.H||b.W>b.H||
                   b.Area<.15*b.H*b.W||b.Area>.90*b.H*b.W||!WhiteStroke(b,cut)||
                   Digit(b,0,cut) is not int d||(i==1&&d==0)){
                    valid=false;break;
                }
                // A broken six may look like five; a broken five like three.
                // These shapes remain unsafe for *new* readings only.
                if(d is 3 or 5||d==6&&!LimitClearSix(b,cut))return null;
                value=10*value+d;
            }
            if(!valid)continue;
            if(parts.Count==2&&LimitTail(parts[1],right,size))return null;
            string text=value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if(seen!=null&&seen!=text)return null;
            if(seen==null){seen=text;first=cut;}
            last=cut;
            count++;
        }
        return count>=3&&last-first>=4&&seen?.Length==observed?seen:null;
    }

    void SupplementLimit(Dictionary<string,string> values,int sx,double sy,double z) {
        if((disputed&Dispute.Life)!=0||!values.TryGetValue("目标生命值",out var hp)||
           hp.Length is <1 or >2||!int.TryParse(hp,out int current)||current<=0)return;
        var limit=ReadWhiteLimit(hp.Length,sx,sy,z);
        if(limit!=null&&int.Parse(limit)>=current)values["目标生命值"]=hp+"/"+limit;
    }
}
