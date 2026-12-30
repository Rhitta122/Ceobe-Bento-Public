// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;
namespace Tide;

internal static partial class LunchCoach
{
    // A burst of up to three ordinary operator cards at one instant.
    // No HP, squad seats, hope, withdrawable ingots or undeployed
    // operators enter the spending balance.
    internal sealed record Drop(string Name,int? Price);
    internal sealed record Landing(int Step,string Name,int? Spent,int Used,int? Left,int? Free,bool Complete,string Line)
    {
        internal int Floor{get;init;}
    }
    internal static string[] Launchable(Run r,Field v)
    {
        if(r.Done||VerifyFirst(r)||ChainLocked(r))return Array.Empty<string>();
        return v.Active.Where(n=>v.Plan.Skills.ContainsKey(BG.Identity(n))&&BG.Actors.ContainsKey(n)&&
            BattleAllowed(r,n)&&!LockRisk(r,n,false)).DistinctBy(BG.Identity).ToArray();
    }
    // Only the selected enemy is fought in 搏杀. The three pools are alternatives.
    // Level rogue6_d-1, random groups at columns 1,4,7. Never turn the
    // ordering of an external file, or an unseen enemy, into a confirmed pick.
    internal static bool SoloStage(Stage? s)=>Black&&s is {id:"ro6_duel_1",kind:"狭路相逢"};
    internal static bool Solo(Field v)=>SoloStage(v.Target);
    internal static int Preselect(Field v)=>Solo(v)?1:Duo(v)?2:0;
    internal static int OpponentLane(string id)=>id switch{
            "enemy_10114_ymgsld" or
            "enemy_2030_symon2" or
            "enemy_10104_mjcbln_2" or
            "enemy_10126_rkbomb_2" or
            "enemy_1206_msfpin_2" or
            "enemy_1191_krgrg_2" or
            "enemy_10146_nscola_2" or
            "enemy_2134_shrshep" => 1,
            "enemy_1114_rgrdmn_2" or
            "enemy_1063_rageth" or
            "enemy_1194_krgmtr" or
            "enemy_1350_mgcshp_2" or
            "enemy_2034_sythef" or
            "enemy_1273_stmgun" or
            "enemy_1356_egun_2" or
            "enemy_10116_ymgtop_2" or
            "enemy_1412_mmjump_2" or
            "enemy_10054_cjhot" or
            "enemy_2010_csdcr" or
            "enemy_2023_sypult" => 2,
            "enemy_1001_bigbo_2" or
            "enemy_1005_yokai_3" or
            "enemy_1089_ltlntc_2" or
            "enemy_1235_dsbskr_2" or
            "enemy_1309_mhboar_2" or
            "enemy_1320_wdrrl_2" or
            "enemy_1359_ekulsr_2" or
            "enemy_1362_dfat_2" or
            "enemy_10019_sgmum_2" or
            "enemy_10086_hltigr_2" or
            "enemy_10118_ymgprc" or
            "enemy_1283_sgkill_2" or
            "enemy_10108_mjclun_2" or
            "enemy_10123_uareap_2" or
            "enemy_2001_duckmi" or
            "enemy_2002_bearmi" or
            "enemy_1152_dsurch_2" or
            "enemy_10144_xdelk_2" => 3,
            _=>0
    };
    internal static Foe[] Opponents(Field f,int lane)
    {
        if(!Solo(f)||lane is <1 or >3||!Dangers.Value.TryGetValue(f.Target!.id,out var sheet))
            return Array.Empty<Foe>();
        return sheet.enemies.Where(e=>e.min==0&&e.max==1&&OpponentLane(e.id)==lane).ToArray();
    }
    internal static string SoloCheck(Run r,Field f,Foe foe)
    {
        // Per-operator options in this roster are not simultaneous deployments.
        // Never grant a mark to a different owner or promote conditional coverage.
        if(!Solo(f)||!Opponents(f,OpponentLane(foe.id)).Contains(foe))return "";
        var cues=new List<string>();
        var group=Launchable(r,f);
        void Check(Role role,string action)
        {
            string[] Slots(int grade)=>group.Where(n=>BG.Rank(r,n)>=0&&f.Plan.Skills.TryGetValue(BG.Identity(n),out var move)&&
                move.Coverage(role)==grade).Select(n=>{
                    int slot=f.Plan.Skills[BG.Identity(n)].Slot;
                    return n+(slot>0?" "+slot+"技":"");
                }).Take(3).ToArray();
            var stable=Slots(2);
            var maybe=Slots(1);
            string text=stable.Length>0?"可核对 "+string.Join("、",stable):"暂无已核准人选";
            if(maybe.Length>0)text+="。条件满足再看 "+string.Join("、",maybe);
            cues.Add(action+"。"+text+"。");
        }
        bool HasMark(string s)=>foe.marks.Contains(s);
        if(HasMark("air"))Check(Role.Air,"先找能持续对空的人，核对攻击范围");
        else if(HasMark("takeoff")||HasMark("hover"))Check(Role.Air,"升空时要能打到，或能撑到落地");
        if(HasMark("hold3"))Check(Role.HoldThree,"要拦住就得单人空出三挡，也可提前击破");
        else if(HasMark("hold2"))cues.Add("要拦住就得空出两挡，不能靠第二名干员补挡。");
        if(HasMark("armor"))Check(Role.Arts,"防御较高，先核法伤，也可查真伤或高单击");
        if(HasMark("hidden"))Check(Role.Reveal,"看清隐匿能否靠阻挡解除，否则要能反隐");
        if(HasMark("pass")||HasMark("back")||HasMark("fast"))Check(Role.Reach,"别只看挡数，核对移动后的射程和击杀时间");
        if(HasMark("element"))cues.Add("核对损伤和单人生存，没有第二个位置补行医。");
        if(cues.Count==0)cues.Add("先看能否独自接敌和限时击破。核对伤害类型、技能启动和生存，拿不稳再换对手。");
        return foe.name+"　"+string.Join(" ",cues)+"\n只对照本页技能。同一人要能独自过关，召唤物另核费用与位置。";
    }
    // Preselection in 共斗 is independent of squad capacity, battlefield
    // slots and the deployment cost printed after selection.
    internal static bool Duo(Field v)=>Black&&v.Target is {id:"ro6_duel_2",kind:"狭路相逢"};
    // The second talent is a lower bound, not income. Do not infer the selected
    // squad or the talent enhancement from a recruit, an ally or a skill choice.
    internal static bool CanSchedule(Run r,Field v)=>Preselect(v)==0&&BG.Rank(r,"可露希尔")==2&&
        Launchable(r,v).Contains("可露希尔")&&Ready(r,v.Target,v.TeamOnly).Contains("可露希尔");
    internal static Landing[] Sequence(Run r,Field v,int? available,int? open,params Drop[] hand)=>
        SequenceAt(r,v,available,open,0,hand);
    internal static Landing[] SequenceAt(Run r,Field v,int? available,int? open,int floor,params Drop[] hand)
    {
        int limit=Preselect(v);
        if(floor!=0&&(floor is not (-3 or -4)||!CanSchedule(r,v)))return Array.Empty<Landing>();
        if(hand.Length is <1 or >3||limit>0&&hand.Length>limit||available<floor||available>999||open is <0 or >99||
            hand.Any(d=>d.Price is <0 or >999)||hand.Select(d=>BG.Identity(d.Name)).Distinct().Count()!=hand.Length)
            return Array.Empty<Landing>();
        var allowed=Launchable(r,v);
        if(hand.Any(d=>!allowed.Contains(d.Name)))return Array.Empty<Landing>();
        var steps=new List<Landing>();
        int? spend=0;int used=0;
        foreach(var d in hand){
            // Each one-star in the checked operator table ignores the unit limit.
            bool extra=BG.Actors[d.Name].stars==1;
            spend+=d.Price;used+=extra?0:1;
            int? left=available-spend,free=open-used;
            string caption=(steps.Count+1)+"  "+d.Name+(extra?"（免位）":"")+"   "+
                (d.Price==null?"填手牌实价":left==null?"填当前费用":
                left<floor?(floor==0?"":"按下限 "+floor+"，")+"差 "+(floor-left)+" 费":
                left<0?"付后 "+left+" 费（下限 "+floor+"）":"余 "+left+" 费")+" · "+
                (free==null?"填剩余部署位":free<0?"差 "+(-free)+" 位":"余 "+free+" 位");
            var step=new Landing(steps.Count+1,d.Name,spend,used,left,free,left>=floor&&free>=0,caption){Floor=floor};
            steps.Add(step);
            if(!step.Complete)break;
        }
        return steps.ToArray();
    }

    // A new reading invalidates every old quote. The remaining order is
    // preserved by operator identity, never by the hand's screen coordinates.
    internal sealed class LandingQueue
    {
        internal List<Drop> Hand {get;}=new();
        readonly HashSet<string> used=new(StringComparer.Ordinal);
        internal int? Cash,Slots;
        internal int Floor{get;private set;}
        internal void SetFloor(int n){
            if(n is not (0 or -3 or -4))throw new ArgumentOutOfRangeException(nameof(n));
            if(Cash<n)Cash=null;
            Floor=n;
        }
        internal string Last {get;private set;}="";
        internal bool Used(string name)=>used.Contains(BG.Identity(name));
        internal int CountUsed=>used.Count;
        int selectedFor;
        string[] confirmed=Array.Empty<string>();
        internal bool Bound=>selectedFor!=0;
        internal bool OneOnly=>selectedFor==2&&confirmed.Length==1;
        internal int Limit(Field v)=>OneOnly&&Duo(v)?1:Preselect(v);
        internal List<string> Pair{get;}=new();
        // The normal check always requires the full hand. Only the player's
        // explicit confirmation can narrow a duo to a one-card estimate.
        internal bool Bind(Run r,Field f)=>Confirm(r,f,false);
        internal bool BindOne(Run r,Field f)=>Duo(f)&&Confirm(r,f,true);
        bool Confirm(Run r,Field f,bool single){
            int cap=Preselect(f),count=single?1:cap;
            if(cap==0||Bound||used.Count!=0||Hand.Count!=0||Pair.Count!=count||
                Pair.Select(BG.Identity).Distinct().Count()!=count)return false;
            var allowed=Launchable(r,f);
            if(!Pair.All(n=>allowed.Contains(n)))return false;
            ClearPrices();selectedFor=cap;confirmed=Pair.ToArray();return true;
        }
        internal bool Within(Field v)=>Preselect(v) is >0 and var cap
            ?selectedFor==cap&&Pair.SequenceEqual(confirmed)&&
                used.Count+Hand.Count<=confirmed.Length&&Hand.All(x=>Pair.Contains(x.Name)&&!Used(x.Name))&&
                used.All(n=>Pair.Any(y=>BG.Identity(y)==n))
            :!Bound&&Pair.Count==0;
        internal bool Continue(Run r,Field f,string first)
        {
            if(!Within(f)||Hand.Count==0||first!=Hand[0].Name||Hand.Any(d=>Used(d.Name))||
                SequenceAt(r,f,Cash,Slots,Floor,Hand.ToArray()).FirstOrDefault() is not {Complete:true})return false;
            used.Add(BG.Identity(first));Last=first;
            Hand.RemoveAt(0);
            ClearPrices();
            return true;
        }
        internal void ClearPrices()
        {
            Cash=Slots=null;Floor=0;
            for(int i=0;i<Hand.Count;i++)Hand[i]=Hand[i] with{Price=null};
        }
        internal void Reset()
        {
            Last="";used.Clear();Hand.Clear();Pair.Clear();selectedFor=0;confirmed=Array.Empty<string>();ClearPrices();
        }
    }
    internal static string RepriceHint(string name,int rank,int slot)
    {
        if(!People.Value.TryGetValue(name,out var p)||rank<0||rank>=p.block.Length||
           slot<0||slot>p.skills.Length||slot>0&&p.skills[slot-1].phase>rank)return "";
        string move=slot>0?p.skills[slot-1].key:"";
        return move switch{
            "skchr_closur_2"=>ClosurCheck,
            "skchr_svash2_1"=>"凛御银灰一技能触发时回 10 费，另有一张干员牌减 5 费。看风雪之眼右侧的近卫、术师、狙击，按实际亮牌核价。不要再手动加回。",
            "skchr_svash2_2"=>"凛御银灰二技能 7 级最多让前方 6 个目标失去隐匿 5 秒。风雪之眼附近一张牌减 11 费，优先看右侧近卫、术师、狙击。手牌会重排，按姓名核现价，不能当成已经回费。",
            "skchr_ines_1" or "skchr_ines_2" when rank==1=>"伊内丝精一还没有影哨。先安排好撤退后的反隐。",
            "skchr_svash2_3"=>"凛御银灰在场会重排手牌。认名字和现价，别照原格子下人。",
            "skchr_ines_3"=>"伊内丝三技能首放留下影哨就离场。这里排本人再次上场，放哨不算接住第一波。",
            "skchr_spikes_1"=>"芳汀一技能期间不阻挡。要他挡人就错开开技时间。",
            "skchr_phatm2_2"=>"酒神本人与猫分开算。先给要落的猫留费，别让杂兵抢先触发。",
            "skchr_phatm2_1"=>"酒神一技能靠攻击回技。先确认打得到目标，再看能否接上束缚。",
            _ when p.key=="char_496_wildmn"&&rank>=1=>
                "野鬃"+(rank==1?"首次":"")+"部署后，重看尚未部署的近卫牌价。",
            _ when p.key=="char_1036_fang2"&&rank>=1=>
                "历阵锐枪芬首发和撤退后的下一张牌都要核价，已显示的折扣不用再减。",
            _ when p.branch=="bearer"=>"开技能时要看实际阻挡，别把正在回费的旗手当作稳定挡线。",
            _ when p.branch=="librator"=>"未开技能时不阻挡，先安排接线干员。",
            _ when p.branch=="merchant"=>"在场会持续扣费，先核对新余额再放下一人。",
            _=>""
        };
    }
    internal static string LandingAlert(Run r,Field v,string name)
        =>v.Plan.Skills.TryGetValue(BG.Identity(name),out var picked)?RepriceHint(name,BG.Rank(r,name),picked.Slot):"";

    internal static string CrewIncome(Run r,Field v)
    {
        string gain=OpenerRelic(r);
        if(gain=="")return "";
        var names=Launchable(r,v).Where(n=>BG.Actors[n].job=="先锋").ToArray();
        return names.Length==0?"":gain+"  ·  "+string.Join("、",names)+"。"+
            (Black?"先锋开技能才另得 3 费。":"每个在场先锋每 3 秒加 1 费，最多 8 层。")+"到账后再用。";
    }
}

public sealed partial class Shell
{
    UIElement LandingPanel(Meal.Field v,bool second,string[] ready)
    {
        const string id="落地顺序 · ";
        int cap=Meal.Preselect(v);
        bool limited=cap>0,solo=cap==1;
        int lane=0; Meal.Foe? rival=null;
        string title=solo?"搏杀 · 选对手，核对一人":limited?"共斗 · 核对两人手牌":second?"试排决战手牌":"试排前三人";
        var inner=V();
        var plan=new Meal.LandingQueue();
        var order=plan.Hand;
        int trial=0;
        var pad=new TallyPad(this,id);
        void Show(){
            inner.Children.Clear();
            int limit=plan.Limit(v);
            if(limited){
                string names=plan.Bound?string.Join("、",plan.Pair):"预选的人";
                Detail("狭路留人","若黑潭出现「消耗螺旋」，每人只能参加一场狭路相逢。"+names+"即使没部署，也别先算进下一场。看到无法出战后，在本局设置点「暂离」，确认能上再点「归队」。",Skin.Second);
            }
            if(solo&&!plan.Bound){
                void ClearPick(){
                    plan.Reset();rival=null;pad.Close();trial=0;
                }
                Detail("预选规则","先看现场三位对手。点一侧查对应人选。游戏里换了对手，请点「敌人已刷新」重选。也可以直接核对实际手牌。",Skin.Light);
                var lanes=new WrapPanel();
                foreach(int place in new[]{1,2,3}){
                    string side=place==1?"左 · 零件":place==2?"中 · 零件等":"右 · 收藏品";
                    lanes.Children.Add(LunchButton(side,()=>{
                        ClearPick();lane=place==lane?0:place;Show();
                    },lane==place,id+"对手 "+place));
                }
                if(lane>0||plan.Pair.Count!=0)lanes.Children.Add(LunchButton("敌人已刷新",()=>{
                    ClearPick();lane=0;Show();
                },false,id+"敌人已刷新"));
                inner.Children.Add(lanes);
                if(lane>0){
                    var rivals=new WrapPanel();
                    foreach(var entry in Meal.Opponents(v,lane)){
                        rivals.Children.Add(LunchButton(entry.name,()=>{
                            bool same=rival==entry;ClearPick();rival=same?null:entry;Show();
                        },entry==rival,id+"对手 "+entry.name));
                    }
                    inner.Children.Add(rivals);
                    if(rival!=null)Detail("单挑核对",Meal.SoloCheck(run,v,rival),Skin.Light);
                    else Detail("对手待核","只选画面里看到的那一位。列表找不到就保留待核。",Skin.Second);
                }
            }
            if(limited&&!plan.Bound){
                inner.Children.Add(WrapText(solo?"预选时的 0 费只用来点名。进入战场后再核对亮起的那一人。":"进场后再核对手牌，按亮牌实价试算。预选的 0 费不代表免费部署。",13,Skin.Second,M(0,6,0,6)));
                var names=new WrapPanel();
                foreach(string name in ready){
                    bool chosen=plan.Pair.Contains(name);
                    var b=LunchButton((chosen?"✓ ":"")+name,()=>{
                        if(plan.Bound)return;
                        if(!plan.Pair.Remove(name)&&plan.Pair.Count<cap)plan.Pair.Add(name);
                        Show();
                    },chosen,id+"点名 "+name);
                    b.IsEnabled=chosen||plan.Pair.Count<cap;names.Children.Add(b);
                }
                inner.Children.Add(names);
                var button=LunchButton("核对实战手牌  "+plan.Pair.Count+" / "+cap,()=>{
                    if(plan.Bind(run,v))Show();
                },true,id+(solo?"确认一人":"确认两人"));
                button.IsEnabled=plan.Pair.Count==cap;
                inner.Children.Add(button);
                if(!solo&&plan.Pair.Count==1){
                    inner.Children.Add(LunchButton("已确认只选 1 人 · 单人试算",()=>{
                        if(plan.BindOne(run,v))Show();
                    },false,id+"仅一人试算"));
                    Detail("单人核对","只适用于已确认仅带一人进场。第二张没看清或还在转场时，请等手牌显示完整。",Skin.Light);
                }
                if(solo)Detail("单人限制","仅按选 1 人的规则核对。多出的部署位不能换成第二个人，入场人数不同就先按现场核实。",Skin.Light);
                else Detail("两人限制","共斗按两人上限核对。还没核清手牌就先不算，部署位多也不能补第三人。",Skin.Light);
                return;
            }
            if(limited){
                Detail("实战名单",(plan.OneOnly?"共斗单人试算  ·  ":"已核对  ·  ")+string.Join("、",plan.Pair),Skin.Light);
                if(solo&&rival!=null)Detail("对手已选","对手  ·  "+rival.name+"。已刷新或换人时请重核。",Skin.Second);
                inner.Children.Add(LunchButton(solo?"重新核对对手和人选":plan.OneOnly?"重新核对人数和人选":"重新核对两人",()=>{pad.Close();plan.Reset();trial=0;lane=0;rival=null;Show();},false,id+"换人"));
            }
            string guide=solo?"点已核对的干员，按战斗画面填写当前费用、可用部署位和实际牌价。":limited?"按实际落地顺序点名字，填战场现价。不要把选人时的零费带进来。":second?"只点莲座已送达且手牌已亮的人。转场冷却清零，费用看新手牌。":
                "按本页预排点 1 到 3 人，再点名字可移除。只选当前可部署的人。";
            inner.Children.Add(WrapText(guide,12,Skin.Second,M(0,5,0,6)));
            void Detail(string code,string text,string color){
                var detail=WrapText(text,13,color,M(0,4,0,4));detail.Uid=id+code;inner.Children.Add(detail);
            }
            if(plan.Last!=""&&!solo&&!plan.OneOnly){
                Detail("续排提示",plan.Last+" 已下   /   重新填当前费用、余位和剩余牌价。已扣的不用再扣。",Skin.Accent);
                string alert=Meal.LandingAlert(run,v,plan.Last);
                if(alert!="")Detail("上手变化",alert,Skin.Light);
            }
            var cards=new WrapPanel();
            foreach(string name in ready){
                if(plan.Used(name)||limited&&!plan.Pair.Contains(name))continue;
                int i=order.FindIndex(d=>d.Name==name);
                var pick=LunchButton((i>=0?(i+1)+"  ":"")+name,()=>{
                    pad.Close();
                    int ix=order.FindIndex(d=>d.Name==name);
                    if(ix>=0)order.RemoveAt(ix);
                    else if(!plan.Used(name)&&(limited?plan.Pair.Contains(name)&&order.Count+plan.CountUsed<limit:order.Count<3))order.Add(new(name,null));
                    Show();
                },i>=0,id+name);
                pick.IsEnabled=i>=0||(limited?order.Count+plan.CountUsed<limit:order.Count<3);
                cards.Children.Add(pick);
            }
            inner.Children.Add(cards);
            if(limited&&plan.CountUsed==limit){
                if(plan.OneOnly)Detail("共斗单人完成","这一人已落地。共斗按实际点名的一人结算费用，余位不补第二人。",Skin.Accent);
                else if(solo)Detail("单人完成","这一人已落地。召唤物按自己的手牌费用和占位另算，不扣同名地图道具。",Skin.Accent);
                else Detail("双人完成","两位干员已排完。余下部署位不增加可选人数。",Skin.Accent);
                return;
            }
            if(!second&&!solo&&plan.Last==""&&order.Count>0){
                var costs=Meal.EntryCosts.For(run);
                if(costs.StartNote() is {Length:>0} cue)Detail("开场",cue,Skin.Second);
                foreach(var chosen in order.Where(d=>d.Price==null))
                    if(costs.Card(chosen.Name,BG.Rank(run,chosen.Name)) is {Changed:true} current)
                        Detail("首放 "+chosen.Name,chosen.Name+"   /   "+current.Text+"。仍按亮牌填实价。",Skin.Second);
            }
            if(!second&&!limited&&Meal.CanSchedule(run,v)){
                Detail("调度说明","这场带了精二可露希尔，没下场也能用「极限调度」。请确认下限，没核实天赋强化就按 -3 算。",Skin.Second);
                var limits=new WrapPanel();
                foreach(int threshold in new[]{0,-3,-4}){
                    limits.Children.Add(LunchButton(threshold==0?"未确认 · 按 0":threshold==-3?"已带 · 下限 -3":"强化已核 · 下限 -4",()=>{
                        pad.Close();plan.SetFloor(threshold);Show();
                    },threshold==plan.Floor,id+"下限 "+threshold));
                }
                inner.Children.Add(limits);
                if(plan.Floor<0){
                    Detail("负费说明","当前费用照画面填。已是负数就点对应值。下限不加钱，连续几手共用，落地后重核。",Skin.Second);
                    var debt=new WrapPanel();
                    for(int j=-1;j>=plan.Floor;j--){
                        int amount=j;
                        debt.Children.Add(LunchButton("现 "+amount,()=>{
                            pad.Close();plan.Cash=amount;Show();
                        },plan.Cash==amount,id+"当前 "+amount));
                    }
                    inner.Children.Add(debt);
                }
            }else plan.SetFloor(0);
            var fields=new List<(string,int?,int,string,Action<int?>)>{
                ("当前费用",plan.Cash<0?null:plan.Cash,3,plan.Cash<0?plan.Cash.ToString()!:"待核",x=>plan.Cash=x),
                ("剩余部署位",plan.Slots,2,"待核",x=>plan.Slots=x)
            };
            foreach(var item in order){
                string who=item.Name;
                fields.Add((who+"实价",item.Price,3,"待核",x=>{
                    int i=order.FindIndex(z=>z.Name==who);
                    if(i>=0)order[i]=order[i] with{Price=x};
                }));
            }
            inner.Children.Add(pad.Fields(fields.ToArray()));
            var steps=plan.Within(v)?Meal.SequenceAt(run,v,plan.Cash,plan.Slots,plan.Floor,order.ToArray()):Array.Empty<Meal.Landing>();
            foreach(var s in steps){
                var line=WrapText(s.Line,13,s.Complete?Skin.Accent:Amber,M(0,2,0,1));
                line.Uid=id+"检查 "+s.Step;inner.Children.Add(line);
            }
            if(steps.Length>0){
                var first=steps[0];
                string cue=Meal.LandingAlert(run,v,first.Name);
                if(cue!="")Detail("首手提醒",cue,Skin.Light);
            }
            if(Meal.CanTrial(run,v,steps)){
                var modes=new StackPanel();
                var row=new WrapPanel();modes.Children.Add(row);
                int max=BG.Rank(run,"可露希尔")>=2?10:7;
                for(int j=1;j<=max;j++){
                    int lv=j;
                    if(lv==8){row=new WrapPanel();modes.Children.Add(row);}
                    row.Children.Add(LunchButton(lv<=7?lv+" 级":"专 "+(lv-7),()=>{
                        pad.Close();trial=lv==trial?0:lv;Show();
                    },trial==lv,id+"试算等级 "+lv));
                }
                Detail("试算说明","模型扩展   /   选实际技能等级，比较第二人能否接上。假定能开技，未计费用上限和其他收支。",Skin.Second);
                inner.Children.Add(modes);
                if(Meal.PreviewOpening(run,v,steps,trial) is {} trialResult)
                    Detail("开技比较",trialResult.Caption(steps[1].Name)+"技能和余额以实况为准，表内仍按当前费用。",Skin.Light);
            }else trial=0;
            if(order.Count>0||plan.Last!=""){
                var ops=new WrapPanel();
                if(steps.Length>0&&steps[0].Complete){
                    string confirmed=steps[0].Name;
                    ops.Children.Add(LunchButton("确认"+confirmed+"已下",()=>{
                        pad.Close();if(!plan.Continue(run,v,confirmed))plan.Reset();Show();
                    },true,id+"续排"));
                }
                if(order.Count>0)
                    ops.Children.Add(LunchButton("重填价格与余位",()=>{pad.Close();plan.ClearPrices();Show();},false,id+"重核"));
                if(!limited)ops.Children.Add(LunchButton("从头试排",()=>{pad.Close();plan.Reset();Show();},false,id+"重排"));
                inner.Children.Add(ops);
            }
            string note=steps.Length<order.Count?"前一步还没落定，后面先不扣费。":"";
            if(!solo&&steps.Length>0&&steps[^1] is {Complete:true,Free:0})
                note+="部署位用完了。需要机动补位时，先安排谁能撤。";
            inner.Children.Add(WrapText((solo||plan.OneOnly)?"只核一人。缺费用或部署位时先等，试算不记入对局。":note+"确认后按新手牌续排，不记入对局。再部署请从头试排，召唤物另算。",12,Skin.Dim,M(0,4)));
        }
        pad.Repaint=Show;
        var toggle=LunchButton(title,()=>{},false,id+"展开");
        toggle.Click+=(_,_)=>{
            if(inner.Children.Count==0){toggle.Content="收起顺序";Show();}
            else {inner.Children.Clear();trial=0;plan.Reset();pad.Close();toggle.Content=title;}
        };
        return V(toggle,inner);
    }
}
