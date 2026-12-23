using System.Windows.Automation;
using Bento.Strategy;
using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;
using Price=Bento.Strategy.ChainBudget.Cost;
using Plan=Tide.ReservePlan;
namespace Tide;

public sealed partial class Shell
{
    // Same transaction and expiry guards as the other campaign pages.
    void DecisionView(bool game,ChainSheet sheet,ChainSheet.Report report,StackPanel left,StackPanel right,
        TextBlock hint,Func<bool> current,Func<bool> canAct,Action redraw,Action<int> go,
        Func<(string key,string caption,int max)[],UIElement> fields,Action<Action<string>> onEdit)
    {
        var policy=sheet.Policy;
        Action? refreshLock=null,refreshPrice=null;
        onEdit(k=>{
            if(k.StartsWith("目标",StringComparison.Ordinal))refreshLock?.Invoke();
            if(k=="商店锭")refreshPrice?.Invoke();
        });
        bool writable=!run.Done&&storyTrial==null&&!Meal.ChainLocked(run);
        Button Key(string text,string key,Action act,bool on=false,bool enabled=true){
            var button=LunchButton(text,()=>{if(current())act();},on,"取舍 · "+key);
            button.IsEnabled=enabled;return button;
        }
        void Changed(){policy.View=policy.Index=0;redraw();}
        void Note(StackPanel target,string s,bool warn=false){
            target.Children.Add(WrapText(s,13,warn?Skin.Second:Skin.Dim,M(0,3,4,5)));
        }
        void Section(StackPanel target,string title){
            target.Children.Add(Rule(8));target.Children.Add(T(title,14,Skin.Accent,true,M(0,0,0,6)));
        }
        string Job(Role r)=>r==Role.None?"只保必需岗位":Meal.Title(r);
        Button Choice(string label,string id,string[] captions,Action<int> pick,double width){
            var b=Pick(label,captions,x=>{if(canAct()&&writable)pick(x);},width);
            b.IsEnabled=writable&&captions.Length>0;
            AutomationProperties.SetName(b,"取舍 · "+id);b.Margin=M(0,0,6,4);return b;
        }
        var pool=policy.Calculate(run,report);
        var all=pool.Rows;
        left.Children.Add(LunchHeading("DECISION    /    两战取舍","先抓，还是为下一位留资源"));
        var ready=sheet.Patches.Where(p=>p.Branch==0).ToArray();
        string chosen=ready.Length==0?"还没选择本战人选":string.Join("、",ready.Select(p=>p.Name).Distinct().Take(4));
        var prep=new WrapPanel();
        prep.Children.Add(Key("看当前券","券面",()=>LunchTurn(game,1)));
        prep.Children.Add(Key("核对编队","两战",()=>go(1),report.Line.Length==0));
        prep.Children.Add(Key("加入补位与路线","补位",()=>go(2),ready.Length==0||report.Paths.Length==0));
        left.Children.Add(prep);
        Note(left,chosen+"。从补位预算选择实际人选、技能、报价和时点。");
        if(!writable){
            Note(left,"本战已锁定或当前只读。",true);
            right.Children.Add(Key("查看结局准备","准备",()=>go(0),true));return;
        }

        Section(left,"01    在必需岗位之外");
        var roles=Enum.GetValues<Role>();
        var duties=new WrapPanel();
        duties.Children.Add(V(T("首战再补一位",12,Skin.Dim,false,M(0,0,0,3)),
            Choice(Job(policy.First),"首战",roles.Select(Job).ToArray(),i=>{policy.First=roles[i];Changed();},149)));
        duties.Children.Add(V(T("后战再补一位",12,Skin.Dim,false,M(0,0,0,3)),
            Choice(Job(policy.Later),"后战",roles.Select(Job).ToArray(),i=>{policy.Later=roles[i];Changed();},149)));
        duties.Children.Add(V(T("两者无法兼得时",12,Skin.Dim,false,M(0,0,0,3)),
            H(Key("先补岗位","优先岗位",()=>{policy.GoalFirst=false;Changed();},!policy.GoalFirst),
              Key("先保目标","优先目标",()=>{policy.GoalFirst=true;Changed();},policy.GoalFirst))));
        left.Children.Add(duties);
        var quick=new WrapPanel();
        quick.Children.Add(Key("首战加治疗","首战治疗",()=>{policy.First=policy.First==Role.Heal?Role.None:Role.Heal;Changed();},policy.First==Role.Heal));
        quick.Children.Add(Key("后战加对空","后战对空",()=>{policy.Later=policy.Later==Role.Air?Role.None:Role.Air;Changed();},policy.Later==Role.Air));
        left.Children.Add(quick);
        Note(left,"一人同一战只补一岗。额外岗位按已选技能核对，不能挤掉两战必需人手。");

        Section(left,"02    想留给谁");
        void Select(string name){
            if(!canAct())return;
            policy.Target=name;policy.Locked=null;
            foreach(string k in new[]{"目标锭","目标希望","目标行动"})sheet.Text.Remove(k);
            Changed();
        }
        var selector=new WrapPanel();
        var jobs=BG.Jobs.Prepend("").ToArray();
        selector.Children.Add(Choice(policy.Job==""?"全部职业":policy.Job,"职业",jobs.Select(z=>z==""?"全部职业":z).ToArray(),
            i=>{policy.Job=jobs[i];redraw();},113));
        var members=BG.Members(run).Select(BG.Identity).ToHashSet();
        bool Available(string name)=>!members.Contains(BG.Identity(name))||Meal.CanRehire(run,name);
        var candidates=BG.Actors.Values.Where(a=>!a.loan&&Available(a.name)&&(policy.Job==""||a.job==policy.Job))
            .OrderByDescending(a=>a.stars).ThenBy(a=>a.name,StringComparer.CurrentCulture).ToArray();
        selector.Children.Add(Choice(policy.Target==""?"选择目标干员":policy.Target,"人选",candidates.Select(a=>a.stars+"★ "+a.name).ToArray(),
            i=>Select(candidates[i].name),174));
        if(!game){
            var search=Input("","输入完整姓名");search.Width=129;search.MaxLength=25;
            AutomationProperties.SetName(search,"取舍 · 目标姓名");
            void Find(){
                var name=BG.Canon(search.Text.Trim());
                if(!BG.Actors.TryGetValue(name,out var a)||a.loan||!Available(name)){
                    hint.Text="请填尚未招募的干员全名，临时助战不能作为长期目标。";return;
                }
                Select(name);
            }
            search.KeyDown+=(_,ev)=>{if(ev.Key==System.Windows.Input.Key.Enter){ev.Handled=true;Find();}};
            selector.Children.Add(MarginOf(search,M(0,0,5,4)));selector.Children.Add(Key("设心愿","心愿",Find));
        }
        if(policy.Target!="")selector.Children.Add(Key("清除","清目标",()=>Select("")));
        left.Children.Add(selector);
        if(policy.Target!=""){
            Note(left,"只填为 "+policy.Target+" 新增的代价。路线、后备和定位已计，别再填一次。没有支出填 0。");
            left.Children.Add(fields(new[]{("目标锭","额外锭",9999),("目标希望","所需希望",999),("目标行动","本层行动",99)}));
            var approvals=V();
            left.Children.Add(approvals);
            refreshLock=()=>{
                approvals.Children.Clear();
                var locks=new WrapPanel();
                foreach(var way in report.Paths.Where(p=>p.Known&&p.Fare is {Valid:true})){
                    bool used=policy.Locked?.Path==way;
                    locks.Children.Add(Key(used?"取消"+way.Label+"留资":way.Label+" · 已核可得与实价","锁定 "+way.Label,()=>{
                        if(policy.Locked?.Path==way){policy.Locked=null;Changed();return;}
                        var cost=Price.Read(ChainSheet.Number(sheet.Read("目标锭"),9999),
                            ChainSheet.Number(sheet.Read("目标希望"),999),ChainSheet.Number(sheet.Read("目标行动"),99));
                        if(cost==null){hint.Text="核对三项实际费用，没花的填 0。";return;}
                        policy.Locked=new(policy.Target,way,cost,true);Changed();
                    },used));
                }
                approvals.Children.Add(locks);
                Note(approvals,policy.Locked==null?"只记心愿，不扣希望。确认该路线可得且实价无误后，点上方按钮。":
                    "已核 "+policy.Locked.Path?.Label+"。只在这条路留资，不把尚未到手的目标当作战力。",true);
            };
            refreshLock();
        }else Note(left,"只选目标不会占用希望。确认路线、可得性和价格后，才比较留资。");

        Section(left,"03    眼前的商品   /   可选");
        string[] ids=new[]{"","ticket"}.Concat(OfferProof.Rules.Select(x=>x.Id)).ToArray();
        string Label(string id)=>id==""?"不比较商品":id=="ticket"?"未开的招募券":OfferProof.ById[id].Name;
        void Item(string id){policy.Shop=id;policy.ShopPrice=null;sheet.Text.Remove("商店锭");Changed();}
        var goods=new WrapPanel();
        goods.Children.Add(Choice(Label(policy.Shop),"商品",ids.Select(Label).ToArray(),i=>Item(ids[i]),169));
        if(policy.Shop==""){
            goods.Children.Add(Key("比较未开券","购券",()=>Item("ticket")));
            if(LinkDossier.Enabled)goods.Children.Add(Key("比较银餐叉","餐叉",()=>Item("rogue_6_relic_legacy_19")));
        }
        left.Children.Add(goods);
        if(policy.Shop!=""){
            var cost=fields(new[]{("商店锭","标价锭",9999)});
            var slot=V();
            refreshPrice=()=>{
                slot.Children.Clear();
                var ok=Key(policy.ShopPrice.HasValue?"已核实标价":"按实价比较","商价",()=>{
                    var n=ChainSheet.Number(sheet.Read("商店锭"),9999);
                    if(n==null){hint.Text="请先确认商店实际锭价。";return;}
                    policy.ShopPrice=n;Changed();
                },policy.ShopPrice.HasValue);
                slot.Children.Add(ok);
            };
            refreshPrice();
            left.Children.Add(H(cost,MarginOf(slot,M(5,18,0,0)),MarginOf(Key("撤回","撤回",()=>Item("")),M(0,18))));
        }
        Note(left,"只试算这一笔。未开的券不计人，藏品只核这场已确认的受益人。不会写入持有。");

        string preferred=pool.Preferred.Length==0?"等待核实":string.Join(" / ",pool.Preferred.Select(o=>Plan.Title(o.Mode)).Distinct());
        right.Children.Add(LunchHeading("COMPARE    /    本层可执行方案",pool.Preferred.Length==0?preferred:"优先看   "+preferred));
        var bar=new WrapPanel();
        foreach(var group in new[]{Plan.Mode.Now,Plan.Mode.Keep,Plan.Mode.Both,Plan.Mode.Pass}){
            int index=1+(int)group;
            bool match=all.Any(x=>x.Mode==group);
            bool on=policy.View==index||policy.View==0&&pool.Preferred.Any(x=>x.Mode==group);
            bar.Children.Add(Key(Plan.Title(group)+(match?"":"  —"),"看 "+(int)group,()=>{
                policy.View=index;policy.Index=0;redraw();
            },on&&match,match));
        }
        right.Children.Add(bar);
        var visible=all.Where(o=>policy.View==0?o.Preferred:policy.View==1+(int)o.Mode)
            .GroupBy(x=>new{x.Action.Kind,x.Plan.Opening,x.Plan.Route,x.Plan.Left,x.Plan.Hold,x.Mode})
            .Select(g=>g.First()).ToArray();
        if(visible.Length==0&&all.Length>0)visible=pool.Preferred;
        if(visible.Length>0){
            int index=Math.Clamp(policy.Index,0,visible.Length-1);
            var pick=visible[index];var plan=pick.Plan;
            if(visible.Length>1||policy.View>0){
                var line=new WrapPanel();
                if(visible.Length>1){
                    void Step(int delta){policy.Index=(index+delta+visible.Length)%visible.Length;redraw();}
                    line.Children.Add(Key("上组","上组",()=>Step(-1)));
                    line.Children.Add(T((index+1)+" / "+visible.Length,13,Skin.Light,true,M(8,7,12,0)));
                    line.Children.Add(Key("下组","下组",()=>Step(1)));
                }
                if(policy.View>0)line.Children.Add(Key("回到优先","优先项",()=>Changed()));
                right.Children.Add(line);
            }
            var details=V(T((pick.Preferred?"优先":"可行")+"  /  "+Plan.Title(pick.Mode)+"    ·    "+plan.Route,12,Skin.Accent,true));
            var caption=WrapText(plan.Opening,18,Skin.Light,M(0,4,0,6));caption.FontWeight=FontWeights.Bold;details.Children.Add(caption);
            var lineForGoal=Plan.TargetLine(pick,policy.Locked);
            if(lineForGoal.Length!=0)Note(details,lineForGoal,!pick.Goal);
            void Balance(string text,Price? n,string color,bool bold=false){
                var g=new Grid{Margin=M(0,3,0,4)};
                g.ColumnDefinitions.Add(new(){Width=new GridLength(104)});
                for(int j=0;j<3;j++)g.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
                var col=n is {} value?new[]{text,value.Coins.ToString(),value.Hope.ToString(),value.Actions.ToString()}:
                    new[]{text,"锭","希望","行动"};
                for(int j=0;j<4;j++){
                    var number=T(col[j],bold?15:13,color,bold);
                    if(j>0)number.HorizontalAlignment=HorizontalAlignment.Right;
                    Grid.SetColumn(number,j);g.Children.Add(number);
                }
                details.Children.Add(g);
            }
            Balance("预算",null,Skin.Dim);
            Balance("眼下投入后",pick.AfterPurchase,Skin.Light);
            Balance("已算路线支出",plan.Current-pick.Action.Course.First!.Value,Skin.Dim);
            Balance("还需保留",plan.Hold,Skin.Second);
            details.Children.Add(Rule(5));Balance("最终可用",plan.Left,Skin.Accent,true);
            right.Children.Add(Boxed(details,Skin.Surface,0,11,M(0,5,4,3)));
            if(pick.Reason!="")Note(right,pick.Reason,pick.Goal);
            foreach(var s in plan.Responses)right.Children.Add(LunchLine("后战",s,true));
            Note(right,"已保留两战必需人手。"+(policy.GoalFirst?"优先满足已核目标。":"优先补足额外岗位。")+
                "以上均为试算，实际余额不变。");
        }
        if(pool.Notes.Length>0){
            Section(right,"还需核对");
            foreach(string n in pool.Notes.Take(10))Note(right,n,true);
            if(pool.Notes.Length>10)Note(right,"另有 "+(pool.Notes.Length-10)+" 项，请分组核实。");
        }
        if(all.Length==0){
            right.Children.Add(Key("核实路线与后战替补","核路线",()=>go(2),true));
        }
    }
}
