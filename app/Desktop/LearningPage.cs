using static Tide.V2;
using System.Windows.Controls.Primitives;
namespace Tide;
public sealed partial class Shell{
    long reviewId;
    int learnTab;
    UIElement LearningPage(bool game){
        var runs=new[]{run}.Concat(db.Recent(100)).ToArray();
        var selected=runs.FirstOrDefault(r=>r.Id==reviewId)??run;
        var local=KeyNodes.Events(selected.ActiveForecasts);
        var all=KeyNodes.Events(runs.SelectMany(g=>g.ActiveForecasts));
        string Caption(Run r)=>r==run?"本局  #"+r.Id:$"#{r.Id}    {r.At:MM/dd HH:mm}";
        var choose=Pick(Caption(selected),runs.Select(Caption),i=>{reviewId=runs[i].Id;ShowIcePanel(game,5);},154);
        var nav=new WrapPanel();
        string[] labels={"预测核对","公开路线","录像学习","AI 复盘","年度样本","预测边界","路线试走","抗干扰复盘","跨作者"};
        for(int k=0;k<labels.Length;k++){
            if(k==7&&FieldNotes.Current==null||k==8&&IceLessons.Library==null)continue;
            int tab=k;
            nav.Children.Add(Pill(labels[k],()=>{reviewingSignals=false;learnTab=tab;ShowIcePanel(game,5);},learnTab==k,false,27,10));
        }
        var top=V(learnTab>=4?(UIElement)nav:Pair(nav,choose),Gap(10));
        var body=V();
        if(!learnMaps)body.Children.Add(WrapText("地图记忆已关闭。开启后才会记录新预测。",13,Amber,M(0,0,0,9)));
        if(learnTab==0&&reviewingSignals)return ReviewSignals(selected,runs,game,testing);
        if(learnTab==4)return Area(top,AnnualPage(game));
        if(learnTab==5)return Area(top,FloorPanel());
        if(learnTab==6)return Area(top,SurveyPanel());
        if(learnTab==7&&FieldNotes.Current is {} study)return Area(top,PassagePanel(game,study));
        if(learnTab==8)return Area(top,DecisionPanel(game));
        if(learnTab==1){
            var labelsSeen=FilmStudy.Answers;
            body.Children.Add(Pair(T("早期样本    /    丶明久、赭青",16,Mint,true),T($"{FilmStudy.Films.Length} 局抽样    {labelsSeen.Length} 格配对",13,Ink)));
            body.Children.Add(WrapText(string.Join("     ",KeyNodes.Names.Select(k=>k+"  "+labelsSeen.Count(n=>n==k)))+
                $"     其他  {labelsSeen.Count(n=>!KeyNodes.Important(n))}",13,Amber,M(0,7)));
            body.Children.Add(WrapText("旧样本与年度样本有重合，不重复计票。悬停看揭晓，点击时码可回看原片。",12,Sub,M(0,0,0,5)));
            foreach(var film in FilmStudy.Films){
                var stamps=new WrapPanel();
                void AddStamp(int f,int time,string label,string tip){
                    var btn=Pill($"{f} 层  {label}",()=>Link(film.Url(time),(film.author??"丶明久")+" · "+film.opening+"开局 · "+tip),false,false,25,8);
                    btn.ToolTip=tip;stamps.Children.Add(btn);
                }
                foreach(var c in film.columns){
                    string when=FilmStudy.Time(c.before)+" → "+FilmStudy.Time(c.after);
                    AddStamp(c.floor,c.before,when,when+"    "+string.Join(" / ",c.answers.Select(n=>n==""?"—":n))+"\n"+c.note);
                }
                if(film.columns.Length==0)foreach(var s in film.seen)AddStamp(s.floor,s.time,FilmStudy.Time(s.time)+" 明牌",string.Join("、",s.labels)+"。仅用于同层共现。");
                var title=T(film.opening+(film.part>1?"  P"+film.part:""),13,Ink,true);title.Width=99;
                body.Children.Add(StyleKit.Left(title,stamps));body.Children.Add(Gap(4));
            }
            body.Children.Add(Rule(8));
            body.Children.Add(T("萨米路线资料    /    PRTS",17,Mint,true));
            body.Children.Add(WrapText($"已载入 {PublicRoutes.Data.areas.Sum(a=>a.Length)} 种排布。用 {PublicRoutes.Samples} 张公开图的 {PublicRoutes.Edges} 条连线校准间距，其中 {PublicRoutes.Vertical} 条为纵向。公开图不计入个人命中率。",13,Sub,M(0,6,0,3)));
            body.Children.Add(WrapText("根据可见列数、节点类型和分支数尝试对齐。画面边缘可能还有未显示的列。密文改写会暂停本区推测。",13,Sub));
            body.Children.Add(WrapText("重点追踪失与得、先行一步、树篱之途和诡意行商。二至五层的同层经验仅提示该找什么，不给具体格加票。",13,Amber));
            string[] notes={"4 列　首列两处战斗，末列两处诡意行商。自然生成不含先行一步、失与得。",
                "4 列　末列两处得偿所愿。","5 列　末列为险路恶敌。","5 列　末列三处得偿所愿。",
                "6 列　常规倒数第二列为命运所指，末列为险路恶敌。","4 列　行商、非战斗、战斗、险路恶敌。",
                "5 列　单路，按区域识别。","9 种短路线，仅按可见结构提示，不跨次配对。"};
            for(int f=1;f<=notes.Length;f++){
                var title=T(Catalog.IceAreas[f],14,f==CurrentRegion?Mint:Ink,true);title.Width=102;
                body.Children.Add(Rule(7));body.Children.Add(StyleKit.Left(title,WrapText(notes[f-1])));
            }
        }else if(learnTab>=2){
            if(game)body.Children.Add(V(WrapText("录像和 API 需在桌面端复核，避免遮挡游戏。"),Gap(),Pill("在主窗口查看",()=>OpenPage(0))));
            else if(learnTab==2)body.Children.Add(ReplayTools());
            else body.Children.Add(V(T("揭晓复核    /    "+Caption(selected),16,Ink,true),Gap(6),
                WrapText(local.Any(t=>t.Known)?FogAudit.Review(local):"还没有已核实的揭晓，暂无可提交的内容。"),Rule(),AstraTools(selected,FogAudit.Evidence(selected))));
        }else{
            var tiles=new UniformGrid{Columns=3,Rows=1};
            var score=KeyNodes.Evaluate(local);
            void Metric(string name,string number,string desc,bool active=false){
                tiles.Children.Add(Boxed(V(T(name,12,Sub),T(number,23,active?Mint:Ink,true,M(0,3)),T(desc,11,Sub)),
                    active?"#133C43":"#212D35",0,11,M(0,0,5)));
            }
            Metric("重点预测命中率",score.Precision,$"报对 {score.Hits} / 报过且已揭晓 {score.Guesses}",true);
            Metric("重点节点找回率",score.Recall,$"报对 {score.Hits} / 实际出现 {score.Actual}");
            Metric("诡秘待揭晓",local.Count(t=>!t.Known&&!t.Excluded).ToString(),"战斗不参与重点统计");
            body.Children.Add(tiles);body.Children.Add(Gap(7));
            var compare=Pill("探路线索核对    ›",()=>{reviewingSignals=true;ShowIcePanel(game,5);},false,false,29,9);
            compare.Name="ProbeInspect";
            body.Children.Add(Pair(WrapText("N15 另记探路分，查弱线索的误报和漏报。",12,Skin.Second,M(0,6,5,0)),compare));
            body.Children.Add(Gap(6));
            var areas=selected.Forecasts.Select(q=>q.Area)
                .Concat(selected.Steps.Where(s=>s.board?.observed==true).Select(s=>s.board!.floor))
                .Concat(selected.IgnoredAreas??new()).Where(i=>i is >=1 and <=7).Distinct().OrderBy(i=>i).ToArray();
            if(areas.Length>0&&!example){
                var controls=new WrapPanel();
                long id=selected.Id;
                foreach(int area in areas){
                    bool restore=selected.Ignores(area);
                    var button=Pill((restore?"恢复 ":"排除 ")+area+" 层",()=>{
                        if(!Catalog.Sami||example||db.Current.Id!=runs[0].Id)return;
                        ForgetReport();
                        if(selected==runs[0])Change(r=>r.SetIgnored(area,!restore),false);
                        else if(!db.CorrectArchivedArea(id,area,!restore)){
                            Say("记录已有变动，请重新选择该局。");ShowIcePanel(game,5);return;
                        }
                        hudMessage=$"第 {id} 局 · {Catalog.IceAreas[area]} · "+(restore?"已恢复原始记录":"已排除整层，保留原图");
                        Say(hudMessage);
                        if(!game)RefreshHud();
                        ShowIcePanel(game,5);
                    },restore,false,24,7);
                    button.ToolTip=Caption(selected)+" · "+Catalog.IceAreas[area]+
                        (restore?"，恢复原有记录，不补猜停用期间的揭晓。":"，保留原图，暂停整层推测、学习、计分与 AI 复盘。");
                    controls.Children.Add(MarginOf(button,M(0,0,4,4)));
                }
                int hidden=selected.Forecasts.Count(q=>q.Fog==KeyNodes.Mystery&&selected.Ignores(q.Area));
                body.Children.Add(WrapText($"第 {id} 局漏记了密文？可排除整层，停止推测、学习和计分，保留原图。"+
                    (hidden==0?"":$"已移出 {hidden} 条。"),12,Sub,M(0,0,0,5)));
                body.Children.Add(controls);
            }
            body.Children.Add(WrapText(local.Length==0&&selected.IgnoredAreas?.Count>0?"暂无参与核对的记录，恢复后可查看原预测。":
                selected.LocalReview!=""?selected.LocalReview:FogAudit.Review(local),13,Sub));
            var recent=KeyNodes.Evaluate(all);var legacy=KeyNodes.Evaluate(all,legacy:true);
            body.Children.Add(Rule(8));
            body.Children.Add(Pair(T(testing?"重点核对    /    隔离模拟":"重点核对    /    本局与最近 100 局",14,Ink,true),T("仅同一格、同一类型才算命中",12,Muted)));
            var breakdown=new UniformGrid{Rows=1,Columns=4,Margin=M(0,8,0,6)};
            foreach(var name in KeyNodes.Names){
                var m=KeyNodes.Evaluate(all,name);
                var box=Boxed(V(T(name,14,Amber,true),Gap(4),T(m.Counts,11,Sub),Gap(3),
                    T($"命中 {m.Precision}    找回 {m.Recall}",12,Ink)),"#27333D",0,9,M(0,0,5));
                box.ToolTip="误报包含把其他类型认成它。漏判包含未作答以及认成别的类型。";
                breakdown.Children.Add(box);
            }
            body.Children.Add(breakdown);
            var checkedFilms=all.Where(t=>t.Known&&t.Film!="").ToArray();
            var singles=checkedFilms.Where(t=>!t.Film.Contains('、')).ToArray();
            var groups=checkedFilms.Where(t=>t.Film.Contains('、')).ToArray();
            body.Children.Add(WrapText(checkedFilms.Length==0?"录像参考暂未揭晓，单独核对。":
                $"录像参考单项相符 {singles.Count(t=>t.Answer==t.Film)} / {singles.Length}    组合包含答案 {groups.Count(t=>t.Film.Split('、').Contains(t.Answer))} / {groups.Length}    与正式预测分开统计。",12,Sub,M(0,5)));
            body.Children.Add(WrapText($"新版    {recent.Counts}　　旧投票    {legacy.Counts}",12,Mint));
            body.Children.Add(WrapText("猜错重点类型会同时产生一次误报和一次漏判。没报但揭晓为重点也算漏判。",12,Muted,M(0,3)));
            body.Children.Add(Rule(8));
            body.Children.Add(T("首次预测    /    "+Caption(selected),14,Ink,true));
            if(local.Length==0)body.Children.Add(WrapText(selected.IgnoredAreas?.Count>0?"当前没有参与核对的记录。恢复楼层后可查看原记录。":
                "旧记录可作参考，首次预测从升级后开始。每次重新出发请点「新一局」。",13,Sub,M(0,5)));
            foreach(var q in local.Reverse().OrderByDescending(t=>KeyNodes.Important(t.Guess)||KeyNodes.Important(t.Answer))){
                var spot=selected.Steps.ElementAtOrDefault(q.Step)?.board?.nodes.ElementAtOrDefault(q.Node);
                string p=spot==null?"":$" · {spot.col+1} 列 {spot.row+1} 行";
                string result=q.Excluded?"已排除":!q.Known?"待揭晓":q.Hit&&KeyNodes.Important(q.Answer)?"命中":
                    KeyNodes.Important(q.Answer)?KeyNodes.Important(q.Guess)?"类型混淆":"漏判":KeyNodes.Important(q.Guess)?"误报":"非重点";
                string line=Catalog.IceAreas[q.Area]+p+"    "+q.Fog+"    "+(q.Guess==""?"未预测":q.Guess)+"  →  "+(q.Known?q.Answer:"—");
                if(q.Film!="")line+="    录像参考 · "+q.Film;
                var row=Pair(WrapText(line,13,Ink),T(result,12,result=="命中"?Mint:result is "误报" or "漏判" or "类型混淆"?Amber:Sub,true));
                row.ToolTip="首次画面中的行列。"+q.Evidence+"    旧投票 · "+(q.Old==""?"未预测":q.Old);
                body.Children.Add(Boxed(row,"#242F36",0,8,M(0,5)));
            }
        }
        return Area(top,Scroll(body));
    }
}
