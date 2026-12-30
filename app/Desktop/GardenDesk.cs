using static Tide.V2;
namespace Tide;

public sealed partial class Shell
{
    UIElement GardenPage(int i)=>i switch{
        0=>GardenDesk(false),1=>StagesPage(),2=>GardenBag(false),3=>Notes(),4=>GardenRecords(),_=>Settings()
    };
    static string Num(int? n)=>n?.ToString()??"—";
    Border GardenFrame(UIElement body,int p=13,string? hue=null){
        var box=Boxed(body,hue??Skin.Paper,0,p);box.BorderBrush=C(ExpeditionSkin.Alpha(Skin.Ghost,"40"));box.BorderThickness=M(0,1);return box;
    }
    FrameworkElement GardenTitle(string title,string en){
        var slash=new Border{Width=3,Height=16,Background=C(Skin.Tab),Margin=M(0,1,9)};
        return H(slash,T(title,17,Skin.Light,true),MarginOf(Latin(en,11,Skin.Ghost),M(10,4)));
    }
    static Border GardenSplit(UIElement main,UIElement side,double width=318,bool swap=false){
        var item=new Border{Width=width,Child=side,Margin=swap?M(0,0,11):M(11)};
        return new Border{Child=swap?StyleKit.Left(item,main):Pair(main,item)};
    }
    UIElement GardenDesk(bool game){
        if(RecallPage(game) is {} remembered)return remembered;
        var bar=H(MarginOf(MapIdentity("界园"),M(0,0,9)));
        string[] tabs={"路线","通宝与筹谋","下一张券","关卡打法","本局干员","研习","树洞手记"};
        for(int i=0;i<tabs.Length;i++){
            int k=i;string label=tabs[i]+(i==4&&coachInbox.Count>0?" · "+coachInbox.Count:"");
            bar.Children.Add(MapTab(label,()=>GardenGo(game,k),gardenTab==i,32,9));
        }
        string[] levels=new[]{"难度"}.Concat(Enumerable.Range(0,19).Select(n=>"N "+n)).ToArray();
        var grade=Pick(levels[Math.Clamp(run.Difficulty+1,0,19)],levels,j=>GardenGrade(game,j-1),84);
        var aim=Pick(Garden.Aim,GardenPlan.Modes,j=>GardenChange(game,r=>GardenData.Info(r).Aim=GardenPlan.Modes[j]),105);
        bar.Children.Add(MapTools(game,run.Floor));
        var head=Pair(FitMapTabs(bar),H(grade,MarginOf(aim,M(6))));
        UIElement body=gardenTab switch{
            1=>GardenCash(game),2=>gardenSaved?GardenWallet(game):GardenVouchers(game),3=>GardenBattle(game),4=>GardenParty(game),5=>GardenEvidence(game),6=>ArborDesk(game),_=>GardenRoute(game)
        };
        var top=V(head,MapRule(8));
        if(gardenTab==0)top.Children.Add(MarginOf(Counters(false),M(0,0,0,7)));
        return MapSurface(Area(top,body),game,game?16:12);
    }
    UIElement GardenParty(bool game){
        var all=BossGuide.Members(run);var guests=GardenPlan.Active(run,true);
        var head=Pair(GardenTitle("本局干员","OPERATORS"),H(Pill("识别名单",()=>{coachView=1;_=ReadCoach(game);},false,true,32),Pill("看抓位",()=>GardenGo(game,2),true,true,32)));
        var hint=T($"已招 {all.Length}   /   可用 {GardenPlan.Active(run,false).Length}   /   可用伺烛客 {guests.Length}",14,Skin.Accent,true,M(0,10,0,4));
        var sub=WrapText(guests.Length==0?"进入残识前，在已招名单上标记伺烛客。未燃烛与暂离的干员不计入残识阵容。":"残识可用    "+string.Join("、",guests)+"。燃烛资格和进阶分别登记。",13,Sub,M(0,1,0,10));
        return GardenFrame(Area(V(head,hint,sub),CoachRoster(game,all)),14);
    }
    UIElement GardenStageInfo(Stage stage){
        var v=V();
        if(stage.floors?.Length>0)v.Children.Add(WrapText("出现区域    "+string.Join("、",stage.floors.Select(GardenData.Area)),13,Skin.Second,M(0,4)));
        var d=GardenData.N18.Value.GetValueOrDefault(stage.id);
        if(d==null){
            if(run.Difficulty==18)v.Children.Add(WrapText("这条记录仅列基础配置，未核实 N18 追加。",13,Sub,M(0,7)));
            return v;
        }
        if(d.Branch!="")v.Children.Add(T("分支    "+d.Branch,14,Skin.Accent,true,M(0,5)));
        if(run.Difficulty!=18){
            v.Children.Add(WrapText("已备 N18 的变化记录。当前只列基础配置，选择 N18 后可查看。",13,Sub,M(0,8)));
            return v;
        }
        string total=d.Total>0?"    /    录像计数 "+d.Total:"";
        var body=V(T("N18   追加与变化"+total,14,Skin.Accent,true),WrapText(d.Detail,13,Ink,M(0,5)));
        if(d.Note.Length!=0)body.Children.Add(WrapText(d.Note,13,Skin.Second,M(0,5)));
        body.Children.Add(WrapText("按所选关卡分支对照。录像计数只对应样本，不能与下方基础数再次相加。",12,Sub,M(0,4)));
        v.Children.Add(MarginOf(Boxed(body,Skin.Tile,0,12),M(0,8)));
        return v;
    }
    static readonly string[] gardenExamples={"云瓦亭 · 纵移","云瓦亭 · 奇境","始末陵","是非境 · 入口","是非境 · 后段","今昔境 · 故肆"};
    void SetGardenBand(bool game,int index){
        if(run.Done||GardenBand.Selected(run)==index||index<0||index>=GardenBand.Profiles.Length)return;
        CancelPresentation();coachNote="";
        GardenChange(game,r=>GardenBand.Change(r,index));
    }
    UIElement GardenBandMenu(bool game){
        int active=GardenBand.Selected(run);
        var band=Pick(GardenBand.Profiles[active],GardenBand.Profiles,j=>SetGardenBand(game,j),182);
        System.Windows.Automation.AutomationProperties.SetName(band,"界园分队规则");
        band.IsEnabled=!run.Done;
        band.ToolTip="按已解锁的效果选择。烛火以进场后的读数为准，换分队后重新核对留存上限。";
        return MarginOf(Pair(T("分队规则",13,Skin.Second,true,M(0,6)),band),M(0,5,0,6));
    }
    UIElement GardenRoute(bool game){
        Board? b=GardenBoard();
        var top=H();
        if(example){
            var demo=Pick("切换演示地图",gardenExamples,i=>VisitGardenDemo(i,game),145);top.Children.Add(demo);
        }
        if(gardenHold)top.Children.Add(Pill("恢复跟随",()=>{ReleaseGardenView("已恢复跟随  ·  等待两次稳定读图");GardenDraw(game);},true,true,31));
        if(b!=null)top.Children.Add(Pill("本局资源",()=>GardenGo(game,1),false,true,31));
        string sub=b==null?"WAITING":b.floor>8?"SUI   /   MEMORY":"JIE   /   PATH";
        var intro=Pair(GardenTitle(b==null?"等待地图":GardenData.Area(b.floor),sub),top);
        var stops=new Dictionary<int,Border>();
        var main=b==null?GardenEmpty(game):GardenChart(b,game,true,stops:stops);
        var note=b==null?"F5 读取窗口    /    可拖入完整截图":(b.floor>8?"朱线  已点亮      /      灰线  仅连接      /      点问号试算烛火":"点目标看走法    纵移核对 ×3    菱标为当前")+ "     ·     "+(testing&&example&&b.source=="窗口识别"?"演示数据 · 模拟双帧":b.source);
        var surface=GardenFrame(Area(intro,main,WrapText(note,12,Skin.Dim,M(0,4,0,1))),14);
        var side=V();
        if(Garden.Aim=="走结局"){
            side.Children.Add(Pair(T("结局目标",13,Skin.Second,true),GardenGoalPicker(game)));side.Children.Add(Rule(6));
        }
        if(b!=null)GardenAdvice(side,b,game,stops);
        else{
            side.Children.Add(GardenTitle("进园之前","PREPARE"));
            side.Children.Add(GardenBandMenu(game));
            side.Children.Add(WrapText("显示当前格、下一列和连线。收起节点详情，等画面停止移动。",14,Ink,M(0,12)));
            side.Children.Add(Rule());
            side.Children.Add(T("岁兽残识",16,Skin.Second,true));
            side.Children.Add(WrapText("起点不代表当前位置。确认烛火后，按亮线查看开放节点。只有伺烛客能参加残识作战。",13,Sub,M(0,6)));
            side.Children.Add(Gap(11));
            side.Children.Add(Pill("登记本局伺烛客",()=>GardenGo(game,4),false,true,36));
            side.Children.Add(Rule());
            side.Children.Add(T("纵向移动",16,Skin.Accent,true));
            side.Children.Add(WrapText("每次 3 张票券。读到竖线后，还要核对当前格、价签、余额和预留。",13,Sub,M(0,6)));
            side.Children.Add(Gap(10));side.Children.Add(Pill("登记资源",()=>GardenGo(game,1),false,true,36));
        }
        return GardenSplit(surface,MapSide(Scroll(side),14),game?352:314);
    }
    UIElement GardenEmpty(bool game){
        var hero=new Grid{Background=Skin.Art(),Margin=M(0,9,0,4),ClipToBounds=true};
        hero.Children.Add(new Border{Background=ExpeditionSkin.Gradient("#18081817","#F0091A1D",90)});
        var title=DisplayName("岁的界园志异",35,Skin.Light);
        var buttons=H();
        if(!game&&!example){
            buttons.Children.Add(B("导入截图",Import,Skin.Banner,Skin.InkOnAccent,36,"\uE8B5"));
            buttons.Children.Add(MarginOf(B("打开独立演示",OpenExample,Skin.Surface,Ink,36),M(6)));
        }else buttons.Children.Add(Pill("本局干员",()=>GardenGo(game,4),true,true,36));
        var text=V(MarginOf(Latin("IS 06     /     JIE GARDEN",13,Skin.Banner),M(0,0,0,7)),title,
            WrapText(example?"从右上角切换样例，试走竖线与岁兽残识。":"切回游戏地图，保留画面两次读取。",15,Skin.Light,M(0,8,0,17)),buttons);
        text.VerticalAlignment=VerticalAlignment.Bottom;text.Margin=M(25,5,16,26);hero.Children.Add(text);return hero;
    }
    internal static string DeepRemainder(Board b){
        if(b.floor!=10||!b.Valid())return "";
        if(b.nodes.Count!=25)return "今昔境只读到 "+b.nodes.Count+" 格，等 25 格齐全再核余量。";
        int[] caps={7,12,2,0,1,1,0,1,0};
        var left=new List<string>();int n=0;
        for(int k=0;k<caps.Length;k++){
            var name=GardenData.Inner[k];int count=caps[k]-b.nodes.Count(x=>x.type==name);
            if(count<0)return "已读种类与今昔境构成冲突，请复核。";
            if(count>0){left.Add(name+" ×"+count);n+=count;}
        }
        if(n!=b.nodes.Count(x=>x.type=="未明"))return "未明数量有分歧，请复核。";
        return n==0?"已读全图，种类数量吻合。":"未明 "+n+" 格合计    "+string.Join("、",left)+"。不指定格位。";
    }
    void GardenAdvice(StackPanel side,Board b,bool game,Dictionary<int,Border> stops){
        bool sky=b.floor>8;var g=b.Garden!;
        var choices=GardenPlan.Best(run,b,LunchCoach.ForMap(run,b));
        int selected=gardenNode>=0&&gardenNode<b.nodes.Count?gardenNode:-1;
        bool liveView=live!=null&&GardenFlow.SameView(live,b);
        string caption=example?"独立演示":liveView?"当前画面":gardenHold?"已锁定截图":"上次读图";
        side.Children.Add(Pair(GardenTitle("探路","ROUTE"),T(caption,12,liveView?Skin.Second:Sub)));
        if(b.Garden is {HudFit:true} fit)side.Children.Add(WrapText(fit.Framed?"已识别黑边内的地图，仅供查看。请核对资源。":
            b.floor>8?"已校正界面，仅显示可见路线。请核对烛火。":"已校正界面。请核对资源和路线。",13,Skin.Second,M(0,6)));
        if(b.Garden is {DeskFit:true})side.Children.Add(WrapText("地图宽度已校正。仅按可见路线分析，余额需核对。",13,Skin.Second,M(0,6)));
        var balance=sky?"烛火   "+Num(GardenData.Candle(run,b))+"     伺烛客   "+GardenPlan.Active(run,true).Length:
            "票券手记   "+Num(GardenData.Ticket(run))+"     预留   "+(Garden.Reserve??0);
        var meter=Boxed(T(balance,15,Alloy,true),Skin.Surface,0,0,M(0,10,0,3));
        meter.Padding=M(10,6,0,6);meter.BorderBrush=C(Alloy);meter.BorderThickness=M(2);
        side.Children.Add(meter);
        side.Children.Add(GardenBandMenu(game));
        if(!sky)side.Children.Add(GardenTickets(game));
        else if(GardenData.Candle(run,b)==null)side.Children.Add(WrapText("烛火未读清，先在本局资源里核对。",13,Amber,M(0,5)));
        if(GardenBand.Outline(run,b) is {Length:>0} info)side.Children.Add(WrapText(info,12,Skin.Second,M(0,5)));
        if(sky&&b.floor==10)side.Children.Add(WrapText(DeepRemainder(b),12,Skin.Second,M(0,7)));
        if(selected>=0){
            side.Children.Add(Rule(9));
            var n=b.nodes[selected];
            side.Children.Add(Pair(T(GardenData.At(b,selected),16,Ink,true),Pill("取消",()=>SelectGardenNode(-1,game),false,true,26)));
            if(sky&&ArborPlace.Types.Contains(n.type))side.Children.Add(ArborLink(b,selected,game));
            if(b.Garden!.Weak.Contains(selected))side.Children.Add(T("轮廓待核   ·   不计入复盘",13,Amber,true,M(0,5)));
            if(GardenData.Guess(run,b,selected) is {} guess)side.Children.Add(GardenNote("开图推测",guess,true));
            if(GardenBoundary.Explain(b,selected) is {Length:>0} where){
                side.Children.Add(GardenNote("边列规则",where,false));
            }else if(n.type!="未明")side.Children.Add(WrapText(GardenPlan.Explain(run,b,selected).Why,13,Sub,M(0,6)));
            if(GardenBand.Clue(run,b,selected) is {Length:>0} bonus)side.Children.Add(WrapText(bonus,13,Skin.Light,M(0,5)));
            if(!sky&&n.type=="误入奇境"&&GardenEnding.Recall(run,b.floor)){
                var recall=Pill("录忆  ·  核对本局阵容",()=>{gardenTarget="ro5_b_8";gardenTeam=false;GardenGo(game,3);},false,true,30,8);
                recall.Name="VisitRecall";
                side.Children.Add(MarginOf(recall,M(0,6)));
            }
            if(!sky&&(n.type=="指点迷津"||n.type=="误入奇境"&&GardenStash.CanOfferAtGate(run,b.floor)))
                side.Children.Add(OpenStash(game));
            if(sky){
                if(n.type=="未明")LightPanel(side,b,selected,game);
                else{
                    var path=GardenPlan.Trail(b,selected);
                    side.Children.Add(WrapText(path.Length<2?"该处暂无完整跨格连线。":"图上连线    "+string.Join(" › ",path.Select(i=>GardenData.Pos(b.nodes[i])))+"。不按线段数扣烛火。",12,Skin.Second,M(0,6)));
                    if(choices.Any(x=>x.First==selected)&&GardenLight.Neighboring(b,selected) is {Length:>0} next){
                        side.Children.Add(WrapText("通过后核对相连问号    "+string.Join("、",next.Select(j=>GardenData.Pos(b.nodes[j])))+"。",13,Skin.Accent,M(0,6)));
                    }
                }
                if(n.type=="故肆")GardenMarketPanel(side,b,game);
                if(n.type=="易与")GardenShopPreview(side,b,selected,game,stops);
                if(n.type is "杂疑" or "故肆" or "筹谋" or "常乐"||n.type=="易与"&&Garden.Notes.ContainsKey(GardenData.Area(b.floor)+" · "+GardenData.Pos(n)+" "+n.type))side.Children.Add(GardenNodeNote(b,selected,game));
            }else if(b.Here!=null&&b.Here!=n){
                GardenTraceCard(side,b,selected,game);
                if(GardenForks.Trade(run,b,selected) is {Length:>0} trade)
                    side.Children.Add(WrapText(trade,13,Skin.Light,M(0,6)));
                if(GardenForks.Find(run,b,selected) is {} path)
                    side.Children.Add(MarginOf(Pill("看同区"+path.Prefix+"战例",()=>OpenGardenPath(path,game),false,true,29),M(0,7)));
            }
        }
        side.Children.Add(Rule(10));
        string? guard=run.Done?"结算后仅回看。":g.Notice||b.rewrite?"有改写提示，等待地图稳定。":!sky&&b.Here==null?"未定位当前格，先等画面停稳。":sky&&GardenData.Candle(run,b) is not >0?"需要确认剩余烛火。":null;
        if(guard!=null)side.Children.Add(WrapText(guard,14,Amber));
        else if(choices.Count==0)side.Children.Add(WrapText("还没有同时满足连线、费用和阵容条件的已知节点。",13,Sub));
        else{
            if(Garden.Aim==GardenBand.Seek&&!sky){
                string msg=GardenBand.Tier(run,b,choices[0]) switch{
                    3=>"先看一步可达的入口，步数相同先省票。",
                    2=>"下一步后有入口，抵达前要重新核对。",
                    1=>"先纵移再向前两步能看到入口，每步都要重新核对。",
                    _=>"可见线路未见可达入口，先比较当前收益。"
                };
                side.Children.Add(WrapText(msg,13,Skin.Accent,M(0,0,0,5)));
            }
            side.Children.Add(T(sky?"亮线可见 · 先核可选状态":selected>=0?"其他选择  ·  不限所选目标":"按当前条件排序",13,Skin.Second,true));
            int rank=0;
            foreach(var path in choices.Take(3)){
                int index=path.First;var first=rank++==0;
                var button=B("",()=>SelectGardenNode(index,game),first?Skin.Banner:Skin.Tile,Ink,35,null,9);
                var tone=first?Skin.InkOnAccent:Skin.Light;
                int behind=sky?GardenLight.Neighboring(b,index).Length:0;
                button.Content=StyleKit.Left(GardenMini(b.nodes[index].type,first?"#9E642E":Alloy),
                    Pair(T(GardenData.At(b,index),14,tone,true),T(sky?behind>0?$"连 {behind} 问号":"看详情":path.Cost>0?"纵移 −3":"向前",13,tone)));
                Inlay(button,first);
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                side.Children.Add(MarginOf(button,M(0,7,0,0)));
                var follow=path.Next<0?"":"  后续可看 "+path.Ahead(b)+"。";
                side.Children.Add(WrapText(path.Why+follow,12,Skin.Dim,M(0,4,4,1)));
            }
        }
        side.Children.Add(Gap(7));
        if(!sky&&b.Here is {} here){
            int at=b.nodes.IndexOf(here);
            foreach(var edge in b.edges.Where(e=>e.Contains(at)&&GardenPlan.Side(b,e[0],e[1]))){
                int i=edge[0]+edge[1]-at;
                side.Children.Add(WrapText("↕   "+GardenData.At(b,i)+"   "+GardenPlan.Cost(run,b,at,i),13,Skin.Accent,M(0,3)));
            }
        }
        side.Children.Add(WrapText(sky?"灰线只表结构。未明格不计收益，暂离和再访按节点规则结算。":"点目标看走法。后段纵移仅试算票数，不预支奖励。到达后重读价签。",12,Muted,M(0,8)));
    }
}
