using I=Tide.IceIntel;
namespace Tide;
public sealed partial class Shell{
    void IceIntelTest(Action<bool,string> test,Action<UIElement,string,int,int> render,string path){
        var s=I.All.stages[I.Sentinel];var m=I.All.stages[I.Wood];
        var c=s.Primary;var elk=m.Primary;
        test(s.layout=="level_rogue3_b-6-b"&&m.layout=="level_rogue3_b-5","敌情 · 两关变体独立匹配");
        test(c.id=="enemy_2056_smedzi"&&c.Blink&&c.local.speed==0&&c.schedule.Length==1&&c.schedule[0].route==4,"敌情 · 只有 R4 产生克雷松，展示操作 R5 不生成第二个首领");
        test(elk.id=="enemy_2055_smlead"&&!elk.Blink&&elk.schedule.Single().route==12&&elk.local.speed==1.1,"敌情 · 木裂按 R12 步行");
        var a=new IceRouteView(s,c,c.schedule[0]);var b=new IceRouteView(m,elk,elk.schedule[0]);
        test(a.Route.Steps.Length==73&&a.Route.Waits==25&&a.Route.Steps.Count(q=>q.cmd=="MOVE")==48&&!a.Trace&&a.Jump,"敌情 · 闪现与等待分离");
        test(a.NextWait()==0&&a.Position==-1&&a.Location.SequenceEqual(new[]{7,6}),"敌情 · 开场等待在 H7");
        var stops=new List<string>();
        for(int j=0;j<25;j++){
            a.Seek(a.NextWait());var x=a.Location;
            stops.Add(((char)(x[0]+65)).ToString()+(x[1]+1)+" "+IceText(a.Route.Steps[a.Position].time!.Value));
        }
        test(stops.Select(x=>x.Split(' ')[0]).Distinct().Count()==15&&stops.Take(6).SequenceEqual(new[]{"H7 0.5","H12 25","D12 25","B11 30","E10 35","D9 5"}),"敌情 · 25 次停留分布 15 个格位，前六次与出怪图一致");
        test(stops.Skip(17).SequenceEqual(new[]{"E10 6","E4 6","E10 6","E4 6","E4 12","E10 6","E10 12","H7 100"}),"敌情 · 反复到访 E10 与 E4 分别保留");
        test(b.Trace&&!b.Jump&&b.Route.Steps.Length==6&&b.NextWait()==-1&&b.Route.Steps.All(q=>b.Route.walk!.Any(pt=>pt.SequenceEqual(q.at!))),"敌情 · 木裂静态可行路径经过 6 个检查点，不输出停留");
        var f=m.entries.Single(x=>x.name=="寒霜");
        test(f.Air&&f.normal==null&&f.Known.Single().radius==2.5&&f.schedule.Select(x=>x.fromWave).SequenceEqual(new double?[]{57,100}),"敌情 · 两批寒霜无普攻，2.5 是光环");
        test(c.normal?.targets==2&&s.entries.Single(x=>x.extra).schedule.All(x=>x.hidden=="totem1"&&x.Optional),"敌情 · 双目标、可选图腾组");
        test(Math.Abs(I.Growth(12,4)!.Value-1.4641)<1e-8&&I.Growth(-1,4)==null&&I.Growth(15,0)==null,"敌情 · 逐层成长需要层数和难度");
        string original=JsonSerializer.Serialize(run);
        render(IntelCard(s,false,null,1),"intel-sentinel",568,655);
        render(IntelCard(m,false,null,1),"intel-wood",502,668);
        render(IntelCard(s,false,null,0),"intel-mechanics",532,845);
        render(IntelCard(m,false,null,2),"intel-number",489,511);
        render(Details(Catalog.Stages.First(x=>x.id==I.Sentinel)),"intel-desk",592,644);
        test(original==JsonSerializer.Serialize(run),"敌情 · 看数值和路线不记账");
        IEnumerable<T> Elements<T>(DependencyObject root)where T:DependencyObject{
            if(root is T e)yield return e;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var item in Elements<T>(VisualTreeHelper.GetChild(root,i)))yield return item;
        }
        static void Layout(UIElement body,int w,int h){
            body.Measure(new Size(w,h));body.Arrange(new Rect(0,0,w,h));body.UpdateLayout();
        }
        void Click(UIElement body,string prefix){
            var btn=Elements<Button>(body).FirstOrDefault(x=>x.Content is TextBlock label&&label.Text.StartsWith(prefix));
            if(btn==null||!btn.IsEnabled)throw new Exception("推演缺少可用按钮 "+prefix);
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));body.UpdateLayout();
        }
        // Use the same selector, clock, click handler and drawing objects as the lab.
        IceRouteView ThreatPreview(I.StageData doc,string foe,int at,out UIElement lab){
            var item=ListRoutes(doc).First(k=>k.unit.id==foe);
            lab=Practice(doc,false,0,new IceBookmark(doc,item.unit,item.spawn,-1));Layout(lab,944,560);
            var view=Elements<IceRouteView>(lab).Single();view.Seek(at);Click(lab,"敌方范围");Layout(lab,944,560);return view;
        }
        var sph=ThreatPreview(s,c.id,3,out var previewBoss);
        test(sph.Exposure.Profile is {Kind:IceThreat.Mode.Shot,Range:3.5}&&sph.Exposure.InCircle(new[]{7,8})&&
            !sph.Exposure.InCircle(new[]{7,7})&&sph.Clock.Summary.StartsWith("H12")&&sph.Exposure.Caption(null).Contains("两人"),
            "哨兵 · H12 半径 3.5 格包含 H9，不含 H8，按双目标核对");
        render(previewBoss,"lab-sentinel-reach",944,560);
        Click(previewBoss,"下次停留");
        test(sph.Clock.Summary.StartsWith("D12")&&!sph.Exposure.InCircle(new[]{7,8})&&sph.Exposure.InCircle(new[]{3,8}),
            "哨兵 · 范围随闪现更新，不滞留在 H12");
        Click(previewBoss,"收起范围");
        test(sph.Exposure.Center==null&&sph.Exposure.Caption(null)=="","哨兵 · 收起范围保留停留次序");
        var frost=ThreatPreview(m,"enemy_2055_smlead",0,out var previewCold);
        var beforeBoundary=frost.Clock.View(frost.Clock.Time);
        test(frost.Clock.Position==new Point(2,2)&&beforeBoundary!=null&&
            (beforeBoundary.Value-new Point(4,2)).Length>2&&frost.Exposure.InCircle(new[]{2,4}),
            "木裂 · 斜移至 C3 手动停格使用确切格心，不能把两格外的 C5 舍去");
        test(frost.Exposure.Profile is {Kind:IceThreat.Mode.Cold,Range:2}&&frost.Exposure.InCircle(new[]{2,4})&&
             !frost.Exposure.InCircle(new[]{3,4})&&frost.Exposure.Caption(null).Contains("4.5 秒")&&
             frost.Clock.Summary.Contains("C3"),"木裂 · 寒冷光环以途经位置为圆心，区分持续和转态");
        render(previewCold,"lab-wood-reach",944,560);
        frost.Clock.Scrub(1);test(frost.Exposure.Center==null,"木裂 · 末尾不沿用寒冷圈");
        var drone=ThreatPreview(m,"enemy_1042_frostd",0,out var previewSlow);
        test(drone.Exposure.Profile is {Kind:IceThreat.Mode.Slow,Range:2.5}&&drone.Clock.Foe.normal==null&&
            drone.Exposure.Caption(null).Contains("无普攻"),"寒霜 · 减攻速与普通攻击分开");
        render(previewSlow,"lab-slow",944,560);
        var ghost=ThreatPreview(s,"enemy_1070_iced",0,out var previewAim);
        Click(previewAim,"假设目标");ghost.HitCell(new[]{2,1});
        test(ghost.Exposure.Aiming&&!ghost.Exposure.Targeted,"虚幻 · 圈外试放不改变路径位置");
        ghost.HitCell(new[]{7,9});
        test(ghost.Exposure.Targeted&&ghost.Exposure.Splash(new[]{6,10})&&!ghost.Exposure.Splash(new[]{6,7})&&ghost.Clock.Position==new Point(8,7)&&
             ghost.Exposure.Profile is {Kind:IceThreat.Mode.IceBomb,Range:2.5},"虚幻 · 黄色溅射围绕假定目标，不按敌人位置画九格");
        render(previewAim,"lab-ice-bomb",944,560);
        Click(previewAim,"下一步");
        test(!ghost.Exposure.Aiming&&!ghost.Exposure.Targeted&&ghost.Exposure.Probe==null,"虚幻 · 时间轴调整后清除临时目标");
        var guard4=s.entries.First(t=>t.id=="enemy_1017_defdrn");
        var shield=s.entries.First(t=>t.id=="enemy_1355_mrfly_2");
        test(IceThreat.Pick(guard4) is {Kind:IceThreat.Mode.Protect,Range:2.5}&&IceThreat.Pick(shield)?.Title=="法抗光环"&&
            IceThreat.Pick(m.entries.First(t=>t.id=="enemy_1067_snslime_2")) is {Kind:IceThreat.Mode.Death,Range:1.65},
            "哨兵与萨米之熵 · 防御与法抗光环只作用其他敌人，死亡爆炸另标");
        foreach(var z in new[]{s,m}){
            var body=Practice(z);string name=z==s?"sentinel":"wood";
            Layout(body,944,560);var v=Elements<IceRouteView>(body).Single();var clk=v.Clock;
            render(body,"lab-"+name,944,560);
            Click(body,"播放");test(clk.Playing,z.name+" · 播放启动");
            clk.Tick(.1);Click(body,"暂停");double frozen=clk.Time;clk.Tick(3);
            test(!clk.Playing&&frozen==clk.Time&&frozen>0,z.name+" · 暂停不偷走等待时间");
            clk.Speed=4;Click(body,"播放");clk.Tick(.5);Click(body,"暂停");
            test(Math.Abs(clk.Time-frozen-2)<.00001,z.name+" · 四倍速");
            Click(body,"重置");Click(body,"下一步");test(clk.Order==0,z.name+" · 逐步定位");
            if(z==s){
                Click(body,"下次停留");test(clk.Order==3&&clk.Summary.Contains("H12")&&clk.Summary.Contains("25 秒"),"哨兵 · 第二次停留 H12");
                Click(body,"18     E10");test(clk.Order==56&&clk.Marker=="18"&&clk.Summary.Contains("第 2 次"),"哨兵 · 回访 E10 独立定位");
                render(body,"lab-repeat",1024,638);
                test(v.Tags.Select(t=>t.Number).SequenceEqual(new[]{18,19})&&v.Tags[0].Text=="18 · 6s"&&
                    !v.Tags[0].Box.IntersectsWith(v.Tags[1].Box),"哨兵 · 回访 E10 时当前和下一停分别标注，同格不叠加");
                var aimTag=v.Tags[1];
                Click(body,"播放");
                test(v.HitWait(new Point(aimTag.Box.X+5,aimTag.Box.Y+5))&&!clk.Playing&&clk.StopNumber==19&&clk.Summary.Contains("E4"),
                    "哨兵 · 点秒数直接暂停定位到第 19 次");
                Click(body,"18     E10");
                var layoutOk=true;
                foreach(var freeze in clk.Stops){
                    clk.Seek(freeze.op);
                    foreach(double size in new double[]{14,19,27,35,49}){
                        var region=new Rect(0,0,size*13,size*9);
                        Point Px(Point pt)=>new((pt.X+.5)*size,(8.5-pt.Y)*size);
                        var labels=IceWaitLabels.Layout(clk,size,region,Px,new[]{Px(freeze.Center)});
                        layoutOk&=labels.Length>0&&labels[0].Number==clk.StopNumber&&labels.All(t=>region.Contains(t.Box))&&
                            labels.Select(v=>v.Stop.Cell).Distinct().Count()==labels.Length&&
                            labels.All(t=>!labels.Any(u=>t!=u&&u.Box.IntersectsWith(t.Box)));
                    }
                }
                test(layoutOk,"哨兵 · 25 次停留 × 5 档尺寸，优先标出当次且不越界、不堆叠");
                Click(body,"18     E10");
                var reps=new List<int>();
                for(int i=0;i<6;i++){v.OnTile!.Invoke(new[]{4,9});reps.Add(clk.StopNumber);}
                test(reps.SequenceEqual(new[]{20,23,24,5,18,20}),"同格 E10 · 按到访切换，区分第 23 和 24 次");
                v.OnTile!.Invoke(new[]{2,0});test(clk.StopNumber==20,"非路线格不跳步");
                Click(body,"切换指令");test(Elements<Button>(body).Any(x=>x.Content is TextBlock k&&k.Text.StartsWith("73 ")), "哨兵 · 展开全部 73 条");
            }
            clk.Scrub(.35);double at=clk.Time;int was=clk.Order;
            test(!clk.Playing&&Math.Abs(at-.35*clk.Length)<1e-5&&was>=0,z.name+" · 拖动定位后维持暂停");
            int count=ListRoutes(z).Length;
            test(count==z.entries.SelectMany(t=>t.schedule).Sum(t=>t.count),z.name+" · 每条出兵分开计次，保留可选分支");
            var batch=ListRoutes(z).First(t=>t.spawn.Instance==1);
            test(Math.Abs((batch.spawn.Start??0)-(batch.spawn.fromWave??0)-batch.spawn.interval)<.001,z.name+" · 同一指令第二只按间隔偏移");
            Click(body,"同波路线");
            Layout(body,944,560);
            var x=Elements<IceRouteView>(body).Single();
            test(x.Clock==clk&&x.Clock.Order==was&&x.Clock.Time==at&&x.Others.Length>0&&!clk.Playing&&x.Others.All(q=>q.Spawn.wave==x.Clock.Spawn.wave&&!q.Spawn.Extra),z.name+" · 同波叠图不串波");
            render(body,"lab-wave-"+name,810,510);
            Click(body,"含可选");Layout(body,810,510);
            test(Elements<IceRouteView>(body).Single().Others.All(q=>!q.Spawn.Optional),z.name+" · 固定视图排除隐藏和随机");
        }
        var rr=new Run{Difficulty=15,Floor=6,StageId=s.id,BossGoal=s.id,Roster=new(){"伊内丝","圣聆初雪","维什戴尔","麒麟R夜刀"},Team=new(){"伊内丝","圣聆初雪"},Elite=new(){{"伊内丝",1},{"圣聆初雪",2},{"麒麟R夜刀",2}}};
        var st=new IceReach.Study(s,a.Clock){Team=true};
        {
            var garden=I.All.stages["ro3_b_6"];
            var gc=garden.entries.Single(p=>p.id==c.id);
            var demo=new IceReach.Study(garden,new IceMotion(garden,gc,gc.schedule.Single()));
            test(st.Power is {rank:2,sp:20,full:40,seconds:2.5,charged:5}&&st.Power.At=="E7","哨兵 · E7 二级设施 20 与 40 技力");
            test(demo.Power is {rank:1,sp:40,full:80,seconds:5,charged:10}&&demo.Power.At=="E7","同一敌人 · 园丁 E7 一级设施按 40 与 80 技力处理");
            test(IceReach.DeviceAt(m)==null&&!(st.Power! with {rank=1}).Matches(s)&&!st.Power.Matches(garden)&&!demo.Power!.Matches(s),"关卡变种或设施数据不符时拒用其他配置");
            demo.Facility=IceReach.Device.Charging;
            test(!demo.Open&&demo.Window==null&&demo.DeviceText.Contains("39/40"),"一级设施 · 39/40 仍不能开");
            demo.Facility=IceReach.Device.Charged;
            test(!demo.Open&&demo.Window==null&&demo.DeviceText.Contains("80 点可开 10 秒"),"一级设施 · 蓄力就绪仍未解除无敌");
            demo.Facility=IceReach.Device.Active;
            test(demo.Open&&demo.Window==5&&demo.DeviceText.Contains("最多 5 秒"),"一级设施 · 启动普通");
            demo.Facility=IceReach.Device.Boosted;
            test(demo.Open&&demo.Window==10&&demo.DeviceText.Contains("最多 10 秒"),"一级设施 · 启动蓄力");
        }
        st.Select(rr,"维什戴尔",3);test(st.Unit==null,"本轮已招但未编入时不当作出战");
        st.Team=false;st.Select(rr,"维什戴尔",3);
        test(st.Unit!=null&&st.UnknownRank&&st.Action==null,"精英未确认不假定三技能");
        st.Select(rr,"圣聆初雪",3);
        test(st.Data?.need-st.Data?.initial==18&&st.Level==7,"群山俯首 · 七级 18");
        st.Level=8;test(st.Data?.need-st.Data?.initial==17&&st.Data?.initial==36,"群山俯首 · 专一 36/53");
        st.Level=10;test(st.Data?.need-st.Data?.initial==8,"群山俯首 · 专三 8");
        a.Clock.Seek(3);
        test(st.Suggest()&&st.Covers(new[]{7,11})&&st.Tile!=null&&I.Cell(st.Tile)!="H12","哨兵 · 只从可部署高台寻找覆盖位置");
        test(!st.Place(new[]{4,6})&&!st.Place(new[]{-1,12})&&!st.Place(new[]{100,1}),"排除设施与界外试放");
        st.Current=50;test(st.ToReady==0&&st.Advice.Contains("无敌"),"哨兵 · 停留和已就绪不能取代破无敌");
        st.Facility=IceReach.Device.Active;st.Lead=2.5;st.Remaining=25;
        test(st.Advice.Contains("赶不上"),"哨兵 · 25秒配置停留未当成25秒输出");
        st.Facility=IceReach.Device.Charging;
        test(st.Window==null&&st.DeviceText.Contains("19/20")&&st.Advice.Contains("暂留"),"哨兵 · 19/20 不能开窗");
        st.Facility=IceReach.Device.Ready;
        test(st.Window==null&&!st.Open&&st.Advice.Contains("预开"),"哨兵 · 普通就绪不等于已破无敌");
        st.Facility=IceReach.Device.Charged;
        test(st.Window==null&&!st.Open&&st.DeviceText.Contains("5 秒")&&st.Advice.Contains("E7"),"哨兵 · 满蓄待手动");
        st.Facility=IceReach.Device.Boosted;
        test(st.Window==5&&st.Open&&st.Advice.Contains("2.5 秒余量"),"哨兵 · 满蓄按 5 秒扣 2.5 秒首击延迟");
        st.Remaining=1.5;test(st.Advice.Contains("赶不上"),"哨兵 · 手填较短的实际余量优先");
        st.SentinelPhase=1;test(st.Advice.Contains("重生"),"哨兵 · 重生期留技");
        st.SentinelPhase=2;st.Facility=IceReach.Device.Unknown;
        test(st.Advice.Contains("攻击提高"),"哨兵 · 重生后重新核承伤与设施");
        st.Facility=IceReach.Device.Active;st.Attacking=true;
        test(st.Advice.Contains("攻击动作"),"哨兵 · 攻击时不把下一次闪现写死");
        st.Attacking=false;st.Lead=.7;st.Remaining=25;
        test(st.Advice.Contains("1.8 秒")&&!st.Advice.Contains("25 秒"),"哨兵 · 实测余量上限减首击延时");
        st.Current=48;test(st.Advice.Contains("还差 2")&&st.Advice.Contains("待核")&&!st.Advice.Contains("秒余量"),"哨兵 · 缺少实测回复时只报技力差");
        st.Rate=0;test(st.Advice.Contains("零回复"),"哨兵 · 零回复不除以零");
        st.Rate=1;test(st.Advice.Contains("赶不上"),"哨兵 · 还需攒 2 秒加 0.7 秒首击，超出普通设施上限");
        st.Rate=2;test(st.Advice.Contains("0.8 秒余量")&&st.Advice.Contains("1.7 秒后"),"哨兵 · 同一窗口更快回复按实际输入试算");
        a.Clock.Seek(2);
        test(st.Advice.Contains("闪现途")&&!st.Advice.Contains("秒余量"),"哨兵 · 进入 H12 的闪现与 H12 等待分开核实");
        a.Clock.Seek(3);
        st.Current=double.NaN;test(st.ToReady==null,"非有限技力拒绝试算");
        st.Current=50;st.Realign();st.Current=45;st.Remaining=2;st.Attacking=true;st.SentinelPhase=1;st.Facility=IceReach.Device.Active;
        a.Clock.Seek(56);test(st.Realign()&&!st.Attacking&&st.Lead==null&&st.Rate==null&&st.Facility==IceReach.Device.Unknown&&st.SentinelPhase==null&&st.Current==null&&st.Remaining==null,"跨停留清除已填的临时状态，保留部署");
        {
            var probe=new IceReach.Study(s,a.Clock);
            var named=new Run{Roster=new(){"真言"},Elite=new(){{"真言",2}}};
            probe.Select(named,"真言",3);a.Clock.Seek(3);probe.Realign();
            var aims=IcePlacement.At(probe,IceThreat.Pick(c));
            test(aims.Length==6&&aims.Count(t=>t.Inside==false)==1&&aims[0] is {Id:"F9",Inside:false}&&
                probe.Pin(aims[0])&&probe.Covers(new[]{7,11})&&Math.Abs(aims[0].Distance-Math.Sqrt(13))<.0001,
                "哨兵 · 真言三技能覆盖 H12 的六个高台，只有 F9 格心在 3.5 格外");
            a.Clock.Seek(2);
            test(probe.Realign()&&probe.Here==null&&!probe.Pin(aims[0])&&IcePlacement.At(probe,IceThreat.Pick(c)).Length==0,
                "哨兵 · 换到闪现步骤不能沿用本格候选");
            a.Clock.Seek(3);probe.SentinelPhase=1;
            test(IcePlacement.At(probe,IceThreat.Pick(c)).Length==0,"哨兵 · 重生阶段不试站位");
            probe.SentinelPhase=2;probe.Attacking=true;
            test(IcePlacement.At(probe,IceThreat.Pick(c)).Length==0,"哨兵 · 实际攻击动作待核才重开试算");
        }
        st.Select(rr,"伊内丝",2);test(st.Unit!=null&&st.Action?.rank==1&&!st.Place(new[]{6,9}),"地面干员不能放到高台");
        var aim=new IceReach.Study(m,b.Clock){WoodPhase=2};
        test(aim.Advice.Contains("留爆发")&&aim.Advice.Contains("2 档"),"木裂 · 连续跨两档保留爆发");
        b.Clock.Seek(0);aim.Realign();aim.WoodPhase=null;aim.Select(rr,"圣聆初雪",3);
        var height=m.Terrain.grid.Length;int width=m.Terrain.grid[0].Length;
        var grid=Enumerable.Range(0,width*height).Select(i=>new[]{i/width,i%width}).Where(i=>IceReach.CanStand(m,aim.Unit!,i)).ToArray();
        test(grid.Any(i=>aim.Place(i)&&!aim.Covers(new[]{2,2}))&&aim.Advice.Contains("未覆盖 C3"),"木裂 · 即使没有停留也须核范围");
        test(grid.Any(i=>aim.Place(i)&&aim.Covers(new[]{2,2}))&&aim.Advice.Contains("冲刺"),"木裂 · 状态未填不报开技");
        aim.WoodPhase=0;aim.Current=90;aim.Remaining=3;aim.Lead=1;
        test(aim.MaxSp==53&&aim.ToReady==null&&aim.Advice.Contains("上限 53"),"木裂 · 读数比技能上限高，先核实读数");
        aim.Current=53;
        test(aim.Advice.Contains("2 秒余量"),"木裂 · 仅按实测窗口扣首击");
        test(aim.Action?.note.Contains("仅开技时")==true&&aim.Data?.duration==35,"圣聆初雪 · 三技能仅启动时诱导，持续 35 秒");
        aim.Remaining=60;aim.Lead=2.5;
        test(aim.Advice.Contains("重合约 32.5 秒"),"首击延时同时从可输出时长和按开技计时的持续时长扣除");
        aim.Current=48;aim.Rate=2.5;
        test(aim.Advice.Contains("4.5 秒后")&&aim.Advice.Contains("重合约 32.5 秒"),"木裂 · 攒技发生在开技前，不能从技能持续时间中再扣一次");
        aim.Lead=36;test(aim.Advice.Contains("技能末尾")&&!aim.Advice.Contains("秒余量"),"木裂 · 首击比持续更晚时不作持续输出承诺");
        aim.Lead=.2;aim.Direction=1;
        test(aim.Lead==null&&aim.Remaining==null&&aim.Current==48,"方向改变 · 先前的弹道与时长不可复用");
        aim.Direction=0;aim.Lead=.6;aim.Remaining=2;
        test(grid.Any(x=>!x.SequenceEqual(aim.Tile!)&&aim.Place(x))&&aim.Lead==null&&aim.Remaining==null,"部署位置改变 · 清除与先前距离有关的读数");
        aim.Pick(aim.Unit!.skills[1]);aim.WoodPhase=0;
        test(aim.Rate==null&&aim.Current==null&&!aim.RateAllowed,"换自动暖机技能时清除回速");
        test(IceTiming.Estimate(2,null,.5,3,null,15)==null&&IceTiming.Estimate(2,0,.1,1,null,null)==null&&
             IceTiming.Estimate(0,null,.5,3,null,15) is {Within:true,Overlap:2.5}&&
             IceTiming.Estimate(3,2,1,8,2.5,35) is {Within:false}&&
             IceTiming.Estimate(0,null,double.NaN,2,null,10)==null&&IceTiming.Estimate(2,1,1,20,null,null) is {First:3,Overlap:null},
             "时间试算 · 未知、零、无需攒技、刚好超时、非数和弹药");
        test(aim.Suggest()&&aim.Action?.slot==2&&aim.Data?.need==52,"圣聆初雪 · 二技能按七级暖机");
        test(grid.Any(i=>aim.Place(i)&&aim.Covers(new[]{2,2}))&&aim.Advice.Contains("52 技力"),"圣聆初雪 · 无现有技力读数时只报初始差");
        aim.Level=10;aim.Current=38;
        test(aim.Advice.Contains("还差 7")&&aim.Advice.Contains("自动暖机"),"圣聆初雪 · 二技能按手填技力与专精调整");
        b.Clock.Seek(5);b.Clock.Seek(6);test(b.Clock.End&&aim.Realign()&&aim.WoodPhase==null,"木裂 · 终点与冲刺重置");
        test(IceReach.Turn(new[]{1,2},1)==(2,-1)&&IceReach.Turn(new[]{1,2},3)==(-2,1),"朝向 · 上下旋转不颠倒");
        {
            var exp=new Run{Floor=2,Difficulty=15,StageId=m.id,BossGoal=m.id,
                Roster=new(){"圣聆初雪","阿米娅","黍"},Team=new(){"伊内丝","圣聆初雪","黍"},
                Elite=new(){{"圣聆初雪",1},{"阿米娅",2},{"黍",1},{"伊内丝",1}}};
            exp.HudStats["抗干扰指数"]="2";exp.HudStats["希望"]="8";
            var goal=BossGuide.Resolve(exp)!;
            var plan=BossGuide.Build(exp,goal);
            var ticket=new[]{new BossGuide.Ticket("圣聆初雪",Price:3)};
            var quoted=BossGuide.RankTicket(exp,plan,"术师",0,ticket).Single();
            test(quoted.Promote&&quoted.Enough&&BossGuide.Dispatch(exp,"圣聆初雪",true)&&
                !BossGuide.Dispatch(exp,"圣聆初雪",true),"先行一步 · 派出前在券上可进阶，重复登记无效");
            test(exp.Roster.Contains("圣聆初雪")&&!exp.Team.Contains("圣聆初雪")&&BossGuide.Rank(exp,"圣聆初雪")==1&&
                !BossGuide.Available(exp).Contains("圣聆初雪")&&!IceReach.Members(exp,false).Contains("圣聆初雪")&&
                !CoachAdd(exp,"圣聆初雪",true),"派遣 · 保留记录与等级，排除站位和出战，不能被截图覆盖");
            var after=BossGuide.Build(exp,goal);
            test(!after.Selected.ContainsKey("圣聆初雪")&&!BossGuide.Build(exp,goal,true).Selected.ContainsKey("圣聆初雪")&&
                BossGuide.RankTicket(exp,after,"术师",0,ticket).Length==0&&!BossGuide.Confirm(exp,quoted)&&
                !DraftGuide.Context(exp).Contains("圣聆初雪"),"派遣 · 新抓位重算，旧券报价失效");
            test(BossGuide.Dispatch(exp,"伊内丝",true)&&exp.Roster.Contains("伊内丝")&&BossGuide.Dispatch(exp,"黍",true)&&
                exp.Team.Count==0&&!BossGuide.Build(exp,goal).Selected.ContainsKey("黍"),"派遣 · 仅编队成员不丢失，空编队也不带回离队成员");
            var restored=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(exp))!;
            restored.Floor=8;
            test(BossGuide.Away(restored,"黍")&&BossGuide.Dispatch(restored,"黍",false)&&BossGuide.Available(restored).Contains("黍")&&
                !restored.Team.Contains("黍")&&BossGuide.Rank(restored,"黍")==1&&restored.HudStats["抗干扰指数"]=="2"&&DraftGuide.Hope(restored)==8,
                "派遣 · 保存后进入迷境，手动归队不提前进阶、加资源或改编队");
            test(BossGuide.Dispatch(restored,"阿米娅",true)&&SetCoachForm(restored,"医疗阿米娅")&&BossGuide.Away(restored,"医疗阿米娅")&&
                !IceReach.Members(restored,false).Contains("医疗阿米娅"),"派遣 · 切换阿米娅分支不绕过离队");
            CoachDrop(restored,"医疗阿米娅");
            test(!BossGuide.Away(restored,"阿米娅")&&BossGuide.Dispatch(restored,"伊内丝",false)&&BossGuide.Dispatch(restored,"圣聆初雪",false)&&
                restored.SamiScouts==null&&!JsonSerializer.Serialize(restored).Contains("SamiScouts"),"派遣 · 删除和最后一人归队清空临时标记");
            restored.Done=true;test(!BossGuide.Dispatch(restored,"黍",true),"派遣 · 已结算的本局只读");
        }
        using var dummy=new Journal(Path.Combine(path,"practice-tmp"));
        var shell=new Shell(dummy,true);
        try{
            shell.run.Difficulty=15;shell.run.Floor=6;shell.run.StageId=s.id;shell.run.BossGoal=s.id;
            shell.run.Team=rr.Team;shell.run.Roster=rr.Roster;shell.run.Elite=rr.Elite;var body=shell.Practice(s,false,1);
            Layout(body,996,598);Click(body,"试找位置");
            foreach(var doc in new[]{s,m}){
                var page=shell.Practice(doc,false,1);Layout(page,965,602);
                var study=Elements<IceRouteView>(page).Single().Study!;
                study.Motion.Seek(doc==s?3:0);study.Realign();study.Select(shell.run,"圣聆初雪",3);
                if(doc==s){study.Suggest();study.Facility=IceReach.Device.Active;study.SentinelPhase=0;}
                else{study.Place(grid.First(x=>study.Coverage(x).Contains((2,2))));study.WoodPhase=0;}
                Click(page,"次序");Click(page,"站位");Layout(page,965,602);
                TextBox Field(string name)=>Elements<TextBox>(page).Single(t=>t.Name=="Timing"+name);
                Field("Sp").Text="51";Field("Lead").Text="0。7";Field("Left").Text=doc==s?"25":"3";
                Field("Rate").Text="1a";Layout(page,965,602);
                test(study.Rate==null&&study.Advice.Contains("待核")&&study.Lead==.7,doc.name+" · 面板不接受带字母的回复速度");
                Field("Rate").Text="2";Layout(page,965,602);
                test(Elements<TextBlock>(page).Any(x=>x.Text.Contains(doc==s?"0.8 秒余量":"1.3 秒余量")),doc.name+" · 实际面板核对首击与可用时长");
                var scroller=Elements<ScrollViewer>(page).First(sv=>sv.ScrollableHeight>1&&Elements<TextBox>(sv).Contains(Field("Rate")));
                scroller.ScrollToBottom();Layout(page,965,602);
                render(page,doc==s?"lab-facility-time":"lab-wood-time",965,602);
                var prior=I.Cell(study.Tile!);var face=study.Direction;
                Click(page,"试当前格");Layout(page,965,602);
                var chosen=study.Here!;
                var view=Elements<IceRouteView>(page).Single();
                test(chosen!=null&&view.Exposure.Enabled&&study.Covers(study.SelectedCell!)&&
                    (doc==s?chosen.Inside==true:chosen is {Id:"E4",Inside:false})&&
                    (prior==chosen.Id&&face==chosen.Face?study.Lead==.7:study.Lead==null&&study.Remaining==null),
                    doc.name+" · 试当前格必须覆盖选中的格心，比较普攻或寒冷光环");
                render(page,doc==s?"lab-current-stop":"lab-current-path",965,602);
                Click(page,"换个站位");Layout(page,965,602);
                test(study.Here!=null&&study.Here.Id!=chosen!.Id&&study.Lead==null&&study.Remaining==null&&study.Covers(study.SelectedCell!),
                    doc.name+" · 切换其他落位，范围仍能覆盖本格，原弹道和余量清空");
                Click(page,"下一步");Layout(page,965,602);
                test(new[]{"Rate","Left","Lead","Sp"}.All(name=>Field(name).Text=="")&&study.Window==null&&study.WoodPhase==null,doc.name+" · 点下一步后手填数值与阶段清空");
            }
            {
                shell.coachView=1;
                var editor=shell.CoachPage(false);Layout(editor,922,530);
                Click(editor,"已派遣");
                var active=shell.run.SamiScouts!.Single();
                test(active=="伊内丝"&&!shell.run.Team.Contains("伊内丝"),"实际面板 · 从编队派出伊内丝");
                var sent=shell.CoachPage(false);Layout(sent,922,530);
                render(sent,"lab-team-away",922,530);Click(sent,"确认归队");
                test(shell.run.SamiScouts==null&&CoachAdd(shell.run,"伊内丝",true),"实际面板 · 恢复并重新加入编队");
                shell.coachView=0;
            }
            {
                using var draftStore=new Journal(Path.Combine(path,"draft-trial-tmp"));
                var trial=new Shell(draftStore,true);
                try{
                    var x=trial.run;x.Floor=4;x.Difficulty=15;x.BossGoal=s.id;x.CoachTicket="近卫";x.DeploymentLimit=1;
                    x.Roster=new(){"玛恩纳","伊内丝","桃金娘","黍"};x.Team=new(){"桃金娘","伊内丝","黍"};
                    x.Elite=new(){{"玛恩纳",1},{"伊内丝",2},{"桃金娘",1},{"黍",2}};
                    x.HudStats["希望"]="7";
                    var plan=BossGuide.Build(x,BossGuide.Resolve(x)!);
                    var tickets=BossGuide.ReadOffers("玛恩纳=3",out _);
                    var pick=BossGuide.RankTicket(x,plan,"近卫",0,tickets).Single();
                    var frozen=JsonSerializer.Serialize(x);
                    var swap=IceTeamChange.Preview(x,plan,pick,"桃金娘")!;
                    test(pick.Promote&&pick.PriceSet&&pick.Budget==7&&pick.Cost==3&&swap.After.Selected["玛恩纳"].slot==3&&
                        swap.Openers.SequenceEqual(new[]{"伊内丝"})&&swap.Opening().Contains("敌人")&&!swap.After.Selected.ContainsKey("桃金娘"),
                        "试排 · 玛恩纳进阶，替下桃金娘时仍有伊内丝");
                    test(IceTeamChange.Preview(x,plan,pick,"")!.After.Selected.Count==4&&
                        IceTeamChange.Preview(x,plan,pick,"安赛尔")==null&&IceTeamChange.Preview(x,plan,pick with{Cost=8},"")==null,
                        "试排 · 仅假定有空位，不能编造换下对象或透支希望，携带与战场上限独立");
                    trial.coachOffers="玛恩纳=3";
                    var preview=trial.CoachDraft(false,plan);Layout(preview,900,590);Click(preview,"试排编队");Layout(preview,900,590);
                    var next=Elements<Button>(preview).First(e=>e.Content is TextBlock t&&t.Text=="›");
                    next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Layout(preview,900,590);
                    test(Elements<TextBlock>(preview).Any(t=>t.Text.Contains("开局改由伊内丝"))&&
                        Elements<TextBlock>(preview).Any(t=>t.Text.Contains("另花 11 费"))&&JsonSerializer.Serialize(x)==frozen,
                        "试排 · 实际近卫券切人和实录打开均不改档");
                    var trialScroll=Elements<ScrollViewer>(preview).OrderByDescending(v=>v.ScrollableHeight).First();
                    trialScroll.ScrollToBottom();Layout(preview,900,590);
                    test(trialScroll.ScrollableHeight>0&&trialScroll.VerticalOffset>0,$"试排 · 更多条件真实可滚动 {trialScroll.ScrollableHeight} / {trialScroll.VerticalOffset} / {trialScroll.ViewportHeight}");
                    render(preview,"lab-recruit-trial",900,590);
                    x.Team.Remove("伊内丝");
                    test(IceTeamChange.Preview(x,plan,pick,"桃金娘")!.Opening().Contains("缺回费"),"试排 · 不能用未编队先锋顶替");
                    x.Team.Add("玛恩纳");
                    test(IceTeamChange.Preview(x,plan,pick,"桃金娘")==null&&IceTeamChange.Preview(x,plan,pick,"")!.After.Selected.Count==3,
                        "试排 · 队内进阶不重复占位");
                    x.HudStats["希望"]="6";test(IceTeamChange.Preview(x,plan,pick,"")==null,"试排 · 希望变动后旧报价不可用");
                    x.HudStats["希望"]="7";BossGuide.Dispatch(x,"玛恩纳",true);
                    test(IceTeamChange.Preview(x,plan,pick,"")==null,"试排 · 未归队不得模拟上场");
                    x.MerchantGone=true;
                    var afterShop=trial.ShopDesk(false);Layout(afterShop,222,545);
                    test(!Elements<TextBox>(afterShop).Any(),"商店 · 离开后未来空店无货架试算");
                    Click(afterShop,"仍在胜利货架");Layout(afterShop,222,550);
                    TextBox Qty(string nm)=>Elements<TextBox>(afterShop).Single(b=>b.Name=="Shelf"+nm);
                    Qty("Hope").Text="1";Qty("PayA").Text="0";Qty("PayB").Text="2";Layout(afterShop,222,550);
                    test(!Qty("A").IsEnabled&&Qty("B").Text=="0"&&Elements<TextBlock>(afterShop).Any(t=>t.Text.Contains("免锭")&&t.Text.Contains("差 1 希望"))&&
                        x.MerchantGone&&DraftGuide.Hope(x)==7,"商店 · 本次胜利后购券 0 锭，极境仍差 1 希望，不改余额及后续空店");
                    render(afterShop,"lab-victory",222,550);
                    Click(afterShop,"清空试算");test(Qty("A").Text=="0"&&Qty("PayA").Text=="","商店 · 重置当前货架不清掉免锭条件");
                    Click(afterShop,"仍在胜利货架");Layout(afterShop,222,552);
                    test(!Elements<TextBox>(afterShop).Any()&&x.MerchantGone,"商店 · 收起当前货架后仍是空店");
                    x.Team=new(){"极境","Stormeye"};x.Roster=new(){"玛恩纳","极境","Stormeye","伊内丝","芬","黍"};
                    x.Elite=new(){{"玛恩纳",1},{"极境",1},{"Stormeye",1},{"伊内丝",2},{"芬",1}};
                    x.HudStats["希望"]="2";x.CoachTicket="";x.SamiScouts=null;x.Floor=6;x.DeploymentLimit=7;
                    x.BossGoal=m.id;x.StageId=m.id;
                    var promo=BossGuide.Build(x,BossGuide.Resolve(x)!);
                    var cards=BossGuide.ReadOffers("进阶券 叔叔 极境 Stormeye 伊内丝 芬 圣聆初雪 黍",out var invalidPromo);
                    var legal=BossGuide.RankTicket(x,promo,"",0,cards);
                    test(invalidPromo.Length==0&&legal.Select(p=>p.Person.name).ToHashSet().SetEquals(new[]{"玛恩纳","极境","Stormeye"})&&
                        legal.All(p=>p.AdvanceOnly&&p.Promote&&p.PriceSet&&p.Cost==0&&p.Enough&&!p.Temporary&&p.Budget==2)&&
                        legal.Single(t=>t.Person.name=="玛恩纳").Skill.slot==3&&legal.Count(q=>q.NoNewSkill)==2,
                        "免费进阶 · 仅本券已招精一，临招可进阶，未招、未确认、已精二和三星排除");
                    test(BossGuide.RankTicket(x,promo,"狙击",0,cards).Single().Person.name=="Stormeye"&&
                        BossGuide.RankTicket(x,promo,"",0,BossGuide.ReadOffers("进阶券 玛恩纳=3 极境",out _)).Length==0&&
                        BossGuide.ReadOffers("进阶券 *极境",out _).Length==0&&BossGuide.ReadOffers("叔叔 进阶券 极境",out _).Length==0&&
                        BossGuide.ReadOffers("进阶券",out _).Length==0,"免费进阶 · 仍受职业限制，禁止混入临招、付费和空券");
                    test(BossGuide.RankTicket(x,promo,"近卫",0,BossGuide.ReadOffers("玛恩纳",out _)).Single() is {Enough:false,Cost:3},
                        "免费进阶 · 下一张券恢复实际费用");
                    trial.coachOffers="进阶券 Stormeye 玛恩纳 极境";
                    var offerPage=trial.CoachDraft(false,promo);Layout(offerPage,876,595);
                    test(Elements<TextBlock>(offerPage).Any(t=>t.Text.Contains("风坠"))&&
                        Elements<TextBlock>(offerPage).Any(t=>t.Text.Contains("未照耀的荣光"))&&
                        Elements<TextBlock>(offerPage).Any(t=>t.Text.Contains("对狙击")),"免费进阶 · 三人分别核对新技能与天赋");
                    render(offerPage,"lab-advance",876,595);
                    x.CoachTicket="突击协议";x.CoachPrice=0;x.HudStats["希望"]="10/98";
                    trial.coachOffers="极境=2 玛恩纳=3 琴柳=7 缪尔赛思=7 嵯峨=7 风笛=7 推进之王=7 焰尾=7";
                    var actual=BossGuide.ReadOffers(trial.coachOffers+" 阿米娅=0",out var unknown42);
                    var mixed=BossGuide.RankTicket(x,promo,x.CoachTicket,0,actual);
                    test(IceVouchers.Cards.Length==12&&IceVouchers.Choices.Length==12&&IceVouchers.Cards.Count(c=>c.Dual)==4&&
                        IceScouting.Examples("TICKET").Select(t=>t.at).SequenceEqual(new double[]{5220,5226.533,5227.333,5227.8,5228.8,5229.1,5268,5474,6354}),
                        "协议券 · 国服十二种职业范围与双职业实券九个时点");
                    test(unknown42.Length==0&&mixed.Length==8&&mixed.All(p=>p.PriceSet&&p.Enough&&p.Budget==10&&!p.AdvanceOnly&&p.Learning==null)&&
                        mixed.Count(p=>!p.Promote&&p.Cost==7)==6&&mixed.All(p=>p.Person.job is "先锋" or "近卫")&&
                        mixed.Single(p=>p.Person.name=="缪尔赛思").Skill is {slot:2,phase:1}&&
                        mixed.Single(p=>p.Person.name=="极境") is {Promote:true,NoNewSkill:true,Cost:2,Score:0}&&
                        mixed.Single(p=>p.Person.name=="玛恩纳") is {Promote:true,NoNewSkill:false,Cost:3,Skill.slot:3}&&
                        BossGuide.Rank(x,"玛恩纳")==1&&DraftGuide.Hope(x)==10,"协议券 · 还原两项进阶和六项首招，不将术师混入，不预支下关进阶");
                    BossGuide.Pick[] Compare42(string who,string filter="突击协议",int mode=0)=>BossGuide.RankTicket(x,promo,filter,mode,BossGuide.ReadOffers(who,out _));
                    test(Compare42("玛恩纳")[0].Cost==3&&Compare42("玛恩纳","突击协议",1)[0].Cost==2&&
                        Compare42("玛恩纳=3","突击协议",1)[0].Cost==3&&Compare42("缪尔赛思","突击协议",1)[0].Cost==5&&
                        Compare42("玛恩纳","突击协议",2)[0].Cost==0&&Compare42("缪尔赛思","突击协议",2)[0].Cost==7&&
                        Compare42("进阶券 玛恩纳").Length==0&&Compare42("缪尔赛思","未知协议").Length==0,"协议券 · 分队减免需显式选择，券面优先，拒绝混用和无效筛选");
                    test(Compare42("预备干员-术师 预备干员-近战 阿米娅","堡垒协议").Single() is {Person.name:"预备干员-术师",Temporary:true,Cost:0}&&
                        Compare42("预备干员-术师 预备干员-近战 极境","破坏协议").Length==2&&
                        Compare42("预备干员-近战 极境","特种").Single().Person.name=="预备干员-近战"&&
                        Compare42("预备干员-近战 Touch 预备干员-狙击 玛恩纳","远程协议").Length==2,"协议券 · 不同券的可选预备干员按国服额外名单限制");
                    var pairPage=trial.CoachDraft(false,promo);Layout(pairPage,876,595);
                    test(Elements<TextBlock>(pairPage).Any(t=>t.Text.Contains("极境进阶 2"))&&
                         Elements<TextBlock>(pairPage).Any(t=>t.Text.Contains("未照耀的荣光"))&&
                         Elements<TextBlock>(pairPage).Any(t=>t.Text.Contains("对狙击")),"协议券 · 实录、付费进阶技能和天赋与实际券分开呈现");
                    render(pairPage,"lab-voucher",876,595);
                    x.HudStats["希望"]="2";var poor=Compare42("极境=2 玛恩纳=3");
                    test(poor.Length==2&&poor[0] is {Person.name:"极境",Enough:true}&&!poor[1].Enough&&
                         !BossGuide.Confirm(x,mixed.Single(t=>t.Person.name=="玛恩纳")),"协议券 · 预算变化后旧建议失效，2 希望只够极境");
                    x.CoachTicket="";
                    var free=legal.Single(p=>p.Person.name=="极境");x.Elite.Remove("极境");
                    test(!BossGuide.Confirm(x,free),"免费进阶 · 精一记录丢失，旧建议不可直接确认");
                    x.Elite["极境"]=1;
                    test(BossGuide.Confirm(x,free)&&BossGuide.Rank(x,"极境")==2&&DraftGuide.Hope(x)==2&&
                        !BossGuide.Confirm(x,free),"免费进阶 · 核实后才登记，保留希望，重复登记无效");
                    x.Floor=5;x.BossGoal=s.id;x.StageId=s.id;x.MerchantGone=false;x.CoachTicket="破坏协议";
                    x.Team=new(){"艾拉","纯烬艾雅法拉"};x.Roster=new(){"艾拉","纯烬艾雅法拉","逻各斯","斩业星熊"};
                    x.Elite=new(){{"艾拉",1},{"纯烬艾雅法拉",1},{"逻各斯",2},{"斩业星熊",2}};
                    x.HudStats["希望"]="13";
                    var seq49=BossGuide.Build(x,BossGuide.Resolve(x)!);
                    var view49=new IceReach.Study(s,new IceMotion(s,s.Primary,s.Primary.schedule.Single()));
                    view49.Select(x,"艾拉",3);
                    test(view49.Action==null&&IceScouting.Examples("CHAIN").Count()==10,"两次进阶 · 初战三技能锁定，十个时点可查");
                    trial.coachOffers="艾拉=3 艾雅法拉=7 刻俄柏=7 纯烬艾雅法拉=3";
                    var picks49=BossGuide.RankTicket(x,seq49,x.CoachTicket,0,BossGuide.ReadOffers(trial.coachOffers,out _));
                    var ela=picks49.Single(t=>t.Person.name=="艾拉");
                    test(picks49.Length==3&&ela is {Cost:3,Promote:true,Skill.slot:3,Enough:true,Budget:13}&&
                        picks49.Count(t=>t.Person.job=="术师"&&!t.Promote&&t.Cost==7)==2,"两次进阶 · 破坏协议排除医疗，实付取券面");
                    var compare49=trial.CoachDraft(false,seq49);Layout(compare49,876,595);
                    Click(compare49,"实录   ·   两次进阶");Layout(compare49,876,595);
                    test(Elements<TextBlock>(compare49).Any(t=>t.Text.Contains("仍有 24 名干员"))&&
                         Elements<TextBlock>(compare49).Any(t=>t.Text.Contains("初始差 24 技力"))&&BossGuide.Rank(x,"艾拉")==1&&DraftGuide.Hope(x)==13,
                         "两次进阶 · 只展开实录不会花费或提前解锁");
                    render(compare49,"lab-sequence",876,595);
                    var examples49=Elements<TextBlock>(compare49).Select(t=>t.Text).ToArray();
                    test(examples49.Count(t=>t.Contains("01:26:11.5"))==1&&examples49.Count(t=>t.Contains("01:24:49.5"))==1&&
                        examples49.Count(t=>t.Contains("给下一手留足部署资源"))==1&&
                        examples49.Any(t=>t.Contains("费用 23→15"))&&examples49.Any(t=>t.Contains("费用 25→11")),
                        "两次进阶 · 两条实录独立保留费用与时码，相同建议只显示一次");
                    test(BossGuide.Confirm(x,ela)&&DraftGuide.Hope(x)==null&&BossGuide.Rank(x,"艾拉")==2&&x.Roster.Count==4&&
                        BossGuide.Rank(x,"纯烬艾雅法拉")==1&&!BossGuide.Confirm(x,ela),"两次进阶 · 只升艾拉，余额等待确认");
                    view49.Select(x,"艾拉",3);
                    test(view49.Action is {ammo:true}&&view49.PhaseNote.Contains("25%")&&view49.PhaseNote.Contains("40 发")&&
                        view49.Data is {initial:16,need:40,duration:null},"艾拉 · 射程、弹药与陷阱另算");
                    view49.Level=10;
                    test(view49.PhaseNote.Contains("35%")&&view49.Data!.need==34,"艾拉 · 专三需要 34 技力");
                    x.Floor=6;x.HudStats["希望"]="10";x.CoachTicket="医疗";
                    trial.coachOffers="纯烬艾雅法拉=3 夜莺=7";
                    var seq50=BossGuide.Build(x,BossGuide.Resolve(x)!);
                    var eyja=BossGuide.RankTicket(x,seq50,x.CoachTicket,0,BossGuide.ReadOffers(trial.coachOffers,out _)).Single(t=>t.Person.name=="纯烬艾雅法拉");
                    test(eyja is {Promote:true,Enough:true,Skill.slot:3,Budget:10,Cost:3}&&
                         IceShop.Try(4,10,new(4,eyja.Cost),null).Single() is {Enough:true,Hope:7,Gold:0}&&
                         !IceShop.Try(3,10,new(4,eyja.Cost),null).Single().Enough&&
                         !IceShop.Try(4,2,new(4,eyja.Cost),null).Single().Enough,"两次进阶 · 医疗券购买价 4 锭和进阶希望 3 独立核算");
                    test(BossGuide.Confirm(x,eyja)&&DraftGuide.Hope(x)==null&&x.Roster.Count==4&&BossGuide.Rank(x,"纯烬艾雅法拉")==2,
                         "两次进阶 · 同一局，医疗券不增加人数");
                    view49.Select(x,"纯烬艾雅法拉",3);
                    view49.Tile=new[]{3,6};view49.Current=40;
                    int whole=s.Terrain.grid.Sum(t=>t.Length);
                    test(view49.Coverage().Count==whole&&view49.CoverageText.Contains("全场友方")&&view49.ToReady==30&&
                         view49.Passage.Length==0&&view49.Advice.Contains("全场治疗")&&!view49.Suggest(),"纯烬艾雅法拉 · 三技能治疗全图，不按敌方格位建议开技");
                    view49.Level=10;test(view49.ToReady==20&&view49.Data!.duration==50,"纯烬艾雅法拉 · 专三初动差 20，持续 50 秒");
                    view49.Pick(null);
                    test(view49.Coverage().Count<whole&&view49.Coverage().Count>0&&!view49.FieldHeal,"纯烬艾雅法拉 · 关闭技能后恢复常态范围");
                    x.CoachTicket="术师";x.StageId=m.id;x.BossGoal=m.id;x.Floor=5;
                    x.Roster=new(){"真言","芬","克洛丝"};x.Team.Clear();x.Elite=new(){{"真言",1},{"芬",1},{"克洛丝",1}};
                    x.HudStats["希望"]="9";trial.coachOffers="真言=3 艾雅法拉=7";
                    var seq52=BossGuide.Build(x,BossGuide.Resolve(x)!);
                    var quote52=BossGuide.ReadOffers(trial.coachOffers,out _);
                    var proposal52=BossGuide.RankTicket(x,seq52,"术师",0,quote52).Single(t=>t.Person.name=="真言");
                    test(seq52.Selected["真言"].slot==2&&proposal52 is {Promote:true,Cost:3,Enough:true,Skill.slot:3}&&
                        BossGuide.Light(proposal52.Skill,"反隐")&&IceScouting.Examples("MANTRA").Count()==18,
                        "真言 · 入队前看助战，入队后先看精一技能，进阶券补短时反隐");
                    var film52=trial.CoachDraft(false,seq52);Layout(film52,876,595);
                    Click(film52,"实录   ·   助战与进阶");Layout(film52,876,595);
                    test(Elements<TextBlock>(film52).Any(t=>t.Text.Contains("9 剩 6"))&&
                        Elements<TextBlock>(film52).Any(t=>t.Text.Contains("初始差 20 技力"))&&
                        BossGuide.Rank(x,"真言")==1&&DraftGuide.Hope(x)==9,"真言 · 查看七级差额和券面证据不改本局");
                    render(film52,"lab-assist",876,595);
                    x.HudStats["希望"]="2";
                    var denied52=BossGuide.RankTicket(x,seq52,"术师",0,quote52).Single(t=>t.Person.name=="真言");
                    test(!denied52.Enough&&!BossGuide.Confirm(x,denied52)&&!BossGuide.Confirm(x,proposal52),
                        "真言 · 希望余额变化，旧建议不能直接执行");
                    x.HudStats["希望"]="9";
                    test(BossGuide.Confirm(x,proposal52)&&x.Roster.Count==3&&
                        !BossGuide.RankTicket(x,BossGuide.Build(x,BossGuide.Resolve(x)!),"术师",0,quote52).Any(t=>t.Person.name=="真言"),
                        "真言 · 正确登记一次后不重复推荐进阶");
                }finally{trial.Close();}
            }
            {
                // Use the real panel with an independent run, never the stored profile.
                using var moneyDb=new Journal(Path.Combine(path,"income-tmp"));
                var calc=new Shell(moneyDb,true);
                try{
                    var r=calc.run;
                    r.Roster=new(){"晓歌","缪尔赛思","极境","黍","澄闪","桃金娘","伊内丝","铃兰"};
                    foreach(var hero in r.Roster)r.Elite[hero]=2;
                    string beforePrice=JsonSerializer.Serialize(r);
                    var pane=calc.Practice(m,false,1);Layout(pane,968,622);
                    var view=Elements<IceRouteView>(pane).Single();
                    var study=view.Study!;
                    view.Clock.Seek(1);study.Realign();
                    void Set(string name,int slot,int lv=7){
                        study.Select(r,name,slot);study.Level=lv;
                        Click(pane,"次序");Click(pane,"站位");Layout(pane,968,622);
                    }
                    TextBox Field(string key)=>Elements<TextBox>(pane).Single(v=>v.Name==key);
                    void Funds(int price,int space){
                        Click(pane,"回费能否接");Layout(pane,968,622);
                        Field("TimingSp").Text=study.Data!.need.ToString();
                        Field("NextMoney").Text="3";Field("NextPrice").Text=price.ToString();Field("NextSlots").Text=space.ToString();Layout(pane,968,622);
                    }
                    bool Contains(string value)=>Elements<TextBlock>(pane).Any(x=>x.Text.Contains(value));
                    void Shot(string name){
                        var scroll=Elements<ScrollViewer>(pane).First(x=>x.ScrollableHeight>1&&Elements<TextBox>(x).Contains(Field("NextPrice")));
                        scroll.ScrollToBottom();Layout(pane,968,622);render(pane,name,968,622);
                    }
                    Set("晓歌",2);Click(pane,"试当前格");Layout(pane,968,622);Funds(19,0);
                    test(study.Here!=null&&study.Covers(new[]{2,4})&&study.Action!.ammo&&Contains("15 发")&&Contains("也还差 1 费")&&Contains("没有部署位"),
                        "晓歌 · 7 级二技能即使整轮打完仍差一费，满位也不能提前下人");
                    Shot("lab-ammo");
                    Set("晓歌",2,10);test(study.Next==null&&!Elements<TextBox>(pane).Any(x=>x.Name.StartsWith("Next")),"重选捕捉到的实际技能与等级，费用重新填写");
                    Funds(19,1);test(Contains("18 发")&&Contains("需要 16 次有效回费"),"晓歌 · 专三弹药够但要确认能攻击到来敌");
                    Set("伊内丝",2);Funds(8,1);test(Contains("需要 5 次有效回费")&&Contains("每次攻击回 1 费"),"伊内丝 · 二技能的十二秒不是十二费");
                    Set("极境",2);Funds(21,1);
                    test(Contains("逐渐回 20 费")&&Contains("整段费用")&&Contains("最多锁定 4")&&!Elements<TextBox>(pane).Any(x=>x.Name=="TimingLead"),
                        "极境 · 回费与反隐另算，不拿辅助范围和持续时间报首击");
                    Shot("lab-payout");
                    Set("桃金娘",1);Funds(19,1);
                    test(Contains("逐渐回 14 费")&&Contains("还差 2 费")&&!study.Suggest(),"桃金娘 · 一技能只看回费与接防");
                    Set("缪尔赛思",2);Funds(18,1);
                    test(Contains("立即回 14 费")&&Contains("还差 1 费"),"缪尔赛思 · 七级仅 14 费");
                    Set("缪尔赛思",2,10);Funds(18,1);
                    test(Contains("立即回 15 费")&&Contains("到账后费用可够"),"缪尔赛思 · 专三实际到账后可够");
                    Click(pane,"下一步");Layout(pane,968,622);
                    test(study.Next==null&&!Elements<TextBox>(pane).Any(x=>x.Name.StartsWith("Next")),"换带有不同接敌点的路线指令，清空回费估算");
                    Set("黍",2);test(!study.Suggest()&&study.Advice.Contains("治疗覆盖"),"黍 · 二技能只试友方治疗");
                    Set("铃兰",3);test(study.Utility&&!Elements<TextBox>(pane).Any(x=>x.Name=="TimingLead"),"铃兰 · 三技能不按持续攻击试算");
                    Set("澄闪",3);
                    var normal=IceReach.Info!.ranges[study.Unit!.Basic(2)].Length;
                    test(study.FieldDrone&&study.Coverage(new[]{3,3}).Count==m.Terrain.grid.Sum(k=>k.Length)&&normal<study.Coverage(new[]{3,3}).Count,
                        "澄闪 · 三技能浮游单元全场索敌");
                    test(JsonSerializer.Serialize(r)==beforePrice,"试算不会把预计回费、手牌和假定部署写进实战");
                }finally{calc.Close();}
            }
            var xy=Elements<IceRouteView>(body).Single().Study?.Tile;
            test(xy!=null,"站位 · 已招试放落在地图");
            Click(body,"当前编队");Layout(body,996,598);
            test(Elements<IceRouteView>(body).Single().Study?.Team==true,"站位 · 切编队");
            Click(body,"试找位置");render(body,"lab-aim",996,598);
            Click(body,"在手牌");Layout(body,996,598);
            var deviceStudy=Elements<IceRouteView>(body).Single().Study!;
            TextBox DropBox(string key)=>Elements<TextBox>(body).Single(x=>x.Name=="Drop"+key);
            DropBox("Money").Text="17";DropBox("Price").Text="18";DropBox("Slots").Text="0";Layout(body,996,598);
            test(deviceStudy.Advice.Contains("还差 1 费")&&deviceStudy.Advice.Contains("还缺 1 个部署位")&&
                !deviceStudy.Advice.Contains("点 E7"),"落地条件 · 同时缺钱和空位，不能提示先开设施");
            DropBox("Money").Text="77";DropBox("Slots").Text="1";Layout(body,996,598);
            test(deviceStudy.Advice.Contains("余 59 费")&&deviceStudy.Advice.Contains("余 0 个部署位")&&
                 deviceStudy.Advice.Contains("暂不"),"落地条件 · 手牌 18 费的实际扣费与最后一位");
            render(body,"lab-drop",996,598);
            DropBox("Slots").Text="0";Click(body,"这次确认不占");Layout(body,996,598);
            test(deviceStudy.Hand!.Fits&&deviceStudy.Advice.Contains("不占位"),"落地条件 · 仅手动核实可免位");
            Click(body,"已核实不占");Layout(body,996,598);
            test(!deviceStudy.Hand.Numbers&&DropBox("Slots").Text=="","落地条件 · 恢复后重新核对空位");
            DropBox("Slots").Text="1";Click(body,"下一步");Layout(body,996,598);
            test(deviceStudy.Hand==null&&!Elements<TextBox>(body).Any(x=>x.Name=="DropMoney"),"落地条件 · 换路线点时清空临时读数");
            var sampleDrop=new IceReach.Drop{Money=97,Price=40,Free=1};
            test(sampleDrop.Summary().Contains("余 57 费")&&sampleDrop.Fits&&!(new IceReach.Drop{Money=99,Free=5}).Fits,
                "落地条件 · 只算当前费用和标价，不借用未来自然回费");
            Click(body,"对策");render(body,"lab-squad",996,598);
            shell.run.HudStats["希望"]="0";shell.coachOffers="维什戴尔=7";var response=shell.IceSquad(s,c,false,null);
            Layout(response,380,660);
            test(!Elements<TextBlock>(response).Any(q=>q.Text.Contains("本券可看")),"本券 · 希望不足不推付费人选");
            foreach(var z in new[]{s,m}){
                string stem=z==s?"sentinel":"wood";
                var stg=Catalog.Stages.First(x=>x.id==z.id);
                var reading=new Reading(null,stg,false,"",Array.Empty<Box>(),Array.Empty<Item>(),0,1280,720);
                shell.ClearIcePins();
                shell.ObserveIceHUD(reading,false,false);
                test(shell.iceMark==null,z.name+" · 单帧不切浮栏");
                shell.ObserveIceHUD(reading,true,false);
                var ptr=shell.iceMark!;
                test(ptr!=null&&!ptr.Located&&ptr.Unit.id==z.Primary.id&&ptr.Entries.Length==(z==s?25:8),z.name+" · 仅确认后提供手动预览");
                if(ptr==null)throw new InvalidDataException("bookmark");
                string score=z==s?"7/118":"74/75";
                Box[] DigitsAt(string label,int y=10)=>new[]{new Box(label,544,y,50,23)};
                var fight=reading with{Match=null,Tempo=IceTempo.Double,Words=Array.Empty<Box>(),BattleBoxes=DigitsAt(score),BattleProof=DigitsAt(score)};
                var wrong=fight with{BattleBoxes=DigitsAt("44/75"),BattleProof=DigitsAt("14/75")};
                test(IcePulse.Counter(wrong)==null&&IcePulse.Counter(wrong with{Words=DigitsAt("14/75")})==null&&
                    IcePulse.Counter(fight with{BattleProof=Array.Empty<Box>()})==null&&
                    IcePulse.Counter(fight with{Words=DigitsAt("11/42")})==null,z.name+" · 第二十稿 4710 秒不同读数与单一来源均不报");
                for(int k=0;k<3;k++)ptr.Observe(wrong);
                test(!ptr.Signal.Contains("/")&&!ptr.Located,z.name+" · 三帧冲突仍然拒绝");
                ptr.Observe(reading);
                shell.ObserveIceHUD(fight,false,false);
                test(ptr.Signal.Contains("速度待核")&&!ptr.Signal.Contains("2×"),z.name+" · 一帧速度不足");
                shell.ObserveIceHUD(fight,false,false);
                test(ptr.Signal.Contains("2×")&&ptr.Signal.Contains(score)&&!ptr.Located,z.name+" · 稳定倍速、击杀数不定位");
                shell.ObserveIceHUD(fight with{Tempo=IceTempo.Paused},false,false);
                test(ptr.Signal.Contains("暂停")&&ptr.Index==0,z.name+" · 暂停不自动前进");
                shell.ObserveIceHUD(fight with{BattleBoxes=DigitsAt("11/42"),BattleProof=DigitsAt("11/42")},false,false);
                test(ptr.Signal.Contains("复核关名")&&ptr.Index==0,z.name+" · 计数冲突时复核，不切到猜测的进度");
                test(IcePulse.Counter(fight with{BattleBoxes=DigitsAt(score,510),BattleProof=DigitsAt(score,510)})==null&&
                    IcePulse.Counter(fight with{Words=new[]{new Box("6/75",544,10,50,23),new Box("8/75",541,10,50,22)}})==null,z.name+" · 串入技能技力和多重读数拒绝采用");
                var orb=fight with{OrbitSpot=2};
                long at=Environment.TickCount64;
                ptr.Observe(orb,at-2100);ptr.Observe(orb,at);
                if(z==s){
                    test(ptr.Suggestion==2&&ptr.Index==0&&!ptr.Located,"哨兵 · 两帧位置相同仅提议，不自动前进");
                    var snap=shell.Hud();Layout(snap,1600,900);
                    render(snap,"lab-suggest",1600,900);
                    Click(snap,"疑似 D12");
                    test(ptr.Located&&ptr.Index==2&&ptr.Order==6&&ptr.Suggestion==0,"哨兵 · 点按确认才跳到第三次停留");
                    ptr.Move(0);
                    var code=new IceBookmark(s,c,c.schedule[0],-1);
                    code.Observe(orb,1000);code.Observe(orb,3050);
                    test(!code.Confirmed&&code.Suggestion==0,"哨兵 · 只手选关名不识别动态位置");
                    code.Confirmed=true;
                    var quick=new IceBookmark(s,c,c.schedule[0],-1){Confirmed=true};
                    quick.Observe(orb,1120);
                    var probe=quick.Plan(orb,40,1000,1120)!;
                    test(probe!=null&&!probe.Current(quick,40,1450)&&probe.Current(quick,40,1531)&&!probe.Current(quick,41,1531)&&
                        !probe.Current(code,40,1531)&&!probe.Current(quick,40,2000),"哨兵 · 额外复核不跨局、不换路线、不迟到");
                    test(probe!.Finish(quick,40,1531,1730,orb)&&quick.Suggestion==2&&!quick.Located&&
                        !probe.Finish(quick,40,1531,1730,orb)&&!quick.Accept(2,3560),"哨兵 · 半秒双读仅提议一次，过时作废");
                    foreach(var invalid in new[]{wrong,orb with{Tempo=IceTempo.Paused},orb with{Tempo=IceTempo.Normal},
                        orb with{OrbitSpot=3},orb with{Event="行商"},orb with{BattleProof=Array.Empty<Box>()},
                        orb with{Words=DigitsAt("4/106")},orb with{BattleBoxes=DigitsAt("8/118"),BattleProof=DigitsAt("8/118")}}){
                        quick.Observe(orb,4120);
                        var first=quick.Plan(orb,40,4000,4120)!;
                        test(!first.Finish(quick,40,4500,4650,invalid)&&quick.Suggestion==0,"哨兵 · 补看遇冲突或状态变化，清空待定位置");
                    }
                    quick.Observe(orb,5120);
                    var stale=quick.Plan(orb,40,5000,5120)!;
                    quick.Move(3);
                    test(!stale.Finish(quick,40,5500,5700,orb)&&quick.Index==3&&!quick.Suggestion.Equals(2)&&
                        quick.Plan(orb,40,5000,5620)==null&&quick.Plan(wrong,40,5000,5200)==null,"哨兵 · 保留手动定位，慢帧与读数冲突不补拍");
                    code.Observe(orb,5000);
                    test(code.Suggestion==0,"哨兵 · 单帧拒绝定位");
                    code.Observe(orb with{OrbitSpot=3},7050);
                    test(code.Suggestion==0,"哨兵 · 突然换格先等复核");
                    code.Observe(orb with{OrbitSpot=3},9150);
                    test(code.Suggestion==3&&!code.Accept(3,14700)&&code.Signal==""&&!code.Located,"哨兵 · 过时的提示不可点按定位");
                    code.Observe(orb,16000);code.Observe(orb with{Tempo=IceTempo.Paused},18000);
                    test(code.Suggestion==0&&code.Signal.Contains("暂停"),"哨兵 · 暂停不定位");
                    var noCount=orb with{BattleBoxes=Array.Empty<Box>(),BattleProof=Array.Empty<Box>()};
                    code.Observe(noCount,20000);code.Observe(noCount,22000);
                    test(code.Suggestion==0,"哨兵 · 两次都无计数则不提议");
                    code.Observe(orb,24000);
                    test(code.Suggestion==2,"哨兵 · 相邻两次画面中有可靠计数才提议");
                    code.Observe(orb with{BattleBoxes=DigitsAt("3/106"),BattleProof=Array.Empty<Box>()},26000);
                    test(code.Suggestion==0&&!code.Signal.Contains("3/106"),"哨兵 · 第 26 稿把 103 读作 3 的单读不采用");
                    code.Observe(orb,28000);code.Observe(orb with{BattleBoxes=DigitsAt("12/106"),BattleProof=DigitsAt("12/106")},30000);
                    test(code.Suggestion==0&&code.Signal.Contains("复核关名"),"哨兵 · 同底图 106 不提议");
                    code.Observe(orb,32000);code.Observe(orb with{BattleBoxes=DigitsAt("5/118"),BattleProof=DigitsAt("5/118")},34000);
                    test(code.Suggestion==0,"哨兵 · 击杀数回退不连用");
                    code.Observe(orb,36000);code.Observe(orb with{Tempo=IceTempo.Unclear},38000);
                    test(code.Suggestion==0,"哨兵 · 面板改变视角不沿用");
                    ptr.ResetReading();
                }else test(ptr.Suggestion==0&&ptr.Index==0,"木裂 · 相同画面提示不沿用克雷松定位");
                shell.ObserveIceHUD(fight,false,false);shell.ObserveIceHUD(fight,false,false);
                var hud=shell.Hud();Layout(hud,1600,900);
                Click(hud,"›");
                test(ptr.Index==1&&ptr.Located&&!ptr.Heading.Contains("同步")&&ptr.Row(1).Contains(z==s?"H12":"C3"),z.name+" · 下一参考点");
                render(hud,"lab-hud-"+stem,1600,900);
                Click(hud,"展开");
                test(shell.mode=="推演",z.name+" · 打开浮栏推演");
                var full=shell.Hud();Layout(full,1600,900);
                var inner=Elements<IceRouteView>(full).Single();
                test(inner.Clock.Order==ptr.Order&&!inner.Clock.Playing,z.name+" · 大图继承手动位置并暂停");
                Click(full,"实录");render(full,"lab-film-"+stem,1600,900);
                var seen=IceFilms(z,rr.Team);
                if(z==s)test(seen.Any(f=>f.Data.bv=="BV1axexzcEr4"&&f.Data.steps.Any(q=>q.at==6224&&q.note.Contains("19/20"))&&f.Data.steps.Any(q=>q.at==6236.5&&q.note.Contains("54 费"))),"哨兵 · 对照设施面板与转场落地");
                if(z==s){
                    test(seen.Any(f=>f.Data.bv=="BV14RVbzLEwr"&&f.Data.seen.Length==13&&f.Data.steps.Any(t=>t.at==5372&&t.note.Contains("玛恩纳"))),"哨兵 · 新增七部署实战和未就绪提示");
                    Click(full,"对照两局开设施");Layout(full,1600,900);
                    test(new[]{"18/20","19/20","2.5 秒","D12","B11"}.All(msg=>Elements<TextBlock>(full).Any(t=>t.Text.Contains(msg))),"哨兵 · 位置、技力、开启与伤害分开");
                    Click(full,"定位 B11");Layout(full,1600,900);
                    test(inner.Clock.StopNumber==4&&ptr.Index==1&&!inner.Clock.Playing,"哨兵 · 从对照定位第四次等待，不改原浮栏");
                    Click(full,"定位 D12");Layout(full,1600,900);
                    test(inner.Clock.StopNumber==3&&inner.Clock.Order==6,"哨兵 · 选择第三次等待而非前一个闪现");
                    render(full,"lab-compare-sentinel",1600,900);
                    Click(full,"看这局");Layout(full,1600,900);
                    test(Elements<TextBlock>(full).Any(t=>t.Text.Contains("BV14RVbzLEwr")),"哨兵 · 设施对照切至时码实录");
                }
                if(z==m){
                    test(IceExamples.List.Count(e=>e.data.stage=="萨米之熵")>=3&&seen.Count(IceExamples.IsExtra)>=3,"木裂 · 三局增补均绑定清理记录");
                    Click(full,"对照两局");Layout(full,1600,900);
                    test(Elements<TextBlock>(full).Any(t=>t.Text.Contains("先看木裂在哪"))&&Elements<Button>(full).Count(b=>b.Content is TextBlock t&&t.Text.StartsWith("看这局"))==2,"同计数不同位置 · 对照两局");
                    Click(full,"定位 C11");Layout(full,1600,900);
                    test(inner.Clock.Order==5&&!inner.Clock.Playing&&ptr.Index==1,"木裂 · 实录提示定位到指定必经点，不改原浮栏");
                    Click(full,"定位 G6");Layout(full,1600,900);
                    test(inner.Clock.Order==2&&inner.Clock.StopNumber==0,"木裂 · 转向参考格不生成虚构等待");
                    render(full,"lab-compare",1600,900);
                    Click(full,"看这局");Layout(full,1600,900);
                    test(Elements<TextBlock>(full).Any(t=>t.Text.Contains("BV1r142117V6")),"对照切至对应录像");
                }
                test(seen.Length>=(z==s?16:9)&&seen.All(x=>x.Data.stage==z.name&&BossFilms.Matches(x.Part,x.Data)),z.name+" · 同关时码与片源匹配");
                Click(full,"下一步");Click(full,"放进 Tab");
                test(shell.mode==""&&shell.iceMark?.Stage==z&&shell.iceMark!=ptr,z.name+" · 回到小窗");
                shell.ObserveIceHUD(reading with{Match=null,Map=new Board()},true,false);
                test(shell.iceMark==null,z.name+" · 离开关卡清除预览");
                shell.ObserveIceHUD(reading,true,true);
                test(shell.iceMark==null,z.name+" · 导入图片不触发游戏定位");
            }
            var hidden=new Window{ShowActivated=false,ShowInTaskbar=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.Manual,Left=-28000,Top=-28000,Width=970,Height=622};
            void Pump(int ms){
                var frame=new System.Windows.Threading.DispatcherFrame();
                var end=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(ms)};
                end.Tick+=(_,_)=>{frame.Continue=false;end.Stop();};end.Start();
                System.Windows.Threading.Dispatcher.PushFrame(frame);
            }
            try{
                hidden.Show();
                IceMotion? priorClock=null;
                foreach(var z in new[]{s,m}){
                    var live=shell.Practice(z);hidden.Content=live;hidden.UpdateLayout();
                    Pump(82);
                    if(priorClock!=null)test(!priorClock.Playing,"推演 · 换关停止旧计时器");
                    var c0=Elements<IceRouteView>(live).Single().Clock;
                    Click(live,"播放");Pump(270);double now=c0.Time;Click(live,"暂停");Pump(180);
                    test(now>.01&&now==c0.Time&&!c0.Playing,z.name+" · 独立窗口实测播放和暂停");
                    Click(live,"播放");priorClock=c0;
                }
                hidden.Content=null;Pump(80);test(priorClock?.Playing==false,"推演 · 卸载计时器停止");
            }finally{hidden.Close();}
        }finally{shell.Close();}
        test(original==JsonSerializer.Serialize(run),"演练 · 状态与本局隔离");

    }
}
