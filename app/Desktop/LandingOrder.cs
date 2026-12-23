// SPDX-License-Identifier: AGPL-3.0-only
using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;
namespace Tide;

internal static partial class LunchCoach
{
    // A burst of up to three ordinary operator cards at one instant.
    // No HP, squad seats, hope, withdrawable ingots or undeployed
    // operators enter the spending balance.
    internal sealed record Drop(string Name,int? Price);
    internal sealed record Landing(int Step,string Name,int? Spent,int Used,int? Left,int? Free,bool Complete,string Line);
    internal static string[] Launchable(Run r,Field v)
    {
        if(r.Done||VerifyFirst(r)||ChainLocked(r))return Array.Empty<string>();
        return v.Active.Where(n=>v.Plan.Skills.ContainsKey(BG.Identity(n))&&BG.Actors.ContainsKey(n)&&
            BattleAllowed(r,n)&&!LockRisk(r,n,false)).DistinctBy(BG.Identity).ToArray();
    }
    internal static Landing[] Sequence(Run r,Field v,int? available,int? open,params Drop[] hand)
    {
        if(hand.Length is <1 or >3||available is <0 or >999||open is <0 or >99||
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
                (d.Price==null?"填手牌实价":left==null?"填当前费用":left<0?"差 "+(-left)+" 费":"余 "+left+" 费")+" · "+
                (free==null?"填剩余部署位":free<0?"差 "+(-free)+" 位":"余 "+free+" 位");
            var step=new Landing(steps.Count+1,d.Name,spend,used,left,free,left>=0&&free>=0,caption);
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
        internal string Last {get;private set;}="";
        internal bool Used(string name)=>used.Contains(BG.Identity(name));
        internal bool Continue(Run r,Field f,string first)
        {
            if(Hand.Count==0||first!=Hand[0].Name||Hand.Any(d=>Used(d.Name))||
                Sequence(r,f,Cash,Slots,Hand.ToArray()).FirstOrDefault() is not {Complete:true})return false;
            used.Add(BG.Identity(first));Last=first;
            Hand.RemoveAt(0);
            ClearPrices();
            return true;
        }
        internal void ClearPrices()
        {
            Cash=Slots=null;
            for(int i=0;i<Hand.Count;i++)Hand[i]=Hand[i] with{Price=null};
        }
        internal void Reset()
        {
            Last="";used.Clear();Hand.Clear();ClearPrices();
        }
    }
    internal static string RepriceHint(string name,int rank,int slot)
    {
        if(!People.Value.TryGetValue(name,out var p)||rank<0||rank>=p.block.Length||
           slot<0||slot>p.skills.Length||slot>0&&p.skills[slot-1].phase>rank)return "";
        string move=slot>0?p.skills[slot-1].key:"";
        return move switch{
            "skchr_svash2_1"=>"凛御银灰一技能触发时回 10 费，另有一张干员牌减 5 费。看风雪之眼右侧的近卫、术师、狙击，按实际亮牌核价。不要再手动加回。",
            "skchr_svash2_2"=>"凛御银灰二技能 7 级最多让前方 6 个目标失去隐匿 5 秒。手牌会重排，减一张牌的费用，不能当成已经回费。",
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
        string title=second?"试排决战手牌":"试排前三人";
        var inner=V();
        var plan=new Meal.LandingQueue();
        var order=plan.Hand;
        var pad=new TallyPad(this,id);
        void Show(){
            inner.Children.Clear();
            string guide=second?"只点莲座已送达且手牌已亮的人。转场冷却清零，费用看新手牌。":
                "按本页预排点 1 到 3 人，再点名字可移除。只选当前可部署的人。";
            inner.Children.Add(WrapText(guide,12,Skin.Second,M(0,5,0,6)));
            void Detail(string code,string text,string color){
                var detail=WrapText(text,13,color,M(0,4,0,4));detail.Uid=id+code;inner.Children.Add(detail);
            }
            if(plan.Last!=""){
                Detail("续排提示",plan.Last+" 已下   /   重新填当前费用、余位和剩余牌价。已扣的不用再扣。",Skin.Accent);
                string alert=Meal.LandingAlert(run,v,plan.Last);
                if(alert!="")Detail("上手变化",alert,Skin.Light);
            }
            var cards=new WrapPanel();
            foreach(string name in ready){
                if(plan.Used(name))continue;
                int i=order.FindIndex(d=>d.Name==name);
                var pick=LunchButton((i>=0?(i+1)+"  ":"")+name,()=>{
                    pad.Close();
                    int ix=order.FindIndex(d=>d.Name==name);
                    if(ix>=0)order.RemoveAt(ix);
                    else if(order.Count<3)order.Add(new(name,null));
                    Show();
                },i>=0,id+name);
                pick.IsEnabled=i>=0||order.Count<3;
                cards.Children.Add(pick);
            }
            inner.Children.Add(cards);
            if(!second&&plan.Last==""&&order.Count>0){
                var costs=Meal.EntryCosts.For(run);
                if(costs.StartNote() is {Length:>0} cue)Detail("开场",cue,Skin.Second);
                foreach(var chosen in order.Where(d=>d.Price==null))
                    if(costs.Card(chosen.Name,BG.Rank(run,chosen.Name)) is {Changed:true} current)
                        Detail("首放 "+chosen.Name,chosen.Name+"   /   "+current.Text+"。仍按亮牌填实价。",Skin.Second);
            }
            var fields=new List<(string,int?,int,string,Action<int?>)>{
                ("当前费用",plan.Cash,3,"待核",x=>plan.Cash=x),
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
            var steps=Meal.Sequence(run,v,plan.Cash,plan.Slots,order.ToArray());
            foreach(var s in steps){
                var line=WrapText(s.Line,13,s.Complete?Skin.Accent:Amber,M(0,2,0,1));
                line.Uid=id+"检查 "+s.Step;inner.Children.Add(line);
            }
            if(steps.Length>0){
                var first=steps[0];
                string cue=Meal.LandingAlert(run,v,first.Name);
                if(cue!="")Detail("首手提醒",cue,Skin.Light);
            }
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
                ops.Children.Add(LunchButton("从头试排",()=>{pad.Close();plan.Reset();Show();},false,id+"重排"));
                inner.Children.Add(ops);
            }
            string note=steps.Length<order.Count?"前一步还没落定，后面先不扣费。":"";
            if(steps.Length>0&&steps[^1] is {Complete:true,Free:0})
                note+="部署位用完了。需要机动补位时，先安排谁能撤。";
            inner.Children.Add(WrapText(note+"确认后按新手牌续排，不记入对局。再部署请从头试排，召唤物另算。",12,Skin.Dim,M(0,4)));
        }
        pad.Repaint=Show;
        var toggle=LunchButton(title,()=>{},false,id+"展开");
        toggle.Click+=(_,_)=>{
            if(inner.Children.Count==0){toggle.Content="收起顺序";Show();}
            else {inner.Children.Clear();plan.Reset();pad.Close();toggle.Content=title;}
        };
        return V(toggle,inner);
    }
}
