// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using HPlan=Bento.Strategy.HopeBudget;
using LifePlan=Bento.Strategy.HopeBudget.Horizon;
using Spend=Bento.Strategy.HopeBudget.Intent;
namespace Tide;

internal static partial class LunchCoach
{
    internal static HPlan.Reading LookAhead(Run r,Field f,Slate slate,HPlan.Aim wish)
    {
        int? health=Life(r),shield=Shield(r);
        bool urgent=health is >0 && shield is >=0 && health+shield<=3;
        if(wish.Mode==LifePlan.BeforeReset&&ResetAt(r)!=Window.Considering)
            return new(Spend.Verify,"点墨条件已变，请重核目标和余额");
        var quotes=slate.Options.Select(o=>new HPlan.Option(o.Name,o.Result,o.Proposed,o.Quoted,
            o.Impact?.Effect?.LostSurvival==true){Mechanism=o.Mechanism,Bind=o.Mechanism==EchoMove,Match=o.Counter is {Clean:true} proof?proof.Cover:null}).ToArray();
        var reading=HPlan.Read(f.Fit,Hope(r),Math.Clamp(Read(r).ReserveHope,0,999),wish,quotes,
            f.Active.Length!=0&&!f.TeamOnly&&f.Unknown.Length+f.Unverified+slate.Skipped.Length==0&&
            !r.Done&&!ChainLocked(r)&&!VerifyFirst(r),urgent,f.Target!=null);
        // The default bridge trades only on price and role coverage. Keep it
        // visible, but do not silently undo a decisive, affordable preference.
        // Named targets, missing evidence, danger and protected budgets win.
        if(reading.What==Spend.Bridge&&reading.Pick is {} lead&&slate.PolicyWinner==lead.Name&&
           wish.Mode==LifePlan.Open&&wish.Here==null&&!urgent&&health is >3&&
           reading.Budget is {Allowed:true,ExtraShort:0}&&reading.Other!=null&&
           quotes.All(x=>x.Exact&&!x.Quote.Limited&&x.Quote.Status!=Actionability.Verify)&&
           !Read(r).Stale&&!r.UnclearLayer&&f.Plan.Limited==false)
            return reading with{What=Spend.Use,Why="当前优先人选在可用希望内，低价人选也能补位"};
        // With a price-sensitive order the free option can now lead. Check the
        // best paid alternative against that very card, without moving either
        // row or promoting a conditional burst into a reason to spend.
        if(reading is {What:Spend.Free,Pick:{Mechanism:""} free,Budget:{Price:0}}&&
           wish.Mode==LifePlan.Open&&wish.Here==null&&!urgent&&health is >3&&
           f.Prep is {CanGuide:true,Certain:true}&&slate.Skipped.Length==0&&
           quotes.FirstOrDefault(q=>q.Exact&&q.Quote is {Status:Actionability.Take,Bid.Cost:>0}) is {} paid){
            var second=HPlan.Read(f.Fit,Hope(r),Math.Clamp(Read(r).ReserveHope,0,999),wish,
                quotes.OrderByDescending(q=>ReferenceEquals(q,paid)).ToArray(),true,urgent,f.Target!=null);
            var both=KeepHopeChoice(r,f,slate,wish,quotes,second);
            if(both.What==Spend.Trade&&both.Other is {Price:0}&&ReferenceEquals(both.Alternative,free)&&
               both.Foregone.Length>0)return both;
        }
        return KeepHopeChoice(r,f,slate,wish,quotes,reading);
    }

    // A saved hope budget can coexist with a genuine zero-price bench option.
    // Leave spending, formation, target selection and ranking to their original gates.
    internal static bool FreeReserve(Quote q)=>Black&&q.Quoted&&q.Price==0&&q.Fits&&!q.Own&&!q.Returning&&
        q.Verb is ("临招" or "首招")&&q.Note==""&&q.Result.Status==Actionability.Save&&
        q.Result.Slot.HasValue&&!q.Result.Limited&&q.Result.Bid is {Eligible:true,CanField:true,Cost:0}&&
        q.Impact?.Effect?.LostSurvival!=true;

    // A stronger conditional score is not itself a reason to spend a full
    // hire when a free card still covers every reliable post. Keep both.
    static HPlan.Reading KeepHopeChoice(Run r,Field f,Slate slate,HPlan.Aim aim,HPlan.Option[] list,HPlan.Reading old)
    {
        if(old.What!=Spend.Use||old.Budget is not {Price:>0} bill||
           old.Pick is not {After:{Limited:false} front,Mechanism:""} picked||
           aim.Mode!=LifePlan.Open||aim.Here!=null||slate.Hire!=null||slate.Skipped.Length>0||
           f.Prep is not {CanGuide:true,Certain:true} p||p.Stage!=f.Target?.id||
           // A known life total above three is sufficient, even if the
           // optional Sui shield field was not independently confirmed.
           Life(r) is not >3||Shield(r) is <0||picked.Risk)return old;
        var head=slate.Options.FirstOrDefault(v=>v.Name==picked.Name);
        if(head is not {PlainRecruit:true,Fits:true,Quoted:true}||head.Impact?.Change>0)return old;
        var line=CounterLine.Assign(p.Match.Posts,front.Skills,p.Excluded);
        if(!line.Keeps(p.Line))return old;
        int Stable(Plan plan,Need n)=>Math.Min(n.Count,plan.Skills.Values.Count(c=>n.Coverage(c)==2));
        for(int i=0;i<list.Length;i++){
            var q=list[i];var offer=slate.Options[i];var alt=q.Quote;
            if(!offer.PlainRecruit||!offer.Fits||offer.Price!=0||!offer.Quoted||q.Risk||q.Mechanism!=""||
               !alt.Bid.Eligible||!alt.Bid.CanField||alt.Limited||alt.Status!=Actionability.Take||
               alt.Bid.Cost!=0||alt.Left!=bill.Hope||!alt.Slot.HasValue||alt.Loses.Length!=0||
               offer.Impact?.Change<0||p.Excluded.Contains(alt.Bid.Member.Id)||
               q.After is not {Limited:false} spare||!spare.Skills.TryGetValue(alt.Bid.Member.Id,out var skill)||
               skill.Slot!=alt.Slot||!CounterLine.Protects(front,spare)||!CounterLine.Protects(f.Plan,spare))continue;
            if(f.Fit.Needs.Any(n=>Stable(spare,n)<Stable(front,n)||Stable(spare,n)<Stable(f.Plan,n))||
               !CounterLine.Assign(p.Match.Posts,spare.Skills,p.Excluded).Keeps(line))continue;
            var edge=f.Fit.Needs.Where(n=>spare.Strength[n.Role]<front.Strength[n.Role]).Select(n=>n.Role).Distinct().ToArray();
            if(edge.Length==0||HPlan.Account(bill.Hope,bill.Hard,0,aim) is not {Allowed:true} other)continue;
            return new HPlan.Reading(Spend.Trade,"零希望也能补齐同样的稳定分工，另核"+Join(edge)+"能否触发",
                picked,q,old.For,bill,other){Foregone=edge};
        }
        return old;
    }
}

public sealed partial class Shell
{
    // Local to one rendered ticket. A new voucher, theme or reopened plan never inherits "last".
    static string HopeTitle(HPlan.Reading note)=>note.What switch{
        Spend.Hold=>"先存希望",
        Spend.Use=>"可以花  ·  "+note.Pick!.Name,
        Spend.Free=>"零希望  ·  "+note.Pick!.Name,
        Spend.Bridge=>"低价过渡  ·  "+note.Alternative!.Name,
        Spend.Trade=>"先比较得失",
        _=>"先核实，再决定"
    };
    static string HopeMath(HPlan.Reading note,HPlan.Aim plan)
    {
        string title=note.For==Role.None?"":Meal.Title(note.For)+"  ·  ";
        if(note.Budget is not {} bill)return title+note.Why;
        string Calc(HPlan.Option option,HPlan.Balance a){
            string delta=plan.Goal==0?"":
                a.Short==0?"，够留":a.WasShort==0?"，差 "+a.Short:
                a.ExtraShort>0?"，缺口 "+a.WasShort+" → "+a.Short:"，仍差 "+a.Short;
            return option.Name+" 花 "+a.Price+" 余 "+a.Left+delta;
        }
        string s=title+note.Why+"。"+Calc(note.Pick!,bill);
        if(note.Other is {} other)return s+"。"+Calc(note.Alternative!,other)+"，可省 "+(bill.Price-other.Price)+"。仅对比分工，另核练度和技能时机。";
        if(note.Partial is {} temp&&note.Foregone.Length>0){
            int amount=temp.Quote.Bid.Cost!.Value;
            return s+"。只补"+Meal.Title(note.For)+"可看"+temp.Name+"（"+amount+" 希望），还需另补"+Meal.Join(note.Foregone)+"。";
        }
        if(plan.Mode==LifePlan.Open&&bill.Price>0){
            int a=bill.Left-bill.Hard+1,b=bill.Hope-bill.Hard;
            if(a>0&&a<=b){
                if(bill.Hard>0)s+="。手动预留 "+bill.Hard+" 另算，还能用 "+(bill.Left-bill.Hard);
                s+="。若下张"+(bill.Hard>0?"另需 ":"要 ")+(a==b?a.ToString():a+"–"+b)+" 希望，这次花完就不够";
            }
        }
        return s+"。";
    }
    UIElement HopeView(Meal.Field field,Meal.Slate slate,HPlan.Aim plan,HPlan.Aim saved,Action<HPlan.Aim> change,out (string Headline,bool Verify) result,bool compareSeat=false)
    {
        var note=Meal.LookAhead(run,field,slate,plan);
        string headline=HopeTitle(note);
        var choices=Meal.Targets(run,field,slate,plan);
        var current=choices.FirstOrDefault(x=>x.Tag==plan.Here);
        bool stale=plan.Here!=null&&current==null;
        int hard=Math.Clamp(Meal.Read(run).ReserveHope,0,999);
        int? hope=Meal.Hope(run);
        bool last=plan.Mode==LifePlan.Last;
        bool reset=plan.Mode==LifePlan.BeforeReset;
        var window=Meal.ResetAt(run);
        string[] PriceList(string n)=>Enumerable.Range(0,13).Select(q=>q==0?"不设"+n:n+" "+q).ToArray();
        void Set(int goal,int advance){
            var mode=goal+advance==0?LifePlan.Open:plan.Mode==LifePlan.Separate?LifePlan.Separate:LifePlan.Together;
            change(new(mode,goal,advance));
        }
        Button Price(string label,int index,Action<int> write){
            if(testing&&example){if(label=="后手")testLater=write;else testGrowth=write;}
            var texts=PriceList(label);
            var pick=Named(Pick(texts[index],texts,write,113),"留希望 · "+label);
            pick.Margin=M(0,0,5,4);return pick;
        }
        var line=new WrapPanel();
        if(!plan.Final){
            line.Children.Add(Price("后手",plan.Later,k=>Set(k,plan.Promote)));
            line.Children.Add(Price("进阶",plan.Promote,k=>Set(plan.Later,k)));
        }
        if(plan.Goal>0&&hard>0)line.Children.Add(LunchButton(plan.Mode==LifePlan.Separate?"另加预留":"含预留",
            ()=>change(plan with { Mode=plan.Mode==LifePlan.Separate?LifePlan.Together:LifePlan.Separate }),false,"留希望 · 分开"));
        if(plan.Mode==LifePlan.Open&&plan.Here==null&&Meal.CatPrice(run,field,slate) is int target){
            var keepCat=LunchButton("给酒神试留 "+target,()=>Set(target,0),false,"留希望 · 酒神");
            keepCat.ToolTip=(Meal.SnowRate(run,6) is {Cut:>0} cut?"计入「"+cut.Caption+"」，按折后首招估算":"标准首招估算")+"，含手动预留。只试算眼前这张券，不扣希望，也不假定下张一定有酒神。";
            line.Children.Add(keepCat);
        }
        if(choices.Length!=0)line.Children.Add(SelectOnTicket(choices,plan,change));
        if(!reset)line.Children.Add(LunchButton(last?"撤销末券":"这是末券",()=>change(last?saved:new(LifePlan.Last)),last,"留希望 · 末券"));
        if(!last&&window==Meal.Window.Considering)line.Children.Add(LunchButton(reset?"撤销点墨试算":"下步点墨",()=>change(reset?saved:new(LifePlan.BeforeReset)),reset,"留希望 · 点墨"));
        string at=hope==null?"余额待核":"希望 "+hope;
        string grouping=plan.Goal==0||hard==0?"":plan.Mode==LifePlan.Separate?"（另加手动预留）":"（含手动预留）";
        string keep=reset?"点墨前试算":last?"末券，仍保手动预留":plan.Goal>0?
            (current==null?"后续想留 ":"原计划 ")+plan.Later+" + "+plan.Promote+ "，合计要留 "+plan.Floor(hard)+grouping:"下张券价可试填";
        string sub=at+"   /   手动预留 "+hard+"   /   "+keep;
        var meter=ActiveLevel();
        int lv=meter?.Level??ManualLevel();
        int add=CommandForecast.NextGain(lv,meter);
        if(!last&&!reset&&add>0&&hope is int cash){
            sub+=$"   /   升到 {lv+1} 级 +{add}，不花费预计 {cash+add}（未入账）";
        }
        var label=WrapText(sub,12,Skin.Accent,M(0,1,0,4));
        label.Uid="留希望 · 门槛";
        string body=HopeMath(note,plan),moreText="";
        if(current!=null){
            (headline,body,moreText)=Meal.ExplainTarget(run,field,current,plan,note);
        }else if(stale){
            headline="请重新核对目标";
            body="报价、阶段或本券可选范围变化，继续保留原预算。";
        }else if(note.Budget==null&&hope.HasValue){
            if(Meal.Black&&!compareSeat&&note.What==Spend.Hold&&note.Pick==null&&
                note.Partial==null&&slate.Hire==null&&slate.Skipped.Length==0&&
                lunchKind is (Meal.Voucher.Normal or Meal.Voucher.Retrieved or Meal.Voucher.Initial)&&
                slate.Options.FirstOrDefault(q=>Meal.FreeReserve(q)&&q.Result.Left==hope) is {} spare){
                headline="不花希望，也会用掉本券";
                bool protectedQuote=slate.Options.Any(q=>q.Quoted&&q.Price>0&&q.Result.Status==Actionability.Save&&
                    q.Result.Left>=0&&q.Result.Left<hard);
                body=(protectedQuote?"保住手动预留。":"")+spare.Name+"可按 0 希望"+spare.Verb+
                    "，对当前阵容补强有限。需要替补再选，确认后本券就用掉了";
            }
            var prices=slate.Options.Where(o=>o.Quoted&&o.Fits&&o.Result.Status is Actionability.Take or Actionability.Save)
                .Select(x=>HPlan.Account(hope,hard,x.Price,plan))
                .OfType<HPlan.Balance>().Where(x=>x.Allowed).Select(x=>x.Price).Distinct().OrderBy(x=>x).ToArray();
            if(prices.Length>0){
                string Compare(int price){
                    var bill=new HPlan.Balance(hope.Value,hard,price,plan.Floor(hard));
                    return "花 "+price+" 余 "+bill.Left+(bill.Short>0?"，差 "+bill.Short:"");
                }
                body+="。只对已核价格算账，"+string.Join("  /  ",prices.Take(3).Select(Compare))+
                    (prices.Length>3?" 等":"")+"。";
            }
        }
        if(compareSeat&&note.What==Spend.Hold&&!stale&&current==null){
            headline="原阵容先存希望，换人另算";
            body="若不换人，"+body;
        }
        var detail=WrapText(body,13,note.What is Spend.Verify or Spend.Trade?Skin.Second:Skin.Light,M(0,0,0,6));
        detail.Uid="留希望 · 建议";
        var pane=V(label,line,detail);
        void Add(string text,string key){
            if(text.Length==0)return;
            var more=WrapText(text,12,Skin.Second,M(0,0,0,4));
            more.Uid="留希望 · "+key;pane.Children.Add(more);
        }
        Add(moreText,"抵扣说明");
        if(!last&&!reset&&!stale&&!compareSeat&&plan.Goal>0&&note.What!=Spend.Verify&&
            !Meal.ChainLocked(run)&&!Meal.VerifyFirst(run)&&hope.HasValue){
            var trial=plan.Here is {} here?HPlan.Redeem(hope,hard,plan,here)?.Cash:note.Budget;
            if(trial is {Floor:>0} &&TicketBattle(trial,meter) is {} nextBattle)pane.Children.Add(nextBattle);
        }
        Add(Meal.ResetAdvice(window,reset),"清空提醒");
        if(current==null&&!stale)Add(Meal.KeepTicket(run,lunchKind,note,plan),"存券");
        pane.ToolTip="后手是下一张目标的假设报价，「进阶」是为之后进阶另留的希望。默认包含手动预留，若是两件事可切到「另加预留」。末券和点墨都只暂停后手试算，不动手动预留。仅试算当前券，不改存档，不提前加升级收入。";
        result=(headline,current==null&&!stale&&note.What==Spend.Verify);
        return pane;
    }
    UIElement? KeepHistory(Meal.Quote q,HPlan.Aim plan,Dictionary<string,int> before,Action refresh)
    {
        int? hope=Meal.Hope(run);
        int hard=Math.Clamp(Meal.Read(run).ReserveHope,0,999);
        if(!Catalog.Sui||lunchKind!=Meal.Voucher.Candle||run.Done||Meal.ChainLocked(run)||Meal.VerifyFirst(run)||
            q.Verb is not ("招募" or "进阶")||!q.Quoted||!q.Fits||q.Price==null||q.Ticket.Direct||q.Ticket.Temporary||
            !q.Result.Bid.Eligible||!q.Result.Bid.CanField||q.Result.Status is Actionability.Invalid or Actionability.OffTeam||
            HPlan.Account(hope,hard,q.Price,plan) is not {} bill||bill.Left!=q.Result.Left)return null;
        string key=q.Verb+" "+q.Name;
        string Select(int? i)=>i==null?"存前"+q.Verb+"价":"原"+q.Verb+"价 "+i;
        string[] values=new[]{"未核对"}.Concat(Enumerable.Range(0,13).Select(x=>"同人"+q.Verb+"原价 "+x)).ToArray();
        int? prev=before.TryGetValue(key,out int n)?n:null;
        void Old(int i){
            if(i<0||i>=values.Length)return;
            if(i==0)before.Remove(key);else before[key]=i-1;
            refresh();
        }
        if(example&&testing)testOld[key]=Old;
        var old=Named(Pick(Select(prev),values,Old,117),"留希望 · 存前 "+key);
        var compare=WrapText(prev.HasValue?Meal.CompareStored(prev,q.Price,hope,hard,Meal.GoalAfter(q,plan)).Message:
            "同券、同人、同为"+q.Verb+"才填。",12,prev.HasValue?Skin.Light:Skin.Dim,M(0,3,0,3));
        old.ToolTip="只填留存之前见过的"+q.Name+q.Verb+"实价。临招或直升改变、换人、仅秉烛或换券都不作差。";
        compare.Uid="留希望 · 差价 "+key;
        var row=new DockPanel{LastChildFill=true,Margin=M(0,1,0,4)};
        old.Margin=M(0,0,7,0);DockPanel.SetDock(old,Dock.Left);
        row.Children.Add(old);row.Children.Add(compare);
        return row;
    }
}
