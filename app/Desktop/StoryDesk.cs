using static Tide.V2;
using System.Windows.Controls.Primitives;
namespace Tide;

public sealed partial class Shell
{
    SarkazRun Story=>run.Sarkaz??=new();
    SarkazEffects StoryEnv=>new(run,run.Map?.floor??run.Floor);
    static string Grade(int d)=>d<0?"未选难度":"N"+d;
    static string[] GradeList()=>Enumerable.Range(-1,20).Select(Grade).ToArray();
    static string Number(int? n)=>n?.ToString()??"—";
    static string[] Approaches={"稳健","追结局","多战","攒构想"};
    static Button PickN(string label,int? value,int min,int max,Action<int?> action,bool optional=true,int width=97){
        var values=Enumerable.Range(min,max-min+1).Select(i=>label+" "+i).ToList();
        if(optional)values.Insert(0,label+" —");
        return Pick(label+" "+Number(value),values,i=>action(optional&&i==0?null:i+min-(optional?1:0)),width);
    }
    static UIElement StoryStrip(string title,string body,string tone=Mint){
        var bit=CoachStrip(V(T(title,14,tone,true),WrapText(body,13,Ink,M(0,3))),false);
        bit.BorderBrush=C(tone);return bit;
    }
    UIElement StoryPage(int pageId)=>pageId switch{
        0=>StoryDesk(false),1=>StagesPage(),2=>StoryBag(false),3=>Notes(),4=>StoryRecords(),_=>Settings()
    };
    UIElement StoryDesk(bool game){
        if(RecallPage(game) is {} remembered)return remembered;
        string[] menu={"路线","环境与结局","本局队伍","抓位","打法与录像","学习记录"};
        var nav=H(MarginOf(MapIdentity("萨卡兹"),M(0,0,9)));
        for(int i=0;i<menu.Length;i++){
            int k=i;string name=menu[i];
            if(i==2&&coachInbox.Count>0)name+=" · "+coachInbox.Count;
            nav.Children.Add(MapTab(name,()=>StoryGo(game,k),storyTab==i));
        }
        nav.Children.Add(MapTools(game,run.Floor));
        var head=Pair(FitMapTabs(nav),H(
            MarginOf(Pick(Grade(run.Difficulty),GradeList(),j=>StorySave(game,r=>r.Difficulty=j-1),99),M(0,0,6)),
            Pick(Story.Plan,Approaches,j=>StorySave(game,r=>r.Sarkaz!.Plan=Approaches[j]),94)));
        UIElement body=storyTab switch{
            1=>StoryWorld(game),2=>StoryParty(game),3=>StoryDraft(game),4=>StoryFight(game),5=>StoryLearning(game),_=>StoryMap(game)
        };
        var top=V(head,MapRule(8));
        if(storyTab==0)top.Children.Add(MarginOf(Counters(false),M(0,0,0,7)));
        return MapSurface(Area(top,body),game,game?16:12);
    }
    UIElement StoryParty(bool game){
        var title=Pair(FieldTitle("本局已招","ROSTER"),H(
            Pill("识别名单",()=>{coachView=1;_=ReadCoach(game);},false,true),
            Pill("抓位",()=>StoryGo(game,3),true,true)));
        var names=BossGuide.Members(run);
        var missing=names.Where(n=>Story.Away.Contains(BossGuide.Identity(n))).ToArray();
        var jobs=new[]{"标记暂离"}.Concat(names.Select(n=>(missing.Contains(n)?"归队　":"暂离　")+n)).ToArray();
        var leave=Pick("暂离 "+missing.Length+" 人",jobs,i=>{
            if(i==0)return;
            var name=BossGuide.Identity(names[i-1]);
            StorySave(game,r=>{
                var list=r.Sarkaz!.Away;
                list.RemoveAll(n=>!names.Any(y=>BossGuide.Identity(y)==n));
                if(!list.Remove(name)){list.Add(name);r.Log("暂时离队 · "+name);}
                else r.Log("归队 · "+name);
            });
        },140);leave.IsEnabled=names.Length>0&&!run.Done;
        var status=Pair(WrapText(missing.Length==0?"派去先行一步的人仍可分担负荷。暂离和归队在右侧登记。":
            "暂离，暂不安排出战　"+string.Join("、",missing),12,missing.Length==0?Sub:Amber,M(0,4,5,4)),leave);
        return Area(V(title,status,WrapText(coachNote,13,Amber),Gap(5)),CoachRoster(game,names));
    }
    void RedrawStory(bool game){
        if(game)RefreshHud();else Nav(currentPage);
    }
    void LockStory(bool game,bool hold){
        EndTrial();storyHold=hold;storyTrace.Reset();epoch++;live=null;
        if(!hold){storyLink=storySlot=-1;storyEditing=false;storyNote="等待窗口重新识图";}
        else storyNote="校对期间暂停自动更新";
        RedrawStory(game);
    }
    void CorrectMap(bool game,string note,Action<Board,SarkazMap> change,bool manual=false){
        if(run.Done||run.Map==null)return;
        EndTrial();
        var b=SarkazMemory.Copy(run.Map);
        var m=b.MindMap!;
        m.Captured|=b.auto;
        change(b,m);
        if(!b.Valid()){
            storyNote="请再核对。这次改动会造成重复节点、跨列连接或无效的读数。";RedrawStory(game);return;
        }
        b.observed=false;
        if(manual){b.auto=false;m.Onscreen=null;m.Selected=-1;m.Changed=false;}
        b.source="手动核对";b.time=DateTime.Now;
        epoch++;live=null;storyHold=true;storyTrace.Reset();storyNote=note;
        StorySave(game,r=>{
            if(r.Map?.Here?.row!=b.Here?.row||r.Map?.Here?.col!=b.Here?.col){
                r.StageId="";r.DeploymentLimit=0;r.Sarkaz!.LimitAt="";ClearOpening();
            }
            r.Take(b);r.Log(note);
        });
    }
    bool storyEconomical;
    void SelectStoryNode(bool game,int i,int x,int y){
        storyEconomical=false;
        storyColumn=x;storyRow=y;storySlot=i;storyNote="";
        if(storyLink<0||i<0||!storyEditing){RedrawStory(game);return;}
        int from=storyLink;storyLink=-1;
        if(run.Map is not Board b||i==from||from>=b.nodes.Count){RedrawStory(game);return;}
        var u=b.nodes[i];var v=b.nodes[from];bool vertical=u.col==v.col;
        if(vertical?Math.Abs(u.row-v.row)!=2:Math.Abs(u.col-v.col)!=1){
            storyNote="只可连接相邻列，或同列相隔两行的两个节点。";RedrawStory(game);return;
        }
        int edge=b.edges.FindIndex(e=>e.Contains(i)&&e.Contains(from));
        CorrectMap(game,(edge<0?"补画":"断开")+(vertical?"纵向线":"前进线"),(map,m)=>{
            if(edge>=0)map.edges.RemoveAt(edge);else map.edges.Add(new[]{from,i});
            if(vertical&&(u.current||v.current)){
                int id=u.current?from:i;
                m.Prices.Remove(id);m.CheckedPrices.Remove(id);
            }
        },true);
    }
    static void DropStoryNode(Board b,SarkazMap m,int i){
        int Shift(int k)=>k<i?k:k-1;
        List<int> LeftOver(List<int> x)=>x.Where(k=>k!=i).Select(Shift).ToList();
        if(b.nodes[i].current)m.ClearTolls();
        m.CheckedPrices=LeftOver(m.CheckedPrices);
        m.Visited=LeftOver(m.Visited);m.Prices=LeftOver(m.Prices);m.Unclear=LeftOver(m.Unclear);m.Truths=LeftOver(m.Truths);
        m.Refreshes=m.Refreshes.Where(p=>p.Key!=i).ToDictionary(p=>Shift(p.Key),p=>p.Value);
        m.ConfirmedBattles=m.ConfirmedBattles.Where(p=>p.Key!=i).ToDictionary(p=>Shift(p.Key),p=>p.Value);
        b.edges=b.edges.Where(e=>!e.Contains(i)).Select(t=>t.Select(Shift).ToArray()).ToList();b.nodes.RemoveAt(i);
        m.Selected=-1;m.Onscreen=null;
    }
    void MakeStoryGrid(bool game,int zone,int kind){
        if(run.Done||zone<1)return;
        var b=new Board{ok=true,template="sarkaz",floor=zone,source="手动地图",MindMap=new(){ManualMeter=true},
            nodes=new(){new(){row=3,col=0,x=.2,y=.5,type=SarkazData.Name(kind),current=true,manual=true},
                        new(){row=3,col=1,x=.6,y=.5,type="未知",manual=true}}};
        storyNote="第一格为当前位置。点选空位添加节点，再用「连线」依次指定两头。";
        epoch++;live=null;storyTrace.Reset();storySlot=1;storyHold=storyEditing=true;
        StorySave(game,r=>{r.StageId="";r.DeploymentLimit=0;r.Sarkaz!.LimitAt="";ClearOpening();r.Take(b);});
    }
    // Keep the two mounted start panels current without recreating an
    // open selector or disturbing an edit on the other surface.
    WeakReference<TextBlock>? deskStoryMessage,gameStoryMessage;
    TextBlock StoryMessage(bool game){
        var value=WrapText(hudMessage,13,Mint);
        if(game)gameStoryMessage=new(value);else deskStoryMessage=new(value);
        return value;
    }
    UIElement StoryStart(bool game){
        int z=runStartZone>0?runStartZone:run.Floor>0?run.Floor:1,k=runStartKind;
        var prepare=V(FieldTitle("从当前格开始","MANUAL"),Gap(14),
            WrapText("窗口不方便读取时，先指定区域与当前位置的类型，随后补节点和连线。手动画面单独保留。"),
            Gap(14),H(Pick(SarkazData.Area(z),SarkazData.Areas.Skip(1),i=>{runStartZone=i+1;RedrawStory(game);},137),
               MarginOf(Pick(SarkazData.Name(k),SarkazData.Names.Skip(1),i=>{runStartKind=i+1;RedrawStory(game);},125),M(7))),
            Gap(12),B("手动画图",()=>MakeStoryGrid(game,z,k),Slate,Mint),
            Rule(18),StoryStrip("纵向通路","通常每条 2 缕构想，N16 起 3 缕。进入思维边界后，前往诡谲断章另需 2 缕。",Amber));
        var body=V(Latin("FURNACESIDE FABLES    /    05",12,"#F6C887"),Gap(9),
            T("萨卡兹的无终奇语",26,Ink,true),Gap(8),
            WrapText("让当前格、下一列和下方的构想、负荷同时留在画面内。",14,Ink),
            Gap(18),H(Key("读取窗口",()=>_=Capture(true)),MarginOf(B(game?"打开主窗口":"导入截图",()=>{if(game)OpenPage(0);else Import();}),M(8)),
                MarginOf(B("选择结局",()=>StoryGo(game,1)),M(8))),
            Gap(12),WrapText(example?"演示档案未载入。":"先选右上角难度。游戏中按 "+hotkey+" 开关浮栏。",13,Sub),
            Gap(7),StoryMessage(game));
        if(!game&&!example)prepare.Children.Add(MarginOf(B("打开独立演示",OpenExample,Lift,Ink,32),M(0,12)));
        var panel=new Grid();
        panel.Children.Add(new StoryHorizon());
        var content=new Grid{Margin=M(20)};
        content.RowDefinitions.Add(new(){Height=GridLength.Auto});
        content.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});
        content.Children.Add(body);
        var sample=Boxed(StoryLesson(game),"#00000000",0,0,M(0,14,0,0));
        sample.VerticalAlignment=VerticalAlignment.Bottom;
        Grid.SetRow(sample,1);content.Children.Add(sample);
        panel.Children.Add(Scroll(content));
        return Split(SlideHost(panel,game),Card(Scroll(prepare),16),316);
    }
    int runStartZone,runStartKind=1;
    UIElement StoryMap(bool game){
        var b=run.Map;if(b==null||!b.Valid())return StoryStart(game);
        if(storyTrial!=null&&(!storyTrial.Matches(b)||storyEditing||run.Done))EndTrial();
        var trial=storyTrial;
        var original=b;
        if(trial!=null)b=trial.Copy();
        var m=b.MindMap!;var env=StoryEnv;
        bool selected=storySlot>=0&&storySlot<b.nodes.Count;
        int dest=selected&&!storyEditing&&!b.nodes[storySlot].current?storySlot:-1;
        var routes=SarkazRoute.Find(run,b,dest>=0?12:8,dest,storyEconomical,trial?.Unpaid==true,
            trial==null?LunchCoach.ForMap(run,b):null);
        var best=routes.Best;
        var knobs=H(MindBar(m.Meter));
        if(trial==null){
            if(!run.Done&&!storyEditing)knobs.Children.Add(MarginOf(Pill("核对读数",()=>BeginTrial(original,game),false,true,30,7),M(7)));
            knobs.Children.Add(MarginOf(Pill(storyHold?"恢复跟随":"锁定校对",()=>LockStory(game,!storyHold),storyHold,true,30,8),M(6)));
        }
        string label=trial==null?b.source:trial.Unpaid?"不花构想":"读数试算";
        var top=Pair(T(SarkazData.Area(b.floor)+"  ·  "+label,16,trial==null?Ink:Amber,true),knobs);
        var chart=new StoryChart(b,best,env,storySlot,storyLink,storyEditing,(i,x,y)=>SelectStoryNode(game,i,x,y));
        var box=chart.Scroller();
        var modes=H(Pill("路线",()=>{storyEconomical=storyEditing=false;storySlot=storyLink=-1;storyNote="";RedrawStory(game);},!storyEditing&&!selected,true),
             Pill("校对",()=>{storyEditing=true;if(storySlot<0)storySlot=Math.Max(0,b.nodes.FindIndex(n=>n.current));LockStory(game,true);},storyEditing,true));
        string guide=storyLink>=0?"点选第二格，已有连线将断开":storyEditing?"点 ＋ 增加节点，点格修改":storyNote.Length>0?storyNote:dest>=0?best==null?"未算到所选格，请看右侧提示":storyEconomical?"高亮路线优先少用构想":"高亮路线按当前偏好选择":"点任意一格看走法，竖线旁标每次费用";
        if(trial==null&&!storyEditing&&best?.PendingFrom(b)>=0)
            guide=m.NeedsBalance(b)?"走到橙框前，请核对构想和负荷":"到竖线旁再确认橙框处的价签";
        FrameworkElement bottom=trial==null?Pair(T(guide,12,storyLink>=0?Amber:Sub,false,M(0,4,4)),modes):
            WrapText(dest>=0?"试算已指定目标。点当前格取消目标，右上角取消退出。":"试算暂停跟随。点格比较走法，按取消恢复原状态。",12,Amber,M(0,4,4));
        var left=Area(V(top,Gap(6)),box,MarginOf(bottom,M(0,7)));
        UIElement side=trial!=null?TrialDesk(game,trial,b,routes,dest):storyEditing?StoryEditor(game,b,env):selected?StorySelected(game,b,storySlot,env,routes):StoryCompare(game,b,env,routes);
        string section=trial!=null?"budget":storyEditing?"edit":selected?"node":"route";
        string subject=$"{run.Id}-{b.floor}-{storySlot}-{b.Here?.col}-{b.Here?.row}";
        return Split(left,MapSide(StoryScroll(game,section,subject,side),14),game?372:311);
    }
    void VerifyJourney(StackPanel body,bool game,Board b,SarkazPath path,int reserve){
        string msg=path.Verification(b,reserve);
        if(msg=="")return;
        body.Children.Add(WrapText(msg+"。",13,Amber,M(0,2,0,4)));
        if(b.MindMap!.NeedsBalance(b)&&path.Outlay>0&&!run.Done){
            body.Children.Add(MarginOf(H(Pill("读数无误并锁定",()=>{
                if(run.Map!=b)return;
                CorrectMap(game,"已核对构想和负荷，恢复跟随后重读",(_,s)=>s.ManualMeter=true);
            },false,true,27,7),MarginOf(Pill("改读数",()=>{
                if(run.Map!=b)return;
                BeginTrial(b,game);
            },false,true,27,7),M(6))),M(0,1,0,6)));
        }
    }
    UIElement StoryCompare(bool game,Board b,SarkazEffects e,SarkazOptions routes){
        var body=V(Pair(FieldTitle("下一步","ROUTE"),T(e.Vertical is int toll?$"纵移 {toll} 缕":"未定价",13,Amber,true)),Gap(9));
        if(routes.Best is SarkazPath p){
            var f=p.First;
            VerifyJourney(body,game,b,p,e.Settings.Reserve);
            body.Children.Add(StorySlip(b,f,p.Required(e.Settings.Reserve)));
            if(p.Steps.Length>1){
                body.Children.Add(Rule(9));
                string via=string.Join(" → ",p.Steps.Skip(1).Select(t=>t.Caption(b)));
                body.Children.Add(WrapText("随后　"+via,13,Ink));
                body.Children.Add(WrapText(p.Account(e.Settings.Reserve)+"预计余 "+p.End.Label,12,Sub,M(0,3)));
                int last=p.Steps[^1].Index;
                body.Children.Add(MarginOf(Pill("到这格的分步消耗与备选",()=>{storyEconomical=false;storySlot=last;RedrawStory(game);},false,true,28,8),M(0,4)));
            }
        }else body.Children.Add(WrapText(routes.Prepare.Length>0?"当前阻滞，请先调整负荷":"暂缓推荐，先核对通路和读数",15,Amber));
        if(routes.Prepare.Length>0){
            body.Children.Add(Rule(9));
            body.Children.Add(T("调整后可选",14,Amber,true));
            foreach(var plan in routes.Prepare)
                body.Children.Add(StoryStrip(plan.Move.Caption(b),plan.Detail,Amber));
            if(routes.Prepare.Any(p=>p.Exchange!=""))body.Children.Add(WrapText("分担人变化仅试算差值，请在地图上更换并确认新读数。",12,Sub));
            if(routes.Prepare.Any(p=>p.Items.Length>0))body.Children.Add(WrapText("只计入已登记的灵感。"+SarkazThoughts.InspirationHint(e.Settings.PreserveInspiration),12,Sub,M(0,5)));
            if(!e.Settings.PreserveInspiration&&e.Settings.BandId=="rogue_4_band_24"&&routes.Prepare.Any(p=>p.Items.Length>0)){
                body.Children.Add(WrapText("魂灵护送分队每用一枚，临界点也会增加 1。",12,Mint,M(0,5)));
                body.Children.Add(StoryStamp("凉笙づ · 减负再下移","https://www.bilibili.com/video/BV1fVikBgEJm/?p=2",2582,"三枚灵感与纵移付费"));
            }
        }
        foreach(string warning in routes.Warnings)body.Children.Add(WrapText(warning,12,Amber,M(0,5)));
        var payment=routes.Best?.First.Payment;
        // Spending before moving shifts both readings. Cover the heavier
        // state so a refund cannot silently undo a recommendation.
        bool accountForGain=payment!=null&&payment.After.Weight>payment.Arrival.Weight;
        var projectedEntry=accountForGain?payment!.After:payment?.Arrival??b.MindMap!.Meter;
        if(e.Has("未叙魔王残片")&&payment!=null&&routes.Best is SarkazPath chosen&&
           SarkazTravel.Battle(chosen.First.Node)){
            var guard=projectedEntry.Status=="清晰"&&projectedEntry.Weight<=b.MindMap!.Meter.Weight?
                SarkazBearers.Protect(run,e,b.MindMap.Meter):null;
            string hint=guard==null?"核对本战分担人和上场名单。":
                guard.Text+"，当前仍清晰。换人后重读路线。";
            body.Children.Add(WrapText("未叙魔王残片使分担人攻击力 −30%。"+hint,13,Amber,M(0,6)));
            if(projectedEntry.Status=="清晰"&&routes.Prepare.Length==0)
                body.Children.Add(Pill("核对本战分担人",()=>StoryGo(game,1),false,true,29,8));
        }
        if(projectedEntry.Status is "阻滞" or "混乱"||routes.Prepare.Length>0){
            string advice=payment!=null?SarkazThoughts.Departure(run,e,payment):
                routes.Prepare.Length>0?"":SarkazThoughts.Relief(run,e,projectedEntry);
            if(advice!="")body.Children.Add(WrapText(advice,13,Mint,M(0,6)));
            else if(projectedEntry.Status=="阻滞"&&routes.Prepare.Length==0)
                body.Children.Add(WrapText("先保护结局遗愿，核对可换的分担人和背包里能腾出的负荷。",12,Sub,M(0,6)));
            body.Children.Add(StoryInspirationControl(game));
            body.Children.Add(MarginOf(Pill("核对分担人",()=>StoryGo(game,1),false,true),M(0,5)));
            body.Children.Add(MarginOf(Pill("核对可用灵感",()=>{itemType="灵感";itemQuery="";if(game){mode="藏品";RefreshHud();}else Nav(2);},false,true),M(0,5)));
        }
        if(routes.Paths.Length>1){
            body.Children.Add(Rule(9));body.Children.Add(T("其他走法",13,Sub,true,M(0,0,0,6)));
            foreach(var q in routes.Paths.Skip(1)){
                var entry=Flat(V(WrapText(q.First.Caption(b),13,Ink),WrapText(q.First.Payment.Detail,12,Sub)),
                    ()=>{storyEconomical=false;storySlot=q.First.Index;RedrawStory(game);},q.Chain(b),StyleKit.Panel,7);
                entry.HorizontalContentAlignment=HorizontalAlignment.Stretch;entry.Margin=M(0,0,2,4);body.Children.Add(entry);
            }
        }
        foreach(var goal in routes.Goals)body.Children.Add(WrapText(goal.Label+" · "+goal.Step,13,Mint,M(0,6)));
        body.Children.Add(Rule(9));
        body.Children.Add(WrapText("只沿确认的线排路。节点收益按偏好比较，后续掉落、补给和随机刷新都要拿到后再算。",12,Sub));
        body.Children.Add(MarginOf(H(Pill("调资源",()=>StoryGo(game,1)),Pill("看本局队伍",()=>StoryGo(game,2))),M(0,9)));
        return body;
    }
    UIElement StoryJourney(Board board,SarkazPath path,int reserve){
        bool multi=path.Steps.Length>1;
        var p=V();
        if(multi){
            p.Children.Add(WrapText(path.Steps.Length+" 步到达　"+path.Account(reserve),13,Mint,M(0,0,0,4)));
            p.Children.Add(WrapText("先按现有资源算，途中招人、拿思绪或购物后再读一次。",12,Sub,M(0,0,0,4)));
        }
        for(int n=0;n<path.Steps.Length;n++){
            var step=path.Steps[n];var fee=step.Payment;
            string prefix=multi?$"{n+1:00}  ":"";
            var heading=WrapText(prefix+step.Caption(board),13,Ink,M(0,4,0,2));
            string payment=fee.Detail.TrimEnd('。')+(n==0?"。"+step.Reason:"");
            p.Children.Add(heading);
            p.Children.Add(WrapText(payment,12,fee.Confusion||fee.After.Status=="阻滞"?Amber:Sub,M(0,0,0,5)));
        }
        if(path.Steps.Count(t=>t.Vertical)>=2)
            p.Children.Add(StoryStamp("凉笙づ · 跨列两次纵移","https://www.bilibili.com/video/BV1fVikBgEJm/?p=5",2904,"先刷安全的角落，打完紧急并进店后下移。第二条纵线在 01:01:31。"));
        return p;
    }
    UIElement StorySelected(bool game,Board b,int i,SarkazEffects e,SarkazOptions routes){
        var n=b.nodes[i];var m=b.MindMap!;
        int k=SarkazData.Key(n.type);
        var body=V(Pair(T(n.type,19,StoryChart.Tint(n.type),true),
            Pill("返回路线",()=>{storyEconomical=false;storySlot=-1;RedrawStory(game);})),
            WrapText($"{n.col+1} 列 {n.row+1} 行"+(n.current?"  ·  所在格":"")+(m.Visited.Contains(i)?"  ·  已走过":"")+
              (m.Unclear.Contains(i)?"  ·  图标待核":"")+(m.Prices.Contains(i)?"  ·  已见价签":m.CheckedPrices.Contains(i)?"  ·  已确认纵移":m.Adjacent(b,i)&&!m.HasToll(b,i)?"  ·  价签待核":""),13),Rule(9));
        if(k is 1 or 2&&!m.Unclear.Contains(i)&&!m.Visited.Contains(i)&&!n.current)
            body.Children.Add(StoryEncounterPicker(game,b,i,routes));
        var paths=n.current?Array.Empty<SarkazPath>():routes.Paths;
        if(paths.Length>0){
            var other=SarkazRoute.Find(run,b,12,i,!storyEconomical,adjust:storyTrial==null?LunchCoach.ForMap(run,b):null).Best;
            if(other!=null&&other.Chain(b)!=paths[0].Chain(b)){
                int diff=(other.End.Ideas-paths[0].End.Ideas)??0;
                string option=storyEconomical?"按偏好":"省构想";
                string info=diff==0?"费用相同":diff>0?$"多留 {diff} 缕":$"多用 {-diff} 缕";
                var swap=Pill($"切到{option} · {info}",()=>{storyEconomical=!storyEconomical;RedrawStory(game);},false,true,28,8);
                swap.ToolTip=other.Chain(b);
                body.Children.Add(MarginOf(swap,M(0,0,0,7)));
                if(paths[0].Steps[^1].Action!=other.Steps[^1].Action||paths[0].Steps[^1].Node!=other.Steps[^1].Node)
                    body.Children.Add(WrapText("两条走法的终点选择不同。另一条为 "+other.Steps[^1].Caption(b)+"。",12,Amber,M(0,0,0,5)));
            }
            VerifyJourney(body,game,b,paths[0],e.Settings.Reserve);
            body.Children.Add(StoryJourney(b,paths[0],e.Settings.Reserve));
            if(SarkazTravel.SuppliesNote(e,paths[0].Steps[^1]) is string supply){
                body.Children.Add(StoryStrip("美愿 · 若有全拿选项",supply,Amber));
                body.Children.Add(StoryStamp("E某人QAQ · 两笔各 3 缕","https://www.bilibili.com/video/BV1mEMez2Eyd/?p=2",6590.5,"纵移付3，进格后另付3，构想从10到7再到4"));
            }
            foreach(var path in paths.Skip(1)){
                body.Children.Add(Rule(7));
                body.Children.Add(WrapText("另一条　"+path.Chain(b),13,Ink));
                body.Children.Add(WrapText(path.Account(e.Settings.Reserve)+"终点 "+path.End.Label,12,Sub,M(0,3)));
            }
        }
        var plans=routes.Prepare.Where(x=>x.Move.Index==i).ToArray();
        foreach(var plan in plans)body.Children.Add(StoryStrip("调整后 · "+plan.Move.Caption(b),plan.Detail,Amber));
        bool preparing=plans.Any(x=>x.Items.Length>0);
        if(preparing)body.Children.Add(WrapText(SarkazThoughts.InspirationHint(e.Settings.PreserveInspiration),12,Sub,M(0,4)));
        // No future drops or extra copies are assumed beyond the immediate step.
        var message=paths.Length>0?SarkazThoughts.Departure(run,e,paths[0].First.Payment):"";
        if(message!="")body.Children.Add(StoryStrip("第一步减负试算",message,Mint));
        if(preparing||message!=""||e.Settings.PreserveInspiration)body.Children.Add(StoryInspirationControl(game));
        if(n.current)body.Children.Add(WrapText("这里是当前位置。点下一列或更远的节点，查看到那格的路线。",13,Sub,M(0,4)));
        else foreach(var w in routes.Warnings.Where(w=>w.StartsWith($"{n.col+1}列{n.row+1}行 ")||routes.Paths.Length==0||w.StartsWith("分支较多")))
            body.Children.Add(WrapText(w,12,Amber,M(0,3)));
        if(m.Unclear.Contains(i)||k==0){
            var guess=e.Difficulty==18?SarkazForecast.Mask(b,i):null;
            if(guess!=null){
                body.Children.Add(Rule(9));
                body.Children.Add(StoryForecastPanel(guess,true));
            }
        }else if(!n.current&&!m.Visited.Contains(i)&&k is >=1 and <=11 and not 7){
            body.Children.Add(Rule(9));
            body.Children.Add(T("刷新判断",14,Ink,true));
            body.Children.Add(Gap(6));
            body.Children.Add(RefreshCard(game,b,i,e));

        }
        body.Children.Add(Rule(9));
        body.Children.Add(H(Pill("核对节点",()=>{storyEditing=true;LockStory(game,true);},false,true),
           Pill("本局优先",()=>StorySave(game,r=>r.Sarkaz!.Priority=Story.Priority==n.type?"":n.type),Story.Priority==n.type,true)));
        return body;
    }
    UIElement RefreshCard(bool game,Board b,int i,SarkazEffects e){
        var m=b.MindMap!;int key=SarkazData.Key(b.nodes[i].type);
        bool known=m.Refreshes.TryGetValue(i,out int count);
        var y=V();int limit=e.MaxRolls;
        var pick=PickN("已刷",known?count:null,0,limit,n=>CorrectMap(game,"已核对刷新次数",(_,s)=>{
            if(count!=n||!known)s.ConfirmedBattles.Remove(i);
            if(n.HasValue)s.Refreshes[i]=n.Value;else s.Refreshes.Remove(i);
        }),true,104);
        var items=H(pick);
        if(e.Squad==2){
            var choices=new[]{"本层首刷待核","本层首刷可用","本层首刷已用"};
            items.Children.Add(MarginOf(Pick(choices[m.FirstKnown?m.FirstUsed?2:1:0],choices,k=>
                CorrectMap(game,"已校对本层点刺首刷",(_,s)=>{s.FirstKnown=k!=0;s.FirstUsed=k==2;}),144),M(7)));
        }
        y.Children.Add(items);
        if(e.Settings.BandId==""){
            y.Children.Add(WrapText("先在环境页选择分队。",13,Amber,M(0,6)));
            return y;
        }
        var roll=e.Refresh(key,count,m.FirstKnown?m.FirstUsed:null);
        if(!known)y.Children.Add(WrapText("下面按本格未刷新估算，确认次数后才参与排路。",12,Amber,M(0,6)));
        if(roll.Fee==null){y.Children.Add(WrapText(roll.Note,13,Amber,M(0,6)));return y;}
        var quote=SarkazRefresh.Quote(run,b,i);
        string text=roll.Fee==0?"刷新免费":"刷新消耗 1 缕";
        if(m.Meter.Ideas<roll.Fee)text+="，当前不足";
        if(roll.Fee>0&&m.Meter.Ideas==null)text+="，构想待核";
        if(m.NeedsBalance(b)&&(quote?.Fee>0||quote?.Needed>0||roll.Fee>0))
            y.Children.Add(WrapText("先核对游戏内的构想，以下按识图试算。",12,Amber,M(0,4)));
        if(roll.Fee==1&&m.Meter.Complete&&m.Meter.Ideas>=1&&m.Meter.Weight>=e.Weight)
            text+="，刷后 "+new Mind(m.Meter.Ideas-1,m.Meter.Weight-e.Weight,m.Meter.Capacity).Label;
        var p=roll.Fixed==0&&!roll.Conflict?SarkazForecast.Roll(e,key,roll.Fee==0):null;
        string take=SarkazRefresh.Trade(e,key,roll,p);
        y.Children.Add(WrapText(roll.Note+" · "+(quote==null?text:roll.Fee==0?"免费":"消耗 1 缕"),13,quote?.Feasible==false||roll.Conflict?Amber:Mint,M(0,5)));
        if(quote!=null)y.Children.Add(WrapText(quote.Detail,13,quote.Feasible?Ink:Amber,M(0,4)));
        if(take!="")y.Children.Add(WrapText(take,13,Sub,M(0,4)));
        if(roll.Fixed==0&&!roll.Conflict){
            if(p!=null){
                y.Children.Add(StoryForecastPanel(p,false));
            }
            var note=SarkazForecast.Note(e);
            if(note!="")y.Children.Add(WrapText(note+(p!=null?"。录像比例未单独校正加成。":"。"),12,Amber,M(0,4)));
            y.Children.Add(WrapText(SarkazForecast.Local(db.Recent(60).Prepend(run),e,key,roll.Fee==0),12,Sub,M(0,4)));
        }
        y.Children.Add(WrapText("先看游戏中的刷新按钮。免刷新费时，纵向通行仍须准备构想。",12,Sub,M(0,6)));
        return y;
    }
    UIElement StoryEditor(bool game,Board b,SarkazEffects env){
        var m=b.MindMap!;var body=V(Pair(FieldTitle("校对","EDIT"),Pill("看路线",()=>{
            storyEditing=false;storyLink=storySlot=-1;RedrawStory(game);
        },true,true)),Gap(7));
        int i=storySlot;
        bool existing=i>=0&&i<b.nodes.Count;
        var t=existing?b.nodes[i]:new Spot{row=storyRow,col=storyColumn};
        body.Children.Add(Pair(T($"{t.col+1} 列 {t.row+1} 行",13,Ink,true),
             Pick(existing?t.type:"添加节点",SarkazData.Names,k=>{
                if(!existing&&b.nodes.Any(x=>x.col==t.col&&Math.Abs(x.row-t.row)<2)){
                    storyNote="本列旁边已有格子，留一行间隔再添加。";RedrawStory(game);return;
                }
                if(!existing&&(t.col>=32||b.nodes.Count>=40)){storyNote="已到达地图上限，请从当前格重新建图。";RedrawStory(game);return;}
                storySlot=existing?i:b.nodes.Count;
                CorrectMap(game,"核对 · "+SarkazData.Name(k),(v,s)=>{
                    if(!existing)v.nodes.Add(new(){col=t.col,row=t.row,x=.5,y=.5});
                    int ix=storySlot;
                    if(v.nodes[ix].type!=SarkazData.Name(k)){s.Refreshes.Remove(ix);s.Truths.Remove(ix);s.ConfirmedBattles.Remove(ix);}
                    v.nodes[ix].type=SarkazData.Name(k);v.nodes[ix].manual=true;s.Unclear.Remove(ix);
                    if(k==0)s.Unclear.Add(ix);
                },true);
            },132)));
        if(existing){
            var actions=new WrapPanel{Margin=M(0,9)};
            void Op(string name,Action callback,bool lit=false)=>actions.Children.Add(Pill(name,callback,lit,true,29,8));
            Op("当前位置",()=>CorrectMap(game,"定位 · "+t.type,(v,s)=>{
                foreach(var n in v.nodes)n.current=false;
                v.nodes[i].current=true;s.ClearTolls();s.Visited.Remove(i);
            },true),t.current);
            if(!t.current)Op("已走过",()=>CorrectMap(game,"修正到达状态",(_,s)=>{
                if(!s.Visited.Remove(i))s.Visited.Add(i);
            }),m.Visited.Contains(i));
            if(m.FromImage(b)&&m.Adjacent(b,i)&&!m.Prices.Contains(i)){
                bool paid=m.CheckedPrices.Contains(i);
                Op(paid?"撤销价签确认":"已看到纵移价签",()=>CorrectMap(game,paid?"价签待核":"已确认此处可以纵移",(_,s)=>{
                    if(!s.CheckedPrices.Remove(i))s.CheckedPrices.Add(i);
                }),paid);
            }
            Op(storyLink==i?"取消连线":"连线",()=>{storyLink=storyLink==i?-1:i;RedrawStory(game);},storyLink==i);
            if(b.nodes.Count>2)Op("移除",()=>{storyLink=storySlot=-1;CorrectMap(game,"移除节点 · "+t.type,(v,s)=>DropStoryNode(v,s,i),true);});
            if(t.type=="命运所指"&&env.Horn)Op("待诉说的真相",()=>CorrectMap(game,"核对长角事件",(_,s)=>{
                if(!s.Truths.Remove(i))s.Truths.Add(i);
            }),m.Truths.Contains(i));
            if(m.Unclear.Contains(i)&&t.type!="未知")Op("图标无误",()=>CorrectMap(game,"核对图标",(_,s)=>s.Unclear.Remove(i)));
            body.Children.Add(actions);
        }
        body.Children.Add(WrapText(storyNote==""?"同列隔一行连竖线，左右仅连相邻列。修改只在当前记录生效。":storyNote,12,Amber));
        body.Children.Add(Rule(9));
        body.Children.Add(StoryMeters(game,b));
        body.Children.Add(Rule(9));
        body.Children.Add(Pick("区域 · "+SarkazData.Area(b.floor),SarkazData.Areas.Skip(1),k=>{
            if(b.floor==k+1)return;
            CorrectMap(game,"校正本图区域",(v,s)=>{
                v.floor=k+1;s.ClearTolls();s.FirstKnown=s.FirstUsed=false;s.Refreshes.Clear();s.Truths.Clear();s.ConfirmedBattles.Clear();
            },true);
        }));
        body.Children.Add(MarginOf(B("由这格另建地图",()=>MakeStoryGrid(game,b.floor,SarkazData.Key(t.type)),Lift,Sub,30),M(0,8)));
        return body;
    }
    UIElement StoryMeters(bool game,Board b){
        var meter=b.MindMap!.Meter;
        TextBox Field(int? v,string hint){
            var box=Input(v?.ToString()??"",hint);box.Width=77;box.MaxLength=3;return box;
        }
        TextBox count=Field(meter.Ideas,"构想"),weight=Field(meter.Weight,"思维负荷"),cap=Field(meter.Capacity,"临界点");
        UIElement Lab(string text,TextBox field)=>MarginOf(V(T(text,12,Sub,false,M(0,0,0,3)),field),M(0,0,9));
        var desc=WrapText("留空表示未读到",12,Sub,M(0,4));
        void Save(){
            int? Parse(TextBox box)=>string.IsNullOrWhiteSpace(box.Text)?null:int.TryParse(box.Text,out int n)?n:-1;
            var next=new Mind(Parse(count),Parse(weight),Parse(cap));
            if(!next.Valid){desc.Text="只填非负整数，临界点要大于 0。";desc.Foreground=C(Red);return;}
            CorrectMap(game,"校准 · "+next.Label,(_,s)=>{s.Meter=next;s.ManualMeter=true;});
        }
        return V(H(Lab("构想",count),Lab("负荷",weight),Lab("临界点",cap)),Gap(5),Pair(desc,B("记下读数",Save,Slate,Mint,29,null,9)));
    }
}
