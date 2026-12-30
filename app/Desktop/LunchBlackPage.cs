using Bento.Strategy;
using Meal=Tide.LunchCoach;
namespace Tide;

public sealed partial class Shell
{
    UIElement LunchBlack(bool game,Meal.Field v,Board? b)
    {
        if(b==null)return LunchEmpty(game,v);
        var input=Meal.Snapshot(run,b,v);
        var settings=Meal.Read(run);
        var board=new BoardView(b){DetailCards=false,Selected=lunchSpot};
        var widen=AtlasWidthSwitch();bool full=false;
        var bar=new WrapPanel();
        var panel=V();
        var help=T("",14,Skin.Accent,true);
        var markup=new Border{Padding=M(12,7,12,7),Background=C(Skin.Canvas)};
        // Inspection uses the log column, never an overlay over the working map.
        // Retain the previous log position when the player closes the evidence.
        var dock=new Border{Padding=M(13,13,12,0),Visibility=Visibility.Collapsed};
        var side=Scroll(V(dock,panel));
        var book=HorizonViews(side,v,game);
        double resume=0;
        void CloseClue(){
            if(dock.Child==null)return;
            dock.Child=null;dock.Visibility=Visibility.Collapsed;
            side.ScrollToVerticalOffset(resume);
        }
        void Peek(int id){
            if(id<0||id>=b.nodes.Count||
                Clues.Candidates(b,id).Length==0&&Clues.Events(b,id).Length==0){
                CloseClue();return;
            }
            if(full)widen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            book.ShowRoute();
            if(dock.Child==null)resume=side.VerticalOffset;
            dock.Child=ClueCard(b,id,CloseClue,double.PositiveInfinity,true);
            dock.Visibility=Visibility.Visible;
            side.ScrollToTop();
            Transit.Enter(dock,!testing,5,128);
        }
        string[] modes={"均衡","保命","多探索","赶路","主动追猎"};
        for(int k=0;k<modes.Length;k++){
            int ix=k;
            var btn=LunchButton(modes[k],()=>LunchSet(game,s=>s.Style=(Intent)ix),ix==(int)settings.Style,"路线 · "+modes[k]);
            btn.IsEnabled=!run.Done&&storyTrial==null;
            if(ix==4)btn.ToolTip="主动耗尽行动力。追猎有风险，若仍有探测先锋还要核对下区行动力。";
            bar.Children.Add(btn);
        }
        void Tags(int index)
        {
            if(index<0 || index>=b.nodes.Count){
                CloseClue();
                markup.Child=AtlasRule("图例","实线步行    ·    虚线跳跃或密道    ·    点格看线索、标记实托邦或已完成节点",Skin.Accent);return;
            }
            var cell=b.nodes[index];var loc=Meal.Position(cell);var type=Meal.Node(cell.type);
            bool marked=Meal.Same(settings,b);
            var row=new WrapPanel();
            row.Children.Add(T(Meal.Point(cell)+"  "+cell.type,13,Skin.Second,true,M(0,0,9,4)));
            void Key(string text,bool on,Action<LunchSettings> set)
            {
                var button=LunchButton(text,()=>LunchSet(game,s=>{
                    Meal.Stamp(s,b);
                    set(s);
                }),marked&&on);
                button.IsEnabled=!run.Done&&storyTrial==null;
                row.Children.Add(button);
            }
            void Flip(HashSet<string> set){if(!set.Add(loc))set.Remove(loc);}
            if(!marked||!Meal.Gone(settings))Key("影响格",settings.Affected.Contains(loc),s=>Flip(s.Affected));
            if(!cell.current && !type.IsExit() && type!=Bento.Strategy.Place.UnconfirmedExit)
            {
                Key("已完成",settings.Visited.Contains(loc),s=>{Flip(s.Visited);s.Occupied.Remove(loc);if(s.Source==loc)s.AffectedBattle="";});
                if(!type.CanRevisit()&&type!=Bento.Strategy.Place.Stronghold)
                    Key("被占领",settings.Occupied.Contains(loc),s=>{Flip(s.Occupied);s.Visited.Remove(loc);});
            }
            if(type==Bento.Strategy.Place.Elite)Key("理想源",settings.Source==loc,s=>{
                s.Source=s.Source==loc?"":loc;s.AffectedBattle="";
                if(s.Source!="")s.Affected.Add(loc);
            });
            if(type==Bento.Strategy.Place.Destiny&&b.floor>=3)Key("熄日余径",settings.Crossing==loc,s=>s.Crossing=s.Crossing==loc?"":loc);
            row.Children.Add(LunchButton("收起",()=>{lunchSpot=board.Selected=-1;board.InvalidateVisual();Tags(-1);}));
            markup.Child=row;
        }
        board.Chosen=i=>{
            lunchSpot=board.Selected=i;board.InvalidateVisual();Tags(i);
            Peek(i);
        };
        Tags(lunchSpot);
        UIElement? TrailControl()
        {
            if(!Meal.SameTrail(run,b))return null;
            var owner=run;var token=Meal.TrailKey(b);
            bool stayed=Meal.Declined(settings,b);
            var action=LunchButton(stayed?"撤回自寻出路":"已选自寻出路",()=>{
                if(run!=owner||LunchMap(game) is not {} now||token!=Meal.TrailKey(now)||!Meal.SameTrail(run,now)||
                    Meal.Declined(Meal.Read(run),now)!=stayed){Say("当前位置已变化，请重读地图。");return;}
                LunchSave(game&&!(currentPage==0&&deskRecall==null&&preview==null),r=>Meal.ToggleTrail(r,now));
            },stayed,"路线 · 自寻出路");
            action.IsEnabled=!run.Done&&storyTrial==null;
            var note=WrapText(stayed?"按留在本层继续算，不回写地图。":"仅在小径选择留下、已回到本层后确认。",12,Skin.Dim,M(0,4,0,8));
            note.Uid="小径 · 处理方式";
            return V(action,note);
        }
        var profile=H(new AtlasPlate(Skin,true){Width=34,Height=34,Margin=M(0,0,7)},T("树海寻路",16,Skin.Light,true,M(0,0,10)));
        var ribbon=MarginOf(Left(profile,help),M(13,6,10,5));
        var switches=MarginOf(Pair(bar,LunchButton("核对余额",()=>LunchTurn(game,3))),M(12,0,8,5));
        var head=V(Pair(ribbon,widen),switches,MarginOf(ScoutBar(b,board,b==run.Map||b==live),M(11,0,8,4)));
        var analysis=Area(head,board,markup);
        void Render(Advice? pick)
        {
            panel.Children.Clear();
            void Put(UIElement x)=>panel.Children.Add(x);
            if(TrailControl() is {} control)Put(control);
            if(pick==null || input.Scenario==null)
            {
                help.Text="路线待核";
                Put(LunchHeading("ROUTE    /    本局地图","还差一步",input.Message));
                Put(LunchButton("本局设置",()=>LunchTurn(game,3),true));
                return;
            }
            var e=input.Scenario;
            if(pick.Alternative==null)lunchSecond=false;
            var path=lunchSecond?pick.Alternative!:pick.Best;
            board.Suggested=path.Steps;board.InvalidateVisual();
            int? left=path.EndEnergy??e.Energy;
            string end=path.End switch{
                Stop.Depart=>"险路尽头",Stop.Carry=>"险路小径",Stop.Fight=>"险路恶敌",Stop.AlreadyThere=>"已在出口",
                Stop.Pursuit=>"追猎风险",Stop.Hint=>"核对出口",Stop.Scout=>"只建议下一步",Stop.Overload=>"先整理零件箱",
                Stop.Unknown=>pick.Message=="life"?"核对目标生命":"先填行动力",Stop.BadMap=>"校正地图或余额",_=>Meal.NoStep(e)
            };
            bool safe=path.ReachesExit && path.Fog==0 && !input.CheckZone;
            help.Text=path.Steps.Length==0?end:"行动力 "+Meal.Count(e.Energy)+"  →  "+Meal.Count(left)+"     /     "+path.Steps.Length+" 步     /     "+end+
                (path.Fog>0?"   ·   "+path.Fog+" 处待核":"");
            string Method(Move x)=>Meal.PartsNames[(int)x.Via];
            string Cell(Move x)=>Meal.Point(b.nodes[x.To])+" "+Meal.RouteName(e,b,x);
            string Why(Move move)=>move.Via==Gear.Snow&&move.First&&move.Uncertain&&e.Cells[move.To] is {Occupied:true,Type:Bento.Strategy.Place.Dispatch}?
                "融雪按先行一步的图标试跳。核对加工品前往，落地先战，不能派遣。取消编队不扣费。":
                move.First&&e.Cells[move.To] is {Occupied:true,Type:Bento.Strategy.Place.Scout}?
                "流窜居民占据羽瞰点。首访仍回 1 行动力，战后核对余额和视野。":
                e.Cells[move.To].Occupied?(move.First?"先打流窜居民。原节点被毁，不计原收益，移动后重读。":"驱逐后按空地经过"):
                move.Kind==Bento.Strategy.Place.UnconfirmedExit?"仅构型符合，出口类型待核":
                move.Land!=move.To?"进入密道，传到 "+Meal.Point(b.nodes[move.Land]):
                move.Via==Gear.Express?"变为诡意行商，现场再看货物":
                move.Targets!=0?"到点核对结局选项，未自动完成":
                move.Kind==Bento.Strategy.Place.Trade&&e.BonusTrade&&move.Via!=Gear.Walk?"已记涂装阿戈尔，核对额外收藏品":
                move.Kind==Bento.Strategy.Place.Trade&&move.First?"进「复原藏品」前，在藏品 → 失与得核对可交清单":
                move.Kind==Bento.Strategy.Place.Merchant||move.Kind==Bento.Strategy.Place.Parts?"扣除预留后可动用 "+Meal.Count(move.Coins.HasValue?Math.Max(0,move.Coins.Value-e.Reserve):null)+" 锭":
                move.Kind==Bento.Strategy.Place.Hire?"可按本层缺口看应急雇佣":
                move.Kind==Bento.Strategy.Place.Dispatch?"先核结局选项和派人损失":
                move.Kind==Bento.Strategy.Place.Rest&&e.Vessels&&e.Stored>0?"已点血管，可在此取留存券":
                move.Kind==Bento.Strategy.Place.Scout&&move.First?"扩视野，重算明牌路线":
                move.Uncertain?"落点或战斗有变数，揭晓后重算":
                !move.First?"经过，不重复计算收益":"";
            var first=path.Steps.FirstOrDefault();
            Put(AtlasHero((lunchSecond?"备选":"优先")+"    /    "+(safe?"已知路线":"条件提示"),
                first==null?end:Method(first)+" → "+Cell(first),first==null?null:Why(first),
                first==null?null:"首步  −"+first.Price+(first.Restore>0?"  +"+first.Restore:"")+"    /    余 "+first.Energy+" 行动力"));
            Put(Gap(8));
            if(!lunchSecond&&!pick.Limited&&ForestReturn.Contrast(e,path,input.CheckZone,run.Bag) is {Length:>0} compare){
                var option=WrapText(compare,13,Skin.Second,M(0,0,0,8));
                option.Uid="参谋 · 追猎取舍";Put(option);
            }
            if(input.CheckZone)Put(WrapText("本层方针或影响范围待核，余额暂未扣这部分。",13,Amber));
            if(path.Steps.Any(x=>x.Via==Gear.Snow))
                Put(WrapText(path.Steps.Any(x=>x.Via==Gear.Snow&&x.First&&e.Cells[x.To].Occupied)?
                    "移动后再核希望与行动力。居民仍在时，不计派遣和结局进度。":
                    "融雪只按非作战落点试算。使用前核对游戏内可选范围。",13,Skin.Second));
            void Choose(int index){
                CloseClue();lunchSpot=board.Selected=-1;Tags(-1);
                lunchSecond=index==1;Render(pick);side.ScrollToTop();
            }
            if(path.End==Stop.Depart&&left==0)
                Put(WrapText((safe?"到尽头时行动力刚好用完。":"若到尽头时行动力为 0，先核对离场选项。")+"选「说服同伴」转区。选「离开黑池」会留在本区，可能立刻触发追猎。",13,Skin.Light,M(0,4,0,6)));
            if(pick.Alternative!=null)
                Put(LunchButton(lunchSecond?"查看优先路线":"对照另一条路线",()=>Choose(lunchSecond?0:1),false,"切换备选路线"));
            var forecast=Meal.ForestRoad(run,b,e,path.Steps,input.CheckZone).ToArray();
            if(v.Prep!=null)Put(CounterTrace(v,Meal.Horizon(run,v,forecast)));
            book.Bind(forecast,lunchSecond?1:0,pick.Alternative==null?1:2,Choose);
            if(!path.ReachesExit){
                string warn=path.End switch{
                    Stop.Overload=>"零件箱超载时无法移动。先整理，再按实际余次重算。",
                    Stop.Pursuit=>ForestReturn.Pursuit(run.Bag,e.Energy==0),
                    Stop.AlreadyThere when e.Cells[e.Here].Type==Bento.Strategy.Place.Shortcut=>
                        "跟随离开才会转区。若已选择留下，请在上方确认，再核对当前行动力。",
                    Stop.AlreadyThere=>ForestReturn.AtEnd(e.Cells[e.Here].Type,left),
                    Stop.Hint=>"模板只能提示候选出口，现场确认类型后再选。",
                    Stop.Unknown=>"需要本局实数。可以在本局设置中补充。",
                    Stop.None when e.Charge==Toll.Life && !e.PolicyExempt && e.Life is null or <=1 && e.Cells.Any(c=>c.Affected)=>
                      "激进每次经过影响格扣 1 生命。生命未核或只剩 1 时不推荐经过，先找绕路。",
                    Stop.BadMap=>"检查格位、余次、生命、希望上限与行动力。",
                    _=>e.Reroll?"地形会变，每走一步都要重读。":"未找到已确认的离场路线。先查行动力、跳跃余次和出口，留意追猎。"
                };
                Put(WrapText(warn,13,Skin.Second,M(0,4,0,6)));
            }
            else if(path.Fog>0)Put(WrapText("按当前连线可到出口。未知格、占领和战斗结果可能改变后续步骤。",13,Skin.Second,M(0,3,0,6)));
            if(e.Priority!=0&&(e.Priority&path.Targets)!=e.Priority)Put(WrapText("本线未覆盖全部结局条件，请先核对前置和可用资源。",13,Amber));
            if(Meal.DispatchWindow(run,e,path,input.CheckZone) is {} window){
                var cue=WrapText("先行一步   "+window.Advice,13,window.Hold?Amber:Skin.Accent,M(0,6,0,2));
                cue.Uid="参谋 · 派遣时机";Put(cue);
                if(!window.Hold)Put(DispatchPreview(v,true,window.Last,window.Tree));
            }
            int order=0;
            if(path.Steps.Length>0){
                Put(Gap(6));Put(Pair(AtlasLabel("行动记录","AP"),T("选择一步定位",12,Skin.Ghost)));Put(Gap(6));
            }
            foreach(var step in path.Steps){
                ++order;int idx=step.To;
                string tone=step.Uncertain?Skin.Second:step.Via!=Gear.Walk?Skin.Tab:Skin.Accent;
                var mark=Boxed(V2.Center(order.ToString("00"),13,order==1?Skin.InkOnAccent:tone,true),
                    order==1?tone:Skin.Tile,0,0);mark.Width=35;
                var balance=T("余 "+step.Energy,14,step.Energy>0?Skin.Accent:Skin.Second,true,M(7,0,8));
                var key=Named(B("",()=>board.Chosen?.Invoke(idx),order==1?Skin.Active:Skin.Canvas,Skin.Light,34,null,0),"路径步骤 "+order,Method(step)+"    "+Cell(step));
                key.Content=Left(mark,Pair(T(Method(step)+"   "+Cell(step),13,Skin.Light,true,M(8)),balance));
                key.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                key.Margin=M(0,4,0,1);Put(key);
                string line="行动力 −"+step.Price+(step.Restore>0?"  +"+step.Restore:"");
                var prev=order==1?null:path.Steps[order-2];
                if(step.Coins!=(prev?.Coins??e.Coins))line+="    锭 "+Meal.Count(step.Coins);
                if(step.Hope!=(prev?.Hope??e.Hope)){
                    int? projected=e.HopeCap+step.Hope-e.Hope;
                    line+="    融雪后希望 "+Meal.Count(step.Hope)+(projected!=null?"/"+projected:"");
                }
                if(step.Life!=(prev?.Life??e.Life))line+="    生命 "+Meal.Count(step.Life);
                if(step.Shield!=(prev?.Shield??e.Shield))line+="    护盾 "+Meal.Count(step.Shield);
                var cost=WrapText(line+(order>1&&Why(step)!=""?"    "+Why(step):""),12,Skin.Dim,M(25,2,0,3));
                Put(Left(new Border{Width=1,Background=C(Skin.Stroke),Margin=M(17,0,0,0)},cost));
            }
            if(path.ReachesExit){
                var last=path.Steps[^1];
                string exit=path.End switch{
                    Stop.Carry=>"保留 "+left+" 点行动力到下一层，不能取留存券。",
                    Stop.Fight=>"先过首领，余下 "+left+" 点行动力过关后再转希望。",
                    _=>(left==0?"先用留存券。到达后无多余行动力可换希望。":ForestReturn.AtEnd(Bento.Strategy.Place.Exit,left))+
                        (e.Difficulty>=16?"此难度尽头不送加工品。":"")
                };
                Put(LunchLine("离场",exit,true));
                if(e.Reserve>0)Put(LunchLine("预留",e.Reserve+" 锭，按已知变化余 "+Meal.Count(last.Coins)+" 锭。未计未确认的买卖和奖励。"));
            }
            foreach(var line in input.Notes)Put(WrapText(line,12,Skin.Dim,M(0,5)));
            if(pick.Limited)Put(WrapText("已限制搜索量，展示找到的较优路线。",12,Skin.Ghost,M(0,6)));
        }
        panel.Margin=M(13,13,12,15);
        if(input.Scenario==null)Render(null);
        else{
            help.Text="正在核对行动力与可达出口…";
            DrawLunchWhenReady(book.View,input.Scenario,Render,error=>{
                help.Text="这次路线未算出，请重新核图。";help.ToolTip=error;
            });
        }
        return AtlasColumns(analysis,book.View,widen,62,on=>{
            full=on;
            switches.Visibility=on?Visibility.Collapsed:Visibility.Visible;
        });
    }
}
