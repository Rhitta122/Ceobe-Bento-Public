// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Kitchen;
using Bento.Strategy;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Tide;

// Read-only price evidence on a small, positively located in-stream shelf.
// Never converts an offer, a red sticker or a disappearing item to a trade.
internal static class CompactShelfReader {
    readonly record struct Cell(int X,int Y,string Caption,int Tag,bool Red){internal bool Reduced{get;init;}=false;}
    static string Key(string caption){
        if(caption.Length is <2 or >20)return "";
        return string.Concat(StallReader.StampScript(caption).Where(char.IsLetterOrDigit));
    }

    static bool Almost(string sample,string name){
        if(name.Length<4||sample.Length<3||Math.Abs(name.Length-sample.Length)>1)return false;
        int at=0;
        while(at<Math.Min(name.Length,sample.Length)&&name[at]==sample[at])at++;
        if(at==Math.Min(name.Length,sample.Length))return true;
        return name.Length==sample.Length?name.AsSpan(at+1).SequenceEqual(sample.AsSpan(at+1)):
            name.Length>sample.Length?name.AsSpan(at+1).SequenceEqual(sample.AsSpan(at)):
            name.AsSpan(at).SequenceEqual(sample.AsSpan(at+1));
    }

    // A profession book can share almost its entire cover with eleven
    // others. Register a small reference against this frame, then check the
    // imprint and badge separately. Art can veto a name, never invent it.
    sealed class Cover {
        const int Size=180;
        public readonly float[] Fine=new float[Size*Size],Soft=new float[Size*Size];
        public Cover(BitmapSource image){
            int w=image.PixelWidth,h=image.PixelHeight;
            var data=new byte[w*h*4];image.CopyPixels(data,w*4,0);
            var sums=new double[(Size+1)*(Size+1)];
            int dx=Size/2-w/2,dy=Size/2-h/2;
            bool premultiplied=image.Format==PixelFormats.Pbgra32;
            const int stride=Size+1;
            for(int y=0;y<Size;y++){
                double row=0;
                for(int x=0;x<Size;x++){
                    double light=16;
                    if(x>=dx&&x<dx+w&&y>=dy&&y<dy+h){
                        int j=4*((y-dy)*w+x-dx);
                        double alpha=data[j+3]/255d;
                        light=(.114*data[j]+.587*data[j+1]+.299*data[j+2])*(premultiplied?1:alpha)+16*(1-alpha);
                    }
                    row+=light;
                    int a=(y+1)*stride+x+1;
                    sums[a]=sums[a-stride]+row;
                }
            }
            // The local icon is larger and sharper than video. Integrate
            // over a small patch to avoid comparing individual JPEG pixels.
            void Filter(float[] values,int radius){
                for(int y=0;y<Size;y++)for(int x=0;x<Size;x++){
                    int x0=Math.Max(0,x-radius),x1=Math.Min(Size,x+radius+1);
                    int y0=Math.Max(0,y-radius),y1=Math.Min(Size,y+radius+1);
                    values[y*Size+x]=(float)((sums[y1*stride+x1]+sums[y0*stride+x0]-
                    sums[y0*stride+x1]-sums[y1*stride+x0])/((x1-x0)*(y1-y0)));
                }
            }
            Filter(Fine,2);Filter(Soft,4);
        }
    }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BitmapSource,Cover> localArt=new();
    static bool CoverAgrees(Item item,Cell cell,byte[] buf,int w,int h,double s,bool weakText){
        bool book=item.name.Length>3&&item.name[2]=='-'&&
            item.name[..2] is "残弩" or "断杖" or "铁卫" or "折戟" or "锈刃" or "医者" or "支柱" or "钝爪";
        bool pair=item.name.Contains("协议-")&&!item.name.StartsWith("解约协议",StringComparison.Ordinal);
        bool scroll=item.name.StartsWith("论断：",StringComparison.Ordinal);
        if(!book&&!pair&&!scroll&&!weakText)return true;
        BitmapSource? icon;
        try{icon=IconLibrary.LocalImage(Path.Combine(CatalogIcons.Folder(4),GradeMap.Root(item.id)+".png"));}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException or NotSupportedException or FormatException){return false;}
        if(icon==null||icon.PixelWidth is <20 or >180||icon.PixelHeight is <20 or >180||
           (icon.Format!=PixelFormats.Pbgra32&&icon.Format!=PixelFormats.Bgra32))return false;
        var cover=localArt.GetValue(icon,source=>new Cover(source));
        var reference=cover.Fine;
        double L(int i)=>.114*buf[i]+.587*buf[i+1]+.299*buf[i+2];
        double Sample(double x,double y){
            int i=(int)x,j=(int)y;
            if(i<0||j<0||i>=w-1||j>=h-1)return 0;
            int pos=(j*w+i)*4,lower=pos+4*w;
            double u=x-i,v=y-j;
            return (1-v)*((1-u)*L(pos)+u*L(pos+4))+v*((1-u)*L(lower)+u*L(lower+4));
        }
        (double match,double error) Score(double dx,double dy,double span,int left,int top,int right,int bottom,int step){
            double u=0,v=0,uu=0,vv=0,uv=0,err=0;
            int n=0;
            double cx=cell.X+(86+dx)*s,cy=cell.Y+(80+dy)*s,k=span*s/180;
            for(int y=top;y<bottom;y+=step)for(int x=left;x<right;x+=step){
                double a=reference[y*180+x],b=Sample(cx+(x-89.5)*k,cy+(y-89.5)*k);
                n++;u+=a;v+=b;uu+=a*a;vv+=b*b;uv+=a*b;err+=Math.Abs(a-b);
            }
            double sq=(uu*n-u*u)*(vv*n-v*v);
            return(sq<=0?0:(uv*n-u*v)/Math.Sqrt(sq),err/n);
        }
        double best=-1,ax=0,ay=0,mag=100;
        for(int pass=0;pass<2;pass++){
            double x0=ax,y0=ay,scale=mag;
            int radius=pass==0?3:2;
            double step=pass==0?2:.5;
            for(int i=-1;i<=1;i++){
                LiveFrameDeadline.CheckActive();
                double z=scale+i*(pass==0?4:2);
                for(int j=-radius;j<=radius;j++)for(int k=-radius;k<=radius;k++){
                    double dx=x0+j*step,dy=y0+k*step;
                    var rank=Score(dx,dy,z,6,6,178,178,10);
                    if(rank.match>best&&rank.error<30){best=rank.match;ax=dx;ay=dy;mag=z;}
                }
            }
        }
        if(best<.80)return false;
        if(weakText){
            var full=Score(ax,ay,mag,6,6,178,178,5);
            if(full.match<.94||full.error>14)return false;
        }
        if(!book&&!pair&&!scroll)return true;
        bool DetailMatches(){
        if(book){
            var seal=Score(ax,ay,mag,89,26,127,57,3);
            var badge=Score(ax,ay,mag,64,75,111,111,3);
            return seal.match>=.89&&seal.error<14&&badge.match>=.91&&badge.error<16;
        }
        if(pair){
            var badge=Score(ax,ay,mag,67,88,107,125,3);
            var top=Score(ax,ay,mag,82,19,131,76,3);
            return badge.match>=.93&&badge.error<13&&top.match>=.84&&top.error<16;
        }
        var glyph=Score(ax,ay,mag,65,66,112,116,3);
        return glyph.match>=.89&&glyph.error<20;
        }
        if(DetailMatches())return true;
        // A heavily compressed stream may have lost fine edges. Re-use
        // the same pose; only allow a softer model if it fits better.
        reference=cover.Soft;
        var soft=Score(ax,ay,mag,6,6,178,178,10);
        return soft.match>best&&DetailMatches();
    }
    // A differently exposed text strip can generate a search candidate.
    // Only the correctly aligned, strictly matching local art may confirm it.
    static Item? Identify(Cell cell,string[] words,byte[] buf,int w,int h,double s){
        var names=words.Prepend(cell.Caption).Select(Key).Where(t=>t.Length>=2).ToArray();
        if(names.Length==0)return null;
        var exact=Catalog.Items.Where(t=>names.Contains(string.Concat(t.name.Where(char.IsLetterOrDigit)))).ToArray();
        if(exact.Length>1)return null;
        bool match=exact.Length==1;
        var options=match?exact:Catalog.Items.Where(t=>t.type=="收藏品"&&
            names.Count(a=>Almost(a,string.Concat(t.name.Where(char.IsLetterOrDigit))))>=2).Take(5).ToArray();
        bool weakText=options.Length==0;
        if(weakText){
            // When only one reading is one edit away, require a second
            // reading to preserve two ordered glyphs. Never resolve a tie
            // or distinguish a series by its shared cover on this path.
            if(names.Length<2)return null;
            options=Catalog.Items.Where(t=>t.type=="收藏品"&&
                names.Any(v=>Almost(v,string.Concat(t.name.Where(char.IsLetterOrDigit))))).Take(2).ToArray();
            if(options.Length!=1)return null;
            string target=options[0].name;
            if(!target.All(char.IsLetter)||target.Length<4||target.Distinct().Count()<4)return null;
            bool Supports(string text){
                for(int j=0;j<text.Length-1;j++){
                    int p=target.IndexOf(text[j]);
                    if(p<0)continue;
                    for(int k=j+1;k<text.Length;k++)
                        if(text[k]!=text[j]&&target.IndexOf(text[k],p+1)>=0)return true;
                }
                return false;
            }
            if(names.Count(Supports)<2)return null;
        }
        if(options.Length is 0 or >4)return null;
        Item? picked=null;
        foreach(var it in options){
            if(it.type!="收藏品"||RelicBridge.Tool(it)||GradeMap.Shared(GradeMap.Root(it.id)))continue;
            if(!match&&(it.name.Any(a=>a is 'α' or 'β' or 'γ')||it.name.Any(char.IsDigit)))continue;
            if(!SarkazInventoryGrid.Matches(it,buf,w,h,cell.X+(int)Math.Round(151*s),
                cell.Y+(int)Math.Round(40*s),138*s,true,true,false))continue;
            if(!CoverAgrees(it,cell,buf,w,h,s,weakText))continue;
            if(picked!=null)return null;
            picked=it;
        }
        return picked;
    }

    // Detect the currency triangle BEFORE segmenting digits to prevent
    // mistaking a low-contrast two-digit tag for the final digit alone.
    static Cell? Plate(byte[] buf,int w,int h,int x,int y,double s,string original){
        int D(double n)=>(int)Math.Round(n*s);
        int edge=x+D(172),axis=y+D(157);
        if(edge-D(118)<0||edge+3>w||axis-D(20)<0||axis+D(20)>=h)return null;
        int Index(int px,int py)=>4*((axis+D(py))*w+edge+D(px));
        int tint=0;
        for(int py=-14;py<=14;py+=2)for(int px=-90;px<=0;px+=2){
            int o=Index(px,py);
            if(buf[o+2]>=45&&buf[o+2]-buf[o+1]>25&&buf[o+2]-buf[o]>21)tint++;
        }
        if(tint is >=65 and <165)return null;
        bool red=tint>=165;
        (int inside,int outside) Tri(int unit,bool mint=false){
            int inside=0,outside=0;
            for(int py=-12;py<=12;py+=2)for(int px=-16;px<=16;px+=2){
                int o=Index(px-unit,py);int b=buf[o],g=buf[o+1],r=buf[o+2];
                bool mark=red&&!mint?g is >=72 and <=158&&Math.Abs(g-b)<28&&Math.Abs(g-r)<35:
                    g>=101&&g-r>35&&g>b&&b-r>18;
                if(Math.Abs(px)<.54*py+8&&mark)inside++;
                if(Math.Abs(px)>.59*py+11&&!mark)outside++;
            }
            return(inside,outside);
        }
        // A reduced label consists of three independent marks: a mint
        // currency triangle, a dim old amount with a narrow strike through
        // its centre, and one *separate* right-hand price. A bright line
        // across a normal two-digit amount is not sufficient.
        bool Reduced(int unit){
            var sign=Tri(unit,true);
            if(sign.inside<74||sign.outside<63)return false;
            int first=unit-26,last=29;
            int path=0,total=first-last;
            for(int py=-4;py<=4;py++){
                int count=0;
                for(int px=first;px>last;px--){
                    int o=Index(-px,py);
                    int g=buf[o+1],r=buf[o+2],b=buf[o];
                    if(g>=76&&g<=190&&Math.Abs(g-r)<63&&
                       g-Math.Min(buf[Index(-px,py-5)+1],buf[Index(-px,py+5)+1])>=24&&
                       Math.Min(r,Math.Min(g,b))>=51)count++;
                }
                path=Math.Max(path,count);
            }
            if(path<.78*total)return false;
            int ink=0,bright=0;
            for(int py=-13;py<=13;py++)for(int px=first;px>last;px--){
                if(Math.Abs(py)<5)continue;
                int o=Index(-px,py);
                int low=Math.Min(buf[o],Math.Min(buf[o+1],buf[o+2]));
                if(low>135)bright++;
                if(low is >=40 and <=115)ink++;
            }
            if(bright>=6||ink<total)return false;
            // The unit digit under the strike must have its own upper
            // and lower strokes. A covered leading digit and a line over
            // the price can otherwise turn a double into a single.
            for(int side=-1;side<=1;side+=2){
                int lines=0;
                for(int j=5;j<=13;j++){
                    int lo=255,hi=0;
                    for(int dx=29;dx<=44;dx++){
                        int o=Index(-dx,side*j);
                        int v=Math.Min(buf[o],Math.Min(buf[o+1],buf[o+2]));
                        lo=Math.Min(lo,v);hi=Math.Max(hi,v);
                    }
                    if(hi-lo>=18)lines++;
                }
                if(lines<2)return false;
            }
            return true;
        }
        bool reduced=Reduced(80)||Reduced(98);
        var one=Tri(48);var two=Tri(67);
        bool multi=!reduced&&two.inside>one.inside;var tri=multi?two:one;
        if(reduced){
            if(one.inside>=52||axis-D(35)<0)return null;
            // Test the tray above the line as well. The mint sign can
            // survive on a red tray, but a red strip over green cannot
            // establish affordability in either direction.
            int backing=0;
            for(int py=-34;py<=-18;py+=2)for(int px=-88;px<=-7;px+=2){
                int o=Index(px,py);
                if(buf[o+2]>=32&&buf[o+2]-buf[o+1]>13&&buf[o+2]-buf[o]>16)backing++;
            }
            if(red?backing<42:backing>75)return null;
        }else if(tri.inside<52||tri.outside<60||Math.Abs(one.inside-two.inside)<32)return null;
        int top=axis-D(17),left=edge-D(multi?47:reduced?26:28);
        int wide=edge-left+3,tall=D(17)*2+1;
        int tag=0,hits=0,need=3;
        var rect=new Int32Rect(0,0,wide,tall);
        var mask=new byte[wide*tall*4];
        // Evaluate the original contrast steps first. Only a faint red
        // sticker with two structurally valid matches gets a finer scan.
        for(int probe=0;probe<(red&&!reduced?15:8);probe++){
            if(probe==8){
                if(hits!=2||tag%10 is 3 or 5)break;
                need=5;
            }
            int level=reduced?125+9*probe:!red?110+10*probe:probe<8?53+4*probe:55+4*(probe-8);
            LiveFrameDeadline.CheckActive();
            for(int j=0;j<tall;j++)for(int i=0;i<wide;i++){
                int q=4*(j*wide+i),o=4*((top+j)*w+left+i);
                mask[q]=mask[q+1]=mask[q+2]=(byte)(Math.Min(buf[o],Math.Min(buf[o+1],buf[o+2]))>=level?255:0);
                mask[q+3]=255;
            }
            var letters=BitmapSource.Create(wide,tall,96,96,PixelFormats.Bgra32,null,mask,4*wide);
            if(TillDigits.Read(letters,rect,2) is not int n||n<=0||multi!=(n>=10))continue;
            if(tag!=0&&tag!=n)return null;
            tag=n;
            if(SarkazVendor.CompactDigits(mask,wide,tall,s,edge-left,n))hits++;
        }
        if(tag==0||hits<(tag%10 is 3 or 5?5:need))return null;
        return new Cell(x,y,original,tag,red){Reduced=reduced};
    }
    // Only a positively identified inset may use this pass. Re-read the
    // physical tag when the ordinary reader has a name but no usable price.
    // Never carry a value across frames or extrapolate from the old price.
    internal static async System.Threading.Tasks.Task<Stall> CheckMarked(CroppedBitmap view,Box[] words,Stall stock){
        if(!Catalog.Sarkaz||view.PixelWidth<960||view.PixelWidth>1664||
            stock.Rows.Length is <3 or >12||stock.MaskedOffers.Length!=0||
            stock.PendingLabels.Length!=0||stock.RedLabels.Length!=0||stock.Detail||
            stock.Confirmation!=null||stock.Mechanic!=null||stock.SellNotice!=null||
            stock.Rows.Count(t=>!t.Sold&&t.Price==null&&t.Item.type=="收藏品")!=1||
            stock.Rows.Count(t=>!t.Sold&&t.Price is >0 and <=99)<2||
            stock.Rows.Select(t=>t.Item.id).Distinct().Count()!=stock.Rows.Length)return stock;
        var strong=new HashSet<string>(StringComparer.Ordinal);
        var again=await ReadCore(view,words,strong).ConfigureAwait(false);
        LiveFrameDeadline.CheckActive();
        if(again==null||!Catalog.Sarkaz||again.RedLabels.Length!=0)return stock;
        int support=0,index=-1;Slot? patch=null;
        foreach(var match in again.PendingLabels){
            int i=Array.FindIndex(stock.Rows,t=>t.Item.id==match.Item.id);
            if(i<0||stock.Rows[i].Sold)return stock;
            if(stock.Rows[i].Price is {} first){
                if(first!=match.Price)return stock;
                support++;
            }else{
                if(patch!=null||!strong.Contains(match.Item.id))return stock;
                index=i;patch=match;
            }
        }
        if(index<0||support<2||patch==null)return stock;
        var rows=stock.Rows.ToArray();
        rows[index]=rows[index] with{Price=patch.Price};
        return stock with{Rows=rows};
    }

    internal static System.Threading.Tasks.Task<Stall?> Read(CroppedBitmap view,Box[] boxes)=>ReadCore(view,boxes,null);
    static async System.Threading.Tasks.Task<Stall?> ReadCore(CroppedBitmap view,Box[] boxes,HashSet<string>? marked){
        int w=view.PixelWidth,h=view.PixelHeight;
        if(!Catalog.Sarkaz||w<800||w>1664||Math.Abs(w/(double)h-16d/9)>.033||
           SarkazVendor.LayerChange(view))return null;
        double s=w/1280d;
        var off=view.SourceRect;
        int R(double a)=>(int)Math.Round(a);
        double C(Box t)=>t.y+t.h*.5;
        var cues=boxes.Select(t=>(col:R(((t.x-off.X)/s-418)/206),x:(t.x-off.X)/s,y:(C(t)-off.Y)/s,box:t))
            .Where(a=>a.col is >=0 and <4&&Math.Abs(a.x-418-206*a.col)<26&&a.y is >=146 and <=457&&
                a.box.h/s is >=10 and <=34&&a.box.w/s<195&&a.box.text.Count(q=>q is >='一' and <='龥')>=2).ToArray();
        if(cues.Length is <2 or >20)return null;
        var votes=cues.Select(a=>cues.Where(b=>Math.Abs(a.y-b.y)<10).ToArray())
            .OrderByDescending(g=>g.Select(x=>x.col).Distinct().Count()).First();
        if(votes.Select(a=>a.col).Distinct().Count()<2)return null;
        // Infer the scroll offset from several aligned labels, including a
        // lower row when the first row is an investment counter or a coupon.
        var piv=votes.Select(a=>a.y).OrderBy(a=>a).ToArray();
        double first=piv[piv.Length/2];if(first>355)first-=211;
        if(first<145||first>344)return null;
        // The title block and price sit in the same shop column. A few
        // pixels of horizontal offset survive normalisation on some layouts.
        var starts=cues.Where(a=>Math.Abs(a.y-first)<8||Math.Abs(a.y-first-211)<8)
            .Select(a=>(a.col,left:a.x-418-206*a.col)).Where(a=>Math.Abs(a.left)<=11).ToArray();
        var offsets=starts.Select(a=>a.left).OrderBy(t=>t).ToArray();
        double shift=offsets.Length==0?0:offsets[offsets.Length/2];
        if(Math.Abs(shift)<2||starts.Where(a=>Math.Abs(a.left-shift)<3)
                .Select(a=>a.col).Distinct().Count()<2)shift=0;
        int dx=R(shift*s);
        var bgr=new byte[w*h*4];view.CopyPixels(bgr,w*4,0);
        var cells=new List<Cell>();
        for(int row=0;row<2;row++){
            double aim=first+211*row;
            if(aim>456)break;
            var yvals=cues.Where(b=>Math.Abs(b.y-aim)<8).Select(b=>b.y).OrderBy(b=>b).ToArray();
            // The other aligned row can supply a crop, never a caption or price.
            int y=R((yvals.Length==0?aim:yvals[yvals.Length/2])*s);
            for(int col=0;col<4;col++){
                int x=R((418+206*col)*s)+dx;
                string caption=string.Concat(boxes.Where(t=>Math.Abs(C(t)-off.Y-y)<10*s&&t.x>off.X+x-16*s&&
                    t.x<off.X+x+166*s&&t.w<206*s).OrderBy(t=>t.x).Select(t=>t.text));
                Cell? plate=Plate(bgr,w,h,x,y,s,caption);
                if(plate==null){
                    // Label centres from the window OCR are rounded. Retry
                    // just the two neighbouring axes. Do not prefer a price
                    // if any of the accepted variants disagree.
                    Cell? before=Plate(bgr,w,h,x,y-1,s,caption);
                    Cell? after=Plate(bgr,w,h,x,y+1,s,caption);
                    if(before!=null&&after!=null&&(before.Value.Tag!=after.Value.Tag||
                       before.Value.Red!=after.Value.Red))continue;
                    plate=before??after;
                    if(plate is Cell offset)plate=offset with{Y=y};
                }
                if(plate is Cell hit)cells.Add(hit);
            }
        }
        if(cells.Count<2||cells.Select(t=>t.X).Distinct().Count()<2)return null;
        int Luma(int x,int y){
            int i=(y*w+x)*4;
            return Math.Min(bgr[i],Math.Min(bgr[i+1],bgr[i+2]));
        }
        int Sample(double px,double py){
            int x=(int)px,y=(int)py;
            if(x<0||x>=w-1||y<0||y>=h-1)return 0;
            px-=x;py-=y;
            return R((1-py)*((1-px)*Luma(x,y)+px*Luma(x+1,y))+py*((1-px)*Luma(x,y+1)+px*Luma(x+1,y+1)));
        }
        const int cw=696,ch=122,views=4;
        int pw=cw*2,lines=(cells.Count+1)/2,ph=ch*lines*views;
        var dst=new byte[pw*ph];Array.Fill(dst,(byte)255);
        for(int i=0;i<cells.Count;i++){
            LiveFrameDeadline.CheckActive();
            int x=cells[i].X,y=cells[i].Y,edge=x+R(s*172),axis=y+R(s*157);
            for(int ver=0;ver<views;ver++){
                int u=9+(i%2)*cw,v=(i/2+lines*ver)*ch+60;
                for(int j=-38;j<=38;j++)for(int k=0;k<504;k++){
                    double a=x+(k-14)*s/(ver==3?2.60:2.72),b=y+(j+(ver==2?.7:0))*s/(ver==3?2.60:2.72);
                    int lum=Sample(a,b);
                    if(ver==3){
                        int mean=(Sample(a-1,b)+Sample(a+1,b)+Sample(a,b-1)+Sample(a,b+1))/4;
                        lum=2*lum-mean;
                    }
                    dst[(v+j)*pw+u+k]=(byte)(255-Math.Clamp((lum-(ver==0?45:ver==1?87:68))*(ver==0?2:ver==1?4:5),0,255));
                }
                if(ver>=2&&!cells[i].Reduced)continue;
                for(int j=-43;j<=43;j++)for(int k=0;k<132;k++){
                    if(cells[i].Reduced&&k<58)continue;
                    int lum=Sample(edge+(k-120)*s/2.4,axis+j*s/2.4);
                    dst[(v+j)*pw+u+532+k]=(byte)(255-Math.Clamp((lum-(cells[i].Reduced?94+ver*17:ver==0?40:62))*(ver==0?4:6),0,255));
                }
            }
        }
        var flat=BitmapSource.Create(pw,ph,96,96,PixelFormats.Gray8,null,dst,pw);flat.Freeze();
        var strip=await SarkazVendor.ReadStrip(flat).ConfigureAwait(false);
        if(strip==null||!Catalog.Sarkaz)return null;
        var normal=new List<Slot>();var red=new List<Slot>();
        var confirmedColumns=new HashSet<int>();
        var distinct=new HashSet<string>(StringComparer.Ordinal);
        for(int i=0;i<cells.Count;i++){
            var cell=cells[i];var titles=new string[views];bool number=false,conflict=false;
            for(int ver=0;ver<views;ver++){
                int x=i%2*cw,y=(i/2+ver*lines)*ch;
                var group=strip.Where(t=>t.x>=x&&t.x<x+cw&&C(t)>=y&&C(t)<y+ch).OrderBy(t=>t.x).ToArray();
                titles[ver]=string.Concat(group.Where(t=>t.x<x+524).Select(t=>t.text));
                string amount=string.Concat(group.Where(t=>t.x>=x+524).Select(t=>t.text)).Trim();
                if(amount.Length is 1 or 2&&amount.All(a=>a is >='0' and <='9')&&int.TryParse(amount,out int shown)){
                    if(shown==cell.Tag)number=true;
                    else if(shown>=10||cell.Tag<10)conflict=true;
                }
            }
            if(conflict||((cell.Tag%10 is 3 or 5)&&!number))continue;
            var item=Identify(cell,titles,bgr,w,h,s);
            if(item==null)continue;
            if(!distinct.Add(item.id))return null;
            if(marked!=null&&cell.Reduced&&number&&!cell.Red&&cell.Tag is >=1 and <10&&
                titles.Prepend(cell.Caption).Count(a=>Key(a)==Key(item.name))>=2)
                marked.Add(item.id);
            confirmedColumns.Add(cell.X);
            (cell.Red?red:normal).Add(new Slot(item,cell.Tag));
        }
        if(distinct.Count<2||confirmedColumns.Count<2)return null;
        return new Stall(Array.Empty<Slot>(),null){Framed=true,TabObscured=true,
            PendingLabels=normal.ToArray(),RedLabels=red.ToArray()};
    }
}
