using Bento.Strategy;
using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
using Forms=Bento.Strategy.OfferProof.Form;
using Proof=Bento.Strategy.OfferProof;
using OfferRule=Bento.Strategy.OfferProof.Rule;
namespace Tide;
public sealed partial class Shell
{
    static Goods ReceiptItem(string name){
        var rule=OfferProof.Rules.Single(x=>x.Name==name);
        return new(name,"收藏品",id:rule.Id);
    }

    static void CheckBook(Action<bool,string> check){
        var all=RelicBridge.All;
        check(OfferProof.Matches(all)&&OfferProof.Rules.Length==21&&LinkDossier.Enabled,"21 条黑流规则指纹");
        check(!OfferProof.Matches(all.Where(x=>x.Name!="银餐叉").ToArray())&&
            !OfferProof.Matches(all.Select(x=>x.Name=="银餐叉"?x with{Text="不同版本"}:x).ToArray()),"缺条目或文本变更不沿用旧规则");
        var people=RelicBridge.People;
        var lookup=people.ToDictionary(p=>p.Name);
        check(lookup.Count==453&&lookup.Keys.All(BG.Actors.ContainsKey),"453 人与本地表核对");
        var jobs=new Dictionary<string,string>{{"先锋","pioneer"},{"近卫","warrior"},{"重装","tank"},{"特种","special"},
            {"辅助","support"},{"医疗","medic"},{"术师","caster"},{"狙击","sniper"}};
        int combos=0,eligible=0,count=0,sp=0;
        string issue="";
        foreach(var rule in Proof.Rules.Where(q=>q.Job!="")){
            var item=Catalog.Items.Single(x=>x.id==rule.Id);
            string job=rule.Job=="ranged"?"":jobs.Single(x=>item.desc.Contains("【"+x.Key+"】")).Key;
            foreach(var z in people){
                var a=BG.Actors[z.Name];
                bool wanted=job==""?z.Tile=="ranged":a.job==job;
                if(wanted)eligible++;
                if(wanted!=Proof.Fits(rule,z))issue=rule.Name+"/"+z.Name;
                combos++;
            }
        }
        check(combos==8607&&issue==""&&eligible==1239,"8607 组职业与部署属性 · 匹配 "+eligible+" · 差异 "+issue);
        foreach(var relic in Proof.Rules.Where(x=>x.Job=="")){
            foreach(var z in people){
                var info=Meal.People.Value[z.Name];
                for(int i=0;i<info.skills.Length;i++){
                    var m=info.skills[i];
                    var yes=Proof.Check(relic,z,m.phase,i+1,Forms.Held,true,true);
                    bool natural=m.l7?.type=="INCREASE_WITH_TIME";
                    if(yes.Comparable)sp++;
                    if(yes.Comparable!=natural||Proof.Check(relic,z,m.phase-1,i+1,Forms.Held,true,true).Comparable||
                        Proof.Check(relic,z,m.phase,i+1,Forms.Held,true,false).Comparable||
                        Proof.Check(relic,z,m.phase,i+1,Forms.Preview,true,true,true).Comparable)
                        issue=z.Name+" / "+m.name;
                    count++;
                }
            }
        }
        check(count==1966&&sp==1592&&issue=="","1966 组技能精英与触发对照 · 自然回复 "+sp+" · 差异 "+issue);
        OfferRule Find(string n)=>Proof.Rules.Single(x=>x.Name==n);
        Proof.Finding Eval(string n,string a,Forms s=Forms.Held,bool paid=false,bool active=true,int slot=1,int level=1)=>
            Proof.Check(Find(n),lookup[a],level,slot,s,active,true,paid);
        check(!Eval("银餐叉","余").Comparable&&Eval("铁卫-整固","余").Comparable&&Eval("银餐叉","铃兰").Comparable,"银餐叉按远程属性，整固按重装");
        check(!Eval("铁卫-整固","余",Forms.Buying).Comparable&&Eval("铁卫-整固","余",Forms.Buying,true).Comparable&&
            !Eval("铁卫-整固","余",active:false).Comparable&&!Eval("铁卫-整固","余",Forms.Preview,true).Comparable,"仅预览、未计价或未核人不算购入增量");
        check(!Eval("断杖-波纹","史都华德").Comparable&&!Eval("支柱-援护","铃兰").Comparable&&!Eval("钝爪-百战","芬").Comparable,
            "部署供层、范围与开场条件不直接加分");
        var sp1=Eval("羽兽肝酱","豆苗");var sp2=Eval("香草沙士汽水","豆苗");
        check(sp1.Comparable&&sp2.Comparable&&!Eval("羽兽肝酱","伊内丝").Comparable&&
            !Eval("羽兽肝酱","伊内丝",slot:2,level:0).Comparable&&Eval("羽兽肝酱","伊内丝",slot:2).Comparable,
            "同人分技能，攻回与阶段不足均不加");
        check(Proof.Separate(new[]{sp1,sp2}).All(x=>!x.Comparable)&&Proof.Separate(new[]{sp1,sp1}).All(x=>!x.Comparable),
            "同类叠加或重复入包无重复奖励");
        var one=new Run{Id=177,Floor=5,Bag=new(){ReceiptItem("银餐叉") with{used=true}}};
        check(!new LinkDossier(one).Any,"用掉的不参与");
        one.Bag.Add(ReceiptItem("银餐叉") with{id="rogue_3_relic_legacy_19"});
        check(!new LinkDossier(one).Any,"同名其他主题不套用");
        var test=new RelicDraft.Estimate(new[]{new RelicDraft.Insight(Find("银餐叉").Id,"银餐叉","",true,15)},Array.Empty<string>(),25);
        var limited=LinkDossier.Constrain(test,null,new HashSet<string>())!;
        check(!limited.Items.Single().Effective&&limited.SingleHitPct==null&&
            LinkDossier.Constrain(test with{LostSurvival=true},null,new HashSet<string>())!.LostSurvival,
            "缺逐项核实不抬分，保留致命风险");
    }

    void CheckLinks(Action<bool,string> check,Action<string,int,int> page,Action<string> tap)
    {
        if(!testing||!example||target!=null)throw new InvalidOperationException("只允许隔离演示");
        check(LinkDossier.Enabled==Meal.Black,"主题隔离");
        MainRoute();OpenLunch(false);tap("参谋 · 招募");
        if(!Meal.Black){page("access",990,600);return;}
        CheckBook(check);
        run.Done=false;run.Team=new();run.Roster=new();run.Elite=new();run.Steps=new();run.Lunch=null;run.Bag=new();run.Cabinet=null;
        run.CoachTicket="";run.Ending=null;run.BossGoal="";run.StageId="";run.Floor=5;run.Difficulty=15;
        run.HudStats=new(){{"希望","12/12"},{"目标生命值","12/12"},{"行动力","4"}};run.GoldOverride=44;
        Meal.Edit(run).Target="ro6_b_5";Meal.Edit(run).Capacity=9;
        foreach(var n in new[]{"米格鲁","芬","克洛丝"}){Meal.AddMember(run,n,1);run.Team.Add(n);}
        LunchRefresh(false);  // release the previous map's voucher before filling a new one
        lunchQuote="苏苏洛=2 安赛尔=0 夜莺=7";lunchKind=Meal.Voucher.Normal;
        Meal.Quote[] Tickets()=>Meal.Compare(run,Meal.Diagnose(run,Meal.Target(run)),lunchQuote).Options;
        var baseline=Tickets();
        run.Bag.Add(ReceiptItem("银餐叉"));
        var all=Tickets();
        check(all.Length==3&&all.Count(x=>x.Spend)>=2&&all.Where(x=>x.Spend).All(x=>x.Eligibility.Contains("共同受益")),"同券共同适用 · "+string.Join("/",all.Select(x=>x.Name+x.Result.Status+" "+x.Eligibility)));
        check(all.All(x=>x.Impact?.Why=="共同受益，保留原抓位"),"共同受益不误写为条件未确认");
        check(all.Select(x=>x.Name).SequenceEqual(baseline.Select(x=>x.Name))&&all.All(x=>x.Impact?.Change<=0),"共同受益不能单独改顺序");
        LunchRefresh(false);page("shared",1366,768);page("small",950,580);
        check(lunchQuote.Contains("夜莺")&&ThemeElements<TextBlock>((DependencyObject)Content).Count(t=>t.Text.Contains("银餐叉 · 共同受益"))==3,
            "三名受益人的招募卡均显示共同受益");
        run.Bag.Add(ReceiptItem("香草沙士汽水"));run.Bag.Add(ReceiptItem("羽兽肝酱"));
        var held=JsonSerializer.Serialize(run);
        LunchRefresh(false);page("stack",1366,768);
        check(Tickets().All(x=>x.Impact?.Change<=0)&&JsonSerializer.Serialize(run)==held,"未核叠加不抬分或改持有");
        lunchQuote="黍=7 芬=1 米格鲁=2";
        run.Bag.Add(ReceiptItem("铁卫-整固"));
        var split=Tickets();
        check(split.Any(q=>q.Name=="黍"&&q.Eligibility.Contains("整固"))&&split.All(q=>q.Name!="芬"||!q.Eligibility.Contains("整固")),"招募入口按职业区分受益");
        LunchRefresh(false);page("recipient",1366,768);
    }
}
