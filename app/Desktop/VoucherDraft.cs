// SPDX-License-Identifier: AGPL-3.0-only
#nullable enable
using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;
namespace Tide;

// A page may provide candidates for an explicit, reversible draft edit.
// It is never evidence for current prices, hires, squad levels or ownership.
internal static class VoucherDraft
{
    internal sealed record Patch(string After,string Preview);
    internal static string Alerts(VoucherLevels.Seen[] seen,int blind,int[]? rows=null,string spots="")
    {
        var temp=seen.Where(t=>t.Banner).Select(t=>t.Name+(t.Level is int lv?" Lv."+lv:"")).ToArray();
        var zeros=seen.Where(t=>!t.Banner&&t.ZeroMark).Select(t=>t.Name).ToArray();
        return (zeros.Length>0?"。疑似免费，请核价："+string.Join("、",zeros):"")+
               (temp.Length>0?"。疑似临招，请单独确认："+string.Join("、",temp):"")+
               (blind>0?"。免费人选可能未认清"+(spots!=""?"，从屏幕左侧起看"+spots:rows is {Length:>0}?"，请看本屏第"+string.Join("、",rows)+"行":"")+"，移开指针再重读。":"");
    }
    internal static string Advances(string[] listed,int uncertain)
    {
        return (listed.Length>0?"。同页进阶，请核已招和实价："+string.Join("、",listed):"")+
            (uncertain>0?"。另有进阶栏未认清，请移开指针重读，不按首招比较。":"");
    }
// The list only narrows the existing manual "加人" operation to this
    // page. No name, price, promotion flag or level is accepted on selection.
    internal static string[] Ordinary(LunchCard card)
    {
        var skip=card.Promotions.Concat(card.Page.Where(t=>t.Banner).Select(t=>t.Name))
            .Select(BG.Identity).Append("阿米娅").ToHashSet();
        return card.Names.Where(n=>!skip.Contains(BG.Identity(n))&&BG.Actors.TryGetValue(n,out var a)&&!a.loan).ToArray();
    }

    internal sealed record Single(string Name,bool Temporary,bool Advance,int? Level,bool FillLevel=false)
    {
        internal string Label=>Name+(FillLevel?" · 补等级":Temporary?" · 临招？":Advance?" · 进阶？":"");
        internal string Confirm=>FillLevel?"确认只补等级":Temporary?"确认临招 0 希望":Advance?"确认已招可进阶":"确认补入此人";
        internal string Help=>FillLevel?"请对照同一张券上的等级。保留已填价格，未加入本局。":Temporary?"须同时看到临招标记与 0 希望。":Advance?"须核对已招且此卡写有「进阶」，再填实价。":Level.HasValue?"请核对姓名与等级，再填实价。":"只填名字，请另核实价。";
    }
    internal static Single[] Singles(LunchCard card,Run owner,string before)
    {
        if(card.Rental||card.Source!="招募列表"||Catalog.Topic!="blackflow"||card.Topic!=Catalog.Topic||
            card.RunId!=owner.Id||owner.Done||BG.AdvanceMode(before)||card.Page.Length>15||
            card.Promotions.Length>15||card.Names.Length is <1 or >20)return Array.Empty<Single>();
        var written=BG.ReadOffers(before,out var bad);
        if(bad.Length>0||written.Length!=BG.Split(before).Length)return Array.Empty<Single>();
        var ids=written.Select(t=>BG.Identity(t.Name)).ToHashSet();
        if(ids.Count!=written.Length)return Array.Empty<Single>();
        var owned=BG.Members(owner);
        var possible=card.Names.Concat(card.Promotions).Concat(card.Page.Select(t=>t.Name)).Distinct().ToArray();
        var result=new List<Single>();
        foreach(string n in possible){
            if(!BG.Actors.TryGetValue(n,out var a)||BG.Canon(n)!=n)continue;
            string id=BG.Identity(n);
            if(id=="阿米娅"||owner.CoachTicket!=""&&owner.CoachTicket!=a.job||
                possible.Count(s=>BG.Identity(s)==id)!=1)continue;
            var view=card.Page.Where(t=>BG.Identity(t.Name)==id).ToArray();
            if(view.Length>1||view.Any(t=>t.Name!=n))continue;
            bool temp=view.Any(t=>t.Banner);
            bool promoted=card.Promotions.Contains(n);
            bool member=owned.Any(t=>BG.Identity(t)==id);
            // A visible name and a known E1 operator can also expose the existing
            // manual verification step. This is not an inferred promotion or cost.
            if(member&&!promoted&&view.Length==0&&card.Names.Contains(n))promoted=true;
            if(promoted){
                if(view.Length!=0||!owned.Contains(n)||BG.Rank(owner,n)!=1||BG.Top(a)<2)continue;
            }else if(member||a.loan&&!temp)continue;
            int? level=null;
            if(!promoted&&!temp){
                if(card.Training.TryGetValue(n,out var lv))level=lv;
                if(view.Length==1&&view[0].Level is int read)
                    level=level==null||level==read?read:null;
                if(level.HasValue&&(level.Value<1||level.Value>VoucherLevels.Max(a.stars)))level=null;
            }
            if(ids.Contains(id)){
                if(temp||promoted||level==null)continue;
                if(WithLevel(before,n,level.Value)==null)continue;
                result.Add(new(n,false,false,level,true));
            }else result.Add(new(n,temp,promoted,level));
        }
        return result.OrderByDescending(t=>t.Temporary).ThenByDescending(t=>t.Advance).ToArray();
    }
    // Only a plain, exactly-spelled entry can receive a missing level.
    // Keep separators and price text intact and reparse the whole edit.
    static string? WithLevel(string before,string name,int level)
    {
        var written=BG.ReadOffers(before,out var bad);
        var split=BG.Split(before);
        if(bad.Length!=0||split.Length!=written.Length||written.Length>Meal.TicketLimit)return null;
        int ix=Array.FindIndex(written,x=>x.Name==name);
        if(ix<0||written[ix] is not {Direct:false,Temporary:false,AdvanceOnly:false,Level:null})return null;
        if(split[ix]!=name+(written[ix].Price is int price?"="+price:""))return null;
        int cursor=0;
        for(int i=0;i<=ix;i++){
            var start=before.IndexOf(split[i],cursor,StringComparison.Ordinal);
            if(start<0)return null;
            cursor=start+split[i].Length;
        }
        var after=before.Insert(cursor-split[ix].Length+name.Length,"@"+level);
        var items=BG.ReadOffers(after,out var errors);
        written[ix]=written[ix] with{Level=level};
        return errors.Length==0&&items.SequenceEqual(written)?after:null;
    }

    internal static Patch? PickOne(LunchCard card,Run owner,string before,Single one,int limit)
    {
        if(!Singles(card,owner,before).Contains(one))return null;
        if(one.FillLevel){
            if(one.Level is not int value||WithLevel(before,one.Name,value) is not {} text||text.Length>limit)return null;
            return new(text,one.Name+" Lv."+value);
        }
        var token=(one.Temporary?"*":"")+one.Name+(one.Level is int lv?"@"+lv:"");
        var updated=before.Length==0?token:before+" "+token;
        if(updated.Length>limit)return null;
        var list=BG.ReadOffers(updated,out var skipped);
        var old=BG.ReadOffers(before,out _);
        if(skipped.Length!=0||list.Length>Meal.TicketLimit||list.Length!=old.Length+1||
            !list.Take(old.Length).SequenceEqual(old)||list[^1].Name!=one.Name||list[^1].Temporary!=one.Temporary||
            list[^1].Price!=(one.Temporary?(int?)0:null)||list[^1].Level!=one.Level||list[^1].Direct||list[^1].AdvanceOnly)return null;
        return new(updated,token.TrimStart('*'));
    }
    // Explicitly validate the complete edit before exposing any change.
    internal static Patch? Prepare(LunchCard card,string before,string job,int limit)
    {
        if(card.Source!="招募列表"||card.Topic!="blackflow"||Catalog.Topic!=card.Topic||card.Page.Length is <1 or >15||
            BG.AdvanceMode(before)||before.Length>limit)return null;
        var written=BG.ReadOffers(before,out var bad);
        if(bad.Length!=0||written.Length!=BG.Split(before).Length)return null;
        var ids=new Dictionary<string,string>();
        foreach(var t in written)
            if(!ids.TryAdd(BG.Identity(t.Name),t.Name))return null;
        var added=new List<string>();var inspected=new HashSet<string>();
        foreach(var s in card.Page){
            if(!BG.Actors.TryGetValue(s.Name,out var actor)||BG.Canon(s.Name)!=s.Name||
                s.Level is int lv&&(lv<1||lv>VoucherLevels.Max(actor.stars)))return null;
            var id=BG.Identity(s.Name);
            if(!inspected.Add(id))return null;
            if(ids.TryGetValue(id,out var prior)){
                if(prior!=s.Name)return null;
                continue;
            }
            // This control never adds a temporary hire or selects a form.
            if(s.Banner||actor.loan||card.Promotions.Any(p=>BG.Identity(p)==id)||id=="阿米娅"||job!=""&&job!=actor.job)continue;
            added.Add(s.Name+(s.Level is int level?"@"+level:""));
        }
        if(added.Count==0||added.Count+written.Length>Meal.TicketLimit)return null;
        string piece=string.Join(" ",added);
        string after=before.Length==0?piece:before+" "+piece;
        if(after.Length>limit)return null;
        var parsed=BG.ReadOffers(after,out var errors);
        if(errors.Length>0||parsed.Length!=written.Length+added.Count||
            !written.SequenceEqual(parsed.Take(written.Length))||
            parsed.Skip(written.Length).Any(t=>t.Price!=null||t.Temporary||t.Direct||t.AdvanceOnly))return null;
        return new(after,piece);
    }
}

public sealed partial class Shell
{
    long quoteRevision;
    string quoteBuffer="";
    string lunchQuote {
        get=>quoteBuffer;
        set{if(value!=quoteBuffer){quoteRevision++;quoteBuffer=value;}}
    }
    internal sealed record PageReview(LunchCard Photo,long Created,long Draft,string Original,string Job,VoucherDraft.Patch Patch)
    {
        internal bool Valid(Run owner,LunchCard? current,long tick,long revision,string value)=>
            current!=null&&ReferenceEquals(current.Names,Photo.Names)&&current.Valid(owner,tick)&&
            tick>=Created&&tick-Created<120000&&revision==Draft&&Original==value&&owner.CoachTicket==Job;
    }
    // The display and editor are separate on desktop and Tab. Either can invalidate
    // the other's preview; an old click cannot replace intervening edits.
    UIElement CandidateRow(bool game,LunchCard card,UIElement source,TextBox editor,TextBlock caption,Action refresh)
    {
        if(!Meal.Black||card.Rental||lunchKind!=Meal.Voucher.Normal||card.Page.Length==0&&card.Promotions.Length==0&&card.Training.Count==0)
            return WatchTicketRow(source,game);
        var prompt=V();var buttons=H();
        var box=V(source,buttons,prompt);
        WatchTicketRow(box,game);
        var owner=run;
        var view=game?ticketHudRow:ticketDeskRow;
        var handle=target?.Handle;
        int stamp=epoch;bool preview=previewHud;
        PageReview? review=null;
        bool Current()=>ReferenceEquals(run,owner)&&ReferenceEquals(view,game?ticketHudRow:ticketDeskRow)&&
            (game?(floating||previewHud)&&preview==previewHud&&mode=="参谋":currentPage==LunchIndex&&!previewHud)&&
            lunchTab==1&&lunchKind==Meal.Voucher.Normal&&target?.Handle==handle&&stamp==epoch&&
            !run.Done&&storyTrial==null&&SameCard(card)&&!Meal.ChainLocked(run)&&editor.Text==lunchQuote;
        void Reset(string message){
            review=null;prompt.Children.Clear();caption.Text=message;
        }
        void Preview(VoucherDraft.Single? one=null){
            if(!Current()){Reset("画面或名单已变，请重读券面。");return;}
            var patch=one==null?VoucherDraft.Prepare(card,lunchQuote,owner.CoachTicket,editor.MaxLength):
                VoucherDraft.PickOne(card,owner,lunchQuote,one,editor.MaxLength);
            if(patch==null){Reset("请核对职业、姓名和券种。临招请逐个核或手填。");return;}
            var next=new PageReview(card,Environment.TickCount64,quoteRevision,lunchQuote,owner.CoachTicket,patch);
            review=next;
            void Commit(){
                if(!ReferenceEquals(review,next))return;
                if(!Current()||!next.Valid(owner,LiveCard,Environment.TickCount64,quoteRevision,lunchQuote)){
                    Reset("券面或草稿已经改变，请重新核对。");return;
                }
                var again=one==null?VoucherDraft.Prepare(card,lunchQuote,owner.CoachTicket,editor.MaxLength):
                VoucherDraft.PickOne(card,owner,lunchQuote,one,editor.MaxLength);
                if(again!=next.Patch){Reset("补入内容有变，请重读。");return;}
                Reset(one?.FillLevel==true?"只补了等级。原券价不变，未记入队。":one?.Temporary==true?"已按你确认的临招和 0 希望加入本次比较，未记入队。":game?"已补入。点各人价格，核对免费与临招。":"已补入。请核对实价、临招和其他页。");
                editor.Text=again.After;
                editor.CaretIndex=editor.Text.Length;
                refresh();
            }
            prompt.Children.Clear();
            var commit=LunchButton(one?.Confirm??"确认同券补入",Commit,true,one==null?"参谋 · 确认同券补入":"参谋 · 确认单人");
            var cancel=LunchButton("取消",()=>{if(ReferenceEquals(review,next))Reset("已取消，原名单不变。");},false,"参谋 · 取消补人");
            var summary=WrapText((one?.FillLevel==true?"拟补等级 ":"拟补入 ")+patch.Preview+"。"+(one?.Help??"原名单保留，请另核实价。"),13,Skin.Light,M(6,2));
            prompt.Children.Add(Left(H(commit,cancel),summary));
        }
        if(card.Page.Length>0)buttons.Children.Add(LunchButton("核对补人",()=>Preview(),false,"参谋 · 核对补人"));
        void SelectOne(){
            Reset("核对同一张券上的人。已填姓名可单独补缺失的等级，换券先清空。");
            if(!Current()){Reset("画面或名单已变，请重新读取。");return;}
            var singles=VoucherDraft.Singles(card,owner,lunchQuote);
            if(singles.Length==0){Reset("没有可补的人或等级。核对职业、已招和同名形态，必要时点「加人」。");return;}
            var choices=new WrapPanel();
            long snapshot=quoteRevision;string profession=owner.CoachTicket;
            foreach(var x in singles){
                void Stage(){
                    if(!ReferenceEquals(choices.Parent,prompt))return;
                    if(!Current()||quoteRevision!=snapshot||owner.CoachTicket!=profession){
                        Reset("名单或画面已变，请重新核对。");return;
                    }
                    Preview(x);
                }
                choices.Children.Add(LunchButton(x.Label,Stage,false,"参谋 · 单补 "+x.Name));
            }
            choices.Children.Add(LunchButton("收起",()=>{if(ReferenceEquals(choices.Parent,prompt))Reset("名单未动。");}));
            prompt.Children.Add(choices);
        }
        buttons.Children.Add(LunchButton("逐个核",SelectOne,false,"参谋 · 逐个核"));
        buttons.Children.Add(T("换券先清空",12,Skin.Second,false,M(6,5)));
        editor.TextChanged+=(_,_)=>{if(review!=null)Reset("名单已改，请重新核对本页。");};
        return box;
    }
}