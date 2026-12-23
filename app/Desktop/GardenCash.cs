using static Tide.V2;
namespace Tide;
internal static class GardenMoney
{
    internal static bool Forbidden(string name)=>name.Split(" · ")[0].Split('-').Last() is
        "烽火台" or "捕风" or "钱盒底板" or "勾吴盛景" or "岁醒天时" or "无皎之昧";
    internal static bool CanCast(Goods g)=>g.type=="通宝"&&!g.name.StartsWith("花-烽火台")&&g.name!="衡-钱盒底板"&&
        Catalog.Items.FirstOrDefault(x=>x.id==g.id)?.desc.Contains("不会被投出")!=true;
    internal static string CoinInfo(Goods g,int? shields,int? ingots){
        bool kept=GardenToss.Kept(g);
        return g.name switch{
            "花-平沙之盾" or "花-茧成绢" or "花-火上之灶"=>GardenToss.Amount(g,shields,ingots),
            "花-界园行"=>(g.used?"界园投出可刷新出先行一步。每次入盒仅一次，留钱不刷新次数。":"在界园投出可刷新出先行一步。")+"在盒时归队额外带回普通 4 票、燃烛 6 票。",
            "厉-左秉烛"=>kept?"保留不会再触发，别多扣生命或多算攻击。":"投出目标生命 −2，攻击 +200。额外投出每次 +100，含基础最多 +1000。",
            "花-烽火台"=>"离开钱盒时触发。普通筹谋无法单独交出，不算已投出。",
            "花-载道远"=>GardenBand.Copper(g),
            "厉-商路难行"=>"在盒时查看当前纵向通路，通行核对价签。"+(kept?"留钱不再扣锭。":"投出另扣 5 锭。"),
            "花-神秘商贾"=>"入盒获得票券。买道具和失与得交换带来的希望需要本轮投出。",
            "衡-鸿蒙开荒"=>kept?"继续保留，不重复加票券或烛火。":"在界园投出加 4 票，在残识投出加 2 烛火。下次重投前核对是否已变化。",
            "花-锦囊秒购"=>kept?"留钱不再触发换取收藏品。":"投出有大量生命消耗。低生命局先复核效果与保命条件。",
            _=>Forbidden(g.name)?"不把此币列为普通筹谋可单独交出的候选。":""
        };
    }
    // Fixed prices only. No credit for shields, coin effects or a possible heal.
    internal static (int Number,int Left)? Budget(GardenRun g,int? life){
        if(life is not int left||left is <1 or >999||g.Exchanges is <0 or >999)return null;
        int n=0;
        while(GardenData.Exchange(Math.Min(5,g.Exchanges+n),g.Flower,g.ThirdChosen&&g.Exchanges>=2) is int due&&left>due){left-=due;n++;}
        return (n,left);
    }
    internal static string BudgetNote(GardenRun g,int? life){
        if(Budget(g,life) is not {} b||b.Number==0)return "";
        string rule=g.Flower&&(!g.ThirdChosen||g.Exchanges<2)?"暂按普通价，":"";
        return $"{rule}若至少留 1 生命，最多再换 {b.Number} 次，余 {b.Left}。只算标价，不含护盾与额外损益。";
    }
    static readonly int[] GildCost={3,6,10};
    internal static int? GildNext(GardenRun g)=>g.Exchanges==0&&g.Gilded is >=0 and <3?GildCost[g.Gilded]:null;
    internal static string GildQuote(GardenRun g,int? gold){
        if(g.Exchanges>0)return "已交换，附着入口已关闭。原品相不会随换币保留。";
        if(GildNext(g) is not int price)return "本次三次附着均已登记。到新筹谋时清零。";
        string notes=$"下次 {price} 锭";
        if(gold is not int n)return notes+"    ·    按当前余额核对。";
        return n<price?notes+$"    ·    还差 {price-n} 锭。":notes+$"    ·    余 {n-price} 锭"+
            (g.Gilded<2?$"    ·    做完剩余次数共需 {GildCost.Skip(g.Gilded).Sum()} 锭。":"。");
    }
    internal static string GildRisk(Goods g){
        if(g.type!="通宝")return "";
        if(Forbidden(g.name))return "通常不可单独附着品相。全盒特殊选项另核。";
        return (g.used?"已投出，附着后会失去当前效果。":"")+(g.memo!=""?"新选品相会覆盖「"+g.memo+"」。":"");
    }
    internal static bool HasFlower(Run r)=>r.Bag.Any(g=>CanCast(g)&&g.used&&!GardenToss.Kept(g)&&(g.name.StartsWith("花-")||g.memo=="相合"));
    internal static string Reroll(Run r){
        var g=GardenData.Info(r);var price=g.TossFee;var balance=GardenData.Ticket(r);
        if(price==null)return r.Difficulty==18?"N18 重新投钱费用有变化。依本轮按钮填数。":"按本轮重新投钱的按钮标价填数，免费填 0。";
        if(balance==null)return "已填标价 "+price+"。票券余额尚未核对。";
        int n=balance.Value-price.Value;
        return n<0?"现有票券不足。":n<(g.Reserve??0)?"会占用预留的票券。":
            "预计余 "+n+" 张，扣除预留后"+(n-(g.Reserve??0)>=3?"还够一次纵移。":"不够一次纵移。");
    }
}
public sealed partial class Shell
{
    internal static bool GardenNumber(string s,int limit,out int? value){
        value=null;if(string.IsNullOrWhiteSpace(s))return true;
        if(!int.TryParse(s.Trim(),out int i)||i<0||i>limit)return false;
        value=i;return true;
    }
    TextBox GardenNumberBox(int? value,string tip,int width=64){
        var box=Input(value?.ToString()??"",tip);box.MaxLength=4;box.Width=width;box.Padding=M(7,4,5,4);box.MinHeight=32;
        box.TextAlignment=TextAlignment.Center;
        System.Windows.Automation.AutomationProperties.SetName(box,tip);
        return box;
    }
    // A form can stay open while a capture or a second window changes the
    // working balance. Compare the original view and numbers just before saving.
    static Func<Run,bool> GardenBalanceGuard(Run original){
        var board=original.Map;
        static object Key(Run r){
            var g=r.Garden;
            return new{r.Id,r.Floor,r.Difficulty,r.Done,r.GoldOverride,
                ticket=GardenData.Ticket(r),shields=GardenData.Stat(r,"护盾"),
                goldKnown=g?.GoldChecked,shieldKnown=g?.ShieldChecked,keep=g?.Reserve,toss=g?.TossFee,slots=g?.Redeemed,
                fire=g?.Candles,life=g?.OverLife,cap=g?.LifeCap,hope=g?.OverHope,
                shownLife=GardenData.Stat(r,"目标生命值"),shownHope=GardenData.Stat(r,"希望")};
        }
        var state=Key(original);
        return r=>ReferenceEquals(original,r)&&ReferenceEquals(board,r.Map)&&state.Equals(Key(r));
    }
    static void NoteIngots(Run r,int? value){
        var g=GardenData.Info(r);
        if(!g.GoldChecked&&value==null)return;
        r.GoldOverride=value;g.GoldChecked=value.HasValue;
    }
    static void NoteShields(Run r,int? value){
        var g=GardenData.Info(r);
        if(!g.ShieldChecked&&value==null)return;
        g.ShieldChecked=value.HasValue;
        if(value is int n)r.HudStats["护盾"]=n.ToString();else r.HudStats.Remove("护盾");
    }
    FrameworkElement GardenTickets(bool game){
        var same=GardenBalanceGuard(run);
        var cash=GardenNumberBox(GardenData.Ticket(run),"当前票券",54);var keep=GardenNumberBox(Garden.Reserve,"预留票券",48);
        var note=WrapText("",12,Amber);
        var button=Pill("核对",()=>{
            if(!same(run)){note.Text="地图或余额变了，请重新打开路线再核对。";return;}
            if(!GardenNumber(cash.Text,999,out int? n)||!GardenNumber(keep.Text,999,out int? k)){note.Text="请填 0 到 999，未知留空。";return;}
            GardenChange(game,r=>{SetTickets(r,n,k);r.Log("票券手记 · "+Num(n)+"   预留 "+Num(k??0));});
        },false,true,32,10);
        return V(MarginOf(H(T("票券 ",13,Sub),cash,T("  留 ",13,Sub),keep,MarginOf(button,M(7))),M(0,8)),note);
    }
    static void SetTickets(Run r,int? n,int? k){
        if(n.HasValue)r.HudStats["票券"]=n.Value.ToString();else r.HudStats.Remove("票券");
        var g=GardenData.Info(r);g.Bound=n.HasValue;g.Reserve=k;
    }
    FrameworkElement GardenNodeNote(Board b,int i,bool game){
        var cell=b.nodes[i];var key=GardenData.Area(b.floor)+" · "+GardenData.Pos(cell)+" "+cell.type;
        var draft=Input(Garden.Notes.GetValueOrDefault(key,""),"商品、条件或下次要做的事");draft.MaxLength=120;draft.FontSize=12;
        var record=Pill("记下",()=>GardenChange(game,r=>{
            if(draft.Text.Trim()=="")GardenData.Info(r).Notes.Remove(key);else GardenData.Info(r).Notes[key]=draft.Text.Trim();
            r.Log("节点手记 · "+key);
        }),false,true,34,7);
        return V(T("本局手记    "+key,12,Muted,false,M(0,8,0,4)),Pair(draft,MarginOf(record,M(5))));
    }
    UIElement GardenCash(bool game){
        var same=GardenBalanceGuard(run);
        var form=V(GardenTitle("资源核对","BALANCE"),Gap(9));
        var help=WrapText("随地图更新的读数在换图后需要再核对。橙色项目由你填写。",12,Sub,M(0,4));
        var edits=new List<(TextBox box,string key,int limit,Action<Run,int?> set)>();
        var g=Garden;
        void Number(string label,string title,int? value,Action<Run,int?> set,int limit=999,bool auto=false){
            var field=GardenNumberBox(value,label+"   "+title,68);
            var line=Pair(V(T(label,14,auto?Skin.Second:Skin.Accent,true),T(title,12,Muted)),field);
            form.Children.Add(MarginOf(line,M(0,6,0,6)));edits.Add((field,label,limit,set));
        }
        Number("票券","手填，当前可用余额",GardenData.Ticket(run),(r,x)=>SetTickets(r,x,g.Reserve));
        Number("预留","先留给纵移或商店",g.Reserve,(r,x)=>GardenData.Info(r).Reserve=x);
        Number("重投标价","看本轮按钮，免费填 0",g.TossFee,(r,x)=>GardenData.Info(r).TossFee=x);
        Number("源石锭",!g.GoldChecked&&run.GoldOverride is int priorGold?$"上次 {priorGold}，本次待核":"当前余额，投出时另记",GardenMarket.Ingots(run),NoteIngots,9999);
        Number("护盾",!g.ShieldChecked&&GardenData.Stat(run,"护盾") is int priorShield?$"上次 {priorShield}，本次待核":"不与目标生命相加",GardenMarket.Shields(run),NoteShields);
        Number("目标生命","图示 "+Stock("目标生命值")+"，留空沿用",g.OverLife,(r,x)=>GardenData.Info(r).OverLife=x,999,true);
        if(run.Floor==9)Number("生命上限","点睛回血按上限截断",g.LifeCap,(r,x)=>GardenData.Info(r).LifeCap=x);
        Number("希望","图示 "+Stock("希望")+"，留空沿用",g.OverHope,(r,x)=>GardenData.Info(r).OverHope=x,999,true);
        if(run.Floor>8)Number("烛火","图示 "+Stock("烛火")+"，留空沿用",g.Candles,(r,x)=>GardenData.Info(r).Candles=x,99,true);
        bool outdated=false;
        Button? save=null;
        void Save(){
            if(outdated){GardenGo(game,1);return;}
            if(!same(run)){
                outdated=true;save!.Content="重新核对当前资源";help.Text="地图或余额已更新，旧表未保存。重新核对会清空这次输入。";
                help.Foreground=C(Amber);return;
            }
            var vals=new List<int?>();
            foreach(var e in edits){
                if(!GardenNumber(e.box.Text,e.limit,out var n)){help.Text=e.key+" 请填 0 至 "+e.limit+"，未知留空。";help.Foreground=C(Amber);return;}
                vals.Add(n);
            }
            if(run.Floor==9&&vals[edits.FindIndex(x=>x.key=="生命上限")] is int cap){
                int? life=vals[edits.FindIndex(x=>x.key=="目标生命")]??GardenData.Stat(run,"目标生命值");
                if(cap==0||life>cap){help.Text="生命上限须大于零，且不低于当前目标生命。";help.Foreground=C(Amber);return;}
            }
            GardenChange(game,r=>{for(int i=0;i<vals.Count;i++)edits[i].set(r,vals[i]);r.Log("手记 · 核对本局资源");});
        }
        form.Children.Add(help);
        save=Key("保存本局资源",Save);save.Name="ConfirmGardenBalance";
        var left=GardenFrame(Area(Gap(0),Scroll(form),V(Gap(8),save)),14,Skin.Surface);
        var right=V();
        var positions=new[]{"未交换","已换 1 次","已换 2 次","已换 3 次","已换 4 次","已换 5 次及以上"};
        var num=Pick(positions[Math.Clamp(g.Exchanges,0,5)],positions,i=>GardenChange(game,r=>{
            var t=GardenData.Info(r);t.Exchanges=i;if(i<2)t.ThirdChosen=false;
        }),148);
        var toggle=Pill(g.Flower?"花团锦簇 ✓":"花团锦簇",()=>SetGardenBand(game,g.Flower?0:1),g.Flower,true,32,9);
        var row=new WrapPanel();row.Children.Add(toggle);row.Children.Add(num);
        right.Children.Add(Pair(GardenTitle("筹谋","EXCHANGE"),row));
        right.Children.Add(Rule(9));
        int? price=GardenData.Exchange(g.Exchanges,g.Flower,g.ThirdChosen),life=GardenData.Life(run);
        var fee=H(T("下次交换   ",14,Ink),T("−"+Num(price),25,Skin.Accent,true),T("  目标生命",14,Ink),T("       当前 "+Num(life),14,Sub));
        right.Children.Add(fee);
        if(g.Flower&&g.Exchanges>=2)right.Children.Add(MarginOf(Pill(g.ThirdChosen?"花队专属选项已确认":"确认从第 3 次起用花队专属选项",()=>GardenChange(game,r=>GardenData.Info(r).ThirdChosen=!GardenData.Info(r).ThirdChosen),g.ThirdChosen,true,31),M(0,7)));
        string why=g.Flower&&!g.ThirdChosen?"前两次各 1。第三次起看花队专属选项，确认后按每次 1 计算。":
            g.Flower?"花队专属选项已记入。每次花费 1，按实际界面核对。":"普通次序为 1、1、2、2，之后每次 3。换到另一个筹谋节点时，次数改回未交换。";
        if(life==null)why+="  先核对当前生命。";
        else if(life<=price)why+="  生命没有余量，先别换。";
        else why+="  下次换完预计余 "+(life-price)+"。";
        right.Children.Add(WrapText(why,14,life<=price?Amber:Ink,M(0,7)));
        if(GardenMoney.BudgetNote(g,life) is {Length:>0} budget)right.Children.Add(WrapText(budget,13,Skin.Second,M(0,4)));
        var attr=new[]{"尚未附着","已附着 1 次","已附着 2 次","已附着 3 次"};
        var done=Pick(attr[Math.Clamp(g.Gilded,0,3)],attr,i=>GardenChange(game,r=>GardenData.Info(r).Gilded=i),135);
        done.IsEnabled=g.Exchanges==0&&!run.Done;
        var nextNode=Pill("新筹谋",()=>GardenChange(game,r=>{
            var t=GardenData.Info(r);t.Exchanges=t.Gilded=0;t.ThirdChosen=false;r.Log("筹谋 · 重置本节点次数");
        }),false,true,32,9);
        right.Children.Add(Rule(9));
        right.Children.Add(Pair(T("附着品相",16,Ink,true),H(done,MarginOf(nextNode,M(6)))));
        var wallet=GardenMarket.Budget(run);
        if(wallet.Reserve>0)right.Children.Add(WrapText(wallet.Status+"下方按可用锭试算。",13,Sub,M(0,5)));
        right.Children.Add(WrapText(GardenMoney.GildQuote(g,wallet.Spendable),14,GardenMoney.GildNext(g)>wallet.Spendable?Amber:Skin.Second,M(0,7)));
        if(g.Exchanges==0&&g.Gilded<3){
            right.Children.Add(WrapText("换币前可依次花 3、6、10 锭。按本次筹谋登记次数和最新余额，只试算。",13,Sub,M(0,4)));
            string active=string.Join("、",run.Bag.Where(x=>x.type=="通宝"&&x.used&&!GardenMoney.Forbidden(x.name)).Select(x=>x.name).Distinct());
            if(active.Length>0)right.Children.Add(WrapText("给已投出的 "+active+" 附着，会失去正在生效的效果。先核对再确认。",13,Amber,M(0,5)));
        }
        right.Children.Add(Rule(12));
        right.Children.Add(Pair(GardenTitle("本轮投钱","COPPERS"),Pill("查看钱盒",()=>GardenOpenBag(game,"通宝"),false,true,31)));
        right.Children.Add(WrapText(GardenMoney.Reroll(run),14,Ink,M(0,7)));
        var coins=run.Bag.Where(z=>z.type=="通宝").ToArray();
        if(g.Flower)right.Children.Add(WrapText(GardenMoney.HasFlower(run)?"本轮已登记花钱投出，分队奖励按本轮 +1 票券核对，未写入余额。":"新投出花钱再核对分队的 1 张票券。留钱不计作新投出。",13,Skin.Second,M(0,7)));
        bool dirty=false;
        Func<bool> available=()=>!dirty&&same(run);
        var fullSwap=GardenSwapBox(available,out var clearSwap);
        foreach(var e in edits)e.box.TextChanged+=(_,_)=>{dirty=true;clearSwap();};
        var rollList=Scroll(right);rollList.Name="TossScroll";RestoreCoins(game,rollList);
        if(coins.Any(x=>x.used&&GardenMoney.CanCast(x)))right.Children.Add(GardenKeepPanel(game,rollList,available));
        right.Children.Add(MarginOf(fullSwap,M(0,9)));
        if(!coins.Any())right.Children.Add(WrapText("在钱盒里记下持有通宝，再标记本轮已投出。这里只试算，不会自行记账。",14,Sub,M(0,9)));
        foreach(var q in coins){
            var info=GardenMoney.CoinInfo(q,GardenMarket.Shields(run),GardenMarket.Ingots(run));
            var content=V(T(q.name+(q.memo==""?"":"   ·   "+q.memo),14,Skin.Light,true));
            if(info!="")content.Children.Add(WrapText(info,13,q.used?Skin.Second:Sub,M(0,4)));
            if(q.used&&GardenToss.Unit(q)!="")content.Children.Add(GardenStamp(q,game,rollList,available));
            var button=GardenCastButton(q,game,rollList,available);
            right.Children.Add(MarginOf(Boxed(Pair(content,MarginOf(button,M(8))),Skin.Tile,0,11),M(0,7)));
        }
        if(g.Notes.Count>0){
            right.Children.Add(Rule());
            right.Children.Add(GardenTitle("节点手记","MEMOS"));
            foreach(var (key,value) in g.Notes)right.Children.Add(WrapText(key+"    "+value,13,Skin.Light,M(0,7)));
        }
        return GardenSplit(GardenFrame(rollList,15),left,302,true);
    }
    Button GardenCastButton(Goods item,bool game,ScrollViewer? scroll=null,Func<bool>? available=null){
        bool may=GardenMoney.CanCast(item);
        var btn=Pill(!may?"不会投出":GardenToss.Kept(item)?"已保留 ✓":item.used?"已投出 ✓":"记为投出",()=>{
            if(available?.Invoke()==false){Say("请先保存左栏或重新核对资源。");return;}
            if(!may||!run.Bag.Any(x=>ReferenceEquals(x,item)))return;
            CoinChange(game,scroll,r=>{
                int idx=r.Bag.FindIndex(x=>ReferenceEquals(x,item));
                if(idx>=0){r.Bag[idx]=GardenToss.Mark(item,!item.used);r.Log(item.name+(!item.used?" · 本轮投出":" · 清除本轮标记"));}
            });
        },item.used,true,31,8);
        btn.Name="TossMark";
        btn.ToolTip=!may?"本枚通宝不会被投出":item.used?"取消本轮标记和投出时的数值":"按游戏底栏实际投出登记，不改余额";
        btn.IsEnabled=may&&!run.Done;return btn;
    }
    void GardenOpenBag(bool game,string kind){
        gardenKind=kind;gardenQuery=gardenChoice="";
        if(game){mode="藏品";RefreshHud();}else Nav(2);
    }
}

