using static Tide.V2;
namespace Tide;

public sealed partial class Shell {
    // Small deterministic layouts only. Never infer the rolls of extra
    // target effects. Confirm that the game highlights the destination.
    internal record TabletPath(int At,string Original,string BoardName,string Cause,bool Sync,
        string[] Missing,SamiReach.Way Way){
        internal string PairName=>BoardName+" ＋ "+Cause;
        internal bool Held=>Missing.Length==0;
        internal string Effect=>Cause switch {
            "迁徙"=>"到格回满，再扣 1 点进迷境",
            "疑惑" when Sync=>"宣告降 2 坍缩",
            "惊讶" when Sync=>"店内商品标价减半，核对实际货架",
            "繁衍" when Sync=>"经过另得 2 希望",
            _=>"普通宣告，降 1 坍缩"
        };
    }
    internal sealed record TabletPaths(TabletPath[] Choices,string Message);
    internal static TabletPaths PlanTablets(Board b,Run r,int start,int key,int? budget,RouteChanges changes,bool borrow,int pin=-1){
        TabletPaths No(string why)=>new(Array.Empty<TabletPath>(),why);
        if(!Catalog.Sami||!changes.For(b)||!b.Valid()||b.template!="sami"||b.nodes.Count>36||b.edges.Count>90||
            b.floor is <1 or >6)return No("请先核对萨米主层地图。");
        if(start<0||start>=b.nodes.Count||b.nodes[start].manual||changes.Passed(start))
            return No("点实际所在格，设好起点再试。");
        if(budget is null or <0 or >99)return No("先核对顶部抗干扰指数，0 点也可以试。");
        if(key is <0 or >3)return No("先选要改出的节点。");
        string goal=KeyNodes.Names[key];
        if(goal==KeyNodes.Shop&&r.MerchantGone)return No("行商已经离开，暂不建议改店。");
        string effect=goal switch {KeyNodes.Tree=>"迁徙",KeyNodes.Shop=>"惊讶",KeyNodes.Lost=>"疑惑",_=>"繁衍"};
        var cause=FindTablet(effect)!;
        bool Held(Tablet t)=>r.Bag.Any(g=>OwnedBoard(g,t));
        if(!borrow&&!Held(cause))return No("手记里缺「"+effect+"」。可切到缺板试配，看还需要什么。");
        var graph=SamiRoute.Graph(b,changes);
        List<TabletPath> offers=new();
        // The random secondaries of 战士、萨满、拱门、兽类 and the
        // multi-target layouts can displace other rewards on the same path.
        string[] layouts={"树冠","猎手","眼睛","水面","乔木","源石","到来"};
        for(int i=0;i<b.nodes.Count;i++){
            if(i==start||pin>=0&&pin!=i||!changes.MayMark(i)||changes.Credit(i)!=SamiCredit.None)continue;
            var n=b.nodes[i];string name=n.type;
            // No replacement of a visible target, an ending branch or a
            // known boss. Hidden icons must still be selectable in-game.
            bool fight=name is "作战" or "紧急作战" or "凶戾的预感"||
                Catalog.Stages.Any(s=>s.name==name&&s.kind is "普通" or "紧急");
            // Permit a discount on an existing shop only on explicit selection.
            bool discount=pin==i&&name==KeyNodes.Shop&&goal==name;
            bool eventNode=discount||name is "得偿所愿" or "安全的角落" or "不期而遇" or "兴致盎然" or KeyNodes.Mystery;
            if(!eventNode&&!fight||Catalog.Stages.Any(s=>s.name==name&&s.kind=="首领"))continue;
            if(fight&&r.Bag.Any(g=>g.name=="路网"&&!g.used)&&
               graph[i].Any(e=>!e.Vertical&&b.nodes[e.To].type is "命运所指" or "悲观者囚笼"))continue;
            bool Suitable(string label)=>label switch {
                "猎手"=>fight,"水面"=>eventNode,"树冠"=>name=="不期而遇",
                "眼睛"=>graph[start].Any(e=>!e.Vertical&&e.To==i&&b.nodes[i].col==b.nodes[start].col+1),
                "乔木"=>graph[i].Any(e=>e.Vertical),"源石" or "到来"=>true,_=>false
            };
            var choices=layouts.Where(Suitable).Select(x=>FindTablet(x)!).Where(a=>Compatible(a,cause)&&
                (!discount&&goal!=KeyNodes.Tree||Harmonize(a,cause))&&(borrow||Held(a)))
                .OrderByDescending(Held).ThenByDescending(a=>Harmonize(a,cause)).ToArray();
            if(choices.Length==0)continue;
            var calc=SamiReach.Scan(b,r,start,budget,changes,new(i,goal));
            if(calc.Error!="")return No(calc.Error);
            var w=calc.Best(budget)??calc.Single(key);
            if(w==null)continue;
            foreach(var a in choices){
                var missing=new[]{a,cause}.Where(t=>!Held(t)).Select(t=>t.name).ToArray();
                offers.Add(new(i,name,a.name,cause.name,Harmonize(a,cause),missing,w));
            }
        }
        string suggestion=pin>=0?"换个落点，或点「自动比较」。":"先核对起点、可见连线和已走节点。";
        if(offers.Count==0)return No((borrow?"没有可试的单格改法。":"手头没有能用的单格组合。")+suggestion);
        var ranked=offers.OrderByDescending(a=>a.Held).ThenBy(a=>a.Missing.Length)
           .ThenBy(a=>Math.Max(0,a.Way.Need-budget.Value)).ThenByDescending(a=>a.Way.Count)
           .ThenByDescending(a=>a.Sync).ThenBy(a=>a.Way.Need).ThenBy(a=>a.Way.Route.Cost)
           .ThenBy(a=>a.Way.Route.Risk).ThenBy(a=>a.Way.Route.Uncertain).ThenBy(a=>a.Way.Route.Steps.Length);
        // Keep one suggestion per tile to avoid flooding the shortlist with
        // interchangeable layouts. A pinned tile exposes the remaining pairs.
        return new((pin<0?ranked.DistinctBy(x=>x.At):ranked).ToArray(),"");
    }
}
