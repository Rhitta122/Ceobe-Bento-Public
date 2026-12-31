namespace Tide;

// The advice engine sees this run only. The annual archive supplies examples on demand.
internal static class BossGuide {
    internal record Move(string name,int phase);
    internal record Actor(string name,string job,int stars,string branch,Move[] moves,bool loan=false);
    internal record Play(string name,int slot,int ending,string[] roles,string tip,int phase) {
        public string Title=>slot<0?"按分支估计":slot==0?"部署":"S"+slot+" "+Actors[name].moves[slot-1].name;
        public string Short=>slot<=0?"":"S"+slot;
    }
    internal record Route(string id,string title,int ending,string brief,string[][] sequence,string danger,
                          string fallback,string[] refs);
    internal record Target(int Ending,Route? Exact,bool Follows) {
        public bool Wood=>Ending==2;
        public bool Known=>Exact!=null;
        public string Name=>Exact?.title??(Wood?"二结局待定":"三结局待定");
        public bool May(string id)=>Exact==null||Exact.id==id;
    }
    internal static readonly Dictionary<string,Actor> Actors=Catalog.Read<Actor[]>("data/sami/operators.json")
        .ToDictionary(x=>x.name,StringComparer.Ordinal);
    internal static readonly Route[] Routes=Catalog.Read<Route[]>("data/sami/boss-plans.json");
    internal static readonly Play[] Plays=Catalog.Read<Play[]>("data/sami/boss-skills.json");
    internal static readonly string[] Jobs=IceData.Picks.Select(p=>p.ticket).ToArray();
    internal static readonly string[] Modes={"标准","职业减免","特训"};
    internal static readonly string[] Goals={"","2","3","ro3_b_5","ro3_b_5_b","ro3_b_6","ro3_b_6_b"};
    internal static readonly string[] Labels={"跟随关卡","二结局","三结局","萨米之熵","虚无之偶","园丁","哨兵"};
    internal static readonly string[] Levels={"未精英","精一","精二"};
    internal static readonly Dictionary<string,string> Aliases=new(StringComparer.OrdinalIgnoreCase){
        ["叔叔"]="玛恩纳",["玛叔"]="玛恩纳",["异德"]="缄默德克萨斯",["德狗"]="德克萨斯",["德克狗"]="德克萨斯",
        ["奶羊"]="纯烬艾雅法拉",["苇草奶"]="焰影苇草",["新能"]="新约能天使",["维神"]="维什戴尔",
        ["异格梓兰"]="焰狐龙梓兰",["焰狐龙"]="焰狐龙梓兰",["异格初雪"]="圣聆初雪",["异格银灰"]="凛御银灰",
        ["莫菲斯"]="莫菲丝",["萨米初雪"]="圣聆初雪",["天猫"]="凯尔希·思衡托",["火陈"]="赤刃明霄陈",
        ["异格夜刀"]="麒麟R夜刀",["红蒂"]="浊心斯卡蒂",["近卫兔"]="近卫阿米娅",["奶兔"]="医疗阿米娅"
    };
    internal static string Canon(string raw){
        string name=raw.Trim();
        if(Actors.ContainsKey(name))return name;
        return Aliases.GetValueOrDefault(name)??Actors.Keys.FirstOrDefault(a=>a.Equals(name,StringComparison.OrdinalIgnoreCase))??name;
    }
    internal static string Identity(string name)=>name is "医疗阿米娅" or "近卫阿米娅"?"阿米娅":name;
    internal static string[] Members(Run run)=>run.Team.Concat(run.Roster).Where(n=>!string.IsNullOrWhiteSpace(n))
        .Select(Canon).DistinctBy(Identity).ToArray();
    // Departures are manually confirmed per expedition. No predicted return, rank increase,
    // anti-interference point or currency is granted when a map happens to change.
    internal static bool Away(Run r,string name)=>r.Garden is {} g?g.Away.Contains(Identity(Canon(name)))||g.InScroll.Contains(Identity(Canon(name))):r.Sarkaz==null&&r.SamiScouts?.Contains(Identity(Canon(name)))==true;
    internal static string[] Available(Run r,bool team=false)=>(team?r.Team.Select(Canon):Members(r))
        .DistinctBy(Identity).Where(n=>!Away(r,n)).ToArray();
    internal static bool Dispatch(Run r,string raw,bool leaving){
        if(r.Done||r.Sarkaz!=null||!Catalog.Sami)return false;
        string name=Canon(raw),id=Identity(name);
        bool Same(string n)=>Identity(Canon(n))==id;
        if(!Actors.ContainsKey(name)||!Members(r).Contains(name)||leaving==Away(r,name))return false;
        if(leaving){
            if(!r.Roster.Any(Same))r.Roster.Add(name);
            r.Team.RemoveAll(Same);
            (r.SamiScouts??=new()).Add(id);
            r.Log("先行一步 · 已派出 "+name);
        }else{
            r.SamiScouts!.Remove(id);
            if(r.SamiScouts.Count==0)r.SamiScouts=null;
            r.Log("先行一步 · 确认归队 "+name+"，待核进阶和补给");
        }
        return true;
    }
    internal static int Rank(Run run,string n)=>run.Elite.TryGetValue(n,out var i)&&i is >=0 and <=2?i:-1;
    internal static int Top(Actor a)=>a.stars>=4?2:a.stars==3?1:0;
    internal static int Usable(Run run,Actor a)=>Rank(run,a.name) is int l&&l>=0?Math.Min(l,Top(a)):Math.Min(1,Top(a));
    internal static void TrimState(Run r){
        var names=Members(r).ToHashSet();
        foreach(var key in r.Elite.Keys.Where(n=>!names.Contains(n)).ToArray())r.Elite.Remove(key);
    }
    internal static Target? Resolve(Run r){
        string opt=Goals.Contains(r.BossGoal)?r.BossGoal:"";
        bool auto=opt=="";
        var exact=Routes.SingleOrDefault(p=>p.id==(auto?r.StageId:opt));
        if(exact!=null)return new(exact.ending,exact,auto);
        if(opt!="2"&&opt!="3")return null;
        int route=opt=="2"?2:3;
        return new(route,Routes.SingleOrDefault(p=>p.ending==route&&p.id==r.StageId),true);
    }
    internal static bool Active(Run r)=>Catalog.Sami&&!r.Done&&r.Difficulty is >=12 and <=15;
    internal static string Difficulty(int n)=>n switch {
        12=>"五层起会有变体，先备两种图都要的能力。",
        13=>"精英和首领进一步减免物法伤害，别只留一轮。",
        14=>"生命、防御再提高，优先补能穿重甲的伤害。",
        15=>"全体攻防血再提高，跨层坍缩增量递增。给末波留一次救场。",
        _=>"当前仅作查阅。请在上方选择实际难度 N12–15。"
    };

    // Differentiate a temporary substitute from a complete answer. Keep both masks
    // in the state so two mutually exclusive skills cannot fill two jobs at once.
    internal record Need(string Key,int Weight,string Advice);
    internal static Need[] Priorities(Target goal) {
        bool air=goal.May("ro3_b_5_b"),shade=goal.May("ro3_b_6_b");
        var list=new List<Need>{
            new("开局",7,"先回费，再铺两路。缺先锋可先以低费挡线。"),
            new("前排",9,"留一名能站住的地面干员。快活只接漏怪。"),
            new("续航",10,"让主力和接敌位都吃到治疗。只能奶一路时另留救场。"),
            new("爆发",11,goal.Wood?"把技能留给冲刺结束，别在 80% 减伤里交完。":"有前摇先开技能，看到克雷松进射程再点设施。"),
            new("清线",8,"给密集波单独留一个技能，别逼首领输出提前开。"),
            new("救场",5,"给另一路留费用和可再部署的干员，别一次铺满。")
        };
        if(goal.Wood){
            list.Add(new("诱导",13,"木裂接近蓝门前把猫放在远离出口的可达地格，让它回穿火力区。杂兵先到会提前收猫。"));
            list.Add(new("截冲",12,"缺浮空等手段，预留两个落点。跑完才挡，不能靠束缚。"));
            list.Add(new("法伤",air?9:6,"先清重甲，再集中处理木裂。没有法伤就留破甲或真伤。"));
            list.Add(new("对空",air?11:7,air?"看见先兆者就先对空。分开放诱饵，原落点也得避开。":"避免寒霜贴近主阵，别让减攻速拖住清虫。"));
            if(goal.May("ro3_b_5"))list.Add(new("解冻",6,"没解除或抵抗，提前点掉冰虫，治疗错开接怪点。"));
        } else {
            if(shade){
                list.Add(new("对空",12,"御4与护障·P分流时尽早击落，优先处理克制主力的一类。"));
                list.Add(new("反隐",11,"影刃必经格留阻挡，接到以后再集火。"));
            }
            list.Add(new("抗法",7,"克雷松打两人，复起后抬血。缺法抗就分站，别踩苗圃硬吃。"));
            list.Add(new("跨路",6,"分两边给技能，主力只够一路就别追首领跑。"));
        }
        list.Add(new("增伤",4,"主力到位再补放大伤害的干员，让短窗口打满。"));
        return list.OrderByDescending(x=>x.Weight).ToArray();
    }
    internal static readonly ILookup<string,Play> ByName=Plays.ToLookup(x=>x.name);
    internal static Play[] Options(Actor a,Target target,int rank) {
        if(a.loan){
            string role=a.job switch{"医疗"=>"续航","狙击"=>"对空","术师"=>"法伤","先锋" when a.name=="郁金香"=>"开局",_=>"前排"};
            var roles=a.name=="Sharp"?new[]{"爆发"}:new[]{role};
            return new[]{new Play(a.name,a.moves.Length,0,roles,"萨米专属临招。按本局实际等级核对，未假设持有同名的其他主题版本。",0)};
        }
        var ready=ByName[a.name].Where(p=>(p.ending==0||p.ending==target.Ending)&&p.phase<=rank)
            .Where(p=>p.name!="圣聆初雪"||p.slot!=3||target.Wood)
            .GroupBy(p=>p.slot).Select(g=>g.OrderByDescending(p=>p.phase).ThenByDescending(p=>p.ending).First()).ToArray();
        if(target.Wood)ready=ready.Select(play=>play switch{
            {name:"酒神",slot:2}=>play with{roles=play.roles.Append("诱导").ToArray(),
                tip="精一可用。猫基础 5 费，落地起再部署 25 秒。把木裂引回火力区，等冲刺减伤结束再打。"},
            {name:"圣聆初雪",slot:3}=>play with{roles=play.roles.Append("诱导").ToArray()},
            _=>play
        }).ToArray();
        if(ready.Length>0)return ready;
        // A support unit's profile may show S3 before this expedition unlocks it.
        // Keep S3's temporary reveal separate from permanent detection coverage.
        if(a.name=="真言"&&a.moves.Length==3&&a.moves[1].name=="意识联协"&&a.moves[2].name=="无言为真"&&rank>=1){
            var chain=new Play(a.name,2,0,new[]{"法伤","清线"},"二技能适合处理相邻的多名敌人。跳跃还要看间距，单独对首领时别算满四个目标。",1);
            var reveal=new Play(a.name,3,0,new[]{"法伤","反隐"},"三技能只在生效期间让范围内隐匿失效。开技前留接敌位，联动看范围内队友的技能，不能靠它截停木裂。",2);
            return rank>=2?new[]{chain,reveal}:new[]{chain};
        }
        if(a.name=="缪尔赛思"&&a.moves.Length>=2&&a.moves[0].name=="渐进性润化"&&a.moves[1].name=="生态耦合")
            return rank>=1?
                new[]{new Play(a.name,2,0,new[]{"开局"},"二技能 7 级开启时回 14 费。先留高台和范围内的战术点，流形复制对象另核。",1)}:
                new[]{new Play(a.name,1,0,new[]{"开局"},"一技能持续回费。先核第一波下人的费用，别把整段费用算在开技那一刻。",0)};
        string fallback=a.branch switch{
            "protector" or "guardian" or "artsprotector" or "unyield" or "pioneer"=>"前排",
            "physician" or "ringhealer" or "wandermedic" or "chainhealer" or "healer" or "watchman"=>"续航",
            "agent" or "bearer" or "counsellor" or "charger"=>"开局",
            "blastcaster" or "corecaster" or "splashcaster" or "chain" or "mystic" or "funnel" or "artsfghter"=>"法伤",
            "fastshot" or "longrange" or "hunter" or "siegesniper"=>"对空",
            "executor"=>"救场",
            "centurion" or "reaper" or "aoesniper" or "stalker" or "bombarder"=>"清线",
            _=>""
        };
        if(fallback=="")return Array.Empty<Play>();
        return new[]{new Play(a.name,-1,0,new[]{fallback},"只按分支估计，进场前核对技能、费用和射程。",0)};
    }
    internal static bool Light(Play p,string need){
        var a=Actors[p.name];
        if(p.slot<0||a.stars<=3)return true;
        if(need=="开局"&&a.name=="缪尔赛思")return true;
        if(need=="反隐"&&p.name=="真言")return true;
        if(need=="续航"&&a.job!="医疗")return true;
        if(need=="对空"&&p.name is "麒麟R夜刀" or "缄默德克萨斯" or "银灰" or "玛恩纳" or "涤火杰西卡")return true;
        if(need=="诱导")return true;
        if(need=="解冻"&&p.name=="清流")return true;
        if(need=="截冲"&&p.name!="雪绒")return true;
        return false;
    }
    internal record Plan(Target Target,Need[] Needs,int Mask,Dictionary<string,Play> Selected,
                         string[] Unrated,int Unknown,bool TeamOnly) {
        public int Cover(string name)=>Quality(Mask,Array.FindIndex(Needs,n=>n.Key==name));
        public string[] Missing(int limit=3)=>Needs.Where(n=>Cover(n.Key)==0).Select(n=>n.Key).Take(limit).ToArray();
        public string[] Fragile(int limit=3)=>Needs.Where(n=>Cover(n.Key)==1).Select(n=>n.Key).Take(limit).ToArray();
        public string[] Names(string role)=>Selected.Values.Where(p=>p.roles.Contains(role)).OrderBy(p=>Light(p,role)).Select(p=>p.name).ToArray();
    }
    internal static int Quality(int mask,int i)=>i<0?0:(mask&(1<<(i+12)))!=0?2:(mask&(1<<i))!=0?1:0;
    static int Roles(Play play,Need[] needs){
        int bits=0;
        for(int i=0;i<needs.Length;i++){
            if(!play.roles.Contains(needs[i].Key))continue;
            bits|=1<<i;
            if(!Light(play,needs[i].Key))bits|=1<<(i+12);
        }
        return bits;
    }
    static int Value(int mask,Need[] needs){
        int score=0;
        for(int i=0;i<needs.Length;i++)score+=needs[i].Weight*Quality(mask,i);
        return score;
    }
    sealed record Choice(Choice? Prior,Play? Action,int Tie);
    internal static Plan Build(Run r,Target goal,bool teamOnly=false,Play? fixedPlay=null){
        var needs=Priorities(goal);
        var all=Available(r,teamOnly);
        var missing=new List<string>();int unknown=0;
        var states=new Dictionary<int,Choice>{{0,new(null,null,0)}};
        foreach(var name in all){
            if(!Actors.TryGetValue(name,out var a)){missing.Add(name);continue;}
            if(Rank(r,name)<0&&Top(a)>=2)unknown++;
            var options=Options(a,goal,Usable(r,a));
            if(fixedPlay?.name==name)options=options.Where(v=>v.slot==fixedPlay.slot&&v.phase==fixedPlay.phase).ToArray();
            if(options.Length==0){missing.Add(name);continue;}
            var next=new Dictionary<int,Choice>();
            foreach(var action in options){
                int bits=Roles(action,needs);
                int tie=Value(bits,needs)*5+action.slot+SamiCombos.Preference(goal,action,all);
                foreach(var pair in states){
                    int mask=pair.Key|bits;
                    int merit=pair.Value.Tie+tie;
                    if(!next.TryGetValue(mask,out var old)||old.Tie<merit)
                        next[mask]=new(pair.Value,action,merit);
                }
            }
            states=next;
        }
        var best=states.OrderByDescending(p=>Value(p.Key,needs)).ThenByDescending(p=>p.Value.Tie).First();
        var picks=new Dictionary<string,Play>();
        for(Choice? c=best.Value;c?.Action!=null;c=c.Prior)picks[c.Action.name]=c.Action;
        return new(goal,needs,best.Key,picks,missing.ToArray(),unknown,teamOnly);
    }

    internal record Ticket(string Name,bool Direct=false,bool Temporary=false,int? Price=null,bool AdvanceOnly=false){
        internal int? Level {get;init;}
        internal string Entry=>Level.HasValue?Name+"@"+Level.Value:Name;
    }
    internal record Pick(Actor Person,Play Skill,int Cost,bool Promote,bool Direct,bool Temporary,
                         string[] Gains,string[] Lost,int Score,int? Budget,bool PriceSet){
        public TacticTrainer.Trace? Learning{get;init;}
        public bool AdvanceOnly{get;init;}
        internal string? ConvertedJob{get;init;}
        public bool NoNewSkill{get;init;}
        public int Reserved{get;init;}
        public bool Enough=>Budget>=Cost+Reserved||Cost==0;
        public bool Check=>Cost>0&&!Budget.HasValue;
        public string Action=>Promote?"进阶":Temporary?"临招":Direct?"直升":"首招";
        public string Pay=>Cost+" 希望"+(Check?" · 余额待核":Cost>0&&Budget>=Cost&&!Enough?" · 已留 "+Reserved:Budget is int h?Cost>h?" · 差 "+(Cost-h):" · 余 "+(h-Cost):"");
        public string Why=>(Gains.Length==0?"没有补上新缺口":string.Join("、",Gains))
            +(Lost.Length==0?"":"  /  改技能会削弱 "+string.Join("、",Lost));
    }
    internal static string[] Split(string raw)=>raw.Split(new[]{'、','，',',','\t',' ','\n','\r','；',';','/'},StringSplitOptions.RemoveEmptyEntries);
    internal const string AdvanceTag="进阶券";
    internal static bool AdvanceMode(string raw)=>Split(raw).FirstOrDefault()==AdvanceTag;
    internal static Ticket[] ReadOffers(string raw,out string[] skipped){
        var list=new Dictionary<string,Ticket>();var blocked=new HashSet<string>();var errors=new List<string>();
        bool advance=AdvanceMode(raw);
        var words=Split(raw);
        if(advance&&words.Length==1)errors.Add("进阶券还需填写人名");
        // Price flags and recruit flags have no meaning for this one, confirmed free voucher.
        // Reject the entire mix if an attempt to use the marker is ambiguous.
        if(words.Skip(advance?1:0).Any(t=>t.Contains(AdvanceTag))||
            advance&&words.Skip(1).Any(t=>t.StartsWith('+')||t.StartsWith('*')||t.Contains('=')||t.Contains('＝'))){
            skipped=new[]{"进阶券单独放在开头，只接姓名"};return Array.Empty<Ticket>();
        }
        foreach(var token in words.Skip(advance?1:0)){
            bool plus=token.StartsWith('+'),free=token.StartsWith('*');
            var split=(plus||free?token[1..]:token).Replace('＝','=').Split('=');
            var fields=split[0].Split('@');
            string name=Canon(fields[0]);
            int? observed=null;
            if(fields.Length>1){
                if(fields.Length!=2||advance||plus||free||Catalog.Topic!="blackflow"||
                   !Actors.TryGetValue(name,out var actor)||fields[1].Length is <1 or >2||fields[1][0]=='0'||
                   fields[1].Any(c=>c<'0'||c>'9')||!int.TryParse(fields[1],out int lv)||lv<1||lv>VoucherLevels.Max(actor.stars)){
                    errors.Add(token);continue;
                }
                observed=lv;
            }
            if(!Actors.ContainsKey(name)||split.Length>2||split.Length==2&&
               (!int.TryParse(split[1],out var p)||p<0||p>99||free&&p>0)){errors.Add(token);continue;}
            var offer=new Ticket(name,plus,free,advance||free?0:split.Length==2?int.Parse(split[1]):null,advance){Level=observed};
            if(blocked.Contains(name))continue;
            if(list.TryGetValue(name,out var other)&&other!=offer){
                errors.Add(name+"标记冲突");blocked.Add(name);list.Remove(name);continue;
            }
            list[name]=offer;
        }
        skipped=errors.Distinct().ToArray();return list.Values.ToArray();
    }
    internal static Pick[] RankTicket(Run r,Plan all,string job,int priceMode,Ticket[]? offers=null,TacticTrainer? model=null){
        if(all.TeamOnly||!Active(r))return Array.Empty<Pick>();
        if(priceMode is <0 or >2||!IceVouchers.Known(job))return Array.Empty<Pick>();
        // Discounted squad pricing only applies to the specific discounted ticket.
        if(job==""&&priceMode==1)priceMode=0;
        var members=Members(r).ToDictionary(Identity);
        var pool=offers??Plays.Select(p=>p.name).Distinct().Select(n=>new Ticket(n)).ToArray();
        bool advance=offers!=null&&offers.Any(o=>o.AdvanceOnly);
        if(advance&&(IceVouchers.Find(job)?.Dual==true||pool.Any(o=>!o.AdvanceOnly||o.Price!=0||o.Temporary||o.Direct)))return Array.Empty<Pick>();
        int? hope=DraftGuide.Hope(r);
        var results=new List<Pick>();
        foreach(var offer in pool.DistinctBy(o=>o.Name)){
            if(Away(r,offer.Name)||!Actors.TryGetValue(offer.Name,out var a))continue;
            bool converted=!IceVouchers.Allows(job,a);
            if(converted&&(offers==null||!LunchCoach.FormQuoted(r,job,offer)))continue;
            bool owned=members.TryGetValue(Identity(a.name),out var alias);
            if(advance&&(!owned||Rank(r,a.name)!=1))continue;
            if(a.loan&&!advance&&(offers==null||owned||offer.Direct||offer.Price>0))continue;
            if(owned&&(alias!=a.name||Top(a)<2||Rank(r,a.name)==2||offer.Direct||offer.Temporary))continue;
            bool direct=offer.Direct&&Top(a)==2;
            bool temporary=offer.Temporary||a.loan&&!advance;
            int? price=offer.Price??(temporary?0:LunchCoach.SnowPrice(r,a.stars,owned,priceMode));
            if(price==null||price is <0 or >99)continue;
            int level=owned||direct?2:Math.Min(Top(a),1);
            int others=all.Mask;
            if(owned){
                others=0;
                foreach(var play in all.Selected.Values.Where(p=>p.name!=a.name))others|=Roles(play,all.Needs);
            }
            Pick? best=null;
            foreach(var skill in Options(a,all.Target,level)){
                if(offers==null&&skill.slot<0)continue;
                if(owned&&skill.phase<=Usable(r,a))continue;
                int bits=Roles(skill,all.Needs),after=others|bits;
                var gains=new List<string>();var lost=new List<string>();
                for(int i=0;i<all.Needs.Length;i++){
                    int prev=Quality(all.Mask,i),next=Quality(after,i);
                    string name=all.Needs[i].Key;
                    if(prev<next)gains.Add((prev>0?"加强":"补")+name+(next==1?"（过渡）":""));
                    if(prev>next)lost.Add(name);
                }
                int change=Value(after,all.Needs)-Value(all.Mask,all.Needs);
                var extra=SamiCombos.Extra(r,all,skill);
                if(extra!="")gains.Add(extra);
                // Order by new jobs covered; cost breaks close calls. The video
                // count is deliberately absent: it cannot establish a win rate.
                int score=change*50+Value(bits,all.Needs)*2-price.Value*39+(owned?8:0)
                    +SamiCombos.TicketFit(r,all,skill);
                var pick=new Pick(a,skill,price.Value,owned,direct,temporary,gains.ToArray(),lost.ToArray(),
                    score,hope,offer.Price.HasValue&&!temporary);
                if(best==null||best.Score<score)best=pick;
            }
            if(best==null&&owned&&offers!=null&&Rank(r,a.name)==1&&(advance||offer.Price.HasValue)){
                // A confirmed promotion can matter for stats or talents without unlocking a
                // different skill. Do not invent a gain or a new attack range in that case.
                var skill=all.Selected.GetValueOrDefault(a.name)??Options(a,all.Target,Usable(r,a)).FirstOrDefault()??
                    new Play(a.name,-1,0,Array.Empty<string>(),"按游戏内进阶预览核对属性。",1);
                best=new Pick(a,skill,price.Value,true,false,false,Array.Empty<string>(),Array.Empty<string>(),0,hope,true){NoNewSkill=true};
            }
            if(best!=null&&(offers!=null||best.Score>0&&best.Gains.Length>0))results.Add(best with{AdvanceOnly=advance,ConvertedJob=converted?job:null,Reserved=Math.Clamp(LunchCoach.Read(r).ReserveHope,0,999)});
        }
        var ranked=results.OrderByDescending(p=>p.Enough||p.Check).ThenByDescending(p=>p.Gains.Length>0)
            .ThenByDescending(p=>p.Score).ThenBy(p=>p.Cost).ThenBy(p=>p.Person.name,StringComparer.Ordinal).ToArray();
        if(offers==null||advance||IceVouchers.Find(job)?.Dual==true)return ranked;
        var baseline=TrainedCoach.TieBreak(r,ranked);
        return model?.Adjust(r,all,baseline)??baseline;
    }
    internal static void SetRank(Run r,string name,int phase){
        name=Canon(name);
        if(!Actors.TryGetValue(name,out var a)||!Members(r).Contains(name)||phase<0||phase>Top(a))r.Elite.Remove(name);
        else r.Elite[name]=phase;
    }
    internal static bool Confirm(Run r,Pick pick){
        if(!Active(r)||Away(r,pick.Person.name)||!pick.Enough||pick.Cost<0||
            pick.Cost>0&&(DraftGuide.Hope(r)!=pick.Budget||pick.Budget<pick.Cost+Math.Clamp(LunchCoach.Read(r).ReserveHope,0,999)))return false;
        string name=pick.Person.name;
        var old=Members(r).SingleOrDefault(n=>Identity(n)==Identity(name));
        if(pick.Promote?old!=name||Rank(r,name)==2:old!=null)return false;
        if((pick.AdvanceOnly||pick.NoNewSkill)&&(!pick.Promote||Rank(r,name)!=1))return false;
        if(pick.AdvanceOnly&&pick.Cost!=0)return false;
        if(pick.ConvertedJob is {} form){
            if(form!=r.CoachTicket||!pick.PriceSet||!pick.Promote||pick.AdvanceOnly||
               !LunchCoach.FormQuoted(r,form,new(name,pick.Direct,pick.Temporary,pick.Cost)))return false;
        }else if(IceVouchers.Find(r.CoachTicket)?.Dual==true&&(pick.AdvanceOnly||!IceVouchers.Allows(r.CoachTicket,pick.Person)))return false;
        if(!ChoiceBridge.Admit(r,name,pick.Cost,pick.Promote,pick.Direct))return false;
        if(!pick.Promote)r.Roster.Add(name);
        SetRank(r,name,pick.Promote||pick.Direct?2:Math.Min(1,Top(pick.Person)));
        // A hope change can include discounts, refunds or a different ticket.
        // Never infer a new balance from the suggested price.
        if(pick.Cost>0){r.HudStats.Remove("希望");r.Wallet?.Forget("希望");}
        r.Log("确认"+pick.Action+" · "+name+(pick.Cost>0?" · 希望待核":""));
        return true;
    }
}
