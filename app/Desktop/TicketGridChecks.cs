// SPDX-License-Identifier: AGPL-3.0-only
namespace Tide;
public sealed partial class Shell
{
    void CheckTicketGrid(Action<bool,string> ok)
    {
        if(!testing||!example||target!=null)throw new InvalidOperationException();
        var before=JsonSerializer.Serialize(run);
        foreach(double k in new[]{1d,1.25,1.5,2}){
            int width=(int)(1152*k),height=(int)(720*k);
            var boxes=Enumerable.Range(0,10).Select(i=>new Box(i==1?"进阶":"招募",(510+315*(i/5))*k,(118+111*(i%5))*k,25*k,12*k)).ToArray();
            bool Hit(Box[] a)=>CompactTicket.Locate(a,width,height,out var c,out var r,out var d)&&c.Length==2&&r.Length==5&&Math.Abs(d-111*k)<.01;
            ok(Hit(boxes)&&Hit(boxes.Skip(1).Take(8).Reverse().ToArray()),"五行双列与两格缺字 "+k);
            ok(!Hit(boxes.Take(7).ToArray())&&!Hit(boxes.Append(boxes[0]).ToArray()),"过少或重复动作 "+k);
            ok(!Hit(boxes.Select((q,i)=>i==0?q with{y=q.y+20*k}:q).ToArray()),"滚动错行 "+k);
            ok(!CompactTicket.Locate(boxes,(int)(1280*k),height,out _,out _,out _),"原宽屏仍走原算法 "+k);
        }
        var v=new SquadLabels.Vote("梅",.94,.27,"锏");
        ok(CompactTicket.Decide(Array.Empty<string>(),v,14,111)=="梅"&&
            CompactTicket.Decide(Array.Empty<string>(),v with{Gap=.02},14,111)==""&&
            CompactTicket.Decide(new[]{"梅","令"},v,14,111)==""&&CompactTicket.Decide(new[]{"梅"},v,41,111)=="","短名须控制长度、分差及冲突");
        ok(CompactTicket.Decide(new[]{"","Stormeye","Stormeye","Stormeye","Stormeye"},new("",.1,.01,""),81,111)=="Stormeye"&&
            CompactTicket.Decide(new[]{"Stormeye"},new("",.1,.01,""),81,111)=="","四个阈值全票或不采纳");
        // Top-row selection on a second card. The side pane is a cross-check,
        // not evidence of either a choice action or a charge.
        var top=new Int32Rect(282,57,141,60);
        var selected=new[]{new Box("放弃",885,677,35,16),new Box("确认招募",1002,672,80,18),
            new Box("真言",10,74,38,18),new Box("进阶",514,118,25,12),new Box("真言",506,156,30,13),
            new Box("招募",514,452,25,12),new Box("招募",830,452,25,12)};
        TicketEvidence.Focus? Pick(Box[] input,params Box[] local)=>CompactFocus.Resolve(input,1152,720,top,local);
        var letter=new SquadLabels.Vote("暗索",.69,.16,"");
        string[] narrow={"日索","暗索","暗索","",""};
        bool PairCheck(string[] label,SquadLabels.Vote value,int len=30)=>CompactTicket.PairEvidence(label,value,len,111);
        ok(PairCheck(narrow,letter)&&PairCheck(new[]{"暗索","暗索","暗索","",""},letter),"窄券 · 选中卡有两组同格原字");
        ok(!PairCheck(new[]{"暗索","暗索","","",""},letter)&&!PairCheck(new[]{"暗索","暗索","暗索","真言",""},letter),"窄券 · 单一阈值与确切异名拒绝");
        ok(!PairCheck(narrow,letter with{Gap=.07})&&!PairCheck(narrow,letter with{Score=.45}),"窄券 · 字形低分或分歧不补");
        ok(!PairCheck(narrow,letter,16)&&!PairCheck(narrow,letter,36)&&!PairCheck(narrow,letter with{Name="令"}),"窄券 · 单字和截断标签不走双字补读");
        var plateRect=new Int32Rect(506,375,30,20);var plateBox=new Int32Rect(274,204,152,61);
        ok(CompactFocus.InsideNameplate(plateRect,1152,720,plateBox)&&!CompactFocus.InsideNameplate(plateRect,1152,720,top)&&
           !CompactFocus.InsideNameplate(new Int32Rect(822,375,30,20),1152,720,plateBox),"窄券 · 蓝框仅佐证对应一格");
        var up=new TicketEvidence.Focus("真言","进阶");
        ok(Pick(selected)==up&&Pick(selected.Where((_,i)=>i!=4).ToArray(),selected[4])==up,"窄券 · 首行选中名和进阶动作在同一蓝框");
        var id=selected.ToArray();id[2]=new Box("Mantra",9.5,59.5,39,9);
        ok(Pick(id)==up&&Pick(id.Append(selected[2] with{text="芙蓉"}).ToArray())==null,"窄券 · 唯一完整代号只能佐证，冲突姓名拒读");
        ok(Pick(selected.Skip(1).ToArray())==null&&Pick(selected[1..],selected[0])==null&&Pick(selected[..^1])==null,"窄券 · 放弃和同排邻列坐标缺一不认选中");
        ok(Pick(selected.Where((_,i)=>i!=4).ToArray())==null&&Pick(selected.Where((_,i)=>i!=3).ToArray())==null,"窄券 · 左侧详情或别格动作不能单独认选中");
        ok(Pick(selected,selected[3] with{text="招募"})==null&&Pick(selected,selected[4] with{text="芙蓉"})==null,"窄券 · 同一格两种动作或两个人名均拒识");
        ok(Pick(selected.Append(new Box("希望不足",868,123,74,14)).ToArray())==null&&
           Pick(selected.Append(new Box("确认留存",711,519,68,16)).ToArray())==null,"窄券 · 希望不足及留存弹窗不作选中证据");
        ok(CompactFocus.Resolve(selected,1280,720,top,Array.Empty<Box>())==null&&
           CompactFocus.Resolve(selected,1152,720,new Int32Rect(712,57,142,60),Array.Empty<Box>())==null,"窄券 · 宽屏和右缘残卡不补选中");
        var baseName=selected.Select((b,i)=>i is 2 or 4?b with{text="凯尔希"}:b).ToArray();
        ok(Pick(baseName)==null&&Pick(id.Select((b,i)=>i==2?b with{text="Mantr"}:b).ToArray())==null,
            "窄券 · 可截断姓名及代号前缀不作选择依据");
        var cyan=new byte[854*480*4];
        void Tint(int l,int t){
            for(int yy=t;yy<t+60;yy++)for(int xx=l;xx<l+141;xx++){
                int i=4*(854*yy+xx);cyan[i]=168;cyan[i+1]=140;cyan[i+2]=10;cyan[i+3]=255;
            }
        }
        Tint(282,57);
        ok(TicketFocus.Region(cyan)==null&&TicketFocus.DenseRegion(cyan)==top,"窄券 · 首行蓝框独立定位，四行原范围不变");
        Tint(516,204);
        ok(TicketFocus.DenseRegion(cyan)==null,"窄券 · 切换瞬间两处蓝框不选");
        var panel=new byte[160*90*4];
        void Light(int x,int y,int w,int h){
            for(int yy=y;yy<y+h;yy++)for(int xx=x;xx<x+w;xx++){
                int i=4*(yy*160+xx);panel[i]=panel[i+1]=panel[i+2]=panel[i+3]=255;
            }
        }
        Light(59,51,5,5);Light(69,51,5,5);Light(76,59,8,6);
        ok(!ArrivalReader.CompactTitle(panel),"窄屏到达 · 零星白块和文字不足以判断");
        Light(79,51,5,5);
        ok(ArrivalReader.CompactTitle(panel),"窄屏到达 · 三星、暗职业块和亮名带同时出现");
        Light(68,59,6,6);
        ok(!ArrivalReader.CompactTitle(panel),"窄屏到达 · 整块泛白不采纳");
        var thorns=new SquadLabels.Vote("引星棘刺",.68,.23,"棘刺");
        string Candidate(int stars,params SquadLabels.Vote[] picks)=>ArrivalReader.CompactName(stars,picks);
        ok(Candidate(6,thorns,thorns)=="引星棘刺","窄屏到达 · 核对完整长名");
        ok(Candidate(5,thorns,thorns)==""&&Candidate(6,thorns)=="","窄屏到达 · 星级不符或仅一处对齐均待核");
        ok(Candidate(6,thorns,thorns,thorns with{Name="棘刺"})=="","窄屏到达 · 姓名冲突不合并");
        ok(Candidate(6,thorns,thorns with{Gap=.119})==""&&Candidate(6,thorns,thorns with{Score=.58})=="","窄屏到达 · 保留原比对门槛");
        var prefix=thorns with{Name="凯尔希"};
        ok(Candidate(6,prefix,prefix)==""&&Candidate(4,v,v)=="","窄屏到达 · 截断名和孤立单字不猜");
        var acquire=new TicketEvidence();
        RosterReader.Result Arrive(long serial,TicketEvidence.Focus? pick,string from,string name)=>
            acquire.Observe(Catalog.Theme,17,46,new(from,new[]{name},from=="获得或进阶"){Selected=pick,Mark=new(serial,serial*350)});
        Arrive(1,new("引星棘刺","招募"),"招募列表","引星棘刺");
        ok(acquire.Current(Catalog.Theme,17,46,350)==null,"窄屏到达 · 仅点选不出回执");
        var visit=Arrive(2,null,"获得或进阶","引星棘刺");
        ok(!visit.Eligible&&acquire.Current(Catalog.Theme,17,46,700) is {Name:"引星棘刺",Verb:"招募",Complete:true},"窄屏到达 · 仅弹核对，不算入队");
        Arrive(3,up,"招募列表","真言");
        Arrive(4,null,"获得或进阶","提丰");
        ok(acquire.Current(Catalog.Theme,17,46,1400) is {Complete:false,Verb:"待核"},"窄屏到达 · 进阶选择和别人的到达不串名");
        var complete=new Box("深 海 色",38,36,339,93);
        bool Whole(params Box[] line)=>ArrivalReader.MatchesWholeBand("深海色",line);
        ok(Whole(complete,new Box("DEEPCOLOR",30,136,316,44)),"窄屏到达 · 完整字带位置与姓名吻合");
        ok(!Whole(complete,new Box("后缀",382,33,210,89))&&!Whole(complete with{text="深海色、"}),"窄屏到达 · 尾部有额外文字或符号时不补");
        ok(!Whole(complete with{x=145})&&!Whole(complete with{w=212})&&!Whole(complete with{h=34}),"窄屏到达 · 标题带偏移、裁切与小字排除");
        ok(!Whole(complete with{text="深海"})&&!Whole(complete with{text="其他人"})&&!Whole(),"窄屏到达 · 局部同字和空读不算交叉确认");
        if(LunchCoach.Black)CheckLoanPromotions(ok);
        if(Catalog.Topic=="blackflow"){
            void Pace(bool passed,string what)=>ok(passed,"窄券续读 · "+what);
            TicketAssist.Scope scope=new("blackflow",1,9,12);
            var clock=new NarrowTicketPace();
            long Next(long start,int elapsed=250,bool panel=true)=>
                clock.Next(scope,panel,start,start+elapsed,start+elapsed+1900);
            Pace(Next(1000)==1640&&Next(1670)==2310,"完整五行最多两次短读");
            Pace(Next(2340)==3150&&Next(3150)==5300,"不顺延原定采样且有冷却");
            Pace(Next(5400,250,false)==7550&&Next(7600)==9750&&Next(9900)==12050&&Next(12200,250,false)==14350&&Next(14500)==15140,"静止不循环，离开并过冷却才重开");
            Pace(Next(15150,250,false)==16650&&Next(16650)==18800,"切页即收束");
            clock=new NarrowTicketPace();
            Pace(Next(600,851)==3351&&Next(1600,675)==2665&&Next(2700,780)==4175,"慢机避让");
            clock=new NarrowTicketPace();
            Pace(Next(1000)==1640&&clock.Next(scope with{Run=10},true,1670,1920,3820)==3820,"换局不续旧券");
            clock=new NarrowTicketPace();
            Pace(Next(1000)==1640&&clock.Next(null,true,1670,1920,3820)==3820&&Next(3000)==5150,"手动或中断清除旧期限");
            clock=new NarrowTicketPace();
            Pace(clock.Next(scope with{Window=0},true,400,570,2470)==2470&&
                clock.Next(scope with{Topic="sami"},true,500,700,2600)==2600,"其余主题与无窗口不抢读");
            Pace(clock.Next(scope,true,600,850,1020)==1020&&
                clock.Next(scope,false,1060,1200,1760)==1760&&
                clock.Next(scope,false,1776,2125,4025)==2750,"更早的跟读与确认优先");
            clock=new NarrowTicketPace();
            Pace(Next(200,200,false)==2300&&Next(3000)==3640&&Next(3900,1210)==5315,"无面板不加读且长帧后留间隔");
        }
        if(LunchCoach.Black)CheckTicketSelectionReview(ok);
        ok(before==JsonSerializer.Serialize(run),"五行名条检查不动档案");
    }

    static void CheckTicketSelectionReview(Action<bool,string> ok)
    {
        var full=new Int32Rect(279,57,159,61);
        var loan=new Int32Rect(320,56,106,61);
        var baseRow=new[]{
            new Box("希望",302,12,25,11),new Box("蕾缪安",44,48,46,12),new Box("蕾缪安",375,101,40,13),
            new Box("进阶",383,150,22,12),new Box("进阶",383,224,22,12),
            new Box("放弃",615,450,32,12)};
        var bonus=new Box("收藏品增益",150,41,55,17);
        var verb=new Box("进阶",383,76,22,12);
        var confirm=new Box("确认招募",717,450,58,12);
        TicketFocus.Highlight? Inspect(Int32Rect a,Box[] words,bool b=true)=>
            TicketFocus.Inspect(words,854,480,a,b,Array.Empty<Box>());
        var green=baseRow.Append(bonus).ToArray();
        var blue=baseRow.Append(verb).Append(confirm).ToArray();
        ok(Inspect(full,green) is {Name:"蕾缪安",Action:""},"增益券 · 仅提示核对，不猜招募动作");
        ok(Inspect(loan,blue,false) is {Name:"蕾缪安",Action:"进阶"},"临时券 · 本格动作与姓名同现");
        ok(Inspect(full,blue)==null&&Inspect(loan,green,false)==null,"招募 · 按钮与高亮类别不合时拒绝");
        foreach(int i in Enumerable.Range(0,green.Length)){
            ok(Inspect(full,green.Where((b,j)=>i!=j).ToArray())==null,"增益券 · 条件缺失 "+i);
        }
        foreach(int i in Enumerable.Range(0,blue.Length)){
            ok(Inspect(loan,blue.Where((b,j)=>i!=j).ToArray(),false)==null,"临时券 · 条件缺失 "+i);
        }
        ok(Inspect(full,green.Select((b,i)=>i==1?b with{text="维什戴尔"}:b).ToArray())==null,
            "增益券 · 切换干员时不沿用上一个姓名");
        ok(Inspect(full,green.Append(green[2] with{text="灰喉"}).ToArray())==null,"增益券 · 同格姓名冲突不选");
        ok(Inspect(loan,blue.Append(verb with{text="招募"}).ToArray(),false)==null,"临时券 · 两种动作冲突");
        ok(Inspect(full,green.Select((b,i)=>i==4?b with{y=150}:b).ToArray())==null,
            "增益券 · 同行动词重复不当两行");
        ok(Inspect(full,green.Select((b,i)=>i==2?b with{y=175}:b).ToArray())==null,"增益券 · 下一行同名不挪格");
        ok(Inspect(full,green.Append(new Box("确认留存",398,138,46,12)).ToArray())==null,"增益券 · 弹窗不选");
        ok(Inspect(new Int32Rect(690,57,157,61),green)==null,"增益券 · 裁切拒绝");
    }
    static void CheckLoanPromotions(Action<bool,string> ok)
    {
        void Test(bool passed,string label)=>ok(passed,"临招进阶 · "+label);
        const string n="Stormeye";
        Run Example(int? hope,int reserve,int? rank=1){
            var r=new Run{Floor=5,Difficulty=15,CoachTicket="狙击"};
            if(hope!=null)r.HudStats["希望"]=hope+"/74";
            LunchCoach.Edit(r).ReserveHope=reserve;
            if(rank!=null)LunchCoach.AddMember(r,n,rank.Value);
            return r;
        }
        LunchCoach.Quote ReadOne(Run r,string token,LunchCoach.Voucher kind=LunchCoach.Voucher.Normal)=>
            LunchCoach.Compare(r,LunchCoach.Diagnose(r,null),token,kind).Options.Single();
        bool Rejected(LunchCoach.Quote q)=>!q.Spend&&q.Result.Status==Bento.Strategy.Actionability.Invalid;
        var zero=Example(0,0);
        string start=JsonSerializer.Serialize(zero);
        var unknown=ReadOne(zero,n);
        Test(unknown is {Own:true,Verb:"进阶",Price:null,Quoted:false,Spend:false}&&
            unknown.Result.Status==Bento.Strategy.Actionability.Verify,"已招精一不按首次免费");
        var changes=LunchCoach.OfferEdits(unknown,false);
        var revised=LunchCoach.Requote(n+" 杰西卡=0",n,changes.Single(p=>p.Text=="实付 1 希望").Token);
        Test(revised==n+"=1 杰西卡=0"&&!changes.Any(x=>x.Text=="临时招募"),"改价保留另一名免费的候选");
        var pair=LunchCoach.Compare(zero,LunchCoach.Diagnose(zero,null),revised!);
        var paid=pair.Options.Single(x=>x.Name==n);
        Test(paid is {Own:true,Price:1,Quoted:true,Grade:2,Spend:false}&&
            paid.Result.Status==Bento.Strategy.Actionability.CannotPay&&paid.Result.Left==-1,"零希望付不起进阶");
        Test(pair.Options.Single(x=>x.Name=="杰西卡") is {Price:0,Quoted:true,Own:false,Verb:"首招"}&&
            pair.PriceSummary.Contains("付得起 1 人"),"只数另一位零价候选");
        var exact=ReadOne(Example(1,0),n+"=1");
        Test(exact.Result.Bid.Eligible&&exact.Result.Left==0&&exact.Verb=="进阶","有一希望可核价，不增加人数");
        var hold=ReadOne(Example(1,1),n+"=1");
        Test(!hold.Spend&&hold.Result.Status==Bento.Strategy.Actionability.Save&&hold.Note.Contains("预留"),"动用预留先省下");
        Test(ReadOne(Example(null,0),n+"=1").Result.Status==Bento.Strategy.Actionability.Verify,"未知余额不先扣款");
        Test(ReadOne(zero,n+"=0") is {Quoted:true,Grade:2,Price:0,Own:true} free&&free.Result.Bid.Eligible,"实际零价仍可比较");
        Test(ReadOne(zero,"进阶券 "+n) is {Quoted:true,Price:0,Own:true} coupon&&coupon.Result.Bid.Eligible,"专门进阶券仍为零");
        Test(ReadOne(zero,n,LunchCoach.Voucher.Retrieved).Price==null&&
             ReadOne(zero,n+"=1",LunchCoach.Voucher.Retrieved).Result.Status==Bento.Strategy.Actionability.CannotPay,
             "取回券按当次标价");
        var fresh=Example(0,0,null);
        Test(ReadOne(fresh,n) is {Own:false,Verb:"临招",Quoted:true,Price:0}&&Rejected(ReadOne(fresh,n+"=1")),"首次临招与付费进阶分开");
        Test(Rejected(ReadOne(zero,"+"+n+"=1"))&&Rejected(ReadOne(zero,"*"+n)),"已招禁止再标直升或首次临招");
        Test(Rejected(ReadOne(Example(2,0,2),n+"=1"))&&Rejected(ReadOne(Example(2,0,-1),n+"=1")),"已精二和等级未核不能进阶");
        Test(Rejected(ReadOne(zero,n+"=1",LunchCoach.Voucher.Emergency)),"雇佣锭价不能当进阶希望");
        var limited=Example(2,0);
        Test(LunchCoach.MarkDuty(limited,n,LunchCoach.Duty.Waiting)&&Rejected(ReadOne(limited,n+"=1")),"待战应急人手不能进阶");
        var blocked=Example(2,0);
        Test(LunchCoach.MarkDuty(blocked,n,LunchCoach.Duty.Blocked)&&Rejected(ReadOne(blocked,n+"=1")),"本战禁用时不推荐");
        zero.CoachTicket="近卫";
        Test(Rejected(ReadOne(zero,n+"=1")),"职业不符不放行");
        zero.CoachTicket="狙击";
        Test(start==JsonSerializer.Serialize(zero),"核价不写阵容和余额");
    }
}
