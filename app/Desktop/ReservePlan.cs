using Bento.Strategy;
using Cost=Bento.Strategy.ChainBudget.Cost;
using Budget=Bento.Strategy.ChainBudget;
namespace Tide;

// Compare spending modes *on the same checked line-up*. A future recruit
// may consume resource headroom, but can never fill a required seat early.
internal static class ReservePlan
{
    internal enum Act{Wait,Reserve,Recruit,Hire,Advance,Shop,Ticket}
    internal enum Mode{Both,Now,Keep,Pass}
    internal sealed record Wish(string Name,Budget.Road? Path=null,Cost? Price=null,bool Verified=false);
    internal sealed record Option(Budget.Opening Course,Act Kind,string Who="",bool Permanent=false,
        int Additional=0,bool Relevant=false,string Detail="");
    internal sealed record Offer(Mode Mode,Option Action,Budget.Choice Plan,bool Goal,Cost AfterPurchase,
        string Reason,bool Preferred=false);
    internal sealed record Results(Offer[] Rows,string[] Notes){
        internal Offer[] Preferred=>Rows.Where(z=>z.Preferred).ToArray();
    }
    internal static string Title(Mode mode)=>mode switch{Mode.Both=>"兼得",Mode.Now=>"现在投入",Mode.Keep=>"为目标留资",_=>"暂缓"};
    // This gap belongs to the displayed opening and road only. An alternative
    // on another road must not inherit the same future opportunity.
    internal static string TargetLine(Offer choice,Wish? verified)
    {
        if(verified is not {Verified:true,Path:{Known:true} route,Price:{Valid:true} price})return "";
        var name=verified.Name;
        if(choice.Goal&&choice.Mode==Mode.Now)return name+" 已在本次招募中，不重复留资。";
        if(route.Label!=choice.Plan.Route)return name+" 只在"+route.Label+"核实过，本路线未预留。";
        string Parts(Cost x)=>string.Join("、",new[]{x.Coins>0?x.Coins+" 锭":"",x.Hope>0?x.Hope+" 希望":"",
            x.Actions>0?x.Actions+" 行动":""}.Where(t=>t!=""));
        if(choice.Goal)return price==default?name+" 已核实可免费取得。":"已为"+name+"留出 "+Parts(price)+"。";
        if(choice.Action.Kind==Act.Hire&&BossGuide.Identity(choice.Action.Who)==BossGuide.Identity(name))
            return name+" 仅限应急，不能当作常驻招募。";
        var gap=price-choice.Plan.Left;
        if(!choice.Plan.Left.Covers(price))return "若同时保留"+name+"，还少 "+Parts(gap)+"。";
        return "本项未给"+name+"另留资源。";
    }
    internal static bool Extra(ChainSheet.Member[] line,Role[] required,Role what)=>what!=Role.None&&
        Enum.IsDefined(typeof(Role),what)&&line.Length>required.Length&&required.Length<24&&
        ChainSheet.Cover(line,required.Append(what).ToArray()).Full;
    internal static Results Compare(Cost? cash,Cost? keep,Option[] available,Budget.Road[] paths,
                                    Wish? wish,IEnumerable<string> held,bool goalFirst)
    {
        var notes=new HashSet<string>(StringComparer.Ordinal);
        var choices=new List<Offer>();
        var has=held.Select(BossGuide.Identity).ToHashSet(StringComparer.Ordinal);
        bool named=!string.IsNullOrWhiteSpace(wish?.Name)&&BossGuide.Actors.ContainsKey(wish!.Name);
        string aim=named?BossGuide.Identity(wish!.Name):"";
        var roads=paths.Where(p=>!string.IsNullOrWhiteSpace(p.Label)&&p.Known&&p.Fare is {Valid:true})
            .GroupBy(p=>p.Label).Where(g=>g.Count()==1).Select(g=>g.Single()).ToArray();
        bool owned=named&&has.Contains(aim);
        bool locked=named&&!owned&&wish is {Verified:true,Price:{Valid:true},Path:{Known:true}}&&roads.Contains(wish.Path);
        if(owned)notes.Add("目标已在已招记录中，不重复留资。");
        else if(named&&!locked)notes.Add("只记心愿。目标、实价或路径未锁定，不预扣资源。");
        if(roads.Length==0)notes.Add("先核对本层主线或备线的费用。");
        if(available.Length==0)notes.Add("先核实两战编队、分支和补位报价。");
        if(cash is not {Valid:true} wallet||keep is not {Valid:true} manual){
            notes.Add("先核对余额和预留。");return new(Array.Empty<Offer>(),notes.ToArray());
        }
        foreach(var item in available){
            if(item.Course.First is not {Valid:true} first||!item.Course.Fits||
                item.Additional is <0 or >2||!Enum.IsDefined(typeof(Act),item.Kind))continue;
            bool permanent=item.Kind==Act.Recruit&&item.Permanent;
            bool actor=item.Kind is Act.Recruit or Act.Hire or Act.Advance or Act.Reserve;
            string id=actor?BossGuide.Identity(item.Who):"";
            if(actor&&(!BossGuide.Actors.ContainsKey(item.Who)||
                (item.Kind is Act.Advance or Act.Reserve)!=has.Contains(id))||
                item.Kind==Act.Hire&&(item.Permanent||first.Hope!=0)||
                (item.Kind is Act.Recruit or Act.Advance)&&first.Coins!=0||
                item.Kind==Act.Wait&&(first!=default||item.Who!=""||item.Relevant)||
                item.Kind==Act.Ticket&&(item.Who!=""||first.Hope!=0||item.Relevant)||
                item.Kind==Act.Shop&&(first.Hope!=0||!item.Relevant||string.IsNullOrWhiteSpace(item.Who)))continue;
            bool same=named&&actor&&id==aim;
            bool got=permanent&&same;
            foreach(var road in roads){
                foreach(bool save in new[]{false,true}){
                    if(save&&(!locked||same||road!=wish!.Path))continue;
                    Cost guard=manual+(save?wish!.Price!.Value:default);
                    var plans=Budget.Solve(wallet,guard,new[]{item.Course},new[]{road});
                    foreach(var s in plans.Checks)notes.Add((save?"留资后 · ":"")+s);
                    foreach(var q in plans.Choices){
                        var group=save?(item.Kind==Act.Wait?Mode.Keep:Mode.Both):
                            item.Kind==Act.Wait?Mode.Pass:Mode.Now;
                        string reason=got?"眼下能招到目标，不重复留资。":
                            save?"只在"+road.Label+"另留 "+ChainSheet.Cash(wish!.Price!.Value)+"，未把目标算进战力。":
                            item.Kind==Act.Ticket?"只扣假设购券价，没开券不计人。":
                            item.Kind==Act.Hire?"应急随队完成一战即离队，未部署也算。":"";
                        choices.Add(new(group,item,q,save||got,wallet-first,reason+item.Detail));
                    }
                }
            }
        }

        // Prefer checked duty coverage and the user's stated goal. Never
        // exchange resources or count a projected high roll as a certain gain.
        (int,int,int,int) Order(Offer x){
            int target=x.Goal?1:0,extra=x.Action.Additional;
            return (goalFirst?target:extra,goalFirst?extra:target,x.Action.Relevant?1:0,x.Action.Kind==Act.Ticket?-1:0);
        }
        bool Dominated(Offer x,IEnumerable<Offer> pool)=>pool.Any(y=>y.Plan.Left!=x.Plan.Left&&y.Plan.Left.Covers(x.Plan.Left));
        if(choices.Count==0)return new(Array.Empty<Offer>(),notes.ToArray());
        var top=choices.Max(Order);
        var best=choices.Where(x=>Order(x)==top).ToArray();
        var rows=choices.Select(x=>x with{Preferred=Order(x)==top&&!Dominated(x,best)})
            .OrderByDescending(x=>x.Preferred).ThenByDescending(Order)
            .ThenBy(x=>x.Action.Kind==Act.Wait?0:1).ThenBy(x=>x.Plan.Route,StringComparer.Ordinal).ToArray();
        return new(rows,notes.ToArray());
    }
}
