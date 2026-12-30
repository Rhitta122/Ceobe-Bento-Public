using Bento.Kitchen;
namespace Tide;

// The open drawer uses width units. Confirm its L-shaped rim and the down
// arrow before relying on the three columns, even on offset video captures.
internal static class SarkazShelf {
    sealed record Cell(int C,int Y,Box Label);
    // Several manuals have nearly identical icons. The title must agree with
    // the profession and a distinguishing phrase in this card's own effects.
    // A name change alone, a neighbouring card, or a conflicting line is unsafe.
    static readonly string[] Families={"钝爪","折戟","铁卫","残弩","断杖","支柱","医者","锈刃"};
    static readonly string[] Roles={"先锋","近卫","重装","狙击","术师","辅助","医疗","特种"};
    internal static bool BookMatches(Item item,Box title,Box[] words,double pitch){
        static int Family(string s)=>s.Length>=4&&s[2] is '-' or '·'?Array.IndexOf(Families,s[..2]):-1;
        int family=Family(item.name);
        if(family<0)return true;
        if(!double.IsFinite(pitch)||pitch<=0||string.IsNullOrEmpty(item.desc))return false;
        double y=title.y+.5*title.h;
        var lines=words.Where(t=>t.x>=title.x-.09*pitch&&t.x+t.w<=title.x+2.10*pitch&&
            t.h>=.095*pitch&&t.h<.195*pitch&&t.y+.5*t.h-y>.142*pitch&&t.y+.5*t.h-y<.60*pitch).ToArray();
        string role=Roles[family];
        bool Aligned(Box b){
            double dy=b.y+.5*b.h-y;
            if(dy>=.485*pitch)return false;
            if(b.x<=title.x+.15*pitch)return true;
            // A pointer can split off the opening glyph of a printed line.
            // Require both pieces in-place and a matching literal prefix.
            // Never build a discriminating substring across the gap.
            if(b.x>title.x+.33*pitch||dy>=.34*pitch||b.text.Length<6||
               !b.text.Contains(role)||item.desc.Length<8)return false;
            var left=lines.Where(t=>t!=b&&t.x<b.x&&Math.Abs((t.y+.5*t.h)-(b.y+.5*b.h))<=.035*pitch).ToArray();
            if(left.Length!=1)return false;
            var a=left[0];
            double gap=(b.x-a.x-a.w)/pitch;
            if(a.text.Length!=1||a.w<.09*pitch||a.w>.18*pitch||
               Math.Abs(a.x-title.x)>.055*pitch||gap<.035||gap>.192||
               item.desc[0]!=a.text[0])return false;
            return item.desc.AsSpan(2).StartsWith(b.text.AsSpan(0,6),StringComparison.Ordinal);
        }
        if(!lines.Any(t=>Aligned(t)&&t.text.Contains(role)&&t.y+.5*t.h-y<.34*pitch)||
           lines.Any(t=>Roles.Any(r=>r!=role&&t.text.Contains(r))))return false;
        IEnumerable<string> Parts(string s){
            // A profession token must never join two generic fragments.
            foreach(string span in s.Split(role,StringSplitOptions.RemoveEmptyEntries)){
                for(int j=0;j+4<=span.Length;j++){
                    string part=span.Substring(j,4);
                    if(part.All(c=>c is >= '一' and <= '龥'))yield return part;
                }
            }
        }
        var peers=Catalog.Items.Where(i=>i.type=="收藏品"&&Family(i.name)==family&&!string.IsNullOrEmpty(i.desc))
            .GroupBy(i=>i.id).Select(g=>g.First()).ToArray();
        if(peers.Length<2||!peers.Any(i=>i.id==item.id))return false;
        var local=lines.Where(Aligned).SelectMany(t=>Parts(t.text)).ToHashSet(StringComparer.Ordinal);
        if(local.Count==0)return false;
        var evidence=lines.SelectMany(t=>Parts(t.text)).ToHashSet(StringComparer.Ordinal);
        var votes=peers.SelectMany(i=>Parts(i.desc).Distinct().Select(p=>(p,i.id)))
            .Where(v=>evidence.Contains(v.p)).GroupBy(v=>v.p).Where(g=>g.Count()==1)
            .Select(g=>g.First()).ToArray();
        return votes.Any(v=>local.Contains(v.p))&&votes.All(v=>v.id==item.id);
    }
    // A complete title may contain a single Han substitution. Never infer a
    // clipped name, tier or short label. Its local icon must match strictly.
    static Item? ConfirmFull(Box p,double pitch){
        var key=Bento.Strategy.RelicNames.Fold(p.text);
        if(key.Length is <4 or >12||key.Any(c=>c<'\u4e00'||c>'\u9fff')||
           p.w/key.Length<.128*pitch||p.w/key.Length>.18*pitch)return null;
        Item? result=null;
        foreach(var item in Catalog.Items){
            if(item.type!="收藏品"||item.name.Length<4)continue;
            var name=Bento.Strategy.RelicNames.Fold(item.name);
            if(name.Length!=key.Length||name.Any(c=>c<'\u4e00'||c>'\u9fff'))continue;
            int different=0;
            for(int i=0;i<key.Length&&different<=1;i++)if(name[i]!=key[i])different++;
            if(different>1)continue;
            if(different==0||result!=null||GradeMap.Shared(GradeMap.Root(item.id)))return null;
            result=item;
        }
        return result!=null&&RelicBridge.Match(result.id,result.name)!=null?result:null;
    }
    static Item? ResolveTypography(Box title,double pitch){
        string key=Bento.Strategy.RelicNames.Fold(title.text);
        if(key.Length is <5 or >16||title.w<key.Length*.092*pitch||title.w>key.Length*.186*pitch)return null;
        static bool Latin(char c)=>c is >='A' and <='Z';
        static bool Han(char c)=>c is >='\u4e00' and <='\u9fff';
        Item? found=null;
        foreach(var item in Catalog.Items){
            if(item.type!="收藏品")continue;
            var name=Bento.Strategy.RelicNames.Fold(item.name);
            if(name.Length!=key.Length)continue;
            int at=-1;
            for(int i=0;i<key.Length;i++)if(name[i]!=key[i]){
                if(at>=0){at=-1;break;}
                at=i;
            }
            if(at<=0||at>=key.Length-1)continue;
            // A punctuation substitution between complete Han runs or one
            // shape error inside a Latin word. No prefix, tier or digit guessing.
            bool dot=name[at]=='·'&&key[at] is '，' or '．' or '。' or ',' or '.'&&
                Han(name[at-1])&&Han(name[at+1])&&name.Count(Han)>=4;
            bool word=Latin(name[at])&&Latin(name[at-1])&&Latin(name[at+1])&&
                (key[at] is '（' or '(' or '〔' or '［' or '[')&&name.Count(Latin)>=5&&name.Count(Han)>=2;
            if(!dot&&!word)continue;
            if(found!=null||GradeMap.Shared(GradeMap.Root(item.id)))return null;
            found=item;
        }
        return found!=null&&RelicBridge.Match(found.id,found.name)!=null?found:null;
    }
    // The status strip has many lookalikes in a recording. Suppress an
    // earlier identity only with the complete same-cell text, badge AND art.
    static bool ExplicitUse(int x,int y,Box[] words,double p,byte[] buf,int w,int h){
        int D(double a)=>(int)Math.Round(a*p);
        int l=x+D(1.56),r=x+D(2.04),t=y-D(.068),b=y+D(.068);
        if(l<0||r>w||t<0||b>h||r-l<9||b-t<4)return false;
        if(!words.Any(a=>a.text.Replace(" ","")=="已使用"&&a.x>=l-.04*p&&a.x+a.w<=r+.04*p&&
              a.w>=p*.26&&a.h>=p*.072&&a.h<=p*.18&&Math.Abs(a.y+a.h*.5-y)<p*.048))return false;
        for(int j=0;j<3;j++){
            int left=l+(r-l)*j/3,right=l+(r-l)*(j+1)/3;
            int red=0,letters=0;
            for(int yy=t;yy<b;yy++)for(int xx=left;xx<right;xx++){
                int i=4*(w*yy+xx),bb=buf[i],g=buf[i+1],rr=buf[i+2];
                if(rr>=40&&rr-g>=18&&rr-bb>=10)red++;
                if(Math.Min(rr,Math.Min(bb,g))>=138)letters++;
            }
            int area=(right-left)*(b-t);
            if(red<area*.65||letters<area*.04)return false;
        }
        return true;
    }
    internal static bool TryRead(BitmapSource image,Box[] words,out HeldSheet? result)=>
        Inspect(image,words,out result,out _);
    internal static bool Inspect(BitmapSource image,Box[] words,out HeldSheet? result,out Func<Task<HeldSheet?>>? retry,HashSet<string>? coveredTitles=null){
        result=null;retry=null;
        bool crossChecked=false;
        int w=image.PixelWidth,h=image.PixelHeight;
        double ratio=w/(double)h;
        bool wide=ratio is >=2.14 and <=2.30;
        if(!Catalog.Sarkaz||w<800||h<430||(!wide&&(ratio is <1.53 or >1.87))||words.Length<14)return false;
        // On wide letter-free captures the drawer rim and the item stack have distinct anchors.
        int unit=wide?(int)Math.Round(h*16d/9):w;
        // Presence is tested on the active UI. Price and refresh text in
        // an item's description must not be mistaken for purchase buttons.
        bool names=words.Where(b=>b.text.Length>=2&&b.h>.009*unit&&b.h<.025*unit&&b.y<.875*h)
           .Select(b=>b.text).Distinct().Where(s=>Catalog.Items.Any(i=>i.type=="收藏品"&&i.name==s)).Skip(2).Any();
        bool collapse=words.Any(b=>b.text=="收起"&&b.y>=h-.09*unit&&b.x>0&&b.x<.22*unit);
        if(!names&&!collapse)return false;
        int P(double units)=>(int)Math.Round(unit*units);
        if(image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Bgr32&&image.Format!=PixelFormats.Pbgra32)
            image=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        int xMax=P(.21),yMin=h-P(.09);
        var corner=new byte[xMax*(h-yMin)*4];
        image.CopyPixels(new Int32Rect(0,yMin,xMax,h-yMin),corner,xMax*4,0);
        int threshold=165;
        bool White(int x,int y){
            if(x<0||x>=xMax||y<yMin||y>=h)return false;
            int p=((y-yMin)*xMax+x)*4;
            return Math.Min(corner![p],Math.Min(corner[p+1],corner[p+2]))>=threshold;
        }
        bool Near(int x,int y){
            int b=Math.Max(1,P(.0015));
            for(int a=-b;a<=b;a++)for(int q=-b;q<=b;q++)if(White(x+a,y+q))return true;
            return false;
        }
        // A game pointer over the down arrow can fill the upper right
        // notch. Keep all five strokes, the opposite notch and the rim.
        bool Pointer(int cx,int top){
            if(!words.Any(a=>a.text=="收起"&&Math.Abs(a.x+.5*a.w-cx)<.005*w&&
               Math.Abs(a.y+.5*a.h-top-.040*w)<.004*w&&a.w>.024*w&&a.w<.040*w))return false;
            int n=0,left=w,right=0,high=h,low=0;
            for(int y=top+P(.006);y<=top+P(.027);y++)
            for(int x=cx+P(.002);x<=cx+P(.017);x++){
                int q=((y-yMin)*xMax+x)*4,b=corner![q],g=corner[q+1],r=corner[q+2];
                if(b>=165&&b-r>=80&&g-r>=45&&b-g>=20){
                    n++;left=Math.Min(left,x);right=Math.Max(right,x);
                    high=Math.Min(high,y);low=Math.Max(low,y);
                }
            }
            return n>=.000006*w*w&&n<=.000025*w*w&&
                right-left<=P(.006)&&low-high<=P(.006);
        }
        (int x,int y) Corner(double scale,bool hover=false){
            int D(double fraction)=>(int)Math.Round(unit*scale*fraction);
            for(int x=P(.044);x<P(.139);x++){
                int run=0;
                for(int y=yMin;y<h;y++){
                    run=White(x,y)?run+1:0;
                    if(run<D(.039))continue;
                    int top=y-run+1;
                    if(top<h-D(.07)||top>h-D(.04)||!Near(x+D(.015),top)||!Near(x+D(.022),top))continue;
                    int cx=x+D(.0355);
                    if(Near(cx,top+D(.011))&&Near(cx,top+D(.02))&&Near(cx,top+D(.025))&&
                       Near(cx-D(.007),top+D(.019))&&Near(cx+D(.007),top+D(.019))&&
                       !Near(cx-D(.007),top+D(.011))&&
                       (!Near(cx+D(.007),top+D(.011))||hover&&Pointer(cx,top)))return (x,top);
                }
            }
            return (-1,0);
        }
        // The size of the collapse control can vary independently of the inventory cells.
        var edge=Corner(1);
        if(edge.x<0)edge=Corner(.9);
        if(edge.x<0)edge=Corner(.8);
        bool tabs=edge.x<0&&names&&!wide&&coveredTitles==null&&Math.Abs(ratio-16d/9)<.025&&
            words.Any(a=>a.text=="干员"&&a.x>.70*w&&a.x<.77*w&&a.y>h-.036*w)&&
            words.Any(a=>a.text=="编队"&&a.x>.82*w&&a.x<.89*w&&a.y>h-.036*w);
        bool pointer=false;
        if(tabs&&collapse){
            edge=Corner(1,true);
            pointer=edge.x>=0;
        }
        // A fading detail may lose only the button text. A dim control
        // without it can pause loose names only with the closing X.
        bool faded=tabs&&!collapse&&!words.Any(a=>a.y>h-.12*w&&a.h>=.036*w&&a.w>.10*w);
        bool dimmed=edge.x<0;
        if(dimmed&&(collapse||faded)){
            // Dim outlines can only establish a pause. Never accept an item at this threshold.
            threshold=45;
            edge=Corner(1);
            if(edge.x<0)edge=Corner(.9);
            if(edge.x<0)edge=Corner(.8);
        }
        // Only a large caption crossing the collapse control can replace its
        // missing rim. Never change a headed panel or an intact drawer.
        bool caption=edge.x<0;
        if(caption){
            if(!names||collapse||coveredTitles!=null||Math.Abs(ratio-16d/9)>.04)return false;
            var text=words.Where(a=>a.y>h-.12*w&&a.y+a.h<=h+1&&a.h>=.036*w&&a.h<.082*w&&
                a.w>.10*w&&a.text.Length>=2).ToArray();
            if(!text.Any(a=>a.x<.12*w&&a.x+a.w>.17*w&&a.y+a.h>h-.026*w))return false;
            int ink=0,area=0;
            for(int y=h-P(.05);y<h-P(.018);y++)for(int x=P(.11);x<P(.16);x++){
                if(White(x,y))ink++;
                area++;
            }
            if(ink<.20*area)return false;
            // No row cut through by subtitles can contribute an identity.
            edge.y=Math.Min(h-P(.058),(int)text.Min(a=>a.y));
        }
        if(wide&&Math.Abs(edge.x-.186*h)>.007*h)return false;
        double pitch=unit*.0985,scaleX=1;
        int Lane(int c)=>wide?(int)Math.Round(.5*w+h*(-.102+(c-1)*.542)):edge.x+P((.0327+c*.30435)*scaleX);
        var buf=new byte[4*w*h];image.CopyPixels(buf,w*4,0);
        // A closing detail can still leave all three rows readable. Its
        // four diagonal strokes survive longer than the item dialog text.
        bool Closing(){
            int Intensity(int x,int y)=>buf[4*(y*w+x)+1];
            int d=Math.Max(4,(int)Math.Round(.036*pitch));
            int step=Math.Max(1,(int)Math.Round(pitch*.011));
            int dx=(int)Math.Round(.071*pitch);
            int dy=(int)Math.Round(.087*pitch);
            for(int oy=-dy;oy<=dy;oy+=step)
            for(int ox=-dx;ox<=dx;ox+=step){
                int cx=w/2+ox,cy=h/2+(int)Math.Round(1.17*pitch)+oy;
                if(cy+7*d>=h||cy-7*d<0||cx-7*d<0||cx+7*d>=w)continue;
                int arms=0,consistent=0;
                int reference=Intensity(cx,cy);
                for(int rx=-1;rx<=1;rx+=2)
                for(int ry=-1;ry<=1;ry+=2){
                    int good=0;
                    for(int i=0;i<9;i++){
                        int l=(int)Math.Round((.049+.009*i)*pitch);
                        int px=cx+rx*l,py=cy+ry*l;
                        int center=Intensity(px,py);
                        int surround=Math.Max(Intensity(px+d*rx,py-d*ry),Intensity(px-d*rx,py+d*ry));
                        if(center-surround>=7)good++;
                        if(Math.Abs(center-reference)<=Math.Max(10,reference/5))consistent++;
                    }
                    if(good>=5)arms++;
                }
                // Four stray text strokes have different brightness and widths.
                if(arms==4&&consistent>=23)return true;
            }
            return false;
        }
        if(!caption&&(dimmed||!names))return (collapse||faded)&&Closing();
        bool Title(Box p,bool faint=false){
            int brightness=faint?38:110,chroma=faint?16:42;
            int on=0,n=0,dim=0;int step=Math.Max(1,w/1280);
            for(int y=(int)p.y;y<h&&y<p.y+p.h;y+=step)for(int x=(int)p.x;x<w&&x<p.x+p.w;x+=step){
                int i=4*(w*y+x);int b=buf[i],g=buf[i+1],r=buf[i+2];
                if(Math.Min(b,g)>brightness&&Math.Min(b,g)-r>chroma&&Math.Abs(b-g)<64)on++;
                if(Math.Max(b,Math.Max(g,r))<120)dim++;
                n++;
            }
            return n>0&&on>=n*(faint ? .040 : .075)&&dim>=n*.28;
        }
        if(caption){
            // Two independent, consecutive three-column rows with the same
            // pitch in both axes. Dim lettering can only pause loose goods.
            static double Mid(Box b)=>b.y+.5*b.h;
            var labels=words.Where(b=>b.x>.115*w&&b.x+b.w<=w&&b.w>=.028*w&&b.w<=.205*w&&
                b.y>=0&&b.y+b.h<edge.y&&b.h>=.011*w&&b.h<.019*w&&
                b.text.Length is >=2 and <=18&&Title(b,true)).ToArray();
            if(labels.Length is <6 or >24)return false;
            var lines=(from a in labels where a.x<.15*w
                       from c in labels where Math.Abs(Mid(c)-Mid(a))<.005*w
                       let dx=(c.x-a.x)/2 where dx>.294*w&&dx<.325*w
                       from b in labels where Math.Abs(b.x-a.x-dx)<.005*w&&Math.Abs(Mid(b)-Mid(a))<.005*w
                       where new[]{a,b,c}.Count(t=>words.Any(u=>u.text.Length>=4&&Math.Abs(u.x-t.x)<.012*w&&
                           Mid(u)-Mid(t)>.015*w&&Mid(u)-Mid(t)<.031*w))>=2
                       select new {a.x,y=Mid(a),dx,lit=Title(a)&&Title(b)&&Title(c)}).Take(7).ToArray();
            if(lines.Length>6)return true;
            var pairs=(from a in lines from b in lines
                       let gap=(b.y-a.y)/(a.dx*(.0985/.30435))
                       where Math.Abs(a.x-b.x)<.004*w&&Math.Abs(a.dx-b.dx)<.004*w&&
                           gap>.94&&Math.Abs(gap-Math.Round(gap))<.045
                       select new {a.x,a.dx,adjacent=gap<1.5,lit=a.lit&&b.lit}).ToArray();
            if(pairs.Length==0)return false;
            // A missing row can establish a pause, never an alternate anchor.
            if(!pairs.Any(p=>p.adjacent)||pairs.Any(p=>!p.lit))return true;
            scaleX=pairs[0].dx/(.30435*w);
            pitch*=scaleX;
            edge.x=(int)Math.Round(pairs[0].x)-P(.0327*scaleX);
        }
        // A near-name cannot use a thin outline on its own. Require the
        // complete first description line in this cell, away from both rims.
        bool Described(Item item,Box title,int x,int y){
            if(item.desc is not {Length:>=10} desc||x<pitch||x+2.2*pitch>w||
               y<.85*pitch||y+.80*pitch>edge.y-P(.005)||Math.Abs(title.x-x)>.07*pitch||
               title.x+title.w>x+1.45*pitch||title.text!=Bento.Strategy.RelicNames.Fold(title.text))return false;
            // A stale word box must not make an erased character or a
            // missing suffix look like a complete title.
            double glyph=title.w/title.text.Length;
            for(int k=0;k<title.text.Length;k++)
                if(!Title(title with{x=title.x+k*glyph,w=glyph}))return false;
            if(Title(title with{x=title.x+title.w,w=glyph}))return false;
            bool Printed(Box a){
                if(a.w<=0||a.y<0||a.y+a.h>h||a.h<.10*pitch||a.h>.18*pitch||
                   a.x<x-.07*pitch||a.x+a.w>x+2.03*pitch)return false;
                int ink=0,area=0;
                for(int py=(int)a.y;py<a.y+a.h;py++)
                for(int px=(int)a.x;px<a.x+a.w;px++){
                    int i=4*(py*w+px);
                    if(Math.Min(buf[i],Math.Min(buf[i+1],buf[i+2]))>130)ink++;
                    area++;
                }
                return area>0&&ink>.06*area;
            }
            Box? line=null;
            foreach(var a in words){
                if(a==title||a.x<x-.07*pitch||a.x>x+2.13*pitch)continue;
                double dy=a.y+.5*a.h-y;
                if(Math.Abs(dy)<.12*pitch)return false;
                if(dy<.15*pitch||dy>.30*pitch)continue;
                if(line!=null||Math.Abs(a.x-x)>.055*pitch||!Printed(a)||
                   a.text.Count(c=>c is >= '\u4e00' and <= '\u9fff')<10||
                   !desc.StartsWith(a.text,StringComparison.Ordinal))return false;
                line=a;
            }
            if(line==null)return false;
            if(desc.Length==line.text.Length)return true;
            // If the effect continues, the next printed line must contain
            // at least one matching four-character span from the remainder.
            string rest=desc[line.text.Length..].Normalize(NormalizationForm.FormKC);
            foreach(var a in words){
                double dy=a.y+.5*a.h-y;
                if(dy<.32*pitch||dy>.51*pitch||a.text.Length is <4 or >30||!Printed(a))continue;
                var part=a.text.Normalize(NormalizationForm.FormKC);
                for(int k=0;k+4<=part.Length;k++)
                    if(rest.AsSpan().IndexOf(part.AsSpan(k,4),StringComparison.Ordinal)>=0)return true;
            }
            return false;
        }
        // Calibrate the open drawer from the actual cyan columns. The drawer
        // has its own scale even when the surrounding tab and rim do not.
        if(!wide&&!caption){
            var samples=new List<(int c,double x,double y)>();
            foreach(var p in words){
                if(p.w<.021*unit||p.w>.211*unit||p.h<.009*unit||p.h>.024*unit||p.y<0||p.y+p.h>edge.y-P(.005)||p.x<0||p.x+p.w>w||
                   p.text.Length is <2 or >24)continue;
                int c=(int)Math.Round((p.x-Lane(0))/(unit*.30435));
                if(c is >=0 and <=2&&Math.Abs(p.x-Lane(c))<=unit*(.015+c*.034)&&Title(p))
                    samples.Add((c,p.x,p.y+p.h*.5));
            }
            var shifts=new List<double>();
            foreach(var a in samples.Where(t=>t.c==0))
            foreach(var b in samples.Where(t=>t.c==2&&Math.Abs(t.y-a.y)<=.065*pitch)){
                double mid=(b.x+a.x)*.5;
                if(samples.Any(t=>t.c==1&&Math.Abs(t.y-a.y)<=.065*pitch&&Math.Abs(t.x-mid)<.015*unit))
                    shifts.Add((b.x-a.x)*.5);
            }
            if(shifts.Count>=2){
                shifts.Sort();
                double measured=shifts[shifts.Count/2];
                double ratioX=measured/(.30435*unit);
                // Rounding the third lane can put real titles beyond the nominal
                // tolerance while the median spacing itself is just inside it.
                // Require three distinct, complete rows and independent vertical fit.
                bool CrossChecked(){
                    if(!samples.Any(t=>t.c==2&&Math.Abs(t.x-Lane(2))>.014*unit))return false;
                    double step=pitch*ratioX;
                    var fit=samples.Where(t=>Math.Abs(t.x-edge.x-(.0327+t.c*.30435)*unit*ratioX)<.004*unit).ToArray();
                    var ys=fit.Where(a=>a.c==0&&fit.Any(b=>b.c==1&&Math.Abs(b.y-a.y)<.05*step)&&
                        fit.Any(b=>b.c==2&&Math.Abs(b.y-a.y)<.05*step)).Select(a=>a.y).ToArray();
                    if(ys.Length<3||!fit.Any(t=>t.c==2&&Math.Abs(t.x-Lane(2))>.014*unit&&
                        ys.Any(y=>Math.Abs(t.y-y)<.05*step)))return false;
                    double first=ys.Min(),span=ys.Max()-first;
                    return ys.Select(y=>Math.Round((y-first)/step)).Distinct().Count()>=3&&
                        ys.All(y=>Math.Abs(Math.IEEERemainder(y-first,step))<.015*step)&&
                        Math.Abs(Math.IEEERemainder(span,pitch))>.03*pitch;
                }
                bool displaced=Math.Abs(1-ratioX)>.014/(.0327+2*.30435);
                if(ratioX is >=.91 and <=1.09&&shifts.Count(t=>Math.Abs(t-measured)<.009*unit)>=2&&
                   (displaced||CrossChecked())){
                    if(!displaced&&Closing())return true;
                    crossChecked=!displaced;
                    scaleX=ratioX;
                    pitch*=ratioX;
                }
            }
        }
        // Fine grey overlay lettering can obscure a status while staying
        // below the red/white badge thresholds. Count local edges rather
        // than brightness so the underlying map gradient is not a label.
        bool BusyStatus(int x,int y,bool strict=false){
            int D(double f)=>(int)Math.Round(f*pitch);
            int step=Math.Max(1,D(.008)),dark=0,edges=0,n=0,back=0;
            // A dim map stroke can run past one edge of the status strip.
            // Require an unbroken, low-contrast slope of the same polarity.
            bool Continues(int q,int row,int sign,int dir){
                int end=y+dir*D(.10),initial=buf[q];bool varied=false;
                for(;;q+=dir*4*w,row+=dir){
                    int a=buf[q],b=buf[q+4*step];
                    if(Math.Max(a,b)>72||(a-b)*sign is <=10 or >32)return false;
                    varied|=a!=initial; // Flat vertical bands are not evidence of a map stroke.
                    if(row==end)return varied;
                }
            }
            if(x+D(2.05)+step>=w||y-D(.115)<0||y+D(.115)>=h)return true;
            for(int i=x+D(1.48);i<x+D(2.05);i++){
                int top=buf[4*((y-D(.115))*w+i)+1],bottom=buf[4*((y+D(.115))*w+i)+1];
                for(int j=y-D(.055);j<y+D(.055);j++){
                    int q=4*(j*w+i)+1,green=buf[q];n++;
                    int right=buf[q+4*step],sign=Math.Sign(green-right);
                    if(Math.Abs(green-right)>10){
                        edges++;
                        if(!crossChecked&&i-step>=x+D(1.48)&&i+step<x+D(2.05)&&
                           Math.Max((buf[q-4*step]-green)*sign,(right-buf[q+8*step])*sign)>10&&
                           Continues(q,j,sign,-1)!=Continues(q,j,sign,1))back++;
                    }
                    // A flat, dim cover can erase a badge without adding any edges.
                    if(strict){
                        if(green<6||green>48||Math.Abs(green-top)>8&&Math.Abs(green-bottom)>8)dark++;
                    }else if(green<6||Math.Abs(green-top)>5||Math.Abs(green-bottom)>5)dark++;
                }
            }
            return edges*8>n&&(3*edges>n||3*back<2*edges||12*(edges-back)>n)||
                   (strict?dark*12>n:crossChecked&&dark>pitch*pitch*.002);
        }
        var marks=new List<Cell>();
        foreach(var p in words){
            if(p.w<.021*unit||p.w>.211*unit||p.h<.009*unit||p.h>.024*unit||p.y<0||p.y+p.h>edge.y-P(.005)||p.x<0||p.x+p.w>w||
               p.text.Length is <2 or >24)continue;
            int c=(int)Math.Round((p.x-Lane(0))/(unit*.30435));
            if(c is <0 or >2||Math.Abs(Lane(c)-p.x)>unit*.014||!Title(p))continue;
            int y=(int)Math.Round(p.y+p.h*.5);
            if(c==0&&words.Any(t=>t.text=="已持有的战术道具"&&Math.Abs(t.x-Lane(0))<unit*.045&&
                 t.y<y&&y-t.y<.51*pitch))continue;
            marks.Add(new Cell(c,y,p));
        }
        if(marks.Count<6||Enumerable.Range(0,3).Any(c=>marks.Count(m=>m.C==c)<1))return caption;
        int Score(int first)=>marks.Count(m=>Math.Abs(Math.IEEERemainder(m.Y-first,pitch))<pitch*.067);
        int anchor=marks.OrderByDescending(m=>Score(m.Y)).First().Y;
        var rows=marks.Where(m=>Math.Abs(Math.IEEERemainder(m.Y-anchor,pitch))<pitch*.067)
            .GroupBy(m=>(int)Math.Round((m.Y-anchor)/pitch)).OrderBy(g=>g.Key).ToList();
        if(rows.Count is <3 or >6||rows[^1].Key-rows[0].Key!=rows.Count-1)return true;
        bool toolRow=rows.Count(r=>r.Count()>=2)<3;
        if(toolRow){
            // A separate tactical card can anchor the leading row, never an identity.
            // Keep an existing panel intact. Require both complete middle rows,
            // the first cell of the next row and independent drawer controls.
            if(coveredTitles!=null||caption||wide||pointer||scaleX!=1||Math.Abs(ratio-16d/9)>.025||
               rows.Count!=4||rows[0].Count()!=1||rows[0].First().C!=1||
               rows[1].Count()!=3||rows[2].Count()!=3||rows[3].Count()!=1||rows[3].First().C!=0||
               !words.Any(a=>a.text=="干员"&&a.x>.70*w&&a.x<.77*w&&a.y>h-.036*w)||
               !words.Any(a=>a.text=="编队"&&a.x>.82*w&&a.x<.89*w&&a.y>h-.036*w))return true;
            int y=rows[0].First().Y,x=Lane(0);
            bool At(Box a,double dx,double dy)=>Math.Abs(a.x-x-dx*pitch)<.05*pitch&&
                Math.Abs(a.y+.5*a.h-y-dy*pitch)<.04*pitch&&a.h>.10*pitch&&a.h<.19*pitch&&
                a.x>=0&&a.y>=0&&a.x+a.w<=w&&a.y+a.h<=h;
            if(!words.Any(a=>a.text=="已持有的战术道具"&&At(a,-.31,-.12))||
               !words.Any(a=>At(a,0,.16)&&a.text.StartsWith("支援",StringComparison.Ordinal)&&Title(a))||
               !words.Any(a=>At(a,0,.37)&&a.text.Length>=8))return true;
        }
        if(caption&&rows.Count<4||pointer&&(rows.Count<4||rows.Count(g=>g.Count()==3)<2))return true;
        // In a short open drawer the dim map's reroll label sometimes
        // remains legible above the first row. No other action is exempt.
        if(words.Any(b=>b.text.Replace(" ","")=="刷新")){
            var tags=words.Where(b=>b.text.Replace(" ","")=="刷新").Take(2).ToArray();
            if(caption||wide||!collapse||tags.Length!=1||rows.Count!=3||rows.Any(g=>g.Count()!=3))return true;
            var tag=tags[0];
            int top=rows[0].Min(t=>t.Y);
            if(!double.IsFinite(tag.x+tag.y+tag.w+tag.h)||tag.x<.25*w||tag.x+tag.w>.85*w||
               tag.w<.16*pitch||tag.w>.4*pitch||tag.h<.08*pitch||tag.h>.17*pitch||
               tag.y<0||tag.y+tag.h>top-.11*pitch||tag.y<top-.48*pitch)return true;
            int dark=0,pale=0,count=0;
            for(int y=(int)tag.y;y<tag.y+tag.h;y++)for(int x=(int)tag.x;x<tag.x+tag.w;x++){
                int a=4*(w*y+x);
                int hi=Math.Max(buf[a],Math.Max(buf[a+1],buf[a+2]));
                if(hi>100)return true;
                if(hi<32)dark++;
                if(hi>=52)pale++;
                count++;
            }
            if(dark*10<count||pale*5<count)return true;
        }
        if(words.Any(b=>b.text.Replace(" ","") is "购买" or "价格" or "确认购买" or "确认" or "出售" or "已售罄"
            or "售罄" or "投资系统" or "战利品" or "领取" or "招募" or "请选择一个收藏品" or "本次探索" or "结算"
            or "付款" or "支付" or "确认付款" or "买下" or "结账" or "交易成功" or "购买成功" or "立即支付" or "收银台"))return true;
        if(Closing())return true;
        var positions=new List<int>();
        var blocked=new List<int>();var used=new List<int>();var retire=new List<string>();
        var found=new List<Item>();var seen=new HashSet<string>(StringComparer.Ordinal);
        int descriptions=0,usableRows=0,total=0;
        int[] byCol=new int[3];
        foreach(var g in rows){
            if(g.GroupBy(t=>t.C).Any(group=>group.Count()!=1))return true;
            int rowY=anchor+(int)Math.Round(g.Key*pitch);
            total+=g==rows[^1]?g.Max(t=>t.C)+1:3;
            if(rowY-.102*pitch<0||rowY+.55*pitch>edge.y-P(.005))continue;
            int before=found.Count;
            foreach(var m in g.OrderBy(t=>t.C)){
                int x=Lane(m.C);
                if(words.Any(p=>p.text.Length>=4&&Math.Abs(p.x-x)<.016*unit&&
                    p.y+p.h*.5-m.Y>.14*pitch&&p.y+p.h*.5-m.Y<.34*pitch))descriptions++;
                var title=m.Label;
                var exact=HeldReader.Resolve(title.text);
                if(exact==null){
                    // WinOCR can separate a quoted name at a punctuation gap.
                    // Only contiguous words on the same baseline and in the
                    // same cell can supply an exact, complete title.
                    var adjacent=words.Where(a=>a.x>=title.x+title.w-.01*pitch&&
                        a.x<=title.x+title.w+.152*pitch&&a.x+a.w<=Math.Min(x+2.03*pitch,w)&&
                        Math.Abs(a.y+.5*a.h-m.Y)<.04*pitch&&a.h>=.11*pitch&&a.h<=.21*pitch&&
                        a.y>=0&&a.y+a.h<=h&&a.text.Length>=2&&Title(a)).Take(2).ToArray();
                    if(adjacent.Length==1){
                        var a=adjacent[0];
                        var together=new Box(title.text+a.text,title.x,Math.Min(title.y,a.y),
                            a.x+a.w-title.x,Math.Max(a.y+a.h,title.y+title.h)-Math.Min(title.y,a.y));
                        var resolved=HeldReader.Resolve(together.text);
                        if(resolved!=null&&Bento.Strategy.RelicNames.Fold(resolved.name)==Bento.Strategy.RelicNames.Fold(together.text)){
                            title=together;exact=resolved;
                        }
                    }
                }
                int slot=(g.Key-rows[0].Key)*3+m.C;
                if(toolRow){
                    if(exact==null||exact.name!=title.text||GradeMap.Shared(GradeMap.Root(exact.id))||
                       BusyStatus(x,m.Y,true))return true;
                    double glyph=title.w/title.text.Length;
                    for(int k=0;k<title.text.Length;k++)
                        if(char.IsLetterOrDigit(title.text[k])&&!Title(title with{x=title.x+k*glyph,w=glyph}))return true;
                }
                if((caption||pointer)&&exact!=null&&GradeMap.Shared(GradeMap.Root(exact.id))){
                    // Shared art cannot confirm a suffix. Require the complete
                    // effect printed below this title, including its numbers.
                    var body=words.Where(a=>Math.Abs(a.x-x)<.065*pitch&&a.x+a.w<=x+2.05*pitch&&
                        a.y+.5*a.h-m.Y>.145*pitch&&a.y+.5*a.h-m.Y<.63*pitch).OrderBy(a=>a.y);
                    if(string.IsNullOrEmpty(exact.desc)||string.Concat(body.Select(a=>a.text)).Normalize(NormalizationForm.FormKC)
                       !=exact.desc.Normalize(NormalizationForm.FormKC)){blocked.Add(slot);continue;}
                }
                if(SarkazInventoryGrid.Obscured(x,m.Y,title,words,pitch,buf,w,h)||
                   !wide&&HeldReader.StatusBand(image,words,x,m.Y,pitch,buf)){
                    if(exact!=null)coveredTitles?.Add(exact.id);
                    blocked.Add(slot);
                    if(exact!=null&&Bento.Strategy.RelicNames.Fold(title.text)==Bento.Strategy.RelicNames.Fold(exact.name)&&
                       // Retire only in the ephemeral visit, under the
                       // existing complete text, colour and art check.
                       ExplicitUse(x,m.Y,words,pitch,buf,w,h)){
                        try{
                            if(SarkazInventoryGrid.Matches(exact,buf,w,h,x,m.Y,pitch,true,false,m.Y+.75*pitch<=edge.y-P(.005))){
                                used.Add(slot);retire.Add(exact.id);
                            }
                        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or NotSupportedException or FormatException){}
                    }
                    continue;
                }
                if(scaleX!=1&&m.C==2&&BusyStatus(x,m.Y)){
                    // This set can only disqualify a competing shortcut. It
                    // never provides a candidate, use state or slot identity.
                    if(exact!=null&&title.text==exact.name)coveredTitles?.Add(exact.id);
                    blocked.Add(slot);continue;
                }
                var near=exact==null?ConfirmFull(title,pitch):null;
                var it=exact??near??ResolveTypography(title,pitch);
                if(it==null||RelicBridge.Tool(it)||!BookMatches(it,title,words,pitch))continue;
                bool shape=exact!=null?m.Y+.75*pitch<=edge.y-P(.005):
                    near!=null&&g!=rows[0]&&Described(it,title,x,m.Y);
                try{if(!SarkazInventoryGrid.Matches(it,buf,w,h,x,m.Y,pitch,true,exact==null,shape))continue;}
                catch(Exception e)when(e is IOException or UnauthorizedAccessException or NotSupportedException or FormatException){continue;}
                if(!seen.Add(it.id))return true;
                found.Add(it);positions.Add(slot);byCol[m.C]++;
            }
            if(found.Count>before)usableRows++;
        }
        if(toolRow&&(found.Count!=marks.Count||descriptions!=marks.Count))return true;
        if(usableRows>=3&&found.Count>=6&&byCol.Min()>0&&descriptions>=6)
            result=new HeldSheet(found.ToArray(),total-found.Count){ReviewOnly=true,
                Drawer=new DrawerPage(w,h,pitch,total,positions.ToArray(),blocked.ToArray(),used.ToArray(),retire.ToArray())};
        else if(crossChecked&&usableRows>=3&&byCol[0]>=3&&byCol[1]>=3&&byCol[2]==0&&
                descriptions>=6&&used.Count==0&&image.Format==PixelFormats.Bgra32){
            // Never expose a two-column result. At most one middle-row title
            // may get a fresh read. Both neighbours and its body must survive.
            static bool Han(char c)=>c is >= '\u4e00' and <= '\u9fff';
            static double Mid(Box b)=>b.y+b.h*.5;
            int x=Lane(2);
            foreach(var g in rows.Skip(1).SkipLast(1)){
                int slot=3*(g.Key-rows[0].Key)+2;
                if(g.Count()!=3||blocked.Contains(slot)||!g.Where(m=>m.C<2).All(m=>{
                    int at=positions.IndexOf(slot-2+m.C);
                    return at>=0&&found[at].name==m.Label.text;
                }))continue;
                var mark=g.Single(m=>m.C==2).Label;
                int y=(int)Math.Round(Mid(mark));
                if(mark.text.Length is <4 or >7||!mark.text.All(Han)||HeldReader.Resolve(mark.text)!=null||
                   words.Count(b=>b.text==mark.text)!=1||
                   Math.Abs(mark.x-x)>.04*pitch||mark.w/mark.text.Length<.13*pitch||mark.w/mark.text.Length>.18*pitch||
                   x+2.14*pitch>=w||y<.85*pitch||y+.8*pitch>edge.y-P(.005))continue;
                var local=words.Where(a=>a.x+a.w>x-.05*pitch&&a.x<x+2.13*pitch).ToArray();
                if(local.Any(a=>a!=mark&&Math.Abs(Mid(a)-y)<.13*pitch))continue;
                var lines=local.Where(a=>a.h>=.095*pitch&&Mid(a)-y>.14*pitch&&Mid(a)-y<.51*pitch).ToArray();
                if(lines.Length!=1)continue;
                var body=lines[0];
                if(Math.Abs(body.x-x)>.045*pitch||body.x+body.w>x+2.04*pitch||
                   Mid(body)-y>.30*pitch||body.h>.18*pitch||body.text.Count(Han)<7)continue;
                if(retry!=null){retry=null;return true;}
                retry=async ()=>{
                    try{
                        // Require visible white print across the whole description.
                        for(int k=0;k<6;k++){
                            int ink=0,n=0;
                            for(int j=(int)body.y;j<body.y+body.h;j++)
                            for(int i=(int)(body.x+body.w*k/6);i<body.x+body.w*(k+1)/6;i++){
                                int q=4*(j*w+i);n++;
                                if(Math.Min(buf[q],Math.Min(buf[q+1],buf[q+2]))>130)ink++;
                            }
                            if(n==0||ink<.05*n)return null;
                        }
                        int D(double f)=>(int)Math.Round(f*pitch);
                        var rect=new Int32Rect(x-D(.085),y-D(.145),D(1.35),D(.29));
                        var zoom=new TransformedBitmap(new CroppedBitmap(image,rect),new ScaleTransform(3,3));zoom.Freeze();
                        LiveFrameDeadline.CheckActive();
                        var pass=await LocalVision.Read(zoom).ConfigureAwait(false);
                        LiveFrameDeadline.CheckActive();
                        if(!Catalog.Sarkaz||pass.Length!=1)return null;
                        var a=pass[0];
                        if(a.text.Length<mark.text.Length||a.text.Length>mark.text.Length+1||!a.text.All(Han)||
                           !a.text.StartsWith(mark.text[..(a.text.Length-1)],StringComparison.Ordinal))return null;
                        var full=new Box(a.text,rect.X+a.x/3,rect.Y+a.y/3,a.w/3,a.h/3);
                        double glyph=full.w/full.text.Length;
                        if(Math.Abs(full.x-x)>.04*pitch||Math.Abs(Mid(full)-y)>.04*pitch||
                           glyph<.14*pitch||glyph>.175*pitch||full.h<.115*pitch||full.h>.19*pitch||
                           full.x+full.w>x+1.19*pitch||Title(full with{x=full.x+full.w,w=glyph}))return null;
                        for(int j=0;j<full.text.Length;j++)
                            if(!Title(full with{x=full.x+j*glyph,w=glyph}))return null;
                        var it=HeldReader.Resolve(full.text);
                        if(it==null||it.type!="收藏品"||it.name!=full.text||it.desc!=body.text||
                           RelicBridge.Tool(it)||GradeMap.Shared(GradeMap.Root(it.id))||seen.Contains(it.id)||
                           !SarkazInventoryGrid.Matches(it,buf,w,h,(int)Math.Round(full.x),(int)Math.Round(Mid(full)),
                               pitch,true,true,false))return null;
                        // A new full title must pass the unmodified identity, status
                        // and page checks, adding only that slot without any drift.
                        var revised=words.Select(b=>b==mark?full:b).ToArray();
                        if(!TryRead(image,revised,out var page)||page?.Drawer is not {} d||!page.ReviewOnly||
                           d.Count!=total||d.Pitch!=pitch||!d.Blocked.SequenceEqual(blocked)||d.Used.Length!=0||
                           d.Slots.Length!=positions.Count+1||!d.Slots.Where(i=>i!=slot).SequenceEqual(positions))return null;
                        int at=Array.IndexOf(d.Slots,slot);
                        return at>=0&&page.Items[at].id==it.id&&page.Items.Where((_,j)=>j!=at).SequenceEqual(found)?page:null;
                    }catch(Exception e)when(e is System.Runtime.InteropServices.COMException or InvalidOperationException
                        or ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException or FormatException){
                        LiveFrameDeadline.CheckActive();return null;
                    }
                };
            }
        }
        return true;
    }
}

// An already verified drawer may have one short OCR fragment between two
// neighbouring rows. Read that cell once at higher resolution. A prefix,
// description or icon alone can never supply a missing character.
internal static class SarkazTitleCheck {
    internal static async Task<HeldSheet> Recheck(BitmapSource src,Box[] words,HeldSheet page){
        if(!Catalog.Sarkaz||!page.ReviewOnly||page.Visit||page.Unread<1||
           page.Drawer is not {} d||d.Count<9||d.Slots.Length!=page.Items.Length||
           d.Blocked.Length!=0||d.Width!=src.PixelWidth||d.Height!=src.PixelHeight||
           d.Width>1.87*d.Height||src.Format!=PixelFormats.Bgra32)return page;
        try{
            double p=d.Pitch;
            static bool Han(char c)=>c is >= '\u4e00' and <= '\u9fff';
            static double Mid(Box b)=>b.y+.5*b.h;
            var small=words.Where(a=>a.text.Length==1&&Han(a.text[0])&&
                a.w>=.12*p&&a.w<=.18*p&&a.h>=.125*p&&a.h<=.18*p&&
                a.x>p&&a.x+2.2*p<d.Width&&Mid(a)>p&&Mid(a)+1.35*p<d.Height).Take(2).ToArray();
            if(small.Length!=1)return page;
            var mark=small[0];
            int x=(int)Math.Round(mark.x),y=(int)Math.Round(Mid(mark));
            // Only a single missing interior slot with two exact, visible
            // neighbours. Derive lane spacing from the measured row pitch.
            bool Aligned(int slot,int missing){
                int i=Array.IndexOf(d.Slots,slot);
                if(i<0)return false;
                double lane=x+(slot%3-missing%3)*(.30435/.0985)*p;
                return words.Count(a=>a.text==page.Items[i].name&&Math.Abs(a.x-lane)<.14*p&&
                    Math.Abs(Mid(a)-y)<.045*p)==1;
            }
            int found=-1;
            for(int slot=3;slot/3<(d.Count-1)/3;slot++){
                if(d.Slots.Contains(slot))continue;
                if(!Enumerable.Range(slot/3*3,3).Where(k=>k!=slot).All(k=>Aligned(k,slot)))continue;
                if(found>=0)return page;
                found=slot;
            }
            if(found<0)return page;
            var region=words.Where(a=>a.x>=x-.07*p&&a.x<x+2.13*p).ToArray();
            if(region.Any(a=>a!=mark&&Math.Abs(Mid(a)-y)<.13*p))return page;
            var body=region.Where(a=>Math.Abs(a.x-x)<.055*p&&a.x+a.w<x+2.04*p&&
                a.h>=.10*p&&a.h<=.18*p&&Mid(a)-y>.15*p&&Mid(a)-y<.49*p).OrderBy(Mid).ToArray();
            if(body.Length!=2||Mid(body[0])-y>.30*p||Mid(body[1])-y<.32*p||
               body[0].text.Count(Han)<10||body[1].text.Count(Han)<5)return page;
            var pixels=new byte[4*d.Width*d.Height];
            src.CopyPixels(pixels,4*d.Width,0);
            double Ink(double left,double top,double right,double bottom,bool white){
                if(left<0||right>d.Width||top<0||bottom>d.Height||right<=left||bottom<=top)return 0;
                int n=0,m=0;
                for(int j=(int)top;j<bottom;j++)for(int i=(int)left;i<right;i++){
                    int k=4*(j*d.Width+i),b=pixels[k],g=pixels[k+1],r=pixels[k+2];
                    if(white?Math.Min(r,Math.Min(g,b))>130:
                        Math.Min(g,b)>110&&Math.Min(g,b)-r>42&&Math.Abs(g-b)<64)m++;
                    n++;
                }
                return m/(double)Math.Max(1,n);
            }
            double Letter(double l,double r)=>Ink(x+l*p,y-.08*p,x+r*p,y+.08*p,false);
            var band=mark with{w=.32*p};
            if(Letter(0,.15)<.08||Letter(.16,.31)<.08||Letter(.33,1.42)>.002||
               body.Any(a=>Ink(a.x,a.y,a.x+a.w,a.y+a.h,true)<.06)||
               SarkazInventoryGrid.Obscured(x,y,band,words,p,pixels,d.Width,d.Height))return page;
            int D(double scale)=>(int)Math.Round(scale*p);
            var rect=new Int32Rect(x-D(.095),y-D(.145),D(.505),D(.29));
            var tile=new CroppedBitmap(src,rect);
            var enlarged=new TransformedBitmap(tile,new ScaleTransform(2,2));enlarged.Freeze();
            LiveFrameDeadline.CheckActive();
            var pass=await LocalVision.Read(enlarged).ConfigureAwait(false);
            LiveFrameDeadline.CheckActive();
            if(pass.Length!=1||pass[0].text.Length!=2||!pass[0].text.All(Han)||
               pass[0].text[0]!=mark.text[0])return page;
            var t=pass[0];
            var full=new Box(t.text,rect.X+t.x/2,rect.Y+t.y/2,t.w/2,t.h/2);
            if(Math.Abs(full.x-x)>.045*p||Math.Abs(Mid(full)-y)>.035*p||
               full.w<.265*p||full.w>.35*p||full.h<.115*p||full.h>.19*p)return page;
            var item=HeldReader.Resolve(full.text);
            if(item==null||item.name!=full.text||item.type!="收藏品"||RelicBridge.Tool(item)||
               GradeMap.Shared(GradeMap.Root(item.id))||page.Items.Any(i=>i.id==item.id))return page;
            // The two printed lines must be consecutive. An isolated dot
            // immediately before a number can be the low-contrast dash.
            var first=body[0].text.Normalize(NormalizationForm.FormKC);
            var second=body[1].text.Normalize(NormalizationForm.FormKC);
            if(first.EndsWith('·')&&char.IsDigit(second[0]))first=first[..^1]+"-";
            if(string.IsNullOrEmpty(item.desc)||!item.desc.Normalize(NormalizationForm.FormKC).StartsWith(first+second,StringComparison.Ordinal)||
                !SarkazInventoryGrid.Matches(item,pixels,d.Width,d.Height,x,y,p,true,true,false))return page;
            // Reapply all ordinary status and layout vetoes. No old identity,
            // position, used marker or pending count may change except this slot.
            var revised=words.Select(a=>a==mark?full:a).ToArray();
            if(!SarkazShelf.TryRead(src,revised,out var next)||next?.Drawer is not {} nd||
               !next.ReviewOnly||nd.Count!=d.Count||nd.Pitch!=d.Pitch||
               next.Unread!=page.Unread-1||nd.Blocked.Length!=0||nd.Used.Length!=0||
               nd.Slots.Length!=d.Slots.Length+1||Array.IndexOf(nd.Slots,found)<0)return page;
            int at=Array.IndexOf(nd.Slots,found);
            return next.Items[at].id==item.id&&nd.Slots.Where(i=>i!=found).SequenceEqual(d.Slots)&&
                next.Items.Where((a,i)=>i!=at).SequenceEqual(page.Items)?next:page;
        }catch(Exception e)when(e is System.Runtime.InteropServices.COMException or InvalidOperationException or ArgumentException or NullReferenceException){
            LiveFrameDeadline.CheckActive();
            return page;
        }
    }
}
