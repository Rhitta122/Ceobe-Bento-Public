using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

// Only explicit route confirmations are stored. Prices and hypotheses for
// contemplated transactions live in ChainSheet and never enter the run.
public sealed class BlackChainNote
{
    public long Owner {get;set;}
    public bool Marked {get;set;}
    public bool EvidenceLock {get;set;}
    public bool WithoutTuning {get;set;}
    public string At {get;set;}="";
    public string Disc {get;set;}="";
    public int? Quote {get;set;}
    public bool Pay {get;set;}
}

internal static partial class LunchCoach
{
    internal sealed record ChainState(int Floor,bool Second,bool Third,bool Other,bool Conflict,
        bool Alpha,bool Beta,bool Sent,bool Beacon,bool Marked,bool Locked,bool Untuned,int? Price,bool Pay)
    {
        internal bool Fourth {get;init;}
        internal bool First {get;init;}
        internal bool HasFourth=>Fourth||FirstFour;
        internal bool FirstFour {get;init;}
        internal bool MainOnly=>First;
        internal bool CanLocate=>Second&&(!Other||Fourth)&&!Conflict;
        internal bool Pair=>Second&&Third&&!Other&&!Conflict;
        internal int Discs=>(Alpha?1:0)+(Beta?1:0);
        internal int DeployTax=>(Alpha?2:0)+(Beta?3:0);
        internal bool OfferAllowed=>CanLocate&&!Locked&&!Marked&&Discs==1&&Floor==5;
        internal int Fee=>OfferAllowed&&Price==50&&Pay?50:0;
        internal string[] Guide(bool spent=false){
            var notes=new List<string>();
            if(Locked)return new[]{"已保护证据。先按本战阵容打完，不再规划补买、派遣或换路。"};
            if(!MainOnly&&(!Second&&!Third||Other&&!Fourth))return new[]{"在结局路线里选二、三或二三连打。其他目标下不额外留锭。"};
            if(Conflict)return new[]{"救助探险者与派人找树源冲突，先核对已确认的信物和步骤。"};
            if(spent)notes.Add(PursuitNotice+" 定位的报价与预留只作记录。");
            if(MainOnly)notes.Add("保留原五层首领。即使带双盘也不用定位，不要保护证据。");
            if(Fourth)notes.Add("二接四只共用五层定位和入战确认。六层熄日请另看连打取舍。");
            if(Floor is <1 or >6)return new[]{"先核对所在层与路线。"};
            if(Second&&Floor<=5){
                if(Discs==0){
                    notes.Add(Floor==5?"已到五层，尚未确认沙盘。核实入口再排第二结局。":
                        "二至四层找「线人」取 α。"+(Floor<=3?"前三层商店留意 β，看到实价再买。":""));
                }else{
                    notes.Add("沙盘使部署费用合计 +"+DeployTax+"。先核对首轮回费和接线。");
                    if(Floor==5){
                        notes.Add(Marked?"目标已标记，按标记核对「窥视箱中」。不再预留定位费。":
                            Discs==2?"双沙盘会标记「窥视箱中」，不需要另付定位费。":
                            Fee>0?"已按你的选择额外预留 50 锭。实际支付后请核对新余额并确认标记。":
                            Price==50?"已见 50 锭的定位选项。先比较剩余行动力与探索路线，尚未预扣。":
                            "三个命运所指外观相同。遇到「好奇心与死」并看清定位价再决定。");
                        if(!spent)notes.Add("在「窥视箱中」选保护证据前先完成招募、补给和整队。准备不足可先暂离，按标记再回来。");
                    }
                }
            }
            if(Third){
                if(!Beacon)notes.Add(Floor>5?"核对实际终局与信标，不能据已选目标推定进入六层。":
                    Sent?"已派人找树源。下层分别核实归队、怦然信标和 2 希望，不提前计入。":
                    Floor<=4?"二至四层留意「先行一步」。派人找树源前核对留下谁接线。":"信标未确认，先核实能否进入六层。");
                else notes.Add("信标使我方生命 −40%，敌方生命 +20%。先查承伤、双治疗和持续输出。");
                if(Untuned)notes.Add("按无削弱准备，保留资源，不安排调谐支出。");
                else if(Beacon)notes.Add(Floor<6?"削弱是可选项。交出全部锭或随机自然物前，核对下一战用度。":"只核对手里确有的调谐材料。");
            }
            if(Floor==6)notes.Add("改用第六层实读资源。上层的行动力、报价和人员去留都要重核。");
            else if(Pair)notes.Add("分开准备两场首领战，结算只记录实际终局。");
            return notes.ToArray();
        }
    }
    static string ChainPosition(Run r)=>r.Map is {} b&&b.floor==r.Floor?Current(b):"层"+r.Floor;
    internal static BlackChainNote? ChainNote(Run r)=>Black&&Read(r).BlackPlan is {} q&&q.Owner==r.Id?q:null;
    internal static ChainState Chain(Run r){
        var g=Black&&!r.Done?EndingRoute.Selected(r):Array.Empty<int>();
        var bag=EndingRoute.Possessions(r);
        var n=ChainNote(r);
        bool two=g.Contains(2),three=g.Contains(3);
        bool a=bag.Contains("沙盘α"),b=bag.Contains("沙盘β");
        bool sent=EndingRoute.Recorded(r,"3.0")>=0;
        bool conflict=three&&(bag.Contains("谒日之祈")||bag.Contains("祭日之契")||
            EndingRoute.Recorded(r,"4.0")>=0||EndingRoute.Recorded(r,"4.1")>=0);
        bool fourth=two&&!three&&g.Contains(4)&&g.Length==2;
        bool first=g.Contains(1)&&!two;
        bool oneFour=first&&g.Contains(4);
        conflict|=(fourth||oneFour)&&EndingRoute.Block(r,EndingBook.All[3])!="";
        bool locked=Black&&!r.Done&&n?.EvidenceLock==true&&r.Floor==5;
        bool same=n!=null&&n.At==ChainPosition(r)&&n.Disc==(a?"α":"")+(b?"β":"")&&r.Floor==5;
        return new(r.Floor,two,three,g.Any(x=>x is not (2 or 3)),conflict,a,b,sent,bag.Contains("怦然信标"),
            n?.Marked==true||EndingRoute.Recorded(r,"2.1")>=0,locked,n?.WithoutTuning==true,same?n!.Quote:null,same&&n!.Pay){Fourth=fourth,First=first,FirstFour=oneFour};
    }
    internal static void ClearQuote(BlackChainNote? q){
        if(q==null)return;
        q.At=q.Disc="";q.Quote=null;q.Pay=false;
    }
    internal static void DropOldOffer(Run r){
        if(ChainNote(r) is not {Quote:not null} note)return;
        var current=Chain(r);
        if(!current.OfferAllowed||current.Price!=50)ClearQuote(note);
    }
    internal enum ChainAction { Quote, Pay, Mark, Lock, NoTuning }
    internal static bool RouteChoice(Run r,ChainAction action){
        if(!Black||r.Done||r.Floor is <1 or >6)return false;
        var f=Chain(r);
        if(action==ChainAction.Pay&&(!f.OfferAllowed||f.Price!=50)||
           action==ChainAction.Quote&&!f.OfferAllowed||
           action==ChainAction.Mark&&(f.Locked||f.Floor!=5||!f.CanLocate||f.Discs!=1||EndingRoute.Recorded(r,"2.1")>=0)||
           action==ChainAction.Lock&&!f.Locked&&(f.Floor!=5||!f.CanLocate||f.Discs<1)||
           action==ChainAction.NoTuning&&(!f.Third||f.Locked||f.Other&&!f.First||f.Conflict)||!Enum.IsDefined(typeof(ChainAction),action))return false;
        var s=Edit(r);var q=s.BlackPlan=ChainNote(r)??new(){Owner=r.Id};
        string message;
        switch(action){
            case ChainAction.Quote:
                ClearQuote(q);
                if(f.Price!=50){q.At=ChainPosition(r);q.Disc=f.Alpha?"α":"β";q.Quote=50;}
                message=q.Quote==50?"好奇心与死 · 已见定位价 50 锭":"已撤回定位报价";break;
            case ChainAction.Pay:
                q.Pay=!q.Pay;message=q.Pay?"选择付费定位 · 另留 50 锭":"不预留定位费";break;
            case ChainAction.Mark:
                q.Marked=!q.Marked;
                if(q.Marked&&f.Fee>0)s.Stale=true;
                ClearQuote(q);message=q.Marked?"已核目标标记 · 请核对余额":"目标标记待核";break;
            case ChainAction.Lock:
                q.EvidenceLock=!q.EvidenceLock;
                if(q.EvidenceLock)ClearQuote(q);
                message=q.EvidenceLock?"已保护证据 · 本战停止补买":"撤回锁战记录 · 仅修正便当";break;
            default:
                q.WithoutTuning=!q.WithoutTuning;
                message=q.WithoutTuning?"本局不安排削弱":"按实际材料核对调谐";break;
        }
        r.Log("连打 · "+message);return true;
    }
    internal static bool ChainLocked(Run r)=>!r.Done&&r.Floor==5&&ChainNote(r)?.EvidenceLock==true;
    internal static int MarkerReserve(Run r)=>ChainNote(r)?.Pay==true?Chain(r).Fee:0;
    internal static string MoneyHint(Run r,int reserve)=>MarkerReserve(r)>0?"其中 50 锭用于定位，另留手填的 "+Math.Clamp(Read(r).ReserveGold,0,999)+" 锭。":
        reserve>Read(r).ReserveGold?"已包含救人所需的 10 锭。":"";
    internal static bool NeedsFloorRead(Run r)=>Black&&Read(r).BalanceFloor>0&&Read(r).BalanceFloor!=r.Floor;
    internal static void Crossed(Run r,Board? last,Board b){
        if(!Black||r.Done)return;
        bool floor=r.Floor>0&&b.floor!=r.Floor||last!=null&&last.floor!=b.floor;
        var note=ChainNote(r);
        if(note!=null&&(floor||note.Quote!=null&&note.At!=Current(b))){
            ClearQuote(note);
            if(floor){note.Marked=false;note.EvidenceLock=false;}
        }
        if(floor&&(r.Lunch!=null||r.GoldOverride!=null||r.HudStats.Count>0)){
            var s=Edit(r);
            s.BalanceFloor=last!=null&&last.floor!=b.floor?last.floor:r.Floor;
            s.Stale=true;
        }
    }
}
