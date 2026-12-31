namespace Tide;

// Work only on visible, actually connected nodes. A start ID and budget are
// view-local inputs. No predicted label or clicked origin is saved as truth.
internal static class SamiRoute {
    internal const int Entrances=-2;
    internal const string NoTarget="本段未锁定目标，揭晓后重算。";
    internal static bool CanCompare(Board b)=>b.Valid()&&b.template=="sami"&&b.Here==null&&
        b.nodes.All(n=>!n.manual)&&b.nodes.Select(n=>n.col).Distinct().Count()>=2&&
        b.nodes.Count(n=>n.col==b.nodes.Min(t=>t.col))>1;
    internal static string View(int amount)=>amount switch{
        >=6=>"全层",>=4=>"前三步",3=>"前两步",>=1=>"下一步",_=>"仅预感"};
    internal static string SignalStatus(Run r,int? signal=null){
        if(signal.HasValue)r=new Run{Difficulty=r.Difficulty,HudStats=new(r.HudStats){["抗干扰指数"]=signal.Value.ToString()}};
        string status=IceData.Status(r);
        return Budget(r) is >6?("专业改装 · 超出 "+(Budget(r)-6)+" 点    "+status).Trim():status;
    }
    internal static readonly string[] Goals={"跟随本局","稳健收益","失与得","诡意行商","树篱之途","先行一步","二结局","三结局","连打准备","少打紧急"};
    internal record Aim(string Label,string[] Want,string Note,bool HoldRisk);
    internal record Leg(int To,bool Vertical,bool EnterTree,string Name,bool Guessed,int Options,int SearchBonus,
        SamiCredit Credit=SamiCredit.None,bool Amber=false,SamiCredit[]? Extra=null,bool OnVictory=false){
        public int Fee=>(Vertical?1:0)+(EnterTree?1:0);
        internal SamiPassage Payment(int before)=>new(before,Vertical,Credit,EnterTree,Amber,Extra,OnVictory);
        internal string Rebate=>Credit==SamiCredit.None?"":"〔"+(OnVictory?"战后领取·":"")+
            string.Join("＋",(Extra??Array.Empty<SamiCredit>()).Prepend(Credit).Select(SamiPassage.Caption))+"〕";
    }
    // All possible starting balances needed to quote a minimum. No
    // simple path can spend more than N-1 vertical moves, one tree entry
    // and one explicitly converted tree. 0 denotes impossible; x+1 is x.
    internal static byte[] Balances(int nodes)=>Enumerable.Range(1,nodes+3).Select(n=>(byte)n).ToArray();
    internal static bool AtLeast(byte[] a,byte[] b){
        for(int i=0;i<b.Length;i++)if(a[i]<b[i])return false;
        return true;
    }
    internal static byte[] Pay(byte[] money,Leg step){
        if(step.Fee==0&&step.Credit==SamiCredit.None)return money;
        var result=new byte[money.Length];
        for(int i=0;i<result.Length;i++){
            int before=money[i]-1;
            if(before<0)continue;
            var bill=step.Payment(before);
            if(bill.Valid)result[i]=(byte)(bill.After+1);
        }
        return result;
    }
    internal record Path(int From,Leg[] Steps,int Value,int Uncertain,int Cost,int Depth,int Targets,int Risk){
        public int First=>Steps[0].To;
        public int[] Ids=>Steps.Select(l=>l.To).Prepend(From).Where(i=>i>=0).ToArray();
        public int Vertical=>Steps.Count(l=>l.Vertical);
        public int Entries=>Steps.Count(l=>l.EnterTree);
        internal bool Replenished=>Steps.Any(s=>s.Credit!=SamiCredit.None);
        internal string CompareBill(int? before){
            if(before==null)return "只走免费通路";
            string spend=Cost==0?"免费":Entries==0?$"纵移 {Vertical}":Vertical==0?$"入洞 {Entries}":$"纵移 {Vertical}，入洞 {Entries}";
            return spend+" · 余 "+Balance(before.Value)+(Replenished?"（含回补）":"");
        }
        internal int Balance(int before,int count=int.MaxValue){
            int left=before;
            foreach(var leg in Steps.Take(count)){
                var p=leg.Payment(left);
                if(!p.Valid)throw new InvalidDataException("无法支付这段路线");
                left=p.After;
            }
            return left;
        }
        public string Bill(int? before){
            if(before==null)return "抗干扰未核 · 只走免费通路";
            int left=before.Value;
            var items=new List<string>();
            foreach(var step in Steps){
                var paid=step.Payment(left);
                if(!paid.Valid)return "抗干扰不足，请重算。";
                items.AddRange(paid.Lines());
                left=paid.After;
            }
            if(items.Count==0)return $"通行不扣点 · 余 {left} · {View(left)}";
            return $"抗干扰 {before} → {left} · {View(left)}\n"+string.Join("，",items);
        }
        public string Plan=>string.Join(" → ",Steps.Select(l=>(l.Vertical?"纵移·":"")+l.Name+
            l.Rebate+(l.EnterTree?"（进迷境）":"")));
    }
    // The only way back is a vertical edge inside the same column. Every
    // forward move starts a fresh mask, every vertical move adds one bit.
    // Therefore (column, popcount) is a strict topological order, even with
    // two-way dotted lines. A route with a different first choice must be
    // kept for the alternate recommendation.
    readonly record struct State(int At,int Money,int First,bool Gate,ulong Seen,int Covered=0);
    sealed record Prefix(Prefix? Previous,Leg? Step,int Value,int Cautious,int Risk,int Cost,int Fog,
        int Targets,string Order){
        internal bool Beats(Prefix old,bool safe){
            var a=(safe?Cautious:Value,-Risk,-Cost,-Fog,-Order.Length);
            var b=(safe?old.Cautious:old.Value,-old.Risk,-old.Cost,-old.Fog,-old.Order.Length);
            int c=a.CompareTo(b);
            // Preserve the old depth-first order when all criteria tie.
            return c>0||c==0&&string.CompareOrdinal(Order,old.Order)<0;
        }
        internal Path Finish(int start,int depth){
            var legs=new Leg[Order.Length];
            var node=this;
            for(int j=legs.Length-1;j>=0;j--){legs[j]=node.Step!;node=node.Previous!;}
            return new(start,legs,Value,Fog,Cost,depth,Targets,Risk);
        }
    }
    internal sealed record Reading(Path Route,string Label,string Scope,string Explanation);
    internal record Result(Aim Goal,int? Budget,Path? Main,Path? Alternate,string Note,bool Tied,bool Depends,string AlternateNote=""){
        public bool Has=>Main!=null;
        internal SamiReach.Way? ToVisible{get;init;}
        internal string ToVisibleNote{get;init;}="";
        internal bool LeadWithTarget(int option)=>ToVisible!=null&&option is >=2 and <=5;
        internal string Scope(bool direct)=>direct?"只算到已见目标，后续连线另核。":
            ToVisible!=null?"全段比较到最远可达列，可能绕过已见目标。":"";
        internal string Explanation(bool direct,bool other){
            string text=direct?ToVisibleNote:other&&Alternate!=null?AlternateNote:Note;
            return ToVisible==null?text:text.Replace(NoTarget,"");
        }
        // Keep routes sharing a first move if the later branch or the hedge
        // entry differs. Do not compare scores across different horizons.
        internal Reading[] Readings(int option){
            var rows=new List<Reading>();
            void Add(Path? path,string label,bool direct=false,bool other=false){
                if(path==null||rows.Any(x=>x.Route.From==path.From&&x.Route.Steps.Select(s=>(s.To,s.EnterTree))
                    .SequenceEqual(path.Steps.Select(s=>(s.To,s.EnterTree)))))return;
                rows.Add(new(path,label,Scope(direct),Explanation(direct,other)));
            }
            bool first=LeadWithTarget(option);
            if(first)Add(ToVisible!.Route,"去目标",true);
            Add(Main,ToVisible!=null?"全段参考":Tied?"同分 A":"主线");
            Add(Alternate,Tied?"同分 B":"全段备选",other:true);
            if(!first&&ToVisible!=null)Add(ToVisible.Route,"去目标",true);
            return rows.ToArray();
        }
    }
    internal static int? Budget(Run r){
        return int.TryParse(r.Balance("抗干扰指数"),out var value)&&value is >=0 and <=99?value:null;
    }
    static bool Has(Run r,string name)=>r.Bag.Any(g=>!g.used&&g.name==name);
    internal static int TabletFloor(Run r)=>r.Steps.LastOrDefault(t=>t.text.StartsWith("密文宣告 · 伤痕")&&
        t.text.Contains(" ＋ 空无"))?.floor??-1;
    internal static int NetworkFloor(Run r)=>EndingRoute.Recorded(r,"3.0",r.Steps.LastOrDefault(t=>t.text=="获得收藏品 · 路网"||
        t.text.StartsWith("获得收藏品 · 路网 估价 "))?.floor??-1);
    internal static Aim Goal(Run r,int level,int option){
        if(option==0&&Catalog.Sami&&EndingRoute.Active(r))return EndingRoute.IceGoal(r,level);
        if(option<0||option>=Goals.Length)option=0;
        if(option==0)option=EndingRoute.Read(r)?.Quiet==true?1:BossGuide.Resolve(r)?.Ending switch{2=>6,3=>7,_=>1};
        var cues=new List<string>();
        var wants=new List<string>();
        if(option>=2&&option<=5)wants.Add(Goals[option]);
        if(option is 6 or 8){
            if(Has(r,"树痕之盔")){
                cues.Add("到「走过萨米的臂膀」选戴上头盔。");
            }else if(TabletFloor(r)>=0){
                cues.Add(TabletFloor(r)==level?"已宣告伤痕和空无。核对右侧新命运，木裂前兆选搜索营地。":"早先已记宣告，请核对树痕之盔是否已拿。");
                if(TabletFloor(r)==level&&level<=5)wants.Add("木裂前兆");
            }else if(Has(r,"空无")&&Has(r,"伤痕")){
                cues.Add("五层倒数第三格之前用伤痕和空无宣告。核对右侧新命运，木裂前兆选搜索营地。");
                if(level<=5)wants.Add("木裂前兆");
            }else if(level<=5){
                wants.Add(KeyNodes.Lost);
                cues.Add("失与得找坍缩值 +4 选项，拿空无和伤痕。"+(level==5?"核对是否还来得及宣告。":""));
                cues.Add(SamiEnvironment.Collapse(r,4,"选 +4"));
            }
        }
        if(option is 7 or 8){
            if(Has(r,"维度流质"))cues.Add("已记维度流质，核对结局分支。");
            else if(Has(r,"无垠赠礼"))cues.Add("已有无垠赠礼，先为第六层留战力。");
            else if(Has(r,"路网")){
                int picked=NetworkFloor(r);
                if(picked>=2&&picked<level-1&&level<=5)cues.Add("已过路网标记层，核对无垠赠礼。错过悲观者囚笼无法再开这条线。");
                else{
                    bool here=picked>=2&&level==picked+1;
                    cues.Add("核对"+(here?"本层":"拿路网的下一层")+"底路，紧急作战接命运所指，两格都无纵向通路。悲观者囚笼选捧起祭坛上的花。");
                    if(here&&level==5)cues.Add("底路可能覆盖戴盔事件。");
                    if(here)cues.Add(SamiEnvironment.Collapse(r,3,"拿无垠赠礼"));
                    if(level<=5&&level!=picked)wants.Add("悲观者囚笼");
                }
            }else if(level<=4){
                wants.Add(KeyNodes.Scout);
                cues.Add("先行一步选「征求凛视的意见」拿路网，后续战斗会增敌。");
            }else cues.Add("已到五层或更深，先核对路网与无垠赠礼，不能保证还能开线。");
        }
        if(option==4)cues.Add(TreeEntryNote);
        if(option==3&&r.MerchantGone){
            wants.Clear();
            cues.Add("行商已离开，本局后续商店没有商品。改按沿途收益选路。");
        }
        return new(Goals[option],wants.ToArray(),string.Join("",cues),option==9);
    }
    internal const string TreeEntryNote="进入深埋迷境还要留 1 点抗干扰。";
    // The returned adjacency is directed. The order of stored arrays has no
    // meaning. A dotted vertical can be taken in either direction once.
    internal static (int To,bool Vertical)[][] Graph(Board b,RouteChanges? trial=null,bool includePassed=false){
        var links=b.nodes.Select(_=>new HashSet<(int To,bool Vertical)>()).ToArray();
        foreach(var edge in trial!=null&&trial.For(b)?trial.Lines(includePassed):b.edges){
            int a=edge[0],z=edge[1];
            if(a==z||b.nodes[a].manual||b.nodes[z].manual)continue;
            var u=b.nodes[a];var v=b.nodes[z];
            if(SamiLinks.IsVertical(b,edge)){
                if(u.col!=v.col||Math.Abs(u.y-v.y)<.02||b.nodes.Any(t=>t!=u&&t!=v&&t.col==u.col&&
                    t.y>Math.Min(u.y,v.y)&&t.y<Math.Max(u.y,v.y)))continue;
                links[a].Add((z,true));links[z].Add((a,true));
            }else{
                if(u.col==v.col||Math.Sign(v.x-u.x)!=Math.Sign(v.col-u.col))continue;
                if(u.x>v.x)(a,z)=(z,a);
                links[a].Add((z,false));
            }
        }
        return links.Select(x=>x.OrderBy(e=>e.To).ToArray()).ToArray();
    }
    static bool Critical(Run r){
        var s=(r.Balance("目标生命值")??"").Replace('／','/').Split('/');
        return int.TryParse(s[0],out var h)&&h is >=0 and <=2;
    }
    internal static Result Solve(Board b,Run r,MemoryReport report,int start,int option,int? budget,bool useMemory=true,RouteChanges? trial=null,Func<string,int>? adjust=null){
        var goal=Goal(r,b.floor,option);
        if(budget is <0 or >99)budget=null;
        Result No(string message)=>new(goal,budget,null,null,message,false,false);
        bool Passed(int i)=>trial!=null&&trial.For(b)&&trial.Passed(i);
        if(Passed(start))return No("起点已标记走过，先恢复该格或换起点。");
        if(!b.Valid()||b.template!="sami"||b.nodes.Count>36||b.edges.Count>90||
           (trial!=null&&trial.For(b)?!trial.Lines().Any():b.edges.Count==0))
            return No("缺少可靠连线，暂不规划。");
        bool compare=start==Entrances&&CanCompare(b);
        if(!compare&&(start<0||start>=b.nodes.Count||b.nodes[start].manual))
            return No("点图中所在节点，再点「从这里走」。");
        var graph=Graph(b,trial);
        var gates=CampaignGates.Find(b,r,start,goal,graph,EndingRoute.Recorded(r,"2.1",TabletFloor(r)),NetworkFloor(r));
        // Skipping a neighbour removes it from the search, not from the physical map.
        if(gates.Via>=0&&goal.Want.Contains("悲观者囚笼")&&trial!=null&&trial.For(b)&&trial.Skipped>0){
            var physical=CampaignGates.Find(b,r,start,goal,Graph(b,trial,true),EndingRoute.Recorded(r,"2.1",TabletFloor(r)),NetworkFloor(r));
            if(physical.Via!=gates.Via||!physical.Nodes.SetEquals(gates.Nodes))gates=new(new(),"");
        }
        int root=start;
        if(compare){
            // A transient choice before entering the floor. Charge and value
            // the entrance just like a regular move. Never add edges to b.
            root=graph.Length;
            int first=b.nodes.Min(n=>n.col);
            graph=graph.Append(Enumerable.Range(0,root).Where(i=>b.nodes[i].col==first&&!Passed(i))
                .Select(i=>(To:i,Vertical:false)).ToArray()).ToArray();
        }
        bool low=Critical(r)||goal.HoldRisk;
        bool campaign=goal.Label is "二结局" or "三结局" or "连打准备"||option==0&&EndingRoute.Active(r);
        bool stick=Has(r,"北方拓荒者拐杖"),coupon=Has(r,"指路藤偶");
        int? gold=r.GoldOverride??(r.WindowOwns("源石锭")?r.AutoNumber("源石锭"):b.gold);
        int capLoss=SamiEnvironment.Loss(r),markup=SamiEnvironment.Shop(r);
        // Conservative purchasing power for ordinary wares. Special prices
        // and stock are unknown until the merchant is opened.
        var wallet=LunchCoach.Purse(r,gold);
        int? spending=wallet.Spendable*100/(100+25*markup);
        var labels=new (string key,string name,bool uncertain)[b.nodes.Count];
        for(int i=0;i<b.nodes.Count;i++){
            string key=b.nodes[i].type,display=key;
            bool guess=key==KeyNodes.Mystery;
            if(guess){
                display="非战斗？";
                if(useMemory&&!report.Altered&&!b.rewrite&&report.Hints.GetValueOrDefault(i)is {} h){
                    if(h.Recall!=""){key=h.Recall;display=KeyNodes.Brief(key)+"（曾见）";guess=false;}
                    else if(h.Lead!=""&&h.Basis.StartsWith("常规路线")&&PublicRoutes.Infer(b,i).Unique==h.Lead){
                        key=h.Lead;display=KeyNodes.Brief(key)+"（规则）";guess=false;
                    }
                }
            }else if(key=="凶戾的预感"){key="作战";display="战斗？";}
            else if(key=="未知"||key==""){display="未读";key="未知";}
            else if(Catalog.Stages.Any(s=>s.name==key&&s.kind is "普通" or "紧急"))key="作战";
            labels[i]=(key,display,guess);
        }
        int Reward(string k,bool take,int remain){
            int value=k switch{
                KeyNodes.Lost=>65, KeyNodes.Shop=>r.MerchantGone?0:spending switch{>=12=>63,>=5=>43,>=0=>15,_=>36},
                KeyNodes.Tree=>take?69:8,KeyNodes.Scout=>50,
                "安全的角落"=>low?67:24,"得偿所愿"=>36,"不期而遇"=>22,"兴致盎然"=>17,
                "紧急作战"=>low?-50:19,"作战"=>low?-10:23,
                "命运所指" or "险路恶敌"=>16,KeyNodes.Mystery=>24,"未知"=>0,_=>13};
            if(stick&&remain>=4&&k is not ("紧急作战" or "作战" or "未知" or "险路恶敌"))value+=9;
            if((k is KeyNodes.Lost or KeyNodes.Tree)&&Has(r,"芽棍"))value+=low?18:8;
            return value;
        }
        bool CanSpend=budget.HasValue;
        bool amber=Has(r,"琥珀伤痕");
        bool marked=CanSpend&&trial!=null&&trial.For(b)&&trial.Marked>0;
        var credits=Enumerable.Range(0,b.nodes.Count).Select(i=>{
            var kind=marked?trial!.Credit(i):SamiCredit.None;
            return (kind,extra:kind==SamiCredit.None?null:trial!.Extra(i),win:kind!=SamiCredit.None&&trial!.OnVictory(i));
        }).ToArray();
        bool seekingFog=goal.Want.Any(KeyNodes.Important);
        int reserve=goal.Want.Length==1&&goal.Want[0]==KeyNodes.Tree?1:0;
        // Only quote a minimum for a visible target. Do not rely on rewards
        // from later nodes. Each column can contain a two-way vertical, so
        // disallow cycles even if a credit could appear to make one useful.
        bool bottom=gates.Via>=0&&gates.Nodes.Count==1&&goal.Want.Contains("悲观者囚笼")&&
            b.nodes[gates.Via].type=="紧急作战";
        string? shortage=null;
        string Missing(){
            if(shortage!=null)return shortage;
            shortage="";
            int cash=budget??0;
            if(!bottom&&(budget==null||goal.Want.Length!=1||!seekingFog||cash>=b.nodes.Count+1))return shortage;
            string want=bottom?"悲观者囚笼":goal.Want[0];
            if(!bottom&&!labels.Any(x=>!x.uncertain&&x.key==want))return shortage;
            int visits=0,min=100,vertical=100;bool refund=false;
            var reachedAt=new Dictionary<(int at,ulong column),List<(int moves,byte[] remaining)>>();
            void Visit(int i,ulong column,int moves,byte[] remaining,bool bonus){
                if((bottom?min==0&&vertical==0:min<=cash)||visits>24000)return;
                if(!reachedAt.TryGetValue((i,column),out var paths))reachedAt[(i,column)]=paths=new();
                if(paths.Any(p=>p.moves<=moves&&AtLeast(p.remaining,remaining)))return;
                paths.RemoveAll(p=>moves<=p.moves&&AtLeast(remaining,p.remaining));
                paths.Add((moves,remaining));
                if(++visits>24000)return;
                foreach(var (to,side) in graph[i]){
                    if((column&(1UL<<to))!=0)continue;
                    var (key,name,unknown)=labels[to];
                    bool found=bottom?i==gates.Via&&gates.Nodes.Contains(to):!unknown&&key==want;
                    var (credit,extras,win)=credits[to];
                    var leg=new Leg(to,side,found&&key==KeyNodes.Tree,name,unknown,0,0,credit,amber,extras,win);
                    var after=Pay(remaining,leg);
                    int count=moves+(side?1:0);
                    bool credited=bonus||credit!=SamiCredit.None;
                    if(found){
                        int need=Array.FindIndex(after,n=>n!=0);
                        if(need>=0&&(need<min||need==min&&count<vertical)){
                            min=need;vertical=count;refund=credited;
                        }
                        // Passing a hedge without entering is legal. A later
                        // hedge may be cheaper after a confirmed refund.
                        if(!leg.EnterTree||min<=cash)continue;
                        after=Pay(remaining,leg with{EnterTree=false});
                    }
                    Visit(to,(side?column:0UL)|(1UL<<to),count,after,credited);
                }
            }
            Visit(root,1UL<<root,0,Balances(b.nodes.Count),false);
            string way=vertical==0?"无需纵移":$"纵移 {vertical} 次";
            if(bottom){
                if(visits>24000)return shortage="底路分支太多，缩小到当前入口再算。";
                if(min==100)return shortage="当前可走连线没有接通三线底路，先补图核对岔口和已走标记。";
                string coins=budget==null?"余额待核，未计回补":min>cash?$"还差 {min-cash} 点":$"现有 {cash} 点够到命运";
                return shortage=$"三线底路按可见线至少留 {min} 点抗干扰（{way}），{coins}。"+
                    (refund?"已计手选回补，战斗奖励须获胜并领取。":"")+
                    "先核底路紧急能否过，命运中确认囚笼再捧花（坍缩 +3）。";
            }
            if(visits>24000||min==100||min<=cash)return shortage;
            string target=reserve==1?"去树篱并进迷境":"去"+want;
            shortage=$"按可见连线，{target}至少要 {min} 点，还差 {min-cash} 点。"+way+
                (reserve==1?"，进迷境另扣 1 点":"")+(refund?"，已计手选回补":"")+"。";
            return shortage;
        }
        var choices=new List<(string order,Path route)>();
        int[] columns=b.nodes.Select(n=>n.col).Distinct().OrderBy(c=>c).ToArray();
        int[] depth=b.nodes.Select(n=>Array.IndexOf(columns,n.col)).Append(-1).ToArray();
        int unique=0;
        const int limit=24000;
        var queue=new SortedDictionary<int,Dictionary<State,(Prefix main,Prefix safe)>>();
        void Put(State state,Prefix p){
            int level=depth[state.At]*(b.nodes.Count+1)+System.Numerics.BitOperations.PopCount(state.Seen);
            if(!queue.TryGetValue(level,out var layer))queue[level]=layer=new();
            if(!layer.TryGetValue(state,out var pair)){
                layer.Add(state,(p,p));unique++;return;
            }
            // Keep both rankings in case the decision depends on a mystery.
            layer[state]=(p.Beats(pair.main,false)?p:pair.main,p.Beats(pair.safe,true)?p:pair.safe);
        }
        void Extend(State state,Prefix path){
            var (at,money,first,gate,seen,covered)=state;
            if(path.Step!=null&&graph[at].All(e=>e.Vertical))
                choices.Add((path.Order,path.Finish(start,depth[at]-depth[root])));
            foreach(var (next,vert) in graph[at]){
                if((seen&(1UL<<next))!=0||vert&&(!CanSpend||money==0))continue;
                var (credit,extras,win)=credits[next];
                var movement=new SamiPassage(money,vert,credit,false,amber,extras,win);
                if(!movement.Valid)continue;
                int after=movement.Available;
                var (key,name,guess)=labels[next];
                bool hard=key=="紧急作战";
                bool gift=key==KeyNodes.Tree&&after>0&&CanSpend;
                for(int take=0;take<=(gift?1:0);take++){
                    var payment=movement with{Maze=take==1};
                    if(!payment.Valid)continue;
                    int left=payment.After;
                    bool target=!guess&&goal.Want.Contains(key)&&(key!=KeyNodes.Tree||take==1);
                    bool following=option==0&&EndingRoute.Active(r);
                    if(following&&(b.rewrite||b.inferred.Count>0||b.nodes[next].type==KeyNodes.Mystery||key==KeyNodes.Shop&&gold==0))target=false;
                    int flag=target&&following?1<<Array.IndexOf(goal.Want,key):0;
                    int prize=target?(campaign?140:165):0;
                    if(target&&following){
                        if(key=="不期而遇"||key==KeyNodes.Shop)prize=65;
                        if(key=="命运所指")prize=50;
                        if(key==KeyNodes.Scout&&b.floor==4)prize+=90;
                        // A repeat is another chance, not a second prerequisite.
                        if((covered&flag)!=0)prize/=5;
                    }
                    // A confirmed rebate can restore visibility, but both
                    // actual debits still trigger the collapse condition.
                    int paid=payment.Charges;
                    int price=Math.Max(0,money-left)*32+(paid>0&&left==0?18:0)+
                        (vert&&left<money&&money is 3 or 4?10:0);
                    price+=paid*capLoss*(low?23:12);
                    // A visible vertical to a second mystery preserves the
                    // ability to change plan after reveal. This is an option,
                    // never another paid or counted visit. Reserve the tree fee.
                    int alternatives=!vert&&left>=1+reserve
                        ?graph[next].Count(e=>e.Vertical&&labels[e.To].uncertain):0;
                    // For a targeted search a direct reveal saves the lateral
                    // charge compared with an otherwise identical side option.
                    int direct=seekingFog&&guess&&left>=reserve?2:0;
                    int bonus=Reward(key,take==1,movement.AtNode)+prize-price+2*alternatives+direct;
                    if(!guess && !target && !b.rewrite && b.nodes[next].type==key &&
                        !(key==KeyNodes.Shop && r.MerchantGone))bonus+=adjust?.Invoke(key)??0;
                    // Taking a dotted line for an unidentified node must not
                    // pay for itself on an assumed high-value reveal.
                    var leg=new Leg(next,vert,take==1,name,guess,alternatives,direct,credit,amber,extras,win);
                    bool hit=gate||gates.Nodes.Contains(next)&&(gates.Via<0||gates.Via==at);
                    var stateNext=new State(next,left,first<0?next:first,hit,(vert?seen:0UL)|(1UL<<next),covered|flag);
                    var prefix=new Prefix(path,leg,path.Value+bonus,path.Cautious+bonus-(guess?24:0)-2*alternatives-direct,
                        path.Risk+(hard?1:0),path.Cost+paid,path.Fog+(guess?1:0),
                        path.Targets+(target?1:0),path.Order+(char)('!'+next*2+take));
                    Put(stateNext,prefix);
                }
            }
        }
        Put(new(root,budget??0,-1,false,1UL<<root),new(null,null,0,0,0,0,0,0,""));
        while(queue.Count!=0){
            var layer=queue.First();queue.Remove(layer.Key);
            foreach(var (key,pair) in layer.Value){
                Extend(key,pair.main);
                if(!ReferenceEquals(pair.main,pair.safe))Extend(key,pair.safe);
                if(unique>limit)return No("可选路线过多，先选一个入口或缩小范围再比较。");
            }
        }
        if(choices.Count==0)return No(Missing()!=""?Missing():graph[root].Any(e=>e.Vertical)?
            (budget==null?"只见纵向通路，先核对抗干扰。":"没有可以支付的可见通路。"):"当前位置没有已确认的后续连线。");
        // Compare the furthest common horizon. A cropped dead end cannot win
        // just because its unseen continuation was implicitly treated as free.
        int depthMax=choices.Max(p=>p.route.Depth);
        if(compare&&depthMax<=1)return No("入口后没有已确认的横线，先向右补图。");
        var same=choices.Where(p=>p.route.Depth==depthMax).OrderBy(p=>p.order,StringComparer.Ordinal).Select(p=>p.route).ToArray();
        bool Gate(Path p)=>gates.Nodes.Count!=0&&gates.Uses(p);
        bool through=same.Any(Gate);
        if(depthMax==0&&same.All(p=>p.Value<=0))return No("只看到纵向岔路，先向右补图再决定是否消耗抗干扰。");
        // Identical entrances with the same best path need not sacrifice
        // options that become valuable after the first event.
        int Forward(Path p)=>compare?graph[p.First].Count(q=>!q.Vertical):0;
        Path[] Rank(bool conservative)=>same.OrderByDescending(Gate).ThenByDescending(p=>p.Value-(conservative?24*p.Uncertain+p.Steps.Sum(s=>2*s.Options+s.SearchBonus):0))
            .ThenBy(p=>p.Risk).ThenBy(p=>p.Cost).ThenBy(p=>p.Uncertain).ThenByDescending(Forward)
            .ThenBy(p=>p.Steps.Length).ThenBy(p=>p.First).ToArray();
        var rank=Rank(false);
        var originalRoute=rank[0];
        string operating=Bento.Strategy.RouteEconomy.Rank(3,rank,
            campaign||gates.Nodes.Count>0||goal.Want.Length>0||marked||b.rewrite||b.inferred.Count>0||
            trial!=null||compare||r.Done,p=>{
                if(p.Uncertain!=0||p.Cost>originalRoute.Cost||p.Entries!=0||
                    p.Risk>originalRoute.Risk||p.Targets!=originalRoute.Targets)return null;
                var seq=new Bento.Strategy.RouteEconomy.Sequence();
                foreach(var s in p.Steps){
                    string name=b.nodes[s.To].type;
                    if(name is KeyNodes.Mystery or "未知" or "凶戾的预感" or ""||b.nodes[s.To].manual)return null;
                    var key=labels[s.To].key;
                    seq.Visit(key is "紧急作战" or "作战" or "险路恶敌",key is "紧急作战" or "险路恶敌",
                        key is "安全的角落" or "得偿所愿"||key==KeyNodes.Shop&&!r.MerchantGone&&spending>=5,
                        key==KeyNodes.Scout);
                }
                return seq.Finish(p.First,p.Value,4,low,p.Cost>0&&budget-p.Cost<=1,"抗干扰");
        });
        if(Bento.Strategy.DecisionReview.On(3,Bento.Strategy.DecisionReview.Task.Route)){
            var original=rank[0];
            Bento.Strategy.DecisionReview.Path(3,rank,
                p=>!low&&p.Uncertain==0&&p.Risk<=original.Risk&&Gate(p)==Gate(original)&&p.Targets>=original.Targets
                    &&(p.Cost==0||budget.HasValue),
                p=>new(string.Join("/",p.Ids)+(p.Entries>0?"/tree":""),"walk",p.Cost,p.Value,budget.HasValue?p.Balance(budget.Value):null,
                    Risk:p.Risk,Detail:string.Join("/",p.Steps.Select(x=>x.Name))),goal.Label,b.floor);
        }
        var best=rank[0];var sure=Rank(true)[0];
        var alternate=rank.FirstOrDefault(p=>p.First!=best.First);
        // The current run may need one particular event, not just any
        // Fate. Never spend signal to leave its branch on a changing frame.
        int watch=-1;
        if(gates.Nodes.Count==0&&goal.Want.Length==1&&goal.Want[0]=="悲观者囚笼"&&b.floor is >=3 and <=5&&
           b.floor==r.Floor&&NetworkFloor(r)+1==b.floor&&!r.Ignores(b.floor)&&
           b.inferred is {Count:0}&&!b.nodes.Any(n=>n.manual)&&
           !(trial!=null&&trial.For(b)&&(trial.Count>0||trial.Skipped>0||trial.Marked>0))){
            if(b.rewrite){
                // Hold only an avoidable detour *away* from the bottom.
                // A paid descent may itself be the only route to that exit.
                bool LowerExit(int i)=>b.nodes[i].type=="命运所指"&&
                    b.nodes.Any(n=>n.type=="命运所指"&&n.col==b.nodes[i].col&&n.y<b.nodes[i].y-.02)&&
                    !b.nodes.Any(n=>n.col==b.nodes[i].col&&n.y>b.nodes[i].y);
                if(best.Vertical>0&&!best.Ids.Any(LowerExit)&&rank.Any(p=>p.Cost==0&&p.Ids.Any(LowerExit)))
                    return No("地图仍在改写。另有不花抗干扰的连线通往不同的命运，先别纵移。等提示消失后重读，再核对底路。");
            }else watch=CampaignGates.ScoutFight(b,graph);
        }
        bool Scout(Path p)=>watch>=0&&p.Cost==0&&p.Ids.Contains(watch)&&p.Ids.Contains(graph[watch][0].To);
        var scoutRoute=watch<0?null:rank.FirstOrDefault(Scout);
        bool preserve=scoutRoute!=null&&!low&&best.Vertical>0&&!best.Ids.Contains(watch)&&best.Targets==0&&scoutRoute.Uncertain==0;
        if(preserve){
            alternate=best;
            best=scoutRoute!;
        }
        bool tie=operating==""&&!preserve&&alternate!=null&&best.Value==alternate.Value&&Gate(best)==Gate(alternate);
        bool guessMatters=best.Uncertain>0&&sure.First!=best.First;
        if(preserve)guessMatters=false;
        else if(guessMatters&&!tie)alternate=sure;
        bool cropped=choices.Any(p=>p.route.Depth<depthMax);
        string checkShop=gates.Nodes.Count==0?CampaignGates.CheckShop(b,r,start,goal,NetworkFloor(r),trial):"";
        string Explain(Path p,bool toGoal=false){
            var notes=new List<string>();
            if(!toGoal&&p==best&&operating!="")notes.Add(operating);
            if(scoutRoute!=null&&Scout(p))
                notes.Add("底部战斗尚未揭晓。不用纵移也可保留通往最下方命运的分支。先核能否接战，揭晓后再看是否为紧急，别急着改写。");
            else if(scoutRoute!=null&&p==alternate&&preserve)
                notes.Add("这条路线会花抗干扰绕开待核的底部战斗，先确认目标。");
            if(bottom&&Gate(p)&&!p.Replenished&&p.Vertical>0&&p.Entries==0){
                var other=p==best?alternate:best;
                if(other!=null&&Gate(other)&&other.Cost==0&&!other.Replenished){
                    string view=other==alternate?"备选":"主线";
                    string detour=p.Steps.First(s=>s.Vertical).Name;
                    notes.Add($"这条经{detour}的走法要花 {p.Cost} 点。{view}也接同一处命运，不用花抗干扰。");
                }
            }
            if((bottom||p.Targets==0)&&Missing()!="")notes.Add(Missing());
            string environment=SamiEnvironment.Travel(r,b.floor,p.Cost);
            if(environment!="")notes.Add(environment);
            if(b.floor==7&&(p.Steps.Any(l=>labels[l.To].key==KeyNodes.Shop)||
                start>=0&&labels[start].key==KeyNodes.Shop))
                notes.Add(SamiEnvironment.Rebuild(r,budget,gold));
            if(b.floor is 5 or 6&&Has(r,"维度流质")&&budget is int cash&&cash>=3&&p.Balance(cash)<3)
                notes.Add("这条路线会动用重构所需的 3 点。若打算过载，先看能否省一次纵移或跳过迷境。");
            if(p.Replenished){
                notes.Add($"手选密文试算，共扣 {p.Cost} 次。先付纵移，非战斗格按宣告顺序回补，再付入洞费。");
                if(p.Steps.Any(s=>s.OnVictory))notes.Add("战斗格假设胜利并领取密文遗赠。放弃领取请清除该格回补再算。");
            }
            if(checkShop!="")notes.Add(checkShop);
            else if(Gate(p))notes.Add(gates.Text);
            else if(through)notes.Add("这条备选绕开了结局候选，可能断线。");
            else if(gates.Nodes.Count>0)notes.Add(bottom?"本条未经过底路，先补图核对分支。":"有结局候选但本段不能确认走通，先补图核对。");
            if(budget==null)notes.Add("抗干扰待核，先按不纵移、不进迷境算。");
            if(!toGoal&&compare&&tie)notes.Add($"这个入口能直达第二列的 {Forward(p)} 格。");
            if(p.Risk>0)notes.Add("途中有紧急作战，进场前核对阵容。");
            int scout=Array.FindIndex(p.Steps,s=>labels[s.To].key==KeyNodes.Scout);
            if(scout>=0){
                var following=p.Steps.Skip(scout+1);
                bool fight=following.TakeWhile(s=>!s.EnterTree).Any(s=>labels[s.To].key is "作战" or "紧急作战" or "险路恶敌");
                notes.Add((fight?"派人前先给下一战留好开局和守线人手。":"若选派遣，干员会暂时离队。")+
                    (following.Any(s=>s.EnterTree)
                        ?"进迷境也可能触发归队。先付入洞费用，归队时才补抗干扰，到账后重算。"
                        :"归队时才补抗干扰，不能预支。"));
            }
            if(p.Uncertain>0)notes.Add("问号未按具体奖励计入。");
            if(p.Steps[0].Options>0&&!p.Steps.Skip(1).Take(1).Any(s=>s.Vertical))
                notes.Add("首步旁有纵连问号，先看揭晓再决定是否花点。");
            if(!toGoal&&guessMatters&&!tie)notes.Add(p==best?"若问号收益很低，改看备选。":"按问号低收益试算。");
            if(goal.Want.Length>0&&p.Targets==0&&!Gate(p)&&checkShop==""&&Missing()=="")notes.Add(NoTarget);
            if(p.Steps.Any(s=>labels[s.To].key==KeyNodes.Shop)){
                if(!r.MerchantGone&&wallet.Reserve>0)notes.Add(wallet.Status);
                if(!r.MerchantGone&&markup!=0)notes.Add(markup==1?"泛社会悖论使货价提高 25%。":"泛文明悖论使普通货价提高 50%，稀有商品可能翻倍。");
                if(r.MerchantGone){
                    if(goal.Label!=KeyNodes.Shop)notes.Add("行商已离开，只借路。");
                }else if(gold is <5){
                    notes.Add("锭少，先看货架。已解锁且有把握打"+(b.floor<4?"长期试用":"自然条款")+
                        "时才考虑降价，胜后本局后续商店会空。");
                }
                int shop=Array.FindIndex(p.Steps,s=>labels[s.To].key==KeyNodes.Shop);
                if(!r.MerchantGone&&b.floor is >=2 and <=8&&budget is int available&&
                    (graph[p.Steps[shop].To].Any(a=>a.Vertical)||p.Balance(available)<=2)){
                    int arrival=p.Balance(available,shop+1);
                    if(arrival<6||Has(r,"琥珀伤痕"))
                        notes.Add("进店预计余 "+arrival+" 点。若有设备维护装置，可补 1 点，原价 12 锭。"+
                            (spending is <12?"可用锭按现有加价估计不足，先核对折扣。":"")+"到账后重算，当前未计。");
                    if(arrival<=4){
                        notes.Add("想补 2 点时先比价。宁静泉流还加 3 生命上限和 3 希望，全自动维修台会加 2 坍缩。以本店货架为准。");
                        notes.Add(SamiEnvironment.Collapse(r,2,"买维修台"));
                    }
                    else if(arrival==5&&!amber)
                        notes.Add("通常再加 1 点就满。买宁静泉流时还要看是否需要生命上限和希望。");
                }
            }
            if(Has(r,"芽棍")&&p.Steps.Any(s=>labels[s.To].key is KeyNodes.Tree or KeyNodes.Lost))
                notes.Add("芽棍在进入树篱或失与得时加 2 护盾，不用为了护盾再进迷境。");
            if(coupon&&p.Vertical>0)notes.Add("指路藤偶有三成概率免纵移消耗，先按全额预留。");
            if(p.Steps.Any(s=>labels[s.To].key==KeyNodes.Tree&&!s.EnterTree))
                notes.Add("只经过树篱时选择离开，未计入迷境的收益。");
            if(p.Entries>0&&Has(r,"流浪术师的怀乡")){
                notes.Add("流浪术师的怀乡在进入深埋迷境时才减 3 坍缩。");
                notes.Add(SamiEnvironment.Collapse(r,-3,"进一次迷境"));
            }
            if((p.Cost>0||p.Replenished)&&budget is int amount){
                int remaining=p.Balance(amount);
                string from=View(amount),to=View(remaining);
                if(from!=to)notes.Add(p.Replenished?$"常规视野从{from}变为{to}。":$"只计通行消耗，常规视野从{from}降至{to}。");
                if(amber&&(amount>6||remaining>6))notes.Add($"琥珀伤痕 · 超出 6 的点数还剩 {Math.Max(0,remaining-6)}。生命和攻击额外加成从 {8*Math.Max(0,amount-6)}% 变为 {8*Math.Max(0,remaining-6)}%。");
                if(stick){
                    // The threshold is checked on entry. A subsequent maze
                    // fee must not remove the benefit from entering a hedge.
                    int at=amount,coin=0,miss=0;
                    foreach(var step in p.Steps){
                        var pay=step.Payment(at);
                        string k=labels[step.To].key;
                        if(!step.Guessed&&k is KeyNodes.Lost or KeyNodes.Tree or KeyNodes.Scout or KeyNodes.Shop or
                                "不期而遇" or "安全的角落" or "得偿所愿" or "兴致盎然" or "命运所指"){
                            if(pay.AtNode>=4)coin+=2;
                            else if(pay.Available<4)miss++;
                        }
                        at=pay.After;
                    }
                    if(coin>0)notes.Add($"拐杖 · 进已知非战斗格预计共加 {coin} 锭，未预支。");
                    if(miss!=0)notes.Add($"拐杖 · 有 {miss} 个非战斗格到达时低于 4 点，拿不到每格 2 锭。");
                }
                if(p.Cost>0&&Has(r,"仪式铃"))notes.Add($"仪式铃实际掉点时每次回 1 生命，最多回 {p.Cost}，受生命上限限制。");
            }
            if(budget is int initial&&p.Balance(initial)<=1&&Has(r,"“盲目”"))notes.Add("盲目的随机补给未计入可用点数。");
            if(cropped&&!toGoal)notes.Add("较早断线的分支需向右补图。");
            return string.Concat(notes);
        }
        var result=new Result(goal,budget,best,alternate,Explain(best),tie,guessMatters,alternate==null?"":Explain(alternate));
        // Ranking across a common horizon and going to a known node are
        // distinct queries. A cropped tail is not evidence of a blocked goal.
        if(best.Targets==0&&goal.Want.Length==1&&KeyNodes.Important(goal.Want[0])&&
            b.nodes.Any(n=>n.type==goal.Want[0])){
            int index=Array.IndexOf(KeyNodes.Names,goal.Want[0]);
            var pin=SamiReach.Scan(b,r,start,budget,trial).Single(index);
            if(pin!=null&&pin.Need<=(budget??0))
                return result with{ToVisible=pin,ToVisibleNote=Explain(pin.Route,true)};
        }
        return result;
    }
}
