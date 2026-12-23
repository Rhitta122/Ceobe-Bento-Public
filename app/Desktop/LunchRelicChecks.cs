using Bento.Strategy;
using static Tide.LunchCoach;
namespace Tide;

internal static partial class LunchChecks
{
    static void RelicChecks(Action<bool,string> ok)
    {
        foreach(var topic in new[]{"blackflow","sui","sarkaz","sami"}){
            Catalog.Set(topic);
            var r=Start();
            var key=Black?"沙盘β":Catalog.Sui?"“小磨唧”":Catalog.Sarkaz?"巴别塔誓言":"路网";
            var role=Catalog.Sami?Role.Area:Role.Income;
            var raw=new Goods(key,"收藏品");
            r.Bag.Add(raw with{used=true});r.Bag.Add(raw with{type="通宝"});
            var before=Diagnose(r,null);
            int Weight(Field f,Role job)=>f.Fit.Needs.FirstOrDefault(x=>x.Role==job)?.Weight??0;
            ok(before.Conditions.Length==0&&RelicHint(before)=="","用过或仅同名的其他物品不算 "+key);
            r.Bag.Add(raw);r.Bag.Add(raw);
            var after=Diagnose(r,null);
            ok(after.Conditions.Length==1&&Weight(after,role)>Weight(before,role)&&
                RelicHint(after).Contains(Title(role)),"已记信物进入实际需求，不叠扣 "+key);

            var ready=Start();
            foreach(var name in new[]{"芬","克洛丝","安赛尔","米格鲁","安德切尔"})AddMember(ready,name,1);
            var prior=JsonSerializer.Serialize(ready);
            var advice=Dispatch(ready,Diagnose(ready,null));
            ok(advice.Rows.Length==5&&advice.Suggestion!=null&&
                advice.Rows.Single(a=>a.Name=="安赛尔") is {Covered:false}&&
                advice.Rows.Any(a=>a.Name==advice.Suggestion&&a.Covered)&&advice.Choice.Contains("2 希望")&&
                prior==JsonSerializer.Serialize(ready),"逐人试派不改变记录，保住唯一治疗 "+topic+" "+advice.Head);
            if(Black)Edit(ready).Out.Add("安德切尔");
            else if(Catalog.Sui)ready.Garden!.Away.Add("安德切尔");
            else if(Catalog.Sarkaz)ready.Sarkaz!.Away.Add("安德切尔");
            else ready.SamiScouts=new(){"安德切尔"};
            ok(Dispatch(ready,Diagnose(ready,null)).Rows.All(q=>q.Name!="安德切尔"),"暂离者不重复派遣 "+topic);
            ready.HudStats["目标生命值"]="1/10";
            ok(Dispatch(ready,Diagnose(ready,null)).Suggestion==null,"一血无盾不鼓励减员 "+topic);
            if(!Black){
                var lean=Start();Edit(lean).ReserveHope=6;
                var layout=new Board{floor=lean.Floor};var state=Diagnose(lean,null);
                ok(RestInstead(lean)==2&&Adjust(lean,state,layout)("先行一步")>0&&Hope(lean)==7&&FreeHope(lean)==1,
                   "保留希望后可考虑不派遣，未到账前不能支付 "+topic);
            lean.HudStats["希望"]="7/8";ok(RestInstead(lean)==2,"获得希望时上限同增 "+topic);
            lean.HudStats["希望"]="7/7";ok(RestInstead(lean)==2&&Hope(lean)==7,"同值仍可补两点，未选择不记账 "+topic);
                lean.HudStats["希望"]="7";ok(RestInstead(lean)==0,"上限未知先核对 "+topic);
            }
            if(Black||Catalog.Sui||Catalog.Sarkaz){
                var crew=Start();AddMember(crew,"米格鲁",1);
                Quote First()=>Compare(crew,Diagnose(crew,null),"安赛尔=0 芬=0").Options.First();
                var earlier=First();crew.Bag.Add(raw);var later=First();
                ok(earlier.Name=="安赛尔"&&later.Name=="芬"&&later.Spend&&later.Result.Improves.Contains(Role.Income),
                    "同队同价改优先级 "+key+" "+earlier.Name+" → "+later.Name);
                Edit(crew).ReserveHope=7;
                ok(!Compare(crew,Diagnose(crew,null),"芬=1").Options.Single().Spend,"有回费压力仍不越过预留 "+topic);
            }
            if(Black){
                r.Bag.Add(new("沙盘α","收藏品"));
                ok(RelicStudy(r,null).Single().Advice.Contains("+5"),"两盘同时持有按部署费用 +5");
                r.Bag.Add(new("怦然信标","收藏品"));r.Bag.Add(new("击坠“神明”","收藏品"));
                Stage fight=Catalog.Stages.Single(x=>x.id=="ro6_b_6");
                ok(!RelicStudy(r,null).Any(x=>x.Item.Contains("击坠"))&&RelicStudy(r,fight).Any(x=>x.Advice.Contains("仅首次"))&&
                   Weight(Diagnose(r,null),Role.Guard)>=33,"信标有承伤压力，特殊削弱仅在对应目标条件提示");
                var tree=Start();EndingRoute.Set(tree,new[]{3});
                ok(Dispatch(tree,Diagnose(tree,null)).Special?.Contains("不进阶")==true&&
                   !Diagnose(tree,null).Conditions.Any(),"目标树源尚未带回信标");
                tree.Bag.Add(new("谒日之祈","收藏品"));
                ok(Dispatch(tree,Diagnose(tree,null)).Special==null,"救人分支冲突不催找树源");
            }
            else if(Catalog.Sui){
                r.Bag.Add(new("小磨叽","收藏品"));
                ok(RelicStudy(r,null).Length==1,"小磨唧按一个信物核对");
                r.Bag.Add(new("云与漆","收藏品"));
                ok(Weight(Diagnose(r,null),Role.Heal)==40,"云与漆按生命流失核对治疗");
                ready.Garden!.InScroll.Add("芬");ready.Bag.Add(new("无封长盒","收藏品"));
                var scroll=Dispatch(ready,Diagnose(ready,Catalog.Stages.First(x=>x.name=="末狩")));
                ok(scroll.Suggestion==null&&scroll.Special?.Contains("入卷")==true&&scroll.Choice.Contains("先别引烛")&&
                   scroll.Rows.All(a=>a.Name!="芬"),"末狩目标和剩一生命时的入卷、引烛分开核对");
            }
            else if(Catalog.Sarkaz){
                r.Bag.Add(new("预言显像","收藏品"));
                bool Echo(Stage stage)=>RelicStudy(r,stage).Any(q=>q.Item=="预言显像");
                ok(Catalog.Stages.All(stage=>Echo(stage)==(stage.kind is "普通" or "紧急")),"合声只按持有预言显像的普通紧急提示");
                r.Bag.Add(new("终结的实相","收藏品"));
                var end=Catalog.Stages.Single(x=>x.name=="不容拒绝");
                ok(RelicStudy(r,end).Single(t=>t.Item=="终结的实相").Wants.Any(x=>x.Role==Role.Area)
                    &&!RelicStudy(r,null).SelectMany(x=>x.Wants).Any(x=>x.Role==Role.Area),"终结的实相仅最终战提高增援压力");
                r.Bag.Add(new("终结的躯体","收藏品"));
                ok(RelicStudy(r,end).Any(t=>t.Item.Contains("冲突")&&t.Wants.Length==0),"铸钥互斥记录不重复强化");
            }
            else {
                var net=Start();net.HudStats["希望"]="1/8";EndingRoute.Set(net,new[]{3});
                var clue=Dispatch(net,Diagnose(net,null));
                ok(clue.Special?.Contains("征求凛视的意见")==true&&clue.Suggestion==null&&RestInstead(net)==0&&
                    Diagnose(net,null).Conditions.Length==0,"取路网尚待确认，不能预支派遣的回补");
            }
        }
        Catalog.Set("sui");
    }
}
