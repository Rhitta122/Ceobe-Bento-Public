using Bento.Strategy;
using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell
{
    static string LunchJob(Role role)=>role switch{
        Role.Heal=>"医疗券，优先能持续抬血的干员",
        Role.Block=>"重装或先锋券，先稳住两条接敌线",
        Role.Element=>"医疗券，核对元素损伤",
        Role.Air=>"狙击或术师券，先确认持续对空",
        Role.Arts=>"术师券，优先补法伤",
        Role.Area=>"术师或近卫券，补稳定清杂",
        Role.Income=>"先锋券，先保证首波回费",
        Role.Control=>"辅助或特种券，留减速或打断",
        Role.Burst=>"近卫、术师或狙击券，按阶段留爆发",
        Role.Relief=>"看特种或先锋券，补能换线的人",
        Role.Reveal=>"先锋或近卫券看精二反隐，辅助等券核对技能窗口",
        Role.Reach=>"狙击或术师券，核对远程覆盖范围",
        Role.Guard=>"重装券，确认承伤与治疗覆盖",
        Role.HoldThree=>"重装券，先看一人能否常驻挡三。也可在接敌前开加挡技能",
        Role.HoldFour=>"重装券，核对单人挡四的技能时段或模组，做不到就提前集火",
        Role.Flurry=>"狙击或术师券找连续命中。已有挡四窗口时先看能否撑到击杀",
        _=>"没有明显硬缺口，可为后续核心留希望"
    };

    UIElement LunchGaps(bool game,Meal.Field view)
    {
        var row=V();
        Role primary=Meal.Horizon(run,view).Team.Gaps.FirstOrDefault()?.Need.Role??Role.None;
        if(view.Prep!=null)row.Children.Add(CounterPanel(view,game));
        else row.Children.Add(LunchHeading("NEXT    /    下一张券",view.Active.Length==0?"先核对这局已招名单":primary==Role.None?"优先保留资源":Meal.Title(primary),
            view.Active.Length==0?"缺少阵容时只做基础估计。可先填券面，核对职业与价格。":LunchJob(primary)));
        if(view.Prep==null&&Meal.ReadyReveal(run,view) is {Length:>0} help){
            var now=WrapText(help,13,Skin.Accent,M(0,6,0,4));now.Uid="备战 · 已有反隐";row.Children.Add(now);
        }
        row.Children.Add(LunchHorizon(view,game,showCounter:false));
        foreach(var need in view.Fit.Needs){
            var k=need.Role;int level=view.Plan.Strength[k];
            bool ok=level>=need.Count*2;
            var actors=view.Active.Where(n=>view.Plan.Skills.TryGetValue(BG.Identity(n),out var skill)&&need.Coverage(skill)>0)
                .OrderByDescending(n=>need.Coverage(view.Plan.Skills[BG.Identity(n)])).ToArray();
            var left=T(Meal.Title(k),13,Skin.Light,true);left.Width=83;
            var bar=H();
            for(int i=0;i<need.Count*2;i++)bar.Children.Add(new Border{
                Width=17,Height=4,Background=C(level<=i?Skin.Stroke:ok?Skin.Accent:Skin.Second),Margin=M(2,0)});
            string desc=actors.Length==0?"待补":string.Join("、",actors.Take(2))+(ok?"":" · 有条件");
            var detail=T(desc,13,ok?Skin.Accent:Skin.Second,false,M(6,4,7,4));detail.ToolTip=string.Join("、",actors);
            row.Children.Add(Pair(Left(left,detail),bar));
        }
        row.Children.Add(Rule());
        row.Children.Add(WrapText("短条代表条件覆盖，满条代表已记录相应职责。技能、朝向、练度和实际费用仍需核实。",12,Skin.Dim));
        if(view.Unknown.Length+view.Unverified>0)
            row.Children.Add(WrapText($"精英阶段待核 {view.Unverified} 人，未匹配 {view.Unknown.Length} 人。未核阶段不假定已解锁后续技能。",12,Skin.Second,M(0,6)));
        row.Children.Add(Gap(9));
        row.Children.Add(LunchButton("核对干员和阶段",()=>LunchTurn(game,3),false,"参谋 · 核对干员"));
        return Scroll(row);
    }

    UIElement LunchRecruit(bool game,Meal.Field view)
    {
        Grid waveHost=new Grid();
        var settings=Meal.Read(run);
        string Adjustments(SkillChange[] changes,string? candidate=null)
        {
            var labels=new List<string>();
            foreach(var swap in changes){
                if(swap.Id==candidate)continue;
                var name=view.Active.FirstOrDefault(n=>BG.Identity(n)==swap.Id)??swap.Id;
                labels.Add(swap.After==null?name+" 退到候补":swap.Before==null?name+" 转入编队":
                    name+" 改用 "+Meal.Skill(name,swap.After));
            }
            return string.Join("，",labels);
        }
        string[] jobs=(Catalog.Sami?IceVouchers.Choices:BG.Jobs).Prepend("").ToArray();
        if(!jobs.Contains(run.CoachTicket))jobs=jobs.Append(run.CoachTicket).ToArray();
        string Job(string key)=>key==""?"全部职业":key;
        var job=Pick(Job(run.CoachTicket),jobs.Select(Job),k=>{
            lunchQuote="";
            LunchSave(game,r=>{r.CoachTicket=jobs[k];if(r.CoachPrice==1)r.CoachPrice=0;});
        },129);
        var kinds=Meal.Black?new[]{Meal.Voucher.Normal,Meal.Voucher.Initial,Meal.Voucher.Retrieved,Meal.Voucher.Emergency}:
            Catalog.Sui?new[]{Meal.Voucher.Normal,Meal.Voucher.Candle}:new[]{Meal.Voucher.Normal};
        if(!kinds.Contains(lunchKind))lunchKind=kinds[0];
        string Label(Meal.Voucher kind)=>kind switch{
            Meal.Voucher.Candle=>"秉烛招募",Meal.Voucher.Initial=>"初始券",Meal.Voucher.Retrieved=>"留存取回",Meal.Voucher.Emergency=>"应急雇佣",_=>"普通券"
        };
        StackPanel list=V();
        bool rental=lunchKind==Meal.Voucher.Emergency;
        System.Windows.Controls.TextBox names=Input(lunchQuote,rental?"只填这次联络名单上的干员":"只填这张券能选的干员");
        names.MaxLength=rental?540:Math.Max(540,Meal.TicketLimit*(BG.Actors.Keys.Max(k=>k.Length)+5)+8);
        string comment=game?"点「加人」选择，点每人的价格可改价、改标记或移除。":rental?"只填当前名单，名字后用 = 标实际锭价。下方可逐人改价。":
            "名字用空格分开。* 临招，+ 直升，= 后填实价。进阶券以「进阶券 」开头。";
        if(Meal.Black&&lunchKind==Meal.Voucher.Normal)comment+=" 姓名后可加 @等级，再填实价。例 骋风@60=0。等级供核对与免费备选比较，不改排序。";
        System.Windows.Controls.TextBlock caption=WrapText(comment,12,Skin.Dim,M(0,5,0,6));
        HopeBudget.Aim aim=new(),saved=new();
        bool verifyBalance=false,contact=false;
        Dictionary<string,int> oldQuotes=new();
        void Refresh(){
            list.Children.Clear();
            if(CurrentReceipt is {} cardNote)list.Children.Add(TicketNotice(game,cardNote));
            var slate=Meal.Compare(run,view,lunchQuote,lunchKind,lunchSeats);
            var balance=VoucherBalance(slate,opened=>{verifyBalance=opened;Refresh();},verifyBalance,game);
            if(verifyBalance&&balance!=null){list.Children.Add(balance);return;}
            verifyBalance=false;
            bool canPlan=!rental&&lunchKind!=Meal.Voucher.Candle&&slate.Options.Length>0;
            if(contact&&canPlan){
                list.Children.Add(ContactPanel(view,slate,aim,()=>{contact=false;Refresh();}));
                return;
            }
            contact=false;
            var formation=Meal.Horizon(run,view).Team;
            var beneficiary=!rental&&aim.Here.HasValue
                ?Meal.Targets(run,view,slate,aim).FirstOrDefault(x=>x.Tag==aim.Here)?.Offer:null;
            var grants=Meal.OnVoucher(run);
            UIElement? prompt=slate.Options.Length==0?null:NextRecruitView(grants,slate,beneficiary,aim.Final);
            if(rental&&prompt!=null)list.Children.Add(prompt);
            var featured=rental?null:Meal.SeatChoice(run,view,slate,aim);
            bool verifyPrices=false;
            string title=lunchQuote.Trim().Length==0?"比较当前券面":slate.Options.Any(q=>q.Spend)?"优先看 "+slate.Options[0].Name:
                slate.Options.Any(q=>q.Result.Status==Actionability.Verify)?"先核价格或余额":"先保留资源";
            if(slate.Hire is {} offer){
                string Name(string id)=>slate.Options.First(x=>BG.Identity(x.Name)==id).Name;
                title=string.Join("、",offer.Picks.Select(Name));
                string target=view.Target?.name??"下一战";
                string total=offer.Picks.Select(Name).Any(n=>slate.Options.Any(o=>o.Name==n&&!o.Quoted))?"估计":"合计";
                string extras=offer.Loses.Length>0?"，注意补回"+Meal.Join(offer.Loses):"";
                list.Children.Add(LunchHeading("DRAFT    /    一次作战   ·   "+target,title,
                    total+" "+offer.Cost+" 锭，余 "+Meal.Count(offer.Left)+" 锭。补"+Meal.GainRoles(offer.Improves,offer.Assignment)+extras+"。"));
                string assign="组合示例    "+string.Join("，",offer.Picks.Select(id=>Name(id)+" 用 "+Meal.Skill(Name(id),offer.Assignment.Skills[id].Slot)));
                string adjust=Adjustments(view.Fit.Changes(offer.Assignment));
                list.Children.Add(WrapText(assign+(adjust==""?"":"。"+adjust)+"。",13,Skin.Light,M(0,0,0,7)));
                list.Children.Add(WrapText(slate.Hint,12,Skin.Second,M(0,0,0,8)));
                list.Children.Add(T("逐人比较    /    以下余额按单雇计算",12,Skin.Accent,true,M(0,0,0,6)));
            }
            else if(!rental&&slate.Options.Length>0){
                var what=HopeView(view,slate,aim,saved,next=>{if(!aim.Final&&next.Final)saved=aim;aim=next;Refresh();},out var decision,featured!=null);
                string idea=decision.Headline;
                verifyPrices=Meal.Black&&decision.Verify;
                bool next=grants.Next.Length>0;
                if(ForestExchange.RecruitNote(run) is {Length:>0} corn)
                    list.Children.Add(WrapText(corn,13,Skin.Light,M(0,3,0,7)));
                list.Children.Add(LunchHeading(featured==null?"DRAFT    /    希望试算":"DRAFT    /    自动排阵与预算",next?"先核下一位藏品归属":idea));
                if(canPlan){
                    var open=LunchButton("首波补位",()=>{contact=true;Refresh();},false,"接敌 · 打开");
                    open.ToolTip="分开算首张和两张总费用。比较已编队、替补和券面新人。";
                    var tools=new WrapPanel();tools.Children.Add(open);
                    if(!run.Done&&view.Target!=null)
                        tools.Children.Add(WaveEntry(waveHost,view,slate,aim,game,true));
                    if(EndingRoute.Selected(run).Length>0&&!run.Done)
                        tools.Children.Add(JunctionKey(waveHost,game,"招募",view,slate,aim));
                    list.Children.Add(tools);
                }
                if(prompt!=null)list.Children.Add(prompt);
                if(next)list.Children.Add(WrapText("仅按队伍与希望    /    "+idea,13,Skin.Accent,M(0,0,0,6)));
                if(Meal.CompareCounter(run,view,slate,aim) is {Length:>0} counters){
                    if(featured!=null)counters="自动排阵   /   "+counters;
                    var call=WrapText(counters,14,Skin.Accent,M(0,1,0,7));call.Uid="备战 · 对照";list.Children.Add(call);
                }
                if(Meal.UpgradeCue(run,view,slate,aim) is {Length:>0} stepUp){
                    var extra=WrapText(stepUp,13,Skin.Second,M(0,1,0,7));extra.Uid="备战 · 两步试算";list.Children.Add(extra);
                }
                if(featured is {} menu){
                    void Cue(string id,string text,string color){
                        var line=WrapText(text,13,color,M(0,1,0,4));line.Uid="满编 · "+id;list.Children.Add(line);
                    }
                    Cue("券首",menu.Summary,Skin.Accent);
                    Cue("留与换",menu.Against,menu.Top.Move.VerifyLoss?Amber:Skin.Light);
                    if(menu.TradeOff(menu.Top) is {Length:>0} less)Cue("原位余量",less,Amber);
                    list.Children.Add(SeatPicker(view,slate,menu.Top.Offer,aim,menu.Top));
                    if(menu.Runner is {} savedOffer){
                        Cue("低价",menu.Compare,Skin.Second);
                        if(menu.TradeOff(savedOffer) is {Length:>0} cost)Cue("低价余量",cost,Amber);
                        list.Children.Add(SeatPicker(view,slate,savedOffer.Offer,aim,savedOffer));
                    }
                }
                if(Meal.ReserveGap(run,view,slate,aim) is {Length:>0} shortfall){
                    var due=WrapText(shortfall,13,Amber,M(0,3,0,6));due.Uid="备战 · 留足后手";
                    list.Children.Add(due);
                }
                list.Children.Add(what);
                if(balance!=null)list.Children.Add(balance);
                if(slate.BudgetLine.Length>0)
                    list.Children.Add(WrapText(slate.BudgetLine,12,Skin.Second,M(0,0,0,6)));
                if(lunchKind==Meal.Voucher.Normal&&view.Unverified>0){
                    list.Children.Add(WrapText($"还有 {view.Unverified} 人未核实精英阶段，补齐后再看抓位。",12,Amber,M(0,0,0,4)));
                    list.Children.Add(FormationKey(game,"核实精英阶段"));
                }
                if((!Meal.Black&&!Catalog.Sui)||slate.Hint.Contains("战术")||slate.Hint.Contains("直升图标"))
                    list.Children.Add(WrapText(slate.Hint,12,Skin.Dim,M(0,0,0,6)));
            }
            else list.Children.Add(LunchHeading("DRAFT    /    "+(rental?"一次作战":"本局招募"),title,slate.Hint));
            if(slate.PriceSummary.Length!=0){
                var budgetText=WrapText(slate.PriceSummary,12,Skin.Second,M(0,0,0,6));
                budgetText.Uid="参谋 · 券面预算";
                budgetText.ToolTip="只数券面已核实价格，不把估价当实价。付得起还要看席位与实际短板。";
                list.Children.Add(budgetText);
            }
            if(Meal.RelicHint(view) is {Length:>0} reminder)
                list.Children.Add(WrapText(reminder,13,Skin.Second,M(0,0,0,7)));
            if(slate.Skipped.Length>0)list.Children.Add(WrapText("未匹配或冲突  "+string.Join("、",slate.Skipped),13,Amber,M(0,0,0,8)));
            var order=beneficiary==null?slate.Options:slate.Options.OrderByDescending(x=>ReferenceEquals(x,beneficiary)).ToArray();
            var firstDrop=Meal.EntryCosts.For(run);
            if(!rental&&!run.Done&&RelayWindow(view,slate,firstDrop,featured,aim) is {} relay)list.Children.Add(relay);
            var tiles=V();
            int nextCard=0;
            void RenderQuote(Meal.Quote q){
                bool pending=verifyPrices&&q.Spend&&!q.Quoted;
                var tone=q.Spend&&!pending?Skin.Accent:Skin.Second;
                var label=T((ReferenceEquals(q,beneficiary)?"目标 · ":"")+q.Verb+"   "+q.Name+(q.Ticket.Level is int level?" · Lv."+level:""),16,tone,true);
                label.Uid="留希望 · 排列 "+q.Name;
                if(beneficiary!=null)label.ToolTip=ReferenceEquals(q,beneficiary)?"本次点名置顶。券面和原始评分没变。":"按原队伍顺序，保留整笔目标预算。";
                var stamp=lunchQuote;
                var changes=Meal.OfferEdits(q,rental);
                Button cost=Pick(q.Pay,changes.Select(c=>c.Text),i=>{
                    if(stamp!=lunchQuote)return;
                    var updated=Meal.Requote(stamp,q.Name,changes[i].Token);
                    if(updated==null){caption.Text="先修正未匹配和冲突项，再单独改价。";return;}
                    names.Text=updated;lunchQuote=updated;Refresh();
                },q.Pay.Length>17?194:175);
                cost.ToolTip="按券面改标价或移除这名干员";
                Named(cost,"参谋 · 改价 "+q.Name);
                var extra=rental||aim.Here!=null&&beneficiary==null?"":Meal.Funding(q,Meal.Hope(run),Math.Clamp(Meal.Read(run).ReserveHope,0,999),aim);
                string check=pending?"待核价 · 点右侧估价，按券面选择实付希望。":"";
                string quoteAdvice=featured?.Advice(q)??q.Advice;
                if(!rental&&featured==null&&slate.Options.Length==1&&slate.Skipped.Length==0&&Meal.FreeReserve(q))
                    quoteAdvice="券面 0 希望，补位收益偏低。只录入了一人，若券上还有人选可补录再比";
                var reasoning=WrapText(check+quoteAdvice+(extra.Length>0?"   /   "+extra:""),13,Skin.Light,M(0,4));
                reasoning.Uid="参谋 · 招募理由 "+q.Name;
                var entry=V(Pair(label,cost),reasoning);
                PickArt.Lead(entry,PickArt.Face(q.Name,48,q.Fits&&q.Result.Bid.Eligible?q.Result.Slot:null),2);
                if(ResourceLine("operator",q.Name) is {Length:>0} advice)entry.Children.Add(WrapText(advice,12,Mint,M(0,2)));
                if(lunchKind is (Meal.Voucher.Normal or Meal.Voucher.Retrieved)&&Meal.BreachPreview(run,view,slate,q) is {Length:>0} handover){
                    var caution=WrapText(handover,12,Skin.Second,M(0,4));
                    caution.Uid="参谋 · 进阶换防 "+q.Name;
                    entry.Children.Add(caution);
                }
                if(!rental&&Meal.SnowPrep(run,view,q) is {Length:>0} terrain){
                    var snow=WrapText(terrain,13,Skin.Second,M(0,2,0,4));snow.Uid="备战 · 火山";
                    entry.Children.Add(snow);
                }
                if(!rental&&Meal.VoucherTerms(run,q) is {Length:>0} term){
                    var effect=WrapText(term,13,Skin.Second,M(0,2,0,4));effect.Uid="本券 · 价格 "+q.Name;
                    entry.Children.Add(effect);
                }
                if(!rental&&q.Result.Bid.Eligible&&q.Fits&&q.Result.Bid.CanField&&
                    firstDrop.Advice(q.Name,q.Grade,q.Result.Slot) is {Length:>0} bill){
                    var costHint=WrapText(bill,13,Skin.Second,M(0,4));
                    costHint.Uid="参谋 · 首放 "+q.Name;entry.Children.Add(costHint);
                }
                if(!rental&&q.Result.Bid.Eligible&&Meal.FormQuoted(run,run.CoachTicket,q.Ticket)){
                    var form=WrapText("升变进阶  ·  对应职业已解锁且本券确实出现才采用。仍按"+q.Name+"的技能安排，只计一人。",12,Skin.Second,M(0,4));
                    form.Uid="参谋 · 升变进阶";entry.Children.Add(form);
                }
                if(!rental&&q.Name=="艾丝黛尔"&&q.Fits&&q.Result.Bid.Eligible&&q.Result.Bid.CanField&&q.Grade>=1&&
                    (featured?.For(q)?.Move.Slot??q.Result.Slot)==1&&
                    view.Prep is {Certain:true,CanGuide:true,Stage:"ro5_b_10" or "ro5_b_10_b"}){
                    var temp=WrapText("定乾坤 · 若要临时接火，可核一技能和券价。附近八格有敌人倒下才回生命，高难另核承伤。",13,Skin.Second,M(0,4));
                    temp.Uid="备战 · 接火";entry.Children.Add(temp);
                }
                bool shownSpot=false;
                if(!rental&&q.Fits&&q.Result.Bid.Eligible&&view.Prep is {} assignment&&
                   Meal.TechCard(run,view,assignment,q.Name,q.Grade,q.Result.Slot) is {Length:>0} tip){
                    var point=WrapText(tip,13,Skin.Second,M(0,4));point.Uid="备战 · 技能 "+q.Name;entry.Children.Add(point);
                    shownSpot=Meal.Spotters(q.Name).Any(x=>x.Slot==q.Result.Slot);
                }
                if(!rental&&q.Counter is {} proof){
                    var point=WrapText(proof.Line+q.TieNote,13,proof.Clean?Skin.Accent:Skin.Second,M(0,4));
                    point.Uid="备战 · 本券 "+q.Name;entry.Children.Add(point);
                }
                if(!rental&&Meal.FullBench(view,q)&&featured?.For(q)==null)
                    entry.Children.Add(SeatPicker(view,slate,q,aim));
                if(!rental&&Meal.WishRecruit(run,q) is {Length:>0} wish){
                    var banner=WrapText(wish,13,Skin.Second,M(0,4));banner.Uid="美愿 · 券面 "+q.Name;entry.Children.Add(banner);
                }
                if(KeepHistory(q,aim,oldQuotes,Refresh) is {} compareOld)entry.Children.Add(compareOld);
                if(q.Returning)entry.Children.Add(WrapText("上次已离队。本次按新报价单独比较，获得后请到编队核实。",13,Skin.Second,M(0,3)));
                if(!rental&&Meal.LinkOnOffer(view,formation,q,run) is {Length:>0} link)
                    entry.Children.Add(WrapText(link,13,Skin.Accent,M(0,4)));
                if(!rental&&!shownSpot&&q.Result.Bid.Eligible&&q.Fits&&q.Result.Bid.CanField&&
                    Meal.RevealCue(run,view,q.Name,q.Grade,q.Result.Slot,q.Own) is {Length:>0} cover){
                    var reveal=WrapText(cover,13,Skin.Second,M(0,4));reveal.Uid="备战 · 反隐 "+q.Name;entry.Children.Add(reveal);
                }
                if(q.Eligibility!="")entry.Children.Add(WrapText("按本券与拟选技能   "+q.Eligibility,13,Skin.Accent,M(0,4)));
                if(RelicShelf.Line(q.Impact) is {Length:>0} subtitle){
                    var note=WrapText(subtitle,13,Skin.Second,M(0,5));
                    var effects=V();
                    void ShowImpact(bool expanded){
                        if(note.Parent is Panel old)old.Children.Remove(note);
                        effects.Children.Clear();
                        note.Text=RelicShelf.Line(q.Impact,expanded);
                        var items=q.Impact?.Effect?.Items??Array.Empty<RelicDraft.Insight>();
                        var keys=items.OrderByDescending(p=>p.HpPct<0||p.AttackPct<0||p.DefPct<0||p.SpeedPoints<0||p.Res<0)
                            .ThenByDescending(p=>p.Effective).Take(expanded?items.Length:1);
                        var icons=new WrapPanel{Margin=M(0,4,0,0)};
                        foreach(var impact in keys.DistinctBy(p=>p.Id)){
                            var item=RelicBridge.Here.FirstOrDefault(b=>b.Id==impact.Id&&b.Name==impact.Name);
                            if(item==null)continue;
                            var art=PickArt.Relic(item,32);art.ToolTip=impact.Detail;art.Margin=M(0,0,5,2);
                            icons.Children.Add(art);
                        }
                        if(icons.Children.Count==1){
                            icons.Margin=M(0,6,6,0);icons.VerticalAlignment=VerticalAlignment.Top;
                            effects.Children.Add(Left(icons,note));
                        }else{
                            if(icons.Children.Count>0)effects.Children.Add(icons);
                            effects.Children.Add(note);
                        }
                    }
                    ShowImpact(false);
                    var detail=LunchButton("看藏品影响",()=>{},false,"参谋 · 藏品 "+q.Name);
                    bool opened=false;
                    detail.Click+=(_,_)=>{opened=!opened;ShowImpact(opened);detail.Content=opened?"收起明细":"看藏品影响";};
                    var calc=LunchButton("按人试算",()=>{
                        var pane=game?pantryHud:pantryLog;pane.Page=3;pane.Who=q.Name;pane.Key="";pane.Filter=0;pane.Query="";
                        LunchTurn(game,5);
                    },false,"参谋 · 试算 "+q.Name);
                    entry.Children.Add(effects);entry.Children.Add(H(detail,calc));
                }
                string other=Meal.CompareSkills(q.Name,q.Result.EquivalentSlots);
                string auto=featured?.For(q) is {} bid&&bid.Move.Slot!=q.Result.Slot?"自动排阵  ·  ":"";
                if(q.Result.Slot is >0 && q.Result.Status!=Actionability.Invalid)
                    entry.Children.Add(WrapText(auto+Meal.Phase(q.Grade)+"   /   "+(other==""?Meal.Skill(q.Name,q.Result.Slot):other),12,Skin.Dim,M(0,4)));
                if(other==""&&q.Spend&&q.Result.Slot is int selected && Meal.Recovery(q.Name,selected) is {Length:>0} condition)
                    entry.Children.Add(WrapText(condition,12,Skin.Second,M(0,4)));
                if(q.Spend&&Adjustments(q.Result.Changes,BG.Identity(q.Name)) is {Length:>0} change)
                    entry.Children.Add(WrapText("同时调整    "+change,12,Skin.Second,M(0,4)));
                var tile=Boxed(entry,Skin.Tile,0,11,M(0,0,0,7));
                tile.BorderThickness=M(3,0,0,0);tile.BorderBrush=C(tone);
                tiles.Children.Add(tile);
            }
            // Compare the whole set first. Only construct WPF cards as needed.
            // A change of prices, selection or run replaces this panel entirely.
            void More(){
                int stop=Math.Min(order.Length,nextCard+24);
                while(nextCard<stop)RenderQuote(order[nextCard++]);
                if(stop==order.Length)return;
                int visible=stop;
                var more=LunchButton($"已比较 {order.Length} 人    ·    再显示 {Math.Min(24,order.Length-stop)} 人",()=>{
                    if(visible!=nextCard||!list.Children.Contains(tiles))return;
                    tiles.Children.RemoveAt(tiles.Children.Count-1);
                    More();
                },false,"参谋 · 展开更多券面");
                tiles.Children.Add(more);
            }
            if(order.Length>0){
                list.Children.Add(tiles);
                More();
            }
            if(slate.Hire?.Assignment.Limited==true||slate.Options.Any(x=>x.Result.Limited))
                list.Children.Add(WrapText("编队组合较多，已限制搜索量。换人前请核对未保留的职责。",12,Skin.Second,M(0,4)));
            if(!rental && slate.Options.Any(x=>!x.Quoted))
                list.Children.Add(WrapText("估价按本局难度与已选分队计算。特殊优惠、首张直升和额外限制按券面填写。",12,Skin.Dim,M(0,5)));
            if(slate.Options.Length>0)list.Children.Add(WrapText("只比较输入的候选，不会自动加入名单或扣费。",12,Skin.Dim,M(0,5)));
        }
        var type=Pick(Label(lunchKind),kinds.Select(Label),i=>{
            lunchKind=kinds[i];lunchSeats=3;lunchQuote="";LunchRefresh(game);
        },118);
        var seats=Pick("可雇 "+lunchSeats+" 人",new[]{"还可雇 1 人","还可雇 2 人","还可雇 3 人"},i=>{
            lunchSeats=i+1;LunchRefresh(game);
        },129);
        var config=new WrapPanel();config.Children.Add(rental?seats:job);
        if(kinds.Length>1)config.Children.Add(MarginOf(type,M(6)));
        var candidates=BG.Actors.Values.Where(a=>lunchKind==Meal.Voucher.Emergency||run.CoachTicket==""||
            (Catalog.Sami?IceVouchers.Allows(run.CoachTicket,a):a.job==run.CoachTicket)||
            (lunchKind is Meal.Voucher.Normal or Meal.Voucher.Retrieved)&&Meal.FormOption(run,run.CoachTicket,a))
            .OrderByDescending(a=>a.stars).ThenBy(a=>a.name,StringComparer.CurrentCulture).ToArray();
        var choose=Pick("加人",candidates.Select(a=>a.stars+"★ "+a.name),i=>{
            if(BG.ReadOffers(names.Text,out _).Any(t=>t.Name==candidates[i].name)){caption.Text="已在比较名单中，点价格可修改。";return;}
            names.Text=(names.Text.Trim()+" "+candidates[i].name).Trim();names.CaretIndex=names.Text.Length;
            lunchQuote=names.Text;Refresh();
        },83);
        config.Children.Add(MarginOf(choose,M(6)));
        config.Children.Add(MarginOf(LunchButton("清空",()=>{names.Clear();lunchQuote="";Refresh();}),M(6,0)));
        names.IsReadOnly=game;
        var compare=LunchButton("比较",()=>{lunchQuote=names.Text;Refresh();},true,"参谋 · 比较券面");compare.Height=36;compare.Margin=M(7,0,0,0);
        names.TextChanged+=(_,_)=>{aim=new();saved=new();verifyBalance=false;contact=false;oldQuotes.Clear();lunchQuote=names.Text;list.Children.Clear();list.Children.Add(WrapText("券面已改。按回车或点比较，重新核对。",13,Skin.Accent));};
        names.KeyDown+=(_,ev)=>{if(ev.Key==System.Windows.Input.Key.Enter){ev.Handled=true;Refresh();}};
        config.Children.Add(MarginOf(LunchButton("读券面",()=>_=ReadLunch(game,true,caption),false,"参谋 · 读券面"),M(4,0)));
        var intro=V(config,Gap(6),Pair(names,compare),caption);
        UIElement? pendingSheet=null;
        if(LiveCard is {Ticket:true} card){
            var use=LunchButton(card.Rental?"试算雇佣":"采用此券",()=>{
                if(!SameCard(card)){caption.Text="券面已过期，请重读。";return;}
                if(card.Rental){
                    if(!rental&&card.Count==null){
                        caption.Text="未读清剩余次数。请先切到应急雇佣，核对还能雇几人，再试算。";return;
                    }
                    lunchKind=Meal.Voucher.Emergency;
                    if(card.Count is >=1 and <=3)lunchSeats=card.Count.Value;
                    lunchQuote=string.Join(" ",card.Names);LunchRefresh(game);return;
                }
                if(rental){caption.Text="当前是普通招募券，请先切回对应券种。";return;}
                bool normal=Meal.Black&&lunchKind==Meal.Voucher.Normal;
                var accepted=normal?VoucherDraft.Ordinary(card):card.Names;
                bool omitted=accepted.Length!=card.Names.Length;
                if(omitted&&accepted.Length==0){caption.Text="本页需单独核对，原名单未动。临招和进阶用「逐个核」，同名形态用「加人」。";return;}
                names.Text=string.Join(" ",lunchKind==Meal.Voucher.Normal?accepted.Select(card.Candidate):accepted);lunchQuote=names.Text;
                if(omitted){caption.Text="已跳过特殊人选。临招和进阶用「逐个核」，同名形态用「加人」。请核实价。";Refresh();return;}
                caption.Text=card.Training.Count>0&&lunchKind==Meal.Voucher.Normal?"请核对姓名与 @等级，再填实价。例 骋风@60=0。级别不清可删去 @数字。":"已替换比较名单。按点选前的希望核对。先看招募或进阶，再填实价、临招与直升。";Refresh();
            },true,card.Rental?"参谋 · 试算雇佣":"参谋 · 采用此券");
            string prefix=card.Rental?"一战雇佣 · "+(card.Count is int left?"余 "+left+" 次":"次数待核")+"，请另填锭价。":"候选   ";
            var evidence=T(prefix+card.Details,13,Skin.Accent,false,M(8,5));
            evidence.ToolTip=card.Details+(card.Training.Count==0?"":" · 仅当前券面，等级待核，不代表精英阶段或专精。");
            var offers=WrapText(evidence.Text,13,Skin.Accent,M(8,5));offers.ToolTip=evidence.ToolTip;
            var row=CandidateRow(game,card,Left(use,PickArt.People(card.Names,offers)),names,caption,Refresh);
            if(Meal.Black&&!card.Rental&&lunchKind==Meal.Voucher.Normal&&(card.Page.Length>0||card.Promotions.Length>0))pendingSheet=row;
            else intro.Children.Add(row);
        }
        if(settings.TeamOnly){
            intro.Children.Add(LunchButton("改用本局已招名单",()=>LunchSet(game,s=>s.TeamOnly=false),true));
        }
        Refresh();
        waveHost.Children.Add(LunchBlock(Area(intro,Scroll(pendingSheet==null?list:V(pendingSheet,list))),LunchGaps(game,view),57));
        return waveHost;
    }
}
