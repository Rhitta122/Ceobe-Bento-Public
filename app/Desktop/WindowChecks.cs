// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using Calc=Bento.Strategy.HopeBudget;
using BG=Tide.BossGuide;
namespace Tide;
public sealed partial class Shell
{
    static void TimingCases(Action<bool,string> ok)
    {
        if(!Catalog.Sarkaz){
            var pair=SampleCounters("","银灰","伊内丝","米格鲁","克洛丝","流明");
            pair.Floor=5;pair.HudStats["希望"]=Catalog.Sui?"6/12":"9/12";
            pair.HudStats["目标生命值"]="7/10";
            Meal.Edit(pair).Target=Meal.Black?"ro6_b_5":Catalog.Sui?"ro5_b_9_d":"ro3_b_5_b";
            string ticket=Catalog.Sui?"史都华德=0 格雷伊=0 艾雅法拉=6 远山=0":"安德切尔=0 白雪=0 红云=0 维什戴尔=6";
            Calc.Reading Price(string text,Calc.Aim? aim=null){
                var z=Meal.Diagnose(pair,Meal.Target(pair));
                return Meal.LookAhead(pair,z,Meal.Compare(pair,z,text),aim??new());
            }
            var check=Price(ticket);
            ok(check.What==Calc.Intent.Trade&&check.Other is {Price:0}&&check.Foregone.Contains(Role.Burst)&&HopeMath(check,new()).Contains("可省 6"),"稳定岗相同，不能只因条件爆发就多花六希望");
            ok(Price(ticket,new(Calc.Horizon.Last)).Other==null,"已标末券保留末券选择");
            ok(Price(ticket+" 不明候选").Other==null,"券面歧义不暗示付费替代");
            Meal.Edit(pair).ReserveHope=5;
            ok(Price(ticket).What!=Calc.Intent.Use,"手动留希望先保护");
            Meal.Edit(pair).ReserveHope=0;
            pair.HudStats["目标生命值"]="2/10";
            ok(Price(ticket).Other==null,"先保住低生命阵容");
        }
        string[] baseTeam={"安赛尔","米格鲁","芬","克洛丝"};
        var dance=Meal.Member("铃兰",1).Options.Single(t=>t.Slot==2);
        ok(dance.Coverage(Role.Burst)==0&&dance.Coverage(Role.Area)>0&&dance.Coverage(Role.Control)>0,"儿时的舞乐常驻多目标，保留控制和群攻，不冒充定时爆发");
        var stance=Meal.Member("银灰",1).Options.Single(t=>t.Slot==2);
        ok(stance.Coverage(Role.Burst)==0&&stance.Coverage(Role.Guard)>0&&Meal.Member("银灰",2).Options.Single(t=>t.Slot==3).Coverage(Role.Burst)==2,"雪境生存法则保留承伤，真银斩另计爆发");
        var f=SampleCounters("",baseTeam);
        var slots=Meal.People.Value.Keys.SelectMany(name=>Meal.Spotters(name).Select(t=>(name,t))).ToArray();
        ok(slots.Length==12&&slots.Select(s=>s.name).Distinct().Count()==10,"本版 10 人、12 种反隐条件");
        foreach(var (name,t) in slots)
            ok(t.Slot==0||Meal.People.Value[name].skills[t.Slot-1].phase==t.Rank,"反隐阶段 "+name+t.Slot);
        Meal.Edit(f).Target=Meal.Black?"ro6_b_1":Catalog.Sui?"ro5_b_4_b":Catalog.Sami?"ro3_b_5":"ro4_b_5";
        f.HudStats["希望"]="9/14";
        Meal.Field View()=>Meal.Diagnose(f,Meal.Target(f));
        string Cue(string name,int rank,int slot)=>Meal.RevealCue(f,View(),name,rank,slot,false);
        string Step(string row,Calc.Aim? aim=null){
            var v=View();
            return Meal.UpgradeCue(f,v,Meal.Compare(f,v,row),aim??new());
        }
        var before=JsonSerializer.Serialize(f);
        if(Catalog.Sui||Meal.Black){
            ok(Cue("银灰",1,2)==""&&Cue("银灰",2,1).Contains("持续反隐"),"银灰不是精一常驻");
            ok(Cue("伊内丝",1,2)==""&&Cue("伊内丝",2,2).Contains("影哨"),"伊内丝的自身隐匿不是反隐");
            ok(Cue("铅踝",1,1).Contains("队友")&&Cue("稀音",0,1).Contains("八格"),"本人可打与摄影车不同");
            ok(Cue("月禾",1,2).Contains("另选1技")&&Cue("号角",1,1).Contains("远程"),"技能与落点");
            ok(Cue("凛御银灰",1,3).Contains("六个")&&Cue("凛御银灰",2,3).Contains("扩大")&&Cue("真言",1,2)=="","不混同形态与未解锁技能");
            ok(Cue("双月",0,1).Contains("幻影")&&Cue("双月",1,2).Contains("周围")&&Cue("极境",1,2).Contains("锁定"),"时段性反隐");
        }
        ok(Step("银灰")==""&&Step("银灰=7 未核姓名")==""&&Step("*银灰")==""&&Step("+银灰=7")=="","估价、漏字、临招和直升不当作正常首招");
        ok(Step("银灰=7",new(Calc.Horizon.Last))=="","最后一次机会不等第二券");
        ok(JsonSerializer.Serialize(f)==before,"只做券面试算");
        if(Catalog.Sui){
            string shown=Step("银灰=7");
            ok(shown.Contains("精二才有反隐")&&shown.Contains("余 2")&&shown.Contains("差 1")&&shown.Contains("不保证"),"实价 7，标准进阶 3，9 希望不能立刻补上");
            ok(Step("银灰=7",new(Calc.Horizon.Together,3))=="","同时存希望");
            Meal.Edit(f).ReserveHope=3;ok(Step("银灰=7")=="","手填硬留");
            Meal.Edit(f).ReserveHope=0;f.StageId="ro5_b_4_b";ok(Step("银灰=7")=="","已到场不等下一张券");
            f.StageId="";f.HudStats["目标生命值"]="2/10";ok(Step("银灰=7")=="","危急先稳");
            f.HudStats["目标生命值"]="8/10";
            Meal.AddMember(f,"极境",1);Meal.FixSkill(f,Meal.Target(f),"极境",1);
            ok(Meal.ReadyReveal(f,View()).Contains("锁别技"),"已锁同一干员其他技能要明说");
            Meal.FixSkill(f,Meal.Target(f),"极境",2);
            ok(Meal.ReadyReveal(f,View()).Contains("锁定")&&View().Prep?.Gap==Role.Reveal,"极境不填常驻反隐");
            Meal.Edit(f).Target="ro5_b_9_e";var v=View();
            ok(v.Tactics.Any(s=>s.Contains("20%")&&s.Contains("九名"))&&v.Fit.Needs.Any(n=>n.Role==Role.Reveal),"役群兽留反隐给朔壳倒下后");
            Meal.Edit(f).Target="ro5_b_9_d";v=View();
            ok(v.Tactics.Any(s=>s.Contains("10%"))&&!v.Tactics.Any(s=>s.Contains("九名")),"其余止变不移植役群兽参数");
            Meal.Edit(f).Target="ro5_b_7";ok(Step("银灰=7")=="","末狩不拿卷外人试排");
        }
        if(!Meal.Black)return;
        var rich=SampleCounters("ro6_b_6","安赛尔","米格鲁","芬","克洛丝","调香师","史都华德","泡普卡","暗索");
        Meal.Field Core()=>Meal.Diagnose(rich,rich.Stage);
        const string names="*酒神 梓兰=0 铃兰=7";
        Meal.Slate Offer(string row=names)=>Meal.Compare(rich,Core(),row);
        bool Up(string row=names)=>Offer(row).Options.Any(q=>q.Mechanism==Meal.EchoMove);
        var free=Offer();var lead=free.Options[0];
        ok(lead.Name=="酒神"&&lead.Price==0&&lead.Spend&&lead.Result.Slot==1&&lead.Mechanism==Meal.EchoMove,"畸症仅在基本分工已齐后比较零希望酒神");
        ok(Meal.CompareCounter(rich,Core(),free,new()).Contains("束缚")&&Meal.LookAhead(rich,Core(),free,new()).Why.Contains("束缚"),"畸症不串木裂改道");
        ok(!Up("酒神=7 梓兰=0")&&!Up("酒神 梓兰=0")&&!Up(names+" 未核姓名"),"有代价不照搬免费例");
        rich.Bag.Add(new("指中狼","收藏品"));ok(!Up()&&Meal.CoreAdvice(rich,Core(),Core().Prep!).Contains("归属"),"指中狼先核对");
        rich.Bag.Clear();Meal.Edit(rich).Capacity=4;ok(!Up(),"没有空位");
        Meal.Edit(rich).Capacity=0;rich.HudStats["目标生命值"]="2/10";ok(!Up(),"危急保命优先");
        rich.HudStats["目标生命值"]="8/10";rich.StageId="ro6_b_5";ok(!Up(),"限制精确分支");
        rich.StageId="ro6_e_t_4";ok(Core().Tactics.Any(t=>t.Contains("流泪小子")),"合伙人会议脱挡即隐匿");
        rich.StageId="ro6_b_6";Meal.AddMember(rich,"酒神",1);Meal.FixSkill(rich,rich.Stage,"酒神",2);
        ok(!Up()&&Meal.CoreAdvice(rich,Core(),Core().Prep!).Contains("锁了别的"),"尊重锁技，不为已有的酒神再招");
        TimingPaths(ok);
    }
    static void TimingPaths(Action<bool,string> ok)
    {
        var r=SampleCounters("","芬","安赛尔","米格鲁","克洛丝");
        var e=new Expedition{Here=0,Floor=4,Energy=6,Life=7,Shield=0,Hope=2,HopeCap=3,
            Cells=new[]{new Cell(0,0,Bento.Strategy.Place.Clear),new Cell(0,1,Bento.Strategy.Place.Dispatch),new Cell(0,2,Bento.Strategy.Place.Clear),new Cell(0,3,Bento.Strategy.Place.Exit)},
            Roads=new[]{new Road(0,1,false),new Road(1,2,false),new Road(2,3,false)}};
        Expedition Tile(int n,Place k){
            var copy=e.Cells.ToArray();copy[n]=copy[n]with{Type=k};return e with{Cells=copy};
        }
        Meal.Departure? Read(Expedition scene,bool uncertain=false)=>Meal.DispatchWindow(r,scene,RoutePlanner.Plan(scene).Best,uncertain);
        var original=JsonSerializer.Serialize(r);
        ok(Read(e) is {Last:true,Battles:0} rest&&rest.Advice.Contains("2/3 → 4/5"),"到出口前可不派，希望和上限各加两点");
        ok(Read(e with{Reroll=true}) is not {Last:true}&&Read(e,true) is {Hold:true},"地形和方针不明不建议派");
        ok(Read(Tile(2,Bento.Strategy.Place.Fight)) is {FirstGuard:2,Last:false}&&Read(Tile(3,Bento.Strategy.Place.Guardian)) is {FirstGuard:3},"后面有仗，出口守关也算");
        ok(Read(Tile(2,Bento.Strategy.Place.Fog)) is not {Last:true}&&Read(Tile(2,Bento.Strategy.Place.Duel)) is not {Last:true}&&Read(Tile(2,Bento.Strategy.Place.Encounter)) is not {Last:true},"雾、对决或事件不保证安全");
        var cells=e.Cells.ToArray();cells[1]=cells[1]with{Occupied=true};
        ok(Read(e with{Cells=cells})==null,"被占领的派遣点不重复使用");
        ok(JsonSerializer.Serialize(r)==original,"路线派遣试算不入档");
        EndingRoute.Set(r,new[]{3});
        ok(Read(e) is {Tree:true,Last:true} tree&&tree.Advice.Contains("不")&&!tree.Advice.Contains("溢出"),"树源分支不兼得进阶与休息");
    }
}
