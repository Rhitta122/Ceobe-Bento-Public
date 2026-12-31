using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    internal static readonly string[] Squads={"常规 / 其他","文明开化","文明开化·强化","团结阵线","突击战术","堡垒战术","远程战术","破坏战术","高台突破","地面突破","本源研修"};
    internal enum Voucher { Normal, Initial, Candle, Retrieved, Emergency }
    internal static bool IsReserveCopy(string name)=>name.StartsWith("预备干员-",StringComparison.Ordinal);
    // A higher score may still leave the duty short. An odd unit is a
    // conditional contribution, even if another member already covers one seat.
    internal static string GainRoles(IEnumerable<Role> roles,Plan? plan,string? recruit=null,int max=3)
    {
        string Condition(Role role)
        {
            if(plan==null||!plan.Partial.Contains(role))return "";
            if(!plan.Strength.TryGetValue(role,out int units)||(units&1)==0)return "仍缺人手";
            if(recruit!=null&&BG.Actors.TryGetValue(recruit,out var actor)&&actor.branch=="phalanx"&&
                plan.Skills.TryGetValue(BG.Identity(recruit),out var skill)&&skill.Coverage(role)==1&&
                role is Role.Air or Role.Arts or Role.Area)
                return "需开技";
            return "有条件";
        }
        string Phrase(IGrouping<string,Role> group)
        {
            var words=group.Select(role=>role==Role.Air&&group.Key!=""?"对空":Title(role));
            string text=string.Join("、",words);
            return group.Key==""?text:text+"（"+(group.Count()>1?"均":"")+group.Key+"）";
        }
        return string.Join("，",roles.Take(max).GroupBy(Condition).Select(Phrase));
    }
    internal record Quote(BG.Ticket Ticket,string Verb,string Note,int Grade,int? Price,bool Quoted,bool Own,bool Fits,Review Result)
    {
        internal RelicDraft.Row? Impact{get;init;}
        internal OptionProof? Counter {get;init;}
        internal string Mechanism{get;init;}="";
        internal string TieNote{get;init;}="";
        internal string Eligibility{get;init;}="";
        internal bool Returning{get;init;}
        internal bool PlainRecruit{get;init;}
        internal int? PendingNet{get;init;}
        internal Plan? Proposed{get;init;}
        internal string Name=>Ticket.Name;
        internal string Gains(int max=3)=>GainRoles(Result.Improves,Proposed,Name,max);
        internal bool Spend=>Result.Status==Actionability.Take;
        internal string Pay=>Price is int n?(Quoted?"券面 ":"估计 ")+n+(Verb=="应急"?" 锭":" 希望")+(Result.Left is int left?(left<0?" · 差 "+(-left):" · 余 "+left):n>0?" · 余额待核":""):Verb=="应急"?"核对雇佣锭价":"核对券价";
        internal string Advice=>Result.Status switch{
            Actionability.Invalid=>Note,Actionability.Verify=>Price==null?(Verb=="应急"?"先填实际雇佣锭价":"先填实际券价"):Verb=="应急"?"先核对剩余锭":"先核对剩余希望",
            Actionability.OffTeam=>Note!=""?Note:"目标关暂不可用",
            Actionability.CannotPay=>Verb=="应急"?"源石锭不够":"希望不够",
            Actionability.Save=>Note!=""?Note:Result.Slot==null?"目标编队没有空位":Price==0?
                (Quoted?"实付为零，补位收益偏低，先比较同券其他人":"预计免费，先核实价和同券其他人"):Verb=="应急"?"补位收益偏低，保留源石锭":"补位收益偏低，保留希望",
            _=>Mechanism!=""?Mechanism:Result.Improves.Length>0?"补"+Gains()+(Result.Loses.Length>0?"，还要补回"+Join(Result.Loses):""):
                "同职责补强，先核对是否需要第二人"
        };
    }
    // A conditional comparison for a confirmed, feasible first hire. No override
    // of the recommended action, costs, strength, protected reserve or roster.
    static Quote[] FreeAlternative(Run r,Field field,Quote[] rows)
    {
        var settings=Read(r);
        if(!Black||r.Done||ChainLocked(r)||rows.Length<2||field.TeamOnly||settings.Stale||
           field.Target!=null||r.Stage!=null||!string.IsNullOrEmpty(settings.Target)||
           field.Unknown.Length!=0||settings.Capacity is <1 or >13||field.Active.Length==0||
           r.Team.Count>settings.Capacity||r.Team.Any(n=>!field.Active.Contains(n))||
           rows.Any(q=>q.Result.Status==Actionability.Invalid)||rows.Select(q=>q.Name).Distinct().Count()!=rows.Length||
           Hope(r) is not int hope||Has(r,"空床"))return rows;
        int reserve=Math.Clamp(settings.ReserveHope,0,999);
        var a=rows[0];
        bool Ready(Quote q)=>q.Spend&&q.PlainRecruit&&!q.Own&&!q.Returning&&q.Fits&&q.Quoted&&
            q.Price is int p&&p>=0&&p<=hope-reserve&&q.Result.Left==hope-p&&
            q.Ticket.Level is int v&&v>0&&BossGuide.Actors.TryGetValue(q.Name,out var who)&&v<=VoucherLevels.Max(who.stars)&&
            q.Counter==null&&q.Eligibility==""&&q.Mechanism==""&&q.TieNote==""&&q.Result.Slot!=null&&
            q.Result.Improves.Length>0&&!q.Result.Limited&&q.Result.Loses.Length==0&&
            q.Impact?.Change is not (<0 or >0)&&q.Impact?.Effect is not {LostSurvival:true}&&
            q.Proposed is {Limited:false} && !field.Fit.Before.Limited&&!q.Result.Bid.Promotion&&q.Result.Bid.Eligible&&q.Result.Bid.CanField;
        if(!Ready(a)||a.Price is not >0)return rows;
        var free=rows.Where(q=>q.Price==0&&q.Spend&&q.PlainRecruit).ToArray();
        if(free.Length!=1)return rows;
        var b=free[0];
        if(!Ready(b)||b.Ticket.Level<=a.Ticket.Level||b.Grade!=a.Grade||b.Verb!=a.Verb||
           b.Result.Bid.Tie!=a.Result.Bid.Tie||!b.Result.Changes.SequenceEqual(a.Result.Changes))return rows;
        var x=a.Proposed!.Strength;var y=b.Proposed!.Strength;
        if(x.Count!=y.Count||x.Any(k=>!y.TryGetValue(k.Key,out int z)||
           z!=k.Value&&!(k.Key==Role.Area&&k.Value==1&&z==0)))return rows;
        bool loss=x.GetValueOrDefault(Role.Area)==1&&y.GetValueOrDefault(Role.Area)==0;
        if(loss&&(!a.Result.Improves.Contains(Role.Area)||!a.Proposed.Partial.Contains(Role.Area)))return rows;
        if(!a.Result.Improves.Where(k=>!loss||k!=Role.Area).SequenceEqual(b.Result.Improves)||
           b.Result.Improves.Any(k=>y.GetValueOrDefault(k)<2||b.Proposed.Partial.Contains(k)))return rows;
        var shelf=RelicBridge.View(r,field);
        if(shelf.Missing.Length!=0||shelf.Roster.Count(z=>z.Lineup&&!z.Away)!=r.Team.Count)return rows;
        var summary="想留希望，可对照 "+b.Name+" Lv."+b.Ticket.Level+"（券价 0），同样能补"+b.Gains()+
            "，多留 "+a.Price+" 希望"+(loss?"，但少了有条件的清杂":"")+"。请核对相应技能、换人和藏品条件。";
        var copy=rows.ToArray();copy[0]=a with{Eligibility=summary};return copy;
    }
    internal record Slate(Quote[] Options,string[] Skipped,string Hint,TemporaryTeam? Hire=null)
    {
        internal ChoiceEvidence.Comparison? Observed {get;init;}
        internal string PriceSummary {get;init;}="";
        internal string BudgetLine {get;init;}="";
        internal string? ReviewFirst {get;init;}
        internal string? PolicyWinner {get;init;}
    }

    static bool CorePair(string band,string job)=>(band,job) switch {
        ("突击战术","近卫" or "先锋") or ("堡垒战术","重装" or "辅助") or
        ("远程战术","医疗" or "狙击") or ("破坏战术","术师" or "特种")=>true,_=>false
    };

    // Expansions grant separate cost and part effects. The ticket already includes discounts.
    // A displayed price cannot identify an equipped specialization or a collected part.
    static string MechanistCue(Quote q,int? budget,int reserve)
    {
        if(q.Name!=RelicLadder.Mechanist||!q.Fits||!q.Result.Bid.Eligible||!q.Result.Bid.CanField||
            q.Returning||q.Ticket.Temporary||q.Verb is not ("首招" or "进阶" or "直升"))return "";
        if(q.Price is not int price)
            return q.Own?"先核进阶实价。精通可能减 2 希望，券面已算折扣。":
                "先核首招实价。精通可能减 2 或 4 希望，券面已算折扣。";
        if(!q.Quoted||price>0&&(budget==null||budget-price<reserve)||
            q.Result.Status is not (Actionability.Take or Actionability.Save))return "";
        if(q.Own)return "进阶不再扩箱。"+RelicLadder.EngineCheck;
        const string space="首招时按精通效果可能扩箱 1 或 2 格，先核实容量。";
        return q.Grade==2 ? space+"直升只核一次。"+RelicLadder.EngineCheck :
            space+"需要跨区时再查进阶奖励，不能预支。";
    }

    internal static int? BasePrice(Run r,BG.Actor a,bool promote,Voucher type)
    {
        int star=a.stars,level=r.Difficulty;
        if(star is <1 or >6 || promote&&star<4)return null;
        if(star<=3)return 0;
        if(BG.Identity(a.name)=="阿米娅"||Black&&a.name==RelicLadder.Mechanist)return null;
        if(Catalog.Sami)return SnowPrice(r,star,promote,r.CoachTicket==""&&r.CoachPrice==1?0:r.CoachPrice);
        if(Catalog.Sarkaz)return StoryCoach.Cost(new SarkazEffects(r,r.Floor),a,promote);
        if(Catalog.Sui&&type==Voucher.Candle)return null;
        if(!promote && star>=5 && (level<0 || level>(Black?16:18)) && !(Black&&type==Voucher.Initial))return null;
        int fee=promote?(star==6?3:1):star switch{4=>0,5=>2,_=>6};
        if(!promote && !(Black&&type==Voucher.Initial) && (star==5&&level>=(Black?13:8) || star==6&&level>=15))fee++;
        var band=Read(r).Squad;
        if(Catalog.Sui&&GardenBand.Selected(r)!=0)band="";
        if(CorePair(band,a.job))fee-=promote||Catalog.Sui?1:2;
        if(!promote && (band=="高台突破"&&a.job is "术师" or "狙击" or "医疗" or "辅助" ||
            band=="地面突破"&&a.job is "先锋" or "近卫" or "重装" or "特种"))fee-=2;
        if(Black&&band=="本源研修"&&a.branch is "primcaster" or "primprotector" or "primguard" or "ritualist")fee-=2;
        return Math.Max(0,fee);
    }

    // A promotion on a different voucher is possible after a class
    // conversion is unlocked. Only admit an exact existing form from a
    // player-confirmed, explicitly priced entry. Never expand generic pools.
    internal static bool FormOption(Run r,string job,BG.Actor a)
    {
        if(BG.Identity(a.name)!="阿米娅"||job==""||r.Done||
           (Catalog.Sami?IceVouchers.Allows(job,a):a.job==job))return false;
        bool Path(string name)=>name is "医疗" or "术师" or "近卫";
        if(!Path(job)&&!(Catalog.Sami&&IceVouchers.Find(job)?.jobs.Any(Path)==true))return false;
        var names=r.Team.Concat(r.Roster).Where(n=>!string.IsNullOrWhiteSpace(n)).Select(BG.Canon)
            .Where(n=>BG.Identity(n)=="阿米娅").Distinct().ToArray();
        return names.Length==1&&names[0]==a.name&&BG.Rank(r,a.name)==1&&
            !BG.Away(r,a.name)&&r.Sarkaz?.Away.Any(n=>BG.Identity(BG.Canon(n))=="阿米娅")!=true&&BattleAllowed(r,a.name)&&!OneBattle(r,a.name);
    }
    internal static bool FormQuoted(Run r,string job,BG.Ticket t)=>
        t is {Direct:false,Temporary:false,AdvanceOnly:false,Price:>=0 and <=99}&&
        BG.Actors.TryGetValue(t.Name,out var who)&&FormOption(r,job,who);

    static int Association(Field field,BG.Actor actor)
    {
        if(Theme is not (3 or 4) || actor.stars!=6 || actor.loan)return 0;
        var rows=Support.Value;int own=rows.Count(z=>z.topic==Theme);
        if(own==0 || rows.Length==own)return 0;
        string n=actor.name;
        int rest=field.Active.Count(x=>x!=n);
        double value=0;
        foreach(var row in rows)
        {
            if(!row.crew.Contains(n))continue;
            if(row.topic!=Theme){value+=.22*own/(rows.Length-own);continue;}
            value+=1+(row.stage==field.Target?.id ? .8:0);
            if(rest>0)value+=.75*row.crew.Count(x=>x!=n&&field.Active.Contains(x))/rest;
        }
        return (int)Math.Round(value*100);
    }

    // Senior and multi-class vouchers may have more than two classes. ReadOffers
    // has already canonicalized and deduplicated cards against this exact roster.
    internal static int TicketLimit=>BG.Actors.Count;
    internal static Slate Compare(Run r,Field field,string input,Voucher type=Voucher.Normal,int seats=3)
        =>Compare13(r,field,input,PickDecisionToUse(),type,seats);
    static PickDecision13? PickDecisionToUse()=>PickDecision13.Current??ModelResources.Ticket(Catalog.Topic);
    internal static Slate Compare13(Run r,Field field,string input,PickDecision13? trial,
        Voucher type=Voucher.Normal,int seats=3)
    {
        var original=CompareTicket(r,field,input,type,seats);
        var selected=trial?.Decide(r,field,type,original)??original;
        var shown=TicketLedger16(r,type,selected);
        if(type!=Voucher.Normal||field.Unverified==0||shown.Skipped.Length!=0||
           shown.Options.Any(q=>q.Spend)||r.Done||ChainLocked(r)||r.UnclearLayer||
           Read(r).Stale||Hope(r)==null||field.Unknown.Length>0||field.Plan.Limited||field.TeamOnly)return shown;
        var pending=PickDecision13.CheckFirst(r,field,shown,trial);
        return pending==null?shown:shown with{ReviewFirst=pending,
            BudgetLine="队员精英阶段待核。先核对"+pending+"能否补位，暂不花希望。"};
    }
    // Display an immediate, reproducible alternative. An unseen reward,
    // unconfirmed operator or potential level-up cannot fund this purchase.
    static Slate TicketLedger16(Run r,Voucher type,Slate slate)
    {
        if(type!=Voucher.Normal||r.Done||ChainLocked(r)||r.UnclearLayer||slate.Skipped.Length!=0||
           slate.Options.Length==0||Hope(r) is not int hope)return slate;
        var setup=Read(r);
        if(setup.Stale)return slate;
        var first=slate.Options[0];
        if(!first.Quoted||first.Price is not >0||first.Result.Status is not (Actionability.Take or Actionability.Save)
           ||first.Result.Limited||first.Note!=""||first.Result.Left!=hope-first.Price)return slate;
        var cash=new WalletBudget16.Balance(hope,setup.ReserveHope,first.Price.Value);
        if(!cash.Valid)return slate;
        string info=$"扣除预留后，暂不招可用 {cash.Free} 希望，选{first.Name}后可用 {cash.Left}。";
        return slate with{BudgetLine=info};
    }
    static Slate CompareTicket(Run r,Field field,string input,Voucher type,int seats)
    {
        bool candle=type==Voucher.Candle,emergency=type==Voucher.Emergency;
        string job=r.CoachTicket;
        bool companion=emergency&&ForestExchange.Companion(r);
        string hint=Black?type switch{
            Voucher.Initial=>"初始券不计高难追加希望，不能留存。",
            Voucher.Retrieved=>"取出后不能再存。直升和临招可能重掷，请按当前券面填写。",
            Voucher.Emergency=>"随队完成一战就离队，未部署也算。"+
                (companion?"同行者减半，填折后锭价，免费填 0。不再减半，未填价不进组合。":"普通雇员估 4 锭，打折栏按实价。")+
                "每次进入最多雇 3 人。"+
                (Read(r).Squad=="团结阵线"?"团结阵线可免费刷新，雇人仍按标价付锭。":"名额与刷新开销另核。"),
            _=>Read(r).Saved>=3?"已达基础 3 张留存量，先查上限。":"不急着招可考虑留券，险路尽头能取回。"
        }:Catalog.Sui?candle?"秉烛只认实际券价，也要核实伺烛客资格。":"留存券的特殊资格请走界园招募页核对。":
            Catalog.Sami?"按本局已选职业与价格方案核对。":"按当前分队与已记效果估价。";
        if(Black&&type is Voucher.Initial or Voucher.Normal && (job==""?Read(r).Squad.EndsWith("战术"):CorePair(Read(r).Squad,job)))
            hint+=" 对应职业首次招募请看直升图标。临招和助战另算，确认后用 + 标记直升。";
        Slate None(string why)=>new(Array.Empty<Quote>(),Array.Empty<string>(),why);
        if(r.Done)return None("这局已结算，可在记录里复盘。");
        if(ChainLocked(r))return None("已保护证据，停止本战招募与补买。");
        if(field.TeamOnly)return None("当前只看编队，切回本局干员再比较招募。");
        if(string.IsNullOrWhiteSpace(input))return None(hint);
        if(candle&&!Catalog.Sui || !Black&&type is Voucher.Initial or Voucher.Retrieved or Voucher.Emergency)return None("请核对本主题的券种。");
        if(!Enum.IsDefined(typeof(Voucher),type))return None("券种待核。");
        if(input.Contains('@')&&(!Black||type!=Voucher.Normal))
            return None("等级只用于黑流普通招募券，请去掉 @等级 再比较。");
        var actual=BG.ReadOffers(input,out var skipped);
        if(emergency && (actual.Length>8||seats is <1 or >3))return None("同屏最多比较 8 人，可雇名额为 1 至 3 人。");
        if(actual.Length>TicketLimit)return None("人数超过本机名册，请核对券面。");
        if(actual.Length==0)return new(Array.Empty<Quote>(),skipped,"没有可核对的姓名，请修正券面。");
        var members=BG.Members(r);
        var quotes=new List<Quote>();
        bool pure=actual.All(z=>BG.Actors[z.Name].stars==6)&&actual.Select(z=>BG.Actors[z.Name].job).Distinct().Count()==1;
        bool dual=Catalog.Sami&&IceVouchers.Find(job)?.Dual==true;
        int? budget=emergency?Gold(r):Hope(r);
        int reserve=emergency?GoldReserve(r):Math.Clamp(Read(r).ReserveHope,0,999);
        var model=!emergency?field.Fit:new Roster(field.Fit.Needs,
            field.Active.Select(n=>Equipped(r,field.Target,n,BG.Rank(r,n))),budget,reserve,field.Fit.Capacity);
        if(emergency&&r.Floor is <2 or >5)return None("请核对应急助力节点。第一层和第六层不会出现。");
        if(emergency&&field.Target is {} e&&!e.floors.Contains(r.Floor))
            return None("当前目标不在本层。先锁定本次要打的关卡，跨层能否留人请以实际编队为准。");
        bool walletReady=type==Voucher.Normal&&budget is int usable&&!Read(r).Stale&&
            !r.Done&&!ChainLocked(r)&&!r.UnclearLayer&&skipped.Length==0&&
            !field.TeamOnly&&field.Unknown.Length==0&&!field.Plan.Limited&&
            field.Fit.MatchesTicket(usable,reserve,field.Active.Select(n=>Equipped(r,field.Target,n,BG.Rank(r,n))));
        foreach(var t in actual)
        {
            string n=t.Name;
            var a=BG.Actors[n];
            string? previous=members.FirstOrDefault(x=>BG.Identity(x)==BG.Identity(n));
            bool rehire=previous==n&&CanRehire(r,n)&&type is Voucher.Normal or Voucher.Retrieved or Voucher.Emergency;
            bool own=previous!=null&&!rehire;
            bool duplicate=own&&IsReserveCopy(n);
            int rank=BG.Rank(r,n),highest=BG.Top(a);
            bool only=candle&&own&&rank==highest;
            bool direct=t.Direct||emergency||!own&&highest==2&&Catalog.Sarkaz&&
                (t.Temporary || r.Sarkaz?.BandId=="rogue_4_band_12"&&a.stars==5);
            // A temporary-only recruit may come back on a regular Blackflow
            // voucher as an owned operator. The free hire does not price that upgrade.
            bool loanPromotion=Black&&a.loan&&own&&previous==n&&rank==1&&highest==2&&
                type is (Voucher.Normal or Voucher.Retrieved)&&!t.AdvanceOnly&&!t.Temporary&&!t.Direct;
            bool free=t.AdvanceOnly||t.Temporary||a.loan&&!emergency&&!loanPromotion;
            bool exact=t.Price!=null||free;
            // Discounted, free and regular offers can share a page. The displayed price is final.
            int? cost=t.Price;
            if(cost==null&&!emergency&&!loanPromotion)cost=free?0:BasePrice(r,a,own,type);
            if(cost==null&&emergency&&!companion)cost=a.loan?0:4;
            if(rehire&&!exact)cost=null;
            bool form=(type is Voucher.Normal or Voucher.Retrieved)&&FormOption(r,job,a);
            bool inJob=job==""||Catalog.Sami&&IceVouchers.Allows(job,a)||!Catalog.Sami&&job==a.job||
                form&&FormQuoted(r,job,t);
            string blocked=
                duplicate&&Black&&type is (Voucher.Normal or Voucher.Retrieved)&&
                    n=="预备干员-术师"&&t.Temporary&&t.Price==0&&!t.Direct&&!t.AdvanceOnly&&inJob?
                    "同名临招先核对。看到入队且总人数增加才算新招，进阶和重复读图都不算。":
                duplicate?"同名预备可能是另一人，请核实券面和编队。不会按进阶计算。":
                !inJob&&!emergency&&!t.AdvanceOnly?(form?"请确认券上有当前形态的阿米娅，再点价格填实价":"不在所选职业券"):
                dual&&t.AdvanceOnly?"双职业券与进阶券冲突":
                rehire&&t.AdvanceOnly?"已离队，不能用进阶券恢复":
                rehire&&!exact?"已离队，重新招募或雇佣须填本次实价":
                t.AdvanceOnly&&type!=Voucher.Normal?"进阶券请单独核对":
                t.AdvanceOnly&&(!own||rank!=1||highest<2)?"进阶券只用于本局已招精一":
                emergency&&(own||t.Temporary||t.Direct||cost>(a.loan?0:4))?"应急名单按原名和实际锭价核对":
                a.loan&&!loanPromotion&&!t.AdvanceOnly&&!emergency&&(t.Direct||cost>0)?"专属临招请核对券种和标价":
                own&&!BattleAllowed(r,n)?DutyLabel(Status(r,n))+"，请先核实本战可用性":
                own&&OneBattle(r,n)?"应急人手不能按常规进阶，先核对长期替补":
                own&&previous!=n?"同一干员另有形态":
                own&&(t.Temporary||t.Direct)?"已招与临招或直升冲突":
                !own&&t.Direct&&highest<2?"无法直升精二":
                own&&!only&&(highest<2||rank==2)?"无可进阶阶段":
                own&&!only&&rank!=1?"先核实已招精一":
                own&&!Catalog.Sui&&!field.Active.Contains(n)?"本局暂离，先等归队":"";
            int grade=Math.Min(highest,own||direct?2:1);
            string verb=duplicate?"同名待核":emergency?"应急":only?"仅秉烛":own?"进阶":free?"临招":direct?"直升":rehire?"重招":"首招";
            bool ready=true;
            string offTeam="";
            if(Catalog.Sui&&blocked=="")
            {
                var check=GardenStudy.Compare(r,field.Target,t with{Price=cost},candle);
                ready=check.Counts;
                if(check.Stop is not ("" or "希望不足" or "希望待核" or "补券面价格"))blocked=check.Stop;
                else if(!ready)offTeam=check.Fit;
                grade=GardenStudy.After(check);
                verb=check.Verb;
            }
            if(Catalog.Sarkaz && blocked=="" && field.Target is {} s && StoryCoach.DuelSlots(s)>0)
            {
                var duel=StoryCoach.Match(r,s,advisor:true);
                if(!StoryCoach.Rank(r,duel,job,new[]{t}).Any())blocked="本关席位受限，到双人推演核对";
            }
            // An owned operator may enter this stage's eligible roster for the first time via 秉烛.
            var candidate=own?Equipped(r,field.Target,n,grade):Member(n,grade);
            var bid=new Bid(candidate,cost,blocked=="",ready,own&&field.Active.Contains(n),pure?Association(field,a):0);
            Plan? proposed;
            // Do not promote a paid quote from an unresolved formation.
            // Preserve its reference action and expose the conditional net only for review.
            bool ordinary=walletReady&&exact;
            var score=ordinary&&field.Unverified==0
                ?model.EvaluateVoucher(bid,out proposed):model.Evaluate(bid,out proposed);
            int? pendingNet=ordinary&&field.Unverified>0&&cost is int quoted&&quoted>=0&&
                quoted<=budget-reserve&&score.Slot!=null&&!score.Limited?
                score.Gain+Math.Clamp(bid.Fit,0,60)-model.Opportunity(quoted):null;
            if(blocked==""&&score.Status==Actionability.Save&&cost>0&&score.Left<reserve)blocked="会动用预留的 "+reserve+(emergency?" 锭":" 希望");
            quotes.Add(new(t,verb,blocked==""?offTeam:blocked,grade,cost,exact,own,ready,score){Returning=rehire,Proposed=proposed,PendingNet=pendingNet,
                PlainRecruit=(type is Voucher.Normal or Voucher.Retrieved)&&!own&&!rehire&&!direct&&!free&&t.Price!=null});
        }
        // Separate the observed options and spending limits from the recommendation order.
        // One-battle hires spend ingots. Candle-only entries can affect an existing elite.
        var observed=emergency||candle?null:ChoiceBridge.Ticket(r,quotes,budget,reserve);
        var order=quotes.OrderBy(q=>q.Result.Status).ThenByDescending(q=>q.Result.Utility)
            .ThenByDescending(q=>q.Result.Gain).ThenBy(q=>q.Price??100).ThenByDescending(q=>q.Result.Bid.Tie)
            .ThenBy(q=>q.Name,StringComparer.Ordinal).ToArray();
        var plan=emergency?model.Hire(order.Select(q=>q.Result.Bid),seats):null;
        if(plan!=null&&Black&&skipped.Length==0&&plan.Picks.All(id=>order.Any(q=>
            BG.Identity(q.Name)==id&&q.Quoted&&!q.Returning&&!q.Own)))
            hint+=ForestExchange.HireNote(r,plan.Picks.Length);
        order=RelicBridge.Reorder(r,field,order,emergency,model);
        order=TacticOrder(r,field,order,type,skipped.Length!=0);
        order=CoreOrder(r,field,order,type,skipped.Length!=0);
        order=CounterOrder(r,field,order,type,skipped.Length!=0);
        if(!emergency&&skipped.Length==0&&CurrentPage(r) is {} seen)
            for(int i=0;i<order.Length;i++){
                var q=order[i];
                if(CapacityQuote(r,q,seen,budget,reserve) is {Length:>0} cue)
                    order[i]=q with{Eligibility=cue+(q.Eligibility==""?"":"　"+q.Eligibility)};
            }
        if(Black&&!emergency&&skipped.Length==0)
            for(int i=0;i<order.Length;i++){
                var q=order[i];
                var cue=MechanistCue(q,budget,reserve);
                if(cue=="")cue=ClawTip(r,q,budget,reserve);
                if(cue!="")
                    order[i]=q with{Eligibility=cue+(q.Eligibility==""?"":"　"+q.Eligibility)};
            }
        if(Black&&type==Voucher.Normal&&skipped.Length==0)
            order=FreeAlternative(r,field,order);
        return new(order,skipped,hint,plan){Observed=observed,
            PriceSummary=observed==null?"":ChoiceBridge.Payment(observed,budget,reserve)};
    }
}
