using Bento.Strategy;
using System.Text.Json;
using static Bento.Strategy.TeamRelics;
namespace Tide;
internal static class DeepChecks
{
 internal static void Run(Action<bool,string> ok,string dest)
 {
  var all=RelicBridge.All;
  var tank=new ActorSpec("甲","tank","","melee");
  var caster=new ActorSpec("乙","caster","","ranged");
  var helper=new ActorSpec("丙","support","","ranged");
  Owned R(string tail)=>new(all.Single(x=>x.Id=="rogue_"+tail));
  Influence F(string name,ActorSpec? user=null,StageFacts? at=null,int? life=null,int? max=null,bool secret=false)
  {
    var owned=R(name);
    return RelicEffect.Resolve(owned,user??tank,new Situation(owned.Item.Theme,Secret:secret){Hearts=life,Ceiling=max,At=at});
  }
  var entries=new List<object>();
  var actor=new Teammate(tank,Role.Block,true,true,new TestBody{Hp=1000,Incoming=Element.Pure,EnemyAtk=1500});
  foreach(var p in new[]{("3_relic_legacy_40","3_relic_book_7",10),("4_relic_legacy_39","4_relic_book_3",10),
             ("5_relic_legacy_110","5_relic_legacy_47",10),("6_relic_cargo_13","6_relic_legacy_73",99)}){
    var reward=R(p.Item1);int t=reward.Item.Theme;
    var cup=new Owned(all.Single(x=>x.Theme==t&&x.Name=="金酒之杯"));
    Pick Buy(int? wallet,int? cost,int reserve=0,Owned? choice=null,bool goal=false)=>
      TeamRelics.Choose(new Situation(t,wallet),new[]{actor},new[]{cup},new[]{new Offer(choice??reward,cost,true,goal)},reserve:reserve).Single();
    void Test(bool pass,string title)=>ok(pass,"四主题深测 "+t+" / "+title);
    var index=RelicNames.Index(all,t);
    var rows=all.Where(x=>x.Theme==t).ToArray();
    var misses=rows.Where(x=>!RelicNames.Read(index,x.Name).Contains(x.Id)).Select(x=>x.Id).ToArray();
    Test(misses.Length==0,"完整名称正确候选 "+(rows.Length-misses.Length)+" / "+rows.Length+" "+string.Join("、",misses.Take(4)));
    var shared=rows.Where(x=>GradeMap.Shared(x.Id)).ToArray();
    Test(shared.All(x=>RelicNames.Read(index,x.Name).Length==4),"共图品级 "+shared.Length+" 组保持待核");
    var stock=new[]{new StoredItem{Id=cup.Item.Id}};
    var shelf=new RelicShelf(all,new[]{tank},null,new[]{new NameTag(tank.Name,true)},new Situation(t,12),stock:stock);
    var notesFree=shelf.OnPickup(reward.Item);
    Test(notesFree.Any(n=>n.Contains((12+p.Item3)+" 锭"))&&notesFree.Any(n=>n.Contains("攻速词条"))&&
         shelf.Scene.Coins==12&&shelf.Held.Single().Item.Id==cup.Item.Id,"免费取得预览联动持有档位且不改资产");
    Test(shelf.OnPickup(reward.Item with{Text="替换"}).Length==0&&shelf.OnPickup(all.First(b=>b.Theme!=t)).Length==0,"拒绝替换内容和异主题试算");
    var known=new RelicShelf(all,Array.Empty<ActorSpec>(),null,Array.Empty<NameTag>(),new Situation(t,12),
        stock:new[]{new StoredItem{Id=reward.Item.Id}});
    Test(known.OnPickup(reward.Item).Single().Contains("不重复")&&known.Scene.Coins==12,"已持有资源品不重复入账");
    var bought=Buy(12,5);
    Test(bought.Remaining==7+p.Item3&&bought.Notices.Any(n=>n.Contains("攻速词条")),"先扣价再算即时收入及旧攻速档");
    Test(Buy(8,10).Priority==Tier.Blocked&&Buy(11,4,8).Priority==Tier.Blocked,"不得借用未到账收益或动用预留");
    Test(Buy(9,null).Priority==Tier.Blocked&&Buy(null,4).Priority==Tier.Blocked&&Buy(null,0).Remaining==null,"价格及余额不明");
    Test(Buy(9,2,8,goal:true).Priority==Tier.Blocked&&Buy(10,2,8,goal:true).Priority==Tier.Goal,"目标与预算边界");
    Test(Buy(10,0,choice:cup).Priority==Tier.Blocked,"不重复拿已有藏品");
    var delayed=all.FirstOrDefault(x=>x.Theme==t&&x.Parts.Any(z=>z.key=="up_reward"&&z.S("id").EndsWith("_gold"))) ??
      new Benefit(t,"synthetic","测试延期","战后收入","收藏品","",new[]{new BuffPart{key="up_reward"}});
    var loss=Buy(20,1,choice:new Owned(delayed));
    Test(loss.Remaining==19&&loss.Notices.Any(n=>n.Contains("4→3")&&n.Contains("-7")),"战后收入不能恢复当前攻速档");
    Test(F(p.Item2,helper,new StageFacts{Casters=2}).Amount(Stat.Arts)==24&&F(p.Item2,helper,new StageFacts{Casters=11}).Amount(Stat.Arts)==96,"法伤不只加给术师，最多八层");
    Test(!F(p.Item2,helper).Terms.Any()&&!F(p.Item2,caster,new StageFacts{Casters=0}).Terms.Any(),"未确认实际部署不启用");
    var delta=all.Where(x=>x.Theme==t).Select(x=>(x,impact:RelicEconomy.Read(x))).Where(v=>v.impact!=null).ToArray();
    Test(delta.Any()&&delta.All(v=>v.x.Parts.All(a=>a.key is "immediate_reward" or "level_char_limit_add")),"即时资源 "+delta.Length+" 条");
    Test(delta.All(v=>shelf.OnPickup(v.x).First().StartsWith("即时资源",StringComparison.Ordinal)),"可预览全部明确的即时资源");
    Test(rows.Where(b=>RelicEconomy.Read(b)==null).All(b=>shelf.OnPickup(b).Length==0),"条件项和未知项不列作即时收入");
    if(t==4){
        var capOnly=delta.First(z=>z.impact!.Cap>0&&z.impact.Hp==0);
        var book=R("4_relic_fight_15");
        var scenario=new Situation(t,10){Hearts=7,Ceiling=7};
        var holder=actor with{Sheet=new TestBody{Speed=100}};
        var pick=TeamRelics.Choose(scenario,new[]{holder},new[]{book},new[]{new Offer(new Owned(capOnly.x))}).Single();
        int next=7+capOnly.impact!.Cap;
        // Preserve the old 7/7 -> 7/(7+n) scenario for a corrected reading.
        // This is a manual change to the denominator, not a reward projection.
        var entered=scenario with{Ceiling=next};
        var affected=new[]{holder}.Select(p=>(p.Person.Name,Delta:RelicMath.Compare(p.Sheet!,
            RelicMath.Apply(new[]{book},p.Person,scenario),RelicMath.Apply(new[]{book},p.Person,entered)))).Single();
        Test(entered.Hearts==7&&entered.Ceiling>7&&RelicEffect.Resolve(book,tank,entered).Amount(Stat.Speed)==0,
            "手工校正读数时只改分母，下面这条只测当前值没有变的反例");
        Test(affected.Name==tank.Name&&affected.Delta.Before.Speed==130&&affected.Delta.After.Speed==100&&
             affected.Delta.Changes.Any(c=>c.Contains("130")&&c.Contains("100")),
             "仅提高生命上限会失去满生命攻速，显示受影响的队员");
        var after=RelicEconomy.Project(scenario,capOnly.impact,null,new());
        Test(!pick.People.Any(w=>w.Changes.Any(c=>c.Contains("130")&&c.Contains("100")))&&
            pick.Notices.Any(n=>n.Contains($"目标生命 7/7 → {next}/{next}"))&&
            RelicEffect.Resolve(book,tank,after).Amount(Stat.Speed)==30,"只提高上限依然满生命，保留魔王旗帜攻速");
    }
    foreach(var v in delta)entries.Add(new{v.x.Id,v.x.Text,v.impact});
    var set=all.Where(x=>x.Theme==t&&x.Parts.Any(b=>b.key=="level_char_limit_add")&&RelicEconomy.Read(x)!=null).ToArray();
    Test(set.Length>0&&set.Any(x=>RelicEconomy.Read(x)!.Deployment!=RelicEconomy.Read(x)!.Slots),"部署上限和编队位可独立变化");
    var full=new Situation(t){Hearts=7,Ceiling=7};var notes=new List<string>();
    var restore=new RelicEconomy.Delta(0,0,2,0,0,0,0,0,0,0);
    Test(RelicEconomy.Project(full,restore,null,notes).Hearts==7&&RelicEconomy.Project(full with{Hearts=3},restore,null,notes).Hearts==5,"溢出回复不计作额外生命");
    Test(RelicEconomy.Life(7,7,5,0) is {Current:12,Limit:12,Restored:0}&&
         RelicEconomy.Life(7,12,0,5) is {Current:12,Limit:12,Restored:5}&&
         RelicEconomy.Life(7,12,0,0) is {Current:7,Limit:12,Restored:0},"上限和实际回复分开");
    Test(RelicEconomy.Project(full,restore with{Hp=0,Cap=5},null,notes) is {Hearts:12,Ceiling:12},"加上限时当前生命同增");
    Test(RelicEconomy.Project(full with{Hearts=6},restore with{Cap=3},null,notes) is {Hearts:10,Ceiling:10},
        "原缺口只有1，升上限再回复也只实回1");
    Test(RelicEconomy.Life(0,5,4,5)==null&&RelicEconomy.Life(8,7,2,1)==null&&
        RelicEconomy.Life(1,null,4,0)==null&&RelicEconomy.Life(2,int.MaxValue,1,0)==null,"矛盾、未知、溢出不猜");
    if(t==3){
        RelicEconomy.Delta Real(string n)=>RelicEconomy.Read(all.Single(b=>b.Theme==3&&b.Name==n))!;
        var old=new Situation(3,33){Hearts=11,Ceiling=13,InitialShields=1};
        var a=RelicEconomy.Project(old,Real("血魔的寝床"),21,new());
        var b=RelicEconomy.Project(a,Real("宁静泉流"),5,new());
        Test(a is {Hearts:15,Ceiling:17,Coins:21}&&b is {Hearts:18,Ceiling:20,Coins:5,InitialShields:1},
            "寝床与泉流按11/13 → 15/17 → 18/20，盾另算");
    }
    var off=TeamRelics.Choose(new Situation(t,10),new[]{actor},Array.Empty<Owned>(),new[]{new Offer(t==3?R("4_relic_legacy_39"):R("3_relic_legacy_40"),0)}).Single();
    Test(off.Priority==Tier.Blocked,"拒绝跨主题");
  }
  File.WriteAllText(Path.Combine(dest,"resources.json"),JsonSerializer.Serialize(entries));
  void T(bool pass,string s)=>ok(pass,"战术反例 / "+s);
  T(!F("3_relic_fight_17").Terms.Any()&&F("3_relic_fight_17",tank,new StageFacts{Who="甲",GuardWindow=true}).Amount(Stat.Speed)==80,"挡三上限不等于实际挡三");
  T(F("3_relic_fight_17",tank,new StageFacts{Who="乙",GuardWindow=true}).Terms.Length==0,"不串用触发人");
  T(F("3_relic_fight_2",helper).Action.Contains("随机")&&!F("3_relic_fight_2",helper).Terms.Any(),"不把随机追加当定点输出");
  T(F("4_relic_fight_6",tank,new StageFacts{Who="甲",ByExit=true}).Amount(Stat.Hp)==50&&!F("4_relic_fight_6",tank,new StageFacts{Who="甲",ByExit=false}).Terms.Any(),"蓝点内外");
  T(F("4_relic_fight_15",life:10,max:10).Amount(Stat.Speed)==30&&!F("4_relic_fight_15",life:7,max:10).Terms.Any()&&!F("4_relic_fight_15").Terms.Any(),"目标满血与护盾");
  var species=F("4_relic_fight_3",helper,new StageFacts{SarkazTarget=true});
  T(species.Amount(Stat.Arts)==50&&species.Amount(Stat.Pure)==0,"种族增幅不含真实伤害");
  T(!F("4_relic_encounter_4",helper).Terms.Any(),"断章未确认");
  T(!F("5_relic_fight_3",helper).Terms.Any(),"召唤物收益不套主人");
  T(F("5_relic_richg_5",tank,new StageFacts{CurrentDp=98}).Mode==Channel.Check&&F("5_relic_richg_5",tank,new StageFacts{CurrentDp=99}).Mode==Channel.Support,"反隐阈值");
  var exitRule=R("5_relic_richg_5").Item;
  T(exitRule.ExitZone&&exitRule.Foe&&!exitRule.Actors&&F("5_relic_richg_5").Partial,"驮垒对敌生效，未知费用只提示");
  T(F("5_relic_richg_5",tank,new StageFacts{CurrentDp=99}).Partial,"驮垒不假定敌人进入蓝点区域");
  var far=F("5_relic_richg_5",tank,new StageFacts{CurrentDp=124,EnemyAtExit=false});
  var near=F("5_relic_richg_5",tank,new StageFacts{CurrentDp=99,EnemyAtExit=true});
  T(far.Mode==Channel.Check&&far.Action.Contains("格外")&&near.Action.Contains("35%")&&!near.Partial&&!near.Terms.Any(),"蓝点范围与当前费用独立验证");
  T(RelicMath.Compare(actor.Sheet!,Array.Empty<Influence>(),new[]{near}).After.Hurt==1500,"命中率降低不折抵实际命中的承伤");
  T(!F("5_relic_cardg_1",tank,new StageFacts{Who="乙",FirstScroll=true}).Terms.Any()&&F("5_relic_cardg_1",tank,new StageFacts{Who="甲",FirstScroll=true}).Amount(Stat.Block)==5,"一次性加成仅归已确认者");
  T(F("5_relic_cardg_2",tank,new StageFacts{Who="甲",FirstScroll=true}).Amount(Stat.Attack)==0,"一次性加成不能串用");
  var cap=F("6_relic_cargo_17");
  var bench=RelicMath.Compare(actor.Sheet!,Array.Empty<Influence>(),new[]{cap});
  T(bench.Before.Remains==0&&bench.After.Life==1200&&bench.After.Hurt==720&&bench.After.Remains==480,"单击上限按新生命计算");
  T(!F("6_relic_cargo_17",caster).Relevant,"远程不套地面上限");
  T(RelicMath.Compute(new TestBody{EnemyAtk=1600,Incoming=Element.Pure},new[]{cap},new List<string>()).Hurt==null,"缺失生命时不编承伤");
  var race=Choose(new Situation(6,4),new[]{actor},Array.Empty<Owned>(),new[]{new Offer(R("6_relic_fight_26")),new Offer(R("6_relic_cargo_17"))});
  T(race[0].Priority==Tier.Survival&&race[1].Priority==Tier.Risk&&race[1].Remaining==4,"保命优先，精英代价不能抵成现款");
  T(F("6_relic_book_5",caster,new StageFacts{Casters=1}).Action.Contains("3 技力")&&!F("6_relic_book_5",tank,new StageFacts{Casters=1}).Relevant,"实际术师人数和回复对象");
  T(!F("6_relic_assign_1",new ActorSpec("丁","pioneer")).Terms.Any(),"进阶加成不能转给未指定新人");
 }
}
