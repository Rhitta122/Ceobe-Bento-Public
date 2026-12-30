using static Tide.EndingBook;
namespace Tide;
public sealed partial class Shell {
    void CheckEndings(Action<bool,string> check,Action<string,int,int> page,Action<string> tap){
        Reading Word(params string[] words)=>new(null,null,false,"",words.Select(w=>new Box(w,55,385,128,33)).ToArray(),Array.Empty<Item>(),0,1280,720);
        var r=new Run();
        check(All.Length==(Catalog.Sami||Catalog.Topic=="blackflow"?4:5),"各主题结局数量");
        check(EndingRoute.Selected(r).Length==0&&EndingWatch.Detect(r,Word("希望","领取奖励"))==null,"开局无强制选择");
        (string signal,int id)[] official=Catalog.Sami?new[]{("搜索营地",2),("征求凛视的意见",3),("听取凛视的意见",3)}:
            Catalog.Sarkaz?new[]{("用构想补足缺陷",3),("终曲合声",5)}:
            Catalog.Sui?new[]{("“小磨唧”",5),("触碰卷轴",4)}:new[]{("尝试探索树的源头",3)};
        foreach(var (signal,id) in official){
            var freshRun=new Run{Floor=3};EndingRoute.Set(freshRun,new[]{id});
            string beforeWord=JsonSerializer.Serialize(freshRun);
            var found=EndingWatch.Detect(freshRun,Word(signal));
            check(found is {Specific:true}&&found.Options.Contains(id)&&JsonSerializer.Serialize(freshRun)==beforeWord&&
                EndingWatch.Detect(freshRun,Word(signal,"收藏品图鉴"))==null,"国服选项和图鉴分开，只提示 "+signal);
        }
        var fresh=new Run();
        string exclusive=Catalog.Sami?"路网":Catalog.Sui?"云与漆":Catalog.Sarkaz?"先知长角":"怦然信标";
        var before=EndingRoute.Possessions(fresh);
        _=EndingWatch.Detect(fresh,Word(exclusive));
        check(!EndingRoute.SyncConfirmed(fresh,before)&&!EndingRoute.Active(fresh),"只看见信物不会改变选择");
        fresh.Bag.Add(new(exclusive,"收藏品"));
        check(EndingRoute.SyncConfirmed(fresh,before)&&EndingRoute.Selected(fresh).SequenceEqual(new[]{3}),"新确认信物后自动跟进");
        EndingRoute.Set(fresh,Array.Empty<int>(),true);
        check(!EndingRoute.SyncConfirmed(fresh,before)&&EndingRoute.Selected(fresh).Length==0,"仅提醒不会自动跟进");
        if(!Catalog.Sami){
            var manual=new Run();int step=Catalog.Sui?1:0;
            EndingRoute.Mark(manual,All[2],step,3);
            check(EndingRoute.Block(manual,All[3])!="","已提交的互斥分支");
            EndingRoute.Mark(manual,All[2],step,3);
            check(EndingRoute.Block(manual,All[3])=="","撤回错误提交可再改线");
        }
        foreach(var b in All){
            check(b.Unlock.Length>0&&b.Steps.All(v=>v.Advice.Length>0),"前置与任务 "+b.Title);
            EndingRoute.Set(r,new[]{b.Id});
            for(int i=0;i<b.Steps.Length;i++){
                string signal=b.Steps[i].Signals.Split('|').FirstOrDefault(x=>x.Length>=3)??"";
                if(signal!=""){
                    int old=EndingRoute.Progress(r,b);
                    var hit=EndingWatch.Detect(r,Word(signal));
                    check(hit!=null&&hit.Options.Contains(b.Id)&&EndingRoute.Progress(r,b)==old,"事件只提示 "+signal);
                }
                EndingRoute.Mark(r,b,i,2);
                check(EndingRoute.Progress(r,b)==i+1,"确认 "+b.Title+" "+i);
            }
            EndingRoute.Mark(r,b,0,2);
            check(EndingRoute.Progress(r,b)==0,"重新核对 "+b.Title);
        }
        int[] chain=Catalog.Sami?new[]{2,3,4}:Catalog.Sarkaz?new[]{2,3,5}:Catalog.Sui?new[]{2,4,5}:new[]{2,4};
        EndingRoute.Set(r,chain);
        EndingRoute.Set(r,new[]{1,2});
        check(EndingRoute.Selected(r).SequenceEqual(chain),"一二互斥");
        if(!Catalog.Sami){
            EndingRoute.Set(r,new[]{3,4});
            check(EndingRoute.Selected(r).SequenceEqual(chain),"三四互斥");
        }
        var restored=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(r))!;
        check(EndingRoute.Selected(restored).SequenceEqual(chain),"保存与恢复连打");
        r.Ending!.Topic="foreign";
        check(!EndingRoute.Active(r),"隔离主题");
        r=new Run{Floor=4};
        if(Catalog.Sami){
            EndingRoute.Set(r,chain);
            check(EndingWatch.Detect(r,Word("获得空无","获得伤痕","坍缩值+4"))?.Options.Contains(2)==true,"失与得选项联合核对");
            var fixture=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","words"));
            if(File.Exists(Path.Combine(fixture,"BV1oXYQzCEUR-4640.json"))){
                foreach(int sec in new[]{4640,4648,4649,4650}){
                    var file=Path.Combine(fixture,"BV1oXYQzCEUR-"+sec+".json");
                    var words=JsonSerializer.Deserialize<Box[]>(File.ReadAllText(file))!;
                    var signal=EndingWatch.Detect(r,Word() with{Words=words,Floor=5});
                    check((sec<4649?signal?.Specific!=true:signal is {Specific:true}&&signal.Options.Contains(2))
                        &&EndingRoute.Progress(r,All[1])==0,"原录像 OCR 仅戴盔选项提示 "+sec);
                }
            }
            var map=new Board{template="sami",ok=true,auto=true,floor=4,nodes=new(){
                new(){x=.1,y=.5,current=true,col=0,type="作战"},new(){x=.4,y=.8,col=1,row=1,type="紧急作战"},
                new(){x=.7,y=.8,col=2,row=1,type="命运所指"},new(){x=.4,y=.2,col=1,type="诡意行商"},
                new(){x=.7,y=.2,col=2,type="安全的角落"}},edges=new(){new[]{0,1},new[]{1,2},new[]{0,3},new[]{3,4}}};
            var diverse=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(map))!;
            diverse.nodes[1].type=diverse.nodes[2].type=diverse.nodes[3].type="失与得";
            diverse.nodes[4].type="先行一步";
            check(SamiRoute.Solve(diverse,r,new MemoryReport(),0,0,0).Main?.First==3,"第四层优先覆盖两条前置");
            EndingRoute.Mark(r,All[2],0,3);
            check(SamiRoute.Solve(map,r,new MemoryReport(),0,0,0).Main?.First==1,"路网下一层走底路");
            var read=Word() with{Map=map};
            check(EndingWatch.Detect(r,read)?.Label.Contains("悲观者囚笼")==true,"识别紧急接命运");
            map.edges.Add(new[]{1,3});
            check(EndingWatch.Detect(r,read)?.Label.Contains("悲观者囚笼")!=true,"有纵线不认底路");
            map.edges.RemoveAt(4);map.rewrite=true;
            check(EndingWatch.Detect(r,read)==null,"改写画面排除");
            r.Bag.Add(new("视界邀约","收藏品"));
            check(!EndingRoute.Wants(r,5).Contains("不期而遇")&&EndingRoute.Wants(r,6).Contains("不期而遇"),"三接四延后至六层");
            check(EndingWatch.Detect(r,Word("变化","出示视界邀约"))!.Label.Contains("别提前"),"提前取流质警示");
            check(EndingWatch.Detect(new Run(),Word("变化"))==null,"单独变化不足为据");
        }else if(Catalog.Sui){
            EndingRoute.Set(r,chain);
            check(!EndingRoute.Wants(r,9).Contains("故肆"),"二五先留锭");
            var demo=GardenExample(3);
            r.Take(demo);
            int buy=demo.nodes.FindIndex(n=>n.type=="易与");
            var best=GardenPlan.Best(r,demo).FirstOrDefault();
            check(best!=null&&best.First==buy&&best.Why.Contains(All[3].Title),"残识从已点亮的路前往易与");
            GardenData.Info(r).OverLife=5;
            check(EndingRoute.Garden(r,demo,buy)==null,"生命不足时不为长盒绕路");
            check(EndingWatch.Detect(r,Word("点墨生器"))?.Label.Contains("先换隐蝶墨")==true,"点睛前保留买墨资金");
            r.Bag.Add(new("隐蝶墨","收藏品"));
            check(EndingRoute.Wants(r,9).Contains("故肆"),"有墨后再选点睛");
        }else if(Catalog.Sarkaz){
            EndingRoute.Set(r,chain);
            check(r.Sarkaz!.Second&&r.Sarkaz.Third&&!r.Sarkaz.Fourth&&r.Sarkaz.Fifth,"路线目标同步");
            var demo=StorySample();
            r.Sarkaz.Life=5;
            check(SarkazRoute.Find(r,demo,1).Best?.First.Index==4,"萨卡兹优先直达方盒机会");
            r.Bag.Add(new("先知长角","收藏品"));
            check(!EndingRoute.Wants(r,4).Contains("失与得")&&EndingRoute.Wants(r,9).Contains("命运所指"),"真相与断章");
            check(EndingWatch.Detect(r,Word("一片莲瓣"))?.Label.Contains("冲突")==true,"方盒后不误导取莲瓣");
        }else{
            r.Floor=2;EndingRoute.Set(r,chain);
            var b=new Board{floor=2,ok=true,nodes=new(){new(){current=true},new(){type="险路尽头",col=1},new(){type="诡意行商",col=2}},edges=new(){new[]{0,2}}};
            check(EndingRoute.Flow(r,b).Contains("诡意行商"),"不跨断路");
            b.edges.Add(new[]{0,1});
            check(EndingRoute.Flow(r,b).Contains("险路尽头"),"二层救人优先");
            r.GoldOverride=5;
            check(!EndingRoute.Flow(r,b).Contains("险路尽头"),"不足十锭不推荐救人");
            {
                var spent=new Run{Floor=5,GoldOverride=18};
                EndingRoute.Set(spent,new[]{4});
                var point=new Board{floor=5,ok=true,source="窗口识别",nodes=new(){
                    new(){type="命运所指",current=true},new(){type="羽瞰点",col=1},new(){type="险路恶敌",col=2}},
                    edges=new(){new[]{0,1},new[]{1,2}}};
                spent.Log("核验当前格",point);
                spent.HudStats["行动力"]="0";
                string cue0=EndingRoute.Flow(spent,point);
                check(cue0.Contains("行动力为 0")&&cue0.Contains("追猎")&&cue0.Contains("不能预支"),"归零先办本格，不借羽瞰点下一步");
                var next=new ForestMarketHints.Context(18,0,1,Array.Empty<string>(),ForestMarketHints.Goal.Fight,true,false,false);
                var ask=ForestMarketHints.ForRun(spent,"标准引擎","加工品",2,next);
                check(ask.Choice==ForestMarketHints.Verdict.Verify&&ask.Why.Contains("行动力"),"归零不按原先确认的可达去买引擎");
                var prior=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(point))!;
                prior.source="构型预览";
                check(!LunchCoach.PursuitHere(spent,prior),"预览不能触发本局追猎提醒");
                spent.HudStats["行动力"]="1";
                check(!LunchCoach.PursuitHere(spent,point)&&ForestMarketHints.TravelHold(spent)=="","尚有最后一步时不要提前停走");
                spent.HudStats["行动力"]="0";
                foreach(string label in new[]{"险路尽头","险路恶敌","终点","险路小径"}){
                    point.Here!.type=label;
                    check(!LunchCoach.PursuitHere(spent,point),"已到"+label+"保留离开或当前关选择");
                }
            }
            var only4=new Run{GoldOverride=10};
            EndingRoute.Set(only4,new[]{4});
            foreach(var t in Catalog.Maps.Where(t=>t.floor<=2)){
                var board=Board.Preview(t);board.auto=true;only4.Floor=board.floor;
                board.nodes.Single(n=>n.type=="起点").current=true;
                var ends=board.nodes.Where(n=>n.type=="终点").ToHashSet();
                foreach(var n in ends)n.type="未知";
                check(EndingRoute.ExitHints(board).SetEquals(ends)&&EndingRoute.Flow(only4,board).Contains("出口候选"),
                    "已核对出口构型 "+t.id);
                var hint=EndingWatch.Detect(only4,Word() with{Map=board});
                check(hint is {Specific:false}&&hint.Label.Contains("出口候选")&&ends.All(n=>n.type=="未知"),"只提示不改图 "+t.id);
                foreach(var n in ends)n.type="险路小径";
                check(!EndingRoute.Flow(only4,board).Contains("险路尽头"),"小径不替代尽头 "+t.id);
                foreach(var n in ends)n.type="未知";
                board.edges.RemoveAt(0);
                check(EndingRoute.ExitHints(board).Count==0,"残图不推断 "+t.id);
            }
        }
        // Synthetic words only. Compare the same event with and without a
        // confirmed requirement. Reading a choice must not record its outcome.
        {
            var cue=new Run{Floor=5};
            EndingRoute.Set(cue,Catalog.Sami?new[]{2,3,4}:Catalog.Sui?new[]{2,4,5}:Catalog.Sarkaz?new[]{2,3,5}:new[]{2,3});
            string Show(params string[] visible){
                string pre=JsonSerializer.Serialize(cue);
                var label=EndingWatch.Detect(cue,Word(visible))?.Label??"";
                check(pre==JsonSerializer.Serialize(cue),"提示不写入 "+visible[0]);
                return label;
            }
            void Put(string what)=>cue.Bag.Add(new(what,"收藏品"));
            if(Catalog.Sami){
                check(Show("走过萨米的臂膀").Contains("核头盔"),"先核头盔");
                Put("树痕之盔");
                check(Show("走过萨米的臂膀").Contains("戴上"),"有盔再戴");
                check(Show("维度流质").Contains("别提前"),"选项不是流质");
                Put("维度流质");
                check(Show("维度流质").Contains("永恒之尘"),"流质在手核转线");
                cue.Floor=6;
                check(!Show("维度流质").Contains("别提前"),"六层不提示再等");
            }else if(Catalog.Sui){
                cue.Floor=9;
                check(Show("点墨生器").Contains("希望和锭"),"清零前分别提醒");
                Put("隐蝶墨");cue.Floor=5;
                check(Show("祠堂口").Contains("核墨化残碑"),"有墨仍核碑");
                Put("墨化残碑");
                check(Show("祠堂口").Contains("奉碑"),"有碑仍需奉碑");
                check(Show("触碰卷轴").Contains("沿途"),"入卷与沿途互斥");
                cue.Floor=8;
                check(Show("谋定").Contains("不可撤回"),"阴影前提醒一次性选择");
            }else if(Catalog.Sarkaz){
                check(Show("尾页").Contains("先核"),"尾页先核誓言");
                Put("纯白花瓣");Put("无字地契");
                check(Show("尾页").Contains("解读"),"两件不等于誓言");
                Put("巴别塔誓言");
                check(Show("尾页").Contains("报出"),"有誓言报名讳");
                check(Show("用构想补足缺陷").Contains("2 缕"),"事件费用单独核");
                check(Show("一片莲瓣","一个方盒").Contains("方盒"),"双选同时出现按路线");
                EndingRoute.Set(cue,new[]{2,4,5});
                check(Show("一片莲瓣","一个方盒").Contains("莲瓣"),"切换计划看另一项");
                check(Show("轻舟共渡").Contains("两名对空"),"双莲另核两人");
            }else{
                cue.Floor=4;
                check(Show("未涉足之树","尝试探索树的内部").Contains("内部"),"内部不发信标");
                check(Show("未涉足之树","尝试探索树的内部","尝试探索树的源头").Contains("确认是源头"),"有源头核派人");
                EndingRoute.Mark(cue,All[2],0,4);
                check(Show("未涉足之树").Contains("归队"),"已派不再派");
                Put("怦然信标");
                check(Show("未涉足之树").Contains("已有信标"),"持有信标不再派");
                cue.Floor=5;Put("沙盘β");
                check(Show("好奇心与死").Contains("50"),"单盘先看价");
                Put("沙盘α");
                check(Show("好奇心与死").Contains("不用再付"),"双盘不再定位");
                check(Show("窥视箱中").Contains("不能离开"),"保护前条件");
            }
        }
        r.Done=true;
        check(EndingWatch.Detect(r,Word("木裂前兆","孤注一掷","谋定","窥视箱中"))==null,"结算后不提醒");
        page("home",1366,768);
        EndingRoute.Set(run,Array.Empty<int>());
        foreach(int id in chain){
            var name=All[id-1].Title;
            OpenHome();tap("结局 · "+name);tap("加入路线 · "+name);
        }
        check(SelectedGoals().SequenceEqual(chain),"首页实际选择连打");
        page("route",1366,768);page("narrow",1100,670);
        static IEnumerable<T> ItemsOf<T>(DependencyObject parent) where T:DependencyObject{
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
                var child=VisualTreeHelper.GetChild(parent,i);
                if(child is T match)yield return match;
                foreach(var nested in ItemsOf<T>(child))yield return nested;
            }
        }
        var seals=ItemsOf<Image>((UIElement)Content).Where(img=>img.Uid.StartsWith("结局图 · ")).ToArray();
        check(All.Select(b=>StoryStroke(b.Title)).Distinct().Count()==All.Length&&
            All.All(b=>StoryStroke(b.Title)!=StoryStroke("")&&seals.Any(img=>img.Uid=="结局图 · "+b.Title&&img.Source is DrawingImage)),
            "结局列表有独立图章且没有占位图");
        if(Catalog.Topic=="blackflow"){
            var original=JsonSerializer.Serialize(run);
            var sample=new HashSet<string>();
            var fourth=All.Single(b=>b.Id==4);
            var stepAdvice=fourth.Steps.Single(s=>s.Item=="祭日之契").Advice;
            check(stepAdvice.Contains("自动开技")&&stepAdvice.Contains("一半目标生命上限")&&stepAdvice.Contains("核实"),"灰坑步骤区分自动触发和契约确认");
            check(SunTokens.Single(t=>t.Name=="祭日之契").Effect.Contains("自动开技"),"灰坑图卡同步自动触发");
            string Briefing(string id)=>string.Join(" ",LunchCoach.Diagnose(run,Catalog.Stages.Single(s=>s.id==id)).Tactics);
            var pit=Briefing("ro6_s_1");
            var sun=Briefing("ro6_b_7");
            check(pit.Contains("左边 4 格")&&pit.Contains("不再回费")&&pit.Contains("对空"),"灰坑回费空窗和防守位置");
            check(pit.Contains("不能直接治疗")&&pit.Contains("治疗留给接敌干员"),"灰坑治疗对象指向接敌队友");
            var pitStage=Catalog.Stages.Single(s=>s.id=="ro6_s_1");
            var cover=new Run{Difficulty=16,Floor=4};
            var bare=LunchCoach.Diagnose(cover,pitStage);
            check(bare.Fit.Needs.Single(n=>n.Role==Bento.Strategy.Role.Income).Weight==12&&
                bare.Tactics.Any(t=>t.Contains("先补对空")),"灰坑缺防空不提高回费抓位");
            check(LunchCoach.AddMember(cover,"克洛丝",1),"灰坑对空场景录入");
            var pitNeeds=LunchCoach.Diagnose(cover,pitStage).Fit.Needs;
            check(pitNeeds.Single(n=>n.Role==Bento.Strategy.Role.Income).Weight==24&&
                pitNeeds.Single(n=>n.Role==Bento.Strategy.Role.Air).Weight>24,"灰坑提高回费优先但保留防空");
            check(LunchCoach.Diagnose(cover,pitStage,true).Fit.Needs.Single(n=>n.Role==Bento.Strategy.Role.Income).Weight==12,
                "灰坑仅看编队不预借替补防空");
            check(pit.Contains("正下方")&&pit.Contains("正上方")&&pit.Contains("别等凑齐")&&pit.Contains("冷却"),"灰坑先拦一路，路障冷却时仍可接敌");
            check(!sun.Contains("两只 5 费路障")&&!sun.Contains("棋子"),"灰坑落点不借给熄日");
            {
                var alt=new Run{Floor=5};
                string Grid(bool only=false)=>string.Join(" ",LunchCoach.Diagnose(alt,pitStage,only).Tactics);
                check(!Grid().Contains("天下劫")&&LunchCoach.AddMember(alt,"望",1)&&!Grid().Contains("天下劫"),"无望或精一不提前借第三技能");
                BossGuide.SetRank(alt,"望",2);
                check(Grid().Contains("天下劫")&&Grid().Contains("剩余枚数")&&!Grid(true).Contains("天下劫"),"备选可用棋子和实际编队分开");
                alt.Team.Add("望");
                check(Grid(true).Contains("部署位用完")&&!string.Join(" ",LunchCoach.Diagnose(alt,Catalog.Stages.Single(s=>s.id=="ro6_b_7")).Tactics).Contains("剩余枚数"),"望入队后仅在灰坑给出满员补棋提示");
            }
            check(pit.Contains("240 技力")&&pit.Contains("自动开技")&&!pit.Contains("240 秒"),"灰坑不报固定实秒");
            check(pit.Contains("黯锋助祭被阻挡")&&pit.Contains("5%")&&!pit.Contains("日照形态"),"灰坑阻挡价值不串首领");
            check(sun.Contains("实际掉血")&&sun.Contains("95% 法伤，改用物理")&&sun.Contains("95% 物伤，改用法术"),"熄日信仰与两种减伤方向");
            check(sun.Contains("最后部署的 2")&&sun.Contains("4 个")&&sun.Contains("相邻格")&&sun.Contains("无敌结束"),"熄日标记顺序和留技");
            check(sun.Contains("日蚀时")&&sun.Contains("3% 最大生命")&&sun.Contains("强化后无法阻挡")&&!sun.Contains("240 技力"),"熄日撤换风险仅在对应形态");
            var ember=Catalog.Stages.Single(s=>s.id=="ro6_b_7");
            var urn=new Goods("彩虹瓮","收藏品",id:"rogue_6_relic_legacy_135");
            var grass=new Goods("恋心草","零件",id:"rogue_6_scrap_G_17");
            var pact=new Goods("祭日之契","收藏品",id:"rogue_6_relic_final_8");
            var bothFronts=new Run{Difficulty=16,Floor=6};
            var noGear=LunchCoach.Diagnose(bothFronts,ember);
            string AdviceFor(params Goods[] items){
                var probe=new Run{Difficulty=16,Floor=6,Bag=items.ToList()};
                var untouched=JsonSerializer.Serialize(probe);
                var after=LunchCoach.Diagnose(probe,ember);
                if(JsonSerializer.Serialize(probe)!=untouched)throw new InvalidOperationException("熄日试算改写了本局");
                return string.Join(" ",after.Tactics);
            }
            var withUrn=AdviceFor(urn);
            var withGrass=AdviceFor(grass);
            var combo=AdviceFor(grass,urn,pact);
            check(!noGear.Tactics.Any(t=>t.Contains("彩虹瓮")||t.Contains("恋心草")),"熄日未持有不预借");
            check(withUrn.Contains("敌人进点")&&withUrn.Contains("随机清零一名")&&withUrn.Contains("再部署倒计时")&&
                withUrn.Contains("别故意放怪")&&!withUrn.Contains("恋心草"),"熄日随机刷新不指定");
            check(withUrn.Contains("部署费")&&withUrn.Contains("剩余人数")&&withUrn.Contains("地块")&&!withUrn.Contains("免费回场"),"熄日冷却清零仍核费用位置");
            check(withGrass.Contains("恋心草")&&withGrass.Contains("多扣 1 点目标生命")&&!withGrass.Contains("彩虹瓮"),"熄日战后估价不抵生命");
            check(combo.Contains("先备好第二人")&&combo.Contains("再部署时间 +50%")&&combo.Contains("多扣 1 点")&&
                !withUrn.Contains("先备好第二人")&&!AdviceFor(urn,pact with{used=true}).Contains("先备好第二人"),"熄日持契接替有条件");
            check(AdviceFor(urn with{used=true},grass with{used=true})==AdviceFor(),"熄日已用不套提示");
            check(AdviceFor(urn with{type="零件"},grass with{type="收藏品"})==AdviceFor(),"熄日同名错类拒绝");
            check(AdviceFor(urn with{id=grass.id},grass with{id=urn.id})==AdviceFor(),"熄日标识冲突拒绝");
            check(AdviceFor(urn with{id="",name="“彩虹瓮”"},grass with{id=""})==AdviceFor(urn,grass),"熄日早期无编号手记兼容");
            check(AdviceFor(urn,urn,grass,grass)==AdviceFor(urn,grass),"熄日同名不重复提示或线性外推");
            {
                var port=new Goods("“小格兰法洛”","收藏品",id:"rogue_6_relic_legacy_116");
                var puppet=new Goods("悬丝傀儡","收藏品",id:"rogue_6_relic_legacy_114");
                var doll=new Goods("“童趣玩偶”","收藏品",id:"rogue_6_relic_legacy_115");
                var window=AdviceFor(port);
                check(window.Contains("进点后")&&window.Contains("晕眩 5 秒")&&window.Contains("先守门")&&
                    window.Contains("别为触发效果放怪")&&window.Contains("先补那一路"),"熄日 · 进点控场只作救急");
                check(!window.Contains("悬丝傀儡")&&!window.Contains("童趣玩偶")&&!window.Contains("彩虹瓮"),"熄日 · 没有控伤或刷新不搭售");
                var paired=AdviceFor(port,puppet);
                check(paired.Contains("悬丝傀儡")&&paired.Contains("晕眩、冻结或束缚")&&paired.Contains("持续法伤")&&
                    paired.Contains("别赌首领会被控")&&!paired.Contains("童趣玩偶"),"熄日 · 控制成立才谈傀儡伤害");
                check(AdviceFor(port,doll).Contains("童趣玩偶")&&!AdviceFor(port,doll).Contains("悬丝傀儡"),"熄日 · 玩偶单列");
                var both=AdviceFor(port,doll,puppet);
                check(both.Contains("悬丝傀儡和童趣玩偶")&&!both.Contains("3000")&&both==AdviceFor(doll,puppet,port,port,doll),"熄日 · 两件不推算叠伤或重复窗口");
                check(AdviceFor(puppet,doll)==AdviceFor()&&AdviceFor(port with{used=true},puppet)==AdviceFor(),"熄日 · 缺触发不报进点组合");
                check(AdviceFor(port,puppet with{type="零件"},doll with{id=puppet.id})==window&&
                    AdviceFor(port with{id=doll.id},puppet)==AdviceFor(),"熄日 · 错类和冲突编号都不联动");
                check(AdviceFor(port with{id="",name="小格兰法洛"},puppet with{id=""})==paired,"熄日 · 旧手记可核无引号");
                string help=AdviceFor(grass,pact,port,urn,puppet);
                check(help.Contains("多扣 1 点")&&help.Contains("先备好第二人")&&help.Contains("随机清零一名")&&
                    help.Contains("部署费")&&help.Contains("地块")&&help.Contains("别故意放怪")&&!help.Contains("别为触发效果放怪"),"熄日 · 进点代价、随机刷新和控场分开核对");
                check(AdviceFor(port with{Layers=0},puppet,doll)==AdviceFor()&&
                    AdviceFor(port,puppet with{Layers=-1},doll with{Layers=0})==window,"熄日 · 空层与非法层不报控场或伤害");
                check(!AdviceFor(urn with{Layers=0},grass with{Layers=0}).Contains("多扣 1 点")&&
                    !AdviceFor(urn with{Layers=0},grass with{Layers=0}).Contains("随机清零一名")&&
                    !AdviceFor(urn,pact with{Layers=0}).Contains("先备好第二人"),"熄日 · 空层不预借进点刷新或额外代价");
                var real=new Run{Difficulty=16,Floor=6,Bag=new(){port,puppet,doll}};
                var advice=LunchCoach.Diagnose(real,ember);
                check(advice.Fit.Needs.SequenceEqual(noGear.Fit.Needs)&&advice.Risk==noGear.Risk&&advice.Active.SequenceEqual(noGear.Active),
                    "熄日 · 不把控场作保底或调分");
                check(!LunchCoach.Diagnose(real,pitStage).Tactics.Any(t=>t.Contains("小格兰法洛")),"熄日 · 进点补救不套灰坑");
            }
            bothFronts.Bag.AddRange(new[]{urn,grass});
            var guarded=LunchCoach.Diagnose(bothFronts,ember);
            check(!LunchCoach.Diagnose(bothFronts,pitStage).Tactics.Any(t=>t.Contains("彩虹瓮")||t.Contains("恋心草")),"熄日对照不串灰坑");
            check(guarded.Fit.Needs.SequenceEqual(noGear.Fit.Needs)&&guarded.Risk==noGear.Risk&&guarded.Active.SequenceEqual(noGear.Active),
                "熄日不以漏怪刷新替代接线或调整评分");
            {
                const string defender="斩业星熊";
                var third=LunchCoach.Recovery(defender,3);
                check(third.Contains("未专精最多打 2 名")&&third.Contains("专精后最多打 3 名"),"熄日三技目标分专精");
                check(third.Contains("主动关技后")&&third.Contains("攻击范围内")&&third.Contains("致命伤害")&&
                    third.Contains("11 秒后强制退场"),"熄日三技主动关闭才接致命伤");
                check(!LunchCoach.Recovery(defender,1).Contains("致命伤")&&!LunchCoach.Recovery(defender,2).Contains("致命伤"),
                    "熄日一二技不借三技能");
                string Offer(int? hope,int keep,string text="斩业星熊=3",int rank=1,int fix=0,bool assigned=true,Stage? aim=null)
                {
                    var test=new Run{Floor=6,Difficulty=16,HudStats=new(),Lunch=new LunchSettings{Topic=Catalog.Topic,TeamOnly=false}};
                    if(assigned){test.Roster.Add(defender);BossGuide.SetRank(test,defender,rank);}
                    if(hope is int count)test.HudStats["希望"]=count.ToString();
                    LunchCoach.Edit(test).ReserveHope=keep;
                    if(aim!=null)test.StageId=aim.id;
                    if(fix>0&&!LunchCoach.FixSkill(test,aim,defender,fix))throw new InvalidOperationException("锁定技能失败");
                    var untouched=JsonSerializer.Serialize(test);
                    var context=LunchCoach.Diagnose(test,aim,false,null);
                    var choices=LunchCoach.Compare(test,context,text);
                    var card=choices.Options.Single(x=>x.Name==defender);
                    var note=LunchCoach.BreachPreview(test,context,choices,card);
                    if(JsonSerializer.Serialize(test)!=untouched)throw new InvalidOperationException("进阶换防提示改写了本局");
                    return note;
                }
                var compareGuard=Offer(12,9,aim:ember);
                check(compareGuard.Contains("上场")&&compareGuard.Contains("攻击范围")&&compareGuard.Contains("换防"),"熄日三技进阶需核可用与接替");
                check(Offer(12,9)==compareGuard&&compareGuard.Contains("11 秒")&&compareGuard.Contains("主动关技"),"熄日尚未确定也只作三技条件比较");
                check(Offer(12,10)==""&&Offer(2,0)==""&&Offer(null,0)=="","熄日三技不动预留不猜希望");
                check(Offer(12,0,"斩业星熊")==""&&Offer(12,0,"斩业星熊=0")=="","熄日三技未核价和免费不催付");
                check(Offer(12,0,assigned:false)==""&&Offer(12,0,rank:2)=="","熄日三技不套首招和已进阶");
                check(Offer(12,0,fix:2,aim:ember)==""&&Offer(12,0,aim:pitStage)=="","熄日三技不覆盖固定技能和其它关卡");
                check(Offer(12,0,"斩业星熊=3 没有这名干员")=="","熄日三技未匹配名单不联动");
            }
            check(JsonSerializer.Serialize(run)==original,"灰坑和熄日参谋只读");
            check(SunFocus(sample)==0,"未取得信物先核救援");
            sample.Add("谒日之祈");check(SunFocus(sample)==2,"持祈后核灰坑");
            sample.Add("破碎噩兆");check(SunFocus(sample)==1,"仅一次复归");
            sample.Add("祭日之契");check(SunFocus(sample)==2,"持契后不再提示复归");
            sample.Add("生命蓝图");check(SunFocus(sample)==3,"持契且有蓝图提示增兵");
            foreach(var token in SunTokens){
                tap("查阅 · "+token.Name);
                check(ItemsOf<TextBlock>((UIElement)Content).Any(t=>t.Uid=="余径说明"&&t.Text==token.Effect)
                    &&JsonSerializer.Serialize(run)==original,"只读查阅信物 "+token.Name);
            }
            page("sun",1100,670);
        }
        tap("仅提醒");check(SelectedGoals().Length==0,"退出目标");
        Undo();check(SelectedGoals().SequenceEqual(chain),"撤销后保留");
        MainRoute();page("map",1366,768);
        Demo();mode="结局";RefreshHud();page("hud",1366,768);
        OpenHome();page("selected",1366,768);
        check(EndingRoute.Selected(new Run()).Length==0,"下局不继承");
    }
}
