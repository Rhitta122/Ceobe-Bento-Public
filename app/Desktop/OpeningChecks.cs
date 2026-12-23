// SPDX-License-Identifier: AGPL-3.0-only
using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell
{
    static void VerifyOpeningRules(Action<bool,string> check)
    {
        Meal.Anchor? A(string name,int level,int skill)=>Meal.OpeningCard(name,level,skill);
        check(A("酒神",2,2)==null&&A("望",2,2)==null&&A("阿米娅",2,2)==null,"高台与召唤物不能算常规地面阻挡");
        check(A("医疗阿米娅",2,1)==null&&A("近卫阿米娅",2,1)!=null,"升变形态分开看");
        check(A("伊内丝",2,3)==null&&A("伊内丝",2,2) is {Block:1}&&A("伊内丝",-1,1)==null,"首次影哨不作驻场，阶段未知先核实");
        check(A("玛恩纳",2,3)==null&&A("桃金娘",1,1)==null&&A("孑",1,2)==null,"条件挡线和持续扣费另核");
        check(A("芳汀",1,1)==null&&A("芳汀",1,2) is {Block:2}&&A("芳汀",0,2)==null,"非阻挡技能和未解锁分开");
        check(A("卡夫卡",2,1)==null&&A("弑君者",2,3)==null&&A("麒麟R夜刀",2,3)==null,"落地不稳挡的情况");
        check(A("砾",1,2) is {Block:1}&&A("火神",2,2) is {Block:2}&&A("Friston-3",0,0)==null,"挡一不顶两路，一星单独确认");
        check(A("预备干员-近战",1,0) is {Cost:10,Block:2}&&A("夜刀",0,0) is {Cost:7}&&A("伊内丝",1,0)==null,"无技能的预备干员与技能未核区别");
        var cards=new Meal.Anchor[]{A("预备干员-近战",1,0)!,A("伊内丝",2,2)!,A("石英",2,1)!};
        var exchange=Meal.SwapOpening(cards,"预备干员-近战","酒神",1,2);
        var quoted=exchange.Compare();
        check(quoted.Length==3&&quoted.All(g=>g.Review)&&quoted[0].After.Fee==11&&quoted[1].After.Fee==22&&
            quoted[2].Before.Fee==21&&quoted[2].After.Fee==33,"首人、单人挡二和两个落点成本分开");
        check(quoted[2].After.Describe("试",32,1,false).Contains("差 1 费 · 差 1 位"),"费用和空位两条约束");
        var actual=exchange.Compare(new Dictionary<string,int>{{"预备干员-近战",10},{"石英",7},{"伊内丝",11}});
        check(actual[1].After.Fee==7&&!actual[1].Review&&actual[2].After.Fee==18&&actual[2].Review,"手填价改变候选，不复用同一人两次");
        var single=Meal.SwapOpening(cards[..2],"预备干员-近战","酒神",1,2).Compare();
        check(single[1].Review&&single[2].After.Fee==null&&single[2].Review&&single[2].After.Members.Length==0,"不足两人时没有拼凑价");
        check(exchange.Compare(new Dictionary<string,int>{{"石英",-1}})[1].After.Fee==22&&
            exchange.Compare(new Dictionary<string,int>{{"伊内丝",1000}})[2].After.Fee==33,"异常输入不作实价");
        check(cards.Length==3&&cards[0].Name=="预备干员-近战"&&exchange.Compare()[1].After.Fee==22,"对照不改原阵、身份或基础费用");
    }

    void VerifyOpeningButtons(Action<bool,string> check,Action<string,int,int> page,Action<string> tap,string id,bool hud)
    {
        string k=id+"开局 · ";
        void Key(string key)=>tap(k+key);
        void Fill(string key,int n){
            Key(key);foreach(char digit in n.ToString())Key("键 "+digit);Key("键 完成");
        }
        Key("展开");Key("分守两路");
        check(EvidenceText(k+"原阵").Contains("部署位待核")&&EvidenceText(k+"换后").Contains("换后"),"对照开局没填实价不能当成够用");
        Fill("开场可用费",0);Fill("剩余部署位",1);
        check(EvidenceText(k+"原阵").Contains("差 1 位")&&EvidenceText(k+"原阵").Contains("估算"),"分两路至少两个部署位，零费有效");
        Fill("米格鲁",0);
        check(EvidenceText(k+"原阵").Contains("米格鲁"),"校对部署费会改动开局组合");
        Key("首人挡一");
        check(EvidenceText(k+"原阵").Contains("米格鲁")&&EvidenceText(k+"原阵").Contains("余 0 费"),"单人和分路共用同一组试价");
        Key("单人挡二");Fill("开场可用费",12);Fill("剩余部署位",2);
        check(EvidenceText(k+"原阵").Contains("余 12 费"),"单人挡二核对实际人手");
        Fill("米格鲁",17);Fill("开场可用费",24);Key("分守两路");
        ShowTestLine(k+"限制",hud?1600:1366,hud?900:768);page(hud?"opener-hud":"opener",hud?1600:1366,hud?900:768);
        if(!hud){ShowTestLine(k+"限制",990,600);page("opener-small",990,600);}
        Key("展开");Key("展开");
        check(EvidenceText(k+"原阵").Contains("费用待核"),"收起重开不跨人沿用报价");
        Key("展开");
    }
    static void VerifyNextHand(Action<bool,string> check,Run r,Meal.Field field,Meal.Drop[] trio)
    {
        var q=new Meal.LandingQueue{Cash=99,Slots=4};
        q.Hand.AddRange(trio);
        check(!q.Continue(r,field,trio[1].Name)&&q.Hand.Count==3,"不确认错人");
        q.Cash=0;check(!q.Continue(r,field,trio[0].Name),"缺费不能直接跳过");
        q.Cash=99;q.Slots=0;check(!q.Continue(r,field,trio[0].Name),"没有空位");
        q.Slots=4;check(q.Continue(r,field,trio[0].Name)&&q.Cash==null&&q.Slots==null&&q.Used(trio[0].Name)&&
            q.Hand.Count==2&&q.Hand.All(d=>d.Price==null)&&q.Hand[0].Name==trio[1].Name,"只保留余下人名和次序");
        check(!q.Continue(r,field,trio[0].Name)&&!q.Continue(r,field,trio[1].Name),"重复确认和缺读数时不跳步");
        q.Reset();check(q.Hand.Count==0&&!q.Used(trio[0].Name)&&q.Last=="","重排后可以重新考虑已部署的人");
        check(Meal.RepriceHint("凛御银灰",2,1).Contains("减 5")&&!Meal.RepriceHint("凛御银灰",2,2).Contains("减 5")&&
            Meal.RepriceHint("凛御银灰",0,3)=="","按实际技能，未知价格不预支");
        check(Meal.RepriceHint("伊内丝",2,3).Contains("影哨")&&Meal.RepriceHint("伊内丝",1,3)==""&&
            Meal.RepriceHint("野鬃",0,1)==""&&Meal.RepriceHint("野鬃",1,1).Contains("近卫"),"首放和精英限制");
        check(Meal.RepriceHint("酒神",2,1).Contains("束缚")&&Meal.RepriceHint("酒神",1,2).Contains("猫"),"不把本体和猫的机制混用");
    }
}
