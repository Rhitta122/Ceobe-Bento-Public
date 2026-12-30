namespace Tide;

// Plan 1 applies only to the discounted professions. Temporary recruitment is
// quoted on the actual ticket, never inferred from the recorded roster.
internal static class DraftGuide
{
    internal static readonly string[] Sections={"六星总览","按需抓取","低星补位","开局","结局","近期模组","录像抓位","234 连打"};
    internal static readonly int[] SourceTimes={18,168,574,821,935,1530,1625,1716,1940,2101};
    internal static string At(int t)=>"https://www.bilibili.com/video/BV1kPC7z1ELD/?t="+t;
    internal static readonly string[] Plans={"常规价格","职业券减免","特训分队"};

    internal static int? Cost(int difficulty,int stars,bool advance=false,int plan=0){
        if(stars is <1 or >6||plan is <0 or >2)return null;
        if(stars<=3)return advance?null:0;
        if(advance)return plan==2?0:stars-3-(plan==1?1:0);
        if(difficulty is <0 or >15)return null;
        int normal=stars switch{4=>2,5=>3,_=>6};
        return normal+(difficulty>=6?1:0)-(plan==1?2:0);
    }
    internal static int? Hope(Run r){
        var parts=(r.Balance("希望")??"").Replace('／','/').Split('/');
        if(parts.Length>2||!int.TryParse(parts[0],out int value)||value is <0 or >9999)return null;
        if(parts.Length==2&&(!int.TryParse(parts[1],out int total)||total<value||total>9999))return null;
        return value;
    }
    internal static string Pricing(int difficulty,int stars,int plan){
        var price=Cost(difficulty,stars,false,plan);
        return price?.ToString()??$"{Cost(0,stars,false,plan)}–{Cost(6,stars,false,plan)}";
    }
    internal static string Context(Run r,int plan=0){
        int n=r.Difficulty;
        int? hope=Hope(r),first=LunchCoach.SnowPrice(r,6,false,plan),up=Cost(n,6,true,plan);
        string level=n is >=0 and <=15?"N"+n:"难度未设";
        var rate=LunchCoach.SnowRate(r,6);
        string quote=rate.Cut==0?Pricing(n,6,plan):(first?.ToString()??"看券价")+"（"+rate.Caption+"）";
        string budget=$"{level}  ·  希望 {hope?.ToString()??"未记"}  ·  六星首招 {quote} / 进阶 {up}";
        string[] cores={"维什戴尔","新约能天使","莫菲丝","望","圣聆初雪","塔露拉","锏","逻各斯","玛恩纳"};
        string? recorded=cores.FirstOrDefault(s=>!BossGuide.Away(r,s)&&(r.Team.Contains(s)||r.Roster.Contains(s)));
        string hint;
        if(rate.Cut==null)hint="未合并多项招募减免，请核对本券实价。";
        else if(first==null)hint="在上方选择难度，首招从 N6 起加价。";
        else if(hope==null)hint="点上方资源记录希望，临招和直升看券面。";
        else if(hope>=first)hint=recorded!=null?$"已记{recorded}，先比较进阶与补缺。":"够首招六星，先补缺口。";
        else if(hope>=up)hint=recorded!=null?$"若{recorded}尚未精二，核对同券进阶。":"可考虑同券进阶，或拿零希望补位。";
        else hint="先看零希望和临招，给核心留希望。";
        return budget+"    "+hint;
    }

    // Rows are a manual guide. They never write decisions to the run.
    internal static string[][] Rows(int section,int difficulty,int plan){
        string Low(int stars)=>$"{stars}★  首招 {Pricing(difficulty,stars,plan)}";
        return section switch{
            7=>new[]{
                new[]{"点时码看原作","连打条件","这张券怎么用"},
                new[]{"00:18","二、三、四连打","先确认二结局关键事件还能走到。后续选人需兼顾道中，少人无藏的站位另查。"},
                new[]{"02:48","新约能天使、凯尔希·思衡托","新约能天使先承担输出和对空。有输出后再让凯尔希·思衡托补续航与转场。"},
                new[]{"09:34","赤刃明霄陈、酒神","前者处理道中高威胁目标和短窗输出。想省进阶券，精一酒神已能辅助控场。"},
                new[]{"13:41","维什戴尔打哨兵","已有首领爆发可选 S2 配反隐守右。还得靠她打装置窗口则先看 S3。"},
                new[]{"15:35","望或新约能天使起手","望队先看伊内丝加快展开。新约能天使已有输出，再按费用和藏品看凛御银灰。"},
                new[]{"25:30","新约能天使＋赤刃明霄陈＋凯尔希·思衡托","需要补法伤先比圣聆初雪。木裂停步后 S3 输出。哨兵已有火力时精一 S2 就能守线。"},
                new[]{"27:05","望＋冻河＋凯尔希·思衡托","追击前先检查范围外高台和锚点标记，原路有人接防再换位。"},
                new[]{"28:36","右路影刃","圣聆初雪 S2 要提前预热。反隐照住必经路，或让地面干员接住再打。"},
                new[]{"32:20","追击后左路承压","能进阶再提高莫菲丝的优先级。S3 让卡尔顿分伤，不能替反隐，也别把她当木裂主输出。"},
                new[]{"35:01","辅助券与希望","冻河优先配望。已有守线干员时先补开局、对空和续航，别为极端情况挤掉关键券。"}
            },
            1=>new[]{
                new[]{"眼下缺口","优先比较","怎么取舍"},
                new[]{"空队缺主力","新约能天使、望","普通精一先看新约能天使。能预判走位、需要跨路补伤害时看望。"},
                new[]{"清场与对空","维什戴尔、莫菲丝","能尽快进阶选维什戴尔。精一就要多目标法伤与控制，可试莫菲丝二技能。"},
                new[]{"费用与反隐","伊内丝、凛御银灰","已有输出时补伊内丝。需要挡二和减费看凛御银灰。只缺回费可先拿芬。"},
                new[]{"地面守线","锏、塔露拉、黍","锏能打能挡，塔露拉补地面法伤。缺前排和治疗一起看黍。"},
                new[]{"空降补漏","缄默德克萨斯、麒麟R夜刀","要打断选缄默德克萨斯，短时间切关键敌人看麒麟R夜刀。"},
                new[]{"治疗与续航","焰影苇草、Mon3tr、夜莺","能持续打到敌人时焰影苇草兼顾输出。要稳定奶量看 Mon3tr，高法压补夜莺。"},
                new[]{"控场与增伤","酒神、铃兰、冻河","酒神控场，已有主力时铃兰放大伤害。队友能频繁开技能再考虑冻河。"},
                new[]{"远距离单体","莱伊、提丰、蕾缪安","莱伊兼顾束缚。精英或首领能被长时间覆盖时再看蕾缪安的通缉。"}
            },
            2=>new[]{
                new[]{"希望花费","常用补位","什么时候值得拿"},
                new[]{"3★  首招 0","斑点、克洛丝、芬、安赛尔","分别补挡三兼奶、对空、挡二回费和单奶。能守住就留希望给下一张券。"},
                new[]{"3★  首招 0","史都华德、泡普卡、梓兰、炎熔","补打高防、地面挡二、停顿或群法。"},
                new[]{Low(4),"桃金娘、砾、古米、苏苏洛","只在下一战需要快速回费、临时挡人、奶盾或急救时付希望。"},
                new[]{Low(5),"极境、巫恋、白面鸮、雪绒","物理队补反隐、减防或削攻，群奶看白面鸮。打木裂缺冲刺对策看雪绒。"},
                new[]{Low(5),"初旬、罗兰","初旬有攻击目标时兼顾治疗，二技能可束缚。罗兰要留相邻地面格放射击机关。"},
                new[]{"2★  首招 0","夜刀、黑角、巡林者","原版夜刀临时补位，黑角挡三，巡林者补对空。"},
                new[]{"1★  首招 0","Lancet-2、THRM-EX、Friston-3","部署位紧时补急救、脆弱或临时阻挡。再部署慢，先看编队余量。"}
            },
            3=>new[]{
                new[]{"开局条件","建议组合","前两层先看什么"},
                new[]{"精一先手","新约能天使＋芬＋克洛丝","芬挡二回费，克洛丝守空，主力清场。第二层紧急还之彼身留意输出窗口。"},
                new[]{"可以直升","维什戴尔＋斑点＋炎熔","能直接精二时优先。先确认费用赶得上第一波，费用紧就补先锋。"},
                new[]{"熟悉路线","望＋芬＋克洛丝","提前落棋覆盖相邻路线。首层漏怪时先补阻挡或对空。"},
                new[]{"术师起步","莫菲丝＋低费前排","精一二技能同时攻击四个目标。击倒敌人能带出召唤物，概率控制要留后手。"},
                new[]{"希望不足","先拿免费干员保住第一波","开局借助战也要付希望。临时招募首招免费，优先核对直升与技能。"}
            },
            4=>new[]{
                new[]{"结局目标","优先补谁","上场条件"},
                new[]{"一结局 · 冰锁","焰影苇草、维什戴尔","精二焰影苇草三技能清冰。深寒造像压力更高，另一路也要留输出、对空和治疗。"},
                new[]{"二结局 · 木裂","雪绒、黍、妮芙","70%、40%、10% 血线冲刺。用雪绒二技能浮空、黍三技能回拉或妮芙二技能恐惧，别只靠阻挡。"},
                new[]{"三结局 · 园丁","夜莺、新约能天使、锏","哨兵阶段站不住先补夜莺。能活却打不完就补窗口爆发，留人守杂兵。"},
                new[]{"四结局 · 双王","刻俄柏、圣聆初雪、玛恩纳","红王高防补法伤，黄王高法抗补物理。安排接连击杀，右下留人守线。"}
            },
            5=>new[]{
                new[]{"国服更新","干员与模组","抓取条件"},
                new[]{"12 月 2 日","莫菲丝  ·  SOC-X","精一已能多目标输出。N15 有只抓 2026 年六星的哨兵通关案例，通用优先级待验证。"},
                new[]{"12 月 2 日","引星棘刺  ·  ALC-Y","三级时友方攻速 +10、敌方 −10。特殊单元落点九宫格或连续至少五格的直路上效果翻倍。"},
                new[]{"12 月 2 日","蕾缪安  ·  DEA-X","三级时精英或首领在拉特兰干员攻击范围内停留超过 6 秒才被通缉。"},
                new[]{"12 月 2 日","初旬  ·  INC-X、罗兰","初旬为五星咒愈师，罗兰为五星阵地射手。两人用途见「低星补位」。"},
                new[]{"11 月 1 日","号角  ·  特限","精二且装备特限后可部署在目标点并攻击隐匿敌人。先看射界，不能替代近身阻挡。"}
            },
            _=>new[]{new[]{"职业券","T0   优先","T1   常用","T2   对策"}}
                .Concat(IceData.Picks.Select(d=>new[]{d.ticket,d.t0,d.t1,d.t2})).ToArray()
        };
    }
}
