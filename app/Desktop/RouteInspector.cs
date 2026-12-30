using static Tide.V2;
namespace Tide;
public sealed partial class Shell {
    // This selection belongs to the displayed board only. It never changes
    // the current marker, the resource log or the eligibility of a sample.
    int routeOption;
    long routeRun;
    readonly SignalMeter signalMeter=new();
    // A map preview may be reduced to 1440 pixels. Keep the native reading
    // for this exact preview, never for the next capture or an archive.
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<BitmapSource,object> seenSamiFrames=new();
    WeakReference<BitmapSource>? samiNativeFrame;
    int? samiNativeDigit;
    bool samiNativeConflict;
    bool AcceptSamiFrame(BitmapSource image,Reading read,Dictionary<string,string>? counters){
        if(read.Map==null||read.Frame is not {} frame){samiNativeConflict=false;return true;}
        // One immutable WGC image is one observation. Weak keys retain no pixels.
        if(seenSamiFrames.TryGetValue(image,out _)||seenSamiFrames.TryGetValue(frame,out _))return false;
        seenSamiFrames.Add(image,new object());
        if(!ReferenceEquals(image,frame))seenSamiFrames.Add(frame,new object());
        samiNativeFrame=new(frame);
        samiNativeDigit=int.TryParse(counters?.GetValueOrDefault("抗干扰指数"),out int n)?n:null;
        samiNativeConflict=false;
        return true;
    }
    (int? Value,bool Agree) SignalFor(Board board){
        if(!iceFrames.TryGetValue(board.floor,out var cache))return (null,false);
        bool saved=ReferenceEquals(cache.map,board);
        if(cache.map.source!="窗口 · 可见节点")
            return saved?(signalMeter.Get(cache.frame).Value,false):(null,false);
        if(!lastFrameIsGame||run.Done||run.UnclearLayer||target!=null&&live==null||
            !ReferenceEquals(run.Map,cache.map)||
            run.Floor!=board.floor||!ReferenceEquals(reading?.Frame,cache.frame)||
            reading?.Map is not {} current||current.source!=cache.map.source||
            (!ReferenceEquals(current,cache.map)&&(!ReferenceEquals(current,live)||!SamiMemory.SameView(cache.map,current)))||
            (!saved&&!ReferenceEquals(current,board)))return (null,false);
        var v=signalMeter.Get(cache.frame);
        if(samiNativeFrame?.TryGetTarget(out var exact)==true&&ReferenceEquals(exact,cache.frame)){
            if(samiNativeConflict)return (null,false);
            if(v.Value==null&&samiNativeDigit.HasValue)return (samiNativeDigit,false);
        }
        return v;
    }
    Action<int> RouteInspector(Board b,MemoryReport report,IceBoard view,StackPanel host,Board? sensor=null){
        if(routeRun!=run.Id){routeRun=run.Id;routeOption=0;}
        int auto=b.nodes.Count(n=>n.current)==1?b.nodes.FindIndex(n=>n.current):-1;
        int start=auto,point=-1;
        var (number,agreed)=SignalFor(sensor??b);
        int? budget=SignalMeter.Budget(run,sensor??b,number,agreed);
        bool trial=false;
        bool reach=false;
        bool convert=false,borrow=false;
        int tabletKey=3,tabletPlan=0,tabletPin=-1;
        int pickedKind=-1;
        var changes=new RouteChanges(b);
        bool editing=false,chooseCredit=false;
        int one=-1,two=-1;
        bool full=false;
        bool open=auto>=0,other=false,canCompare=SamiRoute.CanCompare(b);
        string Position(int i){
            var n=b.nodes[i];
            var col=b.nodes.Where(s=>s.col==n.col).OrderBy(s=>s.y).ToList();
            int rank=col.IndexOf(n);
            var x=b.nodes.Select(s=>s.col).Distinct().OrderBy(x=>x).ToList().IndexOf(n.col);
            return $"图中第 {x+1} 列 · 从上第 {rank+1} 格";
        }
        void Render(){
            host.Children.Clear();
            view.TrialLines=open&&(changes.Count>0||changes.Skipped>0)?changes:null;
            int chosen=point;
            Button Compare(){
                var compare=Pill("比较入口",()=>{start=SamiRoute.Entrances;other=full=false;open=true;Render();},false,true,26,7);
                compare.ToolTip="仅在进层前使用。请先把地图滑到最左端，确认第一列都可选。";
                return compare;
            }
            if(!open){
                view.ShowRoute();
                var launch=Pill("规划路线",()=>{open=true;Render();},true,true,28,8);
                System.Windows.Automation.AutomationProperties.SetName(launch,"规划路线");
                launch.ToolTip="比较画面内可走的连线，计算抗干扰消耗。";
                var quick=H(launch);
                if(chosen>=0)quick.Children.Add(Pill("从这里走",()=>{start=chosen;open=true;other=full=false;Render();},false,true,28,8));
                else if(canCompare)quick.Children.Add(Compare());
                host.Children.Add(quick);
                host.Children.Add(WrapText(chosen<0?"点图中所在节点，设为起点。":"已选 "+Position(chosen),12,Sub,M(0,4,0,9)));
                return;
            }
            var box=V();
            var goal=Pick(SamiRoute.Goals[routeOption],SamiRoute.Goals,i=>{routeOption=i;other=full=false;Render();},112);
            int? recorded=SamiRoute.Budget(run);
            var source=Enumerable.Range(0,1+Math.Max(9,Math.Max(budget??0,recorded??0))).Select(x=>"抗干扰 "+x).Prepend("未核").ToArray();
            var pay=Pick(source[(budget??-1)+1],source,i=>{budget=i==0?null:i-1;other=full=false;trial=true;Render();},102);
            pay.ToolTip="只对眼前这张图试算。实际数值请看游戏顶部。";
            if(convert){
                view.ShowRoute();
                box.Children.Add(H(Pill("返回连走",()=>{convert=false;Render();},false,true,26,6),pay));
                void Again(){tabletPlan=0;Render();}
                var keyRow=H();
                for(int i=0;i<4;i++){
                    int k=i;
                    keyRow.Children.Add(Pill(KeyNodes.Brief(KeyNodes.Names[k]),()=>{tabletKey=k;Again();},i==tabletKey,true,25,6));
                }
                box.Children.Add(MarginOf(keyRow,M(0,4)));
                var select=H(Pill("手中有板",()=>{borrow=false;Again();},!borrow,true,24,6),
                    Pill("缺板试配",()=>{borrow=true;Again();},borrow,true,24,6));
                if(tabletPin>=0)select.Children.Add(Pill("自动比较",()=>{tabletPin=-1;Again();},false,true,24,6));
                box.Children.Add(select);
                var list=PlanTablets(b,run,start,tabletKey,budget,changes,borrow,tabletPin);
                if(list.Choices.Length==0){
                    if(tabletPin>=0)box.Children.Add(WrapText(Position(tabletPin)+" · "+b.nodes[tabletPin].type,12,Sub,M(0,5)));
                    box.Children.Add(WrapText(list.Message,12,Amber,M(0,6)));
                }else{
                    tabletPlan%=list.Choices.Length;
                    var item=list.Choices[tabletPlan];
                    var way=item.Way;var path=way.Route;
                    var normal=SamiReach.Scan(b,run,start,budget,changes);
                    var current=normal.Best(budget);
                    string who=item.PairName+(item.Sync?" · 协语":"");
                    box.Children.Add(WrapText(who,14,item.Held?Mint:Amber,M(0,7,0,2)));
                    if(!item.Held)box.Children.Add(WrapText("还缺 "+string.Join("、",item.Missing)+"，只作假设。",12,Amber));
                    bool discount=item.Original==KeyNodes.Shop;
                    box.Children.Add(WrapText(Position(item.At)+"\n"+(discount?"诡意行商 · 只试半价":item.Original+" → "+KeyNodes.Names[tabletKey]),12,Ink));
                    box.Children.Add(WrapText(item.Effect+"。",12,Mint,M(0,2)));
                    if(item.BoardName=="到来")box.Children.Add(WrapText("到来可配任意颜色，先看能否留给后面。",11,Sub));
                    if(way.Need<=budget){
                        view.ShowRoute(path.Ids);
                        view.WhatIf=(item.At,discount?"半价":KeyNodes.Brief(KeyNodes.Names[tabletKey]));
                        var old=normal.Single(tabletKey);
                        int have=budget!.Value;
                        bool has=old!=null&&old.Need<=have;
                        box.Children.Add(WrapText($"原图最多 {current?.Count??0} 类，改后这条路 {way.Count} 类",12,"#FFDD72",M(0,3)));
                        if(has&&!discount)box.Children.Add(WrapText("原图已有通路，最少 "+old!.Need+" 点，可以留板。",12,Sub));
                        box.Children.Add(WrapText(path.Plan,12,Ink,M(0,3)));
                        box.Children.Add(WrapText(path.Bill(have),12,Mint,M(0,2)));
                        if(SamiEnvironment.Loss(run)>0&&path.Cost>0)
                            box.Children.Add(WrapText($"按 {path.Cost} 次扣点核对生命上限。",12,Amber));
                        if(item.Cause=="惊讶"){
                            int? gold=run.GoldOverride??(run.WindowOwns("源石锭")?run.AutoNumber("源石锭"):b.gold);
                            box.Children.Add(WrapText((gold.HasValue?$"现有 {gold} 锭":"锭数待核")+"，进店再看余额和售价。",12,Sub));
                        }
                    }else box.Children.Add(WrapText($"最少需 {way.Need} 点，还差 {way.Need-budget} 点。到格回补不能预支。",12,Amber,M(0,5)));
                    if(list.Choices.Length>1){
                        int totalPairs=list.Choices.Length;
                        var swap=Pill(tabletPin>=0?"换组合":"换落点",()=>{tabletPlan=(tabletPlan+1)%totalPairs;Render();},false,true,24,6);
                        box.Children.Add(MarginOf(H(swap,T($"{tabletPlan+1} / {totalPairs}",12,Sub,true,M(6,4))),M(0,4)));
                    }
                }
                box.Children.Add(WrapText("点前方节点指定落点，点现有行商可试半价。只试单格，先核对游戏能否选中。广阔和多格密文可能连带改掉想留的失与得或商店。",11,Sub,M(0,5)));
                host.Children.Add(RouteInset(box));return;
            }
            if(reach){
                var info=SamiReach.Scan(b,run,start,budget,changes);
                box.Children.Add(H(Pill("回到规划",()=>{reach=false;Render();},false,true,28,7),pay));
                var best=info.Best(budget);
                string scope=start==SamiRoute.Entrances?"从可选入口算":start<0?"还没选起点":Position(start);
                box.Children.Add(WrapText(scope+(trial?" · 试算":""),12,Sub,M(0,5)));
                view.ShowRoute();
                if(info.Error!="")box.Children.Add(WrapText(info.Error,12,Amber));
                else{
                    int n=best?.Count??0;
                    string mode=budget==null?"仅免费路":"当前点数";
                    var tablet=Pill("密文改路",()=>{
                        convert=true;borrow=false;tabletPlan=0;tabletPin=-1;
                        tabletKey=pickedKind>=0?pickedKind:routeOption is >=2 and <=5?
                            Array.IndexOf(KeyNodes.Names,SamiRoute.Goals[routeOption]):3;
                        Render();
                    },false,true,26,6);
                    tablet.ToolTip="只做试算，选实际起点后用单格密文改出四类节点。";
                    box.Children.Add(Pair(Pill(mode+"最多串 "+n+" 类",()=>{pickedKind=-1;Render();},pickedKind<0,false,26,6),tablet));
                    for(int i=0;i<KeyNodes.Names.Length;i++){
                        int k=i;
                        string name=KeyNodes.Names[k];
                        var target=info.Single(k);
                        string price=target==null?(name==KeyNodes.Shop&&run.MerchantGone?"已离开":"未见通路"):
                            target.Need==0?"0 点可达":budget is int available&&target.Need>available?
                            $"差 {target.Need-available} 点":$"至少 {target.Need} 点";
                        var label=Pill(name==KeyNodes.Tree?"树篱并入洞":name,()=>{pickedKind=k;Render();},pickedKind==k,true,24,6);
                        label.IsEnabled=target!=null;
                        box.Children.Add(MarginOf(Pair(label,T(price,12,target==null?Sub:target.Need<=(budget??0)?Mint:Amber,true,M(0,4))),M(0,3,0,0)));
                    }
                    var way=pickedKind<0?best:info.Single(pickedKind);
                    if(way!=null){
                        var p=way.Route;
                        int have=budget??0;
                        if(way.Need<=have){
                            view.ShowRoute(p.Ids);
                            box.Children.Add(WrapText(way.Kinds,13,"#FFDD72",M(0,6,0,1)));
                            box.Children.Add(WrapText(p.CompareBill(budget)+(p.Risk>0?" · 紧急 "+p.Risk:""),12,Mint,M(0,1)));
                            box.Children.Add(WrapText(p.Plan,12,Ink));
                            if(p.Replenished)box.Children.Add(WrapText(p.Bill(budget),12,Mint,M(0,2)));
                            if(p.Risk>0)box.Children.Add(WrapText($"途经紧急 {p.Risk} 场，先看本局是否打得过。",12,Amber));
                            if(p.Uncertain>0)box.Children.Add(WrapText("经过未揭晓格，未算入种类。",12,Amber));
                            if(p.Cost>0&&SamiEnvironment.Loss(run)>0)
                                box.Children.Add(WrapText("范式会扣生命上限，按本段 "+p.Cost+" 次扣点核对。",12,Amber));
                        }else box.Children.Add(WrapText("至少要 "+way.Need+" 点。"+(budget==null?"先核对抗干扰。":"当前不够，暂不画线。"),12,Amber,M(0,5)));
                    }
                    if(pickedKind<0&&budget is int cash&&info.Next(cash) is {} next)
                        box.Children.Add(WrapText($"多 {next.Need-cash} 点可串 {next.Count} 类，可能要换一条路。",12,Amber,M(0,4)));
                    if(changes.Marked>0)box.Children.Add(WrapText("含手选回补。战斗格按胜利并领取试算。",12,Amber,M(0,4)));
                    box.Children.Add(WrapText("点一类看最省点的走法。每行单独算，只看金线能一起走哪些。仅算前方可见节点，走到最后一类就停，不比较战力和后段收益。",11,Sub,M(0,6)));
                }
                host.Children.Add(RouteInset(box));return;
            }
            var edit=Pill(editing?"完成核线":changes.Count>0?$"核线 {changes.Count}":"核对连线",()=>{
                editing=!editing;chooseCredit=false;one=two=-1;Render();
            },editing,true,24,6);
            System.Windows.Automation.AutomationProperties.SetName(edit,editing?"完成核线":"核对连线");
            edit.ToolTip="实图与识别有出入时，点图中两格，仅修改本次试算。";
            var count=Pill("四类连走",()=>{reach=true;pickedKind=-1;editing=chooseCredit=false;one=two=-1;Render();},true,true,24,6);
            count.ToolTip="只数地图上的明牌。查看每类最少要留几步纵移，以及这条路最多能串几类。";
            box.Children.Add(Pair(count,H(edit,Pill("收起",()=>{open=editing=chooseCredit=false;one=two=-1;Render();},false,true,24,6))));
            if(editing){
                string Line(int index)=>Position(index)+" · "+b.nodes[index].type;
                box.Children.Add(WrapText(one<0?"依次点线的两端。可排除误连，或补上亲眼确认的相邻竖线。":"① "+Line(one),12,Mint,M(0,5)));
                if(two>=0)box.Children.Add(WrapText("② "+Line(two),12,Mint));
                else if(one>=0)box.Children.Add(WrapText("再点另一端，点同一格取消。",12,Ink));
                var edits=H();
                if(one>=0&&two>=0){
                    string action=changes.Action(one,two);
                    if(action=="")box.Children.Add(WrapText("只可排除现有线，或补同列相邻竖线。重选两端。",12,Amber));
                    else edits.Children.Add(Pill(action,()=>{
                        changes.Toggle(one,two);one=two=-1;other=full=false;Render();
                    },true,true,25,7));
                }
                if(changes.Count>0)edits.Children.Add(Pill("恢复识别",()=>{
                    changes.Reset();one=two=-1;other=full=false;Render();
                },false,true,25,7));
                box.Children.Add(edits);
            }
            if(editing||changes.Count>0)box.Children.Add(WrapText(
                (changes.Count>0?$"本图已改 {changes.Count} 处，紫边是补线。":"")+"只用于试算，重读后清除。原图和学习记录不变。",11,Amber,M(0,4)));
            box.Children.Add(MarginOf(H(goal,pay),M(0,5,0,6)));
            if(number.HasValue||b.source is "窗口 · 可见节点" or "导入 · 可见节点"){
                string label=agreed?$"两帧一致 {number}":number!=null?$"单帧读到 {number}，请核对":"画面读数待核";
                if(recorded.HasValue&&recorded!=number)label+=" · 手记 "+recorded;
                if(trial)label+=" · 试算";
                box.Children.Add(WrapText(label,12,agreed&&!trial?Mint:Amber,M(0,0,0,3)));
                if(number.HasValue&&number!=budget)box.Children.Add(Pill("按画面 "+number+" 点试算",()=>{
                    budget=number;trial=true;other=full=false;Render();
                },false,true,25,7));
            }
            var route=SamiRoute.Solve(b,run,report,start,routeOption,budget,learnMaps,changes,
                LunchCoach.ForMap(run,b));
            // The full-route comparison stops short branches from winning on
            // a crop. A known, affordable destination still deserves its own
            // route to the node, ahead of any speculative search hint.
            var selected=other?route.Alternate??route.Main:route.Main;
            int visibleGoal=route.Goal.Want.Length==1?Array.IndexOf(KeyNodes.Names,route.Goal.Want[0]):-1;
            var shortcut=editing?null:route.ToVisible;
            bool explicitPin=shortcut!=null&&routeOption is >=2 and <=5;
            bool direct=explicitPin&&!full,treeCostShown=false;
            if(direct)selected=shortcut!.Route;
            if(shortcut!=null){
                string name=KeyNodes.Names[visibleGoal]==KeyNodes.Tree?"树篱入洞":KeyNodes.Names[visibleGoal];
                var dest=shortcut.Route.Steps[^1];
                var show=Pill("看"+name+"走法",()=>{
                    reach=true;pickedKind=visibleGoal;editing=chooseCredit=false;one=two=-1;Render();
                },true,true,26,6);
                show.ToolTip=Position(dest.To)+"\n"+shortcut.Route.Plan+"\n"+shortcut.Route.Bill(budget);
                box.Children.Add(Pair(show,T("至少 "+shortcut.Need+" 点",12,Mint,true,M(0,4))));
                box.Children.Add(WrapText(direct?"金线只算到目标，后续连线另核。":"目标另有走法，后续连线需核对。",12,Sub,M(0,3,0,4)));
            }
            else if(learnMaps&&!editing&&!other&&!run.Done&&run.Difficulty==15&&routeOption is >=2 and <=5&&
               !(routeOption==3&&run.MerchantGone)&&
               route.Main?.Steps.Any(s=>!s.Guessed&&(b.nodes[s.To].type==SamiRoute.Goals[routeOption]||
                   report.Hints.TryGetValue(s.To,out var h)&&KeyNodes.Best(h)==SamiRoute.Goals[routeOption]))==false){
                string study=TrainedCoach.Scout(b,report,start,chosen,routeOption,budget,changes,Position);
                if(study!=""){
                    treeCostShown=routeOption==4;
                    box.Children.Add(WrapText(study,12,Amber,M(0,4,0,6)));
                }
            }
            bool compare=start==SamiRoute.Entrances;
            if(compare)box.Children.Add(WrapText("进层前试算 · 确认最左列都是可选入口",12,Amber));
            else if(canCompare)box.Children.Add(Compare());
            if(start>=0)box.Children.Add(WrapText((start==auto?"当前位置":"手选起点")+"  "+Position(start),12,Sub));
            if(!editing&&chosen>=0&&chosen!=start){
                var pick=Pill("从这里走",()=>{
                    start=chosen;changes.Mark(chosen,SamiCredit.None);other=full=false;Render();
                },true,true,25,8);
                pick.ToolTip=Position(chosen)+" · "+b.nodes[chosen].type;
                var controls=new WrapPanel();
                if(!changes.Passed(chosen))controls.Children.Add(pick);
                if(changes.MayMark(chosen)){
                    var mark=Pill("密文回补",()=>{chooseCredit=!chooseCredit;Render();},chooseCredit,true,25,8);
                    mark.ToolTip=Position(chosen)+" · 只标本局已宣告且覆盖此格的效果。普通掠夺不加点。";
                    controls.Children.Add(MarginOf(mark,M(5,0,0,0)));
                }
                if(!b.nodes[chosen].manual&&!b.nodes[chosen].current){
                    bool passed=changes.Passed(chosen);
                    var used=Pill(passed?"恢复此格":"已走过",()=>{
                        changes.Skip(chosen,!passed);other=chooseCredit=full=false;Render();
                    },passed,true,25,6);
                    used.ToolTip="从本次规划排除走过的格子及其连线。不会改变识别和训练。";
                    controls.Children.Add(MarginOf(used,M(4,0,0,0)));
                }
                box.Children.Add(MarginOf(controls,M(0,5,0,1)));
                if(chooseCredit&&changes.MayMark(chosen)){
                    var credits=new WrapPanel();
                    bool stacking=changes.Credit(chosen)!=SamiCredit.None;
                    bool battle=changes.OnVictory(chosen);
                    void AddCredit(SamiCredit kind,string label){
                        credits.Children.Add(MarginOf(Pill(label,()=>{
                            changes.Mark(chosen,kind,stacking);chooseCredit=other=full=false;Render();
                        },false,true,25,6),M(0,0,3,3)));
                    }
                    box.Children.Add(WrapText(Position(chosen)+(stacking?" · 按宣告顺序继续叠加":" · 只选已宣告的效果"),12,Amber,M(0,5)));
                    if(battle)box.Children.Add(WrapText("试算假设战后领取密文遗赠，进场前不能用。",12,Amber));
                    AddCredit(SamiCredit.Migration,"普通迁徙 +1");
                    AddCredit(SamiCredit.Plunder,"掠夺协语 +1");
                    if(b.nodes[chosen].type==KeyNodes.Tree)AddCredit(SamiCredit.Full,"迁徙协语 回满");
                    if(stacking)credits.Children.Add(MarginOf(Pill("撤最后一项",()=>{
                        changes.RemoveLast(chosen);chooseCredit=other=full=false;Render();
                    },false,true,25,6),M(0,0,3,3)));
                    AddCredit(SamiCredit.None,stacking?"清除此格":"不回补");
                    box.Children.Add(credits);
                    box.Children.Add(WrapText("普通掠夺不加点。选完请核对本格与周围连线。",11,Sub));
                }
            }
            if(changes.Skipped>0){
                box.Children.Add(Pair(CoachLabel("排除已走 "+changes.Skipped+" 格",Mint,12),
                    Pill("全部恢复",()=>{changes.Restore();other=full=false;Render();},false,true,23,6)));
                box.Children.Add(WrapText("只对本图有效。试算不返回带斜杠的格子。",11,Sub));
            }
            if(changes.Marked>0){
                box.Children.Add(Pair(CoachLabel("本图回补试算",Mint,12),
                    Pill("清除回补",()=>{changes.ClearMarks();other=full=false;Render();},false,true,23,6)));
                foreach(int k in changes.Positions)box.Children.Add(WrapText(Position(k)+" · "+
                    (changes.OnVictory(k)?"战后领取 · ":"")+changes.Summary(k),12,Ink));
                box.Children.Add(WrapText(budget==null?"先核对抗干扰，再计算回补。":"只计手选格，读新图后清除。到格再核对余额。",12,Amber));
            }
            view.ShowRoute(selected?.Ids??Array.Empty<int>());
            if(selected!=null){
                var n=selected.Steps[0];
                var dest=b.nodes[n.To];var origin=compare?dest:b.nodes[start];
                string direction=compare?"入口 "+Position(n.To).Split('·').Last().Trim():n.Vertical?(dest.y<origin.y?"↑ 上行":"↓ 下行"):
                    dest.y<origin.y-.04?"↗ 右上":dest.y>origin.y+.04?"↘ 右下":"→ 向右";
                string tag=direct?"去目标":shortcut!=null&&!other?"全段参考":route.Tied?(other?"同分 B":"同分 A"):other?"备选":"建议";
                box.Children.Add(SurveyDirection(direction,tag+"  ·  "+n.Name,selected,budget));
                var ids=selected.Ids;
                for(int j=1;j<ids.Length;j++)if(changes.CheckDiagonal(ids[j-1],ids[j])){
                    box.Children.Add(WrapText("长斜线接近其他岔路。请核对从"+Position(ids[j-1])+"到"+Position(ids[j])+"是否直通。若有误，用「核对连线」排除。",12,Amber,M(0,2,0,5)));
                    break;
                }
                box.Children.Add(AtlasText(selected.Plan,13,Ink));
                if(explicitPin){
                    var switchPath=Pill(direct?"比较全段":"沿路去目标",()=>{full=!full;other=false;Render();},false,true,25,8);
                    switchPath.ToolTip=direct?"比较能走到最远已知列的方案，可能绕过你选的格子。":"只看能到已选明牌节点的走法。";
                    box.Children.Add(MarginOf(switchPath,M(0,5,0,1)));
                }
                if(!direct&&route.Alternate is {} backup&&route.Main is {} primary){
                    var alternative=other?primary:backup;
                    string button=route.Tied?"切换同分路线":other?"回到建议":"查看备选";
                    var preview=Pill(button,()=>{other=!other;Render();},false,true,25,8);
                    System.Windows.Automation.AutomationProperties.SetName(preview,"萨米 · 切换备选");
                    preview.ToolTip=alternative.Plan+"\n"+alternative.Bill(budget);
                    box.Children.Add(MarginOf(Left(preview,WrapText(alternative.CompareBill(budget),12,Sub,M(8,3,0,0))),M(0,6,0,2)));
                }
            }
            string goalNote=treeCostShown?route.Goal.Note.Replace(SamiRoute.TreeEntryNote,""):route.Goal.Note;
            if(goalNote!="")box.Children.Add(WrapText(goalNote,12,Ink,M(0,4)));
            string explain=direct?route.ToVisibleNote:other&&route.Alternate!=null?route.AlternateNote:route.Note;
            if(shortcut!=null)explain=explain.Replace(SamiRoute.NoTarget,"");
            if(explain!=""){
                box.Children.Add(MapRule(7));
                box.Children.Add(WrapText(explain,13,Skin.Dim,M(0,0,4,2)));
            }
            box.Children.Add(WrapText("先核对金线与实图。重复点「密文回补」可按宣告顺序叠加，揭晓或改图后再算。",11,Sub,M(0,4)));
            host.Children.Add(RouteInset(box));
        }
        Border RouteInset(UIElement content){
            var strip=CoachStrip(content,true,8);
            strip.Background=ExpeditionSkin.Gradient("#162E3E","#0F202C",76);
            strip.BorderThickness=M(1,0,0,0);
            strip.BorderBrush=C("#699ED3E5");
            return strip;
        }
        Render();
        return i=>{
            if(convert){
                if(start<0){start=i;other=full=false;changes.Mark(i,SamiCredit.None);tabletPin=-1;}
                else tabletPin=tabletPin==i?-1:i;
                tabletPlan=0;Render();return;
            }
            if(reach){reach=false;point=i;chooseCredit=false;Render();return;}
            if(editing){
                if(one<0||two>=0){one=i;two=-1;}
                else if(i==one)one=-1;
                else two=i;
            }else{point=i;chooseCredit=false;}
            Render();
        };
    }
}
