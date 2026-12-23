using I=Tide.IceIntel;
using VPlan=Tide.SamiVariants;
namespace Tide;
public sealed partial class Shell {
    void CheckVariants(Action<bool,string> check,Action<string,int,int> snap,Action<string> tap){
        var saved=JsonSerializer.Serialize(run);
        var z=I.Find(VPlan.Sand)!;var p=new VPlan(z);
        check(p.First<0&&p.Shelter.Count==0&&p.Priority.Count==0,"未确认时不推断风向");
        check(z.Terrain.devices!.Select(I.Cell).ToHashSet().SetEquals(VPlan.Walls.Append("B9")),"七堵墙和侦测器吻合");
        check(VPlan.Walls.All(w=>p.Tools(w).Any()),"每面墙有合法相邻装置格");
        string[] leads={"E2 F5","F10 E8","D5 D7","F10 D7"};
        for(int dir=0;dir<4;dir++){
            p.Reset();p.Pick(false,dir);
            check(string.Join(" ",p.Priority)==leads[dir],"两处加固优先级 "+dir);
            bool valid=true;
            for(int mask=0;mask<128;mask++){
                p.Reset();p.Pick(false,dir);
                for(int i=0;i<7;i++)if((mask&(1<<i))!=0)p.Wall(VPlan.Walls[i]);
                var expected=new HashSet<string>();
                for(int row=0;row<8;row++)for(int col=0;col<12;col++){
                    if(!p.Place(row,col))continue;
                    foreach(var wall in VPlan.Walls.Except(p.Down)){
                        var at=VPlan.At(wall);
                        bool behind=dir switch{0=>at[0]==row&&at[1]<col,1=>at[0]==row&&at[1]>col,2=>at[1]==col&&at[0]<row,_=>at[1]==col&&at[0]>row};
                        if(behind)expected.Add(VPlan.Key(row,col));
                    }
                }
                valid&=p.Shelter.SetEquals(expected)&&p.Priority.Count<=2&&p.Priority.All(w=>!p.Down.Contains(w)&&p.Covered(w).Any());
            }
            check(valid,"全 128 组墙体状态背风覆盖 "+dir);
        }
        p.Reset();p.Pick(false,0);p.Wall("E2");
        check(!p.Shelter.Contains("E4")&&p.Shelter.Contains("E10"),"前墙破损，后方另一面墙仍挡风");
        p.EditFixed=true;p.Wall("E2");check(p.Fixed.Count==0,"不加固已破墙");
        p.Wall("E8");p.Wall("F5");p.Wall("D7");
        check(p.Fixed.Count==2&&!p.Fixed.Contains("D7")&&p.Priority.Count==0,"第三套装置不放行");
        var cover=p.Shelter.ToHashSet();
        p.Pick(true,1);check(p.Pins.Values.Count(x=>x.Icon=="机")==3&&p.Shelter.SetEquals(cover),"无人机起点不改变挡风");
        p.Pick(true,2);check(p.Pins.Values.Count(x=>x.Icon=="盾")==2&&p.Pins.Values.All(x=>x.Icon!="机")&&p.Fixed.Count==2,"换支援时保留已加固墙");
        p.Reset();p.Pick(false,2);foreach(var w in VPlan.Walls)p.Wall(w);
        check(p.Shelter.Count==0&&p.Priority.Count==0&&p.Tips.Any(t=>t.Body.Contains("没有背风高台")),"全破后不再推荐已失效的高台");
        foreach(var id in VPlan.Stages){
            var variant=new VPlan(I.Find(id)!);
            var choices=variant.Rule;
            for(int a=-1;a<choices.First.Options.Length;a++)
            for(int b=-1;b<(choices.Extra?.Options.Length??0);b++){
                variant.Pick(false,a);variant.Pick(true,b);
                check(variant.Tips.Count>=2&&variant.Pins.Keys.All(k=>{
                    var at=VPlan.At(k);
                    return at[0]>=0&&at[1]>=0&&at[0]<variant.Stage.Terrain.grid.Length&&at[1]<variant.Stage.Terrain.grid[0].Length;
                }),id+" 分支 "+a+" "+b);
            }
        }
        OpenEndings(4);
        tap("分支打法 "+VPlan.Sand);
        snap("unknown",1200,700);
        int index=0;
        foreach(string text in p.Rule.First.Options){
            tap("沙粒移动 "+text);
            check(deskVariant!.First==index,"切换风向 "+index);
            snap("wind"+index,1366,768);index++;
        }
        tap("结构 F10");tap("标记加固");tap("结构 D7");
        check(deskVariant!.Down.SetEquals(new[]{"F10"})&&deskVariant.Fixed.SetEquals(new[]{"D7"}),"实点标记破墙与加固");
        snap("damage",1100,670);
        tap("重置分支");tap("退出分支");check(currentPage==EndingIndex,"退回四结局");
        foreach(string id in VPlan.Stages){
            selectedStage=Catalog.Stages.First(x=>x.id==id);labStage="";Nav(1);
            if(id==VPlan.Sand)snap("entry",1366,768);
            tap("分支打法 "+id);
            var spec=deskVariant!.Rule;
            tap(spec.First.Title+" "+spec.First.Options[0]);
            if(spec.Extra!=null)tap(spec.Extra.Title+" "+spec.Extra.Options[1]);
            snap(id,1200,700);
        }
        tap("分支行进预览");check(labStage=="ro3_b_6","返回原行进推演");
        tap("分支打法 ro3_b_6");
        OpenHome();Demo();mode="";ClearIcePins();
        void EventWords(params string[] values){
            var read=new Reading(null,null,false,"",values.Select(k=>new Box(k,55,385,128,33)).ToArray(),Array.Empty<Item>(),0,1280,720);
            endingHit=EndingWatch.Detect(new Run(),read);
        }
        EventWords("变化");check(LiveVariant()=="","孤立的变化不触发风向");
        EventWords("变化","进入战斗");check(LiveVariant()==VPlan.Sand,"战前事件关联风向");
        EventWords("出示视界邀约");check(LiveVariant()==VPlan.Sand,"出示选项关联风向");
        EventWords("维度流质");check(endingHit!=null&&LiveVariant()=="","战后奖励说明提到关名也不重开风向");
        endingHit=null;
        foreach(string id in VPlan.Stages){
            var stage=Catalog.Stages.First(x=>x.id==id);
            var caption=stage.kind switch{"普通"=>"作战","紧急"=>"紧急作战",_=>stage.kind};
            var readWords=new[]{new Box(stage.name,55,385,128,33),new Box(caption,55,405,128,33)};
            if(stage.kind=="普通"){
                var common=Catalog.Match(readWords.Take(1).ToArray(),out bool ambiguousName);
                check(common==null&&ambiguousName,"同名关卡不臆测难度 "+id);
            }
            var detected=Catalog.Match(readWords,out bool uncertain);
            ObserveIceHUD(new Reading(null,detected,uncertain,"",readWords,Array.Empty<Item>(),0,1280,720),true,false);
            check(LiveVariant()==id,"关卡浮栏匹配 "+id);ClearIcePins();
        }
        var words=new[]{new Box("黄沙幻境",55,385,128,33)};
        var match=Catalog.Match(words,out bool ambiguous);
        var sample=new Reading(null,match,ambiguous,"",words,Array.Empty<Item>(),0,1280,720);
        ObserveIceHUD(sample,false,false);
        check(LiveVariant()=="","未确认关名不抢入口");
        ObserveIceHUD(sample,true,false);RefreshHud();
        check(LiveVariant()==VPlan.Sand,"确认关名后显示风向入口");
        snap("dock",1366,768);
        tap("分支打法 "+VPlan.Sand);
        tap("沙粒移动 ← 向左");snap("hud",1366,768);
        check(mode=="变局"&&gameVariant?.First==1&&deskVariant?.Stage.id!=VPlan.Sand,"浮栏独立核对");
        check(JsonSerializer.Serialize(run)==saved,"查看打法不影响任何本局记录");
        CheckVariantFollow(check,snap,tap);
        CheckMechanisms(check,snap,tap);
        ResetSami();check(gameVariant==null&&deskVariant==null,"新开局清空");
    }
}
