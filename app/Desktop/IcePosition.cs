using static Tide.V2;
using BG=Tide.BossGuide;
using I=Tide.IceIntel;
namespace Tide;

// Human observations and grid reconstructions are different. Bind every suggestion to
// a named replay, stage and before/after frames. Never add example operators to a run.
internal static class IcePosition {
    internal record Pose(int N,string Stage,string Actor,string Skill,int[] Cell,int Facing,double Pre,double Land,string Guidance,int Slot=2,bool Proposed=false,int? Lane=null){
        public bool RouteAllowed(I.StageData z,IceMotion clock)=>Stage==z.id&&(Lane==null||clock.Spawn.route==Lane)&&
            z.Main.Any(u=>(u.id==z.Primary.id||z.id is I.Sand or I.Eternal&&u.rank=="BOSS")&&
                u==clock.Foe&&u.schedule.Contains(clock.Spawn));
        // Twins share a boss rank and a goal. A left-lane replay must never run against
        // the other lane just because it happened to be selected first.
        public IceMotion? Resolve(I.StageData z,IceMotion clock){
            if(RouteAllowed(z,clock))return clock;
            if(Stage!=z.id||Lane==null||z.id is not (I.Sand or I.Eternal)||clock.Foe.rank!="BOSS")return null;
            var choices=Shell.ListRoutes(z).Where(q=>q.unit.rank=="BOSS"&&!q.spawn.Optional&&q.spawn.route==Lane).ToArray();
            if(choices.Length!=1)return null;
            return new(z,choices[0].unit,choices[0].spawn);
        }
        public bool Available(I.StageData z,IceMotion clock)=>Resolve(z,clock) is {} target&&Try(z,target)!=null;
        public IceExamples.Entry? Source=>IceExamples.List.FirstOrDefault(q=>q.n==N&&q.stageId==Stage&&
            q.data.seen.Contains(Actor)&&Pre<Land&&q.data.steps.Any(s=>s.at==Pre)&&q.data.steps.Any(s=>s.at==Land));
        public string Label=>Actor+"  "+I.Cell(Cell)+" "+IceReach.Faces[Facing][^1];
        public IceReach.Study? Try(I.StageData z,IceMotion clock,Run? session=null){
            if(Stage!=z.id||Source==null||Facing is <0 or >3||!RouteAllowed(z,clock))return null;
            // Trial directions are labelled separately from observed ones. The overlay is a 7th-level geometry check.
            // Live trials instead read this run's roster and elite rank and own no combat readings.
            var context=session??new Run{Roster=new(){Actor},Elite=new(){[Actor]=2}};
            var study=new IceReach.Study(z,clock){Team=session?.Team.Count>0};
            study.Select(context,Actor,Slot);
            if(study.Action?.id!=Skill||!study.Place((int[])Cell.Clone()))return null;
            study.Direction=Facing;
            return study;
        }
    }
    internal static readonly Pose[] Samples={
        new(53,I.Sand,"莱伊","skchr_ray_3",new[]{5,7},2,5824.567,5824.6,
            "小车已在右边，莱伊占最后一位。开三技能先装弹。试把沙地兽放到 E5，左边能多看一格，仍够不到初停 E2。",3,Lane:2),
        new(54,I.Sand,"焰影苇草","skchr_reed2_2",new[]{2,4},2,7784.933,7785,
            "首轮 17 费。假设左上 D4 的异德被选为载体，沿 E 路靠近 E4 时再看实际接触。火球选人顺序和技能亮起时间要另外确认。",Lane:2),
        new(54,I.Sand,"灵知","skchr_gnosis_3",new[]{2,2},1,7805.333,7805.5,
            "首轮标价 12，费用净少 11，余位少一。两王免疫冻结，三技能更应看杂兵的实际位置和寒冷状态。",3,Lane:2),
        new(54,I.Sand,"缄默德克萨斯","skchr_texas2_2",new[]{3,3},2,7825.4,7825.467,
            "首轮 10 费，落在苇草左上。蓝格只核对二技能落地范围。火球要看苇草何时开技和选中了谁。",Lane:2),
        new(54,I.Sand,"焰影苇草","skchr_reed2_2",new[]{5,5},2,7965,7966,
            "再部署 25 费。若异德在 E4 且成为载体，沿 D 路至 D4 时再看接触。上路三人标价合计 57。",Lane:2),
        new(54,I.Sand,"灵知","skchr_gnosis_3",new[]{5,3},3,7975,7976,
            "再部署标价 18，位于苇草左侧。试朝下核对两条路线。开技不要把冻结杂兵的效果套在红王身上。",3,Proposed:true,Lane:2),
        new(54,I.Sand,"缄默德克萨斯","skchr_texas2_2",new[]{4,3},2,7977,7978,
            "再部署标价 14，余一位。按苇草左下格试摆，朝向仅用于后续近战。落地范围和火球轨迹分别核对。",Proposed:true,Lane:2),
        new(52,I.Wood,"真言","skchr_mantra_3",new[]{3,6},2,5220.75,5220.85,
            "中央高台花 20 费。向左开三技能能覆盖木裂第二个检查点 C5，第一个检查点 C3 在范围外。图标亮起后还要看实际目标。",3,Lane:12),
        new(52,I.Wood,"玛恩纳","skchr_mlynar_3",new[]{3,1},0,5257.783,5257.85,
            "红门右邻格花 16 费。向右开三技能能覆盖 C3，够不到 C5。未开技能时不阻挡，先看谁守左下。",3,Lane:12),
        new(50,I.Eternal,"圣聆初雪","skchr_sbell2_3",new[]{2,4},2,6453.717,6453.75,
            "下方蓝箱左上。初次扣 3 费，占最后一位。群山俯首生效后能覆盖 E4–E6，红王停在 E2 时仍在范围外。",3,Lane:2),
        new(50,I.Eternal,"灵知","skchr_gnosis_3",new[]{5,3},3,6459.017,6459.15,
            "缄默德克萨斯离场后才有这个位置。灵知朝下与圣聆初雪共同覆盖左路中段。两王免疫冻结，不能把冰雪特效算成控住首领。",3,Lane:2),
        new(50,I.Eternal,"圣聆初雪","skchr_sbell2_3",new[]{5,9},3,6570.233,6570.267,
            "右上再下扣 33 费。技能范围碰到 E12，够不到 D12。先看这次手牌和就绪图标。画面只能核对范围，无法确认首领被诱导。",3,Lane:4),
        new(37,I.Hollow,"灵知","skchr_gnosis_2",new[]{4,9},2,5026.017,5026.417,
            "灵知在右侧高台向左。零度爆发手动开启，蓄力会再加一层寒冷。木裂免疫冻结，别把冻结杂兵的效果套给它。"),
        new(37,I.Hollow,"酒神","skchr_phatm2_2",new[]{3,9},1,5035.517,5036.35,
            "酒神在灵知下方向上。二技能自动启动，之后可另放召唤物。蓝格只画本体索敌范围，不包含溅射和召唤物诱导。"),
        new(45,I.Eternal,"刻俄柏","skchr_cerber_2",new[]{5,4},3,6018.433,6018.567,
            "先在左上花 20 费。向下能看 E4–E6、D4–D6。红王最初停在 E2，等他走入射程再核对最高防御目标。",Lane:2),
        new(45,I.Eternal,"刻俄柏","skchr_cerber_2",new[]{5,8},3,6244.1,6244.2,
            "重新部署花了 30 费。右侧有持盾敌人，朝下作试算。要打历法之王，先核对最高防御目标。",Proposed:true,Lane:4),
        new(46,I.Sand,"空弦","skchr_archet_3",new[]{2,7},0,6907.4,6907.567,
            "这一局花 10 费。向右开三技能能覆盖下排 D12，够不到上排 E12。攻击回复先找目标。华法琳与其他干员也在场，不单独归因击杀。",3,Lane:4)
    };
}
public sealed partial class Shell {
    UIElement ExamplePositions(int number,I.StageData z,IceMotion clock,Action<IceReach.Study?> view,Action<IceReach.Study> transfer,Action<int> film,Action<IcePosition.Pose>? rebind,IcePosition.Pose? resume){
        var trials=IcePosition.Samples.Where(p=>p.N==number&&p.Stage==z.id&&p.Available(z,clock)).ToArray();
        var root=V();if(trials.Length==0)return root;
        var buttons=new WrapPanel();var body=new Border();
        root.Children.Add(buttons);root.Children.Add(body);
        void Show(IcePosition.Pose q){
            if(!q.RouteAllowed(z,clock)){rebind?.Invoke(q);return;}
            var diagram=q.Try(z,clock);var record=q.Source;
            if(diagram==null||record==null)return;
            int[]? partner=q.N==53?new[]{4,4}:q.N==54&&diagram.Second.Fire?q.Cell[0]==2?new[]{3,3}:new[]{4,3}:null;
            if(partner!=null&&!diagram.Second.At(partner))partner=null;
            view(diagram);
            var details=V(WrapText("录像试摆  /  "+q.Label+"   ·   "+diagram.Action!.name,13,Mint));
            body.Child=details;
            details.Children.Add(WrapText(q.Guidance,12,Ink,M(0,4)));
            details.Children.Add(WrapText("格位由录像推定。"+(q.Proposed?"朝向待核，按假设试摆。":"")+"按技能 7 级生效时画范围，未计藏品。",11,Sub,M(0,4)));
            if(q.Lane!=null){
                details.Children.Add(WrapText("对照路线   /   "+clock.Spawn.Number+"   "+clock.Foe.name,12,Mint,M(0,5)));
                var steps=new WrapPanel();
                void Link(string label,Action jump){
                    var key=Pill(label,()=>{jump();view(diagram);},false,true,26,7);
                    steps.Children.Add(MarginOf(key,M(0,5,5,1)));
                }
                if(partner!=null){
                    var second=diagram.Second;
                    var label=I.Cell(partner);
                    string note=second.Ray?"假设沙地兽在 E5。绿框只补索敌，技能结束后 E5 不在常态放置范围。":"假设 "+label+" 的地面干员获选。橙框按静止载体与格心距离标出，不能推定命中。";
                    var summary=WrapText(note,12,Amber,M(0,3));
                    details.Children.Add(summary);
                    Link("只看本体",()=>{second.Clear();summary.Text=second.Ray?"已隐藏沙地兽，蓝格只显示莱伊三技能期间的范围。":"蓝格只供选择友方。";});
                    Link("试加"+second.Kind+" "+label,()=>{if(second.At(partner))summary.Text=note;});
                    var first=clock.Stops.FirstOrDefault(z=>z.Cell=="E2"&&!z.hidden&&!z.absolute);
                    if(first!=null)Link("初停 E2",()=>clock.Seek(first.op));
                    foreach(int[] point in new[]{new[]{4,3},new[]{3,3}}){
                        if(!clock.Legs.Any(u=>clock.Footstep(u)&&u.to.SequenceEqual(point)))continue;
                        Link("途经 "+I.Cell(point),()=>{clock.Seek(-1);clock.LocateTravel(point);});
                    }
                }else if(q.N==52&&z.id==I.Wood){
                    foreach(int[] tile in new[]{new[]{2,2},new[]{2,4}}){
                        if(clock.Legs.Any(t=>clock.Footstep(t)&&t.to.SequenceEqual(tile)))
                            Link(I.Cell(tile)+(diagram.Covers(tile)?" 范围内":" 范围外"),()=>{clock.Seek(-1);clock.LocateTravel(tile);});
                    }
                }else if(q.Actor=="空弦"||q.N==50&&q.Lane==4){
                    foreach(string site in new[]{"D12","E12"}){
                        var visit=clock.Stops.FirstOrDefault(u=>u.Cell==site&&!u.hidden&&!u.absolute);
                        if(visit!=null)Link(site+(diagram.Covers(visit.tile)?" 范围内":" 范围外"),()=>clock.Seek(visit.op));
                    }
                }else{
                    var next=new IceMotion(z,clock.Foe,clock.Spawn);
                    var first=next.Stops.FirstOrDefault(u=>!u.hidden&&!u.absolute);
                    if(first!=null)Link("初停 "+first.Cell,()=>clock.Seek(first.op));
                    var block=next.Passage(diagram.Coverage());
                    if(block.Length>0){
                        var entrance=block[0].to;var exit=block[^1].to;
                        void Jump(int[] tile){clock.Seek(-1);clock.LocateTravel(tile);}
                        Link("途经 "+I.Cell(entrance),()=>Jump(entrance));
                        if(!entrance.SequenceEqual(exit))Link("至 "+I.Cell(exit),()=>Jump(exit));
                    }
                }
                details.Children.Add(steps);
                details.Children.Add(WrapText("在预览中定位第一次到访。格位重合时，另核对技能状态、索敌和伤害。",11,Sub,M(0,4)));
            }
            var stamps=new List<double>{q.Pre,q.Land};
            if(q.N==53){
                stamps.AddRange(new[]{5834,5841.7,5843.1,5843.167});
                details.Children.Add(WrapText("满位花 3 费落下沙地兽。录像能核对费用与余位。E5 是试摆假设，技能就绪不等于已经启动。",11,Amber,M(0,4)));
            }
            if(q.N==54){
                bool later=q.Pre>=7965;
                stamps.AddRange(later?new double[]{7972,7977,7978,8004}:new double[]{7781.5,7805.333,7825.4,7826.4});
                details.Children.Add(WrapText(later?"第二轮 25 + 18 + 14 = 57 费。三人要留三位。":"第一轮 17 + 12 + 10 = 39 费。三人要留三位。",11,Amber,M(0,4)));
            }
            if(q.N==52){
                var review=q.Actor=="真言"?new[]{4915.617,5232.016}:new[]{5270.716,5336,5362};
                foreach(var time in review)if(record.data.steps.Any(e=>e.at==time))stamps.Add(time);
                details.Children.Add(WrapText("木裂冲刺途中可能减伤，不能阻挡。这里对照静态必经点，需等恢复常速再核对拦截与输出。",11,Amber,M(0,4)));
            }
            if(q.N==50){
                var check=q.Actor=="灵知"?new[]{6456.417,6466.417}:q.Lane==4?new[]{6517.567,6571.533}:new[]{6465.217,6517.4};
                foreach(var time in check)if(record.data.steps.Any(e=>e.at==time))stamps.Add(time);
                details.Children.Add(WrapText("本局画面里技能很快就绪。录像有暂停和倍速，不能由此推算你这一局的初动。",11,Amber,M(0,4)));
            }
            foreach(double t in stamps.Distinct().Where(t=>record.data.steps.Any(e=>e.at==t)).OrderBy(v=>v)){
                var mark=record.data.steps.Single(item=>item.at==t);
                var b=Stamp(record.source,t,"›",mark.note);b.Width=96;
                details.Children.Add(MarginOf(StyleKit.Left(MarginOf(b,M(0,0,7)),WrapText(mark.note,12,Ink)),M(0,6,0,0)));
            }
            var actions=new WrapPanel();
            var available=q.Try(z,clock,run);
            if(available!=null)actions.Children.Add(MarginOf(Pill("按本局练度试放",()=>{
                if(q.Try(z,clock,run) is {} trial)transfer(trial);
            },true,true,26,7),M(0,0,5,2)));
            else details.Children.Add(WrapText("仅看战例。确认本局可用且已解锁对应技能，才可带入站位试算。",11,Amber,M(0,6)));
            actions.Children.Add(Pill("看这局实录",()=>film(q.N),false,true,26,7));
            details.Children.Add(MarginOf(actions,M(0,6,0,2)));details.Children.Add(Rule(6));
        }
        foreach(var pose in trials){
            string suffix=pose.Lane is int r?" · R"+r:"";
            buttons.Children.Add(MarginOf(Pill("试摆 "+pose.Label+suffix,()=>Show(pose),false,true,27,7),M(0,5,4,2)));
        }
        if(resume!=null&&trials.Contains(resume)&&resume.RouteAllowed(z,clock))Show(resume);
        return root;
    }
}
