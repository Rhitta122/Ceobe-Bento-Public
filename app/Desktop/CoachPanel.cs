using WL=Tide.WindowsList;
using static Tide.V2;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell {
    int coachView;
    bool coachTeam;
    string coachOffers="",coachSearch="",coachNote="",coachAlbum="";
    readonly Dictionary<string,string> coachInbox=new();
    string[] coachSquad=Array.Empty<string>();
    bool coachReplace;
    int? coachExpected,coachStrips;
    void ClearCoach(){
        ForgetFormation();
        weightTab=weightPage=0;
        ClearTactics();
        ClearCommunity();
        coachView=0;coachTeam=coachHistory=false;coachOffers=coachSearch=coachNote=coachAlbum="";
        coachInbox.Clear();coachSquad=Array.Empty<string>();coachReplace=false;coachExpected=coachStrips=null;
    }
    void OpenCoach(bool game,int view=0){
        if(view!=coachView)coachNote="";
        coachView=view;
        if(Catalog.Sui){GardenGo(game,view==1?4:view==2?2:3);return;}
        if(Catalog.Sarkaz){StoryGo(game,view==1?2:view==2?3:4);return;}
        ShowIcePanel(game,6);
    }
    void AddReading(RosterReader.Result shot,bool manual){
        if(run.Done)return;
        if(shot.Contact){
            if(manual)coachNote=shot.ContactSummary;
            return;
        }
        if(shot.Source==RosterReader.AssistantView){
            if(manual)coachNote="这是小刻的助手页面。请切到游戏的编队或招募页面，再读取名单。";
            return;
        }
        if(manual&&coachReplace){coachSearch="";coachReplace=false;}
        if(shot.Source=="招募列表"){
            if(manual){
                coachOffers=string.Join("、",shot.Names);
                coachNote=shot.Names.Length==0?"没有读到券面名字。可以手填。":"读到招募列表，仅供比较。请校对价格、漏字与临招标志。";
                coachView=2;
            }
            return;
        }
        if(shot.Source=="编队"&&shot.Eligible&&shot.Names.Length>=2){
            // Keep the last actual card, never a union of successive lineups.
            foreach(var old in coachInbox.Where(p=>p.Value=="编队").Select(p=>p.Key).ToArray())coachInbox.Remove(old);
            coachSquad=shot.Names.Distinct().ToArray();coachExpected=shot.Expected;coachStrips=shot.Strips;
        }
        if(shot.Eligible||manual){
            foreach(string name in shot.Names){
                if(coachInbox.Count>=32)break;
                if(shot.Source!="编队"&&BG.Members(run).Contains(name))continue;
                if(!run.Team.Any(n=>BG.Canon(n)==name))coachInbox[name]=shot.Source;
            }
        }
        if(manual){
            coachView=1;coachReplace=false;
            coachNote=shot.Review?.Note??(shot.Names.Length>0?shot.Source+" · 请核对姓名，确认后才记入本局。":"没读到完整姓名。请停在编队页，或手填已招干员。");
            if(shot.Source is "获得或进阶" or "入队"&&shot.Names.Length==1&&BG.Members(run).Contains(shot.Names[0]))
                coachNote=shot.Names[0]+" 已在本局，若已进阶请核对精英阶段。";
        }
    }
    bool ObserveCoach(Reading read,bool manual){
        if(read.Map!=null||read.Match!=null||read.Event!=""||read.Prompt!=""||read.Ambiguous||run.Done)return false;
        var shot=read.RosterCandidates??RosterReader.Identify(read.Words,read.Width,read.Height,manual);
        if(shot.Contact)return false;
        if(shot.Eligible||manual&&shot.Names.Length>0&&(shot.Source=="招募列表"||(Catalog.Sarkaz||Catalog.Sui||iceTab==6)&&currentPage==0&&read.Goods.Length==0)){
            AddReading(shot,manual);return true;
        }
        return false;
    }
    async Task ReadCoach(bool game){
        if(busy){Say("正在读取上一帧，请稍后再试。");return;}
        if(example||target==null||!WL.Alive(target)||WL.IsIconic(target.Handle)){
            coachNote="没有可读取的游戏窗口。可在主窗口导入完整截图，或手填姓名。";
            OpenCoach(game,coachView);return;
        }
        var t=target;var key=epoch;var owner=run;string teamTopic=Catalog.Topic;busy=true;manualEpoch=key;
        try{
            var image=await GrabGame(t,manual:true);
            if(image==null)throw new InvalidOperationException();
            var shot=await Task.Run(async()=>await RosterReader.ReadFrame(image,await LocalVision.Read(image),true));
            if(key!=epoch||closed||!WL.Alive(t)||owner!=run||teamTopic!=Catalog.Topic||run.Done)return;
            VerifyWindow(t);
            WindowAvailable();
            if(shot.Contact){
                receipts.Interrupt();formationEvidence.BreakSlots();
                RememberLunch(shot);coachNote=shot.ContactSummary;OpenCoach(game,coachView);return;
            }
            shot=CheckReceipt(CheckFormation(shot,false),false);
            if(shot.Source=="到达待核"){coachNote="请到本局参谋的招募页核实这次到达。";OpenCoach(game,1);return;}
            if(shot.Source=="编队待核"){coachNote=formationNote;OpenCoach(game,1);return;}
            RememberLunch(shot);
            AddReading(shot,true);
            if(shot.Source!=RosterReader.AssistantView)coachView=shot.Source=="招募列表"?2:1;
        }catch(Exception ex)when(ex is not OutOfMemoryException){
            if(key==epoch&&!closed&&owner==run&&t==target){
                formationEvidence.BreakSlots();
                if(ex is GameCapture.FrameSizeException)WindowProblem("取图失败 · "+ex.Message);
                coachNote=ex is GameCapture.FrameSizeException?ex.Message:"没有取得清晰画面。可重新读取或手动填写。";
            }
        }
        finally{
            manualEpoch=null;busy=false;
            if(key==epoch&&!closed&&owner==run&&t==target){
                nextCapture=Environment.TickCount64+1900;
                if(!focused||!autoScan)capture?.Reset();
            }
        }
        if(!closed&&key==epoch&&owner==run&&(Catalog.Sarkaz||Catalog.Sui||iceTab==6))OpenCoach(game,coachView);
    }
    static string CoachJoin(IEnumerable<string> parts,string fallback="暂未记录"){
        var joined=string.Join("、",parts);return joined==""?fallback:joined;
    }
    static Border CoachStrip(UIElement child,bool active=false,int pad=10){
        var box=Boxed(child,active?"#ED17373F":"#D9101A22",0,pad,M(0,0,4,7));
        box.BorderBrush=C(active?Mint:"#415662");box.BorderThickness=M(3,0,0,0);
        return box;
    }
    static TextBlock CoachLabel(string text,string shade=Ink,int size=14){
        var result=WrapText(text,size,shade);result.FontWeight=FontWeights.SemiBold;return result;
    }
    UIElement CoachPage(bool game){
        var goal=BG.Resolve(run);
        string[] names=BG.Members(run);
        bool active=BG.Active(run);
        bool inTeam=coachTeam&&run.Team.Count!=0;
        var all=goal!=null&&active?BG.Build(run,goal):null;
        var shown=inTeam&&all!=null?BG.Build(run,goal!,true):all;
        int current=Math.Max(0,Array.IndexOf(BG.Goals,run.BossGoal));
        var targets=Pick(BG.Labels[current],BG.Labels,i=>{
            ClearCommunity();
            coachAlbum="";coachHistory=false;Change(r=>{r.BossGoal=BG.Goals[i];r.Log("首领目标 · "+BG.Labels[i]);},!game);
        },130);
        var nav=new WrapPanel();
        var choices=new[]{"打法","本局干员 "+names.Length+(coachInbox.Count>0&&!run.Done?" · 待核":""),"下一张券","实战时码","影语集","战术库","抓位学习"};
        for(int i=0;i<choices.Length;i++){
            int k=i;nav.Children.Add(Pill(choices[i],()=>OpenCoach(game,k),coachView==i,true,30,10));
        }
        var balance=T("希望  "+(DraftGuide.Hope(run)?.ToString()??"待核"),13,Mint,true,M(8,0,10,0));
        var title=Pair(StyleKit.Left(MarginOf(targets,M(0,0,11)),nav),H(balance,Pill("识别名单",()=>_=ReadCoach(game),false,true,30)));
        string notice=run.Done?"本局已结算。新建探索后可记录新的编队。":
            !active?BG.Difficulty(run.Difficulty):goal==null?"选择二或三结局提前备队。选「跟随关卡」会在读到首领关名后给出对应打法。":
            goal.Name+"  ·  "+(goal.Follows&&goal.Known?"跟随本局关卡":goal.Known?"手选目标":"按两种图共同备队")+"   /   N"+run.Difficulty+"  "+BG.Difficulty(run.Difficulty);
        if(coachView==4)notice="影语集  ·  萨米 N15 公开阵表与实战。选好关卡后，可对照本局已招干员或当前编队。";
        if(coachView==5)notice=$"战术库  /  萨米 N15    ·    {TacticLibrary.All.Length} 条实战记录    ·    {TacticLibrary.All.Count(x=>x.Brief)} 条 API 速读    ·    搜索干员、别名、位置或笔记";
        if(coachView==6)notice="抓位学习   /   萨米 N15   ·   仅在本机更新   ·   公开样本反映复盘中的部署频率，个人反馈反映实际帮助。";
        var sent=names.Where(n=>BG.Away(run,n)).ToArray();
        if(sent.Length>0)notice="侦察中 · "+CoachJoin(sent)+"。本局建议暂不计入。归队后请在「本局干员」确认并核对练度。";
        var caption=MarginOf(WrapText(notice,12,coachView>=4||active&&goal!=null?Sub:Amber),M(1,7,1,10));
        UIElement content=coachView switch{
            1=>CoachRoster(game,names),2=>CoachDraft(game,all),3=>CoachCases(game,goal),4=>CoachCommunity(game),
            5=>TacticPanel(game,shown),6=>LearningWeights(game,shown),_=>CoachFight(game,shown,goal)
        };
        return Area(V(title,caption),content);
    }
}
