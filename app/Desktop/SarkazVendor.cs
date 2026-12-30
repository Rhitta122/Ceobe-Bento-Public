// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Tide;

// The shop pane and the level HUD have different anchors on wide screens.
// This is a read-only listing. It cannot supply a wallet, sale or purchase.
internal static class SarkazVendor {
    // A purchase prompt, the merchant's raised tray and a post-battle
    // shelf are different views. No decision may outlive this frame.
    // A partially occluded "12" may survive both classifiers as "1".
    // Read the original cell, anchored on its right edge, before using it.
    // A cursor can sit just above/below the numerals. Only exclude
    // a disconnected edge fragment when the complete glyphs
    // have already survived. Never remove ink joined to either digit.
    static bool IsolatedDigits(byte[] buf,int w,int h,double scale,double edge,int price,bool edgeNoise=true,bool verifiedTop=false,bool inset=false)=>
        SegmentPrice(buf,w,h,scale,edge,price,edgeNoise,verifiedTop,inset,false);
    static bool SegmentPrice(byte[] buf,int w,int h,double scale,double edge,int price,bool edgeNoise,bool verifiedTop,bool inset,bool crossed)=>
        scale>=.72&&SegmentCore(buf,w,h,scale,edge,price,edgeNoise,verifiedTop,inset,crossed);
    // This one smaller range is only used after independently checking
    // an embedded frame, currency position and unscaled colour evidence.
    internal static bool CompactDigits(byte[] buf,int w,int h,double scale,double edge,int price)=>
        scale is >=.625 and <=1.30&&SegmentCore(buf,w,h,scale,edge,price,false,false,true,false,true);
    static bool SegmentCore(byte[] buf,int w,int h,double scale,double edge,int price,bool edgeNoise,bool verifiedTop,bool inset,bool crossed,bool compact=false){
        if(price<=0||w>200||h>144)return false;
        var bits=new bool[w*h];
        for(int i=0;i<bits.Length;i++)bits[i]=Math.Min(buf[4*i],Math.Min(buf[4*i+1],buf[4*i+2]))>=160;
        var queue=new int[w*h];
        var full=new List<(int X,int Right,int Y,int Last)>();
        int fragments=0;
        for(int i=0;i<bits.Length;i++){
            if(!bits[i])continue;
            int minX=w,maxX=-1,minY=h,maxY=-1;
            int len=1;bits[i]=false;queue[0]=i;
            for(int k=0;k<len;k++){
                int cx=queue[k]%w,cy=queue[k]/w;
                minX=Math.Min(cx,minX);maxX=Math.Max(cx,maxX);
                minY=Math.Min(cy,minY);maxY=Math.Max(cy,maxY);
                for(int ny=Math.Max(cy-1,0);ny<=Math.Min(cy+1,h-1);ny++)
                for(int nx=Math.Max(cx-1,0);nx<=Math.Min(cx+1,w-1);nx++){
                    int n=ny*w+nx;
                    if(bits[n]){bits[n]=false;queue[len++]=n;}
                }
            }
            if(minY==0||maxY==h-1){
                if(++fragments>1||len>(price<10?3:45)*scale*scale||maxY-minY>7*scale||maxX-minX>10*scale)return false;
                continue;
            }
            if((maxY-minY+1)/scale is <26 or >35||Math.Abs((maxY+minY-h)/scale)>5||
               len<94*scale*scale||len>450*scale*scale)return false;
            full.Add((minX,maxX,minY,maxY));
            if(full.Count>2)return false;
        }
        if(full.Count!=(price<10?1:2)||fragments!=(edgeNoise?1:0))return false;
        // An entertainment stream overlay may draw a horizontal stroke
        // across a thin 1. A real 4 widens down the diagonal, crosses below
        // centre, then narrows to a lower stem. Check on each binary mask.
        bool Four((int X,int Right,int Y,int Last) box){
            int width=box.Right-box.X+1,height=box.Last-box.Y+1;
            int wide=0,stem=0,split=0;
            for(int y=0;y<height;y++){
                int count=0,left=width,right=-1;
                for(int x=0;x<width;x++){
                    int p=4*((box.Y+y)*w+box.X+x);
                    if(Math.Min(buf[p],Math.Min(buf[p+1],buf[p+2]))<160)continue;
                    left=Math.Min(left,x);right=x;count++;
                }
                if(count==0)return false;
                if(y*100>=height*58&&y*100<height*84&&count>=.8*width)wide++;
                if(y*100>=height*82&&left>=width*.43&&count<=.55*width)stem++;
                if(y*100>=height*34&&y*100<height*64&&left<=width*.40&&
                   right>=width*.64&&right-left+1-count>=width*.12)split++;
            }
            return wide>=2&&stem>=height*.08&&split>=height*.10;
        }
        if(price/10==4&&!Four(full.OrderBy(v=>v.X).First())||
           compact&&price%10==4&&!Four(full.OrderBy(v=>v.X).Last()))return false;
        if(inset&&(price%10 is 3 or 5)&&!InsetStroke(buf,w,full.OrderBy(v=>v.Right).Last(),price%10))return false;
        if(price<10)return Fits(full[0].Right-full[0].X+1,price)&&(edge-full[0].Right)/scale is >=-2 and <=6;
        full.Sort((a,b)=>a.X.CompareTo(b.X));
        var left=full[0];var right=full[1];
        if(crossed){
            if(price<10)return false;
            var mask=new byte[buf.Length];
            for(int p=0;p<buf.Length;p+=4)
                if(Math.Min(buf[p],Math.Min(buf[p+1],buf[p+2]))>=160)mask[p]=255;
            // Occlusion can turn 4 into 1 or 8 into 3 even when OCR and
            // two threshold reads agree. Reject the surviving bar of a 4
            // and the unnaturally straight cut through a loop.
            bool Complete((int X,int Right,int Y,int Last) b,int n){
                if(n is not (1 or 3 or 5))return true;
                if(n!=1&&!InsetStroke(mask,w,b,n))return false;
                int width=b.Right-b.X+1,height=b.Last-b.Y+1;
                int run=0,last=-1;
                for(int y=0;y<height;y++){
                    int left=width,right=-1;
                    for(int x=0;x<width;x++){
                        if(mask[4*((b.Y+y)*w+b.X+x)]==0)continue;
                        left=Math.Min(left,x);right=x;
                    }
                    if(right<0)return false;
                    if(n==1){
                        if(y*5>=height*2&&(right-left+1)*10>width*7)return false;
                        continue;
                    }
                    if(n==3&&y*10>=height*3&&y*10<=height*6&&left*3<width)return false;
                    run=left==last?run+1:1;last=left;
                    if(left<width*.15||left>width*.50)continue;
                    if(n==3&&(run>=height*.20||run>=height*.13&&left>=width*.28)||
                       n==5&&run>=height*.45)return false;
                }
                return true;
            }
            if(!Complete(full[0],price/10)||!Complete(full[1],price%10))return false;
        }
        bool Fits(int width,int digit)=>digit==1?width/scale is >=9 and <=16:width/scale is >=17 and <=25;
        return Fits(left.Right-left.X+1,price/10)&&Fits(right.Right-right.X+1,price%10)&&
            Math.Abs(left.Y-right.Y)<=(verifiedTop?4:2)*scale&&Math.Abs(left.Last-right.Last)<=2*scale&&
            left.Right+1<right.X&&(edge-right.Right)/scale is >=-2 and <=6&&
            (right.Right-left.X+1)/scale>=31&&(right.Right-left.X+1)/scale<=(crossed?50:48);
    }
    // When an in-stream shelf produces a 3 or a 5, verify the
    // entire foreground width at the item's own title position. A thin
    // remainder of an 8 may have exactly the same reading in both passes.
    internal static bool FullPriceDigit(CroppedBitmap view,Box[] words,Slot slot){
        if(slot.Price is not (3 or 5)||view.PixelWidth<900||
           Math.Abs(view.PixelWidth/(double)view.PixelHeight-16d/9)>.04)return true;
        double s=view.PixelWidth/1280d;
        var title=words.Where(t=>Key(t.text)==Key(slot.Item.name)).Take(2).ToArray();
        if(title.Length!=1)return false;
        var name=title[0];
        double right=name.x+172*s,axis=C(name)+157*s;
        var labels=words.Where(t=>t.text=="价格"&&Math.Abs(t.x+t.w-right)<=12*s&&Math.Abs(C(t)+28*s-axis)<=6*s).ToArray();
        if(labels.Length==1){
            right=labels[0].x+labels[0].w;axis=C(labels[0])+28*s;
        }
        int left=(int)Math.Floor(right-25*s),top=(int)Math.Floor(axis-19*s);
        int w=(int)Math.Ceiling(right+3*s)-left,h=(int)Math.Ceiling(axis+19*s)-top;
        if(left<0||top<0||left+w>view.PixelWidth||top+h>view.PixelHeight)return false;
        var data=new byte[4*w*h];view.CopyPixels(new Int32Rect(left,top,w,h),data,4*w,0);
        return IsolatedDigits(data,w,h,s,right-left,slot.Price.Value,false);
    }
    static bool PrintedBody(BitmapSource image,double right,double axis,double scale,int price){
        if(image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)return false;
        int x=(int)Math.Floor(right-52*scale),y=(int)Math.Floor(axis-20*scale);
        int w=(int)Math.Ceiling(right+4*scale)-x,h=(int)Math.Ceiling(axis+20*scale)-y;
        if(x<0||y<0||x+w>image.PixelWidth||y+h>image.PixelHeight)return false;
        var buf=new byte[w*h*4];image.CopyPixels(new Int32Rect(x,y,w,h),buf,4*w,0);
        int end=-1,begin=w,top=h,last=-1;
        var rows=new int[h];
        for(int j=0;j<h;j++)for(int i=0;i<w;i++){
            int k=4*(j*w+i);
            if(Math.Min(buf[k],Math.Min(buf[k+1],buf[k+2]))<160)continue;
            begin=Math.Min(begin,i);end=Math.Max(end,i);
            top=Math.Min(top,j);last=Math.Max(last,j);rows[j]++;
        }
        if(top==0||last==h-1)return IsolatedDigits(buf,w,h,scale,right-x,price);
        if(end<0||(right-(x+end))/scale is < -2 or >6||top<1||last>=h-1||
           (last-top+1)/scale is <26 or >35||
           (end-begin+1)/scale<(price>=10?31:price==1?6:17))return false;
        // A strike through an old amount is muted. Bright broken strokes
        // in the current amount, however, cannot authorize a purchase.
        for(int j=top+1;j<last;j++)if(rows[j]<Math.Max(1,1.4*scale))return false;
        return true;
    }
    // Layout-specific guards need a real price strip. Text and prices
    // also appear in plain lists without an image-backed buy/sell switch.
    static bool HasPriceStrip(BitmapSource image,IEnumerable<Box> marks){
        if(image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)return false;
        double scale=Math.Min(image.PixelWidth/1280d,image.PixelHeight/720d);
        int w=(int)Math.Round(100*scale),h=(int)Math.Round(28*scale);
        if(w<=0||h<=0)return false;
        var buf=new byte[w*h*4];
        foreach(var tag in marks){
            int x=(int)Math.Round(tag.x+tag.w)-w,y=(int)Math.Round(C(tag)+14*scale);
            if(x<0||y<0||x+w>image.PixelWidth||y+h>image.PixelHeight)continue;
            image.CopyPixels(new Int32Rect(x,y,w,h),buf,w*4,0);
            int green=0;
            for(int i=0;i<buf.Length;i+=4){
                if(buf[i+1] is >=31 and <172&&buf[i+1]-buf[i+2]>18&&
                   buf[i]-buf[i+2]>7&&buf[i+1]-buf[i] is >-20 and <48)green++;
            }
            if(green*4>w*h)return true;
        }
        return false;
    }
    internal static bool CoveredSwitch(BitmapSource image,Box[] words){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(Math.Abs(w/(double)h-16d/9)>.012||w<960||w>4096||
           !StillTrading(words,w,h)||words.Count(t=>t.text=="价格"&&t.x>w*.34&&C(t)>.24*h&&C(t)<.88*h)<2||
           image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)return false;
        // A flat foreground panel over the buy/sell switch can also erase
        // the toast itself. Keep otherwise readable prices for checking only.
        if(!HasPriceStrip(image,words.Where(t=>t.text=="价格"&&t.x>w*.34&&C(t)>.24*h&&C(t)<.88*h).Take(12)))return false;
        var area=Field(image,974,118,68,25);
        var b=new byte[area.Width*area.Height*4];image.CopyPixels(area,b,area.Width*4,0);
        int low=255,high=0;
        for(int i=0;i<b.Length;i+=4){
            int lum=(b[i]+2*b[i+1]+b[i+2])/4;
            low=Math.Min(low,lum);high=Math.Max(high,lum);
            if(high-low>22)return false;
        }
        return true;
    }
    // An unreadable cost must stay unknown even if stale page text
    // still says 12, or only the right-hand digit remains. A two-digit
    // coin is offset from the edge by more than a single-digit coin.
    static bool PairedCoin(BitmapSource image,double right,double axis,double s){
        if(image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)return false;
        int l=(int)Math.Floor(right-87*s),r=(int)Math.Ceiling(right-47*s),
            top=(int)Math.Floor(axis-15*s),bottom=(int)Math.Ceiling(axis+15*s);
        if(l<0||top<0||r>image.PixelWidth||bottom>image.PixelHeight)return false;
        int w=r-l,hit=0,empty=0;
        var b=new byte[w*(bottom-top)*4];
        image.CopyPixels(new Int32Rect(l,top,w,bottom-top),b,w*4,0);
        for(int y=-12;y<=12;y+=2)for(int x=-16;x<=16;x+=2){
            int i=4*((int)Math.Round(right+(x-67)*s)-l+((int)Math.Round(axis+y*s)-top)*w);
            bool teal=b[i+1]>135&&b[i+1]-b[i+2]>70&&b[i]-b[i+2]>40&&b[i+1]-b[i] is >0 and <97;
            if(Math.Abs(x)<(.54*y+8)){if(teal)hit++;}
            else if(Math.Abs(x)>.59*y+11&&!teal)empty++;
        }
        return hit>=50&&empty>=54;
    }
    // This path can veto a legacy read, never create a new amount.
    internal static Stall OriginalDigits(BitmapSource image,Box[] words,Stall prior){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(Math.Abs(w/(double)h-16d/9)>.07||w<960||w>4096||prior.Rows.Length==0)return prior;
        double scale=Math.Min(w/1280d,h/720d);
        var marks=words.Where(b=>b.text=="价格"&&b.x>w*.35&&C(b)>h*.22&&C(b)<h*.89&&
            b.w/scale is >20 and <40&&b.h/scale is >9 and <25).Take(13).ToArray();
        if(marks.Length is <2 or >12||!HasPriceStrip(image,marks))return prior;
        var ratios=new List<double>();
        foreach(var a in marks)foreach(var b in marks){
            double dx=b.x+b.w-a.x-a.w,dy=C(b)-C(a);
            if(dy/scale is >193 and <229&&Math.Abs(dx/scale-206*Math.Round(dx/(206*scale)))<20)
                ratios.Add(dy/211);
            if(dx<145*scale||Math.Abs(dy)>5*scale)continue;
            int gap=(int)Math.Round(dx/(206*scale));
            if(gap is >=1 and <=3)ratios.Add(dx/(206*gap));
        }
        if(ratios.Count<2)return prior;
        ratios.Sort();
        double s=ratios[ratios.Count/2];
        if(s/scale is <.955 or >1.075||ratios.Any(p=>Math.Abs(p/s-1)>.028))return prior;
        bool changed=false;
        // During a fade a complete price may be dimmer than any of
        // the white-stroke thresholds. Preserve an existing two-digit
        // quote only if OCR, both local readings and both complete
        // glyphs agree in this frame. Never infer an obscured balance.
        bool CorroboratedPair(double edge,double cy,int value){
            if(value<10||words.Count(t=>t.text==value.ToString()&&
                Math.Abs(C(t)-cy)<3*s&&Math.Abs(t.x+t.w-edge)<5*s&&
                t.w/s is >32 and <51&&t.h/s is >26 and <36)!=1)return false;
            int l=(int)Math.Floor(edge-49*s),r=(int)Math.Ceiling(edge+4*s),
                y=(int)Math.Floor(cy-18*s),end=(int)Math.Ceiling(cy+19*s);
            if(l<0||y<0||r>w||end>h)return false;
            var rect=new Int32Rect(l,y,r-l,end-y);
            if(PairedCoin(image,edge,cy,s)&&TillDigits.Read(image,rect,2)==value&&
               TillDigits.Read(image,rect,4)==value){
                // Check two full, separate shapes below an intrusive
                // pointer. The narrower crop must agree with the full
                // raster, page OCR and the two-digit currency position.
                int sy=(int)Math.Floor(cy-16*s);
                var compact=new Int32Rect(l,sy,r-l,end-sy);
                var core=new byte[compact.Width*compact.Height*4];
                image.CopyPixels(compact,core,4*compact.Width,0);
                if(TillDigits.Read(image,compact,2)==value&&
                   IsolatedDigits(core,compact.Width,compact.Height,s,edge-l,value,true,true))return true;
            }
            if(TillDigits.Read(image,rect,2,true)!=value||TillDigits.Read(image,rect,4,true)!=value)return false;
            var data=new byte[rect.Width*rect.Height*4];
            image.CopyPixels(rect,data,4*rect.Width,0);
            int peak=0;
            for(int i=0;i<data.Length;i+=4)
                peak=Math.Max(peak,Math.Min(data[i],Math.Min(data[i+1],data[i+2])));
            if(peak is <132 or >=160)return false;
            for(int i=0;i<data.Length;i+=4){
                int v=Math.Min(data[i],Math.Min(data[i+1],data[i+2]));
                data[i]=data[i+1]=data[i+2]=(byte)(v*255/peak);
            }
            return IsolatedDigits(data,rect.Width,rect.Height,s,edge-l,value,false);
        }
        Slot Check(Slot card){
            if(card.Sold||card.Price is not (>0 and <100))return card;
            string key=Key(card.Item.name);
            var title=words.Where(b=>Key(b.text)==key).Take(2).ToArray();
            if(title.Length==0&&key.Length>=4){
                // A single OCR slip may locate a veto only.
                title=words.Where(b=>b.x>w*.3&&b.text.Length==key.Length&&
                    Key(b.text).Where((c,i)=>c!=key[i]).Count()==1).Take(2).ToArray();
            }
            if(title.Length!=1)return card;
            var name=title[0];
            var row=marks.Where(t=>Math.Abs((C(t)-C(name))/s-129)<6).ToArray();
            if(row.Length==0)return card;
            var tags=row.Where(t=>Math.Abs((t.x+t.w-name.x)/s-172)<18).ToArray();
            double right,axis;
            if(tags.Length==1){
                right=tags[0].x+tags[0].w;axis=C(tags[0])+28*s;
            }else{
                // One label may be covered. Independently measured columns
                // still place its amount on this row, never on a past frame.
                var ends=marks.Select(t=>(double)(t.x+t.w)).Select(x=>x+
                    Math.Round((name.x+172*s-x)/(206*s))*206*s).OrderBy(x=>x).ToArray();
                right=ends[ends.Length/2];
                if(ends[^1]-ends[0]>6*s||Math.Abs((right-name.x)/s-172)>=18)return card;
                axis=row.Average(t=>C(t))+28*s;
            }
            if(PrintedBody(image,right,axis,s,card.Price.Value)&&
               (card.Price>=10||!PairedCoin(image,right,axis,s)))return card;
            if(CorroboratedPair(right,axis,card.Price.Value))return card;
            changed=true;
            return card with{Price=null};
        }
        var checkedRows=prior.Rows.Select(Check).ToArray();
        return changed?prior with{Rows=checkedRows,Trading=true}:prior;
    }
    static async System.Threading.Tasks.Task<bool> LocalTitle(BitmapSource image,int x,int y,double s,string title){
        if(x<0||y<0)return false;
        foreach(int pad in new[]{0,4}){
            int px=x+(int)Math.Round((pad+6)*s),py=y+(int)Math.Round(pad*.5*s);
            int w=(int)Math.Round((186-pad*2)*s),h=(int)Math.Round((32-pad)*s);
            if(px+w>image.PixelWidth||py+h>image.PixelHeight)return false;
            var tile=new CroppedBitmap(image,new Int32Rect(px,py,w,h));tile.Freeze();
            var text=await ReadStrip(tile).ConfigureAwait(false);
            if(text==null||Key(string.Concat(text.OrderBy(t=>t.x).Select(t=>t.text)))!=Key(title))return false;
        }
        return true;
    }
    static async System.Threading.Tasks.Task<bool> SingleOffer(BitmapSource image,int left,int top,double s,string expected){
        int x=left+(int)Math.Round(6*s);
        int w=(int)Math.Round(184*s),h=(int)Math.Round(32*s);
        if(x<0||top<0||x+w>image.PixelWidth||top+h>image.PixelHeight)return false;
        var cut=new CroppedBitmap(image,new Int32Rect(x,top,w,h));cut.Freeze();
        foreach(double factor in new[]{1d,Math.Clamp(1.60/s,.62,2.5)}){
            var tile=new TransformedBitmap(cut,new ScaleTransform(factor,factor));tile.Freeze();
            var text=await ReadStrip(tile).ConfigureAwait(false);
            if(text==null||Key(string.Concat(text.OrderBy(t=>t.x).Select(t=>t.text)))!=Key(expected))return false;
        }
        return true;
    }
    internal static bool StillTrading(Box[] words,int w,int h){
        bool Left(Box b)=>b.x>=0&&b.x<w*.28&&C(b)>h*.46&&C(b)<h*.88;
        if(words.Any(t=>Left(t)&&t.text.Contains("离开")))return false;
        return words.Any(t=>Left(t)&&(t.text.Contains("试探性")||t.text.Contains("碰碰商品")||
            (C(t)<h*.72&&t.text.Contains("坎诺特"))));
    }
    internal static Stall? HiddenPage(Box[] words,int w,int h){
        if(!Catalog.Sarkaz||w<800||h<390||words.Length is <5 or >440)return null;
        if(TradeOverlay(words,w,h) is {} question)return question;
        bool Centre(Box b)=>C(b)>.46*h&&C(b)<.75*h&&b.x>.25*w&&b.x<w*.87;
        bool buy=words.Any(b=>Centre(b)&&b.text.Contains("确认购买"));
        bool sell=words.Any(b=>Centre(b)&&b.text.Contains("确认出售"));
        if((buy||sell)&&words.Any(b=>Centre(b)&&b.text.Contains("算了"))&&
           words.Any(b=>Centre(b)&&(b.text.Contains("是否消耗")||b.text.Contains("是否以"))))
            return new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · "+(sell&&!buy?"出售":"交易")+"确认中，请核对游戏内的物品和金额"};
        if(!CoveredTab(words,w,h)||words.Count(b=>b.text=="价格"&&b.x>.34*w&&C(b)>.23*h&&C(b)<.89*h)<2)return null;
        if(!StillTrading(words,w,h)&&!words.Any(b=>b.x>.25*w&&b.x<.66*w&&C(b)>.24*h&&C(b)<.65*h&&b.text=="构想"))return null;
        return new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · 提示遮挡，等提示消失后再读"};
    }
    // Infer the video rectangle only when a game shop has independent cues.
    // Measure both axes. Black bars, a single white pane and unconstrained
    // pictures-in-picture must never cause a re-scan or supply a balance.
    internal static bool ShelfCues(Box[] words,int w,int h){
        bool left=words.Any(b=>b.x<w*.34&&C(b)>h*.42&&C(b)<h*.94&&
            (b.text.Contains("坎诺特")||b.text.Contains("碰碰商品")));
        if(!left||words.Count(b=>b.x>w*.24&&b.x<w*.98&&C(b)>h*.16&&C(b)<h*.94&&b.text=="价格")<2)return false;
        return words.Any(b=>b.x>w*.23&&C(b)<h*.5&&
            (b.text.Contains("刷新")||b.text.Contains("投资")||b.text.Contains("购买")||b.text.Contains("余额")))||
            words.Any(b=>b.x>w*.62&&C(b)>h*.5&&b.text.Contains("离开"));
    }
    // Partial trader UI is a one-way veto. In particular a balance, a
    // currency question or a single item description cannot establish a shop.
    static bool TradeContext(Box[] words,int w,int h){
        bool keeper=false, trial=false, bank=false, ledger=false, entry=false, leave=false;
        bool ask=false, confirm=false, cancel=false, refresh=false, refreshQuestion=false;
        bool tab=false, withdraw=false;
        int labels=0;
        double lo=w, hi=0;
        foreach(var word in words){
            string t=word.text.Trim();
            double x=word.x, y=C(word);
            if(x<0||y<0||x>=w||y>=h||t.Length==0||t.Length>42)continue;
            if(x<.34*w&&y>.39*h&&y<.94*h){
                keeper|=t.Contains("坎诺特")||t.Contains("商人坎诺");
                trial|=t.Contains("碰碰商品")||t.Contains("试探性碰碰");
            }
            if(x>.21*w&&x<.99*w&&y>.16*h&&y<.93*h&&t.Length<=4&&
               (t.Contains("价格")||t.Contains("售罄"))){
                labels++;
                lo=Math.Min(lo,x);hi=Math.Max(hi,x);
            }
            if(x>.17*w&&x<.73*w&&y>.10*h&&y<.62*h){
                bank|=t.Length<=10&&(t.Contains("投资系统")||t.Contains("暂停投资")||t.Contains("暫停投资"));
                ledger|=t.Contains("当前余");
                entry|=t.Contains("投资入口");
                refresh|=t.Contains("刷新")&&t.Length<=5;
            }
            if(x>.32*w&&x<.86*w&&y>.26*h&&y<.87*h){
                confirm|=t.Contains("确认购买")||t.Contains("确认出售");
                ask|=t.Contains("是否消耗")||t.Contains("是否以")||t.Contains("是否取走")||
                     ((t.Contains("购买")||t.Contains("出售"))&&(t.Contains('?')||t.Contains('？')));
                cancel|=t=="算了";
                withdraw|=t.Contains("余额提取")||t.Contains("取走")||t.Contains("确认提取");
                refreshQuestion|=t.Contains("是否刷新商品")||t.Contains("将会刷新商店");
            }
            if(x>.64*w&&y>.47*h&&y<.94*h)leave|=t.Contains("离开")||t.Contains("确认离");
            if(x>.45*w&&y>.08*h&&y<.31*h&&t.Length<=6)tab|=t.Contains("购买")||t.Contains("出售");
        }
        if(keeper&&!trial&&leave&&labels==0&&
           words.Any(t=>t.x>.54*w&&C(t)>.35*h&&C(t)<.88*h&&t.text.Contains("不要了"))&&
           words.Any(t=>C(t)>.47*h&&C(t)<.88*h&&t.text.Trim()=="收下"))leave=false;
        if(keeper&&trial||(keeper||trial)&&(labels>0||leave||bank||ledger||ask||confirm||withdraw||refreshQuestion))return true;
        if(labels>=3&&hi-lo>.075*w||labels>=2&&(bank||ledger||leave||tab||refresh))return true;
        if(confirm&&(ask||cancel)||ask&&cancel&&(tab||bank||ledger||labels>0))return true;
        if(refreshQuestion&&(bank||ledger||refresh||cancel))return true;
        return bank&&(ledger&&(leave||withdraw||tab||refresh||entry||cancel)||entry&&cancel);
    }
    // A short title may belong to a cloud of scrolling comments. Only
    // suppress it when every occurrence is in the same faint caption style
    // as many independent, spatially separated lines repeating this word.
    static Reading FilterRepeatedCaptions(Reading read,BitmapSource image){
        var words=read.Words;int w=read.Width,h=read.Height;
        if(words.Length<24||read.Goods.Length>16||read.DrawerPending||read.CoveredTitle||read.Hovered!=null||
           words.Any(b=>b.text.Trim() is "收下" or "获得" or "不要了" or "确认领取" or "已持有"||
             b.text.Contains("选择一个收藏品")))return read;
        bool Small(Box b)=>b.x>=0&&b.y>=0&&C(b)<.43*h&&b.h>.011*h&&b.h<.033*h&&
            b.w>.010*w&&b.w<.28*w&&b.x+b.w<=w&&b.y+b.h<=h;
        bool Ink(Box b){
            // Coordinates are checked by Small() before a pixel access.
            var tile=new Int32Rect((int)b.x,(int)b.y,(int)b.w,(int)b.h);
            var pixels=new byte[4*tile.Width*tile.Height];
            image.CopyPixels(tile,pixels,tile.Width*4,0);
            int faint=0,bright=0;
            for(int p=0;p<pixels.Length;p+=4){
                int a=pixels[p],g=pixels[p+1],r=pixels[p+2];
                if(g-r>15&&a-r>11&&g is >89 and <184)faint++;
                if(g>=184&&a>146)bright++;
            }
            return faint*10>tile.Width*tile.Height&&bright*10<tile.Width*tile.Height;
        }
        bool Repeated(Item item){
            string title=item.name;
            if(title.Length is <2 or >8||!title.All(char.IsLetter))return false;
            // Do not discard a separate label because chat quotes its name.
            var hits=words.Where(b=>b.text.Contains(title)).ToArray();
            if(hits.Length<8)return false;
            var exact=hits.Where(b=>string.Concat(b.text.Where(char.IsLetterOrDigit))==title).ToArray();
            if(exact.Length is 0 or >4||!exact.All(Small))return false;
            // A pop-up cutting through adjacent comments sometimes leaves
            // a trailing colon at its edge. Require a matching literal in
            // a neighboring lane AND a shared bright panel edge on the right.
            bool Clipped(Box b){
                if(b.text.Trim()!=title+"："&&b.text.Trim()!=title+":")return false;
                if(!exact.Any(a=>a.text.Trim()==title&&Math.Abs(a.x-b.x)<.15*b.h&&
                    Math.Abs(a.h-b.h)<.2*b.h&&Math.Abs(a.x+a.w-b.x-b.w)<.5*b.h&&
                    Math.Abs(C(a)-C(b))>b.h&&Math.Abs(C(a)-C(b))<1.8*b.h))return false;
                int x=(int)(b.x+b.w),y=(int)(b.y-1.4*b.h),d=(int)(.4*b.h),n=(int)(2.2*b.h);
                if(y<0||x+d>w||y+n>h||d<2)return false;
                var pixels=new byte[d*n*4];
                image.CopyPixels(new Int32Rect(x,y,d,n),pixels,4*d,0);
                int edge=0;
                for(int i=0;i<pixels.Length;i+=4)
                    if(pixels[i+2]>200&&pixels[i+1]>161&&pixels[i]>152)edge++;
                return edge*2>d*n;
            }
            if(exact.Any(b=>b.text.Trim()!=title&&!Clipped(b)))return false;
            var comments=hits.Where(b=>b.text.Length>title.Length&&Small(b)&&
                Math.Abs(b.h-exact[0].h)<.008*h).Take(40).ToArray();
            if(comments.Length<7||!exact.All(Ink))return false;
            var like=comments.Where(Ink).ToArray();
            return like.Length>=7&&like.Select(b=>b.text).Distinct().Count()>=5&&
                like.Max(b=>b.x)-like.Min(b=>b.x)>.40*w&&
                like.Max(C)-like.Min(C)>.10*h&&like.Select(b=>(int)(C(b)*28/h)).Distinct().Count()>=4;
        }
        var kept=read.Goods.Where(item=>!Repeated(item)).ToArray();
        if(kept.Length==read.Goods.Length)return read;
        return read with{Goods=kept,Message=kept.Length>0?read.Message:
            read.Message.Replace("读到物品名称，请在藏品页核对","画面有弹幕遮挡，请展开收藏品后核对")};
    }
    // A small broadcast can lose the price words and still expose several
    // item names. Only veto the generic reader. Never crop for a second OCR,
    // quote an amount, or start a visit from this projection.
    static CroppedBitmap? SmallShelf(Reading r,BitmapSource image){
        int w=r.Width,h=r.Height;
        if(w<1120||h<630||Math.Abs(w/(double)h-16d/9)>.035||r.Words.Length<10||
           r.CoveredTitle||r.Hovered!=null||r.Floor!=0||r.RosterCandidates is {Eligible:true} or {Names.Length:>0}||
           !r.Words.Any(b=>b.x>.78*w&&C(b)>.24*h&&C(b)<.86*h)||
           !r.Words.Any(b=>C(b)>.86*h&&b.x>.13*w&&b.x<.86*w)||
           r.Words.Any(b=>b.text.Contains("不要了")||b.text.Contains("领取")||b.text.Contains("收下")||
               b.text.Contains("选择一个收藏品")||b.text.Trim() is "获得" or "战利品" or "已持有"))return null;
        return MarkedCore(image,r.Words,true,false,r) as CroppedBitmap;
    }
    internal static CroppedBitmap? SmallInsideStream(BitmapSource image,Box[] words){
        if(!Catalog.Sarkaz||words.Length is <10 or >440||!image.IsFrozen||
           image.PixelWidth<1120||image.PixelHeight<630||
           Math.Abs(image.PixelWidth/(double)image.PixelHeight-16d/9)>.035||
           words.Any(t=>t.text.Contains("不要了")||t.text.Contains("收下")||t.text.Contains("领取")||
             t.text.Trim() is "战利品" or "已持有" or "获得"))return null;
        var probe=new Reading(null,null,false,"",words,Array.Empty<Item>(),0,image.PixelWidth,image.PixelHeight);
        return MeasureCore(image,words,false,false,probe,true) as CroppedBitmap;
    }
    static bool SmallShelfLayout(BitmapSource image,Int32Rect box,Reading read){
        double sx=box.Width/1280d,sy=box.Height/720d;
        var labels=new List<(int col,double y)>();
        bool leave=false,toast=false;
        var names=new HashSet<string>();
        static string Key(string s)=>string.Concat(s.Where(char.IsLetterOrDigit));
        foreach(var b in read.Words){
            double x=(b.x-box.X)/sx,y=(C(b)-box.Y)/sy;
            if(x<0||x+b.w/sx>1280||y<0||y>720)continue;
            string t=b.text.Trim();
            if(t.Contains("确认")||t.Contains("是否")||t.Contains("算了")||t.Contains("出售"))return false;
            if(x>1040&&y is >480 and <610&&t.Contains("离开"))leave=true;
            if(x>940&&y is >55 and <165&&t.Contains("刷新"))toast=true;
            int c=(int)Math.Round((x-418)/206);
            if(c is >=0 and <=3&&Math.Abs(x-418-c*206)<26&&y is >145 and <575&&
               b.h/sy is >=10 and <=36&&t.Length<=15&&t.Count(a=>a is >= '一' and <= '龥')>=2){
                labels.Add((c,y));
                names.Add(Key(t));
            }
        }
        if(labels.Count is <2 or >20||read.Goods.Any(item=>!names.Contains(Key(item.name)))||
           !labels.Any(a=>labels.Any(b=>a.col!=b.col&&Math.Abs(a.y-b.y)<15)))return false;
        if(!leave&&!toast&&!labels.Any(a=>labels.Where(b=>Math.Abs(a.y-b.y)<15).Select(b=>b.col).Distinct().Count()>=3))return false;
        // Check three independent HUD regions and the merchant's mint
        // touch pad, including its white fingertip. Only copy small tiles.
        int Ink(int x,int y,int dx,int dy,Func<int,int,int,bool> match){
            var tile=new Int32Rect(box.X+(int)(x*sx),box.Y+(int)(y*sy),
                (int)Math.Ceiling(dx*sx),(int)Math.Ceiling(dy*sy));
            int stride=tile.Width*4;
            var pixels=new byte[tile.Height*stride];
            image.CopyPixels(tile,pixels,stride,0);
            int n=0;
            for(int at=0;at<pixels.Length;at+=4)
                if(match(pixels[at+2],pixels[at+1],pixels[at]))n++;
            return (int)(n/(sx*sy));
        }
        return Ink(10,9,56,52,(r,g,b)=>r-g>35&&r-b>20&&r>=66)>=200&&
               Ink(150,8,115,46,(r,g,b)=>b-r>25&&g-r>16&&g>=75)>=260&&
               Ink(1050,5,85,50,(r,g,b)=>g-r>30&&b-r>16&&g>=86)>=96&&
               Ink(4,545,80,65,(r,g,b)=>g-r>34&&b-r>20&&g>=86)>=480&&
               Ink(31,560,42,42,(r,g,b)=>r>170&&g>188&&b>180)>=110;
    }
    // A partly covered shelf can lose every name AND the exit OCR. Check a
    // door only where a game footer or exit label is still present. The
    // upright, crossbar, runner, caption and green rim must move together.
    internal static Reading CheckExitHover(Reading r,BitmapSource image)=>ObserveExit(r,image,out _);
    internal static async System.Threading.Tasks.Task<Reading> CheckEmbedded(Reading r,BitmapSource image){
        var guarded=ObserveExit(r,image,out var small);
        if(small==null||r.SalePending||r.VendorTransition||r.DrawerPending||r.RosterCandidates?.Panel!=null||
           TradeOverlay(r.Words,r.Width,r.Height)!=null)return guarded;
        LiveFrameDeadline.CheckActive();
        var offer=await CompactShelfReader.Read(small,r.Words).ConfigureAwait(false);
        LiveFrameDeadline.CheckActive();
        if(offer==null||!Catalog.Sarkaz)return guarded;
        return guarded with{Shop=offer,Message=offer.Summary,RosterCandidates=null,
            RedChecks=Array.Empty<SarkazRedReview.Hint>(),OrdinaryChecks=Array.Empty<SarkazRedReview.Hint>()};
    }
    static Reading ObserveExit(Reading r,BitmapSource image,out CroppedBitmap? small){
        small=null;
        if(!Catalog.Sarkaz||r.BlockItemHover||r.Map!=null||r.Match!=null||r.Held!=null||r.Shop!=null||
           r.Ambiguous||r.Prompt.Length!=0||r.Event.Length!=0||
           r.MovementPanel||r.MovementObscured||r.Glimpse!=null||r.RosterCandidates?.Opening!=null||
           !image.IsFrozen||r.Width!=image.PixelWidth||r.Height!=image.PixelHeight)return r;
        int w=r.Width,h=r.Height;
        if(w is <800 or >4096||h is <450 or >2400||w/(double)h is <1.3 or >2.65||
           r.Words.Length is 0 or >440||
           image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)return r;
        small=SmallShelf(r,image);
        if(small!=null)return r with{Goods=Array.Empty<Item>(),VendorTransition=true,CoveredTitle=true,
            Message="行商 · 内嵌货架未读清，请停稳后核对标价"};
        if(r.Goods.Length!=0)return FilterRepeatedCaptions(r,image);
        bool label=false,drawer=false,roster=false;
        foreach(var b in r.Words){
            double y=C(b)/h,x=(b.x+b.w*.5)/w;
            string t=b.text.Trim();
            if(x>.08&&x<.98&&y>.36&&y<.96&&(t is "收下" or "确认领取"||t.Contains("不要了")))return r;
            label|=x>.78&&x<.98&&y>.54&&y<.90&&t=="确认离开";
            drawer|=x>.04&&x<.40&&y>.71&&y<.98&&t=="收藏品";
            roster|=x>.43&&x<.94&&y>.71&&y<.98&&(t is "思绪" or "干员" or "编队");
        }
        if(!label&&!(drawer&&roster))return r;
        int x0=w*3/5,y0=h/2,x1=w*94/100,y1=h*94/100;
        var roi=new Int32Rect(x0,y0,w-x0,y1-y0);
        int stride=4*roi.Width;
        var bytes=new byte[stride*roi.Height];
        image.CopyPixels(roi,bytes,stride,0);
        int Index(int x,int y)=>(y-y0)*stride+(x-x0)*4;
        bool Pale(int x,int y){
            int i=Index(x,y);
            return bytes[i]>=118&&bytes[i+1]>=118&&bytes[i+2]>=118;
        }
        bool Door(int post,int top,int n){
            if(post-n<x0||post+2.35*n>=w||top+n>=y1)return false;
            int X(double u)=>post+(int)Math.Round(u*n);
            int Y(double v)=>top+(int)Math.Round(v*n);
            int rim=0,cap=0,baseLine=0,runner=0,gap=0;
            uint columns=0;
            for(int i=0;i<10;i++){
                int k=Index(X(2.3),Y(.08+.088*i));
                if(bytes[k+1]-bytes[k+2]>18&&bytes[k]-bytes[k+2]>11)rim++;
                if(Pale(X(-.64+.06*i),Y(.05)))cap++;
                if(Pale(X(-.25+.022*i),Y(.95)))baseLine++;
            }
            if(rim<7||cap<8||baseLine<6)return false;
            int[] labels=new int[4];
            for(int j=0;j<10;j++){
                int y=Y(.23+.055*j);
                if(!Pale(X(-.13),y))gap++;
                for(int i=0;i<10;i++){
                    if(Pale(X(-.80+.052*i),y)){runner++;columns|=1u<<i;}
                    for(int k=0;k<4;k++)if(Pale(X(.33+.47*k+.043*i),y))labels[k]++;
                }
            }
            return gap>=6&&runner is >=15 and <=76&&System.Numerics.BitOperations.PopCount(columns)>=6&&
                   labels.All(k=>k is >=9 and <=82);
        }
        for(int x=x1-1;x>=x0;x-=Math.Max(1,h/400)){
            int top=y0;
            for(int y=y0;y<y1;y++){
                if(Pale(x,y))continue;
                int n=y-top;
                if(n>.061*h&&n<.12*h&&Door(x,top,n))return r with{VendorTransition=true};
                top=y+1;
            }
        }
        return r;
    }
    // With the title hidden, the icon under the pointer can still be an offer.
    // Only suppress hover on a corroborated overlay. This never creates a shelf.
    static bool UntitledOverlay(Box[] words,int w,int h){
        bool At(Box b,double left,double top,double right,double bottom){
            double x=b.x+b.w*.5,y=C(b);
            return b.w>0&&b.h>0&&b.x>=0&&b.y>=0&&b.x+b.w<=w&&b.y+b.h<=h&&
                   x>left*w&&x<right*w&&y>top*h&&y<bottom*h;
        }
        static string Compact(Box b)=>b.text.Trim().Replace(" ","");
        if(words.Any(b=>At(b,.1,.35,.97,.94)&&
            (Compact(b) is "收下" or "获得" or "确认领取"||b.text.Contains("不要了")||b.text.Contains("选择一个收藏品"))))return false;
        foreach(var t in words){
            if(t.text.Length>20)continue;
            if(At(t,.33,.38,.88,.77)&&(t.text.Contains("购买")||t.text.Contains("出售"))){
                bool question=Compact(t).Contains("是否消耗")||Compact(t).Contains("是否以")||
                    words.Any(b=>At(b,.25,.36,.85,.78)&&b.x<t.x&&t.x-b.x<.25*w&&
                        Math.Abs(C(b)-C(t))<.027*h&&Compact(b) is "是否消耗" or "是否以");
                if(question&&words.Any(b=>At(b,.27,.43,.78,.87)&&Compact(b)=="算了"&&
                    C(b)-C(t)>.035*h&&C(b)-C(t)<.14*h&&Math.Abs(t.x-b.x)<.28*w))return true;
            }
            if(At(t,.78,.56,.977,.92)&&Compact(t)=="确认离开"){
                bool listing=words.Any(b=>At(b,.32,.46,.86,.93)&&b.x<t.x&&Math.Abs(C(t)-C(b))<.075*h&&
                    (Compact(b) is "价格" or "售罄"||(Compact(b).Length is 1 or 2)&& Compact(b).All(c=>c is >= '0' and <= '9')));
                if(listing||words.Any(b=>At(b,.48,.10,.96,.30)&&b.text.Length<=5&&
                    (b.text.Contains("购买")||b.text.Contains("出售"))))return true;
            }
            if(At(t,.055,.41,.30,.78)&&t.text.Length<=12&&(t.text.Contains("商人坎诺")||
               t.text.Contains("古怪商人")||t.text.StartsWith("古")&&t.text.Contains("商人"))&&
               words.Any(b=>At(b,.05,.43,.34,.84)&&Math.Abs(b.x-t.x)<.04*w&&
                 C(b)-C(t)>.019*h&&C(b)-C(t)<.073*h&&b.text.Length>=3&&
                 (b.text.Contains("划算")||b.text.Contains("交易")||b.text.Contains("买卖"))))return true;
        }
        return false;
    }
    // Last-resort classification only: no offer, holder, sale, wallet or
    // positive inventory inference may come from the trader in the background.
    // Last-resort name spotting can see catalogue entries through a trader
    // dialog or a map dissolving into the shop. These cues can only remove
    // unverified generic names. They cannot create a shelf or a purchase.
    internal static Reading FilterLooseGoods(Reading r){
        if(!Catalog.Sarkaz||r.Held!=null||r.Shop!=null||r.Map!=null||
           r.Match!=null||r.Ambiguous||r.DrawerPending||r.Prompt.Length!=0||r.Event.Length!=0||
           r.Width<640||r.Height<360||r.Words.Length is <2 or >440)return r;
        if(r.Goods.Length==0)return UntitledOverlay(r.Words,r.Width,r.Height)?r with{VendorTransition=true}:r;
        if(r.Words.Length<4)return r;
        var words=r.Words;
        int w=r.Width,h=r.Height;
        // The loot panel has its own exit confirmation. Never discard it
        // just because a player is about to leave without collecting.
        bool Button(Box b)=>C(b)>.48*h&&C(b)<.92*h&&b.x>.065*w&&b.x<.94*w&&
            (b.text.Trim() is "收下" or "获得" or "不要了" or "确认领取"||b.text.StartsWith("不要了，"));
        var loot=words.Where(Button).ToArray();
        if(loot.Any(a=>loot.Any(b=>Math.Abs(a.x-b.x)>.095*w&&Math.Abs(C(a)-C(b))<.025*h))||
           loot.Length>0&&words.Any(t=>t.text.Contains("不要了")||t.text.Contains("选择一个收藏品")))return r;
        // A floating comment or effect line mentioning a vendor, cost or
        // acquisition is not an action. Require local evidence on the panel.
        bool merchant=words.Any(t=>t.x>=0&&t.x<.29*w&&C(t)>.44*h&&C(t)<.80*h&&
            t.text.StartsWith("古怪商人")&&t.text.Length is >=4 and <=12&&
            words.Any(a=>Math.Abs(a.x-t.x)<.027*w&&C(a)-C(t)>.019*h&&C(a)-C(t)<.073*h&&a.text.Length>=2));
        bool question=words.Any(t=>t.x>.31*w&&t.x<.83*w&&C(t)>.39*h&&C(t)<.82*h&&
            t.text.Length<=18&&(t.text.Contains("购买")||t.text.Contains("出售"))&&
            (t.text.Contains("是否消耗")||words.Any(a=>a.x>.25*w&&a.x<t.x&&t.x-a.x<.26*w&&
                ((Math.Abs(C(t)-C(a))<.031*h&&a.text.Length<=8&&a.text.EndsWith("消耗"))||
                 (C(a)-C(t)>.033*h&&C(a)-C(t)<.126*h&&a.text.Trim()=="算了")))));
        bool exit=words.Any(t=>t.x>.77*w&&t.x<.97*w&&C(t)>.56*h&&C(t)<.91*h&&
            t.text.Length<=6&&t.text.StartsWith("确认离")&&
            words.Any(b=>b.x>.31*w&&b.x<t.x&&C(b)<C(t)&&C(b)>.31*h&&
                r.Goods.Any(item=>Key(item.name)==Key(b.text))));
        if(!merchant&&!question&&!exit&&!Grid()){
            // A partial reward or a separate, valid name still deserves review.
            if(loot.Length!=0)return r;
            bool fading=FadedShelf();
            bool impression=!fading&&ImpressionGuide();
            bool roster=!fading&&!impression&&RosterPanel();
            bool superimposed=roster&&OverlappingRows();
            bool Unsupported(Item i){
                if(!impression&&!roster)return false;
                var mentions=words.Where(t=>Title(i,t)).ToArray();
                // A real occurrence elsewhere wins, even with a matching caption.
                return mentions.Length!=0&&mentions.All(t=>impression?
                    UnlockText(t)||t.x<.33*w&&C(t)<.14*h&&t.h<.038*h:
                    t.x<.62*w&&C(t)<.14*h&&t.h<.038*h||superimposed&&RowName(t));
            }
            var keep=fading?Array.Empty<Item>():r.Goods.Where(i=>!OutsidePanel(i)&&!Unsupported(i)).ToArray();
            if(keep.Length==r.Goods.Length)return r;
            return r with{Goods=keep,VendorTransition=fading||(impression||roster)&&keep.Length==0,Message=keep.Length>0?r.Message:
                r.Message.Replace("读到物品名称，请在藏品页核对","请在奖励页或展开收藏品后核对物品")};
        }
        return r with{Goods=Array.Empty<Item>(),RosterCandidates=null,CoveredTitle=true,VendorTransition=true,
            Message="画面切换中 · 请停在货架或展开收藏品后再核对"};

        static string Key(string s)=>string.Concat(s.Where(char.IsLetterOrDigit));
        bool Title(Item i,Box b)=>Key(i.name)==Key(b.text)||
            (i.name.Contains('-')&&i.name.Replace('-','一')==b.text.Trim());
        // The permanent unlock list says a collectible *can* be obtained.
        // Require aligned numbered rows as well as the impression panel itself.
        bool ImpressionGuide(){
            if(!words.Any(t=>t.x>.50*w&&C(t)>.10*h&&
                (t.text.Contains("加深")||t.text.Contains("永久固化"))))return false;
            var rows=words.Where(t=>t.x>.46*w&&t.x<.72*w&&C(t)>.14*h&&C(t)<.70*h&&
                t.text.Length>=2&&t.text[0]=='§'&&t.text[1] is >= '1' and <= '5').ToArray();
            return rows.Length is >=2 and <=10&&rows.Any(a=>rows.Any(b=>
                b.text[1]>a.text[1]&&Math.Abs(a.x-b.x)<.025*w&&
                (C(b)-C(a))/h/(b.text[1]-a.text[1]) is >.052 and <.105));
        }
        bool UnlockText(Box b){
            if(b.x<.63*w||b.x>.93*w||C(b)<.17*h||C(b)>.67*h)return false;
            // The OCR may split a line into several boxes. Keep their reading order.
            var line=string.Concat(words.Where(t=>t.x>.43*w&&t.x<b.x&&b.x-t.x<.33*w&&
                Math.Abs(C(t)-C(b))<.024*h).OrderBy(t=>t.x).Select(t=>t.text.Trim()));
            return line.Contains("可以")&&(line.Contains("获得")||line.Contains("收藏品")||
                line.EndsWith("得收品"));
        }
        // Roster comments and the merchant list fading behind the roster are
        // outside the inventory. Keep the bottom HUD and all roster evidence.
        bool RosterPanel(){
            if(!words.Any(t=>t.x>.63*w&&t.x<.81*w&&C(t)>.90*h&&t.text.Trim()=="收起")||
               !words.Any(t=>t.x<.28*w&&C(t)>.35*h&&C(t)<.55*h&&t.text.StartsWith("分支")))return false;
            return words.Any(t=>t.x<.24*w&&C(t)>.90*h&&t.text.Trim()=="收藏品")||
                words.Any(t=>t.x<.21*w&&C(t)>.18*h&&C(t)<.35*h&&t.text.Contains("轻触右侧干员"));
        }
        bool RowName(Box t)=>C(t)>.76*h&&C(t)<.89*h&&t.x>.25*w&&t.x<.89*w;
        bool OverlappingRows(){
            if(r.Goods.Length is <3 or >5||w/(double)h is <1.70 or >1.85)return false;
            var levels=words.Where(t=>t.x>.35*w&&C(t)>.17*h&&C(t)<.77*h&&
                Key(t.text) is {Length:2} level&&level.All(char.IsDigit)).ToArray();
            if(levels.Length<3||!levels.Any(a=>levels.Any(b=>Math.Abs(a.x-b.x)<.02*w&&
                (C(b)-C(a))/h is >.16 and <.22)&&levels.Any(c=>Math.Abs(a.x-c.x)<.02*w&&
                (C(c)-C(a))/h is >.34 and <.42)))return false;
            var names=words.Where(t=>RowName(t)&&r.Goods.Any(i=>Title(i,t))).OrderBy(t=>t.x).ToArray();
            return names.Length==r.Goods.Length&&r.Goods.All(i=>names.Any(t=>Title(i,t)))&&
                names.Skip(1).Select((t,n)=>Math.Abs(C(t)-C(names[0]))<.022*h&&
                    (t.x-names[n].x)/w is >.14 and <.18).All(v=>v);
        }
        // Link the exact name to the caption band or the operator skill column.
        // An identical title in the body must not be cleared with the caption.
        bool OutsidePanel(Item item){
            var name=item.name;
            if(!words.Any(t=>(r.Goods.Length==1||C(t)<.09*h)&&t.text.Trim()==name))return false;
            var source=words.Where(t=>Title(item,t)).ToArray();
            if(r.Goods.Length>1){
                // Floating comments above the thought list. Keep the list itself.
                return source.All(t=>C(t)<.09*h)&&
                    words.Any(t=>t.x<.22*w&&C(t)>.16*h&&C(t)<.32*h&&t.text.Trim()=="思维负荷"&&
                        words.Any(u=>Math.Abs(u.x-t.x)<.035*w&&C(u)>.54*h&&C(u)<.78*h&&u.text.Trim()=="负荷干员"))&&
                    r.Goods.Any(i=>i!=item&&words.Any(t=>C(t)>.19*h&&C(t)<.81*h&&t.x>.24*w&&t.text.Trim()==i.name));
            }
            if(source.All(t=>C(t)<.30*h)){
                bool repeated=words.Count(t=>C(t)<.32*h&&t.text.Length>name.Length&&t.text.Contains(name))>=3;
                if(!repeated&&source.Any(t=>C(t)>=.22*h))return false;
                if(repeated&&words.Any(t=>t.x>.21*w&&t.x<.61*w&&C(t)<.25*h&&
                    t.text.Contains("干员")&&t.text.Contains("负荷"))&&
                    words.Any(t=>t.x>.4*w&&t.x<.61*w&&C(t)>.64*h&&C(t)<.89*h&&Key(t.text)=="确认"))return true;
                return words.Any(t=>t.x>.62*w&&C(t)>.47*h&&C(t)<.86*h&&t.h>.03*h&&Key(t.text)=="出发前往"&&
                    words.Any(u=>Math.Abs(t.x-u.x)<.15*w&&
                        ((C(u)-C(t)>.01*h&&C(u)-C(t)<.08*h&&u.text.StartsWith("READY"))||
                         (C(u)>.16*h&&C(u)<.41*h&&u.h>.027*h&&u.text.Contains("行商"))||
                         (repeated&&u.text.Trim()=="编队"&&Math.Abs(t.x-u.x)<.035*w&&C(u)-C(t)>.15*h&&C(u)-C(t)<.26*h))));
            }
            return words.Any(t=>t.x>.70*w&&C(t)>.73*h&&Key(t.text)=="确认招募")&&
                words.Any(t=>t.x<.26*w&&C(t)>.23*h&&C(t)<.55*h&&t.text.Trim()=="技能"&&
                    words.Any(u=>u.x-t.x>.06*w&&u.x-t.x<.19*w&&Math.Abs(C(u)-C(t))<.025*h&&u.text.StartsWith("分支"))&&
                    source.All(b=>Math.Abs(b.x-t.x)<.065*w&&C(b)>C(t)+.045*h&&C(b)<.84*h));
        }
        // The bottom HUD locates a native or inset game. Check a square two-row
        // lattice against it and require independent ticket/price or exit evidence.
        bool FadedShelf(){
            if(r.Goods.Length>8||w/(double)h is <1.70 or >1.85)return false;
            var bar=words.FirstOrDefault(t=>t.x>.08*w&&t.x<.25*w&&C(t)>.80*h&&t.text.Trim()=="收藏品");
            if(bar==null||!words.Any(t=>t.x>.65*w&&Math.Abs(C(t)-C(bar))<.034*h&&
                t.text.Trim() is "干员" or "编队"))return false;
            double step=3.5*bar.w;
            if(step<.23*h||step>.32*h)return false;
            double X(Box b)=>(b.x-bar.x)/step-1.30;
            int Col(Box b)=>(int)Math.Round(X(b));
            var cells=words.Where(b=>C(b)>.16*h&&C(b)<C(bar)-.07*h&&b.text.Length is >=3 and <=17&&
                b.text.Count(v=>v is >= '一' and <= '龥')>=3&&Col(b) is >=0 and <=3&&Math.Abs(X(b)-Col(b))<.21).ToArray();
            if(cells.Length is <3 or >40)return false;
            foreach(var row in cells.Where(t=>C(t)<.56*h)){
                var top=cells.Where(t=>Math.Abs(C(t)-C(row))<.075*step).ToArray();
                var next=cells.Where(t=>Math.Abs(C(t)-C(row)-step)<.075*step).ToArray();
                int n=top.Select(Col).Distinct().Count();
                if(n<2||next.Length==0||!r.Goods.All(i=>top.Any(b=>Title(i,b))||next.Any(b=>Title(i,b))))continue;
                if(words.Any(t=>!top.Contains(t)&&!next.Contains(t)&&r.Goods.Any(i=>Title(i,t))))continue;
                if(n>=3&&top.Any(t=>t.text.EndsWith("招募券"))&&next.Any(t=>top.Any(u=>Col(u)==Col(t)))&&
                   (n==4||next.Select(Col).Distinct().Count()>=2&&next.Any(b=>r.Goods.Any(i=>Title(i,b))&&words.Any(p=>
                    p.text.Length is 1 or 2&&p.text.All(v=>v is >= '0' and <= '9')&&
                    Math.Abs((p.x-b.x)/step-.64)<.18&&Math.Abs((C(p)-C(b))/step-.75)<.09))))return true;
                if(r.Goods.Length>=3&&top.Where(b=>r.Goods.Any(i=>Title(i,b))).Select(Col).Distinct().Count()>=2&&
                   next.Any(b=>r.Goods.Any(i=>Title(i,b)))&&
                   words.Any(t=>t.x>.76*w&&Math.Abs((C(t)-C(row))/step-.69)<.12&&
                    t.h>.115*step&&t.text.Length<=6&&t.text.Contains("确认")))return true;
            }
            return false;
        }
        bool Grid(){
            if(w/(double)h is <1.70 or >1.85)return false;
            var cells=new List<(int col,double y,string title)>();
            foreach(var b in words){
                int c=(int)Math.Round((b.x/w-.322)/.164);
                if(c<0||c>3||Math.Abs(b.x/w-.322-.164*c)>=.026||
                    C(b)/h is <=.17 or >=.85||b.text.Length is <3 or >17||
                    b.text.Count(v=>v is >= '一' and <= '龥')<3)continue;
                cells.Add((c,C(b)/h,b.text));
            }
            if(cells.Count is <4 or >40)return false;
            foreach(var first in cells.Where(p=>p.y<=.55)){
                bool Top(double y)=>Math.Abs(y-first.y)<.028;
                bool Next(double y)=>Math.Abs(y-first.y-.292)<.028;
                var cols=cells.Where(v=>Top(v.y)).Select(v=>v.col).Distinct().ToArray();
                if(cols.Length<3||!cells.Any(v=>Next(v.y)&&cols.Contains(v.col)))continue;
                if(words.Any(t=>t.x>.25*w&&t.text.Trim()=="价格"&&C(t)/h-first.y is >.126 and <.23))return true;
                int hits=cells.Where(v=>(Top(v.y)||Next(v.y))&&
                    r.Goods.Any(item=>Key(item.name)==Key(v.title))).Select(v=>Key(v.title)).Distinct().Count();
                if(hits>=2||cols.Length==4&&hits==1)return true;
            }
            return false;
        }
    }
    internal static Stall? UnresolvedTrade(Box[] words,int w,int h){
        if(!Catalog.Sarkaz||words.Length is <5 or >440||w<640||h<360)return null;
        bool keeper=StillTrading(words,w,h);
        bool leave=words.Any(t=>t.x>.69*w&&C(t)>.59*h&&C(t)<.91*h&&t.text.Contains("离开"));
        bool account=words.Any(t=>t.x>.21*w&&t.x<.67*w&&C(t)>.13*h&&C(t)<.54*h&&t.text.Contains("投资系统"))&&
            words.Any(t=>t.x>.21*w&&t.x<.67*w&&C(t)<.55*h&&t.text.Contains("当前余额"));
        bool pricing=words.Any(t=>t.x>.24*w&&C(t)>.18*h&&C(t)<.90*h&&t.text=="价格");
        if(!(ShelfCues(words,w,h)||keeper&&pricing&&account&&leave||TradeContext(words,w,h)))return null;
        string status=words.Any(t=>t.x>.69*w&&C(t)>.59*h&&t.text.Contains("确认离开"))?
            "正在确认离开，请返回货架后再读":"货架未读清，请露出买卖页签和标价后再读";
        return new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · "+status};
    }
    static bool ModalCues(Box[] words,int w,int h){
        bool Inside(Box b)=>b.x>w*.20&&b.x<w*.90&&C(b)>h*.32&&C(b)<h*.82;
        return words.Any(b=>Inside(b)&&(b.text.Contains("是否消耗")||b.text.Contains("是否以")))&&
            words.Any(b=>Inside(b)&&(b.text.Contains("购买")||b.text.Contains("出售")));
    }
    // Streaming comments can obscure any one of the merchant, the price
    // words or the account banner. Two independent regions may request
    // ONLY a four-seam / outside-text check. Never authorize the purchase
    // pane, or strip bars on a plain game window, from these weaker cues.
    static bool StreamCues(Box[] words,int w,int h){
        if(words.Length is <5 or >440)return false;
        bool trader=words.Any(b=>b.x<w*.34&&C(b)>h*.42&&C(b)<h*.94&&
            (b.text.Contains("坎诺特")||b.text.Contains("碰碰商品")));
        bool prices=words.Count(b=>b.x>w*.24&&b.x<w*.98&&C(b)>h*.16&&C(b)<h*.94&&b.text=="价格")>=2;
        if(trader&&prices)return true;
        if(!trader&&!prices)return false;
        return words.Any(b=>b.x>w*.23&&C(b)<h*.5&&
                   (b.text.Contains("刷新")||b.text.Contains("投资")||b.text.Contains("购买")||b.text.Contains("余额")))||
               words.Any(b=>b.x>w*.62&&C(b)>h*.5&&b.text.Contains("离开"));
    }
    internal static BitmapSource? FramedShelf(BitmapSource image,Box[] words)=>FrameCore(image,words,false);
    // A merchandise tooltip can cover the merchant and all price words.
    // Only test missing evidence after a direct read would otherwise be actionable.
    // This second pass is veto-only. Never run another crop OCR or expose a price.
    internal static bool InsetBehindOffer(BitmapSource image,Box[] words)=>FrameCore(image,words,true)!=null;
    internal static CroppedBitmap? MeasuredView(BitmapSource image,Box[] words)=>
        (MarkedCore(image,words,false,true)??MarkedCore(image,words,true,true)) as CroppedBitmap;
    // Only the drawer may make a second pass over a pale upper seam.
    // Keep the merchant's frame and price/confirmation thresholds intact.
    internal static CroppedBitmap? PaleDrawerView(BitmapSource image,Box[] words)=>
        (MeasureCore(image,words,false,true,null,true)??MeasureCore(image,words,true,true,null,true)) as CroppedBitmap;
    static BitmapSource? FrameCore(BitmapSource image,Box[] words,bool vetoOnly)=>MarkedCore(image,words,vetoOnly,false);
    static BitmapSource? MarkedCore(BitmapSource image,Box[] words,bool vetoOnly,bool forDrawer,Reading? small=null)=>
        MeasureCore(image,words,vetoOnly,forDrawer,small,false);
    static BitmapSource? MeasureCore(BitmapSource image,Box[] words,bool vetoOnly,bool forDrawer,Reading? small,bool pale){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(!Catalog.Sarkaz||w<920||w>4096||h<510||h>2560||
           image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)return null;
        bool streamOnly=!ShelfCues(words,w,h)&&!ModalCues(words,w,h);
        bool needsVeto=streamOnly&&!StreamCues(words,w,h);
        if(vetoOnly!=needsVeto)return null;
        const int lines=15;
        // Sample interior scan lines to ignore rounded corners and a small watermark.
        int Edge(bool vertical,bool end){
            int span=vertical?w:h,cross=vertical?h:w,limit=(int)(span*.29);
            var strip=new byte[4*(limit+6)];
            var scores=new int[limit];
            var support=new int[limit];
            for(int k=0;k<lines;k++){
                int center=(int)(cross*(.30+.40*(k+.5)/lines));
                int first=end?span-limit-6:0;
                var rect=vertical?new Int32Rect(first,center,limit+6,1):new Int32Rect(center,first,1,limit+6);
                image.CopyPixels(rect,strip,vertical?strip.Length:4,0);
                int Lum(int p){
                    int n=4*(end?limit+5-p:p);
                    return (strip[n]+2*strip[n+1]+strip[n+2])>>2;
                }
                for(int j=2;j<limit;j++){
                    int outer=Lum(j-1),difference=outer-Lum(j);
                    // Compression can split one edge across adjacent pixels.
                    // Require wider contrast for support, peak gradient for its position.
                    if(Lum(j-2)<150||Lum(j-2)-Lum(j+1)<86||Lum(Math.Max(j-4,0))<145||Lum(Math.Max(j-3,0))-Lum(j+3)<80)continue;
                    scores[j]+=difference;support[j]++;
                }
                if(k==5&&support.Max()<2)return 0;
            }
            int best=0;
            for(int i=1;i<limit;i++)
                if((support[i]>=10||support[i]==9&&scores[i]>lines*86)&&scores[i]>scores[best])best=i;
            if(best==0||scores[best]<lines*52)return 0;
            return end?span-best:best;
        }
        // Some streams use a textured background with a centred player.
        // Demand matching vertical seams and independent top AND bottom
        // contrast at the resulting 16:9 height. Never assume a scale.
        Int32Rect Window(){
            const int samples=25;
            int Side(bool end){
                int max=(int)(w*.16),start=end?w-max-1:0;
                var strip=new byte[(max+1)*4];
                var score=new int[max];var votes=new int[max];
                for(int k=0;k<samples;k++){
                    int y=(int)(h*(.16+.68*(k+.5)/samples));
                    image.CopyPixels(new Int32Rect(start,y,max+1,1),strip,strip.Length,0);
                    for(int j=(int)(w*.025);j<max;j++){
                        int p=4*(end?max-j:j);
                        int gap=Math.Abs((strip[p]+2*strip[p+1]+strip[p+2])/4-
                            (strip[p-4]+2*strip[p-3]+strip[p-2])/4);
                        if(gap>=18)votes[j]++;
                        score[j]+=Math.Min(gap,100);
                    }
                    if(k==7&&votes.Max()<4)return 0;
                }
                int best=0;
                for(int j=1;j<max;j++)if(votes[j]>=19&&score[j]>score[best])best=j;
                return score[best]>=40*samples?best:0;
            }
            int l=Side(false);if(l==0)return default;
            int r=Side(true);if(r==0||Math.Abs(l-r)>Math.Max(3,w/400))return default;
            int width=w-l-r,height=(int)Math.Round(width*9d/16),gap=h-height;
            if(width<760||height<420||gap<22||height<h*.68)return default;
            int first=Math.Max(5,(int)(gap*.30)),last=Math.Min(gap-6,(int)(gap*.70));
            if(last<first)return default;
            int len=last-first+1;
            var strip=new byte[4*(len+5)];
            var score=new int[len];
            int[] Border(int offset){
                var votes=new int[len];
                for(int k=0;k<samples;k++){
                    int x=l+(int)(width*(.16+.68*(k+.5)/samples));
                    image.CopyPixels(new Int32Rect(x,offset+first-3,1,len+5),strip,4,0);
                    for(int j=0;j<len;j++){
                        int p=4*j;
                        int d=Math.Abs((strip[p]+2*strip[p+1]+strip[p+2])/4-
                            (strip[p+20]+2*strip[p+21]+strip[p+22])/4);
                        if(d>=6)votes[j]++;
                        score[j]+=Math.Min(d,16);
                    }
                }
                return votes;
            }
            var startVotes=Border(0);var endVotes=Border(height);
            int peak=-1;
            for(int j=0;j<len;j++)
                if(startVotes[j]>=14&&endVotes[j]>=14&&score[j]>=samples*16&&
                   (peak<0||score[j]>score[peak]))peak=j;
            return peak>=0?new Int32Rect(l,first+peak,width,height):default;
        }
        // Clean mattes and streaming bars can touch two edges of the
        // viewport. Measure the first shared break along each normal. A
        // plain black band may just be a native letterbox. Only guard a
        // matching pair around a measured game rectangle. Never infer its origin.
        Int32Rect Matte(){
            const int count=23;
            (int gap,int dark) Border(bool vertical,bool end){
                int span=vertical?w:h,cross=vertical?h:w,limit=(int)(span*.23);
                var strip=new byte[(limit+1)*4];
                var votes=new int[limit+1];int black=0,flat=0;
                for(int k=0;k<count;k++){
                    int at=(int)(cross*(.18+.64*(k+.5)/count));
                    int first=end?span-limit-1:0;
                    var band=vertical?new Int32Rect(first,at,limit+1,1):new Int32Rect(at,first,1,limit+1);
                    image.CopyPixels(band,strip,vertical?strip.Length:4,0);
                    int p=end?4*limit:0;
                    if(Math.Max(strip[p],Math.Max(strip[p+1],strip[p+2]))<17)black++;
                    int d=end?-4:4;
                    int i=1;
                    for(;i<=limit;i++){
                        int q=p+d*i;
                        if(Math.Abs(strip[p]-strip[q])>1||Math.Abs(strip[p+1]-strip[q+1])>1||
                           Math.Abs(strip[p+2]-strip[q+2])>1)break;
                    }
                    if(i>=6&&i<=limit){votes[i]++;flat++;}
                    if(k==10&&flat<4)return default;
                }
                int gap=0;
                // Sub-six-pixel fringes commonly come from compression and window outlines.
                for(int i=6;i<=limit;i++)if(votes[i]>votes[gap])gap=i;
                // Pure black letterboxing is not proof of a separate stream.
                // For narrow dark strips require near-unanimous, matching seams.
                return votes[gap]>=(black>=count-2&&gap<span*.04?count-1:14)?(gap,black):default;
            }
            var top=Border(false,false);var bottom=Border(false,true);
            if(top.gap+bottom.gap<2)return default;
            var left=Border(true,false);var right=Border(true,true);
            int wide=w-left.gap-right.gap,tall=h-top.gap-bottom.gap;
            if(wide==w&&(top.gap==0||bottom.gap==0||Math.Abs(top.gap-bottom.gap)>2||
                top.dark+bottom.dark>=count*1.75&&Math.Abs(wide/(double)tall-16d/9)>.006))return default;
            if(wide<Math.Max(760,.68*w)||tall<Math.Max(420,.68*h)||
               wide/(double)tall is <1.43 or >2.37)return default;
            return new Int32Rect(left.gap,top.gap,wide,tall);
        }
        // Off-centre textured stream. The four seams must be independently
        // visible, the window rectangular and text present outside the game.
        Int32Rect Stream(){
            if(!words.Any(b=>b.x>.75*w&&C(b)>.24*h&&C(b)<.86*h)||
                !words.Any(b=>C(b)>.86*h&&b.x>.13*w&&b.x<.86*w))return default;
            const int count=25;
            (int inset,int quality)[] Rail(bool vertical,bool end,double phase=.5){
                int span=vertical?w:h,cross=vertical?h:w,limit=(int)(span*.26);
                var strip=new byte[4*(limit+1)];var votes=new int[limit];var score=new int[limit];
                for(int k=0;k<count;k++){
                    int at=(int)(cross*(.17+.66*(k+phase)/count));
                    int first=end?span-limit-1:0;
                    var band=vertical?new Int32Rect(first,at,limit+1,1):new Int32Rect(at,first,1,limit+1);
                    image.CopyPixels(band,strip,vertical?strip.Length:4,0);
                    for(int j=3;j<limit;j++){
                        int i=4*(end?limit+1-j:j);
                        int delta=Math.Max(Math.Abs(strip[i]-strip[i-4]),
                            Math.Max(Math.Abs(strip[i+1]-strip[i-3]),Math.Abs(strip[i+2]-strip[i-2])));
                        if(delta>=15)votes[j]++;
                        score[j]+=Math.Min(80,delta);
                    }
                    if(k==10&&votes.Max()<4)return Array.Empty<(int,int)>();
                }
                // With a light recruitment page against a white broadcast
                // border require a larger consensus, not the usual contrast.
                bool light=pale&&forDrawer&&!vertical&&!end;
                return Enumerable.Range(3,limit-3).Where(i=>votes[i]>=(light?17:forDrawer?14:16)&&score[i]>=count*(light?15:25))
                    .OrderByDescending(i=>score[i]).Take(6).Select(i=>(i,score[i])).ToArray();
            }
            var left=Rail(true,false);if(left.Length==0)return default;
            var right=Rail(true,true);if(right.Length==0)return default;
            var top=Rail(false,false);
            if(top.Length==0&&pale&&forDrawer){
                // A thin pale seam can alias the centre samples. Probe both
                // quarter points of each interval. Each set must independently
                // pass the original vote and contrast tests at the same row.
                var a=Rail(false,false,.25);
                if(a.Length==0)return default;
                var b=Rail(false,false,.75);
                top=(from p in a join q in b on p.inset equals q.inset
                     select (p.inset,Math.Min(p.quality,q.quality))).ToArray();
            }
            if(top.Length==0)return default;
            var bottom=Rail(false,true);
            // A chat panel or footer can have stronger lines than the
            // game. Score closed rectangles jointly, never a single edge.
            Int32Rect pick=default;double best=0;
            foreach(var l in left)foreach(var r in right){
                int width=w-l.inset-r.inset;
                if(width<Math.Max(760,(small==null ? .68 : .65)*w)||Math.Abs(l.inset-r.inset)<.04*w)continue;
                foreach(var t in top)foreach(var b in bottom){
                    int height=h-t.inset-b.inset;
                    if(height<Math.Max(420,(small==null ? .68 : .65)*h))continue;
                    double error=Math.Abs(width/(double)height-16d/9);
                    if(error>.033)continue;
                    double quality=l.quality+r.quality+t.quality+b.quality-error*count*1100;
                    if(quality<=best)continue;
                    var candidate=new Int32Rect(l.inset,t.inset,width,height);
                    if(small!=null&&(width>=w*.68||height>=h*.68||!SmallShelfLayout(image,candidate,small)))continue;
                    pick=candidate;
                    best=quality;
                }
            }
            if(best<=0)return default;
            bool Outside(Box b)=>b.x+b.w<pick.X-2||b.x>pick.X+pick.Width+2||
                C(b)<pick.Y-4||C(b)>pick.Y+pick.Height+4;
            return words.Count(b=>Outside(b)&&b.text.Length>=2)>=3?pick:default;
        }
        if(pale){
            var inset=Stream();
            if(inset.Width==0)return null;
            var view=new CroppedBitmap(image,inset);view.Freeze();
            return view;
        }
        int left=streamOnly?0:Edge(true,false);
        int right=left==0?0:Edge(true,true);
        int top=right==0?0:Edge(false,false);
        int bottom=top==0?0:Edge(false,true);
        int wide=right-left,tall=bottom-top;
        var rect=wide>=w*.68&&wide>=760&&tall>=h*.68&&tall>=420&&
            Math.Abs(wide/(double)tall-16d/9)<=.022?
            new Int32Rect(left,top,wide,tall):streamOnly?default:Window();
        if(!streamOnly&&rect.Width==0)rect=Matte();
        if(rect.Width==0)rect=Stream();
        if(rect.Width==0)return null;
        var local=new CroppedBitmap(image,rect);
        local.Freeze();
        return local;
    }
    // Only for the wide game inside a separately identified broadcast.
    // The merchant stays at the left, the wallet at the right. The shelf
    // has its own offset, verified again by the switch and price columns.
    internal static BitmapSource? LetterboxRack(CroppedBitmap view,Box[] outer,Box[] inside){
        var rect=view.SourceRect;int w=view.PixelWidth,h=view.PixelHeight;
        if(!Catalog.Sarkaz||w is <960 or >3072||h<500||Math.Abs(w/(double)h-16d/9)>.035||
           view.Format!=PixelFormats.Bgra32&&view.Format!=PixelFormats.Pbgra32&&view.Format!=PixelFormats.Bgr32||
           outer.Count(b=>b.text.Length>=2&&(b.x+b.w<rect.X-2||b.x>rect.X+w+2||
               C(b)<rect.Y-4||C(b)>rect.Y+h+4))<3)return null;
        bool Merchant(string t)=>t.Contains("坎诺特")||t.Contains("碰碰商品");
        if(!inside.Any(b=>b.x<w*.30&&C(b)>h*.42&&C(b)<h*.86&&Merchant(b.text))&&
           !outer.Any(b=>b.x>=rect.X&&b.x<rect.X+w*.30&&C(b)>rect.Y+h*.42&&C(b)<rect.Y+h*.86&&Merchant(b.text)))return null;
        // Require a continuous dark band, followed by visible content
        // across several rows at both ends. Never trim a single dark edge.
        var row=new byte[w*4];
        int Bar(bool bottom){
            int Row(int step){
                int y=bottom?h-1-step:step,alive=0;
                view.CopyPixels(new Int32Rect(0,y,w,1),row,row.Length,0);
                for(int i=0;i<64;i++){
                    int p=4*(int)(w*(.06+i*.88/64));
                    if(row[p]+2*row[p+1]+row[p+2]>=55)alive++;
                }
                return alive;
            }
            int bad=0;
            for(int j=4;j<h*.20;j++){
                int n=Row(j);
                if(n<9)continue;
                if(n>21&&Row(j+1)>24&&Row(j+2)>18&&Row(j+3)>18)return j;
                if(++bad>5)return 0;
            }
            return 0;
        }
        int top=Bar(false);
        if(top<h*.055)return null;
        int bottom=Bar(true),tall=h-top-bottom;
        if(bottom<h*.055||Math.Abs(top-bottom)>Math.Max(6,h/100)||tall<420||
           w/(double)tall is <2.02 or >2.42)return null;
        LiveFrameDeadline.CheckActive();
        int width=(int)Math.Round(tall*16d/9),left=(int)Math.Round((w-width)*.60);
        var section=new CroppedBitmap(view,new Int32Rect(left,top,width,tall));
        section.Freeze();
        var rack=new TransformedBitmap(section,new ScaleTransform(1280d/width,720d/tall));
        rack.Freeze();
        if(rack.PixelWidth!=1280||rack.PixelHeight!=720)return null;
        var strip=new byte[4*211*29];int green=0,white=0,opposite=0;
        var cyan=new int[29];
        rack.CopyPixels(new Int32Rect(970,121,211,29),strip,211*4,0);
        for(int y=0;y<29;y++)for(int x=0;x<211;x++){
            int i=4*(y*211+x);
            bool on=strip[i+1]>78&&strip[i+1]-strip[i+2]>29&&strip[i+1]-strip[i]>11;
            if(x>=132&&on)opposite++;
            // SELL uses cyan while BUY uses green. Reject a split frame
            // with two active switches, including a partially visible SELL.
            if(x>=132&&strip[i+1]>80&&strip[i+1]-strip[i+2]>32&&strip[i]-strip[i+2]>32&&
               Math.Abs(strip[i+1]-strip[i])<24)cyan[y]++;
            if(x>=74)continue;
            if(on)green++;
            if(Math.Min(strip[i],Math.Min(strip[i+1],strip[i+2]))>161)white++;
        }
        if(green<860||white<160||opposite>180||cyan.Sum()>=400&&cyan.Count(t=>t>=16)>=12)return null;
        // During a crossfade the green confirm button persists even after
        // its text disappears. Check both long edges, away from the cursor.
        bool Edge(int center,int sign){
            const int span=289;
            var band=new byte[4*span*20];
            rack.CopyPixels(new Int32Rect(694,center-10,span,20),band,span*4,0);
            var sums=new int[20];
            for(int j=0;j<20;j++)for(int k=0;k<span;k++){
                int p=4*(j*span+k);
                sums[j]+=band[p+1]-band[p+2];
            }
            for(int y=4;y<=15;y++){
                int step=0;
                for(int j=1;j<=3;j++)step+=sums[y+j]-sums[y-j];
                if(sign*step>=8*span*3)return true;
            }
            return false;
        }
        return Edge(468,1)&&Edge(518,-1)?null:rack;
    }
    internal static bool RackLabels(Box[] words)=>RackEvidence(words,2);
    static bool RackEvidence(Box[] words,int minimum){
        if(words.Length is <6 or >300||CoveredTab(words,1280,720)||
           words.Any(b=>b.x is >=175 and <=325&&C(b) is >=155 and <=225&&b.text.Contains("可售数"))||
           words.Any(b=>b.text.Contains("确认")||b.text.Contains("算了")||b.text.Contains("是否")||
             b.text.Contains("提取成功")||b.text.Contains("出售")))return false;
        var columns=new HashSet<int>();
        foreach(var b in words){
            if(b.text!="价格"||C(b) is <240 or >615||b.h is <9 or >32)continue;
            int i=(int)Math.Round((b.x-562)/206d);
            if(i is >=0 and <=3&&Math.Abs(b.x-562-206*i)<10)columns.Add(i);
        }
        return columns.Count>=minimum;
    }
    // Recovery of the missing merchant is for stamps only. Re-run all
    // original frame, matte, BUY, SELL and crossfade checks after OCR.
    internal static async System.Threading.Tasks.Task<BitmapSource?> StampRack(CroppedBitmap view,Box[] outer,Box[] inside){
        int w=view.PixelWidth,h=view.PixelHeight;
        if(!Catalog.Sarkaz||w is <960 or >3072||h<500||outer.Count(b=>b.text=="价格")<2)return null;
        bool Left(Box b)=>b.x<w*.30&&C(b)>h*.42&&C(b)<h*.86;
        if(inside.Any(b=>Left(b)&&(b.text.Contains("坎诺特")||b.text.Contains("碰碰商品")))||
           !inside.Any(b=>Left(b)&&b.text.Contains("人坎"))||
           !inside.Any(b=>Left(b)&&b.text.Contains("试探性碰碰")))return null;
        const int x=12;int y=(int)(.54*h);
        var tile=new CroppedBitmap(view,new Int32Rect(x,y,w/4,h/4));tile.Freeze();
        var big=new TransformedBitmap(tile,new ScaleTransform(1.5,1.5));big.Freeze();
        var extra=await ReadStrip(big).ConfigureAwait(false);
        var merchant=extra?.Where(b=>b.text.Contains("商人坎诺特"))
            .Select(b=>new Box(b.text,x+b.x/1.5,y+b.y/1.5,b.w/1.5,b.h/1.5)).ToArray();
        return merchant is {Length:1}?LetterboxRack(view,outer,inside.Concat(merchant).ToArray()):null;
    }
    // A dim stamp must belong to a fully visible named card on a verified
    // row. A single OCR column cannot authorize prices. The stamped row
    // itself must also carry independent glyphs for at least three captions.
    internal static Slot[] WideStamps(BitmapSource rack,Box[] tags){
        if(!Catalog.Sarkaz||rack.PixelWidth!=1280||rack.PixelHeight!=720||!RackEvidence(tags,1))return Array.Empty<Slot>();
        var anchors=tags.Where(b=>b.text=="价格"&&C(b) is >=240 and <=615&&b.h is >=9 and <=32&&
            b.w is >=25 and <=37&&Enumerable.Range(0,4).Any(c=>Math.Abs(b.x-562-206*c)<5)).ToArray();
        if(anchors.Length is <1 or >8)return Array.Empty<Slot>();
        int y0=(int)Math.Round(C(anchors[0])-47.5);
        if(anchors.Any(b=>Math.Abs(Math.IEEERemainder(C(b)-47.5-y0,211))>4))return Array.Empty<Slot>();
        var buf=new byte[1280*720*4];rack.CopyPixels(buf,1280*4,0);
        var check=new LetterCheck();
        if(!anchors.Any(b=>check.Match(buf,1280,1,562+206*Math.Round((b.x-562)/206),Math.Round(C(b)-7.5),"价格",16)>=.64))
            return Array.Empty<Slot>();
        var found=new List<Item>();
        int Ink(int x,int y,int width,int limit){
            int n=0;
            for(int j=y;j<y+20;j++)for(int i=x;i<x+width;i++){
                int p=4*(1280*j+i);
                if(Math.Min(buf[p],Math.Min(buf[p+1],buf[p+2]))>limit)n++;
            }
            return n;
        }
        for(int y=y0-211;y<=y0+211;y+=211){
            if(y is <270 or >565)continue;
            LiveFrameDeadline.CheckActive();
            var columns=Enumerable.Range(0,4).Select(c=>505+c*206)
                .Where(x=>check.Match(buf,1280,1,x+57,y+40,"价格",16)>=.64).ToArray();
            if(columns.Length<3)continue;
            foreach(int x in columns){
                if(Ink(x-22,y-10,22,72)<160||Ink(x,y-10,22,72)<160||
                   Ink(x-22,y-10,44,178)>0||check.Match(buf,1280,1,x-22,y-11,"售罄",22)<.66)continue;
                int left=x-83,top=y-91;
                if(Ink(left,top,180,178)>0)continue;
                int len=0;
                while(len<9&&Ink(left+20*len,top,20,64)>=44)len++;
                if(len<4||len<9&&Ink(left+20*len,top,180-20*len,64)>19)continue;
                bool book=check.Match(buf,1280,1,left+8,top,"《",22)>=.58&&
                          check.Match(buf,1280,1,left+20*(len-1),top,"》",22)>=.58;
                if(len==9&&!book)continue;
                LiveFrameDeadline.CheckActive();
                // Require one complete glyph match across the whole catalog,
                // including non-relic collisions. No prefix or edition guess.
                Item? pick=null;double best=0;
                foreach(var item in Catalog.Items){
                    var name=item.name;
                    if(name.Length!=len||book!=(name[0]=='《'&&name[^1]=='》'))continue;
                    string han=book?name[1..^1]:name;
                    if(han.Length<4||!han.All(c=>c is >= '一' and <= '鿿'))continue;
                    double score=check.Match(buf,1280,1,left+(book?20:0),top,han,20);
                    if(score==0)continue;
                    if(pick!=null){pick=null;break;}
                    pick=item;best=score;
                }
                if(pick==null||best<.62||pick.type!="收藏品"||Exact(pick.name)?.id!=pick.id||
                   !StampEdition(pick,Array.Empty<string>()))continue;
                if(tags.Any(b=>b.x>=left-9&&b.x<left+180&&Math.Abs(C(b)-top-10)<12&&
                   Exact(b.text) is {} conflict&&conflict.id!=pick.id))continue;
                found.Add(pick);
            }
        }
        LiveFrameDeadline.CheckActive();
        return found.GroupBy(i=>i.id).Where(g=>g.Count()==1).Select(g=>new Slot(g.First(),null,true)).ToArray();
    }
    // A refresh prompt can release the old price grid a frame before
    // releasing its buttons. This detector is veto-only. The red/white
    // and the translucent two-button designs do not share their artwork.
    internal const string RefreshNotice="行商 · 刷新确认中，等新货架稳定后再读";
    internal const string RefreshFade="行商 · 确认画面切换中，暂不报商品";
    internal static Stall? RefreshOverlay(BitmapSource image,Box[] words){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(!Catalog.Sarkaz||w is <640 or >5120||h is <360 or >2880||
           w/(double)h is <1.3 or >2.55||words.Length>440||
           image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)return null;
        bool Central(Box b,double x1,double x2,double y1,double y2)=>
            b.h>h*.008&&b.h<h*.072&&b.x+b.w*.5>w*x1&&b.x+b.w*.5<w*x2&&C(b)>h*y1&&C(b)<h*y2;
        // Inspiration replacement shares the white/red curtain design.
        // Its centered instruction is not a vendor operation.
        if(words.Any(b=>Central(b,.30,.70,.32,.59)&&b.w>=.14*w&&
            (b.text.Contains("灵感效果")||b.text.Contains("正在生效的灵感"))&&
            (b.text.Contains("被覆盖")||b.text.Contains("确认替换"))))return null;
        if(words.Any(b=>Central(b,.32,.69,.28,.61)&&
           b.text.Trim().TrimEnd('？','?') is "是否刷新本节点" or "是否要刷新本节点" or "刷新本节点"))return null;
        // The dark design needs a title AND a separate description.
        // A phrase from the same caption may not corroborate itself.
        bool Question(Box b){
            if(!Central(b,.34,.67,.32,.48)||b.w<w*.05||b.w>w*.34)return false;
            string t=b.text.Trim().TrimEnd('？','?');
            return t is "是否刷新商品" or "是刷新商品" or "否刷新商品" or "杏刷新商品";
        }
        bool Detail(Box b)=>Central(b,.18,.80,.36,.57)&&b.w>=w*.06&&b.w<=w*.81&&
                            b.text.TrimStart().StartsWith("将会刷新商店内",StringComparison.Ordinal);
        bool bar=words.Any(q=>Question(q)&&words.Any(d=>Detail(d)&&
            C(d)-C(q)>h*.018&&C(d)-C(q)<h*.088&&d.x<=q.x+w*.04&&d.y>=q.y+q.h*.68));
        // A wide native client can fill both side margins. A real matte
        // still takes precedence. Require a second, independent shop cue
        // before checking the native width or a very faint transition.
        var surface=RefreshCanvas(image);
        bool shop=StillTrading(words,w,h)&&
            words.Any(b=>Central(b,.13,.53,.11,.36)&&b.text.EndsWith("刷新",StringComparison.Ordinal))&&
            words.Any(b=>Central(b,.26,.985,.18,.87)&&b.text=="价格")&&
            words.Any(b=>Central(b,.78,.99,.64,.86)&&b.text=="离开");
        if(surface==null&&w>h*1.83&&(bar||shop))surface=image;
        if(surface==null||!Curtain(surface,shop&&ReferenceEquals(surface,image))&&!(bar&&DarkButtons(surface))){
            // A broadcast can put the two buttons above the native search band.
            // Only veto a quote when the question and its explanation are already
            // present, a measured inset contains both controls and its own button
            // pixels corroborate them. Never convert a prompt into a completed action.
            if(!bar||!words.Any(b=>b.text.Trim()=="取消")||
               !words.Any(b=>b.text.Trim().TrimStart('．','.','·','。')=="确定")||
               MeasuredView(image,words) is not {} inset)return null;
            var bounds=inset.SourceRect;
            bool At(Box b,double x1,double x2,double y1,double y2){
                double x=(b.x+b.w*.5-bounds.X)/bounds.Width,y=(C(b)-bounds.Y)/bounds.Height;
                return x>x1&&x<x2&&y>y1&&y<y2&&b.h>.012*bounds.Height&&b.h<.075*bounds.Height;
            }
            if(!words.Any(q=>Question(q)&&At(q,.42,.58,.32,.46)&&
                    words.Any(d=>Detail(d)&&At(d,.18,.81,.38,.55)&&C(d)-C(q)>bounds.Height*.02&&
                                 C(d)-C(q)<bounds.Height*.095&&d.y>=q.y+q.h*.68&&d.x<=q.x+bounds.Width*.04))||
               !words.Any(l=>l.text.Trim()=="取消"&&At(l,.17,.37,.57,.72)&&
                    words.Any(r=>r.text.Trim().TrimStart('．','.','·','。')=="确定"&&At(r,.63,.83,.57,.72)&&
                                 Math.Abs(C(r)-C(l))<bounds.Height*.025))||!DarkButtons(inset))return null;
        }
        return new Stall(Array.Empty<Slot>(),null){SellNotice=bar||words.Any(Question)||words.Any(Detail)?RefreshNotice:RefreshFade};
    }
    static BitmapSource? RefreshCanvas(BitmapSource image){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(Math.Abs(w/(double)h-16d/9)<=.055)return image;
        bool wide=w*9>h*16;
        int span=wide?w:h,cross=wide?h:w;
        int fit=(int)Math.Round(cross*(wide?16d/9:9d/16));
        int edge=(span-fit)/2;
        if(edge<4||wide&&fit<640||!wide&&fit<360)return null;
        var strip=new byte[cross*4];
        bool Bar(int offset){
            var line=wide?new Int32Rect(offset,0,1,h):new Int32Rect(0,offset,w,1);
            image.CopyPixels(line,strip,wide?4:strip.Length,0);
            int dark=0;
            for(int k=0;k<80;k++){
                int i=4*((2*k+1)*cross/160);
                if(Math.Max(strip[i],Math.Max(strip[i+1],strip[i+2]))<=38)dark++;
            }
            return dark>=76;
        }
        if(!Bar(edge/2)||!Bar(span-edge/2-1)||!Bar(edge-2)||!Bar(span-edge+1))return null;
        var cut=new CroppedBitmap(image,wide?new Int32Rect(edge,0,fit,h):new Int32Rect(0,edge,w,fit));
        cut.Freeze();return cut;
    }
    // A translucent prompt has a green confirmation half and a neutral
    // cancel half. The central two-line question is required as well.
    static bool DarkButtons(BitmapSource image){
        int w=image.PixelWidth,h=image.PixelHeight;
        var row=new byte[w*4];
        int hits=0;
        for(int y=420;y<=516;y+=8){
            image.CopyPixels(new Int32Rect(0,y*h/720,w,1),row,row.Length,0);
            int left=0,right=0,lit=0;
            for(int k=0;k<80;k++){
                int i=4*((160+12*k)*w/1280);
                int b=row[i],g=row[i+1],r=row[i+2];
                if(k<33&&Math.Min(b,Math.Min(g,r))>=100)lit++;
                if(g<=48||g-Math.Max(b,r)<=9)continue;
                if(k<33)left++;else if(k>=47)right++;
            }
            if(left<=5&&right>=14)hits++;else hits=0;
            if(hits>=3&&lit>=2)return true;
        }
        return false;
    }
    // Look for both full-width edges of the light dialog above a
    // split black/red band. Sample the full frame to handle letterboxing.
    // A single caption, red price, or broadcast footer cannot suffice.
    static bool Curtain(BitmapSource image,bool fading){
        int w=image.PixelWidth,h=image.PixelHeight;
        byte[] first=new byte[w*4],next=new byte[w*4];
        void Row(int y,byte[] data)=>image.CopyPixels(new Int32Rect(0,y*h/720,w,1),data,w*4,0);
        // Bounded adjustment for a dim broadcast. Without a usable
        // highlight, no low-contrast evidence is accepted.
        int white=0;
        for(int k=414;k<=522;k+=18){
            Row(k,first);
            for(int x=272;x<1072;x+=10)white=Math.Max(white,Tone(x));
        }
        if(white<58)return false;
        int Threshold(int value)=>white>=184?value:Math.Max(4,(value*white+98)/196);
        int border=Threshold(14),red=Threshold(14),rose=Threshold(10),rim=Threshold(44);
        int contrast=Threshold(17),hollow=Threshold(8);
        var sampled=new sbyte[720];
        bool Buttons(int y){
            if(sampled[y]!=0)return sampled[y]>0;
            Row(y,first);int left=0,right=0,near=0,far=0;
            for(int k=0;k<80;k++){
                if(k is >=31 and <46)continue;
                int i=4*((272+10*k)*w/1280);
                if(first[i+2]-first[i+1]<red||first[i+2]-first[i]<rose)continue;
                if(k<31)left++;else{
                    right++;
                    if(k<54)near++;
                    if(k>71)far++;
                }
            }
            bool hit=left<=8&&(right>=24||right>=17&&near>=4&&far>=4);
            sampled[y]=(sbyte)(hit?1:-1);
            return hit;
        }
        int hits=0;
        for(int y=414;y<=522;y+=18)if(Buttons(y)&&++hits==2)break;
        if(hits<2){
            if(!fading)return false;
            for(int y=414;y<=522;y+=18)if(WeakSplit(y)&&++hits>=3)break;
            if(hits<3)return false;
        }
        bool Edge(int y,int sign){
            Row(y,first);Row(y+6,next);
            int pass=0,left=0,right=0;
            for(int k=0;k<80;k++){
                int i=4*((224+10*k)*w/1280);
                if((next[i]-first[i])*sign<border||(next[i+1]-first[i+1])*sign<border||
                   (next[i+2]-first[i+2])*sign<border)continue;
                pass++;
                if(k<20)left++;
                if(k>=60)right++;
            }
            return pass>=61&&left>=11&&right>=11;
        }
        // Reject two broadcast dividers and a red footer without a panel.
        var reference=new byte[w*4];
        bool Body(int top,int bottom){
            Row(top,reference);Row(bottom+6,next);
            for(int k=0;k<80;k++){
                int i=4*((224+10*k)*w/1280);
                for(int c=i;c<i+3;c++)reference[c]=Math.Min(reference[c],next[c]);
            }
            int lit=0;
            for(int f=2;f<=8;f+=3){
                Row(top+(bottom-top)*f/10,first);
                int pass=0;
                for(int k=0;k<80;k++){
                    int i=4*((224+10*k)*w/1280);
                    if(first[i]-reference[i]>=border&&first[i+1]-reference[i+1]>=border&&
                       first[i+2]-reference[i+2]>=border)pass++;
                }
                if(pass>=61&&++lit>=2)return true;
            }
            return false;
        }
        int Tone(int x){
            int i=4*(x*w/1280);
            return Math.Min(first[i],Math.Min(first[i+1],first[i+2]));
        }
        // Both buttons should have a light ring with a darker interior.
        // Scan left to right. A single icon or price never suffices.
        var leftMarks=new int[590];
        bool Red(int x){
            int i=4*(x*w/1280);
            return first[i+2]-first[i+1]>=red&&first[i+2]-first[i]>=rose;
        }
        bool Marks(int bottom,int gap){
            int r=Math.Max(6,gap*4/100);
            for(int f=13;f<=17;f+=2){
                Row(bottom+gap*f/100,first);
                int count=0;
                for(int x=206+2*r;x<1074-2*r;x++){
                    if(x is >=590 and <=680)continue;
                    int light=Math.Min(Tone(x-r),Tone(x+r));
                    if(light<=rim||light-Tone(x-2*r)<=contrast||light-Tone(x+2*r)<=contrast||light-Tone(x)<=hollow)continue;
                    if(x<590){leftMarks[count++]=x;continue;}
                    for(int j=0;j<count;j++){
                        int delta=(x-leftMarks[j])*100;
                        if(delta>=126*gap&&delta<=212*gap&&x+leftMarks[j] is >1050 and <1490)return true;
                    }
                }
                // A cursor can cover the confirmation ring. In that case
                // require the cancel ring AND a clean neutral/red seam at
                // the expected spacing on two independent rows.
                for(int j=0;j<count;j++){
                    int l=leftMarks[j];
                    int x0=Math.Max(552,l+gap*62/100),x1=Math.Min(760,l+gap*81/100);
                    for(int x=x0;x<=x1;x+=2){
                        if(Red(x-3)||Red(x-14)||!Red(x+3)||!Red(x+14))continue;
                        int ok=0;
                        for(int u=3;u<38;u+=2)if(!Red(x-u)&&Red(x+u))ok++;
                        if(ok<16)continue;
                        int z=(f==13?19:9);
                        Row(bottom+gap*z/100,first);
                        int more=0;
                        for(int u=4;u<=38;u+=2)if(!Red(x-u)&&Red(x+u))more++;
                        if(more>=16)return true;
                        Row(bottom+gap*f/100,first);
                    }
                }
            }
            return false;
        }
        // On the first/last visible quarter-second, the two button
        // backgrounds blend with the old shelf. Require BOTH panel edges,
        // its interior, a sustained red split and two circular icons. A
        // dim price, a toast, or a single exit icon is insufficient.
        bool WeakSplit(int y){
            Row(y,first);int a=0,b=0;
            for(int x=220;x<620;x+=10){
                bool Rose(int k){
                    int i=4*(k*w/1280);
                    return first[i+2]-Math.Max(first[i],first[i+1])>=4;
                }
                if(Rose(x))a++;
                if(Rose(x+440))b++;
            }
            return a<=12&&b>=24&&b-a>=19;
        }
        bool PairedIcons(int bottom,int gap){
            int cy=bottom+gap*15/100,r=Math.Max(7,gap/15);
            // Test in the original pixel aspect. Only scan a narrow band
            // after the broad geometry and colour checks have passed.
            int low=Math.Max(0,(cy-r*2)*h/720);
            int high=Math.Min(h,(cy+r*2)*h/720+1);
            if(high<=low)return false;
            var box=new byte[(high-low)*w*4];
            image.CopyPixels(new Int32Rect(0,low,w,high-low),box,w*4,0);
            int Dark(int a,int b){
                int i=4*((b-low)*w+a);
                return Math.Min(box[i],Math.Min(box[i+1],box[i+2]));
            }
            int rad=Math.Max(4,(int)Math.Round(r*h/720d));
            int mid=cy*h/720;
            bool Ring(int x,int y,bool left){
                int inside=Dark(x,y),bright=0,contrast=0;
                for(int k=0;k<8;k++){
                    int dx=k is 2 or 6?0:k is 0?100:k is 4?-100:k is 1 or 7?71:-71;
                    int dy=k is 0 or 4?0:k is 2?100:k is 6?-100:k<4?71:-71;
                    int value=Dark(x+dx*rad*77/10000,y+dy*rad*77/10000);
                    if(value>=36&&value-inside>=(left?15:6))bright++;
                    if(value-Dark(x+dx*rad*126/10000,y+dy*rad*126/10000)>=10)contrast++;
                }
                return bright>=6&&contrast>=6;
            }
            int step=Math.Max(1,rad/9);
            for(int y=mid-rad/3;y<=mid+rad/3;y+=step){
                int bound=(rad*126+99)/100;
                if(y-bound<low||y+bound>=high||w*26/100<bound)continue;
                for(int x=w*26/100;x<w*43/100;x+=step){
                    if(!Ring(x,y,true))continue;
                    for(int u=Math.Max(w*57/100,w-x-rad);u<=Math.Min(w*74/100,w-x+rad);u+=step)
                        if(Ring(u,y,false))return true;
                }
            }
            return false;
        }
        var edges=new List<int>();
        for(int y=366;y<486;y+=2)if(Edge(y,-1))edges.Add(y);
        if(edges.Count==0)return false;
        for(int y=118;y<234;y+=2){
            if(!Edge(y,1))continue;
            foreach(int bottom in edges){
                int gap=bottom-y;
                if(gap is <168 or >317)continue;
                int buttons=0,missed=0;
                for(int f=5;f<24;f+=3){
                    if(Buttons(bottom+gap*f/100)){if(++buttons>=5)break;}
                    else if(++missed>=3)break;
                }
                if(buttons>=5&&Body(y,bottom)&&Marks(bottom,gap))return true;
                if(fading&&gap>=198&&Body(y,bottom)){
                    int weak=0;
                    for(int f=6;f<=24;f+=3)if(WeakSplit(bottom+gap*f/100))weak++;
                    if(weak>=5&&PairedIcons(bottom,gap))return true;
                }
            }
        }
        return false;
    }
    // A mouse pointer can mask just the first letter of the confirm
    // button. In that case retire the page, never infer a transaction.
    internal static Stall? TradeOverlay(Box[] words,int w,int h){
        if(!Catalog.Sarkaz||w<800||h<390||words.Length is <4 or >440)return null;
        bool Middle(Box b)=>b.x>w*.22&&b.x<w*.86&&C(b)>h*.35&&C(b)<h*.81;
        var cancels=words.Where(b=>Middle(b)&&b.text.Contains("算了")).ToArray();
        if(cancels.Length!=1)return null;
        Box cancel=cancels[0];
        foreach(var q in words){
            if(!Middle(q)||C(cancel)-C(q)<h*.02||C(cancel)-C(q)>h*.17)continue;
            // The currency symbol commonly splits a sentence into two OCR boxes.
            bool Asks(string start,string verbText)=>q.text.Contains(start)&&(q.text.Contains(verbText)||
                words.Any(b=>Middle(b)&&b.x>=q.x+q.w-3&&b.x<q.x+q.w+.13*w&&
                    Math.Abs(C(q)-C(b))<.035*h&&b.text.Contains(verbText)));
            // The currency badge can break the opening of the sentence into
            // single glyphs. Require the question tail AND both aligned buttons;
            // this can only suspend the shelf, never record a sale or an amount.
            bool BrokenSale(){
                int mark=q.text.IndexOf("的价格出售",StringComparison.Ordinal);
                if(mark is <1 or >3||q.text.Length<=mark+6||q.text[^1] is not ('？' or '?')||
                   !q.text.Take(mark).All(c=>c is >= '0' and <= '9')||cancel.text!="算了")return false;
                if(!words.Any(b=>Middle(b)&&b.text=="以"&&b.x+b.w<=q.x+2&&
                    b.x+b.w>q.x-.095*w&&Math.Abs(C(b)-C(q))<.018*h))return false;
                var buttons=words.Where(b=>Middle(b)&&b.x>cancel.x+.10*w&&b.x<cancel.x+.4*w&&
                    Math.Abs(C(b)-C(cancel))<.022*h&&b.text.Contains("确认")).Take(2).ToArray();
                return buttons.Length==1&&buttons[0].text=="确认出售";
            }
            bool buy=Asks("是否消耗","购买");
            bool sell=Asks("是否以","出售")||(!buy&&BrokenSale());
            if(buy==sell)continue;
            var verb=buy?"购买":"出售";
            bool button=words.Any(b=>Middle(b)&&b.x>cancel.x+.1*w&&
                Math.Abs(C(b)-C(cancel))<.045*h&&b.text.Contains("认"+verb));
            if(button||words.Any(b=>C(b)<C(q)-h*.07&&b.x>w*.20&&b.x<w*.8&&
                b.text.Length>=2&&q.text.Contains(b.text)&&Exact(b.text)!=null))
                return new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · "+(sell?"出售":"交易")+"确认中，请核对游戏内的物品和金额"};
        }
        return null;
    }
    // Crop OCR can miss dark sold stickers. The original must contain both
    // the exact title and the sticker on the same tile. Require corroboration
    // in the inset, a visible row alignment and no conflict with any slot.
    internal static Slot[] InsetStamps(CroppedBitmap view,Box[] source,Box[] local,Stall cut){
        var sold=cut.Rows.Where(t=>t.Sold).Select(t=>t with{Price=null}).ToList();
        if(!source.Any(b=>b.text=="售罄"))return sold.ToArray();
        var occupied=cut.Rows.Concat(cut.MaskedOffers).Concat(cut.PendingLabels).Concat(cut.RedLabels)
            .Select(t=>t.Item.id).ToHashSet();
        var rect=view.SourceRect;
        double scale=rect.Width/1280d;
        // A row can lose all the tiny price captions when several cards sell
        // out. Accept the row only beside an independently found sold card.
        // Do not chain new matches or infer a purchase from the empty cell.
        bool SoldNeighbour(double x,double y,Box title,Item item){
            if(scale is <.75 or >2||cut.Trading||cut.RaisedShelf||cut.TabObscured||
                !cut.Rows.Any(t=>t.Sold))return false;
            bool Stamp(double cx)=>local.Count(b=>b.text=="售罄"&&b.w/scale is >=37 and <=53&&
                b.h/scale is >=16 and <=29&&Math.Abs((b.x+.5*b.w)/scale-cx)<7&&Math.Abs(C(b)/scale-y)<5)==1;
            if(!Stamp(x))return false;
            var titles=local.Where(b=>Math.Abs(C(b)/scale-y+82)<6&&Math.Abs(b.x/scale-x+83)<30&&
                b.h/scale is >=13 and <=28).Take(2).ToArray();
            if(titles.Length!=1||Math.Abs(titles[0].x+titles[0].w-(title.x+title.w-rect.X))/scale>=6)return false;
            string full=Key(title.text),part=Key(titles[0].text);
            if(full!=part&&(part.Length<3||full.Length!=part.Length+1||!full.EndsWith(part,StringComparison.Ordinal)||
                Catalog.Items.Any(i=>i.type=="收藏品"&&i.id!=item.id&&Key(i.name).EndsWith(part,StringComparison.Ordinal))))return false;
            foreach(double cx in new[]{x-206,x+206}){
                if(cx is <499 or >1137||!Stamp(cx))continue;
                var peer=local.Where(v=>Math.Abs(C(v)/scale-y+82)<6&&Math.Abs(v.x/scale-cx+83)<8)
                    .Take(2).ToArray();
                if(peer.Length==1&&Exact(peer[0].text) is {} found&&
                    cut.Rows.Any(t=>t.Sold&&t.Item.id==found.id))return true;
            }
            return false;
        }
        foreach(var mark in source){
            if(mark.text!="售罄"||mark.w/scale is <37 or >53||mark.h/scale is <16 or >29)continue;
            double x=(mark.x+.5*mark.w-rect.X)/scale,y=(C(mark)-rect.Y)/scale;
            int col=(int)Math.Round((x-509)/206);
            if(col is <0 or >3||Math.Abs(x-509-col*206)>10||y is <236 or >612)continue;
            var candidates=source.Where(b=>Math.Abs((b.x-rect.X)/scale-x+83)<8&&
                Math.Abs((C(b)-rect.Y)/scale-y+82)<7&&b.h/scale is >=13 and <=28&&
                b.w/scale<176).Take(2).ToArray();
            if(candidates.Length!=1||Exact(candidates[0].text) is not {} item||
                !StampEdition(item,Array.Empty<string>())||occupied.Contains(item.id))continue;
            if(!local.Any(b=>b.text=="价格"&&Math.Abs(C(b)/scale-y-47)<7&&
                Math.Abs(b.x/scale-x)>100)&&!SoldNeighbour(x,y,candidates[0],item))continue;
            if(!local.Any(b=>b.text=="售罄"&&Math.Abs((b.x+.5*b.w)/scale-x)<11&&
                Math.Abs(C(b)/scale-y)<7||b.text==candidates[0].text&&Math.Abs(b.x/scale-x+83)<8&&
                Math.Abs(C(b)/scale-y+82)<7))continue;
            if(local.Any(b=>Math.Abs(b.x/scale-x+83)<9&&Math.Abs(C(b)/scale-y+82)<7&&
                Exact(b.text) is {} other&&other.id!=item.id))continue;
            if(occupied.Count>=12)break;
            occupied.Add(item.id);
            sold.Add(new Slot(item,null,true));
        }
        return sold.ToArray();
    }
    // Only after the ordinary 16:9 broadcast has finished pricing.
    // Both OCR coordinate systems must see the same complete stamp.
    // Never move a quote into Rows or infer anything about the buyer.
    internal static Stall AppendInsetStamps(CroppedBitmap view,Box[] source,Box[] local,Stall display,Stall? shelf){
        if(!Catalog.Sarkaz||display is not {Framed:true,TabObscured:true,Money:null,Detail:false,Trading:false,
            Confirmation:null,SellNotice:null,Mechanic:null,ShownCount:<12}||display.Rows.Any(t=>!t.Sold)||
           shelf is {Detail:true} or {Trading:true} or {RaisedShelf:true} or {TabObscured:true}
            or {Mechanic:not null} or {Confirmation:not null} or {SellNotice:not null}||
           !source.Any(b=>b.text=="售罄")||!local.Any(b=>b.text=="售罄"))return display;
        var rect=view.SourceRect;int w=rect.Width,h=rect.Height;double s=w/1280d;
        if(s is <.75 or >2||Math.Abs(h/s-720)>5||local.Length is <8 or >320||
           view.Format!=PixelFormats.Bgra32&&view.Format!=PixelFormats.Pbgra32&&view.Format!=PixelFormats.Bgr32||
           !StillTrading(local,w,h)||!local.Any(b=>b.x<w*.28&&C(b)>h*.46&&C(b)<h*.74&&b.text.Contains("坎诺特"))||
           !local.Any(b=>b.x<w*.28&&C(b)>h*.68&&C(b)<h*.86&&b.text.Contains("碰碰商品"))||
           !local.Any(b=>b.x>w*.84&&C(b)>h*.67&&C(b)<h*.86&&b.text.Contains("离开")))return display;
        var outer=source.Where(b=>b.x>=rect.X&&b.y>=rect.Y&&b.x+b.w<=rect.X+w&&b.y+b.h<=rect.Y+h)
            .Select(b=>new Box(b.text,b.x-rect.X,b.y-rect.Y,b.w,b.h)).ToArray();
        bool Blocked(Box[] a)=>CoveredTab(a,w,h)||ModalCues(a,w,h)||a.Any(b=>b.text.Contains("确认")||
            b.text.Contains("提取")||b.text.Contains("出售")||b.text.Contains("售卖")||b.text.Contains("已刷新")||
            b.text.Contains("是否")||b.text.Contains("算了")||b.text.Contains("付款"));
        if(Blocked(outer)||Blocked(local)||shelf==null&&!ShelfCues(outer,w,h))return display;
        var occupied=display.Rows.Concat(display.PendingLabels).Concat(display.MaskedOffers).Concat(display.RedLabels);
        if(shelf!=null)occupied=occupied.Concat(shelf.Rows.Where(t=>!t.Sold)).Concat(shelf.PendingLabels)
            .Concat(shelf.MaskedOffers).Concat(shelf.RedLabels);
        var ids=occupied.Select(t=>t.Item.id).ToHashSet();
        var marks=local.Where(b=>b.text=="售罄"&&b.w/s is >=37 and <=53&&b.h/s is >=16 and <=29).ToArray();
        if(marks.Length is <1 or >10)return display;
        LiveFrameDeadline.CheckActive();
        var buf=new byte[w*h*4];view.CopyPixels(buf,4*w,0);
        int green=0,grey=0,cyan=0;
        for(int j=116;j<156;j++)for(int i=958;i<1220;i++){
            int p=4*(w*(int)Math.Round(j*s)+(int)Math.Round(i*s));
            int b=buf[p],g=buf[p+1],r=buf[p+2],low=Math.Min(r,Math.Min(b,g));
            if(i<1056&&g>87&&g-r>33&&g-b>17)green++;
            if(i<=1110)continue;
            if(Math.Max(r,Math.Max(b,g))-low<17&&low>78)grey++;
            if(g>80&&g-r>32&&b-r>32&&Math.Abs(b-g)<24)cyan++;
        }
        if(green<980||grey<2180||cyan>800)return display;
        var check=new LetterCheck();
        var added=new List<Item>();
        foreach(var mark in marks){
            double x=mark.x+mark.w*.5,y=C(mark);
            int c=(int)Math.Round((x/s-509)/206);
            if(c is <0 or >3||Math.Abs(x/s-509-206*c)>9||y/s is <246 or >596||
               c==3&&y/s>477)continue;
            bool Same(Box b)=>b.text=="售罄"&&Math.Abs(b.x+.5*b.w-x)<4*s&&Math.Abs(C(b)-y)<4*s&&
                b.w/s is >=37 and <=53&&b.h/s is >=16 and <=29;
            if(outer.Count(Same)!=1||marks.Count(Same)!=1)continue;
            int Ink(int left,int top,int width,int limit){
                int n=0;
                for(int j=top;j<top+20;j++)for(int i=left;i<left+width;i++){
                    int p=4*(w*(int)Math.Round(y+j*s)+(int)Math.Round(x+i*s));
                    if(Math.Min(buf[p],Math.Min(buf[p+1],buf[p+2]))>limit)n++;
                }
                return n;
            }
            double Score(double dx,double dy,string t,int size)=>check.Match(buf,w,s,x+dx*s,y+dy*s,t,size);
            if(Ink(-22,-10,22,72)<160||Ink(0,-10,22,72)<160||Ink(-22,-10,44,178)>0||
                Score(-22,-11,"售罄",22)<.68||Ink(-83,-91,180,178)>0)continue;
            LiveFrameDeadline.CheckActive();
            // Price captions establish this row, never an amount. The tab
            // can be occluded in a broadcast; an unpriced fallback requires
            // two exact outer captions, one local and both complete titles.
            bool Caption(Box b)=>b.text=="价格"&&Math.Abs((C(b)-y)/s-47.5)<6&&b.h/s is >=10 and <=25&&
                Enumerable.Range(0,4).Any(k=>Math.Abs((b.x-x)/s-57-(k-c)*206)<12);
            int OuterColumn(Box b)=>(int)Math.Round(((b.x-x)/s-57)/206);
            if(shelf==null&&(!local.Any(Caption)||outer.Where(Caption).Select(OuterColumn).Distinct().Count()<2))continue;
            // The broadcast can clip a few pixels at either edge. Require
            // one common pitch across the row, within 1% of nominal.
            bool Row(int pitch)=>Enumerable.Range(0,4).Count(k=>Score(57+pitch*(k-c),40,"价格",16)>=.64)>=2;
            if(!Row(206)&&!Row(204)&&!Row(208))continue;
            bool Title(Box b)=>Math.Abs(C(b)-y+82*s)<7*s&&Math.Abs(b.x-x+83*s)<20*s&&
                b.w<180*s&&b.h/s is >=12 and <=27;
            var names=outer.Where(Title).Concat(local.Where(Title)).ToArray();
            var exact=names.Select(b=>Exact(b.text)).Where(t=>t!=null).Select(t=>t!.id).Distinct().ToArray();
            if(exact.Length>1)continue;
            // Quotes move the OCR box inward. Keep both delimiters from
            // the exact reading and verify each interior glyph separately.
            bool quoted=names.Any(b=>b.text.StartsWith('“')&&b.text.EndsWith('”')&&Exact(b.text)!=null);
            int len=0;
            if(!quoted){
                while(len<9&&Ink(-83+20*len,-91,20,64)>=40)len++;
                if(len is <4 or >8||Ink(-83+20*len,-91,180-20*len,64)>19)continue;
            }
            Item? pick=null;double best=0;
            foreach(var item in Catalog.Items){
                string n=item.name;
                if(quoted){
                    if(n.Length is <6 or >9||n[0]!='“'||n[^1]!='”'||!names.Any(b=>b.text==n))continue;
                    if(Ink(-83,-91,20,64) is <10 or >68||Ink(-83+20*(n.Length-1),-91,20,64) is <10 or >68||
                       Ink(-83+20*n.Length,-91,180-20*n.Length,64)>19)continue;
                    n=n[1..^1];
                }else if(n.Length!=len)continue;
                if(!n.All(t=>t is >= '一' and <= '鿿'))continue;
                double score=quoted?Score(-62,-91,n,20):Score(-83+(len-1)*.5,-91,n,19);
                if(score==0)continue;
                if(pick!=null){pick=null;break;}
                pick=item;best=score;
            }
            if(pick==null||pick.type!="收藏品"||best<(pick.name.Length<6 ? .66 : .62)||
               ids.Contains(pick.id)||Exact(pick.name)?.id!=pick.id||!StampEdition(pick,Array.Empty<string>())||
               exact.Any(key=>key!=pick.id))continue;
            bool Full(Box b)=>Title(b)&&Key(b.text)==Key(pick.name);
            if(shelf==null&&(!local.Any(Full)||!outer.Any(Full)))continue;
            added.Add(pick);
        }
        LiveFrameDeadline.CheckActive();
        var sold=added.GroupBy(a=>a.id).Where(g=>g.Count()==1).Select(g=>new Slot(g.First(),null,true)).ToArray();
        return sold.Length==0||display.ShownCount+sold.Length>12?display:display with{Rows=display.Rows.Concat(sold).ToArray()};
    }
    // Inset review only. Neither OCR pass nor the red background alone
    // can establish an amount. No new slot, balance or live offer here.
    internal static Slot[] InsetRed(CroppedBitmap view,Box[] source,Box[] local,Stall cut)=>
        InsetRedCore(view,source,local,cut,false);
    static Slot[] InsetRedCore(CroppedBitmap view,Box[] source,Box[] local,Stall cut,bool onlyAnchored){
        var slots=cut.RedLabels;
        if(!Catalog.Sarkaz||cut.TabObscured||cut.Trading||cut.RaisedShelf||
           !slots.Any(t=>!t.Sold&&t.Price==null))return slots;
        var frame=view.SourceRect;
        double s=frame.Width/1280d;
        if(s is <.75 or >2||Math.Abs(frame.Height/s-720)>5)return slots;
        var whole=source.Where(b=>b.x>=frame.X&&b.y>=frame.Y&&b.x+b.w<=frame.X+frame.Width&&
            b.y+b.h<=frame.Y+frame.Height).Select(b=>new Box(b.text,b.x-frame.X,b.y-frame.Y,b.w,b.h)).ToArray();
        string Title(string t)=>Key(t).Trim('“','”','"');
        Slot Check(Slot t,bool anchored){
            if(t.Sold||t.Price!=null||!StampEdition(t.Item,Array.Empty<string>())||
               cut.Rows.Concat(cut.PendingLabels).Concat(cut.MaskedOffers).Concat(slots)
               .Count(a=>a.Item.id==t.Item.id)!=1)return t;
            var titles=local.Where(b=>Key(b.text)==Key(t.Item.name)).Take(2).ToArray();
            if(titles.Length!=1)return t;
            var title=titles[0];
            int col=(int)Math.Round((title.x/s-431)/208);
            // The amount may be left of the nominal column on a narrow
            // inset. Retry from a title confirmed in both views.
            if(anchored&&(Math.Abs(title.x/s-426-206*col)>12||
                whole.Count(p=>Key(p.text)==Key(t.Item.name))!=1))return t;
            double edge=anchored?title.x+171*s:(601+208*col)*s,axis=C(title)+158*s;
            if(col is <0 or >3||title.h/s is <14 or >27||title.w/s is <24 or >171||
               (edge-title.x)/s is <159 or >182||axis/s is <276 or >619)return t;
            var other=whole.Where(b=>Math.Abs(b.x-title.x)<8*s&&Math.Abs(C(b)-C(title))<5*s).Take(2).ToArray();
            if(other.Length!=1||Title(other[0].text)!=Title(title.text))return t;
            if(local.Concat(whole).Any(b=>b.x<edge+5*s&&b.x+b.w>edge-190*s&&C(b)>axis-126*s&&
               C(b)<axis+16*s&&(b.text.Contains("售罄")||b.text.Contains("已售")||b.text.Contains("售完")||
               b.text.Contains("SOLD")||b.text.Contains("离开"))))return t;
            Box[] Line(Box[] boxes)=>boxes.Where(b=>Math.Abs(C(b)-axis)<15*s&&b.x<edge+4*s&&
                b.x+b.w>edge-46*s).Take(2).ToArray();
            var a=Line(local);var b=Line(whole);
            if(a.Length!=1||b.Length!=1||a[0].text!=b[0].text)return t;
            if(anchored&&(Key(other[0].text)!=Key(title.text)||
               Math.Abs(a[0].x+a[0].w-b[0].x-b[0].w)>2*s||Math.Abs(C(a[0])-C(b[0]))>2*s))return t;
            string text=a[0].text;
            if(text.Length is <1 or >2||text[0]=='0'||text.Any(c=>c is <'0' or >'9'))return t;
            foreach(var word in a.Concat(b)){
                if(word.h/s is <26 or >35||Math.Abs(C(word)-axis)>4*s||
                   Math.Abs(word.x+word.w-edge)>5*s||
                   (text.Length==2?word.w/s is <32 or >47:word.w/s is <10 or >26))return t;
            }
            int expected=int.Parse(text);
            double right=a[0].x+a[0].w+2*s;
            return InsetInk(view,right,C(a[0]),s,expected)?t with{Price=expected}:t;
        }
        return slots.Select(t=>{
            if(onlyAnchored)return Check(t,true);
            var first=Check(t,false);
            return first.Price!=null||t.Sold?first:Check(t,true);
        }).ToArray();
    }
    // Only the inset branch may opt in. No global relaxation of ShelfCues.
    // On a dissolve into formation, the high-contrast status strip is
    // gone while the previous merchant's labels remain legible. Require
    // both a lost footer and washed-out dark areas across the old board.
    internal static bool LayerChange(CroppedBitmap view){
        int w=view.PixelWidth,h=view.PixelHeight;
        if(Math.Abs(w/(double)h-16d/9)>.04)return false;
        var row=new byte[4*w];
        bool Faded(int first,int step,int left,int darkLimit,bool footer){
            int black=0,bright=0,medium=0;
            for(int k=0;k<8;k++){
                view.CopyPixels(new Int32Rect(0,(first+k*step)*h/720,w,1),row,row.Length,0);
                for(int n=0;n<100;n++){
                    int i=4*((left+n*10)*w/1280);
                    int lum=Math.Min(row[i],Math.Min(row[i+1],row[i+2]));
                    if(lum<=22)black++;
                    if(lum>137)bright++;
                    if(lum is >=33 and <=98)medium++;
                }
            }
            return black<=darkLimit&&(footer?bright<=6&&medium>=664:bright>=8);
        }
        return Faded(649,8,132,54,true)&&Faded(126,69,142,53,false);
    }
    internal static bool CanInspectInsetTags(CroppedBitmap view,Box[] local){
        int w=view.PixelWidth,h=view.PixelHeight;
        double s=w/1280d;
        if(!Catalog.Sarkaz||s is <.75 or >2||Math.Abs(h/s-720)>5||
           local.Length is <8 or >320||CoveredTab(local,w,h)||ModalCues(local,w,h)||
           !StillTrading(local,w,h)||!local.Any(t=>t.x<.28*w&&C(t)>.46*h&&C(t)<.74*h&&t.text.Contains("坎诺特"))||
           !local.Any(t=>t.x<.28*w&&C(t)>.68*h&&C(t)<.86*h&&t.text.Contains("碰碰商品"))||
           !local.Any(t=>t.x>.84*w&&C(t)>.67*h&&C(t)<.86*h&&t.text.Contains("离开"))||
           local.Any(t=>t.text.Contains("确认")||t.text.Contains("提取")||t.text.Contains("出售")||
             t.text.Contains("售卖")||t.text.Contains("是否")||t.text.Contains("算了")||t.text.Contains("付款"))||
           local.Count(t=>t.text=="价格"&&t.x>.24*w&&C(t)>.16*h&&C(t)<.94*h)>=2)return false;
        // The buy tab has a green field and a separate white arrow.
        int x=(int)Math.Floor(962*s),y=(int)Math.Floor(123*s);
        int ww=(int)Math.Ceiling(1028*s)-x,hh=(int)Math.Ceiling(149*s)-y;
        var tab=new byte[4*ww*hh];
        view.CopyPixels(new Int32Rect(x,y,ww,hh),tab,4*ww,0);
        int green=0,white=0;
        for(int row=123;row<148;row++)for(int col=962;col<1027;col++){
            int p=4*(((int)Math.Round(row*s)-y)*ww+(int)Math.Round(col*s)-x);
            int b=tab[p],g=tab[p+1],r=tab[p+2];
            if(g>87&&g-r>33&&g-b>17)green++;
            else if(Math.Min(b,Math.Min(g,r))>185)white++;
        }
        return green>=680&&white>=165;
    }
    internal static async System.Threading.Tasks.Task<Slot[]> InsetTagPair(
        CroppedBitmap view,Box[] source,Box[] local,Stall cut){
        var none=Array.Empty<Slot>();
        if(cut is not {Detail:false,Short:false,ButtonUnknown:false,Mechanic:null,Confirmation:null,
            SellNotice:null,TabObscured:false,Trading:false,RaisedShelf:false,PendingLabels.Length:0,
            RedLabels.Length:>=2 and <=12,ShownCount:<=12})return none;
        var probe=cut with{RedLabels=cut.RedLabels.Select(t=>t with{Price=null}).ToArray()};
        var found=InsetRedCore(view,source,local,probe,true).Where(t=>t.Price is >0 and <=99&&
            cut.RedLabels.Any(u=>u.Item.id==t.Item.id&&(u.Price==null||u.Price==t.Price))).ToArray();
        if(found.Length<2)return none;
        double s=view.PixelWidth/1280d;
        const int stride=144,pitch=72;
        var image=new byte[found.Length*pitch*stride];Array.Fill(image,(byte)255);
        var centers=new List<(double left,double cy)>();
        for(int i=0;i<found.Length;i++){
            var title=local.Single(t=>Key(t.text)==Key(found[i].Item.name));
            if(centers.Any(q=>Math.Abs(q.left-title.x)<180*s&&Math.Abs(q.cy-C(title))<188*s))return none;
            centers.Add((title.x,C(title)));
            int col=(int)Math.Round((title.x/s-426)/206);
            int x=(int)Math.Floor((551+206*col)*s),y=(int)Math.Floor(C(title)+115*s);
            int cw=(int)Math.Ceiling(57*s),ch=(int)Math.Ceiling(26*s);
            if(x<0||y<0||x+cw>view.PixelWidth||y+ch>view.PixelHeight)return none;
            var piece=new CroppedBitmap(view,new Int32Rect(x,y,cw,ch));
            double factor=45d/ch;
            var tile=new TransformedBitmap(piece,new ScaleTransform(factor,factor));
            int w=tile.PixelWidth,h=tile.PixelHeight;
            if(w>=stride-8||h>pitch)return none;
            var pixels=new byte[w*h*4];tile.CopyPixels(pixels,w*4,0);
            for(int v=0;v<h;v++)for(int u=0;u<w;u++){
                int k=(v*w+u)*4;
                int lum=Math.Min(pixels[k],Math.Min(pixels[k+1],pixels[k+2]));
                image[(i*pitch+(pitch-h)/2+v)*stride+u+(stride-w)/2]=(byte)(255-Math.Clamp((lum-26)*4,0,255));
            }
        }
        var sheet=BitmapSource.Create(stride,found.Length*pitch,96,96,PixelFormats.Gray8,null,image,stride);sheet.Freeze();
        var words=await ReadStrip(sheet).ConfigureAwait(false);
        if(words==null)return none;
        var result=found.Where((t,i)=>string.Concat(words.Where(b=>b.y>pitch*i+3&&b.y+b.h<(i+1)*pitch-3&&b.h>15)
            .OrderBy(b=>b.x).Select(b=>b.text))=="价格").ToArray();
        return result.Length>=2?result:none;
    }

    // Count the currency glyph at its distinct one/two-digit offset.
    // A missing tens digit cannot move the unit to the single-digit position.
    static bool InsetStroke(byte[] mask,int stride,(int X,int Right,int Y,int Last) b,int digit){
        int w=b.Right-b.X+1,h=b.Last-b.Y+1;
        bool Ink(int x,int y)=>mask[4*((b.Y+y)*stride+b.X+x)]!=0;
        // Damage to the left of a 6 can look like a 5 in both OCR passes.
        // Keep a 5 only if the long horizontal stroke at its top is visible.
        if(digit==5){
            for(int y=0;y*5<h;y++){
                int run=0;
                for(int x=0;x<w;x++){
                    run=Ink(x,y)?run+1:0;
                    if(run*10>=w*6)return true;
                }
            }
            return false;
        }
        // A partial 8 can resemble a 3. Look for a remnant of the left loop.
        int occupied=0;
        for(int y=0;y<h;y++)if(y*10>=h*3&&y*10<=h*7){
            for(int x=0;x*5<w;x++)if(Ink(x,y)){occupied++;break;}
        }
        if(occupied>=2)return false;
        // Erasing a solid rectangle can remove the whole left loop. On this
        // price face the lower bowl of an 8 extends measurably farther right.
        // Compare the unaffected outer edges. Leave ambiguous amounts blank.
        int Right(int y){
            for(int x=w-1;x>=0;x--)if(Ink(x,y))return x;
            return -1;
        }
        int lo=(int)Math.Round(h*.10),hi=(int)Math.Round(h*.40),extra=0;
        for(int y=lo;y<hi;y++){
            int upper=Right(y),lower=Right(h-1-y);
            if(upper<0||lower<0)return false;
            extra+=lower-upper;
        }
        return hi-lo>=5&&Math.Abs(extra)*32<=h*(hi-lo);
    }
    static bool InsetInk(CroppedBitmap view,double edge,double axis,double s,int expected){
        int left=(int)Math.Floor(edge-93*s),top=(int)Math.Floor(axis-18*s);
        int w=(int)Math.Ceiling(edge+4*s)-left,h=(int)Math.Ceiling(axis+19*s)-top;
        if(left<0||top<0||left+w>view.PixelWidth||top+h>view.PixelHeight)return false;
        var buf=new byte[4*w*h];
        view.CopyPixels(new Int32Rect(left,top,w,h),buf,4*w,0);
        int At(int x,int y)=>4*((int)Math.Round(axis-top+y*s)*w+(int)Math.Round(edge-left+x*s));
        int unit=expected<10?48:67,filled=0,blank=0,tint=0;
        for(int y=-12;y<=12;y+=2)for(int x=-16;x<=16;x+=2){
            int i=At(x-unit,y);
            bool ink=buf[i+1] is >=75 and <=150&&Math.Abs(buf[i+1]-buf[i])<28&&Math.Abs(buf[i+1]-buf[i+2])<35;
            if(Math.Abs(x)<.54*y+8&&ink)filled++;
            if(Math.Abs(x)>.59*y+11&&!ink)blank++;
        }
        for(int y=-14;y<=14;y+=2)for(int x=-90;x<=0;x+=2){
            int i=At(x,y);
            if(buf[i+2]>=45&&buf[i+2]-buf[i+1]>25&&buf[i+2]-buf[i]>21)tint++;
        }
        if(filled<52||blank<60||tint<165)return false;
        int start=(int)Math.Floor(edge-(expected<10?28:48)*s)-left,width=w-start,hits=0;
        var mask=new byte[width*h*4];var rect=new Int32Rect(0,0,width,h);
        for(int level=57;level<=97;level+=5){
            LiveFrameDeadline.CheckActive();
            for(int y=0;y<h;y++)for(int x=0;x<width;x++){
                int i=4*(w*y+start+x),p=4*(width*y+x);
                bool on=Math.Min(buf[i],Math.Min(buf[i+1],buf[i+2]))>=level;
                mask[p]=mask[p+1]=mask[p+2]=(byte)(on?255:0);mask[p+3]=255;
            }
            var letters=BitmapSource.Create(width,h,96,96,PixelFormats.Bgra32,null,mask,4*width);
            if(TillDigits.Read(letters,rect,2) is not int n)continue;
            if(n!=expected)return false;
            if(IsolatedDigits(mask,width,h,s,edge-left-start,expected,false,inset:true))hits++;
        }
        return hits>=(expected%10==3?5:3);
    }
    internal static bool CoveredTab(Box[] words,int w,int h)=>words.Any(t=>
        t.x>w*.66&&C(t)>h*.05&&C(t)<h*.29&&
        (t.text.Contains("提取成功")||t.text.Contains("品已刷新")||t.text.Contains("印象加深成功")||
         t.text.Contains("思维已混乱")||t.text.Contains("思维已阻滞")||t.text.Contains("将承受负担")));
    static double C(Box word)=>word.y+.5*word.h;
    static string Key(string name)=>name.Replace('鏨','錾').Replace('、','·').Replace('．','·').Replace('.','·').Replace('-','·').Replace(':','：');
    // A dim suffix can disappear from a crop. A base relic and one of
    // its editions have different effects and cannot confirm one another.
    internal static string EditionStem(string name){
        string key=Key(name);
        return key.Length>2&&key[^2]=='·'&&(key[^1] is 'α' or 'β' or 'γ') ? key[..^2] : key;
    }
    static bool StampEdition(Item item,string[] readings){
        string key=Key(item.name),stem=EditionStem(key);
        if(key==stem&&!Catalog.Items.Any(i=>i.type=="收藏品"&&i.name.Length==key.Length+2&&
            EditionStem(i.name)==stem))return true;
        var words=readings.Select(t=>Key(t.Trim('。','，','、'))).ToArray();
        // For families with suffixes, require an exact full-page reading
        // and a second complete strip. Do not guess which letter was lost.
        return words.Length>=2&&words[0]==key&&words.Skip(1).Contains(key)&&
            !words.Any(t=>t.StartsWith(stem,StringComparison.Ordinal)&&t!=key);
    }
    static Item? Exact(string name){
        if(name.Length is <2 or >14||name.Contains("招募券")||name.Contains("投资"))return null;
        string key=Key(name);
        Item? found=null;
        foreach(var i in Catalog.Items){
            if(i.type!="收藏品"||Key(i.name)!=key)continue;
            if(found!=null)return null;
            found=i;
        }
        return found;
    }
    // Only the optional title/stamp sheet is disposable. A Windows OCR
    // failure here must not erase the primary read or the covered-tab veto.
    // Do not keep partial agreements, retry this frame or swallow expiry.
    internal static async System.Threading.Tasks.Task<Box[]?> ReadStrip(BitmapSource frame){
        LiveFrameDeadline.CheckActive();
        Box[]? result;
        try{
            result=await LocalVision.Read(frame).ConfigureAwait(false);
        }catch(Exception ex)when(ex is NullReferenceException or
            System.Runtime.InteropServices.COMException or InvalidOperationException){
            result=null;
        }
        LiveFrameDeadline.CheckActive();
        return result;
    }
    static async System.Threading.Tasks.Task<HashSet<string>?> CheckLabels(BitmapSource image,byte[] buf,int w,double s,List<(string Name,int Left,int Top)> checks,bool singleWide=false){
        var valid=new HashSet<string>();
        if(checks.Count<(singleWide?1:2))return valid;
        // A second OCR pass on the current bitmap only. Strip out the
        // artwork and unrelated offers to avoid matching a nearby name.
        const int cols=3;
        int step=(int)Math.Round(206*s),height=(int)Math.Round(52*s);
        int wt=step*cols,ht=height*((checks.Count+cols-1)/cols);
        var src=new byte[wt*ht*4];
        int width=(int)Math.Ceiling(193*s),high=(int)Math.Ceiling(32*s);
        for(int t=0;t<checks.Count;t++){
            var (_,x,y)=checks[t];
            if(x<0||y<0||x+width>w||y+high>image.PixelHeight)continue;
            int x0=t%cols*step+(step-width)/2,y0=t/cols*height+(height-high)/2;
            for(int r=0;r<high;r++)
                Buffer.BlockCopy(buf,4*((r+y)*w+x),src,4*((r+y0)*wt+x0),width*4);
        }
        var crop=BitmapSource.Create(wt,ht,96,96,PixelFormats.Bgr32,null,src,wt*4);
        crop.Freeze();
        for(int attempt=0;attempt<2;attempt++) {
            if(attempt==1&&valid.Count==checks.Count)break;
            double factor=attempt==1?(s<1.1?1.42:.81):1;
            BitmapSource frame=crop;
            if(attempt==1){
                frame=new TransformedBitmap(crop,new ScaleTransform(factor,factor));
                frame.Freeze();
            }
            var again=await ReadStrip(frame).ConfigureAwait(false);
            if(again==null)return null;
            for(int t=0;t<checks.Count;t++){
                int x0=t%cols*step,y0=t/cols*height;
                var boxes=again.Where(a=>a.x>=x0*factor&&a.x+a.w<=(x0+step)*factor&&Math.Abs(C(a)/factor-y0-height*.5)<9*s).OrderBy(a=>a.x);
                var name=string.Concat(boxes.Select(a=>a.text)).TrimStart('。','，','、');
                // Ignore one unmatched leading quote only on the second
                // pass when the first pass gave an exact unquoted title.
                var expected=checks[t].Name;
                if(name.StartsWith("“",StringComparison.Ordinal)&&!name.Contains('”')&&
                    !expected.StartsWith("“",StringComparison.Ordinal)&&Exact(name)==null)name=name[1..];
                if(singleWide&&expected.Length==0)continue;
                if(singleWide)name=name.Replace('墻','墙');
                if(Key(expected)==Key(name))valid.Add(expected);
            }
        }
        return valid;
    }
    // Only an already located, dim card may ask for a glyph check.
    // Render the local typeface on demand. No captures or game fonts
    // are saved. If the optional typeface is missing, abstain.
    internal sealed class LetterCheck {
        readonly Dictionary<(char,int), (byte[] Bits,int W,int H)> glyphs=new();
        GlyphTypeface? face;
        internal double Match(byte[] buf,int w,double scale,double x0,double y0,string title,int size,bool skipTip=false){
            try{
                if(face==null){
                    var font=new Typeface(new FontFamily("Microsoft YaHei"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
                    if(!font.TryGetGlyphTypeface(out face))return 0;
                }
                double sum=0;
                for(int j=0;j<title.Length;j++){
                    if(!glyphs.TryGetValue((title[j],size),out var stamp)){
                        if(!face.CharacterToGlyphMap.TryGetValue(title[j],out var id)||id==0)return 0;
                        var shape=face.GetGlyphOutline(id,size,size);
                        var box=shape.Bounds;
                        if(box.Width<10||box.Height<10||box.Width>size+1||box.Height>size+1)return 0;
                        var d=new DrawingVisual();
                        using(var g=d.RenderOpen()){
                            g.PushTransform(new TranslateTransform(-box.Left,-box.Top));
                            g.DrawGeometry(Brushes.White,null,shape);
                            g.Pop();
                        }
                        var bitmap=new RenderTargetBitmap(24,24,96,96,PixelFormats.Pbgra32);
                        bitmap.Render(d);
                        var bits=new byte[24*24*4];bitmap.CopyPixels(bits,24*4,0);
                        glyphs[(title[j],size)]=stamp=(bits,(int)Math.Ceiling(box.Width),(int)Math.Ceiling(box.Height));
                    }
                    // Compare normalized brightness, allowing for subpixel
                    // letter placement at different source resolutions.
                    int m=stamp.W,n=stamp.H;
                    double best=0;
                    for(int dy=-3;dy<=3;dy++)for(int dx=-3;dx<=3;dx++){
                        double dot=0,u=0,v=0,uu=0,vv=0;
                        int clipped=0;
                        for(int y=0;y<n;y++)for(int x=0;x<m;x++){
                            int i=(int)Math.Round(x0+(x+dx+size*j)*scale);
                            int row=(int)Math.Round(y0+(y+dy)*scale);
                            if(i<0||i>=w||row<0||row>=buf.Length/(4*w))return 0;
                            int k=4*(row*w+i);
                            int a=Math.Min(buf[k],Math.Min(buf[k+1],buf[k+2])),b=stamp.Bits[4*(y*24+x)+3];
                            if(skipTip&&a>193){clipped++;continue;}
                            dot+=a*b;u+=a;v+=b;uu+=a*a;vv+=b*b;
                        }
                        if(clipped>64||clipped*5>m*n)continue;
                        double p=m*n-clipped,den=(uu-u*u/p)*(vv-v*v/p);
                        if(den>1)best=Math.Max(best,(dot-u*v/p)/Math.Sqrt(den));
                    }
                    if(best<.52)return 0;
                    sum+=best;
                }
                return sum/title.Length;
            }catch(Exception e)when(e is InvalidOperationException or ArgumentException or NotSupportedException or System.IO.IOException or System.Runtime.InteropServices.COMException){return 0;}
        }
    }
    // OCR must narrow the catalogue down to a single name. No partial
    // title can resolve a tie, including items from other categories.
    static Item? ConfirmTitle(LetterCheck check,string[] reads,byte[] buf,int w,int left,int top,double s){
        bool Han(string t)=>t.Length is >=2 and <=7&&t.All(c=>c>='一'&&c<='鿿');
        bool Near(string t,string a){
            if(t.Length==a.Length){
                int errors=0;
                for(int j=0;j<t.Length;j++)if(t[j]!=a[j]&&++errors>1)return false;
                return true;
            }
            if(t.Length!=a.Length-1||t.Length<4)return false;
            for(int j=1;j<a.Length-1;j++)if(a.Remove(j,1)==t)return true;
            return false;
        }
        var parts=reads.Where(Han).ToArray();
        if(parts.Length==0)return null;
        Item? pick=null;
        foreach(var item in Catalog.Items){
            if(!Han(item.name)||item.name.Length<3||!parts.Any(t=>Near(t,item.name)))continue;
            // A competing reading, even of an unavailable item, is unsafe.
            if(pick!=null)return null;
            pick=item;
        }
        if(pick==null||pick.type!="收藏品")return null;
        string name=pick.name;
        int near=parts.Count(t=>Near(t,name));
        if(name.Length==3&&near<2)return null;
        // Require the title to end here. A clipped prefix is not a match.
        int extra=0;
        for(int y=8;y<24;y++)for(int x=0;x<18;x++){
            int k=4*((top+(int)Math.Round(y*s))*w+left+(int)Math.Round((16+20*name.Length+x)*s));
            if(Math.Min(buf[k],Math.Min(buf[k+1],buf[k+2]))>70)extra++;
        }
        if(extra>19)return null;
        LiveFrameDeadline.CheckActive();
        double score=check.Match(buf,w,s,left+16*s,top+7*s,name,20);
        return score >= (near < 2 ? .68 : .64) ? pick : null;
    }
    // Recover a missed centre mark only below an exact title. Both
    // characters must also survive the regular ink and geometry checks.
    static IEnumerable<(double X,double Y)> StampCentres(LetterCheck check,Box[] words,Box[] tags,byte[] buf,int w,int h,
            double s,double y0,double origin,Slot[] live){
        foreach(var m in words)
            if(m.text=="售罄"&&m.w/s is >=37 and <=53&&m.h/s is >=16 and <=29)
                yield return(m.x+m.w*.5,C(m));
        int attempts=0;
        foreach(var word in words){
            double y=C(word),cy=y+81.5*s;
            if(word.h/s is <13 or >29||y<y0+174*s||cy>h-104*s)continue;
            int c=(int)Math.Round((word.x/s+172-origin)/206);
            if(c is <0 or >3)continue;
            double right=(origin+206*c)*s,cx=right-88*s;
            if((right-word.x)/s is <156 or >180||word.x+word.w>right+8*s||
                words.Any(b=>b.text=="售罄"&&Math.Abs(C(b)-cy)<18*s&&Math.Abs(b.x+.5*b.w-cx)<24*s))continue;
            if(!tags.Any(t=>Math.Abs((C(t)-cy)/s-47.5)<6||
                Math.Abs(Math.Abs((C(t)-cy)/s-47.5)-211)<7))continue;
            var item=Exact(word.text);
            if(item==null||live.Any(x=>x.Item.id==item.id))continue;
            if(cx<40*s||cx>w-40*s||cy<22*s||cy>h-22*s)continue;
            int count=0,light=0;
            int left=22,rightEdge=-22,upper=10,lower=-10;
            for(int j=-9;j<=9;j++)for(int i=-21;i<=21;i++){
                int p=4*((int)Math.Round(cy+j*s)*w+(int)Math.Round(cx+i*s));
                int v=Math.Min(buf[p],Math.Min(buf[p+1],buf[p+2]));
                if(v>78&&v<192)count++;
                if(v>193){
                    light++;
                    left=Math.Min(left,i);rightEdge=Math.Max(rightEdge,i);
                    upper=Math.Min(upper,j);lower=Math.Max(lower,j);
                }
            }
            // A compact bright cursor tip may hide a few pixels in one
            // character only. A broad flash, icon or clipped stamp is unsafe.
            bool tip=light>20;
            if(count<160||tip&&(light>48||rightEdge-left>10||lower-upper>11||
                left<0&&rightEdge>=0||count<260))continue;
            if(++attempts>8)yield break;
            LiveFrameDeadline.CheckActive();
            double threshold=tip ? .65 : .61;
            double score=check.Match(buf,w,s,cx-22*s,cy-11*s,"售罄",22,tip);
            if(score<threshold)score=check.Match(buf,w,s,cx-23*s,cy-11*s,"售罄",23,tip);
            if(score>=threshold)yield return(cx,cy);
        }
    }
    // A sold label is only evidence for the current display. It cannot
    // establish a purchase, a price, a balance or a new shop on its own.
    // Read its title separately after the visible price list is finalized.
    static async System.Threading.Tasks.Task<Slot[]?> Stamps(BitmapSource source,Box[] words,Box[] tags,byte[] buf,int w,int h,
            double s,double y0,double origin,Slot[] live){
        var cells=new List<(int Left,int Top,string Full)>();
        var used=new List<(int Col,double Y)>();
        var check=new LetterCheck();
        foreach(var (cx,cy) in StampCentres(check,words,tags,buf,w,h,s,y0,origin,live)){
            int col=(int)Math.Round((cx/s+88-origin)/206);
            if(col is <0 or >3)continue;
            double right=(origin+206*col)*s,baseline=cy-81.5*s;
            if(Math.Abs((right-cx)/s-88)>5||baseline<y0+174*s||cy>h-104*s)continue;
            // Match this cell to a row of the *confirmed* price grid,
            // including a partially scrolled adjacent row.
            if(!tags.Any(t=>Math.Abs((C(t)-cy)/s-47.5)<6||
                    Math.Abs(Math.Abs((C(t)-cy)/s-47.5)-211)<7))continue;
            if(used.Any(t=>t.Col==col&&Math.Abs(t.Y-cy)<160*s))return Array.Empty<Slot>();
            int x=(int)Math.Round(right-187*s),y=(int)Math.Round(baseline-16*s);
            if(x<0||y<0||x+Math.Ceiling(192*s)>w||y+Math.Ceiling(32*s)>h)continue;
            // A dimmed title and two visible halves of the stamp. Bright
            // text on an active card or an icon under the cursor is unsafe.
            int bright=0,ink=0,l=0,r=0;
            for(int yy=-10;yy<=10;yy++)
                for(int xx=-22;xx<=22;xx++){
                    int p=4*((int)Math.Round(cy+yy*s)*w+(int)Math.Round(cx+xx*s));
                    int v=Math.Min(buf[p],Math.Min(buf[p+1],buf[p+2]));
                    if(v>78&&v<192){if(xx<0)l++;else r++;}
                }
            if(l<42||r<42)continue;
            for(int yy=-9;yy<=9;yy++)
                for(int xx=2;xx<62;xx++){
                    int p=4*((int)Math.Round(baseline+yy*s)*w+x+(int)Math.Round((xx+15)*s));
                    int v=Math.Min(buf[p],Math.Min(buf[p+1],buf[p+2]));
                    if(v>190)bright++;
                    if(v>72&&v<178)ink++;
                }
            if(bright>15||ink<25)continue;
            var title=words.Where(a=>a.x>=right-190*s&&a.x+a.w<right+8*s&&
                Math.Abs(C(a)-baseline)<9*s&&a.h/s is >=13 and <=29).OrderBy(a=>a.x);
            cells.Add((x,y,string.Concat(title.Select(t=>t.text))));
            used.Add((col,cy));
            if(cells.Count>8)return Array.Empty<Slot>();
        }
        if(cells.Count==0)return Array.Empty<Slot>();
        // Pack the normal and contrast-restored labels side by side.
        // Keep the dimensions bounded even when the source is 4K.
        int pitch=(int)Math.Ceiling(218*s),height=(int)Math.Ceiling(53*s);
        int width=pitch*4;
        var atlas=new byte[4*width*height*cells.Count];
        for(int i=0;i<cells.Count;i++){
            var q=cells[i];
            for(int y=0;y<32*s;y++)for(int x=0;x<192*s;x++){
                int p=4*((q.Top+y)*w+q.Left+x);
                int dst=4*((i*height+(int)(10*s)+y)*width+(int)(12*s)+x);
                int neutral=Math.Min(buf[p],Math.Min(buf[p+1],buf[p+2]));
                int peak=Math.Max(buf[p],Math.Max(buf[p+1],buf[p+2]));
                int value=Math.Clamp((neutral-43)*3-Math.Max(peak-neutral-15,0),0,255);
                for(int c=0;c<3;c++){
                    atlas[dst+12*pitch+c]=(byte)(255-value);
                    atlas[dst+c]=buf[p+c];
                    atlas[dst+4*pitch+c]=(byte)Math.Clamp((buf[p+c]-39)*3,0,255);
                    atlas[dst+8*pitch+c]=(byte)(255-Math.Clamp((buf[p+c]-55)*4,0,255));
                }
            }
        }
        var crop=BitmapSource.Create(width,height*cells.Count,96,96,PixelFormats.Bgr32,null,atlas,width*4);
        crop.Freeze();
        double factor=Math.Clamp(1.62/s,.62,2.5);
        var frame=new TransformedBitmap(crop,new ScaleTransform(factor,factor));
        frame.Freeze();
        var boxes=await ReadStrip(frame).ConfigureAwait(false);
        if(boxes==null)return null;
        var sold=new List<Slot>();
        for(int i=0;i<cells.Count;i++){
            string Label(int col)=>string.Concat(boxes.Where(b=>b.x>=col*pitch*factor&&
                b.x+b.w<=(col+1)*pitch*factor&&Math.Abs(C(b)/factor-height*(i+.5))<10*s)
                .OrderBy(t=>t.x).Select(t=>t.text));
            Item? Title(string raw){
                string t=raw.TrimStart('。','，','、').TrimEnd('。','，','、','．','.');
                // Accept differences in quote style, not a missing character or
                // a missing quote. This still requires a corroborating title.
                if(t.Length>=4&&t[0] is '“' or '"'&&t[^1] is '”' or '"'&&
                    t[1..^1].All(c=>c is >= '一' and <= '鿿'))t="“"+t[1..^1]+"”";
                var exact=Exact(t);
                if(exact==null&&t.Length>=5&&t[2] is '，' or '．' or ','){
                    var punct=Exact(t[..2]+"："+t[3..]);
                    if(punct!=null)return punct;
                }
                if(exact!=null||t.Length<5||t[2]!='一'||t.LastIndexOf('一')!=2)return exact;
                return Exact(t[..2]+"·"+t[3..]);
            }
            var readings=new[]{cells[i].Full,Label(0),Label(1),Label(2),Label(3)};
            var matches=readings.Select(Title).OfType<Item>().ToArray();
            // A dim title in quotation marks may be lost in the shared
            // strip. Require a complete original AND two exact rereads.
            if(matches.Length==1&&matches[0].name.StartsWith("“",StringComparison.Ordinal)&&
               matches[0].name.EndsWith("”",StringComparison.Ordinal)&&readings[0]==matches[0].name&&
               !live.Any(t=>t.Item.id==matches[0].id)&&StampEdition(matches[0],readings)){
                var cell=cells[i];
                int x=cell.Left+(int)Math.Round(5*s);
                int tw=(int)Math.Round(184*s),th=(int)Math.Round(32*s);
                if(x+tw<=w&&cell.Top+th<=h){
                    var cropOne=new CroppedBitmap(source,new Int32Rect(x,cell.Top,tw,th));cropOne.Freeze();
                    int same=0;
                    foreach(double zoom in new[]{1.8,2.3}){
                        double factorOne=Math.Clamp(zoom/s,.7,2.6);
                        var tile=new TransformedBitmap(cropOne,new ScaleTransform(factorOne,factorOne));tile.Freeze();
                        var read=await ReadStrip(tile).ConfigureAwait(false);
                        if(read==null)break;
                        string text=string.Concat(read.OrderBy(t=>t.x).Select(t=>t.text));
                        // A thin closing double quote can lose one of
                        // its two strokes. Keep it only when the full
                        // page contains the exact, paired title.
                        if(text.EndsWith("'",StringComparison.Ordinal)&&text.StartsWith("“",StringComparison.Ordinal))
                            text=text[..^1]+"”";
                        if(Title(text)?.id!=matches[0].id)break;
                        same++;
                    }
                    if(same==2){sold.Add(new Slot(matches[0],null,true));continue;}
                }
            }
            if(matches.Length<2){
                var extra=ConfirmTitle(check,readings,buf,w,cells[i].Left,cells[i].Top,s);
                if(extra!=null&&(matches.Length==0||extra.id==matches[0].id)){
                    if(StampEdition(extra,readings)&&!live.Any(t=>t.Item.id==extra.id))
                        sold.Add(new Slot(extra,null,true));
                    continue;
                }
            }
            if(matches.Length==0||matches.Any(t=>t.id!=matches[0].id)||live.Any(t=>t.Item.id==matches[0].id))continue;
            if(matches.Length==1){
                // A broken initial glyph can leave just the trailing text.
                // Require one complete name, the same unique three ideographs
                // in the original and two cuts, and no conflicting exact name.
                string key=Key(matches[0].name);
                if(key.Length<4)continue;
                string tail=key[^3..];
                if(tail.Any(c=>c is <'一' or >'鿿')||
                   !readings[0].EndsWith(tail,StringComparison.Ordinal)||
                   readings.Count(t=>t.EndsWith(tail,StringComparison.Ordinal))<3||
                   Catalog.Items.Any(a=>a.id!=matches[0].id&&Key(a.name).EndsWith(tail,StringComparison.Ordinal)))continue;
            }
            if(StampEdition(matches[0],readings))sold.Add(new Slot(matches[0],null,true));
        }
        return sold.GroupBy(v=>v.Item.id).Where(g=>g.Count()==1).Select(g=>g.First()).ToArray();
    }
    // Dim ordinary two-digit cards only. A clipped title, missing grey
    // currency unit or strike through the price vetoes a stale OCR match.
    static bool IntactRed(byte[] b,int width,double right,double axis,double sx,double sy,bool trayOnly=false){
        if(right-181*sx<0||axis-169*sy<0||right>=width||axis+15*sy>=b.Length/(4*width))return false;
        int At(int x,int y)=>4*((int)Math.Round(axis+y*sy)*width+(int)Math.Round(right+x*sx));
        int title=0,filled=0,blank=0;
        for(int y=-165;y<=-149;y+=2)for(int x=-173;x<=-124;x+=2){
            int p=At(x,y);
            if(Math.Min(b[p],Math.Min(b[p+1],b[p+2]))>124)title++;
        }
        if(title<9)return false;
        for(int y=-12;y<=12;y+=2)for(int x=-16;x<=16;x+=2){
            int p=At(x-67,y);
            bool ink=b[p+1] is >=75 and <=150&&Math.Abs(b[p+1]-b[p])<28&&Math.Abs(b[p+1]-b[p+2])<35;
            if(Math.Abs(x)<.54*y+8&&ink)filled++;
            if(Math.Abs(x)>.59*y+11&&!ink)blank++;
        }
        if(filled<50||blank<54)return false;
        if(trayOnly){
            // A watermark may hide all digits. The title, grey unit and
            // red around the unit can quarantine the offer, never price it.
            int upper=0,lower=0,green=0;
            for(int y=-15;y<=12;y++)for(int x=-92;x< -51;x++){
                int p=At(x,y);
                int blue=b[p],g=b[p+1],red=b[p+2];
                if(g>45&&g-red>18&&blue-red>7&&g-blue is > -20 and <48)green++;
                if(red>=32&&red-g>16&&red-blue>14){
                    if(y< -1)upper++;
                    else lower++;
                }
            }
            return upper>=156&&lower>=105&&upper+lower>=415&&green<46;
        }
        for(int y=-8;y<=8;y++){
            int count=0;
            for(int x=-43;x<=-2;x++){
                int p=At(x,y);
                if(Math.Min(b[p],Math.Min(b[p+1],b[p+2]))>=62)count++;
            }
            if(count<3||count>37)return false;
        }
        return true;
    }

    internal static bool HasRedUnit(BitmapSource image,double right,double axis,bool trayOnly=false){
        double sx=image.PixelWidth/1280d,sy=image.PixelHeight/720d;
        int x=(int)Math.Floor((right-183)*sx),y=(int)Math.Floor((axis-171)*sy);
        int w=(int)Math.Ceiling((right+2)*sx)-x,h=(int)Math.Ceiling((axis+18)*sy)-y;
        if(x<0||y<0||x+w>image.PixelWidth||y+h>image.PixelHeight||w<=0||h<=0)return false;
        if(image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)
            image=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        var buf=new byte[checked(w*h*4)];
        image.CopyPixels(new Int32Rect(x,y,w,h),buf,4*w,0);
        return IntactRed(buf,w,right*sx-x,axis*sy-y,sx,sy,trayOnly);
    }

    // Only for an already located red card. The full-page OCR must
    // include the exact two-digit quote, optionally joined to its triangle.
    // Check the original dim strokes independently; no catalogue price,
    // previous frame or adjacent offer can supply missing digits.
    static int? PrintedRed(Box[] words,byte[] buf,int w,double right,double axis,double s){
        var line=words.Where(b=>b.x<right+3*s&&b.x+b.w>right-47*s&&Math.Abs(C(b)-axis)<12*s).Take(2).ToArray();
        if(line.Length!=1)return null;
        var tag=line[0];
        bool joined=tag.text.Length==3&&tag.text[0] is '厶' or '△';
        string value=joined?tag.text[1..]:tag.text;
        if(value.Length!=2||value[0] is <'1' or >'9'||value[1] is <'0' or >'9'||
           tag.h/s is <25 or >35||Math.Abs(C(tag)-axis)>4*s||
           (right-tag.x-tag.w)/s is < -1 or >6||
           (joined?tag.w/s is <73 or >89:tag.w/s is <34 or >47))return null;
        int expected=(value[0]-'0')*10+value[1]-'0';
        int left=(int)Math.Floor(right-48*s),top=(int)Math.Floor(axis-18*s);
        int width=(int)Math.Ceiling(right+3*s)-left,height=(int)Math.Ceiling(axis+19*s)-top;
        if(left<0||top<0||left+width>w||top+height>buf.Length/(w*4))return null;
        var region=new Int32Rect(0,0,width,height);
        var mask=new byte[width*height*4];
        // The darkened line has a variable black level. Vary the cutoff
        // only in this small box. Fail closed on ANY dissenting digit.
        int matches=0;
        for(int cut=57;cut<=97;cut+=5){
            LiveFrameDeadline.CheckActive();
            for(int y=0;y<height;y++)for(int x=0;x<width;x++){
                int i=4*(w*(top+y)+left+x),p=4*(y*width+x);
                bool on=Math.Min(buf[i],Math.Min(buf[i+1],buf[i+2]))>=cut;
                mask[p]=mask[p+1]=mask[p+2]=(byte)(on?255:0);
                mask[p+3]=255;
            }
            var glyphs=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,mask,4*width);
            var read=TillDigits.Read(glyphs,region,2);
            if(!read.HasValue)continue;
            if(read.Value!=expected)return null;
            matches++;
        }
        return matches>=3?expected:null;
    }

    // A bottom row may be cut by the permanent command bar. The purchase
    // switch, merchant and price tags have separate anchors. A marker alone
    // cannot establish a shop, a sale or the amount of an obscured offer.
    // Reject stale OCR boxes if the text itself has already faded.
    static bool LabelInk(BitmapSource image,Box box){
        int x=(int)Math.Round(box.x),y=(int)Math.Round(box.y);
        int w=(int)Math.Round(box.w),h=(int)Math.Round(box.h);
        if(x<0||y<0||w<12||h<7||w>image.PixelWidth/4||h>image.PixelHeight/9||
           x+w>image.PixelWidth||y+h>image.PixelHeight)return false;
        var data=new byte[4*w*h];
        image.CopyPixels(new Int32Rect(x,y,w,h),data,w*4,0);
        int left=0,right=0;
        for(int i=0;i<data.Length;i+=4){
            if(Math.Min(data[i],Math.Min(data[i+1],data[i+2]))<123)continue;
            if(i/4%w<w/2)left++;else right++;
        }
        int area=w*h;
        return Math.Min(left,right)*18>=area&&(left+right)*10<area*7;
    }
    // The balance in the investment card is part of a normal shelf. During
    // the dissolve, however, a much larger chip with a double rim remains
    // over its right edge. Check both slopes, not the investment caption.
    static bool FadingBank(BitmapSource image,Box[] words){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(!words.Any(b=>b.x>.30*w&&b.x<.49*w&&C(b)>.176*h&&C(b)<.42*h&&b.text.Contains("投资系统"))||
           !words.Any(b=>b.x>.31*w&&b.x<.47*w&&C(b)>.25*h&&C(b)<.54*h&&b.text.Contains("当前余额")))return false;
        var box=Field(image,595,298,90,64);
        var data=new byte[4*box.Width*box.Height];image.CopyPixels(box,data,box.Width*4,0);
        int L(int x,int y){
            int i=4*((int)Math.Round(y*h/720d)-box.Y)*box.Width+4*((int)Math.Round(x*w/1280d)-box.X);
            return (data[i]+2*data[i+1]+data[i+2])/4;
        }
        int votes=0;
        for(int y=325;y<=352;y+=3){
            int dx=(int)Math.Round((y-307)*.57);
            bool Rim(int side){
                int x=640+side*dx;
                int high=L(x,y),low=L(x-side*7,y);
                return high>low+12&&high>L(x+side*8,y)+9&&L(x-side*13,y)>low+6;
            }
            if(Rim(-1)&&Rim(1))votes++;
        }
        return votes>=5;
    }
    // This only inspects a positive native shelf, never an identified
    // quote or a detached picture-in-picture. No dimmed frame gives cash.
    internal static Stall? GuardShelf(BitmapSource image,Box[] words,Stall? shelf){
        if(!Catalog.Sarkaz||shelf is not {Detail:false,Mechanic:null,Confirmation:null,
           SellNotice:null,Framed:false}||!image.IsFrozen||words.Length is <6 or >320)return shelf;
        int w=image.PixelWidth,h=image.PixelHeight;
        if(w is <960 or >4096||Math.Abs(w/(double)h-16d/9)>.012||
           image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)
            return shelf;
        if(FadingBank(image,words))
            return new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · 投资画面切换中，等货架稳定后再读"};
        // One or both buttons can be unreadable while the question and
        // item description are still superimposed on the cards.
        if(words.Any(b=>b.x>.29*w&&b.x<.61*w&&C(b)>.565*h&&C(b)<.64*h&&b.text.Contains("消耗"))&&
           words.Any(b=>b.x>.33*w&&b.x<.52*w&&C(b)>.64*h&&C(b)<.74*h&&b.text.EndsWith("了"))&&
           words.Any(b=>b.x>.35*w&&b.x<.7*w&&C(b)>.29*h&&C(b)<.56*h&&b.text.Length>11))
            return new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · 交易确认中，请核对游戏内的物品和金额"};
        // The expanded exit toggle is on the tray itself. Leave intact
        // any strictly read-only labels that were already visible. Never
        // act on a balance or generate a purchase while leaving.
        if(shelf.OnlyForCheck&&shelf.Money==null)return shelf;
        bool exit=words.Any(b=>b.x>.81*w&&C(b)>.68*h&&C(b)<.81*h&&b.text.Contains("确认离"));
        if(!exit){
            var tile=Field(image,1036,501,244,89);
            var pixels=new byte[tile.Width*tile.Height*4];image.CopyPixels(tile,pixels,tile.Width*4,0);
            int green=0,post=0,cap=0;
            for(int y=511;y<580;y++)for(int x=1044;x<1275;x+=2){
                if(x>=1094&&x<1260)continue;
                int i=4*(((int)Math.Round(y*h/720d)-tile.Y)*tile.Width+(int)Math.Round(x*w/1280d)-tile.X);
                int b=pixels[i],g=pixels[i+1],r=pixels[i+2];
                if(x>=1260&&g-r>23&&b-r>14)green++;
                if(Math.Min(b,Math.Min(g,r))<144)continue;
                if(x>=1088&&x<1094)post++;
                if(x<1094&&y<515)cap++;
            }
            exit=green>285&&post>130&&cap>51;
        }
        return exit?new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · 正在确认离开，已暂停购买建议"}:shelf;
    }
    // Some modifiers cross out the old amount and print a second
    // full-size amount in white. Require an existing unpriced card,
    // a matching tray and at least two readings on this very screen.
    // Never compute a price from the faint digits or a factor.
    static int? CrossedAmount(BitmapSource image,Box[] words,Box price,double s,bool redCard){
        int col=(int)Math.Round((price.x/s-565)/206.4);
        if(col is <0 or >3||Math.Abs(price.x/s-565-206.4*col)>5||
           price.w/s is <26 or >39||price.h/s is <12 or >21||!LabelInk(image,price))return null;
        int edge=(int)Math.Round((596+206.4*col)*s),cy=(int)Math.Round(C(price)+27.5*s);
        if(cy/s is <295 or >612||Math.Abs((price.x+price.w-edge)/s)>5)return null;
        var hits=words.Where(b=>Math.Abs((b.x+b.w-edge)/s)<6&&Math.Abs((C(b)-cy)/s)<6).Take(2).ToArray();
        if(hits.Length!=1||hits[0].w/s is <64 or >148||hits[0].h/s is <24 or >43)return null;
        var text=hits[0].text;
        if(text.Length is <3 or >10||text[..^2].Any(char.IsDigit)||!text[^2..].All(ch=>ch is >= '0' and <= '9')||
           !int.TryParse(text[^2..],out int amount)||amount<10)return null;
        int x0=edge-(int)Math.Round(144*s),y0=cy-(int)Math.Round(20*s);
        int w=(int)Math.Ceiling(150*s),h=(int)Math.Ceiling(41*s);
        if(x0<0||y0<0||x0+w>image.PixelWidth||y0+h>image.PixelHeight)return null;
        var bank=new byte[4*w*h];image.CopyPixels(new Int32Rect(x0,y0,w,h),bank,4*w,0);
        int At(int x,int y)=>4*((cy-y0+(int)Math.Round(s*y))*w+edge-x0+(int)Math.Round(s*x));
        int red=0,green=0;
        bool Symbol(int offset){
            int filled=0,empty=0;
            for(int y=-12;y<=12;y+=2){
                for(int x=-16;x<=16;x+=2){
                    int i=At(x-offset,y);
                    bool mint=bank[i+1]-bank[i+2]>60&&bank[i]-bank[i+2]>35&&bank[i+1]>94;
                    if(Math.Abs(x)<.54*y+8&&mint)filled++;
                    if(Math.Abs(x)>.59*y+11&&!mint)empty++;
                }
            }
            return filled>=50&&empty>=54;
        }
        bool wide=Symbol(122);
        if(wide==Symbol(96))return null;
        for(int y=-12;y<=12;y+=2){
            for(int x=-76;x<0;x+=2){
                int i=At(x,y);
                if(bank[i+2]-bank[i+1]>25&&bank[i+2]-bank[i]>17)red++;
                if(bank[i+1]-bank[i+2]>20)green++;
            }
        }
        if(redCard ? red<133||green>23 : green<250||red>15)return null;
        // A continuous pale strike across the previous amount with
        // visible contrast to the same columns above AND below it.
        bool strike=false;
        for(int y=-4;y<=3;y++){
            int on=0,contrast=0;
            for(int x=wide?-100:-76;x<=(wide?-56:-49);x++){
                int v=bank[At(x,y)+1];
                if(v is <74 or >203)continue;
                on++;
                if(v>bank[At(x,y-4)+1]+22&&v>bank[At(x,y+4)+1]+22)contrast++;
            }
            if(on>=(wide?41:25)&&contrast>=(wide?26:16)){strike=true;break;}
        }
        if(!strike)return null;
        // The crossed field is dim. A bright digit to the left of the
        // accepted pair may be part of a longer or partially covered sum.
        for(int y=-14;y<=14;y++)for(int x=wide?-100:-75;x< -52;x++){
            int i=At(x,y);
            if(Math.Min(bank[i],Math.Min(bank[i+1],bank[i+2]))>190)return null;
        }
        var rect=new Int32Rect(edge-(int)Math.Round(52*s),cy-(int)Math.Round(18*s),
            (int)Math.Round(55*s),(int)Math.Round(37*s));
        var first=TillDigits.Read(image,rect,2);
        var second=TillDigits.Read(image,rect,4);
        if(first!=amount||second!=amount){
            if(wide||first.HasValue||second.HasValue)return null;
            // A small font can miss both segmentation thresholds. Recheck
            // the same price at higher resolution, never override a conflict.
            var cell=new CroppedBitmap(image,rect);cell.Freeze();
            var enlarged=new TransformedBitmap(cell,new ScaleTransform(2,2));enlarged.Freeze();
            var check=new Int32Rect(0,0,enlarged.PixelWidth,enlarged.PixelHeight);
            if(TillDigits.Read(enlarged,check,2)!=amount||TillDigits.Read(enlarged,check,4)!=amount)return null;
        }
        var raw=new byte[4*rect.Width*rect.Height];image.CopyPixels(rect,raw,4*rect.Width,0);
        return SegmentPrice(raw,rect.Width,rect.Height,s,edge-rect.X,amount,false,false,false,true)?amount:null;
    }
    internal static async System.Threading.Tasks.Task<Stall?> ReadCrossed(BitmapSource image,Box[] words,Stall? prior){
        if(!Catalog.Sarkaz||prior is not {Detail:false,Mechanic:null,Confirmation:null,SellNotice:null,
            Framed:false,TabObscured:false,ButtonUnknown:false,RaisedShelf:false,Short:false}||
           prior.RedLabels.Length is <2 or >12||prior.ShownCount>12||
           prior.RedLabels.Count(t=>t.Price==null&&!t.Sold)<2||!NativeShelf(image,words))return prior;
        var tags=words.Where(t=>t.text=="价格").ToArray();
        if(tags.Length is <2 or >12)return prior;
        double s=image.PixelWidth/1280d;
        var green=prior.Rows.ToArray();
        var red=prior.RedLabels.ToArray();
        var all=red.Concat(green).Concat(prior.MaskedOffers).Concat(prior.PendingLabels).ToArray();
        if(all.Select(t=>t.Item.id).Distinct().Count()!=all.Length)return prior;
        var used=new HashSet<Box>();
        var fixes=new List<(Slot[] Rack,int Index,int Amount,Box Tag)>();
        void Collect(Slot[] rack,bool isRed){
            for(int i=0;i<rack.Length;i++){
                var row=rack[i];
                if(row.Sold||row.Price!=null||row.Item.type!="收藏品")continue;
                var name=Key(row.Item.name);
                var title=words.Where(t=>Key(t.text)==name||
                    name.StartsWith('“')&&name.EndsWith('”')&&Key(t.text)==name[1..]&&Exact(t.text)==null).Take(2).ToArray();
                if(title.Length!=1||!LabelInk(image,title[0]))continue;
                // Opening punctuation extends the OCR box towards the
                // price column. A missing mark shifts the leading glyph
                // again. Keep the same one-cell, fresh full-title test.
                bool quoted=name.StartsWith('“')&&name.EndsWith('”');
                int offset=!quoted?140:Key(title[0].text)==name?129:120;
                var fields=tags.Where(t=>Math.Abs((C(t)-C(title[0]))/s-129)<5&&
                    Math.Abs((t.x-title[0].x)/s-offset)<8).ToArray();
                if(fields.Length!=1||!used.Add(fields[0]))continue;
                LiveFrameDeadline.CheckActive();
                if(CrossedAmount(image,words,fields[0],s,isRed) is not int value||
                   prior.Money is int cash&&isRed!=(cash<value))continue;
                fixes.Add((rack,i,value,fields[0]));
            }
        }
        Collect(red,true);
        if(prior.Trading&&green.All(r=>r.Sold||r.Price==null))Collect(green,false);
        if(fixes.Count<2||!fixes.Any(k=>k.Rack==red))return prior;
        // Fresh OCR of only the matching title cells prevents a neighbour
        // being priced by a stale box during a scroll. Never add a new card.
        int w=image.PixelWidth;
        var data=new byte[4*w*image.PixelHeight];image.CopyPixels(data,4*w,0);
        var cells=fixes.Select(k=>(k.Rack[k.Index].Item.name,(int)Math.Round(k.Tag.x-157*s),
            (int)Math.Round(C(k.Tag)-145*s))).ToList();
        var checkedNames=await CheckLabels(image,data,w,s,cells).ConfigureAwait(false);
        if(checkedNames==null||checkedNames.Count<2)return prior;
        int redCount=0;
        foreach(var (rack,i,value,_) in fixes){
            if(!checkedNames.Contains(rack[i].Item.name))continue;
            rack[i]=rack[i] with{Price=value};
            if(rack==red)redCount++;
        }
        return redCount>0?prior with{RedLabels=red,Rows=green}:prior;
    }
    static bool NativeShelf(BitmapSource image,Box[] words){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(w is <960 or >4096||Math.Abs(w/(double)h-16d/9)>.012||!image.IsFrozen||
            words.Length is <8 or >320||CoveredTab(words,w,h))return false;
        if(image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)
            return false;
        if(!words.Any(t=>t.x<w*.28&&C(t)>.48*h&&C(t)<h*.75&&t.text.Contains("坎诺特")&&LabelInk(image,t))||
           !words.Any(t=>t.x>w*.81&&C(t)>.66*h&&C(t)<h*.87&&t.text.Contains("离开")&&LabelInk(image,t))||
           words.Any(t=>t.text.Contains("确认")||t.text.Contains("是否")||t.text.Contains("算了")||
               t.text.Contains("同时出售")||t.text.Contains("批量出售")||t.text.Contains("出售选中")||
               t.text.Contains("剩余可售")||t.text.Contains("交易成功")||t.text.Contains("提取余额")))return false;
        var crop=Field(image,964,124,92,23);
        int green=0,white=0;
        int size=crop.Width*crop.Height;
        var tab=new byte[size*4];image.CopyPixels(crop,tab,crop.Width*4,0);
        for(int i=0;i<tab.Length;i+=4){
            if(tab[i+1]>87&&tab[i+1]-tab[i+2]>33&&tab[i+1]-tab[i]>17)green++;
            if(Math.Min(tab[i+2],Math.Min(tab[i+1],tab[i]))>185)white++;
        }
        return green*5>size*2&&white*20>size;
    }
    static Int32Rect Field(BitmapSource image,int x,int y,int width,int height){
        int X(int i)=>(int)Math.Round(i*image.PixelWidth/1280d);
        int Y(int i)=>(int)Math.Round(i*image.PixelHeight/720d);
        return new Int32Rect(X(x),Y(y),X(x+width)-X(x),Y(y+height)-Y(y));
    }
    // A partial category name can narrow an occluded label, but cannot
    // supply its suffix. Require both parts in the original glyphs.
    static Item? MissingLetter(BitmapSource image,int x,int y,string first,string second){
        if(first.Length<3||first.Length>9||Key(first).IndexOf('：')<2)return null;
        var rect=Field(image,x,y-21,204,42);
        var ink=new byte[rect.Width*rect.Height*4];
        image.CopyPixels(rect,ink,rect.Width*4,0);
        var font=new LetterCheck();
        var parts=Key(first).Split('：');
        if(parts.Length!=2||parts[0].Length!=2||parts[1].Length!=1)return null;
        var s=image.PixelWidth/1280d;
        if(font.Match(ink,rect.Width,s,12*s,12*s,parts[0],20)<.63)return null;
        Item? only=null;
        foreach(var item in Catalog.Items){
            string label=Key(item.name);
            if(label.Length!=5||!label.StartsWith(parts[0]+"：",StringComparison.Ordinal))continue;
            if(font.Match(ink,rect.Width,s,71*s,12*s,label[3..],20)<.64)continue;
            if(only!=null)return null;
            only=item;
        }
        if(only==null||only.type!="收藏品"||!only.name[3..].Contains(parts[1]))return null;
        // Do not complete either a price or a conflicting full word.
        var extra=Exact(second);
        return extra!=null&&extra.id!=only.id?null:only;
    }
    // Visible final digits only. A cropped amount, a conflicting digit, an
    // unavailable red tray or a currency symbol from another slot vetoes it.
    static int? LowPrice(BitmapSource image,Box[] words,int x,int y){
        if(y is <456 or >461)return null;
        double sx=image.PixelWidth/1280d,sy=image.PixelHeight/720d;
        var printed=words.Where(b=>b.x/sx<x+193&&(b.x+b.w)/sx>x+121&&Math.Abs(C(b)/sy-y-157)<14).ToArray();
        var field=Field(image,x+119,y+138,74,40);
        var amount=TillDigits.Read(image,field,3);
        if(amount is not (>0 and <100)||TillDigits.Read(image,Field(image,x+122,y+137,75,39),3)!=amount)return null;
        var tray=Field(image,x+81,y+137,110,39);
        var scan=new byte[tray.Width*tray.Height*4];
        image.CopyPixels(tray,scan,tray.Width*4,0);
        var across=new int[tray.Height];
        int red=0,unit=0,left=0,right=0,strike=0,min=tray.Height,max=-1;
        for(int j=0;j<tray.Height;j++)for(int i=0;i<tray.Width;i++){
            int p=4*(j*tray.Width+i);
            int a=scan[p],b=scan[p+1],r=scan[p+2];
            double u=i/sx,v=j/sy;
            if(r>=45&&r-b>25&&r-a>21)red++;
            if(b>137&&b-r>66&&a-r>38&&b>a-4&&b-a<100){
                if(u<41)left++;
                else if(u<71)right++;
                unit++;
            }
            if(u is >=42 and <=72&&v is >=16 and <=21&&b>100&&b-r>8&&b-r<55)strike++;
            if(u<49||Math.Min(r,Math.Min(a,b))<163)continue;
            across[j]++;min=Math.Min(min,j);max=Math.Max(max,j);
        }
        if(red*12>=tray.Width*tray.Height||unit<240*sx*sy||min<1||max>=tray.Height-1||
           (max-min+1)/sy is <26 or >34)return null;
        // Two overlapping crops can preserve the same false digit.
        // Require unbroken ink through the body in the original image.
        for(int j=min+1;j<max;j++)if(across[j]<2*sx)return null;
        if(printed.Length==1){
            var p=printed[0];
            if(p.h/sy is <23 or >36||p.x/sx<x+124||(p.x+p.w)/sx>x+191||
               p.text!=amount.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))return null;
        }else if(printed.Length!=0||left<285*sx*sy||right>24*sx*sy||strike<15*sx*sy)return null;
        return amount;
    }
    internal static async System.Threading.Tasks.Task<Item?> RecheckTitle(BitmapSource image,int x,int y,string first){
        var names=new List<string>();
        foreach(var rect in new[]{Field(image,x+3,y-17,188,34),Field(image,x+5,y-15,150,30)}){
            var line=new CroppedBitmap(image,rect);line.Freeze();
            var again=await ReadStrip(line).ConfigureAwait(false);
            if(again==null)return null;
            names.Add(Key(string.Concat(again.OrderBy(t=>t.x).Select(t=>t.text))));
        }
        if(names[0]!=names[1]||!names[0].StartsWith(Key(first),StringComparison.Ordinal))return null;
        var item=Exact(names[0]);
        return item!=null&&StampEdition(item,new[]{first,names[0],names[1]})?item:null;
    }
    // Optional second pass on one unpriced, discounted offer, prior to
    // OriginalDigits. Do not enable this for ordinary prices or other topics.
    internal static async System.Threading.Tasks.Task<int?> RetryDiscount(
        BitmapSource pic,Box[] words,Item item,int x,double y,Int32Rect full){
        int w=pic.PixelWidth,h=pic.PixelHeight;
        if(!Catalog.Sarkaz||Math.Abs(w/(double)h-16d/9)>.004||!StallReader.BuyTabActive(pic)||
           CoveredTab(words,w,h)||CoveredSwitch(pic,words)||item.type!="收藏品"||
           y is <144 or >455||words.Any(b=>b.text.Contains("确认")||b.text.Contains("是否")))return null;
        double s=w/1280d;
        var titles=words.Where(b=>Key(b.text)==Key(item.name)).ToArray();
        var labels=words.Where(b=>b.text=="价格"&&Math.Abs((b.x+b.w)/s-x-186)<5&&Math.Abs(C(b)/s-y-129)<5).ToArray();
        if(titles.Length!=1||labels.Length!=1||Math.Abs(C(titles[0])/s-y)>4||
           words.Count(b=>b.x/s<x+194&&(b.x+b.w)/s>x+5&&Math.Abs(C(b)/s-y)<12)!=1)return null;
        var tag=labels[0];
        double r=tag.x+tag.w,cy=C(tag)+28*s;
        if(Math.Abs((r-titles[0].x)/s-172)>5||words.Any(b=>b.x<r+4*s&&
            b.x+b.w>r-66*s&&Math.Abs(C(b)-cy)<16*s)||PairedCoin(pic,r,cy,s))return null;
        int left=(int)Math.Floor(r-55*s),right=(int)Math.Ceiling(r+3*s);
        int top=(int)Math.Floor(cy-18*s),end=(int)Math.Ceiling(cy+19*s);
        if(left<0||top<0||right>w||end>h)return null;
        var local=new Int32Rect(left,top,right-left,end-top);
        if(StallReader.AdditionalInk(pic,full,false) is not int n||n is <1 or >9||
           StallReader.AdditionalInk(pic,local,false)!=n||!PrintedBody(pic,r,cy,s,n))return null;
        var buf=new byte[local.Width*local.Height*4];pic.CopyPixels(local,buf,4*local.Width,0);
        if(!IsolatedDigits(buf,local.Width,local.Height,s,r-left,n,false))return null;
        // The former amount has a continuous tinted strike across the
        // entire tens position. Block any extra ink or partial leading digit.
        var tray=Field(pic,x+76,(int)Math.Round(y)+137,116,40);
        var px=new byte[tray.Width*tray.Height*4];pic.CopyPixels(tray,px,4*tray.Width,0);
        bool strike=false;int unit=0,red=0;
        for(int j=0;j<tray.Height;j++){
            bool line=true;
            for(int i=0;i<tray.Width;i++){
                int p=4*(j*tray.Width+i),b=px[p],g=px[p+1],a=px[p+2],lo=Math.Min(a,Math.Min(b,g));
                double dx=(r-tray.X-i)/s,dy=(tray.Y+j-cy)/s;
                if(dx>79&&g>137&&g-a>66&&b-a>38&&g>b-4&&g-b<100)unit++;
                if(a>=45&&a-g>25&&a-b>21)red++;
                if(dx is >=29 and <=73&&(g<105||g-a is <8 or >57||lo>159))line=false;
                if(dx is >=27 and <=58&&Math.Abs(dy)>3.5&&lo>=95)return null;
            }
            if(line&&Math.Abs(tray.Y+j-cy)<3.5*s)strike=true;
        }
        if(!strike||unit<285*s*s||red*12>=tray.Width*tray.Height||
           (await RecheckTitle(pic,x,(int)Math.Round(y),titles[0].text).ConfigureAwait(false))?.id!=item.id)return null;
        var label=new Box(tag.text,tag.x/s,tag.y/s,tag.w/s,tag.h/s);
        int u=(int)Math.Floor(r-38*s);
        var sheet=Enumerable.Repeat((byte)255,380*65).ToArray();
        if(!StallReader.StampQuote(pic,label,new Int32Rect(u,top,right-u,end-top),sheet))return null;
        for(int j=0;j<65;j++)for(int i=87;i<190;i++){
            int p=j*380+i;sheet[p]=(byte)(sheet[p]<67?0:255);
        }
        var lineImage=BitmapSource.Create(190,65,96,96,PixelFormats.Gray8,null,sheet,380);
        lineImage.Freeze();
        var read=await ReadStrip(lineImage).ConfigureAwait(false);
        return read!=null&&StallReader.QuoteAgrees(read,n)?n:null;
    }
    internal static async System.Threading.Tasks.Task<Stall> CheckBottom(BitmapSource image,Box[] words,Stall prior){
        if(!Catalog.Sarkaz||prior.Detail||prior.Short||prior.ButtonUnknown||prior.Mechanic!=null||
           prior.Confirmation!=null||prior.SellNotice!=null||prior.TabObscured||prior.PendingLabels.Length>0||
           prior.ShownCount>=12||prior.Rows.Count(r=>!r.Sold&&r.Price is >0 and <=99)<2)return prior;
        double sx=image.PixelWidth/1280d,sy=image.PixelHeight/720d;
        var tags=words.Where(t=>t.text=="价格"&&C(t)/sy is >=585 and <=635&&
            t.h/sy is >=10 and <=23&&t.w/sx is >=22 and <=42).ToArray();
        if(tags.Length is <2 or >4||tags.Max(C)-tags.Min(C)>4*sy||!NativeShelf(image,words))return prior;
        int y=(int)Math.Round(tags.Average(C)/sy-129);
        bool covered=y>=466;
        if(!covered&&y>461)return prior;
        var existing=prior.Rows.Concat(prior.MaskedOffers).Concat(prior.RedLabels)
            .Select(t=>EditionStem(t.Item.name)).ToHashSet();
        var candidates=new List<(int x,string first)>();
        var columns=new HashSet<int>();
        foreach(var tag in tags){
            int col=(int)Math.Round((tag.x/sx-564)/206);
            int x=412+207*col;
            if(col is <0 or >3||!columns.Add(col)||Math.Abs(tag.x/sx-564-col*206)>6)return prior;
            if(col==3||!LabelInk(image,tag))continue;
            if(words.Any(b=>b.x/sx>=x-6&&(b.x+b.w)/sx<=x+204&&C(b)/sy>y+32&&C(b)/sy<y+126&&
                    (b.text.Contains("售")||b.text.Contains("SOLD"))))continue;
            var line=words.Where(b=>b.x/sx>=x-5&&(b.x+b.w)/sx<=x+202&&
                Math.Abs(C(b)/sy-y)<9&&b.h/sy is >=10 and <=30).OrderBy(b=>b.x);
            string first=string.Concat(line.Select(t=>t.text));
            if(first.Length is >=2 and <=14&&!existing.Contains(EditionStem(first))&&
               !first.Contains("招募券")&&!first.Contains("投资"))candidates.Add((x,first));
        }
        if(candidates.Count==0)return prior;
        var band=Field(image,408,y-17,628,34);
        var crop=new CroppedBitmap(image,band);crop.Freeze();
        var confirmed=await ReadStrip(crop).ConfigureAwait(false);
        if(confirmed==null)return prior;
        var add=new List<Slot>();
        foreach(var (x,first)in candidates){
            var local=confirmed.Where(b=>(b.x+band.X)/sx>=x-4&&(b.x+b.w+band.X)/sx<=x+201)
                .OrderBy(b=>b.x);
            string second=string.Concat(local.Select(t=>t.text));
            var item=Exact(first);var other=Exact(second);
            if(item!=null&&other!=null&&item.id!=other.id)continue;
            if(covered){
                if(item==null&&other!=null&&first=="一"+second&&other.name.Length>=3)item=other;
                else if(item==null&&second.Length>=2)item=MissingLetter(image,x,y,first,second);
                else if(item==null||other==null)continue;
                if(item==null||existing.Contains(EditionStem(item.name)))continue;
                add.Add(new Slot(item,null));
            }else{
                int? price=LowPrice(image,words,x,y);
                if(price==null)continue;
                if(item==null||other==null){
                    if(first.Length<2||first.Length>7||item==null&&!Key(first).EndsWith('·')&&
                       !second.StartsWith(first,StringComparison.Ordinal))continue;
                    item=await RecheckTitle(image,x,y,first).ConfigureAwait(false);
                }
                if(item==null||other!=null&&item.id!=other.id||existing.Contains(EditionStem(item.name)))continue;
                add.Add(new Slot(item,price));
            }
        }
        if(add.Count==0||prior.ShownCount+add.Count>12||
           add.Select(t=>EditionStem(t.Item.name)).Distinct().Count()!=add.Count)return prior;
        LiveFrameDeadline.CheckActive();
        return covered?prior with{MaskedOffers=prior.MaskedOffers.Concat(add).ToArray(),BottomMasked=add.Count}:
            prior with{Rows=prior.Rows.Concat(add).ToArray()};
    }
    internal static async System.Threading.Tasks.Task<Stall?> InspectAsync(BitmapSource image,Box[] words){
        if(!Catalog.Sarkaz||words.Length is <8 or >320)return null;
        int w=image.PixelWidth,h=image.PixelHeight;
        double ratio=w/(double)h;
        bool tall=Math.Abs(ratio-1.60)<.015;
        bool framed=!tall&&(ratio<2.12||ratio>2.29);
        if(ratio is <1.53 or >2.34||w<960||h<430||w>4096)return null;
        double s=Math.Min(w/1280d,h/720d),y0=0;
        bool Sign(Box a)=>a.x<w*.28&&C(a)>.46*h&&C(a)<.74*h&&
            (a.text.Contains("坎诺特")||a.text.Contains("古怪商人")||a.text.Contains("埙诺特"));
        if(!words.Any(Sign)&&!words.Any(a=>a.x<w*.29&&C(a)>.68*h&&C(a)<.86*h&&a.text.Contains("试探")))return null;
        // The bottom-right exit toggle is part of the shelf. A centre
        // confirmation, payment or sell panel remains a hard veto.
        bool ExitButton(Box b)=>b.text=="确认离开"&&b.x>.84*w&&b.x+b.w<.998*w&&
            b.w/s is >95 and <161&&b.h/s is >22 and <50&&C(b)>.68*h&&C(b)<.82*h;
        if(words.Any(a=>a.text.Contains("是否")||a.text.Contains("算了")||
            a.text.Contains("确认")&&!ExitButton(a)||
            a.text.Contains("剩余可售")||a.text.Contains("批量出售")||a.text.Contains("付款")||
            a.text.Contains("正在提交")||a.text.Contains("出售选中")||a.text.Contains("刷新商品")||
            a.text.Contains("已领取")||a.text.Contains("交易成功")||a.text.Contains("提取余额")))return null;
        bool thought=framed&&words.Any(t=>t.x>w*.66&&C(t)>h*.05&&C(t)<h*.29&&
            (t.text.Contains("思维已混乱")||t.text.Contains("思维已阻滞")||t.text.Contains("将承受负担")))&&
            StillTrading(words,w,h)&&words.Any(Sign);
        bool transient=framed&&!words.Any(t=>t.text.Contains("出售"))&&
            (thought||words.Any(t=>t.x>w*.66&&C(t)<h*.61&&(t.text.Contains("提取成功")||t.text.Contains("品已刷新")||t.text.Contains("印象加深成功"))));
        bool weak=false,raised=false,elbow=false;
        if(framed){
            // The window can include an emulator header and narrow side bars.
            // Estimate the game's actual scale from distinct, aligned columns.
            var guide=words.Where(a=>a.text=="价格"&&a.x>w*.35&&C(a)>.30*h&&C(a)<.87*h&&
                a.w/s is >20 and <40&&a.h/s is >9 and <25).Take(13).ToArray();
            if(guide.Length is <2 or >12)return null;
            var pitches=new List<double>();
            foreach(var a in guide)foreach(var b in guide){
                double dx=b.x+b.w-a.x-a.w;
                if(dx<145*s||Math.Abs(C(b)-C(a))>5*s)continue;
                int gap=(int)Math.Round(dx/(206*s));
                if(gap>=1&&gap<=3)pitches.Add(dx/(206*gap));
            }
            // A sold-out upper row can leave an L instead of a full
            // rectangle. Require the original vertical spacing AND buy
            // tab. Only red price labels are eligible in this geometry.
            elbow=pitches.Count==1&&!transient&&guide.Length==3&&
                words.Any(Sign)&&words.Any(a=>a.text.Contains("购买")&&a.x>.72*w&&C(a)<.24*h)&&
                words.Count(a=>a.text=="售罄"&&a.x>.35*w&&C(a)>.25*h&&C(a)<.86*h)>=2&&
                guide.Any(a=>guide.Any(b=>Math.Abs((a.x+a.w-b.x-b.w)/pitches[0])<4&&
                    Math.Abs((C(a)-C(b))/pitches[0]-211)<4));
            if(pitches.Count==0||pitches.Count==1&&!transient&&!elbow)return null;
            weak=pitches.Count==1&&!elbow;
            pitches.Sort();
            double measured=pitches[pitches.Count/2];
            // In cropped captures the tray follows the bottom of the game,
            // not the top edge of the recording. Require a full price pitch,
            // a real merchant and a separate buy-switch match below.
            raised=measured/s>1.03;
            if(measured/s is <.82 or >1.075||pitches.Any(p=>Math.Abs(p/measured-1)>.028))return null;
            if(raised&&(Math.Abs(ratio-16d/9)>.07||pitches.Count<2||weak||transient||
                !words.Any(Sign)||!words.Any(a=>a.x<w*.27&&C(a)>.67*h&&C(a)<.86*h&&a.text.Contains("试探"))))return null;
            s=measured;
        }
        var tags=words.Where(a=>a.text=="价格"&&a.w/s is >=26 and <=37&&a.h/s is >=12 and <=21&&
            a.x>.35*w&&C(a)>=y0+250*s&&C(a)<=h-127*s).Take(13).ToArray();
        if(tags.Length is <2 or >12)return null;
        // Estimate the tray offset from the right-aligned price tags. A
        // scrolled first row can leave only its price behind the tab strip.
        int Column(Box a)=>(int)Math.Round(((a.x+a.w-w*.5)/s+43)/206);
        var xs=tags.Select(a=>(a.x+a.w)/s-206*Column(a)).OrderBy(v=>v).ToArray();
        double origin=xs[xs.Length/2],right4=(origin+618)*s;
        if(framed&&!elbow&&tags.Select(Column).Distinct().Count()<3){
            if(!transient||tags.Select(Column).Distinct().Count()!=2)return null;
            weak=true;
        }
        if(tags.Any(a=>Column(a) is <0 or >3)||xs.Last()-xs.First()>6||
           origin-w*.5/s is <-54 or >0)return null;
        if(image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)
            image=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        var buf=new byte[4*w*h];image.CopyPixels(buf,w*4,0);
        int At(double x,double y)=>4*(Math.Clamp((int)Math.Round(y),0,h-1)*w+Math.Clamp((int)Math.Round(x),0,w-1));
        bool Green(int i)=>buf[i+1]>87&&buf[i+1]-buf[i+2]>33&&buf[i+1]-buf[i]>17;
        bool White(int i)=>Math.Min(buf[i+2],Math.Min(buf[i+1],buf[i]))>185;
        bool Teal(int i)=>buf[i+1]>135&&buf[i+1]-buf[i+2]>70&&buf[i]-buf[i+2]>40&&buf[i+1]-buf[i] is >0 and <97;
        // Require the green buy tab and its white arrow. Grey SELL, a
        // confirmation prompt or a floating announcement cannot inherit it.
        bool obscured=weak||thought;
        if(framed){
            // Confirm the buy tab independently. A blue SELL arrow or green
            // merchandise below the tab must never be used to align the tray.
            int first=(int)Math.Floor(raised?Math.Max(64*s,h-630*s):104*s);
            int last=(int)Math.Ceiling(164*s+Math.Clamp(h-720*s,0,125*s));
            int start=-1,span=0,top=-1;
            for(int y=first;y<=last;y++){
                int score=0;
                for(int x=-254;x< -189;x++)if(Green(At(right4+s*x,y)))score++;
                if(score>=18){
                    if(start<0)start=y;
                    if(y-start+1>span){span=y-start+1;top=start;}
                }else start=-1;
            }
            if(top<0||span/s is <23 or >45){
                if(!transient)return null;
                y0=Math.Max(0,h-720*s);obscured=true;
            }else y0=top+(span-1)*.5-135*s;
            if(raised){
                if(obscured||span/s is <32 or >43||Math.Abs(y0+720*s-h)>6*s||
                   y0>=-10*s||y0< -60*s||(w-right4)/s is <16 or >61)return null;
            }else if(y0< -9*s||y0+711*s>h)return null;
        }
        int green=0,light=0;
        for(int y=123;y<148;y++)
            for(int x=-254;x< -189;x++){
                int i=At(right4+s*x,y0+s*y);
                if(Green(i))green++;
                else if(White(i))light++;
            }
        // Some wide layouts show the merchant and a price grid but no
        // buy/sell switch. Never turn this evidence into an active shop.
        bool plainWide=false;
        async System.Threading.Tasks.Task<bool> ReviewTray(bool visibleBuy){
            bool SmallRefresh(Box a)=>a.text.EndsWith("刷新",StringComparison.Ordinal)&&
                a.x>w*.24&&a.x+a.w<w*.365&&a.w<103*s&&a.h<29*s&&C(a)/s is >175 and <207;
            if(framed||tall||(!visibleBuy&&green>135)||!words.Any(Sign)||
               (w-right4)/s is <175 or >214||
               words.Any(a=>a.text.Contains("确认")||!visibleBuy&&(a.text.Contains("购买")||a.text.Contains("出售"))||
                   a.text.Contains("持有")||a.text.Contains("提交")||a.text.Contains("消耗")||
                   a.text.Contains("刷新")&&!SmallRefresh(a)||a.text.Contains("取消")||a.text.Contains("继续投资")))return false;
            // A normal exit has a small two-character label and the top
            // and right bars of a grey door in a fixed corner. The confirm
            // state translates the door, even when OCR drops the prefix.
            bool normalExit=words.Any(a=>a.text=="离开"&&(w-a.x)/s is >86 and <104&&
               a.w/s is >60 and <82&&a.h/s is >28 and <46&&Math.Abs(C(a)/s-546)<8);
            bool Neutral(int p)=>buf[p+1] is >92 and <183&&
                Math.Abs(buf[p]-buf[p+1])<16&&Math.Abs(buf[p+2]-buf[p+1])<16;
            int lintel=0,jamb=0;
            for(int i=0;i<34;i++){
                if(Neutral(At(w-(161-i)*s,512*s)))lintel++;
                if(Neutral(At(w-119*s,(520+i)*s)))jamb++;
            }
            if(lintel<29||jamb<29)return false;
            if(!normalExit){
                // Check the entire button caption, including room for the
                // extra confirmation prefix. Never use a suffix match.
                var box=new Int32Rect(w-(int)Math.Ceiling(193*s),(int)Math.Round(518*s),
                    (int)Math.Round(182*s),(int)Math.Round(56*s));
                var crop=new CroppedBitmap(image,box);crop.Freeze();
                var right=await ReadStrip(crop).ConfigureAwait(false);
                if(right==null||!right.Any(a=>a.text=="离开"&&a.x/s is >87 and <106&&a.w/s is >60 and <83)
                    ||right.Any(a=>a.text.Contains("确")||a.text.Contains("认")))return false;
            }
            var upper=tags.Where(a=>Math.Abs(C(a)/s-321)<5).ToArray();
            if(upper.Select(Column).Distinct().Count()<2||
               tags.Except(upper).Any(a=>Math.Abs(C(a)/s-532)>5)||
               !words.Any(t=>t.text.Contains("招募券")&&t.x>.35*w&&
                  (Math.Abs(C(t)/s-192)<8||Math.Abs(C(t)/s-403)<8)))return false;
            return true;
        }
        if((green<680||light<(framed?205:100))&&!obscured){
            if(!await ReviewTray(false).ConfigureAwait(false))return null;
            plainWide=true;obscured=true;
        }
        if(framed){
            // During fade-in the confirmation bar can cover a live price
            // while the OCR still reports just the underlying shelf.
            int radius=Math.Max(2,(int)Math.Round(3.3*s));
            int margin=(int)Math.Round(4.5*s);
            double Edge(int row,int dir){
                int first=row-radius-margin;
                var avg=new double[2*(radius+margin)+1];
                int left=(int)Math.Round(w*.5+51*s),right=(int)Math.Round(w*.5+358*s);
                for(int y=0;y<avg.Length;y++){
                    for(int x=left;x<=right;x++){
                        int i=At(x,first+y);avg[y]+=buf[i+1]-buf[i+2];
                    }
                    avg[y]/=right-left+1;
                }
                double best=0;
                for(int y=radius;y<avg.Length-radius;y++){
                    double jump=0;
                    for(int d=1;d<=radius;d++)jump+=avg[y+d]-avg[y-d];
                    best=Math.Max(best,dir*jump/radius);
                }
                return best;
            }
            if(Edge((int)Math.Round(y0+468*s),1)>=8&&Edge((int)Math.Round(y0+518*s),-1)>=8)return null;
        }
        var targets=new List<(string Name,int Left,int Top)>();
        var dim=new List<(Slot Card,int Left,int Top)>();
        var unavailable=new List<Slot>();
        var guesses=new HashSet<string>();
        var candidates=new List<Slot>();
        // A pointer can break the OCR of 价格 while the actual price and
        // name are still legible. Rebuild search areas, never prices.
        var points=tags.Select(t=>(Right:(double)(t.x+t.w),Axis:C(t),Direct:true)).ToList();
        if(framed||ratio>=2.12){
            foreach(var row in tags.OrderBy(C)){
                double y=C(row);
                var line=tags.Where(t=>Math.Abs(C(t)-y)<4*s).ToArray();
                if(line.Any(t=>C(t)<y))continue;
                var levels=line.Select(C).OrderBy(t=>t).ToArray();
                double mid=levels[levels.Length/2];
                for(int c=0;c<4;c++){
                    double x=(origin+206*c)*s;
                    if(points.Any(p=>Math.Abs(p.Right-x)<15*s&&Math.Abs(p.Axis-mid)<12*s))continue;
                    // Require a matching tag in the same column or two
                    // independent anchors in this row.
                    var peers=tags.Where(t=>Column(t)==c&&Math.Abs(Math.Abs(C(t)-mid)/s-211)<6).ToArray();
                    if(peers.Length!=1&&line.Select(Column).Distinct().Count()<2)continue;
                    if(peers.Length==1)x=peers[0].x+peers[0].w;
                    points.Add((x,mid,false));
                }
            }
        }
        if(plainWide){
            // A one-card second row is easily missed by page OCR. Match
            // both price-tag glyphs to a legible tag in THIS image. Never
            // copy an amount or a name from its neighbour or an old frame.
            var upper=tags.Where(t=>Math.Abs(C(t)/s-321)<5).OrderBy(t=>t.x).First();
            bool SameTag(double x,double y){
                // A red tray darkens both glyphs. Compare the two halves at
                // their own contrast; both must agree at the same offset.
                bool Match(int start,int dx,int dy){
                    const int n=15*17;
                    double a=0,b=0,aa=0,ab=0,bb=0;
                    for(int r=-8;r<=8;r++)for(int col=start;col<start+15;col++){
                        int p=buf[At(upper.x+upper.w+col*s,C(upper)+r*s)+1];
                        int q=buf[At(x+col*s+dx,y+r*s+dy)+1];
                        a+=p;b+=q;aa+=p*p;ab+=p*q;bb+=q*q;
                    }
                    aa-=a*a/n;bb-=b*b/n;ab-=a*b/n;
                    return Math.Min(aa,bb)>n*14*14&&ab>.72*Math.Sqrt(aa*bb);
                }
                for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)
                    if(Match(-30,dx,dy)&&Match(-14,dx,dy))return true;
                return false;
            }
            for(int i=0;i<4;i++){
                double x=(origin+206*i)*s,y=C(upper)+211*s;
                if(points.Any(p=>Math.Abs(p.Right-x)<15*s&&Math.Abs(p.Axis-y)<10*s))continue;
                if(SameTag(x,y))points.Add((x,y,false));
            }
        }
        foreach(var point in points){
            double right=point.Right,baseline=point.Axis-129*s,priceY=point.Axis+28*s;
            if(baseline<y0+174*s||priceY+(framed?16:19)*s>h-84*s)continue;
            var labels=words.Where(a=>a.x>=right-190*s&&a.x+a.w<right+8*s&&
                Math.Abs(C(a)-baseline)<9*s&&a.h/s is >=13 and <=29).OrderBy(a=>a.x).ToArray();
            if(labels.Length is <1 or >4||Math.Abs((labels[0].x-right)/s+172)>17)continue;
            string name=string.Concat(labels.Select(a=>a.text)).TrimStart('。','，','、');
            if(plainWide)name=name.Replace('墻','墙');
            // Keep a split radical tentative until the whole character is
            // read independently from the current card below.
            if(name.Contains("扌京"))name=name.Replace("扌京","掠");
            var item=Exact(name);
            // A single OCR straight quote is only a lookup hint. The red
            // card still has to pass the full, exact title-sheet read.
            bool quote=false;
            if(item==null&&name.Length>=4&&name.Length<=14&&
               (name[0]=='“'&&name[^1]=='"'||name[0]=='"'&&name[^1]=='”')&&
               name[1..^1].All(c=>c is >= '一' and <= '鿿')){
                item=Exact("“"+name[1..^1]+"”");
                quote=item!=null;
            }
            if(item==null&&framed&&name.StartsWith("一",StringComparison.Ordinal))item=Exact(name[1..]);
            if(!plainWide&&item==null&&ratio>=2.12&&name.Length>=4&&name.Length<=10&&name.All(a=>a is >= '一' and <= '鿿'||a is '：' or ':')){
                // A one-glyph miss is a search key only. A unique hit in the
                // catalog still requires a full exact title in the second
                // image pass, the price glyph and a red tray.
                string key=Key(name);
                var near=Catalog.Items.Where(a=>a.type=="收藏品"&&a.name.Length==key.Length&&
                    Key(a.name).Where((c,i)=>c!=key[i]).Count()==1).Take(2).ToArray();
                if(near.Length==1)item=near[0];
            }
            if(item==null)continue;
            // Test the amount and its currency sign as a pair. A cut price,
            // a sale plus sign or a struck-out older amount must not turn
            // a two-digit tag into a one-digit recommendation.
            int l=(int)Math.Floor(right-55*s),top=(int)Math.Floor(priceY-18*s);
            int r=(int)Math.Ceiling(right+3*s),bottom=(int)Math.Ceiling(priceY+19*s);
            if(l<0||top<0||r>w||bottom>h)continue;
            var rect=new Int32Rect(l,top,r-l,bottom-top);
            var digits=words.Where(a=>a.x<right+3*s&&a.x+a.w>right-54*s&&Math.Abs(C(a)-priceY)<12*s&&
                a.text.All(c=>c is >='0' and <='9')).ToArray();
            // Test the tray tint even when the white-price reader succeeds.
            // Raised brightness or a subtitle can brighten a disabled sign.
            int tint=0,buyTint=0;
            for(int y=-14;y<=14;y+=2)
                for(int x=-102;x<0;x+=2){
                    int q=At(right+x*s,priceY+y*s);
                    // An ordinary offer still needs green background away
                    // from the symbol. Faded red is not evidence of stock.
                    if(buf[q+1] is >=31 and <172&&buf[q+1]-buf[q+2]>18&&
                        buf[q]-buf[q+2]>7&&buf[q+1]-buf[q] is >-20 and <48)buyTint++;
                    if(buf[q+2]>=45&&buf[q+2]-buf[q+1]>25&&buf[q+2]-buf[q]>21)tint++;
                }
            bool red=tint>=130;
            if(elbow&&!red)continue;
            if(!red&&(quote||ratio>=2.12&&Key(name)!=Key(item.name)))continue;
            if(!red&&(tint>=60||buyTint<180))continue;
            var amount=TillDigits.Read(image,rect,2);
            if(!amount.HasValue){
                if(red){
                    amount=TillDigits.Read(image,rect,2,true);
                    // A dim sign touches the left edge on some narrow cards.
                    // Only the central numerals may be enhanced. Require both
                    // digits to be present in the independent page OCR.
                    if(!amount.HasValue&&(ratio>=2.12||elbow)&&digits.Length<=1){
                        // If the gray currency sign merges with a single
                        // digit, check a tight cut twice. The sign at the
                        // single-digit position still has to pass Triangle.
                        int one=(int)Math.Floor(right-28*s);
                        var cell=new Int32Rect(one,top,r-one,rect.Height);
                        var value=TillDigits.Read(image,cell,2,true);
                        if(value is >0 and <10&&value==TillDigits.Read(image,cell,4,true)&&
                            (digits.Length==0||digits[0].text==value.ToString()))amount=value;
                    }
                    if(!amount.HasValue&&(digits.Length==1&&digits[0].text.Length==2||framed&&digits.Length==0)){
                        int tight=(int)Math.Floor(right-47*s),pw=r-tight;
                        var grey=new byte[4*pw*rect.Height];
                        for(int y=0;y<rect.Height;y++)
                            for(int x=0;x<pw;x++){
                                int i=4*((top+y)*w+tight+x);
                                byte value=(byte)Math.Min(255,Math.Min(buf[i],Math.Min(buf[i+1],buf[i+2]))*2.18);
                                int j=4*(pw*y+x);
                                grey[j]=grey[j+1]=grey[j+2]=value;grey[j+3]=255;
                            }
                        var cutout=BitmapSource.Create(pw,rect.Height,96,96,PixelFormats.Bgra32,null,grey,pw*4);
                        var value2=TillDigits.Read(cutout,new Int32Rect(0,0,pw,rect.Height),2);
                        if(value2 is >=10){
                            if(digits.Length==1&&value2.ToString()==digits[0].text)amount=value2;
                            if(digits.Length==0&&framed&&TillDigits.Read(image,new Int32Rect(tight,top,pw,rect.Height),2,true)==value2&&
                                TillDigits.Read(cutout,new Int32Rect(0,0,pw,rect.Height),4)==value2)amount=value2;
                        }
                    }
                }
                else if(digits.Length==1){
                    var extra=TillDigits.Read(image,rect,4);
                    if(extra.ToString()==digits[0].text)amount=extra;
                }
            }
            // Another price on the same tray can confirm a difficult
            // two-digit read. Require an exact OCR amount, a separately
            // recognised amount, and both complete glyphs on both cards.
            if(!amount.HasValue&&(!red||framed)&&digits.Length==1&&digits[0].text.Length==2){
                bool Match(int from,int to,int step,int dx,int dy){
                    int hit=0,total=0;
                    for(int y=0;y<rect.Height;y++)
                        for(int x=from;x<to;x++){
                            int a=4*(w*(top+y)+l+x),b=a+step+4*(dx+w*dy);
                            bool ink=Math.Min(Math.Min(buf[a],buf[a+1]),buf[a+2])>=(red?86:158);
                            bool other=Math.Min(Math.Min(buf[b],buf[b+1]),buf[b+2])>=(red?86:158);
                            if(ink&&other)hit++;
                            if(ink||other)total++;
                        }
                    return hit>=24*s*s&&hit>=total*.85;
                }
                foreach(var example in tags){
                    int x=(int)Math.Floor(example.x+example.w-55*s),y=(int)Math.Floor(C(example)+10*s);
                    if(Math.Abs(x-l)<150*s&&Math.Abs(y-top)<150*s||x<3||y<3||
                        x+rect.Width+3>=w||y+rect.Height+3>=h)continue;
                    var other=TillDigits.Read(image,new Int32Rect(x,y,rect.Width,rect.Height),2,red);
                    if(other is not (>=10 and <=99)||other.ToString()!=digits[0].text)continue;
                    int delta=4*(w*(y-top)+x-l),split=(int)Math.Round(s*28);
                    for(int dy=-2;dy<=2&&!amount.HasValue;dy++)
                        for(int dx=-2;dx<=2;dx++)
                            if(Match(0,split,delta,dx,dy)&&Match(split,rect.Width,delta,dx,dy)){amount=other;break;}
                    if(amount.HasValue)break;
                }
            }
            bool recovered=false;
            if(!amount.HasValue&&red&&Key(name)==Key(item.name)){
                amount=PrintedRed(words,buf,w,right,priceY,s);
                recovered=amount.HasValue;
            }
            // A crossed-out price can merge with a digit in OCR. Only
            // emit a pending label. Verify this exact glyph against two
            // complete, separately read glyphs in the current image.
            if(!red&&obscured&&!amount.HasValue&&digits.Length==0&&point.Direct){
                // Dark recording. Require both glyphs, a full body and
                // the native two-digit currency position. Review only.
                int? shadow=TillDigits.Read(image,rect,2,true);
                if(shadow is >=10 and <=99&&shadow==TillDigits.Read(image,rect,4,true)&&
                   PairedCoin(image,right,priceY,s)&&PrintedBody(image,right,priceY,s,shadow.Value))
                    amount=shadow;
            }
            bool merged=false;
            if(!red&&obscured&&!amount.HasValue&&digits.Length==0&&point.Direct){
                var tails=words.Where(t=>Math.Abs(C(t)-priceY)<8*s&&Math.Abs((t.x+t.w-right)/s)<6&&
                    t.text.Length is >=2 and <=6&&t.text[^1] is >= '1' and <= '9'&&t.w>39*s).ToArray();
                if(tails.Length==1){
                    int digit=tails[0].text[^1]-'0';
                    int one=(int)Math.Floor(right-27*s),matches=0;
                    bool SameGlyph(int x,int y){
                        int common=0,total=0;
                        for(int row=0;row<rect.Height;row++)
                        for(int col=0;col<r-one;col++){
                            int u=4*((top+row)*w+one+col),v=4*((y+row)*w+x+col);
                            bool ink=Math.Min(buf[u],Math.Min(buf[u+1],buf[u+2]))>=158;
                            bool refInk=Math.Min(buf[v],Math.Min(buf[v+1],buf[v+2]))>=158;
                            if(ink&&refInk)common++;
                            if(ink||refInk)total++;
                        }
                        return common>=70*s*s&&common>=total*.88;
                    }
                    foreach(var other in tags){
                        double edge=other.x+other.w,axis=C(other)+28*s;
                        if(Math.Abs(edge-right)<150*s&&Math.Abs(axis-priceY)<150*s)continue;
                        int x=(int)Math.Floor(edge-27*s),y=(int)Math.Floor(axis-18*s);
                        if(x<2||y<2||x+r-one+2>=w||y+rect.Height+2>=h)continue;
                        if(!PrintedBody(image,edge,axis,s,digit)||
                            TillDigits.Read(image,new Int32Rect(x,y,r-one,rect.Height),2)!=digit)continue;
                        if(SameGlyph(x,y)||SameGlyph(x-1,y)||SameGlyph(x+1,y))matches++;
                        if(matches==2){merged=true;amount=digit;break;}
                    }
                }
            }
            // A strike through the former price may touch a bright
            // digit. Recheck only the current digit, with full price
            // grid, strike and a separately recognizable currency mark.
            bool compactSale=false;
            if(!red&&framed&&point.Direct&&!obscured&&!amount.HasValue&&digits.Length==0&&
               buyTint>=230&&tags.Length>=4&&(Triangle(80,true)&&Crossed(80)||Triangle(98,true)&&Crossed(98))){
                int edge=(int)Math.Floor(right-28*s);
                var tiny=new Int32Rect(edge,top,r-edge,rect.Height);
                int? v=TillDigits.Read(image,tiny,2,true);
                if(v is >0 and <10&&v==TillDigits.Read(image,tiny,4,true)&&
                   TillDigits.Read(image,rect,2,true)==v&&PrintedBody(image,right,priceY,s,v.Value)){
                    amount=v;compactSale=true;
                }
            }
            if(amount is not (>0 and <=99))continue;
            if((raised||thought||obscured)&&!red&&!PrintedBody(image,right,priceY,s,amount.Value))continue;
            if(red&&amount>=10&&!IntactRed(buf,w,right,priceY,s,s))continue;
            double mark=amount<10?48:67;
            bool Triangle(double at,bool strike=false){
                int mint=0,empty=0;
                for(int y=-12;y<=12;y+=2)
                    for(int x=-16;x<=16;x+=2){
                        int i=At(right+s*(x-at),priceY+y*s);
                        bool ink=red&&!strike?buf[i+1] is >=75 and <=150&&Math.Abs(buf[i+1]-buf[i])<28&&Math.Abs(buf[i+1]-buf[i+2])<35:Teal(i);
                        if(Math.Abs(x)<(.54*y+8)){if(ink)mint++;}
                        else if(Math.Abs(x)>.59*y+11&&!ink)empty++;
                    }
                return mint>=50&&empty>=54;
            }
            bool Crossed(double at){
                for(int y=-4;y<=3;y++){
                    int line=0;
                    for(int x=(int)at-19;x>27;x--){
                        int q=At(right-x*s,priceY+y*s);
                        if(buf[q+1]>77&&buf[q+1]<173&&Math.Abs(buf[q+1]-buf[q+2])<56)line++;
                    }
                    if(line>.78*(at-47))return true;
                }
                return false;
            }
            bool sale=false;
            if((merged||compactSale)&&Triangle(mark))continue;
            if(!Triangle(mark)){
                if(amount>=10)continue;
                // A marked-down price can keep a mint sign on a red
                // tray. Its tint always wins over the currency symbol.
                sale=Triangle(80,true)&&Crossed(80)||Triangle(98,true)&&Crossed(98);
                if(!sale)continue;
            }
            if(digits.Length>1||digits.Length==1&&(digits[0].text!=amount.ToString()||
                Math.Abs((digits[0].x+digits[0].w-right)/s)>8))continue;
            // Removing the left edge from an eight can turn it into a
            // high-scoring three. Check span and require independent data
            // for a narrow, ambiguous quote before offering it.
            if(amount%10==3&&digits.Length!=1)continue;
            int inkStart=w,inkEnd=-1;
            int cut=red?72:143;
            for(int x=(int)(right-26*s);x<r;x++)
                for(int y=top;y<bottom;y++){
                    int k=4*(w*y+x);
                    if(Math.Min(Math.Min(buf[k],buf[k+1]),buf[k+2])<cut)continue;
                    inkStart=Math.Min(x,inkStart);inkEnd=Math.Max(x,inkEnd);
                }
            if((right-inkEnd)/s is < -2 or >6||amount%10!=1&&(inkEnd-inkStart+1)/s<19)continue;
            if(red&&(quote||ratio>=2.12&&Key(name)!=Key(item.name)))guesses.Add(item.name);
            if(recovered){
                dim.Add((new Slot(item,amount),(int)Math.Round(right-188*s),(int)Math.Round(baseline-16*s)));
                continue;
            }
            targets.Add((item.name,(int)Math.Round(right-188*s),(int)Math.Round(baseline-16*s)));
            if(red){unavailable.Add(new Slot(item,amount));continue;}
            candidates.Add(new Slot(item,amount));
        }
        if(targets.Select(t=>t.Name).Distinct().Count()!=targets.Count)return null;
        // On mixed shelves preserve the exact-name verification layout.
        // A fuzzy red card must not displace or shift any matched offer.
        // On a red-only rack it still needs an exact second reading.
        if(candidates.Count!=0&&guesses.Count!=0){
            targets.RemoveAll(t=>guesses.Contains(t.Name));
            unavailable.RemoveAll(q=>guesses.Contains(q.Item.name));
        }
        // A single identified relic amongst vouchers is also eligible for
        // review only. Keep the original checks for larger actionable racks.
        bool reviewLone=!plainWide&&!framed&&!tall&&!obscured&&targets.Count==1&&
            guesses.Count==0&&dim.Count==0&&await ReviewTray(true).ConfigureAwait(false);
        var checksWide=targets;
        if((plainWide||reviewLone)&&targets.Count==1){
            // The OCR engine sometimes skips an entire one-word sheet.
            // Include visible neighbouring titles for layout context, not as
            // possible inventory. Only the marked cell can supply its name.
            checksWide=targets.ToList();
            foreach(var point in points){
                int x=(int)Math.Round(point.Right-188*s),y=(int)Math.Round(point.Axis-145*s);
                if(checksWide.Any(t=>Math.Abs(t.Left-x)<10*s&&Math.Abs(t.Top-y)<12*s))continue;
                if(x<0||y<0||x+194*s>w||y+33*s>h)continue;
                if(!words.Any(t=>Math.Abs(t.x-x-16*s)<15*s&&Math.Abs(C(t)-y-16*s)<8*s&&
                      t.w>=28*s&&t.x+t.w<x+190*s))continue;
                checksWide.Add((string.Empty,x,y));
                if(checksWide.Count>=4)break;
            }
        }
        var valid=await CheckLabels(image,buf,w,s,checksWide,plainWide||reviewLone).ConfigureAwait(false);
        if(valid==null)return null;
        if(plainWide||reviewLone){
            foreach(var t in targets)if(!valid.Contains(t.Name)&&
                await LocalTitle(image,t.Left,t.Top,s,t.Name).ConfigureAwait(false))valid.Add(t.Name);
        }
        if(raised&&valid.Count>=2&&targets.Count-valid.Count==1){
            foreach(var t in targets)if(!valid.Contains(t.Name)&&
                await LocalTitle(image,t.Left,t.Top,s,t.Name).ConfigureAwait(false))valid.Add(t.Name);
        }
        Slot? isolated=targets.Count==1&&candidates.Count==1?candidates[0]:null;
        candidates.RemoveAll(q=>!valid.Contains(q.Item.name));
        unavailable.RemoveAll(q=>!valid.Contains(q.Item.name));
        var all=candidates.Concat(unavailable).ToArray();
        if(all.Select(t=>t.Item.id).Distinct().Count()!=all.Length)return null;
        // Support and recruitment cards are not relics. They can fill
        // most of the tray. For a sparse rack require actual stamp ink,
        // the buy switch, price grid and an independent merchant cue.
        bool sparse=framed&&!raised&&!obscured&&!transient&&tags.Length>=4&&
            words.Count(t=>t.text=="售罄"&&t.x>.34*w&&C(t)>.24*h&&C(t)<.87*h)>=2&&
            StillTrading(words,w,h)&&words.Any(t=>t.x<.28*w&&C(t)>.68*h&&C(t)<.86*h&&t.text.Contains("试探"));
        if(all.Length<2&&dim.Count<2&&!sparse&&!plainWide&&!reviewLone)return null;
        // Verify new title strips on a separate sheet so the existing OCR
        // alignment and the sold-out pass cannot be moved by an extra card.
        var stamps=all.Length>=2||sparse||plainWide||reviewLone?await Stamps(image,words,tags,buf,w,h,s,y0,origin,all).ConfigureAwait(false):Array.Empty<Slot>();
        if(stamps==null)return null;
        if(plainWide||reviewLone){
            if(all.Length+stamps.Length==0||stamps.Any(t=>all.Any(a=>a.Item.id==t.Item.id)))return null;
            return new Stall(stamps,null){TabObscured=true,PendingLabels=candidates.ToArray(),RedLabels=unavailable.ToArray()};
        }
        if(sparse&&all.Length<2&&dim.Count==0&&stamps.Length>=2){
            if(isolated!=null&&!stamps.Any(a=>a.Item.id==isolated.Item.id)){
                var t=targets[0];
                if(await SingleOffer(image,t.Left,t.Top,s,t.Name).ConfigureAwait(false))
                    return new Stall(stamps.Append(isolated).ToArray(),null);
            }
            return new Stall(stamps,null){Trading=true};
        }
        if(dim.Count>0){
            var fresh=dim.Where(t=>dim.Count(o=>o.Card.Item.id==t.Card.Item.id)==1&&
                !targets.Any(a=>a.Name==t.Card.Item.name)&&!stamps.Any(a=>a.Item.id==t.Card.Item.id)).ToArray();
            var checks=fresh.Select(a=>(Name:a.Card.Item.name,Left:a.Left,Top:a.Top)).ToList();
            if(checks.Count==1&&targets.Count!=0)checks.Add(targets[0]);
            if(checks.Count>=2){
                var confirmed=await CheckLabels(image,buf,w,s,checks).ConfigureAwait(false);
                if(confirmed==null)return null;
                unavailable.AddRange(fresh.Where(t=>confirmed.Contains(t.Card.Item.name)).Select(t=>t.Card));
            }
        }
        if(all.Length<2){
            // Never promote a previously ambiguous single normal candidate.
            if(unavailable.Count<2)return null;
            candidates.Clear();
        }
        if(obscured)return new Stall(stamps,null){
            TabObscured=true,PendingLabels=candidates.ToArray(),RedLabels=unavailable.ToArray()
        };
        return new Stall(candidates.Concat(stamps).ToArray(),null){RedLabels=unavailable.ToArray(),RaisedShelf=raised};
    }
}
