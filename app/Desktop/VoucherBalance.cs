// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
namespace Tide;

internal static partial class LunchCoach
{
    // A highlighted recruit can show the *remaining* balance. This is strictly
    // an inverse check, with a real quote and without changing any stored balance.
    internal static Quote[] CheckableQuotes(Slate slate,Voucher type)=>
        type==Voucher.Emergency||slate.Skipped.Length!=0?Array.Empty<Quote>():
        slate.Options.Where(q=>q.Quoted&&q.Price is >0 and <=999&&q.Fits&&q.Result.Bid.Eligible&&
           q.Result.Status is not (Actionability.Invalid or Actionability.OffTeam)&&
           !q.Ticket.Temporary&&!q.Ticket.AdvanceOnly).ToArray();

    internal static string HighlightBalance(Run r,Quote q)
    {
        if(r.Done||VerifyFirst(r)||ChainLocked(r)||!q.Quoted||q.Price is not (>0 and <=999)||
           q.Verb=="应急"||!q.Result.Bid.Eligible||!q.Fits||q.Result.Status is Actionability.OffTeam or Actionability.Invalid||
           q.Ticket.Temporary||q.Ticket.AdvanceOnly||Hope(r) is not int amount||amount is <0 or >999)return "";
        int price=q.Price.Value;
        var raw=(r.Balance("希望")??"").Replace('／','/').Split('/');
        bool capped=raw.Length==2&&int.TryParse(raw[0],out int seen)&&seen==amount;
        if(price+amount>999||capped&&(!int.TryParse(raw[1],out int top)||top<price+amount))
            return "倒推会超过上限，请取消选中再核对实价和希望。";
        int hard=Math.Clamp(Read(r).ReserveHope,0,999);
        string tail=amount<hard?"。付后会动用手动预留 "+hard:"";
        return "若 "+amount+" 已是预扣后余额，点选前应为 "+(price+amount)+"。花 "+price+" 后仍余 "+amount+"，不用再扣"+tail+"。";
    }
}

public sealed partial class Shell
{
    Action<int>? checkHighlight;
    UIElement? VoucherBalance(Meal.Slate slate,Action<bool> toggle,bool opened,bool game)
    {
        if(lunchKind==Meal.Voucher.Emergency||Meal.Hope(run) is not (>=0 and <=999))return null;
        var offers=Meal.CheckableQuotes(slate,lunchKind);
        if(offers.Length==0)return null;
        var switcher=LunchButton(opened?"返回比较":"核对预扣",()=>toggle(!opened),opened,"本券 · 核对预扣");
        switcher.ToolTip="只在已选中人选、画面希望数提前变少时使用。先填这张券的实价。";
        if(!opened)return Pair(WrapText("请按点选前的希望比较",12,Skin.Dim),switcher);
        var list=V(Pair(T("点选后余额核对",15,Skin.Accent,true),switcher));
        list.Children.Add(WrapText("若填的是高亮选中后的希望，选刚才点的人。未确认前不要视作招募成功。",13,Skin.Light,M(0,4)));
        var menu=V();list.Children.Add(menu);
        void Show(int i){
            if(i<0||i>=offers.Length)return;
            var x=offers[i];
            var choose=Pick(x.Name+" · "+x.Price+" 希望",offers.Select(a=>a.Verb+"  "+a.Name+"  "+a.Price),Show,223);
            menu.Children.Clear();
            menu.Children.Add(Named(choose,"本券 · 已选姓名"));
            var result=WrapText(Meal.HighlightBalance(run,x),14,Skin.Second,M(0,8));
            result.Uid="本券 · 预扣结果";menu.Children.Add(result);
        }
        if(testing&&example)checkHighlight=Show;
        Show(0);
        list.Children.Add(WrapText("仅核算，未改记录。请取消选中，在本局设置核对点选前余额，再返回比较。",13,Skin.Dim,M(0,4)));
        list.Children.Add(LunchButton("前往本局设置",()=>LunchTurn(game,3),false,"本券 · 前往核对"));
        return Boxed(list,Skin.Tile,0,12,M(0,0,0,8));
    }
}
