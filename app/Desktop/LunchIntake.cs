using BG=Tide.BossGuide;
using WL=Tide.WindowsList;
using Read=Tide.RosterReader;

namespace Tide;

// A single screen's candidate list, never a union of tickets, squad pages or runs.
// Life is deliberately short. Only names and matching ticket-local level hints cross the view boundary.
internal sealed record LunchCard(string Topic,long RunId,string Source,string[] Names,long Tick,int? Count)
{
    internal string Note {get;init;}="";
    internal SquadPair.Proof? Pair {get;init;}
    internal string[] Extra {get;init;}=Array.Empty<string>();
    internal IReadOnlyDictionary<string,int> Training{get;init;}=new Dictionary<string,int>();
    internal string Candidate(string n)=>Training.TryGetValue(n,out int level)?n+"@"+level:n;
    internal string ReviewOnly{get;init;}="";
    internal string[] Promotions{get;init;}=Array.Empty<string>();
    internal VoucherLevels.Seen[] Page{get;init;}=Array.Empty<VoucherLevels.Seen>();
    internal string Details=>string.Join("、",Names.Select(n=>Training.TryGetValue(n,out var level)?n+" Lv."+level:n))+ReviewOnly.Replace("。。","。",StringComparison.Ordinal);
    internal bool Rental=>Source==Read.HireView;
    internal bool Ticket=>Rental||Source=="招募列表";
    internal bool Valid(Run r,long tick)=>!r.Done && r.Id==RunId && Catalog.Topic==Topic &&
        tick>=Tick && tick-Tick<=120000;
    internal string[] NewNames(Run r){
        if(Ticket)return Array.Empty<string>();
        var seen=BG.Members(r).Select(BG.Identity).ToHashSet();
        return Names.Where(n=>!seen.Contains(BG.Identity(n))).ToArray();
    }
    internal static LunchCard? From(Run r,Read.Result? read,long tick)
    {
        if(r.Done||read==null||read.Names.Length is <1 or >20)return null;
        bool hire=read.Source==Read.HireView&&Catalog.Topic=="blackflow";
        if(hire&&read.Names.Length>8)return null;
        bool ticket=hire||read.Source=="招募列表";
        if(!ticket&&(!read.Eligible || read.Source is not ("编队" or "入队" or "获得或进阶")))return null;
        var known=read.Names.Select(BG.Canon).Where(BG.Actors.ContainsKey).Distinct().ToArray();
        if(known.Length==0||!ticket&&(read.Source=="编队"?known.Length<2:known.Length!=1))return null;
        // Do not pick a form or an OCR tie on the player's behalf.
        known=known.GroupBy(BG.Identity).Where(g=>g.Count()==1).Select(g=>g.Single()).ToArray();
        if(known.Length==0||!ticket&&read.Source=="编队"&&known.Length<2)return null;
        return new(Catalog.Topic,r.Id,read.Source,known,tick,hire?read.HireSeats:read.Expected??read.Review?.Count){
            Promotions=ticket&&!hire&&Catalog.Topic=="blackflow"?read.VisiblePromotions.ToArray():Array.Empty<string>(),
            Page=ticket&&!hire&&Catalog.Topic=="blackflow"?read.ReviewCards.ToArray():Array.Empty<VoucherLevels.Seen>(),
            ReviewOnly=(ticket&&!hire&&Catalog.Topic=="blackflow"&&read.SupplementaryHints.Length>0?
                "。另见 "+string.Join("、",read.SupplementaryHints)+"（未加入）。":"")+
                (ticket&&!hire&&Catalog.Topic=="blackflow"?VoucherDraft.Alerts(read.ReviewCards,read.UnnamedFree,read.CheckFreeRows,read.FreeSpots)+VoucherDraft.Advances(read.VisiblePromotions,read.UnreadPromotions):""),
            Training=known.Where(n=>ticket&&!hire&&Catalog.Topic=="blackflow"&&BG.Identity(n)!="阿米娅"&&read.Training.ContainsKey(n)).ToDictionary(n=>n,n=>read.Training[n]),
            Pair=read.Source=="编队"&&read.Review?.Pair is {} p&&p.Marks.All(m=>known.Contains(m.Name))?p:null,
            Note=read.Review?.Note??"",Extra=read.Review?.Extra??Array.Empty<string>()};
    }
}

public sealed partial class Shell
{
    // A stale adoption button must disappear even while a text editor has
    // focus. Do not rebuild the page or change an already adopted comparison.
    WeakReference<UIElement>? ticketDeskRow,ticketHudRow;
    UIElement WatchTicketRow(UIElement row,bool game){
        if(game)ticketHudRow=new(row);else ticketDeskRow=new(row);
        return row;
    }
    LunchCard? activeLunch;
    LunchCard? lunchIntake{
        get=>activeLunch;
        set{
            if(activeLunch?.Ticket==true&&!ReferenceEquals(activeLunch.Names,value?.Names)){
                if(ticketDeskRow?.TryGetTarget(out var desk)==true)desk.Visibility=Visibility.Collapsed;
                if(ticketHudRow?.TryGetTarget(out var hud)==true)hud.Visibility=Visibility.Collapsed;
                ticketDeskRow=ticketHudRow=null;
            }
            activeLunch=value;
        }
    }
    readonly SquadEvidence formationEvidence=new();
    string formationNote="",formationShown="";
    void ClearSquadCard(){
        if(lunchIntake?.Source=="编队")lunchIntake=null;
        foreach(var k in coachInbox.Where(p=>p.Value=="编队").Select(p=>p.Key).ToArray())coachInbox.Remove(k);
        coachSquad=Array.Empty<string>();coachExpected=coachStrips=null;
    }
    void ForgetFormation()
    {
        receipts.Clear();displayedReceipt=null;formationEvidence.Reset();formationNote=formationShown="";lunchIntake=null;
        crewDesk.Forget();crewHud.Forget();crewUndoBefore=null;ForgetCampaign();
        ClearSquadCard();
        if(coachReplace){coachSearch="";coachReplace=false;}
    }
    // Apply on the UI thread once for the actual captured frame, before the
    // traditional coach and the advisor consume the exact same candidate set.
    Read.Result CheckFormation(Read.Result hit,bool imported)
    {
        if(hit.Review!=null||run.Done)return hit;
        if(imported)ForgetFormation();
        if(hit.Panel==null&&hit.Source!="编队"){formationEvidence.BreakSlots();return hit;}
        var sample=hit.Panel??new SquadEvidence.Sample(0,0,default,Array.Empty<string>());
        long handle=imported||hit.Panel==null?0:target?.Handle.ToInt64()??0;
        sample=sample with{Observed=sample.Observed??Array.Empty<SquadEvidence.Label>()};
        var baseNames=hit.Source=="编队"?SquadLabels.Independent(hit.Names):Array.Empty<string>();
        var review=formationEvidence.Observe(Catalog.Topic,run.Id,handle,sample,baseNames,
            hit.Expected,hit.Strips,BG.Members(run));
        var pair=formationEvidence.Pair.Observe(sample,review,handle,sample.Marks.Length>0?CrewStamp(run):"");
        if(pair!=null)review=review with{Pair=pair};
        else if(handle!=0&&sample.Marks.Length>0&&!review.Blocked&&review.Count!=null&&review.Check.Length==0)
            review=review with{Recheck=true,Note="请停留在编队页，再读一帧核对姓名和精英。"};
        var names=SquadLabels.Independent(review.Names);
        bool valid=names.Length>=2&&!review.Blocked;
        formationNote=review.Note;
        if(!valid)ClearSquadCard();else formationShown="";
        return hit with{Names=valid?names:Array.Empty<string>(),Eligible=valid,Review=review,Panel=null,
            Source=valid?"编队":"编队待核",Strips=review.Count??hit.Strips};
    }
    // A fresh fragment is sufficient evidence of leaving the voucher, even
    // though it cannot drive a route. Do not infer a recruit or clear typed text.
    static bool PastTicket(Reading read)
    {
        if(read.RosterCandidates?.Source is Read.SwapView or Read.LoadingView or Read.RecapView or Read.HireNotice)return true;
        if(read.Glimpse!=null||read.MovementPanel||read.RosterCandidates?.Opening!=null)return true;
        if(read.Width<=0||read.Height<=0)return false;
        foreach(var w in read.Words){
            if(w.text.Replace(" ","") is not ("已领取所有奖励" or "已領取所有奖励"))continue;
            var x=(w.x+w.w*.5)/read.Width;var y=(w.y+w.h*.5)/read.Height;
            if(x is >=.34 and <=.66 && y is >=.35 and <=.70)return true;
        }
        return false;
    }
    void RetireTicket()
    {
        if(lunchIntake?.Ticket!=true)return;
        lunchIntake=null;
        if(lunchTab!=1)return;
        if(currentPage==LunchIndex&&!previewHud&&System.Windows.Input.Keyboard.FocusedElement is not TextBox)Nav(LunchIndex);
        if(floating&&mode=="参谋")RefreshHud();
    }
    Reading CheckFormation(Reading read,bool manual,bool fromFile)
    {
        if(fromFile)ForgetFormation();
        if(run.Done||read.Map!=null||read.Match!=null||read.Event!=""||read.Ambiguous||read.Prompt!=""||PastTicket(read)){
            receipts.Interrupt();formationEvidence.BreakSlots();formationNote=formationShown="";
            if(read.RosterCandidates?.Source is Read.SwapView or Read.RecapView)ClearSquadCard();
            if(read.Prompt!=""||read.Ambiguous)ClearSquadCard();
            return read;
        }
        var hit=read.RosterCandidates??Read.Identify(read.Words,read.Width,read.Height,manual);
        if(hit.Contact){
            receipts.Interrupt();formationEvidence.BreakSlots();formationNote=formationShown="";
            return read with{RosterCandidates=hit,Message=hit.ContactSummary};
        }
        if(hit.Panel==null&&hit.Source!="编队"){
            formationEvidence.BreakSlots();
            if(hit.Source=="招募列表"||TicketEvidence.Arrival(hit)){
                var guarded=CheckReceipt(hit,fromFile);
                return read with{RosterCandidates=guarded,Message=guarded.Source=="到达待核"?
                    "到达记录待核 · 本局参谋 → 招募":read.Message};
            }
            if(hit.Source==Read.AssistantView)receipts.Interrupt();
            return read;
        }
        var result=CheckReceipt(CheckFormation(hit,fromFile),fromFile);
        var msg=result.Eligible?"编队 · "+result.Names.Length+" 名候选，请到本局参谋核对。":formationNote;
        return read with{RosterCandidates=result,Message=msg};
    }
    LunchCard? LiveCard=>lunchIntake is {} card&&card.Valid(run,Environment.TickCount64)?card:null;
    bool RememberLunch(Read.Result? hit)
    {
        var card=LunchCard.From(run,hit,Environment.TickCount64);
        if(card==null){
            // A blank transition neither proves a new ticket nor renews the
            // old one. An unreadable new list must invalidate the old button.
            if(hit?.Contact==true||hit is {Source:"招募列表" or "编队" or "入队" or "获得或进阶"} || hit?.Panel!=null)RetireTicket();
            return false;
        }
        var prior=LiveCard;
        if(prior!=null&&prior.Pair==null&&card.Pair==null&&prior.Source==card.Source&&prior.Count==card.Count&&prior.Note==card.Note&&prior.Extra.SequenceEqual(card.Extra)&&prior.Names.SequenceEqual(card.Names)&&prior.Details==card.Details&&prior.Page.SequenceEqual(card.Page)){
            // Renew only the timestamp so a displayed button remains tied to its source.
            lunchIntake=prior with{Tick=card.Tick};return false;
        }
        lunchIntake=card;return true;
    }
    bool SameCard(LunchCard card)=>LiveCard is {} current&&ReferenceEquals(card.Names,current.Names);
    void ObserveLunch(Reading read)
    {
        // A failed or blank contact sheet must not extend the last rental list.
        if(lunchIntake?.Rental==true&&(read.RosterCandidates?.Source!=Read.HireView||
            read.Ambiguous||read.Prompt!=""))RetireTicket();
        if(PastTicket(read)){
            RetireTicket();
            return;
        }
        if(TicketAssist.Conflict(read))RetireTicket();
        bool ready=read.Map==null&&read.Match==null&&!read.Ambiguous&&read.Prompt==""&&read.Event==""&&!run.Done;
        if(!ready){
            if(read.Map!=null||read.Match!=null||read.Event!=""||run.Done){
                RetireTicket();
                lunchIntake=null;
            }
            return;
        }
        var hit=read.RosterCandidates??Read.Identify(read.Words,read.Width,read.Height,false);
        if((hit.Contact||hit.Source=="招募列表")&&TicketAssist.Conflict(read))return;
        bool update=!ReferenceEquals(CurrentReceipt,displayedReceipt);
        displayedReceipt=CurrentReceipt;
        if(!RememberLunch(hit)&&!update){
            if(hit.Source!="编队待核"||formationShown==formationNote)return;
            formationShown=formationNote;
        }else formationShown="";
        if(lunchTab!=(LiveCard?.Ticket==true?1:3)&&lunchTab!=6&&!(update&&lunchTab is 1 or 3))return;
        if(currentPage==LunchIndex&&!previewHud&&System.Windows.Input.Keyboard.FocusedElement is not TextBox)Nav(LunchIndex);
        if(floating&&mode=="参谋")RefreshHud();
    }
    async Task ReadLunch(bool game,bool ticket,TextBlock note)
    {
        if(busy){note.Text="正在读取上一帧，稍后再试。";return;}
        if(testing||example||target==null||!WL.Alive(target)||WL.IsIconic(target.Handle)){
            if(ticket)RetireTicket();
            note.Text="未连接可读的游戏窗口，仍可手填。";return;
        }
        var t=target;var key=epoch;var owner=run;string theme=Catalog.Topic;busy=true;manualEpoch=key;
        var deadline=new LiveFrameDeadline(Environment.TickCount64);
        note.Text="正在本机读取…";
        try{
            var image=await GrabGame(t,manual:true);
            if(image==null)throw new InvalidOperationException();
            var shot=await deadline.Run(async()=>{
                var words=await LocalVision.Read(image);
                deadline.Check();
                return await Read.ReadFrame(image,words,true);
            });
            if(key!=epoch||closed||!WL.Alive(t)||owner!=run||theme!=Catalog.Topic||run.Done)return;
            VerifyWindow(t);
            deadline.Check();
            WindowAvailable();
            if(shot.Source is Read.RecapView or Read.SwapView){
                receipts.Interrupt();formationEvidence.BreakSlots();RetireTicket();ClearSquadCard();
                note.Text=shot.Source==Read.RecapView?Read.RecapNotice:"正在切换编队，请回到编队总览后重读。";return;
            }
            if(shot.Source is Read.LoadingView or Read.HireNotice){
                receipts.Interrupt();formationEvidence.BreakSlots();RetireTicket();
                note.Text=shot.Contact?shot.ContactSummary:"正在载入作战，底部提示不是招募券。";return;
            }
            if(shot.Source==Read.HireView){
                receipts.Interrupt();formationEvidence.BreakSlots();
                RememberLunch(shot);
                note.Text=shot.ContactSummary;
                if(lunchTab==1&&(game?mode=="参谋":currentPage==LunchIndex))LunchRefresh(game);
                return;
            }
            if(shot.Opening is {} opening){
                receipts.Interrupt();formationEvidence.BreakSlots();
                RetireTicket();
                note.Text=opening.Summary+(ticket?"。进入干员列表后再读券面。":"。请打开编队页再读。");
                return;
            }
            shot=CheckReceipt(CheckFormation(shot,false),false);
            if(ticket&&(shot.Source!="招募列表"||shot.Names.Length==0))RetireTicket();
            if(shot.Source=="到达待核"){
                note.Text="到达记录待核，请到本局参谋的招募或本局设置页核对。";
                if(lunchTab is 1 or 3&&(game?mode=="参谋":currentPage==LunchIndex))LunchRefresh(game);
                return;
            }
            if(shot.Source=="编队待核"){
                note.Text=formationNote;
                if(lunchTab==6&&(game?mode=="参谋":currentPage==LunchIndex))LunchRefresh(game);
                return;
            }
            if(shot.Source==Read.AssistantView){note.Text="读到助手自身，请切换到游戏界面。";return;}
            if(LunchCard.From(run,shot,Environment.TickCount64)==null){
                if(ticket)RetireTicket();
                note.Text=ticket?"请等券面文字完整显示，或直接填入候选名。":"请停在有多张干员名牌的编队界面。";return;
            }
            RememberLunch(shot);
            if(LiveCard?.Ticket!=ticket){
                note.Text=ticket?"读到编队候选，请到本局设置核对。":"读到券面，仅可用于招募比较。";return;
            }
            if((lunchTab==(ticket?1:3)||!ticket&&lunchTab==6)&&(game?mode=="参谋":currentPage==LunchIndex))LunchRefresh(game);
        }catch(LiveFrameDeadline.Expired){
            if(key!=epoch||closed||owner!=run||t!=target||theme!=Catalog.Topic||run.Done)return;
            receipts.Interrupt();formationEvidence.BreakSlots();RetireTicket();
            note.Text="本帧识别耗时过长，已丢弃。请重新读取或手动填写。";
        }catch(Exception ex)when(ex is not OutOfMemoryException){
            if(key==epoch&&!closed&&owner==run&&t==target){
                formationEvidence.BreakSlots();
                if(ticket)RetireTicket();
                if(ex is GameCapture.FrameSizeException)WindowProblem("取图失败 · "+ex.Message);
                note.Text=ex is GameCapture.FrameSizeException?ex.Message:"未取得清晰画面。可重新读取或手动填写。";
            }
        }finally{
            manualEpoch=null;busy=false;
            if(key==epoch&&!closed&&owner==run&&t==target){
                nextCapture=Environment.TickCount64+1900;
                if(!focused||!autoScan)capture?.Reset();
            }
        }
    }
    void LunchCandidates(StackPanel dest,bool game,bool editable,TextBlock note)
    {
        if(LiveCard is not {Ticket:false} card)return;
        var names=card.NewNames(run);if(names.Length==0)return;
        string count=card.Count is int total&&total>card.Names.Length?" · 未读全 "+total+" 人":"";
        if(card.Note!="")dest.Children.Add(WrapText(card.Note,12,Skin.Dim,M(0,4)));
        dest.Children.Add(WrapText(card.Source+"候选"+count+"   点姓名确认加入，精英阶段另核。",13,Skin.Second,M(0,3,0,7)));
        var options=new WrapPanel();
        foreach(string name in names){
            var pick=LunchButton("＋ "+name,()=>{
                if(!SameCard(card)){note.Text="候选已更新或过期，请重读。";return;}
                if(!card.NewNames(run).Contains(name))return;
                LunchSave(game,r=>LunchCoach.AddMember(r,name,-1));
            },false,"参谋 · 核对姓名 "+name);
            pick.IsEnabled=editable;options.Children.Add(pick);
        }
        dest.Children.Add(options);
    }
}
