namespace Tide;

// Enabled by ReadForScene only. These tests veto a reading. They never
// reconstruct a number or use a different frame as evidence.
internal sealed partial class HeaderGlyphs {
    bool reviewVitals;

    // In the blue HP font a six starts with one rising diagonal. Two blue
    // shoulders separated by a dark centre in the upper third contradict
    // that shape, even when thresholding has broken the top loop of an eight.
    bool SplitBlueTop(Part glyph,int cut) {
        if(glyph.H<10||glyph.W<8||glyph.W<.45*glyph.H)return false;
        int consecutive=0;
        for(int y=0;y<glyph.H*3/10;y++){
            int left=0,mid=255,right=0;
            int pos=(glyph.Y+y)*w+glyph.X;
            for(int x=0;x<glyph.W;x++){
                int ink=Ink(pos+x,2);
                if(x<glyph.W*4/10)left=Math.Max(left,ink);
                else if(x<glyph.W*7/10)mid=Math.Min(mid,ink);
                else right=Math.Max(right,ink);
            }
            int shoulder=Math.Min(left,right);
            consecutive=shoulder>cut&&shoulder-mid>=18?consecutive+1:0;
            if(consecutive>=2)return true;
        }
        return false;
    }

    // A bright-only pass may miss the left edge of an eight. Require the
    // same right edge, a substantial left extension and two separate wider
    // readings with a split top before vetoing a three.
    bool LostBlueEdge(Part bright,int index,int count,int sx,double cy,double z) {
        foreach(int cut in new[]{84,78}){
            var line=Lines((int)(sx+23*z),(int)(sx+68*z),cy,17*z,2,cut);
            if(line.Count!=count)return false;
            var dim=line[index];
            if(bright.X-dim.X<.14*dim.H||Math.Abs(dim.R-bright.R)>.15*dim.H||
               Math.Abs(dim.M-bright.M)>.15*dim.H||!SplitBlueTop(dim,cut)||Digit(dim,2,cut)!=8)
                return false;
        }
        return true;
    }

    bool LifeStrokeConflict(string value,int sx,double cy,double z) {
        int n=value.IndexOf('/');
        if(n<0)n=value.Length;
        if(value.AsSpan(0,n).IndexOfAny('6','3')<0)return false;
        foreach(int cut in new[]{103,93,113,124,84,78}){
            var letters=Lines((int)(sx+(cut==78?20:23)*z),(int)(sx+(cut==78?67:68)*z),cy,17*z,2,cut);
            if(letters.Count!=n)continue;
            for(int i=0;i<n;i++){
                if(value[i]=='6'&&SplitBlueTop(letters[i],cut)&&Digit(letters[i],2,cut)==6)
                    return true;
                if(value[i]=='3'&&cut>=93&&Digit(letters[i],2,cut)==3&&LostBlueEdge(letters[i],i,n,sx,cy,z))
                    return true;
            }
        }
        return false;
    }

    // A slash can resemble a narrow digit when thresholded, even at
    // two cuts. Require both a real horizontal stroke and a rightward
    // turn as we follow the ink down. An isolated diagonal cannot vote.
    bool LimitDigitStrokes(Part g,int cut) {
        bool shelf=false,turn=false;
        double least=g.R;
        for(int y=g.Y;y<g.Y+g.H;y++){
            int run=0,longest=0,total=0,count=0;
            for(int x=g.X;x<g.R;x++){
                if(Ink(y*w+x,0)<=cut){run=0;continue;}
                longest=Math.Max(longest,++run);
                total+=x;
                count++;
            }
            if(longest>=.75*g.W&&longest>=.40*g.H)shelf=true;
            if(count<2)continue;
            double centre=total/(double)count;
            if(centre-least>=.15*g.W)turn=true;
            least=Math.Min(least,centre);
        }
        return shelf&&turn;
    }

    // The small white cap may lose a genuine tens digit where Number
    // suppresses a slash. Require the same interior digit twice.
    bool LimitStrokeConflict(string value,int sx,double sy,double z) {
        int n=value.IndexOf('/');
        if(n<0||value.Length!=n+2)return false;
        double left=sx+(34+n*12)*z,size=11*z,cy=sy+14*z;
        if(size>=18.5)return false;
        int prior=-1;
        foreach(int cut in new[]{95,85,105,116,76}){
            var line=Lines((int)left,(int)(sx+81*z),cy,size,0,cut);
            if(line.Count!=2)continue;
            Part a=line[0],b=line[1];
            if(a.X<=(int)left||a.X-left>=.26*size||a.H<.68*size||a.W>=.7*size||
               Math.Abs(a.M-b.M)>.18*size||b.X-a.R>.5*size||!WhiteStroke(a,cut)||
               !LimitDigitStrokes(a,cut)||Digit(b,0,cut)!=value[n+1]-'0'||
               Digit(a,0,cut) is not int first||first==0)continue;
            if(first==prior)return true;
            prior=first;
        }
        return false;
    }

    // A projection can join the upper and lower ends of the shield outline.
    // Reject a gap spanning more than one fifth of the glyph height.
    bool WhiteStroke(Part glyph,int cut) {
        int gap=0;
        for(int y=glyph.Y;y<glyph.Y+glyph.H;y++){
            int x=glyph.X;
            while(x<glyph.R&&Ink(y*w+x,0)<=cut)x++;
            gap=x==glyph.R?gap+1:0;
            if(gap*5>glyph.H)return false;
        }
        return true;
    }

    // A narrow tens stroke or a dim units digit can disappear. Require two
    // internal components of digit height and pitch on a common baseline.
    // Ignore the shield outline and level circle clipped at the box edges.
    bool ShieldPairConflict(int seen,int left,int right,double cy,double size) {
        bool Plausible(Part g)=>g.X>left&&g.R<right&&g.H<=1.25*size&&
            Math.Abs(g.M-cy)<=.24*size&&g.W>=.15*g.H&&g.W<=g.H&&
            g.Area>=.16*g.W*g.H&&g.Area<=.90*g.W*g.H;
        // At weak thresholds the visible digit may fill in. Anchor it first
        // at the same thresholds as Number, then check the neighbour.
        double anchor=double.NaN;
        foreach(int cut in new[]{103,93,113,124,84}){
            var single=Lines(left,right,cy,size,0,cut);
            if(single.Count!=1||Digit(single[0],0,cut)!=seen)continue;
            anchor=single[0].C;
            break;
        }
        List<Part>? prior=null;
        for(int cut=112;cut>=40;cut-=2){
            var line=Lines(left,right,cy,size,0,cut);
            if(line.Count>2&&line[0].X==left)line.RemoveAt(0);
            if(line.Count>2&&line[^1].R==right)line.RemoveAt(line.Count-1);
            if(line.Count!=2)continue;
            Part a=line[0],b=line[1];
            if(!Plausible(a)||!Plausible(b)||b.X-a.R>.50*size||
               b.C-a.C<.44*size||b.C-a.C>1.04*size||
               Math.Abs(a.Y+a.H-b.Y-b.H)>.24*size)continue;
            if(!(Math.Abs(a.C-anchor)<.15*size||Math.Abs(b.C-anchor)<.15*size)&&
               Digit(a,0,cut)!=seen&&Digit(b,0,cut)!=seen)continue;
            // Require the lower cut to bridge any breaks in both strokes.
            if(prior!=null&&Math.Abs(prior[0].C-a.C)<.15*size&&Math.Abs(prior[1].C-b.C)<.15*size&&
               WhiteStroke(a,cut)&&WhiteStroke(b,cut))
                return true;
            prior=line;
        }
        return false;
    }

    // A dim narrow leading 1 can fall below the height threshold while
    // the second digit still passes. A single bright component on its own
    // never proves that HP exceeds nine. Require a separate blue numeral,
    // the correct pitch, a left shoulder and a repeated reading of the unit.
    (bool conflict,bool pair) BlueTens(int unit,int sx,double cy,double z) {
        int left=(int)(sx+20*z),right=(int)(sx+68*z);
        double size=17*z;
        if(unit==0){
            // The loop of a zero can touch a weak preceding stroke at
            // lower thresholds. Check the isolated pair against the merged
            // silhouette. A conflict can only withhold zero, never make ten.
            foreach(int cut in new[]{97,95,93,91,89}){
                var pair=Lines(left,right,cy,size,2,cut);
                if(pair.Count!=2)continue;
                Part p=pair[0],q=pair[1];
                if(p.X<=left||q.R>=right||(p.C-sx)/z is <29 or >37||
                   (q.C-sx)/z is <41 or >51||p.W<.21*p.H||p.W>.57*p.H||
                   q.W<.7*q.H||q.W>1.12*q.H||q.X-p.R>.23*size||
                   Math.Abs(p.M-cy)>.24*size||Math.Abs(q.M-cy)>.22*size||
                   Math.Abs(p.M-q.M)>.13*size||p.H>q.H||q.H>size*1.15)continue;
                var joined=Lines(left,right,cy,size,2,cut-9);
                if(joined.Count==1&&joined[0].W>=1.22*size&&
                   Math.Abs(joined[0].X-p.X)<=.15*size&&Math.Abs(joined[0].R-q.R)<=.15*size)
                    return(true,false);
            }
        }
        int same=0,stem=0,low=0,high=0,fringe=0;
        double a0=0,b0=0;
        foreach(int cut in new[]{99,93,88,84,78,72,68,64,60,54}){
            var parts=Lines(left,right,cy,size,2,cut);
            if(parts.Count!=2)continue;
            Part a=parts[0], b=parts[1];
            if(a.X<=left||b.R>=right||a.H>size*1.18||b.H>size*1.20||
               Math.Abs(a.M-cy)>.24*size||Math.Abs(b.M-cy)>.24*size||
               (a.C-sx)/z is <28 or >38||(b.C-sx)/z is <40 or >51||
               (b.C-a.C)/z is <9.1 or >15.8||b.X-a.R>.48*size||
               Math.Abs(a.Y+a.H-b.Y-b.H)>.28*size||a.W<.20*a.H||a.W>.62*a.H||
               Digit(b,2,cut)!=unit||Digit(a,2,cut)!=1)continue;
            // The edge of a preceding stroke may move by one logical unit on
            // resampling. It can veto a single-digit read, never supply a digit.
            if((a.C-sx)/z>37){fringe++;continue;}
            if(same==0){a0=a.C;b0=b.C;}
            if(Math.Abs(a0-a.C)>.1*size||Math.Abs(b0-b.C)>.1*size)continue;
            same++;
            if(cut>=78)high++;else low++;
            int top=a.R,bottom=a.R,rows=0;
            for(int y=a.Y;y<a.Y+a.H;y++){
                int p=a.X;
                while(p<a.R&&Ink(y*w+p,2)<=cut)p++;
                if(p>=a.R)continue;
                rows++;
                if(y-a.Y<a.H*.4)top=Math.Min(top,p);
                if(y-a.Y>a.H*.52)bottom=Math.Min(bottom,p);
            }
            if(rows==a.H&&bottom-top>=Math.Max(2,.16*a.W))stem++;
        }
        return (same>=2||fringe>=3,same>=4&&high>=1&&low>=2&&stem>=2);
    }

    void ReviewVitals(Dictionary<string,string> values,int sx,double sy,double z) {
        double cy=sy+10*z;
        if(Catalog.Sui&&values.TryGetValue("目标生命值",out var shown)&&
           (shown.Length==1||shown.IndexOf('/')==1)&&(shown[0] is >= '0' and <= '9')){
            var check=BlueTens(shown[0]-'0',sx,cy,z);
            if(check.conflict){
                // Do not reuse a denominator cropped for a single digit.
                // Extra evidence may only complete a confirmed Sui board.
                if(check.pair&&reviewLimit&&shown.Length==1)values["目标生命值"]="1"+shown;
                else{values.Remove("目标生命值");disputed|=Dispute.Life;}
            }
        }
        if(values.TryGetValue("目标生命值",out var hp)&&LifeStrokeConflict(hp,sx,cy,z)){
            values.Remove("目标生命值");
            disputed|=Dispute.Life;
        }else if(hp!=null&&LimitStrokeConflict(hp,sx,sy,z)){
            values["目标生命值"]=hp[..hp.IndexOf('/')];
        }
        if(values.TryGetValue("护盾",out var shield)&&shield.Length==1&&
           ShieldPairConflict(shield[0]-'0',(int)(sx+114*z),(int)(sx+150*z),cy,15*z)){
            values.Remove("护盾");
            disputed|=Dispute.Shield;
        }
    }
}

