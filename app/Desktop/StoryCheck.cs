using BG=Tide.BossGuide;
using SC=Tide.StoryCoach;
using SL=Tide.StoryLibrary;
using WL=Tide.WindowsList;
namespace Tide;

public sealed partial class Shell
{
    // Run with an isolated directory. All replay fixtures are structured
    // recognizer outputs from development examples. No test source is shipped.
    internal void StoryCheck(string dir,string[] args){
        var log=Path.Combine(dir,"sarkaz-tests.txt");
        File.WriteAllText(log,"");
        void Check(bool ok,string text){
            if(!ok)throw new InvalidDataException(text);
            File.AppendAllText(log,"通过  "+text+Environment.NewLine);
        }
        static Box Txt(string s)=>new(s,0,0,50,20);
        static Run Setup(int d=18,int z=5)=>new(){Difficulty=d,Floor=z,Sarkaz=new(){Life=5}};
        static Stage StageById(string s)=>Catalog.Stages.Single(x=>x.id==s);
        static SarkazEffects World(Run r)=>new(r,r.Floor);
        Check(Catalog.Topic=="sarkaz"&&Catalog.Stages.Length==126&&SarkazData.Details.Value.Count==126,"126 关卡和独立主题");
        Check(Catalog.Items.Length==511&&SarkazThoughts.Cards.Value.Count==54,"511 项与 54 种思绪");
        Check(SarkazData.World.Value.mix.All(m=>SarkazThoughts.Mix(m.b,m.a,"")?.Product==m.reward),"所有固定解读配方支持正反顺序");
        Check(SarkazThoughts.Mix("绝望","构想","")?.Product=="拯救"&&SarkazThoughts.Mix("拯救","构想","")?.Product=="停止","第五结局的两次解读");
        Check(StoryVision.Resolve(new[]{Txt("朝谒")},"",out var ambiguous)==null&&ambiguous,"朝谒同名变种不猜测");
        Check(StoryVision.Resolve(new[]{Txt("紧急作战"),Txt("建制")},"",out _)?.kind=="紧急","紧急与普通关名消歧");
        Check(StoryVision.Resolve(Array.Empty<Box>(),"授法",out _)?.id=="ro4_b_7","关名模板命中授法");
        var footer=Enumerable.Repeat((byte)200,1600*900).ToArray();
        Check(!RosterReader.RestoreFooter(footer),"正常编队页不做页脚校正");
        Array.Fill(footer,(byte)90,760*1600,140*1600);
        Check(RosterReader.RestoreFooter(footer)&&footer[804*1600+843]==200&&footer[804*1600+633]==90,
            "提交反馈时仅校正中列末位名条及其边缘");
        var r=Setup();var e=World(r);
        Check(Enumerable.Range(0,19).All(d=>World(Setup(d)).Vertical==(d<16?2:3))&&World(Setup(-1)).Vertical==null,"逐档核对 0 至 18 难度与未知难度");
        Check(Enumerable.Range(0,19).All(d=>World(Setup(d)).ConfusionExtra==(d>=11?3:d>=5?2:0)),"混乱部署费分档");
        Check(new Mind(1,45,30).Status=="混乱"&&new Mind(1,46,30).Status=="阻滞"&&new Mind(2,49,33).Limit==49,"等于阻滞点可走，奇数临界点向下取整");
        bool minimal=true;
        for(int c=1;c<=128;c++)for(int w=c;w<=c*2+9;w++){
            var m=new Mind(0,w,c);
            int drop=SarkazTravel.WeightRelief(m),lift=SarkazTravel.CapacityLift(m);
            minimal&=w-drop<=m.Limit&&w<=(c+lift)*3/2&&(drop==0||w-drop+1>m.Limit)&&(lift==0||w>(c+lift-1)*3/2);
        }
        Check(minimal,"穷举临界点 1 至 128 的最小减负量和提升量");
        var p=SarkazTravel.Check(e,new(13,118,73),2,3,true);
        Check(!p.Blocked&&p.Arrival==new Mind(10,109,73)&&p.Life==1,"纵向先付 3 缕，118 降 109 刚好可以走");
        p=SarkazTravel.Check(e,new(13,119,73),1,7,true,SarkazAction.Boundary);
        Check(p.Blocked&&p.Relief==1&&p.Lift==1,"进断章的两缕不能抵扣通行前的阻滞");
        r.Sarkaz!.CustomWeight=4;
        p=SarkazTravel.Check(World(r),new(9,63,44),5,7,true,SarkazAction.Boundary);
        Check(!p.Blocked&&p.Arrival==new Mind(6,51,44)&&p.Life==4&&p.After==new Mind(4,43,44)&&
              p.Detail.Contains("51/44")&&p.Detail.Contains("43/44"),"年度第 60 段先失去生命，再支付事件费恢复清晰");
        r.Sarkaz.CustomWeight=0;
        Check(SarkazTravel.Check(e,new(4,45,41),1,7,true,SarkazAction.Boundary).Missing==1,"入章费不足一缕");
        Check(SarkazTravel.Check(e,new(2,42,28),1,5,false).Life==1&&SarkazTravel.Check(e,new(null,42,28),1,5,true).Blocked,"混乱保底与未知余额");
        Check(SarkazTravel.Check(e,new(5,14,37),1,5,true).Blocked,"读数与每缕负荷矛盾时停止支付建议");
        var stuck=new Mind(8,72,40);
        var fails=SarkazTravel.Check(e,stuck,2,5,true);
        var edgeShop=SarkazTravel.Check(e,new(8,69,40),2,5,true);
        Check(fails.Blocked&&fails.After==stuck&&fails.Relief==3&&!edgeShop.Blocked&&edgeShop.Arrival==new Mind(5,60,40)&&
              SarkazTravel.Check(e,new(4,56,28),2,5,true).Relief==5&&SarkazTravel.Check(e,new(4,51,28),2,5,true).After==new Mind(1,42,28),
              "年度末局两次超出阻滞点都不扣费，减负后恰到60及42才能进店");
        Check(SarkazTravel.Check(World(Setup(15)),new(4,25,22),2,1,true).After==new Mind(2,19,22)&&
              SarkazTravel.Check(World(Setup(15)),new(9,32,34),2,1,true).After==new Mind(7,26,34)&&
              SarkazTravel.Check(World(Setup(15)),new(5,63,46),2,3,true).After==new Mind(3,57,46),
              "第六届决赛混沌和公害进场前后各扣2，财源广进同样扣2");
        var poem=Setup();poem.Sarkaz!.Era="奇观年代 · 鼎盛期";poem.Sarkaz.Fourth=true;
        poem.Bag.Add(new("片瓣","收藏品"));
        SarkazPayment Ride(int n,bool vertical=true)=>SarkazTravel.Check(World(poem),new(n,52,51),7,8,vertical,SarkazAction.Boats);
        Check(Ride(4).Missing==1&&Ride(5).After==new Mind(0,27,51),"未点亮战争诗歌，纵移加轻舟全付 5 缕");
        poem.Sarkaz.WarPoetry=true;
        var boatCost=Ride(7);
        Check(!boatCost.Blocked&&boatCost.Arrival==new Mind(4,37,51)&&boatCost.Collected==new Mind(5,42,51)&&
              boatCost.After==new Mind(3,32,51)&&boatCost.Life==7&&boatCost.Detail.Contains("战争诗歌 +1")&&boatCost.Detail.Contains("事件 −2"),
              "点刺死仇第一局 · 先付 3，再领 1，最后交 2。三次负荷分别为 37、42、32");
        var voyage=new SarkazPath(0,new[]{new SarkazMove(1,8,true,SarkazAction.Boats,null,boatCost,0,"")});
        Check(voyage.Required(0)==4&&voyage.Required(1)==5&&Ride(2).Missing==1&&Ride(3).Missing==1&&
              !Ride(4).Blocked&&!Ride(1,false).Blocked&&Ride(0,false).Missing==1,
              "开路先结清，进格的一缕可用于轻舟，预留只在最后结算");
        poem.Sarkaz.Reserve=1;
        Check(Ride(4).Blocked&&!Ride(5).Blocked&&Ride(1,false).Blocked&&
              SarkazTravel.Check(World(poem),new(4,92,51),7,8,true,SarkazAction.Boats).Relief==1,
              "不预支事件来解阻滞，预留一缕时不走刚够支付的轻舟");
        var artifacts=Setup();
        artifacts.Bag.Add(new("“文明的存续”","收藏品"));
        Check(EntryStrike(World(artifacts),false)==""&&EntryStrike(World(artifacts),true).Contains("不会触发"),
            "只有真伤增幅不会产生敌人进点伤害");
        artifacts.Bag.Add(new("“碎片大厦的回忆”","收藏品"));
        Check(EntryStrike(World(artifacts),true).Contains("为 12500")&&Catalog.Items.Count(i=>World(artifacts).Has(i.name))==2,
            "通道封锁复现进点伤害，按当前背包判断组合");
        var draw=Setup();draw.Sarkaz!.WarPoetry=true;
        draw.Bag.Add(new("片瓣","收藏品"));draw.Bag.Add(new("随身画笔","收藏品"));
        var ferry=SarkazTravel.Check(World(draw),new(9,51,34),8,8,false,SarkazAction.Boats);
        Check(!ferry.Blocked&&ferry.Life==7&&ferry.Collected==new Mind(10,53,34)&&
            ferry.Collected.Status=="阻滞"&&ferry.After==new Mind(8,49,34)&&ferry.After.Status=="混乱",
            "点刺死仇第二局 · 抵达可行，狭路所得引起阻滞后仍可选花瓣");
        draw.Bag.Clear();draw.Sarkaz.BandId="rogue_4_band_27";
        var twins=SarkazTravel.Check(World(draw),new(2,66,45),8,8,false);
        var shop=SarkazTravel.Check(World(draw),new(3,70,47),8,5,false);
        Check(!twins.Blocked&&twins.After==new Mind(3,69,45)&&twins.After.Status=="阻滞"&&
            !shop.Blocked&&shop.After==new Mind(4,73,47)&&shop.After.Status=="阻滞"&&
            SarkazTravel.Check(World(draw),shop.After,shop.Life,1,false).Relief==3,
            "点刺死仇第三局 · 战争诗歌与进店返还可能让下一步阻滞");
        var chosen=SarkazTravel.Check(World(draw),new(4,71,47),8,1,true);
        Check(!chosen.Blocked&&chosen.After==new Mind(1,62,47)&&chosen.After.Status=="混乱"&&
            chosen.Life==7,"点刺死仇第三局 · 编队确认纵移后仍混乱，预算计入计划耕种的附加费用");
        poem.Sarkaz.Era="";poem.Sarkaz.ScoutHope=true;poem.Sarkaz.ScoutIdea=true;
        Check(SarkazTravel.Check(World(poem),new(10,66,49),7,6,true).After==new Mind(7,57,49)&&
              SarkazTravel.Check(World(poem),new(11,70,49),7,6,true).Refund==0,
              "先行一步的进格希望与派遣归队带回的构想都不能垫路费");
        r.Sarkaz.BandId="rogue_4_band_27";e=World(r);
        var store=e.Refresh(4,0,false);
        Check(store is {Fee:0,Fixed:5}&&e.Refresh(4,0,null).Fee==null&&e.Refresh(4,0,true).Fee==1,"点刺分队首刷按楼层记账");
        Check(SarkazTravel.Check(e,new(2,25,30),1,5,true,SarkazAction.Store,store).Missing==1&&
            SarkazTravel.Check(e,new(3,25,30),1,5,true,SarkazAction.Store,store).After.Ideas==1,"进店返还不能垫付纵移");
        r.Bag.Add(new("先知长角","收藏品"));
        Check(World(r).Refresh(4,0,false).Conflict&&!new SarkazEffects(r,9).Horn,"点刺与长角冲突保守，长角不改断章");
        r.Sarkaz.BandId="rogue_4_band_18";r.Bag.Add(new("死魂灵残躯","收藏品"));e=World(r);
        Check(e.MaxRolls==3&&e.Refresh(5,0,true).Fee==0&&e.Refresh(4,1,true).Fee==1&&e.Refresh(5,3,true).Fee==null,"蓝图每格第一次免费与额外次数");
        r=Setup();r.Sarkaz!.Era="奇观年代 · 鼎盛期";r.Bag.Add(new("随身画笔","收藏品"));
        Check(World(r).Weight==4,"奇观鼎盛与画笔叠加");
        r=Setup();foreach(string name in new[]{"异族","背誓","集会"})r.Bag.Add(new(name,"灵感"));
        Check(SarkazThoughts.Reduce(r,World(r),new(5,57,50),true) is {Result:{Status:"清晰"},Items:{Length:2}},"按当前已记录的灵感组合保留尽量多的卡片");
        r=Setup(18,2);
        r.Sarkaz!.BandId="rogue_4_band_24";
        foreach(string name in new[]{"取食","抢夺","驱城"})r.Bag.Add(new(name,"灵感"));
        var down=new Board{ok=true,template="sarkaz",floor=2,auto=true,MindMap=new(){Meter=new(4,63,31),Prices=new(){1}},
            nodes=new(){new(){type="紧急作战",row=1,current=true},new(){type="得偿所愿",row=3}},edges=new(){new[]{0,1}}};
        var trial=SarkazRoute.Find(r,down);
        Check(trial.Best==null&&trial.Prepare.Single() is {Ready:{Ideas:4,Weight:59,Capacity:34},Items:{Length:3},Move:{Payment:{Toll:3,Arrival:{Ideas:1,Weight:50,Capacity:34},Life:4}}}
              &&down.MindMap.Meter==new Mind(4,63,31)&&r.Bag.All(v=>!v.used),"魂灵美愿第 2 局 · 三灵感加纵移后可走，试算不扣实物");
        r.Sarkaz.Reserve=2;
        Check(!SarkazRoute.Find(r,down).Prepare.Any(),"减负方案也不能透支预留构想");r.Sarkaz.Reserve=0;
        r.Bag[1]=r.Bag[1] with {used=true};
        Check(!SarkazRoute.Find(r,down).Prepare.Any(),"用过的灵感不能再用于解阻滞");
        r.Bag[1]=r.Bag[1] with {used=false};
        var kept=Setup(18,4);
        kept.Sarkaz!.CustomWeight=2;
        kept.Sarkaz.PreserveInspiration=true;
        kept.Sarkaz.BandId="rogue_4_band_24";
        kept.Bag.Add(new("抢夺","灵感"));
        kept.Bag.Add(kept.Bag[0] with {name="异族",used=true});
        kept.Bag.Add(kept.Bag[0] with {name="绝望",type="遗愿"});
        var charge=SarkazTravel.Check(World(kept),new(8,53,46),5,2,true);
        var noteKeep=SarkazThoughts.Departure(kept,World(kept),charge);
        Check(charge.Arrival==new Mind(5,47,46)&&charge.Confusion&&
            noteKeep.Contains("舍弃")&&noteKeep.Contains("46/46")&&!noteKeep.Contains("异族")&&!noteKeep.Contains("绝望")&&
            !kept.Bag[0].used,"保护已用灵感 · 舍弃只减负，不触发使用时临界点奖励");
        var demo=SarkazMemory.Copy(down);demo.floor=4;demo.MindMap!.Meter=new(8,76,46);
        var spare=SarkazRoute.Find(kept,demo);
        Check(spare.Best==null&&spare.Prepare.Single() is {Discard:true,Ready:{Weight:75,Capacity:46},Move:{Payment:{Arrival:{Weight:69,Capacity:46}}}}&&
            spare.Prepare[0].Detail.Contains("舍弃 抢夺")&&!kept.Bag[0].used,"舍弃后先核对实测值，路线才可用");
        kept.Bag[0]=kept.Bag[0] with {used=true};
        Check(SarkazThoughts.Departure(kept,World(kept),charge)==""&&!SarkazRoute.Find(kept,demo).Prepare.Any(),"不能重复消费已用灵感或把遗愿当灵感");
        var border=Setup();
        var cross=SarkazTravel.Check(World(border),new(7,49,44),5,7,true,SarkazAction.Boundary);
        var beforeEffect=SarkazTravel.Check(World(border),new(7,49,35),5,7,true,SarkazAction.Boundary);
        Check(cross.Arrival==new Mind(4,40,44)&&cross.After==new Mind(2,34,44)&&!cross.Confusion&&
            beforeEffect.Confusion&&beforeEffect.Life==4&&beforeEffect.After.Status=="清晰",
            "吓死杯 · 下移三缕和断章两缕按实际顺序扣费，进格混乱不能被事件抵消");
        down.MindMap.Meter=new(4,61,33);
        Check(SarkazRoute.Find(r,down).Prepare.Single().Items.Length==1,"纵向扣费后差 1 枚时不浪费额外灵感");
        down.MindMap.Meter=new(4,59,34);
        Check(SarkazRoute.Find(r,down).Best?.First.Payment.After==new Mind(1,50,34)&&
              !SarkazRoute.Find(r,down).Prepare.Any(),"复核读数后解锁下移");
        r=Setup();r.Sarkaz!.Temporary.Add("temp_update_9");
        Check(!World(r).Extra("ALCHEMY",2),"固化未满不套用临时提升");
        r.Sarkaz.Boosts["ALCHEMY"]=5;
        var gain=SarkazTravel.Check(World(r),new(4,66,44),7,12,false);
        Check(gain.Arrival==new Mind(4,66,44)&&gain.After==new Mind(5,69,44)&&gain.After.Status=="阻滞"&&
              SarkazTravel.Check(World(r),new(2,46,44),7,12,true).Missing==1,"去伪存真额外构想仅进格后增加并可能重新阻滞");
        var alchemy=SarkazTravel.Check(World(r),new(2,70,47),1,12,false);
        Check(!alchemy.Blocked&&alchemy.Arrival.Status=="混乱"&&alchemy.After==new Mind(3,73,47)&&alchemy.After.Status=="阻滞"&&
            SarkazTravel.Check(World(r),new(2,75,47),1,12,false).Blocked,
            "第七届初赛萧然Q · 临界47时减到70才右行，进格赠送构想后重新阻滞");
        var first=SarkazThoughts.Settle(gain.After,"绝望","构想",World(r));
        var second=SarkazThoughts.Settle(first!.Settled!.Value,"拯救","构想",World(r));
        Check(first is {Removed:8,Return:5,Settled:{Ideas:4,Weight:66}}&&second is {Return:5,Settled:{Ideas:3,Weight:63}}&&
              SarkazThoughts.Settle(new(1,5,33),"绝望","构想",World(r))?.Settled==null,"拟态死仇第 3 局 · 解读结算时放回产物重量并校验投入");
        r=Setup(18,2);r.Sarkaz!.Foresight=r.Sarkaz.Desensitized=true;e=World(r);
        r.Roster.AddRange(new[]{"寻澜","玛恩纳","梅","麒麟R夜刀","冬时","豆苗"});
        foreach(string n in r.Roster)r.Elite[n]=n is "玛恩纳" or "冬时" or "豆苗"?1:2;
        r.Sarkaz.Bearers=new(){"寻澜","玛恩纳","梅"};
        var roles=SarkazBearers.Members(r,e);
        Check(roles.Single(x=>x.Name=="寻澜").Size==7&&roles.Single(x=>x.Name=="梅").Size==6&&roles.Single(x=>x.Name=="玛恩纳").Size==5&&
              roles.Single(x=>x.Name=="麒麟R夜刀").Size==7&&roles.Single(x=>x.Name=="冬时").Size==4,"魂灵美愿第 3 局核对满重构的五个负荷值");
        var stopped=new Mind(3,46,31);
        Check(!SarkazBearers.Upgrades(r,e,stopped).Any(),"没有确认分担名单不得重复增加临界点");
        r.Sarkaz.ConfirmedBearers=SarkazBearers.Stamp(e,roles);
        Check(SarkazBearers.Upgrades(r,e,stopped).Single() is {Gain:2,Drop:{Length:1},Add:{Length:1}},"按已招队伍只计差额，临界点 31 到 33");
        down.MindMap!.Meter=new(3,57,31);
        r.Bag.Add(new("火海","灵感"));
        var arranged=SarkazRoute.Find(r,down);
        Check(arranged.Best==null&&arranged.Prepare.Single() is {Items:{Length:0},Ready:{Capacity:33},Move:{Payment:{Arrival:{Weight:48}}}},"替换分担人足够时不额外消耗灵感");
        down.MindMap.Meter=new(3,61,31);
        Check(SarkazRoute.Find(r,down).Prepare.Single() is {Items:{Length:1},Ready:{Weight:58,Capacity:33},Move:{Payment:{Arrival:{Weight:49}}}},"换人与一枚灵感共同解锁纵移");
        r.Bag.Add(new("未叙魔王残片","收藏品"));r.Team.Add("麒麟R夜刀");
        Check(SarkazRoute.Find(r,down).Prepare.Length==0,"扣攻击时不推荐出战干员新承担负荷");
        r.Elite["梅"]=1;
        Check(!SarkazBearers.Upgrades(r,e,stopped).Any(),"已选干员练度更正后重新确认");
        var swapRun=Setup(18,2);
        var ss=swapRun.Sarkaz!;
        ss.Foresight=ss.Desensitized=true;ss.CustomWeight=2;
        swapRun.Roster.AddRange(new[]{"寻澜","罗比菈塔","豆苗","迷迭香"});
        foreach(var n in swapRun.Roster)swapRun.Elite[n]=n=="寻澜"?2:1;
        swapRun.Team.AddRange(new[]{"罗比菈塔","寻澜","豆苗"});
        ss.Bearers=new(){"迷迭香","豆苗","罗比菈塔"};
        void ConfirmLoad(){var world=World(swapRun);ss.ConfirmedBearers=SarkazBearers.Stamp(world,SarkazBearers.Members(swapRun,world));}
        ConfirmLoad();
        var mobile=SarkazMemory.Copy(down);
        mobile.MindMap!.Meter=new(7,27,20);
        mobile.nodes[1].type="作战";
        var beforeCharge=SarkazRoute.Find(swapRun,mobile);
        Check(beforeCharge.Best?.First.Payment.Confusion==true&&beforeCharge.Prepare.Single() is
              {Ready:{Capacity:23},Move:{Payment:{Arrival:{Ideas:4,Weight:21},Confusion:false}}}&&mobile.MindMap.Meter==new Mind(7,27,20),
              "机动队 · 分担人仍可参战，付 3 缕后 21/20 混乱和 21/23 清晰");
        swapRun.Roster.Remove("罗比菈塔");swapRun.Roster.Remove("豆苗");
        swapRun.Roster.AddRange(new[]{"逻各斯","医疗阿米娅"});
        swapRun.Team=new(){"寻澜","医疗阿米娅","逻各斯"};
        foreach(string n in swapRun.Team)swapRun.Elite[n]=2;
        ss.Bearers=new(swapRun.Team);
        ConfirmLoad();
        SarkazBearers.Change? Spare(int n)=>SarkazBearers.Protect(swapRun,World(swapRun),new(5,n,28));
        Check(Spare(25)==null,"没有未叙魔王残片时不因出战而削减临界点");
        swapRun.Bag.Add(new("未叙魔王残片","收藏品"));
        Check(Spare(25) is {Gain:-2,Drop:{Length:1},Add:{Length:1}} guard&&guard.Add.Single()=="迷迭香"&&
              Spare(27)==null,"劳作的清晨读数试算 · 若额外持有残片，25/26 仍清晰，27/26 则不建议换");
        ss.ConfirmedBearers="";
        Check(Spare(25)==null,"分担人未经确认不保护性替换");
        r=Setup(8);r.Sarkaz!.Foresight=r.Sarkaz.Desensitized=true;
        Check(SarkazBearers.Size(World(r),"梅",4,2)==5&&SarkazBearers.Size(World(r),"麒麟R夜刀",6,2)==6,"难度不足 9 时通视不生效");
        r=Setup(18);
        Check(SarkazBearers.Size(World(r),"锡人",5,1)==6&&SarkazBearers.Size(World(r),"锡人",5,2)==14&&
              SC.Cost(World(r),BG.Actors["锡人"],false)==1,"锡人天赋只减首招价格并按精英等级额外分担");
        r.Sarkaz!.TinThree=true;
        Check(SarkazBearers.Size(World(r),"锡人",5,2)==15&&SC.Cost(World(r),BG.Actors["锡人"],true)==1,"潜能三分担额外增加 1，进阶仍需 1");
        var b=StorySample();r=Setup(18,b.floor);
        Check(b.Valid()&&b.Signature()==SarkazMemory.Copy(b).Signature(),"演示地图可序列化");
        foreach(int d in new[]{-1,0,15,16,18})foreach(int ideas in new[]{0,1,2,3,4,5,6,7,8,9}){
            var a=SarkazMemory.Copy(b);a.MindMap!.Meter=new(ideas,44,44);
            var j=Setup(d,b.floor);var options=SarkazRoute.Find(j,a);
            foreach(var path in options.Paths){
                var seen=new HashSet<int>{1};int i=1;int? balance=ideas;
                foreach(var step in path.Steps){
                    int dest=step.Index;
                    if(!seen.Add(dest)||a.nodes[dest].col<a.nodes[i].col||!a.edges.Any(x=>x.Contains(i)&&x.Contains(dest)))
                        throw new Exception("路线重复、倒退或无连线");
                    int expected=a.nodes[dest].col==a.nodes[i].col?(d<0?999:d>=16?3:2):0;
                    if(step.Payment.Toll!=expected||step.Payment.Before.Ideas!=balance||
                       balance<step.Payment.Refresh+step.Payment.Toll||balance+step.Payment.Refund<step.Payment.Outlay)
                        throw new Exception("连续通行账不平");
                    balance=balance-step.Payment.Outlay+step.Payment.Refund;i=dest;
                    if(step.Payment.After.Ideas!=balance)throw new Exception("余额不连续");
                }
            }
        }
        Check(true,"50 种起始条件，逐步检查纵线、前向边、不回头与余额");
        b.auto=true;b.MindMap!.Prices.Clear();
        Check(SarkazRoute.Find(r,b).Paths.All(x=>!x.First.Vertical),"实况缺失价签时不把纵向灰线当通路");
        var edited=SarkazMemory.Copy(b);edited.auto=false;edited.MindMap!.Captured=true;
        edited.nodes[6].manual=true;
        Check(SarkazRoute.Find(r,edited,destination:0).Best==null,"校对右栏图标不能解锁没有价签的上移");
        edited.MindMap.CheckedPrices.Add(0);
        var exact=SarkazRoute.Find(r,edited,destination:0);
        Check(exact.Best?.First.Vertical==true&&exact.Summary(edited).Contains("至少 3 缕")&&
              SarkazRoute.Find(r,edited,destination:2).Best==null,"确认上移仅放行对应价签，显示最低构想，不能顺便放行下移");
        edited.MindMap.ManualMeter=true;
        Check(!exact.Summary(edited).Contains("按识图")&&SarkazMemory.Copy(edited).Valid(),"只认本次核实的余额");
        edited.MindMap.CheckedPrices.Add(4);
        Check(!edited.Valid(),"拒收跨列价签确认");
        edited.MindMap.CheckedPrices.Remove(4);edited.MindMap.Meter=new(null,25,28);
        Check(SarkazRoute.Find(r,edited,destination:0).Best==null,"已见价签、未知构想仍不建议付费路线");
        b.MindMap.Prices.Add(0);b.MindMap.Visited.Add(4);b.MindMap.Unclear.Add(5);
        Check(SarkazRoute.Find(r,b).Paths.All(x=>x.First.Index==0)&&SarkazRoute.Find(r,b).Best!=null,"只剩一个核实的上移出口");
        b.MindMap.Unclear.Add(0);
        Check(SarkazRoute.Find(r,b).Best==null,"未确认节点不参与收益决策");
        b=StorySample();r.Sarkaz!.Third=true;r.Bag.Add(new("先知长角","收藏品"));r.Bag.Add(new("随身画笔","收藏品"));
        var wp=SarkazRoute.Find(r,b).Paths.First(x=>x.First.Action==SarkazAction.Truth&&x.First.Vertical);
        Check(wp.First.Payment.Outlay==6&&wp.End==new Mind(1,62,54)&&wp.Steps.Length==1,"长角改命运、纵移与事件共 6 缕，进断章后重读");
        r.Sarkaz.Reserve=2;
        Check(!SarkazRoute.Find(r,b).Paths.Any(x=>x.First.Vertical&&x.First.Action==SarkazAction.Truth),"预留构想限制也作用于事件");
        b.MindMap!.Refreshes.Clear();r.Sarkaz.Reserve=0;
        Check(!SarkazRoute.Find(r,b).Paths.Any(x=>x.First.Roll!=null),"没有刷新剩余次数记录就不规划改图");
        b.edges.Add(new[]{0,2});
        Check(!b.Valid()&&SarkazRoute.Find(r,b).Best==null,"拒绝跨过一格的纵线");
        Check(!SarkazForecast.Allowed(1,1).Intersect(new[]{1,4,6,9}).Any()&&SarkazForecast.Roll(World(Setup(15)),1,false)==null,"第一层结果范围与跨难度隔离");
        var planRun=Setup(18,4);var grid=StorySample();planRun.Sarkaz!.BandId="rogue_4_band_24";
        Check(Enumerable.Range(1,9).All(z=>Enumerable.Range(1,11).All(k=>!SarkazForecast.Allowed(z,k).Contains(5))),
              "常规刷新不给行商分配概率，点刺另计");
        planRun.Sarkaz.Era="金融年代 · 鼎盛期";
        planRun.Bag.Add(new("巴别塔誓言","收藏品"));
        Check(World(planRun).DeployExtra==8,"金融年代鼎盛与誓言费用相加，混乱另计");
        planRun.Sarkaz.Priority="诡意行商";
        var e1=World(planRun);
        Check(SarkazRefresh.Trade(e1,4,e1.Refresh(4,0,true),null).StartsWith("常规刷新")&&
              SarkazRefresh.Trade(e1,5,e1.Refresh(5,0,true),null).Contains("保留"),"已经有店时保留，普通刷新不赌店");
        planRun.Sarkaz.Priority="";
        var stamp=grid.Signature();
        var quote=SarkazRefresh.Quote(planRun,grid,0);
        Check(quote is {Feasible:true,Needed:4,Ready:{Ideas:6,Weight:71},End:{Ideas:3,Weight:62}}&&
              grid.Signature()==stamp&&planRun.Sarkaz.History.Count==0,"刷新与纵移先后扣除，报价不改图、不记样本");
        grid.MindMap!.Meter=new(3,74,54);
        Check(SarkazRefresh.Quote(planRun,grid,0) is {Feasible:false,Needed:4},"只够竖走时阻止先刷再走");
        planRun.Sarkaz.BandId="rogue_4_band_18";
        Check(SarkazRefresh.Quote(planRun,grid,0) is {Feasible:true,Needed:3,End:{Ideas:0}},"蓝图免首刷仍收纵移费");
        grid.MindMap.Refreshes[0]=1;
        Check(SarkazRefresh.Quote(planRun,grid,0)?.Feasible==false,"蓝图第二刷付费");
        grid.MindMap.Refreshes[0]=0;
        planRun.Sarkaz.BandId="rogue_4_band_27";
        Check(SarkazRefresh.Quote(planRun,grid,0) is {Feasible:true,Needed:3,End:{Ideas:1}},"点刺报价只在进店后返还");
        grid.MindMap.Onscreen=new(){1,2};
        Check(SarkazRefresh.Quote(planRun,grid,0)?.Feasible==false,"拼接地图外的格子不直接报价");
        grid.MindMap.Onscreen=null;
        planRun.Sarkaz.BandId="rogue_4_band_24";planRun.Sarkaz.Third=true;
        planRun.Bag.Add(new("先知长角","收藏品"));
        grid.MindMap.Meter=new(6,59,35);
        Check(SarkazRefresh.Quote(planRun,grid,0) is {Feasible:true,Needed:6,End:{Ideas:0,Weight:41}},
              "阻滞时可以先付刷新和通路再判断，真相另收两缕");
        grid.MindMap.Meter=new(6,65,35);
        Check(SarkazRefresh.Quote(planRun,grid,0)?.Feasible==false,"不能把进真相后的两缕算进解阻滞");
        grid.MindMap.Meter=new(6,59,35);planRun.Sarkaz.Reserve=1;
        Check(SarkazRefresh.Quote(planRun,grid,0)?.Feasible==false,"预留覆盖刷新、纵移和真相");
        var cheap=Setup(18,4);
        var fork=StorySample();fork.edges=new(){new[]{1,5},new[]{4,5},new[]{4,7},new[]{5,8},new[]{7,8},new[]{7,10},new[]{8,10}};
        var noPriority=SarkazRoute.Find(cheap,fork,12,10).Best;
        cheap.Sarkaz!.Priority="失与得";
        var shortRoute=SarkazRoute.Find(cheap,fork,12,10,true).Best;
        var detour=SarkazRoute.Find(cheap,fork,12,10).Best;
        Check(noPriority?.Toll==0&&shortRoute!=null&&detour!=null&&shortRoute.Toll==0&&detour.Toll>0&&shortRoute.First.Index==detour.First.Index,
              "第一步相同仍可以比较后段绕路和更省构想的分支");
        // BV1fVikBgEJm p5: after the refresh and two inspirations, the
        // observed sequence is up, right to the shop, then down. Stop
        // projecting rewards at the store; no expected loot is in the test.
        Check(EndCaution(new(){Life=1,Shields=4}).Contains("承受不了")&&
              EndCaution(new(){Life=1,Shields=5}).Contains("余 1")&&
              EndCaution(new(){Life=1}).Contains("核对"),"护盾与生命分开计算，未知护盾不推算耐久");
        Check(SL.Overlap(new(){"阿米娅","梅"},new[]{"医疗阿米娅","梅"})==1&&SL.Coverage(2,2)>SL.Coverage(4,12),
              "录像对照优先同形态和能凑齐的队伍");
        var roadRun=Setup(18,4);
        roadRun.Sarkaz!.BandId="rogue_4_band_24";
        var road=new Board{ok=true,auto=true,floor=4,template="sarkaz",
            MindMap=new(){Meter=new(6,53,45),Prices=new(){0}},
            nodes=new(){new(){col=0,row=1,type="紧急作战",x=.2,y=.3},
                new(){col=0,row=3,type="作战",x=.2,y=.5,current=true},
                new(){col=1,row=0,type="诡意行商",x=.6,y=.2},
                new(){col=1,row=2,type="得偿所愿",x=.6,y=.4}},
            edges=new(){new[]{0,1},new[]{0,2},new[]{2,3}}};
        road.nodes[0].type=SarkazData.Name(2);road.nodes[1].type=SarkazData.Name(1);
        var pinned=SarkazRoute.Find(roadRun,road,destination:3).Best;
        Check(pinned is {Toll:6,Outlay:6,Refund:0}&&pinned.Required(0)==6&&
              pinned.Steps.Select(x=>x.Index).SequenceEqual(new[]{0,2,3})&&
              pinned.Steps.Select(x=>x.Payment.After.Ideas).SequenceEqual(new int?[]{3,3,0})&&
              pinned.First.Payment.Arrival==new Mind(3,44,45)&&pinned.End==new Mind(0,35,45),
              "美愿 P5 上移、进店、下移两次分别结算 3 缕，未借战利品");
        road.MindMap.Meter=new(5,53,45);
        Check(SarkazRoute.Find(roadRun,road,destination:3).Best==null&&SarkazRoute.Find(roadRun,road,destination:2).Best!=null,
              "5 缕能到店，不能把途中节点当作已抵达所选格");
        roadRun.Sarkaz.BandId="rogue_4_band_27";
        var visit=SarkazRoute.Find(roadRun,road,destination:3).Best;
        Check(visit is {Toll:6,Refund:1}&&visit.Required(0)==5&&visit.Required(2)==7&&visit.End.Ideas==0,
              "最高点刺返还只能支付后段，分开显示总支出与最低起始余额");
        road.MindMap.Meter=new(2,53,45);
        Check(SarkazRoute.Find(roadRun,road,destination:2).Best==null,"不能预支进店返还");
        road.MindMap.Meter=new(6,53,45);roadRun.Sarkaz.BandId="rogue_4_band_24";
        road.edges.Add(new[]{1,3});
        var twoWays=SarkazRoute.Find(roadRun,road,destination:3).Paths;
        Check(twoWays.Length==2&&twoWays.All(v=>v.Steps.Last().Index==3)&&twoWays.Any(v=>v.Outlay==0)&&twoWays.Any(v=>v.Toll==6),
              "点同一格可比较直走和两次纵移，路线停在所选节点");
        road.MindMap.Visited.Add(3);
        Check(SarkazRoute.Find(roadRun,road,destination:3).Best==null,"点选不能绕过已走标记");
        var films=SL.Films.Value;
        Check(films.videos.Length==films.pages&&films.videos.Select(x=>x.cid).Distinct().Count()==films.pages,"每个录像 CID 只有一份");
        Check(films.videos.SelectMany(x=>x.fights).All(f=>f.squadAt>=f.from&&f.squadAt<=f.to&&f.roster.Length>0),"实战编队在对应时间窗内");
        Check(SL.Counts.Value.Values.SelectMany(x=>x.Taken.Concat(x.Advanced).Concat(x.Fought)).All(x=>x.Video.pool=="年度开发"),"排除比赛、断章专项和留出录像的抓位计数");
        var final6=films.videos.Single(v=>v.key=="replays09-32");
        Check(films.complete&&films.pages==172&&films.submissions==148&&films.frames==3002215&&
            final6.eventScore==3940&&final6.gameScore==2055&&films.videos.Single(v=>v.key=="replays09-18").eventScore==5081.7m&&
            films.videos.Single(v=>v.key=="replays09-30").eventScore==null,"合并年度与两届比赛。游戏分、赛事小数分与冲突分数分开");
        Check(films.videos.SelectMany(v=>v.fights).All(g=>Catalog.Stages.Any(s=>
            NormalizeStage(s.name)==NormalizeStage(g.stage)&&(g.variant==""||g.variant==s.kind)))&&
            films.videos.Single(v=>v.key=="replays09-20").fights.Any(g=>g.stage=="玩具的报复"&&g.variant=="特殊")&&
            films.videos.Single(v=>v.key=="replays09-29").fights.Any(g=>g.stage=="卫士不语功"&&g.variant=="首领"),
            "逐段复盘可用名称与版本定位，包括特殊和首领");
        Check(films.videos.Single(v=>v.key=="research09-106").fights.Any(g=>g.stage=="神圣的渴求"&&g.Interrupted)&&
              films.videos.Single(v=>v.key=="research09-113").fights.Any(g=>g.stage=="计划耕种"&&g.Interrupted),
              "剔除主动放弃后转入断章或留在断章的战斗");
        var interrupted=films.videos.SelectMany(x=>x.fights.Where(g=>g.Interrupted).Select(g=>(x.key,g.stage,g.outcome,g.squadAt))).ToArray();
        Check(interrupted.Any(g=>g.key=="replays09-10"&&g.stage=="争议频发"&&g.outcome=="主动放弃")&&
              interrupted.Any(g=>g.key=="cup09-7"&&g.outcome=="耐久归零")&&
              interrupted.Any(g=>g.key=="cup09-4"&&g.stage=="建制")&&
              !SL.Counts.Value.Values.SelectMany(x=>x.Fought).Any(s=>interrupted.Any(g=>g.key==s.Video.key&&s.Time==g.squadAt)),
              "逐场排除主动放弃和中断，赛局最终得分不改变这一场的结果");
        Check(SL.Clips.Value.Length==80&&SL.Clips.Value.All(x=>x.points.Length>0),"80 段影语集逐条观察点");
        Check(StoryOpening.Units.Value.Count==453&&BG.Actors.Values.All(a=>
            StoryOpening.Units.Value.TryGetValue(a.name,out var x)&&x.dp.Length>0&&x.dp.All(v=>v>=0)),
            "核对 453 个干员和形态的首部署基础费用");
        var starter=Setup(18,5);starter.Roster.AddRange(new[]{"冬时","寻澜","梅","安赛尔","古米","麒麟R夜刀","凯尔希"});
        foreach(string n in starter.Roster)starter.Elite[n]=1;
        var examplePlan=SC.Match(starter,StageById("ro4_b_5"));
        var open=StoryOpening.Assess(starter,examplePlan)!;
        Check(open is {Starting:10,Limit:5,First:{Low:7,High:9}}&&open.First.Pick.Person.name=="冬时"&&
            open.Rows.Single(z=>z.Pick.Person.name=="凯尔希").Slots==2,
            "基础上限和 N10 以后少一位，冬时和凯尔希的费用与占位");
        starter.Sarkaz!.EmergencyChannel=true;starter.Sarkaz.Era="拥挤年代 · 鼎盛期";
        starter.Bag.Add(new("神音海螺-α","收藏品"));starter.Bag.Add(new("人偶之家","收藏品"));
        starter.Bag.Add(new("巴别塔誓言","收藏品"));starter.Bag.Add(new("钝爪-突破","收藏品"));
        open=StoryOpening.Assess(starter,examplePlan,"启蒙",2)!;
        Check(open is {Starting:20,Limit:5,Addition:6,First:{Low:11,High:13}}&&open.Core.Sum(x=>x.Slots)<=5,
            "应急管道、藏品、拥挤年代、启蒙与混乱分开算");
        starter.Bag.Add(new("原始痕迹","收藏品"));
        open=StoryOpening.Assess(starter,examplePlan,"未使用",1,5,2)!;
        Check(open is {Starting:5,Limit:2,Addition:-3,First:{Low:2,High:4}}&&open.Core.Sum(x=>x.Slots)<=2&&open.Gap.Length>0,
            "手填开场费和实战位优先，未用灵感才减六");
        Check(StoryOpening.Assess(starter,examplePlan,"内战",1)?.Addition==0&&
              StoryOpening.Assess(starter,examplePlan,"佣兵",1)?.Addition==1&&
              StoryOpening.Assess(starter,examplePlan,"其他",1)?.Addition==3,
              "最后灵感只保留一枚，不能叠加痕迹");
        Check(StoryOpening.Assess(starter,SC.Match(starter,StageById("ro4_duel_b")))==null,
              "轻舟宣告与常规关卡的首部署估算分开");
        var formTest=Setup();
        formTest.Team.Add("阿米娅");formTest.Roster.AddRange(new[]{"梅","阿米娅"});
        formTest.Elite["阿米娅"]=2;
        var cfgForms=formTest.Sarkaz!;
        cfgForms.Bearers.Add("阿米娅");cfgForms.Away.Add("阿米娅");
        var avatarEnv=new SarkazEffects(formTest,formTest.Floor);
        string AvatarStamp()=>SarkazBearers.Stamp(avatarEnv,SarkazBearers.Members(formTest,avatarEnv));
        cfgForms.ConfirmedBearers=AvatarStamp();
        Check(SetCoachForm(formTest,"医疗阿米娅")&&formTest.Team.Single()=="医疗阿米娅"&&
              !formTest.Elite.ContainsKey("阿米娅")&&BG.Rank(formTest,"医疗阿米娅")==2&&
              cfgForms.Bearers.Single()=="医疗阿米娅"&&cfgForms.ConfirmedBearers!=""&&
              AvatarStamp()==cfgForms.ConfirmedBearers&&!SC.Ready(formTest,false).Contains("医疗阿米娅"),
              "转为医疗后保留练度、分担、暂离和编队，不多算一个人");
        Check(SetCoachForm(formTest,"近卫阿米娅")&&!SetCoachForm(formTest,"梅")&&!SetCoachForm(formTest,"近卫阿米娅")&&
              BG.Rank(formTest,"近卫阿米娅")==2&&BG.Members(formTest).Length==2,
              "近卫只切换一次，普通干员不能作为形态");
        formTest.Done=true;
        Check(!SetCoachForm(formTest,"阿米娅"),"历史编队不切换形态");
        formTest.Done=false;CoachDrop(formTest,"近卫阿米娅");
        Check(cfgForms.Away.Count==0&&cfgForms.Bearers.Count==0&&cfgForms.ConfirmedBearers==""&&
              formTest.Team.Count==0&&formTest.Elite.Count==0&&BG.Members(formTest).Single()=="梅",
              "移除已招干员同时清理暂离、分担和练度");
        Check(RosterReader.AmiyaForm(Array.Empty<byte>(),0,0,0,.9)=="阿米娅"&&
              RosterReader.AmiyaForm(new byte[500*150],500,277,121,1)=="阿米娅","姓名以外的图像未知时不猜特殊职业");
        starter.Sarkaz.Away.Add("冬时");
        var filtered=StoryOpening.Assess(starter,SC.Match(starter,examplePlan.Target),"其他",1)!;
        Check(filtered.Rows.All(x=>x.Pick.Person.name!="冬时")&&filtered.First?.Pick.Person.name=="寻澜",
              "先行一步导致起手人选改变");
        var limitProof=LimitStamp(starter,examplePlan.Target);
        starter.Sarkaz.Era="";
        Check(limitProof!=LimitStamp(starter,examplePlan.Target)&&limitProof!=LimitStamp(starter,StageById("ro4_b_6")),
              "换关或年代变化后不沿用手填的部署上限");
        var duel=StageById("ro4_duel_b");r=Setup();
        r.Roster.Add("仇白");r.Elite["仇白"]=1;
        var solo=SC.Match(r,duel);
        Check(solo.Picks.Single().Slot==1&&solo.Missing.Contains("第二名对空"),"轻舟共渡单人不许重复算两个技能");
        r.Roster.AddRange(new[]{"梅","玛恩纳","古米","迷迭香"});
        foreach(var name in r.Roster)r.Elite[name]=2;
        var pair=SC.Match(r,duel);
        var bond=Setup();bond.Roster.AddRange(new[]{"仇白","玛恩纳"});
        bond.Elite["仇白"]=1;bond.Elite["玛恩纳"]=2;
        Check(BoatPlan(SC.Match(bond,duel)).Contains("留羽")&&
            !BoatPlan(SC.Match(bond,duel,true)).Contains("留羽"),"双人打法按本局已招或出战名单分别判断");
        var duo=Setup();duo.Roster.AddRange(new[]{"银灰","医疗阿米娅"});
        duo.Elite["银灰"]=2;duo.Elite["医疗阿米娅"]=2;
        var silverPlan=SC.Match(duo,duel);
        Check(silverPlan.Picks.Length==2&&silverPlan.Picks.All(SC.AirLead)&&
            silverPlan.Picks.Single(v=>v.Person.name=="医疗阿米娅").Slot==1&&BoatPlan(silverPlan).Contains("真银斩"),
            "轻舟共渡 · 两人都可常态对空，真银斩与医疗阿米娅一技能互补");
        duo.Elite["银灰"]=1;
        Check(!BoatPlan(SC.Match(duo,duel)).Contains("真银斩"),"银灰未精二时不提示真银斩");
        var battleRun=Setup(18,4);
        var choice=StorySample();
        choice.edges=new(){new[]{1,3},new[]{1,6}};
        choice.MindMap!.Meter=new(6,57,48);
        var exactMove=SarkazTravel.Check(World(battleRun),choice.MindMap.Meter,5,2,true);
        Check(exactMove.After==new Mind(3,48,48)&&!exactMove.Confusion,"伊颜轩确认建制，纵移三缕只扣一次，57 降到 48 清晰");
        var festival=Setup();
        festival.Bag.Add(new("美愿时代的留恋","收藏品"));
        var env21=World(festival);
        var path21=SarkazTravel.Check(env21,new(10,68,55),5,3,true);
        var deal21=SarkazTravel.Check(env21,new(10,68,55),5,3,true,SarkazAction.Supplies);
        Check(path21.After==new Mind(7,59,55)&&deal21.Arrival==path21.After&&deal21.Toll==3&&deal21.Event==3&&
            deal21.Life==4&&deal21.After==new Mind(4,50,55)&&deal21.After.Status=="清晰",
            "E某人QAQ · 先纵移，进格混乱后另花3缕换三件，事件不会再算一步或退还生命");
        var move21=new SarkazMove(0,3,true,SarkazAction.Visit,null,path21,0,"");
        Check(SarkazTravel.SuppliesNote(env21,move21)?.Contains("还够付一次")==true&&
            SarkazTravel.SuppliesNote(World(Setup()),move21)==null&&
            SarkazTravel.Check(env21,new(7,75,42),1,10,false,SarkazAction.Supplies).Blocked&&
            SarkazTravel.Check(env21,new(7,75,59),1,10,false,SarkazAction.Supplies).After==new Mind(4,66,59),
            "只有美愿才提示交易，交易不能垫付进格前的减负，换分担后才能进格");
        festival.Sarkaz!.Reserve=2;
        Check(SarkazTravel.SuppliesNote(env21,move21)?.Contains("还差 1 缕")==true&&
            SarkazTravel.Check(env21,new(5,41,55),5,10,true,SarkazAction.Supplies).Missing==1&&
            SarkazTravel.Check(env21,new(6,41,55),5,10,true,SarkazAction.Supplies).Blocked&&
            !SarkazTravel.Check(env21,new(6,41,55),5,10,true).Blocked,"全拿预算单列，不影响只拿一件");
        festival.Sarkaz.Reserve=0;
        var verify21=new SarkazMemory();
        var screen21=StorySample();screen21.floor=5;screen21.auto=true;
        screen21.MindMap!.Meter=new(4,48,55);screen21.MindMap.Selected=6;
        verify21.Observe(screen21,festival,6688000);verify21.Observe(screen21,festival,6688500);
        verify21.Prompt("open",festival,6691000);verify21.Prompt("open",festival,6698500);
        var repeat21=SarkazTravel.Check(env21,screen21.MindMap.Meter,1,2,true);
        var after21=SarkazMemory.Copy(screen21);after21.MindMap!.Meter=new(1,44,58);
        verify21.Observe(after21,festival,6933000);var stable21=verify21.Observe(after21,festival,6933500);
        Check(screen21.MindMap.Meter.Ideas==4&&repeat21.After==new Mind(1,39,55)&&repeat21.Event==0&&
            stable21.Observation==null&&stable21.Map?.MindMap?.Meter==new Mind(1,44,58)&&festival.Sarkaz.History.Count==0,
            "两次纵移弹窗不改资产，不算刷新，入场余1缕，战后按新负荷与临界点重读");
        choice.MindMap.Meter=new(6,36,48);
        battleRun.Take(choice);battleRun.Sarkaz!.Shields=1;
        battleRun.Roster.AddRange(new[]{"古米","砾","圣聆初雪","乌尔比安","寻澜"});
        foreach(var op in battleRun.Roster)battleRun.Elite[op]=2;
        battleRun.Sarkaz.Away.Add("寻澜");
        var guardPlan=StoryEncounter.Assess(SC.Match(battleRun,StageById("ro4_e_4_6")));
        var holders=new[]{guardPlan.Guard,guardPlan.Sweep,guardPlan.Spare};
        Check(holders.All(v=>v!=null&&v.Person.name!="寻澜")&&holders.Select(v=>v!.Person.name).Distinct().Count()==3,"假想对冲分开守门、清线和补位，暂离者不在名单");
        var normalGuard=StoryEncounter.Assess(SC.Match(battleRun,StageById("ro4_n_4_6")));
        Check(new[]{guardPlan,normalGuard}.All(g=>g.Advice(null).penalty==0&&g.Advice(3).penalty>0&&
            g.Advice(12).penalty>0&&g.Advice(13).penalty==0&&g.Duties.Split('\n').Length==3),
            "普通也有消耗12点耐久的对照，未知护盾不按零算，三名干员分别列出");
        var beforeTag=choice.Signature();
        var direct=SarkazRoute.Find(battleRun,choice,1,6).Best!;
        choice.MindMap.ConfirmedBattles[6]="ro4_e_4_6";
        Check(choice.Valid()&&choice.Signature()!=beforeTag&&SarkazMemory.Copy(choice).Signature()==choice.Signature(),"关名只绑定到本图，经复制保留");
        var marked=SarkazRoute.Find(battleRun,choice,1,6).Best!;
        Check(marked.First.Payment==direct.First.Payment&&marked.Value<direct.Value&&marked.First.Caption(choice).Contains("假想对冲")&&
            marked.First.Reason.Contains("耐久 6"),"手动核对后，稳健路线纳入风险，不改变费用或封路");
        battleRun.Sarkaz.Shields=8;
        Check(SarkazRoute.Find(battleRun,choice,1,6).Best!.Value==direct.Value,"补登记护盾后不再触发 12 点压力提示");
        choice.MindMap.ConfirmedBattles[6]="ro4_n_4_6";
        Check(!choice.Valid()&&SarkazRoute.Find(battleRun,choice).Best==null,"普通关名不能绑到紧急节点");
        choice.MindMap.ConfirmedBattles[6]="ro4_e_4_6";
        DropStoryNode(choice,choice.MindMap,3);
        Check(choice.Valid()&&StoryEncounter.At(choice,5)?.name=="假想对冲"&&StoryEncounter.At(StorySample(),5)==null,"删格重排和全新读图不串关名");
        DropStoryNode(choice,choice.MindMap,5);
        Check(choice.Valid()&&choice.MindMap.ConfirmedBattles.Count==0,"删除绑定格时移除关名");
        var normalRoyal=StageById("ro4_b_5");
        var flowerRoyal=StageById("ro4_b_5_c");
        var harderRoyal=StageById("ro4_b_5_d");
        Check(!RoyalWave(normalRoyal,"清晰").Contains("死士")&&!RoyalWave(normalRoyal,"").Contains("莲座")&&
            RoyalWave(flowerRoyal,"混乱").Contains("7 名")&&RoyalWave(flowerRoyal,"").Contains("莲座")&&
            RoyalWave(harderRoyal,"清晰").Contains("24 个")&&RoyalWave(harderRoyal,"混乱").Contains("11 名")&&
            !RoyalWave(harderRoyal,"混乱").Contains("24 个"),"朝谒变体按清晰和混乱分别提示退场增援");
        Check(AfterCounter(normalRoyal,"混乱",6).Contains("不足")&&!AfterCounter(normalRoyal,"混乱",7).Contains("不足")&&
              AfterCounter(normalRoyal,"清晰",1).Contains("67/67")&&!AfterCounter(normalRoyal,"清晰",1).Contains("混乱")&&AfterCounter(flowerRoyal,"混乱",1)==""&&AfterCounter(harderRoyal,"混乱",1)=="",
              "普通朝谒清晰与混乱分别提醒守门，不跨莲座与魂灵");
        var gates=Setup();var gateStage=StageById("ro4_duel_2");
        gates.Roster.AddRange(new[]{"艾拉","麒麟R夜刀"});gates.Elite["艾拉"]=2;gates.Elite["麒麟R夜刀"]=1;
        var actorPair=SC.Match(gates,gateStage);
        Check(GatePair(actorPair).Contains("右上"),"善恶同道 · 宣告二人且技能可用时给出两次落点");
        gates.Elite["艾拉"]=1;
        Check(GatePair(SC.Match(gates,gateStage))=="","未精二时不套用艾拉三技能的打法");
        gates.Elite["艾拉"]=2;gates.Sarkaz!.Away.Add("麒麟R夜刀");
        Check(GatePair(SC.Match(gates,gateStage))=="","暂离不提示夜刀回补");
        var royalText=RoyalPlan(SC.Match(r,flowerRoyal),2);
        Check(royalText.Contains("登记耐久 2")&&royalText.Contains("对空")&&
              r.Roster.All(n=>royalText.Split(n).Length<=2),"低耐久先守门，清线、补位和对空不重复派同一个人");
        Check(pair.Picks.Length==2&&pair.Picks.All(x=>x.Roles.Contains("对空")&&x.Person.name!="迷迭香"),"轻舟只推荐本局两名有效对空");
        r.Team.Add("古米");var small=SC.Match(r,duel,true);
        Check(small.Picks.Length==0&&SC.Rank(r,small,"",null).Length==0,"上场限定下不借未入队干员");
        var du=Setup();du.Roster.AddRange(new[]{"麒麟R夜刀","砾","梅","圣聆初雪"});
        foreach(var n in du.Roster)du.Elite[n]=2;
        var blood=SC.Match(du,StageById("ro4_duel_1"));
        Check(blood.Picks.Single() is {Person:{name:"麒麟R夜刀"},Slot:2},"以血还血只宣告一人，用夜刀二技能近身切入");
        Check(SC.Match(du,StageById("ro4_duel_2")).Picks.Length==2&&SC.Match(du,StageById("ro4_duel_3")).Picks.Length==2,"两类双人狭路不报整队");
        du.Sarkaz!.Away.Add("麒麟R夜刀");
        var departed=SC.Match(du,duel);
        Check(departed.Picks.Length==1&&departed.Picks.Single().Person.name=="梅"&&
              SarkazBearers.Members(du,World(du)).Any(t=>t.Name=="麒麟R夜刀")&&
              SC.Rank(du,departed,"",new[]{new BG.Ticket("麒麟R夜刀",Price:0)}).Length==0,"先行一步暂离不能上场，仍可分担");
        du.Sarkaz.Away.Clear();
        Check(SC.Match(du,duel).Picks.Length==2&&SC.Match(du,duel).Picks.Any(SC.AirLead),"归队恢复轻舟第二人");
        Check(SC.Options(BG.Actors["圣聆初雪"],1).All(v=>v.Slot!=3)&&SC.Options(BG.Actors["医疗阿米娅"],2).Any(v=>v.Roles.Contains("续航")),"按形态和精英阶段展开技能");
        var oars=Setup();
        oars.Roster.AddRange(new[]{"麒麟R夜刀","缄默德克萨斯"});
        foreach(var n in oars.Roster)oars.Elite[n]=2;
        var limited=SC.Match(oars,duel);
        var ticketBoat=SC.Rank(oars,limited,"",new[]{new BG.Ticket("梅",Price:0)}).Single();
        Check(limited.Picks.Length==2&&limited.Missing.Contains("常态对空")&&
              ticketBoat.Adds.Contains("常态对空")&&ticketBoat.Pairing.Contains("换下")&&
              !ticketBoat.Adds.Contains("第二名对空"),"轻舟两位临时对空已有时只替换一位，不虚构第三人的收益");
        Check(SC.Confirm(oars,ticketBoat)&&SC.Match(oars,duel).Picks.Any(p=>p.Person.name=="梅"),"换入常态对空位");
        var fair=Setup();fair.Roster.AddRange(new[]{"维什戴尔","酒神"});
        foreach(var n in fair.Roster)fair.Elite[n]=2;
        var show=SC.Match(fair,duel);
        Check(show.Picks.Length==2&&show.Picks.Single(SC.AirLead).Person.name=="酒神"&&
              show.Picks.Single(p=>p.Person.name=="维什戴尔").Slot==3,"轻舟酒神配维什戴尔，三技能与常态对空分开");
        fair.Elite["维什戴尔"]=1;
        Check(SC.Match(fair,duel).Picks.Length==1,"维什戴尔未精二不预支爆裂黎明");
        Check(films.videos.SelectMany(v=>v.fights).All(f=>f.stage switch{
            "轻舟共渡" or "善恶同道" or "石心双子"=>f.roster.Length<=2,"以血还血"=>f.roster.Length==1,_=>true}),
            "狭路只保留实际宣告干员");
        r=Setup();r.HudStats["希望"]="3/25";
        var ticket=new[]{new BG.Ticket("伊内丝",Price:4),new BG.Ticket("梅",Price:0)};
        var title=StageById("ro4_b_5");var choices=SC.Rank(r,SC.Match(r,title),"",ticket);
        Check(choices.Length==2&&choices[0].Actor.name=="梅"&&!SC.Confirm(r,choices[1])&&SC.Confirm(r,choices[0])&&!SC.Confirm(r,choices[0]),"只用当前券、余额不足不抓，免费首招防重");
        var ups=SC.Rank(r,SC.Match(r,title),"",new[]{new BG.Ticket("梅",Price:1)});
        Check(ups.Length==1&&ups[0].Promote&&SC.Confirm(r,ups[0])&&r.Roster.Count==1&&r.Elite["梅"]==2&&!r.HudStats.ContainsKey("希望"),"进阶不重复招募，付费后须更新希望");
        var count=SC.Rank(Setup(),SC.Match(Setup(),title),"",null).Length;
        Check(count>200,"全职业候选库读取成功");
        if(args.Length>0){
            var docs=new Dictionary<(int,double),Board>();
            foreach(var path in Directory.GetFiles(args[0],"*.json")){
                int id=int.Parse(Path.GetFileNameWithoutExtension(path).Split('-').Last());
                using var file=JsonDocument.Parse(File.ReadAllText(path));
                foreach(var sample in file.RootElement.GetProperty("readings").EnumerateArray())
                    docs[(id,sample[0].GetDouble())]=sample[1].Deserialize<Board>()!;
            }
            Board Load(int n,double t)=>SarkazMemory.Copy(docs[(n,t)]);
            Check(docs.Values.Where(x=>x.ok).All(x=>x.Valid()),"真实地图读数通过 WPF 数据结构验证");
            r=Setup();var mem=new SarkazMemory();
            SarkazFrame Observe(int n,double time)=>mem.Observe(Load(n,time),r,(long)(time*1000));
            Check(Observe(31,4813.5).Map==null&&Observe(31,4814).Map is {nodes:{Count:7},edges:{Count:8}},"连续两帧稳定后接收地图");
            Observe(31,4817);
            var pan=Observe(31,4818).Map!;
            Check(pan.Valid()&&pan.nodes.Count>=11&&pan.edges.Count>=13,"移动视野，保持至少 11 格和 13 条边");
            var c4=Load(4,2201);
            Check(c4.nodes.Count==4&&c4.MindMap!.Prices.Count==2,"遮挡下识别两侧纵移价签");
            r=Setup(18,4);r.Sarkaz!.Third=true;r.Bag.Add(new("随身画笔","收藏品"));r.Bag.Add(new("先知长角","收藏品"));
            var c=Load(4,2813);c.MindMap!.Refreshes[2]=0;
            var path4=SarkazRoute.Find(r,c).Paths.Single(x=>x.First is {Action:SarkazAction.Truth,Index:2});
            Check(path4.End==new Mind(1,62,54),"实况向上改命运并支付入章费用");
            r=Setup();r.Bag.Add(new("先知长角","收藏品"));mem.Reset();
            Observe(5,3837);Observe(5,3837.5);mem.Prompt("paid",r,3838000);
            Check(Observe(5,3840.5).Observation==null&&Observe(5,3841).Observation==null,"取消刷新不写样本");
            Observe(5,3842);Observe(5,3842.5);mem.Prompt("paid",r,3843000);
            Observe(5,3844);var hit=Observe(5,3844.5);
            Check(hit.Observation is {Before:9,After:13,Rule:"先知长角"}&&hit.Map?.MindMap?.Truths.Contains(2)==true&&
                Observe(5,3845).Observation==null,"先知长角支付和揭示连续确认且只记一次");
            r=Setup(18,3);mem.Reset();Observe(6,1023);Observe(6,1023.5);
            mem.Prompt("paid",r,1024000);Observe(6,1025.5);
            var good=Observe(6,1026);
            Check(good.Observation is {Before:1,After:9,Rule:"普通"},"实拍作战改为安全角落，余额和负荷均落定");
            foreach(int fault in Enumerable.Range(0,6)){
                mem.Reset();Observe(6,1023);Observe(6,1023.5);mem.Prompt("paid",r,1024000);
                var post=Load(6,1026);var s=post.MindMap!;
                switch(fault){
                    case 0:s.Meter=s.Meter with{Weight=20};break;
                    case 1:s.Meter=s.Meter with{Ideas=4};break;
                    case 2:s.Changed=false;break;
                    case 3:post.nodes[0].manual=true;break;
                    case 4:post.nodes[0].type="失与得";break;
                    case 5:post.floor=4;break;
                }
                mem.Observe(post,r,1025500);
                if(mem.Observe(post,r,1026000).Observation!=null)throw new Exception("错误样本 "+fault);
            }
            Check(true,"费用、负荷、提示、手动改图、锚点和区域异常全部拒收");
            r=Setup(18,2);r.Sarkaz!.Era="奇观年代 · 鼎盛期";
            var up=SarkazRoute.Find(r,Load(7,1155)).Best;
            Check(up?.First.Vertical==true&&up.End==new Mind(3,41,28),"真实价签结合奇观鼎盛，付费解除阻滞");
            r=Setup(18,4);var scarce=SarkazRoute.Find(r,Load(8,4865)).Best;
            Check(scarce?.First.Vertical==true&&scarce.First.Payment.After==new Mind(10,109,73),"实拍等号边界能通行");
            if(films.complete){
                Check(SarkazForecast.Source is {grade:18,roll:{heldBV:>0},mask:{heldBV:>0}},"最终训练包存在独立留出稿");
                Check(good.Observation?.Forecast.Length==15,"写入揭示前预测向量");
            }
        }
        void SavePicture(UIElement v,string name,int width=1140,int height=732){
            System.Windows.Documents.TextElement.SetFontFamily(v,FontFamily);
            v.Measure(new Size(width,height));v.Arrange(new Rect(0,0,width,height));v.UpdateLayout();
            var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);image.Render(v);
            LocalVision.Save(image,Path.Combine(dir,name+".png"));
        }
        void Snap(string name,int w=1140,int h=732)=>SavePicture((FrameworkElement)Content,name,w,h);
        Check(Lessons.All(x=>films.videos.Any(v=>v.key==x.Key&&v.decisions.Any(z=>z.t==x.Sec&&z.before.Length==4&&z.after.Length==4))),"所有入门卡都能追溯到原片实测读数");
        Nav(0);Snap("start");
        storyLesson=1;Nav(0);Snap("start-small",950,580);storyLesson=0;
        SeedStory(db);
        for(int i=0;i<6;i++){StoryGo(false,i);Snap("tab-"+i);}
        Check(run.Map!=null&&run.Sarkaz!=null&&run.Bag.Count>=4&&StoryPlan().Picks.Length>0,"载入演示探索、队伍与藏品");
        storyCatalog=true;storyFilm=films.videos.First(t=>t.fights.Length>1).key;StoryGo(false,5);Snap("library");
        storySlot=9;StoryGo(false,0);Snap("journey",950,580);
        storySlot=4;StoryGo(false,0);Snap("node",950,580);storyEconomical=true;StoryGo(false,0);Snap("save",950,580);storyEconomical=false;storyEditing=true;Nav(0);Snap("edit");storyEditing=false;storySlot=-1;
        var tags=run.Map!.MindMap!.ConfirmedBattles;
        tags[6]="ro4_e_4_6";storySlot=6;StoryGo(false,0);Snap("crossing-node",950,580);
        tags.Clear();storySlot=-1;
        storyGoal="ro4_e_4_6";StoryGo(false,4);Snap("crossing",950,580);
        SavePicture((FrameworkElement)StoryCrossing(false,StoryPlan()),"crossing-plan",394,438);
        SavePicture((FrameworkElement)StoryCrossing(false,normalGuard.Plan),"crossing-normal",346,515);
        SavePicture((FrameworkElement)StoryBoat(silverPlan),"silver-boat",346,320);
        storyGoal=duel.id;StoryGo(false,4);Snap("boat",950,580);
        storyGoal="ro4_b_5_c";storyCase="replays09-14-11";StoryGo(false,4);Snap("royal",950,580);
        SavePicture((FrameworkElement)StoryRoyal(false,StoryPlan()),"royal-notes",406,510);
        SavePicture((FrameworkElement)StoryGate(actorPair),"gate",406,220);
        storyStatus=2;storyGoal=normalRoyal.id;
        SavePicture((FrameworkElement)StoryRoyal(false,StoryPlan()),"normal-royal",406,682);
        storyStatus=0;
        storyGoal="ro4_b_8";StoryGo(false,4);Snap("finale");
        storyOpen=true;storyStatus=2;storyBuff=4;StoryGo(false,4);Snap("opening",950,580);
        ClearOpening();
        StoryGo(false,3);Snap("draft-small",950,580);
        storyItem="绝望";storyOther="构想";
        for(int i=1;i<=5;i++){Nav(i);Snap("page-"+i);}
        storyTab=0;storyGoal="";previewHud=true;mode="";
        SavePicture(Hud(),"shortcuts",1600,900);mode="地图";SavePicture(Hud(),"hud",1600,900);mode="";previewHud=false;
        var previousId=run.Id;
        db.NewRun();ResetStory();Nav(0);
        Check(Story.History.Count==0&&run.Map==null&&run.Roster.Count==0&&run.Bag.Count==0&&storyGoal==""&&
              db.Recent().First(t=>t.Id==previousId).Map?.Valid()==true,"新局清空队伍与临时状态，旧地图仍可从 SQLite 读取");
        var entry=StorySample();entry.auto=true;
        var read=new Reading(entry,null,false,"",Array.Empty<Box>(),Array.Empty<Item>(),4,1280,720);
        ApplyStory(read,true,true);
        Check(storyHold&&run.Map is {observed:false,source:"截图导入"}&&Story.History.Count==0,"截图导入不写在线刷新样本");
        UseStage(normalRoyal,true);storyGoal=duel.id;storyCase="held";
        run.DeploymentLimit=6;Story.LimitAt=LimitStamp(run,normalRoyal);storyStartDp=32;storyStatus=2;
        ApplyStory(read,true,true);
        Check(run.StageId==""&&Story.LimitAt==""&&run.DeploymentLimit==0&&storyStartDp==null&&storyStatus==0&&
            StoryPlan().Target.id==duel.id&&storyCase=="held","同层同图回图解除上场限制，保留手选目标与录像");
        storyGoal="";storyCase="";UseStage(normalRoyal,true);ApplyStory(read,true,true);
        Check(run.StageId==""&&StoryPlan().Target.id=="ro4_b_4","回图后跟随本局，不沿用上一场朝谒");
        var wrong=SarkazMemory.Copy(entry);wrong.floor=5;
        ApplyStory(read with{Map=wrong},false,false);
        Check(run.Map?.floor==4,"校对时不被实时读数覆盖");
        run.Done=true;ApplyStory(read with{Map=wrong},true,true);
        Check(run.Map?.floor==4,"结算后不覆盖上一局");
        run.Done=false;
        CheckBalances(args.Length>1?args[1]:null,dir,Check,Snap,SavePicture);
        Check(true,"窗口分页、最小尺寸和悬浮面板已输出");
    }
    // Exercise the application's real WGC path against our own non-activated
    // test window. A frame can be piped in without saving a screenshot.
    internal async Task StoryWindowCheck(string root,string[] args){
        void Check(bool ok,string text){
            if(!ok)throw new InvalidDataException(text+"。"+status.Text);
            File.AppendAllText(Path.Combine(root,"sarkaz-window.txt"),"通过  "+text+Environment.NewLine);
        }
        if(args.Length<2)throw new ArgumentException("需要地图测试图和预期区域");
        int zone=int.Parse(args[1]);var prev=WL.GetForegroundWindow();
        BitmapSource Input(){
            if(args[0]!="-")return LocalVision.Load(args[0]);
            using var stdin=Console.OpenStandardInput();
            using var ms=new MemoryStream();
            stdin.CopyTo(ms);ms.Position=0;
            var image=BitmapFrame.Create(ms,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            image.Freeze();return image;
        }
        var surface=Input();
        var expected=zone<0?new Board():await StoryVision.Parse(surface);
        if(zone>0)Check(expected.Valid()&&expected.Here!=null&&expected.floor==zone&&expected.MindMap!.Meter.Complete,"输入帧定位，"+expected.message);
        ShowActivated=false;ShowInTaskbar=false;Opacity=0;WindowStartupLocation=WindowStartupLocation.Manual;
        Left=-6000;Top=-6000;Show();await Task.Delay(125);
        var spec=new HwndSourceParameters("潮迹 · 萨卡兹读图验证",1280,720){
            WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x08000080|0x80000,PositionX=-5000,PositionY=-5000,UsesPerPixelOpacity=true
        };
        using var fixture=new HwndSource(spec);
        fixture.CompositionTarget.RenderMode=RenderMode.SoftwareOnly;
        var img=TestSurface(surface);
        fixture.RootVisual=img;
        WL.SetWindowPos(fixture.Handle,new IntPtr(1),FixtureLeft,15,1280,720,0x50);
        img.UpdateLayout();await Task.Delay(340);
        RevealOnConnect=true;Bind(new WL.Target(fixture.Handle,(uint)Environment.ProcessId,"自建测试窗口"));
        Check(pendingHud&&!RevealOnConnect,"首次连接等待游戏回到前台");
        ArmHud(false);run.Difficulty=18;
        if(zone<0){
            int before=run.Roster.Count;
            string required=zone==-1?"编队":zone==-2?"招募列表":"";
            async Task<RosterReader.Result> Read(BitmapSource img,string type){
                var words=await LocalVision.Read(img);
                var shot=await RosterReader.ReadFrame(img,words,true);
                string report=type+" · "+shot.Source+" · "+string.Join(" ",shot.Names)+
                    $" · 姓名 {shot.Names.Length} · 编队数 {shot.Expected?.ToString()??"?"} · 名条 {shot.Strips?.ToString()??"?"}";
                File.AppendAllText(Path.Combine(root,"sarkaz-window.txt"),report+Environment.NewLine);
#if TIDE_ROSTER_DIAGNOSTICS
                File.AppendAllLines(Path.Combine(root,"ocr-trace.txt"),shot.Details);
#endif
                return shot;
            }
            var raw=await Read(surface,"输入");
            var grab=await(capture??=new GameCapture()).GrabAsync(fixture.Handle);
            Check(grab!=null,"后台读取自建窗口");
            var screen=await Read(grab!,"窗口");
            if(required!=""){
                Check(screen.Source==required&&screen.Names.Length>=2,"窗口名单有候选");
                AddReading(screen,true);
                Check(zone==-1?coachSquad.Length==screen.Names.Length&&coachOffers=="":
                    coachOffers!=""&&coachSquad.Length==0&&coachInbox.Count==0,"区分招募候选与出战名单");
            }else Check(!screen.Eligible,"非名单不自动入队");
            Check(run.Roster.Count==before&&run.Team.Count==0,"候选不自动改动本局");
            Bind(null);Check(target==null&&WL.GetForegroundWindow()==prev,"验证窗口未切走前台");
            await StoryVision.Close();Close();return;
        }
        await Capture(true);
        Check(live?.floor==zone&&live.Here?.row==expected.Here!.row&&live.MindMap?.Meter==expected.MindMap!.Meter,
              $"WGC 1280×720。期望 {zone} 区 {expected.Here?.row} 行 {expected.MindMap?.Meter.Label}，实读 {live?.floor} 区 {live?.Here?.row} 行 {live?.MindMap?.Meter.Label}");
        Check(live?.MindMap?.Prices.Count==expected.MindMap?.Prices.Count&&live?.edges.Count==expected.edges.Count,
              $"复核 {live?.edges.Count} 条线和 {live?.MindMap?.Prices.Count} 处纵向价签");
        int visits=run.Steps.Count;
        await Capture(true);Check(run.Steps.Count==visits,"重复读图不重复记步");
        HotkeyEdge(true,false);
        Check(panel!=null&&projection==null&&floating,"内部 Tab 事件呼出萨卡兹浮栏");
        panel!.UpdateLayout();
        var canvas=(Canvas)((Viewbox)panel.Content).Child;
        Check(canvas.Children.OfType<StackPanel>().Any(x=>x.Children.OfType<Button>().Count()==6),"路线、思绪、结局、队伍、抓位、打法均在浮栏中");
        StoryGo(true,0);Check(mode=="地图"&&floating&&projection==null,"呼出路线面板");
        StoryGo(true,3);Check(storyTab==3&&mode=="地图","切进本局抓位");
        TogglePanel("地图");HotkeyEdge(false,false);HotkeyEdge(true,false);
        Check(!floating,"再次按键收起");
        Bind(null);Check(target==null&&WL.GetForegroundWindow()==prev,"验证窗口未切走前台");
        await StoryVision.Close();Close();
    }
}

