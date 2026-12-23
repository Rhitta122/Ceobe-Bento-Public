namespace Tide;

// A quote does not visit the square, learn an outcome or modify a run. It
// first pays on the current screen, then asks how to reach the square after
// the transaction. Unknown loot and other rolls do not finance this trip.
public sealed record SarkazQuote(bool Feasible,int Fee,int? Needed,Mind? Ready,Mind? End,string Reason)
{
    public string Detail=>Feasible&&Ready is Mind start&&End is Mind finish?
        $"先刷后走至少 {Needed} 缕。刷后 {start.Label}，走完余 {finish.Label}。"+Reason:Reason;
}
public static class SarkazRefresh
{
    public static SarkazQuote? Quote(Run owner,Board map,int i){
        if(!SarkazTravel.Valid(map)||map.floor==0||map.floor!=owner.Floor||i<0||i>=map.nodes.Count)return null;
        var state=map.MindMap!;
        var here=map.nodes.FirstOrDefault(t=>t.current);
        var spot=map.nodes[i];int key=SarkazData.Key(spot.type);
        var env=new SarkazEffects(owner,map.floor);
        if(here==null||spot.current||spot.col<here.col||state.Visited.Contains(i)||state.Unclear.Contains(i)||
           env.Settings.BandId==""||!state.Refreshes.TryGetValue(i,out int used))return null;
        var offer=env.Refresh(key,used,state.FirstKnown?state.FirstUsed:null);
        if(offer.Fee is not int fee||offer.Conflict)return null;
        SarkazQuote Stop(string why,int? need=null)=>new(false,fee,need,null,null,why);
        if(state.Onscreen!=null&&!state.Onscreen.Contains(i))return Stop("这格已在画面外，拉回查看按钮后再判断。");
        if(offer.Fixed==5&&env.MerchantGone)return Stop("坎诺特已离开，首刷出店也不能买东西。");
        if(!state.Meter.Complete)return Stop("先补齐构想、负荷和临界点。");
        var before=state.Meter;
        if(before.Ideas*env.Weight>before.Weight)return Stop("每缕负荷和当前读数不符，先核对画笔、年代和背包。");
        int reserve=Math.Max(0,env.Settings.Reserve);
        if(before.Ideas<fee)return Stop("连刷新费也不够，先保留这格。",fee);
        if(fee>0&&before.Ideas-fee<reserve)return Stop($"先刷就会低于预留的 {reserve} 缕。",fee+reserve);
        var ready=before with {Ideas=before.Ideas-fee,Weight=before.Weight-fee*env.Weight};
        var board=SarkazMemory.Copy(map);var m=board.MindMap!;
        m.Refreshes.Clear();
        // A different node invalidates the previous stage-specific risk
        // even when the hypothetical replacement is another normal fight.
        m.ConfirmedBattles.Remove(i);m.Truths.Remove(i);
        m.Meter=ready;
        // For an ordinary roll every possible destination has the same
        // entry debit and no guaranteed idea refund. Use just the common
        // transit cost, pin the endpoint and never expose a surrogate move.
        if(offer.Fixed==0){
            board.nodes[i].type=SarkazData.Name(1);
        }else{
            board.nodes[i].type=SarkazData.Name(offer.Fixed);
            if(offer.Fixed==13)m.Truths.Add(i);
        }
        var after=SarkazRoute.Find(owner,board,12,i,true);
        if(after.Best is not SarkazPath road){
            if(after.Prepare.Length>0)return Stop("先刷仍须调整灵感或分担人，确认新读数后再走。");
            if(before.Ideas is int available&&fee>0){
                // A neutral destination never receives an event refund.
                // Check the same map without the upfront payment. If the
                // route exists at that balance, the shortfall is provable.
                m.Meter=before;
                if(SarkazRoute.Find(owner,board,12,i,true).Best is SarkazPath intact){
                    int want=fee+Math.Max(reserve,intact.Required(reserve));
                    if(want>available)return Stop($"先刷再走还差 {want-available} 缕。保留通路费，暂缓刷新。",want);
                }
            }
            return Stop("刷新后按已核对的通路还排不到此格。请先看价签和抵达时的负荷。");
        }
        int required=fee+Math.Max(fee>0?reserve:0,road.Required(reserve));
        int drops=road.Steps.Count(p=>p.Payment.Confusion);
        var notes=new List<string>();
        if(road.Toll>0)notes.Add($"纵移 {road.Steps.Count(x=>x.Vertical)} 次共 {road.Toll} 缕");
        if(road.Refund>0)notes.Add($"到达后增加 {road.Refund} 缕");
        if(road.Events>0)notes.Add($"事件另计 {road.Events} 缕");
        if(drops>0)notes.Add($"混乱走 {drops} 步，生命最低留 1");
        if(reserve>0)notes.Add($"已计预留 {reserve} 缕");
        return new(true,fee,required,ready,road.End,notes.Count==0?"":string.Join("，",notes)+"。");
    }

    public static string Trade(SarkazEffects e,int key,RollOffer offer,SarkazGuess? g){
        if(offer.Conflict||offer.Fee==null)return "";
        var goals=SarkazObjective.For(e).SelectMany(k=>k.Targets).ToHashSet();
        int wanted=SarkazData.Key(e.Settings.Priority);
        if(wanted>0&&wanted!=15)goals.Add(wanted);
        bool keep=goals.Contains(key)&&key!=offer.Fixed&&!(key==5&&e.MerchantGone);
        if(keep)return "这格正是当前目标，建议保留。";
        if(offer.Fixed==5)return e.MerchantGone?"商店已空。":key==5?"已经是商店，留首刷给别处。":"点刺首刷留给想进店的位置。";
        if(offer.Fixed==13)return e.Settings.Third?"进格前核对待诉说的真相和弥补缺陷的 2 缕。":"长角会把这格换成命运所指，确认本局目标。";
        if(goals.Count==0)return "";
        var pool=SarkazForecast.Allowed(e.Zone,key).Where(k=>k!=2||!e.Has("希望时代的涂鸦")).ToHashSet();
        var available=goals.Where(pool.Contains).OrderBy(k=>k).ToArray();
        if(available.Length==0)return "常规刷新里没有当前目标，沿图寻找或核对特殊条件。";
        string target=string.Join("、",available.Select(SarkazData.Name));
        if(g==null)return $"可以留意{target}，实际结果要等刷新。";
        double chance=available.Sum(k=>g.P[k]);
        string pct=chance<.005?"不到 1%":chance>.995?"超过 99%":chance.ToString("P0");
        return $"按录像估计，刷出{target}的机会{pct}。"+(available.Contains(3)?"不期而遇仍要看具体事件。":"");
    }
}
