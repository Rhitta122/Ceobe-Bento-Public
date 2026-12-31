using Bento.Strategy;
using System.Globalization;
namespace Tide;
public sealed partial class Shell {
    void CheckCounter(Action<bool,string> ok,Action<string,int,int> shot,Action<string> click){
        if(!testing||!example)throw new InvalidOperationException("隔离验收");
        db.NewRun();ResetSami();ResetStory();ResetGarden();undo.Clear();Nav(2);
        var full=Catalog.Items.Where(i=>i.type=="收藏品").Select(i=>(item:i,read:HeldReader.Resolve(i.name))).ToArray();
        ok(full.Length>100&&full.All(z=>z.read==null||z.read.id==z.item.id),"完整名不串号 "+full.Count(z=>z.read!=null)+"/"+full.Length+"，无法唯一确认的系列留空");
        if(LunchCoach.Black){
            ok(StallReader.SoldIdentity("伤的红",new[]{"悲伤的红","悲伤的红"})?.id=="rogue_6_relic_cargo_2"&&
               StallReader.SoldIdentity("幸运讲干",new[]{"幸运饼干","幸运饼干"})?.name=="幸运饼干",
               "黑流 · 售罄标题需两种局部读法一致");
            ok(StallReader.SoldIdentity("伤的红",new[]{"悲伤的红"})==null&&
               StallReader.SoldIdentity("的红",new[]{"悲伤的红","悲伤的红"})==null&&
               StallReader.SoldIdentity("伤的红",new[]{"悲伤的红","悲伤的红","失落之钥"})==null&&
               StallReader.SoldIdentity("死亡的红",new[]{"悲伤的红","悲伤的红"})==null&&
               StallReader.SoldIdentity("失落之钥",new[]{"失落之钥","失落之钥"})==null,
               "黑流 · 单读、短词、冲突和不明标题都不猜");
        }else ok(StallReader.SoldIdentity("伤的红",new[]{"悲伤的红","悲伤的红"})==null,
                 "非黑流不借同名残字");
        var names=new[]{"金酒之杯","铁卫-整固","玻璃小鸟"};
        var expected=names.Select(s=>HeldReader.Resolve(s)!).ToArray();
        ok(expected.All(t=>t!=null&&RelicBridge.Match(t.id,t.name)?.Theme==LunchCoach.Theme),"当前主题条目");
        BitmapSource Sheet(bool shop,int wide,bool negative=false){
            var canvas=new DrawingVisual();
            using(var ctx=canvas.RenderOpen()){
                ctx.PushTransform(new ScaleTransform(wide/1280d,wide/1280d));
                ctx.DrawRectangle(Brushes.Black,null,new Rect(0,0,1280,720));
                void Text(string s,int x,int y,int size,Brush ink){
                    ctx.DrawText(new FormattedText(s,CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
                        new Typeface("Microsoft YaHei UI"),size,ink,1),new Point(x,y));
                }
                if(shop){
                    Text("古怪商人 坎诺特",55,428,21,Brushes.White);Text("离开",1150,522,34,Brushes.White);
                    Text("前瞻性投资系统",431,177,20,Brushes.White);Text("217",477,286,52,Brushes.White);
                    int wx=Catalog.Sui?995:1070;
                    ctx.DrawRectangle(Brushes.Turquoise,null,new Rect(wx+14,17,32,24));
                    Text("24",wx+146,14,24,Brushes.White);
                    if(Catalog.Sui)Text("7",1233,14,24,Brushes.White);
                    for(int k=0;k<3;k++){
                        int x=619+207*k;
                        Text(names[k],x+12,177,20,Brushes.White);
                        Text("价格",x+145,308,14,Brushes.White);
                        ctx.DrawRectangle(Brushes.Turquoise,null,new Rect(x+113,335,25,26));
                        Text(new[]{"8","14","10"}[k],x+144,326,30,Brushes.White);
                    }
                    if(negative)Text("确认出售",1040,580,24,Brushes.White);
                }else{
                    Text(negative?"请选择一件收藏品":Catalog.Sami?"已持有的战术道具":"已持有的收藏品",183,22,19,Brushes.White);
                    for(int k=0;k<3;k++){
                        Text(names[k],222+351*k,90,18,Brushes.Turquoise);
                        Text("未选择的其他说明",222+351*k,119,17,Brushes.White);
                    }
                }
                ctx.Pop();
            }
            var pic=new RenderTargetBitmap(wide,wide*9/16,96,96,PixelFormats.Pbgra32);pic.Render(canvas);pic.Freeze();return pic;
        }
        Reading ScanOne(BitmapSource source)=>Task.Run(()=>SamiScale.ReadAsync(source,0,false)).GetAwaiter().GetResult();
        Reading? bag=null,marketRead=null;
        foreach(int width in new[]{1280,1920,3840}){
            bag=ScanOne(Sheet(false,width));marketRead=ScanOne(Sheet(true,width));
            string items=string.Join("/",bag.Held?.Items.Select(i=>i.name)??Array.Empty<string>());
            string list=string.Join("/",marketRead.Shop?.Rows.Select(i=>i.Item.name+"-"+i.Price)??Array.Empty<string>());
            ok(bag.Shop==null&&bag.Held?.Items.Length==3&&expected.All(i=>bag.Held.Items.Contains(i)),width+" 持有页 "+items+" "+bag.Message);
            ok(marketRead.Shop is {} s&&s.Money==24&&s.Rows.Length==3&&s.Rows.Select(x=>x.Price).SequenceEqual(new int?[]{8,14,10})&&s.Rows.Select(x=>x.Item.name).SequenceEqual(names)&&marketRead.Held==null,width+" 商店余额与逐格价格 "+marketRead.Shop?.Money+" "+list);
        }
        var reward=ScanOne(Sheet(false,1280,true));var sale=ScanOne(Sheet(true,1280,true));
        ok(reward.Held==null&&reward.Shop==null&&sale.Shop==null&&sale.Held==null,"奖励页和出售页都不触发");
        {
            var face=new DrawingVisual();
            var anchors=new List<Box>();
            using(var c=face.RenderOpen()){
                c.DrawRectangle(Brushes.Black,null,new Rect(0,0,1280,720));
                for(int n=0;n<9;n++){
                    int x=220+349*(n%3),y=140+110*(n/3);
                    c.DrawRectangle(Brushes.Turquoise,null,new Rect(x,y,102,17));
                    anchors.Add(new Box(names[n%3],x,y,102,17));
                    anchors.Add(new Box("效果文本",x,y+24,102,17));
                }
            }
            var grid=new RenderTargetBitmap(1280,720,96,96,PixelFormats.Pbgra32);grid.Render(face);grid.Freeze();
            var foot=new Box("编队",1100,675,49,22);
            var tiles=anchors.Append(foot).ToArray();
            bool scroll=Catalog.Sui||Catalog.Topic=="blackflow";
            ok(BagGrid.Scrolled(grid,tiles).Length==(scroll?9:0),"滚动三列必须匹配主题和页脚");
            ok(BagGrid.Scrolled(grid,anchors.ToArray()).Length==0&&
                BagGrid.Scrolled(grid,tiles.Take(9).Append(foot).ToArray()).Length==0,"页脚或有效字块不足时放弃");
            foreach(string title in new[]{"请选择一件","确认出售","确认购买","投资系统"})
                ok(BagGrid.Scrolled(grid,tiles.Append(new Box(title,11,8,90,22)).ToArray()).Length==0,"非持有页 "+title);
        }
        {
            var guarded=Catalog.Items.Where(i=>i.type=="收藏品"&&
                (i.desc.StartsWith("仅一次，在非区域最终战斗")||i.desc.StartsWith("下一个招募或进阶")||i.name=="追忆")).ToArray();
            ok(guarded.Length==(Catalog.Topic=="blackflow"?8:1)&&guarded.All(i=>UseNeedsCheck(run,i))&&
                Catalog.Items.Where(i=>i.type=="收藏品"&&UseNeedsCheck(run,i)).ToHashSet().SetEquals(guarded),"一次效果须核实未用");
            var sample=bag! with{Held=new HeldSheet(guarded.Append(expected[0]).ToArray(),0),Goods=guarded.Append(expected[0]).ToArray()};
            Apply(sample,false,false);Nav(2);click("核对本页藏品");shot("single-use",960,580);
            ok(deskHeld?.Skip.SetEquals(guarded.Select(i=>i.id))==true,"标题完整也不默认推定未触发");
            click("取消全选");click("全选新增");
            ok(deskHeld?.Skip.SetEquals(guarded.Select(i=>i.id))==true,"批量选择不会误启用一次效果");
            click("确认补入");ok(run.Bag.Count==1&&InBag(run,expected[0])&&guarded.All(i=>!InBag(run,i)),"只保存普通藏品");
            Undo();Apply(sample,false,false);Demo();click("核对已持有藏品");
            var target=Catalog.Topic=="blackflow"?guarded.Single(i=>i.name=="发泡胶"):guarded[0];
            click("核对 "+target.name);click("全选新增");click("确认补入");
            ok(run.Bag.Count==2&&InBag(run,target)&&InBag(run,expected[0]),"浮栏单独核实未用后可加入");
            Demo();Undo();ok(run.Bag.Count==0,"有单次藏品也可一起撤销");
            var scratch=new Run();
            scratch.Bag.Add(new Goods(expected[1].name,expected[1].type,id:expected[1].id) with{used=true});
            ok(UseNeedsCheck(scratch,expected[1])&&!UseNeedsCheck(run,expected[1]),"历史消耗需单点，本局隔离");
            ClearHeld();Nav(2);
        }

        string start=JsonSerializer.Serialize(run);
        Apply(bag!,false,false);Apply(bag!,false,false);Nav(2);shot("badge",1366,768);
        ok(PendingHeld!=null&&run.Bag.Count==0&&start==JsonSerializer.Serialize(run),"读取持有页不写档");
        click("核对本页藏品");shot("held",1366,768);
        click("核对 "+names[0]);click("确认补入");ok(run.Bag.Count==2&&InBag(run,expected[1]),"仅补入勾选项");
        Undo();ok(run.Bag.Count==0,"整组撤销");
        Apply(bag!,false,false);Demo();shot("dock",1600,900);click("核对已持有藏品");click("确认补入");
        ok(run.Bag.Count==3&&RelicBridge.View(run).Held.Length==3,"浮栏确认可供策略读取");
        Demo();Apply(bag!,true,true);shot("already",960,580);
        ok(run.Bag.Count==3&&deskHeld!=null&&MissingHeld(deskHeld)==0,"截图导入不重复");
        using(var other=new Journal(db.Root))ok(other.Current.Bag.Count==3,"隔离存档读回");
        db.NewRun();ClearHeld();ResetSami();ResetStory();ResetGarden();Nav(2);
        run.GoldOverride=52;run.HudStats["目标生命值"]="6/8";LunchCoach.Edit(run).ReserveGold=6;
        run.Roster.Add("黍");run.Team.Add("黍");run.Elite["黍"]=2;
        var panel=marketRead!.Shop!;
        var noLabel=panel with{Rows=new[]{panel.Rows[0] with{Price=null}}};
        ok(QuoteShop(noLabel).Top==null,"未读价不当作免费");
        var selective=panel with{Rows=new[]{panel.Rows[0] with{Sold=true}}};
        ok(QuoteShop(selective).Lines.Length==0,"全部售罄不占用购买候选");
        var partialStock=panel with{Rows=new[]{selective.Rows[0],panel.Rows[1] with{Price=null,Sold=false}}};
        ok(QuoteShop(selective).Lines.Length==0&&QuoteShop(partialStock).Top==null,
            "已读售罄项不占用购买候选");
        string? Notice(Stall shelf)=>ShelfReadNotice(shelf,QuoteShop(shelf).Lines.Length);
        var noRows=panel with{Rows=Array.Empty<Slot>()};
        var sameName=panel with{Rows=new[]{selective.Rows[0],noLabel.Rows[0]}};
        ok(Notice(selective)=="已读藏品均售罄，请核对其余格","局部售罄不代表整架售罄");
        ok(Notice(noRows)=="未读到可比较的藏品，请核对货架"&&ShelfReadNotice(noLabel,0)==Notice(noRows),
            "无商品或有未售项但没有报价行时，不断言售罄");
        ok(Notice(noLabel)==null&&Notice(sameName)==null&&Notice(panel)==null,"未知价、同名仅一格售罄或正常报价保留原提示");
        if(LunchCoach.Black){
            // A flank may contain a missing units or tens glyph even when page OCR is blank.
            var rect=new Int32Rect(531,380,74,40);
            bool Clipped(int x,int other,int tall){
                var pixels=new byte[1280*720*4];
                void White(int left,int high){
                    for(int i=0;i<7;i++)for(int j=0;j<high;j++){
                        int at=((386+j)*1280+left+i)*4;
                        pixels[at]=pixels[at+1]=pixels[at+2]=pixels[at+3]=240;
                    }
                }
                White(x,27);White(other,tall);
                return StallReader.Overhang(BitmapSource.Create(1280,720,96,96,PixelFormats.Bgra32,null,pixels,5120),rect);
            }
            ok(Clipped(596,608,27)&&Clipped(533,522,27)&&
               !Clipped(595,608,4)&&!Clipped(579,608,27),"黑流 · 标价两侧整位截断时拒读，远处图案与短线不触发");
        }
        if(Catalog.Topic=="blackflow"){
            bool Ink(string s,int n,bool prefix=false)=>StallReader.CheckInkWord(s,n,prefix);
            ok(Ink("16",16)&&Ink("８，",8)&&Ink("厦12",12,true)&&!Ink("．16",16)&&
                !Ink("116",16,true)&&!Ink("12",1)&&!Ink("-12",12)&&!Ink("8.3",8)&&!Ink("12售",12)&&
                !Ink("售罄",1)&&!Ink("负16",16,true)&&!Ink("一16",16,true)&&!Ink("016",16)&&!Ink("16",16,true),"黑流 · 价签不能截数、吞前导零、正负号或售罄字符");
            {
                var quoteRun=new Run{Floor=5,Difficulty=16,GoldOverride=24};
                var cup=RelicBridge.View(quoteRun).Item("金酒之杯")!;
                quoteRun.Bag.Add(new(cup.Name,"收藏品"){id=cup.Id});
                var view=RelicBridge.View(quoteRun);
                var boardItem=view.Item("鸭力板")!;
                string Quote(int? sticker,int? funds=24,int hold=10,bool confirmed=true){
                    var shelf=new RelicShelf(view.Catalog,view.All,view.Cache,view.Roster,
                        view.Scene with{Coins=funds},hold,stock:new[]{new StoredItem{Id=cup.Id}});
                    return MarketMargin.Card(shelf,new TeamRelics.Offer(new Owned(boardItem),sticker,confirmed),null);
                }
                ok(Quote(4)=="金酒攻速  原 +28 → 付款后 +28 → 到账后 +35。","黑流 · 付款不降档，到账仍可能升档");
                ok(Quote(12,21,9)=="金酒攻速  原 +28 → 付款后 +7 → 到账后 +21。"&&
                    Quote(12,21)=="保留 10 锭后还差 1 锭。","黑流 · 不预支鸭力板返锭支付或填预留");
                ok(Quote(null)==""&&Quote(4,null)==""&&Quote(0)==""&&Quote(4,confirmed:false)==""&&
                    Quote(1,999)==""&&quoteRun.GoldOverride==24&&quoteRun.Bag.Count==1,"黑流 · 未核、零价及越界不报到账，不改余额和持有");
            }
            bool Faint(string p,string a,string b,string c,string require,string prev="")=>
                (StallReader.FaintStamp(p,new[]{prev,"",""},new[]{a,b,c})?.name??"")==require;
            const string key="失落之钥",other="幸运饼干",red="悲伤的红",coffee="特级馥郁咖啡豆";
            ok(!StallReader.NeedsFaintViews("热水壶")&&!StallReader.NeedsFaintViews("药枚")&&
               StallReader.NeedsFaintViews(key)&&StallReader.NeedsFaintViews("落之钥")&&StallReader.NeedsFaintViews(""),
               "黑流 · 已读全的短标题保留原图，长名和残名才扩图复核");
            ok(Faint("落之钥",key,key,"",key)&&Faint("城墻之子","城墻之子","城墻之子","","城墙之子")&&Faint("",other,other,other,other)&&
                Faint("特级郁啡豆",coffee,coffee,coffee,coffee)&&Faint("\u2019悲伤的红",red,red,"",red),
                "黑流 · 暗色售罄只认同卡的完整复读");
            ok(Faint("落之钥",key,"","","")&&Faint("",key,key,"","")&&Faint("特级郁啡豆",coffee,coffee,"","")&&
                Faint("死亡的红",red,red,red,"")&&Faint("价格",key,key,key,"")&&Faint("重装招募券",key,key,key,"")&&
                Faint(other,key,key,key,"")&&Faint("",key,key,key,"",red)&&Faint("落之钥",key,key,red,""),
                "黑流 · 暗色售罄缺证、异名或弹窗文字不采信");
            ok(StallReader.FaintStamp("落之钥",new[]{key,key,key},new[]{other,other,other})==null&&
               StallReader.FaintStamp(key,new[]{key,key,"城墻之子"},new[]{key,key,key})==null&&
               StallReader.FaintStamp(key,new[]{key,key,key},new[]{"投资系统",key,key})==null&&
               StallReader.FaintStamp(key,new[]{key,key,key},new[]{"投資",key,key})==null&&
               StallReader.FaintStamp(key,new[]{key,key,key},new[]{"價格",key,key})==null&&
               StallReader.FaintStamp(key,new[]{key,key,key},new[]{"确认出售",key,key})==null&&
               StallReader.FaintStamp(key,new[]{key,key,key},new[]{"确认刷新",key,key})==null&&
               StallReader.FaintStamp(key,new[]{key,key,key},new[]{"",key,""})?.name==key,
               "黑流 · 普通复读与窄栏复读的不同物品、投资框都拦截");
            bool Masked(string text,double dx,double dy)=>StallReader.StampHasPrice(new[]{new Box(text,700+dx,330+dy,24,14)},700,330);
            ok(Masked("價格",52,34)&&Masked("价格",52,34)&&Masked("价格",60,41)&&Masked("１２",60,65)&&
               !Masked("12",-135,65)&&!Masked("12",60,270)&&!Masked("售罄",60,65),
               "黑流 · 无原标题时同格价格否决，邻列邻行不误拦");
            bool Sold(string a,string b,string c)=>StallReader.ConfirmOut(a,b,c)!=null;
            ok(Sold("悲伤的红","悲伤的红","悲伤的红")&&Sold("伤的红","悲伤的红","悲伤的红")&&
                !Sold("伤的红","","悲伤的红")&&!Sold("白模狗","白模狗","白模狗")&&
                !Sold("重装招募券","重装招募券","重装招募券")&&!Sold("悲伤的红","悲伤的红","彩虹瓮"),
                "黑流 · 售罄取同卡全名，残字须两次补全，零件、招募券与冲突拒绝");
            bool ShowTabs(bool buy,bool sale){
                var px=new byte[1280*720*4];
                void Tab(int x){
                    for(int i=x;i<x+90;i++)for(int j=109;j<140;j++){
                        int k=(1280*j+i)*4;
                        px[k]=72;px[k+1]=115;px[k+2]=41;px[k+3]=255;
                    }
                }
                if(sale)Tab(972);if(buy)Tab(1078);
                return StallReader.BuyTabActive(BitmapSource.Create(1280,720,96,96,PixelFormats.Bgra32,null,px,5120));
            }
            ok(ShowTabs(true,false)&&!ShowTabs(false,true)&&!ShowTabs(true,true)&&!ShowTabs(false,false),
                "黑流 · 只允许清晰的购买页签辅助离开按钮，出售、并亮和未亮拒绝");
        }
        string before=JsonSerializer.Serialize(run);
        if(LunchCoach.Black){
            {
                var canvas=new DrawingVisual();
                using(var ctx=canvas.RenderOpen()){
                    ctx.DrawRectangle(Brushes.Black,null,new Rect(0,0,1280,720));
                    ctx.DrawRectangle(new SolidColorBrush(Color.FromRgb(0,154,171)),null,new Rect(955,111,133,43));
                }
                var screen=new RenderTargetBitmap(1280,720,96,96,PixelFormats.Pbgra32);
                screen.Render(canvas);screen.Freeze();
                {
                    var tooltip=new Box("出售时刷新商品（消耗刷新次数）",664,286,239,17);
                    var ask=new Box("是否以",644,416,49,16);
                    var partOffer=new Box("54的价格出售无缘果？",722,416,166,17);
                    var cancelSale=new Box("算了",611,460,32,16);
                    var doSell=new Box("确认出售",886,460,65,16);
                    MechanicMode? Covered(params Box[] words)=>MechanicReader.CoveredAction(words,1280,720);
                    ok(Covered(tooltip,ask,partOffer,doSell)==MechanicMode.ConfirmSell&&
                       Covered(tooltip,ask,partOffer,cancelSale,doSell with{text="认出售"})==MechanicMode.ConfirmSell,
                       "黑流 · 物品说明提到刷新商品，拆框问价和被遮半边的出售确认不当刷新");
                    ok(Covered(tooltip,ask,partOffer)==null&&Covered(tooltip,ask with{y=378},partOffer,doSell)==null&&
                       Covered(tooltip,ask,partOffer,doSell with{y=375})==null&&
                       Covered(tooltip,ask,partOffer with{text="54的价格出售这件物品？"},doSell)==null,
                       "黑流 · 缺键、错位、物品身份不明时不能单凭描述切换商店模式");
                    ok(new[]{"确认购买","已持有藏品","本商店还可以刷新1次","是否消耗","选择移动方式","丢弃"}.All(k=>
                       Covered(tooltip,ask,partOffer,cancelSale,doSell with{text=k})==null),
                       "黑流 · 其他操作与出售冲突不作识别");
                    var startGrow=new Box("开始培育",747,205,59,16);
                    var growInfo=new Box("均有可能长成一个随机零件或襁褓生灵",685,236,263,17);
                    var mostGrow=new Box("最多",881,406,34,19);
                    var doGrow=new Box("确认培育",887,494,65,16);
                    ok(Covered(startGrow,growInfo,mostGrow,doGrow)==MechanicMode.Grow&&
                       Covered(startGrow,growInfo,mostGrow)==null&&Covered(startGrow,mostGrow,doGrow)==null&&
                       Covered(startGrow,growInfo,mostGrow,doGrow with{x=104})==null&&
                       Covered(startGrow,growInfo,mostGrow,doGrow with{text="开始培育"})==null,
                       "黑流 · 培育淡入四处同帧证据才遮住背景商品，不将开始按钮视为持有");
                    var foot=new Box("出售标准引擎后将切换为徒步跋涉模式",465,293,350,20);
                    var footAsk=new Box("确定要出售吗？",568,331,134,20);
                    var footKey=new Box("．确定",912,445,84,35);
                    ok(Covered(foot,footAsk,footKey)==MechanicMode.ConfirmEquipped&&
                       Covered(foot with{text="出售气垫底座后将切换为徒步跋涉模式"},footAsk,footKey)==MechanicMode.ConfirmEquipped,
                       "黑流 · 卖出当前装备前提醒切回徒步，不据此核销库存");
                    ok(Covered(foot,footAsk)==null&&Covered(foot,footAsk,footKey with{x=140})==null&&
                       Covered(foot with{text="出售白模狗后将切换为徒步跋涉模式"},footAsk,footKey)==null&&
                       Covered(foot,footAsk,footKey,doSell with{text="确认购买"})==null,
                       "黑流 · 缺键、误位、概念体或买卖冲突不报徒步确认");
                    Box[] hiddenGrid={
                       new("价格",210,141,25,12),new("价格",377,141,25,12),
                       new("价格",544,141,25,12),new("价格",710,141,25,12),
                       new("报废轮子",95,392,64,16),new("鸣笛",262,392,34,16),
                       new("气垫底座",429,392,64,16),new("白模鸟",595,392,48,16),
                       new("装载后能够移动至周围12格内的",991,115,200,16),
                       new("前重置",780,608,60,20),new("取消",922,610,32,16),new("1",1055,608,20,18)};
                    bool Partial(Box[] a)=>MechanicReader.CoveredBatch(a,1280,720);
                    ok(Partial(hiddenGrid)&&Partial(hiddenGrid.Append(new Box("确、",1104,610,28,16)).ToArray()),
                       "黑流 · 选件清单末键被指针遮挡只暂缓，不能将背景物品送入背包");
                    ok(Enumerable.Range(0,hiddenGrid.Length).All(i=>!Partial(hiddenGrid.Where((_,j)=>i!=j).ToArray()))&&
                       !Partial(hiddenGrid.Append(doSell with{text="确认购买"}).ToArray())&&
                       !Partial(hiddenGrid.Append(doSell with{text="已持有"}).ToArray())&&
                       !Partial(hiddenGrid.Append(new Box("取消",930,610,32,18)).ToArray())&&
                       !Partial(hiddenGrid.Take(11).Append(hiddenGrid[11] with{y=565}).ToArray()),
                       "黑流 · 少列、少名、缺说明、缺或错位按钮、持有页均拒绝补判");
                }
                {
                    var partCards=Catalog.Items.Where(g=>g.type=="零件").DistinctBy(g=>g.id).Take(2).ToArray();
                    var captionA=new Box("价格",720,210,35,18);
                    var captionB=new Box("价格",910,210,35,18);
                    var growA=new Box("开始培育",521,282,77,21);
                    var quitA=new Box("离开",1121,479,55,25);
                    bool Fog(Item[] shown,params Box[] boxes)=>MechanicReader.PartBackdrop(1280,720,boxes,shown);
                    ok(partCards.Length==2&&Fog(partCards,captionA,captionB)&&Fog(partCards,captionA,quitA),
                       "散名 · 两种零件配独立价格列或右侧离开才查机械师形象");
                    ok(!Fog(partCards,captionA,captionA)&&!Fog(new[]{partCards[0],partCards[0]},captionA,quitA)&&
                       !Fog(partCards,captionA,quitA with{x=10}),"散名 · 同列重字、同名重复和错误离开位置不足");
                    ok(Fog(partCards[..1],captionA,growA)&&!Fog(partCards[..1],growA)&&
                       !Fog(partCards,captionA,growA with{x=1027})&&!Fog(partCards,captionA,captionB,growA with{text="丢弃"}),
                       "散名 · 园圃位置和价格交叉确认，保留零件详情");
                    ok(!Fog(full.Take(2).Select(z=>z.item).ToArray(),captionA,growA)&&!Fog(partCards,captionA,captionB,quitA with{text="已持有藏品"}),
                       "散名 · 藏品、持有标题优先");
                    var personA=new Box("械师",54,404,42,17);
                    bool Glow(params Box[] wordsA)=>MechanicReader.GrowthCue(1280,720,wordsA);
                    ok(Glow(personA,captionB,growA)&&Glow(personA with{text="机械师"},captionB,growA)&&
                       !Glow(personA with{x=744},captionB,growA)&&!Glow(personA,captionA,growA)&&
                       !Glow(personA,captionB,growA with{text="培育"})&&!Glow(personA,captionB),
                       "散名 · 机械师淡出需左侧人物名、培育格、另一列价格三处同帧，不沿用上一页");
                    var deployLeft=new Box("剩余可放置角色：4",973,551,181,22);
                    var attackLeft=new Box("攻击557",25,284,68,17);
                    string? Loose(params Box[] blocks)=>Scanner.OtherItemContext(1280,720,blocks);
                    ok(Loose(deployLeft,attackLeft)?.Contains("部署")==true&&Loose(deployLeft)==null&&
                       Loose(deployLeft,attackLeft with{x=806})==null&&Loose(deployLeft,attackLeft with{text="攻击力提升"})==null,
                       "散名 · 战斗栏同名单位仅消去误提示，单句和图鉴说明保留");
                    var pendingA=new Box("获得收藏品",790,220,120,19);
                    ok(Loose(pendingA,pendingA with{y=390})?.Contains("事件选项")==true&&
                       Loose(pendingA,pendingA with{y=229})==null&&Loose(pendingA)==null&&Loose(pendingA,pendingA with{y=390,x=45})==null,
                       "散名 · 右侧多行事件候选不算持有，单件收取可核对");
                    {
                        string? Pending(params Box[] blocks)=>Scanner.PendingItems(1280,720,blocks,partCards);
                        var offeredLeft=new Box(partCards[0].name,482,321,60,20);
                        var offeredRight=offeredLeft with{x=738,text=partCards[1].name};
                        var eitherMark=new Box("或是",620,321,40,20);
                        var takeLeft=new Box("收下",492,472,40,20);
                        var takeRight=takeLeft with{x=748};
                        ok(Pending(offeredLeft,offeredRight,eitherMark)?.Contains("抉择")==true&&
                           Pending(offeredLeft,offeredRight,takeLeft,takeRight)?.Contains("抉择")==true,
                           "领取前核对 · 两个物品和中间分隔或两端按钮");
                        ok(Pending(offeredLeft,eitherMark)==null&&Pending(offeredLeft,offeredRight,takeLeft)==null&&
                           Pending(offeredLeft,offeredRight,eitherMark with{y=230})==null&&
                           Pending(offeredLeft,offeredRight,eitherMark,new Box("已持有",0,0,60,20))==null,
                           "领取前核对 · 单侧、错位和已持有页保留");
                        var ended=new Box("“抉择”",172,343,40,20);
                        var taskName=new Box("选择一个零件",132,379,120,20);
                        var leaveNow=new Box("直接离开",382,393,80,20);
                        ok(Pending(ended,taskName,leaveNow,offeredRight)?.Contains("抉择")==true&&
                           Pending(ended,leaveNow,offeredRight)==null&&Pending(ended,taskName,leaveNow)==null,
                           "领取前核对 · 返回时单张残影要有原任务和离开入口");
                        var category=new Box("自然物",420,213,56,20);
                        var firstType=category with{x=433,y=141};
                        var lastType=category with{x=689,y=141};
                        ok(Pending(ended,firstType,lastType,offeredLeft)?.Contains("抉择")==true&&
                           Pending(firstType,lastType,offeredLeft)==null&&Pending(ended,firstType,offeredLeft)==null,
                           "领取前核对 · 淡出需要两个类别和抉择");
                        var detailName=offeredLeft with{x=539,y=278};
                        var effectName=new Box("每次移动后估价会变化",564,321,180,20);
                        var discardMark=new Box("丢弃",633,465,40,20);
                        ok(Pending(detailName,effectName,category)?.Contains("零件详情")==true&&
                           Pending(detailName,effectName,discardMark)?.Contains("零件详情")==true,
                           "领取前核对 · 零件详情不把穿透名称当成整箱");
                        ok(Pending(detailName,effectName)==null&&Pending(detailName,discardMark)==null&&
                           Pending(offeredLeft,effectName,discardMark)==null&&Pending(detailName,effectName,category with{y=141})==null,
                           "领取前核对 · 散名、无说明或错行不挡手工核对");
                        var actualPiece=Catalog.Items.Single(i=>i.id=="rogue_6_scrap_G_14");
                        var fullNameA=detailName with{text=actualPiece.name};
                        var fullDescA=effectName with{x=526,text="每次移动后，消耗1源石锭"};
                        bool Under(Box a,Box b)=>Scanner.PendingItems(1280,720,new[]{a,b},new[]{actualPiece})!=null;
                        ok(Under(fullNameA,fullDescA)&&!Under(fullNameA,fullDescA with{x=490})&&
                           !Under(fullNameA,fullDescA with{text="每次移动后，消耗9源石锭"})&&
                           !Under(fullNameA,fullDescA with{text="每次移动后，"})&&!Under(fullNameA with{text="其他零件"},fullDescA),
                           "领取前核对 · 弹窗淡出只收同一列的本件完整说明片段");
                        var swapKey=Catalog.Items.Single(i=>i.id=="rogue_6_relic_legacy_93");
                        var swapChoice=new Box("已选择",191,478,46,16);
                        var swapName=new Box(swapKey.name,259,476,76,19);
                        var swapGuide=new Box("以上收藏品可供交换",895,571,112,12);
                        var swapList=new Box("收藏品列表",922,170,67,14);
                        var swapTitle=new Box("失与得",322,179,70,24);
                        bool Swap(params Box[] blocks)=>Scanner.PendingItems(1280,720,blocks,new[]{swapKey})?.StartsWith("失与得 · ")==true;
                        ok(Swap(swapName,swapChoice,swapTitle,swapGuide)&&
                           Swap(swapName,swapChoice,swapList,swapGuide with{text="以上收藏品司供交换"})&&
                           Swap(swapName,swapChoice with{text="乍选择"},swapTitle,swapGuide),
                           "交换核对 · 只读已点选的候选，不提背包导入");
                        ok(!Swap(swapName,swapChoice,swapGuide)&&!Swap(swapName,swapTitle,swapGuide)&&
                           !Swap(swapName,swapTitle,swapChoice)&&!Swap(swapList,swapTitle,swapChoice,swapGuide)&&
                           !Swap(swapName,swapList,swapChoice with{text="选择"},swapGuide)&&
                           !Swap(swapName,swapTitle,swapChoice with{text="未选择"},swapGuide)&&
                           !Swap(swapName,swapTitle,swapChoice with{text="取消选择"},swapGuide),
                           "交换核对 · 缺少选中项、说明或标题时保留未知");
                        ok(!Swap(swapName,swapChoice,swapTitle,swapGuide with{x=210})&&
                           !Swap(swapName with{y=438},swapChoice,swapTitle,swapGuide)&&
                           !Swap(swapName,swapChoice,swapTitle with{x=801},swapGuide)&&
                           !Swap(swapName with{text="囊中骨"},swapChoice,swapTitle,swapGuide),
                           "交换核对 · 位置或藏品不符不拦原有散名");
                        ok(!Swap(swapName,swapChoice,swapTitle,swapGuide,new Box("已 持 有",0,0,72,20))&&
                           !Swap(swapName,swapChoice,swapTitle,swapGuide with{text="以上收藏品不可供交换"})&&
                           Scanner.PendingItems(1280,720,new[]{fullNameA with{x=259,y=476,w=76,h=19},swapChoice,swapTitle,swapGuide},new[]{actualPiece})==null,
                           "交换核对 · 真实持有提示、否定句与零件保留原行为");
                        var moveLine=new Box("节点（可移动2次）",922,344,130,12);
                        var moveLineB=moveLine with{y=458,text="装载后能够移动至相邻格"};
                        var movePart=new Box(actualPiece.name,1128,360,50,12);
                        var moveNode=new Box("作战",177,350,40,15);
                        var moveNodeB=moveNode with{x=433,y=208,text="不期而遇"};
                        bool MovingName(params Box[] a)=>Scanner.PendingItems(1280,720,a,new[]{actualPiece})?.StartsWith("移动方式切换中")==true;
                        ok(MovingName(moveNode,moveNodeB,moveLine,moveLineB,movePart)&&
                           MovingName(moveNode,moveNodeB,moveLine with{text="动3次}"},moveLineB with{text="动2次〕"},movePart),
                            "移动面板 · 地图透出两格且有两行移动说明，右栏名暂不提示补入");
                        ok(!MovingName(moveNode,moveLine,moveLineB,movePart)&&
                           !MovingName(moveNode,moveNode,moveLine,moveLineB,movePart)&&
                           !MovingName(moveNode,moveNodeB,moveLine,moveLine,movePart)&&
                           !MovingName(moveNode,moveNodeB,moveLine,moveLineB with{text="移动后消耗"},movePart)&&
                           !MovingName(moveNode,moveNodeB,moveLine,moveLineB,movePart with{y=595}),
                            "移动面板 · 重复框、缺节点或说明与标题不同排均不拦");
                        ok(!MovingName(moveNode,moveNodeB,moveLine,moveLineB,movePart with{x=1084})&&
                           !MovingName(moveNode,moveNodeB,moveLine,moveLineB,movePart,movePart with{x=384})&&
                           !MovingName(moveNode,moveNodeB,moveLine,moveLineB,movePart,new Box("已 持 有",110,82,80,16))&&
                           Scanner.PendingItems(1280,720,new[]{moveNode,moveNodeB,moveLine,moveLineB,movePart with{text=swapKey.name}},new[]{swapKey})==null,
                            "移动面板 · 真清单、同名不同列、持有标题、收藏品保留原行为");
                        var badgeMove=new Box("剩余2次",941,286,68,13);
                        var staminaMove=new Box("行动力",1099,72,46,16);
                        ok(MovingName(moveNode,moveNodeB,moveLine,movePart,badgeMove,staminaMove)&&
                           !MovingName(moveNode,moveNodeB,moveLine,movePart,badgeMove)&&
                           !MovingName(moveNode,moveNodeB,moveLine,movePart,staminaMove)&&
                           !MovingName(moveNode,moveNodeB,moveLine,movePart,badgeMove with{y=211},staminaMove)&&
                           !MovingName(moveNode,moveNodeB,moveLine,movePart,badgeMove with{text="剩余2件"},staminaMove),
                            "移动面板 · 仅一行时还须同排余次与右侧行动力，不把剩余件数当移动次数");
                        bool Reward(params Box[] boxes)=>Scanner.PendingItems(1280,720,boxes,new[]{swapKey})?.StartsWith("奖励卡片 · ")==true;
                        var rewardName=swapName with{x=582,y=345};
                        var recruitCard=new Box("近卫招募券",358,345,94,19);
                        var recruitLead=new Box("招募一个近卫干员",332,385,146,16);
                        var takeCard=new Box("收下",603,499,35,18);
                        var payCard=new Box("源石锭",162,334,55,18);
                        var payButton=takeCard with{x=174,y=486};
                        var chooseHint=new Box("选择一个零件",140,380,102,16);
                        var chooseButton=new Box("选择",174,498,35,18);
                        var passReward=new Box("直接离开",807,396,81,16);
                        ok(Reward(rewardName,takeCard,payCard,payButton)&&
                           Reward(rewardName,ended,chooseHint,chooseButton)&&
                           Reward(rewardName,recruitCard,recruitLead,passReward),
                           "奖励卡片 · 锭、抉择或招募券另列核验，尚未确认实收");
                        ok(!Reward(rewardName)&&!Reward(rewardName,takeCard)&&!Reward(rewardName,payCard)&&
                           !Reward(rewardName,recruitCard,recruitLead)&&!Reward(rewardName,chooseHint,chooseButton)&&
                           !Reward(rewardName,ended,chooseButton)&&!Reward(rewardName,takeCard,payCard,chooseButton),
                           "奖励卡片 · 单卡、孤立按钮和不完整措辞不触发");
                        ok(!Reward(rewardName,ended,chooseHint with{x=342},chooseButton)&&
                           !Reward(rewardName,ended,chooseHint,chooseButton with{x=603})&&
                           !Reward(rewardName,ended,chooseHint,chooseButton with{text="取消选择"})&&
                           !Reward(rewardName,recruitCard,recruitLead with{text="招募一个特种干员"},passReward)&&
                           !Reward(rewardName with{x=369},recruitCard,recruitLead,passReward),
                           "奖励卡片 · 错列、取消选择及职业不同保留疑点");
                        ok(!Reward(rewardName,takeCard,payCard,payButton,chooseButton with{text="已持有的收藏品"})&&
                           !Reward(rewardName,takeCard,payCard,payButton,chooseButton with{text="批量出售"})&&
                           !Reward(rewardName,takeCard,payCard,payButton,chooseButton with{text="确认购买"})&&
                           !Reward(rewardName with{y=414},takeCard,payCard,payButton)&&
                           !Reward(rewardName with{text=actualPiece.name},ended,chooseHint,chooseButton),
                           "奖励卡片 · 持有、商店、错行和非本件不套用");
                        var shiftedReward=rewardName with{x=645};
                        var shiftedCoin=payCard with{x=231};
                        ok(Reward(shiftedReward,takeCard with{x=666},shiftedCoin,payButton with{x=237})&&
                           !Reward(shiftedReward,takeCard with{x=666},shiftedCoin,payButton)&&
                           !Reward(shiftedReward,takeCard with{x=666},payCard,payButton)&&
                           !Reward(shiftedReward,payCard,payButton),
                           "奖励卡片 · 滑动时两列标题与按钮必须同步");
                        ok(Reward(rewardName,ended,chooseHint,recruitCard,recruitLead)&&
                           !Reward(rewardName,ended,chooseHint,recruitCard)&&
                           !Reward(rewardName,ended,chooseHint,recruitLead)&&
                           !Reward(rewardName,ended,chooseHint,ended with{x=386},chooseHint with{x=354}),
                           "奖励卡片 · 缺按钮时需抉择与招募券的两列标题和说明");
                        var secondPick=ended with{x=379,w=53};
                        var secondHint=chooseHint with{x=356,w=98,text="选择一个收藏品"};
                        var nextTicket=recruitCard with{x=788};
                        var nextTake=takeCard with{x=817};
                        ok(Reward(rewardName,ended,chooseHint,secondPick,secondHint,nextTicket,nextTake)&&
                           !Reward(rewardName,ended,chooseHint,secondPick,secondHint,nextTicket)&&
                           !Reward(rewardName,ended,chooseHint,secondPick,secondHint,nextTake)&&
                           !Reward(rewardName,ended,chooseHint,secondPick,secondHint with{text="选择一个零件"},nextTicket,nextTake)&&
                           !Reward(rewardName,ended,chooseHint,secondPick,secondHint,nextTicket,payButton),
                           "奖励卡片 · 过渡遮住说明时，左两列不同抉择与右侧招募按钮须同时吻合");
                    }
                }
                var top=new Box("批量出售",802,122,87,21);
                var merchantCaption=new Box("商人坎诺特",75,434,96,22);
                var saleListing=StallReader.Listing(screen,new[]{top,merchantCaption});
                Stall? Behind(params Box[] blocks)=>StallReader.Obstructed(1280,720,blocks);
                {
                    var itemName=new Box("猎犬咖啡",516,202,80,20);
                    var spending=new Box("是否消耗",648,413,80,20);
                    var detailAsk=new Box("6购买猎犬咖啡？",747,414,126,20);
                    var cancelAsk=new Box("算了",610,460,33,17);
                    var fadedBuy=new Box("认购买",905,460,49,17);
                    var fadedSale=new Box("认出售",905,460,49,17);
                    var fullSale=fadedSale with{text="确认出售"};
                    var shortage=fadedBuy with{text="源石锭数量不足"};
                    bool Waiting(Stall? wait,string reason)=>wait is {Money:null,Rows.Length:0,Mechanic:null,RedLabels.Length:0}&&wait.Summary.Contains(reason);
                    ok(Waiting(Behind(merchantCaption,itemName,spending,detailAsk,cancelAsk),"购买确认")&&
                       Waiting(Behind(merchantCaption,itemName,spending with{text="是否消耗6购买猎犬咖啡？"},cancelAsk),"购买确认")&&
                       Waiting(Behind(merchantCaption,itemName,spending,detailAsk,cancelAsk,fadedBuy),"购买确认"),
                       "行商弹窗 · 缺右键仍需同格标题、问句和取消，不能取金额");
                    ok(Waiting(Behind(merchantCaption,itemName,spending,detailAsk,cancelAsk,shortage),"数量不足")&&
                       !Waiting(Behind(merchantCaption,itemName,spending,detailAsk,cancelAsk,shortage with{x=73}),"数量不足")&&
                       Behind(merchantCaption,spending,detailAsk,cancelAsk,shortage)==null,
                       "行商弹窗 · 锭数不足只读同一行按钮，不承诺成交");
                    ok(Behind(merchantCaption,itemName,spending,detailAsk)==null&&
                       Behind(itemName,spending,detailAsk,cancelAsk)==null&&
                       Behind(merchantCaption,itemName,spending,detailAsk,cancelAsk with{y=295})==null&&
                       Behind(merchantCaption,itemName,spending,detailAsk with{y=306},cancelAsk)==null&&
                       Behind(merchantCaption,itemName with{y=411},spending,detailAsk,cancelAsk)==null,
                       "行商弹窗 · 商人、标题、操作位置分别设限");
                    ok(Behind(merchantCaption,itemName,spending,detailAsk with{text="6购买失落之钥？"},cancelAsk)==null&&
                       Behind(merchantCaption,itemName,spending,detailAsk with{text="6出售猎犬咖啡？"},cancelAsk)==null&&
                       Behind(merchantCaption,itemName,spending,detailAsk with{text="购买猎犬咖啡？"},cancelAsk)==null&&
                       Behind(merchantCaption,itemName,spending,detailAsk,cancelAsk,fullSale)==null&&
                       Behind(merchantCaption,itemName,spending,detailAsk,cancelAsk,spending with{text="已持有"})==null,
                       "行商弹窗 · 名称冲突、方向错误、无数字或持有提示不拦");
                    var backItem=itemName with{text="回声玉米"};
                    var backAsk=spending with{text="是否以"};
                    var listingAsk=detailAsk with{text="49的价格出售回声玉米？"};
                    ok(Waiting(Behind(merchantCaption,backItem,backAsk,listingAsk,cancelAsk,fadedSale),"出售确认")&&
                       Waiting(Behind(merchantCaption,backAsk,listingAsk,cancelAsk,fullSale),"出售确认")&&
                       Behind(merchantCaption,backItem,backAsk,listingAsk,cancelAsk)==null&&
                       Behind(merchantCaption,backItem,cancelAsk,fullSale)==null&&
                       Behind(merchantCaption,backAsk,listingAsk,cancelAsk,fullSale with{y=358})==null,
                       "行商弹窗 · 出售要有独立按钮凭据，不能当回款或持有");
                    var croppedSale=fullSale with{text="确认出"};
                    ok(Waiting(Behind(merchantCaption,backItem,backAsk,listingAsk,cancelAsk,croppedSale),"出售确认")&&
                       Behind(merchantCaption,backItem,backAsk,listingAsk,cancelAsk,croppedSale with{text="确认"})==null&&
                       Behind(merchantCaption,backItem,backAsk,listingAsk,cancelAsk,croppedSale with{x=797})==null&&
                       Behind(merchantCaption,itemName,backAsk,listingAsk,cancelAsk,croppedSale)==null&&
                       Behind(merchantCaption,itemName,spending,detailAsk,cancelAsk,croppedSale)==null,
                       "行商弹窗 · 残缺出售键需同款全问句和两键对齐，确认二字不足");
                    var hiring=new Box("确认招募",1086,675,75,22);
                    var buyKey=fadedBuy with{text="确认购买"};
                    ok(Waiting(Behind(merchantCaption,spending,detailAsk,cancelAsk,buyKey,hiring),"切换中")&&
                       Behind(merchantCaption,spending,detailAsk,buyKey,hiring)==null&&
                       Behind(merchantCaption,itemName,spending,detailAsk,cancelAsk,hiring)==null&&
                       Behind(merchantCaption,spending,detailAsk,cancelAsk,buyKey,hiring with{y=296})==null,
                       "行商弹窗 · 招募叠化只在两套控件都清晰时撤候选");
                }
                var bankTitle=new Box("前瞻性投资系统",434,185,168,19);
                var bankEntry=new Box("投资入口",448,311,68,21);
                var columnPrice=new Box("价格",834,346,44,18);
                var bankTest=Behind(bankTitle,bankEntry);
                ok(bankTest is {Rows.Length:0,Money:null,Mechanic:null}&&bankTest.Summary.Contains("储备余额")&&
                   Behind(bankTitle,bankEntry with{y=47})==null,"投资半透明面板有位置约束，不读储备为现钱");
                ok(Behind(bankTitle,new Box("余额提取",692,207,98,23),new Box("是否取走",609,422,81,21))?.Summary.Contains("投资窗口")==true&&
                   Behind(bankTitle,new Box("提取成功",995,133,91,24))==null,"提取动作和右侧通知分开处理");
                ok(Behind(merchantCaption,new Box("确认购买",863,482,98,21),new Box("算了",607,485,48,19))?.Summary.Contains("购买确认")==true&&
                   Behind(new Box("确认购买",863,482,98,21),new Box("算了",607,485,48,19))==null,"孤立确认两键不抢事件，确认购买不算成交");
                var rollTitle=new Box("是否消耗8源石锭，刷新商品？",440,230,364,21);
                var rollHint=new Box("本商店还可以刷新4次",544,399,211,24);
                var cancelBank=new Box("取消",314,470,54,29);
                ok(Behind(rollTitle,rollHint,cancelBank)?.Summary.Contains("刷新确认")==true&&
                   Behind(rollTitle,rollHint,cancelBank with{x=837})==null,"刷新确认不套用费用或转场前价格");
                ok(Behind(merchantCaption,columnPrice) is {Money:null,Rows.Length:0}&&
                   Behind(merchantCaption with{x=627},columnPrice)==null&&Behind(bankTitle,columnPrice)==null&&
                   Behind(merchantCaption,columnPrice with{y=4})==null,"商人卡面加独立货架线索才屏蔽散名");
                ok(new[]{"已持有藏品","选择移动方式","确认招募","战利品","开始行动","已持有的收藏品","请选择一件收藏品","确认出售"}.All(k=>
                   Behind(merchantCaption,columnPrice,bankTitle with{text=k})==null),
                   "确认持有、地图、招募、奖励、行动面板优先");
                var partLabel=new Box("报废轮子",556,181,76,21);
                var verb=new Box("购",607,410,21,21);
                var demand=new Box("是否消耗",459,411,78,19);
                var objectLabel=partLabel with{x=659,y=412,text=partLabel.text+"、"};
                var secondPrice=columnPrice with{x=1052,y=447};
                ok(Behind(partLabel,verb,demand,objectLabel,columnPrice,secondPrice) is {Rows.Length:0,Money:null}&&
                    Behind(partLabel,verb,demand,objectLabel,columnPrice,columnPrice)==null&&
                    Behind(partLabel,verb,demand,objectLabel with{text="白模鸟"},columnPrice,secondPrice)==null&&
                    Behind(partLabel,verb with{y=316},demand,objectLabel,columnPrice,secondPrice)==null&&
                    Behind(partLabel,verb with{x=885},demand,objectLabel,columnPrice,secondPrice)==null,
                    "转场确认须独立两格和同名商品，问句同排同序才暂停建议");
                ok(saleListing is {Rows.Length:0,Money:null,Mechanic:null}&&saleListing.Summary.Contains("回收价"),"普通行商售卖页不报买价或猜余额");
                ok(StallReader.Listing(screen,new[]{top})==null&&
                   StallReader.Listing(screen,new[]{merchantCaption,top with{y=610}})==null&&
                   StallReader.Listing(screen,new[]{merchantCaption,top with{text="售卖"},top with{text="购买"}})==null&&
                   StallReader.Listing(screen,new[]{merchantCaption,top,top with{text="确认出售"}})==null,
                   "孤立按钮、底栏、购买页的非激活标签与确认页不能命中售卖货架");
                var pieces=new[]{merchantCaption,new Box("批",805,121,18,21),new Box("出售",845,122,43,21)};
                ok(StallReader.Listing(screen,pieces)!=null&&StallReader.Listing(screen,new[]{merchantCaption,
                    pieces[1] with{y=174},pieces[2]})==null,"同行碎字可拼，跨行不能借出售");
                var question=new Box("88的价格出售恋心草？",711,419,203,17);
                var noButton=new Box("算了",608,471,37,18);
                var yesButton=new Box("确认出售",915,471,77,18);
                Stall? Veto(params Box[] w)=>StallReader.Listing(screen,w);
                ok(Veto(question,noButton,yesButton)?.SellNotice?.Contains("尚未判定成交")==true&&
                   Veto(question,noButton,yesButton with{text="确认"}) is {Money:null,Rows.Length:0},
                   "普通出售确认及鼠标遮字均不推定交易结果");
                ok(Veto(question,noButton)==null&&Veto(question,yesButton)==null&&
                   Veto(question,noButton,yesButton with{y=401})==null&&
                   Veto(question,noButton,yesButton with{text="确认购买"})==null&&
                   Veto(new Box("部分零件的估价会波动，把握时机出售可获得更高收益。",280,655,618,20))==null,
                   "缺按钮、错行、购买确认和关卡提示不命中");
                var list=new[]{new Box("标准引擎",105,160,100,18),new Box("回声玉米",330,160,95,18),
                    new Box("价格",156,246,38,19),new Box("价格",360,246,38,19),new Box("价格",530,246,38,19)};
                var batchCancel=new Box("取消",814,564,54,18);
                var resetControl=new Box("重置",664,564,54,18);
                var selectPart=new Box("选择想要出售的雩件",895,290,174,19);
                var messageBox=new Box("零件已成功售出",969,163,173,21);
                var actionBox=new Box("确认出售",1091,589,111,19);
                Stall? Many(params Box[] all)=>Veto(list.Concat(all).ToArray());
                ok(Many(batchCancel,resetControl,selectPart) is {Money:null,Rows.Length:0}&&
                    Many(messageBox,actionBox)?.SellNotice?.Contains("批量出售")==true,
                    "批售有独立多项证据但缺一个脚部按钮时只暂停建议");
                ok(Many(resetControl,selectPart)==null&&Many(batchCancel,selectPart)==null&&
                    Many(actionBox)==null&&Many(messageBox)==null&&Veto(batchCancel,resetControl,selectPart)==null&&
                    Veto(list.Skip(1).Concat(new[]{actionBox,messageBox}).ToArray())==null,
                    "无独立证据的零散价格、通知或按钮不能认批售");
                var paused=StallReader.Listing(screen,new[]{merchantCaption,top,new Box("零件已成功售出",953,116,114,21)});
                ok(paused!=null&&paused.Summary.Contains("暂停")&&paused.Money==null,"售出浮字只阻断建议，绝不补入藏品");
                Reading At(Stall s)=>new Reading(null,null,false,s.Summary,new[]{top,merchantCaption},
                    Array.Empty<Item>(),0,1280,720){Shop=s};
                Apply(marketRead,false,false);
                ok(LiveMarket?.Quote.Rows.Length==3,"售卖隔离前可核购买货架");
                Apply(At(saleListing!),false,false);
                ok(LiveMarket==null&&deskMarket==null&&hudMarket==null&&PendingHeld==null&&
                    reading?.Shop==saleListing&&JsonSerializer.Serialize(run)==before,"自动读取售卖列表撤下购买建议，保留档案");
                Apply(marketRead,true,true);
                ok(deskMarket!=null,"导入购买货架先可试算");
                Apply(At(paused!),true,true);
                ok(CurrentMarket==null&&deskMarket==null&&hudMarket==null&&reading?.Shop==paused&&
                    before==JsonSerializer.Serialize(run),"导入转场不显示旧货架或预记成交");
                Apply(bag!,false,false);
                ok(PendingHeld!=null,"能重新核对已持有");
                Apply(At(saleListing!),true,false);
                ok(PendingHeld==null&&CurrentMarket==null&&reading?.Goods.Length==0&&
                    JsonSerializer.Serialize(run)==before,"手动读取售卖页不能打开旧补录");
                Apply(marketRead,false,false);
                ok(LiveMarket?.Panel.Rows.Length==3&&LiveMarket.Panel.Money==24,"切回购买页才恢复新货架");
                {
                    var vendorTag=new Box("古土商人坎诺特",42,419,158,20);
                    var investTag=new Box("前瞻性投资系统",423,148,152,19);
                    var leaveTag=new Box("算了",539,460,40,20);
                    var taking=new Box("否消耗",595,414,77,20);
                    var confirmTag=new Box("8购买残弩？",680,415,146,20);
                    var partialGrid=new[]{
                        new Box("价格",460,215,44,20),new Box("价格",684,258,38,18),
                        new Box("价格",790,380,50,20),new Box("价格",525,599,38,18)};
                    Stall? Thin(params Box[] boxes)=>StallReader.Obstructed(1152,720,boxes);
                    var soft=Thin(vendorTag,leaveTag,taking,confirmTag);
                    ok(soft is {Money:null,Rows.Length:0,Mechanic:null}&&soft.Summary.Contains("尚未判定成交"),
                        "窄窗确认缺右键只提示复核，不报余额或猜已获得");
                    ok(Thin(vendorTag,leaveTag,confirmTag)==null&&Thin(leaveTag,taking,confirmTag)==null&&
                        Thin(vendorTag,leaveTag with{y=390},taking,confirmTag)==null&&
                        Thin(vendorTag,taking,confirmTag)==null&&
                        Thin(vendorTag,leaveTag,taking,confirmTag with{y=395})==null&&
                        Thin(vendorTag,leaveTag,taking,confirmTag with{x=420})==null&&Thin(vendorTag,leaveTag,taking)==null,
                        "无取消按钮、文案不齐或位置不同不推定购买框");
                    var blurred=partialGrid.Concat(new[]{investTag,new Box("旅行绒",376,263,70,20),new Box("回声玉米",732,148,95,20)}).ToArray();
                    var frozenShelf=Thin(blurred);
                    ok(frozenShelf is {Money:null,Rows.Length:0,Mechanic:null}&&frozenShelf.Summary.Contains("货架切换"),
                        "切页残影只在投资栏、多排货架和两种零件同现时暂停报价");
                    ok(Thin(blurred[..^1])==null&&Thin(blurred[..^1].Append(blurred[^2]).ToArray())==null&&
                        Thin(blurred.Skip(1).ToArray())==null&&Thin(blurred.Where(z=>z!=investTag).ToArray())==null,
                        "单种零件、缺投资栏与零散价格不能认切页");
                    ok(Thin(blurred.Select(z=>z.text=="价格"?z with{y=264}:z).ToArray())==null&&
                        Thin(blurred.Select(z=>z.text=="价格"?z with{x=454}:z).ToArray())==null&&
                        StallReader.Obstructed(1280,720,blurred)==null,
                        "单行、单列与比例不符不触发窄窗残影保护");
                    foreach(var otherView in new[]{"已持有藏品","开始行动","选择移动方式","确认招募","战利品","请选择一件"})
                        ok(Thin(blurred.Append(vendorTag with{text=otherView}).ToArray())==null,
                            "切页残影不覆盖 "+otherView);
                    Apply(At(soft!),false,false);
                    ok(LiveMarket==null&&CurrentMarket==null&&PendingHeld==null&&reading!=null&&reading.Shop==soft&&
                        reading.Goods.Length==0&&before==JsonSerializer.Serialize(run),"确认遮住按钮，收起实时建议，未确认交易");
                    Apply(bag!,false,false);
                    ok(PendingHeld!=null,"窄窗确认后允许真正的背包候选");
                    Apply(At(frozenShelf!),true,false);
                    ok(PendingHeld==null&&deskMarket==null&&hudMarket==null&&before==JsonSerializer.Serialize(run),
                        "遮挡货架不带出散名或上次背包");
                    Apply(marketRead,true,true);Apply(At(frozenShelf!),true,true);
                    ok(deskMarket==null&&CurrentMarket==null&&before==JsonSerializer.Serialize(run),
                        "文件核对货架残缺不留旧试算");
                    Apply(marketRead,false,false);
                    ok(LiveMarket?.Panel.Rows.Length==3&&LiveMarket.Panel.Money==24,"窄窗遮挡后新报价独立恢复");
                }
                ClearHeld();
            }
            // Deterministic image + supplied OCR. Exercise matching and the recommendation path.
            Stall? GreyOffer(string text,bool symbol=true,bool sold=false,bool conflicting=false){
                var layer=new DrawingVisual();
                using(var ctx=layer.RenderOpen()){
                    var gray=new SolidColorBrush(Color.FromRgb(110,110,110));
                    ctx.DrawRectangle(Brushes.Black,null,new Rect(0,0,1280,720));
                    ctx.DrawRectangle(new SolidColorBrush(Color.FromRgb(76,16,20)),null,new Rect(707,327,106,42));
                    if(symbol)ctx.DrawGeometry(gray,null,Geometry.Parse("M733,334 L718,360 L748,360 Z"));
                    var font=new Typeface("Segoe UI");
                    if(!font.TryGetGlyphTypeface(out var face))throw new InvalidOperationException("缺少测试字形");
                    foreach(char key in "16"){
                        var g=face.GetGlyphOutline(face.CharacterToGlyphMap[key],100,100);
                        var b=g.Bounds;double sx=(key=='1'?9:15)/b.Width,sy=26/b.Height;
                        ctx.PushTransform(new MatrixTransform(sx,0,0,sy,(key=='1'?762:779)-sx*b.X,334-sy*b.Y));
                        ctx.DrawGeometry(gray,null,g);ctx.Pop();
                    }
                }
                var image=new RenderTargetBitmap(1280,720,96,96,PixelFormats.Pbgra32);image.Render(layer);image.Freeze();
                var boxes=new List<Box>{new("坎诺特",30,430,76,26),new("离开",1100,560,64,32),
                    new("铁卫-整固",636,180,107,20),new("价格",767,312,29,14),new(text,760,332,36,30)};
                if(sold)boxes.Add(new("售罄",691,261,44,22));
                if(conflicting)boxes.Add(new("1",760,332,14,30));
                return StallReader.Read(image,boxes.ToArray()).GetAwaiter().GetResult();
            }
            var dim=GreyOffer("16");
            ok(dim is {Money:null,Rows.Length:1}&&dim.Rows[0] is {Price:16,Sold:false},
               "黑流 · 红底灰价读到十六，投资和旧钱包不当余额");
            ok(GreyOffer("15")?.Rows.Single().Price==null&&GreyOffer("16",false)?.Rows.Single().Price==null&&
               GreyOffer("16",conflicting:true)?.Rows.Single().Price==null&&
               GreyOffer("16",sold:true)?.Rows.Single() is {Sold:true,Price:null},
               "黑流 · 灰价与字形冲突、缺单位、数字重叠或售罄都不报价");
            if(dim!=null){
                foreach(int? balance in new int?[]{null,0,15,16,21,22,24}){
                    var offered=dim with{Money=balance};
                    var rank=QuoteShop(offered);
                    var choice=MarketChoice(new MarketFrame(run,Catalog.Topic,offered,false),rank);
                    bool can=balance>=22;
                    ok((rank.Top!=null)==can&&(choice!=null)==can&&before==JsonSerializer.Serialize(run),
                       "黑流 · 标价 16、预留 6，余额 "+(balance?.ToString()??"待核")+"，建议与实付能力一致");
                }
            }
            foreach(int pitch in new[]{197,205}){
                int X(int i)=>(int)(815.5+(i-1.5)*pitch);
                var marks=new[]{new Box("售罄",X(0)-22,263,44,22),new Box("售罄",X(1)-22,263,44,22)};
                var matrix=new byte[1280*720*4];
                for(int c=0;c<4;c++)for(int j=-10;j<=10;j++)for(int i=-21;i<=20;i++){
                    if(c==3&&i>=0)continue;
                    int off=((274+j)*1280+X(c)+i)*4;
                    byte value=(byte)((i+25+j*j)%7<3?142:16);
                    matrix[off]=matrix[off+1]=matrix[off+2]=value;matrix[off+3]=255;
                }
                var stamp=BitmapSource.Create(1280,720,96,96,PixelFormats.Bgra32,null,matrix,5120);
                ok(StallReader.OtherStamp(stamp,marks,2,192.5)&&!StallReader.OtherStamp(stamp,marks,3,192.5)&&
                   !StallReader.OtherStamp(stamp,marks,2,212.5)&&!StallReader.OtherStamp(stamp,new[]{marks[0],marks[0]},2,192.5),
                   "黑流 · 间距 "+pitch+" 同排双字需同时吻合，半章、错行和重复锚点不补");
            }
        }
        var noCost=panel with{Rows=new[]{panel.Rows[1] with{Price=null},panel.Rows[2] with{Sold=true}}};
        var live=new MarketFrame(run,Catalog.Topic,noCost,false);
        int branch=LunchCoach.Theme;
        ok(MarketDecision(live,QuoteShop(noCost)).First==null&&!CanClaim(panel,branch)&&
            !CanClaim(noCost with{Rows=new[]{noCost.Rows[0],noCost.Rows[0]}},branch)&&
            !CanClaim(noCost with{Short=true},branch)&&!CanClaim(noCost with{Detail=true},branch)&&
            !CanClaim(noCost with{ButtonUnknown=true},branch),"赴战前、漏价、重名、余额不足、确认弹窗均不当成已降价");
        if(branch is 3 or 4){
            ApplyObserved(marketRead with{Shop=noCost},false,false,Environment.TickCount64-450);Apply(marketRead with{Shop=noCost},false,false);Demo();click("查看购买建议");
            click("商店 · 降价");click("降价 · 取消");
            ok(hudMarket is {Loot:false}&&hudMarket.Quote.Rows[0].Price==null,"取消后未知价仍未知");
            click("商店 · 降价");click("降价 · 确认");shot("free",1376,760);
            var claim=hudMarket!;
            var plan=MarketDecision(claim,QuoteShop(claim.Quote));
            ok(claim.Loot&&claim.Panel.Rows[0].Price==null&&claim.Quote.Rows[0].Price==0&&claim.Quote.Rows[1].Sold&&
                plan.First?.Pick.Entry.Candidate.Item.Name=="铁卫-整固"&&plan.Price==0&&plan.Remaining==24&&
                plan.InvestLeft==null&&plan.RollPocket==null&&plan.Switch.Contains("希望"),"确认免费后仅比较未售藏品，价格不动用预留");
            click("商店 · 整店比较");shot("free-plan",1186,680);click("整店 · 返回");click("商店 · 降价");
            ok(!claim.Loot&&ReferenceEquals(claim.Panel,claim.Quote),"撤回回到原标价");
            click("商店 · 降价");click("降价 · 确认");
            Apply(marketRead,false,false);
            ok(hudMarket is {Loot:false}&&hudMarket.Quote.Rows[1].Price==14&&
                !SetClaim(claim,claim.Panel,false)&&before==JsonSerializer.Serialize(run),"换页不保留降价、不碰旧档、不把零价当入队");
            ClearMarket();Nav(2);
            if(branch==3){
                var old=run.Difficulty;
                bool had=run.HudStats.TryGetValue("希望",out var was);
                run.Difficulty=12;run.HudStats["希望"]="6/26";
                var ready=JsonSerializer.Serialize(run);
                Slot Claim(string label)=>new(Catalog.Items.Single(i=>i.type=="收藏品"&&i.name==label),null);
                var free=panel with{Rows=new[]{Claim("极速之手"),Claim("地区行动方案-γ"),Claim("断杖-典训")}};
                ApplyObserved(marketRead with{Shop=free},false,false,Environment.TickCount64-450);Apply(marketRead with{Shop=free},false,false);Demo();click("查看购买建议");
                click("商店 · 降价");click("降价 · 确认");shot("before-ticket",1160,680);
                var frame=hudMarket!;var board=QuoteShop(frame.Quote);
                var hint=MarketDecision(frame,board);
                ok(hint.First?.Pick.Entry.Candidate.Item.Name=="地区行动方案-γ"&&hint.Detail.Contains("希望 6 → 8")&&
                   hint.Switch.Contains("术师券")&&hint.Switch.Contains("断杖-典训")&&hint.Remaining==24&&hint.Price==0,
                   "先领希望再核券与典训 "+hint.Reason+hint.Detail+hint.Switch);
                ok(MarketDecision(frame,board with{HoldHope=2}).Detail.Contains("留 2 后可用 6")&&
                   MarketDecision(frame,board with{Hope=null}).Detail.Contains("现有希望待核"),"不动预留，不假设余额");
                ok(ready==JsonSerializer.Serialize(run),"领用顺序不预记希望或背包");
                run.Difficulty=6;
                ok(!MarketDecision(frame,board).Reason.Contains("开券前"),"品级不符停止预估");
                run.Difficulty=12;
                var sold=frame.Quote with{Rows=frame.Quote.Rows.Select(z=>z.Item.name.Contains("方案")?z with{Sold=true}:z).ToArray()};
                ok(!MarketDecision(frame,QuoteShop(sold)).Reason.Contains("开券前"),"已售不重复送希望");
                ClearMarket();Nav(2);run.Difficulty=old;
                if(had)run.HudStats["希望"]=was!;else run.HudStats.Remove("希望");
                ok(before==JsonSerializer.Serialize(run),"恢复原测试状态");
            }
        }else ok(!CanClaim(noCost,branch)&&!SetClaim(live,noCost,true),"界园与树海不套萨米的免费商店");
        ClearMarket();
        ApplyObserved(marketRead with{},false,false,Environment.TickCount64-450);
        ok(LiveMarket is {CheckingCash:true,Quote.Money:null} waiting&&
            QuoteShop(waiting.Quote).Data.Scene.Coins==null&&MarketChoice(waiting,QuoteShop(waiting.Quote))==null,
            "自动新货架先核余额，不从手记补钱");
        Apply(marketRead,false,false);Apply(marketRead,false,false);
        ok(LiveMarket!=null&&PendingHeld==null&&run.Bag.Count==0,"新局只识别商店");
        Demo();shot("bar",1600,900);click("查看购买建议");shot("advice",1600,900);
        CheckMarketPlanning(ok,shot,click);
        var quote=QuoteShop(panel);
        ok(quote.Data.Scene.Coins==24&&quote.Data.Reserve>=6&&quote.Lines.Length==3&&quote.Top!=null,"按画面余额和阵容排序 "+string.Join("/",quote.Lines.Select(t=>t.Pick.Entry.Candidate.Item.Name+" "+t.Label+" "+t.Reason)));
        ok(quote.Top?.Pick.Entry.Candidate.Item.Name=="铁卫-整固"&&quote.Top.Pick.People.Any(p=>p.Name=="黍"&&p.Contributes),"重装在队时优先匹配");
        var noGuard=panel with{Rows=panel.Rows.Where(x=>x.Item.name!="金酒之杯").ToArray()};
        run.Roster.Remove("黍");run.Team.Remove("黍");
        ok(QuoteShop(noGuard).Top?.Pick.Entry.Candidate.Item.Name!="铁卫-整固","移除唯一受益者后不再照原排名购买");
        run.Roster.Add("黍");run.Team.Add("黍");
        ok(QuoteShop(panel with{Money=null}).Top==null,"余额未知时旧余额不得替代本次读图");
        ok(QuoteShop(panel with{Short=true}).Top==null,"数量不足的购买弹窗不能诱导购买");
        var blocked=QuoteShop(panel with{Money=12});
        ok(blocked.Top==null&&blocked.Lines.All(l=>l.Grade==RelicLadder.Band.Blocked),"不足和动用预留不推荐");
        var missing=QuoteShop(panel with{Rows=new[]{panel.Rows[0] with{Sold=true},panel.Rows[1] with{Price=null}}});
        ok(missing.Top==null&&missing.Lines.Length==1,"售罄及未知标价不推荐");
        click("试算标价 "+names[1]);click("试算 4");click("试算 完成");shot("price",1600,900);
        click("核对试算余额");click("试算 7");click("试算 完成");shot("low",1600,900);
        CheckTightShelf(ok,shot,click);
        // 先固定重复帧的年龄。截图和离屏布局耗时不属于游戏采集间隔。
        if(!ReferenceEquals(reading,marketRead)||LiveMarket is not {ManualMoney:true} editedShelf)
            throw new InvalidOperationException("试算必须保留当前画面和手填余额");
        var repeatMark=DateTime.Now.AddMilliseconds(-500);
        editedShelf.Seen=repeatMark;
        Apply(marketRead,false,false);
        ok(hudMarket is {} same&&same.Quote.Money==7&&same.Quote.Rows[1].Price==4&&
            same.Panel.Money==24&&same.Panel.Rows[1].Price==14,"重复帧保留手填，原始读数不变");
        if(!ReferenceEquals(editedShelf,LiveMarket)||editedShelf.Seen!=repeatMark)
            throw new InvalidOperationException("重复读数不能延长报价时效");
        var second=marketRead with{Shop=panel with{Money=10,Rows=new[]{panel.Rows[2]}}};
        Apply(second,false,false);
        if(!ReferenceEquals(reading,second)||LiveMarket is not {CheckingCash:true,Quote.Money:null} pendingShelf)
            throw new InvalidOperationException("换货首帧必须等待复核");
        shot("refresh",1600,900);
        // Bound the age of the duplicate, not the time taken to render a PNG.
        // A separate five-second test below checks that an old quote disappears.
        var recent=DateTime.Now.AddMilliseconds(-500);
        pendingShelf.Seen=recent;
        Apply(second,false,false);
        ok(LiveMarket is {CheckingCash:true,Quote.Money:null}&&ReferenceEquals(LiveMarket,pendingShelf)&&
            pendingShelf.Seen==recent,"同一读数重复送达不确认动画余额");
        Apply(second with{Shop=second.Shop! with{Money=9}},false,false);
        ok(LiveMarket is {CheckingCash:true,Quote.Money:null},"换货后扣款中间数仍不报价");
        var now=Environment.TickCount64;
        ApplyObserved(second,false,false,now-500);
        ApplyObserved(second with{},false,false,now-250);
        if(LiveMarket is not {CheckingCash:true,Quote.Money:null})
            throw new InvalidOperationException("250 毫秒时动画金额仍须等待复核");
        ApplyObserved(second with{},false,false,now);
        ok(LiveMarket is {CheckingCash:false,Quote.Money:10},"相同货架和余额经两帧确认后恢复试算");
        market!.Seen=DateTime.Now.AddSeconds(-5);
        Apply(second with{},false,false);
        ok(LiveMarket is {CheckingCash:true,Quote.Money:null},"确认过的报价过期也要重新等第二帧");
        ok(hudMarket!=null&&hudMarket.Estimate==null,"换货架不继承原店标价、额度和准备花费");
        ok(hudMarket?.Panel.Rows.Length==1&&hudMarket.Panel.Money==10,"换货和余额刷新");
        Apply(new Reading(null,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),0),false,false);
        ok(hudMarket==null&&LiveMarket==null,"离开商店清除建议");
        Demo();Apply(marketRead,false,false);
        var previous=LiveMarket!;
        PauseMarket();
        ok(LiveMarket==null&&MarketFor(true)==null&&MarketFor(false) is {Paused:true},"切至桌面只保留带时间的上次货架");
        OpenMarket(true,previous);
        ok(hudMarket==null,"暂停后原浮栏入口失效");
        ResumeMarket();
        ok(CurrentMarket==null&&deskMarket==null,"返回游戏等待全新货架");
        var expiredRead=marketRead with{};
        Apply(expiredRead,false,false);
        if(LiveMarket is not {} aging||!ReferenceEquals(reading,expiredRead))
            throw new InvalidOperationException("需有真实的待核货架才能检查过期");
        aging.Seen=DateTime.Now.AddSeconds(-5);
        Apply(expiredRead,false,false);
        if(CurrentMarket!=null||hudMarket!=null||deskMarket!=null)
            throw new InvalidOperationException("过期的同一读数必须撤回报价");
        if(Catalog.Sui){
            var soldOut=marketRead with{Shop=panel with{Rows=panel.Rows.Select(row=>row with{Sold=true}).ToArray()}};
            Apply(soldOut,true,true);
            CheckShuttle(ok,shot,click);
        }
        var single=panel with{Detail=true,Rows=new[]{panel.Rows[1]}};
        var maybe=single with{ButtonUnknown=true};
        var uncertain=new MarketFrame(run,Catalog.Topic,maybe,true);
        ok(QuoteShop(single).Top!=null&&QuoteShop(maybe).Top==null&&MarketChoice(uncertain,QuoteShop(maybe))==null&&
            !maybe.Short&&single.Key!=maybe.Key,"未读清按钮只核价，不当成没钱或可以买");
        Apply(marketRead with{Shop=maybe},true,true);
        shot("unknown",960,580);click("核对试算余额");click("试算 9");click("试算 9");click("试算 完成");
        ok(deskMarket is {} unc&&unc.Quote.ButtonUnknown&&MarketChoice(unc,QuoteShop(unc.Quote))==null,"改价后仍待核按钮");
        ApplyObserved(marketRead with{Shop=single},false,false,Environment.TickCount64-450);Apply(marketRead with{Shop=single},false,false);
        ok(LiveMarket is {} recheck&&!recheck.Quote.ButtonUnknown&&MarketChoice(recheck,QuoteShop(recheck.Quote))!=null,
            "确认按钮识别后原价重新比较");
        var modal=marketRead with{Shop=panel with{Detail=true,Short=true}};
        Apply(modal,true,true);
        click("商店 · 筹款");ok(EvidenceText("筹款 · 暂缓").Contains("先回到"),"购买确认或数量不足不能刷新");
        click("筹款 · 返回");
        click("核对试算余额");click("试算 9");click("试算 9");click("试算 完成");
        ok(deskMarket is {} noCredit&&noCredit.Quote.Short&&QuoteShop(noCredit.Quote).Top==null,
            "改价试算不得覆盖购买页的数量不足");
        Apply(marketRead,true,true);shot("desk",1366,768);shot("small",960,580);
        click("商店 · 筹款");shot("fund-desk",1366,768);shot("fund-compact",960,580);
        ok(EvidenceText("筹款 · 额度").Contains("有取款入口"),"手动导入新图重核交易");
        click("筹款 · 返回");
        ok(deskMarket is {ManualMoney:false} fresh&&fresh.Quote.Money==24&&fresh.Corrected.Count==0,
            "再次导入不套用旧报价");
        ok(JsonSerializer.Serialize(run)==before&&run.Bag.Count==0&&run.GoldOverride==52,"核对和改价不扣款不记购买");
        click("试算标价 "+names[1]);click("试算 3");click("试算 完成");
        click("关闭购物建议");click("核对商店藏品");
        ok(deskMarket?.Quote.Rows[1].Price==3,"同一货架重新打开购买建议仍保留已核价格");
        RecordRelic(run,RelicBridge.Match(expected[1].id,expected[1].name)!,true,3);
        var duplicate=QuoteShop(panel);
        ok(duplicate.Lines.Single(l=>l.Pick.Entry.Candidate.Item.Id==expected[1].id).Grade==RelicLadder.Band.Blocked,"已拥有不重复建议");
        db.NewRun();ok(LiveMarket==null&&PendingHeld==null&&run.Bag.Count==0,"换局拒绝旧货架与持有清单");
    }
}
