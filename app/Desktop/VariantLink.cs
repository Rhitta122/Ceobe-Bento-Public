using I=Tide.IceIntel;
using VPlan=Tide.SamiVariants;
namespace Tide;

public sealed partial class Shell {
    string variantStage="";
    string ManualKey(VPlan p)=>"sami-variant-manual-v1/"+p.Stage.id;
    void SaveVariantManual(VPlan p){
        if(p.Locked)db.Set(ManualKey(p),JsonSerializer.Serialize(p.Choices()));
    }
    void RecallVariant(VPlan p){
        try{
            string saved=db.Setting(ManualKey(p));
            if(saved.Length>0&&JsonSerializer.Deserialize<VPlan.Manual>(saved) is {} m){p.Restore(m);return;}
        }catch(JsonException){}
        Say("这一关还没有手选记录。");
    }
    void EndVariantBattle(){
        bool showing=mode=="变局";
        lastVariantSample=null;
        bool had=variantStage!=""||gameVariant!=null;
        variantStage="";gameVariant=null;lastSupportCue=("",-1);
        if(showing)mode="";
        if(!had)return;
        if(deskVariant?.Seen==true){
            deskVariant.ClearDeskObservation();
            if(currentPage==VariantIndex&&!previewHud)Nav(VariantIndex);
        }
        if(floating&&(showing||mode==""))RefreshHud();
    }
    void TrackVariantStage(Reading r){
        if(r.Map?.Valid()==true){EndVariantBattle();return;}
        if(r.Match==null)return;
        var id=r.Match.id;
        if(gameVariant!=null&&gameVariant.Stage.id!=id||variantStage!=""&&variantStage!=id)EndVariantBattle();
        if(VPlan.Find(id)!=null)variantStage=id;
    }
    string? VariantScope(){
        if(!Catalog.Sami||run.Done||gameVariant?.Paused==true)return null;
        if(iceMark is {Confirmed:true} mark)return VPlan.Find(mark.Stage.id)!=null?mark.Stage.id:null;
        if(variantStage!="")return variantStage;
        // The desert board has independent HUD, colour and exit landmarks.
        // All other layouts also require a confirmed stage or an explicit HUD selection.
        if(gameVariant!=null)return gameVariant.Stage.id;
        if(LiveVariant()==VPlan.Sand)return VPlan.Sand;
        return "";
    }
    void ReceiveVariant(VariantSample? sample,long time){
        if(!Catalog.Sami||run.Done||gameVariant?.Paused==true)return;
        if(sample==null){lastVariantSample=null;gameVariant?.BreakSequence();return;}
        var scope=VariantScope();
        if(scope==null||scope!=""&&sample.Id!=scope||scope==""&&sample.Id!=VPlan.Sand)return;
        if(gameVariant?.Stage.id!=sample.Id){
            if(VPlan.Find(sample.Id)==null||I.Find(sample.Id) is not {} stage)return;
            gameVariant=new(stage);
        }
        lastVariantSample=sample;sampleAt=time;
        if(!gameVariant.Observe(CheckReference(sample),time))return;
        // An unlabelled fight gets a shortcut only after multi-frame identification.
        if(variantStage==""&&(gameVariant.AutoFirst>=0||gameVariant.AutoExtra>0))variantStage=sample.Id;
        if(deskVariant?.Stage.id==sample.Id&&!deskVariant.Paused){
            deskVariant.SyncFrom(gameVariant);
            if(currentPage==VariantIndex&&!previewHud)Nav(VariantIndex);
        }
        if(floating&&mode is "" or "变局")RefreshHud();
    }
    string VariantCaption(string id){
        var p=gameVariant;
        if(p?.Stage.id==id&&id=="ro3_b_6_b"&&p.Extra>=0)
            return p.Extra==0?"二波 左御 · 右障":"二波 左障 · 右御";
        if(p?.Stage.id==id&&p.Extra>0){
            if(p.Storm){
                string wind=p.First>=0?p.Rule.First.Options[p.First][0].ToString():"黄沙";
                return wind+(p.Extra==1?" · 无人机":" · 双盾卫")+(p.Down.Count>0?" · 破"+p.Down.Count:"");
            }
            if(id is "ro3_n_4_7" or "ro3_e_4_7")
                return (p.First>=0?p.Rule.First.Options[p.First][..2]:"禁区")+(p.Extra==1?" · 左右盾卫":" · 上下盾卫");
        }
        if(p?.Stage.id!=id||p.First<0)return id==VPlan.Sand?"黄沙 · 风向":"分支打法";
        if(p.Storm)return "黄沙 "+p.Rule.First.Options[p.First][0]+" · 破 "+p.Down.Count;
        return p.Rule.First.Options[p.First]+(p.Extra>=0&&p.Rule.Key=="密语仪"?" / "+p.Rule.Extra!.Options[p.Extra]:"");
    }
}
