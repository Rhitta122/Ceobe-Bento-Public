using System.Globalization;
using System.Security.Cryptography;
using VPlan = Tide.SamiVariants;
namespace Tide;

public sealed partial class Shell {
    // Only invoked by --check-ui variants trace. The independent test build
    // saved non-image classifier outputs and the state seen at every step.
    // This test exercises the shipping state machine, not pixel recognition.
    void CheckBranchTrace(Action<bool,string> check,Action<string,int,int> snap,string dest) {
        string[] Lines(string name,string hash){
            byte[] bytes=File.ReadAllBytes(Path.Combine(dest,"..","branch-traces",name));
            if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(hash,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(name);
            return System.Text.Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF').Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        }
        var schedule=Lines("observations.tsv","f322ec5c2800df79140391c8d332c14ebbfdd01855025835d5b0cb74f3fb24ac");
        var signals=Lines("signals.tsv","9f434a1f85b5d09c8ec95faf5c42a1120f5f0c2016811ea45cb77c211d1c6a39");
        var summary=Lines("observations.txt","7dbfa12f7d88a824ac42762f09fa97c9f6b28e04ee770e6592ab7bbdfadc35bb");
        int pointer=0,main=0,opening=0,split=0,skipped=0;
        static int Num(string s)=>int.Parse(s,CultureInfo.InvariantCulture);
        if(schedule.Length!=108||summary.Length!=108||signals.Length!=9045)throw new InvalidDataException();
        for(int i=0;i<schedule.Length;i++){
            var r=schedule[i].Split('\t');
            string source=r[0],id=r[1];
            var plan=new VPlan(IceIntel.Find(id)!);
            int start=Num(r[2]),end=Num(r[3]),a=-1,b=-1;
            for(int time=start;time<=end;time++){
                var x=signals[pointer++].Split('\t');
                if(x.Length!=9||x[0]!=source||Num(x[1])!=time)throw new InvalidDataException("观测错行 "+pointer);
                if(x[2]=="")plan.BreakSequence();
                else plan.Observe(new VariantSample(id,Num(x[2]),Num(x[3]),Num(x[4]),Num(x[5]),Num(x[6])),time*1000L);
                if(plan.First!=Num(x[7])||plan.Extra!=Num(x[8]))throw new InvalidDataException("分支状态分歧 "+pointer);
                if(a<0&&plan.First>=0)a=time;
                if(b<0&&plan.Extra>=0)b=time;
            }
            string label=$"{source} {id} {start}–{end}";
            string line=$"OK 录像 {label}  {plan.First}@{a} / {plan.Extra}@{b}  {plan.Brief}  破 {string.Join(",",plan.Down)} 固 {string.Join(",",plan.Fixed)}";
            check(line==summary[i]&&(r[4]=="*"||Num(r[4])==plan.First)&&(r[5]=="*"||Num(r[5])==plan.Extra),
                $"已归档信号 · {(i<101?"片段":"对照")} {i+1}  {label}  首次确认 {a} / {b}");
            if(i==100)main=pointer;
            if(id!="ro3_b_6_b"||i>=101)continue;
            if(a>=0)opening++;
            if(b<0)continue;
            split++;
            if(a<0)skipped++;
            if(source is "k1" or "j1" or "w1"){
                gameVariant=plan;variantStage=id;mode="变局";RefreshHud();snap("sentinel-"+source,1366,768);
                mode="";ClearVariants();
            }
        }
        check(main==8829&&pointer==9045,"归档信号 · 101 段与 7 组对照逐帧次核对，未使用原片");
        check(opening==9&&split==8&&skipped==1,"归档信号 · 哨兵九次开局、八次分流，含一次未见开局");
    }
}
