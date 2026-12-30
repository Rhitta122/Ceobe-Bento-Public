using static Tide.EndingBook;
namespace Tide;
internal static class EndingRoute {
    public static EndingJournal? Read(Run r)=>r.Ending?.Topic==Catalog.Topic?r.Ending:null;
    static EndingJournal Edit(Run r)=>Read(r)??(r.Ending=new(){Topic=Catalog.Topic});
    static bool Has(Run r,string item)=>item!=""&&item.Split('|').Any(option=>option.Split('+').All(k=>
        r.Bag.Any(g=>!g.used&&g.name.Trim('“','”')==k)));
    public static bool Pair(int a,int b)=>a!=b&&(a+b==3&&Math.Min(a,b)==1||
        !Catalog.Sami&&Math.Min(a,b)==3&&Math.Max(a,b)==4);
    public static int[] Selected(Run r){
        var q=Read(r);
        if(q?.Quiet==true)return Array.Empty<int>();
        if(q?.Goals.Count>0)return All.Where(b=>q.Goals.Contains(b.Id)).Select(b=>b.Id).ToArray();
        // Respect an explicit target from the existing story panel.
        if(Catalog.Sarkaz&&r.Sarkaz is {} s){
            bool[] mask={false,false,s.Second,s.Third,s.Fourth,s.Fifth};
            var old=All.Where(b=>mask[b.Id]).Select(b=>b.Id).ToArray();
            if(old.Length>0)return old;
        }
        return Array.Empty<int>();
    }
    public static bool Active(Run r)=>!r.Done&&Read(r) is {Quiet:false,Goals.Count:>0};
    // Only a newly recorded, branch-specific possession can imply intent.
    // OCR candidates, existing saves and purchases with optional use do not.
    public static HashSet<string> Possessions(Run r)=>r.Bag.Where(g=>!g.used).Select(g=>g.name.Trim('“','”')).ToHashSet();
    public static bool SyncConfirmed(Run r,HashSet<string> before){
        if(r.Done||Read(r)?.Quiet==true)return false;
        var added=Possessions(r);added.ExceptWith(before);
        if(added.Count==0)return false;
        string[] keys=Catalog.Sami?new[]{"树痕之盔","路网|无垠赠礼","维度流质"}:
            Catalog.Sarkaz?new[]{"巴别塔誓言","先知长角|时与光","片瓣|阿纳萨羯磨","无终之钥"}:
            Catalog.Sui?new[]{"隐蝶墨|墨化残碑","云与漆","无墨长卷","追忆仪|小磨唧|小磨叽"}:
            new[]{"","怦然信标","谒日之祈|祭日之契"};
        var current=Selected(r);
        var found=Enumerable.Range(2,keys.Length).Where(id=>keys[id-2].Split('|').Any(k=>k!=""&&added.Contains(k))
            &&!current.Contains(id)&&!current.Any(n=>Pair(n,id))&&Block(r,All[id-1])=="").ToArray();
        if(found.Length==0||found.Any(i=>found.Any(j=>Pair(i,j))))return false;
        Set(r,current.Concat(found).ToArray());
        return true;
    }
    public static int Progress(Run r,Branch b){
        int k=0;
        for(int i=0;i<b.Steps.Length;i++)
            if(Has(r,b.Steps[i].Item)||Read(r)?.Marks.ContainsKey(b.Id+"."+i)==true)k=i+1;
        if(Catalog.Sami&&b.Id==2&&SamiRoute.TabletFloor(r)>0)k=Math.Max(k,2);
        return k;
    }
    public static int Recorded(Run r,string key,int fallback=-1)=>Read(r)?.Marks.GetValueOrDefault(key,fallback)??fallback;
    public static void Set(Run r,int[] ids,bool quiet=false){
        if(r.Done||ids.Distinct().Count()!=ids.Length||ids.Any(i=>!All.Any(b=>b.Id==i)||ids.Any(j=>Pair(i,j))))return;
        var q=Edit(r);
        if(Catalog.Topic=="blackflow"&&(quiet||!ids.Contains(2)||ids.Any(x=>x is not (2 or 3 or 4))||ids.Contains(4)!=q.Goals.Contains(4)))LunchCoach.ClearQuote(LunchCoach.ChainNote(r));
        q.Goals=ids.OrderBy(v=>v).ToList();q.Quiet=quiet;
        if(Catalog.Sarkaz){
            var s=r.Sarkaz??=new();
            s.Second=ids.Contains(2);s.Third=ids.Contains(3);s.Fourth=ids.Contains(4);s.Fifth=ids.Contains(5);
        }
    }
    public static void Mark(Run r,Branch b,int step,int floor){
        if(r.Done||!All.Contains(b)||step<0||step>=b.Steps.Length)return;
        var m=Edit(r).Marks;
        var key=b.Id+"."+step;
        if(m.ContainsKey(key)){
            for(int i=step;i<b.Steps.Length;i++)m.Remove(b.Id+"."+i);
        }else m[key]=floor;
    }
    public static string Block(Run r,Branch b){
        if(b.Id is not(3 or 4)||Catalog.Sami)return "";
        bool three=b.Id==3;
        int opposite=three?4:3;
        var other=All[opposite-1];
        if(Progress(r,other)>=(Catalog.Sui?2:1))return "已确认「"+other.Title+"」的互斥步骤。若记错，请先撤回或核对背包。";
        if(Catalog.Sarkaz&&Has(r,three?"片瓣|阿纳萨羯磨":"先知长角|时与光"))return "已记另一条信物，方盒与莲瓣互斥。";
        if(Catalog.Sui&&Has(r,three?"无墨长卷":"云与漆"))return "已记另一条信物，分明和入卷不能兼得。";
        if(Catalog.Topic=="blackflow"&&Has(r,three?"谒日之祈|祭日之契":"怦然信标"))return "救助探险者与派人找树源冲突，请核对路线。";
        return "";
    }
    public static string Delay(Run r,Job job,int f){
        int id=job.Story.Id,k=job.Index;
        if(Block(r,job.Story) is {Length:>0} block)return block;
        if(Catalog.Sami){
            if(id==3&&k==1){
                int a=SamiRoute.NetworkFloor(r);
                if(a<2||a>4)return "先核对路网取得楼层。";
                if(f!=a+1)return f==8||f<=a?"等路网的下一常规层。":"可能已错过底路，先核对赠礼。";
            }
            if(id==4&&k is 1 or 2&&Selected(r).Contains(3)&&f!=6)
                return "三接四先等远见之构，五层前不要拿流质。";
            if(id==3&&Progress(r,All[3])>=3&&f<=5)return "流质会先把你带向永恒之尘，先核对是否还能接三。";
            if(id==4&&k==0&&r.MerchantGone)return "商店已空，改看其他掉落。";
            if(id==2&&k==2&&Recorded(r,"2.1",SamiRoute.TabletFloor(r)) is int t&&t>0&&t!=f)
                return "先核对宣告层和头盔。";
        }
        if(Catalog.Sui){
            if(id==2&&k==0&&GardenMarket.Ingots(r)<30&&!Has(r,"寅诗壶"))return "常规价还差锭，先补到 30 或核对替代选项。";
            if(id==3&&k==0&&GardenPlan.Active(r,true).Length<5)return "先确认有 5 名可用伺烛客。";
            if(id==4&&k==0&&GardenData.Life(r) is not >5)return "先核生命，按原价购买后须有余量。";
            if(id==5&&k==0&&Selected(r).Contains(2)&&Progress(r,All[1])==0)return "先换隐蝶墨，再点睛清空锭。";
        }
        if(Catalog.Topic=="blackflow"&&id==4&&k==0&&f<=2&&r.Gold<10)return "先补到 10 锭。";
        if(!job.Now.Here(f)){
            if(Catalog.Sui&&job.Now.From==9)return "进入岁兽残识后核对。";
            if(Catalog.Sarkaz&&job.Now.From==9)return "进入指定诡谲断章后核对。";
            if(Catalog.Sami&&f==8||Catalog.Sui&&f>=9||Catalog.Sarkaz&&f==9)return "回到常规区域再判断。";
            return f>job.Now.Until?"已过常规窗口，请核对背包或手动补记。":"等第 "+job.Now.From+" 层。";
        }
        return "";
    }
    public static IEnumerable<Job> Pending(Run r,int floor,bool nowOnly=true){
        foreach(int id in Selected(r)){
            var b=All[id-1];int i=Progress(r,b);
            // On entering an interlude with the horn, check the named event.
            // Do not mark the refresh, payment or relic as completed.
            if(Catalog.Sarkaz&&id==3&&i==1&&floor==9)i=2;
            if(i>=b.Steps.Length)continue;
            if(id==3&&i==2&&LunchCoach.ChainNote(r)?.WithoutTuning==true)continue;
            var job=new Job(b,i,b.Steps[i]);
            if(!nowOnly||Delay(r,job,floor)=="")yield return job;
        }
    }
    public static string Chain(Run r){
        var ids=Selected(r);
        if(ids.Length==0)return Read(r)?.Quiet==true?"仅提醒":"随缘探索";
        return string.Join(" → ",ids.Select(id=>id+" "+All[id-1].Title));
    }
    public static string[] Wants(Run r,int f){
        var jobs=Pending(r,f);
        return jobs.SelectMany(x=>x.Now.Nodes.Split('|')).Where(x=>x.Length!=0).Distinct().ToArray();
    }
    public static string Next(Run r,int f){
        var jobs=Pending(r,f,false).OrderBy(v=>Delay(r,v,f)!="").ThenBy(v=>v.Now.Until).ToArray();
        if(jobs.Length==0&&Selected(r).Length==0)return Chain(r)+"　·　未指定结局路线";
        if(jobs.Length==0)return "已标记各步，最终以游戏结算为准。";
        string Line(Job j){
            var id=j.Story.Id;
            if(f==r.Floor&&Block(r,j.Story)==""&&LunchCoach.EndingScene(r,id) is {} s)
                return id+" · 若已进"+s.name+(s.id=="ro5_dv_5"?"，战后核对云与漆":s.id=="ro5_b_8"?"，战后核对小磨唧":"，先核本场部署");
            return id+" · "+j.Now.Task+(Delay(r,j,f) is {Length:>0} d?"　"+d:"");
        }
        return string.Join("　/　",jobs.Take(3).Select(Line));
    }
    public static SamiRoute.Aim IceGoal(Run r,int f){
        var ids=Selected(r);
        return new(ids.Length>1?"连打准备":ids[0]+" 结局",Wants(r,f),Next(r,f),false);
    }
    public static GardenPlan.Option? Garden(Run r,Board b,int i){
        if(!Active(r)||b.rewrite||r.Floor!=b.floor)return null;
        var n=b.nodes[i].type;
        var ids=Selected(r);
        if(ids.Contains(3)&&Progress(r,All[2])==0&&n=="指点迷津"&&GardenPlan.Active(r,true).Length<5)
            return new(i,0,118,"先补可用伺烛客，5 人后再看是非境的执棋。");
        if(ids.Contains(4)&&Progress(r,All[3])>=2&&b.floor==10&&n=="杂疑")
            return new(i,0,125,"今昔境可补人入卷。末狩前优先核对卷内治疗、阻挡和输出。");
        if(ids.Contains(5)&&Progress(r,All[4])>=2&&r.BossGoal is "ro5_b_9_e" or "ro5_b_10_b"&&
            GardenEnding.Route(r,b,i) is {} hard)return hard;
        var j=Pending(r,b.floor).FirstOrDefault(x=>x.Now.Accept(n));
        if(j!=null){
            if(n=="抉择"&&GardenMarket.Ingots(r)==null&&!Has(r,"寅诗壶"))return null;
            if(n is "作战" or "紧急作战"&&GardenData.Life(r) is not >2)return null;
            return new(i,0,n is "作战" or "紧急作战"?70:164,j.Story.Title+" · "+j.Now.Task+"。"+j.Now.Advice);
        }
        return null;
    }
    // A full left-sector match permits an exit hint only. The right island
    // may be vertically offset. Never invent a corridor or an exit subtype.
    internal static HashSet<Spot> ExitHints(Board b,bool allFloors=false){
        var none=new HashSet<Spot>();
        if((!allFloors&&b.floor is not(1 or 2))||b.floor is <1 or >5||!b.auto||b.rewrite||b.inferred.Count!=0||!b.Valid())return none;
        var tpl=Catalog.Maps.FirstOrDefault(x=>x.id==b.template&&x.floor==b.floor);
        if(tpl==null)return none;
        int left=b.nodes.Min(s=>s.col);
        var main=b.nodes.Where(s=>s.col-left<tpl.columns).ToArray();
        int top=main.Min(s=>s.row);
        int Code(int row,int col)=>row*tpl.columns+col;
        int Point(Spot s)=>Code(s.row-top,s.col-left);
        int Id(int[] p)=>Code(p[0],p[1]);
        (int,int) Key(int a,int c)=>a<c?(a,c):(c,a);
        var topology=tpl.edges.Select(e=>Key(Id(e[0]),Id(e[1]))).ToHashSet();
        var footprint=tpl.edges.SelectMany(e=>e).Select(Id).ToHashSet();
        if(main.Length!=footprint.Count||!footprint.SetEquals(main.Select(Point))||main.Any(s=>s.manual))return none;
        var seen=new HashSet<(int,int)>();
        foreach(var e in b.edges){
            var u=b.nodes[e[0]];var v=b.nodes[e[1]];
            if(main.Contains(u)!=main.Contains(v))return none;
            if(main.Contains(u))seen.Add(Key(Point(u),Point(v)));
        }
        if(!topology.SetEquals(seen))return none;
        return main.Where(s=>!s.current&&s.type is "未知" or "终点" or "未知的诡秘"&&tpl.terminals.Any(t=>Id(t)==Point(s))).ToHashSet();
    }
    // No movement through disconnected sectors, no inferred shortcuts.
    public static string Flow(Run r,Board b){
        if(!b.Valid()||b.rewrite||b.floor!=r.Floor||!Active(r))return "";
        if(LunchCoach.ChainLocked(r))return "已保护证据，本战不能离开。先完成战斗，转层后重核资源。";
        if(LunchCoach.PursuitHere(r,b)){
            string prepay=b.nodes.Any(n=>!n.current&&n.type=="羽瞰点")
                ?" 去程可能缺行动力，不能预支羽瞰点的首访回复。":"";
            return LunchCoach.PursuitNotice+prepay;
        }
        var jobs=Pending(r,b.floor).ToArray();
        if(jobs.Length==0)return Next(r,b.floor);
        var exits=jobs.Any(j=>j.Key=="4.0")?ExitHints(b):new HashSet<Spot>();
        var src=b.nodes.FindIndex(x=>x.current);
        if(src<0)return "标记当前位置后再算步行路线。";
        if(b.nodes[src].type=="险路小径"&&(!LunchCoach.Declined(LunchCoach.Read(r),b)||!LunchCoach.SameTrail(r,b)))
            return "小径可以直接离开。若已选自寻出路，在本局参谋的路线页确认。";
        bool fromTrail=b.nodes[src].type=="险路小径";
        if(fromTrail&&LunchCoach.VerifyFirst(r))return "位置或余额已变，请核对资源和加工品余次。";
        if(fromTrail&&LunchCoach.Stat(r,"行动力",false,99)==0)return "行动力为 0。先处理追猎风险，再核对行动力和位置。";
        if(jobs.Any(j=>j.Key=="4.0")&&b.nodes[src].type=="险路尽头")return "已到险路尽头，留 10 锭救探险者，确认谒日之祈后再离开。";
        var prev=new Dictionary<int,int>{{src,-1}};var q=new Queue<int>();q.Enqueue(src);
        while(q.Count>0){
            int at=q.Dequeue();
            if(at!=src&&(exits.Contains(b.nodes[at])||b.nodes[at].type is "险路恶敌" or "险路尽头" or "险路小径" or "终点"))continue;
            foreach(var e in b.edges.Where(e=>e.Contains(at)&&!b.inferred.Any(g=>g.Contains(e[0])&&g.Contains(e[1])))){
                int j=e[0]+e[1]-at;
                if((fromTrail||b.template!="")&&Math.Abs((long)b.nodes[at].row-b.nodes[j].row)+Math.Abs((long)b.nodes[at].col-b.nodes[j].col)!=1)continue;
                if(prev.TryAdd(j,at))q.Enqueue(j);
            }
        }
        var spent=new HashSet<int>();var hostile=new HashSet<int>();
        foreach(int j in prev.Keys)if(LunchCoach.JobSpent(r,b,b.nodes[j],out bool fight)){
            spent.Add(j);if(fight)hostile.Add(j);
        }
        bool here=LunchCoach.LocalMap(r,b);
        var prior=here?LunchCoach.PriorScoutStops(r,b):null;
        var routes=new List<(int score,string text)>();
        foreach(var job in jobs){
            if(job.Key=="4.1")continue;
            foreach(int i in prev.Keys.Where(i=>i!=src)){
                if(spent.Contains(i))continue;
                string n=b.nodes[i].type;
                if(job.Key=="4.0"&&exits.Contains(b.nodes[i])&&!prev.Keys.Any(x=>b.nodes[x].type=="险路尽头"))n="险路尽头";
                if(!job.Now.Accept(n)||job.Key=="2.0"&&(n=="诡意行商"&&(b.floor>3||r.MerchantGone||r.Gold==0)||n=="不期而遇"&&b.floor<2))continue;
                if(job.Key=="2.1"&&b.floor!=5)continue;
                var path=new List<int>();
                for(int j=i;j!=src;j=prev[j])path.Add(j);
                path.Reverse();
                int gain=path.Count(j=>!spent.Contains(j)&&b.nodes[j].type is ("得偿所愿" or "安全的角落" or "诡意行商"));
                int score=(job.Now.Until==b.floor?100:40)+Math.Min(4,gain)*2-path.Count*5;
                string pos(int j)=>$"{b.nodes[j].row+1}行{b.nodes[j].col+1}列";
                bool possible=exits.Contains(b.nodes[i]);
                string aim=possible?"出口候选，核对是否为险路尽头":n;
                string cost=job.Key=="4.0"?"救人留 10 锭，避开险路小径。":$"沿途补给候选 {gain} 格，另核行动力。";
                if(path.Any(hostile.Contains))cost+="需先打流窜居民，战后重读。";
                string Budget(){
                    if(LunchCoach.VerifyFirst(r))return "位置或资源已变。";
                    if(LunchCoach.Stat(r,"行动力",false,99) is not int ap)return "行动力待核。";
                    // This path follows unique BFS predecessors. A scout can
                    // refund the step just taken, never one we cannot afford.
                    int restored=0;
                    foreach(int j in path){
                        if(ap<=0)return "步行可能缺行动力。";
                        ap--;
                        var tile=b.nodes[j];
                        if(prior!=null&&tile.type=="羽瞰点"&&(!spent.Contains(j)||hostile.Contains(j))&&
                           !prior.Contains(LunchCoach.Position(tile))&&LunchCoach.ScoutMatches(r.Map!,tile)){
                            ap++;restored++;
                        }
                    }
                    return restored==0?"":"按首访羽瞰点回 "+restored+" 行动力，抵达后核对。";
                }
                string budget=Budget();
                routes.Add((score-(possible?20:0),$"{job.Story.Id} 结局 · {pos(i)} {aim}，沿线 {path.Count} 格。"+budget+cost+"走法见本局参谋。"));
            }
        }
        string caution=jobs.Any(j=>j.Key=="4.1")?"熄日余径须用加工品跨区。":"";
        if(hostile.Any(i=>b.nodes[i].type=="先行一步")&&jobs.Any(j=>j.Now.Accept("先行一步")))
            caution+="被占的先行一步不能派遣。";
        return caution+(routes.Count>0?routes.OrderByDescending(v=>v.score).First().text:"当前未找到可步行抵达的目标。");
    }
}
