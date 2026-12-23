using static Tide.V2;
using BG=Tide.BossGuide;
namespace Tide;

internal static class BossFilms {
    internal record Step(double at,string note);
    internal record Case(string bv,int part,long cid,string sha,string stage,double open,double finish,
                         string[] seen,Step[] steps,string tip){
        public string Key=>bv+"-"+part+"-"+stage;
    }
    internal record Sample(AnnualStudy.Part Part,Case Data){
        // These are confirmed events in this part, not a reconstruction of
        // every voucher, the opening squad or the unrecorded promotions.
        internal AnnualStudy.Choice[] Earlier()=>Part.draft
            .Where(e=>e.@checked&&e.after<Data.open&&Data.seen.Contains(e.selected))
            .OrderBy(e=>e.before).ThenBy(e=>e.after).ToArray();
    }
    internal static bool Matches(AnnualStudy.Part p,Case c)=>BG.Routes.Any(r=>r.title==c.stage)&&ValidSequence(p,c);
    internal static bool ValidSequence(AnnualStudy.Part p,Case c){
        if(p.bv!=c.bv||p.part!=c.part||p.cid!=c.cid||p.sha!=c.sha||!p.removed||!p.reachedEof||p.gaps!=0)return false;
        if(c.open<0||c.finish<=c.open||c.finish>p.seconds||c.seen.Length is 0 or >40||c.steps.Length is <3 or >100)return false;
        if(c.seen.Any(n=>!BG.Actors.ContainsKey(n))||
           c.seen.Distinct().Count()!=c.seen.Length||string.IsNullOrWhiteSpace(c.tip))return false;
        double prior=-1;
        foreach(var s in c.steps){
            if(s.at<0||s.at<=prior||s.at>=p.seconds||s.at>c.finish+5||string.IsNullOrWhiteSpace(s.note))return false;
            prior=s.at;
        }
        return prior>=c.open;
    }
    internal static readonly Sample[] Cases=Load();
    static Sample[] Load(){
        try{
            var rows=Catalog.Read<Case[]>("data/sami/boss-cases.json").Concat(FieldNotes.Cases);
            var lookup=AnnualStudy.Parts.Concat(FieldNotes.Notes.Select(n=>n.source)).ToDictionary(p=>(p.bv,p.part));
            var result=new List<Sample>();
            foreach(var c in rows){
                if(!lookup.TryGetValue((c.bv,c.part),out var p)||!Matches(p,c))continue;
                result.Add(new(p,c));
            }
            return result.DistinctBy(s=>s.Data.Key).ToArray();
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException or
            NullReferenceException or ArgumentException){return Array.Empty<Sample>();}
    }
}
public sealed partial class Shell {
    bool coachHistory;
    void CoachTrail(Panel right,AnnualStudy.Part part,AnnualStudy.Choice[] events,HashSet<string> names){
        right.Children.Add(WrapText("只列同一分 P 开战前，选卡与结果都经回看的出战干员。录到的希望花费受当局分队和折扣影响。",12,Sub,M(0,1,0,8)));
        foreach(var e in events){
            bool shared=names.Contains(e.selected);
            string verb=e.decision=="promotion"?"进阶":e.support==true?"助战":e.temporary==true?"临招":"招募";
            string price=e.cost.HasValue?e.cost+" 希望":"价格待核";
            string label=e.selected+"  ·  "+verb;
            var buttons=H(Stamp(part,e.before,"选卡",label),Stamp(part,e.after,"结果",label));
            var item=V(CoachLabel(label,shared?Mint:Ink,14),WrapText(e.ticket+"   /   "+price+(shared?"   /   本局也有":""),12,Sub,M(0,3)));
            right.Children.Add(CoachStrip(Pair(item,buttons),shared,8));
        }
    }
    UIElement CoachCases(bool game,BG.Target? target){
        var names=BG.Available(run,coachTeam&&run.Team.Count!=0).ToHashSet();
        var possible=BG.Routes.Where(t=>target==null||t.ending==target.Ending&&target.May(t.id)).Select(t=>t.title);
        var matches=BossFilms.Cases.Where(x=>possible.Contains(x.Data.stage))
            .OrderByDescending(x=>x.Data.seen.Count(names.Contains)).ThenByDescending(x=>x.Part.date).ToArray();
        if(matches.Length==0)return V(WrapText("这个目标还没有通过时码与来源校验的实录。可以先看打法。",14,Sub),Gap(8),Pill("返回打法",()=>OpenCoach(game)));
        var current=matches.FirstOrDefault(x=>x.Data.Key==coachAlbum)??matches[0];
        var source=current.Part;var info=current.Data;
        var cards=V();
        foreach(var sample in matches){
            var c=sample.Data;var common=c.seen.Where(names.Contains).ToArray();var chosen=current==sample;
            string detail=common.Length==0?"实录  ·  "+CoachJoin(c.seen.Take(4)):"同队  ·  "+CoachJoin(common);
            var name=Pair(CoachLabel(c.stage,chosen?Mint:Ink,14),T(common.Length+" 人相同",12,chosen?Mint:Sub));
            bool older=FieldNotes.Notes.Any(n=>n.source==sample.Part);
            var pick=Flat(V(name,WrapText(detail,12,Sub,M(0,4)),T(sample.Part.date+"   /   P"+sample.Part.part+(older?"   ·   早期实录":""),11,Sub,false,M(0,5))),
                ()=>{coachAlbum=c.Key;OpenCoach(game,3);},sample.Part.title,chosen?Slate:Bg,10);
            pick.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            cards.Children.Add(MarginOf(pick,M(0,0,4,6)));
        }
        var films=Scroll(cards);films.Width=game?287:245;films.Margin=M(0,0,14);
        var right=V();
        var earlier=current.Earlier();
        bool history=coachHistory&&earlier.Length>0;
        var tabs=new WrapPanel();
        tabs.Children.Add(MarginOf(CoachLabel("N15   /   "+info.stage,Mint,16),M(0,3,13,2)));
        if(earlier.Length>0){
            void Tab(bool value){coachHistory=value;OpenCoach(game,3);}
            tabs.Children.Add(Pill("场上操作  "+info.steps.Length,()=>Tab(false),!history,true,28,9));
            tabs.Children.Add(Pill("战前抓位  "+earlier.Length,()=>Tab(true),history,true,28,9));
        }
        var title=MarginOf(Pair(tabs,H(Stamp(source,info.open,"开战",info.stage),Stamp(source,info.finish,"收尾",info.stage))),M(1,0,6,8));
        var borrowed=info.seen.Where(n=>!names.Contains(n));
        if(history)CoachTrail(right,source,earlier,names);
        else {
            right.Children.Add(CoachStrip(V(WrapText(source.title+"  ·  "+source.Location,12,Ink),
                WrapText("重合  ·  "+CoachJoin(info.seen.Where(names.Contains),"未记录相同干员"),13,Mint,M(0,6)),
                WrapText("录像另有  ·  "+CoachJoin(borrowed,"名单均已记录"),12,Sub,M(0,2))),true));
            right.Children.Add(CoachStrip(V(CoachLabel("按这局怎么借鉴",Amber,14),WrapText(info.tip,13,Ink,M(0,3)))));
            foreach(var s in info.steps){
                var link=Stamp(source,s.at,"›",s.note);link.Width=105;
                right.Children.Add(CoachStrip(StyleKit.Left(MarginOf(link,M(0,0,8)),WrapText(s.note,13,Ink)),false,7));
            }
        }
        return Area(WrapText($"已核实 {matches.Length} 场  ·  先列与你{(coachTeam&&run.Team.Count!=0?"编队":"已招")}重合较多的实录。仅对照画面能核实的干员，不表示胜率。",12,Sub,M(0,0,0,8)),
            StyleKit.Left(films,Area(title,Scroll(right))),WrapText("录像时码含暂停与倍速。确认后用浏览器打开原片，对局资料留在本机。",12,Sub,M(0,4)));
    }
}
