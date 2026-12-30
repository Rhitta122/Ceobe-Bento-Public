// SPDX-License-Identifier: AGPL-3.0-only
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Tide;

// Supplement for visual review only. Do not put the result into a Slot, a
// quote, an offer, a ledger, a purchase decision or a subsequent frame.
// Call after this exact frame has passed all outer scene and dialog vetoes.
internal static class SarkazRedReview {
    internal sealed record Hint(int Index,string Title,int Amount,bool PageConfirmed);
    static readonly string[] Modal={"是否","算了","确认","同时出售","出售选中","剩余可售","取走","投资入口","余额提取"};
    static readonly string[] Blocked={"售罄","售完","已售","SOLD","离开"};
    static string Fold(string s)=>s.Replace('-','·').Replace('．','·').Replace('、','·').Replace('.','·');
    static double Mid(Box b)=>b.y+.5*b.h;
    static int Round(double n)=>(int)Math.Round(n,MidpointRounding.ToEven);

    internal static Hint[] Read(BitmapSource image,Box[] words,Stall? shelf)=>Review(image,words,shelf,false);
    internal static Hint[] ReadOrdinary(BitmapSource image,Box[] words,Stall? shelf)=>Review(image,words,shelf,true);

    // A live trading marker vetoes free pickups, but can also mean one
    // amount failed the normal price check. Do not clear that veto. Only
    // annotate an empty price on a clearly visible purchase page. In
    // Sarkaz the DOWN arrow and green section are on the LEFT.
    static bool ClearPurchaseTab(BitmapSource image,Box[] words){
        if(!SarkazVendor.StillTrading(words,1280,720)||
           words.Any(t=>t.text.Contains("多谢光顾")||t.text.Contains("出售选中")||
                t.text.Contains("投资入口")||t.text.Contains("离开商店")||t.text.Contains("提取余额")))return false;
        if(image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)return false;
        var buf=new byte[248*44*4];
        bool Present(int left,int top,int h){
            image.CopyPixels(new Int32Rect(left,top,248,h),buf,248*4,0);
            int S(int u)=>(int)Math.Round(u*(double)h/41);
            double Count(int x0,int y0,int x1,int y1,int tone=0){
                int count=0;
                x0=S(x0);x1=S(x1);y0=S(y0);y1=S(y1);
                for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++){
                    int i=(y*248+x)*4,b=buf[i],g=buf[i+1],r=buf[i+2];
                    if(tone switch{
                        1=>g>78&&g-r>31&&g-b>9,
                        2=>Math.Abs(g-r)<15&&Math.Abs(b-g)<15&&g is >96 and <174,
                        _=>g>169&&b>166&&r>165})count++;
                }
                return count/(double)((x1-x0)*(y1-y0));
            }
            return Count(3,6,28,35,1)>.79&&Count(144,5,201,35,2)>.54&&
                Count(72,10,112,32) is >.19 and <.48&&Count(121,10,135,30)<.07&&
                Count(42,7,47,20)>.65&&Count(32,29,59,33)>.71&&Count(38,24,52,28)<.21&&
                Count(30,16,35,29)>.53&&Count(56,16,61,29)>.52;
        }
        if(!Present(977,94,41)&&!Present(960,117,39))return false;
        // In the confirmation state the door moves left, even when the
        // cursor splits 确认离开. Require the normal upright on this frame.
        if(words.Any(t=>t.x>=1028&&Mid(t) is >480 and <620&&t.text.Contains('确')))return false;
        image.CopyPixels(new Int32Rect(1150,512,53,65),buf,53*4,0);
        for(int x=0;x<50;x++){
            int lit=0;
            for(int y=0;y<65;y++){
                int low=0;
                for(int k=0;k<4;k++){
                    int i=4*(53*y+x+k);
                    low+=Math.Min(buf[i],Math.Min(buf[i+1],buf[i+2]));
                }
                if(low>440)lit++;
            }
            if(lit>=51)return true;
        }
        return false;
    }

    static Hint[] Review(BitmapSource image,Box[] words,Stall? shelf,bool ordinary){
        if(shelf==null||words==null||image==null)return Array.Empty<Hint>();
        if(ordinary&&(shelf.TabObscured||shelf.ButtonUnknown||shelf.Short||
            shelf.PendingLabels.Length>0||shelf.MaskedOffers.Length>0))return Array.Empty<Hint>();
        var slots=ordinary?shelf.Rows:shelf.RedLabels;
        if(slots.Length is 0 or >12)return Array.Empty<Hint>();
        var hits=new List<Hint>();
        string? veto=null;
        if(!Catalog.Sarkaz||shelf.Detail||shelf.Framed||shelf.Trading&&!shelf.AwaitingPrices||shelf.Mechanic!=null||
           !string.IsNullOrEmpty(shelf.SellNotice)||!string.IsNullOrEmpty(shelf.Confirmation))veto="not_shelf";
        else if(image.PixelWidth!=1280||image.PixelHeight!=720)veto="geometry";
        else if(words.Length==0||words.Any(b=>b==null||b.text==null||!double.IsFinite(b.x)||
                !double.IsFinite(b.y)||!double.IsFinite(b.w)||!double.IsFinite(b.h)))veto="no_words";
        else if(words.Any(b=>Modal.Any(t=>b.text.Contains(t,StringComparison.Ordinal))))veto="modal";
        byte[]? tile=null,field=null;
        BitmapSource? source=null;
        var all=shelf.RedLabels.Concat(shelf.Rows).Concat(shelf.MaskedOffers).Concat(shelf.PendingLabels).ToArray();
        try{
            if(veto==null&&(ordinary||shelf.Trading)){
                if(shelf.Trading&&(!shelf.Rows.Any(s=>!s.Sold)||shelf.Rows.Any(s=>!s.Sold&&s.Price is >0)))return Array.Empty<Hint>();
                if(shelf.TabObscured||shelf.Short||shelf.ButtonUnknown||shelf.PendingLabels.Length!=0||
                   shelf.MaskedOffers.Length!=0||!ClearPurchaseTab(image,words))return Array.Empty<Hint>();
            }
            for(int i=0;i<slots.Length;i++){
                LiveFrameDeadline.CheckActive();
                var slot=slots[i];
                int? value=null,amount=null;
                double score=0;
                string CheckOne(bool measure=false){
                    if(slot.Price.HasValue)return "unchanged";
                    string name=Fold(slot.Item.name);
                    if(slot.Sold||name.Length==0)return "not_unpriced_red";
                    if(veto!=null)return veto;
                    if(all.Count(s=>Fold(s.Item.name)==name)!=1)return "conflict";
                    var ts=words.Where(b=>b.x>=400&&Fold(b.text)==name).Take(2).ToArray();
                    if(ts.Length!=1)return "title";
                    var t=ts[0];
                    if(t.x>1280||t.y<0||t.y>720||t.w>1280||t.h>720)return "geometry";
                    int x=Round(t.x),y=Round(t.y),w=Round(t.w),h=Round(t.h);
                    int col=Round((x-427)/205d),axis=Round(Mid(t)+155),right=597+205*col;
                    int titleAxis=axis;
                    if(col<0||col>3||w<30||w>174||h<16||h>25||axis<282||axis>618)return "geometry";
                    if(measure){
                        // Denser text layouts can put the price eight pixels
                        // lower. Only refit from aligned price tags, never the
                        // digits themselves or a remembered location.
                        var tags=words.Where(b=>b.text=="价格"&&b.h is >=12 and <=20&&
                            b.w is >=25 and <=40&&Mid(b)-Mid(t) is >=130 and <=138).ToArray();
                        var local=tags.Where(b=>b.x-t.x is >=138 and <=153).ToArray();
                        if(local.Length!=1)return "no_price_anchor";
                        var tag=local[0];
                        if(!tags.Any(b=>Math.Abs(Mid(b)-Mid(tag))<3&&
                           Math.Abs(b.x-tag.x) is >=210 and <=218))return "no_neighbour";
                        axis=Round(Mid(tag)+29);right=Round(tag.x+tag.w-2);
                        if(Math.Abs(x-(right-174))>9||Math.Abs(right-596-214*col)>8||
                           axis>618||axis-titleAxis is <4 or >12)return "anchor_shift";
                    }else if(Math.Abs(x-(right-170))>12)return "geometry";
                    if(x+w>right+17||x-right+190<0||x+w-right+190>200)return "geometry";
                    if(words.Any(b=>b!=t&&b.x<right+19&&b.x+b.w>right-178&&Math.Abs(Mid(b)-titleAxis+155)<11))return "title_mixed";
                    source??=image.Format==PixelFormats.Bgra32||image.Format==PixelFormats.Bgr32
                        ? image:new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
                    field??=new byte[174*25*4];
                    source.CopyPixels(new Int32Rect(x,y,w,h),field,w*4,0);
                    int pixels=w*h,dark=0,lit=0;
                    for(int j=0;j<pixels*4;j+=4){
                        int low=Math.Min(field[j],Math.Min(field[j+1],field[j+2]));
                        if(low<47)dark++;
                        if(low>=135)lit++;
                    }
                    if(dark*100<11*pixels||lit*100<17*pixels||lit*100>57*pixels)return "title_contrast";
                    if(words.Any(b=>b.x<right+14&&b.x+b.w>right-182&&Mid(b)>axis-136&&Mid(b)<axis+21&&
                        Blocked.Any(m=>b.text.Contains(m,StringComparison.Ordinal))))return "blocked";
                    var price=words.Where(b=>b.x<right+4&&b.x+b.w>right-47&&Math.Abs(Mid(b)-axis)<12).Take(2).ToArray();
                    if(price.Length>1)return "ambiguous_word";
                    if(price.Length==1){
                        var tag=price[0];
                        string s=tag.text;
                        bool unit=s.Length>0&&s[0] is '厶' or '△';
                        if(unit)s=s[1..];
                        if(s.Length is <1 or >2||s[0] is <'1' or >'9'||s.Length==2&&s[1] is <'0' or >'9')return "broken_word";
                        var (min,max)=unit?(62,90):s.Length==2?(32,46):(10,26);
                        if(Math.Abs(tag.x+tag.w-right)>6||tag.w<min||tag.w>max||tag.h<24||tag.h>36||
                            Math.Abs(Mid(tag)-axis)>4)return "bad_word_box";
                        amount=s.Length==2?10*(s[0]-'0')+s[1]-'0':s[0]-'0';
                    }
                    tile??=new byte[200*200*4];
                    source.CopyPixels(new Int32Rect(right-190,axis-176,200,200),tile,800,0);
                    var proposed=ordinary?ProbeTile(tile,200,190,176,amount,true,out string why)
                        :Check(tile,200,190,176,amount,out why);
                    if(!proposed.HasValue)return why;
                    if(Ribbon(tile))return "sold_ribbon";
                    if(ordinary&&OrdinaryStop(words,tile,right,axis,proposed.Value,source) is {} reason)return reason;
                    if(measure)source.CopyPixels(new Int32Rect(right-190,titleAxis-176,200,200),tile,800,0);
                    score=ProveTitle(tile,x-right+190,w,name);
                    if(score<.60)return "local_title";
                    value=proposed;
                    return "review_only";
                }
                _=CheckOne();
                if(!value.HasValue&&veto==null&&!slot.Price.HasValue){
                    amount=null;
                    _=CheckOne(true);
                }
                if(value.HasValue)hits.Add(new Hint(i,slot.Item.name,value.Value,amount.HasValue));
            }
            LiveFrameDeadline.CheckActive();
            return hits.ToArray();
        }catch(Exception ex)when(ex is InvalidOperationException or ArgumentException or NotSupportedException or
                    System.IO.IOException or System.Runtime.InteropServices.COMException){
            // The optional supplement must not prevent presentation of the original reading.
            return Array.Empty<Hint>();
        }
    }
    // These checks can only suppress the optional ordinary price cue.
    // The sold ribbon darkens both edges of the illustration. Its
    // two horizontal boundaries survive a pointer over either character.
    static bool Ribbon(byte[] tile){
        int Y(int x,int y){
            int i=4*(y*200+x);
            return (29*tile[i]+150*tile[i+1]+77*tile[i+2])>>8;
        }
        for(int y=73;y<=87;y++){
            int down=0;
            for(int x=20;x<185;x++)if(Y(x,y)-Y(x,y+4)>6)down++;
            if(down<78)continue;
            for(int k=y+27;k<=y+33;k++){
                int up=0;
                for(int x=20;x<185;x++)if(Y(x,k+4)-Y(x,k)>6)up++;
                if(up>=78)return true;
            }
        }
        return false;
    }

    static string? OrdinaryStop(Box[] words,byte[] tile,int right,int axis,int amount,
                                BitmapSource source){
        double My(Box b)=>b.y+.5*b.h;
        // Split OCR words can leave the veto phrase in two tightly touching pieces.
        foreach(var a in words){
            if(a.text.EndsWith("确",StringComparison.Ordinal)&&words.Any(b=>
                b.text.StartsWith("认",StringComparison.Ordinal)&&
                Math.Abs(My(b)-My(a))<6&&b.x-a.x-a.w is >=-4 and <=8))return "split_modal";
            double dy=Math.Abs(My(a)-axis);
            if(a.x>=right-178&&a.x+a.w<=right+2&&My(a)>axis-127&&My(a)<axis-44&&
               a.h is >=15 and <=26 && a.text.Count(c=>c is >='一' and <='鿿')>=3)return "occupied";
            if(Math.Abs(a.x+.5*a.w-(right-89))<23&&Math.Abs(My(a)-(axis-77))<13&&
                a.w is >=12 and <=68&&a.h is >=14 and <=29&&a.text.Contains("售"))return "sold_word";
            if(a.x<right+4&&a.x+a.w>right-47&&dy is >=12 and <22&&a.h is >=20 and <=40&&
               a.text.Any(c=>c is >='0' and <='9'))return "overlap";
            if(a.x<right-26&&a.x+a.w>right-87&&dy<15&&a.text.Contains("希望"))return "unit_word";
        }
        // The bright core has a darker dot. Compare two row bands in the green channel.
        int x0=190-(amount>=10?67:48);
        int Row(int y){
            int sum=0;
            for(int x=x0-1;x<=x0+1;x++)sum+=tile[4*((176+y)*200+x)+1];
            return sum;
        }
        if(2*(Row(8)+Row(9))-Row(2)-Row(3)-Row(4)-Row(5)<20*12)return "unit_center";
        double score(byte[] b,int x,int y,string text,int size)=>
            (titleFont??=new SarkazVendor.LetterCheck()).Match(b,200,1,x,y,text,size);
        if(score(tile,79,88,"售罄",22)>=.61||score(tile,78,87,"售罄",23)>=.61)return "sold_pixels";
        // A partly faded sold layer may cover the numeral while the next
        // cell is still bright. Check neighbouring prices on the same row.
        int Strength(byte[] a,int stride,int end,int mid){
            Span<int> counts=stackalloc int[256];counts.Clear();
            for(int x=end-25;x<end;x++)for(int y=mid-15;y<=mid+15;y++){
                int k=4*(stride*y+x);
                counts[Math.Min(a[k],Math.Min(a[k+1],a[k+2]))]++;
            }
            int seen=0;
            for(int i=255;i>0;i--){seen+=counts[i];if(seen>=65)return i;}
            return 0;
        }
        int white=Strength(tile,200,190,176);
        if(white<=210){
            foreach(var tag in words){
                if(tag.text!="价格"||tag.w is <25 or >40||tag.h is <12 or >20||
                   tag.x<0||tag.y<0||tag.x>1279||tag.y>719)continue;
                int end=Round(tag.x+tag.w-2),mid=Round(My(tag)+29);
                if(end<89||end>1276||Math.Abs(end-right) is <202 or >218||Math.Abs(mid-axis)>3)continue;
                var pixels=new byte[25*31*4];
                source.CopyPixels(new Int32Rect(end-25,mid-15,25,31),pixels,100,0);
                if(Strength(pixels,25,25,15)>=white+28)return "fade";
            }
        }
        // A red strip contiguous with the bright tray is conflicting evidence.
        int conflict=0;
        for(int y=163;y<190;y++)for(int x=70;x<101;x++){
            int j=4*(200*y+x),rr=tile[j+2];
            if(rr>91&&rr-tile[j+1]>50&&rr-tile[j]>46)conflict++;
        }
        return conflict>=154?"tint":null;
    }


    // Thread-local WPF glyph cache. Neither frames nor recognized text are retained.
    [ThreadStatic] static SarkazVendor.LetterCheck? titleFont;
    // Recheck each Chinese character in this very image. Only a simple interpunct
    // or paired quote can interrupt the measured 20-pixel character advance.
    static double ProveTitle(byte[] b,int left,int width,string name){
        int symbols=0,n=0;
        foreach(char c in name){
            if(c=='·'||c=='“'||c=='”')symbols++;
            else if(c>='一'&&c<='鿿')n++;
            else return 0;
        }
        if(n<2||n>8||symbols>2)return 0;
        int extra=width-20*n;
        if(symbols==0&&Math.Abs(extra)>5||symbols>0&&(extra<3||extra>22))return 0;
        int x=left;
        double sum=0;
        foreach(char c in name){
            if(c<'一'||c>'鿿'){x+=(int)Math.Round((extra+1d)/symbols);continue;}
            double ink=(titleFont??=new SarkazVendor.LetterCheck()).Match(b,200,1,x,11,c.ToString(),20);
            if(ink<.52)return 0;
            sum+=ink;x+=20;
        }
        return sum/n;
    }
    // Test the original BGRA pixels. right and axis denote the printed tray's right edge
    // and amount midline. pageAmount must be null if no word was found, never if garbled.
    static int? Check(byte[] b,int stride,int right,int axis,int? pageAmount,out string why)
        =>ProbeTile(b,stride,right,axis,pageAmount,false,out why);
    static int? ProbeTile(byte[] b,int stride,int right,int axis,int? pageAmount,bool ordinary,out string why){
        why="bounds";
        if(b==null||stride<200||right<185||right+4>=stride||axis<174||axis+22>=b.Length/4/stride)return null;
        int P(int x,int y)=>4*((axis+y)*stride+right+x);
        int Low(int p)=>Math.Min(b[p],Math.Min(b[p+1],b[p+2]));
        bool Lit(int x,int y,int cut)=>Low(P(x,y))>=cut;
        int red=0,bright=0,green=0;
        for(int y=-15;y<=15;y++)for(int x=-89;x<0;x++){
            int p=P(x,y),r=b[p+2],g=b[p+1],d=b[p];
            if(r>=32&&r-g>=17&&r-d>=14)red++;
            if(g-r>18&&d-r>7)green++;
            if(Low(p)>157)bright++;
        }
        why="red";
        // An ordinary tray needs a bright teal coin AND a full bright amount.
        // Never fall back across colours, even if the digit shape is similar.
        if(ordinary){
            if(red>24||green<252||bright<133||bright>998)return null;
        }else if(red<1610||green>24||bright>11)return null;
        int label=0;
        for(int y=-35;y<=-22;y++)for(int x=-32;x<0;x++)if(Lit(x,y,ordinary?145:69))label++;
        why="price_label";
        if(label<40||label>295)return null;
        bool Coin(int dx){
            int body=0,free=0;
            for(int y=-12;y<=12;y+=2)for(int x=-16;x<=16;x+=2){
                int p=P(dx+x,y),g=b[p+1];
                bool grey=g>=73&&g<=150&&Math.Abs(g-b[p])<28&&Math.Abs(g-b[p+2])<35;
                bool unit=ordinary?g>135&&g-b[p+2]>70&&b[p]-b[p+2]>40&&g-b[p] is >0 and <97:grey;
                if(Math.Abs(x)<.54*y+8&&unit)body++;
                if(Math.Abs(x)>.59*y+11&&!unit)free++;
            }
            return body>=50&&free>=54;
        }
        bool one=Coin(-48),two=Coin(-67);
        why="coin";
        if(one==two)return null;
        int? result=null;
        foreach(int cut in ordinary?new[]{138,162}:new[]{63,72}){
            int start=0,top=99,bottom=-99,parts=0,prev=-99,value=0;
            int left=two?-47:-28;
            for(int x=left;x<=3;x++){
                bool used=false;
                for(int y=-18;y<=18;y++)if(Lit(x,y,cut)){
                    if(top==99)start=x;
                    used=true;top=Math.Min(top,y);bottom=Math.Max(bottom,y);
                }
                if(used||top==99)continue;
                int w=x-start,h=bottom-top+1;
                why="incomplete";
                if(start==left||h<27||h>32||Math.Abs(top+bottom)>5||w<8||w>25||
                   parts>0&&(start-prev<2||start-prev>10))return null;
                for(int yy=top;yy<=bottom;yy++){
                    int total=0;
                    for(int xx=start;xx<x;xx++)if(Lit(xx,yy,cut))total++;
                    if(total<1||total<2&&yy>top&&yy<bottom)return null;
                }
                bool[] sample=new bool[260];
                for(int j=0;j<20;j++)for(int i=0;i<13;i++)
                    sample[j*13+i]=Lit(start+(int)((i+.5)*w/13),top+(int)((j+.5)*h/20),cut);
                var diff=new int[10];Array.Fill(diff,260);
                foreach(var f in TillDigits.DigitMasks){
                    int loss=0;
                    for(int i=0;i<260;i++)if(sample[i]!=f.mask[i])loss++;
                    diff[f.digit]=Math.Min(diff[f.digit],loss);
                }
                int k=0;
                for(int j=1;j<10;j++)if(diff[j]<diff[k])k=j;
                int best=diff[k];diff[k]=260;
                why="glyph";
                if(best>56||Array.Exists(diff,n=>n-best<12)||((w<15)!=(k==1)))return null;
                // Require a single intact foreground component (8-connected).
                int islands=0;
                int loops=0;
                var seen=new bool[w*h];
                var queue=new int[w*h];
                for(int z=0;z<w*h;z++){
                    if(seen[z]||!Lit(start+z%w,top+z/w,cut))continue;
                    int count=1;
                    queue[0]=z;seen[z]=true;
                    for(int a=0;a<count;a++){
                        int u=queue[a],r=u/w,c=u%w;
                        for(int row=Math.Max(r-1,0);row<=Math.Min(r+1,h-1);row++)
                        for(int col=Math.Max(c-1,0);col<=Math.Min(c+1,w-1);col++){
                            int q=row*w+col;
                            if(!seen[q]&&Lit(start+col,top+row,cut)){seen[q]=true;queue[count++]=q;}
                        }
                    }
                    if(count>2)islands++;
                }
                if(islands!=1)return null;
                Array.Clear(seen,0,seen.Length);
                for(int z=0;z<w*h;z++){
                    if(seen[z]||Lit(start+z%w,top+z/w,cut))continue;
                    bool border=false;
                    int count=1;
                    queue[0]=z;seen[z]=true;
                    for(int a=0;a<count;a++){
                        int u=queue[a],r=u/w,c=u%w;
                        if(c==0||c==w-1||r==0||r==h-1)border=true;
                        void Walk(int q){
                            if(!seen[q]&&!Lit(start+q%w,top+q/w,cut)){seen[q]=true;queue[count++]=q;}
                        }
                        if(c>0)Walk(u-1);if(c<w-1)Walk(u+1);if(r>0)Walk(u-w);if(r<h-1)Walk(u+w);
                    }
                    if(!border&&count>=13)loops++;
                }
                why="contour";
                if(k==8?loops!=2:k==4?loops>1:loops!=(k==0||k==6||k==9?1:0))return null;
                value=10*value+k;
                parts++;prev=x;top=99;bottom=-99;
            }
            why="extent";
            if(top!=99||prev< -5||prev>1||parts!=(one?1:2)||value<(one?1:10))return null;
            why="disagree";
            if(result.HasValue&&result!=value||pageAmount.HasValue&&value!=pageAmount)return null;
            // Without page OCR permit only a complete isolated two-loop numeral.
            if(!pageAmount.HasValue&&(parts!=1||value!=8))return null;
            result=value;
        }
        why="review_only";return result;
    }
}
