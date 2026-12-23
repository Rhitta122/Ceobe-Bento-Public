// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using Risk=Tide.LunchCoach.ForkRisk;
using Plan=Bento.Strategy.Reconstruction;
namespace Tide;

public sealed partial class Shell
{
    static string ForkStamp(Run r,string voucher)=>string.Join("|",ChainSheet.Stamp(r,voucher),
        r.BossGoal,r.Map?.Signature(),SamiRoute.Budget(r),JsonSerializer.Serialize(r.Ending),
        JsonSerializer.Serialize(r.Garden),JsonSerializer.Serialize(r.Sarkaz),JsonSerializer.Serialize(r.SamiScouts),
        JsonSerializer.Serialize(r.Lunch),JsonSerializer.Serialize(r.Bag),r.Steps.Count);
    Button JunctionKey(Grid host,bool game,string from,Meal.Field? field=null,Meal.Slate? list=null,HopeBudget.Aim aim=default)
    {
        string key="取舍 · ";
        var entry=LunchButton("连打取舍",()=>{
            if(host.Children.Count!=1||run.Done||storyTrial!=null)return;
            var before=host.Children[0];var source=run;string sig=ForkStamp(run,lunchQuote);
            bool Same()=>ReferenceEquals(source,run)&&sig==ForkStamp(run,lunchQuote)&&storyTrial==null;
            void Set(UIElement el){host.Children.Clear();host.Children.Add(el);}
            void Close(){
                if(Same()){Set(before);return;}
                if(from=="结局")EndingsRefresh(game);else LunchRefresh(game);
            }
            Set(JunctionView(Close,Same,from,field,list,aim));
        },false,key+"打开"+from);
        entry.IsEnabled=!run.Done&&storyTrial==null;
        entry.ToolTip="按已选路线核对交付、不可逆选择和替补。试算不会改动本局。";
        return entry;
    }

    UIElement JunctionView(Action back,Func<bool> current,string from,Meal.Field? field,Meal.Slate? list,HopeBudget.Aim aim)
    {
        const string key="取舍 · ";
        var left=V();var right=V();
        var pad=new TallyPad(this,key);
        var a=Scroll(left);var b=Scroll(right);
        var h=Meal.ForkInput.From(run);
        var crew=field??Meal.Diagnose(run,Meal.Target(run));
        string title=Meal.Theme switch{6=>"回程与交付",5=>"卷内外与归队",4=>"构想与分支",_=>"密文与重构"};
        void Draw(){
            left.Children.Clear();right.Children.Clear();
            void Label(Panel p,string id,string msg,string fg,int size=13,bool bold=false){
                if(msg.Length==0)return;
                var t=WrapText(msg,size,fg,M(0,2,0,4));
                if(bold)t.FontWeight=FontWeights.Bold;
                t.Uid=key+id;p.Children.Add(t);
            }
            void Note(string id,string body,string fg,int size=13)=>Label(right,id,body,fg,size);
            Button Tap(string id,string label,bool on,Action edit){
                var k=LunchButton(label,()=>{pad.Close();if(current())edit();Draw();},on,key+id);
                k.Padding=M(9,0,9,0);return k;
            }
            void Keys(params Button[] buttons){
                var row=new WrapPanel();
                foreach(var button in buttons)row.Children.Add(button);
                right.Children.Add(row);
            }
            void Heading(string text){
                right.Children.Add(Gap(4));
                Label(right,"小标题"+text,text,Skin.Accent,15,true);
            }
            var close=LunchButton("返回"+from,back,false,key+"返回");close.Margin=M(8,0,0,0);
            left.Children.Add(Pair(H(MarginOf(Skin.Emblem(29,Skin.Accent),M(0,0,11)),Headline("连打取舍",22,Skin.Light)),close));
            if(!current()){
                Label(left,"变动","路线或编队有变化，返回后重新打开。",Amber,15);return;
            }
            var x=Meal.Fork(run,h,aim.Valid?aim.Floor(Math.Clamp(Meal.Read(run).ReserveHope,0,999)):0);
            var restart=Tap("重填","重填",false,()=>{h=Meal.ForkInput.From(run);a.ScrollToTop();b.ScrollToTop();});
            right.Children.Add(Pair(Headline(title,18,Skin.Light),restart));
            Label(left,"顺序",EndingRoute.Chain(run),Skin.Accent,14,true);
            void Entry(Meal.ForkLine item,int index){
                bool warn=item.State is Risk.Stop or Risk.Check;
                string ink=warn?Amber:Skin.Accent;
                string code=item.State switch{Risk.Stop=>"先停",Risk.Check=>"核对",Risk.Window=>"时机",Risk.Caution=>"代价",_=>"可选"};
                var body=V();
                Label(body,"标题"+index,code+"     /     "+item.Title,ink,13,true);
                Label(body,"判断"+index,item.Move,Skin.Light,index==0?17:15,true);
                Label(body,"依据"+index,item.Why,Skin.Second);
                Label(body,"备选"+index,item.Fallback,Skin.Light);
                var box=Boxed(body,index==0?Skin.Tile:Skin.Surface,0,11,M(0,6,3,3));
                box.BorderThickness=M(3,0);box.BorderBrush=C(ink);
                left.Children.Add(box);
            }
            var items=x.Sorted;
            Entry(items[0],0);
            if(!x.Current){
                Note("入口","在「结局」里点开所需分支，再点「加入路线」。各项进度仍以你的确认和实际持有为准。",Skin.Second);return;
            }
            if(field!=null&&list!=null){
                var trade=V();
                Label(trade,"券名","当前券    /    "+(field.Target?.name??"按沿途阵容"),Skin.Accent,13,true);
                string advice=aim.Goal>0?"目标没到，先核准现价再比较是否动用目标预算。":"没找到证据足够的补位。回招募页核对可用人选和实价。";
                string why="";
                if(x.AskRepairs)advice="先核实重构进度，再看招后还剩多少希望。";
                else if(x.Team is {Moving.Length:>0})advice="试派改变了可用阵容。撤回试派或核实实际名单后再看本券。";
                else if(Meal.RehearseBid(x,field,list,aim) is {} quote){
                    why=quote.Reason;
                    advice=quote.Alternative+"  ·  "+quote.Name+"  "+quote.Price+" 希望，余 "+quote.Left+"。"+quote.Fills+"。";
                    if(quote.Missing>0)advice+="按目标还差 "+quote.Missing+" 希望。若这战站得住就先留。";
                    else if(quote.Goal)advice+="按这次完成的目标重算，进阶不算多一人。";
                    else if(aim.Goal>0)advice+="留给目标的 "+quote.Floor+" 希望仍够。";
                    if(x.Repairs is {} repair&&x.Plans.Length>0){
                        var sim=Plan.Ranked(repair with{Hope=quote.Left,
                            HoldHope=quote.Floor},h.Bounds);
                        if(sim.Length>0)advice+=" 招后重构第三步改按「"+sim[0].Label(3)+"」核对。";
                    }
                    if(x.Reset&&quote.Left==0)advice+=" 这张券用完希望，点墨还会清空随身锭。";
                }else if(h.Hope==Meal.Hope(run)&&Meal.OnVoucher(run).Next.Length==0){
                    var sign=Meal.LookAhead(run,field,list,aim);
                    advice=HopeTitle(sign)+"　"+sign.Why+"。";
                }
                Label(trade,"券",advice,Skin.Light,14);
                Label(trade,"理由",why,Skin.Second,13);
                left.Children.Add(Boxed(trade,Skin.Header,0,11,M(0,6,3,3)));
            }
            if(Meal.TurnAside(x,crew) is {Length:>0} pivot){
                Label(left,"转向题","没来目标牌怎么办",Skin.Accent,13,true);
                Label(left,"转向",pivot,Skin.Light,14);
            }
            foreach(int target in x.Goals)
                if(Meal.CounterFor(x,target) is {} hint){
                    Label(left,"备战"+target,EndingBook.All[target-1].Title+"    /    "+hint.Lead,Skin.Second,14,true);
                    Label(left,"取舍"+target,hint.Detail,Skin.Light);
                    Label(left,"抓位"+target,hint.Crew,Skin.Accent);
                }
            for(int i=1;i<items.Length;i++)Entry(items[i],i);
            Label(left,"只读","仅本页试算。返回后清空，不记消费、入队或达成结局。",Skin.Dim,12);
            Note("读数","手动留 "+Math.Clamp(Meal.Read(run).ReserveGold,0,999)+" 锭"+
                (x.Hold>Meal.Read(run).ReserveGold?"，本次合计留 "+x.Hold+" 锭":"")+"　·　希望留 "+x.HoldHope+"。",Skin.Second);
            if(Meal.ChainLocked(run)){Note("已锁","撤回只能纠正记录，不能撤销游戏内选择。",Amber);return;}
            var values=new List<(string,int?,int,string,Action<int?>)>();
            void Value(string k,int? v,int width,Action<int?> apply,string empty="待核")=>values.Add((k,v,width,empty,apply));
            void Cash()=>Value("随身锭",h.Coins,4,n=>h.Coins=n);
            void Hope()=>Value("希望",h.Hope,3,n=>h.Hope=n);
            void Stage(int i){
                if(h.First==i)return;
                h.First=i;h.Out=0;h.Hope=null;h.Coins=null;h.Steps=null;h.KeepLove=false;h.LovePrice=null;
                h.CarryLimit=null;h.MustBring=null;
            }
            if(x.PaidStep==3)Note("停止","已记深度灼痕，供能已过。请直接核实当前目标生命上限与携带。",Skin.Second);
            else if(x.LateSami||x.PaidStep>0){
                Keys(Tap("未完","还没交完",h.PastRepairs==false,()=>{h.PastRepairs=false;if(h.First<=x.PaidStep)Stage(x.PaidStep+1);}),
                     Tap("完成","三步已过",h.PastRepairs==true,()=>h.PastRepairs=true));
                if(h.PastRepairs==true)Note("停止","这次不再算重构支出。手动预留和结局进度不变。",Skin.Second);
                else if(x.AskRepairs)Note("先核","进度未知时，先不列支出或试招。",Skin.Second);
            }
            if(Meal.Black){
                Value("本层行动",h.Steps,3,n=>h.Steps=n);
                Value("去店消耗",h.Out,3,n=>h.Out=n);
                Value("到出口",h.Back,3,n=>h.Back=n);
                Cash();Value("商品价格",h.Price,4,n=>h.Price=n);
            }else if(Catalog.Sui){
                Cash();Hope();
                if(x.Ink!=null&&x.Got("寅诗壶"))Value("壶的实价",h.Price,2,n=>h.Price=n,"按 30");
                if(x.Live(4)&&x.Step(4)==0)Value("当前生命",h.Life,3,n=>h.Life=n);
                if(x.Reset)Value("生命上限",h.Cap,3,n=>h.Cap=n);
                if(!Meal.SceneNow(x,5)&&x.Live(5)&&(x.Got("小磨唧")||x.Got("小磨叽"))&&x.Step(5)<3&&x.Floor==8)
                    Keys(Tap("阴影",h.Shadow?"已点阴影 · 试算":"若已点阴影",h.Shadow,()=>h.Shadow=!h.Shadow));
            }else if(Catalog.Sarkaz){
                if(x.LastCheck){
                    Heading("余路    /    核对铸钥机会");
                    Keys(Tap("只剩首领",h.LastOnly?"只剩首领 · 试算中":"若只剩首领",h.LastOnly,()=>h.LastOnly=!h.LastOnly));
                    Note("事件机会","先看能否再进不期而遇。能刷新一格，也不保证刷到孤注一掷。",Skin.Second);
                    Note("解读","还想铸钥，保留一件可用遗愿。拿去解读成其他藏品后不能再交。",Skin.Dim);
                }
                bool horn=x.Live(3)&&x.Step(3)<2&&x.Got("先知长角")&&!x.Got("时与光");
                bool travel=x.Floor<=5&&(horn||x.Live(4)&&x.Got("片瓣")&&!x.Got("阿纳萨羯磨"));
                if(Meal.MayTakeCrown(x)){
                    Heading("戴冠前    /    负荷试算");
                    Note("戴冠前","填拿到两件遗愿前的负荷和临界点，其他思绪变化另算。",Skin.Second);
                    if(!travel||h.InPlace){
                        Value("总负荷",h.Load,3,n=>h.Load=n);
                        Value("临界点",h.Limit,3,n=>h.Limit=n);
                    }
                }
                if(travel){
                    void Switch(bool inside){if(h.InPlace==inside)return;
                        h=Meal.ForkInput.From(run);h.InPlace=inside;
                        if(inside)h.Ideas=null;
                    }
                    Keys(Tap("路上","去之前",!h.InPlace,()=>Switch(false)),Tap("已到","已在选项前",h.InPlace,()=>Switch(true)));
                    Value(h.InPlace?"到达后构想":"构想",h.Ideas,3,n=>h.Ideas=n);
                    if(!h.InPlace){
                        Keys(Tap("平移","无需纵移",h.VerticalKnown&&!h.Side,()=>{h.VerticalKnown=true;h.Side=false;}),
                            Tap("纵移","需要纵移",h.VerticalKnown&&h.Side,()=>{h.VerticalKnown=true;h.Side=true;}));
                        Value("总负荷",h.Load,3,n=>h.Load=n);
                        Value("临界点",h.Limit,3,n=>h.Limit=n);
                        if(horn){
                            Keys(Tap("已刷",h.TruthOnMap?"真相已露 · 不重扣":"真相已露",h.TruthOnMap,()=>{
                                h.TruthOnMap=!h.TruthOnMap;h.Refresh=h.Ideas=h.Load=null;
                            }));
                            if(!h.TruthOnMap)Value("刷新实价",h.Refresh,1,n=>h.Refresh=n);
                        }
                    }
                }
            }else if(x.Repairs!=null){
                if(h.First==1){
                    Value("抗干扰",h.Steps,2,n=>h.Steps=n);
                    Value("途中消耗",h.Out,2,n=>h.Out=n);
                }
                if(h.First<=2)Cash();
                Hope();
                Value("生命上限",h.Cap,3,n=>h.Cap=n);
                Value("最低上限",h.MinimumLife,3,n=>h.MinimumLife=n,"选填");
                if(h.First<=2){
                    Value("携带上限",h.CarryLimit,2,n=>h.CarryLimit=n);
                    Value("必带人数",h.MustBring,2,n=>h.MustBring=n,"选填");
                }
                if(h.First==1&&!x.Repairs.Love)Value("爱的实价",h.LovePrice,3,n=>h.LovePrice=n,"选填");
            }
            if(x.Repairs is {} quoted&&h.LovePrice.HasValue&&Meal.GateCost(quoted,h.LovePrice,h.Bounds) is {} price)
                Note("试买","若单买安玛的爱    /    "+price.Advice,price.Saves?Skin.Accent:Amber);
            if(values.Count>0)right.Children.Add(pad.Fields(values.ToArray()));
            if(Meal.Black){
                Note("路费","填到店、再到出口各需几行动，已到店填 0。扣除已确认的减免，不提前借下一层行动。",Skin.Second);
                Note("钱包","随身锭只认到账余额。投资、待取款和零件估价都不抵价。",Skin.Dim,12);
            }
            if(Catalog.Sarkaz&&values.Count>0)
                Note("构想提示",h.InPlace?"填扣完路费后的实际读数。":"只试算确认过的路径。已刷先重读。待刷免单填 0，待付填 1。进格后才判事件支付。",Skin.Second);
            if(x.Ritual is {} tune){
                Heading("调谐仪式    /    试交顺序");
                if(x.Floor==6){
                    Keys(new[]{"神明","文明","光明","已结束"}.Select((s,i)=>
                        Tap("调谐"+(i+1),s,h.TuningStep==i+1,()=>{
                            if(h.TuningStep!=i+1){h.TuningStep=i+1;h.KeyConfirmed=false;}
                        })).ToArray());
                    if(h.TuningStep is 2 or 3&&x.Got("源私钥"))
                        Keys(Tap("余钥","已核仍有源私钥",h.KeyConfirmed,()=>h.KeyConfirmed=!h.KeyConfirmed));
                }
                if(tune.First<3){
                    if(x.Got("源私钥")&&tune.Missing.Length>1)
                        Keys(new[]{"按人手","保危朽","保轮换","减伤害"}.Select((s,i)=>Tap("优先"+i,s,h.Prefer==i,()=>h.Prefer=i)).ToArray());
                    for(int i=0;i<3;i++)Note("分项"+i,tune.Rows[i],i==tune.Use?Skin.Accent:i<tune.First?Skin.Dim:Skin.Light);
                    Note("私钥",tune.MustCheck?"已过的选项不再安排。若确认手里仍有私钥，再点上方核对。":
                        "点选当前步骤只作试算。每件都要实际交付，不能从道具图标推断已经削弱。",tune.MustCheck?Amber:Skin.Second,13);
                }else Note("调谐完成","不再安排交付。退回上一步可重新试算，未改背包和进度。",Skin.Second);
            }
            if(x.Repairs is {} stock){
                Heading("重构    /    从哪步开始");
                Keys(Enumerable.Range(x.PaidStep+1,3-x.PaidStep).Select(i=>Tap("阶段"+i,(i==1?"清污染":i==2?"修设施":"补供能"),h.First==i,
                    ()=>Stage(i))).ToArray());
                if(h.First>1&&x.Got("安玛的爱"))
                    Keys(Tap("仍有","核实仍有安玛的爱",h.KeepLove,()=>h.KeepLove=!h.KeepLove));
                Keys(new[]{"先少拿负面","保攻守","保编队","保上限"}.Select((s,i)=>Tap("保护"+i,s,
                    (int)h.Priority==i,()=>h.Priority=(Plan.Priority)i)).ToArray());
                Note("底线","最低上限指要保住的目标生命上限。必带人数按不能撤下的岗位填，不按已招人数或部署位。",Skin.Dim,12);

                if(x.Plans.FirstOrDefault() is {} p){
                    if(p.Losses>0){
                        var check=new List<string>();
                        if(p.B==Plan.Pay.Loss)check.Add("树痕之盔");
                        if(p.C==Plan.Pay.Loss)check.Add("无垠赠礼");
                        if(!stock.Love)check.Add("安玛的爱");
                        if(check.Count>0)Note("信物","别急着接负面。先查"+string.Join("、",check)+"是否还在。只计已核实的持有。",Amber);
                    }
                    for(int i=1;i<=3;i++){
                        var used=p.Step(i);
                        Label(right,"支付"+i,"0"+i+"    "+p.Label(i),used==Plan.Pay.Loss?Amber:used==Plan.Pay.Done?Skin.Dim:Skin.Light,14);
                    }
                    Note("底线对照",Meal.RepairAlternative(stock,h.Bounds,x.Plans),Amber);
                    Note("替代",Meal.GateSwap(stock,p),Skin.Second);
                    if(p.B==Plan.Pay.Resource&&stock.Coins is int coins)
                        Note("可花","若保这次付款，当前最多另花 "+(coins-50-x.Hold)+" 锭。",Skin.Second);
                    if(p.C==Plan.Pay.Resource&&stock.Hope is int hope)
                        Note("余望","若保供能，这次最多另用 "+(hope-20-x.HoldHope)+" 希望。",Skin.Second);
                    if(p.C==Plan.Pay.Loss)Note("生命",h.Cap is >0 and <=12?
                        "目标生命上限只有 "+h.Cap+"。−12 会触及下限，优先比较保上限方案，别拿护盾抵扣。":
                        h.Cap is >12 and <=999?"目标生命上限 "+h.Cap+" → "+(h.Cap-12)+"。当前生命与护盾另核。":
                        "减的是目标生命上限。先核上限，别按护盾或剩余生命硬接。",Amber);
                }
                Note("规则","只按手里还有的物品。改变步骤后重新核对余额。先少拿负面，再按所选偏好、已填底线比较，仍相同就留通用替代物。",Skin.Dim,12);
            }
            if(x.Team is {} team){
                Heading(Meal.Read(run).TeamOnly?"只看编队":"已招可用    /    编队另核");
                void Show(Meal.Seats s,string scope,string name){
                    string more=s.Unclear>0?"　待核 "+s.Unclear:"";
                    Label(right,"人数"+name,scope+"   "+s.Names.Length+" 人　原编队 "+s.Selected+more,Skin.Second,12);
                    Label(right,"岗位"+name,s.Summary,s.Gaps.Length>0?Amber:Skin.Light,14,true);
                }
                if(team.Title!="来去处")Show(team.Current,"途中","当前");
                Show(team.Next,team.Title,"下战");
                if(team.Return is {} backAgain){
                    Show(backAgain,"来去处 · 复核","回归");
                    var restored=backAgain.Names.Except(team.Next.Names).ToArray();
                    if(restored.Length>0)Note("重选","相对上一战可重选　"+string.Join("、",restored.Take(6))+
                        (restored.Length>6?" 等 "+restored.Length+" 人":"")+"。",Skin.Second);
                }
                if(team.Candidates.Length>0){
                    Note("试算",Catalog.Sui?"试送一人入卷，再点可取消。":"试派一人去树源，再点可取消。",Skin.Accent);
                    Keys(team.Candidates.Select(n=>Tap("派"+n,n,team.Moving==n,()=>h.Send=h.Send==n?"":n)).ToArray());
                }
                Note("范围","同战一人只占一个核对位。未指定技能只计稳定职责，没核出的岗位不等于一定打不过。另看费用、输出与技能时机。",Skin.Dim,12);
            }else if(!Meal.Black&&!Catalog.Sami){
                Note("边界","只按已记背包和路线。未见的资源、候选和下一战人手不能直接计入。",Skin.Second);
            }
            if(Catalog.Sami&&x.Floor==7&&x.Repairs==null&&!x.AskRepairs)
                Note("末战","同样面对末战，携带名额和生命上限可能不同。先看实际持有的负面效果，再定最后一张券。",Skin.Second);
            if(Catalog.Sami&&x.Repairs==null&&x.Floor!=7)
                Note("边界","组合宣告后重看实际地图。复核右侧命运、竖线和余额后再走。四线可加入重构预算。",Skin.Second);
        }
        pad.Repaint=Draw;Draw();
        return LunchBlock(a,b,53);
    }
}
