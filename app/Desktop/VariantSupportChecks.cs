namespace Tide;

public sealed partial class Shell {
    // Run only through --check-ui variants support. Pixel transfers never leave
    // memory and are integration fixtures, NOT real in-stage positive footage.
    void CheckSupport(Action<bool,string> check,Action<string,int,int> snap,string dest){
        var dir=Path.GetFullPath(Path.Combine(dest,"..","frames"));
        var log=new List<string>();
        var failures=new List<string>();
        BitmapSource Read(string key,int t){
            using var fs=File.OpenRead(Path.Combine(dir,key,t.ToString("000")+".jpg"));
            var src=BitmapFrame.Create(fs,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            if(src.PixelWidth!=854||src.PixelHeight!=480)throw new InvalidDataException();
            return new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0);
        }
        void Verify(string title,bool pass){
            log.Add((pass?"OK ":"FAIL ")+title);
            if(pass)check(true,title);else failures.Add(title);
        }
        void Body(string key,int n,int x,int y,bool drone){
            var src=Read(key,n);
            Verify($"局部实帧 {key} {n}s {x},{y} "+(drone?"补给机":"盾卫"),VariantSight.ProbeSupport(src,x,y,drone));
            Verify($"异类拒认 {key} {n}s {x},{y}",!VariantSight.ProbeSupport(src,x,y,!drone));
        }
        foreach(int n in new[]{20,21,22,23}){
            Body("q40",n,478,56,true);Body("q40",n,376,80,false);
        }
        foreach(int n in new[]{31,32,37,38}){
            Body("ad75",n,363,350,true);Body("ad75",n,485,352,false);
        }
        foreach(int n in new[]{43,45})Body("y83",n,363,350,true);
        Body("y83",57,380,347,true);
        foreach(int n in new[]{33,34,35}){
            var shifted=Read("ad75",n);
            Verify("暂停或拖动后不沿用原落点 "+n,!VariantSight.ProbeSupport(shifted,363,350,true)&&!VariantSight.ProbeSupport(shifted,485,352,false));
        }
        Verify("干员遮住纵纹时保守拒认",!VariantSight.ProbeSupport(Read("dg1",78),475,110,false));
        foreach(int n in new[]{6,7,8,9})Body("n1",n,478,56,true);
        foreach(var xy in new[]{(427,110),(521,110),(428,196),(480,196),(534,196),(485,302),(541,302),(598,302),(654,302)})
            Body("dg1",78,xy.Item1,xy.Item2,false);
        foreach(var entry in new[]{("da1",9,SamiVariants.Sand),("db1",41,SamiVariants.Sand),("aa45",39,"ro3_n_4_7"),("aa51",41,"ro3_e_4_7")}){
            var (board,t,id)=entry;
            bool sand=id==SamiVariants.Sand;
            var background=Read(board,t);
            Verify("未加支援的原始画面 "+board,VariantSight.Read(background,id)?.Extra==-1);
            for(int kind=1;kind<=2;kind++){
                var model=new SamiVariants(IceIntel.Find(id)!);
                for(int pass=0;pass<4;pass++){
                    var frame=new WriteableBitmap(background);
                    void Paste(BitmapSource src,int sx,int sy,int x,int y,bool drone){
                        int w=drone?42:50,h=drone?36:44;
                        var raw=new byte[w*h*4];
                        src.CopyPixels(new Int32Rect(sx-w/2,sy-h/2,w,h),raw,w*4,0);
                        frame.WritePixels(new Int32Rect(x-w/2,y-h/2,w,h),raw,w*4,0);
                    }
                    int shift=new[]{0,-5,6,3}[pass];
                    var left=Read("q40",20+pass);var right=Read("ad75",new[]{31,32,37,38}[pass]);
                    bool flying=sand&&kind==1;
                    var points=sand?(flying?new[]{(397,109),(396,156),(395,207)}:new[]{(704,113),(710,164)}):
                        kind==1?new[]{(370,189),(484,189)}:new[]{(427,137),(427,243)};
                    for(int i=0;i<points.Length;i++){
                        var (x,y)=points[i];
                        x+=pass%2==1?2:-2;y+=shift;
                        if(flying){
                            if(i==1)Paste(right,363,350,x,y,true);else Paste(left,478,56,x,y,true);
                        }else if(sand||i==0)Paste(left,376,80,x,y,false);
                        else Paste(right,485,352,x,y,false);
                        if(i==0)Verify($"单体拒认 {board} {kind} {pass}",VariantSight.Read(frame,id)?.Extra==-1);
                        else Verify($"跨关拼位 {board} {kind} {pass} {i+1}体",VariantSight.Read(frame,id)?.Extra==kind);
                    }
                    var sample=VariantSight.Read(frame,id);
                    if(sample!=null)model.Observe(sample,1000+pass*610);
                    if(pass==0)Verify("孤帧不锁定 "+board+kind,model.Extra<0);
                    if(pass==1)Verify("第二帧更新 "+board+kind,model.Extra==kind);
                    if(pass==3){
                        var hi=new TransformedBitmap(frame,new ScaleTransform(1920d/854,1080d/480));
                        Verify("1080p 归一化 "+board+kind,VariantSight.Read(hi,id)?.Extra==kind);
                    }
                }
                Verify("双帧与落点提示 "+board+kind,model.AutoExtra==kind&&model.Pins.Values.Count(v=>v.Icon==(sand&&kind==1?"机":"盾"))==(sand&&kind==1?3:2));
                if(board is "da1" or "aa45"){
                    gameVariant=model;variantStage=id;mode="变局";RefreshHud();
                    snap("fixture-"+board+"-"+kind,1366,768);
                    mode="";ClearVariants();
                }
                model.Choose(true,0);model.Observe(new VariantSample(id,-1,kind),4000);
                Verify("保留玩家手选 "+board+kind,model.ManualExtra&&model.Extra==0);
                model.Follow();Verify("解除锁定恢复画面 "+board+kind,model.Extra==kind);
            }
        }
        File.WriteAllLines(Path.Combine(dest,"support.txt"),log);
        check(failures.Count==0,"支援识别离线核验 "+string.Join("、",failures.Take(4)));
    }
}
