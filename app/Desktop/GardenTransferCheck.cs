namespace Tide;

public sealed partial class Shell
{
    static void TransferChecks(Action<bool,string> check){
        var r=new Run{Difficulty=18};
        var board=GardenExample(0);r.Take(board);
        GardenReach.Result Menu(int target=3)=>GardenReach.Find(r,board,target);
        check(Menu().Estimate is {Balance:null} u&&u.Budget().Contains("先核")&&Menu().Routes.Length==0,"没填票券只给预算");
        SetTickets(r,14,7);
        var q=Menu().Estimate!;
        check(q.Fee==6&&q.VerifyAt==2&&q.Path.SequenceEqual(new[]{5,4,3})&&q.Funded&&
              q.Budget().Contains("14 → 11 → 8")&&q.Budget().Contains("可用 1")&&q.Caution(board).Contains("B2"),"两次纵移只核首签，14 票留 7 票可再用 1");
        check(Menu(6).Estimate?.Path.SequenceEqual(new[]{5,4,3,6})==true&&Menu(7).Estimate==null,"同价路线优先按格位，已可达目标不推待核路线");
        foreach(var t in new[]{0,2,3,5,6,14,999})foreach(var left in new[]{0,1,3,4,8,9,999}){
            SetTickets(r,t,left);
            var m=Menu();
            if(m.Estimate is not {} k||k.Funded!=(t>=left+6)||k.Fee!=6||m.Routes.Length>0||
                k.Budget().Contains("会占")!=(t>=6&&t<left+6)||GardenData.Ticket(r)!=t||GardenData.Info(r).Reserve!=left)
                throw new InvalidDataException("纵移试算余额 "+t+" 留 "+left);
        }
        check(true,"49 组票券和预留边界不改变余额，不把待核目标当作可走");
        SetTickets(r,14,0);
        var paid=board.Garden!.Paid;board.Garden.Paid=Array.Empty<int[]>();
        check(Menu().Estimate==null,"首步没价签不连猜");board.Garden.Paid=paid;
        var keep=board.nodes[4].type;board.nodes[4].type="未知";
        check(Menu().Estimate==null&&Menu(7).Estimate==null,"未知不串联");
        board.nodes[4].type=keep;
        board.rewrite=true;check(Menu().Estimate==null,"改图期间不推算");board.rewrite=false;
        board.Garden.Notice=true;check(Menu().Estimate==null,"面板遮挡不推算");board.Garden.Notice=false;
        r.Done=true;check(Menu().Estimate==null,"终局不推算");r.Done=false;
        board.edges.Reverse();
        foreach(var e in board.edges.Where(e=>board.nodes[e[0]].col==board.nodes[e[1]].col))Array.Reverse(e);
        check(Menu().Estimate?.Codes(board)==q.Codes(board)&&Menu(6).Estimate?.Path.SequenceEqual(new[]{5,4,3,6})==true,"翻转竖线存储方向并倒排连线，试算保持一致");
        board=GardenExample(0);
        board.nodes[5].current=false;board.nodes[4].current=true;
        board.Garden!.Paid=new[]{new[]{3,4}};board.Garden.Prices=new[]{3};
        r.Take(board);
        check(Menu().Routes.Length==0&&Menu().Estimate==null&&GardenData.Ticket(r)==null,"换格后 14 票作废，不凭前次预算放行");
        SetTickets(r,11,8);
        check(Menu().At(0)?.Fee==3&&Menu().Estimate==null,"再核新签和余额后，第二段才成为正式路线");
        check(Menu(2).Estimate==null&&Menu(0).Estimate==null,"禁止倒走上一列");
        r.Take(GardenExample(2));check(Menu().Estimate==null,"不同地图不沿用");
        // Exhaustive comparator on a separate two-column graph. Enumerate all
        // simple paths, in both directions, independently of the priority queue.
        var line=new Board{ok=true,template="sui",floor=1,Garden=new GardenMap{Mode=854}};
        for(int i=0;i<7;i++)line.nodes.Add(new Spot{row=i<4?i*2:(i-4)*2+1,col=i<4?0:1,
            x=i<4?.23:.59,y=(i<4?i*80+95:(i-4)*80+135)/480d,type="作战",current=i==1});
        int[][] edges={new[]{0,1},new[]{1,2},new[]{2,3},new[]{4,5},new[]{5,6},new[]{0,4},new[]{1,5},new[]{2,5},new[]{3,6}};
        r.Take(line);SetTickets(r,100,0);int tested=0,nPending=0;
        for(int mask=1;mask<512;mask++)foreach(int price in new[]{0,1,2,3}){
            line.edges=edges.Where((e,i)=>(mask&(1<<i))!=0).ToList();
            line.Garden.Paid=edges.Take(2).Where((e,i)=>(price&mask&(1<<i))!=0).ToArray();
            line.Garden.Prices=line.Garden.Paid.Select(e=>e.Sum()-1).ToArray();
            if(!line.Valid())throw new InvalidDataException("试算测试用图");
            var best=new Dictionary<int,(int fee,int wait,string code)>();
            void Enumerate(int node,HashSet<int> seen,int cost,int wait,string code){
                if(!best.TryGetValue(node,out var old)||(cost,wait,code).CompareTo(old)<0)best[node]=(cost,wait,code);
                for(int j=0;j<edges.Length;j++){
                    int[] e=edges[j];
                    if((mask&(1<<j))==0||!e.Contains(node)||j>=5&&e[0]!=node||node==1&&j<2&&(price&(1<<j))==0)continue;
                    int z=e.Sum()-node;
                    if(!seen.Add(z))continue;
                    Enumerate(z,seen,cost+(j<5?3:0),wait+(j<5&&node!=1?1:0),code+z);
                    seen.Remove(z);
                }
            }
            Enumerate(1,new(){1},0,0,"1");
            for(int target=0;target<7;target++){
                var got=GardenTransfer.Quote(r,line,target);
                if(best.TryGetValue(target,out var exp)&&exp.wait>0){
                    if(got==null||got.Fee!=exp.fee||string.Concat(got.Path)!=exp.code||got.VerifyAt<=1)throw new InvalidDataException("核价路径 "+mask+" "+price+" "+target);
                    nPending++;
                }else if(got!=null)throw new InvalidDataException("错误待核");
                tested++;
            }
        }
        check(tested==14308&&nPending>0,$"{tested} 组连线、价签和目标逐一对照，其中 {nPending} 组有待核后段");
    }
}
