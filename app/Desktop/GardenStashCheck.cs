using BG=Tide.BossGuide;
using GS=Tide.GardenStudy;
using Vault=Tide.GardenStash;
namespace Tide;
public sealed partial class Shell
{
    static void StashChecks(Action<bool,string> check){
        var deck=Vault.Deck;
        check(deck.Min==1&&deck.Max==15&&deck.Cards.Length==43&&deck.Cards.Select(x=>x.Id).Distinct().Count()==43,
            "留存 · 国服 43 张券分开，最小和最大槽数仅作输入边界");
        check(deck.Cards.Count(x=>x.Direct)==6&&deck.Cards.Count(x=>x.Random)==3&&deck.Cards.All(x=>x.Jobs.Length>0&&x.Stars.Length>0),
              "留存 · 全券直升、随机结果和星级范围");
        var empty=new Run{Difficulty=18};
        check(!JsonSerializer.Serialize(empty).Contains("\"Stash\"")&&Vault.Current(empty).Length==0&&Vault.Slots(empty)==null,
              "留存 · 旧档和其他主题不添字段");
        check(!Vault.Capacity(empty,0)&&!Vault.Capacity(empty,16)&&!Vault.Store(empty,"only_candle")&&!Vault.Store(empty,"upgrade_ticket_all"),
              "留存 · 非留存券和错误上限");
        foreach(var card in deck.Cards){
            var r=new Run{Difficulty=18};
            check(Vault.Capacity(r,1)&&Vault.Store(r,card.Id)&&!Vault.Store(r,card.Id)&&Vault.Current(r).Single().Kind==card.Id&&
                  card.Range.Length>1&&Vault.Present(r,Vault.Current(r).Single())&&r.Roster.Count==0&&GardenData.Hope(r)==null,
                  "留存 · 仅保存已取得的 "+card.Name);
        }
        var a=new Run{Difficulty=18,CoachTicket="先锋",Garden=new(){OverHope=6}};
        check(Vault.Capacity(a,2)&&Vault.Store(a,"caster")&&Vault.Store(a,"caster")&&!Vault.Capacity(a,1)&&!Vault.Store(a,"support"),
              "同名术师券不合并，满额不顶替");
        var first=Vault.Current(a)[0];var second=Vault.Current(a)[1];
        var copy=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(a))!;
        check(first.Key!=second.Key&&Vault.Present(copy,first)&&Vault.Present(copy,second)&&Vault.Slots(copy)==2,"留存身份与上限可存盘回读");
        copy.Difficulty=12;check(Vault.Slots(copy)==null&&Vault.Current(copy).Length==2,"难度变化不套用旧上限，不移除已记的券");
        var gate=Catalog.Stages.First(x=>x.id=="ro5_sv_5_b");
        GS.Offer Read(Run r,string text,GardenSlip? item,bool rite=true)=>GS.Compare(r,gate,BG.ReadOffers(text,out _).Single(),rite,source:item);
        check(!Read(a,"圣聆初雪=6",first,false).Ready&&!Read(a,"电弧=2",second).Ready&&!Read(a,"进阶券 圣聆初雪",first).Ready,
              "实际出示的券覆盖原职业框，拦错职、普通与进阶混用");
        var one=Read(a,"圣聆初雪=6",second);
        check(one.Ready&&one.Counts&&GS.After(one)==1&&Vault.Current(a).Length==2,
              "圣聆初雪特别招募 6 希望，比较和预排不消耗");
        a.Garden!.OverHope=5;
        check(!GS.Accept(a,one,gate)&&Vault.Present(a,second)&&a.Roster.Count==0,"录入希望变化，旧方案不扣券");
        a.Garden.OverHope=6;
        check(GS.Accept(a,one,gate)&&a.Garden.Guests.Contains("圣聆初雪")&&BG.Rank(a,"圣聆初雪")==1&&
              Vault.Current(a).SequenceEqual(new[]{first})&&!GS.Accept(a,one,gate)&&GardenData.Hope(a)==null,
              "只消费指定实例，重复确认不连扣，秉烛后等待新余额");
        var r0=new Run{Difficulty=18,Garden=new(){OverHope=14}};
        Vault.Store(r0,"support");
        var electric=Read(r0,"电弧=2",Vault.Current(r0).Single());
        check(electric.Ready&&GS.Accept(r0,electric,gate)&&r0.Garden!.Guests.SequenceEqual(new[]{"电弧"})&&Vault.Current(r0).Length==0,
             "实拍电弧 2 希望，入队并燃烛，原券来源不作实选证据");
        a.Garden.OverHope=9;
        BG.SetRank(a,"圣聆初雪",2);a.Garden.Guests.Clear();
        check(Vault.Candles(a,Vault.Find("caster")!).SequenceEqual(new[]{"圣聆初雪"})&&Vault.Brief(a).Contains("圣聆初雪"),"指点迷津核对可仅秉烛人选");
        a.Garden.Away.Add("圣聆初雪");
        check(!Read(a,"圣聆初雪=0",first).Ready&&!Vault.Brief(a).Contains("圣聆初雪"),"暂离者不计仅秉烛");
        a.Garden.Away.Clear();
        var light=Read(a,"圣聆初雪=0",first);
        check(!Read(a,"圣聆初雪=1",first).Ready&&light.Verb=="仅秉烛"&&GS.Accept(a,light,gate)&&
             BG.Rank(a,"圣聆初雪")==2&&GardenData.Hope(a)==9&&a.Roster.Count==1,"仅秉烛不重复升阶、加人或扣希望");
        var special=new Run{Difficulty=18,CoachTicket="辅助",Garden=new(){OverHope=7}};
        GardenSlip Add(string kind){if(!Vault.Store(special,kind))throw new InvalidDataException(kind);return Vault.Current(special).Last();}
        var low=Add("5star");
        check(!Read(special,"棘刺=6",low).Ready&&Read(special,"玫兰莎=0",low).Ready,"人事调度函最高五星");
        var joint=Add("double_1_vip");
        check(!Read(special,"伊内丝=6",joint).Ready&&GS.After(Read(special,"+伊内丝=6",joint))==2&&
            Read(special,"+棘刺=6",joint).Ready&&!Read(special,"+能天使=6",joint).Ready,"精英突击券直升与双职限制");
        var random=Add("temp_6_up");
        var draw=Read(special,"*望",random);
        check(!Read(special,"*玫兰莎",random).Ready&&!Read(special,"望=0",random).Ready&&draw.Ready&&draw.Ticket.Direct&&
            draw.Ticket.Price==0&&GS.Accept(special,draw,gate)&&BG.Rank(special,"望")==2,"随机直升临时券只收对应星级实得结果");
        check(!Read(special,"*望",random).Ready&&Vault.Current(special).Length==2,"已用券不重复登记");
        var maybe=Add("temp_6");var random0=Read(special,"*能天使",maybe);
        check(random0.Ready&&!random0.Ticket.Direct&&GS.After(random0)==1,"高级资深券不擅自判为直升");
        var later=Add("medic");
        var fake=Read(special,"纯烬艾雅法拉=6",later);
        check(fake.Ready&&Vault.Remove(special,later)&&!GS.Accept(special,fake,gate)&&!BG.Members(special).Contains("纯烬艾雅法拉"),"移出后阻止陈旧招募");
        var shrine=new Run{Difficulty=18,Garden=new(){Candles=6,OverHope=3}};
        var shrineBoard=GardenExample(1);
        check(!Vault.CanOfferAtGate(shrine,3)&&!GardenPlan.Explain(shrine,shrineBoard,0).Why.Contains("特殊招募"),"无留存时入口不预支燃烛");
        Vault.Store(shrine,"temp_6");Vault.Store(shrine,"all_discount");Vault.Store(shrine,"tank");
        check(Vault.Brief(shrine).Contains("第 3 张")&&Vault.Brief(shrine).Contains("阻挡"),"伺烛客缺口先找窄职业券，不假定随机临招人选");
        check(!Vault.CanOfferAtGate(shrine,1)&&!Vault.CanOfferAtGate(shrine,0)&&!Vault.CanOfferAtGate(shrine,9)&&Vault.CanOfferAtGate(shrine,3),
            "第一层和残识内不提示出示，其他入口按实际留存核对");
        shrineBoard.floor=1;
        var noBurn=GardenPlan.Explain(shrine,shrineBoard,0);
        check(noBurn.Why.Contains("首层")&&!noBurn.Why.Contains("少得")&&noBurn.Value==24,"第一层固定入口禁止用券燃烛");
        shrineBoard.floor=3;
        var burn=GardenPlan.Explain(shrine,shrineBoard,0);
        check(burn.Why.Contains("限一次")&&burn.Why.Contains("少得 1")&&burn.Value==noBurn.Value&&shrine.Garden!.Candles==6&&
            Vault.Current(shrine).Length==3&&GardenData.Hope(shrine)==3,"提示的是本次基础烛火变化，不暗扣库存，不预估新战力");
        shrine.Roster.Add("蛇屠箱");BG.SetRank(shrine,"蛇屠箱",2);shrine.Garden!.Guests.Add("蛇屠箱");
        check(!Vault.Brief(shrine).Contains("蛇屠箱")&&Vault.Brief(shrine).Contains("第 2 张")&&
            GardenPlan.Explain(shrine,shrineBoard,0).Why.Contains("伺烛客 1 人"),"已燃烛者不重复推荐，按现有伺烛客更新缺口");
        shrine.Garden.InScroll.Add("蛇屠箱");check(Vault.Brief(shrine).Contains("第 3 张"),"入卷后不计入队伍缺口");
        shrine.Done=true;check(!Vault.CanOfferAtGate(shrine,3),"已结算不在入口继续出示");
        special.Done=true;check(!Vault.Capacity(special,10)&&!Vault.Store(special,"medic")&&!Vault.Remove(special,low)&&!GS.Accept(special,random0,gate),"结算后不更动留存券");
    }
}
