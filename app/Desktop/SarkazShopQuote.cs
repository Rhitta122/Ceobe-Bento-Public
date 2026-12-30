// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Bento.Strategy;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Tide;

// Call only with the words read from this exact frame. No history, wallet, ledger or input events.
internal static class SarkazShopQuote
{
    const string Amount=@"[^0-9一二三四五六七八九十\s+-]?([1-9][0-9]?)";
    static readonly Regex Buy=new(@"^是否消耗"+Amount+@"购买(.{2,15})[?？]$",RegexOptions.CultureInvariant);
    static readonly Regex Sell=new(@"^是否以"+Amount+@"的价格出售(.{2,15})[?？]$",RegexOptions.CultureInvariant);
    static readonly Regex Product=new(@"^[\p{IsCJKUnifiedIdeographs}A-Za-z0-9：:·《》“”「」\-]{2,15}$",RegexOptions.CultureInvariant);
    static string Name(string text)=>text.Replace('．','·').Replace('.','·').Replace('-','·').Replace(':','：');

    // Veto only. Neither name can be promoted to an offer by this check.
    // ReadCore already isolated and folded the question row. A complete
    // different catalog name cannot be rescued by matching price pixels.
    internal static bool ConflictingQuestion(string prompt,string heading){
        if(prompt.Length is <4 or >120)return false;
        int at=prompt.LastIndexOf("购买",StringComparison.Ordinal);
        if(at<0)return false;
        string asked=Name(prompt[(at+2)..].TrimEnd('?','？'));
        if(asked.Length is <2 or >24 || asked==Name(RelicNames.Fold(heading)))return false;
        return Catalog.Items.Any(t=>t.type=="收藏品"&&Name(RelicNames.Fold(t.name))==asked);
    }

    // A catalogued compound title may have a merged middle dot in the
    // question. Permit a single OCR error around the separator, or a similar
    // dash plus one lost final Han glyph. Both painted strings must match.
    static bool ConfirmJoined(string a,string b){
        int dot=a.IndexOf('·');
        if(a.Length is <6 or >13||dot<2||dot>a.Length-3||dot!=a.LastIndexOf('·')||
           !a.Where(c=>c!='·').All(c=>c>='\u4e00'&&c<='\u9fff')||
           !Catalog.Items.Any(t=>t.type=="收藏品"&&Name(t.name)==a)||
           Catalog.Items.Any(t=>t.type=="收藏品"&&Name(t.name)==b))return false;
        var plain=a.Remove(dot,1);
        if(b.Length==plain.Length&&plain.Where((c,j)=>c!=b[j]).Count()==1&&
           b[dot]!=plain[dot]&&b[dot] is >='\u4e00' and <='\u9fff')return true;
        return b.Length==a.Length-1&&b[dot]=='一'&&a[..dot]==b[..dot]&&a[(dot+1)..^1]==b[(dot+1)..];
    }

    internal sealed record Offer(string Title,int Price,bool Sell,bool Short){
        internal string Description=>"行商 · "+(Sell?"出售报价":"购买报价")+" · "+Title+" "+Price+" 源石锭"+
            (Short?" · 源石锭不足":"")+" · 仅供核对";
    }

    internal static bool TryRead(BitmapSource image,Box[] words,out string notice){
        var ok=TryOffer(image,words,out var offer);
        notice=offer?.Description??"";
        return ok;
    }

    // Run for a recovered quote AND for the older full-detail branch. The
    // latter can read "1" after the right-hand digit of "12" was covered.
    internal static Stall? Verify(BitmapSource image,Box[] words,Stall? prior){
        if(!Catalog.Sarkaz||prior is {Detail:false})return prior;
        Stall Notice(string message)=>new Stall(Array.Empty<Slot>(),null){SellNotice=message};
        const string pending="行商 · 价格待核 · 请露出完整的价格和确认按钮";
        if(image.Format!=PixelFormats.Bgra32&&words.Length>=5&&
           (prior!=null||words.Any(b=>b.text.StartsWith("是否",StringComparison.Ordinal)))){
            image=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        }
        if(!TryOffer(image,words,out var offer)||offer==null){
            if(prior==null)return null;
            // A fully read name is still an identifiable item. Re-check the
            // price region even if the merchant's label was lost to a crop.
            if(prior.Rows.Length==1&&prior.Rows[0].Price is int price&&
               price>0&&price<=99&&!prior.ButtonUnknown&&
               CheckLegacy(image,prior.Short,price)){
                if(words.Any(t=>t.text=="确认购买")&&words.Any(t=>t.text.Contains("是否消耗"))&&
                   words.Any(t=>t.text=="算了")&&!words.Any(t=>t.text.Contains("出售")||t.text.Contains("售出")))
                    return prior with{Confirmation=new Offer(prior.Rows[0].Item.name,price,false,prior.Short).Description};
                return prior;
            }
            return Notice(pending);
        }
        if(offer.Sell||prior==null)return Notice(offer.Description);
        if(prior.Rows.Length!=1||Name(prior.Rows[0].Item.name)!=offer.Title||
           prior.Rows[0].Price is int amount&&amount!=offer.Price)return Notice(pending);
        // No inventory, transaction, receipt or wallet is inferred. Keep a
        // stronger existing veto, and never unlock an unknown action to buy.
        return prior with{
            Rows=new[]{prior.Rows[0] with{Price=offer.Price}},
            Short=prior.Short||offer.Short,
            ButtonUnknown=!offer.Short&&prior.ButtonUnknown,
            Confirmation=offer.Description
        };
    }

    static bool CheckLegacy(BitmapSource image,bool disabled,int amount){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(w<960||w>3840||h<540||h>2400||image.Format!=PixelFormats.Bgra32||Math.Abs(w/(double)h-16d/9)>.055)return false;
        double s=Math.Min(w/1280d,h/720d);
        var line=new Region(image,s,(w-1280*s)/2,(h-720*s)/2,464,417,1110,460);
        var band=line.Span(145);
        if(band.width<140||Math.Abs(464+band.center-800)>18)return false;
        return VerifyAmount(line,band.left,false,disabled,amount.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    static bool TryOffer(BitmapSource image,Box[] words,out Offer? offer)
    {
        offer=null;
        if(!Catalog.Sarkaz || image==null || words==null || words.Length is <5 or >600 ||
           image.Format!=PixelFormats.Bgra32)return false;
        int w=image.PixelWidth,h=image.PixelHeight;
        if(w<960||w>3840||h<540||h>2400)return false;
        double ratio=w/(double)h;
        if(ratio<1.57||ratio>2.34)return false;
        double scale=Math.Min(w/1280d,h/720d),ox=(w-1280*scale)/2,oy=(h-720*scale)/2;
        double X(Box b)=>(b.x-ox)/scale;
        double Y(Box b)=>(b.y+b.h*.5-oy)/scale;
        bool merchant=false,question=false;
        Box? action=null;
        foreach(var b in words){
            if(b==null||string.IsNullOrEmpty(b.text)||b.text.Length>300||b.w<=0||b.h<=0||
                !double.IsFinite(b.x+b.y+b.w+b.h))return false;
            if(b.x<w*.26 && Math.Abs(Y(b)-443)<16 && b.text.Contains("商人坎诺特"))merchant=true;
            if(b.text.StartsWith("是否",StringComparison.Ordinal)&&Math.Abs(Y(b)-438)<10&&X(b)>460)
                question=true;
            if(b.text is "确认购买" or "确认出售" || b.text.EndsWith("不足",StringComparison.Ordinal)){
                if(X(b)<895||X(b)>1025||Math.Abs(Y(b)-493)>8)continue;
                if(action!=null)return false;
                action=b;
            }
        }
        if(!merchant||!question||action==null)return false;
        bool sell=action.text=="确认出售",disabled=action.text.EndsWith("不足",StringComparison.Ordinal);
        // A success notification in the upper right can persist into the next
        // question. Never infer an action from it or count its number as money.
        foreach(var b in words){
            if(b.text.Contains("确认提取")||b.text.Contains("确认投资")||b.text.Contains("是否取走")||
               b.text.Contains("是否刷新")||b.text.Contains("确认招募")||b.text.Contains("正在提交")||
               b.text.Contains("批量出售")||b.text.Contains("竞拍")||b.text.Contains("拍卖"))return false;
            if(b!=action && (b.text.Contains("确认出售")||b.text.Contains("确认购买")))return false;
        }
        var row=words.Where(b=>X(b)>465&&X(b)<1110&&Math.Abs(Y(b)-438)<9).OrderBy(X).ToArray();
        if(row.Length is <1 or >6 || row.Any(b=>b.h/scale is <10 or >34))return false;
        for(int i=1;i<row.Length;i++){
            double gap=X(row[i])-X(row[i-1])-row[i-1].w/scale;
            if(gap< -4||gap>45)return false;
        }
        string q=string.Concat(row.Select(b=>b.text));
        if(q.Length>40)return false;
        var m=(sell?Sell:Buy).Match(q);
        if(!m.Success)return false;
        string digits=m.Groups[1].Value,title=Name(m.Groups[2].Value);
        if(!Product.IsMatch(title)||!title.Any(ch=>ch>='\u4e00'&&ch<='\u9fff')||
            title.Contains("投资")||title.Contains("提取"))return false;
        var headers=words.Where(b=>X(b)>440&&X(b)<550&&Math.Abs(Y(b)-177)<12).ToArray();
        if(headers.Length>1)return false;
        bool rescue=headers.Length==1&&Name(headers[0].text)!=title;
        if(rescue){
            if(sell||disabled||!ConfirmJoined(Name(headers[0].text),title))return false;
            title=Name(headers[0].text);
        }
        if(headers.Length==0 && (!words.Any(b=>b.text=="算了"&&Math.Abs(Y(b)-493)<9&&X(b)>550&&X(b)<632)
                                 || title.Length<2))return false;

        var merchantPlate=new Region(image,scale,.16*ox,oy,48,428,187,458);
        int white=0,tint=0;
        for(int y=0;y<merchantPlate.Height;y++)for(int x=0;x<merchantPlate.Width;x++){
            int p=merchantPlate.At(x,y);
            if(merchantPlate.Lum(x,y)>145)white++;
            tint+=merchantPlate.G(p)-merchantPlate.R(p);
        }
        int area=merchantPlate.Width*merchantPlate.Height;
        if(white<area*.075||white>area*.45||tint<area*6)return false;
        var button=new Region(image,scale,ox,oy,812,468,1086,518);
        double gr=0,gb=0;
        for(int y=8;y<40;y++)for(int x=10;x<100;x++){
            int p=button.At(x,y);
            gr+=button.G(p)-button.R(p);gb+=button.G(p)-button.B(p);
        }
        gr/=2880;gb/=2880;
        if(disabled ? (gr<14||gr>57||gb<2) : (gr<60||(sell?gb> -5:gb<10)))return false;
        var ink=button.Span(disabled?72:146);
        if(ink.width<(disabled?64:55)||Math.Abs(812+ink.center-984)>15)return false;
        var head=new Region(image,scale,ox,oy,458,158,800,199);
        var line=new Region(image,scale,ox,oy,464,417,1110,460);
        var top=head.Span(145);var bottom=line.Span(145);
        if(top.width<26||bottom.width<140||Math.Abs(464+bottom.center-800)>18)return false;
        double width=title.Sum(c=>c=='·'?8:c<128?11:20);
        double expected=width-(title.StartsWith("《")&&title.EndsWith("》")?20:0);
        if(Math.Abs(top.width-expected)>Math.Max(10,expected*.12))return false;
        // Use the nominal advance from the center. Bracket bearings move the first painted column.
        if(Math.Abs(812+ink.center-984-(458+top.center-width/2-497))>7)return false;
        if(Math.Abs(X(row[0])-(464+bottom.left))>8)return false;
        if(rescue){
            if(!RepeatInk(head,line,top.left,top.width,bottom.left+bottom.width))return false;
        }else if(!SameTitle(head,line,top.left,top.width,bottom.left+bottom.width,headers.Length==0))return false;
        if(!VerifyAmount(line,bottom.left,sell,disabled,digits))return false;
        offer=new Offer(title,int.Parse(digits,System.Globalization.CultureInfo.InvariantCulture),sell,disabled);
        return true;
    }

    // Compact unscaled sampling of three local regions, never a full-screen conversion.
    sealed class Region
    {
        readonly byte[] pixels;
        readonly int[] xs,ys;
        internal readonly int Width,Height;
        internal Region(BitmapSource image,double scale,double ox,double oy,int x,int y,int right,int bottom){
            Width=right-x;Height=bottom-y;
            int left=(int)(ox+x*scale),top=(int)(oy+y*scale);
            int width=(int)Math.Ceiling(ox+right*scale)-left,height=(int)Math.Ceiling(oy+bottom*scale)-top;
            pixels=new byte[width*height*4];
            image.CopyPixels(new Int32Rect(left,top,width,height),pixels,width*4,0);
            xs=new int[Width];ys=new int[Height];
            for(int i=0;i<Width;i++)xs[i]=4*((int)(ox+(x+i+.5)*scale)-left);
            for(int i=0;i<Height;i++)ys[i]=4*width*((int)(oy+(y+i+.5)*scale)-top);
        }
        internal int At(int x,int y)=>xs[x]+ys[y];
        internal int R(int p)=>pixels[p+2];
        internal int G(int p)=>pixels[p+1];
        internal int B(int p)=>pixels[p];
        internal int Lum(int x,int y){int p=At(x,y);return Math.Min(B(p),Math.Min(G(p),R(p)));}
        internal (int left,int width,double center) Span(int threshold){
            int l=Width,r=-1;
            for(int x=0;x<Width;x++){
                int n=0;
                for(int y=0;y<Height;y++)if(Lum(x,y)>threshold&&++n>=2){l=Math.Min(l,x);r=x;break;}
            }
            return (l,r-l+1,(r+l)*.5);
        }
    }

    static bool SameTitle(Region top,Region bottom,int start,int width,int end,bool missing){
        // Both strings are painted by the same UI. Never trust OCR-only identity when the
        // original title is gone, the crop is occluded or a shelf label showed through.
        double best=-1;
        int limit=missing?1:2;
        for(int dx=10;dx<=30;dx++){
            int x=end-width-dx;if(x<0)continue;
            for(int shift=0;shift<=5;shift++){
                double u=0,v=0,uu=0,vv=0,uv=0;int n=0;
                for(int i=0;i<width;i+=limit)for(int j=5;j<34;j+=limit){
                    int a=top.Lum(start+i,j),b=bottom.Lum(x+i,j+shift);
                    u+=a;v+=b;uu+=a*a;vv+=b*b;uv+=a*b;n++;
                }
                double d=(uu*n-u*u)*(vv*n-v*v);
                if(d>0)best=Math.Max(best,(uv*n-u*v)/Math.Sqrt(d));
            }
        }
        return best>=(missing?.79:.48);
    }

    // In the compact merchant layout, the question has slightly wider
    // characters than the header. Require the whole line and all six
    // horizontal regions to agree at one common scale and translation.
    static bool RepeatInk(Region head,Region line,int left,int width,int end){
        if(width<82||width>245)return false;
        for(int grow=(int)Math.Floor(width*.028);grow<=Math.Ceiling(width*.072);grow++){
            int total=width+grow;
            for(int dx=11;dx<=20;dx++)for(int dy=0;dy<=5;dy++){
                int x0=end-total-dx;if(x0<0)continue;
                double aa=0,bb=0,ab=0;
                bool valid=true;
                for(int k=0;k<6;k++){
                    double a=0,b=0,m=0;
                    for(int i=total*k/6;i<total*(k+1)/6;i++){
                        double pos=Math.Clamp((i+.5)*width/total-.5,0,width-1);
                        int u=(int)pos,v=Math.Min(width-1,u+1);double f=pos-u;
                        for(int y=5;y<34;y++){
                            int p=Math.Clamp(head.Lum(left+u,y)-90,0,150);
                            int q=Math.Clamp(head.Lum(left+v,y)-90,0,150);
                            double h=p+(q-p)*f,j=Math.Clamp(line.Lum(x0+i,y+dy)-90,0,150);
                            a+=h*h;b+=j*j;m+=h*j;
                        }
                    }
                    if(Math.Min(a,b)<160000||m<.78*Math.Sqrt(a*b)){valid=false;break;}
                    aa+=a;bb+=b;ab+=m;
                }
                if(valid&&ab>=.82*Math.Sqrt(aa*bb))return true;
            }
        }
        return false;
    }

    static bool VerifyAmount(Region line,int left,bool sell,bool disabled,string digits){
        int triangle=left+(sell?62:82),n=0;
        // Require the green currency icon between the question prefix and the price.
        int x0=line.Width,x1=-1;
        for(int x=triangle-5;x<triangle+32;x++){
            if(x<0||x>=line.Width)return false;
            int c=0;
            for(int y=4;y<37;y++){
                int i=line.At(x,y);
                if(line.G(i)-line.R(i)>55){c++;n++;}
            }
            if(c>=2){if(x1>=0&&x-x1>3)break;x0=Math.Min(x0,x);x1=x;}
        }
        if(n<180||x1-x0<19||x1-x0>30||Math.Abs(x0-triangle)>6)return false;
        return MatchDigits(line,x1+2,disabled,digits);
    }
    // Compare the colored price ink to all ten numerals. Build only on a plausible offer.
    const int GlyphW=12,GlyphH=18;
    static readonly Lazy<List<(int digit,bool[] shape)>> Shapes=new(Build);
    static List<(int,bool[])> Build(){
        var list=new List<(int,bool[])>();
        // Generic proportional strokes for all ten figures. This avoids loading
        // fonts or reading any resource file on the capture thread.
        var strokes=new int[][]{
            new[]{5,1,2,2,1,5,1,11,2,14,5,15,8,14,9,11,9,5,8,2,5,1},
            new[]{2,4,5,1,5,15,1,15,9,15},
            new[]{1,3,3,1,7,1,9,3,9,6,7,9,1,15,9,15},
            new[]{1,2,4,1,7,1,9,3,9,5,7,7,4,8,7,8,9,10,9,13,7,15,3,15,1,14},
            new[]{7,15,7,1,1,10,9,10},
            new[]{9,1,2,1,2,7,4,6,7,6,9,9,9,12,7,15,2,15,1,14},
            new[]{9,2,7,1,4,1,2,3,1,7,1,12,3,15,7,15,9,12,9,9,7,7,4,7,1,9},
            new[]{1,1,9,1,3,15},
            new[]{5,8,2,6,1,4,2,2,4,1,6,1,8,2,9,4,8,6,5,8,2,9,1,11,1,13,3,15,7,15,9,13,9,11,8,9,5,8},
            new[]{1,14,3,15,6,15,8,13,9,9,9,4,7,1,3,1,1,4,1,7,3,9,6,9,9,7}
        };
        for(int n=0;n<strokes.Length;n++)
        foreach(double radius in new[]{1.0,1.4,1.8}){
            var points=strokes[n];
            var mask=new bool[GlyphW*GlyphH];
            for(int y=0;y<GlyphH;y++)for(int x=0;x<GlyphW;x++){
                double u=(x+.5)*(8+2*radius)/GlyphW+1-radius;
                double v=(y+.5)*(14+2*radius)/GlyphH+1-radius;
                for(int j=2;j<points.Length;j+=2){
                    double dx=points[j]-points[j-2],dy=points[j+1]-points[j-1];
                    double px=u-points[j-2],py=v-points[j-1];
                    double t=Math.Clamp((dx*px+dy*py)/(dx*dx+dy*dy),0,1);
                    px-=t*dx;py-=t*dy;
                    if(px*px+py*py<=radius*radius){mask[y*GlyphW+x]=true;break;}
                }
            }
            list.Add((n,mask));
        }
        return list;
    }
    static bool MatchDigits(Region line,int first,bool red,string digits){
        if(first+35>=line.Width)return false;
        int Color(int x,int y){
            int p=line.At(x,y);
            return red?line.R(p)-line.G(p):line.G(p)-line.R(p);
        }
        int threshold=red?38:55;
        var spans=new List<(int left,int width)>();
        int start=-1;
        for(int x=first;x<first+35;x++){
            int n=0;
            for(int y=4;y<36;y++)if(Color(x,y)>threshold)n++;
            if(n>=2){if(start<0)start=x;}
            else if(start>=0){spans.Add((start,x-start));start=-1;}
        }
        if(start>=0||spans.Count!=digits.Length||spans[0].left-first is <0 or >10)return false;
        // Bound the entire price between the currency triangle and the first
        // white character of the action. A clipped suffix can fool both OCR and
        // a shape check of just the surviving leading digit.
        int end=spans[^1].left+spans[^1].width;
        int gap=0;
        for(;gap<=11 && end+gap<line.Width;gap++){
            int ink=0;
            for(int y=4;y<36;y++)if(line.Lum(end+gap,y)>145)ink++;
            if(ink>=2)break;
        }
        if(gap is <2 or >11 ||end+gap>=line.Width)return false;
        if(spans.Count==2 && spans[1].left-spans[0].left-spans[0].width>6)return false;
        for(int i=0;i<digits.Length;i++){
            var (l,w)=spans[i];int t=36,b=0;
            for(int x=l;x<l+w;x++)for(int y=4;y<36;y++){
                if(Color(x,y)<=threshold)continue;
                t=Math.Min(t,y);b=Math.Max(b,y);
            }
            int h=b-t+1;
            if(h<11||h>22||w<3||w>14)return false;
            // Bounding-box normalization alone makes the narrow numeral 1
            // resemble a rounded glyph. Require a straight central stem and foot.
            int firstRow=t+h/3,lastRow=t+2*h/3;
            int core=0,side=0,foot=0;
            for(int x=0;x<w;x++){
                int present=0;
                for(int y=firstRow;y<=lastRow;y++)if(Color(l+x,y)>threshold)present++;
                if(present==lastRow-firstRow+1)core++;
                if(x==0||x==w-1)side+=present;
            }
            for(int y=t+3*h/4;y<=b;y++){
                int n=0;for(int x=0;x<w;x++)if(Color(l+x,y)>threshold)n++;
                foot=Math.Max(foot,n);
            }
            if(w<=h*.62 && core>=2 && side<=2 && foot>=.72*w){
                if(digits[i]!='1')return false;
                continue;
            }
            if(digits[i]=='1')return false;
            var sample=new bool[GlyphH*GlyphW];
            for(int y=0;y<GlyphH;y++)for(int x=0;x<GlyphW;x++){
                int u=l+(2*x+1)*w/(2*GlyphW),v=t+(2*y+1)*h/(2*GlyphH);
                sample[y*GlyphW+x]=Color(u,v)>threshold;
            }
            double[] scores=new double[10];
            foreach(var (digit,shape) in Shapes.Value){
                int both=0,total=0;
                for(int j=0;j<sample.Length;j++){
                    if(sample[j])total++;
                    if(shape[j])total++;
                    if(sample[j]&&shape[j])both++;
                }
                scores[digit]=Math.Max(scores[digit],2d*both/Math.Max(1,total));
            }
            // 6 is open on the upper right, 9 on the lower left. At low
            // resolution thresholding can fill a counter and resemble 8.
            int upperRight=0,lowerLeft=0;
            for(int y=4;y<=6;y++)for(int x=8;x<=10;x++){
                if(sample[y*GlyphW+x])upperRight++;
                if(sample[(GlyphH-1-y)*GlyphW+(GlyphW-1-x)])lowerLeft++;
            }
            if(upperRight>=6)scores[6]-=.06;
            if(lowerLeft>=6)scores[9]-=.06;
            if(upperRight==0||lowerLeft==0)scores[8]-=.06;
            int expected=digits[i]-'0';double best=scores[expected];scores[expected]=0;
            if(best<.6||best-scores.Max()<.01)return false;
        }
        return true;
    }
}
