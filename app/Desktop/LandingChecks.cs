// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;
namespace Tide;

public sealed partial class Shell
{
    void ShowTestLine(string uid,int width=1366,int height=768)
    {
        if(!testing||!example)throw new InvalidOperationException();
        var root=(FrameworkElement)Content;
        root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
        var line=ThemeElements<TextBlock>(root).First(t=>t.Uid==uid);
        for(DependencyObject? view=line;view!=null&&view!=root;view=VisualTreeHelper.GetParent(view)){
            if(view is not ScrollViewer scroll||scroll.ScrollableHeight<=0)continue;
            var y=line.TranslatePoint(new Point(),scroll).Y;
            double top=Math.Max(0,y+scroll.VerticalOffset-scroll.ViewportHeight+line.ActualHeight+44);
            scroll.ScrollToVerticalOffset(top);root.UpdateLayout();
        }
    }
    void CheckLanding(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap)
    {
        if(!testing||!example)throw new InvalidOperationException();
        string goal=Meal.Black?"ro6_b_6":Catalog.Sui?"ro5_b_5":Catalog.Sarkaz?"ro4_b_7":"ro3_b_5";
        var focus=Catalog.Stages.Single(t=>t.id==goal);
        foreach(string who in new[]{"阿米娅","医疗阿米娅","近卫阿米娅"}){
            var form=SampleCounters(goal,who,"安赛尔");
            var view=Meal.Diagnose(form,null);
            var valid=BG.Actors[who];
            foreach(string voucher in BG.Jobs.Where(x=>x!=valid.job)){
                form.CoachTicket=voucher;
                bool alternate=voucher is "近卫" or "术师" or "医疗";
                Meal.Quote Offer(string entry)=>Meal.Compare(form,view,entry).Options.Single();
                string baseline=JsonSerializer.Serialize(form);
                var free=Offer(who+"=0");
                ok(free.Result.Bid.Eligible==alternate&&free.Own&&free.Verb=="进阶"&&free.Grade==2&&
                    free.Result.Bid.Member.Id=="阿米娅"&&free.Result.Bid.Promotion&&(!alternate||free.Result.Status!=Actionability.Invalid),
                    "跨职只按实际券面 "+who+" / "+voucher+" / "+free.Note);
                ok(!Offer(who).Result.Bid.Eligible&&!Offer("*"+who).Result.Bid.Eligible&&!Offer("+"+who+"=0").Result.Bid.Eligible,
                    "不估跨职、不临招或直升重复人 "+voucher);
                if(alternate){
                    ok(Offer(who+"=9").Result.Status==Actionability.CannotPay,"跨职仍须付得起");
                    ok(!Offer("安赛尔=0").Result.Bid.Eligible,"普通人不通用");
                    if(Catalog.Sui)ok(!Meal.Compare(form,view,who+"=0",Meal.Voucher.Candle).Options.Single().Result.Bid.Eligible,
                        "特殊秉烛不放开");
                }
                ok(baseline==JsonSerializer.Serialize(form),"不改形态、技能和余额");
            }
            form.CoachTicket=valid.job=="近卫"?"医疗":"近卫";
            var t=new BG.Ticket(who,Price:0);
            var alt=SampleCounters(goal);
            ok(!Meal.FormQuoted(alt,form.CoachTicket,t),"不得跨职业猜未招者");
            alt.Roster.Add(who);BG.SetRank(alt,who,-1);
            ok(!Meal.FormQuoted(alt,form.CoachTicket,t),"精英未知");
            BG.SetRank(alt,who,2);
            ok(!Meal.FormQuoted(alt,form.CoachTicket,t),"已满阶");
            BG.SetRank(alt,who,1);alt.Team.Add(who=="阿米娅"?"医疗阿米娅":"阿米娅");
            ok(!Meal.FormQuoted(alt,form.CoachTicket,t),"编队形态冲突，先核对");
            if(Catalog.Sami){
                var plan=BG.Build(form,BG.Resolve(form)!);
                string dual=valid.job=="医疗"?"突击协议":"远程协议";form.CoachTicket=dual;
                var p=BG.RankTicket(form,plan,dual,0,new[]{t}).Single();
                ok(p is {Promote:true,Cost:0,PriceSet:true}&&BG.RankTicket(form,plan,dual,0).All(q=>q.Person.name!=who),"双券只按明确报价");
                form.CoachTicket="重装";ok(!BG.Confirm(form,p),"换券之后旧进阶无效");form.CoachTicket=dual;
                ok(BG.Confirm(form,p)&&!BG.Confirm(form,p)&&BG.Rank(form,who)==2&&form.Roster.Count==2,"跨职业进阶仅确认一次");
            }
        }
        var r=SampleCounters(goal,"伊内丝","晓歌","逻各斯","酒神","电弧","稀音","深海色");
        ok(Meal.AddMember(r,"Friston-3",0),"免位干员");
        var v=Meal.Diagnose(r,focus);
        Meal.Landing[] Steps(int? cost,int? n,params Meal.Drop[] hand)=>Meal.Sequence(r,v,cost,n,hand);
        var trilogy=new Meal.Drop[]{new("伊内丝",20),new("晓歌",18),new("逻各斯",34)};
        VerifyNextHand(ok,r,v,trilogy);
        var first=Steps(99,8,trilogy);
        ok(first.Select(s=>s.Left).SequenceEqual(new int?[]{79,61,27})&&first[^1] is {Complete:true,Free:5},"逐笔按牌价");
        ok(Steps(71,3,trilogy)[^1] is {Complete:false,Left:-1}&&Steps(72,2,trilogy)[^1] is {Complete:false,Left:0,Free:-1},"费用与位置分开");
        ok(Steps(38,2,trilogy)[^1] is {Complete:false,Step:3,Left:-34,Free:-1},"双缺口");
        ok(Steps(37,3,trilogy)[^1] is {Complete:false,Step:2}&&Steps(null,9,trilogy).Length==1&&Steps(99,null,trilogy).Length==1,"遇到缺口立即停");
        ok(Steps(10,0,new Meal.Drop("Friston-3",3)).Single() is {Complete:true,Free:0,Left:7},"零余位可下免位干员");
        ok(Steps(99,8,new Meal.Drop("晓歌",null),trilogy[2]).Single().Spent==null&&
           Steps(99,8,trilogy[0],trilogy[0]).Length==0&&Steps(20,2,new Meal.Drop("夜莺",3)).Length==0&&
           Steps(99,-1,trilogy).Length==0&&Steps(99,3,new Meal.Drop("晓歌",-1)).Length==0,"无实价、非本名单、重复、越界不借位");
        var included=new Meal.TrialCrew("test",v.Active,true);
        included.Selected.Add("晓歌");
        var side=Meal.Diagnose(r,focus,false,included);
        ok(Meal.Sequence(r,side,99,8,trilogy).Length==0&&Meal.Sequence(r,side,18,1,trilogy[1]).Single().Complete,
            "本阶段只用已勾的人");
        var rigRun=SampleCounters(goal,"机械师");
        ok(Meal.CallFor(rigRun,"机械师",0,1)==null&&Meal.CallFor(rigRun,"机械师",1,3)==null,
            "结构性原理 · 天赋与技能尚未解锁");
        if(Meal.Black){
            var setup=Meal.CallFor(rigRun,"机械师",1,1);
            ok(setup is {Token:"结构性原理",CheckRig:true,Base:10,ConfirmPrice:true}&&setup.Summary.Contains("20 秒")&&
                setup.Test(10,1,true,10,null)==null&&setup.Test(10,0,true,10,null,false) is {Fits:false,Spare:-1}&&
                setup.Test(10,0,true,10,null,true) is {Fits:true,Spare:0},"结构性原理 · 装置单独查位");
            foreach(var invalid in new[]{
                new Goods("散轶诗简","收藏品",id:"wrong"),
                new Goods("散轶诗简","收藏品",used:true),
                new Goods("散轶诗简","收藏品"){Layers=0},
                new Goods("结构性原理","零件",id:"rogue_6_scrap_M_11")}){
                rigRun.Bag.Clear();rigRun.Bag.Add(invalid);
                ok(Meal.CallFor(rigRun,"机械师",1,1)==setup,"结构性原理 · 错号、已用、耗尽及同名零件均不提供减免");
            }
            rigRun.Bag.Clear();rigRun.Bag.Add(new("散轶诗简","收藏品",id:"rogue_6_relic_legacy_134"));
            var rig=Meal.CallFor(rigRun,"机械师",2,3);
            ok(rig is {Slots:0,Discount:5,Estimate:5,CheckRig:false}&&rig.Summary.Contains("30 秒")&&
                rig.Test(24,0,true,5,null) is {Fits:true,Left:19,Spare:0,Estimated:false}&&
                rig.Test(7,1,true,5,null) is {Fits:true,Left:2,Spare:1}&&rig.Test(4,0,true,5,null) is {Fits:false,Left:-1},
                "结构性原理 · 诗简免位不重减，两次落地与差一费");
            ok(rig!=null&&rig.Test(5,0,true,null,null)==null&&rig.Test(10,1,false,5,null)==null&&
                rig.Test(10,0,false,5,5) is {Fits:false,Spare:-1}&&rig.Test(10,1,false,5,5) is {Fits:true,Spare:0,Left:0},
                "结构性原理 · 本人未下时另算费用和部署位");
        }else ok(Meal.CallFor(rigRun,"机械师",2,3)==null,"结构性原理 · 不外推到其他主题");
        var cat=Meal.CallFor(r,"酒神",1,2)!;
        ok(cat is {Slots:0,Base:5}&&cat.Test(5,0,true,null,null) is {Fits:true,Spare:0,Left:0,Estimated:true}&&
           cat.Test(20,0,false,5,16) is {Fits:false,Spare:-1,Left:-1,Estimated:false},"猫5费免位，酒神本体另占");
        ok(Meal.CallFor(r,"酒神",0,2)==null&&Meal.CallFor(r,"酒神",2,1)==null&&
           Meal.CallFor(r,"电弧",1,3)==null&&Meal.CallFor(r,"稀音",-1,1)==null,"技能锁和阶段未知不借");
        var pet=Meal.CallFor(r,"电弧",2,3)!;
        var basePet=pet.AtMastery(Meal.TowerMastery.Inactive);
        ok(pet is {Base:16,Token:"桑特拉",Slots:1,Tile:"远程格"}&&basePet.Test(16,1,true,16,null) is {Spare:0,Left:0,Fits:true}&&
           basePet.Test(16,0,true,16,null,true) is {Fits:false}&&basePet.Test(15,1,true,null,null) is {Fits:false},"电弧三技能与最后一位");
        ok(Meal.CallFor(r,"电弧",1,1) is {Base:18,Token:"戴乌"}&&Meal.CallFor(r,"电弧",1,2) is {Base:16,Token:"赛柯"},"机械分技能");
        if(Catalog.Sui){
            ok(pet.CheckTower&&pet.Test(16,0,true,16,null)==null,"精通免位不明时先确认");
            var reduced=pet.AtMastery(Meal.TowerMastery.Discount);
            var final=pet.AtMastery(Meal.TowerMastery.FreeSlot);
            ok(reduced.Test(7,0,true,null,null) is {Left:0,Spare:-1,Fits:false}
              &&final.Test(7,0,true,null,null) is {Left:0,Spare:0,Fits:true},"第四层精通提升Ⅱ另核免位");
            ok(final.Test(16,1,false,7,10) is {Left:-1,Spare:0,Fits:false}
              &&reduced.Test(19,2,false,8,11) is {Left:0,Spare:0,Estimated:false},"实价已含全部修正，免位不免本人");
            ok(reduced.AtMastery(Meal.TowerMastery.Discount).Estimate==7&&pet.Estimate==16,
                "精通不重复减费，不改总览");
            var low=Meal.CallFor(r,"电弧",1,1)!;
            ok(low.AtMastery(Meal.TowerMastery.Discount).Estimate==9&&
              low.AtMastery(Meal.TowerMastery.FreeSlot)==low&&low.Test(9,1,true,null,null)==null
              &&low.Test(9,1,true,9,null) is {Fits:true},"戴乌按实价且精一不借提升Ⅱ");
            ok(!Meal.CallFor(r,"电弧",0,1)!.CheckTower&&!cat.CheckTower,"新入队尚未精一，不能套给酒神");
        }else ok(!pet.CheckTower&&pet.AtMastery(Meal.TowerMastery.FreeSlot)==pet,"其他主题机械不吃界园精通");
        var cam=Meal.CallFor(r,"稀音",2,2)!;
        ok(cam.CheckCamera&&cam.Test(12,5,true,5,null)==null&&cam.Test(12,5,true,5,null,true) is {Left:7,Spare:5}&&
            cam.Test(12,5,true,5,null,false) is {Left:7,Spare:4}&&Meal.CallFor(r,"稀音",1,2)!.Test(12,5,true,5,null,true)!.Spare==4,
            "首车核模组，后车另扣位");
        var tentacle=Meal.CallFor(r,"深海色",2,1)!;
        ok(tentacle.Test(5,1,true,null,null)==null&&tentacle.Test(5,1,true,3,null) is {Left:2,Spare:0,Fits:true},"深海色明示模组价");
        r.Bag.Add(new("散轶诗简","收藏品",id:"wrong"));
        ok(Meal.CallFor(r,"电弧",2,3)==pet,"其他主题旧编号不生效");
        r.Bag[0]=new("散轶诗简","收藏品",used:true);
        ok(Meal.CallFor(r,"电弧",2,3)==pet,"已用不生效");
        r.Bag[0]=new("散轶诗简","收藏品"){Layers=0};
        ok(Meal.CallFor(r,"电弧",2,3)==pet,"零层不生效");
        r.Bag[0]=new("散轶诗简","收藏品");
        var freePet=Meal.CallFor(r,"电弧",2,3)!;
        ok(freePet.Slots==0&&freePet.Estimate==(Meal.Black?11:16)&&freePet.Test(16,0,true,16,null)!.Fits,"本主题诗简占位与减费");
        if(Meal.Black)ok(Meal.CallFor(r,"酒神",1,2)!.Test(0,0,true,null,null)==null,"费用到底先确认");
        if(Catalog.Sui){
            r.Bag.Add(new("束伥索","收藏品"));
            var listed=Meal.CallFor(r,"电弧",2,3)!;
            ok(listed is {Estimate:11,ConfirmPrice:true,SlotUnknown:false}&&
                listed.AtMastery(Meal.TowerMastery.Inactive).Test(11,0,true,null,null) is {Left:0,Spare:0,Fits:true},
                "只减束伥索时11，诗简独立免位");
            var combined=listed.AtMastery(Meal.TowerMastery.Discount);
            ok(combined.Estimate==2&&combined.Test(2,0,true,null,null) is {Fits:true}
                &&combined.Test(2,0,true,3,null) is {Fits:false,Left:-1},"精通与束伥索为2，亮牌优先");
            r.Bag.Add(new("伥物房账簿","收藏品"));
            ok(Meal.CallFor(r,"电弧",2,3)!.AtMastery(Meal.TowerMastery.Discount).Test(2,0,true,null,null)==null,
                "多减费先核价");
        }
        r.Bag.Add(new(Meal.Black?"钝爪-先机":Catalog.Sami?"钝爪-拾柴":"钝爪-掠食","收藏品"));
        var cue=Meal.CrewIncome(r,v);
        ok(cue.Contains("晓歌")&&cue.Contains("伊内丝")&&cue.Contains(Meal.Black?"开技能":"在场")&&!cue.Contains("逻各斯"),"先锋回费不预支");
        string Saved()=>JsonSerializer.Serialize(run);
        run.Roster.Clear();run.Team.Clear();run.Elite.Clear();run.Bag.Clear();run.Lunch=null;
        run.Ending=null;run.BossGoal="";run.StageId="";run.SamiScouts=null;
        run.CoachTicket="近卫";run.Difficulty=15;run.HudStats["希望"]="8/14";
        run.Garden=Catalog.Sui?new():null;run.Sarkaz=Catalog.Sarkaz?new():null;
        Meal.Edit(run).Target=goal;
        foreach(string n in new[]{"酒神","稀音","医疗阿米娅","伊内丝","晓歌","逻各斯"})
            ok(Meal.AddMember(run,n,n=="医疗阿米娅"?1:2),"试算 "+n);
        ok(Meal.FixSkill(run,focus,"酒神",2)&&Meal.FixSkill(run,focus,"稀音",2),"指定预排技能");
        var initial=Saved();
        MainRoute();tap("本局参谋");lunchQuote="医疗阿米娅=0";tap("参谋 · 招募");tap("参谋 · 比较券面");
        page("form",1366,768);
        ok(EvidenceText("参谋 · 升变进阶").Contains("只计一人"),"升变说明到达实际券面");
        tap("参谋 · 打法");page("deploy",1366,768);
        void Fill(string key,string field,int n){
            tap(key+field);foreach(char digit in n.ToString())tap(key+"键 "+digit);
            tap(key+"键 完成");
        }
        const string catKey="落地 · 酒神 · ",carKey="落地 · 稀音 · ",order="落地顺序 · ";
        tap(catKey+"展开");tap(catKey+"本人在场");Fill(catKey,"可用费用",5);Fill(catKey,"剩余部署位",0);
        ok(EvidenceText(catKey+"结果").Contains("余 0 费 · 余 0 位"),"桌面猫无需额外席位");
        ShowTestLine(catKey+"结果");page("cat",1366,768);tap(catKey+"展开");
        tap(carKey+"展开");tap(carKey+"本人在场");Fill(carKey,"可用费用",12);Fill(carKey,"剩余部署位",5);
        ok(EvidenceText(carKey+"结果").Contains("确认首车"),"不默认已装模组");
        tap(carKey+"模组首车免位");ok(EvidenceText(carKey+"结果").Contains("余 5 位"),"免首位明示");
        tap(carKey+"追加或无模组");ok(EvidenceText(carKey+"结果").Contains("余 4 位"),"再一辆扣位");
        tap(carKey+"展开");
        if(Catalog.Sarkaz){
            tap("参谋 · 阶段试算");
            foreach(string name in trilogy.Select(z=>z.Name))tap("阶段名单 · "+name);
        }
        tap(order+"展开");
        foreach(string name in trilogy.Select(z=>z.Name))tap(order+name);
        Fill(order,"当前费用",99);Fill(order,"剩余部署位",8);
        foreach(var d in trilogy)Fill(order,d.Name+"实价",d.Price!.Value);
        ok(EvidenceText(order+"检查 3").Contains("余 27 费 · 余 5 位"),"真实控件连续三次扣费");
        ShowTestLine(order+"检查 3");page("order",1366,768);
        ShowTestLine(order+"检查 3",990,600);page("order-small",990,600);
        tap(order+"续排");
        ok(EvidenceText(order+"续排提示").Contains("伊内丝")&&EvidenceText(order+"检查 1").Contains("晓歌")&&
            EvidenceText(order+"检查 1").Contains("实价")&&EvidenceText(order+"检查 2")=="","实际按钮已扣的人不重复计算");
        Fill(order,"当前费用",31);Fill(order,"剩余部署位",2);Fill(order,"晓歌实价",13);Fill(order,"逻各斯实价",19);
        ok(EvidenceText(order+"检查 2").Contains("差 1 费"),"新价与新余额独立");
        ShowTestLine(order+"检查 2");page("reprice",1366,768);
        tap(order+"重核");
        ok(EvidenceText(order+"检查 1").Contains("实价")&&EvidenceText(order+"检查 2")=="","变价重填清除旧值");
        tap(order+"重排");
        ok(EvidenceText(order+"续排提示")==""&&EvidenceText(order+"检查 1")=="","重排彻底清空");
        foreach(string name in trilogy.Select(z=>z.Name))tap(order+name);
        Fill(order,"当前费用",99);Fill(order,"剩余部署位",8);
        foreach(var d in trilogy)Fill(order,d.Name+"实价",d.Price!.Value);
        tap(order+"当前费用");tap(order+"键 退格");tap(order+"键 清空");tap(order+"键 0");
        ok(EvidenceText(order+"检查 1").Contains("差 20 费")&&EvidenceText(order+"检查 2")=="","缺费停在第一步");
        tap(order+"展开");
        if(Catalog.Sarkaz)tap("参谋 · 阶段试算");
        tap("参谋 · 返回地图");Demo();TogglePanel("地图");OpenLunch(true);tap("参谋 · 打法");
        tap(order+"展开");tap(order+"伊内丝");Fill(order,"当前费用",19);Fill(order,"剩余部署位",1);
        Fill(order,"伊内丝实价",20);ShowTestLine(order+"检查 1",1600,900);page("landing-hud",1600,900);
        ok(previewHud&&mode=="参谋"&&EvidenceText(order+"检查 1").Contains("差 1 费"),"浮栏同一计算且上轮输入已清");
        Fill(order,"当前费用",23);tap(order+"晓歌");tap(order+"续排");
        ok(EvidenceText(order+"续排提示").Contains("伊内丝")&&EvidenceText(order+"检查 1").Contains("晓歌"),"浮栏按名字续排");
        ShowTestLine(order+"检查 1",1600,900);page("reprice-hud",1600,900);
        LunchReturn(true);Demo();
        ok(Saved()==initial,"名单、希望、地图、临时技能和快捷栏不落盘");
        run.Bag.Add(new("支柱-突破","收藏品"));
        string priorRun=Saved();
        MainRoute();tap("本局参谋");tap("参谋 · 打法");tap(catKey+"展开");tap(catKey+"连本人一起下");
        Fill(catKey,"可用费用",19);Fill(catKey,"剩余部署位",1);
        ok(EvidenceText(catKey+"结果").Contains("余 0 费"),"首放 · 酒神减费后能带猫落地 "+EvidenceText(catKey+"结果"));
        ShowTestLine(catKey+"结果");page("price-call",1366,768);
        Fill(catKey,"酒神实价",15);
        ok(EvidenceText(catKey+"结果").Contains("差 1 费"),"首放 · 改价覆盖本人减费");
        if(!Catalog.Sarkaz){
            tap(order+"展开");tap(order+"酒神");
            ok(EvidenceText(order+"首放 酒神").Contains("支柱-突破"),"首放 · 试排只提示，不代入实价");
            Fill(order,"酒神实价",16);
            ok(EvidenceText(order+"首放 酒神")=="","首放 · 输入实价后不重放估值");
        }
        tap("参谋 · 返回地图");ok(priorRun==Saved(),"首放 · 试算后不写局内存档");
        run.Bag.Clear();
        if(Catalog.Sui){
            ok(Meal.AddMember(run,"电弧",2)&&Meal.FixSkill(run,focus,"电弧",2),"界园战斗精通试算队员");
            run.Bag.Add(new("束伥索","收藏品"));
            string beforeTrial=Saved();
            const string turret="落地 · 电弧 · ";
            MainRoute();tap("本局参谋");tap("参谋 · 打法");tap(turret+"展开");tap(turret+"本人在场");
            Fill(turret,"可用费用",2);Fill(turret,"剩余部署位",0);
            ok(EvidenceText(turret+"结果").Contains("确认战斗")||EvidenceText(turret+"结果").Contains("核对战斗精通"),"没有确认精通不猜");
            tap(turret+"未生效");
            ok(EvidenceText(turret+"结果").Contains("差 9 费"),"单件束伥索");
            tap(turret+"减 9 费");
            ok(EvidenceText(turret+"结果").Contains("余 0 费 · 差 1 位"),"能付仍缺一位");
            tap(turret+"减费且免位");
            ok(EvidenceText(turret+"结果").Contains("余 0 费 · 余 0 位"),"赛柯2费免位");
            ShowTestLine(turret+"结果");page("tower-check",1366,768);
            Fill(turret,"赛柯实价",3);tap(turret+"减 9 费");
            ok(EvidenceText(turret+"结果").Contains("差 1 费 · 差 1 位"),"改精通仍优先保留牌面");
            tap(turret+"展开");tap(turret+"展开");tap(turret+"本人在场");
            ok(EvidenceText(turret+"结果").Contains("核对战斗精通"),"折叠清除精通试算");
            tap("参谋 · 返回地图");ok(beforeTrial==Saved(),"精通不写档");
            run.Bag.Clear();
        }
        CheckWish(ok,page,tap);
    }
}
