using Bento.Strategy;
namespace Tide;
public sealed partial class Shell {
    void CheckExitHints(Action<bool,string> ok,Func<string,Board> fixture){
        int tested=0,partial=0;
        foreach(var layout in Catalog.Maps.Where(m=>m.floor is >=2 and <=5)){
            var test=fixture(layout.id);
            var terminals=test.nodes.Where(n=>n.type is "险路尽头" or "险路恶敌").ToArray();
            for(int mask=0;mask<1<<terminals.Length;mask++){
                for(int i=0;i<terminals.Length;i++)
                    terminals[i].type=(mask&(1<<i))!=0?"未知的诡秘":test.floor is 3 or 5?"险路恶敌":"险路尽头";
                var waiting=terminals.Where(n=>n.type=="未知的诡秘").OrderBy(n=>n.row).ThenBy(n=>n.col).ToArray();
                bool canName=waiting.Length>0&&waiting.Length<terminals.Length;
                string before=JsonSerializer.Serialize(test);
                var names=ForestScout.ExitChecks(test);
                var proof=ForestScout.Validate(test);
                ok((proof!=null)==(mask==0)&&names.SequenceEqual(canName?waiting.Select(LunchCoach.Point):Array.Empty<string>())
                    &&before==JsonSerializer.Serialize(test),"雾中核位不代猜 "+layout.id+" · "+mask);
                tested++;
                if(!canName)continue;
                partial++;
                var spot=waiting[0];
                spot.manual=true;bool safe=ForestScout.ExitChecks(test).Length==0;spot.manual=false;
                spot.type="未知的凶戾";safe&=ForestScout.ExitChecks(test).Length==0;spot.type="未知的诡秘";
                test.inferred.Add(test.edges[0]);safe&=ForestScout.ExitChecks(test).Length==0;test.inferred.Clear();
                var edge=test.edges[0];test.edges.RemoveAt(0);safe&=ForestScout.ExitChecks(test).Length==0;test.edges.Insert(0,edge);
                test.auto=false;safe&=ForestScout.ExitChecks(test).Length==0;test.auto=true;
                var here=test.nodes.Single(n=>n.current);here.current=false;spot.current=true;
                safe&=ForestScout.ExitChecks(test).Length==0;here.current=true;spot.current=false;
                ok(safe&&before==JsonSerializer.Serialize(test),"手改、异色、推测、缺路、局部、已到终点不提示 "+layout.id+" · "+mask);
            }
        }
        ok(tested==160&&partial==80,"40 底图 160 组合，仅 80 个出口未齐且可复读");
    }
    void CheckForestScout(Action<bool,string> ok,Action<string,int,int> paint,Action<string> tap,string folder){
        if(Catalog.Topic!="blackflow")return;
        CheckMarketBoundaries(ok);
        CheckFightShop(ok);
        CheckCampaignBudget(ok);
        Board Fixture(string template,string blue="",string red=""){
            var l=Catalog.Maps.Single(m=>m.id==template);var b=Board.Preview(l);
            b.auto=true;b.source="窗口识别";
            foreach(var n in b.nodes){
                n.current=n.type=="起点";string pos=$"{n.row}{n.col}";
                n.type=n.type=="终点"?b.floor is 3 or 5?"险路恶敌":"险路尽头":
                    n.current?"空节点":blue.Split(' ').Contains(pos)?"未知的诡秘":red.Split(' ').Contains(pos)?"未知的凶戾":"作战";
            }
            return b;
        }
        CheckExitHints(ok,name=>Fixture(name));
        int rejected=0;
        foreach(var l in Catalog.Maps.Where(t=>t.floor is >=2 and <=5)){
            var b=Fixture(l.id);ok(ForestScout.Validate(b)!=null,"实边整图 "+l.id);
            foreach(var edge in b.edges.ToArray()){
                b.edges.Remove(edge);if(ForestScout.Validate(b)==null)rejected++;else ok(false,"删边未拒绝");
                b.edges.Add(edge);
            }
            b.nodes.First(n=>n.type is "险路尽头" or "险路恶敌").type="终点";
            ok(ForestScout.Validate(b)==null,"未读出口拒绝 "+l.id);
        }
        ok(rejected>0,"残图拒绝 "+rejected);
        string[] Marks(Board b,int mode){
            var p=ForestScout.Validate(b)!;
            return ForestScout.Find(b,p,mode,Array.Empty<int>()).Select(i=>$"{b.nodes[i].row}{b.nodes[i].col}").OrderBy(t=>t).ToArray();
        }
        // Reconstructed conditional fixtures, not new automatic detections.
        var g=Fixture("floor-3-08","10 15 20 21 23 24 44");
        ok(Marks(g,1).SequenceEqual(new[]{"10","20","21","23","44"})&&Marks(g,2).SequenceEqual(new[]{"15","24"}),"G2052 行列条件重放，5 树洞 2 狭路");
        var t=Fixture("floor-3-10","01 06 14 31 40 43 44 45","04 05 21 23 32");
        t.nodes.Single(n=>n.row==3&&n.col==5).type="狭路相逢";
        ok(Marks(t,1).SequenceEqual(new[]{"43"}),"T51 人工对齐，仅一个树洞候选");
        var other=Fixture("floor-3-10","06 21 31 34 40 41 44","00 10 20 46");
        ok(Marks(other,2).SequenceEqual(new[]{"06","44"}),"P1048 人工对齐两格狭路");
        ok(Marks(other,1).SequenceEqual(new[]{"34"}),"P1048 唯一候选不保证命中");
        other.nodes.Single(n=>n.row==3&&n.col==4).type="不期而遇";
        ok(Marks(other,1).Length==0&&ForestScout.Revealed(other,1).Length==0,"P1048 揭示不期而遇，清除误猜");
        var pg=Fixture("floor-4-10","00 12 13 17 20 23 24 25 30 35 45","10 16");
        var hiddenEnd=pg.nodes.Single(n=>n.row==1&&n.col==7);
        var baseCell=pg.nodes.Single(n=>n.row==4&&n.col==3);baseCell.type="居民据点";
        hiddenEnd.type="未知的诡秘";
        var knownProof=ForestScout.Validate(pg,true)!;
        ok(ForestScout.Validate(pg)==null&&!knownProof.Complete&&ForestScout.Find(pg,knownProof,2,Array.Empty<int>()).Length==0&&
            ForestScout.Revealed(pg,3).Length==1,"P2710 人工对齐 11 格，第三出口未见。只定位已明据点");
        hiddenEnd.type="险路尽头";
        var fullProof=ForestScout.Validate(pg)!;
        var dense=ForestScout.Find(pg,fullProof,2,Array.Empty<int>());
        ok(dense.Length==10&&ForestScout.NoFilter(pg,fullProof,2,dense),"补齐出口的合成对照，十格全选时不试探");
        pg.nodes[dense[0]].type="狭路相逢";
        ok(ForestScout.Revealed(pg,2).Length==1&&ForestScout.Find(pg,fullProof,2,Array.Empty<int>()).Length==9,"四层已明狭路仍可能有第二处");
        pg.nodes[dense[1]].type="狭路相逢";
        ok(ForestScout.Revealed(pg,2).Length==2&&ForestScout.Find(pg,fullProof,2,Array.Empty<int>()).Length==0,"四层狭路已明两处时不再猜");
        t.inferred.Add(t.edges[0]);ok(ForestScout.Validate(t)==null,"推测道路不参与");
        t.inferred.Clear();t.nodes[0].manual=true;ok(ForestScout.Validate(t)==null,"手改不作为实测");
        var small=new Expedition{
            Here=0,Floor=2,Energy=5,Coins=14,Reserve=10,Hope=4,SaveHope=3,Life=5,Priority=2,
            Cells=new[]{new Cell(0,0,Bento.Strategy.Place.Clear),new Cell(0,1,Bento.Strategy.Place.UnknownEvent),new Cell(0,2,Bento.Strategy.Place.Exit,Target:2)},
            Roads=new[]{new Road(0,1),new Road(1,2)}};
        var raw=JsonSerializer.Serialize(small);
        ok(ForestScout.Probe(small,new[]{1},default).Mark==1&&JsonSerializer.Serialize(small)==raw,"试探能到出口且目标只在副本");
        ok(ForestScout.Probe(small with{Reserve=20},new[]{1},default).Mark==null&&
            ForestScout.Probe(small with{Energy=1},new[]{1},default).Mark==null&&
            ForestScout.Probe(small with{Risk=3},new[]{1},default).Mark==null,"保预留、出口与高风险降级");
        BoardView Canvas(){
            BoardView? Find(DependencyObject root){
                if(root is BoardView v&&v.Data==run.Map)return v;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                    var found=Find(VisualTreeHelper.GetChild(root,i));if(found!=null)return found;
                }
                return null;
            }
            return Find((UIElement)Content)??throw new InvalidOperationException("未载入本局地图");
        }
        run.Difficulty=4;run.Take(g);preview=null;chosen=-1;Nav(0);
        var saved=JsonSerializer.Serialize(run);
        tap("找树洞");paint("woods",1366,768);
        ok(Canvas().ScoutMarks.Count==5,"地图入口树洞高亮");
        tap("找狭路");paint("duel",1100,670);
        ok(Canvas().ScoutMarks.Count==2,"狭路替换树洞");
        tap("清除寻找");ok(Canvas().ScoutMarks.Count==0&&JsonSerializer.Serialize(run)==saved,"清除不动存档");
        pg.nodes[dense[0]].type=pg.nodes[dense[1]].type="未知的诡秘";
        run.Take(pg);preview=null;Nav(0);tap("找狭路");
        ok(Canvas().ScoutMarks.Count==0&&Canvas().ScoutBest==null,"全选无区分时不亮灯不引路");
        hiddenEnd.type="未知的诡秘";Nav(0);tap("找据点");paint("known",1366,768);
        ok(Canvas().ScoutKnown.SetEquals(new[]{pg.nodes.IndexOf(baseCell)})&&Canvas().ScoutSeeds.Count==0&&
            Canvas().ScoutMarks.Count==0,"已明据点青圈无需重标");
        tap("清除寻找");
        saved=JsonSerializer.Serialize(run);
        tap("找树洞");paint("exit-verify",1100,670);
        string Cue(DependencyObject root){
            if(root is TextBlock t&&t.Uid=="寻点说明")return t.Text;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var s=Cue(VisualTreeHelper.GetChild(root,i));if(s!="")return s;
            }
            return "";
        }
        ok(Cue((UIElement)Content).Contains("2行8列")&&Canvas().ScoutMarks.Count==0&&Canvas().ScoutKnown.Count==0&&
            Canvas().ScoutBest==null&&JsonSerializer.Serialize(run)==saved,"P2710 缺出口只指位置，不试走不落盘");
        tap("清除寻找");
        ok(!Cue((UIElement)Content).Contains("2行8列"),"清除后不沿用出口待核位置");
        run.Steps.RemoveAll(step=>step.board==pg);
        var residents=Fixture("floor-4-01");
        foreach(var n in residents.nodes.Where(n=>n.type=="作战"))n.type="未知的凶戾";
        var dest=Enumerable.Range(0,residents.nodes.Count).First(i=>Clues.Candidates(residents,i).Contains("“居民”据点"));
        var p=ForestScout.Validate(residents)!;
        int seed=p.Roads[dest].First(i=>i!=p.Spawn&&residents.nodes[i].type=="未知的凶戾");
        residents.nodes[seed].type="空节点";
        run.Take(residents);preview=null;Nav(0);saved=JsonSerializer.Serialize(run);
        ok(!ForestScout.CanStart(new Run{Difficulty=3},residents,p),"N3 不定位");
        tap("找据点");ok(Canvas().ScoutSeeds.Count==0&&Canvas().ScoutMarks.Count==0,"首访未确认时不代选");
        tap("确认首访");Canvas().Chosen!(seed);paint("residents",1366,768);
        ok(Canvas().ScoutSeeds.SetEquals(new[]{seed})&&Canvas().ScoutMarks.Contains(dest),"首访明确点选后按五步筛选");
        Canvas().Chosen!(seed);ok(Canvas().ScoutMarks.Count==0&&Canvas().ScoutSeeds.Count==0,"再点撤销");
        tap("清除寻找");ok(JsonSerializer.Serialize(run)==saved,"首访核验只读");
        bagTab=1;Nav(2);tap("黄商店");paint("parts-shop",1366,768);
        tap("返回零件箱");ok(JsonSerializer.Serialize(run)==saved,"报价界面返回不改档");
        CheckForestExchange(ok,paint,tap);
    }
    void CheckForestExchange(Action<bool,string> ok,Action<string,int,int> paint,Action<string> tap){
        void Check(bool pass,string s)=>ok(pass,"换件试算 · "+s);
        Goods Item(string name,int? extended=null){
            var found=Catalog.Items.Single(x=>x.name==name&&x.type is "零件" or "收藏品");
            return new(found.name,found.type,extended,id:found.id);
        }
        Run Case(int cash=19){
            var trial=new Run{Id=1321,Floor=3,Difficulty=16,GoldOverride=cash};
            trial.HudStats["零件容量"]="1/1";
            trial.HudStats["行动力"]="4";trial.Bag.Add(Item("标准引擎",500));
            return trial;
        }
        var straight=new ForestExchange.Jump(0,3,Bento.Strategy.Place.Fight);
        var diagonal=new ForestExchange.Jump(1,1,Bento.Strategy.Place.Fight);
        var wildcard=new ForestExchange.Jump(1,1,Bento.Strategy.Place.Encounter);
        const ForestExchange.Decision buy=ForestExchange.Decision.Enable,save=ForestExchange.Decision.Save,
            hold=ForestExchange.Decision.Compare,verify=ForestExchange.Decision.Verify;
        ForestExchange.Plan Quote(Run trial,int? sale=1,int? cost=4,int keep=0,string name="试作外骨骼")=>
            ForestExchange.Compare(trial,0,sale,name,cost,keep,straight);
        var r=Case();string before=JsonSerializer.Serialize(r);var q=Quote(r);
        Check(q.Advice==buy&&q.After==16&&q.Free==0&&q.Detail.Contains("留整件进黑潭"),"19 卖 1 买 4 剩 16，直线三格且留件");
        Check(ForestExchange.Compare(r,0,1,"试作外骨骼",4,0,diagonal).Advice==save,
            "同报价斜向不换，不能把直线当斜线");
        Check(ForestExchange.Compare(r,0,1,"试作外骨骼",4,0,null).Advice==hold,"没核落点不给直接建议");
        Check(Quote(r,null).Advice==verify&&Quote(r,1,null).Advice==verify,"缺任一价不按估价试算");
        Check(Quote(r,0,0).After==19&&Quote(r,1,4,17).Advice==save,"零价有效且不穿预留");
        Check(JsonSerializer.Serialize(r)==before&&LunchCoach.Gold(r)==19,"估价 500 不进账，未更改记录");
        Check(Quote(r,1,4,0,"多生苔藓").Advice==save&&Quote(r,1,4,0,"板藤").Advice==verify,"三只球也要格子，非卖品不报");
        Check(Quote(r,1,4,0,"小八界").Advice==hold&&
            !ForestExchange.Reach(Gear.Randomizer,wildcard),"小八界无指定落点");
        Check(ForestExchange.Reach(Gear.Horn,diagonal)&&!ForestExchange.Reach(Gear.Horn,wildcard),"鸣笛只去作战落点");
        Check(ForestExchange.Portal(r).Contains("一件"),"仅一件加工品提示先留");
        r.Bag[0]=r.Bag[0] with{used=true};r.HudStats["零件容量"]="1";
        Check(Quote(r).Advice==verify&&ForestExchange.Portal(r).Contains("未记"),"已用件不卖也不预借");
        r=Case();r.HudStats["零件容量"]="2/8";
        Check(ForestExchange.Read(r).Mismatch&&Quote(r).Advice==verify,"漏记一件暂停换件");
        r.HudStats["零件容量"]="1／8";
        Check(ForestExchange.Read(r) is {Free:7,Limit:8}&&Quote(r).Free==7,"全角斜线正确区分当前和总数");
        r.HudStats["零件容量"]="9/8";
        Check(Quote(r).Advice==verify,"超载不能按空位买");
        Check(new[]{"","1/x","x/9","-1/8","1/2/3","10000","1/0"}.All(t=>!ForestExchange.ParseBox(t,out _,out _)),"非法数量不猜");
        r=Case();LunchCoach.Edit(r).ReserveGold=17;
        Check(Quote(r).Advice==save,"框内试填 0 不覆盖手填预留");
        r=Case();r.Bag.Add(Item("祭日之契"));
        Check(Quote(r).Advice==hold&&Quote(r).Detail.Contains("损毁"),"祭日之契不能先用再交");
        r=Case();r.Bag.Add(Item("金酒之杯"));r.GoldOverride=20;
        Check(Quote(r).Advice==hold&&Quote(r).Detail.Contains("减少7"),"跨金酒档位单列机会成本");
        {
            var trial=Case(118);trial.Bag[0]=Item("血橙",12);
            trial.Bag.Add(Item("金酒之杯"));trial.Bag.Add(Item("生逝"));
            trial.HudStats["零件容量"]="2/2";
            var start=JsonSerializer.Serialize(trial);
            var gain=Quote(trial,12,5);
            Check(gain.After==125&&gain.Advice==hold&&gain.Detail.Contains("增加14")&&
                gain.Detail.Contains("移动后剩 124 锭")&&gain.Detail.Contains("比换前多 7 点")&&
                !gain.Why.Contains("损失已生效"),"金酒先升两档再掉一档，不误称低于换前");
            var equal=Quote(trial,7,5);
            Check(equal.After==120&&equal.Advice==hold&&equal.Detail.Contains("与换前相同")&&
                !equal.Why.Contains("损失已生效"),"金酒移动后等于换前仍提示比较");
            var loss=Quote(trial,2,5);
            Check(loss.After==115&&loss.Advice==hold&&loss.Detail.Contains("比换前少 7 点")&&
                loss.Why.Contains("损失已生效")&&start==JsonSerializer.Serialize(trial),
                "金酒下步确有净损失，三组均不记账");
            foreach(string same in new[]{"血橙","回声玉米"}){
                trial.Bag[0]=Item(same,12);
                var renew=Quote(trial,12,4,0,same);
                Check(renew.After==126&&renew.Advice==hold&&renew.Detail.Contains("若换回同款")&&
                    !renew.Detail.Contains("少涨")&&Quote(trial,12,4).Detail.Contains("少涨"),
                    "同款替换与只卖旧款分开，重核新件估价 · "+same);
            }
        }
        r=Case();r.Bag.Add(Item("空床"));r.Bag.Add(Item("悲伤的红"));r.HudStats["零件容量"]="5";
        var moss=Quote(r,1,4,0,"多生苔藓");
        Check(moss.Free==1&&moss.Detail.Contains("失去空床")&&moss.Detail.Contains("净多三件"),"空床和悲伤的红按净变化算");
        r=Case();r.HudStats["零件容量"]="2";r.Bag.Add(Item("生逝"));
        Check(Quote(r,1,4,16).Advice==save,"留 16 时生逝会击穿预留");
        r.Bag[0]=Item("生逝");r.Bag[1]=Item("回声玉米");
        Check(Quote(r,1,4,16).After==16,"卖出后不再预扣旧生逝");
        r=Case();r.HudStats["零件容量"]="2";r.Bag.Add(Item("力反馈方向盘"));
        Check(Quote(r).Advice==hold&&Quote(r).Why.Contains("另有"),"已有可替代位移先核余次");
        r=Case();r.HudStats.Remove("行动力");
        Check(Quote(r).Advice==verify,"缺行动力不承诺能动");
        r=Case();r.HudStats["零件容量"]="3";r.Bag.Add(Item("回声玉米"));r.Bag.Add(Item("回声玉米"));
        var note=ForestExchange.RecruitNote(r);
        Check(note.Contains("+6")&&note.Contains("进阶不加"),"两件回声玉米只随新招增估价");
        {
            var ledger=Case(37);
            ledger.Bag.Add(Item("回声玉米",49));ledger.Bag.Add(Item("回声玉米",34));
            ledger.HudStats["零件容量"]="3/11";
            string Stable() => ForestExchange.RecruitNote(ledger);
            string Hires() => ForestExchange.HireNote(ledger,2);
            Check(Stable()==note&&Hires().Contains("+12"),"账实一致时按两件计一次新招和两人首次入队");
            foreach(var box in new[]{"0/11","2／11","4/11","3/2"}){
                ledger.HudStats["零件容量"]=box;
                var snapshot=JsonSerializer.Serialize(ledger);
                var normal=Stable();var hires=Hires();
                Check(normal.Contains("核对零件箱")&&!normal.Contains("+")&&hires.Contains("核对零件箱")
                    &&!hires.Contains("+")&&JsonSerializer.Serialize(ledger)==snapshot&&LunchCoach.Gold(ledger)==37,
                    $"件数待核 {box} 不预报新招或雇人涨价，不改背包和余额");
            }
            ledger.Bag.Add(Item("回声玉米") with{id="rogue_4_relic_book_1"});
            ledger.HudStats["零件容量"]="3/11";
            Check(Stable()==note&&Hires().Contains("+12")&&ForestExchange.Read(ledger).Recorded==4,
                "旧主题同名件不占本次核数，原账本仍留四条");
            ledger.HudStats["零件容量"]="4/11";
            Check(Stable().Contains("核对零件箱")&&Hires().Contains("核对零件箱"),
                "不能用旧主题同名件凑齐当前件数");
            ledger.Bag[^1]=Item("血橙");ledger.HudStats["零件容量"]="3";
            Check(Stable().Contains("核对零件箱")&&Hires().Contains("核对零件箱"),
                "只知容量且有效零件已经超载时不能预报涨价");
            ledger.Bag.RemoveAt(ledger.Bag.Count-1);
            ledger.HudStats["零件容量"]="2/11";
            ledger.Bag[2]=ledger.Bag[2] with{used=true};
            Check(Stable().Contains("+3")&&Hires().Contains("+6"),"重核后只按仍在的一件回声玉米重算");
            ledger.Bag[1]=ledger.Bag[1] with{used=true};
            Check(Stable()==""&&Hires()=="","无在用回声玉米不弹核对提示");
        }
        r.Bag.Add(Item("回声玉米") with{used=true});
        r.Bag.Add(Item("回声玉米") with{id="rogue_4_relic_book_1"});
        Check(ForestExchange.RecruitNote(r)==note,"已耗和错主题不参与联动");
        r.Done=true;Check(ForestExchange.RecruitNote(r)==""&&Quote(r).Advice==verify,"结束后不算");
        r=Case();int count=0,errors=0;
        for(int money=0;money<=21;money++)
            for(int offer=0;offer<=6;offer++)
                for(int sale=0;sale<8;sale++)
                    foreach(int keep in new[]{0,4,10,16}){
                        r.GoldOverride=money;
                        int balance=money+sale-offer;
                        var actual=Quote(r,sale,offer,keep);
                        bool can=balance>=0&&(offer==0||balance>=keep);
                        if(can?(actual.After!=balance||actual.Free!=0||actual.Advice!=(balance<keep?hold:buy))
                              :(actual.After!=null||actual.Advice!=save))errors++;
                        count++;
                    }
        Check(errors==0&&count==4928,"4928 笔买卖和预留复算");
        r=Case();
        Check(BagText(Catalog.Items.Single(x=>x.name=="标准引擎").desc).Contains("移动至相邻8格内任意节点")&&
            BagText("保留<未确认>文字")=="保留<未确认>文字","零件箱只去掉图鉴颜色标签");
        var entry=ForestExchange.Compare(r,0,1,"老妈妈的融雪",4,0,wildcard);
        Check(entry.Detail.Contains("移动后才加 2 希望")&&!entry.Detail.Contains("立即加"),"融雪希望不预支");
        r.Floor=6;
        Check(ForestExchange.Portal(r).Contains("没有误入奇境")&&!Quote(r).Detail.Contains("进黑潭"),"六层不为黑潭留件");
        Check(Enumerable.Range(1,6).Where(ForestExchange.PortalFloor).SequenceEqual(new[]{3,4,5}),"只在三至五层提醒交件");
        r.Floor=3;
        Check(Quote(r,1,4,0,"重弹簧").Detail.Contains("进出黑潭本身不会使它损毁"),"常规层和黑潭分开核损毁");
        // Exercise callbacks in the off-screen desk only, without opening a system popup.
        if(!example||!testing||target!=null)throw new InvalidOperationException();
        db.NewRun();run.Floor=3;run.GoldOverride=19;run.HudStats["零件容量"]="1/1";
        run.HudStats["行动力"]="4";run.Bag.Add(Item("标准引擎",500));
        bagTab=1;Nav(2);var saved=JsonSerializer.Serialize(run);
        TWidget Locate<TWidget>(string uid) where TWidget:FrameworkElement{
            TWidget? Find(DependencyObject root){
                if(root is TWidget widget&&(widget.Uid==uid||System.Windows.Automation.AutomationProperties.GetName(widget)==uid))return widget;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                    var a=Find(VisualTreeHelper.GetChild(root,i));
                    if(a!=null)return a;
                }
                return null;
            }
            ((UIElement)Content).UpdateLayout();
            return Find((UIElement)Content)??throw new InvalidOperationException(uid);
        }
        void PickIndex(string id,int choice)=>((Action<int>)Locate<Button>(id).Tag)(choice);
        tap("黄商店");tap("换件试算");
        PickIndex("换件购入",1+Array.FindIndex(Catalog.Items.Where(x=>x.type=="零件").ToArray(),x=>x.name=="试作外骨骼"));
        PickIndex("换件出售",1);
        Locate<TextBox>("本次买价").Text="4";Locate<TextBox>("本次卖价").Text="1";
        PickIndex("换件去向",1);PickIndex("换件距离",4);
        paint("swap-line",1366,768);
        Check(Locate<TextBlock>("换件建议").Text.Contains("补位移")&&Locate<TextBlock>("换件账").Text.Contains("= 16 锭"),"桌面实价换件补直线三格");
        PickIndex("换件距离",2);paint("swap-diagonal",1100,670);
        Check(Locate<TextBlock>("换件建议").Text.Contains("先留钱"),"窄窗改成斜向后保留旧件");
        tap("收起换件");tap("换件试算");
        Check(Locate<TextBox>("本次卖价").Text==""&&!Locate<TextBlock>("换件账").Text.Contains("= 16 锭"),"退出换件清除旧卖价");
        void Market(bool pass,string label)=>ok(pass,"黄商店复核 · "+label);
        var refill=Locate<TextBox>("刷新实价");refill.Text="8";
        Market(Locate<TextBlock>("刷新预算").Text.Contains("刷新后 11 锭")&&
            !Locate<TextBlock>("换件账").Text.Contains("= 16 锭"),"手填刷新与卖出报价不合账");
        Locate<TextBox>("本次买价").Text="3";Locate<TextBox>("本次卖价").Text="9";
        Locate<Button>("清空本次报价").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Market(Locate<TextBox>("本次买价").Text==""&&Locate<TextBox>("本次卖价").Text==""&&
            !Locate<TextBlock>("换件账").Text.Contains("= 25 锭"),"换货清掉两面报价");
        Market(!Locate<TextBlock>("刷新预算").Text.Contains("11 锭"),"清空实价撤回刷新试算");
        tap("返回零件箱");Check(saved==JsonSerializer.Serialize(run),"入口比价与返回不写档");
        {
            db.NewRun();run.Floor=3;run.GoldOverride=40;run.HudStats["零件容量"]="2/12";
            run.HudStats["行动力"]="4";run.Bag.Clear();
            run.Bag.AddRange(new[]{Item("白模狗",1),Item("白模鸟",1)});
            bagTab=1;Nav(2);
            string original=JsonSerializer.Serialize(run);
            tap("黄商店");tap("换件试算");
            PickIndex("换件购入",1+Array.FindIndex(Catalog.Items.Where(x=>x.type=="零件").ToArray(),x=>x.name=="标准引擎"));
            PickIndex("换件出售",1);
            Locate<TextBox>("本次买价").Text="2";Locate<TextBox>("本次卖价").Text="1";
            PickIndex("换件去向",6);PickIndex("换件距离",1);
            paint("scout-trade-loss",1460,960);
            Market(Locate<TextBlock>("换件建议").Text.Contains("比较后再换")&&
                Locate<TextBlock>("换件账").Text.Contains("卖掉最后一件白模狗"),"换去羽瞰点的引擎前提示会失去白模狗");
            PickIndex("换件出售",2);
            Market(Locate<TextBox>("本次卖价").Text==""&&!Locate<TextBlock>("换件账").Text.Contains("可触发白模狗"),"切换出售件清空旧报价与组合");
            Locate<TextBox>("本次卖价").Text="1";
            paint("scout-trade-keep",1460,960);
            Market(Locate<TextBlock>("换件账").Text.Contains("可触发白模狗")&&
                !Locate<TextBlock>("换件账").Text.Contains("卖掉最后一件白模狗"),"同价改卖白模鸟，到羽瞰点保住一次收益");
            PickIndex("换件距离",3);
            Market(!Locate<TextBlock>("换件账").Text.Contains("可触发白模狗"),"超出引擎距离不残留已核落点");
            PickIndex("换件去向",1);
            Market(Locate<TextBlock>("换件建议").Text.Contains("先留钱")&&
                !Locate<TextBlock>("换件账").Text.Contains("可触发白模"),"切换落点不重置两格距离，超距仍留钱");
            PickIndex("换件距离",1);
            paint("bird-trade-loss",1460,960);
            Market(Locate<TextBlock>("换件建议").Text.Contains("失去白模鸟")&&
                !Locate<TextBlock>("换件账").Text.Contains("可触发白模狗"),"换作战落点立即改看白模鸟");
            PickIndex("换件出售",1);Locate<TextBox>("本次卖价").Text="1";
            paint("bird-trade-keep",1460,960);
            Market(Locate<TextBlock>("换件账").Text.Contains("可触发白模鸟")&&
                Locate<TextBlock>("换件账").Text.Contains("战后随机")&&!Locate<TextBlock>("换件账").Text.Contains("可触发白模狗"),
                "同价卖狗去作战，保留白模鸟加成但不提前入账");
            PickIndex("换件去向",0);
            Market(!Locate<TextBlock>("换件账").Text.Contains("可触发白模"),"撤回去向清空收益提示");
            tap("返回零件箱");Market(JsonSerializer.Serialize(run)==original,"换件与变更落点不写档");
        }
        {
            db.NewRun();run.Floor=2;run.GoldOverride=99;run.HudStats["零件容量"]="0/14";
            run.HudStats["行动力"]="5";bagTab=1;Nav(2);
            string start=JsonSerializer.Serialize(run);
            PartOffer[] offers={new(1,"标准引擎",4),new(2,"气垫底座",4),new(3,"小八界",4),
                new(4,"紧急逃生座椅",4),new(5,"霜晶树",12),new(6,"白模狗",4)};
            Reading Mechanic(int? balance,MechanicMode kind=MechanicMode.Buy,int? fee=4,PartOffer[]? goods=null){
                var page=new MechanicSheet(kind,kind==MechanicMode.Buy?goods??offers:Array.Empty<PartOffer>(),fee);
                var shop=new Stall(Array.Empty<Slot>(),balance){Mechanic=page};
                return new Reading(null,null,false,shop.Summary,Array.Empty<Box>(),Array.Empty<Item>(),0){Shop=shop};
            }
            void ShowParts(){
                OpenMarket(false,market??throw new InvalidOperationException("黄商店入口"));
            }
            string SeenParts()=>Locate<TextBlock>("黄商店读数").Text;
            string Advice(int cell)=>Locate<TextBlock>("黄店建议"+cell).Text;
            void PressParts(string uid)=>Locate<Button>(uid).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var firstRead=Mechanic(12);
            Apply(firstRead,false,false);ShowParts();
            Market(!market!.PartsStable&&Advice(1).Contains("待核对"),"首帧不报优先");
            Apply(firstRead,false,false);
            Market(!market!.PartsStable,"重复传同一对象不算新帧");
            Apply(Mechanic(12),false,false);
            Market(market!.PartsStable&&SeenParts().Contains("两次")&&Locate<TextBox>("黄店当页余额").Text=="12","连续两帧不取本局旧余额");
            PickIndex("黄店下一步",1);
            PressParts("黄店核实可达1");
            Market(Locate<TextBlock>("黄店理由1").Text.Contains("买后剩 8 锭"),"本页 12 减 4，未叠加别格");
            paint("parts-compare",1366,768);
            var oldText=Locate<TextBox>("黄店当页余额");oldText.Text="2";
            Market(Advice(1).Contains("待核对"),"手改金额撤回建议");
            PressParts("黄店确认当前页");
            Market(Advice(1).Contains("先留钱")&&Locate<TextBlock>("黄店理由1").Text.Contains("还差 2"),"手改只在核对后生效");
            PressParts("黄店确认当前页");Market(Advice(1).Contains("待核对"),"可撤回");
            Apply(Mechanic(12,fee:8),false,false);oldText.Text="999";
            Market(!market!.PartsStable&&Locate<TextBox>("黄店当页余额").Text=="12"&&Advice(1).Contains("待核对"),"刷新费变动丢弃旧控件");
            Apply(Mechanic(12,fee:8),false,false);
            Apply(Mechanic(8,fee:8),false,false);
            Market(!market!.PartsStable&&Advice(1).Contains("待核对"),"购买后余额变化撤回");
            Apply(Mechanic(8,fee:8),false,false);
            Apply(Mechanic(8,fee:8,goods:offers.Skip(1).ToArray()),false,false);
            Market(!market!.PartsStable&&Advice(2).Contains("待核对"),"售罄格消失撤回");
            {
                string Reroll()=>Locate<TextBlock>("黄店刷新后手").Text;
                Apply(Mechanic(19,fee:8,goods:Array.Empty<PartOffer>()),false,false);
                Market(SeenParts().Contains("核对")&&!Reroll().Contains("刷新后"),"刷新后手 · 零件没读到不直接算");
                Apply(Mechanic(19,fee:8,goods:Array.Empty<PartOffer>()),false,false);
                Market(!market!.PartsStable&&!Reroll().Contains("刷新后"),"刷新后手 · 缺货名不得自动确认");
                PressParts("黄店确认当前页");
                Market(Reroll().Contains("刷新后 11 锭")&&Reroll().Contains("合计最多可花 11 锭"),
                    "刷新后手 · 当页核过十九减八不拿旧九十九");
                paint("parts-reroll",950,580);
                var staleInput=Locate<TextBox>("黄店当页余额");
                Apply(Mechanic(11,fee:12),false,false);staleInput.Text="222";
                Market(!Reroll().Contains("刷新后")&&!Reroll().Contains("222"),"刷新后手 · 新架不继承手动确认");
                Apply(Mechanic(11,fee:12),false,false);
                Market(Reroll().Contains("刷新还差 1 锭"),"刷新后手 · 涨价后不借估价");
                Locate<TextBox>("黄店当页余额").Text="19";
                Market(!Reroll().Contains("刷新后")&&!Reroll().Contains("还差"),"刷新后手 · 修改余额撤回");
                Apply(Mechanic(null,fee:8),false,false);Apply(Mechanic(null,fee:8),false,false);
                Market(!Reroll().Contains("刷新后")&&Reroll().Contains("余额"),"刷新后手 · 货架稳定但余额不全");
                Apply(Mechanic(19,fee:8),false,false);Apply(Mechanic(19,fee:8),false,false);
                Market(Reroll().Contains("刷新后 11 锭"),"刷新后手 · 连续当前报价和余额齐全");
                Apply(Mechanic(7,fee:null,goods:Array.Empty<PartOffer>()),false,false);
                var missedFee=Locate<TextBox>("黄店当页刷新费");
                Market(missedFee.Text==""&&Reroll().Contains("刷新费待核")&&!market!.PartsStable,
                    "刷新后手 · 售罄与没读全均不猜金额和次数");
                missedFee.Text="12";
                Market(!Reroll().Contains("还差"),"刷新后手 · 红价手填需另确认");
                PressParts("黄店确认当前页");
                Market(Reroll().Contains("刷新还差 5 锭")&&!market!.PartsStable,
                    "刷新后手 · 卖出后余七锭不能按报价十二刷新");
                paint("parts-manual-roll",950,580);
                missedFee.Text="0";
                Market(!Reroll().Contains("刷新后"),"刷新后手 · 改报零价撤回");
                missedFee.Text="2?";
                PressParts("黄店确认当前页");
                Market(Reroll().Contains("刷新费待核"),"刷新后手 · 拒绝残缺数字");
                Apply(Mechanic(5,fee:null),false,false);
                missedFee.Text="1";
                Market(Locate<TextBox>("黄店当页刷新费").Text==""&&Reroll().Contains("刷新费待核"),
                    "刷新后手 · 血橙付款后不沿用前页刷新实价");
                Apply(Mechanic(5,fee:null),false,false);
                Market(SeenParts().Contains("连续两次")&&Reroll().Contains("刷新费待核"),
                    "刷新后手 · 未读刷新费仍可比实价零件");
            }
            {
                void RollTest(bool value,string msg)=>Market(value,"刷新核对 · "+msg);
                var sample=new[]{new Box("是否消耗8源石锭，刷新商品？",435,254,270,20),new Box("（剩余19）",546,370,62,16),
                    new Box("本商店还可以刷新4次",497,394,164,17),new Box("．取消",264,443,80,34),new Box("确定",891,451,40,20)};
                RollQuote? Extract(params Box[] raw)=>MechanicReader.ReadRoll(raw,1152,720);
                RollQuote? Change(int slot,string value)=>Extract(sample.Select((b,i)=>i==slot?b with{text=value}:b).ToArray());
                var roll=Extract(sample);
                RollTest(roll==new RollQuote(8,19,4)&&Extract(sample.Reverse().ToArray())==roll,"确认框内三行与两边按钮");
                RollTest(Enumerable.Range(0,5).All(i=>Extract(sample.Where((x,j)=>j!=i).ToArray())==null),"少一行或按钮不补");
                RollTest(Extract(sample.Append(sample[1] with{text="（剩余91）"}).ToArray())==null&&
                    Extract(sample.Select((b,i)=>i==1?b with{y=260}:b).ToArray())==null,"余额冲突和重叠遮挡");
                RollTest(Change(1,"（剩余巧）")==null&&Change(1,"（剩余-1）")==null&&Change(1,"（剩余12345）")==null&&
                    Change(2,"本商店还可以刷新0次")==null&&Change(0,"是否消耗8源石锭，购买商品？")==null,"不修猜残字、超界、耗尽次数或非刷新提示");
                RollTest(Change(0,"是否消耗0源石锭，刷新商品？")?.Fee==0&&Change(1,"（剩余0）")?.Cash==0,"显式零锭和缺数分开");
                Reading Popup(RollQuote? data){
                    var page=new MechanicSheet(MechanicMode.ConfirmRefresh,Array.Empty<PartOffer>()){Roll=data};
                    var panel=new Stall(Array.Empty<Slot>(),null){Mechanic=page};
                    return new Reading(null,null,false,panel.Summary,Array.Empty<Box>(),Array.Empty<Item>(),0){Shop=panel};
                }
                string AfterFee()=>Locate<TextBlock>("黄店刷新后手").Text;
                var offer=Popup(roll);
                Apply(offer,false,false);
                RollTest(!market!.PartsStable&&!market.RollStable&&market.Panel.Money==null&&
                    Locate<TextBlock>("黄店刷新机会").Text.Contains("还可刷新 4 次")&&!AfterFee().Contains("刷新后"),"单帧停用旧架不直接试算");
                Apply(offer,false,false);
                RollTest(!market!.RollStable,"复用读数不能确认刷新");
                Apply(Popup(roll),false,false);
                RollTest(market!.RollStable&&!market.PartsStable&&AfterFee().Contains("刷新后 11 锭")&&
                    Locate<TextBox>("黄店当页余额").Text=="19"&&run.GoldOverride==99,"两帧核对只用本次弹窗");
                paint("parts-confirm-refresh",950,580);
                Locate<TextBox>("黄店当页刷新费").Text="12";
                RollTest(!AfterFee().Contains("刷新后"),"改数撤回");
                PressParts("黄店确认当前页");RollTest(AfterFee().Contains("刷新后 7 锭"),"现场改价手动核对");
                Apply(Popup(new(8,19,3)),false,false);
                RollTest(!market!.RollStable&&!AfterFee().Contains("刷新后"),"同费同余额但次数变更");
                Apply(Popup(new(8,15,3)),false,false);
                RollTest(!market!.RollStable&&!AfterFee().Contains("刷新后"),"确认前余额改变");
                Apply(Popup(new(12,15,3)),false,false);
                RollTest(!market!.RollStable&&!AfterFee().Contains("刷新后"),"刷新费用改变");
                Apply(Popup(null),false,false);
                RollTest(SeenParts().Contains("稳定")&&!market!.RollStable&&market.Panel.Money==null,"叠化过渡撤回预算");
                Apply(Popup(roll),false,false);
                market!.Seen=DateTime.Now.AddMilliseconds(-3100);Apply(Popup(roll),false,false);
                RollTest(!market!.RollStable,"过期新帧不承接旧数");
                Apply(Popup(roll),false,false);PauseMarket();
                RollTest(!market!.RollStable&&MarketFor(true)==null&&SeenParts().Contains("暂停"),"切出不留可用额度");
                Apply(Popup(roll),false,false);
                RollTest(!market!.RollStable,"恢复后先等第二帧");
                Apply(Popup(new(16,416,2)),true,false);
                RollTest(!market!.RollStable&&!AfterFee().Contains("刷新后"),"手动读取须核本页");
                PressParts("黄店确认当前页");
                RollTest(AfterFee().Contains("刷新后 400 锭"),"三位数不截尾");
                Apply(Popup(new(12,15,3)),true,true);
                RollTest(MarketFor(true)==null&&!market!.RollStable&&!AfterFee().Contains("刷新后"),"截图与窗口分隔");
                PressParts("黄店确认当前页");RollTest(AfterFee().Contains("刷新后 3 锭"),"截图核对后只算该张");
                Apply(Popup(new(20,384,1)),false,false);
                RollTest(!market!.RollStable&&Locate<TextBlock>("黄店刷新机会").Text.Contains("最后 1 次")&&
                    !AfterFee().Contains("刷新后"),"最后一次仍需两帧");
                PressParts("黄店确认当前页");
                RollTest(AfterFee().Contains("刷新后 364 锭")&&run.GoldOverride==99,"最后一次人工核价不扣余额");
                RollTest(Change(4,"购买")==null&&Extract(sample.Append(sample[4] with{text="确定"}).ToArray())==null,"确认键冲突或重复不放行");
                Apply(Mechanic(5,fee:null),false,false);
                RollTest(!market!.RollStable&&!market.PartsStable&&!AfterFee().Contains("刷新后")&&
                    !AfterFee().Contains("400")&&start==JsonSerializer.Serialize(run),"取消或新架不带走弹窗余额");
            }
            {
                void SalePage(bool pass,string msg)=>Market(pass,"批量出售 · "+msg);
                var words=new[]{new Box("回声玉米",50,110,67,18),new Box("标准引擎",222,110,68,18),
                    new Box("价格",140,258,27,14),new Box("重置",720,607,56,20),
                    new Box("取消",858,610,32,16),new Box("193确认出售",991,608,115,19)};
                MechanicMode? ReadMany(params Box[] w)=>MechanicReader.BulkSale(w,1152,720);
                MechanicMode? Wording(string label)=>ReadMany(words.Select((r,i)=>i==5?r with{text=label}:r).ToArray());
                var ordered=ReadMany(words);
                SalePage(ordered==MechanicMode.Sell&&ReadMany(words.Reverse().ToArray())==ordered,"立绘被盖仍能核对列表和操作栏");
                SalePage(Wording("确认出售")==ordered&&Wording("0确认出售")==ordered&&Wording("确认购买")==null,"已选与未选均不按买价读取");
                SalePage(Wording("出售")==MechanicMode.Uncertain&&Wording("确、出售")==MechanicMode.Uncertain&&
                    Wording("不出售")==null,"遮挡时暂停，拒绝取消类措辞");
                SalePage(new[]{0,1,2,4,5}.All(slot=>ReadMany(words.Where((r,i)=>i!=slot).ToArray())==null),"缺按钮、单件或缺标价不判出售页");
                SalePage(ReadMany(words.Select((r,i)=>i==1?r with{text="回声玉米"}:r).ToArray())==null,"重复件名不作两种零件");
                SalePage(ReadMany(words.Select((r,i)=>i==4?r with{y=580}:r).ToArray())==null&&
                    ReadMany(words.Append(words[5]).ToArray())==null,"按钮错行、重复拒读");
                SalePage(new[]{"选择移动方式","是否消耗","刷新商品","确认购买"}.All(t=>
                    ReadMany(words.Append(new Box(t,410,245,88,20)).ToArray())==null),"其他菜单遮挡不接收");
                var wide=words.Select(b=>b with{x=2*b.x,y=2*b.y,w=2*b.w,h=2*b.h}).ToArray();
                SalePage(MechanicReader.BulkSale(wide,2304,1440)==ordered&&ReadMany(wide)==null,"同布局双倍尺寸，外屏不兼容");
                var shift=new[]{new Box("枯苔藓球",747,319,62,15),new Box("旅行绒",913,490,47,15),
                    new Box("价格",527,425,24,12),new Box("价格",693,425,24,12)};
                bool Fade(params Box[] inputs)=>MechanicReader.MixedParts(inputs,1152,720);
                SalePage(Fade(shift)&&ReadMany(shift)==null,"叠化仅停报价，不推断购买或出售");
                SalePage(!Fade(shift.Take(3).ToArray())&&!Fade(shift.Skip(1).ToArray())&&
                    !Fade(shift.Select((b,i)=>i<2?b with{y=83}:b).ToArray()),"模糊格须同列卡名及相邻价格");
                SalePage(new[]{"已持有藏品","前瞻性投资系统","选择移动方式","确认购买"}.All(t=>
                    !Fade(shift.Append(new Box(t,40,160,107,18)).ToArray())),"普通商店、背包与操作页不代判");
                var leave=new[]{new Box("开始培育",452,263,71,16),shift[2],shift[3]};
                SalePage(Fade(leave)&&ReadMany(leave)==null,"退出叠化时按培育格和两处相邻价签暂停");
                SalePage(!Fade(leave.Take(2).ToArray())&&!Fade(leave.Skip(1).ToArray())&&
                    !Fade(leave.Select((b,i)=>i==0?b with{x=180}:b).ToArray())&&
                    !Fade(leave.Select((b,i)=>i==2?b with{y=460}:b).ToArray()),"培育按钮与价签跨格、错行或单独出现均不触发");
                var clipped=new[]{new Box("板藤",31,265,32,14),new Box("标准引擎",198,265,66,14),
                    new Box("价格",146,194,24,12),new Box("价格",312,550,24,12),new Box("价格",646,194,24,12),
                    new Box("价格",646,550,24,12),new Box("重置",715,609,45,17),new Box("确认出售",1041,609,68,17)};
                SalePage(Fade(clipped)&&ReadMany(clipped)==null,"取消键及相邻价签缺字时只按多行列表和完整余键暂停");
                SalePage(!Fade(clipped.Take(7).ToArray())&&!Fade(clipped.Where((b,i)=>i!=6).ToArray())&&
                    !Fade(clipped.Select((b,i)=>i==5?b with{x=750}:b).ToArray()),"散列价格缺重置、确认或列不对齐不拦截");
                Apply(Mechanic(5,fee:8),false,false);
                Apply(Mechanic(5,fee:8),false,false);
                var blocked=new Stall(Array.Empty<Slot>(),null){Mechanic=new MechanicSheet(ordered!.Value,Array.Empty<PartOffer>())};
                var saleScreen=new Reading(null,null,false,blocked.Summary,words,Array.Empty<Item>(),0){Shop=blocked};
                Apply(saleScreen,false,false);
                SalePage(!market!.PartsStable&&!market.RollStable&&market.Panel.Money==null&&SeenParts().Contains("出售")&&
                    !SeenParts().Contains("刷新后")&&start==JsonSerializer.Serialize(run),"进入出售撤回旧报价，不把回收锭当余额");
            }
            foreach(var modePart in new[]{MechanicMode.ConfirmBuy,MechanicMode.ConfirmSell,MechanicMode.Sell,MechanicMode.Grow,MechanicMode.Uncertain}){
                Apply(Mechanic(null,modePart),false,false);
                Market(!market!.PartsStable&&market.Panel.Rows.Length==0&&market.Panel.Mechanic!.Offers.Length==0&&
                    SeenParts().Contains(market.Panel.Mechanic!.Caption),"非在售不报价 "+modePart);
            }
            paint("parts-wait",1100,670);
            Apply(Mechanic(null),false,false);Apply(Mechanic(null),false,false);
            Market(SeenParts().Contains("余额待核")&&Locate<TextBox>("黄店当页余额").Text==""&&Advice(1).Contains("待核对"),"同页无钱数不回填 99");
            Apply(Mechanic(12),true,false);Market(!market!.PartsStable&&Advice(1).Contains("待核对"),"F5 单次不算两帧");
            Apply(Mechanic(12),false,false);Market(!market!.PartsStable,"F5 不参与自动确认");
            market!.Seen=DateTime.Now.AddSeconds(-10);
            Apply(Mechanic(12),false,false);Market(!market!.PartsStable,"过期读数不合并");
            Apply(Mechanic(12),false,false);PauseMarket();
            Market(!market!.PartsStable&&SeenParts().Contains("已暂停")&&MarketFor(true)==null,"切出暂停");
            ResumeMarket();Market(CurrentMarket==null,"回来要重新读取");
            Apply(Mechanic(12),true,true);
            Market(MarketFor(true)==null&&SeenParts().Contains("截图待核")&&Advice(1).Contains("待核对"),"导入仅在桌面等待核实");
            PressParts("黄店确认当前页");Market(SeenParts().Contains("已手动核对"),"截图手工试算");
            paint("parts-file",1100,670);
            PressParts("返回黄商店前页");
            Market(deskMarket==null&&start==JsonSerializer.Serialize(run),"自动、F5、导入、核价都不记成交");
            ClearMarket();reading=null;
            db.NewRun();run.Floor=2;run.GoldOverride=24;
            run.HudStats["零件容量"]="0/14";run.HudStats["行动力"]="6";
            run.HudStats["目标生命值"]="2/7";run.HudStats["护盾"]="0";
            bagTab=1;Nav(2);
            string grassState=JsonSerializer.Serialize(run);
            PartOffer[] grassShelf={new(1,"恋心草",8),new(2,"血蕈",4),new(3,"白模鱼",4)};
            Apply(Mechanic(24,goods:grassShelf),false,false);ShowParts();
            Market(Advice(1).Contains("待核对"),"恋心草只见一帧，先不分配预算");
            Apply(Mechanic(24,goods:grassShelf),false,false);
            Market(market!.PartsStable&&Advice(1).Contains("先留钱")&&
                Locate<TextBlock>("黄店理由1").Text.Contains("2 生命、0 护盾")&&
                Advice(2).Contains("比较后再买"),"恋心草与血蕈分开核价和生存");
            paint("grass-low",1100,670);
            PressParts("黄店确认当前页");
            Market(Advice(1).Contains("待核对")&&grassState==JsonSerializer.Serialize(run),"撤回恋心草试算不改档");
            PressParts("返回黄商店前页");
            ClearMarket();reading=null;
            run.HudStats.Remove("护盾");
            Apply(Mechanic(24,goods:grassShelf),true,true);
            Market(Advice(1).Contains("待核对"),"导入截图不沿用旧盾量");
            PressParts("黄店确认当前页");
            Market(Advice(1).Contains("比较后再买")&&Locate<TextBlock>("黄店理由1").Text.Contains("先核当前生命和护盾"),"盾量空白只给条件提醒");
            paint("grass-uncertain",1366,768);
            PressParts("返回黄商店前页");
            ClearMarket();reading=null;
            db.NewRun();run.Floor=1;run.GoldOverride=34;
            run.HudStats["零件容量"]="2/14";run.HudStats["行动力"]="5";
            run.Bag.Add(Item("生逝",13));run.Bag.Add(Item("板藤",7));
            EndingRoute.Set(run,new[]{4});bagTab=1;Nav(2);
            var cashState=JsonSerializer.Serialize(run);
            PartOffer[] mossShelf={new(1,"多生苔藓",12),new(2,"血蕈",4),new(3,"生逝",6)};
            Apply(Mechanic(22,goods:mossShelf),false,false);ShowParts();
            Apply(Mechanic(22,goods:mossShelf),false,false);
            PickIndex("黄店下一步",9);
            Market(Advice(1).Contains("先留钱")&&Locate<TextBlock>("黄店理由1").Text.Contains("还差 1 锭")&&
                Locate<TextBlock>("黄店理由1").Text.Contains("救援 10 锭")&&
                !Locate<TextBlock>("黄店理由1").Text.Contains("合计 +16"),"四结局黄店按货架二十二锭，保留救援和下步费用");
            paint("moss-22",1366,768);
            Apply(Mechanic(23,goods:mossShelf),false,false);
            Market(Advice(1).Contains("待核对"),"余额变化撤回上一张苔藓建议");
            Apply(Mechanic(23,goods:mossShelf),false,false);PickIndex("黄店下一步",9);
            Market(Advice(1).Contains("优先考虑")&&Locate<TextBlock>("黄店理由1").Text.Contains("下步共扣 1 锭")&&
                Locate<TextBlock>("黄店理由3").Text.Contains("下步共扣 2 锭")&&
                Locate<TextBlock>("黄店理由1").Text.Contains("板藤 1 株各 +16")&&
                Locate<TextBlock>("黄店理由1").Text.Contains("仍要付 12 锭"),"二十三锭恰够，买第二株另按两份预留");
            paint("moss-23",1366,768);
            PressParts("返回黄商店前页");
            Market(cashState==JsonSerializer.Serialize(run),"预留救援与养板藤的选择不记成交");
            ClearMarket();reading=null;
            db.NewRun();run.Floor=2;run.GoldOverride=12;run.HudStats["零件容量"]="1/14";
            run.HudStats["行动力"]="6";run.Bag.Add(Item("鸣笛"));bagTab=1;Nav(2);
            var noWrite=JsonSerializer.Serialize(run);
            PartOffer[] group={new(1,"标准引擎",4),new(2,"白模鸟",4),new(3,"白模狗",4),new(4,"白模坎诺特",4)};
            void AutoParts(){
                Apply(Mechanic(12,goods:group),false,false);ShowParts();
                Apply(Mechanic(12,goods:group),false,false);
            }
            bool HasKey(string uid){
                try{return Locate<Button>(uid).IsEnabled;}
                catch(InvalidOperationException ex)when(ex.Message==uid){return false;}
            }
            string Why(int i)=>Locate<TextBlock>("黄店理由"+i).Text;
            AutoParts();
            PickIndex("黄店下一步",1);
            Market(!Why(2).Contains("攻速 +50")&&!Why(3).Contains("随机拿一件"),"未核过的鸣笛不保证落点");
            PressParts("黄店核实可达1");
            Market(!Why(2).Contains("攻速 +50")&&!Why(3).Contains("随机拿一件"),"引擎落点不传给概念体");
            Market(HasKey("黄店核实可达2"),"有可用加工品时白模鸟可独立核实战点");
            PressParts("黄店核实可达2");
            Market(Why(2).Contains("攻速 +50")&&Why(2).Contains("战后")&&!Why(3).Contains("随机拿一件"),"核实当前件与作战去向才看白模鸟");
            Market(!HasKey("黄店核实可达4"),"白模坎诺特只按出售条件核验");
            PickIndex("黄店下一步",2);
            Market(!Why(2).Contains("攻速 +50")&&!Why(3).Contains("随机拿一件"),"改成非战后原有确认撤回");
            PickIndex("黄店下一步",1);
            Market(!Why(2).Contains("攻速 +50"),"改回旧目标不能恢复确认");
            PressParts("黄店核实可达2");
            Locate<TextBox>("黄店当页余额").Text="10";
            PressParts("黄店确认当前页");
            Market(!Why(2).Contains("攻速 +50"),"确认新金额不能恢复旧的落点");
            Market(noWrite==JsonSerializer.Serialize(run),"核实白模鸟和可达条件均不改档");
            var oldClick=Locate<Button>("黄店核实可达2");
            PickIndex("黄店下一步",2);
            Market(!HasKey("黄店核实可达2")&&!HasKey("黄店核实可达3")&&!HasKey("黄店核实可达4"),
                "只有鸣笛不能核实非战、过期落点或出售");
            PickIndex("黄店下一步",1);
            oldClick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Market(!Why(2).Contains("攻速 +50")&&Why(2).Contains("鸣笛"),"旧按钮不能替代新一页的确认");
            PressParts("黄店核实可达2");
            Market(Why(2).Contains("攻速 +50"),"重核当前货格后可恢复试算");
            paint("parts-landing",1366,768);
            run.Bag[0]=Item("鸣笛") with{id=Item("老妈妈的融雪").id};
            PickIndex("黄店下一步",1);
            Market(SeenParts().Contains("已变")&&!HasKey("黄店核实可达2"),"零件编号变化后撤回本页");
            bool CanUse(Goods g,int dest){
                var trial=new Run();trial.Bag.Add(g);
                return ForestMarketHints.Carriers(trial,(ForestMarketHints.Goal)dest).Length==1;
            }
            Market(!CanUse(run.Bag[0],1)&&!CanUse(Item("鸣笛") with{used=true},1)&&
                !CanUse(Item("鸣笛") with{type="收藏品"},1),"同名异号、已消耗和错类不算加工品");
            Market(CanUse(Item("鸣笛") with{id=""},1)&&!CanUse(Item("鸣笛"),2)&&
                !CanUse(Item("老妈妈的融雪"),1)&&CanUse(Item("老妈妈的融雪"),4),"按种类核作战与非战落点，保留旧档无编号兼容");
            Market(CanUse(Item("坎诺特的触须"),3)&&!CanUse(Item("坎诺特的触须"),4)&&
                !CanUse(Item("小八界"),4)&&!CanUse(Item("紧急逃生座椅"),1),"行商限定、随机位移、特殊出口不能泛指任意目标");
            string[] movement={"白模鸟","涂装黎博利","白模狗","白模鱼","涂装佩洛","涂装阿戈尔","洛伦茨之眼","涂装坎诺特","白模坎诺特"};
            string[] permitted={"1","1","234567","1234567","4","5","6","7",""};
            int matches=0,comparisons=0;
            for(int z=0;z<movement.Length;z++)
                for(int dest=0;dest<10;dest++){
                    comparisons++;
                    if(ForestMarketHints.Fits(movement[z],(ForestMarketHints.Goal)dest)==permitted[z].Contains((char)('0'+dest)))matches++;
                }
            Market(matches==90&&comparisons==90,"九种概念体逐项核对十种去向，卖出触发单列");
            run.Bag.Clear();run.HudStats["零件容量"]="0/14";
            ClearMarket();reading=null;Nav(2);AutoParts();PickIndex("黄店下一步",1);
            Market(!HasKey("黄店核实可达2")&&!Why(2).Contains("攻速 +50")&&HasKey("黄店核实可达1"),
                "空箱时同页在售引擎不算已持有");
            ClearMarket();reading=null;
            run.Bag.Add(Item("老妈妈的融雪"));run.HudStats["零件容量"]="1/14";Nav(2);
            AutoParts();PickIndex("黄店下一步",1);
            Market(!HasKey("黄店核实可达2"),"只有融雪不可核实进战");
            PickIndex("黄店下一步",4);
            PressParts("黄店核实可达3");
            Market(Why(3).Contains("随机拿一件")&&Why(3).Contains("老妈妈的融雪")&&!HasKey("黄店核实可达2"),
                "改用融雪到得偿所愿只兑现白模狗");
            ClearMarket();reading=null;
            Nav(2);tap("黄商店");
            void SelectManual(string name,int goalChoice){
                PickIndex("换件购入",1+Array.FindIndex(Catalog.Items.Where(x=>x.type=="零件").ToArray(),x=>x.name==name));
                PickIndex("换件去向",goalChoice);
                Locate<TextBox>("本次买价").Text="4";
            }
            SelectManual("白模鸟",1);
            Market(!HasKey("核实加工品可达")&&!CurrentNote().Contains("攻速 +50"),"手填也拒绝融雪进战");
            SelectManual("白模狗",4);tap("核实加工品可达");
            Market(CurrentNote().Contains("随机拿一件"),"手填可匹配融雪和非战");
            Locate<TextBox>("本次买价").Text="5";
            Market(!CurrentNote().Contains("随机拿一件"),"手填改实价后重新确认");
            ClearMarket();reading=null;
            void FreshShelf(){ClearMarket();reading=null;Apply(Mechanic(12),false,false);ShowParts();}
            FreshShelf();
            var staleSeen=reading!;
            WindowProblem(PauseNotice);WindowAvailable();
            Apply(staleSeen,false,false);
            Market(LiveMarket==null,"异常后重放中断前的读数不能生成新货架");
            Apply(Mechanic(12),false,false);ShowParts();
            Market(!market!.PartsStable&&Advice(1).Contains("待核对"),"窗口异常前后的单次读数不直接配对");
            Apply(Mechanic(12),false,false);
            Market(market!.PartsStable&&SeenParts().Contains("两次"),"窗口恢复后两次新读数重新比价");
            WindowProblem(PauseNotice);
            Market(LiveMarket==null&&deskMarket==null,"辅助入口中断后撤回实时报价");
            WindowAvailable();FreshShelf();
            var repeated=reading!;
            DateTime origin=market!.Seen=DateTime.Now.AddMilliseconds(-1650);
            Apply(repeated,false,false);
            Market(market!.Seen==origin&&!market.PartsStable,"同一次读数不能延长配对时间");
            market!.Seen=DateTime.Now.AddSeconds(-4);
            Apply(repeated,false,false);
            Market(LiveMarket==null,"过期读数重放清除临时货架");
            Apply(Mechanic(12),false,false);
            Market(!market!.PartsStable,"过期后从第一帧重计");
            Apply(Mechanic(12),true,true);
            var originalPage=deskMarket;WindowProblem(PauseNotice);WindowAvailable();
            Market(originalPage is {File:true}&&ReferenceEquals(originalPage,deskMarket)&&SeenParts().Contains("截图待核"),
                "中断不清除离线试算页，也不使截图成为实时货架");
            ClearMarket();reading=null;
        }
        db.NewRun();run.Floor=2;run.GoldOverride=12;run.HudStats["零件容量"]="0/14";
        run.HudStats["行动力"]="5";bagTab=1;Nav(2);
        string priceState=JsonSerializer.Serialize(run);
        tap("黄商店");
        void PickEngine(){
            PickIndex("换件购入",1+Array.FindIndex(Catalog.Items.Where(x=>x.type=="零件").ToArray(),x=>x.name=="标准引擎"));
            PickIndex("换件去向",1);
            Locate<TextBox>("本次买价").Text="4";
            Locate<TextBox>("刷新实价").Text="12";
        }
        PickEngine();
        string CurrentNote()=>Locate<TextBlock>("换件建议").Text;
        Market(!CurrentNote().Contains("同价货还差"),"未核落点不催买");
        tap("核实加工品可达");
        Market(CurrentNote().Contains("同价货还差 4 锭")&&Locate<TextBlock>("刷新预算").Text.Contains("刷新后 0 锭"),"有货可达，刷新后不足同价，两个方案分列");
        paint("engine-before-roll",1100,670);
        Locate<TextBox>("刷新实价").Text="8";
        Market(!CurrentNote().Contains("同价货还差"),"刷新后刚够，不误报缺口");
        Locate<TextBox>("刷新实价").Text="12";
        PickIndex("换件去向",2);
        Market(!CurrentNote().Contains("同价货还差"),"换目的地要重新核实");
        Market(priceState==JsonSerializer.Serialize(run),"报价试算不改本局");
        run.GoldOverride=11;
        Locate<TextBox>("刷新实价").Text="11";
        Market(CurrentNote().Contains("余额已变")&&!CurrentNote().Contains("同价货还差"),"新余额不沿用旧货价");
        run.GoldOverride=12;
        Locate<TextBox>("刷新实价").Text="12";
        Market(CurrentNote().Contains("余额已变")&&Locate<TextBlock>("刷新预算").Text=="","余额回原数也不激活旧报价");
        run.GoldOverride=11;
        Locate<Button>("清空本次报价").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Market(Locate<TextBox>("本次买价").Text==""&&Locate<TextBox>("刷新实价").Text==""&&
            !CurrentNote().Contains("余额已变"),"更新当前店且撤回原报价");
        PickEngine();Locate<TextBox>("刷新实价").Text="11";tap("核实加工品可达");
        Market(CurrentNote().Contains("同价货还差 4 锭"),"换货新报价从新余额计算");
        Locate<Button>("清空本次报价").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        run.GoldOverride=12;
        PickEngine();tap("核实加工品可达");
        Market(CurrentNote().Contains("同价货还差 4 锭"),"刚清空未开始报价，首个新价格采用最新余额");
        tap("返回零件箱");
        {
            var low=Case(28);
            low.HudStats["目标生命值"]="2/10";low.HudStats["护盾"]="0";
            low.HudStats["零件容量"]="1/14";
            var room=new ForestMarketHints.Context(28,10,13,new[]{"标准引擎"},
                ForestMarketHints.Goal.Unknown,false,true,false);
            ForestMarketHints.Result Grass(int? price=8)=>ForestMarketHints.ForRun(low,"恋心草","自然物",price,room);
            string bench=JsonSerializer.Serialize(low);
            Market(Grass().Choice==ForestMarketHints.Verdict.Save&&Grass().Why.Contains("原扣 1"),"生命二且无盾先留钱");
            Market(Grass(21).Why.Contains("距预留")&&Grass(null).Choice==ForestMarketHints.Verdict.Verify,"资金和缺价判定先于生命建议");
            var land=ForestExchange.Compare(low,0,1,"恋心草",8,10,null);
            Market(land.Advice==save&&land.Detail.Contains("2 生命、0 护盾")&&land.After==21,"换入恋心草也看生命与盾");
            Market(bench==JsonSerializer.Serialize(low),"买与换的风险试算不改档");
            low.Bag[0]=Item("恋心草",49);
            low.Bag.Add(Item("恋心草",5));low.HudStats["零件容量"]="2/14";
            Market(ForestExchange.Compare(low,0,5,"恋心草",8,10,null).Detail.Contains("原扣 1")&&
                !ForestExchange.Compare(low,0,5,"恋心草",8,10,null).Detail.Contains("不再受"),"换同名不会把风险算消失");
            Market(ForestExchange.Compare(low,0,5,"血蕈",4,10,null).Detail.Contains("余下的恋心草"),"卖一株不能抹去余株");
            var saleNow=ForestExchange.SellOnly(low,0,5,10);
            Market(saleNow.IfSold==33&&saleNow.Text.Contains("2 生命、0 护盾")&&saleNow.Text.Contains("还剩 1 株"),"实卖价与估价分开，留心另一株");
            low.Bag[1]=low.Bag[1] with{used=true};low.HudStats["零件容量"]="1/14";
            Market(!ForestExchange.Compare(low,0,5,"血蕈",4,10,null).Detail.Contains("余下的恋心草"),"已耗项不重复告警");
            int cases=0,wrong=0;
            foreach(string life in new[]{"1","2","2/2","3","99","2／7","-1","1000","0","4/2","","x"})
            foreach(string armor in new[]{"0","1","12","-1","1000","","?"}){
                low.HudStats["目标生命值"]=life;low.HudStats["护盾"]=armor;
                bool want=armor=="0"&&life is "1" or "2" or "2/2" or "2／7";
                bool unknown=armor is "-1" or "1000" or "" or "?"||life is "-1" or "1000" or "0" or "4/2" or "" or "x";
                var res=Grass();
                if((res.Choice==ForestMarketHints.Verdict.Save)!=want||res.Why.Contains("先核当前")!=unknown||
                    (res.Why.Contains("0 护盾")&&!want))wrong++;
                cases++;
            }
            Market(cases==84&&wrong==0,"生命护盾八十四组，未见不按零算");
            low.HudStats["目标生命值"]="2";low.HudStats["护盾"]="0";low.UnclearLayer=true;
            Market(!Grass().Why.Contains("0 护盾"),"楼层有冲突不报具体血线");
            low.UnclearLayer=false;low.Done=true;
            Market(Grass().Choice==ForestMarketHints.Verdict.Verify,"结算后不沿用建议");
            int planned=0,faulted=0;
            foreach(var landing in Enum.GetValues<ForestMarketHints.Goal>())
            foreach(var range in new[]{false,true})
            foreach(int balance in Enumerable.Range(10,15))
            foreach(int pay in new[]{0,1,4,8})
            foreach(int savedGold in new[]{0,10})
            foreach(int nParts in new[]{1,2,3}){
                var ledger=room with{Cash=balance,Reserve=savedGold,Reachable=range,
                   Held=Enumerable.Repeat("生逝",nParts).Append("板藤").ToArray(),Next=landing};
                var pick=ForestMarketHints.Quote("多生苔藓","自然物",pay,ledger);
                bool afford=balance-pay>=savedGold+nParts;
                if((pick.Choice!=ForestMarketHints.Verdict.Save)!=afford||
                   (pick.Choice==ForestMarketHints.Verdict.Prefer)!=(afford&&landing==ForestMarketHints.Goal.Grow))faulted++;
                planned++;
            }
            Market(planned==7200&&faulted==0,"七千二百组生逝预留，不依赖去向或加工品");
            var seedRisk=room with{Cash=15,Held=new[]{"生逝","板藤"},Next=ForestMarketHints.Goal.Grow};
            Market(ForestMarketHints.Quote("多生苔藓","自然物",5,seedRisk).Choice==ForestMarketHints.Verdict.Save&&
                ForestMarketHints.Quote("多生苔藓","自然物",4,seedRisk).Choice==ForestMarketHints.Verdict.Prefer,
                "收零件养板藤也保留生逝扣费，恰好够仍可选");
            var shop=seedRisk with{Cash=22};
            var mossBudget=ForestMarketHints.Quote("多生苔藓","自然物",12,shop);
            Market(mossBudget.Choice==ForestMarketHints.Verdict.Save&&mossBudget.Terms.Contains("计划留 10")&&
                !mossBudget.Terms.Contains("已留")&&mossBudget.Why.Contains("还差 1 锭"),"生逝下步扣费不能和已留十锭矛盾");
            var nextCup=seedRisk with{Cash=24,Held=new[]{"板藤","生逝","生逝","金酒之杯"}};
            var crossing=ForestMarketHints.Quote("多生苔藓","自然物",4,nextCup);
            Market(crossing.Choice==ForestMarketHints.Verdict.Compare&&crossing.Terms.Contains("金酒档位"),
                "还没有选去向时也核金酒的下一步变化");
            var exactCup=nextCup with{Cash=23,Reserve=0,Held=new[]{"金酒之杯","板藤","生逝"}};
            var even=ForestMarketHints.Quote("多生苔藓","自然物",1,exactCup);
            Market(even.Choice==ForestMarketHints.Verdict.Prefer&&!even.Terms.Contains("金酒档位"),"买后和下次移动都没跨档，保留原推荐");
        }
        {
            var control=Case(88);
            var beforeRoll=JsonSerializer.Serialize(control);
            string Trial(int? cash,int? fee,int reserve)=>ForestExchange.RefreshPage(control,fee,reserve,cash);
            Market(Trial(null,8,10).Contains("核余额")&&!Trial(null,8,10).Contains("刷新后"),"刷新后手 · 未读余额不取旧数");
            Market(!Trial(19,null,10).Contains("刷新后")&&!Trial(19,-1,10).Contains("刷新后")&&
                   !Trial(19,8,-1).Contains("刷新后"),"刷新后手 · 价格未知与非法输入先等核对");
            Market(Trial(19,8,10).Contains("刷新后 11 锭")&&Trial(19,8,10).Contains("合计最多可花 1 锭"),
                "刷新后手 · 花八锭后两锭目标仍买不起");
            Market(Trial(19,8,11).Contains("没有余钱")&&Trial(19,8,12).Contains("还差 1 锭"),
                "刷新后手 · 刚好保底和未达保底分开提示");
            Market(Trial(11,12,0).Contains("刷新还差 1 锭")&&Trial(0,0,0).Contains("没有余钱"),
                "刷新后手 · 第二架改价与零元区别");
            Market(beforeRoll==JsonSerializer.Serialize(control),"刷新后手 · 试算不记刷新");
            control.Bag.Add(Item("生逝"));
            Market(Trial(19,8,9).Contains("合计最多可花 1 锭")&&Trial(19,8,10).Contains("没有余钱")&&
                   Trial(19,8,11).Contains("生逝再扣 1 锭"),"刷新后手 · 先留下一步费用");
            control.Bag.RemoveAt(control.Bag.Count-1);
            control.Bag.Add(Item("金酒之杯"));
            Market(Trial(19,8,0).Contains("7 点攻速"),"刷新后手 · 按当页十九锭核金酒");
        }
        r=Case(32);var plain=JsonSerializer.Serialize(r);
        Market(ForestExchange.Refresh(r,8,0).Contains("刷新后 24 锭"),"按本次八锭报价");
        Market(ForestExchange.Refresh(r,null,0).Contains("填本次")&&
            ForestExchange.Refresh(r,0,0).Contains("刷新后 32 锭"),"报价缺失与免费区分");
        Market(ForestExchange.Refresh(r,33,0).Contains("还差 1 锭")&&plain==JsonSerializer.Serialize(r),"不预支卖价或改档");
        r=Case(52);
        Market(ForestExchange.Refresh(r,12,50).Contains("还差 10 锭"),"涨至十二锭不得穿五十预留");
        r=Case(40);
        Market(ForestExchange.Refresh(r,16,24).Contains("刷新后 24 锭"),"下次十六锭单算");
        r.Bag.Add(Item("生逝"));
        Market(ForestExchange.Refresh(r,16,24).Contains("生逝"),"不可预支到达后收入");
        r.Bag[1]=Item("金酒之杯");
        Market(ForestExchange.Refresh(r,16,0).Contains("28 点攻速"),"刷新跨四档");
        r=Case(54);r.Bag.Clear();
        r.Bag.AddRange(new[]{Item("回声玉米",28),Item("回声玉米",25),Item("回声玉米",10),
            Item("恋心草",34),Item("无缘果",24),Item("报废轮子",1),Item("报废轮子",1),
            Item("老妈妈的融雪",1),Item("紧急逃生座椅",1),Item("白模狗",1),Item("白模坎诺特",1),Item("气垫底座",1)});
        r.HudStats["零件容量"]="12/11";
        var current=ForestExchange.Prospects(r,null);
        Market(ForestExchange.Read(r).Free==-1&&ForestExchange.Valuation(r.Bag)==(128L,0)&&
            !r.Bag.Any(ForestExchange.Qualified),"超载十二件估价一百二十八不等于单件达标");
        Market(current.Contains("最高 34")&&current.Contains("恋心草 34 → 52")&&current.Contains("3 场战斗")&&current.Contains("多扣 1"),"三战跨线及漏怪代价");
        Market(current.Contains("无缘果 24 → 54")&&current.Contains("3 次进店")&&current.Contains("消耗刷新"),"三次有效进店与出售条件");
        Market(current.Contains("回声玉米 28 → 52")&&current.Contains("8 次新招")&&
            ForestExchange.Threshold(r.Bag[1]).Contains("9 次新招")&&ForestExchange.Threshold(r.Bag[2]).Contains("14 次新招"),"三株玉米按单件养成不合并");
        Market(ForestExchange.Threshold(Item("霜晶树",46)).Contains("非完美会损坏")&&
            ForestExchange.Threshold(Item("生逝",47)).Contains("每次另花 1"),"完美和移动代价各算");
        Market(ForestExchange.Threshold(Item("浪花",49)).Contains("增长待核")&&
            !ForestExchange.Qualified(Item("血橙",49))&&ForestExchange.Qualified(Item("血橙",50)),"随机变化不外推且五十含边界");
        Market(!ForestExchange.Qualified(Item("血橙",50) with{used=true})&&!ForestExchange.Qualified(Item("标准引擎",500))
            &&!ForestExchange.Qualified(Item("血橙",50) with{id="rogue_4_relic_book_1"}),"拒绝已耗加工品与错主题");
        r.Bag[3]=Item("恋心草",50) with{used=true};r.Bag[0]=Item("回声玉米");
        Market(ForestExchange.Valuation(r.Bag)==(66L,1)&&ForestExchange.Prospects(r,null).Contains("核对零件箱"),"只计未耗和已知估价，冲突复核");
        r.HudStats["零件容量"]="11/11";
        Market(ForestExchange.Prospects(r,null).Contains("1 件待估"),"缺估价不记零");
        r=Case(0);r.Bag[0]=Item("血橙",50);
        var terms=Quote(r,50,2,0,"白模坎诺特");
        Market(terms.After==48&&terms.Detail.Contains("先卖后买不补触发")&&terms.Detail.Contains("不能用卖价垫付"),"无现款不倒算先买后卖");
        r.GoldOverride=2;
        Market(Quote(r,50,2,0,"白模坎诺特").Detail.Contains("先买会超载"),"满箱有现款也须先想好去留");
        Market(ForestExchange.Prospects(r,null)==""&&ForestExchange.Prospects(r,"白模坎诺特").Contains("先取得"),"候选不充当已持有");
        r.Bag.Add(Item("白模坎诺特"));r.HudStats["零件容量"]="2/2";
        Market(Quote(r,1,1).Detail.Contains("单件估价达标")&&ForestExchange.Prospects(r,null).Contains("1 件达标"),"已持有按估价核门槛不按本次售价");
        r.Bag[0]=Item("血橙",49);
        Market(Quote(r,52,1).Detail.Contains("售价不能替代")&&!Quote(r,52,1).Detail.Contains("单件估价达标"),"高报价不冒充单件价值");
        r.Done=true;
        Market(ForestExchange.Prospects(r,null)==""&&!ForestExchange.Refresh(r,1,0).Contains("刷新后"),"结算后不借用旧余额");
        var full=new ForestMarketHints.Context(40,0,0,new[]{"报废轮子"},ForestMarketHints.Goal.Reveal,true,true,false);
        var atLimit=ForestMarketHints.Quote("标准引擎","加工品",2,full);
        Market(atLimit.Choice==ForestMarketHints.Verdict.Save&&atLimit.Why.Contains("超载一件")&&
            atLimit.Terms.Contains("相邻八格"),"满箱可整理，保守留钱并提示位移差异");
        Market(ForestMarketHints.Quote("标准引擎","加工品",2,full with{Free=-1}).Choice==ForestMarketHints.Verdict.Verify,"超载先核对");
        var reveal=new ForestExchange.Jump(-2,0,Bento.Strategy.Place.Scout);
        r=Case(40);r.Bag[0]=Item("报废轮子",1);r.Bag.Add(Item("白模狗",1));r.HudStats["零件容量"]="2/2";
        var missingReach=ForestExchange.Compare(r,0,1,"标准引擎",2,0,reveal);
        Market(missingReach.Advice==save&&missingReach.Detail.Contains("最后一件可用")&&
            missingReach.Detail.Contains("徒步不触发"),"勿为引擎放弃轮子通向羽瞰点的白模狗收益");
        r.Bag.Add(Item("报废轮子",1));r.HudStats["零件容量"]="3/3";
        Market(!ForestExchange.Compare(r,0,1,"标准引擎",2,0,reveal).Detail.Contains("最后一件可用"),"留另一件能跨两格的轮子");
        r.Bag[1]=r.Bag[1] with{used=true};r.HudStats["零件容量"]="2/3";
        Market(!ForestExchange.Compare(r,0,1,"标准引擎",2,0,reveal).Detail.Contains("白模狗"),"一次性白模狗已耗不预定二次收益");
        {
            var near=new ForestExchange.Jump(-1,0,Bento.Strategy.Place.Scout);
            Run BoxOf(params Goods[] parts){
                var x=Case(40);x.Bag.Clear();x.Bag.AddRange(parts);
                x.HudStats["零件容量"]=parts.Count(v=>!v.used)+"/12";
                return x;
            }
            var dog=Item("白模狗",1);var wheel=Item("报废轮子",1);var bird=Item("白模鸟",1);
            ForestExchange.Plan Swap(Run x,string product,ForestExchange.Jump at)=>
                ForestExchange.Compare(x,0,1,product,2,0,at);
            const string reward="可触发白模狗",motor="标准引擎";
            var conflict=wheel with{id=Item(motor,1).id};
            var badCopy=BoxOf(bird,dog,conflict);
            var mismatch=Swap(badCopy,motor,near);
            Market(mismatch.Advice==buy&&!mismatch.Why.Contains("箱内另有")&&mismatch.Detail.Contains(reward)
                &&mismatch.After==39,"加工品名称与编号冲突，不能压掉能补位的新引擎");
            Market(Swap(BoxOf(bird,dog,wheel),motor,near).Advice==hold&&
                Swap(BoxOf(bird,dog,wheel with{id=""}),motor,near).Advice==hold,
                "已核轮子和旧档仅名称均保留可用替代");
            Market(Swap(BoxOf(bird,dog,wheel with{used=true}),motor,near).Advice==buy&&
                !Swap(BoxOf(bird,conflict),"白模狗",near).Detail.Contains(reward),
                "失效轮子不作同程备选，错误编号不兑现换后收益");
            Market(ForestExchange.Portal(BoxOf(conflict)).Contains("未记可交")&&
                ForestExchange.Portal(BoxOf(conflict,wheel)).Contains("只有一件")&&
                Swap(badCopy,"白模狗",near).Detail.Contains("换后未记加工品"),
                "黑潭交件同样排除身份矛盾，已核的有效副本仍可交");
            var test=BoxOf(dog);
            var oldState=JsonSerializer.Serialize(test);
            var sold=Swap(test,motor,near);
            Market(sold.Advice==hold&&sold.After==39&&sold.Detail.Contains("卖掉最后一件白模狗")&&
                !sold.Detail.Contains(reward)&&JsonSerializer.Serialize(test)==oldState,"换位移不能再用已卖出的白模狗，试算不改箱");
            Market(Swap(BoxOf(dog,dog),motor,near).Detail.Contains(reward)&&
                !Swap(BoxOf(dog,dog with{used=true}),motor,near).Detail.Contains(reward),"只看留下的可用副本");
            Market(Swap(BoxOf(bird,wheel),"白模狗",reveal).Detail.Contains(reward)&&
                !Swap(BoxOf(wheel),"白模狗",reveal).Detail.Contains(reward),"买入后有轮子才可跨两格触发");
            Market(!Swap(BoxOf(bird,Item(motor,1)),"白模狗",reveal).Detail.Contains(reward)&&
                !Swap(BoxOf(bird,wheel with{used=true}),"白模狗",reveal).Detail.Contains(reward),"超出范围或轮子已耗，徒步不触发");
            var empty=BoxOf(bird,dog);empty.HudStats["行动力"]="0";
            Market(!Swap(empty,motor,near).Detail.Contains(reward)&&
                !Swap(BoxOf(bird,wheel),"白模狗",straight).Detail.Contains(reward),"零行动力与作战落点不承诺羽瞰点收益");
            var battle=new ForestExchange.Jump(-1,0,Bento.Strategy.Place.Fight);
            var birdSale=Swap(BoxOf(bird,dog),motor,battle);
            var keepBird=Swap(BoxOf(dog,bird),motor,battle);
            Market(birdSale.Advice==hold&&birdSale.Why.Contains("失去白模鸟")&&
                !birdSale.Detail.Contains(reward)&&!birdSale.Detail.Contains("可触发白模鸟"),
                "白模鸟 · 同价卖鸟去作战损失加成，狗不能替代");
            Market(keepBird.After==birdSale.After&&keepBird.Detail.Contains("可触发白模鸟")&&
                keepBird.Detail.Contains("本战攻速 +50，战后")&&!keepBird.Detail.Contains(reward),
                "白模鸟 · 装载加工品先有攻速，藏品要到战后才核");
            Market(!Swap(BoxOf(dog,bird with{used=true}),motor,battle).Detail.Contains("可触发白模鸟")&&
                !Swap(BoxOf(dog,bird),motor,new(-1,0,Bento.Strategy.Place.Fog)).Detail.Contains("可触发白模"),
                "白模鸟 · 已用或未明落点不算奖励");
            foreach(var target in new[]{Bento.Strategy.Place.Clear,Bento.Strategy.Place.Merchant,Bento.Strategy.Place.Wish,
                    Bento.Strategy.Place.Trade,Bento.Strategy.Place.Rest}){
                var stepTo=new ForestExchange.Jump(-1,0,target);
                Market(Swap(BoxOf(bird,dog),motor,stepTo).Detail.Contains(reward)&&
                    Swap(BoxOf(dog,bird),motor,stepTo).Why.Contains("失去白模狗"),"白模狗 · 按换后背包核对 "+target);
            }
            Market(Swap(BoxOf(bird,dog,dog),motor,near).Detail.Contains("换后记录 2 件，逐件核余次")&&
                !Swap(BoxOf(bird,dog,dog with{used=true}),motor,near).Detail.Contains("记录 2 件")&&
                Swap(BoxOf(dog,bird,bird),motor,battle).Detail.Contains("每件限一次"),"多份白模只列可核份数，每份分别核实");
        }
        Market(ForestExchange.Reach(Bento.Strategy.Gear.Wheels,new(-2,0,Bento.Strategy.Place.Scout))&&
            !ForestExchange.Reach(ForestExchange.GearOf("标准引擎"),new(-2,0,Bento.Strategy.Place.Scout)),"直线跨两格去羽瞰点仍需保留轮子");

    }
    static void CheckCampaignBudget(Action<bool,string> ok){
        Run First(int floor,int manual=0,int target=4){
            var run=new Run{Id=321,Floor=floor,GoldOverride=12,Difficulty=16};
            EndingRoute.Set(run,new[]{target});
            LunchCoach.Edit(run).ReserveGold=manual;
            return run;
        }
        ForestMarketHints.Result Price(Run r,int coin,int cost,int input=0)=>ForestMarketHints.ForRun(r,
            "坎诺特的触须","加工品",cost,new ForestMarketHints.Context(coin,input,8,Array.Empty<string>(),
                ForestMarketHints.Goal.Merchant,true,false,false));
        const ForestMarketHints.Verdict save=ForestMarketHints.Verdict.Save, good=ForestMarketHints.Verdict.Prefer;
        const ForestMarketHints.Verdict check=ForestMarketHints.Verdict.Verify;
        void Validate(bool condition,string text)=>ok(condition,"黄店随局预算 · "+text);
        var a=First(1);string before=JsonSerializer.Serialize(a);
        Validate(Price(a,12,3).Choice==save&&Price(a,12,3).Why.Contains("差 1")&&Price(a,12,3).Terms.Contains("救援"),"12 付 3 侵占救援");
        Validate(Price(a,12,2).Choice==good&&Price(a,12,2).Terms.Contains("10 锭"),"12 付 2 刚好");
        Validate(Price(First(2),12,3).Choice==save&&Price(First(3),12,3).Choice==good,"二层预留，过窗释放");
        Validate(Price(First(1,0,1),12,3).Choice==good,"原首领不扣救援");
        Validate(Price(a,12,1,12).Choice==save&&Price(First(1,12),12,1,0).Choice==save,"本次可多留，不会悄悄削减手填");
        Validate(Price(a,12,1,-1).Choice==check&&Price(a,12,1,int.MaxValue).Choice==check,"输入无效不报价");
        Validate(Price(a,12,0).Choice==good&&Price(a,9,0).Choice==ForestMarketHints.Verdict.Compare,"免费不花钱，资金未齐只比较");
        Validate(before==JsonSerializer.Serialize(a),"试算不入账");
        a.Bag.Add(new("谒日之祈","收藏品"));
        Validate(Price(a,12,3).Choice==good&&!Price(a,12,3).Terms.Contains("救援"),"救援信物已核，释放该笔");
        var b=First(5,4,2);
        b.Bag.Add(new("沙盘α","收藏品"));b.Bag.Add(new("怦然信标","收藏品"));
        EndingRoute.Set(b,new[]{2,3});
        Validate(LunchCoach.RouteChoice(b,LunchCoach.ChainAction.Quote)&&Price(b,62,9,4).Choice==good,"看到报价未选择不留定位费");
        Validate(LunchCoach.RouteChoice(b,LunchCoach.ChainAction.Pay)&&Price(b,62,9,4).Choice==save&&
            Price(b,62,8,4).Choice==good&&Price(b,62,9,4).Terms.Contains("定位"),"确认定位后 4 加 50");
        Validate(Price(b,62,6,7).Choice==save&&Price(b,62,5,7).Choice==good,"本次试留 7 另加 50，不双扣");
        b.Bag.Add(new("沙盘β","收藏品"));
        Validate(Price(b,62,9,4).Choice==good&&Price(b,62,59,0).Choice==save,"双盘仅释放定位预留");
        Validate(LunchCoach.RouteChoice(b,LunchCoach.ChainAction.Lock)&&Price(b,62,1).Choice==check,"锁战时不再给购买优先级");
        int scenarios=0,errors=0;
        foreach(int floor in new[]{1,2,3,4,5,6})foreach(bool done in new[]{false,true})foreach(int manual in new[]{0,4,10,14}){
            var r=First(floor,manual);
            if(done)r.Bag.Add(new("谒日之祈","收藏品"));
            foreach(int extra in new[]{0,1,10,11,18})foreach(int cash in new[]{0,1,9,10,12,19,20,35})
            foreach(int quote in new[]{1,2,3,9,10,15,19}){
                bool enough=cash-quote>=manual&&cash-quote>=extra&&(floor>2||done||cash-quote>=10);
                if(Price(r,cash,quote,extra).Choice!=(enough?good:save))errors++;
                scenarios++;
            }
        }
        Validate(scenarios==13440&&errors==0,"独立余额与前置穷举 · 13440");
    }

    static void CheckFightShop(Action<bool,string> ok){
        Goods Part(string name){
            var item=Catalog.Items.Single(x=>x.name==name&&x.type=="零件");
            return new(name,item.type,id:item.id);
        }
        var snow=Part("老妈妈的融雪");var tendril=Part("坎诺特的触须");
        const ForestMarketHints.Verdict prefer=ForestMarketHints.Verdict.Prefer,
            compare=ForestMarketHints.Verdict.Compare,save=ForestMarketHints.Verdict.Save;
        foreach(string name in new[]{"标准引擎","气垫底座"}){
            ForestMarketHints.Verdict Test(Goods g,Goods? other=null,int cash=20,bool reach=true){
                var r=new Run{Floor=3,GoldOverride=cash};
                LunchCoach.Edit(r).ReserveGold=6;
                r.Bag.Add(g);if(other!=null)r.Bag.Add(other);
                var parts=r.Bag.Where(x=>!x.used).ToArray();
                var s=new ForestMarketHints.Context(cash,6,8-parts.Length,parts.Select(x=>x.name).ToArray(),
                    ForestMarketHints.Goal.Fight,reach,parts.Any(x=>BagType(x)=="加工品"),false);
                string before=JsonSerializer.Serialize(r);
                var result=ForestMarketHints.ForRun(r,name,"加工品",14,s);
                ok(before==JsonSerializer.Serialize(r),"黄店作战试算不入账 · "+name);
                return result.Choice;
            }
            ok(Test(snow)==prefer&&Test(tendril)==prefer&&Test(snow,tendril)==prefer,
                "黄店 · 非作战加工品不能替代 "+name);
            ok(Test(snow,Part("鸣笛"))==compare&&Test(snow,Part(name))==compare&&
                Test(snow,Part("鸣笛") with{used=true})==prefer,"黄店 · 核对可用与已耗尽 · "+name);
            ok(Test(snow with{id=""})==compare&&Test(snow,snow with{id="unknown"})==compare&&
                Test(snow with{id=tendril.id})==compare,"黄店 · 未知和冲突不提级 · "+name);
            ok(Test(snow,cash:19)==save&&Test(snow,reach:false)==compare,
                "黄店 · 仍保留资金与可达限制 · "+name);
            var orange=Part("血橙");var bird=Part("白模鸟");
            ok(Test(snow,orange)==prefer&&Test(orange,tendril)==prefer&&
                Test(snow,bird)==prefer&&Test(bird,tendril)==prefer,
                "黄店 · 自然物和概念体不能代替作战位移 · "+name);
            ok(Test(snow,orange with{id=""})==compare&&Test(snow,orange with{id=bird.id})==compare&&
                Test(tendril,bird with{id="unknown"})==compare,
                "黄店 · 伴随件身份不明或互换时不优先 · "+name);
            ok(Test(snow,orange,19)==save&&Test(snow,bird,reach:false)==compare&&
                Test(tendril,Part("生逝"))==save,
                "黄店 · 混合零件仍核作战距离、预留和生逝 · "+name);
        }
    }

    static void CheckMarketBoundaries(Action<bool,string> ok){
        var parts=Catalog.Items.Where(z=>z.type=="零件").ToArray();
        ok(parts.Length==44&&parts.Select(x=>x.name).Distinct().Count()==44,"完整报价目录 · 44 件");
        var ready=new ForestMarketHints.Context(12,3,8,Array.Empty<string>(),ForestMarketHints.Goal.Merchant,true,true,true);
        // Same shelf price, varying actual fee, protected cash and next-move drain.
        var readyToMove=ready with{HasEngine=false,Next=ForestMarketHints.Goal.Fight};
        int opportunities=0,problems=0;
        foreach(int money in Enumerable.Range(0,31))
        foreach(int cost in new[]{0,2,4,6,8,12})
        foreach(int fee in new[]{-1,0,1,4,8,12,16,20})
        foreach(int protect in new[]{0,3,10})
        foreach(int due in new[]{0,1,2}){
            var context=readyToMove with{Cash=money,Reserve=protect,RefreshFee=fee,
                Held=Enumerable.Repeat("生逝",due).ToArray()};
            var baseline=ForestMarketHints.Quote("标准引擎","加工品",cost,context with{RefreshFee=null});
            var now=ForestMarketHints.Quote("标准引擎","加工品",cost,context);
            bool canBuy=cost>0&&money>=cost+protect+due;
            bool safeFee=fee>0&&money>=fee+protect+due;
            int gap=cost+fee+protect+due-money;
            bool should=canBuy&&safeFee&&gap>0;
            if(baseline.Choice!=now.Choice||baseline.Why!=now.Why||
               should!=now.Terms.Contains("同价货还差")||
               (should&&!now.Terms.Contains($"可动用 {cost-gap} 锭，同价货还差 {gap} 锭")))problems++;
            opportunities++;
        }
        ok(problems==0&&opportunities==13392,"黄商店 · 13392 次预留、购买、移动扣费与换货报价复算");
        var entry=readyToMove with{Cash=12,RefreshFee=12,Reserve=0};
        ForestMarketHints.Result CompareBudget(ForestMarketHints.Context context)=>
            ForestMarketHints.Quote("标准引擎","加工品",4,context);
        foreach(var uncertain in new[]{entry with{Cash=null},entry with{Reachable=false},
            entry with{Next=ForestMarketHints.Goal.Unknown},entry with{Free=1},entry with{Free=null},
            entry with{IsCurrent=false},entry with{HasEngine=true},entry with{RefreshFee=null},
            entry with{RefreshFee=0},entry with{Held=new[]{"空床"},Free=4},
            entry with{Held=new[]{"金酒之杯"}},entry with{RefreshFee=100000}})
            ok(!CompareBudget(uncertain).Terms.Contains("同价货还差"),"黄商店 · 不用未核价格和路线催买");
        var doubled=CompareBudget(entry with{Held=new[]{"标准引擎","标准引擎"},HasEngine=true});
        ok(doubled.Choice==ForestMarketHints.Verdict.Compare&&doubled.Why.Contains("已记 2 件")&&
            !doubled.Terms.Contains("同价货还差"),"黄商店 · 同名引擎按件核余次，不默认每件满三次");
        int n=0;
        foreach(var item in parts){
            string kind=item.desc.Split('·')[0].Trim();
            var test=ready;
            ForestMarketHints.Verdict Decide(int? cost)=>ForestMarketHints.Quote(item.name,kind,cost,test).Choice;
            ok(Decide(null)==ForestMarketHints.Verdict.Verify&&Decide(-1)==ForestMarketHints.Verdict.Verify,"无实价不推荐 · "+item.name);n+=2;
            foreach(var invalid in new[]{ready with{Cash=null},ready with{Reserve=-1},ready with{Free=null},ready with{IsCurrent=false}}){
                test=invalid;
                ok(Decide(0)==ForestMarketHints.Verdict.Verify,"非本局或余额、预留、容量待核 · "+item.name);n++;
            }
            foreach(var goal in Enum.GetValues<ForestMarketHints.Goal>()){
                test=ready with{Next=goal};
                ok(Decide(10)==ForestMarketHints.Verdict.Save&&Decide(13)==ForestMarketHints.Verdict.Save,"不能动用预留或预支卖出收入 · "+item.name+" · "+goal);n+=2;
                test=ready with{Next=goal,Free=0};
                ok(Decide(0)==ForestMarketHints.Verdict.Save,"免费仍需容量 · "+item.name+" · "+goal);n++;
            }
        }
        ok(n==1584,"独立预算与容量边界 · "+n);
        foreach(var x in parts.Where(s=>ForestMarketHints.NotSold(s.name))){
            var result=ForestMarketHints.Quote(x.name,x.desc.Split('·')[0].Trim(),0,ready);
            ok(result.Choice==ForestMarketHints.Verdict.Verify&&result.Why.Contains("非卖"),"非卖品不可报零元购买 · "+x.name);
        }
        ok(parts.Count(s=>!ForestMarketHints.NotSold(s.name))==35,"零件箱保留 44 项，常规购物排除 9 项");
        var snow=ready with{Hope=6,KeepHope=1,AfterPrice=7};
        ForestMarketHints.Result Melt(ForestMarketHints.Context c,int cost=3)=>ForestMarketHints.Quote("老妈妈的融雪","加工品",cost,c);
        var first=Melt(snow);
        ok(first.Choice==ForestMarketHints.Verdict.Prefer&&first.Why.Contains("先移动、后开券")&&first.Terms.Contains("落地后预计 8"),"融雪 · 保留后差二可补齐，但未移动不可花");
        ok(Melt(snow with{Hope=5}).Choice==ForestMarketHints.Verdict.Compare&&Melt(snow with{Hope=5}).Why.Contains("还差 1"),"融雪 · 差三仍不能招");
        ok(Melt(snow with{Next=ForestMarketHints.Goal.Fight}).Choice==ForestMarketHints.Verdict.Save,"融雪 · 不能直接进作战");
        ok(Melt(snow with{Hope=8}).Choice==ForestMarketHints.Verdict.Compare,"融雪 · 已够这张券");
        foreach(var x in new[]{snow with{Hope=null},snow with{KeepHope=-1},snow with{AfterPrice=null},snow with{AfterPrice=-1},
              snow with{Reachable=false},snow with{Held=new[]{"老妈妈的融雪"}},snow with{Free=1},
              snow with{Held=new[]{"金酒之杯"}},snow with{Held=new[]{"空床"},Free=4}})
            ok(Melt(x).Choice!=ForestMarketHints.Verdict.Prefer,"融雪 · 未核先后、次数或损失时不抬高优先级");
        ok(Melt(snow,10).Choice==ForestMarketHints.Verdict.Save,"融雪 · 不能动定位和结局的锭");
        ForestMarketHints.Result Buy(ForestMarketHints.Context c,int cost)=>ForestMarketHints.Quote("坎诺特的触须","加工品",cost,c);
        ok(Buy(ready,3).Choice==ForestMarketHints.Verdict.Prefer&&Buy(ready with{Reachable=false},3).Choice!=ForestMarketHints.Verdict.Prefer,
           "只有核实能到行商才优先");
        var liability=ready with{Held=new[]{"生逝","生逝"}};
        ok(Buy(liability,8).Choice==ForestMarketHints.Verdict.Save&&Buy(liability,7).Choice==ForestMarketHints.Verdict.Prefer,"生逝 · 买后余四不能保三并承担两份，余五才可");
        ok(Buy(liability with{Held=new[]{"生逝","金酒之杯"}},2).Choice==ForestMarketHints.Verdict.Compare,"行动扣锭也可能使金酒掉档");
        ok(ForestMarketHints.Quote("生逝","自然物",5,liability).Why.Contains("1 次"),"生逝 · 12 锭买 5 留 3，余 4 只够三份移动一次");
        ok(ForestMarketHints.Quote("生逝","自然物",2,liability).Why.Contains("2 次"),"生逝 · 12 锭买 2 留 3，余 7 只够三份移动两次");
        ok(ForestMarketHints.Quote("生逝","自然物",4,liability).Why.Contains("1 次")&&
           ForestMarketHints.Quote("生逝","自然物",3,liability).Why.Contains("2 次"),"生逝 · 从五锭余量到六锭才能承担两次");
        ok(ForestMarketHints.SourceHint("无缘果").Contains("诡意行商")&&ForestMarketHints.SourceHint("无缘果").Contains("剩余刷新"),"无缘果卖出刷新有商店和次数限制");
        ok(ForestMarketHints.Quote("多生苔藓","自然物",1,ready with{Held=new[]{"板藤"},Next=ForestMarketHints.Goal.Grow}).Choice==ForestMarketHints.Verdict.Prefer,"非卖品已持有效果仍能联动");
        var cup=ready with{Held=new[]{"金酒之杯"}};
        ok(Buy(cup,2).Choice==ForestMarketHints.Verdict.Prefer&&Buy(cup,3).Choice==ForestMarketHints.Verdict.Compare&&
            Buy(cup,3).Terms.Contains("7 点攻速"),"同一件 12 锭买 2 与买 3 的金酒档位不同");
        var bed=ready with{Held=new[]{"空床"}};
        ok(Buy(bed with{Free=5},3).Choice==ForestMarketHints.Verdict.Prefer&&Buy(bed with{Free=4},3).Choice==ForestMarketHints.Verdict.Compare,
           "空床 · 剩四格与只剩三格分开");
        var broken=Buy(ready with{Held=new[]{"祭日之契","复得之轮","果腹"}},3);
        ok(broken.Terms.Contains("损毁")&&!broken.Terms.Contains("复得之轮")&&!broken.Terms.Contains("果腹"),"损毁不能当作耗尽或最后一次");
        ok(ForestMarketHints.Quote("多生苔藓","自然物",0,ready with{Free=3}).Choice==ForestMarketHints.Verdict.Save,"免费多生苔藓仍需四格");
        ok(ForestMarketHints.Quote("生逝","自然物",9,ready).Choice==ForestMarketHints.Verdict.Save,"生逝移动的支出不能侵占预留");
    }
}
