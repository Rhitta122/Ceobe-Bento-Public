using static Tide.V2;
namespace Tide;

public sealed partial class Shell {
    // Everything below belongs to one view of one shelf. Neither visiting the
    // page nor changing its controls mutates the Run, equipment or wallet.
    UIElement ReviewMechanic(MarketFrame active,MechanicSheet sheet,Func<bool> valid,Action close){
        var run=active.Owner;
        var prompt=sheet.Mode==MechanicMode.ConfirmRefresh?sheet.Roll:null;
        var top=Pair(T("黄商店   /   "+(active.Paused?"上次货架":active.File?"截图试算":prompt!=null?"刷新前核账":"零件比价"),19,Ink,true),
            Named(Pill("返回藏品",close,false,true,30),"返回黄商店前页"));
        var list=V();
        var body=Boxed(Area(V(top,Rule(9)),Scroll(list)),"#FC101B22",0,18);
        var stamp=active.Seen.ToString("HH:mm:ss")+"    ·    ";
        void Add(UIElement el)=>list.Children.Add(el);
        var state=WrapText("",15,Mint);state.Uid="黄商店读数";
        Add(state);Add(Gap(9));
        string prices=string.Join("    /    ",sheet.Offers.Select(o=>o.Name+" "+o.Ask+" 锭"));
        if(active.Paused||prompt==null&&sheet.Mode!=MechanicMode.Buy){
            state.Text=stamp+(active.Paused?"已暂停，回到游戏后重新读取。":sheet.Caption);
            if(active.Paused&&sheet.Mode==MechanicMode.Buy&&prices!="")Add(WrapText("上次所见    "+prices,14,Sub));
            Add(WrapText(sheet.Mode==MechanicMode.ConfirmRefresh&&!active.Paused?
                "等刷新确认框稳定后再读。看不全时可返回购买页，手填余额和刷新费。":
                "请打开购买页，让货架完整显示。确认框消失后再看新余额和标价。",14,Sub));
            return body;
        }
        int goal=0,reachable=-1,revision=0;
        string[] goals={"下一步待定","作战","其他非作战","行商","得偿所愿","失与得","羽瞰点","安全的角落","卖出自然物","继续收零件"};
        int? initial=prompt?.Cash??active.Panel.Money;
        var amount=Input(initial?.ToString()??"","只填当前随身锭数。改动后请再次核对本页。");
        amount.Uid="黄店当页余额";amount.MaxLength=4;amount.Width=72;
        var roll=Input((prompt?.Fee??sheet.Refresh)?.ToString()??"","只填当前刷新实价。没看清或次数已用完请留空。改动后要重新核对。");
        roll.Uid="黄店当页刷新费";roll.MaxLength=4;roll.Width=62;
        var goalHost=new Border();var actionHost=new Border();var result=new Border();
        var status=WrapText("",13,Sub);status.Uid="黄店试算说明";
        bool checkedPage=false;
        bool automatic=(prompt!=null?active.RollStable:sheet.Offers.Length>0&&active.PartsStable)&&!active.File&&initial.HasValue;
        var observedMap=run.Map;
        var location=observedMap==null?"":LunchCoach.Current(observedMap);
        Goods[] Equipped()=>run.Bag.Where(g=>!g.used&&g.type is "零件" or "收藏品").ToArray();
        var observedBag=Equipped();
        var originalCapacity=ForestExchange.Read(run).Free;
        var originalCash=LunchCoach.Gold(run);
        if(prompt!=null){
            var times=WrapText(prompt.Times==1?"本店最后 1 次刷新。仅试算，不扣款。":$"本店还可刷新 {prompt.Times} 次。仅试算本次，不记扣款。",15,Ink);
            times.Uid="黄店刷新机会";Add(times);
        }else Add(WrapText(sheet.Offers.Length==0?"未核到在售零件。请对照本次刷新费和余额，不能据此判断已售罄。":"逐件比较，每件都从同一余额算起。漏读的格子请在「零件箱 → 黄商店」手填。",13,Sub));
        Add(Gap(10));Add(H(T("随身锭   ",14,Ink,true),amount,T("    刷新费   ",14,Ink,true),roll,T(prompt==null?"     下一步   ":""),goalHost,T("    "),actionHost));
        Add(Gap(6));Add(status);Add(Gap(9));Add(result);
        void Draw(){
            if(!valid())return;
            int mine=++revision;
            bool Live()=>mine==revision&&valid();
            var stack=V();result.Child=stack;
            var bag=run.Bag.Where(g=>!g.used&&g.type is "零件" or "收藏品").Select(g=>g.name).ToArray();
            var parts=run.Bag.Where(g=>g.type=="零件"&&!g.used).ToArray();
            var free=ForestExchange.Read(run).Free;
            int? cash=amount.Text.Length is >0 and <=4&&amount.Text.All(c=>c is >='0' and <='9')&&
                int.TryParse(amount.Text,out int n)?n:null;
            int? refresh=roll.Text.Length is >0 and <=4&&roll.Text.All(c=>c is >='0' and <='9')&&
                int.TryParse(roll.Text,out int cost)?cost:null;
            bool ready=cash.HasValue&&(automatic||checkedPage);
            bool expired=!ReferenceEquals(observedMap,run.Map)||!observedBag.SequenceEqual(Equipped())||
                originalCapacity!=free||originalCash!=LunchCoach.Gold(run)||
                observedMap!=null&&location!=LunchCoach.Current(observedMap);
            void PickGoal(int i){
                if(!Live()||i<0||i>=goals.Length)return;
                if(goal!=i){goal=i;reachable=-1;}
                Draw();
            }
            var choose=Pick(goals[goal],goals,PickGoal,146);choose.Uid="黄店下一步";
            if(testing&&example)choose.Tag=(Action<int>)PickGoal;
            if(prompt==null)goalHost.Child=choose;
            var check=Named(Pill(ready?"撤回试算":"核过本页",()=>{
                if(!Live()||expired)return;
                automatic=false;checkedPage=!ready&&cash.HasValue;reachable=-1;Draw();
            },!ready,true,32),"黄店确认当前页");
            check.IsEnabled=cash.HasValue&&!expired;
            actionHost.Child=check;
            if(expired){
                state.Text=stamp+"本局信息已变，请重新读取。";status.Text="已撤回本页试算。";return;
            }
            int keep=LunchCoach.Read(run).ReserveGold;
            int reserve=ForestMarketHints.TrialFloor(run,keep);
            bool engine=parts.Any(x=>BagType(x)=="加工品"),natural=parts.Any(ForestExchange.Qualified);
            state.Text=stamp+(ready?(automatic?"连续两次读数一致":"已手动核对本页"):
                cash==null?"余额待核，请填当前随身锭":active.File?"截图待核，请核对本页":"等下一次读数，或手动核对本页");
            status.Text=(prompt==null?"读到 "+sheet.Offers.Length+" 件    ·    刷新 ":"本次刷新 ")+(refresh is int fee?fee+" 锭":"待核")+
                "    ·    预留 "+(reserve>=0?reserve+" 锭":"待核")+"    ·    "+(free<0?$"超载 {-free} 件":"空格 "+(free?.ToString()??"待核"))+
                "    ·    "+(active.File?"截图结合当前本局试算":prompt!=null?"按弹窗试算":"只看在售标价")+"，不记成交。";
            {
                string explanation=refresh is not int price?
                    "刷新费待核。请看购买页按钮旁的扣款，次数已用完或金额不清就留空。":
                    ready?ForestExchange.RefreshPage(run,price,keep,cash):
                    "先核本页余额和刷新实价，再看能留多少。请在游戏内核对剩余次数。";
                var budget=WrapText(explanation,14,ready&&refresh.HasValue?Ink:Sub,new Thickness(0,0,0,9));
                budget.Uid="黄店刷新后手";stack.Children.Add(budget);
            }
            if(prompt!=null){
                stack.Children.Add(WrapText("请在游戏内核对后决定是否刷新。取消、换货或余额变化后，重新读取购买页。",13,Sub));
                return;
            }
            var next=(ForestMarketHints.Goal)goal;
            var carriers=ForestMarketHints.Carriers(run,next);
            var entries=new List<(int Rank,int Cell,UIElement Row)>();
            foreach(var item in sheet.Offers){
                var part=Catalog.Items.FirstOrDefault(x=>x.type=="零件"&&x.name==item.Name);
                if(part==null||ForestMarketHints.NotSold(part.name)||item.Ask is not (>0 and <100))continue;
                string kind=part.desc.Split('·')[0].Trim();
                var q=ready?ForestMarketHints.ForRun(run,part.name,kind,item.Ask,
                    new ForestMarketHints.Context(cash,keep,free,bag,(ForestMarketHints.Goal)goal,reachable==item.Cell,
                        engine,natural,LunchCoach.Black&&!run.Done){
                        // The original reading only seeds the editor. Clearing the field
                        // explicitly withdraws the quote, even after reconfirmation.
                        RefreshFee=refresh,Hope=LunchCoach.Hope(run),KeepHope=LunchCoach.Read(run).ReserveHope
                    }):null;
                var (rank,label,color)=q?.Choice switch {
                    ForestMarketHints.Verdict.Prefer=>(0,"优先考虑",Mint),
                    ForestMarketHints.Verdict.Compare=>(1,"比较后再买",Ink),
                    ForestMarketHints.Verdict.Save=>(2,"先留钱",Amber),
                    _=>(3,"待核对",Sub)
                };
                var heading=T(part.name+"    "+item.Ask+" 锭      "+label,16,color,true);
                heading.Uid="黄店建议"+item.Cell;
                UIElement row=heading;
                bool confirmable=kind=="加工品"&&goal is >0 and <8||
                    kind=="概念体"&&carriers.Length>0&&ForestMarketHints.Fits(item.Name,next);
                if(ready&&confirmable&&q?.Choice!=ForestMarketHints.Verdict.Verify){
                    bool marked=reachable==item.Cell;
                    var button=Named(Pill(marked?"已核实可达":"核实可达",()=>{
                        if(!Live())return;
                        reachable=marked?-1:item.Cell;Draw();
                    },marked,true,29),"黄店核实可达"+item.Cell,"仅对这一件生效。请先确认目标、距离、余次和行动力。");
                    row=Pair(heading,button);
                }
                var pane=V(row);
                if(q!=null){
                    string growth=ForestExchange.OnPurchase(run,part.name,item.Ask,keep,cash);
                    string detail=(q.Why+" "+q.Terms).Trim();
                    if(growth.Length>0)detail+="\n"+growth;
                    var note=WrapText(detail,14,Sub,new Thickness(0,4,0,0));
                    note.Uid="黄店理由"+item.Cell;pane.Children.Add(note);
                }
                entries.Add((rank,item.Cell,Boxed(pane,"#E810202C",0,11,new Thickness(0,0,0,5))));
            }
            foreach(var entry in entries.OrderBy(x=>x.Rank).ThenBy(x=>x.Cell))stack.Children.Add(entry.Row);
        }
        void Edited(object sender,TextChangedEventArgs e){automatic=false;checkedPage=false;reachable=-1;Draw();}
        amount.TextChanged+=Edited;roll.TextChanged+=Edited;
        Draw();return body;
    }
}
