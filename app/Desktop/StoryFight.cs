using static Tide.V2;
using SC=Tide.StoryCoach;
using SL=Tide.StoryLibrary;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell
{
    static string NormalizeStage(string text)=>text.Trim('“','”','"',' ');
    sealed record StorySource(string Id,string Label,string Title,string Mode,string[] People,int Difficulty,
                              SL.Clip? Clip,SL.RunVideo? Film,SL.Scene? Fight,int Shared,bool Exact);
    static IEnumerable<StorySource> Matches(Stage st,HashSet<string> group){
        var names=SarkazData.Stages.Value.Where(x=>x.name==st.name).ToArray();
        foreach(var c in SL.Clips.Value.Where(v=>NormalizeStage(v.stage)==NormalizeStage(st.name))){
            string[] team=c.team.Select(x=>x.name).ToArray();
            string key=$"clip-{c.bv}-{c.part}-{c.id}";
            yield return new(key,"影语集",c.publisher,c.variant,team,c.difficulty,c,null,null,SL.Overlap(group,team),c.id==st.id);
        }
        foreach(var v in SL.Films.Value.videos){
            foreach(var g in v.fights.Where(q=>NormalizeStage(q.stage)==NormalizeStage(st.name))){
                var test=string.IsNullOrEmpty(g.variant);
                string mode=test?(names.Length==1?st.kind:"版本待核"):g.variant;
                string key=v.key+"-"+Array.IndexOf(v.fights,g);
                yield return new(key,v.pool,v.player,mode,g.roster,v.difficulty,null,v,g,SL.Overlap(group,g.roster),mode==st.kind);
            }
        }
    }
    // A whole-run result never certifies a particular battle. Retain the
    // stopped attempts for learning the retreat and recovery conditions.
    static int StudyOrder(StorySource c)=>c.Fight?.Interrupted==true?3:c.Clip?.outcome switch{
        "片段未到结尾"=>2,"仅核到满计数"=>1,_=>0
    };
    static string StoryFit(StorySource c)=>(c.Fight?.Interrupted==true?c.Fight.outcome+" · ":"")+c.Mode+" · "+Grade(c.Difficulty)+" · "+c.Label+" · "+c.Title+" · 重合 "+c.Shared+"/"+c.People.Length;
    static string StoryApproach(Stage st){
        string stage=st.name switch{
            "以血还血"=>"选一名干员对阵一名对手，宣告后核对实战费用。夜刀有二技能时可以贴近敌方入口朝来敌方向落地。先核目标是否适合近战。",
            "善恶同道"=>"只宣告同一组的两人。先看对手是否能阻挡，碰到幽灵一类目标优先考虑控场与清线组合。",
            "石心双子"=>"宣告两人后先看两个目标的路线。迷迭香站上方朝右，有一局能同时照顾两路。另一人留作补位，先核实射程和费用。",
            "轻舟共渡"=>"核对实际可上场的两人。至少一人能在技能未好时稳定对空，第二人覆盖交会处。等两座接近再交爆发，别把预选第三人算到场内。",
            "朝谒" or "魂灵朝谒"=>"先看左侧蓝门。领袖在场时计数可能停住，计满后也可能还有敌人。把群伤、单体爆发和治疗分开留。" ,
            "圣城"=>"先看当前阵地需要几处接敌，保留低费补位和第二轮爆发。战场改变时重新看出入口，先补治疗范围和近门一侧。",
            "授法"=>"30/31 时核对谁被莲座送进保护目标。换图只回这些人，冷却清零，费用按新手牌。先守下门，31/31 后仍可能掉耐久。",
            "不容拒绝"=>"先看 55 或 60 只，尽量清晰入场。混乱会缩短封地前的准备时间。换场前留一名能落地的干员，先保出口再补治疗和回费。" ,
            "时光凯旋"=>"按实战波次分配技能，在远端处理与近门保底之间留一人做接力。开局先核对当前断章带来的资源变化。",
            "紧急授课" or "思维矫正"=>"核对首领和额外敌人的路径。分开安排接敌与输出，远程火力和可重复部署位分担转火。",
            "叙事要约"=>"先处理上路的接敌和回费，下方留治疗范围。等左侧密集波靠近再开清群，收尾保留一轮技能。",
            "洞天福地"=>"普通和紧急的敌群不同。先布能立即接敌的先锋，连着看左侧地面和高台间的空格。快活切右路时，不要撤掉接第一轮的人。",
            "残损学院"=>"对照紧急词条，看前两波进入蓝门前还有几格。有实战在 16 到 18 只之间连掉两点，留一名应急阻挡，具体时点以本局为准。",
            "通道封锁"=>"先稳中央两个出口，地面留出阻挡，右侧高台协助中路。两次录像在 6/42 与 16/40 之后各掉一点，清场和藏品有关，别照抄漏敌时机。",
            "火力小队"=>"末段检查前排和治疗。参考局 18/22 时还有 6 耐久，到 22/22 只余 2。刚招到的主力按实际精英等级判断。",
            "现代战争法则"=>"先接靠近蓝门的右侧路线，另留能反复落地的人。同局两次紧急分别为 34、37 个目标，第二次还多带了桃金娘。",
            "神出鬼没"=>"过半后再看近门的阻挡和控制，留意缄默德克萨斯这类快活的冷却。参考局从 17 到 20 之间掉了一点耐久。",
            "巫咒同盟"=>"先看上方近战的接敌方向，再往中部补输出。若刚交完最后 3 缕开路，出战后入下一格前先核余额。",
            "坏邻居"=>"先落低费高台，再接前排与治疗。紧急可在开战前使用灵感减负。梅和医疗阿米娅的攻击范围要能接到敌人。",
            "计划耕种"=>"左侧下方先接敌，高台再往中路补，留一名干员周转到右上方。纵移减负后若仍混乱，核对先锋和主力的落地费。",
            "假想对冲"=>"先留人守住左口，再压下方待命的恶咒者。上排有人过来时，确认门前的干员还在。别只盯着剩余费用。",
            "建制"=>"入场前先看是否混乱。前排缺治疗时优先处理左侧接敌，第二路预留低费阻挡。近战位移后重新检查原来的路线。",
            "飞越大水坑"=>"核对左右两侧的压力和同时部署数。召唤物填短缺时也要留出治疗与远程落点。",
            _=>st.kind=="紧急"?"先读紧急附加条件。用低费接首波，稳住近门路线后再开群伤，核对地形能否覆盖支路。":
                "先核对出入口和起始费用，再分配先锋、阻挡和治疗。没有同关实战时，按队伍职责作为备战参考。"
        };
        if(st.kind=="莲座")stage="额外有托生莲座，先保留可对空的输出窗口。"+stage;
        return stage;
    }
    static string StoryScore(SL.RunVideo v)=>v.status+(v.gameScore.HasValue?$"　局内 {v.gameScore}":"")+
        (v.eventScore.HasValue?$"　赛事 {v.eventScore}":"");
    static string StoryRoster(SL.Clip c)=>string.Join("　",c.team.Select(p=>p.name+
        (p.number>0?" S"+p.number+" "+p.move:"")+(string.IsNullOrWhiteSpace(p.module)?"":" · "+p.module)));
    static string StoryBoost(Run r,SarkazEffects eff){
        var meter=r.Map?.MindMap?.Meter??default;
        bool over=meter.Status is "混乱" or "阻滞";
        string effects=eff.DeployExtra>0?$"已登记的部署费用加成 +{eff.DeployExtra}。":"";
        if(!meter.Complete)return effects+"构想或负荷未读全，开局费用和混乱惩罚按实际画面核对。";
        if(over){
            if(meter.Status=="阻滞")effects+="先在路线页核算减负或纵移。";
            effects+=eff.ConfusionExtra is int extra?$"若入场仍混乱，部署费另加 {extra}。":"难度未知，请核对混乱惩罚。";
            if(r.Difficulty>=18)effects+="混乱时攻击力与技力自然回复速度各降低 20%。";
        }
        return meter.Label+"　"+effects;
    }
    static string EntryStrike(SarkazEffects e,bool example){
        bool hit=e.Has("“碎片大厦的回忆”"),amplify=e.Has("“文明的存续”");
        string text=hit&&amplify?"已登记双藏品。敌人进点时，5000 全场真伤提高 150%，为 12500。":
            hit?"已登记碎片大厦的回忆。敌人进点时全场 5000 真伤，尚未登记文明的存续。":
            example?"录像中的 12500 依赖碎片大厦的回忆和文明的存续。"+
                (amplify?"仅有后者不会触发。":"本局没有登记触发组合。"):"";
        return text==""?"":text+"不建议主动漏敌。";
    }
    static string EndCaution(SarkazRun state){
        int? left=state.Durability(state.Life);
        return left.HasValue?left<=5?$"登记耐久 {left}，承受不了一次扣 5。优先截住领袖，转场前清理即将封地的列。":
            $"登记耐久 {left}，一次少 5 会余 {left-5}。前两场结束前留低费开局。":
            "请分别核对生命和护盾。领袖进点或特定目标被封地清除可扣 5，不保证每场发生。";
    }
    UIElement StoryFinale(bool game,SarkazEffects e){
        var view=V(StoryStrip("换场前查耐久",EndCaution(Story),Amber),
            WrapText("一场　博卓卡斯替。二场　特雷西斯。领袖离场会加速封地，从左到右看残敌和昔日道标。",12,Ink,M(0,5)),
            WrapText("三场　凯尔希、菈玛莲、歌利亚。给出口一侧留位。两局同到 49/55，一局丢 5，一局没丢。先看剩下谁和位置。",12,Ink,M(0,4)));
        if(e.Has("终结的实相"))view.Children.Add(WrapText("实相　第一场另防奎隆和莲座，第二场加曼弗雷德、副炮和乌萨斯平民。",13,Amber,M(0,3)));
        view.Children.Add(Choices(Pill("核对生命与护盾",()=>StoryGo(game,1),false,true,28,6),
            StoryStamp("封地 −1","https://www.bilibili.com/video/BV1fVikBgEJm/?p=6",10320.5,"第一场 23/55，耐久 21 到 20"),
            StoryStamp("同为 49/55 · 保住耐久","https://www.bilibili.com/video/BV1fVikBgEJm/?p=1",34115,"同一个敌数，另一次耐久 12 保持到结束"),
            StoryStamp("第三场 −5","https://www.bilibili.com/video/BV1fVikBgEJm/?p=6",10676.5,"49/55 耐久 20 到 15，未锁定具体对象"),
            StoryStamp("45/60 连掉 8","https://www.bilibili.com/video/BV1FQjtzgE88/?p=3",8444.5,"先扣 5，接着又扣 3 次各 1。没有统一的触发敌数。")));
        return view;
    }
    UIElement StoryLineup(bool game,SC.Plan p){
        var st=p.Target;
        var info=SarkazData.Details.Value[st.id];
        int duel=SC.DuelSlots(st);
        string limits=duel>0?$"宣告 {duel} 人　初始 {info.cost} 费":$"基础部署上限 {info.baseLimit}　初始 {info.cost} 费";
        int cap=ActiveLimit(st);
        var limitsText=new[]{"实际上限待核"}.Concat(Enumerable.Range(1,15).Select(x=>"实战上限 "+x)).ToArray();
        var choose=Pick(limitsText[cap],limitsText,i=>StorySave(game,r=>{r.DeploymentLimit=i;r.Sarkaz!.LimitAt=i>0?LimitStamp(r,st):"";}),132);
        choose.IsEnabled=!run.Done;
        var box=V(Pair(T(StoryStageTitle(st),17,Ink,true),Pill("关卡资料",()=>Tomimi(st),false,true,28,7)),
            WrapText(limits+(duel>0?"　对手可重选一次":"　表内 "+st.Quantity),12,Sub,M(0,3,0,5)),
            WrapText(StoryBoost(run,StoryEnv),12,Amber,M(0,2,0,6)),
            StoryStrip("开战前",StoryApproach(st)),Gap(6));
        if(duel==0)box.Children.Add(StoryFirstMoves(game,p,cap,choose));
        if(st.name is "朝谒" or "魂灵朝谒")box.Children.Add(StoryRoyal(game,p));
        if(st.name=="授法")box.Children.Add(Choices(StoryStamp("小唯 · 31/31 后掉 2","https://www.bilibili.com/video/BV18cKsznEWj/?p=1",12865,"第二张地图，下门有敌人接近，12879 秒再点寻澜，完成时耐久 24")));
        if(st.name=="石心双子")box.Children.Add(Choices(StoryStamp("小唯 · 上下两座高台","https://www.bilibili.com/video/BV18cKsznEWj/?p=1",8912,"迷迭香先上方朝下，逻各斯再下方朝右")));
        if(st.name=="假想对冲")box.Children.Add(StoryCrossing(game,p));
        if(st.name=="轻舟共渡")box.Children.Add(StoryBoat(p));
        if(st.name=="善恶同道")box.Children.Add(StoryGate(p));
        bool tunnel=st.name=="通道封锁";
        if(duel==0&&EntryStrike(StoryEnv,tunnel) is {Length:>0} hit){
            box.Children.Add(WrapText(hit,12,Amber,M(0,4,0,4)));
            if(tunnel){
                const string url="https://www.bilibili.com/video/BV1FQjtzgE88/?p=3";
                box.Children.Add(Choices(StoryStamp("背包",url,4140,"两件藏品"),
                    StoryStamp("五层",url,4516,"16/40 到 19/40"),StoryStamp("断章",url,5008,"6/42 到 9/42")));
            }
        }
        if(st.name=="不容拒绝")box.Children.Add(StoryFinale(game,StoryEnv));
        if(st.note!=""&&!st.note.Contains("莲座"))box.Children.Add(WrapText(st.note,12,Amber,M(0,3,0,6)));
        var foes=st.enemies.GroupBy(x=>x.name).Select(g=>g.First()).Take(7);
        box.Children.Add(WrapText("关注  "+string.Join("、",foes.Select(t=>t.name)),12,Sub,M(0,0,0,6)));
        if(duel>0)box.Children.Add(WrapText("只列本局可用的宣告人选。已选中的干员才能出战，附属召唤物不占宣告人数。",12,Sub));
        if(st.name=="轻舟共渡"&&p.Picks.Length>0&&!p.Picks.Any(SC.AirLead))
            box.Children.Add(WrapText("这组缺常态对空，先核对技能首次启动和空窗。",13,Amber));
        if(Story.Away.Count>0)box.Children.Add(WrapText("暂离未计入　"+string.Join("、",Story.Away),12,Amber));
        box.Children.Add(WrapText(StoryNeed(p),14,Mint,M(0,9,0,1)));
        if(p.Picks.Length==0){
            box.Children.Add(WrapText("先登记这局招到的人和精英等级，再按实际技能找缺口。",13,Ink,M(0,6,0,3)));
            box.Children.Add(Pill("登记队伍",()=>StoryGo(game,2),true,true));
        }else{
            if(p.Picks.Any(x=>x.Uncertain))box.Children.Add(WrapText("带「待核」的干员按最高精一试算，请先确认练度。",12,Amber,M(0,4)));
            if(duel==0&&cap>0&&p.Picks.Length>cap)
                box.Children.Add(WrapText("名单超过同时部署数，按职责替换上场，召唤物另查部署限制。",12,Amber));
            foreach(var item in p.Picks.OrderBy(x=>Array.FindIndex(p.Needs,n=>x.Roles.Contains(n.Role)) is int z&&z>=0?z:100)){
                var labels=string.Join(" · ",item.Roles);
                var block=CoachStrip(V(Pair(T(item.Person.name+(item.Uncertain?" · 待核":""),14,Ink,true),
                        T(labels,12,Mint)),WrapText(item.Label+"　"+item.Tip,12,Sub,M(0,2))),false);
                box.Children.Add(block);
            }
        }
        return box;
    }
    static double StoryBeat(SL.Scene g,string note,int i){
        foreach(System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(note,@"(?<![\d/.])\d{2,5}(?:\.\d+)?(?![\d/.])")){
            if(double.TryParse(m.Value,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var t)&&
                g.checks.Any(v=>Math.Abs(t-v)<.1))return t;
        }
        return g.checks[Math.Min(g.checks.Length-1,i*g.checks.Length/Math.Max(1,g.notes.Length))];
    }
    UIElement StoryReplay(bool game,StorySource c,HashSet<string> names){
        var diff=c.People.Where(n=>!names.Contains(BG.Canon(n))).ToArray();
        var present=c.People.Where(n=>names.Contains(BG.Canon(n))).ToArray();
        var wrongForm=diff.Where(n=>names.Any(u=>SL.Id(u)==SL.Id(n))).ToArray();
        var page=V(WrapText(c.Title+"　"+c.Label+" · "+Grade(c.Difficulty)+" · "+c.Mode,15,Ink,M(0,3,0,5)));
        if(!c.Exact)page.Children.Add(WrapText("同名参考，版本与附加条件需另核。",13,Amber));
        if(names.Count>0){
            page.Children.Add(WrapText("阵容重合  "+(present.Length==0?"无":string.Join("、",present)),13,Mint,M(0,3,0,2)));
            if(wrongForm.Length>0)page.Children.Add(WrapText("同一干员需切换形态  "+string.Join("、",wrongForm),12,Amber));
            if(diff.Length>wrongForm.Length)page.Children.Add(WrapText("本次名单外  "+string.Join("、",diff.Except(wrongForm)),12,Sub,M(0,1,0,6)));
        }
        if(c.Clip is SL.Clip clip){
            page.Children.Add(WrapText(StoryRoster(clip),13,Ink,M(0,4)));
            var blocked=clip.team.Where(m=>names.Contains(BG.Canon(m.name))&&
                (BG.Rank(run,BG.Canon(m.name))<m.phase||!BG.Members(run).Contains(BG.Canon(m.name)))).ToArray();
            if(blocked.Length>0)page.Children.Add(WrapText("形态或练度待核  "+string.Join("、",blocked.Select(m=>m.name+" S"+m.number)),12,Amber));
            page.Children.Add(StoryStrip("无藏参考 · "+clip.outcome,clip.take));
            page.Children.Add(WrapText((clip.simulated?"演练　":"")+(clip.historical?"历史版本　":"")+
                clip.context+"　"+clip.limit,12,Amber,M(0,7)));
            foreach(var point in clip.points)
                page.Children.Add(StyleKit.Left(MarginOf(StoryStamp("",clip.url,point.t,clip.publisher+" · "+clip.stage),M(0,1,6,3)),
                    WrapText(point.note,13,Ink,M(0,4,0,5))));
        }else if(c.Film is SL.RunVideo p&&c.Fight is SL.Scene g){
            page.Children.Add(WrapText(p.band+"　"+StoryScore(p)+"　"+p.date,12,Sub,M(0,4)));
            if(p.restrictions!="")page.Children.Add(WrapText(p.restrictions,12,Amber,M(0,2,0,6)));
            if(g.Interrupted)page.Children.Add(StoryStrip("本场 · "+g.outcome,"只复盘行动和退路。整局得分不能说明这场打赢，也不保证你的局可以继续。",Amber));
            page.Children.Add(StoryStrip(g.Interrupted?"风险与退路":"这局能借鉴的部分",g.advice));
            page.Children.Add(Pair(T("录像出战  "+g.roster.Length+" 人",13,Ink,true),StoryStamp("核对",p.url,g.squadAt,p.title)));
            page.Children.Add(WrapText(string.Join("、",g.roster),13,Sub,M(0,2,0,8)));
            for(int i=0;i<g.notes.Length;i++){
                string note=g.notes[i];
                var t=StoryBeat(g,note,i);
                page.Children.Add(StyleKit.Left(MarginOf(StoryStamp("",p.url,t,p.title),M(0,1,6,3)),WrapText(note,13,Ink,M(0,4,0,5))));
            }
            if(p.draft!="")page.Children.Add(StoryStrip("从开局到这场",p.draft,Sub));
            page.Children.Add(Pill("查整局抓位与路线",()=>{storyFilm=p.key;storySearch="";storyCatalog=true;StoryGo(game,5);},false,true));
        }
        return page;
    }
    UIElement StoryFight(bool game){
        bool team=coachTeam&&run.Team.Count>0;
        var p=StoryPlan(team);
        var names=SC.Ready(run,team).Select(BG.Canon).ToHashSet();
        var controls=H(Pill($"已招 {BG.Members(run).Length}",()=>{coachTeam=false;RedrawStory(game);},!team,true,30,8));
        if(run.Team.Count>0)controls.Children.Add(Pill("编队 "+run.Team.Count,()=>{coachTeam=true;RedrawStory(game);},team,true,30,9));
        controls.Children.Add(Pill("改名单",()=>StoryGo(game,2),false,true,30,7));
        controls.Children.Add(Pill("看抓位",()=>StoryGo(game,3),false,true,30,7));
        var header=V(Pair(StoryTarget(game,p.Target),controls),Gap(8));
        var sources=Matches(p.Target,names).OrderBy(c=>c.Fight?.Interrupted==true).ThenByDescending(c=>c.Exact)
            .ThenBy(StudyOrder).ThenByDescending(c=>c.Difficulty==run.Difficulty)
            .ThenByDescending(c=>SL.Coverage(c.Shared,c.People.Length))
            .ThenByDescending(c=>c.Shared).ThenBy(c=>c.People.Length).ThenBy(c=>c.Title,StringComparer.Ordinal).ToArray();
        var details=V();
        var collection=V();
        if(sources.Length>0){
            int i=Math.Max(0,Array.FindIndex(sources,s=>s.Id==storyCase));
            var sel=sources[i];
            void Go(int k){storyCase=sources[(k+sources.Length)%sources.Length].Id;RedrawStory(game);}
            var title=$"{i+1}/{sources.Length}　{sel.Label}";
            var selector=Pick(title,sources.Select((x,n)=>(n+1)+"  "+StoryFit(x)),Go,198);
            selector.ToolTip=StoryFit(sel);
            collection.Children.Add(Pair(selector,H(Pill("上条",()=>Go(i-1),false,true,29,6),Pill("下条",()=>Go(i+1),false,true,29,6))));
            details.Children.Add(StoryReplay(game,sel,names));
        }else details.Children.Add(StoryStrip("暂无同关逐段复盘","保留本局职责分析。可从关卡资料核对地图、敌人路线与出场顺序。",Sub));
        var indexes=SL.Clips.Value.GroupBy(x=>x.id).Select(g=>(stage:SarkazData.Stages.Value.First(s=>s.id==g.Key),first:g.First(),count:g.Count())).ToArray();
        details.Children.Add(Gap(9));
        details.Children.Add(Pick($"影语集 · 全部 {SL.Clips.Value.Length} 条",indexes.Select(k=>StoryStageTitle(k.stage)+"  × "+k.count),
            i=>{var x=indexes[i];storyGoal=x.stage.id;storyCase=$"clip-{x.first.bv}-{x.first.part}-{x.first.id}";RedrawStory(game);},214));
        string tag=$"{run.Id}-{p.Target.id}-{team}";
        string active=sources.Any(t=>t.Id==storyCase)?storyCase:sources.FirstOrDefault()?.Id??"";
        return Area(header,Split(StoryScroll(game,"plan",tag,StoryLineup(game,p)),
            Area(collection,StoryScroll(game,"review",tag+active,details)),372));
    }
}
