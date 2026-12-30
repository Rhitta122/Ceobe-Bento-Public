// SPDX-License-Identifier: AGPL-3.0-only
using HB=Bento.Strategy.HopeBudget;
using XP=Tide.BattleExperience;
namespace Tide;
public sealed partial class Shell {
    void CheckBattleEstimate(Action<bool,string> ok,Action<string,int,int> paint,Action<string> tap,string folder){
        ok(example&&testing&&target==null,"仅测试档");
        var before=JsonSerializer.Serialize(run);
        CheckFieldLedger(ok,folder);
        var aim=new HB.Aim(HB.Horizon.Together,6);
        var bill=HB.Account(6,1,3,aim);
        var low=XP.After(2,8,XP.Award(2,false,false),false);
        var high=XP.After(2,8,XP.Award(2,true,false),false);
        ok(low is {Level:2,Xp:20,Gain:0}&&high is {Level:3,Xp:2,Gain:4},"同层相同券面仅紧急过线");
        ok(XP.Budget(bill,low) is {Gap:3,SaveGap:0,SpendCap:0}&&XP.Budget(bill,high) is {Gap:0,Cash:7,SpendCap:4},
            "普通应留，能过紧急才可能够抓");
        ok(XP.Decision(bill,low,high).Contains("先留希望")&&XP.Decision(bill,high,high).Contains("不必")&&
            XP.Decision(bill,low,low).Contains("先存")&&XP.Decision(bill,low,null)=="","紧急独够、普通也够、都不够、未核");
        ok(XP.Budget(HB.Account(6,4,3,aim),high)==null&&XP.Budget(HB.Account(1,0,3,aim),high)==null,
            "升级不代付、硬预留不解锁");
        ok(XP.Budget(HB.Account(6,2,3,new(HB.Horizon.Separate,6)),high) is {Gap:1},
            "目标和手动预留分开");
        ok(XP.After(1,9,25,false) is {Level:3,Xp:0,Gain:8}&&XP.After(2,24,1,false)==null&&
            XP.After(2,0,null,false)==null&&XP.After(2,0,-1,false)==null&&XP.After(10,0,90,false) is {Gain:0,Xp:0},
            "多级、非法、缺值和满级");
        ok(XP.Award(0,false,false)==null&&XP.Award(8,false,false)==null&&
            XP.Award(5,true,true)==47&&XP.Award(3,true,false,true)==(Catalog.Sarkaz?28:(int?)null),
            "不套特殊层、五层经验与萨卡兹额外经验");
        if(Catalog.Sui)ok(XP.After(10,94,1,true) is {Level:11,Xp:0,Gain:8},"界园扩展过线");
        if(Catalog.Topic=="blackflow"){
            ok(XP.After(9,44,XP.Award(4,true,true),false) is {Level:9,Xp:83,Gain:0},"录像四层 44/95 即使满研究紧急也不足");
            ok(XP.After(4,37,XP.Award(3,false,false),false) is {Level:5,Xp:10,Gain:5},"录像三层 37/40 普通也够");
        }
        using(var file=File.CreateText(Path.Combine(folder,"thresholds.csv"))){
            file.WriteLine("floor,challenge,full,urgent,extended,level,progress,reward,next,remain,gain,cash,gap,savegap,limit");
            foreach(bool extra in Catalog.Sui?new[]{false,true}:new[]{false})
            foreach(bool bonus in Catalog.Sarkaz?new[]{false,true}:new[]{false})
            foreach(int floor in Enumerable.Range(1,Catalog.Names.Length-1))
            foreach(bool full in new[]{false,true})
            foreach(bool urgent in new[]{false,true}){
                int? reward=XP.Award(floor,urgent,full,bonus);
                for(int level=1;level<=CommandForecast.Limit(extra);level++){
                    int need=CommandForecast.Need(level,extra);
                    for(int progress=0;progress<Math.Max(1,need);progress++){
                        var r=XP.After(level,progress,reward,extra);var w=XP.Budget(bill,r);
                        file.WriteLine($"{floor},{bonus},{full},{urgent},{extra},{level},{progress},{reward},{r?.Level},{r?.Xp},{r?.Gain},{w?.Cash},{w?.Gap},{w?.SaveGap},{w?.SpendCap}");
                    }
                }
            }
        }
        if(!LunchCoach.Black)ok(XP.HuntBudget(1,HB.Account(2,0,1,new(HB.Horizon.Together,2)),2,23,false)=="",
            "其他主题不套用通常追猎");
        Nav(0);tap("升级希望");
        var s=onDesk!;s.Level=2;s.XP=8;s.Money=6;s.Target=3;s.Battle.Floor=2;s.Battle.Cost=3;s.Battle.Price=6;
        Nav(0);paint("branch",1366,768);paint("narrow",950,580);
        bool Seen(string text)=>ThemeElements<TextBlock>(page.Child).Any(x=>x.Text.Contains(text));
        ok(Seen("20/24")&&Seen("2/36")&&Seen("希望 +4"),"桌面两类对照");
        if(Catalog.Sami){
            s.Level=8;s.XP=38;s.Money=0;s.Battle.Floor=5;s.Battle.Cost=0;s.Battle.Price=3;s.Battle.Mode=5;
            Nav(0);paint("sami-late",1366,768);
            ok(Seen("紧急（估）")&&Seen("13/80")&&Seen("拿 37 经验")&&Seen("希望 +8"),"五层临界抓位");
            s.Battle.Floor=6;s.Battle.Blade=4;Nav(0);paint("blade",950,580);
            ok(Seen("+70 经验")&&Seen("按基础 36 推算"),"六层按断刃条件推算");
            s.Level=2;s.XP=8;s.Money=6;s.Battle.Floor=2;
        }
        if(LunchCoach.Black){
            var saved=run.Bag;int savedFloor=run.Floor;int home=run.Floor;
            var vip=new Goods("竞技场贵宾券","收藏品",id:"rogue_6_relic_fight_26");
            try{
                run.Floor=1;run.Bag=new(){new Goods("失落之钥","收藏品",id:"rogue_6_relic_legacy_93")};
                var keyXp=XP.Held(run);
                ok(keyXp.Percent==30&&keyXp.Preview(1,false,1)==17&&keyXp.Preview(1,true,1)==20&&
                   XP.After(2,3,keyXp.Preview(1,true,1),false)==new XP.Result(2,23,0)&&
                   XP.After(2,23,0,false)==new XP.Result(2,23,0),"黑流 · 一层失落之钥紧急 3→23，通常追猎仍差 1 经验");
                var reserved=HB.Account(2,0,1,new(HB.Horizon.Together,2));
                string Hunt(int floor,HB.Balance? quote)=>XP.HuntBudget(floor,quote,2,23,false);
                ok(new[]{1,2,4}.All(f=>Hunt(f,reserved).Contains("本券先不花，留给下张"))&&
                   new[]{0,3,5,6,7}.All(f=>Hunt(f,reserved)==""),
                   "黑流 · 仅非首领层的通常追猎，不将险路恶敌和未知层当零经验");
                ok(Hunt(1,HB.Account(5,2,3,new(HB.Horizon.Separate,2))).Contains("最多花 1 希望")&&
                   Hunt(1,HB.Account(4,1,2,new(HB.Horizon.Together,3))).Contains("最多花 1 希望")&&
                   Hunt(1,HB.Account(2,0,0,new(HB.Horizon.Together,3))).Contains("全留也差 1 希望"),
                   "黑流 · 硬预留与目标可分可合，不花仍差单独说明");
                ok(Hunt(1,null)==""&&Hunt(1,HB.Account(2,2,1,new(HB.Horizon.Together,2)))==""&&
                   Hunt(1,HB.Account(3,0,1,new(HB.Horizon.Together,2)))==""&&
                   Hunt(1,HB.Account(2,0,1,new()))==""&&XP.HuntBudget(1,reserved,2,24,false)==""&&
                   XP.HuntBudget(1,reserved,0,0,false)==""&&XP.HuntBudget(1,reserved,10,0,false)==""&&
                   XP.HuntBudget(1,reserved,2,23,true)=="",
                   "黑流 · 数据不明、无法支付、已够、无目标、满级和不适用状态不加追猎建议");
                s.Level=2;s.XP=23;s.Money=2;s.Battle.Floor=1;s.Battle.Mode=1;
                s.Battle.Cost=1;s.Battle.Price=2;
                Nav(0);paint("black-hunt",1366,768);paint("black-hunt-narrow",950,580);
                ok(Seen("失落之钥")&&Seen("普通 13→17")&&Seen("紧急 15→20")&&Seen("本券先不花，留给下张")&&
                   Seen("下券前需拿 1 经验"),"黑流 · 临界券桌面同时给出常规战和无经验追猎的预算");
                var firstPage=ThemeElements<TextBlock>(page.Child).Single(t=>t.Text.Contains("本券先不花，留给下张"));
                int viewCount=0;bool fits=true;
                for(DependencyObject? parent=firstPage;parent!=null;parent=VisualTreeHelper.GetParent(parent)){
                    if(parent is not System.Windows.Controls.ScrollContentPresenter scroller)continue;
                    var pos=firstPage.TranslatePoint(new Point(0,0),scroller);
                    viewCount++;
                    fits&=pos.Y>=-1&&pos.Y+firstPage.ActualHeight<=scroller.ActualHeight+1;
                }
                ok(firstPage.Visibility==Visibility.Visible&&firstPage.ActualHeight>0&&viewCount>0&&fits,"黑流 · 950×580 首屏看清追猎提醒");
                var huntTicket=TicketBattle(reserved,new CommandForecast.Meter(2,23));
                ok(huntTicket!=null&&ThemeElements<TextBlock>(huntTicket).Any(t=>t.Text.Contains("本券先不花，留给下张")),
                   "黑流 · 临界券在招募内使用相同追猎预算");
                s.Battle.Mode=4;s.Battle.Custom=0;Nav(0);paint("black-hunt-manual",1100,680);
                ok(!Seen("通常追猎，经验")&&Seen("自定")&&Seen("23/24"),"黑流 · 手填覆盖追猎分支");
                run.Floor=3;run.Floor=3;run.Bag=new(){vip};
                var buff=XP.Held(run);
                ok(buff.Percent==40&&buff.Preview(3,false,1)==24&&buff.Preview(3,true,1)==46&&
                   buff.Preview(3,true,0)==35&&buff.Preview(3,true,4)==null,"经验藏品 · 常规战先乘再取整，手填不重复加");
                ok(XP.After(6,11,buff.Preview(3,true,1),false)==new XP.Result(6,57,0)&&
                   XP.After(6,57,buff.Preview(3,true,1),false)==new XP.Result(7,38,6)&&
                   XP.After(7,38,buff.Preview(3,false,1),false)==new XP.Result(7,62,0),
                   "经验藏品 · 两紧急一普通，未结算不借希望");
                s.Level=7;s.XP=38;s.Money=0;s.Battle.Floor=3;s.Battle.Mode=1;
                s.Battle.Cost=0;s.Battle.Price=3;
                Nav(0);paint("black-exp",1366,768);paint("black-exp-small",950,580);
                ok(Seen("竞技场贵宾券")&&Seen("普通 17→24")&&Seen("紧急 33→46")&&Seen("62/75")&&
                   Seen("精英敌人生命 +10%"),"经验藏品 · 桌面显示代价与两种经验前后");
                var inside=TicketBattle(HB.Account(0,0,0,new(HB.Horizon.Together,3)),
                    new CommandForecast.Meter(7,38));
                ok(inside!=null&&ThemeElements<TextBlock>(inside).Any(x=>x.Text.Contains("竞技场贵宾券")),
                    "经验藏品 · 招募使用本局实际持有");
                run.Bag.Add(vip);
                Nav(0);paint("black-exp-conflict",1100,680);
                ok(XP.Held(run).Uncertain&&Seen("叠加待核")&&!Seen("62/75"),"经验藏品 · 无叠加依据不给折算额");
                run.Bag=new(){vip with{used=true}};
                ok(XP.Held(run).Percent==0&&XP.Held(run).Preview(3,false,1)==17,"经验藏品 · 用掉后恢复原表");
                run.Bag=new(){vip with{Layers=2}};
                ok(XP.Held(run).Uncertain,"经验藏品 · 层数不明等复核");
                run.Bag=new(){vip with{id="rogue_4_relic_fight_26"}};
                ok(XP.Held(run).Uncertain,"经验藏品 · 同名跨主题不套用");
                run.Bag=new(){vip};
                s.Battle.Mode=4;s.Battle.Custom=24;
                Nav(0);paint("black-exp-manual",1100,680);
                ok(Seen("自定")&&Seen("62/75")&&!Seen("普通 17→24"),"经验藏品 · 最终经验只用一次");
                ok(LunchCoach.RepriceHint("凛御银灰",1,2).Contains("一张")&&
                   LunchCoach.RepriceHint("凛御银灰",1,2).Contains("11 费")&&
                   LunchCoach.RepriceHint("凛御银灰",1,2).Contains("不能当成已经回费"),
                   "经验藏品 · 单张重排后实价与当前费用分开");
            }finally{
                run.Floor=home;run.Floor=savedFloor;run.Bag=saved;s.Level=2;s.XP=8;s.Money=6;s.Battle.Floor=2;s.Battle.Cost=3;s.Battle.Price=6;
            }
        }
        s.Battle.Mode=4;s.Battle.Custom=16;Nav(0);paint("custom",1100,680);
        ok(Seen("自定")&&Seen("0/36"),"手填含加减成的最终经验");
        tap("返回地图");ok(before==JsonSerializer.Serialize(run),"保持原档");
        Demo();TogglePanel("地图");tap("升级希望");
        ok(onHud!=null&&onHud.Battle.Cost==0&&onHud.Battle.Mode!=4,"浮栏不借桌面手填花费、经验");
        paint("floating",1280,720);tap("返回地图");TogglePanel("地图");Demo();
        ok(before==JsonSerializer.Serialize(run),"浮栏试算不提前记账");
    }
}
