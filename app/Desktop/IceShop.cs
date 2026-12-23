using static Tide.V2;
namespace Tide;

// Only quote goods already seen. No reroll, stock generation, investment or run mutation.
internal static class IceShop {
    internal record Ticket(int Gold,int Cost);
    internal record Quote(string Name,int Gold,int Hope){
        internal bool Enough=>Gold>=0&&Hope>=0;
        internal bool DipsInto(int cash,int hope,int holdGold,int holdHope)=>Enough&&
            (Gold<Math.Min(cash,holdGold)||Hope<Math.Min(hope,holdHope));
        static string Show(int n,string unit)=>(n<0?"差 ":"余 ")+Math.Abs(n)+unit;
        internal string Bill=>Name+"    "+Show(Gold," 锭")+"  ·  "+Show(Hope," 希望");
        internal string AfterWin=>Name+"    免锭  ·  "+Show(Hope," 希望");
    }
    internal static int? Read(string? raw){
        string s=raw?.Trim()??"";
        if(s.Length is <1 or >4||s.Any(t=>t<'0'||t>'9'))return null;
        return int.Parse(s,System.Globalization.CultureInfo.InvariantCulture);
    }
    // The second number for a ticket is a cost. The second number for an
    // optional purchase is the base gain printed on that collectible.
    internal static int Boost(int listed,bool twice)=>checked(listed*(twice?2:1));
    // Prices on the current screen already include discounts. A bonus good and each voucher
    // may be paid for at most once. Gold and hope cannot cross-subsidise one another.
    internal static Quote[] Try(int gold,int hope,Ticket? a,Ticket? b,Ticket? gain=null,bool twice=false){
        if(gold is <0 or >9999||hope is <0 or >9999||
            new[]{a,b,gain}.Any(z=>z is {Gold:<0 or >9999} or {Cost:<0 or >9999}))return Array.Empty<Quote>();
        var q=new List<Quote>();
        void Pack(string name,int coin,int need){
            q.Add(new(name,gold-coin,hope-need));
            // When explicitly comparing a doubled reward show the alternative even
            // if the player could already pay for the current operator.
            if(gain is {Cost:>0}&&(twice||hope<need)&&(twice||gold>=gain.Gold))
                q.Add(new("补后"+name,gold-coin-gain.Gold,hope+Boost(gain.Cost,twice)-need));
        }
        if(a!=null)Pack("甲",a.Gold,a.Cost);
        if(b!=null)Pack("乙",b.Gold,b.Cost);
        if(a!=null&&b!=null)Pack("两张",a.Gold+b.Gold,a.Cost+b.Cost);
        return q.ToArray();
    }
}

public sealed partial class Shell{
    UIElement ShopDesk(bool game,bool imported=false){
        if(!run.MerchantGone||imported)return LiveShelf(game,imported,false);
        // Deliberately keep a completed exception local to this panel. Closing or changing
        // the node removes it; all route, tablet and next-store filters remain in force.
        var current=new Border();
        return V(WrapText("行商已离开。今后的店只有通路。",12,Amber,M(0,6,0,4)),
            MarginOf(Pill("仍在胜利货架   /   试算",()=>{
                current.Child=current.Child==null?LiveShelf(game,imported,true):null;
            },false,true,26,7),M(0,3)),current);
    }
    UIElement LiveShelf(bool game,bool imported,bool victory){
        var core=V(T(victory?"本店胜利   /   核对希望":"货架试算   /   仅看现价",13,Mint,true,M(0,0,0,4)));
        var fields=new List<TextBox>();
        TextBox Field(string name,string hint,int? initial=null){
            var box=Input(initial is >=0 and <=9999?initial.ToString()!:"",hint);
            box.Name="Shelf"+name;box.Width=55;box.MinHeight=27;box.Height=27;box.MaxLength=4;
            box.Padding=M(5,1);box.FontSize=13;box.HorizontalContentAlignment=HorizontalAlignment.Center;
            box.Margin=M(0,0,4,3);fields.Add(box);return box;
        }
        void LineOf(string caption,UIElement l,UIElement r){
            var tag=T(caption,12,Sub,false,M(0,4,0,0));tag.Width=62;
            core.Children.Add(H(tag,l,r));
        }
        TextBlock Header(string s){
            var label=T(s,12,Sub,true,M(0,1,4,3));label.Width=55;
            label.TextAlignment=TextAlignment.Center;return label;
        }
        LineOf("核对",Header("源石锭"),Header("希望"));
        LineOf("现在",Field("Gold","当前源石锭总数，含预留",imported?null:run.Gold),Field("Hope","当前剩余希望",imported?null:DraftGuide.Hope(run)));
        LineOf("券甲",Field("A","第一张券显示的现价"),Field("PayA","第一位干员本次招募或进阶实际希望"));
        LineOf("券乙",Field("B","第二张券的现价，可留空"),Field("PayB","第二位干员实际希望，可留空"));
        LineOf("补希望",Field("Bonus","可选，当前货架补希望的商品现价"),Field("Gain","按商品原文填希望增量，效果另选"));
        var twice=new CheckBox{Content="本格希望收益翻倍",Foreground=C(Mint),FontSize=12,Margin=M(0,4,0,6),
            VerticalContentAlignment=VerticalAlignment.Center,IsChecked=false,Name="BonusTwice",
            ToolTip="确认本格有同类增强的憧憬，再勾选。普通憧憬只影响源石锭。"};
        core.Children.Add(twice);
        if(victory){
            for(int i=0;i<fields.Count;i+=2){
                fields[i].Text=i==0?"—":"0";fields[i].IsEnabled=false;
            }
        }
        var tray=V();core.Children.Add(tray);
        void Quote(){
            tray.Children.Clear();
            void Say(string s,string fg)=>tray.Children.Add(WrapText(s,12,fg,M(0,3)));
            var nums=fields.Select(b=>IceShop.Read(b.Text)).ToArray();
            if(victory)nums[0]=0;
            if(fields.Where((b,i)=>b.Text.Trim()!=""&&nums[i]==null).Any()){Say("请按当前画面填入非负整数。",Amber);return;}
            if(nums[0] is not int gold||nums[1] is not int hope){Say(victory?"先填当前希望。":"先核对当前两项余额。",Sub);return;}
            IceShop.Ticket? PairAt(int i)=>nums[i] is int coins&&nums[i+1] is int h?new(coins,h):null;
            bool boost=twice.IsChecked==true;
            var extra=PairAt(6);
            var replies=IceShop.Try(gold,hope,PairAt(2),PairAt(4),extra,boost);
            if(boost){
                if(extra is {Cost:>0}){
                    int income=IceShop.Boost(extra.Cost,true);
                    Say($"希望 +{extra.Cost} × 2   ·   {hope} → {hope+income}"+(gold<extra.Gold?"（锭不足）":""),gold<extra.Gold?Amber:Mint);
                }else Say("请填商品的现价与原始希望增量。",Amber);
            }
            if(!victory&&Enumerable.Range(1,3).Any(k=>nums[2*k].HasValue!=nums[2*k+1].HasValue))
                Say("只填了一项的行暂不计入。",Amber);
            int holdGold=imported||victory?0:LunchCoach.GoldReserve(run);
            int holdHope=imported?0:Math.Clamp(LunchCoach.Read(run).ReserveHope,0,999);
            bool Held(IceShop.Quote q)=>q.DipsInto(gold,hope,holdGold,holdHope);
            if(holdGold>0||holdHope>0)Say($"留 {holdGold} 锭、{holdHope} 希望。下列为实付后总额。",Sub);
            foreach(var q in replies)Say((victory?q.AfterWin:q.Bill)+(Held(q)?"  ·  动用预留":""),q.Enough&&!Held(q)?Mint:Amber);
            if(replies.Length==0)Say(victory?"填券内所需希望，免费填 0。":"每张券填售价与干员所需希望。免费填 0。",Sub);
            else if(replies.Any(q=>q.Name=="补后两张"&&q.Enough&&!Held(q)))
                Say("等希望到账再核对两张券。",Mint);
        }
        twice.Checked+=(_,_)=>Quote();twice.Unchecked+=(_,_)=>Quote();
        foreach(var f in fields)f.TextChanged+=(_,_)=>Quote();
        Quote();
        core.Children.Add(WrapText(victory?"仅限刚打赢的这家店。券免费，招募仍看希望。离开本页后关闭这次试算。":"填当前折后价和商品原文增量。只有希望翻倍才勾选，普通憧憬只翻锭。离店后重新核对。",11,Sub,M(0,6,0,4)));
        core.Children.Add(H(Pill("清空试算",()=>{twice.IsChecked=false;foreach(var f in fields.Where(x=>x.IsEnabled))f.Clear();},false,false,25,6),
            MarginOf(Pill("本局抓位  ›",()=>OpenCoach(game,2),false,true,25,7),M(5))));
        void Story(string group,string caption,string context){
            var study=IceScouting.Examples(group).ToArray();
            if(study.Length>0){
                var story=V();bool expanded=false;
                core.Children.Add(MarginOf(Pill("实录   /   "+caption,()=>{
                    story.Children.Clear();expanded=!expanded;if(!expanded)return;
                    story.Children.Add(WrapText("丶明久   ·   N15   /   "+study[0].bv,11,Mint,M(0,5)));
                    story.Children.Add(WrapText(context,12,Ink,M(0,5)));
                    foreach(var e in study){
                        if(group=="HOPE"&&e.at is 1438 or 1656 or 1685.5 or 1695 or 1701 or 1797.267){
                            string title=e.at switch{1438=>"宣告憧憬",1656=>"惊讶叠加折扣",1685.5=>"余额与可花的锭",1695=>"希望分两次入账",1701=>"查看和实选",_=>"维护装置仍只加 1"};
                            story.Children.Add(T(title,12,Mint,true,M(0,9,0,1)));
                        }
                        if(group=="SHOP"&&e.at is 1267.5 or 1498 or 1756.5 or 1787.567 or 1821 or 1905){
                            string label=e.at switch{1267.5=>"原图的纵线",1498=>"迷境分路与密文",1756.5=>"首批货架",1787.567=>"刷新与提款",1821=>"进阶与招募",_=>"回到路线"};
                            story.Children.Add(T(label,12,Mint,true,M(0,9,0,1)));
                        }
                        story.Children.Add(MarginOf(Pill(AnnualStudy.Time(e.at)+"   ↗",()=>Link(e.Url,e.note),false,false,23,6),M(0,5)));
                        story.Children.Add(WrapText(e.note,12,Sub,M(0,3)));
                    }
                },false,true,26,7),M(0,6)));
                core.Children.Add(story);
            }
        }
        if(!victory)Story("SHOP","迷境半价店","原图的店、迷境上路的店和下路改出的半价店分开看。刷新前看不到第二批券。提款取决于个人投资余额。");
        if(!victory)Story("HOPE","折扣与双倍希望","N15 积冰岩骸。先叠加憧憬，再核对半价。希望 5 + 8 × 2 = 21，特种券售价 2 锭，招异德后剩 16 希望。下一批货架仍有折扣，维护装置只加 1 点抗干扰。");
        Story("ZERO","0 锭券也可能花希望","这次「自然条款」结束后，货架标价为零。卡缇招募免费，极境仍花了 2 希望。以当前券面为准。");
        return Boxed(core,"#202F36",0,8,M(0,7));
    }
}
