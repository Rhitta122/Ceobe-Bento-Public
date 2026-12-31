namespace Tide;

// Route prices are paid only from the observed board and a balance confirmed
// for this view. No resource gains, new edges or recruits are simulated here.
internal static class GardenPlan
{
    internal sealed record Option(int First,int Cost,int Value,string Why,int Next=-1,int Third=-1){
        internal bool Recheck{get;init;}
        internal string Ahead(Board b)=>Next<0?"":GardenData.At(b,Next)+(Third<0?"":" → "+GardenData.At(b,Third));
        internal bool Follows(int a,int z)=>First==a&&Next==z||Next==a&&Third==z;
    }
    internal static readonly string[] Modes={"均衡","补票券","找通宝","先保命","走结局",GardenBand.Seek};
    internal static string[] Active(Run r,bool inner){
        var g=r.Garden;
        return BossGuide.Available(r).Where(n=>!inner||g?.Guests.Contains(BossGuide.Identity(n))==true).ToArray();
    }
    internal static bool Side(Board b,int i,int j)=>b.floor<9&&b.nodes[i].col==b.nodes[j].col;
    internal static bool Affordable(Run r,Board b){
        int? cash=GardenData.Ticket(r);
        return cash is int n&&n>=3&&n-3>=Math.Max(0,r.Garden?.Reserve??0)&&r.Map?.Signature()==b.Signature()&&r.Floor==b.floor;
    }
    internal static string Cost(Run r,Board b,int i,int j){
        if(!Side(b,i,j))return "向前";
        if(!GardenMap.Has(b.Garden!.Paid,i,j))return "竖线 · 待核 ×3";
        if(GardenData.Ticket(r)==null||b.Signature()!=r.Map?.Signature())return "纵移 3 · 余额待核";
        return !Affordable(r,b)?GardenData.Ticket(r)<3?"纵移 3 · 票券不足":"纵移 3 · 会占预留":"纵移 3 · 余 "+(GardenData.Ticket(r)-3);
    }
    internal static int[] LitOptions(Board b){
        var g=b.Garden!;
        // A colored icon in an isolated component does not mean it is open.
        // Do not turn a line of unrevealed cells into a selectable destination.
        var visited=new HashSet<int>{g.Origin};var queue=new Queue<int>();queue.Enqueue(g.Origin);
        while(queue.TryDequeue(out int i)){
            foreach(var edge in g.Lit.Where(e=>e.Contains(i))){
                int j=edge[0]+edge[1]-i;
                if(!g.Weak.Contains(j)&&b.nodes[j].type!="未明"&&visited.Add(j))queue.Enqueue(j);
            }
        }
        return g.Bright.Where(visited.Contains).ToArray();
    }
    internal static int[] Trail(Board b,int target){
        // Geometric trace for inspection only. The origin is a landmark,
        // not a reported player position or a remaining candle counter.
        if(!b.Valid()||b.floor<9||target<0||target>=b.nodes.Count)return Array.Empty<int>();
        var q=new Queue<int>();var seen=new Dictionary<int,int>();
        int start=b.Garden!.Origin;q.Enqueue(start);seen[start]=-1;
        while(q.TryDequeue(out var k)){
            if(k==target){
                var r=new List<int>();for(int p=k;p!=-1;p=seen[p])r.Add(p);r.Reverse();return r.ToArray();
            }
            foreach(var edge in b.edges.Where(e=>e.Contains(k)).OrderBy(e=>e[0]+e[1]-k)){
                int j=edge[0]+edge[1]-k;
                if(seen.TryAdd(j,k))q.Enqueue(j);
            }
        }
        return Array.Empty<int>();
    }
    // Keep a low-value paid step out of automatic choices, but show why the
    // player can still trace it. Never turn a missing price into a cheap step.
    internal sealed record Advice(List<Option> Choices,string Notice,bool Caution=false);
    internal static List<Option> Best(Run r,Board b,Func<string,int>? adjust=null)=>Compare(r,b,adjust,false).Choices;
    internal static Advice Compare(Run r,Board b,Func<string,int>? adjust=null,bool describe=true){
        var result=new List<Option>();
        if(r.Done)return new(result,"结算后仅回看。");
        if(!b.Valid()||b.Garden==null||r.Floor!=b.floor||r.Map!=null&&r.Map.Signature()!=b.Signature())
            return new(result,"地图已变化，先重新读取当前区域。");
        if(b.rewrite||b.Garden.Notice)return new(result,"有改写或遮挡提示，等待地图稳定。");
        var cautions=new List<string>();
        var blocked=new List<string>();
        bool entering=r.Garden?.Aim==GardenBand.Seek&&b.floor<=8;
        if(b.floor>8){
            if(GardenData.Candle(r,b) is not >0)
                return new(result,GardenData.Candle(r,b)==0?"烛火已用完，暂不推荐开新格。":"烛火未读清，先在本局资源里核对。");
            foreach(int i in LitOptions(b)){
                var option=Explain(r,b,i,0,adjust);
                if(option.Value>0)result.Add(option);
                else if(describe)blocked.Add(GardenData.At(b,i)+" · "+option.Why);
            }
        }else{
            int here=b.nodes.FindIndex(n=>n.current);if(here<0)return new(result,"未定位当前格，先等画面停稳。");
            var rated=new Dictionary<(int,int),Option>();
            Option Rate(int i,int cost){
                if(!rated.TryGetValue((i,cost),out var found))rated[(i,cost)]=found=Explain(r,b,i,cost,adjust);
                return found;
            }
            // An external viewport has at most three columns. The first move
            // can be vertical. A second price cannot be verified from here.
            // Stop at an entrance or an ending interaction that changes state.
            IEnumerable<Option> Extend(Option q,Option last){
                yield return q;
                if(q.Third>=0||last.Recheck||b.nodes[last.First].type=="误入奇境"||
                   entering&&GardenBand.Entrance(r,b,last.First))yield break;
                foreach(var t in b.edges){
                    if(t[0]!=last.First||Side(b,t[0],t[1]))continue;
                    var more=Rate(t[1],q.Cost);if(more.Value<=0)continue;
                    var grown=q.Next<0?q with{Next=t[1],Value=q.Value+more.Value/3}:
                        q with{Third=t[1],Value=q.Value+more.Value/6};
                    foreach(var p in Extend(grown,more))yield return p;
                }
            }
            foreach(var e in b.edges.Where(e=>e.Contains(here))){
                int i=e[0]+e[1]-here;
                bool side=Side(b,i,here);
                if(!side&&e[0]!=here)continue;
                if(b.nodes[i].type=="未知"){
                    if(describe)blocked.Add(GardenData.Pos(b.nodes[i])+" 节点未看清，请补读。");
                    continue;
                }
                if(side&&(!GardenMap.Has(b.Garden.Paid,i,here)||!Affordable(r,b))){
                    if(describe)blocked.Add(GardenData.At(b,i)+" · "+Cost(r,b,here,i)+"。");
                    continue;
                }
                int cost=side?3:0;
                var choice=Rate(i,cost);if(choice.Value<=0)continue;
                var best=Extend(choice with{Cost=cost},choice)
                    .OrderByDescending(v=>GardenBand.Tier(r,b,v)).ThenByDescending(v=>v.Value)
                    .ThenBy(v=>v.Next).ThenBy(v=>v.Third).First();
                int value=best.Value-(side?25:0);
                if(value>0||GardenBand.Tier(r,b,best)>0)
                    result.Add(best with{Value=Math.Max(1,value)});
                else if(describe){
                    string tail=best.Next<0?"到格后的路另核。":"";
                    cautions.Add(GardenData.At(b,i)+" 可达，纵移花 3 票，当前收益偏低，暂不推荐。"+choice.Why+tail);
                }
            }
        }
        // Only an explicit request to enter Sui changes gate priority. No
        // points are added to a gate for expected loot or extra candles.
        var sorted=result.OrderByDescending(x=>GardenBand.Tier(r,b,x))
            .ThenBy(x=>entering&&GardenBand.Tier(r,b,x)>0?x.Cost:0)
            .ThenByDescending(x=>x.Value).ThenBy(x=>x.Cost).ThenBy(x=>x.First).ToList();
        string operating=Bento.Strategy.RouteEconomy.Rank(5,sorted,
            entering||EndingRoute.Active(r)||r.Garden?.Aim=="走结局"||b.floor>8||b.inferred.Count>0,q=>{
                if(q.Recheck||q.Cost>sorted[0].Cost||GardenBand.Tier(r,b,q)!=GardenBand.Tier(r,b,sorted[0]))return null;
                var seq=new Bento.Strategy.RouteEconomy.Sequence();
                foreach(int i in new[]{q.First,q.Next,q.Third}){
                    if(i<0)continue;
                    var name=b.nodes[i].type;
                    if(name is "未知" or "误入奇境" or "命运所指" or "抉择" or "传说"||
                        b.Garden.Weak.Contains(i)||b.nodes[i].manual)return null;
                    bool hard=name is "紧急作战" or "险路恶敌" or "狭路相逢";
                    seq.Visit(hard||name=="作战",hard,name is "安全的角落" or "得偿所愿",name=="先行一步");
                }
                return seq.Finish(q.First,q.Value,7,GardenData.Life(r)<=2||r.Garden?.Aim=="先保命",
                    q.Cost>0&&GardenData.Ticket(r)-q.Cost-(r.Garden?.Reserve??0)<3,"可用票券");
            });
        if(operating!="")sorted[0]=sorted[0] with{Why=sorted[0].Why+operating};
        if(Bento.Strategy.DecisionReview.On(5,Bento.Strategy.DecisionReview.Task.Route)){
            int tier=sorted.Count==0?0:GardenBand.Tier(r,b,sorted[0]);
            Bento.Strategy.DecisionReview.Path(5,sorted,
                q=>!q.Recheck&&GardenBand.Tier(r,b,q)==tier&&(!entering||tier==0||q.Cost==sorted[0].Cost),
                q=>new($"{q.First}/{q.Next}/{q.Third}","walk",q.Cost,q.Value,Detail:b.nodes[q.First].type),
                r.Garden?.Aim??"",b.floor);
        }
        if(!describe)return new(sorted,"");
        if(cautions.Count>0)return new(sorted,string.Join("\n",cautions),true);
        if(sorted.Count>0)return new(sorted,"");
        if(blocked.Count>0)return new(sorted,string.Join("\n",blocked));
        return new(sorted,b.floor>8?"入口尚未连到可选亮格。核对亮线和未明格。":"当前画面未见可走的出边。向右补读，核对相邻列连线。");
    }
    internal static Option Explain(Run r,Board b,int i,int paid=0,Func<string,int>? adjust=null){
        string name=b.nodes[i].type;
        // A vacated node still connects the map. Never give it a budget or team bonus.
        if(name=="诡意行商"&&r.MerchantGone)
            return new(i,0,1,"坎诺特已离开，只作通路。易与和故肆另看。");
        if(EndingRoute.Read(r)?.Quiet!=true&&(EndingRoute.Active(r)?EndingRoute.Garden(r,b,i):GardenEnding.Route(r,b,i)) is {} aimOption)
            return aimOption with{Recheck=true,Why=name=="误入奇境"?
                aimOption.Why+GardenStash.Gate(r,b.floor,Active(r,true).Length)+GardenBand.Gate(r,b,i):aimOption.Why};
        string aim=r.Garden?.Aim??Modes[0];
        int? life=GardenData.Life(r),cash=GardenData.Ticket(r)-paid-Math.Max(0,r.Garden?.Reserve??0);
        bool careful=life<=2||aim=="先保命";
        bool tickets=aim=="补票券"||cash is <3;
        bool coins=aim=="找通宝"||r.Garden?.Flower==true;
        bool plan=aim=="走结局";int guests=Active(r,true).Length;
        bool ready=guests>0;
        var wallet=GardenMarket.Budget(r);
        if(name=="故肆"){
            int value;
            string text=b.floor==10?GardenMarket.DeepHint(r,GardenData.Candle(r,b),out value):GardenMarket.SurfaceHint(r,careful,out value);
            return new(i,0,value,text);
        }
        (int score,string note)=name switch{
            "诡意行商" when wallet.Spendable==null=>(42,"先看源石锭，刷新还要预留票券。"),
            "诡意行商" when wallet.Spendable<4=>(18,(wallet.Reserve>0?wallet.Status:"现有源石锭较少。")+"先核商品标价，别为进店透支纵移。"),
            "诡意行商"=>(wallet.Spendable>=12?87:58,(wallet.Reserve>0?wallet.Status:"手里有 "+wallet.Total+" 锭。")+"先补关键藏品或通宝，再决定是否刷新。"),
            "误入奇境"=>(!ready?24:tickets||coins?94:74,GardenStash.Gate(r,b.floor,guests)),
            "指点迷津"=>(!ready?91:58,GardenStash.Brief(r)),
            "先行一步"=>(tickets&&Active(r,false).Length>4?78:35,"普通派遣下层归队，也可不派选「仅听导引」取 2 希望。入卷另算。"),
            "狭路相逢"=>(!ready?72:55,"看清出战位置限制。若有特殊选项，胜利后正式参战者可成为伺烛客。"),
            "安全的角落"=>(careful?100:tickets?62:54,"先看恢复与进阶。票券额外收入取决于局外加成。"),
            "紧急作战"=>(careful?9:66,life<=2?"生命偏紧，先核对能否堵住首波。":
                careful?"已选先保命，先核对能否堵住首波。":"先比对敌方与队伍，作战掉票券有随机性。"),
            "作战"=>(careful?28:54,"考量本层经验和队伍缺口，别预支未掉落的票券。"),
            "失与得"=>(64,"检查愿意换出的藏品，关键件不足时可以保留。"),
            "命运所指"=>(plan?120:70,"先核结局目标和当前前置，避免选错分支。"),
            "险路恶敌"=>(72,"核对首领变体、技能与编队，上场前补齐关键缺口。"),
            "不期而遇"=>(48,"事件内容未定，保留选择余地。"),
            "得偿所愿"=>(77,"先看实际奖励，再决定是否改线。"),
            "兴致盎然" or "去伪存真" or "迷雾重重"=>(43,"先看事件选项与当前资源。"),
            "祸乱" when !ready=>(0,"暂未标记可用伺烛客。未燃烛的已招干员不能补位。"),
            "祸乱"=>(tickets?90:59,(b.floor==10?"今昔境敌人与路线可能变化。":"")+"仅伺烛客出战，失败可重试。通过后核对实际票券。"),
            "筹谋" when life==null||life<=1=>(0,"目标生命待核或没有余量。先看能否附着品相，不建议盲换。"),
            "筹谋"=>(coins?97:45,"先考虑品相，再换通宝。交换不保留原品相，先核生命成本。"),
            "拾遗"=>(careful?92:79,"点详情确认资源种类。优先补本局缺口。"),
            "易与" when life==null||life<1=>(0,"以目标生命支付，必须留至少 1 点。先核余额。"),
            "易与" when life==1=>(0,"只余 1 生命，先核免费商品或回复路线。"),
            "易与"=>(tickets&&life>=3?87:careful?33:70,"优先看缺少的券和通宝。库存会保留，刷新与纵移共用票券。"),
            "杂疑"=>(b.floor==10?71:63,b.floor==10?"先检查要入卷的干员。也可选随机藏品或暂离。":"看清条件及奖励再决定。条件不合可暂离，不扣烛火。"),
            "常乐"=>(48,"先看事件类型，再决定投入哪种资源。"),
            "传说"=>(plan?87:50,"条件可能影响选项，先翻看事件详情。"),
            "抉择"=>(plan?122:64,"会影响后续分支，先确认结局目标。"),
            "起点"=>(0,"这是残识入口，不能据此推断当前所处格。"),
            _=>(0,"尚未识别。预测只作查阅，不能据此开路或计入收益。")
        };
        int bonus=score>0?adjust?.Invoke(name)??0:0;
        return new(i,0,score>0?Math.Max(1,score+bonus):score,note+GardenBand.Gate(r,b,i)+
            (bonus>0?" 可补本局缺口。":bonus<0?" 当前队伍或余额不利。":""));
    }
}

