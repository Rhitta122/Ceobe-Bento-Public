using static Tide.V2;
namespace Tide;

// In 今昔境, a payment and a visit are distinct. New income is not
// guaranteed, and only gold has a repeatable offer. These are estimates
// on the user's present ledger, never updates to either the map or game.
internal static class GardenFuel
{
    internal sealed record Plan(int Tickets,int Gold,int Shields,int Life,int Visits,int Net){
        internal string Label{
            get{
                var lines=new List<string>();
                if(Gold>0)lines.Add(Gold+" 锭");
                if(Tickets>0)lines.Add(Tickets+" 票券");
                if(Shields>0)lines.Add(Shields+" 盾");
                if(Life>0)lines.Add(Life+" 生命");
                return string.Join("  +  ",lines);
            }
        }
    }
    internal static Plan[] Options(Run r,int? fire,int target){
        if(fire is not >0||target is <1 or >6||r.Done||r.Floor!=10)return Array.Empty<Plan>();
        var choices=GardenMarket.Choices(r);
        var offers=choices.ToDictionary(x=>x.Kind);
        var gold=offers[GardenMarket.Gold];var tickets=offers[GardenMarket.Ticket];
        var shields=offers[GardenMarket.Shield];var life=offers[GardenMarket.Life];
        int maxGold=Math.Min(target,(GardenMarket.Budget(r).Spendable??0)/gold.Price);
        var ready=new List<Plan>();
        for(int n=0;n<=maxGold;n++)for(int mask=0;mask<8;mask++){
            int t=mask&1,s=(mask>>1)&1,l=(mask>>2)&1;
            if(t==1&&tickets.Enough!=true||s==1&&shields.Enough!=true||l==1&&life.Enough!=true)continue;
            int visits=n+t+s+l;
            int net=t*tickets.Net+s*shields.Net+l*life.Net+(n>0?gold.Net+n-1:0);
            if(net<target)continue;
            // Every offered first visit adds two, every *further* gold
            // visit adds only one. Eliminate plans with avoidable spending.
            int surplus=net-target;
            if(n>=2&&surplus>=1||n==1&&surplus>=gold.Net||surplus>=2)continue;
            ready.Add(new(t*tickets.Price,n*gold.Price,s*shields.Price,l*life.Price,visits,net));
        }
        bool keep=GardenMarket.KeepGold(r,choices);
        return ready.OrderBy(z=>z.Life).ThenBy(z=>z.Shields).ThenBy(z=>z.Visits)
            .ThenBy(z=>keep?-z.Tickets:z.Tickets).ThenBy(z=>z.Gold).ToArray();
    }
}
public sealed partial class Shell
{
    int gardenGoal=2;
    void GardenFuelPanel(StackPanel panel,Board b,int? fire){
        var box=V();panel.Children.Add(box);
        RefreshFuel(box,b,fire);
    }
    void RefreshFuel(StackPanel side,Board b,int? fire){
        side.Children.Clear();
        var bar=H();
        foreach(int k in new[]{2,4,6}){
            var goal=k;
            bar.Children.Add(MarginOf(Pill("+"+k,()=>{
                if(goal==gardenGoal)return;
                gardenGoal=goal;RefreshFuel(side,b,fire);
                side.UpdateLayout();side.BringIntoView();
            },goal==gardenGoal,true,27,6),M(4,0,0,0)));
        }
        side.Children.Add(MarginOf(Pair(T("想净补",13,Skin.Accent,true),bar),M(0,8)));
        int index=gardenNode;
        if(run.Done||b.Garden!.Notice||!GardenPlan.LitOptions(b).Contains(index)||index<0||b.nodes[index].type!="故肆"){
            side.Children.Add(WrapText("故肆未确认可达，暂不合并计算。",12,Sub,M(0,5)));
            return;
        }
        if(fire is not >0){
            side.Children.Add(WrapText("须有至少 1 火才能开始。",12,Amber,M(0,5)));
            return;
        }
        var ways=GardenFuel.Options(run,fire,gardenGoal);
        if(ways.Length==0){
            side.Children.Add(WrapText("已核资源暂时凑不够。先检查余额、预留和已换标记。",12,Sub,M(0,6)));
            return;
        }
        var best=ways[0];
        string Plan(GardenFuel.Plan p)=>p.Label+"   ·   "+p.Visits+" 次，约到 "+(fire+p.Net)+" 火";
        side.Children.Add(WrapText(Plan(best),13,best.Life>0?Amber:Skin.Second,M(0,6)));
        var spare=ways.Skip(1).FirstOrDefault(z=>z.Life<=best.Life&&z.Shields<=best.Shields&&z.Gold<best.Gold);
        if(spare!=null)side.Children.Add(WrapText("少花锭    "+Plan(spare),12,Sub,M(0,5)));
        if(best.Life>0)side.Children.Add(WrapText("会花 10 生命，留意后续作战与易与。",12,Amber,M(0,5)));
        else if(best.Shields>0)side.Children.Add(WrapText("须花 10 盾，投出平沙之盾前先核对。",12,Sub,M(0,5)));
        side.Children.Add(WrapText("优先保命和护盾，已扣每次入场。按标价试算，每次换后重核余额。",12,Sub,M(0,5)));
    }
}
