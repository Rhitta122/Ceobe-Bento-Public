namespace Tide;
public sealed partial class Shell
{
    Stage selectedStage;
    string query="",kind="",itemType="",itemQuery="",noteKey="",sceneKey="";
    UIElement StagesPage(){
        if(labStage!=""&&labStage==selectedStage.id&&IceIntel.Find(labStage) is { } active)return Practice(active);
        var detail=new Border();var search=Input(query,"查关名、关卡 ID 或敌人名称");AccentInput(search);var list=V();
        var filters=new WrapPanel{Margin=M(0,10,0,6)};
        foreach(var k in new[]{"","普通","紧急","首领","其他"})filters.Children.Add(Chip(k==""?"全部":k,kind==k,()=>{kind=k;Nav(1);}));
        var count=T("",12,Sub);
        void Fill(){
            query=search.Text;var q=query.Trim();list.Children.Clear();
            foreach(var st in Catalog.Stages){
                if(Catalog.Sui){
                    if(kind=="其他"?st.kind.StartsWith("首领")||st.kind is "普通" or "紧急":kind!=""&&!st.kind.StartsWith(kind))continue;
                }else if(kind=="其他"?(st.kind is "普通" or "紧急" or "首领"):(kind!=""&&kind!=st.kind))continue;
                if(!st.Label.Contains(q)&&!st.id.Contains(q,StringComparison.OrdinalIgnoreCase)&&!st.enemies.Any(n=>n.name.Contains(q)))continue;
                bool on=selectedStage.id==st.id;
                var b=B("",()=>{selectedStage=st;Fill();detail.Child=Details(st);Transit.Reveal(detail,!testing,151);},on?Slate:"Transparent",Ink,41);
                b.Content=Pair(T(st.name,14,on?Mint:Ink,on),T(Catalog.Sui&&GardenData.Tag(st.id) is {Length:>0} title?title:st.kind,12,st.kind=="紧急"?Amber:Sub));
                if(on)LeafRow(b,true,Alloy);
                else {b.BorderBrush=C(InkAt(Skin.Stroke,"5C"));b.BorderThickness=M(0,0,0,1);}
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;list.Children.Add(b);
            }
            count.Text=list.Children.Count+" 个变体";if(list.Children.Count==0)list.Children.Add(WrapText("没有对应记录，请换一个关键词。"));
        }
        var find=new Grid();
        var hint=WrapText("搜索关名、ID 或敌人",12,Muted,M(11));hint.IsHitTestVisible=false;
        void Hint()=>hint.Visibility=search.Text.Length==0&&!search.IsKeyboardFocused?Visibility.Visible:Visibility.Collapsed;
        search.TextChanged+=(_,_)=>Hint();search.IsKeyboardFocusedChanged+=(_,_)=>Hint();Hint();find.Children.Add(search);find.Children.Add(hint);
        var left=Lacquer(Area(V(Pair(FolioHeading(1,"关卡","STAGE",true),count),Gap(11),find,filters),Scroll(list)),13,true);left.Width=Math.Clamp(Width*.283,250,325);left.Margin=M(0,0,10);
        search.TextChanged+=(_,_)=>Fill();Fill();detail.Child=Details(selectedStage);
        return StyleKit.Left(left,detail);
    }

    UIElement Details(Stage s){
        var terrain=Catalog.Sami?IceIntel.Find(s.id):null;
        var info=V(StageBand(s,terrain),Rule(),FieldTitle(Catalog.Sui?"基础敌方构成":"敌方构成","ENEMY INFO"),Gap(6));
        if(terrain is { } intel){
            var launch=Key("行进预览  ›",()=>{labStage=selectedStage.id;Nav(1);});
            var spec=SamiVariants.Find(s.id);
            if(spec==null)info.Children.Insert(1,MarginOf(launch,M(0,5,0,3)));
            else info.Children.Insert(1,V(H(MarginOf(VariantKey(s.id,false,"分支打法  /  "+spec.Key),M(0,5,9,3)),MarginOf(launch,M(0,5,0,3))),WrapText(spec.Look,13,Sub,M(0,3,0,5))));
            info.Children.Add(IntelCard(intel));
        }
        info.Children.Insert(1,MarginOf(JournalCue(s,false),M(0,9,0,2)));
        foreach(var text in new[]{ResourceLine("map",s.id),ResourceLine("guide",s.id),ResourcePrediction(s.id)})
            if(text!="")info.Children.Add(WrapText(text,13,Mint,M(0,3,0,5)));
        if(s.note.Length>0)info.Children.Add(WrapText(s.note,13,Amber,M(0,3,0,9)));
        foreach(var n in s.enemies){
            var b=B("",()=>Link("https://prts.wiki/w/"+Uri.EscapeDataString(n.name)),Bg,Ink,48);
            LeafRow(b,false,Alloy);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.Content=Pair(StyleKit.Left(MarginOf(V2.Picture(n.id,n.name,39),M(0,0,12)),T(n.name+"   ↗",14)),T("× "+n.Count,14,Ink,true));b.Margin=M(0,0,0,5);b.ToolTip="打开 PRTS 敌人资料";info.Children.Add(b);
            if(ResourceLine("enemy",n.id) is {Length:>0} tip)info.Children.Add(WrapText(tip,12,Sub,M(0,0,0,5)));
        }
        info.Children.Add(WrapText("点击敌人查看 PRTS。数量区间表示配置可能变化，部分召唤、增援和特殊变体未收录。",12,Muted,M(0,6)));
        var links=new WrapPanel();
        void Add(string label,Action click,bool primary=false){links.Children.Add(MarginOf(primary?Key(label,click):B(label,click),M(0,4,7)));}
        if(Catalog.Sui){
            info.Children.Insert(1,GardenStageInfo(s));
            Add("对照本局打法",()=>{gardenTarget=s.id;GardenGo(false,3);});
            if(GardenData.N18.Value.GetValueOrDefault(s.id) is {} delta)
                Add("难度来源 ↗",()=>Link(delta.Source));
        }
        if(Catalog.Sarkaz){
            Add("打法与录像",()=>{storyGoal=s.id;storyCase="";StoryGo(false,4);});
            if(SarkazData.Details.Value.TryGetValue(s.id,out var d))info.Children.Insert(1,WrapText(
                $"{d.cols} × {d.rows} 格　·　基础部署位 {d.baseLimit}　·　初始费用 {d.cost}　·　"+string.Join("、",s.floors.Select(SarkazData.Area)),13,Mint,M(0,4)));
        }
        if(Catalog.Sami&&BossGuide.Routes.Any(p=>p.id==s.id))Add("按本局看打法",()=>{
            Change(r=>{r.BossGoal=s.id;r.Log("首领目标 · "+s.name);},false);OpenCoach(false);
        },true);
        Add(run.StageId==s.id?"本局已选":"设为当前关卡",()=>UseStage(s),true);Add("Tomimi ↗",()=>Tomimi(s));Add("出怪图 ↗",()=>Link("https://map.ark-nights.com/map/"+s.id));Add(Catalog.Sui?"界园资料 ↗":Catalog.Sami?"萨米资料 ↗":"路标 ↗",()=>Link(Catalog.Wiki));
        return Lacquer(Area(new Border(),Scroll(info),V(MapRule(7),links)),15);
    }
    string Scene()=>sceneKey.Length>0?sceneKey:run.Stage is Stage st?"关卡 · "+st.Label:run.Floor>0?Catalog.AreaName(run.Floor):Catalog.Theme;
    string ReadNote(string key){
        string path=db.NotePath(key);return File.Exists(path)?File.ReadAllText(path):"";
    }
    Board? historyMap;
    Run? old;
    UIElement Settings(){
        var groups=new[]{V(),V(),V(),V(),ReviewSettings(),JournalSettings(),ConnectionSettings(),ReleaseSettings(),FeedbackSettings()};
        var v=groups[0];
        void Setting(string name,string desc,UIElement control){
            v.Children.Add(Pair(V(T(name,15,Ink,true),WrapText(desc,12,Skin.Dim,M(0,4,18))),control));
            v.Children.Add(MapRule(12));
        }
        var preference=H(B("首页",OpenHome,Skin.Active,Ink,32),MarginOf(B("预览浮栏",Demo,Skin.Accent,Skin.InkOnAccent,32),M(6)));
        Setting("界面主题   /   "+Skin.Name,Catalog.Theme+"    ·    首页、地图和局内浮栏跟随当前肉鸽。Ctrl + 1 / 2 / 3 / 4 切换。",preference);
        if(!example)Setting("跟随游戏地图","官服 PC 或启用适配的模拟器自动读取时，连续确认地图或整局结算标题后切换主题。手动选择后暂停联动 30 秒。",StateSwitch("跟随游戏地图",followGame,FollowToggle));
        bool landing=db.Setting("landing","1")=="1";
        Setting("打开便当时","启动时显示的位置。后台呼出仍直接准备地图。",Pick(landing?"主题首页":"探索地图",new[]{"主题首页","探索地图"},i=>{db.Set("landing",i==0?"1":"0");Nav(5);},122));
        v.Children.Add(NavigatorSettings());v.Children.Add(Rule(13));
        Setting("界面动效","切页、浮栏、按压和开关反馈。跟随 Windows 的减少动画设置。",StateSwitch("界面动效",motion,()=>{
            motion=!motion;RestoreTransitions();db.Set("motion",motion?"1":"0");Nav(5);
        }));
        if(Catalog.Sami)Setting("首页场景","雪原和极夜可随时切换。",StateSwitch("首页场景",night,SwitchSky,"极夜","雪原"));
        v=groups[1];
        var keys=new[]{"Tab","F7","F8","F9","F10"};
        Setting("游戏内快捷键",ShortcutHint(example,target!=null,hotkey,tabEligible),Pick(hotkey,keys,i=>SetGameKey(keys[i]),100));
        tabHelpPane=new Border();v.Children.Add(tabHelpPane);RenderTabPane();
        AddBorderOption(v);
        AddDisplayOptions(v);
        Setting("地图扫描提示","拖动游戏地图时自动拼图。关闭提示不影响自动读取。",H(
            Named(B("重看引导",()=>{SetupGuide(true,true);Nav(5);Say("下次读到本主题地图时显示引导。");},Lift,Ink,32,null,9),"重看引导"),
            StateSwitch("地图扫描提示",guideEnabled,()=>{SetupGuide(!guideEnabled);Nav(5);})
        ));
        Setting("目标窗口",target?.Title??"等待明日方舟。可手动选择正确窗口，仅采集所选客户区。",B("选择窗口",SelectTarget));
        Setting("自动读取","只在游戏前台间隔读取，切换到其他窗口时暂停。关闭后可用 F5 手动读取。",B(autoScan?"已开启":"已关闭",()=>{autoScan=!autoScan;InterruptSettlement();ResetIceWindow();autoPrev="";db.Set("scan",autoScan?"1":"0");epoch++;capture?.Reset();Nav(5);},autoScan?Slate:Lift,autoScan?Mint:Sub));
        if(!example)Setting("自动识别结算",autoScan?"官服 PC 前台连续确认整局标题后切换小刻表情。分数可手动补录。":"需先开启自动读取。仍可在首页手动结算。",
            StateSwitch("自动识别结算",automaticResults,ToggleSettlement));
        bool enemies=db.Setting("enemies","1")=="1";
        if(Catalog.Sami)Setting("地图记忆","采用公开路线、双帧确认的本机地图和已复核录像。关闭后暂停学习和提示，保留原始足迹。",B(learnMaps?"已开启":"已关闭",()=>{
            learnMaps=!learnMaps;ResetIceWindow();epoch++;db.Set("sami-memory",learnMaps?"1":"0");ForgetReport();autoPrev="";Nav(5);RefreshHud();
        },learnMaps?Slate:Lift,learnMaps?Mint:Sub));
        Setting(Catalog.Sarkaz?"敌人信息":"敌人头像",Catalog.Sarkaz?"战前详情确认后显示敌人简称，悬停查看数量，点击查阅 PRTS。":"确认当前战前详情后，在快捷栏下展示。点击头像查阅 PRTS。",V2.Pill(enemies?"已开启":"已关闭",()=>{db.Set("enemies",enemies?"0":"1");Nav(5);},enemies));
        if(Catalog.Sarkaz){
            Setting("本机刷新复盘","核对刷新前后、提示和余额后才积累本局样本。导入与手动修改不参与。关闭后保留原始足迹。",B(storyLearn?"已开启":"已关闭",()=>{
                storyLearn=!storyLearn;db.Set("sarkaz-memory",storyLearn?"1":"0");storyTrace.Reset();Nav(5);
            },storyLearn?Slate:Lift,storyLearn?Mint:Sub));
            Setting("手动读图区域","仅在手动读取、区域名未辨清时使用。自动识别仍需读到区域。",Pick(Catalog.Names[floorHint],Catalog.Names,i=>{floorHint=i;Nav(5);}));
        }
        if(!Catalog.Sami&&!Catalog.Sarkaz&&!Catalog.Sui)Setting("地图楼层提示","无法辨别楼层时用于辅助识图。专用地图识别支持第 1–5 层。",Pick(Catalog.Names[floorHint],Catalog.Names.Take(6),i=>{floorHint=i;Nav(5);}));
        v=groups[2];
        var goldFresh=Catalog.Sui?GardenBalanceGuard(run):null;
        var goldInput=Input((Catalog.Sui?GardenMarket.Ingots(run):run.GoldOverride)?.ToString()??"","源石锭数量");goldInput.Width=62;goldInput.MaxLength=4;
        Setting("源石锭",Catalog.Sui?"只用于本次读图。留空清除手记，换图后重新核对。":Catalog.Sarkaz?"本局手填，供比较行商路线。留空表示未知。":"地图最近读数 "+(run.Map?.gold?.ToString()??"未确认")+"。填入后优先使用手动值，留空保存恢复自动。",H(goldInput,MarginOf(B("保存",()=>{
            if(goldFresh!=null&&!goldFresh(run)){Nav(5);Say("地图或余额已更新，请按新画面填写。");return;}
            if(goldInput.Text.Trim().Length==0)Change(r=>{r.GoldOverride=null;if(Catalog.Sui)GardenData.Info(r).GoldChecked=false;});
            else if(int.TryParse(goldInput.Text,out int gold)&&gold>=0)Change(r=>{r.GoldOverride=gold;if(Catalog.Sui)GardenData.Info(r).GoldChecked=true;});
            else Say("请填写 0 至 9999。");
        }),M(6))));
        Setting("本局难度",Catalog.Sui?"N18 会单列已核对的敌人变化，打开外站不传本局数据。":Catalog.Sarkaz?"关系到纵移费用和混乱惩罚。打开 Tomimi 不附带本局参数。":"打开 Tomimi 前核对。未设置的数值不会主动传入。",Pick(run.Difficulty<0?"未设置":run.Difficulty.ToString(),new[]{"未设置"}.Concat(Enumerable.Range(0,Catalog.Sui||Catalog.Sarkaz?19:Catalog.Sami?16:17).Select(i=>i.ToString())),i=>{if(Catalog.Sui)GardenGrade(false,i-1);else Change(r=>r.Difficulty=i-1);},110));
        Setting(Catalog.Sami||Catalog.Sui?"本局区域":"本局楼层","用于查关和备忘录。读取新地图时会更新，保留历史记录。",Pick(run.Floor==0?"未设置":Catalog.Names[run.Floor],Catalog.Names.Select((s,i)=>i==0?"未设置":s),i=>{sceneKey="";Change(r=>{if(Catalog.Sui&&r.Floor!=i)GardenFlow.Invalidate(r);r.Floor=i;r.StageId="";r.Log("手动定层 · "+Catalog.Names[i]);});}));
        v=groups[3];
        Setting("严格离线",forceOffline?"本次通过 --offline 启动，所有主题保持离线。正常启动后恢复原设置。":"关闭外站、在线反馈、程序和资源联网更新和 AI 复盘。识图临时文件用完即清理。",B(forceOffline?"本次锁定":offline?"已开启":"已关闭",()=>{if(forceOffline){Say("本次仅离线使用，正常启动后可更改设置。");return;}offline=!offline;if(offline)StopExternal();db.Set("offline",offline?"1":"0");Nav(5);},offline?Slate:Lift,offline?Mint:Sub));
        Setting("使用声明","查看非官方声明、识图与联网范围、预测风险及素材来源。",
            Named(B("查看声明",()=>UseStatement.Review(deskWindow??this,Skin.Id)),"设置 · 查看使用声明"));
        Setting("本局档案与笔记",db.Root,B("打开目录",()=>Folder(db.Root)));
        Setting("资源与许可","关卡、物品与地图资源来自 MAA、Tomimi 及国服公开数据。",B("查看来源",()=>Folder(Path.Combine(Catalog.Base,"data"))));
        return OptionsDesk(groups);
    }
}
