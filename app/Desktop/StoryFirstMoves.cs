using SC=Tide.StoryCoach;
using static Tide.V2;
namespace Tide;

public sealed partial class Shell
{
    string storyScenario="";
    int storyBuff,storyStatus;
    int? storyStartDp;
    bool storyOpen;
    static readonly string[] StoryBuffs={"","未使用","启蒙","佣兵","内战","其他"};
    static readonly string[] EntryLabels={"按地图读数","清晰入场","混乱入场"};
    static readonly string[] BuffTags={"灵感待核","没用灵感","末次 · 启蒙","末次 · 佣兵","末次 · 内战","末次 · 其他"};
    static string LimitStamp(Run r,Stage target){
        var e=new SarkazEffects(r,r.Map?.floor??r.Floor);
        return string.Join("|",r.Id,r.Floor,target.id,r.Difficulty,e.Settings.BandId,e.Settings.Era,
            e.Settings.EmergencyChannel,StoryOpening.Slots(e,""),r.Map?.Signature()??"");
    }
    void ClearOpening(){
        storyScenario="";storyBuff=storyStatus=0;storyStartDp=null;storyOpen=false;
    }
    // Both the opening planner and the ending assistant require the same explicit field reading.
    internal static int StoryLimitFor(Run r,Stage target)=>
        r.DeploymentLimit is >=1 and <=15 && r.Sarkaz?.LimitAt==LimitStamp(r,target)?r.DeploymentLimit:0;
    int ActiveLimit(Stage target){
        var id=LimitStamp(run,target);
        if(id!=storyScenario){ClearOpening();storyScenario=id;}
        return StoryLimitFor(run,target);
    }
    UIElement StoryFirstMoves(bool game,SC.Plan plan,int cap,Button choose){
        var order=StoryOpening.Assess(run,plan,StoryBuffs[storyBuff],storyStatus,storyStartDp,cap>0?cap:null)!;
        var heading=Pair(FieldTitle("排起手","FIRST WAVE"),
            Pill(storyOpen?"收起试算":"核费用与部署位",()=>{storyOpen=!storyOpen;RedrawStory(game);},storyOpen,true,28,8));
        var layout=V(heading,WrapText(order.Lead,13,Ink,M(0,6,0,4)));
        string head=(storyStartDp.HasValue?"手填":"表内")+"起始 "+order.Starting+" 费　"+
            (cap>0?"实战上限 "+order.Limit+" 人":"试算 "+order.Limit+" 位，实战上限待核");
        if(storyStatus!=0||storyBuff!=0)head+="　"+EntryLabels[storyStatus]+" · "+BuffTags[storyBuff];
        layout.Children.Add(WrapText(head,12,Sub));
        if(storyOpen){
            layout.Children.Add(WrapText("填开场下人前的部署上限。先核年代、应急管道、藏品和灵感，别填编队人数或中途剩余位。",12,Sub,M(0,4,0,1)));
            layout.Children.Add(Gap(5));
            layout.Children.Add(Choices(
                Pick(EntryLabels[storyStatus],EntryLabels,i=>{storyStatus=i;RedrawStory(game);},125),
                Pick(BuffTags[storyBuff],BuffTags,i=>{storyBuff=i;RedrawStory(game);},119),
                choose,
                PickN("起始费",storyStartDp,0,99,n=>{storyStartDp=n;RedrawStory(game);},true,111),
                Pill("重置试算",()=>{storyBuff=storyStatus=0;storyStartDp=null;RedrawStory(game);},false,true,29,7)));
            layout.Children.Add(WrapText(order.EntryEffect+"。只按最后生效的灵感算。变更试算不会动背包和路线。",12,Sub,M(0,2,0,4)));
            if(order.Warning!="")layout.Children.Add(WrapText(order.Warning+"。",12,Amber,M(0,2,0,5)));
            if(order.Rows.Length>0){
                layout.Children.Add(WrapText("首部署按精英等级和潜能范围估算。职业减费已计，天赋、模组、重部署和关卡特例看实战。",12,Sub,M(0,2,0,6)));
                if(order.Core.Length>0){
                    var roles=string.Join("、",order.Core.Select(v=>v.Name+(v.Slots==2?"（含召唤位）":"")));
                    layout.Children.Add(WrapText("留场搭配　"+roles,13,Mint,M(0,3,0,4)));
                    layout.Children.Add(WrapText($"共占 {order.Core.Sum(p=>p.Slots)} 位，其他召唤物另留位置。按职责搭配，出场次序看第一波。",12,Sub));
                }
                if(order.Gap.Length>0)layout.Children.Add(WrapText("留场缺口　"+string.Join("、",order.Gap)+"。可换位或补招。",12,Amber,M(0,4,0,3)));
                layout.Children.Add(Rule(7));
                foreach(var item in order.Rows){
                    bool core=order.Core.Contains(item);
                    string detail=(item.Dp?"回费 · ":"")+item.Cost+" · "+item.Wait;
                    var q=Pair(WrapText(item.Name+(item.Pick.Uncertain?" 待核":""),12,core?Mint:Ink),T(detail,12,item.Delay>0?Amber:Gray));
                    layout.Children.Add(MarginOf(q,M(0,2,0,3)));
                }
            }
            layout.Children.Add(Choices(
                StoryStamp("凉笙づ · 开局多一名先锋","https://www.bilibili.com/video/BV1fVikBgEJm/?p=6",8163.5,"洞天福地紧急，寻澜、晓歌、冬时"),
                StoryStamp("砾两次实付 20","https://www.bilibili.com/video/BV1fVikBgEJm/?p=1",34008,"不容拒绝第三场。读部署格和费用，不把选位当落地。")));
        }
        return Boxed(layout,"#DC101722",0,10,M(0,4,0,7));
    }
}
