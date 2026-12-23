using System.Windows.Automation;
using System.Globalization;
using Meal=Tide.LunchCoach;
using Duty=Tide.LunchCoach.Duty;
using BG=Tide.BossGuide;
using Ahead=Bento.Strategy.SquadHorizon;
using Bento.Strategy;
namespace Tide;
public sealed partial class Shell
{
    static void CheckReadingGuards(Action<bool,string> check)
    {
        var journal=new SquadEvidence();
        string[] old={"米格鲁","安赛尔"};
        string[] add={"米格鲁","安赛尔","克洛丝"};
        SquadEvidence.Sample Row(long id,string[]? extra=null)=>new(id,id*500,new(7,0),extra??add);
        SquadEvidence.Verdict Go(SquadEvidence.Sample frame,string[]? raw=null,string theme="A",int owner=5,long window=6,
            int? expected=null,int? strips=null)=>journal.Observe(theme,owner,window,frame,raw??old,expected,strips,Array.Empty<string>());
        check(Go(Row(1)).Names.SequenceEqual(old),"同一帧两种裁剪仅计一票");
        check(Go(Row(1)).Blocked&&Go(Row(0)).Blocked,"拒绝倒序与重复帧");
        check(Go(Row(2) with{Time=700}).Extra.Length==0,"连环裁剪无第二票");
        check(Go(Row(3)).Extra.SequenceEqual(add[2..]),"第二张独立画面仍读到才补入");
        check(Go(Row(4,old)).Names.SequenceEqual(old),"上一帧可见而本帧缺失不补");
        check(Go(Row(5),window:77).Extra.Length==0,"换窗口清除证据");
        check(Go(Row(6),owner:8,window:77).Extra.Length==0,"新局清除证据");
        check(Go(Row(7),theme:"B",owner:8,window:77).Extra.Length==0,"换主题清除证据");
        check(Go(Row(8),window:0).Extra.Length==0&&Go(Row(9),window:0).Extra.Length==0&&Go(Row(10)).Extra.Length==0,"截图不启动或接续实时投票");
        check(Go(Row(11),expected:4).Extra.Length==0&&Go(Row(12),strips:4).Extra.Length==0,"人数或名牌冲突");
        check(Go(Row(13) with{Cells=new(7,128)}).Extra.Length==0,"槽位不清不补录");
        check(Go(Row(14) with{Mask=true}).Extra.Length==0&&Go(Row(15) with{Wide=true}).Extra.Length==0,"遮罩和宽屏不启用补读");
        check(Go(Row(16) with{Popup=true}).Blocked&&Go(Row(17) with{Transitional=true}).Blocked,"弹窗和切换不提名");
        journal.Reset();
        check(Go(Row(18) with{Popup=true}).Blocked&&Go(Row(19)).Extra.Length==0,"无效帧不能作历史支持");
        var longer=old.Append("麒麟R夜刀").ToArray();var shorter=old.Append("夜刀").ToArray();
        Go(Row(20,longer),longer);
        var cover=Go(Row(21,shorter),shorter);
        check(cover.Check.SequenceEqual(new[]{"夜刀"})&&cover.Names.SequenceEqual(old),"历史长名和当前残字冲突，拒绝自动认异格");
        check(Go(Row(22,longer),longer).Names.Contains("麒麟R夜刀"),"当前长名再次读全");
        check(Go(Row(23,old.Append("蒂比").ToArray())).Extra.Length==0,"一次异读不新增蒂比");
        var grid=new double[13];grid[0]=.15;grid[7]=.85;grid[11]=.86;grid[12]=double.NaN;
        check(SquadEvidence.Classify(grid)==new SquadEvidence.Slots(2048,4225),"临界值与异常值保持待核");
        bool ok=true;
        for(int subset=0;subset<8192;subset++){
            for(int i=0;i<13;i++)grid[i]=(subset&(1<<i))!=0?.99:.01;
            ok&=SquadEvidence.Classify(grid)==new SquadEvidence.Slots(subset,0);
        }
        check(ok,"8192 种不连续占位含三列与中间空槽");
        var empty=Enumerable.Repeat((byte)211,854*480).ToArray();
        var stamp=new SquadGrid.Stamp(1,1000);
        check(!SquadGrid.Analyze(empty,stamp).Cells.Sure,"白底无名牌不视为编队");
        int[] ids={0,3,4,8,11,12};
        foreach(int i in ids){
            var (right,bottom)=SquadGrid.Corner(i);
            for(int y=bottom-58;y<bottom;y++)Array.Fill(empty,(byte)35,y*854+right-192,192);
        }
        check(SquadGrid.Analyze(empty,stamp).Cells==new SquadEvidence.Slots(ids.Sum(i=>1<<i),0),"4/5/4 独立稀疏格位特征");
        var frozen=new byte[1600*900];foreach(int x in new[]{220,800,1300})frozen[1600*246+x]=82;
        var aligned=SquadGrid.Align(frozen);
        check(new[]{231,794,1278}.All(x=>aligned[1600*246+x]==82)&&frozen[1600*246+220]==82&&aligned[1600*246+220]==0,
            "按列校正不污染原平面");
        check(SquadGrid.Dialog(new[]{new Box("含不可出战干员",0,0,6,6)}),"确认框文字仅用于弃判");
    }
    static BitmapSource CrewSample()
    {
        var picture=new DrawingVisual();
        using(var dc=picture.RenderOpen()){
            dc.PushTransform(new ScaleTransform(2,2));
            dc.DrawRectangle(Brushes.WhiteSmoke,null,new Rect(0,0,854,480));
            var units=new[]{"伊内丝","安赛尔","米格鲁","克洛丝","桃金娘","玛恩纳","芬","红","古米","逻各斯"};
            for(int i=0;i<units.Length;i++){
                var (r,b)=SquadGrid.Corner(i);
                dc.DrawRectangle(Brushes.DarkSlateGray,null,new Rect(r-188,b-60,188,60));
                dc.DrawRectangle(Brushes.Black,null,new Rect(r-86,b-15,86,15));
                var f=new FormattedText(units[i],CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
                    new Typeface("Microsoft YaHei"),12.3,Brushes.White,1);
                dc.DrawText(f,new Point(r-11-f.Width,b-16));
            }
            dc.DrawRectangle(Brushes.Orange,null,new Rect(675,435,150,40));
            dc.Pop();
        }
        var image=new RenderTargetBitmap(1708,960,96,96,PixelFormats.Pbgra32);image.Render(picture);image.Freeze();
        return image;
    }
    static void CheckCrewImage(Action<bool,string> check)
    {
        var frame=CrewSample();var another=CrewSample();
        check(SquadGrid.Mark(frame)==SquadGrid.Mark(frame)&&SquadGrid.Mark(frame)!=SquadGrid.Mark(another),"采集身份与裁剪分开");
        var sample=SquadGrid.Read(frame,SquadGrid.Mark(frame));
        check(sample.Cells.Sure&&sample.Cells.Count==10&&!sample.Wide&&!sample.Mask&&!sample.Popup,"合成十人面板几何检查");
        var read=Task.Run(()=>RosterReader.ReadFrame(frame,new[]{new Box("编队",36,18,58,31)},true)).GetAwaiter().GetResult();
        check(read.Panel?.Cells.Count==10&&read.Source=="编队","真实窗口 OCR 接入槽位与名牌");
        check(read.Names.Length>=2&&read.Names.All(BG.Actors.ContainsKey),"合成图原读数可用 · "+read.Names.Length+" 名，补读视图 "+read.Panel?.Aligned.Length);
        var alert=Task.Run(()=>RosterReader.ReadFrame(frame,new[]{new Box("不可出战",36,18,100,31)},true)).GetAwaiter().GetResult();
        check(alert.Panel?.Popup==true&&!alert.Eligible,"确认弹窗阻止本张候选");
    }
    void CheckFormationPage(Action<bool,string> check,Action<string,int,int> page,Action<string> tap)
    {
        if(!testing||!example)throw new InvalidOperationException("只允许隔离示例");
        CheckReadingGuards(check);
        CheckCrewImage(check);
        string Save()=>JsonSerializer.Serialize(run);
        const string first="安赛尔",tank="米格鲁",spare="苏苏洛",newcomer="伊内丝";
        run.Team=new();run.Roster=new();run.Elite=new();run.Steps=new();run.Lunch=null;
        run.SamiScouts=null;run.Sarkaz=Catalog.Sarkaz?new():null;run.Garden=Catalog.Sui?new():null;
        run.StageId="";run.Floor=2;run.HudStats["希望"]="8/12";run.HudStats["目标生命值"]="8/9";
        run.GoldOverride=18;run.BossGoal="";run.Done=false;
        foreach(var n in new[]{first,tank,"芬","克洛丝","史都华德",spare,"砾"})Meal.AddMember(run,n,1);
        run.Team=run.Roster.Take(5).ToList();
        var cfg=Meal.Edit(run);cfg.ReserveHope=2;
        cfg.Target=Catalog.Stages.First(x=>x.kind=="普通"||x.kind=="作战"||x.kind=="紧急").id;
        var targetStage=Meal.Target(run);
        var baseField=Meal.Diagnose(run,targetStage,true);
        check(baseField.Plan.Strength[Role.Heal]>=2&&baseField.Active.Contains(first)&&!baseField.Active.Contains(spare),"本战名单和后备分开");
        check(!Meal.Reserve(run,baseField,first,spare,true,true).WorthConsidering,"后备可用性待核时不替换");
        string before=Save();
        var hit=new RosterReader.Result("编队",new[]{tank,"芬","克洛丝",newcomer},true){
            Review=new(new[]{tank,"芬","克洛丝",newcomer},new[]{newcomer},Array.Empty<string>(),"两帧补读 1 人，确认后才记入。",5,false)};
        RememberLunch(hit);
        MainRoute();OpenLunch(false);
        tap("参谋 · 本局设置");tap("参谋 · 编队核实");
        void Shot(string id,int width=1366,int height=768)=>page(id,width,height);
        void Push(string op)=>tap("编队核实 · "+op);
        IEnumerable<T> Nodes<T>()where T:DependencyObject=>ThemeElements<T>((UIElement)Content);
        bool HasText(string text){
            var view=(FrameworkElement)Content;
            view.Measure(new Size(1366,768));view.Arrange(new Rect(0,0,1366,768));view.UpdateLayout();
            return Nodes<TextBlock>().Any(t=>t.Text.Contains(text));
        }
        Shot("list");Shot("list-small",950,580);
        check(HasText("本帧未见")&&HasText("两帧补读")&&HasText("本战可用")&&Save()==before,"未见、候选和确认名单分开且不自动写入");
        check(!Meal.Ready(run,targetStage).Contains(newcomer)&&Meal.Ready(run,targetStage).Contains(first),"未见不删，新名不算战力");
        Push("确认姓名 "+newcomer);
        check(BG.Members(run).Contains(newcomer)&&!run.Team.Contains(newcomer)&&Meal.Hope(run)==8,"姓名确认只入已招不扣希望");
        Push("编入 "+newcomer);
        check(run.Team.Contains(newcomer)&&Meal.Hope(run)==8,"后备编入不按新招计费");
        Push("编入 "+newcomer);
        check(!run.Team.Contains(newcomer)&&BG.Members(run).Contains(newcomer),"换回后备仍在已招名单");
        Push("选择 "+first);Push("禁用 "+first);Shot("blocked");
        check(!Meal.Diagnose(run,targetStage).Active.Contains(first)&&run.Team.Contains(first)&&Meal.Status(run,first)==Duty.Blocked,"本战禁用保留已招和当前编队");
        check(HasText("本战 4 人")&&HasText("先补续航"),"核实页顶部按本战编队计算");
        check(!Meal.Diagnose(run,targetStage,true).Plan.Skills.ContainsKey(BG.Identity(first)),"禁用不参与体系和技能搭配");
        check(!Meal.Compare(run,Meal.Diagnose(run,targetStage),first+"=0").Options.Any(q=>q.Spend),"禁用不建议花希望");
        var persisted=JsonSerializer.Deserialize<Run>(Save())!;
        check(Meal.Status(persisted,first)==Duty.Blocked,"档案回读本战禁用");
        persisted.Floor++;
        check(Meal.Status(persisted,first)==Duty.Previous&&Meal.BattleAllowed(persisted,first),"上战限制不延用到下一层");
        persisted.Id++;
        check(Meal.Status(persisted,first)==Duty.Normal,"跨局状态隔离");
        Push("撤销");check(run.Team.Contains(first)&&Meal.Status(run,first)==Duty.Normal,"一次撤销本战限制");
        Push("选择 "+first);Push("离开 "+first);Shot("leaving");Shot("leaving-150",1280,720);
        check(Meal.Status(run,first)==Duty.Last&&Meal.Ready(run,targetStage,true).Contains(first),"确认战后离开仍计本战");
        var selected=Meal.Diagnose(run,targetStage,true);
        Ahead.Stop[] road={new("1","作战",Ahead.Kind.Fight),new("2","商店",Ahead.Kind.Shop),new("3","紧急",Ahead.Kind.Hard)};
        if(Catalog.Sui){
            var unknown=Meal.Horizon(run,selected,road);
            check(unknown.Steps[1].Advice.Contains("余额")&&Meal.Purse(run).Spendable==null&&unknown.NextBattle!.Gaps.Any(g=>g.Need.Role==Role.Heal),
                "界园余额未核实时只提醒核对，不预估购买力");
            run.Garden!.GoldChecked=true;
        }
        var horizon=Meal.Horizon(run,selected,road);
        check(horizon.NextBattle is not null&&horizon.NextBattle.Gaps.Any(g=>g.Need.Role==Role.Heal)&&
             horizon.Steps.Length==3&&horizon.Steps[0].Advice.Contains("仅本战")&&horizon.Steps[1].Advice.Contains("续航"),
             "三步经过首战后不预借应急治疗");
        check(Meal.Horizon(run,selected,new[]{new Ahead.Stop("1","待核",Ahead.Kind.Check)}.Concat(road)).Steps.Length==1,
            "隐藏格优先停步");
        var earlier=JsonSerializer.Deserialize<Run>(Save())!;
        earlier.Floor++;
        check(!Meal.BattleAllowed(earlier,first)&&Meal.Status(earlier,first)==Duty.Verify&&earlier.Team.Contains(first),"地图变更只提示去留待核");
        Push("结束");Shot("leave-review",990,600);
        if(Meal.Black)check(HasText("未部署也算"),"按最终编队判定应急，不以部署为准");
        Push("取消结束");
        check(Meal.Status(run,first)==Duty.Last&&run.Team.Contains(first),"取消本战结束保留原样");
        check(!Meal.FinishDuty(earlier,new Dictionary<string,bool>())&&earlier.Team.Contains(first),"去留未核不得提前离队");
        Push("结束");Push("未战 "+first);Push("确认结束");
        check(Meal.Status(run,first)==Duty.Last&&run.Team.Contains(first),"未出战保留一场资格和在队记录");
        Push("编入 "+first);
        check(Meal.Status(run,first)==Duty.Waiting&&!run.Team.Contains(first)&&BG.Members(run).Contains(first),"转后备时应急待战");
        Push("编入 "+first);check(Meal.Status(run,first)==Duty.Last&&run.Team.Contains(first),"重新编入只计一次");
        Push("结束");Push("参战 "+first);Push("确认结束");Shot("departed");
        check(Meal.Status(run,first)==Duty.Gone&&!Meal.Ready(run,targetStage).Contains(first)&&!run.Team.Contains(first)
            &&BG.Members(run).Contains(first)&&!run.Done,"确认离队不删除历史也不结算整局");
        var after=Save();
        RememberLunch(hit with{Names=new[]{first,tank},Review=null});LunchRefresh(false);Shot("reappear");
        check(HasText("重新读到"),"再次出现需核实");
        check(Save()==after&&Meal.Hope(run)==8,"重现不自动恢复或扣费");
        if(Meal.Black){
            int oldGrade=BG.Rank(run,first),priorGold=run.GoldOverride??0;
            Push("重新获得 "+first);Shot("returning");
            check(HasText("原精英阶段和技能选择会清除")&&Save()==after,"确认方式之前仅预览返队");
            Push("取消再招");check(Save()==after,"取消再次招募不改原记录");
            Push("重新获得 "+first);Push("再雇 "+first);Shot("rehired");
            check(Meal.Status(run,first)==Duty.Waiting&&!run.Team.Contains(first)&&BG.Rank(run,first)==-1&&
                BG.Members(run).Count(n=>n==first)==1&&Meal.Hope(run)==8&&run.GoldOverride==priorGold,
                "再次应急只进后备，旧精英待核，不扣锭或希望");
            Push("撤销");check(Meal.Status(run,first)==Duty.Gone&&BG.Rank(run,first)==oldGrade,"撤销恢复上次离队和精英");
            Push("选择 "+first);Push("重新获得 "+first);Push("再招 "+first);
            check(Meal.Status(run,first)==Duty.Checked&&!run.Team.Contains(first)&&!Meal.OneBattle(run,first)&&BG.Rank(run,first)==-1&&
                !Meal.RecordReturn(run,first,false)&&Meal.Hope(run)==8&&run.GoldOverride==priorGold,"重新常驻与应急分开，不能重复确认");
            Push("撤销");Push("选择 "+first);
        }else check(!Meal.CanRehire(run,first)&&!Meal.RecordReturn(run,first,true)&&Save()==after,"仅黑流单独区分再次应急");
        Push("可用 "+first);Push("编入 "+first);Shot("restored");
        check(Meal.Status(run,first)==Duty.Checked&&Meal.Ready(run,targetStage,true).Contains(first)&&Meal.Hope(run)==8,
            "再次核实与编入不扣希望");
        Push("选择 "+spare);Push("可用 "+spare);Push("选择 "+first);Push("后备 "+spare);
        check(HasText("是否允许换人"),"后备已核仍要核换人条件");
        Push("允许");check(HasText("换人代价"),"条件通过再核代价");Push("代价");Shot("bench");
        var slot=Meal.Diagnose(run,targetStage,true);
        check(!Meal.Reserve(run,slot,first,spare,false,true).WorthConsidering&&!Meal.Reserve(run,slot,first,spare,true,false).WorthConsidering,
            "拒绝代价或条件未核的试换");
        Meal.MarkDuty(run,"砾",Duty.Checked);
        var protect=Meal.Reserve(run,slot,first,"砾",true,true);
        check(!protect.WorthConsidering&&protect.Reason.Contains("保留原位"),"保护唯一治疗");
        var noWrites=Save();
        tap("参谋 · 招募");tap("参谋 · 编队核实");Shot("from-draft");
        check(lunchTab==6&&Save()==noWrites,"招募页进入核实不写名单");
        Push("返回");check(lunchTab==1,"返回原招募页");
        tap("参谋 · 路线");tap("参谋 · 编队核实");
        check(lunchTab==6,"无图路线页进入核实");
        Push("返回");check(lunchTab==0,"核实回到路线");
        tap("参谋 · 返回地图");Demo();TogglePanel("地图");OpenLunch(true);
        tap("参谋 · 本局设置");tap("参谋 · 编队核实");Shot("hud",1600,900);
        check(previewHud&&mode=="参谋"&&lunchTab==6&&target==null&&!floating&&Save()==noWrites,"Tab 预览内核对，未连接游戏");
        LunchReturn(true);Demo();
        check(target==null&&panel==null&&!floating,"预览退出未启动游戏或辅助程序");
        var old=JsonSerializer.Deserialize<Run>(before)!;
        check(Meal.Read(old).Attendance==null&&Meal.Status(old,first)==Duty.Normal,"旧档默认无出战标记");
        var raw=new Reading(null,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),run.Floor,1600,900){RosterCandidates=hit};
        RememberLunch(hit);AddReading(hit,false);
        var held=LiveCard;
        check(held!=null&&coachSquad.Length>0,"两处入口使用同一张编队");
        var layer=CheckFormation(raw with{Prompt="确认"},false,false);
        ObserveLunch(layer);
        check(held!=null&&!SameCard(held)&&!ObserveCoach(layer,true)&&LiveCard==null&&coachSquad.Length==0,"提示叠层使旧候选失效，传统页不补录");
        RememberLunch(hit);AddReading(hit,false);
        var unsure=CheckFormation(raw with{Ambiguous=true},true,false);
        ObserveLunch(unsure);
        check(LiveCard==null&&!ObserveCoach(unsure,true)&&Save()==noWrites,"画面冲突不留旧名单或改写本局");
        var identity=Catalog.Topic;
        Catalog.Set(identity=="sami"?"blackflow":"sami");
        try{check(Meal.Status(run,first)==Duty.Normal,"跨主题出战标记隔离");}
        finally{Catalog.Set(identity);}
    }
}
