using static Tide.V2;
using BG=Tide.BossGuide;
using I=Tide.IceIntel;
namespace Tide;

public sealed partial class Shell {
    static string IceText(double x)=>x.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture);
    static string AirNote(bool? ground,bool? air)=>ground!=true?"":air is true?"地面与空中":air is false?"主目标不对空":"可选地面";
    static string SkillDetail(I.Skill q){
        var a=new List<string>();
        if(q.phase>0)a.Add($"阶段 {q.phase}");
        if(q.damage!=null)a.Add(q.damage);
        if(q.radius.HasValue)a.Add(IceText(q.radius.Value)+" 格");
        if(q.duration>0)a.Add("持续 "+IceText(q.duration.Value)+" 秒");
        if(q.period>0)a.Add("间隔 "+IceText(q.period.Value)+" 秒");
        if(q.priority!=null)a.Add(q.priority);
        if(AirNote(q.ground,q.air)!="")a.Add(AirNote(q.ground,q.air));
        return string.Join("   /   ",a);
    }
    static string Special(I.Foe p){
        var s=new List<string>{p.move.style};
        if(!p.Immobile&&!p.Blink)s.Add("移速 "+IceText(p.local.speed));
        if(p.blockCost==0)s.Add("无法阻挡");
        else if(p.blockCost>1)s.Add($"占 {p.blockCost} 阻挡");
        if(p.skipCounter)s.Add("不计入歼灭");
        if(p.life>0&&!p.Blink&&!p.Immobile)s.Add("进入目标点 −"+p.life);
        return string.Join("  ·  ",s);
    }
    UIElement IceMechanics(I.StageData z,I.Foe p){
        var f=p.normal;var a=p.local;
        var box=V(WrapText(Special(p),12,Sub));
        if(f!=null){
            string hits=f.hits>1?" · "+f.hits+" 段":"";
            string speed=a.aspd!=100&&a.aspd.HasValue?$"  ·  攻速 {a.aspd:0.###}":"";
            box.Children.Add(WrapText("普攻基础间隔 "+IceText(f.period)+" 秒"+speed+hits+(f.priority==null?"":"   /   "+f.priority),12,Sub,M(0,4)));
        }
        if(p.immune?.Length>0)box.Children.Add(WrapText("免疫   "+string.Join("、",p.immune),12,Sub,M(0,4)));
        foreach(var n in p.Notes.Distinct().Where(q=>q!=I.Hint(z,p)))box.Children.Add(WrapText(n,13,Amber,M(0,6)));
        foreach(var q in p.Known){
            var row=V(WrapText(q.name+"   /   "+q.trigger,13,Mint),WrapText(q.detail,13,Ink,M(0,4)));
            if(SkillDetail(q)!="")row.Children.Add(WrapText(SkillDetail(q),12,Muted,M(0,4)));
            box.Children.Add(Boxed(row,StyleKit.Panel,0,10,M(0,7,0,0)));
        }
        if(p.Known.Length==0)box.Children.Add(WrapText("暂无核实的额外技能。未注明的索敌或对空条件保留未知。",12,Muted,M(0,7)));
        return box;
    }
    UIElement IceStats(I.StageData z,I.Foe p){
        int current=z.Floor(run.Floor);
        int floor=current>0?current:z.open.Length==1?z.open[0]:0;
        int n=run.Difficulty is >=0 and <=15?run.Difficulty:-1;
        var box=V();
        void Render(){
            box.Children.Clear();
            var levels=Enumerable.Range(0,16).Select(x=>"N"+x).Prepend("难度待核").ToArray();
            var floors=z.open.Select(x=>"主线 "+x+" 层").Prepend("层数待核").ToArray();
            var controls=new WrapPanel();
            controls.Children.Add(MarginOf(Pick(levels[n+1],levels,i=>{n=i-1;Render();},105),M(0,0,6,3)));
            controls.Children.Add(Pick(floors[Array.IndexOf(z.open,floor)+1],floors,i=>{floor=i==0?0:z.open[i-1];Render();},120));
            box.Children.Add(controls);
            var t=I.Growth(n,floor);
            box.Children.Add(WrapText(t.HasValue?$"逐层攻击与生命   × {t:0.####}    /   每层 +{I.All.grades[n]}%":"选好难度和主线层数后可查看逐层倍率。",15,Mint,M(0,5)));
            box.Children.Add(WrapText("只试算逐层成长。第一层计入，深埋迷境沿用进入前的层数。切换这里不会修改本局。",12,Sub,M(0,4)));
            var l=p.local;var b=p.baseStats;
            string Row(string label,double v,double actual,bool growth=false){
                string local=Math.Abs(actual-v)>.0001?"  →  "+IceText(actual):"";
                return label+"   "+IceText(v)+local+(growth&&t.HasValue?"  ×  "+t.Value.ToString("0.####")+"  ≈  "+(actual*t).Value.ToString("0.#"):"");
            }
            box.Children.Add(Above("关内基础   →   词条后   ×   逐层成长"));
            box.Children.Add(WrapText(Row("生命",b.hp,l.hp,true)+"\n"+Row("攻击",b.atk,l.atk,true)+"\n"+Row("防御",b.defense,l.defense)+"      "+Row("法抗",b.resistance,l.resistance),14,Ink,M(0,4)));
            if(p.local.radius!=null&&p.baseStats.radius!=null)box.Children.Add(WrapText(Row("射程",p.baseStats.radius.Value,p.local.radius.Value),13,Ink,M(0,4)));
            if(!p.Blink&&!p.Immobile)box.Children.Add(WrapText(Row("移速",b.speed,l.speed)+"      "+Row("重量",b.weight,l.weight),13,Ink,M(0,4)));
            var bonus=I.Modifiers(n,p);
            if(bonus.Length>0){
                box.Children.Add(Above("累计难度条件  /  另计"));
                box.Children.Add(WrapText(string.Join("  ·  ",bonus),13,Sub,M(0,3)));
            }
            if(z.bonus!=null)box.Children.Add(WrapText(z.bonus,13,Amber,M(0,6)));
            box.Children.Add(WrapText("未叠加累计难度、藏品、特殊环境或阶段变化。实际部署位和敌方状态以场上为准。",12,Muted,M(0,7)));
        }
        Render();return box;
    }
    static TextBlock Above(string title)=>T(title,13,Mint,true,M(0,10,0,2));
    UIElement IceSchedule(I.StageData z,I.Foe p){
        var container=V();int index=0;
        var list=p.schedule.OrderBy(g=>g.Optional).ThenBy(g=>g.Extra).ThenBy(g=>g.wave).ThenBy(g=>g.fromWave).ThenBy(g=>g.fragment).ToArray();
        void Build(){
            container.Children.Clear();
            var q=list[index];var graph=new IceRouteView(z,p,q);
            var r=graph.Route;
            var select=Pick(q.Head,list.Select((x,k)=>(k+1)+"   "+x.Head+"  /  "+x.Scope),i=>{index=i;Build();});
            select.HorizontalAlignment=HorizontalAlignment.Left;
            var step=T("",12,Ink);var prompt=WrapText("",12,Sub);var actions=new WrapPanel();
            Button prev=null!,next=null!;
            prev=Pill("上一步",()=>Show(graph.Position-1),false,true,27,8);
            next=Pill("下一步",()=>Show(graph.Position+1),false,true,27,8);
            var reset=Pill("回到入口",()=>Show(-1),false,true,27,8);
            void Show(int cursor){
                graph.Seek(cursor);prev.IsEnabled=graph.Position>=0;next.IsEnabled=graph.Position+1<r.Steps.Length;
                step.Text=$"{graph.Position+1} / {r.Steps.Length}    {graph.Status}";
                if(graph.Position>=0&&r.Steps[graph.Position].cmd!="DISAPPEAR")step.Text+="    ·    "+I.Coord(graph.Location);
                if(graph.Position>=0&&r.Steps[graph.Position].cmd is "MOVE" or "APPEAR_AT_POS")step.Text=$"{graph.Position+1} / {r.Steps.Length}    {graph.Status}";
                prompt.Text=graph.Position>=0&&r.Steps[graph.Position].time>=600?"长等待是脚本参数，留意关卡阶段。":graph.Jump?"图中显示相邻指令。移动点或等待不能换算为实际落地时刻。":
                    (r.Offset?"实线位置含固定偏移，随机范围取中心。":"")+"从左下角 A1 起，字母为行，数字为列。";
            }
            container.Children.Add(Pair(select,T(q.Scope+(list.Length==1?"":"  "+(index+1)+"/"+list.Length),12,q.Optional?Amber:Mint)));
            container.Children.Add(WrapText(q.Timing,12,Sub,M(0,5,0,5)));
            container.Children.Add(graph);
            container.Children.Add(WrapText(graph.StyleText+"   /   浅色高台 · 红入口 · 蓝保护点 · 叉为禁放",12,Sub,M(0,3)));
            if(r.Steps.Length>0&&!p.Immobile){
                foreach(var b in new[]{prev,next,reset})actions.Children.Add(b);
                if(r.Waits>0)actions.Children.Add(Pill("跳到等待",()=>Show(graph.NextWait()),true,true,27,8));
                var inspect=Pick("第几步",r.Steps.Select((op,i)=>(i+1)+"   "+I.Describe(op)),i=>Show(i),86);
                actions.Children.Add(inspect);container.Children.Add(MarginOf(actions,M(0,7,0,2)));container.Children.Add(step);
            }
            Show(-1);container.Children.Add(prompt);
            if(graph.Clock.Giant)container.Children.Add(WrapText(graph.Clock.BodyHint,13,Amber,M(0,4)));
            if(p.Immobile&&r.Waits>0)container.Children.Add(WrapText($"原始等待 {r.Steps.FirstOrDefault(x=>x.cmd.StartsWith("WAIT"))?.time:g} 秒。超时看技能条件。",12,Amber,M(0,4)));
            if(q.Optional)container.Children.Add(WrapText("可选出场。随机组按波和片段分别选择，同包指令一起看，不能把所有分支相加。",12,Amber,M(0,3)));
            container.Children.Add(WrapText($"路线含 {r.Waits} 个等待，{r.Transfers} 次再出现。参考脚本时序，不含实战转波、阻挡和技能位移。",12,Muted,M(0,3)));
        }
        Build();return container;
    }
    static string[] IceRisks(I.StageData z,I.Foe p){
        if(z.id==I.Sentinel){
            if(p.Air)return new[]{"对空","续航","抗法"};
            if(p.id.StartsWith("enemy_1175_"))return new[]{"反隐","前排","抗法"};
            return new[]{"爆发","抗法","对空","反隐"};
        }
        if(z.id==I.Hollow){
            if(p.Air)return new[]{"对空","续航","救场"};
            if(p.rank=="BOSS")return new[]{"截冲","爆发","法伤","对空"};
            return new[]{"法伤","清线","对空"};
        }
        if(z.id==I.Wood){
            if(p.Air)return new[]{"对空","解冻"};
            if(p.rank=="BOSS")return new[]{"截冲","爆发","解冻"};
            return new[]{"清线","解冻","续航"};
        }
        return p.CanFly?new[]{"对空","续航"}:new[]{"前排","清线","续航"};
    }
    static UIElement SandDefense(I.StageData z){
        var box=V(WrapText("末段两位首领从两边逼近上方 G7。尽量让两侧血量一起下降。先退场一方后，另一方会强化，末段另留一轮输出。",13,Ink));
        var kings=z.Main.Where(v=>v.rank=="BOSS").ToArray();
        if(z.id is not (I.Sand or I.Eternal)||kings.Length!=2||kings.Any(v=>v.life!=30||v.min!=1||v.max!=1||v.disputed))return box;
        int loss=kings[0].life;
        if(z.id==I.Eternal)
            box.Children.Add(WrapText("迈入永恒还要处理持盾精锐骑士、无胄盟和提亚卡乌冠军。先核左右清线，再排双王的第二轮爆发。",12,Mint,M(0,6)));
        var counts=IceTotals.Solve(z,false);
        string result=!counts.Conflict&&!counts.Flags&&counts.Main.Length==1?$"{counts.Main[0]}/{counts.Main[0]}":"计数已满";
        box.Children.Add(WrapText($"末段脚本   G6 左侧、G8 右侧各等 10 秒。单个首领进点扣 {loss}。{result} 也可能漏掉首领。",13,Amber,M(0,7)));
        var value=Input("","按战斗顶栏填写，未知留空");
        value.Name="CurrentDefense";value.Width=69;value.Height=value.MinHeight=28;value.Padding=M(6,2);
        var line=WrapText("",12,Sub);
        void Show(){
            var n=IceShop.Read(value.Text);
            if(n is not (>=1 and <=9999)){
                bool blank=string.IsNullOrWhiteSpace(value.Text);
                value.BorderBrush=C(blank?Line:Red);line.Foreground=C(Sub);
                line.Text=blank?"仅试算一次进点。先确认当前耐久与蓝箱位置。":"按顶栏填写正整数，不能用累计损失。";
                return;
            }
            value.BorderBrush=C(Line);
            line.Foreground=C(n>loss?Ink:Amber);
            line.Text=n>loss?$"漏一位后仅余 {n-loss}。再核小怪和后续进点。":$"单次就会扣尽当前耐久。留住最后一轮输出。";
        }
        value.TextChanged+=(_,_)=>Show();Show();
        box.Children.Add(MarginOf(StyleKit.Left(MarginOf(V(T("当前耐久",11,Sub),value),M(0,0,9)),line),M(0,8)));
        box.Children.Add(WrapText("按基础目标价值试算。未计护盾、藏品和其他同时进点。换路线或页面会清空。",11,Muted,M(0,6)));
        return box;
    }
    UIElement IceSquad(I.StageData z,I.Foe p,bool game,BG.Plan? current,Action<IceContact.Choice>? pose=null){
        var box=V();
        var exact=BG.Routes.FirstOrDefault(q=>q.id==z.id);
        if(z.id==I.Wood)box.Children.Add(WrapText("木裂从左上拐向下方再折回上路。前段输出与后段接力分开，治疗避开冰虫爆点。左侧飞行入口出现寒霜时别让它飞到主阵。",13,Ink));
        else if(z.id==I.Sentinel)box.Children.Add(WrapText("先看右侧入口与中央两座保护点之间的拦截位。两边各保留能清杂的技能，先确认苗圃，再定高台。先让主力对准停留格，技能就绪再点中央设施。",13,Ink));
        else if(z.id==I.Hollow)box.Children.Add(WrapText("先守下方入口，左路留对空，右侧留持续法伤。木裂从右向左穿过三段通道，跑过一段就检查下一段接力位。炮击标记贴到主力时，先查十字邻格。",13,Ink));
        else if(z.id is I.Sand or I.Eternal)box.Children.Add(SandDefense(z));
        else{
            if(z.Main.Any(x=>x.CanFly))box.Children.Add(WrapText("这关有飞行或可升空的敌人，检查高台射程能否覆盖空路。"));
            if(z.Main.Any(IceContact.Hidden))box.Children.Add(WrapText("隐匿敌人先看反隐范围，或让能扛住其伤害的人接敌。",13,Mint));
        }
        box.Children.Add(IceBlock(z,p,pose));
        if(exact==null){
            box.Children.Add(IceLocal(z,p,game,pose));return box;
        }
        if(!BG.Active(run)){
            box.Children.Add(WrapText("当前可查看关内威胁。N12–15 二、三结局首领另有按本局名单和券面核对的建议。",12,Muted,M(0,7)));
            return box;
        }
        var target=new BG.Target(exact.ending,exact,false);
        var plan=current?.Target.Exact?.id==z.id?current:BG.Build(run,target);
        bool team=plan.TeamOnly;
        box.Children.Add(Above((team?"当前编队":"本局已招")+"  /  "+z.name));
        if(BG.Available(run).Length==0){
            box.Children.Add(WrapText("尚未确认本局干员。在本局打法中登记本轮已招或编队后再核对。"));
            return box;
        }
        var risks=IceRisks(z,p);
        var trialed=new HashSet<string>();
        foreach(var k in risks){
            var need=plan.Needs.FirstOrDefault(n=>n.Key==k);if(need==null)continue;
            var valid=IceContact.Sources(run,plan,k);
            var names=valid.Take(3).Select(a=>a.Short);
            string group=valid.Length==0?(plan.Cover(k)>0?"技能待核":"待补"):valid.All(a=>BG.Light(plan.Selected[a.Name],k))?"仅过渡":"可用";
            box.Children.Add(WrapText(k+"   /   "+group+"   "+string.Join("、",names),13,group=="可用"?Mint:Amber,M(0,7)));
            box.Children.Add(WrapText(need.Advice,12,Sub,M(0,3)));
            if(pose!=null){
                var options=valid.Where(a=>!trialed.Contains(a.Name)).Take(2).ToArray();
                foreach(var a in options)trialed.Add(a.Name);
                if(options.Length>0)box.Children.Add(ContactChoices(options,pose));
            }
        }
        if(plan.Unknown>0||plan.Unrated.Length>0)box.Children.Add(WrapText($"精英阶段待核 {plan.Unknown} 人，未覆盖 {plan.Unrated.Length} 人。未确定精二时不推荐精二专属技能。",12,Muted,M(0,6)));
        var all=team?BG.Build(run,target):plan;
        var subs=risks.Where(k=>team&&all.Cover(k)>plan.Cover(k)).SelectMany(k=>IceContact.Sources(run,all,k).Where(a=>a.Reserve).Take(1).Select(a=>a.Name+" 补"+k)).Distinct().ToArray();
        if(subs.Length>0)box.Children.Add(WrapText("本局替补   "+string.Join("、",subs),13,Mint,M(0,6)));
        var offers=BG.ReadOffers(coachOffers,out var errors);
        if(offers.Length>0&&errors.Length==0&&BG.Resolve(run)?.Exact?.id==z.id&&(run.CoachTicket!=""||BG.AdvanceMode(coachOffers))&&!p.extra&&p.schedule.Any(t=>!t.Optional)){
            string job=run.CoachTicket;
            var picks=BG.RankTicket(run,all,job,Math.Clamp(run.CoachPrice,0,2),offers,TacticTrainer.Load(db));
            var one=picks.FirstOrDefault(x=>x.Score>0&&x.Lost.Length==0&&x.Enough&&(x.PriceSet||x.Temporary||x.AdvanceOnly)&&
                (!x.Promote||BG.Rank(run,x.Person.name)==1)&&x.Gains.Any(g=>risks.Any(k=>g.StartsWith("补"+k)||g.StartsWith("加强"+k))));
            box.Children.Add(WrapText(one==null?"当前已录券面未确认有能负担且能补这些缺口的选择。":
                "本券可看   "+one.Action+" "+one.Person.name+"  "+one.Skill.Short+"   /   "+one.Pay+"   /   "+one.Why,13,Amber,M(0,7)));
        }else box.Children.Add(WrapText("先在本局打法核对目标、希望和实际券面，再比较下一张券。",12,Sub,M(0,6)));
        if(game&&BG.Resolve(run)?.Exact?.id==z.id)box.Children.Add(MarginOf(Pill("核对下一张券  ›",()=>OpenCoach(true,2),true,true),M(0,7)));
        return box;
    }
    UIElement IntelCard(I.StageData z,bool game=false,BG.Plan? current=null,int first=0,I.Foe? initial=null){
        var box=V();I.Foe p=initial??z.Primary;int tab=first;
        void Render(){
            box.Children.Clear();
            string Label(I.Foe a)=>a.name+"   "+a.Count;
            var name=Pick(Label(p),z.entries.Select(Label),i=>{p=z.entries[i];Render();});
            var faces=StyleKit.Left(MarginOf(Picture(p.id,p.name,33),M(0,0,8)),name);
            var link=Pill("PRTS  ↗",()=>Link("https://prts.wiki/w/"+Uri.EscapeDataString(p.@ref??p.name)),false,true,28,8);
            box.Children.Add(Pair(faces,link));
            var tabs=new WrapPanel();var labels=new[]{"机制","波次路线","难度数值","本局对策"};
            for(int i=0;i<labels.Length;i++){int k=i;tabs.Children.Add(Chip(labels[k],tab==k,()=>{tab=k;Render();}));}
            box.Children.Add(WrapText(p.Role+"   /   "+p.Basic,13,Sub,M(0,7)));
            box.Children.Add(WrapText(I.Hint(z,p),14,Ink,M(0,6)));
            box.Children.Add(MarginOf(tabs,M(0,10,0,2)));
            box.Children.Add(tab switch{1=>IceSchedule(z,p),2=>IceStats(z,p),3=>IceSquad(z,p,game,current),_=>IceMechanics(z,p)});
            foreach(var s in z.warnings??Array.Empty<string>())box.Children.Add(WrapText(s,12,Amber,M(0,4)));
            string from=p.source=="local"?"关内独立配置":p.source=="override"?"国服关内覆写":"国服基础表";
            box.Children.Add(WrapText(from+"  ·  敌人等级 "+p.level+"  ·  PRTS 修订 "+p.revision,11,Muted,M(0,8)));
        }
        Render();return Boxed(box,Bg,0,12,M(0,4,0,12));
    }
    UIElement IntelCoach(I.StageData z,bool game,BG.Plan? plan){
        var body=new Border();bool open=false;Button? show=null;
        show=Pill("展开路线  ›",()=>{
            open=!open;
            body.Child=open?IntelCard(z,game,plan,1):null;
            if(show?.Content is TextBlock label)label.Text=open?"收起路线":"展开路线  ›";
        },false,true,27,8);
        return CoachStrip(V(Pair(CoachLabel("敌情  /  "+z.name,Mint,15),show),WrapText(I.Hint(z,z.Primary),13,Ink,M(0,5)),body),true);
    }
}

