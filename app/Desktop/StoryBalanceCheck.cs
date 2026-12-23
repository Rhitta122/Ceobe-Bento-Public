namespace Tide;

public sealed partial class Shell {
    sealed record BalanceFixture(int id,string bv,double time,int at,int zone,int[][] nodes,int[][] edges,int[] prices,int[] uncertain,int[] read,int[] truth){
        internal static Mind Values(int[] a)=>new(a[0],a[1],a[2]);
        internal Board View(){
            var b=new Board{
                template="sarkaz",ok=true,auto=true,floor=zone,source="窗口识别",edges=edges.ToList(),
                MindMap=new(){Meter=Values(read),Prices=prices.ToList(),Unclear=uncertain.ToList()}};
            var first=nodes.Min(p=>p[0]);
            for(int n=0;n<nodes.Length;n++){
                var p=nodes[n];
                b.nodes.Add(new(){col=(int)Math.Round((p[0]-first)/287.5),row=(p[1]-95)/40,
                    current=at==n,type=SarkazData.Name(p[2]),x=p[0]/854.0,y=p[1]/480.0});
            }
            return b;
        }
    }
    void CheckBalances(string? path,string dir,Action<bool,string> check,Action<string,int,int> snap,Action<UIElement,string,int,int> render){
        bool Valid(string a,string b,string c)=>StoryBalanceTrial.Parse(a,b,c,out _);
        check(Valid("0","0","1")&&Valid("3","49","44")&&!Valid("","0","18")&&!Valid("1","2","0")&&
            !Valid("-1","16","1")&&!Valid("2","a","1")&&!Valid("99","1000","2"),"构想可为零，读数试算拒绝缺项、越界和零临界点");
        var board=StorySample();var rr=new Run{Floor=4,Difficulty=18,Sarkaz=new(){Life=5,Priority="失与得"}};
        // The two first pairs are transcription of the numerical changes in
        // BV15FT2zsEgK at 540 and 3425.5 s, on a controlled, unchanged graph.
        void Transition(Mind first,Mind second,string label){
            var frame=StorySample();frame.MindMap!.Meter=first;
            var snapshot=SarkazMemory.Copy(frame);
            var preview=new StoryBalanceTrial(frame,false,false,"");
            bool steady=SarkazMemory.Steady(snapshot,frame);
            frame.MindMap.Meter=second;
            check(steady&&!SarkazMemory.Steady(snapshot,frame)&&!preview.Matches(frame)&&
                preview.Draft==first&&snapshot.MindMap!.Meter==first&&frame.MindMap.Meter==second,label);
        }
        Transition(new(0,14,21),new(1,14,21),"负荷与临界点相同，构想从零变为一时重新确认");
        Transition(new(8,73,46),new(7,71,46),"负荷与构想同时下降，不能套用旧的试算");
        Transition(new(8,73,46),new(8,73,47),"只改变临界点也应重新核对");
        Transition(new(8,73,46),new(8,72,46),"只改变负荷也应重新核对");
        Transition(new(0,14,21),new(null,14,21),"构想读数消失不等于构想为零");
        var t=new StoryBalanceTrial(board,false,false,"");
        check(t.Matches(board)&&!t.Matches(SarkazMemory.Copy(board)),"试算绑定当前画面，同样读数的新图不复用确认");
        board.MindMap!.Prices.Remove(0);
        check(!t.Matches(board),"纵向价签变化后旧试算失效");
        board=StorySample();board.edges=new(){new[]{1,5},new[]{4,5},new[]{4,7},new[]{5,9},new[]{9,10},new[]{7,10}};
        var free=SarkazRoute.Find(rr,board,12,10,noSpend:true).Best;
        var normal=SarkazRoute.Find(rr,board,12,10).Best;
        check(free?.Outlay==0&&free.Steps.Select(s=>s.Index).SequenceEqual(new[]{5,9,10})&&normal is {Outlay:>0}&&
            normal.First.Index==free.First.Index,"免付从头算到终点。第一步相同时也能换掉后段纵移");
        board.auto=true;
        check(normal!.PendingFrom(board)==1&&free!.PendingFrom(board)==-1,"普通前进和后续纵移使用不同的核对状态");
        board.MindMap!.ManualMeter=true;
        check(normal.PendingFrom(board)==1,"已确认本次读数，后续纵移仍需看到价签");
        var blank=StorySample();
        blank.auto=true;
        var climb=SarkazRoute.Find(rr,blank,destination:0).Best;
        check(climb?.PendingFrom(blank)==0,"相邻纵移待核对余额");
        blank.MindMap!.ManualMeter=true;
        check(climb!.PendingFrom(blank)==-1,"核对余额和相邻价签后恢复实线");
        check(SarkazRoute.Find(rr,blank,destination:8,noSpend:true).Best==null&&
            SarkazRoute.Find(rr,blank,destination:8).Best!=null,"免付不自动放弃断章，不用相邻格冒充指定目标");
        check(SarkazRoute.Find(rr,blank,destination:0,noSpend:true).Best==null,"免付不会放行付费竖线");
        if(path==null)return;
        var raw=File.ReadAllBytes(path);
        check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(raw))==
              "8D9B9E16151B2A3E9761C7A2433FC552007C55A52B01136B12767CA919A61B9A","单独复核封存读数，原评测不回填");
        var cases=JsonSerializer.Deserialize<BalanceFixture[]>(raw)!;
        int gates=0,visible=0,missing=0;
        var rows=new List<object>();
        foreach(var c in cases){
            var x=c.View();rr=new Run{Floor=c.zone,Difficulty=18,Sarkaz=new(){Life=5}};
            string prev=x.Signature();
            var draft=new StoryBalanceTrial(x,false,false,"");
            var original=SarkazRoute.Find(rr,x);
            draft.Try(BalanceFixture.Values(c.truth),true);
            var y=draft.Copy();var f=SarkazRoute.Find(rr,y,noSpend:true);
            var next=SarkazRoute.Find(rr,y);
            if(!x.Valid()||!y.Valid()||x.Signature()!=prev||x.MindMap!.ManualMeter||!y.MindMap!.ManualMeter||
                y.MindMap.Meter!=BalanceFixture.Values(c.truth)||!y.MindMap.Prices.SequenceEqual(c.prices)||
                y.MindMap.CheckedPrices.Count!=0||f.Prepare.Length!=0||
                f.Paths.Any(v=>v.Outlay>0||v.Steps.Any(s=>s.Roll!=null||s.Action!=SarkazAction.Visit||s.Vertical)))
                throw new InvalidDataException("balance replay "+c.bv+" "+c.time);
            if(c.at<0){missing++;if(f.Best!=null||next.Best!=null)throw new InvalidDataException("origin absent");}
            if((c.read[0]>=3)!=(c.truth[0]>=3)){gates++;if(c.prices.Length>0)visible++;}
            string[] Vertical(SarkazOptions opt)=>opt.Paths.Where(p=>p.First.Vertical).Select(p=>p.First.Caption(x)).ToArray();
            rows.Add(new{c.id,c.bv,c.time,c.at,c.read,c.truth,c.prices,before=Vertical(original),after=Vertical(next),plain=f.Best?.Chain(x)});
        }
        File.WriteAllText(Path.Combine(dir,"balance-check.json"),JsonSerializer.Serialize(rows));
        check(cases.Length==11&&gates==3&&visible==1&&missing==3,"初始标注与程序有 11 次分歧，其中 3 次跨 3 缕门槛，1 次同时有价签。11 次里有 3 次未定位");
        var err=cases.Single(c=>c.id==116&&c.time==3539);
        var sample=err.View();
        run.Difficulty=18;
        ApplyStory(new Reading(sample,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),5,1280,720),true,false);
        var shown=run.Map!;
        var initial=JsonSerializer.Serialize(run);
        var reported=SarkazRoute.Find(run,shown,destination:2).Best;
        check(reported?.First.Vertical==true&&reported.First.Payment.Toll==3&&reported.PendingFrom(shown)==0,"BV1hV5x68EV3 · 58:59，原读数 3 缕会列出上移");
        Button ButtonFor(string name)=>Desc<Button>(page).First(v=>v.Content is TextBlock txt&&txt.Text==name);
        void Press(string name){var b=ButtonFor(name);if(!b.IsEnabled)throw new InvalidOperationException(name);b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
        TextBox Ideas()=>Desc<TextBox>(page).First(v=>System.Windows.Automation.AutomationProperties.GetName(v)=="构想");
        StoryGo(false,0);snap("balance-before",950,580);
        Press("核对读数");snap("balance-window",950,580);
        Ideas().Text="1";check(storyHold&&!ButtonFor("保存并锁定").IsEnabled,"更改读数时暂停跟随，须先预览修正后的路线");
        Press("试算");snap("balance-preview",950,580);
        check(storyTrial!=null&&SarkazRoute.Find(run,storyTrial.Copy(),destination:2).Best==null&&JsonSerializer.Serialize(run)==initial,
            "按 1 缕试算时原纵移消失，未改本局");
        Press("不花构想");snap("balance-free",950,580);
        render(StoryMap(true),"balance-float",1240,570);
        check(storyTrial is {Unpaid:true}&&SarkazRoute.Find(run,storyTrial.Copy(),noSpend:true).Best is {Outlay:0,First.Index:6},
            "58:59 的布局按 1 缕试算，免付第一步只能前进到紧急作战");
        Press("取消");snap("balance-back",950,580);
        check(!storyHold&&storyTrial==null&&JsonSerializer.Serialize(run)==initial,"取消恢复跟随，原读数和记录不变");
        Press("核对读数");snap("balance-retry",950,580);
        Ideas().Text="1";Press("试算");snap("balance-apply",950,580);
        Press("保存并锁定");snap("balance-corrected",950,580);
        check(run.Map!.MindMap is {ManualMeter:true,Meter.Ideas:1}&&storyHold&&
            run.Map.MindMap.Prices.SequenceEqual(new[]{2})&&SarkazRoute.Find(run,run.Map,destination:2).Best==null&&
            Story.History.Count==0&&storyTrial==null,"只保存核对读数，不改价签，不增加刷新学习样本");
        var final=run.Map;
        BeginTrial(final,false);StoryGo(false,3);
        check(storyTrial==null&&storyHold&&run.Map==final,"转入抓位恢复之前的锁定状态");
        StoryGo(false,0);LockStory(false,false);BeginTrial(final,true);Off();
        check(storyTrial==null&&!storyHold,"从浮栏关掉临时试算，恢复跟随");
    }
}
