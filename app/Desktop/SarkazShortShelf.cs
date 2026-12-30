using Bento.Kitchen;
namespace Tide;

// Single visible card on the narrow drawer over a 20:9 play area.
// Call only after the existing held-page and multi-column readers.
// true/null is a confirmed drawer with unsafe identity or status.
internal static class SarkazShortShelf {
    internal static bool TryRead(BitmapSource image,Box[] words,out HeldSheet? result){
        result=null;
        if(!Catalog.Sarkaz||words.Length<6||!words.Any(b=>b.text=="收起"))return false;
        int w=image.PixelWidth,h=image.PixelHeight;
        double active=w*9d/20,top=(h-active)/2,bottom=top+active;
        if(w<960||w>7680||top<-.002*active||top>.20*active)return false;
        if(words.Any(b=>string.IsNullOrWhiteSpace(b.text)||!double.IsFinite(b.x+b.y+b.w+b.h)||
            b.x<0||b.y<0||b.w<=0||b.h<=0||b.x+b.w>w||b.y+b.h>h))return false;
        // No attempt to infer stock, prices, purchases or choices.
        string[] veto={"购买","出售","已售","售罄","已购","投资","支付","价格","售价","交易","兑换",
                       "商店","商人","货架","选取","领取","确认","结算","结账","战利品","买下","付款",
                       "折扣","招募","返回主菜单","主界面","菜单","设置","￥","¥","$"};
        if(words.Any(b=>b.text.Trim()=="刷新"||veto.Any(t=>b.text.Replace(" ","").Contains(t,StringComparison.Ordinal))))return false;
        double pitch=active*.175;
        static int I(double n)=>(int)Math.Round(n);
        int X(double a)=>I(active*a);
        int Y(double a)=>I(top+active*a);
        bool At(Box b,double cx,double cy,double dx,double dy)=>Math.Abs(b.x+b.w*.5-cx)<dx&&Math.Abs(b.y+b.h*.5-cy)<dy;
        var btn=words.Where(b=>b.text=="收起").ToArray();
        if(btn.Length!=1||!At(btn[0],X(.25),Y(.966),.04*pitch,.031*pitch)||
           btn[0].w/pitch is <.26 or >.39||btn[0].h/pitch is <.124 or >.194)return false;
        var foot=words.Where(b=>b.text=="思绪"&&At(b,w*.5+X(.217),Y(.965),.13*pitch,.04*pitch)||
                                b.text=="干员"&&At(b,w-X(.46),Y(.966),.13*pitch,.04*pitch)||
                                b.text=="编队"&&At(b,w-X(.248),Y(.966),.13*pitch,.04*pitch)).ToArray();
        if(foot.Length!=3||foot.Select(b=>b.text).Distinct().Count()!=3)return false;
        int x=I(w*.5-active*.644),y=Y(.683);
        var labels=words.Where(b=>Math.Abs(b.x-x)<.06*pitch&&Math.Abs(b.y+b.h*.5-y)<.055*pitch).ToArray();
        if(labels.Length!=1)return false;
        var title=labels[0];
        if(title.text.Length is <2 or >10||title.w/pitch is <.22 or >1.39||title.h/pitch is <.116 or >.19)return false;
        var bodies=words.Where(b=>Math.Abs(b.x-x)<.06*pitch&&b.y+b.h*.5-y>.15*pitch&&b.y+b.h*.5-y<.62*pitch)
                        .OrderBy(b=>b.y).ToArray();
        if(bodies.Length is <1 or >3||bodies[0].text.Length<4||bodies.Any(b=>b.h/pitch is <.097 or >.18||b.w>pitch*2.19))return false;
        for(int j=0;j<bodies.Length;j++)
            if(Math.Abs(bodies[j].y+bodies[j].h*.5-y-(.226+j*.166)*pitch)>.05*pitch)return false;
        var item=HeldReader.Resolve(title.text);
        if(item==null||item.name!=title.text||RelicBridge.Tool(item))return false;
        static string Compact(string s)=>string.Concat(s.Where(c=>!char.IsWhiteSpace(c)));
        if(Compact(item.desc)!=Compact(string.Concat(bodies.Select(b=>b.text))))return false;
        if(image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Bgr32&&image.Format!=PixelFormats.Pbgra32)
            image=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        var buf=new byte[4*w*h];image.CopyPixels(buf,4*w,0);
        int K(int px,int py)=>4*(py*w+px);
        bool White(int k)=>Math.Min(buf[k],Math.Min(buf[k+1],buf[k+2]))>=155;
        // Body strokes are dimmer than the button, especially after interpolation.
        bool Body(int k)=>Math.Min(buf[k],Math.Min(buf[k+1],buf[k+2]))>=116&&Math.Abs(buf[k]-buf[k+2])<=42;
        bool Cyan(int k)=>Math.Min(buf[k],buf[k+1])>110&&Math.Min(buf[k],buf[k+1])-buf[k+2]>42&&Math.Abs(buf[k]-buf[k+1])<64;
        bool Green(int k)=>buf[k+1]-buf[k]>20&&buf[k+1]-buf[k+2]>34;
        bool Dark(int k)=>Math.Max(buf[k],Math.Max(buf[k+1],buf[k+2]))<14;
        double Rate(int x0,int y0,int x1,int y1,Func<int,bool> test){
            if(x0<0||y0<0||x1>w||y1>h||x0>=x1||y0>=y1)return 0;
            int n=0;
            for(int py=y0;py<y1;py++)for(int px=x0;px<x1;px++)if(test(K(px,py)))n++;
            return (double)n/((x1-x0)*(y1-y0));
        }
        // Check the actual picture boundaries, ignoring logos outside the central band.
        if(top>.008*active&&(Rate(I(.27*w),Y(-.007),I(.71*w),Y(-.002),Dark)<.96||
                              Rate(I(.27*w),Y(1.002),I(.71*w),Y(1.007),Dark)<.96))return false;
        if(Rate(I(.27*w),Y(.002),I(.71*w),Y(.009),Dark)>.35||
           Rate(I(.27*w),Y(.991),I(.71*w),Y(.998),Dark)>.35)return false;
        bool Ink(Box b,Func<int,bool> test){
            int split=Math.Clamp(b.text.Length,2,5);
            for(int j=0;j<split;j++){
                double f=Rate(I(b.x+b.w*j/split),I(b.y),I(b.x+b.w*(j+1)/split),I(b.y+b.h),test);
                if(f<.058||f>.77)return false;
            }
            return true;
        }
        if(!Ink(btn[0],White)||!foot.All(b=>Ink(b,White))||!Ink(title,Cyan)||!bodies.All(b=>Ink(b,Body)))return false;
        if(Rate(I(.635*w),Y(.899),I(.679*w),Y(.986),Green)<.42)return false;
        // Two horizontal rims, a vertical rim, and a down arrow with clear shoulders.
        bool Near(double ax,double ay){
            int i=X(ax),j=Y(ay),r=Math.Max(1,X(.0025));
            return Rate(i-r,j-r,i+r+1,j+r+1,White)>0;
        }
        int rim=0;
        for(int i=0;i<15;i++)
            if(Near(.1865,.898+.005*i)&&Near(.188+.003*i,.897)&&Near(.188+.003*i,.985))rim++;
        if(rim<13||!Near(.249,.917)||!Near(.249,.927)||!Near(.249,.941)||
           !Near(.236,.929)||!Near(.262,.929)||Near(.235,.917)||Near(.263,.917))return false;
        // A second title or another icon in the tray disqualifies the one-card fallback.
        if(Rate(I(.405*w),Y(.659),I(.92*w),Y(.717),Cyan)>.0018||
           Rate(X(.435),Y(.906),X(.519),Y(.966),k=>!Dark(k)&&Math.Max(buf[k],Math.Max(buf[k+1],buf[k+2]))>70)>.03)return false;
        if(words.Any(b=>b.text.Replace(" ","") is "已使用" or "已用" or "已消耗")||
           SarkazInventoryGrid.Obscured(x,y,title,words,pitch,buf,w,h))return true;
        // Keep even an OCR-silent flat grey patch or a dim badge pending.
        int left=x+I(1.45*pitch),right=x+I(2.10*pitch),dy=I(.063*pitch);
        if(Rate(left,y-dy,right,y+dy,k=>Math.Max(buf[k],Math.Max(buf[k+1],buf[k+2]))>85||
             buf[k+2]>48&&buf[k+2]-Math.Max(buf[k],buf[k+1])>23||
             Math.Abs(buf[k]-buf[k+2])<5&&Math.Abs(buf[k+1]-buf[k+2])<5)>.40)return true;
        try{
            if(!SarkazInventoryGrid.Matches(item,buf,w,h,x,y,pitch,true))return true;
            double mini=.64*pitch;
            if(!SarkazInventoryGrid.Matches(item,buf,w,h,X(.361)+I(.47*mini),Y(.936)-I(.29*mini),mini,true))return true;
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or NotSupportedException or FormatException){return true;}
        result=new HeldSheet(new[]{item},0){ReviewOnly=true};
        return true;
    }
}
