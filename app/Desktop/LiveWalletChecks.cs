namespace Tide;
public sealed partial class Shell {
    // Exercise the real reading dispatcher in an isolated profile. No stored frames or input.
    void CheckPageTransitions(Action<bool,string> ok){
        if(!example||!testing||target!=null)throw new InvalidOperationException("仅限离屏测试");
        var original=JsonSerializer.Serialize(run);
        var misses=new List<string>();
        void Verify(bool condition,string label){
            if(!condition)misses.Add(label);else ok(true,"连续识别 · "+label);
        }
        try{
            var temp=new Run{Id=run.Id,Difficulty=10,Floor=1,Sarkaz=Catalog.Sarkaz?new():null};
            if(Catalog.Sui)GardenData.Info(temp);
            const string name="维什戴尔";
            LunchCoach.AddMember(temp,name,1);temp.Team.Add(name);
            db.Restore(JsonSerializer.Serialize(temp));
            var start=JsonSerializer.Serialize(run);
            var item=HeldReader.Resolve("玻璃小鸟")!;
            var empty=new Reading(null,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),1,1600,900);
            Verify(Scanner.MovementDrawer(new[]{new Box("选择移动方式00",610,28,140,20)},852,480)==(Catalog.Topic=="blackflow")
                &&!Scanner.MovementDrawer(new[]{new Box("险路尽头",610,28,110,20)},852,480)
                &&!Scanner.MovementDrawer(new[]{new Box("选择移动方式",20,28,110,20)},852,480),"移动面板与真实节点区分");
            var shop=empty with{Shop=new Stall(new[]{new Slot(item,6)},9)};
            var bag=empty with{Held=new HeldSheet(new[]{item},1),Goods=new[]{item}};
            long serial=40;
            void Prime(bool complete){
                receipts.Clear();
                long tick=Environment.TickCount64-650;
                CheckReceipt(new RosterReader.Result("招募列表",new[]{name},false){
                    Selected=new(name,"进阶"),Mark=new(++serial,tick)},false);
                if(complete)Arrive();
            }
            void Arrive()=>CheckReceipt(new RosterReader.Result("获得或进阶",new[]{name},true){
                Mark=new(++serial,Environment.TickCount64-50)},false);
            target=new WindowsList.Target(new IntPtr(7),0,"测试窗口");
            Prime(true);
            Verify(CurrentReceipt is {Complete:true,Verb:"进阶"}&&BossGuide.Rank(run,name)==1,"连续选中和到达仅形成待确认记录");
            foreach(var page in new[]{shop,bag}){
                string kind=page.Shop!=null?"商店":"持有";
                Prime(false);Apply(page,false,false);Arrive();
                Verify(CurrentReceipt is not {Complete:true},kind+"打断选中和到达");
                var squad=new RosterReader.Result("编队",new[]{name,"芬","安赛尔"},true);
                RememberLunch(squad);AddReading(squad,false);var card=LiveCard;
                Verify(card!=null&&coachSquad.Length==3,kind+"前确有编队候选");
                Apply(page,false,false);
                Verify(card!=null&&!SameCard(card)&&LiveCard==null&&coachSquad.Length==0,kind+"后失效旧编队候选");
                Prime(true);Verify(CurrentReceipt is {Complete:true},kind+"导入前有可确认凭证");
                Apply(page,true,true);
                Verify(CurrentReceipt==null,kind+"导入清除旧凭证");
                Verify(run.Bag.Count==0&&BossGuide.Rank(run,name)==1&&JsonSerializer.Serialize(run)==start,
                    kind+"候选不写背包、精英或资源");
            }
            var r=new Run{Id=run.Id,Floor=1};
            var amounts=new Dictionary<string,string>{{"希望","3/12"},{"源石锭","19"}};
            long now=Environment.TickCount64-1300;
            LiveWallet.Push(r,empty,amounts,now);LiveWallet.Push(r,empty,amounts,now+300);
            Verify(LunchCoach.Gold(r)==19,"进店前余额已确认");
            LiveWallet.Push(r,shop,new(),now+600);
            Verify(LunchCoach.Gold(r)==null&&LunchCoach.Hope(r)==3,"回放进店只停用地图余额");
            LiveWallet.Push(r,empty,amounts,now+900);
            Verify(LunchCoach.Gold(r)==null,"出店第一帧不借旧锭");
            LiveWallet.Push(r,empty,amounts,now+1200);
            Verify(LunchCoach.Gold(r)==19,"出店重新双帧确认");
            if(LunchCoach.Black){
                var sample=new Run{Id=run.Id,Floor=1};
                var before=JsonSerializer.Serialize(sample);
                long tick=Environment.TickCount64-4500;
                void PushCoins(Dictionary<string,string> counters)=>LiveWallet.Push(sample,empty,counters,tick+=300);
                Dictionary<string,string> Frame(string amount)=>new(){{"希望","3/12"},{"源石锭",amount}};
                PushCoins(Frame("77"));PushCoins(Frame("77"));
                Verify(LunchCoach.Gold(sample)==77,"结算前按原条件读取锭数");
                var cut=new LiveHeader.Counting(Frame("7"));
                PushCoins(cut);PushCoins(cut);
                Verify(!cut.ContainsKey("源石锭")&&LunchCoach.Gold(sample)==null&&LunchCoach.Hope(sample)==3,"跳字单字截断不报余额且保留希望");
                PushCoins(Frame("7"));
                Verify(LunchCoach.Gold(sample)==null,"跳字截断后清晰个位须重新配对");
                PushCoins(Frame("7"));
                Verify(LunchCoach.Gold(sample)==7,"两张清晰个位仍能确认");
                var rolling=new LiveHeader.Counting(Frame("141"));
                PushCoins(rolling);PushCoins(rolling);
                Verify(!rolling.ContainsKey("源石锭")&&LunchCoach.Gold(sample)==null,"重复结算动画不确认中间值");
                PushCoins(Frame("151"));
                Verify(LunchCoach.Gold(sample)==null,"结算后不同金额不借动画配对");
                PushCoins(Frame("151"));
                Verify(LunchCoach.Gold(sample)==151,"最终金额双帧重新确认");
                PushCoins(new LiveHeader.Counting(Frame("156")));PushCoins(Frame("156"));
                Verify(LunchCoach.Gold(sample)==156&&JsonSerializer.Serialize(sample)==before,"同值到账须另见清晰帧且不写入档案");
            }
            ok(misses.Count==0,"连续识别 · 切页与预算隔离 "+string.Join("、",misses));
        } finally{
            target=null;ForgetFormation();ClearMarket();lastHeld=deskHeld=hudHeld=null;
            reading=null;db.Restore(original);
        }
    }
    static void CheckPoolBoundary(Action<bool,string> ok){
        const string name="未萌生的摇篮";
        Box Top(string label)=>new(label,756,9,115,21);
        var entered=new Reading(null,null,false,"",new[]{Top(name)},Array.Empty<Item>(),0,1600,900);
        void Check(bool state,string label)=>ok(state,"区域交界 · "+label);
        Check(LiveWallet.PoolTitle(entered)==LunchCoach.Black,"特殊区标题按主题隔离");
        if(!LunchCoach.Black)return;
        Check(!LiveWallet.PoolTitle(entered with{Words=new[]{Top(name) with{y=300}}}),"正文提及不算切区");
        Check(!LiveWallet.PoolTitle(entered with{Words=new[]{Top("未萌生的")}}),"标题不全不猜");
        Check(!LiveWallet.PoolTitle(entered with{Words=new[]{Top("未萌生的摇篮") with{x=25}}}),"左侧列表不算切区");
        Check(LiveWallet.PoolTitle(entered with{Words=new[]{Top("未萌生 的摇篮")}}),"保留整条标题内的空隙");
        var b=new Board{floor=4,ok=true,auto=true,template="floor-4-test",source="窗口识别",
            nodes=new(){new(){row=2,col=1,current=true,type="误入奇境",x=.25,y=.4},
                        new(){row=2,col=2,type="林间空地",x=.45,y=.4},
                        new(){row=2,col=3,type="险路尽头",x=.65,y=.4}},edges=new(){new[]{0,1},new[]{1,2}}};
        var r=new Run{Id=172};r.Take(b);
        long now=Environment.TickCount64-3200;
        var home=entered with{Map=b,Floor=b.floor,Words=new[]{Top(Catalog.BlackNames[b.floor])}};
        var hidden=entered with{Words=Array.Empty<Box>()};
        bool Open()=>LunchCoach.Snapshot(r,b,0).Scenario!=null;
        void See(Reading input,int ap=3){
            var values=new Dictionary<string,string>{{"希望","5/69"},{"行动力",ap.ToString()}};
            LiveWallet.Push(r,input,values,now+=65);
            if(!values.ContainsKey("行动力"))throw new Exception("改写原始观察");
        }
        See(home,7);See(home,7);
        Check(!r.PoolHold&&LunchCoach.Stat(r,"行动力")==7&&Open(),"常规层余额可用");
        var before=JsonSerializer.Serialize(r);
        See(entered);
        Check(r.PoolHold&&!Open()&&LunchCoach.Stat(r,"行动力")==null,"新区域首帧撤下旧路线");
        See(entered);
        Check(LunchCoach.Hope(r)==5&&!Open()&&r.Auto("行动力")==null,"保留希望，行动力不跨区");
        See(hidden);See(hidden);
        Check(!Open()&&r.PoolHold&&!LunchCoach.LocalMap(r,b),"无标题与战斗过场不恢复旧路线");
        Check(JsonSerializer.Serialize(r)==before&&r.Map==b&&r.Steps.Count==1,"仅限当局内存，不改图与历史");
        See(home with{Glimpse=b,Map=null});See(home with{Glimpse=b,Map=null});
        Check(!Open()&&r.PoolHold,"局部图不能确认已返回");
        See(home with{MovementPanel=true});See(home with{MovementPanel=true});
        Check(r.PoolHold,"移动抽屉不当作已返回");
        See(home with{Words=Array.Empty<Box>()});See(home with{Words=Array.Empty<Box>()});
        Check(r.PoolHold,"缺失常规层标题不放行");
        b.source="截图导入";See(home);See(home);b.source="窗口识别";
        Check(r.PoolHold,"导入截图不解除实况保护");
        See(home,4);Check(r.PoolHold,"只见一帧常规层仍待核");
        r.Wallet!.Break();See(home,4);Check(r.PoolHold,"中断前后不合成一对");
        See(home,3);Check(r.PoolHold,"前后读数有差异仍待核");
        See(entered);See(home,3);
        Check(r.PoolHold,"重新进黑潭后同值也从首帧开始");
        See(home,3);
        Check(!r.PoolHold&&Open()&&LunchCoach.Stat(r,"行动力")==3,"同位置同余额复核后恢复");
        r.HudStats["行动力"]="9";See(entered);See(entered);
        Check(!Open()&&LunchCoach.Stat(r,"行动力")==null&&r.HudStats["行动力"]=="9","手记不当黑潭预算，原文保留");
        See(home,4);See(home,4);Check(r.PoolHold&&!Open(),"返程读数与手记冲突先核对");
        r.HudStats.Remove("行动力");See(home,4);
        Check(!r.PoolHold&&LunchCoach.Stat(r,"行动力")==4&&Open(),"手记核对后仅用返程行动力");
        See(entered);See(home,5);
        b.nodes[1].type="作战";See(home,5);Check(r.PoolHold,"常规图改变不可拼接资源确认");
        b.nodes[1].type="林间空地";See(home,5);See(home,5);
        Check(!r.PoolHold&&Open()&&r.Steps.Count==1,"同图再次复核无重复记录");
    }
    static void CheckCoveredBudget(Action<bool,string> ok){
        if(Catalog.Topic!="blackflow")return;
        var clear=new Reading(null,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),5,1280,720);
        var panel=clear with{MovementPanel=true,Floor=0};
        var partial=clear with{Prompt=global::Tide.Reading.MovementWait,MovementObscured=true};
        Reading Text(string name,int x=1029)=>clear with{Words=new[]{new Box(name,x,74,165,17)}};
        var switchMode=Text("已卸下加工品并切换为");
        var full=new Dictionary<string,string>{{"源石锭","202"},{"希望","10/74"},{"护盾","3"},{"行动力","4"}};
        var moved=new Dictionary<string,string>{{"源石锭","201"},{"行动力","3"}};
        foreach(var (cover,label) in new[]{(panel,"抽屉"),(partial,"缺线"),(switchMode,"切换")}){
            void Check(bool state,string note)=>ok(state,"移动余额 · "+label+" · "+note);
            var r=new Run{Floor=5};
            LunchCoach.Edit(r).ReserveGold=10;
            long now=Environment.TickCount64-6000;
            bool Send(Reading frame,Dictionary<string,string> fields,int step=100)=>LiveWallet.Push(r,frame,fields,now+=step);
            bool Hidden()=>LunchCoach.Purse(r).Spendable==null&&RelicBridge.View(r).Scene.Coins==null&&
                LunchCoach.Hope(r)==null&&LunchCoach.Stat(r,"行动力")==null&&LunchCoach.Stat(r,"护盾")==null;
            string saved=JsonSerializer.Serialize(r);
            Send(clear,full);Send(clear,full);
            Check(LunchCoach.Purse(r).Spendable==192&&LunchCoach.Stat(r,"行动力")==4,"先按实数扣预留");
            Send(clear,new());Send(Text("已切换移动方式",100),new());Send(Text("移动方式"),new());
            Check(LunchCoach.Gold(r)==202,"普通过场和无关文字不作移动");
            Check(Send(cover,new())&&Hidden()&&r.Wallet!.Hint(r,"源石锭")=="202","遮挡只保留提示");
            Send(cover,new());Send(clear,full);
            Check(Hidden(),"首帧同值也不复用");
            Send(clear,full,0);
            Check(Hidden(),"同时刻复送不能凑两次");
            Send(clear,full);
            Check(LunchCoach.Gold(r)==202&&LunchCoach.Hope(r)==10,"二次独立同值恢复");
            Send(cover,new(){{"行动力","4"}});
            Check(LunchCoach.Gold(r)==null&&LunchCoach.Stat(r,"行动力")==4,"各字段独立保留");
            Send(clear,moved);Send(cover,new());Send(clear,moved);
            Check(Hidden(),"反复开关不能跨中断配对");
            Send(clear,moved);
            Check(LunchCoach.Purse(r).Spendable==191&&LunchCoach.Stat(r,"行动力")==3&&
                LunchCoach.Hope(r)==null&&JsonSerializer.Serialize(r)==saved,"新值只供本局试算");
            LunchCoach.Balance(r,"源石锭","23");
            Send(cover,new());
            Check(LunchCoach.Purse(r).Spendable==13,"手填不受遮挡覆盖");
            LunchCoach.Balance(r,"源石锭","");
            Check(LunchCoach.Gold(r)==null,"清除手填不复活旧值");
            r.Wallet!.Expire(now+46000);
            Check(r.Wallet.Hint(r,"行动力")==null,"待核提示超时撤下");
        }
    }
    static void CheckWalletTime(Action<bool,string> ok){
        var r=new Run{Floor=1};
        var frame=new Reading(null,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),1,1600,900);
        var source=JsonSerializer.Serialize(r);
        string amount="18";
        long start=Environment.TickCount64-11000;
        void Read(int captured,int done)=>LiveWallet.PushCaptured(r,frame,
            new(){{"源石锭",amount}},start+captured,start+done);
        void Test(bool result,string label)=>ok(result,"资源读数时序 · "+label);
        string? Seen()=>r.Wallet?.Seen(r,"源石锭");
        Read(10,6810);Read(7000,7200);
        Test(Seen()==null,"首读耗时不压缩取景间距");
        Read(7400,7600);
        Test(Seen()=="18","两张新画面仍可同值");
        r.Wallet=null;
        Read(100,200);Read(5600,5700);
        Test(Seen()=="18","两端间距均在边界");
        r.Wallet=null;
        Read(100,200);Read(400,5701);
        Test(Seen()==null,"识别完成间距超限");
        Read(5780,5900);Read(6000,6120);
        Test(Seen()=="18","完成间距过长后用近邻画面恢复");
        r.Wallet=null;
        Read(100,220);Read(100,420);
        Test(Seen()==null,"同次取图的二次提交不构成确认");
        Read(500,610);
        Test(Seen()==null,"重复帧不能给下一次垫底");
        Read(640,710);
        Test(Seen()=="18","重复后两个独立时点恢复");
        r.Wallet=null;
        Read(500,600);Read(110,710);Read(210,830);Read(840,960);
        Test(Seen()==null,"倒序不参与下一次配对");
        amount="0";Read(990,1100);Read(1150,1200);
        Test(Seen()=="0","真零仍可双次确认");
        amount="5";Read(1150,1220);
        Test(Seen()==null,"同一帧金额冲突先停用");
        Read(1250,1300);
        Test(Seen()==null,"冲突旧值不能用作首个新读数");
        Read(1350,1400);
        Test(Seen()=="5","冲突后两个新读数恢复金额");
        var damaged=new Box("当前装载的加工品已",1080,78,128,14);
        var walking=new Box("自动切换为徒步跋涉",1082,96,127,14);
        var alert=frame with{Width=1280,Height=720,Words=new[]{damaged,walking}};
        void Empty(params Box[] words)=>LiveWallet.Push(r,alert with{Words=words},new(),start+=100);
        start+=2300;
        Empty(walking);Empty(damaged);
        Test(Seen()=="5","分帧出现的两行不能拼成提示");
        Empty(damaged,new Box("自动切换为徒步跋涉",913,96,127,14));
        Empty(damaged,new Box("自动切换为徒步跋涉",1082,145,127,14));
        Test(Seen()=="5","错列或隔行不能停用读数");
        Empty(walking,damaged);
        var dark=Catalog.Topic=="blackflow";
        Test(Seen()==(dark?null:"5"),"加工品切换的半幅双行提示只在黑流停用余额");
        var follow=new Dictionary<string,string>{{"源石锭","4"}};
        LiveWallet.Push(r,alert,follow,start+=100);
        Test(Seen()==null,"扣费后的单次读数不放行");
        LiveWallet.Push(r,alert,follow,start+=100);
        Test(Seen()=="4","后续两次读稳可恢复预算");
        Test(JsonSerializer.Serialize(r)==source,"观测不改档");
    }
    static void CheckOverflowBalance(Action<bool,string> ok){
        if(Catalog.Topic!="blackflow")return;
        var map=new Reading(new Board{floor=5,ok=true,nodes=new(){new(){x=.45}}},null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),5);
        var first=new Dictionary<string,string>{{"希望","6/12"},{"源石锭","30"},{"行动力","4"},{"目标生命值","8"},{"护盾","1"}};
        var next=new Dictionary<string,string>{{"希望","3/12"},{"源石锭","25"},{"行动力","2"},{"目标生命值","2"},{"护盾","0"}};
        foreach(string prompt in new[]{PartsOverload.Alert,PartsOverload.Unclear}){
            void Check(bool value,string note)=>ok(value,"整理期间 · "+prompt+" · "+note);
            var r=new Run{Floor=5,Difficulty=12};
            LunchCoach.Edit(r).ReserveGold=3;
            LunchCoach.Edit(r).ReserveHope=2;
            var warning=map with{Map=null,Floor=0,Prompt=prompt};
            string original=JsonSerializer.Serialize(r);
            long at=Environment.TickCount64-2700;
            bool Push(Reading frame,Dictionary<string,string> fields)=>LiveWallet.Push(r,frame,fields,at+=150);
            bool Waiting()=>LunchCoach.Gold(r)==null&&LunchCoach.Purse(r).Spendable==null&&
                RelicBridge.View(r).Scene.Coins==null&&LunchCoach.Hope(r)==null&&
                LunchCoach.Stat(r,"行动力")==null&&LunchCoach.Life(r)==null;
            Check(!Push(warning,first)&&r.Wallet==null,"首屏不建预算");
            Push(map,first);Push(map,first);
            Check(LunchCoach.Purse(r).Spendable==27&&LunchCoach.FreeHope(r)==4,"先扣预留");
            Check(Push(warning,first)&&Waiting(),"暂停旧读数并通知试算刷新");
            Check(r.Wallet?.Hint(r,"源石锭")=="30"&&r.Wallet.Hint(r,"希望")=="6/12","保留待核提示");
            Check(!Push(warning,first)&&Waiting(),"复送不能确认");
            Push(map,first);
            Check(Waiting(),"离开后同值也需要两帧");
            Push(warning,new());Push(map,next);
            Check(Waiting(),"整理再次中断配对");
            Push(map,next);
            Check(LunchCoach.Purse(r).Spendable==22&&LunchCoach.FreeHope(r)==1&&
                RelicBridge.View(r).Scene.Coins==25&&LunchCoach.Stat(r,"行动力")==2&&LunchCoach.Life(r)==2,
                "两次一致才采用新值");
            Check(JsonSerializer.Serialize(r)==original,"不替玩家改账");
            LunchCoach.Balance(r,"希望","8/20");LunchCoach.Balance(r,"源石锭","23");
            string written=JsonSerializer.Serialize(r);
            Push(warning,next);
            Check(LunchCoach.FreeHope(r)==6&&LunchCoach.Purse(r).Spendable==20&&
                JsonSerializer.Serialize(r)==written,"手填仍按预留试算");
            LunchCoach.Balance(r,"希望","");LunchCoach.Balance(r,"源石锭","");
            Check(Waiting(),"清掉手填不能恢复整理前旧值");
            r.Wallet!.Expire(at+46000);
            Check(r.Wallet.Hint(r,"源石锭")==null,"提示到期消失");
        }
    }
    void CheckWallet(Action<bool,string> ok,Action<string,int,int> paint){
        CheckPoolBoundary(ok);
        CheckCoveredBudget(ok);
        CheckWalletTime(ok);
        CheckOverflowBalance(ok);
        CheckPageTransitions(ok);
        var original=JsonSerializer.Serialize(run);
        try{
            var r=new Run{Id=run.Id,Difficulty=10,Floor=1,Sarkaz=Catalog.Sarkaz?new():null};
            if(Catalog.Sui)GardenData.Info(r);
            LunchCoach.Edit(r).ReserveHope=2;
            LunchCoach.Edit(r).ReserveGold=3;
            db.Restore(JsonSerializer.Serialize(r));r=run;
            if(LunchCoach.Black){
                var visible=Board.Preview(Catalog.Maps.First(m=>m.floor==1));
                var stage=Catalog.Stages.Single(s=>s.id=="ro6_n_2_5");
                var card=new Reading(null,stage,false,"",Array.Empty<Box>(),Array.Empty<Item>(),2);
                var level=new Dictionary<string,string>{{"指挥等级","3"}};
                ok(LiveHeader.CheckFootprint(card,true,level),"详情遮挡时只用独立脚印复查等级");
                ok(!LiveHeader.CheckFootprint(card,false,level),"详情缺少生命定位不扩读");
                ok(!LiveHeader.CheckFootprint(card with {Event="待核"},true,level),"事件不能借用脚印补详情");
                ok(!LiveHeader.CheckFootprint(card with {Ambiguous=true},true,level),"歧义阶段不能借用脚印");
                ok(!LiveHeader.CheckFootprint(card with {Map=visible},true,level),"完整地图不切换详情规则");
                ok(!LiveHeader.CheckFootprint(card with {Match=null},true,level),"无关卡不进入详情复核");
                ok(!LiveHeader.CheckFootprint(card,true,new(){{"目标生命值","1"}}),"不借脚印确认可疑生命");
                ok(level.Count==1&&!level.ContainsKey("目标生命值"),"复核条件不写生命或余额");
                visible.source="窗口识别";visible.gold=23;r.Log("窗口",visible);preview=null;
            }
            // A short filled bar must never anchor the first digit.
            {
                int gap=Catalog.Sui?192:222;
                var icon=new HeaderGlyphs.Part(78,8,44,44,828);
                var fill=new HeaderGlyphs.Part(132,23,36,32,1090);
                var left=icon with {X=icon.X-9};
                double? Trace(HeaderGlyphs.Part start,Func<int,HeaderGlyphs.Part[]> f)=>
                    HeaderGlyphs.HopeCrest(start,f,100+gap,1,gap);
                ok(Trace(icon,_=>throw new InvalidOperationException())==100,"希望定位 · 清楚的图标沿用原起点");
                ok(Trace(fill,cut=>cut==119?new[]{fill}:new[]{icon,fill})==100,"希望定位 · 跨阈值找回被截去的首位");
                ok(Trace(fill,_=>new[]{fill})==null,"希望定位 · 色条单独出现不读末位");
                ok(Trace(fill,_=>new[]{icon,left})==null,"希望定位 · 同高候选冲突停用");
                ok(Trace(fill,_=>new[]{icon with {X=0}})==null,"希望定位 · 间距不符不能借锭图标定位");
                var thin=new HeaderGlyphs.Part(130,26,19,33,505);
                ok(Trace(thin,_=>new[]{icon,thin})==100,"希望定位 · 细色条不裁掉交易中的余额");
                ok(Trace(thin,_=>new[]{thin})==null,"希望定位 · 缺少上方图标时细色条不提供希望");
                ok(Trace(thin,_=>new[]{left,icon})==null,"希望定位 · 交易中同高双锚不择一");
                ok(Trace(thin,_=>new[]{icon with {Y=28}})==null,"希望定位 · 不能用更低的图案确认细条");
                // A squat, blurred bar passed the old rectangle test as an
                // emblem. An incorrect anchor then turned 10 into 0.
                var joined=new HeaderGlyphs.Part(123,22,24,28,540);
                ok(Trace(joined,_=>new[]{icon,joined})==100,"希望定位 · 交易压缩后保留十位");
                ok(Trace(joined,_=>new[]{joined})==null,"希望定位 · 低锚不读单独的零");
                ok(Trace(joined,_=>new[]{icon,left,joined})==null,"希望定位 · 十位回查保留双锚否决");
                ok(Trace(joined,_=>new[]{icon with{X=8},joined})==null,"希望定位 · 十位回查拒绝错误栏距");
                ok(Trace(icon with{Y=22},_=>throw new InvalidOperationException())==100,"希望定位 · 正确间距不改零余额入口");
            }
            var before=JsonSerializer.Serialize(run);
            long at=Environment.TickCount64-1800;
            var x=new Dictionary<string,string>{{"目标生命值","6/9"},{"护盾","2"},{"希望","9/12"},{"源石锭","19"},{"指挥等级","3"}};
            if(Catalog.Sami){x["抗干扰指数"]="2";x["坍缩值"]="15";}
            if(Catalog.Sarkaz){x["构想"]="3";x["负荷"]="26/20";}
            if(Catalog.Sui){x["票券"]="5";x["烛火"]="4";}
            if(LunchCoach.Black)x["行动力"]="7";
            Reading View(int floor=1,double offset=0)=>new(new Board{floor=floor,ok=true,nodes=new(){new(){x=offset}}},null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),floor);
            void Feed(Reading frame,Dictionary<string,string> fields)=>LiveWallet.Push(r,frame,fields,at+=110);
            Feed(View(),x);
            ok(LunchCoach.Hope(r)==null&&LunchCoach.Gold(r)==null,"首帧不计入预算");
            ok(RelicBridge.View(r).Scene.Coins==null,"首帧不沿用上图余额购买");
            Feed(View(1,.4),x);
            ok(LunchCoach.Hope(r)==9&&LunchCoach.FreeHope(r)==7&&LunchCoach.Gold(r)==19,"跨视角读数一致才进入抓位，扣除希望预留");
            ok(LunchCoach.Life(r)==6&&LunchCoach.Shield(r)==2,"生命、护盾分开");
            var obscured=new Dictionary<string,string>(x);
            obscured.Remove("目标生命值");
            Feed(View(),obscured);Feed(View(1,.8),obscured);
            ok(LunchCoach.Life(r)==null&&LunchCoach.Shield(r)==2&&LunchCoach.Hope(r)==9,
                "生命遮挡停用旧值，护盾和希望仍可用");
            var single=new Dictionary<string,string>(x);
            single["目标生命值"]="1/9";
            Feed(View(1,.4),single);
            ok(LunchCoach.Life(r)==null,"只恢复一帧不能借旧生命");
            Feed(View(1,.8),single);
            ok(LunchCoach.Life(r)==1,"清晰一命仍能确认");
            Feed(View(),x);Feed(View(1,.4),x);
            ok(LunchCoach.Life(r)==6&&LunchCoach.Gold(r)==19,"生命恢复后重新双确认，不影响购买余额");
            ok(RelicBridge.View(r).Scene.Coins==19&&LunchCoach.Purse(r).Spendable==16,"藏品试算扣除锭预留");
            ok(QuoteShop(new Stall(Array.Empty<Slot>(),null)).Data.Scene.Coins==null,"未知店内余额不能套用地图数字");
            ok(QuoteShop(new Stall(Array.Empty<Slot>(),4)).Data.Scene.Coins==4,"店内余额覆盖地图数字");
            if(Catalog.Sami)ok(SamiRoute.Budget(r)==2&&r.Balance("坍缩值")=="15","抗干扰与坍缩值");
            if(Catalog.Sarkaz)ok(new SarkazRun().WithPanel(r).Durability(6)==8&&r.Balance("负荷")=="26/20","萨卡兹允许超载，耐久按生命加护盾");
            if(Catalog.Sui)ok(GardenData.Ticket(r)==5&&GardenMarket.Ingots(r)==19&&GardenData.Life(r)==6,"界园票锭与生命相互独立");
            if(LunchCoach.Black)ok(LunchCoach.Stat(r,"行动力")==7&&LunchCoach.Stat(r,"希望",true)==12,"黑流规划行动力与希望上限");
            ok(JsonSerializer.Serialize(run)==before,"读图和试算不写入记录");
            Nav(0);paint("live",1366,768);
            var token=LunchEditStamp(r.Map);
            var change=new Dictionary<string,string>(x){["希望"]="0/12",["源石锭"]="0"};
            Feed(View(1,.8),change);
            ok(LunchCoach.Hope(r)==null&&LunchCoach.Gold(r)==null&&r.Wallet?.Hint(r,"希望")=="9/12","冲突保留旧显示，停止用旧数");
            ok(token!=LunchEditStamp(r.Map),"资源变化让旧确认失效");
            Nav(0);paint("pending",1100,680);
            Feed(View(1,.9),change);
            ok(LunchCoach.Hope(r)==0&&LunchCoach.FreeHope(r)==0&&LunchCoach.Gold(r)==0&&LunchCoach.Purse(r).Spendable==0,"零余额不是未知");
            LunchCoach.Balance(r,"希望","8/15");
            ok(LunchCoach.Hope(r)==8,"手动优先");
            LunchCoach.Balance(r,"希望","");
            ok(LunchCoach.Hope(r)==0,"清空恢复自动");
            Feed(View(1,.1),new());
            ok(LunchCoach.Hope(r)==null&&r.Wallet?.Hint(r,"希望")=="0/12","遮挡不拿上帧付款");
            Feed(View(),x);r.Wallet!.Break();Feed(View(),x);
            ok(LunchCoach.Hope(r)==null,"断开前后单帧不能凑在一起");
            Feed(View(),x);
            r.Wallet!.EnterShop();
            ok(LunchCoach.Hope(r)==9&&LunchCoach.Gold(r)==null,"进店仅停用旧地图锭数");
            if(LunchCoach.Black){
                var kettle=HeldReader.Resolve("热水壶")!;
                var kiss=HeldReader.Resolve("女妖之吻-γ")!;
                var normal=HeldReader.Resolve("尖叫樱桃-γ")!;
                var mixed=new Stall(new[]{new Slot(kettle,null),new Slot(kiss,8),new Slot(normal,6)},null);
                var eventShop=View() with{Map=null,Shop=mixed};
                ok(!r.Wallet!.CheckShelf(new Stall(new[]{new Slot(normal,6)},9))&&LunchCoach.Hope(r)==9&&LunchCoach.Life(r)==6,"普通货架不抹独立希望与生命");
                ok(!r.Wallet!.CheckShelf(new Stall(new[]{new Slot(kettle,4),new Slot(kiss,8)},null))&&LunchCoach.Hope(r)==9&&LunchCoach.Life(r)==6,"明码可买的壶和女妖之吻不是已交易");
                Feed(eventShop,new());
                ok(LunchCoach.Hope(r)==null&&LunchCoach.Life(r)==null&&r.Wallet!.Hint(r,"希望")=="9/12","同名壶缺价也暂缓使用旧希望和生命");
                ok(LunchCoach.Shield(r)==2&&LunchCoach.Stat(r,"行动力")==7&&LunchCoach.Gold(r)==null,"旧锭不借用，行动与盾不跟着失效");
                ok(!r.Wallet!.CheckShelf(mixed)&&LunchCoach.Hope(r)==null,"同一货架复读不能确认旧数字");
                Feed(View(),x);ok(LunchCoach.Hope(r)==null&&LunchCoach.Life(r)==null,"购买后首帧不恢复旧值");
                Feed(View(),x);ok(LunchCoach.Hope(r)==9&&LunchCoach.Life(r)==6,"重新稳定两帧恢复希望及生命");
                Feed(eventShop with{Shop=new Stall(new[]{new Slot(kiss,null,true)},null)},new());
                ok(LunchCoach.Hope(r)==null&&LunchCoach.Life(r)==6,"仅希望变化的货物不牵连生命，售罄不算入账");
                LunchCoach.Balance(r,"希望","8/15");
                Feed(eventShop,new());
                ok(LunchCoach.Hope(r)==8,"商店待核保留主动手填");
                LunchCoach.Balance(r,"希望","");
                ok(LunchCoach.Hope(r)==null,"移除手填不恢复旧希望");
                var later=new Dictionary<string,string>(x){["希望"]="21/170"};
                Feed(View(),later);Feed(eventShop,new());Feed(View(),later);
                ok(LunchCoach.Hope(r)==null,"跨过商店的两帧不能合并");
                Feed(View(),later);ok(LunchCoach.Hope(r)==21,"按新希望确认，不按商品推算");
                ok(JsonSerializer.Serialize(run)==before,"商店撤下待核数不改变本局");
            }
            Feed(View(),x);Feed(View(),x);
            r.Wallet!.Expire(at+16000);
            ok(LunchCoach.Hope(r)==null&&r.Wallet.Hint(r,"希望")=="9/12","过期不参与决策");
            Feed(View(2),x);ok(r.Wallet==null,"切层清空");
            var unknown=View() with{Map=null,Floor=0};
            Feed(unknown,x);Feed(unknown,x);
            ok(r.Wallet==null&&r.Gold==null&&r.Auto("希望")==null,"异层后无层号的两帧不能借用旧图付款");
            Feed(View(),x);
            ok(r.Auto("希望")==null&&r.Gold==null,"回到本层首帧不放款");
            Feed(View(),x);
            ok(r.Auto("希望")=="9/12"&&r.AutoNumber("源石锭")==19,"回到本层须重新双确认");
            var empty=new Run();
            string pristine=JsonSerializer.Serialize(empty);
            var partial=unknown with{Floor=4,Glimpse=new Board{floor=4,source="局部回看"}};
            var header=unknown with{Floor=4};
            void Push(Reading frame)=>LiveWallet.Push(empty,frame,x,at+=110);
            Push(partial);
            ok(empty.Auto("希望")==null,"无定位初见局部资源先待核");
            Push(header);
            ok(empty.Auto("希望")=="9/12"&&empty.AutoNumber("源石锭")==19,"同层局部与独立顶栏连续双确认");
            ok(empty.Map==null&&empty.Floor==0&&empty.Steps.Count==0&&JsonSerializer.Serialize(empty)==pristine,"局部余额不创建路线或写层号");
            Push(header with{Floor=5});
            ok(empty.Auto("希望")==null,"无定位换层同数不拼接");
            Push(partial);
            ok(empty.Auto("希望")==null,"无定位往返同数仍须新帧");
            Push(partial);
            ok(empty.Auto("希望")=="9/12","无定位回拖同层可再确认");
            Push(partial with{Floor=5});
            ok(empty.Auto("希望")==null&&empty.UnclearLayer,"标题和局部图层号矛盾拒用");
            Push(unknown);Push(unknown);
            ok(empty.Auto("希望")==null&&JsonSerializer.Serialize(empty)==pristine,"冲突后不借无层号过渡帧");
            Feed(View(),x);Feed(View(),x);ResetIceWindow();
            ok(r.Wallet==null&&LunchCoach.Hope(r)==null,"重新绑定窗口清空");
            ok(new Run{Floor=1}.Auto("希望")==null,"同主题新局不串数");
            if(Catalog.Sui){
                Feed(View(),x);Feed(View(),x);
                var fresh=new Board{floor=1,Garden=new(){Mode=854}};
                r.Take(fresh);
                ok(fresh.savedGold==null&&!fresh.resources.ContainsKey("票券"),"界园新图不保存上一视角读数");
            }
        }finally{db.Restore(original);}
    }
}
