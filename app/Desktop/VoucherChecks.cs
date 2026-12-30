// SPDX-License-Identifier: AGPL-3.0-only
// Synthetic runs only. Does not touch a player's journal or open a game window.
using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell
{
    void CheckTicketEffects(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap,Func<string,bool> exists)
    {
        if(!testing||!example)throw new InvalidOperationException();
        bool has(string uid){
            var root=(FrameworkElement)Content;
            root.Measure(new Size(1366,768));root.Arrange(new Rect(0,0,1366,768));root.UpdateLayout();
            return exists(uid);
        }
        int topic=Catalog.Sami?3:Catalog.Sarkaz?4:Catalog.Sui?5:6;
        run.Roster.Clear();run.Team.Clear();run.Elite.Clear();run.Bag.Clear();run.Lunch=null;
        run.Ending=null;run.SamiScouts=null;run.CoachPrice=0;run.BossGoal="";run.StageId="";run.CoachTicket="";
        run.Garden=Catalog.Sui?new():null;run.Sarkaz=Catalog.Sarkaz?new():null;
        run.GoldOverride=144;run.Difficulty=15;run.Floor=4;
        Meal.Balance(run,"目标生命值","8/10");Meal.Balance(run,"希望","2/19");
        if(Meal.Black)Meal.Balance(run,"行动力","5");
        foreach(string n in new[]{"安赛尔","米格鲁","芬","克洛丝"})Meal.AddMember(run,n,1);
        var prefs=Meal.Edit(run);prefs.ReserveHope=3;
        lunchKind=Meal.Voucher.Normal;
        Meal.Field Field()=>Meal.Diagnose(run,Meal.Target(run));
        Meal.Slate Offers()=>Meal.Compare(run,Field(),lunchQuote,lunchKind);
        string Before()=>JsonSerializer.Serialize(run);
        Goods Relic(string name,string key="")=>new(name,"收藏品",id:key==""?"":"rogue_"+topic+"_relic_"+key);
        void Show(string input){
            lunchQuote=input;
            LunchRefresh(false);_ = has("参谋 · 招募");
        }
        string Goal=topic switch{3=>"ro3_b_4",4=>"ro4_b_7",5=>"ro5_b_4",_=>"ro6_b_6"};
        prefs.Target=Goal;
        string Trace(){
            var v=Field();
            return string.Join(",",Offers().Options.Select(q=>q.Name+"/"+q.Verb+"/"+q.Result.Status+"/"+q.Price+"/"+q.Note))+
                " @ "+v.Prep?.State+"/"+v.Prep?.GuardRoad+" "+v.Target?.id;
        }
        string msg="本券 · 核对预扣";
        Show("缄默德克萨斯=6");
        var book=Before();
        page("check-source",1160,700);
        ok(has(msg),"高亮低于标价仍可验算 "+Trace()+" / "+lunchTab+" / "+lunchQuote+" / "+Meal.Hope(run)+" / "+Meal.CheckableQuotes(Offers(),lunchKind).Length);
        tap(msg);
        string Read()=>EvidenceText("本券 · 预扣结果");
        ok(Read().Contains("点选前应为 8")&&Read().Contains("仍余 2")&&Read().Contains("预留 3")&&!has("留希望 · 末券"),"2+6还原8，标明手动预留，隐藏互相冲突的比较 "+Read());
        page("check-after",990,600);tap(msg);
        ok(has("留希望 · 后手")&&Before()==book&&Offers().Options[0].Result.Left is null or -4,"退出核对未私自加钱 "+Trace());
        Meal.Balance(run,"希望","15/19");Show("缄默德克萨斯=6");tap(msg);
        ok(Read().Contains("超过上限"),"15+6超过19，不推回");
        Show("砾=0");ok(!has(msg),"零希望不用还原");
        Show("砾");ok(!has(msg),"估价不能推回");
        Show("砾=1 砾=2");ok(!has(msg),"冲突报价不能推回");
        Meal.Balance(run,"希望","12/19");Show("砾=1 红=3");
        tap(msg);checkHighlight!(1);
        ok(Read().Contains("点选前应为 "+(12+Meal.CheckableQuotes(Offers(),lunchKind)[1].Price)),"换人后使用对应报价");
        tap(msg);prefs.ReserveHope=0;
        var manual=Relic("零食盒");
        var active=Relic("零食盒","assign_13");
        run.Bag.Add(manual);
        if(topic!=6)ok(Meal.OnVoucher(run).Next.Length==0,"同名不可跨主题接手");
        run.Bag.Clear();
        string Cue(){
            var view=Field();
            return view.Prep is {} plan?Meal.PrepTransfer(run,view,plan):"";
        }
        if(topic==3){
            run.Bag.Add(Relic("人事部密信-α","legacy_56_a"));
            Meal.Balance(run,"希望","7/30");
            Show("酒神 艾雅法拉=6");
            ok(Meal.SnowPrice(run,6)==5&&Meal.SnowPrice(run,6,true)==3&&Meal.SnowPrice(run,5)==4,
                "萨米选择器按星级，密信7减2，进阶不减");
            ok(EvidenceText("本券 · 价格 酒神").Contains("估价")&&EvidenceText("本券 · 价格 艾雅法拉").Contains("不重复"),"估价与实价有别 "+Trace());
            ok(EvidenceText("备战 · 火山").Contains("仍差 2"),"首招精一不能直接用火山 "+Trace());
            page("ice-need-up",1250,740);
            var other=Field().Prep!;
            Meal.AddMember(run,"艾雅法拉",1);Show("艾雅法拉=3");
            ok(Cue().Contains("还没开")&&EvidenceText("本券 · 价格 艾雅法拉").Contains("进阶")&&
                !EvidenceText("备战 · 火山").Contains("首招"),"已在队优先核进阶，不重复扣首招 "+Trace());
            ok(Meal.PrepTransfer(run,Field(),other with{Certain=false})=="","不可外推到未知变体");
            Meal.AddMember(run,"艾雅法拉",2);
            ok(Meal.FixSkill(run,Meal.Target(run),"艾雅法拉",3)&&Cue().Contains("积雪消失"),"已锁三技才说明落位条件 "+Cue());
            ok(Meal.FixSkill(run,Meal.Target(run),"艾雅法拉",2)&&Cue().Contains("其他技能"),"手选其他技能不当火山");
            prefs.Target="ro3_b_4_b";
            ok(Cue()=="","深寒造像不套用普通图站位");
            prefs.Target="ro3_b_5_b";Show("梓兰=0");
            ok(Meal.CatPrice(run,Field(),Offers())==5,"酒神试留也按折扣 "+Trace());
            run.Bag.Add(Relic("一份演讲稿","legacy_57"));Show("酒神");
            ok(Meal.SnowPrice(run,6)==null&&Offers().Options[0].Price==null&&
                Meal.SnowPrice(run,6,true)==3&&Meal.CatPrice(run,Field())==null,"两项优惠不预猜叠加、保留进阶");
            Show("酒神=4");ok(Offers().Options[0].Result.Left==3,"实价4优先");
        }
        if(topic==4){
            run.Bag.Add(Relic("人事部密信","legacy_187"));run.Bag.Add(Relic("奎萨图什塔允诺","curse_2"));
            run.Bag.Add(Relic("投币玩具","legacy_174"));Show("能天使 白金 克洛丝=0");
            ok(EvidenceText("本券 · 价格 能天使").Contains("密信减 2")&&
                EvidenceText("本券 · 价格 白金").Contains("允诺加 1")&&!EvidenceText("本券 · 价格 白金").Contains("密信")&&
                Offers().Options.Single(x=>x.Name=="能天使").Price==6,"萨卡兹分开星级和首招 "+Trace());
            ok(Cue().Contains("+84")&&Cue().Contains("再花 5"),"144只读随身，单件攻速28档 "+Trace());
            page("story-tuning",1340,765);
            run.GoldOverride=139;ok(Cue().Contains("+81"),"花5掉一档");
            run.Bag.Add(Relic("金酒之杯","legacy_146"));ok(Cue().Contains("分开"),"多效果不默认线性叠加");
            Meal.AddMember(run,"能天使",1);Show("能天使");
            ok(Offers().Options[0].Price==4&&!EvidenceText("本券 · 价格 能天使").Contains("密信减"),"进阶加一，不重复减二");
        }
        if(topic==5){
            run.Bag.Add(Relic("临渊符","res_1"));Show("砾=1");
            ok(EvidenceText("本券 · 留存上限").Contains("请读"),"未读总上限不自动加一");
            ok(GardenStash.Capacity(run,1)&&GardenStash.Store(run,GardenStash.Deck.Cards.First().Id),"已知格位占满");
            Meal.AddMember(run,"酒神",1);Show("酒神=3");
            ok(EvidenceText("本券 · 留存上限").Contains("已满")&&GardenStash.Slots(run)==1,"不把临渊符重复加进已记总数");
            ok(Cue().Contains("酒神")&&!Cue().Contains("木裂"),"破岁阵祀只核二技与清梁 "+Trace());
            page("garden-capacity",1230,730);
            prefs.Target="ro5_b_4_b";ok(Cue()=="","其他关不套用");
        }
        if(topic==6){
            int levels=0,activeCosts=0,unknown=0,fail=0;
            foreach(var person in Meal.People.Value.Values)foreach(var skill in person.skills){
                var trigger=Meal.TriggerFor(skill.key);
                if(trigger==Meal.Activation.Unknown)unknown++;
                foreach(var lv in new[]{skill.l7,skill.m3}){
                    if(lv==null)continue;
                    levels++;
                    int? price=Meal.SnackCost(lv,trigger);
                    if(trigger==Meal.Activation.Passive){
                        if(price!=null)fail++;
                    }else{
                        activeCosts++;
                        if(price!=(int)Math.Round(lv.total*0.80m,MidpointRounding.AwayFromZero))fail++;
                    }
                }
            }
            ok(levels==1949&&activeCosts==1851&&unknown==0&&fail==0,
               $"单件零食盒对照 {levels} 档，主动 {activeCosts}，方式未知 {unknown}，差异 {fail}");
            foreach(int code in Enumerable.Range(9,6)){
                var g=RelicBridge.Here.Single(x=>x.Grant==code);
                run.Bag.Clear();run.Bag.Add(new(g.Name,"收藏品",id:g.Id));
                ok(Meal.OnVoucher(run).Single?.Row.Grant==code&&Meal.GiftEffect(code).Length>12,"下位藏品 "+g.Name);
                Show("阿消=0");
                tap("本券 · 试算人选");
                ok(EvidenceText("本券 · 取舍").Contains("0 希望")&&EvidenceText("本券 · 眼前").Contains("阿消"),"零价也需确认归属 "+Trace());
                if(code==10)ok(EvidenceText("本券 · 眼前1").Contains("不能开")&&EvidenceText("本券 · 眼前2").Contains("不能开"),"自动、手动均不能开");
            }
            run.Bag.Clear();run.Bag.Add(Relic("疗养礼品卡","assign_9"));
            string Speed(string name,int grade=1,string why="")=>Meal.SpeedGift(new(name,"首招",grade,why));
            string shared=Speed("未登记");
            ok(Speed("遥").Contains("受疗者")&&Speed("遥",2).Contains("第二次开技")&&!Speed("遥",0).Contains("二技能"),"礼品卡 · 遥按解锁阶段核治疗、近敌和二次开技");
            ok(Speed("古米").Contains("备用军粮")&&Speed("古米").Contains("自动充能"),"礼品卡 · 备用军粮独立核充能");
            ok(Speed("电弧").Contains("召唤物")&&Speed("深海色").Contains("召唤物"),"礼品卡 · 不给召唤物承诺攻速");
            ok(Speed("坚雷").Contains("受击")&&!Speed("坚雷",0).Contains("受击"),"礼品卡 · 受击技能按阶段提醒");
            ok(Speed("陈",2).Contains("1、2、3")&&Speed("陈").Contains("1、2 ")&&!Speed("陈",0).Contains("、"),"礼品卡 · 按精英阶段筛选攻回");
            ok(Speed("能天使").Contains("带 1 技能")&&Speed("能天使").Contains("自动回复"),"礼品卡 · 不把一技能攻回套到二技能");
            ok(Speed("遥",1,"临招")==shared&&Speed("遥",-1)==shared&&Speed("遥",3)==shared&&shared.Contains("先核"),"礼品卡 · 未核资格或阶段不指定技能");
            Show("遥=6 电弧=6");string saved=Before();
            tap("本券 · 试算人选");
            checkGiftRecipientNow!(Array.FindIndex(Offers().Options,q=>q.Name=="遥"));
            ok(EvidenceText("本券 · 眼前").Contains("受疗者")&&EvidenceText("本券 · 眼前").Contains("自动充能"),"礼品卡 · 实券眼前显示遥");
            checkGiftRecipientLater!(Future("古米"));
            ok(EvidenceText("本券 · 以后").Contains("备用军粮")&&EvidenceText("本券 · 眼前").Contains("受疗者"),"礼品卡 · 分开比较后手");
            checkGiftRecipientNow!(Array.FindIndex(Offers().Options,q=>q.Name=="电弧"));
            ok(EvidenceText("本券 · 眼前").Contains("召唤物")&&!EvidenceText("本券 · 眼前").Contains("受疗者")&&Before()==saved,"礼品卡 · 换人不串文、不改归属");
            run.Bag.Clear();run.Bag.Add(Relic("疗养礼品卡","assign_9") with{used=true});Show("遥=6");
            ok(!has("本券 · 试算人选"),"礼品卡 · 已用不再试算");
            run.Bag.Clear();run.Bag.Add(active);
            Meal.Balance(run,"希望","4/10");Show("阿消=0");
            string prev=Before();
            ok(has("本券 · 试算人选")&&!has("本券 · 接手人")&&Cue().Contains("零食盒"),"默认收起，提醒后续核对");
            page("snack-compact",990,600);tap("本券 · 试算人选");
            ok(EvidenceText("本券 · 眼前1").Contains("原为自动")&&EvidenceText("本券 · 眼前1").Contains("6 → 5")&&
              EvidenceText("本券 · 眼前2").Contains("手动")&&EvidenceText("本券 · 眼前2").Contains("20 → 16")&&
              !EvidenceText("本券 · 眼前2").Contains("专三"),"阿消一技能与二技能触发不同，首招不假定专精");
            int Future(string key)=>Array.IndexOf(BG.Actors.Values.Where(a=>!a.loan)
                .OrderByDescending(a=>a.stars).ThenBy(a=>a.job,StringComparer.CurrentCulture).ThenBy(a=>a.name,StringComparer.CurrentCulture)
                .Select(a=>Meal.LaterGift(run,a.name)).OfType<Meal.GiftRecipient>().Select(a=>a.Name).ToArray(),key)+1;
            int later=Future("死芒");ok(later>0,"仅假设后手");
            checkGiftRecipientLater!(later);
            ok(EvidenceText("本券 · 以后2").Contains("22 → 18")&&EvidenceText("本券 · 以后3")==""&&
                EvidenceText("本券 · 后手条件").Contains("假设首招"),"死芒二技单件折扣与假设后手");
            page("snack-compare",1366,768);
            page("snack-stack",990,600);
            checkGiftRecipientLater!(0);ok(EvidenceText("本券 · 以后2")=="","撤回后手");
            tap("留希望 · 末券");tap("本券 · 试算人选");
            ok(!has("本券 · 后手人")&&!EvidenceText("本券 · 取舍").Contains("可先留给"),"末券不鼓励等待");
            ok(prev==Before(),"点击和清空试算，未动希望、名单与实际归属");
            Show("酒神=0 阿消=0");tap("本券 · 试算人选");
            checkGiftRecipientNow!(Array.FindIndex(Offers().Options,q=>q.Name=="酒神"));
            ok(EvidenceText("本券 · 眼前2").Contains("30 → 24")&&EvidenceText("本券 · 眼前2").Contains("落点"),"本券换人，酒神不误报自动放猫");
            run.Bag.Add(active with{Recipients=new[]{"芬"}});Show("阿消=0");
            ok(!has("本券 · 试算人选")&&EvidenceText("本券 · 归属待核").Contains("归属"),"已有归属和未标同时存在");
            run.Bag.RemoveAt(0);Show("阿消=0");ok(!has("本券 · 试算人选")&&Meal.OnVoucher(run).Next.Length==0,"已领后不再计算");
            foreach(var note in new[]{active with{Layers=0},active with{Recipients=new[]{"未知"}},active with{Layers=2}}){
                run.Bag.Clear();run.Bag.Add(note);ok(Meal.OnVoucher(run).Indicator=="verify","不清楚的层数和归属");
            }
            foreach(var note in new[]{active with{used=true},active with{id="   "},active with{type="通宝"},active with{id="rogue_5_relic_assign_13"}}){
                run.Bag.Clear();run.Bag.Add(note);ok(Meal.OnVoucher(run).Indicator=="","无效藏品不套用");
            }
            run.Bag.Clear();run.Bag.Add(manual);
            Meal.AddMember(run,"酒神",1);Show("酒神=2");
            tap("本券 · 试算人选");
            ok(EvidenceText("本券 · 眼前1").Contains("专三 2 → 2")&&EvidenceText("本券 · 眼前3").Contains("40 → 32"),"进阶才对照酒神三技能，取整不承诺每次降费");
            Show("*凯尔希");tap("本券 · 试算人选");
            ok(EvidenceText("本券 · 取舍").Contains("临时")&&EvidenceText("本券 · 眼前1")=="","临招归属另核 "+Trace());
            lunchKind=Meal.Voucher.Emergency;Show("夜烟=3");
            ok(!has(msg)&&!has("本券 · 试算人选"),"应急不按普通招募入账");
            lunchKind=Meal.Voucher.Normal;Show("阿消=0");
            tap("参谋 · 返回地图");Demo();tap("本局参谋");tap("参谋 · 招募");
            ok(has("本券 · 试算人选"),"浮栏也能核下一位");tap("本券 · 试算人选");
            page("snack-overlay",1366,768);
            ok(has("本券 · 接手人"),"浮栏展开");tap("本券 · 试算人选");
        }
        tap("参谋 · 返回地图");OpenHome();
    }
}
