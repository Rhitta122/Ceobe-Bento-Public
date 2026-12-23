using static Tide.V2;
using BG=Tide.BossGuide;
using SC=Tide.StoryCoach;
using SL=Tide.StoryLibrary;
namespace Tide;

public sealed partial class Shell
{
    static string StoryStageTitle(Stage st)=>st.name+(st.note.Contains("莲座")?" · 莲座":st.kind=="紧急"?" · 紧急":"");
    SC.Plan StoryPlan(bool team=false)=>SC.Match(run,SC.Resolve(run,storyGoal),team);
    Button StoryTarget(bool game,Stage current){
        var names=SarkazData.Stages.Value.OrderByDescending(x=>x.kind=="首领"||x.name=="轻舟共渡")
            .ThenByDescending(x=>x.name==current.name).ThenBy(x=>x.floors.FirstOrDefault()).ToArray();
        var pick=Pick((storyGoal==""?"随局 · ":"")+StoryStageTitle(current),
            new[]{"跟随本局"}.Concat(names.Select(StoryStageTitle)),i=>{
            storyGoal=i==0?"":names[i-1].id;storyCase=storySearch="";RedrawStory(game);
        },204);
        pick.ToolTip="可固定关卡来提前备战。跟随时优先看当前已确认关卡，再看结局目标。";
        return pick;
    }
    static string StoryNeed(SC.Plan p)=>p.Missing.Length==0?"主要职责已齐，核对练度和费用":"先补  "+string.Join(" · ",p.Missing);
    Button StoryStamp(string label,string url,double seconds,string desc){
        var b=Pill(label+" "+SL.Clock(seconds),()=>Link(SL.At(url,seconds),desc),false,false,26,6);
        b.ToolTip=desc;return b;
    }
    UIElement StoryDraft(bool game){
        var plan=StoryPlan();
        string job=BG.Jobs.Contains(run.CoachTicket)?run.CoachTicket:"";
        var tickets=BG.ReadOffers(coachOffers,out var errors);
        int? budget=DraftGuide.Hope(run);
        var jobs=new[]{"全部职业"}.Concat(BG.Jobs).ToArray();
        var pick=Pick(job==""?"全部职业":job+"券",jobs,i=>{
            coachOffers=coachNote="";StorySave(game,r=>r.CoachTicket=i==0?"":jobs[i]);
        },112);
        var hope=Input(budget?.ToString()??"","可用希望");hope.Width=70;hope.MaxLength=4;hope.Name="CurrentHope";
        var typed=Input(coachOffers,"按券面输入人名，空格分隔");typed.MaxLength=360;typed.Name="CurrentOffers";
        var old=typed.Text;var oldHope=hope.Text;
        var body=V();
        var error=WrapText("",12,Amber,M(0,4));error.Visibility=Visibility.Collapsed;
        bool Edited()=>typed.Text!=old||hope.Text!=oldHope;
        void Apply(){
            if(run.Done)return;
            string val=hope.Text.Trim();
            if(val!=""&&(!int.TryParse(val,out int h)||h is <0 or >9999||!val.All(c=>c is >='0' and <='9'))){
                error.Text="希望需为 0 至 9999。留空按未知计算。";error.Visibility=Visibility.Visible;return;
            }
            coachOffers=typed.Text.Trim();coachNote="";
            if(val==oldHope){RedrawStory(game);return;}
            StorySave(game,r=>{
                if(val=="")r.HudStats.Remove("希望");else r.HudStats["希望"]=val;
                r.Log(val==""?"希望待核":"校正希望 · "+val);
            });
        }
        foreach(var box in new[]{typed,hope}){
            box.TextChanged+=(_,_)=>{
                bool stale=Edited();body.IsEnabled=!stale;body.Opacity=stale?.55:1;
                error.Text="请按回车或点重算，更新推荐后再登记。";
                error.Visibility=stale?Visibility.Visible:Visibility.Collapsed;
            };
            box.KeyDown+=(_,ev)=>{if(ev.Key==System.Windows.Input.Key.Enter){Apply();ev.Handled=true;}};
        }
        var controls=StyleKit.Left(H(pick,T("希望",13,Sub,false,M(10,0,6)),MarginOf(hope,M(0,0,8))),
            Pair(typed,MarginOf(Pill("重算",Apply,true,true,35),M(6))));
        controls.IsEnabled=!run.Done;
        bool filtered=!string.IsNullOrWhiteSpace(coachOffers);
        var rows=SC.Rank(run,plan,job,filtered?tickets:null);
        var band=SarkazData.Attributes.Value.GetValueOrDefault(Story.BandId);
        var header=Pair(StoryTarget(game,plan.Target),H(
            Pill("识别券面",()=>{coachView=2;_=ReadCoach(game);},true,true),
            Pill("本局已招 "+BG.Members(run).Length,()=>StoryGo(game,2),false,true),
            Pill("看打法",()=>StoryGo(game,4),false,true)));
        var head=V(header,WrapText(StoryNeed(plan),14,Mint,M(0,6,0,8)),controls,
            WrapText("例  伊内丝  +寻澜  *砾  晓歌=0     + 直升，* 临招，= 改价。留空按职业查，核对券面再登记。",12,Sub,M(0,4,0,3)),error);
        if(coachNote!="")body.Children.Add(WrapText(coachNote,12,Amber,M(0,2,0,4)));
        if(errors.Length>0)body.Children.Add(WrapText("未使用  "+CoachJoin(errors),12,Amber,M(0,2,0,5)));
        if(filtered){
            var skipped=tickets.Where(t=>!rows.Any(q=>q.Actor.name==t.Name)).ToArray();
            if(skipped.Length>0)body.Children.Add(WrapText("职业、形态、精英等级或对空条件不合  "+CoachJoin(skipped.Select(x=>x.Name)),12,Amber));
        }
        var top=rows.FirstOrDefault(x=>x.Enough&&!x.CheckRank&&x.Loses.Length==0&&x.Adds.Length>0);
        string hint=top==null?rows.Any(x=>x.CheckRank&&x.Adds.Length>0)?"先在本局队伍核对可进阶人选的练度":
            rows.Any(x=>x.Verify&&x.Adds.Length>0)?"能补缺的人选还需核对价格或希望":
            rows.Any(x=>x.Enough)?"暂无明确补缺，比较进阶和留希望":
            rows.Any(x=>x.Verify)?"有价格或余额待核，先查希望":"可用希望不足，考虑留券或放弃":
            $"优先看 {top.Actor.name} · {top.Verb}   补{string.Join("、",top.Adds)}";
        if(rows.Length==0)hint="没有可用人选，核对职业、已招和技能。";
        var side=V(StoryStrip("本次判断",hint),Gap(8),
            StoryStrip(band?.name??"分队未选","4★ 首招 0，5★ 从 N13 起 3，6★ 从 N15 起 7。常规进阶分别为 1、1、3。"+(band?.desc??"按常规报价。")) ,
            Gap(8),StoryStrip("核对券面","首次职业直升请用 + 标明。阿米娅形态和特殊价格请用 = 输入。未知精英等级按最高精一估计，进阶前到本局队伍核对。",Amber),
            Gap(8),StoryStrip("录像依据","同一投稿同一干员一次。年度开发样本仅小幅调整同类人选。比赛、无藏挑战和留出稿不参与排序。",Sub));
        foreach(var q in rows.Take(filtered?rows.Length:24)){
            string n=q.Actor.name;
            string label=q.CheckRank?"去核练度":q.Verify?"待核希望":q.Enough?"登记"+q.Verb:"希望不足";
            var accept=Pill(label,()=>{
                if(q.CheckRank){StoryGo(game,2);return;}
                if(Edited()||run.Done)return;
                var refreshed=SC.Rank(run,StoryPlan(),job,filtered?tickets:null).FirstOrDefault(v=>v.Actor.name==n);
                if(refreshed==null||refreshed.Price!=q.Price||refreshed.Verb!=q.Verb||refreshed.Left!=q.Left){
                    coachNote="本局信息已变化，请重新核对。";RedrawStory(game);return;
                }
                StorySave(game,r=>{
                    if(SC.Confirm(r,refreshed)){
                        coachOffers="";coachNote="已登记"+q.Verb+" · "+n+(q.Price>0?"，请补录剩余希望。":"");
                    }else coachNote="登记条件已变化，请核对队伍和希望。";
                });
            },q==top,true,30,9);
            accept.IsEnabled=!run.Done&&(q.Enough||q.CheckRank);
            accept.ToolTip="仅记录实际已选，保留现有出战编队。";
            string gain=q.Adds.Length>0?"补"+string.Join("、",q.Adds):"备选";
            if(q.Pairing!="")gain+=" · "+q.Pairing;
            if(q.Loses.Length>0)gain+=" · 此技能会缺"+string.Join("、",q.Loses);
            var info=V(Pair(T(n+"   "+q.Actor.stars+"★ "+q.Actor.job+" · "+q.Verb,15,Ink,true),
                H(T(q.Pay,12,q.Enough?Mint:Amber,false,M(0,0,8)),accept)),
                WrapText(q.Skill.Label+"　"+gain+"　"+q.Skill.Tip,12,q.Loses.Length==0?Sub:Amber));
            if(q.Frequency is SL.Frequency f){
                var evidence=(q.Promote?f.Advanced:f.Taken).FirstOrDefault()??f.Fought.FirstOrDefault();
                if(evidence!=null)
                    info.Children.Add(Pair(T($"核对稿数  首招 {f.Taken.Length} · 进阶 {f.Advanced.Length} · 编队 {f.Fought.Length}",12,Sub),
                        StoryStamp(evidence.Text,evidence.Video.url,evidence.Time,evidence.Video.title)));
            }
            PickArt.Lead(info,PickArt.Face(n,44,q.Skill.Uncertain?null:q.Skill.Slot),2);
            body.Children.Add(CoachStrip(info,q==top));
        }
        if(rows.Length>24&&!filtered)body.Children.Add(WrapText("先列 24 人。填入实际候选可查完整券面。",12,Sub));
        return Area(head,Split(Scroll(body),Scroll(side),268));
    }
}

