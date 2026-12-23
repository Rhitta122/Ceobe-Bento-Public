namespace Tide;

public sealed partial class Shell {
    // Synthetic colour masks exercise all four wind paths through the real pixel reader.
    // They are not counted as game captures.
    void CheckMechanisms(Action<bool,string> check,Action<string,int,int> snap,Action<string> tap){
        BitmapSource Fixture(int[] walls,bool hud=true,int top=-1,int bottom=-1,int shields=0,bool sand=true,bool conflict=false,bool healthBar=false,int droneCount=0){
            const int w=854,h=480;var bytes=new byte[w*h*4];
            void Paint(int x,int y,int width,int height,byte r,byte g,byte b){
                for(int i=x;i<x+width;i++)for(int j=y;j<y+height;j++){
                    int at=4*(j*w+i);bytes[at]=b;bytes[at+1]=g;bytes[at+2]=r;bytes[at+3]=255;
                }
            }
            if(sand)Paint(0,0,w,h,226,177,101);
            else {Paint(0,0,w,h,99,100,102);Paint(333,9,20,14,227,64,45);}
            if(hud){Paint(452,10,19,18,255,255,255);Paint(452,10,4,18,44,146,244);}
            void Shield(int x,int y){
                Paint(x-26,y-16,52,39,41,40,39);
                if(healthBar)Paint(x-24,y-1,48,2,110,179,205);
                else Paint(x-9,y,19,4,53,144,238);
                Paint(x+10,y+10,4,4,180,115,25);
            }
            void Lamp(int x,int y){
                Paint(x-3,y-2,6,5,230,151,57);Paint(x-1,y+8,3,26,40,40,39);
            }
            if(sand){
                Paint(780,132,8,65,65,190,240);
                (int x,int y)[] pos={(139,214),(522,214),(332,267),(460,267),(339,165),(639,165),(540,392)};
                foreach(var (x,y) in pos)Paint(x-15,y-30,31,21,148,113,74);
                foreach(var i in walls)Paint(pos[i].x-25,pos[i].y,33,3,99,165,192);
                if((shields&1)!=0)Shield(704,113);
                if((shields&2)!=0)Shield(710,164);
                foreach(var (x,y) in new[]{(397,109),(396,156),(395,207)}.Take(droneCount)){
                    // Synthetic relief for a clean sling, two struts and a strapped parcel.
                    Paint(x-20,y-14,40,26,25,27,30);
                    Paint(x-19,y-12,38,2,174,182,194);
                    Paint(x-11,y-2,22,6,170,147,59);
                    Paint(x-10,y+2,20,2,187,176,138);
                    Paint(x-10,y+5,13,7,48,82,171);
                    Paint(x+3,y+5,7,7,39,53,82);
                    Paint(x-3,y+6,2,5,112,139,197);
                }
            }else if(shields>0){
                Paint(398,167,58,74,65,190,240);
                if((shields&1)!=0){Shield(370,189);Shield(484,189);}
                if((shields&2)!=0){Shield(427,137);Shield(427,243);}
            }else{
                Paint(125,165,24,20,65,190,240);
                if(top>=0)Lamp(new[]{366,428,549}[top],98);
                if(bottom>=0)Lamp(new[]{358,427,496}[bottom],203);
                if(conflict)Lamp(366,98);
            }
            var source=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,bytes,w*4);source.Freeze();return source;
        }
        int[][] groups={new[]{0,2,4,6},new[]{1,3,5,6},new[]{0,2,3,5,6},new[]{0,1,3,4,5}};
        for(int i=0;i<4;i++){
            var fixture=Fixture(groups[i]);
            check(VariantSight.Read(fixture,"")?.First==i,"实跑像素路径，合成耐久条方向 "+i);
            var big=new TransformedBitmap(fixture,new ScaleTransform(1920d/854,1080d/480));
            check(VariantSight.Read(big,"")?.First==i,"1080p 归一化 "+i);
        }
        for(int a=0;a<3;a++)for(int b=0;b<3;b++){
            var lamps=Fixture(groups[0],top:a,bottom:b,sand:false);
            foreach(var id in new[]{"ro3_n_5_6","ro3_e_5_6"}){
                var seen=VariantSight.Read(lamps,id);
                check(seen?.First==a&&seen.Extra==b,$"合成双排密语仪 {id} {a}+{b}");
            }
        }
        check(VariantSight.Read(Fixture(groups[0],top:1,bottom:2,sand:false,conflict:true),"ro3_n_5_6") is {First:-1,Extra:2},"同排双亮点不猜，上下排互不干扰");
        for(int s=1;s<=3;s++){
            var guards=VariantSight.Read(Fixture(groups[0],shields:s,sand:false),"ro3_e_4_7");
            check(guards?.Extra==(s==3?-1:s)&&guards.First==-1,"合成禁区盾卫和冲突拒认 "+s);
            check(VariantSight.Read(Fixture(groups[0],shields:s),"")?.Extra==(s==3?2:-1),"黄沙须同时看到两名盾卫 "+s);
        }
        check(VariantSight.Read(Fixture(groups[0],shields:1,sand:false,healthBar:true),"ro3_n_4_7")?.Extra==-1,"禁区两条干员蓝条不计作左右盾卫");
        check(VariantSight.Read(Fixture(groups[0],shields:3,healthBar:true),"")?.Extra==-1,"黄沙干员蓝条不计作宣告盾卫");
        for(int n=1;n<=3;n++)
            check(VariantSight.Read(Fixture(groups[0],droneCount:n),"")?.Extra==(n==1?-1:1),"黄沙补给机队列 "+n);
        var mixed=VariantSight.Read(Fixture(groups[0],shields:3,droneCount:3),"");
        check(mixed is {Conflict:true,Extra:-1},"黄沙两类同时可见不猜");
        check(VariantSight.Read(Fixture(groups[0],false),"")==null,"无战斗标识不识别");
        check(VariantSight.Read(new CroppedBitmap(Fixture(groups[0]),new Int32Rect(0,0,650,480)),"")==null,"不支持画幅不套坐标");
        var sample=VariantSight.Read(Fixture(groups[0]),"")!;
        var old=JsonSerializer.Serialize(run);
        mode="";ClearIcePins();ClearVariants();ResetEndingHit();
        ReceiveVariant(sample,600);check(LiveVariant()=="","无关名时单帧不出入口");
        ReceiveVariant(sample,1440);check(LiveVariant()==SamiVariants.Sand&&gameVariant?.First==0,"黄沙双帧匹配入口");
        RefreshHud();tap("分支打法 "+SamiVariants.Sand);
        tap("沙粒移动 ← 向左");tap("结构 E2");snap("manual",1366,768);
        tap("恢复自动");check(gameVariant?.First==0&&gameVariant.Down.Count==0,"手选后跟随实战");
        var label=gameVariant!;
        label.Choose(true,2);
        var features=Enumerable.Range(0,320).Select(i=>(byte)(i%51)).ToArray();
        lastVariantSample=new VariantSample(label.Stage.id){Secondary=features};sampleAt=Environment.TickCount64;
        check(RememberReference(label).Contains("已保存"),"明确操作后才记支援特征");
        cacheId="";
        check(CheckReference(lastVariantSample).Extra==2,"重读已保存特征");
        check(CheckReference(new VariantSample(label.Stage.id){Secondary=new byte[320]}).Extra==-1,"不同支援样本拒认");
        check(VariantSight.MatchPatch(features,new(){{1,features},{2,features}})==-1,"相互冲突的模板不猜测");
        RememberReference(label,true);cacheId="";
        check(CheckReference(lastVariantSample).Extra==-1,"清除特征后不匹配");
        sampleAt=Environment.TickCount64-7000;
        check(RememberReference(label).Contains("清楚"),"过时画面不可记录");
        EndVariantBattle();check(gameVariant==null&&LiveVariant()==""&&lastVariantSample==null,"退场清空观测与入口");
        check(JsonSerializer.Serialize(run)==old,"不会更改干员、战绩与结局进度");
        foreach(var id in new[]{SamiVariants.Sand,"ro3_n_4_7","ro3_e_4_7"}){
            var plan=new SamiVariants(IceIntel.Find(id)!);
            var signal=new VariantSample(id,Extra:2);
            plan.Observe(signal,100);plan.Observe(new(id),900);
            check(plan.Extra<0,"支援遮挡不算第二帧 "+id);
            plan.Observe(signal,1800);
            check(plan.Extra==2&&plan.AutoFirst<0,"主项未确认仍提示支援 "+id);
            plan.Reset();plan.Observe(signal,100);plan.Observe(new(id){Conflict=true},900);plan.Observe(signal,1500);
            check(plan.Extra<0,"支援冲突中断连续证据 "+id);
            plan.Observe(signal,4100);check(plan.Extra<0,"支援超时重新读 "+id);
            plan.BreakSequence();plan.Observe(signal,4700);check(plan.Extra<0,"离开战场不跨镜头确认 "+id);
            plan.Observe(signal with{Extra=1},5200);plan.Observe(signal,5800);
            check(plan.Extra<0,"两次支援不同不自动切换 "+id);
        }
        ReceiveVariant(new VariantSample(SamiVariants.Sand,Extra:1),8000);
        ReceiveVariant(new VariantSample(SamiVariants.Sand,Extra:1),8600);
        check(LiveVariant()==SamiVariants.Sand&&VariantCaption(SamiVariants.Sand).Contains("无人机"),"先识别补给机时直接显示提示");
        EndVariantBattle();
        const string level="ro3_b_6_b";
        var sentry=new SamiVariants(IceIntel.Find(level)!);
        VariantSample wave=new(level,Extra:1);
        sentry.Observe(wave,1000);sentry.Observe(new(level),2000);
        check(sentry.Extra==-1,"分流只看清一次暂不确认");
        sentry.Observe(wave,3000);
        check(sentry.First==-1&&sentry.Extra==1&&sentry.Tips.First().Title=="第二波分流","漏看开局独立跟进第二波，容忍一次被挡");
        sentry.Reset();sentry.Observe(wave,0);sentry.BreakSequence();sentry.Observe(wave,1400);
        check(sentry.Extra==-1,"丢失战场后不拼接两次分流");
        sentry.Observe(wave with{Extra=0},2200);sentry.Observe(wave,3100);
        check(sentry.Extra==-1,"两次分流相冲突不切攻略");
        sentry.Observe(wave,5900);
        check(sentry.Extra==-1,"超过分流时限重新确认");
        sentry.Choose(true,0);sentry.Observe(wave,6500);
        check(sentry.Extra==0&&sentry.AutoExtra==1,"第二波手选优先，自动结果独立保留");
        sentry.Follow();check(sentry.Extra==1&&!sentry.Locked,"第二波恢复自动");
        sentry.Reset();sentry.Observe(new(level,0),900);sentry.Observe(new(level,0),1850);
        check(sentry.Pins.ContainsKey("H9")&&!sentry.Pins.ContainsKey("H8"),"御4 停留在 H9");
        sentry.Observe(wave,2250);sentry.Observe(wave,3000);
        check(sentry.Pins.ContainsKey("H8")&&!sentry.Pins.ContainsKey("H9"),"分流后清掉旧机位");
    }
}
