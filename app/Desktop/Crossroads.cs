// SPDX-License-Identifier: AGPL-3.0-only
namespace Tide;

internal static partial class LunchCoach
{
    // A same-floor meter. No assumed purchases, prospective recruits or
    // post-arrival gifts. Expenditure is quoted in units of load first.
    internal readonly record struct PageWeight(int Weight,int Capacity,int Unlock,int Clear){
        internal static PageWeight? Read(int? weight,int? cap){
            var m=new Mind(null,weight,cap); // odd capacity rounds down at the blockage threshold
            if(!m.Valid||weight==null||cap==null)return null;
            return new(weight.Value,cap.Value,SarkazTravel.WeightRelief(m),Math.Max(0,weight.Value-cap.Value));
        }
        internal string Summary(){
            string delta=Unlock>0?$"临界点不变，至少减 {Unlock} 才能通行，":Clear>0?"能走但仍混乱，":"清晰，";
            var alt=Unlock>0?Capacity+SarkazTravel.CapacityLift(new(null,Weight,Capacity)):0;
            string swap=alt>0?$"若不减负，分担后临界点至少要到 {alt} 才能走。":"";
            return $"{Weight}/{Capacity} · "+delta+(Clear>0?$"从当前共减 {Clear} 才清晰。":$"还能承受 {Capacity-Weight} 负荷。")+swap;
        }
        internal string Before(SarkazEffects env,int? ideas){
            if(Clear<=0)return "保留后续必用构想，进格前再核。";
            int cost=env.Weight;
            if(ideas is not int n||n is <0 or >999||cost<1||n*cost>Weight)
                return "核对可用构想与每缕负荷，别预支进格后才有的选项。";
            int usable=Math.Max(0,n-Math.Max(0,env.Settings.Reserve));
            int a=(Unlock+cost-1)/cost,b=(Clear+cost-1)/cost;
            string min=a>0?$"通行需 {a} 缕，":"";
            return $"若只靠进格前合法支付（每缕 {cost}），"+min+$"清晰共需 {b} 缕。"+
                (usable<a?$"扣预留可用 {usable}，先找其他减负。":usable<b?$"扣预留可用 {usable}，难以清晰。":"先核有无合适的支付机会。");
        }
    }
    internal static string MixedPage(SarkazEffects e){
        string add=e.Difficulty is <0 or >18?"难度待核，按卡面费用":
            (e.ConfusionExtra>0?$"部署费 +{e.ConfusionExtra}":"无额外部署费")+
            (e.Difficulty==18?"，攻击力和自然回技各 −20%":"");
        return "若混乱进战，"+add+"。弗莱蒙特倒下还可能再起，先解黑棺。";
    }
    internal static string PageSeats(Run r,Stage scene,SarkazEffects env){
        int n=Shell.StoryLimitFor(r,scene);
        string s=n>0?$"本场已确认部署上限 {n} 人。":
            (env.Settings.Era.StartsWith("拥挤年代")?"拥挤年代会减少部署位，":"先核年代和部署位，")+
            "按开场未下人的读数，在「排起手」确认上限。";
        var team=Ready(r,scene,true);
        string swap=team.Length switch{
            0=>"先核谁能上场。补出口前看人选、费用和再部署冷却。",
            1=>"已录编队仅一人能用。换位前先核撤退限制、再部署时间和费用，别指望有人接班。",
            _=>"别把接替者一起下完，补出口前核手里的人、费用和再部署冷却。"
        };
        string warning=FieldRelic(r,"rogue_4_relic_explore_1","“拱门”与“呼救”")?
            "拱门不保这场领袖战。":"";
        return s+"转阶段会打乱位置和朝向。"+swap+warning;
    }
    // Compare one *possible* capacity change with the last reading. This
    // never registers a bearer, advances a grade or posts a catalogue item.
    static Mind? CurrentPage(Run r){
        if(!Catalog.Sarkaz||r.Done||r.Floor is <1 or >5||r.Map is not {ok:true,template:"sarkaz"} board||board.floor!=r.Floor||
            board.MindMap?.Meter is not {Valid:true,Complete:true} m||m.Status=="清晰")return null;
        var e=new SarkazEffects(r,r.Floor);
        if(!EndingRoute.Selected(r).Contains(1)||EndingRoute.Block(r,EndingBook.All[0])!=""||
            EndingRoute.Progress(r,EndingBook.All[0])>=EndingBook.All[0].Steps.Length||
            m.Ideas*e.Weight>m.Weight||e.Difficulty is <0 or >18)return null;
        return m;
    }
    static string Changed(Mind m,int delta){
        if(delta<=0||m.Capacity+delta>999)return "";
        var n=m with{Capacity=m.Capacity+delta};
        string suffix=n.Status=="清晰"?"，不用再为本次数值额外减负。":
            n.Status=="阻滞"?$"，还须减至少 {SarkazTravel.WeightRelief(n)} 才能走。":
            $"，能走，距清晰还差 {n.Weight-n.Capacity}。";
        return $"{m.Weight}/{m.Capacity} → {n.Weight}/{n.Capacity}（{n.Status}）"+suffix;
    }
    internal static string GiftPreview(Run r){
        if(CurrentPage(r) is not {} m||m.Capacity>994)return "";
        return "按本层上次读数，仅计贺礼临界点 +5，"+Changed(m,5)+"买后重读，换层或换人时重算。";
    }
    static string CapacityQuote(Run r,Quote q,Mind m,int? budget,int reserve){
        if(!q.Quoted||!q.Fits||q.Grade!=2||!q.Own||!q.Result.Bid.Eligible||
            !q.Result.Bid.CanField||q.Result.Status is not (Bento.Strategy.Actionability.Take or Bento.Strategy.Actionability.Save)||
            q.Price is not int cost||cost<0||cost>999||
            cost>0&&(budget==null||budget-cost<reserve)||!BossGuide.Actors.TryGetValue(q.Name,out var a)||
            a.stars<4||BossGuide.Rank(r,q.Name)!=1)return "";
        var e=new SarkazEffects(r,r.Floor);
        if(!e.Settings.Bearers.Contains(q.Name))return q.Name=="锡人"?"锡人未确认分担。进阶本身不直接抬高临界点。":"";
        var all=SarkazBearers.Members(r,e);
        if(string.IsNullOrEmpty(e.Settings.ConfirmedBearers)||SarkazBearers.Stamp(e,all)!=e.Settings.ConfirmedBearers||
            all.Where(s=>s.Active).Sum(s=>s.Size)>m.Capacity)return "分担名单或负荷变过，先重新核实临界点。";
        var actor=all.SingleOrDefault(x=>x.Active&&x.Name==q.Name);
        if(actor==null||!actor.Known)return "";
        int newSize=SarkazBearers.Size(e,q.Name,a.stars,2);
        int gain=newSize-actor.Size;
        string preview=Changed(m,gain);
        if(preview=="")return "";
        string charge=cost==0?"免希望":$"花 {cost} 希望余 {budget-cost}";
        return $"{charge}。按本层上次读数，若继续分担，临界点 +{gain}，"+preview+
            "以进阶后实读为准，不另加原值。";
    }
    static void FirstPage(Junction x){
        if(x.Floor is <1 or >5||!x.Live(1)||x.Step(1)>=EndingBook.All[0].Steps.Length)return;
        var env=new SarkazEffects(x.Run,x.Floor);
        var m=PageWeight.Read(x.H.Load,x.H.Limit);
        if(x.Floor<4){
            if(m is not {Clear:>0} p)return;
            int room=p.Capacity*3/2-p.Weight;
            string margin=room<0?"":room==0?"再增 1 就阻滞。":$"再增 {room+1} 就阻滞。";
            x.Add("first-load","一线 · 当前思绪",p.Summary()+margin,
                p.Before(env,x.H.Ideas),
                "分担预览不算生效。确认后回地图重读，别把临界点加两遍。混乱前进扣 1 生命，最低保留 1。",
                room<0?ForkRisk.Caution:ForkRisk.Check,room<0?6:24);
            return;
        }
        bool opening=SceneNow(x,1);
        string decision=m?.Summary()??"负荷或临界点未核，别假设能走或能清晰进战。";
        string caution=m is {Clear:0}?"若清晰进战，二形态击倒即退场。":"混乱前进扣 1 生命，最低保留 1。"+MixedPage(env);
        if(opening){
            x.Add("first-boss","一线 · 核实入战状态","若已到本战，核对入场读数。"+(m is {Unlock:>0}?"当前读数已阻滞，先查是否为战前状态。":decision),
                "阻滞只拦下个节点，不能据此判本战状态。"+MixedPage(env),
                PageSeats(x.Run,EndingScene(x.Run,1)!,env),ForkRisk.Check,9);
            return;
        }
        x.Add("first-page","一线 · 不报名讳","按本层原读数，"+decision,
            (m?.Before(env,x.H.Ideas)??"在连打取舍补录当前负荷与临界点。")+"进格后才支付的选项不能解这一步阻滞。",
            caution+(x.Floor<5?"转层重读。":"混乱加费已进卡面就不再叠加。"),
            m is {Unlock:>0}?ForkRisk.Caution:ForkRisk.Check,m is {Unlock:>0}?6:23);
    }
}
