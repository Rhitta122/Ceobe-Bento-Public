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
        tap("参谋 · 本局设置");Shot("hud-setup");
        tap("参谋 · 返回地图");check(mode=="地图","返回浮栏地图");
        OpenHome();
    }
}
