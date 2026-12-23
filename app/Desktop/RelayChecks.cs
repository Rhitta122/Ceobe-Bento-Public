// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
namespace Tide;
public sealed partial class Shell
{
    static void RelayRules(Action<bool,string> ok)
    {
        var no=Meal.EntryCosts.Empty;
        var agents="伊内丝 谜图 冬时 晓歌 寻澜 齐尔查克".Split(' ');
        var merchants="琳琅诗怀雅 孑 乌有 老鲤 裁度".Split(' ');
        var executors="砾 傀影 红 槐琥 缄默德克萨斯 卡夫卡 麒麟R夜刀".Split(' ');
        int? Expected(string n)=>agents.Contains(n)?35:merchants.Contains(n)?25:executors.Contains(n)?18:n=="弑君者"?22:null;
        int count=0,skills=0;
        foreach(var actor in Meal.People.Value.Values){
            var n=actor.name;
            var model=Meal.ReturnFor(no,n,1,1);
            if(model?.Mobile==true)count++;
            bool correct=Expected(n) is int t?model is {Mobile:true}&&model.Seconds==t:model?.Mobile!=true;
            for(int grade=0;grade<actor.cost.Length;grade++){
                foreach(var q in Meal.Member(n,grade).Options){
                    skills++;
                    if((q.Coverage(Role.Relief)==2)!=Expected(n).HasValue)correct=false;
                }
            }
            if(!correct)ok(false,"机动换线意外覆盖 "+n+" / "+model?.Timing);
        }
        ok(count==19&&skills>1800,"全表机动与技能分层 "+Meal.People.Value.Count+" / "+count+" / "+skills);
        Meal.ReturnCard Body(string n,int slot=1,int grade=2)=>Meal.ReturnFor(no,n,slot,grade)??throw new InvalidOperationException(n);
        foreach(string n in "风丸 双月 归溟幽灵鲨 若叶睦 维荻 结城理 贝娜".Split(' '))
            ok(!Body(n).Mobile&&Body(n).Note.Contains("替身")&&Body(n).Base==(n=="贝娜"?80:70),"替身不换线 "+n);
        ok(Body("焰狐龙梓兰").Note.Contains("15 秒")&&Body("THRM-EX").Base==200,"高台与自爆");
        ok(Body("夜刀",0,0).Note.Contains("40 秒")&&!Body("夜刀",0,0).Mobile&&
            BG.Identity("夜刀")!=BG.Identity("麒麟R夜刀")&&Body("麒麟R夜刀",3).Note.Contains("突进"),"两张夜刀不合并");
        ok(!Body("卡夫卡").Immediate&&!Body("弑君者",3).Immediate&&Body("弑君者").Immediate,"控场不等于阻挡");
        ok(!Body("伊内丝",3).Immediate&&Body("伊内丝",2).Immediate&&!Body("伊内丝",3,1).Note.Contains("零费"),"首放影哨先核阶段");
        ok(Body("砾").Check(17).Contains("差 1")&&Body("砾").Check(18).Contains("刚到")&&
            Body("砾").Check(20).Contains("余 2")&&Body("冬时").Check(20).Contains("差 15"),"相邻轮次与临界值");
        ok(Body("乌有").Note.Contains("不阻挡")&&Body("傀影").Note.Contains("虚影")&&!Body("孑").Immediate,"行商与本体独立");
        ok(Meal.ReturnFor(no,"酒神",2,1)==null&&Meal.ReturnFor(no,"未知",1,1)==null,"酒神小猫不使用本体回场表");
        var r=SampleCounters("");
        const string blade="锈刃-可视静谧";
        var item=new Goods(blade,"收藏品");
        Meal.ReturnCard Calc(string n,params Goods[] list){
            r.Bag.Clear();r.Bag.AddRange(list);
            return Meal.ReturnFor(Meal.EntryCosts.For(r),n,1,1)!;
        }
        ok(Calc("砾",item).Seconds==11.7m&&Calc("砾",item).Check(12).Contains("0.3 秒")&&
            Calc("冬时",item).Seconds==35m&&Calc("孑",item).Seconds==16.25m,"本主题特种单件基准");
        ok(Calc("砾",item with{used=true}).Seconds==18&&Calc("砾",item with{Layers=0}).Seconds==18&&
            Calc("砾",item,item).Seconds==11.7m&&Calc("砾",item with{type="招募"}).Seconds==18,"消耗、错类与重复");
        if(Meal.Black){
            var bad=new Goods("祭日之契","收藏品");
            var rapid=new Goods("垂降劫掠装置","收藏品");
            ok(Calc("砾",bad).Seconds==27&&Calc("砾",rapid).Seconds==9&&Calc("砾",rapid,bad).Seconds==null&&
                Calc("砾",bad,item).Seconds==null&&Calc("冬时",item,bad).Seconds==52.5m,"黑流单件加减与叠加待核");
            ok(Calc("砾",new Goods("锈刃-新典训","收藏品")).Seconds==null,"仅指定人员");
        }
        if(Catalog.Sui||Catalog.Sami)ok(Calc("砾",new Goods("医者-涌泉","收藏品")).Seconds==null,"医疗需在场");
        if(Catalog.Sui)ok(Calc("麒麟R夜刀",new Goods("束伥索","收藏品")).Seconds==18,"不把召唤物减免给本人");
        if(Catalog.Sami)ok(Calc("砾",new Goods("远见者之示","收藏品")).Seconds==null,"随机不猜");
        if(!Catalog.Sui)ok(Calc("砾",new Goods("彩虹瓮","收藏品")).Seconds==18,"不指望漏怪刷新");
        var edge=Calc("砾",item);
        ok(!edge.Room(12)&&edge.Room(13)&&edge.Check(12).Contains("临界"),"余量不足一秒要核实");
        var dash=Body("麒麟R夜刀",3).Single("辩论",0.7m);
        var debt=Body("伊内丝",2).Single("辩论",0.7m);
        ok(dash.Seconds==12.6m&&!dash.Room(13)&&dash.Check(13).Contains("临界")&&dash.Caution,"本格减时也不预支突进落地");
        ok(debt.Seconds==24.5m&&!debt.Room(25)&&debt.Room(26)&&debt.Check(24).Contains("临界"),"本格减时取整边界");
        ok(Body("砾").Single("手撤",2m).Seconds==36m&&edge.Single("手撤",2m).Seconds==null&&
            edge.Single("辩论",0.7m).Seconds==null,"单件与节点、圣卫叠加先重读");
        ok(Body("风丸").Single("辩论",0.7m).Check(90).Contains("另留"),"替身仍留在原格");
        if(Catalog.Sarkaz){
            string Alert(string? key)=>Meal.ClockCaveat(key,no);
            ok(Alert("ro4_b_4_b").Contains("黑棺")&&!Alert("ro4_b_4_b").Contains("莲座")&&
                Alert("ro4_b_4_c").Contains("黑棺")&&Alert("ro4_b_4_c").Contains("莲座"),"区分黑棺与额外莲座");
            ok(Alert("ro4_b_5")==""&&Alert("ro4_b_5_c").Contains("莲座")&&Alert("ro4_duel_b").Contains("莲座"),"变体与狭路");
            ok(Alert("ro4_b_7").Contains("送达")&&Alert("ro4_b_6").Contains("翻倍")&&!Alert("ro4_b_6").Contains("莲座"),"无忧觉与圣城分开");
            ok(Alert("ro4_b_8").Contains("若有")&&Alert("ro4_b_8").Contains("解封")&&
                Alert(null)==""&&Alert("ro3_b_5")==""&&!Meal.Marshal("ro4_b_7"),"在场、解封和未确认实相");
        }
        r.Done=true;ok(Calc("砾",item).Seconds==18,"终局清理");
    }

    void CheckRelay(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap)
    {
        if(!testing||!example)throw new InvalidOperationException();
        RelayRules(ok);
        string stage=Meal.Black?"ro6_b_5":Catalog.Sui?"ro5_b_9_b":Catalog.Sarkaz?"ro4_b_4":"ro3_b_5";
        run.Steps.Clear();run.Bag.Clear();run.Cabinet=null;
        run.Team.Clear();run.Roster.Clear();run.Elite.Clear();run.Ending=null;run.BossGoal="";
        run.HudStats["目标生命值"]="8/10";run.HudStats["希望"]="8/14";run.HudStats["护盾"]="0";
        run.StageId=stage;run.Difficulty=15;run.Floor=4;run.Lunch=null;run.SamiScouts=null;
        run.Sarkaz=Catalog.Sarkaz?new():null;run.Garden=Catalog.Sui?new():null;
        Meal.Edit(run).Target=stage;Meal.Edit(run).Capacity=8;Meal.Edit(run).ReserveHope=2;
        foreach(string n in new[]{"芙蓉","安赛尔","米格鲁","芬","克洛丝","归溟幽灵鲨"})Meal.AddMember(run,n,1);
        run.CoachTicket="特种";
        var field=Meal.Diagnose(run,run.Stage);
        if(field.Prep is {} study&&study.Match.Posts.Contains(Role.Relief)){
            ok(study.Line.Hands[Array.IndexOf(study.Match.Posts,Role.Relief)]=="","替身不占首领机动岗");
            var slate=Meal.Compare(run,field,"傀影=7 砾=0 孑=0");
            ok(slate.Options.Any(q=>q.Name=="砾"&&q.Result.Bid.Eligible),"仍可从同券找接应人");
        }
        void Open(string voucher){
            lunchQuote=voucher;tap("参谋 · 招募");tap("参谋 · 比较券面");
            ok(EvidenceText("换线 · 间隔")=="","初始收起");tap("换线 · 展开");
            ok(EvidenceText("换线 · 间隔").Contains("20 秒"),"首次假设明确");
        }
        var before=JsonSerializer.Serialize(run);
        MainRoute();tap("本局参谋");Open("傀影=7 砾=0 孑=0");
        ok(EvidenceText("换线 · 砾").Contains("余 2")&&EvidenceText("换线 · 孑").Contains("差 5")&&
            EvidenceText("换线 · 傀影").Contains("会动预留"),"快切与预算 "+EvidenceText("换线 · 傀影"));
        ok(EvidenceText("换线 · 提醒 原阵 归溟幽灵鲨").Contains("替身"),"阵中替身单列");
        string main=EvidenceText("换线 · 首看");
        ok(!main.Contains("傀影")&&!main.Contains("孑")&&(main==""||main.Contains("砾")),"试算不透支或抢用行商 "+main);
        ShowTestLine("换线 · 砾");page("relay",1366,768);
        tap("换线 · 25秒");ok(EvidenceText("换线 · 孑").Contains("刚到"),"卡线预警");
        tap("换线 · −1");ok(EvidenceText("换线 · 孑").Contains("差 1"),"减少间隔");
        tap("换线 · +1");ok(EvidenceText("换线 · 孑").Contains("刚到"),"补回间隔");
        ShowTestLine("换线 · 砾",990,600);page("relay-small",990,600);
        if(Catalog.Sami){
            tap("换线 · 条件试算");tap("换线 · 15秒");tap("换线 · −1");tap("换线 · −1");
            ok(EvidenceText("换线 · 提醒 砾").Contains("12.6")&&
                EvidenceText("换线 · 砾").Contains("临界")&&!EvidenceText("换线 · 首看").Contains("砾"),"本格13秒临界先核底栏");
            ShowTestLine("换线 · 砾");page("relay-debate",1366,768);
            tap("换线 · +1");
            ok(EvidenceText("换线 · 砾").Contains("余 1.4"),"有余量才给实质建议");
            tap("换线 · 条件试算");ok(EvidenceText("换线 · 砾").Contains("差 4"),"密文试算取消");
            tap("换线 · 条件试算");
        }
        if(Catalog.Sarkaz)ok(EvidenceText("换线 · 条件").Contains("黑棺")&&EvidenceText("换线 · 砾").Contains("正常计时")&&
            main.Contains("开棺后能正常倒数 20 秒才可先核 砾")&&main.Contains("未确认前另留一人"),"有封印先留人");
        tap("参谋 · 比较券面");ok(EvidenceText("换线 · 间隔")=="","重新报价清空假设");
        if(Catalog.Sami){
            tap("换线 · 展开");ok(EvidenceText("换线 · 砾").Contains("余 2"),"换券不沿用上一关密文");
        }
        tap("参谋 · 返回地图");ok(before==JsonSerializer.Serialize(run),"不改希望或编队");
        run.Bag.Add(new("锈刃-可视静谧","收藏品"));
        before=JsonSerializer.Serialize(run);
        Demo();TogglePanel("地图");OpenLunch(true);Open("砾=0 卡夫卡=3 风丸=3");
        ok(EvidenceText("换线 · 提醒 砾").Contains("11.7")&&EvidenceText("换线 · 提醒 卡夫卡").Contains("挡零")&&
            EvidenceText("换线 · 风丸").Contains("另留"),"浮栏核对单件与控场");
        ShowTestLine("换线 · 提醒 卡夫卡",1600,900);page("relay-hud",1600,900);
        if(Catalog.Sami){
            tap("换线 · 条件试算");
            ok(EvidenceText("换线 · 砾").Contains("重读")&&
               EvidenceText("换线 · 提醒 砾").Contains("多项"),"藏品与密文不猜叠加");
        }
        LunchReturn(true);Demo();ok(before==JsonSerializer.Serialize(run),"浮栏不改档");
        if(Catalog.Sarkaz){
            run.Bag.Clear();run.Bag.Add(new("终结的实相","收藏品"));
            run.StageId=Meal.Edit(run).Target="ro4_b_8";
            before=JsonSerializer.Serialize(run);
            MainRoute();tap("本局参谋");Open("砾=0 傀影=7");
            string alert=EvidenceText("换线 · 条件");
            ok(alert.Contains("终结的实相 ·")&&alert.Contains("解封")&&alert.Contains("翻倍")&&
               !alert.Contains("若有")&&!alert.Contains("黑棺"),"实相的莲座、解封和手撤 "+alert);
            tap("换线 · 条件试算");
            ok(EvidenceText("换线 · 砾").Contains("差 16")&&EvidenceText("换线 · 砾").Contains("正常计时")&&
               EvidenceText("换线 · 提醒 砾").Contains("36 秒"),"圣卫在场手撤核双倍，仍须看莲座");
            ShowTestLine("换线 · 条件",1366,768);page("relay-vessel",1366,768);
            tap("参谋 · 返回地图");ok(before==JsonSerializer.Serialize(run),"切场预览不改记录");
        }
    }
}
