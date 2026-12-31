using Bento.Strategy;
using Meal=Tide.LunchCoach;
namespace Tide;

internal static partial class LunchCoach
{
    // A target in the book may be several floors away. Stage-only deployment
    // permissions and squad limits must not become the rules for the trip.
    internal static Field OnRoad(Run r,Field planned)
    {
        var target=planned.Target;
        if(target==null)return planned;
        bool different=Catalog.Sui&&(GardenStudy.Final(target)||target.name=="末狩"||
            GardenStudy.Candle(target)!=(r.Floor>8))||
            Catalog.Sarkaz&&StoryCoach.DuelSlots(target)>0;
        return different?Diagnose(r,null,planned.TeamOnly):planned;
    }
    internal static Func<string,int>? ForMap(Run r,Board b)
    {
        if(r.Done||Black||r.Floor!=b.floor||b.rewrite||r.Map?.Signature()!=b.Signature())return null;
        return Adjust(r,OnRoad(r,Diagnose(r,Target(r))),b);
    }
    internal static string RoadNote(Run r,Field v)=>Catalog.Sui?
        r.Floor>8?"残识只按当前伺烛客评估。目标关另算。":
        "沿途排除暂离和入卷干员。目标关另算。":
        "沿途按本局编队上限。"+(v.Target?.name??"指定关卡")+"的限员只在备战时生效。";
    internal static int? FreeHope(Run r)=>Hope(r) is int total?Math.Max(0,total-Math.Clamp(Read(r).ReserveHope,0,999)):null;
    // The fixed two-hope option does not require a departure. Do not count
    // it on top of an ending choice or credit it to later purchase steps.
    internal static int RestInstead(Run r){
        if(Black||FreeHope(r) is not <3||ObservedCeiling(r)==null||!Ordinary(r))return 0;
        return 2;
    }
    internal static Func<string,int> Adjust(Run r,Field field,Board map)
    {
        // Only known nodes get small bonuses. The theme's own planner decides legality,
        // entry costs, reserved resources and ending priorities first.
        bool noCrew=field.Active.Length==0;
        bool exposed=field.Risk>=2||field.Plan.Missing.Any(n=>n is Role.Heal or Role.Block);
        int? useful=Purse(r).Spendable;
        int? hope=FreeHope(r);
        int rest=RestInstead(r);
        bool reduced=Catalog.Sui&&Carry(r,"追忆仪")||Catalog.Sarkaz&&Carry(r,"片瓣");
        bool shortage=field.Plan.Missing.Length>0;
        int strength=Catalog.Sarkaz?1:3;
        int crew=field.Plan.Skills.Count;
        bool guests=Catalog.Sui && map.floor<=8 && GardenPlan.Active(r,true).Length<3;
        bool wants=Seeking(r,field)&&!map.rewrite&&r.Floor==map.floor&&r.Map?.Signature()==map.Signature();
        // The first confirmed gap can be a whole six-star cost, not just "below 3".
        // Never buy a detour with a hidden node, pending item or hopeful class roll.
        if(wants&&!exposed&&rest==0&&r.Difficulty>=0&&field.Prep is {Certain:true,Gap:Role.None or Role.Reach or Role.Burst or Role.Arts}&&
           CatPrice(r,field) is int fee&&CompareBranch(r,fee,0) is {Threshold:true,Limit:not null})rest=2;
        var protectedNodes=wants?EndingRoute.Pending(r,map.floor).Select(z=>z.Now).ToArray():null;
        int opportunity(string node){
            if(!wants||protectedNodes!.Any(x=>x.Accept(node)))return 0;
            return node switch{
                "诡意行商" when !r.MerchantGone&&useful>=6&&hope>=3=>2,
                "先行一步" when !reduced&&rest>0=>1,
                _=>0
            };
        }
        return node=>opportunity(node)+strength*(node switch {
            "诡意行商" when useful is < 3=>-4,
            "诡意行商" when useful is >= 10 && shortage=>3,
            "指点迷津" when guests=>4,
            "先行一步" when rest>0=>rest,
            "先行一步" when !noCrew && (exposed||crew<=4)=>-4,
            "安全的角落" when !noCrew&&exposed=>6,
            "紧急作战" when !noCrew&&exposed=>-6,
            "作战" when !noCrew&&exposed=>-2,
            "作战" when !noCrew&&!exposed&&hope is <3&&!reduced=>3,
            "紧急作战" when !noCrew&&field.Risk==0&&hope is <3&&!reduced=>3,
            _=>0
        });
    }
    internal static string Preference(Run r,Field f)
    {
        if(f.Active.Length==0)return "可用名单待核，暂不按战力提高战斗收益。";
        if(f.Risk>=2||f.Plan.Missing.Any(n=>n is Role.Heal or Role.Block))
            return "接线、治疗或生命余量偏紧。同等目标先看安全的角落，少打紧急、慎派人。";
        if(FreeHope(r) is <3){
            if(Catalog.Sui&&Carry(r,"追忆仪")||Catalog.Sarkaz&&Carry(r,"片瓣"))
                return "可用希望偏少，战后经验和锭减半。先行一步可核对不派遣的希望选项，别覆盖结局选择。";
            return "可用希望偏少。阵容能接敌时，可考虑沿途普通作战补经验。";
        }
        if(Purse(r).Spendable is >=10 && f.Plan.Missing.Length>0)return "可支配锭较多，留意能补齐职责的商店。";
        return "先保结局和移动资源，比较可见收益，不提前计入未揭晓奖励。";
    }
}

public sealed partial class Shell
{
    UIElement LunchEmpty(bool game,Meal.Field field)
    {
        string why=game&&!previewHud?"未读到当前层地图。回到地图画面再读取，旧图不会当作现场。":
            "读取地图后，这里会列出下一步和资源变化。也可以先选目标关，按这局的名单看抓位。";
        var left=V(LunchHeading("ROUTE    /    地图待核","先定位当前一层",why),
            LunchButton("返回探索地图",()=>LunchReturn(game),true),Gap(13),LunchLine("当前方向",EndingRoute.Chain(run)));
        if(Meal.WishHeld(run)&&storyTrial==null)left.Children.Add(WishPreview());
        if(!game&&Meal.Black)left.Children.Add(WrapText("手动记录时，在地图页选择楼层和构型，标注当前位置与看清的节点。",13,Skin.Dim));
        var right=V(LunchHeading("ROSTER    /    本局队伍",Meal.GapSummary(field),Meal.Preference(run,field)),
            LunchButton("核对名单",()=>LunchTurn(game,3)),LunchButton("比较招募",()=>LunchTurn(game,1)),
            LunchButton("选择目标关",()=>LunchTurn(game,4)));
        right.Children.Insert(1,LunchHorizon(field,game));
        return LunchBlock(Scroll(left),Scroll(right));
    }

    UIElement LunchRoutes(bool game,Meal.Field planned,Meal.Field v,Board? map)
    {
        if(map==null||map.rewrite||run.Done||storyTrial!=null)return LunchEmpty(game,v);
        var adjust=Meal.Adjust(run,v,map);
        var lines=new List<AtlasLine>();
        string empty="检查当前位置、连线和本局余额。";
        bool lowValue=false;
        var note=V(LunchHeading("SQUAD    /    沿途队伍",Meal.GapSummary(v),Meal.Preference(run,v)));
        if(v.Prep!=null)note.Children.Add(CounterPanel(v,game,true));
        if(!ReferenceEquals(v,planned))
            note.Children.Add(LunchLine("沿途 "+v.Plan.Skills.Count+" 人",Meal.RoadNote(run,planned),true));
        note.Children.Add(LunchLine("结局",EndingRoute.Chain(run),true));
        if(Meal.Purse(run) is {Reserve:>0} wallet)note.Children.Add(LunchLine("预留",wallet.Status,true));
        if(Catalog.Sui&&map.Garden!=null)
        {
            bool inner=map.floor>8;
            var advice=GardenPlan.Compare(run,map,adjust);
            var choices=advice.Choices;
            foreach(var x in choices.Take(4)){
                var pt=map.nodes[x.First];
                string title=GardenData.At(map,x.First);
                string fee=inner?"只看已点亮通路 · 当前烛火 "+Meal.Count(GardenData.Candle(run,map)):
                    x.Cost==0?"向前，不扣纵移票券":"纵移 −"+x.Cost+" 票券 · 余 "+Meal.Count(GardenData.Ticket(run)-x.Cost);
                if(x.Next>=0)fee+="   /   再看 "+x.Ahead(map);
                string meter=inner?"烛火 "+Meal.Count(GardenData.Candle(run,map))+"    /    伺烛客 "+GardenPlan.Active(run,true).Length:
                    "票券 "+Meal.Count(GardenData.Ticket(run))+" → "+Meal.Count(GardenData.Ticket(run)-x.Cost);
                lines.Add(new(x.First,inner?"已点亮通路":"本层可见通路",fee,x.Why,meter,title,
                    inner?"朱线已亮    ·    灰线仅示连接    ·    点格核对，试算烛火请回地图":"箭头向前    ·    纵移只计已核 ×3 的标价    ·    点格核对",
                    new[]{x.First,x.Next,x.Third}.Where(i=>i>=0).ToArray(),
                    (k,pick)=>GardenChart(map,game,false,k,advice:x,inspect:pick)){
                    Agenda=Meal.GardenRoad(run,map,x),
                    First=title,Key=inner?"探路":"下一步",
                    Comparison=inner?"邻接 "+GardenLight.Neighboring(map,x.First).Length+" 个未明格":x.Cost>0?"纵移 −"+x.Cost+" 票券":"向前 · 不扣票",
                    Reading=inner?"相邻未明格  "+string.Join("  ",GardenLight.Neighboring(map,x.First).Select(j=>GardenData.Pos(map.nodes[j])).DefaultIfEmpty("无"))+"    ·    未计入收益":
                        (x.Next<0?"到格后，按新亮起的路线继续。":"再看 "+x.Ahead(map))
                });
            }
            if(choices.Count==0){empty=advice.Notice;lowValue=advice.Caution;}
            else if(advice.Caution)note.Children.Add(WrapText(advice.Notice,13,Amber,M(0,5)));
            note.Children.Add(LunchLine("区域",inner?"岁兽残识只走亮路，核对烛火和伺烛客。":
                "外层只看有 ×3 标记的纵移。实际走过后再核下一列。"));
            note.Children.Add(LunchLine("伺烛客",GardenPlan.Active(run,true).Length+" 人可用"));
            if(!inner&&choices.Any(c=>map.nodes[c.First].type=="先行一步"))note.Children.Add(DispatchPreview(planned,true));
        }
        else if(Catalog.Sarkaz&&map.MindMap!=null)
        {
            var options=SarkazRoute.Find(run,map,adjust:adjust);
            var env=new SarkazEffects(run,map.floor);
            foreach(var plan in options.Paths.Take(3)){
                var later=plan.Steps.Skip(1).Select(z=>z.Caption(map)).ToArray();
                string detail=later.Length>0?"再看   "+string.Join("  →  ",later):plan.First.Reason;
                if(detail==plan.First.Caption(map))detail="";
                detail=options.WithLimit(detail);
                string meter=plan.Steps.Length+" 步    /    "+(plan.Outlay==0?"无需构想":"至少 "+plan.Required(options.Reserve)+" 缕构想");
                lines.Add(new(plan.First.Index,plan.PendingFrom(map)>=0?"费用待核":"构想支出",plan.Account(options.Reserve)+"  "+plan.Verification(map,options.Reserve),
                    detail,meter,plan.First.Caption(map),"纵移看价签    ·    刷新与事件分开扣费    ·    点格核对图标",
                    plan.Steps.Select(s=>s.Index).ToArray(),
                    (k,pick)=>new StoryChart(map,plan,env,k,onPick:(i,_,_)=>pick(i)).Scroller()){
                    Agenda=Meal.StoryRoad(run,map,plan.Steps,plan.PendingFrom(map)),
                    First=plan.First.Caption(map).Split(' ',2).Last().Replace("刷成","  →  "),
                    Key="首步结算",Reading=plan.First.Payment.Detail,
                    Comparison=(plan.Toll>0?"纵移 −"+plan.Toll+"   ":"")+(plan.Refresh>0?"刷新 −"+plan.Refresh+"   ":"")+
                        (plan.Events>0?"事件 −"+plan.Events+"   ":"")+(plan.Outlay==0?"无需构想":"最低 "+plan.Required(options.Reserve)+" 缕")
                });
            }
            if(lines.Count==0)empty=options.WithLimit(options.Summary(map));
            if(Meal.WishHeld(run))note.Children.Add(WishPreview());
            note.Children.Add(LunchLine("负荷","纵移与刷新分开结算，已预留 "+options.Reserve+" 缕构想。"));
            if(options.Paths.Take(3).Any(p=>p.Steps.Any(m=>m.Node==6&&m.Roll==null)))note.Children.Add(DispatchPreview(planned,true));
            foreach(var s in options.OtherWarnings(lines.Count==0?options.Summary(map):""))
                note.Children.Add(WrapText(s,13,Skin.Second,M(0,3)));
        }
        else if(Catalog.Sami&&map.template=="sami")
        {
            int start=map.nodes.Count(n=>n.current)==1?map.nodes.FindIndex(n=>n.current):
                SamiRoute.CanCompare(map)?SamiRoute.Entrances:-1;
            var (n,verified)=SignalFor(map);
            int? budget=SignalMeter.Budget(run,map,n,verified);
            int option=routeRun==run.Id?routeOption:0;
            var routes=SamiRoute.Solve(map,run,MemoryFor(map),start,option,budget,learnMaps,null,adjust);
            var readings=routes.Readings(option);
            foreach(var reading in readings){
                var path=reading.Route;
                string status=path.Uncertain>0?"含 "+path.Uncertain+" 处待核，不作为已揭晓节点。":"按当前可见连线试算";
                if(reading.Scope!="")status=reading.Scope+(path.Uncertain>0?status:"");
                string meter=budget==null?"只走免费通路":"抗干扰 "+budget+" → "+path.Balance(budget.Value)+(path.Uncertain>0?"    /    待核 "+path.Uncertain:"");
                lines.Add(new(path.First,reading.Label+" · "+routes.Goal.Label,path.Bill(budget),status,meter,reading.Label+"  ·  "+path.Plan,
                    "金线为试算路线    ·    纵移与进树篱单独计费    ·    点格看线索",
                    path.Steps.Select(step=>step.To).ToArray(),(k,pick)=>{
                        var view=IceVisual(map);
                        view.Mark(k);view.ShowRoute(path.Ids);
                        view.SelectSpot=n=>pick(map.nodes.IndexOf(n));return view;
                    }){
                    Agenda=Meal.IceRoad(run,map,path.Steps,budget),
                    Explanation=reading.Explanation,
                    First=(path.Steps[0].Vertical?"纵移  ·  ":"前往  ·  ")+path.Steps[0].Name+(path.Steps[0].EnterTree?"（进迷境）":""),
                    Key="行程",Reading=path.Steps.Length+" 个落点    /    纵移 "+path.Vertical+" 次    /    进树篱 "+path.Entries+" 次",
                    Comparison=path.Steps.Length+" 步   ·   "+(path.Uncertain>0?path.Uncertain+" 处待核":"连线已知")+"   ·   "+path.CompareBill(budget)
                });
            }
            if(lines.Count==0)empty=routes.Note;
            note.Children.Add(LunchLine("抗干扰",Meal.Count(budget)+" 点。纵移和进树篱分别计费。"));
            if(readings.Any(p=>p.Route.Steps.Any(step=>map.nodes[step.To].type==KeyNodes.Scout)))
                note.Children.Add(DispatchPreview(planned,true));
            if(routes.Goal.Note!="")note.Children.Add(WrapText(routes.Goal.Note,13,Skin.Second,M(0,5)));
        }
        else return LunchEmpty(game,v);
        note.Children.Add(Rule());note.Children.Add(LunchButton("回地图看连线",()=>LunchReturn(game),true));
        note.Children.Add(LunchButton("比较本局招募",()=>LunchTurn(game,1)));
        note.Children.Add(WrapText("使用当前记录。地图页单独试算的改线、刷新和未确认收入不带入。",12,Skin.Dim,M(0,6)));
        return AtlasDesk(game,map,lines,note,empty,v,lowValue);
    }
}
