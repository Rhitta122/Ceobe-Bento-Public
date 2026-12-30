using System.Text.RegularExpressions;
using Bento.Kitchen;
using Bento.Strategy;
namespace Tide;

internal sealed record Slot(Item Item,int? Price,bool Sold=false);
internal sealed record Stall(Slot[] Rows,int? Money,bool Detail=false,bool Short=false){
    // Red-labelled prices are visible, but cannot be offered by the
    // current shop. Keep them outside the basket and recommendation list.
    internal Slot[] RedLabels {get;init;}=Array.Empty<Slot>();
    // A covered tab is a distinct state, not a purchase, sale or refresh.
    // Keep all its possible prices out of Rows.
    internal bool TabObscured {get;init;}
    internal bool Framed {get;init;}
    internal Slot[] PendingLabels {get;init;}=Array.Empty<Slot>();
    // The exit control can cover one price while the buy tab remains clear.
    // Keep its name. This evidence is never a quote, sale or editable offer.
    internal Slot[] MaskedOffers {get;init;}=Array.Empty<Slot>();
    internal int BottomMasked {get;init;}
    internal bool RaisedShelf {get;init;}
    internal bool Trading {get;init;}
    // Set only for the unpriced, still-open native shop, never for a
    // rejected price, a sold-only page, or a generic trading veto.
    internal bool AwaitingPrices {get;init;}
    internal bool CheckLabels=>RedLabels.Length!=0||MaskedOffers.Length!=0;
    internal bool OnlyForCheck=>TabObscured||CheckLabels&&Rows.All(row=>row.Sold);
    internal int ShownCount=>Rows.Length+RedLabels.Length+PendingLabels.Length+MaskedOffers.Length;
    internal bool ButtonUnknown {get;init;}
    internal MechanicSheet? Mechanic {get;init;}
    internal string? SellNotice {get;init;}
    internal string? Confirmation {get;init;}
    internal string Summary=>SellNotice??Confirmation??(Framed?$"行商 · 内嵌画面 · 已见 {ShownCount} 件仅核价":null)??(TabObscured?$"行商 · 页签待核 · 已见 {ShownCount} 件仅核价":null)??(MaskedOffers.Length>0?$"行商 · 已见 {ShownCount} 件 · {MaskedOffers.Length} 件价格被挡":null)??(RedLabels.Length>0?$"行商 · 已见 {ShownCount} 件 · 红标 {RedLabels.Length} 件仅核价":null)??(Mechanic is {} m?"黄商店 · "+m.Caption:"行商 · "+Rows.Length+" 件藏品可核对");
    internal string Key=>SellNotice!=null?"listing/"+SellNotice:Mechanic is {} m?m.Key+"/"+Money:Money+"/"+Detail+"/"+Short+"/"+ButtonUnknown+"|"+string.Join("|",Rows.Select(r=>r.Item.id+":"+r.Price+":"+r.Sold))+
        (Framed?"|framed":"")+(TabObscured?"|pending:"+string.Join("|",PendingLabels.Select(r=>r.Item.id+":"+r.Price)):"")+
        (MaskedOffers.Length==0?"":"|masked:"+string.Join("|",MaskedOffers.Select(r=>r.Item.id)))+
        (BottomMasked>0?"|bottom:"+BottomMasked:"")+(Trading?"|trading":"")+
        (RedLabels.Length==0?"":"|red:"+string.Join("|",RedLabels.Select(r=>r.Item.id+":"+r.Price)));
}
// The currency triangle belongs to the card directly above it. A nearby number
// alone may be an investment balance, a discount, an item count or a sale quote.
internal static class StallReader {
    // Run only on unassigned inventory names after the real map, store,
    // roster drawer and detail readers. A dissolving shop is neither a
    // receipt nor an offer. Never recover the value of a clipped label here.
    internal static Stall? TradeFade(int width,int height,Box[] words,Item[] loose,out bool leaving){
        leaving=false;
        if(Catalog.Topic!="blackflow"||loose.Length==0||width<560||height<340||
            Math.Abs(width/(double)height-16d/9)>.025||words.Any(b=>
                b.text.Contains("已持有")||b.text.Contains("请选择一件")||b.text.Contains("战利品")||
                b.text.Contains("开始行动")||b.text.Contains("选择移动方式")))return null;
        double X(Box b)=>(b.x+b.w*.5)/width;
        double Y(Box b)=>(b.y+b.h*.5)/height;
        bool In(Box b,double x,double y,double dx,double dy)=>b.w>0&&b.h/height is >.009 and <.083&&
            Math.Abs(X(b)-x)<dx&&Math.Abs(Y(b)-y)<dy;
        static string Key(string s)=>s.Replace(" ","").Replace('．','-').Replace('·','-')
            .Replace("-Y","-γ").Replace("-y","-γ");
        bool Named(Box b)=>loose.Any(i=>Key(i.name)==Key(b.text));
        Stall Pause(string s)=>new(Array.Empty<Slot>(),null){SellNotice="行商 · "+s};
        if(!words.Any(b=>In(b,.133,.593,.06,.025)&&b.text.EndsWith("商人坎诺特",StringComparison.Ordinal))){
            // Two different shelf cards can still be visible through the map.
            if(loose.Length>=2&&words.Any(b=>In(b,.89,.805,.065,.048)&&b.text=="确认离开")&&
               words.Where(b=>In(b,.54,.455,.245,.036)&&Named(b)).Select(b=>Key(b.text)).Distinct().Count()>=2&&
               words.Where(b=>In(b,.56,.55,.34,.30)&&Catalog.Types.Contains(b.text)).Select(b=>b.text).Distinct().Count()>=2){
                // This is a return to the map, not a pending payment.
                // Keep map header confirmation separate from the old cards.
                leaving=true;
                return Pause("正在离开，等地图清晰后再读");
            }
            return null;
        }
        bool outgoing=words.Any(b=>In(b,.85,.132,.093,.035)&&b.text.Contains("零件已成功售出"));
        bool recruiting=words.Any(b=>In(b,.87,.952,.065,.023)&&b.text.Contains("确认招募"));
        var row=words.Where(b=>In(b,.58,.588,.145,.024)).OrderBy(X).ToArray();
        var ask=row.Length>0&&row.Max(Y)-row.Min(Y)<.02?Key(string.Concat(row.Select(b=>b.text))):"";
        var keys=words.Where(b=>In(b,.716,.65,.044,.025)).Select(b=>b.text.Trim('，','、','。')).ToArray();
        bool buy=keys.Length==1&&keys[0] is "确认购买" or "认购买" or "确认购" or "确、购买" or "确认，买";
        bool sell=keys.Length==1&&keys[0] is "确认出售" or "确、出售";
        bool cancel=words.Any(b=>In(b,.49,.65,.038,.022)&&b.text=="算了");
        if(recruiting){
            bool oldCard=words.Any(b=>In(b,.51,.22,.065,.04)&&Named(b));
            if(oldCard&&words.Any(b=>In(b,.75,.952,.043,.023)&&b.text.Contains("放弃"))&&
               (outgoing||buy&&Regex.IsMatch(ask,@"否消耗.{0,2}[0-9]{1,3}购买.{2,8}招募券[？?]$")))
                return Pause("切到招募中，请等券面稳定");
            return null;
        }
        var titles=words.Where(b=>In(b,.44,.295,.093,.032)&&Named(b)).ToArray();
        string title=titles.Length==1?Key(titles[0].text):"";
        bool SameName(string s)=>title.Length>1&&s==title;
        if(sell){
            var sale=Regex.Match(ask,@"否以[^0-9]{0,2}([0-9]{1,3})?的价格出售(.{2,14})[？?]$");
            if(sale.Success&&sale.Groups[1].Success&&(keys[0]=="确认出售"||cancel)&&
               (SameName(sale.Groups[2].Value)||outgoing&&keys[0]=="确认出售"&&titles.Length==0))
                return Pause("出售窗口未退出，暂不核价");
            if(outgoing&&cancel&&keys[0]=="确认出售"&&titles.Length==0&&
               Regex.IsMatch(ask,@"否以的出售.{2,14}[？?]$"))return Pause("货架切换中，暂不核价");
            return null;
        }
        if(title.Length==0||(!buy&&!(keys.Length==1&&keys[0]=="确认")))return null;
        var purchase=Regex.Match(ask,@"否消耗[^0-9]{0,2}[0-9]{1,3}购(买?)([^？?]{2,14})([？?]?)$");
        if(!purchase.Success)return null;
        string name=purchase.Groups[2].Value;
        bool full=purchase.Groups[1].Length==1;
        bool end=purchase.Groups[3].Length==1;
        if(full&&end&&SameName(name)||
           title.Length>=4&&name.Length==title.Length-1&&
           (full&&!end&&cancel&&buy&&title.StartsWith(name,StringComparison.Ordinal)||
            !full&&end&&keys[0]=="确认购买"&&title.EndsWith(name,StringComparison.Ordinal)))
            return Pause("购买确认中，尚未判定成交");
        return null;
    }

    // Only after real panels, catalogued goods and the yellow merchant
    // failed. Loose names seen *through* dialogs are never owned evidence.
    internal static Stall? Obstructed(int width,int height,Box[] words){
        if(Catalog.Topic!="blackflow"||width<560||height<340||width/(double)height is <1.3 or >2.6||
            words.Length<2||words.Any(b=>b.text.Contains("已持有")||b.text.Contains("请选择一件")||
                b.text.Contains("选择移动方式")||b.text.Contains("开始行动")||b.text.Contains("战利品")))
            return null;
        double X(Box b)=>(b.x+b.w*.5)/width;
        double Y(Box b)=>(b.y+b.h*.5)/height;
        bool Inside(Box b,double x1,double x2,double y1,double y2)=>b.w>0&&b.h/height is >.008 and <.10&&
            X(b)>x1&&X(b)<x2&&Y(b)>y1&&Y(b)<y2;
        bool At(string s,double x1,double x2,double y1,double y2)=>
            words.Any(b=>b.text.Contains(s)&&Inside(b,x1,x2,y1,y2));
        bool merchant=At("坎诺特",.018,.238,.49,.726);
        // The pointer can obscure most of the right button. On a native
        // confirmation the merchant, question and at least one control
        // must still agree. This is only a veto on loose inventory names.
        bool saleButton=words.Any(b=>b.text.Contains("确认出售"));
        bool hireButton=words.Any(b=>b.text.Contains("确认招募"));
        if(merchant&&Math.Abs(width/(double)height-16d/9)<.025){
            static string Canonical(string s)=>s.Replace('·','-').Replace('．','-').Replace(" ","");
            var question=words.Where(b=>Inside(b,.445,.703,.565,.607)).OrderBy(X).ToArray();
            string line=Canonical(string.Concat(question.Select(b=>b.text)));
            var controls=words.Where(b=>Inside(b,.431,.79,.623,.678)).ToArray();
            bool cancel=controls.Any(b=>b.text=="算了"&&X(b)<.54);
            bool buy=controls.Any(b=>b.text=="确认购买"&&X(b)>.63);
            bool sell=controls.Any(b=>b.text=="确认出售"&&X(b)>.63);
            bool sameRow=question.Length>0&&question.Max(Y)-question.Min(Y)<.020;
            if(sameRow&&cancel&&sell&&!hireButton&&!buy&&
                Regex.IsMatch(line,@"[0-9]{1,3}的价.{1,18}[？?][、…一]{0,3}$")&&
                controls.Any(b=>b.text=="算了"&&controls.Any(c=>c.text=="确认出售"&&
                    X(c)-X(b) is >.19 and <.26&&Math.Abs(Y(c)-Y(b))<.016)))
                return Stop("出售确认，尚未判定成交");
            if(!saleButton&&!hireButton&&sameRow&&cancel&&!buy&&
               controls.Any(b=>X(b)>.63&&(b.text is "出售" or "确认出" or "认出售")&&
                   controls.Any(c=>c.text=="算了"&&X(b)-X(c) is >.19 and <.26&&Math.Abs(Y(c)-Y(b))<.016))&&
               Regex.IsMatch(line,@"是否以[0-9]{1,3}的价格出售.{2,14}[？?]$")){
                var soldName=line[(line.IndexOf("的价格出售",StringComparison.Ordinal)+5)..^1];
                if(words.Any(b=>Inside(b,.34,.563,.26,.336)&&Canonical(b.text)==soldName)&&
                   Catalog.Items.Any(a=>Canonical(a.name)==soldName))
                    return Stop("出售确认，尚未判定成交");
            }
            if(!saleButton&&!controls.Any(b=>b.text.Contains("出售")||b.text=="确认出")&&sameRow&&(cancel||buy)&&(line.EndsWith('？')||line.EndsWith('?'))){
                var ask=Regex.Match(line,@"否消耗[^0-9]{0,2}[0-9]{1,3}购买(.{2,14})[？?]$");
                if(ask.Success){
                    var name=ask.Groups[1].Value;
                    bool known=Catalog.Items.Any(a=>Canonical(a.name)==name);
                    // Class vouchers are not catalogued relics. The matching
                    // title, priced question and cancel key still identify
                    // an open purchase dialog, even with the pointer on Buy.
                    bool voucher=cancel&&Regex.IsMatch(name,@"^(先锋|近卫|重装|狙击|术师|医疗|辅助|特种)招募券$");
                    bool title=(known||voucher)&&words.Any(b=>Inside(b,.34,.563,.26,.336)&&
                        Canonical(b.text).Replace("苔蘚","苔藓")==name);
                    // The next page's controls may arrive before the goods
                    // have faded. One recruit button alone is not enough.
                    if(title&&voucher&&hireButton&&At("确认招募",.78,.97,.92,.99)&&At("放弃",.696,.803,.92,.99))
                        return Stop("切到招募中，请等券面稳定");
                    if(title&&!hireButton)
                        return Stop(At("源石锭数量不足",.605,.808,.62,.682)
                            ?"源石锭数量不足，未判定成交":"购买确认中，尚未判定成交");
                    // An outgoing modal can overlap the next voucher. Do
                    // not identify either as an actual purchase or hire.
                    if(known&&buy&&cancel&&hireButton&&At("确认招募",.77,.966,.889,.991))
                        return Stop("交易与招募切换中，请等画面稳定");
                }
            }
        }
        if(saleButton||hireButton)return null;
        bool invest=At("投资系统",.265,.56,.132,.46);
        bool options=At("试探性碰",.02,.26,.69,.896);
        bool refresh=At("刷新商品",.33,.69,.21,.5);
        // An opening animation may double the title and the question
        // before either merchant caption or Yes/No button is readable.
        // Require a catalogued name twice, the purchase verb between,
        // and distinct background cards. This still cannot settle a trade.
        if(!merchant&&!invest&&!options&&!refresh){
            if(!At("是否消耗",.30,.64,.45,.711))return null;
            var cardsBehind=words.Where(b=>b.text=="价格"&&Inside(b,.30,.97,.188,.844)).ToArray();
            if(!cardsBehind.Any(b=>cardsBehind.Any(c=>Math.Abs(X(b)-X(c))>.086||Math.Abs(Y(b)-Y(c))>.09)))return null;
            foreach(var ask in words.Where(b=>b.text.Contains("是否消耗")&&Inside(b,.30,.64,.45,.711))){
                var tail=words.Where(b=>Inside(b,X(ask),.91,.45,.711)&&Math.Abs(Y(ask)-Y(b))<.018)
                    .OrderBy(X).ToArray();
                foreach(var part in tail.Where(b=>b.text.StartsWith("购",StringComparison.Ordinal))){
                    foreach(var hit in tail.Where(b=>X(b)>X(part)&&X(b)-X(part)<.197)){
                        var name=hit.text.TrimEnd('？','?','、','。','，');
                        if(name.Length<3||name.Length>13||
                            !words.Any(z=>z.text==name&&Inside(z,.28,.808,.135,.427)&&Y(ask)-Y(z)>.134)||
                            !Catalog.Items.Any(item=>item.name==name))continue;
                        return Stop("购买确认中，尚未判定成交");
                    }
                }
            }
            return null;
        }
        Stall Stop(string message)=>new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · "+message};
        if(refresh&&At("本商店",.31,.70,.434,.684)&&
           (At("取消",.16,.412,.57,.799)||At("确定",.59,.92,.57,.799)))
            return Stop("刷新确认中，暂不报商品");
        if(invest&&(At("投资入口",.277,.57,.321,.601)||
           ((At("余额提取",.40,.838,.201,.539)||At("提取余额",.40,.838,.201,.539))&&
             (At("确认提取",.58,.90,.558,.819)||At("是否取走",.317,.78,.467,.773)))))
            return Stop("投资窗口，储备余额不算现钱");
        if(merchant&&At("确认购买",.568,.913,.535,.827)&&
            (At("是否消耗",.299,.817,.411,.71)||At("算了",.243,.618,.535,.827)))
            return Stop("购买确认中，尚未判定成交");
        // Tall clients sometimes hide the right button under the cursor.
        // Only veto after a real seller, cancel control, purchase question and
        // cost verb agree. A number or an isolated item name is insufficient.
        bool tall=Math.Abs(width/(double)height-1.6)<=.035;
        if(tall&&merchant){
            foreach(var cancel in words.Where(b=>b.text.EndsWith("算了",StringComparison.Ordinal)&&Inside(b,.33,.58,.51,.79))){
                var question=words.Where(z=>Inside(z,.38,.86,.4,.71)&&Y(cancel)-Y(z) is >.025 and <.122).ToArray();
                if(question.Any(cost=>cost.text.Contains("消耗")&&question.Any(item=>
                    item.text.Contains("购买")&&X(item)-X(cost) is >.025 and <.31&&Math.Abs(Y(item)-Y(cost))<.019)))
                    return Stop("购买确认中，尚未判定成交");
            }
        }
        // During a transition into bulk sale the investment tile and the
        // price grid can survive after all toolbar buttons have faded.
        if(tall&&invest&&!merchant&&!options&&!refresh){
            var positions=words.Where(b=>b.text=="价格"&&Inside(b,.32,.974,.20,.91)).ToArray();
            if(positions.Length>=4&&positions.Max(X)-positions.Min(X)>.085&&positions.Max(Y)-positions.Min(Y)>.14){
                int parts=words.Where(z=>Inside(z,.24,.96,.105,.82)).Select(z=>z.text)
                    .Where(t=>t.Length>=2).Distinct(StringComparer.Ordinal)
                    .Count(t=>Catalog.Items.Any(a=>a.type=="零件"&&a.name==t));
                if(parts>=2)return Stop("货架切换中，暂不报价");
            }
        }
        bool cards=words.Any(b=>Inside(b,.285,.989,.129,.913)&&b.text is "价格" or "售罄");
        bool corner=At("售卖",.55,.956,.052,.364)||At("离开",.725,.997,.561,.93);
        if((merchant&&(options||invest||cards))||
           (options&&(invest||cards||corner))||(invest&&cards&&corner))
            return Stop("货架信息不全，请等画面稳定");
        return null;
    }
    // The small 批量出售 button is present on the listing *before* the
    // batch-selection dialog. Merchant art and tab colours may be occluded.
    // This can only veto suggestions. It can never settle a trade.
    internal static Stall? Listing(BitmapSource image,Box[] raw){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(Catalog.Topic!="blackflow"||w<560||h<340||w/(double)h is <1.30 or >2.60||
           !raw.Any(z=>z.text.Contains("出售")))return null;
        double X(Box b)=>(b.x+.5*b.w)/w;
        double Y(Box b)=>(b.y+.5*b.h)/h;
        // Confirmation dialogs can cover the merchant. The amount here
        // is only a quoted recovery, and the right word can be cursor-clipped.
        if(raw.Any(b=>b.text.Contains("确认购买")||b.text.Contains("是否消耗")||
            b.text.Contains("刷新商品")||b.text.Contains("已持有藏品")||
            b.text.Contains("选择移动方式")||b.text.Contains("开始行动")))return null;
        if(raw.Any(b=>b.text.Contains("的价格出售")&&X(b) is >.46 and <.84&&Y(b) is >.46 and <.68&&
            b.h/h is >.012 and <.046&&b.w/w is >.07 and <.43&&
            raw.Any(c=>c.text.EndsWith("算了",StringComparison.Ordinal)&&X(c) is >.31 and <.55&&
                Y(c)-Y(b) is >.032 and <.119&&raw.Any(v=>v.text is "确认" or "确认出售"&&
                X(v) is >.62 and <.86&&X(v)-X(c)>.12&&Math.Abs(Y(v)-Y(c))<.022))))
            return new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · 出售确认，尚未判定成交"};
        // A missing footer word forbids calling this a complete batch
        // selection. With a full parts grid, a second independent control
        // can still veto loose OCR hits under the cursor or a toast.
        if(raw.Any(b=>Y(b) is >.76 and <.925&&X(b)>.61&&
                (b.text=="取消"||b.text.EndsWith("确认出售",StringComparison.Ordinal)))){
            var grid=raw.Where(b=>X(b) is >.01 and <.67&&Y(b) is >.08 and <.82).ToArray();
            if(grid.Count(b=>b.text=="价格")>=3){
                bool toast=raw.Any(b=>Y(b) is >.76 and <.925&&X(b) is >.78 and <.97&&
                    b.text.EndsWith("确认出售",StringComparison.Ordinal))&&
                    raw.Any(b=>Y(b) is >.07 and <.44&&X(b)>.71&&b.text.Contains("零件已成功售出"));
                bool empty=raw.Any(b=>X(b)>.68&&Y(b) is >.26 and <.65&&b.text.Contains("选择想要出售"))&&
                    raw.Any(b=>Y(b) is >.76 and <.925&&X(b) is >.61 and <.82&&b.text=="取消"&&
                        raw.Any(v=>X(v) is >.43 and <.70&&Math.Abs(Y(b)-Y(v))<.024&&
                            X(b)-X(v)>.068&&v.text.EndsWith("重置",StringComparison.Ordinal)));
                if((empty||toast)&&grid.Select(b=>b.text).Distinct(StringComparer.Ordinal)
                    .Where(n=>Catalog.Items.Any(v=>v.type=="零件"&&v.name==n)).Take(2).Count()==2)
                    return new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · 批量出售中，暂停购买建议"};
            }
        }
        if(raw.Any(b=>b.text.Contains("确认出售")||b.text.Contains("是否以")))return null;
        bool store=raw.Any(b=>b.x/w is >.265 and <.556&&b.y/h is >.12 and <.69&&
            (b.text.Contains("投资系统")||b.text.Contains("当前余额")))||
            raw.Any(b=>b.x/w is >=0 and <.24&&b.y/h is >.41 and <.85&&
            (b.text.Contains("坎诺特")||b.text.Contains("试探性碰")));
        int labels=raw.Count(b=>b.text=="价格"&&b.x/w is >.33 and <.97&&b.y/h is >.18 and <.85);
        bool changed=raw.Any(b=>b.x/w>.6&&(b.text.Contains("售出")||b.text.Contains("提取成功")));
        foreach(var mark in raw){
            if(!mark.text.Contains("出售")||mark.text.Contains("确认")||mark.text.Contains("是否")||
               mark.text.Length>14||mark.w/w is <.012 or >.185||mark.h/h is <.011 or >.068)continue;
            double x=(mark.x+mark.w)/w,y=(mark.y+.5*mark.h)/h;
            if(x is <.60 or >.775||y is <.105 or >.258)continue;
            // OCR may split 批量 and 出售. Do not borrow a control from a
            // different line, the bottom action bar, or a confirmation.
            bool nearby=raw.Any(b=>(b.text.EndsWith("批")||b.text.EndsWith("批量")||b.text.EndsWith("量"))&&
                b.x<mark.x&&Math.Abs(b.x+b.w-mark.x)<.045*w&&Math.Abs(b.y+b.h*.5-y*h)<.014*h);
            bool prefix=mark.text.Contains("批")||mark.text.Contains("量出售")||nearby;
            if(!prefix)continue;
            double tabX=Math.Clamp(x,.64,.715);
            var area=new Int32Rect((int)((tabX+.049)*w),(int)((y-.024)*h),(int)(.081*w),(int)(.048*h));
            if(area.Width<=0||area.Height<=0||area.X+area.Width>w||area.Y+area.Height>h)continue;
            var buf=new byte[area.Width*area.Height*4];
            var crop=new CroppedBitmap(image,area);
            new FormatConvertedBitmap(crop,PixelFormats.Bgra32,null,0).CopyPixels(buf,area.Width*4,0);
            int teal=0;
            for(int i=0;i<buf.Length;i+=4){
                int b=buf[i],g=buf[i+1],r=buf[i+2];
                if(g>99&&b>84&&g-r>41&&b-r>35&&g-b<60)teal++;
            }
            double ratio=teal*4d/buf.Length;
            bool active=ratio>=.45;
            // Without the vendor caption require both a tab and a shelf,
            // or a merchant's own sale notification. No title-only match.
            if(!store&&!(changed&&(labels>=1||mark.text.Contains("批量出售")))&&
                !(ratio>=.16&&(labels>=2||raw.Any(b=>b.x>.38*w&&b.y>.24*h&&b.y<.87*h&&
                    Catalog.Items.Any(a=>a.type=="零件"&&a.name==b.text)))))continue;
            return new Stall(Array.Empty<Slot>(),null){
                SellNotice=active&&!changed?"行商 · 售卖页，回收价不算买价":"行商 · 售卖或切页中，暂停购买建议"
            };
        }
        return null;
    }
    static bool Teal(byte[] buf,int p)=>buf[p+1]>103&&buf[p]>72&&buf[p+1]-buf[p+2]>68&&buf[p]-buf[p+2]>42&&Math.Abs(buf[p+1]-buf[p])<86;

    // The price triangle moves with the shelf, independently of the wallet.
    // Derive the grid from repeated currency marks AND the right edge of white
    // price ink, not from the card title or from a presumed user scale.
    readonly record struct Unit(double X,double Y,double End);
    sealed record Grid(double Scale,double Right,double[] Bands,Unit[] Marks);
    static Grid? ForestGrid(BitmapSource input){
        int w=input.PixelWidth,h=input.PixelHeight;
        if(w>2048||h>1200)return null;
        int sx=w*450/1280,sy=h*134/720,cols=w-sx,rows=h*643/720-sy;
        var img=new byte[cols*rows*4];
        input.CopyPixels(new Int32Rect(sx,sy,cols,rows),img,cols*4,0);
        // Use alpha of our private pixel copy as visited flags. No per-pixel queue allocation.
        for(int p=0;p<img.Length;p+=4)img[p+3]=(byte)(Teal(img,p)?1:0);
        var queue=new Queue<int>(128);
        var units=new List<Unit>();
        for(int i=0;i<cols*rows;i++){
            if(img[i*4+3]==0)continue;
            int count=1,l=i%cols,r=l,t=i/cols,b=t;
            long moment=0;
            queue.Enqueue(i);img[i*4+3]=0;
            while(queue.TryDequeue(out int pixel)){
                int u=pixel%cols,v=pixel/cols;
                l=Math.Min(l,u);r=Math.Max(r,u);b=Math.Max(b,v);moment+=v-t;
                for(int yy=Math.Max(0,v-1);yy<=Math.Min(rows-1,v+1);yy++)
                for(int xx=Math.Max(0,u-1);xx<=Math.Min(cols-1,u+1);xx++){
                    int j=yy*cols+xx;if(img[j*4+3]==0)continue;
                    img[j*4+3]=0;queue.Enqueue(j);count++;
                }
            }
            int dw=r-l+1,dh=b-t+1;
            if(dw*1280d/w is <23 or >39||dh*720d/h is <20 or >36||dw/(double)dh is <.85 or >1.42||
               count<dw*dh*.25||count>dw*dh*.81||moment<count*(dh-1)*.54)continue;
            int x=(l+r)/2,y=(t+b)/2,right=-1;
            if(y-11*h/720<0||y+11*h/720>=rows)continue;
            for(int j=Math.Min(cols-1,x+84*w/1280);j>r;j--){
                int n=0;
                for(int k=y-11*h/720;k<=y+11*h/720;k++){
                    int p=(k*cols+j)*4;
                    if(img[p]>142&&img[p+1]>142&&img[p+2]>142)n++;
                }
                if(n>=2){right=j;break;}
            }
            if(right<=r||((right-x)*1280d/w) is <30 or >80)continue;
            units.Add(new((sx+x+.5)*1280/w,(sy+y+.5)*720/h,(sx+right+1d)*1280/w));
            if(units.Count>16)return null;
        }
        if(units.Count<4)return null;
        var bands=units.Select(a=>units.Where(b=>Math.Abs(a.Y-b.Y)<4).ToArray())
            .Where(a=>a.Length>=2).Select(a=>a.Average(b=>b.Y)).Distinct().OrderBy(y=>y).ToArray();
        if(bands.Length is <2 or >3)return null;
        double z=(bands[^1]-bands[0])/((bands.Length-1)*210.5);
        if(z is <.875 or >1.018||bands.Where((y,i)=>Math.Abs(y-bands[0]-210.5*z*i)>4).Any())return null;
        const double pitch=205.5;
        int Column(Unit a)=>(int)Math.Round(3+(a.End-(1061+152*z))/(pitch*z));
        var marks=units.Where(a=>bands.Any(y=>Math.Abs(a.Y-y)<4)).ToArray();
        if(marks.DistinctBy(Column).Count()<3||marks.Any(a=>Column(a) is <0 or >3))return null;
        double first=marks.Average(a=>a.End-pitch*z*Column(a));
        if(marks.Any(a=>Math.Abs(a.End-pitch*z*Column(a)-first)>6))return null;
        return new(z,first,bands,marks);
    }

    // Re-read only isolated card labels, with separate ink levels. A line
    // crossing cells, conflicting names or an icon without text is insufficient.
    static async Task<(string[][] Names,int?[] Costs)> ForestTitles(BitmapSource src,Grid grid,double[] bands,bool clear){
        int width=src.PixelWidth,height=src.PixelHeight;
        int stride=Math.Max(222,width/6),step=Math.Max(52,height/14),count=bands.Length*4;
        var result=Enumerable.Range(0,count).Select(i=>Array.Empty<string>()).ToArray();
        var costs=new int?[count];
        int passes=clear?1:4;
        int pitch=stride*(passes+1);
        var image=Enumerable.Repeat((byte)255,pitch*step*count).ToArray();
        double z=grid.Scale;
        for(int i=0;i<count;i++){
            double cx=grid.Right+(205.5*(i%4)-181)*z,cy=bands[i/4]-172*z;
            int x=(int)Math.Floor(cx*width/1280),y=(int)Math.Floor(cy*height/720);
            int w=(int)Math.Ceiling((cx+186*z)*width/1280)-x,h=(int)Math.Ceiling((cy+31*z)*height/720)-y;
            if(x<0||y<0||x+w>width||y+h>height||w>stride-16||h>step-12)continue;
            var pixels=new byte[w*h*4];src.CopyPixels(new Int32Rect(x,y,w,h),pixels,w*4,0);
            for(int j=0;j<h;j++)for(int k=0;k<w;k++){
                int a=(j*w+k)*4;
                int v=Math.Min(pixels[a],Math.Min(pixels[a+1],pixels[a+2]));
                int p=(step*i+j+8)*pitch+k+10;
                image[p]=(byte)(255-v);
                if(clear)continue;
                image[p+stride]=(byte)(255-Math.Clamp((int)((v-38)*1.7),0,255));
                image[p+stride*2]=(byte)(255-Math.Clamp(2*(v-70),0,255));
                image[p+stride*3]=(byte)(255-Math.Clamp((int)((v-25)*2.8),0,255));
            }
            // Separate the digits from the icon. A price without the corresponding
            // unit on this exact card cannot contribute to the reading.
            double right=grid.Right+205.5*z*(i%4),center=bands[i/4];
            var marks=grid.Marks.Where(a=>Math.Abs(a.Y-center)<4&&Math.Abs(a.End-right)<=6).ToArray();
            if(marks.Length!=1)continue;
            x=(int)Math.Floor((marks[0].X+16*z)*width/1280);y=(int)Math.Floor((center-19*z)*height/720);
            w=(int)Math.Ceiling((right+8*z)*width/1280)-x;h=(int)Math.Ceiling((center+19*z)*height/720)-y;
            if(x<0||y<0||w<=0||x+w>width||y+h>height||h>=step)continue;
            pixels=new byte[w*h*4];src.CopyPixels(new Int32Rect(x,y,w,h),pixels,w*4,0);
            for(int j=0;j<h;j++)for(int k=0;k<w;k++){
                int a=(j*w+k)*4;
                int v=Math.Min(pixels[a],Math.Min(pixels[a+1],pixels[a+2]));
                image[(step*i+j+(step-h)/2)*pitch+stride*passes+k+24]=(byte)(255-v);
            }
        }
        var labels=BitmapSource.Create(pitch,step*count,96,96,PixelFormats.Gray8,null,image,pitch);
        labels.Freeze();
        try{
            var words=await LocalVision.Read(labels).ConfigureAwait(false);
            for(int i=0;i<count;i++){
                result[i]=Enumerable.Range(0,passes).Select(n=>string.Concat(words.Where(b=>
                    b.x>=n*stride&&b.x+b.w<=(n+1)*stride&&b.y>=i*step&&b.y+b.h<=(i+1)*step)
                    .OrderBy(b=>b.x).Select(b=>b.text))).Where(t=>t!="").Distinct().ToArray();
                costs[i]=Digits(string.Concat(words.Where(b=>b.x>=passes*stride&&b.y>=i*step&&b.y+b.h<=(i+1)*step)
                    .OrderBy(b=>b.x).Select(b=>b.text)),999);
            }
        }catch(Exception e)when(e is not OutOfMemoryException){}
        return (result,costs);
    }
    static int? Digits(string s,int max=9999){
        s=s.Trim().Normalize(NormalizationForm.FormKC);
        return s.Length is >0 and <=4&&s.All(c=>c is >='0' and <='9')&&(s.Length==1||s[0]!='0')&&
            int.TryParse(s,out var n)&&n<=max?n:null;
    }
    // On the ordinary Blackflow shelf, red-backed prices still have their
    // own (grey) ingot triangle. Never infer a price from the item or purse.
    static int? GreyCost(BitmapSource picture,Box[] boxes,double x,double y,int? wallet){
        int w=picture.PixelWidth,h=picture.PixelHeight;
        if(Catalog.Topic!="blackflow"||w>4096||h>2304)return null;
        var words=boxes.Where(b=>Math.Abs(b.y+b.h*.5-y-157)<6&&b.h is >=23 and <=37&&
            b.x+b.w>=x+161&&b.x+b.w<=x+196&&Digits(b.text,99)>0).ToArray();
        if(words.Length!=1)return null;
        var word=words[0];int? amount=Digits(word.text,99);
        if(amount==null||amount<=wallet||word.w is <10 or >49||
           (amount<10?word.w>28:word.w<30))return null;
        double end=word.x+word.w,cy=word.y+word.h*.5;
        if(end>1226||cy>618||cy<180||x>1000&&cy>474)return null;
        var labels=boxes.Where(b=>b.text=="价格"&&b.h is >=9 and <=22&&b.w is >=20 and <=38).ToArray();
        bool here=labels.Any(b=>Math.Abs(b.x+b.w-end)<6&&Math.Abs(b.y+b.h*.5+28-cy)<4);
        if(!here){
            // Two distinct shelf captions may anchor a missing label. A single label,
            // a duplicate OCR box, or labels off this grid cannot attest the unit.
            var grid=labels.Select(b=>(dx:(b.x+b.w-end)/197.5,dy:(b.y+b.h*.5+28-cy)/210.5))
                .Where(p=>Math.Abs(p.dx)<=3.04&&Math.Abs(p.dy)<=1.03&&
                    Math.Abs(p.dx-Math.Round(p.dx))<.03&&Math.Abs(p.dy-Math.Round(p.dy))<.022)
                .Select(p=>(col:(int)Math.Round(p.dx),row:(int)Math.Round(p.dy))).Distinct().ToArray();
            if(grid.Select(p=>p.col).Distinct().Count()<2||
               !grid.Any(p=>p.row==0||p.col==0))return null;
        }
        if(boxes.Any(b=>b!=word&&b.x<end+3&&b.x+b.w>word.x-3&&Math.Abs(b.y+b.h*.5-cy)<15))return null;
        int left=(int)Math.Floor((word.x-45)*w/1280),right=(int)Math.Ceiling((end+5)*w/1280);
        int top=(int)Math.Floor((cy-19)*h/720),bottom=(int)Math.Ceiling((cy+19)*h/720);
        int width=right-left,height=bottom-top,split=(int)Math.Floor((word.x-4)*w/1280)-left;
        if(left<0||top<0||bottom>h||right>w||split<1||split>=width)return null;
        var patch=new byte[width*height*4];picture.CopyPixels(new Int32Rect(left,top,width,height),patch,4*width,0);
        int red=0,x0=split,x1=-1,y0=height,y1=-1,amountInk=0,unit=0,moment=0;
        for(int j=0;j<height;j++)for(int i=0;i<width;i++){
            int p=(j*width+i)*4;
            int light=Math.Min(patch[p],Math.Min(patch[p+1],patch[p+2]));
            if(light>=155)return null;
            if(patch[p+2] is >=43 and <=125&&patch[p+2]-Math.Max(patch[p],patch[p+1])>=26)red++;
            if(light<70)continue;
            if(i>=split){amountInk++;continue;}
            unit++;moment+=j;
            x0=Math.Min(x0,i);x1=Math.Max(x1,i);y0=Math.Min(y0,j);y1=Math.Max(y1,j);
        }
        int dw=x1-x0+1,dh=y1-y0+1;
        if(red<.23*width*height||amountInk<.08*(width-split)*height||x1>=split-1||
           dw*1280d/w is <24 or >36||dh*720d/h is <22 or >34||dw/(double)dh is <.83 or >1.35||
           unit<dw*dh*.22||unit>dw*dh*.69||moment<unit*(y0+.56*(dh-1)))return null;
        // On this shelf dim ink peaks near 110. Restore local contrast before
        // the normal double-threshold vote, without touching the wallet or title.
        int span=width-split;
        var ink=new byte[height*span*4];
        for(int j=0;j<height;j++)for(int i=0;i<span;i++){
            int p=(j*width+i+split)*4,k=(j*span+i)*4;
            byte light=(byte)(Math.Min(patch[p],Math.Min(patch[p+1],patch[p+2]))*5/4);
            ink[k]=ink[k+1]=ink[k+2]=light;ink[k+3]=255;
        }
        var digits=BitmapSource.Create(span,height,96,96,PixelFormats.Bgra32,null,ink,4*span);
        int? verified=TillDigits.Read(digits,new Int32Rect(0,0,span,height),2,true);
        return amount==verified?amount:null;
    }
    // An inset may put the adjacent card's sold stamp barely inside the
    // fixed-column window. Distance alone is not evidence: the OCR can miss
    // a second, genuine stamp. Require bright ink across this title as well.
    internal static bool ForeignStamp(BitmapSource image,Box[] boxes,Box title,double column,double level){
        if(title.h is <10 or >34||title.w is <12 or >200||title.text.Length<2||
           Math.Abs(title.y+title.h*.5-level)>=10||boxes.Count(b=>b.text==title.text)!=1)return false;
        bool misplaced=false;
        foreach(var mark in boxes){
            double x=mark.x+mark.w*.5,y=mark.y+mark.h*.5;
            if(y<level+40||y>level+180||
               mark.text is not ("售罄" or "售完" or "已售" or "SOLD"))continue;
            // A stamp under the title can lie outside the nominal column.
            if(x-title.x is >=26 and <=144)return false;
            if(x<column||x>column+196)continue;
            if(mark.w is <24 or >82||mark.h is <10 or >36)return false;
            misplaced=true;
        }
        if(!misplaced||image.Format.BitsPerPixel!=32)return false;
        int w=image.PixelWidth,h=image.PixelHeight;
        int left=(int)Math.Round(title.x*w/1280),top=(int)Math.Round(title.y*h/720);
        int width=(int)Math.Round(title.w*w/1280),height=(int)Math.Round(title.h*h/720);
        if(width is <14 or >800||height is <8 or >156||left<0||top<0||
           left+width>w||top+height>h)return false;
        var ink=new byte[width*height*4];
        image.CopyPixels(new Int32Rect(left,top,width,height),ink,width*4,0);
        Span<int> lit=stackalloc int[4];
        lit.Clear();
        for(int y=0;y<height;y++)for(int x=0;x<width;x++){
            int p=4*(y*width+x);
            if(Math.Min(ink[p],Math.Min(ink[p+1],ink[p+2]))>=190)lit[x*4/width]++;
        }
        // A bright cursor or icon touching just one glyph cannot veto a stamp.
        int min=Math.Max(2,(int)Math.Ceiling(width*height*.003));
        return lit[0]>=min&&lit[3]>=min&&(lit[1]>=min||lit[2]>=min);
    }
    // A nearby title or a dark card cannot prove a sale. Compare both halves
    // of the two-character stamp with a fully read neighbour on the same shelf.
    // This fallback can only take a row OUT of the available list.
    internal static bool OtherStamp(BitmapSource image,IEnumerable<Box> boxes,int col,double titleY){
        int w=image.PixelWidth,h=image.PixelHeight;
        if((Catalog.Topic!="blackflow"&&!Catalog.Sarkaz)||w is <800 or >2048||h is <430 or >1200||col is <0 or >3||
           Math.Abs(w/(double)h-16d/9)>.055||titleY is <65 or >512||
           image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)return false;
        var marks=boxes.Where(b=>b.text=="售罄"&&b.w is >=38 and <=51&&b.h is >=17 and <=27).Take(13).ToArray();
        if(marks.Length is <2 or >12)return false;
        // Ordinary and narrow shelves share their horizontal centre but have
        // different column pitches. Measure this frame. Every stamp must fit
        // one grid and a distinct cell before we test a missing one.
        const double centre=815.5;
        var anchors=marks.Select(b=>{
            double u=b.x+b.w*.5,v=b.y+b.h*.5;
            int c=(int)Math.Round(1.5+(u-centre)/201);
            int row=(int)Math.Round((v-titleY-81.5)/210.5);
            return (u,v,c,row);
        }).ToArray();
        if(anchors.Any(a=>a.c is <0 or >3||a.row is <-2 or >2||Math.Abs(a.v-titleY-81.5-a.row*210.5)>5)||
            anchors.Select(a=>(a.c,a.row)).Distinct().Count()!=anchors.Length)return false;
        double pitch=anchors.Sum(a=>(a.u-centre)*(a.c-1.5))/anchors.Sum(a=>(a.c-1.5)*(a.c-1.5));
        if(pitch is <193 or >210||anchors.Any(a=>Math.Abs(a.u-centre-pitch*(a.c-1.5))>3.25))return false;
        int half=(int)Math.Round(22.5*w/1280),top=(int)Math.Round(11.2*h/720);
        int pad=(int)Math.Ceiling(2.25*w/1280);
        foreach(var anchor in anchors.OrderBy(a=>Math.Abs(a.row))){
            if(anchor.c==col&&anchor.row==0||anchor.c==3&&anchor.v>=481)continue;
            double targetY=anchor.v-anchor.row*210.5;
            if(col==3&&targetY>488)continue;
            // An exit button can cover the bottom of the last stamp.
            bool clipped=col==3&&targetY>=481;
            int size=half*2,high=top+(clipped?(int)Math.Round(top*.36):top);
            int ax=(int)Math.Round(anchor.u*w/1280)-half,bx=(int)Math.Round((centre+pitch*(col-1.5))*w/1280)-half;
            int ay=(int)Math.Round(anchor.v*h/720)-top,y=(int)Math.Round(targetY*h/720)-top,width=size+2*pad;
            if(ax<0||ax+size>w||ay<0||ay+high>h||bx<pad||bx+size+pad>w||y<pad||y+high+pad>h)continue;
            var known=new byte[size*high*4];
            var local=new byte[width*(high+2*pad)*4];
            image.CopyPixels(new Int32Rect(ax,ay,size,high),known,size*4,0);
            image.CopyPixels(new Int32Rect(bx-pad,y-pad,width,high+2*pad),local,width*4,0);
            bool Match(int start,int x0,int y0){
                double a=0,b=0,aa=0,bb=0,ab=0;
                for(int j=0;j<high;j++)for(int i=start;i<start+half;i++){
                    int s=known[(j*size+i)*4+1],t=local[((j+y0)*width+i+x0)*4+1];
                    a+=s;b+=t;aa+=s*s;bb+=t*t;ab+=s*t;
                }
                int n=half*high;
                aa-=a*a/n;bb-=b*b/n;ab-=a*b/n;
                // Match complete left AND right strokes at the same translation.
                return aa>n*225&&bb>n*225&&Math.Abs(a-b)<n*36&&bb>aa*.38&&bb<aa*2.5&&
                    ab>0&&ab*ab>=.74*aa*bb;
            }
            for(int j=0;j<=2*pad;j++)for(int i=0;i<=2*pad;i++)
                if(Match(0,i,j)&&Match(half,i,j))return true;
        }
        return false;
    }
    // A dark sold-out card can lose the first character of its title.
    // An incomplete name alone never identifies an item, price or purchase.
    // Request a second read only when the same card has a centered sold stamp.
    internal static Item? SoldIdentity(string tail,IEnumerable<string> evidence){
        if(Catalog.Topic!="blackflow"||tail.Length is <3 or >10||tail.Any(c=>c<'\u4e00'||c>'\u9fff'))return null;
        if(Identify(tail)!=null)return null;
        bool Close(string t)=>
            t.Length==tail.Length+1&&t.EndsWith(tail,StringComparison.Ordinal)||
            t.Length==tail.Length&&t.Length>=4&&t.Where((c,i)=>c!=tail[i]).Count()==1;
        var matches=Catalog.Items.Where(i=>i.type=="收藏品"&&Close(RelicNames.Fold(i.name))).ToArray();
        if(matches.Length!=1)return null;
        var item=matches[0];
        var name=RelicNames.Fold(item.name);
        if(Identify(name)?.id!=item.id)return null;
        int hits=0;
        foreach(var line in evidence){
            var read=RelicNames.Fold(line);
            if(read==name)hits++;
            else if(Identify(read) is {} other&&other.id!=item.id)return null;
        }
        return hits>=2?item:null;
    }
    static async Task<Item?> DarkTitle(BitmapSource picture,string tail,double x,double y){
        if(tail.Length is <3 or >10||tail.Any(c=>c<'\u4e00'||c>'\u9fff'))return null;
        int w=picture.PixelWidth,h=picture.PixelHeight;
        if(w>2048||h>1200)return null;
        int radius=Math.Max(2,(int)Math.Round(h/240d)),stride=Math.Max(208,w/6),step=Math.Max(48,h/16);
        var page=new byte[stride*2*step*2];Array.Fill(page,(byte)255);
        // Local contrast preserves fine strokes over moving light and dark backgrounds.
        for(int j=0;j<2;j++){
            int half=j==0?13:16;
            int left=(int)Math.Floor((x-2)*w/1280),top=(int)Math.Floor((y-half)*h/720);
            int rw=(int)Math.Ceiling((x+184)*w/1280)-left,rh=(int)Math.Ceiling((y+half)*h/720)-top;
            if(left<0||top<0||left+rw>w||top+rh>h||rw>stride-18||rh>step-12)return null;
            var raw=new byte[rw*rh*4];
            picture.CopyPixels(new Int32Rect(left,top,rw,rh),raw,rw*4,0);
            int pitch=rw+1;
            var sums=new int[pitch*(rh+1)];
            for(int v=0;v<rh;v++){
                int line=0;
                for(int u=0;u<rw;u++){
                    line+=raw[(v*rw+u)*4+1];
                    sums[(v+1)*pitch+u+1]=line+sums[v*pitch+u+1];
                }
            }
            for(int i=0;i<2;i++)for(int v=0;v<rh;v++)for(int u=0;u<rw;u++){
                int rad=radius+i,a=Math.Max(u-rad,0),b=Math.Min(u+rad+1,rw),c=Math.Max(v-rad,0),e=Math.Min(v+rad+1,rh);
                int avg=(sums[e*pitch+b]-sums[c*pitch+b]-sums[e*pitch+a]+sums[c*pitch+a])/((b-a)*(e-c));
                int ink=(raw[(v*rw+u)*4+1]-avg-4)*(i==0?4:9);
                page[(j*step+9+v)*stride*2+i*stride+14+u]=(byte)(255-Math.Clamp(ink,0,255));
            }
        }
        var sheet=BitmapSource.Create(stride*2,step*2,96,96,PixelFormats.Gray8,null,page,stride*2);sheet.Freeze();
        try{
            var words=await LocalVision.Read(sheet).ConfigureAwait(false);
            return SoldIdentity(tail,Enumerable.Range(0,4).Select(i=>string.Concat(words.Where(b=>
                b.x>=i%2*stride&&b.x+b.w<=(i%2+1)*stride&&b.y>=i/2*step&&b.y+b.h<=(i/2+1)*step)
                .OrderBy(b=>b.x).Select(b=>b.text))));
        }catch(Exception e)when(e is not OutOfMemoryException){return null;}
    }
    // Small card grids move independently of the HUD. A complete-looking "1"
    // may be the leading digit of a clipped "16" with no OCR word at all.
    // Guard both sides using adjacent, full-height light ink. Veto only.
    internal static bool Overhang(BitmapSource image,Int32Rect rect){
        if(Catalog.Topic!="blackflow")return false;
        int width=image.PixelWidth,pad=(int)Math.Ceiling(25d*width/1280);
        int left=Math.Max(0,rect.X-pad),right=Math.Min(width,rect.X+rect.Width+pad);
        int a=rect.X-left,b=a+rect.Width,span=right-left,h=rect.Height;
        if(a<=0||b>=span||h<8||h>160||span>560)return true;
        var buf=new byte[span*h*4];
        image.CopyPixels(new Int32Rect(left,rect.Y,span,h),buf,span*4,0);
        var line=new bool[span];
        for(int i=0;i<span;i++){
            int n=0;
            for(int j=1;j<h-1;j++){
                int p=(j*span+i)*4;
                if(Math.Min(buf[p],Math.Min(buf[p+1],buf[p+2]))>=143)n++;
            }
            line[i]=n>=Math.Max(2,h/13);
        }
        int l=a,r=b-1;
        while(l<b&&!line[l])l++;
        while(r>=a&&!line[r])r--;
        if(r<l)return false;
        int gap=(int)Math.Ceiling(width*13d/1280);
        bool Extra(int start,int direction,int inner){
            int lo=h,hi=-1,count=0;
            for(int i=start;i>=0&&i<span;i+=direction){
                if(!line[i]){
                    if(count>0||Math.Abs(i-inner)>gap)break;
                    continue;
                }
                if(count==0&&Math.Abs(i-inner)>gap)break;
                for(int j=1;j<h-1;j++){
                    int p=(j*span+i)*4;
                    if(Math.Min(buf[p],Math.Min(buf[p+1],buf[p+2]))<143)continue;
                    lo=Math.Min(lo,j);hi=Math.Max(hi,j);count++;
                }
            }
            return hi-lo+1>=h*.4&&count>=h*.6;
        }
        return Extra(a-1,-1,l)||Extra(b,1,r);
    }
    // A narrow grid can have a different horizontal pitch and vertical scale.
    // Work in the coordinates of complete amount+currency pairs only. Bank and
    // wallet counters do not move with the rows and may never seed a price.
    readonly record struct InkUnit(double X,double Y,double End,bool Dim){
        public int Column=>(int)Math.Round((End-600)/199);
    }
    sealed record PhysicalShelf(double Pitch,double Zoom,InkUnit[] Units){
        public Dictionary<InkUnit,string>? Band {get;init;}
    }
    // A missed "leave" caption is common at 480p. Only substitute the
    // tab state when a trader is present and the offer geometry agrees.
    internal static bool BuyTabActive(BitmapSource image){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(w<800||w>2048||h<430||h>1200||Math.Abs(w/(double)h-16d/9)>.055)return false;
        double Green(int x){
            var area=new Int32Rect((int)Math.Round(x*w/1280d),(int)Math.Round(109*h/720d),
                (int)Math.Round(90*w/1280d),(int)Math.Round(31*h/720d));
            var rgb=new byte[area.Width*area.Height*4];int green=0;
            image.CopyPixels(area,rgb,area.Width*4,0);
            for(int i=0;i<rgb.Length;i+=4)
                if(rgb[i+1]>=78&&rgb[i+1]-rgb[i+2]>29&&rgb[i+1]-rgb[i]>11)green++;
            return green/(area.Width*area.Height*1d);
        }
        return Green(1078)>=.35&&Green(972)<.08;
    }
    // If most cards have been sold, a vertical pair still gives row spacing.
    // Require a separate grid of at least three readable sold stamps to
    // recover horizontal spacing. A stamp is never a source of a price.
    static PhysicalShelf? SparseShelf(List<InkUnit> units,Box[] boxes){
        if(units.Count<2)return null;
        var labels=boxes.Where(b=>b.text=="售罄"&&b.w is >=35 and <=52&&b.h is >=16 and <=28
            &&b.x is >=451 and <=1137&&b.y is >=162 and <=625)
            .Select(b=>(u:b.x+b.w*.5,v:b.y+b.h*.5))
            .Select(b=>(b.u,b.v,c:(int)Math.Round(1.5+(b.u-815.5)/199))).ToArray();
        if(labels.Length is <3 or >10||labels.Select(a=>a.c).Distinct().Count()<3||
           labels.Any(a=>a.c is <0 or >3))return null;
        var slopes=from x in labels from y in labels where x.c<y.c select (y.u-x.u)/(y.c-x.c);
        double pitch=slopes.Average();
        if(pitch is <172 or >211||slopes.Any(v=>Math.Abs(v-pitch)>4))return null;
        var proposal=new List<PhysicalShelf>();
        foreach(var a in units)foreach(var b in units){
            if(a.Column!=b.Column||b.Y-a.Y is <183 or >215||Math.Abs(a.End-b.End)>3)continue;
            double dy=b.Y-a.Y,z=dy/210.5;
            double Row(double center)=>(center-a.Y)/dy;
            bool Matches(double center)=>Math.Abs(Row(center)-Math.Round(Row(center)))*dy<5;
            if(labels.Any(f=>Math.Abs(a.End+(f.c-a.Column)*pitch-f.u-.425*pitch)>6||
                    !Matches(f.v+76*z)||f.c==a.Column&&Math.Round(Row(f.v+76*z)) is 0 or 1))continue;
            var more=units.Where(c=>Math.Abs(a.End+(c.Column-a.Column)*pitch-c.End)<4&&Matches(c.Y)).ToArray();
            if(more.Length<2||more.GroupBy(c=>(c.Column,Math.Round(Row(c.Y)))).Any(group=>group.Count()!=1))continue;
            proposal.Add(new(pitch,z,more));
        }
        return proposal.Count==1?proposal[0]:null;
    }
    // A partial scroll can leave just one complete band of prices. In this
    // case measure the vertical scale within each card. Never infer a price
    // from spacing, inventory value, rarity, another card or a previous frame.
    static PhysicalShelf? OneBand(List<InkUnit> ink,Box[] boxes){
        if(ink.Count<2)return null;
        var matches=new List<(InkUnit Mark,double Rise,string Id)>();
        foreach(var u in ink){
            if(u.Y>610||u.Column==3&&u.Y>466)continue;
            var labels=boxes.Where(b=>b.text=="价格"&&b.h is >=10 and <=24&&b.w is >=19 and <=39&&
                Math.Abs(b.x+b.w-u.End)<5&&u.Y-b.y-b.h*.5 is >=23 and <=34).ToArray();
            if(labels.Length!=1)continue;
            var titles=boxes.Where(b=>b.h is >=12 and <=30&&b.y+b.h*.5>=150&&
                u.End-b.x is >=133 and <=184&&b.x+b.w<=u.End+7&&
                u.Y-b.y-b.h*.5 is >=134 and <=164).ToArray();
            if(titles.Length!=1)continue;
            var title=titles[0];
            double dy=u.Y-title.y-title.h*.5;
            if(Math.Abs(u.Y-labels[0].y-labels[0].h*.5-dy*.18)>3.5)continue;
            string name=title.text.Replace('·','-').Replace('．','-');
            if(name.Length is <2 or >24||Identify(name) is not {type:"收藏品"} item||
                RelicNames.Fold(item.name)!=name)continue;
            if(boxes.Any(b=>b.x+.5*b.w>u.End-188&&b.x+.5*b.w<u.End+7&&
                b.y>u.Y-dy+24&&b.y<u.Y-18&&(b.text.Contains("售")||b.text.Contains("SOLD"))))continue;
            matches.Add((u,dy,item.id));
        }
        if(matches.Count is <2 or >4||matches.Select(m=>m.Id).Distinct().Count()!=matches.Count||
            matches.Select(m=>m.Mark.Column).Distinct().Count()!=matches.Count)return null;
        var left=matches.MinBy(m=>m.Mark.Column).Mark;
        var right=matches.MaxBy(m=>m.Mark.Column).Mark;
        double pitch=(right.End-left.End)/(right.Column-left.Column);
        double rise=matches.Average(m=>m.Rise);
        if(pitch is <174 or >210||matches.Any(m=>Math.Abs(m.Mark.Y-left.Y)>4||
            Math.Abs(m.Rise-rise)>4||Math.Abs(m.Mark.End-left.End-(m.Mark.Column-left.Column)*pitch)>5||
            ink.Any(p=>p!=m.Mark&&p.Column==m.Mark.Column&&Math.Abs(p.Y-m.Mark.Y)<24)))return null;
        return new PhysicalShelf(pitch,rise/157.5,matches.Select(m=>m.Mark).ToArray()){
            Band=matches.ToDictionary(m=>m.Mark,m=>m.Id)
        };
    }
    static Int32Rect? PriceRect(InkUnit point,double hx,double z,int w,int h){
        int left=(int)Math.Floor((point.X+17.5*hx)*w/1280);
        int upper=(int)Math.Floor((point.Y-19*z)*h/720);
        int width=(int)Math.Ceiling((point.End+6)*w/1280)-left;
        int height=(int)Math.Ceiling((point.Y+19*z)*h/720)-upper;
        if(width<8||height<16||left<0||upper<0||left+width>w||upper+height>h)return null;
        return new Int32Rect(left,upper,width,height);
    }
    // The legacy fixed-column fallback can accept a page word on its own
    // when its crop misses the digit ink. A measured price on that exact
    // card can veto a conflicting word, never replace it with another guess.
    static Stall VetoConflicts(BitmapSource pic,PhysicalShelf scene,Stall prior){
        if(scene.Band==null)return prior;
        double hx=scene.Pitch/205.5;
        Slot[]? rows=null;
        foreach(var (mark,id) in scene.Band){
            int i=Array.FindIndex(prior.Rows,s=>s.Item.id==id&&!s.Sold&&s.Price is >0);
            if(i<0||PriceRect(mark,hx,scene.Zoom,pic.PixelWidth,pic.PixelHeight) is not {} rect)continue;
            int? amount=AdditionalInk(pic,rect,mark.Dim);
            if(amount is not >0||amount==prior.Rows[i].Price)continue;
            double span=(mark.End-mark.X)/hx;
            if(amount<10?span is <36 or >52:span is <54 or >70)continue;
            rows??=prior.Rows.ToArray();
            rows[i]=rows[i] with{Price=null};
        }
        return rows==null?prior:prior with{Rows=rows};
    }
    static PhysicalShelf? MeasureShelf(BitmapSource picture,Box[] boxes){
        int w=picture.PixelWidth,h=picture.PixelHeight;
        if(w is <800 or >2048||h is <430 or >1200||Math.Abs(w/(double)h-16d/9)>.055)return null;
        int sx=445*w/1280,sy=150*h/720,cols=1238*w/1280-sx,rows=637*h/720-sy;
        var pix=new byte[cols*rows*4];
        picture.CopyPixels(new Int32Rect(sx,sy,cols,rows),pix,cols*4,0);
        int Light(int p)=>Math.Min(pix[p],Math.Min(pix[p+1],pix[p+2]));
        int High(int p)=>Math.Max(pix[p],Math.Max(pix[p+1],pix[p+2]));
        for(int i=0;i<pix.Length;i+=4){
            int v=Light(i);
            pix[i+3]=(byte)(Teal(pix,i)?1:v is >=67 and <=137&&High(i)-v<58?2:0);
        }
        var q=new Queue<int>(128);var found=new List<InkUnit>();
        for(int i=0;i<cols*rows;i++){
            int key=pix[i*4+3];if(key==0)continue;
            int x0=i%cols,x1=x0,y0=i/cols,y1=y0,n=0;long moment=0;
            q.Enqueue(i);pix[i*4+3]=0;
            while(q.TryDequeue(out int cell)){
                int u=cell%cols,v=cell/cols;
                x0=Math.Min(x0,u);x1=Math.Max(x1,u);y1=Math.Max(y1,v);moment+=v-y0;n++;
                for(int y=Math.Max(0,v-1);y<=Math.Min(rows-1,v+1);y++)
                for(int x=Math.Max(0,u-1);x<=Math.Min(cols-1,u+1);x++){
                    int j=y*cols+x;
                    if(pix[4*j+3]!=key)continue;
                    pix[4*j+3]=0;q.Enqueue(j);
                }
            }
            int dw=x1-x0+1,dh=y1-y0+1;
            if(n<12||dw*1280d/w is <21 or >38||dh*720d/h is <19 or >35||
               dw/(double)dh is <.80 or >1.43||n<dw*dh*.21||n>dw*dh*.79||
               moment<n*(dh-1)*.54)continue;
            bool dim=key==2;
            double cx=(x0+x1+1)*.5,cy=(y0+y1+1)*.5;
            double ux=(sx+cx)*1280/w,uy=(sy+cy)*720/h;
            if(uy<259||uy>619||ux>1072&&uy>510)continue;
            int top=(int)Math.Floor(cy-17*h/720d),bottom=(int)Math.Ceiling(cy+17*h/720d);
            int right=Math.Min(cols,(int)Math.Ceiling(cx+72*w/1280d));
            if(top<0||bottom>rows)continue;
            int first=-1,end=0,red=0,extra=0,high=0;bool glare=false;
            for(int x=x0;x<right;x++){
                int ink=0;
                for(int y=top;y<bottom;y++){
                    int p=(y*cols+x)*4,v=Light(p);
                    if(dim){
                        if(v>=155)glare=true;
                        if(pix[p+2] is >=42 and <=125&&pix[p+2]-Math.Max(pix[p],pix[p+1])>=25)red++;
                    }
                    if(x>x1&&v>=(dim?69:155))ink++;
                }
                if(ink<2)continue;
                if(first<0)first=x;
                // Thin compression marks beyond a dark price can sit in the
                // gap before the next card. Keep the actual printed extent
                // only if no digit-height component occupies that gap.
                if(dim&&end!=0&&(extra>0||(x-end)*1280d/w>=9&&(end-cx)*1280d/w>=37)){
                    extra++;high=Math.Max(high,ink);
                }else end=x+1;
            }
            if(extra*1280d/w>4||high*720d/h>11)continue;
            if(first<0||glare||dim&&red<.2*(right-x0)*(bottom-top)||
               (first-cx)*1280/w is <18 or >32||(end-cx)*1280/w is <29 or >69||
               (end-first)*1280d/w<7)continue;
            var candidate=new InkUnit(ux,uy,(sx+end)*1280d/w,dim);
            if(candidate.Column is <0 or >3)continue;
            found.Add(candidate);
            if(found.Count>16)return null;
        }
        if(found.Count<3)return SparseShelf(found,boxes)??OneBand(found,boxes);
        // Fit using distinct columns. A repeated OCR caption or two quantities
        // on the same line cannot establish vertical scale.
        var proposals=new List<(InkUnit[] Cells,double Pitch,double Zoom)>();
        foreach(var a in found)foreach(var b in found){
            if(b.Column<=a.Column||Math.Abs(a.Y-b.Y)>4)continue;
            double pitch=(b.End-a.End)/(b.Column-a.Column);
            if(pitch is <172 or >211)continue;
            var aligned=found.Where(c=>Math.Abs(c.End-a.End-pitch*(c.Column-a.Column))<5).ToArray();
            foreach(var c in aligned){
                double dy=Math.Abs(c.Y-a.Y);
                if(dy is <183 or >215)continue;
                int Row(InkUnit o)=>(int)Math.Round((o.Y-a.Y)/dy);
                var candidates=aligned.Where(o=>Math.Abs(o.Y-a.Y-Row(o)*dy)<4.5).ToArray();
                if(candidates.Select(Row).Distinct().Count()!=2||candidates.Select(o=>(o.Column,Row(o))).Distinct().Count()!=candidates.Length||
                   candidates.Length<3||!candidates.Any(u=>u.Column==c.Column&&Math.Abs(u.Y-a.Y)<4)||
                   candidates.Length==3&&candidates.Count(u=>u.Dim)>1)continue;
                proposals.Add((candidates,pitch,dy/210.5));
            }
        }
        if(proposals.Count==0)return SparseShelf(found,boxes)??OneBand(found,boxes);
        var best=proposals.OrderByDescending(o=>o.Cells.Length).First();
        if(proposals.Any(o=>o.Cells.Length==best.Cells.Length&&
           (Math.Abs(o.Pitch-best.Pitch)>9||Math.Abs(o.Zoom-best.Zoom)>.04)))return null;
        return new(best.Pitch,best.Zoom,best.Cells);
    }
    // OCR may join a title with nearby icons at small UI scales. Re-probe
    // just the title of a card whose amount and unit are already located.
    // Keep a fresh identification only if two complete readings agree.
    internal static Item? AgreeTitles(string page,string left,string right){
        string Fold(string input)=>RelicNames.Fold(input).Trim('、','，')
            .TrimEnd('·','•','．').Replace('·','-').Replace('．','-');
        if(page.Length>32||left.Length>32||right.Length>32)return null;
        string candidate=Fold(left);
        if(candidate.Length<2||Fold(right)!=candidate||
           candidate.Contains("招募")||candidate.Contains("投资")||
           Identify(candidate) is not {} item||item.type!="收藏品"||
           RelicNames.Fold(item.name)!=candidate)return null;
        if(page.Length!=0&&(page.Contains("招募")||page.Contains("投资")||
           Identify(page) is {} found&&item.id!=found.id))return null;
        return item;
    }
    static void StampTitle(BitmapSource picture,InkUnit point,double hx,double z,byte[] sheet,int stride,int col,int top){
        int w=picture.PixelWidth,h=picture.PixelHeight;
        int l=(int)Math.Floor((point.End-181*hx)*w/1280),r=(int)Math.Ceiling((point.End+5*hx)*w/1280);
        int u=(int)Math.Floor((point.Y-173*z)*h/720),v=(int)Math.Ceiling((point.Y-142*z)*h/720);
        if(l<0||u<0||r>w||v>h||v-u<12||r-l<64)return;
        int sw=r-l,sh=v-u;
        var px=new byte[sw*sh*4];picture.CopyPixels(new Int32Rect(l,u,sw,sh),px,sw*4,0);
        double Tone(int i,int j){
            int start=4*(j*sw+i);
            return Math.Min(px[start],Math.Min(px[start+1],px[start+2]));
        }
        const int width=234,height=39;
        for(int i=0;i<width;i++){
            double x=Math.Clamp((i+.5)*sw/width-.5,0,sw-1d);
            int a=(int)x,b=Math.Min(a+1,sw-1);
            for(int j=0;j<height;j++){
                double y=Math.Clamp((j+.5)*sh/height-.5,0,sh-1d);
                int c=(int)y,d=Math.Min(c+1,sh-1);
                double t=(1-y+c)*((1-x+a)*Tone(a,c)+(x-a)*Tone(b,c))+
                    (y-c)*((1-x+a)*Tone(a,d)+(x-a)*Tone(b,d));
                int at=(top+j+12)*stride+col+i+13;
                sheet[at]=(byte)(255-Math.Clamp((t-36)*1.5,0,255));
                sheet[at+260]=(byte)(255-Math.Clamp((t-78)*2.5,0,255));
            }
        }
    }
    // Retry only a missing font match. Each gain is itself a pair of
    // thresholds. Disagreement or a single successful gain keeps it blank.
    internal static int? AdditionalInk(BitmapSource picture,Int32Rect rect,bool dim){
        int w=rect.Width,h=rect.Height;
        var raw=new byte[w*h*4];picture.CopyPixels(rect,raw,w*4,0);
        var edge=new byte[raw.Length];
        int? result=null;int hits=0;
        foreach(int gain in dim?new[]{91,106,144,152,164}:new[]{85,110,124,144}){
            for(int i=0;i<edge.Length;i+=4){
                byte v=(byte)Math.Min(255,Math.Min(raw[i],Math.Min(raw[i+1],raw[i+2]))*gain/100);
                edge[i]=edge[i+1]=edge[i+2]=v;edge[i+3]=255;
            }
            var sample=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,edge,4*w);
            if(TillDigits.Read(sample,new Int32Rect(0,0,w,h),2,dim) is not int amount)continue;
            if(result.HasValue&&result!=amount)return null;
            result=amount;hits++;
        }
        return hits>=2?result:null;
    }
    internal static bool CheckInkWord(string raw,int amount,bool joined){
        if(raw.Length>8)return false;
        string text=raw.Trim().Normalize(NormalizationForm.FormKC);
        if(text==""||amount is <=0 or >99)return false;
        if(joined){
            if(!char.IsLetter(text[0])||"一负售折价共第".Contains(text[0]))return false;
            text=text[1..];
        }
        // A dangling punctuation mark may be the label frame. Do not
        // strip an internal decimal, a sign or an unrecognised digit.
        if(text.EndsWith(',')||text.EndsWith('、'))text=text[..^1];
        return Digits(text,99)==amount;
    }
    // A support tool can already have an exact row, yet the title recovery
    // path above only handles relics. A faint card edge can also join the
    // page OCR word. Never add a row or override the sale/stock decision.
    static async Task<Stall?> ConfirmDimPrice(BitmapSource picture,Box[] boxes,Stall? prior,
        List<Slot> raw,PhysicalShelf? scene){
        if(Catalog.Topic!="blackflow"||scene==null||prior is not {Detail:false,Short:false,ButtonUnknown:false,Mechanic:null,SellNotice:null}||
           !prior.Rows.Any(s=>!s.Sold&&s.Price is >0)||!prior.Rows.Any(s=>!s.Sold&&s.Price==null)||
           !scene.Units.Any(a=>a.Dim)||!BuyTabActive(picture)||boxes.Any(b=>b.text.Contains("出售")))return prior;
        double hx=scene.Pitch/205.5,z=scene.Zoom;
        int w=picture.PixelWidth,h=picture.PixelHeight;
        var found=new List<(int Index,int Amount,Int32Rect Rect,InkUnit Mark)>();
        foreach(var mark in scene.Units){
            double end=mark.End,y=mark.Y-157.5*z;
            if(!mark.Dim||y<140||mark.Y>613||mark.Column==3&&mark.Y>466)continue;
            var titles=boxes.Where(b=>Math.Abs(b.y+b.h*.5-y)<10*z&&b.x>=end-193*hx&&
                b.x+b.w<=end+9*hx&&b.h is >=9 and <=33).ToArray();
            if(titles.Length!=1||titles[0].x>end-132*hx)continue;
            string name=titles[0].text.Replace('·','-').Replace('．','-');
            int index=Array.FindIndex(prior.Rows,s=>!s.Sold&&s.Price==null&&RelicNames.Fold(s.Item.name)==name);
            if(index<0)continue;
            var item=prior.Rows[index].Item;
            if((item.type!="收藏品"&&!RelicBridge.Tool(item))||raw.Count(s=>s.Item.id==item.id)!=1||
               raw.Any(s=>s.Item.id==item.id&&(s.Sold||s.Price!=null))||
               boxes.Any(b=>b.x+b.w/2>end-191*hx&&b.x+b.w/2<end+5&&b.y>y+28*z&&b.y<mark.Y-20*z&&
                   (b.text.Contains("售")||b.text.Contains("SOLD"))))continue;
            int left=(int)Math.Floor((mark.X+17.5*hx)*w/1280),top=(int)Math.Floor((mark.Y-19*z)*h/720);
            int width=(int)Math.Ceiling((end+6)*w/1280)-left,height=(int)Math.Ceiling((mark.Y+19*z)*h/720)-top;
            int extra=(int)Math.Ceiling(20*hx*w/1280);
            if(left<0||top<0||width<8||height<16||left+width+extra>w||top+height>h)continue;
            var rect=new Int32Rect(left,top,width,height);
            if(AdditionalInk(picture,rect,true) is not int amount||amount is <=0 or >99||amount<=prior.Money)continue;
            double span=(end-mark.X)/hx;
            if(amount<10?span is <39 or >51:span is <57 or >70)continue;
            // A suffix must be outside the complete digit run. Reject in-field
            // punctuation, unknown prefixes, signs and competing numbers.
            var words=boxes.Where(b=>Math.Abs(b.y+b.h*.5-mark.Y)<14*z&&b.x<end+5&&b.x+b.w>mark.X+16*hx).ToArray();
            if(words.Length>1)continue;
            if(words.Length==1){
                var word=words[0];
                string text=word.text.Normalize(NormalizationForm.FormKC);
                if((word.x-mark.X)/hx is <20 or >32||(word.x+word.w-end)/hx is <12 or >25||
                   (text!=amount+","&&text!=amount+"·."))continue;
            }
            int stride=width+extra;
            var px=new byte[stride*height*4];
            picture.CopyPixels(new Int32Rect(left,top,stride,height),px,stride*4,0);
            int Light(int x,int y){
                int k=4*(y*stride+x);
                return Math.Min(px[k],Math.Min(px[k+1],px[k+2]));
            }
            int lo=width,hi=-1,runs=0;bool ink=false,unsafeEdge=false;
            for(int x=0;x<stride;x++){
                int n=0,first=height,last=-1;
                for(int j=0;j<height;j++)if(Light(x,j)>=73){
                    if(x<width&&(j==0||j==height-1))unsafeEdge=true;
                    first=Math.Min(first,j);last=j;
                    n++;
                }
                if(x>=width){if(last-first+1>=height*.4)unsafeEdge=true;continue;}
                if(n>0){lo=Math.Min(lo,x);hi=x;if(!ink)runs++;}
                ink=n>0;
            }
            double printed=(hi-lo+1)*1280d/w/hx;
            if(unsafeEdge||lo<2||hi>=width-2||runs!=(amount<10?1:2)||
               (amount<10?printed is <16 or >25:printed is <33 or >44))continue;
            found.Add((index,amount,rect,mark));
        }
        if(found.Count!=1)return prior;
        var hit=found[0];int sw=hit.Rect.Width,sh=hit.Rect.Height;
        var pixels=new byte[sw*sh*4];picture.CopyPixels(hit.Rect,pixels,sw*4,0);
        // Confirm the title on this card and require both isolated OCR
        // readings to agree with the font matches, including the digit count.
        int zoom=Math.Max(1,(int)Math.Round(50d/sh)),pitch=sw*zoom+60,rows=sh*zoom+28;
        int full=2*pitch+520;
        var sheet=Enumerable.Repeat((byte)255,full*rows).ToArray();
        StampTitle(picture,hit.Mark,hx,z,sheet,full,2*pitch,0);
        for(int j=0;j<sh*zoom;j++)for(int i=0;i<sw*zoom;i++){
            int k=4*(j/zoom*sw+i/zoom),at=(j+14)*full+i+24;
            int v=Math.Min(pixels[k],Math.Min(pixels[k+1],pixels[k+2]));
            sheet[at]=(byte)(255-Math.Clamp((v-45)*6,0,255));
            sheet[at+pitch]=(byte)(255-Math.Clamp((v-65)*6,0,255));
        }
        var grid=BitmapSource.Create(full,rows,96,96,PixelFormats.Gray8,null,sheet,full);grid.Freeze();
        Box[] read;
        try{read=await LocalVision.Read(grid).ConfigureAwait(false);}
        catch(Exception ex)when(ex is not OutOfMemoryException){return prior;}
        string expected=RelicNames.Fold(prior.Rows[hit.Index].Item.name);
        bool Title(int x)=>read.Any(b=>b.x>=x&&b.x+b.w<=x+260&&
            RelicNames.Fold(b.text).Replace('·','-').Replace('．','-')==expected);
        if(Catalog.Topic!="blackflow"||(!Title(2*pitch)&&!Title(2*pitch+260)))return prior;
        var prices=read.Where(b=>b.x<2*pitch).ToArray();
        if(prices.Length!=2||prices.Count(b=>b.x+b.w<pitch)!=1||prices.Count(b=>b.x>pitch&&b.x+b.w<2*pitch)!=1||
           prices.Any(b=>Digits(b.text,99)!=hit.Amount))return prior;
        var updated=prior.Rows.ToArray();
        updated[hit.Index]=updated[hit.Index] with{Price=hit.Amount};
        return prior with{Rows=updated};
    }
    // Re-read isolated amount ink and keep only agreement with a second
    // reading. Never overwrite a price or turn a sold row back into stock.
    // A stray punctuation box can begin a few pixels in the neighbouring
    // gutter. A complete page title and both local readings must agree.
    // Only the separator can disappear in one local reading.
    static Item? EdgeCaption(Box[] boxes,InkUnit mark,double hx,double z,string left,string right){
        double x=mark.End-193*hx,y=mark.Y-157.5*z;
        var strip=boxes.Where(b=>b.h is >=9 and <=33&&Math.Abs(b.y+b.h*.5-y)<10*z&&
            b.x>=x-9*hx&&b.x+b.w<=mark.End+9*hx).ToArray();
        if(strip.Length!=1||strip[0].x>=x||strip[0].text.Length is <6 or >25||
           strip[0].text[0] is not ('、' or '，'))return null;
        string Fold(string text)=>RelicNames.Fold(text).Replace('·','-').Replace('．','-');
        string full=Fold(strip[0].text[1..]),a=Fold(left),b=Fold(right);
        if(full.Count(c=>c=='-')!=1||full.StartsWith('-')||full.EndsWith('-')||
            a!=full&&b!=full||Identify(full) is not {type:"收藏品"} item||Fold(item.name)!=full)return null;
        string plain=full.Replace("-","");
        if((a==full?b:a)!=plain||plain.Length<4)return null;
        return Catalog.Items.Any(i=>i.id!=item.id&&Fold(i.name).Replace("-","")==plain)?null:item;
    }
    // Signs, clipped suffixes and neighbouring boxes are vetoes. A price
    // legend plus digits must be read as one complete token on this card.
    internal static bool QuoteAgrees(Box[] readings,int amount){
        if(readings.Length is <1 or >2||amount is <1 or >99)return false;
        var text="价格"+amount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return readings.Select(w=>(int)(w.x/190)).Distinct().Count()==readings.Length&&
            readings.All(w=>w.x>=0&&w.x<380&&w.x%190<40&&w.x%190+w.w>=99&&w.x%190+w.w<185&&
                w.y>=3&&w.y+w.h<=62&&w.text==text);
    }
    // The isolated Windows digit crops can both be blank. Only on a
    // previously listed one-band product with no full-page amount, make
    // one bounded check of the same pixels with their printed legend.
    static async Task<bool> CheckCardAmount(BitmapSource picture,Box[] boxes,
        InkUnit mark,Int32Rect field,int amount){
        if(mark.Dim||AdditionalInk(picture,field,false)!=amount||
           boxes.Any(b=>Math.Abs(b.y+b.h*.5-mark.Y)<16&&b.x<mark.End+7&&b.x+b.w>mark.X+16))return false;
        var labels=boxes.Where(b=>b.text=="价格"&&Math.Abs(b.x+b.w-mark.End)<5&&
            mark.Y-b.y-b.h*.5 is >=23 and <=34).ToArray();
        if(labels.Length!=1)return false;
        var sheet=Enumerable.Repeat((byte)255,380*65).ToArray();
        if(!StampQuote(picture,labels[0],field,sheet))return false;
        var line=BitmapSource.Create(380,65,96,96,PixelFormats.Gray8,null,sheet,380);
        line.Freeze();
        try{
            var readings=await LocalVision.Read(line).ConfigureAwait(false);
            return Catalog.Topic=="blackflow"&&QuoteAgrees(readings,amount);
        }catch(Exception ex)when(ex is not OutOfMemoryException){return false;}
    }
    // Restore reading context without inventing digits. Put the real price
    // legend from this card beside its own numeric field, with the baselines
    // aligned. Keep both thresholds independent of the expected amount.
    internal static bool StampQuote(BitmapSource pic,Box label,Int32Rect field,byte[] sheet){
        int w=pic.PixelWidth,h=pic.PixelHeight;
        int x=(int)Math.Floor(label.x*w/1280)-1,y=(int)Math.Floor(label.y*h/720)-1;
        int right=(int)Math.Ceiling((label.x+label.w)*w/1280)+1;
        int bottom=(int)Math.Ceiling((label.y+label.h)*h/720)+1;
        if(x<0||y<0||right>w||bottom>h||right-x<12||bottom-y<8||bottom>field.Y+3)return false;
        var tag=new Int32Rect(x,y,right-x,bottom-y);
        int pixels=(int)Math.Round(field.Width*42d/field.Height);
        if(pixels is <10 or >88)return false;
        void Draw(Int32Rect rect,int dx,int dy,int nx,int ny){
            int sw=rect.Width,sh=rect.Height;
            var px=new byte[4*sw*sh];pic.CopyPixels(rect,px,sw*4,0);
            for(int j=0;j<ny;j++)for(int i=0;i<nx;i++){
                int p=4*((int)((j+.5)*sh/ny)*sw+(int)((i+.5)*sw/nx));
                int v=Math.Min(px[p],Math.Min(px[p+1],px[p+2]));
                int at=(dy+j)*380+dx+i;
                sheet[at]=(byte)(255-Math.Clamp((v-66)*2,0,255));
                sheet[at+190]=(byte)(255-Math.Clamp((v-102)*2,0,255));
            }
        }
        Draw(tag,14,14,72,36);
        Draw(field,87,11,pixels,42);
        return true;
    }
    static async Task<Stall?> FinishShelf(BitmapSource picture,Box[] boxes,Stall? prior,
        List<Slot> raw,int? wallet,Func<string,string,double,double,Item?> icon,PhysicalShelf? scene){
        if(scene==null)return prior;
        int w=picture.PixelWidth,h=picture.PixelHeight;
        double hx=scene.Pitch/205.5,z=scene.Zoom;
        var slots=prior?.Rows.ToList()??new List<Slot>();
        var probes=new List<(Item? Product,string Caption,InkUnit Mark,int Amount,Int32Rect Field,bool Dim,bool Printed)>();
        foreach(var point in scene.Units){
            double right=point.End,y=point.Y-157.5*z;
            if(y<140||point.Y>613||point.Column==3&&point.Y>510)continue;
            if(point.Column==3&&point.Y>466&&!boxes.Any(b=>b.text.Contains("离开")&&
                b.y>point.Y+19*z&&b.x>1040))continue;
            var text=boxes.Where(f=>Math.Abs(f.y+f.h*.5-y)<11*z&&f.x>=right-193*hx&&
                f.x+f.w<=right+9*hx&&f.h is >=9 and <=33).OrderBy(f=>f.x);
            var name=string.Concat(text.Select(b=>b.text));
            name=name.Trim('、','，');
            if(name.Length>32||name.Contains("招募")||name.Contains("投资"))continue;
            var item=name.Length>=2?Identify(name):null;
            if(scene.Band is {} band&&(!band.TryGetValue(point,out var wanted)||item?.id!=wanted))continue;
            if(item!=null){
                if(item.type!="收藏品"||slots.Any(a=>a.Item.id==item.id&&(a.Sold||a.Price!=null))||
                    raw.Count(a=>a.Item.id==item.id)>1)continue;
                if(!slots.Any(a=>a.Item.id==item.id)&&RelicNames.Fold(item.name)!=name.Replace('·','-').Replace('．','-'))
                    item=null;
            }
            if(boxes.Any(b=>b.x+.5*b.w>right-191*hx&&b.x+.5*b.w<right+5&&
                b.y>y+32*z&&b.y<point.Y-23*z&&(b.text.Contains("售罄")||
                b.text.Contains("售完")||b.text.Contains("已售")||b.text.Contains("SOLD"))))continue;
            if(PriceRect(point,hx,z,w,h) is not {} rect)continue;
            int width=rect.Width,height=rect.Height;
            int? number;
            if(point.Dim){
                var buf=new byte[width*height*4];
                picture.CopyPixels(rect,buf,width*4,0);
                for(int i=0;i<buf.Length;i+=4){
                    byte value=(byte)Math.Min(255,Math.Min(buf[i],Math.Min(buf[i+1],buf[i+2]))*5/4);
                    buf[i]=buf[i+1]=buf[i+2]=value;buf[i+3]=255;
                }
                var dark=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,buf,4*width);
                number=TillDigits.Read(dark,new Int32Rect(0,0,width,height),2,true);
            }else number=TillDigits.Read(picture,rect,2);
            number??=AdditionalInk(picture,rect,point.Dim);
            if(number is not int digit||digit<=0||point.Dim&&digit<=wallet)continue;
            double extent=(right-point.X)/hx;
            if(digit<10?extent>52:extent<54)continue;
            var seen=boxes.Where(b=>Math.Abs(b.y+b.h*.5-point.Y)<14*z&&
                b.x<right+5&&b.x+b.w>point.X+18*hx&&b.h is >=10 and <=41).ToArray();
            if(seen.Length>1)continue;
            bool printed=false;
            if(seen.Length==1){
                var hit=seen[0];
                if(Math.Abs(hit.x+hit.w-right)>5)continue;
                bool plain=hit.x>=point.X+15*hx;
                if(plain){
                    if(!CheckInkWord(hit.text,digit,false))continue;
                    printed=Digits(hit.text,99)==digit;
                }else{
                    // OCR sometimes joins the currency icon with the price. The
                    // prefix must cover the icon, never an extra digit or minus.
                    if(Math.Abs(hit.x-point.X+14*hx)>9||!CheckInkWord(hit.text,digit,true))continue;
                    // The triangle outline is already verified independently.
                    // Only count the joined word when both digit positions,
                    // including the right edge, match a two-digit glyph run.
                    printed=digit>=10&&Math.Abs(hit.x+hit.w-right)<=3&&Math.Abs(hit.x-point.X+14*hx)<=6&&
                        hit.text.Length==3&&Digits(hit.text[1..],99)==digit;
                }
            }
            probes.Add((item,name,point,digit,rect,point.Dim,printed));
        }
        if(probes.Count is <1 or >8)return prior;
        const int pitch=160,step=65;
        int stride=probes.Any(p=>p.Product==null)?2*pitch+520:2*pitch;
        var sheet=new byte[probes.Count*step*stride];Array.Fill(sheet,(byte)255);
        for(int k=0;k<probes.Count;k++){
            if(probes[k].Product==null)StampTitle(picture,probes[k].Mark,hx,z,sheet,stride,2*pitch,k*step);
            var field=probes[k].Field;
            int sw=field.Width,sh=field.Height;
            var px=new byte[sw*sh*4];picture.CopyPixels(field,px,sw*4,0);
            double scale=42d/sh;
            int cols=(int)Math.Round(sw*scale);
            if(cols>pitch-24||cols<8)return prior;
            for(int i=0;i<cols;i++)for(int j=0;j<42;j++){
                int off=4*((int)((j+.5)/scale)*sw+Math.Min(sw-1,(int)((i+.5)/scale)));
                int v=Math.Min(px[off],Math.Min(px[off+1],px[off+2]));
                int at=(k*step+j+11)*stride+i+16;
                sheet[at]=(byte)(255-Math.Clamp((v-(probes[k].Dim?38:66))*(probes[k].Dim?4:2),0,255));
                sheet[at+pitch]=(byte)(255-Math.Clamp((v-(probes[k].Dim?51:102))*(probes[k].Dim?6:2),0,255));
            }
        }
        var grid=BitmapSource.Create(stride,step*probes.Count,96,96,PixelFormats.Gray8,null,sheet,stride);grid.Freeze();
        Box[] reads;
        try{reads=(await LocalVision.Read(grid).ConfigureAwait(false)).ToArray();}
        catch(Exception ex)when(ex is not OutOfMemoryException){return prior;}
        if(Catalog.Topic!="blackflow")return prior;
        for(int k=0;k<probes.Count;k++){
            var probe=probes[k];if(probe.Product!=null)continue;
            string Title(int x)=>string.Concat(reads.Where(b=>b.y>=k*step&&b.y+b.h<=(k+1)*step&&
                b.x>=x&&b.x+b.w<=x+260).OrderBy(b=>b.x).Select(b=>b.text));
            string left=Title(pitch*2),right=Title(pitch*2+260);
            var id=AgreeTitles(probe.Caption,left,right);
            if(id==null&&probe.Caption.Length==0&&probe.Printed&&scene.Band==null&&prior!=null&&
                !probe.Dim&&probe.Mark.Y<605&&BuyTabActive(picture))
                id=EdgeCaption(boxes,probe.Mark,hx,z,left,right);
            if(id==null&&probe.Caption.Length>=2&&left.Length>1&&right.Length>1){
                var ids=new[]{probe.Caption,left,right}.Select(Identify).OfType<Item>().DistinctBy(v=>v.id).ToArray();
                if(ids.Length<=1&&icon(probe.Caption,left+right,probe.Mark.End-88*hx,probe.Mark.Y-86*z) is {} hit&&
                    (ids.Length==0||hit.id==ids[0].id)){
                    string key=RelicNames.Fold(hit.name);
                    bool Similar(string s){
                        s=RelicNames.Fold(s).Replace('·','-').Replace('．','-');
                        if(s==key)return true;
                        // A beta OCR error is specific to this complete pair.
                        return key.EndsWith("Β")&&s.EndsWith("阝")&&s[..^1]==key[..^1];
                    }
                    if(Similar(probe.Caption)&&(Similar(left)||Similar(right)))id=hit;
                }
            }
            if(id==null||slots.Any(a=>a.Item.id==id.id&&(a.Sold||a.Price!=null))||
                raw.Count(a=>a.Item.id==id.id)>1)continue;
            probe.Product=id;probes[k]=probe;
        }
        int good=0;bool checkedQuote=false;
        for(int k=0;k<probes.Count;k++){
            var u=probes[k];if(u.Product==null||probes.Count(r=>r.Product?.id==u.Product.id)!=1)continue;
            var row=reads.Where(b=>b.x<pitch*2&&b.y>=k*step&&b.y+b.h<=(k+1)*step).ToArray();
            if(row.Length>2||row.GroupBy(b=>(int)(b.x/pitch)).Any(g=>g.Count()>1)||
                row.Any(b=>Digits(b.text,999)!=u.Amount))continue;
            if(!u.Printed&&row.Length<1){
                if(scene.Band==null||checkedQuote||u.Dim||
                    !slots.Any(s=>s.Item.id==u.Product.id&&!s.Sold&&s.Price==null))continue;
                checkedQuote=true;
                if(!await CheckCardAmount(picture,boxes,u.Mark,u.Field,u.Amount).ConfigureAwait(false))continue;
            }
            int index=slots.FindIndex(x=>x.Item.id==u.Product.id);
            if(index<0)slots.Add(new Slot(u.Product,u.Amount));
            else slots[index]=slots[index] with{Price=u.Amount};
            good++;
        }
        if(good==0||prior==null&&good<2)return prior;
        return new Stall(slots.ToArray(),wallet);
    }
    // A printed sold stamp is a shelf status, not a purchase receipt.
    // Locate its own complete title even when no bright prices survived.
    internal static Item? ConfirmOut(string page,string left,string right){
        if(page.Length is <2 or >18||left.Length>20||right.Length>20)return null;
        string Key(string s)=>RelicNames.Fold(s).Trim('、','，').Replace('·','-').Replace('．','-');
        string p=Key(page),a=Key(left),b=Key(right);
        if(p.Length<2||p.Contains("招募")||p.Contains("投资"))return null;
        if(Identify(p) is {} id&&id.type=="收藏品"&&Key(id.name)==p&&(a==p||b==p)&&
           new[]{a,b}.All(x=>Identify(x) is not {} alt||id.id==alt.id))return id;
        if(a!=b||a.Length<3||Identify(a) is not {} hit||hit.type!="收藏品"||Key(hit.name)!=a||
           Identify(p) is {} other&&other.id!=hit.id)return null;
        bool partial=p.Length>=3&&(p.Length+1==a.Length&&a.EndsWith(p,StringComparison.Ordinal)||
            p.Length==a.Length&&p.Where((v,i)=>v!=a[i]).Count()==1);
        return partial?hit:null;
    }
    // Use the system Chinese character map only to reconcile complete item
    // captions. Never let a spelling conversion override an existing item ID.
    [System.Runtime.InteropServices.DllImport("kernel32.dll",ExactSpelling=true,
        CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int LCMapStringEx(string locale,uint flags,string src,int count,
        [System.Runtime.InteropServices.Out] char[] dest,int max,IntPtr version,IntPtr reserved,IntPtr handle);
    internal static string StampScript(string s){
        if(s.Length is <3 or >20)return s;
        var dst=new char[s.Length];
        const uint simplified=0x02000000;
        return LCMapStringEx("zh-CN",simplified,s,s.Length,dst,dst.Length,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)==s.Length
            ?new string(dst):s;
    }
    // Recover only a full catalog title directly above a printed 售罄 stamp.
    // Separate transformations of one photo are consistency checks, not sales.
    const int MinFaintTitle=4;
    internal static bool NeedsFaintViews(string caption)=>Identify(caption) is not {type:"收藏品"} product||
        product.name.Length>=MinFaintTitle||caption!=product.name;
    internal static Item? FaintStamp(string caption,string[] normal,string[] small)=>ReadStamp(caption,normal,small,false);
    static Item? ReadStamp(string caption,string[] normal,string[] small,bool review){
        if(Catalog.Topic!="blackflow"||normal.Length!=3||small.Length!=3)return null;
        static string Key(string s)=>RelicNames.Fold(s).Trim('、','，','\'','\u2018','\u2019','．').Replace('·','-').Replace('．','-');
        var raw=small.Concat(normal).Append(caption).Select(Key).ToArray();
        var text=raw.Select(StampScript).ToArray();
        if(text.Any(s=>s.Length>20||s.Contains("招募")||s.Contains("投资")||s.Contains("投資")||
            s.Contains("价格")||s.Contains("價格")||s.Contains("确认")||s.Contains("出售")||s.Contains("刷新")||
            s.Contains("提取")||s.Contains("余额不足")||s.Contains("数量不足")))return null;
        Item? match=null;
        foreach(string s in raw.Concat(text).Concat(normal).Distinct()){
            if(s.Length<2||Identify(s) is not {} item)continue;
            if(item.type!="收藏品"||match!=null&&match.id!=item.id)return null;
            match=item;
        }
        if(match==null)return null;
        // A full name on a smaller crop can contradict an otherwise valid
        // regular read. Check every resolved ID before either path accepts it.
        var direct=ConfirmOut(caption,normal[1],normal[2])??ConfirmOut(caption,normal[0],normal[1])
            ??ConfirmOut(caption,normal[0],normal[2]);
        if(direct!=null)return direct.id==match.id?direct:null;
        string name=Key(match.name),p=text[^1];
        if(name.Length<MinFaintTitle||name.Length>16||Identify(name)?.id!=match.id)return null;
        if(review&&ReviewedStamp(name,p,text))return match;
        int full=text.Take(3).Count(s=>s==name);
        if(full<2)return null;
        if(p.Length==0)return text.Take(6).Count(s=>s==name)>=3?match:null;
        if(ConfirmOut(p,name,name)?.id==match.id)return match;
        // Two missing strokes/characters can break long titles. Keep both ends,
        // require a third complete read and reject any competing catalog ID.
        if(text.Take(6).Count(s=>s==name)<3||p.Length<4||name.Length<5||
           p[0]!=name[0]||p[^1]!=name[^1])return null;
        int j=0;
        foreach(char c in name)if(j<p.Length&&p[j]==c)j++;
        if(j==p.Length&&name.Length-p.Length<=2)return match;
        int left=0,right=0,limit=Math.Min(name.Length,p.Length);
        while(left<limit&&name[left]==p[left])left++;
        while(left+right<limit&&name[^(right+1)]==p[^(right+1)])right++;
        return left>=2&&right>=2&&left+right==name.Length-1&&p.Length==name.Length+1?match:null;
    }
    // If no header survived on the full screen, don't reconstruct a stamp
    // across a visible price. Use independent X/Y limits for narrow cards.
    internal static bool StampHasPrice(Box[] boxes,double x,double y)=>boxes.Any(b=>
        (b.text is "价格" or "價格")&&b.x+b.w*.5-x is >=45 and <=88&&b.y+b.h*.5-y is >=32 and <=58||
        b.x+b.w-x is >=65 and <=97&&b.y+b.h*.5-y is >=57 and <=90&&Digits(b.text,99)>0);
    // The full frame may omit one character in a dim title. Reuse both sets
    // of crops of the very same printed stamp, never a nearby frame or price.
    internal static bool ReviewedStamp(string name,string page,string[] text){
        if(text.Length!=7||name.Length is <4 or >16||page.Length<3||
           name.Contains('-')||page[0]!=name[0]||
           text.Take(3).All(x=>x!=name)||text.Skip(3).Take(3).All(x=>x!=name)||
           text.Take(6).Count(x=>x==name)<3)return false;
        if(page==name)return true;
        if(page.Length!=name.Length-1||!name.All(c=>c is >=(char)0x4e00 and <=(char)0x9fff))return false;
        bool Fits(string title){
            if(title.Length!=page.Length+1)return false;
            for(int i=1;i<title.Length;i++)if(title.Remove(i,1)==page)return true;
            return false;
        }
        if(!Fits(name))return false;
        // Refuse a competing full title, part, tiered family or another
        // title that collapses to the same visible string.
        foreach(var item in Catalog.Items){
            string label=RelicNames.Fold(item.name);
            if(label==name)continue;
            if(label==page||label.StartsWith(name+"-",StringComparison.Ordinal)||Fits(label))return false;
        }
        return true;
    }
    static async Task<Stall?> FinishOut(BitmapSource picture,Box[] boxes,Stall? prior,int? wallet,bool pairedRow=false){
        if(prior is {Detail:true} or {Mechanic:not null}||picture.PixelWidth>2048||picture.PixelHeight>1200)return prior;
        var marks=boxes.Where(b=>b.text=="售罄"&&b.w is >=35 and <=52&&b.h is >=16 and <=28
            &&b.x is >=451 and <=1137&&b.y is >=162 and <=625).ToArray();
        if(marks.Length is <1 or >10)return prior;
        const int step=65,stride=780;
        // Width of the stamp and width of a card scale together even when
        // the wallet and purchase tabs remain at their original positions.
        double scale=Math.Clamp(marks.Select(t=>t.w/44.5).OrderBy(v=>v).ElementAt(marks.Length/2),.87,1.015);
        var hits=new List<(string Page,double X,double Y)>();
        foreach(var b in marks){
            double x=b.x+b.w*.5,y=b.y+b.h*.5;
            if(x>1030&&y>496||marks.Count(c=>Math.Abs(c.x+c.w*.5-x)<90&&Math.Abs(c.y+c.h*.5-y)<90)!=1)continue;
            var title=boxes.Where(c=>c.x>=x-95&&c.x+c.w<=x+94&&c.h is >=10 and <=31&&
                y-c.y-c.h*.5 is >=65 and <=91).OrderBy(c=>c.x).ToArray();
            if(title.Length==0){
                if(pairedRow)continue;
                double guess=y-81.5*scale;
                if(guess>=146&&guess<=512&&!StampHasPrice(boxes,x,y)&&!boxes.Any(q=>Math.Abs(q.y+q.h*.5-guess)<17&&
                    q.x<=x+85*scale&&q.x+q.w>=x-85*scale))hits.Add(("",x,guess));
                continue;
            }
            if(title.Length>3||title[0].x>x-44||
                title.Any(c=>Math.Abs(c.y+c.h*.5-title[0].y-title[0].h*.5)>4))continue;
            string label=string.Concat(title.Select(c=>c.text)).Trim('，','、');
            if(label.Length is <2 or >18||label.Contains("招募")||label.Contains("投资"))continue;
            if(Identify(label) is {} item&&(item.type!="收藏品"||
                prior?.Rows.Any(a=>a.Item.id==item.id&&(a.Sold||a.Price!=null))==true))continue;
            if(pairedRow&&(title.Length!=1||title[0].h is <13 or >21||x-title[0].x is <50 or >83))continue;
            hits.Add((label,x,title[0].y+title[0].h*.5));
        }
        if(hits.Count<1)return prior;
        // A full, short catalog title has no supplemental acceptance path.
        // Appending unused crops changes Windows OCR segmentation even on
        // the first row. Preserve the usual page exactly in this case.
        int rowsToRead=pairedRow||hits.Any(h=>NeedsFaintViews(h.Page))?2*hits.Count:hits.Count;
        var page=new byte[rowsToRead*step*stride];Array.Fill(page,(byte)255);
        for(int row=0;row<rowsToRead;row++){
            bool tight=row>=hits.Count;
            int k=row%hits.Count;
            int w=picture.PixelWidth,h=picture.PixelHeight;
            // On the taller layout the previous row's currency touches the
            // first character. Sample the actual caption, excluding that row.
            int above=pairedRow?8:16,span=pairedRow?18:32;
            int dx=(int)Math.Floor((hits[k].X-(tight?88*scale:86))*w/1280),dy=(int)Math.Floor((hits[k].Y-above)*h/720);
            int sw=(int)Math.Round((tight?176*scale:169)*w/1280d),sh=(int)Math.Round(span*h/720d);
            if(dx<0||dy<0||dx+sw>w||dy+sh>h)continue;
            var buf=new byte[sw*sh*4];
            picture.CopyPixels(new Int32Rect(dx,dy,sw,sh),buf,sw*4,0);
            for(int pass=0;pass<3;pass++){
                int wide=pairedRow?(tight?(pass==0?156:pass==1?185:228):(pass==0?170:pass==1?216:240)):
                    tight?(pass==0?188:pass==1?151:200):(int)((pass==2?44:38)*sw/(double)sh);
                int high=tight||pairedRow?(int)Math.Round(wide*sh/(double)sw):pass==2?44:38;
                if(wide>240||high>53)continue;
                for(int j=0;j<high;j++)for(int i=0;i<wide;i++){
                    double x=Math.Clamp((i+.5)*sw/wide-.5,0,sw-1d);
                    double y=Math.Clamp((j+.5)*sh/high-.5,0,sh-1d);
                    int a=(int)x,b=Math.Min(sw-1,a+1),c=(int)y,d=Math.Min(sh-1,c+1);
                    double V(int u,int v){
                        int offset=(v*sw+u)*4;
                        if(pairedRow)return Math.Min(buf[offset],Math.Min(buf[offset+1],buf[offset+2]));
                        if(tight&&pass==2)return Math.Min(buf[offset+1],(buf[offset]+buf[offset+1]+buf[offset+2])/3d);
                        return pass==2?buf[offset+1]:Math.Min(buf[offset],Math.Min(buf[offset+1],buf[offset+2]));
                    }
                    double val=(1-y+c)*((1-x+a)*V(a,c)+(x-a)*V(b,c))+(y-c)*((1-x+a)*V(a,d)+(x-a)*V(b,d));
                    int at=(row*step+j+10)*stride+pass*260+i+12;
                    if(pairedRow){
                        int low=tight?48:34;
                        page[at]=(byte)(255-Math.Clamp((val-low)*(pass==0?2.4:pass==1?3.8:5.1),0,255));
                        continue;
                    }
                    if(tight){
                        int floor=pass==0?31:pass==1?34:29;
                        page[at]=(byte)(255-Math.Clamp((val-floor)*(pass==0?6:pass==1?5:4.5),0,255));
                        continue;
                    }
                    page[at]=(byte)(255-Math.Clamp((val-(pass==0?36:pass==1?33:35))*(pass==0?1.5:5.2),0,255));
                }
            }
        }
        var grid=BitmapSource.Create(stride,rowsToRead*step,96,96,PixelFormats.Gray8,null,page,stride);grid.Freeze();
        Box[] reads;
        try{reads=(await LocalVision.Read(grid).ConfigureAwait(false)).ToArray();}
        catch(Exception ex)when(ex is not OutOfMemoryException){return prior;}
        if(Catalog.Topic!="blackflow")return prior;
        bool review=!pairedRow&&prior!=null&&prior.Rows.Any(r=>!r.Sold&&r.Price is >0)&&BuyTabActive(picture);
        var accepted=new List<Item>();
        for(int k=0;k<hits.Count;k++){
            string Header(int x,int row)=>string.Concat(reads.Where(b=>b.y>=row*step&&b.y+b.h<=(row+1)*step&&
                b.x>=x&&b.x+b.w<=x+260).OrderBy(b=>b.x).Select(b=>b.text));
            var a=Header(0,k);var b=Header(260,k);var c=Header(520,k);
            int next=k+hits.Count;
            // A shifted neighbouring caption does not occupy the printed
            // left margin. Require two local views to retain that margin.
            bool Aligned(int x,int width)=>reads.Any(q=>q.y>=next*step&&q.y+q.h<=(next+1)*step&&
                q.x>=x&&q.x<=x+12+.28*width&&q.x+q.w<=x+260&&q.text.Length>=2);
            if(hits[k].Page.Length==0&&
               (Aligned(0,188)?1:0)+(Aligned(260,151)?1:0)+(Aligned(520,200)?1:0)<2)continue;
            var hit=ReadStamp(hits[k].Page,new[]{a,b,c},new[]{Header(0,next),Header(260,next),Header(520,next)},review&&hits[k].Page.Length>=3);
            if(hit!=null)accepted.Add(hit);
        }
        var rows=prior?.Rows.ToList()??new List<Slot>();int count=0;
        foreach(var item in accepted){
            if(accepted.Count(i=>i.id==item.id)!=1||rows.Any(a=>a.Item.id==item.id&&(a.Sold||a.Price!=null)))continue;
            int i=rows.FindIndex(v=>v.Item.id==item.id);
            if(i<0)rows.Add(new Slot(item,null,true));
            else rows[i]=rows[i] with{Sold=true};
            count++;
        }
        if(prior==null)return count>=2&&marks.Length>=3?new Stall(rows.ToArray(),wallet):null;
        return count>0?prior with{Rows=rows.ToArray()}:prior;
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
    internal static BitmapSource? CenterField(BitmapSource src)=>CenterField(src,out _);
    internal static int? SymmetricInset(BitmapSource src){
        int h=src.PixelHeight,w=src.PixelWidth;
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
        return (int)Math.Round((top+bottom)*.0025*h);
    }
    static BitmapSource? CenterField(BitmapSource src,out Int32Rect visible){
        visible=default;
        int w=src.PixelWidth,h=src.PixelHeight;
        if(SymmetricInset(src) is not int y0)return null;
        int span=h-2*y0,width=(int)Math.Round(span*16/9d);
        if(span<360||width>w||w/(double)span>2.52)return null;
        visible=new Int32Rect((w-width)/2,y0,width,span);
        var cut=new CroppedBitmap(src,visible);cut.Freeze();
        BitmapSource viewport=cut;
        if(span<720){viewport=new TransformedBitmap(cut,new ScaleTransform(1280.0/width,720.0/span));viewport.Freeze();}
        return viewport;
    }
    // Merchant shelves use a centered sixteen-by-nine field on wider Sui / Blackflow
    // windows. Ignore dark letterbox bands only when both edges agree.
    // HUD currency can lie outside this centered field. Never borrow it from
    // the investment panel or the counter next to it.
    static async Task<Stall?> CenteredShelf(BitmapSource src,Box[] words){
        bool forest=Catalog.Topic=="blackflow";
        bool Block(Box b,int h)=>b.text.Contains("目标生命")&&(!forest||(b.y+b.h*.5)>.11*h);
        if(!(Catalog.Sui||forest)||src.PixelWidth<800||src.PixelHeight<390||
           src.PixelWidth/(double)src.PixelHeight is <1.9 or >2.45||words.Length<5)return null;
        if(words.Any(b=>Block(b,src.PixelHeight)||b.text.Contains("确认出售")||b.text.Contains("确认交换")||
           b.text.Contains("刷新商品")||b.text.Contains("已领取")||b.text.Contains("先离开")))return null;
        if(!words.Any(b=>b.text.Contains("投资")||b.text.Contains("购买")||b.text.Contains("坎诺特")||
            b.text.Contains("价格")||b.text.Contains("刷新")||b.text.Contains("离开")))return null;
        try{
            var viewport=CenterField(src,out var region);
            if(viewport==null)return null;
            var local=await LocalVision.Read(viewport).ConfigureAwait(false);
            if(local.Any(b=>Block(b,viewport.PixelHeight)||b.text.Contains("刷新商品")||b.text.Contains("确认交换")))return null;
            var printed=forest?words.Select(b=>new Box(RelicNames.Fold(b.text),
                (b.x-region.X)*1280d/region.Width,(b.y-region.Y)*720d/region.Height,
                b.w*1280d/region.Width,b.h*720d/region.Height)).ToArray():Array.Empty<Box>();
            if(forest&&printed.Any(z=>z.y>100&&
                (z.text.Contains("确认刷新")||z.text.Contains("想要出售")||z.text.Contains("余额提取")||
                z.text.Contains("提取余额")||z.text.Contains("确认投资")||z.text.Contains("确认提取"))))return null;
            var screen=await ReadCore(viewport,local,printed).ConfigureAwait(false);
            if(forest&&screen==null&&printed.Any(b=>b.text.Contains("是否")||b.text.Contains("购买"))){
                var rescue=ConfirmWide(viewport,printed,local);
                if(rescue!=null)screen=rescue;
            }
            if(screen==null)return null;
            if(screen.Detail){
                if(screen.Rows.Length!=1||screen.Rows[0].Price==null||screen.ButtonUnknown)return null;
            }else if(screen.Rows.Count(i=>i.Price!=null)<2||
                !local.Any(b=>b.text.Contains("投资")||b.text.Contains("坎诺特")))return null;
            return screen with{Money=null};
        }catch(Exception e)when(e is not OutOfMemoryException){return null;}
    }
    // A wide shop can split the title or "purchase" into several boxes after
    // resampling. Require the same amount on the original and centered views,
    // plus a full prompt, exact item title, active button and local currency icon.
    // This is a pending dialog. It cannot set a balance or record an acquisition.
    static Stall? ConfirmWide(BitmapSource view,Box[] a,Box[] local){
        if(Catalog.Topic!="blackflow"||view.PixelWidth>2560||view.PixelHeight>1440)return null;
        int w=view.PixelWidth,h=view.PixelHeight;
        var b=local.Select(v=>new Box(RelicNames.Fold(v.text),v.x*1280d/w,v.y*720d/h,v.w*1280d/w,v.h*720d/h)).ToArray();
        static string Line(Box[] line,int left,int right,int top,int bottom)=>
            string.Concat(line.Where(t=>t.h is >=9 and <=46&&t.x+t.w*.5>=left&&t.x+t.w*.5<=right&&
               t.y+t.h*.5>=top&&t.y+t.h*.5<=bottom).OrderBy(t=>t.x).Select(t=>t.text));
        var together=a.Concat(b).ToArray();
        if(!together.Any(t=>t.x<350&&t.y>340&&t.text.Contains("坎诺特")))return null;
        var ca=PurchaseMessage(a);var cb=PurchaseMessage(b);
        if(ca.Blocked||cb.Blocked||!ca.Confirm&&!cb.Confirm)return null;
        foreach(var set in new[]{a,b}){
            var text=string.Concat(set.Where(t=>t.y>=110&&t.y<575).OrderBy(t=>t.y).Select(t=>t.text));
            if(new[]{"不足","价格","投资","提取","售罄","刷新","出售","交换","已领取","赠送"}.Any(text.Contains))return null;
        }
        var heads=new[]{Line(a,472,870,141,222),Line(b,472,870,141,222)};
        var items=heads.Select(Identify).OfType<Item>().DistinctBy(t=>t.id).ToArray();
        if(items.Length!=1)return null;
        var item=items[0];string exact=RelicNames.Fold(item.name);
        if(exact.Length<2||!heads.Contains(exact))return null;
        var prompts=new[]{Line(a,470,1120,412,464),Line(b,470,1120,412,464)};
        int? value=null;bool named=false;
        foreach(var raw in prompts){
            var q=Regex.Match(raw,@"^是否消耗?[厶△▲A]?([0-9]{1,3})(购?买)([^？?]+)[？?]$");
            if(!q.Success||Digits(q.Groups[1].Value,999) is not int amount||amount<=0||
               value!=null&&amount!=value)return null;
            value=amount;
            string label=q.Groups[3].Value;
            if(label==exact&&q.Groups[2].Value=="购买")named=true;
            else if(Identify(label) is {} other&&other.id!=item.id)return null;
        }
        if(!named||!value.HasValue)return null;
        var pixels=new FormatConvertedBitmap(view,PixelFormats.Bgra32,null,0);
        int x=w*643/1280,y=h*411/720,cols=w*243/1280,rows=h*55/720;
        var ink=new byte[cols*rows*4];
        pixels.CopyPixels(new Int32Rect(x,y,cols,rows),ink,cols*4,0);
        int l=cols,r=0,t0=rows,f=0,count=0;
        for(int i=0;i<cols*rows;i++)if(Teal(ink,i*4)){
            int xx=i%cols,yy=i/cols;
            l=Math.Min(l,xx);r=Math.Max(r,xx);t0=Math.Min(t0,yy);f=Math.Max(f,yy);count++;
        }
        if(count<12)return null;
        int ht=f-t0+1,n=0;
        // The digits next to the triangle share its color. Isolate the first
        // contiguous component before measuring the base-heavy silhouette.
        for(int i=l;i<=r;i++){
            bool hit=false;
            for(int j=t0;j<=f;j++)if(Teal(ink,4*(j*cols+i))){hit=true;break;}
            if(!hit){r=i-1;break;}
        }
        if((r-l+1)*1280d/w is <16 or >33||ht*720d/h is <15 or >34)return null;
        long sum=0;
        for(int j=t0;j<=f;j++)for(int i=l;i<=r;i++)
            if(Teal(ink,4*(j*cols+i))){n++;sum+=j-t0;}
        if(n<(r-l+1)*ht*.22||n>(r-l+1)*ht*.83||sum<n*(ht-1)*.52)return null;
        return new Stall(new[]{new Slot(item,value)},null,true);
    }
    // On a regular rack the green purchase switch can slide in while the
    // seller page is still fading out. A counteroffer can also linger over a
    // readable rack. Neither image is a fresh quote.
    static bool ChangingOffer(BitmapSource pic){
        int w=pic.PixelWidth,h=pic.PixelHeight;
        if(w<800||h<430||Math.Abs(w/(double)h-16d/9)>.055)return false;
        if(pic.Format!=PixelFormats.Bgra32&&pic.Format!=PixelFormats.Pbgra32&&pic.Format!=PixelFormats.Bgr32){
            pic=new FormatConvertedBitmap(pic,PixelFormats.Bgra32,null,0);pic.Freeze();
        }
        // Use the same reference canvas as ReadCore. Only copy the switch
        // and confirmation button, even for high-resolution game windows.
        byte[] Block(int left,int top,int width,int height){
            int X(int x)=>x*w/1280;
            int Y(int y)=>y*h/720;
            int sw=X(left+width)-X(left)+1,sh=Y(top+height)-Y(top)+1;
            var src=new byte[checked(sw*sh*4)];
            pic.CopyPixels(new Int32Rect(X(left),Y(top),sw,sh),src,sw*4,0);
            var view=new byte[width*height*4];
            for(int y=0;y<height;y++){
                int row=(Y(top+y)-Y(top))*sw;
                for(int x=0;x<width;x++){
                    int a=(row+X(left+x)-X(left))*4,b=(y*width+x)*4;
                    view[b]=src[a];view[b+1]=src[a+1];view[b+2]=src[a+2];
                }
            }
            return view;
        }
        var tab=Block(962,122,93,28);
        int neutral=0,mint=0;
        for(int k=0;k<tab.Length;k+=4){
            int x=k/4%93,b=tab[k],g=tab[k+1],r=tab[k+2];
            if(x<13&&g is >=74 and <=190&&Math.Abs(r-g)<16&&Math.Abs(b-g)<16)neutral++;
            if(x>=40&&g>=54&&g-r>15&&g-b>2)mint++;
        }
        if(neutral>=126&&mint>=500)return true;
        // The translucent panels can overlap while leaving the bottom bar
        // intact. Verify the dimmed purchase tab AND the other pane's
        // floating switch above the seller tab. Darkness alone is unsafe.
        int white=0;
        for(int k=0;k<tab.Length;k+=4)
            if(tab[k]>190&&tab[k+1]>190&&tab[k+2]>190)white++;
        if(white<65&&mint>120){
            var menu=Block(1150,104,85,10);
            int track=0,knob=0;
            for(int k=0;k<menu.Length;k+=4){
                int x=k/4%85;
                int low=Math.Min(menu[k],Math.Min(menu[k+1],menu[k+2]));
                int high=Math.Max(menu[k],Math.Max(menu[k+1],menu[k+2]));
                if(high-low>=18||low<=45)continue;
                track++;
                if(x<42&&low>84)knob++;
            }
            if(track>520&&knob>60)return true;
        }
        // Both long cyan edges, opposite polarity and matching separation
        // are required. One teal price strip cannot veto the full shelf.
        var p=Block(668,454,318,75);
        int[] topEdge=new int[72],bottomEdge=new int[72];
        for(int y=0;y<72;y++)for(int x=0;x<318;x++){
            int a=(y*318+x)*4,n=a+3*318*4;
            int g=p[n+1]-p[a+1],b=p[n]-p[a],r=p[n+2]-p[a+2];
            if(g>=9&&b>=7&&r<=g-5)topEdge[y]++;
            if(g<=-9&&b<=-7&&r>=g+5)bottomEdge[y]++;
        }
        for(int y=4;y<24;y++)if(topEdge[y]>=148)
            for(int j=y+46;j<Math.Min(y+56,bottomEdge.Length);j++)
                if(bottomEdge[j]>=148)return true;
        return false;
    }
    // This evidence comes from a second reading of the SAME bitmap. Never
    // carry a stamp or an amount across frames, even if the shelf looks alike.
    static Stall CheckRackMarks(Stall current,Stall extra,bool covered){
        if(current is not {Detail:false,Short:false,ButtonUnknown:false,Mechanic:null,Confirmation:null,SellNotice:null,TabObscured:false}||
           extra is not {Detail:false,Short:false,ButtonUnknown:false,Mechanic:null,Confirmation:null,SellNotice:null}||
           extra.TabObscured&&!covered||current.PendingLabels.Length>0||
           extra.MaskedOffers.Length>0||!extra.TabObscured&&extra.PendingLabels.Length!=0||
           current.ShownCount>12||extra.ShownCount>12)return current;
        var main=current.Rows.Concat(current.RedLabels).Concat(current.MaskedOffers).ToArray();
        var other=extra.Rows.Concat(extra.RedLabels).Concat(extra.PendingLabels).ToArray();
        if(main.Select(x=>x.Item.id).Distinct().Count()!=main.Length||
           other.Select(x=>x.Item.id).Distinct().Count()!=other.Length)return current;
        int agree=0,unpricedRed=0;
        foreach(var card in other){
            var old=main.FirstOrDefault(x=>x.Item.id==card.Item.id);
            if(old==null)continue;
            if(card.Sold){
                if(card.Price!=null||old.Price!=null||current.RedLabels.Contains(old))return current;
                continue;
            }
            if(old.Sold||current.RedLabels.Contains(old)!=extra.RedLabels.Contains(card)||
               card.Price is not (>0 and <=99))return current;
            if(old.Price==null){
                if(current.RedLabels.Contains(old))unpricedRed++;
                continue;
            }
            if(old.Price!=card.Price)return current;
            agree++;
        }
        // Alternate tray geometry is independently anchored to the buy
        // switch. Keep original decisions, including vetoes. Only fill an
        // empty price for the exact same, twice verified named offer.
        if(extra.RaisedShelf&&!covered&&!extra.TabObscured){
            var confirmed=extra.Rows.Where(r=>!r.Sold&&r.Price is >0 and <100&&
                current.Rows.Any(v=>!v.Sold&&v.Item.id==r.Item.id)).ToArray();
            if(confirmed.Length>=2){
                Slot Fill(Slot r)=>r.Sold||r.Price!=null?r:
                    confirmed.FirstOrDefault(v=>v.Item.id==r.Item.id)??r;
                return current with{Rows=current.Rows.Select(Fill).ToArray()};
            }
        }
        // With only one readable price on a dim shelf also require two
        // independent title + red-tray agreements. A new price is not an anchor.
        if(agree<2&&!(agree==1&&unpricedRed>=2))return current;
        if(covered){
            // Recover only a missing amount in the check-only panel.
            // This runs immediately before conversion to PendingLabels.
            if(!extra.TabObscured||extra.PendingLabels.Length==0)return current;
            Slot Check(Slot old){
                if(old.Sold||old.Price!=null)return old;
                return extra.PendingLabels.SingleOrDefault(x=>!x.Sold&&x.Item.id==old.Item.id&&
                    x.Price is >0 and <=99)??old;
            }
            return current with{Rows=current.Rows.Select(Check).ToArray()};
        }
        bool UniqueEdition(Slot stamp){
            string family=SarkazVendor.EditionStem(stamp.Item.name);
            return !main.Concat(other).Any(x=>x.Item.id!=stamp.Item.id&&
                SarkazVendor.EditionStem(x.Item.name)==family);
        }
        var stamps=extra.Rows.Where(x=>x.Sold&&x.Price==null&&
            !main.Any(y=>y.Item.id==x.Item.id&&y.Sold)&&UniqueEdition(x)).ToArray();
        if(stamps.Length==0)return current;
        bool Replaced(Slot old)=>stamps.Any(x=>x.Item.id==old.Item.id);
        var merged=current with{
            Rows=current.Rows.Where(x=>!Replaced(x)).Concat(stamps).ToArray(),
            MaskedOffers=current.MaskedOffers.Where(x=>!Replaced(x)).ToArray()
        };
        return merged.ShownCount<=12?merged:current;
    }
    // The grey button is taller than its text. Where the bottom or top of
    // the button barely clips the price, require the flat grey pad itself.
    static bool ExitPad(BitmapSource picture,double x,double y,double center){
        if(Math.Abs(y-center)>65||x<0||x>1240)return false;
        double py=y+Math.Clamp(center-y,-11,11);
        int w=picture.PixelWidth,h=picture.PixelHeight;
        if(py<3||py>717)return false;
        int left=(int)(x*w/1280),top=(int)((py-2)*h/720);
        int width=Math.Max(1,(int)(35*w/1280)),height=Math.Max(1,(int)(4*h/720));
        if(left+width>w||top+height>h||
           (picture.Format!=PixelFormats.Bgra32&&picture.Format!=PixelFormats.Pbgra32&&picture.Format!=PixelFormats.Bgr32))return false;
        var bytes=new byte[width*height*4];
        picture.CopyPixels(new Int32Rect(left,top,width,height),bytes,width*4,0);
        int grey=0;
        for(int i=0;i<bytes.Length;i+=4)
            if(bytes[i] is >=42 and <=56&&Math.Abs(bytes[i]-bytes[i+1])<=4&&Math.Abs(bytes[i+1]-bytes[i+2])<=4)grey++;
        return 5*grey>=4*width*height;
    }
    static async Task<Stall?> ReadWide(CroppedBitmap viewport,Box[] words,Box[] local){
        var rack=SarkazVendor.LetterboxRack(viewport,words,local);
        bool original=rack!=null;
        rack??=await SarkazVendor.StampRack(viewport,words,local).ConfigureAwait(false);
        if(rack==null)return null;
        LiveFrameDeadline.CheckActive();
        var tags=original?await LocalVision.Read(rack).ConfigureAwait(false):
            await SarkazVendor.ReadStrip(rack).ConfigureAwait(false);
        LiveFrameDeadline.CheckActive();
        if(tags==null)return null;
        var pending=Array.Empty<Slot>();
        var red=Array.Empty<Slot>();
        Stall? alt=null;
        if(original&&SarkazVendor.RackLabels(tags)){
            alt=await ReadShelf(rack,tags).ConfigureAwait(false);
            LiveFrameDeadline.CheckActive();
            if(alt is not {Detail:false,Trading:false,Mechanic:null,Confirmation:null,SellNotice:null})return null;
            pending=alt.PendingLabels.Concat(alt.Rows).Where(t=>!t.Sold&&t.Price is >0 and <=99).ToArray();
            red=alt.RedLabels.Where(t=>!t.Sold&&t.Price is >0 and <=99).ToArray();
            int n=pending.Length+red.Length;
            if(n>12||pending.Concat(red).Select(t=>t.Item.id).Distinct().Count()!=n)return null;
        }
        var sold=Array.Empty<Slot>();
        if(!ChangingOffer(rack)&&alt is not {RaisedShelf:true} and not {TabObscured:true}){
            var stamps=SarkazVendor.WideStamps(rack,tags);
            var blocked=(alt?.PendingLabels??Array.Empty<Slot>()).Concat(alt?.RedLabels??Array.Empty<Slot>())
                .Concat(alt?.MaskedOffers??Array.Empty<Slot>())
                .Concat(alt?.Rows.Where(s=>!s.Sold)??Array.Empty<Slot>()).Select(s=>s.Item.id).ToHashSet();
            stamps=stamps.Where(s=>!blocked.Contains(s.Item.id)).ToArray();
            if(stamps.Length+pending.Length+red.Length<=12)sold=stamps;
        }
        if(pending.Length+red.Length+sold.Length==0)return null;
        return new Stall(sold,null){Framed=true,TabObscured=true,PendingLabels=pending,RedLabels=red};
    }
    internal static async Task<Stall?> Read(BitmapSource picture,Box[] words){
        if(SarkazVendor.RefreshOverlay(picture,words) is {} refreshing)return refreshing;
        if(SarkazVendor.FramedShelf(picture,words) is CroppedBitmap viewport){
            if(SarkazVendor.TradeOverlay(words,picture.PixelWidth,picture.PixelHeight) is {} question)return question;
            if(SarkazVendor.LayerChange(viewport))
                return new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · 画面切换中，请等待货架稳定"};
            // A recording can be delayed or have a clipped HUD. Show the
            // observed tags only; it must not start a live trade or a wallet.
            var local=await LocalVision.Read(viewport).ConfigureAwait(false);
            LiveFrameDeadline.CheckActive();
            Stall Review(Stall display,Stall? shelf)=>!local.Any(b=>b.text=="售罄")||ChangingOffer(viewport)?display:
                SarkazVendor.AppendInsetStamps(viewport,words,local,display,shelf);
            bool ordinary=SarkazVendor.ShelfCues(local,viewport.PixelWidth,viewport.PixelHeight);
            Stall? narrow=null;
            if(ordinary){
                var cut=await ReadShelf(viewport,local).ConfigureAwait(false);
                LiveFrameDeadline.CheckActive();
                if(cut is {Detail:false,Mechanic:null,Confirmation:null,SellNotice:null}){
                    cut=await ReviseInset(viewport,words,cut).ConfigureAwait(false);
                    if(Catalog.Sarkaz&&!ChangingOffer(viewport)){
                        cut=await CompactShelfReader.CheckMarked(viewport,words,cut).ConfigureAwait(false);
                        LiveFrameDeadline.CheckActive();
                    }
                    var sold=SarkazVendor.InsetStamps(viewport,words,local,cut);
                    var labels=cut.PendingLabels.Concat(cut.Rows.Where(t=>!t.Sold&&t.Price is >0 and <=99))
                        .Where(t=>!Catalog.Sarkaz||SarkazVendor.FullPriceDigit(viewport,local,t)).ToArray();
                    int readable=labels.Length+sold.Length+cut.RedLabels.Length;
                    if(readable is >=1 and <=12&&readable+cut.MaskedOffers.Length<=12)
                        return Review(new Stall(sold,null){TabObscured=true,Framed=true,PendingLabels=labels,
                            RedLabels=SarkazVendor.InsetRed(viewport,words,local,cut),MaskedOffers=cut.MaskedOffers},cut);
                }
            }else if(SarkazVendor.CanInspectInsetTags(viewport,local)&&!ChangingOffer(viewport)){
                var isolated=await ReadShelf(viewport,local).ConfigureAwait(false);
                LiveFrameDeadline.CheckActive();
                if(isolated!=null){
                    narrow=isolated;
                    var pair=await SarkazVendor.InsetTagPair(viewport,words,local,isolated).ConfigureAwait(false);
                    LiveFrameDeadline.CheckActive();
                    if(pair.Length>=2)return Review(new Stall(Array.Empty<Slot>(),null){
                        TabObscured=true,Framed=true,RedLabels=pair
                    },isolated);
                }
            }
            // A wide recording may have a second pair of black bars
            // inside the 16:9 broadcast. Never use that tray as live data.
            if(await ReadWide(viewport,words,local).ConfigureAwait(false) is {} wide)return wide;
            if(!ordinary&&local.Any(b=>b.text=="售罄")){
                var only=Review(new Stall(Array.Empty<Slot>(),null){Framed=true,TabObscured=true},narrow);
                if(only.Rows.Length>0)return only;
            }
            // Wide chat decorations can look like the edge of the game.
            // Only revisit an empty review with separate HUD and shelf evidence.
            if(SarkazVendor.SmallInsideStream(picture,words) is {} nested&&
               !ChangingOffer(nested)&&
               await CompactShelfReader.Read(nested,words).ConfigureAwait(false) is {} tags){
                LiveFrameDeadline.CheckActive();
                return tags;
            }
            return new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · 内嵌画面待核，请露出完整货架再读"};
        }
        var direct=await ReadShelf(picture,words).ConfigureAwait(false);
        if(Catalog.Sarkaz&&direct!=null&&(direct.Money!=null||direct.Rows.Any(t=>!t.Sold))&&
           SarkazVendor.InsetBehindOffer(picture,words))
            return new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · 内嵌画面待核，请露出完整货架再读"};
        var stable=SarkazVendor.GuardShelf(picture,words,direct);
        if(stable==null){
            if(Catalog.Sarkaz&&SarkazDepartedShelf.Inspect(picture,words) is {} proof)
                return new Stall(Array.Empty<Slot>(),null){SellNotice=proof.Notice};
            return SarkazVendor.UnresolvedTrade(words,picture.PixelWidth,picture.PixelHeight);
        }
        return await SarkazVendor.ReadCrossed(picture,words,stable).ConfigureAwait(false);
    }
    // Resampling a small inset can lose thin digits. Re-run the same
    // price checks with the original OCR projected into this crop.
    // Only fill holes when both reads agree on the entire row sequence.
    static async Task<Stall> ReviseInset(CroppedBitmap view,Box[] words,Stall cut){
        bool Plain(Stall s)=>s is {Detail:false,Mechanic:null,Confirmation:null,SellNotice:null,
            CheckLabels:false,TabObscured:false,Trading:false,PendingLabels.Length:0,Rows.Length:>=2 and <=12};
        if(!Plain(cut)||!cut.Rows.Any(t=>!t.Sold&&t.Price==null)||
            cut.Rows.Select(t=>t.Item.id).Distinct().Count()!=cut.Rows.Length)return cut;
        var r=view.SourceRect;
        var boxes=words.Where(b=>b.x>=r.X&&b.x+b.w<=r.X+r.Width&&b.y>=r.Y&&b.y+b.h<=r.Y+r.Height)
            .Select(b=>new Box(b.text,b.x-r.X,b.y-r.Y,b.w,b.h)).ToArray();
        if(!SarkazVendor.ShelfCues(boxes,r.Width,r.Height))return cut;
        var other=await ReadShelf(view,boxes).ConfigureAwait(false);
        LiveFrameDeadline.CheckActive();
        if(other==null||!Plain(other)||other.Rows.Length!=cut.Rows.Length)return cut;
        var rows=cut.Rows.ToArray();
        for(int i=0;i<rows.Length;i++){
            var a=rows[i];var b=other.Rows[i];
            if(a.Item.id!=b.Item.id||a.Sold!=b.Sold||a.Price!=null&&b.Price!=null&&a.Price!=b.Price)return cut;
            if(!a.Sold&&a.Price==null&&b.Price is >0 and <=99)rows[i]=b;
        }
        return cut with{Rows=rows};
    }
    static async Task<Stall?> ReadShelf(BitmapSource picture,Box[] words){
        var current=await ReadCore(picture,words,Array.Empty<Box>()).ConfigureAwait(false);
        LiveFrameDeadline.CheckActive();
        var prior=SarkazShopQuote.Verify(picture,words,current);
        if(!Catalog.Sarkaz)return prior;
        if(prior==null){
            prior=await SarkazVendor.InspectAsync(picture,words).ConfigureAwait(false);
            LiveFrameDeadline.CheckActive();
        }else if(prior is {Detail:false,Mechanic:null,Confirmation:null,SellNotice:null,TabObscured:false}){
            bool covered=SarkazVendor.CoveredTab(words,picture.PixelWidth,picture.PixelHeight);
            bool needRed=prior.RedLabels.Any(t=>t.Price==null&&!t.Sold);
            bool missing=prior.Rows.Any(r=>!r.Sold&&r.Price==null);
            bool checkMarks=prior.ShownCount>=2&&(missing||!covered&&
                (prior.MaskedOffers.Length!=0||words.Any(t=>t.x>picture.PixelWidth*.3&&
                 t.y>picture.PixelHeight*.23&&t.y<picture.PixelHeight*.88&&t.text.Contains("售罄"))));
            if(needRed||checkMarks){
                var rack=await SarkazVendor.InspectAsync(picture,words).ConfigureAwait(false);
                LiveFrameDeadline.CheckActive();
                if(rack!=null&&(checkMarks||!covered&&rack.Rows.Any(r=>r.Sold)))
                    prior=CheckRackMarks(prior,rack,covered);
                if(needRed&&rack is {TabObscured:false}&&rack.RedLabels.Length!=0){
                    Slot MatchRed(Slot t){
                        if(t.Price!=null||t.Sold||prior.Rows.Any(x=>x.Item.id==t.Item.id))return t;
                        var same=rack.RedLabels.Where(x=>!x.Sold&&x.Item.id==t.Item.id&&x.Price is >0 and <=99).Take(2).ToArray();
                        return same.Length==1?t with{Price=same[0].Price}:t;
                    }
                    prior=prior with{RedLabels=prior.RedLabels.Select(MatchRed).ToArray()};
                }
            }
        }
        if(prior==null)return SarkazVendor.HiddenPage(words,picture.PixelWidth,picture.PixelHeight);
        if(prior is not {Detail:false,Mechanic:null,Confirmation:null,SellNotice:null,TabObscured:false})return prior;
        // The merchant's success toast can leave the left half of the
        // buy switch visible. Apply this rule even if ReadCore succeeded.
        prior=SarkazVendor.OriginalDigits(picture,words,prior);
        if(SarkazVendor.CoveredTab(words,picture.PixelWidth,picture.PixelHeight)||
           SarkazVendor.CoveredSwitch(picture,words)){
            var marked=prior.Rows.Where(s=>!s.Sold&&s.Price is >0 and <=99).ToArray();
            // Keep stamps actually observed by the ordinary rack reader.
            // No sale, ownership or balance follows from a sold-out label.
            var stamps=prior.Rows.Where(s=>s.Sold).Select(s=>s with{Price=null}).ToArray();
            if(marked.Length!=0||prior.CheckLabels||stamps.Length!=0)
                return new Stall(stamps,null){
                    TabObscured=true,PendingLabels=marked,RedLabels=prior.RedLabels,MaskedOffers=prior.MaskedOffers
                };
            return new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · 页签待核，等提示消失后再读"};
        }
        if(ChangingOffer(picture))
            return new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · 页面切换中，等货架稳定后再读"};
        var result=await SarkazVendor.CheckBottom(picture,words,prior).ConfigureAwait(false);
        // A positive quote already excludes the free post-battle action.
        // Only retain this veto on an otherwise unpriced trading view.
        if(result.Rows.Any(r=>!r.Sold)&&result.Rows.All(r=>r.Sold||r.Price is null or 0)&&
            SarkazVendor.StillTrading(words,picture.PixelWidth,picture.PixelHeight))
            result=result with{Trading=true,AwaitingPrices=!result.Trading};
        return result;
    }
    // Scan and TryNumber share a classifier. Treat agreement as a location
    // check, not as two votes. Confirmation also needs the original strokes.
    static int? HeaderWallet(BitmapSource picture,int? skip){
        if(!HeaderGlyphs.Scan(picture).TryGetValue("源石锭",out var near)||
           near.Length is <1 or >3||!int.TryParse(near,out int amount)||skip==amount||
           near!=amount.ToString())return null;
        var fixedBox=HeaderGlyphs.TryNumber(picture,1130d/1280,1255d/1280,35d/720,19d/720);
        return fixedBox==near?amount:null;
    }
    // Page OCR can repeat a wrong balance for several consecutive frames.
    static Stall? CheckPrintedWallet(Stall? result,BitmapSource picture,bool ocrOnly){
        if(!ocrOnly||result?.Money is not int shown||shown is <0 or >999||
           result.Mechanic!=null||result.SellNotice!=null||Catalog.Topic!="blackflow")return result;
        if(HeaderWallet(picture,shown) is not int amount)return result;
        string old=shown.ToString(),near=amount.ToString();
        // Missing tail or the slashed final zero. Other shapes do not supply
        // a replacement, even when a third reading questions the quote.
        bool prefix=old!="0"&&near.Length>old.Length&&near.StartsWith(old,StringComparison.Ordinal);
        bool slashed=near.EndsWith('0')&&old.EndsWith('2')&&near[..^1]==old[..^1];
        bool strokes=TillDigits.CheckCounter(picture,amount);
        if(!prefix&&!slashed)return strokes?result with{Money=null}:result;
        return result with{Money=strokes?amount:null};
    }
    // The narrow discount rack prints a dim struck amount and one bright
    // digit at the far right. Read only complete buy cards on this grid.
    // Prices never come from the amount struck out, discounts or a wallet.
    static Stall? CompactDiscount(BitmapSource image,Box[] words,Stall? current){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(Catalog.Topic!="blackflow"||w<1152||w>2048||Math.Abs(w/(double)h-16d/9)>.02||
           current is {Detail:true} or {Short:true} or {Mechanic:not null} or {Confirmation:not null} or {SellNotice:not null} or {TabObscured:true}||
           current!=null&&(current.PendingLabels.Length!=0||current.RedLabels.Length!=0||current.Rows.Any(s=>s.Price!=null)))return current;
        Int32Rect Area(double left,double top,int width,int height)=>new(
            (int)Math.Round(left*w/1280),(int)Math.Round(top*h/720),(int)Math.Round(width*w/1280d),(int)Math.Round(height*h/720d));
        byte[] Pixels(Int32Rect rect){
            var buf=new byte[rect.Width*rect.Height*4];
            image.CopyPixels(rect,buf,rect.Width*4,0);
            return buf;
        }
        // Hiding the left stroke of an 8 or a 6 can still fit the font for 3 or 5.
        // On this particular rack the discounted glyph fills one centered cell.
        // Require a continuous, full-size stroke span in both threshold masks.
        bool WholeDigit(Int32Rect box){
            byte[] bytes=Pixels(box);
            foreach(int threshold in new[]{143,180}){
                int left=box.Width,right=-1,top=box.Height,bottom=-1;
                for(int col=0;col<box.Width;col++){
                    bool ink=false;
                    for(int row=0;row<box.Height;row++){
                        int p=(row*box.Width+col)*4;
                        int light=Math.Min(bytes[p],Math.Min(bytes[p+1],bytes[p+2]));
                        if(light<threshold)continue;
                        // On discounted cards the dim strike through the old price
                        // sometimes extends into the left margin at mid-height.
                        if(light<175&&col*6<box.Width&&Math.Abs(2*row+1-box.Height)*5<box.Height)continue;
                        top=Math.Min(top,row);bottom=Math.Max(bottom,row);ink=true;
                    }
                    if(!ink)continue;
                    if(right>=0&&col>right+1)return false;
                    left=Math.Min(left,col);right=col;
                }
                int height=bottom-top+1,width=right-left+1;
                if(height*10<box.Height*7||height*10>box.Height*9||width*100<height*64||
                   left*10>box.Width*3||right*10<box.Width*7||left==0||right==box.Width-1)return false;
            }
            return true;
        }
        double Active(int x){
            var pixels=Pixels(Area(x,95,86,30));
            int count=0;
            for(int i=0;i<pixels.Length;i+=4)
                if(pixels[i+1]>=78&&pixels[i+1]-pixels[i+2]>29&&pixels[i+1]-pixels[i]>11)count++;
            return count*4d/pixels.Length;
        }
        if(Active(1000)<.48||Active(909)>.06)return current;
        // Locate each card from its own caption. Spacing is verified even on
        // sold-out slots. Do not infer a missing price from the adjacent card.
        var cells=new Dictionary<(int col,int row),(double x,double y)>();
        foreach(var b in words.Where(o=>o.text=="价格"&&o.x>440)){
            double x=b.x+b.w/2,y=b.y+b.h/2;
            int col=(int)Math.Round((x-604)/166.75),row=(int)Math.Round((y-260)/170.75);
            if(col is <0 or >3||row is <0 or >2||Math.Abs(x-604-166.75*col)>3||Math.Abs(y-260-170.75*row)>3||
               b.w is <20 or >31||b.h is <10 or >17||!cells.TryAdd((col,row),(x,y+23)))return current;
        }
        if(cells.Count<5||cells.Keys.Select(p=>p.col).Distinct().Count()<3||cells.Keys.Select(p=>p.row).Distinct().Count()<2)return current;
        var old=current?.Rows??Array.Empty<Slot>();
        var found=new List<Slot>();var red=new List<Slot>();
        string Canonical(string name)=>RelicNames.Fold(name).Replace("．","-").Replace("·","-").Replace(".","-").Replace("-Y","-Γ");
        bool SameTitle(string label,string title){
            var seen=Canonical(label);var expect=Canonical(title);
            if(seen==expect)return true;
            // Accept OCR's horizontal bar only at the catalogued separator.
            int sep=expect.IndexOf('-');
            return sep>0&&sep<expect.Length-1&&expect.Length==seen.Length&&seen[sep]=='一'&&
                seen[..sep]==expect[..sep]&&seen[(sep+1)..]==expect[(sep+1)..];
        }
        foreach(var pair in cells.OrderBy(t=>t.Key.row).ThenBy(t=>t.Key.col)){
            var (x,y)=pair.Value;
            var names=words.Where(o=>o.x>=x-138&&o.x+o.w<=x+20&&Math.Abs(o.y+o.h*.5-y+125)<=8&&o.h is >=11 and <=21).OrderBy(o=>o.x);
            string name=string.Concat(names.Select(t=>t.text));
            if(name.Length<3||Identify(name) is not {} item||item.type=="零件"||item.name.Contains("招募券")||
                !SameTitle(name,item.name)||old.Any(t=>t.Item.id==item.id&&t.Sold)||
                words.Any(o=>o.x+o.w/2>=x-136&&o.x+o.w/2<=x+20&&o.y+o.h/2>=y-103&&o.y+o.h/2<=y-21&&o.text.Contains("售")))continue;
            var field=Area(x-14,y-15,30,31);
            if(TillDigits.Read(image,field,1) is not int price||price<=0||!WholeDigit(field))continue;
            var tray=Area(x-84,y-15,98,31);var pix=Pixels(tray);
            int coin=0,innerCoin=0,ink=0,slash=0,hot=0,green=0,blocked=0;
            // A narrow tens digit can stay below the area limit. A bright vertical stroke
            // next to the unit makes the whole quote ambiguous, even if only 1 px wide.
            var preceding=new int[tray.Width];int high=0;
            for(int row=0;row<tray.Height;row++){
                int grey=0;
                for(int col=0;col<tray.Width;col++){
                    int p=4*(row*tray.Width+col);
                    int b=pix[p],g=pix[p+1],r=pix[p+2],v=Math.Min(b,Math.Min(g,r));
                    double dx=(col+.5)*98/tray.Width-84,dy=(row+.5)*31/tray.Height-15;
                    if(dx < -36&&Teal(pix,p)){
                        coin++;
                        if(dx < -48)innerCoin++;
                    }
                    if(dx is >-43 and <-12){
                        if(v>=175&&Math.Abs(dy)>3){blocked++;high=Math.Max(high,++preceding[col]);}
                        if(v is >=92 and <174&&Math.Abs(dy)<4)grey++;
                    }
                    if(dx>=-14&&v>=180)ink++;
                    if(r>=45&&r-g>25&&r-b>21)hot++;
                    if(g-r>18&&g-b>0&&r<85)green++;
                }
                slash=Math.Max(slash,grey);
            }
            int a=tray.Width*tray.Height;
            if(coin*100<3*a||innerCoin*100<2*a||ink*100<3*a||slash*100<19*tray.Width||blocked*100>a||high*10>=tray.Height*3)continue;
            if(found.Concat(red).Any(s=>s.Item.id==item.id))return current;
            if(hot*10>=a)red.Add(new(item,price));
            else if(hot*100<a&&green*10>=a)found.Add(new(item,price));
        }
        if(found.Count+red.Count<2)return current;
        var seen=found.Concat(red).Select(s=>s.Item.id).ToHashSet();
        return new Stall(old.Where(t=>!seen.Contains(t.Item.id)).Concat(found).ToArray(),current?.Money){RedLabels=red.ToArray()};
    }
    static async Task<Stall?> ReadCore(BitmapSource picture,Box[] words,Box[] printed){
        int w=picture.PixelWidth,h=picture.PixelHeight;
        // On 16:10 Blackflow the card pitch follows the width. The HUD and
        // buyer/seller tabs do not move with the scrolling card grid.
        bool tall=Catalog.Topic=="blackflow"&&w>=960&&Math.Abs(w/(double)h-1.6)<.014;
        if(tall){
            if(words.Length<8||!words.Any(b=>b.text.Contains("投资系统"))||
                !words.Any(b=>b.text.Contains("价格")))return null;
            int span=(int)Math.Round(w*9d/16),y0=(h-span)/2;
            var crop=new CroppedBitmap(picture,new Int32Rect(0,y0,w,span));crop.Freeze();
            picture=crop;h=span;
            words=words.Select(b=>new Box(b.text,b.x,b.y-y0,b.w,b.h)).ToArray();
        }
        if(w<800||h<430||Math.Abs(w/(double)h-16d/9)>.055||words.Length==0)return await CenteredShelf(picture,words).ConfigureAwait(false);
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
            for(int p=0;p<buf.Length;p+=4)if(Teal(buf,p))n++;
            return n>rect.Width*rect.Height*.06;
        }
        int? Number(double x,double y,double ww,double hh,int max){
            var reads=boxes.Where(b=>At(b,x,y,ww,hh)&&b.h>=hh*.33).Select(b=>b.text).ToArray();
            if(reads.Length!=1)return null;
            return Digits(reads[0],max);
        }
        // Sui has a second (candle) counter at the far right. Never use it as money.
        double wx=Catalog.Sui?995:1070;
        // An investment counter, a green price and the sale tab are not wallet evidence.
        if(tall){
            if(detail||!invested||!(trader||leaving||refresh)||Cued("算了","是否购买","是否消耗","批量出售"))return null;
            var tab=Rect(1061,64,105,31);
            byte[] pix=new byte[4*tab.Width*tab.Height];
            picture.CopyPixels(tab,pix,tab.Width*4,0);
            int green=0;
            for(int i=0;i<pix.Length;i+=4)
                if(pix[i+1]>=78&&pix[i+1]-pix[i+2]>29&&pix[i+1]-pix[i]>11)green++;
            if(green<tab.Width*tab.Height*.23)return null;
        }
        bool ocrOnly=false,localCash=false,emptyBox=false;
        int? wallet=null;
        if(!tall&&Currency(wx,6,60,41)){
            var roi=Rect(wx+60,13,125,37);
            var drawn=TillDigits.Read(picture,roi,4);
            var number=Number(wx+60,13,125,37,9999);
            wallet=drawn!=null&&number!=null&&drawn!=number?null:drawn??number;
            ocrOnly=drawn==null&&number!=null;
            // Keep conflicting OCR or unparsed text unresolved. Compare the
            // native screen only, not a reconstructed streamer viewport.
            localCash=Catalog.Topic=="blackflow"&&printed.Length==0;
            emptyBox=localCash&&drawn==null&&number==null&&
                !boxes.Any(b=>b.x+b.w>1130&&b.x<1260&&b.y<54&&b.y+b.h>10);
        }
        Stall? Quote(Stall? stock){
            // Native Sarkaz HUD: an OCR-only number can turn a slashed zero
            // into a two. A conflicting header with verified strokes may
            // veto this balance, never supply a replacement or alter a slot.
            if(Catalog.Sarkaz&&printed.Length==0&&ocrOnly&&
               stock is {Money:int shown,Mechanic:null,SellNotice:null}&&shown is >=0 and <=999&&
               HeaderWallet(picture,shown) is int other&&TillDigits.CheckCounter(picture,other))
                return stock with{Money=null};
            // Price, sale and slot checks have already finished. Correcting
            // the balance cannot turn a rejected price into an offer.
            if(!localCash||stock is not {Mechanic:null,SellNotice:null})
                return CheckPrintedWallet(stock,picture,ocrOnly);
            if(!emptyBox&&stock.Money==null)return stock;
            var face=TillDigits.InspectCounter(picture);
            if(face==TillDigits.CounterFace.Obscured)return stock.Money==null?stock:stock with{Money=null};
            if(!emptyBox){
                var checkedStock=CheckPrintedWallet(stock,picture,ocrOnly);
                if(ocrOnly&&checkedStock?.Money is int read&&read==stock.Money){
                    // The icon or a streamer name can supply a lone OCR
                    // number at the left edge of the search band. Credits
                    // there can also corrupt a wider re-read of the strokes.
                    // Use the same right edge as InspectCounter. A line
                    // ending before the right-aligned native number cannot
                    // be the entire amount, regardless of its digit count.
                    bool aligned=boxes.Any(b=>At(b,wx+60,13,125,37)&&b.h>=37*.33&&
                        b.x+b.w>=1228&&b.x+b.w<=1255&&Digits(b.text,9999)==read);
                    if(!aligned||TillDigits.Read(picture,Rect(1158,13,97,37),4) is int close&&close!=read)
                        return checkedStock with{Money=null};
                    // A covered crest can disable HeaderWallet while the
                    // right-aligned digits themselves remain unobstructed.
                    // A contrary shape and original strokes can veto OCR
                    // alone, never create a new amount or change a price.
                    if(HeaderGlyphs.TryNumber(picture,1158d/1280,1255d/1280,35d/720,19d/720) is {} raw&&
                       int.TryParse(raw,out int native)&&native!=read&&TillDigits.CheckCounter(picture,native))
                        return checkedStock with{Money=null};
                }
                return checkedStock;
            }
            if(face!=TillDigits.CounterFace.Clear||stock.Money!=null||
               !stock.Rows.Any(i=>!i.Sold&&i.Price is >0)||
               HeaderWallet(picture,null) is not int amount||!TillDigits.CheckCounter(picture,amount))return stock;
            return stock with{Money=amount};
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
            // While the panel slides in, a sold card behind it can be the
            // only catalogued name in the title band. The question names
            // the purchase itself, not a price for that background card.
            bool forest=Catalog.Topic=="blackflow";
            if(forest){
                int buy=prompt.LastIndexOf("购买",StringComparison.Ordinal);
                if(buy>=0&&prompt.AsSpan(buy+2).Contains("招募券",StringComparison.Ordinal))
                    return new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · 招募券确认中，尚未判定成交"};
            }
            if((Catalog.Sarkaz||forest)&&SarkazShopQuote.ConflictingQuestion(prompt,titles[0].name))
                return new Stall(Array.Empty<Slot>(),null){SellNotice="行商 · 商品待核 · 标题与购买提示不一致，请露出完整名称后再读"};
            bool blocked=button.Blocked||(!recovered&&!button.Confirm&&Cued("数量不足","余额不足"));
            if(!blocked&&!button.Confirm)blocked=await DimButton(picture).ConfigureAwait(false);
            if(recovered&&!blocked&&!button.Confirm)return null;
            var digits=Regex.Matches(prompt,@"\d+(?=购买)");
            int? price=digits.Count==1&&Enumerable.Range(0,11).Any(i=>Currency(540+i*30,417,50,39))?Digits(digits[0].Value,999):null;
            return Quote(new Stall(new[]{new Slot(titles[0],price)},wallet,true,blocked){ButtonUnknown=!blocked&&!button.Confirm});
        }
        var rows=new List<Slot>();
        // Discounted, unaffordable offers keep a turquoise currency icon.
        // The tray behind the actual amount is a separate signal.
        HashSet<string>? redIds=null,maskedIds=null;
        Slot? coveredHint=null;
        // A slightly larger game HUD can move the last currency unit
        // across a column's nominal right edge. Inspect the actual price
        // band around this title, without creating a number or a sale.
        bool OffsetRed(string name,double x,double y){
            if(!Catalog.Sarkaz||tall||w<800||h<450||w>4096||h>2304||
               name.Length is <2 or >20||y<80||y+184>=720)return false;
            var heads=boxes.Where(a=>a.text==name&&a.x>=x-6&&a.x<=x+43&&
                Math.Abs(a.y+.5*a.h-y)<=5&&a.h is >=14 and <=30).Take(2).ToArray();
            if(heads.Length!=1)return false;
            double sx=w/1280d,sy=h/720d;
            double left=heads[0].x;
            if(left+185>=1279)return false;
            var r=Rect(left+72,y+128,114,57);
            byte[] data=new byte[checked(4*r.Width*r.Height)];
            picture.CopyPixels(r,data,r.Width*4,0);
            int At(double dx,double dy){
                int px=(int)Math.Round((left+dx)*sx)-r.X,py=(int)Math.Round((y+dy)*sy)-r.Y;
                return px<0||px>=r.Width||py<0||py>=r.Height?-1:4*(py*r.Width+px);
            }
            // Demand both a grey triangular currency mark and a red
            // field underneath the unit AND under the digits. A patch of
            // red item art or a turquoise coin is not sufficient.
            for(int ay=155;ay<=165;ay+=2)
            for(int ax=98;ax<=132;ax+=2){
                int body=0,free=0,upper=0,lower=0,green=0,end=0;
                for(int dy=-12;dy<=12;dy+=2)for(int dx=-18;dx<=18;dx+=2){
                    int i=At(ax+dx,ay+dy);
                    if(i<0)return false;
                    int b=data[i],g=data[i+1],red=data[i+2];
                    bool grey=g is >=72 and <=153&&Math.Abs(b-g)<26&&Math.Abs(red-g)<31;
                    if(Math.Abs(dx)<.54*dy+8&&grey)body++;
                    if(Math.Abs(dx)>.59*dy+11&&!grey)free++;
                    if(g>44&&g-red>16&&b-red>6)green++;
                    if(red>=32&&red-g>16&&red-b>14){
                        if(dy<0)upper++;else lower++;
                    }
                }
                if(body<52||free<65||upper<39||lower<27||upper+lower<89||green>3)continue;
                for(int dy=-14;dy<=14;dy+=2)for(int dx=144;dx<=172;dx+=2){
                    int i=At(dx,ay+dy);
                    if(i<0)return false;
                    int b=data[i],g=data[i+1],red=data[i+2];
                    if(red>=32&&red-g>16&&red-b>14)end++;
                    if(g>44&&g-red>16&&b-red>6)green++;
                }
                if(end>=62&&green<=6)return true;
            }
            return false;
        }
        void CheckTray(Item item,double x,double y,bool tagged){
            var r=Rect(x+90,y+142,99,28);
            var pixels=new byte[checked(r.Width*r.Height*4)];
            picture.CopyPixels(r,pixels,r.Width*4,0);
            int red=0,middle=0,right=0;
            for(int at=0;at<pixels.Length;at+=4){
                int value=pixels[at+2];
                if(value<45||value-pixels[at+1]<=25||value-pixels[at]<=21)continue;
                red++;
                int third=at/4%r.Width*3/r.Width;
                if(third==1)middle++;
                if(third==2)right++;
            }
            // With a missing price label require a broader continuous
            // background behind the coin and the amount, not just artwork.
            int area=r.Width*r.Height;
            if(tagged?red*6>=area:red*10>=3*area&&middle*10>=area&&right*10>=area)
                (redIds??=new()).Add(item.id);
        }
        int priced=0,retries=0;bool retriedDiscount=false;
        Stall? Pack(){
            if(rows.Count==0||!(trader||leaving||invested||refresh||priceWords>=2&&priced>=2))return null;
            var unique=rows.GroupBy(t=>t.Item.id).Select(g=>g.Count()==1?g.First():new Slot(g.First().Item,null,g.All(t=>t.Sold))).ToArray();
            // The shifted layout must have two distinct, priced collectibles
            // even after duplicates and unavailable goods have been removed.
            if(tall&&unique.Count(o=>!o.Sold&&o.Price is >0)<2)return null;
            if(redIds!=null||maskedIds!=null){
                bool Unavailable(Slot s)=>!s.Sold&&redIds?.Contains(s.Item.id)==true;
                bool Hidden(Slot s)=>!s.Sold&&s.Price==null&&!Unavailable(s)&&maskedIds?.Contains(s.Item.id)==true;
                var red=unique.Where(Unavailable).ToArray();
                var masked=unique.Where(Hidden).ToArray();
                // A clipped trader caption may hide only the exit-covered tile.
                // This hint never enters the live rows or supplies a price.
                if(masked.Length==0&&coveredHint is {} hint&&!unique.Any(s=>s.Item.id==hint.Item.id)&&
                   unique.Count(s=>!s.Sold&&s.Price is >0&&!Unavailable(s))>=2)masked=new[]{hint};
                if(red.Length+masked.Length!=0)
                    return new Stall(unique.Where(s=>!Unavailable(s)&&!Hidden(s)).ToArray(),wallet){
                        RedLabels=red,MaskedOffers=masked
                    };
            }
            return new(unique,wallet);
        }
        Item? ConfirmIcon(string name,string text,double x,double y){
            var cue=CatalogIcons.Read(LunchCoach.Theme).Find(picture,new HoverPlace(x/1280d,y/720d));
            if(cue==null||GradeMap.Shared(cue.Id))return null;
            var item=Catalog.Items.FirstOrDefault(i=>i.id==cue.Id&&i.type=="收藏品");
            return item!=null&&Identify(item.name)?.id==item.id&&
                item.name.Any(c=>c>127&&(name.Contains(c)||text.Contains(c)))?item:null;
        }
        // Some Sami clients shrink only the shelf. Its 175-wide cards are
        // anchored at the bottom right, independently of the HUD and dialogs.
        // Locate the small turquoise unit *left* of the amount. A long strip
        // of colored artwork or a filled rectangular button is not a unit.
        (double Right,double Y,bool Dim)? CompactUnit(double x,double bottom,bool tag){
            var r=Rect(x+74,bottom-40,85,39);
            var buf=new byte[r.Width*r.Height*4];
            picture.CopyPixels(r,buf,r.Width*4,0);
            int left=r.Width,right=-1,top=r.Height,low=-1,count=0;
            // Unaffordable goods have grey ink on a dark red price card.
            // Require the tag, colored background and separate unit silhouette.
            int red=0;
            if(tag)for(int p=0;p<buf.Length;p+=4)
                if(buf[p+2] is >=45 and <116&&buf[p+2]-Math.Max(buf[p],buf[p+1])>31)red++;
            bool dim=red>r.Width*r.Height*.15;
            for(int j=0;j<r.Height;j++)for(int i=0;i<r.Width;i++){
                int k=4*(j*r.Width+i);
                if(dim){
                    if(i>r.Width*.595||Math.Min(buf[k],Math.Min(buf[k+1],buf[k+2]))<82)continue;
                }else if(!Teal(buf,k))continue;
                left=Math.Min(left,i);right=Math.Max(right,i);
                top=Math.Min(top,j);low=Math.Max(low,j);count++;
            }
            if(count==0)return null;
            int dw=right-left+1,dh=low-top+1;
            double width=dw*1280d/w,height=dh*720d/h;
            if(width is <9 or >37||height is <8 or >34||width/height is <.65 or >1.85||
               count<dw*dh*.12||count>dw*dh*.91)return null;
            return ((r.X+right+1)*1280d/w,(r.Y+(top+low+1)*.5)*720d/h,dim);
        }
        if(Catalog.Sami||tall){
            // The shelf scrolls independently from the wallet. Infer its vertical
            // phase from price labels in different columns, never from item names.
            var bands=new List<double>();
            var anchors=boxes.Where(b=>b.text.Contains("价格")&&b.h is >=8 and <=24&&b.y>=75&&b.y<638)
                .Select(b=>(cx:b.x+b.w*.5,cy:b.y+b.h*.5))
                .Where(a=>Enumerable.Range(0,4).Any(i=>Math.Abs(a.cx-598-i*(556d/3))<8)).ToArray();
            foreach(var a in anchors.OrderBy(a=>a.cy)){
                var row=anchors.Where(t=>Math.Abs(t.cy-a.cy)<5).ToArray();
                double bottom=row.Average(t=>t.cy)+45;
                if(row.Max(t=>t.cx)-row.Min(t=>t.cx)<150){
                    // After sales a single remaining price caption needs independent
                    // anchors: two numbers on different cards and printed sold stamps.
                    if(!tall||boxes.Count(b=>b.text=="售罄"&&At(b,446,90,735,550))<3)continue;
                    bool DigitAt(int i)=>boxes.Any(b=>b.h is >=10 and <=34&&Digits(b.text,999)>0&&
                        Math.Abs(b.x+b.w-613-i*(556d/3))<7&&Math.Abs(b.y+b.h*.5-bottom+20)<5);
                    if(Enumerable.Range(0,4).Count(DigitAt)<2)continue;
                }
                if(bottom>=228&&bottom<(tall?699:664)&&!bands.Any(y=>Math.Abs(y-bottom)<20))bands.Add(bottom);
            }
            if(tall&&bands.Count==0)return null;
            if(bands.Count==0)bands.AddRange(new[]{335d,523d});
            var cells=new List<(double X,double Top,double Bottom,bool Tag,(double Right,double Y,bool Dim)? Unit)>();
            var columns=new HashSet<int>();
            for(int col=0;col<4;col++){
                double x=446+col*(556d/3);
                foreach(var bottom in bands){
                    double top=bottom-178;
                    bool tag=Mark("价格",x+105,bottom-65,70,34);
                    bool aligned=boxes.Any(b=>b.h is >=10 and <=34&&Digits(b.text,999)>0&&
                        Math.Abs(b.x+b.w-x-167)<8&&Math.Abs(b.y+b.h/2-bottom+20)<14);
                    var unit=CompactUnit(x,bottom,tag||tall&&aligned&&boxes.Any(b=>b.text=="售罄"));
                    if(unit!=null&&(tag||aligned))columns.Add(col);
                    cells.Add((x,top,bottom,tag,unit));
                }
            }
            // Decide once per frame. Do not mix names or prices from the two grids.
            if(tall&&columns.Count<2)return null;
            if(columns.Count>=2){
                foreach(var (x,top,bottom,tag,unit) in cells){
                    if(invested&&x==446&&Mark("投资系统",x,top,179,58))continue;
                    var strip=boxes.Where(b=>b.x>=x-3&&b.x+b.w<=x+178&&b.h is >=9 and <=33&&
                        b.y+b.h/2>=top+4&&b.y+b.h/2<=top+35).OrderBy(b=>b.x);
                    string name=string.Concat(strip.Select(b=>b.text));
                    if(name.Contains("投资")||name.Contains("招募券"))continue;
                    bool sold=Mark("售罄",x,top+36,175,141)||Mark("售完",x,top+36,175,141)||
                        Mark("已售",x,top+36,175,141)||Mark("SOLD",x,top+36,175,141);
                    if(tall&&Catalog.Items.Any(i=>i.type=="零件"&&name==i.name))continue;
                    var item=Identify(name);
                    if(item==null&&unit!=null&&(tag||trader||leaving)){
                        var text=await Crop(x+2,top+1,171,34).ConfigureAwait(false);
                        if(text.Contains("投资")||text.Contains("招募券"))continue;
                        item=Identify(text)??ConfirmIcon(name,text,x+87,top+82);
                    }
                    if(item==null||!sold&&unit==null&&!tag)continue;
                    if(tall&&(item.type!="收藏品"||!sold&&unit==null))continue;
                    int? price=null;
                    if(!sold&&unit is {} mark){
                        var hits=boxes.Where(b=>b.h is >=10 and <=34&&b.x>=mark.Right-4&&b.x+b.w<=x+176&&
                            Math.Abs(b.y+b.h/2-mark.Y)<12&&Digits(b.text,999).HasValue).ToArray();
                        int? number=hits.Length==1&&Math.Abs(hits[0].x+hits[0].w-x-167)<8?Digits(hits[0].text,999):null;
                        // Keep a full-width digit field also for single digits.
                        // Cropping a leading 1 would make an expensive item look cheap.
                        if(hits.Length==0&&tag||number.HasValue){
                            double cy=Math.Clamp(mark.Y,bottom-23,bottom-17);
                            // Dim unit and price use the same ink. Exclude the unit
                            // without dropping the tens digit. A truncated leading
                            // digit touching a crop boundary is rejected by TillDigits.
                            var drawn=TillDigits.Read(picture,mark.Dim?Rect(x+123,cy-17,51,34):Rect(x+103,cy-17,71,34),3,mark.Dim);
                            price=drawn!=null&&number!=null&&drawn!=number?null:drawn??number;
                            if(tall&&!tag&&drawn!=number)price=null;
                            if(mark.Dim&&price<=wallet)price=null;
                            if(price is >0)priced++;else price=null;
                        }
                    }
                    rows.Add(new Slot(item,price,sold));
                }
                var packed=Pack();
                // The live 16:10 shelf can lose both price captions after a
                // sale. A pair of stamps may restore sold rows, never a quote.
                if(tall&&packed!=null&&invested&&leaving){
                    var marks=boxes.Where(b=>b.text=="售罄"&&b.w is >=35 and <=52&&b.h is >=16 and <=28&&
                        b.x is >=451 and <=1137&&b.y is >=162 and <=625).ToArray();
                    bool Pair(Box a,Box b)=>Math.Abs(a.y+a.h*.5-b.y-b.h*.5)<=5&&
                        Math.Abs(Math.Abs(a.x+a.w*.5-b.x-b.w*.5)-556d/3)<=6;
                    bool Lost(Box b)=>!bands.Any(y=>Math.Abs(y-(b.y+b.h*.5)-87)<14);
                    var pair=marks.Where(b=>Lost(b)&&Enumerable.Range(0,4).Any(i=>
                        Math.Abs(b.x+b.w*.5-533-i*(556d/3))<=6)).ToArray();
                    if(pair.Length is >=2 and <=4&&pair.All(b=>pair.Any(a=>Pair(a,b)&&
                        Math.Abs(a.y-b.y)<=5)&&marks.Count(a=>
                        Math.Abs(a.x-b.x)<90&&Math.Abs(a.y-b.y)<90)==1)){
                        var check=boxes.Where(b=>b.text!="售罄"||pair.Contains(b)).ToArray();
                        return await FinishOut(picture,check,packed,wallet,pairedRow:true).ConfigureAwait(false);
                    }
                }
                return Quote(packed);
            }
        }

        if(Catalog.Topic=="blackflow"&&Cued("算了","是否购买","是否消耗"))return null;
        async Task<Stall?> Finish(){
            var packed=Pack();
            if(Catalog.Topic!="blackflow"||tall||!trader||(!leaving&&!BuyTabActive(picture))||Cued("批量出售","出售选中","提取余额","确认离开","确认离","是否离开"))
                return packed;
            var scene=MeasureShelf(picture,boxes);
            if(scene?.Band is {} band){
                // This weaker layout must never establish a market by itself.
                // One of our exact identities must already be priced in this
                // ordinary buy listing. The original multiband path is unchanged.
                if(packed==null||!BuyTabActive(picture)||Cued("确认","已刷新","是否","提取","出售")||
                    !packed.Rows.Any(q=>!q.Sold&&q.Price is >0&&band.Values.Contains(q.Item.id)))scene=null;
                else{
                    var reviewed=VetoConflicts(picture,scene,packed);
                    if(!ReferenceEquals(reviewed,packed)||
                       band.Values.All(id=>packed.Rows.Any(q=>q.Item.id==id&&(q.Sold||q.Price!=null))))scene=null;
                    packed=reviewed;
                }
            }
            var extra=await FinishShelf(picture,boxes,packed,rows,wallet,ConfirmIcon,scene).ConfigureAwait(false);
            var stock=await FinishOut(picture,boxes,extra,wallet).ConfigureAwait(false);
            var complete=await ConfirmDimPrice(picture,boxes,stock,rows,scene?.Band==null?scene:null).ConfigureAwait(false);
            if(scene!=null||!invested||!leaving||priceWords<5||printed.Length!=0||
                Cued("是否","确认","提取","算了","出售","交易中","已刷新","投资成功"))return complete;
            return CompactDiscount(picture,boxes,complete);
        }
        if(Catalog.Topic=="blackflow"&&trader&&ForestGrid(picture) is {} grid){
            double z=grid.Scale;
            var visible=grid.Bands.Where(cy=>cy-158*z>=112&&cy+18*z<=640).ToArray();
            if(visible.Length==0)return null;
            var (labels,amounts)=await ForestTitles(picture,grid,visible,invested&&priceWords>=2).ConfigureAwait(false);
            for(int col=0;col<4;col++)for(int band=0;band<visible.Length;band++){
                double cy=visible[band];
                double right=grid.Right+205.5*z*col,x=right-185*z,y=cy-158*z;
                var anchors=grid.Marks.Where(a=>Math.Abs(a.Y-cy)<4&&Math.Abs(a.End-right)<=6).ToArray();
                if(anchors.Length>1)continue;
                var strip=boxes.Where(b=>b.x>=x-4&&b.x+b.w<=x+202*z&&b.h is >=9 and <=34&&
                     Math.Abs(b.y+b.h*.5-y)<12*z).OrderBy(b=>b.x);
                string name=string.Concat(strip.Select(b=>b.text));
                IEnumerable<string> texts=labels[band*4+col].Append(name);
                if(printed.Length>0&&anchors.Length==1){
                    var raw=printed.Where(b=>b.x>=x-4&&b.x+b.w<=x+202*z&&b.h is >=9 and <=34&&
                        Math.Abs(b.y+b.h*.5-y)<12*z).OrderBy(b=>b.x);
                    var title=string.Concat(raw.Select(b=>b.text));
                    if(Identify(title) is {} found&&RelicNames.Fold(found.name)==title)texts=texts.Append(title);
                }
                if(texts.Any(t=>t.Contains("投资")||t.Contains("招募券")||
                    Catalog.Items.Any(a=>a.type=="零件"&&a.name==t)))continue;
                bool sold=Mark("售罄",x,y+35*z,196*z,141*z)||Mark("售完",x,y+35*z,196*z,141*z)||
                    Mark("已售",x,y+35*z,196*z,141*z)||Mark("SOLD",x,y+35*z,196*z,141*z);
                var items=texts.Select(Identify).OfType<Item>().DistinctBy(i=>i.id).ToArray();
                if(items.Length>1)continue;
                var item=items.SingleOrDefault();
                if(item==null&&anchors.Length==1&&texts.Any(t=>t.Length>0)){
                    var evidence=string.Concat(texts).Where(char.IsLetter).ToArray();
                    if(evidence.Length>0){
                        string letters=new string(evidence);
                        item=ConfirmIcon("",letters,x+97*z,y+72*z);
                        // For a nearly native grid retain the old icon probe if it
                        // still falls inside this card. Prices never use that grid.
                        int native=412+207*col;
                        if(item==null&&Math.Abs(native+97-(x+97*z))<13&&strip.FirstOrDefault() is {} title)
                            item=ConfirmIcon("",letters,native+97,title.y+title.h*.5+72);
                    }
                }
                if(item==null||anchors.Length==0&&!sold&&!Mark("离开",x,cy-70*z,228*z,120*z))continue;
                int? price=null;
                if(!sold&&anchors.Length==1){
                    var a=anchors[0];
                    double start=a.X+13*z,end=right+8*z;
                    var drawn=TillDigits.Read(picture,Rect(start,cy-20*z,end-start,40*z),3);
                    var hits=boxes.Where(b=>Math.Abs(b.y+b.h/2-cy)<13*z&&b.x+b.w>=start&&b.x<=end&&
                        b.h is >=10 and <=38&&Digits(b.text,999)>0).ToArray();
                    int? number=hits.Length==1&&hits[0].x>=start-4&&Math.Abs(hits[0].x+hits[0].w-right)<6?
                        Digits(hits[0].text,999):null;
                    var votes=new[]{drawn,number,amounts[band*4+col]}.OfType<int>().Distinct().ToArray();
                    if(votes.Length==1&&(hits.Length==0||number!=null))price=votes[0];
                    // A two-digit field leaves a larger gap to the unit. Never let
                    // a clipped tens/units glyph turn a wide price into a cheap one.
                    double span=(a.End-a.X)/z;
                    if(price<=0||price<10&&span>55||price>=10&&span<52)price=null;
                    if(price!=null)priced++;
                }
                rows.Add(new Slot(item,price,sold));
            }
            return Quote(await Finish().ConfigureAwait(false));
        }
        var levels=boxes.Where(t=>t.x>=408&&t.x<1225&&t.h is >=10 and <=34&&t.y>=65&&t.y<460&&
            ((t.x-412+207+6)%207)<66).Select(t=>t.y+t.h/2).OrderBy(y=>y).ToList();
        var centers=new List<double>();
        foreach(var level in levels)
            if(!centers.Any(y=>Math.Abs(y-level)<20)&&Enumerable.Range(0,4).Any(i=>Currency(495+i*207,level+136,73,39)))centers.Add(level);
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
                if(sold&&!tall&&Catalog.Topic=="blackflow"&&strip.Take(2).Count()==1&&
                    ForeignStamp(picture,boxes,strip.First(),x,y))continue;
                bool marker=Currency(x+83,y+136,73,39);
                bool tag=Mark("价格",x+119,y+109,80,31);
                var item=Identify(name);
                if(item==null&&marker&&(tag||trader||leaving)&&retries++<8){
                    var text=await Crop(x+3,y-16,188,32).ConfigureAwait(false);
                    item=Identify(text)??ConfirmIcon(name,text,x+97,y+72);
                }
                if(!tall&&trader&&leaving&&!marker&&Catalog.Topic=="blackflow"&&name.Length>=3){
                    bool matched=!sold&&OtherStamp(picture,boxes,col,y);
                    if(matched)sold=true;
                    if(item==null&&sold&&!tag&&retries<8&&
                       (matched||boxes.Count(b=>b.text=="售罄"&&At(b,x+63,y+54,65,51))==1)){
                        retries++;
                        item=await DarkTitle(picture,name,x,y).ConfigureAwait(false);
                    }
                }
                if(item==null)continue;
                int? price=null;
                if(marker&&!sold){
                    priced++;
                    var field=Rect(x+119,y+138,74,40);
                    var drawn=TillDigits.Read(picture,field,3);
                    var number=Number(x+127,y+132,66,48,999);
                    price=drawn!=null&&number!=null&&drawn!=number?null:drawn??number;
                    // A line through the first 1 can make page OCR say 4.
                    // Demand an independent foreground read for such tens.
                    if(Catalog.Sarkaz&&price is >=40 and <50&&(drawn==null||drawn!=number))price=null;
                    if(Catalog.Sarkaz&&!retriedDiscount&&trader&&leaving&&invested&&tag&&drawn==null&&number==null&&
                       rows.Count(t=>!t.Sold&&t.Price is >0)>=2&&!rows.Any(t=>t.Item.id==item.id)){
                        retriedDiscount=true;
                        price=await SarkazVendor.RetryDiscount(picture,words,item,x,y,field).ConfigureAwait(false);
                        LiveFrameDeadline.CheckActive();
                    }
                    if(price==0)price=null;
                    if(price is >0 and <10&&Overhang(picture,field))price=null;
                    // Misaligned shelves can put the last digit outside our fallback
                    // crop. A wider OCR word crossing either edge vetoes that read.
                    if(Catalog.Topic=="blackflow"&&price!=null&&boxes.Any(b=>
                        Math.Abs(b.y+b.h/2-y-158)<16&&b.x<x+193&&b.x+b.w>x+119&&
                        (b.x<x+116||b.x+b.w>x+196)&&Digits(b.text,999)>0))price=null;
                }
                if(trader&&leaving&&!tall&&!marker&&!sold&&price==null&&Catalog.Topic=="blackflow"){
                    price=GreyCost(picture,boxes,x,y,wallet);
                    if(price!=null)priced++;
                }
                if(Catalog.Sarkaz&&!sold){
                    // An occluded word alone is not a sale. A halo must match
                    // both halves of a printed stamp elsewhere in this grid.
                    if(price==null&&!marker&&OtherStamp(picture,boxes,col,y))sold=true;
                    if(!sold){
                        CheckTray(item,x,y,tag||price>0);
                        if(price==null&&redIds?.Contains(item.id)==true){
                            // Standard non-discounted red tags have a grey
                            // currency unit. Require an exact page OCR pair
                            // and independently read the actual dim digits.
                            var digits=boxes.Where(b=>b.h is >=23 and <=36&&
                                Math.Abs(b.y+.5*b.h-y-157)<6&&b.x>=x+132&&b.x+b.w<=x+191&&
                                b.text.Length==2&&b.text.All(v=>v is >= '0' and <= '9')).ToArray();
                            if(digits.Length==1&&digits[0].w is >=32 and <=46){
                                var amount=Digits(digits[0].text,99);
                                var glyph=TillDigits.Read(picture,Rect(x+136,y+138,52,39),2,true);
                                if(amount is >=10&&glyph==amount&&SarkazVendor.HasRedUnit(picture,
                                    digits[0].x+digits[0].w+2,digits[0].y+digits[0].h*.5))price=amount;
                            }
                        }else if(price==null&&!marker&&!tall&&(tag||trader&&leaving)&&
                                 (SarkazVendor.HasRedUnit(picture,x+182,y+157,trayOnly:true)||
                                  OffsetRed(name,x,y)))
                            (redIds??=new()).Add(item.id);
                    }
                }
                // Require the exit label to overlap this row's amount, not just
                // to be present at the right of a differently scrolled shelf.
                if(Catalog.Sarkaz&&col==3&&!sold&&price==null&&leaving&&boxes.Any(a=>
                    a.text.Contains("离开")&&a.h is >=20 and <=75&&a.x<x+191&&a.x+a.w>x+137&&
                    (Math.Abs(a.y+a.h*.5-y-157)<=a.h*.5+16||ExitPad(picture,x+142,y+157,a.y+a.h*.5))))
                {
                    (maskedIds??=new()).Add(item.id);
                    if(!trader&&!marker&&!tag&&invested&&priceWords>=4&&redIds?.Contains(item.id)!=true&&
                       item.type=="收藏品"&&strip.Count()==1&&name==RelicNames.Fold(item.name)&&
                       boxes.Count(b=>b.text==name)==1&&Mark("试探性碰碰商品",0,490,360,150)&&BuyTabActive(picture)&&
                       boxes.Count(a=>a.text=="离开"&&Math.Abs(a.y+a.h*.5-y-157)<=a.h*.5+16&&
                           ExitPad(picture,x+142,a.y+a.h+16,a.y+a.h*.5))==1&&
                       rows.Count(s=>!s.Sold&&s.Price is >0)>=2&&
                       (await SarkazVendor.RecheckTitle(picture,x,(int)Math.Round(y),name).ConfigureAwait(false))?.id==item.id)
                        coveredHint=new Slot(item,null);
                }
                if(sold||marker||tag||trader&&leaving)rows.Add(new Slot(item,price,sold));
            }
        }
        return Quote(await Finish().ConfigureAwait(false));
    }
}
