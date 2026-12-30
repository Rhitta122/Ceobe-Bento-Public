using System.Text.RegularExpressions;
namespace Tide;

// The mechanic buys and sells the same parts at different prices. This
// panel carries no relic slots, inventory changes, payments or receipts.
internal enum MechanicMode { Buy, Sell, ConfirmBuy, ConfirmSell, Grow, Uncertain, ConfirmRefresh, ConfirmEquipped }
internal sealed record RollQuote(int Fee,int Cash,int Times);
internal sealed record PartOffer(int Cell,string Name,int? Ask);
internal sealed record MechanicSheet(MechanicMode Mode,PartOffer[] Offers,int? Refresh=null) {
    internal RollQuote? Roll {get;init;}
    internal string Caption=>Mode switch {
        MechanicMode.ConfirmRefresh=>Roll!=null?"刷新确认  ·  仅按弹窗试算":"刷新确认  ·  等画面稳定再核价",
        MechanicMode.Buy=>Offers.Length>0?"零件在售  "+Offers.Length+" 件可核价":"购买页  ·  暂无可核价零件",
        MechanicMode.Sell=>"出售页  ·  回收价不算买价",
        MechanicMode.ConfirmBuy=>"购买确认  ·  尚未判定成交",
        MechanicMode.ConfirmSell=>"出售确认  ·  尚未判定成交",
        MechanicMode.ConfirmEquipped=>"出售后将切回徒步  ·  尚未判定成交",
        MechanicMode.Grow=>"培育确认  ·  未计入背包",
        _=>"页面切换中  ·  暂停报价"
    };
    internal string Key=>Roll is {} quote?$"parts/ConfirmRefresh/{quote.Fee}/{quote.Cash}/{quote.Times}":"parts/"+Mode+"/"+Refresh+"|"+string.Join("|",Offers.Select(x=>x.Cell+":"+x.Name+":"+x.Ask));
}
internal static class MechanicReader {
    // A failed HUD read may be shifted by the title bar in captured video.
    // Locate the first sustained turquoise band in the upper right. Each
    // candidate still needs the complete crest, coin and right-anchored
    // digits in HeaderGlyphs. Never search the price cells for a balance.
    internal static int? Cash(BitmapSource frame){
        static int? ReadBand(BitmapSource img){
            var value=HeaderGlyphs.Scan(img).GetValueOrDefault("源石锭");
            return value is {Length:>0 and <=4}&&value.All(c=>c is >= '0' and <= '9')&&int.TryParse(value,out int n)?n:null;
        }
        try{
            if(ReadBand(frame) is int value)return value;
            int w=frame.PixelWidth,h=frame.PixelHeight;
            if(h<378||w/(double)h is <1.40 or >2.40)return null;
            int left=(int)(w*.69),width=w-left,height=h/5;
            var data=new byte[width*height*4];
            new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0).CopyPixels(
                new Int32Rect(left,0,width,height),data,4*width,0);
            int first=-1,rows=0;
            for(int y=0;y<height;y++){
                int ink=0;
                for(int x=0;x<width;x++){
                    int j=(y*width+x)*4,b=data[j],g=data[j+1],r=data[j+2];
                    if(r<82&&g>136&&b>84&&g-r>70&&g-b<103)ink++;
                }
                if(ink>=h/110){
                    rows++;
                    if(rows>=Math.Max(3,h/115)){first=y-rows+1;break;}
                }else rows=0;
            }
            if(first<h*.028)return null;
            int step=(int)Math.Round(first*120d/h);
            int? accepted=null;
            int count=0;
            for(int margin=1;margin<=3;margin++){
                int y=(int)Math.Round((step-margin)*h/120d);
                if(y<=0||h-y<360)continue;
                var slice=new CroppedBitmap(frame,new Int32Rect(0,y,w,h-y));slice.Freeze();
                if(ReadBand(slice) is not int quote)continue;
                if(accepted.HasValue&&accepted.Value!=quote)return null;
                accepted=quote;count++;
            }
            return count>=2?accepted:null;
        }catch(Exception e)when(e is not OutOfMemoryException){return null;}
    }
    static string Clean(string text)=>text.Normalize(NormalizationForm.FormKC).Replace(" ","");
    static MechanicSheet Empty(MechanicMode kind)=>new(kind,Array.Empty<PartOffer>());
    // A colour check is local to the left portrait. It prevents a sale in
    // the green merchant, or a part detail in the inventory, claiming this UI.
    static bool Portrait(BitmapSource pic){
        int w=pic.PixelWidth,h=pic.PixelHeight;
        if(w<560||h<340||w/(double)h is <1.30 or >2.60)return false;
        const int cols=48,rows=64;
        var region=new CroppedBitmap(pic,new Int32Rect(0,h/5,(int)(w*.29),(int)(h*.625)));
        var target=new TransformedBitmap(region,new ScaleTransform((cols+.1)/region.PixelWidth,(rows+.1)/region.PixelHeight));
        if(target.PixelWidth<cols||target.PixelHeight<rows)return false;
        var data=new byte[cols*rows*4];
        new FormatConvertedBitmap(target,PixelFormats.Bgra32,null,0).CopyPixels(new Int32Rect(0,0,cols,rows),data,4*cols,0);
        int gold=0;
        for(int j=0;j<data.Length;j+=4){
            int b=data[j],g=data[j+1],r=data[j+2];
            if(g>110&&r>115&&g-b>51&&r-b>49&&Math.Abs(r-g)<70)gold++;
        }
        return gold>cols*rows*.028&&gold<cols*rows*.40;
    }
    // The batch-sale overlay covers the mechanic portrait. Its action row,
    // item grid and unit-price labels belong to the same frame. None of the
    // amounts on that panel is evidence of a purchase or spendable cash.
    internal static MechanicMode? BulkSale(Box[] words,int width,int height){
        if(Catalog.Topic!="blackflow"||width<560||height<340||width/(double)height is <1.30 or >2.60)return null;
        double X(Box b)=>(b.x+b.w*.5)/width;
        double Y(Box b)=>(b.y+b.h*.5)/height;
        bool Footer(Box b)=>Y(b) is >=.79 and <=.92&&b.h/height is >=.010 and <=.052;
        var action=words.Where(b=>Footer(b)&&X(b) is >.80 and <.986&&Clean(b.text).EndsWith("出售",StringComparison.Ordinal)).ToArray();
        if(action.Length!=1)return null;
        var cancel=words.Where(b=>Footer(b)&&X(b) is >.63 and <.824&&Clean(b.text)=="取消").ToArray();
        if(cancel.Length!=1||X(action[0])-X(cancel[0])<.065||Math.Abs(Y(action[0])-Y(cancel[0]))>.024)return null;
        var left=words.Where(b=>X(b) is >.003 and <.675&&Y(b) is >.08 and <.876).ToArray();
        if(!left.Any(b=>Clean(b.text)=="价格"))return null;
        var parts=Catalog.Items.Where(v=>v.type=="零件").Select(v=>v.name).ToHashSet(StringComparer.Ordinal);
        if(left.Select(b=>Clean(b.text)).Where(parts.Contains).Distinct(StringComparer.Ordinal).Take(2).Count()!=2)return null;
        if(words.Any(b=>Clean(b.text).Contains("确认购买")||Clean(b.text).Contains("是否消耗")||
            Clean(b.text).Contains("选择移动方式")||Clean(b.text).Contains("刷新商品")))return null;
        var sale=Clean(action[0].text);
        if(Regex.IsMatch(sale,@"\A[0-9]{0,5}确认出售\z"))return MechanicMode.Sell;
        // A cursor across the verb may leave only 出售 visible. Block item
        // suggestions on that frame but do not infer the intended action.
        if(!words.Any(b=>Footer(b)&&X(b) is >.46 and <.72&&Clean(b.text).EndsWith("重置",StringComparison.Ordinal)))return null;
        return Regex.IsMatch(sale,@"\A[0-9]{0,5}(确[、.]?)?出售\z")?MechanicMode.Uncertain:null;
    }
    // In a cross-fade the portrait and the action row can both be missing.
    // This is only a veto on loose inventory hits. Never infer a sale here.
    internal static bool MixedParts(Box[] words,int width,int height){
        if(Catalog.Topic!="blackflow"||width<560||height<340||width/(double)height is <1.30 or >2.60)return false;
        var prices=words.Where(b=>Clean(b.text)=="价格"&&b.h/height is >.008 and <.039&&
            b.y/height is >.1 and <.86&&b.x>=0&&b.x+b.w<=width).Take(20).ToArray();
        if(prices.Length<2||words.Any(b=>Clean(b.text) is "已持有藏品" or "已持有" or "投资系统" or "前瞻性投资系统"
            or "刷新商品" or "确认购买" or "是否消耗" or "选择移动方式"))return false;
        bool pair=prices.Any(a=>prices.Any(b=>Math.Abs(a.y-b.y)<=.015*height&&
            (b.x-a.x)/height is >.215 and <.247));
        // A clipped cancel button cannot confirm the page. The remaining
        // reset and full sell controls plus a left-hand grid can only veto it.
        if(!pair){
            bool controls=words.Any(a=>Clean(a.text)=="确认出售"&&a.x/width is >.80 and <.96&&a.y/height is >.78 and <.90&&
                words.Any(b=>Clean(b.text).EndsWith("重置",StringComparison.Ordinal)&&b.x/width is >.49 and <.71&&Math.Abs(a.y-b.y)<.024*height));
            if(!controls||prices.Length<4||prices.Any(p=>p.x>width*.68)||!prices.Any(p=>p.x<width*.22))return false;
        }
        // When fading back to the shelf even the item names may be split.
        // Require the grow button inside its own cell and two aligned prices.
        if(words.Any(b=>Clean(b.text)=="开始培育"&&b.x/width is >.25 and <.62&&b.y/height is >.21 and <.53&&
            prices.Any(a=>(a.x-b.x)/height is >.084 and <.121&&(a.y-b.y)/height is >.21 and <.24&&
                prices.Any(c=>Math.Abs(c.y-a.y)<=.015*height&&(c.x-a.x)/height is >.215 and <.247))))return true;
        var parts=Catalog.Items.Where(v=>v.type=="零件").Select(v=>v.name).ToHashSet(StringComparer.Ordinal);
        var cards=words.Where(b=>b.x>=0&&b.x+b.w<=width&&b.y/height is >.065 and <.895&&parts.Contains(Clean(b.text))).ToArray();
        if(cards.Select(b=>Clean(b.text)).Distinct(StringComparer.Ordinal).Take(2).Count()!=2)return false;
        // The grid on the left is exclusive to batch disposal. The moving
        // right-hand shelf also needs a card title above this price row.
        if(prices.Any(a=>a.x<width*.22)&&prices.Any(a=>prices.Any(b=>Math.Abs(a.x-b.x)<height*.014&&
            (b.y-a.y)/height is (>.229 and <.266) or (>.470 and <.516))))return true;
        if(!pair)return false;
        return prices.Any(a=>a.x>width*.43&&cards.Any(b=>(a.x-b.x)/height is (>.145 and <.172) or (>-.088 and <-.058)&&
            (a.y-b.y)/height is >.129 and <.166));
    }
    // Validate all three lines independently. Never turn a similar-looking
    // character into a number, infer a balance from an earlier purchase, or
    // estimate a price from the number of refreshes used.
    internal static RollQuote? ReadRoll(Box[] words,int w,int h){
        return RollLines(words,w,h,out bool needRight) is {} quote&&!needRight?quote:null;
    }
    static RollQuote? RollLines(Box[] words,int w,int h,out bool needRight){
        needRight=false;
        if(w<560||h<340||w/(double)h is <1.30 or >2.60)return null;
        double X(Box b)=>(b.x+b.w*.5)/w;
        double Y(Box b)=>(b.y+b.h*.5)/h;
        var body=words.Where(b=>X(b) is >.28 and <.72&&Y(b) is >.26 and <.61).ToArray();
        var cost=body.Where(b=>Clean(b.text).Contains("刷新商品")).ToArray();
        var pocket=body.Where(b=>Clean(b.text).Contains("剩余")).ToArray();
        var count=body.Where(b=>Clean(b.text).Contains("本商店")).ToArray();
        if(cost.Length!=1||pocket.Length!=1||count.Length!=1)return null;
        var a=cost[0];var b=pocket[0];var c=count[0];
        if(new[]{a,b,c}.Any(row=>Math.Abs(X(row)-.5)>.05||row.h/h is <.009 or >.055||row.w<=0))return null;
        if(Y(a) is <.29 or >.435||Y(b)-Y(a) is <.085 or >.235||
            Y(c)-Y(b) is <.014 or >.062||Y(c) is <.48 or >.60)return null;
        bool Button(string title,double l,double r)=>words.Count(row=>X(row)>l&&X(row)<r&&
            Y(row)-Y(c) is >.034 and <.155&&Clean(row.text).TrimStart('.')==title)==1;
        if(!Button("取消",.08,.44))return null;
        if(!Button("确定",.56,.92)){
            // Only re-check an empty right-hand strip. A conflicting
            // button, unreadable offer or missing amount stays unresolved.
            if(words.Any(row=>X(row) is >.56 and <.92&&Y(row)-Y(c) is >.034 and <.155))return null;
            needRight=true;
        }
        return ParseRoll(a.text+b.text+c.text);
    }
    static RollQuote? ParseRoll(string text){
        var m=Regex.Match(Clean(text),@"\A是否消耗(0|[1-9][0-9]{0,3})源石锭,刷新商品\?\(剩余(0|[1-9][0-9]{0,3})\)本商店还可以刷新([1-9][0-9]?)次\z");
        if(!m.Success)return null;
        return new(int.Parse(m.Groups[1].Value),int.Parse(m.Groups[2].Value),int.Parse(m.Groups[3].Value));
    }
    // A shop in motion can lose its title and active tab while rows remain
    // legible. Only withdraw a loose bag prompt. Never infer the side or price.
    internal static bool PartBackdrop(int width,int height,Box[] words,Item[] items){
        if(Catalog.Topic!="blackflow"||width<560||height<340||width/(double)height is <1.3 or >2.6||
           !items.Any(i=>i.type=="零件"))return false;
        double X(Box b)=>(b.x+b.w*.5)/width;
        double Y(Box b)=>(b.y+b.h*.5)/height;
        bool Card(Box b)=>X(b) is >.30 and <.99&&Y(b) is >.13 and <.84&&b.h/height is >.007 and <.052;
        var cost=words.Where(b=>Card(b)&&Clean(b.text)=="价格").ToArray();
        if(cost.Length==0||words.Any(b=>Clean(b.text) is "已持有藏品" or "已持有" or "选择移动方式" or "丢弃"))return false;
        if(words.Any(b=>Card(b)&&X(b)<.65&&Clean(b.text) is "开始培育" or "机械师的园圃"))return true;
        return items.Where(i=>i.type=="零件").Select(i=>i.id).Distinct().Take(2).Count()==2&&
            (words.Any(b=>X(b)>.80&&Y(b)>.52&&Clean(b.text)=="离开")||
            cost.Any(a=>cost.Any(b=>Math.Abs(X(a)-X(b))>.095||Math.Abs(Y(a)-Y(b))>.12)));
    }
    internal static MechanicSheet? PartTransition(BitmapSource pic,Box[] words,Item[] items)=>
        PartBackdrop(pic.PixelWidth,pic.PixelHeight,words,items)&&
        (Portrait(pic)||GrowthCue(pic.PixelWidth,pic.PixelHeight,words))?Empty(MechanicMode.Uncertain):null;
    // A partially faded portrait alone is unreliable. Require independent
    // shopkeeper, growing slot and price anchors, never a single item label.
    internal static bool GrowthCue(int width,int height,Box[] words){
        if(width<560||height<340)return false;
        bool In(Box b,double left,double right,double top,double bottom)=>
            (b.x+b.w*.5)/width>left&&(b.x+b.w*.5)/width<right&&
            (b.y+b.h*.5)/height>top&&(b.y+b.h*.5)/height<bottom;
        return words.Any(b=>In(b,.015,.235,.46,.81)&&Clean(b.text) is "机械师" or "械师")&&
            words.Any(b=>In(b,.245,.585,.22,.59)&&Clean(b.text)=="开始培育")&&
            words.Any(b=>In(b,.60,.99,.18,.85)&&Clean(b.text)=="价格");
    }
    // When the cursor covers the action text, even a full quote to the right
    // cannot prove what was clicked. Suppress loose background inventory only.
    internal static bool CoveredBatch(Box[] words,int width,int height){
        if(Catalog.Topic!="blackflow"||width<560||height<340||width/(double)height is <1.30 or >2.60)return false;
        double X(Box b)=>(b.x+b.w*.5)/width;
        double Y(Box b)=>(b.y+b.h*.5)/height;
        bool Footer(Box b)=>Y(b) is >.79 and <.92&&b.h/height is >=.010 and <=.052;
        if(words.Any(b=>Clean(b.text) is "已持有" or "已持有藏品" or "丢弃" or "选择移动方式" or "购买" or "确认购买"
               or "确认出售" or "投资系统"||b.text.Contains("是否消耗")||b.text.Contains("刷新商品")))return false;
        var cancel=words.Where(b=>Footer(b)&&X(b) is >.66 and <.79&&Clean(b.text)=="取消").ToArray();
        if(cancel.Length!=1)return false;
        bool Aligned(Box b)=>Footer(b)&&Math.Abs(Y(b)-Y(cancel[0]))<.016;
        if(!words.Any(b=>Aligned(b)&&X(b) is >.52 and <.68&&Clean(b.text).EndsWith("重置",StringComparison.Ordinal))||
           !words.Any(b=>Aligned(b)&&X(b) is >.80 and <.88&&Regex.IsMatch(Clean(b.text),@"\A[1-9][0-9]{0,3}\z")))return false;
        var prices=words.Where(b=>Clean(b.text)=="价格"&&b.h/height is >.008 and <.039&&
            X(b) is >.01 and <.66&&Y(b) is >.10 and <.80).Take(20).ToArray();
        if(!prices.Any(left=>X(left)<.22&&Enumerable.Range(1,3).All(i=>prices.Any(b=>
            Math.Abs(Y(b)-Y(left))<.015&&Math.Abs((b.x-left.x)/height-i*.232)<.021))))return false;
        var parts=Catalog.Items.Where(p=>p.type=="零件").Select(p=>p.name).ToHashSet(StringComparer.Ordinal);
        if(words.Where(b=>X(b)<.67&&Y(b) is >.08 and <.85).Select(b=>Clean(b.text)).Where(parts.Contains)
           .Distinct(StringComparer.Ordinal).Take(4).Count()<4)return false;
        return words.Any(b=>X(b) is >.71 and <.97&&Y(b) is >.10 and <.69&&
            Clean(b.text).StartsWith("装载后能够移动至",StringComparison.Ordinal));
    }
    // A part's tooltip may say "刷新商品" while the actual question is
    // offering to BUY it back. Never use that description as a refresh bill.
    // During a fade the nursery dialog can also overlay readable shelf names.
    internal static MechanicMode? CoveredAction(Box[] words,int width,int height){
        if(Catalog.Topic!="blackflow"||width<560||height<340||width/(double)height is <1.30 or >2.60)return null;
        double X(Box b)=>(b.x+b.w*.5)/width;
        double Y(Box b)=>(b.y+b.h*.5)/height;
        bool At(Box b,double l,double r,double t,double d)=>b.w>0&&b.h/(double)height is >.008 and <.053&&
            X(b)>l&&X(b)<r&&Y(b)>t&&Y(b)<d;
        if(words.Any(b=>Clean(b.text) is "已持有" or "已持有藏品" or "丢弃" or "选择移动方式" or "确认购买"||
           b.text.Contains("本商店")||b.text.Contains("是否消耗")))return null;
        if(words.Any(b=>At(b,.43,.57,.43,.53)&&Clean(b.text)=="确定要出售吗?")&&
           words.Any(b=>At(b,.62,.87,.56,.73)&&Clean(b.text).TrimStart('.','·')=="确定")){
            foreach(var b in words.Where(b=>At(b,.40,.60,.34,.45))){
                var text=Clean(b.text);
                if(!text.StartsWith("出售",StringComparison.Ordinal)||!text.EndsWith("后将切换为徒步跋涉模式",StringComparison.Ordinal))continue;
                if(Catalog.Items.Any(p=>p.type=="零件"&&p.desc.StartsWith("加工品",StringComparison.Ordinal)&&
                    text=="出售"+p.name+"后将切换为徒步跋涉模式"))return MechanicMode.ConfirmEquipped;
            }
        }
        if(words.Any(b=>At(b,.47,.72,.185,.37)&&Clean(b.text)=="开始培育")&&
           words.Any(b=>At(b,.58,.85,.58,.79)&&Clean(b.text)=="确认培育")&&
           words.Any(b=>At(b,.46,.84,.27,.46)&&Clean(b.text).Contains("长成一个随机零件"))&&
           words.Any(b=>At(b,.56,.82,.44,.64)&&Clean(b.text)=="最多"))
            return MechanicMode.Grow;
        if(!words.Any(b=>At(b,.43,.85,.22,.50)&&b.text.Contains("刷新商品")))return null;
        foreach(var q in words.Where(b=>At(b,.43,.80,.49,.66)&&b.text.Contains("的价格出售"))){
            var line=string.Concat(words.Where(b=>X(b) is >.34 and <.88&&Math.Abs(Y(b)-Y(q))<.012)
                .OrderBy(b=>b.x).Select(b=>Clean(b.text)));
            var sale=Regex.Match(line,@"^是否以[^0-9]{0,2}[0-9]{1,4}的价格出售(.{1,18})\?$");
            if(!sale.Success||!Catalog.Items.Any(i=>i.type=="零件"&&i.name==sale.Groups[1].Value))continue;
            if(words.Any(b=>Y(b)-Y(q) is >.03 and <.12&&
               (At(b,.35,.56,.54,.77)&&Clean(b.text)=="算了"||
                At(b,.60,.86,.54,.77)&&Clean(b.text)=="确认出售")))return MechanicMode.ConfirmSell;
        }
        return null;
    }
    internal static async Task<MechanicSheet?> Read(BitmapSource pic,Box[] words){
        if(Catalog.Topic!="blackflow"||words.Length==0)return null;
        try{
            string text=Clean(string.Concat(words.Select(a=>a.text)));
            if((text.Contains("刷新商品")&&text.Contains("的价格出售")||text.Contains("确认培育")||
                text.Contains("后将切换为徒步跋涉模式"))&&
               CoveredAction(words,pic.PixelWidth,pic.PixelHeight) is {} action&&
               (action!=MechanicMode.ConfirmSell||Portrait(pic)))return Empty(action);
            if(text.Contains("刷新商品")||text.Contains("本商店还可以刷新")||
               text.Contains("源石锭")&&text.Contains("刷新商")){
                if(pic.PixelWidth<560||pic.PixelHeight<340)return null;
                return await new Shelf(pic).Prompt(words,pic.PixelWidth,pic.PixelHeight).ConfigureAwait(false);
            }
            if(text.Contains("出售")&&BulkSale(words,pic.PixelWidth,pic.PixelHeight) is {} batch)return Empty(batch);
            if(text.Contains("重置")&&text.Contains("取消")&&text.Contains("价格")&&text.Contains("装载后")&&
               CoveredBatch(words,pic.PixelWidth,pic.PixelHeight))return Empty(MechanicMode.Uncertain);
            bool seed=text.Contains("培育")||text.Contains("园圃")||text.Contains("机械师");
            bool hint=text.Contains("批量出售")||text.Contains("售卖")||text.Contains("已成功售出")||text.Contains("商品已刷新");
            bool dialog=text.Contains("是否")&&text.Contains("购买")||text.Contains("算了")||text.Contains("是否消耗")||text.Contains("是否以")||
                text.Contains("确认购买")||text.Contains("确认出售");
            bool priceList=text.Contains("价格")&&text.Contains("购买");
            if(!(seed||hint||dialog||priceList||text.Contains("价格")&&text.Contains("离开"))||!Portrait(pic))
                return text.Contains("价格")&&MixedParts(words,pic.PixelWidth,pic.PixelHeight)?Empty(MechanicMode.Uncertain):null;
            var names=Catalog.Items.Where(a=>a.type=="零件").Select(a=>a.name).ToHashSet(StringComparer.Ordinal);
            if(dialog){
                if(names.Any(n=>text.Contains(n))||text.Contains("机械师")){
                    if(text.Contains("购买")&&text.Contains("是否消耗"))return Empty(MechanicMode.ConfirmBuy);
                    if(text.Contains("出售")&&text.Contains("是否以"))return Empty(MechanicMode.ConfirmSell);
                }
                // A shop card may still say "开始培育" behind a fading purchase modal.
                if(text.Contains("确认购买")||text.Contains("确认出售"))return Empty(MechanicMode.Uncertain);
                if(text.Contains("库存")&&text.Contains("最多")||words.Any(a=>a.x>pic.PixelWidth*.32&&a.text.Contains("培育")&&!a.text.Contains("开始培育")))return Empty(MechanicMode.Grow);
                return seed||hint?Empty(MechanicMode.Uncertain):null;
            }
            if(text.Contains("批量出售")||text.Contains("售卖")&&text.Contains("出售"))return Empty(MechanicMode.Sell);
            var crop=new Shelf(pic);
            if(!crop.Find()){
                // A clipped shelf may only expose the inactive tab. Do not guess its side.
                if(hint&&text.Contains("售卖")&&text.Contains("价格"))return Empty(MechanicMode.Uncertain);
                return seed&&(text.Contains("离开")||text.Contains("价格")&&MixedParts(words,pic.PixelWidth,pic.PixelHeight))?Empty(MechanicMode.Uncertain):null;
            }
            var side=crop.Side(text);
            // A clipped title may show only the inactive purchase tab. Recover
            // a sale label from the active tab and known parts, never a price.
            if(!seed&&!hint&&!text.Contains("离开"))
                return side==MechanicMode.Sell&&priceList&&names.Count(n=>text.Contains(n))>=2?Empty(side):null;
            if(side!=MechanicMode.Buy)return Empty(side);
            return await crop.Prices(words,names).ConfigureAwait(false);
        }catch(Exception e)when(e is not OutOfMemoryException){
            return null;
        }
    }

    sealed class Shelf {
        readonly int w,h;
        readonly double ratio;
        readonly BitmapSource picture;
        readonly byte[] px;
        double x0,y0,s,sy;
        internal Shelf(BitmapSource source){
            double f=Math.Min(1,Math.Min(1600d/source.PixelWidth,900d/source.PixelHeight));
            BitmapSource scaled=f==1?source:new TransformedBitmap(source,new ScaleTransform(f,f));
            picture=new FormatConvertedBitmap(scaled,PixelFormats.Bgra32,null,0);
            picture.Freeze();w=picture.PixelWidth;h=picture.PixelHeight;
            ratio=w/(double)source.PixelWidth;px=new byte[4*w*h];picture.CopyPixels(px,4*w,0);
        }
        bool Is(int x,int y,int which){
            int k=(y*w+x)*4,b=px[k],g=px[k+1],r=px[k+2];
            return which switch{
                0=>g>124&&r>145&&g-b>88&&r-b>95&&Math.Abs(r-g)<74,
                1=>g-r>30&&g-b>12&&g>52&&b-r>8,
                2=>b-r>40&&g-r>50&&b>102&&Math.Abs(b-g)<28,
                3=>b-r>52&&g-r>65&&b>90&&g>124,
                5=>r>78&&r-g>38&&r-b>25&&Math.Abs(b-g)<31,
                6=>r>76&&g>65&&g-b>51&&r-b>61&&Math.Abs(r-g)<74,
                _=>Math.Min(r,Math.Min(b,g))>172
            };
        }
        // The gold nursery tile contains a continuous band above and below
        // its title. Width and height are measured here, not inferred from DPI.
        internal bool Find()=>FindGold(0);
        bool FindGold(int paint){
            var candidates=new List<(int a,int b,int y)>();
            for(int y=h/9;y<h*.48;y++){
                int start=-1;
                for(int x=w/5;x<(int)(w*.63);x++){
                    if(Is(x,y,paint)){
                        if(start<0)start=x;
                    }else if(start>=0){
                        if(x-start>h*.15&&x-start<h*.36)candidates.Add((start,x,y));
                        start=-1;
                    }
                }
            }
            if(candidates.Count<2)return false;
            var strip=candidates.OrderByDescending(q=>q.b-q.a).First();
            double len=strip.b-strip.a;
            var same=candidates.Where(q=>Math.Abs(q.a-strip.a)<=.032*len&&Math.Abs(q.b-strip.b)<=.032*len&&Math.Abs(q.y-strip.y)<.24*len).ToArray();
            if(same.Length<2)return false;
            int top=same.Min(a=>a.y),bottom=same.Max(a=>a.y);
            if(bottom-top<.11*len||bottom-top>.225*len)return false;
            x0=strip.a;y0=(top+bottom)*.5-len*.094;s=len/117.5;sy=s;
            if(x0+469*s>=w||y0+238*s>=h||y0-39*s<=0||Fill(-1,0,117,22,paint)<=.45)return false;
            if(paint==6)return true;
            sy=Vertical();
            return y0+238*sy<h&&y0-37*sy>0;
        }
        // The ordinary merchant uses the same buttons. Require the nursery
        // title on the gold tile even when the dialog dims the background.
        internal async Task<MechanicSheet?> Prompt(Box[] words,int width,int height){
            if(!FindGold(6)&&!Find())return null;
            async Task<string> ReadStrip(Int32Rect rect,int target){
                if(rect.IsEmpty||rect.Width<20||rect.Height<8||rect.X<0||rect.Y<0||
                    rect.X+rect.Width>w||rect.Y+rect.Height>h)return "";
                var area=new CroppedBitmap(picture,rect);
                double factor=target/(double)rect.Width;
                var zoom=new TransformedBitmap(area,new ScaleTransform(factor,factor));
                zoom.Freeze();
                var boxes=await LocalVision.Read(zoom).ConfigureAwait(false);
                return Clean(string.Concat(boxes.OrderBy(o=>o.y).ThenBy(o=>o.x).Select(o=>o.text)));
            }
            int l=X(-6),t=Y(-10);
            if(l<0||t<0||await ReadStrip(new Int32Rect(l,t,X(124)-l,Y(29)-t),300).ConfigureAwait(false)!="机械师的园圃")return null;
            var pending=Empty(MechanicMode.ConfirmRefresh);
            var first=RollLines(words,width,height,out bool needRight);
            if(first==null)return pending;
            if(needRight){
                if(!words.Any(row=>Clean(row.text).Contains("本商店")&&
                    (row.y+row.h*.5)/height is >.504 and <.597))return pending;
                var right=new Int32Rect((int)(w*.754),(int)(h*.609),(int)(w*.095),(int)(h*.063));
                if(await ReadStrip(right,180).ConfigureAwait(false)!="确定")return pending;
            }
            var line=await ReadStrip(new Int32Rect((int)(w*.298),(int)(h*.313),(int)(w*.404),(int)(h*.285)),640).ConfigureAwait(false);
            return ParseRoll(line)==first?pending with{Roll=first}:pending;
        }
        // Uploaded video may compress one dimension independently. Detect
        // the two axes from the card strip and in-cell currency glyphs.
        double Vertical(){
            var rows=new List<double>();
            for(int i=1;i<8;i++){
                double x=123.25*(i%4),center=107+126.8*(i/4);
                int l=X(x+38),r=X(x+100),t=Y(center*.90-10),b=Y(center*1.10+10);
                if(l<0||r>w||t<0||b>h)continue;
                var trace=new int[b-t];
                for(int j=t;j<b;j++)for(int k=l;k<r;k++)if(Is(k,j,3))trace[j-t]++;
                int start=-1;
                for(int j=0;j<=trace.Length;j++){
                    if(j<trace.Length&&trace[j]>=2*s){
                        if(start<0)start=j;
                    }else if(start>=0){
                        double len=(j-start)/s;
                        double q=(t+(j+start-1)*.5-y0)/center;
                        if(len>=11&&len<=23&&q>=s*.92&&q<=s*1.09)rows.Add(q);
                        start=-1;
                    }
                }
            }
            if(rows.Count<2)return s;
            rows.Sort();
            var estimate=(rows[(rows.Count-1)/2]+rows[rows.Count/2])*.5;
            if(rows.Count(q=>Math.Abs(q-estimate)<.026*s)<Math.Max(2,rows.Count/2+1))return s;
            return Math.Abs(estimate/s-1)<.018?s:estimate;
        }
        int X(double u)=>(int)Math.Round(x0+s*u);
        int Y(double v)=>(int)Math.Round(y0+sy*v);
        double Fill(double a,double b,double c,double d,int match){
            int x=X(a),y=Y(b),r=X(c),t=Y(d);
            if(x<0||y<0||r>w||t>h||x>=r||y>=t)return 0;
            int n=0;
            for(int row=y;row<t;row++)for(int col=x;col<r;col++)if(Is(col,row,match))n++;
            return n/(double)((r-x)*(t-y));
        }
        // On dismissal, both labels on a confirmation can fade before its
        // green bar vanishes. Search the otherwise empty bottom-right cell
        // for a wide green strip with a rising and a falling edge.
        bool ConfirmFading(){
            var area=Area(380,169,435,240);
            if(area.IsEmpty||area.Width<12||area.Height<32)return true;
            var green=new double[area.Height];
            for(int j=0;j<area.Height;j++){
                int sum=0;
                for(int i=area.X;i<area.X+area.Width;i++){
                    int k=((j+area.Y)*w+i)*4;
                    sum+=px[k+1]-px[k+2];
                }
                green[j]=sum/(double)area.Width;
            }
            int slope=(int)Math.Round(7*sy),span=(int)Math.Round(20*sy);
            for(int j=slope;j+slope+span<green.Length;j++){
                double a=green[j],b=green[j+span];
                if(a>1.5&&b>1.5&&a-green[j-slope]>4&&b-green[j+slope+span]>4)return true;
            }
            return false;
        }
        // After the last refresh the price disappears. Only use the button
        // silhouette together with a refresh receipt; it never implies a fee.
        bool SpentRefresh(){
            double Gray(int top,int bottom){
                var a=Area(-84,top,-22,bottom);
                if(a.IsEmpty)return double.NaN;
                long sum=0;
                for(int y=a.Y;y<a.Y+a.Height;y++)for(int x=a.X;x<a.X+a.Width;x++){
                    int j=(y*w+x)*4;
                    sum+=px[j+1];
                }
                return (double)sum/(a.Width*a.Height);
            }
            double middle=Gray(5,17),above=Gray(-9,-3),below=Gray(25,31);
            return middle>above+16&&middle>below+16;
        }
        internal MechanicMode Side(string text){
            bool sell=Fill(339,-32,388,-13,2)>.21;
            double green=Fill(407,-32,478,-13,1);
            bool buy=green>.48&&Fill(408,-34,479,-11,4)>.044;
            bool refresh=Fill(-70,-20,-31,2,3)>.036;
            bool fresh=text.Contains("商品已刷新"),sold=text.Contains("零件已成功售出");
            // The previous receipt can hide both tabs even after the player
            // switches sides. Never take the toast as proof of the current side.
            // A disabled refresh price is red, not an available reroll.
            bool blocked=(sold||fresh)&&Fill(-72,-20,-43,0,5)>.17&&Fill(-43,-20,-22,0,5)>.17&&
                Fill(-82,0,-35,22,5)<.06&&Fill(2,-1,112,21,0)>.68;
            bool spent=fresh&&!refresh&&!blocked&&SpentRefresh();
            // Both tabs can be obscured by the previous sale. A third row
            // of resale prices belongs to inventory, not the six-slot shop.
            bool stock=sold&&text.Contains("价格")&&
                (Fill(226,-31,308,-12,2)>.08||Fill(48,340,105,366,3)>.06&&Fill(172,340,229,366,3)>.06);
            if(green>.28&&!buy||(sell||stock)&&(buy||refresh||blocked||spent))return MechanicMode.Uncertain;
            if(stock)return MechanicMode.Sell;
            if(sell)return MechanicMode.Sell;
            if(ConfirmFading())return MechanicMode.Uncertain;
            if(buy||blocked||spent||refresh&&(!text.Contains("售卖")||fresh||sold&&Fee()!=null))return MechanicMode.Buy;
            return MechanicMode.Uncertain;
        }
        Int32Rect Area(double a,double b,double c,double d){
            int l=X(a),t=Y(b),r=X(c),v=Y(d);
            return l<0||t<0||r>w||v>h||l>=r||t>=v?Int32Rect.Empty:new Int32Rect(l,t,r-l,v-t);
        }
        // Do not recover prices on disabled, purchased, clipped or obscured cards.
        Int32Rect Cost(double u,double v){
            var icon=Area(u+32,v+95,u+102,v+119);
            if(icon.IsEmpty)return icon;
            // A few disconnected mint pixels can drift from the animated
            // artwork. A second substantial mark could be a plus: abstain.
            var columns=new int[icon.Width];
            for(int y=icon.Y;y<icon.Y+icon.Height;y++)
            for(int i=0;i<columns.Length;i++)if(Is(icon.X+i,y,3))columns[i]++;
            int peak=Array.IndexOf(columns,columns.Max()),startCol=peak,endCol=peak;
            while(startCol>0&&columns[startCol-1]>0)startCol--;
            while(endCol+1<columns.Length&&columns[endCol+1]>0)endCol++;
            if(columns.Take(startCol).Sum()+columns.Skip(endCol+1).Sum()>12*s*sy)return Int32Rect.Empty;
            int l=w,t=h,r=-1,b=-1,ink=0;
            for(int y=icon.Y;y<icon.Y+icon.Height;y++)
            for(int x=icon.X+startCol;x<=icon.X+endCol;x++)if(Is(x,y,3)){
                ink++;l=Math.Min(x,l);t=Math.Min(y,t);r=Math.Max(x,r);b=Math.Max(y,b);
            }
            double dx=(r+1-l)/s,dy=(b+1-t)/sy;
            if(dx is <15 or >22.8||dy is <14 or >22||ink/(s*sy) is <130 or >280||Math.Abs((b+t)*.5-Y(v+107))>4*s)return Int32Rect.Empty;
            int start=r+1,end=X(u+118),y1=t-(int)Math.Ceiling(s*2.5),y2=b+(int)Math.Ceiling(s*3);
            if(end>w||end<=start||y1<0||y2>h||end-start>67*s||end-start<11*s)return Int32Rect.Empty;
            if(end-start>47*s){
                // The old number has a dim strike. Do not let a bright
                // crossed-out or partly obscured price absorb a digit.
                int strike=0;
                for(int y=t+(b-t)/3;y<=b-(b-t)/4;y++){
                    int length=0;
                    for(int x=start;x<X(u+92);x++){
                        int k=4*(y*w+x);
                        if(Math.Min(px[k],Math.Min(px[k+1],px[k+2]))>=67)length++;else length=0;
                        strike=Math.Max(strike,length);
                    }
                }
                if(strike<7*s)return Int32Rect.Empty;
            }
            return new Int32Rect(start,y1,end-start,y2-y1);
        }
        // The label is a debit next to the refresh button. Only the enabled
        // button and its own currency glyph qualify, never a sold/red shelf.
        int? Fee(){
            if(Fill(-82,1,-49,23,0)<.09)return null;
            var box=Area(-72,-20,-43,.5);
            if(box.IsEmpty)return null;
            int l=w,t=h,r=-1,b=-1,n=0;
            for(int y=box.Y;y<box.Y+box.Height;y++)
            for(int x=box.X;x<box.X+box.Width;x++)if(Is(x,y,3)){
                n++;l=Math.Min(x,l);t=Math.Min(y,t);r=Math.Max(x,r);b=Math.Max(y,b);
            }
            if((r-l+1)/s is <9 or >17||(b-t+1)/s is <8 or >17||n/(s*s) is <48 or >160)return null;
            int x0=r+1,x1=X(-23),y0=Y(-14),y1=Y(-.4);
            if(x0<0||x1>w||y0<0||y1>h||x1-x0<16*s||y1-y0<7)return null;
            // Isolate the printed cost from the dash using blank columns.
            var marks=new List<(int start,int end,int top,int last)>();
            int a=-1,first=h,last=0;
            for(int x=x0;x<=x1;x++){
                bool hit=false;
                if(x<x1)for(int y=y0;y<y1;y++){
                    int k=4*(y*w+x);
                    if(Math.Min(px[k],Math.Min(px[k+1],px[k+2]))<112)continue;
                    first=Math.Min(first,y);last=Math.Max(last,y);hit=true;
                }
                if(hit){if(a<0)a=x;continue;}
                if(a>=0){marks.Add((a,x,first,last));a=-1;first=h;last=0;}
            }
            var nums=marks.Where(m=>m.last-m.top+1>=s*5).ToArray();
            if(nums.Length is <1 or >2||nums.Any(m=>m.end-m.start>s*8||m.last-m.top+1>s*12))return null;
            if(marks.Any(m=>m.start>=nums[0].start&&m.last-m.top+1<s*5))return null;
            if(Math.Abs(nums[^1].end-X(-36))>s*4)return null;
            int left=nums[0].start,right=nums[^1].end;
            int high=nums.Min(m=>m.top),low=nums.Max(m=>m.last)+1;
            if((low-high)<6||right-left<3)return null;
            left=Math.Max(x0,left-1);right=Math.Min(x1,right+1);high=Math.Max(y0,high-1);low=Math.Min(y1,low+1);
            // Normalize a narrow debit only. Use the same digit bank and
            // reject mismatches across two brightness settings. No lookup
            // table of expected prices and no use of the balance strip.
            const int width=128,height=44;
            int? At(int delta){
                var raster=new byte[4*width*height];
                double scale=Math.Min(96d/(right-left),28d/(low-high));
                for(int row=0;row<(low-high)*scale;row++)
                for(int col=0;col<(right-left)*scale;col++){
                    double x=Math.Clamp((col+.5)/scale+left-.5,left,right-1);
                    double y=Math.Clamp((row+.5)/scale+high-.5,high,low-1);
                    int xx=(int)x,yy=(int)y;double dx=x-xx,dy=y-yy;
                    int Ink(int cx,int cy){
                        int pos=(cy*w+cx)*4;
                        return Math.Min(px[pos],Math.Min(px[pos+1],px[pos+2]));
                    }
                    int x2=Math.Min(xx+1,right-1),y2=Math.Min(yy+1,low-1);
                    double v=(1-dy)*((1-dx)*Ink(xx,yy)+dx*Ink(x2,yy))+dy*((1-dx)*Ink(xx,y2)+dx*Ink(x2,y2));
                    int offset=4*((row+8)*width+col+10);
                    raster[offset]=raster[offset+1]=raster[offset+2]=(byte)Math.Clamp((int)Math.Round((v-delta)*4+161),0,255);
                    raster[offset+3]=255;
                }
                var digit=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,raster,4*width);
                digit.Freeze();
                return TillDigits.Read(digit,new Int32Rect(0,0,width,height),2);
            }
            var values=new[]{65,75,85,95,105,115,125,135,145,155}.Select(At).OfType<int>().Where(k=>k>0).ToArray();
            if(values.Length<2||values.Distinct().Count()!=1||values[0].ToString().Length!=nums.Length)return null;
            return values[0];
        }
        int? Price(Int32Rect region){
            int? normal=TillDigits.Read(picture,region,2);
            if(normal.HasValue)return normal;
            // A blurred bevel can deform the digit. Confirm the whole
            // printed amount at multiple contrast levels or withhold it.
            int width=region.Width,height=region.Height;
            var buf=new byte[4*width*height];
            picture.CopyPixels(region,buf,width*4,0);
            int? Decode(int cut){
                var bytes=new byte[buf.Length];
                for(int a=0;a<buf.Length;a+=4){
                    int ink=Math.Min(buf[a],Math.Min(buf[a+1],buf[a+2]));
                    bytes[a]=bytes[a+1]=bytes[a+2]=(byte)Math.Clamp((ink-cut)*3+161,0,255);
                    bytes[a+3]=255;
                }
                var mono=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,bytes,4*width);
                mono.Freeze();
                return TillDigits.Read(mono,new Int32Rect(0,0,width,height),2);
            }
            var readings=new[]{128,140,152,164,176,188,200}.Select(Decode).OfType<int>().ToArray();
            return readings.Length>=3&&readings.Distinct().Count()==1?readings[0]:null;
        }
        async Task<string[]> Titles(Box[] boxes,HashSet<string> names,Int32Rect[] prices){
            var result=Enumerable.Repeat("",8).ToArray();
            var bands=new List<int>();
            for(int i=1;i<8;i++){
                if(prices[i].IsEmpty)continue;
                double u=123.25*(i%4),v=126.8*(i/4);
                var name=Clean(string.Concat(boxes.Where(b=>Math.Abs((b.y+b.h*.5)*ratio-Y(v+12))<=9*s&&
                    b.x*ratio>=X(u-2)&&(b.x+b.w)*ratio<=X(u+119)).OrderBy(b=>b.x).Select(b=>b.text)));
                if(names.Contains(name))result[i]=name;
                else bands.Add(i);
            }
            if(bands.Count==0)return result;
            // One local OCR pass, only over enabled titles. Every reading must
            // stay in one row and one variant; only an exact part name counts.
            int stride=(int)Math.Ceiling(117*s)+38,step=(int)Math.Ceiling(21*sy)+30,pitch=stride*4;
            var mono=Enumerable.Repeat((byte)255,pitch*step*bands.Count).ToArray();
            for(int n=0;n<bands.Count;n++){
                int i=bands[n];
                double u=123.25*(i%4),v=126.8*(i/4);
                var area=Area(u+2,v+2,u+116,v+22);
                if(area.IsEmpty)continue;
                for(int row=0;row<area.Height;row++)for(int col=0;col<area.Width;col++){
                    int a=4*((row+area.Y)*w+area.X+col);
                    int val=Math.Min(px[a],Math.Min(px[a+1],px[a+2]));
                    int index=(n*step+row+12)*pitch+col+14;
                    mono[index]=(byte)(255-val);
                    mono[index+stride]=(byte)Math.Clamp(370-2*val,0,255);
                    mono[index+2*stride]=(byte)(val>=123?0:255);
                    mono[index+3*stride]=(byte)Math.Clamp(275-2*val,0,255);
                }
            }
            var slab=BitmapSource.Create(pitch,step*bands.Count,96,96,PixelFormats.Gray8,null,mono,pitch);
            slab.Freeze();
            try{
                var found=await LocalVision.Read(slab).ConfigureAwait(false);
                for(int n=0;n<bands.Count;n++){
                    var matches=Enumerable.Range(0,4).Select(j=>Clean(string.Concat(found.Where(z=>
                        z.y>=step*n&&z.y+z.h<=step*(n+1)&&z.x>=stride*j&&z.x+z.w<=stride*(j+1)
                    ).OrderBy(z=>z.x).Select(z=>z.text)))).Where(names.Contains).Distinct().ToArray();
                    if(matches.Length==1)result[bands[n]]=matches[0];
                }
            }catch(Exception e)when(e is not OutOfMemoryException){}
            return result;
        }

        internal async Task<MechanicSheet> Prices(Box[] boxes,HashSet<string> names){
            var items=new List<PartOffer>();
            var areas=new Int32Rect[8];
            for(int i=1;i<8;i++)areas[i]=Cost(123.25*(i%4),126.8*(i/4));
            var parts=await Titles(boxes,names,areas).ConfigureAwait(false);
            for(int i=1;i<8;i++){
                if(parts[i]==""||areas[i].IsEmpty||ForestMarketHints.NotSold(parts[i]))continue;
                int? cost=Price(areas[i]);
                if(cost is >0 and <100)items.Add(new(i,parts[i],cost));
            }
            return new(MechanicMode.Buy,items.ToArray(),Fee());
        }
    }
}
