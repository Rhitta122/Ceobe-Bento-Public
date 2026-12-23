// SPDX-License-Identifier: AGPL-3.0-only
using BG=Tide.BossGuide;
using Bento.Strategy;
using Meal=Tide.LunchCoach;
namespace Tide;

public sealed partial class Shell
{
    void CheckVoucherChoices(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap,string who,string draw)
    {
        string before=JsonSerializer.Serialize(run);
        string voucher=Catalog.Sui?"+伊内丝=7 冬时=0 晓歌=3":
            Catalog.Sarkaz?"傀影=7 砾=0 红=3":"灵知=7 铃兰=7 酒神=7 令=7 波登可=0";
        var f=Meal.Diagnose(run,run.Stage);
        Meal.Slate Read(string s)=>Meal.Compare(run,f,s);
        Meal.SeatVerdict? PickOne(string s,HopeBudget.Aim a=default)=>Meal.SeatChoice(run,f,Read(s),a);
        var plan=new HopeBudget.Aim(HopeBudget.Horizon.Together,4);
        var free=PickOne(draw.Replace("=5","=0"),plan);
        ok(free is {Fee:0,Left:8,Floor:4}&&free.Against.Contains("占券"),"换位 · 零价仍耗券");
        ok(PickOne(draw,plan)==null&&PickOne(draw,new(HopeBudget.Horizon.Last)) is {Left:3},"换位 · 后手与末券");
        ok(PickOne(draw+" 未识别角色")==null&&PickOne(draw+" "+draw.Replace("=5","=4"))==null&&
           PickOne(draw[..^2])==null,"换位 · 缺价、冲突、跳过");
        ok(PickOne(draw,plan with{Here=new(who,"首招",5,HopeBudget.Portion.Recruit)})==null,
            "换位 · 点名价不能被额外借用");
        var look=Read(voucher);
        var pick=Meal.SeatChoice(run,f,look,new());
        ok(look.Options.Length>=2&&pick!=null&&pick.Seen>0&&pick.Summary.Contains(pick.Name)&&pick.Against.Contains(pick.Out)&&
            pick.Fee+pick.Left==8&&pick.Top.Move.Opens&&pick.Slot==pick.Top.Move.Slot,
            "换位 · 本券独立换人方案 "+pick?.Summary);
        if(pick==null)throw new InvalidOperationException();
        ok(Meal.SeatLead(run,f,look,new())?.Offer==pick.Top.Offer,"换位 · 主提示同步");
        var spare=pick.Top with{Move=pick.Top.Move with{Thinner=new[]{Role.Air,Role.Heal}}};
        ok(pick.TradeOff(spare)=="换下"+spare.Move.Out+"后，稳定对空、续航少一份余量。"&&
            pick.TradeOff(spare with{Move=spare.Move with{Thinner=Array.Empty<Role>()}})=="","换人前区分少一份余量和岗位空缺");
        var first=pick.Top.Offer;
        ok(!pick.Advice(first).Contains("补位收益偏低")&&
           look.Options.All(q=>pick.For(q)!=null||q.Advice==pick.Advice(q)),
            "换位 · 消除同一人的矛盾引导，不动其余人");
        if(Catalog.Sarkaz)ok(pick is {Same:true,Secondary:"砾",Saved:7,Fee:7}&&pick.Depart==pick.Out&&
            pick.Compare.Contains("强度另核")&&(!pick.Economy||pick.Compare.Contains("只补这岗先看 砾")), "同位留希望 · 砾和傀影不比较伤害 "+pick.Compare);
        if(Catalog.Sui)ok(pick.Name=="伊内丝"&&pick.Summary.Contains("反隐")&&
            PickOne(voucher.TrimStart('+'))?.Name!="伊内丝","换位 · 只有实际解锁后才计常驻反隐");
        if(Catalog.Sami||Meal.Black){
            ok(pick.Name=="酒神"&&pick.Slot==(Catalog.Sami?2:1)&&!pick.Same&&pick.Saved==0&&!pick.Economy,
               "换位 · 不能拿低价标签覆盖该分支技能");
            ok(Meal.ReserveGap(run,f,look,plan).Contains("还差 3 希望")&&
               Meal.ReserveGap(run,f,look,new())==""&&
               Meal.ReserveGap(run,f,Read("酒神=7 铃兰"),plan)==""&&
               Meal.ReserveGap(run,f,Read("酒神=0"),plan)=="","换位 · 只核实价和已留后手");
            ok(PickOne("酒神=7 灵知=7 铃兰=7")?.Name=="酒神","换位 · 同价辅助券不靠输入次序");
        }
        void Open(){
            lunchQuote=voucher;tap("参谋 · 招募");tap("参谋 · 比较券面");
            ok(EvidenceText("满编 · 券首")==pick.Summary&&EvidenceText("满编 · 留与换")==pick.Against,
                "本次有开局与不招两种账");
            ok(EvidenceText("参谋 · 招募理由 "+pick.Name).Contains(pick.Advice(first)),"券面决定与单人卡片一致");
            ok(EvidenceText("满编 · 原位余量")==pick.TradeOff(pick.Top)&&
                EvidenceText("满编 · 低价余量")==(pick.Runner is {} sub?pick.TradeOff(sub):""),"两种换人方案各列原位代价");
            ok(EvidenceText("满编 · 低价")==pick.Compare,"同券只显示实际可比的另选");
        }
        MainRoute();tap("本局参谋");Open();
        page("choice",1366,768);
        if(pick.Runner is {} runner){
            string tag="满编 · "+runner.Offer.Name+" · ";
            tap(tag+"展开");
            ok(EvidenceText(tag+"预算").Contains("余 "+runner.Offer.Result.Left)&&
               EvidenceText(tag+"分工").Contains(runner.Move.Out),"另选展开对应自己的价格与换下人选");
            ShowTestLine(tag+"换后",990,600);page("choice-pair",990,600);
            tap(tag+"展开");
        }
        testLater!(4);
        ok(EvidenceText("满编 · 券首")!=pick.Summary&&EvidenceText("满编 · 低价")=="","试留后手撤销高价方案");
        if(Catalog.Sami||Meal.Black)ok(EvidenceText("备战 · 留足后手").Contains("还差 3 希望"),"同券保留下一张的希望");
        page("choice-hold",990,600);
        testLater!(0);
        ok(EvidenceText("满编 · 券首")==pick.Summary&&EvidenceText("备战 · 留足后手")=="","撤回后手实时重算");
        tap("参谋 · 返回地图");Demo();TogglePanel("地图");OpenLunch(true);Open();
        page("choice-hud",1600,900);
        LunchReturn(true);Demo();
        ok(before==JsonSerializer.Serialize(run),"同券试算和更换入口不写希望、持有、编队或技能");
    }

    void CheckSeats(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap)
    {
        if(!testing||!example)throw new InvalidOperationException();
        string goal=Meal.Black?"ro6_b_6":Catalog.Sui?"ro5_b_4_b":Catalog.Sarkaz?"ro4_b_4":"ro3_b_5_b";
        var target=Catalog.Stages.Single(s=>s.id==goal);
        string who=Catalog.Sui?"伊内丝":Catalog.Sarkaz?"砾":"酒神";
        string shown=(Catalog.Sui?"+":"")+who;
        string draw=shown+"=5";
        string[] names={"安赛尔","芙蓉","米格鲁","芬","克洛丝","梓兰","泡普卡","玫兰莎"};
        var r=SampleCounters(goal,names);
        r.CoachTicket=BG.Actors[who].job;
        Meal.Edit(r).Capacity=names.Length;
        r.Team.AddRange(names);
        Meal.SeatTable? Try(string? entry=null,HopeBudget.Aim plan=default){
            string before=JsonSerializer.Serialize(r);
            var f=Meal.Diagnose(r,target);
            var slate=Meal.Compare(r,f,entry??draw);
            var table=Meal.Exchange(r,f,slate,slate.Options.First(),plan);
            ok(before==JsonSerializer.Serialize(r),"同券换位不写账");
            return table;
        }
        VerifyOpeningRules(ok);CheckFirstCosts(ok);
        var first=Try();
        ok(first is {Live:true,Left:3}&&first.Rows.Length==names.Length&&first.Rows.Any(c=>c.Opens),
            "实际满编一次只换一人 "+first?.Caption+" "+string.Join(",",first?.Rows.Select(x=>x.Out+x.Reason)??Array.Empty<string>()));
        var initial=first!.Rows.First(c=>c.Opens);
        foreach(var row in first.Rows.Where(y=>y.Opens)){
            var h=row.Hands.Where(x=>x!="").ToArray();
            ok(h.Distinct().Count()==h.Length&&!h.Contains(row.Out)&&row.Lost.Length==0&&row.Slot>0,
                "旧人退出，不借双岗 "+row.Out);
        }
        ok(first.Rows.All(x=>x.Opens==(x.Start!=null)&&(!x.CheckStart||x.VerifyLoss)),"开局风险覆盖候选且不预选");
        if(!Catalog.Sui)ok(!first.Rows.Single(z=>z.Out=="芬").Opens,"不撤唯一回费");
        if(Catalog.Sami)ok(initial.Slot==2&&initial.Reason.Contains("落猫"),"木裂二技能");
        if(Meal.Black){
            ok(initial.Slot==1&&initial.Reason.Contains("束缚"),"畸症一技能");
            ok(first.Rows.Where(z=>z.Out is "安赛尔" or "芙蓉").All(z=>!z.Opens),"不拆两路治疗");
            r.Bag.Add(new("指中狼","收藏品"));ok(Try()?.Rows.Length==0,"待核指中狼");r.Bag.Clear();
        }
        if(Catalog.Sarkaz)ok(initial.NewPost==Role.Relief,"黑棺机动位");
        if(Catalog.Sui)ok(initial.NewPost==Role.Reveal&&!Try("伊内丝=5")!.Rows.Any(x=>x.Opens),"伊内丝要到精二才按稳定反隐接替");
        r.Cabinet=new();r.Cabinet.Pin(initial.Out);
        ok(Try()?.Rows.Single(x=>x.Out==initial.Out) is {Opens:false,Reason:var why}&&why.Contains("主力"),"用户主力先保留");
        r.Cabinet=null;
        r.Bag.Add(new Goods("试算归属","收藏品"){Recipients=new[]{initial.Out}});
        ok(Try()?.Rows.Single(x=>x.Out==initial.Out) is {VerifyLoss:true,Opens:true} owned&&owned.Note.Contains("藏品"),"定向藏品的受益者不预选");
        r.Bag.Clear();
        ok(Meal.FixSkill(r,target,initial.Out,initial.Old)&&Try()?.Rows.Single(x=>x.Out==initial.Out) is {PinnedOut:true,VerifyLoss:true},"指定技能有单独提示");
        Meal.FixSkill(r,target,initial.Out,0);
        r.Team.RemoveAt(0);ok(Try()?.Rows.Length==0,"半张编队不装作满编");
        r.Team.Clear();ok(Try() is {Live:false,Rows.Length:8},"只做拟编比较");
        ok(!Try(shown+"=9")!.Rows.Any(),"不足不花");
        ok(Try(who)?.Rows.Length==0,"缺实价不花希望");
        Meal.Edit(r).ReserveHope=3;
        ok(Try()?.Rows.Length>0,"刚好够且不动手填预留");
        ok(Try(null,new(HopeBudget.Horizon.Separate,1))?.Rows.Length==0,"额外留1才够下一张");
        ok(Try(null,new(HopeBudget.Horizon.Together,6))?.Rows.Length==0,"未来目标占用希望");
        Meal.Edit(r).ReserveHope=8;
        ok(Try()?.Rows.Length==0&&Try(shown+"=0")?.Rows.Length>0,"保留全部，免费单独核");
        Meal.Edit(r).ReserveHope=0;
        r.HudStats.Remove("希望");ok(Try()?.Rows.Length==0,"希望未知不花");
        r.HudStats["希望"]="8/14";r.HudStats["目标生命值"]="3/8";
        ok(Try()?.Rows.Length==0,"低血保过渡");
        r.HudStats["目标生命值"]="7/8";
        Meal.Edit(r).Capacity=9;ok(Try()==null,"多一个位不劝换");
        Meal.Edit(r).Capacity=0;ok(Try()==null,"未设上限不猜满编");
        Meal.Edit(r).Capacity=8;
        BG.SetRank(r,"克洛丝",-1);ok(Try()?.Rows.Length==0,"精英未知先核");
        BG.SetRank(r,"克洛丝",1);
        r.CoachTicket="医疗";ok(Try()==null,"职业不符");
        r.CoachTicket=BG.Actors[who].job;r.Team.AddRange(names);r.Lunch!.TeamOnly=true;
        var view=Meal.Diagnose(r,target);
        ok(Meal.Compare(r,view,draw).Options.Length==0,"只看编队模式不引导买人");
        r.Lunch.TeamOnly=false;
        ok(Meal.AddMember(r,who,1)&&Try(who+"=0")==null,"进阶不增加编队人头");
        run.Steps.Clear();run.Bag.Clear();run.Cabinet=null;run.CoachTicket=r.CoachTicket;
        run.Team.Clear();run.Roster.Clear();run.Elite.Clear();run.Ending=null;run.BossGoal="";
        run.HudStats["目标生命值"]="7/10";run.HudStats["希望"]="8/14";run.HudStats["护盾"]="0";
        run.StageId=goal;run.Difficulty=15;run.Floor=4;run.Lunch=null;run.SamiScouts=null;
        run.Sarkaz=Catalog.Sarkaz?new():null;run.Garden=Catalog.Sui?new():null;
        Meal.Edit(run).Target=goal;Meal.Edit(run).Capacity=names.Length;
        foreach(string n in names)Meal.AddMember(run,n,1);
        run.Team.AddRange(names);
        string saved=JsonSerializer.Serialize(run);
        string tag="满编 · "+who+" · ";
        void Open(){
            lunchQuote=draw;tap("参谋 · 招募");tap("参谋 · 比较券面");tap(tag+"展开");
            ok(EvidenceText("满编 · 券首").Contains(who),"换位入口在希望试算前");
            ok(EvidenceText(tag+"预算").Contains("已录编队")&&EvidenceText(tag+"预算").Contains("余 3"),"换位面板实际预算");
            tap(tag+initial.Out);
            ok(EvidenceText(tag+"分工").Contains(initial.Reason)&&EvidenceText(tag+"换后").Contains("试换后"),"按指定人显示换位收益");
        }
        MainRoute();tap("本局参谋");Open();
        ShowTestLine(tag+"边界");page("seat",1366,768);
        ShowTestLine(tag+"边界",990,600);page("seat-small",990,600);
        VerifyOpeningButtons(ok,page,tap,tag,false);
        string keep=first.Rows.First(x=>!x.Opens).Out;
        tap(tag+keep);ok(EvidenceText(tag+"分工").Contains(keep)&&EvidenceText(tag+"换后")=="","不可替换项也可看原因");
        ShowTestLine(tag+"边界");page("keep",1366,768);
        tap(tag+"展开");ok(EvidenceText(tag+"预算")=="","收起不保留假设");
        tap("参谋 · 返回地图");Demo();TogglePanel("地图");OpenLunch(true);Open();
        ShowTestLine(tag+"边界",1600,900);page("seat-hud",1600,900);
        VerifyOpeningButtons(ok,page,tap,tag,true);
        LunchReturn(true);Demo();ok(saved==JsonSerializer.Serialize(run),"桌面与浮栏测试不改编队和希望");
        CheckVoucherChoices(ok,page,tap,who,draw);
        string adjust=Meal.Black?"沙盘β":Catalog.Sui?"“摘花”":Catalog.Sarkaz?"巴别塔誓言":"支柱-突破";
        run.Bag.Add(new(adjust,"收藏品"));
        string priorRun=JsonSerializer.Serialize(run);
        MainRoute();tap("本局参谋");lunchQuote=draw;tap("参谋 · 招募");tap("参谋 · 比较券面");
        string cue="参谋 · 首放 "+who;
        ok(EvidenceText(cue).Contains(adjust),"首放 · 券面显示适用藏品 "+who+" "+EvidenceText(cue));
        ShowTestLine(cue);page("price-bid",1366,768);
        if(Meal.Black){
            tap(tag+"展开");tap(tag+initial.Out);
            const string key="开局 · ";
            tap(tag+key+"展开");tap(tag+key+"分守两路");
            ok(EvidenceText(tag+key+"估价 米格鲁").Contains("沙盘β"),"首放 · 满编对照修正每个人的费用");
            ShowTestLine(tag+key+"估价 米格鲁",990,600);page("price-compare",990,600);
        }
        ok(priorRun==JsonSerializer.Serialize(run),"首放 · 显示和试算不改实际持有");
        tap("参谋 · 返回地图");run.Bag.Clear();
        if(Meal.Black||Catalog.Sami){
            // A small hypothetical team. Test the warning in the real seat
            // picker, without retaining any gameplay or recognition inputs.
            run.Team.Clear();run.Roster.Clear();run.Elite.Clear();run.Lunch=null;
            Meal.Edit(run).Target=goal;Meal.Edit(run).Capacity=8;
            string cheap="预备干员-近战";
            var demo=new[]{cheap,"伊内丝","米格鲁","梓兰","克洛丝","安赛尔","芙蓉","玫兰莎"};
            foreach(string name in demo)ok(Meal.AddMember(run,name,1),"低费前排示例 "+name);
            run.Team.AddRange(demo);
            ok(Meal.FixSkill(run,target,"伊内丝",2),"第二手接线");
            saved=JsonSerializer.Serialize(run);
            MainRoute();tap("本局参谋");lunchQuote=draw;tap("参谋 · 招募");tap("参谋 · 比较券面");tap(tag+"展开");
            tap(tag+cheap);
            string k=tag+"开局 · ";
            ok(EvidenceText(k+"风险").Contains("首人挡一 10 → 11")&&EvidenceText(k+"风险").Contains("单人挡二 10 → 18"),
                "保留指定技能，换掉低费前排要补开局。"+EvidenceText(tag+"分工")+" "+EvidenceText(k+"风险"));
            tap(k+"展开");tap(k+"分守两路");
            void Input(string field,int value){
                tap(k+field);foreach(char c in value.ToString())tap(k+"键 "+c);tap(k+"键 完成");
            }
            Input("开场可用费",21);Input("剩余部署位",2);
            ok(EvidenceText(k+"原阵").Contains("余 0 费")&&EvidenceText(k+"换后").Contains("差 5 费"),"同样两个落点，换前够、换后缺");
            ShowTestLine(k+"换后");page("opener-risk",1366,768);
            Input("玫兰莎",10);
            ok(EvidenceText(k+"换后").Contains("余 0 费"),"按新到手的实价重新比较");
            tap(tag+"梓兰");
            ok(EvidenceText(k+"换后")=="","换人不沿用上次价格");
            ok(saved==JsonSerializer.Serialize(run),"实价改动只供本次试算");
        }
    }
}
