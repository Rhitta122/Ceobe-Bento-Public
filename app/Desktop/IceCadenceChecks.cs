namespace Tide;

public sealed partial class Shell {
    void CheckQuestionClock(string path,Action<bool,string> test,Action<UIElement,string,int,int> render){
        static Board Start(){
            var x=SignalBoard();x.source="可见节点";x.observed=false;return x;
        }
        static Reading Frame(Board b)=>new(b,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),b.floor,1280,720);
        var r=new Run{Id=31,Difficulty=15};var a=Start();
        bool Ready(Run? who=null,Board? first=null,bool wait=false,bool allow=true,int elapsed=150){
            var timer=new IceCadence();
            return timer.Plan(who??r,2,first??a,1000,1000+elapsed,allow,wait);
        }
        const string tag="问号复核 · ";
        void Good(bool pass,string label)=>test(pass,tag+label);
        Good(Ready()&&Ready(elapsed:420)&&!Ready(elapsed:421)&&!Ready(elapsed:-1)&&!Ready(allow:false),"读取时间和用户开关");
        Good(!Ready(new Run{Id=2,Difficulty=14})&&!Ready(new Run{Id=2,Difficulty=15,Done=true})&&
            !Ready(new Run{Id=-4,Difficulty=15}),"限定 N15 实际未结算局");
        r.SetIgnored(a.floor,true);Good(!Ready(),"不确认已排除楼层");r.SetIgnored(a.floor,false);
        foreach(var (name,tweak) in new (string,Action<Board>)[]{
            ("失效",b=>b.ok=false),("非萨米",b=>b.template="sarkaz"),("特殊区域",b=>b.floor=8),("手动点位",b=>b.nodes[0].manual=true),
            ("当前位置为问号",b=>b.nodes[2].current=true),("改写",b=>b.rewrite=true),("历史画面",b=>b.observed=true),
            ("文件导入",b=>b.source="导入 · 可见节点"),("推断连线",b=>b.inferred.Add(new[]{0,2})),("缺线",b=>b.edges.Clear()),
            ("明牌不足",b=>b.nodes.ForEach(x=>x.type="凶戾的预感")),("没有问号",b=>b.nodes.ForEach(x=>x.type="不期而遇"))}){
            var b=Start();tweak(b);Good(!Ready(first:b),name);
        }
        var prior=new Run{Id=2,Difficulty=15};prior.Take(SignalBoard());Good(!Ready(prior),"不重复已经保存的画面");
        var marked=new Run{Id=11,Difficulty=15};IceChange.Live.Mark(marked,SignalBoard());
        Good(!Ready(marked),"层内改写边界");
        IceCadence New(bool wait=false){
            var t=new IceCadence();t.Plan(r,2,a,1000,1150,true,wait);return t;
        }
        var c=New();
        Good(c.Take(r,2,a,1989,3000)==null&&c.Pending&&c.Take(r,2,a,1990,3000)!=null&&
            c.Take(r,2,a,2001,3000)==null,"时间达到后仅触发一次");
        Good(New().Take(r,2,a,2231,3200)==null&&New().Take(r,2,a,2000,2674)==null,"过期和距离主读取过近");
        Good(New().Take(r,3,a,2000,3000)==null&&New().Take(r,2,Start(),2000,3000)==null&&
             New().Take(new Run{Id=4,Difficulty=15},2,a,2000,3000)==null,"换图、换局、撤销");
        Good(!c.Plan(r,2,a,5599,5750,true,false)&&c.Plan(r,2,a,5600,5750,true,false),"主读取之间有冷却");
        c.Drop();Good(!c.Pending&&!c.Plan(r,2,a,5601,5700,true,false),"取消不绕过冷却");
        c.Reset();Good(!c.Pending&&c.Plan(r,2,a,5601,5700,true,false),"新窗口不继承原预约");
        Good(New(true).Take(r,2,a,2000,3000)==null,"改写复核缺帧禁止补读");
        c=New(true);c.Inspected(r.Id,3,Start(),true);Good(!c.Pending,"改写哨点拒绝");
        c=New(true);c.Inspected(r.Id,3,SignalBoard(true),false);Good(!c.Pending,"哨点已换画面");
        c=New(true);c.Inspected(r.Id,3,Start(),false);
        var slot=c.Take(r,2,a,2000,3000);
        Good(slot!=null&&r.Steps.Count==0&&r.Forecasts.Count==0,"哨点通过也不能写入");
        bool Can(Board b,int began=2000,int now=2200,int next=3000)=>IceCadence.Accept(slot!,r,2,a,b,began,now,next);
        var next=Start();var raw=JsonSerializer.Serialize(next);
        Good(Can(next)&&!Can(a)&&!Can(next,2000,2501)&&!Can(next,2000,2100,2249)&&!Can(next,1999,1998)&&
            raw==JsonSerializer.Serialize(next),"只接受独立且及时的确认帧，检查时不改输入");
        next.nodes[1].x+=.014;Good(!Can(next),"同签名但处于拖动");
        next=Start();next.edges.RemoveAt(0);Good(!Can(next),"连线变化");
        next=Start();next.gold=5;Good(!Can(next),"资源变化");
        next=Start();next.nodes[2].type=KeyNodes.Shop;Good(!Can(next),"已经揭晓");
        next=Start();next.rewrite=true;Good(!Can(next),"出现密文");
        using var store=new Journal(Path.Combine(path,"question-confirm"));
        var w=new Shell(store,true);
        w.learnMaps=true;w.run.Difficulty=15;w.nextCapture=12223;
        w.automaticResults=w.autoScan=true;
        bool Schedule(long time)=>w.iceCadence.Plan(w.run,w.epoch,a,time,time+150,true,false);
        Good(Schedule(1000),"结算轮询前可安排问号补读");
        w.PrepareMapRead(false,false,true);
        Good(!w.ObserveResult(null,1680,w.run.Id,null)&&w.iceCadence.Pending&&
            w.iceCadence.Take(w.run,w.epoch,a,2000,4900)!=null,"无结算标题的轻量轮询保留补读");
        Good(Schedule(6000),"轮询后可再次安排");
        w.PrepareMapRead(true,false,false);
        Good(w.iceCadence.Pending,"改写哨点不取消后续补读");
        w.PrepareMapRead(false,false,false);
        Good(!w.iceCadence.Pending,"新的常规读取替代旧预约");
        var title=new SettlementVision.Hit("sami",true,.98,7,7,1);
        Good(Schedule(11000)&&!w.ObserveResult(title,11600,w.run.Id+1,null)&&w.iceCadence.Pending&&
            w.ObserveResult(title,11680,w.run.Id,null)&&!w.iceCadence.Pending&&!w.run.Done,
            "只响应本局结算标题，首帧取消补读但不提前结算");
        w.InterruptSettlement();
        var frame=Start();w.ApplyIce(Frame(frame),false,false);
        Good(w.reading?.Map==frame&&w.run.Map==null&&!frame.observed,"正常读取先等一帧");
        var second=Start();w.CommitQuestion(Frame(second));
        Good(w.run.Map==second&&second.observed&&second.auditVersion==6&&w.nextCapture==12223&&
             ProbeReview.Read(w.run).Any()&&w.run.Forecasts.All(x=>x.Answer==""),"确认保留读图时间和未揭晓状态");
        int steps=w.run.Steps.Count;int count=w.run.Forecasts.Count;
        w.ApplyIce(Frame(Start()),false,false);
        Good(w.run.Steps.Count==steps&&w.run.Forecasts.Count==count,"后续常规读取不重复记同一幅图");
        Board Reveal(){var b=SignalBoard(true);b.observed=false;b.source="可见节点";return b;}
        w.ApplyIce(Frame(Reveal()),false,false);
        Good(!w.run.Forecasts.Any(x=>x.Known),"仅一帧揭晓不确认");
        w.ApplyIce(Frame(Reveal()),false,false);
        Good(ProbeReview.Read(w.run).Any(x=>x.After!=null)&&w.run.Steps.Count==steps+1,"常规连续读图后才能核对答案");
        w.Close();
    }
}
