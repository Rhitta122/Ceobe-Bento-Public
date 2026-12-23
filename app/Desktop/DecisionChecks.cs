using System.Windows.Automation;
using Bento.Strategy;
using Price=Bento.Strategy.ChainBudget.Cost;
using Budget=Bento.Strategy.ChainBudget;
using Plan=Tide.ReservePlan;
using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;

namespace Tide;
public sealed partial class Shell
{
    static void CheckSpendOracle(Action<bool,string> check){
        var path=new Budget.Road("主线",new Price(2,0,1));
        var routes=new[]{path};var held=new[]{"芬"};
        var steps=new[]{new Budget.Branch("后战",new[]{new Budget.Answer("原队",default(Price))})};
        var wait=new Plan.Option(new("原队",default(Price),steps),Plan.Act.Wait);
        int grid=0;bool valid=true;
        // The research preference weight is deliberately absent. Compare
        // feasible modes and the declared priority to direct enumeration.
        for(int h=1;h<=12;h++)for(int c=1;c<=7;c++)for(int want=1;want<=7;want++)
        foreach(bool locked in new[]{false,true})foreach(bool targetWins in new[]{false,true})for(int manual=0;manual<=1;manual++){
            var now=new Plan.Option(new("抓位",new Price(0,c,0),steps),Plan.Act.Recruit,"豆苗",true,1);
            var goal=new Plan.Wish("维什戴尔",path,new Price(0,want,0),locked);
            var actual=Plan.Compare(new Price(14,h,2),new Price(2,manual,1),new[]{wait,now},routes,goal,held,targetWins);
            bool take=h>=c+manual,save=locked&&h>=want+manual,both=locked&&h>=c+want+manual;
            var expected=both?Plan.Mode.Both:save&&(targetWins||!take)?Plan.Mode.Keep:take?Plan.Mode.Now:Plan.Mode.Pass;
            valid&=actual.Preferred.Length==1&&actual.Preferred.Single().Mode==expected&&
                actual.Rows.Length==1+(take?1:0)+(save?1:0)+(both?1:0)&&
                actual.Rows.All(z=>z.Plan.Left.Valid&&z.Plan.Left.Actions==0&&z.Plan.Left.Coins==10&&
                    z.Plan.Hold.Hope==manual+(z.Goal?want:0)&&z.Plan.Left.Hope==h-z.Plan.Hold.Hope-z.Plan.Current.Hope);
            grid++;
        }
        check(grid==4704&&valid,"4704 组四种选择与余额对照，不用训练权重");
        var aim=new Plan.Wish("铃兰",path,new Price(3,2,0),true);
        Price m=new(0,1,0);
        var buy=new Plan.Option(new("买券",new Price(4,0,0),steps),Plan.Act.Ticket);
        var op=new Plan.Option(new("招募",new Price(0,2,0),steps),Plan.Act.Recruit,"铃兰",true);
        var hire=op with{Kind=Plan.Act.Hire,Permanent=false,Course=op.Course with{First=new Price(2,0,0)}};
        var promote=op with{Kind=Plan.Act.Advance,Who="芬",Permanent=false};
        Plan.Results RunPlan(Plan.Option option,Plan.Wish? goal=null,int ap=3)=>Plan.Compare(new Price(22,8,ap),m,new[]{option},routes,goal,held,false);
        check(RunPlan(op,aim).Rows.Single() is {Goal:true,Mode:Plan.Mode.Now,Plan.Hold.Hope:1},"当下可招目标不重复预留");
        check(!RunPlan(hire,aim).Rows.Single().Goal&&RunPlan(hire with{Permanent=true}).Rows.Length==0,"应急不充当常驻目标");
        check(RunPlan(hire with{Course=op.Course}).Rows.Length==0&&RunPlan(op with{Course=hire.Course}).Rows.Length==0&&
            RunPlan(promote with{Course=hire.Course}).Rows.Length==0,"不将希望和锭混作同一报价");
        check(RunPlan(promote).Rows.Length==1&&RunPlan(promote with{Who="铃兰"}).Rows.Length==0&&
            RunPlan(op with{Who="芬"}).Rows.Length==0,"不能重复招募或凭空进阶");
        check(RunPlan(buy).Rows.Single().AfterPurchase.Coins==18&&RunPlan(buy with{Who="铃兰"}).Rows.Length==0&&
            RunPlan(buy with{Relevant=true}).Rows.Length==0,"未开券不赠人或预支岗位");
        check(RunPlan(wait,aim with{Verified=false}).Rows.Single().Goal==false&&
            RunPlan(wait,aim with{Price=null}).Rows.Single().Goal==false&&
            RunPlan(wait,aim with{Name="芬"}).Rows.Single().Goal==false,"心愿、缺价和已有目标不扣钱");
        check(RunPlan(wait,aim with{Path=path with{Fare=new Price(1,1,0)}}).Rows.Length==1,
            "核实路径费用更改后，旧目标报价不能复用");
        check(RunPlan(wait with{Course=wait.Course with{Later=Array.Empty<Budget.Branch>()}}).Rows.Length==0&&
              RunPlan(op,aim,0).Rows.Length==0,"后续空白或行动不够就暂不推荐");
        var multi=Plan.Compare(new Price(20,7,3),m,new[]{wait},new[]{path,new Budget.Road("备线",new Price(1,0,2))},aim,held,false);
        check(Plan.TargetLine(multi.Rows.First(q=>q.Plan.Route=="备线"),aim).Contains("只在主线")&&
            Plan.TargetLine(multi.Rows.Single(q=>q.Goal),aim).Contains("铃兰留出 3 锭、2 希望"),"当前路径的目标与金额必须对应");
        check(multi.Rows.Count(q=>q.Goal)==1&&multi.Rows.Single(q=>q.Goal).Plan.Route=="主线","留资只在已核路径");
        var neither=Plan.Compare(new Price(20,7,3),m,new[]{wait},new[]{path,new Budget.Road("备线",new Price(1,0,2))},null,held,false);
        check(neither.Preferred.Length==2,"行动和锭互有余量，两条路都保留");
    }
    static ChainSheet SpendSetup(Run t,bool expiring=false){
        PreparePair(t);
        if(!expiring)Meal.MarkDuty(t,"安赛尔",Meal.Duty.Checked);
        t.HudStats["希望"]="9/12";
        var local=new ChainSheet{Known=true,ReserveAP=1};
        local.Ways[0]=new("主线",new Price(1,0,1));
        foreach(var n in t.Team)local.Selected[n]=new(n=="玛恩纳"?3:1,true);
        return local;
    }
    static void RepeatContract(Action<bool,string> check){
        var t=new Run{Id=873};
        var local=SpendSetup(t);
        const string who="夜莺";
        Meal.AddMember(t,who,2);t.Team.Add(who);
        check(Meal.MarkDuty(t,who,Meal.Duty.Last)&&Meal.FinishDuty(t,new Dictionary<string,bool>{{who,true}})&&
            Meal.CanRehire(t,who)&&!Meal.HeldForPlan(t).Contains(who)&&!Meal.OnTeam(t,who)&&BG.Rank(t,who)==2,"应急随队结算，历史名单不占现有席位");
        var before=JsonSerializer.Serialize(t);
        Meal.Slate List(string text,Meal.Voucher type=Meal.Voucher.Normal)=>Meal.Compare(t,Meal.Diagnose(t,Meal.Target(t)),text,type);
        var noPrice=List(who).Options.Single();var quoted=List(who+"=3");var bid=quoted.Options.Single();
        check(noPrice.Returning&&!noPrice.Quoted&&!noPrice.Spend&&noPrice.Price==null&&!noPrice.Result.Bid.Eligible,
            "仅重现不推价，不冒充原有进阶");
        check(bid.Returning&&!bid.Own&&bid.Grade==1&&bid.Result.Bid.Eligible&&quoted.Observed?.WithinBudget.Length==1&&quoted.Observed.WithinBudget[0].Name==who&&bid.Verb=="重招",
            "离队后核实价格按重新招募比较，旧精二不占当前资格");
        var rental=List(who+"=4",Meal.Voucher.Emergency).Options.Single();
        check(rental.Returning&&!rental.Own&&rental.Grade==2&&rental.Result.Bid.Eligible&&rental.Verb=="应急"&&
            !List(who,Meal.Voucher.Emergency).Options.Single().Result.Bid.Eligible,"再次应急按本次锭价，未核价先停");
        check(List("进阶券 "+who).Options.Any(q=>!q.Spend&&!q.Result.Bid.Eligible),"离队不能凭进阶券回场");
        var offers=ChainSheet.Choices(t,who+"=3",Meal.Voucher.Normal,2);
        local.Patches.Add(new(who,1,true,0,"",new Price(0,3,0),true));
        local.Policy.Target=who;local.Policy.First=Role.Heal;
        var yes=local.Policy.Calculate(t,local.Forecast(t,offers));
        check(yes.Preferred.Any(r=>r.Goal&&r.Action.Who==who&&r.Mode==Plan.Mode.Now)&&
            JsonSerializer.Serialize(t)==before,"重新招到目标可以填位，试算不写已招或预扣实价");
        Meal.Edit(t).Out.Add(BG.Identity(who));
        check(!Meal.CanRehire(t,who)&&!List(who+"=3").Options.Single().Result.Bid.Eligible&&!Meal.RecordReturn(t,who,true),
            "状态冲突和暂离先核实，不能拿报价恢复");
        Meal.Edit(t).Out.Clear();t.Done=true;
        check(!Meal.RecordReturn(t,who,false),"不修改已结算记录");
    }
    static void ActualQuotes(Action<bool,string> check){
        var t=new Run{Id=288};
        var local=SpendSetup(t,true);
        ChainSheet.Entry[] Read(string quote,bool emergency=false)=>ChainSheet.Choices(t,quote,
            emergency?Meal.Voucher.Emergency:Meal.Voucher.Normal,2);
        var offers=Read("夜莺=3",true);
        check(offers.Any(x=>x.Name=="夜莺"&&x.Temporary&&x.Quoted==3)&&!Read("夜莺",true).Any(x=>x.Name=="夜莺"),"仅核价的应急票能进入试算");
        var offer=new ChainSheet.Patch("夜莺",1,false,0,"",new Price(3,0,0),true);
        local.Patches.Add(offer);
        check(local.Forecast(t,offers).Plans.Choices.Length==0,"首战用过的应急不能补后战第二医疗");
        local.Patches[0]=offer with{Deferred=true};
        var held=local.Forecast(t,offers);
        check(held.Plans.Choices.Length==1&&held.Plans.Choices[0].Current.Coins==4&&held.Plans.Choices[0].Responses[0].Contains("首战未用"),
            "应急留给后战，一次支出且不填首战");
        local.Patches[0]=offer with{Deferred=true,Cost=default};
        check(local.Forecast(t,offers).Plans.Choices.Length==0,"报价被篡改时不记补位");
        local.Patches.Clear();Meal.MarkDuty(t,"苏苏洛",Meal.Duty.Waiting);
        var roster=Read("");
        check(roster.Any(q=>q is {Name:"苏苏洛",Owned:true,Temporary:true}),"实际未参战的已招应急可作为后战后备");
        local.Patches.Add(new("苏苏洛",1,false,1,"",default,true));
        check(local.Forecast(t,roster).Plans.Choices.Any(),"后战单独核实上场");
        local=SpendSetup(t);
        Meal.AddMember(t,"芬",1);
        Meal.AddMember(t,"维什戴尔",1);t.Team.Add("维什戴尔");local.Selected["维什戴尔"]=new(1,true);
        var advanced=Read("维什戴尔=3");
        check(advanced.Any(q=>q.Promotion&&q.Name=="维什戴尔"),"已招精一券面可进阶");
        var change=new ChainSheet.Patch("维什戴尔",3,true,0,"",new Price(0,3,0),true);
        local.Patches.Add(change);
        var promoted=local.Forecast(t,advanced).Alternatives.FirstOrDefault(q=>q.Offer?.Promotion==true);
        check(promoted!=null&&promoted.Crew.Length==t.Team.Count&&promoted.Crew.Single(z=>z.Name=="维什戴尔").Skill.Slot==3&&
            BG.Rank(t,"维什戴尔")==1,"满编原位进阶，不加人或写练度");
        local.Patches.Clear();local.Patches.Add(change with{Replace="米格鲁"});
        check(!local.Forecast(t,advanced).Alternatives.Any(q=>q.Offer?.Promotion==true),"进阶不替换另一人");
        local.Patches.Clear();local.Patches.Add(new("铃兰",1,true,0,"米格鲁",new Price(0,4,0),true));
        check(!local.Forecast(t,Read("铃兰=4")).Alternatives.Any(z=>z.Offer?.Name=="铃兰"),"换下唯一坦克会丢岗");
        local.Patches.Clear();local.Patches.Add(new("铃兰",1,true,0,"",new Price(0,4,0),true));
        check(!local.Forecast(t,Read("铃兰=4")).Alternatives.Any(z=>z.Offer?.Name=="铃兰"),"满编不可再塞一人");
    }
    void CheckDecisions(Action<bool,string> check,Action<string,int,int> page,Action<string> tap){
        if(!testing||!example||target!=null)throw new InvalidOperationException("只允许本机演示");
        if(Meal.Black){CheckSpendOracle(check);ActualQuotes(check);RepeatContract(check);SpendSetup(run);}
        MainRoute();OpenLunch(false);
        if(!Meal.Black){
            page("access",950,580);
            check(!ThemeElements<Button>((DependencyObject)Content).Any(b=>AutomationProperties.GetName(b)=="参谋 · 连打"),"仅黑流连打比较");
            return;
        }
        string Save()=>JsonSerializer.Serialize(run);
        var book=Save();
        var root=(FrameworkElement)Content;
        void Layout(){
            root.Measure(new Size(1366,768));root.Arrange(new Rect(0,0,1366,768));root.UpdateLayout();
        }
        IEnumerable<T> Each<T>() where T:DependencyObject=>ThemeElements<T>(root);
        bool Says(string part){Layout();return Each<TextBlock>().Any(x=>x.Text.Contains(part));}
        void Fill(string key,string value){
            Layout();
            var box=Each<TextBox>().First(x=>AutomationProperties.GetName(x)==(key=="姓名"?"取舍 · 目标姓名":"连打 · 输入 "+key));
            box.Text=value;
        }
        void Choose(string value)=>tap("连打 · "+value);
        void Compare(string value)=>tap("取舍 · "+value);
        void Draw(string id,int w=1366,int h=768)=>page(id,w,h);
        tap("参谋 · 连打");Choose("页4");Draw("unverified",950,580);
        check(Says("等待核实")&&Says("补位预算"),"未核价格和编队不承诺");
        Compare("两战");
        foreach(var n in run.Team.ToArray()){
            Choose("技能 "+n+" "+(n=="玛恩纳"?3:1));Choose("留队 "+n);
        }
        Choose("去预算");Fill("保留","1");Choose("留行动");
        Fill("主线锭","1");Fill("主线希望","0");Fill("主线行动","1");Choose("主线");Choose("原队");
        lunchQuote="夜莺=3";LunchRefresh(false);
        check(blackDesk.Selected.Count==7&&blackDesk.Ways[0]!=null,"改券保留两战技能和路线");
        Choose("人选 夜莺");Choose("替补技能 1");Choose("替补留队");Choose("加选项");Choose("看取舍");
        Compare("首战治疗");Fill("姓名","铃兰");Compare("心愿");Draw("wish");
        check(Says("只记心愿")&&blackDesk.Policy.Locked==null&&Says("优先看   现在投入"),"心愿不扣希望，实际可补额外岗位");
        Fill("目标锭","0");Fill("目标希望","4");Fill("目标行动","0");Compare("锁定 主线");
        Draw("both");Draw("small",950,580);Draw("display-150",1280,720);
        check(Says("优先看   兼得")&&Says("夜莺")&&Says("另留 0 锭  /  4 希望")&&Says("首战另补续航"),"兼得 · 额外岗位与目标价均保住");
        foreach(int i in new[]{1,2,3,0}){
            Compare("看 "+i);check(Says("最终可用")&&Says(i==2?"另留 0 锭":i==3?"当前编队":"夜莺"),"四种模式切换 "+i);
        }
        Compare("优先项");Fill("目标希望","5");
        check(!Says("优先看   兼得")&&blackDesk.Policy.Locked==null&&Says("只记心愿"),"改价立即撤掉旧目标锁定");
        Compare("锁定 主线");Draw("tradeoff");
        check(blackDesk.Policy.Locked?.Price?.Hope==5&&Says("优先看   现在投入")&&Says("若同时保留铃兰，还少 1 希望"),"差一希望时说明缺口");
        Compare("优先目标");Draw("hold");
        check(Says("优先看   为目标留资")&&Says("当前编队")&&Says("已为铃兰留出 5 希望"),"先保目标只在两战必需分工满足时有效");
        Compare("清目标");Compare("购券");Fill("商店锭","2");Compare("商价");
        var options=ChainSheet.Choices(run,lunchQuote,lunchKind,lunchSeats);
        Plan.Results Read()=>blackDesk.Policy.Calculate(run,blackDesk.Forecast(run,options));
        check(Read().Rows.Any(r=>r.Action.Kind==Plan.Act.Ticket&&!r.Preferred&&r.Reason.Contains("没开券不计人")),"未开券能比支出，没奖励人手");
        Compare("撤回");Compare("餐叉");Fill("商店锭","8");Compare("商价");
        var priced=Read().Rows.Where(r=>r.Action.Kind==Plan.Act.Shop).ToArray();
        check(priced.Length>0&&priced.All(r=>r.Reason.Contains("安赛尔")&&!r.Reason.Contains("苏苏洛")&&r.Plan.Current.Coins==9),
            "实价购买只看本战受益人，不把后备计入");
        Fill("商店锭","9");
        check(blackDesk.Policy.ShopPrice==null&&Says("等待核对"),"商店改价清空旧试算");
        Compare("商价");check(Read().Rows.Any(r=>r.Action.Kind==Plan.Act.Shop&&r.Plan.Current.Coins==10),"重新核实新价");
        Draw("shop");check(book==Save(),"心愿、购券、藏品与兼得试算未写本局");
        lunchQuote="";LunchRefresh(false);
        check(!blackDesk.Patches.Any(p=>p.Name=="夜莺")&&blackDesk.Selected.Count==7,"离开原券清空报价方案");
        Draw("buy");
        check(Says("银餐叉")&&Says("可受益"),"当前试购增量与受益对象可见");
        Choose("页2");Fill("主线锭","3");Choose("主线");Choose("页4");
        check(book==Save()&&Says("最终可用"),"更新路线只影响试算");
        tap("参谋 · 返回地图");Demo();TogglePanel("地图");OpenLunch(true);tap("参谋 · 连打");Choose("页4");
        Draw("hud",1600,900);
        check(blackHud.Policy.Target==""&&blackHud.Policy.Shop==""&&previewHud&&target==null&&!floating&&Save()==book,
            "Tab 预览保留独立试算，不借桌面报价");
    }
}
