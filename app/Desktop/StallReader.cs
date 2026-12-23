using System.Text.RegularExpressions;
using Bento.Kitchen;
using Bento.Strategy;
namespace Tide;

internal sealed record Slot(Item Item,int? Price,bool Sold=false);
internal sealed record Stall(Slot[] Rows,int? Money,bool Detail=false,bool Short=false){
    internal bool ButtonUnknown {get;init;}
    internal string Summary=>"行商 · "+Rows.Length+" 件藏品可核对";
    internal string Key=>Money+"/"+Detail+"/"+Short+"/"+ButtonUnknown+"|"+string.Join("|",Rows.Select(r=>r.Item.id+":"+r.Price+":"+r.Sold));
}
// The currency triangle belongs to the card directly above it. A nearby number
// alone may be an investment balance, a discount, an item count or a sale quote.
internal static class StallReader {
    static int? Digits(string s,int max=9999){
        s=s.Trim().Normalize(NormalizationForm.FormKC);
        return s.Length is >0 and <=4&&s.All(c=>c is >='0' and <='9')&&(s.Length==1||s[0]!='0')&&
            int.TryParse(s,out var n)&&n<=max?n:null;
    }
    static Item? Identify(string name){
        var t=HeldReader.Resolve(name);
        if(t!=null)return t;
        var a=RelicBridge.Names(new[]{name}).Where(i=>i.id.Contains("_active_tool_")&&RelicBridge.Match(i.id,i.name)!=null).ToArray();
        return a.Length==1?a[0]:null;
    }
    // OCR may split the purchase button into several blocks. The item
    // description, neighboring columns and prices are separate evidence.
    internal static (bool Blocked,bool Confirm) PurchaseMessage(IEnumerable<Box> normalized){
        var area=normalized.Where(b=>b.h is >=9 and <=62&&b.x+b.w/2 is >=778 and <=1180&&
            b.y+b.h/2 is >=454 and <=525&&b.text.Length!=0).OrderBy(b=>b.x);
        Box? prev=null;
        bool blocked=false,confirm=false;
        string tail="";
        foreach(var b in area){
            if(prev is {} p){
                double gap=b.x-(p.x+p.w),height=Math.Min(p.h,b.h);
                if(gap < -height*.28||gap>height*1.1||Math.Abs(p.y+p.h/2-b.y-b.h/2)>height*.46)tail="";
            }
            tail+=b.text;
            if(tail.Contains("余额不足")||tail.Contains("数量不足")||tail.Contains("源石锭不足"))blocked=true;
            if(tail.Contains("确认购买")||tail.Contains("购买确认"))confirm=true;
            if(tail.Length>4)tail=tail[^4..];
            prev=b;
        }
        return (blocked,confirm);
    }
    // In a purchase dialog this extra pass may veto a recommendation. It never
    // establishes a balance or a price and never turns a dim button into consent.
    internal static bool RepeatedName(string title,string question){
        title=RelicNames.Fold(title);
        question=RelicNames.Fold(question).TrimEnd('？','?','。');
        return title.Contains('輿') && question.Replace('輿','舆').EndsWith("购买"+title.Replace('輿','舆'),StringComparison.Ordinal);
    }
    internal static bool WeakButton(string label){
        string t=RelicNames.Fold(label);
        return t is "余额不足" or "数量不足"||
            (t.Length is >=5 and <=7&&t.StartsWith("源石锭",StringComparison.Ordinal)&&t.EndsWith("不足",StringComparison.Ordinal));
    }
    static async Task<bool> DimButton(BitmapSource pic){
        int x=pic.PixelWidth*804/1280,y=pic.PixelHeight*467/720;
        int w=pic.PixelWidth*340/1280,h=pic.PixelHeight*48/720;
        if(w<=0||h<=0||w>2400||h>480)return false;
        try{
            byte[] src=new byte[w*h*4];
            pic.CopyPixels(new Int32Rect(x,y,w,h),src,w*4,0);
            // Stretch only the low-contrast text range. The cursor can obscure a few pixels.
            int[] hist=new int[256];
            for(int p=0;p<src.Length;p+=4){
                src[p]=(byte)((src[p+2]*3+src[p+1]*5+src[p]*2)/10);
                hist[src[p]]++;
            }
            int P(int n){
                int i=0;
                while(i<255&&hist[i]<=n)n-=hist[i++];
                return i;
            }
            int lo=P(w*h/4),hi=P(w*h*96/100);
            // Check the original contrast transform first. The short label occupies
            // less than 4% of the strip in some themes, so try one narrow, inverted
            // pass at a fixed line height only if the original warning was unreadable.
            for(int pass=0;pass<2;pass++){
                if(pass!=0)hi=P(w*h*99/100);
                if(hi-lo<15)continue;
                var ink=new byte[src.Length];
                for(int p=0;p<src.Length;p+=4){
                    int lum=Math.Clamp((src[p]-lo)*255/(hi-lo),0,255);
                    ink[p]=ink[p+1]=ink[p+2]=(byte)(pass==0?lum:255-lum);
                    ink[p+3]=255;
                }
                BitmapSource crop=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,ink,w*4);crop.Freeze();
                if(pass==0&&w<420){crop=new TransformedBitmap(crop,new ScaleTransform(2,2));crop.Freeze();}
                if(pass==1){
                    var mid=new CroppedBitmap(crop,new Int32Rect(w/5,0,w*3/5,h));mid.Freeze();
                    double scale=42d/h;
                    crop=new TransformedBitmap(mid,new ScaleTransform(scale,scale));crop.Freeze();
                }
                var words=await LocalVision.Read(crop).ConfigureAwait(false);
                string label=string.Concat(words.OrderBy(b=>b.x).Select(b=>b.text));
                if(WeakButton(label)||pass==1&&RelicNames.Fold(label)=="厼额不足")return true;
            }
            return false;
        }catch(Exception e)when(e is not OutOfMemoryException){return false;}
    }
    internal static BitmapSource? CenterField(BitmapSource src){
        int w=src.PixelWidth,h=src.PixelHeight;
        var small=new TransformedBitmap(src,new ScaleTransform(320.0/w,200.0/h));
        var gray=new FormatConvertedBitmap(small,PixelFormats.Gray8,null,0);
        var values=new byte[320*200];gray.CopyPixels(new Int32Rect(0,0,320,200),values,320,0);
        int Margin(bool low){
            for(int y=0;y<22;y++){
                int lit=0,o=320*(low?199-y:y);
                for(int x=12;x<308;x++)if(values[o+x]>15&&++lit>=15)return y;
            }
            return 22;
        }
        int top=Margin(false),bottom=Margin(true);
        if(Math.Abs(top-bottom)>2||top>=22||bottom>=22)return null;
        int y0=(int)Math.Round((top+bottom)*.0025*h),span=h-2*y0,width=(int)Math.Round(span*16/9d);
        if(span<360||width>w||w/(double)span>2.52)return null;
        var cut=new CroppedBitmap(src,new Int32Rect((w-width)/2,y0,width,span));cut.Freeze();
        BitmapSource viewport=cut;
        if(span<720){viewport=new TransformedBitmap(cut,new ScaleTransform(1280.0/width,720.0/span));viewport.Freeze();}
        return viewport;
    }
    // Merchant shelves use a centered sixteen-by-nine field on wider Sui
    // windows. Ignore dark letterbox bands only when both edges agree.
    // HUD currency can lie outside this centered field. Never borrow it from
    // the investment panel or the counter next to it.
    static async Task<Stall?> WideSui(BitmapSource src,Box[] words){
        if(!Catalog.Sui||src.PixelWidth<800||src.PixelHeight<390||
           src.PixelWidth/(double)src.PixelHeight is <1.9 or >2.45||words.Length<5)return null;
        if(words.Any(b=>b.text.Contains("目标生命")||b.text.Contains("确认出售")||b.text.Contains("确认交换")||
           b.text.Contains("刷新商品")||b.text.Contains("已领取")||b.text.Contains("先离开")))return null;
        if(!words.Any(b=>b.text.Contains("投资")||b.text.Contains("购买")||b.text.Contains("坎诺特")||
            b.text.Contains("价格")||b.text.Contains("刷新")||b.text.Contains("离开")))return null;
        try{
            var viewport=CenterField(src);
            if(viewport==null)return null;
            var local=await LocalVision.Read(viewport).ConfigureAwait(false);
            if(local.Any(b=>b.text.Contains("目标生命")||b.text.Contains("刷新商品")||b.text.Contains("确认交换")))return null;
            var screen=await Read(viewport,local).ConfigureAwait(false);
            if(screen==null)return null;
            if(screen.Detail){
                if(screen.Rows.Length!=1||screen.Rows[0].Price==null||screen.ButtonUnknown)return null;
            }else if(screen.Rows.Count(i=>i.Price!=null)<2||
                !local.Any(b=>b.text.Contains("投资")||b.text.Contains("坎诺特")))return null;
            return screen with{Money=null};
        }catch(Exception e)when(e is not OutOfMemoryException){return null;}
    }
    internal static async Task<Stall?> Read(BitmapSource picture,Box[] words){
        int w=picture.PixelWidth,h=picture.PixelHeight;
        if(w<800||h<430||Math.Abs(w/(double)h-16d/9)>.055||words.Length==0)return await WideSui(picture,words).ConfigureAwait(false);
        var boxes=words.Select(b=>new Box(RelicNames.Fold(b.text),b.x*1280/w,b.y*720/h,b.w*1280/w,b.h*720/h)).ToArray();
        bool At(Box b,double x,double y,double ww,double hh)=>b.x+b.w*.5>=x&&b.x+b.w*.5<=x+ww&&b.y+b.h*.5>=y&&b.y+b.h*.5<=y+hh;
        bool Mark(string s,double x,double y,double ww,double hh)=>boxes.Any(b=>At(b,x,y,ww,hh)&&b.text.Contains(s));
        if(Catalog.Sui&&boxes.Any(t=>t.text.Contains("目标生命")&&At(t,300,348,766,174))&&
            boxes.Any(t=>t.text.Contains("购买")||t.text.Contains("交换")))return null;
        var button=PurchaseMessage(boxes);
        bool detail=Mark("购买",570,398,594,76)&&(Mark("是否",493,400,420,80)||button.Confirm||button.Blocked);
        if(!detail&&(button.Confirm||button.Blocked))return null;
        bool trader=Mark("坎诺特",0,365,416,280)||Mark("诡意行商",0,60,410,520)||Mark("古怪商人",0,365,416,280);
        bool leaving=Mark("离开",1040,470,240,185),refresh=Mark("刷新",180,80,270,180);
        bool invested=Mark("投资系统",350,80,425,350);
        int priceWords=boxes.Count(b=>At(b,400,156,865,450)&&b.text.Contains("价格"));
        if(!detail&&!trader&&!leaving&&!invested&&!refresh&&priceWords<2)return null;
        // A dialog can leave the entire shelf legible behind it. Rejoin nearby
        // OCR fragments on the same line for vetoes only, never for prices.
        var body=boxes.Where(b=>At(b,355,90,925,580)&&b.h is >=10 and <=62).ToArray();
        bool Cued(params string[] keys){
            foreach(var b in body){
                if(keys.Any(k=>b.text.Contains(k)))return true;
                if(b.text.Length>4)continue;
                foreach(var next in body){
                    if(next.x<b.x+b.w-2||next.x-b.x-b.w>2.1*b.h||
                        Math.Abs((b.y+b.h/2)-(next.y+next.h/2))>Math.Min(b.h,next.h)*.42)continue;
                    string combined=b.text+next.text;
                    if(keys.Any(k=>combined.Contains(k)))return true;
                    if((b.text is "余" or "确")&&(next.text is "是取" or "提取"))return true;
                }
            }
            return false;
        }
        if(Cued("刷新商品","确认刷新","确认出售","想要出售","是否要出售","出售物品",
            "余额提取","提取余额","确认提取","确认投资","是否投资","是否提取"))return null;
        if(!detail&&Cued("确认购买","购买确认","数量不足","余额不足"))return null;
        if(picture.Format!=PixelFormats.Bgra32&&picture.Format!=PixelFormats.Pbgra32&&picture.Format!=PixelFormats.Bgr32){
            picture=new FormatConvertedBitmap(picture,PixelFormats.Bgra32,null,0);picture.Freeze();
        }
        Int32Rect Rect(double x,double y,double ww,double hh){
            int left=Math.Clamp((int)Math.Floor(x*w/1280),0,w-1),top=Math.Clamp((int)Math.Floor(y*h/720),0,h-1);
            return new Int32Rect(left,top,Math.Clamp((int)Math.Ceiling((x+ww)*w/1280)-left,1,w-left),
                Math.Clamp((int)Math.Ceiling((y+hh)*h/720)-top,1,h-top));
        }
        // At 720p a small investment dialog may disappear completely from
        // full-frame OCR. Its title can only veto a read, never supply prices.
        if(invested&&!detail&&w<=1440){
            var area=Rect(355,146,868,418);
            int width=area.Width,height=area.Height;
            var colors=new byte[width*height*4];
            picture.CopyPixels(area,colors,width*4,0);
            var white=new byte[width*height];
            for(int pos=0;pos<white.Length;pos++){
                int k=pos*4;
                int ink=Math.Min(colors[k],Math.Min(colors[k+1],colors[k+2]));
                white[pos]=(byte)(255-Math.Clamp((ink-110)*3,0,255));
            }
            var crop=BitmapSource.Create(width,height,96,96,PixelFormats.Gray8,null,white,width);
            crop.Freeze();
            try{
                foreach(var line in await LocalVision.Read(crop).ConfigureAwait(false)){
                    string label=RelicNames.Fold(line.text);
                    if(label.Contains("确认投资")||label.Contains("确认提取")||label.Contains("提取余额")||
                       label.Contains("余额提取")||label.Contains("确认出售")||label.Contains("确认刷新"))return null;
                }
            }catch(Exception e)when(e is not OutOfMemoryException){return null;}
        }
        // Limit fallback passes to small, isolated lines on an established shop.
        async Task<string> Crop(double x,double y,double ww,double hh){
            var rect=Rect(x,y,ww,hh);
            var cut=new CroppedBitmap(picture,rect);cut.Freeze();
            var buf=new byte[rect.Width*rect.Height*4];cut.CopyPixels(buf,rect.Width*4,0);
            var pad=Math.Max(3,rect.Height/3);int stride=rect.Width+pad*2;
            var gray=Enumerable.Repeat((byte)255,stride*(rect.Height+2*pad)).ToArray();
            for(int j=0;j<rect.Height;j++)for(int i=0;i<rect.Width;i++){
                int pos=4*(j*rect.Width+i);
                int lum=Math.Min(buf[pos],Math.Min(buf[pos+1],buf[pos+2]));
                gray[(j+pad)*stride+i+pad]=(byte)(255-Math.Clamp(3*(lum-75),0,255));
            }
            var cleaned=BitmapSource.Create(stride,rect.Height+2*pad,96,96,PixelFormats.Gray8,null,gray,stride);cleaned.Freeze();
            var scale=Math.Clamp(31d/rect.Height,.35,2.5);
            var line=new TransformedBitmap(cleaned,new ScaleTransform(scale,scale));line.Freeze();
            try{return string.Concat((await LocalVision.Read(line).ConfigureAwait(false)).OrderBy(t=>t.x).Select(t=>t.text));}
            catch(Exception e)when(e is not OutOfMemoryException){return "";}
        }
        bool Currency(double x,double y,double ww,double hh){
            var rect=Rect(x,y,ww,hh);var buf=new byte[rect.Width*rect.Height*4];picture.CopyPixels(rect,buf,rect.Width*4,0);
            int n=0;
            for(int p=0;p<buf.Length;p+=4)if(buf[p+1]>103&&buf[p]>72&&buf[p+1]-buf[p+2]>68&&buf[p]-buf[p+2]>42&&Math.Abs(buf[p+1]-buf[p])<86)n++;
            return n>rect.Width*rect.Height*.06;
        }
        int? Number(double x,double y,double ww,double hh,int max){
            var reads=boxes.Where(b=>At(b,x,y,ww,hh)&&b.h>=hh*.33).Select(b=>b.text).ToArray();
            if(reads.Length!=1)return null;
            return Digits(reads[0],max);
        }
        // Sui has a second (candle) counter at the far right. Never use it as money.
        double wx=Catalog.Sui?995:1070;
        int? wallet=null;
        if(Currency(wx,6,60,41)){
            var roi=Rect(wx+60,13,125,37);
            var drawn=TillDigits.Read(picture,roi,4);
            var number=Number(wx+60,13,125,37,9999);
            wallet=drawn!=null&&number!=null&&drawn!=number?null:drawn??number;
        }
        if(detail){
            string prompt=string.Concat(boxes.Where(b=>At(b,446,408,720,53)).OrderBy(t=>t.x).Select(t=>t.text));
            var names=boxes.Where(b=>At(b,468,149,687,58)).Select(b=>b.text).ToArray();
            var titles=names.Select(Identify).OfType<Item>().DistinctBy(i=>i.id).ToArray();
            bool recovered=titles.Length==0;
            if(recovered){
                titles=names.Where(n=>RepeatedName(n,prompt)).Select(n=>Identify(n.Replace('輿','舆')))
                    .OfType<Item>().DistinctBy(i=>i.id).ToArray();
            }
            if(titles.Length!=1)return null;
            bool blocked=button.Blocked||(!recovered&&!button.Confirm&&Cued("数量不足","余额不足"));
            if(!blocked&&!button.Confirm)blocked=await DimButton(picture).ConfigureAwait(false);
            if(recovered&&!blocked&&!button.Confirm)return null;
            var digits=Regex.Matches(prompt,@"\d+(?=购买)");
            int? price=digits.Count==1&&Enumerable.Range(0,11).Any(i=>Currency(540+i*30,417,50,39))?Digits(digits[0].Value,999):null;
            return new Stall(new[]{new Slot(titles[0],price)},wallet,true,blocked){ButtonUnknown=!blocked&&!button.Confirm};
        }
        var rows=new List<Slot>();
        var levels=boxes.Where(t=>t.x>=408&&t.x<1225&&t.h is >=10 and <=34&&t.y>=65&&t.y<460&&
            ((t.x-412+207+6)%207)<66).Select(t=>t.y+t.h/2).OrderBy(y=>y).ToList();
        var centers=new List<double>();
        foreach(var level in levels)
            if(!centers.Any(y=>Math.Abs(y-level)<20)&&Enumerable.Range(0,4).Any(i=>Currency(495+i*207,level+136,73,39)))centers.Add(level);
        int priced=0,retries=0;
        for(int col=0;col<4;col++){
            int x=412+207*col;
            var line=boxes.Where(b=>b.x>=x-7&&b.x<x+60&&b.y>=65&&b.y<=512&&b.h is >=10 and <=34)
                .Concat(centers.Select(y=>new Box("",x,y-8,18,16))).OrderBy(b=>b.y).ToArray();
            double last=-50;
            foreach(var left in line){
                double y=left.y+left.h*.5;
                if(y-last<22||y+181>640)continue;
                last=y;
                var strip=boxes.Where(b=>b.x>=x-7&&b.x+b.w<=x+204&&Math.Abs(b.y+b.h*.5-y)<10).OrderBy(b=>b.x);
                string name=string.Concat(strip.Select(b=>b.text));
                if(name.Contains("投资")||name.Contains("招募券"))continue;
                bool sold=Mark("售罄",x,y+40,196,140)||Mark("售完",x,y+40,196,140)||Mark("已售",x,y+40,196,140)||Mark("SOLD",x,y+40,196,140);
                bool marker=Currency(x+83,y+136,73,39);
                bool tag=Mark("价格",x+119,y+109,80,31);
                var item=Identify(name);
                if(item==null&&marker&&(tag||trader||leaving)&&retries++<8){
                    var text=await Crop(x+3,y-16,188,32).ConfigureAwait(false);
                    item=Identify(text);
                    if(item==null){
                        var candidate=CatalogIcons.Read(LunchCoach.Theme).Find(picture,new Bento.Kitchen.HoverPlace((x+97)/1280d,(y+72)/720d));
                        if(candidate!=null&&!GradeMap.Shared(candidate.Id)){
                            var picked=Catalog.Items.FirstOrDefault(i=>i.id==candidate.Id&&i.type=="收藏品");
                            if(picked!=null&&Identify(picked.name)?.id==picked.id&&
                                picked.name.Any(c=>c>127&&(name.Contains(c)||text.Contains(c))))item=picked;
                        }
                    }
                }
                if(item==null)continue;
                int? price=null;
                if(marker&&!sold){
                    priced++;
                    var drawn=TillDigits.Read(picture,Rect(x+119,y+138,74,40),3);
                    var number=Number(x+127,y+132,66,48,999);
                    price=drawn!=null&&number!=null&&drawn!=number?null:drawn??number;
                    if(price==0)price=null;
                }
                if(sold||marker||tag||trader&&leaving)rows.Add(new Slot(item,price,sold));
            }
        }
        if(rows.Count==0||!(trader||leaving||invested||refresh||priceWords>=2&&priced>=2))return null;
        var unique=rows.GroupBy(t=>t.Item.id).Select(g=>g.Count()==1?g.First():new Slot(g.First().Item,null,g.All(t=>t.Sold))).ToArray();
        return new(unique,wallet);
    }
}
