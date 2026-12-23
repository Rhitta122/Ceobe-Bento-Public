// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
namespace Tide;

internal static partial class LunchCoach
{
    // Compare each candidate with the same unmodified team and purse. This
    // text cannot raise a tier, commit a purchase, or take a future advance.
    internal static string LookAhead(RelicShelf shelf,TeamRelics.Offer offer)
    {
        var item=offer.Candidate.Item;
        if(!EntryCosts.Known(item)||shelf.Scene.Theme!=Theme||shelf.Has(item)||!offer.Confirmed)return "";
        var stock=shelf.Held.Where(x=>x.Stacks is not <=0).Select(x=>x.Item).ToArray();
        var before=new EntryCosts(stock);var after=new EntryCosts(stock.Append(item));
        var onDeck=shelf.Roster.Where(r=>!r.Away&&r.Lineup).DistinctBy(r=>BossGuide.Identity(r.Name)).ToArray();
        bool paid=offer.Price is >0;
        int? afterMoney=shelf.Scene.Coins is >=0&&offer.Price is >=0?shelf.Scene.Coins-offer.Price:null;
        var comments=new List<string>();
        if(paid&&afterMoney is int remaining&&remaining>=shelf.Reserve&&before.Has("rogue_5_relic_richg_1")&&shelf.Scene.Coins is int money){
            int loss=money/3-remaining/3;
            if(loss>0)comments.Add("买后凭证开场少 "+loss+" 费（"+money+" → "+remaining+" 锭）");
        }
        if(item.Id=="rogue_5_relic_richg_1"){
            comments.Add(afterMoney is int next&&next>=shelf.Reserve?"按现有报价，剩余锭对应开场 +"+next/3+" 费":"先核对拿到后能剩几锭，每 3 锭加 1 开场费");
        }else if(item.Id=="rogue_5_relic_richg_2"){
            int count=onDeck.Count(x=>shelf.Find(x.Name).Job=="pioneer"&&EntryCosts.Agent(x.Name)?.Job=="pioneer");
            comments.Add("开场 +5 费"+(count>0?"，已列入队伍的 "+count+" 名先锋再加 "+count*10:"，另按实际编队每名先锋再加 10"));
        }else if(after.FlatStart>before.FlatStart){
            comments.Add("开场多 "+(after.FlatStart-before.FlatStart)+" 费，牌价不变");
        }
        if(item.Id=="rogue_3_relic_hand_2")comments.Add("只算初次费用。受益先锋击杀后再核对未部署的手牌");
        if(after.Discs>before.Discs)comments.Add(after.Discs==2?
            "双盘能定位，单人累计 +5 费。两人共多花 10 费，另核对减费":"走二结局可先留单盘，五层另找源阶方。先核回费和第一处接线");
        var modifiers=item.Parts.Where(EntryCosts.Fixed).ToArray();
        if(modifiers.Length!=0||item.Id is "rogue_6_relic_fight_11" or "rogue_5_relic_legacy_98" or "rogue_6_relic_book_3" or
           "rogue_5_relic_legacy_87" or "rogue_6_relic_legacy_141" or "rogue_5_relic_final_4" or
           "rogue_4_relic_fight_10" or "rogue_3_relic_fight_9" or "rogue_3_relic_fight_8" or "rogue_6_relic_cargo_3"){
            var roster=onDeck.Length>0?onDeck:shelf.Roster.Where(x=>!x.Away).ToArray();
            var changes=new List<string>();
            foreach(var tag in roster){
                string n=tag.Name;
                if(EntryCosts.Agent(n) is not {} who||shelf.Find(n).Job!=who.Job)continue;
                if(!modifiers.Any(p=>who.Qualifies(p)==true)&&EntryCosts.Pending(item,who)=="")continue;
                // Evaluate deltas only. The actual phase and potential can vary.
                var a=before.At(n,0,true);var b=after.At(n,0,true);
                string? warning=b.Check!=""?b.Check:a.Check!=""?a.Check:null;
                string line=warning!=null?"核实价":EntryCosts.Signed(b.Delta-a.Delta)+" 费"+(b.ExtraBlock>a.ExtraBlock?"、挡数 +1":"");
                changes.Add(n+" "+line);
            }
            if(changes.Count>0){
                var sample=changes.Take(3);
                comments.Add((onDeck.Length>0?"编队首放  ":"已招待核  ")+string.Join("、",sample)+
                    (changes.Count>3?"等 "+changes.Count+" 人":"")+"，以亮牌为准");
            }else if(modifiers.Length!=0)
                comments.Add(onDeck.Length>0?"出战名单未匹配到改价对象，先核替补":"改价对象待核，先确认编队");
        }
        return comments.Count==0?"":string.Join("。",comments)+"。";
    }
}
