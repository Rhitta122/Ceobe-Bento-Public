// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using static Bento.Strategy.TeamRelics;

namespace Bento.Strategy;

// One run, one pick. Never write to inventory, the active team, or the goal.
// Recompute with the actual price before comparing a shop offer.
public static class RelicLadder
{
    internal const string Mechanist="机械师";
    internal const string EngineCheck="核对机械师精通。若奖励为标准引擎（邻接八格）或结构性原理（任意节点），只按实收的一件算。装载后再查余次和行动力。";
    public enum Band { T0,T1,T2,T3,Check,Risk,Blocked }
    public sealed record Line(Pick Pick,Band Grade,string Reason,decimal Order)
    {
        public bool ProjectedGrowth {get;init;}
        public bool GoalReview {get;init;}
        public bool Synergy {get;init;}
        // Already included in Order. Future, unowned partners never contribute points.
        public decimal ComboBonus {get;init;}
        public string FollowUp {get;init;}="";
        public bool Rescue {get;init;}
        internal bool Minor {get;init;}
        internal bool Promotion {get;init;}
        internal bool Inspect {get;init;}
        public string Label=>Grade switch{
            Band.Check=>"待核", Band.Risk=>"风险", Band.Blocked=>"暂缓", _=>Grade.ToString()
        };
    }

    // Fitted on abstract within-priority pairs with equal per-person strength.
    // This is only a tie-break. It is neither a damage estimate nor a probability.
    internal static decimal Tie(int core,int others,int price,int budget)
        =>2m*core+others-(price<=0?0:3.75m*price/Math.Max(1,budget));

    // Median effect per item, then per theme. Keep different units separate.
    // Use the strongest relevant term once per person, with diminishing returns.
    // Other confirmed channels keep the original one-person weight.
    // First activation only. No guess at mastery, charges, talents or actual timing.
    static (decimal lo,decimal hi)? Opening(Growth? model,int? selected,decimal add)
    {
        if(model?.Skills==null)return null;
        int slot=selected??(model.Skills.Length==1?1:0);
        if(slot<1||slot>model.Skills.Length)return null;
        var m=model.Skills[slot-1];
        if(m?.Prices is not {Length:>0}||m.Type is not
            ("INCREASE_WITH_TIME" or "INCREASE_WHEN_ATTACK" or "INCREASE_WHEN_TAKEN_DAMAGE"))return null;
        if(m.Prices.Any(x=>x==null||x.Length<2||x[0]<0||x[1]<=0||x[0]>x[1]))return null;
        var gaps=m.Prices.Select(x=>Math.Min(add,x[1]-x[0])).ToArray();
        return (gaps.Min(),gaps.Max());
    }
    static (decimal adjustment,bool small,string detail,bool uncertain) Strength(RelicShelf shelf,Pick p,
        IReadOnlyDictionary<string,Growth>? models)
    {
        var offer=p.Entry.Candidate;
        var basis=shelf.Scene.With(shelf.Held.Append(offer)) with{Coins=p.Remaining};
        bool small=true;
        decimal change=0;
        string detail="";
        foreach(var link in p.People.Where(x=>x.Contributes).OrderByDescending(x=>x.Place=="主力")){
            var actor=shelf.Roster.First(x=>x.Name==link.Name);
            var who=shelf.Find(link.Name);
            var local=basis with{Skill=shelf.Slot(link.Name)};
            var e=RelicEffect.Resolve(offer,who,local);
            decimal r=0;
            bool unknown=false;
            string description=e.Value;
            foreach(var t in e.Terms){
                decimal scale=t.Key switch{
                    Stat.Attack=>8.5m,Stat.Defence=>7.75m,Stat.Hp=>7.75m,
                    Stat.Speed=>6m,Stat.StartSp=>9.5m,_=>0
                };
                if(scale==0){unknown=true;continue;}
                if(t.Key is Stat.Attack or Stat.Speed && (actor.Work&Damage)==0)continue;
                if(t.Key is Stat.Hp or Stat.Defence && (actor.Work&Defence)==0)continue;
                decimal amount=t.Value;
                if(t.Key==Stat.Speed&&link.SpeedGain is decimal net&&amount>net)
                    amount=Math.Max(0,net);
                if(t.Key==Stat.Attack&&link.RelativeAttack is decimal relative&&amount>relative)
                    amount=relative;
                if(amount<t.Value&&amount>=0)
                    description+="，本次"+(t.Key==Stat.Speed?"净增攻速 "+Delta.Sign(amount):"相对原攻击同区 "+Delta.Sign(amount)+"%");
                if(t.Key==Stat.StartSp&&amount>0){
                    var m=models?.GetValueOrDefault(link.Name);
                    var span=Opening(m,local.Skill,amount);
                    if(span==null||m?.Job!=who.Job||span.Value.lo==0||
                        RelicMath.Apply(shelf.Held,who,local).Any(x=>x.Amount(Stat.SkillCost)!=0||x.Amount(Stat.StartSp)!=0))
                        return (0,false,link.Name+" 的技能、首动缺口或已持有技力效果待核",true);
                    var (lo,hi)=span.Value;
                    amount=lo;
                    description+="，基础首动可用 "+Delta.Fmt(lo)+(hi==lo?"":"–"+Delta.Fmt(hi))+" 点";
                }
                if(amount>0)r=Math.Max(r,amount/scale);
            }
            if(detail.Length==0&&description.Length>0)detail=" · "+link.Name+" "+description;
            if(unknown||r==0)r=Math.Max(r,1m);
            small&=r<0.5m;
            change+=(link.Place=="主力"?2m:1m)*(r-1m)/(1m+r);
        }
        return (change,small,detail,false);
    }

    static Line Assess(RelicShelf shelf,Pick p,int? hopeGap,IReadOnlyDictionary<string,Growth>? models)
    {
        var entry=p.Entry;
        var i=entry.Candidate.Item;
        int cost=entry.Price??0;
        int budget=Math.Max(0,(shelf.Scene.Coins??0)-shelf.Reserve);
        Line As(Band grade,string? why=null,decimal score=0)=>new(p,grade,why??p.Why,score);
        if(p.Priority==Tier.Blocked)return As(Band.Blocked);
        if(p.Priority==Tier.Risk)return As(Band.Risk);
        if(shelf.Missing.Length!=0)return As(Band.Check,"先核对背包中未匹配的藏品");
        if(TeamRelics.Tool(i))return As(Band.Check);
        if(p.Priority==Tier.Goal)return As(Band.T0,"已手动标记为本局结局前置");
        if(cost>0){
            var notices=new List<string>();
            RelicEconomy.GoldBands(shelf.Held,shelf.Scene.Coins,p.Remaining,notices);
            if(notices.Count!=0&&p.Remaining<shelf.Scene.Coins)return As(Band.Check,"付款会跨过已有攻速藏品的档位，先核对净收益");
        }
        if(p.Priority is Tier.Survival or Tier.Finish)return As(Band.T0);
        // This is a single promotion, never a whole-class stat bonus or a refund.
        string job=MarketMargin.Book(i);
        var card=MarketMargin.Admin(i);
        if((job!=""||card!=null)&&shelf.Item(i.Id)==i&&!shelf.Has(i)){
            var eligible=shelf.Roster.Where(a=>!a.Away&&a.UpgradeJob!=""&&shelf.Find(a.Name).Job==a.UpgradeJob&&
                (card!=null||a.UpgradeJob==job)&&
                shelf.Find(a.Name).Stars>=4&&a.UpgradeRank==1).ToArray();
            var current=eligible.Where(a=>a.Lineup).ToArray();
            if(entry.Candidate.Stacks!=null||entry.Candidate.Owners?.Length>0||!entry.Confirmed)
                return As(Band.Check,"先核对"+(card!=null?"权限卡":"典训")+"的领取状态，不重复计进阶");
            string names=string.Join("、",current.Take(3).Select(a=>a.Name));
            if(current.Length==0){
                if(eligible.Length>0)return As(Band.Check,eligible[0].Name+" 为精一，先确认本战编队。未列入当前战力");
                return As(Band.Check,"未核到可进阶的出战精一，先核对职业、精英阶段与临时状态");
            }
            var note="先核对进阶页 · "+names+(current.Length>3?"等":"")+
                (current.Length>1?" 只选一人":" 若可选")+"，精一 → 精二，消耗 0 希望。人数不变"+
                (i.Theme==6?"，附加效果只给实际进阶者":"");
            if(card is {} reward)
                note+="。按当前品级"+(reward.Gold==0?"不返锭":"另得 "+reward.Gold+" 锭")+
                    (reward.Hope>0?"、希望 +1":"，卡本身不加希望")+"，先付足标价。";
            if(i.Theme==6&&current.Any(a=>a.Name==Mechanist))
                note+="　仅选机械师时，"+EngineCheck;
            return As(Band.T2,note) with{Promotion=true};
        }
        if(p.Priority is Tier.Focus or Tier.Core or Tier.Useful){
            if(p.Coverage==0||!p.People.Any(h=>h.Contributes&&h.Place is "主力" or "出战"))
                return As(Band.Check,"先确认实际出战与技能");
            decimal tie=Tie(p.CoreCount,p.Coverage-p.CoreCount,cost,budget);
            var power=Strength(shelf,p,models);
            if(power.uncertain)return As(Band.Check,power.detail);
            string reason=power.small?"面板增幅较小，另看附带效果":p.Why;
            if(cost>0)reason+=" · 占可用预算 "+decimal.Ceiling(cost*100m/Math.Max(1,budget))+"%";
            return As(p.Priority==Tier.Useful||power.small?Band.T2:Band.T1,
                reason+power.detail,tie+power.adjustment) with{Minor=power.small};
        }
        if(p.Priority is Tier.Projected or Tier.ProjectedCore or Tier.ProjectedFocus)return As(Band.Check);
        if(i.Initial||i.Parts.Length==0||i.Grant>0||i.Tool||i.Career)
            return As(Band.Check,"核对触发、领取对象或使用时机");
        var gain=RelicEconomy.Read(i);
        if(gain!=null){
            if(p.People.Length>0)
                return As(Band.Check,"复合效果，先核对资源及原有藏品的变化");
            string life="";
            if(gain.Hp>0||gain.Cap>0){
                var hp=shelf.Scene.Hearts;var cap=shelf.Scene.Ceiling;
                if(RelicEconomy.Life(hp,cap,gain.Cap,gain.Hp) is {} x){
                    life=$"目标生命 {hp}/{cap} → {x.Current}/{x.Limit}"+
                        (gain.Cap>0?$"，上限和当前各 +{gain.Cap}":"")+
                        (gain.Hp>0?$"，实际回复 {x.Restored}":"");
                    if(hp==1&&x.Current>1)return As(Band.T1,life+(gain.Hope>0?$"，希望 +{gain.Hope}":""));
                    if(gain.Hope==0)return x.Current==hp?As(Band.Check,"目标生命已满，先看是否有溢出转化"):
                        As(Band.T2,life);
                }else if(gain.Hope==0)return As(Band.Check,"目标生命与上限待核");
                else life="目标生命与上限待核";
            }
            if(gain.Hope>0){
                bool meets=hopeGap.HasValue&&gain.Hope>=hopeGap.Value;
                return As(meets?Band.T1:Band.T2,
                    "希望 +"+gain.Hope+(meets?"，够补这次招募缺口":
                    hopeGap.HasValue?"，仍差 "+(hopeGap.Value-gain.Hope):"，结合下一张券决定")+(life==""?"":"。"+life),
                    gain.Hope);
            }
            if(gain.Gold>0&&i.Parts.Length==1){
                int net=gain.Gold-cost;
                return As(net>0?Band.T2:Band.T3,net>0?"扣除标价后净得 "+net+" 锭":"标价抵消了源石锭收益");
            }
            if(gain.Shields>0)return As(Band.T2,"护盾 +"+gain.Shields+"，与实际生命分开算");
            if(gain.Deployment>0||gain.Slots>0)return As(Band.Check,gain.Deployment>0?
                "同时部署位 +"+gain.Deployment+"，看能否多放一人":"编队位 +"+gain.Slots+"，不增加同时部署人数");
            return As(Band.Check,"结合当前路线和主题资源决定");
        }
        if(p.Priority==Tier.Bench)return As(Band.T3);
        if(p.Priority==Tier.Unmatched&&i.Actors&&!i.Gear&&!i.Foe&&!i.OnlyFlow&&
           shelf.Scene.Team is {Length:>0} team&&team.All(a=>ActorSpec.Roles.Skip(1).Contains(a.Job)))
            return As(Band.T3,"当前出战阵容未匹配，不为它强行改队");
        return As(Band.Check,p.Priority==Tier.Unmatched?"作用对象或触发条件待核":p.Why);
    }

    static Line CorrectForm(Line line,RelicShelf shelf)
    {
        if(line.Grade==Band.Blocked)return line;
        if(!shelf.Roster.Any(a=>a.Name=="阿米娅"&&a.Lineup&&!a.Away)||shelf.Find("阿米娅").Job!="caster")return line;
        var item=line.Pick.Entry.Candidate.Item;
        if(!item.Parts.Any(p=>p.S("selector.profession")=="caster")&&
           !(line.Promotion&&MarketMargin.Book(item)=="caster"))return line;
        var why=line.Reason+"。阿米娅按术师计算，若是近卫或医疗，请先在阵容切换职业";
        return line with{Reason=why};
    }

    // Compare confirmed, ordinary Blackflow drops only. A full catalog,
    // a shop quote or a pending/goal offer must keep its original advice.
    static RelicEconomy.Delta? PlainHope(RelicShelf shelf,Line row)
    {
        var offer=row.Pick.Entry;
        var item=offer.Candidate.Item;
        if(shelf.Scene.Theme!=6||item.Theme!=6||shelf.Item(item.Id)!=item||shelf.Has(item)||
           !offer.Confirmed||offer.RequiredForGoal||offer.Price!=0||row.Pick.Priority!=Tier.Check||
           row.Rescue||row.GoalReview||row.Synergy||row.Inspect||row.ProjectedGrowth||
           row.Grade is not (Band.T1 or Band.T2))return null;
        return RelicEconomy.Read(item) is {Hope:>0,Gold:0,Hp:0,Cap:0,Shields:0,Vision:0,Weight:0,Purify:0} d&&
            row.Order==d.Hope?d:null;
    }

    // Only give precedence to a strict superset at identical hope. A
    // squad slot never counts as a deployment slot, or vice versa.
    static Line[] FreeTies(RelicShelf shelf,Line[] rows)
    {
        if(rows.Length is <2 or >12||shelf.Scene.Theme!=6||shelf.Missing.Length!=0||
           rows.Select(r=>r.Pick.Entry.Candidate.Item.Id).Distinct().Count()!=rows.Length)return rows;
        var gains=rows.Select(r=>PlainHope(shelf,r)).ToArray();
        if(gains.Any(d=>d==null))return rows;
        foreach(var g in Enumerable.Range(0,rows.Length).GroupBy(i=>(rows[i].Grade,rows[i].Order))){
            var ix=g.ToArray();
            if(ix.Length<2)continue;
            int winner=Array.FindIndex(ix,i=>ix.All(j=>i==j||
                gains[i]!.Slots>=gains[j]!.Slots&&gains[i]!.Deployment>=gains[j]!.Deployment&&
                (gains[i]!.Slots>gains[j]!.Slots||gains[i]!.Deployment>gains[j]!.Deployment)));
            if(winner<=0)continue;
            var best=rows[ix[winner]];
            for(int k=winner;k>0;k--)rows[ix[k]]=rows[ix[k-1]];
            rows[ix[0]]=best;
        }
        return rows;
    }

    internal static string FreeChoice(RelicShelf shelf,Line[] rows,int? gap)
    {
        if(rows.Length!=2||shelf.Missing.Length!=0||gap is <=0 or >999||
           PlainHope(shelf,rows[0]) is not {} a||PlainHope(shelf,rows[1]) is not {} b)return "";
        var first=rows[0].Pick.Entry.Candidate.Item;
        var second=rows[1].Pick.Entry.Candidate.Item;
        if(first.Id==second.Id||a.Hope<b.Hope)return "";
        const string stop="先核券价，到账后再招。";
        if(a.Hope==b.Hope){
            if(a.Slots==b.Slots&&a.Deployment==b.Deployment)return "";
            string opening=$"若只能选一件，每件都给 {a.Hope} 希望。";
            if(gap>a.Hope)opening+=$"选任一件仍差 {gap-a.Hope} 希望。";
            if(a.Slots>=b.Slots&&a.Deployment>=b.Deployment)
                return opening+$"{first.Name}还能多给"+(a.Slots>b.Slots?$" {a.Slots-b.Slots} 个编队位":"")+
                    (a.Slots>b.Slots&&a.Deployment>b.Deployment?"和":"")+(a.Deployment>b.Deployment?$" {a.Deployment-b.Deployment} 个同时部署位":"")+"，能用上就先看它。"+stop;
            if(a.Slots<=b.Slots&&a.Deployment<=b.Deployment)return "";
            return opening+$"关键替补带不进队就看{(a.Slots>b.Slots?first:second).Name}，同场少一人就看{(a.Deployment>b.Deployment?first:second).Name}。"+stop;
        }
        if(a.Slots!=0||a.Deployment!=0||b.Slots+b.Deployment==0)return "";
        string extra=$"{first.Name}多给 {a.Hope-b.Hope} 希望";
        string seats=b.Slots>0&&b.Deployment>0?"带上关键替补，或让关键干员同时在场":b.Slots>0?"带上关键替补":"让关键干员同时在场";
        string lead="若只能选一件，";
        if(gap==null)return lead+$"{extra}。若能靠{second.Name}{seats}，可优先看它。缺口按券价加额外预留，再减现有希望。"+stop;
        if(gap<=b.Hope)return lead+$"两件都能补足。若{second.Name}能帮你{seats}，先看它。还要连招时，{extra}。"+stop;
        if(gap<=a.Hope)return lead+$"补足缺口要选{first.Name}。选{second.Name}仍差 {gap-b.Hope} 希望。"+stop;
        return lead+$"两件都不够。选{first.Name}仍差 {gap-a.Hope}，选{second.Name}仍差 {gap-b.Hope}。看更便宜的替代，或暂时不招。";
    }

    // A manually stated shortage is for one ticket. Compare only adjacent
    // like-for-like rows. Never move a choice past life, seats or goal advice.
    static void ForThisTicket(RelicShelf shelf,Line[] rows,int gap)
    {
        if(rows.Length is <2 or >12||shelf.Scene.Theme!=6||shelf.Scene.Coins is not int coins||
           shelf.Missing.Length!=0||rows.Select(r=>r.Pick.Entry.Candidate.Item.Id).Distinct().Count()!=rows.Length)return;
        bool Eligible(Line row,out RelicEconomy.Delta d)
        {
            var p=row.Pick;
            var e=p.Entry;
            var b=e.Candidate.Item;
            d=RelicEconomy.Read(b)!;
            return b.Theme==6&&b==shelf.Item(b.Id)&&!shelf.Has(b)&&b.Grant==0&&!e.RequiredForGoal&&
                e.Candidate.Stacks==null&&e.Candidate.Owners?.Length is not >0&&e.Confirmed&&
                e.Price is int price&&price>=0&&price<=coins-shelf.Reserve&&p.Remaining==coins-price&&
                row.Grade==Band.T1&&p.Priority==Tier.Check&&p.People.Length==0&&
                !row.Rescue&&!row.Synergy&&!row.Inspect&&!row.GoalReview&&!row.ProjectedGrowth&&
                d is {Hope:>0,Gold:0,Hp:0,Shields:0,Vision:0,Weight:0,Purify:0}&&
                d.Hope>=gap&&row.Order==d.Hope&&(d.Cap==0||RelicMargin.Flask(b)>0);
        }
        // Check the entire quote. A partial comparison could bury a free choice
        // or a cheaper item that also solves a squad or deployment limit.
        int start=-1,best=-1,low=int.MaxValue;
        bool mixed=false;
        for(int i=0;i<rows.Length;i++){
            var row=rows[i];
            if(!Eligible(row,out var reward)){
                if(reward!=null&&reward.Hope>=gap)return;
                continue;
            }
            bool seat=reward.Slots>0||reward.Deployment>0;
            if(start<0){
                if(seat||reward.Cap>0)return;
                start=i;
            }
            int price=row.Pick.Entry.Price!.Value;
            if(price<low){best=i;low=price;}
            mixed|=seat||price==0;
        }
        if(start<0||best==start)return;
        var first=rows[start];
        var offer=first.Pick.Entry;
        var pick=rows[best];
        string other=pick.Pick.Entry.Candidate.Item.Name;
        if(mixed){
            string note=low==0?$"若{other}确为 0 锭，已够补这张券，不必另花钱。":
                $"{other}花 {low} 锭也够补这张券，先核对携带和部署需求。";
            rows[start]=first with{Reason=first.Reason+"。"+note};
            return;
        }
        for(int j=start;j<best;j++)
            if(!Eligible(rows[j],out var prior)||prior.Cap>0)return;
        int high=offer.Price!.Value;
        string name=offer.Candidate.Item.Name;
        string why=$"只补本券，比{name}少花 {high-low} 锭。";
        if(first.Order>pick.Order)why+=$"若要连招，{name}多给 {first.Order-pick.Order} 希望。";
        Array.Copy(rows,start,rows,start+1,best-start);
        rows[start]=pick with{Reason=pick.Reason+"。"+why};
    }

    public static Line[] Rank(RelicShelf shelf,Offer[] options,int? hopeGap=null,Growth[]? growth=null,RelicOutlook? plan=null)
        =>RankSelection(shelf,options,hopeGap,growth,plan,true);

    // A zero sticker price is still a shop quote. Preserve it in the budget
    // without promoting it via the mutually exclusive drop tie-break.
    internal static Line[] RankSelection(RelicShelf shelf,Offer[] options,int? hopeGap,Growth[]? growth,RelicOutlook? plan,bool dropsOnly)
    {
        if(hopeGap is <=0 or >999)throw new ArgumentOutOfRangeException(nameof(hopeGap));
        plan??=RelicOutlook.Empty(shelf.Scene.Theme);
        if(plan.Theme!=shelf.Scene.Theme||plan.Floor is <0 or >10||plan.Elites is <0 or >6||plan.Needs==null)
            throw new ArgumentException("请核对主题、区域和预计紧急数");
        var models=growth?.GroupBy(x=>x.Name).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.First());
        // A repeated paid entry within one quote is not a second purchase.
        // Match the reader's ambiguity policy, even for two identical OCR results.
        // Different frames and price-free catalogs do not share this state.
        if(options.Any(o=>o.Price>0)){
            var repeated=options.GroupBy(o=>o.Candidate.Item.Id)
                .Where(g=>g.Skip(1).Any()&&g.Any(o=>o.Price>0)).Select(g=>g.Key).ToHashSet();
            if(repeated.Count!=0)options=options.Select(o=>repeated.Contains(o.Candidate.Item.Id)?
                o with{Price=null,Confirmed=false}:o).ToArray();
        }
        // A complete free catalogue is grouped by grade. In a specific drop
        // or quote, show a checkable match before items with no recipient.
        bool compare=options.Any(o=>o.Price!=0||o.RequiredForGoal||!o.Confirmed);
        if(!compare){
            var listed=options.Select(o=>o.Candidate.Item.Id).ToHashSet(StringComparer.Ordinal);
            compare=shelf.Catalog.Any(b=>!b.Initial&&!listed.Contains(b.Id)&&!shelf.Has(b));
        }
        var pairs=compare?RelicPair.For(shelf,options,hopeGap,plan):null;
        var ranked=shelf.Choose(options).Select(p=>Assess(shelf,p,hopeGap,models))
            .Select(x=>FieldLinks.ForOffer(ExpeditionAdvice.Apply(x,shelf,plan),shelf,models))
            .Select(x=>CorrectForm(FieldLinks.Opportunity(x,shelf,hopeGap),shelf))
            .Select(x=>pairs?.Explain(x)??x)
            .OrderBy(x=>x.Grade==Band.T0?0:x.Rescue?1:x.GoalReview?2:3)
            .ThenBy(x=>compare&&x.Inspect&&x.Grade==Band.Check?5:2*(int)x.Grade).ThenByDescending(x=>x.GoalReview)
            .ThenBy(x=>x.Pick.Priority).ThenByDescending(x=>x.Synergy).ThenByDescending(x=>x.Order)
            .ThenByDescending(x=>x.Pick.Priority==Tier.Check&&x.Grade is Band.T1 or Band.T2?
                (RelicEconomy.Read(x.Pick.Entry.Candidate.Item)?.Gold??0)-(x.Pick.Entry.Price??0):0)
            .ThenBy(x=>x.Pick.Entry.Price).ThenBy(x=>x.Pick.Entry.Candidate.Item.Id,StringComparer.Ordinal)
            .ToArray();
        if(hopeGap is int gap&&compare)ForThisTicket(shelf,ranked,gap);
        if(!compare||!dropsOnly)return ranked;
        ranked=FreeTies(shelf,ranked);
        if(DecisionReview.On(shelf.Scene.Theme,DecisionReview.Task.Reward)){
            bool distinctInput=hopeGap==null&&options.Length is >=2 and <=12&&
                options.All(x=>x.Confirmed&&x.Price==0&&!x.RequiredForGoal)&&
                options.Select(x=>x.Candidate.Item.Id).Distinct().Count()==options.Length;
            DecisionReview.Drop(shelf,plan,ranked,distinctInput&&options.Length==ranked.Length);
        }
        return ranked;
    }

    public static Line[] Catalog(RelicShelf shelf,int? hopeGap=null,Growth[]? growth=null,RelicOutlook? plan=null)
        =>Rank(shelf,shelf.Catalog.Where(i=>!shelf.Has(i)&&!i.Initial)
            .Select(i=>new Offer(new Owned(i))).ToArray(),hopeGap,growth,plan);
}
