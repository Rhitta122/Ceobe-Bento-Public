using System.Windows.Automation;
using Bento.Strategy;
using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;
using Decision=Tide.LunchCoach.ChainAction;
using Budget=Bento.Strategy.ChainBudget;
using Price=Bento.Strategy.ChainBudget.Cost;
namespace Tide;

public sealed partial class Shell
{
    ChainSheet blackDesk=new(),blackHud=new();
    void ForgetCampaign(){blackDesk=new();blackHud=new();}
    string TrialKey()=>ChainSheet.Stamp(run,"");
    string TrialVoucher()=>string.Join("/",run.CoachTicket,lunchQuote,lunchKind,lunchSeats);
    UIElement LockedShopping(bool game){
        var head=LunchHeading("FIELD LOCK    /    保护证据","已入战，本战停止补买",
            "本场先拦洛伦茨，预留另一处接敌位置。请在源阶方激活前部署治疗。");
        return Boxed(V(head,WrapText("已按你的记录暂停购物、临雇、换路和派遣建议。便当不会替你操作游戏。",14,Skin.Dim,M(0,3,0,14)),
            H(LunchButton("看本战打法",()=>LunchTurn(game,2),true),LunchButton("核对锁战记录",()=>LunchTurn(game,7),false,"连打 · 核对锁战"))),Skin.Paper,0,19);
    }

    UIElement BlackCampaign(bool game)
    {
        var origin=run;var clue=Meal.Chain(run);var stamp=TrialKey();
        ChainSheet sheet=game?blackHud:blackDesk;
        bool stale=sheet.Token!=""&&sheet.Token!=stamp;
        if(sheet.Token!=stamp){
            int where=sheet.Page;
            sheet=new(){Token=stamp,Page=stale&&clue.Locked?0:where};
            if(game)blackHud=sheet;else blackDesk=sheet;
        }
        bool simpleBranch=clue.MainOnly||clue.Fourth;
        if(simpleBranch&&sheet.Page is 1 or 2 or 4)sheet.Page=0;
        string voucher=TrialVoucher();
        bool refreshed=sheet.Voucher!=""&&sheet.Voucher!=voucher;
        if(sheet.Voucher!=voucher){
            sheet.Voucher=voucher;
            sheet.Patches.RemoveAll(p=>p.Branch==0&&(!BG.Members(run).Contains(p.Name)||Meal.OnTeam(run,p.Name)));
            sheet.Incoming=sheet.Remove="";sheet.Slot=-1;sheet.Retain=false;sheet.Deferred=false;
        }
        long generation=++sheet.Generation;
        bool Current()=>!closed&&lunchTab==7&&origin==run&&Meal.Black&&sheet==(game?blackHud:blackDesk)&&
            generation==sheet.Generation&&stamp==TrialKey()&&voucher==TrialVoucher();
        bool CanAct()=>Current()&&!run.Done&&storyTrial==null;
        bool editable=!run.Done&&storyTrial==null;
        var left=V();var right=V();var pages=new WrapPanel();
        ScrollViewer scroll=Scroll(left);ScrollViewer results=Scroll(right);
        var entries=ChainSheet.Choices(run,lunchQuote,lunchKind,lunchSeats);
        var report=sheet.Forecast(run,entries);
        TextBlock hint=WrapText("",13,Skin.Second,M(0,3,0,0));
        void Draw(bool top=false){
            sheet.Offset=top?0:scroll.VerticalOffset;
            LunchRefresh(game);
        }
        void Go(int id){sheet.Page=id;Draw(true);}
        Button Key(string label,string id,Action doIt,bool on=false,bool enabled=true){
            var key=LunchButton(label,()=>{if(Current())doIt();},on,"连打 · "+id);
            key.IsEnabled=enabled;return key;
        }
        void Note(System.Windows.Controls.Panel host,string text,bool caution=false){
            host.Children.Add(WrapText(text,13,caution?Skin.Second:Skin.Dim,M(0,2,4,6)));
        }
        void Title(System.Windows.Controls.Panel host,string english,string title){
            host.Children.Add(T(english,11,Skin.Accent,true,M(0,1,0,3)));
            host.Children.Add(T(title,18,Skin.Light,true,M(0,0,0,7)));
        }
        void Section(System.Windows.Controls.Panel host,string text){
            host.Children.Add(Rule(9));host.Children.Add(T(text,14,Skin.Accent,true,M(0,0,0,6)));
        }
        void Info(System.Windows.Controls.Panel panel,string key,string message,bool accent=false)=>panel.Children.Add(LunchLine(key,message,accent));
        Action<string>? refreshQuote=null;
        void InvalidateEntry(string key){
            if(key.StartsWith("主线"))sheet.Ways[0]=null;
            if(key.StartsWith("备线"))sheet.Ways[1]=null;
            if(key=="保留")sheet.ReserveAP=null;
            if(sheet.Page==3)sheet.Receipt=false;
            sheet.Policy.ResetPrice(key);
            refreshQuote?.Invoke(key);
            hint.Text="填写后请确认这一项。";
            results.Content=V(T("等待核对",18,Skin.Accent,true),WrapText("输入已变化。请在左边重新确认，再比较结果。",13,Skin.Dim,M(0,9)));
        }
        UIElement Inputs(params (string key,string caption,int max)[] specs){
            var line=new WrapPanel();
            foreach(var (key,caption,max) in specs){
                string tag="连打 · 输入 "+key;var box=Input(sheet.Read(key),caption);
                box.Width=84;box.MaxLength=4;box.IsReadOnly=game||!editable;
                AutomationProperties.SetName(box,tag);
                box.TextChanged+=(_,_)=>{if(CanAct()){
                    sheet.Text[key]=box.Text;InvalidateEntry(key);
                }};
                UIElement field=box;
                if(game){
                    var choose=Pick(box.Text==""?"待核":box.Text,new[]{"待核"}.Concat(Enumerable.Range(0,Math.Min(121,max+1)).Select(i=>i.ToString())),i=>{
                        if(CanAct()){sheet.Text[key]=i==0?"":(i-1).ToString();InvalidateEntry(key);Draw();}
                    },86);choose.IsEnabled=editable;field=choose;
                }
                line.Children.Add(MarginOf(V(T(caption,12,Skin.Dim,false,M(0,0,0,3)),field),M(0,0,7,7)));
            }
            return line;
        }
        int? Num(string name,int max=9999)=>ChainSheet.Number(sheet.Read(name),max);
        Price? Exact(string name)=>Price.Read(Num(name+"锭"),Num(name+"希望",999),Num(name+"行动",99));
        void Record(Decision what){
            if(!CanAct())return;
            LunchSave(game,r=>Meal.RouteChoice(r,what));
        }
        void PickTab(int page,string label){pages.Children.Add(Key(label,"页"+page,()=>Go(page),sheet.Page==page));}
        PickTab(0,"结局准备");
        if(!simpleBranch){PickTab(1,"两战编队");PickTab(2,"补位预算");PickTab(4,"抓位取舍");}
        PickTab(3,"核对交易");
        void CluePage(){
            Title(left,clue.MainOnly?"BLACKFLOW    /    01"+(clue.FirstFour?" + 04":clue.Third?" + 03":""):
                clue.Fourth?"BLACKFLOW    /    02 + 04":"BLACKFLOW    /    02 + 03",clue.MainOnly?"原首领与后续准备":"五层找箱，六层迎战");
            var bar=new WrapPanel();
            bar.Children.Add(Key("选择结局","选结局",()=>OpenEndings(0,game),!clue.Pair));
            bar.Children.Add(Key("核对资源","资源",()=>LunchTurn(game,3)));
            bar.Children.Add(FormationKey(game));left.Children.Add(bar);
            var two=!clue.Second?"未选择":clue.Discs==0?"等沙盘":clue.Discs==2?"双盘 · 看标记":clue.Alpha?"沙盘 α":"沙盘 β";
            var three=!clue.Third?"未选择":clue.Conflict?"路线冲突":clue.Beacon?"已持信标":clue.Sent?"已派出 · 待回队":"待派遣";
            if(clue.MainOnly)Info(left,"01   强制重启","原首领",true);
            else Info(left,"02   维度重构",two,clue.Second);
            if(clue.HasFourth)Info(left,"04   旧日重燃",clue.Conflict?"路线冲突":Meal.Carry(run,"祭日之契")?"已持契":"核对契约",true);
            else Info(left,"03   纠缠，调和",three,clue.Third);
            foreach(string n in clue.Guide(Meal.PursuitHere(run,run.Map)))Note(left,n,clue.Conflict||n.Contains("保护证据")||n.Contains("不预支"));
            if(clue.Locked){
                left.Children.Add(Key("撤回锁战记录","锁战",()=>Record(Decision.Lock),false,editable));
                Note(left,"只用于纠正记录，不会让游戏退出战斗。");
                return;
            }
            if(clue.CanLocate&&clue.Floor==5&&clue.Discs>0){
                Section(left,"命运所指   /   手动核对");
                var group=new WrapPanel();
                if(clue.OfferAllowed){
                    group.Children.Add(Key(clue.Price==50?"撤回报价":"好奇心与死 · 已见 50 锭","报价",()=>Record(Decision.Quote),clue.Price==50,editable));
                    if(clue.Price==50)group.Children.Add(Key(clue.Fee>0?"取消额外预留":"选择付费定位","定位",()=>Record(Decision.Pay),clue.Fee>0,editable));
                }
                if(clue.Discs==1&&EndingRoute.Recorded(run,"2.1")<0)
                    group.Children.Add(Key(clue.Marked?"撤回标记":"已确认标记","标记",()=>Record(Decision.Mark),clue.Marked,editable));
                left.Children.Add(group);
                if(clue.Discs==1)Note(left,"确认标记会释放定位费。若发生支付，重新核对实际余额。");
            }
            if(clue.Third&&(!clue.Other||clue.First)&&!clue.Conflict)left.Children.Add(Key(clue.Untuned?"已选无削弱":"按无削弱准备","削弱",()=>Record(Decision.NoTuning),clue.Untuned,editable));
        }
        void FocusPage(){
            Title(right,"RESOURCE    /    本层","第 "+run.Floor+" 层     "+(clue.Locked?"战斗锁定":"资源与准备"));
            var wallet=Meal.Purse(run);
            Info(right,"随身锭",wallet.Status,true);
            Info(right,"定位费",clue.Fee>0?"已包含 50 锭，手动预留另计。":"未另留锭。");
            if(clue.Fee>0&&wallet.Total is int total&&total<wallet.Reserve)
                Note(right,"连同手动预留还差 "+(wallet.Reserve-total)+" 锭。先核对可达路线，不借投资或零件估价。",true);
            Info(right,"当前资源",Meal.Count(Meal.Hope(run))+" 希望    "+Meal.Count(Meal.VerifyFirst(run)?null:Meal.Stat(run,"行动力",false,99))+" 行动");
            if(Meal.VerifyFirst(run))Note(right,"位置或资源有变。先核对当前层的数据。",true);
            Section(right,"首战之前");
            if(clue.DeployTax>0)Note(right,"部署费 +"+clue.DeployTax+"。请按实际费用检查先锋启动和第一处阻挡。");
            if(clue.MainOnly)Note(right,"按实见的原首领准备。先核接线与治疗，再看后续信物。");
            else if(clue.Second)Note(right,"先拦洛伦茨，留第二道接敌位。源阶方激活前铺好治疗。");
            if(clue.Third&&clue.Beacon)Note(right,"玻利瓦尔转阶段前分散高生命单位，保留对空。队伍可用性和行动值在转层后重核。");
            if(clue.HasFourth)Note(right,"先核对祭日之契。下层再部署更慢，留第二人，不借用信标线的两战预算。");
            if(!clue.Locked&&!simpleBranch)right.Children.Add(Key("逐人核对两战职责","看两战",()=>Go(1),true));
            if(!clue.Locked&&clue.CanLocate&&clue.Discs>0&&clue.Floor==5){
                Section(right,"保护证据   /   入战前");
                Note(right,"先核实回费、治疗、阻挡、实购与剩余锭。只在游戏已锁战后登记。",true);
                if(!sheet.AskLock)right.Children.Add(Key("登记已保护证据","准备锁战",()=>{sheet.AskLock=true;Draw();},false,editable));
                else right.Children.Add(H(Key("确认已入战","锁战",()=>Record(Decision.Lock),true,editable),
                    Key("返回","取消锁战",()=>{sheet.AskLock=false;Draw();})));
            }
        }
        void CrewPage(){
            Title(left,"FORMATION    /    在场与留队","本战用哪个技能，战后谁还在");
            var a=ChainSheet.Team(run);
            var top=new WrapPanel();
            top.Children.Add(FormationKey(game));top.Children.Add(Key("上限与练度","名额",()=>LunchTurn(game,3)));
            top.Children.Add(Key("清除试填","清除编队",()=>{sheet.Selected.Clear();sheet.Patches.Clear();Draw();},false,editable));
            left.Children.Add(top);
            Note(left,"本战 "+a.Length+" 人可核。点技能确认参与本战试算，再确认能否留到后战。应急离队和暂离按记录排除。");
            foreach(var n in a){
                int rank=BG.Rank(run,n);
                var status=Meal.Status(run,n);
                bool temporary=status==Meal.Duty.Last;
                sheet.Selected.TryGetValue(n,out var given);
                var actions=new WrapPanel();
                var row=V(Pair(T(n,15,Skin.Light,true),T(Meal.Phase(rank)+"   "+Meal.DutyLabel(status),12,Skin.Dim)));
                var options=Meal.Member(n,rank).Options;
                if(rank<0)Note(row,"练度待核。先在本局设置确认精英阶段。",true);
                else{
                    foreach(var ability in options){
                        int slot=ability.Slot;
                        var pick=Key(ChainSheet.Label(slot),"技能 "+n+" "+slot,()=>{
                            if(given?.Slot==slot)sheet.Selected.Remove(n);else sheet.Selected[n]=new(slot,false);
                            sheet.Patches.Clear();Draw();
                        },given?.Slot==slot,editable);
                        pick.ToolTip=ChainSheet.RoleLine(ability);actions.Children.Add(pick);
                    }
                    actions.Children.Add(Key(temporary?"战后离开":given?.Retain==true?"两战留队":"仅本战","留队 "+n,()=>{
                        if(given!=null){sheet.Selected[n]=given with{Retain=!given.Retain};sheet.Patches.Clear();Draw();}
                    },given?.Retain==true,!temporary&&given!=null&&editable));
                }
                row.Children.Add(MarginOf(actions,M(0,6)));
                if(given!=null&&options.FirstOrDefault(x=>x.Slot==given.Slot) is {} choice)
                    Note(row,ChainSheet.RoleLine(choice));
                left.Children.Add(Boxed(row,Skin.Surface,0,9,M(0,0,6,7)));
            }
            if(a.Length==0)Note(left,"当前没有可核对的本战成员。先在编队核实中选择已招成员。",true);
        }
        void CoverGroup(string title,Role[] duties,Budget.Fit fit){
            Section(right,title);
            for(int i=0;i<duties.Length;i++){
                var n=fit.Assigned[i];
                string id=duties.Take(i).Contains(duties[i])?"  Ⅱ":"";
                Info(right,Meal.Title(duties[i])+id,n!=""?n:"待补",n!="");
            }
        }
        void CoverPage(){
            Title(right,"DUTIES    /    分开核对","已核 "+report.Line.Length+" 人   /   留队 "+report.Line.Count(p=>p.Keep)+" 人");
            Note(right,"只计已选技能的稳定职责。每人同时只占一个位置，条件能力供手动判断。");
            CoverGroup("05    混沌源阶理论",report.First,report.Now);
            CoverGroup("06    畸症",report.Final,report.Later);
            if(clue.Third&&clue.Beacon)Note(right,"核对信标后的实际血线，生命、部署位与敌方伤害另算。",true);
            Note(right,"这是连打的重点分工检查。实际站位、技能周转和过关结果仍取决于关卡与操作。");
            right.Children.Add(Key("核对后战补位","去预算",()=>Go(2),true));
        }
        void BranchPage(){
            Title(left,"BUDGET    /    本层支出","到五层首战，要先花多少");
            Note(left,"只填核对过的路线与价格。不要计入预期收入，跨层行动力另算。"+(clue.Fee>0?"已另留 50 锭，路线费用不要重复填。":""));
            var reserves=Inputs(("保留","行动预留",99));
            var keep=Key("确认预留","留行动",()=>{
                if(Num("保留",99) is not int v){hint.Text="请填 0 至 99 的行动预留。";return;}
                sheet.ReserveAP=v;Draw();
            },sheet.ReserveAP!=null,editable);
            left.Children.Add(Left(reserves,MarginOf(keep,M(4,18,0,0))));
            for(int i=0;i<2;i++){
                int at=i;string tag=i==0?"主线":"备线";
                var amounts=Inputs((tag+"锭","支出锭",9999),(tag+"希望","支出希望",999),(tag+"行动","耗行动",99));
                var area=new WrapPanel();area.Children.Add(amounts);
                area.Children.Add(MarginOf(Key("核实"+tag,tag,()=>{
                    if(Exact(tag) is not {} cost){hint.Text="填全三项支出，没有支出填 0。";return;}
                    sheet.Ways[at]=new(tag,cost);Draw();
                },sheet.Ways[i]!=null,editable),M(0,18)));
                if(sheet.Ways[i]!=null)area.Children.Add(MarginOf(Key("移除","移除"+tag,()=>{sheet.Ways[at]=null;sheet.Policy.ResetPrice(tag);Draw();}),M(0,18)));
                left.Children.Add(area);
            }
            Section(left,"后战分支");
            var menu=new WrapPanel();
            menu.Children.Add(Key(sheet.Known&&!sheet.Split?"已核原队":"只核原定留队","原队",()=>{
                sheet.Known=!sheet.Known||sheet.Split;sheet.Split=false;sheet.Missing="";sheet.Branch=0;sheet.Patches.RemoveAll(p=>p.Branch==2);Draw();
            },sheet.Known&&!sheet.Split,editable));
            menu.Children.Add(Key("加入缺席分支","分支",()=>{sheet.Known=false;sheet.Split=true;Draw();},sheet.Split,editable));
            left.Children.Add(menu);
            if(sheet.Split){
                Note(left,"另核其中一人不能继续上的情况，两种分支都要有可靠选择。");
                var items=new WrapPanel();
                foreach(var member in report.Line.Where(p=>p.Keep)){
                    string id=member.Name;
                    items.Children.Add(Key(id,"缺席 "+id,()=>{
                        sheet.Missing=id;sheet.Known=true;sheet.Patches.RemoveAll(p=>p.Branch==2);Draw();
                    },sheet.Missing==id&&sheet.Known,editable));
                }
                left.Children.Add(items);
            }
            Section(left,"实价补位   /   每组单独比较");
            Note(left,"首战可用已核后备或招募页已填实价的候选。后战仅用已核后备。每组只试一位，不叠加多笔假设。");
            var timing=new WrapPanel();
            for(int i=0;i<=(sheet.Split?2:1);i++){
                int ix=i;
                timing.Children.Add(Key(i==0?"首战":i==1?"后战原队":"后战缺席","时点 "+i,()=>{
                    sheet.Branch=ix;sheet.Incoming=sheet.Remove="";sheet.Slot=-1;sheet.Retain=sheet.Deferred=false;Draw();
                },sheet.Branch==i,editable));
            }
            left.Children.Add(timing);
            var possible=entries.Where(x=>sheet.Branch==0||x.Owned).ToArray();
            var choices=new WrapPanel();
            foreach(var e in possible){
                var val=e.Owned?(e.Temporary?"应急待战":"后备"):(e.Promotion?"进阶 ":"")+e.Quoted+(e.Temporary?" 锭":" 希望");
                choices.Children.Add(Key(e.Name+" · "+val,"人选 "+e.Name,()=>{
                    sheet.Incoming=e.Name;sheet.Remove="";sheet.Retain=sheet.Deferred=false;sheet.Slot=-1;
                    foreach(string k in new[]{"锭","希望","行动"})sheet.Text.Remove("换"+k);
                    Draw();
                },e.Name==sheet.Incoming,editable));
            }
            if(possible.Length>0)left.Children.Add(choices);
            else{
                Note(left,"暂无已核实的候选。先在编队核实确认后备可用，或在招募页填写当前券面。",true);
                left.Children.Add(H(FormationKey(game),Key("核对券面","券面",()=>LunchTurn(game,1))));
            }
            if(possible.FirstOrDefault(x=>x.Name==sheet.Incoming) is {} chosen){
                var skills=new WrapPanel();
                foreach(var item in Meal.Member(chosen.Name,chosen.Grade).Options){
                    int slot=item.Slot;
                    skills.Children.Add(Key(ChainSheet.Label(slot),"替补技能 "+slot,()=>{sheet.Slot=slot;Draw();},sheet.Slot==slot,editable));
                    if(sheet.Slot==slot)Note(left,ChainSheet.RoleLine(item));
                }
                if(sheet.Branch==0&&!chosen.Promotion){
                    if(chosen.Temporary)skills.Children.Add(Key(sheet.Deferred?"本战不上 · 留给后战":"应急 · 仅本战","参战时点",
                        ()=>{sheet.Deferred=!sheet.Deferred;sheet.Remove="";Draw();},sheet.Deferred,editable));
                    else skills.Children.Add(Key(sheet.Retain?"确认留队":"仅本战","替补留队",
                        ()=>{sheet.Retain=!sheet.Retain;Draw();},sheet.Retain,editable));
                }
                if(chosen.Promotion)Note(left,"进阶沿用原位和已核去留，不增加编队人数。");
                if(sheet.Deferred)Note(left,"现在支付，首战不上。请核实可留至后战，且后战有位置。",true);
                left.Children.Add(skills);
                var outgoing=new[]{""}.Concat(report.Line.Where(x=>sheet.Branch==0&&!sheet.Deferred||x.Keep&&(sheet.Branch==1||!sheet.Split||x.Name!=sheet.Missing)).Select(x=>x.Name)).ToArray();
                string ReplaceLabel(string n)=>n==""?"使用空位":"换下 "+n;
                var swap=Pick(ReplaceLabel(sheet.Remove),outgoing.Select(ReplaceLabel),i=>{if(CanAct()){sheet.Remove=outgoing[i];Draw();}},163);
                swap.IsEnabled=editable;if(!chosen.Promotion)left.Children.Add(MarginOf(swap,M(0,2,0,8)));
                if(chosen.Owned){
                    Note(left,"填实际补位代价。行动只算本层仍需支付的部分，免费填 0。");
                    left.Children.Add(Inputs(("换锭","锭",9999),("换希望","希望",999),("换行动","本层行动",99)));
                }
                Note(left,"加入试算表示已核实能换人、费用与出战条件。不会购买、入队或扣款。");
                left.Children.Add(Key("已核实，加入试算","加选项",()=>{
                    Price? cost=chosen.Owned?Exact("换"):chosen.Temporary?Price.Read(chosen.Quoted,0,0):Price.Read(0,chosen.Quoted,0);
                    if(cost==null||sheet.Slot<0){hint.Text="先选择技能并核实三项代价。";return;}
                    bool keep=chosen.Promotion?report.Line.FirstOrDefault(x=>x.Name==chosen.Name)?.Keep==true:sheet.Retain;
                    var patch=new ChainSheet.Patch(chosen.Name,sheet.Slot,keep,sheet.Branch,sheet.Remove,cost.Value,true){Deferred=sheet.Deferred};
                    if(!ChainSheet.Fits(chosen,patch)){hint.Text="请核对人选、时点和实际报价。";return;}
                    if(!sheet.Patches.Contains(patch)&&sheet.Patches.Count<20)sheet.Patches.Add(patch);
                    else {hint.Text="此项已在试算或已达 20 项。";return;}
                    Draw();
                },true,editable));
            }
            foreach(var p in sheet.Patches.ToArray()){
                left.Children.Add(Pair(WrapText((p.Deferred?"留到后战":p.Branch==0?"首战":p.Branch==1?"原队":"缺席")+"  "+p.Name+" · "+ChainSheet.Label(p.Slot)+
                    (p.Replace==""?"":" 换 "+p.Replace)+"   "+ChainSheet.Cash(p.Cost),12,Skin.Light),
                    Key("撤回","撤回 "+sheet.Patches.IndexOf(p),()=>{sheet.Patches.Remove(p);Draw();})));
            }
        }
        void DecisionPage(){
            var choices=report.Plans.Choices;
            Title(right,"PLAN    /    两战准备",choices.Length>0?"可比较 "+choices.Length+" 组":"核对后再决定");
            Info(right,"原队首战",report.Now.Full?"所选分工已齐":Meal.Join(report.Now.Gaps,6),report.Now.Full);
            Info(right,"原队后战",report.Later.Full?"所选分工已齐":Meal.Join(report.Later.Gaps,6),report.Later.Full);
            if(clue.Fee>0)Note(right,"定位 50 锭已算入路线支出，手填预留另计。");
            foreach(var row in choices){
                Section(right,row.Opening+"   /   "+row.Route);
                Info(right,"眼下支出",ChainSheet.Cash(row.Current));
                Info(right,"必须保留",ChainSheet.Cash(row.Hold),true);
                Info(right,"可再用",ChainSheet.Cash(row.Left));
                foreach(string line in row.Responses)Note(right,line);
            }
            if(report.Blocked.Length>0||report.Plans.Checks.Length>0){
                Section(right,"还需核对");
                foreach(var issue in report.Blocked.Concat(report.Plans.Checks).Take(9))Note(right,issue,true);
            }
            foreach(var way in sheet.Ways.OfType<Budget.Road>())if(way.Fare is {} p)Info(right,way.Label,ChainSheet.Cash(p));
            Note(right,"按每个已核分支倒推。不同分支不会同时发生，分别保住足够的各项资源。没有合并货币，也不预支奖励。");
            var links=new WrapPanel();links.Children.Add(Key("核对两战","核两战",()=>Go(1)));links.Children.Add(Key("核对余额","核余额",()=>LunchTurn(game,3)));
            links.Children.Add(Key("比较抓位与留资","看取舍",()=>Go(4),true));
            right.Children.Add(links);
        }
        void Sale(){
            Title(left,"TRADE    /    手动核实","核对一件零件的卖出结果");
            var before=Meal.Gold(run);
            Note(left,"现有随身锭取自本局已确认余额。只有看到实际交易结果后，再填写交易后数字。投资余额和零件估价不计购买力。");
            left.Children.Add(Inputs(("投资","投资余额",9999),("原估价","原估价合计",9999),("原件","原件数",999)));
            left.Children.Add(Inputs(("出价","卖出价",9999),("新锭","实收后随身锭",9999),("新估价","现估价合计",9999),("新件","现件数",999)));
            left.Children.Add(Inputs(("半价原估","半价件原估价",9999)));
            Note(left,"原价卖出留空。确认半价卖出时，填这件零件卖前的单件估价。比如估价 32、实收 16，填 32。其他折扣或取整不明时请直接核对余额。");
            bool Verified(){
                var old=new Budget.Cash(before,Num("投资"),Num("原估价"),Num("原件",999));
                var updated=new Budget.Cash(Num("新锭"),Num("投资"),Num("新估价"),Num("新件",999));
                int? item=Num("半价原估");
                if(sheet.Read("半价原估").Length!=0&&item==null)return false;
                return old.Sale(updated,Num("出价"),sheet.Receipt,item);
            }
            var bar=new WrapPanel();
            bar.Children.Add(Key(sheet.Receipt?"已核已售出":"已看到售出回执","回执",()=>{sheet.Receipt=!sheet.Receipt;Draw();},sheet.Receipt,editable&&!clue.Locked));
            bar.Children.Add(Key("核对变化","算交易",()=>Draw(),false,editable&&!clue.Locked));
            left.Children.Add(bar);
            Note(left,"如果账目不一致，先直接核对当前余额。只报价、没卖出或同时有其他收支时，不拆算单件收益。");
            Title(right,"LEDGER    /    当前购买力",before is int?before+" 锭随身":"随身锭待核");
            Info(right,"可动用",Meal.Count(Meal.Purse(run).Spendable)+" 锭",true);
            Info(right,"投资",Meal.Count(Num("投资"))+"   ·   不并入");
            Info(right,"零件估价",Meal.Count(Num("原估价"))+"   ·   不并入");
            Info(right,"卖出报价",Meal.Count(Num("出价"))+"   ·   不预支");
            Section(right,"实际到账");
            if(Verified()){
                if(Num("半价原估") is int value)Note(right,$"半价卖出一件，零件总估价减少 {value}，随身锭增加 {Num("出价")}。");
                Note(right,"随身锭、总估价和件数变化相符。确认后只更新余额，售出的零件请在零件箱手动核对。",true);
                right.Children.Add(Key("确认新余额 "+Num("新锭")+" 锭","确认到账",()=>{
                    if(!CanAct()||!Verified()||clue.Locked||Num("新锭") is not int cash)return;
                    LunchSave(game,r=>{
                        Meal.Balance(r,"源石锭",cash.ToString());var s=Meal.Edit(r);s.Parts.Clear();s.Stock="";
                        r.Log("手动核实到账 · 随身 "+cash+" 锭，零件箱待核");
                    });
                },true,editable&&!clue.Locked));
            }else Note(right,sheet.Receipt?"收支、估价和件数未完全对上。保持原账。":"尚未核实交易。不会自动读商店或记入报价。",true);
            right.Children.Add(Key("直接核对余额","核对随身",()=>LunchTurn(game,3)));
        }
        switch(sheet.Page){
            case 1:CrewPage();CoverPage();break;
            case 2:BranchPage();DecisionPage();break;
            case 3:Sale();break;
            case 4:DecisionView(game,sheet,report,left,right,hint,Current,CanAct,()=>Draw(),Go,x=>Inputs(x),cb=>refreshQuote=cb);break;
            default:CluePage();FocusPage();break;
        }
        if(stale)hint.Text="本局信息已更新。上次未确认的试算已清空。";
        else if(refreshed)hint.Text="券面已更新，原券面试算已清空。已核编队与路径保留。";
        if(sheet.Offset>0)scroll.Loaded+=(_,_)=>{if(Current())scroll.ScrollToVerticalOffset(sheet.Offset);};
        var view=Area(V(pages,Rule(8)),scroll,hint);
        return LunchBlock(view,results,56);
    }
}
