namespace Tide;

// A recording can include a title bar or letterbox above the game. Recover
// only the command level on a verified Blackflow map. Do not move the board,
// translate cursor coordinates, post cash, or make a second observation.
internal sealed partial class HeaderGlyphs {
    bool levelTitle;
    static string? FramedLevel(BitmapSource frame,bool confirmed) {
        int w0=frame.PixelWidth,h0=frame.PixelHeight;
        if(h0<395||h0>4320||w0<640||w0>8192)return null;
        var extended=new HeaderGlyphs(frame,.198);
        int w=extended.w;
        // One ingot triangle below the regular HUD. Reject ambiguous pairs
        // and clip ends, including a second display of the unshifted HUD.
        var marks=extended.Groups((int)(w*.705),0,w,extended.h,3,110)
            .Where(p=>p.W is >=35 and <=73&&p.H is >=30 and <=66&&p.W>1.02*p.H&&p.W<1.37*p.H&&
                p.Area>.15*p.W*p.H&&p.Area<.65*p.W*p.H).Take(2).ToArray();
        if(marks.Length!=1)return null;
        var m=marks[0];
        if(m.Y<36||m.Y>142||m.Y+m.H>=extended.h-1||!extended.ExitAligned(m))return null;
        int start=(int)Math.Round((m.Y-m.H*.245)*h0/1080.0);
        if(start<6||h0-start<360||w0/(double)(h0-start)>2.56)return null;
        // A symmetric letterbox affects the normalization height. A window
        // title is not a letterbox. Sample just the margins, not the map.
        bool Bars(){
            if(h0-2*start<360||w0/(double)(h0-2*start)>2.56)return false;
            var source=new FormatConvertedBitmap(frame,PixelFormats.Gray8,null,0);
            byte[] pixels=new byte[w0];
            foreach(int y in new[]{start/3,start*2/3,h0-start/3-1,h0-start*2/3-1}){
                source.CopyPixels(new Int32Rect(0,y,w0,1),pixels,w0,0);
                int bright=0;
                for(int i=0;i<w0;i+=3)if(pixels[i]>20)bright++;
                if(bright>w0*.008)return false;
            }
            return true;
        }
        int bottom=Bars()?h0-start:h0;
        if(w0/(double)(bottom-start)<1.54)return null;
        Dictionary<string,string>? Check(int sy) {
            var strip=new CroppedBitmap(frame,new Int32Rect(0,sy,w0,bottom-sy));
            var inner=new HeaderGlyphs(strip){reviewVitals=true,reviewLimit=confirmed,
                reviewBlack=true,allowSupplement=true};
            var values=inner.Parse(true);
            if(!inner.levelTitle||(inner.disputed&Dispute.Level)!=0||!values.ContainsKey("指挥等级"))return null;
            if(inner.obscuredLife||(inner.disputed&Dispute.Life)!=0)values.Remove("目标生命值");
            if(inner.conflictHope)values.Remove("希望");
            if((inner.disputed&Dispute.Ingot)!=0)values.Remove("源石锭");
            return values;
        }
        // These two fits test positional sensitivity on *one* image.
        // Confirmation in LiveWallet still requires another actual frame.
        var first=Check(start);
        if(first==null)return null;
        var second=Check(start-1);
        if(second==null||first["指挥等级"]!=second["指挥等级"])return null;
        foreach(string key in new[]{"目标生命值","源石锭","希望"}){
            if(first.TryGetValue(key,out string? value)&&second.TryGetValue(key,out string? same)&&
               same==value)return first["指挥等级"];
        }
        return null;
    }
    bool ExitAligned(Part m) {
        int area=0;
        for(int y=m.Y;y<m.Y+m.H&&y<h;y+=2)
            for(int x=(int)(w*.009);x<(int)(w*.17);x+=2){
                int i=(y*w+x)*4;
                int r=rgb[i+2];if(r>=60&&r-rgb[i+1]>40&&r-rgb[i]>40)area++;
            }
        return area*4>=.22*m.H*m.H&&area*4<=2.6*m.H*m.H;
    }
}
