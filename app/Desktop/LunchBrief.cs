using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    internal record Field(Stage? Target,string[] Active,string[] Unknown,int Unverified,int Risk,
        Roster Fit, string[] Reasons, string[] Tactics, bool TeamOnly)
    {
        internal Plan Plan=>Fit.Before;
        internal Pursuit? Prep {get;init;}
        internal Pressure[] Conditions { get; init; }=Array.Empty<Pressure>();
        internal string Gap=>Active.Length==0?"先补本局干员":
            Plan.Missing.Length>0?"先补"+Join(Plan.Missing):Plan.Partial.Length>0?"复核"+Join(Plan.Partial):"当前基础分工已覆盖";
    }

    internal static int TeamRisk(Run r,Roster fit){
        var plan=fit.Before;
        bool Covers(Role z)=>plan.Strength.GetValueOrDefault(z)>=2;
        int risk=Travel.Strength(Life(r),Shield(r),plan.Skills.Count,Covers(Role.Heal),Covers(Role.Block),Covers(Role.Air));
        if(plan.Partial.Any(z=>z is Role.Heal or Role.Block or Role.Air))risk=Math.Max(1,risk);
        return risk;
    }
    internal static int RouteRisk(Run r)=>OnRoad(r,Diagnose(r,Target(r))).Risk;
    internal static Field Diagnose(Run r,Stage? target,bool? only=null,TrialCrew? trial=null)
    {
        var setup=Read(r);
        bool team=only??setup.TeamOnly;
        var names=Ready(r,target,team).Where(n=>trial==null||trial.Selected.Contains(n)).ToArray();
        var actual=names.Where(People.Value.ContainsKey).ToArray();
        var all=actual.Select(n=>Equipped(r,target,n,BG.Rank(r,n),trial)).ToArray();
        var needs=new List<Need>();var evidence=new List<string>();var cues=new List<string>();
        void Add(Role role,int weight,int count=1)=>needs.Add(new(role,weight,count));
        void Tip(string text)=>cues.Add(text);
        int? hp=Life(r);
        bool low=hp+(Shield(r)??0)<=3;
        Add(Role.Heal,low?38:25);Add(Role.Block,low?31:22);Add(Role.Income,r.Floor<=2?19:12);
        Add(Role.Area,12);Add(Role.Air,11);Add(Role.Arts,8);
        if(target!=null && Dangers.Value.TryGetValue(target.id,out var sheet))
        {
            void Alert(string code,Role job,int weight,string advice,int count=1,Role instead=Role.None)
            {
                var rows=sheet.enemies.Where(e=>e.marks.Contains(code)&&!(code=="hold4"&&e.marks.Contains("hitcount")))
                    .OrderByDescending(e=>e.min>0).ThenByDescending(e=>e.max).ToArray();
                if(rows.Length==0)return;
                var foe=rows[0];bool certain=foe.min>0;
                string num=foe.min==foe.max?foe.min.ToString():foe.min+"–"+foe.max;
                evidence.Add((certain?"":"可选 · ")+foe.name+" × "+num+"　"+advice);
                // In 搏杀 the player chooses one rival. Only the revealed
                // opponent belongs in the comparison, not every optional mark.
                if(!certain&&SoloStage(target))return;
                needs.Add(new(job,certain?weight:Math.Max(5,weight/3),certain?count:1,instead));
            }
            int air=sheet.enemies.Where(x=>x.marks.Contains("air")).Sum(x=>x.min);
            Alert("air",Role.Air,42,"留对空火力",air>=8?2:1);
            Alert("hover",Role.Air,24,"有悬浮阶段，先看落地条件");
            Alert("takeoff",Role.Air,24,"可能短时起飞，提前留对空覆盖");
            Alert("element",Role.Element,23,"核对损伤种类，预留行医");
            Alert("hidden",Role.Reveal,19,"核对隐匿条件，备反隐或阻挡");
            Alert("cloak",Role.Reveal,22,"会让其他单位隐匿，核对反隐范围");
            Alert("hold2",Role.Block,29,"至少留出两挡，别用单挡硬接");
            if(target.id=="ro6_c_2"){
                Tip("先看蓝门四周的可放格。想守右边，可依次在门左、上、下各放一块路障，门右留通路给守点干员。每放一块都看改道，别把最后一个入口堵死。");
                Tip("先按本战费用算。每块 10 费时，三块就要 30 费，另留回费和守点费用。来不及就先接敌，等路障转好再补。");
            }
            bool decoys=target.id=="ro6_t_2";
            Alert("hold3",Role.HoldThree,34,decoys
                ?"只拦真车时，单人须空出三挡。另两车会掉坑，不必为三路各招一名重装。"
                :"同一人留足三挡，分开部署不相加");
            if(decoys){
                Tip("先盯真圆仔上了哪辆车。按最初车位看，上排去中路，中排去下路，下排去上路。换位后别按眼前排位猜。");
                Tip("没看清就留一手能转火的输出和部署费。先核战斗栏里的实际费用，再考虑换人。打掉真车后留伤害处理圆仔。");
            }
            Alert("hold4",Role.HoldFour,31,"同一人留足四挡，或提前击杀");
            Alert("weaken",Role.Relief,21,"可能减挡，留一格给后手接线");
            Alert("hitcount",Role.Flurry,35,"每十次有效掉血叠流血。优先多段命中，正面拦截要单人四挡",instead:Role.HoldFour);
            Alert("chase",Role.Relief,21,"未被阻挡时挨打可能跳向伤害来源，先放能接住它的人");
            Alert("back",Role.Reach,18,"受击可能往后传送，火力要盖住落点");
            Alert("pass",Role.Control,24,"可能越过阻挡，提前减速");
            Alert("permit",Role.Block,23,"先挡住煽动者，再接未确认身份的单位");
            Alert("unstoppable",Role.Reach,31,"特定阶段难以拦停，留远程火力覆盖后半段");
            Alert("blink",Role.Relief,26,"可能越过第一名阻挡者，给后排留接替位");
            Alert("armor",Role.Arts,24,"基础防御高，可试法伤或真伤");
            Alert("fast",Role.Block,23,"基础移速快，提前接线");
            if(target.kind=="紧急"){Add(Role.Income,18);Add(Role.Guard,16);}
            if(Leader(target,sheet)){
                Add(Role.Burst,23);Add(Role.Heal,27);
                if(!target.kind.StartsWith("首领")&&target.kind!="莲座"){
                    var who=sheet.enemies.First(e=>e.min>0&&e.marks.Contains("boss"));
                    evidence.Add(who.name.Trim()+"　关内含领袖，留一轮爆发与治疗。");
                }
            }
            else if(sheet.enemies.Any(e=>e.marks.Contains("boss")))
                Alert("boss",Role.Burst,21,"有领袖分支，确认出现后再留爆发");
            if(Black && sheet.enemies.Any(x=>x.id=="enemy_2137_shsdgo"&&(!SoloStage(target)||x.min>0)))
            {
                Add(Role.Control,22); Add(Role.Relief,16);
                Tip("猎犬附着会压低物理、法术命中。让副手先接，保住主输出。"+
                    (r.Difficulty>=14?"漏一只还会损失行动力。":""));
            }
        }
        switch(target?.id)
        {
            case "ro6_t_4":case "ro6_e_t_4":
                Tip("遇到流泪小子先用反隐覆盖来路。只靠阻挡时，近战会被晕，脱离阻挡后它会立刻隐匿。");
                break;
            case "ro6_b_1":case "ro6_b_1_b":
                Add(Role.Reveal,28);Add(Role.Guard,28);Add(Role.Relief,33);Add(Role.Heal,32);
                cues.Insert(0,"别只在蓝门前放一个地面位。汉科被挡后能向前闪现，先用前位引出闪现，在落点后再接。");
                Tip("烟里双方都可能隐匿，汉科能看穿。把远程位分开，给照明弹落点及周围八格留治疗。");
                if(target.id=="ro6_b_1_b")Tip("大总统闪现回转更快。第一次拦住后就备好替补，炮手来时避免堆在同一块。");
                break;
            case "ro6_b_2":case "ro6_b_2_b":
                Add(Role.Air,39);Add(Role.Reach,31);Add(Role.Heal,33);
                cues.Insert(0,"德莱昂受伤后可能起飞并沿途轰炸。先让对空位和治疗落地，再开始打他。地面接线别跟高台扎堆。");
                if(target.id=="ro6_b_2"){
                    Tip("想拿额外自然物就保护赤金条走到目标，防止德莱昂碰到它。送达后若他还在场，注意强化和更频繁的起飞。");
                }else{
                    Add(Role.Burst,31);
                    Tip("赤金厄运没有赤金条。征服者飞得更快，别押晕眩、冻结或恐惧拖时间。先看范围是否会碰到哨兵，再开群攻。");
                }
                break;
            case "ro6_b_3":case "ro6_b_3_b":
                Add(Role.Element,35);Add(Role.Heal,37);Add(Role.Area,25);
                bool cold=target.id=="ro6_b_3_b";
                cues.Insert(0,cold?
                    "冰冷流亡的火种越走越痛。用有治疗覆盖的前排尽早接，后排离开引爆处，雪崩方向留空位。":
                    "狂热敬虔的火种走远后会减弱。把接火位往后收，别在首领脚下扎堆，留意法伤与凋亡。");
                Tip("埃尔伯特退场后法杖会给敌群加攻速和移速。先削薄杂兵，留清杂技能跨过退场。");
                if(cold)Tip("提前留部署费给禁锢装置。接火位置也要顾到冰爆源石虫，避免同一轮把前排冻住。");
                break;
            case "ro6_b_4":case "ro6_b_4_b":
                Add(Role.Guard,34);Add(Role.Area,26);Add(Role.Heal,30);Add(Role.Burst,27);
                cues.Insert(0,"卡德霍普攻看阻挡数。最高挡位放在治疗范围内，闪现连线尽量避开主输出。休整无敌时把技能转给化身。");
                Tip("痛吼在范围内分摊。别把圈内的人同时撤走，空圈会让全队吃伤害和晕眩。");
                Tip("化身离场会强化场上敌人，先清杂再收尾。"+(r.Difficulty>=15?"猎犬攻击还会给卡德霍回血，控住再打本体。":"给后续犬群留一轮群攻。"));
                break;
            case "ro6_b_5":case "ro6_b_5_b":
                Add(Role.Heal,r.Difficulty>=14?46:29,r.Difficulty>=14?2:1);Add(Role.Reach,29);Add(Role.Burst,32);Add(Role.Relief,21);
                cues.Insert(0,"先截住洛伦茨，别让她进终点。地面会被永久封锁，给第二道拦截留位置。击倒她前先铺好治疗。");
                if(target.id=="ro6_b_5_b"){Add(Role.Air,30);Tip("失恒常量有分路和空值体。先辨认真身，给飞行单位留对空。");}
                if(r.Difficulty>=14)Tip("源阶方激活后全场持续掉血。两轮治疗错开，再交长爆发。");
                break;
            case "ro6_b_6":
                Add(Role.Heal,39,2);Add(Role.Guard,31);Add(Role.Air,29);Add(Role.Arts,24);
                if(r.Difficulty>=13)Add(Role.Element,27);
                cues.Insert(0,"转阶段前把最大生命最高的干员与主力隔开一圈。灾厄之口锁定后尽量保住目标，离场会延长技能。");
                Tip("关键治疗别全押在危朽上。提前落地，第三形态起飞时留对空。"+(r.Difficulty>=13?"未熄之地附带灼燃。":""));
                break;
            case "ro6_s_1":
                // Never buy DP at the expense of the first sustained AA source.
                bool hasAir=all.Any(m=>BG.Rank(r,m.Id)>=0&&m.Options.Any(skill=>(skill.Primary&Role.Air)!=0));
                if(hasAir)Add(Role.Income,24);
                cues.Insert(0,"探险者在保护点左边 4 格，不再回费，也不能直接治疗。治疗留给接敌干员。"+
                    (hasAir?"有对空人选，先核射程和首轮费用。开场费不够再补回费。":"先补对空。近战能打空中也要核射程，回费手别挤掉唯一的防空人选。"));
                Tip("若有两只 5 费路障，可先堵探险者正下方，冷却后再堵正上方。来敌已近就先下人，别等凑齐 10 费。路障挡不住空中敌人。");
                if(all.Any(m=>m.Id=="望"&&BG.Rank(r,m.Id)>=2&&m.Options.Any(skill=>skill.Slot==3)))
                    Tip("望若带「天下劫」，部署位用完也可看棋子。先核剩余枚数和落点，开技后再看补回几枚。");
                Tip("保护探险者到 240 技力，他会自动开技结束战斗。战后核对祭日之契。持契后，移动用的加工品只够单程。");
                Tip("黯锋助祭被阻挡时每秒流失 5% 最大生命。能稳接就先挡住，爆发留给威胁探险者的敌人。");
                break;
            case "ro6_b_7":
                Add(Role.Reach,23);Add(Role.Area,26);Add(Role.Heal,32);Add(Role.Income,22);
                cues.Insert(0,"两条信仰都会自己涨。打出实际掉血时，法伤推日照，物伤推日蚀。日照形态减免 95% 法伤，改用物理。日蚀形态减免 95% 物伤，改用法术。");
                Tip("变形后优先标记最后部署的 2 个单位，强化时增到 4 个。避开主力上下左右相邻格，等蓄力无敌结束再开爆发。");
                Tip("日蚀时，干员撤退或倒下会让首领回复 3% 最大生命。强化后无法阻挡，别靠轮流撤换拖住。");
                Add(Role.Air,24);Tip(Carry(r,"生命蓝图")?"生命蓝图会追加猎犬，给第二阶段留清杂。":"召唤随形态与蓝图改变，先看分支。");
                if(Black){
                    // The final tally and the number of lost lives do not establish
                    // ownership or tell us whose cooldown expired.
                    bool Recorded(string name,string type,string id)=>r.Bag.Any(g=>!g.used&&g.Layers is not <=0&&g.type==type&&
                        RelicLabel(g.name)==name&&(string.IsNullOrEmpty(g.id)||g.id==id));
                    bool grass=Recorded("恋心草","零件","rogue_6_scrap_G_17");
                    bool urn=Recorded("彩虹瓮","收藏品","rogue_6_relic_legacy_135");
                    if(grass)Tip("恋心草会让敌人进点时多扣 1 点目标生命。换线前先留人守门，战后增加的估价补不回这点生命。");
                    if(urn)Tip("彩虹瓮在敌人进点时随机清零一名单位的再部署倒计时。别故意放怪。先看谁能再次上场，再核部署费、剩余人数和可部署地块。"+
                        (Recorded("祭日之契","收藏品","rogue_6_relic_final_8")?"带着祭日之契，先备好第二人接线。":""));
                    if(Recorded("小格兰法洛","收藏品","rogue_6_relic_legacy_116")){
                        bool puppet=Recorded("悬丝傀儡","收藏品","rogue_6_relic_legacy_114");
                        bool doll=Recorded("童趣玩偶","收藏品","rogue_6_relic_legacy_115");
                        string onControl=puppet&&doll?"悬丝傀儡和童趣玩偶":puppet?"悬丝傀儡":doll?"童趣玩偶":"";
                        Tip("敌人进点后，“小格兰法洛”会尝试让全场敌人晕眩 5 秒。"+
                            (urn?"":"先守门，别为触发效果放怪。")+
                            (onControl.Length>0?onControl+"只对正处于晕眩、冻结或束缚的敌人造成持续法伤。":"")+
                            "看清哪些敌人还在走，先补那一路。别赌首领会被控。");
                    }
                }
                break;
        }
        if(Black)
        {
            DistrictPlan(r,target,needs,cues);
            if(Has(r,"“已知浩劫”")){Add(Role.Heal,38);Tip("已知浩劫持续掉血，先保常驻治疗。");}
            if(Has(r,"“孤立石林”"))Tip("孤立石林下注意攻击范围内能否放另一名干员。");
            if(r.Difficulty>=11 && target?.kind=="首领")Tip("高难首领有减伤。留第二轮输出，别把面板一轮伤害当作斩杀线。");
        }
        if(Catalog.Sui)
        {
            if(target!=null)SuiGate(target,needs,cues);
            if(GardenStudy.Candle(target)||GardenStudy.Final(target)||target?.name=="末狩")
                cues.Insert(0,GardenStudy.Scope(r,target));
            if(r.Garden?.Flower==true)Tip("花队先核对通宝与票券。兑换顺序和进店预算分开算。");
        }
        if(Catalog.Sarkaz)
        {
            if(target!=null)StoryGate(r,target,needs,cues,trial!=null);
            if(target?.name=="轻舟共渡"){Add(Role.Air,49,2);cues.Insert(0,"双人关要核对第二名对空，具体人选以萨卡兹双人推演为准。");}
            if(target?.name=="不容拒绝"){Add(Role.Relief,25);Tip("三场地切换要留再部署与低费补位。");}
        }
        if(Catalog.Sami)
        {
            if(target==null&&Preview(r) is {Id:3}){
                Add(Role.Heal,24);Add(Role.Burst,23);
                cues.Insert(0,"三结局先备治疗和爆发。确认是哨兵再核无人机分流和设施窗口。");
            }
            if(target!=null)IceGate(target,needs,cues);
        }
        var effects=RelicStudy(r,target);
        foreach(var effect in effects){
            needs.AddRange(effect.Wants);
            Tip(effect.Item+"　"+effect.Advice);
        }
        int cap=Catalog.Sarkaz&&target!=null?StoryCoach.DuelSlots(target):0;
        if(setup.Capacity is >0 and <=24)cap=cap==0?setup.Capacity:Math.Min(cap,setup.Capacity);
        var fit=new Roster(needs,all,Hope(r),Math.Clamp(setup.ReserveHope,0,999),cap);
        if(SoloStage(target)){
            cues.Insert(0,"先看三名对手，只选一名干员单挑。能打空中吗？能独自撑到开技吗？没把握就换对手，刷新后重看。");
            cues.Insert(1,"缺零件先看左、中，想拿收藏品再看右。胜利还可拿招募券，先看希望够不够。失败不扣目标生命，但会错过这份奖励。");
            cues.Insert(2,"先按战斗倒计时核对击杀窗口。预选显示 0 费，进场要另付部署费。带召唤物的干员还要给召唤物留费。");
        }else DistrictCrew(r,target,fit.Before,actual,cues);
        var field=new Field(target,actual,names.Except(actual).ToArray(),actual.Count(n=>BG.Rank(r,n)<0),
            TeamRisk(r,fit),fit,evidence.Distinct().ToArray(),cues.Distinct().ToArray(),team){Conditions=effects};
        return trial==null?field with {Prep=Pursue(r,field)}:field;
    }
}
