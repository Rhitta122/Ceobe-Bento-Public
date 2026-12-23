// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using static Tide.LunchCoach;
using Band=Bento.Strategy.RelicLadder.Band;
using Line=Bento.Strategy.RelicLadder.Line;
using Offer=Bento.Strategy.TeamRelics.Offer;
namespace Tide;

internal static partial class LunchChecks
{
    static void CheckLadder(Action<bool,string> ok)
    {
        var catalog=RelicBridge.Here;
        var models=RelicBridge.People;
        var actors=models.Select(g=>g.Actor).ToArray();
        var plate=catalog.Single(b=>b.Name=="铁卫-整固");
        var cup=catalog.Single(b=>b.Name=="金酒之杯");
        var hope=catalog.Single(b=>b.Name=="蓝色丝巾");
        var crew=new[]{new NameTag("黍",true,false,1,Role.Block),new NameTag("克洛丝",true,false,1,Role.Air)};
        RelicShelf Case(int? coins=10,int reserve=2,bool held=false,bool absent=false,bool extra=false,
            bool trial=false,NameTag[]? people=null,bool hasSheet=false,int? life=5) {
            var book=new Locker{Main=new(){"黍"}};
            if(held)book.Stock.Add(new StoredItem{Id=cup.Id});
            if(hasSheet)book.Profiles.Add(new OperatorSheet{Name="黍",Body=new TestBody{
                Hp=2000,Def=300,EnemyAtk=2400,Incoming=Element.Physical,Slot=1}});
            var who=people??crew;
            return new(catalog,actors,book,trial?who.Select(x=>x with{Lineup=false}):
                absent?who.Select(x=>x.Name=="黍"?x with{Away=true}:x):who,
                new Situation(Theme,coins){Hearts=life,Ceiling=8},reserve,needs:Role.Block,
                unlisted:extra?new[]{"未读持有"}:null);
        }
        var normal=Case();
        Line Rate(Benefit b,int? cost=0,RelicShelf? shelf=null,int? gap=null,bool goal=false)
            =>RelicLadder.Rank(shelf??normal,new[]{new Offer(new Owned(b),cost,true,goal)},gap,models).Single();
        var before=JsonSerializer.Serialize(normal.Cache);
        var all=RelicLadder.Catalog(normal,null,models);
        string[] Keys(Line[] rows)=>rows.Select(v=>v.Pick.Entry.Candidate.Item.Id).ToArray();
        ok(all.Length==catalog.Count(x=>!x.Initial)&&Keys(all).Distinct().Count()==all.Length&&
            all.All(v=>v.Pick.Entry is {Price:0,RequiredForGoal:false}&&v.Pick.Entry.Candidate.Item.Theme==Theme),
            "免费图鉴按当期主题和物品编号枚举 "+catalog.Length+" 项，排除初始项");
        var offered=catalog.Where(x=>!x.Initial).Reverse().Select(i=>new Offer(new Owned(i))).ToArray();
        var reverse=RelicLadder.Rank(normal,offered,null,models);
        ok(Keys(all).SequenceEqual(Keys(reverse))&&all.Select(x=>(int)x.Grade).SequenceEqual(all.Select(x=>(int)x.Grade).OrderBy(x=>x)),
            "同一输入倒序不影响梯度与排序");
        ok(JsonSerializer.Serialize(normal.Cache)==before&&!normal.Held.Any()&&normal.Scene.Coins==10,"浏览全图鉴不改队伍、持有或余额");
        ok(Rate(plate).Grade==Band.T1&&Rate(plate).Pick.People.Any(x=>x.Name=="黍"&&x.Contributes),"已确认重装主力强化 T1");
        ok(Rate(plate,shelf:Case(hasSheet:true)).Grade==Band.T0,"2000 生命 300 防御承受 2400 物伤，取得后跨生存线 T0");
        ok(Rate(plate,shelf:Case(absent:true)).Grade==Band.T3,"暂离主力不作为当场收益");
        ok(Rate(plate,shelf:Case(trial:true)).Grade==Band.Check&&Rate(plate,shelf:Case(people:Array.Empty<NameTag>())).Grade==Band.Check,
            "未确认编队和空名单不假定有主力");
        ok(Rate(plate,shelf:Case(extra:true)).Grade==Band.Check,"有未对齐持有物时暂停高档建议");
        ok(Rate(plate,null).Grade==Band.Blocked&&Rate(plate,1,Case(coins:null)).Grade==Band.Blocked&&Rate(plate,0,Case(coins:null)).Grade==Band.T1,
            "标价未知、未知余额与明确免费分开处理");
        ok(Rate(plate,8,goal:true).Grade==Band.T0&&Rate(plate,9,goal:true).Grade==Band.Blocked,"手标前置不动预留");
        ok(Rate(plate,1,Case(held:true)).Grade==Band.Check,"金酒之杯付款跌档先核对净效应");
        var withCup=Case(held:true);
        ok(Rate(cup,0,withCup).Grade==Band.Blocked&&!Keys(RelicLadder.Catalog(withCup,null,models)).Contains(cup.Id),"已持有不重推");
        ok(Rate(hope).Grade==Band.T2&&Rate(hope,gap:2).Grade==Band.T1&&Rate(hope,gap:3).Grade==Band.T2,"实缺希望 2 和 3 动态调整");
        ok(Rate(hope,9,gap:2).Grade==Band.Blocked&&Rate(hope,0,Case(extra:true),2).Grade==Band.Check,
            "希望缺口不能绕过预留和未匹配持有物");
        var prior=RelicBridge.All.First(o=>o.Theme!=Theme&&o.Name==plate.Name);
        ok(Rate(prior).Grade==Band.Blocked,"跨主题同名物拒绝");
        ok(RelicLadder.Rank(normal,new[]{new Offer(new(plate),0),new Offer(new(plate),8)}).Single().Grade==Band.Blocked,
            "同一候选两种标价需重读");
        foreach(int? g in new int?[]{0,-1,1000}){
            bool blocked=false;
            try{Rate(hope,gap:g);}catch(ArgumentOutOfRangeException){blocked=true;}
            ok(blocked,"希望缺口越界 "+g);
        }
        if(catalog.FirstOrDefault(x=>x.Name=="残弩-交叉火力") is {} cross)
            ok(Theme==5?Rate(cross).Grade==Band.T2:Rate(cross).Grade==Band.Risk,
                "按主题区分交叉火力的生命代价");
        Line Plan(Benefit item,RelicOutlook trial,int cost=0,bool goal=false,RelicShelf? env=null)=>
            RelicLadder.Rank(env??normal,new[]{new Offer(new(item),cost,true,goal)},null,models,trial).Single();
        var outlook=RelicOutlook.Empty(Theme);
        bool Invalid(RelicOutlook guess){
            try{Plan(plate,guess);return false;}catch(ArgumentException){return true;}
        }
        ok(Invalid(outlook with{Theme=Theme==3?4:3})&&Invalid(outlook with{Elites=7})&&Invalid(outlook with{Elites=-1}),
            "藏品试算拒绝跨主题和越界场次");
        var blockedGoal=outlook with{Needs=new[]{new RouteNeed(plate.Name,"分支","核对","尚未到达")}};
        ok(Plan(plate,blockedGoal,0,true).Grade==Band.Check&&Plan(plate,blockedGoal,9,true).Grade==Band.Blocked,
            "结局时机冲突须核对，标价不能绕过预留");
        var fitting=blockedGoal with{Needs=new[]{new RouteNeed(plate.Name,"分支","核对","")}};
        ok(Plan(plate,fitting).GoalReview&&Plan(plate,fitting).Grade==Band.Check&&!normal.Has(plate),
            "符合当前步骤的物品仍须确认取得");
        if(Theme is 3 or 4){
            var poem=catalog.Single(i=>i.Name=="米诺斯颂诗");
            var speed=catalog.Single(i=>i.Name=="Friston.P");
            var three=outlook with{Elites=3};
            foreach(var entry in new[]{poem,speed}){
                var a=Plan(entry,three);
                var z=Plan(entry,three with{FinalFocus=true});
                ok(a.Grade==Band.T2&&a.ProjectedGrowth&&z.Grade==Band.T2&&z.Order>a.Order&&
                    a.Reason.Contains(entry==poem?(Theme==3?"+9%":"+15%"):"攻速 +15")&&a.Reason.Contains("首场无加成"),
                    "三场紧急仅限后续关键战，试算最高 T2 "+entry.Name);
                ok(Plan(entry,outlook with{Elites=0}).Grade==Band.T3&&Plan(entry,three,9).Grade==Band.Blocked&&
                    Plan(entry,three,0,false,Case(life:1)).Grade==Band.Check,"成长条件服从余额和生命风险 "+entry.Name);
            }
        }
        if(Theme==6)ok(Plan(plate,outlook with{Keep=10},1).Grade==Band.Check,
            "付款影响结局留锭时提示复核");
        if(Theme==5){
            var art=catalog.Single(i=>i.Name=="立体艺术装置");
            var save=Plan(art,outlook with{LifeNeeded=6},0,false,Case(life:3));
            ok(save.Reason.Contains("够付长盒")&&save.Grade==Band.T1,"结局交血只计实际生命");
        }
        ok(JsonSerializer.Serialize(normal.Cache)==before,"结局和成长试算都不改变持有或已过场次");
        var paid=RelicLadder.Rank(normal,Enumerable.Range(0,10).Select(i=>new Offer(new Owned(catalog[i]),i+1)).ToArray(),2,models);
        ok(paid.Where(x=>x.Pick.Entry.Price>8).All(x=>x.Grade==Band.Blocked),"多件比较分别计算余额");
        foreach(int n in new[]{1,2,3,4,5,6,7,8}){
            var p=Rate(plate,n);
            ok(p.Grade==Band.T1&&p.Order<Rate(plate,n-1).Order,"同件同队伍涨价不抬高排序 "+n);
        }
    }
}
