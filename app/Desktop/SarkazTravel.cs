namespace Tide;

// A node refresh happens on the map, then the path is paid and checked,
// then the entrant can collect a return or choose a separate event. In
// particular, no event reward can make an otherwise blocked path affordable.
public enum SarkazAction { Visit, Boundary, Pass, Boats, Truth, Store, Supplies }
public sealed record SarkazPayment(Mind Before,int Refresh,int Toll,int Event,int Refund,Mind Arrival,Mind After,
    int? Life,bool Confusion,bool Blocked,string Reason,int Missing=0,int Relief=0,int Lift=0)
{
    public int Outlay=>Refresh+Toll+Event;
    // The entry reward is collected after paying for movement, but before
    // selecting the boat. It cannot be borrowed to open the path.
    public Mind Collected{get;init;}=Arrival;
    public string Source{get;init;}="进格后";
    public string Detail{
        get{
            if(Blocked)return Reason;
            var notes=new List<string>();
            if(Refresh>0)notes.Add($"刷新 −{Refresh}");
            if(Toll>0)notes.Add($"纵移 −{Toll}");
            bool second=Event!=0||Refund!=0;
            string fee=notes.Count==0?"通行免费":string.Join("，",notes);
            string arrival=(second?"抵达 ":"")+Arrival.Label;
            string loss=Confusion?(Life.HasValue?$" · 生命余 {Life}":" · 扣 1 生命，最低留 1"):"";
            string next=Refund>0?$"。{Source} +{Refund}　{Collected.Label}":"";
            if(Event>0)next+=$"。事件 −{Event}　{After.Label}";
            return fee+"　"+arrival+loss+next+(After.Status=="阻滞"?"　下步前须减负":"");
        }
    }
}

public static class SarkazTravel
{
    public static bool Battle(int key)=>key is 1 or 2 or 8 or 14;
    public static int WeightRelief(Mind m)=>Math.Max(0,(m.Weight-m.Limit)??0);
    // If weight w is integral, w <= floor(3c/2) iff c >= ceil(2w/3).
    public static int CapacityLift(Mind m)=>Math.Max(0,((m.Weight*2+2)/3-m.Capacity)??0);
    public static string ReleaseHint(Mind m){
        if(m.Status!="阻滞")return "";
        return $"负荷 {m.Weight} 超过阻滞点 {m.Limit}，至少减 {WeightRelief(m)} 负荷，或将临界点提高 {CapacityLift(m)}";
    }
    public static string ConfusionHint(SarkazEffects env,bool boss){
        var v=new List<string>{"混乱每走一步失去 1 生命，最低留 1"};
        if(env.ConfusionExtra is int dp&&dp>0)v.Add($"部署费用 +{dp}");
        if(env.Difficulty>=18)v.Add("攻击力和自然技力回复速度各 −20%");
        if(boss&&env.Zone is >=5 and <=8)v.Add("留意首领追加手段");
        return string.Join("，",v);
    }
    public static SarkazPayment Check(SarkazEffects env,Mind state,int? life,int key,bool vertical,
                                       SarkazAction action=SarkazAction.Visit,RollOffer? roll=null,bool verifiedTruth=false){
        int fee=roll?.Fee??0;
        int path=vertical?(env.Vertical??0):0;
        int choice=action switch{
            SarkazAction.Boundary or SarkazAction.Boats or SarkazAction.Truth=>2,
            SarkazAction.Supplies=>3,
            _=>0
        };
        int refund=(key==5&&env.StoreReturn?1:0)+(action==SarkazAction.Pass?1:0)+(key==12&&env.Extra("ALCHEMY",2)?1:0);
        bool poetry=key==8&&env.Settings.WarPoetry;
        if(poetry)refund++;
        var entry=state;
        SarkazPayment Fail(string why,int missing=0,int relief=0,int lift=0)=>
            new(state,fee,path,choice,0,entry,state,life,false,true,why,missing,relief,lift);
        if(!state.Valid||life is <1)return Fail("请校对本局读数");
        if(roll!=null){
            if(roll.Conflict||roll.Fee==null)return Fail(roll.Note);
            if(roll.Fixed==0)return Fail("随机刷新后重新读图，不能按预想节点提早算路");
            if(roll.Fixed!=key)return Fail("刷新目标不符");
        }
        if(vertical&&env.Vertical==null)return Fail("纵移需 2 缕，N16 起需 3 缕，请先选难度");
        bool valid=action switch{
            SarkazAction.Boundary or SarkazAction.Pass=>key==7,
            SarkazAction.Boats=>key==8&&env.Petal,
            SarkazAction.Truth=>key==13&&env.Horn&&(roll?.Fixed==13||verifiedTruth&&roll==null),
            SarkazAction.Store=>key==5&&roll?.Fixed==5,
            // Only requested as a separate "what if" after seeing the choice.
            // Never include the event or its rewards in the route score.
            SarkazAction.Supplies=>key is 3 or 10&&env.Has("美愿时代的留恋")&&roll==null,
            _=>true
        };
        if(!valid)return Fail("尚不满足事件条件");
        int pay=fee+path;
        if(pay+choice+refund>0&&state.Ideas==null)return Fail("构想未读到，请先补录");
        if(state.Ideas<pay)return Fail($"出发需 {pay} 缕，还差 {pay-state.Ideas} 缕",pay-state.Ideas!.Value);
        if(state.Weight==null||state.Capacity==null)return Fail("缺少负荷或临界点，暂不能判断能否通行");
        if((pay>0||choice>0||refund>0)&&state.Ideas*env.Weight>state.Weight)
            return Fail($"按每缕 {env.Weight} 负荷已超过总负荷，请核对画笔、年代和当前读数");
        Mind Add(Mind m,int delta)=>new(m.Ideas+delta,m.Weight+delta*env.Weight,m.Capacity);
        entry=Add(state,-pay);
        if(entry.Status=="阻滞")
            return Fail((pay>0?$"付 {pay} 缕后仍阻滞。":"")+ReleaseHint(entry),0,WeightRelief(entry),CapacityLift(entry));
        // Event costs do not relieve a blocked arrival.
        var collected=Add(entry,refund);
        if(collected.Ideas<choice)return Fail((poetry?"战争诗歌 +1 后":"抵达")+
            $"只余 {collected.Ideas} 缕，事件另需 {choice} 缕，还差 {choice-collected.Ideas} 缕",choice-collected.Ideas!.Value);
        var final=Add(collected,-choice);
        int reserve=Math.Max(0,env.Settings.Reserve);
        if(pay+choice>0&&final.Ideas<reserve)return Fail($"走完余 {final.Ideas} 缕，低于预留的 {reserve} 缕");
        bool confused=entry.Status=="混乱";
        if(confused&&life>1)life--;
        return new(state,fee,path,choice,refund,entry,final,life,confused,false,""){
            Collected=collected,Source=poetry?"战争诗歌":action==SarkazAction.Pass?"放弃入章":"进格后"
        };
    }

    // This compares two conditional choices at the node. It does not charge
    // entry twice, promise a reroll or assume that a new path will open.
    internal static string WishBudget(SarkazEffects e,int arrived){
        int reserve=Math.Max(0,e.Settings.Reserve);
        if(arrived is <0 or >999||reserve>999)return "先核对进格后的构想和预留。";
        if(arrived<3)return $"进格后 {arrived} 缕，全拿还差 {3-arrived} 缕，先比单取。";
        int left=arrived-3;
        if(left<reserve)return $"全拿余 {left} 缕，低于预留的 {reserve} 缕。单取可保留 {arrived} 缕。";
        string compare=$"单取留 {arrived} 缕，全拿余 {left} 缕。";
        if(e.Vertical is not int toll)return compare+"下一次纵移费请核对难度。";
        int pocket=left-reserve;
        string next=pocket<toll?$"下一次纵移还差 {toll-pocket} 缕":$"还够付一次 {toll} 缕纵移";
        string pair=$"若下步要纵移再付费刷新一次，共需 {toll+1} 缕";
        int diff=toll+1-pocket;
        return compare+$"扣除预留 {reserve} 缕，{next}。"+pair+
            (diff<=0?$"，两笔后还能动用 {-diff} 缕。":diff<=3?$"，全拿会缺 {diff} 缕。":
            $"，单取也缺 {diff-3} 缕。")+"有免费刷新则少算一缕，先核连线和次数。";
    }
    internal static string? SuppliesNote(SarkazEffects e,SarkazMove step){
        if(!e.Has("美愿时代的留恋")||step.Node is not (3 or 10)||step.Roll!=null||
           step.Payment.Blocked||step.Action!=SarkazAction.Visit)return null;
        var offer=Check(e,step.Payment.Before,null,step.Node,step.Vertical,SarkazAction.Supplies);
        if(offer.Blocked)return offer.Reason+"。仍可保留构想，按画面选一件。";
        string left=offer.Collected.Ideas is int n?WishBudget(e,n):"先核对抵达后的构想。";
        return $"仅在出现「我们做笔交易吧」时，拿齐藏品要另付 3 缕。付款后 {offer.After.Label}。{left}拿到藏品后重读。";
    }

    // A price badge can prove that two adjacent nodes are connected. It
    // cannot establish the difficulty or discount a future passage.
    public static bool Valid(Board b){
        if(!b.ok||b.template!="sarkaz"||b.MindMap is not SarkazMap s||!s.Meter.Valid||
            b.floor is <0 or >9||b.nodes is not {Count:>0 and <=40}||b.edges==null||
            b.nodes.Count(t=>t.current)>1)return false;
        int n=b.nodes.Count;
        bool Inside(int i)=>i>=0&&i<n;
        if(b.nodes.Any(t=>t.row is <0 or >6||t.col is <0 or >32||!(t.x>=0&&t.y>=0&&t.x<=1&&t.y<=1)||!SarkazData.Names.Contains(t.type))
            ||b.nodes.Select(t=>(t.row,t.col)).Distinct().Count()!=n)return false;
        if(s.Selected< -1||s.Selected>=n||s.Onscreen?.Any(x=>!Inside(x))==true)return false;
        if(s.Visited==null||s.Prices==null||s.Unclear==null||s.Refreshes==null||
            s.Truths==null||s.Truths.Any(i=>!Inside(i)||b.nodes[i].type!="命运所指")||
            !s.Visited.Concat(s.Prices).Concat(s.Unclear).Concat(s.Refreshes.Keys).All(Inside)||
            s.Refreshes.Values.Any(x=>x is <0 or >3))return false;
        if(s.ConfirmedBattles==null||s.ConfirmedBattles.Any(t=>!Inside(t.Key)||s.Unclear.Contains(t.Key)||
            !StoryEncounter.Matches(b.nodes[t.Key],t.Value)))return false;
        HashSet<(int,int)> seen=new();
        foreach(var e in b.edges){
            if(e is not {Length:2}||!Inside(e[0])||!Inside(e[1])||!seen.Add((Math.Min(e[0],e[1]),Math.Max(e[0],e[1]))))return false;
            Spot a=b.nodes[e[0]],z=b.nodes[e[1]];
            if(a.col==z.col?Math.Abs(a.row-z.row)!=2:Math.Abs(a.col-z.col)!=1)return false;
        }
        if(s.CheckedPrices==null||s.CheckedPrices.Any(i=>!s.Adjacent(b,i)))return false;
        return n!=1||b.nodes[0].type=="险路恶敌"||b.floor is 6 or 7&&b.nodes[0].type=="诡意行商";
    }
}

