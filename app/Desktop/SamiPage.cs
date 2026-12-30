using System.Windows.Controls.Primitives;
using static Tide.V2;
namespace Tide;
public sealed partial class Shell{
    static readonly string[] iceTabs={"地图","关卡","事件","坍缩范式","抓位榜","学习复盘","本局打法"};
    int CurrentRegion=>iceArea>0?iceArea:run.Floor>0?run.Floor:1;
    Board? IceLatest(int f)=>run.Steps.LastOrDefault(s=>s.board?.floor==f)?.board;
    IceBoard IceVisual(Board? b){
        var view=new IceBoard(b,b!=null&&iceFrames.TryGetValue(b.floor,out var cached)&&ReferenceEquals(cached.map,b)?cached.frame:null);
        if(b!=null&&learnMaps){
            var report=MemoryFor(b);
            view.Badges=Targets(b,report);
            foreach(var i in view.Badges){
                var h=report.Hints[i];string value=KeyNodes.Best(h);
                if(h.Trace!="")view.Highlights[i]="待核 "+KeyNodes.Brief(h.Trace);
                else if(KeyNodes.Important(value))view.Highlights[i]=(h.Recall!=""?"曾见 ":"推测 ")+KeyNodes.Brief(value);
                else if(h.Film!="")view.Highlights[i]=KeyNodes.Important(h.Film)?"参考 "+KeyNodes.Brief(h.Film):"参考 组合";
            }
            view.Caption=i=>MemoryText(b.nodes[i],report.Hints.GetValueOrDefault(i))+"\n"+SamiEnvironment.Directions(b,i,view.TrialLines);
        }else if(b!=null)view.Caption=i=>IceData.Hint(b.nodes[i].type)+"\n"+SamiEnvironment.Directions(b,i,view.TrialLines);
        return view;
    }
    FrameworkElement IceBackdrop(){
        var board=IceVisual(IceLatest(CurrentRegion));board.Width=1600;board.Height=900;
        if(mode!=""){board.Opacity=.48;board.IsHitTestVisible=false;}
        return board;
    }
    void IceShortcuts(Canvas c){
        var list=V();
        void Quick(string name,Action action){
            string geometry=name switch{
                "密文板"=>"M3,20 L12,3 21,20 Z M8,17 L12,10 16,17 Z",
                "范式"=>"M12,2 L22,12 12,22 2,12 Z M2,12 H22 M12,2 V22",
                "事件"=>"M4,20 V15 L12,8 20,15 V20 M12,8 V2 M1,20 H7 M17,20 H23",
                "推演"=>"M2,18 L8,8 14,14 21,3 M13,3 H21 V10",
                "打法"=>"M12,2 L21,6 20,14 12,22 4,14 3,6 Z M7,11 L11,15 17,8",
                _=>"M3,21 V11 H7 V21 Z M10,21 V3 H14 V21 Z M17,21 V7 H21 V21 Z"
            };
            var mark=new System.Windows.Shapes.Path{Data=Geometry.Parse(geometry),Stroke=C(name=="密文板"?Mint:Ink),
                Width=16,Height=16,StrokeThickness=1.7,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};
            list.Children.Add(ThemedShortcut(mark,name,action,name=="密文板"));
        }
        void Page(int tab){iceTab=tab;TogglePanel("地图");}
        Quick("密文板",()=>{bagTab=1;TogglePanel("藏品");});Quick("范式",()=>Page(3));Quick("事件",()=>Page(2));Quick("抓位",()=>Page(4));
        Quick("打法",()=>{coachView=0;Page(6);});
        if(iceMark!=null||run.StageId!=""||live==null)Quick("推演",()=>TogglePanel("推演"));
        var map=previewHud?IceLatest(CurrentRegion):live;
        int top=(iceMark==null?new[]{300,182,478,586}:new[]{300,478,586}).OrderBy(y=>map?.nodes.Count(n=>n.x<.14&&n.y*900>y-65&&n.y*900<y+200)??0).First();
        Put(c,list,20,top);
    }
    void HoverIce(Board map,double x,double y,Canvas layer){
        var now=Environment.TickCount64;
        int i=map.nodes.FindIndex(n=>Math.Abs(n.x*1600-x)<96&&Math.Abs(n.y*900-y)<49);
        if(i<0){if(now>hideAfter){layer.Children.Clear();lastPoint=-1;}return;}
        hideAfter=now+250;if(i==lastPoint)return;
        lastPoint=i;var n=map.nodes[i];layer.Children.Clear();
        var report=MemoryFor(map);
        var hint=report.Hints.GetValueOrDefault(i);
        var details=V(T(n.type,16,Snow,true));
        var paths=SamiEnvironment.Directions(map,i);
        if(paths!="")details.Children.Add(WrapText(paths,13,Mint,M(0,6)));
        if(learnMaps&&n.type==KeyNodes.Mystery&&hint!=null)details.Children.Add(IceEvidence(hint,"尚未揭晓",true));
        details.Children.Add(WrapText(IceData.Hint(n.type),13,Gray,M(0,7)));
        if(n.type==KeyNodes.Mystery&&report.Watch!="")details.Children.Add(WrapText(report.Watch,12,Amber,M(0,6)));
        var card=Boxed(Scroll(details),Skin.Overlay,0,13,null,Skin.Stroke);
        card.MaxHeight=525;card.Width=310;FloatAt(layer,card,new Point(x,y),1600,820);
    }
    void ShowIcePanel(bool game,int tab){
        iceTab=tab;
        if(game)RefreshHud();else Nav(0);
    }
    UIElement SamiPage(bool game){
        if(RecallPage(game) is {} remembered)return remembered;
        int f=CurrentRegion;
        var tabs=H(MarginOf(MapIdentity("萨米"),M(0,0,9)));
        for(int i=0;i<iceTabs.Length;i++){
            int k=i;tabs.Children.Add(MapTab(iceTabs[k],()=>ShowIcePanel(game,k),iceTab==k,32,8));
        }
        void AreaSet(int area){iceArea=area;ShowIcePanel(game,iceTab);}
        var areaPick=Pick(Catalog.IceAreas[f],Catalog.IceAreas.Skip(1).Select((n,i)=>i<5?$"第 {i+1} 层   {n}":n),i=>AreaSet(i+1),137);
        var fields=H(Pick(run.Difficulty<0?"难度":"N"+run.Difficulty,new[]{"未设置"}.Concat(Enumerable.Range(0,16).Select(i=>"N"+i)),i=>{
            Change(r=>r.Difficulty=i-1,!game);if(game&&!floating&&!previewHud)Nav(0);
        },93),MarginOf(areaPick,M(7)));
        var info=H();
        void RecordCurrent(){
            sceneKey=Catalog.AreaName(f);iceArea=0;Change(r=>{r.Floor=f;r.StageId="";r.Log("当前区域 · "+Catalog.Names[f]);},!game);
        }
        if(run.Floor!=f)info.Children.Add(Pill("设为本区",RecordCurrent));
        if(!example&&!game&&run.Map==null)info.Children.Add(Pill("体验示例",OpenExample));
        info.Children.Add(MapTools(game,f));
        info.Children.Add(Pill("密文板",()=>{bagTab=1;if(game)TogglePanel("藏品");else Nav(2);},true));
        int? signal=iceTab==0&&IceLatest(f)is {} chart&&SignalFor(chart)is (int detected,true)?detected:null;
        var strip=Flat(Counters(false,signal:signal),()=>{bagPending="status";OpenPage(2);},"修改本局资源");
        var res=StyleKit.Left(strip,T(SamiRoute.SignalStatus(run,signal),12,Mint,true,M(12)));
        var header=V(Pair(tabs,fields),Gap(9),Pair(res,info),Gap(11));
        var body=iceTab switch{1=>IceStages(f),2=>IceEvents(game),3=>IceChaos(game),4=>DraftBoard(),5=>LearningPage(game),6=>CoachPage(game),_=>IceMap(game,f)};
        return MapSurface(Area(header,body),game,game?16:12);
    }
    UIElement? PreviousIceOverview(bool game,Board latest){
        var frames=RecallMaps.Frames(run);
        int index=frames.Length-1;
        if(index<1||!ReferenceEquals(frames[index].Map,latest)||run.Floor!=latest.floor||run.Done)return null;
        int prior=RecallMaps.PriorSweep(run,frames,index);
        if(RecallMaps.EarlierOverview(run,frames,index,prior) is not {} old)return null;
        var map=old.Map;
        var canvas=new IceBoard(map){RecallSpan=old.Span};
        EnableRecallDrag(canvas,game,latest);
        var raw=RecallPill("原视野",()=>{iceSingle=latest;ShowIcePanel(game,0);},false,true,28,7);
        var zoom=RecallPill("放大回看",()=>SetRecall(game,new RecallCursor(run,latest)),true,true,28,7);
        var line=Pair(T($"上次合图  {frames[prior].Map.time:HH:mm:ss}  ·  {map.nodes.Count} 格 / {map.edges.Count} 线",12,Sub),
            H(raw,zoom,Pill("查看本区关卡",()=>ShowIcePanel(game,1))));
        line.Margin=M(2,7);
        var side=MapSide(Scroll(V(T("当前位置待确认",15,Amber,true),Gap(6),
            WrapText("左侧保留本层上次合图。最新视野重叠不足，暂不接入路线。",12,Sub),Rule(10),
            T($"最新视野  {latest.time:HH:mm:ss}",14,Mint,true),Gap(6),
            WrapText(string.Join("  /  ",latest.nodes.Select(n=>n.type)),13,Ink),Gap(7),
            T($"{latest.nodes.Count} 个节点  ·  {latest.edges.Count} 条线",12,Sub),Rule(10),
            WrapText("往回拖到和上次重叠的路段，再缓慢向前拖。看清后会自动更新。",12,Sub))),12);
        side.Margin=M(12);side.Width=game?339:324;
        return Pair(Area(new Border(),MarginOf(canvas,M(14,0,14,0)),line),side);
    }
    UIElement IceMap(bool game,int f){
        var b=IceLatest(f);
        var whole=b==null?null:FloorSnapshot(b);
        if(iceSingle!=b)iceSingle=null;
        if(b is {nodes.Count:<=3,floor:>=1 and <=6}&&b!=iceSingle&&whole is {Count:1}&&PreviousIceOverview(game,b) is {} held)return held;
        if(b!=null&&whole is {Count:>1,Geometry:not null}&&b!=iceSingle&&whole.Map.Valid()&&
           whole.Map.nodes.Count<=36&&whole.Map.edges.Count<=90&&whole.Map.edges.Count>0)
            return WholeIcePage(game,b,whole);
        var view=IceVisual(b);
        if(b!=null)EnableRecallDrag(view,game,b);
        var history=run.Steps.Where(x=>x.floor==f&&x.board==null).Reverse().Take(18).ToArray();
        bool frame=b!=null&&iceFrames.TryGetValue(f,out var v)&&ReferenceEquals(v.map,b);
        string chosenType="";
        var add=Pill("记录到足迹",()=>{
            if(chosenType=="")return;
            string name=chosenType;sceneKey=MemoNode(f,name);
            Change(r=>{
                if(r.Floor!=f)r.StageId="";
                r.Floor=f;r.Log("途经 · "+name);
            },!game);
        },true);
        add.IsEnabled=false;
        var detail=MemoryInspector(b,view,f,add,name=>chosenType=name,game);
        detail.Children.Add(Rule(11));detail.Children.Add(T("本区足迹",13,Sub,true));
        if(history.Length==0)detail.Children.Add(T("尚未记录经过的节点",12,Muted,false,M(0,8)));
        foreach(var e in history){
            var msg=T(e.text,12,Ink);msg.ToolTip=e.text;
            detail.Children.Add(MarginOf(StyleKit.Left(T(e.time.ToString("HH:mm"),11,Sub,false,M(0,0,9)),msg),M(0,8)));
        }
        var side=MapSide(Scroll(detail),12);side.Margin=M(12);side.Width=game?339:324;
        var overview=whole;
        var indicator=overview is {Count:>1} ? $"本层合图 · {overview.Map.nodes.Count} 格" : "横拖扫图 · 到头稍停";
        var open=RecallPill(indicator,()=>{if(b!=null&&iceSingle==b){iceSingle=null;ShowIcePanel(game,0);}else if(b!=null)SetRecall(game,new RecallCursor(run,b));},overview is {Count:>1},true,28,7);
        var bottom=Pair(T(b==null?"当前浏览  ·  "+Catalog.Names[f]:$"{b.time:HH:mm:ss}   ·   {b.nodes.Count} 个节点   ·   "+SamiLinks.Report(b)+(b.gold is int gold?"   ·   源石锭 "+gold:""),12,Sub),b==null?Pill("查看本区关卡",()=>ShowIcePanel(game,1)):H(open,Pill("查看本区关卡",()=>ShowIcePanel(game,1))));
        bottom.Margin=M(2,7);
        var grid=new Grid();grid.Children.Add(view);
        if(b==null){
            var section=H(Boxed(Latin("IS  /  04",12,Bg),Mint,0,4),MarginOf(Latin(f<=5?"ZONE   0"+f:"SPECIAL ZONE",14,Snow),M(10)));
            var intro=V(section,Gap(12),T(Catalog.Names[f],37,Snow,true),Gap(3),T("探索者的银凇止境",15,"#E0F0F3",true));
            var buttons=H(Pill("本区关卡",()=>ShowIcePanel(game,1),true,true,31),Pill("查询事件",()=>ShowIcePanel(game,2),false,true,31));
            intro.Children.Add(Gap(20));intro.Children.Add(buttons);
            var shade=new Border{Background=new LinearGradientBrush(C("#E313212A").Color,Colors.Transparent,0),Child=intro,Padding=M(36,0)};
            intro.VerticalAlignment=VerticalAlignment.Center;grid.Children.Add(shade);
        }else if(!frame&&b.edges.Count==0){
            var info=Boxed(T("未确认连线",11,Snow), "#BC1D2C39",7,6,M(9,8));
            info.VerticalAlignment=VerticalAlignment.Top;info.HorizontalAlignment=HorizontalAlignment.Left;info.IsHitTestVisible=false;grid.Children.Add(info);
        }
        return Pair(Area(new Border(),grid,bottom),side);
    }
    UIElement IceStages(int f){
        var grid=new UniformGrid{Columns=2};
        var stages=Catalog.Stages.Where(s=>SamiMemory.InRegion(s,f)).OrderBy(s=>s.kind=="首领"?0:1).ToArray();
        if(stages.Length==0)return V(T("该区域暂无可靠的分层表。",14,Sub),Gap(),Pill("检索所有关卡",()=>OpenPage(1)));
        foreach(var st in stages){
            var faces=H();
            foreach(var e in st.enemies.Take(7))faces.Children.Add(MarginOf(Picture(e.id,e.name+" × "+e.Count,32),M(0,0,5)));
            var head=Pair(T(st.name,15,Ink,true),T(st.kind,12,st.kind=="紧急"?Amber:Mint,true));
            var card=Flat(V(head,Gap(7),faces,Gap(4),T(st.Quantity,12,Sub)),()=>{
                selectedStage=st;query=st.name;kind="";OpenPage(1);
            },"查看 "+st.Label,Bg,12);
            card.HorizontalContentAlignment=HorizontalAlignment.Stretch;card.Margin=M(0,0,8,8);
            grid.Children.Add(card);
        }
        return Scroll(grid);
    }
    UIElement IceEvents(bool game){
        var events=IceData.Info.events;
        var chosen=events.FirstOrDefault(x=>x.name==iceEvent)??events.First();
        var selector=V();
        foreach(var e in events){
            var row=B(e.name,()=>{iceEvent=e.name;ShowIcePanel(game,2);},e==chosen?Ink:Bg,e==chosen?Bg:Ink,32);
            row.HorizontalContentAlignment=HorizontalAlignment.Left;row.Margin=M(0,0,3,5);selector.Children.Add(row);
        }
        var list=Scroll(selector);list.Width=241;list.Margin=M(0,0,16);
        list.ScrollToVerticalOffset(Math.Max(0,Array.IndexOf(events,chosen)-2)*37d);
        var answers=V();
        var top=Pair(T(chosen.name,18,Ink,true),Pill("事件笔记",()=>{OpenPage(3);noteKey="事件 · "+chosen.name;Nav(3);}));
        var title=V(top,Gap(8));
        var budget=SamiRoute.Budget(run);
        bool trial=false;
        var controls=V();
        void ShowOptions(){
            controls.Children.Clear();
            answers.Children.Clear();
            if(SamiEvents.UsesSignal(chosen)){
                string[] points=Enumerable.Range(0,1+Math.Max(9,budget??0)).Select(k=>"抗干扰 "+k).Prepend("点数待核").ToArray();
                var amount=Pick(points[(budget??-1)+1],points,k=>{
                    trial=true;budget=k==0?null:k-1;ShowOptions();
                },100);
                string hint=trial?"仅此页试算":budget==null?"按到格后的读数试算":"按已记读数，可试改";
                controls.Children.Add(H(amount,T(hint+" · 门槛不计作消耗",12,Sub,false,M(8,4))));
                controls.Children.Add(Gap(7));
            }
            foreach(var c in chosen.choices){
                var tip=SamiEvents.Explain(run,chosen,c,budget);
                bool compact=c.minimum>0&&tip.Detail.Length<=31;
                var name=WrapText(c.name,14,Ink);name.FontWeight=FontWeights.SemiBold;
                var body=V();
                if(compact)body.Children.Add(Pair(name,T(tip.Detail,12,tip.Short?Red:Mint,true,M(8,0,0,0))));
                else body.Children.Add(name);
                body.Children.Add(WrapText(c.desc,13,Sub,M(0,3,0,0)));
                if(!compact&&tip.Detail!="")body.Children.Add(WrapText(tip.Detail,12,tip.Short?Red:Mint,M(0,4,0,0)));
                answers.Children.Add(Boxed(body,Bg,7,9,M(0,0,0,5)));
            }
        }
        title.Children.Add(controls);
        ShowOptions();
        return StyleKit.Left(list,Area(title,Scroll(answers),WrapText("分支可能分批出现。点数足够时仍需核对画面中的其他条件和实际奖励。",12,Sub,M(0,8))));
    }
    UIElement IceChaos(bool game){
        var all=IceData.Info.chaos;
        var current=run.ActiveChaos;
        var list=new UniformGrid{Columns=2};
        var warning=T("选择已触发的范式，再次点选取消。每组保留一个阶段。",12,Sub);
        foreach(var group in all.GroupBy(c=>c.group)){
            var lines=V();
            foreach(var c in group.OrderBy(t=>t.level)){
                bool on=current.Contains(c.id);
                var title=Pair(T(c.name,14,on?Mint:Ink,true),T(on?"生效中":c.level==0?"初始":"加深",12,on?Mint:Sub));
                var btn=Flat(V(title,WrapText(c.desc,12,Sub,M(0,4))),()=>{
                    if(!on&&current.Count>=4&&!group.Any(x=>current.Contains(x.id))){warning.Text="已有四组生效。请先取消一项。";warning.Foreground=C(Red);return;}
                    Change(r=>{r.ActiveChaos.RemoveAll(id=>group.Any(x=>x.id==id));if(!on)r.ActiveChaos.Add(c.id);r.Log((on?"解除范式 · ":"记录范式 · ")+c.name);},!game);
                },c.name,on?Slate:Bg,11);
                btn.Margin=M(0,0,2,2);btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;lines.Children.Add(btn);
            }
            list.Children.Add(MarginOf(lines,M(0,0,9,8)));
        }
        var note=V(T("挑战自然",15,Ink,true),Gap(8));
        if(run.Difficulty<0)note.Children.Add(WrapText("在右上角选择 N0–N15，填写坍缩值后可查看距下一级的差值。",13));
        else foreach(var i in Enumerable.Range(run.Difficulty==0?0:1,run.Difficulty==0?1:run.Difficulty))
            note.Children.Add(WrapText("N"+i+"   "+IceData.Info.rules[i],12,Sub,M(0,4)));
        note.Children.Add(Rule());note.Children.Add(T("抗干扰指数",15,Ink,true));note.Children.Add(Gap(6));
        note.Children.Add(WrapText("每段纵移花 1 点，进入深埋迷境再花 1 点。横向和斜向前进不花点。",12,Ink));
        foreach(var r in IceData.Info.vision)note.Children.Add(WrapText(r.value+"   "+r.status+"  ·  "+SamiRoute.View(r.value)+(r.value==6?"，下一步全面勘察":""),12,Sub,M(0,4)));
        note.Children.Add(WrapText("部分节点始终能看清。琥珀伤痕可超过 6，每多 1 点，生命和攻击各加 8%。",12,Sub,M(0,4)));
        var side=Scroll(note);side.Width=230;side.Margin=M(8,0,0,0);
        return Pair(Area(MarginOf(Pair(warning,T("已记 "+current.Count+" / 4",13,Mint,true)),M(0,0,10,10)),Scroll(list)),side);
    }
    int draftSection,draftPlan;
    UIElement DraftBoard(){
        var tabs=new WrapPanel();
        var budget=new Border{Margin=M(0,5,0,7)};
        var date=T("国服建议  ·  2026.12.13  ·  非胜率",12,Sub);
        var rows=V();
        var list=Scroll(rows);
        var note=WrapText("",12,Sub,M(0,6));
        void Draw(){
            tabs.Children.Clear();
            for(int i=0;i<DraftGuide.Sections.Length;i++){
                int index=i;
                tabs.Children.Add(Pill(DraftGuide.Sections[i],()=>{draftSection=index;Draw();},draftSection==i,true,27,10));
            }
            var price=Pick(DraftGuide.Plans[draftPlan],DraftGuide.Plans,p=>{draftPlan=p;Draw();},113);
            price.ToolTip="按券面切换估价。职业券减免仅用于战术分队对应职业，特训分队进阶免费。";
            budget.Child=StyleKit.Left(price,WrapText(DraftGuide.Context(run,draftPlan),12,Mint,M(9)));
            rows.Children.Clear();
            if(draftSection==6)rows.Children.Add(AnnualDraft(Draw));
            else foreach(var line in DraftGuide.Rows(draftSection,run.Difficulty,draftPlan)){
                bool header=rows.Children.Count==0;
                var grid=new Grid();
                double[] widths=line.Length==4?new[]{.78,1.56,3.04,3.62}:new[]{1.56,2.64,5.8};
                for(int k=0;k<line.Length;k++){
                    grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(widths[k],GridUnitType.Star)});
                    var label=WrapText(line[k],13,header?Snow:k==1?Mint:Ink,M(9,5,9,5));
                    if(header||k<=1)label.FontWeight=FontWeights.SemiBold;
                    if(k==0&&!header&&draftSection==7){
                        int time=DraftGuide.SourceTimes[rows.Children.Count-1];
                        var clip=Pill(line[0]+"  ↗",()=>Link(DraftGuide.At(time)),false,false,25,7);
                        clip.Margin=M(3,2);grid.Children.Add(clip);continue;
                    }
                    if(k==0&&!header&&draftSection==0&&AnnualStudy.Ready){
                        int index=Array.FindIndex(IceData.Picks,x=>x.ticket==line[0]);
                        if(index>=0){
                            string ticket=line[0];
                            var btn=Pill(ticket+"  ›",()=>{draftJob=index;draftSection=6;Draw();},false,false,25,7);
                            btn.ToolTip="查"+ticket+"券的招募与进阶原片";
                            btn.Margin=M(3,2);grid.Children.Add(btn);continue;
                        }
                    }
                    Grid.SetColumn(label,k);grid.Children.Add(label);
                }
                rows.Children.Add(Boxed(grid,header?Slate:rows.Children.Count%2==1?Bg:StyleKit.Panel,0));
            }
            list.ScrollToTop();
            note.Text=draftSection switch{
                0=>"按 N12–15 常规稳通排序。点职业看录像。莫菲丝暂列对策，精一缺群体法伤时可提前。模组需精二并装备后生效。",
                2=>"职业券减免仅适用于分队对应职业。临招首招免费，费用及直升以券面为准。",
                4=>run.Difficulty>=12?"N12 起第五层及以后可能遇到异格首领，优先补足两种关卡都能用的能力。":"按计划结局补缺。先确认当前关卡，再选择技能。",
                6=>"按投稿去重，选人次数受分队和挑战限制影响，不代表胜率。点动作可换原片，空档位表示未列入六星表。",
                7=>"按 escncs 12 月 10 日连打杂谈整理。点时码看对应段落。实战请在「本局打法」核对队伍、精英阶段和剩余希望。",
                5=>"同主题通关仅证明打法可行。旧局无法验证 12 月新模组收益，实际效果取决于模组等级。",
                _=>run.Difficulty>=9?"N9 起少一个部署位，优先比较能兼顾两项任务的干员。":"先解决下一战的缺口。临招、直升和个人练度会改变选择。"
            };
        }
        Draw();
        return Area(V(Pair(tabs,date),Pair(budget,H(Pill("抓位学习",()=>OpenCoach(previewHud||floating,6),false,true,28,8),
            Pill("按本局补缺  ›",()=>OpenCoach(previewHud||floating,2),false,true,28,8)))),list,note);
    }
}
