using BG=Tide.BossGuide;
namespace Tide;

internal static class StoryCoach
{
    internal record Play(BG.Actor Person,int Slot,string[] Roles,string Tip,int Rank,bool Uncertain){
        public string Label=>Slot==0?"按分支预估":"S"+Slot+" "+Person.moves[Slot-1].name;
        public string Short=>Slot==0?"按分支":"S"+Slot;
    }
    internal record Need(string Role,int Weight);
    internal record Plan(Stage Target,Need[] Needs,Play[] Picks,string[] Missing,bool TeamOnly);
    internal record Quote(BG.Actor Actor,bool Promote,bool Direct,bool Temporary,int? Price,int? Left,
                           bool Actual,bool CheckRank,Play Skill,string[] Adds,string[] Loses,int Score,StoryLibrary.Frequency? Frequency){
        public string Pairing{get;init;}="";
        internal string? ConvertedJob{get;init;}
        public bool Enough=>Price==0||Price.HasValue&&Left>=Price;
        public bool Verify=>!Price.HasValue||Price>0&&Left==null;
        public string Verb=>Promote?"进阶":Temporary?"临招":Direct?"直升":"首招";
        public string Pay=>Price.HasValue?$"{Price} 希望"+(Actual?" · 券面":" · 估价")+
            (Left.HasValue?Enough?" · 余 "+(Left-Price):" · 缺 "+(Price-Left):Price>0?" · 余额待核":""):"请填券面价格";
    }
    internal static int? Cost(SarkazEffects e,BG.Actor a,bool advance){
        int star=a.stars;
        if(star is <1 or >6||advance&&star<=3)return null;
        if(star<=3)return 0;
        if(!advance&&star>4&&e.Difficulty is <0 or >18)return null;
        string band=SarkazData.Attributes.Value.GetValueOrDefault(e.Settings.BandId)?.desc??"";
        int cost=advance?(star==6?3:1):star switch{4=>0,5=>e.Difficulty>=13?3:2,_=>e.Difficulty>=15?7:6};
        if(advance&&band.Contains("进阶干员不消耗希望"))return 0;
        if(band.Contains("希望降低")&&band.Contains("【"+a.job+"】"))cost-=advance?1:2;
        if(band.Contains("招募和晋升所有干员的希望消耗-1"))cost--;
        if(star>=5&&e.Has("奎萨图什塔允诺"))cost++;
        if(!advance&&star==6&&e.Has("人事部密信"))cost-=2;
        if(!advance&&a.name=="锡人")cost-=2;
        // Special forms and targeted voucher prices require a visible quote.
        if(BG.Identity(a.name)=="阿米娅")return null;
        return Math.Max(0,cost);
    }
    internal static Stage Resolve(Run r,string choice){
        var e=new SarkazEffects(r,r.Map?.floor??r.Floor);
        var p=e.Settings;
        string later=p.Fifth&&e.Zone==8?"ro4_b_8":p.Third&&e.Zone==9&&e.Has("时与光")?"ro4_t_7":
            p.Fourth&&e.Petal?"ro4_duel_b":p.Third&&e.Zone==6?"ro4_b_6":p.Fourth&&e.Zone==7?"ro4_b_7":
            p.Second||e.Has("巴别塔誓言")?"ro4_b_5":p.Third?"ro4_b_6":p.Fourth?"ro4_b_7":p.Fifth?"ro4_b_8":"ro4_b_4";
        var all=SarkazData.Stages.Value;
        if(choice!=""&&all.FirstOrDefault(s=>s.id==choice) is Stage selected)return selected;
        string id=all.Any(s=>s.id==r.StageId)?r.StageId:later;
        foreach(string root in new[]{"ro4_b_4","ro4_b_5"}){
            if(id!=root&&!id.StartsWith(root+"_"))continue;
            bool plus=e.Has("滚动先祖")||id.EndsWith("_b")||id.EndsWith("_d");
            bool lotus=e.Graft||id.EndsWith("_c")||id.EndsWith("_d");
            id=root+(plus?lotus?"_d":"_b":lotus?"_c":"");
        }
        return all.First(s=>s.id==id);
    }
    internal static int DuelSlots(Stage st)=>st.name switch{"以血还血"=>1,"轻舟共渡" or "石心双子" or "善恶同道"=>2,_=>0};
    internal static string[] Ready(Run r,bool team=false){
        var outOfParty=r.Sarkaz?.Away.Select(BG.Identity).ToHashSet()??new HashSet<string>();
        var names=team?r.Team.Select(BG.Canon).DistinctBy(BG.Identity):BG.Members(r);
        return names.Where(n=>!outOfParty.Contains(BG.Identity(n))).ToArray();
    }
    internal static bool AirLead(Play v)=>v.Roles.Contains("对空")&&(v.Person.branch is "fastshot" or "corecaster" or "funnel" or "slower" or "lord" or "mystic" or "chain" or "aoesniper" or "splashcaster" or "siegesniper" or "longrange" or "mechanizedrifleman" or "hunter" or "closerange" or "geek" or "trapmaster" or "ritualist" or "primcaster" or "hexer" or "incantationmedic");
    static bool Covers(Play p,string role)=>role=="常态对空"?AirLead(p):p.Roles.Contains(role);
    static bool CanDuel(Stage stage,Need[] needs,Play p)=>stage.name=="轻舟共渡"?
        p.Roles.Contains("对空"):needs.Any(t=>Covers(p,t.Role));
    static int Grade(Stage st,Play p)=>(p.Slot==0?0:p.Slot+1)+Preference(st,p);
    static HashSet<string> Covered(Need[] needs,IReadOnlyList<Play> choices,bool boat){
        var result=needs.Where(n=>choices.Any(p=>Covers(p,n.Role))).Select(n=>n.Role).ToHashSet();
        if(boat&&choices.Count(p=>p.Roles.Contains("对空"))>=2)result.Add("第二名对空");
        return result;
    }
    // Force the offered skill into a legal declaration. The other seat can
    // change as well. Never price the benefits of a third fighter in a duo.
    static Play[] WithCandidate(Stage st,Need[] needs,Play offered,Play[] available,int limit){
        if(limit==1)return new[]{offered};
        var best=available.Where(p=>BG.Identity(p.Person.name)!=BG.Identity(offered.Person.name))
            .OrderByDescending(p=>needs.Where(n=>Covers(p,n.Role)&&!Covers(offered,n.Role)).Sum(n=>n.Weight))
            .ThenByDescending(p=>Grade(st,p)).FirstOrDefault();
        return best==null?new[]{offered}:new[]{offered,best};
    }
    internal static int Preference(Stage s,Play v){
        if(s.name=="轻舟共渡"){
            if(v.Person.name=="仇白"&&v.Slot==1)return 12;
            if(v.Person.name=="医疗阿米娅"&&v.Slot==1)return 11;
            if(AirLead(v))return 8;
            if(v.Person.name=="麒麟R夜刀")return -6;
        }
        if(s.name=="以血还血"&&v.Person.name=="麒麟R夜刀"&&v.Slot==2)return 12;
        if(s.name=="授法"&&v.Person.name=="麒麟R夜刀"&&v.Slot==1)return 5;
        return 0;
    }
    static Need[] Needs(Run run,SarkazEffects e,Stage st){
        bool duel=st.name=="轻舟共渡";
        bool split=st.name is "圣城" or "授法" or "不容拒绝" or "时光凯旋";
        bool over=run.Map?.MindMap?.Meter.Status is "混乱" or "阻滞";
        bool lotus=st.id.EndsWith("_c")||st.id.EndsWith("_d");
        var w=new List<Need>();
        if(st.name=="以血还血")return new[]{new Need("爆发",43),new Need("补位",12)};
        if(st.name=="善恶同道")return new[]{new Need("清线",29),new Need("留人",24),new Need("爆发",22)};
        if(st.name=="石心双子")return new[]{new Need("爆发",31),new Need("前排",22),new Need("留人",17)};
        if(duel){
            w.Add(new("对空",52));w.Add(new("常态对空",42));w.Add(new("留人",17));w.Add(new("爆发",16));return w.ToArray();
        }
        w.Add(new("回费",e.DeployExtra>0||over||split?34:23));
        bool crossing=st.name=="假想对冲";
        w.Add(new("前排",crossing?34:23));w.Add(new("续航",25));
        w.Add(new("清线",crossing?31:23));w.Add(new("对空",lotus||e.Petal||st.name=="圣城"?31:14));
        w.Add(new("爆发",st.kind is "首领" or "莲座"||split?30:20));
        w.Add(new("留人",st.name.Contains("朝谒")||crossing?22:13));
        w.Add(new("补位",split||crossing?24:12));return w.ToArray();
    }
    static readonly Dictionary<string,(int slot,string roles,string tip)[]> Cards=new(){
        ["伊内丝"]=new[]{(2,"回费 补位 对空 留人","先找能持续接敌的位置回费，技能期开对空。")},
        ["寻澜"]=new[]{(1,"回费 补位","落地立即接敌回费，撤回前看下一轮费用。"),(2,"回费 补位","持续接敌叠加减防，换图后先看再部署时间。")},
        ["圣聆初雪"]=new[]{(1,"清线 留人","先看推向，别把目标推离队友。"),(2,"清线 留人","用积雪覆盖地面线路，另留一人兜住未铺到的入口。"),(3,"清线 爆发 留人","开技前找好周围可达地面，先诱导到范围内再交其他群攻。")},
        ["夜半"]=new[]{(1,"回费 补位","战术点对准接敌位，眠兽休眠时受击后醒来。"),(2,"回费 留人","睡眠会影响队友索敌，优先让眠兽处理同侧地面敌人。")},
        ["医疗阿米娅"]=new[]{(1,"续航 对空","普攻可对空，造成伤害才能靠特性治疗。轻舟可站中台补航线。"),(2,"续航 爆发 对空","全场一次，开技先覆盖尽可能多的目标，再靠真伤转治疗。")},
        ["近卫阿米娅"]=new[]{(1,"前排","面对法伤留技能，前排补稳定治疗。"),(2,"爆发","全场一次，先看前方最低血量目标，别提前交给旁边的杂兵。")},
        ["稀音"]=new[]{(1,"补位","摄影小车可用于补位与反隐，注意部署余量。"),(2,"补位","同时安排车位和回收顺序，避免堵住主力落点。")},
        ["冬时"]=new[]{(2,"回费 补位","低希望补先锋，先找安全的持续接敌点。")},
        ["晓歌"]=new[]{(2,"回费 补位","先接第一波再撤，后半段及时补回费用。")},
        ["桃金娘"]=new[]{(1,"回费","开技能时不阻挡，前面要有人接怪。")},
        ["德克萨斯"]=new[]{(2,"回费 留人","回费和范围控制一起留给压线波次。")},
        ["砾"]=new[]{(2,"补位","保留低费手牌，先确认目标能阻挡再下。")},
        ["伊桑"]=new[]{(2,"留人","为地面密集波次留技能，束缚有随机性。")},
        ["深海色"]=new[]{(1,"补位","召唤物占部署位，先给治疗留空位。")},
        ["古米"]=new[]{(1,"前排 续航","守副线，身旁留给需要治疗的人。")},
        ["深律"]=new[]{(1,"前排 续航","站在主输出可被治疗的位置。")},
        ["清流"]=new[]{(2,"续航","用大范围医疗覆盖分散的落点。")},
        ["纯烬艾雅法拉"]=new[]{(1,"续航","稳住同侧常驻治疗。"),(3,"续航","两路同时吃伤害时再开。")},
        ["凯尔希·思衡托"]=new[]{(2,"续航 清线","从密集的目标旁接敌，兼顾真伤和治疗。"),(3,"续航 补位","先查标记和锚点，转场后原路仍要有人。")},
        ["Mon3tr"]=new[]{(2,"续航","让重构体贴近前排，注意治疗跳转。"),(3,"爆发 前排","换位时另备治疗，避免全队断奶。")},
        ["梅"]=new[]{(1,"对空 留人","持续停顿，轻舟尽量覆盖两座莲座的交汇处。"),(2,"对空 留人","保留技能处理靠近出口的敌人，眩晕有概率。")},
        ["流星"]=new[]{(1,"对空","偏低预算的对空位，配合物理输出。")},
        ["维什戴尔"]=new[]{(2,"清线","分批处理，近身先留阻挡。"),(3,"清线 爆发 对空","三技能锁定和溅射可对空，留好弹药。魂灵之影自身不能打空中目标。")},
        ["迷迭香"]=new[]{(2,"清线","覆盖密集地面敌人，另配对空。"),(3,"清线 留人","留出战术装备的落点。")},
        ["承曦格雷伊"]=new[]{(2,"清线 留人","用停顿辅助地面主力，不承担主要对空。")},
        ["玛恩纳"]=new[]{(3,"清线 爆发 对空","只在技能期承担对空和阻挡，务必有人接空窗。")},
        ["维娜·维多利亚"]=new[]{(3,"前排 爆发","卡住相邻地面落位，技能对齐目标进入范围的时点。")},
        ["银灰"]=new[]{(3,"清线 爆发 对空","大范围技能留到敌群成形，技能期注意防御。")},
        ["仇白"]=new[]{(1,"对空 留人","留羽束缚结束后补法伤，轻舟先覆盖两座的交会处。"),(3,"爆发 对空 清线","对齐束缚和停顿，开技后三目标同时处理。")},
        ["空弦"]=new[]{(2,"对空 清线","攒弹射处理靠近的敌人，一只孤立目标吃不到后续弹射。"),(3,"对空 清线 爆发","留给远处高压波，核对攻击回复能否赶上。")},
        ["艾拉"]=new[]{(1,"对空 留人","雷鸣地雷提前放好，开技能补雷。"),(3,"对空 爆发 留人","用地雷触发停顿和脆弱，集中火力打标记目标。")},
        ["蓝毒"]=new[]{(1,"对空 清线","优先覆盖两条靠得近的空中路线。"),(2,"对空 清线 爆发","保留技能处理同时入场的多名敌人。")},
        ["寒芒克洛丝"]=new[]{(2,"对空 爆发","对着敌人停留时间更长的方向部署，中途不要换走主目标。")},
        ["克洛丝"]=new[]{(1,"对空","低希望补对空，留意高防敌人。")},
        ["巫恋"]=new[]{(2,"对空","诅咒娃娃同时降低攻击和防御，留给前排接敌或物理爆发时使用。")},
        ["赫默"]=new[]{(2,"续航","预留无人机的部署费用，支援远端队员。")},
        ["苏苏洛"]=new[]{(2,"续航","深度治疗每场限两次，高压波前留次数。")},
        ["新约能天使"]=new[]{(1,"对空","优先打空中，收尾停技会对随机敌人清空剩余弹药。"),(2,"对空 爆发","确认攻速取自谁，并检查屏障衰减后的续航。"),(3,"对空 爆发 补位","先核投递坐标和待部署的地面干员，再用五连击处理密集波。")},
        ["凛御银灰"]=new[]{(1,"回费 前排","用屏障和费用减免帮助下一位落地。"),(2,"留人 前排","看待部署区顺序，留技能寒冷和反隐。"),(3,"回费 清线","首次启动时会交换基础部署费用，先检查最高和最低的两位。")},
        ["赫德雷"]=new[]{(1,"前排","看接敌速度决定是否要补治疗。"),(2,"前排 留人","按需要切到多阻挡，攻击间隔会增加。"),(3,"前排 爆发","攻击回血但持续掉血，给空档留医疗和接替者。")},
        ["澄闪"]=new[]{(2,"对空","留出提前启动的时间，核对扩大后的攻击范围。"),(3,"对空 留人","全场索敌，开技能前核对是否会锁到远处其他目标。")},
        ["妮芙"]=new[]{(2,"对空 留人","恐惧要看敌人抗性，留意目标回头后是否离开火力。"),(3,"对空 爆发","配合凋亡爆发，先核对队伍能否稳定触发。")},
        ["司霆惊蛰"]=new[]{(2,"清线","先查地面连通范围，等目标聚拢再开。"),(3,"清线 爆发","利用高台和自身反弹电流，技能空窗另备阻挡。")},
        ["凯尔希"]=new[]{(2,"清线 前排","留出召唤物的费用和部署位，另外配全队治疗。"),(3,"前排 爆发","Mon3tr 保持在医疗范围内，未击杀敌人时留意技能结束后的失血。")},
        ["黍"]=new[]{(2,"前排 续航","提高阻挡并专注治疗，旁边要有人接输出。"),(3,"前排 续航 留人","先把播种地块铺在敌人路径上，核对传送是否有效。")},
        ["斑点"]=new[]{(1,"前排 续航","开技能时停手治疗，另补清线。")},
        ["塞雷娅"]=new[]{(2,"前排 续航","守住两路之间，尽量覆盖高台。"),(3,"前排 续航 留人","配合队内法伤，给敌群减速并抬血。")},
        ["锡人"]=new[]{(2,"续航 清线","炼金单元一边清地面一边抬血，队员分散时另配医疗。")},
        ["佩佩"]=new[]{(2,"清线 前排","有时间就先用一次，后续攻速逐步提升。"),(3,"留人 清线 爆发","把多次晕眩留给成群地面敌人，先确认能晕。")},
        ["丰川祥子"]=new[]{(2,"对空 清线","按线路调整钢琴和风琴音色。"),(3,"对空 清线 爆发","两类音符分别追踪高法抗和高防目标，注意索敌。")},
        ["荒芜拉普兰德"]=new[]{(2,"对空 留人","浮游单元锁定有随机性，别把恐惧当成稳定阻挡。"),(3,"对空 清线 留人","在敌群接近前启动，分散追击适合多路。")},
        ["伊芙利特"]=new[]{(2,"清线 对空","先找能覆盖长直线的高台，配合地面阻挡。"),(3,"清线 爆发","灼地只处理地面，给自己留治疗，另补对空。")},
        ["豆苗"]=new[]{(1,"回费 补位","战术点放在能拖住首波的位置，等技能补回召唤物。"),(2,"回费 补位","战术点旁留可部署地面，临时磐蟹结束前接上阻挡。")},
        ["水月"]=new[]{(1,"清线","潜伏者不阻挡，放在防线前方或转角。"),(2,"清线 留人","把束缚对齐地面高压波，另派人阻挡。")},
        ["乌尔比安"]=new[]{(2,"前排","给常驻前排配稳定治疗。"),(3,"前排 爆发","先看位移终点和原位是否漏人。")},
        ["闪击"]=new[]{(1,"前排 留人","朝向来敌，按控制窗口分次使用。")},
        ["酒神"]=new[]{(1,"对空 留人","优先针对未爆发目标，束缚期间强化神经损伤。"),(2,"清线 留人 对空","普攻可补对空，另给召唤物留位置。先确认地面目标可被诱导。"),(3,"清线 对空","优先覆盖敌人密集的线路，核对神经损伤进度和地面空格。")},
        ["逻各斯"]=new[]{(1,"清线 对空","适合持续处理低血量目标。"),(3,"清线 爆发 对空","留给远程敌人与主目标同屏的时间。")},
        ["卡达"]=new[]{(2,"对空 留人","补空中目标，眩晕不保证触发。")},
        ["阿米娅"]=new[]{(3,"对空 爆发","真实伤害留给关键目标，结束会撤退。")},
        ["缄默德克萨斯"]=new[]{(2,"爆发 补位","留复部署费用处理单体。"),(3,"对空 留人 补位","落地控制小群敌人，注意可晕条件。")},
        ["麒麟R夜刀"]=new[]{(1,"爆发 补位","持续攻击同一目标获取连击，另留续航。"),(2,"清线 爆发 补位","贴近接敌位后朝向前一格，短时多段爆发。"),(3,"对空 爆发 补位","沿长直线切入，命中才会延长距离，对空只在突进期间。")}
    };
    static string[] Branch(BG.Actor x)=>x.branch switch{
        "agent"=>new[]{"回费","补位"},
        "charger" or "bearer" or "tactician" or "pioneer" or "counsellor"=>new[]{"回费"},
        "executor" or "dollkeeper" or "summoner"=>new[]{"补位"},
        "lord"=>new[]{"对空","前排"},
        "guardian"=>new[]{"续航","前排"},
        "incantationmedic"=>new[]{"续航","对空"},
        "slower"=>new[]{"对空","留人"},
        "corecaster" or "funnel" or "mystic" or "fastshot" or "hunter" or "longrange" or
            "siegesniper" or "mechanizedrifleman" or "closerange" or "aoesniper"=>new[]{"对空"},
        "centurion" or "bombarder" or "reaper" or "fortress"=>new[]{"清线"},
        "splashcaster" or "chain"=>new[]{"对空","清线"},
        "physician" or "ringhealer" or "chainhealer" or "wandermedic" or "healer"=>new[]{"续航"},
        "protector" or "shotprotector" or "artsprotector" or "primprotector" or "unyield" or
            "crusher" or "fighter" or "artsfghter" or "fearless"=>new[]{"前排"},
        _=>Array.Empty<string>()
    };
    internal static IEnumerable<Play> Options(BG.Actor actor,int rank,bool unknown=false){
        if(Cards.TryGetValue(actor.name,out var entries)){
            var usable=entries.Where(v=>v.slot<=actor.moves.Length&&actor.moves[v.slot-1].phase<=rank).ToArray();
            if(usable.Length>0){
                foreach(var x in usable)yield return new(actor,x.slot,x.roles.Split(' '),x.tip,rank,unknown);
                yield break;
            }
        }
        var roles=Branch(actor);
        yield return new(actor,0,roles,roles.Length==0?"未核到匹配技能，先看技能描述。":"按分支粗估，核对技能与地图后再上场。",rank,unknown);
    }
    // Optimise one actual skill per actor. A promotion can replace the
    // existing option but may never add a second copy of the same operator.
    internal static Plan Match(Run run,Stage st,bool team=false,bool advisor=false){
        var e=new SarkazEffects(run,run.Map?.floor??run.Floor);
        var needs=Needs(run,e,st);
        bool boats=st.name=="轻舟共渡";
        int limit=DuelSlots(st);
        var names=Ready(run,team);
        if(advisor)names=names.Where(n=>LunchCoach.BattleAllowed(run,n)).ToArray();
        (int roles,int value) Weigh(Play p){
            int mask=0;
            for(int i=0;i<needs.Length;i++)if(Covers(p,needs[i].Role))mask|=1<<i;
            return(mask,Grade(st,p));
        }
        var states=new Dictionary<(int,int),(int value,Play[] choices)>{{(0,0),(0,Array.Empty<Play>())}};
        foreach(string n in names){
            if(!BG.Actors.TryGetValue(n,out var actor))continue;
            var options=Options(actor,BG.Usable(run,actor),BG.Rank(run,n)<0).ToArray();
            var update=limit>0?new Dictionary<(int,int),(int value,Play[] choices)>(states):new();
            foreach(var item in states){
                if(limit>0&&item.Key.Item2>=limit)continue;
                foreach(var p in options){
                    var score=Weigh(p);
                    if(boats&&(score.roles&1)==0)continue;
                    if(limit>0&&score.roles==0)continue;
                    var key=(item.Key.Item1|score.roles,limit>0?item.Key.Item2+1:0);
                    int total=item.Value.value+score.value;
                    if(!update.TryGetValue(key,out var old)||old.value<total)
                        update[key]=(total,item.Value.choices.Append(p).ToArray());
                }
            }
            states=update;
        }
        var best=states.OrderByDescending(z=>z.Key.Item2).ThenByDescending(z=>
            needs.Where((n,i)=>(z.Key.Item1&(1<<i))!=0).Sum(n=>n.Weight)).ThenByDescending(z=>z.Value.value).First();
        var missing=needs.Where((n,i)=>(best.Key.Item1&(1<<i))==0).Select(n=>n.Role).ToList();
        if(boats&&best.Key.Item2<2)missing.Add("第二名对空");
        return new(st,needs,best.Value.choices,missing.ToArray(),team);
    }
    internal static Quote[] Rank(Run r,Plan plan,string job,BG.Ticket[]? actual){
        if(plan.TeamOnly)return Array.Empty<Quote>();
        var e=new SarkazEffects(r,r.Map?.floor??r.Floor);
        int? hope=DraftGuide.Hope(r);
        bool boat=plan.Target.name=="轻舟共渡";
        bool noJob=job==""||!BG.Jobs.Contains(job);
        var members=BG.Members(r);
        var weights=plan.Needs.ToDictionary(x=>x.Role,x=>x.Weight);
        if(boat)weights["第二名对空"]=52;
        int limit=DuelSlots(plan.Target);
        var available=limit==2?Ready(r).Where(BG.Actors.ContainsKey)
            .SelectMany(n=>Options(BG.Actors[n],BG.Usable(r,BG.Actors[n]),BG.Rank(r,n)<0))
            .Where(p=>CanDuel(plan.Target,plan.Needs,p)).ToArray():Array.Empty<Play>();
        var list=new List<Quote>();
        var all=actual??BG.Actors.Values.Where(x=>!x.loan&&BG.Identity(x.name)==x.name)
            .Select(x=>new BG.Ticket(x.name)).ToArray();
        foreach(var t in all){
            if(!BG.Actors.TryGetValue(t.Name,out var actor))continue;
            bool converted=!noJob&&actor.job!=job;
            if(converted&&(actual==null||!LunchCoach.FormQuoted(r,job,t)))continue;
            bool promote=members.Contains(actor.name);
            if(promote&&e.Settings.Away.Any(n=>BG.Identity(n)==BG.Identity(actor.name)))continue;
            if(promote&&(actor.stars<4||BG.Rank(r,t.Name)==2||t.Direct||t.Temporary))continue;
            if(!promote&&members.Any(m=>BG.Identity(m)==BG.Identity(t.Name)))continue;
            bool direct=!promote&&actor.stars>=4&&(t.Direct||t.Temporary||e.Settings.BandId=="rogue_4_band_12"&&actor.stars==5);
            if(t.Direct&&actor.stars<4)continue;
            int? amount=t.Price??(t.Temporary?0:Cost(e,actor,promote));
            var need=plan.Missing.ToHashSet();
            var tally=StoryLibrary.Counts.Value.GetValueOrDefault(BG.Identity(t.Name));
            int witness=tally==null?0:Math.Min(5,(int)Math.Sqrt((promote?tally.Advanced:tally.Taken).Length+tally.Fought.Length));
            var options=new List<Quote>();
            foreach(var skill in Options(actor,promote||direct?2:Math.Min(1,BG.Top(actor)))){
                if(limit>0&&!CanDuel(plan.Target,plan.Needs,skill))continue;
                var after=limit>0?WithCandidate(plan.Target,plan.Needs,skill,available,limit):
                    plan.Picks.Where(p=>BG.Identity(p.Person.name)!=BG.Identity(t.Name)).Append(skill).ToArray();
                var covered=Covered(plan.Needs,after,boat);
                string[] adds=plan.Missing.Where(covered.Contains).ToArray();
                string[] lost=weights.Keys.Where(x=>!need.Contains(x)&&!covered.Contains(x)).ToArray();
                int score=adds.Sum(k=>weights[k])-lost.Sum(k=>weights[k]);
                int skillValue=skill.Slot==0?0:Math.Min(7,skill.Slot*2);
                int useful=plan.Needs.Count(n=>Covers(skill,n.Role));
                int fit=Math.Min(12,useful*3)+(promote&&skill.Slot>0&&actor.moves[skill.Slot-1].phase==2?4:0);
                score+=fit+witness+skillValue+actor.stars-(amount??0)*2-(promote&&BG.Rank(r,t.Name)<0?2:0)+Preference(plan.Target,skill);
                string pair="";
                if(limit>0){
                    var replaced=plan.Picks.Where(p=>!after.Any(z=>p.Person.name==z.Person.name)).Select(p=>p.Person.name).ToArray();
                    if(replaced.Length>0)pair="换下"+string.Join("、",replaced);
                    if(after.Length==2)pair+=(pair==""?"":"，")+"搭"+after[1].Person.name+" "+after[1].Short;
                }
                options.Add(new(actor,promote,direct,t.Temporary,amount,hope,t.Price.HasValue,promote&&BG.Rank(r,t.Name)<0,
                    skill,adds,lost,score,tally){Pairing=pair,ConvertedJob=converted?job:null});
            }
            if(options.Count>0)list.Add(options.OrderByDescending(p=>p.Score).First());
        }
        return list.OrderBy(q=>q.Enough?0:q.Verify?1:2).ThenBy(q=>q.Loses.Length>0)
            .ThenByDescending(q=>q.Score).ThenBy(q=>q.Price).ThenBy(q=>q.Actor.name,StringComparer.Ordinal).ToArray();
    }
    internal static bool Confirm(Run r,Quote q){
        var name=q.Actor.name;
        if(r.Done||!q.Enough||q.CheckRank||q.Price>0&&q.Left!=DraftGuide.Hope(r))return false;
        var n=BG.Members(r).SingleOrDefault(x=>BG.Identity(x)==BG.Identity(name));
        if(q.Promote?n!=name||BG.Rank(r,name) is 2 or -1||!Ready(r).Contains(name):n!=null)return false;
        if(q.ConvertedJob is {} form&&(r.CoachTicket!=form||!q.Actual||!q.Promote||
            !LunchCoach.FormQuoted(r,form,new(name,q.Direct,q.Temporary,q.Price))))return false;
        if(!ChoiceBridge.Admit(r,name,q.Price,q.Promote,q.Direct))return false;
        if(!q.Promote)r.Roster.Add(name);
        BG.SetRank(r,name,q.Skill.Rank);
        if(q.Price>0){r.HudStats.Remove("希望");r.Wallet?.Forget("希望");}
        r.Log("本局"+q.Verb+" · "+name+(q.Price>0?" · 请核对剩余希望":""));
        return true;
    }
}
