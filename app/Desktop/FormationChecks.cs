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
        CheckInsetReading(check);
        CheckNativeSquad(check);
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
    static void CheckNativeSquad(Action<bool,string> check)
    {
        void Test(bool ok,string note)=>check(ok,"窄屏编队 · "+note);
        var ink=new byte[160*90*4];Array.Fill(ink,(byte)218);
        for(int y=1;y<6;y++)for(int x=116;x<126;x++)ink[(y*160+x)*4+2]=40;
        for(int y=82;y<88;y++)for(int x=121;x<157;x++)ink[(y*160+x)*4]=41;
        bool Page(byte[] area,int w=1152,int h=720)=>RosterReader.NativeSquadPage(area,w,h);
        Test(Page(ink)&&Page(ink,1920,1200),"原生 16:10 双控件和四条分隔均可核");
        Test(!Page(ink,1280,720)&&!Page(ink,720,450)&&!Page(ink[..^1]),"普通比例、小画面和截断输入保留旧流程");
        var bad=ink.ToArray();Array.Fill(bad,(byte)220,0,160*10*4);
        Test(!Page(bad),"无快捷编队色块不补名");
        bad=ink.ToArray();Array.Fill(bad,(byte)220,160*80*4,160*10*4);
        Test(!Page(bad),"无开始行动色块不补名");
        foreach(int x in new[]{6,55,102,154}){
            bad=ink.ToArray();
            for(int y=20;y<43;y++)bad[4*(160*y+x)]=65;
            Test(!Page(bad),"分隔被弹窗盖住不补名 "+x);
        }
        var g=new byte[1600*900];Array.Fill(g,(byte)205);
        bool fits=true;
        for(int i=0;i<13;i++){
            var (x,y)=RosterReader.NativeBand(i);
            fits&=!RosterReader.NativeBandFit(g,i,out _);
            for(int row=y;row<y+23;row++){
                Array.Fill(g,(byte)50,row*1600+x,144);
                if(row>=y+4&&row<y+19)Array.Fill(g,(byte)219,row*1600+x+8,14);
            }
            fits&=RosterReader.NativeBandFit(g,i,out bool edge)&&edge;
        }
        Test(fits&&!RosterReader.NativeBandFit(g,13,out _)&&!RosterReader.NativeBandFit(g,-1,out _),"姓名条同物理槽位，空格、越界不补");
        Test(!RosterReader.NativeBandFit(g[..511],0,out _),"残缺面板无法确认");
        bool Nominate(string name,int w,double score,double gap)=>RosterReader.NativeName(new(name,score,gap,""),w);
        Test(Nominate("砾",23,.91,.39)&&!Nominate("砾",23,.81,.39),"短名须有足够字形支持");
        Test(!Nominate("白面鸮",35,.97,.51)&&!Nominate("桃金娘",61,.92,.04),"拒绝疑似断名和相似字");
        Test(!new[]{"余","令","珊比","蒂比","梓兰","铃兰"}.Any(x=>Nominate(x,19*x.Length,.96,.34)),"易混姓名留给人工核对");
        var ledger=new SquadEvidence();
        var empty=Array.Empty<string>();
        var labels=new[]{"桃金娘","芬","白面鸮"};
        SquadEvidence.Verdict Seen(long k,bool native,long hwnd=7){
            var f=new SquadEvidence.Sample(k,k*500,new(7,0),labels){Inset=true,Native=native,
                Observed=labels.Select((n,i)=>new SquadEvidence.Label(i,n)).ToArray()};
            return ledger.Observe("n",1,hwnd,f,empty,3,3,empty);
        }
        Test(Seen(1,false).Names.Length==0&&Seen(2,true).Names.Length==0,"留边画面不能替原生画面投第一票");
        Test(Seen(3,true).Names.SequenceEqual(labels),"原生画面再次同格命中才补名");
        Test(Seen(4,true,0).Names.Length==0&&Seen(5,true,9).Names.Length==0,"导入单张、换窗不借用旧票");
        Test(Seen(6,false,9).Names.Length==0,"原生画面不能替留边画面投第一票");
        string[] clear={"机械师","桃金娘","提丰","医疗阿米娅","予愿安洁莉娜"};
        string[] rough={"机械师","桃金娘","提丰","阿米娅","安洁莉娜"};
        var first=new RosterReader.Result("编队",rough,true){Expected=5};
        var full=new RosterReader.Result("编队",clear,true){Strips=5,
            Positions=clear.Select((name,i)=>new SquadEvidence.Label(i,name)).ToArray()};
        var field=new SquadEvidence.Sample(72,1000,new(31,0),empty);
        var held=RosterReader.JoinNative(first,full,field,5);
        Test(held is {Panel.Native:true}&&held.Names.SequenceEqual(clear[..3])&&
             held.Panel.Aligned.SequenceEqual(clear),"有歧义的短名先留空，异格和职业形态不提前算入");
        Test(RosterReader.JoinNative(first,full,field,null)==null&&
             RosterReader.JoinNative(first,full with{Positions=full.Positions[..4]},field,5)==null&&
             RosterReader.JoinNative(first,full,field with{Mask=true},5)==null,
             "没有明示人数、名牌缺一或有遮挡时不拆开旧读数");
        Test(RosterReader.JoinNative(first with{Names=rough[..2].Concat(rough[3..]).ToArray()},full,field,5)==null&&
             RosterReader.JoinNative(first with{Positions=new[]{new SquadEvidence.Label(0,"阿米娅")}},full,field,5)==null&&
             RosterReader.JoinNative(first with{Names=rough[..3].Append("古米").ToArray()},full,field,5)==null,
             "不靠两个锚点覆盖原有位置和不同人名");
        var state=new SquadEvidence();
        var panel=held!.Panel!;
        SquadEvidence.Verdict Form(long id)=>state.Observe("a",3,8,
            panel with{Serial=id,Time=id*500},held.Names,5,null,empty);
        Test(Form(1).Names.SequenceEqual(clear[..3])&&Form(2).Names.SequenceEqual(clear),
             "复读两帧同格才补全异格与职业形态");
        var both=clear.Append("安洁莉娜").ToArray();
        var same=new RosterReader.Result("编队",both,true){Strips=6,Expected=6,
            Positions=both.Select((n,j)=>new SquadEvidence.Label(j,n)).ToArray()};
        var distinct=RosterReader.JoinNative(first with{Expected=6,Names=both},same,
            field with{Cells=new(63,0)},6);
        Test(distinct!=null&&distinct.Names.SequenceEqual(both),"原干员和异格各有独立名牌时保留两人");
    }
    static void CheckInsetReading(Action<bool,string> check)
    {
        byte[] ink=new byte[160*90*4];
        void Paint(int x,int y,byte r,byte g,byte b){
            int p=(160*y+x)*4;
            ink[p]=b;ink[p+1]=g;ink[p+2]=r;ink[p+3]=255;
        }
        for(int y=0;y<90;y++)for(int x=8;x<152;x++){
            Paint(x,y,188,188,188);
            if(x>120&&y>80)Paint(x,y,255,139,36);
            if(x>106&&y<9)Paint(x,y,24,150,219);
        }
        check(RosterReader.InsetPage(ink,1280,720)&&RosterReader.InsetPage(ink,1920,1080),"左右留边与编队页眉、按钮同时满足");
        check(!RosterReader.InsetPage(ink,1920,1200)&&!RosterReader.InsetPage(ink,640,360)&&
              !RosterReader.InsetPage(ink[..^1],1280,720),"原生宽高比、低分辨率和不完整图不走留边补读");
        for(int y=13;y<70;y++)Paint(57,y,221,221,221);
        check(!RosterReader.InsetPage(ink,1280,720),"半透明快编遮住卡列时放弃留边补读");
        check(!RosterReader.InsetPage(ink,1280,720,out bool transition)&&transition,"叠化卡列同时挡住旧队的首读姓名");
        for(int y=13;y<70;y++){
            Paint(57,y,120,120,120);
            if(y<32)Paint(11,y,140,140,140);
        }
        check(!RosterReader.InsetPage(ink,1280,720,out transition)&&transition,"侧栏开始合起，两层名牌重叠不能认作旧编队");
        for(int y=13;y<70;y++){Paint(57,y,188,188,188);Paint(11,y,188,188,188);}
        for(int i=0;i<90;i++)for(int j=0;j<8;j++)Paint(j,i,188,188,188);
        check(!RosterReader.InsetPage(ink,1280,720),"不能用单侧黑边开启校正");
        check(!RosterReader.InsetPage(ink,1280,720,out transition)&&!transition,"非留边画面不改变原判断");
        int seat=0;bool fits=true;
        foreach(var (x,y,n)in new[]{(340,260,4),(830,178,5),(1340,260,4)})
            for(int i=0;i<n;i++){
                int line=(int)Math.Round(y+154.4*i);
                fits&=RosterReader.InsetSlot(x,line)==seat++&&RosterReader.InsetSlot(x,line+22)<0;
            }
        check(fits&&seat==13&&RosterReader.InsetSlot(744,260)<0,"留边编队 4/5/4 列分别定位，拒绝行列间隙");
        string[] names={"米格鲁","安赛尔","克洛丝"};
        SquadEvidence.Label[] labels={new(0,names[0]),new(1,names[1]),new(2,names[2])};
        var empty=new RosterReader.Result("画面待核",Array.Empty<string>(),false);
        var extra=new RosterReader.Result("编队",names,true){Positions=labels,Strips=3};
        var frame=new SquadEvidence.Sample(1,1500,new(7,0),Array.Empty<string>());
        var proposal=RosterReader.JoinInset(empty,extra,frame,3);
        check(proposal is {Names.Length:0,Eligible:false,Panel.Inset:true}&&
              proposal.Panel.Aligned.SequenceEqual(names),"校正结果只做双帧候选，不覆盖首读");
        check(RosterReader.JoinInset(empty with{Names=names[..2]},extra,frame,3)==null&&
              RosterReader.JoinInset(empty with{Source="招募列表"},extra,frame,3)==null,"手动待核与券面名字不能转成编队首读");
        check(RosterReader.JoinInset(empty,extra,frame,4)==null&&
              RosterReader.JoinInset(empty,extra with{Strips=2},frame,3)==null&&
              RosterReader.JoinInset(empty,extra,frame with{Cells=new(11,0)},3)==null,"编队人数、条带或位置与独立槽位不符则保留原读");
        check(RosterReader.JoinInset(empty,extra with{Positions=new[]{labels[0],labels[1],new SquadEvidence.Label(0,names[2])}},frame,3)==null&&
              RosterReader.JoinInset(extra with{Positions=new[]{new SquadEvidence.Label(2,names[1])}},extra,frame,3)==null,
              "同一格有两个名字或原姓名对不上位置则弃补");
        check(new[]{frame with{Popup=true},frame with{Mask=true},frame with{Wide=true},frame with{Transitional=true},
                    frame with{Cells=new(7,32)}}.All(s=>RosterReader.JoinInset(empty,extra,s,3)==null),"弹窗、遮挡、宽屏、叠化与不明槽位全部弃补");
        var set=new[]{"米格鲁","安赛尔","克洛丝","砾","流星"};
        RosterReader.Result View(params int[] selected)=>new("编队",selected.Select(i=>set[i]).ToArray(),true){
            Positions=selected.Select(i=>new SquadEvidence.Label(i,set[i])).ToArray(),Expected=5,Strips=5};
        var cropped=View(0,2,3,4) with{Strips=4};
        var whole=View(1,2,3,4);
        var together=RosterReader.CompleteInset(cropped,whole,5);
        check(together!=null&&together.Names.SequenceEqual(set)&&
            RosterReader.JoinInset(empty,together,frame with{Cells=new(31,0)},5)?.Names.Length==0,
            "独立五格与同位三锚点补一条，仍只算一帧");
        check(RosterReader.CompleteInset(cropped,whole with{Strips=4},5)==null&&
            RosterReader.CompleteInset(cropped,View(1,2,3),5)==null&&
            RosterReader.CompleteInset(cropped,View(2,3,4),5)==null,"两次缺条、锚点不足、无人补缺不能拼");
        var swapped=whole with{Positions=whole.Positions.Select(p=>p.Slot==1?p with{Slot=0}:p).ToArray()};
        check(RosterReader.CompleteInset(cropped,swapped,5)==null&&
              RosterReader.CompleteInset(cropped,whole with{Expected=4},5)==null,
              "两种裁剪占位或页眉人数有冲突则弃补");
        var evidence=new SquadEvidence();
        SquadEvidence.Verdict Read(long id,long now,bool inset=true,long handle=8)=>
            evidence.Observe("x",23,handle,proposal!.Panel! with{Serial=id,Time=now,Inset=inset},
                Array.Empty<string>(),3,null,Array.Empty<string>());
        check(Read(1,1000).Extra.Length==0&&Read(1,1500).Blocked&&Read(2,1150).Extra.Length==0&&
              Read(3,1250).Extra.SequenceEqual(names),"相同采集和过近时点不能多算，时距满足才补名");
        check(Read(4,1500,false).Extra.Length==0&&Read(5,1750).Extra.Length==0&&
              Read(6,2000).Extra.SequenceEqual(names),"切换留边与全屏后重新累积证据");
        var changed=evidence.Observe("x",23,8,proposal!.Panel! with{Serial=7,Time=2300,Cells=new(15,0)},
            Array.Empty<string>(),4,null,Array.Empty<string>());
        check(changed.Names.Length==0&&changed.Recheck&&changed.Note.Contains("4 个编队位"),"增减员时提示新人数，禁止沿用上次三人");
        check(Read(8,6000).Extra.Length==0&&Read(8,6300,true,9).Extra.Length==0&&
              Read(9,6600,true,0).Extra.Length==0,"相隔过久、跨窗口和静图不补人");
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
