using static Tide.EndingBook;
namespace Tide;
public sealed partial class Shell {
    void CheckEndings(Action<bool,string> check,Action<string,int,int> page,Action<string> tap){
        Reading Word(params string[] words)=>new(null,null,false,"",words.Select(w=>new Box(w,55,385,128,33)).ToArray(),Array.Empty<Item>(),0,1280,720);
        var r=new Run();
        check(All.Length==(Catalog.Sami||Catalog.Topic=="blackflow"?4:5),"各主题结局数量");
        check(EndingRoute.Selected(r).Length==0&&EndingWatch.Detect(r,Word("希望","领取奖励"))==null,"开局无强制选择");
        (string signal,int id)[] official=Catalog.Sami?new[]{("搜索营地",2),("征求凛视的意见",3),("听取凛视的意见",3)}:
            Catalog.Sarkaz?new[]{("用构想补足缺陷",3),("终曲合声",5)}:
            Catalog.Sui?new[]{("“小磨唧”",5),("触碰卷轴",4)}:new[]{("尝试探索树的源头",3)};
        foreach(var (signal,id) in official){
            var freshRun=new Run{Floor=3};EndingRoute.Set(freshRun,new[]{id});
            string beforeWord=JsonSerializer.Serialize(freshRun);
            var found=EndingWatch.Detect(freshRun,Word(signal));
            check(found is {Specific:true}&&found.Options.Contains(id)&&JsonSerializer.Serialize(freshRun)==beforeWord&&
                EndingWatch.Detect(freshRun,Word(signal,"收藏品图鉴"))==null,"国服选项和图鉴分开，只提示 "+signal);
        }
        var fresh=new Run();
        string exclusive=Catalog.Sami?"路网":Catalog.Sui?"云与漆":Catalog.Sarkaz?"先知长角":"怦然信标";
        var before=EndingRoute.Possessions(fresh);
        _=EndingWatch.Detect(fresh,Word(exclusive));
        check(!EndingRoute.SyncConfirmed(fresh,before)&&!EndingRoute.Active(fresh),"只看见信物不会改变选择");
        fresh.Bag.Add(new(exclusive,"收藏品"));
        check(EndingRoute.SyncConfirmed(fresh,before)&&EndingRoute.Selected(fresh).SequenceEqual(new[]{3}),"新确认信物后自动跟进");
        EndingRoute.Set(fresh,Array.Empty<int>(),true);
        check(!EndingRoute.SyncConfirmed(fresh,before)&&EndingRoute.Selected(fresh).Length==0,"仅提醒不会自动跟进");
        if(!Catalog.Sami){
            var manual=new Run();int step=Catalog.Sui?1:0;
            EndingRoute.Mark(manual,All[2],step,3);
            check(EndingRoute.Block(manual,All[3])!="","已提交的互斥分支");
            EndingRoute.Mark(manual,All[2],step,3);
            check(EndingRoute.Block(manual,All[3])=="","撤回错误提交可再改线");
        }
        foreach(var b in All){
            check(b.Unlock.Length>0&&b.Steps.All(v=>v.Advice.Length>0),"前置与任务 "+b.Title);
            EndingRoute.Set(r,new[]{b.Id});
            for(int i=0;i<b.Steps.Length;i++){
                string signal=b.Steps[i].Signals.Split('|').FirstOrDefault(x=>x.Length>=3)??"";
                if(signal!=""){
                    int old=EndingRoute.Progress(r,b);
                    var hit=EndingWatch.Detect(r,Word(signal));
                    check(hit!=null&&hit.Options.Contains(b.Id)&&EndingRoute.Progress(r,b)==old,"事件只提示 "+signal);
                }
                EndingRoute.Mark(r,b,i,2);
                check(EndingRoute.Progress(r,b)==i+1,"确认 "+b.Title+" "+i);
            }
            EndingRoute.Mark(r,b,0,2);
            check(EndingRoute.Progress(r,b)==0,"重新核对 "+b.Title);
        }
        int[] chain=Catalog.Sami?new[]{2,3,4}:Catalog.Sarkaz?new[]{2,3,5}:Catalog.Sui?new[]{2,4,5}:new[]{2,4};
        EndingRoute.Set(r,chain);
        EndingRoute.Set(r,new[]{1,2});
        check(EndingRoute.Selected(r).SequenceEqual(chain),"一二互斥");
        if(!Catalog.Sami){
            EndingRoute.Set(r,new[]{3,4});
            check(EndingRoute.Selected(r).SequenceEqual(chain),"三四互斥");
        }
        var restored=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(r))!;
        check(EndingRoute.Selected(restored).SequenceEqual(chain),"保存与恢复连打");
        r.Ending!.Topic="foreign";
        check(!EndingRoute.Active(r),"隔离主题");
        r=new Run{Floor=4};
        if(Catalog.Sami){
            EndingRoute.Set(r,chain);
            check(EndingWatch.Detect(r,Word("获得空无","获得伤痕","坍缩值+4"))?.Options.Contains(2)==true,"失与得选项联合核对");
            var fixture=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","words"));
            if(File.Exists(Path.Combine(fixture,"BV1oXYQzCEUR-4640.json"))){
                foreach(int sec in new[]{4640,4648,4649,4650}){
                    var file=Path.Combine(fixture,"BV1oXYQzCEUR-"+sec+".json");
                    var words=JsonSerializer.Deserialize<Box[]>(File.ReadAllText(file))!;
                    var signal=EndingWatch.Detect(r,Word() with{Words=words,Floor=5});
                    check((sec<4649?signal?.Specific!=true:signal is {Specific:true}&&signal.Options.Contains(2))
                        &&EndingRoute.Progress(r,All[1])==0,"原录像 OCR 仅戴盔选项提示 "+sec);
                }
            }
            var map=new Board{template="sami",ok=true,auto=true,floor=4,nodes=new(){
                new(){x=.1,y=.5,current=true,col=0,type="作战"},new(){x=.4,y=.8,col=1,row=1,type="紧急作战"},
                new(){x=.7,y=.8,col=2,row=1,type="命运所指"},new(){x=.4,y=.2,col=1,type="诡意行商"},
                new(){x=.7,y=.2,col=2,type="安全的角落"}},edges=new(){new[]{0,1},new[]{1,2},new[]{0,3},new[]{3,4}}};
            var diverse=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(map))!;
            diverse.nodes[1].type=diverse.nodes[2].type=diverse.nodes[3].type="失与得";
            diverse.nodes[4].type="先行一步";
            check(SamiRoute.Solve(diverse,r,new MemoryReport(),0,0,0).Main?.First==3,"第四层优先覆盖两条前置");
            EndingRoute.Mark(r,All[2],0,3);
            check(SamiRoute.Solve(map,r,new MemoryReport(),0,0,0).Main?.First==1,"路网下一层走底路");
            var read=Word() with{Map=map};
            check(EndingWatch.Detect(r,read)?.Label.Contains("悲观者囚笼")==true,"识别紧急接命运");
            map.edges.Add(new[]{1,3});
            check(EndingWatch.Detect(r,read)?.Label.Contains("悲观者囚笼")!=true,"有纵线不认底路");
            map.edges.RemoveAt(4);map.rewrite=true;
            check(EndingWatch.Detect(r,read)==null,"改写画面排除");
            r.Bag.Add(new("视界邀约","收藏品"));
            check(!EndingRoute.Wants(r,5).Contains("不期而遇")&&EndingRoute.Wants(r,6).Contains("不期而遇"),"三接四延后至六层");
            check(EndingWatch.Detect(r,Word("变化","出示视界邀约"))!.Label.Contains("别提前"),"提前取流质警示");
            check(EndingWatch.Detect(new Run(),Word("变化"))==null,"单独变化不足为据");
        }else if(Catalog.Sui){
            EndingRoute.Set(r,chain);
            check(!EndingRoute.Wants(r,9).Contains("故肆"),"二五先留锭");
            var demo=GardenExample(3);
            r.Take(demo);
            int buy=demo.nodes.FindIndex(n=>n.type=="易与");
            var best=GardenPlan.Best(r,demo).FirstOrDefault();
            check(best!=null&&best.First==buy&&best.Why.Contains(All[3].Title),"残识从已点亮的路前往易与");
            GardenData.Info(r).OverLife=5;
            check(EndingRoute.Garden(r,demo,buy)==null,"生命不足时不为长盒绕路");
            check(EndingWatch.Detect(r,Word("点墨生器"))?.Label.Contains("先换隐蝶墨")==true,"点睛前保留买墨资金");
            r.Bag.Add(new("隐蝶墨","收藏品"));
            check(EndingRoute.Wants(r,9).Contains("故肆"),"有墨后再选点睛");
        }else if(Catalog.Sarkaz){
            EndingRoute.Set(r,chain);
            check(r.Sarkaz!.Second&&r.Sarkaz.Third&&!r.Sarkaz.Fourth&&r.Sarkaz.Fifth,"路线目标同步");
            var demo=StorySample();
            r.Sarkaz.Life=5;
            check(SarkazRoute.Find(r,demo,1).Best?.First.Index==4,"萨卡兹优先直达方盒机会");
            r.Bag.Add(new("先知长角","收藏品"));
            check(!EndingRoute.Wants(r,4).Contains("失与得")&&EndingRoute.Wants(r,9).Contains("命运所指"),"真相与断章");
            check(EndingWatch.Detect(r,Word("一片莲瓣"))?.Label.Contains("冲突")==true,"方盒后不误导取莲瓣");
        }else{
            r.Floor=2;EndingRoute.Set(r,chain);
            var b=new Board{floor=2,ok=true,nodes=new(){new(){current=true},new(){type="险路尽头",col=1},new(){type="诡意行商",col=2}},edges=new(){new[]{0,2}}};
            check(EndingRoute.Flow(r,b).Contains("诡意行商"),"不跨断路");
            b.edges.Add(new[]{0,1});
            check(EndingRoute.Flow(r,b).Contains("险路尽头"),"二层救人优先");
            r.GoldOverride=5;
            check(!EndingRoute.Flow(r,b).Contains("险路尽头"),"不足十锭不推荐救人");
            var only4=new Run{GoldOverride=10};
            EndingRoute.Set(only4,new[]{4});
            foreach(var t in Catalog.Maps.Where(t=>t.floor<=2)){
                var board=Board.Preview(t);board.auto=true;only4.Floor=board.floor;
                board.nodes.Single(n=>n.type=="起点").current=true;
                var ends=board.nodes.Where(n=>n.type=="终点").ToHashSet();
                foreach(var n in ends)n.type="未知";
                check(EndingRoute.ExitHints(board).SetEquals(ends)&&EndingRoute.Flow(only4,board).Contains("出口候选"),
                    "已核对出口构型 "+t.id);
                var hint=EndingWatch.Detect(only4,Word() with{Map=board});
                check(hint is {Specific:false}&&hint.Label.Contains("出口候选")&&ends.All(n=>n.type=="未知"),"只提示不改图 "+t.id);
                foreach(var n in ends)n.type="险路小径";
                check(!EndingRoute.Flow(only4,board).Contains("险路尽头"),"小径不替代尽头 "+t.id);
                foreach(var n in ends)n.type="未知";
                board.edges.RemoveAt(0);
                check(EndingRoute.ExitHints(board).Count==0,"残图不推断 "+t.id);
            }
        }
        // Synthetic words only. Compare the same event with and without a
        // confirmed requirement. Reading a choice must not record its outcome.
        {
            var cue=new Run{Floor=5};
            EndingRoute.Set(cue,Catalog.Sami?new[]{2,3,4}:Catalog.Sui?new[]{2,4,5}:Catalog.Sarkaz?new[]{2,3,5}:new[]{2,3});
            string Show(params string[] visible){
                string pre=JsonSerializer.Serialize(cue);
                var label=EndingWatch.Detect(cue,Word(visible))?.Label??"";
                check(pre==JsonSerializer.Serialize(cue),"提示不写入 "+visible[0]);
                return label;
            }
            void Put(string what)=>cue.Bag.Add(new(what,"收藏品"));
            if(Catalog.Sami){
                check(Show("走过萨米的臂膀").Contains("核头盔"),"先核头盔");
                Put("树痕之盔");
                check(Show("走过萨米的臂膀").Contains("戴上"),"有盔再戴");
                check(Show("维度流质").Contains("别提前"),"选项不是流质");
                Put("维度流质");
                check(Show("维度流质").Contains("永恒之尘"),"流质在手核转线");
                cue.Floor=6;
                check(!Show("维度流质").Contains("别提前"),"六层不提示再等");
            }else if(Catalog.Sui){
                cue.Floor=9;
                check(Show("点墨生器").Contains("希望和锭"),"清零前分别提醒");
                Put("隐蝶墨");cue.Floor=5;
                check(Show("祠堂口").Contains("核墨化残碑"),"有墨仍核碑");
                Put("墨化残碑");
                check(Show("祠堂口").Contains("奉碑"),"有碑仍需奉碑");
                check(Show("触碰卷轴").Contains("沿途"),"入卷与沿途互斥");
                cue.Floor=8;
                check(Show("谋定").Contains("不可撤回"),"阴影前提醒一次性选择");
            }else if(Catalog.Sarkaz){
                check(Show("尾页").Contains("先核"),"尾页先核誓言");
                Put("纯白花瓣");Put("无字地契");
                check(Show("尾页").Contains("解读"),"两件不等于誓言");
                Put("巴别塔誓言");
                check(Show("尾页").Contains("报出"),"有誓言报名讳");
                check(Show("用构想补足缺陷").Contains("2 缕"),"事件费用单独核");
                check(Show("一片莲瓣","一个方盒").Contains("方盒"),"双选同时出现按路线");
                EndingRoute.Set(cue,new[]{2,4,5});
                check(Show("一片莲瓣","一个方盒").Contains("莲瓣"),"切换计划看另一项");
                check(Show("轻舟共渡").Contains("两名对空"),"双莲另核两人");
            }else{
                cue.Floor=4;
                check(Show("未涉足之树","尝试探索树的内部").Contains("内部"),"内部不发信标");
                check(Show("未涉足之树","尝试探索树的内部","尝试探索树的源头").Contains("确认是源头"),"有源头核派人");
                EndingRoute.Mark(cue,All[2],0,4);
                check(Show("未涉足之树").Contains("归队"),"已派不再派");
                Put("怦然信标");
                check(Show("未涉足之树").Contains("已有信标"),"持有信标不再派");
                cue.Floor=5;Put("沙盘β");
                check(Show("好奇心与死").Contains("50"),"单盘先看价");
                Put("沙盘α");
                check(Show("好奇心与死").Contains("不用再付"),"双盘不再定位");
                check(Show("窥视箱中").Contains("不能离开"),"保护前条件");
            }
        }
        r.Done=true;
        check(EndingWatch.Detect(r,Word("木裂前兆","孤注一掷","谋定","窥视箱中"))==null,"结算后不提醒");
        page("home",1366,768);
        EndingRoute.Set(run,Array.Empty<int>());
        foreach(int id in chain){
            var name=All[id-1].Title;
            OpenHome();tap("结局 · "+name);tap("加入路线 · "+name);
        }
        check(SelectedGoals().SequenceEqual(chain),"首页实际选择连打");
        page("route",1366,768);page("narrow",1100,670);
        tap("仅提醒");check(SelectedGoals().Length==0,"退出目标");
        Undo();check(SelectedGoals().SequenceEqual(chain),"撤销后保留");
        MainRoute();page("map",1366,768);
        Demo();mode="结局";RefreshHud();page("hud",1366,768);
        OpenHome();page("selected",1366,768);
        check(EndingRoute.Selected(new Run()).Length==0,"下局不继承");
    }
}
