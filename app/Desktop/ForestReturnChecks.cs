using Swap=Tide.ForestReturn;
using Kind=Tide.ForestReturn.Group;
using ForestPlace=Bento.Strategy.Place;

namespace Tide;

public sealed partial class Shell
{
    void CheckForestReturn(Action<bool,string> ok,Action<string,int,int> paint,Action<string> tap){
        if(!example||!testing||target!=null)throw new InvalidOperationException();
        TWidget? Find<TWidget>(string uid) where TWidget:FrameworkElement{
            TWidget? Walk(DependencyObject root){
                if(root is TWidget widget&&(widget.Uid==uid||System.Windows.Automation.AutomationProperties.GetName(widget)==uid))return widget;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                    var a=Walk(VisualTreeHelper.GetChild(root,i));
                    if(a!=null)return a;
                }
                return null;
            }
            ((UIElement)Content).UpdateLayout();
            return Walk((UIElement)Content);
        }
        db.NewRun();
        Goods G(string name)=>new(name,"收藏品");
        var dog=G("探测先锋");var seal=G("猎印");var bone=G("囊中骨");
        if(Catalog.Topic!="blackflow"){
            bagTab=0;Nav(2);paint("bag",1160,685);
            ok(!LunchCoach.Black&&Find<Button>("失与得试算")==null,"非黑流主题没有跨用复原藏品");
            ok(Swap.Inspect(new[]{dog,seal,bone}).Length==0&&!Swap.Held(new[]{dog},Swap.Detector),"非黑流不认同名或同 ID");
            return;
        }
        var mixed=new[]{dog with{used=true},seal with{used=true},dog with{type="零件"},dog with{id=Swap.Seal},bone with{id="rogue_5_relic_cargo_7"},G("探测")};
        ok(Swap.Inspect(mixed).Length==0&&!Swap.Held(mixed,Swap.Detector),"仅完整唯一的黑流藏品可试算，排除用过、错类、错名和错主题");
        ok(!Swap.Held(new[]{dog with{Layers=0}},Swap.Detector)&&Swap.Inspect(new[]{dog with{Layers=-1}}).Length==0&&
            Swap.Inspect(new[]{dog,seal with{Layers=0}}).Single().Kind==Kind.Chase,"零层或无效层不换，不借同伴属性");
        ok(Swap.Inspect(new[]{dog,dog}).Single().Kind==Kind.Check,"同物重复不猜层数");
        ok(Swap.Inspect(new[]{bone with{Recipients=new[]{"示例"}}}).Single().Kind==Kind.Check,"归属不明保留");
        ok(Swap.Inspect(new[]{dog with{Layers=2},seal}).First(x=>x.Id==Swap.Detector).Kind==Kind.Keep,"有猎印时先看我方法抗");
        ok(Swap.Inspect(new[]{dog,seal with{used=true}}).Single().Kind==Kind.Chase,"已失效猎印不能虚构联动");
        ok(Swap.Inspect(new[]{G("追忆"),G("源私钥"),G("薄行囊")}).All(x=>x.Kind==Kind.Keep),"重进、结局和容量不能按即时奖励交换");
        ok(Swap.Inspect(new[]{G("源石鸢尾花"),G("蓝色丝巾"),G("种植者保单"),G("异铁小圆盾")}).All(x=>x.Kind==Kind.Check),"携带、屏障与防御不列为一次性");
        var rows=Swap.Inspect(new[]{bone,dog,seal});
        var all=new HashSet<string>(rows.Select(x=>x.Id));
        ok(Swap.Compare(rows,all,false,true).Suggestion==null,"没核清单前不指定");
        ok(Swap.Compare(rows,all,true,false).Suggestion==null,"没核奖励前不指定");
        ok(Swap.Compare(rows,all,true,true).Suggestion?.EndsWith("cargo_7")==true,"有搭配时改选已兑现加工品");
        ok(Swap.Compare(rows,new HashSet<string>{Swap.Detector},true,true).Suggestion==null,"仅见有代价的候选可跳过");
        var noSeal=Swap.Inspect(new[]{bone,dog});
        ok(Swap.Compare(noSeal,all,true,true).Suggestion==Swap.Detector,"翻到底查到负担，优先比较而非照抄首屏");
        ok(Swap.Compare(noSeal,new HashSet<string>(),true,true).Suggestion==null,"持有不等于可交出");
        var matched=Swap.Inspect(new[]{bone,G("林中小手")});
        var split=Swap.Compare(matched,new HashSet<string>(matched.Select(x=>x.Id)),true,true);
        ok(split.Suggestion==null&&split.Cue.Contains("2 件同档"),"两件都已兑现不按背包顺序硬排");
        ok(!Swap.Held(new[]{dog with{id=Swap.Seal}},Swap.Detector),"冲突不按名字补全探测先锋");
        ok(Swap.Pursuit(new[]{dog},false).Contains("−1")&&!Swap.Pursuit(mixed,false).Contains("−1"),"完成追猎与是否还持有探测先锋分开");
        ok(Swap.Pursuit(new[]{dog,seal},true).Contains("法抗"),"追猎时核猎印");
        int exampleNo=0;
        foreach(var dubious in new[]{
            new[]{seal with{id="rogue_5_relic_cargo_12"}},
            new[]{G("热水壶") with{id=Swap.Seal}},
            new[]{seal,seal with{id=Swap.Seal}},
            new[]{seal with{Recipients=new[]{"待核"}}},
            new[]{seal with{Layers=2}},
            new[]{seal,seal with{id="rogue_5_relic_cargo_12"}}
        }){
            var withDog=dubious.Append(dog).Append(bone).ToArray();
            var inspect=Swap.Inspect(withDog);
            var compare=Swap.Compare(inspect,all,true,true);
            var risk=Swap.Pursuit(withDog,true);
            ok(inspect.Single(r=>r.Id==Swap.Detector).Kind==Kind.Check&&
                !risk.Contains("法抗")&&risk.Contains("−1")&&
                !compare.Cue.Contains("法抗搭配")&&compare.Suggestion=="rogue_6_relic_cargo_7",
                "猎印证据不足不承诺法抗，也不取消已核追猎代价 · "+(++exampleNo));
        }
        var oldPair=new[]{dog with{Layers=2},seal with{used=true},seal,bone};
        ok(Swap.Compare(Swap.Inspect(oldPair),all,true,true).Cue.Contains("法抗搭配")&&
            Swap.Pursuit(oldPair,true).Contains("法抗 +10"),"老档名称可用，用过的同名记录不干扰生效搭配");
        var ownerConflict=new[]{dog with{Recipients=new[]{"待核"}},seal};
        ok(Swap.Inspect(ownerConflict).Single(r=>r.Id==Swap.Detector).Kind==Kind.Check&&
            !Swap.Pursuit(ownerConflict,true).Contains("法抗")&&!Swap.Pursuit(ownerConflict,true).Contains("−1"),"归属有疑点时同时停用收益与代价推断");
        ok(Swap.AtEnd(ForestPlace.Exit,1).Contains("剩余 1")&&Swap.AtEnd(ForestPlace.Exit,1).Contains("离开黑池"),"告知尽头两个离开选项的差别");
        ok(!Swap.AtEnd(ForestPlace.Exit,null).Contains("剩余 0")&&Swap.AtEnd(ForestPlace.Exit,0).Contains("无多余"),"余次未知不补零");
        ok(!Swap.AtEnd(ForestPlace.Shortcut,1).Contains("等量")&&!Swap.AtEnd(ForestPlace.Guardian,1).Contains("等量"),"小径和恶敌不当尽头");
        run.Floor=4;run.GoldOverride=19;run.HudStats["行动力"]="1";
        run.Bag.AddRange(new[]{bone,G("异铁小圆盾"),G("种植者保单"),G("源石鸢尾花"),G("薄行囊"),G("源私钥"),dog});
        bagTab=0;Nav(2);
        var before=JsonSerializer.Serialize(run);
        string Hint()=>Find<TextBlock>("复原建议")?.Text??throw new InvalidOperationException("缺复原建议");
        paint("entry",1366,768);tap("失与得试算");tap("复原可选 · 囊中骨");tap("核清复原所得");
        ok(Hint().Contains("翻到底"),"即便收益到账也要先对清单");
        tap("复原可选 · 探测先锋");tap("核清复原清单");
        ok(Hint().Contains("探测先锋")&&Hint().Contains("不会免战"),"首选强调仍有追猎");
        paint("offer",1366,768);paint("compact",1100,670);
        tap("复原可选 · 探测先锋");tap("核清复原清单");
        ok(Hint().Contains("到账"),"换项重新确认");
        tap("核清复原所得");ok(Hint().Contains("囊中骨"),"确认普通加工品已结算");
        tap("清空复原试算");ok(Hint().Contains("翻到底"),"第二次不沿用第一次");
        tap("退出复原试算");
        ok(before==JsonSerializer.Serialize(run),"试算和返回不改余额与背包");
        run.Bag.Add(seal);Nav(2);
        tap("失与得试算");tap("复原可选 · 探测先锋");tap("核清复原清单");
        ok(Hint().Contains("暂不建议"),"猎印不需同时勾选才保护");
        tap("复原可选 · 囊中骨");tap("核清复原清单");tap("核清复原所得");
        ok(Hint().Contains("囊中骨")&&Hint().Contains("猎印")&&Hint().Contains("法抗"),"同物有猎印，保留法抗");
        paint("synergy",1136,710);
        run.Bag.RemoveAt(0);tap("核清复原清单");
        ok(Hint().Contains("背包已变化"),"变更背包后废弃试算");
        tap("清空复原试算");ok(Find<Button>("复原可选 · 囊中骨")==null,"重选不含已交出项");
        tap("退出复原试算");
        var key=G("失落之钥");
        var keys=new HashSet<string>{Swap.LostKey};
        var cap=Swap.InspectAtLevel(new[]{key},10);
        var nine=Swap.InspectAtLevel(new[]{key},9);
        var rawKey=Swap.Inspect(new[]{key});
        ok(nine.Single().Kind==Kind.Keep&&nine[0].Detail.Contains("+30%")&&rawKey.Single().Kind==Kind.Check,
            "钥匙 · 低等级先留，等级未知先核");
        ok(Swap.Compare(cap,keys,true,true).Suggestion==null&&Swap.AfterReceipt(cap,keys,true,false,false).Suggestion==null,
            "钥匙 · 一次性收益勾选不能代替单笔 50 锭");
        ok(Swap.AfterReceipt(cap,keys,true,false,true).Suggestion==Swap.LostKey&&
            Swap.AfterReceipt(cap,keys,true,false,true).Cue.Contains("不会再领"),"钥匙 · 满级另核到账后才比较");
        ok(Swap.AfterReceipt(cap,keys,false,true,true).Suggestion==null&&
            Swap.AfterReceipt(cap,new HashSet<string>(),true,true,true).Suggestion==null,
            "钥匙 · 清单不全或未勾选不推荐");
        ok(Swap.AfterReceipt(nine,keys,true,true,true).Suggestion==null&&Swap.AfterReceipt(rawKey,keys,true,true,true).Suggestion==null,
            "钥匙 · 不用旧勾选跨过未满级或未知等级");
        ok(new[]{0,-1,11,99}.All(n=>Swap.InspectAtLevel(new[]{key},n).Single().Kind==Kind.Check),
            "钥匙 · 异常等级保留待核");
        var conflictKeys=new[]{
            new[]{key,key},new[]{key,G("探测先锋") with{id=Swap.LostKey}},new[]{key,key with{id="rogue_5_relic_legacy_93"}},
            new[]{key with{Layers=1}},new[]{key with{Recipients=new[]{"队员"}}}
        };
        ok(conflictKeys.All(items=>Swap.InspectAtLevel(items,10).All(r=>r.Kind!=Kind.CappedKey)),
            "钥匙 · 重复、错配、层数与归属不猜");
        ok(Swap.InspectAtLevel(new[]{key with{used=true},key with{Layers=0},key with{type="零件"}},10).Length==0,
            "钥匙 · 失效或错类不能试算");
        var choices=new HashSet<string>(all){Swap.LostKey};
        ok(Swap.AfterReceipt(Swap.InspectAtLevel(new[]{dog,key},10),choices,true,false,true).Suggestion==Swap.Detector,
            "钥匙 · 无猎印先比较追猎负担");
        ok(Swap.AfterReceipt(Swap.InspectAtLevel(new[]{dog,key,seal,bone},10),choices,true,true,true).Suggestion=="rogue_6_relic_cargo_7",
            "钥匙 · 优先已核结清的加工品，保留法抗组合");
        var heldBefore=run.Bag.ToArray();
        run.Bag.Clear();run.Bag.AddRange(new[]{key,bone});
        run.HudStats["指挥等级"]="10";Nav(2);
        string keyBefore=JsonSerializer.Serialize(run);
        tap("失与得试算");tap("复原可选 · 失落之钥");tap("核清复原清单");
        ok(Hint().Contains("50 锭")&&!Hint().Contains("可考虑交出"),"钥匙 · 满级仍等核实");
        tap("核清钥匙到账");
        ok(Hint().Contains("可考虑交出失落之钥")&&keyBefore==JsonSerializer.Serialize(run),"钥匙 · 只试算不记账");
        tap("复原可选 · 囊中骨");tap("核清复原清单");
        ok(Hint().Contains("一次性收益"),"钥匙 · 新增其他物品后各自复核");
        tap("核清复原所得");
        ok(Hint().Contains("囊中骨"),"钥匙 · 不借加工品结算确认等级奖励");
        tap("复原可选 · 囊中骨");tap("核清复原清单");
        ok(Hint().Contains("没看清就先留"),"钥匙 · 换项撤销旧确认");
        run.HudStats["指挥等级"]="9";
        tap("核清钥匙到账");
        ok(Hint().Contains("重选")&&Find<Button>("核清钥匙到账")==null,"钥匙 · 旧确认不能跨等级");
        tap("清空复原试算");tap("复原可选 · 失落之钥");tap("核清复原清单");
        ok(!Hint().Contains("可考虑交出")&&Find<Button>("核清钥匙到账")==null,
            "钥匙 · 重选按当前等级，不再有满级确认");
        tap("退出复原试算");
        run.HudStats.Remove("指挥等级");run.Bag.Clear();run.Bag.AddRange(heldBefore);Nav(2);
    }
}
