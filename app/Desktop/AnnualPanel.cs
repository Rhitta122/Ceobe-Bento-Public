using static Tide.V2;
namespace Tide;

public sealed partial class Shell{
    int sampleChoice,sampleFloor,samplePage,draftJob;
    bool sampleSightings;
    static readonly string[] AnnualFilters=AnnualStudy.Priority.Concat(new[]{"其他","片单"}).ToArray();

    Button Stamp(AnnualStudy.Part source,double time,string label,string detail){
        string when=AnnualStudy.Time(time);
        string tip=source.title+"  P"+source.part+"\n"+detail+"\n"+source.Location+"   ·   "+when;
        var b=Pill(label+" "+when,()=>Link(source.Url(time),tip),false,false,25,7);
        b.ToolTip=tip;System.Windows.Automation.AutomationProperties.SetName(b,label+" "+when+" "+detail);
        return b;
    }
    UIElement StudyLinks(AnnualStudy.Example e){
        var r=e.Cell;var p=e.Source;
        string tip=$"{r.area} 层 · 自上第 {r.row} 格 · {r.label}"+(r.@checked?" · 已回看":" · 多帧匹配");
        var links=new WrapPanel();
        links.Children.Add(Stamp(p,r.before,"隐藏",tip));
        links.Children.Add(Stamp(p,r.after,"揭晓",tip));
        return links;
    }
    static string Direction(AnnualStudy.Cell r){
        int i=r.row-1;
        bool up=i>0&&r.vertical[i-1]=='1',down=i<r.vertical.Length&&r.vertical[i]=='1';
        string word=up&&down?"上下相连":up?"连到上格":down?"连到下格":"";
        if(word=="")word=(i>0&&r.vertical[i-1]=='?'||i<r.vertical.Length&&r.vertical[i]=='?')?"纵线待核":"无纵连";
        return word;
    }
    static string GeometryNote(AnnualStudy.Cell r){
        var labels=r.shape.Select((c,i)=>i+1==r.row?"〔?〕":c=='命'?"命运":c=='战'?"战":"?").ToArray();
        return "自上而下   "+string.Join("   ",labels)+"\n来路   "+r.left+"    去路   "+r.right+
            "\n纵向   "+r.vertical+"    1 表示相连，0 表示未连，? 表示看不清。";
    }
    static string DurationLabel(int seconds)=>$"{seconds/3600} 小时 {seconds/60%60:00} 分";
    UIElement AnnualPage(bool game){
        var d=AnnualStudy.Data;
        if(d==null)return WrapText("年度资料未载入。个人记录和原有公开路线仍可使用。",13,Amber);
        var t=d.stats;
        var panel=V();
        string scope=d.final?"年度样本":"开发预览";
        var heading=Pair(T($"丶明久    /    萨米 N15    ·    {scope}",16,Mint,true),
            T($"{t.bvCount} 稿    {t.parts} 分 P    {DurationLabel(t.seconds)}",12,Ink));
        panel.Children.Add(heading);
        panel.Children.Add(WrapText($"问号揭晓 {t.pairs} 格，其中逐项回看 {t.checkedPairs} 格。招募与进阶 {t.choices} 次。明牌只用于同层提示。",12,Sub,M(0,2,0,8)));
        bool catalog=sampleChoice==AnnualFilters.Length-1;
        bool sightings=sampleSightings&&!catalog;
        var tabs=new WrapPanel();
        var subset=AnnualStudy.Rows.Where(e=>sampleFloor==0||sampleFloor+1==e.Cell.area).ToArray();
        var observations=d.parts.SelectMany(p=>p.seen.Where(s=>sampleFloor==0||s.area==sampleFloor+1)
            .Select(s=>(source:p,item:s))).OrderByDescending(v=>v.source.date).ThenBy(v=>v.item.time).ToArray();
        IEnumerable<AnnualStudy.Example> Filter(int index)=>subset.Where(e=>index==4?!KeyNodes.Important(e.Cell.label):
            e.Cell.label==AnnualFilters[index]);
        void ChangeFilter(int idx,int f){sampleChoice=idx;sampleFloor=f;samplePage=0;ShowIcePanel(game,5);}
        var mode=Pick(sampleSightings?"同层出现":"问号揭晓",new[]{"问号揭晓","同层出现"},i=>{
            sampleSightings=i==1;ChangeFilter(sampleChoice<4?sampleChoice:0,sampleFloor);
        },106);
        mode.Margin=M(0,0,8,3);tabs.Children.Add(mode);
        for(int k=0;k<AnnualFilters.Length;k++){
            int idx=k;
            if(sampleSightings&&idx==4)continue;
            string text=AnnualFilters[k]+" "+(idx==5?t.parts:sampleSightings?
                observations.Count(v=>v.item.label==AnnualFilters[idx]):Filter(idx).Count());
            var btn=Pill(text,()=>ChangeFilter(idx,sampleFloor),sampleChoice==k,true,27,8);
            btn.Margin=M(0,0,5,3);tabs.Children.Add(btn);
        }
        string[] floors={"全部楼层","第 2 层","第 3 层","第 4 层","第 5 层"};
        panel.Children.Add(catalog?tabs:Pair(tabs,Pick(floors[sampleFloor],floors,i=>ChangeFilter(sampleChoice,i),109)));
        var results=V();
        var seenHere=observations.Where(v=>v.item.label==AnnualFilters[sampleChoice]).ToArray();
        var records=catalog||sightings?Array.Empty<AnnualStudy.Example>():Filter(sampleChoice)
            .OrderByDescending(r=>r.Cell.@checked).ThenByDescending(r=>r.Source.date).ToArray();
        const int perPage=10;
        int count=catalog?t.parts:sightings?seenHere.Length:records.Length,pages=Math.Max(1,(count+perPage-1)/perPage);
        samplePage=Math.Clamp(samplePage,0,pages-1);
        int start=samplePage*perPage;
        var page=H();
        if(pages>1){
            var prev=Pill("上一页",()=>{samplePage--;ShowIcePanel(game,5);},false,false,24,7);prev.IsEnabled=samplePage>0;
            var next=Pill("下一页",()=>{samplePage++;ShowIcePanel(game,5);},false,false,24,7);next.IsEnabled=samplePage+1<pages;
            page.Children.Add(prev);page.Children.Add(T($"{samplePage+1} / {pages}",12,Ink,false,M(3,0,8)));page.Children.Add(next);
        }
        panel.Children.Add(Pair(WrapText(catalog?"每个分 P 均从片头读到片尾，未见问号揭晓时保留空缺。":
            sightings?"每个分 P 每层每类取一次，含揭晓后可见的节点。点击时码回看同层画面。":
            "格序从上往下。悬停看连线，点击时码可核对原片。",12,Sub),page));
        panel.Children.Add(Gap(6));
        int stripe=0;
        void Row(UIElement content,string tip){
            var bar=Boxed(content,stripe++%2==0?"#26333D":"#19252D",0,7,M(0,0,0,2));
            bar.ToolTip=tip;results.Children.Add(bar);
        }
        if(catalog){
            foreach(var p in d.parts.Skip(start).Take(perPage)){
                string status=$"揭晓 {p.rows.Length}   选人 {p.draft.Length}";
                var name=T(p.title,13,Ink,false,M(7,0,10));
                Row(StyleKit.Left(Stamp(p,0,"P"+p.part,p.date),Pair(name,T(status,12,Sub))),
                    $"{p.Location}   {p.date}\n{p.title}\n读至片尾 · {p.frames} 帧 · 时间缺口 {p.gaps} · 临时文件已清理");
            }
        }else if(sightings){
            foreach(var x in seenHere.Skip(start).Take(perPage)){
                var p=x.source;var s=x.item;
                var labels=p.seen.Where(w=>w.area==s.area&&w.label!=s.label)
                    .OrderBy(w=>Array.IndexOf(AnnualStudy.Priority,w.label)).ToArray();
                string title=$"第 {s.area} 层   {s.label}";
                var label=T(title,13,Mint,true);label.Width=149;
                var others=H();
                if(labels.Length==0)others.Children.Add(T("其他重点格未确认",12,Sub));
                else{
                    others.Children.Add(T("同层",12,Sub,false,M(0,0,8)));
                    foreach(var w in labels)others.Children.Add(Stamp(p,w.time,KeyNodes.Brief(w.label),title+"  同层还见 "+w.label));
                }
                var date=T(p.date+"   P"+p.part,12,Sub,false,M(0,0,12));
                Row(Pair(H(label,others),H(date,Stamp(p,s.time,"出现",title))),p.Location+"\n"+p.title);
            }
            if(count==0)results.Children.Add(WrapText("这一层还没核对到这类节点，试试切换楼层。",13,Sub,M(0,8)));
        }else{
            foreach(var e in records.Skip(start).Take(perPage)){
                var c=e.Cell;
                var location=T($"{c.area} 层   第 {c.row} / {c.shape.Length} 格",13,Ink,true);location.Width=118;
                var info=H(location,T(c.label,13,Mint,true),T("    "+Direction(c),12,Sub));
                var mark=T(c.@checked?"已回看":"多帧匹配",12,c.@checked?Ink:Sub,false,M(5,0,13));
                var source=T(e.Source.date+"   P"+e.Source.part,12,Sub,false,M(0,0,14));
                source.ToolTip=e.Source.Location+"\n"+e.Source.title;
                var links=H(source,mark,StudyLinks(e));
                Row(Pair(info,links),e.Source.date+"  "+e.Source.title+"\n"+GeometryNote(c));
            }
            if(count==0)results.Children.Add(WrapText("这一层暂时没有可核对的同类揭晓。可以切到全部楼层。",13,Sub,M(0,8)));
        }
        var foot=WrapText($"{d.interval[0]} 至 {d.interval[1]}   ·   同一投稿只投一票。原片中可见的选择和揭晓不计入你的实战成绩。",12,Muted,M(0,5));
        return Area(panel,Scroll(results),foot);
    }
    static string TierName(string name){
        foreach(var row in IceData.Picks){
            var tiers=new[]{row.t0,row.t1,row.t2};
            for(int i=0;i<tiers.Length;i++)
                if(tiers[i].Split('、').Any(v=>v.Split('（')[0]==name))return "T"+i;
        }
        return "—";
    }
    static string DraftUse(string ticket)=>ticket switch{
        "先锋"=>"缺费用或反隐先比较伊内丝。只缺开局挡人回费，芬可以省下希望。",
        "近卫"=>"先看眼前能否守线。玛恩纳要留启动时间，缺常驻阻挡时先解决前排。",
        "狙击"=>"优先保证对空和清场。希望紧就比较克洛丝，需要爆发再看主力进阶。",
        "特种"=>"空队比较新约能天使和望。已有主力时，按下一战需要补打断或单体输出。",
        "术师"=>"高防先补法伤。要多目标清场可比较圣聆初雪、逻各斯和莫菲丝。",
        "医疗"=>"先保证开局奶量。缺群体治疗或法术减伤，再比较夜莺等对策。",
        "重装"=>"优先解决阻挡和续航。低希望看斑点，缺主力前排再比较黍等六星。",
        _=>"已有输出才考虑放大伤害。需要停顿控场先看铃兰，能频繁放技能再看冻河。"
    };
    UIElement ChoiceLinks(IReadOnlyList<AnnualStudy.Selection> options){
        var host=new Border();
        void Show(int index){
            var example=options[index];var s=example.Event;
            var part=example.Source;
            string action=ActionName(s);
            string cost=s.cost is int price?"  "+price+" 希望":"";
            string detail=s.ticket+"   "+s.selected+"   "+action+cost+"   "+(s.@checked?"已回看":"卡片和入队同名");
            var left=Pick(action+cost,options.Select(o=>{
                string decision=ActionName(o.Event);
                return $"{o.Source.date}  P{o.Source.part}   {decision}  {AnnualStudy.Time(o.Event.before)}";
            }),Show,118);
            left.ToolTip=detail+"\n点击切换到同一干员的其他记录";
            var date=T(part.date+"   P"+part.part,12,Sub,false,M(0,0,12));
            date.ToolTip=part.Location+"\n"+part.title;
            host.Child=H(date,MarginOf(left,M(0,0,6)),Stamp(part,s.before,"选中",detail),Stamp(part,s.after,"结果",detail));
        }
        Show(0);
        return host;
    }
    static string ActionName(AnnualStudy.Choice s)=>
        s.decision=="promotion"?"进阶":s.temporary==true?"临招":s.support==true?"助战":"招募";

    // Keep the published tier order. Recorded choices can supply an example
    // for the current budget but cannot raise or lower an operator's grade.
    internal static string DraftExample(string ticket,Run game,int plan,IEnumerable<AnnualStudy.Selection> observations){
        var events=observations.Where(e=>e.Event.ticket==ticket).ToArray();
        bool Have(string name)=>game.Team.Contains(name)||game.Roster.Contains(name);
        int? price=LunchCoach.SnowPrice(game,6,false,plan),hope=DraftGuide.Hope(game);
        if(hope==null||price==null)return "";
        bool enough=hope>=price;
        var picks=events.Where(e=>e.Event.@checked&&e.Event.cost.HasValue&&
                !Have(e.Event.selected)&&ActionName(e.Event)=="招募"&&
                (enough?TierName(e.Event.selected) is "T0" or "T1":
                        e.Event.cost==0&&FreeRole(e.Event.selected)))
           .GroupBy(e=>e.Event.selected).Select(g=>(name:g.Key,count:g.Select(e=>e.Source.bv).Distinct().Count()))
           .Where(x=>x.count>=2).OrderBy(x=>TierName(x.name)).ThenByDescending(x=>x.count)
           .ThenBy(x=>x.name,StringComparer.Ordinal).FirstOrDefault();
        if(picks.count==0)return "";
        return (enough?"可先比较":"想省希望可看")+picks.name+"（"+picks.count+" 稿已核招募）。";
    }
    static bool FreeRole(string s)=>s is "芬" or "香草" or "翎羽" or "泡普卡" or "月见夜" or "玫兰莎" or
        "斑点" or "米格鲁" or "卡缇" or "黑角" or "Friston-3" or "THRM-EX" or "炎熔" or "史都华德" or
        "杜林" or "克洛丝" or "安德切尔" or "巡林者" or "正义骑士号" or "安赛尔" or "芙蓉" or
        "Lancet-2" or "梓兰" or "PhonoR-0" or "U-Official" or "泰拉大陆调查团";
    UIElement AnnualDraft(Action redraw){
        if(AnnualStudy.Data==null)return WrapText("年度资料未载入，六星档位和按需建议仍可使用。",13,Amber);
        var picks=IceData.Picks.ToArray();
        string job=picks[draftJob].ticket;
        var filters=new WrapPanel();
        for(int j=0;j<picks.Length;j++){
            int k=j;
            filters.Children.Add(Pill(picks[k].ticket,()=>{draftJob=k;redraw();},k==draftJob,false,26,9));
        }
        var example=DraftExample(job,run,draftPlan,AnnualStudy.Draft);
        var body=V(filters,WrapText(DraftUse(job)+"  "+example,13,Mint,M(0,7,0,6)));
        var rows=AnnualStudy.Draft.Where(x=>x.Event.ticket==job).GroupBy(x=>x.Event.selected)
            .Select(g=>new{
                name=g.Key,tier=TierName(g.Key),
                recruit=g.Where(e=>e.Event.decision=="recruit"&&e.Event.temporary!=true).Select(e=>e.Source.bv).Distinct().Count(),
                up=g.Where(e=>e.Event.decision=="promotion").Select(e=>e.Source.bv).Distinct().Count(),
                temp=g.Where(e=>e.Event.temporary==true&&e.Event.decision=="recruit").Select(e=>e.Source.bv).Distinct().Count(),
                examples=g.OrderByDescending(e=>e.Event.@checked).ThenByDescending(e=>e.Source.date).ThenBy(e=>e.Event.before).ToList()
            }).OrderBy(r=>r.tier=="—"?"Z":r.tier,StringComparer.Ordinal).ThenByDescending(r=>r.recruit).ThenByDescending(r=>r.up).ToArray();
        int line=0;
        foreach(var r in rows){
            var grade=T(r.tier,13,r.tier=="T0"?Amber:Sub,true);grade.Width=38;
            var name=T(r.name,14,Ink,true);name.Width=136;name.ToolTip=r.name;
            var count=T($"招募 {r.recruit}    进阶 {r.up}"+(r.temp>0?$"    临招 {r.temp}":""),12,Sub);
            int borrowed=r.examples.Where(e=>e.Event.support==true).Select(e=>e.Source.bv).Distinct().Count();
            count.ToolTip="同一投稿同一干员每种动作最多计一次。已知临招单列。"+
                (borrowed>0?$"招募中确认有 {borrowed} 稿为助战。":"")+"选人卡与入队同名也计入下方记录，预算建议只用已核价格的常规招募。";
            var active=run.Team.Contains(r.name)||run.Roster.Contains(r.name);
            if(active)name.Foreground=C(Mint);
            var action=ChoiceLinks(r.examples);
            var bar=Pair(StyleKit.Left(H(grade,name),count),action);
            var tile=Boxed(bar,line++%2==0?"#26333D":"#19252D",0,7,M(0,0,0,2));
            body.Children.Add(tile);
        }
        if(rows.Length==0)body.Children.Add(WrapText("尚未找到能把这类券的选人和入队相互核对的记录。",13,Sub,M(0,5)));
        return body;
    }
}
