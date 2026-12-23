using static Tide.AnnualStudy;
namespace Tide;

// Whole submissions are indivisible. The test replays only the pre-reveal
// geometry that the live reader can express. Even a verified missing stroke
// is unknown during live use. The held-out split is opened only on final data.
internal static class AnnualTests{
    internal static void Check(Action<bool,string> test,string path){
        bool file=File.Exists(Path.Combine(AppContext.BaseDirectory,"data","sami","year-study.json"));
        test(!file||Ready,"年度样本 · 标识、分 P、时长、清理和校验值");
        if(Data is not Book book)return;
        var source=book.parts.First();
        var floorModel=FloorStudy.Current;
        File.WriteAllText(Path.Combine(path,"floor-validation.json"),JsonSerializer.Serialize(new{Digest,floorModel}));
        test(floorModel!=null&&(!book.final?floorModel.Locked==null&&!floorModel.Enabled:floorModel.Locked!=null),
             "同层提示 · 预览中绝不启用留出结论");
        var baseline=new FloorStudy.Metrics(15,50,23,13,.7,.7,10,6);
        var better=baseline with{Brier=.65,EqualBvBrier=.66,TopTwo=11};
        var pass=new FloorStudy.Test(baseline,better);
        var no=pass with{Context=better with{TopTwo=9}};
        var l=new FloorStudy.Level(new[]{.4,.25,.15,.1,.1},15);
        var fixture=new FloorStudy.Model(Enumerable.Repeat(l,4).ToArray(),pass,pass);
        test(fixture.Enabled&&!(fixture with{Locked=no}).Enabled&&!(fixture with{Dev=no}).Enabled&&
             !(fixture with{Locked=pass with{Context=better with{EqualBvBrier=.701}}}).Enabled&&
             FloorStudy.Adjust(l,1)[0]>0,"同层提示 · 按稿和按格复核，候选退步停用，已见类别不归零");
        Book Bad(Part p)=>book with {parts=book.parts.Select(r=>r==source?p:r).ToArray()};
        test(Valid(book)&&!Valid(Bad(source with {gaps=1}))&&!Valid(Bad(source with {removed=false}))&&
            !Valid(Bad(source with {reachedEof=false}))&&!Valid(Bad(source with {bv="https://example.com/"}))&&
            !Valid(book with {stats=book.stats with {temporary=book.stats.temporary+1}}),
            "年度样本 · 缺帧、留片、未读完、非法片号或统计不一致时拒绝加载");
        test(Time(0)=="00:00"&&Time(43.25)=="00:43.25"&&Time(4021.5)=="1:07:01.5"&&
             (source with {part=2}).Url(92.5).EndsWith("?p=2&t=92"),"原片链接 · 保留分 P 和小数时码，链接向前取整");
        var unit=new Cell(2,1,"??","1","11","21",KeyNodes.Scout,10,12,true,2);
        Example E(int k,string label,int part=1)=>new(source with {bv="BV"+k.ToString("0000000000"),part=part},unit with {label=label});
        var pattern=unit.Pattern;
        string scout=KeyNodes.Scout,shop=KeyNodes.Shop,ctrl="不期而遇";
        FilmStudy.Hint? Q(params Example[] xs)=>Query(xs,pattern,0,new());
        var a=E(1,scout);var b=E(2,scout);var c=E(3,shop);var d=E(4,shop);
        var control=E(6,ctrl);
        control=control with {Cell=control.Cell with {shape="?战"}};
        Example[] branch={a,control};
        test(BranchExamples.Find(branch,pattern,0,new()).SequenceEqual(branch)&&
            BranchExamples.Find(new[]{a,E(1,ctrl,2)},pattern,0,new()).Length==0&&
            BranchExamples.Find(branch,pattern with {Right="?1"},0,new()).Length==0&&
            BranchExamples.Find(branch,pattern with {Left="21"},0,new()).Length==0&&
            BranchExamples.Find(branch,pattern,0,new(Choices:new(){scout})).Length==0,
            "查阅连线对照含普通节点，缺去路、来路冲突、单稿或规则冲突不展开");
        test(BranchExamples.Find(new[]{a,control with {Cell=control.Cell with {vertical="0"}}},pattern,0,new()).Length==0&&
             BranchExamples.Find(new[]{a,control with {Cell=control.Cell with {@checked=false}}},pattern,0,new()).Length==0&&
             Q(branch)?.Candidate=="","连线对照要求已知纵连一致且逐项回看，不用于增加预测票数");
        test(Q(a,a,E(1,scout,2)) is { Candidate:"", Evidence:not null }&&Q(a,b)?.Candidate==scout&&
             Q(a,b,c)?.Candidate==scout&&Q(a,b,c,d)?.Candidate==shop+"、"+scout&&
             Q(a,b,c,d,E(5,ctrl),E(6,ctrl))?.Candidate=="","同 BV 分 P 不叠票，支持不足和结果分散时保留疑问");
        test(Q(a,E(1,shop,2),b)?.Candidate==""&&Q(a,b,E(3,ctrl),E(4,ctrl))?.Candidate==""&&
            Query(new[]{a,b},pattern,0,new(Choices:new(){shop}))?.Candidate==""&&
            Query(new[]{a,b},pattern,0,new(Unique:shop))==null,
            "同稿冲突和普通节点计入分母，公开路线更强时放弃录像推断");
        test(Query(new[]{a,b},pattern with {Vertical="0"},0,new())==null&&
            Query(new[]{a,b},pattern with {Left="?1",Right="?1"},0,new())==null&&
            Query(new[]{a,b},pattern with {Right="11"},0,new())==null&&
            Query(new[]{a,b},pattern with {Vertical="?",Right="??"},0,new())?.Candidate==scout&&
            Query(new[]{a,b},pattern with {Left=""},0,new())==null,
            "纵线冲突、目标无来去路、分叉不符和残缺列不定位，未知线保持未知");
        var board=new Board{template="sami",floor=2,ok=true,auto=true,observed=true,source="窗口 · 可见节点"};
        void Add(int col,int r,string type)=>board.nodes.Add(new Spot{col=col,row=r,x=.14+PublicRoutes.DX*col,
            y=.28+PublicRoutes.DY*r,type=type});
        for(int r=0;r<2;r++)Add(0,r,ctrl);
        for(int r=0;r<2;r++)Add(1,r,KeyNodes.Mystery);
        for(int r=0;r<3;r++)Add(2,r,"凶戾的预感");
        board.edges=new(){new[]{0,2},new[]{1,3},new[]{2,3},new[]{2,4},new[]{2,5},new[]{3,6}};
        var early=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(board))!;
        early.nodes[1].type=KeyNodes.Lost;
        string Earlier(double seconds){early.time=board.time.AddSeconds(seconds);return FloorStudy.Watch(board,new[]{early},fixture);}
        test(Earlier(-.5)==""&&Earlier(2)==""&&Earlier(-1).Contains(shop)&&!Earlier(-1).Contains(KeyNodes.Lost)&&
            FloorStudy.Watch(board,new[]{early},fixture with{Locked=no})=="","同层提示 · 至少早一秒，禁止后见或同帧提示");
        var repeats=fixture with{Levels=Enumerable.Repeat(new FloorStudy.Level(new[]{.85,.05,.04,.03,.03},15),4).ToArray()};
        test(FloorStudy.Watch(board,new[]{early},repeats).Contains("另一处"+KeyNodes.Lost),
            "同层提示 · 已见类型即使降权仍能排在前两项时保留提示");
        early.nodes[0].manual=true;
        test(Earlier(-4)=="","同层提示 · 排除手工标注");
        var game=new Run{Difficulty=15};var prior=PublicRoutes.Infer(board,2);
        var expected=Query(Rows,pattern,0,prior);
        var actual=FilmStudy.Infer(board,2,15,prior);
        var hint=SamiMemory.Analyze(game,board,Array.Empty<Run>(),true).Hints[2];
        test(expected!=null&&actual==expected&&hint.Reference==actual.Evidence&&hint.Film==actual.Candidate&&
             hint.Lead==""&&hint.Total==0&&board.nodes[2].type==KeyNodes.Mystery,
             "N15 实图结构 · 挂接原片依据，保留问号和个人观测数");
        FogAudit.Observe(game,board,new());
        test(game.Forecasts.Any(q=>q.Film==actual.Candidate&&q.Guess=="")&&KeyNodes.Evaluate(game.Forecasts).Guesses==0,
            "年度录像不占个人精确预测和命中次数");
        board.nodes[0].manual=true;
        test(FilmStudy.Infer(board,2,15,new())==new FilmStudy.Hint(),"手动标注隔离");
        board.nodes[0].manual=false;board.rewrite=true;
        test(FilmStudy.Infer(board,2,15,new())==new FilmStudy.Hint()&&FilmStudy.Infer(board,2,14,new())==new FilmStudy.Hint(),
            "密文干预与低难度隔离");
        var withheld=book.holdout.ToHashSet();
        var dev=Rows.Where(s=>!withheld.Contains(s.Source.bv)).ToArray();
        test(!FilmStudy.Films.Any(p=>withheld.Contains(p.bv))&&dev.All(row=>!withheld.Contains(row.Source.bv)),
            "同一 BV 所有分 P 整体划分，测试片不出现在开发库或旧版录像中");
        var budget=new Run{Difficulty=15};budget.HudStats["希望"]="7/15";
        Selection Card(int id,string name,int price,string action="recruit",bool temp=false,bool support=false)=>
            new(E(id,scout).Source,new Choice("特种",name,action,price,temp,true,1,2,support));
        var spec=new[]{Card(1,"望",7),Card(2,"望",5),Card(3,"新约能天使",3,"promotion"),
                       Card(4,"新约能天使",7,support:true),Card(5,"新约能天使",0,temp:true),
                       Card(6,"THRM-EX",0),Card(7,"THRM-EX",0)};
        test(Shell.DraftExample("特种",budget,0,spec).Contains("比较望")&&
            Shell.DraftExample("特种",budget,0,spec.Skip(1))==""&&
            Shell.DraftExample("特种",budget,0,new[]{spec[0],spec[0]})==""&&
            Shell.DraftExample("先锋",budget,0,spec)=="","按券和预算提供实例，助战、临招、单稿与进阶不给首招加权");
        var pending=spec[1] with {Event=spec[1].Event with {@checked=false,cost=null,temporary=null,support=null}};
        var unpriced=spec[1] with {Event=spec[1].Event with {cost=null}};
        test(Shell.DraftExample("特种",budget,0,new[]{spec[0],pending,unpriced})=="",
             "仅同名或未核希望的卡片可查阅，不参与预算建议");
        budget.Roster.Add("望");
        test(Shell.DraftExample("特种",budget,0,spec)=="","已在招募记录中的干员不重复推荐首招");
        budget.HudStats["希望"]="3/15";
        test(Shell.DraftExample("特种",budget,0,spec).Contains("THRM-EX")&&
             Shell.DraftExample("特种",budget,0,spec.Take(6))=="","希望不足时只提示至少两稿核对的常规免费选择");
        Validate(book,dev,withheld,path);
    }
    record Trial(string bv,int part,int area,int? col,int row,double before,double after,string actual,bool reviewed,string old,string next,
                 bool reference,bool reached);
    static void Validate(Book book,Example[] dev,HashSet<string> hold,string path){
        object Measure(IEnumerable<Example> validation,bool fixedSet){
            var trials=new List<Trial>();
            foreach(var e in validation){
                var c=e.Cell;
                // The game does not reveal absent edges. Carry through missing input and
                // count rejections as abstentions, never drop a control or a difficult row.
                string mask(string s)=>s.Replace('0','?');
                var x=new FilmStudy.Pattern(c.area,c.shape,mask(c.vertical),mask(c.left),mask(c.right));
                int r=c.row-1;
                bool reached=x.Left[r]!='?'||x.Right[r]!='?';
                string old=reached?FilmStudy.Baseline(x,r,e.Source.bv).Candidate:"";
                var filtered=fixedSet?dev:dev.Where(t=>t.Source.bv!=e.Source.bv);
                var annual=reached?Query(filtered,x,r,new()):null;
                trials.Add(new(e.Source.bv,e.Source.part,c.area,c.col,c.row,c.before,c.after,c.label,c.@checked,old,
                             annual?.Candidate??old,annual?.Evidence!=null,reached));
            }
            object Score(Trial[] set,Func<Trial,string> choose){
                var single=set.Where(t=>choose(t)!=""&&!choose(t).Contains('、')).ToArray();
                var paired=set.Where(t=>choose(t).Contains('、')).ToArray();
                return new{
                    count=set.Length,bvs=set.Select(t=>t.bv).Distinct().Count(),
                    noLink=set.Count(t=>!t.reached),
                    abstain=set.Length-single.Length-paired.Length,
                    single=single.Length,correct=single.Count(t=>t.actual==choose(t)),
                    pair=paired.Length,includes=paired.Count(t=>choose(t).Split('、').Contains(t.actual)),
                    control=set.Count(t=>!KeyNodes.Important(t.actual)),
                    controlCalled=set.Count(t=>!KeyNodes.Important(t.actual)&&choose(t)!=""),
                    labels=Priority.Select(name=>new{
                        name,actual=set.Count(t=>t.actual==name),called=single.Count(t=>choose(t)==name),
                        correct=single.Count(t=>choose(t)==name&&t.actual==name),
                        top2=paired.Count(t=>t.actual==name&&choose(t).Split('、').Contains(name))
                    }).ToArray()
                };
            }
            object Compare(Trial[] set)=>new{baseline=Score(set,t=>t.old),annual=Score(set,t=>t.next),
                                               references=set.Count(t=>t.reference)};
            return new{all=Compare(trials.ToArray()),reviewed=Compare(trials.Where(t=>t.reviewed).ToArray()),trials};
        }
        var report=new{
            schema=2,studySha256=Digest,book.final,book.holdout,book.stats,
            method="evaluation of geometry alone; no individual journal or public rules; before-only; held out by BV",
            development=Measure(dev,false),
            holdoutResults=book.final?Measure(Rows.Where(r=>hold.Contains(r.Source.bv)),true):null
        };
        File.WriteAllText(Path.Combine(path,"year-validation.json"),JsonSerializer.Serialize(report));
    }
}
