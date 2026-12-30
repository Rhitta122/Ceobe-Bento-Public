using static Tide.V2;
using ForestPlace=Bento.Strategy.Place;

namespace Tide;

public sealed partial class Shell
{
    Action? refreshForestQuote;
    UIElement DiscardView(Action close)
    {
        var owner=run;
        var bag=owner.Bag.ToArray();
        var stock=SortedParts(bag.Select((item,index)=>(item,index)).Where(x=>x.item.type=="零件"&&!x.item.used)).ToArray();
        int floor=owner.Floor;
        var chosen=new HashSet<int>();
        var cards=new WrapPanel();
        var summary=WrapText("",15,Ink);
        var money=WrapText("",14,Ink);
        var effects=WrapText("",14,Ink);
        var guide=WrapText("",14,Ink);
        var risk=WrapText("",13,Sub);
        bool invalid=false;
        static void Show(TextBlock block,string value){
            block.Text=value;block.Visibility=value.Length>0?Visibility.Visible:Visibility.Collapsed;
        }
        void Refresh(){
            if(invalid)return;
            invalid=!LunchCoach.Black||!ReferenceEquals(owner,run)||run.Done||floor!=run.Floor||
                run.Bag.Count!=bag.Length||bag.Where((item,i)=>!ReferenceEquals(item,run.Bag[i])).Any();
            if(invalid){
                cards.Children.Clear();
                chosen.Clear();
                Show(summary,"本局或零件已变化，请返回后重新打开试算。");
                Show(money,"");Show(effects,"");Show(guide,"");Show(risk,"");
                return;
            }
            var preview=ForestExchange.Discard(run,chosen.ToArray());
            Show(summary,preview.Space);Show(money,preview.Return);
            Show(effects,preview.Effects);Show(guide,preview.Guide);Show(risk,preview.Warning);
        }
        void Draw(){
            if(invalid)return;
            cards.Children.Clear();
            int rank=0;
            foreach(var (g,index) in stock){
                bool active=chosen.Contains(index);
                string shown=g.value is >=0 and <=99999?$"估{g.value}":"待估";
                var label=$"{(active?"✓ ":"")}{++rank} · {g.name}   {shown}";
                var btn=Named(Pill(label,()=>{
                    if(!chosen.Add(index))chosen.Remove(index);
                    Draw();
                },active,false,32,9),"试丢第"+rank+"件");
                btn.Margin=M(0,0,6,6);
                cards.Children.Add(btn);
            }
            Refresh();
        }
        var header=V(Pair(T("零件箱   /   清箱试算",18,Ink,true),
            H(Named(Pill("清除选择",()=>{chosen.Clear();Draw();}),"清掉试丢选择"),
            Named(Pill("返回零件箱",close,false,true,30),"退出清箱试算"))),
            Gap(6),WrapText("只试算丢弃，不会移除物品、写入余额或替你出售。按零件箱当前顺序列出可用件。",13,Sub),Gap(9));
        var panel=Boxed(V(summary,Gap(4),money,Gap(4),effects,Gap(4),guide,Gap(3),risk),Lift,8,12);
        var page=Area(header,Scroll(V(panel,Gap(10),cards,
            WrapText("按已记录的物品和当前估价比较各自的加成。拿到新零件、卖出或移动后，请先更新记录。",12,Sub))));
        page.Loaded+=(_,_)=>{refreshForestQuote=Refresh;Refresh();};
        page.Unloaded+=(_,_)=>{if(refreshForestQuote==Refresh)refreshForestQuote=null;};
        Draw();
        return page;
    }

    UIElement ForestMarketView(Action close)
    {
        var stock=Catalog.Items.Where(x=>x.type=="零件").ToArray();
        var prices=Input("","货架实际标价，包含折扣");
        var floor=Input(LunchCoach.Read(run).ReserveGold.ToString(),"本次想留的锭数。不会削减本局预留，已选定位费另计。");
        foreach(var box in new[]{prices,floor}){box.MaxLength=5;box.Width=72;}
        var ticket=Input("","只填确认在融雪移动后才能使用的券面实付希望。开券顺序、报价未核实时留空。");
        ticket.MaxLength=3;ticket.Width=54;ticket.Uid="融雪后手价";
        var orderLine=H(T("移动后用券 · 实付希望  "),ticket,Gap(8),T("  未核先后或价格请留空"));
        var line=WrapText("",14,Mint);
        var effect=WrapText("",13,Sub);
        var summary=WrapText("",13,Sub);
        var ladder=WrapText("",13,Sub);ladder.Uid="单件估价";
        var district=WrapText("",13,Amber);district.Uid="本店折价";
        var pause=WrapText("",13,Mint);pause.Uid="只卖不买";
        var vine=WrapText("",13,Sub);vine.Uid="板藤对照";
        void Note(TextBlock line,string text){
            line.Text=text;line.Visibility=text.Length==0?Visibility.Collapsed:Visibility.Visible;
        }
        var fresh=Input("","只填本次刷新实价。请核剩余次数，刷新或买卖后点「已换货」重填。零件箱变了请重开。");
        fresh.MaxLength=5;fresh.Width=68;fresh.Uid="刷新实价";
        var roll=WrapText("",13,Sub);roll.Uid="刷新预算";
        int selected=0,goal=0;
        bool confirmed=false;
        int revision=0;
        var buttonHost=new Border();
        var itemHost=new Border();
        var goalHost=new Border();
        int ReadNumber(string value)=>value.Length>0&&value.All(c=>c>='0'&&c<='9')&&int.TryParse(value,out int n)?n:-1;
        string[] goods=new[]{"选择在售零件"}.Concat(stock.Select(x=>(ForestMarketHints.NotSold(x.name)?"非卖品":x.desc.Split('·')[0].Trim())+" · "+x.name)).ToArray();
        string[] goals={"下一步待定","作战","其他非作战","行商","得偿所愿","失与得","羽瞰点","安全的角落","卖出自然物","继续收零件"};
        bool swap=false;
        int sell=0,shape=0;
        var owner=run;
        var visitBoard=run.Map;
        int? visitCash=null;
        bool quoted=false,staleQuote=false;
        var visitPlace=visitBoard==null?"":LunchCoach.Current(visitBoard);
        var originals=run.Bag.Select((item,index)=>(item,index)).Where(k=>k.item.type=="零件"&&!k.item.used).ToArray();
        var seller=Input("","本次卖出时实际能拿到的锭数。不是零件估价。");
        seller.Uid="本次卖价";seller.Width=68;seller.MaxLength=5;
        string SaleLabel(Goods item,int index){
            string label=$"{index+1} · {item.name}";
            if(originals.Count(o=>o.item.name==item.name)<2)return label;
            return label+(item.value is >=0 and <=99999?$"  估{item.value}":"  待估");
        }
        string[] sales=new[]{"选择要卖的零件"}.Concat(originals.Select(z=>SaleLabel(z.item,z.index))).ToArray();
        string[] shapes={"位移待核","相邻直线","相邻斜向","直线两格","直线三格","同列四格","横二纵一"};
        (int y,int x)[] offset={(0,0),(1,0),(1,1),(0,2),(0,3),(4,0),(1,2)};
        ForestPlace[] places={ForestPlace.Fog,ForestPlace.Fight,ForestPlace.Clear,ForestPlace.Merchant,ForestPlace.Wish,ForestPlace.Trade,ForestPlace.Scout,ForestPlace.Rest};
        var more=new Border();
        var sellHost=new Border();var rangeHost=new Border();
        var switcher=new Border();
        prices.Uid="本次买价";line.Uid="换件建议";effect.Uid="换件账";
        Button SelectRow(string key,int picked,string[] labels,Action<int> choose,double width){
            var control=Pick(labels[picked],labels,choose,width);control.Uid=key;
            if(testing&&example)control.Tag=choose;
            return control;
        }
        void Draw(){
            int mine=++revision;
            itemHost.Child=SelectRow("换件购入",selected,goods,i=>{
                if(mine!=revision)return;
                if(i!=selected){selected=i;confirmed=false;prices.Clear();ticket.Clear();}
                Draw();
            },217);
            goalHost.Child=SelectRow("换件去向",goal,goals,i=>{if(mine!=revision)return;goal=i;confirmed=false;ticket.Clear();Draw();},152);
            bool allowTravel=ReferenceEquals(owner,run)&&!run.Done&&ForestMarketHints.TravelHold(run)=="";
            if(!allowTravel)confirmed=false;
            string reachLabel=confirmed?"已核实可达":"核实加工品可达";
            buttonHost.Child=Named(Pill(reachLabel,()=>{if(mine==revision&&buttonHost.IsEnabled){confirmed=!confirmed;Draw();}},confirmed,true,32,10),reachLabel);
            var part=selected>0?stock[selected-1]:null;
            bool unavailable=part!=null&&ForestMarketHints.NotSold(part.name);
            bool snow=part?.name=="老妈妈的融雪";
            prices.IsEnabled=!unavailable;goalHost.IsEnabled=!unavailable;
            var next=(ForestMarketHints.Goal)goal;
            buttonHost.IsEnabled=allowTravel&&!unavailable&&goal is >0 and <8&&part!=null&&
                (part.desc.StartsWith("加工品",StringComparison.Ordinal)||
                 ForestMarketHints.Fits(part.name,next)&&ForestMarketHints.Carriers(run,next).Length>0);
            switcher.Child=Named(Pill(swap?"收起换件":"换件试算",()=>{swap=!swap;sell=0;shape=0;confirmed=false;seller.Clear();Draw();},swap,true,32,10),
                swap?"收起换件":"换件试算");
            more.Visibility=swap?Visibility.Visible:Visibility.Collapsed;
            buttonHost.Visibility=swap?Visibility.Collapsed:Visibility.Visible;
            orderLine.Visibility=snow&&!swap?Visibility.Visible:Visibility.Collapsed;
            if(swap){
                // The price field has a single parent. Only replace the pickers.
                var names=SelectRow("换件出售",sell,sales,i=>{if(i!=sell){sell=i;seller.Clear();}Draw();},174);
                var distances=SelectRow("换件距离",shape,shapes,i=>{shape=i;Draw();},136);
                sellHost.Child=names;rangeHost.Child=distances;
            }
            int? cash=LunchCoach.Gold(run);
            var parts=run.Bag.Where(x=>x.type=="零件"&&!x.used).ToArray();
            var box=ForestExchange.Read(run);
            int? free=box.Free;

            var bag=run.Bag.Where(x=>!x.used&&x.type is "零件" or "收藏品").Select(x=>x.name).ToArray();
            bool engine=parts.Any(x=>BagType(x)=="加工品");
            bool natural=parts.Any(ForestExchange.Qualified);
            int requested=ReadNumber(floor.Text);
            int keep=ForestMarketHints.TrialFloor(run,requested);
            summary.Text="随身 "+(cash?.ToString()??"待核")+" 锭    ·    "+(free<0?$"箱内 {box.Caption}，超载 {-free} 件":"空格 "+(free?.ToString()??"待核"))+"    ·    "+(engine?"已有加工品，请核余次":"未记加工品")+"    ·    实留 "+(keep<0?"待核":keep+" 锭")+"    ·    仅试算";
            ladder.Text=ForestExchange.Prospects(run,part?.name);
            ladder.Visibility=ladder.Text.Length>0?Visibility.Visible:Visibility.Collapsed;
            Note(roll,ForestExchange.Refresh(run,ReadNumber(fresh.Text),requested));
            Note(district,ForestExchange.ShelfNote(run));Note(pause,"");Note(vine,"");
            if(!ReferenceEquals(owner,run)||run.Done||!ReferenceEquals(run.Map,visitBoard)||(visitBoard!=null&&LunchCoach.Current(visitBoard)!=visitPlace)||
               originals.Length!=parts.Length||originals.Any(z=>z.index>=run.Bag.Count||!ReferenceEquals(run.Bag[z.index],z.item))){
                line.Text="位置或零件箱已变。请退出本次试算，回店重新核价。";
                effect.Text="";Note(roll,"");return;
            }
            // Start the balance comparison at the first actual price, not at dialog open.
            bool priced=prices.Text.Length!=0||seller.Text.Length!=0||fresh.Text.Length!=0;
            if(!quoted)visitCash=cash;
            else if(visitCash!=cash)staleQuote=true;
            quoted=priced;
            if(staleQuote){
                line.Text="余额已变。请点「已换货」，按当前货架重新填价。";
                effect.Text="";Note(roll,"");return;
            }
            if(swap){
                if(sell>0){
                    var stop=ForestExchange.SellOnly(run,originals[sell-1].index,ReadNumber(seller.Text),requested);
                    Note(pause,stop.Text);
                    string conditional=ForestExchange.RefreshIfSold(run,originals[sell-1].index,
                        ReadNumber(seller.Text),requested,ReadNumber(fresh.Text));
                    if(conditional.Length!=0)Note(roll,"不卖，按当前余额    "+roll.Text+"\n"+conditional);
                }
                if(box.Mismatch)summary.Text="零件箱 · "+box.Caption+"。已用物件不计入当前件数。";
                if(part==null||sell==0){
                    line.Text=originals.Length==0?"零件箱还没有可卖的已记物件。":
                        free<0?"先核箱内件数，选一件填卖价。实际成交后重读余额和箱位，再考虑换件。":
                        sell>0?"先看只卖一件。要换件，再填购入实价。":"先选要卖的零件，填卖价就能看只卖不买。要换件，再选下一步和距离。";
                    effect.Text="报价不入账。卖出、刷新或切店后请重读。";
                    return;
                }
                var prior=originals[sell-1];
                var cell=offset[shape];
                var offer=ForestExchange.Compare(run,prior.index,ReadNumber(seller.Text),part.name,ReadNumber(prices.Text),requested,
                    shape==0||goal==0||goal>=places.Length?null:new ForestExchange.Jump(cell.y,cell.x,places[goal]));
                var intent=offer.Advice switch{ForestExchange.Decision.Enable=>"补位移",ForestExchange.Decision.Compare=>"比较后再换",
                    ForestExchange.Decision.Save=>"先留钱",_=>"待核对"};
                line.Text=intent+"   /   "+offer.Why;
                effect.Text=offer.Detail;
                return;
            }
            if(part==null){
                line.Text="先选货，再填实价。点「核实加工品可达」表示已确认范围、余次和行动力。";
                effect.Text="加工品多先看能否多走一步。自然物多先留空格和变现机会。概念体多先找匹配落点。没合适的就留钱去下一家。";
                return;
            }
            if(unavailable){
                line.Text="非卖品   /   不列入诡意行商或秘境行商的购买建议。";
                effect.Text=ForestMarketHints.SourceHint(part.name)+"  "+System.Text.RegularExpressions.Regex.Replace(part.desc,@"</?color[^>]*>","");
                return;
            }
            Note(vine,ForestExchange.VineCost(run,part.name,ReadNumber(prices.Text),requested));
            var quote=ForestMarketHints.ForRun(run,part.name,part.desc.Split('·')[0].Trim(),ReadNumber(prices.Text),
                new ForestMarketHints.Context(cash,requested,free,bag,(ForestMarketHints.Goal)goal,confirmed,engine,natural,
                    LunchCoach.Black&&!run.Done){
                    RefreshFee=ReadNumber(fresh.Text),
                    Hope=LunchCoach.Hope(run),KeepHope=LunchCoach.Read(run).ReserveHope,
                    AfterPrice=snow?ReadNumber(ticket.Text):null
                });
            var label=quote.Choice switch {ForestMarketHints.Verdict.Prefer=>"优先考虑",ForestMarketHints.Verdict.Save=>"先留钱",ForestMarketHints.Verdict.Compare=>"比较后再买",_=>"待核对"};
            line.Text=label+"   /   "+quote.Why+"  "+quote.Terms;
            effect.Text=System.Text.RegularExpressions.Regex.Replace(part.desc,@"</?color[^>]*>","");
        }
        more.Child=H(sellHost,new Border{Width=10},T("卖价  "),seller,new Border{Width=10},rangeHost);
        fresh.TextChanged+=(_,_)=>Draw();
        seller.TextChanged+=(_,_)=>Draw();
        ticket.TextChanged+=(_,_)=>Draw();
        prices.TextChanged+=(_,_)=>{confirmed=false;Draw();};floor.TextChanged+=(_,_)=>{confirmed=false;Draw();};
        Draw();
        var head=Pair(T("黄商店   /   零件试算",19,Ink,true),Named(Pill("返回零件箱",close,false,true,30),"返回零件箱"));
        var inputs=H(itemHost,new Border{Width=14},T("实价  "),prices,new Border{Width=14},T("想留  "),floor);
        var destination=H(goalHost,new Border{Width=12},buttonHost,new Border{Width=12},switcher);
        var page=Area(head,Scroll(V(Gap(10),summary,district,Gap(10),inputs,Gap(8),destination,orderLine,Gap(8),more,Gap(5),line,Gap(8),pause,vine,ladder,Gap(6),effect,
            MapRule(9),H(T("本次刷新  "),fresh,T("   锭     /     按本次标价试算，换货后请重填    ",13,Sub),
                Named(Pill("已换货",()=>{selected=0;sell=0;goal=0;shape=0;confirmed=false;quoted=staleQuote=false;
                    fresh.Clear();seller.Clear();prices.Clear();ticket.Clear();Draw();},false,true,29),"清空本次报价")),Gap(6),roll,Gap(12))));
        // The editor stays open across wallet updates. Re-evaluate without
        // recreating the input boxes or borrowing a previous reach check.
        (int?,string,int?,int?,bool) Resources()=>(
            LunchCoach.Stat(run,"行动力",false,99),ForestMarketHints.TravelHold(run),
            LunchCoach.Gold(run),LunchCoach.Hope(run),ReferenceEquals(owner,run)&&!run.Done);
        var last=Resources();
        void RefreshQuote(){
            var now=Resources();
            if(last==now)return;
            last=now;
            confirmed=false;
            Draw();
        }
        page.Loaded+=(_,_)=>{refreshForestQuote=RefreshQuote;RefreshQuote();};
        page.Unloaded+=(_,_)=>{if(refreshForestQuote==RefreshQuote)refreshForestQuote=null;};
        return page;
    }
}
