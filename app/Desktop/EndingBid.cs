// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using P=Bento.Strategy.Reconstruction;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    // The quote must already have passed the ticket, roster and budget filters.
    // Only explain a gain which disappears if the candidate is removed.
    internal static string ExplainForkBid(Junction x,Field field,Quote q,int left,int floor)
    {
        if(q.Price is not int price||!q.Quoted||!q.Spend||q.Result.Limited||q.Result.Left!=left||
            price<0||price+left!=Hope(x.Run)||q.Verb=="应急"||!q.Fits||q.Result.Loses.Length>0||
            !q.Result.Bid.Eligible||!q.Result.Bid.CanField||q.Impact?.Effect?.LostSurvival==true||
            x.AskRepairs||x.Team is {Moving.Length:>0}||!x.Current||x.H.Hope!=Hope(x.Run))return "";
        var note=new List<string>();
        if(x.Repairs is {} s&&x.Plans.Length>0&&!s.Missing){
            var after=P.Ranked(s with{Hope=left,HoldHope=floor},x.H.Bounds);
            if(after.Length>0){
                var a=x.Plans[0];var b=after[0];
                if(b.Losses>a.Losses)note.Add("这张券会令重构负面 "+a.Losses+" → "+b.Losses+"。"+x.H.Bounds.Label(b)+"。能过眼前一战就考虑留希望。");
                else if(b.C==P.Pay.Love&&a.C!=P.Pay.Love)note.Add("招后供能要占用安玛的爱，其他步骤不能再交。");
                else if(Lost(a)!=Lost(b)&&a.Losses==b.Losses)note.Add("负面数未变，代价改成"+x.H.Bounds.Label(b)+"。");
            }
        }
        if(x.Reset&&left>0)note.Add("若点墨取追忆仪，这 "+left+" 希望会清空。只比较眼前可用的券。");
        string words=string.Concat(note);
        if(left<floor||field.Unknown.Length+field.Unverified>0||field.TeamOnly||field.Plan.Limited||
           q.Proposed is not {Limited:false} p||q.Result.Slot is not >0||
           OneBattle(x.Run,q.Name)||!BattleAllowed(x.Run,q.Name)||q.Result.Changes.Any(c=>c.Id!=q.Result.Bid.Member.Id&&c.Before!=c.After))
            return words;
        var id=q.Result.Bid.Member.Id;
        if(!p.Skills.TryGetValue(id,out var skill)||skill.Slot!=q.Result.Slot||q.Result.EquivalentSlots.Length>1||
           !CounterLine.Protects(field.Plan,p))return words;
        var ready=Routable(x.Run,field.Target).Select(BG.Identity).ToHashSet();
        if(p.Skills.Keys.Any(k=>k!=id&&!ready.Contains(k))||field.Plan.Skills.Keys.Any(k=>!ready.Contains(k)))return words;
        var without=p.Skills.ToDictionary(v=>v.Key,v=>v.Value);
        without.Remove(id);
        if(field.Plan.Skills.TryGetValue(id,out var orig))without[id]=orig;
        foreach(int goal in x.Goals){
            if(EndingScene(x.Run,goal) is {} stage&&field.Target?.id!=stage.id)continue;
            if(CounterFor(x,goal) is not {Posts.Length:>0} hedge)continue;
            if(Catalog.Sui&&goal==4||Catalog.Sui&&goal==3&&x.Got("云与漆"))continue;
            var roles=hedge.Posts;
            if(field.Fit.Capacity>0&&field.Fit.Capacity<roles.Length)continue;
            var old=CounterLine.Assign(roles,field.Plan.Skills);
            var next=CounterLine.Assign(roles,p.Skills);
            var job=next.Added(old);
            if(job==Role.None||!next.Keeps(old)||next.Filled<=old.Filled||
               CounterLine.Assign(roles,without).Filled>=next.Filled)continue;
            int seat=Array.IndexOf(next.Hands,id);
            if(seat<0||roles[seat]!=job)continue;
            return "按本券试编，"+q.Name+" "+skill.Slot+" 技能能补「"+EndingBook.All[goal-1].Title+"」的"+Title(job)+
                "。到战前还要核首开、费用和出战资格。"+words;
        }
        return words;
    }
}
