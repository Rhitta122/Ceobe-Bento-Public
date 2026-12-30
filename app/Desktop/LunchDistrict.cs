using Bento.Strategy;
using Meal=Tide.LunchCoach;
namespace Tide;

internal static partial class LunchCoach
{
    internal static readonly string[] Ideas={"理念待核","黑流地脉","倾斜沙丘","去温栏","微型胶囊","储藏室","易碎同盟","停止点","希望的沃土","弥散虚雾","美丽新大地"};
    internal static readonly string[] Policies={"方针待核","无方针","改良 · 锭 −2","修正 · 盾 −1","激进 · 生命 −1","增益 · 估价 +2"};
    internal static string BandHelp(LunchSettings s)=>s.Squad switch{
        "文明开化"=>"清除理想源后行动力 +2。只有点亮方针免疫后才选「文明开化·强化」。",
        "文明开化·强化"=>"清源后行动力 +2，免疫方针。理念仍生效，收藏品按实际获得登记。",
        "团结阵线"=>"应急助力刷新免费。雇员按标价付锭，打完一战后离队。",_=>""
    };

    // Reuse only marks from this floor and the same board. Never infer this floor's
    // current conditions from previously obtained items or a stage name.
    internal static bool LocalMap(Run r,Board b)=>Black&&!r.Done&&!r.PoolHold&&b.Valid()&&!b.rewrite&&b.Garden==null&&b.MindMap==null&&
        b.template is not ("sami" or "sarkaz" or "sui")&&b.source!="构型预览"&&r.Floor==b.floor&&
        b.nodes.Count(x=>x.current)==1&&r.Map is {} now&&now.source!="构型预览"&&!now.rewrite&&Current(b)==Current(now);
    internal static void ClearDistrict(LunchSettings s)
    {
        s.Affected.Clear();s.Occupied.Clear();s.Visited.Clear();s.DeclinedTrail=null;s.Source=s.Crossing=s.Stamp="";
        s.AffectedBattle="";s.DistrictCleared=false;s.Idea=0;s.Policy=-1;
    }
    internal static void Stamp(LunchSettings s,Board b)
    {
        if(Same(s,b))return;
        ClearDistrict(s);s.Stamp=Shape(b);
    }
    internal static bool Gone(LunchSettings s)=>s.DistrictCleared || s.Source!=""&&s.Visited.Contains(s.Source)&&!s.Occupied.Contains(s.Source);
    internal static int Idea(LunchSettings s,Board b)=>Same(s,b)&&s.Idea is >=1 and <=10?s.Idea:0;
    internal static int Policy(LunchSettings s,Board b)=>Same(s,b)&&s.Policy is >=0 and <=4?s.Policy:-1;
    internal static int Period(int d)=>d switch{>=12 and <=16=>3,>=6 and <=11=>2,>=2 and <=5=>1,_=>0};
    internal static string Season(int d)=>Period(d) switch{1=>"早期",2=>"中期",3=>"晚期",_=>"阶段待核"};
    internal static string DomainHint(int idea,int d)
    {
        int phase=Period(d);
        if(idea<1||idea>=Ideas.Length)return "按本层实托邦面板选择理念。仅在地图上标出的格子计入路线。";
        if(phase==0)return Ideas[idea]+" · 先核对保密等级，再判断影响。";
        int Val(int a,int b,int c)=>phase==1?a:phase==2?b:c;
        string line=idea switch{
            1=>$"敌方攻击和生命 +{Val(10,20,30)}%，注意额外猎犬。流窜居民战不追加猎犬。",
            2=>$"方向不合时攻击 −{Val(20,35,50)}%，敌方移速 −15%。看沙向再落主力，必要时用前排挡风。",
            3=>$"落地冻结 {Val(5,10,15)} 秒，每 {Val(60,45,30)} 秒全场寒冷 15 秒。提前放人，别等贴脸才补位。",
            4=>$"受到的物理伤害 +{Val(25,40,70)}%。物理重击前给前排留减伤和治疗。",
            5=>$"零件售价 −{Val(10,30,50)}%，诡意、秘境行商各少 {phase} 栏。先看库存，别预支卖价。",
            6=>$"落地损失 {Val(30,50,70)}% 生命，退场前一次。先铺治疗，再让主力接敌。",
            7=>$"自然回费 −{Val(20,25,40)}%。先放低费先锋，算清第二人的部署费。",
            8=>$"我方攻击 +{Val(10,15,20)}%、生命 +{Val(10,20,30)}%。胜利给随机零件，留容量，别预设落点。",
            9=>"连通的节点也可能看不清。按已知线走，未揭示处保留未知。",
            10=>"看不到己方形象。记住部署格、朝向和撤退次序，再看头像与技能状态。",
            _=>""
        };
        return Ideas[idea]+" · "+Season(d)+"　"+line;
    }
    static string BattleStamp(Run r,Board b,Stage target)=>Hash(Current(b)+"|"+target.id+"|"+r.StageId+"|"+r.Difficulty+"|"+Read(r).Idea);
    internal static bool CanLink(Run r,Board b,Stage? target)
    {
        var s=Read(r);
        return target!=null && LocalMap(r,b) && !s.Stale && !Gone(s) && Period(r.Difficulty)>0 &&
            Idea(s,b) is 1 or 2 or 3 or 4 or 6 or 7 or 8 or 10 &&
            target.id==Target(r)?.id && target.floors.Contains(b.floor);
    }
    internal static bool Linked(Run r,Board b,Stage? target)=>CanLink(r,b,target)&&Read(r).AffectedBattle==BattleStamp(r,b,target!);
    internal static bool SetDistrict(Run r,Board b,int? idea=null,int? toll=null,bool? cleared=null)
    {
        if(!LocalMap(r,b)||idea is <0 or >10||toll is <-1 or >4)return false;
        var s=Edit(r);Stamp(s,b);
        if(idea.HasValue){s.Idea=idea.Value;s.AffectedBattle="";}
        if(toll.HasValue)s.Policy=toll.Value;
        if(cleared.HasValue){s.DistrictCleared=cleared.Value;s.AffectedBattle="";}
        return true;
    }
    internal static bool ToggleBattle(Run r,Board b,Stage? stage)
    {
        if(!CanLink(r,b,stage))return false;
        Edit(r).AffectedBattle=Linked(r,b,stage)?"":BattleStamp(r,b,stage!);
        return true;
    }
    static void DistrictPlan(Run r,Stage? target,List<Need> needs,List<string> cues)
    {
        if(r.Map is not {} b || !Linked(r,b,target))return;
        int idea=Idea(Read(r),b),grade=Period(r.Difficulty);
        cues.Insert(0,"已确认本关受影响　"+DomainHint(idea,r.Difficulty));
        void Ask(Role job,int weight)=>needs.Add(new(job,weight));
        switch(idea){
            case 1:
                Ask(Role.Control,29+3*grade);Ask(Role.Relief,22);Ask(Role.Area,23+3*grade);
                if(r.Difficulty>=14)cues.Insert(1,"猎犬漏进目标点还扣行动力。主力身前留副手接附着，漏怪后重读路线。");
                break;
            case 3: Ask(Role.Control,20+4*grade);Ask(Role.Block,28+3*grade);break;
            case 4: Ask(Role.Guard,25+5*grade);Ask(Role.Heal,27+4*grade);break;
            case 6: Ask(Role.Heal,33+6*grade);break;
            case 7: Ask(Role.Income,28+6*grade);break;
        }
    }
    static void DistrictCrew(Run r,Stage? target,Plan plan,string[] people,List<string> cues)
    {
        if(!Black || r.Map is not {} b || !Linked(r,b,target))return;
        var (role,job,action)=Idea(Read(r),b) switch {
            1=>(Role.Control,"控场","把控制留给猎犬贴上主力之前。"),
            3=>(Role.Block,"接线","算上落地冻结，提前把接线位放好。"),
            4=>(Role.Guard,"承伤","先核对技能能否覆盖物理重击。"),
            6=>(Role.Heal,"治疗","先核治疗范围，再让主力落地。"),
            7=>(Role.Income,"回费","比对首轮回费和第二人的部署费用。"),
            _=>(Role.None,"","")
        };
        if(role==Role.None)return;
        var options=people.Where(name=>BossGuide.Rank(r,name)>=0&&
            plan.Skills.TryGetValue(BossGuide.Identity(name),out var skill)&&skill.Coverage(role)==2)
            .Select(name=>{
                int slot=plan.Skills[BossGuide.Identity(name)].Slot;
                return slot>0?name+" "+slot+"技":name;
            }).Take(2).ToArray();
        string line=options.Length>0?"本局"+job+"可用"+string.Join("、",options)+"。"+action:
            "当前方案里没有确认可用的稳定"+job+"。先核对精英阶段与技能，再看可负担的"+job+"人选。";
        cues.Insert(1,line);
    }
}

public sealed partial class Shell
{
    void DistrictControls(StackPanel left,bool game,Board map,bool editable,Stage? target)
    {
        var s=Meal.Read(run);
        int idea=Meal.Idea(s,map),rule=Meal.Policy(s,map);
        bool cleared=Meal.Same(s,map)&&Meal.Gone(s);
        bool allowPolicy=run.Difficulty<0||run.Difficulty>=6;
        var bar=new WrapPanel();
        Button Selector(string[] options,int chosen,double w,Action<int> select,string key){
            var button=Pick(options[chosen],options,select,w);
            button.IsEnabled=editable;button.Margin=M(0,0,6,6);
            return Named(button,"实托邦 · "+key);
        }
        left.Children.Add(Rule());
        left.Children.Add(Pair(T("本层实托邦",15,Skin.Light,true,M(0,0,0,8)),
            T(cleared?"已清除":Meal.Season(run.Difficulty),13,cleared?Skin.Dim:Skin.Accent,true)));
        string stamp=Meal.Current(map);var owner=run;
        void Set(Action<Run> act)=>LunchSave(game,r=>{if(owner==r&&Meal.Current(map)==stamp&&Meal.LocalMap(r,map))act(r);else Say("地图已变化，请重新核对。");});
        if(!cleared){
            bar.Children.Add(Selector(Meal.Ideas,idea,145,i=>Set(r=>Meal.SetDistrict(r,map,idea:i)),"理念"));
            if(allowPolicy)bar.Children.Add(Selector(Meal.Policies,rule+1,156,i=>Set(r=>Meal.SetDistrict(r,map,toll:i-1)),"方针"));
        }
        if(cleared&&!s.DistrictCleared)
            bar.Children.Add(LunchButton("查看理想源",()=>LunchTurn(game,0)));
        else {
            var toggle=LunchButton(cleared?"撤回清除":"理想源已清除",()=>Set(r=>Meal.SetDistrict(r,map,cleared:!cleared)),cleared,"实托邦 · 清除");
            toggle.IsEnabled=editable;bar.Children.Add(toggle);
        }
        left.Children.Add(bar);
        if(cleared){
            left.Children.Add(WrapText("不再扣方针费用。当前行动力按实填，不重复加清源奖励。"+
                (s.DistrictCleared?"":"撤回时请在地图取消理想源的已完成标记。"),13,Skin.Dim));
            return;
        }
        left.Children.Add(WrapText(Meal.DomainHint(idea,run.Difficulty),13,idea>0?Skin.Second:Skin.Dim));
        if(Meal.CanLink(run,map,target)){
            bool on=Meal.Linked(run,map,target);
            var key=LunchButton(on?"取消本关影响":"确认本关受影响",()=>Set(r=>Meal.ToggleBattle(r,map,target)),on,"实托邦 · 应用到目标");
            key.IsEnabled=editable;bar.Children.Add(key);
            left.Children.Add(WrapText(target!.Label+" · "+(on?"已计入抓位与备战":"仅确认后计入备战"),12,Skin.Light,M(0,5)));
        }
        else if(idea>0 && idea is not (5 or 9) && Meal.Period(run.Difficulty)>0)
            left.Children.Add(WrapText("核对余额并选定本层目标关后，可单独确认战斗受影响。",12,Skin.Dim,M(0,4)));
        if(allowPolicy)left.Children.Add(WrapText("在路线图点选影响格。方针每次经过都算，源头按清除前结算。",12,Skin.Dim,M(0,4)));
    }
}
