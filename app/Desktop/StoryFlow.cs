namespace Tide;

public sealed partial class Shell
{
    readonly SarkazMemory storyTrace=new();
    int storyTab,storySlot=-1,storyLink=-1,storyColumn,storyRow;
    bool storyHold,storyEditing,storyLearn;
    string storyNote="",storyItem="",storyGoal="",storyCase="",storySearch="";
    void ResetStory(){
        ClearStorySlide();
        storyTrial=null;
        storyTrace.Reset();ClearOpening();storyOffsets.Clear();storyTab=storyColumn=storyRow=0;storySlot=storyLink=-1;
        storyHold=storyEditing=storyCatalog=storyEconomical=false;storyFilm="";storyRunId=0;storyVisit=-1;
        storyNote=storyItem=storyOther=storyGoal=storyCase=storySearch="";
    }
    // The in-game surface and the desk are rebuilt independently. Keep the
    // reader at the same paragraph only while the subject remains the same.
    readonly Dictionary<(bool,string),(string subject,double top)> storyOffsets=new();
    ScrollViewer StoryScroll(bool game,string area,string subject,UIElement content){
        var view=Scroll(content);
        var key=(game,area);
        if(storyOffsets.TryGetValue(key,out var memo)&&memo.subject==subject&&memo.top>0)
            view.ScrollToVerticalOffset(memo.top);
        storyOffsets[key]=(subject,memo.subject==subject?memo.top:0);
        view.ScrollChanged+=(s,e)=>{
            if(ReferenceEquals(e.OriginalSource,view)&&view.IsLoaded&&e.VerticalChange!=0&&
                storyOffsets.TryGetValue(key,out var current)&&current.subject==subject)
                storyOffsets[key]=(subject,view.VerticalOffset);
        };
        return view;
    }
    void StoryGo(bool game,int tab){
        if(tab!=0)EndTrial();
        storyTab=tab;
        if(game){mode="地图";RefreshHud();}else Nav(0);
    }
    void StorySave(bool game,Action<Run> action){
        Change(action,!game);
    }
    void ApplyStory(Reading read,bool manual,bool fromFile){
        if(manual||fromFile)EndTrial();
        var now=Environment.TickCount64;
        string? before=live?.Signature(),stage=ShownStage()?.id;
        reading=read;live=null;lastFrameIsGame=!fromFile;
        string msg=read.Message;
        if(fromFile||manual||run.Done||storyHold)storyTrace.Reset();
        if(read.Map is Board raw&&!run.Done){
            autoPrev="";
            if(!manual&&storyHold){Say("路线校对中，已保留当前地图");return;}
            var observation=manual?new SarkazFrame(SarkazMemory.Copy(raw),null,msg):storyTrace.Observe(raw,run,now);
            msg=observation.Notice;
            FinishStorySlide(read,observation);
            if(observation.Map is Board b){
                if(manual){storyHold=fromFile;storyEditing=false;storyLink=-1;storyTrace.Reset();}
                if(fromFile){b.source="截图导入";b.observed=false;}
                else if(target!=null)live=b;
                var prev=run.Map;
                // A confirmed map return ends the transient battle even when
                // recognition finds exactly the same zone, position and counters.
                bool returned=run.StageId!="";
                bool update=returned||prev==null||prev.Signature()!=b.Signature()||prev.source!=b.source||run.Floor!=b.floor;
                var label=storyLearn&&!example?observation.Observation:null;
                if(update||label!=null){
                    if(returned){ClearOpening();if(storyGoal=="")storyCase="";}
                    Change(r=>{
                        if(label!=null){
                            r.Sarkaz!.History.Add(label);r.Log(msg);
                        }
                        if(returned){
                            r.StageId="";
                            r.DeploymentLimit=0;r.Sarkaz!.LimitAt="";
                        }
                        if(update){atlasSweep.Finish(r,b);r.Take(b);}
                    },false);
                    storyEconomical=false;storySlot=-1;storyColumn=b.nodes.Min(p=>p.col);storyLink=-1;storyNote="";
                    if(!manual&&currentPage==0&&(storyTab==0||storyTab==4)&&!previewHud)Nav(0);
                }
                if(!manual&&!update)RetainSweep(b);
                sceneKey=SarkazData.Area(b.floor);
                if(manual){storyTab=0;storySlot=-1;Nav(0);}
            }
        }else if(read.Prompt!=""){
            autoPrev="";
            if(!manual&&!run.Done&&!storyHold)storyTrace.Prompt(read.Prompt,run,now);
        }else if(read.Match is Stage st){
            storyTrace.Reset();
            if(!run.Done&&(manual||autoPrev==st.id)){
                AcceptStageNote(st,read);
                if(run.StageId!=st.id){
                    UseStage(st,true);
                    if(currentPage==0&&storyTab==4&&!previewHud)Nav(0);
                }
                if(manual){query=st.name;kind="";selectedStage=st;Nav(1);}
            }else if(!run.Done)msg="关名待复核 · "+st.Label;
            autoPrev=st.id;
        }else{
            autoPrev="";
            storyTrace.Gap(now);
            if(manual&&read.Ambiguous){
                var match=Catalog.Stages.FirstOrDefault(q=>read.Words.Any(w=>w.text.Trim()==q.name));
                if(match!=null){query=match.name;kind="";selectedStage=match;Nav(1);}
            }else if(manual&&PreviewFamily(read)){msg="核对藏品品级 · 未记入背包";}
            else if(manual&&read.Goods.Length>0){
                if(StoryCandidateUpdate(false)==null&&StoryCandidateUpdate(true)==null){itemQuery="";itemType="";Nav(2);}
            }
            else if(!run.Done&&ObserveCoach(read,manual)&&manual)StoryGo(false,coachView==2?3:2);
        }
        if(run.Done)msg="本局已结算，新建探索后将恢复读取";
        hudMessage=msg;Say(msg);
        if(floating&&mode==""&&(before!=live?.Signature()||stage!=ShownStage()?.id))RefreshHud();
    }
    static Board StorySample(){
        var b=new Board{ok=true,floor=4,template="sarkaz",source="演示路线",
            MindMap=new(){Meter=new(7,74,54),FirstKnown=true,Prices=new(){0,2},Refreshes=new(){{0,0},{2,0},{4,0},{5,0}}}};
        void Add(int col,int row,int k,bool here=false)=>b.nodes.Add(new(){col=col,row=row,type=SarkazData.Name(k),current=here,x=.14+.23*col,y=.18+.095*row});
        Add(0,1,10);Add(0,3,3,true);Add(0,5,9);
        Add(1,0,6);Add(1,2,4);Add(1,4,1);Add(1,6,2);
        Add(2,1,5);Add(2,3,7);Add(2,5,10);Add(3,3,12);
        foreach(var (i,j) in new[]{(0,1),(1,2),(0,3),(0,4),(1,4),(1,5),(2,5),(2,6),(3,4),(4,5),(3,7),(4,7),(5,8),(6,9),(7,8),(7,10),(8,10),(9,10)})
            b.edges.Add(new[]{i,j});
        return b;
    }
    static void SeedStory(Journal db){
        var r=db.Current;
        if(db.Setting("sarkaz-demo")=="1"||r.Id!=1||r.Steps.Count>0||r.Bag.Count>0)return;
        r.Difficulty=18;r.GoldOverride=19;r.HudStats["希望"]="7/38";
        r.Sarkaz=new(){Life=6,Third=true,Plan="追结局",BandId="rogue_4_band_1",Boosts=new(){{"REST",5},{"BATTLE_SHOP",3}}};
        r.Take(StorySample());r.StageId="ro4_b_6";
        foreach(var name in new[]{"先知长角","随身画笔","取食","抢夺","纯白花瓣","无字地契"}){
            var item=Catalog.Items.FirstOrDefault(q=>q.name==name);
            if(item!=null)r.Bag.Add(new(item.name,item.type,id:item.id));
        }
        foreach(var n in new[]{"伊内丝","桃金娘","维什戴尔","黍","砾","逻各斯","安赛尔","克洛丝","乌尔比安","斑点"})CoachAdd(r,n,true);
        r.Elite["维什戴尔"]=2;r.Roster.Add("纯烬艾雅法拉");r.Elite["伊内丝"]=1;
        db.Save();db.Set("offline","1");db.Set("sarkaz-demo","1");
    }
}
