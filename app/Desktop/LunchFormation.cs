using Bento.Strategy;
using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;
using Duty=Tide.LunchCoach.Duty;
namespace Tide;

public sealed partial class Shell
{
    // Choice of row, what-if controls and the end-of-battle prompt live in
    // the viewer. Only a deliberate confirmation goes through LunchSave.
    sealed class CrewView
    {
        public string Scope="",Person="",Reserve="";
        public bool CanSwap,Cost,Closing,Returning;
        public readonly Dictionary<string,bool> Participated=new(StringComparer.Ordinal);
        public double Offset;
        public int Origin=3;
        public void Forget(){
            Scope=Person=Reserve="";Participated.Clear();CanSwap=Cost=Closing=Returning=false;Offset=0;Origin=3;
        }
        public void ResetChoice(){
            Reserve="";Participated.Clear();CanSwap=Cost=Closing=Returning=false;
        }
    }
    readonly CrewView crewDesk=new(),crewHud=new();
    string? crewUndoBefore;
    Button FormationKey(bool game,string caption="编队核实")
    {
        return LunchButton(caption,()=>{
            var ui=game?crewHud:crewDesk;
            ui.Origin=lunchTab is 0 or 1 or 2 or 3 or 7?lunchTab:3;
            ui.ResetChoice();
            LunchTurn(game,6);
        },false,"参谋 · "+caption);
    }
    static string CrewStamp(Run r)=>string.Join("|",Catalog.Topic,r.Id,r.Floor,r.StageId,Meal.Target(r)?.id,
        r.Map?.Here==null?"":Meal.Position(r.Map.Here),Meal.Read(r).Capacity,Meal.Life(r),Meal.Shield(r),
        string.Join(",",BG.Members(r).Select(n=>n+"."+BG.Rank(r,n)+"."+Meal.Status(r,n)+"."+Meal.OnTeam(r,n))),
        string.Join(",",Meal.Ready(r,Meal.Target(r))));
    UIElement LunchFormation(bool game,Meal.Field full)
    {
        var owner=run;
        var state=game?crewHud:crewDesk;
        var actual=full.TeamOnly?full:Meal.Diagnose(run,full.Target,true);
        var members=BG.Members(run);
        var team=members.Where(n=>Meal.OnTeam(run,n)).ToArray();
        var ready=Meal.Ready(run,full.Target);
        string key=CrewStamp(run);
        if(key!=state.Scope){
            state.Scope=key;state.ResetChoice();
            if(!members.Contains(state.Person)){state.Person="";state.Offset=0;}
        }
        bool editable=!run.Done&&storyTrial==null;
        bool IsCurrent()=>!closed&&lunchTab==6&&run==owner&&key==CrewStamp(run)&&state.Scope==key;
        bool Allowed()=>editable&&IsCurrent()&&!owner.Done&&storyTrial==null;
        var feedback=WrapText("",13,Skin.Second,M(0,2,0,5));
        void Save(Func<Run,bool> apply)
        {
            if(!Allowed())return;
            crewUndoBefore=JsonSerializer.Serialize(owner);
            state.ResetChoice();
            LunchSave(game,r=>{if(!apply(r))crewUndoBefore=null;});
        }
        Button ActionKey(string caption,string id,Action click,bool accent=false,bool enabled=true)
        {
            var button=LunchButton(caption,()=>{if(IsCurrent())click();},accent,"编队核实 · "+id);
            button.IsEnabled=enabled;
            return button;
        }
        var people=V();
        var intake=LiveCard is {Source:"编队"} card?card:null;
        var head=V(Pair(T("SQUAD   /   编队核实",12,Skin.Accent,true,M(0,7)),H(
            ActionKey("读编队","读取",()=>_=ReadLunch(game,false,feedback),false,editable),
            ActionKey("返回","返回",()=>LunchTurn(game,state.Origin)))),
            T("已招 "+members.Length+"   /   编队 "+team.Length+"   /   本战可用 "+actual.Active.Length,18,Skin.Light,true,M(0,3,0,7)));
        head.Children.Add(WrapText("按当前编队和目标关核对。没读到的成员仍在已招记录中。",12,Skin.Dim));
        head.Children.Add(feedback);
        if(intake!=null){
            var newPeople=intake.NewNames(run);
            var lists=V(Pair(T("编队读数",14,Skin.Accent,true),
                T("已读 "+intake.Names.Length+(intake.Count is int num?" / "+num:"")+" 人",13,Skin.Second)),
                WrapText(string.Join("、",intake.Names),13,Skin.Light,M(0,5,0,4)));
            var missing=team.Except(intake.Names).ToArray();
            if(missing.Length>0)lists.Children.Add(WrapText("本帧未见   "+string.Join("、",missing)+"。不推断离队。",12,Skin.Second,M(0,2)));
            if(intake.Note!="")lists.Children.Add(WrapText(intake.Note,12,Skin.Dim,M(0,2)));
            bool CurrentPair(SquadPair.Proof proof)=>SameCard(intake)&&formationEvidence.Pair.Current(proof,
                target?.Handle.ToInt64()??0,CrewStamp(run),Environment.TickCount64);
            if(intake.Pair is {} proof&&CurrentPair(proof)){
                var phase=new WrapPanel();
                foreach(var mark in proof.Marks){
                    if(!SquadPair.Offered(run,mark))continue;
                    string verb=Meal.OnTeam(run,mark.Name)?"核实":"编入";
                    phase.Children.Add(ActionKey(verb+" "+mark.Name+" · "+Meal.Phase(mark.Rank),"连续核实 "+mark.Name,()=>{
                        long handle=target?.Handle.ToInt64()??0;
                        if(!Allowed()||!CurrentPair(proof)||!formationEvidence.Pair.CanConfirm(run,proof,mark,handle,CrewStamp(run),Environment.TickCount64)){
                            feedback.Text="读数已变化或本战不可用，请重读并核对出战资格。";return;
                        }
                        state.Person=mark.Name;
                        Save(r=>formationEvidence.Pair.Confirm(r,proof,mark,handle,CrewStamp(r),Environment.TickCount64));
                        formationEvidence.BreakSlots();
                    },false,editable));
                }
                if(phase.Children.Count>0){
                    lists.Children.Add(WrapText("连续两帧一致。逐人点击确认姓名、精英和在编状态，不扣希望。临时或应急干员请另行核实。",12,Skin.Second,M(0,5)));
                    lists.Children.Add(phase);
                }
            }
            var returning=intake.Names.Where(n=>Meal.Status(run,n) is Duty.Gone or Duty.Verify or Duty.Blocked).ToArray();
            if(returning.Length>0)lists.Children.Add(WrapText("重新读到 "+string.Join("、",returning)+"，请核实身份和期限。",13,Skin.Second,M(0,3)));
            if(newPeople.Length>0){
                lists.Children.Add(WrapText("点姓名只确认已招。另选是否编入，不扣希望。",12,Skin.Dim,M(0,4,0,6)));
                var confirm=new WrapPanel();
                foreach(string n in newPeople){
                    bool extra=intake.Extra.Contains(n);
                    confirm.Children.Add(ActionKey((extra?"补读 ＋ ":"＋ ")+n,"确认姓名 "+n,()=>{
                        if(!SameCard(intake)||!intake.NewNames(run).Contains(n)){
                            feedback.Text="候选已更新或过期，请重新读取。";return;
                        }
                        state.Person=n;Save(r=>Meal.AddMember(r,n,-1));
                    },false,editable));
                }
                lists.Children.Add(confirm);
            }
            people.Children.Add(Boxed(lists,Skin.Tile,0,11,M(0,0,0,10)));
        }else if(formationNote!="")people.Children.Add(WrapText(formationNote,13,Skin.Second,M(0,1,0,9)));
        if(members.Length==0){
            people.Children.Add(WrapText("可在游戏编队页读取名字，也可以到本局设置手动录入。",14,Skin.Light,M(0,8)));
            people.Children.Add(ActionKey("手动录入","手动",()=>LunchTurn(game,3),true,editable));
        }
        string selected=members.Contains(state.Person)?state.Person:members.FirstOrDefault()??"";
        state.Person=selected;
        foreach(bool front in new[]{true,false}){
            var set=members.Where(n=>team.Contains(n)==front).ToArray();
            if(set.Length==0)continue;
            people.Children.Add(T((front?"当前编队":"已招记录 · 未编入")+"     "+set.Length.ToString("00"),12,Skin.Accent,true,M(0,5,0,7)));
            foreach(string name in set){
                var status=Meal.Status(run,name);
                bool pick=selected==name;
                bool can=ready.Contains(name);
                string label=status==Duty.Normal?(can?(front?"可用预估":"后备待核"):"关卡或暂离"):
                    !can&&status==Duty.Checked?"资格待核":Meal.DutyLabel(status);
                string fg=pick?Skin.InkOnAccent:can?Skin.Light:Skin.Second;
                var row=ActionKey(name,"选择 "+name,()=>{
                    if(selected==name)return;
                    state.Person=name;state.ResetChoice();LunchRefresh(game);
                },pick);
                row.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                row.Height=38;row.Margin=M(0,0,4,4);
                row.Content=Pair(T(name,14,fg,true),H(
                    T(Meal.Phase(BG.Rank(run,name)),12,pick?fg:Skin.Dim,false,M(0,1,14,0)),
                    T(label,13,pick?fg:status==Duty.Last||!can?Skin.Second:Skin.Accent,true)));
                people.Children.Add(row);
            }
        }
        var roster=Scroll(people);
        double offset=state.Offset;
        if(offset>0)roster.Loaded+=(_,_)=>{if(state.Scope==key)roster.ScrollToVerticalOffset(offset);};
        roster.ScrollChanged+=(_,e)=>{if(e.OriginalSource==roster&&roster.IsLoaded&&state.Scope==key&&
            e.VerticalChange!=0)state.Offset=roster.VerticalOffset;};
        var back=ActionKey("撤销上次核实","撤销",()=>{
            if(!Allowed()||crewUndoBefore==null||undo.First?.Value!=crewUndoBefore)return;
            crewUndoBefore=null;Undo();
        },false,editable&&crewUndoBefore!=null&&undo.First?.Value==crewUndoBefore);
        var tail=new WrapPanel{Margin=M(0,7,0,0),Children={ActionKey("手动名单","名单",()=>LunchTurn(game,3)),back}};
        var right=V();
        if(selected.Length>0){
            string n=selected;
            var duty=Meal.Status(run,n);
            bool prior=duty is Duty.Gone or Duty.Verify;
            bool has=team.Contains(n);
            bool eligible=Meal.ReadySource(run,full.Target,false).Contains(n);
            bool canMark=editable&&eligible&&BG.Actors.ContainsKey(n);
            bool room=team.Length<13&&!(Meal.Read(run).Capacity is >0 and <=13&&team.Length>=Meal.Read(run).Capacity);
            bool Same()=>Allowed()&&state.Person==n;
            void Mark(Duty flag){if(Same())Save(r=>Meal.MarkDuty(r,n,flag));}
            var title=Pair(T((has?"在队":"未编入")+"    /    "+Meal.DutyLabel(duty),13,Skin.Accent,true,M(0,7)),
                ActionKey(has?"移到后备":"加入编队","编入 "+n,()=>{
                    if(Same())Save(r=>Meal.TeamChange(r,n,!has));
                },false,editable&&(has||room&&ready.Contains(n))));
            right.Children.Add(title);
            right.Children.Add(AtlasText(n,23,Skin.Light,true));
            bool canReturn=Meal.CanRehire(run,n);
            string explain=!eligible?"本关资格或暂离状态未通过，先回主题名单核对。":
                canReturn?"先前已离队。只读到姓名不会恢复。若上次记错可以更正，重新获得请核对招募方式。":
                prior?"历史已招记录保留。再次出现时先核实来源、期限和练度，再恢复可用。":
                duty==Duty.Blocked?"这场先排除，保留编队和精英。结束本战后重新核实。":
                duty==Duty.Last?(Meal.Black?"随队完成一战即离队，即使没有部署。未编入本战则继续保留。":"仅能用一战。结束时确认实际参战才移出，未出战的继续保留。"):
                duty==Duty.Waiting?"应急人手仍在后备。编入队伍并完成一战即离队，无需实际部署。":
                duty==Duty.Previous?"上战限制已到期，请核对这一战能否上场。":
                !has?"后备尚未编入。可用性和换人条件请分别核实。":
                "据实选择本战状态。只有看清离队提示时才确认战后离开。";
            right.Children.Add(WrapText(explain,13,Skin.Dim,M(0,6,0,10)));
            var choices=new WrapPanel();
            choices.Children.Add(ActionKey(canReturn?"更正上次离队":prior?"重新核实可用":"本战可用","可用 "+n,()=>Mark(Duty.Checked),duty==Duty.Checked,canMark&&duty is not (Duty.Checked or Duty.Waiting)));
            if(!prior){
                choices.Children.Add(ActionKey("本战禁用","禁用 "+n,()=>Mark(Duty.Blocked),duty==Duty.Blocked,canMark&&duty is not (Duty.Blocked or Duty.Waiting)));
                if(!has&&Meal.Black)choices.Children.Add(ActionKey("应急待战","待战 "+n,()=>Mark(Duty.Waiting),duty==Duty.Waiting,canMark&&duty!=Duty.Waiting));
                if(has||duty==Duty.Last)choices.Children.Add(ActionKey("确认战后离开","离开 "+n,()=>Mark(Duty.Last),duty==Duty.Last,canMark&&has&&duty!=Duty.Last));
                if(duty!=Duty.Normal)choices.Children.Add(ActionKey("清除标记","清除 "+n,()=>Mark(Duty.Normal),false,editable));
            }
            if(canReturn)choices.Children.Add(ActionKey("已再次获得…","重新获得 "+n,()=>{
                if(!Same())return;
                state.ResetChoice();state.Returning=true;LunchRefresh(game);
            },state.Returning,canMark));
            right.Children.Add(choices);
            if(canReturn&&state.Returning){
                var verify=new WrapPanel();
                void Again(bool once){
                    if(Same()&&state.Returning)Save(r=>Meal.RecordReturn(r,n,once));
                }
                if(!BG.Actors[n].loan)verify.Children.Add(ActionKey("已重新招募","再招 "+n,()=>Again(false)));
                verify.Children.Add(ActionKey("已重新应急雇佣","再雇 "+n,()=>Again(true)));
                verify.Children.Add(ActionKey("取消","取消再招",()=>{state.ResetChoice();LunchRefresh(game);}));
                right.Children.Add(Boxed(V(WrapText("只在游戏内已获得 "+n+" 后确认。原精英阶段和技能选择会清除，请按新状态核实。余额与编队不变。",13,Skin.Second,M(0,1,0,6)),
                    verify),Skin.Tile,0,9,M(0,6,0,3)));
            }
            right.Children.Add(Rule(7));
            var analysis=Meal.Horizon(run,actual);
            right.Children.Add(AtlasText("本战   /   "+Meal.HorizonPriority(actual,analysis),15,Skin.Accent,true));
            if(analysis.Recheck!="")right.Children.Add(WrapText(analysis.Recheck,14,Skin.Second,M(0,5)));
            if(analysis.NextBattle is {} later){
                string gaps=Meal.Join(later.Gaps.Select(a=>a.Need.Role));
                right.Children.Add(WrapText("战后   /   "+(gaps==""?"仍需核实编队":"优先核对"+gaps),13,Skin.Light,M(0,4)));
            }
            if(actual.Plan.Skills.TryGetValue(BG.Identity(n),out var skill)){
                string jobs=Meal.Join(actual.Fit.Needs.Where(z=>z.Coverage(skill)==2).Select(z=>z.Role));
                right.Children.Add(LunchLine("拟带技能",Meal.Skill(n,skill.Slot)+(jobs==""?"":"   ·   "+jobs)));
            }
            if(duty is Duty.Blocked or Duty.Verify or Duty.Gone||!has){
                right.Children.Add(Rule(8));
                var needs=actual.Fit.Needs.Take(6).ToArray();
                var group=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
                foreach(var need in needs){
                    var amount=actual.Plan.Strength.GetValueOrDefault(need.Role);
                    bool solid=amount>=2*need.Count;
                    var hue=solid?Skin.Accent:amount==0?Amber:Skin.Second;
                    var entry=Boxed(V(T(Meal.Title(need.Role),12,Skin.Dim),Gap(2),
                        T(solid?"已覆盖":amount==0?"空缺":amount%2==0?"人数不足":"有条件",14,hue,true)),Skin.Tile,0,8,M(0,0,5,5));
                    entry.BorderBrush=C(hue);entry.BorderThickness=M(2,0,0,0);group.Children.Add(entry);
                }
                right.Children.Add(group);
                var gap=analysis.Team.Gaps.FirstOrDefault();
                if(gap!=null)right.Children.Add(WrapText("补位方向    "+LunchJob(gap.Need.Role),13,Skin.Second,M(0,5)));
            }
            if(has&&actual.Active.Contains(n)){
                var reserves=members.Except(team).Where(ready.Contains).ToArray();
                if(reserves.Length>0){
                    right.Children.Add(Rule(7));
                    right.Children.Add(AtlasText("核对后备   /   只试算",14,Skin.Light,true));
                    var peopleToTry=new WrapPanel{Margin=M(0,6,0,2)};
                    foreach(string candidate in reserves){
                        peopleToTry.Children.Add(ActionKey(candidate,"后备 "+candidate,()=>{
                            state.ResetChoice();state.Reserve=candidate;LunchRefresh(game);
                        },state.Reserve==candidate));
                    }
                    right.Children.Add(peopleToTry);
                    string alt=state.Reserve;
                    if(reserves.Contains(alt)){
                        var fact=Meal.Reserve(run,actual,n,alt,state.CanSwap,state.Cost);
                        right.Children.Add(WrapText(fact.Reason,14,fact.WorthConsidering?Skin.Accent:Skin.Second,M(0,3,0,6)));
                        if(Meal.Status(run,alt)==Duty.Checked){
                            right.Children.Add(new WrapPanel{Children={
                                ActionKey("允许换人","允许",()=>{state.CanSwap=!state.CanSwap;LunchRefresh(game);},state.CanSwap,editable),
                                ActionKey("代价已核","代价",()=>{state.Cost=!state.Cost;LunchRefresh(game);},state.Cost,editable)}});
                        }else right.Children.Add(WrapText("先从左侧选择 "+alt+"，按实际情况核实「本战可用」。",12,Skin.Dim));
                    }
                }
            }
        }else right.Children.Add(LunchHeading("STATUS    /    出战资格","先确认已招干员","看到姓名不代表编入，也不代表这一场能上。"));
        var closing=V();closing.Margin=M(0,7,0,0);
        var marked=members.Where(n=>Meal.Status(run,n) is Duty.Checked or Duty.Blocked or Duty.Last or Duty.Verify or Duty.Previous).ToArray();
        if(marked.Length>0&&editable){
            if(state.Closing){
                var leaving=marked.Where(n=>Meal.Status(run,n) is Duty.Last or Duty.Verify).ToArray();
                closing.Children.Add(WrapText(leaving.Length>0?(Meal.Black?"按本战最终编队确认，随队打完即离队，未部署也算。":"逐人确认。实际参战才离队，未上场保留。"):"清除本战限制，不结算整局。",13,Skin.Second,M(0,5,0,6)));
                var names=V();
                foreach(string who in leaving){
                    bool? done=state.Participated.TryGetValue(who,out var value)?value:null;
                    void Choose(bool fought){
                        if(!Allowed()||!state.Closing)return;
                        state.Participated[who]=fought;LunchRefresh(game);
                    }
                    names.Children.Add(Pair(T(who,14,Skin.Light,true,M(0,6)),H(
                        ActionKey(Meal.Black?"已随队打完":"已参战","参战 "+who,()=>Choose(true),done==true),
                        ActionKey(Meal.Black?"未编入本战":"未上场","未战 "+who,()=>Choose(false),done==false))));
                }
                if(leaving.Length>0){
                    var steps=Scroll(names);steps.MaxHeight=112;closing.Children.Add(steps);
                }
                bool complete=leaving.All(state.Participated.ContainsKey);
                closing.Children.Add(H(ActionKey(complete?"确认本战结束":"请逐人核对","确认结束",()=>{
                    if(!state.Closing||!complete)return;
                    var confirmed=new Dictionary<string,bool>(state.Participated);
                    Save(r=>Meal.FinishDuty(r,confirmed));
                },true,complete),ActionKey("取消","取消结束",()=>{state.ResetChoice();LunchRefresh(game);})));
            }else closing.Children.Add(ActionKey("本战结束…","结束",()=>{state.Closing=true;LunchRefresh(game);}));
        }
        return LunchBlock(Area(head,roster,tail),Area(new Border(),Scroll(right),closing),49);
    }
}
