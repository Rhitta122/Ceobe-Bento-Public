using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;
using Hit=Tide.RosterReader.Result;

namespace Tide;
public sealed partial class Shell
{
    readonly TicketEvidence receipts=new();
    TicketEvidence.Note? displayedReceipt;
    TicketEvidence.Note? CurrentReceipt=>!run.Done?
        receipts.Current(Catalog.Topic,run.Id,target?.Handle.ToInt64()??0,Environment.TickCount64):null;

    Hit CheckReceipt(Hit hit,bool imported){
        var output=receipts.Observe(Catalog.Topic,run.Id,imported||run.Done?0:target?.Handle.ToInt64()??0,hit,run);
        if(output.Source=="到达待核"||TicketEvidence.Arrival(hit)){
            lunchIntake=null;ClearSquadCard();
            foreach(var key in coachInbox.Keys.Where(k=>coachInbox[k] is "入队" or "获得或进阶").ToArray())coachInbox.Remove(key);
        }
        if(output.Source=="编队待核"&&hit.Source=="编队"){
            ClearSquadCard();formationNote=output.Review?.Note??"到达记录与编队姓名有冲突，请手动核实。";
        }
        return output;
    }

    static bool CanRecord(Run owner,TicketEvidence.Note note){
        if(!note.Complete||owner.Done||!BG.Actors.TryGetValue(note.Name,out var actor))return false;
        string? prior=BG.Members(owner).FirstOrDefault(n=>BG.Identity(n)==BG.Identity(note.Name));
        if(note.Verb=="招募")return prior==null;
        return note.Verb=="进阶"&&prior==note.Name&&BG.Top(actor)==2&&
            (note.Recovery is {} proof?proof.Current(owner,note.Name):BG.Rank(owner,note.Name)==1)&&
            Meal.Status(owner,note.Name) is Meal.Duty.Normal or Meal.Duty.Checked&&
            Meal.Ready(owner,Meal.Target(owner)).Contains(note.Name);
    }
    UIElement TicketNotice(bool game,TicketEvidence.Note note){
        var owner=run;
        bool promote=note.Verb=="进阶";
        string title=note.Complete?note.Verb+"待核   /   "+note.Name:"到达记录待核";
        bool ready=CanRecord(owner,note);
        bool back=note.Complete&&Meal.CanRehire(owner,note.Name);
        string next=!note.Complete?"尚未记入本局。":back?"上次已离队。若本次确实重新获得，请到编队核实选择招募方式。":!ready?"与当前档案不符，请到本局设置核对姓名、阶段和资格。":
            note.Recovery!=null?"原精英待核。确认本次已进阶后只记精二，不增加人数，不扣希望。":
            promote?"只更新为精二，人数不变。希望请另核。":"仅记为已招。精英、希望和编队分别核对。";
        var feedback=WrapText(note.Reason+next,13,Skin.Dim,M(0,3,0,8));
        bool Fresh()=>run==owner&&!closed&&!owner.Done&&ReferenceEquals(CurrentReceipt,note);
        bool editable=storyTrial==null&&!owner.Done;
        var row=new WrapPanel();
        if(ready){
            var accept=LunchButton(promote?"已核实精二":"已核实招募",()=>{
                if(!Fresh()||storyTrial!=null||!CanRecord(owner,note)){
                    feedback.Text="到达记录已变化，请按本局名单重新核实。";return;
                }
                receipts.Dismiss();
                LunchSave(game,r=>{
                    if(!CanRecord(r,note))return;
                    Meal.AddMember(r,note.Name,promote?2:-1);
                });
            },true,"到达 · 确认");
            accept.IsEnabled=editable;row.Children.Add(accept);
        }
        if(!back&&lunchTab!=3)row.Children.Add(LunchButton("核对本局",()=>LunchTurn(game,3),false,"到达 · 核实"));
        row.Children.Add(LunchButton("忽略",()=>{
            if(!Fresh())return;
            receipts.Dismiss();LunchRefresh(game);
        },false,"到达 · 忽略"));
        return Boxed(V(T(title,14,ready?Skin.Accent:Skin.Second,true),feedback,row),Skin.Tile,0,10,M(0,0,5,8));
    }
}
