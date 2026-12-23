using Bento.Strategy;

namespace Tide;

internal static class RelicAudit
{
    static int Theme=>LunchCoach.Theme;
    internal static void RunAll(Action<bool,string> ok,string dest)
    {
        var start=Catalog.Topic;
        DeepChecks.Run(ok,dest);
        var people=RelicBridge.People;
        var actors=people.Select(z=>z.Actor).ToArray();
        ok(people.Length==453&&people.All(a=>a.Levels.Length>0&&a.Favor.Length==2),"练度目录有 453 个独立形态");
        ok(people.Sum(p=>p.Equip.Length)==515&&people.Sum(p=>p.Skills.Length)==983,"技能与模组对齐");
        ok(RelicBridge.All.Length==1296&&RelicBridge.All.Select(x=>x.Id).Distinct().Count()==1296,"四主题 ID 唯一");
        var saved=new List<object>();
        int total=0,panels=0;
        foreach(var p in people){
            for(int rank=0;rank<p.Levels.Length;++rank){
                var max=p.Max(rank);
                foreach(int level in new[]{1,max}){
                    var sheet=p.At(rank,level,0,1,0,0,0,0);
                    var points=p.Levels[rank][level==1?0:1];var b=sheet.Body!;
                    if(!sheet.Valid||b.Hp!=points[1]||b.Atk!=points[2]||b.Def!=points[3])throw new InvalidDataException(p.Id+" 基础端点");
                    panels++;
                }
            }
            int stage=p.Levels.Length-1;
            foreach(var (item,index) in p.Equip.Select((x,n)=>(x,n+1)))
                for(int lv=1;lv<=item.Steps.Length;lv++){
                    var row=p.At(stage,p.Max(stage),100,p.Potential.Length+1,index,lv,0,0);
                    if(!row.Valid||!row.Build.Contains(item.Name))throw new InvalidDataException(p.Id+" 模组");
                    panels++;
                }
            foreach(var (item,index) in p.Skills.Select((x,n)=>(x,n+1))){
                var row=p.At(stage,p.Max(stage),100,1,0,0,index,Math.Min(item.Prices.Length,stage==0?4:stage==1?7:10));
                if(!row.Valid||!row.Build.Contains(item.Name)||row.Charge!=item.Type)throw new InvalidDataException(p.Id+" 技能");
                panels++;
            }
        }
        ok(panels>4800,"逐级端点、模组和技能 "+panels+" 组");
        var shu=people.Single(x=>x.Name=="黍");
        var example=shu.At(2,90,100,4,1,3,3,10);
        ok(example.Body is{Hp:3683,Atk:604,Def:712,Res:10,Slot:3}&&example.Build.Contains("专3"),"黍 精二满级 100 信赖 潜四 第一模组三阶");
        bool invalid=false;try{shu.At(1,80,100,1,1,1,0,0);}catch(ArgumentException){invalid=true;}
        ok(invalid,"精一拒绝强装模组");
        foreach(var (chapter,expected,baseCount)in new[]{("blackflow",290,290),("sui",339,333),("sarkaz",356,350),("sami",311,311)}){
            Catalog.Set(chapter);
            var rows=RelicBridge.Here;
            var recognize=RelicBridge.Names(rows.Select(b=>b.Name),Catalog.Sarkaz||Catalog.Sui);
            ok(rows.Length==expected&&rows.Count(b=>Catalog.Items.Any(z=>z.type=="收藏品"&&z.id==b.Id))==baseCount,chapter+" 主题表与既有目录");
            var env=new Situation(Theme);
            var cat=Catalog.Items.ToDictionary(i=>i.id==""?i.name:i.id);
            var take=rows.Select(b=>new Owned(b)).ToArray();
            int exact=0,unknown=0,rule=0,directed=0,manual=0;
            foreach(var b in rows){
                var payload=new Owned(b);
                var all=actors.Select(p=>RelicEffect.Resolve(payload,p,env)).ToArray();
                int hits=all.Count(x=>x.Mode==Channel.Direct&&x.Terms.Length>0);
                bool numeric=all.Any(e=>!e.Partial&&e.Mode is Channel.Direct or Channel.Target&&e.Terms.Length>0);
                bool scoped=b.Dunes||b.Career||b.Gear||b.Foe||b.Actors||all.Any(v=>v.Mode is Channel.Target or Channel.Direct or Channel.Trigger or Channel.Support);
                bool prompt=!numeric&&(scoped||b.OnlyFlow||b.Tool);
                var probes=all.Where(a=>!a.Partial&&(a.Mode is Channel.Direct or Channel.Target)).ToArray();
                bool modelled=probes.Any(a=>a.Terms.Any(n=>n.Key is Stat.Hp or Stat.Attack or Stat.Defence or Stat.Armour or Stat.Speed or Stat.Resist
                    or Stat.FoeAttack or Stat.Penetration or Stat.FoeHp or Stat.FoeDef or Stat.Arts or Stat.ArtsOut or Stat.Physical or Stat.Pure));
                int members=all.Count(z=>z.Relevant&&z.Mode is Channel.Direct or Channel.Support or Channel.Trigger);
                int certain=all.Count(z=>z.Relevant&&z.Mode==Channel.Direct&&!z.Partial&&z.Terms.Length!=0);
                bool assigned=b.Grant>0;
                bool branch=probes.Any(s=>s.Mode==Channel.Direct&&s.Terms.Length>0);
                bool match=recognize.Any(x=>x.id==b.Id&&x.name==b.Name);
                if(!cat.ContainsKey(b.Id)||RelicBridge.Match(b.Id,b.Name)?.Id!=b.Id)throw new InvalidDataException("未匹配 "+b.Id);
                if(all.Any(x=>x.Terms.Any(d=>Math.Abs(d.Value)>100000)))throw new InvalidDataException("量级 "+b.Id);
                if(numeric)rule++;
                if(prompt)manual++;
                if(!numeric&&!prompt)unknown++;
                if(scoped)directed++;
                if(match)exact++;
                total+=all.Length;
                saved.Add(new{b.Id,b.Name,b.Theme,b.Type,original=cat[b.Id].type=="收藏品",folder=chapter,match,unlocked=b.Unlock!="",
                    scoped,numeric,prompt,hits,b.Scope,modelled,assigned,members,certain,branch,partial=all.Any(p=>p.Partial),conditional=all.Count(p=>p.Mode==Channel.Trigger),
                    targets=all.Count(p=>p.Mode==Channel.Target),unknown=all.Count(p=>p.Mode==Channel.Check),
                    example=all.FirstOrDefault(p=>p.Terms.Length!=0)?.Summary});
            }
            ok(exact==expected&&rule+unknown+manual==expected,$"{chapter} 原文名称 {exact} 对象 {directed} 常态可出明确数值 {rule} 条件或用途 {manual} 待判 {unknown}");
            VerifyOne(ok);
        }
        ok(total==1296*453,"完整主题与干员组合 "+total);
        File.WriteAllText(Path.Combine(dest,"scope.json"),JsonSerializer.Serialize(saved));
        Catalog.Set(start);
    }
    static void VerifyOne(Action<bool,string> ok)
    {
        var r=new Run{Difficulty=15,Floor=2,GoldOverride=10,HudStats=new(){{"希望","7/12"},{"目标生命值","7/8"}},
            Sarkaz=Catalog.Sarkaz?new():null,Garden=Catalog.Sui?new():null};
        r.Roster.AddRange(new[]{"黍","伊内丝","泥岩"});r.Team.AddRange(new[]{"黍","伊内丝"});
        foreach(var who in r.Roster)r.Elite[who]=2;
        Benefit B(string n)=>RelicBridge.Here.Single(x=>x.Name==n);
        var plate=B("铁卫-整固");var env=new Situation(Theme);
        var board=RelicBridge.View(r);
        ActorSpec A(string who)=>board.Find(who);
        Influence Compute(string name,string op,Situation? ctx=null,int? layers=null)
            =>RelicEffect.Resolve(new Owned(B(name),layers),A(op),ctx??env);
        ok(board.Held.Length==0&&board.Focus(plate,"黍").Amount(Stat.Hp)==40&&board.Focus(plate,"泥岩").Amount(Stat.Resist)==20&&
            !board.Focus(plate,"伊内丝").Relevant,"整固职业、编队与替补");
        var orphan=RelicBridge.All.First(b=>b.Theme!=Theme&&b.Name==plate.Name);
        ok(RelicBridge.Match(orphan.Id,plate.Name)==null,"拒绝异主题 ID");
        Shell.RecordRelic(r,plate,true,null);Shell.RecordRelic(r,plate,true,null);
        ok(RelicBridge.View(r).Held.Length==1&&r.GoldOverride==10,"重复确认不叠层，锭数独立");
        var one=RelicBridge.View(r);
        var report=one.Compare("黍",new TestBody{Hp=2000,Def=300,Res=10,EnemyAtk=2600,Incoming=Element.Physical},plate);
        ok(report.Before.Remains==0&&report.After is{Life:2800,Remains:620,Survives:1},"确认与预览同一件，单击后存活 620");
        Shell.RecordRelic(r,plate,false,null);ok(RelicBridge.View(r).Held.Length==0,"已消耗或交换不计持有");
        var ros=Compute("迷迭香之拥","黍");
        ok(ros.Amount(Stat.FoeDef)==(Theme==5?-20:-30)&&ros.Amount(Stat.FoeHp)==(Theme==6?-15:Theme==5?-10:0),"迷迭香之拥按主题与 ID 分开");
        var gold=Compute("金酒之杯","黍",env with{Coins=9});
        ok(gold.Amount(Stat.Speed)==7&&Compute("金酒之杯","黍",env with{Coins=10}).Amount(Stat.Speed)==14,"金酒临界锭数");
        var kit=new TestBody{Hp=2000,Atk=1000,Def=200,EnemyDef=800,Hit=Element.Physical,Incoming=Element.Physical,EnemyAtk=1700,Hits=4,Seconds=2};
        ok(RelicMath.Damage(Element.Arts,1000,0,-25)==1000&&RelicMath.Damage(Element.Arts,1000,0,100)==50,"有效法抗不低于零，百分之五保底");
        ok(RelicMath.Compute(new TestBody{Hp=1000,EnemyAtk=500,Incoming=Element.Pure},Array.Empty<Influence>(),new List<string>()) is {Survives:1,Remains:500},"恰好归零的最后一击不算扛住");
        if(Theme!=6){
            ok(Compute("断杖-织法者","逻各斯").Amount(Stat.Attack)==25&&Compute("断杖-织法者","逻各斯").Amount(Stat.Speed)==25&&
                !Compute("断杖-织法者","伊内丝").Relevant,"织法者仅对术师");
            if(Theme<5){
                var crew=env with{Team=new[]{A("黍"),A("克洛丝"),A("夜莺"),A("夜莺")}};
                ok(Compute("远程协议-克敌","克洛丝",crew).Amount(Stat.Speed)==12&&Compute("远程协议-克敌","夜莺",crew).Amount(Stat.Speed)==12&&
                    Compute("远程协议-克敌","黍",crew).Terms.Length==0&&Compute("远程协议-克敌","克洛丝").Terms.Length==0,"只按已确认编队医疗和狙击，去重，不把未招候选计入");
                ok(Compute("折戟-突破","山").Amount(Stat.Hp)==40&&Compute("折戟-突破","山").Amount(Stat.Cost)==-3&&!Compute("折戟-突破","泥岩").Relevant,"近卫减费与生命上限");
                ok(Compute("国王的新枪","山",env with{Hearts=1}).Amount(Stat.Speed)==50&&!Compute("国王的新枪","山",env with{Hearts=2}).Terms.Any(),"目标生命一时才获益");
            }
            var bolt=B("残弩-交叉火力");
            var demo=board.Compare("维什戴尔",kit,bolt);
            ok(demo.Before.Hit==200&&demo.After is{Hit:600,Total:2400,Average:1200}&&demo.Lost==(Theme!=5)&&demo.After.Life==(Theme==5?2000:1200),"狙击交叉火力区分负面与实际伤害");
            Shell.RecordRelic(r,bolt,true,null);Shell.RecordRelic(r,B("残弩-百步穿杨"),true,null);
            var clash=RelicBridge.View(r).Compare("维什戴尔",kit,null);
            ok(clash.After.Attack==1600&&clash.After.Hit==800,"两件明确攻击符文按 40% 与 20% 同区相加");
            var unknown=RelicMath.Compare(kit,Array.Empty<Influence>(),new[]{
                Compute("残弩-百步穿杨","维什戴尔"),new Influence(plate,Channel.Trigger,new[]{new Delta(Stat.Attack,8)},Array.Empty<string>())});
            ok(unknown.After.Attack==null&&unknown.After.Hit==null&&unknown.Caveats.Any(x=>x.Contains("叠加待核")),"不同来源叠加区间待核不报总伤");
            if(Theme==3||Theme==5){
                var wall=B("铁卫-垒沙");
                ok(!board.Focus(wall,"伊内丝").Terms.Any()&&Compute(wall.Name,"伊内丝",env with{Tanks=2}).Amount(Stat.TakenPhysical)==-20&&
                    Compute(wall.Name,"黍",env with{Tanks=10}).Amount(Stat.TakenPhysical)==-80,"在场重装供层，不按已招和编队人数");
                var actual=env with{At=new StageFacts{Snipers=3,Supports=2},Skill=1};
                ok(Compute("残弩-连珠","黍",actual).Amount(Stat.Speed)==36&&Compute("支柱-联手","黍",actual).Amount(Stat.Recovery)==.4m&&
                    Compute("支柱-联手","伊内丝",actual).Terms.Length==0,"连珠全员，联手只看自然回技");
            }
            if(Theme is 3 or 4){
                var owner=env with{At=new StageFacts{Who="令",OwnSummon=true}};
                ok(Compute("空羽兽","令",owner).Amount(Stat.Attack)==60&&!Compute("空羽兽","梅尔",owner).Terms.Any(),"召唤物不跨主人");
                ok(Compute("老蒲扇","令",env with{Team=new[]{A("黍"),A("泥岩"),A("伊内丝")}}).Amount(Stat.Attack)==20,"按确认编队的不同职业");
            }
        }
        if(Theme==5){
            ok(Compute("匠影","泥岩",env with{At=new StageFacts{Who="黍",LeftSpent=17}}).Action.Contains("17")&&
                !Compute("匠影","泥岩").Terms.Any(),"匠影按本次最左部署与实付费用，全队一次性回技");
            var auto=env with{At=new StageFacts{AllyManual=false},Skill=1};
            ok(Compute("零嘴背篓","伊内丝",auto).Terms.Length==0&&Compute("零嘴背篓","黍",auto).Amount(Stat.Recovery)==1&&
                Compute("零嘴背篓","泥岩",auto with{Skill=2}).Terms.Length==0,"自动与攻回、受击回技区分");
            ok(!Compute("零嘴背篓","黍",auto with{At=new StageFacts{Who="伊内丝",AllyManual=true}}).Terms.Any(),"队友手动开技终止全队收益");
            ok(Compute("铁卫-临时要塞","黍",env with{At=new StageFacts{Who="黍",DeployedSeconds=19}}).Amount(Stat.Attack)==100&&
                Compute("铁卫-临时要塞","黍",env with{At=new StageFacts{Who="黍",DeployedSeconds=20}}).Terms.Length==0,"本人临时增益限时");
        }
        if(Theme is 4 or 5){
            var full=env with{Hearts=8,Ceiling=8,Lords=3};
            ok(Compute("魔王的祭器","黍",full).Amount(Stat.Hp)==(Theme==4?200:120)&&
                Compute("魔王的祭器","黍",full with{Hearts=7}).Terms.Length==0,"关卡生命不同于干员生命，魔王套装按主题切换");
        }
        if(Theme==3){
            var lone=env with{At=new StageFacts{Who="红",Alone=true}};
            ok(Compute("极速之手","红",lone).Amount(Stat.Speed)==120&&!Compute("极速之手","缄默德克萨斯",lone).Terms.Any()&&
                !Compute("极速之手","令",lone).Relevant,"极速之手分支与本人四邻");
        }
        if(Theme==4){
            var hit=env with{At=new StageFacts{Who="黍",HitSarkaz=true}};
            ok(Compute("“讨魔义旗”","黍",hit).Action.Contains("2")&&!Compute("“讨魔义旗”","令",hit).Action.Contains("2"),"萨卡兹目标伤害者单独受益");
            var occupied=env with{At=new StageFacts{Who="黍",Carrying=true,Nearby=false}};
            ok(Compute("未叙魔王残片","黍",occupied).Amount(Stat.Attack)==-30&&Compute("未叙魔王残片","令",occupied).Terms.Length==0,"负荷不传给队友");
            ok(Compute("丝契之谜","黍",occupied with{Secret=true}).Amount(Stat.Speed)==50&&!Compute("丝契之谜","黍",occupied).Terms.Any(),"区域条件不泄露到普通层");
            ok(Compute("私人巫术终端","黍",env with{Inspired=true}).Amount(Stat.Speed)==35&&
                !Compute("私人巫术终端","黍",env with{Inspired=false}).Terms.Any(),"消耗灵感与仅持有不同");
            ok(Compute("论断：狙击","维什戴尔",env with{Chapters=2}).Amount(Stat.Attack)==40,"按区域限定藏品数量");
        }
        if(Theme==6){
            var assigned=RelicBridge.Here.Where(z=>z.Grant>0).ToArray();
            ok(assigned.Length==15,"黑流 15 件归属类");
            foreach(var item in assigned){
                var recipient=board.All.First(z=>item.Fits(z)&&z.Name!="黍");
                var other=board.All.First(z=>item.Fits(z)&&z.Name!=recipient.Name);
                var no=RelicEffect.Resolve(new Owned(item),recipient,env);
                var held=new Owned(item){Owners=new[]{recipient.Name}};
                var yes=RelicEffect.Resolve(held,recipient,env);
                var wrong=RelicEffect.Resolve(held,other,env);
                ok(no.Relevant&&no.Terms.Length==0&&yes.Relevant&&wrong.Terms.Length==0&&
                    (item.Grant==15||!wrong.Relevant),"单件归属与未确认 "+item.Name);
            }
            var wolf=RelicEffect.Resolve(new Owned(B("指中狼")){Owners=new[]{"黍"}},A("黍"),env);
            kit.Slot=2;
            var course=RelicMath.Compare(kit,Array.Empty<Influence>(),new[]{wolf});
            ok(wolf.Adverse&&course.After.Attack==2000&&course.After.Hit==null&&course.After.Total==null&&course.Caveats.Any(c=>c.Contains("禁用")),"技能禁用时不报技能伤害");
            var snipe=RelicEffect.Resolve(new Owned(B("残弩-新典训")){Owners=new[]{"克洛丝"}},A("克洛丝"),env);
            ok(RelicMath.Compare(kit,Array.Empty<Influence>(),new[]{snipe}).After.Hit==600,"指定狙击对 800 防按 400 防结算");
            var boost=RelicEffect.Resolve(new Owned(B("钝爪-新典训")){Owners=new[]{"伊内丝"}},A("伊内丝"),env with{At=new StageFacts{Who="伊内丝",UserCasts=7}});
            ok(boost.Amount(Stat.Attack)==60,"已分配的先锋本人开技六层上限");
            ok(Compute("悲伤的红","伊内丝",env with{Box=3}).Amount(Stat.Attack)==24&&!Compute("悲伤的红","黍").Terms.Any(),"仅已知零件箱");
            var boss=new StageFacts{Who="黍",Emergency=true,Resident=true,First=true,Shielded=true};
            var right=env with{At=boss};
            ok(Compute("同行者","黍",right).Amount(Stat.Defence)==40&&Compute("同行者","令",right).Terms.Length==0,"应急身份隔离");
            ok(Compute("厄运火杆","令",right,2).Amount(Stat.FoeHp)==-40&&Compute("厄运火杆","令",env,2).Amount(Stat.Speed)==20,"居民和先前胜利层数");
            ok(Compute("赐福新生","黍",right).Action.Contains("有屏障")&&!Compute("液体化肥","令",right).Terms.Any(),"不把屏障当作生命值");
        }
    }
}
