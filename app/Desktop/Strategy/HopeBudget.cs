// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
namespace Bento.Strategy;

// A reversible what-if against the visible voucher. Never books a not-yet-seen reward.
// Hard is always protected. The desired future budget overlaps it unless Separate is selected.
internal static class HopeBudget
{
    internal enum Horizon { Open, Together, Separate, Last, BeforeReset }
    internal enum Portion { Recruit, Advance, Both }
    internal readonly record struct Pick(string Name,string Action,int Price,Portion Leg);
    internal readonly record struct Aim(Horizon Mode=Horizon.Open,int Later=0,int Promote=0,Pick? Here=null)
    {
        internal bool Valid=>Enum.IsDefined(Mode)&&Later>=0&&Later<=12&&Promote>=0&&Promote<=12&&
            (Mode is Horizon.Open or Horizon.Last or Horizon.BeforeReset ? Later==0&&Promote==0 : Later+Promote>0)&&
            (Here is not {} tag||(!string.IsNullOrWhiteSpace(tag.Name)&&!string.IsNullOrWhiteSpace(tag.Action)&&
              tag.Price is >=0 and <=9999&&tag.Leg switch {
                Portion.Recruit=>Later>0, Portion.Advance=>Promote>0,
                Portion.Both=>Later>0&&Promote>0,_=>false}));
        internal bool Final=>Mode is Horizon.Last or Horizon.BeforeReset;
        internal int Goal=>Final||Mode==Horizon.Open?0:Later+Promote;
        internal int Floor(int hard)=>Mode==Horizon.Separate?hard+Goal:Math.Max(hard,Goal);
    }
    internal readonly record struct Balance(int Hope,int Hard,int Price,int Floor)
    {
        internal int Left=>Hope-Price;
        internal int Free=>Math.Max(0,Hope-Hard);
        internal int WasShort=>Math.Max(0,Floor-Hope);
        internal int Short=>Math.Max(0,Floor-Left);
        internal int ExtraShort=>Short-WasShort;
        internal bool Allowed=>Price==0||Price<=Free;
    }
    internal static Balance? Account(int? hope,int hard,int? price,Aim aim)
        =>hope is >=0 and <=9999 && price is >=0 and <=9999 && hard is >=0 and <=999 && aim.Valid
            ?new(hope.Value,hard,price.Value,aim.Floor(hard)):null;

    // Redeem one named leg only. The amount actually paid replaces its estimate.
    // The manual floor survives, including when the remaining wish is empty.
    internal static Aim Remaining(Aim a,Pick pick)
    {
        if(!a.Valid||a.Here!=pick)return a with{Here=null};
        int price=pick.Leg==Portion.Advance?a.Later:0;
        int next=pick.Leg==Portion.Recruit?a.Promote:0;
        return price+next==0 ? new Aim() : new Aim(a.Mode,price,next);
    }
    internal readonly record struct Settlement(Balance Cash,int Forecast,int Additional,int StillNeed,Aim Remaining);
    internal static Settlement? Redeem(int? hope,int hard,Aim a,Pick pick)
    {
        if(!a.Valid||a.Here!=pick)return null;
        Aim left=Remaining(a,pick);
        var billed=Account(hope,hard,pick.Price,left);
        if(billed is not {} cash)return null;
        int forecast=a.Goal-left.Goal;
        return new(cash,forecast,pick.Price-forecast,left.Goal,left);
    }

    internal sealed record Option(string Name,Review Quote,Plan? After,bool Exact,bool Risk)
    {
        internal CounterLine.Report? Match {get;init;}
        internal string Mechanism {get;init;}="";
        internal bool Bind {get;init;}
    }
    internal enum Intent { Verify, Hold, Bridge, Use, Trade, Free }
    internal sealed record Reading(Intent What,string Why,Option? Pick=null,Option? Alternative=null,
        Role For=Role.None,Balance? Budget=null,Balance? Other=null)
    {
        internal Option? Partial { get; init; }
        internal Role[] Foregone { get; init; }=Array.Empty<Role>();
    }
    internal static Reading Read(Roster field,int? hope,int hard,Aim aim,Option[] ranked,
        bool verified,bool danger,bool target)
    {
        Reading Verify(string note)=>new(Intent.Verify,note);
        if(!aim.Valid || hard is <0 or >999)return Verify("先核对预留和目标价格");
        if(hope is not (>=0 and <=9999))return Verify("重新核实当前希望，再比较花与留");
        if(!verified||field.Before.Limited)return Verify("先核实阵容、阶段和可出战人选");
        if(ranked.Length==0)return Verify("先填这张券上的候选和实价");
        if(ranked.Select(c=>c.Name).Distinct().Count()!=ranked.Length)return Verify("同名报价有冲突");
        bool Candidate(Option x)=>x.Quote.Status==Actionability.Take&&x.Quote.Bid.Eligible&&x.Quote.Bid.CanField;
        bool Known(Option x)=>x.Exact&&!x.Quote.Limited&&x.After is {Limited:false}&&
            x.Quote.Slot!=null&&Account(hope,hard,x.Quote.Bid.Cost,aim) is {Allowed:true} bill&&
            bill.Left==x.Quote.Left&&x.After.Skills.TryGetValue(x.Quote.Bid.Member.Id,out var picked)&&picked.Slot==x.Quote.Slot;
        var first=ranked.FirstOrDefault(Candidate);
        if(first==null){
            if(ranked.Any(x=>x.Quote.Status==Actionability.Verify||!x.Exact&&x.Quote.Status is not (Actionability.Invalid or Actionability.OffTeam)))
                return Verify("有未核标价，先补实价");
            return new(Intent.Hold,ranked.Any(x=>x.Quote.Bid.Cost>0&&x.Quote.Left>=0&&x.Quote.Left<hard&&x.Quote.Status==Actionability.Save)?
                "先保住手动预留，别动这笔希望":"当前报价没有能补足缺口的可付方案，先留希望");
        }
        if(!Known(first))return Verify("先看首选的实际标价和可用技能");
        if(ranked.Any(x=>x.Name==""||!string.Equals(x.Name,x.Name.Trim(),StringComparison.Ordinal)))return Verify("先核对券面姓名");
        if(first.Risk)return Verify("藏品会改变生存线，先核对承伤");
        int Price(Option x)=>x.Quote.Bid.Cost!.Value;
        Balance Tab(Option x)=>Account(hope,hard,Price(x),aim)!.Value;
        int Stable(Plan p,Need n)=>Math.Min(n.Count,p.Skills.Values.Count(s=>n.Coverage(s)==2));
        bool Falls(Option x)=>x.Quote.Loses.Length!=0||field.Needs.Any(n=>Stable(x.After!,n)<Stable(field.Before,n));
        var best=Tab(first);
        if(Falls(first))return new(Intent.Trade,"会削弱原有分工，先确认有谁接替",first,Budget:best);
        if(first.Mechanism!=""){
            if(danger)return new(Intent.Trade,"先保眼前接线与续航，再考虑决战对策",first,Budget:best);
            if(best.ExtraShort>0)return new(Intent.Hold,"这笔会挤占后续目标。先存希望，除非确认改走本券对策",first,Budget:best);
            if(aim.Here is {} named&&named.Name!=first.Name)
                return new(Intent.Trade,"另有点名目标，先比这张券的两种用法",first,Budget:best);
            return new(best.Price==0?Intent.Free:Intent.Use,
                first.Bind?(best.Price==0?"零希望可补束缚窗口，仍占一券":"可补束缚窗口，留出后续目标希望"):
                best.Price==0?"这张券能补上改道，零希望仍占一券":
                    aim.Goal>0?"能补上改道，也留得出后续目标希望":"能补上改道，另核后续进阶费用",first,Budget:best);
        }
        var gains=field.Needs.Where(n=>Stable(first.After!,n)>Stable(field.Before,n)).ToArray();
        var now=gains.FirstOrDefault(n=>
            (danger&&(n.Role is Role.Block or Role.Heal or Role.Guard)&&Stable(field.Before,n)==0)||
            (target&&n.Weight>=24&&n.Role!=Role.Heal&&Stable(field.Before,n)<n.Count));
        var main=now??gains.FirstOrDefault();
        if(first.Quote.Improves.Length==0&&gains.Length==0)
            return new(Intent.Hold,best.Price==0?"零价也占这张券，未补新分工，先核实用途":"没补上新的分工，不为同类加成转队",first,Budget:best);
        if(best.Price==0)return new(main==null?Intent.Trade:Intent.Free,main==null?"零希望，先核实技能触发和本战能否上阵":"不花希望，仍要比较本券其他用途",first,For:main?.Role??Role.None,Budget:best);
        if(main==null)return new(Intent.Trade,"只补到条件覆盖，先看技能能否赶上",first,Budget:best);
        // A budget substitute must preserve every currently improved role, even conditional coverage.
        // Matching task coverage does not imply equal stats, damage, or control windows.
        bool SamePosts(Option x)=>first.Match==null||x.Match?.Keeps(first.Match)==true;
        bool Covers(Option x)=>SamePosts(x)&&field.Needs.All(n=>Stable(x.After!,n)>=Stable(first.After!,n)
            &&x.After!.Strength[n.Role]>=first.After!.Strength[n.Role]);
        var alt=ranked.Where(x=>x!=first&&Candidate(x)&&Known(x)&&!x.Risk&&Price(x)<best.Price&&!Falls(x)&&Covers(x))
            .OrderBy(Price).FirstOrDefault();
        bool unknown=ranked.Any(x=>x!=first&&(x.Quote.Status==Actionability.Verify||
            (!x.Exact||x.Quote.Limited)&&x.Quote.Status is Actionability.Save or Actionability.Take or Actionability.CannotPay));
        if(alt!=null&&!aim.Final){
            bool tight=Tab(alt).ExtraShort>0;
            return new(tight?(now==null?Intent.Hold:Intent.Trade):Intent.Bridge,
                tight?"低价补位也会挤占目标预算，若能过这战可先等":"按已核职责，低价人选也能补位",first,alt,main.Role,best,Tab(alt));
        }
        if(unknown)return new(Intent.Verify,"还有未核价格或分工，先补齐再花",first,For:main.Role,Budget:best);
        if(aim.Final)
            return new(Intent.Use,aim.Mode==Horizon.Last?"已标末券，补本战缺口，仍保留手动预留":"确定要清空时，先补有用分工，仍保护手动预留",first,For:main.Role,Budget:best);
        if(now!=null)return new(best.ExtraShort>0?Intent.Trade:Intent.Use,
            best.ExtraShort>0?"这战有缺口，若不补会漏怪，优先保住这战":"优先补上当前紧缺的职责",first,For:now.Role,Budget:best);
        if(best.ExtraShort>0){
            var bridge=ranked.Where(x=>x!=first&&Candidate(x)&&Known(x)&&!x.Risk&&Price(x)<best.Price&&Tab(x).ExtraShort==0&&
                !Falls(x)&&SamePosts(x)&&Stable(x.After!,main)>=Stable(first.After!,main)).OrderBy(Price).FirstOrDefault();
            var loss=bridge==null?Array.Empty<Role>():field.Needs.Where(n=>Stable(bridge.After!,n)<Stable(first.After!,n)||
                bridge.After!.Strength[n.Role]<first.After!.Strength[n.Role]).Select(n=>n.Role).ToArray();
            return new Reading(Intent.Hold,"先给后续目标留希望，除非当前缺口会影响生存",first,For:main.Role,Budget:best)
                {Partial=bridge,Foregone=loss};
        }
        if(aim.Goal!=0)return new(Intent.Use,"能补当前分工，也留得出后续预算",first,For:main.Role,Budget:best);
        return new(Intent.Trade,"先想下一张券还要多少，别只看这次付得起",first,For:main.Role,Budget:best);
    }
}
