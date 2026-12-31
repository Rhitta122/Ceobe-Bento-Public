// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Line=Bento.Strategy.RelicLadder.Line;
using Band=Bento.Strategy.RelicLadder.Band;
using MB=Bento.Strategy.MerchantBudget;
using MM=Bento.Strategy.MarketMargin;
namespace Bento.Strategy;

// A snapshot of one shelf. The first pick is the only step to consider now.
// The second pick is conditional on a new balance, actual rewards and remaining stock.
// Alternatives start at the same opening balance. Deposits, sales and withdrawals
// never expand the set of purchases, and no value is placed on unobserved stock.
internal static class ShopChoice
{
    internal sealed record Decision(Line? First,Line? Second,int Price,int? Remaining,int Keep,int Gain,
        int? InvestLeft,int? RollPocket,int? RollTickets,string Reason,string Detail,string Switch,
        string Refresh,string Deposit,string Leave)
    {
        internal bool VoucherReview {get;init;}
        internal string[] CoFirst {get;init;}=Array.Empty<string>();
        internal bool Shared=>CoFirst.Length>1;
        internal bool Includes(Line line)=>First==line||Shared&&CoFirst.Contains(Item(line).Name);
    }
    internal sealed record Basket(Line A,Line? B,int Cost,int Hope);
    static Benefit Item(Line l)=>l.Pick.Entry.Candidate.Item;
    static int Price(Line l)=>l.Pick.Entry.Price!.Value;
    static string Who(Line l)=>string.Join("、",l.Pick.People.Where(x=>x.Contributes&&x.Place is "主力" or "出战")
        .Select(x=>x.Name).Distinct().Take(3));
    static bool Party(Line l){
        if(l.Grade!=Band.T2||!l.Pick.Entry.Confirmed||l.Rescue||l.GoalReview||l.Minor||
           l.Promotion||l.ProjectedGrowth||l.Inspect||!DirectOnly(l))return false;
        var d=RelicEconomy.Read(Item(l));
        return d is {Gold:0,Hp:0,Slots:0,Deployment:0,Vision:0,Weight:0,Purify:0}
            &&d.Shields>=0&&d.Cap>=0&&d.Hope>=0&&(d.Shields>0||d.Cap>0||d.Hope>0);
    }
    static bool Urgent(Line l)=>l.Rescue||l.Grade==Band.T0;
    static bool DirectOnly(Line l)=>l.Pick.Entry.Candidate is {Stacks:null}
        &&MM.Known(Item(l))&&Item(l).Grant==0&&Item(l).Name!="坎诺特印记"
        &&!Item(l).Parts.Any(p=>p.key is "immediate_cost" or "count_a_to_b" or "item_cover_set");
    // A grade describes the whole effect. For a confirmed shortage we may still
    // isolate unconditional hope if every other part is a verified positive modifier.
    // Never project damage, refresh stock, the next fight's cap or a recipient.
    internal static bool HopeOnly(Line line)
    {
        var b=Item(line);
        if(line.Grade is not (Band.Check or Band.T3)||line.GoalReview||line.ProjectedGrowth||
           !line.Pick.Entry.Confirmed||line.Pick.Priority is TeamRelics.Tier.Blocked or TeamRelics.Tier.Risk||
           !DirectOnly(line)||MM.Direct(b)<=0||b.Parts.Length<2)return false;
        return b.Parts.All(p=>p.key switch{
            "immediate_reward"=>p.blackboard.Length==2&&p.S("id")=="rogue_"+b.Theme+"_population",
            "level_char_limit_add"=>p.N("value") is >0 and <=5&&
                (p.blackboard.Length==1||p.blackboard.Length==2&&
                    p.S("validator.roguelike_event_type") is "battle_boss" or "events"),
            "add_node_refresh_count"=>p.blackboard.Length==1&&p.N("count")==1,
            "char_attribute_add"=>p.blackboard.Length==1&&p.N("attack_speed") is >0 and <=100,
            "char_attribute_mul"=>p.N("atk") is >0 and <=1&&(p.blackboard.Length==1||
                    p.blackboard.Length==2&&p.S("selector.buildable") is "ranged" or "melee"),
            _=>false
        });
    }

    internal static bool LifeRisk(RelicShelf shelf,Benefit a,Benefit? b=null)=>
        RelicEconomy.LifeWarning(shelf.Scene,shelf.Held,a,b).Length>0;
    internal static string Loss(RelicShelf s,int? before,int? after)
    {
        if(!before.HasValue||!after.HasValue||after<0||after>=before)return "";
        var lines=new List<string>();
        if(s.Held.Any(x=>x.Item.Name=="金酒之杯")&&MB.Cup(before)!=MB.Cup(after))
            lines.Add("金酒攻速加成 +"+MB.Cup(before)+" → +"+MB.Cup(after));
        if(s.Scene.Theme==5&&s.Held.Any(x=>x.Item.Name=="鲍老板的凭证")&&before/3!=after/3)
            lines.Add("凭证初始部署费加成 +"+before/3+" → +"+after/3);
        return lines.Count==0?"":" "+string.Join("，",lines)+"，先核对掉档代价。";
    }

    // Only the immediate item reward is deterministic. Do not infer a sale, a ticket
    // price, a random promotion or a new recruit from a free shelf.
    static bool BeforeRecruitment(Benefit b,int difficulty)
    {
        if(difficulty is <3 or >15||b.Theme!=3)return false;
        var (id,label,hope)=difficulty switch {<6=>("a","α",1),<9=>("b","β",1),_=>("c","γ",2)};
        const string jobs="pioneer,warrior,tank,sniper,caster,support,medic,special";
        return b.Id=="rogue_3_relic_legacy_54_"+id&&b.Name=="地区行动方案-"+label&&
            MM.Direct(b)==hope&&b.Parts.Length==(difficulty<6?2:3)&&
            b.Parts.Any(p=>p.key=="recruit_cost"&&p.blackboard.Length==3&&p.S("rarity")=="tier_4"&&
                p.S("profession")==jobs&&p.N("delta")==-2)&&
            (difficulty<6||b.Parts.Any(p=>p.key=="direct_upgrade"&&p.blackboard.Length==4&&
                p.N("rarity")==4&&p.S("profession")==jobs&&p.N("count")==1&&p.N("pr")==.5m));
    }

    internal static Decision AfterClear(RelicShelf shelf,Line[] rows,int? hope,int hold,int difficulty)
    {
        // Only for an explicit, confirmed zero-price page after battle.
        var valid=shelf.Scene.Theme is 3 or 4&&shelf.Missing.Length==0&&rows.Length is >0 and <=64&&
            rows.All(l=>l.Pick.Entry is {Price:0,Confirmed:true}&&Item(l).Theme==shelf.Scene.Theme)&&
            rows.Select(l=>Item(l).Id).Distinct().Count()==rows.Length;
        var first=valid?rows.FirstOrDefault(l=>MM.Priority(l)&&!TeamRelics.Tool(Item(l))&&
            !shelf.Has(Item(l))&&!LifeRisk(shelf,Item(l))):null;
        if(valid&&first?.Grade is not Band.T0&&rows.FirstOrDefault(l=>l.Grade is not (Band.Blocked or Band.Risk)&&
            !l.GoalReview&&!shelf.Has(Item(l))&&DirectOnly(l)&&Item(l).Name=="赤金的远征"&&
            Item(l).Id==(shelf.Scene.Theme==3?"rogue_3_relic_legacy_27":"rogue_4_relic_legacy_26")&&
            Item(l).Text=="希望+4，可携带干员+1，可同时部署人数+1"&&MM.Direct(Item(l))==4&&
            Item(l).Parts.Length==3&&RelicEconomy.Read(Item(l)) is {Hope:4,Slots:1,Deployment:1}) is {} trek){
            string range=MM.Payment(hope,hold,4)?.Explain??"希望 +4，当前希望与预留待核。";
            return new(trek,null,0,shelf.Scene.Coins,shelf.Reserve,0,null,null,null,
                "战后 0 锭，开券前先领 赤金的远征",range+" 可携带 +1，同时部署 +1，仍要看实际格数和费用。",
                "希望到账后再核对券面。入队不等于出战，进阶也不多占一个位。","未计入","未计入",
                "未领取就不算已有。免费的是券，招募或进阶仍要看希望报价。");
        }
        if(valid&&shelf.Scene.Theme==3&&(first==null||!Urgent(first))&&
           !shelf.Held.Any(a=>a.Item.Name.StartsWith("地区行动方案",StringComparison.Ordinal))&&
           rows.Count(l=>Item(l).Name.StartsWith("地区行动方案",StringComparison.Ordinal))==1&&
           rows.FirstOrDefault(l=>l.Grade is not (Band.Blocked or Band.Risk)&&!l.GoalReview&&
               DirectOnly(l)&&BeforeRecruitment(Item(l),difficulty)) is {} prep){
            var item=Item(prep);
            int add=MM.Direct(item);
            string extra=MM.Payment(hope,hold,add) is {} range?
                "希望 "+range.Start+" → "+range.Total+(hold>0?"，留 "+hold+" 后可用 "+Math.Max(0,range.High):""):
                "物品希望 +"+add+"，现有希望待核";
            string note=extra+"。先确认到账再开券。四星减免看券面，不重复扣减"+(difficulty>=6?"，随机直升看标记":"")+"。";
            var books=rows.Where(l=>!shelf.Has(Item(l))&&l.Grade is not (Band.Blocked or Band.Risk)&&
                MM.Book(Item(l))!="").Select(Item).ToArray();
            string nextStep="免费券仍要核希望，不合适可以放弃。";
            if(books.Length>0){
                var book=books[0];
                string job=ActorSpec.Titles[Array.IndexOf(ActorSpec.Roles,MM.Book(book))];
                nextStep="若另有"+job+"券且值得补人，先招到合适的精一，再用"+book.Name+
                    "免希望进阶一人。已有合适人选可直接核对。";
            }
            return new(prep,null,0,shelf.Scene.Coins,shelf.Reserve,0,null,null,null,
                "战后 0 锭，开券前先领 "+item.Name,note,nextStep,"未计入","未计入",
                "逐件核对后重读。不把免费物品当成已获，也不把未开券当成战力。");
        }
        if(valid&&(first==null||!Urgent(first))){
            var space=rows.Where(l=>l.Grade is not (Band.Blocked or Band.Risk)&&!l.GoalReview&&
                !l.ProjectedGrowth&&l.Pick.Priority is not (TeamRelics.Tier.Blocked or TeamRelics.Tier.Risk)&&
                !shelf.Has(Item(l))&&DirectOnly(l)&&!LifeRisk(shelf,Item(l)))
                .Select(l=>(row:l,bonus:FieldLinks.FreeSpace(Item(l))))
                .Where(v=>v.bonus!=null&&(first==null||v.row==first||v.bonus.Value.Hope>0))
                .OrderByDescending(v=>v.bonus!.Value.Hope).ThenByDescending(v=>v.bonus!.Value.Slots).FirstOrDefault();
            if(space.bonus is {} info){
                string pay=info.Hope>0&&MM.Payment(hope,hold,info.Hope) is {} balance?
                    " 领后希望 "+balance.Start+" → "+balance.Total+"，留 "+hold+" 后可用 "+Math.Max(0,balance.High)+"。":"";
                return new(space.row,null,0,shelf.Scene.Coins,shelf.Reserve,0,null,null,null,
                    "战后 0 锭，先看 "+Item(space.row).Name,info.Note+pay,
                    "部署上限不是编队位。仍要核对格位、费用与接敌时间。","未计入","未计入",
                    "先确认领取再重读。免费券仍需核对希望，负面藏品可以不拿。");
            }
        }
        string name=first==null?"":Item(first).Name;
        string people=first==null?"":Who(first);
        string next=first==null?"战后 0 锭，先核条件":"战后 0 锭，先看 "+name;
        string detail=!valid?"核对剩余商品、重复名称和已持有藏品。":
            first==null?"本页未确认有直接补强。逐件看使用条件，留意负面和替换。":
            (people.Length==0||first.Reason.Contains(people)?"":"受益  "+people+"。")+first.Reason;
        return new(first,null,0,shelf.Scene.Coins,shelf.Reserve,0,null,null,null,next,detail,
            "先核对效果冲突和道具替换。拿完一件就重读，免费券仍按券面核希望。","未计入","未计入",
            "跳过不省锭。先拿确认有用的，再检查下排、招募券和未领物品。");
    }

    internal static Decision Decide(MB.Shop s,int hard,bool last,bool investment,RelicShelf shelf,Line[] rows)
    {
        Decision Check(string why)=>new(null,null,0,s.Cash,s.Reserve,0,null,null,null,
            why,"只看本次货架，待核条件不当作可用资源。","核完回到当前货架再比较。","待核","待核","未作离店判断。");
        if(!s.Valid||s.Theme!=shelf.Scene.Theme||s.Cash!=shelf.Scene.Coins||s.Reserve!=shelf.Reserve||
            hard is <0 or >999||s.Cash is not int money)return Check("先核随身锭和预留");
        if(s.Locked||s.Short)return Check(s.Locked?"本战已锁定":"余额不足，先重读");
        if(shelf.Missing.Length>0)return Check("先核对背包中的未知藏品");
        if(rows.Length>64||rows.Any(x=>Item(x).Theme!=s.Theme))return Check("重新核对本页商品");

        var limit=MM.Budget(s);
        int hold=limit?.Floor??s.Reserve;
        bool pending=(s.NextPrice.HasValue||s.SecondPrice.HasValue)&&limit==null&&s.RollsLeft!=0;
        var roll=MB.Roll(s);
        bool ticket=roll.Currency==MB.Unit.Ticket;
        int? rollPocket=null,tickets=null,deposit=null;
        if(roll.Status==MB.Outcome.Enough&&roll.Price is int bill){
            rollPocket=ticket?money:money-bill;
            if(ticket)tickets=roll.Final;
        }
        string refresh=rollPocket==null?(roll.UsesBank?"现钱不足，未把取款算进来。":roll.Reason+"。"):
            (roll.Extra?"额外免票":ticket?"用 "+roll.Price+" 票，余 "+tickets+" 票":
                roll.Price==0?"免费":"花 "+roll.Price+" 锭")+"，随身余 "+rollPocket+" 锭。"+
            (limit is {Room:<0}?"刷新后买新货仍缺 "+(-limit.Value.Room)+" 锭。":"新货未知，刷新前先核对本页。")+
            Loss(shelf,money,rollPocket);
        bool canInvest=investment&&s.Bank is >=0 and <999&&money>hold&&!pending;
        if(canInvest)deposit=money-1;
        string bank=!investment?"确认投资入口可用，且本笔为 1 锭存 1 后再比较。":
            s.Bank is not (>=0 and <=999)?"先在「刷新与取锭」核对存款。":
            s.Bank==999?"储备已满，不算投资。":pending?"先核对计划的刷新开销。":
            !canInvest?"再存一笔会动用预留，先留在手里。":
            "只算这一笔。随身 "+money+" → "+deposit+" 锭，存款 "+s.Bank+" → "+(s.Bank+1)+"。"+
            "留钱不等于存款，取回另计成本。"+Loss(shelf,money,deposit);
        int flexible=Math.Max(0,money-hold);
        string leave="随身仍有 "+money+" 锭。"+(hold>money?"计划还差 "+(hold-money)+" 锭。":
            "留 "+hold+" 锭后可动用 "+flexible+" 锭。")+(last?"已按最后一家试算。":"下家和新货都没确定，留作机动。");

        var duplicate=rows.GroupBy(l=>Item(l).Id).Where(g=>g.Count()>1).Select(g=>g.Key).ToHashSet();
        bool Valid(Line l)=>!s.SoldOut&&!TeamRelics.Tool(Item(l))&&!duplicate.Contains(Item(l).Id)&&l.Pick.Entry.Confirmed&&
            l.Pick.Entry.Price is >=1 and <=999&&!shelf.Has(Item(l))&&
            l.Pick.Priority is not (TeamRelics.Tier.Risk or TeamRelics.Tier.Blocked)&&
            (l.Grade is Band.T0 or Band.T1 or Band.T2||HopeOnly(l))&&!l.ProjectedGrowth&&!l.GoalReview&&
            Price(l)+s.Reserve<=money;
        bool Safe(int total)=>!pending&&total+hold<=money&&Loss(shelf,money,money-total)=="";
        var ready=rows.Where(l=>Valid(l)&&(!LifeRisk(shelf,Item(l))||Urgent(l))).ToArray();
        var priority=ready.Where(MM.Priority).ToArray();
        var urgent=priority.FirstOrDefault(Urgent);
        var main=urgent??priority.FirstOrDefault(l=>!l.Minor&&!l.Promotion&&Safe(Price(l)));
        var soft=priority.FirstOrDefault(l=>l.Minor&&Safe(Price(l)));
        int gap=MB.Balance(s,hard,0)?.Gap??0;
        int Granted(Line l){
            if(!DirectOnly(l))return 0;
            return MM.Preview(s,hard,shelf,Item(l),Price(l)) is {} v?v.Total-v.Start:0;
        }
        bool Awards(Line l)=>MM.Direct(Item(l))>0&&Granted(l)>0;
        // Payment is atomic. A later refund cannot finance or repair a short first payment.
        // An unopened ticket is not a recruit. The player may give a seen price and
        // a hope target; otherwise expose the feasible range without committing funds.
        if(s.Theme is 3 or 4&&urgent==null&&!s.SoldOut&&s.VoucherPrice is int quote){
            Decision Review(string a,string b,string c,Line? chosen=null,int gainNow=0){
                int spent=chosen==null?0:Price(chosen);
                return new(chosen,null,spent,money-spent,hold,gainNow,deposit,rollPocket,tickets,
                    a,b,c,refresh,bank,leave){VoucherReview=true};
            }
            const string reset="在「刷新与取锭」核对本架券价与要留的希望，或取消券价。";
            if(pending||quote is <1 or >999||s.Hope is not (>=0 and <=999)||s.Want is not (>=1 and <=999)||s.Want<=hard)
                return Review("先核同店券和希望","只填眼前可买的券。希望合计要包含手动预留和招募开销。",reset);
            if(gap==0){
                string direct=money-quote>=hold?
                    "若只买券，余 "+(money-quote)+" 锭，至少留 "+hold+" 锭。"+Loss(shelf,money,money-quote):
                    "同店券 "+quote+" 锭会动用预留或超过余额。";
                return Review("希望已够，先核券价",direct,"不用为补希望买藏品。岗位不合适，可以放弃招募。");
            }
            if(MM.HasMark(shelf)||s.Echo!=0)
                return Review("先核额外收益","成交印记或协语可能改变结算，不按普通货架连算。",reset);
            var matches=ready.Where(l=>Awards(l)&&Safe(Price(l))&&Granted(l)>=gap)
                .Select(l=>(Line:l,Gold:RelicEconomy.Read(Item(l))?.Gold??0))
                .Where(w=>money-Price(w.Line)+w.Gold<=999&&money-Price(w.Line)+w.Gold>=hold+quote&&
                    Loss(shelf,money,money-Price(w.Line)+w.Gold-quote)=="")
                .OrderBy(w=>Price(w.Line)-w.Gold).ThenBy(w=>Price(w.Line)).ThenByDescending(w=>Granted(w.Line))
                .ThenBy(w=>Item(w.Line).Id,StringComparer.Ordinal).FirstOrDefault();
            if(matches.Line==null)
                return Review("先保留这笔钱","还差 "+gap+" 希望。未找到只买一件就能补足、付券价 "+quote+" 锭并保住预留和持锭档位的方案。",reset);
            var found=matches.Line;
            int paid=money-Price(found),available=paid+matches.Gold,plus=Granted(found);
            string income=matches.Gold>0?"，返 "+matches.Gold+" 锭到账后余 "+available:"";
            return Review("先看 "+Item(found).Name+"，到账再看券",
                "先付 "+Price(found)+" 锭，余 "+paid+income+"。希望 "+s.Hope+" → "+(s.Hope+plus)+
                "，预留 "+hard+" 后可用 "+(s.Hope+plus-hard)+"。",
                "核实到账后再买 "+quote+" 锭券，买完余 "+(available-quote)+" 锭。"+
                "只比较单件补希望。没刷到合适人选就留希望，不默认入队。",found,plus);
        }
        var pool=gap>0?ready.Where(Awards).ToArray():Array.Empty<Line>();
        int baseGain=main==null?0:Granted(main);
        var plans=new List<Basket>();
        void Consider(Line a,Line? b){
            if(b!=null&&(Item(a).Id==Item(b).Id||LifeRisk(shelf,Item(a),Item(b))))return;
            int paid=Price(a)+(b==null?0:Price(b));
            int plus=Granted(a)+(b==null?0:Granted(b));
            if(plus<gap||s.Hope+plus>999||!Safe(paid))return;
            if(b!=null&&main==null&&(Granted(a)<Granted(b)||
                (Granted(a)==Granted(b)&&Price(a)>Price(b))))(a,b)=(b,a);
            plans.Add(new(a,b,paid,plus));
        }
        if(gap>baseGain&&main!=null&&DirectOnly(main)&&Safe(Price(main))&&
           Item(main).Name is not ("金酒之杯" or "鲍老板的凭证")){
            foreach(var extra in pool)Consider(main,extra);
        }
        if(gap>0&&main==null)
            for(int i=0;i<pool.Length;i++){
                Consider(pool[i],null);
                for(int j=i+1;j<pool.Length;j++)Consider(pool[i],pool[j]);
            }
        var combo=plans.OrderBy(p=>p.Cost).ThenBy(p=>p.B!=null).ThenByDescending(p=>p.Hope)
            .ThenBy(p=>Item(p.A).Id,StringComparer.Ordinal).FirstOrDefault();
        // Do not count free promotion as extra hope or use it to displace an immediate rescue.
        // An explicitly budgeted refresh takes priority over an optional
        // promotion, even if the voucher would just fit the remaining coins.
        bool saving=limit!=null&&(s.NextPrice>0||s.SecondPrice>0);
        var upgrade=gap==0&&!saving?priority.FirstOrDefault(l=>l.Promotion&&Safe(Price(l))):null;
        var first=combo?.A??main??upgrade??(last?soft:null);
        var second=combo?.B;
        var price=combo?.Cost??(first!=null?Price(first):0);
        int left=money-price;
        int keep=left<hold&&urgent!=null?s.Reserve:hold;
        int gain=combo?.Hope??(first!=null?Granted(first):0);
        string reason,detail,change;
        if(first==null){
            bool prices=rows.Any(l=>l.Pick.Entry.Price is not (>=1 and <=999)&&!shelf.Has(Item(l)));
            bool drops=priority.Any(l=>Loss(shelf,money,money-Price(l))!="");
            reason=rows.Length==0?"先核对剩余货架":prices?"先核对价格，保留现钱":
                pending?"先核对刷新条件":drops?"先核对付款掉档":priority.Length>0&&soft==null?"先保留下一笔预算":"本页先留钱";
            detail=soft!=null?Item(soft).Name+" 目前只确认小幅提升，花 "+Price(soft)+" 锭后余 "+(money-Price(soft))+" 锭。":
                pending?"计划里的刷新费用还没核准。":drops?"付款会降低已持有藏品的收益。":
                priority.Length>0?"本页没有能同时保住预算的优先项。":"未确认值得现在付款的藏品。另看未读到的券和道具。";
            detail+=rows.Select(l=>RelicEconomy.LifeWarning(shelf.Scene,shelf.Held,Item(l))).FirstOrDefault(s=>s!="")??"";
            if(gap>0)detail+=" 还差 "+gap+" 希望，未找到可稳妥补齐的组合。";
            change=soft!=null?"若正缺附加效果，或已确认末店，再看这件。":
                rollPocket!=null?"下战仍缺关键岗位时再考虑刷新，先留足购买预算。":
                "核清实际出战、招募缺口和报价，变化后重算。";
        }else{
            reason=second==null?"先看 "+Item(first).Name:"先看 "+Item(first).Name+"，再核 "+Item(second).Name;
            string people=Who(first);
            detail=(people!=""?"受益 "+people+"。":"")+
                (main==null&&combo!=null?"按补齐希望所需的最低总价比较。":
                 first.Minor?"已确认末店，现有出战能用，仍需核实附带收益。":first.Reason);
            if(gap>0)detail+=" "+(gain>=gap?"按已核条件希望 "+s.Hope+" → "+(s.Hope+gain)+"。":
                "仍差 "+(gap-gain)+" 希望，别为凑数加购。");
            if(HopeOnly(first)||second!=null&&HopeOnly(second))detail+=" 只算立即增加的希望，附加收益另核。";
            if(keep<hold)detail+=" 保住必留金额，计划中的刷新和新货预算还差 "+(hold-left)+" 锭。";
            detail+=Loss(shelf,money,left);
            detail+=RelicEconomy.LifeWarning(shelf.Scene,shelf.Held,Item(first));
            change=second!=null?"第一笔付款后余 "+(money-Price(first))+
                " 锭。若余额、实际希望或第二件价格变化，重新比较。":
                "先按只买这一件算。下战需求、余款或售价一变就重读。";
            if(first.Promotion)change="先看进阶名单。若不在可选名单、暂离或不用上场，就保留这笔钱。";
            if(first.Promotion&&MM.Admin(Item(first)) is {} reward){
                if(s.Echo!=0)change+=" 额外倍率与到账待核，不预支。";
                else if(reward.Gold>0&&left+reward.Gold<=999){
                    change+=" 先付 "+price+" 锭余 "+left+"，"+reward.Gold+" 锭到账才有 "+(left+reward.Gold)+" 锭。";
                }
                if(gain>0&&s.Hope is >=0 and <=999&&s.Hope+gain<=999)change+=" 希望 "+s.Hope+" → "+(s.Hope+gain)+"。";
            }
            else if(second==null&&RelicEconomy.Read(Item(first)) is {Gold:>0} income&&left+income.Gold*s.GoldRate<=999)
                change="先付足 "+price+" 锭，余 "+left+"。返还 "+(income.Gold*s.GoldRate)+
                    " 锭到账后余 "+(left+income.Gold*s.GoldRate)+"，再核对下一笔。";
        }
        if(first==null&&!pending&&s.VoucherPrice==null&&s.Echo==0&&!s.SoldOut&&
            FieldLinks.SpeedPair(shelf,rows,hold) is {Length:>0} pair)detail+=" "+pair;
        bool review=false;
        if(first==null&&s.Theme is 3 or 4&&s.Want==null&&s.Echo==0&&!MM.HasMark(shelf)&&
            s.Hope is >=0 and <=999&&s.Hope-hard<4&&rows.All(l=>shelf.Has(Item(l))||l.Pick.Entry.Price is >0 and <=999)){
            foreach(var l in ready.Where(l=>Safe(Price(l))&&Awards(l)).OrderBy(Price)){
                if(RelicEconomy.Read(Item(l)) is not {Gold:>0,Hope:>0} grant)continue;
                int paid=money-Price(l),returned=paid+grant.Gold,room=returned-hold;
                if(returned>999||room<=0||s.Hope+grant.Hope<=hard)continue;
                review=true;
                reason="有合适的券？先核同店券价";
                detail=Item(l).Name+" 先付 "+Price(l)+" 锭，余 "+paid+"。返 "+grant.Gold+" 锭到账后余 "+
                    returned+"，保留 "+hold+" 后最多可付 "+room+" 锭。希望 "+s.Hope+" → "+(s.Hope+grant.Hope)+
                    "，预留 "+hard+" 后可用 "+(s.Hope+grant.Hope-hard)+"。";
                change="在「刷新与取锭」填券价和希望合计再比较。没看到合适的券，先留钱。";
                break;
            }
        }
        // Re-evaluate the whole basket, not the order in the merchandise list.
        // Keep the original quote, branch guards, optional reserve and payment arithmetic.
        bool experiment=DecisionReview.On(s.Theme,DecisionReview.Task.Store);
        // Only defer a discretionary single purchase when even the best verified
        // current effect fails to offset lost liquidity. No automatic upselling.
        bool considerSaving=first!=null&&second==null&&!last&&gap==0&&
            DecisionReview.Comparable(first)&&!s.VoucherPrice.HasValue;
        bool Resource(Line l)=>Party(l)&&RelicEconomy.Read(Item(l)) is {} grant&&
            (grant.Hope==0||s.Hope is >=0 and <=999&&s.Hope+grant.Hope<=999&&Granted(l)==grant.Hope);
        bool resources=gap==0&&second==null&&s.Want==null&&ready.Any(Resource);
        if(experiment||considerSaving||resources){
            const DecisionReview.Task kind=DecisionReview.Task.Store;
            bool Protected(Line l)=>Urgent(l)||l.GoalReview||l.Promotion||l.Inspect||
                l.Pick.Entry.RequiredForGoal||l.ProjectedGrowth||l.Minor&&!last;
            if(review||s.VoucherPrice.HasValue||s.SoldOut||pending||s.Echo!=0||MM.HasMark(shelf)||
               urgent!=null||duplicate.Count!=0||rows.Any(l=>!l.Pick.Entry.Confirmed||l.Pick.Entry.Price is not (>=1 and <=999)||
                shelf.Item(Item(l).Id)!=Item(l)||l.Pick.Entry.RequiredForGoal)||
               first!=null&&(Protected(first)||!Safe(price))||second!=null&&Protected(second)){
                DecisionReview.Skip(s.Theme,kind,"protected-or-unsettled");
            }else{
                var variants=new List<(Line? a,Line? b,int bill,int hope)>();
                var offers=new List<DecisionReview.Option>();
                var seen=new HashSet<string>(StringComparer.Ordinal);
                void Include(Line? a,Line? b,int bill,int plus){
                    string id=a==null?"leave":Item(a).Id+(b==null?"":"+"+Item(b).Id);
                    if(!seen.Add(id))return;
                    variants.Add((a,b,bill,plus));
                    offers.Add(new(id,a==null?"leave":b==null?"buy":"pair",bill,
                        (double)((a?.Order??0)+(b?.Order??0)),money-bill,plus,
                        a?.Pick.CoreCount??0,a?.Pick.Coverage??0,
                        Detail:a==null?"":a.Grade+"|"+Item(a).Name+(b==null?"":"|"+Item(b).Name)){
                        TeamEffect=a!=null&&b==null&&DecisionReview.Comparable(a),
                        PartyResource=a!=null&&b==null&&Resource(a),
                        DeferredHope=a!=null&&b==null&&plus>0&&s.Hope-hard>=4&&Resource(a)&&
                            !MarketContext19.VerifiedBuffer(shelf,Item(a)),
                        Charged=a==null?0:-(double)RelicLadder.Tie(0,0,bill,Math.Max(0,money-shelf.Reserve))
                    });
                }
                Include(first,second,price,gain);
                Include(null,null,0,0);
                bool Clear(Line l)=>!Protected(l)&&DirectOnly(l)&&shelf.Item(Item(l).Id)==Item(l)
                    &&l.Pick.Entry.Candidate.Owners?.Length is not >0&&Safe(Price(l));
                // No speculative second purchase. Pairs come only from the verified
                // hope-bridging plans above. Never pay with a projected refund.
                foreach(var l in ready.Where(l=>Clear(l)&&(MM.Priority(l)||resources&&Resource(l)||gap>0&&Awards(l)&&Granted(l)>=gap)))
                    Include(l,null,Price(l),Granted(l));
                foreach(var p in plans.Where(x=>Clear(x.A)&&(x.B==null||Clear(x.B))))
                    Include(p.A,p.B,p.Cost,p.Hope);
                int index=0;
                if((considerSaving||resources)&&offers.Count>=2){
                    var scores=WalletBudget16.Shelf(new(s.Theme,kind,shelf.Target,money,hold,offers));
                    if(scores!=null){
                        int pass=offers.FindIndex(o=>o.Action=="leave");
                        int leader=Array.IndexOf(scores,scores.Max());
                        bool unique=scores.Count(x=>scores[leader]-x<=1e-9)==1;
                        if(considerSaving&&pass>=0&&unique&&leader==pass){
                            // Respect the explicit plan. With no plan, a discretionary upgrade
                            // can yield to liquidity if it would spend the last ingot. A reserve
                            // left intact is cash in hand, even with zero flexible funds after.
                            if(money==price||s.NextPrice.HasValue||s.SecondPrice.HasValue||s.Want.HasValue)
                                index=pass;
                            else if(first!=null)
                                change="买后扣除预留还可用 "+(flexible-price)+" 锭。若要为下一家留钱，本次可先不买。";
                        }
                        // Prefer the existing specialist planner. If it returned no
                        // purchase, a verified immediate benefit may fill that gap.
                        if(resources&&first==null&&unique&&offers[leader].PartyResource&&!offers[leader].DeferredHope)
                            index=leader;
                    }
                }
                string[] coFirst=Array.Empty<string>();
                if(experiment){
                    // Abstentions, ties and exceptions fall back to the SAME rule
                    // result as the no-model run. All indices travel with their bills.
                    if(index!=0){
                        (offers[index],offers[0])=(offers[0],offers[index]);
                        (variants[index],variants[0])=(variants[0],variants[index]);
                    }
                    int candidate=DecisionReview.Choose(s.Theme,kind,offers,shelf.Target,money,hold,shelf,s.Hope,
                        shelf.Scene.Hearts,last:last,coFirst:gap==0&&second==null&&s.Want==null?
                        ids=>coFirst=ids.Select(i=>Item(variants[i].a!).Name).ToArray():null);
                    if(index!=0){
                        (variants[index],variants[0])=(variants[0],variants[index]);
                        if(candidate!=0)index=candidate==index?0:candidate;
                    }else index=candidate;
                }
                if(index>0){
                    var chosen=variants[index];
                    if(chosen.a==null)
                        return new(null,null,0,money,hold,0,deposit,rollPocket,tickets,
                            "本页先留钱",leave,
                            first==null?"若刷新费用或下一战需求改变，重新比较。":
                            "若买"+Item(first).Name+"，付 "+Price(first)+" 锭，扣除预留后可用 "+(flexible-Price(first))+" 锭。",refresh,bank,leave);
                    var item=chosen.a;
                    string what="先看 "+Item(item).Name+(chosen.b==null?"":"，再核 "+Item(chosen.b).Name);
                    string why=item.Reason+(chosen.hope>0?" 可补 "+chosen.hope+" 希望，到账后核实。":"");
                    if(coFirst.Length>1){
                        what="同价并列，任选一件";
                        why=string.Join(" 或 ",coFirst)+"，每件 "+chosen.bill+" 锭。只按一件计算余款。";
                    }
                    if(gap>chosen.hope)why+=" 当前还差 "+(gap-chosen.hope)+" 希望。";
                    return new(item,chosen.b,chosen.bill,money-chosen.bill,hold,chosen.hope,deposit,rollPocket,tickets,what,why,
                        "第一笔付款后余 "+(money-Price(item))+" 锭，余额或报价有变化请重读。",refresh,bank,leave){CoFirst=coFirst};
                }
            }
        }
        // A conditional comparison explains the existing choice. It creates no
        // purchase, new score, second transaction or substitute for the reserve.
        if(!pending&&!review&&!s.SoldOut&&s.Echo==0&&!MM.HasMark(shelf)&&urgent==null&&s.Want==null&&
           s.VoucherPrice==null&&second==null&&duplicate.Count==0&&
           (first==null?priority.Length==0&&rows.All(l=>!LifeRisk(shelf,Item(l))):DecisionReview.Comparable(first))&&
           MarketContext19.Conditions(shelf,rows,first,money,hold,s.Hope,hard) is {Length:>0} note)
            detail=first==null?note:detail+"。"+note;
        return new(first,second,price,left,keep,gain,deposit,rollPocket,tickets,reason,detail,change,refresh,bank,leave){VoucherReview=review};
    }
}
