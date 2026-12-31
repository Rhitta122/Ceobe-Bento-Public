namespace Tide;

public sealed record SarkazObjective(string Label,string Step,string Tip,int[] Targets)
{
    public static IEnumerable<SarkazObjective> For(SarkazEffects e){
        var r=e.Settings;
        bool second=e.Has("巴别塔誓言"),flower=e.Has("纯白花瓣"),deed=e.Has("无字地契");
        bool horn=e.Has("先知长角"),light=e.Has("时与光"),petal=e.Has("片瓣");
        bool key=e.Has("无终之钥");
        if(r.Second){
            if(second&&e.Zone is >=6 and <=8)yield return new("双王记","已越过五层","后续以已拿到的六层或终篇信物为准。",Array.Empty<int>());
            else if(second)yield return new("双王记","五层尾页报出名讳","全队部署费用 +3。途经离去者的庭院可看阿米娅纪念碑取十戒。"+(e.Has("滚动先祖")?" 准备魂灵朝谒。":" 准备朝谒。"),new[]{13});
            else if(flower&&deed)yield return new("双王记","去伪存真解读花瓣和地契","两件先别舍弃。取得巴别塔誓言后预留先锋和回费，五层尾页报出名讳。",new[]{12});
            else if(e.Zone is >=3 and <=8)yield return new("双王记","核对二层戴冠式","需要纯白花瓣和无字地契。若已错过，不再为二结局绕路。",Array.Empty<int>());
            else yield return new("双王记","二层找命运所指","戴冠式选两人为对方戴上冠冕，保留纯白花瓣与无字地契。",e.Zone==2?new[]{13}:Array.Empty<int>());
        }
        if(r.Third&&r.Fourth&&!horn&&!petal&&!light&&!e.Graft)
            yield return new("分歧","方盒与莲瓣互斥","拿过一个后另一个会消失。先定三或四，二和五可以另行衔接。",Array.Empty<int>());
        if(r.Third){
            if(petal||e.Graft)yield return new("天使之城","莲瓣已锁定另一条线","本局不为方盒绕路。",Array.Empty<int>());
            else if(light)yield return new("天使之城","时与光已到手","每缕思绪额外负荷 +1，重新核对背包。"+(e.Zone==9?"断章先过时光凯旋。":"六层辉光天顶迎战圣城。"),Array.Empty<int>());
            else if(horn&&e.Zone==9)yield return new("天使之城","核对断章里的命运","若是扣响异音，拿时与光，随后应对时光凯旋。断章内长角不会改刷新结果。",new[]{13});
            else if(horn)yield return new("天使之城","断章外刷新出命运","确认待诉说的真相，再另付 2 缕弥补缺陷。普通付费刷新共需 3 缕，纵移另外计。",Array.Empty<int>());
            else if(e.Zone is >=6 and <=8)yield return new("天使之城","核对六层信物","已经越过第五层。",Array.Empty<int>());
            else yield return new("天使之城","失与得选一个方盒","取得先知长角前先确认剩余刷新机会和构想。需已解锁置换现实。",new[]{4});
        }
        if(r.Fourth){
            if(horn||light)yield return new("遁入阇那","方盒已锁定另一条线","本局不为莲瓣绕路。",Array.Empty<int>());
            else if(e.Graft)yield return new("遁入阇那","阿纳萨羯磨已到手","领袖与精英生命上限 +50%，五层注意额外莲座。六层逍遥兰若准备授法。",Array.Empty<int>());
            else if(petal)yield return new("遁入阇那","狭路相逢后再付 2 缕","轻舟共渡选最难的两座托生莲座。优先双对空，至少备一名常态对空主力。胜后再选阿纳萨羯磨。",new[]{8});
            else if(e.Zone is >=6 and <=8)yield return new("遁入阇那","核对六层信物","已经越过第五层。",Array.Empty<int>());
            else yield return new("遁入阇那","失与得选一片莲瓣","会花光源石锭。建议先购物，后续战斗经验与源石锭减半。",new[]{4});
        }
        if(r.Fifth){
            if(key)yield return new("无瑕之日","无终之钥已到手","本轮末层后只剩不容拒绝。"+(e.Has("终结的实相")?"准备额外敌人与第二场副炮。":"入场前留出两次重建阵地的余地。"),Array.Empty<int>());
            else if(e.Has("绝望")||e.Has("拯救")||e.Has("停止"))yield return new("无瑕之日","不期而遇找孤注一掷","持有绝望即可铸钥。拯救再加敌攻，停止会增加终战敌人。继续解读会加大难度。",new[]{3});
            else if(e.Has("预言显像"))yield return new("无瑕之日","作战累计削减终曲合声","无法阻挡，生命会跨战斗继承。击破后确认取得绝望。",new[]{1,2});
            else yield return new("无瑕之日","不期而遇找空无前兆","选择试着接受它。已从无主的回忆拿到绝望、拯救或停止时可跳过这步。",new[]{3});
        }
    }
}

public sealed record SarkazMove(int Index,int Node,bool Vertical,SarkazAction Action,RollOffer? Roll,
    SarkazPayment Payment,double Points,string Reason)
{
    public string Caption(Board map){
        var n=map.nodes[Index];
        string via=Roll==null?"":SarkazData.Name(SarkazData.Key(n.type))+"刷成";
        string name=via+SarkazData.Name(Node);
        if(Roll==null&&StoryEncounter.At(map,Index) is Stage fight)name+=" · "+fight.name;
        string verb=Action switch{SarkazAction.Boundary=>" · 进断章",SarkazAction.Pass=>" · 放弃入章",SarkazAction.Boats=>" · 轻舟",
            SarkazAction.Truth=>" · 弥补缺陷",_=>""};
        return $"{n.col+1}列{n.row+1}行 {name}{verb}";
    }
}
public sealed record SarkazPath(double Value,SarkazMove[] Steps)
{
    public SarkazMove First=>Steps[0];
    public Mind End=>Steps[^1].Payment.After;
    public int Toll=>Steps.Sum(t=>t.Payment.Toll);
    public int Refresh=>Steps.Sum(t=>t.Payment.Refresh);
    public int Events=>Steps.Sum(t=>t.Payment.Event);
    public int Refund=>Steps.Sum(t=>t.Payment.Refund);
    public int Outlay=>Toll+Refresh+Events;
    // Credits only become available after entry. Work backwards to find
    // the minimum starting balance along this already-checked itinerary.
    public int Required(int reserve){
        int need=0;
        foreach(var step in Steps.Reverse()){
            var p=step.Payment;
            if(p.Outlay>0)need=Math.Max(need,Math.Max(0,reserve));
            need=p.Refresh+p.Toll+Math.Max(0,p.Event+need-p.Refund);
        }
        return need;
    }
    // A fee affects every subsequent movement. A future vertical only
    // becomes independently checkable when it is adjacent to the player.
    public int PendingFrom(Board board){
        var state=board.MindMap!;
        if(state.FromImage(board))for(int i=0;i<Steps.Length;i++){
            if(Steps[i].Payment.Outlay>0&&state.NeedsBalance(board)||i>0&&Steps[i].Vertical)return i;
        }
        return -1;
    }
    public string Verification(Board board,int reserve){
        var state=board.MindMap!;
        if(!state.FromImage(board))return "";
        var parts=new List<string>();
        if(state.NeedsBalance(board)&&Outlay>0){
            var n=Required(reserve);
            parts.Add(n>0?$"按识图试算，出发前核对至少 {n} 缕":"按识图试算，进格后核对返还");
        }
        if(Steps.Skip(1).Any(t=>t.Vertical))parts.Add("后续纵移到格再看价签");
        return string.Join("。",parts);
    }
    public string Account(int reserve){
        var parts=new List<string>();
        if(Toll>0)parts.Add($"纵移 {Steps.Count(t=>t.Vertical)} 次 −{Toll}");
        if(Refresh>0)parts.Add($"刷新 −{Refresh}");
        if(Refund>0)parts.Add($"到达后共 +{Refund}");
        if(Events>0)parts.Add($"事件 −{Events}");
        if(Outlay==0)parts.Add("无需构想");
        else parts.Add($"出发至少 {Required(reserve)} 缕"+(reserve>0?"（含预留）":""));
        return string.Join("，",parts)+"。";
    }
    public string Chain(Board map)=>string.Join("  →  ",Steps.Select(v=>v.Caption(map)));
}
// An unconfirmed spend never makes a route legal. Display these separately
// and wait for the next HUD observation before drawing an actionable path.
public sealed record SarkazPreparation(string[] Items,Mind Ready,SarkazMove Move,string Exchange="",bool Discard=false)
{
    public string Detail{
        get{
            string list=string.Join("、",Items.GroupBy(n=>n).Select(g=>g.Key+(g.Count()>1?"×"+g.Count():"")));
            string step=Exchange==""?"":Exchange+"。";
            if(Items.Length>0)step+=(step==""?"先":"再")+(Discard?"舍弃 ":"使用 ")+list+"。";
            return step+$"核对 {Ready.Weight}/{Ready.Capacity} 后再走。"+Move.Payment.Detail;
        }
    }
}
public sealed record SarkazOptions(SarkazPath[] Paths,string[] Warnings,SarkazObjective[] Goals)
{
    internal const string LimitNotice="分支较多，未比较全部路线。请先核对首步，必要时点选目标再算。";
    internal bool Truncated{get;init;}
    internal string WithLimit(string detail)=>!Truncated||detail==LimitNotice?detail:
        LimitNotice+(detail.Length==0?"":"\n"+detail);
    internal IEnumerable<string> OtherWarnings(string shown)=>Warnings
        .Where(w=>w!=LimitNotice&&w!=shown).Distinct().Take(2);
    public SarkazPreparation[] Prepare{get;init;}=Array.Empty<SarkazPreparation>();
    public SarkazPath? Best=>Paths.FirstOrDefault();
    public int Reserve{get;init;}
    public string Summary(Board b)=>Best is SarkazPath v?v.First.Caption(b)+"　"+v.First.Payment.Detail+
        (v.Verification(b,Reserve) is {Length:>0} hint?"。"+hint:""):
        Prepare.FirstOrDefault() is SarkazPreparation p?"调整后可选 "+p.Move.Caption(b)+"　"+p.Detail:Warnings.FirstOrDefault()??"等待定位";
}

// Search all observed forward branches and monotone vertical runs. A horizontal
// step can discard the previous column's mask because it cannot be revisited.
// Inventory and future loot are deliberately not guessed.
public static class SarkazRoute
{
    readonly record struct Position(int Here,int Seen,int Goals,bool Focus,Mind Meter,int? Hp,int Left);
    const double Discount=.9;
    internal static (int score,string note) Scout(int available)=>(
        available>=5?12:8,(available>0?"可用 "+available+" 人，派出者下层归队。":"先核实可用干员。")+"不派可选 2 希望，确认前不计。");
    static (double,string) Value(Run r,SarkazEffects env,int key,SarkazPayment pay,SarkazAction action,bool focus,bool goal,bool first,
                                  LunchCoach.Wallet wallet,int volunteers){
        var cfg=env.Settings;
        bool safe=cfg.Plan=="稳健",expand=cfg.Plan=="多战",low=(cfg.Durability(pay.Life)??pay.Life)<=3;
        double gold=wallet.Spendable is int g?Math.Clamp(g/2.5,0,12):5;
        var reason=new List<string>();
        int boost(string k)=>Math.Clamp(cfg.Boosts.GetValueOrDefault(k),0,5);
        (double points,string note)=key switch{
            1=>(expand?14:8,"获取经验与招募机会"),
            2=>(expand?19:safe?7:13,"紧急奖励较多，先估算战损"),
            3=>(10,"有事件机会，具体内容未知"),
            4=>(12,"有机会交换藏品或选结局信物"),
            5=>env.MerchantGone?(0,"坎诺特已离开，商店为空"):(6+gold+boost("BATTLE_SHOP")*.8,wallet.Reserve>0?wallet.Status+"再看商店固化等级。":"结合现有源石锭和商店固化等级"),
            6=>Scout(volunteers),
            7=>action==SarkazAction.Pass?(6,"放弃入章后拿 1 缕，留意增加的负荷"):
                (safe?14:21,"可进额外区域，入章后重新规划"),
            8=>action==SarkazAction.Boats?(13,"轻舟需稳定对空，优先双人覆盖"):(safe?6:11,"先看对决要求，核对可宣告的一人或两人"),
            9=>(8+boost("REST")+(low?6:0),"可选三项增益，没见到选项前不预支构想"),
            10=>(17,env.Has("美愿时代的留恋")?"先看可选收藏品，若全拿另备 3 缕":"可取一件免费收藏品"),
            11=>(8,"交换资源的机会"),
            12=>(7+boost("ALCHEMY")+(pay.After.Status=="混乱"?6:0),"可用两缕思绪解读、减负"),
            13=>(action==SarkazAction.Truth?15:10,"确认事件名称和目标结局"),
            14=>(10,"进入领袖战前核对费用与负荷"),
            _=>(0,"仅计算到可辨认节点")
        };
        reason.Add(note);
        if(key==6&&cfg.ScoutHope){points+=2;reason.Add("未来遐想进格 +1 希望");}
        if(key==6&&cfg.ScoutIdea)reason.Add("乱流打捞派遣归队可带回 1 缕，暂不计入");
        if(key==8)reason.Add(cfg.WarPoetry?"战争诗歌进格 +1 缕":"若已解锁战争诗歌，请在本局环境点亮");
        if(key==8&&pay.Collected.Status=="阻滞")
            reason.Add(action==SarkazAction.Boats?"进格后虽阻滞，仍可付费选花瓣":"仍可打本格交锋，下一步另算");
        if(SarkazTravel.Battle(key)&&pay.After.Status!=pay.Arrival.Status)
            reason.Add("再核对开战时的负荷");
        if(focus){points+=24;reason.Add("本局优先");}
        if(goal){points+=cfg.Plan=="追结局"||EndingRoute.Active(r)?180:36;reason.Add("符合结局步骤");}
        if(pay.Confusion){
            points-=(safe?7:3)+(low?4:0);
            reason.Add("抵达混乱");
        }
        if(SarkazTravel.Battle(key)&&pay.After.Status is "混乱" or "阻滞"){
            points-=(key==14?9:2)+(env.Difficulty>=18?6:0);
            if(pay.After.Status=="混乱"&&!pay.Confusion)reason.Add("进格后转混乱，注意开局费用");
        }
        if(key==9&&env.Extra("REST",0)){points+=low?5:2;reason.Add("到达后护盾 +3");}
        if(key==5&&env.Extra("BATTLE_SHOP",2)&&!env.MerchantGone){points+=2;reason.Add("进店后源石锭 +3");}
        if(key==12&&(env.Extra("ALCHEMY",0)||env.Extra("ALCHEMY",1))){
            reason.Add("会额外获得思绪，重量未知，解读后重新读图");
        }
        if(env.Scale&&pay.Arrival.Weight>20&&key is 3 or 4 or 5 or 6 or 7 or 9 or 10 or 11 or 12 or 13){
            points+=2;reason.Add("天平有额外收益，须确认思绪负荷超过 20");
        }
        if(pay.After.Status=="阻滞"){points-=20;reason.Add("下一步前减负");}
        if(SarkazTravel.Battle(key)){
            if(env.Has("片瓣"))points-=2;
            if(env.Difficulty>=12&&safe&&key is 2 or 8)points-=2;
            if(low&&safe&&key is 2 or 8)points-=5;
        }
        int net=pay.Outlay-pay.Refund;
        if(net>0)points-=net*(cfg.Plan=="攒构想"?4.5:safe?2.4:1.7);
        if(net<0)points+=2;
        if(key==5&&env.MerchantGone)points=Math.Min(0,points);
        if(!first)reason.Add("按当前状态估算");
        return (points,string.Join("，",reason));
    }

    public static SarkazOptions Find(Run run,Board? b,int horizon=8,int destination=-1,bool economical=false,bool noSpend=false,Func<string,int>? adjust=null)
        =>FindBounded(run,b,6000,horizon,destination,economical,noSpend,adjust);
    internal static SarkazOptions FindBounded(Run run,Board? b,int limit,int horizon=8,int destination=-1,bool economical=false,bool noSpend=false,Func<string,int>? adjust=null){
        var env=new SarkazEffects(run,b?.floor??run.Floor);
        var goals=SarkazObjective.For(env).ToArray();
        if(EndingRoute.Active(run)){
            goals=EndingRoute.Pending(run,env.Zone).Select(j=>new SarkazObjective(j.Story.Title,j.Now.Task,j.Now.Advice,
                j.Now.Nodes.Split('|').Select(SarkazData.Key).Where(k=>k>0&&!(k==13&&j.Key=="3.1")).ToArray())).ToArray();
        }
        var warnings=new List<string>();
        SarkazOptions Halt(string s)=>new(Array.Empty<SarkazPath>(),new[]{s},goals);
        if(b==null||b.floor==0||!SarkazTravel.Valid(b))return Halt("请先读入萨卡兹地图，核对节点与连线");
        var s=b.MindMap!;
        var a=b.nodes;
        int origin=a.FindIndex(q=>q.current);
        if(origin<0){
            if(a.Count==1&&a[0].type=="诡意行商")return Halt("区域入口为商店，请确认进店后余额和下一列");
            if(a.Count==1&&a[0].type=="险路恶敌")return Halt("只剩首领节点，先核对最终队伍和负荷");
            return Halt("没看到当前位置。标出当前格，或把地图拖回青色框");
        }
        if(run.Floor!=b.floor)return Halt("区域已经更换，请重新识图");
        if(destination< -1||destination>=a.Count)return Halt("所选节点已变化，请重新点选");
        if(destination==origin)return Halt("这里是当前位置");
        if(destination>=0){
            if(a[destination].col<a[origin].col||s.Visited.Contains(destination))return Halt("已过的列或已走过的节点不能再去");
            if(s.Unclear.Contains(destination)||a[destination].type is "未知" or "迷雾重重")
                return Halt("先核对这格的图标和连线，再计算到达路线");
        }
        if(s.Visited.Contains(origin))return Halt("当前格同时被标为已走过，请校正");
        if(s.Meter.Weight==null||s.Meter.Capacity==null)return Halt("请补全思维负荷和临界点");
        if(s.Meter.Ideas==null)warnings.Add("构想未读到，只列无需支付的方向");
        if(env.Difficulty<0)warnings.Add("选定难度后才推荐纵移，N16 起每次从 2 缕变为 3 缕");
        if(s.Meter.Status=="阻滞")warnings.Add("当前阻滞，先检查支付路线费之后的负荷");
        if(a[origin].type=="险路恶敌")return Halt("已在区域首领，核对队伍后查看打法");
        return new Search(run,b,s,env,goals,warnings,destination,economical&&destination>=0,noSpend){Adjust=adjust,Limit=Math.Clamp(limit,1,6000)}.Solve(origin,horizon) with {Reserve=env.Settings.Reserve};
    }

    sealed class Search
    {
        internal int Limit{get;init;}=6000;
        internal Func<string,int>? Adjust{get;init;}
        readonly Run run;
        readonly Board b;
        readonly SarkazMap s;
        readonly List<Spot> a;
        readonly SarkazEffects env;
        readonly SarkazObjective[] goals;
        readonly List<string> warnings;
        readonly List<int>[] next;
        readonly int focusKey,destination,volunteers;
        readonly LunchCoach.Wallet wallet;
        readonly bool economical,noSpend;
        readonly Dictionary<Position,SarkazPath> memo=new();
        readonly List<SarkazPreparation> prepare=new();
        readonly SarkazBearers.Change[] swaps;
        readonly Dictionary<int,StoryEncounter> battles=new();
        int visits;
        bool truncated;

        internal Search(Run owner,Board board,SarkazMap state,SarkazEffects world,SarkazObjective[] objectives,List<string> reports,int target,bool thrift,bool free){
            noSpend=free;
            destination=target;economical=thrift;
            run=owner;b=board;s=state;a=board.nodes;env=world;goals=objectives;warnings=reports;
            wallet=LunchCoach.Purse(run);
            volunteers=StoryCoach.Ready(run,LunchCoach.Read(run).TeamOnly).Length;
            focusKey=SarkazData.Key(env.Settings.Priority);
            swaps=SarkazBearers.Upgrades(run,env,s.Meter);
            if(s.ConfirmedBattles.Count>0){
                var reportsById=new Dictionary<string,StoryEncounter>();
                foreach(int i in s.ConfirmedBattles.Keys){
                    if(StoryEncounter.At(b,i) is not Stage st)continue;
                    if(!reportsById.TryGetValue(st.id,out var report))
                        reportsById[st.id]=report=StoryEncounter.Assess(StoryCoach.Match(run,st));
                    battles.Add(i,report);
                }
            }
            next=Enumerable.Range(0,a.Count).Select(_=>new List<int>()).ToArray();
            foreach(var edge in b.edges){
                int i=edge[0],j=edge[1];
                if(a[i].col<=a[j].col)next[i].Add(j);
                if(a[i].col>=a[j].col)next[j].Add(i);
            }
        }
        bool same(int u,int v)=>a[u].col==a[v].col;
        static int Flag(Spot p)=>1<<p.row;
        // Search again under the conservation objective, including the
        // suffix after a common first edge. Re-sorting only the top-level
        // choices would silently lose a cheaper route with the same start.
        IOrderedEnumerable<SarkazPath> Order(IEnumerable<SarkazPath> options)=>
            economical?options.OrderBy(x=>x.Outlay-x.Refund)
                .ThenBy(x=>x.Required(env.Settings.Reserve)).ThenBy(x=>x.Outlay)
                .ThenBy(x=>x.Steps.Count(y=>y.Payment.Confusion)).ThenBy(x=>x.Steps.Length)
                .ThenByDescending(x=>x.Value).ThenBy(x=>x.First.Index):
            options.OrderByDescending(x=>x.Value).ThenBy(x=>x.Toll).ThenBy(x=>x.First.Index);
        SarkazPath Tail(Position z){
            var stop=new SarkazPath(0,Array.Empty<SarkazMove>());
            if(z.Left<=0||next[z.Here].Count==0)return stop;
            if(memo.TryGetValue(z,out var cached))return cached;
            if(++visits>Limit){truncated=true;return stop;}
            var best=Order(Choices(z,false)).FirstOrDefault()??stop;
            memo[z]=best;return best;
        }
        List<SarkazPath> Choices(Position z,bool first){
            var found=new List<SarkazPath>();
            foreach(int j in next[z.Here]){
                var p=a[j];
                if(destination>=0&&p.col>a[destination].col)continue;
                bool target=j==destination;
                bool vertical=same(z.Here,j);
                // A no-spend comparison is evaluated from the root through every
                // suffix. Never sort already computed paid alternatives instead.
                if(noSpend&&vertical)continue;
                if(s.Visited.Contains(j)||vertical&&(z.Seen&Flag(p))!=0)continue;
                string desc=$"{p.col+1}列{p.row+1}行 {p.type}";
                if(s.Unclear.Contains(j)||p.type is "未知" or "迷雾重重"){
                    if(first)warnings.Add(desc+"　先确认图标和连线");
                    continue;
                }
                if(first&&vertical&&!s.HasToll(b,j)){
                    warnings.Add(desc+"　未核到相邻价签，请确认纵线能用");
                    continue;
                }
                int key=SarkazData.Key(p.type);
                var offers=new List<(int,SarkazAction,RollOffer?)>();
                void Offers(){
                    if(key==13&&s.Truths.Contains(j)&&env.Horn&&env.Settings.Third&&!env.Graft&&!env.Has("时与光")){
                        offers.Add((13,SarkazAction.Truth,null));
                    }else if(key==7){
                        offers.Add((key,SarkazAction.Boundary,null));
                        offers.Add((key,SarkazAction.Pass,null));
                    }else{
                        offers.Add((key,SarkazAction.Visit,null));
                        if(env.Petal&&key==8)offers.Add((key,SarkazAction.Boats,null));
                    }
                    if(noSpend||!first||s.Onscreen!=null&&!s.Onscreen.Contains(j)||!s.Refreshes.TryGetValue(j,out int used))return;
                    var roll=env.Refresh(key,used,s.FirstKnown?s.FirstUsed:null);
                    if(roll.Conflict)warnings.Add(desc+"　"+roll.Note);
                    if(roll.Fixed==5&&key!=5&&!env.MerchantGone)offers.Add((5,SarkazAction.Store,roll));
                    if(roll.Fixed==13&&!env.Has("时与光")&&!env.Graft&&env.Settings.Third)
                        offers.Add((13,SarkazAction.Truth,roll));
                }
                Offers();
                foreach(var (node,act,roll)in offers){
                    // Do not discard a chapter, refresh a node or make a
                    // special event choice just to manufacture a free path.
                    if(noSpend&&(act!=SarkazAction.Visit||roll!=null))continue;
                    SarkazPayment Check(Mind m)=>SarkazTravel.Check(env,m,z.Hp,node,vertical,act,roll,s.Truths.Contains(j));
                    var pay=Check(z.Meter);
                    string[]? cards=null;string exchange="";
                    if(noSpend&&pay.Outlay!=0)continue;
                    if(!noSpend&&first&&(pay.Relief>0||pay.Confusion)&&z.Meter.Complete&&pay.Arrival.Complete){
                        // Try a confirmed capacity swap before consuming cards.
                        // Relief applies to the state AFTER map fees and BEFORE
                        // event choices. Always recheck the entire transaction.
                        var offered=new List<(SarkazPayment plan,string[] cards,string swap)>();
                        string? denied=null;
                        void Test(int lift,string swap){
                            var ready=z.Meter with {Capacity=z.Meter.Capacity+lift};
                            var q=Check(ready);
                            string[] used=Array.Empty<string>();
                            if(q.Relief>0){
                                var prep=SarkazThoughts.Reduce(run,env,q.Arrival,false);
                                if(prep==null)return;
                                ready=ready with {Weight=prep.Result.Weight+(ready.Weight-q.Arrival.Weight),Capacity=prep.Result.Capacity};
                                used=prep.Items;
                                q=Check(ready);
                            }
                            if(q.Blocked){denied=q.Reason;return;}
                            if(pay.Blocked||!q.Confusion)offered.Add((q,used,swap));
                        }
                        if(pay.Blocked)Test(0,"");
                        foreach(var swap in swaps)Test(swap.Gain,swap.Text);
                        if(offered.Count>0){
                            var proposal=offered.OrderBy(x=>x.cards.Length).ThenBy(x=>x.plan.Confusion).First();
                            if(pay.Blocked)(pay,cards,exchange)=proposal;
                            else{
                                var relaxed=new SarkazMove(j,node,vertical,act,roll,proposal.plan,0,"避免混乱");
                                if(destination<0||target)prepare.Add(new(proposal.cards,proposal.plan.Before,relaxed,proposal.swap,env.Settings.PreserveInspiration));
                            }
                        }else if(pay.Blocked&&denied!=null)pay=pay with {Reason=denied};
                    }
                    if(pay.Blocked){
                        if(first)warnings.Add(desc+(roll!=null?" 刷新后":"")+(act==SarkazAction.Boundary?" 进断章":act==SarkazAction.Boats?" 轻舟":"")+"　"+pay.Reason);
                        continue;
                    }
                    int gained=0;
                    for(int g=0;g<goals.Length;g++){
                        if(goals[g].Targets.Contains(node)&&(node!=8||act==SarkazAction.Boats))gained|=1<<g;
                    }
                    bool focus=!z.Focus&&node==focusKey;
                    bool goal=(gained&~z.Goals)!=0||act==SarkazAction.Truth;
                    var (score,note)=Value(run,env,node,pay,act,focus,goal,first,wallet,volunteers);
                    if(Adjust!=null && !goal && !focus && roll==null && !(node==5&&env.MerchantGone)){
                        int bonus=Adjust(SarkazData.Name(node));
                        score+=bonus;
                        if(bonus!=0)note+=bonus>0?"，可补本局缺口":"，当前队伍或余额不利";
                    }
                    if(roll==null&&battles.TryGetValue(j,out var battle)){
                        var caution=battle.Advice(env.Settings.Durability(pay.Life));
                        if(env.Settings.Plan=="稳健")score-=caution.penalty;
                        if(caution.tip.Length!=0)note+="。"+caution.tip;
                    }
                    var step=new SarkazMove(j,node,vertical,act,roll,pay,score,note);
                    if(cards!=null){
                        if(destination<0||target)prepare.Add(new(cards,pay.Before,step,exchange,env.Settings.PreserveInspiration));
                        continue;
                    }
                    bool stop=target||act is SarkazAction.Boundary or SarkazAction.Truth or SarkazAction.Boats
                        ||node==14||node==12&&(env.Extra("ALCHEMY",0)||env.Extra("ALCHEMY",1))||pay.After.Status=="阻滞"||goal&&node is 4 or 12 or 13;
                    // Decisions affecting the objective or a new zone require a
                    // fresh reading. No made-up post-event inventory or backtracking.
                    var tail=stop?new SarkazPath(0,Array.Empty<SarkazMove>()):
                        Tail(new(j,(vertical?z.Seen:0)|Flag(p),z.Goals|gained,z.Focus||focus,pay.After,pay.Life,z.Left-1));
                    // For a pinned node, only return prefixes reaching it.
                    // Even a direct edge can have a better detour via a shop.
                    if(destination>=0&&!target&&tail.Steps.Length==0)continue;
                    found.Add(new(score+Discount*tail.Value,new[]{step}.Concat(tail.Steps).ToArray()));
                }
            }
            return found;
        }
        public SarkazOptions Solve(int origin,int horizon){
            var options=Order(Choices(new(origin,Flag(a[origin]),0,false,s.Meter,env.Settings.Life,Math.Clamp(horizon,1,12)),true)).ToArray();
            if(options.Length==0){
                if(noSpend)warnings.Insert(0,destination>=0?"已确认的连线里没有算到免付抵达此格的走法。":"没有算到免付走法。先核对构想、负荷和前进线。");
                if(!noSpend&&destination>=0&&prepare.Count==0)warnings.Insert(0,"按已确认的连线和当前资源暂时排不到此格。进入新区域、解读或取得结局物品后请重新读图。");
                if(s.Meter.Status=="阻滞"&&prepare.Count==0)warnings.Insert(0,SarkazTravel.ReleaseHint(s.Meter));
                if(next[origin].All(j=>s.Visited.Contains(j)))warnings.Insert(0,"没看到可走的出边，请把下一列拖入画面或补画连接");
            }
            string operating=Bento.Strategy.RouteEconomy.Rank(4,options,
                economical||noSpend||truncated||destination>=0||goals.Length>0||focusKey!=0||
                run.Done||b.rewrite||b.inferred.Count>0||s.ConfirmedBattles.Count>0||
                env.Settings.Plan is "多战" or "追结局"||!s.Meter.Complete,path=>{
                    if(path.Outlay>options[0].Outlay||path.End.Ideas<options[0].End.Ideas||
                        path.PendingFrom(b)>=0||path.Required(env.Settings.Reserve)>s.Meter.Ideas||
                        a[path.Steps[^1].Index].col<a[options[0].Steps[^1].Index].col||
                        (path.Steps[^1].Node==14)!=(options[0].Steps[^1].Node==14))return null;
                    var seq=new Bento.Strategy.RouteEconomy.Sequence();
                    foreach(var m in path.Steps){
                        if(m.Roll!=null||m.Action!=SarkazAction.Visit||m.Payment.Confusion||
                            m.Payment.After.Status!="清晰"||m.Payment.Arrival.Status!="清晰")return null;
                        seq.Visit(SarkazTravel.Battle(m.Node),m.Node is 2 or 8 or 14,
                            m.Node is 9 or 10||m.Node==5&&!env.MerchantGone&&wallet.Spendable>=6,m.Node==6);
                    }
                    return seq.Finish(path.First.Index,path.Value,1,env.Settings.Durability(env.Settings.Life)<=3,
                        path.Outlay>0&&path.End.Ideas<=env.Settings.Reserve,"构想");
                });
            if(operating!=""){
                var steps=(SarkazMove[])options[0].Steps.Clone();
                steps[0]=steps[0] with{Reason=steps[0].Reason+"。"+operating};
                options[0]=options[0] with{Steps=steps};
            }
            if(Bento.Strategy.DecisionReview.On(4,Bento.Strategy.DecisionReview.Task.Route)){
                if(economical||noSpend||truncated||destination>=0||goals.Length>0)
                    Bento.Strategy.DecisionReview.Skip(4,Bento.Strategy.DecisionReview.Task.Route,"explicit-goal-or-limited");
                else Bento.Strategy.DecisionReview.Path(4,options,
                    path=>path.Steps.Length>0&&path.Steps.All(m=>m.Roll==null&&!m.Payment.Confusion),
                    path=>new(string.Join("/",path.Steps.Select(m=>$"{m.Index}:{m.Action}")),"walk",
                        path.Outlay,path.Value,path.End.Ideas,Detail:a[path.First.Index].type),
                    env.Settings.Priority,b.floor);
            }
            if(truncated)warnings.Add(SarkazOptions.LimitNotice);
            return new(options,warnings.Distinct().ToArray(),goals){
                Truncated=truncated,
                Prepare=prepare.OrderByDescending(x=>x.Move.Points-2*x.Items.Length).ThenBy(x=>x.Items.Length).ThenBy(x=>x.Move.Index).ToArray()
            };
        }
    }
}
