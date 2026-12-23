namespace Tide;

public sealed record ThoughtResult(string Product,int Quality,double Relic,double Shield,double Hope,bool Special){
    public bool Fixed=>Product!="";
    public string Summary=>Fixed?"前路已拼合 · "+Product:
        (Special?"分队加成　":"")+(Quality==3?"稀有":Quality==2?"高级":"寻常")+
        $"　藏品 {Relic:0%}　护盾 {Shield:0%}　希望 {Hope:0%}";
}

public static class SarkazThoughts
{
    public static readonly Lazy<Dictionary<string,SarkazItem>> Cards=new(
        ()=>SarkazData.Attributes.Value.Values.Where(i=>i.fragmentType!=null).ToDictionary(i=>i.name));
    public static ThoughtResult? Mix(string a,string b,string band){
        if(!Cards.Value.TryGetValue(a,out var first)||!Cards.Value.TryGetValue(b,out var next))return null;
        var data=SarkazData.World.Value;
        var pair=data.mix.FirstOrDefault(v=>v.a==a&&v.b==b||v.b==a&&v.a==b);
        if(pair!=null)return new(pair.reward,0,0,0,0,false);
        int sum=first.value*first.value+next.value*next.value;
        var t=new[]{first.fragmentType,next.fragmentType}.OrderBy(x=>x);
        var recipe=data.recipe.Where(r=>r.fragmentSquareSum<=sum&&r.fragmentTypeList.OrderBy(x=>x).SequenceEqual(t))
            .OrderByDescending(r=>r.fragmentSquareSum).FirstOrDefault();
        if(recipe==null)return null;
        // alchemyRecipe3 in the pinned game table is a top-tier double wish.
        bool extra=recipe.overrideRecipeId=="alchemyRecipe3"&&recipe.overrideConditionBandIds?.Contains(band)==true;
        if(extra)recipe=data.recipe.Single(v=>v.fragmentSquareSum==18&&v.fragmentTypeList.All(x=>x=="WISH"));
        return new("",recipe.poolRarity=="SUPER_RARE"?3:recipe.poolRarity=="RARE"?2:1,
            recipe.relicProp,recipe.shieldProp,recipe.populationProp,extra);
    }
    public static int Weight(SarkazItem v,SarkazEffects e)=>v.type=="构想"?e.Weight:v.weight+(e.Has("时与光")?1:0);
    public sealed record ReadingCost(int Removed,int Return,int? Ideas,Mind? Settled,string Note){
        public string Summary{
            get{
                string change="投入 "+Removed+"，收取后放回 "+Return+"，净减 "+(Removed-Return);
                return change+(Settled is Mind next?"。结算后 "+next.Label:"")+(Note==""?"":"。"+Note);
            }
        }
    }
    public static ReadingCost? Settle(Mind before,string a,string b,SarkazEffects env){
        var mix=Mix(a,b,env.Settings.BandId);
        if(mix is not {Fixed:true})return null;
        int paid=(a=="构想"?1:0)+(b=="构想"?1:0);
        int take=Weight(Cards.Value[a],env)+Weight(Cards.Value[b],env);
        int give=Cards.Value.TryGetValue(mix.Product,out var product)?Weight(product,env):0;
        ReadingCost Unknown(string message)=>new(take,give,null,null,message);
        if(!before.Valid||!before.Complete)return Unknown("补齐构想、负荷与临界点再核余额");
        if(before.Ideas<paid)return Unknown("构想不够");
        int? left=before.Ideas-paid;
        if(before.Weight-take<left*env.Weight)return Unknown("两枚与剩余构想已超过读数，先核对持有量和单缕负荷");
        var after=new Mind(left,before.Weight-take+give,before.Capacity);
        return new(take,give,left,after,left<env.Settings.Reserve?"低于本局预留构想":"");
    }
    public static string Preview(Run run,string a,string b,SarkazEffects env){
        var state=run.Map?.MindMap?.Meter??new Mind();
        if(Mix(a,b,env.Settings.BandId) is not ThoughtResult mix)return "";
        var source=new[]{a,b};
        var lines=new List<string>();
        foreach(var set in source.GroupBy(n=>n).Where(t=>t.Key!="构想")){
            if(run.Bag.Count(x=>!x.used&&x.name==set.Key)<set.Count())
                lines.Add($"请确认有 {set.Key} ×{set.Count()}");
        }
        if(Settle(state,a,b,env) is ReadingCost q){
            lines.Add(q.Summary);
            if(mix.Product=="拯救"&&q.Settled is Mind d&&d.Ideas>=1){
                var stop=Settle(d,"拯救","构想",env);
                if(stop?.Settled is Mind n)lines.Add("再付 1 缕换停止后 "+n.Label);
            }
            if(mix.Product is "停止" or "拯救")lines.Add("仅开五结局，绝望已能铸钥。拯救会提高敌攻，停止还会增加终战敌人。");
            if(mix.Product=="巴别塔誓言")lines.Add("誓言让全队费用 +3，先核对先锋与希望。");
        }else{
            if(source.Contains("仇人腥血")||source.Contains("晨间朝阳")||source.Contains("门前野草")||source.Contains("记功石柱"))
                lines.Add("跨层后可能改变重量或稀有度，按本层实物核对");
            if(env.Settings.Era.StartsWith("哲学年代")&&!env.Settings.Era.EndsWith("萌芽期"))lines.Add("哲学年代可能阻止解读，失败时注意新增遗愿");
            lines.Add("杂念横生可能得到妄语谵言，先等领取结算再规划下一步。");
        }
        return string.Join("\n",lines);
    }
    internal sealed record Reduction(string[] Items,Mind Result){
        internal string Detail{
            get{
                string order=string.Join("、",Items.GroupBy(n=>n).Select(g=>g.Key+(g.Count()>1?"×"+g.Count():"")));
                return order+" → "+Result.Weight+"/"+Result.Capacity+"　"+Result.Status;
            }
        }
    }
    // Only the last inspiration's combat effect survives. All the consumed
    // cards leave the bag. Repeated names are separate owned copies.
    internal static Reduction? Reduce(Run run,SarkazEffects e,Mind projected,bool clear){
        if(projected.Weight is not int w||projected.Capacity is not int c||w<=c||!projected.Valid)return null;
        int available=w-(projected.Ideas??0)*e.Weight;
        if(available<=0||projected.Ideas==null)return null;
        // Discarding a spare reduces weight but neither replaces the active
        // buff nor triggers the use bonus of the upgraded Escort squad.
        int lift=!e.Settings.PreserveInspiration&&e.Settings.BandId=="rogue_4_band_24"?1:0;
        var options=run.Bag.Where(x=>!x.used&&x.type=="灵感"&&Cards.Value.ContainsKey(x.name))
            .Select(x=>Cards.Value[x.name]).OrderBy(x=>x.name,StringComparer.Ordinal);
        var choices=new Dictionary<(int,int),string[]>{{(0,0),Array.Empty<string>()}};
        Reduction? best=null;
        int saved=0;
        foreach(var item in options){
            int size=Weight(item,e);
            if(size<=0||item.type!="灵感")continue;
            foreach(var pair in choices.ToArray()){
                var (count,reduction)=pair.Key;
                int next=count+1,amount=reduction+size;
                if(amount>available||next>12||next>(best?.Items.Length??12)||choices.ContainsKey((next,amount)))continue;
                var list=pair.Value.Append(item.name).ToArray();
                var after=projected with {Weight=w-amount,Capacity=c+next*lift};
                if(!after.Valid)continue;
                if(after.Status=="阻滞"||clear&&after.Status!="清晰"){
                    choices[(next,amount)]=list;
                    continue;
                }
                if(best==null||next<best.Items.Length||next==best.Items.Length&&amount<saved){
                    best=new(list,after);saved=amount;
                }
            }
        }
        return best;
    }
    public static string Relief(Run run,SarkazEffects e,Mind projected){
        if(projected.Status is not ("阻滞" or "混乱"))return "";
        var option=Reduce(run,e,projected,projected.Status!="阻滞");
        if(option==null)return "";
        string extra=option.Result.Capacity>projected.Capacity?" 每用一枚临界点 +1。":"";
        bool preserve=e.Settings.PreserveInspiration;
        string text=(preserve?"出发前若舍弃 ":"出发前可用 ")+option.Detail+"。"+extra;
        var whole=option.Result.Status=="混乱"?Reduce(run,e,projected,true):null;
        if(whole!=null&&whole.Items.Length!=option.Items.Length)text+=" 若想清晰，可改选 "+whole.Detail+"。";
        return text+" "+InspirationHint(preserve);
    }
    internal static string InspirationHint(bool preserve)=>preserve
        ?"保留当前效果。仅试算舍弃背包中的备用灵感，舍弃无法找回，不触发使用加成。操作后重读地图。"
        :"后用会覆盖当前灵感，想带进战斗的放最后。使用后重读地图。";
    internal static string Departure(Run run,SarkazEffects e,SarkazPayment payment){
        if(payment.Blocked)return "";
        bool gain=payment.After.Weight>payment.Arrival.Weight;
        var target=gain?payment.After:payment.Arrival;
        var advice=Relief(run,e,target);
        if(advice=="")return "";
        if(gain)return "下列结果含进格所得。"+advice;
        if(payment.Refresh+payment.Toll>0)return "按先减负、再付通行费试算抵达时的读数。"+advice;
        return advice;
    }
    public static string? Keep(string name)=>name switch{
        "纯白花瓣" or "无字地契"=>"二结局要合出巴别塔誓言",
        "绝望" or "拯救" or "停止"=>"五结局在孤注一掷取无终之钥",
        _=>null
    };
}
