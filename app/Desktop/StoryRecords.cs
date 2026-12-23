using static Tide.V2;
using SL=Tide.StoryLibrary;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell
{
    long storyRunId;
    int storyVisit=-1;
    bool storyCatalog;
    string storyFilm="";
    int storyLimit=60;
    static IEnumerable<SarkazObservation> Past(Run r)=>r.Sarkaz?.History??Enumerable.Empty<SarkazObservation>();
    static UIElement StoryRow(SarkazObservation v){
        string code=SarkazData.Area(v.Area)+" · "+Grade(v.Difficulty)+" · "+v.Rule+" · "+(v.Free?"免费":"扣 1 缕");
        string label=SarkazData.Name(v.Before)+" → "+SarkazData.Name(v.After);
        string estimate=v.Rule!="普通"?"按确定规则单列":v.Forecast is {Length:15}
            ?"事前  "+new SarkazGuess(v.Forecast,0,0,"").Top():"当时无可用估计";
        return CoachStrip(V(Pair(T(label,14,Ink,true),T(v.At.ToString("MM-dd HH:mm"),12,Sub)),
            WrapText(code,12,Sub),WrapText(estimate,12,Mint)),false);
    }
    UIElement StoryRecords(){
        var rows=new[]{run}.Concat(db.Recent(storyLimit)).ToArray();
        var selected=rows.FirstOrDefault(x=>x.Id==storyRunId)??run;
        var frames=selected.Steps.Where(q=>q.board?.MindMap!=null).ToArray();
        int i=storyVisit<0||storyVisit>=frames.Length?frames.Length-1:storyVisit;
        var head=V(FolioBanner(4,"我的探索","JOURNAL",
            H(MarginOf(TurnLaunch(selected),M(0,0,7)),Pill("本机学习",()=>{storyCatalog=false;StoryGo(false,5);},false,true)),true),Gap(10));
        var list=V();
        foreach(var r in rows){
            var code="#"+r.Id+"   "+Grade(r.Difficulty)+"  ·  "+SarkazData.Area(r.Floor);
            var title=r.At.ToString("MM-dd HH:mm")+"   "+(r.Done?Outcome(r):r.Id==run.Id?"本局":"未结算")+(r.Score is int sc?"　"+sc+" 分":"");
            var body=V(T(code,14,Ink,true),T(title,12,Sub,false,M(0,5)),WrapText(
                $"已招 {BG.Members(r).Length}   地图 {r.Steps.Count(s=>s.board!=null)}   刷新 {Past(r).Count()}",12,r.Id==selected.Id?Mint:Sub));
            var record=Flat(body,()=>{storyRunId=r.Id;storyVisit=-1;Nav(4);},code,r.Id==selected.Id?Slate:StyleKit.Panel,11);
            LeafRow(record,r.Id==selected.Id,Alloy);list.Children.Add(MarginOf(record,M(0,0,5,6)));
        }
        if(rows.Length>storyLimit)list.Children.Add(Pill("更多探索",()=>{storyLimit+=60;Nav(4);},false,true));
        var detail=V();
        if(i>=0){
            var frame=frames[i];
            var b=frame.board!;
            void Move(int pos){storyVisit=Math.Clamp(pos,0,frames.Length-1);Nav(4);}
            var back=Pill("前一张",()=>Move(i-1),false,true,27,7);back.IsEnabled=i>0;
            var next=Pill("后一张",()=>Move(i+1),false,true,27,7);next.IsEnabled=i+1<frames.Length;
            var moves=H(back,next,Pill("最近",()=>Move(frames.Length-1),false,true,27,7));
            detail.Children.Add(Pair(T($"地图 {i+1}/{frames.Length}  ·  {frame.time:HH:mm:ss}  ·  {SarkazData.Area(b.floor)}",15,Mint,true),moves));
            detail.Children.Add(WrapText(b.source+"   "+b.MindMap!.Meter.Label+"   ·   按记录时的连线显示",13,Sub,M(0,4,0,6)));
            var chart=new StoryChart(b,null,new SarkazEffects(selected,b.floor)){Height=316,IsHitTestVisible=false};
            detail.Children.Add(new ScrollViewer{Content=chart,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled});
        }else detail.Children.Add(StoryStrip("还没有地图","识别到完整地图或手动登记后，可以在这里回看路线和资源变化。",Sub));
        detail.Children.Add(Gap(10));
        detail.Children.Add(StoryStrip("本局已招",BG.Members(selected) is {Length:>0} names?string.Join("、",names):"未记录"));
        detail.Children.Add(WrapText(SarkazForecast.Audit(Past(selected)),14,Mint,M(0,10,0,4)));
        foreach(var obs in Past(selected).Reverse())detail.Children.Add(StoryRow(obs));
        foreach(var step in selected.Steps.Where(x=>x.board==null).Reverse().Take(120))
            detail.Children.Add(WrapText(step.time.ToString("HH:mm:ss")+"    "+step.text,13,Sub,M(0,3)));
        var col=Scroll(list);col.Width=255;
        return Lacquer(Area(head,StyleKit.Left(MarginOf(col,M(0,0,15)),Scroll(detail)),selected.Id==run.Id?RecScore():null),14);
    }
    static string FilmLabel(SL.RunVideo p)=>p.pool+" · "+p.player+" · P"+p.part+"  "+p.date;
    static string FilmWords(SL.RunVideo p)=>string.Join(" ",new[]{p.title,p.pool,p.bv,p.player,p.date,p.band,p.opening,
        p.context,p.draft,p.path,p.restrictions,p.status}.Concat(p.fights.Select(x=>x.stage+" "+x.outcome+" "+string.Join(" ",x.roster)))
        .Concat(p.decisions.Select(x=>x.notes)).Concat(p.actions.Select(x=>x.name)));
    static string StoryMeter(double[] q)=>q is {Length:4}?$"{q[1]} 缕 {q[2]}/{q[3]}":"";
    UIElement StoryFilm(bool game,SL.RunVideo p){
        var box=V(WrapText(p.title,16,Ink,M(0,0,0,4)),
            WrapText(FilmLabel(p)+"　"+Grade(p.difficulty)+"　"+StoryScore(p),12,Mint,M(0,0,0,6)));
        box.Children.Add(Pair(WrapText(p.band+"　"+p.opening,13,Ink),StoryStamp("原作",p.url,0,p.title)));
        if(p.restrictions!="")box.Children.Add(WrapText(p.restrictions,12,Amber,M(0,3)));
        if(p.context!="")box.Children.Add(WrapText(p.context,13,Sub,M(0,3)));
        if(p.path!="")box.Children.Add(StoryStrip("路线取舍",p.path));
        foreach(var d in p.decisions){
            string text=StoryMeter(d.before)+(d.before.Length==4&&d.after.Length==4?" → ":"")+StoryMeter(d.after);
            var row=V();
            if(text!="")row.Children.Add(WrapText(text,12,Mint));
            row.Children.Add(WrapText(d.notes,13,Ink));
            box.Children.Add(StyleKit.Left(MarginOf(StoryStamp("",p.url,d.t,p.title),M(0,1,7,0)),MarginOf(row,M(0,2,0,6))));
        }
        if(p.draft!="")box.Children.Add(StoryStrip("抓位回看",p.draft));
        if(p.fights.Length>0){
            box.Children.Add(WrapText("逐段观察  ·  点击查看当时的出战和失误",13,Sub,M(0,6,0,2)));
            foreach(var g in p.fights){
                var st=SarkazData.Stages.Value.FirstOrDefault(s=>NormalizeStage(s.name)==NormalizeStage(g.stage)&&(g.variant.Length==0||g.variant==s.kind));
                if(st==null)continue;
                var label=g.stage+(g.Interrupted?" · "+g.outcome:"")+"  ·  "+g.roster.Length+" 人";
                box.Children.Add(Pair(Flat(WrapText(label+"　"+g.advice,13,g.Interrupted?Amber:Ink),()=>{
                    storyGoal=st.id;storyCase=p.key+"-"+Array.IndexOf(p.fights,g);StoryGo(game,4);
                },label,StyleKit.Panel,8),StoryStamp("",p.url,g.squadAt,p.title)));
            }
        }
        box.Children.Add(WrapText("识别到的首招与进阶  ·  仅列有第二处画面支持的记录，可能漏记",12,Sub,M(0,8,0,4)));
        var actions=new WrapPanel();
        foreach(var t in p.actions)actions.Children.Add(MarginOf(StoryStamp(t.name+(t.action=="promotion"?" ↑":" ＋"),p.url,t.t,p.title),M(0,0,4,5)));
        box.Children.Add(actions);
        if(p.actions.Length==0)box.Children.Add(WrapText("该分 P 没有达到交叉核对条件的记录。",12,Sub));
        return box;
    }
    UIElement StoryCatalog(bool game,SL.Archive all){
        var search=Input(storySearch,"选手、关卡、干员或 BV");search.MaxLength=60;
        void Filter(){storySearch=search.Text.Trim();storyFilm="";RedrawStory(game);}
        search.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;Filter();}};
        string[] terms=storySearch.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var results=all.videos.Where(p=>terms.Length==0||terms.All(t=>FilmWords(p).Contains(t,StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(p=>p.fights.Length>0).ThenByDescending(p=>p.date).ToArray();
        var top=V(Pair(search,Pill("搜索",Filter,false,true,35,7)),
            Pair(T("找到 "+results.Length+" 个分 P",12,Sub),Pill("重置",()=>{search.Text="";Filter();},false,true,26,7)),Gap(4));
        var sel=results.FirstOrDefault(s=>s.key==storyFilm)??results.FirstOrDefault();
        var list=V();
        var menu=Scroll(list);
        foreach(var p in results){
            string label=FilmLabel(p);
            var row=V(T(p.player+" · "+p.pool,14,p==sel?Mint:Ink,true),
                T(p.bv+"  P"+p.part,12,Sub),WrapText(p.band+string.Join(" ",p.fights.Select(x=>" "+x.stage)),12,Sub));
            var action=Flat(row,()=>{storyFilm=p.key;RedrawStory(game);},label,p==sel?Slate:StyleKit.Panel,7);
            action.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            if(sel==p)action.Loaded+=(_,_)=>action.BringIntoView();
            list.Children.Add(MarginOf(action,M(0,0,3,4)));
        }
        var col=Area(top,menu);col.Width=264;
        UIElement info=sel==null?StoryStrip("没有匹配的场次","试试缩短人名、关名或清空搜索。",Sub):StoryFilm(game,sel);
        return StyleKit.Left(MarginOf(col,M(0,0,12)),Scroll(info));
    }
    UIElement StoryLearning(bool game){
        var all=SL.Films.Value;
        var tabs=H(Pill("本机刷新",()=>{storyCatalog=false;RedrawStory(game);},!storyCatalog,true,28,9),
            Pill($"录像库 · {all.pages}",()=>{storyCatalog=true;RedrawStory(game);},storyCatalog,true,28,9));
        var head=V(Pair(tabs,T(all.complete?"整稿留出已验证":"开发样本 · 评测中",12,all.complete?Mint:Amber)),Gap(8));
        if(storyCatalog)return Area(head,StoryCatalog(game,all));
        var past=new[]{run}.Concat(db.Recent(99)).SelectMany(Past).OrderByDescending(x=>x.At).ToArray();
        var summary=V(Pair(T("近 100 局",15,Ink,true),
            Pill(storyLearn?"积累中":"已暂停",()=>{
                storyLearn=!storyLearn;db.Set("sarkaz-memory",storyLearn?"1":"0");storyTrace.Reset();RedrawStory(game);
            },storyLearn,true)),WrapText(SarkazForecast.Audit(past),14,Mint,M(0,5)),
            WrapText("刷新前后格子、锚点、确认框、余额和成功提示需一致。录像、手动改图和截图导入都不会加入本机样本。",12,Sub,M(0,4,0,7)));
        foreach(var q in past.Take(50))summary.Children.Add(StoryRow(q));
        if(past.Length==0)summary.Children.Add(StoryStrip("等待一次完整刷新","游戏画面保持地图可见。采集到稳定画面后，操作确认与结果都会核对。太快或遮挡时会跳过。",Sub));
        var stats=V(StoryStrip("离线资料",$"{all.submissions} 稿 · {all.pages} 个分 P · {all.seconds/3600} 小时\n"+
            $"人工复盘 {all.videos.Sum(v=>v.fights.Length)} 场，含 {all.videos.Sum(v=>v.fights.Count(g=>g.Interrupted))} 场中止或未见结尾，另有影语集 {SL.Clips.Value.Length} 条。"),
            Gap(6),StoryStrip("如何读概率","只在 N18 提供年度统计。刷新结果和缺图标参考分开评测。缺图标是人工遮住已知节点后的对照，不能据此确认暗格。",Amber));
        if(SarkazForecast.Source is SarkazBundle source){
            string Model(SarkazModel v)=>(v.upgraded?"已采用改进模型":"保留基线")+$"　开发 {v.n} 条 · 留出 {v.heldBV} 稿 {v.held} 条";
            stats.Children.Add(Gap(6));stats.Children.Add(StoryStrip("刷新结果",Model(source.roll)));
            stats.Children.Add(Gap(6));stats.Children.Add(StoryStrip("缺图标参考",Model(source.mask)));
        }else stats.Children.Add(WrapText("未载入通过核对的统计表，仅显示确定规则。",12,Amber,M(0,6)));
        stats.Children.Add(Gap(6));stats.Children.Add(StoryStrip("不同来源怎么用",
            $"年度开发 {all.training} 稿，整稿留出 {all.held} 稿。断章补充、仙术杯和其他赛局单独查阅。比赛有禁选与计分条件，保留失败局。",Sub));
        return Area(head,Split(Scroll(summary),Scroll(stats),324));
    }
}
