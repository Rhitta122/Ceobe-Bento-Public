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
        s.Battle.Mode=4;s.Battle.Custom=16;Nav(0);paint("custom",1100,680);
        ok(Seen("自定")&&Seen("0/36"),"手填含加减成的最终经验");
        tap("返回地图");ok(before==JsonSerializer.Serialize(run),"保持原档");
        Demo();TogglePanel("地图");tap("升级希望");
        ok(onHud!=null&&onHud.Battle.Cost==0&&onHud.Battle.Mode!=4,"浮栏不借桌面手填花费、经验");
        paint("floating",1280,720);tap("返回地图");TogglePanel("地图");Demo();
        ok(before==JsonSerializer.Serialize(run),"浮栏试算不提前记账");
    }
}
