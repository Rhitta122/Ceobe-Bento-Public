namespace Tide;

// Optional device-local examples. Only coarse colour and contrast summaries of the
// specific mechanics are kept. A label is never learned from the model's own output.
internal sealed partial class VariantSight {
    byte[] Patch(params (int x,int y)[] locations){
        var features=new List<byte>();
        foreach(var (x,y) in locations){
            for(int j=-24;j<24;j+=12)
            for(int i=-24;i<24;i+=12){
                int red=Avg(x+i,y+j,12,12),green=Avg(x+i,y+j,12,12,1),blue=Avg(x+i,y+j,12,12,0);
                int sharp=Count(x+i,y+j,12,12,(r,g,b)=>Math.Abs(g-green)>25);
                features.Add((byte)(red/4));features.Add((byte)(green/4));features.Add((byte)(blue/4));features.Add((byte)(sharp/3));
            }
        }
        return features.ToArray();
    }
    void Features(VariantSample p){
        switch(p.Id){
            case SamiVariants.Sand:
                p.Secondary=Patch((396,96),(396,143),(396,194),(704,112),(713,164));break;
            case "ro3_n_4_7":case "ro3_e_4_7":
                p.Primary=Patch((270,105),(584,105),(252,294),(602,294));
                p.Secondary=Patch((370,189),(484,189),(427,137),(427,243));break;
            case "ro3_b_1_b":
                p.Primary=Patch((315,124),(427,124),(539,124));break;
            case "ro3_b_6":
                p.Primary=Patch((377,72),(485,353));break;
            case "ro3_b_6_b":
                if(OpeningCount())p.Primary=Patch((478,45),(532,45));
                else p.Secondary=Patch((373,53),(481,53),(271,93),(586,93));
                break;
        }
    }
    internal static int MatchPatch(byte[]? current,Dictionary<int,byte[]> known){
        if(current==null||current.Length==0)return -1;
        double best=double.MaxValue,next=double.MaxValue;int result=-1;
        foreach(var (choice,template) in known){
            if(template==null||template.Length!=current.Length||choice<0)continue;
            double total=0,worst=0;
            for(int i=0;i<current.Length;i+=64){
                double err=0;
                for(int j=i;j<Math.Min(i+64,current.Length);j++)err+=Math.Abs(template[j]-current[j]);
                total+=err;worst=Math.Max(worst,err/64);
            }
            var score=Math.Max(total/current.Length,.72*worst);
            if(score<best){next=best;best=score;result=choice;}
            else next=Math.Min(next,score);
        }
        return best<=3.6&&next-best>=1.3?result:-1;
    }
}
public sealed partial class Shell {
    VariantSample? lastVariantSample;
    long sampleAt;
    string cacheId="";
    Dictionary<int,byte[]> firstRefs=new(),extraRefs=new();
    string ReferenceKey(string id,bool extra)=>"sami-stage-patch-v1/"+id+(extra?"/2":"/1");
    void LoadReferences(string id){
        if(cacheId==id)return;
        Dictionary<int,byte[]> Read(bool secondary){
            try{return JsonSerializer.Deserialize<Dictionary<int,byte[]>>(db.Setting(ReferenceKey(id,secondary),"{}"))??new();}
            catch(JsonException){return new();}
        }
        firstRefs=Read(false);extraRefs=Read(true);cacheId=id;
    }
    string RememberReference(SamiVariants p,bool remove=false){
        LoadReferences(p.Stage.id);
        void Store(bool secondary)=>db.Set(ReferenceKey(p.Stage.id,secondary),JsonSerializer.Serialize(secondary?extraRefs:firstRefs));
        if(remove){firstRefs.Clear();extraRefs.Clear();Store(false);Store(true);return "已清除此关的画面特征，手选记录保留";}
        var data=lastVariantSample;
        if(data==null||data.Id!=p.Stage.id||Environment.TickCount64-sampleAt>4000||p.Paused)return "请在战斗画面清楚时记录";
        int saved=0;
        if(p.ManualFirst&&p.First>=0&&data.Primary!=null){firstRefs[p.First]=data.Primary;Store(false);saved++;}
        if(p.ManualExtra&&p.Extra>=0&&data.Secondary!=null){extraRefs[p.Extra]=data.Secondary;Store(true);saved++;}
        return saved>0?"已保存 "+saved+" 项局部色差，后续会比对":"先手选要记录的情况，黄沙只记录支援项";
    }
    VariantSample CheckReference(VariantSample frame){
        LoadReferences(frame.Id);
        int first=VariantSight.MatchPatch(frame.Primary,firstRefs),second=VariantSight.MatchPatch(frame.Secondary,extraRefs);
        // A contradictory hand-labelled example vetoes an automatic guess.
        int Merge(int rule,int known)=>known<0?rule:rule<0||rule==known?known:-1;
        bool conflict=frame.Conflict||frame.Extra>=0&&second>=0&&frame.Extra!=second;
        return frame with{First=Merge(frame.First,first),Extra=conflict?-1:Merge(frame.Extra,second),Conflict=conflict};
    }
}
