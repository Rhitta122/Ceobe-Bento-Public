using I=Tide.IceIntel;
namespace Tide;

// Exercise the real route objects and WPF elements on the UI thread using isolated storage.
// The pilot pair is validated first. This sweep never drives, focuses, or captures another app.
public sealed partial class Shell {
    static IEnumerable<T> Desc<T>(DependencyObject tree)where T:DependencyObject{
        if(tree is T t)yield return t;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(tree);i++)
            foreach(var x in Desc<T>(VisualTreeHelper.GetChild(tree,i)))yield return x;
    }
    void IceAllTest(Action<bool,string> test,Action<UIElement,string,int,int> render,string root){
        test(SameFloor.Set is {relations.Length:3,confirmed.Length:3},"同层 · 分别核对图标及文字均可读的完整楼层");
        foreach(int floor in new[]{2,3,4,5}){
            var view=SamiCoachChecks.Fixture();view.floor=floor;
            var earlier=SamiCoachChecks.Fixture();earlier.floor=floor;
            var seen=new[]{earlier};earlier.time=view.time.AddSeconds(-1);
            string Watch(int difficulty=15)=>SameFloor.Watch(view,seen,difficulty);
            string want=floor is 3 or 5?KeyNodes.Lost:KeyNodes.Scout;
            earlier.nodes[0].type="不期而遇";
            test(Watch()==""&&SameFloor.Watch(view,Array.Empty<Board>(),15)=="",floor+" 层 · 入口与未见情况保持未知");
            earlier.nodes[1].type="不期而遇";
            test(Watch().Contains(KeyNodes.Tree)&&Watch(14)==""&&Watch(-1)=="",floor+" 层 · 仅 N15 的内列不期");
            earlier.nodes[1].type=KeyNodes.Tree;
            test(Watch().Contains(want)&&Watch().Contains("位置未定"),floor+" 层 · 先行和失与得分楼层");
            var session=new Run{Id=2026,Difficulty=15,Floor=floor};session.Take(earlier);
            string original=JsonSerializer.Serialize(view);
            var res=SamiMemory.Analyze(session,view,Array.Empty<Run>(),true);
            test(res.Watch==Watch()&&res.Hints.Values.All(h=>h.Total==0)&&original==JsonSerializer.Serialize(view),floor+" 层 · 不增加历史票，不改标签");
            earlier.time=view.time.AddSeconds(-.99);test(Watch()=="",floor+" 层 · 同帧与不足一秒不提示");
            earlier.time=view.time.AddSeconds(-1.5);
            view.nodes[4].type=want;test(Watch()=="",floor+" 层 · 已展示的不再提醒");
            view.nodes[4].type="凶戾的预感";earlier.nodes[1].type=want;test(Watch()=="",floor+" 层 · 不能倒推树篱");
            earlier.nodes[1].type=KeyNodes.Tree;earlier.rewrite=true;test(Watch()=="",floor+" 层 · 排除密文改写");
            earlier.rewrite=false;earlier.inferred.Add(new[]{0,1});test(Watch()=="",floor+" 层 · 推测边不作为中间列证据");
            earlier.inferred.Clear();earlier.nodes[0].manual=true;test(Watch()=="",floor+" 层 · 排除手选与导入");
        }
        IceChangeTest.RunChecks(test);
        IceChangeReplay.Verify(root,test);
        var source=I.All;
        string before=JsonSerializer.Serialize(run);
        int entries=0,schedules=0,calls=0,conditions=0,empty=0,disappear=0,hidden=0,absolute=0,checks=0;
        var paths=new HashSet<(string,bool,int)>();
        var portals=new HashSet<(string,bool,int)>();
        var evidence=new List<object>();
        void Arrange(UIElement node,int w=934,int h=570){
            node.Measure(new Size(w,h));node.Arrange(new Rect(0,0,w,h));node.UpdateLayout();
        }
        void Press(UIElement node,string caption){
            var b=Desc<Button>(node).FirstOrDefault(x=>x.Content is TextBlock t&&t.Text.StartsWith(caption)&&x.IsEnabled);
            if(b==null)throw new InvalidOperationException("无此操作 "+caption);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        {
            var library=IceLessons.Library!;
            test(library is {cards.Length:8,critics.Length:2}&&library.cards.SelectMany(b=>b.clips).Distinct().Count()==20,
                "跨作者 · 8 条案例与 20 个不同观察，复用同一时码");
            var entry0=library.cards.First();
            var malformed=entry0 with{clips=new[]{entry0.clips.First() with{bv="../invalid"}}};
            test(!IceLessons.Accept(library with{cards=library.cards.Skip(1).Prepend(malformed).ToArray()})&&
                !IceLessons.Accept(library with{critics=new[]{library.critics[0],library.critics[0]}}),"跨作者 · 限制检索到的原作与 UID");
            var story=new Run{Difficulty=15,Floor=5,GoldOverride=3,BossGoal=I.Wood};
            story.HudStats["希望"]="0";
            var goal=BossGuide.Resolve(story)!;
            var plan=BossGuide.Build(story,goal);
            var one=library.cards.Single(t=>t.id=="bank");var two=library.cards.Single(t=>t.id=="two");
            test(IceLessons.Decision(one,story,false).Contains("差 1 锭")&&IceLessons.Decision(two,story,false).Contains("差 3 锭")&&
                !IceLessons.Decision(one,story,true).Contains("还差"),"跨作者 · 买券和提款价格只按场景试算");
            story.GoldOverride=null;
            test(IceLessons.Decision(two,story,false).Contains("待核")&&IceLessons.Decision(entry0,story,true).Contains("竖移需实线"),"跨作者 · 未知金锭与不可达分路");
            var offer=new BossGuide.Ticket("圣聆初雪",Price:6);
            BossGuide.Pick? PickSnow(BossGuide.Ticket card,string job="术师")=>BossGuide.RankTicket(story,plan,job,0,new[]{card}).SingleOrDefault();
            var unpaid=PickSnow(offer)!;
            test(!unpaid.Enough&&IceLessons.Guidance(unpaid,plan,true).Contains("希望不足")&&PickSnow(offer,"辅助")==null,
                "抓位 · 只看当前职业，付不起时不计入下一关");
            story.HudStats["希望"]="6";
            var first=PickSnow(offer)!;var direct=PickSnow(offer with{Direct=true})!;
            test(first.Enough&&first.Skill.slot==2&&IceLessons.Guidance(first,plan,true).Contains("52 秒")&&
                !IceLessons.Guidance(first,plan,true).Contains("专三")&&IceLessons.Guidance(first,plan,false)=="","抓位 · 精一不借用专三，无券不扩写个例");
            test(direct.Enough&&direct.Skill.slot==3&&IceLessons.Guidance(direct,plan,true).Contains("专一 17 秒")&&
                IceLessons.Guidance(direct,plan,true).Contains("当刻"),"抓位 · 木裂直升能使用精二技能，诱导只判启动");
            var lesson=DecisionPanel(false,3);Arrange(lesson,782,440);
            test(Desc<TextBlock>(lesson).Any(v=>v.Text.Contains("第三格从首次")),"跨作者 · 初见和变更分开");
            Press(lesson,"路不通");Arrange(lesson,782,440);
            test(Desc<TextBlock>(lesson).Any(v=>v.Text.Contains("划掉"))&&!Desc<TextBlock>(lesson).Any(v=>v.Text.Contains("直达目标的入口")),"跨作者 · 改为不可达撤下选择");
            Press(lesson,"05");Arrange(lesson,782,440);
            test(Desc<TextBlock>(lesson).Any(v=>v.Text.Contains("不期而遇随后"))&&Desc<TextBlock>(lesson).Any(v=>v.Text.Contains("赭青Hozonri")),"跨作者 · 原生与密文行商，关联原时码");
            render(lesson,"lab-cross",782,440);
            var sand=source.stages["ro3_b_7"];
            var eternal=source.stages[I.Eternal];
            foreach(var duel in new[]{sand,eternal}){
                var royal=duel.Main.Where(q=>q.rank=="BOSS").ToArray();
                test(royal.Length==2&&IceTotals.Solve(duel,false).Counts==(duel==sand?"52":"67"),duel.name+" · 两王同图，编组和数量分开");
                foreach(var leader in royal){
                    bool red=leader.id=="enemy_2057_smkght";
                    var spawn=leader.schedule.Single(q=>!q.Optional);
                    var motion=new IceMotion(duel,leader,spawn);
                    var paired=motion.Stops.Where(v=>!v.hidden&&v.seconds==3).Select(v=>v.Cell);
                    test(spawn.route==(red?2:4)&&motion.Stops.Count==21&&
                        motion.Stops.Count(v=>v.hidden&&Math.Abs(v.seconds-.1)<.00001)==10&&
                        paired.SequenceEqual(Enumerable.Range(0,5).SelectMany(n=>red?new[]{"E2","D2"}:new[]{"D12","E12"}))&&
                        motion.Stops.Last() is {hidden:false,seconds:10} last&&last.Cell==(red?"G6":"G8")&&I.Cell(motion.Route.end)=="G7",
                        duel.name+" · "+leader.name+" 的十轮通道与末段，消失期间不算输出窗口");
                }
            }
            var variant=Practice(eternal,false,2);Arrange(variant);
            test(Desc<TextBlock>(variant).Any(v=>v.Text.Contains("67/67"))&&!Desc<TextBlock>(variant).Any(v=>v.Text.Contains("52/52")),
                "迈入永恒 · 两王共用路线，数量按变体配置");
            render(variant,"lab-eternal",934,570);
            {
                var carry=new Run{Roster=new(){"空弦","刻俄柏","安赛尔","史尔特尔","娜仁图亚"},Elite=new(){["空弦"]=1,["刻俄柏"]=1,["安赛尔"]=1,["史尔特尔"]=2,["娜仁图亚"]=2}};
                IceMotion King(I.StageData stage,int idx){
                    var who=stage.Main.Single(t=>t.rank=="BOSS"&&t.schedule.Any(e=>e.route==idx));
                    return new(stage,who,who.schedule.Single(e=>e.route==idx));
                }
                var gold=King(sand,4);var red=King(eternal,2);
                var arch=IcePosition.Samples.Single(t=>t.N==46);
                test(arch.Try(sand,gold,carry)==null&&arch.Try(eternal,red)==null,"空弦 · 精一与另一变体不能套用战例");
                carry.Elite["空弦"]=2;
                var pos=arch.Try(sand,gold,carry)!;
                test(pos.Action?.slot==3&&pos.Forward==1&&pos.Data?.need==34&&pos.Data.duration==20&&pos.Coverage().Count==15&&
                    pos.Covers(new[]{3,11})&&!pos.Covers(new[]{4,11})&&!pos.Covers(new[]{3,12})&&pos.ToReady==null,
                    "空弦 · C8 朝右三技能覆盖 D12，不能碰到 E12 或 D13");
                pos.Current=16;
                test(pos.ToReady==null&&pos.Advice.Contains("攻击")&&pos.Action!.At(10).need==30,"空弦 · 攻击回复不按墙钟算");
                pos.Pick(pos.Unit!.skills[1]);pos.Current=24;
                test(pos.MaxSp==24&&pos.ToReady==0&&!pos.RateAllowed,"空弦 · 二技能 7 级可储存两次，攻击回复不填回速");
                pos.Level=9;pos.Current=30;
                test(pos.MaxSp==30&&pos.ToReady==0,"空弦 · 二技能专二上限随三次储存调整");
                pos.Current=30.1;test(pos.OverCap&&pos.ToReady==null,"高于三次储存上限，拒绝就绪判断");
                pos.Pick(null);
                test(!pos.Covers(new[]{3,11})&&pos.Coverage().Count==12&&pos.Covers(new[]{3,10}),"空弦 · 基础范围最远到 D11");
                pos.Select(carry,"安赛尔",1);pos.Level=3;test(pos.Forward==1,"安赛尔 · 3 级前伸一格");
                pos.Level=4;test(pos.Forward==2&&pos.Coverage(new[]{2,7}).Contains((3,12))&&!pos.Suggest(),"安赛尔 · 4 级前伸两格，仅治疗范围");
                pos.Select(carry,"史尔特尔",3);test(pos.Forward==2&&pos.Coverage(new[]{5,5},1).SetEquals(new[]{(5,5),(6,5),(7,5),(8,5)}),"史尔特尔 · 朝上延伸并保留本格");
                pos.Select(carry,"娜仁图亚",1);
                var ring=pos.Coverage(new[]{4,6},2);
                test(pos.Forward==-1&&ring.Count==12&&ring.Contains((4,7))&&ring.Contains((4,4))&&!ring.Contains((4,3)),"娜仁图亚 · 朝左缩短一格，保留背后射程");
                var cerb=IcePosition.Samples.Where(t=>t.N==45).ToArray();
                var ca=cerb.First().Try(eternal,red,carry)!;
                test(I.Cell(ca.Tile!)=="F5"&&ca.Direction==3&&ca.PassText=="E4 → E6"&&!ca.Covers(new[]{4,1})&&ca.Advice.Contains("经过 E4 → E6"),
                    "刻俄柏 · E2 停留不覆盖，后续途经进范围");
                test(!new IceBookmark(eternal,red.Foe,red.Spawn,2).Located&&new IceBookmark(eternal,red.Foe,red.Spawn,1).Located,
                    "路线钉选 · 途经不能把下一次停留标为已定位");
                ca.Current=14;ca.Remaining=4;
                test(red.LocateTravel(new[]{4,3})&&red.Summary.Contains("途经 E4")&&ca.Realign()&&ca.Current==null&&ca.Remaining==null,
                    "刻俄柏 · 定位经过格，不保留旧读数");
                ca.Current=ca.Data!.need;ca.Remaining=3;ca.Lead=.7;
                test(ca.SelectedCell is {} spot&&I.Cell(spot)=="E4"&&ca.Advice.Contains("2.3 秒余量")&&!ca.Covers(new[]{3,1}),
                    "途经 E4 可打，下一次 D2 停留不在范围。两者不能互换");
                red.Seek(1);
                test(ca.SelectedCell==null&&ca.Advice.Contains("偏移")&&!ca.Advice.Contains("秒余量"),"E2 格内固定偏移时不按格心承诺在射程内");
                red.LocateTravel(new[]{4,3});
                ca.Current=17;
                test(red.LocateTravel(new[]{4,4})&&ca.Realign()&&ca.Current==null&&red.Summary.Contains("途经 E5"),
                    "刻俄柏 · 同一条移动指令内换格也清除技力");
                test(red.LocateTravel(new[]{4,4})&&red.Order==14,"刻俄柏 · 途经同格循环定位");
                red.Seek(4);test(ca.Passage.Length==0&&ca.SelectedCell==null,"通道 · 消失中不提示路径覆盖");
                red.Seek(5);test(ca.PassText=="D4 → D6","通道 · 重现后另算首段，不连接 E6 和 D1");
                var sentinel=source.stages[I.Sentinel];
                var flash=new IceMotion(sentinel,sentinel.Primary,sentinel.Primary.schedule.Single());
                test(!flash.LocateTravel(new[]{7,8})&&!flash.Legs.Any(flash.Footstep),"克雷松 · 闪现跨过的格子不计途经");
                var later=cerb.Last().Try(eternal,King(eternal,4),carry)!;
                test(cerb.Last().Proposed&&later.PassText=="D10 → D8"&&later.PhaseNote.Contains("防御力最高"),"刻俄柏 · 右侧朝向仅作假设，另核目标");
                var show=Practice(eternal,false,3);Arrange(show);
                if(Desc<TextBlock>(show).Any(t=>t.Text=="看刻俄柏换位")){Press(show,"看刻俄柏换位");Arrange(show);}
                Press(show,"试摆 刻俄柏  F5");Arrange(show);
                test(Desc<IceRouteView>(show).Single().Study?.PassText=="E4 → E6","迈入永恒 · 实录左上高台覆盖路段");
                render(show,"lab-left-pass",934,570);
                Press(show,"试摆 刻俄柏  F9");Arrange(show);
                test(Desc<TextBlock>(show).Any(t=>t.Text.Contains("朝向待核")),"迈入永恒 · 右侧方向提示");
                IceRouteView Panel(UIElement root)=>Desc<IceRouteView>(root).Single();
                test(Panel(show).Clock.Spawn.route==4&&Panel(show).Study?.PassText=="D10 → D8"&&cerb.Last().Try(eternal,red)==null,"迈入永恒 · 试摆右侧时改看历法之王");
                Press(show,"途经 D10");Arrange(show);
                test(Panel(show).Clock.Summary.StartsWith("途经 D10")&&!Panel(show).Clock.Playing,"迈入永恒 · 右侧首个途经格");
                render(show,"lab-right-pass",934,570);
                Press(show,"试摆 刻俄柏  F5");Arrange(show);
                Press(show,"至 E6");Arrange(show);
                test(Panel(show).Clock.Spawn.route==2&&Panel(show).Clock.Summary.StartsWith("途经 E6"),"迈入永恒 · 换回左路并停在首段末格");
                Press(show,"看初雪和灵知");Arrange(show);
                Press(show,"试摆 圣聆初雪  C5");Arrange(show);
                var north=Panel(show).Study!;
                test(north.Direction==2&&north.Action?.id=="skchr_sbell2_3"&&north.Data is {initial:35,need:53,duration:35}&&
                    north.Covers(new[]{4,3})&&north.Covers(new[]{4,5})&&!north.Covers(new[]{4,1})&&north.PhaseNote.Contains("诱导"),
                    "迈入永恒 · 初次试摆 C5 不能触及 E2");
                test(Desc<TextBlock>(show).Any(t=>t.Text.Contains("21费余1"))&&!Desc<TextBlock>(show).Any(t=>t.Text.Contains("左上高台出现血条")),
                    "迈入永恒 · 战例的费用和方向不能跨录像串用");
                Press(show,"试摆 灵知  F4");Arrange(show);
                var upper=Panel(show).Study!;
                test(upper.Direction==3&&upper.Action?.id=="skchr_gnosis_3"&&upper.PhaseNote.Contains("免疫冻结")
                    &&upper.Covers(new[]{4,3})&&upper.Covers(new[]{4,5}),"迈入永恒 · 灵知从 F4 向下与初雪重合，目标免疫冻结");
                Press(show,"试摆 圣聆初雪  F10");Arrange(show);
                Press(show,"E12 范围内");Arrange(show);
                test(Panel(show).Clock.Spawn.route==4&&Panel(show).Clock.Summary.StartsWith("E12")&&Panel(show).Study!.Covers(new[]{4,11})
                    &&!Panel(show).Study!.Covers(new[]{3,11})&&Desc<TextBlock>(show).Any(t=>t.Text.Contains("手牌33费")),
                    "迈入永恒 · 二次部署 F10 对应右侧上段，保留同场 33 费");
                render(show,"lab-snow",934,570);
                Press(show,"对照左右换位");Arrange(show);
                test(Desc<TextBlock>(show).Any(t=>t.Text.Contains("右侧 30"))&&Desc<TextBlock>(show).Any(t=>t.Text.Contains("33 费"))&&Panel(show).Study==null,
                     "迈入永恒 · 换位价格对照不保留旧范围");
                var c8=Practice(sand,false,3);Arrange(c8);
                if(Desc<TextBlock>(c8).Any(t=>t.Text.StartsWith("看空弦射程"))){Press(c8,"看空弦射程");Arrange(c8);}
                Press(c8,"试摆 空弦  C8");Arrange(c8);
                Press(c8,"D12 范围内");Arrange(c8);
                test(Panel(c8).Clock.Spawn.route==4&&Panel(c8).Clock.Summary.StartsWith("D12")&&Panel(c8).Study!.Covers(new[]{3,11}),"时光之沙 · C8 联动 R4 下排");
                render(c8,"lab-c8",934,570);
                Press(c8,"E12 范围外");Arrange(c8);
                test(Panel(c8).Clock.Summary.StartsWith("E12")&&!Panel(c8).Study!.Covers(new[]{4,11}),"时光之沙 · C8 联动 R4 上排");
                Press(c8,"次序");Arrange(c8);
                test(Panel(c8).Study==null&&Panel(c8).Clock.Spawn.route==4,"时光之沙 · 离开实录清除战例范围");
            }
            IceSecondaryChecks(test,render);
            var film=IceFilms(sand,Array.Empty<string>()).Single(q=>q.Data.bv=="BV1hBY5zbECZ");
            test(!BossFilms.Matches(film.Part,film.Data)&&BossFilms.ValidSequence(film.Part,film.Data)&&
                !BossFilms.Cases.Any(q=>q.Data.Key==film.Data.Key)&&film.Data.steps.Any(x=>x.at==6544.767),"时光之沙 · 实录按关卡 ID 绑定，不混入二三结局");
            var sample=Practice(sand,false,3);Arrange(sample);
            test(IceExamples.Pairs.All(k=>IceExamples.Find(k.Left,k.Stage)!=null&&IceExamples.Find(k.Right,k.Stage)!=null)&&
                IceExamples.Find(IceExamples.Pairs[0].Left,I.Sand)==null&&
                IceExamples.Find(new(36,"",6590.266),I.Sand)==null,
                "战例 · 逐一核对关卡、片源与分数秒，拒绝相邻错帧");
            test(Desc<TextBlock>(sample).Any(v=>v.Text.Contains("时光之沙"))&&IceFilms(sand,Array.Empty<string>()).Length>=3,"时光之沙 · 三局均可访问");
            Press(sample,"对照两局腾位");Arrange(sample);
            test(Desc<TextBlock>(sample).Any(v=>v.Text.Contains("娃娃"))&&Desc<TextBlock>(sample).Any(v=>v.Text.Contains("雷鸣地雷"))&&
                Desc<TextBlock>(sample).Any(v=>v.Text.Contains("伊内丝离场"))&&!Desc<Button>(sample).Any(t=>t.Content is TextBlock u&&u.Text.StartsWith("定位 ")),"时光之沙 · 预选、费用和部署位分开");
            render(sample,"lab-sand",934,570);
            Press(sample,"‹");Arrange(sample);Press(sample,"对照两局收尾");Arrange(sample);
            bool Label(string s)=>Desc<TextBlock>(sample).Any(v=>v.Text.Contains(s));
            test(Label("累计损失 36")&&Label("不判双击杀")&&Label("耐久保持 43")&&Label("剩 2 枚"),"时光之沙 · 计数结算不作为两个首领都被击杀的证据");
            foreach(string tile in new[]{"G6","G8","G6"}){
                Press(sample,"定位 "+tile);Arrange(sample);
                var route=Desc<IceRouteView>(sample).Single().Clock;
                var stop=route.Stops.Last();
                test(stop.Cell==tile&&stop.seconds==10&&stop.op==route.Order&&!route.Playing&&
                    route.Foe.life==30&&route.Foe.id==(tile=="G6"?"enemy_2057_smkght":"enemy_2058_smlion")&&
                    I.Cell(route.Route.end)=="G7"&&Label("累计损失 36"),
                    "时光之沙 · 蓝箱两侧末段双向定位 "+tile);
                if(tile=="G8")render(sample,"lab-sand-exit",934,570);
            }
            Press(sample,"对策");Arrange(sample);
            var amount=Desc<TextBox>(sample).Single(x=>x.Name=="CurrentDefense");
            amount.Text="34";test(Label("漏一位后仅余 4"),"时光之沙 · 34 到 4");
            render(sample,"lab-sand-defense",934,570);
            amount.Text="30";test(Label("扣尽")&&!Label("余 0"),"时光之沙 · 恰好 30 不留余量");
            amount.Text="-36";test(Label("不能用累计损失")&&!Label("扣尽"),"时光之沙 · 累计损失不是当前耐久");
            Press(sample,"实录");Arrange(sample);Press(sample,"对策");Arrange(sample);
            test(Desc<TextBox>(sample).Single(x=>x.Name=="CurrentDefense").Text=="","时光之沙 · 换页清除临时读数");
            var will=Practice(source.stages[I.Will],false,3);Arrange(will);Press(will,"对照双路接防");Arrange(will);
            Press(will,"定位 F7");Arrange(will);
            var still=Desc<IceRouteView>(will).Single().Clock;
            test(still.Foe.id=="enemy_2054_smdeer"&&still.Stops.Any(s=>s.op==still.Order&&s.Cell=="F7"&&s.seconds==999)&&!still.Playing&&
                Desc<TextBlock>(will).Any(t=>t.Text.Contains("仍能看到焰影苇草手牌"))&&Desc<TextBlock>(will).Any(t=>t.Text.Contains("耐久只剩 1"))&&
                !IceExamples.Pairs.Any(p=>p.Stage==I.Statue),"巍峨银凇 · 退场后接防，对照落地和预选，仅定位本关");
            render(will,"lab-will",934,570);
            Press(will,"‹  返回实录");Arrange(will);Press(will,"对照两次定向");Arrange(will);
            test(Desc<TextBlock>(will).Any(t=>t.Text.Contains("塞雷娅仍在手中，99费余2位"))&&
                Desc<TextBlock>(will).Any(t=>t.Text.Contains("手牌20费"))&&Desc<TextBlock>(will).Any(t=>t.Text.Contains("48费余0位"))&&
                Desc<TextBlock>(will).Any(t=>t.Text.Contains("手牌价格 25"))&&!still.Playing,
                "巍峨银凇 · 同计数先试摆再部署，手牌报价和净回费分开");
            render(will,"lab-will-slot",934,570);
            {
                var woodMap=source.stages[I.Wood];
                var try52=Practice(woodMap,false,3);Arrange(try52);
                if(Desc<TextBlock>(try52).Any(t=>t.Text=="看真言和玛恩纳")){Press(try52,"看真言和玛恩纳");Arrange(try52);}
                Press(try52,"试摆 真言  D7");Arrange(try52);
                var map52=Desc<IceRouteView>(try52).Single();
                var caster=map52.Study!;
                var casterPose=IcePosition.Samples.Single(t=>t.N==52&&t.Actor=="真言");
                var crew=new Run{Roster=new(){"真言"},Elite=new(){{"真言",1}}};
                test(caster.Action?.id=="skchr_mantra_3"&&caster.Direction==2&&caster.Data is {initial:26,need:46,duration:40}&&
                     !caster.Covers(new[]{2,2})&&caster.Covers(new[]{2,4})&&casterPose.Try(woodMap,map52.Clock,crew)==null,
                     "木裂 · 七级真言向左覆盖 C5，C3 不在范围内，精一不借实录精二");
                crew.Elite["真言"]=2;caster.Level=10;
                test(caster.Data is {initial:31,need:40,duration:40}&&casterPose.Try(woodMap,map52.Clock,crew)?.Level==7,
                    "木裂 · 专精与当前练度独立，实录不能代替本局读数");
                caster.Level=7;
                Press(try52,"C5 范围内");Arrange(try52);
                test(map52.Clock.Spawn.route==12&&map52.Clock.Summary.StartsWith("途经 C5")&&!map52.Clock.Playing,
                    "木裂 · 只定位 R12 途经格，不算等待");
                render(try52,"lab-mantra",934,570);
                Press(try52,"试摆 玛恩纳  D2");Arrange(try52);
                Press(try52,"C3 范围内");Arrange(try52);
                var knight=map52.Study!;
                test(map52.Clock.Summary.StartsWith("途经 C3")&&knight.Action?.id=="skchr_mlynar_3"&&knight.Direction==0&&
                     knight.Covers(new[]{2,2})&&!knight.Covers(new[]{2,4})&&knight.Data is {initial:20,need:45,duration:26},
                    "木裂 · 玛恩纳向右覆盖 C3 不到 C5，试摆按七级算");
                render(try52,"lab-mlynar",934,570);
            }
            var right=Practice(source.stages[I.Sentinel],false,3);Arrange(right);Press(right,"对照右侧留位");Arrange(right);
            test(Desc<TextBlock>(right).Any(v=>v.Text.Contains("预选 Lancet-2"))&&Desc<TextBlock>(right).Any(v=>v.Text.Contains("异德手牌消失")),"哨兵 · 余一位预选和实际落地区分");
            render(right,"lab-compare-reserve",934,570);
            var same=Practice(source.stages[I.Sentinel],false,3);Arrange(same);
            Press(same,"辨认 19/20");Arrange(same);
            test(Desc<TextBlock>(same).Any(t=>t.Text.Contains("伊内丝，二技能 19/20"))&&
                Desc<TextBlock>(same).Any(t=>t.Text.Contains("面板 19/20"))&&Desc<TextBlock>(same).Any(t=>t.Text.Contains("设施仍 19/20")),
                "哨兵 · 19/20 必须核对面板归属");
            render(same,"lab-who",934,570);
            using(var shadowDB=new Journal(Path.Combine(root,"shortcut-test"))){
                var demo=new Shell(shadowDB,true);
                try{
                    var example=new Board{ok=true,template="sami",floor=3,source="本地试算"};
                    void Node(double x,double y,int col,string key)=>example.nodes.Add(new Spot{
                        col=col,row=y<.5?0:1,x=x,y=y,type=key,current=example.nodes.Count==0});
                    Node(.14,.46,0,"作战");Node(.49,.32,1,KeyNodes.Tree);
                    Node(.49,.59,1,KeyNodes.Mystery);Node(.84,.59,2,"安全的角落");
                    example.edges=new(){new[]{0,1},new[]{0,2},new[]{2,3}};
                    demo.run.Floor=3;demo.run.Difficulty=15;demo.routeRun=demo.run.Id;demo.routeOption=4;
                    var board=new IceBoard(example);var side=V();
                    var desk=Split(board,Scroll(side),276);
                    demo.run.HudStats["抗干扰指数"]="1";
                    string priorRoute=JsonSerializer.Serialize(demo.run);
                    demo.RouteInspector(example,new MemoryReport(),board,side);Arrange(desk);
                    test(Desc<TextBlock>(desk).Any(t=>t.Text=="看树篱入洞走法")&&
                        !Desc<TextBlock>(desk).Any(t=>t.Text.Contains(SamiRoute.NoTarget)),"明牌分支 · 后半截未拍全也能单看入洞路线");
                    test(Desc<TextBlock>(desk).Any(t=>t.Text.StartsWith("去目标")&&t.Text.Contains("树篱"))&&
                        Desc<TextBlock>(desk).Any(t=>t.Text.Contains("入迷境 −1 余 0")),
                        "明牌分支 · 显式追树篱默认点亮能进洞的一支");
                    render(desk,"lab-pin",934,570);
                    Press(desk,"比较全段");Arrange(desk);render(desk,"lab-pin-all",934,570);
                    test(Desc<TextBlock>(desk).Any(t=>t.Text.StartsWith("全段参考")&&t.Text.Contains("非战斗？")),
                        "明牌分支 · 可切回全段比较，显示更远的另一支");
                    Press(desk,"沿路去目标");Arrange(desk);
                    Press(desk,"看树篱入洞走法");Arrange(desk);render(desk,"lab-pin-tree",934,570);
                    test(Desc<TextBlock>(desk).Any(t=>t.Text.Contains("树篱之途（进迷境）"))&&
                        Desc<TextBlock>(desk).Any(t=>t.Text.Contains("入洞 1")&&t.Text.Contains("余 0")),
                        "明牌分支 · 只走到树篱，入洞扣一点");
                    Press(desk,"回到规划");Arrange(desk);
                    test(JsonSerializer.Serialize(demo.run)==priorRoute,"明牌分支 · 查看和返回不改本局");
                    demo.run.HudStats["抗干扰指数"]="0";
                    demo.RouteInspector(example,new MemoryReport(),board,side);Arrange(desk);
                    test(!Desc<TextBlock>(desk).Any(t=>t.Text=="看树篱入洞走法")&&
                        Desc<TextBlock>(desk).Any(t=>t.Text.Contains("还差 1 点")),"明牌分支 · 零点不推荐入洞");
                }finally{demo.Close();}
            }
            using var rosterDB=new Journal(Path.Combine(root,"coverage-tmp"));
            var local=new Shell(rosterDB,true);
            try{
                var x=local.run;
                x.Floor=5;x.Difficulty=15;
                x.Roster=new(){"焰影苇草","Mon3tr","夜莺","亚叶"};
                x.Team=new(x.Roster);
                x.Elite=new(){{"焰影苇草",2},{"Mon3tr",2},{"夜莺",2},{"亚叶",2}};
                foreach(string id in new[]{I.Will,I.Statue}){
                    var stage=source.stages[id];
                    var lane=local.Practice(stage,false,1);Arrange(lane);
                    var graph=Desc<IceRouteView>(lane).Single();var a=graph.Study!;
                    var c=graph.Clock;
                    test(c.Giant&&c.Reduction==(id==I.Will?60:70)&&c.InBody(new[]{7,7})&&!c.InBody(new[]{4,6})&&
                        a.Anchors().Count()==9&&a.Anchors().All(c.InBody)&&c.BodyHint.Contains(id==I.Will?"晕眩":"暴风雪"),id+" · 巨型受击与版本条件");
                    var edge=new[]{5,4};
                    test(!a.ConfirmTree(new[]{5,6})&&a.ClearedCount==0&&stage.Terrain.Tree(edge)==(id==I.Will),
                        id+" · 只开放配置存在的积雪，拒绝首领原点");
                    if(id==I.Will){
                        test(!a.Place(edge),"巍峨银凇 · 开场 F5 仍有积雪");
                        graph.OnTile!(edge);Arrange(lane);
                        test(!a.Cleared(edge),"巍峨银凇 · 单击没有清障");
                        Press(lane,"已清除 F5");Arrange(lane);
                        test(a.Cleared(edge)&&!a.Cleared(new[]{5,3})&&!a.Place(new[]{5,3}),"巍峨银凇 · 仅标记 F5");
                    }
                    a.Select(x,"焰影苇草",3);a.Direction=1;
                    test(a.MedicInfo.Contains("两名敌人")&&a.Place(new[]{5,4})&&!a.Healing&&!a.Covers(c.Route.start)&&
                        a.CoverageText.Contains("3/9")&&!a.Advice.Contains("未覆盖")&&!a.Advice.Contains("治疗范围"),id+" · F5 向上触及左边三格，未碰到 F7 仍在受击区");
                    // Refresh real controls and text for the chosen actor, then try the built-in placement search.
                    Press(lane,"本局已招");Arrange(lane);
                    Press(lane,"试找位置");Arrange(lane);
                    test(a.Tile!=null&&a.Anchors().Any(a.Covers)&&a.CoverageText.Contains("受击区"),id+" · 试找巨型目标格位");
                    render(lane,id==I.Will?"lab-body":"lab-body-alt",934,570);
                    if(id==I.Will){
                        graph.OnTile!(edge);Arrange(lane);
                        test(a.Tile!.SequenceEqual(edge)&&!IceReach.CanStand(stage,a.Unit!,edge),"巍峨银凇 · 不修改底图");
                        Press(lane,"恢复积雪");Arrange(lane);
                        test(a.ClearedCount==0&&a.Tile==null&&!a.Place(edge),"巍峨银凇 · 恢复时移除已占格");
                    }
                    a.Select(x,"焰影苇草",2);
                    test(!a.Suggest()&&a.Advice.Contains("火球"),id+" · 二技能另看载体");
                    a.Select(x,"Mon3tr",3);
                    test(a.Place(id==I.Will?new[]{3,3}:edge)&&!a.Suggest()&&a.Coverage().Count==0&&a.Advice.Contains("重构体"),id+" · 技能位移不能在原高台试算命中");
                    a.Select(x,"夜莺",3);test(a.Healing&&!a.Suggest()&&a.Advice.Contains("我方接敌位"),id+" · 纯治疗另看友方");
                    a.Select(x,"亚叶",2);test(!a.Healing&&a.MedicInfo.Contains("优先选择敌人"),id+" · 亚叶二技能不套纯治疗逻辑");
                }
            }finally{local.Close();}
        }
        {
            var hollow=source.stages[I.Hollow];
            var selected=hollow.Primary.schedule.Single();
            var motion=new IceMotion(hollow,hollow.Primary,selected);
            test(selected.route==5&&motion.Route.Steps.Where(p=>p.cmd=="MOVE").Select(p=>I.Cell(p.at!))
                .SequenceEqual(new[]{"C11","C9","G8","G6","C5","C3"})&&I.Cell(motion.Route.start)=="G12"&&I.Cell(motion.Route.end)=="H2",
                "虚无之偶 · 右上出发的 R5，不沿用常规木裂 R12");
            var poses=IcePosition.Samples.Where(p=>p.N==37).ToArray();
            test(poses.Length==2&&poses.All(p=>p.Source!=null&&p.Try(hollow,motion)!=null&&p.Try(source.stages[I.Wood],motion)==null),
                "虚无之偶 · 两个站位都能核对原作，不带入普通木裂");
            var gnosis=poses[0];var wine=poses[1];
            var study=new Run{Roster=new(){"灵知","酒神"},Team=new(){"灵知"},Elite=new(){["酒神"]=2}};
            test(gnosis.Try(hollow,motion,study)==null&&wine.Try(hollow,motion,study)==null,
                "实录试摆 · 本局精英未知、未编入的干员只能看样例");
            study.Elite["灵知"]=1;
            var g=gnosis.Try(hollow,motion,study)!;
            test(g.Team&&g.Action?.name=="零度爆发"&&g.Rank==1&&g.Level==7&&g.Direction==2&&I.Cell(g.Tile!)=="E10"&&
                g.Data?.need==7&&g.SkillLabel.Contains("蓄力 14")&&g.PhaseNote.Contains("免疫冻结")&&
                g.Covers(new[]{4,7})&&!g.Covers(new[]{4,11}),"实录试摆 · 灵知向左，精一 7 级不借专精、不误判冻结");
            g.Current=7;test(g.PhaseNote.Contains("距蓄力差 7"),"实录试摆 · 普通就绪仍未蓄力");
            g.Current=14;test(g.PhaseNote.Contains("已满蓄力"),"实录试摆 · 满蓄力额外寒冷");
            study.Team.Clear();study.Elite["灵知"]=2;g=gnosis.Try(hollow,motion,study)!;g.Level=10;
            test(g.SkillLabel.Contains("蓄力 12")&&g.Data?.need==6&&(gnosis with{Land=12}).Source==null,
                "实录试摆 · 专三 6 和 12，缺失精确时码停用");
            var w=wine.Try(hollow,motion,study)!;
            test(!w.Team&&w.Direction==1&&w.SkillLabel.Contains("自动")&&w.Data?.need==30&&w.Action?.At(10).need==25&&
                I.Cell(w.Tile!)=="D10"&&w.Covers(new[]{5,9})&&!w.Covers(new[]{0,9})&&w.PhaseNote.Contains("召唤物单独"),
                "实录试摆 · 酒神向上，自动启动，分开本体和诱导");
            {
                IceReach.Study Form(string n,int slot,double? sp){
                    var z=new IceReach.Study(hollow,motion);
                    z.Select(new Run{Roster=new(){n},Elite=new(){[n]=2}},n,slot);
                    z.Current=sp;z.Remaining=45;z.Lead=1;z.Rate=1;
                    return z;
                }
                var t=Form("龙舌兰",2,20);
                test(t.SkillLabel.Contains("持续 15 秒")&&t.SkillLabel.Contains("蓄力 40")&&t.PhaseNote.Contains("蓄满还差 20")&&
                    IceTiming.Show(t).Contains("重合约 14 秒"),"龙舌兰 · 普通档按 15 秒试算");
                t.Current=40;
                test(t.SkillLabel.Contains("持续 30 秒")&&t.PhaseNote.Contains("已蓄满")&&IceTiming.Show(t).Contains("重合约 29 秒")&&
                    IceTiming.Show(t).Contains("蓄力档"),"满蓄力 · 同一停留窗口按 30 秒重算，不当两次施放");
                t.Current=41;test(t.PhaseNote.Contains("核对")&&IceTiming.Show(t).Contains("超过"),"超上限不当蓄满");
                var w2=Form("温米",2,40);
                test(w2.SkillLabel.Contains("持续 30 秒")&&w2.PhaseNote.Contains("3 名"),"温米 · 蓄满三目标，时长跟随当前读数");
                var t2=Form("焰狐龙梓兰",3,25);
                test(t2.SkillLabel.Contains("2 次上限")&&IceTiming.Show(t2).Contains("3 秒")&&t2.PhaseNote.Contains("1/2 次"),"三秒蓄力属于起手，技力足够时也不能忽略");
                t2.Lead=null;test(IceTiming.Show(t2).Contains("3 秒")&&IceTiming.CheckTrigger(t2).Contains("弹道"),"未填起手也阻止遗漏蓄力");
                t2.Lead=3.5;test(IceTiming.Show(t2).Contains("3.5 秒"),"首击延时已计起手，不再重复加三秒");
                var instant=Form("丰川祥子",1,8);
                test(IceTiming.Show(instant).Contains("自动释放"),"满层触发不按存住两次处理");
                instant.Current-=1;test(IceTiming.CheckTrigger(instant)==""&&IceTiming.CheckTrigger(t2)=="","未满层时保留手动档，填足前摇时不阻拦");
            }
            var alt=Practice(hollow,false,3);Arrange(alt);
            if(Desc<TextBlock>(alt).Any(v=>v.Text.StartsWith("看双高台站位"))) {Press(alt,"看双高台站位");Arrange(alt);}
            Press(alt,"试摆 灵知");Arrange(alt);
            test(Desc<IceRouteView>(alt).Single().Study?.Unit?.name=="灵知"&&Desc<TextBlock>(alt).Any(t=>t.Text.Contains("不能")||t.Text.Contains("免疫冻结")),
                "实录试摆 · 实际界面能定位灵知");
            render(alt,"lab-hollow-left",934,570);
            Press(alt,"试摆 酒神");Arrange(alt);
            test(Desc<IceRouteView>(alt).Single().Study?.Unit?.name=="酒神"&&Desc<TextBlock>(alt).Any(t=>t.Text.Contains("不包含溅射")),
                "实录试摆 · 切到酒神和对应手牌");
            render(alt,"lab-hollow-up",934,570);
            Press(alt,"次序");Arrange(alt);test(Desc<IceRouteView>(alt).Single().Study==null,"实录试摆 · 换页移去录像干员");
        }
        {
            var shop=IceScouting.Examples("SHOP").ToArray();
            test(shop.Length==30&&shop.All(z=>z.Valid&&z.bv=="BV17CVGzUEVm")&&shop.Single(z=>z.at==1744).note.Contains("水面")&&
                !((shop[0] with{cid=1}).Valid),"货架 · 迷境原生店与密文半价店，跨稿时码隔离");
            var q=IceShop.Try(4,11,new(2,3),new(2,7),new(8,3));
            test(q.Length==3&&q[2] is {Enough:true,Gold:0,Hope:1},"货架 · 两张折后券分别进阶和首招，不二次折扣");
            var lacks=IceShop.Try(3,7,new(2,3),new(2,7));
            test(lacks.Take(2).All(v=>v.Enough)&&!lacks[2].Enough&&lacks[2].Gold==-1&&lacks[2].Hope==-3,"货架 · 单买均可，合购两项都缺");
            var bonus=IceShop.Try(12,7,new(2,3),new(2,7),new(8,3));
            test(bonus.Last() is {Name:"补后两张",Gold:0,Hope:0}&&IceShop.Try(11,7,new(2,3),new(2,7),new(8,3)).Last().Gold==-1&&
                IceShop.Try(12,2,new(2,3),new(2,7),new(8,4)).Last().Hope==-4,"货架 · 先买补给，代价和增量只用一次，不用余额外的锭");
            test(IceShop.Read(" 0 ")==0&&IceShop.Read("免费")==null&&IceShop.Read("-1")==null&&IceShop.Read("99999")==null&&
               IceShop.Try(0,0,null,new(0,0)).Single().Enough&&IceShop.Try(-1,0,new(1,2),null).Length==0,"货架 · 空白未知、实际免费、非法输入");
            var shelf=ShopDesk(false,true);Arrange(shelf,222,552);
            void Fill(string name,string value)=>Desc<TextBox>(shelf).Single(b=>b.Name=="Shelf"+name).Text=value;
            Fill("Gold","12");Fill("Hope","7");Fill("A","2");Fill("PayA","3");Fill("B","2");Fill("PayB","7");Fill("Bonus","8");Fill("Gain","3");
            Arrange(shelf,222,552);
            test(Desc<TextBlock>(shelf).Any(t=>t.Text.Contains("等希望到账"))&&Desc<TextBlock>(shelf).Any(t=>t.Text.Contains("差 3 希望")),"货架 · 希望未到账时保留原缺口");
            render(shelf,"lab-price",222,552);
            Fill("Gain","");Arrange(shelf,222,552);
            test(!Desc<TextBlock>(shelf).Any(t=>t.Text.Contains("补后")),"货架 · 未填增量不能用上一笔");
            var boosted=IceShop.Try(10,5,new(2,5),null,new(8,8),true);
            test(boosted.Length==2&&boosted[0] is {Enough:true,Gold:8,Hope:0}&&
                boosted[1] is {Enough:true,Gold:0,Hope:16}&&
                IceShop.Try(9,5,new(2,5),null,new(8,8),true)[1] is {Enough:false,Gold:-1,Hope:16}&&
                IceShop.Try(10,5,new(2,5),null,new(8,8)).Length==1,
                "货架 · 5 加两次 8，再花 5，半价和翻倍各算一次，不能花未来收入");
            var example39=IceScouting.Examples("HOPE").ToArray();
            test(example39.Length==28&&example39.Single(v=>v.at==1697).note.Contains("13/52")&&
                example39.Single(v=>v.at==1698).note.Contains("21/60")&&example39.Any(v=>v.at==1748.233)&&
                !((example39[0] with{group="SHOP"}).Valid),"货架 · 选择与实际招到异德分开，维护装置仍加一");
            Press(shelf,"清空试算");Fill("Gold","10");Fill("Hope","5");Fill("A","2");Fill("PayA","5");Fill("Bonus","8");Fill("Gain","8");
            var check39=Desc<CheckBox>(shelf).Single(x=>x.Name=="BonusTwice");
            test(check39.IsChecked==false,"货架 · 默认不假设双倍");
            check39.IsChecked=true;Arrange(shelf,222,552);
            bool Displays(string t)=>Desc<TextBlock>(shelf).Any(x=>x.Text.Contains(t));
            test(Displays("5 → 21")&&Displays("余 16 希望"),"货架 · 按原文 8 核对双倍希望和招募后余额");
            render(shelf,"lab-double",222,552);
            Press(shelf,"清空试算");test(check39.IsChecked==false&&!Displays("5 → 21"),"货架 · 切回普通结算");
            Arrange(shelf,222,552);Press(shelf,"实录   /   迷境半价店");Arrange(shelf,222,552);
            test(Desc<TextBox>(shelf).All(t=>t.Text=="")&&Desc<TextBlock>(shelf).Any(t=>t.Text.Contains("伊内丝进阶"))&&
                 Desc<TextBlock>(shelf).Any(t=>t.Text.Contains("7/7")),"货架 · 重置独立，刷新之后才出现第二批券，回看真实编队");
        }
        {
            string id="树篱之途";
            var cues=IceScouting.Select(id);
            test(cues.Length==3&&IceScouting.Select("失与得").Length==2&&
                IceScouting.Select("诡意行商").Length==0&&IceScouting.Select(KeyNodes.Mystery).Length==0,"勘察 · 有描述才解读，行商和问号不臆造子类型");
            Box title=new(id,942,95,115,31);Box body=new(cues[1].body,907,183,283,18);Box cue=new(cues[1].hint,925,216,208,18);
            IceScouting.Cue? Read(params Box[] items)=>IceScouting.Parse(items,1280,720);
            test(Read(title,body,cue)==cues[1]&&Read(title,body)==null&&Read(title,cue)==null&&Read(title with{x=100},body,cue)==null,
                "勘察 · 仅标题、半屏内容与错误区域拒识");
            test(Read(title,body,cue,cue with{text=cues[0].hint})==null&&
                Read(title,title with{text="失与得"},body,cue)==null&&IceScouting.Parse(new[]{title,body,cue},1280,720,new[]{cue with{text=cues[0].hint}})==null,
                "勘察 · 多种解释、不同标题与复读冲突不落格");
            var fixture=SamiCoachChecks.Fixture();
            var note=new Reading(fixture,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),fixture.floor,1280,720){ScoutPanel=cues[1]};
            fixture.nodes[1].type=id;
            var other=SamiCoachChecks.Fixture();other.floor=8;
            test(IceScouting.Visible(note,fixture)==cues[1]&&IceScouting.Visible(note,other)==null&&
                IceScouting.Visible(note with{Map=null},fixture)==null,"勘察 · 同名节点只读右侧说明，跨画面和跨层不沿用");
            string? path=Environment.GetEnvironmentVariable("TIDE_SCOUT_EVIDENCE");
            if(!string.IsNullOrWhiteSpace(path)&&File.Exists(path)){
                using var archive=JsonDocument.Parse(File.ReadAllText(path));
                var withheld=new Dictionary<double,string?>();
                var read=new Dictionary<double,string>();var direct=new Dictionary<double,string>();
                foreach(var z in archive.RootElement.EnumerateArray()){
                    double at=z.GetProperty("at").GetDouble();
                    Box[] raw=z.GetProperty("direct").Deserialize<Box[]>()!;
                    Box[] alt=z.GetProperty("close").Deserialize<Box[]>()!;
                    var seen=Read(raw);
                    if(z.GetProperty("bv").GetString()=="BV17CVGzUEVm"){
                        withheld.Add(at,(seen??IceScouting.Parse(raw,1280,720,alt))?.Label);
                        continue;
                    }
                    if(seen!=null)direct.Add(at,seen.Label);
                    var result=seen??IceScouting.Parse(raw,1280,720,alt);
                    if(result!=null)read.Add(at,result.Label);
                }
                File.WriteAllText(Path.Combine(root,"scouting-result.json"),JsonSerializer.Serialize(new{direct,read,withheld}));
                test(archive.RootElement.GetArrayLength()==50&&withheld.Count==14&&withheld.ContainsKey(1486)&&withheld.Values.All(s=>s==null),
                    "勘察 · 另一局 14 帧，指数 5 的树篱和仅标题无详细说明，不生成子类");
                test(read.Count(k=>k.Key>2300||k.Key<1748)==8&&read[2333]=="与熟悉的对手战斗"&&read[2334]=="可获得特殊的收藏品"
                    &&read[2641.5]=="会遇到各类事件"&&read[2630]=="查看侦察选择"&&!read.ContainsKey(2642.266),
                    "勘察 · 36 个窗口回放，1 秒内切换同名节点，确认层打断旧提示");
                test(read[1749.5]=="会遭遇作战"&&read[1752]=="会遭遇作战"&&
                    read.Where(k=>k.Key>=1748&&k.Key<=1766).All(k=>k.Key is 1749 or 1749.5 or 1752 or 1752.5&&k.Value=="会遭遇作战"),
                    "勘察 · 新录像树篱两次打开，收面板和进入迷境后不延续旧说明");
                var portal=IceScouting.Examples("PORTAL").ToArray();
                test(portal.Length==12&&portal.Select(e=>e.bv).Distinct().Count()==2&&
                   portal.Single(x=>x.at==1947.5).Url.EndsWith("/BV1vqV6z4Eo6/?p=1&t=1946")&&
                   !((portal[0] with{cid=29803286363}).Valid),"勘察 · 入境和领取补给独立，两个视频链接不交叉");
            }
            var pane=ScoutLookup("先行一步",false)!;Arrange(pane,248,545);
            Press(pane,"展开或收起");Arrange(pane,248,545);
            test(Desc<TextBlock>(pane).Any(t=>t.Text.Contains("黍归队"))&&Desc<TextBlock>(pane).Any(t=>t.Text.Contains("路网")),"勘察 · 先行一步可对照黍的归队和路网选择");
            render(pane,"lab-scout",248,545);
        }
        test(source.stages.Keys.ToHashSet().SetEquals(Catalog.Stages.Select(x=>x.id))&&source.layouts.Count==63,"全图 · 每项与客户端关名表一一对应");
        {
            var valid=source.stages.Values.Where(IceRoad.Applies).ToArray();
            var sources=valid.SelectMany(z=>z.entries.SelectMany(p=>p.schedule)).Where(s=>s.Road).ToArray();
            test(valid.Length==68&&sources.Length==94&&sources.Sum(q=>q.count)==152&&
                sources.All(e=>e.Optional)&&sources.Count(e=>e.specialCount)==4&&sources.Count(e=>e.group!=null)==2&&
                source.stages.Values.All(z=>IceRoad.Applies(z)==z.entries.Any(e=>e.schedule.Any(s=>s.hidden=="bossrelic"))),
                "路网 · 68 关 94 项，含计数特例与组标记，不能当每局总数");
            var active=new Run{Floor=4,Difficulty=15};active.Bag.Add(new("路网","收藏品"));
            test(IceRoad.Holds(active)&&!IceRoad.Holds(new Run())&&!IceRoad.Applies(source.stages["ro3_n_6_1"])&&!IceRoad.Applies(source.stages[I.Sentinel]),
                "路网 · 未登记不假定持有，六层和首领不加怪");
            var all=IceScouting.Examples("NET").ToArray();
            test(all.Length==26&&all.First().bv=="BV12w6BY4EsZ"&&all.Single(c=>c.at==2406.5).note.Contains("3/6")&&
                all.Single(c=>c.at==2410.267).note.Contains("已为 2")&&all.Single(c=>c.at==3408.5).note.Contains("无垠赠礼"),
                "路网 · 同局下行支付 1 点、下层捧花分开取证");
            var map=Surveys.List.Single(u=>u.Bv==all.First().bv&&u.NetworkAt==3);var fork=map.Map();
            for(int cash=0;cash<=6;cash++){
                var low=map.Compare(fork,7,cash,0);
                var high=map.Compare(fork,7,cash,1);
                test(low.Main is {Cost:0} plan&&plan.Ids.SequenceEqual(new[]{0,2,4})&&low.Note.Contains("底路")&&
                    high.Main is {Cost:0} blocked&&blocked.Ids.SequenceEqual(new[]{1,3})&&!high.Note.Contains("优先保留底路"),
                    "两场大迁徙 · 抗干扰 "+cash+"，同名上支不能下跳，底支能去命运");
            }
            int tmp=survey;
            try{
                survey=Array.IndexOf(Surveys.List,map);
                var panel=SurveyPanel();Arrange(panel);
                test(Desc<TextBlock>(panel).Any(t=>t.Text.Contains("优先保留底路")),"两场大迁徙 · 试走默认下支");
                render(panel,"lab-fork",934,570);Press(panel,"试走上方紧急");Arrange(panel);
                test(!Desc<TextBlock>(panel).Any(t=>t.Text.Contains("优先保留底路")),"两场大迁徙 · 换起点重新求解");
                Press(panel,"看实走");Arrange(panel);
                test(Desc<TextBlock>(panel).Any(t=>t.Text.Contains("战后去命运所指")),"两场大迁徙 · 原作分数秒可调阅");
                render(panel,"lab-fork-film",934,570);
            }finally{survey=tmp;}
            var countCases=Catalog.Stages.Select(q=>(row:q,z:source.stages[q.id],total:IceTotals.Solve(source.stages[q.id],false))).ToArray();
            var disputed=countCases.Where(q=>q.total.Conflict).Select(q=>q.row.id).OrderBy(q=>q).ToArray();
            var agreed=countCases.Where(q=>q.row.countOptions.Length>0&&!q.total.Conflict).ToArray();
            test(disputed.SequenceEqual(new[]{"ro3_e_3_2","ro3_n_3_2"})&&
                countCases.Where(q=>q.total.Conflict).All(q=>q.total.Main.Length==0&&q.row.Quantity.Contains("待核")),
                "数量 · 饥渴祭坛两种配置的包有多个标记，不报固定增量");
            test(agreed.Length==83&&agreed.All(q=>q.row.countOptions.SequenceEqual(q.total.Main))&&
                countCases.Where(q=>!q.total.Conflict).All(q=>q.total.Main.Length>0&&q.total.Main[0]>0),
                "数量 · 97 关可核主波，83 关与原有可比总数逐组一致");
            test(countCases.Count(q=>q.total.Side.SequenceEqual(new[]{0,1}))==72&&
                countCases.All(q=>q.total.Side.Length==1||q.z.entries.Count(x=>x.name is "鸭爵" or "高普尼克" or "流泪小子")==3)&&
                countCases.Count(q=>IceTotals.Solve(q.z,true).Flags)==9,"数量 · 可选来客与特殊计数分开");
            int[] Count(string id,bool net=false)=>IceTotals.Solve(source.stages[id],net).Main;
            test(Count(I.Sentinel).SequenceEqual(new[]{118})&&Count(I.Wood).SequenceEqual(new[]{75})&&
                Count("ro3_n_3_3").SequenceEqual(new[]{56})&&Count("ro3_n_3_3",true).SequenceEqual(new[]{57})&&
                countCases.Any(x=>x.z.name=="应用测试"&&x.total.Main.SequenceEqual(new[]{36,45})),
                "数量 · 主波 118 与 75，狡兽九窟路网加一，应用测试保留中间空缺");
            {
                var scene=source.stages["ro3_e_5_7"];var plain=source.stages["ro3_n_5_7"];
                var sample=IceExamples.List.Single(x=>x.n==44);
                var o=IceScouting.Examples("POLLUTION").ToArray();
                test(sample.stageId==scene.id&&IceFilms(scene,Array.Empty<string>()).Any(x=>x.Data.Key==sample.data.Key)&&
                    !IceFilms(plain,Array.Empty<string>()).Any(x=>x.Data.Key==sample.data.Key)&&IceRoad.Clips(plain).Count()==0&&
                    o.Length==11&&o.All(e=>e.cid==sample.data.cid&&e.bv==sample.data.bv)&&
                    o.Single(e=>e.at==3342.267).note.Contains("扣 1")&&o.Single(e=>e.at==3344.3).note.Contains("已为 2"),
                    "本能污染 · 紧急分开，竖移 3 扣 1 到 2，路网有战前和战后画面");
                test(Count(scene.id).SequenceEqual(new[]{45,46,47,48})&&Count(scene.id,true).SequenceEqual(new[]{55,56,57,58})&&
                     scene.Terrain.limit==6&&scene.Banned(new[]{3,9})&&!plain.Banned(new[]{3,9}),"本能污染 · 路网十只，紧急 D10 额外禁放");
                var sceneUI=Practice(scene);Arrange(sceneUI);Press(sceneUI,IceRoad.Holds(run)?"本局路网":"试看路网");Arrange(sceneUI);
                var c1=Desc<IceRouteView>(sceneUI).Single().Clock;
                Press(sceneUI,"核对出敌数");Arrange(sceneUI);
                test(c1.Spawn is {route:44,count:10,delay:3,interval:1}&&I.Cell(c1.Route.start)=="C1"&&
                    Desc<TextBlock>(sceneUI).Any(t=>t.Text.Contains("常规 45–48")&&t.Text.Contains("55–58")),"本能污染 · R44 与可选来客另计");
                render(sceneUI,"lab-totals",934,570);
                Press(sceneUI,"核对出敌数");Press(sceneUI,"对照路网实录");Arrange(sceneUI);
                test(Desc<TextBlock>(sceneUI).Any(t=>t.Text.Contains("满位再下 Lancet-2")),"本能污染 · 打开路网实录核对满位落地");
                render(sceneUI,"lab-lancet",934,570);
            }
            foreach(var k in new[]{"ro3_e_4_4","ro3_n_3_6"}){
                var stage=source.stages[k];var demo=Practice(stage);Arrange(demo);
                Press(demo,IceRoad.Holds(run)?"本局路网":"试看路网");Arrange(demo);
                var v=Desc<IceRouteView>(demo).Single();var cl=v.Clock;
                test(cl.Spawn.Road&&v.Others.Length>0&&v.Others.All(q=>!q.Spawn.Optional||q.Spawn.Road)&&
                    IceRoad.Clips(stage).Count()==6&&IceRoad.Note(true,stage,cl.Spawn).Contains("本局已记"),
                    stage.name+" · 路网叠加固定路线，实录仅用于对应关卡");
                if(k=="ro3_e_4_4"){
                    Press(demo,"下次停留");Arrange(demo);
                    var left=v.Others.Single(e=>e.Spawn.route==14);
                    var s=cl.Stops.Single();var p=left.Stops.Single();
                    test(cl.Spawn.route==15&&s.Cell==p.Cell&&s.Cell=="D7"&&s.seconds==120&&p.seconds==120&&
                        Math.Abs(s.Center.X-p.Center.X-.68)<.000001&&Math.Abs(s.Center.Y-p.Center.Y-.01)<.000001&&
                        cl.Position==s.Center&&left.View(20)==p.Center,"大迁徙 · D7 格内偏移，两个停留点不能重合");
                    render(demo,"lab-offset",934,570);
                }else{
                    test(cl.Spawn.route==27&&I.Cell(cl.Route.start)=="F1"&&
                        cl.Route.Steps.Take(2).Select(q=>I.Cell(q.at!)).SequenceEqual(new[]{"F6","B6"}),"思维折断 · 木裂战士先向右再下折");
                    Press(demo,"对照路网实录");Arrange(demo);
                    render(demo,"lab-net",934,570);
                }
                Press(demo,"含可选");Arrange(demo);
                var v2=Desc<IceRouteView>(demo).Single();
                test(!v2.Clock.Spawn.Optional&&v2.Others.All(q=>!q.Spawn.Optional),stage.name+" · 切回固定清除所有条件敌人");
            }
        }
        {
            (UIElement chart,IceRouteView view) Inspect(string stageId,string id,int? op=0){
                var field=source.stages["ro3_"+stageId];var path=ListRoutes(field).First(q=>q.unit.id==id);
                var panel=Practice(field,false,0,new IceBookmark(field,path.unit,path.spawn,-1));
                Arrange(panel);var view=Desc<IceRouteView>(panel).Single();
                if(op is int pos)view.Seek(pos);
                Press(panel,"敌方范围");Arrange(panel);
                if(view.Exposure.Tracks)Press(panel,"假设目标");
                return (panel,view);
            }
            var (variantView,echo)=Inspect("b_2_b","enemy_2051_smsha2");
            var arc=echo.Exposure;
            echo.HitCell(new[]{4,1});echo.HitCell(new[]{4,3});echo.HitCell(new[]{4,1});Arrange(variantView);
            test(arc.Trace.Count==2&&arc.More&&arc.Splash(new[]{4,5})&&!arc.Splash(new[]{4,1})&&
                !arc.InCircle(new[]{4,5}),"夺树者 · 续跳距上个目标两格，允许离开初始圈，不重复计人");
            test(!arc.Splash(new[]{5,3})&&!arc.Splash(new[]{6,3})&&arc.Eligible(new[]{4,5},null)&&
                !arc.Eligible(new[]{4,1},null)&&!arc.Eligible(new[]{5,3},null)&&!arc.Eligible(new[]{-1,0},null),
                "夺树者 · 黄圈内不可部署格、阻隔格、重复点和越界均不可点亮");
            render(variantView,"lab-chain",934,570);
            echo.HitCell(new[]{4,5});echo.HitCell(new[]{4,7});Arrange(variantView);
            test(!arc.More&&!arc.Aiming&&arc.Targeted&&arc.Trace.Count==4&&!arc.Splash(new[]{4,9}),
                "夺树者 · 最多四人，最后一人不再画可选范围");
            Press(variantView,"清除假设");Arrange(variantView);
            test(arc.Trace.Count==0&&!arc.Targeted&&!arc.Aiming,"夺树者 · 清除整段试排");
            var (firstView,first)=Inspect("b_2","enemy_2050_smsha");
            first.HitCell(new[]{3,5});first.HitCell(new[]{4,6});first.HitCell(new[]{6,6});
            test(first.Exposure.Trace.Count==2&&!first.Exposure.Splash(new[]{6,6})&&first.Exposure.More,
                "新部族 · 1.6 格可以对角跳，跨两格失败");
            first.HitCell(new[]{4,7});Arrange(firstView);
            test(first.Exposure.Trace.Count==3&&!first.Exposure.More,"新部族 · 最多三人");
            Press(firstView,"下一步");Arrange(firstView);
            test(!first.Exposure.Targeted&&first.Exposure.Trace.Count==0,"新部族 · 切时间自动清除假设");
            var (poolView,tank)=Inspect("n_2_6","enemy_1272_nhtank");
            render(poolView,"lab-pool-pick",934,570);
            tank.HitCell(new[]{5,2});
            test(tank.Exposure.Aiming&&!tank.Exposure.Targeted&&tank.Exposure.InCircle(new[]{5,2}),
                "还之彼身 · 高台在圈内也不可作为秽蚀轰击的目标");
            tank.HitCell(new[]{4,2});Arrange(poolView);
            test(tank.Exposure.Splash(new[]{5,3})&&!tank.Exposure.Splash(new[]{5,4})&&
                tank.Exposure.Caption(null).Contains("每秒100"),"还之彼身 · 以低地目标为中心，污染覆盖邻近高台，读本关污染值");
            render(poolView,"lab-pool",934,570);
            var (birdView,bird)=Inspect("n_5_3","enemy_1040_bombd");
            bird.HitCell(new[]{5,3});Arrange(birdView);
            test(bird.Exposure.Profile is { Kind:IceThreat.Mode.Bomb,Range:2 }&&bird.Exposure.Splash(new[]{6,4})&&
                !bird.Exposure.Splash(new[]{5,5}),"混乱的表象 · 暴鸰投弹以主目标为九格中心，主目标可在边界");
            foreach(var sample in new[]{("n_6_2","enemy_2007_flwitch","冰环",2.4,2.6),("b_2_b","enemy_1085_sotiwz","强化献祭",1.5,2.5),("n_4_2","enemy_1250_lyengs","修复装甲",2.5,2.5)}){
                var (ui,node)=Inspect(sample.Item1,sample.Item2,null);
                var focus=node.Exposure;var origin=focus.Profile;
                Press(ui,"改看"+sample.Item3);Arrange(ui);
                test(origin?.Range==sample.Item4&&focus.Profile?.Range==sample.Item5&&focus.Profile.Title==sample.Item3,
                    "阶段或技能切换 · "+sample.Item3);
                if(sample.Item3=="冰环")render(ui,"lab-cold-ring",934,570);
                Press(ui,"收起范围");Arrange(ui);
                test(focus.Profile==origin&&!focus.Enabled,"收起回到默认范围 · "+sample.Item3);
            }
        }
        IceContactTest(test,render,root);
        var placements=new IcePlacementTest();
        var dangerPrograms=0;
        var dangerStamps=0;var dangers=new Dictionary<string,int>();
        var shapeNames=new HashSet<string>();
        foreach(var probe in new[]{("4_3","enemy_2045_smdrn",1.3,1.95),("6_2","enemy_1068_snmage",2.2,4.4),("6_2","enemy_1068_snmage_2",2.2,4.4)}){
            var plain=source.stages["ro3_n_"+probe.Item1];var rush=source.stages["ro3_e_"+probe.Item1];
            var actor=plain.Main.First(u=>u.id==probe.Item2);
            test(IceThreat.Pick(actor)?.Range==probe.Item3&&IceThreat.Pick(rush.Main.First(u=>u.id==probe.Item2))?.Range==probe.Item4,
                plain.name+" · "+actor.name+" 区分紧急和普通的实际关内半径");
        }
        {
            var hollow=source.stages[I.Hollow];var plan=ListRoutes(hollow).First(r=>r.unit.id=="enemy_1112_emppnt_2");
            var chart=Practice(hollow,false,0,new IceBookmark(hollow,plan.unit,plan.spawn,-1));
            Arrange(chart);var ruler=Desc<IceRouteView>(chart).Single();ruler.Seek(0);
            Press(chart,"敌方范围");Arrange(chart);Press(chart,"假设目标");ruler.HitCell(new[]{3,9});Arrange(chart);
            test(ruler.Exposure.Targeted&&ruler.Exposure.Splash(new[]{3,10})&&!ruler.Exposure.Splash(new[]{4,10})&&
                ruler.Exposure.Profile is {Kind:IceThreat.Mode.Shell,Range:2,Splash:1.2},
                "虚无之偶 · 先兆者选人半径两格，落点周围 1.2 格另计");
            render(chart,"lab-artillery",934,570);Press(chart,"站位");Arrange(chart);
            test(!ruler.Exposure.Targeted&&!ruler.Exposure.Aiming,"虚无之偶 · 切换面板清除假定落点");
        }
        foreach(var level in Catalog.Stages){
            var z=I.Find(level.id)!;
            var m=z.Terrain;
            int local=0;
            string phase="载入";
            void Check(bool v,string key){
                local++;if(!v)throw new Exception(z.id+" "+phase+" · "+key);
            }
            var routes=ListRoutes(z);
            var mandatory=ListRoutes(z,AnyWave,"",false);
            Check(z.id==level.id&&z.name==level.name&&z.Main.Length==level.enemies.Length&&
                z.Main.Select(u=>u.id).ToHashSet().SetEquals(level.enemies.Select(u=>u.id)),"敌方列表");
            Check(z.entries.All(f=>f.schedule.Length>0)&&routes.Length>0&&mandatory.Length>0&&mandatory.All(q=>!q.spawn.Optional),"主波与分支过滤");
            Check(routes.Select(x=>x.seq).SequenceEqual(Enumerable.Range(1,routes.Length)),"出场序号");
            foreach(var wave in routes.GroupBy(t=>t.spawn.wave)){
                var matches=ListRoutes(z,wave.Key);
                Check(matches.SequenceEqual(wave)&&matches.All(q=>q.spawn.Extra==(wave.Key==-1)),"波次过滤");
                if(wave.Key>=0)Check(matches.All(x=>x.spawn.Start>=0)&&matches.Select(q=>q.spawn.Start).SequenceEqual(matches.Select(q=>q.spawn.Start).OrderBy(a=>a)),"分波时序");
            }
            foreach(var enemy in z.entries){
                Check(ListRoutes(z,AnyWave,enemy.id).SequenceEqual(routes.Where(q=>q.unit.id==enemy.id)),"敌人过滤 "+enemy.name);
                var field=IceThreat.Pick(enemy);
                if(enemy.normal?.mode is "RANGED" or "ALL"&&enemy.local.radius is double actual&&actual>0)
                    Check(field?.Range==actual,"远程普攻独立取关内半径");
                if(field!=null){
                    Check(field.Range is >0 and <20&&field.Note.Length>0,"圆形效果资料有效");
                    if(enemy.normal==null)Check(field.Kind!=IceThreat.Mode.Shot,"无普攻不得标成普攻射程");
                    dangers[field.Kind.ToString()]=dangers.GetValueOrDefault(field.Kind.ToString())+1;
                    shapeNames.Add(enemy.id);
                }
                Check(enemy.local.speed>=0&&enemy.local.hp>0,"局内数值");
            }
            foreach(var q in routes){
                var s=q.spawn;var p=q.unit;var c=new IceMotion(z,p,s);var r=c.Route;
                var ring=new IceThreat(z,c);ring.Switch();
                if(ring.Enabled){
                    dangerPrograms++;Check(ring.Center==c.SpawnPoint,"范围入口与偏移一致");
                }
                phase=$"#{q.seq} {p.name} {s.Head}";
                var key=(z.layout,s.Extra,s.route);
                paths.Add(key);if(r.Transfers>0)portals.Add(key);
                if(s.blankOption)Check(s.Optional&&s.group!=null&&s.Timing.Contains("可不出"),"留空候选");
                Check(r.motion!="E_NUM"&&c.Length>=0&&double.IsFinite(c.Length),"有效出兵与预览长度");
                if(p.Blink||p.Immobile)Check(!c.AllowPath&&!c.UseSections,"特殊移动不能套用通行图");
                else if(!c.HasAir)Check(c.AllowPath||c.UseSections,"实际地面出兵路径存在");
                Check(c.Stops.Count==r.Waits,"等待数量");
                double start=0;
                var pos=r.start;
                var center=c.SpawnPoint;
                foreach(var leg in c.Legs){
                    Check(leg.Origin==center&&(!leg.dwell||leg.Target==center),"固定偏移在分段、停留和重现连续");
                    center=leg.Target;
                    Check(leg.begin==start&&leg.end>leg.begin&&leg.from.SequenceEqual(pos),"分段连续");
                    if(!c.HasAir&&!p.Blink&&!p.Immobile&&!leg.dwell&&!leg.hidden){
                        if(leg.jump)Check(leg.op>=0&&leg.op<r.Steps.Length&&r.Steps[leg.op].cmd=="APPEAR_AT_POS","仅重现能分段跳过");
                        else Check(Math.Abs(leg.to[0]-pos[0])<=1&&Math.Abs(leg.to[1]-pos[1])<=1,"不跨墙直连");
                    }
                    Check(c.View((leg.begin+leg.end)/2).HasValue!=leg.hidden,"消失期间无投影");
                    pos=leg.to;start=leg.end;
                }
                if(!p.Blink&&!p.Immobile)Check(pos.SequenceEqual(r.end),"抵达配置终点");
                for(int op=0;op<r.Steps.Length;op++){
                    var cmd=r.Steps[op];c.Seek(op);
                    Check(c.Order==op&&!c.Playing&&c.Time>=0&&c.Time<=c.Length,"逐步定位 "+op);
                    if(ring.Enabled){
                        dangerStamps++;
                        var at=c.Legs.Last(t=>t.op==op);
                        Check(at.hidden?ring.Center==null:ring.Center==at.Target,"范围随指令与固定偏移，消失期间隐藏");
                    }
                    if(cmd is {cmd:"MOVE",offset:not null,random:false}){
                        var last=c.Legs.Last(t=>t.op==op);
                        Check(last.Target.X==cmd.at![1]+cmd.offset[0]&&last.Target.Y==cmd.at![0]+cmd.offset[1],"移动指令落在格内配置位置");
                    }
                    if(cmd.cmd.StartsWith("WAIT")){
                        var pause=c.Stops.Single(t=>t.op==op);
                        Check(pause.absolute==(cmd.cmd=="WAIT_CURRENT_FRAGMENT_TIME")&&pause.seconds==cmd.time,"配置秒数与片段目标分开");
                        if(pause.hidden){hidden++;Check(c.Position==null,"隐藏停驻");}
                        if(pause.absolute)absolute++;
                    }
                    if(cmd.cmd=="DISAPPEAR"){disappear++;Check(c.Position==null,"消失");}
                    if(cmd.cmd=="APPEAR_AT_POS")Check(c.Position.HasValue,"重现");
                }
                placements.Probe(z,c,q.seq,Check);
                var pin=new IceBookmark(z,p,s,-1);
                Check(pin.Entries.Length>0&&!pin.Located&&pin.Row(pin.Entries.Length)==""&&pin.Spawn.Optional==s.Optional,"Tab 预览");
                pin.Move(int.MaxValue);Check(pin.Index==pin.Entries.Length-1,"末尾按键");
                c.Seek(-1);c.Play();c.Tick(.05);c.Pause();double told=c.Time;c.Tick(1);Check(c.Time==told&&!c.Playing,"暂停");
                c.Scrub(.55);Check(!c.Playing&&Math.Abs(c.Time-c.Length*.55)<1e-7,"拖动定位");
                if(c.Length>0){c.Play();c.Tick(c.Length+1);Check(c.End&&!c.Playing,"结束停止");}
                if(c.End)Check(ring.Center==null,"末尾无残留范围");
                if(s.Extra)Check(CoPaths(z,p,s,true).Length==0,"触发分支不叠到主波");
            }
            phase="界面";
            var item=IceBookmark.Default(z)!;Check(item!=null&&!item.Spawn.Optional&&item.Stage.id==z.id,"默认固定路线");
            var body=Practice(z);Arrange(body);
            var graph=Desc<IceRouteView>(body).Single();var cl=graph.Clock;
            Check(graph.ActualWidth>=200&&graph.ActualHeight>=120,"图面尺寸");
            if(cl.Length>0){
                Press(body,"播放");Check(cl.Playing,"可播放");cl.Tick(.15);Press(body,"暂停");Check(!cl.Playing,"可暂停");Press(body,"重置");
                Press(body,"下一步");Check(cl.Order>=0,"可步进");Press(body,"上一步");Check(cl.Order<0,"可退回");
            }
            if(!cl.Spawn.Extra){
                Press(body,"同波路线");Arrange(body);
                Check(graph.Others.All(t=>t.Spawn.wave==cl.Spawn.wave&&!t.Spawn.Extra),"不串波");
            }
            Press(body,"站位");Arrange(body);Check(graph.Study!=null,"本局站位");
            Press(body,"对策");Arrange(body);
            Press(body,"含可选");Arrange(body);
            Check(!Desc<IceRouteView>(body).Single().Clock.Spawn.Optional,"实际筛选");
            var primary=Details(level);Arrange(primary,502,632);
            Check(Desc<Button>(primary).Any(x=>x.Content is TextBlock t&&t.Text.Contains("出怪图")),"保留外站入口");
            if(z.id is "ro3_n_3_2" or "ro3_e_5_4" or "ro3_t_1" or "ro3_ev_7" or "ro3_b_4_b" or "ro3_n_2_1" or "ro3_n_4_8"){
                var choice=routes.FirstOrDefault(q=>z.id switch{
                    "ro3_n_2_1"=>m.Path(q.spawn).Transfers>0,"ro3_b_4_b"=>q.unit.Immobile,
                    "ro3_n_4_8"=>m.Path(q.spawn).Steps.Any(x=>x.cmd=="WAIT_CURRENT_FRAGMENT_TIME"),
                    "ro3_n_3_2"=>q.spawn.route==27,_=>!q.spawn.Optional})??routes[0];
                var route=m.Path(choice.spawn);
                int op=Array.FindIndex(route.Steps,x=>x.cmd=="DISAPPEAR");
                if(op<0)op=Array.FindIndex(route.Steps,x=>x.cmd.StartsWith("WAIT"));
                var sample=Practice(z,false,0,new IceBookmark(z,choice.unit,choice.spawn,op));
                render(sample,"all-"+z.id,864,552);
            }
            int ns=z.entries.Sum(p=>p.schedule.Length);
            empty+=z.entries.Sum(p=>p.schedule.Count(t=>t.blankOption));
            entries+=z.Main.Length;schedules+=ns;calls+=routes.Length;conditions+=routes.Length-mandatory.Length;checks+=local;
            evidence.Add(new{z.id,z.name,z.kind,z.layout,checks=local,main=z.Main.Length,all=z.entries.Length,commands=ns,instances=routes.Length,fixedCount=mandatory.Length});
            test(true,$"全图 · {z.id} {z.kind} {z.name} · {ns} 条出场记录，{routes.Length} 个候选实例");
        }
        test(placements.Complete(calls,Catalog.Stages.Length),"全图 · 本格站位与逐格四向遍历一致，拒绝不适用位置，圈内外按关内配置");
        test(dangers.Count==Enum.GetValues<IceThreat.Mode>().Length&&shapeNames.Count>=90&&dangerPrograms>0&&dangerStamps>0,"全图 · 敌人、光环、溅射和死亡条件分开");
        test(entries==520&&schedules==3604&&calls==4978&&conditions==1985&&empty==250,"全图 · 分关出兵与可选项总量");
        test(paths.Count==2257&&portals.Count==250&&hidden>0&&absolute>0&&disappear>0,"全图 · 分段行进、隐身等待、片段定时");
        foreach(string id in new[]{"ro3_n_3_2","ro3_e_3_2"}){
            var z=source.stages[id];var v=z.entries.SelectMany(p=>p.schedule).Where(x=>!x.Extra).ToArray();
            test(v.Length==27&&v.Count(x=>x.wave==0&&x.fragment==7&&x.pack!=null)==5&&v.Where(x=>x.route>=27&&x.route<=31).All(x=>x.Optional)&&v.Any(x=>x.blankOption),id+" · 28 条主波含一条空项，随机包五条均可选");
        }
        foreach(string id in new[]{"ro3_b_4","ro3_b_4_b"}){
            var z=source.stages[id];var p=z.entries.Single(x=>x.Immobile);var s=p.schedule.Single();var pin=new IceBookmark(z,p,s,-1);
            test(s.route==1&&z.Terrain.Path(s).Steps[0].time==999&&!pin.Waits&&pin.Entries.Length==1,id+" · 自缚保留 999 参数，Tab 不报倒数");
        }
        test(before==JsonSerializer.Serialize(run),"全图 · 关卡浏览不污染本局");
        File.WriteAllText(Path.Combine(root,"intel-coverage.json"),JsonSerializer.Serialize(new{checks,placements=placements.Summary(),envelopes=new{dangers,units=shapeNames.Count,dangerPrograms,dangerStamps},entries,schedules,calls,conditions,empty,paths=paths.Count,portals=portals.Count,hidden,absolute,disappear,levels=evidence}));
    }
}
