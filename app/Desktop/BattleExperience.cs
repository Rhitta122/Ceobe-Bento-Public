// SPDX-License-Identifier: AGPL-3.0-only
using static Tide.V2;
using HB=Bento.Strategy.HopeBudget;
namespace Tide;

// PRTS regular operations. Sami F5/6 elite base is a conditional estimate:
// same-multiplier comparisons in field clips, not a published table entry.
// Recompute explicit modifier profiles from base, never from a rounded reward.
internal static class BattleExperience {
    internal readonly record struct Reward(int Plain,int Elite,int FullPlain,int FullElite);
    static readonly Reward[] Common={
        default,new(10,12,13,15),new(12,18,15,23),new(13,25,17,33),
        new(15,30,19,39),new(20,36,26,47),new(20,36,26,47),new(20,36,26,47)};
    static readonly Reward[] Challenge={default,default,new(16,20,21,26),
        new(18,28,23,37),new(20,33,26,43),new(25,39,33,51)};
    internal static int? Award(int floor,bool elite,bool full,bool challenge=false){
        if(floor<1||floor>(Catalog.Sarkaz||Catalog.Sui?7:6))return null;
        if(challenge&&(!Catalog.Sarkaz||floor<2||floor>5))return null;
        // Common[5..6] elite (36 / 47) is shown as estimated in both clients.
        Reward r=challenge?Challenge[floor]:!Catalog.Sami?Common[floor]:floor switch{
            3=>new(14,24,18,31),4=>new(16,30,21,39),_=>Common[floor]};
        return full?(elite?r.FullElite:r.FullPlain):(elite?r.Elite:r.Plain);
    }
    internal static bool Inferred(int floor)=>Catalog.Sami&&floor is 5 or 6;
    internal static int? Trial(int floor,bool elite,int mode,int blade=0){
        if(mode is >=0 and <=3)return Award(floor,elite,mode%2==1,mode>=2);
        if(mode!=5||!Catalog.Sami||blade is <0 or >18||Award(floor,elite,false) is not int raw)return null;
        // Three 10% research nodes, the unlocked grade 3+ node, then
        // one additive 10% per paradigm level on the blade. Round just once.
        return (int)(raw*1.331m*1.05m*(1m+blade*.10m));
    }
    // Re-evaluate the held bag at each draw. A shelf offer, a stale voucher or
    // the result of a previous trial cannot grant experience in a new one.
    internal readonly record struct Boost(string Name,int Percent,string Note){
        internal bool Uncertain=>Percent<0;
        internal string Caption=>Uncertain?Note:
            Percent==0?"":$"{Name} · 经验 +{Percent}%（估）。"+Note;
        internal int? Preview(int floor,bool elite,int mode,int blade=0){
            if(Percent==0)return Trial(floor,elite,mode,blade);
            if(Uncertain||!LunchCoach.Black||mode is not (0 or 1)||blade!=0||
               Award(floor,elite,false) is not int raw)return null;
            // Multiply the unrounded base. Never increase an already rounded award
            // or the manually entered final XP. No gold or hope is credited here.
            return raw*(mode==1?1331:1000)*(100+Percent)/100000;
        }
    }
    static readonly (string Id,string Name,int Rate,string Note)[] Modifiers={
        ("rogue_6_relic_legacy_92","维多利亚“废铁”勋章",20,"只计作战经验。"),
        ("rogue_6_relic_legacy_93","失落之钥",30,"到 10 级的锭另看到账。"),
        ("rogue_6_relic_fight_26","竞技场贵宾券",40,"精英敌人生命 +10%，先看能否过关。"),
        ("rogue_6_relic_fight_29","特勤任务影像",20,"不把属性增益算成额外经验。")
    };
    internal static Boost Held(Run r){
        if(!LunchCoach.Black||r.Done)return default;
        Boost found=default;
        foreach(var g in r.Bag){
            if(g.type!="收藏品"||g.used)continue;
            string label=LunchCoach.RelicLabel(g.name??"");
            foreach(var m in Modifiers){
                if(g.id!=m.Id&&label!=m.Name)continue;
                if(found.Percent!=0||g.id!=m.Id||label!=m.Name||g.Layers is not (null or 1)||
                   g.Recipients is {Length:>0})
                    return new("",-1,"经验藏品的身份、层数或叠加待核。请到升级希望手填最终经验。");
                found=new(m.Name,m.Rate,m.Note);
            }
        }
        return found;
    }
    internal static string Compare(Boost boost,int floor,int mode){
        if(boost.Percent==0||mode==4)return "";
        if(boost.Uncertain)return boost.Caption;
        int? a=Trial(floor,false,mode),b=Trial(floor,true,mode);
        if(a==null||b==null)return boost.Caption;
        return boost.Caption+$" 普通 {a}→{boost.Preview(floor,false,mode)}，紧急 {b}→{boost.Preview(floor,true,mode)}。";
    }
    internal static string Source(int floor,int mode){
        if(!Catalog.Sami||mode==4)return "";
        string note=Inferred(floor)?"五、六层紧急按基础 36 推算。":"";
        if(mode==5)note+="需满研究且难度 ≥3 已解锁额外 5%。无断刃填 0，有则填范式总级数。";
        return note;
    }
    internal readonly record struct Result(int Level,int Xp,int Gain);
    internal static Result? After(int level,int xp,int? battle,bool extended){
        int limit=CommandForecast.Limit(extended);
        if(level<1||level>limit||xp<0||xp>=(level==limit?1:CommandForecast.Need(level,extended))||
           battle is not (>=0 and <=999))return null;
        int gain=0;xp+=battle.Value;
        while(level<limit&&xp>=CommandForecast.Need(level,extended)){
            xp-=CommandForecast.Need(level,extended);
            gain+=CommandForecast.Gain(++level);
        }
        return new(level,level==limit?0:xp,gain);
    }
    internal readonly record struct Window(int Cash,int Gap,int SaveGap,int SpendCap);
    internal static Window? Budget(HB.Balance? bill,Result? after){
        if(bill is not {Allowed:true} b||after is not {} t)return null;
        int left=b.Left+t.Gain;
        return new(left,Math.Max(0,b.Floor-left),Math.Max(0,b.Floor-b.Hope-t.Gain),
            Math.Max(0,Math.Min(b.Free,b.Hope+t.Gain-b.Floor)));
    }
    internal static string Breakpoint(HB.Balance? bill,int level,int progress,bool extended){
        if(bill is not {Allowed:true,Floor:>0,Short:>0} b||After(level,progress,0,extended)==null)return "";
        for(int target=level+1;target<=CommandForecast.Limit(extended);target++){
            var (need,gain)=CommandForecast.Until(level,progress,target,extended);
            if(gain>=b.Short)return $"本券花 {b.Price} 后差 {b.Short} 希望。若只靠升级，下券前需拿 {need} 经验，升至 Lv.{target}。";
        }
        return "升到满级也补不齐，先减开支或另找希望来源。";
    }
    internal static string Decision(HB.Balance? bill,Result? plain,Result? urgent){
        if(bill is not {Allowed:true,Floor:>0,Price:>0} b||b.Short<=0||
            Budget(b,plain) is not {} p||Budget(b,urgent) is not {} u)return "";
        if(p.Gap==0&&u.Gap==0)return "普通打赢就能补足，不必为希望冒险。";
        if(p.Gap>0&&u.Gap==0)return "只有紧急打赢才够。若没把握或先拿券，先留希望。";
        return p.SaveGap==0||u.SaveGap==0?"这次先存，或换更低价的过渡人选。":"即使先存仍有缺口，另找希望来源或下调目标。";
    }
    // Only a normal hunt on a non-boss floor. No XP is paid for the hunt
    // itself. An operation before the hunt is still a separate source.
    internal static string HuntBudget(int floor,HB.Balance? bill,int level,int xp,bool extended){
        if(!LunchCoach.Black||floor is not (1 or 2 or 4)||extended||level>=CommandForecast.Limit(false)||
           bill is not {Allowed:true,Floor:>0,Short:>0} b||
           Budget(b,After(level,xp,0,false)) is not {} w)return "";
        const string title="若只打通常追猎，经验 +0。";
        if(w.SaveGap>0)return title+$"全留也差 {w.SaveGap} 希望，先找其他来源。";
        return title+(w.SpendCap==0?"本券先不花，留给下张。":$"本券最多花 {w.SpendCap} 希望。");
    }
    internal static string Advice(HB.Balance? bill,Result? after){
        if(bill is not {} b)return "先核对当前希望";
        if(!b.Allowed)return "本券不能动用预留或未结算的希望";
        if(Budget(b,after) is not {} w)return "经验待核";
        var text=$"战后余 {w.Cash}";
        if(b.Floor==0)return text;
        if(w.Gap==0)return text+$"，够留 {b.Floor}";
        if(w.SaveGap>0)return text+$"，差 {w.Gap}，现在不花也差 {w.SaveGap}";
        return text+$"，差 {w.Gap}，本券最多花 {w.SpendCap}";
    }
}

public sealed partial class Shell {
    sealed class BattleTrial {
        internal int Floor,Mode,Cost,Price,Custom,Blade;
        internal bool Separate;
        internal BattleTrial(Run r){
            Floor=r.Floor>=1&&r.Floor<Catalog.Names.Length?r.Floor:0;
            if(LunchCoach.ResetAt(r)==LunchCoach.Window.Used)Mode=4;
        }
    }
    static string AfterBattle(string name,int? amount,int level,int xp,bool extended,HB.Balance? bill){
        var result=BattleExperience.After(level,xp,amount,extended);
        if(result is not {} t)return name+"   ·   经验待核，可切换到手填";
        int need=CommandForecast.Need(t.Level,extended);
        string lv=need>0?$"Lv.{t.Level}  {t.Xp}/{need}":$"Lv.{t.Level} 满级";
        return $"{name}   +{amount} 经验   →   {lv}   ·   希望 +{t.Gain}   ·   "+BattleExperience.Advice(bill,t);
    }
    UIElement BattlePanel(ForecastEdit s,int lv,int xp,int? cash,Action refresh){
        var e=s.Battle;
        var bar=new WrapPanel();
        void Option(string[] labels,int index,Action<int> set,int width){
            bar.Children.Add(MarginOf(Pick(labels[index],labels,i=>{set(i);refresh();},width),M(0,2,6,3)));
        }
        string[] Prices(string k)=>Enumerable.Range(0,13).Select(i=>k+" "+i).ToArray();
        var areas=Catalog.Names.ToArray();areas[0]="选择楼层";
        Option(areas,e.Floor,i=>{e.Floor=i;if(i is <2 or >5&&e.Mode is 2 or 3)e.Mode=0;},139);
        bool challenge=Catalog.Sarkaz&&e.Floor is >=2 and <=5;
        var modes=new[]{"基础经验",Catalog.Sami?"研究 +33.1%":"局外满级","挑战 · 基础","挑战 · 满级","手填经验","满研究＋5%"};
        int[] keys=challenge?new[]{0,1,2,3,4}:Catalog.Sami?new[]{0,1,5,4}:new[]{0,1,4};
        Option(keys.Select(i=>modes[i]).ToArray(),Array.IndexOf(keys,e.Mode),i=>e.Mode=keys[i],146);
        if(e.Mode==5)Option(Enumerable.Range(0,19).Select(i=>i==0?"无断刃":"断刃 "+i+" 级").ToArray(),e.Blade,i=>e.Blade=i,114);
        if(e.Mode==4)Option(Enumerable.Range(0,201).Select(i=>"经验 "+i).ToArray(),e.Custom,i=>e.Custom=i,114);
        Option(Prices("本券花"),e.Cost,i=>e.Cost=i,119);
        Option(Prices("下券留"),e.Price,i=>e.Price=i,119);
        int hard=Math.Clamp(LunchCoach.Read(run).ReserveHope,0,999);
        if(hard>0&&e.Price>0)Option(new[]{"含预留","另加预留"},e.Separate?1:0,i=>e.Separate=i==1,125);
        var aim=e.Price==0?new HB.Aim():new HB.Aim(e.Separate?HB.Horizon.Separate:HB.Horizon.Together,e.Price);
        var bill=HB.Account(cash,hard,e.Cost,aim);
        var body=V(WrapText("下一张券够抓吗   /   先过一战",15,Skin.Accent),bar);
        string rule="仅比较下张券前能打赢的一战。先保生存，未结算的希望不能花。";
        var threshold=BattleExperience.Breakpoint(bill,lv,xp,s.Extended);
        var hunt=e.Mode is 0 or 1?BattleExperience.HuntBudget(e.Floor,bill,lv,xp,s.Extended):"";
        if(hunt!=""){
            var budget=new WrapPanel();
            budget.Children.Add(WrapText(threshold,13,Ink,M(0,0,10)));
            budget.Children.Add(WrapText(hunt,13,Amber));
            body.Children.Add(budget);
        }else if(threshold!="")body.Children.Add(WrapText(threshold,13,Ink));
        var bonus=e.Mode==4?default:BattleExperience.Held(s.Run);
        var compare=BattleExperience.Compare(bonus,e.Floor,e.Mode);
        if(compare!="")body.Children.Add(WrapText(compare,13,Amber,M(0,2,0,2)));
        int? Award(bool elite)=>bonus.Preview(e.Floor,elite,e.Mode,e.Blade);
        if(e.Mode==4){
            body.Children.Add(WrapText(AfterBattle("自定",e.Custom,lv,xp,s.Extended,bill),14,Ink));
            rule="请填本战实际可得经验，已包含加减成。"+rule;
        }else{
            for(int k=0;k<2;k++){
                int? reward=Award(k==1);
                body.Children.Add(WrapText(AfterBattle(k==1?(BattleExperience.Inferred(e.Floor)?"紧急（估）":"紧急"):"普通",reward,lv,xp,s.Extended,bill),14,k==1?Amber:Ink,M(0,2,0,2)));
            }
            var note=BattleExperience.Decision(bill,
                BattleExperience.After(lv,xp,Award(false),s.Extended),
                BattleExperience.After(lv,xp,Award(true),s.Extended));
            if(note!="")body.Children.Add(WrapText(note,13,Skin.Accent,M(0,3,0,0)));
            rule=BattleExperience.Source(e.Floor,e.Mode)+rule+(e.Mode is 2 or 3?"仅限额外经验挑战关。":"仅限常规关。")+"其他加成或特殊战请手填。";
        }
        if(LunchCoach.ResetAt(run)==LunchCoach.Window.Used)rule="已记点墨进度，核实经验减半和新余额。"+rule;
        if(hard>0)rule=$"手动预留 {hard}。"+rule;
        body.Children.Add(WrapText(rule,12,Sub,M(0,4,0,0)));
        return MarginOf(Boxed(body,Skin.Surface,0,10),M(0,0,0,9));
    }
    // Voucher-local only. Never carry an old meter into the next fight.
    UIElement? TicketBattle(HB.Balance? bill,CommandForecast.Meter? meter){
        if(bill is not {Allowed:true} quote||run.Done||LunchCoach.ResetAt(run)==LunchCoach.Window.Used)return null;
        int floor=run.Floor;
        if(BattleExperience.Award(floor,false,false)==null)return null;
        var host=new Border{Margin=M(0,2,0,4),Uid="留希望 · 一战"};
        bool open=meter!=null;int mode=0,blade=0;
        int level=meter?.Level??ManualLevel(),progress=meter?.Xp??-1;
        bool extended=CommandForecast.Extended(level,meter);
        void Draw(){
            var toggle=RecallPill(open?"收起战后预算":"下张券前打一战",()=>{open=!open;Draw();},false,true,28);
            Named(toggle,"留希望 · 一战");
            var options=new WrapPanel();options.Children.Add(toggle);
            var body=V(options);
            host.Child=body;
            if(!open)return;
            int max=CommandForecast.Limit(extended);
            void Opt(string title,IEnumerable<string> texts,Action<int> save,int width)=>
                options.Children.Add(MarginOf(Pick(title,texts,i=>{save(i);Draw();},width),M(3,0,0,3)));
            Opt(level==0?"等级":"Lv. "+level,Enumerable.Range(1,max).Select(n=>"Lv. "+n),i=>{level=i+1;progress=-1;},90);
            int need=CommandForecast.Need(level,extended);
            if(need>0)Opt(progress<0?"经验":progress+" / "+need,Enumerable.Range(0,need).Select(i=>i+" / "+need),i=>progress=i,100);
            string[] variants=Catalog.Sami?new[]{"基础经验","研究 +33.1%","满研究＋5%"}:new[]{"基础经验","局外满级"};
            Opt(variants[mode],variants,i=>mode=i,146);
            int profile=mode==2?5:mode;
            if(profile==5){
                var optionsBlade=Enumerable.Range(0,19).Select(i=>i==0?"无断刃":"断刃 "+i+" 级").ToArray();
                Opt(optionsBlade[blade],optionsBlade,i=>blade=i,114);
            }
            var bonus=BattleExperience.Held(run);
            int? Award(bool urgent)=>bonus.Preview(floor,urgent,profile,blade);
            if(level==max){body.Children.Add(WrapText("已到上限，按当前余额留希望。",12,Sub));return;}
            body.Children.Add(WrapText($"{Catalog.Names[floor]} · 本券若花 {quote.Price}，下步需留 {quote.Floor}。仅比较能打赢的常规关，特殊加减成请到升级希望手填。",12,Sub));
            if(level<=0||progress<0){body.Children.Add(WrapText("核对等级与经验后再试算。",12,Skin.Accent));return;}
            var compare=BattleExperience.Compare(bonus,floor,profile);
            if(compare!="")body.Children.Add(WrapText(compare,12,Amber));
            var source=BattleExperience.Source(floor,profile);
            if(source!="")body.Children.Add(WrapText(source,12,Amber));
            var threshold=BattleExperience.Breakpoint(quote,level,progress,extended);
            if(threshold!="")body.Children.Add(WrapText(threshold,12,Ink));
            var hunt=BattleExperience.HuntBudget(floor,quote,level,progress,extended);
            if(hunt!="")body.Children.Add(WrapText(hunt,12,Amber));
            foreach(bool urgent in new[]{false,true})
                body.Children.Add(WrapText(AfterBattle(urgent?(BattleExperience.Inferred(floor)?"紧急（估）":"紧急"):"普通",Award(urgent),level,progress,extended,quote),12,urgent?Amber:Ink));
            string advice=BattleExperience.Decision(quote,
                BattleExperience.After(level,progress,Award(false),extended),
                BattleExperience.After(level,progress,Award(true),extended));
            if(advice!="")body.Children.Add(WrapText(advice,12,Skin.Accent));
        }
        Draw();return host;
    }
}
