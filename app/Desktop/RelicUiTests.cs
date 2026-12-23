using Bento.Strategy;
using Meal=Tide.LunchCoach;
namespace Tide;

public sealed partial class Shell
{
    string EvidenceText(string uid)
    {
        var root=(FrameworkElement)Content;
        root.UpdateLayout();
        string? Find(DependencyObject node){
            if(node is TextBlock label&&label.Uid==uid)return label.Text;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
                if(Find(VisualTreeHelper.GetChild(node,i)) is {} text)return text;
            return null;
        }
        return Find(root)??"";
    }
    void VerifyRelicDesk(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap,Func<string,TextBox> edit)
    {
        if(!testing||!example)throw new InvalidOperationException("隔离预览");
        run.Bag.Clear();run.Roster.Clear();run.Team.Clear();run.Elite.Clear();run.Cabinet=null;
        run.GoldOverride=10;run.Difficulty=15;run.HudStats["希望"]="7/12";run.CoachTicket="";
        run.HudStats["目标生命值"]="7/8";Meal.Edit(run).ReserveGold=2;
        foreach(var name in new[]{"黍","泥岩","伊内丝","克洛丝"}){
            run.Roster.Add(name);run.Elite[name]=Tide.BossGuide.Actors[name].stars>3?2:1;
        }
        run.Team.AddRange(new[]{"黍","伊内丝","克洛丝"});
        void Shot(string key,int w=1366,int h=768)=>page("relic-"+key,w,h);
        void Press(string name)=>tap("藏品 · "+name);
        void Fill(string name,string value)=>edit("藏品 · "+name).Text=value;
        string title="按名称、职业或效果查找";
        var plate=RelicBridge.Here.Single(b=>b.Name=="铁卫-整固");
        var cup=RelicBridge.Here.Single(b=>b.Name=="金酒之杯");
        var sample=Catalog.Items.Where(i=>i.id==plate.Id||i.id==cup.Id).ToArray();
        reading=new Reading(null,null,false,"演练",Array.Empty<Box>(),sample,run.Floor);
        string prior=JsonSerializer.Serialize(run);
        if(Meal.Theme is >=3 and <=6){
            var source=CatalogIcons.Read(Meal.Theme);
            ok(source.Awaiting==0&&source.Missing.Length==0,"四主题近似图案都已具备对照");
            var missing=RelicBridge.Here.Where(x=>GradeMap.Root(x.Id)==x.Id&&!source.Ids.Contains(x.Id)).ToArray();
            ok(missing.All(x=>Catalog.Items.Any(y=>y.id==x.Id)),"退回文字核对 "+string.Join("、",missing.Select(x=>x.Id)));
            var icon=Bento.Kitchen.IconLibrary.LocalImage(Path.Combine(CatalogIcons.Folder(Meal.Theme),cup.Id+".png"))!;
            int size=Meal.Theme==6?121:81;
            var draw=new DrawingVisual();
            double ratio=size/(double)Math.Max(icon.PixelWidth,icon.PixelHeight);
            double iw=icon.PixelWidth*ratio,ih=icon.PixelHeight*ratio;
            using(var ctx=draw.RenderOpen()){
                ctx.DrawRectangle(Brushes.DarkSlateGray,null,new Rect(0,0,1280,720));
                ctx.DrawImage(icon,new Rect(640-iw/2,360-ih/2,iw,ih));
            }
            var pic=new System.Windows.Media.Imaging.RenderTargetBitmap(1280,720,96,96,PixelFormats.Pbgra32);
            pic.Render(draw);pic.Freeze();
            var matched=source.Find(pic,new(.5,.5));
            ok(matched?.Id==cup.Id,"悬停图标比对 · "+source.Count+" 个可比较特征");
            var sampleRead=new Reading(null,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),1,1280,720);
            lastImage=null;
            var series=RelicBridge.Here.First(g=>GradeMap.Shared(g.Id));
            var family=new Bento.Kitchen.IconCandidate(series.Id,new(.5,.5),1,24);
            MergeIcon(sampleRead,family,20);
            var uncertain=MergeIcon(sampleRead,family,130);
            ok(uncertain.Hovered!=null&&uncertain.Goods.Length==0&&uncertain.Message.Contains("品级待核"),"共图只认系列，不报具体等级");
            var typed=Catalog.Items.First(i=>i.id==series.Id+"_a");
            ok(MergeIcon(sampleRead with{Goods=new[]{typed}},family,160).Hovered==null,"同系列明确文字优先");
            var visible=VisibleRelics(uncertain,130);
            ok(visible.Length==4&&visible.All(id=>GradeMap.Root(id)==series.Id),"系列候选覆盖四个品级");
            ok(VisibleRelics(uncertain,4330).Length==0&&VisibleRelics(uncertain,50).Length==0,"系列候选不跨采集间隔或倒序时钟");
            var popup=new[]{new Box(series.Name,231,160,90,28),new Box(typed.name,821,220,90,28)};
            var mixed=sampleRead with{Goods=RelicBridge.Names(popup.Select(w=>w.text)),Words=popup};
            ok(VisibleRelics(mixed,180).SequenceEqual(new[]{typed.id}),"同时出现系列和完整后缀时优先完整文字");
            var savedFrame=reading;
            reading=uncertain with{IconTime=Environment.TickCount64};
            ok(!PreviewFamily(reading with{Ambiguous=true})&&!PreviewFamily(reading with{Event="事件"}),"关卡冲突与事件不切换藏品页");
            ok(PreviewFamily(reading),"手动读取共图后直接核对品级");
            ok(pantryLog.Seen.Length==4&&pantryLog.Selection.Count==0,"品级待核时不列入比较");
            Press("筛选2");Press("系列 "+series.Id);Shot("series",1056,680);
            Press("核对品级 "+typed.id);
            ok(pantryLog.Key==typed.id&&pantryLog.Selection.Count==0&&JsonSerializer.Serialize(run)==prior,"手选品级只作本次预览");
            Press("加入比较");
            ok(pantryLog.Selection.Single().Candidate.Item.Id==typed.id&&JsonSerializer.Serialize(run)==prior,"按手选品级加入比较，背包与余额不变");
            pantryLog.Selection.Clear();reading=savedFrame;
            lastImage=null;
            ok(MergeIcon(sampleRead,matched,200).Goods.Length==0,"初帧不提示");
            var stable=MergeIcon(sampleRead,matched,900);
            ok(stable.Goods.Length==1&&stable.Goods[0].id==cup.Id,"两帧同图标");
            ok(VisibleRelics(stable,950).SequenceEqual(new[]{cup.Id})&&VisibleRelics(stable,5100).Length==0,"过期单图标不进入藏品页");
            ok(VisibleRelics(stable with{Goods=sample},5100).SequenceEqual(new[]{plate.Id}),"清除旧图标时不丢同时存在的文字");
            var canvas=new Canvas{Width=1600,Height=900};
            ResetItem();
            TrackItem(stable,800,450,1000,canvas);TrackItem(stable,800,450,1849,canvas);
            ok(canvas.Children.Count==0,"悬停不足");
            TrackItem(stable,800,450,1850,canvas);
            ok(canvas.Children.Count==1&&JsonSerializer.Serialize(run)==prior,"悬停提示不写记录");
            TrackItem(stable,800,450,7000,canvas);
            ok(canvas.Children.Count==0,"过期图标已撤销");
            ok(MergeIcon(sampleRead,matched,8201).Goods.Length==0,"跨暂停不复用");
            nextIconFollowup=0;
            ok(HoverCadence(8202,true,1900)==460&&HoverCadence(8802,true,1900)==1900,"仅加快首帧后的独立复核");
            ok(MergeIcon(sampleRead with {Event="事件"},matched,8600).Goods.Length==0&&
                MergeIcon(sampleRead,matched,9000).Goods.Length==0,"遇到事件后重新等两帧");
            ok(MergeIcon(sampleRead with {Ambiguous=true},matched,9500).Goods.Length==0&&
                MergeIcon(sampleRead,matched,9700).Goods.Length==0,"歧义画面切断图标确认");
            ok(MergeIcon(sampleRead,matched,9700).Goods.Length==0&&MergeIcon(sampleRead,matched,10000).Goods.Length==0,
                "相同时间戳不能补作独立一帧");
            nextIconFollowup=0;
            lastImage=null;
        }
        if(Catalog.Sui){
            var zone=RelicBridge.Here.Single(x=>x.ExitZone);
            OpenRelic(false,zone);Shot("exit",1130,720);
            Press("试算前后");Press("设置战斗条件");Fill("当前部署费用","99");Press("敌人在蓝点周围 12 格");Press("计算");
            ok(JsonSerializer.Serialize(run)==prior,"驮垒的费用和敌人位置只用于当前试算");
            Shot("exit-bench",1390,1050);
        }
        var payout=RelicBridge.Here.First(q=>RelicEconomy.Read(q)?.Gold>0);
        OpenRelic(false,payout);Shot("resource",1110,720);
        ok(RelicGlimpse(payout).Contains("免费取得试算")&&RelicGlimpse(payout).Contains("源石锭")&&
            JsonSerializer.Serialize(run)==prior,"免费取得时展示预计收益，不更改当前余额");
        OpenRelic(false,plate);
        ok(currentPage==LunchIndex&&lunchTab==5&&pantryLog.Seen.Length==2,"当前主题的画面候选");
        Shot("start");Shot("small",990,600);
        bool Art(string id)=>ThemeElements<Grid>((FrameworkElement)Content).Any(v=>v.Uid=="图鉴 · "+id&&v.ActualWidth>=26&&v.ActualHeight>=26);
        ok(Art("藏品 "+plate.Id)&&Art("干员 黍"),"谁能用并排显示当期藏品与匹配干员");
        var matches=RelicBridge.Here.Select(i=>PickArt.Relic(i,34)).ToList();
        int availableArt=matches.Count(v=>ThemeElements<Image>(v).Any());
        ok(availableArt==matches.Count,"本主题藏品图与系列共图可用 "+availableArt);
        ok(!ThemeElements<Image>(PickArt.Face("测试未知干员")).Any()&&!ThemeElements<Image>(PickArt.Relic(plate with{Id="../x"})).Any(),"未知干员和非法条目不猜图");
        ok(!ThemeElements<Border>(PickArt.Face("黍",40,9)).Any(t=>t.Uid.StartsWith("技能位")),"超出范围不报技能");
        if(Meal.Theme==3){
            var profiles=Meal.People.Value.Values.Select(p=>PickArt.Face(p.name)).ToArray();
            int shown=profiles.Count(z=>ThemeElements<Image>(z).Any());
            ok(profiles.Length==Meal.People.Value.Count,"干员名牌 "+profiles.Length+" 张，实际头像 "+shown+" 张");
            var original=PickArt.Face("阿米娅");
            var guard=PickArt.Face("近卫阿米娅");
            if(ThemeElements<Image>(original).FirstOrDefault() is {} one&&ThemeElements<Image>(guard).FirstOrDefault() is {} two)
                ok(one.Source!=two.Source,"两种阿米娅不共用头像");
        }
        Press("掉落与商店");Press("全图鉴梯度");
        int available=RelicBridge.Here.Count(x=>!x.Initial);
        ok(EvidenceText("藏品 · 梯度范围").Trim()=="1–8 / "+available,"全图鉴按本主题排除初始物");
        Shot("rank",1310,840);Shot("rank-small",990,600);
        if(Meal.Theme is 3 or 4){
            string field="关键战前预计通过的紧急数";
            Fill(field,"3");Press("决战试算");
            ok(edit("藏品 · "+field).Text=="3"&&JsonSerializer.Serialize(run)==prior,"决战假设仅留在本次比较");
            Shot("outlook",1270,816);
            Fill(field,"0");Press("均衡试算");
            ok(edit("藏品 · "+field).Text=="0"&&JsonSerializer.Serialize(run)==prior,"零紧急数不写进度");
            Press("取消路线试算");
            ok(edit("藏品 · "+field).Text==""&&JsonSerializer.Serialize(run)==prior,"清空对照回到原梯度");
        }
        Press("下一页");
        ok(EvidenceText("藏品 · 梯度范围").StartsWith("9–16 / "),"梯度分页");
        Press("上一页");Press("梯度 待核");Press("梯度 全部");
        Fill("招募还差的希望","2");Press("按希望缺口试算");
        ok(EvidenceText("藏品 · 梯度试算说明").Contains("还差 2 希望"),"图鉴希望缺口试算");
        Press("本次比较");Press("条目 "+plate.Id);Press("免费掉落");
        ok(!string.IsNullOrEmpty(EvidenceText("藏品 · 本组梯度 "+plate.Id))&&pantryLog.Selection.Count==1,"本次比较展示候选梯度");
        Press("重置希望缺口");Press("全图鉴梯度");Press("本次比较");
        ok(EvidenceText("藏品 · 梯度试算说明")==""&&pantryLog.Selection.Single().Candidate.Item.Id==plate.Id&&JsonSerializer.Serialize(run)==prior,
            "切换梯度不新增候选、不写持有或资源");
        long lastRevision=pantryLog.Revision;
        pantryHud.Bind(run);
        pantryHud.Inspect(cup.Id,true);
        pantryHud.Selection.Add(new TeamRelics.Offer(new Owned(cup),3));
        Press("清空本组候选");
        ok(!pantryLog.Selection.Any()&&!pantryHud.Selection.Any()&&!pantryHud.FromShop(cup.Id)&&pantryLog.Revision!=lastRevision&&
            JsonSerializer.Serialize(run)==prior,"离店同步清除两个窗口候选，拒绝旧回执");
        OpenRelic(false,plate);
        Press("展开全体");Press("加入比较");Fill(title,"金酒之杯");
        Press("条目 "+cup.Id);Fill("商店价格","9");Press("标价比较");
        ok(pantryLog.Selection.Count==2&&JsonSerializer.Serialize(run)==prior,"切换预览、比较与价格不改持有");
        Press("前置 "+cup.Id);
        var offer=RelicBridge.View(run).Choose(pantryLog.Selection.ToArray());
        ok(offer.Single(x=>x.Entry.Candidate.Item.Id==cup.Id) is{Immediate:false,Entry.RequiredForGoal:true},"必要前置不动用预留");
        Press("前置 "+cup.Id);
        ok(EvidenceText("藏品 · 本组梯度 "+cup.Id).StartsWith("暂缓"),"标价高于可支出余额时不能按免费推荐");
        Shot("shop");Press("谁能用");Press("确认已获得");
        Press("掉落与商店");Press("全图鉴梯度");
        ok(EvidenceText("藏品 · 梯度范围").Trim()=="1–8 / "+(available-1),"确认后图鉴去掉已持有项");
        Press("谁能用");
        ok(RelicBridge.View(run).Held.Single().Item.Id==cup.Id&&run.GoldOverride==10,"仅明示确认，未自动扣锭");
        Press("主力 黍");ok(run.Cabinet?.Main.Single()=="黍","出战主力");
        Press("干员反查");Press("干员 黍");Shot("find");
        ok(Art("干员 黍")&&Art("藏品 "+cup.Id),"反查中可见干员与已持有图");
        Shot("find-compact",990,600);
        Press("总面板");Press("按练度填面板");Shot("growth",1340,880);
        Fill("精英 0–2","2");Fill("等级","90");Fill("信赖 %","100");Fill("潜能 1–6","4");
        Fill("携带技能","3");Fill("技能等级 1–10","10");Press("带入基础属性");
        ok(edit("藏品 · 生命上限").Text=="3413","黍满级高潜，无模组");
        Fill("敌防御","800");Fill("敌攻击","2600");Press("受击类型");Press("计算");Press("保存面板");
        ok(run.Cabinet!.Saved("黍")?.Body is {Slot:3,Hp:3413,Incoming:Element.Physical},"练度可持久并保留触发说明");
        Shot("bench",1366,895);
        Fill("技能序号 1–3","1");Press("保存面板");
        ok(run.Cabinet.Saved("黍") is {Build:"",Grade:null,Body.Slot:1},"切换技能后不沿用旧练度说明");
        Fill("技能序号 1–3","3");Press("保存面板");
        OpenRelic(false,plate);
        Press("试算前后");Press("计算");Shot("impact",1400,1020);
        Press("谁能用");Press("确认已获得");
        ok(RelicBridge.View(run).Held.Length==2,"另加一件");
        RememberLunch(new("招募列表",new[]{"维什戴尔","令"},false));
        tap("参谋 · 招募");tap("参谋 · 采用此券");
        ok(run.Bag.Count==2&&!run.Roster.Contains("维什戴尔"),"未招候选不写队伍");
        var choices=Meal.Compare(run,Meal.Diagnose(run,Meal.Target(run)),lunchQuote);
        ok(choices.Options.Length==2&&choices.Options.All(x=>x.Impact!=null),"券面采用同一排序");
        if(choices.Options[0].Impact!.Effect!=null)tap("参谋 · 藏品 "+choices.Options[0].Name);
        Shot("draft");
        ok(Art("干员 "+choices.Options[0].Name),"券面首位建议与头像一致");
        Shot("draft-tall",1450,980);
        if(choices.Options[0].Impact?.Effect?.Items.Length>0){
            tap("参谋 · 藏品 "+choices.Options[0].Name);
            tap("参谋 · 藏品 "+choices.Options[0].Name);
            ok(Art("藏品 "+cup.Id),"藏品影响折叠及重开后仍显示实际收益来源");
        }
        tap("参谋 · 藏品");Press("换出");
        ok(!RelicBridge.View(run).Has(plate),"去掉持有效果");
        var history=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(run))!;
        ok(history.Cabinet?.Saved("黍")?.Body?.Hp==3413&&RelicBridge.View(history).Held.Length==1,"存档往返");
        if(Meal.Theme==6){
            var gift=RelicBridge.Here.Single(x=>x.Name=="幸运饼干");
            OpenRelic(false,gift);Press("确认已获得");Press("归属 黍");Press("归属 伊内丝");Press("归属 泥岩");
            var persisted=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(run))!;
            ok(RelicBridge.View(persisted).Held.Single(x=>x.Item.Id==gift.Id).Owners.SequenceEqual(new[]{"黍","伊内丝"}),"每次实际归属最多两人");
            Shot("assigned");Press("归属 黍");Press("换出");Press("确认已获得");
            ok(!RelicBridge.View(run).Held.Single(x=>x.Item.Id==gift.Id).Owners.Any(),"重新取得不沿用原归属");
            Press("换出");
        }
        if(Catalog.Sui){
            var snack=RelicBridge.Here.Single(x=>x.Id=="rogue_5_relic_fight_13");
            string saved=JsonSerializer.Serialize(run);
            pantryLog.Who="黍";OpenRelic(false,snack);Press("试算前后");
            Fill("技能序号 1–3","1");Press("设置战斗条件");
            Fill("首开还差技力","20");Fill("原回速 / 秒","1");Fill("目标秒数（可空）","12");
            Press("计算");ok(EvidenceText("藏品 · 首开待核")!="","未确认部署先显示待核");
            Press("首开部署");Press("首开条件");Press("全队手动开技");
            Press("计算");ok(EvidenceText("藏品 · 首开对照")=="","手动开过技能不报回技时间");
            Press("全队手动开技");Press("计算");
            ok(EvidenceText("藏品 · 首开对照").Contains("20 → 10 秒"),"确认出战与自动回技后对照时间");
            Shot("sp-first",1390,990);
            Press("首开条件");
            ok(EvidenceText("藏品 · 首开对照")=="","修改锁技条件后清除旧结果");
            Press("计算");ok(EvidenceText("藏品 · 首开待核")!=""&&JsonSerializer.Serialize(run)==saved,"首开条件不保存也不改藏品");
        }
        Demo();Shot("dock");tap("本局参谋");tap("参谋 · 藏品");Shot("hud");
        var sameBag=JsonSerializer.Serialize(run.Bag);
        OpenRelic(true,plate);Press("掉落与商店");Press("全图鉴梯度");
        Shot("hud-rank",1366,768);Press("下一页");Press("上一页");Press("本次比较");
        ok(!pantryHud.Selection.Any()&&JsonSerializer.Serialize(run.Bag)==sameBag,"Tab 浏览梯度不写候选和持有");
        Press("谁能用");
        var oldRead=reading;var oldKey=pantryHud.Key;
        var shared=RelicBridge.Here.First(q=>GradeMap.Shared(q.Id));
        var iconSample=new Bento.Kitchen.IconCandidate(shared.Id,new(.5,.5),0,20);
        var oldBag=JsonSerializer.Serialize(run.Bag);
        reading=new Reading(null,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),1,1280,720)
            {Hovered=iconSample,IconTime=Environment.TickCount64};
        OpenRelic(true);Shot("hud-series",1366,768);
        ok(pantryHud.Seen.Length==4&&pantryHud.Key==shared.Id&&JsonSerializer.Serialize(run.Bag)==oldBag,
            "Tab 浮栏优先打开本次共图品级候选，不记入背包");
        reading=oldRead;pantryHud.Key=oldKey;
        ok(mode=="参谋"&&lunchTab==5,"Tab 浮栏进入藏品");
        tap("参谋 · 招募");Shot("hud-ticket");
        tap("参谋 · 返回地图");ok(mode=="地图","回到游戏地图");
        OpenHome();
    }
}
