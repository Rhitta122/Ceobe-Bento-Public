// SPDX-License-Identifier: AGPL-3.0-only
using Meal=Tide.LunchCoach;
using P=Bento.Strategy.Reconstruction;
namespace Tide;
public sealed partial class Shell
{
    void CheckHedges(Action<bool,string> ok,Action<string,int,int> shot,Action<string> tap){
        if(!testing||!offline||!example)throw new InvalidOperationException();
        db.NewRun();ClearHeld();ClearMarket();ResetSami();ResetStory();ResetGarden();undo.Clear();
        run.Floor=3;run.GoldOverride=55;run.HudStats["目标生命值"]="8/17";
        run.HudStats["希望"]="19/30";run.HudStats["抗干扰指数"]="3";
        run.Lunch=null;run.Bag.Clear();run.Roster.Clear();run.Team.Clear();run.Elite.Clear();run.Ending=null;
        run.StageId=run.BossGoal="";run.Done=false;
        foreach(string s in new[]{"米格鲁","安赛尔","克洛丝"}){Meal.AddMember(run,s,1);run.Team.Add(s);}
        void Add(string name)=>run.Bag.Add(new(name,"收藏品"));
        Meal.Junction X()=>Meal.Fork(run,Meal.ForkInput.From(run));
        Meal.Hedge? Show(int id)=>Meal.CounterFor(X(),id);
        string Words(int id)=>Show(id)?.Detail??"";
        foreach(var b in EndingBook.All){
            int n=b.Id;
            EndingRoute.Set(run,Array.Empty<int>(),true);
            ok(Show(n)==null,"未选择不干涉 "+b.Title);
            EndingRoute.Set(run,new[]{n});
            string frozen=JsonSerializer.Serialize(run);
            ok(Show(n) is {Lead.Length:>0,Detail.Length:>0},"有对应策略 "+b.Title);
            ok(frozen==JsonSerializer.Serialize(run),"计算不更改对局 "+b.Title);
            run.Done=true;ok(Show(n)==null,"结算后不再安排 "+b.Title);run.Done=false;
        }
        int target=Meal.Black?3:Catalog.Sarkaz?2:Catalog.Sui?2:4;
        EndingRoute.Set(run,new[]{target});
        if(Catalog.Sami){
            const string love="安玛的爱";
            Slot Offer(int? cost)=>new(Catalog.Items.Single(z=>z.name==love),cost);
            Stall offer=new(new[]{Offer(16)},55);
            Meal.GateOffer? Compare(Stall s)=>Meal.LoveOnShelf(run,s);
            ok(Compare(offer) is {Before:1,After:1,Saves:false},"55 花 16 后不够 50，不虚报收益");
            ok(Compare(offer with{Money=66}) is {Before:1,After:0,Saves:true},"66 花 16 后刚好够 50");
            ok(Compare(offer with{Money=null})?.After==null&&Compare(offer with{Rows=new[]{Offer(null)}})?.After==null,"金额不清不借旧余额");
            ok(Compare(offer with{Rows=new[]{Offer(16) with{Sold=true}}})==null&&Compare(offer with{Rows=new[]{Offer(16),Offer(8)}})==null&&Compare(offer with{Short=true})==null,"售罄、重复、余额不足禁止推荐");
            Add("树痕之盔");
            ok(Compare(offer) is {Before:1,After:0,Saves:true},"头盔解放 50，安玛可顶希望");
            Add(love);ok(Compare(offer)==null&&Words(4).Contains("定期维护"),"已有爱不重买");
            run.Bag[1]=run.Bag[1] with{used=true};ok(Compare(offer)?.Saves==true,"消耗过的爱不抵账");
            Add("无垠赠礼");ok(Compare(offer) is {Before:0,After:0,Saves:false},"已有两信物与抗干扰时不催买");
            run.Bag.RemoveAt(2);
            run.HudStats["抗干扰指数"]="";ok(Compare(offer)?.After==null,"少读抗干扰先查再买");
            run.HudStats["抗干扰指数"]="3";
            int total=0,wrong=0;
            foreach(int signal in new[]{0,2,3,4})
            foreach(int gold in new[]{0,15,16,19,49,50,51,54,65,66,69,70,120})
            foreach(int hope in new[]{0,19,20,21,22,80})
            foreach(int reserve in new[]{0,4})
            foreach(int save in new[]{0,2})
            foreach(bool helm in new[]{true,false})
            foreach(bool gift in new[]{true,false})
            foreach(int price in new[]{1,8,16,35}){
                total++;
                int Need(int cash)=>(signal<3?1:0)+(cash-reserve<50&&!helm?1:0)+(hope-save<20&&!gift?1:0);
                var result=Meal.GatePrice(new(signal,gold,hope,reserve,save,false,helm,gift),price);
                if(gold-price<reserve?result?.After!=null:result?.Before!=Need(gold)||result?.After!=Math.Max(0,Need(gold-price)-1))wrong++;
            }
            ok(wrong==0,"独立缺口公式核对 "+total+" 组，偏差 "+wrong);
            run.Bag.Clear();Add("路网");run.Floor=6;
            ok(Meal.RelicStudy(run,null).Length==0,"第六层不加路网压力");
            run.Floor=3;ok(Meal.RelicStudy(run,null).Length==1,"普通层有路网提示");
            run.Bag.Clear();Add("坍缩之种");Add("深度灼痕");Add("空间碎片");
            ok(Meal.RelicStudy(run,null).Length==3&&Compare(offer)==null,"已领负面看补救，不重算完整三笔");
            run.Bag.Clear();Add("树痕之盔");
            Nav(2);
            Apply(new Reading(null,null,false,offer.Summary,Array.Empty<Box>(),Array.Empty<Item>(),run.Floor){Shop=offer},true,true);
            shot("shop",1100,670);
            var frame=new MarketFrame(run,Catalog.Topic,offer,true);
            frame.Estimate=new Bento.Strategy.MerchantBudget.Shop(3,55,0,RollsLeft:1,NextPrice:40);
            ok(GateOnShelf(frame,QuoteShop(offer))?.Saves!=true,"新货和刷新预算也要保留");
            ok(EvidenceText("重构 · 单买").Contains("1 → 0"),"行商卡展示买前后对比");
            tap("商店 · 整店比较");shot("compare",1100,670);
            ok(EvidenceText("整店 · 重构").Contains("1 → 0")&&EvidenceText("整店 · 选择").Contains("安玛的爱"),"整店主建议考虑替代品，避免与普通留钱意见冲突");
            tap("整店 · 返回");tap("关闭购物建议");ClearMarket();Add(love);
        }else if(Catalog.Sarkaz){
            Add("巴别塔誓言");ok(Words(2).Contains("阿米娅"),"得誓言后提示纪念碑");
            Add("十戒");ok(Words(2).Contains("本体")&&!Words(2).Contains("阿米娅"),"已持十戒只减残影");
            EndingRoute.Set(run,new[]{5});ok(Words(5).Contains("绝望"),"不用解读即可铸钥");
            Add("终结的实相");ok(Words(5).Contains("别再"),"铸钥后不再提示降难");
            run.Bag.Clear();Add("巴别塔誓言");
        }else if(Catalog.Sui){
            EndingRoute.Set(run,new[]{2,5});Add("寅诗壶");
            ok(Words(2).Contains("花钱")&&Words(2).Contains("30")&&Words(5).Contains("隐蝶墨"),"未掷中仍先保墨钱");
            Add("追忆仪");ok(Words(5).Contains("别重复"),"已点睛不重扣");
            Add("“小磨唧”");ok(Words(5).Contains("主动回费"),"已拿小磨唧留主动回费");
            run.Bag.Clear();Add("寅诗壶");
        }else{
            Add("怦然信标");Add("源私钥");
            ok(Words(3).Contains("只抵一项"),"私钥不抵三次");
            Add("湮没“光明”");Add("焚毁“文明”");
            ok(Words(3).Contains("击坠"),"只缺神明时不浪费私钥");
            Add("击坠“神明”");ok(Show(3)!.Lead.Contains("齐备"),"三件齐不交钥匙");
            run.Bag.Clear();Add("怦然信标");Add("源私钥");
            EndingRoute.Set(run,new[]{4});ok(Show(4)==null,"互斥不劝走四线");
        }
        EndingRoute.Set(run,new[]{target});
        string before=JsonSerializer.Serialize(run);
        OpenEndings(target);shot("advice",1366,768);shot("narrow",950,580);
        ok(EvidenceText("结局对策 · 题头").Contains("结局对策"),"主界面可见选定路线对策");
        tap("取舍 · 打开结局");shot("plan",1100,670);
        ok(EvidenceText("取舍 · 取舍"+target)!="","连打取舍读取同一条对策");
        tap("取舍 · 返回");ok(before==JsonSerializer.Serialize(run),"打开并返回不写档");
        void Click(string id)=>tap("取舍 · "+id);
        void Enter(string name,string value){
            Click(name);foreach(char key in value)Click("键 "+key);Click("键 完成");
        }
        string TextOf(string id)=>EvidenceText("取舍 · "+id);
        if(Catalog.Sami){
            run.Bag.Clear();run.Floor=3;
            var stock=new P.Stock(3,55,19,0,0,false,false,false);
            var b=new P.Bounds(12,8,17,6);
            string sample=Meal.GateCost(stock,16,b)!.Advice;
            string absent=Meal.GateCost(stock,16,b with{Life=null})!.Advice;
            ok(!absent.Contains("。。")&&!absent.Contains("这样会先核")&&absent.Contains("先核目标"),"未知上限不拼接为已知后果");
            ok(sample.Contains("1 → 1")&&sample.Contains("携带 12 → 8")&&sample.Contains("17 → 5")&&sample.Contains("能保住"),"同数可换损失");
            string less=Meal.GateCost(stock,16,b with{Needed=9})!.Advice;
            ok(less.Contains("装不下")&&!less.Contains("能保住"),"要求多一人，交换不再可行");
            var held=stock with{Coins=39,Love=true};
            ok(P.Ranked(held,b)[0].C==P.Pay.Love&&P.Ranked(held,b with{Needed=9,Minimum=5})[0].B==P.Pay.Love,"同为一项先按底线匹配");
            ok(P.Ranked(held with{Protect=P.Priority.Team},b)[0].B==P.Pay.Love,"明确保编队不被覆盖");
            ok(Meal.GateCost(stock with{HoldCoins=40},16,b)!.Before==null,"不能预支硬预留");
            ok(Meal.GateCost(stock with{Hope=null},16,b)!.After==null,"未知希望不定量");
            ok(Meal.GateCost(stock with{First=2},16,b)==null,"修到第二步不回买");
            ok(Meal.GateCost(stock with{Love=true},16,b)==null,"持有不买第二个爱");
            ok(Meal.GateCost(stock with{Helm=true},16,b)!.Saves,"只换盔，确实少一项");
            ok(Meal.GateCost(stock with{Coins=66,HoldCoins=1},16,b)!.Saves==false,"预留使安全线高一锭");
            before=JsonSerializer.Serialize(run);
            OpenEndings(4);Click("打开结局");
            Enter("携带上限","12");Enter("必带人数","8");Enter("最低上限","6");Enter("爱的实价","16");
            ok(TextOf("试买").Contains("能保住")&&TextOf("试买").Contains("12 → 8"),"页面试买串起手头钱和人数底线");
            shot("same-cost",1260,750);
            Enter("必带人数","9");ok(TextOf("试买").Contains("装不下"),"同价试买即时重算");shot("one-more",950,580);
            Click("阶段2");ok(TextOf("试买")==""&&TextOf("支付1").Contains("已过"),"换步骤清除旧报价");
            Click("重填");Click("返回");ok(before==JsonSerializer.Serialize(run),"试算不写入本局");
            Add("空间碎片");ok(X().AskRepairs&&X().Repairs==null,"已见修复代价不重列首两笔");
            before=JsonSerializer.Serialize(run);OpenEndings(4);Click("打开结局");Click("未完");
            ok(TextOf("支付1").Contains("已过")&&TextOf("支付2").Contains("已过")&&TextOf("阶段1")=="","只剩供能，旧阶段不可回填");
            Enter("希望","20");ok(TextOf("支付3").Contains("付 20"),"重读后只算第三步");
            Click("完成");ok(TextOf("支付3")=="","确认交完不再预扣");
            Click("返回");ok(before==JsonSerializer.Serialize(run),"进度复核不改真实负面");
            Add("深度灼痕");ok(X().Paid&&X().Plans.Length==0,"供能已领代价不会再扣");
            run.Bag.Clear();
            EndingRoute.Set(run,new[]{2});EndingRoute.Mark(run,EndingBook.All[1],1,3);
            ok(Words(2).Contains("宣告")&&!Words(2).Contains("4 点坍缩"),"已宣告不再提示重复拿板");
            EndingRoute.Mark(run,EndingBook.All[1],3,5);run.Floor=5;
            ok(Words(2).Contains("酒神")&&!Words(2).Contains("搜营地"),"已戴盔看实战窗口");
        }else if(Meal.Black){
            run.Floor=6;
            before=JsonSerializer.Serialize(run);OpenEndings(3);Click("打开结局");
            Click("优先3");ok(TextOf("分项2").Contains("可用源私钥")&&!TextOf("分项1").Contains("可用源私钥"),"一把私钥只给光明");
            Click("调谐2");
            ok(TextOf("分项0").Contains("已过")&&TextOf("分项2").Contains("先核钥匙"),"过第一项不复用私钥");
            Click("余钥");ok(TextOf("分项2").Contains("可用源私钥")&&TextOf("取舍3").Contains("这一步"),"核实后留给下一项");
            shot("keep-key",1260,750);Click("优先2");
            ok(TextOf("分项1").Contains("可用源私钥")&&TextOf("分项2").Contains("缺材料"),"改需求先保部署栏");
            Click("调谐3");ok(TextOf("分项1").Contains("已过")&&TextOf("分项2").Contains("先核钥匙"),"步次变化清除上次确认");
            Click("调谐4");ok(TextOf("取舍3").Contains("不再")&&TextOf("调谐完成")!="","已过仪式不再交");
            shot("past",950,580);Click("重填");Click("返回");ok(before==JsonSerializer.Serialize(run),"私钥试交不动背包");
            run.Bag.Clear();run.Floor=3;EndingRoute.Mark(run,EndingBook.All[2],0,3);
            ok(Words(3).Contains("归队")&&Words(3).Contains("不能用"),"派出不等于领到希望");
            EndingRoute.Mark(run,EndingBook.All[2],0,3);EndingRoute.Set(run,new[]{2});
            Add("沙盘β");ok(Words(2).Contains("+3")&&Words(2).Contains("报价"),"单盘核价");
            Add("沙盘α");ok(Words(2).Contains("双盘已定位"),"双盘按叠加部署费算");
        }else if(Catalog.Sarkaz){
            run.Bag.Clear();EndingRoute.Set(run,new[]{3});Add("先知长角");
            ok(Words(3).Contains("2 缕"),"真相留支付");
            EndingRoute.Mark(run,EndingBook.All[2],1,3);
            ok(Words(3).Contains("不再扣")&&X().Payment==null,"入章后不重复扣构想");
            Add("时与光");ok(Words(3).Contains("负荷 +1"),"持有后检查负荷");
            run.Bag.Clear();EndingRoute.Set(run,new[]{5});Add("终结的躯体");
            ok(Words(5).Contains("20%")&&!Words(5).Contains("增援"),"躯体分开提示");
            run.Bag.Clear();Add("终结的实相");
            ok(Words(5).Contains("再添敌人")&&X().Lines.Any(z=>z.Key=="key"),"实相备增援");
            run.Floor=6;ok(!X().LastCheck,"已知铸钥结果不退回遗愿");
        }else{
            run.Bag.Clear();EndingRoute.Set(run,new[]{3});
            ok(Words(3).Contains("5 名伺烛客")&&Words(3).Contains("取走棋盘"),"伺烛不能用已招代替");
            Add("忘生珍珑");ok(Words(3).Contains("50%")&&Words(3).Contains("指点迷津"),"持棋盘未取云与漆");
            Add("云与漆");ok(Words(3).Contains("已持")&&Words(3).Contains("2%")&&!Words(3).Contains("掀翻"),"实物与技能起手分开");
            run.Bag.Clear();EndingRoute.Set(run,new[]{2,5});
            EndingRoute.Mark(run,EndingBook.All[1],0,3);
            ok(Words(2).Contains("未见实物")&&X().Ink==null,"步骤不抵持有，不重复付墨钱");
            EndingRoute.Mark(run,EndingBook.All[1],0,3);
            ok(Words(5).Contains("先核隐蝶墨")&&Words(5).Contains("点墨生器"),"撤回后重新看交易窗口");
            Add("追忆仪");ok(!X().Reset&&!Words(5).Contains("清空希望"),"已清零不追扣");
        }
        // Local checks. Selecting a stage is not evidence of entering it.
        void Preview(int targetId,int floor,string stage,string caption){
            run.Floor=floor;run.StageId=stage;run.Ending=null;
            EndingRoute.Set(run,new[]{targetId});
            string saves=JsonSerializer.Serialize(run);
            var actual=run.Stage;
            string title=actual?.name??"";
            var advice=Show(targetId);
            ok(title!=""&&Meal.SceneNow(X(),targetId)&&advice!=null&&advice.Lead.Contains(title)&&
                advice.Detail.Contains(caption)&&EndingRoute.Next(run,floor).Contains("若已进"+title)&&
                JsonSerializer.Serialize(run)==saves,"核实前只提示 "+stage);
            run.Floor=1;
            ok(Meal.EndingScene(run,targetId)==null,"跨层不沿用 "+stage);
            run.Floor=floor;
            ok(Meal.EndingScene(run,targetId==1?2:1)==null,"别线不挪用 "+stage);
            EndingRoute.Set(run,Array.Empty<int>(),true);
            ok(Show(targetId)==null&&!EndingRoute.Next(run,floor).Contains("已标记"),"仅提醒时关卡不代选 "+stage);
            EndingRoute.Set(run,new[]{targetId});
        }
        void FrameCheck(int goal,string slug){
            string same=JsonSerializer.Serialize(run);
            OpenEndings(goal);shot(slug,962,588);
            ok(EvidenceText("结局对策 · 题头").Contains(run.Stage!.name),"详情标题 "+slug);
            Click("打开结局");
            ok(TextOf("取舍"+goal)==Words(goal),"两入口读取相同的条件 "+slug);
            shot(slug+"-plan",1200,720);Click("返回");
            ok(same==JsonSerializer.Serialize(run),"试算不写进度 "+slug);
        }
        run.Bag.Clear();run.Ending=null;run.StageId="";
        if(Catalog.Sami){
            Preview(2,5,"ro3_b_5","减伤");Preview(2,5,"ro3_b_5_b","酒神");FrameCheck(2,"wood");
            Preview(3,6,"ro3_b_6_b","无人机");FrameCheck(3,"sentinel");
            foreach(var floor in new[]{6,7})foreach(var boss in new[]{"ro3_b_7","ro3_b_7_b"}){
                Preview(4,floor,boss,"试算余下步骤");
                ok(X().AskRepairs&&X().Repairs==null&&X().Plans.Length==0&&!Words(4).Contains("清污染留"),"先核重构 "+floor+boss);
                var modes=Meal.ForkInput.From(run);modes.PastRepairs=false;
                ok(Meal.Fork(run,modes).Plans.Length>0,"仅查关仍可手算 "+boss);
                modes.PastRepairs=true;
                ok(Meal.Fork(run,modes).Paid&&Meal.Fork(run,modes).Plans.Length==0,"已付不再算 "+boss);
            }
            FrameCheck(4,"gate-stage");
        }else if(Catalog.Sarkaz){
            run.Floor=2;EndingRoute.Set(run,new[]{2});
            var e=Meal.CrownImpact(13,17,false);
            ok(e is {Move:0,Clear:6,After:23,Status:"混乱"},"临界点17，23仍不阻滞");
            ok(Meal.CrownImpact(15,17,false) is {Move:0,After:25}&&Meal.CrownImpact(16,17,false) is {Move:1,After:26}&&
                Meal.CrownImpact(15,17,true) is {Move:2,After:27},"思绪增重、取整和严格大于");
            ok(Meal.CrownImpact(null,17,false)==null&&Meal.CrownImpact(13,0,false)==null&&
                Meal.CrownImpact(1000,8,false)==null,"负荷残缺不能算");
            before=JsonSerializer.Serialize(run);
            OpenEndings(2);Click("打开结局");Enter("总负荷","13");Enter("临界点","17");
            ok(TextOf("取舍2").Contains("13 → 23")&&TextOf("依据0").Contains("须减 6"),"戴冠现场双读数");
            shot("crown",1100,670);Enter("总负荷","16");
            ok(TextOf("取舍2").Contains("减 1 负荷"),"到26需减1");Click("返回");
            ok(before==JsonSerializer.Serialize(run),"负荷只读");
            Add("纯白花瓣");ok(!Meal.MayTakeCrown(X()),"单件不再按两件追加");run.Bag.Clear();
            Add("巴别塔誓言");Add("十戒");Add("终结的骨架");
            foreach(var suffix in new[]{"","_b","_c","_d"})Preview(2,5,"ro4_b_5"+suffix,"合计 +5");
            ok(Words(2).Contains("本体")&&Words(2).Contains("别再加一次"),"尊主只减残影");
            FrameCheck(2,"price");run.Bag.Clear();
            Preview(3,6,"ro4_b_6","回费");Preview(4,7,"ro4_b_7","41%");FrameCheck(4,"lotus");
        }else if(Catalog.Sui){
            Preview(5,4,"ro5_b_8","战后核对小磨唧");
            ok(!X().Reset&&X().Head.Key=="clock-stage","录忆不提醒点睛补花费");
            Preview(3,5,"ro5_dv_5","战后");
            ok(!Words(3).Contains("5 名")&&!X().Head.Move.Contains("先备"),"进入分明先核本场，不回找执棋");
            FrameCheck(3,"chess");
            Add("忘生珍珑");ok(Words(3).Contains("初始技力减半"),"持棋盘首开待核");run.Bag.Clear();
            Preview(1,5,"ro5_b_4","投出");Preview(2,5,"ro5_b_5_b","投出");
            Add("小磨唧");foreach(var suffix in new[]{"a","b","c","d","e"})Preview(5,8,"ro5_b_9_"+suffix,"回费减半");
            ok(!Words(5).Contains("清晰身影")&&X().Head.Key=="memory-stage","止变时不再提示重选");
            FrameCheck(5,"shadow-stage");run.Bag.Clear();
            var common=new Run{Floor=3};
            const string reservist="预备干员-近战";
            Meal.AddMember(common,reservist,0);
            var menu=Meal.Compare(common,Meal.Diagnose(common,null),reservist+"=0 阿消=0");
            var dup=menu.Options.Single(z=>z.Name==reservist);
            ok(dup.Verb=="同名待核"&&!dup.Spend&&dup.Note.Contains("同名")&&menu.Options.Any(z=>z.Name=="阿消"),
                "同名预备不按进阶处理，保留原报价");
            foreach(var candle in new[]{true,false}){
                var reserve=GardenStudy.Compare(common,null,new BossGuide.Ticket(reservist,Price:0),candle);
                ok(!reserve.Ready&&reserve.Verb=="同名待核"&&!GardenStudy.Accept(common,reserve,null),"不代选预备、进阶、燃烛");
            }
            var map=new Board{floor=3,nodes=new(){new Spot{type="诡意行商"},new Spot{type="易与"},new Spot{type="故肆"}}};
            common.GoldOverride=31;
            var old=GardenPlan.Explain(common,map,0);
            var other=new[]{GardenPlan.Explain(common,map,1),GardenPlan.Explain(common,map,2)};
            common.MerchantGone=true;
            var gone=GardenPlan.Explain(common,map,0,0,_=>99);
            ok(old.Value>gone.Value&&gone.Value==1&&gone.Why.Contains("通路")&&
                other.SequenceEqual(new[]{GardenPlan.Explain(common,map,1),GardenPlan.Explain(common,map,2)}),"空行商仅通路，易与和故肆仍可用");
            common.MerchantGone=false;ok(old==GardenPlan.Explain(common,map,0),"撤回行商离开立即可用");
        }else{
            Preview(3,6,"ro6_b_6","不能重复用");
            ok(X().Head.Key=="ritual-stage"&&X().Ritual==null,"看畸症不重提源私钥");
            Preview(1,5,"ro6_b_4","低费");
            foreach(var z in new[]{"ro6_b_5","ro6_b_5_b"})Preview(2,5,z,"8%");
            ok(X().Head.Key=="module-stage"&&!Words(2).Contains("线人"),"看到模块关先核治疗，不催补沙盘");
            Add("沙盘α");Add("沙盘β");ok(Words(2).Contains("+5"),"双盘费用先核实");FrameCheck(2,"modules");
        }
        run.StageId="";run.Bag.Clear();run.Ending=null;
        int endCount=0;
        foreach(var stage in Catalog.Stages){
            var fields=stage.id.Split('_');
            int n=stage.id switch{
                "ro5_dv_5"=>3,"ro5_b_8"=>5,
                _=>fields.Length>=3&&fields[1]=="b" ?
                    fields[2] switch{"4"=>1,"5"=>2,"6"=>3,"7"=>4,"8" or "9" or "10"=>5,_=>0}:0
            };
            run.StageId=stage.id;
            foreach(var floor in stage.floors){
                run.Floor=floor;
                ok(EndingBook.All.Where(j=>Meal.EndingScene(run,j.Id)!=null).Select(j=>j.Id)
                    .SequenceEqual(n==0?Array.Empty<int>():new[]{n}),"独立关名与分支排他 "+stage.id+" F"+floor);
                if(n!=0){
                    endCount++;
                    run.Ending=null;EndingRoute.Set(run,new[]{n});
                    var now=JsonSerializer.Serialize(run);
                    ok(Show(n) is {} seen&&seen.Lead.Contains(stage.name)&&seen.Detail.StartsWith("若已到本关，")&&
                        JsonSerializer.Serialize(run)==now,"只读场景 "+stage.id+" F"+floor);
                    run.Done=true;
                    ok(!Meal.SceneNow(X(),n)&&Show(n)==null,"结算停用 "+stage.id+" F"+floor);
                    run.Done=false;
                }
            }
        }
        ok(endCount==(Catalog.Sami?10:Catalog.Sarkaz?11:Catalog.Sui?19:6),"覆盖当前关表 "+endCount);
        if(Catalog.Sami||Catalog.Sui){
            run.Ending=null;run.Floor=3;run.StageId="";run.MerchantGone=false;run.StoreNote="保留店内备注";
            before=JsonSerializer.Serialize(run);
            void Unchanged(string action){
                if(before==JsonSerializer.Serialize(run))return;
                using var state=JsonDocument.Parse(before);
                using var changed=JsonDocument.Parse(JsonSerializer.Serialize(run));
                throw new InvalidOperationException(action+" 改动了 "+string.Join("、",state.RootElement.EnumerateObject().Concat(changed.RootElement.EnumerateObject()).Where(prop=>
                    !changed.RootElement.TryGetProperty(prop.Name,out var q)||!state.RootElement.TryGetProperty(prop.Name,out _)||prop.Value.GetRawText()!=q.GetRawText()).Select(prop=>prop.Name)));
            }
            Nav(2);Unchanged("打开藏品");tap("背包 · 行商记录");Unchanged("进入行商记录");
            CheckBox GoneOption(DependencyObject tree){
                CheckBox? Find(DependencyObject node){
                    if(node is CheckBox z&&z.Uid=="行商 · 坎诺特离开")return z;
                    for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
                        if(Find(VisualTreeHelper.GetChild(node,i)) is {} got)return got;
                    return null;
                }
                return Find(tree)??throw new InvalidOperationException("未显示坎诺特离开");
            }
            shot("merchant",1010,600);
            var box=GoneOption((DependencyObject)Content);
            ok(box.IsChecked==false&&!run.MerchantGone,"离开初始未勾");
            box.IsChecked=true;
            Unchanged("勾选复选框");
            ok(before==JsonSerializer.Serialize(run),"勾选未确认不落档");
            tap("行商 · 保存");
            ok(run.MerchantGone&&run.StoreNote=="保留店内备注","离开确认后保存并保留原备注");
            tap("背包 · 行商记录");shot("merchant-record",1290,720);
            box=GoneOption((DependencyObject)Content);
            ok(box.IsChecked==true,"回看勾选");box.IsChecked=false;tap("行商 · 保存");
            ok(!run.MerchantGone&&run.StoreNote=="保留店内备注","取消后保存");
            Undo();ok(run.MerchantGone,"撤销取消");
            Undo();ok(before==JsonSerializer.Serialize(run),"撤销后完整还原独立测试档");
        }
        Demo();mode="结局";RefreshHud();shot("hud",1366,768);
    }
}
