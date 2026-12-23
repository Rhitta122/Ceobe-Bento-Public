// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using Bento.Strategy;
namespace Bento.Kitchen;

internal sealed partial class RelicWorkspace
{
    Func<Situation> Scenario(StackPanel container,string name)
    {
        var facts=new StageFacts{Who=name};
        var env=data.Scene;
        var parts=Wrap();var tests=new List<Action>();
        var items=data.Include(selected);
        bool Has(string id)=>items.Any(x=>x.Item.Id==id||x.Item.Name==id);
        void Amount(string label,int? val,Action<int?> write,int max=999)
        {
            var field=Input(val?.ToString()??"",label,4);
            parts.Children.Add(Label(label,field,119));tests.Add(()=>write(Number(field,label,max)));
        }
        void Option(string title,string positive,string negative,Action<bool?> act)
        {
            bool? local=null;
            parts.Children.Add(Label(title,Cycle(title,0,new[]{"待确认",positive,negative},n=>local=n==0?null:n==1),154));tests.Add(()=>act(local));
        }
        Amount("源石锭",env.Coins,n=>env=env with{Coins=n},9999);
        Amount("目标生命",env.Hearts,n=>env=env with{Hearts=n});
        Amount("目标生命上限",env.Ceiling,n=>env=env with{Ceiling=n});
        bool Flag(string key)=>items.Any(v=>v.Item.Parts.Any(t=>t.Effect==key));
        if(Flag("rogue_3_increasemaxhpwhenhavingshield"))Amount("开战护盾值",null,n=>env=env with{InitialShields=n});
        if(Has("襁褓巨龙"))Amount("探索区域序号",null,n=>env=env with{Region=n},6);
        if(Has("“万灵方”"))Option("本人寒冷、冰冻或晕眩","处于其中","未处于",x=>facts.Abnormal=x);
        if(Has("文学的开端"))Option("萨卡兹目标","是","否",x=>facts.SarkazTarget=x);
        if(Has("猎犬病特效药"))Option("本人狂躁爆发","爆发期","其他",x=>facts.Anger=x);
        if(Has("特种作战防暴盾"))Option("受击来源","被阻挡","未阻挡",x=>facts.Blocked=x);
        if(Has("飞驮客运"))Amount("编队伺烛客数",null,x=>facts.TeamCandles=x,24);
        if(Has("鸣脊兽"))Amount("未开技整秒数",null,x=>facts.IdleClock=x);
        if(Has("探索者背包"))Amount("异常结束秒数",null,x=>facts.RecoveryAge=x);
        if(Has("契心聆铃")||Has("“岁厉”"))Amount("战斗成烛层数",null,x=>facts.BattleCandles=x);
        if(Has("飞驮客运")||Has("契心聆铃")||Has("“岁厉”")||Flag("rogue_5_character_in_candle_holder_common_buff"))Option("本人是伺烛客","是","否",n=>facts.Candle=n);
        if(Has("老磨盘"))Amount("本人受伤次数",null,n=>facts.DamageCount=n);
        if(Has("奔兽战车")||Has("驮垒")||Has("“苍桐”"))Amount("当前部署费用",null,n=>facts.CurrentDp=n);
        if(items.Any(x=>x.Item.ExitZone))Option("敌人在蓝点周围 12 格","范围内","范围外",v=>facts.EnemyAtExit=v);
        if(env.Theme==6)Amount("零件箱件数",env.Box,n=>env=env with{Box=n},99);
        if(env.Theme==4){
            Amount("构想数",env.Fragments,n=>env=env with{Fragments=n});
            Option("灵感消耗","本战用过","没有使用",b=>env=env with{Inspired=b});
            Option("区域","诡谲断章","普通区域",b=>env=env with{Secret=b==true});
        }
        if(Has("铁卫-垒沙"))Amount("在场重装数",null,n=>env=env with{Tanks=n});
        if(Has("残弩-连珠"))Amount("在场狙击数",null,n=>facts.Snipers=n);
        if(Has("支柱-联手"))Amount("在场辅助数",null,n=>facts.Supports=n);
        if(Has("折戟-战吼"))Amount("在场近卫数",null,n=>facts.Guards=n);
        if(Has("医者-涌泉"))Amount("在场医疗数",null,n=>facts.Medics=n);
        if(Has("雪牝的护手"))Option("本人实际挡三后 30 秒内","已触发","未生效",n=>facts.GuardWindow=n);
        if(Has("城墙之子"))Option("本人在蓝点周围八格","范围内","范围外",n=>facts.ByExit=n);
        if(Has("四方绘料"))Option("本人已获得四方绘料","已获得","未获得",n=>facts.FirstScroll=n);
        if(Has("四时丹青毫"))Option("本人获四时丹青毫","已获得","未获得",n=>facts.SecondScroll=n);
        if(Has("断杖-和声")||Has("断杖-波纹")||Has("断杖-同调"))Amount("在场术师数",null,n=>facts.Casters=n);
        if(Has("钝爪-拾柴"))Amount("在场先锋数",null,n=>facts.Pioneers=n);
        if(Has("锈刃-扰袭")||Has("锈刃-久居"))Amount("在场特种数",null,n=>facts.Specialists=n);
        if(Has("零嘴背篓"))Option("全队手动开技","有人手动开过","未开或仅自动",v=>facts.AllyManual=v);
        if(Has("空羽兽"))Option("本人的召唤物","在场","未在场",v=>facts.OwnSummon=v);
        if(Has("同行者"))Option("本人身份","应急干员","非应急",v=>facts.Emergency=v);
        if(Has("厄运火杆"))Option("本战对手","居民","其他",v=>facts.Resident=v);
        if(Has("极速之手"))Option("相邻四格","无友军","有友军",v=>facts.Alone=v);
        if(Has("“讨魔义旗”"))Option("本人造成伤害","萨卡兹目标","其他目标",v=>facts.HitSarkaz=v);
        bool Grant(int number)=>items.Any(x=>x.Item.Grant==number&&x.Assigned(facts.Who));
        if(Grant(1))Amount("本人开技次数",null,n=>facts.UserCasts=n,999);
        if(Grant(2))Amount("目标减抗层数",null,n=>facts.ArtsMarks=n,5);
        if(Grant(8))Option("在本人攻击范围内","目标在内","目标在外",x=>facts.InRange=x);
        if(Grant(11))Option("本人的部署","本人首次","已再部署",x=>facts.OwnFirst=x);
        if(Has("丝契之谜"))Option("周围八格","有其他干员","无其他干员",x=>facts.Nearby=x);
        if(Has("未叙魔王残片"))Option("本人状态","负荷","未负荷",x=>facts.Carrying=x);
        if(Has("赐福新生")){
            Option("部署次序","首位","非首位",v=>facts.First=v);
            Option("当前屏障","有","无",v=>facts.Shielded=v);
        }
        if(Has("炸裂之手"))Amount("造成伤害次数",null,n=>facts.DealtEvents=n);
        if(Has("铁卫-临时要塞")||Has("“岁厉”")||Has("久居之手"))Amount("本人部署秒数",null,n=>facts.DeployedSeconds=n,9999);
        if(Has("匠影"))Amount("最左侧实付费用",null,n=>facts.LeftSpent=n);
        int kind=0;
        parts.Children.Add(Label("作战类型",Cycle("战斗类别",kind,new[]{"未核对","首领战","狭路相逢"},i=>kind=i),130));
        container.Children.Add(Text("这一页仅试算，离开即清空。部署人数填实际在场，目标生命填关卡生命。",13,s.Hot));
        container.Children.Add(parts);
        return ()=>{
            foreach(var step in tests)step();
            if(env.Hearts>env.Ceiling)throw new ArgumentException("目标生命不能超过上限。");
            return env with{At=facts,Boss=kind==1,Duel=kind==2};
        };
    }
}
