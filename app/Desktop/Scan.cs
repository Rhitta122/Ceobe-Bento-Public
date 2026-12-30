namespace Tide;
public record Reading(Board? Map,Stage? Match,bool Ambiguous,string Message,Box[] Words,Item[] Goods,int Floor,int Width=0,int Height=0){
#if TIDE_STUDY_PREVIEW
    internal Box[] Anchors {get;init;}=Array.Empty<Box>();
#endif
    [System.Text.Json.Serialization.JsonIgnore] public BitmapSource? Frame {get;init;}
    internal Bento.Kitchen.IconCandidate? Hovered {get;init;}
    internal long IconTime {get;init;}
    public string Event {get;init;}="";
    public string Prompt {get;init;}="";
    internal IceScouting.Cue? ScoutPanel{get;init;}
    internal IceTempo Tempo{get;init;}
    internal Board? Glimpse{get;init;}
    internal bool PartsAlert=>Prompt is PartsOverload.Alert or PartsOverload.Unclear;
    internal bool MovementPanel{get;init;}
    internal const string MovementWait="移动提示 · 路线待核";
    internal bool MovementObscured{get;init;}
    internal bool CoveredTitle{get;init;}
    internal bool VerifiedSamiDetail{get;init;}
    internal HeldSheet? Held {get;init;}
    internal bool DrawerPending{get;init;}
    internal bool PartsOpening{get;init;}
    internal bool DrawerReview=>DrawerPending||Held is {ReviewOnly:true};
    internal Stall? Shop {get;init;}
    // A bottom-edge sale command interrupts the shelf. It is not a
    // price list or an observed trade, even with the old prices behind it.
    internal bool SalePending {get;init;}
    // An item rejected as part of a trader transition must not reappear via hover.
    internal bool VendorTransition {get;init;}
    internal const string PreviousBattle="上场关名待核";
    internal const string UnclearCard="详情难度待核";
    internal bool BlockItemHover => SalePending || VendorTransition || DrawerReview || Prompt is PreviousBattle or UnclearCard;
    internal SarkazRedReview.Hint[] RedChecks {get;init;}=Array.Empty<SarkazRedReview.Hint>();
    internal SarkazRedReview.Hint[] OrdinaryChecks {get;init;}=Array.Empty<SarkazRedReview.Hint>();
    internal int OrbitSpot{get;init;}
    internal CommandForecast.Meter? CommandMeter {get;init;}
    internal Box[] BattleBoxes{get;init;}=Array.Empty<Box>();
    internal Box[] BattleProof{get;init;}=Array.Empty<Box>();
    internal RosterReader.Result? RosterCandidates {get;init;}
}
// A parts drawer can contain relic names, action text and discarded-item toasts.
// Use the visible warning and current capacity, never a list of item names.
internal static class PartsOverload {
    internal const string Alert="零件箱超载";
    internal const string Advice=Alert+" · 暂时无法移动，请在游戏中整理零件，直到数量不超过上限";
    internal const string Compact=Alert+" · 请在游戏中整理";
    internal const string Unclear="零件箱容量待核";
    internal static string Label(Reading r)=>r.Prompt==Alert?Compact:"请核对零件箱容量";
    static readonly System.Text.RegularExpressions.Regex Ratio=new(
        @"(?<![0-9])0?([1-9][0-9]?)/([1-9][0-9]?)(?![0-9])",System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    internal static string? Notice(BitmapSource frame,Box[] words){
        if(Catalog.Topic!="blackflow"||words.Length<3)return null;
        int w=frame.PixelWidth,h=frame.PixelHeight;
        if(w<640||h<360||w>8192||h>8192||
            frame.Format!=PixelFormats.Bgra32&&frame.Format!=PixelFormats.Bgr32&&frame.Format!=PixelFormats.Pbgra32)return null;
        double X(Box b)=>(b.x+b.w*.5)/w;
        double Y(Box b)=>(b.y+b.h*.5)/h;
        bool Usable(Box b)=>b.text.Length is >0 and <=96&&b.w>0&&b.h>0&&b.x>=0&&b.y>=0&&
            b.x+b.w<=w+1&&b.y+b.h<=h+1&&b.h<=.064*h;
        // A split warning still belongs to a single row. Do not join the
        // separate right-hand toast or an item description in the next row.
        string Row(Box seed,double left,double right)=>string.Concat(words.Where(b=>Usable(b)&&
            X(b)>=left&&X(b)<=right&&Math.Abs(Y(b)-Y(seed))<=.012).OrderBy(b=>b.x).Select(b=>b.text))
            .Replace(" ","").Replace("　","").Replace('／','/');
        if(!words.Any(b=>Usable(b)&&Y(b) is >.08 and <.21&&X(b) is >.15 and <.64&&Hint(b)))return null;
        var quantity=words.FirstOrDefault(b=>Usable(b)&&X(b) is >.055 and <.25&&Y(b) is >.39 and <.61&&
            (b.text.Contains('/')||b.text.Contains('／')));
        bool over=false,context=false;
        if(quantity!=null){
            var label=Row(quantity,.01,.255);
            if(label.Count(c=>c=='/')>1)return null;
            // Prefer a complete fraction in a single box. Extra OCR fragments
            // from the label may otherwise turn "箱" + "19/18" into "619/18".
            var counts=Ratio.Matches(quantity.text.Replace('／','/'));
            if(counts.Count==0)counts=Ratio.Matches(label);
            if(counts.Count>1)return null;
            if(counts.Count==1){
                if(int.Parse(counts[0].Groups[1].Value)<=int.Parse(counts[0].Groups[2].Value))return null;
                over=true;
            }
            context=label.Contains("零件")||label.Contains('容')||words.Any(b=>Usable(b)&&
                X(b) is >.04 and <.24&&Y(b)-Y(quantity) is >.10 and <.29&&b.text.Length<=6&&b.text.Contains('价'));
        }
        foreach(var title in words){
            if(!Usable(title)||X(title) is <.155 or >.63||Y(title) is <.085 or >.205||!Hint(title))continue;
            string line=Row(title,.155,.63);
            bool full=line.Contains("过多")||line.Contains("件数")&&line.Contains('过');
            bool parts=line.Contains("零件")||line.Contains("件数");
            bool blocked=line.Contains("无法")&&line.Contains('动')||line.Contains("移动")&&line.Contains('无');
            bool warning=blocked&&(full||parts||line.Contains('过')||line.Contains('多'))||
                full&&parts&&line.Contains('无');
            bool drawer=words.Count(b=>Usable(b)&&Y(b) is >.16 and <.85&&X(b)>.22&&
                (b.text.Contains("估价")||b.text.Contains("可移动")||b.text.Contains("移动至")))>=2;
            if(!warning&&!(drawer&&line.Contains('过')&&line.Contains('零')))continue;
            int y=(int)(title.y+title.h*.5);
            if(!Banner(frame,y))continue;
            if(over&&context&&warning&&quantity!=null&&RedCount(frame,quantity))return Alert;
            // The lit grid is secondary evidence, not a counter. It cannot
            // authorize a discard or tell us which item the player removed.
            if(drawer&&LitGrid(frame))return Unclear;
        }
        return null;
    }
    // A parts detail can briefly reveal several real names on the darkened
    // grid behind it. Do not suggest importing that incomplete list.
    internal static bool FadingGrid(BitmapSource frame,Box[] words,Item[] loose,out bool opening){
        opening=false;
        int w=frame.PixelWidth,h=frame.PixelHeight;
        if(Catalog.Topic!="blackflow"||loose.Length<2||words.Length<4||
           w<640||h<360||w>8192||h>8192||Math.Abs(w/(double)h-16d/9)>.025||
           frame.Format!=PixelFormats.Bgra32&&frame.Format!=PixelFormats.Bgr32&&frame.Format!=PixelFormats.Pbgra32)return false;
        double X(Box b)=>(b.x+b.w*.5)/w;
        double Y(Box b)=>(b.y+b.h*.5)/h;
        bool GridWord(Box b)=>b.w>0&&b.h/h is >.009 and <.046&&
            b.x>=0&&b.y>=0&&b.x+b.w<=w+1&&b.y+b.h<=h+1;
        if(!words.Any(b=>GridWord(b)&&b.text=="收起"&&X(b) is >.52 and <.57&&Y(b) is >.95 and <.994))return false;
        bool moving=words.Any(b=>GridWord(b)&&X(b) is >.23 and <.99&&Y(b) is >.16 and <.84&&b.text.Contains("移动"));
        if(!moving){
            // A centered reward transition can hide all the movement text.
            // Require both independent prompts in their own screen regions.
            bool full=words.Any(b=>GridWord(b)&&b.text=="零件箱已超载"&&X(b) is >.76 and <.93&&Y(b) is >.08 and <.18);
            if(!full||!words.Any(b=>GridWord(b)&&(b.text.Trim('“','”','"') is "已领取所有奖励" or "已領取所有奖励")&&
               X(b) is >.45 and <.55&&Y(b) is >.51 and <.64))return false;
        }
        var names=words.Where(b=>GridWord(b)&&X(b) is >.175 and <.933&&Y(b) is >.28 and <.87&&
            Math.Abs(Math.IEEERemainder(Y(b)-.303,.1815))<.015&&
            loose.Any(i=>i.type=="零件"&&i.name==b.text)).ToArray();
        if(names.Select(b=>b.text).Distinct().Take(2).Count()<2)return false;
        static int Light(byte[] data,int i)=>(77*data[i+2]+150*data[i+1]+29*data[i]+128)>>8;
        bool alpha=frame.Format!=PixelFormats.Bgr32;
        int Peak(Int32Rect rect){
            byte[] data=Pixels(frame,rect);
            int peak=0,low=255;
            for(int i=0;i<data.Length;i+=4){
                if(alpha&&data[i+3]<200)return 256;
                int light=Light(data,i);
                peak=Math.Max(peak,light);low=Math.Min(low,light);
            }
            // A flat field cannot establish a real caption or control.
            return peak-low>=32?peak:256;
        }
        int bottom=Peak(new Int32Rect(w/2,h*95/100,w/10,h*4/100));
        if(bottom is <64 or >255)return false;
        int brightest=0;
        foreach(var b in names){
            int x=(int)b.x,y=(int)b.y,dx=Math.Min(w-x,(int)Math.Ceiling(b.w)+1),dy=Math.Min(h-y,(int)Math.Ceiling(b.h)+1);
            if(dx<1||dy<1)return false;
            brightest=Math.Max(brightest,Peak(new Int32Rect(x,y,dx,dy)));
            if(brightest>=220)return false;
        }
        // While opening, a bright fixed menu can coexist with a faint
        // inventory and the previous map. Keep the separate live HUD reader.
        if(bottom>=226){
            opening=brightest*5<bottom*4;
            return opening;
        }
        if(!moving)return false;
        // Uniformly darkening a normal grid is insufficient. The middle
        // must also be lit over a broad area relative to the footer.
        var band=Pixels(frame,new Int32Rect(w*28/100,h*42/100,w*32/100,h*16/100));
        int lit=0;
        for(int i=0;i<band.Length;i+=4){
            if(alpha&&band[i+3]<200)return false;
            if(Light(band,i)*6>bottom)lit++;
        }
        return lit*5>=2*(band.Length/4);
    }
    static bool Hint(Box b)=>b.text.Contains('过')||b.text.Contains("无法")||b.text.Contains("移动");
    static bool Red(byte[] p,int i)=>p[i+2]>70&&p[i+2]-p[i+1]>42&&p[i+2]-p[i]>30;
    static byte[] Pixels(BitmapSource frame,Int32Rect rect){
        byte[] data=new byte[rect.Width*rect.Height*4];
        frame.CopyPixels(rect,data,rect.Width*4,0);
        return data;
    }
    static bool Banner(BitmapSource frame,int y){
        int w=frame.PixelWidth,h=frame.PixelHeight;
        // Require contrast beyond the strip. A reddish transition covering
        // this whole area is not a visible modal warning.
        int radius=h/22;
        var rect=new Int32Rect(w*31/100,y-radius,w*16/100,2*radius+1);
        var data=Pixels(frame,rect);
        int inside=0,outside=0;
        bool alpha=frame.Format!=PixelFormats.Bgr32;
        for(int j=0;j<rect.Height;j++){
            int dy=Math.Abs(j-radius);
            if(dy>h/90&&dy<radius-h/140)continue;
            for(int x=0;x<rect.Width;x++){
                int i=4*(j*rect.Width+x);
                if(alpha&&data[i+3]<200)return false;
                if(Red(data,i)){
                    if(dy<=h/90)inside++;
                    else outside++;
                }
            }
        }
        return inside>.46*rect.Width*(2*(h/90)+1)&&outside<.3*rect.Width*2*(h/140+1);
    }
    static bool RedCount(BitmapSource frame,Box b){
        int start=Math.Max(0,(int)(b.x-b.h));
        var rect=new Int32Rect(start,(int)b.y,Math.Min(frame.PixelWidth,(int)(b.x+b.w))-start,
            Math.Min(frame.PixelHeight-(int)b.y,(int)b.h));
        if(rect.Width<5||rect.Height<2)return false;
        var data=Pixels(frame,rect);
        int red=0,dark=0;
        bool alpha=frame.Format!=PixelFormats.Bgr32;
        for(int i=0;i<data.Length;i+=4){
            if(alpha&&data[i+3]<200)return false;
            if(Red(data,i))red++;
            if(Math.Max(data[i],Math.Max(data[i+1],data[i+2]))<65)dark++;
        }
        int n=rect.Width*rect.Height;
        return red>=Math.Max(3,.009*n)&&dark>.38*n&&red<.38*n;
    }
    static bool LitGrid(BitmapSource frame){
        int w=frame.PixelWidth,h=frame.PixelHeight;
        var rect=new Int32Rect(w/32,h*47/100,w*21/100,h*29/100);
        var data=Pixels(frame,rect);
        bool alpha=frame.Format!=PixelFormats.Bgr32;
        int prior=0,last=0,start=-1;
        for(int y=0;y<rect.Height;y++){
            int red=0;
            for(int x=0;x<rect.Width;x++){
                int i=4*(y*rect.Width+x);
                if((!alpha||data[i+3]>=200)&&Red(data,i))red++;
            }
            if(red>=rect.Width*.135){
                if(start<0)start=y;
            }else if(start>=0){
                int mid=(start+y)/2;
                if((y-start)/(double)h is >.008 and <.04){
                    if(prior>0&&(mid-last)/(double)h is >.027 and <.057&&Math.Abs(mid-2*last+prior)<.009*h)return true;
                    prior=last;last=mid;
                }
                start=-1;
            }
        }
        return false;
    }
}
public static class Scanner {
    // Null selects the scrolling reader. An extra name in the regular grid
    // must never turn a covered or spent item back into a checked item.
    internal static HeldSheet? AlternativePanel(HeldSheet? panel,HeldSheet? drawer,HashSet<string>? covered){
        if(panel==null||panel.Items.Length==0)return null;
        var grid=drawer?.Drawer;
        bool Blocked(Item i)=>covered?.Contains(i.id)==true||grid?.Retire.Contains(i.id)==true;
        if(drawer!=null&&panel.Items.All(i=>Blocked(i)||drawer.Items.Any(d=>d.id==i.id)))return null;
        if(grid==null&&covered is not {Count:>0})return panel;
        var kept=panel.Items.Where(i=>!Blocked(i)).ToArray();
        if(kept.Length==0)return null;
        return panel with{Items=kept,Unread=panel.Unread+panel.Items.Length-kept.Length,ReviewOnly=true};
    }

    // Only classify loose names here. A real inventory, shop, map or stage
    // has its own stronger recognition path. No item, price or action is inferred.
    internal static string? PendingItems(int width,int height,Box[] words,Item[] items){
        if(Catalog.Topic!="blackflow"||width<=0||height<=0||items.Length==0||
           words.Any(b=>b.text.Contains("已持有")))return null;
        double X(Box b)=>(b.x+b.w*.5)/width;
        double Y(Box b)=>(b.y+b.h*.5)/height;
        bool At(Box b,double x,double y,double dx=.029,double dy=.021)=>
            b.w>0&&b.h>0&&Math.Abs(X(b)-x)<=dx&&Math.Abs(Y(b)-y)<=dy;
        string Clean(Box b)=>b.text.Replace(" ","");
        bool Heading(Box b)=>items.Any(i=>i.name.Length>=2&&i.name==Clean(b));
        bool Family(Box b)=>new[]{"加工品","自然物","概念体"}.Any(Clean(b).Contains);
        // The selected relic in 失与得 is a prospective cost. A highlighted
        // offer is neither an inventory list nor proof of a completed trade.
        bool ExchangeName(Box b)=>At(b,.24,.675,.057,.023)&&
            items.Any(i=>i.type=="收藏品"&&i.name.Length>=2&&Clean(b)==i.name);
        if(words.Any(ExchangeName)&&
           words.Any(b=>At(b,.744,.800,.052,.026)&&Clean(b) is "以上收藏品可供交换" or "以上收藏品司供交换")&&
           !words.Any(b=>Clean(b).Contains("已持有"))){
            bool title=words.Any(b=>At(b,.28,.265,.04,.025)&&Clean(b)=="失与得");
            bool list=words.Any(b=>At(b,.75,.25,.04,.025)&&Clean(b)=="收藏品列表");
            bool Marked(string text){
                if(text=="已选择")return list||title;
                if(!title||!text.EndsWith("选择",StringComparison.Ordinal))return false;
                // A faint prefix may have been lost or read as punctuation.
                // Do not turn a negation or an instruction into a selection.
                return text=="乍选择"||text[..^2].All(c=>char.IsPunctuation(c)||char.IsSymbol(c));
            }
            bool selected=words.Any(b=>At(b,.166,.675,.018,.02)&&Marked(Clean(b)));
            if(selected)return "失与得 · 交换候选，结束后再核对持有";
        }
        // The unclaimed row is separate from the two centred choice cards.
        // A neighbour needs independent evidence in its own column. No
        // amount or inventory change follows from a reward card.
        if(items.Length==1&&items[0] is {type:"收藏品"} reward&&reward.name.Length>=2&&
           !words.Any(b=>Clean(b) is "已使用" or "已售罄" or "批量出售" or "确认出售" or "确认购买"||
               Clean(b).Contains("已持有"))){
            bool CardName(Box b){
                var label=Clean(b);
                if(label==reward.name)return true;
                // If the ordinary reader already yielded an OCR alias, tie
                // that match to this title rather than to the description.
                return label.Length>=4&&reward.name.Length>=4&&label.StartsWith(reward.name[..4],StringComparison.Ordinal)&&
                    RelicBridge.Names(new[]{label}).Any(i=>i.id==reward.id);
            }
            var row=words.Where(b=>At(b,.49,.488,.423,.029)&&b.w/width<.165).ToArray();
            foreach(var card in row.Where(CardName)){
                double x=X(card);
                bool aligned=Math.Abs((x-.149)/.1678-Math.Round((x-.149)/.1678))<=.13;
                bool Button(double column,string verb)=>words.Any(b=>{
                    if(!At(b,column,.699,.021,.028))return false;
                    var t=Clean(b);
                    return t==verb||t.Length<=5&&t.Trim('0','C','D','〔','〕')==verb;
                });
                bool take=Button(x,"收下");
                bool exit=words.Any(b=>Clean(b)=="直接离开"&&Y(b) is >.53 and <.59&&X(b)>X(card)+.12);
                var anchors=new Dictionary<int,string>();
                bool ticketButton=false;
                foreach(var other in row){
                    // Use relative spacing while the row is still sliding.
                    double col=X(other);
                    int gap=(int)Math.Round((col-x)/.1678);
                    if(gap==0||Math.Abs((col-x)-gap*.1678)>.014)continue;
                    var title=Clean(other).Trim('“','”','"');
                    bool choice=title=="抉择",ticket=title.Length==5&&title.EndsWith("招募券",StringComparison.Ordinal);
                    if(!(choice||ticket||title is "源石锭" or "目标生命"))continue;
                    var subtitle=(choice||ticket)?words.Where(b=>At(b,col,.544,.024,.022)&&
                        (choice?Clean(b) is "选择一个零件" or "选择一个收藏品":
                        Clean(b)=="招募一个"+title[..2]+"干员")).Select(Clean).FirstOrDefault():null;
                    bool hint=subtitle is not null;
                    bool button=Button(col,choice?"选择":"收下");
                    if(take&&button||aligned&&(take&&(hint||exit)||hint&&(button||exit)))
                        return "奖励卡片 · 领取后请核对实际持有";
                    if(hint)anchors[gap]=choice?subtitle!:"招募";
                    if(gap==1&&ticket&&button)ticketButton=true;
                }
                // Both card titles and both subtitles must agree. Two
                // copies of one prompt cannot substitute for the other.
                if(aligned&&anchors.Values.Contains("招募")&&anchors.Values.Any(t=>t.StartsWith("选择一个",StringComparison.Ordinal)))
                    return "奖励卡片 · 领取后请核对实际持有";
                // During the fade, a covered ticket description needs both
                // distinct labelled choice columns to the left of this card.
                if(aligned&&ticketButton&&anchors.GetValueOrDefault(-2)=="选择一个零件"&&
                   anchors.GetValueOrDefault(-1)=="选择一个收藏品")
                    return "奖励卡片 · 领取后请核对实际持有";
            }
        }
        bool left=words.Any(b=>At(b,.40,.46)&&Heading(b));
        bool right=words.Any(b=>At(b,.60,.46)&&Heading(b));
        if(left||right){
            bool twoCards=left&&right&&(
                words.Any(b=>At(b,.50,.46,.02)&&Clean(b)=="或是")||
                new[]{.40,.60}.All(x=>words.Any(b=>At(b,x,.67)&&Clean(b) is "收下" or "获得")));
            bool fading=words.Any(b=>At(b,.32,.49,.21)&&Clean(b).Trim('“','”')=="抉择")&&(
                new[]{.36,.56}.All(x=>words.Any(b=>At(b,x,.21)&&Family(b)))||
                (words.Any(b=>At(b,.15,.54)&&Clean(b) is "选择一个零件" or "选择一个收藏品")&&
                 words.Any(b=>At(b,.33,.56)&&Clean(b)=="直接离开")));
            if(twoCards||fading)return "战后抉择 · 领取后请核对实际持有";
        }
        foreach(var label in words.Where(b=>At(b,.45,.40,.047))){
            var part=items.FirstOrDefault(i=>i.type=="零件"&&i.name==Clean(label));
            if(part==null)continue;
            // In a fading detail panel the category or the discard button can
            // vanish first. Require exact effect text under the same title.
            var descriptions=words.Where(b=>At(b,.51,.46,.10)&&Clean(b).Length>=6).ToArray();
            if(descriptions.Length==0)continue;
            bool aligned=Math.Abs(label.x/width-.42)<.014&&descriptions.Any(b=>
                Math.Abs((b.x-label.x)/width)<.016&&Clean(b).Length>=8&&
                (part.desc??"").Replace(" ","").Contains(Clean(b),StringComparison.Ordinal));
            if(aligned||words.Any(b=>At(b,.35,.31)&&Family(b))||words.Any(b=>At(b,.51,.66)&&Clean(b)=="丢弃"))
                return "零件详情 · 请收起弹窗后再核对零件箱";
        }
        // As the movement drawer fades, the map may be visible through part names.
        // Only suppress a loose inventory hint. Keep the map and wallet gates separate.
        if(items.All(i=>i.type=="零件"&&i.name.Length>=2)&&
           !words.Any(b=>Clean(b).Contains("已持有"))){
            bool Caption(Box b)=>b.w>0&&b.h>0&&X(b) is >.035 and <.70&&Y(b) is >.18 and <.89&&
                Clean(b) is "作战" or "紧急作战" or "不期而遇" or "未知的诡秘" or "未知的凶戾" or "命运所指";
            bool RightName(Box b)=>b.w>0&&b.h>0&&(double)b.h/height is >.010 and <.028&&
                X(b) is >.885 and <.918&&Y(b) is >.27 and <.95;
            bool MovementLine(Box b){
                if(b.w<=0||b.h<=0||(double)b.x/width is <.69 or >.82||Y(b) is <.18 or >.94)return false;
                var s=Clean(b);
                int k=s.LastIndexOf('动');
                return s.Contains("可移动")||s.Contains("移动至")||
                    k>=0&&k+2<s.Length&&s[k+1] is >='1' and <='9'&&s[k+2]=='次';
            }
            // On a narrow row the adjacent caption can be illegible. The same
            // movement row still has a remaining-use badge above the text.
            bool MovementCard(Box line)=>Clean(line).Contains("可移动")&&
                words.Any(b=>b.w>0&&b.h>0&&(double)b.w/width<.13&&(double)b.x/width is >.69 and <.79&&
                    Y(line)-Y(b) is >.055 and <.116&&Remaining(Clean(b)))&&
                words.Any(b=>b.w>0&&b.h>0&&X(b) is >.68 and <.93&&Y(b) is >.055 and <.18&&
                    Clean(b).StartsWith("行动力",StringComparison.Ordinal));
            static bool Remaining(string s){
                int i=s.IndexOf('余');
                return s.Length<=9&&i>=0&&i+2<s.Length&&s[i+1] is >='1' and <='9'&&s[i+2]=='次';
            }
            var names=words.Where(Heading).ToArray();
            if(items.All(i=>names.Any(b=>Clean(b)==i.name))&&names.All(RightName)&&
               words.Any(a=>Caption(a)&&words.Any(b=>Caption(b)&&
                   (Math.Abs(X(a)-X(b))>.05||Math.Abs(Y(a)-Y(b))>.09)))&&
               words.Any(a=>MovementLine(a)&&names.Any(b=>Y(b)-Y(a) is >.008 and <.086)&&
                   (words.Any(b=>MovementLine(b)&&Math.Abs(Y(b)-Y(a)) is >.115 and <.56)||MovementCard(a))))
                return "移动方式切换中 · 请等地图稳定后再读";
        }
        return null;
    }

    internal static string? OtherItemContext(int width,int height,Box[] words){
        if(Catalog.Topic!="blackflow"||width<=0||height<=0)return null;
        double X(Box b)=>(b.x+b.w*.5)/width;
        double Y(Box b)=>(b.y+b.h*.5)/height;
        if(words.Any(b=>X(b) is >.53 and <1&&Y(b) is >.50 and <1&&b.text.Contains("剩余可放置角色"))&&
            words.Any(b=>X(b) is >0 and <.38&&Y(b) is >.18 and <.82&&b.text.StartsWith("攻击",StringComparison.Ordinal)&&b.text.Any(char.IsDigit)))
            return "作战部署中 · 同名单位不计入背包";
        var choices=words.Where(b=>X(b) is >.45 and <1&&Y(b) is >.10 and <.88&&
            b.text.Replace(" ","").Contains("获得收藏品")).ToArray();
        if(choices.Any(a=>choices.Any(b=>Math.Abs(Y(a)-Y(b))>.085)))
            return "事件选项 · 领取后请核对实际持有";
        return null;
    }
    // A downsampled inset may preserve only three characters of its heading.
    // This hint only unlocks the zoom-grid check. No change to floor, route,
    // balance, or the scene chosen by normal OCR.
    internal static int InsetHeading(Box[] words,int width,int height,int hint){
        if(Catalog.Topic!="blackflow"||height<395||width<1||words.Length<3)return 0;
        int found=0;
        foreach(var b in words){
            if(b.text.Length is <3 or >6||b.y<0||b.y>height*.18||b.h<=0||b.h>height*.07||
                b.x+b.w*.5<width*.28||b.x+b.w*.5>width*.72)continue;
            for(int i=1;i<=5;i++){
                string name=Catalog.BlackNames[i];
                bool close=b.text.Length==name.Length-1&&name.StartsWith(b.text,StringComparison.Ordinal);
                if(!close&&b.text.Length==name.Length){
                    int misses=0;
                    for(int j=0;j<name.Length;j++)if(name[j]!=b.text[j])misses++;
                    close=misses<=1;
                }
                if(!close)continue;
                if(found!=0&&found!=i||hint!=0&&hint!=i)return 0;
                found=i;
            }
        }
        return found;
    }
    // The movement notification alone is not a panel. Delay only when at least
    // one road in the recognized floor's base layout is also missing. Extra
    // connected regions cannot make up for a missing main route by count.
    internal static bool MovementNotice(Box[] words,int width,int height){
        if(Catalog.Topic!="blackflow"||width<1||height<1)return false;
        foreach(var z in words){
            if(!(z.w>=width*.055&&z.w<=width*.27&&z.h>=height*.012&&z.h<=height*.06&&
               z.x>=width*.70&&z.x+z.w<=width&&z.y>=height*.075&&z.y+z.h<=height*.39))continue;
            var t=z.text.Replace(" ","").Replace("　","");
            if(t is "已切换移动方式" or "已卸下加工品并切换为" or "自动切换为徒步" or "自动切换为徒步跋涉模式")return true;
        }
        return false;
    }
    internal static bool WaitForMovement(Board map,Box[] words,int width,int height){
        if(Catalog.Topic!="blackflow"||width<1||height<1||map.rewrite||
           map.template?.StartsWith("floor-",StringComparison.Ordinal)!=true)return false;
        return MovementNotice(words,width,height)&&map.Valid()&&map.nodes.All(n=>n.row is >=0 and <16&&n.col is >=0 and <32)&&
            Catalog.Maps.Any(m=>m.floor==map.floor&&m.id==map.template)&&!AtlasSweep.LayoutCovered(map);
    }
    // During the Blackflow movement drawer the grid remains visible. Its action
    // icons and the words 险路尽头 are not additional nodes on the right.
    internal static bool MovementDrawer(Box[] words,int width,int height){
        if(Catalog.Topic!="blackflow"||width<1||height<1)return false;
        var text=string.Concat(words.Where(z=>z.x>=width*.62&&z.y<height*.58)
            .OrderBy(z=>z.y).Select(z=>z.text)).Replace(" ","");
        if(text.Contains("选择移动方式")||
            (text.Contains("强制触发追猎")&&(text.Contains("连通的节点")||text.Contains("徒步跋涉"))))return true;
        // Watermarks and in-game notifications can cover one or both controls.
        // A switch notification or a part description by itself is not a drawer.
        bool button=false,heading=false;
        List<Box>? counts=null;
        foreach(var z in words){
            if(z.w<=0||z.h<=0||z.x<width*.48||z.x>=width||z.y<0||z.y>=height)continue;
            var s=z.text.Replace(" ","").Replace("　","");
            // In a stream the title may lie further left. Only extend the
            // search area for a near-complete title AND its stamina line.
            if(z.y<height*.14&&s.Contains("择移动方式")&&
                words.Any(o=>o.w>0&&o.h>0&&o.x>=z.x-width*.04&&o.x<z.x+width*.20&&o.x<width&&
                    o.y-z.y>height*.043&&o.y-z.y<height*.19&&o.text.Contains("行动力")))return true;
            if(z.x<width*.62)continue;
            if(z.x>=width*.80&&z.y/height is >=.09 and <.28&&s.Contains("直接耗尽"))button=true;
            if(z.x<width*.79){
                if(z.y<height*.14&&s.StartsWith("选择移动",StringComparison.Ordinal))heading=true;
                if(z.y/height is >=.09 and <.28&&
                    (s.Contains("强制触发追猎")||s.StartsWith("行动力",StringComparison.Ordinal)))heading=true;
                if(z.y/height is >.23 and <.5&&s.Contains("相等的行动力"))heading=true;
            }
            if(button&&heading)return true;
            // OCR sometimes splits the + and 剩 from 余N次. A long line
            // mentioning a remaining count in a sales list is not a badge.
            if(z.x>width*.81||z.y<height*.18||z.w>width*.12||s.Length>9)continue;
            int i=s.IndexOf('余');
            if(i>=0&&i+2<s.Length&&s[i+1] is >='0' and <='9'&&s[i+2]=='次')
                (counts??=new()).Add(z);
        }
        if(counts==null||(!button&&counts.Count<2))return false;
        List<Box>? valid=null;
        foreach(var z in counts){
            if(!words.Any(o=>o.w>0&&o.h>0&&o.y-z.y>height*.022&&o.y-z.y<height*.15&&
                o.y<height&&Math.Abs(o.x-z.x)<width*.065&&
                (o.text.Contains("可移动")||o.text.Contains("传送至")||o.text.Contains("动至")||
                 o.text.Contains("载后能")||o.text.Contains("載后能"))))continue;
            if(button||valid?.Any(row=>Math.Abs(row.x-z.x)<width*.044&&
                Math.Abs(row.y-z.y)/height is >.13 and <.48)==true)return true;
            (valid??=new()).Add(z);
        }
        return false;
    }
    public static string Runtime=Path.Combine(Catalog.Base,"runtime","python.exe");
    // The battle drawer repeats a map caption in its heading. In a clipped
    // view this can look like another column. A sparse map alone is valid.
    internal static Reading? SamiCombatDetail(Reading read,string warning=""){
        if(!Catalog.Sami||read.Map is not {template:"sami"} map||
           read.Width<=0||read.Height<=0)return null;
        double Y(Box b)=>(b.y+.5*b.h)/read.Height;
        var right=read.Words.Where(b=>(b.x+.5*b.w)/read.Width is >.65 and <=1&&Y(b) is >.07 and <=1)
            .Select(b=>b with{text=SamiVision.Caption(b.text.Replace(" ",""))}).ToArray();
        bool enemy=right.Any(b=>b.text.Contains("敌方情报"));
        bool go=right.Any(b=>b.text.Contains("出发前往")||b.text.Contains("出发湔往"));
        bool details=enemy&&go||(enemy||go)&&right.Any(b=>b.text=="地图");
        // Notifications can obscure the selected title. Two left-hand stage
        // captions next to the drawer do not establish which one was selected.
        bool covered=enemy&&map.auto&&map.edges.Count==0&&map.nodes.Count>0&&map.nodes.All(n=>n.x<.64)&&
            right.Any(b=>Y(b)<.30&&b.text.Contains("勘察"))&&
            (details||right.Any(b=>b.text.Contains("附加条件"))||
             right.Count(b=>Y(b) is >.28 and <.46&&b.text.Length>=10)>=2);
        if(!details&&!covered)return null;
        var header=right.Where(b=>Y(b)<.34).ToArray();
        var names=Catalog.Stages.Where(s=>map.floor==8||SamiMemory.InRegion(s,map.floor))
            .Select(s=>s.name).ToHashSet();
        var titles=header.Where(b=>names.Contains(b.text)).DistinctBy(b=>b.text).ToArray();
        var kinds=header.Where(b=>b.text is "普通作战" or "作战" or "紧急作战" or "紧急").ToArray();
        if(titles.Length==0&&kinds.Length==0){
            if(!covered)return null;
            return read with{Map=null,Frame=null,Glimpse=null,Match=null,CoveredTitle=true,
                Words=read.Words.Where(b=>!names.Contains(SamiVision.Caption(b.text))).ToArray(),
                Message=warning+"战前详情 · 标题被遮挡，保留上次地图"};
        }
        if(!details)return null;
        if(map.edges.Count!=0){
            // One intact vertical lane can survive behind the detail drawer.
            // A large, unlinked heading is the only allowed point on its right.
            if(!enemy||!go||titles.Length!=1||kinds.Length==0||titles[0].h/read.Height<.031||
               map.source!="可见节点"||!map.auto||map.nodes.Count<3||!map.Valid()||
               map.edges.Any(e=>!SamiLinks.IsVertical(map,e)))return null;
            int last=map.nodes.Count-1;var label=map.nodes[last];
            if(label.type!=titles[0].text||label.current||label.x<.70||label.y>.27||
               map.edges.Any(e=>e.Contains(last))||map.nodes.Take(last).Any(n=>n.x>.64)||
               Math.Abs(label.x-((titles[0].x+titles[0].w)/read.Width-.079))>.02||
               Math.Abs(label.y-(Y(titles[0])-.063))>.02)return null;
        }
        // Only the drawer can identify the selected stage. Other visible
        // captions, including an emergency elsewhere on the map, do not vote.
        bool normal=kinds.Any(b=>b.text is "普通作战" or "作战");
        bool urgent=kinds.Any(b=>b.text is "紧急作战" or "紧急");
        var stage=titles.Length==1&&!(normal&&urgent)
            ?Catalog.Match(titles.Concat(kinds).ToArray(),out _):null;
        if(stage!=null&&(normal&&stage.kind!="普通"||urgent&&stage.kind!="紧急"))stage=null;
        string hint=stage!=null?stage.Label:titles.Length==1?titles[0].text+" · 请核对作战变体":"请核对关名";
        // Manual ambiguous-stage lookup also scans Words. Avoid selecting a
        // different stage from the obscured map, while retaining HUD evidence.
        bool ambiguous=stage==null&&titles.Length==1;
        var words=ambiguous?read.Words.Where(b=>!names.Contains(SamiVision.Caption(b.text))).Append(titles[0]).ToArray():read.Words;
        return read with{Map=null,Frame=null,Match=stage,Ambiguous=ambiguous,Words=words,
            Message=warning+"战前详情 · "+hint+" · 保留上次地图"};
    }
    // Narrow UI: rerun OCR only over the play field, keep label candidates
    // out of the operator, stage, balance and item readers. A second crop
    // from this image never counts as a second captured frame.
    internal static bool CanRetestFloor(int w,int h,int hint,int floor,int count,Box[] raw){
        if(Catalog.Topic!="blackflow"||hint is not (0 or 1)||floor!=1||h is <480 or >1600||
            w*10<h*16||w*100>h*173||count is <1 or >2||raw.Length>80)return false;
        bool Footer(string word)=>raw.Any(z=>z.y>h*.82&&z.text.Contains(word));
        return Footer("收藏品")&&Footer("编队")&&raw.Any(z=>z.y<h*.19&&z.x>w*.71&&z.text.Contains("行动力"))&&
            raw.Any(z=>z.y<h*.09&&z.x>w*.28&&z.x<w*.66&&z.text==Catalog.Names[1])&&
            raw.Any(z=>z.y>h*.15&&z.y<h*.83&&z.text is "险路尽头" or "陰路尽头")&&
            !raw.Any(z=>z.text.Contains("前往")||z.text.Contains("敌方情报")||z.text.Contains("选择移动")||
                z.text.Contains("刷新")||z.text.Contains("价格")||z.text.Contains("购买")||z.text.Contains("已领取"));
    }
    static async Task<Board?> CheckCompactFloor(BitmapSource src,Box[] raw,int hint){
        int dx=(int)(src.PixelWidth*.12),dy=src.PixelHeight/7;
        int w=src.PixelWidth-2*dx,h=src.PixelHeight-2*dy;
        var crop=new CroppedBitmap(src,new System.Windows.Int32Rect(dx,dy,w,h));
        var image=new FormatConvertedBitmap(crop,PixelFormats.Bgra32,null,0);
        var pixels=new byte[w*h*4];image.CopyPixels(pixels,w*4,0);
        for(int i=0;i<pixels.Length;i+=4){
            byte c=(byte)(Math.Min(pixels[i],Math.Min(pixels[i+1],pixels[i+2]))>=105?255:0);
            pixels[i]=pixels[i+1]=pixels[i+2]=c;
        }
        var center=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4);
        center.Freeze();
        var reread=await LocalVision.Read(center).ConfigureAwait(false);
        var support=reread.Where(z=>z.text=="作战"&&z.w/z.h is >=1.5 and <=2.5&&z.h*720/src.PixelHeight is >=8 and <=24)
            .Select(z=>z with{x=z.x+dx,y=z.y+dy,text="crop:作战"})
            .Where(z=>!raw.Any(n=>Math.Abs(n.x+n.w/2-z.x-z.w/2)<z.w&&Math.Abs(n.y-z.y)<z.h))
            .ToArray();
        if(support.Length is <2 or >6)return null;
        LiveFrameDeadline.CheckActive();
        var candidate=await BlackFrames.Read(src,raw.Concat(support).ToArray(),hint).ConfigureAwait(false);
        return ForestScout.FirstShape(candidate)?candidate:null;
    }
    // Map nodes behind a stage detail card have their own difficulty labels.
    // Only the caption directly above this card's title describes the selected stage.
    internal static (Stage? match,bool ambiguous,bool reread) CardDifficulty(Box title,Box[] words){
        double h=title.h;
        if(h<=0||!double.IsFinite(h))return(null,true,false);
        var labels=words.Where(z=>Math.Abs(z.x-title.x)<=h*.24&&
            z.y>=title.y-1.18*h&&z.y+z.h<=title.y+.06*h&&z.h>=.34*h&&z.h<=.9*h&&
            z.text is "普通作战" or "作战" or "紧急作战" or "紧急").ToArray();
        if(labels.Length==0)return(null,true,true);
        if(labels.Length!=1)return(null,true,false);
        Box label=labels[0];
        double perLetter=label.w/(h*label.text.Length);
        if(perLetter is <.39 or >.85||label.text=="紧急")return(null,true,true);
        var pick=Catalog.Match(new[]{title,label},out bool undecided);
        if(pick==null||undecided||pick.kind!=(label.text=="紧急作战"?"紧急":"普通"))return(null,true,false);
        return(pick,false,false);
    }
    static string BattleTitleKey(string s)=>string.Concat(s.Where(c=>char.IsLetterOrDigit(c)||c=='·'));
    // Blackflow also prints the last stage above the lower-left victory
    // banner. Its generic 作战 label does not identify the difficulty.
    internal static Reading FilterBattleResult(Reading r){
        if(Catalog.Topic!="blackflow"||r.Width<=0||r.Height<=0||r.Map!=null||r.Glimpse!=null||
           r.Shop!=null||r.Held!=null||r.Prompt!=""||r.Event!=""||
           r.Match==null&&!r.Ambiguous&&r.Goods.Length==0)return r;
        double w=r.Width,h=r.Height;
        bool banner=r.Words.Any(b=>ResultBanner(b,w,h,0));
        if(!banner){
            // The banner can be obscured by a reward animation. Suppress
            // only a title found exclusively in the result-title position.
            if(r.Match is not {} stage)return r;
            var title=BattleTitleKey(stage.name);
            var matches=r.Words.Where(b=>BattleTitleKey(b.text)==title).ToArray();
            if(matches.Length==0||!matches.All(b=>b.x>=0&&b.x<=w*.18&&b.w>0&&b.x+b.w<=w*.34&&
                b.y>=h*.63&&b.y+b.h<=h*.84&&b.h>=h*.015&&b.h<=h*.06))return r;
        }
        return PreviousStage(r,banner);
    }
    static bool ResultBanner(Box b,double w,double h,int top)=>b.text=="成功通过"&&
        b.x>=0&&b.x<=w*.18&&b.x+b.w<=w*.42&&b.y+top>=h*.63&&b.y+top+b.h<=h&&
        b.h>=h*.045&&b.h<=h*.14&&b.w>=b.h*2.5&&b.w<=b.h*5.6;
    static Reading PreviousStage(Reading r,bool banner){
        return r with{Match=null,Ambiguous=false,Goods=Array.Empty<Item>(),Prompt=Reading.PreviousBattle,
            Message=banner?"战后结算 · 查下一关请展开地图节点":"左下关名待核 · 请展开关卡详情重读"};
    }
    // A dark reward transition can leave only the previous title, with its
    // OCR box shifted upwards. Re-read just the same frame's result strip.
    // The second pass may veto that title, never supply a title or an item.
    static async Task<Reading> CheckDimResult(Reading r,BitmapSource image){
        if(Catalog.Topic!="blackflow"||r.Match is not {} stage||r.Words.Length!=1||
           r.Map!=null||r.Glimpse!=null||r.Shop!=null||r.Held!=null||r.Prompt!=""||r.Event!="")return r;
        var title=r.Words[0];
        int w=image.PixelWidth,h=image.PixelHeight;
        if(w<3||h<3||title.x<0||title.x>w*.18||title.w<=0||title.x+title.w>w*.34||
           title.y<h*.55||title.y>=h*.63||title.h<h*.015||title.h>h*.06||
           BattleTitleKey(title.text)!=BattleTitleKey(stage.name))return r;
        int top=h*55/100;
        LiveFrameDeadline.CheckActive();
        try{
            var crop=new CroppedBitmap(image,new System.Windows.Int32Rect(0,top,w*42/100,h-top));
            crop.Freeze();
            var part=await LocalVision.Read(crop).ConfigureAwait(false);
            LiveFrameDeadline.CheckActive();
            return part.Any(b=>ResultBanner(b,w,h,top))?PreviousStage(r,true):r;
        }catch(Exception ex)when(ex is not OutOfMemoryException and not OperationCanceledException){
            LiveFrameDeadline.CheckActive();
            return PreviousStage(r,false);
        }
    }
    // F5 and imported screenshots may accept a board below the automatic
    // threshold. An open battle card can cover several columns of that
    // board. Keep the normal stage/variant checks, never persist the crop.
    internal static bool CoveredByBattleCard(Stage? stage,bool ambiguous,Box[] words,int width,int height){
        if(Catalog.Topic!="blackflow"||width<=0||height<=0||stage==null&&!ambiguous)return false;
        foreach(var title in words){
            if(title.x<=width*.52||title.x>=width*.95||title.y<=height*.06||title.y>=height*.31||
               title.h<height*.02||title.h>height*.061||title.w<=title.h*1.4||title.x+title.w>width)continue;
            var name=BattleTitleKey(title.text);
            if(name.Length<2||(stage!=null?BattleTitleKey(stage.name)!=name:!Catalog.Stages.Any(t=>BattleTitleKey(t.name)==name)))continue;
            double h=title.h;
            if(stage!=null&&CardDifficulty(title,words).match?.id==stage.id)return true;
            if(words.Any(w=>(w.text is "地图" or "敌方情报")&&w.x>=width*.43&&
               w.w>0&&w.h>0&&w.x+w.w<=width&&w.y+w.h<=height&&
               Math.Abs(w.x-title.x)<=h*6&&w.y>=title.y+h*2&&w.y<title.y+h*12))return true;
            // A fading card can lose its difficulty and clip the button
            // labels. Two aligned remnants can veto a map but not name a stage.
            if(ambiguous&&words.Any(w=>w.text.StartsWith("敌方",StringComparison.Ordinal)&&
                w.x>=title.x-h*5&&w.x<title.x&&w.y>title.y+h*3&&w.y<title.y+h*8&&
                words.Any(t=>t.text.Length>=4&&Math.Abs(t.x-w.x)<=h&&t.y>w.y+h&&t.y<w.y+h*6)))return true;
        }
        return false;
    }
    internal static async Task<(Stage? pick,bool ambiguous)> StageDetail(BitmapSource image,Box[] words){
        var prior=Catalog.Match(words,out bool unsure);
        if(Catalog.Topic!="blackflow"||(!unsure&&prior?.kind is not ("普通" or "紧急")))return(prior,unsure);
        int width=image.PixelWidth,height=image.PixelHeight;
        var titles=words.Where(w=>w.x>width*.52&&w.x<width*.95&&w.y>height*.06&&w.y<height*.31&&
            w.h>=height*.015&&w.h<=height*.061&&w.w>w.h*1.4&&w.x+w.w<=width&&
            Catalog.Stages.Any(t=>t.name==w.text&&t.kind=="普通")&&
            Catalog.Stages.Any(t=>t.name==w.text&&t.kind=="紧急")).ToArray();
        if(titles.Length==0)return(prior,unsure);
        if(titles.Length!=1)return(null,true);
        var title=titles[0];
        if(words.Any(w=>w!=title&&Catalog.Stages.Any(t=>t.name==w.text)))return(null,true);
        var label=CardDifficulty(title,words);
        if(!label.reread)return(label.match,label.ambiguous);
        // Require the detail controls before reading the small, dark caption a
        // second time. Never reinterpret a neighbouring icon as a card.
        double h=title.h;
        if(h<9||h>152||!words.Any(w=>w.text.EndsWith("方情报",StringComparison.Ordinal)&&
            w.x>=width*.43&&Math.Abs(w.x-title.x)<=h*6&&w.y>title.y+h&&w.y<title.y+h*15))return(null,true);
        int x=(int)Math.Floor(title.x-.55*h),y=(int)Math.Floor(title.y-1.12*h);
        int w=(int)Math.Ceiling(4.4*h),rows=(int)Math.Ceiling(1.13*h);
        if(x<0||y<0||x+w>width||y+rows>height)return(null,true);
        try{
            BitmapSource raw=image.Format==PixelFormats.Bgra32?image:new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
            var pixels=new byte[w*rows*4];
            raw.CopyPixels(new Int32Rect(x,y,w,rows),pixels,w*4,0);
            for(int i=0;i<pixels.Length;i+=4){
                int gray=(pixels[i]+pixels[i+1]*2+pixels[i+2])/4;
                byte v=(byte)(255-Math.Clamp((gray-20)*3,0,255));
                pixels[i]=pixels[i+1]=pixels[i+2]=v;pixels[i+3]=255;
            }
            var plate=BitmapSource.Create(w,rows,96,96,PixelFormats.Bgra32,null,pixels,w*4);
            double scale=Math.Clamp(80/h,1,2.5);
            var zoom=new TransformedBitmap(plate,new ScaleTransform(scale,scale));zoom.Freeze();
            var local=await LocalVision.Read(zoom).ConfigureAwait(false);
            var boxes=local.Select(t=>new Box(t.text,x+t.x/scale,y+t.y/scale,t.w/scale,t.h/scale)).ToArray();
            var retry=CardDifficulty(title,boxes);
            return(retry.match,retry.ambiguous);
        }catch(Exception e)when(e is not OutOfMemoryException and not OperationCanceledException){
            return(null,true);
        }
    }
    // A recruitment list may still carry the map reader's no-route hint.
    // A ticket purchase can also show the bottom action. Require the operator
    // pane on the same frame. Never infer a name, a selection or a receipt.
    static Reading SarkazRecruitNotice(Reading r){
        if(r.Message is not ("把当前格和下一列移到画面中，等连线和构想数字稳定" or
            "请用 16∶9 客户区，或手动录入地图" or "请在奖励页或展开收藏品后核对物品")||
           r.RosterCandidates is not {Source:"招募列表",Eligible:false,Panel:null,Opening:null}||
           r.Map!=null||r.Match!=null||r.Ambiguous||r.Goods.Length!=0||r.BlockItemHover||
           r.CoveredTitle||r.Shop!=null||r.Held!=null||r.Prompt!=""||r.Event!=""||
           r.Width<=0||r.Height<=0)return r;
        double X(Box b)=>(b.x+b.w*.5)/r.Width;
        double Y(Box b)=>(b.y+b.h*.5)/r.Height;
        bool Valid(Box b)=>b.w>0&&b.h>0&&b.x>=0&&b.y>=0&&b.x+b.w<=r.Width&&b.y+b.h<=r.Height;
        if(!r.Words.Any(b=>Valid(b)&&X(b) is >.70 and <.98&&Y(b) is >.75 and <.98&&
            b.h/r.Height is >.028 and <.072&&b.text.Trim().TrimStart('．','.','·')=="确认招募"))return r;
        bool pane=r.Words.Any(b=>Valid(b)&&X(b) is >.12 and <.36&&Y(b) is >.33 and <.52&&
            (b.text.Trim() is "分支+" or "分支＋")&&r.Words.Any(a=>Valid(a)&&
              (a.text.Trim()=="技能"&&X(b)-X(a) is >.07 and <.19&&Math.Abs(Y(a)-Y(b))<.024||
               a.text.Trim()=="轻触右侧干员以查看详情"&&X(a)<X(b)&&Y(b)-Y(a) is >.10 and <.25)));
        return pane?r with{Message="招募列表 · 画面停稳后，请核对干员和所需希望"}:r;
    }
    public static async Task<Reading> ReadAsync(BitmapSource image,int hint,bool force){
        // A translucent inventory must win over the map behind it. Share one OCR pass.
        Box[] words=Array.Empty<Box>();string warning="";
        LiveFrameDeadline.CheckActive();
        try{words=await LocalVision.Read(image);}catch{warning="中文 OCR 未能启动，可手动选关。";}
        // Outside the OCR catch: late text or late failures must not become
        // a shop, inventory, roster or empty-word map request.
        LiveFrameDeadline.CheckActive();
        if(words.Length>0){
            if(PartsOverload.Notice(image,words) is string notice){
                string tip=notice==PartsOverload.Alert?PartsOverload.Advice:"零件箱容量待核 · 画面不清，请在游戏内核对";
                return new Reading(null,null,false,tip,words,Array.Empty<Item>(),0,image.PixelWidth,image.PixelHeight){Prompt=notice};
            }
            var rawShop=Catalog.Topic=="blackflow"?await MechanicReader.Read(image,words).ConfigureAwait(false):null;
            LiveFrameDeadline.CheckActive();
            if(rawShop is null or { Mode:MechanicMode.Uncertain }&&StallReader.Listing(image,words) is {} listing)
                return new Reading(null,null,false,listing.Summary,words,Array.Empty<Item>(),0,image.PixelWidth,image.PixelHeight){Shop=listing};
            if(rawShop is {} mechanic){
                int? cash=mechanic.Mode==MechanicMode.Buy&&mechanic.Offers.Length>0?MechanicReader.Cash(image):null;
                var partsPage=new Stall(Array.Empty<Slot>(),cash){Mechanic=mechanic};
                return new Reading(null,null,false,partsPage.Summary,words,Array.Empty<Item>(),0,image.PixelWidth,image.PixelHeight){Shop=partsPage};
            }
            var panel=await HeldReader.Read(image,words).ConfigureAwait(false);
            LiveFrameDeadline.CheckActive();
            // A regular grid can recognize a name under a dim status badge.
            // It must not bypass that veto, preselect the entry or reset a
            // live drawer visit. Keep genuinely additional identities.
            var coveredTitles=Catalog.Sarkaz&&panel!=null?new HashSet<string>(StringComparer.Ordinal):null;
            if(Catalog.Sarkaz&&(SarkazShelf.Inspect(image,words,out var drawer,out var retry,coveredTitles)||
               panel==null&&SarkazShortShelf.TryRead(image,words,out drawer))){
                if(AlternativePanel(panel,drawer,coveredTitles) is {} alternative)
                    return new Reading(null,null,false,alternative.Summary+" · 请核对后补入藏品",words,alternative.Items,0,image.PixelWidth,image.PixelHeight){Held=alternative};
                if(drawer==null&&retry!=null){
                    drawer=await retry().ConfigureAwait(false);
                    LiveFrameDeadline.CheckActive();
                }
                if(drawer!=null){
                    drawer=await SarkazTitleCheck.Recheck(image,words,drawer).ConfigureAwait(false);
                    LiveFrameDeadline.CheckActive();
                    return new Reading(null,null,false,drawer.Summary+" · 请逐件核实可用",words,drawer.Items,0,image.PixelWidth,image.PixelHeight){Held=drawer};
                }
                return new Reading(null,null,false,"背包未看清 · 请停稳并露出藏品图标和名称",words,Array.Empty<Item>(),0,image.PixelWidth,image.PixelHeight){DrawerPending=true,CoveredTitle=true};
            }
            if(panel is {Items.Length:0,ReviewOnly:true})
                return new Reading(null,null,false,"背包状态待核 · 请露出藏品名称和使用标记",words,Array.Empty<Item>(),0,image.PixelWidth,image.PixelHeight){DrawerPending=true,CoveredTitle=true};
            if(panel!=null)return new Reading(null,null,false,panel.Summary+" · 请核对后补入藏品",words,panel.Items,0,image.PixelWidth,image.PixelHeight){Held=panel};
            if(Catalog.Sarkaz&&SarkazInsetDrawer.Inspect(image,words,out var inset)){
                LiveFrameDeadline.CheckActive();
                if(inset!=null)return new Reading(null,null,false,inset.Summary+" · 仅供逐件核对",words,inset.Items,0,
                    image.PixelWidth,image.PixelHeight){Held=inset};
                return new Reading(null,null,false,"背包未看清 · 请收起弹幕或露出藏品名称",words,Array.Empty<Item>(),0,
                    image.PixelWidth,image.PixelHeight){DrawerPending=true,CoveredTitle=true};
            }
            var shop=await StallReader.Read(image,words).ConfigureAwait(false);
            LiveFrameDeadline.CheckActive();
            if(shop!=null){
                if(Catalog.Sarkaz&&shop is {SellNotice:not null,Money:null,Rows.Length:0}&&
                   words.Any(t=>t.w>0&&t.h>0&&(t.x+t.w*.5)/image.PixelWidth is >.66 and <1&&
                      (t.y+t.h*.5)/image.PixelHeight is >.75 and <1&&t.text.Replace(" ","").Contains("确认出售")))
                    return new Reading(null,null,false,"行商 · 确认出售中，返回货架后再核价",words,Array.Empty<Item>(),0,
                        image.PixelWidth,image.PixelHeight){SalePending=true,CoveredTitle=true};
                var hints=Catalog.Sarkaz&&shop.RedLabels.Any(t=>t.Price==null&&!t.Sold)
                    ?SarkazRedReview.Read(image,words,shop):Array.Empty<SarkazRedReview.Hint>();
                var ordinary=Catalog.Sarkaz&&shop.Rows.Any(t=>t.Price==null&&!t.Sold)
                    ?SarkazRedReview.ReadOrdinary(image,words,shop):Array.Empty<SarkazRedReview.Hint>();
                LiveFrameDeadline.CheckActive();
                return new Reading(null,null,false,shop.Summary,words,Array.Empty<Item>(),0,image.PixelWidth,image.PixelHeight){
                    Shop=shop,RedChecks=hints,OrdinaryChecks=ordinary};
            }
            if(StallReader.Obstructed(image.PixelWidth,image.PixelHeight,words) is {} obscured)
                return new Reading(null,null,false,obscured.Summary,words,Array.Empty<Item>(),0,image.PixelWidth,image.PixelHeight){Shop=obscured};
        }
        LiveFrameDeadline.CheckActive();
        if(Catalog.Sarkaz){
            var story=await StoryVision.Detect(image,words,hint,force,warning,false);
            LiveFrameDeadline.CheckActive();
            return SarkazRecruitNotice(await SarkazVendor.CheckEmbedded(SarkazVendor.FilterLooseGoods(story),image).ConfigureAwait(false));
        }
        if(Catalog.Sui)return await StoryVision.Detect(image,words,hint,force,warning,false);
        if(Catalog.Sami){
            Box[] original=words;
            Box[] extra=Array.Empty<Box>();
            try{extra=await SamiVision.Extra(image);words=extra.Concat(words).Distinct().ToArray();}catch{warning+="辅助识别暂不可用。";}
            LiveFrameDeadline.CheckActive();
            var result=IceReading.Detect(image,words,warning,extra,icons:true);
#if TIDE_STUDY_PREVIEW
            result=result with{Anchors=extra};
#endif
            try{
                if(await SamiPane.Filter(image,result,warning).ConfigureAwait(false) is {} pane)return pane;
                if(await SamiVision.RestoreVisible(image,result,warning,extra.Length!=0).ConfigureAwait(false) is {} repaired)result=repaired;
            }catch(Exception ex)when(ex is not OutOfMemoryException){/* honor the native reading */}
            if(SamiCombatDetail(result,warning) is {} detail)return detail;
            if(result.Map!=null){
                try{result=result with{ScoutPanel=await IceScouting.Detail(image,original)};}
                catch(Exception ex)when(ex is not OutOfMemoryException){/* No direct panel evidence. Keep manual lookup. */}
                result=SamiEventGuard.Apply(result);
            }
            LiveFrameDeadline.CheckActive();
            if(result.Map==null&&result.Match==null&&result.Event==""){
                try{result=result with{RosterCandidates=await RosterReader.ReadFrame(image,words,force)};}
                catch(Exception e)when(e is not OutOfMemoryException){/* The regular OCR result remains usable. */}
            }
            return result;
        }
        if(MovementDrawer(words,image.PixelWidth,image.PixelHeight))
            return new Reading(null,null,false,"移动方式面板 · 保留上一次地图",words,Array.Empty<Item>(),0,
                image.PixelWidth,image.PixelHeight){MovementPanel=true};
        var flat=string.Join(" ",words.Select(w=>w.text));
        int floor=Array.FindIndex(Catalog.Names,1,n=>flat.Contains(n));
        var items=RelicBridge.Names(words.Select(w=>w.text));
        LiveFrameDeadline.CheckActive();
        var (stage,ambiguous)=await StageDetail(image,words);
        if(!ambiguous&&stage==null&&PartsOverload.FadingGrid(image,words,items,out bool partsOpening)){
            return new Reading(null,null,false,"零件箱画面切换中 · 请等清单稳定后再核对",words,Array.Empty<Item>(),
                partsOpening?Math.Max(0,floor):0,image.PixelWidth,image.PixelHeight){DrawerPending=true,CoveredTitle=!partsOpening,PartsOpening=partsOpening};
        }
        int mapWords=words.Count(k=>Catalog.Types.Any(t=>k.text.Contains(t))||k.text.Contains("知的"));
        bool likely=mapWords>=3;
        string msg=ambiguous?"读到同名关卡，需选择具体变体":stage!=null?"已识别 "+stage.Label:items.Length>0?$"发现 {items.Length} 个物品名称，请在背包确认":"未读到明确的关名或全图";
        Board? board=null,glimpse=null;
        // Small widescreen replays can lose every caption but one. Allow a
        // zoom fragment check, never a new automatic route from this cue.
        bool viewOnly=!force&&mapWords==1&&floor>0&&image.PixelHeight is >=400 and <480&&
            flat.Contains("收藏品")&&flat.Contains("编队")&&!ambiguous&&stage==null&&items.Length==0;
        // A small embedded game can lose every node caption. Allow only
        // the read-only inset detector on this weaker entry condition.
        bool insetOnly=!force&&!likely&&mapWords<2&&!viewOnly&&words.Length>=4&&image.PixelHeight>=395&&
            (floor is >=1 and <=5||flat.Contains("收藏品")&&
             words.Any(z=>z.y<image.PixelHeight*.09&&z.x>image.PixelWidth*.25&&z.x<image.PixelWidth*.66&&z.text.Length>=2));
        int weakHeading=!force&&!viewOnly&&!insetOnly&&mapWords<2&&!ambiguous&&stage==null&&items.Length==0
            ?InsetHeading(words,image.PixelWidth,image.PixelHeight,hint):0;
        if(weakHeading>0)insetOnly=true;
        bool detailOnly=!force&&(ambiguous||stage!=null)&&floor is >=1 and <=5&&mapWords<2;
        LiveFrameDeadline.CheckActive();
        if(likely||mapWords==2||force||words.Length==0||viewOnly||insetOnly||detailOnly){
            try{
                var map=await BlackFrames.ReadScene(image,words,hint,false,
                    !force&&!insetOnly&&!ambiguous&&stage==null);
                bool readOnlyGrid=map is {source:"局部回看",template:"zoom-grid",ok:false,auto:false};
                if(!force&&map is {source:"局部回看",ok:false,auto:false}&&
                    (readOnlyGrid||!insetOnly&&!ambiguous&&stage==null)){
                    map.ok=true;
                    if((weakHeading==0||map.floor==weakHeading)&&AtlasUnion.Accept(map)){glimpse=map;if(!ambiguous&&stage==null)msg=map.message;}
                }else if(!viewOnly&&!insetOnly&&!detailOnly&&map.Valid()&&(force||map.auto&&mapWords!=2)){
                    if(force&&!map.auto&&CoveredByBattleCard(stage,ambiguous,words,image.PixelWidth,image.PixelHeight)){
                        if(ambiguous||stage==null)
                            return new Reading(null,null,false,"关卡详情未看清 · 请停稳后重读，查路线请先收起详情",
                                words,Array.Empty<Item>(),0,image.PixelWidth,image.PixelHeight){
                                CoveredTitle=true,Prompt=Reading.UnclearCard};
                        return new Reading(null,stage,false,warning+msg,words,Array.Empty<Item>(),
                            Math.Max(0,floor),image.PixelWidth,image.PixelHeight);
                    }
                    var gold=words.Where(z=>(z.x+z.w/2)*1280/image.PixelWidth is >=1136 and <1248 && (z.y+z.h/2)*720/image.PixelHeight is >=15 and <=53 && z.h*720/image.PixelHeight is >12 and <38 && z.text.All(char.IsDigit)).ToArray();
                    if(gold.Length==1&&int.TryParse(gold[0].text,out int n)&&n is >=0 and <=9999)
                        map.gold=MapMeters.For(map)?.VerifiedGold(n);
                    if(MapMeters.For(map)!=null)map.message+=" · 余额可在本局参谋核对";
                    board=map;msg=map.message;floor=map.floor;stage=null;ambiguous=false;
                }else if(!insetOnly&&mapWords!=2&&!ambiguous&&stage==null&&items.Length==0&&!string.IsNullOrWhiteSpace(map.message))
                    msg=map.ok?"地图置信不足，暂不记入本局":map.message;
            }catch(Exception e) {if(stage==null)msg=e.Message;}
        }
        LiveFrameDeadline.CheckActive();
        if(!force&&board==null&&glimpse==null&&!ambiguous&&stage==null&&items.Length==0&&
            CanRetestFloor(image.PixelWidth,image.PixelHeight,hint,floor,mapWords,words)){
            try{
                if(await CheckCompactFloor(image,words,hint).ConfigureAwait(false) is {} second){
                    board=second;msg=second.message;
                }
            }catch(Exception e)when(e is not OutOfMemoryException){ /* Retain the first rejection. */ }
        }
        LiveFrameDeadline.CheckActive();
        if(board!=null&&WaitForMovement(board,words,image.PixelWidth,image.PixelHeight))
            return new Reading(null,null,false,"移动提示仍在，路线未读全 · 等提示消失后再读",words,
                Array.Empty<Item>(),board.floor,image.PixelWidth,image.PixelHeight){Prompt=Reading.MovementWait,MovementObscured=true};
        if(board==null&&glimpse==null&&stage==null&&!ambiguous&&items.Length>0&&Catalog.Topic=="blackflow"){
            if((OtherItemContext(image.PixelWidth,image.PixelHeight,words)??
                PendingItems(image.PixelWidth,image.PixelHeight,words,items)) is {} other){
                items=Array.Empty<Item>();
                msg=other;
            }else if(MechanicReader.PartTransition(image,words,items) is {} turning){
                var frozen=new Stall(Array.Empty<Slot>(),null){Mechanic=turning};
                return new Reading(null,null,false,frozen.Summary,words,Array.Empty<Item>(),0,image.PixelWidth,image.PixelHeight){Shop=frozen};
            }else if(StallReader.TradeFade(image.PixelWidth,image.PixelHeight,words,items,out bool leaving) is {} fade){
                return new Reading(null,null,false,fade.Summary,words,Array.Empty<Item>(),
                    leaving?Math.Max(0,floor):0,image.PixelWidth,image.PixelHeight){
                    Shop=leaving?null:fade,VendorTransition=true};
            }
        }
        var answer=new Reading(board,stage,ambiguous,warning+msg,words,items,Math.Max(0,floor),image.PixelWidth,image.PixelHeight);
        if(glimpse!=null)return answer with{Glimpse=glimpse};
        answer=FilterBattleResult(answer);
        if(answer.Match!=null&&answer.Words.Length==1)
            answer=await CheckDimResult(answer,image).ConfigureAwait(false);
        if(answer.Prompt==Reading.PreviousBattle)return answer;
        if(board==null&&stage==null&&!ambiguous){
            try{
                var hit=await RosterReader.ReadFrame(image,words,force);
                answer=answer with{RosterCandidates=hit};
                if(hit.Source==RosterReader.RecapView)
                    return answer with{Message=RosterReader.RecapNotice,Goods=Array.Empty<Item>()};
                if(hit.Contact&&items.Length==0)answer=answer with{Message=hit.ContactSummary};
                if(hit.Opening is {} opening&&items.Length==0)
                    answer=answer with{Message=opening.Summary};
                if(hit.Names.Length>0&&(hit.Eligible||hit.Source=="招募列表"))
                    answer=answer with{Message=hit.Source+" · "+hit.Names.Length+" 名候选，请到本局参谋核对。"};
                if(hit is {Source:"招募列表",Eligible:false,Selected:null,Panel:null,Opening:null}&&
                   !TicketAssist.Conflict(answer)&&await TicketFocus.TryHighlight(image,words).ConfigureAwait(false) is {} review){
                    // A green benefit hint is display-only. Only a readable action
                    // can enter the normal, independently confirmed arrival path.
                    if(review.Action!=""&&hit.Names.Contains(review.Name))
                        answer=answer with{RosterCandidates=hit with{Selected=new(review.Name,review.Action)}};
                    answer=answer with{Message=review.Caption};
                }
            }catch(Exception ex)when(ex is not OutOfMemoryException){/* a name read is optional */}
        }
        return answer;
    }
}
public static class WindowsList {
    public record Target(IntPtr Handle,uint Pid,string Title);
    [StructLayout(LayoutKind.Sequential)]public struct R{public int x,y,r,b;}
    [StructLayout(LayoutKind.Sequential)]public struct Pt{public int x,y;}
    delegate bool Visit(IntPtr h,IntPtr l);
    [DllImport("user32.dll")]static extern bool EnumWindows(Visit visit,IntPtr l);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder text,int length);
    [DllImport("user32.dll")]public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")]public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")]public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")]public static extern bool GetClientRect(IntPtr h,out R r);
    [DllImport("user32.dll")]public static extern bool GetWindowRect(IntPtr h,out R r);
    [DllImport("user32.dll")]public static extern bool ClientToScreen(IntPtr h,ref Pt p);
    [DllImport("user32.dll")]public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")]public static extern IntPtr SetStyle(IntPtr h,int idx,IntPtr style);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]public static extern IntPtr GetStyle(IntPtr h,int idx);
    [DllImport("user32.dll")]public static extern bool SetWindowPos(IntPtr h,IntPtr insert,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")]public static extern uint GetDpiForWindow(IntPtr h);
    public static List<Target> All(){
        var result=new List<Target>();
        EnumWindows((h,l)=>{
            if(IsWindowVisible(h)&&GetClientRect(h,out var r)&&r.r>=360&&r.b>=180){
                GetWindowThreadProcessId(h,out uint pid);
                if(pid==Environment.ProcessId)return true;
                var title=new StringBuilder(300);
                if(GetWindowText(h,title,title.Capacity)>0&&title.ToString()!="Program Manager")result.Add(new Target(h,pid,title.ToString()));
            }return true;
        },IntPtr.Zero);return result;
    }
    public static bool Alive(Target t)=>GetWindowThreadProcessId(t.Handle,out var pid)!=0&&t.Pid==pid&&IsWindowVisible(t.Handle);
    public static bool Official(Target t){
        if(t.Title.Trim() is not ("明日方舟" or "Arknights"))return false;
        try{using var p=Process.GetProcessById((int)t.Pid);return p.ProcessName.Contains("arknights",StringComparison.OrdinalIgnoreCase);}
        catch{return false;}
    }
    public static Target? Auto()=>All().FirstOrDefault(Official);
}
