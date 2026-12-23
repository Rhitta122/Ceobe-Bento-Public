namespace Tide;
using BG=Tide.BossGuide;

// Personalize only with the current skill choice. Never list a bench member
// as a deployment, reuse a promotion as a second operator, or claim a kill.
internal static class BossTactics {
    internal record Instruction(string Cue,string Text);
    internal static Instruction[] Sequence(BG.Plan plan){
        if(plan.Selected.Count==0||plan.Target.Exact==null||plan.Target.Exact.id=="ro3_b_6")return Array.Empty<Instruction>();
        var kit=plan.Selected;
        BG.Play? Find(string role,params string[] avoid)=>plan.Names(role)
            .Where(n=>!avoid.Contains(n)).Select(n=>kit[n])
            .OrderBy(p=>BG.Light(p,role)).ThenByDescending(p=>BG.Actors[p.name].stars).FirstOrDefault();
        string Name(BG.Play p)=>p.name+(p.slot>0?" S"+p.slot:"");
        string Use(BG.Play? p,string backup)=>p==null?backup:Name(p);
        var lead=Find("开局");
        var shield=Find("前排",lead?.name??"")??Find("前排");
        var heal=Find("续航",shield?.name??"")??Find("续航");
        var air=Find("对空");
        var anti=Find("反隐");
        bool pieces=!plan.Target.Wood&&kit.GetValueOrDefault("望")?.slot==3;
        var nuke=pieces&&kit.GetValueOrDefault("玛恩纳")?.slot==3?kit["玛恩纳"]:Find("爆发");
        var follow=Find("爆发",nuke?.name??"");
        var slow=Find("截冲");
        var wave=Find("清线",nuke?.name??"")??Find("清线");
        var guard=Find("救场");
        var line=new List<Instruction>();
        void Step(string cue,string note)=>line.Add(new(cue,note));
        string opener=lead==null?"先用低费位接敌，缺回费就晚下昂贵主力。":
            lead.name is "极境" or "桃金娘"?Name(lead)+" 先回费，举旗时不挡人。":Name(lead)+" 放在有怪可接的路上。";
        string defence=shield==null?"空出地面格接漏怪。":shield==lead?"第一波过后尽早补阻挡。":Name(shield)+" 守主阵入口。";
        string sustain=heal==null?"缺稳定治疗，别同时硬接两路。":heal==shield?"同一人还要治疗，另留接手位。":
            BG.Light(heal,"续航")?Name(heal)+" 暂时抬血，另备主奶。":Name(heal)+" 覆盖接敌位。";
        Step("先落地",opener+defence+sustain);
        if(plan.Target.Wood){
            if(plan.Target.Exact.id=="ro3_b_5_b"){
                string airLine=air==null?"缺对空，先孤立接炮位置。":Name(air)+" 先盯先兆者。";
                string artillery=guard==null?"位置紧就分散站，别把炮引向治疗。":
                    guard==air?"同一人还负责救场，不能同时去接炮。":guard.name=="砾"?"砾后下引炮，远离输出和治疗。":"保留 "+Name(guard)+" 补漏，炮击落点三秒内避开。";
                var arts=Find("法伤",air?.name??"");
                string tank=arts!=null?Name(arts)+" 处理重甲。":air?.roles.Contains("法伤")==true?"还要靠同一人打重甲，先分清目标。":"缺独立法伤，给高防敌人留一轮输出。";
                Step("先兆者",airLine+artillery+tank);
                var hold=kit.GetValueOrDefault("涤火杰西卡");
                var carry=kit.GetValueOrDefault("锏");
                if(hold!=null||carry?.slot==3){
                    var mid=hold==null?"先保证中路有人接手。":
                        Name(hold)+" 放上中路，给盾留侧格，换向时别漏掉正面。";
                    string rotate=carry?.slot==3?
                        "锏前半守下路，最后一波地面怪清掉就撤。看再部署倒计时，来得及再转左上蓝点前，等木裂停步开 S3。":
                        "清杂压力下降后空出左上接手格，别把所有人都留在下路。";
                    Step("下路转左上",mid+rotate);
                }
            }else{
                var frost=Find("解冻");
                string answer=frost==null?"缺解冻，别让前排和治疗一起吃爆炸。":Name(frost)+(frost.name=="清流"?" 提供抵抗，仍要防连冻。":" 留给接手的人。");
                string silence=kit.TryGetValue("拉普兰德",out var mute)?Name(mute)+" 优先对准冰虫。":
                    kit.TryGetValue("孑",out var fast)&&fast.slot==1?"孑 S1 主动找冰虫，打完就撤。":
                    Use(wave,"清线位")+" 先在外圈打冰虫。";
                Step("冰虫靠近",silence+answer);
            }
            bool cat=kit.GetValueOrDefault("酒神")?.slot==2;
            if(cat){
                var exit=plan.Target.Exact.id=="ro3_b_5_b"?"左上":"右上";
                Step("诱导改道","确认酒神精一 S2 已启动。猫放在远离"+exit+"蓝门的可达地格，把木裂引回火力区。"+
                     "基础 5 费，落地起再部署 25 秒，杂兵先到会提前收猫。");
            }
            if(kit.GetValueOrDefault("圣聆初雪")?.slot==3)
                Step("诱导时机",(cat?"和猫错开。":"")+"圣聆初雪 S3 开技当刻要覆盖木裂，先确认周围有可达地面。");
            string why=slow?.name switch{
                "黍"=>"黍 S3 先铺播种格，盯目标走出后的回拉范围。另备下游阻挡。",
                "妮芙"=>"妮芙 S2 先校准方向，避免把目标赶向终点。另备下游阻挡。",
                "雪绒" or "予愿安洁莉娜"=>Name(slow)+" 卡跨线时机打浮空，重敌浮空时间短。",
                _=>cat||Find("诱导")!=null?"诱导改路线，另留落点等冲刺后再挡。":"缺专门控场，沿路留第二个地面格，等冲刺停止再挡。"
            };
            Step("70 / 40 / 10%",why+"每跨一条线至少等 3 秒。连续跨线要等更久，束缚与停顿无效。");
            string stop=nuke==null?"还缺可控爆发，先保证能再次接住。":Name(nuke)+" 等冲刺减伤结束再打。";
            stop+=follow==null?"只有一组就分段压血，最后 10% 留技能。":Name(follow)+" 留作末段，别同时开完。";
            if(nuke==air&&air!=null&&plan.Target.Exact.id=="ro3_b_5_b")stop+="主力兼顾对空，确认先兆者已过。";
            Step("停步收尾",stop);
        }else{
            string reveal=anti==null?"没反隐，给影刃留一个可阻挡的必经格。":anti.name=="伊内丝"?
                "伊内丝或影哨照住影刃路线，转线前检查旧哨。":Name(anti)+" 让影刃显形。";
            string aircraft=air==null?"缺对空，先补一名能稳定打无人机的干员。":Name(air)+" 盯御4和护障·P，第二波左右分流。";
            Step("两边分流",reveal+aircraft);
            if(kit.GetValueOrDefault("新约能天使")?.slot==2&&plan.Target.Exact.id=="ro3_b_6_b"&&
               BG.Actors["新约能天使"].moves[1].name=="开火成瘾症"){
                Step("新约能天使 S2",LunchCoach.ExusiaiFacing+"若她负责对空，先交接。"+LunchCoach.ExusiaiOrder);
            }
            if(kit.GetValueOrDefault("新约能天使")?.slot==3&&kit.GetValueOrDefault("逻各斯")?.slot==3){
                Step("左路分区","可用新约能天使 S3 照左下，逻各斯 S3 补左上。先确认右侧能接影刃与无人机，输出要转去追首领时提前交接。");
            }
            if(pieces){
                string lineUp=nuke?.name=="玛恩纳"&&nuke.slot==3
                    ?"右蓝点外侧留格给玛恩纳 S3 蓄力，左路另留阻挡。"
                    :"先确定哪边有主力能跟上，给那侧留棋位。";
                Step("落子",lineUp+"望 S3 先备棋，等首领靠近主阵再开技。开技后能在敌人脚下落子，配合装置补伤害，留意弹药。");
            }
            string ready=nuke?.name switch{
                "玛恩纳"=>"玛恩纳 S3 提前落地蓄攻击，别让杂兵先耗掉高倍率。",
                "锏"=>"锏 S3 先确认首领在攻击范围内，让连斩对准窗口。",
                "维什戴尔"=>"维什戴尔 S3 先备弹，等炮弹即将命中再开装置。",
                "焰狐龙梓兰" when nuke.slot==3=>"焰狐龙梓兰 S3 先蓄力 3 秒，龙之箭接近时点装置。",
                "麒麟R夜刀"=>"麒麟R夜刀 S2 要留落地费用，先确认首领位置。",
                null=>"没有已确认的短爆发，先开持续技能，等伤害就绪。",
                _=>Name(nuke)+" 先对好射界，等首领进入有效范围。"
            };
            if(nuke?.name=="玛恩纳"&&nuke.slot!=3)ready="玛恩纳 S2 射程有限，先核实地面目标能打到，另备远程输出。";
            Step("点装置前",ready+"20 技力仅 2.5 秒，40 技力开 5 秒并清范围内苗圃。");
            var relief=Find("抗法")??heal;
            string second=follow!=null?Name(follow)+" 留第二条血。":"等主技能转好再开下一次装置。";
            string next=relief!=null?Name(relief)+" 预备接双目标法伤。":"分散站位，避开苗圃的双倍伤害。";
            Step("复起前",second+"趁 5 秒重生先清影刃。"+next);
            if(pieces&&kit.GetValueOrDefault("新约能天使")?.slot==3){
                Step("首领倒下后","确认第二条血清空再分兵。右路稳住后，左路可用新约能天使 S3 对空清杂。若她已在右侧，先核对再部署时间。");
            }
        }
        return line.ToArray();
    }
}
