using static Tide.V2;
using BG=Tide.BossGuide;
using I=Tide.IceIntel;
namespace Tide;
internal static class IceExamples{
    internal record Entry(int n,string title,string stageId,AnnualStudy.Part source,BossFilms.Case data){
        public BossFilms.Sample Sample=>new(source,data);
    }
    internal static readonly Entry[] List=Load();
    static Entry[] Load(){
        try{
            var rows=Catalog.Read<Entry[]>("data/sami/timing-examples.json");
            return rows.Where(r=>r.n is >=1 and <=54&&r.source.part==1&&r.source.frames>0&&
                Math.Abs(r.source.frames-2*r.source.seconds)<=2&&r.source.sha.Length==64&&
                !string.IsNullOrWhiteSpace(r.title)&&!string.IsNullOrWhiteSpace(r.stageId)&&
                I.Find(r.stageId)?.name==r.data.stage&&BossFilms.ValidSequence(r.source,r.data))
                .DistinctBy(r=>r.data.Key).ToArray();
        }catch(Exception e)when(e is IOException or JsonException or NullReferenceException or ArgumentException or UnauthorizedAccessException){return Array.Empty<Entry>();}
    }
    // A comparison is shown only when the stage, the two sources and every cited time all match.
    internal record Moment(int Id,string Text,params double[] Times);
    internal record MatchUp(string Stage,string Label,string Title,string[] Cells,Moment Left,Moment Right,string Advice);
    internal static readonly MatchUp[] Pairs={
        new(I.Wood,"对照两局 74/75","同为 74/75，木裂在哪里？",new[]{"C3","G6","C11"},
            new(18,"左下转向中路，之后到右侧。",4398,4459,4560),
            new(21,"收尾仍在左下，撤回夜刀后落异德。",6750,6758.5,6759.5,6760),
            "先看木裂在哪、是否还在冲刺、谁能接住，再安排下一次输出。单靠击杀数无法定位，也无法判断减伤还剩多久。"),
        new(I.Wood,"对照定向和落地","同样点了干员，哪次才真的落地？",new[]{"C3","G6","C11"},
            new(42,"木裂还在左下。伊内丝第一次定向没消耗费用和位置，第二次才落在墙左。",4730,5035,5055.5,5056.5,5058.8,5059.4,5093),
            new(21,"左下接力。先确认夜刀离场，再看异德定向和落地。",6750,6758.5,6759.5,6760),
            "若木裂还没有走到预留点，先核手牌、费用和空位。锁着的三技能要等进阶后才能用。先别把预选画面当成已部署，也别用计数推算冲刺结束。"),
        new(I.Wood,"对照最后一位","最后只剩一位，何时把人放下？",new[]{"C3","G6","C11"},
            new(48,"木裂还在左下，雪绒二技能亮。异德从手牌 18 费到实际落地，99 费变 81，余位从 1 变 0。",5156,5205,5228,5230,5230.7,5242,5284),
            new(21,"先等夜刀离场，再确认异德的方向和费用。",6750,6758.5,6759.5,6760),
            "看本局的空位、费用和再部署冷却。预选不扣部署位。若木裂正在冲刺，先等它恢复常速，别指望靠空降阻挡截停。"),
        new(I.Sentinel,"对照两局开设施","首领到位后，何时开设施？",new[]{"H12","D12","B11"},
            new(25,"D12 已到位，设施仍在回转。",5296,5302,5307,5312,5313),
            new(22,"B11 附近先核设施，再看右下受击。",6215,6224,6228,6230),
            "确认停留格、技能起手和设施状态。普通解除无敌 2.5 秒，蓄力后 5 秒。录像里有暂停和选人，不能用两个时码相减推算开窗。"),
        new(I.Sentinel,"对照右侧留位","首领到右侧，最后一位留给谁？",new[]{"D12","B11"},
            new(30,"留一个空位，等设施开启后补异德。",5359.5,5360.5,5362.8,5363,5365),
            new(35,"右侧从一位变满位，之后仍能选中小车。",6194.5,6228.5,6230,6233,6248,6250),
            "要靠再部署补伤害，先核本次费用和空位。满位时可查看已确认不占位的手牌。选中小车只能证明可预选，不能证明已经落地。"),
        new(I.Sentinel,"辨认 19/20","就绪的是干员，还是设施？",new[]{"D12","B11"},
            new(41,"D12 先点开伊内丝。另一次的 19/20 才是空间稳定设施。",6758.5,6759,6760,6760.5,6761,6900.267,6900.6,6901.233),
            new(22,"B11 附近，两次查看设施都还差一点。",6215,6224,6226,6228,6230),
            "先读面板名称。干员就绪不代表设施已好。设施 19/20 时等按钮变亮，再按敌人位置和主力起手决定何时启用。"),
        new(I.Sentinel,"对照设施和出手","同在 D12，怎么确认这次可以接爆发？",new[]{"H12","D12","B11"},
            new(47,"设施 19/20，再看面板已就绪，中央发光，随后右侧球体旁出现红字。",5848,5853.9,5854.2,5854.6,5855.6,5856.2,5878),
            new(25,"这一局球体先到 D12，设施还需要等一段时间。",5296,5302,5307,5312,5313),
            "点开设施确认名称和技力。再核对主力的攻击目标、起手延时、是否仍在无敌。这里只能看到画面次序，不能从红字推出整段有效输出秒数。"),
        new(I.Will,"对照双路接防","中央退场后，哪边还缺人？",new[]{"F7"},
            new(38,"上方九格露出时只有 19/54。耐久只剩 1，左侧蓝箱附近还在打。",5113.5,5118.9,5126.267,5195,5196.5),
            new(39,"右高台首次预选后手牌仍在。第二次才落地，费用与余位同时减少。",4468.4,4468.6,4471.3,4473,4475.667,4476,4485),
            "中央退场后看左右两路，先补空的那边。把预选和落地分开核对。若要把原先的输出撤去补防，先看冷却、费用和部署位。"),
        new(I.Will,"对照两次定向","定向时，最后一个位置用掉了吗？",new[]{"F7"},
            new(51,"24/54，塞雷娅定向后回到手牌。稍后才由史尔特尔用掉最后一位。",5151.5,5152.6,5153.5,5155,5188,5189),
            new(39,"焰影苇草第二次定向才离手。后面还要给伊内丝留位置。",4471.3,4473,4475.667,4476,4484,4485),
            "先看手牌是否消失，再核对余位和场上落点。若想留人接下路，确认接防后再用最后一位。倍速时还在回费，手牌报价要单独看。"),
        new(I.Eternal,"对照左右换位","右上再部署，要留多少？",Array.Empty<string>(),
            new(50,"圣聆初雪左侧花 3，随后离场。右上角花 33 费，占最后一位。",6453.717,6453.75,6517.4,6517.567,6570.233,6570.267,6571.533),
            new(45,"刻俄柏左侧 20，右侧 30。可在本关实录里对照试摆两个高台。",6018.433,6018.567,6244.1,6244.2),
            "这些是两局不同的手牌报价。先核对本次价格、冷却、空位和朝向。两侧同时失守时，不要为了照搬录像抽走唯一的守线干员。"),
        new(I.Sand,"对照两轮费用","两次三人接力，费用差多少？",Array.Empty<string>(),
            new(54,"下方先放焰影苇草，接灵知和异德。手牌 17、12、10，合计 39 费。",7781.5,7785,7805.333,7805.5,7825.4,7825.467,7826.4),
            new(54,"上方换位仍按同一顺序。手牌 25、18、14，合计 57 费。",7965,7966,7972,7976,7977,7978,8004),
            "两轮相差 18 费。先看手牌和空位，再查谁在苇草范围内、谁最后部署。不能用手牌价格推算实时余额，也不能凭余位和光效断定谁打掉了首领。"),
        new(I.Sand,"对照满位操作","满位还能下什么？",Array.Empty<string>(),
            new(53,"小车先花 3 费，余位仍为 0。莱伊等德克萨斯离场，最后再花 3 放沙地兽。",5810.2,5810.3,5818.267,5824.567,5824.6,5843.1,5843.167),
            new(54,"三人都要占位。第二轮从余 4 位变为余 1 位。",7965,7966,7976,7977,7978),
            "满位时先确认手牌能否免占位。沙地兽要在莱伊本人射程内放置。三技能先补弹，临时索敌不能替代视野。"),
        new(I.Sand,"对照两局收尾","同为 52/52，耐久还剩多少？",new[]{"G6","G8"},
            new(36,"一侧退场后，最后一名目标抵达上方蓝箱，耐久 34 变 4。",6422.5,6423.5,6583.5,6590,6590.267,6591.267),
            new(40,"两边的首领身影消失时还有 6 个目标未结算。耐久保持 43，单凭计数不判双击杀。",6911,6917.5,6920.7,6920.9,6922.7,6935.267),
            "两名首领的目标价值各为 30。先看上路两边的剩余血量，再安排收尾。通关画面无法证明两个首领都已被击杀，也不能说明是主动放行。"),
        new(I.Sand,"对照逻各斯费用","给左侧留多少费用和位置？",Array.Empty<string>(),
            new(43,"右下回收黍，余位从 3 回到 4。随后 20 费落逻各斯。黍再上场已是 31 费。",5590,5594.5,5594.767,5596.467,5596.967,5726,5734.966,5735.333),
            new(40,"这一局给逻各斯留的是 30 费。后面放地雷只花费，没有占用最后两位。",6896.5,6897,6917.5,6920.7,6920.9),
            "同一干员按当前手牌报价。若右边离开黍就会失守，先换别的空位。需要她再接一轮时，费用和冷却都要算。"),
        new(I.Sand,"对照两局腾位","最后一个部署位怎么用？",Array.Empty<string>(),
            new(28,"娃娃和地雷各少 5 费，余位一直是 1。",6542.267,6542.567,6543.633,6544.767),
            new(34,"逻各斯占满最后一位，伊内丝离场后异德落地。",6506,6507,6513,6513.3,6514.5,6514.8),
            "看本次手牌标价。费用和部署位要分开核。只有明确不占位才能跳过空位检查。满位时，先找到能撤的人，再看下一位是否能落地。")
    };
    internal static Entry? Find(Moment q,string id)=>List.FirstOrDefault(e=>e.n==q.Id&&e.stageId==id&&
        q.Times.All(t=>e.data.steps.Any(s=>s.at==t)));
    internal static bool IsExtra(BossFilms.Sample q)=>List.Any(e=>e.data.Key==q.Data.Key);
}
public sealed partial class Shell{
    internal static BossFilms.Sample[] IceFilms(I.StageData z,IEnumerable<string> roster){
        var members=roster.Select(BG.Canon).ToHashSet();
        return BossFilms.Cases.Concat(IceExamples.List.Where(e=>e.stageId==z.id).Select(e=>e.Sample)).Where(c=>c.Data.stage==z.name).DistinctBy(c=>c.Data.Key)
            .OrderByDescending(c=>c.Data.seen.Count(members.Contains)).ThenByDescending(c=>c.Part.date).ToArray();
    }
    UIElement IceCompare(I.StageData stage,Action<string>? locate,string resumePair="",IceMotion? clock=null,
            Action<IceReach.Study?>? view=null,Action<IceReach.Study>? transfer=null,Action<IcePosition.Pose>? rebind=null,IcePosition.Pose? resume=null){
        var members=BG.Available(run,run.Team.Count>0).ToHashSet();
        var films=IceFilms(stage,members);
        var host=new Border();
        if(films.Length==0)return WrapText("这关暂时没有已核实的战斗时码。");
        int found=resume==null?-1:Array.FindIndex(films,t=>t.Data.Key==resume.Source?.data.Key);
        int index=Math.Max(0,found);
        string Title(BossFilms.Sample q)=>(IceExamples.List.FirstOrDefault(x=>x.data.Key==q.Data.Key)?.title??q.Part.date)+"  P"+q.Part.part+"   /   "+q.Data.seen.Count(members.Contains)+" 人重合";
        void Open(){
            view?.Invoke(null);
            var sample=films[index];var data=sample.Data;
            var body=V(T("N15 对照   /   "+films.Length+" 段",13,Mint,true));host.Child=body;
            var choices=new WrapPanel();
            foreach(var pair in IceExamples.Pairs.Where(p=>p.Stage==stage.id)){
                var first=IceExamples.Find(pair.Left,stage.id);
                var second=IceExamples.Find(pair.Right,stage.id);
                if(first==null||second==null)continue;
                void Compare(){
                    view?.Invoke(null);
                    var panel=V(Pill("‹  返回实录",Open,false,true,28,8),T(pair.Title,14,Mint,true,M(0,11,0,3)));
                    host.Child=panel;
                    if(locate!=null&&pair.Cells.Length>0){
                        var positions=new WrapPanel();
                        foreach(string cell in pair.Cells){
                            var b=Pill("定位 "+cell,()=>locate(cell),false,true,26,7);
                            b.ToolTip="暂停预览并移到这处路线参考格。实战进度由你确认。";
                            positions.Children.Add(MarginOf(b,M(0,0,5,2)));
                        }
                        panel.Children.Add(MarginOf(positions,M(0,4,0,2)));
                    }
                    void Example(IceExamples.Entry e,string observed,double[] times){
                        panel.Children.Add(WrapText(e.title+"   /   "+e.data.bv,12,Amber,M(0,7,0,3)));
                        panel.Children.Add(WrapText(observed,13,Ink));
                        foreach(var at in times){
                            var s=e.data.steps.FirstOrDefault(x=>x.at==at);if(s==null)continue;
                            var b=Stamp(e.source,s.at,"›",s.note);b.Width=94;
                            panel.Children.Add(MarginOf(StyleKit.Left(MarginOf(b,M(0,0,5)),WrapText(s.note,12,Sub)),M(0,6,0,0)));
                        }
                        panel.Children.Add(MarginOf(Pill("看这局的操作",()=>{index=Array.FindIndex(films,f=>f.Data.Key==e.data.Key);Open();},false,true,26,7),M(0,6)));
                    }
                    Example(first,pair.Left.Text,pair.Left.Times);
                    Example(second,pair.Right.Text,pair.Right.Times);
                    panel.Children.Add(Rule(7));
                    panel.Children.Add(WrapText(pair.Advice,13,Mint));
                }
                if(pair.Label==resumePair){resumePair="";Compare();return;}
                choices.Children.Add(MarginOf(Pill(pair.Label,Compare,false,true,28,8),M(0,6,5,0)));
            }
            if(clock!=null&&view!=null&&transfer!=null&&IcePosition.Samples.Any(p=>p.Stage==stage.id)){
                void LoadPose(int n){
                    int pos=Array.FindIndex(films,x=>IceExamples.List.Any(e=>e.n==n&&e.data.Key==x.Data.Key));
                    if(pos>=0){index=pos;Open();}
                }
                foreach(var pose in IcePosition.Samples.Where(p=>p.Stage==stage.id&&p.Available(stage,clock)).DistinctBy(p=>p.N)){
                    if(pose.Source!.data.Key==sample.Data.Key){
                        body.Children.Add(ExamplePositions(pose.N,stage,clock,view,transfer,LoadPose,rebind,resume));
                        resume=null;
                    }else{
                        var label=pose.N switch{53=>"看莱伊和沙地兽",54=>"看苇草和异德",52=>"看真言和玛恩纳",37=>"看双高台站位",46=>"看空弦射程",45=>"看刻俄柏换位",50=>"看初雪和灵知",_=>"看"+pose.Actor+"站位"};
                        choices.Children.Add(MarginOf(Pill(label,()=>LoadPose(pose.N),false,true,27,7),M(0,5,4,2)));
                    }
                }
            }
            if(choices.Children.Count>0)body.Children.Add(choices);
            body.Children.Add(MarginOf(Pick(Title(sample),films.Select(Title),i=>{index=i;Open();}),M(0,5)));
            body.Children.Add(WrapText((IceExamples.IsExtra(sample)?"增补实录  ·  ":"")+data.bv+"    ·    "+(run.Team.Count>0?"当前编队":"本局已招")+"重合   "+CoachJoin(data.seen.Where(members.Contains),"暂无"),12,Sub,M(0,5)));
            body.Children.Add(WrapText("原片时码含暂停、倍速与选位，不能换算成当前剩余秒数。",12,Sub,M(0,5)));
            body.Children.Add(T("可借鉴的选择",13,Amber,true,M(0,9)));
            body.Children.Add(WrapText(data.tip,13,Ink,M(0,3)));
            var target=BG.Routes.FirstOrDefault(x=>x.id==stage.id);
            if(target!=null&&members.Count>0&&run.Difficulty==15){
                var plan=BG.Build(run,new BG.Target(target.ending,target,false),run.Team.Count>0);
                var similar=TacticLibrary.ForTeam(plan,run).Where(q=>q.stage==stage.name&&members.Contains(q.actor))
                    .OrderByDescending(q=>q.cid==data.cid).ThenByDescending(q=>q.tag=="slot").FirstOrDefault();
                if(similar!=null){
                    var q=TacticAddons.Load(db).Approved(similar);
                    body.Children.Add(Rule(8));
                    body.Children.Add(WrapText("战术库   /   "+q.actor+" · "+q.Action+"   "+q.Clock+(q.cid==data.cid?"   同场":"   另一场"),13,Mint));
                    body.Children.Add(WrapText(q.Meters,12,Sub,M(0,4)));
                    body.Children.Add(WrapText(q.Summary,13,Ink,M(0,3)));
                }
            }
            body.Children.Add(Rule(9));body.Children.Add(T("画面记录   /   点时码核对原片",13,Mint,true,M(0,0,0,6)));
            foreach(var step in data.steps){
                var stamp=Stamp(sample.Part,step.at,"›",step.note);stamp.Width=95;
                body.Children.Add(MarginOf(StyleKit.Left(MarginOf(stamp,M(0,0,6)),WrapText(step.note,12,Ink)),M(0,0,0,7)));
            }
        }
        Open();return host;
    }
}
