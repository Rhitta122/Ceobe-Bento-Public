using System.Windows.Controls.Primitives;
using static Tide.V2;
namespace Tide;

public sealed partial class Shell {
    // This is a preview, scoped to a single run. The live image may change during review.
    sealed record HeldPage(Run Owner,HeldSheet Sheet,DateTime Seen,bool Import){
        internal readonly string Topic=Catalog.Topic;
        internal string[] Devices=Array.Empty<string>();
        internal HashSet<string> Skip=new();
        internal HashSet<string> CheckUse=new(StringComparer.Ordinal);
        // A later edit from the other surface cannot select a formerly owned item.
        internal HashSet<string> RecordedAtOpen=new(StringComparer.Ordinal);
    }
    HeldPage? lastHeld,deskHeld,hudHeld;
    bool InThisRun(HeldPage? state)=>state!=null&&state.Topic==Catalog.Topic&&!run.Done&&ReferenceEquals(state.Owner,run);
    HeldPage? PendingHeld=>InThisRun(lastHeld)?lastHeld:null;
    void ClearHeld(){lastHeld=deskHeld=hudHeld=null;ClearMarket();}
    // Keep legacy entries (including pre-ID, unquoted names) consistent with
    // RecordRelic. A batch may add a new acquisition, never alter an old one.
    static bool InBag(Run r,Item i)=>r.Bag.Any(g=>!g.used&&(
        g.type==i.type&&(g.id==i.id||g.name==i.name)||
        (g.id==i.id||string.IsNullOrWhiteSpace(g.id))&&RelicBridge.Match(g)?.Id==i.id));
    // Some effects stay visible on the inventory page after they have fired.
    // A title is not proof that the next voucher can still use it.
    internal static bool UseNeedsCheck(Run r,Item i)=>
        i.id is "rogue_3_relic_legacy_162" or "rogue_4_relic_explore_1" or "rogue_5_relic_legacy_86"
            or "rogue_6_relic_legacy_94" or "rogue_6_relic_artifact_5"||
        RelicBridge.Match(i.id,i.name)?.Grant is >=9 and <=14||
        r.Bag.Any(g=>g.used&&(g.id==i.id||g.type==i.type&&
            (g.name==i.name||string.IsNullOrWhiteSpace(g.id)&&RelicBridge.Match(g.id,g.name)?.Id==i.id)));
    static int MissingHeld(HeldPage state)=>state.Sheet.Items.Count(i=>!InBag(state.Owner,i));
    string HeldCaption(HeldPage state){
        int missing=MissingHeld(state);
        return missing>0?$"藏品 {state.Sheet.Items.Length}  ·  核对 {missing} 件  ›":
            state.Sheet.Unread>0?$"藏品  ·  {state.Sheet.Unread} 件待辨  ›":$"藏品 {state.Sheet.Items.Length}  ·  已记录  ›";
    }
    void ReceiveHeld(Reading read,HeldSheet sheet,bool manual,bool fromFile){
        bool same=reading?.Held?.Key==sheet.Key&&PendingHeld?.Import==fromFile;
        live=null;reading=read;lastFrameIsGame=!fromFile;autoPrev="";lastImage=null;
        lastHeld=new HeldPage(run,sheet,DateTime.Now,fromFile);
        hudMessage=read.Message;Say(read.Message);
        if(manual){
            bagPending="";bagTab=0;OpenHeld(false,lastHeld);
        }else if(!same){
            if(currentPage==2&&deskHeld==null&&!previewHud)Nav(2);
            if((floating||previewHud)&&hudHeld==null&&mode is "" or "藏品")RefreshHud();
        }
    }
    void OpenHeld(bool game,HeldPage state){
        if(!InThisRun(state)||PendingHeld is not {} current||current.Import!=state.Import||current.Sheet.Key!=state.Sheet.Key){
            Say("持有页已变化，请从当前画面重新核对。");return;
        }
        if(game)hudMarket=null;else deskMarket=null;
        var verify=current.Sheet.Items.Where(i=>UseNeedsCheck(run,i)).Select(i=>i.id).ToHashSet(StringComparer.Ordinal);
        var tools=current.Sheet.Items.Where(RelicBridge.Tool).ToArray();
        var before=RelicBridge.Current(run);
        if(tools.Length>1||before.Length>0)
            foreach(var i in tools)if(!InBag(run,i))verify.Add(i.id);
        var snapshot=current with{Devices=before,CheckUse=verify,Skip=new HashSet<string>(verify,StringComparer.Ordinal),
            RecordedAtOpen=current.Sheet.Items.Where(i=>InBag(run,i)).Select(i=>i.id).ToHashSet(StringComparer.Ordinal)};
        if(game){
            mode="藏品";hudMap=null;heldFilter="";hudHeld=snapshot;RefreshHud();
        }else{deskHeld=snapshot;Nav(2);}
    }
    FrameworkElement HeldLegend(Border normal){
        if(reading?.Shop!=null&&LiveMarket is {} shop)return MarketLegend(normal,shop);
        if(reading?.Held==null||PendingHeld is not {} state||state.Import)return normal;
        if(hudHeld!=null)state=hudHeld;
        var b=Named(B(HeldCaption(state),()=>{if(hudHeld==null)OpenHeld(true,state);},Skin.Accent,Bg,36,null,6),
            "核对已持有藏品","读取到已持有的战术道具，点此核对。确认前不会写入。");
        b.Focusable=false;b.IsHitTestVisible=hudHeld==null;b.Width=normal.Width;b.Margin=normal.Margin;return b;
    }
    UIElement ReviewHeld(bool game,HeldPage state){
        var sheet=state.Sheet;
        bool Valid()=>InThisRun(state)&&ReferenceEquals(state,game?hudHeld:deskHeld);
        void Exit(){
            if(!Valid())return;
            bagTab=0;bagRarity="";bagPending="";
            if(game){hudHeld=null;RefreshHud();}
            else{deskHeld=null;Nav(2);}
        }
        var title=H(T("核对已持有藏品",21,Ink,true),T(" /  "+Skin.Name,13,Skin.Accent,true,M(10)),
            T((state.Import?"截图导入":"窗口读取")+state.Seen.ToString("  HH:mm:ss"),13,Sub,false,M(20)));
        var close=Named(Pill("返回藏品",Exit,false,true,32),"返回藏品");
        string how=state.CheckUse.Count==0?"只补入本页勾选的藏品，保留原有藏品、层数和备注。点卡片可以取消勾选。":
            "一次性藏品用过也可能显示。确认仍可用才单点勾选。已记录的效果请在藏品页核对。";
        if(sheet.Items.Any(i=>RelicBridge.Tool(i)&&state.CheckUse.Contains(i.id)))how=
            (state.Devices.Length>0?"已持有"+string.Join("、",state.Devices)+"。勾选新支援会替换旧件。":"支援道具限选一件。")+"只勾选确定仍在用的物品。";
        var header=V(Pair(title,close),Gap(4),T(how,13,Sub),Rule(10));
        var tiles=new UniformGrid{Columns=3};
        var tally=T("",14,Ink,true);
        var choices=new List<Action>();
        bool Locked(Item i)=>state.RecordedAtOpen.Contains(i.id)||InBag(run,i);
        Item[] Want()=>sheet.Items.Where(i=>!Locked(i)&&!state.Skip.Contains(i.id)).ToArray();
        void Save(){
            if(!Valid())return;
            if(storyTrial!=null){Say("请先退出试算，再核对持有藏品。");return;}
            var selected=Want();
            int n=selected.Count(RelicBridge.Tool);
            if(n>1||n==1&&!state.Devices.SequenceEqual(RelicBridge.Current(run))){
                Say(n>1?"支援道具只能选一件。":"支援道具记录已变化，请重新核对。");return;
            }
            if(selected.Length==0){
                if(game)RefreshHud();else Nav(2);
                Say("已没有可补入的勾选项，请核对当前背包。");return;
            }
            Change(r=>{
                foreach(var item in selected)
                    if(!InBag(r,item)&&RelicBridge.Match(item.id,item.name) is {} benefit)
                        RecordRelic(r,benefit,true,null);
            },false);
            var count=selected.Count(i=>InBag(run,i));
            Exit();
            if(game&&!previewHud&&currentPage==2)Nav(2);
            Say($"本次补入 {count} 件藏品，可在主窗口撤销。");
        }
        var confirm=Named(Pill("确认补入",Save,true,true,35,18),"确认补入");
        void Sync(){
            int add=Want().Length;
            tally.Text=$"识别 {sheet.Items.Length} 件    已记录 {sheet.Items.Length-MissingHeld(state)} 件    已选 {add} 件"+
                (sheet.Unread>0?$"    {sheet.Unread} 个标题待辨，未选中":"");
            confirm.Content=T(add==0?"未选新藏品":$"确认补入 {add} 件",14,Bg,true);
            bool conflict=Want().Count(RelicBridge.Tool)>1;
            if(conflict)tally.Text="支援道具只能保留一件，请取消多选。";
            confirm.IsEnabled=add>0&&!conflict&&Valid();
            foreach(var draw in choices)draw();
        }
        foreach(var item in sheet.Items){
            var name=T(item.name,14,Ink,true);var badge=T("",12,Mint,true,M(6));
            var face=Pair(StyleKit.Left(MarginOf(Picture(item.id,item.name,43),M(0,0,10)),name),badge);
            var card=Named(B("",()=>{
                if(!Valid()||Locked(item))return;
                if(!state.Skip.Add(item.id))state.Skip.Remove(item.id);
                Sync();
            },Fog,Ink,59,null,11),"核对 "+item.name,item.name+"\n"+item.desc);
            card.Content=face;card.HorizontalContentAlignment=HorizontalAlignment.Stretch;card.Focusable=false;
            card.Margin=new Thickness(3);
            choices.Add(()=>{
                bool exists=InBag(run,item);
                bool removed=!exists&&state.RecordedAtOpen.Contains(item.id);
                card.IsHitTestVisible=!exists&&!removed;
                bool selected=!exists&&!removed&&!state.Skip.Contains(item.id);
                bool verify=state.CheckUse.Contains(item.id);
                badge.Text=exists?(verify?"已记 · 待核":"已记录"):removed?"已移除":selected?(verify?"✓  未用":"✓  补入"):verify?"核实未用":"略过";
                if(selected&&RelicBridge.Tool(item)&&state.Devices.Length!=0)badge.Text="✓  替换";
                badge.Foreground=C(selected?Mint:Sub);
                card.Background=C(selected?"#193946":Fog);
                card.BorderBrush=C(selected?Mint:Line);card.BorderThickness=M(2);
            });
            tiles.Children.Add(card);
        }
        void Select(bool all){
            if(!Valid())return;
            foreach(var i in sheet.Items){
                if(!all)state.Skip.Add(i.id);
                else if(!state.CheckUse.Contains(i.id))state.Skip.Remove(i.id);
            }
            Sync();
        }
        var buttons=H(Named(Pill("全选新增",()=>Select(true),false,true,32),"全选新增"),
            Named(Pill("取消全选",()=>Select(false),false,true,32),"取消全选"),confirm);
        Sync();
        return Boxed(Area(header,Scroll(tiles),V(Rule(9),Pair(tally,buttons))),"#FB101B22",0,game?19:15);
    }
}
