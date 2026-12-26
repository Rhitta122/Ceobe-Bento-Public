// SPDX-License-Identifier: AGPL-3.0-only
using HB=Bento.Strategy.HopeBudget;
using XP=Tide.BattleExperience;
using Meal=Tide.LunchCoach;
namespace Tide;
public sealed partial class Shell {
    static void CheckFieldLedger(Action<bool,string> ok,string folder){
        using var log=File.CreateText(Path.Combine(folder,"field.csv"));
        log.WriteLine("id,level,xp,award,next,remain,hope,gain,other,price,left,bank_before_target,bank_after_target");
        void Row(string id,int lv,int xp,int reward,int next,int rem,int cash,int gain,int other,int cost,int left){
            var after=XP.After(lv,xp,reward,false);
            var target=cost>0?new HB.Aim(HB.Horizon.Together,cost):new HB.Aim();
            var account=HB.Account(cash,0,0,target);
            var budget=XP.Budget(account,after);
            ok(after==new XP.Result(next,rem,gain)&&budget is {} w&&w.Cash==cash+gain&&
               w.Gap==Math.Max(0,cost-cash-gain)&&w.Cash+other-cost==left&&
               HB.Account(w.Cash+other,0,cost,new()) is {Allowed:true} actual&&actual.Left==left,"实战分账 "+id);
            log.WriteLine($"{id},{lv},{xp},{reward},{next},{rem},{cash},{after?.Gain},{other},{cost},{left},{account?.Short},{budget?.Gap}");
        }
        // Numbers in the Other column are only counted on the actual voucher.
        // Zero-cost and retained tickets are not evidence of a spend or an empty budget.
        if(Catalog.Sami){
            Row("M1",2,3,16,2,19,10,0,0,7,3);
            Row("M2",7,31,27,7,58,7,0,0,7,0);
            Row("M3",8,38,50,9,13,0,8,0,3,5);
            ok(XP.After(7,58,50,false)==new XP.Result(8,38,7)&&XP.After(9,13,50,false)==new XP.Result(9,63,0),"同经验不可固定发希望");
            ok(XP.Trial(1,true,5)==16&&XP.Trial(5,false,5)==27&&XP.Trial(5,true,5)==50&&
               XP.Trial(5,true,5,6)==80&&XP.Trial(6,true,5,4)==70&&XP.Trial(6,true,5,8)==90,"加成条件试算，逐战只取整一次");
            ok(XP.Inferred(5)&&XP.Inferred(6)&&!XP.Inferred(4)&&XP.Trial(6,true,5,19)==null&&
               XP.Trial(5,true,4)==null&&XP.Source(6,4)=="","估算边界和手动覆盖");
        }else if(Catalog.Sarkaz){
            Row("K1",1,0,13,2,3,0,4,4,7,1);
            Row("K2",2,3,15,2,18,1,0,0,0,1);
            Row("K3",2,18,15,3,9,1,4,0,1,4);
            Row("K4",3,9,23,3,32,1,0,0,0,1);
            Row("K5",3,32,23,4,19,1,5,0,0,6);
        }else if(Catalog.Sui){
            Row("Y1-stored",1,0,13,2,3,1,4,0,0,5);
            Row("Y2-stored",2,3,13,2,16,5,0,0,0,5);
            Row("Y3",1,0,13,2,3,5,4,4,0,13);
            Row("Y4",2,3,15,2,18,13,0,1,1,13);
        }else{
            Row("B1",2,3,23,3,2,4,4,0,7,1);
            Row("B2",3,2,15,3,17,1,0,0,0,1);
            Row("B3",2,3,15,2,18,5,0,4,0,9);
            Row("B4",2,18,13,3,7,9,4,0,7,6);
        }
        // Paired counterfactual. Keep the squad and voucher fixed; isolate
        // the upgrade contribution, not the player's actual preference.
        var (level,progress,award,hope,goal,offer)=Catalog.Sami?(8,38,50,0,3,"斩业星熊"):
            Catalog.Sarkaz?(3,32,23,1,3,"幽灵鲨"):Catalog.Sui?(1,0,13,1,3,"红"):(2,3,23,4,7,"凯尔希·思衡托");
        var aim=new HB.Aim(HB.Horizon.Together,goal);
        var save=HB.Account(hope,0,0,aim);
        int need=CommandForecast.Need(level,false)-progress;
        var reached=XP.After(level,progress,award,false);
        var at=XP.Budget(save,reached)!.Value;
        var below=XP.Budget(save,XP.After(level,progress,need-1,false))!.Value;
        ok(XP.Breakpoint(save,level,progress,false).Contains($"拿 {need} 经验")&&below.Gap>0&&at.Gap==0&&
           XP.Budget(save,XP.After(level,progress,need,false))?.Gap==0,"距升级一经验时必须保留缺口");
        ok(XP.Breakpoint(HB.Account(1,1,1,aim),level,progress,false)==""&&
           XP.Breakpoint(save,10,0,false).Contains("满级")&&XP.Breakpoint(save,0,0,false)=="","无效、满级与手动预留");
        var reserve=HB.Account(hope,0,Math.Min(hope,Math.Max(0,at.SpendCap+1)),aim);
        if(reserve!.Value.Price>at.SpendCap)
            ok(XP.Budget(reserve,reached) is {Gap:1,SaveGap:0},"超出可花额度会挤占下券目标");
        var team=SampleCounters("","米格鲁","芬","克洛丝","安赛尔");
        if(Catalog.Sami)ok(Meal.AddMember(team,offer,1),"当前券目标已在队，按进阶核价");
        Meal.Edit(team).Target=Meal.Black?"ro6_b_6":Catalog.Sui?"ro5_b_5":Catalog.Sarkaz?"ro4_b_4":"ro3_b_6_b";
        using var picks=File.CreateText(Path.Combine(folder,"picks.txt"));
        void Offer(int money,bool payable,int hard=0){
            team.HudStats["希望"]=money+"/99";
            Meal.Edit(team).ReserveHope=hard;
            var field=Meal.Diagnose(team,Meal.Target(team));
            var slate=Meal.Compare(team,field,offer+"="+goal);
            var pick=slate.Options.Single();
            var note=Meal.LookAhead(team,field,slate,new());
            picks.WriteLine($"{money} / 预留 {hard}  {offer} {pick.Verb} {pick.Price}  {pick.Result.Status} {note.What} {note.Why}");
            ok(pick.Own==Catalog.Sami&&pick.Price==goal&&pick.Quoted&&pick.Result.Left==money-goal&&
               (payable?pick.Result.Status is Bento.Strategy.Actionability.Save or Bento.Strategy.Actionability.Take:
                  !pick.Spend&&note.What==HB.Intent.Hold&&pick.Result.Status==(hard==0?Bento.Strategy.Actionability.CannotPay:Bento.Strategy.Actionability.Save)),"实券报价边界对照 "+offer+" "+money+" "+hard);
        }
        Offer(below.Cash,false);Offer(at.Cash,true);Offer(at.Cash,false,at.Cash);
    }
}
