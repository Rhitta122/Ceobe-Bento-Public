namespace Tide;

// The profile is hand-selected. Never infer a squad from a single relic,
// reading or streamer. The flower flag remains readable in older journals.
internal static class GardenBand
{
    internal const string Seek="进残识";
    internal static readonly string[] Profiles={"常规 / 其他","花团锦簇","天师府 · 二四层 +1","天师府 · 每次 +1","天师府 · 每次 +2"};
    internal static readonly string[] Ids={"","rogue_5_band_21","rogue_5_band_19","rogue_5_band_20","rogue_5_band_28"};
    internal static int Selected(Run r){
        if(r.Garden?.Flower==true)return 1;
        int i=Array.IndexOf(Ids,r.GardenBandId);
        return i is >=2 and <=4?i:0;
    }
    internal static bool Change(Run r,int index){
        if(r.Done||index<0||index>=Profiles.Length||index==Selected(r))return false;
        var g=GardenData.Info(r);
        g.Flower=index==1;g.ThirdChosen=false;
        r.GardenBandId=index>=2?Ids[index]:null;
        // Keep the tickets the user actually has. Their carrying limit may
        // depend on the squad, so the old hand-confirmed cap needs rechecking.
        if(r.Stash!=null)r.Stash.Slots=null;
        r.Log("分队规则 · "+Profiles[index]);
        return true;
    }
    internal static int? Extra(Run r,int outsideFloor){
        if(outsideFloor is <1 or >8)return null;
        return Selected(r) switch{2=>outsideFloor is 2 or 4?1:0,3=>1,4=>2,_=>null};
    }
    internal static bool Entrance(Run r,Board b,int i){
        if(b.floor is <1 or >8||i<0||i>=b.nodes.Count)return false;
        string name=b.nodes[i].type;
        return name=="误入奇境"||name=="安全的角落"&&Selected(r)>=2;
    }
    internal static int Tier(Run r,Board b,GardenPlan.Option? option){
        if(option==null||r.Garden?.Aim!=Seek||b.floor>8)return 0;
        if(Entrance(r,b,option.First))return 3;
        if(Entrance(r,b,option.Next))return 2;
        return Entrance(r,b,option.Third)?1:0;
    }
    internal static string Gate(Run r,Board b,int i){
        if(!Entrance(r,b,i)||Extra(r,b.floor) is not int bonus)return "";
        string place=b.nodes[i].type=="安全的角落"?"天师府可在此入境，先比较休整选项。":"";
        if(place==""&&GardenEnding.Recall(r,b.floor))place="以下仅算正常入境。";
        return place+(bonus>0?$"本层分队另加 {bonus} 烛火，以入境读数为准。":"本层无分队烛火加成。");
    }
    internal static string BonusImage(string name)=>name switch{
        "拾遗"=>"2 件战斗藏品","传说" or "杂疑"=>"2 件险路恶敌奖励池藏品","祸乱"=>"3 件战斗藏品",_=>""
    };
    internal static string Clue(Run r,Board b,int i){
        if(Selected(r)!=4||b.floor<9||i<0||i>=b.nodes.Count)return "";
        string reward=BonusImage(b.nodes[i].type);
        if(reward==""||b.Garden==null||b.Garden.Weak.Contains(i)||b.Garden.Notice||b.rewrite)return "";
        if(r.Done||!b.Valid())return "";
        var lit=GardenPlan.LitOptions(b);
        if(!lit.Contains(i))return "";
        int others=lit.Count(k=>k!=i&&b.nodes[k].type==b.nodes[i].type);
        return (others>0?$"另有 {others} 处同类亮格。该类全清后另得":"若核实这是最后一处，完成后另得")+reward+"。";
    }
    internal static string Outline(Run r,Board b){
        if(r.Done||Selected(r)!=4||b.floor<9||!b.Valid()||b.Garden!.Notice||b.rewrite)return "";
        var open=GardenPlan.LitOptions(b);
        var brief=new List<string>();
        foreach(string k in new[]{"拾遗","传说","杂疑","祸乱"}){
            int n=open.Count(i=>b.nodes[i].type==k);
            if(n!=0)brief.Add(k+" "+n);
        }
        return brief.Count==0?"":"亮线可查    "+string.Join("   ",brief)+"。各类清完另有奖励。暗格不算已完成。";
    }
    internal static string Copper(Goods coin){
        string next=GardenToss.Kept(coin)?"留钱不再触发探索。":
            coin.used?"下次进残识核对实际已探索格。":"投出后，下次入境随机探索 1 格。";
        string extra=coin.memo=="受引"?"受引可能多投，别预先计数。":"";
        return next+extra+"界园投出后可刷新两次，命运、指点、误入和末格不可刷。";
    }
}
