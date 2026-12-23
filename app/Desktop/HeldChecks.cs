namespace Tide;
public sealed partial class Shell {
    void CheckHeld(Action<bool,string> check,Action<string,int,int> paint,Action<string> tap,string? file,string? reference){
        if(!Catalog.Sami)return;
        db.NewRun();ResetSami();undo.Clear();Nav(0);
        var core=new[]{"支援补给站","《第二经济改革法》","医者-自医","罗德岛战术电台-γ"};
        var labels=reference!=null?File.ReadAllLines(reference):
            core.Concat(Catalog.Items.Where(i=>i.type=="收藏品"&&RelicBridge.Match(i.id,i.name)!=null&&
                !i.id.Contains("active_tool")&&!i.name.Contains("罗德岛战术电台")).Select(i=>i.name)).Distinct().Take(15).ToArray();
        check(labels.Length==15&&labels.Distinct().Count()==15,"15 个独立的期望标题");
        var expected=labels.Select(s=>Catalog.Items.Single(i=>i.name==s&&i.type=="收藏品")).ToArray();
        var keys=expected.Select(i=>i.id).ToHashSet();
        var sample=new Reading(null,null,false,"已持有 · 测试",Array.Empty<Box>(),expected,0,1920,1080){Held=new HeldSheet(expected,0)};
        check(HeldReader.Resolve("支援补纟合站")?.name=="支援补给站","OCR 拆字允许归一到唯一完整名称");
        check(HeldReader.Resolve("医者咱医")==null&&HeldReader.Resolve("不存在的藏品")==null,"错字或未知标题不推断");
        check(HeldReader.Resolve("罗德岛战术电台")==null&&HeldReader.Resolve("罗德岛战术电台．Y")?.name=="罗德岛战术电台-γ","级别缺失留空，明示 γ 才能确定");
        check(!HeldReader.HasHeader(new[]{new Box("请选择一件收藏品",283,40,170,23),new Box("已持有的战术道具",283,420,170,23)},1920,1080),"奖励或描述里的标题不算持有页");
        if(file!=null){
            var capture=LocalVision.Load(file);
            foreach(int w in new[]{3840,2560,1920,1600,1280}){
                var image=w==capture.PixelWidth?capture:new TransformedBitmap(capture,new ScaleTransform(w/(double)capture.PixelWidth,w/(double)capture.PixelWidth));
                image.Freeze();
                var now=Task.Run(()=>SamiScale.ReadAsync(image,0,false)).GetAwaiter().GetResult();
                var sheet=now.Held;
                string missed=string.Join("、",labels.Except(now.Goods.Select(i=>i.name)));
                check(sheet!=null&&sheet.Items.Length==15&&sheet.Unread==0&&keys.SetEquals(sheet.Items.Select(i=>i.id))&&
                    keys.SetEquals(now.Goods.Select(i=>i.id))&&now.Map==null&&now.Match==null&&now.RosterCandidates==null,
                    w+" 宽 · 识别 15 件且没有额外候选 / 漏项["+missed+"] "+now.Message);
                if(w==3840){
                    sample=now;
                    var noTitle=now.Words.Where(t=>!t.text.Contains("已持有")).ToArray();
                    check(HeldReader.Read(image,noTitle).GetAwaiter().GetResult()==null,"同图去掉持有页凭证时不触发批量补入");
                    var blank=BitmapSource.Create(1280,720,96,96,PixelFormats.Bgra32,null,new byte[1280*720*4],1280*4);blank.Freeze();
                    check(HeldReader.Read(blank,new[]{new Box("已持有的战术道具",187,30,177,17),new Box(labels[1],574,42,145,17)}).GetAwaiter().GetResult()==null,"无青色物品标题时不从文字硬填");
                }
            }
        }
        var untouched=JsonSerializer.Serialize(run);
        Apply(sample with{Held=null},false,false);
        check(PendingHeld==null&&JsonSerializer.Serialize(run)==untouched,"普通物品候选不写入也不提供批量入口");
        Apply(sample,false,false);Apply(sample,false,false);
        check(PendingHeld!=null&&run.Bag.Count==0&&JsonSerializer.Serialize(run)==untouched,"重复持有页读图不会静默写入");
        Demo();paint("dock",1600,900);tap("核对已持有藏品");paint("review",1600,900);
        tap("核对 "+labels[0]);paint("skip",1600,900);
        var present=hudHeld!;
        Apply(sample with{Held=new HeldSheet(new[]{expected[1]},0),Goods=new[]{expected[1]}},false,false);
        check(hudHeld==present&&present.Skip.SetEquals(new[]{expected[0].id}),"新画面不能偷换待确认清单");
        tap("确认补入");paint("bag",1600,900);
        check(run.Bag.Count==14&&!InBag(run,expected[0])&&expected.Skip(1).All(i=>InBag(run,i)),"浮栏只补入 14 件勾选项");
        Demo();Undo();check(run.Bag.Count==0,"整批可撤销");
        var extra=Catalog.Items.First(i=>i.type=="收藏品"&&!i.id.Contains("active_tool")&&!keys.Contains(i.id)&&RelicBridge.Match(i.id,i.name)!=null);
        var prior=new Goods(expected[1].name,expected[1].type,memo:"保留",id:expected[1].id){Layers=3,Recipients=new[]{"芬"}};
        run.Bag.Add(prior);run.Bag.Add(new Goods(extra.name,extra.type,id:extra.id));db.Save();
        Apply(sample,true,true);paint("import",1366,768);paint("small",960,580);
        tap("取消全选");check(run.Bag.Count==2&&deskHeld?.Skip.Count==15,"取消全选不落盘");
        tap("全选新增");tap("确认补入");paint("confirmed",1366,768);
        check(run.Bag.Count==16&&InBag(run,extra)&&run.Bag[0]==prior&&expected.All(i=>InBag(run,i)),"补齐 15 件，保留未展示物品和已有层数、备注、受益人");
        var shelf=RelicBridge.View(run);
        check(keys.All(id=>shelf.Held.Any(h=>h.Item.Id==id)),"藏品试算与抓位所用的已持有列表能取到 15 件");
        using(var again=new Journal(db.Root)){
            check(again.Current.Bag.Count==16&&expected.All(i=>InBag(again.Current,i)),"重新打开隔离档可读回全套");
        }
        Apply(sample,false,false);Nav(2);tap("核对本页藏品");paint("no-duplicates",1366,768);
        check(!ThemeElements<Button>(page.Child).Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="确认补入").IsEnabled&&run.Bag.Count==16,"重复识别全页不重复补入");
        tap("返回藏品");
        Apply(sample with{Held=null,Goods=Array.Empty<Item>()},false,false);
        check(PendingHeld!=null&&reading?.Held==null,"离开持有页后不冒充实时画面，保留上次核对入口");
        db.NewRun();Nav(2);check(PendingHeld==null&&run.Bag.Count==0,"开新局不沿用旧藏品");
        if(file==null)CheckHeldGuards(check,paint,tap);
    }
    void CheckHeldGuards(Action<bool,string> check,Action<string,int,int> paint,Action<string> tap){
        var all=Catalog.Items.Where(i=>i.type=="收藏品").ToArray();
        Item PickName(string name)=>all.Single(i=>i.name==name);
        Reading Seen(int unread,params Item[] items)=>new Reading(null,null,false,"已持有 · 核对测试",Array.Empty<Box>(),items,0,1920,1080){
            Held=new HeldSheet(items,unread)};
        var old=PickName("“黑夜呢喃”");var add=PickName("迷迭香之拥");var third=PickName("蓝色丝巾");
        var legacy=new Goods("黑夜呢喃","收藏品",19,"预留备注"){Layers=3,Recipients=new[]{"芬"}};
        run.Bag.Add(legacy);db.Save();undo.Clear();
        var before=JsonSerializer.Serialize(run.Bag);
        Apply(Seen(2,old,add),true,true);
        check(InBag(run,old)&&deskHeld?.RecordedAtOpen.SetEquals(new[]{old.id})==true,"缺 ID 和外引号的历史记录按同一件核对");
        paint("legacy",950,580);
        tap("确认补入");
        check(run.Bag.Count==2&&run.Bag[0]==legacy&&InBag(run,add)&&run.Bag[0].Layers==3,"补入不丢原层数和受益人");
        Undo();check(JsonSerializer.Serialize(run.Bag)==before,"有原记录时撤销仅还原本批");
        Apply(Seen(0,old,add),true,true);
        run.Bag.Clear();db.Save();
        tap("全选新增");tap("确认补入");
        check(run.Bag.Count==1&&InBag(run,add)&&!InBag(run,old),"核对期间别处删掉的原有项不能被自动补回");
        Apply(Seen(0,old,add),false,false);Nav(2);
        var detached=PendingHeld!;
        ClearHeld();OpenHeld(false,detached);
        check(deskHeld==null&&hudHeld==null,"已清除的旧窗口不能重新打开核对");
        Apply(Seen(0,third),false,false);OpenHeld(true,detached);
        check(deskHeld==null&&hudHeld==null,"不同批次的旧按钮不会打开新清单");
        OpenHeld(false,PendingHeld!);
        run.Bag.Add(new Goods(third.name,third.type,id:third.id){Layers=8});
        db.Save();var changed=JsonSerializer.Serialize(run.Bag);
        tap("确认补入");
        check(JsonSerializer.Serialize(run.Bag)==changed,"核对后已在另一处补齐的项目不重复写入");
        tap("返回藏品");
        var words=new[]{"《杜林地上环游记》","《旧高卢地名源流考》","被撬开的道具箱-γ","古旧乐谱残章-β","罗德岛战术电台-α","维多利亚“废铁”勋章",
                         "游戏室管理员权限卡-γ","Miss.Christine摸摸券-α","神音海螺-β"};
        var items=words.Select(PickName).ToArray();
        check(items.All(x=>HeldReader.Resolve(x.name)?.id==x.id),"长名称、专名与三种品级逐项对应");
        Apply(Seen(5,items),true,true);
        paint("long",950,580);tap("返回藏品");paint("pending",950,580);
        check(JsonSerializer.Serialize(run.Bag)==changed,"只浏览长名称和待辨提示不会改动原清单");
        var named=all.Select(i=>(i,hit:HeldReader.Resolve(i.name))).ToArray();
        check(named.All(x=>x.hit==null||x.hit.id==x.i.id),"本主题完整名称没有错指另一件");
        check(named.Count(x=>x.hit!=null)==293&&named.Where(x=>x.hit==null).All(x=>all.Any(p=>p.name==x.i.name+"-α")),
            "311 个标题中 293 个唯一，18 个等级系列不猜品级");
    }
}
