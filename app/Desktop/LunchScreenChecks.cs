using System.Windows.Automation;
using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell
{
    void CheckLunchUi(Action<bool,string> check,Action<string,int,int> page,Action<string> tap,Func<string,bool> has)
    {
        if(!testing||!example)throw new InvalidOperationException("需要隔离示例");
        void Shot(string tag,int w=1366,int h=768)=>page(tag,w,h);
        run.CoachTicket="";
        run.HudStats["希望"]="7/12";
        run.Difficulty=15;
        if(Meal.Black){
            run.StageId="ro6_b_4";
            run.HudStats["行动力"]="8";
            run.HudStats["目标生命值"]="4/8";
            Meal.AddMember(run,"芬",1);
            Meal.AddMember(run,"斑点",1);
        }
        var recorded=run.StageId;
        var journal=JsonSerializer.Serialize(run);
        MainRoute();Shot("entry");
        if(Meal.Black){
            check(has("参谋 · 地图建议"),"黑流地图直接展示下一步");
            tap("参谋 · 地图建议");check(currentPage==LunchIndex&&lunchTab==0,"直接看完整路线");
            tap("参谋 · 返回地图");
        }
        tap("本局参谋");
        check(currentPage==LunchIndex&&lunchTab==0,"打开规划，默认路线");
        Shot("route");Shot("narrow",990,600);
        check(JsonSerializer.Serialize(run)==journal,"浏览不改记录");
        if(Meal.Black){
            if(has("切换备选路线")){
                tap("切换备选路线");check(lunchSecond,"查看备选");Shot("alternate");
                tap("切换备选路线");check(!lunchSecond,"回优先路线");
            }
            tap("路径步骤 1");check(lunchSpot>=0,"步骤定位");Shot("tag");
            tap("路线 · 赶路");check(Meal.Read(run).Style==Bento.Strategy.Intent.Rush,"偏好切换");
        }
        lunchQuote="伊内丝=5 *安赛尔 维什戴尔=7 桃金娘=2";
        var before=JsonSerializer.Serialize(run);
        tap("参谋 · 招募");tap("参谋 · 比较券面");Shot("draft");Shot("draft-small",990,600);
        check(JsonSerializer.Serialize(run)==before,"比较不直接扣费");
        check(has("参谋 · 改价 伊内丝"),"单人价格可调整");
        check(EvidenceText("参谋 · 券面预算").Contains("本次列出 4 人"),"券面保留四人并显示预算对照");
        if(Meal.Black){
            lunchQuote="纯烬艾雅法拉=2 斑点=1 桃金娘=3 砾=4";
            lunchKind=Meal.Voucher.Emergency;
            run.StageId="";
            LunchRefresh(false);Shot("hire-save");
            check(Meal.Compare(run,Meal.Diagnose(run,null),lunchQuote,lunchKind).Hire==null,"已有续航，纯烬群疗不能补清杂");
            lunchQuote+=" 维什戴尔=3";LunchRefresh(false);Shot("hire");
            check(Meal.Compare(run,Meal.Diagnose(run,null),lunchQuote,lunchKind).Hire is {} hired&&hired.Picks.Contains("维什戴尔"),"新增清杂候选才显示一次作战组合");
            lunchKind=Meal.Voucher.Normal;lunchQuote="";run.StageId=recorded;
        }
        tap("参谋 · 更换目标");Shot("targets");
        string target=Meal.Black?"ro6_b_6":Catalog.Sami?"ro3_b_6_b":Catalog.Sarkaz?"ro4_b_7":Catalog.Stages.First(s=>s.kind.StartsWith("首领")).id;
        tap("目标 · "+target);
        check(Meal.Target(run)?.id==target&&run.StageId==recorded&&lunchTab==2,"锁定目标，不改实况关卡");
        Shot("battle");
        var crew=Meal.Diagnose(run,Meal.Target(run));
        var initialState=JsonSerializer.Serialize(run);
        if(crew.Active.Length>0){
            tap("参谋 · 阶段试算");
            bool empty=Catalog.Sarkaz;
            check(lunchTrial!=null&&lunchTrial.Selected.Count==(empty?0:crew.Active.Length),"阶段只看可用名单，莲座不猜送达");
            string name=crew.Active.First();
            tap("阶段名单 · "+name);
            var preview=Meal.Diagnose(run,crew.Target,crew.TeamOnly,lunchTrial);
            check(preview.Active.Contains(name)==empty&&preview.Active.Length==(empty?1:crew.Active.Length-1),"阶段排除或选回，立即重算");
            check(empty==preview.Tactics.Any(t=>t.Contains("无忧觉只看")),"换场提示与目标相符");
            Shot("phase",990,600);
            tap("参谋 · 阶段试算");
            check(lunchTrial==null&&JsonSerializer.Serialize(run)==initialState,"结束试算不改本局");
            tap("参谋 · 阶段试算");tap("参谋 · 招募");
            check(lunchTrial==null&&JsonSerializer.Serialize(run)==initialState,"切招募清除试算");
            tap("参谋 · 打法");
        }
        if(Meal.Black){
            var stage=Meal.Target(run);
            var cfg=Meal.Edit(run);
            var names=BG.Members(run);
            var previous=cfg.Out.ToArray();
            foreach(var n in names)cfg.Out.Add(BG.Identity(n));
            foreach(var key in new[]{"浊心斯卡蒂","黑键","赫德雷","令"}){
                Meal.AddMember(run,key,2);cfg.Out.Remove(BG.Identity(key));
                int choice=key is "黑键" or "令"?2:3;
                check(Meal.FixSkill(run,stage,key,choice),"可锁定 "+key+" "+choice+" 技");
            }
            LunchRefresh(false);
            var planned=Meal.Diagnose(run,stage);
            Shot("skills");Shot("skills-small",990,600);
            check(has("参谋 · 技能 浊心斯卡蒂")&&has("参谋 · 技能 黑键"),"技能选择入口可见");
            check(planned.Plan.Skills.Count==4,"只评估当前可用四人 "+string.Join("、",planned.Active));
            check(planned.Plan.Missing.Contains(Bento.Strategy.Role.Heal)&&
                planned.Plan.Partial.Contains(Bento.Strategy.Role.Area),"指定技能后重算可上场缺口："+
                string.Join("、",planned.Plan.Skills.Select(s=>s.Key+" "+s.Value.Primary+"/"+s.Value.Conditional)));
            foreach(var key in new[]{"浊心斯卡蒂","黑键","赫德雷","令"})Meal.FixSkill(run,stage,key,0);
            cfg.Out.Clear();foreach(var key in previous)cfg.Out.Add(key);
        }
        tap("参谋 · 本局设置");Shot("setup");Shot("setup-small",990,600);
        check(has("参谋 · 编队上限"),"可按实际编队容量推演");
        string prior=JsonSerializer.Serialize(run);
        tap("参谋 · 试派");Shot("dispatch");Shot("dispatch-small",950,580);
        tap("参谋 · 试派");
        check(prior==JsonSerializer.Serialize(run),"试派核对后收起，不改变本局或目标");
        if(Meal.Black&&run.Map is {} board){
            board.source="窗口识别";board.auto=true;board.meters=new(6,4,0,20);
            var beforeEdit=JsonSerializer.Serialize(run);
            LunchRefresh(false);Shot("meters",950,580);
            tap("填入候选");
            check(JsonSerializer.Serialize(run)==beforeEdit,"填入前后不修改余额");
            tap("确认余额");
            check(Meal.Hope(run)==0&&Meal.Stat(run,"行动力")==6&&Meal.Gold(run)==20,"确认候选后才同步，能记录零");
            Shot("confirmed");
            check(has("参谋 · 分队")&&has("实托邦 · 理念")&&has("实托邦 · 方针"),"本层实托邦和分队可选");
            var district=Meal.Edit(run);
            string priorSquad=district.Squad,priorTarget=district.Target;
            var next=Catalog.Stages.First(x=>x.floors.Contains(board.floor)&&x.kind=="普通");
            district.Squad="文明开化";district.Target=next.id;
            check(Meal.SetDistrict(run,board,7,3),"在示例地图登记停止点和激进");
            LunchRefresh(false);Shot("district");Shot("district-small",990,600);
            tap("实托邦 · 应用到目标");
            check(Meal.Linked(run,board,next),"确认本关后才改变备战");
            tap("参谋 · 打法");Shot("affected-battle");
            check(Meal.Diagnose(run,next).Tactics.First().Contains("自然回费"),"按阶段优先提示回费压力");
            check(Meal.Diagnose(run,next).Tactics.Any(z=>z.Contains("芬 1技")),"在可上阵的本局名单里定位回费手");
            tap("参谋 · 本局设置");tap("实托邦 · 清除");
            check(!Meal.Linked(run,board,next)&&!has("实托邦 · 应用到目标"),"清除理想源即解除战术加权");
            Shot("district-cleared");tap("实托邦 · 清除");
            check(!Meal.Gone(Meal.Read(run))&&!Meal.Linked(run,board,next),"撤回后需重新确认当前关");
            var afterZone=Meal.Edit(run);
            afterZone.Squad=priorSquad;afterZone.Target=priorTarget;
            Meal.SetDistrict(run,board,0,-1);LunchRefresh(false);
        }
        bool initial=Meal.Read(run).TeamOnly;
        tap("参谋 · 切换编队");check(initial!=Meal.Read(run).TeamOnly,"按编队过滤");
        tap("参谋 · 切换编队");check(initial==Meal.Read(run).TeamOnly,"恢复本局可用名单");
        tap("参谋 · 更换目标");tap("参谋 · 自动目标");
        check(Meal.Read(run).Target==""&&run.StageId==recorded,"回到实况");
        var prevRoster=JsonSerializer.Serialize(run);
        RememberLunch(new("招募列表",new[]{"克洛丝","伊内丝"},false));
        tap("参谋 · 招募");tap("参谋 · 采用此券");
        check(lunchQuote=="克洛丝 伊内丝"&&JsonSerializer.Serialize(run)==prevRoster,"识别券仅供比较");
        RememberLunch(new("招募列表",new[]{"逻各斯"},false));
        LunchRefresh(false);tap("参谋 · 采用此券");
        check(lunchQuote=="逻各斯","第二张券不合并第一张的候选");
        if(Meal.Black){
            // Real control path, fresh test run. Do not expose these inputs to the player profile.
            void Lv(bool pass,string text)=>check(pass,"LV132_"+text);
            {
                var skill=new Box("技能",119.5,259.7,31.5,15.5);
                var branch=new Box("分支+",258.7,259.7,40.5,15.5);
                var lockTag=new Box("进阶后解锁",170.1,587.7,75.7,14.9);
                var verb=new Box("招募",900,120,24,13);
                var here=new Box("令",875,157,14,13);
                foreach(string n in new[]{"令","空","砾","孑","黍"}){
                    var badge=new Box(n,133.9,581.9,22.9,22.9);
                    var both=new[]{skill,branch,verb,lockTag,badge,here with{text=n}};
                    var revised=RosterReader.WithoutWideBadge(both,1280,720);
                    Lv(!revised.Contains(badge)&&revised.Contains(both[^1])&&revised.Length==5,"技能锁图标与真卡分离 "+n);
                    Lv(new[]{skill,branch,verb,lockTag}.All(t=>{
                        var part=both.Except(new[]{t}).ToArray();
                        return ReferenceEquals(part,RosterReader.WithoutWideBadge(part,1280,720));
                    }),"非完整锁标不删 "+n);
                }
                Lv(VoucherDraft.Alerts(Array.Empty<VoucherLevels.Seen>(),1,new[]{1,4}).Contains("第1、4行"),"未认清免费时标出行");
                Lv(VoucherDraft.Advances(new[]{"调香师"},1).Contains("不按首招比较"),"进阶与首招分列");
            }
            Button AdoptLevel(){
                Button? FindLevel(System.Windows.DependencyObject e){
                    if(e is Button btn&&(btn.Uid=="参谋 · 采用此券"||AutomationProperties.GetName(btn)=="参谋 · 采用此券"))return btn;
                    for(int i=0;i<VisualTreeHelper.GetChildrenCount(e);i++)
                        if(FindLevel(VisualTreeHelper.GetChild(e,i)) is {} ret)return ret;
                    return null;
                }
                ((UIElement)Content).UpdateLayout();
                return FindLevel((UIElement)Content)??throw new InvalidOperationException("缺少券面入口");
            }
            string old=lunchQuote;var priorKindLv=lunchKind;
            lunchKind=Meal.Voucher.Normal;
            RosterReader.Result Example(int lv)=>new("招募列表",new[]{"刻刀","骋风"},false){
                Training=new Dictionary<string,int>{{"刻刀",1},{"骋风",lv},{"银灰",90}}};
            foreach(var role in new[]{"阿米娅","近卫阿米娅","医疗阿米娅"}){
                var mixed=LunchCard.From(run,new RosterReader.Result("招募列表",new[]{role,"骋风"},false){
                    Training=new Dictionary<string,int>{{role,70},{"骋风",60}}},1);
                Lv(mixed!=null&&mixed.Candidate(role)==role&&mixed.Candidate("骋风")=="骋风@60"&&mixed.Training.Count==1,
                    "同名形态需手工核实，保留旁卡等级 "+role);
            }
            {
                RosterReader.Result Sparse(string text)=>new("招募列表",new[]{"罗宾","维荻"},false){
                    Training=new Dictionary<string,int>{{"罗宾",1},{"维荻",1}},
                    SupplementaryHints=new[]{text}};
                RememberLunch(Sparse("乌有 Lv.1"));LunchRefresh(false);
                var uncertain=LiveCard!;var older=AdoptLevel();
                Lv(uncertain.Details.Contains("乌有 Lv.1")&&uncertain.Details.Contains("未加入")&&
                    !uncertain.Names.Contains("乌有")&&!uncertain.Training.ContainsKey("乌有"),"补读提示隔离");
                Lv(RememberLunch(Sparse("松果 Lv.60"))&&!SameCard(uncertain),"同名单补读有变撤销旧入口");
                older.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Lv(lunchQuote==old,"旧提示不带入花费");
                LunchRefresh(false);AdoptLevel().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Lv(lunchQuote=="罗宾@1 维荻@1","补读不自动填入，也不填价格");
                lunchQuote=old;lunchIntake=null;
            }
            RememberLunch(Example(60));LunchRefresh(false);
            var stale=AdoptLevel();var first=LiveCard!;
            Lv(first.Training.Count==2&&first.Details=="刻刀 Lv.1、骋风 Lv.60","同卡姓名与等级绑定");
            Lv(!RememberLunch(Example(60))&&SameCard(first),"原样续读");
            Lv(RememberLunch(Example(50))&&!SameCard(first),"同名换等级撤销旧按钮");
            stale.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Lv(lunchQuote==old,"过期点击不覆盖原名单");
            LunchRefresh(false);AdoptLevel().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Lv(lunchQuote=="刻刀@1 骋风@50","只传本次等级不填价");
            var priced=Meal.Requote(lunchQuote,"刻刀","刻刀=0")!;
            priced=Meal.Requote(priced,"骋风","骋风=0")!;
            Lv(priced=="刻刀@1=0 骋风@50=0","逐人改实价保留原等级");
            Lv(Meal.Requote(priced,"骋风","*骋风")=="刻刀@1=0 *骋风","临招不继承自有等级");
            Lv(Meal.Requote(priced,"刻刀","+刻刀=0")=="+刻刀=0 骋风@50=0","直升不继承原等级");
            Lv(Meal.Requote(priced,"骋风","")=="刻刀@1=0","移除不串卡");
            var options=BG.ReadOffers(priced,out var rejected);
            Lv(rejected.Length==0&&options.Length==2&&options.All(q=>q.Price==0)&&
                options[0].Level==1&&options[1].Level==50,"零价不等于零级");
            foreach(var invalid in new[]{"刻刀@0","刻刀@71","刻刀@-1","刻刀@+1","刻刀@05","刻刀@1@1","*刻刀@1","+刻刀@1",
                "刻刀@1=0 刻刀@2=0","进阶券 刻刀@1","刻刀@1=101","刻刀@60 刻刀"})
                Lv(BG.ReadOffers(invalid,out var bad).Length==0&&bad.Length>0,"拒绝冲突 "+invalid);
            RememberLunch(new("招募列表",new[]{"刻刀","骋风"},false));LunchRefresh(false);
            AdoptLevel().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Lv(lunchQuote=="刻刀 骋风","下一券缺读不沿用");
            Lv(JsonSerializer.Serialize(run)==prevRoster,"核对改价不写本局");
{
                Button? FindEdit(System.Windows.DependencyObject view,string uid){
                    if(view is Button key&&(key.Uid==uid||AutomationProperties.GetName(key)==uid))return key;
                    for(int i=0;i<VisualTreeHelper.GetChildrenCount(view);i++)
                        if(FindEdit(VisualTreeHelper.GetChild(view,i),uid) is {} match)return match;
                    return null;
                }
                void PressEdit(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Button Edit(string uid){
                    ((UIElement)Content).UpdateLayout();
                    return FindEdit((UIElement)Content,"参谋 · "+uid)??throw new InvalidOperationException("缺少补人入口 "+uid);
                }
                Button Arm(){PressEdit(Edit("核对补人"));return Edit("确认同券补入");}
                RosterReader.Result Cases(string candidate="宴", int level=45)=>new("招募列表",new[]{"刻刀","缠丸"},false){
                    Training=new Dictionary<string,int>{{"刻刀",1}},
                    ReviewCards=new VoucherLevels.Seen[]{
                        new("刻刀",1,false,false),new("骋风",60,true,false),
                        new("缠丸",1,false,false),new("砾",60,true,true),new(candidate,level,true,false)},
                    UnnamedFree=1,SupplementaryHints=new[]{"骋风 Lv.60",candidate+" Lv."+level}};
                var oldJob=run.CoachTicket;
                run.CoachTicket="";
{
                    RosterReader.Result TrialSingle(string ordinary="白雪")=>new("招募列表",new[]{ordinary,"阿米娅"},false){
                        ReviewCards=new VoucherLevels.Seen[]{new("预备干员-后勤",55,true,true),new("骋风",60,true,false)}};
                    lunchQuote="宴@45=0";RememberLunch(TrialSingle());LunchRefresh(false);
                    Button SinglePreview(){
                        PressEdit(Edit("逐个核"));PressEdit(Edit("单补 预备干员-后勤"));return Edit("确认单人");
                    }
                    PressEdit(Edit("逐个核"));
                    var lateButton=Edit("单补 骋风");
                    var firstClick=SinglePreview();
                    PressEdit(lateButton);
                    Lv(ReferenceEquals(firstClick,Edit("确认单人")),"同页旧人名不抹掉新预览");
                    Lv(lunchQuote=="宴@45=0","点到疑似临招不填人价");
                    RememberLunch(TrialSingle("梅"));LunchRefresh(false);PressEdit(firstClick);
                    Lv(lunchQuote=="宴@45=0","换页后旧临招确认无效");
                    var oldConfirm=SinglePreview();var confirmNow=SinglePreview();
                    PressEdit(oldConfirm);Lv(lunchQuote=="宴@45=0","新的单人预览使旧确认失效");
                    PressEdit(confirmNow);
                    Lv(lunchQuote=="宴@45=0 *预备干员-后勤","逐个核临招需单独确认不转入等级");
                    PressEdit(confirmNow);
                    Lv(lunchQuote=="宴@45=0 *预备干员-后勤","旧临招确认连点不能重复");
                    PressEdit(Edit("逐个核"));
                    Lv(FindEdit((UIElement)Content,"参谋 · 单补 预备干员-后勤")==null&&
                       FindEdit((UIElement)Content,"参谋 · 单补 阿米娅")==null,"逐个核排除同名和已加入人选");
                    var liveOne=Edit("单补 梅");
                    lunchQuote="宴";lunchQuote="宴@45=0 *预备干员-后勤";PressEdit(liveOne);
                    Lv(FindEdit((UIElement)Content,"参谋 · 确认单人")==null,"相同草稿被改回仍须新确认");
                    PressEdit(Edit("逐个核"));PressEdit(Edit("单补 梅"));PressEdit(Edit("确认单人"));
                    Lv(lunchQuote=="宴@45=0 *预备干员-后勤 梅","单补普通只给姓名");
                    PressEdit(AdoptLevel());Lv(lunchQuote=="梅","采用原名单不替同名形态选职业");
                    lunchQuote="";
                    var mixed=new RosterReader.Result("招募列表",new[]{"白雪","调香师","预备干员-后勤","阿米娅"},false){
                        VisiblePromotions=new[]{"调香师"},
                        ReviewCards=new VoucherLevels.Seen[]{new("预备干员-后勤",55,true,true),new("骋风",60,true,false)}};
                    RememberLunch(mixed);LunchRefresh(false);PressEdit(AdoptLevel());
                    Lv(lunchQuote=="白雪","采用跳过临招、进阶和同名形态");
                    PressEdit(Edit("逐个核"));PressEdit(Edit("单补 骋风"));PressEdit(Edit("确认单人"));
                    Lv(lunchQuote=="白雪 骋风@60","分区单补可核等级，不带价格");
                    var user=new Run();var marked=LunchCard.From(user,new RosterReader.Result("招募列表",new[]{"梅","调香师"},false){
                        VisiblePromotions=new[]{"调香师"}},30)!;
                    Lv(!VoucherDraft.Singles(marked,user,"").Any(s=>s.Name=="调香师"),"未核已招不补进阶");
                    user.Team.Add("调香师");
                    Lv(!VoucherDraft.Singles(marked,user,"").Any(s=>s.Name=="调香师"),"不明阶段不补进阶");
                    user.Elite["调香师"]=1;
                    var offerOne=VoucherDraft.Singles(marked,user,"").Single(s=>s.Advance&&s.Name=="调香师");
                    var reviewed=VoucherDraft.PickOne(marked,user,"",offerOne,120);
                    Lv(reviewed?.After=="调香师","已招精一可单独核对且不猜进阶价");
                    var uncertain=marked with{Promotions=Array.Empty<string>()};
                    var pending=VoucherDraft.Singles(uncertain,user,"").Single(t=>t.Name=="调香师");
                    Lv(pending.Advance&&pending.Level==null&&!pending.Temporary&&
                        VoucherDraft.PickOne(uncertain,user,"",pending,120)?.After=="调香师","同名已招精一只给手动进阶核对");
                    var noisy=uncertain with{Page=new VoucherLevels.Seen[]{new("调香师",60,true,false)}};
                    Lv(!VoucherDraft.Singles(noisy,user,"").Any(t=>t.Name=="调香师"),"已招和招募文字冲突，不用普通卡补进阶");
                    string Part(string text,params string[] labels)=>VoucherLevels.PromotionTail(text,labels);
                    Lv(Part("n3tr","Mon3tr")=="Mon3tr","进阶可复核英数尾段");
                    Lv(Part("n3tr","Mon3tr","Xn3tr")=="","同尾段冲突");
                    Lv(Part("n3tr","Mon3tr","N3TR")=="","已有同名拒推");
                    Lv(Part("3tr","Mon3tr")==""&&Part("3t1r","Mo3t1r")=="","尾段太短");
                    Lv(Part("abcd","Xabcd")==""&&Part("白面鹗","白面鸮")==""&&Part("A*2b","xA*2b")=="","字母中文标点不补");
                    Lv(Part("n3tr","XMon3tr")==""&&Part("n3tr","干员n3tr")=="","长缺口和非英文姓名不补");
                    var english=marked with{Promotions=new[]{"Mon3tr"}};
                    Lv(!VoucherDraft.Singles(english,user,"").Any(q=>q.Name=="Mon3tr"),"未招尾段不补");
                    user.Team.Add("Mon3tr");user.Elite["Mon3tr"]=1;
                    var manual=VoucherDraft.Singles(english,user,"").Single(q=>q.Name=="Mon3tr");
                    Lv(manual.Advance&&!manual.Temporary&&manual.Level==null&&
                        VoucherDraft.PickOne(english,user,"",manual,120)?.After=="Mon3tr"&&
                        !VoucherDraft.Ordinary(english).Contains("Mon3tr"),"进阶单人确认无价无等级");
                    user.Elite["Mon3tr"]=2;
                    Lv(VoucherDraft.PickOne(english,user,"",manual,120)==null,"进阶尾段确认过期");
                    var tail=Enumerable.Repeat((byte)48,64*20).ToArray();
                    Lv(VoucherLevels.CompleteTail(tail,64+2,0,0)==false,"尾侧截断不解单字");
                    tail=Enumerable.Repeat((byte)48,80*20).ToArray();
                    Lv(VoucherLevels.CompleteTail(tail,80,3,0),"完整暗底可核单字");
                    tail[80*7+30]=0;
                    Lv(!VoucherLevels.CompleteTail(tail,80,3,0),"黑遮挡不解单字");
                    Lv(!VoucherLevels.CutAfterGlyph(tail,80,3,0),"单像素不撤已有名");
                    for(int j=0;j<20;j++)Array.Fill(tail,(byte)20,j*80+18,17);
                    Lv(VoucherLevels.CutAfterGlyph(tail,80,3,0),"暗遮挡撤单字");
                    for(int j=0;j<20;j++)Array.Fill(tail,(byte)247,j*80+18,17);
                    Lv(VoucherLevels.CutAfterGlyph(tail,80,3,0),"白遮挡撤单字");
                    Lv(VoucherLevels.CutAfterGlyph(tail,80,54,0),"截断拒绝单字");
                    Array.Fill(tail,(byte)46);
                    Lv(!VoucherLevels.CutAfterGlyph(tail,80,3,0),"原生完整平涂背景保留");
                    for(int j=0;j<20;j++)Array.Fill(tail,(byte)(44+j%5),j*80+52,16);
                    Lv(VoucherLevels.CutAfterGlyph(tail,80,3,0),"单字后遮挡区与底图不连续");
                    Array.Fill(tail,(byte)48);
                    tail[80*7+30]=125;
                    Lv(!VoucherLevels.CompleteTail(tail,80,3,0),"后有笔画不解单字");
                    Lv(!VoucherLevels.LabelSupported("梅",new[]{"梅","梅","梅"},3),"单字不可走长名");
                    Lv(!VoucherLevels.LabelSupported("清流",new[]{"清流","清流","清流","清道夫"},3),"同格多名不解进阶");
                    Lv(VoucherLevels.LabelSupported("清流",new[]{"清流","清流","清流",""},3),"完整进阶姓名补核");
                    Lv(!VoucherLevels.LabelSupported("清流",new[]{"清流","清流","",""},3),"进阶姓名缺支持");
                    user.Elite["调香师"]=2;
                    Lv(VoucherDraft.PickOne(marked,user,"",offerOne,120)==null,"进阶后作废");
                }
                {
                    RememberLunch(Cases());LunchRefresh(false);
                    var snap=LiveCard!;
                    var line="宴=0  骋风=3、缠丸@1 *砾";
                    var single=VoucherDraft.Singles(snap,run,line).Single(t=>t.Name=="骋风");
                    Lv(single.FillLevel&&single.Level==60&&!single.Temporary&&!single.Advance,"同券仅补缺失等级");
                    Lv(VoucherDraft.PickOne(snap,run,line,single,400)?.After=="宴=0  骋风@60=3、缠丸@1 *砾","保留每个分隔和已有价格");
                    Lv(VoucherDraft.PickOne(snap,run,line,single,line.Length)==null,"等级补入不截断");
                    foreach(var ticket in new[]{"骋风@1","骋风@60","骋风@1=0","骋风=3 骋风","*骋风","+骋风","骋风=3/未确认","进阶券 骋风","骋风=03"})
                        Lv(!VoucherDraft.Singles(snap,run,ticket).Any(t=>t.Name=="骋风"&&t.FillLevel),"已填或格式不明确时不补 "+ticket);
                    Lv(!VoucherDraft.Singles(snap,run,"砾").Any(t=>t.Name=="砾"),"临招不向普招转等级");
                    Lv(!VoucherDraft.Singles(snap with{Training=new Dictionary<string,int>{{"骋风",30}}},run,"骋风").Any(t=>t.Name=="骋风"),"同格等级冲突不补");
                    Lv(!VoucherDraft.Singles(snap with{Promotions=new[]{"骋风"}},run,"骋风").Any(t=>t.Name=="骋风"),"进阶不转等级");
                    Lv(VoucherDraft.PickOne(snap,run,"骋风=0",single,400)?.After=="骋风@60=0","零价仍为零价");
                    Lv(VoucherDraft.PickOne(snap,run,"骋风",single,400)?.After=="骋风@60","未知价格继续留空");
                    Lv(VoucherDraft.PickOne(snap,run,"骋风",single with{Level=50},400)==null,"不接收更换的等级");
                    Button FillPreview(){
                        PressEdit(Edit("逐个核"));PressEdit(Edit("单补 骋风"));return Edit("确认单人");
                    }
                    lunchQuote=line;LunchRefresh(false);var trial=FillPreview();
                    Lv(lunchQuote==line,"选择等级后原文未变");
                    RememberLunch(Cases("慕斯",60));LunchRefresh(false);PressEdit(trial);
                    Lv(lunchQuote==line,"换页不接受旧补级");
                    var obsoleteFill=FillPreview();lunchQuote="骋风";lunchQuote=line;PressEdit(obsoleteFill);
                    Lv(lunchQuote==line,"等级预览拒绝编辑后恢复");
                    var live=FillPreview();PressEdit(live);PressEdit(live);
                    Lv(lunchQuote=="宴=0  骋风@60=3、缠丸@1 *砾","补级不重复追加且保留原价");
                    Lv(JsonSerializer.Serialize(run)==prevRoster,"补级不改本局");
                }
                string start="刻刀@30=2 *砾 +缠丸";
                lunchQuote=start;
                RememberLunch(Cases());LunchRefresh(false);
                var origin=LiveCard!;
                var seen=origin.Details;
                Lv(seen.Contains("骋风")&&seen.Contains("疑似临招")&&seen.Contains("未认清")&&!seen.Contains("。。"),"补读未核免费与临招分列");
                var item=VoucherDraft.Prepare(origin,start,"",400)!;
                Lv(item!=null&&item.After==start+" 骋风@60 宴@45","补读预览保留原价和标记");
                Lv(VoucherDraft.Prepare(origin,"进阶券 刻刀","",400)==null,"进阶券禁止混页");
                Lv(VoucherDraft.Prepare(origin,start+" 刻刀=0","",400)==null,"手填重复或冲突时拒绝");
                Lv(VoucherDraft.Prepare(origin,start,"医疗",400)==null,"异职业不补");
                Lv(VoucherDraft.Prepare(origin,start,"",start.Length)==null,"不写半截名单");
                Lv(VoucherDraft.Prepare(origin with {Page=origin.Page.Append(new VoucherLevels.Seen("宴",null,false,false)).ToArray()},start,"",400)==null,"同名异值整批拒绝");
                Lv(VoucherDraft.Prepare(origin with {Page=origin.Page.Append(new VoucherLevels.Seen("宴@",null,false,false)).ToArray()},start,"",400)==null,"非法姓名整批拒绝");
                Lv(VoucherDraft.Prepare(origin with {Page=new VoucherLevels.Seen[]{new("医疗阿米娅",null,false,false),new("骋风",1,true,false)}},"阿米娅","",400)==null,"同人异形态整批拒绝");
                Lv(VoucherDraft.Prepare(origin with {Topic="sami"},start,"",400)==null,"其他主题隔离");
                Lv(VoucherDraft.Prepare(origin with {Source=RosterReader.HireView},start,"",400)==null,"应急雇佣隔离");
                var p=new PageReview(origin,origin.Tick,quoteRevision,start,"",item!);
                Lv(p.Valid(run,origin,p.Created+119999,quoteRevision,start)&&!p.Valid(run,origin,p.Created+120000,quoteRevision,start)&&
                    !p.Valid(run,origin,p.Created-1,quoteRevision,start),"单调时钟和确认有效期");
                Lv(!p.Valid(run,origin with{RunId=run.Id+1},origin.Tick,quoteRevision,start),"跨局拒绝");
                var savedClick=Arm();var newerClick=Arm();Shot("voucher-edit",950,580);
                PressEdit(savedClick);Lv(lunchQuote==start,"撤销旧预览");
                PressEdit(newerClick);Lv(lunchQuote==item!.After,"只补明确确认的新姓名和等级");
                PressEdit(newerClick);Lv(lunchQuote==item.After,"同控件不能重复");
                Lv(VoucherDraft.Prepare(origin,lunchQuote,"",400)==null,"重复帧不再追加");
                lunchQuote=start;LunchRefresh(false);var editClick=Arm();
                lunchQuote="芬=0";lunchQuote=start;PressEdit(editClick);
                Lv(lunchQuote==start,"编辑改回原值，旧预览仍失效");
                var invalidPage=Arm();LunchRefresh(false);PressEdit(invalidPage);
                Lv(lunchQuote==start,"同页切出重进，旧控件失效");
                var wrongMode=Arm();lunchKind=Meal.Voucher.Retrieved;PressEdit(wrongMode);
                Lv(lunchQuote==start,"切至取回券后拒绝");
                lunchKind=Meal.Voucher.Normal;LunchRefresh(false);
                var wrongPhoto=Arm();lunchIntake=null;RememberLunch(Cases());PressEdit(wrongPhoto);
                Lv(lunchQuote==start,"内容相同但照片重建，旧确认失效");
                LunchRefresh(false);var different=Arm();RememberLunch(Cases("慕斯",60));PressEdit(different);
                Lv(lunchQuote==start,"换页拒绝");
                LunchRefresh(false);var cancelEdit=Arm();PressEdit(Edit("取消补人"));PressEdit(cancelEdit);
                Lv(lunchQuote==start,"用户取消后旧确认不可回放");
                PressEdit(Arm());Lv(lunchQuote==start+" 骋风@60 慕斯@60"&&!lunchQuote.Contains("宴"),"只补到当前已确认页");
                run.CoachTicket=oldJob;
                Lv(JsonSerializer.Serialize(run)==prevRoster,"翻页核对无本局写回");
            }
            lunchKind=priorKindLv;lunchQuote=old;lunchIntake=null;
        }
        string fresh=BG.Actors.Keys.First(n=>!BG.Members(run).Select(BG.Identity).Contains(BG.Identity(n)));
        RememberLunch(new("编队",new[]{fresh,BG.Members(run).First()},true));
        tap("参谋 · 本局设置");Shot("intake");
        check(JsonSerializer.Serialize(run)==prevRoster,"名单候选不加人");
        tap("参谋 · 核对姓名 "+fresh);
        check(BG.Members(run).Contains(fresh)&&BG.Rank(run,fresh)==-1,"只加入已确认的本局干员且练度待核");
        lunchIntake=null;
        tap("参谋 · 返回地图");check(currentPage==0,"回桌面地图");
        Demo();Shot("dock");tap("本局参谋");check(mode=="参谋","从浮栏打开");
        tap("参谋 · 路线");Shot("hud");
        tap("参谋 · 招募");Shot("hud-draft");
        if(Meal.Black){
            var oldJob=run.CoachTicket;var oldKind=lunchKind;var oldDraft=lunchQuote;
            var saveLive=JsonSerializer.Serialize(run);
            run.CoachTicket="";lunchQuote="刻刀@30=2";lunchKind=Meal.Voucher.Normal;
            var copy=new RosterReader.Result("招募列表",new[]{"刻刀","缠丸"},false){
                Training=new Dictionary<string,int>{{"刻刀",1}},
                ReviewCards=new VoucherLevels.Seen[]{
                    new("刻刀",1,false,false),new("骋风",60,true,false),new("缠丸",null,false,false),new("砾",60,true,true)},
                UnnamedFree=1,SupplementaryHints=new[]{"骋风 Lv.60"}};
            RememberLunch(copy);LunchRefresh(true);
            void Puzzle(bool good,string item)=>check(good,"LV132_浮栏翻页"+item);
            void Proof(string uid){
                var root=(UIElement)Content;
                root.Measure(new Size(1366,768));root.Arrange(new Rect(0,0,1366,768));root.UpdateLayout();
                Button? Lookup(DependencyObject e){
                    if(e is Button b&&AutomationProperties.GetName(b)=="参谋 · "+uid)return b;
                    for(int i=0;i<VisualTreeHelper.GetChildrenCount(e);i++)
                        if(Lookup(VisualTreeHelper.GetChild(e,i)) is Button found)return found;
                    return null;
                }
                var button=Lookup(root)??throw new InvalidOperationException(uid);
                Puzzle(button.IsEnabled&&button.ActualWidth>0&&button.ActualHeight>0,uid+"入口");
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            Puzzle(mode=="参谋"&&lunchTab==1,"可见");
            Proof("核对补人");Shot("hud-candidates");
            Puzzle(lunchQuote=="刻刀@30=2","无自动合并");
            Proof("取消补人");Puzzle(lunchQuote=="刻刀@30=2","可取消");
            Proof("核对补人");Proof("确认同券补入");
            Puzzle(lunchQuote=="刻刀@30=2 骋风@60 缠丸","不覆盖实价等级，不带入临招");
            Shot("hud-after");
            lunchIntake=null;lunchKind=oldKind;lunchQuote=oldDraft;run.CoachTicket=oldJob;
            Puzzle(JsonSerializer.Serialize(run)==saveLive,"补人无档案修改");
        }
        tap("参谋 · 本局设置");Shot("hud-setup");
        tap("参谋 · 返回地图");check(mode=="地图","返回浮栏地图");
        OpenHome();
    }
}
