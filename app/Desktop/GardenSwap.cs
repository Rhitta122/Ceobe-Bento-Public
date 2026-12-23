using static Tide.V2;
namespace Tide;

// Read-only comparison. The player confirms the appearance of the second
// choice screen in person. Never debit or synthesize randomly granted items.
internal static class GardenSwap
{
    internal sealed record Offer(string Kind,string Amount,string After,bool Caution);
    internal sealed record Compare(Offer[] Prices,string Inventory,string[] Risks);
    internal static Compare Quote(Run r){
        int? hp=GardenData.Life(r),gold=GardenMarket.Ingots(r);
        if(hp is <1 or >999)hp=null;
        if(gold is <0 or >9999)gold=null;
        var options=new[]{
            new Offer("随机通宝","整盒","不指定币制",false),
            new Offer("随机花钱","全部源石锭",gold==null?"先核余额":$"交出 {gold} 锭",true),
            new Offer("随机厉钱","5 生命",hp==null?"先核生命":hp<=5?"没有余量":"余 "+(hp-5)+" 生命",hp==null||hp<=5)
        };
        var owned=r.Bag.Where(e=>e.type=="通宝").ToArray();
        var names=owned.Select(q=>q.name.Split(" · ")[0]).ToHashSet();
        string inventory=owned.Length==0?"未登记通宝，先核对游戏里的钱盒。":$"已登记 {owned.Length} 枚，其中 {owned.Count(x=>x.used)} 枚已投出。";
        List<string> risks=new();
        if(gold>0 && LunchCoach.GoldReserve(r)>0)risks.Add("随机花钱会交出全部源石锭，包括已预留的部分。");
        if(names.Contains("厉-商路难行"))
            risks.Add("商路难行离盒后再看纵线。没有新价签就别沿用原路。");
        if(names.Contains("花-烽火台"))
            risks.Add("烽火台的离盒奖励等结算再记，不能提前拿来付 5 生命。");
        if(names.Contains("花-龙门盛景"))
            risks.Add("龙门盛景可能另外消耗源石锭。与交出全部锭同时发生时，以结算顺序为准。");
        string namesLost=string.Join("、",names.Where(x=>x.EndsWith("盛景")&&x!="花-龙门盛景").OrderBy(s=>s,StringComparer.Ordinal));
        if(namesLost.Length>0)risks.Add(namesLost+" 有失去时效果。先查各自进度，别按上限预支。");
        if(names.Contains("花-茧成绢")||names.Contains("花-平沙之盾"))
            risks.Add("先核护盾和续航。全换后可能拿不回原来的组合。");
        if(names.Contains("厉-见灵光"))risks.Add("见灵光在盒时不从战斗拿指挥经验。离盒后再核升级节奏。");
        else if(names.Contains("厉-黑子伏"))risks.Add("黑子伏在盒时才加战斗经验。先查下一次升级还差多少。");
        if(names.Contains("花-界园行"))risks.Add("若有人探查中，界园行离盒后别把归队额外票券算进路线。");
        if(names.Contains("花-孜孜不倦"))risks.Add("孜孜不倦在盒时过节点加 2 锭。全换后先核余额，别继续按每步加锭。");
        if(names.Contains("花-分久必合")||names.Contains("花-武人之争"))risks.Add("投出才有战斗增益。若下一战依赖最后部署位或全队攻击，换后重查。");
        if(gold==0)risks.Add("现有 0 锭。若能选花钱，仍会失去旧币。再换前重查余火与新钱盒。");
        if(owned.Length>0&&risks.Count==0)risks.Add("换前检查依赖的在盒效果和品相。随机新币未必能补上。");
        return new(options,inventory,risks.ToArray());
    }
}

public sealed partial class Shell
{
    FrameworkElement GardenSwapBox(Func<bool> committed,out Action clear){
        var details=V();
        details.Name="FullSwapDetail";
        details.Visibility=Visibility.Collapsed;
        Button toggle=null!;
        void ChangeView(){
            bool open=details.Visibility!=Visibility.Visible;
            if(open&&!committed()){Say("先保存左侧的资源数值，再比较全换。");return;}
            details.Children.Clear();
            details.Visibility=open?Visibility.Visible:Visibility.Collapsed;
            toggle.Content=open?"收起":"全换试算";
            if(!open)return;
            var test=GardenSwap.Quote(run);
            details.Children.Add(WrapText("仅在「抛出钱盒」确实出现时比较。三条都失去整盒旧币，再随机获得等量新币。",13,Ink,M(0,8)));
            foreach(var v in test.Prices){
                var line=Pair(T(v.Kind,14,Skin.Light,true),T(v.Amount+"    /    "+v.After,13,v.Caution?Amber:Skin.Second,true));
                details.Children.Add(MarginOf(line,M(0,6)));
            }
            details.Children.Add(WrapText(test.Inventory+"这里只算选项直接支出，不扣本局资源。",13,Sub,M(0,10)));
            foreach(var v in test.Risks)details.Children.Add(WrapText(v,13,Skin.Second,M(0,6)));
            var scene=run.Bag.Where(x=>x.type=="通宝").Select(x=>GardenScenery.Find(x.name)).OfType<GardenScenery.Area>().ToArray();
            if(scene.Length!=0){
                details.Children.Add(Rule(8));
                details.Children.Add(WrapText("若确实离盒，按每枚持有期间的进度单算。换币后重新核对，不把结果当作已到账。",13,Sub));
                var items=run.Bag.ToArray();
                foreach(var coin in scene)details.Children.Add(GardenSceneryView(coin,GardenMarket.Ingots(run),()=>committed()&&items.SequenceEqual(run.Bag)));
            }
            if(GardenVisits.All is {} book){
                var clips=new WrapPanel();
                foreach(var row in book.Clips.Where(x=>x.Title.Contains("全换")&&(x.No==2&&x.Kind=="资源"||x.No==7&&x.Kind is "通宝" or "资源"))){
                    string caption=row.No==2?"五生命换厉钱":row.Kind=="通宝"?"连续全换":"零锭换花钱";
                    var button=Pill(caption+" ↗",()=>Link(row.Link(0)),false,true,28,8);button.Name="FullSwapCase";
                    button.ToolTip=row.Title+"   "+row.Clock(0);clips.Children.Add(MarginOf(button,M(0,6,6,0)));
                }
                details.Children.Add(clips);
            }
        }
        toggle=Pill("全换试算",ChangeView,false,true,30,10);
        toggle.Name="FullSwap";
        clear=()=>{if(details.Visibility==Visibility.Visible)ChangeView();};
        return Boxed(V(Pair(T("抛出钱盒",15,Skin.Light,true),toggle),details),Skin.Tile,0,10);
    }
}
