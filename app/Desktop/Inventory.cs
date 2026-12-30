using System.Windows.Controls.Primitives;
using static Tide.V2;

namespace Tide;

public sealed partial class Shell
{
    int bagTab, bagDensity;
    bool bagByValue, bagMerge = true;
    string bagRarity = "", bagPending = "";
    int bagIndex = -1;
    static string[] bagResources=>Catalog.Sami?new[]{"目标生命值","希望","源石锭","钥匙","抗干扰指数","坍缩值"}:new[]{ "目标生命值", "护盾", "指挥等级", "希望", "源石锭", "行动力" };

    FrameworkElement Counters(bool dark,Board? snapshot=null,int? signal=null)
    {
        var strip=H();
        string[] fields=Catalog.Sui?new[]{"目标生命值","护盾","指挥等级","希望","源石锭","票券","烛火"}:
            Catalog.Sarkaz?new[]{"目标生命值","护盾","指挥等级","希望","源石锭","构想","负荷"}:
            Catalog.Sami?new[]{"目标生命值","护盾","指挥等级","希望","源石锭","抗干扰指数","坍缩值"}:bagResources;
        foreach(string k in fields){
            string val=k=="源石锭" ? (snapshot==null?run.Gold:snapshot.savedGold??snapshot.gold)?.ToString()??"—" : (snapshot==null?run.HudStats:snapshot.resources).GetValueOrDefault(k,"—");
            var color=k switch{"目标生命值"=>"#86D9FF","希望" or "指挥等级"=>"#FFCE5E","源石锭"=>"#62F1C5","抗干扰指数"=>"#92EAF5","坍缩值"=>"#DFC3FC",_=>Ink};
            bool meter=k=="抗干扰指数"&&signal.HasValue&&snapshot==null;
            if(meter)val=signal.ToString()!;
            if(k=="行动力")color=Skin.Second;
            string mode="";
            if(snapshot==null){
                string? memory=LiveWallet.Manual(run,k);
                string? fresh=run.Auto(k),previous=run.Wallet?.Hint(run,k);
                if(meter){mode="图";}
                else if(memory!=null){val=memory;mode="手";}
                else if(fresh!=null){val=fresh;mode="图";}
                else if(previous!=null){val=previous;mode="待核";}
                else if(run.WindowOwns(k))val="—";
                else if(Catalog.Sui)val=k switch{
                    "源石锭"=>GardenMarket.Ingots(run)?.ToString()??"—",
                    "护盾"=>GardenMarket.Shields(run)?.ToString()??"—",
                    "票券"=>GardenData.Ticket(run)?.ToString()??"—",_=>val};
            }
            var item=ResourceField(k,val,color,meter,dark,mode);
            strip.Children.Add(item);
        }
        return strip;
    }

    UIElement BagPage()=>Inventory(false);

    UIElement Inventory(bool game)
    {
        if(PanelForBag(game) is {} pageView)return pageView;
        var host=new Grid();
        void Reload(){ if(game) RefreshHud(); else Nav(2); }
        void OpenForm(string form,int idx=-1){
            if(game){bagPending=form;bagIndex=idx;OpenPage(2);return;}
            if(form=="catalog"){
                itemType=bagTab==1&&!(reading?.Goods.Length>0)?Catalog.Secondary:"";itemQuery="";
            }
            var screen=Boxed(null,"#BD101214",10,12);
            resourceEditor=new(screen);
            void Cancel(){host.Children.Remove(screen);resourceEditor=null;}
            UIElement view=form switch{
                "discard" when LunchCoach.Black=>DiscardView(Cancel),
                "yellow" when LunchCoach.Black=>ForestMarketView(Cancel),
                "restore" when LunchCoach.Black=>ForestReturnView(Cancel),
                "catalog"=>BagCatalog(Cancel),
                "item"=>BagEdit(idx,Cancel),
                "status"=>BagFields(Cancel),
                _=>BagText(form,Cancel)
            };
            var paper=Boxed(view,Paper,11,18);
            paper.MaxWidth=form=="catalog"?880:form is "yellow" or "restore" or "discard"?756:640;
            paper.MaxHeight=form is "catalog" or "yellow" or "restore" or "discard"?535:365;
            screen.Child=paper;
            host.Children.Add(screen);
        }
        var stock=run.Bag.Select((item,index)=>(item,index)).Where(x=>x.item.type=="零件").ToArray();
        var n=run.Bag.Count(x=>x.type=="收藏品"&&!x.used);
        int weather=run.Bag.Count(x=>x.type=="实托邦");
        string limit=LunchCoach.Black?ForestExchange.Read(run).Caption:$"{stock.Length}/"+run.HudStats.GetValueOrDefault("零件容量","—");
        var tabs=H();
        var names=new[]{"收藏品  "+n,Catalog.Sami?"密文板  "+run.Bag.Count(g=>g.type=="密文板"&&!g.used):$"零件箱  {limit}","编队","所有干员"};
        for(int i=0;i<names.Length;i++){
            int tab=i;
            var b=MapTab(names[i],()=>{bagTab=tab;Reload();},bagTab==i,game?34:32,game?15:8);
            if(tab==0&&weather>0)b.ToolTip=$"另有 {weather} 项实托邦记录，可在「全部」中查看";
            tabs.Children.Add(b);
        }
        if(LunchCoach.Black)tabs.Children.Add(Named(Pill("失与得",()=>OpenForm("restore"),false,true,30),"失与得试算","核对本次能交出的藏品，只试算不改背包"));
        var stats=Flat(Counters(true),()=>OpenForm("status"),Catalog.Sami?"校正本局资源":"校正本局资源与零件容量");
        var header=V(Pair(new Viewbox{Child=tabs,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left},stats),MapRule(8));
        UIElement Empty(string message,string label,Action cb){
            var content=V(Center(message,15,Gray),Gap(15),Pill(label,cb,true,true,32,18));
            content.HorizontalAlignment=HorizontalAlignment.Center;content.VerticalAlignment=VerticalAlignment.Center;return content;
        }
        var add=Pill("＋ 添加物品",()=>OpenForm("catalog"),false,true,30);
        string? candidate=reading?.Held==null&&reading?.Goods.Length>0 ? "画面候选 "+reading.Goods.Length : null;
        if(candidate!=null)add.Content=T(candidate,13,Leaf,true);
        var bottom=H();
        UIElement body;
        if(Catalog.Sami&&bagTab==1){
            body=TotemPage(game);
            bottom.Children.Add(T("密文板只在本地记账，宣告后可从主窗撤销。",12,Gray));
        }else if(bagTab==2||bagTab==3){
            bool team=bagTab==2;
            var here=team?run.Team:run.Roster;
            var grid=new UniformGrid{Columns=game?6:5};
            foreach(var name in here){
                bool selected=team||run.Team.Contains(name);
                var initials=Center(name.Substring(0,1),23,selected?Leaf:Snow,true);
                var icon=Boxed(initials,selected?"#24443B":"#383A3F",21);icon.Width=icon.Height=42;
                icon.HorizontalAlignment=HorizontalAlignment.Center;
                var slot=Boxed(V(icon,Gap(5),Center(name,14,Snow,true),Center(selected?"在编":"已招募",11,selected?Leaf:Gray)),Fog,8,14,new Thickness(5));
                slot.ToolTip=name;grid.Children.Add(slot);
            }
            string action=team?"编辑编队":"编辑已招募干员";
            void Edit()=>OpenForm(team?"team":"roster");
            body=here.Count==0 ? Empty(team?"暂未记录本局编队":"暂未记录本局已招募干员",action,Edit) : Scroll(grid);
            bottom.Children.Add(T((team?"当前编队  ":"已录入  ")+here.Count+" 人",14,Gray,false,M(0,0,16)));
            bottom.Children.Add(Pill(action,Edit,false,true,30));
        }else{
            bool parts=bagTab==1;
            var panel=new Border();
            void Draw(){
                int cols=parts?4:new[]{3,4,7,12}[Math.Clamp(bagDensity,0,3)];
                var cards=new UniformGrid{Columns=cols};
                var rows=run.Bag.Select((item,index)=>(item,index)).Where(x=>parts==(x.item.type==Catalog.Secondary));
                if(parts){
                    rows=SortedParts(rows);
                } else if(bagRarity!=""){
                    rows=rows.Where(x=>Info(x.item)?.rarity==bagRarity);
                }
                var groups=rows.GroupBy(x=>
                    !parts&&bagMerge?x.item.type+"|"+x.item.name+"|"+x.item.used:x.index.ToString());
                foreach(var set in groups){
                    var first=set.First();
                    cards.Children.Add(BagSlot(first.item,set.Count(),cols,parts,game,()=>OpenForm("item",first.index)));
                }
                if(cards.Children.Count>0)panel.Child=Scroll(cards);
                else if(!parts&&bagRarity.Length>0)
                    panel.Child=Empty("本局暂无 "+bagRarity+" 收藏品","显示全部",()=>{bagRarity="";Reload();});
                else panel.Child=Empty(parts?"零件箱为空":"本局还没有收藏品",candidate??"＋ 从图鉴添加",()=>OpenForm("catalog"));
            }
            Draw(); body=panel;
            if(parts){
                if(LunchCoach.Black)bottom.Children.Add(Named(Pill("黄商店",()=>OpenForm("yellow"),false,true,30),"黄商店"));
                var (total,missing)=ForestExchange.Valuation(stock.Select(x=>x.item));
                var sum=H();var sort=H();
                if(LunchCoach.Black)sort.Children.Add(Named(Pill("清箱试算",()=>OpenForm("discard"),false,true,28,9),"清箱试算","点选零件，对照箱位、返锭和加成。只试算，不移除。"));
                sum.Children.Add(T((missing>0?"已知总估价  ":"总估价  ")+total,16,Snow,true,M(0,0,12)));
                if(missing>0)sum.Children.Add(T(missing+" 件未估价",12,Gray,false,M(0,0,12)));
                foreach(bool value in new[]{false,true})sort.Children.Add(Pill(value?"按估价 ↓":"按类型",()=>{bagByValue=value;Reload();},bagByValue==value,true));
                body=Area(MarginOf(Pair(sum,sort),M(4,0,0,6)),panel);
            }else{
                foreach(string level in new[]{"","N","R","SR"}){
                    var btn=Pill(level==""?"全部":level,()=>{bagRarity=level;Reload();},level==bagRarity,true,28,12);
                    bottom.Children.Add(btn);
                }
                var slider=new Slider{Minimum=0,Maximum=3,TickFrequency=1,IsSnapToTickEnabled=true,
                    Value=bagDensity,Width=game?175:125,Focusable=false,Foreground=C(Leaf),VerticalAlignment=VerticalAlignment.Center,
                    Margin=M(8,0,8),ToolTip="显示密度 · 3 / 4 / 7 / 12 列"};
                slider.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>
                <Grid Height='26' Background='Transparent'><Border Height='4' CornerRadius='2' Background='#67696D' />
                <Track x:Name='PART_Track'>
                <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Opacity='0'/></Track.DecreaseRepeatButton>
                <Track.Thumb><Thumb Width='15' Height='15'><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Fill='White'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
                <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Opacity='0'/></Track.IncreaseRepeatButton>
                </Track></Grid></ControlTemplate>");
                slider.IsMoveToPointEnabled=true;
                slider.ValueChanged+=(_,_)=>{int v=(int)Math.Round(slider.Value);if(bagDensity==v)return;bagDensity=v;Draw();};
                bottom.Children.Add(MarginOf(I("\uE8FD",14,Gray),M(16)));
                bottom.Children.Add(slider);
                bottom.Children.Add(MarginOf(I("\uE80A",14,Gray),M(0,0,14)));
                var toggle=H(I(bagMerge?"\uE73D":"\uE739",15,bagMerge?Leaf:Gray),T("合并重复",13,Snow,false,M(6)));
                bottom.Children.Add(Flat(toggle,()=>{bagMerge=!bagMerge;Reload();},"显示时合并同名同状态的收藏品，原记录不变","Transparent",4));
            }
        }
        var shop=Named(Pill((Catalog.Sami||Catalog.Sui)&&run.MerchantGone?"行商记录 · 已离开":"行商记录",()=>OpenForm("shop"),false,true,30),"背包 · 行商记录");
        if(run.StoreNote.Length>0)shop.ToolTip=WrapText(run.StoreNote,13,Ink);
        var actions=H(Pill("藏品试算",()=>OpenRelic(game),false,true,30),shop,add);
        if(BagShortcut(game) is {} button)actions.Children.Insert(0,button);
        var bar=Pair(bottom,actions);bar.Margin=M(0,12);
        var root=Lacquer(Area(header,body,bar),game?18:15,true);
        host.Children.Add(root);
        if(!game&&bagPending.Length>0){string key=bagPending;bagPending="";OpenForm(key,bagIndex);}
        return host;
    }
    static string BagText(string desc)=>System.Text.RegularExpressions.Regex.Replace(
        desc,@"</?color(?:=#[0-9a-fA-F]{6,8})?>","");
    IEnumerable<(Goods item,int index)> SortedParts(IEnumerable<(Goods item,int index)> rows)=>
        bagByValue?rows.OrderByDescending(x=>x.item.value):rows.OrderBy(x=>BagType(x.item),StringComparer.Ordinal);
    static string BagType(Goods g)=>Info(g)?.desc.Split('·').FirstOrDefault()?.Trim()??"";
    static UIElement BagSlot(Goods g,int count,int cols,bool part,bool game,Action click){
        var info=Info(g);string desc=info is null?g.memo:BagText(info.desc);
        string key=ItemKey(g), rarity=info?.rarity??"";
        bool dense=cols>=7;
        int size=part?(game?68:54):dense?(cols==12?(game?56:46):(game?92:87)):(game?68:55);
        var image=Picture(key,g.name,size);image.ToolTip=null; image.IsHitTestVisible=false;
        image.VerticalAlignment=VerticalAlignment.Center;
        if(g.used)image.Opacity=.45;
        var metal=part?Alloy:rarity switch{"SR"=>"#F2C879","R"=>"#A9BEE5",_=>ExpeditionSkin.Now.Ghost};
        var badge=Medal(image,size,metal);
        string title=g.name+(count>1?"  ×"+count:"");
        string value=g.value?.ToString()??"—";
        UIElement view;
        if(dense){
            var tile=new Grid();
            image.HorizontalAlignment=HorizontalAlignment.Center;tile.Children.Add(badge);
            if(count>1||g.used){
                var edge=Boxed(T((g.used?"已用 ":"")+(count>1?"×"+count:""),11,Snow,true),"#D52B2F35",5);
                edge.Padding=M(5,2,5,2);edge.HorizontalAlignment=HorizontalAlignment.Right;edge.VerticalAlignment=VerticalAlignment.Bottom;tile.Children.Add(edge);
            }
            var text=Center(g.name,game?12:10.5,g.used?Gray:Leaf,true);
            text.HorizontalAlignment=HorizontalAlignment.Stretch;
            view=V(tile,Gap(3),text);
        }else{
            var name=T(title,game?15:14,g.used?Gray:Leaf,true);
            UIElement heading=name;
            if(part||g.used)heading=Pair(name,T(part?value:"已使用",part?15:11,part?"#FFC984":Gray,true,M(4)));
            var body=WrapText(desc,game?13:12,g.used?Gray:Snow,M(0,4));
            body.LineHeight=game?19:17;body.MaxHeight=body.LineHeight*2;body.TextTrimming=TextTrimming.CharacterEllipsis;
            var text=V(heading,body);text.VerticalAlignment=VerticalAlignment.Center;
            view=StyleKit.Left(MarginOf(badge,M(0,0,game?12:8)),text);
        }
        var btn=Flat(view,click,"",part?Fog:"#AE1C2930",dense?4:part?9:6);
        LeafRow(btn,false,metal);
        btn.Background=ExpeditionSkin.Gradient(InkAt(metal,g.used?"0A":"24"),InkAt(ExpeditionSkin.Now.Canvas,"E8"),15);
        btn.BorderBrush=ExpeditionSkin.Gradient(metal,InkAt(metal,"30"),9);
        btn.BorderThickness=M(1,0,0,2);
        if(btn is TraceButton cell)cell.BindRelief(badge);
        btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        btn.Margin=part?M(3,4,4,4):M(3,3,5,4);
        var full=V(T(title,14,Mint,true),T(g.type+"  "+rarity+(part?"   估价 "+value:"")+(g.used?"   已使用":""),12,Sub,false,M(0,4)),WrapText(desc,13,Ink,M(0,6)));
        full.MaxWidth=330;btn.ToolTip=Boxed(full,Paper,6,8);
        ToolTipService.SetInitialShowDelay(btn,280);ToolTipService.SetShowDuration(btn,30000);
        System.Windows.Automation.AutomationProperties.SetName(btn,title+" · "+desc);
        return btn;
    }
    static UIElement BagTitle(string title,Action cancel)=>MarginOf(Pair(T(title,17,Ink,true),Pill("关闭",cancel)),M(0,0,0,12));
    UIElement BagCatalog(Action cancel){
        var search=Input(itemQuery,"输入名称或效果");var price=Input("","可选，限零件");price.Width=78;price.MaxLength=6;
        var choices=new UniformGrid{Columns=2};var all=Scroll(choices);
        var types=H();var result=T("点 ＋ 确认获得，点「换」替换当前支援道具。",12,Sub);
        var seen=(reading?.Goods??Array.Empty<Item>()).Select(x=>x.name).ToHashSet();
        bool changed=false;
        void Finish(){if(changed)Nav(2);else cancel();}
        void Add(Item it,Action refresh){
            int? cost=null;
            if(run.Done){result.Text="本局已结束，不能添加物品。";return;}
            if(it.type=="零件"&&price.Text.Trim()!=""){
                if(!int.TryParse(price.Text,out int v)||v<0){result.Text="零件估价请填非负整数。";return;}
                cost=v;
            }
            var goods=new Goods(it.name,it.type,cost,id:it.id);
            if(RelicBridge.Tool(it)&&InBag(run,it)){result.Text="已在用 "+it.name+"，同类道具不叠加。";return;}
            Change(r=>{RelicBridge.Swap(r,it);r.Bag.Add(goods);r.Log("获得"+it.type+" · "+it.name+(cost==null?"":" 估价 "+cost));},false);
            result.Text="已添加 "+it.name+"  ·  目前持有 "+run.Bag.Count(g=>g.name==it.name&&!g.used)+" 件";
            if(it.type=="零件")price.Text="";
            if(RelicBridge.Tool(it))refresh();
            changed=true;bagTab=it.type==Catalog.Secondary?1:0;bagRarity="";
        }
        int limit=32;
        void Fill(){
            choices.Children.Clear();string q=search.Text.Trim();itemQuery=search.Text;
            var list=Catalog.Items.Where(it=>(itemType==""||it.type==itemType)&&(it.name.Contains(q)||it.desc.Contains(q)))
                .OrderByDescending(it=>seen.Contains(it.name)).ToList();
            var currentSupport=RelicBridge.Current(run);
            foreach(var it in list.Take(limit)){
                string caption=(seen.Contains(it.name)?"画面候选  ":"")+it.type+" "+it.rarity;
                bool support=RelicBridge.Tool(it);
                bool equipped=support&&InBag(run,it);
                bool swap=support&&!equipped&&currentSupport.Length!=0;
                if(support)caption=equipped?"已在用":!swap?"支援道具 · 限一件":
                    currentSupport.Length==1?"换下"+currentSupport[0]:"换下现有 "+currentSupport.Length+" 件";
                var heading=Pair(T(it.name,14,Ink,true),T(caption,11,seen.Contains(it.name)?Amber:Sub));
                var txt=WrapText(BagText(it.desc),12,Sub,M(0,4));txt.LineHeight=18;txt.MaxHeight=36;
                var pic=MarginOf(Picture(it.id,it.name,48),M(0,0,10));
                var plus=Pill(equipped?"✓":swap?"换":"＋",()=>Add(it,Fill),!equipped,false,30,9);
                plus.IsEnabled=!equipped&&!run.Done;
                string hint=run.Done?"本局已结束":equipped?"正在使用 "+it.name+"，同类道具不叠加":
                    swap?"换用 "+it.name+"，换下"+string.Join("、",currentSupport):"添加 "+it.name;
                plus.ToolTip=hint;plus.Margin=M(8);
                ToolTipService.SetShowOnDisabled(plus,true);
                System.Windows.Automation.AutomationProperties.SetName(plus,hint);
                var side=it.type=="收藏品"?H(Pill("预览",()=>OpenRelic(false,RelicBridge.Match(it.id,it.name)),false,true,30,6),plus):(UIElement)plus;
                var summary=V(heading,txt);
                AddResourceRelic(summary,it.id);
                var row=Boxed(Pair(StyleKit.Left(pic,summary),side),Paper,8,9,new Thickness(3),Line);
                var extraResource=ResourceLine("relic",it.id);
                var tip=WrapText(extraResource==""?BagText(it.desc):BagText(it.desc)+"\n"+extraResource,13,Ink);tip.MaxWidth=340;row.ToolTip=tip;
                choices.Children.Add(row);
            }
            if(list.Count>limit)choices.Children.Add(Pill("更多 · 共 "+list.Count+" 项",()=>{limit+=32;Fill();}));
            if(list.Count==0)choices.Children.Add(T("没有匹配的物品。",13,Sub));
        }
        void Filters(){
            types.Children.Clear();
            foreach(var key in Catalog.Sami?new[]{"","收藏品","密文板"}:new[]{"","收藏品","零件","实托邦"})
                types.Children.Add(Pill(key==""?"全部":key,()=>{itemType=key;limit=32;Filters();Fill();all.ScrollToTop();},key==itemType));
        }
        search.TextChanged+=(_,_)=>{limit=32;Fill();all.ScrollToTop();};
        Filters();Fill();
        var top=V(BagTitle("物品图鉴",Finish),StyleKit.Left(types,StyleKit.Left(T("  搜索   ",13,Sub),search)),Gap());
        var foot=MarginOf(Pair(result,Catalog.Sami?Key("完成",Finish):H(T("零件估价   ",12,Sub),price,MarginOf(Key("完成",Finish),M(8)))),M(0,8));
        return Area(top,all,foot);
    }
    UIElement BagEdit(int index,Action cancel){
        if(index<0||index>=run.Bag.Count)return BagTitle("物品已变化，请重新选择。",cancel);
        var item=run.Bag[index];
        bool part=item.type=="零件";
        var price=Input(item.value?.ToString()??"","可留空");price.Width=110;price.MaxLength=6;
        var actions=H();
        if(part){
            actions.Children.Add(T("单件估价   ",13,Sub));actions.Children.Add(price);
            actions.Children.Add(MarginOf(Key("保存",()=>{
                int? cost=null;
                if(price.Text.Trim().Length>0){
                    if(!int.TryParse(price.Text,out int n)||n<0){Say("估价请填写非负整数。");return;}
                    cost=n;
                }
                if(LunchCoach.Black&&(index>=run.Bag.Count||!ReferenceEquals(run.Bag[index],item))){Say("零件已变化，请重新选择。");return;}
                CommitEdit(r=>{r.Bag[index]=item with {value=cost};r.Log("更新估价 · "+item.name+" "+(cost?.ToString()??"未估价"));},appraised:index);
            }),M(8)));
        }else{
            string label=item.used?"恢复可用":"标记已使用";
            var recover=item.used&&RelicBridge.IsSupport(item with{used=false})?Info(item):null;
            if(recover!=null&&RelicBridge.Current(run).FirstOrDefault() is {} old)label="恢复并换下"+old;
            actions.Children.Add(Key(label,()=>Change(r=>{
                if(recover!=null)RelicBridge.Swap(r,recover);
                r.Bag[index]=item with {used=!item.used};r.Log(label+" · "+item.name);
            })));
        }
        if(RelicBridge.Candidate(item)&&RelicBridge.Match(item.id,item.name) is {} effect)actions.Children.Add(Pill("谁能用",()=>OpenRelic(false,effect),false,true));
        var remove=B("移除这一件",()=>{
            if(LunchCoach.Black&&(index>=run.Bag.Count||!ReferenceEquals(run.Bag[index],item))){Say("物品已变化，请重新选择。");return;}
            Change(r=>{r.Bag.RemoveAt(index);r.Log("移除 · "+item.name);});
        },Lift,Red);
        var title=BagTitle(item.name+"   ·   "+item.type,cancel);
        var art=MarginOf(Picture(ItemKey(item),item.name,95),M(0,0,20));
        var text=V(WrapText(Info(item) is {} catalogItem?BagText(catalogItem.desc):item.memo,15,Ink),Gap(10),WrapText("同名持有 "+run.Bag.Count(x=>x.name==item.name&&!x.used)+" 件。"+(RelicBridge.IsSupport(item with{used=false})?"同一时间只保留一种支援道具。":"操作只影响当前这一件。"),13));
        AddResourceRelic(text,Info(item)?.id??item.id);
        return Area(title,Scroll(StyleKit.Left(art,text)),Pair(actions,remove));
    }
    UIElement BagFields(Action cancel){
        var entries=new Dictionary<string,TextBox>();
        bool confirmSignal=run.Map is not {} screen||SignalMeter.Budget(run,screen,null,false).HasValue;
        var initialMap=run.Map;
        var fields=new UniformGrid{Columns=4};
        foreach(string field in Catalog.Sami?bagResources.Append("指挥等级").Append("护盾"):bagResources.Append("零件容量")){
            var input=Input(field=="源石锭"?run.GoldOverride?.ToString()??"":run.HudStats.GetValueOrDefault(field,""),field);
            input.MaxLength=9;entries[field]=input;
            if(LunchCoach.Black&&field=="零件容量")input.ToolTip="填总容量，或填画面上的当前件数/总容量。数量对不上时先核对零件箱。";
            if(field=="抗干扰指数"){
                input.Tag=field;
                input.ToolTip="常规上限为 6，有琥珀伤痕时按实际读数填写。核对当前地图后重新输入，单改其他字段不会确认旧读数。";
                input.TextChanged+=(_,_)=>confirmSignal=true;
            }
            fields.Children.Add(MarginOf(V(T(field,13,Sub,true),Gap(5),input),M(0,0,10,8)));
        }
        int team=Math.Clamp(run.SamiTeam,0,2),third=Math.Clamp(run.ThirdBonus,0,2);
        if(Catalog.Sami){
            UIElement Option(string title,string[] options,int selected,Action<int> update,string tip){
                var slot=V(T(title,13,Sub,true),Gap(5));
                void Draw(int index){
                    var button=Pick(options[index],options,i=>{update(i);Draw(i);},139);
                    button.Tag=title;button.ToolTip=tip;
                    if(slot.Children.Count>2)slot.Children.RemoveAt(2);
                    slot.Children.Add(button);
                }
                Draw(selected);
                return MarginOf(slot,M(0,0,10,8));
            }
            fields.Children.Add(Option("进层分队",SamiEnvironment.Teams,team,i=>team=i,
                "只区分进层抗干扰效果。科学主义首层重设为 0。其他分队的券面价格在抓位榜设置。"));
            fields.Children.Add(Option("三层抗干扰",SamiEnvironment.Third,third,i=>third=i,
                "核对文化比较中的进第三层强化。进层后以游戏读数为准。"));
        }
        var hint=WrapText(LunchCoach.Black?"手填优先，留空恢复读图。零件容量可填总数或当前/总数，例 7/9。生命和希望也支持当前/上限。":"手填优先，留空恢复读图。待核值不参与计算。生命值和希望可填写当前值/上限。",12);
        void Save(){
            foreach(var (name,box) in entries){
                var val=box.Text.Trim();if(val=="")continue;
                if(name=="抗干扰指数"&&(!int.TryParse(val,out int index)||index is <0 or >99)){hint.Text="请填 0 到 99 的整数。常规上限为 6，有琥珀伤痕时可超过。";box.Focus();return;}
                if(name=="指挥等级"&&(!int.TryParse(val,out int level)||level<1||level>CommandForecast.Limit(true))){
                    hint.Text="指挥等级应为 1 到 "+CommandForecast.Limit(true)+"。";box.Focus();return;
                }
                if(name=="零件容量"&&LunchCoach.Black){
                    if(!ForestExchange.ParseBox(val,out _,out _)){
                        hint.Text="请填总容量（如 9）或当前件数/总容量（如 7/9）。";box.Focus();return;
                    }
                    continue;
                }
                var nums=val.Split('/');
                if(nums.Length>(name is "目标生命值" or "希望"?2:1)||nums.Any(y=>!int.TryParse(y,out var n)||n<0||n>9999)){
                    hint.Text="请核对"+name+"，数值应在 0 至 9999 之间。";box.Focus();return;
                }
            }
            bool current=confirmSignal&&ReferenceEquals(initialMap,run.Map);
            Change(r=>{
                foreach(var (name,box) in entries){
                    var text=box.Text.Trim();
                    if(name=="源石锭")r.GoldOverride=text==""?null:int.Parse(text);
                    else if(text=="")r.HudStats.Remove(name);
                    else r.HudStats[name]=text;
                }
                if(Catalog.Sami){r.SamiTeam=team;r.ThirdBonus=third;}
                r.Log("校正资源 · "+string.Join("  ",entries.Where(x=>x.Value.Text.Trim()!=""&&(x.Key!="抗干扰指数"||current)).Select(x=>x.Key+" "+x.Value.Text.Trim()))+
                    (Catalog.Sami&&team!=0?"  "+SamiEnvironment.Teams[team]:"")+
                    (Catalog.Sami&&third!=0?"  三层强化 "+SamiEnvironment.Third[third]:""));
            });
        }
        return Area(BagTitle("本局资源",cancel),fields,Pair(hint,Key("保存",Save)));
    }
    UIElement BagText(string form,Action cancel){
        bool shop=form=="shop",team=form=="team";
        string title=shop?"行商记录":team?"编队":"所有干员";
        var editor=Input(shop?run.StoreNote:string.Join("、",team?run.Team:run.Roster),title,true);
        var hint=WrapText(shop?"记录楼层、剩余商品和刷新次数。":"以顿号、空格或换行分隔。编队与已招募名单分别保存。",13);
        var gone=new CheckBox{Uid="行商 · 坎诺特离开",Content="本局已洗劫商店，坎诺特已离开",IsChecked=run.MerchantGone,
            Foreground=C(Ink),FontSize=14,Margin=M(0,4,0,7),VerticalContentAlignment=VerticalAlignment.Center};
        UIElement body=shop&&(Catalog.Sami||Catalog.Sui)?Area(V(gone,
            WrapText(Catalog.Sui?"确认他已离开后勾选。本店按画面核价，之后诡意行商只作通路。易与、故肆照常。":"商店战斗胜利后勾选。本店剩余商品免费，招募照看券内希望。后续行商只作通路，新一局自动重置。",12,Sub,M(0,0,0,8))),editor):editor;
        return Area(BagTitle(title,cancel),body,MarginOf(Pair(hint,Named(Key("保存",()=>{
            var names=editor.Text.Split(new[]{'、',',','，',' ','\n','\r','\t'},StringSplitOptions.RemoveEmptyEntries).Distinct().ToList();
            Change(r=>{
                if(shop){
                    r.StoreNote=editor.Text;
                    if(Catalog.Sami||Catalog.Sui)r.MerchantGone=gone.IsChecked==true;
                }
                else if(team)r.Team=names;
                else r.Roster=names;
                if(Catalog.Sami&&!shop)BossGuide.TrimState(r);
                r.Log(title+" · "+(shop?((Catalog.Sami||Catalog.Sui)&&r.MerchantGone?"行商已离开  ":"")+editor.Text:string.Join("、",names)));
            });
        }),shop?"行商 · 保存":title+" · 保存")),M(0,10)));
    }
}
