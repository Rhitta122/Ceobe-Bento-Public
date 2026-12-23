// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using Plan=Bento.Strategy.Reconstruction;
using Mode=Tide.LunchCoach.ForkInput;
namespace Tide;
public sealed partial class Shell
{
    void CheckFork(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap,Func<string,bool> has)
    {
        if(!testing||!example)throw new InvalidOperationException();
        const string key="取舍 · ";
        string Read(string name)=>EvidenceText(key+name);
        void Click(string name)=>tap(key+name);
        void Type(string name,string value){
            Click(name);foreach(char z in value)Click("键 "+z);Click("键 完成");
        }
        var profile=Meal.Theme;
        int[] goals=profile switch{6=>new[]{2,3},5=>new[]{2,4,5},4=>new[]{2,3,5},_=>new[]{2,3,4}};
        void Start(){
            run.Team.Clear();run.Roster.Clear();run.Elite.Clear();run.HudStats.Clear();
            run.StageId=run.BossGoal=run.CoachTicket="";run.Ending=null;run.Bag.Clear();
            run.Done=false;run.Lunch=null;run.SamiScouts=null;run.Steps.Clear();
            run.Garden=Catalog.Sui?new(){GoldChecked=true,LifeCap=9}:null;run.Sarkaz=Catalog.Sarkaz?new():null;
            run.Floor=profile switch{6=>5,5=>3,4=>4,_=>6};run.Difficulty=16;
            run.GoldOverride=profile switch{6=>9,5=>31,4=>15,_=>53};
            run.HudStats["希望"]="21/30";run.HudStats["目标生命值"]="6/9";run.HudStats["护盾"]="0";
            run.HudStats["抗干扰指数"]="3";run.HudStats["行动力"]="1";
            EndingRoute.Set(run,goals);
            foreach(var n in new[]{"米格鲁","安赛尔","克洛丝","酒神"}){Meal.AddMember(run,n,1);run.Team.Add(n);}
            var s=Meal.Edit(run);s.Capacity=9;s.ReserveGold=3;s.ReserveHope=2;
            lunchKind=Meal.Voucher.Normal;
            if(profile==6)Add("沙盘α","怦然信标");
            if(profile==5){Add("无封长盒","寅诗壶");}
            if(profile==4){Add("先知长角");run.Bag.Add(new("绝望","遗愿"));}
            if(profile==3)Add("树痕之盔","无垠赠礼","视界邀约","安玛的爱");
        }
        void Add(params string[] items){foreach(string name in items)run.Bag.Add(new(name,"收藏品"));}
        void Gone(string n){var i=run.Bag.FindIndex(m=>m.name==n);run.Bag[i]=run.Bag[i] with{used=true};}
        Meal.Junction Try(Mode? opts=null)=>Meal.Fork(run,opts??Mode.From(run));
        bool See(string value)=>Try().Lines.Any(i=>i.Key==value);
        ok(new TripCost.Stop(1,0,1,2,3,0).Enough==true&&new TripCost.Ink(0,3,0).Fits==true,"零价不新增预留缺口");
        Start();var s=Mode.From(run);var before=JsonSerializer.Serialize(run);
        var a=Try(s);
        ok(a.Current&&a.Lines.Count>0&&a.HoldHope==2&&a.Hold==3,"有目标且预留已读");
        ok(before==JsonSerializer.Serialize(run),"推演不写玩家状态");
        run.Done=true;ok(See("idle"),"结算后不重复花费");run.Done=false;
        run.Floor=0;ok(See("zone"),"区域不明先问");Start();
        EndingRoute.Set(run,Array.Empty<int>(),true);
        ok(See("idle"),"仅提醒不代选");
        Start();
        if(Meal.Black){
            ok(See("search")&&See("tune"),"单盘与信标分核");
            s.Out=0;s.Back=2;s.Price=4;
            ok(Try(s).Trip is {Spare:-1,Left:5,Enough:true}&&Try(s).Head.Key=="avoid","钱够，回程不够");
            s.Steps=2;
            ok(Try(s).Trip is {Spare:0,Enough:true}&&Try(s).Head.Key!="avoid","正好抵达");
            s.Price=7;ok(Try(s).Trip is {Spare:0,Enough:false}&&Try(s).Head.Key=="avoid","价格不能动用预留");
            s.Price=null;s.Steps=null;
            ok(Try(s).Trip is {Spare:null,Enough:null},"未知读数不能补齐");
            ok(Meal.RouteChoice(run,Meal.ChainAction.Quote)&&Meal.RouteChoice(run,Meal.ChainAction.Pay)&&Try().Hold==53,"真实报价与意向才预留");
            Add("沙盘β");ok(See("marked")&&Try().Hold==3,"自动标记释放额外预留");
            ok(Meal.RouteChoice(run,Meal.ChainAction.Lock)&&Try().Head.Key=="locked"&&Try().Trip==null,"锁战后停止预排");
            Start();run.Bag.Clear();run.Floor=2;
            s=Mode.From(run);s.Send="安赛尔";
            ok(Try(s).Team?.Lost.Contains(Role.Heal)==true&&Try(s).Head.Key=="move","派出唯一治疗有预警");
            run.Floor=5;EndingRoute.Set(run,new[]{2,4});Add("谒日之祈");
            ok(See("cross")&&!See("pact"),"先救人后跨区，未得契");
            Add("祭日之契");ok(See("pact")&&!See("cross"),"持契不复用加工品");
            EndingRoute.Set(run,new[]{2,3});ok(See("conflict3"),"救援与派出冲突");
            Start();EndingRoute.Set(run,new[]{1,3});Add("沙盘β");
            ok(See("regular")&&!See("marked")&&!Meal.RouteChoice(run,Meal.ChainAction.Lock)&&
                Meal.RouteChoice(run,Meal.ChainAction.NoTuning)&&See("skip"),"一接三即使双盘也保留原首领，可选不调谐");
            Start();EndingRoute.Set(run,new[]{2,4});
            ok(See("conflict4")&&!Meal.RouteChoice(run,Meal.ChainAction.Quote),"已持信标时不开放四线报价");
            Gone("怦然信标");Add("祭日之契");
            ok(Meal.Chain(run) is {CanLocate:true,Pair:false,Fourth:true}&&
                !Meal.RouteChoice(run,Meal.ChainAction.NoTuning),"二接四不借用二接三的预算与调谐");
            MainRoute();tap("本局参谋");tap("参谋 · 连打");
            page("fourth-open",950,580);
            ok(has("连打 · 报价")&&!has("连打 · 页2")&&!has("连打 · 削弱"),"二接四只开放适用按钮");
            tap("连打 · 报价");tap("连打 · 定位");
            ok(Try().Hold==53&&run.GoldOverride==9,"二接四另留定位费，不虚增余额");
            ok(Try().Head.Key=="short-mark"&&Try().Head.Why.Contains("44"),"定位与硬预留同算，明确缺额");
            page("fourth",1100,670);
            EndingRoute.Set(run,new[]{2,3});ok(Meal.ChainNote(run)?.Quote==null,"切换目标清理旧价");
            EndingRoute.Set(run,new[]{2,4});tap("参谋 · 连打");
            tap("连打 · 准备锁战");tap("连打 · 锁战");
            ok(Meal.ChainLocked(run)&&See("locked"),"二接四入战锁定");
            tap("连打 · 锁战");tap("参谋 · 返回地图");
            run.Floor=6;ok(!Meal.ChainLocked(run)&&See("pact")&&!See("cross"),"六层核熄日不回找加工品");
            ok(Try().Lines.Single(q=>q.Key=="pact").Fallback.Contains("转好"),"换场先核空位与轮换");
            Start();run.Floor=6;run.Bag.Clear();EndingRoute.Set(run,new[]{4});
            ok(Try().Head.Key=="check-exit"&&Try().Head.Fallback.Contains("若已到熄日"),"没录到契不自动判定 "+Try().Head.Key+" "+Try().Head.Title);
            run.GoldOverride=67;run.HudStats["行动力"]="1";run.HudStats["希望"]="3/91";
            Meal.Edit(run).Target="ro6_b_7";OpenEndings(4);before=JsonSerializer.Serialize(run);Click("打开结局");
            ok(Read("备选0").Contains("倒计时")&&Read("判断0").Contains("先确认"),"看到熄日也不凭预选写契");
            page("check-rotation",950,580);Click("返回");ok(before==JsonSerializer.Serialize(run),"不记已到、消耗或入队");
        }else if(Catalog.Sui){
            ok(a.Ink is {Fits:false,Left:1}&&a.Reset,"30 锭会侵入预留，清零单独算");
            s.Price=4;ok(Try(s).Ink is {Fits:true,Left:27},"看见优惠再算");
            s.Price=6;ok(Try(s).Ink is {Fits:null},"壶的异常价不推");
            s.Send="安赛尔";var team=Try(s).Team!;
            ok(team.Current.Names.Length==3&&team.Next.Names.Length==1&&team.Return?.Names.Length==4&&
                team.Lost.Contains(Role.Heal)&&team.Gained.Contains(Role.Heal),"画外、画内与解除禁用逐人重排");
            run.Garden!.Away.Add("安赛尔");
            ok(Try(s).Team?.Moving==""&&Try(s).Team?.Return?.Names.Length==3,"外部暂离不算回归");
            run.Garden.InScroll.Add("酒神");Add("无墨长卷","“小磨唧”","不息");
            run.Floor=8;s=Mode.From(run);
            ok(Try(s).Team?.Next.Names.Contains("酒神")==true&&Try(s).Team?.Next.Names.Length==3,"来去处允许重新选卷外和卷内");
            ok(Try(s).Lines.Single(n=>n.Key=="normal-final").Why.Contains("还需不赦"),"不息单件不够");
            Add("不赦");s.Shadow=true;
            ok(Try(s).Head.Key=="shadow"&&Try(s).Head.Why.Contains("两件齐了"),"点阴影后没有普通回退");
            Start();Add("云与漆");ok(See("conflict4"),"持有云与漆不能选卷");
            Gone("云与漆");ok(!See("conflict4"),"已消耗不重复算");
            foreach(int g in new[]{9,10}){
                run.Floor=g;ok(See("reset")&&!See("memory"),"岁兽残识内仍提示清空 "+g);
            }
            Add("追忆仪");ok(!Try().Reset&&See("clock"),"仪器不是录忆完成");
            Gone("追忆仪");ok(!Try().Reset&&!See("reset"),"消耗也不重复点睛");
        }else if(Catalog.Sarkaz){
            ok(See("bequest")&&See("verify-fee")&&See("crowns"),"遗愿和互戴、支付分别核对");
            s.VerticalKnown=true;s.Side=true;s.Refresh=1;s.Ideas=5;s.Load=15;s.Limit=16;
            ok(Try(s).Payment is {Blocked:true,Missing:1},"难度 16 纵移要三缕");
            s.Ideas=6;s.Load=18;ok(Try(s).Payment is {Blocked:false,Outlay:6,After.Ideas:0},"刷新、纵移与事件都够");
            s.Load=38;ok(Try(s).Payment is {Blocked:true,Relief:2},"抵达阻滞不能用后续支付倒解");
            run.Sarkaz!.BandId="rogue_4_band_26";s.Refresh=0;s.Load=15;s.Ideas=5;
            ok(Try(s).Head.Key=="roll-conflict"&&Try(s).Payment==null,"点刺免费不能预判目标");
            s.TruthOnMap=true;ok(Try(s).Payment is {Refresh:0,Outlay:5,Blocked:false},"已露只核路费和事件");
            s.InPlace=true;s.Ideas=2;ok(Try(s).Payment==null&&Try(s).Lines.Single(n=>n.Key=="event").Move.Contains("余 0"),"已到后按新余额算");
            run.Floor=9;ok(See("interlude")&&!See("verify-fee"),"断章内不触发长角");
            run.Floor=8;ok(See("last")&&!See("crowns")&&!See("verify-fee"),"终场不再回头");
            run.Floor=3;Gone("先知长角");EndingRoute.Set(run,new[]{4});Add("片瓣");
            ok(See("no-air"),"单名对空不可重复");
            Meal.AddMember(run,"杰西卡",1);
            ok(See("duel"),"复核两名对空");
            Add("阿纳萨羯磨");ok(See("duel-done")&&!See("event"),"已经有信物不重复付");
        }else{
            ok(See("invite")&&a.Plans[0] is {Losses:0,A:Plan.Pay.Resource,B:Plan.Pay.Helm,C:Plan.Pay.Gift},"头盔赠礼替代");
            run.Floor=5;ok(See("wait"),"五层不能先取流质");
            var helm=Try().Lines.Single(n=>n.Key=="wear");
            ok(helm.Move.Contains("已见萨米之熵")&&helm.Move.Contains("虚无之偶")&&helm.Fallback.Contains("轮换"),"头盔在包也要先看已到的实际关名");
            Add("维度流质");ok(Try().Head.Key=="bypass","五层已拿不再承诺三线");
            Gone("无垠赠礼");Gone("树痕之盔");s.Out=1;
            ok(Try(s).Plans[0].Losses==1&&Try(s).Plans.All(z=>z.Count(Plan.Pay.Love)<=1),"安玛的爱不能复用且希望有底线");
            s.Priority=Plan.Priority.Life;
            ok(Try(s).Plans[0].C==Plan.Pay.Love,"改保上限");
            s.Out=4;ok(Try(s).Plans.Length==0,"变道费用超过读数");
            s.Out=0;s.First=2;
            ok(Try(s).Plans[0].A==Plan.Pay.Done&&Try(s).Plans[0].Count(Plan.Pay.Love)==0,"中途重核剩余替代品");
            s.KeepLove=true;ok(Try(s).Plans[0].Losses==0,"确认剩余后可用");
            Start();run.Floor=5;Gone("无垠赠礼");EndingRoute.Mark(run,EndingBook.All[2],0,4);
            ok(Try().Lines.Single(z=>z.Key=="bottom").Why.Contains("覆盖"),"四层路网警告");
            Start();Gone("无垠赠礼");run.Floor=5;
            ok(See("no-net")&&!See("network")&&!See("wait"),"五层不劝重取路网");
            run.Floor=7;ok(See("recheck")&&!See("invite"),"七层不劝回找邀约");
            EndingRoute.Set(run,new[]{4});run.Bag.Clear();run.GoldOverride=6;
            Meal.Edit(run).ReserveGold=Meal.Edit(run).ReserveHope=0;
            run.HudStats["希望"]="22/117";run.HudStats["抗干扰指数"]="6";
            ok(Try().Plans[0] is {B:Plan.Pay.Loss,Losses:1},"不能把头盔当成默认已持有");
            Add("树痕之盔");
            ok(Try().Plans[0] is {Signal:3,Coins:6,Hope:2,B:Plan.Pay.Helm,Losses:0},"不交50，直交头盔前后余额");
            Gone("树痕之盔");
            foreach(string other in new[]{"迈入永恒前","拟打时光之沙","ro3_b_7_x","永恒之尘","哨兵",""}){
                run.StageId=run.BossGoal=Meal.Edit(run).Target=other;
                ok(!Try().AskRepairs&&See("repair"),"关名只做精确匹配 "+other);
            }
            foreach(string id in new[]{"时光之沙","迈入永恒","ro3_b_7","ro3_b_7_b"}){
                foreach(int source in new[]{0,1,2}){
                    run.StageId=source==0?id:"";run.BossGoal=source==1?id:"";
                    Meal.Edit(run).Target=source==2?id:"";
                    ok(Try().AskRepairs&&See("when")&&!See("repair")&&Try().Repairs==null,"七层关名待核 "+id+source);
                    var q=Mode.From(run);q.PastRepairs=false;
                    ok(Try(q).Plans[0].Losses==1&&!Try(q).AskRepairs,"尚未交仍可算 "+id+source);
                    q.PastRepairs=true;
                    ok(Try(q).Head.Key=="paid"&&Try(q).Plans.Length==0&&Try(q).Repairs==null,"确认过后不再预留 "+id+source);
                    run.Floor=5;ok(Try(q).Plans.Length>0,"五层不能跳过重构 "+id+source);run.Floor=7;
                }
            }
            OpenEndings(4);before=JsonSerializer.Serialize(run);Click("打开结局");
            ok(Read("先核")!=""&&Read("支付2")=="","预选首领不能当成交完");
            Click("未完");ok(Read("信物").Contains("树痕之盔")&&Read("支付2").Contains("空间碎片"),"50不足提示替代物");
            page("repair-check",950,580);
            Click("完成");ok(Read("停止")!=""&&Read("支付2")==""&&Read("判断0").Contains("现有"),"已过三步，无二次付款");
            ok(Read("末战").Contains("实际持有")&&Read("边界")=="","不再提示组合宣告或重新加入预算");
            page("repair-done",950,580);Click("未完");ok(Read("支付2")!="","误按可以撤回");
            Click("完成");Click("重填");ok(Read("先核")!="","重填重新确认");Click("返回");
            ok(before==JsonSerializer.Serialize(run),"重构试算不改信物与进度");
            MainRoute();tap("本局参谋");tap("参谋 · 招募");lunchQuote="斑点=0 梅=2";LunchRefresh(false);
            before=JsonSerializer.Serialize(run);Click("打开招募");
            ok(Read("券").StartsWith("先核实重构进度")&&Read("理由")=="","进度未明不展示招后可付");
            Click("完成");ok(!Read("券").Contains("重构")&&Read("支付1")=="","已交不再预算，回到实际券面");
            page("paid-voucher",1100,670);Click("返回");
            ok(before==JsonSerializer.Serialize(run)&&lunchQuote=="斑点=0 梅=2","重构不动希望券面");
            tap("参谋 · 返回地图");
        }
        if(Catalog.Sui){
            Start();EndingRoute.Set(run,new[]{2,5});run.Floor=9;
            ok(Try().Head.Move=="先核墨，再点睛。"&&See("reset"),"尚未清空时先核买墨余额");
            foreach(string item in new[]{"追忆仪","小磨唧","小磨叽"}){
                Start();EndingRoute.Set(run,new[]{2,5});run.Floor=9;
                run.GoldOverride=0;Add(item);
                var call=Try();
                ok(call.Head.Key=="ink-check"&&call.Head.Move.Contains("已过点墨")&&!call.Head.Fallback.Contains("点睛")&&
                    call.Head.Why.Contains("还差 30")&&!call.Reset,"点墨后重算补墨 "+item);
                Gone(item);ok(Try().Head.Move.Contains("已过点墨"),"消耗后仍不重复点墨 "+item);
            }
            Start();EndingRoute.Set(run,new[]{2,5});run.Floor=9;
            EndingRoute.Mark(run,EndingBook.All[4],0,9);
            ok(Try().Head.Move.Contains("已过点墨"),"已确认取得也不引导重复清空");
            Start();EndingRoute.Set(run,new[]{2});
            ok(!Try().Head.Fallback.Contains("点睛")&&!Try().Head.Move.Contains("点墨"),"只走二线不提醒五线消耗");
            Start();EndingRoute.Set(run,new[]{2,5});run.Floor=9;
            run.GoldOverride=32;Meal.Edit(run).ReserveGold=0;Add("小磨唧");
            OpenEndings(2);before=JsonSerializer.Serialize(run);Click("打开结局");
            ok(Read("判断0").Contains("已过点墨")&&Read("依据0").Contains("买后余 2"),"先录忆再付30，32余2");
            page("late-ink",950,580);Click("返回");
            ok(before==JsonSerializer.Serialize(run),"补墨预览不动余额");
        }else if(Catalog.Sarkaz){
            Start();EndingRoute.Set(run,new[]{2});run.Floor=5;run.Bag.Clear();
            Add("巴别塔誓言","人偶之家");Meal.Edit(run).Target="ro4_b_5";run.GoldOverride=60;
            ok(Try().Head.Key=="oath"&&Try().Head.Move.Contains("还在尾页")&&Try().Head.Move.Contains("魂灵朝谒")&&
                Try().Head.Why.Contains("别再加一次"),"实际价格不重复叠加誓言");
            OpenEndings(2);before=JsonSerializer.Serialize(run);Click("打开结局");
            ok(Read("判断0").Contains("已见朝谒")&&Read("依据0").Contains("+3"),"尾页之前、之后分开");
            page("oath-after",950,580);Click("返回");ok(before==JsonSerializer.Serialize(run),"不能凭目标关名补记提交");
            run.Floor=6;ok(See("crowns-past")&&!See("oath"),"换层不继续报名");
            foreach(int area in new[]{6,7}){
                Start();run.Floor=area;EndingRoute.Set(run,new[]{area==7?4:3,5});
                string end=area==7?"授法":"圣城";
                var last=Mode.From(run);last.LastOnly=true;
                ok(Try().LastCheck&&See("bequest")&&!See("last-only"),"路径未确认不判错过 "+end);
                if(area==7){
                    ok(Try(last).Head.Key=="conflict4","即使只剩首领也不覆盖真实分支冲突");
                    Gone("先知长角");Add("阿纳萨羯磨");
                }else Add("时与光");
                var check=Try(last);
                ok(check.Head.Key=="last-only"&&check.Head.Title.Contains(end)&&
                    check.Lines.All(n=>n.Key!="bequest"),"无事件就先守 "+end);
                Gone("绝望");ok(Try(last).Head.Key=="last-only"&&!See("bequest"),"遗愿已耗不复用 "+end);
                Add("无终之钥");ok(!Try(last).LastCheck&&See("key")&&Try(last).Lines.All(n=>n.Key!="last-only"),"有钥匙不劝放弃 "+end);
                run.Floor=8;ok(Try(last).Head.Key=="last","进入终战不回找 "+end);
            }
            Start();run.Floor=7;EndingRoute.Set(run,new[]{4,5});run.Bag.Clear();run.Bag.Add(new("停止","遗愿"));
            OpenEndings(4);before=JsonSerializer.Serialize(run);Click("打开结局");
            var note=Read("事件机会");
            ok(has(key+"只剩首领")&&note.Contains("不保证"),"四接五保留未知事件"+(note.Contains("不保证")?"":" "+run.Floor+" "+Read("标题0")+" "+note));
            Click("只剩首领");
            ok(Read("标题0").Contains("授法")&&Read("依据0").Contains("不等于"),"核完余路不预支铸钥");
            page("end-of-road",950,580);Click("重填");
            ok(!Read("标题0").Contains("余路"),"余路更改能撤销");
            Click("只剩首领");Click("返回");Click("打开结局");
            ok(!Read("标题0").Contains("余路"),"离开页面清空未记录条件");
            Click("返回");ok(before==JsonSerializer.Serialize(run),"余路试算不改变事件与背包");
        }
        Start();
        OpenEndings(goals[0]);page("endings",1080,650);
        before=JsonSerializer.Serialize(run);
        Click("打开结局");ok(Read("判断0")!="","结局入口可达");
        page("branch",1280,720);
        switch(profile){
            case 6:
                Type("去店消耗","0");Type("到出口","2");Type("商品价格","4");
                ok(Read("依据0").Contains("差 1")&&Read("依据0").Contains("余 5"),"行动不足时金额仍独立 "+Read("依据0"));break;
            case 5:
                Type("壶的实价","4");Click("派安赛尔");
                ok(Read("依据0").Contains("失去续航")&&Read("人数回归").Contains("4 人"),"入卷有代价");break;
            case 4:
                Click("纵移");Type("刷新实价","1");Type("构想","6");Type("总负荷","18");Type("临界点","16");
                ok(Read("依据0").Contains("事件 −2"),"到达和支付顺序 "+Read("依据0"));break;
            case 3:
                Type("途中消耗","1");Click("保护3");
                ok(Read("支付1").Contains("安玛")&&Read("支付3").Contains("赠礼"),"一物只交一次 "+Read("支付1"));break;
        }
        page("cost",1160,680);page("small",950,580);
        if(profile==4){Click("已刷");ok(Read("判断0").Contains("先别"),"真相已露旧读数清空");Click("已到");Type("到达后构想","2");ok(Read("判断0").Contains("余 0"),"到达重读 "+Read("判断0"));}
        if(profile==3){Click("阶段2");ok(Read("支付1").Contains("已过")&&has(key+"仍有"),"阶段二重读");}
        if(profile==5){Click("派安赛尔");ok(Read("人数下战").Contains("0 人"),"可撤销试送");}
        Click("重填");Click("返回");
        ok(has(key+"打开结局")&&before==JsonSerializer.Serialize(run),"还原原页，试算不入档");
        MainRoute();tap("本局参谋");tap("参谋 · 路线");Click("打开参谋");
        ok(Read("顺序")!="","路线入口可达");Click("返回");
        tap("参谋 · 招募");lunchQuote="斑点=0 梅=2";LunchRefresh(false);
        before=JsonSerializer.Serialize(run);
        Click("打开招募");ok(Read("券")!="","券面可对照 "+Read("券"));
        ok(Read("转向")!="","目标牌没来可核过渡 "+Read("转向"));
        if(Read("券").Contains("试补"))ok(Read("理由")!="","当前报价保留限制 "+Read("理由"));
        page("draft",1100,670);Click("返回");
        ok(before==JsonSerializer.Serialize(run)&&lunchQuote=="斑点=0 梅=2","保留报价，试算不改希望");
        tap("参谋 · 返回地图");Demo();tap("本局参谋");tap("参谋 · 路线");Click("打开参谋");
        ok(Read("顺序")==EndingRoute.Chain(run),"浮栏入口同路线");page("overlay",1366,768);
        run.Floor=1;Click("重填");ok(Read("变动")!=""&&Read("判断0")=="","场景变化清空试算");
        Click("返回");tap("参谋 · 返回地图");
    }
}
