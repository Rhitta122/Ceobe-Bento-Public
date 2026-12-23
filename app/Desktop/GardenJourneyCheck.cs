namespace Tide;
public sealed partial class Shell
{
    static void JourneyChecks(Action<bool,string> check){
        var walks=GardenJourneys.All;
        check(walks.Length==17&&walks.Sum(w=>w.Test.Length)==18&&walks.Select(w=>w.Bv).Distinct().Count()==13,
            "13 稿相邻走法对照，18 组连续记录合并重叠后 17 段");
        var opening=walks[0];var entries=opening.Steps;
        check(opening.Fee==9&&entries.Select(v=>v.Map.Here!.type).SequenceEqual(new[]{"先行一步","误入奇境","诡意行商","指点迷津"})&&
              entries.Select(v=>v.Time).SequenceEqual(new[]{7177.5,7433,7692,7731}),"见字祠同列三次纵移有四次前后画面");
        check(!(opening with{Bv=opening.Bv+"?"}).Valid&&!(opening with{Goal=2}).Valid&&
              !(opening with{Steps=new[]{entries[0],entries[2],entries[1],entries[3]}}).Valid&&
              !(opening with{Steps=entries.Select((v,k)=>k==0?v with{Next=0}:v).ToArray()}).Valid&&
              !(opening with{Steps=entries.Select((v,k)=>k==1?v with{Side=false}:v).ToArray()}).Valid,
              "拒绝注入链接、调序、错目标、越格和跳过价签");
        var snapshot=JsonSerializer.Serialize(walks);
        int tested=0,priced=0,compared=0,old=0,outside=0;
        foreach(var choice in walks){
            var simulated=new Run{Difficulty=18};
            for(int i=0;i<choice.Steps.Length;i++){
                var shot=choice.Steps[i];
                var board=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(shot.Map))!;
                simulated.Take(board);
                if(GardenData.Ticket(simulated)!=null||!choice.Url(i).EndsWith("t="+(int)shot.Time))throw new InvalidDataException("场景重核 "+choice.Key);
                if(shot.Next<0)continue;
                SetTickets(simulated,7,4);
                GardenReach.Result At(int to)=>GardenReach.Find(simulated,board,to);
                bool Arrow(int cash){
                    SetTickets(simulated,cash,4);
                    return At(shot.Next).Routes.Any(a=>a.Nodes.Length==2&&a.Fee==(shot.Side?3:0));
                }
                if(!Arrow(7)||Arrow(6)==shot.Side)throw new InvalidDataException("当前价签 "+choice.Key);
                if(shot.Side)priced++;tested++;
                if(i>=choice.Test.Length)continue;
                int goal=choice.Goal;
                if(i>0){
                    var p=choice.Steps[^1].Map.Here!;
                    goal=board.nodes.FindIndex(n=>n.row==p.row&&n.type==p.type&&n.col==board.Here!.col);
                }
                SetTickets(simulated,14,5);
                var menu=At(goal);
                var mode=choice.Test[i];
                if(mode=="budget"){
                    int fee=choice.Steps.Skip(i).Count(x=>x.Side)*3;
                    if(menu.Estimate is not {} q||!q.Funded||q.Fee!=fee||q.Path[1]!=shot.Next||menu.Routes.Length>0||
                       q.VerifyAt!=2||!q.Caution(board).Contains("价签"))throw new InvalidDataException("下一步价格 "+choice.Key);
                    SetTickets(simulated,fee+4,5);
                    if(At(goal).Estimate is not {Funded:false})throw new InvalidDataException("预留票券 "+choice.Key);
                    compared++;
                }else if(mode=="existing way"){
                    if(menu.Estimate!=null||menu.At(0)==null||!GardenJourneys.Compare(choice).Contains("另有"))throw new InvalidDataException("替代路线 "+choice.Key);
                    old++;
                }else{
                    if(goal!=-1||menu.Estimate!=null||menu.Routes.Any())throw new InvalidDataException("看不到终点 "+choice.Key);
                    outside++;
                }
            }
            check(choice.Valid&&GardenJourneys.Compare(choice).Length>0,"逐段核价 "+choice.Key);
        }
        check(tested==35&&priced==26&&compared==12&&old==5&&outside==1&&snapshot==JsonSerializer.Serialize(walks),
            "35 段移动中 26 次当前收费，12 组试算，5 组另有路，1 组未明，核价不改原图");
    }
}
