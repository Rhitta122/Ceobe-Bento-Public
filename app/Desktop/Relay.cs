// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    // Ability to relocate is independent of blocking, paying DP or an available tile.
    // A substitute changes mode on the same tile. A token has a different clock.
    internal static bool Mobile(Person p)=>p.ground && p.name!="THRM-EX" &&
        (p.branch=="executor"||p.branch is "agent" or "merchant" && p.tags.Contains("快速复活"));

    internal sealed record ReturnCard(int Base,decimal? Seconds,string Effect,string Note,bool Mobile,bool Caution)
    {
        internal static string Number(decimal seconds)=>seconds.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);
        internal string Timing=>Seconds==null?"基础 "+Base+" 秒 · "+Effect+"待核":
            Effect.Length==0?"基础 "+Base+" 秒":Effect+"单项 "+Base+" → "+Number(Seconds.Value)+" 秒";
        internal string Check(int gap){
            if(!Mobile)return "另留跨线人手";
            if(Seconds is not decimal t)return "重读卡面";
            if(t!=gap&&Math.Abs(t-gap)<1)return (t>gap?"估差 ":"估余 ")+Number(Math.Abs(gap-t))+" 秒 · 临界，核底栏";
            if(t>gap)return "差 "+Number(t-gap)+" 秒";
            return t==gap?"刚到，未留落地时间":"余 "+Number(gap-t)+" 秒";
        }
        internal bool Immediate=>Mobile&&!Caution&&Seconds.HasValue;
        internal bool Room(int gap)=>Immediate&&Seconds is decimal t&&gap-t>=1;
        internal ReturnCard Single(string tag,decimal factor)
        {
            if(!Mobile)return this;
            if(Effect!=""||Seconds==null)
                return this with{Seconds=null,Effect="多项叠加",Caution=true};
            return this with{Seconds=Base*factor,Effect=tag};
        }
    }

    // Situations are local to a single quote. The relic in inventory, an
    // ending target and the current state of a particular card are distinct.
    internal static bool Marshal(string? id)=>id is "ro4_b_6" or "ro4_b_8";
    internal static string ClockCaveat(string? id,EntryCosts held)
    {
        const string lotus="被托生莲座带走时停表，另留一人。";
        const string coffin="黑棺未解会停表，先留人开棺。";
        const string retreat="圣卫铳骑在场时，手动撤退的当次再部署时间翻倍。";
        return id switch{
            "ro4_b_4" or "ro4_b_4_b"=>coffin,
            "ro4_b_4_c" or "ro4_b_4_d"=>coffin+lotus,
            "ro4_b_5_c" or "ro4_b_5_d" or "ro4_duel_b"=>lotus,
            "ro4_b_6"=>retreat,
            "ro4_b_7"=>lotus+"进无忧觉后只看送达名单和新牌面。",
            "ro4_b_8"=>(held.Has("rogue_4_relic_final_10")?"终结的实相 · "+lotus:"若有终结的实相，留意莲座带走的人会停表。")+retreat+
                "落地先封印，等「仅剩的创意」碰到解封再接敌。",
            _=>""
        };
    }

    internal static string? RelayStage(Field f)=>
        f.Prep is {Certain:true,Comparing:true} p && f.Target?.id==p.Stage?p.Stage:
        f.Prep==null?f.Target?.id:null;

    // Printed base and one confirmed multiplier only. No implied potential, levels, modules,
    // team auras, current timer or forced return. Do not use this as a run-state clock.
    internal static ReturnCard? ReturnFor(EntryCosts held,string name,int? slot,int grade)
    {
        if(!People.Value.TryGetValue(name,out var p))return null;
        bool active=Mobile(p),special=BG.Actors[name].job=="特种";
        bool merchant=p.branch=="merchant";
        int t=name switch{
            "THRM-EX"=>200,"贝娜"=>80,"弑君者"=>22,"夜刀" or "焰狐龙梓兰"=>70,
            _=>p.branch switch{"executor"=>18,"agent"=>35,"merchant"=>25,"dollkeeper"=>70,_=>0}
        };
        if(t==0)return null;
        bool unlocked=slot is >0 && slot<=p.skills.Length && p.skills[slot.Value-1].phase<=grade;
        int use=unlocked?slot!.Value:0;
        string specialRule=(name,use) switch{
            ("THRM-EX",_)=>"自爆后空窗很长，不留作轮换。",
            ("夜刀",_)=>"30 级天赋生效后按 40 秒另算，别和麒麟R夜刀混用。",
            ("焰狐龙梓兰",_)=>grade>=1?"精一天赋另减 15 秒。近战格有上次落点限制。":"精一才有再部署天赋，先按高台排。",
            ("双月",_)=>"幻影受击会在原地换替身，换线另找人。",
            ("卡夫卡",_)=>"被动技能期间挡零，落地不能直接接线。",
            ("弑君者",3)=>"三技能期间挡零，另留接敌位。",
            ("麒麟R夜刀",3)=>"三技能先突进，别按落地立刻接线。",
            ("伊内丝",3)=>"三技能首放零费留哨就走并立即刷新。这里看后续撤退。",
            ("乌有",1)=>"低血开技时会停手且不阻挡。",
            ("傀影",_) when grade>=1=>"虚影单独计时，不能当成本体又回场。",
            _ when p.branch=="dollkeeper"=>"替身原地作战，通常挡零。本人撤退后才算换线。",
            _ when !unlocked=>"先核实技能能否立即接敌。",
            _=>"另看落地能否接敌。"
        };
        if(merchant)specialRule="基础每 3 秒耗 3 费，缺费撤离，撤退不退费。"+(use==1&&name=="乌有"?specialRule:"另核模组。");
        bool caution=merchant||!unlocked||name=="卡夫卡"||use==3&&name is "伊内丝" or "麒麟R夜刀" or "弑君者";
        if(!active)return new(t,t,"",specialRule,false,true);
        var effects=new List<(string tag,decimal? rate)>();
        void Add(string id,string label,decimal? rate=null){
            if(held.Has("rogue_"+Theme+"_relic_"+id))effects.Add((label,rate));
        }
        if(special){
            Add(Theme switch{3=>"legacy_131",4=>"legacy_127",5=>"legacy_70",_=>"legacy_77"},"可视静谧",0.65m);
            if(Theme==6)Add("assign_7","新典训归属");
        }
        switch(Theme){
        case 6:
            Add("artifact_6","垂降劫掠装置",0.5m);
            Add("final_8","祭日之契",1.5m);
            break;
        case 5:
            Add("speg_1","伺烛身份与层数");
            Add("explore_7","子武剑层数");
            Add("legacy_85","在场医疗人数");
            break;
        case 3:
            Add("book_9","在场医疗人数");
            Add("fight_9","随机变化");
            break;
        }
        // A random reset after a leak never becomes a budgeted shortcut.
        string source=effects.Count switch{0=>"",1=>effects[0].tag,_=>"多项叠加"};
        decimal? duration=effects.Count switch{0=>t,1=>effects[0].rate*t,_=>null};
        return new(t,duration,source,specialRule,true,caution);
    }

    internal static string ReliefCue(Run r,Field f,Pursuit p)
    {
        if(!p.Certain||!p.Comparing||p.State!=""||r.Done||VerifyFirst(r)||ChainLocked(r))return "";
        if(p.Stage is "ro5_b_10" or "ro5_b_10_b"){
            if(f.Active.Contains("艾丝黛尔")&&BG.Rank(r,"艾丝黛尔")>=1&&!p.Excluded.Contains(BG.Identity("艾丝黛尔"))&&
                f.Plan.Skills.TryGetValue(BG.Identity("艾丝黛尔"),out var est)&&est.Slot==1)
                return "艾丝黛尔一技能可试接火。周围八格有敌人倒下才触发天赋回复，另核承伤和溯律目标。";
            return "";
        }
        string caveat=ClockCaveat(p.Stage,EntryCosts.For(r));
        int i=Array.IndexOf(p.Match.Posts,Role.Relief);
        if(i<0)return caveat;
        string id=p.Line.Hands[i];
        if(id.Length==0){
            bool sameTile=f.Active.Any(n=>People.Value.TryGetValue(n,out var q)&&q.branch=="dollkeeper"&&
                f.Plan.Skills.ContainsKey(BG.Identity(n))&&!p.Excluded.Contains(BG.Identity(n)));
            return caveat+(sameTile?"替身留在原格。跨线再留一人，先看处决者或情报官。":"");
        }
        if(!f.Plan.Skills.TryGetValue(id,out var chosen)||p.Excluded.Contains(id))return "";
        string name=HorizonName(f,id);
        var card=ReturnFor(EntryCosts.For(r),name,chosen.Slot,BG.Rank(r,name));
        return caveat+(card==null?"":name+"换线 · "+card.Timing+"。"+card.Note);
    }

    // Only recommend within the named assignment already established by the main
    // solver. A transfer that frees a different person must not use this card's time.
    internal static string BeforeWave(Run r,Field f,Slate draw,EntryCosts held,
                                      SeatVerdict? menu,HopeBudget.Aim aim,int gap)=>
        CheckReturn(r,f,draw,held,menu,aim,gap,false,false);

    internal static string CheckReturn(Run r,Field f,Slate draw,EntryCosts held,
                                      SeatVerdict? menu,HopeBudget.Aim aim,int gap,bool useDebate,bool doubled)
    {
        if(r.Done||VerifyFirst(r)||ChainLocked(r)||f.TeamOnly||f.Plan.Limited||draw.Hire!=null||
            !aim.Valid||aim.Here!=null||f.Prep is not {Certain:true,CanGuide:true,Gap:Role.Relief} p||
            f.Target?.id!=p.Stage||f.Risk>=2||Life(r) is not >3||Hope(r)==null||
            gap is <1 or >120||draw.Skipped.Length!=0||draw.Options.Any(q=>q.Fits&&!q.Quoted)||
            SwapFirst(r,f,p)!="")return "";
        if((useDebate&&!Catalog.Sami)||(doubled&&!Marshal(p.Stage))||useDebate&&doubled)return "";
        int floor=aim.Floor(Math.Clamp(Read(r).ReserveHope,0,999));
        int first=Array.IndexOf(p.Match.Posts,Role.Relief);
        if(first<0||p.Line.Hands[first]!="")return "";
        var options=new List<(Quote Offer,ReturnCard Card,int Left,string Out)>();
        foreach(var q in draw.Options){
            if(!q.Spend||q.Verb=="应急"||q.Mechanism!=""||q.Own||!q.Fits||!q.Result.Bid.Eligible||
                !q.Result.Bid.CanField||!q.Quoted||q.Price is not int cost||cost<0||
                q.Result.Left is not int left||left<floor||q.Result.Limited||q.Result.Loses.Length>0||
                q.Impact?.Effect?.LostSurvival==true||OneBattle(r,q.Name))continue;
            string away="";
            int? skill=q.Result.Slot;
            string id=q.Result.Bid.Member.Id;
            if(FullBench(f,q)){
                if(menu?.For(q) is not {} bid||bid.Takes!=Role.Relief||bid.Move.VerifyLoss||
                    bid.Review!=0||bid.Move.Safety!=0||bid.Move.Hands[first]!=id||
                    bid.Move.Thinner.Length!=0||bid.Move.Slot!=skill)continue;
                away=bid.Move.Out;
            }else{
                if(menu!=null||q.Counter is not {Clean:true,NewPost:Role.Relief} why||
                    why.Cover.Hands[first]!=id||q.Proposed is not {} next||
                    !next.Skills.TryGetValue(id,out var move)||move.Slot!=skill)continue;
            }
            if(ReturnFor(held,q.Name,skill,q.Grade) is {Mobile:true,Seconds:not null} card)
                options.Add((q,useDebate?card.Single("本格辩论",0.7m):doubled?card.Single("手撤",2m):card,left,away));
        }
        if(options.Count==0)return "";
        var good=options.Where(x=>x.Card.Room(gap))
            .OrderBy(x=>x.Offer.Price).ThenBy(x=>x.Card.Seconds).FirstOrDefault();
        if(good.Offer==null)
            return "已核人选还要看冷却、落地技能或续费。急用先留另一人。";
        var chosen=good.Offer;
        string swap=good.Out==""?"":"，试换下"+good.Out;
        string condition=good.Card.Effect==""?"":good.Card.Effect+"单项 · ";
        string need=p.Stage switch{
            "ro4_b_4" or "ro4_b_4_b"=>"开棺后",
            "ro4_b_4_c" or "ro4_b_4_d"=>"未被莲座带走且开棺后",
            "ro4_b_8"=>doubled?"未被莲座带走且能解封，手撤后":"未被莲座带走、能解封且手撤未翻倍，撤退后",
            _=>""
        };
        string when=need.Length>0?need+"能正常倒数 "+gap+" 秒才":"";
        string safety=when.Length>0?"未确认前另留一人。":"另看能否站稳。";
        return "只补换线，"+when+"可先核 "+chosen.Name+"  ·  "+condition+good.Card.Check(gap)+
            "，花 "+chosen.Price+" 余 "+good.Left+" 希望"+swap+"。"+safety;
    }

    internal static string RelayDifference(EntryCosts held,SeatBid top,SeatBid other)
    {
        if(top.Takes!=Role.Relief||other.Takes!=Role.Relief)return "";
        ReturnCard? Clock(SeatBid b)=>ReturnFor(held,b.Offer.Name,b.Move.Slot,b.Offer.Grade);
        var a=Clock(top);var b=Clock(other);
        if(a?.Seconds is not decimal hi||b?.Seconds is not decimal lo)return "轮换时间待核";
        if(lo>hi)return other.Offer.Name+"试算慢 "+ReturnCard.Number(lo-hi)+" 秒，先核下一波";
        if(!b.Immediate)return other.Offer.Name+"需另核技能和持续费用";
        return "";
    }
}
