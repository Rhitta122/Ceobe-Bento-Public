using Bento.Kitchen;
using Bento.Strategy;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Tide;

// A broadcast can show an open inventory in front of a shop. Only the
// measured game rectangle is eligible; a single title in chat is not.
// The returned items describe this frame, never a scroll visit or a sale.
internal static class SarkazInsetDrawer {
    // At stream scale a thin stroke can fall between every opaque sample.
    // Match the blurred reference and its gaps against bilinear samples.
    // This check can only confirm a title which also has a unique effect.
    static bool FineInk(Item item,byte[] pixels,int width,int height,int x,int y,double pitch){
        if(pitch is <62 or >158||x-.95*pitch<0||y-.16*pitch<0||y+.76*pitch>=height||
           !item.id.StartsWith("rogue_4_",StringComparison.Ordinal)||GradeMap.Shared(GradeMap.Root(item.id))||
           item.id.Any(c=>!char.IsLetterOrDigit(c)&&c!='_'))return false;
        var image=IconLibrary.LocalImage(Path.Combine(CatalogIcons.Folder(4),GradeMap.Root(item.id)+".png"));
        if(image==null||image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32)return false;
        int w=image.PixelWidth,h=image.PixelHeight;
        if(w is <120 or >192||h is <42 or >192)return false;
        var src=new byte[w*h*4];image.CopyPixels(src,w*4,0);
        int stride=Math.Max(w,h)/20,opaque=0;
        for(int j=0;j<h;j+=stride)for(int i=0;i<w;i+=stride)
            if(src[(j*w+i)*4+3]>205&&++opaque>=28)return false;
        if(opaque<8)return false;
        bool pre=image.Format==PixelFormats.Pbgra32;
        double Signal(int k)=>(pixels[k]+pixels[k+1]+pixels[k+2])/3d;
        var reference=new double[((w+3)/4)*((h+3)/4)];
        int n=0,solid=0;
        double sum=0,sum2=0;
        for(int j=2;j<h-2;j+=4)for(int i=2;i<w-2;i+=4){
            if(src[4*(j*w+i)+3]>205)solid++;
            double z=0;
            for(int a=-2;a<=2;a++)for(int b=-2;b<=2;b++){
                int k=4*((j+a)*w+i+b);
                double alpha=src[k+3]/255d;
                z+=(src[k]+src[k+1]+src[k+2])/3d*(pre?1:alpha)+15*(1-alpha);
            }
            z/=25;
            reference[n++]=z;sum+=z;sum2+=z*z;
        }
        double variance=n*sum2-sum*sum;
        if(n<320||solid<.05*n||solid>.22*n||variance<324d*n*n)return false;
        // Search at most 147 local placements. No other artwork is searched.
        for(int m=-1;m<=1;m++)for(int a=-3;a<=3;a++)for(int b=-3;b<=3;b++){
            double unit=pitch*(.72+.02*m)/180;
            double cx=x+pitch*(-.47+a*.01),cy=y+pitch*(.29+b*.01);
            int count=0;
            double v=0,v2=0,uv=0,err=0;
            for(int j=2;j<h-2;j+=4)for(int i=2;i<w-2;i+=4){
                double px=cx+(i-w*.5)*unit,py=cy+(j-h*.5)*unit;
                if(px<0||px>=width-1||py<0||py>=height-1)return false;
                int k=4*((int)py*width+(int)px),l=k+4*width;
                double dx=px-(int)px,dy=py-(int)py;
                double z=(1-dy)*((1-dx)*Signal(k)+dx*Signal(k+4))+
                    dy*((1-dx)*Signal(l)+dx*Signal(l+4));
                double u=reference[count++];
                v+=z;v2+=z*z;uv+=u*z;err+=Math.Abs(z-u);
            }
            double den=variance*(n*v2-v*v);
            if(den>0&&err<14*n&&n*uv-sum*v>.85*Math.Sqrt(den))return true;
        }
        return false;
    }
    internal static bool Inspect(BitmapSource frame,Box[] words,out HeldSheet? result){
        result=null;
        int width=frame.PixelWidth,height=frame.PixelHeight;
        if(!Catalog.Sarkaz||width<920||height<510||width>4096||height>2560||
            words.Length is <8 or >440||width/(double)height is <1.48 or >2.21||
            !words.Any(t=>t.y+t.h*.5>height*.85&&t.x>width*.10&&t.x<width*.90))return false;
        if(frame.Format!=PixelFormats.Bgr32&&frame.Format!=PixelFormats.Bgra32&&frame.Format!=PixelFormats.Pbgra32)return false;
        var crop=SarkazVendor.MeasuredView(frame,words);
        bool pale=crop==null;
        if(pale){
            // The added search is bounded to a small in-game card grid.
            // Neither a roster collapse control nor the stream chat suffices.
            if(words.Where(t=>t.h>=.014*height&&t.h<=.033*height&&t.text.Length>=2&&
                    t.y>.16*height&&t.y<.78*height&&t.w<.21*width&&
                    Catalog.Items.Any(i=>i.type=="收藏品"&&i.name==t.text)).Take(3).Count()<3)return false;
            crop=SarkazVendor.PaleDrawerView(frame,words);
        }
        if(crop==null)return false;
        var rect=crop.SourceRect;
        int w=rect.Width,h=rect.Height;
        if(w<800||h<446||Math.Abs(w/(double)h-16d/9)>.033||width-w<10||height-h<10)return false;
        var local=words.Where(b=>b.w>0&&b.h>0&&b.x>=rect.X&&b.y>=rect.Y&&
            b.x+b.w<=rect.X+w&&b.y+b.h<=rect.Y+h)
            .Select(b=>new Box(b.text,b.x-rect.X,b.y-rect.Y,b.w,b.h)).ToArray();
        int R(double x)=>(int)Math.Round(x);
        int end=R(w*.20),start=h-R(w*.09);
        var region=new byte[(h-start)*end*4];
        crop.CopyPixels(new Int32Rect(0,start,end,h-start),region,end*4,0);
        bool White(int x,int y){
            if(x<0||x>=end||y<start||y>=h)return false;
            int p=4*((y-start)*end+x);
            return region[p]>=161&&region[p+1]>=161&&region[p+2]>=161;
        }
        bool Rim(double scale,bool clipped=false){
            int D(double x)=>R(w*scale*x);
            int a=Math.Max(1,D(.0015));
            bool Near(int x,int y){
                for(int j=-a;j<=a;j++)for(int i=-a;i<=a;i++)if(White(x+i,y+j))return true;
                return false;
            }
            for(int x=D(.096);x<=D(.113);x++){
                int run=0;
                for(int y=start;y<h;y++){
                    run=White(x,y)?run+1:0;
                    if(run<D(.039))continue;
                    int b=y-run+1,c=x+D(.0355);
                    if(b<h-D(clipped ? .074 : .064)||b>h-D(.044)||!Near(x+D(.016),b)||!Near(x+D(.024),b)||
                        !clipped&&!Near(x+D(.009),b+D(.050)))continue;
                    if(!Near(c,b+D(.011))||!Near(c,b+D(.019))||!Near(c,b+D(.025))||
                        !Near(c-D(.007),b+D(.019))||!Near(c+D(.007),b+D(.019))||
                        Near(c-D(.007),b+D(.011))||Near(c+D(.007),b+D(.011)))continue;
                    int strokes=0;
                    for(int yy=b+D(.032);yy<b+D(.047);yy++)
                        for(int xx=c-D(.016);xx<c+D(.016);xx++)if(White(xx,yy))strokes++;
                    double area=w*scale*w*scale;
                    if(strokes>=R(.000055*area)&&strokes<R(.00034*area))return true;
                }
            }
            return false;
        }
        bool clipped=!Rim(1)&&!Rim(.9)&&!Rim(.8);
        if(clipped&&(pale||!Enumerable.Range(0,11).Any(n=>Rim(1-.02*n,true))))return false;
        // A collision with an open document, confirmation or cut-off
        // status makes this a pause, not evidence of possession.
        if(local.Any(t=>t.x>.19*w&&t.x<.85*w&&t.y>.25*h&&t.y<.75*h&&
            (t.text.Contains("是否消耗")||t.text.Contains("确认购买")||
            t.text.Contains("确认出售")||t.text.Contains("确认替换"))))return !clipped&&!pale;
        // Reuse the existing per-card checks for long inventories.
        // A broadcast never participates in a live scrolling visit.
        if(!clipped&&!pale&&SarkazShelf.TryRead(crop,local,out var longPage)&&longPage!=null&&longPage.ReviewOnly){
            result=new HeldSheet(longPage.Items,longPage.Unread){ReviewOnly=true,
                CroppedStatus=longPage.Items.Select(t=>t.id).ToArray()};
            return true;
        }
        var buf=new byte[4*w*h];crop.CopyPixels(buf,w*4,0);
        double pitch=w*.0985;
        bool Label(Box t){
            int on=0,total=0,dark=0;
            for(int y=(int)t.y;y<t.y+t.h&&y<h;y++)for(int x=(int)t.x;x<t.x+t.w&&x<w;x++){
                int i=(y*w+x)*4;int b=buf[i],g=buf[i+1],r=buf[i+2];
                if(Math.Min(b,g)>110&&Math.Min(b,g)-r>42&&Math.Abs(b-g)<64)on++;
                if(Math.Max(b,Math.Max(g,r))<120)dark++;
                total++;
            }
            return total>0&&on>=total*.065&&dark>=total*.28;
        }
        // The game can shrink the item grid around its centre while
        // keeping the collapse control near the bottom-left corner. Estimate
        // spacing from *both* outer columns, never from the broadcast width.
        double zoom=1;
        if(clipped){
            var headers=local.Where(t=>t.text.Length>=2&&t.w<.20*w&&t.h>.008*w&&t.h<.021*w&&
                t.y>=.01*h&&t.y+t.h<.86*h&&Label(t)).ToArray();
            if(headers.Length is <6 or >45)return false;
            var left=headers.Where(t=>t.x/w is >.122 and <.226).ToArray();
            var right=headers.Where(t=>t.x/w is >.68 and <.766).ToArray();
            var scales=(from a in left from b in right
                where Math.Abs(a.y-b.y)<.012*w
                select (b.x-a.x)/(.6087*w)).OrderBy(v=>v).ToArray();
            if(scales.Length<2)return false;
            zoom=scales[scales.Length/2];
            if(zoom is <.79 or >1.015||!Rim(zoom,true))return false;
            pitch*=zoom;
        }
        double Left(int col)=>w*(.50+(.138+col*.30435-.50)*zoom);
        var cells=new Dictionary<int,Item>();
        var ids=new HashSet<string>(StringComparer.Ordinal);
        var occupied=new HashSet<int>();
        var unresolved=new Dictionary<int,string>();
        static string Name(string s)=>RelicNames.Fold(s).Replace('·','-').Replace('．','-');
        bool Letters(Box box){
            int count=RelicNames.Fold(box.text).Length;
            if(count<2||box.w/count<.09*pitch||box.w/count>.21*pitch)return false;
            // Do not accept one intact end plus an occluded main body.
            double gap=box.w/count;
            for(int j=0;j<count;j++){
                if(!char.IsLetterOrDigit(RelicNames.Fold(box.text)[j]))continue;
                if(!Label(box with{x=box.x+j*gap,w=gap}))return false;
            }
            return true;
        }
        // A first glyph can be detached by OCR. Use only a long, unique
        // piece of the current card's own first effect line, never the page
        // before it. Generic text and other tiers cannot rescue this card.
        static string Effect(string text)=>string.Concat(text.Where(char.IsLetterOrDigit));
        bool OwnEffect(Item it,int x,int y,int min){
            if(string.IsNullOrEmpty(it.desc)||GradeMap.Shared(GradeMap.Root(it.id)))return false;
            string effect=Effect(it.desc);
            foreach(var q in local){
                if(q.x<x-.10*pitch||q.x>x+.42*pitch||q.x+q.w>x+2.05*pitch||
                    q.h<.09*pitch||q.h>.20*pitch||q.y+.5*q.h-y<.15*pitch||q.y+.5*q.h-y>.306*pitch)continue;
                string part=Effect(q.text);
                if(part.Length<min||part.Count(char.IsLetter)<5||effect.IndexOf(part,StringComparison.Ordinal) is <0 or >2)continue;
                if(!Catalog.Items.Any(p=>p.id!=it.id&&p.type=="收藏品"&&!string.IsNullOrEmpty(p.desc)&&
                    Effect(p.desc).Contains(part,StringComparison.Ordinal)))return true;
            }
            return false;
        }
        bool FooterIcon(Item it,int column){
            double step=w*.060;
            return SarkazInventoryGrid.Matches(it,buf,w,h,R(w*(.204+.0497*column)+.47*step),
                R(.943*h-.29*step),step,true,true,false);
        }
        // A live scroll can stop anywhere between two inventory rows.
        // Estimate the row offset from this frame only. Do not transport
        // positions, item names, status or visit state across frames.
        double phase=0;
        var marks=local.Where(t=>t.h>=.106*pitch&&t.h<=.21*pitch&&t.text.Length>=2&&
            t.w<=2.05*pitch&&t.y>=.01*h&&t.y+t.h<.863*h&&
            Math.Abs(Math.IEEERemainder(t.x-Left(0),.30435*w*zoom))<=.014*w&&Label(t)).ToArray();
        double Origin(Box t)=>t.y+.5*t.h;
        double Drift(double dy)=>Math.IEEERemainder(dy,pitch);
        int Column(Box t)=>R((t.x-Left(0))/(.30435*w*zoom));
        bool moving=false;
        if(marks.Length is >=6 and <=36){
            var baseY=marks.OrderByDescending(t=>marks.Count(v=>Math.Abs(Drift(Origin(v)-Origin(t)))<=.061*pitch))
                .Select(Origin).First();
            var run=marks.Where(t=>Math.Abs(Drift(Origin(t)-baseY))<=.061*pitch).ToArray();
            var levels=run.GroupBy(t=>R((Origin(t)-baseY)/pitch)).ToArray();
            if(run.Length>=6&&levels.Length>=3&&levels.Count(g=>g.Select(Column).Distinct().Count()>=2)>=2&&
               run.Select(Column).Distinct().Count()==3&&levels.Length<=6&&
               run.Count(t=>local.Any(q=>q.text.Length>=3&&Math.Abs(t.x-q.x)<.16*pitch&&
                   Origin(q)-Origin(t)>.14*pitch&&Origin(q)-Origin(t)<.34*pitch))>=3){
                phase=Drift(baseY-.686*h);
                moving=true;
            }
        }
        if(clipped&&!moving)return false;
        foreach(var b in local){
            if(b.h<.106*pitch||b.h>.21*pitch||b.text.Length<2||
                b.w>pitch*2.05||b.y<(moving ? .01 : .048)*h||b.y+b.h>(moving ? .833 : .735)*h)continue;
            int c=Column(b),y=R(Origin(b));
            int x=R(Left(c));
            int row=R((.686*h+phase-y)/pitch);
            if(c<0||c>2||row<(moving ? -1 : 0)||row>(moving ? 4 : 3)||Math.Abs(b.x-x)>(moving ? .014 : .011)*w||
                Math.Abs(y+row*pitch-.686*h-phase)>.078*pitch||!Label(b))continue;
            if(moving&&(y+.60*pitch>.887*h||y-.128*pitch<0))continue;
            int slot=(3-row)*3+c;
            if(!occupied.Add(slot)){cells.Remove(slot);unresolved.Remove(slot);continue;}
            var t=b;
            var it=HeldReader.Resolve(t.text);
            if(it==null){
                // Only a second word on the same baseline in this cell.
                var rest=local.Where(q=>q!=b&&q.x>=b.x+b.w-.012*pitch&&q.x<b.x+b.w+.165*pitch&&
                    Math.Abs(q.y+.5*q.h-y)<.06*pitch&&q.x+q.w<x+2.05*pitch&&q.h>.10*pitch&&
                    q.h<.22*pitch&&q.text.Length>=2&&Label(q)).Take(2).ToArray();
                if(rest.Length==1){
                    var a=rest[0];
                    t=b with{text=b.text+a.text,w=a.x+a.w-b.x};
                    it=HeldReader.Resolve(t.text);
                }
            }
            // One complete, otherwise unresolved Han title only. Keep the
            // original box for the status veto and the literal-icon checks.
            bool mapped=false;
            if(it==null&&!clipped&&!moving&&t==b&&t.text.Length is >=4 and <=12&&
               t.text.All(c=>c is >= '\u4e00' and <= '\u9fff')&&Letters(t)&&
               !Catalog.Items.Any(i=>i.name==t.text)){
                var folded=StallReader.StampScript(t.text);
                if(folded!=t.text&&HeldReader.Resolve(folded) is {} match&&match.name==folded&&
                   !GradeMap.Shared(GradeMap.Root(match.id))&&OwnEffect(match,x,y,10)){
                    it=match;mapped=true;
                }
            }
            if(it==null){
                // Do not silently select the base variant of a shared family.
                // This hint is never a good, a candidate, or a recorded effect.
                if(!clipped||!moving||t.text.Length is <4 or >12||!Letters(t))continue;
                var family=Catalog.Items.FirstOrDefault(i=>i.type=="收藏品"&&i.name==t.text&&
                    GradeMap.Root(i.id)==i.id&&GradeMap.Shared(i.id));
                if(family==null||RelicBridge.Tool(family)||string.IsNullOrEmpty(family.desc)||
                   !local.Any(q=>Math.Abs(q.x-x)<.10*pitch&&q.y+.5*q.h-y>.14*pitch&&q.y+.5*q.h-y<.31*pitch&&
                       q.text.Length>=4&&q.text==family.desc&&q.x+q.w<x+2.05*pitch)||
                   SarkazInventoryGrid.Obscured(x,y,t,local,pitch,buf,w,h))continue;
                try{
                    if(SarkazInventoryGrid.Matches(family,buf,w,h,x,y,pitch,true,true,true))
                        unresolved[slot]=family.name;
                }
                catch(Exception e)when(e is IOException or UnauthorizedAccessException or NotSupportedException or FormatException){}
                continue;
            }
            if(RelicBridge.Tool(it)||(!mapped&&Name(t.text)!=Name(it.name))||
               !SarkazShelf.BookMatches(it,t,local,pitch)||
               SarkazInventoryGrid.Obscured(x,y,t,local,pitch,buf,w,h))continue;
            bool description=local.Any(q=>Math.Abs(q.x-x)<.014*w&&q.y+.5*q.h-y>.14*pitch&&
                q.y+.5*q.h-y<.35*pitch&&q.text.Length>=3);
            if(!description&&(GradeMap.Shared(GradeMap.Root(it.id))||!Letters(t))&&
               !OwnEffect(it,x,y,7))continue;
            try{
                if(!SarkazInventoryGrid.Matches(it,buf,w,h,x,y,pitch,true,false,true)&&
                   !(clipped&&moving&&description&&t.text==it.name&&Letters(t)&&OwnEffect(it,x,y,8)&&
                     FineInk(it,buf,w,h,x,y,pitch))){
                    // The small drawer repeats its icons along the footer.
                    // This exception requires all three: text crossing the
                    // main icon, a unique effect and a strict footer match.
                    if(moving||row!=0||t.text!=it.name||!Letters(t)||
                       !local.Any(q=>q.x>x-1.08*pitch&&q.x<x-.21*pitch&&q.x+q.w>x-.83*pitch&&
                           q.y+.5*q.h-y>.02*pitch&&q.y+.5*q.h-y<.65*pitch&&q.text.Length>=2)||
                       !OwnEffect(it,x,y,10)||!FooterIcon(it,c))continue;
                }
            }
            catch(Exception e)when(e is IOException or UnauthorizedAccessException or NotSupportedException or FormatException){continue;}
            if(!ids.Add(it.id))return true;
            cells.Add(slot,it);
        }
        // Extra layout paths are accepted only with independent positive
        // matches in separate columns. They cannot veto an unrelated page.
        if((pale||clipped)&&(cells.Count<2||cells.Keys.Select(s=>s%3).Distinct().Count()<2))return false;
        if(cells.Count>0){
            var ordered=cells.OrderBy(t=>t.Key).Select(t=>t.Value).ToArray();
            result=new HeldSheet(ordered,occupied.Count-ordered.Length){ReviewOnly=true,
                UnresolvedSeries=unresolved.Count==1?unresolved.Values.First():"",
                CroppedStatus=ordered.Select(t=>t.id).ToArray()};
        }
        return true;
    }
}
