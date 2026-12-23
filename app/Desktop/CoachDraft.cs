using static Tide.V2;
using BG=Tide.BossGuide;
namespace Tide;
public sealed partial class Shell {
    UIElement CoachDraft(bool game,BG.Plan? all){
        string job=run.CoachTicket;
        var card=IceVouchers.Find(job);
        bool dual=card?.Dual==true;
        int mode=Math.Clamp(run.CoachPrice,0,2);
        var offers=BG.ReadOffers(coachOffers,out var errors);
        bool advance=BG.AdvanceMode(coachOffers);
        var budget=DraftGuide.Hope(run);
        string[] jobs=new[]{"全部职业"}.Concat(IceVouchers.Choices).ToArray();
        var jobPick=Pick(job==""?"全部职业":!IceVouchers.Known(job)?"重选职业":job+"券",
            jobs.Select(n=>IceVouchers.Find(n)?.Label??n),i=>{
            coachOffers=coachNote="";Change(r=>{
                r.CoachTicket=i==0?"":jobs[i];if(r.CoachPrice==1)r.CoachPrice=0;
            },!game);
        },dual?132:112);
        var modePick=Pick(advance?"免希望":BG.Modes[mode],BG.Modes,i=>Change(r=>r.CoachPrice=i,!game),BG.Modes[mode].Length>2?114:92);
        modePick.IsEnabled=!advance;
        modePick.ToolTip=advance?"只使用进阶券的实际价格。":dual?
            $"仅{card!.squad}选职业减免。单人实际券价优先。":"职业减免只用于已选中的对应职业券。切换职业后恢复标准。";
        var hope=Input(budget?.ToString()??"","剩余希望，留空表示未知");hope.Width=67;hope.MaxLength=4;
        var offer=Input(coachOffers,"选填。输入券上实际能选的人名，以空格分隔。");
        offer.MaxLength=360;
        offer.Name="CurrentOffers";hope.Name="CurrentHope";
        string quotedHope=hope.Text,quotedNames=offer.Text;
        bool Edited()=>quotedHope!=hope.Text||quotedNames!=offer.Text;
        var problem=WrapText("",12,Amber);problem.Visibility=Visibility.Collapsed;
        void ApplyInput(){
            var value=hope.Text.Trim();
            if(value!=""&&(!value.All(c=>c is >= '0' and <= '9')||!int.TryParse(value,out int v)||v is <0 or >9999)){
                problem.Visibility=Visibility.Visible;problem.Text="希望请填 0 至 9999，留空为未知。";return;
            }
            coachNote="";coachOffers=offer.Text.Trim();
            if(value==(budget?.ToString()??"")){OpenCoach(game,2);return;}
            Change(r=>{
                if(value=="")r.HudStats.Remove("希望");
                else r.HudStats["希望"]=value;
                r.Log(value==""?"希望待核":"校正希望 · "+value);
            },!game);
        }
        foreach(var entry in new[]{hope,offer})entry.KeyDown+=(_,e)=>{
            if(e.Key==System.Windows.Input.Key.Enter){ApplyInput();e.Handled=true;}
        };
        var bar=H(jobPick,MarginOf(modePick,M(6)),T("希望",12,Sub,false,M(10,0,6)),hope);
        var filter=StyleKit.Left(MarginOf(bar,M(0,0,7)),Pair(offer,MarginOf(Pill("重算",ApplyInput,true,true,36,10),M(6))));
        filter.IsEnabled=!run.Done;
        var guide=WrapText(dual?$"{card!.name}  ·  {string.Join(" / ",card.jobs)}。用「姓名=希望」录入券面。仅{card.squad}选职业减免。":advance?"仅限已见的免费进阶券。填实际人名并重算，跨职业先选全部职业。只比较已招且确认为精一的人。":
            "填券面姓名，如「伊内丝 桃金娘=0 +极境」。+ 直升，* 临招，= 后填希望。留空按职业查。",12,Sub,M(0,5,0,4));
        var promote=Pill(advance?"清除进阶券":"免费进阶",()=>{
            if(run.Done||dual&&!advance)return;
            if(advance){offer.Clear();ApplyInput();return;}
            var raw=offer.Text.Trim();
            if(!BG.AdvanceMode(raw))offer.Text=BG.AdvanceTag+" "+raw;
            offer.CaretIndex=offer.Text.Length;
            if(BG.Split(offer.Text).Length>1)ApplyInput();
            else{
                problem.Visibility=Visibility.Visible;
                problem.Text="在「进阶券」后填实际可选人名，按回车或点「重算」。";
            }
        },advance,true,25,8);
        promote.IsEnabled=!run.Done&&(!dual||advance);
        promote.ToolTip="只在当前券明确写明进阶不消耗希望时使用。商店购券免费不能免除招募希望。";
        var desc=Pair(guide,MarginOf(promote,M(9,3,0,4)));
        var views=V();
        foreach(var entry in new[]{hope,offer})entry.TextChanged+=(_,_)=>{
            bool edited=Edited();
            views.IsEnabled=!edited;
            views.Opacity=edited?.48:1;
            problem.Text="券面或希望已修改。按回车或点「重算」后再登记。";
            problem.Visibility=edited?Visibility.Visible:Visibility.Collapsed;
        };
        if(coachNote!="")views.Children.Add(WrapText(coachNote,12,Amber,M(0,0,0,5)));
        if(errors.Length>0)views.Children.Add(WrapText("未使用  ·  "+CoachJoin(errors),12,Amber,M(0,0,0,6)));
        if(!IceVouchers.Known(job))views.Children.Add(WrapText("上次所选券种不可用。请重新选择，本次已停用排序。",12,Amber,M(0,0,0,7)));
        if(dual&&advance)views.Children.Add(WrapText("协议券与免费进阶券请分开核对。点「清除进阶券」或重选职业。",12,Amber,M(0,0,0,7)));
        if(job==""&&mode==1)views.Children.Add(WrapText("职业减免需先选对应职业券。当前暂按标准报价。",12,Amber,M(0,0,0,7)));
        if(all==null){
            views.Children.Add(CoachStrip(V(CoachLabel("先选首领目标和实际难度 N12–15",Mint,15),Gap(6),
                WrapText("关名还没揭晓时，左上角可以先选「二结局」或「三结局」。",13,Ink),
                Gap(8),Pill("返回打法",()=>OpenCoach(game))),true));
        }else{
            bool hasInput=!string.IsNullOrWhiteSpace(coachOffers);
            var learner=hasInput&&!advance&&!dual?TacticTrainer.Load(db):null;
            var options=BG.RankTicket(run,all,job,mode,hasInput?offers:null,learner);
            int count=BG.Available(run).Length;
            var top=options.FirstOrDefault(x=>x.Gains.Length>0&&x.Score>0&&x.Lost.Length==0&&(x.Enough||x.Check));
            string headline;
            if(options.Length==0&&hasInput)headline="券面没有可直接比较的选项";
            else if(advance&&top==null)headline="先看本关需要的天赋与面板增益";
            else if(top==null)headline="优先留希望，核对临招与零希望补位";
            else if(top.Check)headline=$"先核对希望  ·  够 {top.Cost} 再考虑{top.Action}{top.Person.name}";
            else headline=$"优先{top.Action} {top.Person.name}  ·  {top.Pay}";
            var headlineRows=V(Pair(CoachLabel(headline,Mint,15),Pill("编辑干员",()=>OpenCoach(game,1),false,true,26,8)));
            var missing=all.Missing();var fragile=all.Fragile();
            string gap=missing.Length>0?"缺"+CoachJoin(missing):fragile.Length>0?"加强"+CoachJoin(fragile):"核心分工已有对应人选";
            headlineRows.Children.Add(WrapText(count==0?"当前没有已招记录，下方按空队估计。": $"按本局可用 {count} 人判断  ·  "+gap,13,Ink,M(0,2)));
            if(all.Unknown>0)headlineRows.Children.Add(WrapText("未核对的精英阶段按精一估计。若已精二，请先修正名单。",12,Sub,M(0,3)));
            var replay=ReplayHints.Open(all,run);
            foreach(var hint in SamiCombos.Hints(all,run,replay))headlineRows.Children.Add(WrapText(hint,12,Ink,M(0,4)));
            if(dual&&!advance){
                var note=mode==1?$"按{card!.squad}，四星及以上首招减 2，进阶减 1。":mode==2?
                    "按特训分队，只免进阶希望。":"协议券不自带减免。";
                headlineRows.Children.Add(WrapText(note+" 单项报价以券面为准，预备干员只看实际可选项。",12,Sub,M(0,3)));
                if(job=="突击协议"&&IceScouting.Examples("TICKET").Any(e=>e.at==5220)){
                    headlineRows.Children.Add(WrapText("实录里木裂战后才抽到突击协议券。极境进阶 2，玛恩纳进阶 3，选后剩 7。上一战三技能仍锁定。",12,Ink,M(0,4)));
                    var steps=H();
                    foreach(var e in IceScouting.Examples("TICKET").Where(e=>e.at is 5226.533 or 5229.1 or 5474)){
                        var title=e.at==5226.533?"核对券面":e.at==5229.1?"确认结算":"下层技能";
                        steps.Children.Add(MarginOf(Pill(title+"  ↗",()=>Link(e.Url,e.note),false,true,24,6),M(0,0,6,0)));
                    }
                    headlineRows.Children.Add(MarginOf(steps,M(0,4)));
                }
            }
            if(advance&&!dual){
                headlineRows.Children.Add(WrapText("按当前券的 0 希望计算。进阶不额外占编队位置，替补仍需安排上场。",12,Sub,M(0,3)));
                var film=IceScouting.Examples("REST").FirstOrDefault(e=>e.at==4799);
                if(film!=null)headlineRows.Children.Add(MarginOf(Pill("实录   /   科考站三选一   ↗",()=>Link(film.Url,film.note),false,true,24,6),M(0,4)));
            }
            if(!hasInput)headlineRows.Children.Add(WrapText("下方是选券方向，未核对你这张券与账号可用干员。",12,Sub,M(0,3)));
            if(learner!=null){
                int changes=options.Count(p=>p.Learning!=null);
                string learned=!learner.Enabled?"当前使用原评分":changes>0?$"本地学习调整了 {changes} 项 · 只比较同职业、同价的同类招募":
                    !TacticTrainer.SameTarget(run,all)?"选择萨米 N15 的具体首领后可匹配战术权重":"本次沿用原评分 · 没有适用的权重调整";
                headlineRows.Children.Add(MarginOf(Pair(WrapText(learned,12,changes>0?Mint:Sub),
                    Pill("查看权重",()=>OpenCoach(game,6),false,true,25,7)),M(0,4)));
            }
            views.Children.Add(CoachStrip(headlineRows,true));
            if(hasInput){
                string[] excluded=offers.Where(o=>!options.Any(p=>p.Person.name==o.Name)).Select(o=>o.Name).ToArray();
                if(excluded.Length>0)views.Children.Add(WrapText("未参与排序  ·  "+CoachJoin(excluded)+
                    (advance?"。请核对职业筛选、是否已招、精一记录及派遣状态。":"。请核对职业、是否已招或已精二。没有适配技能的也会跳过。"),12,Sub,M(0,0,0,6)));
            }
            var lines=hasInput?options.ToList():options.Take(6).ToList();
            if(!hasInput){
                foreach(var sample in new[]{options.FirstOrDefault(p=>p.Promote),options.FirstOrDefault(p=>p.Cost==0),
                            options.FirstOrDefault(p=>!p.Enough&&!p.Check)}){
                    if(sample!=null&&!lines.Contains(sample))lines.Add(sample);
                }
            }
            foreach(var pick in lines){
                var a=pick.Person;var play=pick.Skill;
                string title=$"{a.name}   {a.job}   ·   {pick.Action}   {pick.Pay}"+(pick.PriceSet?"  券面":"");
                string note=pick.Promote&&BG.Rank(run,a.name)<0?"先确认尚未精二。":"";
                var detail=V(CoachLabel(title,pick==top?Mint:pick.Check||!pick.Enough?Amber:Ink,14),
                    WrapText(pick.NoNewSkill?"未确认新技能带来的补强，单看天赋与属性。":pick.Why+"   /   "+play.Title,13,Ink,M(0,2)),
                    WrapText(note+play.tip,12,Sub,M(0,3)));
                if(a.name=="真言"&&!pick.NoNewSkill&&play.slot is 2 or 3){
                    var point=IceReach.Info?.actors.GetValueOrDefault("真言")?.skills.FirstOrDefault(t=>t.slot==play.slot&&t.Natural);
                    if(point!=null){
                        var seven=point.At(7);
                        detail.Children.Add(WrapText($"七级{point.name}初始差 {seven.need-seven.initial} 技力。"+
                            (play.slot==3?(pick.Promote?"进阶后才能选三技能。":"先确认券面标明可直升。"):"精一可用。借来的干员也要看本局编队里的技能锁。"),12,Mint,M(0,4)));
                    }
                    if(hasInput&&run.Difficulty==15&&!advance&&job=="术师"){
                        var observed=IceScouting.Examples("MANTRA").ToDictionary(e=>e.at);
                        var steps=new[]{(24.0,"助战面板"),(52.0,"本局上锁"),(556.45,"进阶 3"),(559.016,"余 6"),(930.0,"七级三技能")};
                        if(steps.All(t=>observed.ContainsKey(t.Item1))){
                            var panel=new Border{Visibility=Visibility.Collapsed};
                            var citations=new WrapPanel();
                            foreach(var (at,label) in steps){
                                var shot=observed[at];
                                citations.Children.Add(MarginOf(Pill(label+" ↗",()=>Link(shot.Url,shot.note),false,true,24,6),M(0,4,4,0)));
                            }
                            panel.Child=V(WrapText("N15 实录   /   真言助战面板精二 90，入队精一 80。后用术师券花 3 希望进阶，9 剩 6，人数仍是 6。打木裂时使用三技能。是否值得进阶，还要比较本局的清线和反隐需求。",12,Sub,M(0,4)),citations);
                            detail.Children.Add(MarginOf(Pill("实录   ·   助战与进阶",()=>panel.Visibility=panel.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible,false,true,25,7),M(0,5)));
                            detail.Children.Add(panel);
                        }
                    }
                }
                if(pick.Promote&&BG.Rank(run,a.name)==1&&play.slot==3&&play.phase==2&&!pick.NoNewSkill&&a.name is "艾拉" or "纯烬艾雅法拉"){
                    var eta=IceReach.Info?.actors.GetValueOrDefault(a.name)?.skills.FirstOrDefault(k=>k.slot==3&&k.Natural);
                    if(eta!=null){
                        int GapAt(int n)=>eta.At(n).need-eta.At(n).initial;
                        string specific=a.name=="艾拉"?"有合适的地雷位再考虑。确认脆弱命中后接爆发，40 发弹药另算。":
                            "两路同时有压力时可开 50 秒全场治疗。仅守一路时，先比较一技能常驻治疗。";
                        detail.Children.Add(WrapText($"精二解锁「{eta.name}」。初始差 {GapAt(7)} 技力（7 级）或 {GapAt(10)} 技力（专三）。"+specific,12,Mint,M(0,4)));
                        if(!advance&&hasInput&&run.Difficulty==15&&(a.name=="艾拉"&&job=="破坏协议"||a.name=="纯烬艾雅法拉"&&job=="医疗")){
                            var observed=IceScouting.Examples("CHAIN").ToDictionary(e=>e.at);
                            if(observed.Count==10&&new[]{5102.433,5130.6,5131.6,5228}.All(observed.ContainsKey)){
                                var expander=new Border{Visibility=Visibility.Collapsed};
                                var marks=new WrapPanel();
                                foreach(var (t,label) in new[]{(5102.433,"协议券"),(5130.6,"购券 4 锭"),(5131.6,"医疗券"),(5228.0,"上阵核对")}){
                                    var point=observed[t];
                                    marks.Children.Add(MarginOf(Pill(label+" ↗",()=>Link(point.Url,point.note),false,true,24,5),M(0,4,5,0)));
                                }
                                expander.Child=V(WrapText("N15 实录   /   先用破坏协议券进阶艾拉，13 希望剩 10。下一层花 4 锭买医疗券，再用 3 希望进阶纯烬艾雅法拉。仍有 24 名干员，下次编队两人都选三技能。未见货架时别预支第二张券。",12,Sub,M(0,5)),marks);
                                detail.Children.Add(MarginOf(Pill("实录   ·   两次进阶",()=>expander.Visibility=expander.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible,false,true,25,7),M(0,5)));
                                detail.Children.Add(expander);
                            }
                        }
                    }
                }
                if(pick.Promote&&(a.name is "Stormeye" or "极境" or "玛恩纳")){
                    string reason=a.name switch{
                        "极境"=>"无模组、未强化天赋时，精二让在场狙击费用再减 1，开技时对狙击的攻速加成从 10 到 20。先看本局是否要接着下狙击。",
                        "Stormeye"=>"「风坠」触发率由 15% 升至 25%，仍有随机性。短窗内别把触发算成必定。",
                        _=>"精二解锁「未照耀的荣光」。若要靠三技能处理短窗，先核对能否提前部署和蓄力。"};
                    detail.Children.Add(WrapText(reason,12,Mint,M(0,4)));
                    detail.Children.Add(MarginOf(Pill("PRTS   ↗",()=>Link("https://prts.wiki/w/"+Uri.EscapeDataString(a.name),a.name+" · 国服技能与天赋"),false,false,24,6),M(0,4)));
                }
                if(pick.Temporary&&IceScouting.Examples("LOAN").FirstOrDefault(e=>e.at==5285.567) is {} exampleLoan)
                    detail.Children.Add(MarginOf(Pill("临招与实际上阵   ↗",()=>Link(exampleLoan.Url,exampleLoan.note),false,true,24,6),M(0,5)));
                var tailored=pick.NoNewSkill?"":IceLessons.Guidance(pick,all,hasInput);
                if(tailored.Length>0){
                    detail.Children.Add(WrapText(tailored+(pick.Enough?" 按自然回技、无额外加成估算。":""),12,pick.Enough?Mint:Sub,M(0,4)));
                    if(pick.Enough&&IceLessons.Library!=null)detail.Children.Add(SnowEvidence(play.slot));
                }
                var pairing=hasInput&&!advance&&!dual&&!pick.NoNewSkill?TrainedCoach.Pairing(run,pick):"";
                if(pick.Learning is {} score)detail.Children.Add(WrapText(
                    $"抓位分 {score.Original} → {pick.Score}（{score.Learned.Signed}）  ·  "+score.Learned.Reason,13,Mint,M(0,5)));
                if(pairing!="")detail.Children.Add(WrapText(pairing,12,Sub,M(0,3)));
                var example=hasInput&&!advance&&!pick.NoNewSkill?replay.Draft(all,run,pick,underTeamNotes:true):"";
                if(example!="")detail.Children.Add(WrapText(example,12,Mint,M(0,3)));
                if(hasInput&&!pick.NoNewSkill&&TacticLibrary.Ticket(replay,all,run,pick) is {} tactic){
                    var view=Pill("看战术  ›",()=>{if(!Edited())ShowTactic(game,tactic,2);},false,true,25,7);
                    var approved=TacticAddons.Load(db).Approved(tactic);
                    view.ToolTip=approved.Summary;
                    detail.Children.Add(MarginOf(Pair(WrapText(tactic.stage+" · "+approved.Summary,12,Sub),view),M(0,5)));
                }
                if(hasInput&&!pick.NoNewSkill&&TrialTeam(all,pick,Edited) is {} preview)detail.Children.Add(preview);
                var confirm=Pill(pick.Promote?"已进阶":"已招到",()=>{
                    if(Edited()||!pick.Enough||run.Done)return;
                    coachOffers="";coachNote="";coachView=1;
                    Change(r=>{
                        if(BG.Confirm(r,pick)){
                            coachNote="已记 "+a.name+"。"+(pick.Cost>0?"请按结算后的实际希望重新填写。":"");
                            coachInbox.Remove(a.name);
                        }
                    },!game);
                },false,true,28,8);
                confirm.IsEnabled=pick.Enough&&!run.Done;
                confirm.ToolTip=pick.Enough?"游戏中已完成后点选。只修改本局记录，付费招募后需重新核对希望。":"先按实际剩余希望或券价重算。亦可去本局干员手动登记。";
                PickArt.Lead(detail,PickArt.Face(a.name,43,pick.NoNewSkill?null:play.slot),2);
                views.Children.Add(CoachStrip(Pair(detail,MarginOf(confirm,M(8))),pick==top));
            }
        }
        return Area(V(filter,desc,problem),Scroll(views),WrapText("付费招募以券面为准。直升与临招请手动标明。只给建议，不操作游戏。",12,Sub,M(0,5)));
    }
}
