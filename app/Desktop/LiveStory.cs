namespace Tide;

// These are observations of this frame only. A journal correction, the route
// planner's reserve and a price on a vertical edge are not live balances.
internal static class LiveStory
{
    internal static void Read(Reading read,BitmapSource frame,Dictionary<string,string> values){
        if(read.Held!=null||read.Shop!=null||read.Prompt.Length!=0)return;
        var map=read.Map;
        if(Catalog.Sarkaz){
            if(map is not {ok:true,template:"sarkaz",MindMap:{} mind}||
                !mind.FromImage(map)||mind.ManualMeter||!mind.Meter.Valid)return;
            var m=mind.Meter;
            if(m.Ideas is int ideas)values["构想"]=ideas.ToString();
            // Overload is legal. Never cap the numerator at the denominator.
            if(m.Weight is int n&&m.Capacity is int limit)values["负荷"]=n+"/"+limit;
            return;
        }
        if(!Catalog.Sui||map is not {ok:true,template:"sui",floor:>=1 and <=10,Garden:{} garden})return;
        if(map.floor is 9 or 10&&garden.Candle is >=0 and <=99)
            values["烛火"]=garden.Candle.Value.ToString();
        else if(map.floor is 9 or 10&&garden.HudFit&&values.Count>=2&&FrameCandle(read,map,garden,frame) is {} observed)
            values["烛火"]=observed;
        if(Ticket(read,frame,garden.Mode) is {} tickets)values["票券"]=tickets;
    }

    // A fitted map must retain an empty Candle. Confirm a second, independent
    // reading on exactly this frame before proposing a value to LiveWallet.
    static string? FrameCandle(Reading read,Board map,GardenMap garden,BitmapSource frame){
        if(garden.FrameCounter is not {} proof||!proof.Frame.TryGetTarget(out var original)||
           read.Ambiguous||read.Match!=null||read.Event!=""||read.CoveredTitle||read.MovementPanel||
           read.Floor!=map.floor||!map.auto||map.rewrite||!map.Valid())return null;
        int w=frame.PixelWidth,h=frame.PixelHeight;
        if(read.Width!=w||read.Height!=h||h<480||Math.Abs(w/(double)h-16d/9)>.02)return null;
        if(garden.Framed){
            if(garden.HeaderViewport is not {Length:4} q||frame is not CroppedBitmap crop||
               !ReferenceEquals(original,crop.Source)||crop.SourceRect!=new Int32Rect(q[2],q[3],w,h)||
               q[0]!=original.PixelWidth||q[1]!=original.PixelHeight||
               w!=q[0]-2*q[2]||h!=q[1]-2*q[3])return null;
        }else if(!ReferenceEquals(original,frame))return null;
        int x=(int)Math.Floor(w*757d/854),y=(int)Math.Floor(h*63d/480);
        var roi=new CroppedBitmap(frame,new Int32Rect(x,y,w-x,h-y));roi.Freeze();
        var text=HeaderGlyphs.TryNumber(roi,(w*777d/854-x)/(w-x),(w*830d/854-x)/(w-x),
                                     (h*85d/480-y)/(h-y),23d/480*h/(h-y));
        if(text!=proof.Number.ToString())return null;
        foreach(var word in read.Words){
            double u=(word.x+word.w*.5)/w,v=(word.y+word.h*.5)/h;
            if(u is >.90 and <.98&&v is >.135 and <.207&&word.text.Any(char.IsDigit)&&
               word.text.Trim()!=text)return null;
        }
        return text;
    }

    // Rightmost counter beside the split ticket. The ingot triangle to its left,
    // recruitment vouchers on the bottom strip and the candle are all separate.
    static string? Ticket(Reading read,BitmapSource frame,int mode){
        int w=frame.PixelWidth,h=frame.PixelHeight;
        if(h<370||Math.Abs(w/(double)h-16d/9)>.027||mode is not (90 or 820 or 854))return null;
        double sy=h/480d*(mode==90?.9:1),sx=sy*(mode==820?854d/820d:1);
        int X(double right)=>w-(int)Math.Round(right*sx);
        int Y(double y)=>(int)Math.Round(y*sy);
        int start=X(91),width=w-start,height=Y(38);
        var roi=new CroppedBitmap(frame,new Int32Rect(start,0,width,height));
        var pixels=new byte[width*height*4];
        new FormatConvertedBitmap(roi,PixelFormats.Bgra32,null,0).CopyPixels(pixels,width*4,0);
        int White(int x,int y){
            int i=(width*y+x-start)*4;
            return Math.Min(pixels[i],Math.Min(pixels[i+1],pixels[i+2]));
        }
        // Require the pale bottom, grey top and blue background of the icon.
        int grey=0,paper=0,blue=0;
        for(int x=X(75);x<X(69);x++){
            for(int y=Y(8);y<Y(13);y++)if(White(x,y) is >=70 and <=165)grey++;
            for(int y=Y(21);y<Y(26);y++)if(White(x,y)>=165)paper++;
        }
        for(int x=X(89);x<X(81);x++)for(int y=Y(16);y<Y(28);y++){
            int i=(width*y+x-start)*4;
            if(pixels[i]-pixels[i+2]>28&&pixels[i+1]>pixels[i+2]+15)blue++;
        }
        double scale=sx*sy;
        if(grey<13*scale||paper<13*scale||blue<30*scale)return null;

        // A streamer watermark can cover just the units digit. Reject the whole
        // counter if white strokes run below the baseline or into either margin.
        int bleed=0,first=w,last=-1;
        for(int x=X(61);x<X(17);x++){
            for(int y=Y(31);y<Y(36);y++)if(White(x,y)>145)bleed++;
            int ink=0;
            for(int y=Y(15);y<Y(30);y++)if(White(x,y)>150)ink++;
            if(ink>=Math.Max(1,Math.Round(1.5*sy))){
                if(x<X(58)||x>=X(19))return null;
                first=Math.Min(first,x);last=x;
            }
        }
        if(bleed>3*scale||last<X(27))return null;
        var result=HeaderGlyphs.TryNumber(frame,X(61)/(double)w,X(17)/(double)w,22.5*sy/h,12.5*sy/h);
        if(result is not {Length:>=1 and <=3})return null;
        // Reject a legible suffix when the left digit was too short or blurred
        // for the recognizer. Numerals use a roughly ten-pixel advance at 480p.
        double span=(last+1-first)/sx;
        if(span>result.Length*11.5||span<(result.Length-1)*8+3)return null;
        if(read.Width>0&&read.Height>0)foreach(var word in read.Words){
            double x=(word.x+word.w*.5)/read.Width*w,y=(word.y+word.h*.5)/read.Height*h;
            if(x>X(58)&&x<X(18)&&y>Y(15)&&y<Y(30)&&
                int.TryParse(word.text.Trim(),out int n)&&n.ToString()!=result)return null;
        }
        return result;
    }
}
