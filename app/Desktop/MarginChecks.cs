// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜
using Bento.Strategy;
using Meal=Tide.LunchCoach;
namespace Tide;

public sealed partial class Shell
{
    void VerifyMargin(Action<bool,string> ok,Action<string,int,int> page,Action<string> tap,Func<string,TextBox> edit)
    {
        if(!testing||!example)throw new InvalidOperationException("隔离预览");
        int theme=Meal.Theme;
        Benefit Rule(string name)=>RelicBridge.Here.Single(z=>z.Name==name);
        void Hit(string name)=>tap("藏品 · "+name);
        void Fill(string name,string value)=>edit("藏品 · "+name).Text=value;
        string Label(string uid)=>EvidenceText("藏品 · "+uid);
        void Shot(string tag,int w=1366,int h=768)=>page("margin-"+tag,w,h);
        run.Bag.Clear();run.Roster.Clear();run.Elite.Clear();run.Team.Clear();
        run.GoldOverride=24;run.Cabinet=new Locker();run.HudStats["希望"]="7/11";run.CoachTicket="";
        run.HudStats["目标生命值"]="7/8";run.Difficulty=15;Meal.Edit(run).ReserveGold=2;
        foreach(var op in new[]{"克洛丝","白面鸮","异客","林","阿","泥岩"}){
            run.Roster.Add(op);run.Elite[op]=op=="克洛丝"?1:2;
        }
        run.Team.AddRange(new[]{"克洛丝","白面鸮","异客","阿"});
        run.Cabinet.Main.Add("克洛丝");
        run.Cabinet.Save(new(){Name="克洛丝",Job="sniper",Grade=1,Body=new TestBody{Atk=1000,Speed=100}});
        var gin=Rule("金酒之杯");var arrow=Rule("残弩-神速");
        var pair=theme==4?Rule("骑士戒律·新编"):arrow;
        var kit=new TestBody{Speed=100,Atk=1000,Hit=Element.Physical,EnemyDef=800};
        RecordRelic(run,gin,true,null);
        var shelf=RelicBridge.View(run);
        var person=shelf.Find("克洛丝");
        var expected=theme==4?148:198;
        ok(person.Job=="sniper"&&shelf.Scene.Coins==24,"以实际狙击和 24 锭开始");
        foreach(var amt in new[]{0,4,5,9,10,24,25,300,360,500,999}){
            var now=shelf.Scene with{Coins=amt};
            var result=shelf.Compare("克洛丝",kit,pair,now);
            int after=100+7*(amt/5)+(theme==4?5*(amt/5):70);
            ok(result.Before.Speed==Math.Min(600,100+7*(amt/5))&&result.After.Speed==Math.Min(600,after)&&
               result.Before.Hit==result.After.Hit,"按 5 锭分档，攻速不改固定单击 "+amt);
            var both=new[]{new Owned(gin),new Owned(pair),new Owned(gin)};
            var r=RelicMath.Apply(both,person,now);
            var a=RelicMath.Compare(kit,Array.Empty<Influence>(),r.Reverse().ToArray());
            ok(a.After.Speed==result.After.Speed,"同 ID 不翻倍，顺序无关 "+amt);
        }
        var unknown=RelicEffect.Resolve(new(gin,21),person,shelf.Scene with{Coins=null});
        ok(unknown.Partial&&unknown.Amount(Stat.Speed)==0,"缺余额不能沿用手填或前一次档位");
        var sure=RelicEffect.Resolve(new(arrow),person,shelf.Scene);
        var unsafeItem=gin with{Parts=new[]{new BuffPart{key="layer_char_attribute_add",blackboard=new[]{
            new BuffValue{key="attack_speed",value=7},new BuffValue{key="stack_by_res",valueStr="rogue_2_gold"},
            new BuffValue{key="stack_by_res_cnt",value=5}}}}};
        var invalid=RelicEffect.Resolve(new(unsafeItem,7),person,shelf.Scene);
        ok(invalid.Partial&&invalid.Amount(Stat.Speed)==0,"其他主题的资源不合并");
        var real=RelicEffect.Resolve(new(gin),person,shelf.Scene);
        ok(!RelicMath.Combine(Stat.Speed,new[]{sure,real with{Partial=true}})&&
           !RelicMath.Combine(Stat.Speed,new[]{sure,real with{Mode=Channel.Trigger}}),"触发和未知来源不叠");
        var shared=RelicMath.ForTicket(new[]{new Owned(arrow)},person,shelf.Scene,new(){Speed=595},1);
        ok(shared?.Items.Single().SpeedPoints==5&&shared.Changes.Any(x=>x.Contains("溢出 65")),"封顶只保留剩余 5 点");
        var full=RelicMath.ForTicket(new[]{new Owned(arrow)},person,shelf.Scene,new(){Speed=600},1);
        ok(full?.Items.Single().SpeedPoints==0&&full.Items.Single().Detail.Contains("+70"),"完整词条可读，封顶不再抬分");
        var p1=Rule("显圣吊坠");var p2=Rule("损坏的左轮弹巢");
        Influence Get(Benefit b)=>RelicEffect.Resolve(new(b),person,shelf.Scene);
        var ratio=RelicMath.Compare(kit,new[]{Get(p1)},new[]{Get(p2),Get(p1)});
        ok(ratio.Before.Attack==1150&&ratio.After.Attack==1500&&ratio.Before.Hit==350&&ratio.After.Hit==700&&
           ratio.Changes.Any(s=>s.Contains("30.43%"))&&ratio.Percent==100,"攻击层相对增幅和实际单击分列");
        if(theme is 3 or 4){
            var protocol=Rule("远程协议-克敌");
            ok(Get(protocol).Amount(Stat.Speed)==12,"只给本编队医疗和狙击计数");
            var time=RelicMath.Compare(kit,new[]{real},new[]{Get(protocol),real,sure});
            ok(time.After.Speed==210,"同层三件按对应对象计算");
        }

        string original=JsonSerializer.Serialize(run);
        pantryLog.Who="克洛丝";OpenRelic(false,pair);Hit("加入比较");
        string gain=Label("收益 "+pair.Id+" 克洛丝");
        ok(gain.Contains("+28 → +"+(expected-100))&&gain.Contains("净变化"),"掉落与商店逐人显示本次净值 "+gain);
        ok(Label("当前净值").Contains("克洛丝")&&Label("当前净值").Contains("免费"),"第一屏可读主力净额");
        Shot("offer");Shot("offer-small",1152,720);
        Hit("谁能用");Hit("试算前后");Hit("计算");
        ok(Label("组合收益").Contains("净变化"),"个人面板显示与候选一致的净收益");
        Fill("基础攻速","570");Hit("计算");
        ok(Label("组合收益").Contains("本次有效 +2"),"溢出时按剩余空间计算");
        Shot("limit",1410,990);
        Fill("基础攻速","575");ok(Label("组合收益")=="","重填即清除之前的估算");Hit("计算");
        ok(Label("组合收益").Contains("本次有效 0"),"满攻速的第二件不再增益");
        ok(original==JsonSerializer.Serialize(run),"选择和反复试算不写持有或扣款");
        Hit("掉落与商店");Fill("商店价格","5");
        ok(Label("当前净值").Contains("标价有改动")&&pantryLog.Selection.Single().Price==0,"改价时不可误看旧的免费净值");
        Hit("标价比较");
        ok(Label("当前净值").Contains("购后 19 锭"),"重算第一屏显示实付后金额");
        ok(Label("本组梯度 "+pair.Id).StartsWith("待核")&&Label("收益 "+pair.Id+" 克洛丝").Contains("+28 → +"+(21+(theme==4?15:70))),"付款从 24 到 19 锭，先还原原有档位");
        Shot("payment");
        Hit("清空本组候选");
        ok(JsonSerializer.Serialize(run)==original,"离店不写背包");
        if(theme is 5 or 6){
            var flask=Rule("热水壶");OpenRelic(false,flask);
            Hit("再拿一件");ok(Label("再拿一件").Contains("请先核对"),"缺件数不猜");
            Fill("已有热水壶数量","99");Hit("再拿一件");
            int step=theme==5?1:2;
            ok(Label("再拿一件").Contains("目标生命上限 +"+step+"，希望 +"+step),"一次性所得与任务生命分开");
            Shot("flask");
            Fill("已有热水壶数量","100");Hit("再拿一件");
            ok(Label("再拿一件").Contains("不增加")&&JsonSerializer.Serialize(run)==original,"100 件边界不发放虚拟收益");
        }
        if(theme is 4 or 5){
            var hand=Rule("久居之手");var book=Rule("锈刃-久居");
            RecordRelic(run,book,true,null);
            shelf=RelicBridge.View(run);
            foreach(int sec in new[]{0,29,30,149,150,179,180,239,240,900}){
                int n=Math.Min(theme==4?8:5,sec/30);
                var scene=shelf.Scene with{At=new StageFacts{Who="阿",DeployedSeconds=sec,Specialists=1}};
                var a=shelf.Focus(hand,"阿",scene);
                ok(a.Mode==Channel.Trigger&&a.Terms.Length==0&&a.Action.Contains(n+"/"+(theme==4?8:5)),"第 "+sec+" 秒按主题实算且不当常驻");
                ok(shelf.Focus(book,"阿",scene).Amount(Stat.FoeSpeed)==-5,"在场提供的减速与本人叠层独立 "+sec);
            }
            ok(!shelf.Focus(hand,"林").Relevant&&shelf.Focus(hand,"阿").Terms.Length==0,"久居只限指定分支且连续时间待核");
            pantryLog.Who="阿";OpenRelic(false,hand);Hit("试算前后");Hit("设置战斗条件");
            Fill("本人部署秒数","180");Hit("计算");
            ok(Label("试算 "+hand.Id).Contains(theme==4?"6/8":"5/5"),"同名不跨主题套用扩层效果");
            Shot("residence",1420,1060);
        }
        if(theme==3){
            var chain=Rule("炸裂之手");
            ok(shelf.Focus(chain,"异客").Relevant&&!shelf.Focus(chain,"林").Relevant,"链术师与阵法术师按分支判断");
            pantryLog.Who="异客";OpenRelic(false,chain);Hit("试算前后");Hit("设置战斗条件");
            Fill("造成伤害次数","3");Hit("计算");
            ok(Label("试算 "+chain.Id).Contains("理论回复 6")&&Label("试算 "+chain.Id).Contains("锁技"),"造成伤害次数只作技力上界");
            Shot("chain",1420,1060);
        }
        if(theme==6){
            var gift=Rule("指中狼");OpenRelic(false,gift);Hit("确认已获得");
            ok(Meal.OnVoucher(run).Single?.Row==gift,"未领取可单独预览");
            Hit("核对单人状态");
            ok(Meal.OnVoucher(run).Indicator=="verify"&&RelicBridge.View(run).Has(gift)&&
                Label("单人归属").Contains("暂不推给"),"已使用但不知姓名，保留物品，暂停预览");
            Shot("owner");
            Hit("核对单人状态");ok(Meal.OnVoucher(run).Single!=null,"手动核实未使用可恢复");
            Hit("核对单人状态");Hit("归属 克洛丝");
            var roundtrip=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(run))!;
            var updated=RelicBridge.View(roundtrip);
            ok(Meal.OnVoucher(roundtrip).Next.Length==0&&updated.Focus(gift,"克洛丝").Amount(Stat.Attack)==100&&
                !updated.Focus(gift,"林").Relevant,"指定后仅归本人，不再提示下次，旧记录可读");
            Hit("归属 克洛丝");
            ok(Meal.OnVoucher(run).Indicator=="verify","撤回名字不自动送给下一个人");
        }
        Demo();Shot("hud");tap("本局参谋");OpenRelic(true,pair);Hit("加入比较");
        ok(Label("收益 "+pair.Id+" 克洛丝").Contains("净变化"),"Tab 浮栏同一净值");
        ok(Label("当前净值").Contains("克洛丝"),"浮栏第一屏给出同一主力");
        Shot("hud-offer");Hit("清空本组候选");
        ok(!pantryHud.Selection.Any()&&!pantryLog.Selection.Any(),"离店或清空同步两处候选");
    }
}
