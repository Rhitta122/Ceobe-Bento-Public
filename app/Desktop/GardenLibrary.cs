using static Tide.V2;
using BG=Tide.BossGuide;
using GS=Tide.GardenStudy;
using GL=Tide.GardenLibrary;
namespace Tide;

// Public challenge clears are conditional examples. This catalogue never
// changes the ranking, the route model, the run log or recorded hires.
internal static class GardenLibrary
{
    internal sealed record Member(string Name,int Number,string Skill,int Rank,string Module){
        internal string Move=>Name+" S"+Number;
        internal string Label=>Move+"  "+Skill+(Module==""?"":"    /    "+Module);
        internal string Readiness(Run r,string[] team){
            if(!team.Contains(Name))return BG.Members(r).Contains(Name)?"不在可用名单":"未招";
            int rank=BG.Rank(r,Name);
            return rank<0?"精英待核":rank<Rank?"需精"+Rank:Module!=""&&rank<2?"技能已开，模组未开":"技能已开";
        }
        internal bool Eligible(Run r,string[] team)=>team.Contains(Name)&&BG.Rank(r,Name)>=Rank;
        internal bool Valid=>BG.Actors.TryGetValue(Name,out var a)&&Number>0&&Number<=a.moves.Length
            &&a.moves[Number-1].phase==Rank&&a.moves[Number-1].name==Skill;
    }
    internal sealed record Moment(int At,string Observation){
        internal string Clock=>TimeSpan.FromSeconds(At).ToString(@"mm\:ss");
    }
    internal sealed record Segment(int Part,string Action,string Conditions,bool Matched,Moment[] Points);
    internal sealed record Sheet(int Id,string Map,string Name,string Url,bool Emergency,string Bv,int Level,
        string Credit,string Date,Member[] Crew,string Warn,Segment[] Study,int? TitleLevel=null,int? FrameLevel=null,int? FrameAt=null,
        string Difference="",bool Partial=false){
        internal bool ReferenceOnly=>Partial||!Study.Any(s=>s.Matched);
        internal bool AllowTicket=>!ReferenceOnly&&Warn.Length==0&&Difference.Length==0&&!Conflict;
        internal bool Conflict=>TitleLevel!=null&&TitleLevel!=Level;
        internal bool SameLevel(int d)=>!Conflict&&d==Level;
        internal bool Confirmed=>FrameLevel==TitleLevel&&FrameLevel!=null&&FrameAt>=0;
        internal string DisplayLevel=>Conflict?Confirmed?$"实拍 N{FrameLevel} · 目录 N{Level}":$"N{Level} / N{TitleLevel} 待核":$"N{Level}";
        internal string Heading=>(Emergency?"紧急 · ":"")+Name+"   "+DisplayLevel;
        internal string Link(int p=1,int at=0)=>"https://www.bilibili.com/video/"+Bv+"/?p="+p+"&t="+at;
        internal bool Match(Stage? s)=>s!=null&&s.id==Map;
        internal string Grade(int d)=>Conflict&&Confirmed?$"影语集标 N{Level}，原稿标题和第 {FrameAt} 秒徽记均为 N{FrameLevel}。不作同难度推荐。":Conflict?$"影语集标 N{Level}，原稿标题为 N{TitleLevel}。保留两种来源，不作同难度推荐。":d<0?"本局难度未定，先核数值与分支。":d!=Level?$"本局 N{d}，目录 N{Level}。仅对照思路，重算费用与伤害。":"目录同难度，核对本局出怪、藏品和增益。";
        internal bool Valid=>(!Partial||!string.IsNullOrWhiteSpace(Difference))&&Crew.Length>0&&Crew.All(x=>x.Valid)&&Crew.Select(x=>x.Name).Distinct().Count()==Crew.Length
            &&(FrameLevel==null&&FrameAt==null||Conflict&&Confirmed&&Study.Any(c=>c.Part==1&&c.Points.Any(p=>p.At==FrameAt)))
            &&Level is 0 or 15 or 18&&(TitleLevel==null||TitleLevel is >=0 and <=18)&&System.Text.RegularExpressions.Regex.IsMatch(Bv,@"^BV[a-zA-Z0-9]{10}$")
            &&System.Text.RegularExpressions.Regex.IsMatch(Url,@"^https://arkrog\.com/relic-free/ro5_[a-z0-9_]+$")
            &&Study.Select((s,i)=>s.Part==i+1&&s.Points.Length>=3&&s.Points.All(p=>p.At>=0&&p.Observation.Length>0)
                &&s.Points.SequenceEqual(s.Points.OrderBy(p=>p.At))).All(x=>x)
            &&GardenData.Stages.Value.Any(s=>s.id==Map&&s.name==Name&&(s.kind=="紧急")==Emergency);
    }
    static readonly Lazy<Sheet[]> library=new(()=>GardenData.Read<Sheet[]>("guides").Where(s=>s.Valid).ToArray());
    internal static Sheet[] All=>library.Value;
    internal static IEnumerable<Sheet> Related(Stage? s,int level)=>All.Where(e=>e.Match(s)).OrderByDescending(e=>e.SameLevel(level)).ThenBy(e=>e.Conflict).ThenByDescending(e=>e.Level);
    internal sealed record Row(Sheet Page,Stage At,string[] Team,int Open,string Text){
        internal int Missing=>Page.Crew.Length-Open;
        internal bool Pass(int level,bool same,bool near,string[] terms)=>
            (!same||Page.SameLevel(level))&&(!near||!Page.ReferenceOnly&&Open>=1&&Missing<=1)&&terms.All(t=>Text.Contains(t,StringComparison.OrdinalIgnoreCase));
    }
    internal static Row Context(Sheet page,Run r){
        var stage=Catalog.Stages.Single(x=>x.id==page.Map);
        var team=GS.Roster(r,stage);int open=page.Crew.Count(c=>c.Eligible(r,team));
        string all=string.Join(" ",page.Heading,page.Credit,page.Bv,page.Map,page.Warn,page.Difference,stage.Label,
            string.Join(" ",page.Crew.Select(m=>m.Label)),string.Join(" ",page.Study.Select(v=>v.Action+" "+v.Conditions+
            " "+string.Join(" ",v.Points.Select(p=>p.Observation)))));
        return new(page,stage,team,open,all);
    }
    // Projects the single confirmed offer without altering hope, stage or roster.
    // "Skill available" is deliberately narrower than a reproducible clear.
    internal sealed record AfterOffer(Sheet Page,int Open,string Hint);
    internal static AfterOffer? Project(Run r,Stage stage,GS.Offer x,Sheet e){
        if(!x.Ready||r.Difficulty<0||!e.Match(stage)||!e.SameLevel(r.Difficulty)||stage.name=="末狩"
           ||!e.AllowTicket||GS.Compare(r,stage,x.Ticket,x.Candle,source:x.Source)!=x)return null;
        bool lit=x.Candle||r.Garden?.Guests.Contains(BG.Identity(x.Name))==true;
        if(GS.Candle(stage)&&!lit||GS.Final(stage)&&GS.Has(r,"不息")&&lit)return null;
        var m=e.Crew.FirstOrDefault(z=>z.Name==x.Name);
        if(m==null)return null;
        var team=GS.Roster(r,stage);
        var other=e.Crew.Where(z=>z.Name!=x.Name&&!z.Eligible(r,team)).ToArray();
        int after=GS.After(x),open=e.Crew.Length-other.Length-(after<m.Rank?1:0);
        string skill=after<m.Rank?"还需精"+m.Rank:m.Module!=""&&after<2?"技能已开，模组需精2":"技能已开";
        string rest=other.Length switch {
            0=>after<m.Rank?"其余人的技能可用":"其余条件另核",
            1=>other[0].Move+" "+other[0].Readiness(r,team),
            _=>"另有 "+other.Length+" 人缺席或技能未开"
        };
        string mod=m.Module!=""?"，核 "+m.Module:"";
        return new(e,open,$"同关 N{e.Level}    {m.Move} {skill}{mod}。这张券用后，技能可用 {open}/{e.Crew.Length}。{rest}。");
    }
    internal static AfterOffer? TicketPlan(Run r,Stage? stage,GS.Offer x)=>stage==null||!x.Ready?null:
        Related(stage,r.Difficulty).Select(e=>Project(r,stage,x,e)).FirstOrDefault(p=>p!=null);
    internal static string TicketHint(Run r,Stage? stage,GS.Offer x)=>TicketPlan(r,stage,x)?.Hint??"";
}
public sealed partial class Shell
{
    int gardenLibraryId;
    void OpenGardenSheet(int id,bool game){
        gardenLibraryId=id;gardenFilter=6;GardenGo(game,5);
    }
    UIElement GardenReferences(bool game,Stage stage,string[] team){
        var list=V();
        foreach(var page in GL.Related(stage,run.Difficulty)){
            int matches=page.Crew.Count(m=>m.Eligible(run,team));
            var head=Pair(WrapText($"影语集   {page.DisplayLevel}   {page.Credit}",14,Skin.Second),
                Pill("看阵容",()=>OpenGardenSheet(page.Id,game),true,true,28,8));
            var note=WrapText((page.ReferenceOnly?"片段参考    ":$"阵表技能已开 {matches} / {page.Crew.Length}    ")+page.Grade(run.Difficulty),12,Skin.Light,M(0,5));
            var body=V(head,note);
            if(page.Difference!="")body.Children.Add(WrapText(page.Difference,12,Amber,M(0,5)));
            if(page.Warn!="")body.Children.Add(WrapText(page.Warn,12,Amber,M(0,5)));
            var clip=page.Study.FirstOrDefault(t=>t.Matched);
            if(clip!=null&&!page.ReferenceOnly){
                body.Children.Add(WrapText(clip.Action,13,Skin.Accent,M(0,7)));
                body.Children.Add(WrapText(clip.Conditions,12,Sub,M(0,5)));
            }else if(page.Study.FirstOrDefault() is {} partial){
                body.Children.Add(WrapText("只作片段参考   "+partial.Conditions,12,Amber,M(0,5)));
            }
            list.Children.Add(Boxed(body,Skin.Tile,0,11,M(0,0,4,8)));
        }
        return list;
    }
    UIElement GardenSources(bool game){
        var all=GL.All.Select(p=>GL.Context(p,run)).ToArray();
        if(all.Length==0)return WrapText("攻略目录未载入，其他研习记录仍可查看。",14,Amber);
        var target=GL.Related(GS.Resolve(run,gardenTarget),run.Difficulty).FirstOrDefault();
        bool same=false,near=false;
        int wanted=gardenLibraryId>0?gardenLibraryId:target?.Id??0;
        var detail=new Border();
        var left=V();var buttons=H();var scroller=Scroll(left);
        var entry=Input("","关名、干员、技能或作者");entry.Name="GuideQuery";entry.MaxLength=72;entry.MinHeight=30;
        var placeholder=T("搜关名、干员或打法",12,Muted,false,M(8));
        placeholder.IsHitTestVisible=false;placeholder.VerticalAlignment=VerticalAlignment.Center;
        var field=new Grid{Children={entry,placeholder}};var bar=V();
        void Build(){
            var words=GardenLookup.Terms(entry.Text);
            var rows=all.Where(x=>x.Pass(run.Difficulty,same,near,words));
            if(near)rows=rows.OrderBy(x=>x.Missing).ThenByDescending(x=>x.Open).ThenBy(x=>x.Page.Id);
            var list=rows.ToArray();
            var current=list.FirstOrDefault(y=>y.Page.Id==wanted)??list.FirstOrDefault();
            placeholder.Visibility=entry.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
            left.Children.Clear();buttons.Children.Clear();bar.Children.Clear();
            var count=T("原稿   "+list.Length+" / "+all.Length,13,Skin.Second,true);count.Name="GuideCount";
            var match=Pill(target==null?"暂无同关":"目标关卡",()=>OpenGardenSheet(0,game),false,true,26,7);
            match.IsEnabled=target!=null;bar.Children.Add(Pair(count,match));
            var grade=Pill("同难度",()=>{same=!same;Build();},same,true,27,6);grade.Name="GuideGrade";
            grade.ToolTip="排除来源相互矛盾的难度。先选当前难度。";grade.IsEnabled=run.Difficulty>=0;
            var close=Pill("缺 ≤ 1",()=>{near=!near;Build();},near,true,27,6);close.Name="GuideNear";
            close.ToolTip="至少一人可上且已解锁相应技能，最多一人缺席或技能未开。排除仅可局部参考的稿件。专精与模组另核。";
            var reset=Pill("清除",()=>{same=near=false;wanted=0;if(entry.Text!="")entry.Clear();else Build();},false,true,27,6);reset.Name="GuideReset";
            buttons.Children.Add(grade);buttons.Children.Add(MarginOf(close,M(5)));buttons.Children.Add(MarginOf(reset,M(5)));
            if(current==null){
                detail.Child=V(GardenTitle("未找到相符的原稿","GUIDES"),WrapText("可以清除筛选或减少关键词。「缺 ≤ 1」要求至少已有一名可用干员开出所需技能，最多差一名，排除仅可局部参考的稿件。暂离、入卷和伺烛客资格按各关分别核对。",14,Sub,M(0,10,14,0)));
                return;
            }
            foreach(var option in list){
                var item=option.Page;bool on=current==option;
                var row=V(WrapText(item.Heading,14,on?Skin.Accent:Ink),WrapText(item.Credit+(item.ReferenceOnly?"    ·    片段参考":"    ·    技能 "+option.Open+" / "+item.Crew.Length),12,Sub,M(0,3)));
                var b=Flat(row,()=>{wanted=gardenLibraryId=item.Id;Build();},item.Heading,on?Skin.Tile:"Transparent",8);
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                if(on)b.Loaded+=(_,_)=>b.BringIntoView();
                left.Children.Add(MarginOf(b,M(0,0,5,3)));
            }
            detail.Child=GuideDetail(current,game);
        }
        entry.TextChanged+=(_,_)=>Build();Build();
        return GardenSplit(detail,Area(V(bar,Gap(5),field,Gap(6),buttons,Gap(6)),scroller),224,true);
    }
    UIElement GuideDetail(GL.Row card,bool game){
        var selected=card.Page;var stage=card.At;var team=card.Team;var match=card.Open;
        var jump=Pill("关卡打法",()=>{gardenTarget=stage.id;gardenTeam=false;GardenGo(game,3);},true,true,30,8);
        var open=Pill("图文 ↗",()=>Link(selected.Url),false,true,30,7);
        var movie=Pill("原稿 ↗",()=>Link(selected.Link()),false,true,30,7);
        var body=V(Pair(WrapText(stage.Label+"    "+selected.DisplayLevel,17,Skin.Light),H(open,movie,jump)));
        void Text(string note,string col,int size=13)=>body.Children.Add(WrapText(note,size,col,M(0,6,8,0)));
        Text(selected.Credit+"   /   "+selected.Date+"    ·    "+selected.Bv,Skin.Second);
        Text(selected.Grade(run.Difficulty),selected.SameLevel(run.Difficulty)?Sub:Amber);
        if(selected.Difference!="")Text(selected.Difference,Amber);
        if(selected.Warn!="")Text(selected.Warn,Amber);
        body.Children.Add(Rule(8));
        if(selected.ReferenceOnly)Text("下列为目录原阵表，仅对照局部打法，不作缺位或券面推荐。",Sub);
        else Text($"按本局可用名单，技能已开 {match} / {selected.Crew.Length}    ·    模组与专精另核",Skin.Accent);
        if(!selected.ReferenceOnly&&card.Missing==1){
            var lack=selected.Crew.Single(m=>!m.Eligible(run,team));
            string what=lack.Readiness(run,team);
            string reason=what switch{
                "未招"=>"有"+BG.Actors[lack.Name].job+"券时，先看本张券上有没有这个人，再核希望。",
                "不在可用名单"=>"先核对本关出战资格与归队情况，不重复招募。",
                "精英待核"=>"先在本局干员核对精英阶段。",
                _=>"确认本局还有进阶机会，别预先按已开技能安排。"
            };
            Text(lack.Move+"    "+what+"。"+reason,Skin.Second);
        }
        foreach(var m in selected.Crew){
            // Reference the filmed S3 in the discrepant solo, keeping the directory row verbatim.
            int slot=selected.Bv=="BV1aVgqzvEZ1"&&m.Name=="电弧"?3:m.Number;
            bool changed=slot!=m.Number;
            var line=Pair(WrapText((changed?"目录  ":"")+m.Label,13,Skin.Light),T(changed?"实拍 S"+slot:selected.ReferenceOnly?"目录":m.Readiness(run,team),12,changed?Amber:!selected.ReferenceOnly&&m.Eligible(run,team)?Skin.Second:Sub));
            body.Children.Add(MarginOf(GardenSkillLine(game,line,m.Name,BG.Rank(run,m.Name),team.Contains(m.Name),slot),M(0,5,8)));
        }
        Text(GS.Scope(run,stage),Sub,12);
        foreach(var clip in selected.Study){
            body.Children.Add(Rule(8));
            Text("P"+clip.Part+"    /    "+(clip.Matched?"画面对照":"仅参考局部打法"),Skin.Second);
            Text(clip.Action,Skin.Light,14);
            Text(clip.Conditions,Amber);
            foreach(var point in clip.Points){
                var time=Pill(point.Clock+" ↗",()=>Link(selected.Link(clip.Part,point.At)),false,true,26,8);
                body.Children.Add(MarginOf(StyleKit.Left(MarginOf(time,M(0,0,9)),WrapText(point.Observation,13,Sub)),M(0,6,7)));
            }
        }
        Text("阵容、技能和模组取自影语集。时码指向公开视频。攻略单独对照，不参与抓位排序或胜率统计。",Muted,12);
        return Scroll(body);
    }
}
