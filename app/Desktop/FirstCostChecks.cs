// SPDX-License-Identifier: AGPL-3.0-only
using Meal=Tide.LunchCoach;
using Bento.Strategy;
namespace Tide;

public sealed partial class Shell
{
    static void CheckFirstCosts(Action<bool,string> ok)
    {
        int t=Meal.Theme;
        Run Squad(params string[] bag){
            var r=new Run{Roster=new(){"酒神","伊内丝","芬"},Team=new(){"酒神","芬"},GoldOverride=12};
            if(t==5)r.Garden=new();if(t==4)r.Sarkaz=new();
            foreach(var n in bag)r.Bag.Add(new(n,"收藏品"));
            return r;
        }
        Meal.EntryCosts Known(params string[] words)=>Meal.EntryCosts.For(Squad(words));
        var support=Squad("支柱-突破");
        var skill=Meal.CallFor(support,"酒神",1,2)!;
        ok(skill is {OwnerCost:14,Base:5}&&skill.Test(19,1,false,null,null) is {Left:0,Spare:0,Fits:true,Estimated:true}&&
           skill.Test(19,1,false,5,16) is {Left:-2,Estimated:false}&&skill.Test(5,0,true,5,null) is {Cost:5,Fits:true},
            "首放 · 本人减费不借给猫，实价覆盖，已下不重扣");
        var model=Meal.EntryCosts.For(support);
        ok(model.Card("酒神",1) is {First:14}&&model.Card("酒神",-1)==null&&model.Card("酒神",3)==null&&
            model.Card("伊内丝",1) is {First:11}&&model.Advice("酒神",1,2).Contains("猫基础 5"),"首放 · 职业、精英、猫的预算");
        var item=support.Bag.Single();
        foreach(var ignored in new[]{item with{used=true},item with{Layers=0},item with{type="通宝"},item with{id="rogue_3_relic_hand_2"}}){
            support.Bag[0]=ignored;
            ok(Meal.EntryCosts.For(support).Card("酒神",1) is {Changed:false,First:16},"首放 · 已用、零层、异类、编号冲突均隔离");
        }
        support.Bag[0]=item;support.Bag.Add(item);
        ok(Meal.EntryCosts.For(support).Card("酒神",1) is {First:14},"首放 · 同一藏品只计一层");
        ok(Known("锈刃-突破").Card("砾",1)!.First==(t==6?5:6),"首放 · 同名特种折扣分主题");
        ok(Meal.RepriceHint("凛御银灰",1,2).Contains("隐匿")&&Meal.RepriceHint("凛御银灰",1,1).Contains("回 10")&&
           Meal.RepriceHint("伊内丝",1,2).Contains("影哨")&&!Meal.RepriceHint("伊内丝",2,2).Contains("精一"),"首放 · 减费与回费、反隐阶段分开");
        var shop=Squad();
        string Look(string name,int? price=1,bool confirmed=true){
            var pick=RelicBridge.Here.Single(x=>x.Name==name);
            return Meal.LookAhead(RelicBridge.View(shop),new TeamRelics.Offer(new Owned(pick),price,confirmed));
        }
        var snapshot=JsonSerializer.Serialize(shop);
        ok(Look("支柱-突破").Contains("酒神 -2")&&!Look("支柱-突破").Contains("伊内丝")&&Look("支柱-突破",1,false)==""&&
            JsonSerializer.Serialize(shop)==snapshot,"商店 · 按实际编队预览，未确认不算，不扣钱不入袋");
        shop.Bag.Add(item);
        ok(Look("支柱-突破")=="","商店 · 不再加一次已持有的费用减免");
        shop.Bag.Clear();
        string changing=t switch{6=>"他缚",5=>"一串钱伥",4=>"原始痕迹",_=>"凝冰砥石"};
        var uncertain=Meal.CallFor(Squad(changing),"酒神",1,2)!;
        ok(uncertain.CheckOwner&&uncertain.Test(21,1,false,5,null)==null&&uncertain.Test(21,1,false,5,16) is {Fits:true},
            "首放 · 随机、条件或比例改价须填本人实价");
        var before=new Meal.Anchor[]{new("芬",2,11),new("伊内丝",1,11)};
        var gate=new Meal.Opening(before,before){Sheet=Known(changing)};
        ok(gate.Compare()[2].After.Pending&&gate.Compare(new Dictionary<string,int>{{"芬",4}})[2].After.Pending&&
           gate.Compare(new Dictionary<string,int>{{"芬",4},{"伊内丝",0}})[2].After.Fee==4,
            "首放 · 改价需全员实价，明示的零费有效");
        if(t==6){
            var beta=Known("沙盘β","开拓之手");
            ok(beta.Card("凛御银灰",1)?.First==10&&beta.Card("伊内丝",1)?.First==14&&beta.Card("桃金娘",1)?.First==13,
                "首放 · 沙盘叠开拓，策士与情报官、执旗手有别");
            var both=Squad("沙盘α","沙盘β","支柱-突破");
            var pair=Meal.CallFor(both,"酒神",1,2)!;
            ok(pair.OwnerCost==19&&pair.Recheck&&pair.Test(24,1,false,null,null)==null&&pair.Test(24,1,false,5,null) is {Left:0},
                "首放 · 双盘加五，猫单独核价");
            shop.Bag.Add(new("沙盘α","收藏品"));
            ok(Look("沙盘β").Contains("双盘")&&Look("沙盘β").Contains("酒神 +3"),"商店 · 说明定位与当前新增费用");
        }else if(t==5){
            ok(Known("钝爪-突破").Card("伊内丝",1) is {First:null}&&Known("钝爪-突破").Card("酒神",1) is {First:16},
                "首放 · 界园的钝爪不照搬萨米");
            var a=Known("摘花","掷花");
            ok(a.Card("芬",1) is {First:14,ExtraBlock:1}&&a.Card("酒神",1) is {First:18,ExtraBlock:0}&&
              (gate with{Sheet=a}).Compare(new Dictionary<string,int>{{"伊内丝",6}})[1].After.Fee==6,
               "首放 · 摘花可让原挡一进入独挡二比较，实价不再改价");
            ok(Look("圆木轮").Contains("1 名先锋")&&Known("圆木轮").FlatStart==5,"商店 · 圆木轮只数编队先锋");
            shop.Bag.Add(new("鲍老板的凭证","收藏品"));
            ok(!Look("支柱-突破",1).Contains("少 1 费"),"商店 · 未确认的界园锭数不作实款");
            GardenData.Info(shop).GoldChecked=true;
            ok(Look("支柱-突破",1).Contains("少 1 费")&&!Look("支柱-突破",0).Contains("少 1 费")&&
              !Look("支柱-突破",null).Contains("少 1 费"),"商店 · 购买跨档看开场费，未知价格不预扣");
        }else{
            ok(Known("钝爪-突破").Card("伊内丝",1) is {First:9}&&Known("人偶之家").FlatStart==10,
              "首放 · 钝爪减费和开场加费分别处理");
            if(t==4)ok(Known("终结的骨架","终结的实相").Card("酒神",1) is {First:null}&&
                 Known("终结的骨架","巴别塔誓言").Card("酒神",1) is {First:21},"首放 · 形态替换不累计，独立效果可叠加");
            else ok(Known("应机之手").Card("豆苗",1) is {First:3}&&Known("应机之手").Card("伊内丝",1) is {First:11}&&
                Known("应机之手").Card("芬",0) is {First:null},"首放 · 萨米应机之手职业和下限");
        }
    }
}
