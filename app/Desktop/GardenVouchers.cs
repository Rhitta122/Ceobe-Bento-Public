using static Tide.V2;
using BG=Tide.BossGuide;
using GS=Tide.GardenStudy;
namespace Tide;

public sealed partial class Shell
{
    Button GardenTarget(bool game,Stage? s){
        var choices=Catalog.Stages.OrderByDescending(z=>z.name==s?.name).ThenByDescending(z=>z.kind.StartsWith("首领"))
            .ThenByDescending(z=>z.floors.Contains(run.Floor)).ThenBy(z=>z.name,StringComparer.CurrentCulture).ToArray();
        string label=s==null?"关卡 · 跟随本局":"关卡 · "+s.Label;
        var pick=Pick(label,new[]{"跟随本局"}.Concat(choices.Select(z=>z.Label)),i=>{
            gardenTarget=i==0?"":choices[i-1].id;GardenDraw(game);
        },208);
        pick.ToolTip="可提前看目标关。跟随本局时先看当前关卡，再看结局目标。";return pick;
    }
    UIElement GardenPrep(bool game,Stage? st,string[] team,bool battle,Func<bool>? browse=null){
        var gap=GS.Missing(run,st,team);
        var label=GardenTitle(battle?"上场条件":"本局缺口",battle?"FIELD":"SQUAD");
        var box=V(Pair(label,Pill("校对",()=>GardenGo(game,4),false,true,30,8)),Gap(8));
        void Add(string note,string? col=null,int p=13)=>box.Children.Add(WrapText(note,p,col??Sub,M(0,4,4,4)));
        if(!battle)box.Children.Add(MarginOf(OpenStash(game,browse),M(0,0,0,6)));
        Add(GS.Scope(run,st),Skin.Second);
        Add(team.Length==0?"暂无已确认的可用名单":team.Length+" 人    "+string.Join("、",team),Skin.Light,14);
        Add(team.Length==0?"先记下本局已招干员，再对照需要的职责。":gap.Length>0?"先核    "+string.Join("  /  ",gap):"常见职责都有候选，再核技能与费用。",Skin.Accent);
        if(FirstContact.Lineup(team) is {Length:>0} special)Add("首波    "+special,Amber);
        if(gardenTeam&&st?.name=="末狩")Add("入卷会移出当前编队，请使用可用名单预排。");
        if(GS.Final(st)&&GS.Has(run,"不息")){
            var affected=team.Where(n=>Garden.Guests.Contains(BG.Identity(n))).ToList();
            Add("不息会削弱伺烛客。"+(affected.Count==0?"核对身份标记。":"先核对 "+string.Join("、",affected)+" 的攻击与生命。"),Amber);
        }
        Add("按分支粗筛。治疗不含仅在特定条件生效的支援，阻挡人数、对空和召唤位仍需核对。",Muted,12);
        box.Children.Add(Rule(8));box.Children.Add(Pill(battle?"比较下一张券":"对照关卡打法",()=>GardenGo(game,battle?2:3),true,true,35));
        if(!battle){
            Add(run.Difficulty<0?"先选难度。特殊招募价按券面核实。":
                "特殊招募减 "+(run.Difficulty>=17?1:2)+" 希望。"+(run.Difficulty>=15?"招募五星、六星各加 1。":run.Difficulty>=8?"招募五星加 1。":"")+"填最终价，不再重复加减。");
            Add("已进阶且未燃烛，可在特殊招募填姓名=0 核对仅秉烛。",Skin.Second);
        }
        return GardenFrame(Scroll(box));
    }
    UIElement GardenVouchers(bool game){
        var st=GS.Resolve(run,gardenTarget);
        if(presented is {} pending&&(!GardenStash.Present(run,pending)||run.Done))CancelPresentation();
        var source=presented;
        var spec=source==null?null:GardenStash.Find(source.Kind);
        var valid=GardenBalanceGuard(run);var jobShown=run.CoachTicket;var opened=run;
        var riteShown=gardenRite;
        var active=GS.Roster(run,st);
        var budget=GardenData.Hope(run);
        string[] jobs=new[]{"按券面","先锋","近卫","重装","狙击","术师","医疗","辅助","特种"};
        var typed=Input(coachOffers,"券面姓名与价格");typed.Name="CurrentOffers";typed.MaxLength=560;
        var hope=GardenNumberBox(budget,"可用希望",65);hope.Name="CurrentHope";
        var original=typed.Text;var shown=hope.Text;
        var message=WrapText(coachNote,12,Amber,M(0,3,0,5));
        var list=V();var confirm=new List<Button>();var related=new List<Button>();
        int drillCount=0;
        bool Edited()=>typed.Text!=original||hope.Text!=shown;
        void Expire(){
            foreach(var b in confirm.Concat(related))b.IsEnabled=!run.Done&&!Edited();
            list.Visibility=Edited()?Visibility.Collapsed:Visibility.Visible;
            message.Text=Edited()?"输入有变动，先点「比较」刷新结果。":coachNote;
        }
        bool Scope()=>valid(run)&&jobShown==run.CoachTicket&&gardenRite==riteShown&&source==presented&&!gardenSaved&&
            (source==null||GardenStash.Present(run,source))&&GS.Resolve(run,gardenTarget)?.id==st?.id;
        void Apply(){
            if(!Scope()){
                coachOffers=ReferenceEquals(run,opened)&&source==presented&&jobShown==run.CoachTicket?typed.Text.Trim():"";
                coachNote="已按最新地图重排，未保存旧希望。请核对本次券面与余额。";
                GardenDraw(game);return;
            }
            if(!GardenNumber(hope.Text,999,out int? n)){message.Text="希望请填写 0 到 999，未知留空。";return;}
            coachOffers=typed.Text.Trim();coachNote="";
            if(shown==hope.Text||run.Done){GardenDraw(game);return;}
            GardenChange(game,r=>{
                GardenData.Info(r).OverHope=n;if(!n.HasValue)r.HudStats.Remove("希望");
                r.Log("券面核对 · 当前希望 "+Num(n));
            });
        }
        typed.TextChanged+=(_,_)=>Expire();hope.TextChanged+=(_,_)=>Expire();
        foreach(var field in new[]{hope,typed})field.KeyDown+=(_,ev)=>{if(ev.Key==System.Windows.Input.Key.Enter){ev.Handled=true;Apply();}};
        var job=Pick(run.CoachTicket==""?jobs[0]:run.CoachTicket+"券",jobs,j=>{
            coachOffers=coachNote="";GardenChange(game,r=>r.CoachTicket=j==0?"":jobs[j]);},102);
        var rite=Pill(spec!=null?"取消出示":gardenRite?"特殊招募 ✓":"普通招募",()=>{
            if(source!=null){CancelPresentation();GardenDraw(game);Say("已取消出示，留存券未消耗。");return;}
            if(Edited()){message.Text="请先比较新输入的券面。";return;}
            gardenRite=!gardenRite;coachNote="";GardenDraw(game);
        },gardenRite,true,32,10);
        var scan=Pill("读取券面",()=>{coachView=2;_=ReadCoach(game);},false,true,32,9);
        rite.Name="SwitchRite";
        var selectors=H(GardenTarget(game,st));if(source==null)selectors.Children.Add(MarginOf(job,M(6)));
        selectors.Children.Add(MarginOf(rite,M(5)));
        var line=Pair(selectors,H(scan));
        var equals=Pill("比较",Apply,true,true,34,16);equals.Name="CompareOffers";
        var controls=Pair(typed,H(T("   希望  ",13,Skin.Second),hope,MarginOf(equals,M(8))));
        var top=V(line,Gap(10),controls,WrapText(spec?.Random==true?"随机临招填 *姓名    /    不填其他人":spec!=null?"按本次券面填 姓名=价格    /    +姓名=价格 直升    /    *姓名 临招":"按实际券价填写，如 电弧=2  芬=0    /    +姓名=6 直升    /    *姓名 临招    /    进阶券 电弧",12,Sub,M(0,6)),message);
        if(spec!=null)top.Children.Insert(1,WrapText("留存  "+(Array.IndexOf(GardenStash.Current(run),source)+1).ToString("00")+"    "+spec.Name+"    /    "+spec.Range,13,Skin.Second,M(0,6)));
        var offers=BG.ReadOffers(coachOffers,out string[] skipped);
        if(spec?.Random==true&&(offers.Length>1||skipped.Length>0)){
            offers=Array.Empty<BG.Ticket>();skipped=new[]{"随机招募只填已经取得的一名干员，用 *姓名。"};
        }
        if(skipped.Length>0)list.Children.Add(WrapText("未纳入  "+string.Join("、",skipped),13,Amber,M(0,4,0,8)));
        var rows=offers.Select(t=>GS.Compare(run,st,t,gardenRite,source:source)).OrderByDescending(q=>q.Ready)
            .ThenByDescending(q=>q.Weight).ThenBy(q=>q.Name,StringComparer.Ordinal).ToArray();
        var model=GS.Model;
        if(rows.Length==0){
            list.Children.Add(GardenTitle("等你核对券面","VOUCHER"));
            list.Children.Add(WrapText(spec?.Random==true?"请在游戏发放后填写 *姓名。仅登记结果，不比较人选。":spec!=null?"核对出示后可选的干员与最终希望。旧券面已清除，只有登记已完成的选择才会扣券。":"先选职业，输入本张券能选的人和最终希望。只读到姓名时，补价后再比较。",14,Skin.Light,M(0,9,0,10)));
            if(example&&spec==null){
                list.Children.Add(Pill("试填演示券",()=>{coachOffers="赤刃明霄陈=7  玫兰莎=0  羽毛笔=3";gardenRite=false;
                    GardenChange(game,r=>{r.CoachTicket="近卫";GardenData.Info(r).OverHope=7;});},true,true,32));
            }
            if(spec?.Random!=true){
            list.Children.Add(Rule());list.Children.Add(GardenTitle("录像里的编队人选","ARCHIVE"));
            var tiers=model.Crew.Where(k=>BG.Actors.TryGetValue(k.Key,out var a)&&(spec!=null?spec.Fits(a):run.CoachTicket==""||a.job==run.CoachTicket)
                &&!BG.Members(run).Any(p=>BG.Identity(p)==BG.Identity(k.Key))).OrderByDescending(m=>m.Value).ThenBy(m=>m.Key).Take(6);
            foreach(var (name,n) in tiers)list.Children.Add(MarginOf(Pair(T(name,14,Ink,true),T("出现在 "+n+" 稿的战前编队",13,Skin.Second)),M(0,8,8,0)));
            }
        }
        var split=FirstContact.Compare(rows);
        if(split!=null){
            var warning=WrapText("首波对照    "+split.Line,13,Skin.Second,M(0,1,6,8));
            warning.Name="OpeningCompare";
            list.Children.Add(warning);
        }
        int number=0;
        foreach(var x in rows){
            var a=BG.Actors[x.Name];bool first=x.Ready&&number++==0;
            string cost="希望 "+Num(x.Ticket.Price);
            string prefix=x.Ready?(first?(split==null?"先看   ":"综合   "):"备选   "):"";
            var panel=V(Pair(T(prefix+x.Name+(x.Ready?"   "+x.Verb+(gardenRite&&x.Verb!="仅秉烛"?"并燃烛":""):""),15,first?Skin.Accent:Ink,true),T(cost,13,Skin.Second)));
            if(!x.Ready)panel.Children.Add(WrapText(x.Stop,13,Amber,M(0,5)));
            else{
                int cap=GS.After(x);
                string[] moves=GS.Skills(x.Name,cap);
                var preview=GardenLibrary.TicketPlan(run,st,x);
                var summary=WrapText(x.Fit+(moves.Length==0?"":"    /    "+string.Join("  ",moves)),13,Skin.Light,M(0,5));
                if(moves.Length==0)panel.Children.Add(summary);
                else {
                    int ideal=preview?.Page.Crew.FirstOrDefault(m=>m.Name==x.Name)?.Number??moves.Length;
                    bool StillCurrent()=>!Edited()&&Scope()&&x==GS.Compare(run,st,x.Ticket,gardenRite,source:source);
                    var peek=GardenSkillLine(game,summary,x.Name,cap,x.Counts,ideal,true,StillCurrent);
                    peek.Name="VoucherCharge"+drillCount++;
                    panel.Children.Add(peek);
                }
                if(preview is {} plan){
                    var memo=WrapText(plan.Hint,12,Skin.Second,M(0,5,5));
                    var open=Pill("影语集",()=>{
                        if(Edited()||!Scope()||GardenLibrary.TicketPlan(run,st,x)!=plan){
                            message.Text="条件已变，请重新比较。";return;
                        }
                        OpenGardenSheet(plan.Page.Id,game);
                    },false,true,25,7);
                    open.Name="AfterPlan"+related.Count;related.Add(open);
                    open.ToolTip="对照本局当前阵容与原稿时码，试算未登记";
                    panel.Children.Add(Pair(memo,open));
                }
                if(GS.Practice(run,st,x.Name,cap) is {Length:>0} drill)
                    panel.Children.Add(WrapText("若获准上场    "+drill,12,Skin.Second,M(0,5)));
            }
            string evidence="战前编队 "+model.Crew.GetValueOrDefault(x.Name)+" 稿   ·   招募证据 "+model.Picks.GetValueOrDefault(x.Name)+" 稿";
            int loans=model.Reviewed.Where(q=>q.Label=="助战"&&q.Op==x.Name).Select(q=>q.Bv).Distinct().Count();
            if(loans>0)evidence+="    ·   另核助战 "+loans+" 稿";
            panel.Children.Add(WrapText(evidence,12,Muted,M(0,6)));
            if(x.Ready){
                var capture=Pill("登记  ·  "+x.Verb+"完成",()=>{
                    if(Edited()||run.Done||!Scope()||x!=GS.Compare(run,st,x.Ticket,gardenRite,source:source)){
                        message.Text="条件已变，请重新比较。";return;
                    }
                    coachNote="本局已登记 "+x.Name+" · "+x.Verb+(x.Ticket.Price>0?"，请核对剩余希望。":"");
                    coachOffers="";gardenRite=false;presented=null;
                    GardenChange(game,r=>{if(!GS.Accept(r,x,st))throw new InvalidDataException("券面状态变化。");});
                    Say(coachNote);
                },first,true,31,10);capture.IsEnabled=!run.Done;capture.ToolTip="仅登记游戏中已完成的选择，不操作游戏";
                capture.Name="AddOffer"+confirm.Count;
                confirm.Add(capture);panel.Children.Add(MarginOf(capture,M(0,7)));
            }
            list.Children.Add(Boxed(panel,Skin.Tile,0,11,M(0,0,5,7)));
        }
        var end=WrapText("仅在已核券价中按缺口、目标资格与阵容参考排序。样本来自同一作者的 N18 通关稿，编队次数不能代表抓取率或胜率。",12,Muted,M(0,9));
        return GardenSplit(GardenFrame(Area(top,Scroll(list),end),15),GardenPrep(game,st,active,false,()=>{
            if(!Edited())return true;
            message.Text="请先比较新输入的券面或希望。";return false;
        }),306);
    }
}

