// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Linq;
namespace Bento.Strategy;

// Independent alternatives from one dated shelf. No state changes or predictions of new stock.
internal static class MerchantBudget
{
    internal enum Unit { Coin, Ticket }
    internal enum Outcome { Check, Pass, Enough, Conditional, PaidUp }
    // Used is the total confirmed withdrawals at this node. Series is the price sequence,
    // distinct on a confirmed return. §3/§5 require explicit confirmation.
    internal readonly record struct Shop(int Theme,int? Cash,int Reserve,
        int? Bank=null,int Saved=0,int? Used=null,int? Series=null,int? Fixed=null,bool On=false,
        int? RollsLeft=null,int? Charge=null,int? Tickets=null,int TicketReserve=0,bool Short=false,bool Locked=false,int? Hope=null,int? Want=null,
        int Echo=0,bool DoubleDraw=false,bool Shuttle=false,bool SoldOut=false,bool Extra=false,int? GardenTier=null,
        int? NextPrice=null,int? SecondPrice=null)
    {
        // Positive ingot quote for an actual, still available voucher on this page only.
        internal int? VoucherPrice {get;init;}=null;
        internal bool Valid=>Theme is >=3 and <=6 && (Fixed==null||Theme==4&&Fixed is 0 or 3 or 5)
            &&(Echo==0||Theme==3&&Echo is 1 or 2)&&(!DoubleDraw||Theme==3&&Echo!=0)
            &&(Theme==5||!(Shuttle||SoldOut||Extra))
            &&(Cash==null||Cash is >=0 and <=999)&&Reserve is >=0 and <=999;
        internal int LedgerRate=>DoubleDraw?2:1;
        internal int GoldRate=>Echo>0?2:1;
        internal int HopeRate=>Echo==2?2:1;
        internal int Max=>Theme==4&&Fixed>=3?20:12;
        internal int FeeMax=>Theme is 5 or 6||Theme==4&&Fixed==5?7:12;
        internal int NumRolls=>Theme switch{5=>3,6=>4,_=>1};
        internal Unit CostType=>Theme==5?Unit.Ticket:Unit.Coin;
        internal bool Verified=>Valid&&On&&Bank is >=0 and <=999&&Saved is >=0 and <=999&&
            Used>=0&&Used<=Max&&Sequence is >=0 && Sequence<=Used&&(Theme==6||Sequence==Used);
        internal int? Sequence=>Series??Used;
    }
    internal readonly record struct Trial(Outcome Status,string Reason,Unit Currency,int? Price,int? Before,
        int? Need=null,int? Final=null,int? Debited=null,int? Balance=null,int? Left=null,int Count=0,int Received=0,bool Extra=false)
    {
        internal bool Meets=>Status is Outcome.Enough or Outcome.Conditional;
        internal bool UsesBank=>Status==Outcome.Conditional;
    }
    internal static int? Charge(Shop sale,int count)
    {
        if(!sale.Verified||count<0||count>sale.Max-sale.Used)return null;
        int bill=0;
        for(int k=1;k<=count;k++)bill+=Math.Min(sale.Sequence!.Value+k,sale.FeeMax);
        return bill;
    }
    internal static int? FreeLimit(Shop a)
    {
        if(!a.Verified)return null;
        int can=0;
        while(Charge(a,can+1) is {} price&&price+a.Saved<=a.Bank)can++;
        return can;
    }
    internal static Trial Buy(Shop a,int? price,bool sold=false,bool held=false)
    {
        Trial Check(string why)=>new(Outcome.Check,why,Unit.Coin,price,a.Cash);
        if(!a.Valid||price is not (>=0 and <=999))return Check("核对本次实价与预留");
        if(a.Locked||a.Short)return Check(a.Locked?"本战已锁定":"画面提示不足，先重读");
        if(a.SoldOut)return Check("只核对空架的免票刷新");
        if(sold||held)return new(Outcome.Pass,held?"已经持有":"已售罄",Unit.Coin,price,a.Cash);
        if(price==0)return new(Outcome.Enough,"本次标价为零",Unit.Coin,0,a.Cash,0,a.Cash);
        if(!a.Cash.HasValue)return Check("先核实随身锭");
        int gap=Math.Max(0,price.Value+a.Reserve-a.Cash.Value);
        if(gap==0)return new(Outcome.Enough,"现钱够付",Unit.Coin,price,a.Cash,0,a.Cash-price);
        if(!a.Verified)return new(Outcome.Check,"核对取款入口、存款和已取数",Unit.Coin,price,a.Cash,gap);
        int moves=(gap+a.LedgerRate-1)/a.LedgerRate;
        int received=moves*a.LedgerRate;
        if(Charge(a,moves)is not {} cost)return new(Outcome.Pass,
            a.Theme==4&&a.Fixed==null?"超出基础额度，核对固化效果":"超过本节点可取额度",Unit.Coin,price,a.Cash,gap);
        if(cost+a.Saved>a.Bank)return new(Outcome.Pass,"可用存款不足",Unit.Coin,price,a.Cash,gap,Debited:cost);
        if(a.Cash+received>999)return Check("核对余额上限");
        return new(Outcome.Conditional,"核对后可补足",Unit.Coin,price,a.Cash,gap,a.Cash+received-price,cost,
            a.Bank-cost,a.Max-a.Used-moves,moves,received);
    }
    internal static int? GardenPriceBand(int n)=>n switch{>=0 and <12=>0,>=12 and <=18=>1,_=>null};
    internal static Trial Roll(Shop a)
    {
        int? balance=a.CostType==Unit.Ticket?a.Tickets:a.Cash;
        Trial Check(string why)=>new(Outcome.Check,why,a.CostType,a.Charge,balance);
        if(!a.Valid||a.Locked||a.Short)return Check("先返回可操作的货架");
        if(a.Extra){
            if(a.Theme!=5||!a.Shuttle||!a.SoldOut||a.Charge!=0||
                (a.RollsLeft.HasValue&&(a.RollsLeft<0||a.RollsLeft>a.NumRolls)))
                return Check("核对午商梭、整架售罄和额外免票提示");
            return new(Outcome.Enough,"额外免票，不扣普通次数",Unit.Ticket,0,balance,0,balance,Extra:true);
        }
        if(a.RollsLeft==0)return new(Outcome.PaidUp,"已没有刷新机会",a.CostType,null,balance);
        if(a.RollsLeft is not >0||a.RollsLeft>a.NumRolls)return Check("核对剩余刷新次数");
        if(a.Theme<=4){
            if(a.Charge>0||a.Charge<0)return Check("免费刷新标识冲突");
            return Buy(a,0);
        }
        if(a.Charge is not (>=0 and <=9999))return Check("先填画面所示刷新价");
        int k=a.NumRolls-a.RollsLeft.Value+1;
        if(a.CostType==Unit.Coin){
            if(a.Charge!=k*4&&a.Charge!=(k+1)*4)return Check("本次标价与剩余次数不符，核对难度或特殊规则");
            return Buy(a,a.Charge);
        }
        if(a.GardenTier is not (0 or 1))return Check("先核对界园难度和本次标价");
        if(a.Charge!=k+a.GardenTier)return Check("票价与难度、普通剩余次数不符");
        if(a.TicketReserve is <0 or >9999||balance is not (>=0 and <=9999))return Check("票券余额待核");
        int gap=a.Charge==0?0:Math.Max(0,a.Charge.Value+a.TicketReserve-balance.Value);
        return gap>0?new(Outcome.Pass,"票券不足，取锭不能补票",Unit.Ticket,a.Charge,balance,gap):
            new(Outcome.Enough,"票券可付",Unit.Ticket,a.Charge,balance,0,balance-a.Charge);
    }
    // Purchase, then a possible roll, paid from the same confirmed funds.
    // Never charge a prospective refund or a non-priced item. Re-read the shop after every actual change.
    internal static (Trial First,Trial? Then) Pair(Shop a,int? price,bool bought=false,bool held=false)
    {
        var buy=Buy(a,price,bought,held);
        if(!buy.Meets)return (buy,null);
        int n=buy.Count;
        var after=a with{Cash=buy.Final,Bank=a.Bank-(buy.Debited??0),Used=a.Used+n,Series=a.Series+n};
        return (buy,Roll(after));
    }
    internal readonly record struct Need(int Now,int Hard,int Want,int Gap,int Gain,int After)
    {
        internal int Closed=>Gap-After;
    }
    internal static Need? Balance(Shop a,int hard,int gain)
    {
        if(!a.Valid||a.Locked||a.Short||hard is <0 or >999||a.Hope is not (>=0 and <=9999)||
           a.Want is not (>=0 and <=9999)||gain is <0 or >999)return null;
        int target=Math.Max(hard,a.Want.Value);
        int gap=Math.Max(0,target-a.Hope.Value);
        int expected=gain*a.HopeRate;
        return new(a.Hope.Value,hard,target,gap,expected,Math.Max(0,gap-expected));
    }
    internal static int? Cup(int? value)=>value is >=0 and <=9999?value.Value/5*7:null;
}
