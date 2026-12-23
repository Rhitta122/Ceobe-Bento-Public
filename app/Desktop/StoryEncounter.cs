using static Tide.V2;
using SC=Tide.StoryCoach;
namespace Tide;

// Price and reachability are still decided by SarkazTravel. The following
// is a conservative comparison of only the stages the player has confirmed.
// It never writes a clearance, a loss or a label into the learning history.
internal sealed record StoryEncounter(SC.Plan Plan,SC.Play? Guard,SC.Play? Sweep,SC.Play? Spare)
{
    public static bool Matches(Spot node,string id){
        int k=SarkazData.Key(node.type);
        return k is 1 or 2&&SarkazData.Stages.Value.Any(s=>s.id==id&&s.kind==(k==2?"紧急":"普通"));
    }
    public static Stage? At(Board board,int i){
        if(board.MindMap is not SarkazMap m||!m.ConfirmedBattles.TryGetValue(i,out string? id)||
           i<0||i>=board.nodes.Count||m.Unclear.Contains(i)||!Matches(board.nodes[i],id))return null;
        return SarkazData.Stages.Value.First(st=>st.id==id);
    }
    internal static StoryEncounter Assess(SC.Plan p){
        // Distinct assignments for holding the exit, clearing a wave and
        // emergency cover. Prefer specialists and allow
        // an existing assignment to move when a new one needs that person.
        string[] roles={"前排","清线","补位"};
        var chosen=new SC.Play?[roles.Length];
        var byName=new Dictionary<string,int>();
        bool Fill(int role,HashSet<string> seen){
            foreach(var v in p.Picks.Where(x=>x.Roles.Contains(roles[role]))
                    .OrderBy(x=>x.Uncertain).ThenBy(x=>x.Slot==0)
                    .ThenByDescending(x=>role==2&&x.Person.branch=="executor")
                    .ThenBy(x=>x.Roles.Length)){
                string id=BossGuide.Identity(v.Person.name);
                if(!seen.Add(id))continue;
                if(byName.TryGetValue(id,out int prev)&&!Fill(prev,seen))continue;
                byName[id]=role;chosen[role]=v;return true;
            }
            return false;
        }
        for(int i=0;i<roles.Length;i++)Fill(i,new());
        return new(p,chosen[0],chosen[1],chosen[2]);
    }
    public bool Crossing=>Plan.Target.name=="假想对冲";
    public bool Emergency=>Plan.Target.kind=="紧急";
    public string Duties{
        get{
            static string Role(SC.Play? p)=>p==null?"待补":p.Person.name+
                (p.Slot>0?" "+p.Short:"")+(p.Uncertain?"（练度待核）":"");
            return $"守门　{Role(Guard)}\n清线　{Role(Sweep)}\n补位　{Role(Spare)}";
        }
    }
    public (int penalty,string tip) Advice(int? durability){
        if(!Crossing)return (0,Plan.Picks.Length==0?"先登记本局队伍":
            Plan.Missing.Length>0?"按本局名单核对"+string.Join("、",Plan.Missing.Take(3)):"核对技能启动和开局费用");
        int score=0;
        var items=new List<string>();
        // Replay examples are stress tests, not loss estimates. Unknown
        // shields, an empty roster and an unconfirmed target are not zero.
        // In one tournament run even normal cost both 1 and 12.
        // Share this observed stress case across both variants so we
        // don't imply the emergency variant is safer from a smaller sample.
        const int observed=12;
        if(!durability.HasValue)items.Add("生命或护盾待核");
        else if(durability<=observed){
            score+=4;items.Add($"耐久 {durability}，按普通场实录掉 {observed} 点试算会耗尽");
        }else items.Add($"耐久 {durability}，留人守左口");
        if(Plan.Picks.Length==0)items.Add("本局名单待核");
        else if(Guard==null||Sweep==null||Spare==null){
            score+=2;items.Add("守门、清线和补位还没法分给三人");
        }
        return (score,string.Join("，",items));
    }
}

public sealed partial class Shell
{
    UIElement StoryEncounterPicker(bool game,Board b,int i,SarkazOptions routes){
        var stage=StoryEncounter.At(b,i);
        int k=SarkazData.Key(b.nodes[i].type);
        int zone=b.floor==7?6:b.floor;
        var list=SarkazData.Stages.Value.Where(st=>st.kind==(k==2?"紧急":"普通"))
            .OrderByDescending(st=>st.floors.Contains(zone)).ThenBy(st=>st.name).ToArray();
        var selector=Pick(stage==null?"核对关名":stage.name,new[]{"关名待核"}.Concat(list.Select(st=>st.name)),j=>{
            if(run.Map!=b||run.Done){storyNote="地图已更新，请重新点选";RedrawStory(game);return;}
            var next=j>0?list[j-1]:null;
            CorrectMap(game,next==null?"已移除关名":"已核对本图 · "+next.name,(_,state)=>{
                if(next==null)state.ConfirmedBattles.Remove(i);
                else state.ConfirmedBattles[i]=next.id;
            });
        },143);
        selector.IsEnabled=!run.Done;
        selector.ToolTip="只填游戏里已经看到的关名。核对时暂停自动跟随。";
        var row=H(selector);
        var panel=V(row);
        if(stage==null){
            panel.Children.Add(WrapText("已看到关名时可指定。仅保留到下一次读图。",12,Sub,M(0,3,0,6)));
            return panel;
        }
        void Open(int tab){
            if(run.Map!=b||StoryEncounter.At(b,i)?.id!=stage.id){
                storyNote="地图已更新，请重新点选";RedrawStory(game);return;
            }
            ClearOpening();storyGoal=stage.id;storyCase=storySearch="";
            StoryGo(game,tab);
        }
        row.Children.Add(MarginOf(Pill("打法",()=>Open(4),true,true,28,7),M(6)));
        row.Children.Add(MarginOf(Pill("抓位",()=>Open(3),false,true,28,7),M(4)));
        var check=StoryEncounter.Assess(SC.Match(run,stage));
        var last=routes.Best?.Steps.LastOrDefault();
        string heading=last?.Roll!=null?"原格 · 刷新后不再套用此关":last!=null?"按到达时试算":"按当前登记";
        var result=check.Advice(Story.Durability(last==null||last.Roll!=null?Story.Life:last.Payment.Life));
        string bias=result.penalty>0&&Story.Plan=="稳健"&&last?.Roll==null?"稳健模式降低这条路的优先级。":"";
        panel.Children.Add(WrapText(heading+"　"+result.tip+"。"+bias,12,result.penalty>0?Amber:Sub,M(0,5,0,5)));
        if(check.Crossing)panel.Children.Add(WrapText(check.Duties,12,Mint,M(0,0,0,5)));
        return panel;
    }
    UIElement StoryCrossing(bool game,SC.Plan plan){
        var check=StoryEncounter.Assess(plan);
        var hint=check.Advice(Story.Durability(Story.Life));
        var body=V(StoryStrip("左口留人",check.Duties,Mint),
            WrapText(hint.tip+"。以下是实战对照，掉点数不固定。",12,Amber,M(0,4)),
            WrapText("下方恶咒者按从左到右看。待命时，最初不能移动的时间分别为 100、150、240、240 秒。暂停、倍速会改变录像时码。",12,Ink,M(0,5)),
            WrapText("前排要位移时，先看左口谁能接手。费用即使满了也要核对可用部署位和冷却。",12,Ink,M(0,4)));
        const string first="https://www.bilibili.com/video/BV1ChehzwEbY/?p=1";
        const string second="https://www.bilibili.com/video/BV1iaNrzgEVG/?p=2";
        const string third="https://www.bilibili.com/video/BV1mEMez2Eyd/?p=2";
        if(check.Emergency){
            body.Children.Add(WrapText("紧急场敌人的生命、攻击和防御为基础值的 125%。凉笙づ有一次在 28/31 时还剩 7 点，最后三名连续进点。",12,Ink,M(0,5)));
            body.Children.Add(Choices(
                StoryStamp("紧急 · 14 → 3",first,5356,"0/34，后段99费，左口仍有敌人"),
                StoryStamp("紧急 · 末段掉 3",first,6698.5,"从28到31，各扣1点"),
                StoryStamp("紧急 · 9 → 8",second,4862,"伊颜轩，34个目标，结算生命1护盾7"),
                StoryStamp("普通 · 18 → 6",third,4858,"稳健模式用这次掉12点检查耐久，两种难度都提示")));
        }else{
            body.Children.Add(WrapText("E某人QAQ 同一局两次打普通，都是 32 个目标。前一次左侧有人接，少 1 点。后一次少 12 点，其中最后 3 人连续进了左下蓝门。",12,Ink,M(0,5)));
            body.Children.Add(Choices(
                StoryStamp("第一次 · 8 → 7",third,2569,"9人，有蛇屠箱、苏苏洛，左口留人"),
                StoryStamp("第二次 · 18 → 6",third,4841.5,"10人，17/32时耐久已降至9"),
                StoryStamp("末段 · 99 费",third,4986,"29/32时左下蓝门前还有三人"),
                StoryStamp("伊颜轩 · 8 → 5",second,7658,"普通，乌尔比安左侧接敌")));
        }
        body.Children.Add(Pill("核对生命与护盾",()=>StoryGo(game,1),false,true,27,6));
        return body;
    }
}
