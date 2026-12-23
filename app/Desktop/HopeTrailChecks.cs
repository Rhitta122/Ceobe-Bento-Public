// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using Ahead=Bento.Strategy.SquadHorizon;
using Hop=Bento.Strategy.SquadHorizon.Stop;
using K=Bento.Strategy.SquadHorizon.Kind;
namespace Tide;

public sealed partial class Shell
{
    static void CheckBranchRules(Action<bool,string> ok)
    {
        var r=SampleCounters("","安赛尔","米格鲁","芬","克洛丝");
        EndingRoute.Set(r,Array.Empty<int>(),true);
        r.HudStats["希望"]="5/5";
        var send=new Hop("A2","先行一步",K.Send);
        var fight=new Hop("B2","紧急作战",K.Hard);
        var hidden=new Hop("C2","待核",K.Check,Task:"亮路");
        var ending=new Hop("B2","先行一步",K.Goal,Task:"信物");
        var shop=new Hop("B2","诡意行商",K.Shop);
        var blank=new Hop("A1","经过",K.Choice);
        Meal.Trail? View(int? price,params Hop[] path){
            var field=Meal.Diagnose(r,Meal.Target(r));
            return Meal.TrailHope(r,field,Meal.Horizon(r,field,path),price);
        }
        string stamp=JsonSerializer.Serialize(r);
        ok(Meal.ShopHope(r,new[]{send,shop})=="派人可用 5，不派可用 7 希望。"&&
            Meal.ShopHope(r,new[]{fight,send,shop})==null&&Meal.ShopHope(r,new[]{send,send,shop})==null&&
            Meal.ShopHope(r,new[]{send,hidden,shop})==null&&Meal.ShopHope(r,new[]{send,shop with{NoOutlook=true}})==null,
            "同店比较不跨战斗、重派、隐格或失效路线");
        var trial=View(7,send,fight);
        ok(trial is {Ready:true,Plan:{Before:2,Threshold:true,After:7,Ceiling:7,Need:0}}&&
            trial.Choice.Contains(Meal.StayOption())&&trial.Choice.Contains("5/5 → 7/7")&&trial.Next.Contains("接线"),
            "不派能跨过报价，仍要准备下一战 "+trial);
        ok(View(7,send,hidden)?.Next.Contains("隐藏格")==true&&View(7,send,shop)?.Next.Contains("锭价")==true,
            "看不清不猜券，行商另需实付锭");
        ok(View(7,hidden,send) is {Interactive:false,Plan:null}&&View(7,ending) is {Interactive:false,Plan:null}&&
            View(7,send with{NoOutlook=true}) is {Interactive:false}&&View(7,send with{Exposed=true}) is {Interactive:false},
            "隐藏、前置、耗尽或生存风险不预测透支");
        ok(View(7,fight,send)?.Plan==null&&View(7,shop,send)?.Plan==null&&View(7,blank,send)?.Plan?.Threshold==true,
            "有战斗或交易先停，明确经过才往后看");
        ok(View(null,send)?.Ask==null&&View(13,send)==null&&View(-1,send)==null&&View(0,send)?.Verdict.Contains("仍占")==true,
            "未知和零价有别，报价超界不作答");
        ok(JsonSerializer.Serialize(r)==stamp&&Meal.Hope(r)==5,"条件收益不写入存档");
        Meal.Edit(r).ReserveHope=2;
        ok(View(7,send) is {Ready:false,Plan:{Before:4,Need:2,Free:5}} hold&&hold.Verdict.Contains("预留")&&
            View(5,send) is {Ready:true,Plan:{Threshold:true}},"手动预留独立，少花两点才跨线");
        ok(Meal.ShopHope(r,new[]{send,shop})=="派人可用 3，不派可用 5 希望。","商店比较两侧都留希望");
        r.HudStats["希望"]="5";
        ok(View(7,send)?.Plan is {Ceiling:null,After:7}&&Meal.RestInstead(r)==0,"只有余额不造上限，不给普通节点加权");
        r.HudStats["希望"]="5/4";
        ok(View(7,send)==null,"矛盾读数不试算");
        r.HudStats["希望"]="5/6";
        if(Catalog.Sarkaz){
            r.Sarkaz!.ScoutHope=true;r.Sarkaz.ScoutIdea=true;
            ok(View(6,send) is {Plan:{Entry:1,Landing:6,After:8,Ceiling:9,Free:6}}&&
                View(6,blank,send)?.Choice.Contains("6/7 → 8/9")==true,"未来遐想只加一次，归队构想另核");
            ok(Meal.ShopHope(r,new[]{send,shop})=="派人可用 4，不派可用 6 希望。","进格奖励两路均只加一次");
            r.Sarkaz.ScoutHope=false;
            ok(View(6,send) is {Plan:{Entry:0,After:7,Need:1}},"取消进格加成即重算");
        }
        if(Catalog.Sui){
            r.Floor=9;
            ok(View(7,shop) is {Interactive:false} side&&side.Next.Contains("烛火"),"残识交易不用外场估价");
            r.Floor=4;
            r.Garden!.OverHope=4;
            ok(View(7,send)?.Plan is {Start:4,After:6,Ceiling:null},"手改余额不拼上一次识图的分母");
            var gate=new Hop("A3","指点迷津",K.Choice);
            ok(View(7,gate) is {Plan:null,Ready:false} empty&&empty.Next.Contains("没登记"),"无留存不计减费");
            r.Bag.Add(new Goods("无封长盒","收藏品"));
            ok(View(7,send)?.Plan==null&&Meal.RestInstead(r)==0,"先核入卷或派人，不许两份收益");
        }
        if(Catalog.Sami){
            r.BossGoal="3";
            ok(View(7,send) is {Plan:null}&&Meal.RestInstead(r)==0,"征求凛视意见和普通希望互斥");
            foreach(string stage in new[]{"ro3_b_5","ro3_b_5_b"}){
                r=SampleCounters(stage,"安赛尔","米格鲁","芬","克洛丝");
                r.HudStats["希望"]="5/5";
                var target=View(null,send);
                ok(target is {Lure:true,Ask:7,Plan:{Threshold:true}}&&target.Verdict.Contains("酒神"),"对木裂按当前难度估首价 "+stage+" "+target);
                var here=Meal.Diagnose(r,r.Stage);
                ok(Meal.CounterPath(r,here,new[]{send})?.Contains("标准首招 7")==true,"进格前核对酒神预算");
                var test=View(6,send);
                ok(test is {Lure:false,Ask:6}&&!test.Verdict.Contains("酒神"),"手动试价不强绑干员");
                Meal.AddMember(r,"酒神",1);
                ok(View(null,send) is {Ask:null,Lure:false},"已有诱导不重收首招价");
            }
        }
        if(Meal.Black){
            var snow=send with{TravelAward=2};
            ok(Meal.ShopHope(r,new[]{snow,shop with{TravelAward=2}})=="派人可用 7，不派可用 9 希望。"&&
               Meal.ShopHope(r,new[]{shop with{TravelAward=2}})=="融雪到账后，可用 5 希望。","计入两段融雪后留够预留");
            ok(View(7,snow) is {Plan:{Landing:7,After:9,Ceiling:10,Free:7,Threshold:true}}&&
                View(7,blank with{TravelAward=2},send)?.Plan?.Landing==7,"融雪到格先加，休息单独加");
            var gate=new Hop("A1","险路尽头",K.Choice){TravelAward=2};
            ok(View(7,gate) is {Ready:false,Plan:null} g&&g.Next.Contains("离开后")&&g.Verdict.Contains("还差 2")&&
                View(7,gate with{Name="险路小径"})?.Next.Contains("带走")==true,"不预借出口行动力，也不混淆小径");
            EndingRoute.Set(r,new[]{3});
            ok(View(7,send) is {Plan:null}&&Meal.RestInstead(r)==0,"探索树源回来才拿信标");
        }
        r.Done=true;ok(View(7,send)==null,"结算后结束试算");
    }

    void TestTrailView(Action<bool,string> check,Action<string,int,int> page,Action<string> tap,string mark,int w,int h)
    {
        var body=(FrameworkElement)Content;
        StackPanel? Panel()=>ThemeElements<StackPanel>(body).SingleOrDefault(s=>s.Name=="TrailBudget");
        var card=Panel();
        var p=card?.Tag as Meal.Trail;
        if(p==null){
            check(Meal.Hope(run)==null||Meal.VerifyFirst(run)||Meal.ChainLocked(run),"预算未核不展示模拟");
            return;
        }
        string before=JsonSerializer.Serialize(run);
        if(p.Interactive){
            tap("沿途希望 · 定位");
            int cost=p.Ask??0;
            tap(cost==12?"沿途希望 · 少一":"沿途希望 · 多一");
            var updated=(Meal.Trail)Panel()!.Tag;
            check(updated.Ask==(cost==12?11:cost+1)&&updated.Now==p.Now&&updated.Verdict!="","调整目标价，仅刷新沿途差额 "+mark);
            ShowTestLine("沿途希望 · 差额",w,h);page("budget-"+mark,w,h);
            tap("沿途希望 · 还原");
            check((Meal.Trail)Panel()!.Tag==p,"还原初始建议 "+mark);
        }else{
            check(!ThemeElements<Button>(card!).Any(),"未核状态不出现可操作价格 "+mark);
            ShowTestLine("沿途希望 · 当前",w,h);page("budget-hold-"+mark,w,h);
        }
        check(before==JsonSerializer.Serialize(run),"切价无账本副作用 "+mark);
    }
}
