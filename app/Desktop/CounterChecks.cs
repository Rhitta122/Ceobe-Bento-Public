using Bento.Strategy;
using System.Globalization;
namespace Tide;
public sealed partial class Shell {
    void CheckCounter(Action<bool,string> ok,Action<string,int,int> shot,Action<string> click){
        if(!testing||!example)throw new InvalidOperationException("隔离验收");
        db.NewRun();ResetSami();ResetStory();ResetGarden();undo.Clear();Nav(2);
        var full=Catalog.Items.Where(i=>i.type=="收藏品").Select(i=>(item:i,read:HeldReader.Resolve(i.name))).ToArray();
        ok(full.Length>100&&full.All(z=>z.read==null||z.read.id==z.item.id),"完整名不串号 "+full.Count(z=>z.read!=null)+"/"+full.Length+"，无法唯一确认的系列留空");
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
        string before=JsonSerializer.Serialize(run);
        var noCost=panel with{Rows=new[]{panel.Rows[1] with{Price=null},panel.Rows[2] with{Sold=true}}};
        var live=new MarketFrame(run,Catalog.Topic,noCost,false);
        int branch=LunchCoach.Theme;
        ok(MarketDecision(live,QuoteShop(noCost)).First==null&&!CanClaim(panel,branch)&&
            !CanClaim(noCost with{Rows=new[]{noCost.Rows[0],noCost.Rows[0]}},branch)&&
            !CanClaim(noCost with{Short=true},branch)&&!CanClaim(noCost with{Detail=true},branch)&&
            !CanClaim(noCost with{ButtonUnknown=true},branch),"赴战前、漏价、重名、余额不足、确认弹窗均不当成已降价");
        if(branch is 3 or 4){
            Apply(marketRead with{Shop=noCost},false,false);Demo();click("查看购买建议");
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
                Apply(marketRead with{Shop=free},false,false);Demo();click("查看购买建议");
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
        Apply(marketRead,false,false);
        ok(hudMarket is {} same&&same.Quote.Money==7&&same.Quote.Rows[1].Price==4&&
            same.Panel.Money==24&&same.Panel.Rows[1].Price==14,"重复帧保留手填，原始读数不变");
        var second=marketRead with{Shop=panel with{Money=10,Rows=new[]{panel.Rows[2]}}};
        Apply(second,false,false);shot("refresh",1600,900);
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
        Apply(marketRead with{Shop=single},false,false);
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
