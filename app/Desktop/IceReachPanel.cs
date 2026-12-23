using static Tide.V2;
using BG=Tide.BossGuide;
using I=Tide.IceIntel;
namespace Tide;
public sealed partial class Shell{
    Action ReachPanel(StackPanel panel,IceReach.Study s,IceRouteView view,Action redraw){
        var actorHost=new Border();var role=WrapText("",12,Sub);var charge=WrapText("",12,Mint);
        var location=WrapText("",12,Sub);var tip=WrapText("",13,Amber);
        var details=V();var partner=WrapText("",12,Mint,M(0,4));
        var pickup=WrapText("",12,Mint,M(0,3));
        string feedback="";
        Button? pointButton=null;
        IceThreat.Field? context=null;int choice=0,count=0;
        var transit=Pill("定位途经",()=>{
            if(s.Passage.FirstOrDefault() is not {} move||s.Motion.Playing||s.Motion.Length<=0)return;
            s.Motion.Scrub((move.end-.00001)/s.Motion.Length);
            feedback="";redraw();
        },false,true,27,7);
        transit.ToolTip="移到预览路径进入当前射程的首个途经格。不会改动游戏或自动计算攻击次数。";
        var unitList=s.Choices(run);
        if(s.Unit==null&&unitList.Length>0)s.Select(run,unitList[0]);
        var levels=new[]{"1 级","2 级","3 级","4 级","5 级","6 级","7 级","专一","专二","专三"};
        void Inspect(){
            charge!.Text=s.SkillLabel+(s.MedicInfo==""?"":"\n"+s.MedicInfo)+(s.PhaseNote==""||s.Hand!=null?"":"\n"+s.PhaseNote);
            if(context!=view.Exposure.Profile||s.Here!=null&&IcePlacement.Blocked(s)!="")s.Unpin();
            if(pointButton!=null){
                string reason=IcePlacement.Blocked(s);
                pointButton.IsEnabled=reason=="";
                pointButton.ToolTip=reason!=""?reason:"只找覆盖当前格心的站位。先避开可比的范围，再看连续来路和后两次停留。再点可换位。";
                if(pointButton.Content is TextBlock t)t.Text=s.Here==null?"试当前格":count>1?"换个站位":"仅此一格";
            }
            string active=s.Here is {} aligned&&s.SelectedCell is {} goal?
                aligned.Describe(goal,choice+1,count)+(s.Motion.HasAir?" 另核能否对空。":" 另核占用与索敌。"):s.CoverageText;
            location!.Text=feedback.Length>0?feedback:active;
            tip!.Text=s.Advice;
            pickup.Text=s.Next?.Compare(s)??"";
            partner!.Text=s.Second.Caption;
            partner.Foreground=C(s.Second.Fire?Amber:Mint);
            transit.Visibility=s.Passage.Length>0?Visibility.Visible:Visibility.Collapsed;
            if(s.Unit!=null)role!.Text=(s.UnknownRank?"精英待核，暂按未精英":BG.Levels[s.Rank])+"  ·  "+(s.Unit.tile=="RANGED"?"高台":"地面")+"  ·  "+(s.Action==null?"基础范围":s.Action.note==""?"格位范围":s.Action.note);
            else role!.Text="暂无已确认名单。可到本局打法里登记已招干员。";
        }
        void Changed(){feedback="";Inspect();view.InvalidateVisual();view.AfterAim?.Invoke();}
        int[]? tree=null;
        view.OnTile=cell=>{
            tree=null;
            if(s.Second.Picking){
                if(s.Second.At(cell)){Entries();Changed();return;}
                feedback=s.Motion.Playing?"先暂停预览。":"该格不符合条件，未移动本体。"+s.Second.Prompt;
                Inspect();return;
            }
            if(s.Stage.Terrain.Tree(cell)&&!s.Cleared(cell)&&!s.Stage.Banned(cell)){
                tree=cell;
                feedback="请先对照游戏确认 "+I.Cell(cell)+" 的积雪银凇已清除。";
                Entries();Inspect();return;
            }
            if(s.Stage.Terrain.trees!=null)Entries();
            if(s.Unit==null){feedback="先选择本局已确认的干员。";Inspect();return;}
            if(!s.Place(cell)){feedback="当前格不可部署此干员，已保留原位置。";Inspect();return;}
            Entries();
            Changed();
        };
        void Entries(){
            details.Children.Clear();
            if(s.Stage.Terrain.trees!=null){
                var buttons=new WrapPanel();
                if(tree is int[] point){
                    buttons.Children.Add(Pill("已清除 "+I.Cell(point),()=>{
                        if(s.Motion.Playing){feedback="请先暂停预览。";Inspect();return;}
                        if(!s.ConfirmTree(point))return;
                        tree=null;Entries();Changed();
                        feedback=I.Cell(point)+" 标记已清除。再点该格试放或自动试找。";Inspect();
                    },false,true,26,6));
                }
                if(s.ClearedCount>0)buttons.Children.Add(Pill("恢复积雪 "+s.ClearedCount,()=>{
                    s.ResetTrees();tree=null;Entries();Changed();
                },false,true,26,6));
                details.Children.Add(buttons);
                details.Children.Add(WrapText("◇ 积雪银凇。点格核对清障，✓ 只在这次站位试算中有效。",12,Sub,M(0,3)));
            }
            if(s.Motion.Giant)details.Children.Add(WrapText(s.Motion.BodyHint,12,Sub,M(0,4)));
            if(s.Motion.Foe.Blink){
                var a=new[]{"阶段待核","首阶段","重生中","重生后"};
                var phase=Pick(a[(s.SentinelPhase??-1)+1],a,i=>{s.SentinelPhase=i==0?null:i-1;s.Facility=IceReach.Device.Unknown;s.ClearClock();s.Attacking=false;Entries();Changed();},103);
                var choices=new WrapPanel();choices.Children.Add(phase);
                choices.Children.Add(Pill("正攻击",()=>{s.Attacking=!s.Attacking;s.ClearClock();Entries();Changed();},s.Attacking,true,29,7));
                choices.Children.Add(Pick(IceReach.DeviceOptions[(int)s.Facility],IceReach.DeviceOptions,i=>{
                    s.Facility=(IceReach.Device)i;s.Remaining=null;Entries();Changed();
                },110));
                details.Children.Add(choices);
                details.Children.Add(WrapText(s.DeviceText,12,s.Open?Mint:Sub,M(0,4)));
            }else if(s.Motion.Foe.id=="enemy_2055_smlead"){
                var phase=new[]{"状态待核","已确认正常","冲刺 · 跨 1 档","冲刺 · 跨 2 档","冲刺 · 跨 3 档"};
                details.Children.Add(Pick(phase[(s.WoodPhase??-1)+1],phase,i=>{s.WoodPhase=i==0?null:i-1;s.ClearClock();Entries();Changed();},167));
            }
            if(s.Unit!=null){
                var hand=Pill(s.Hand==null?"在手牌   /   试算落地":"退出试算   /   核实已落地",()=>{
                    if(s.Motion.Playing){feedback="先暂停预览，再填写当前手牌。";Inspect();return;}
                    s.ToggleHand();Entries();Changed();
                },s.Hand!=null,true,26,8);
                details.Children.Add(MarginOf(hand,M(0,6)));
            }
            if(s.Second.Supported&&s.Hand==null){
                var helper=s.Second;
                var entries=new WrapPanel();
                var pick=Pill(helper.Picker,()=>{
                    if(s.Motion.Playing){feedback="先暂停预览。";Inspect();return;}
                    view.Exposure.Clear();helper.Picking=!helper.Picking;tree=null;Entries();Changed();
                },helper.Picking,true,28,7);
                pick.IsEnabled=s.Tile!=null;entries.Children.Add(pick);
                if(helper.Cell!=null){
                    entries.Children.Add(Pill("移除"+helper.Kind,()=>{helper.Clear();Entries();Changed();},false,true,27,6));
                    entries.Children.Add(Pill("查看途经格",()=>{
                        if(s.Motion.Playing){feedback="先暂停预览。";Inspect();return;}
                        var leg=s.Motion.Passage(helper.Zone()).FirstOrDefault();
                        if(leg==null){feedback="后续可见路线没有连续通过这片区域的地面步骤。";Inspect();return;}
                        s.Motion.LocateTravel(leg.to);feedback="";redraw();
                    },false,true,27,6));
                }
                details.Children.Add(entries);details.Children.Add(partner);
                string message=helper.Fire?"蓝格选友方。橙格按静止载体和格心距离示意，不判命中。":"蓝格为本体，绿框为独立索敌。先核沙地兽当前费用、冷却和落点。";
                details.Children.Add(WrapText(message,11,Muted,M(0,2)));
            }
            var budget=new WrapPanel();
                void Quote(string title,string code,int? number,int cap,Action<int?> set){
                    var value=Input(number?.ToString()??"",title+"，未知留空");
                    value.Name=(s.Hand==null?"Next":"Drop")+code;
                    value.Width=69;value.MaxLength=cap>99?3:2;value.Height=28;value.MinHeight=28;value.Padding=M(6,2);
                    value.TextChanged+=(_,_)=>{
                        int? x=IceShop.Read(value.Text);
                        if(x>cap)x=null;
                        value.BorderBrush=C(x!=null||value.Text.Trim()==""?Line:Red);
                        set(x);Changed();
                    };
                    budget.Children.Add(MarginOf(V(T(title,11,Sub),value),M(0,0,5,4)));
                }
            if(s.Hand is {} drop){
                Quote("现有费用","Money",drop.Money,999,n=>drop.Money=n);
                Quote("手牌标价","Price",drop.Price,999,n=>drop.Price=n);
                if(!drop.Exempt)Quote("剩余部署位","Slots",drop.Free,99,n=>drop.Free=n);
                details.Children.Add(MarginOf(budget,M(0,6)));
                details.Children.Add(Pill(drop.Exempt?"已核实不占位   /   恢复":"这次确认不占部署位",()=>{
                    drop.Exempt=!drop.Exempt;drop.Free=null;Entries();Changed();
                },drop.Exempt,true,25,7));
                details.Children.Add(WrapText("仅试算当前手牌。切换干员、开始播放或换路线点就清空。",11,Sub,M(0,4)));
            }else if(s.Action!=null){
                var inputs=new WrapPanel{MaxWidth=292,HorizontalAlignment=HorizontalAlignment.Left};
                void Manual(string code,string label,double? old,double max,Action<double?> set){
                    var t=Input(old?.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture)??"",label+"，未知留空");
                    t.Name="Timing"+code;t.Width=105;t.MaxLength=7;t.Height=28;t.MinHeight=28;t.Padding=M(6,2);
                    t.TextChanged+=(_,_)=>{
                        string raw=t.Text.Trim().Replace('。','.').Replace('．','.');
                        bool parsed=double.TryParse(raw,System.Globalization.NumberStyles.AllowDecimalPoint,System.Globalization.CultureInfo.InvariantCulture,out var v)&&v>=0&&v<=max&&double.IsFinite(v);
                        set(parsed?v:null);
                        t.BorderBrush=C(t.Text.Trim()==""||parsed&&!(code=="Sp"&&s.OverCap)?Line:Red);
                        Changed();
                    };
                    inputs.Children.Add(MarginOf(V(T(label,11,Muted),t),M(0,0,7,3)));
                }
                bool manual=!s.Utility&&s.Action.type=="MANUAL"&&s.TargetLimitation==""&&!s.Action.note.StartsWith("位移");
                Manual("Sp",s.Action.Stocks(s.Level)>1?"总技力 · 含已存":"当前技力",s.Current,999,value=>s.Current=value);
                if(manual){
                    if(s.RateAllowed)Manual("Rate","实测回复 · 点/秒",s.Rate,IceTiming.MaxRate,value=>s.Rate=value);
                    if(!s.RateAllowed)inputs.Children.Add(WrapText("非自动回复\n只核对就绪",11,Muted,M(2,6)));
                    Manual("Lead","开技至首击 · 秒",s.Lead,120,value=>s.Lead=value);
                    Manual("Left","可打余量 · 秒",s.Remaining,600,value=>s.Remaining=value);
                }
                details.Children.Add(MarginOf(inputs,M(0,7)));
                string rule=manual?"按游戏秒。首击含起手和弹道，余量从现在算，仅填射程内可受伤的时间。"+
                    (s.RateAllowed?"未在攒技或回速不稳时留空。":""):"按本局实际读数填写，未知留空。";
                details.Children.Add(WrapText(rule,11,Muted,M(0,2)));
                if(s.Action.economy?.Valid(s.Level)==true){
                    details.Children.Add(MarginOf(Pill(s.Next==null?"回费能否接下一手":"收起回费试算",()=>{
                        if(s.Motion.Playing){feedback="先暂停预览，再对照费用。";Inspect();return;}
                        s.Next=s.Next==null?new IceEconomy.Hand():null;Entries();Changed();
                    },s.Next!=null,true,27,7),M(0,5)));
                    if(s.Next is {} hand){
                        Quote("现有费用","Money",hand.Money,999,n=>hand.Money=n);
                        Quote("下一手标价","Price",hand.Price,999,n=>hand.Price=n);
                        Quote("剩余部署位","Slots",hand.Free,99,n=>hand.Free=n);
                        details.Children.Add(MarginOf(budget,M(0,5)));details.Children.Add(pickup);
                        details.Children.Add(WrapText("假设本干员已部署，从下一次完整技能起算。未计自然回费。",11,Muted,M(0,2)));
                    }
                }
            }
        }
        void Actors(){
            pointButton=null;var root=V();actorHost.Child=root;
            var statusLine=new WrapPanel();
            statusLine.Children.Add(Pill("本局已招",()=>{s.Team=false;s.Select(run,null);Actors();Changed();},!s.Team,true,27,8));
            if(run.Team.Count>0)statusLine.Children.Add(Pill("当前编队",()=>{s.Team=true;s.Select(run,null);Actors();Changed();},s.Team,true,27,8));
            root.Children.Add(MarginOf(statusLine,M(0,0,0,6)));
            var units=s.Choices(run);
            if(s.Unit==null&&units.Length>0)s.Select(run,units[0]);
            if(s.Unit!=null){
                var hero=s.Unit;
                var who=Pick(hero.name,units,i=>{s.Select(run,units[i]);Actors();Changed();});
                var directions=Pick(IceReach.Faces[s.Direction],IceReach.Faces,i=>{s.Direction=i;Actors();Changed();},81);
                root.Children.Add(Pair(who,directions));
                var opts=hero.Allowed(s.Rank);
                if(opts.Length>0){
                    string Label(IceReach.Skill skill)=>"S"+skill.slot+"  "+skill.name;
                    var skill=Pick(s.Action==null?"基础范围":Label(s.Action),opts.Select(Label).Prepend("基础范围"),i=>{s.Pick(i==0?null:opts[i-1]);Actors();Changed();});
                    if(s.Action==null)root.Children.Add(skill);
                    else{
                        var choose=Pick(levels[s.Level-1],levels.Take(hero.Cap(s.Rank,s.Action)),i=>{s.Level=i+1;s.Next=null;s.ClearClock();s.Unpin();Actors();Changed();},81);
                        root.Children.Add(Pair(skill,choose));
                    }
                }
                var suggest=Pill("试找位置",()=>{
                    if(s.Suggest()){Actors();Changed();}else{feedback="未找到覆盖后续参考点的合适格位。";Inspect();}
                },false,true,29,8);
                suggest.IsEnabled=s.TargetLimitation=="";
                if(!suggest.IsEnabled)suggest.ToolTip=s.TargetLimitation;
                pointButton=Pill("试当前格",()=>{
                    var here=IcePlacement.At(s,view.Exposure.Profile);
                    if(here.Length==0){feedback="本格没有找到合适的可部署位置。已保留原位。";Inspect();return;}
                    int previous=s.Here==null?-1:Array.FindIndex(here,v=>v.Id==s.Here.Id&&v.Face==s.Here.Face);
                    int index=(previous+1)%here.Length;
                    if(!s.Pin(here[index])){feedback="当前位置有变化，请重新核对。";Inspect();return;}
                    view.Exposure.Clear();
                    if(!view.Exposure.Enabled&&IcePlacement.Compare(view.Exposure.Profile))view.Exposure.Switch();
                    context=view.Exposure.Profile;count=here.Length;choice=index;
                    tree=null;Actors();Changed();
                },false,true,29,8);
                var clear=Pill("清除落位",()=>{s.Tile=null;s.Second.Clear();Entries();Changed();},false,true,29,8);
                var actions=new WrapPanel();
                actions.Children.Add(suggest);actions.Children.Add(pointButton);actions.Children.Add(clear);
                root.Children.Add(MarginOf(actions,M(0,5)));
            }
            Entries();
        }
        panel.Children.Add(actorHost);panel.Children.Add(role);panel.Children.Add(MarginOf(location,M(0,4)));panel.Children.Add(transit);panel.Children.Add(MarginOf(charge,M(0,3)));
        panel.Children.Add(MarginOf(details,M(0,7)));panel.Children.Add(MarginOf(tip,M(0,6)));
        view.BeforeAim=()=>{if(s.Second.Picking){s.Second.Picking=false;Entries();}tree=null;feedback="";};
        s.Unpin();Actors();Inspect();return ()=>{if(s.Realign()){feedback="";Entries();}Inspect();};
    }
}
