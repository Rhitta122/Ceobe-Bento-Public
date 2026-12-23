using static Tide.V2;
using SC=Tide.StoryCoach;
namespace Tide;

public sealed partial class Shell
{
    // Phase triggers from the four ISW-DF variants. A clear and a confused
    // entry have different final adds; count alone never distinguishes them.
    internal static string RoyalWave(Stage stage,string state){
        bool soul=stage.name=="魂灵朝谒";
        var firm=soul?"24 个魂灵涡流，另有残迹、法骸和圣杯":"4 个枯朽吸纳者";
        var mixed=(soul?"11":"7")+" 名裹骸死士";
        string last=state switch{
            "清晰"=>"清晰时出现"+firm,
            "混乱"=>"混乱时改为"+mixed,
            _=>"清晰时出现"+firm+"，混乱时改为"+mixed
        };
        string shake=soul?"震荡时有涡流、棱镜残迹和两名王庭精锐":"震荡时有两名吞噬者和两名吸纳者";
        if(stage.kind=="莲座")shake+="，另加一座托生莲座";
        return shake+"。尊主退场时，"+last+"。";
    }
    internal static string RoyalPlan(SC.Plan plan,int? life){
        var used=new HashSet<string>();
        string Person(string role,string empty,Func<SC.Play,bool>? prefer=null){
            var member=plan.Picks.Where(v=>!used.Contains(v.Person.name)&&v.Roles.Contains(role))
                .OrderByDescending(v=>prefer?.Invoke(v)??false)
                .ThenBy(v=>v.Uncertain).ThenBy(v=>v.Slot==0).ThenBy(v=>v.Roles.Length).FirstOrDefault();
            if(member==null)return empty;
            used.Add(member.Person.name);
            return member.Person.name+(member.Slot>0?" "+member.Short:"")+(member.Uncertain?"（练度待核）":"");
        }
        string line=Person("清线","缺清线位",v=>!v.Roles.Contains("爆发")&&!SC.AirLead(v));
        string air=plan.Target.kind=="莲座"?"，对空看 "+Person("对空","核实能否打空中目标",SC.AirLead):"";
        string hold=Person("补位","另留低费手牌",v=>v.Person.branch=="executor");
        var risk=life.HasValue?$"登记耐久 {life}。":"先核对生命和护盾。";
        return risk+"守门清杂看 "+line+air+"。应急补位看 "+hold+"。"+
            (life is <=2?"已无余量，优先稳住出口。":"留一次清群处理退场后的敌人。");
    }
    internal static string AfterCounter(Stage stage,string status,int? hp){
        if(stage.id!="ro4_b_5")return "";
        if(status=="清晰")return "清晰也要守左门。小唯这局 67/67 后上沿仍有成排敌人，留人到收尾，耐久一直是 15。计满后别急着撤。";
        string when=status=="混乱"?"混乱入场":"两种状态都别早撤。混乱时";
        var danger=hp is <=6?"本局耐久不足以承受同样的损失，先留群攻守左门。":"保留守左门的干员，看到任务完成再撤。";
        return when+"，计满还要看上沿。维云斯这局到 65/65 时耐久 12，上方仍来了一列敌人，结算剩 6。"+danger;
    }
    UIElement StoryRoyal(bool game,SC.Plan plan){
        var st=plan.Target;
        string status=storyStatus switch{1=>"清晰",2=>"混乱",_=>run.Map?.MindMap?.Meter.Status??""};
        var hint=RoyalWave(st,status);
        string title=storyStatus!=0?"按试算入场看增援":status is "清晰" or "混乱"?"按当前读数看增援":"入场状态待核";
        var panel=V(StoryStrip("分开留人",RoyalPlan(plan,Story.Durability(Story.Life)),Amber),
            WrapText("一阶段　圣贤无敌且无法阻挡。萨卡兹退场会给她回技力。优先守住门前，提前安排能覆盖圣贤右侧一格的输出。",12,Ink,M(0,5)),
            WrapText("转阶段　尊主首次倒下后约 4 秒重生，闪现到该格，随后无敌 7 秒。保留第二轮爆发。",12,Ink,M(0,4)),
            WrapText("二阶段　相距不超过 1 格时尊主减免 90% 物法伤害，超过 3.5 格时减免 35%。越近圣贤回技越快，震荡伤害逐轮增加。",12,Ink,M(0,4)),
            WrapText("收尾　尊主二次倒下，圣贤会打全场法伤。先检查血线与治疗，再处理新一波。",12,Ink,M(0,4,0,7)),
            StoryStrip(title,hint));
        var tail=AfterCounter(st,status,Story.Durability(Story.Life));
        if(tail.Length>0){
            panel.Children.Add(StoryStrip("计数满了，再看左门",tail,Amber));
            panel.Children.Add(Choices(StoryStamp("小唯 · 清晰守住","https://www.bilibili.com/video/BV18cKsznEWj/?p=1",10682,"67/67 上沿来敌，10771 秒后任务完成，耐久 15"),
                StoryStamp("维云斯 · 混乱掉 6","https://www.bilibili.com/video/BV1WpNpzeEc7/?p=2",9778,"朝谒，混乱，无莲座。9824 秒开始掉耐久，9831 秒后才结束。")));
        }
        panel.Children.Add(Choices(Pill("核对耐久",()=>StoryGo(game,1),false,true,27,6),
            StoryStamp("朝谒 · 满 67","https://www.bilibili.com/video/BV1FQjtzgE88/?p=3",6582,"莲座，剩余耐久 21"),
            StoryStamp("朝谒 · 计数停在 66","https://www.bilibili.com/video/BV1FQjtzgE88/?p=4",5432,"莲座，耐久从 11 到 2，左路持续有敌人")));
        if(st.kind!="莲座"||st.name!="朝谒")panel.Children.Add(WrapText("上面两段朝谒均为莲座版，只用来对照守门与技能周转。",12,Sub));
        return panel;
    }
    internal static string GatePair(SC.Plan plan){
        if(plan.Target.name!="善恶同道"||plan.Picks.Length!=2||
           !plan.Picks.Any(p=>p.Person.name=="艾拉"&&p.Slot==3&&!p.Uncertain)||
           !plan.Picks.Any(p=>p.Person.name=="麒麟R夜刀"&&p.Slot==2&&!p.Uncertain))return "";
        return "艾拉先守左口朝右，麒麟R夜刀二技能先切右上。第一次撤下后，留再部署费用回补左侧。录像开场 30 费，两人分别要 14 和 12 费，按本局手牌重算。";
    }
    UIElement StoryGate(SC.Plan plan){
        var example=GatePair(plan);
        return V(StoryStrip("宣告与落地",example!=""?example:
            "先核对两名宣告干员。遇到无法阻挡的敌人，留控场技能守出口。短时爆发先处理远端，确认冷却赶得上再安排第二次落地。"),
            Choices(StoryStamp("维云斯 · 七人里选两位","https://www.bilibili.com/video/BV1WpNpzeEc7/?p=2",3397,"艾拉三技能与麒麟R夜刀二技能，宣告后核对手牌和费用"),
                StoryStamp("夜刀 · 从右上回左门","https://www.bilibili.com/video/BV1WpNpzeEc7/?p=2",3430,"先看夜刀第一次落点，3456 秒再看左门。")));
    }
    static string BoatPlan(SC.Plan plan){
        var all=plan.Picks;
        bool Has(string s,int slot)=>all.Any(p=>p.Person.name==s&&p.Slot==slot);
        if(Has("逻各斯",3)&&Has("妮芙",2))
            return "逻各斯三技能先下蓄力，妮芙二技能补下路。看两边飞行路线和落地费。逻各斯能否先叠凋亡要核对模组，别把恐惧当成稳定拦停。";
        if(Has("逻各斯",3)&&Has("缄默德克萨斯",3))
            return "逻各斯先站右侧高台朝左，等两座靠到中间再下缄默德克萨斯补控制与对空。录像手牌 21 费和 10 费，先看本局能否及时部署。";
        if(Has("银灰",3)&&all.Any(p=>p.Person.name=="医疗阿米娅"))
            return "银灰先站左上蓄力。医疗阿米娅够费后放中台，对空补伤害。两座靠近，再开真银斩。录像起手 30 费，两人要 21 和 18 费，按本局手牌重算。";
        if(Has("玛恩纳",3)&&Has("仇白",1))
            return "玛恩纳上方先落地，仇白在同列下方补常态对空。看两条航线是否靠近，再开三技能。留羽精一可用，两人费用按本局复核。";
        if(all.Any(p=>p.Person.name=="逻各斯"&&SC.AirLead(p)))
            return "逻各斯可先放右侧高台朝左。下路目标仍在走时再决定是否补第二人。录像有 50 起始费，不能预设这局相同。";
        var guard=all.FirstOrDefault(SC.AirLead);
        return guard==null?"目前缺常态对空，先补人或确认技能能赶上两座。":
            "先用 "+guard.Person.name+" 覆盖航线，另一人等目标交会时补输出。宣告后核对冷却和落地费。";
    }
    UIElement StoryBoat(SC.Plan plan){
        var body=V(StoryStrip("两席怎么排",BoatPlan(plan)));
        body.Children.Add(Choices(
            StoryStamp("小唯 · 船靠近再落地","https://www.bilibili.com/video/BV18cKsznEWj/?p=1",8737,"八人预选，只有逻各斯与缄默德克萨斯上场"),
            StoryStamp("银灰与医米","https://www.bilibili.com/video/BV1mEMez2Eyd/?p=2",4623,"起手30费，先下21费银灰，18费再下医疗阿米娅"),
            StoryStamp("真银斩时点","https://www.bilibili.com/video/BV1mEMez2Eyd/?p=2",4654,"两座靠近，真银斩覆盖中路"),
            StoryStamp("比赛 · 两人接力","https://www.bilibili.com/video/BV1kf3AzfEfg/?p=3",8520,"三人预选，玛恩纳和仇白实际出战"),
            StoryStamp("年度 · 等技力","https://www.bilibili.com/video/BV165vSBfEyW/?p=1",4114,"先上玛恩纳，后补仇白，技力进度 41/42"),
            StoryStamp("凉笙づ · 只下一人","https://www.bilibili.com/video/BV1FQjtzgE88/?p=4",4912,"上阵两人，医疗阿米娅留在手里"),
            StoryStamp("凉笙づ · 下路补梅","https://www.bilibili.com/video/BV1FQjtzgE88/?p=3",2959,"逻各斯先上，梅后落地")));
        return body;
    }
}
