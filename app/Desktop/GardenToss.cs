namespace Tide;

// A kept coin remains active, but there is no new "when thrown" event.
// Basis is deliberately independent of the live HUD. The latter may already
// include the reward or a later purchase, even in two adjacent observations.
public sealed record TossRecord(int? Basis,bool Kept);

internal static class GardenToss
{
    internal static bool Kept(Goods g)=>g.Toss?.Kept==true;
    internal static string Unit(Goods g)=>g.name switch{
        "花-平沙之盾"=>"盾","花-茧成绢" or "花-火上之灶"=>"锭",_=>""
    };
    internal static int Limit(Goods g)=>Unit(g)=="盾"?999:9999;
    internal static Goods Mark(Goods g,bool active)=>g.type!="通宝"?g:g with{used=active,Toss=null};
    internal static Goods Gild(Goods g,string attr)=>g.memo==attr?g:Mark(g,false) with{memo=attr};
    internal static Goods Note(Goods g,int? basis){
        if(!g.used||Unit(g)==""||basis<0||basis>Limit(g))return g;
        return g with{Toss=basis!=null||Kept(g)?new(basis,Kept(g)):null};
    }
    internal static string Amount(Goods g,int? shields,int? ingots){
        bool guard=Unit(g)=="盾", silk=g.name=="花-茧成绢";
        var n=g.used?g.Toss?.Basis:guard?shields:ingots;
        string rule=guard?"每盾 +5% 最大生命":silk?"每 4 锭得 1 锭，最多 99 锭":"每 2 锭加 3 攻速";
        if(n is not >=0||n>Limit(g))
            return (g.used?"原投出数未记，按当时":"假设投出，按投出时")+(guard?"护盾":"余额")+"算。"+rule+"。"+
                       (Kept(g)?"留钱不再触发。":"");
        string tag=(Kept(g)?"已保留，沿用原投出时的 ":g.used?"投出时 ":"若按当前 ")+n+" "+Unit(g)+(g.used?"，":"投出，");
        if(Kept(g)&&silk)return $"原投出时 {n} 锭，额外 {Math.Min(99,n.Value/4)} 锭只算一次。留钱不再加锭。";
        string gain=guard?$"最大生命 +{5*n}%":silk?$"可得 {Math.Min(99,n.Value/4)} 锭"+(n>=396?"（已封顶）":""):$"攻速 +{3*(n/2)}";
        return tag+gain+"。"+(!g.used&&silk&&n<396?"每 4 锭得 1 锭，上限 99。":"");
    }
    internal static void Reset(Run r){
        GardenData.Info(r).TossFee=null;
        for(int i=0;i<r.Bag.Count;i++)
            if(r.Bag[i].type=="通宝"&&r.Bag[i].used)r.Bag[i]=Mark(r.Bag[i],false);
    }
    internal static int? Cost(int k)=>k switch{0=>0,1=>1,2=>5,_=>null};
    internal static string Quote(int k,int? balance){
        if(Cost(k) is not int fee)return "最多留两枚。";
        if(fee==0)return "还没选，下次全部重投无需留钱费。";
        return $"留 {k} 枚需 {fee} 锭"+(balance is not >=0?"，先核对余额。":
              balance<fee?$"，还差 {fee-balance} 锭。":$"，扣完余 {balance-fee} 锭。");
    }
    // Keep the physical list positions. Two coins can have the same name,
    // condition and even identical input values, yet only one was kept.
    internal static bool Same(Run r,IReadOnlyList<Goods> sample)=>r.Bag.Count==sample.Count&&
        r.Bag.Zip(sample).All(t=>ReferenceEquals(t.First,t.Second));
    internal static bool Eligible(Run r,IReadOnlyList<Goods> sample,IReadOnlyCollection<int> choices)=>
        !r.Done&&Same(r,sample)&&Cost(choices.Count)!=null&&choices.Distinct().Count()==choices.Count&&
        sample.Any(q=>q.used&&GardenMoney.CanCast(q))&&
        choices.All(i=>i>=0&&i<sample.Count&&sample[i].used&&GardenMoney.CanCast(sample[i]));
    internal static bool Rethrown(Run r,IReadOnlyList<Goods> sample,IReadOnlyCollection<int> choices){
        if(!Eligible(r,sample,choices))return false;
        var kept=choices.Select(i=>(Index:i,Item:sample[i])).OrderBy(x=>x.Index).ToArray();
        Reset(r);
        foreach(var (index,item) in kept)
            r.Bag[index]=item with{Toss=new(item.Toss?.Basis,true)};
        var g=GardenData.Info(r);
        // A manual result records the player's observation, never a deduction.
        // Keep historical values, invalidate the spendable balances.
        g.Bound=g.GoldChecked=g.ShieldChecked=false;
        g.OverLife=g.OverHope=g.LifeCap=null;
        r.HudStats.Remove("希望");r.HudStats.Remove("目标生命值");
        r.Log("重投 · "+(kept.Length==0?"全部重投":"保留 "+string.Join("、",kept.Select(x=>x.Item.name)))+" · 新投出与余额待核");
        return true;
    }
}
