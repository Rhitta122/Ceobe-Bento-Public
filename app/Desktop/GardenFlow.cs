namespace Tide;

internal static class GardenFlow
{
    internal static void Invalidate(Run r){
        var q=GardenData.Info(r);
        q.Bound=q.GoldChecked=q.ShieldChecked=false;q.LifeCap=null;q.OverLife=null;q.Candles=null;q.OverHope=null;
        q.Exchanges=q.Gilded=0;q.ThirdChosen=false;GardenToss.Reset(r);
        foreach(string s in new[]{"烛火","目标生命值","希望"})r.HudStats.Remove(s);
    }
    internal static bool SameView(Board? a,Board b)=>a?.Garden!=null&&a.Signature()==b.Signature()&&a.nodes.Zip(b.nodes).All(t=>
          Math.Abs(t.First.x-t.Second.x)<.012&&Math.Abs(t.First.y-t.Second.y)<.016);
}
public sealed partial class Shell
{
    int gardenTab,gardenNode=-1,gardenVisit=-1,gardenReview=-1;
    long gardenSeen;
    string gardenTarget="",gardenQuery="",gardenKind="通宝",gardenChoice="";
    bool gardenHold,gardenRite,gardenTeam;int gardenFilter;
    GardenRun Garden=>GardenData.Info(run);
    void ResetGarden(){
        ResetArbor();
        tracedBoard=null;tracedGoal=-1;tracedWay=null;CancelPresentation();gardenSaved=false;stashChoice="pioneer";
        visitShelf=visitIndex=0;visitTerms="";
        ClearGardenLookup();gardenCadence.Reset();gardenSeen=0;gardenTab=0;gardenGoal=2;gardenNode=gardenVisit=gardenReview=-1;gardenFilter=0;gardenRite=gardenTeam=gardenHold=false;
        gardenTarget=gardenQuery=gardenChoice="";gardenRecap=false;gardenHistory=0;gardenIndex=-1;gardenLogLimit=80;gardenKind="通宝";gardenLibraryId=0;gardenPathKey="";gardenAfter=false;
    }
    void ReleaseGardenView(string message){
        gardenHold=false;gardenNode=gardenVisit=-1;gardenSeen=0;
        autoPrev="";live=null;reading=null;lastFrameIsGame=false;
        hudMessage=message;Say(message);
    }
    void VisitGardenDemo(int index,bool game){
        if(!example||run.Done||index<0||index>=gardenExamples.Length)return;
        var next=GardenExample(index);
        ReleaseGardenView("独立演示  ·  "+gardenExamples[index]+"  ·  不计入个人记录");
        GardenChange(game,r=>{
            r.StageId="";r.Take(next);
            var g=GardenData.Info(r);
            // Switching samples restores their starting balances. No reads or
            // purchases are written to a real expedition by these examples.
            SetTickets(r,index==5?10:7,index==5?4:0);
            NoteIngots(r,index==4?57:index==5?62:31);NoteShields(r,15);
            g.Redeemed=index==5?GardenMarket.Gold:0;
            g.LifeCap=index==4?12:null;
            g.Exchanges=g.Gilded=0;g.ThirdChosen=false;g.TossFee=null;
            if(index is 4 or 5)gardenNode=GardenPlan.LitOptions(next).FirstOrDefault(i=>next.nodes[i].type==(index==4?"易与":"故肆"),-1);
        });
    }
    void GardenGo(bool game,int tab){
        if(gardenTab==6&&tab!=6)ClearArborPreview();
        if(tab!=2){gardenSaved=false;CancelPresentation();}
        gardenTab=tab;
        if(game){mode="地图";RefreshHud();}else Nav(0);
    }
    void GardenDraw(bool game){if(game)RefreshHud();else Nav(currentPage);}
    void GardenGrade(bool game,int level){
        if(level==run.Difficulty||level is <-1 or >18||run.Done)return;
        // Neither an old automatic observation nor a single import may
        // serve as the first read at a newly selected difficulty.
        epoch++;gardenCadence.Reset();gardenSeen=0;autoPrev="";reading=null;live=null;
        CancelPresentation();coachOffers=coachNote="";gardenRite=false;
        GardenChange(game,r=>{r.Difficulty=level;if(r.Stash!=null)r.Stash.Slots=null;});
    }
    void GardenChange(bool game,Action<Run> change){
        if(run.Done){Say("请先开始新一局");return;}
        Change(change,!game);
    }
    Board? GardenBoard(){
        if(example&&gardenVisit>=0)return GardenExample(gardenVisit);
        var b=run.Map;return b!=null&&b.floor==run.Floor&&b.Garden!=null&&b.Valid()?b:null;
    }
    static readonly Lazy<Board[]> gardenDemos=new(()=>GardenData.Read<Board[]>("illustrations"));
    static Board GardenExample(int i)=>JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(gardenDemos.Value[i]))!;
    internal static void SeedGarden(Journal store){
        var r=store.Current;
        if(store.Setting("garden-demo")=="1"||r.Steps.Count>0||r.Bag.Count>0)return;
        r.Difficulty=18;
        var g=GardenData.Info(r);g.Flower=true;r.GoldOverride=31;
        foreach(string s in new[]{"电弧","陈","新约能天使","芬","安赛尔"}){
            if(!CoachAdd(r,s,true))continue;BossGuide.SetRank(r,s,s is "芬" or "安赛尔"?1:2);
        }
        g.Guests.AddRange(new[]{"电弧","芬","安赛尔"});
        r.BossGoal="ro5_b_9_a";r.CoachTicket="近卫";
        foreach(var name in new[]{"花-平沙之盾","花-茧成绢","花-烽火台"}){
            var item=Catalog.Items.First(x=>x.name==name);
            r.Bag.Add(new Goods(name,item.type,null,"",item.id));
        }
        r.HudStats["票券"]="7";r.HudStats["护盾"]="15";
        r.Log("演示编队与资源 · 可自由修改");
        foreach(int k in new[]{0,1,3})r.Take(GardenExample(k));
        g.Bound=g.ShieldChecked=g.GoldChecked=true;
        store.Save();store.Set("offline","1");store.Set("garden-demo","1");
    }
    void ApplyGarden(Reading read,bool manual,bool fromFile){
        var prior=live?.Signature();var prevStage=ShownStage()?.id;
        var older=reading?.Map;
        var now=Environment.TickCount64;var recent=gardenSeen>0&&now>=gardenSeen&&now-gardenSeen<=9000;
        string msg=read.Message;reading=read;lastFrameIsGame=!fromFile;live=null;
        if(run.Done||!manual&&gardenHold){
            msg=run.Done?"已结算 · 开始新局后恢复读取":"查阅截图中 · 恢复跟随后再读地图";autoPrev="";gardenSeen=0;
        }else if(read.Map is Board b){
            if(b.template!="sui"||!b.Valid()||!manual&&!b.auto){
                autoPrev="";gardenSeen=0;msg="当前地图证据不足";
            }else{
                string signature=b.Signature();
                bool steady=recent&&autoPrev==signature&&GardenFlow.SameView(older,b)&&!fromFile&&older?.source=="窗口识别";
                b.source=fromFile?"截图导入":manual?"手动读取":"窗口识别";
                if(manual||steady){
                    if(manual){gardenHold=fromFile;gardenVisit=-1;}
                    b.observed=!manual&&steady;
                    GardenAudit.Prepare(run,b,older);
                    if(!fromFile&&target!=null)live=b;
                    if(!manual&&GardenFlow.SameView(run.Map,b))RetainSweep(b);
                    if(!GardenFlow.SameView(run.Map,b)||run.StageId!=""||run.Map?.source!=b.source||b.floor!=run.Floor){
                        gardenNode=-1;
                        Change(r=>{r.StageId="";atlasSweep.Finish(r,b);r.Take(b);},false);
                        if(currentPage==0&&!manual&&!previewHud&&gardenTab is 0 or 3 or 5)Nav(0);
                    }else if(b.Garden is {Anchor:true} first&&run.Map?.Garden is {Anchor:false} present){
                        // A newly confirmed difficulty may authorize the first
                        // forecast on a view we already have. Attach only its
                        // annotations: no new step, no invalidated resources.
                        Change(_=>{present.Anchor=true;present.Forecast=first.Forecast.ToArray();},false);
                        if(currentPage==0&&!previewHud&&gardenTab==0)Nav(0);
                    }
                    sceneKey=GardenData.Area(b.floor);
                    if(manual){gardenNode=-1;GardenGo(false,0);}
                }else if(!fromFile&&recent&&autoPrev!=""&&GardenSlide.Confirm(older,b,now-gardenSeen) is {} strip&&GardenSlide.Adds(run,strip)){
                    Change(r=>r.Steps.Add(new Step(strip.time,"滑动中 · 仅回看路线",strip.floor,r.StageId){glimpse=strip}),false);
                    msg="已记住滑动中的路线 · 位置待停稳确认";
                }else msg="已定位 "+GardenData.Area(b.floor)+" · 等下一帧复核";
                autoPrev=fromFile?"":signature;gardenSeen=fromFile?0:now;
            }
        }else if(read.Match is Stage stage&&Catalog.Stages.Contains(stage)){
            if(manual||recent&&autoPrev==stage.id){
                AcceptStageNote(stage,read);
                if(run.StageId!=stage.id){
                    gardenTarget="";
                    UseStage(stage,true);
                    if(currentPage==0&&!previewHud&&gardenTab==3)Nav(0);
                }
                if(manual){query=stage.name;kind="";selectedStage=stage;Nav(1);}
            }else msg="关名待复核 · "+stage.Label;
            autoPrev=fromFile?"":stage.id;gardenSeen=fromFile?0:now;
        }else{
            autoPrev="";gardenSeen=0;
            if(manual&&read.Ambiguous){
                var s=Catalog.Stages.FirstOrDefault(q=>read.Words.Any(w=>w.text.Trim()==q.name));
                if(s!=null){query=s.name;kind="";selectedStage=s;Nav(1);}
            }else if(manual&&PreviewFamily(read)){msg="核对藏品品级 · 未记入背包";}
            else if(manual&&read.Goods.Length>0){
                gardenQuery=read.Goods[0].name;gardenChoice=read.Goods[0].id;gardenKind=read.Goods[0].type;Nav(2);
            }else if(ObserveCoach(read,manual)&&manual)GardenGo(false,coachView==2?2:4);
        }
        hudMessage=msg;Say(msg);
        if(floating&&mode==""&&(prior!=live?.Signature()||prevStage!=ShownStage()?.id))RefreshHud();
    }
}
