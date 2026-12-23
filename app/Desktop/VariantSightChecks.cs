using VPlan=Tide.SamiVariants;
namespace Tide;
public sealed partial class Shell {
    // Optional local replays. Each row is a different fight, even for the same level.
    // name, level ID, first and last second inclusive, expected options or * to inspect.
    void CheckField(Action<bool,string> check,Action<string,int,int> snap,string dest){
        var dir=Path.GetFullPath(Path.Combine(dest,"..","frames"));
        using var log=new StreamWriter(Path.Combine(dest,"signals.tsv"));
        var results=new List<(bool pass,string line)>();
        foreach(var row in File.ReadLines(Path.Combine(dir,"observations.tsv"))){
            if(row.StartsWith('#')||row.Length==0)continue;
            var cells=row.Split('\t');
            if(cells.Length!=6||!System.Text.RegularExpressions.Regex.IsMatch(cells[0],"^[a-z]+[0-9]+$"))
                throw new InvalidDataException("分支回放清单格式不符");
            var name=cells[0];var id=cells[1];
            var plan=new VPlan(IceIntel.Find(id)!);
            var from=int.Parse(cells[2]);var to=int.Parse(cells[3]);
            int first=-1,second=-1;
            for(int n=from;n<=to;n++){
                using var s=File.OpenRead(Path.Combine(dir,name,n.ToString("000")+".jpg"));
                var frame=BitmapFrame.Create(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                var sample=VariantSight.Read(frame,plan.Storm?"":id);
                if(sample!=null)plan.Observe(sample,1000L*n);else plan.BreakSequence();
                if(plan.First>=0&&first<0)first=n;
                if(plan.Extra>=0&&second<0)second=n;
                log.WriteLine($"{name}\t{n}\t{sample?.First}\t{sample?.Extra}\t{sample?.Hurt}\t{sample?.Broken}\t{sample?.Braced}\t{plan.First}\t{plan.Extra}");
            }
            bool match=(cells[4]=="*"||plan.First.ToString()==cells[4])&&(cells[5]=="*"||plan.Extra.ToString()==cells[5]);
            results.Add((match,$"录像 {name} {id} {from}–{to}  {plan.First}@{first} / {plan.Extra}@{second}  {plan.Brief}  破 {string.Join(",",plan.Down)} 固 {string.Join(",",plan.Fixed)}"));
            if(id=="ro3_b_6_b"&&second>=0){
                gameVariant=plan;variantStage=id;mode="变局";RefreshHud();snap("sentinel-"+name,1366,768);
                mode="";ClearVariants();
            }
        }
        File.WriteAllLines(Path.Combine(dest,"observations.txt"),results.Select(t=>(t.pass?"OK ":"FAIL ")+t.line));
        check(results.Count>0,"载入分关录像回放");
        foreach(var result in results)check(result.pass,result.line);
    }
    void CheckVariantFollow(Action<bool,string> check,Action<string,int,int> snap,Action<string> tap){
        var p=gameVariant!;
        int Mask(params string[] names)=>names.Aggregate(0,(m,k)=>m|(1<<Array.IndexOf(VPlan.Walls,k)));
        int[] sets={Mask("E2","D5","F5","B8"),Mask("E8","F10","D7","B8"),Mask("E2","D5","D7","B8","F10"),Mask("E2","D7","F5","E8","F10")};
        for(int i=0;i<4;i++){
            check(VariantSight.Wind(sets[i])==i,"四向迎风面 "+i);
            var q=new VPlan(p.Stage);
            var signal=new VariantSample(VPlan.Sand,i,Hurt:sets[i]);
            q.Observe(signal,0);check(q.First<0,"单帧禁止确认 "+i);
            q.Observe(signal,630);check(q.First==i,"连续贴合 "+i);
            q.Observe(signal with{First=(i+2)%4},1300);q.Observe(signal with{First=(i+2)%4},2300);
            check(q.First==i,"风向开局确认后不反跳 "+i);
        }
        check(VariantSight.Wind(127)<0&&VariantSight.Wind(sets[2]&sets[3])<0,"不判冲突或残缺的迎风面");
        var auto=new VariantSample(VPlan.Sand,0,Hurt:sets[0]);
        p.Observe(auto,1000);p.Observe(auto,2300);
        check(p.First==1&&p.ManualFirst&&p.AutoFirst==0,"玩家锁定风向且保留独立的识别值");
        tap("结构 D7");
        var damage=new VariantSample(VPlan.Sand,0,Broken:Mask("E2"),Braced:Mask("D7","F5"));
        p.Observe(damage,3300);p.Observe(damage,4400);
        check(p.Down.SetEquals(new[]{"D7","E2"})&&p.Fixed.SetEquals(new[]{"F5"}),"手选墙不被自动改回，其他墙独立更新");
        tap("恢复自动");check(p.First==0&&p.Fixed.SetEquals(new[]{"D7","F5"})&&!p.Locked,"一键恢复最新识别值");
        snap("auto",1366,768);
        tap("上次手选");check(p.First==1&&p.Down.Contains("D7")&&p.Locked&&p.Fixed.Contains("F5"),"恢复已保存的手动分支");
        tap("切换分支识别");check(!p.Observe(damage,5700)&&p.Paused,"暂停期间不接收画面");
        tap("切换分支识别");tap("重置分支");
        check(p.First<0&&p.Down.Count==0&&p.AutoFirst<0&&!p.Locked,"重置后需重新确认");
        var other=new VPlan(IceIntel.Find("ro3_n_5_6")!);RecallVariant(other);check(other.First==0&&other.Extra==1&&other.Held==0,"不同关卡手选互相隔离");
        var restored=new VPlan(p.Stage);RecallVariant(restored);
        check(restored.First==1&&restored.Down.SetEquals(new[]{"D7"})&&restored.Fixed.Count==0,"新模型仅读回手选，不带回自动结果");
        var ambiguous=new VPlan(p.Stage);
        ambiguous.Observe(auto,1000);ambiguous.BreakSequence();ambiguous.Observe(auto,2300);
        check(ambiguous.First<0,"打断复核后旧帧不计入");
        ambiguous.Observe(auto,10700);check(ambiguous.First<0,"切后台后超时帧不累计");
        var wrong=new VariantSample("ro3_b_6",1);
        check(!p.Observe(wrong,15000),"异关画面不更新");
        foreach(var id in VPlan.Stages){
            var z=new VPlan(IceIntel.Find(id)!);
            var read=new VariantSample(id,0,z.Rule.Extra==null?-1:1);
            z.Observe(read,200);z.Observe(read,940);
            z.Choose(false,1);z.Observe(read,1700);
            check(z.First==1&&z.Extra==read.Extra,"选择锁定与副条件独立 "+id);
        }
    }
    // Optional local verification against short, transient, offline frame sheets.
    void CheckSamples(Action<bool,string> check,Action<string,int,int> snap,string dir){
        var log=new List<string>();
        var plans=new Dictionary<string,VPlan>();
        foreach(string file in Directory.EnumerateFiles(dir,"*.b64").OrderBy(f=>int.Parse(Path.GetFileNameWithoutExtension(f)))){
            int n=int.Parse(Path.GetFileNameWithoutExtension(file));
            string id=n switch{<1000=>"ro3_n_2_2",>=3100 and <=3490=>"ro3_n_5_6",>=5200 and <5400=>"ro3_b_6",_=>VPlan.Sand};
            string name=id+(n is 5246 or 5260?"E":n==739||n==5254||n>=3152&&n<=3168||n>=4800&&n<4900?"D":n<4000?"A":n<5100?"B":"C");
            if(!plans.TryGetValue(name,out var p))plans[name]=p=new(IceIntel.Find(id)!);
            using var stream=new MemoryStream(Convert.FromBase64String(File.ReadAllText(file)));
            var bmp=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            for(int j=0;j<bmp.PixelHeight/481*2;j++){
                if(n==4975&&j>=2)continue;
                var frame=new CroppedBitmap(bmp,new Int32Rect(j%2*854,j/2*481,854,481));
                var sample=VariantSight.Read(frame,id);
                if(n is 3160 or 3168)check(sample?.Extra!=2,"C7 干员特效不认成下排密语仪 "+n+"."+j);
                if(n is 739 or 844 or 854 or 3481 or 3490 or 5352 or 5360 or 5254)
                    check(VariantSight.Read(frame,"")==null,"异关画面不误开黄沙 "+n+"."+j);
                long tick=(n+j*(n switch{854 or 3737 or 3750 or 3765=>3,3490 or 3790=>4,4975 or 5148 or 5185=>6,_=>2}))*1000L;
                if(sample!=null)p.Observe(sample,tick);else p.BreakSequence();
                log.Add($"{n}.{j} {(sample==null?"-":$"{sample.First}/{sample.Extra} H{sample.Hurt} X{sample.Broken} F{sample.Braced}")} -> {p.First}/{p.Extra} {string.Join(",",p.Down)} | {string.Join(",",p.Fixed)}");
            }
        }
        File.WriteAllLines(Path.Combine(dir,"signals.txt"),log);
        foreach(var (name,p) in plans){
            bool ok=name switch{
                "ro3_n_2_2A"=>p.First==0,
                "ro3_n_2_2D"=>p.First==1,
                "ro3_n_5_6A"=>p.First==1&&p.Extra==2,
                "ro3_n_5_6D"=>p.First==1&&p.Extra==0,
                "ro3_ev_8A"=>p.First==1&&p.Down.SetEquals(new[]{"B8","D5","D7"})&&p.Fixed.SetEquals(new[]{"E8","F10"}),
                "ro3_ev_8B"=>p.First==2&&p.Down.SetEquals(new[]{"E2","D7","F10"})&&p.Fixed.SetEquals(new[]{"D5","B8"}),
                "ro3_ev_8C"=>p.First<0&&p.Fixed.Count==0&&p.Down.Count==0,
                "ro3_ev_8D"=>p.First==2&&p.Down.SetEquals(new[]{"E2","D7","F10"})&&p.Fixed.SetEquals(new[]{"D5","B8"}),
                "ro3_b_6C" or "ro3_b_6D"=>p.First==0,
                "ro3_b_6E"=>p.First==2,
                _=>false};
            check(ok,"画面回放 "+name+" "+p.Brief+" "+string.Join(",",p.Down)+" 已固 "+string.Join(",",p.Fixed));
        }
        check(plans.Count>=11,"录像样本齐全");
        gameVariant=plans["ro3_ev_8B"];variantStage=gameVariant.Stage.id;
        mode="变局";RefreshHud();snap("readback",1366,768);
        mode="";ClearVariants();
    }
}
