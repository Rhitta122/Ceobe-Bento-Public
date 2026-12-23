using BG=Tide.BossGuide;
namespace Tide;
internal static class BossTests {
    internal static void VerifySquad(Action<bool,string> ok){
        // Synthetic names only. No captured art or user screenshot is saved.
        var roster=new[]{"新约能天使","伊内丝","逻各斯","克洛丝","桃金娘","玛恩纳","艾拉","卡缇","纯烬艾雅法拉","安赛尔","黍","锏","夜莺"};
        var labels=new DrawingVisual();
        using(var dc=labels.RenderOpen()){
            dc.DrawRectangle(Brushes.LightGray,null,new Rect(0,0,1600,900));
            dc.DrawRectangle(Brushes.DarkOrange,null,new Rect(1260,818,314,78));
            var type=new Typeface(new FontFamily("Microsoft YaHei"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
            int at=0;
            foreach(int x in new[]{347,825,1337}){
                int length=x==825?5:4;
                for(int i=0;i<length;i++){
                    int y=(length==4?260:178)+154*i;
                    dc.DrawRectangle(Brushes.DarkSlateGray,null,new Rect(x-219,y-68,368,94));
                    dc.DrawRectangle(Brushes.Black,null,new Rect(x-199,y,349,26));
                    var text=new FormattedText(roster[at++],System.Globalization.CultureInfo.GetCultureInfo("zh-CN"),
                        FlowDirection.LeftToRight,type,19,Brushes.White,1);
                    dc.DrawText(text,new Point(x+1,y));
                }
            }
        }
        var image=new RenderTargetBitmap(1600,900,96,96,PixelFormats.Pbgra32);image.Render(labels);image.Freeze();
        var result=Task.Run(()=>RosterReader.ReadFrame(image,Array.Empty<Box>(),true)).GetAwaiter().GetResult();
        ok(result.Source=="编队"&&result.Eligible&&result.Names.Length>=10&&result.Names.All(roster.Contains),
            "手动编队识别 · 合成姓名图 "+result.Names.Length+"/13 · 无额外人名");
        var ticket=Task.Run(()=>RosterReader.ReadFrame(image,new[]{new Box("确认招募",90,150,95,24)},true)).GetAwaiter().GetResult();
        ok(ticket.Source=="招募列表"&&!ticket.Eligible,"招募标志阻止误认编队，即使同时出现多名干员");
    }
    internal static void Check(Action<bool,string> ok){
        VerifySquad(ok);
        ComboChecks(ok);
        ReplayHintsTests.Check(ok);
        var all=BG.Actors;
        ok(all.Count>=443&&all.Values.Sum(a=>a.moves.Length)>=978&&all.Values.All(a=>BG.Jobs.Contains(a.job)&&
            a.stars is >=1 and <=6&&a.moves.All(m=>m.name!=""&&m.phase>=0&&m.phase<=BG.Top(a))),
            "本地干员和技能逐个检查职业、星级、解锁阶段");
        ok(BG.Routes.Length==4&&BG.Routes.All(p=>Catalog.Stages.Count(s=>s.id==p.id&&s.name==p.title)==1&&
            p.sequence.Length>=3&&p.refs.Length>=2&&p.ending is 2 or 3),
            "二三结局与各自变体按实际关卡 ID 配对");
        ok(BG.Plays.Length>=120&&BG.Plays.All(p=>all.TryGetValue(p.name,out var a)&&p.slot>=0&&p.slot<=a.moves.Length&&
            (p.slot==0?a.moves.Length==0:p.phase>=a.moves[p.slot-1].phase)&&p.phase<=BG.Top(a)&&p.roles.Length>0&&p.tip!=""),
            "对策逐项检查技能序号、所需精英阶段与使用条件");
        ok(BG.Aliases.Values.All(all.ContainsKey)&&BG.Canon(" 异德 ")=="缄默德克萨斯"&&BG.Canon("Mon3TR")=="Mon3tr"&&
            BG.Canon("凯尔希·思衡托")!="凯尔希"&&BG.Canon("新能")=="新约能天使","常用简称、异格与本体区分，不能截短");
        var r=new Run();
        ok(BG.Resolve(r)==null&&!BG.Active(r),"空白探索不猜结局");
        r.Difficulty=11;
        ok(!BG.Active(r)&&BG.Difficulty(r.Difficulty).Contains("查阅"),"低于 N12 不给高难券面处方");
        foreach(int level in new[]{12,13,14,15}){
            r.Difficulty=level;ok(BG.Active(r),"允许 N"+level+" 读取本局打法");
        }
        foreach(var route in BG.Routes){
            r.StageId=route.id;r.BossGoal="";
            ok(BG.Resolve(r)?.Exact==route,"跟随关名 · "+route.title);
            r.BossGoal=route.ending.ToString();
            ok(BG.Resolve(r)?.Exact==route,"同线自动收窄 · "+route.title);
        }
        r.BossGoal="2";r.StageId="ro3_b_6_b";
        ok(BG.Resolve(r) is {Wood:true,Known:false},"指定结局时忽略另一条线的旧关卡");
        r.BossGoal="ro3_b_5";
        ok(BG.Resolve(r)?.Exact?.title=="萨米之熵","明确选择具体关卡时固定目标");
        r.BossGoal="ro3_b_6_b";var target=BG.Resolve(r)!;
        r.Roster=new(){"异德","伊内丝","纯烬艾雅法拉","锏","甲乙丙"};
        r.Team=new(){"芬","缄默德克萨斯","伊内丝"};
        var plan=BG.Build(r,target);
        ok(plan.Unknown==4&&plan.Selected.Count==5&&plan.Unrated.SequenceEqual(new[]{"甲乙丙"})&&plan.Cover("反隐")==0,
            "合并编队与已招，别名去重，未知姓名不推断，伊内丝未精二不算反隐");
        ok(BG.Build(r,target,true).Cover("续航")==0&&plan.Cover("续航")==2,"替补奶妈不能算在现用编队");
        ok(plan.Selected.Values.All(p=>p.phase<=1),"未核精英阶段不派发三技能");
        r.HudStats["希望"]="3/8";
        var choices=BG.RankTicket(r,plan,"先锋",0);
        var promote=choices.Single(x=>x.Person.name=="伊内丝");
        ok(promote is {Promote:true,Cost:3,Enough:true}&&promote.Gains.Contains("补反隐")&&
            choices.All(x=>x.Person.job=="先锋")&&choices.All(x=>x.Person.name!="芬"),"先锋券比较进阶补反隐与首招，排除已招低星");
        ok(BG.RankTicket(r,plan,"先锋",2).Single(x=>x.Person.name=="伊内丝").Cost==0&&
            BG.RankTicket(r,plan,"先锋",1).Single(x=>x.Person.name=="伊内丝").Cost==2,"特训免费进阶与职业减免");
        r.HudStats["希望"]="1";
        ok(!BG.RankTicket(r,plan,"先锋",0).Single(x=>x.Person.name=="伊内丝").Enough,"余额不足不把进阶当可执行");
        r.HudStats.Clear();
        ok(BG.RankTicket(r,plan,"先锋",0).Single(x=>x.Person.name=="伊内丝").Check,"希望未知不冒充付得起");
        r.HudStats["希望"]="3/8";
        ok(BG.Confirm(r,promote)&&!BG.Confirm(r,promote)&&BG.Rank(r,"伊内丝")==2&&DraftGuide.Hope(r)==null,
            "确认进阶一次，余额待核且不重复招募");
        var after=BG.Build(r,target);
        ok(after.Cover("反隐")==2&&BG.RankTicket(r,after,"先锋",0).All(x=>x.Person.name!="伊内丝"),
            "精二伊内丝补反隐，已进阶不再推荐");
        var tickets=BG.ReadOffers("桃金娘=1 +极境 *凛御银灰 *锏=4 未知 +芬 芬",out var ignored);
        ok(tickets.Length==3&&ignored.Length==3&&tickets.Single(t=>t.Name=="极境").Direct,"券面限定、价格覆盖和矛盾输入隔离");
        var picks=BG.RankTicket(r,after,"先锋",0,tickets);
        ok(picks.Length==3&&picks.Single(p=>p.Person.name=="凛御银灰") is {Temporary:true,Cost:0,Enough:true}&&
            picks.Single(p=>p.Person.name=="桃金娘").Cost==1&&picks.Single(p=>p.Person.name=="极境").Direct,"仅列实际候选，临招和修改价格分别生效");
        ok(!BG.RankTicket(r,after,"先锋",0,Array.Empty<BG.Ticket>()).Any(),"无效券面不擅自扩展为全职业");
        r.Roster.Remove("伊内丝");r.Team.Remove("伊内丝");BG.TrimState(r);
        ok(!r.Elite.ContainsKey("伊内丝"),"移除后清除精英记录");
        r.Done=true;ok(!BG.Active(r)&&BG.RankTicket(r,after,"先锋",0).Length==0,"已结算局不再生成抓位动作");
        var one=new Run{Difficulty=15,Roster=new(){"缄默德克萨斯"},Elite=new(){{"缄默德克萨斯",2}}};
        var single=BG.Build(one,target);
        ok(single.Selected.Count==1&&!(single.Cover("对空")>0&&single.Cover("法伤")>0),"同一干员一次仅使用一个技能");
        Box At(string value,int y)=>new(value,80,y,80,22);
        var screen=new[]{At("伊内丝",210),At("编队",20),At("凛御银灰",270)};
        ok(RosterReader.Identify(screen,1280,720,false) is {Eligible:true,Names.Length:2},"有编队标题和多个完整名字才进候选");
        Box[] ListWith(params string[] labels)=>new[]{At("伊内丝",210),At("桃金娘",275),At("维什戴尔",340)}
            .Concat(labels.Select((v,i)=>At(v,20+i*32))).ToArray();
        foreach(var pair in new[]{
            new[]{"潮迹","选择窗口","本局已招","已编队10","移出编队"},
            new[]{"加入编队","识别名单","看抓位","本局干员"},
            new[]{"试排编队","按本局可用","进阶","核对券面"},
            new[]{"登记首招","识别券面","登记进阶","首招51，编队11"}
        }){
            ok(new[]{true,false}.All(manual=>RosterReader.Identify(ListWith(pair),1280,720,manual) is
                {Source:RosterReader.AssistantView,Eligible:false,Names.Length:0}),"助手内容不进入编队或券面 · "+pair[0]);
        }
        ok(new[]{"加入编队","移出编队","试排编队","已编队10","首招51，编队11"}.All(t=>
            RosterReader.Identify(ListWith(t),1280,720,false) is {Eligible:false,Names.Length:0}),"单个操作按钮和统计栏不能冒充编队标题");
        ok(RosterReader.Identify(ListWith("开始行动","移出编队"),1280,720,false) is
            {Source:"编队",Eligible:true,Names.Length:3},"游戏的开始行动仍能确认名单来源");
        ok(RosterReader.Identify(ListWith("确认招募","登记进阶"),1280,720,true) is
            {Source:"招募列表",Eligible:false,Names.Length:3},"真实招募提示不因单个相似词丢失");
        ok(!RosterReader.Identify(screen.Append(At("招募",310)).ToArray(),1280,720,true).Eligible,"招募列表优先排除，不能当作已招");
        ok(!RosterReader.Identify(new[]{At("伊内丝",220)},1280,720,false).Eligible,"孤立姓名不进自动候选");
        var rearrange=new Run{Difficulty=15,BossGoal="ro3_b_5_b",Team=new(){"伊内丝","涤火杰西卡"},
            Roster=new(){"锏","提丰"},Elite=new(){{"涤火杰西卡",2},{"锏",2},{"提丰",1}}};
        string Route(bool field)=>string.Join(" ",BossTactics.Sequence(BG.Build(rearrange,BG.Resolve(rearrange)!,field)).Select(x=>x.Text));
        ok(!Route(true).Contains("锏")&&Route(false).Contains("锏前半守下路"),"虚无之偶 · 上阵名单没有锏时不安排她换线");
        BG.SetRank(rearrange,"锏",1);
        ok(!Route(false).Contains("锏前半守下路"),"未精二时不提示锏三技能转线");
        BG.SetRank(rearrange,"锏",2);rearrange.BossGoal="ro3_b_5";
        ok(!Route(false).Contains("锏前半守下路"),"萨米之熵不照搬虚无之偶的出口换防");
        var pieces=new Run{Difficulty=15,BossGoal="ro3_b_6_b",Team=new(){"望","玛恩纳","伊内丝"},
            Roster=new(){"新约能天使"},Elite=new(){{"望",2},{"玛恩纳",2},{"新约能天使",2}}};
        string Notes(bool squad)=>string.Join(" ",BossTactics.Sequence(BG.Build(pieces,BG.Resolve(pieces)!,squad)).Select(x=>x.Text));
        ok(Notes(false).Contains("在敌人脚下落子")&&Notes(false).Contains("左路可用新约能天使")&&
            !Notes(true).Contains("新约能天使"),"哨兵 · 右侧落子后分兵清线要检查上阵名单");
        {
            var shot=new Run{Difficulty=15,BossGoal="ro3_b_6_b",Team=new(){"新约能天使"},Elite=new(){{"新约能天使",1}}};
            string Fire()=>string.Join(" ",BossTactics.Sequence(BG.Build(shot,BG.Resolve(shot)!,true)).Select(s=>s.Text));
            ok(Fire().Contains("起手动作")&&Fire().Contains("20 技力")&&Fire().Contains("仇恨最高"),"精一新约能天使 S2 对齐设施窗口");
            BG.SetRank(shot,"新约能天使",2);ok(!Fire().Contains("起手动作"),"推荐 S3 不套二技能");
            BG.SetRank(shot,"新约能天使",1);shot.BossGoal="ro3_b_5";ok(!Fire().Contains("起手动作"),"萨米之熵不套设施");
        }
        BG.SetRank(pieces,"望",1);
        ok(!Notes(false).Contains("在敌人脚下落子"),"望未精二不安排三技能落子");
        var clipped=screen.Append(new Box("3/7",184,681,44,21)).ToArray();
        ok(RosterReader.Identify(clipped,1280,720,false) is {Expected:3,Names.Length:2},
            "人数识别看已上场数，不把编队上限当作漏读人数");
        var owe=new Run{Difficulty=15,BossGoal="3",Roster=new(){"伊内丝"},HudStats=new(){{"希望","3"}}};
        var prev=BG.RankTicket(owe,BG.Build(owe,BG.Resolve(owe)!),"先锋",0).Single(q=>q.Person.name=="伊内丝");
        owe.HudStats["希望"]="1";
        ok(!BG.Confirm(owe,prev)&&BG.Rank(owe,"伊内丝")==-1&&DraftGuide.Hope(owe)==1,
            "已更新余额时不允许照旧报价登记进阶");
        FieldNotes.Check(ok);
        foreach(var source in BossFilms.Cases){
            var e=source.Data;
            ok(!BossFilms.Matches(source.Part,e with{sha="wrong"})&&!BossFilms.Matches(source.Part,e with{finish=source.Part.seconds+3}),
                "原片时码与摘要绑定 · "+e.Key);
            var early=new AnnualStudy.Choice(BG.Actors[e.seen[0]].job,e.seen[0],"recruit",0,true,true,3,4);
            var up=early with{decision="promotion",cost=2,temporary=false,before=30,after=31};
            var p=source.Part with{draft=new[]{up,early with{@checked=false},early,
                early with{after=e.open},early with{selected="未上阵的候选"}}};
            ok(new BossFilms.Sample(p,e).Earlier().SequenceEqual(new[]{early,up}),
                "战前抓位保留临招与进阶，排除未核、未上场及开战之后的事件 · "+e.Key);
        }
    }
    static void ComboChecks(Action<bool,string> ok){
        var loanRun=new Run{Difficulty=15,BossGoal="2",HudStats=new(){{"希望","0"}}};
        var loanTeam=BG.Build(loanRun,BG.Resolve(loanRun)!);
        var loan=BG.RankTicket(loanRun,loanTeam,"医疗",0,BG.ReadOffers("touch",out _)).Single();
        ok(BG.Actors.Values.Count(a=>a.loan)==10&&loan is {Enough:true,Temporary:true,Cost:0}&&
            loan.Person.stars==5&&loan.Skill.slot==1&&loan.Person.name=="Touch"&&
            BG.RankTicket(loanRun,loanTeam,"医疗",0).All(p=>!p.Person.loan)&&BG.Confirm(loanRun,loan)
            &&BG.Members(loanRun).Contains("Touch"),"同名临招只取萨米版，必须在券面出现，可低希望入队");
        ok(BG.Canon("莫菲斯")=="莫菲丝"&&BG.Canon("初雪")=="初雪"&&BG.Canon("萨米初雪")=="圣聆初雪"
            &&BG.Canon("天猫")=="凯尔希·思衡托"&&BG.Canon("火陈")=="赤刃明霄陈","杂谈简称保留干员本体");
        ok(DraftGuide.Rows(7,15,0).Length==DraftGuide.SourceTimes.Length+1&&DraftGuide.SourceTimes.SequenceEqual(
            DraftGuide.SourceTimes.Distinct().OrderBy(x=>x))&&DraftGuide.SourceTimes.All(t=>t>0&&t<2795),
            "连打实录按原片顺序链接并且不越过片尾");
        var r=new Run{Difficulty=15,BossGoal="ro3_b_6_b",HudStats=new(){{"希望","7"}}};
        void Set(params string[] names){
            r.Roster=names.ToList();r.Elite=names.ToDictionary(n=>n,_=>2);
        }
        BG.Plan Plan()=>BG.Build(r,BG.Resolve(r)!);
        BG.Pick[] Picks(string text)=>BG.RankTicket(r,Plan(),"术师",0,BG.ReadOffers(text,out _));
        Set("维什戴尔");
        ok(Plan().Selected["维什戴尔"].slot==3,"只有维什戴尔时保留三技能的独立爆发");
        Set("维什戴尔","新约能天使");
        ok(Plan().Selected["维什戴尔"].slot==2,"哨兵已有独立爆发才让维什戴尔守右");
        Set("新约能天使","赤刃明霄陈","凯尔希·思衡托","伊内丝");
        var first=Picks("莫菲斯 萨米初雪");
        ok(first.First().Person.name=="圣聆初雪"&&first.First().Skill.slot==2&&first.First().Enough,
            "正面队首招对比圣聆初雪与莫菲丝，按精一清线");
        r.BossGoal="ro3_b_5_b";
        Set("凯尔希·思衡托","圣聆初雪");
        ok(Plan().Selected.Values.All(p=>p.slot==3)&&Plan().Cover("截冲")==0,
            "木裂转场技能无法代替专门截冲");
        r.BossGoal="3";
        ok(Plan().Selected["圣聆初雪"].slot==2,"只知三结局不套用木裂技能");
        r.BossGoal="ro3_b_6_b";
        Set("望","冻河","凯尔希·思衡托");
        ok(!Picks("+莫菲丝").Single().Gains.Contains("追击时左路接防"),"单有队友不推断左路压力");
        r.SentinelPressure=true;
        var hand=Picks("+莫菲丝 +圣聆初雪").First();
        ok(hand.Person.name=="莫菲丝"&&hand.Skill.slot==3&&hand.Gains.Contains("追击时左路接防")&&hand.Score>0&&Plan().Cover("反隐")==0,
            "望队追击且左路持续受压，直升莫菲丝可分伤，不记为反隐");
        ok(!Picks("莫菲丝").Single().Gains.Contains("追击时左路接防"),"普通首招不能提前使用卡尔顿三技能");
        r.HudStats["希望"]="1";
        ok(!Picks("+莫菲丝").Single().Enough,"受压状态不跳过希望检查");
        BG.SetRank(r,"冻河",1);
        ok(!Picks("+莫菲丝").Single().Gains.Contains("追击时左路接防"),"冻河未进阶不假设追击组合可用");
        r.DeploymentLimit=6;
        ok(SamiCombos.Hints(Plan(),r).First().Contains("上限 6")&&BG.Members(r).Length==3,"部署上限与已招人数分开");
        r.DeploymentLimit=100;
        ok(SamiCombos.Cap(r)==0,"异常部署上限按未知处理");
    }
}
