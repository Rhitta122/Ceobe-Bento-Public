using static Tide.V2;
namespace Tide;
public sealed partial class Shell
{
    UIElement GardenBag(bool game){
        if(PanelForBag(game) is {} pageView)return pageView;
        var nav=H(MarginOf(FolioMark(2,28,Alloy,Skin.Stroke),M(1,0,10)));
        foreach(string key in new[]{"通宝","品相","收藏品","分队","岁时","难度","道具"})
            nav.Children.Add(MapTab(key,()=>GardenOpenBag(game,key),gardenKind==key,33,10));
        var go=Pill("筹谋试算",()=>GardenGo(game,1),false,true,32,11);
        if(BagShortcut(game) is {} bagKey)nav.Children.Add(bagKey);
        var head=Pair(nav,H(T("钱盒 "+run.Bag.Count(x=>x.type=="通宝")+"    ",14,Skin.Second,true),go));
        var query=Input(gardenQuery,"检索名称、效果或分支");AccentInput(query);
        var status=T("",12,Muted);var panel=V();var detail=new Border();var pack=V();
        var view=Scroll(panel);var pages=H();var info=Lacquer(detail,13);
        string group=gardenKind;int page=0;
        Item[] chosen=Array.Empty<Item>();
        void Open(Goods g){
            gardenKind=g.type;gardenChoice=g.id;gardenQuery=g.name;GardenDraw(game);
        }
        foreach(var g in run.Bag.Where(g=>g.type=="通宝"||g.type=="收藏品"||RelicBridge.IsSupport(g)).OrderBy(g=>g.type==group?0:1).ThenByDescending(g=>g.used)){
            var slot=B("",()=>Open(g),Skin.Tile,Skin.Light,33,null,8);LeafRow(slot,false,Alloy);
            slot.Content=Pair(T(g.name,13,g.used?Skin.Accent:Ink,true),T(GardenToss.Kept(g)?"留钱":g.used?"已投":g.memo,12,Skin.Second));
            slot.HorizontalContentAlignment=HorizontalAlignment.Stretch;slot.Margin=M(0,0,0,4);pack.Children.Add(slot);
        }
        if(pack.Children.Count==0)pack.Children.Add(WrapText("还没登记通宝或藏品。点左侧条目即可查看，再按实际持有情况加入。",13,Sub,M(0,7)));
        void Show(){
            panel.Children.Clear();pages.Children.Clear();
            var q=query.Text.Trim();gardenQuery=query.Text;
            chosen=Catalog.Items.Where(e=>e.type==group&&(e.name.Contains(q)||e.desc.Contains(q)||e.rarity.Contains(q)||e.id.Contains(q,StringComparison.OrdinalIgnoreCase))).ToArray();
            int total=chosen.Length;
            int last=Math.Max(0,(total-1)/28);page=Math.Clamp(page,0,last);
            if(total==0){
                gardenChoice="";status.Text="无匹配项";detail.Child=WrapText("尝试缩短关键词，或切到其他类别。",14,Sub,M(0,11));return;
            }
            int first=28*page;
            var slice=chosen.Skip(first).Take(28).ToArray();
            var item=slice.FirstOrDefault(v=>v.id==gardenChoice)??slice[0];
            gardenChoice=item.id;
            status.Text=$"{first+1}–{first+slice.Length}   /   {total}";
            foreach(var q1 in slice){
                var value=q1;
                string flags=value.rarity=="—"?"":value.rarity;
                if(group=="岁时"||group=="分队")flags=value.id.Split('_').Last();
                bool active=value.id==gardenChoice;
                var b=B("",()=>{gardenChoice=value.id;Show();Transit.Reveal(detail,!testing,148);},Skin.Tile,Ink,37,null,9);LeafRow(b,active,Alloy);
                b.Content=Pair(T(value.name,13,active?Alloy:Skin.Light,true),T(flags,12,active?Alloy:Skin.Second));
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.ToolTip=value.desc;b.Margin=M(0,0,0,4);
                panel.Children.Add(b);
            }
            if(last>0){
                var a=Pill("上页",()=>{page--;Show();view.ScrollToTop();},false,true,26,7);
                var z=Pill("下页",()=>{page++;Show();view.ScrollToTop();},false,true,26,7);
                a.IsEnabled=page>0;z.IsEnabled=page<last;pages.Children.Add(a);pages.Children.Add(z);
            }
            detail.Child=GardenItem(item,game);
        }
        query.TextChanged+=(_,_)=>{page=0;Show();view.ScrollToTop();};
        var results=GardenFrame(Area(V(T("名称或效果",13,Skin.Second,true),Gap(6),query,Gap(9)),view,MarginOf(Pair(status,pages),M(0,6))),11,Skin.Surface);
        var host=new Grid();
        void JournalEntry(){
            if(game){bagPending="shop";OpenPage(2);return;}
            var screen=Boxed(null,"#BD101214",10,12);
            var paper=Boxed(BagText("shop",()=>host.Children.Remove(screen)),Paper,11,18);
            paper.MaxWidth=640;paper.MaxHeight=365;screen.Child=paper;host.Children.Add(screen);
        }
        var record=Named(Pill(run.MerchantGone?"行商记录 · 已离开":"行商记录",JournalEntry,
            run.MerchantGone,true,31,8),"背包 · 行商记录");
        record.ToolTip=run.MerchantGone?"后续行商仅作通路。点开可更正。":"记录商品、刷新和行商离开。";
        var inventory=GardenFrame(Area(V(T("本局持有",16,Ink,true),WrapText("投出与持有分开标记",12,Sub,M(0,4,0,10))),
            Scroll(pack),MarginOf(record,M(0,8))),12,Skin.Surface);
        Show();
        host.Children.Add(Lacquer(Area(V(head,MapRule(9)),GardenSplit(GardenSplit(info,inventory,game?255:213),results,game?285:239,true)),game?16:12,true));
        if(!game&&bagPending=="shop"){bagPending="";JournalEntry();}
        return host;
    }
    UIElement GardenItem(Item item,bool game){
        bool coin=item.type=="通宝";var name=item.name;int bandId=Array.IndexOf(GardenBand.Ids,item.id);
        var title=V(Latin(coin?"COPPER   /   JIE GARDEN":"FIELD NOTES",12,Skin.Second),Gap(8),
            DisplayName(name,24,Skin.Banner),Gap(8),WrapText(item.desc,15,Ink));
        var crest=coin?Skin.Emblem(64,Alloy):FolioMark(2,48,Alloy,Skin.Stroke);
        var v=V(Pair(title,MarginOf(crest,M(10,0,6,0))),MapRule(12));
        AddResourceRelic(v,item.id);
        if(item.type=="收藏品"&&RelicBridge.Match(item.id,item.name) is {} effect){v.Children.Add(WrapText(RelicGlimpse(effect),13,Skin.Second));v.Children.Add(LunchButton("查看收益与主力",()=>OpenRelic(game,effect)));}
        bool tool=RelicBridge.Tool(item);
        var own=run.Bag.Where(x=>x.id==item.id&&(!tool||!x.used)).ToArray();
        if(tool)v.Children.Add(WrapText(RelicBridge.Current(run).FirstOrDefault() is {} old&&own.Length==0?
            "记入后将换下"+old+"。":"支援道具同一时间只能用一件。",13,Amber,M(0,0,0,7)));
        if(item.type is "通宝" or "收藏品"||tool){
            if(coin){
                var info=GardenMoney.CoinInfo(own.FirstOrDefault()??new Goods(name,"通宝",null,"",item.id),GardenMarket.Shields(run),GardenMarket.Ingots(run));
                if(info!="")v.Children.Add(WrapText(info,14,Skin.Second,M(0,0,0,8)));
                if(GardenScenery.Find(name) is {} area){
                    var ready=GardenBalanceGuard(run);
                    v.Children.Add(GardenSceneryView(area,GardenMarket.Ingots(run),()=>ready(run)));
                    v.Children.Add(WrapText("只试算该枚离开钱盒时可能拿到的收藏品，未计入本局记录。",12,Sub,M(0,6,0,6)));
                }
                if(GardenMoney.Forbidden(name))v.Children.Add(WrapText("普通筹谋不可单独交出。全盒特殊事件另核。",13,Amber,M(0,2,0,8)));
                if(run.Garden?.Locked.Contains(name)==true)v.Children.Add(WrapText("易与在售记录，先按锁定处理。",13,Amber,M(0,0,0,6)));
            }
            var act=new WrapPanel();
            var button=Key(tool&&own.Length>0?"已在用":own.Length==0?coin?"记入钱盒":"记入藏品":"再记一件",()=>{
                if(run.Done)return;
                GardenChange(game,r=>{
                    RelicBridge.Swap(r,item);
                    r.Bag.Add(new Goods(item.name,item.type,null,"",item.id));r.Log("已持有 · "+name);
                });
            });
            button.IsEnabled=!run.Done&&(!tool||own.Length==0);act.Children.Add(MarginOf(button,M(0,0,6,4)));
            if(coin){
                bool locked=run.Garden?.Locked.Contains(name)==true;
                act.Children.Add(Pill(locked?"取消易与标记":"记为易与在售",()=>GardenChange(game,r=>{
                    var x=GardenData.Info(r);
                    x.Locked=(locked?x.Locked.Where(n=>n!=name):x.Locked.Append(name)).ToArray();
                    r.Log((locked?"解除易与标记 · ":"易与在售 · ")+name);
                }),locked,true,36,9));
            }
            v.Children.Add(act);
            if(own.Length>0&&coin)v.Children.Add(WrapText("通常同种通宝只持一枚。遇到特殊重复时再追加。",12,Sub,M(0,4)));
            for(int i=0;i<own.Length;i++){
                var inst=own[i];v.Children.Add(Rule(9));
                var actions=new WrapPanel();
                if(coin){
                    var g=GardenData.Coins.Value.First(c=>c.id==inst.id);
                    string[] names=new[]{"无品相"}.Concat(Catalog.Items.Where(e=>e.type=="品相"&&g.gild.Contains(e.id)).Select(e=>e.name)).ToArray();
                    var pick=Pick(inst.memo==""?names[0]:inst.memo,names,k=>GardenChange(game,r=>{
                        int j=r.Bag.FindIndex(x=>ReferenceEquals(x,inst));if(j<0)return;
                        var revised=GardenToss.Gild(inst,k==0?"":names[k]);
                        if(ReferenceEquals(inst,revised))return;
                        r.Bag[j]=revised;
                        r.Log(name+" · "+names[k]+(inst.used?"，已清除本轮效果":""));
                    }),104);
                    pick.IsEnabled=names.Length>1&&!run.Done;
                    actions.Children.Add(MarginOf(pick,M(0,0,6,4)));
                    actions.Children.Add(GardenCastButton(inst,game));
                }
                var remove=Pill("移出",()=>GardenChange(game,r=>{
                    int j=r.Bag.FindIndex(x=>ReferenceEquals(x,inst));if(j>=0){r.Bag.RemoveAt(j);r.Log("移出 · "+name);}
                }),false,true,31,9);
                actions.Children.Add(remove);
                v.Children.Add(T("已持有    "+(i+1)+" / "+own.Length,13,Skin.Accent,true,M(0,0,0,7)));
                v.Children.Add(actions);
                var e=Catalog.Items.FirstOrDefault(x=>x.type=="品相"&&x.name==inst.memo);
                if(e!=null)v.Children.Add(WrapText(e.desc,13,Sub,M(0,5)));
                if(GardenMoney.GildRisk(inst) is {Length:>0} risk)v.Children.Add(WrapText(risk,13,Amber,M(0,5)));
            }
            if(coin){
                v.Children.Add(Rule());v.Children.Add(WrapText("按游戏中的钱盒登记。更改品相会清除该枚的投出和留钱标记。若只是纠正记录，请重新标记。",13,Sub));
            }
        }else if(item.type=="分队"&&bandId>0){
            int id=bandId;
            bool chosen=GardenBand.Selected(run)==id;
            var band=Pill((chosen?"已选 · ":"选用 · ")+GardenBand.Profiles[id],()=>{
                SetGardenBand(game,id);GardenGo(game,id==1?1:0);
            },chosen,true,34);
            band.Name="ChooseGardenBand";
            band.IsEnabled=!run.Done;
            v.Children.Add(band);
            v.Children.Add(WrapText("按本局实际分队和解锁档位选择。切换规则后请核对留存券上限。",13,Sub,M(0,8)));
        }
        else if(item.type=="品相")v.Children.Add(WrapText("在「通宝」中点开已持有的一枚，按游戏实际显示登记品相。",14,Sub));
        else v.Children.Add(WrapText("资料编号    "+item.id,12,Muted));
        return Scroll(v);
    }
}

