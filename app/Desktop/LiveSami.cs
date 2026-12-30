using System.Text.RegularExpressions;

namespace Tide;

// One frame only. SignalMeter still owns the consecutive-frame check for route costs.
internal static class LiveSami {
    internal static void Read(Reading read,BitmapSource frame,Dictionary<string,string> values){
        if(!Catalog.Sami||read.Map is {template:not "sami"}||frame.PixelWidth<640||frame.PixelHeight<360)return;
        int w=read.Width>0?read.Width:frame.PixelWidth,h=read.Height>0?read.Height:frame.PixelHeight;
        double X(Box b)=>(b.x+b.w*.5)/w;
        double Y(Box b)=>(b.y+b.h*.5)/h;
        // The shop, event and expanded device panel may obscure every node. Require
        // an actual region caption in its usual slot when there is no map.
        if(read.Map==null&&!read.Words.Any(b=>X(b) is >.45 and <.62&&Y(b) is >.04 and <.12&&
            Catalog.IceAreas.Skip(1).Any(name=>b.text.Contains(name))))return;

        if(SignalReader.Read(frame) is int signal)values.TryAdd("抗干扰指数",signal.ToString());

        // rogue_3 uses the vision counter. The old manual key field has no separate
        // icon on the standard map. Never copy vision, difficulty or a relic count.
        var keys=read.Words.Where(b=>X(b)>.62&&Y(b) is >.008 and <.095)
            .Select(b=>Regex.Match(Clean(b),@"^(?:当前)?钥匙[:×]?([0-9]{1,2})$"))
            .Where(m=>m.Success).Select(m=>int.Parse(m.Groups[1].Value)).Distinct().ToArray();
        if(keys.Length==1)values.TryAdd("钥匙",keys[0].ToString());

        // The detail popover scrolls. The two nearby captions and the purple
        // numerator move together, unlike the difficulty badge or an event delta.
        var headings=read.Words.Where(b=>X(b) is >.37 and <.50&&Y(b) is >.15 and <.65&&
            Clean(b)=="当前坍缩值").Distinct().ToArray();
        if(headings.Length!=1)return;
        var label=headings[0];
        if(!read.Words.Any(b=>X(b) is >.25 and <.39&&Y(label)-Y(b) is >.06 and <.17&&Clean(b)=="抗干扰指数"))return;
        var ratios=read.Words.Where(b=>b.h/h is >=.018 and <=.049&&
            (label.x-b.x-b.w)/w is >=-.004 and <.04&&Math.Abs(Y(b)-Y(label))<.028&&X(b) is >.29 and <.41)
            .Select(b=>(Box:b,Text:Clean(b))).Where(p=>p.Text.Contains('/')).Distinct().ToArray();
        if(ratios.Length!=1)return;
        var (box,text)=ratios[0];
        var ratio=Regex.Match(text,@"^(0|[1-9][0-9]?)/([1-9][0-9]?)$");
        if(!ratio.Success)return;
        int current=int.Parse(ratio.Groups[1].Value),next=int.Parse(ratio.Groups[2].Value);
        // The denominator is the next threshold. Check both difficulty tables
        // without inferring a difficulty or reconstructing a missing number.
        if(current>=next||!IceData.Info.tiers.Any(row=>{
            int i=Array.IndexOf(row,next);
            return i>0&&current>=row[i-1];
        }))return;
        if(PurpleNumerator(frame,box,w,h,ratio.Groups[1].Length))
            values.TryAdd("坍缩值",current.ToString());
    }

    static string Clean(Box b)=>b.text.Normalize(NormalizationForm.FormKC).Replace(" ","").Trim();

    static bool PurpleNumerator(BitmapSource frame,Box b,int width,int height,int digits){
        int x=(int)Math.Round(b.x*frame.PixelWidth/width),y=(int)Math.Round(b.y*frame.PixelHeight/height);
        int w=(int)Math.Round(b.w*frame.PixelWidth/width),h=(int)Math.Round(b.h*frame.PixelHeight/height);
        if(x<0||y<0||w<10||h<6||x+w>frame.PixelWidth||y+h>frame.PixelHeight||
            w>h*5||w<h*1.4||(long)w*h>300000)return false;
        var crop=new CroppedBitmap(frame,new Int32Rect(x,y,w,h));
        var data=new byte[w*h*4];
        new FormatConvertedBitmap(crop,PixelFormats.Bgra32,null,0).CopyPixels(data,w*4,0);
        int cut=w*(digits==1?34:45)/100,purple=0,wrong=0,gray=0;
        for(int i=0;i<data.Length;i+=4){
            int col=i/4%w,blue=data[i],green=data[i+1],red=data[i+2];
            if(blue>=135&&Math.Min(green,red)>70&&blue-Math.Max(green,red)>=22){
                if(col<cut)purple++;
                if(col>w*.6)wrong++;
            }
            if(col>w*.6&&Math.Min(blue,Math.Min(green,red))>115&&Math.Abs(blue-red)<22)gray++;
        }
        return purple>=cut*h*.075&&wrong*3<purple&&gray>=w*h*.025;
    }
}
