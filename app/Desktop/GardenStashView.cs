using static Tide.V2;
using BG=Tide.BossGuide;
using GS=Tide.GardenStudy;
namespace Tide;
public sealed partial class Shell
{
    bool gardenSaved;
    string stashChoice="pioneer";
    GardenSlip? presented;
    void CancelPresentation(){
        if(presented==null)return;
        presented=null;gardenRite=false;coachOffers=coachNote="";
    }
    Button OpenStash(bool game,Func<bool>? allow=null){
        int count=GardenStash.Current(run).Length;
        var open=Pill("留存券    "+count+" / "+Num(GardenStash.Slots(run)),()=>{
            if(allow?.Invoke()==false)return;
            if(!gardenSaved&&presented==null&&run.CoachTicket!=""&&GardenStash.Deck.Cards.FirstOrDefault(x=>x.Group=="普通"&&x.Jobs.Contains(run.CoachTicket)) is {} preferred)
                stashChoice=preferred.Id;
            CancelPresentation();gardenSaved=true;GardenGo(game,2);
        },false,true,32,10);
        open.Name="OpenStash";open.ToolTip="只登记游戏中已留存的券。在可特殊招募的节点核对后出示。";return open;
    }
    UIElement GardenWallet(bool game){
        var slips=GardenStash.Current(run);
        int? slots=GardenStash.Slots(run);
        var capacity=GardenNumberBox(slots,"照游戏显示填写留存上限",55);
        capacity.Name="StashLimit";capacity.MaxLength=2;
        string original=capacity.Text;
        var ok=GardenBalanceGuard(run);var owner=run;
        bool Fresh()=>ok(run)&&GardenStash.Slots(run)==slots&&GardenStash.Current(run).SequenceEqual(slips)&&gardenSaved;
        var warn=WrapText("",13,Amber,M(0,4));
        void Alert(string text){warn.Text=text;}
        bool Guard(bool save=false){
            if(!Fresh()){Alert("本局记录已变化，请返回后重新核对。");return false;}
            if(!save&&capacity.Text!=original){Alert("先点上限旁的「核对」，或恢复原值。");return false;}
            return true;
        }
        var limit=Pill("核对",()=>{
            if(!Guard(true))return;
            if(!GardenNumber(capacity.Text,GardenStash.Deck.Max,out var n)||n<GardenStash.Deck.Min||n<slips.Length){
                Alert("上限填 1 到 15，不能低于已留存数。未知留空。");return;
            }
            GardenChange(game,r=>GardenStash.Capacity(r,n));Say("本局留存上限  ·  "+Num(n));
        },false,true,31,7);
        limit.Name="ConfirmLimit";limit.IsEnabled=capacity.IsEnabled=!run.Done;
        var back=Pill("返回券面",()=>{gardenSaved=false;GardenDraw(game);},false,true,32,9);
        back.Name="CloseStash";
        var funds=V(Pair(GardenTitle("留存券","TICKETS"),back),Rule(10));
        bool full=slips.Length>=(slots??GardenStash.Deck.Max);
        funds.Children.Add(Pair(T($"手中   {slips.Length}  /  {Num(slots)}",17,Skin.Accent,true),
                   H(T("上限  ",13,Sub),capacity,MarginOf(limit,M(6)))));
        var reminder=run.Difficulty>=11?"N11 起上限减少。":"";
        funds.Children.Add(WrapText(reminder+"分队和藏品也能改变上限，按这局的显示填写。",13,Sub,M(0,7)));
        var cards=V();
        if(slips.Length==0){
            cards.Children.Add(T("还没有留存券",19,Skin.Light,true,M(0,16,0,7)));
            cards.Children.Add(WrapText("初始招募不能留存。之后拿到招募券，在游戏中点留存，再到右边记一张。",14,Sub));
        }else{
            cards.Children.Add(WrapText(GardenStash.Brief(run),13,Skin.Second,M(0,4,0,10)));
            int row=0;
            foreach(var slip in slips){
                var spec=GardenStash.Find(slip.Kind);if(spec==null)continue;
                int position=++row;
                var offer=Pill("出示",()=>{
                    if(!Guard()||!GardenStash.Present(run,slip))return;
                    presented=slip;gardenRite=true;gardenSaved=false;
                    Say($"出示第 {position} 张  ·  {spec.Name}  ·  比较不扣券");
                    coachOffers="";coachNote=spec.Random?"随机券只填实得的一位，用 *姓名。":"请重新读取或填写本次券面和最终价。确认已招后才移出本张。";
                    GardenGo(game,2);
                },true,true,32,10);
                offer.Name="PresentSlip"+position;
                bool again=false;
                Button cancel=null!;
                cancel=Pill("移出",()=>{
                    if(!Guard())return;
                    if(!again){again=true;cancel.Content="确认";Alert("只更正留存记录。已招募请点「出示」。");return;}
                    GardenChange(game,r=>GardenStash.Remove(r,slip));Say("已更正  ·  移出第 "+position+" 张 "+spec.Name);
                },false,true,32,9);
                cancel.Name="DropSlip"+position;
                offer.IsEnabled=cancel.IsEnabled=!run.Done;
                var label=WrapText($"{position:00}    "+spec.Name,15,Skin.Light);label.VerticalAlignment=VerticalAlignment.Center;
                var block=V(Pair(label,H(offer,cancel)));
                if(spec.Group!="普通")block.Children.Add(WrapText(spec.Range,13,Sub,M(0,4)));
                var matches=GardenStash.Candles(run,spec);
                if(matches.Length>0)block.Children.Add(WrapText("仅秉烛可核    "+string.Join("、",matches.Take(5)),13,Skin.Second,M(0,4)));
                cards.Children.Add(Boxed(block,Skin.Tile,0,8,M(0,0,6,6)));
            }
        }
        var foot=V(warn,WrapText("指点迷津可出示。非首层的误入奇境限一次，入境少得 1 点基础烛火。出示后重核临招、直升和价格。",12,Muted,M(0,6,0,2)));
        var left=GardenFrame(Area(funds,Scroll(cards),foot),15);
        var pick=GardenStash.Find(stashChoice)??GardenStash.Deck.Cards.First();
        var group=new WrapPanel();var all=GardenStash.Deck.Cards;
        foreach(var label in all.Select(x=>x.Group).Distinct()){
            var key=Pill(label,()=>{
                if(!Guard())return;
                stashChoice=all.First(x=>x.Group==label).Id;GardenDraw(game);
            },label==pick.Group,true,29,9);
            key.Name="SlipGroup"+group.Children.Count;group.Children.Add(MarginOf(key,M(0,0,5,5)));
        }
        var console=V(GardenTitle("登记留存","STORE"),Rule(10),group,Gap(6));
        foreach(var item in all.Where(x=>x.Group==pick.Group)){
            var choose=Pill(item.Name,()=>{
                if(!Guard())return;
                stashChoice=item.Id;GardenDraw(game);
            },item.Id==pick.Id,true,31,10);
            choose.Name="ChooseSlip"+Array.IndexOf(all,item);
            choose.HorizontalContentAlignment=HorizontalAlignment.Left;
            choose.ToolTip=item.Range;
            console.Children.Add(MarginOf(choose,M(0,0,6,4)));
        }
        var add=Key(full?"留存已满":"已留存  ·  "+pick.Name,()=>{
            if(full||!Guard()||!ReferenceEquals(owner,run)||pick.Id!=stashChoice)return;
            GardenChange(game,r=>GardenStash.Store(r,pick.Id));Say($"已留存  ·  第 {slips.Length+1} 张  {pick.Name}");
        });
        add.Name="StoreSlip";add.IsEnabled=!full&&!run.Done;
        var end=V(WrapText(full?"已满时不能用新券替换手中的券。":pick.Range,13,full?Amber:Skin.Second,M(0,7,0,9)),add);
        var right=GardenFrame(Area(Gap(0),Scroll(console),end),15,Skin.Surface);
        return GardenSplit(left,right,310);
    }
}
