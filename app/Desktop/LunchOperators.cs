using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    internal record Power(int init,int total,string type,double seconds);
    internal record MoveInfo(string name,int phase,string key,Power? l7,Power? m3,string[] flags);
    internal record Person(string name,string key,string branch,bool ground,int[] block,int[] cost,string[] tags,MoveInfo[] skills);
    internal record Foe(string id,string name,int min,int max,string[] marks);
    internal record Intel(string id,Foe[] enemies);
    internal record ExampleActor(string name,int skill,int phase,string ability,string? module);
    internal record Guide(string stage,string bv,string author,ExampleActor[] crew,string condition,int difficulty,bool fit);
    internal record Group(int topic,string stage,string[] crew);
    internal static readonly Lazy<Dictionary<string,Person>> People=new(()=>Catalog.Read<Person[]>("data/advisor/actors.json").ToDictionary(p=>p.name));
    internal static readonly Lazy<Dictionary<string,Intel>> Dangers=new(()=>Catalog.Read<Intel[]>("data/advisor/threats.json").ToDictionary(p=>p.id));
    internal static readonly Lazy<Guide[]> Examples=new(()=>Catalog.Read<Guide[]>("data/advisor/references.json"));
    static readonly Lazy<Group[]> Support=new(()=>Catalog.Read<Group[]>("data/advisor/support.json"));

    internal static Member Member(string name,int level)
    {
        var meta=People.Value[name];var a=BG.Actors[name];
        int rank=Math.Clamp(level,0,Math.Min(meta.block.Length-1,BG.Top(a)));
        var options=new List<Ability>();
        if(level>=0)
            for(int i=0;i<meta.skills.Length;i++)
                if(meta.skills[i].phase<=rank)options.Add(Assess(a,meta,rank,i+1));
        if(options.Count==0)options.Add(Assess(a,meta,rank,0));
        return new(BG.Identity(name),options.ToArray());
    }

    static Ability Assess(BG.Actor a,Person p,int rank,int slot)
    {
        string b=p.branch;
        var skill=slot==0?null:p.skills[slot-1];
        bool Mark(string v)=>skill?.flags.Contains(v)==true;
        Role main=Role.None,optional=Role.None;
        // A conditional role helps a rotation, not a permanent answer.
        if(p.ground&&p.block[rank]>=2&&b is not ("librator" or "skywalker")&&!Mark("CannotBlock"))
            main|=Role.Block;
        else if(p.ground&&p.block[rank]>0&&b is not ("librator" or "skywalker" or "bearer")&&!Mark("CannotBlock"))
            optional|=Role.Block;
        if(a.job=="重装"&&p.block[rank]>=2&&!Mark("CannotBlock"))
        {
            if(b is "protector" or "guardian" or "artsprotector" or "primprotector" or "shotprotector")main|=Role.Guard;
            else optional|=Role.Guard;
        }
        if(b is "tactician" or "summoner" or "librator" && slot>0)optional|=Role.Block;
        if(b is "physician" or "healer" or "ringhealer" or "chainhealer" or "wandermedic" or "watchman")main|=Role.Heal;
        if(b=="wandermedic")main|=Role.Element;
        if(b is "incantationmedic" or "bard" or "guardian" or "blessing" || Mark("Aid"))
            optional|=Role.Heal;
        if(Mark("Haste"))main|=Role.Income;
        else if(a.job=="先锋"&&p.tags.Contains("费用回复")&&b!="counsellor")optional|=Role.Income;
        if(b is "corecaster" or "funnel" or "chain" or "blastcaster" or "mystic" or "splashcaster" or
            "soulcaster" or "primcaster" or "artsfghter" or "incantationmedic" or "slower" or "underminer" or "summoner" or "ritualist")
            main|=Role.Arts;
        if(Mark("Arts")||b=="artsprotector"&&slot>0)optional|=Role.Arts;
        if(b=="phalanx"&&slot>0)optional|=Role.Arts|Role.Area;
        if(b is "fastshot" or "longrange" or "lord" or "tactician" or "corecaster" or "chain" or
           "funnel" or "primcaster" or "splashcaster" or "blastcaster" or "soulcaster" or "slower" or "mystic" or
           "underminer" or "aoesniper" or "closerange" or "reaperrange" or "siegesniper" or "traper")main|=Role.Air;
        if(b is "agent" or "ritualist" or "geek" or "hunter" or "skywalker" or "skybreaker" or "shotprotector" or
            "incantationmedic" or "mechanizedrifleman" or "loopshooter" or "phalanx" or "alchemist")optional|=Role.Air;
        if(b is "longrange" or "siegesniper" or "aoesniper" or "fortress" or "blastcaster" or "bombarder")main|=Role.Reach;
        if(b is "fastshot" or "lord" or "mystic" or "corecaster" or "traper" or "hunter" or "funnel" or "tactician")optional|=Role.Reach;
        if(b is "reaper" or "stalker" or "hammer" or "centurion" or "aoesniper" or "splashcaster" or
            "reaperrange" or "bombarder" or "blastcaster" or "chain")main|=Role.Area;
        if(Mark("Area")||b is "fortress" or "pusher" or "skybreaker")optional|=Role.Area;
        if(Mobile(p))main|=Role.Relief;
        else if(b is "summoner" or "traper")optional|=Role.Relief;
        if(b is "slower" or "chain")main|=Role.Control;
        if(Mark("Control"))optional|=Role.Control;
        if(Mark("Reveal"))optional|=Role.Reveal;
        if((p.tags.Contains("爆发")||slot>=2 && p.tags.Contains("输出"))&&slot>0)optional|=Role.Burst;
        // Specific mode changes supersede branch metadata. Never pool two skills on one unit.
        switch(a.name)
        {
            case "波登可":case "铃兰":
                if(a.name=="波登可"&&slot==1||a.name=="铃兰"&&slot==3){
                    main&=~(Role.Air|Role.Arts);optional|=Role.Air|Role.Arts;
                    if(a.name=="波登可"){main&=~Role.Control;optional|=Role.Control;}
                }
                break;
            case "伊内丝":
                if(rank>=2)main|=Role.Reveal;
                if(rank>=1)optional|=Role.Control;
                break;
            case "银灰":
                if(rank>=2)main|=Role.Reveal;
                if(slot==3){main|=Role.Area|Role.Burst;optional|=Role.Reach;}
                if(slot==2){optional|=Role.Guard;main&=~Role.Air;}
                break;
            case "维什戴尔":
                if(slot==3){main|=Role.Burst;optional|=Role.Air;}
                break;
            case "玛恩纳":if(slot==3){main|=Role.Burst|Role.Area;optional|=Role.Air;}break;
            case "圣聆初雪":
                if(slot==3){main|=Role.Area|Role.Burst;optional|=Role.Control|Role.Reach;}
                break;
            case "莫菲丝":if(slot==3){main|=Role.Area;optional|=Role.Reach|Role.Block;}break;
            case "斩业星熊":if(slot==2)optional|=Role.Control|Role.Area;else if(slot==3)optional|=Role.Area;break;
            case "新约能天使":if(slot>=2)main|=Role.Burst;break;
            case "Mon3tr":if(slot==3){main&=~Role.Heal;main|=Role.Burst;optional|=Role.Heal|Role.Block|Role.Arts;}break;
            case "凯尔希":if(slot>=1){optional|=Role.Block|Role.Guard;main&=~Role.Heal;optional|=Role.Heal;}break;
            case "逻各斯":if(slot==3){main|=Role.Burst|Role.Area;optional|=Role.Reach;}break;
            case "艾雅法拉":if(slot==3){main|=Role.Burst|Role.Area;optional|=Role.Reach;}else if(slot==2)optional|=Role.Area;break;
            case "刻俄柏":if(slot==3)main&=~Role.Arts;break;
            case "史尔特尔":if(slot==3){main|=Role.Burst;optional|=Role.Area|Role.Relief;}break;
            case "缄默德克萨斯":if(slot==3){optional|=Role.Area|Role.Air|Role.Control;}break;
            case "望":if(slot==3){optional|=Role.Area|Role.Reach;main&=~Role.Air;optional|=Role.Air;}break;
            case "安洁莉娜":if(slot>=2){main&=~(Role.Air|Role.Arts|Role.Control);optional|=Role.Air|Role.Arts|Role.Control;}break;
            case "特米米":if(slot>0){main&=~(Role.Air|Role.Arts);optional|=Role.Air|Role.Arts;}break;
            case "阿米娅":if(slot==3)optional|=Role.Burst;break;
        }
        // The generic 输出 tag is not evidence for a timed damage window.
        // 儿时的舞乐 is a permanent multi-target mode after a long charge.
        // 雪境生存法则 toggles defense and regeneration. Do not borrow
        // the third skill's burst before the elite upgrade.
        if(skill?.key is "skchr_lisa_2" or "skchr_svrash_2")optional&=~Role.Burst;
        ApplyCondition(skill,ref main,ref optional);
        FrontLine(p,rank,skill,ref main,ref optional);
        if(a.stars==1){optional|=main;main=Role.None;}
        return new(slot,main,optional&~main);
    }
    // Shared by the loaded condition, the planning page and the offer preview.
    const string SummonEnd="诱导要有可达路径。首个目标先到或时间到都会收猫，离场后才有范围停顿，另核再部署。";
    internal static string Recovery(string name,int slot)
    {
        if(slot<1 || !People.Value.TryGetValue(name,out var p)||slot>p.skills.Length)return "";
        var s=p.skills[slot-1];
        if(Conditions.Value.TryGetValue(s.key,out var rule))return rule.note;
        if(s.flags.Contains("Lock"))return "收招后有自身晕眩空窗，预留替补。";
        if(s.flags.Contains("SelfRisk"))return "注意己方单位的晕眩风险。";
        return (name,slot) switch{
            ("阿米娅",3)=>"收招后强制退场，提前补位。",
            ("洛洛",2)=>"过载后会晕眩，留意过载时长。",
            ("塞雷娅",3)=>"先开增伤再接法系输出，不单算一名法伤手。",
            ("波登可",1)=>"开技转治疗，预留另一路减速和输出。",
            ("夜莺",2)=>"护盾用于承接法伤，核对覆盖目标。",
            ("凯尔希",3)=>"技能绑定 Mon3tr，未击杀敌人有失血风险。",
            _=>""
        };
    }
    internal static string Skill(string name,int? slot)
    {
        if(slot is not >0 || !People.Value.TryGetValue(name,out var p) || slot>p.skills.Length)return "按分支核对";
        var sk=p.skills[slot.Value-1];
        return slot+"技 "+sk.name;
    }

    internal static string ClockText(string name,int? slot)
    {
        if(slot is not >0 || !People.Value.TryGetValue(name,out var p) || slot>p.skills.Length)return "";
        var info=p.skills[slot.Value-1];
        if(info.l7 is not Power pow)return "";
        string Show(Power v)=>Math.Max(0,v.total-v.init).ToString();
        if(pow.total<=0||pow.type=="8")return "";
        string rule=pow.type switch{"INCREASE_WITH_TIME"=>"自然回复","INCREASE_WHEN_ATTACK"=>"攻击回复","INCREASE_WHEN_TAKEN_DAMAGE"=>"受击回复",_=>"核对回复条件"};
        return $"{rule} · 7 级差 {Show(pow)} 技力"+(info.m3 is {} top && top.total>0?"，专三差 "+Show(top):"")+
            (pow.seconds>0?" · 7 级持续 "+pow.seconds.ToString("0.#")+" 秒":"");
    }
}
