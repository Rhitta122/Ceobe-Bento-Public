// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using HB=Bento.Strategy.HopeBudget;
namespace Tide;

internal static partial class LunchCoach
{
    internal enum Window { Regular, Considering, FirstBuyInk, Used }
    internal static Window ResetAt(Run r)
    {
        if(!Catalog.Sui||r.Done)return Window.Regular;
        bool Marked(string key)=>r.Bag.Any(a=>a.type=="收藏品"&&RelicLabel(a.name)==key);
        if(EndingRoute.Progress(r,EndingBook.All[4])>0||Marked("追忆仪")||Marked("小磨唧")||Marked("小磨叽"))return Window.Used;
        var goals=EndingRoute.Selected(r);
        if(!goals.Contains(5))return Window.Regular;
        return goals.Contains(2)&&EndingRoute.Progress(r,EndingBook.All[1])==0?Window.FirstBuyInk:Window.Considering;
    }
    internal static string ResetAdvice(Window w,bool now)=>w switch{
        Window.FirstBuyInk=>"二、五连打先核对隐蝶墨和锭价，别提前清空。保留后手。",
        Window.Considering when now=>"只模拟下一步点墨。取得时希望和锭清空，先核对生命上限代价和选项。点完重读余额。",
        Window.Considering=>"五结局尚未点墨，继续存。仅在确认下步就拿追忆仪时试算清空。",
        Window.Used=>"已记点墨或后续进度，按当前余额规划，不重复扣希望和锭。",
        _=>""
    };

    // The live quote is a single offer. Never transfer its temporary state or a roll to a stored ticket.
    // Returning the quoted difference here does not mutate the journal or consume a slot.
    internal static (int? Saving,string Message) CompareStored(int? now,int? shown,int? current,int reserve,HB.Aim plan)
    {
        if(HB.Account(current,reserve,now,plan) is not {} a||HB.Account(current,reserve,shown,plan) is not {} b)
            return (null,"重看券面与实际报价，临招、直升和人选可能改变。");
        string difference=a.Price>b.Price?"少花 "+(a.Price-b.Price):a.Price==b.Price?"相同":"多花 "+(b.Price-a.Price);
        string status=b.Left<0?"还差 "+(-b.Left):!b.Allowed?"会动用手动预留":b.Short>0?
            "付后余 "+b.Left+"，后手差 "+b.Short:"付后余 "+b.Left;
        return (a.Price-b.Price,"同人同动作报价"+a.Price+" → "+b.Price+"，"+difference+"。按现有希望，"+status+"。另核秉烛资格。");
    }
    internal static string KeepTicket(Run r,Voucher type,HB.Reading note,HB.Aim plan)
    {
        if(r.Done||ChainLocked(r)||VerifyFirst(r))return "";
        if(Black&&type==Voucher.Initial)return "初始券不能存，别为消耗希望占用后手。";
        if(Black&&type==Voucher.Retrieved)return "已取出不能再存，按重开的实价比较。";
        if(Catalog.Sui&&type==Voucher.Candle)return "出示后按秉烛实价核对，不能再从报价里扣一次折扣。";
        if(plan.Final||type!=Voucher.Normal||note.What==HB.Intent.Use)return "";
        if(Black){
            int stored=Read(r).Saved;
            return (stored>=3?"已记 "+stored+" 张，先确认仍可留存。":"若不急用且能留券，")+
                "险路尽头可取，走险路小径本层不能取。若追猎在前，别把存券算进这场战力。未到手的希望先不算。";
        }
        if(!Catalog.Sui)return "";
        int n=GardenStash.Current(r).Length;
        int? slots=GardenStash.Slots(r);
        if(slots.HasValue&&n>=slots)return "已记 "+n+"/"+slots+" 张，留存已满，不能替换。存希望仍可放弃本券。";
        string prefix=slots.HasValue?"已记 "+n+"/"+slots+" 张。":"留存上限待核。";
        return prefix+"非初始券有空位可存。指点迷津减 2，其他地点看实价。重开人选可能变。";
    }
    internal static string Funding(Quote q,int? hope,int hard,HB.Aim aim)
    {
        if(!q.Quoted||!q.Fits||!q.Result.Bid.Eligible||!q.Result.Bid.CanField||
            q.Result.Status is Actionability.Verify or Actionability.CannotPay or Actionability.Invalid or Actionability.OffTeam||
            HB.Account(hope,hard,q.Price,GoalAfter(q,aim)) is not {} b||b.Left!=q.Result.Left||!b.Allowed||aim.Goal==0)return "";
        if(aim.Here!=null&&GoalAfter(q,aim).Goal<aim.Goal)return b.Short>0?"目标报价，仍差 "+b.Short:
            b.Floor==0?"已按本人实价试算":"按本人实价后可留 "+b.Floor;
        return b.Short==0?"留得出 "+b.Floor: b.ExtraShort>0?"后手差 "+b.Short+"（新增 "+b.ExtraShort+"）":"后手仍差 "+b.Short;
    }
}
