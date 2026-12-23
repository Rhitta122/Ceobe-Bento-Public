using SC=Tide.StoryCoach;
namespace Tide;

// An estimate for the first deployment. The table in deploy.json contains
// only the phase cost and cumulative potential discounts. In-battle modifiers
// not registered by the player are never inferred from someone else's video.
internal static class StoryOpening
{
    internal sealed record Price(string name,string code,int[] dp,int potential);
    internal static readonly Lazy<Dictionary<string,Price>> Units=new(()=>
        SarkazData.Read<Price[]>("deploy").ToDictionary(x=>x.name));
    internal sealed record Seat(SC.Play Pick,int Low,int High,int Slots,int Initial){
        public string Cost=>Low==High?$"{High} 费":$"{Low}–{High} 费";
        public string Wait=>Low>Initial?$"至少还等 {Low-Initial} 费":High>Initial?"先核对潜能":"起手费用够";
        public int Delay=>Math.Max(0,Low-Initial);
        public string Name=>Pick.Person.name+" "+Pick.Short;
        public bool Dp=>Pick.Roles.Contains("回费");
    }
    internal sealed record Order(int Starting,int AssumedCap,int Limit,int Addition,Seat[] Rows,
        Seat[] Core,string[] Gap,string Warning,string EntryEffect)
    {
        public Seat? First=>Rows.FirstOrDefault(p=>p.Dp);
        public string Lead=>First is Seat q?$"回费先看 {q.Name}　{q.Cost}，{q.Wait}。"+(q.Pick.Uncertain?"练度待核。":""):
            Rows.Length==0?"先登记本局已招队伍。":"暂无回费人选，预留能接首波的低费干员。";
    }
    internal static int Slots(SarkazEffects e,string buff){
        int mod=e.Difficulty>=10?-1:0;
        mod+=e.Settings.Era switch{
            "拥挤年代 · 成型期"=>-1,"拥挤年代 · 扩张期"=>-2,"拥挤年代 · 鼎盛期"=>-3,_=>0};
        if(e.Settings.BandId is "rogue_4_band_3" or "rogue_4_band_22_20")mod+=2;
        if(e.Settings.EmergencyChannel)mod++;
        if(buff=="启蒙")mod++;
        foreach(string suffix in new[]{"","-α","-β","-γ"}){
            foreach(string name in new[]{"地形图","神音海螺"})if(e.Has(name+suffix))mod++;
            foreach(string name in new[]{"林间夜话","教堂救济餐券"})if(e.Has(name+suffix))mod+=2;
        }
        foreach(string name in new[]{"特级馥郁咖啡豆","红色蝴蝶结","独奏八音盒","赤金的远征"})
            if(e.Has(name))mod++;
        return mod;
    }
    internal static int Initial(SarkazEffects e)=> (e.Has("人偶之家")?10:0)+(e.Has("微缩舞台模型")?20:0)+
        (e.Has("缠梦古堡模型")?30:0)+(e.Zone==9&&e.Has("惧傲之谜")?50:0);
    internal static int ClassCut(SarkazEffects e,string job){
        var (name,n)=job switch{
            "先锋"=>("钝爪",2),"重装"=>("铁卫",3),"近卫"=>("折戟",3),"狙击"=>("残弩",2),
            "术师"=>("断杖",3),"医疗"=>("医者",2),"特种"=>("锈刃",2),"辅助"=>("支柱",2),_=>("",0)};
        return e.Has(name+"-突破")?n:0;
    }
    internal static Seat Cost(SC.Play p,SarkazEffects e,int initial,int addition){
        var actor=p.Person;
        var data=Units.Value[actor.name];
        int price=data.dp[Math.Clamp(p.Rank,0,data.dp.Length-1)];
        int high=price+addition-ClassCut(e,actor.job);
        // Only count a simultaneous pair when the suggested tactic needs
        // the summon on the field. Other summons are shown separately.
        int slots=actor.name=="凯尔希"&&p.Slot is 2 or 3?2:1;
        return new(p,Math.Max(0,high-data.potential),Math.Max(0,high),slots,initial);
    }

    // A smaller deployment cap should change who stays, not delete a
    // recruited operator. Every state is a subset with one skill per member.
    static (Seat[],string[]) Core(SC.Need[] needs,Seat[] seats,int limit){
        var states=new Dictionary<(int roles,int count),(int quality,Seat[] picks)>{{(0,0),(0,Array.Empty<Seat>())}};
        foreach(var v in seats){
            int flags=0;
            for(int i=0;i<needs.Length;i++)if(v.Pick.Roles.Contains(needs[i].Role))flags|=1<<i;
            if(flags==0||v.Slots>limit)continue;
            int quality=(v.Pick.Slot==0?0:18)+(v.Pick.Uncertain?0:15)+(v.Dp?Math.Max(0,12-v.Delay):0)+v.Pick.Person.stars;
            foreach(var pair in states.ToArray()){
                int mask=pair.Key.roles|flags;
                if(mask==pair.Key.roles||pair.Key.count+v.Slots>limit)continue;
                var key=(mask,pair.Key.count+v.Slots);
                int total=pair.Value.quality+quality;
                if(!states.TryGetValue(key,out var better)||better.quality<total)
                    states[key]=(total,pair.Value.picks.Append(v).ToArray());
            }
        }
        var best=states.OrderByDescending(p=>needs.Where((_,i)=>(p.Key.roles&(1<<i))!=0).Sum(t=>t.Weight))
            .ThenBy(p=>p.Key.count).ThenByDescending(p=>p.Value.quality).First();
        return (best.Value.picks,needs.Where((_,i)=>(best.Key.roles&(1<<i))==0).Select(n=>n.Role).ToArray());
    }
    internal static Order? Assess(Run r,SC.Plan plan,string buff="",int trial=0,int? initial=null,int? actualLimit=null){
        if(SC.DuelSlots(plan.Target)>0)return null;
        var spec=SarkazData.Details.Value[plan.Target.id];
        var e=new SarkazEffects(r,r.Map?.floor??r.Floor);
        int cash=initial??(spec.cost+Initial(e));
        int hinted=spec.baseLimit+Slots(e,buff);
        int count=actualLimit??Math.Max(0,hinted);
        var notes=new List<string>();
        var state=r.Map?.MindMap?.Meter.Status;
        bool mixed=trial==2||trial==0&&state=="混乱";
        if(trial==0&&state is not ("清晰" or "混乱"))
            notes.Add(state=="阻滞"?"先解除阻滞，再选抵达状态试算":"状态未知，待核混乱费用");
        if(!actualLimit.HasValue&&!e.Settings.EmergencyChannel)notes.Add("已解锁应急管道时另加 1 位");
        if(e.Difficulty<0)notes.Add("未计难度变化");
        if(e.Has("原始痕迹")&&buff=="")notes.Add("原始痕迹取决于是否用过灵感");
        if(e.Zone==9&&e.Has("惧傲之谜"))notes.Add("断章内费用自然回复减半");
        if(e.Settings.Era.StartsWith("魔王年代"))notes.Add("年代印痕中不能主动撤退，给补位留出其他地块");
        if(e.Settings.Era.StartsWith("苦难年代"))notes.Add("落地会损失当前生命，先看治疗范围");
        if(e.Settings.Era.StartsWith("拥挤年代"))notes.Add("已计拥挤年代，召唤和换位前核对余位");
        if(e.Settings.Era.StartsWith("悖论"))notes.Add("我方形象不可见，记下已占地块");
        int cut=buff switch{"佣兵"=>2,"内战"=>3,"未使用" when e.Has("原始痕迹")=>6,_=>0};
        int surcharge=mixed?e.ConfusionExtra??0:0;
        int addition=e.DeployExtra+surcharge-cut;
        string effects=$"全队费用 {e.DeployExtra:+0;-0;0}，混乱 +{surcharge}，灵感或痕迹 −{cut}";
        Seat[] rows=plan.Picks.Select(t=>Cost(t,e,cash,addition)).OrderByDescending(v=>v.Dp)
            .ThenBy(v=>v.High).ThenBy(v=>v.Pick.Uncertain).ThenBy(v=>v.Pick.Person.name,StringComparer.Ordinal).ToArray();
        var (core,missing)=Core(plan.Needs,rows,count);
        return new(cash,hinted,count,addition,rows,core,missing,string.Join("。",notes),effects);
    }
}
