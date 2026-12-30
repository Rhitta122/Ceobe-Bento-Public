using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Tide;

// Only for the wide, unscrolled four-column layout. No item, wallet or offer
// is produced. The caller keeps any usable prior result, including dialogs.
internal static class SarkazDepartedShelf
{
    internal enum Mark { NoCard, Missing, Unclear, Nonzero, Zero, Sold }
    internal sealed record Evidence(Mark[] Cells,bool Faint)
    {
        internal bool ShowCount => !Faint && !Cells.Contains(Mark.Nonzero) &&
            Cells.Take(4).Contains(Mark.Zero) && Cells.Skip(4).Contains(Mark.Zero) &&
            Cells.Count(c=>c==Mark.Zero)>=3;
        internal string Notice => ShowCount
            ? $"行商 · 战后核到 {Cells.Count(c=>c==Mark.Zero)} 处 0 锭，领取待核"
            : "行商 · 战后货架待核，请露出完整价签";
    }

    internal static Evidence? Inspect(BitmapSource image,Box[] words)
    {
        int w=image.PixelWidth,h=image.PixelHeight;
        if(!Catalog.Sarkaz || h<576 || h>1440 || Math.Abs(w/(double)h-1280.0/576)>.012 ||
           words.Length is <4 or >260 || (image.Format!=PixelFormats.Bgra32 && image.Format!=PixelFormats.Bgr32))
            return null;
        double s=h/576.0;
        int X(int x)=>(int)Math.Round(w*.5+(x-640)*s);
        int Y(int y)=>(int)Math.Round(y*s);
        bool At(Box b,int x,int y,int dx,int dy)=>b.w>0 && b.h>0 &&
            Math.Abs(b.x+.5*b.w-X(x))<=dx*s && Math.Abs(b.y+.5*b.h-Y(y))<=dy*s;
        // The two OCR variants have only been observed at this exact caption.
        if(!words.Any(b=>At(b,192,327,20,9) && b.w/s is >80 and <128 && b.h/s is >11 and <26 &&
             b.text is "坎诺特离开了" or "坎诺特离迅了" or "坎诺特离迁了") ||
           !words.Any(b=>At(b,1212,438,21,15) && b.text=="离开") ||
           words.Count(b=>b.text=="价格" && At(b,860,340,300,104))<2 ||
           words.Any(b=>b.text.Contains("确认") || b.text.Contains("是否") || b.text.Contains("购买") ||
               b.text.Contains("售卖") || b.text.Contains("已持有") || b.text.Contains("刷新") ||
               b.text.Contains("投资") || b.text=="算了"))return null;

        // Work on the departure icon, then only the price corner of each tile.
        var pixels=new byte[4*Y(120)*Y(120)];
        int stride=0,ox=0,oy=0;
        void Read(int x,int y,int width,int height){
            ox=X(x);oy=Y(y);
            var rect=new Int32Rect(ox,oy,X(x+width)-ox,Y(y+height)-oy);
            stride=4*rect.Width;
            image.CopyPixels(rect,pixels,stride,0);
        }
        int Count(int x,int y,int right,int bottom,int floor,bool coin=false){
            ReadOnlySpan<byte> buf=pixels;
            int count=0;
            for(int j=y;j<=bottom;j++)
            for(int i=x;i<=right;i++){
                int p=(Y(j)-oy)*stride+4*(X(i)-ox);
                int b=buf[p],g=buf[p+1],r=buf[p+2];
                if(coin ? g>118 && b>90 && g-r>64 && b-r>45 :
                   Math.Min(b,Math.Min(g,r))>floor && Math.Max(b,Math.Max(g,r))-Math.Min(b,Math.Min(g,r))<60)count++;
            }
            return count;
        }
        Read(139,186,106,118);
        bool Body(int x,int y,int floor)=>Count(x-2,y-2,x+2,y+2,floor)>=19;
        bool Runner(int floor)=>Body(224,202,floor) && Body(205,229,floor) && Body(230,252,floor)
            && Body(160,273,floor) && Body(210,290,floor);
        if(!Runner(75) || Body(160,206,65) || Body(226,279,65) || Body(193,286,65))return null;
        bool faint=!Runner(108);

        Mark Price(int x,int y){
            if(!words.Any(b=>At(b,x-86,y-126,47,7) && b.h/s is >9 and <25 &&
                b.text.Length>=2 && b.text.Any(c=>c is >= '\u4e00' and <= '\u9fff')))return Mark.NoCard;
            if(y>500)return Mark.Missing; // title only, below it is the HUD
            if(words.Any(b=>b.text=="售罄" && At(b,x-59,y-60,15,9)))return Mark.Sold;
            if(x>1080 && y>400)return Mark.Unclear; // right edge is underneath the leave button
            Read(x-50,y-33,68,51);
            int Ink(int l,int t,int r,int b)=>Count(x+l,y+t,x+r,y+b,153);
            int Coin(int l,int t,int r,int b)=>Count(x+l,y+t,x+r,y+b,0,true);
            if(Ink(-14,-30,-2,-17)<14 || Ink(-1,-30,12,-17)<14)return Mark.Unclear;
            // A positive OCR price can only veto a zero. No amount is exported.
            if(words.Any(b=>At(b,x-5,y,12,5) && b.h/s is >17 and <32 &&
                b.text.Length is 1 or 2 && b.text.All(c=>c is >= '0' and <= '9') && b.text[0]!='0'))return Mark.Nonzero;
            if(Coin(-45,-12,-17,12)<185 || Coin(-41,10,-21,12)<13 || Coin(-34,-11,-29,-7)<8)
                return Mark.Unclear;
            // Isolated white ring. Reject 8, 10, clipped prices, stale OCR and icon text.
            if(Ink(-26,-13,-14,12)>3 || Ink(-6,-7,5,6)>13 || Ink(-12,-13,11,12) is <156 or >273 ||
               Ink(-5,-13,4,-8)<23 || Ink(-5,8,4,12)<20 || Ink(-12,-7,-7,6)<33 || Ink(6,-7,11,6)<32)
                return Mark.Unclear;
            return Mark.Zero;
        }
        var cells=new Mark[12];
        for(int i=0;i<cells.Length;i++)cells[i]=Price(614+i%4*165,280+i/4*169);
        if(cells.Take(8).Count(c=>c!=Mark.NoCard)<2)return null;
        return new Evidence(cells,faint);
    }
}
