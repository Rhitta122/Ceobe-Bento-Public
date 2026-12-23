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
    static string Num(decimal? n)=>n.HasValue?Delta.Fmt(n.Value):"";
    FrameworkElement Label(string label,FrameworkElement e,double width=112)
    {
        var box=Stack(Text(label,12,s.Low),e);box.Margin=new(0,0,8,8);box.Width=width;return box;
    }
    Button Cycle(string title,int current,string[] names,Action<int> set)
    {
        Button b=null!;
        b=Key(names[current],()=>{int known=Array.IndexOf(names,b.Content as string??"");current=((known<0?current:known)+1)%names.Length;set(current);b.Content=names[current];},false,title);
        b.ToolTip="点击切换"+title;b.Height=35;b.Margin=new(0);b.Padding=new(5,3,5,3);
        return b;
    }
    static decimal? Dec(TextBox t,string key)
    {
        if(t.Text.Trim()=="")return null;
        if(!decimal.TryParse(t.Text.Trim(),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var d))
            throw new ArgumentException(key+"请填数字，未知留空");
        return d;
    }
    UIElement Calculator()
    {
        string name=state.Who;
        if(name=="")return Text("先从左侧选择干员。未收录的名字可在招募中录入，再补职业和面板。",15);
        var who=data.Find(name);
        var cache=data.Cache.Saved(name);
        var body=cache?.Body??new TestBody();
        var source=growth.FirstOrDefault(x=>x.Name==name);
        var pane=Stack(Text("试算    /    "+chapter+"    ·    "+data.Target,12,s.Ink,true),
            Text(who.Name+"    "+(selected?.Name??"持有的全部藏品"),20,s.Text,true));
        var actions=Wrap(Key("对照全部持有",()=>{selected=null;state.Key="";Details();},selected==null),
            Key("选藏品",()=>Go(0)),Key("反查",()=>Go(2,name)));
        pane.Children.Add(actions);
        var legend=Text(selected==null?"左侧无藏品，右侧计入已记的全部持有。":"同一套练度和敌人，比较不含与含这件藏品。其余持有保持不变。",13,s.Low);
        pane.Children.Add(legend);
        var form=Wrap();
        var fields=new Dictionary<string,TextBox>();
        TextBox F(string title,decimal? val,WrapPanel? panel=null,double w=101)
        {
            var field=Input(Num(val),title,12);
            (panel??form).Children.Add(Label(title,field,w));fields[title]=field;
            return field;
        }
        string job=who.Job;
        int slot=body.Slot>0?body.Slot:data.Slot(name)??0;
        int? grade=cache?.Grade;string trace=cache?.Build??"",charge=cache?.Charge??"";
        var result=Stack();var summary=Text(trace,13,s.Hot);
        bool fromLevels=false;
        void Edited(){
            result.Children.Clear();
            if(fromLevels)return;
            if(trace!="")summary.Text="已调整为手填，原练度说明不再沿用";
            trace="";grade=null;charge="";
        }
        var role=Cycle("职业",Math.Max(0,Array.IndexOf(ActorSpec.Roles,job)),ActorSpec.Titles,n=>{job=ActorSpec.Roles[n];Edited();});
        var choice=F("技能序号 1–3",slot>0?slot:null);
        form.Children.Insert(0,Label("职业",role));
        var hit=body.Hit;var incoming=body.Incoming;
        string[] kinds={"未设","物理","法术","真实"};
        form.Children.Add(Label("我方单击",Cycle("单击类型",(int)hit,kinds,n=>hit=(Element)n)));
        form.Children.Add(Label("敌方单击",Cycle("受击类型",(int)incoming,kinds,n=>incoming=(Element)n)));
        var hp=F("生命上限",body.Hp);var atk=F("攻击",body.Atk);var def=F("防御",body.Def);
        var res=F("法抗",body.Res);var speed=F("基础攻速",body.Speed);
        var armor=F("敌防御",body.EnemyDef);var resist=F("敌法抗",body.EnemyRes);
        var enemy=F("敌生命上限",body.EnemyHp);var incomingAtk=F("敌攻击",body.EnemyAtk);
        var buff=F("面板加成 %",body.Buff);var mult=F("单段倍率 %",body.Scale);
        var hits=F("等额段数",body.Hits);var seconds=F("区间秒数",body.Seconds);
        foreach(var input in new[]{hp,atk,def,res,speed,choice})input.TextChanged+=(_,_)=>Edited();
        choice.TextChanged+=(_,_)=>{if(!fromLevels){buff.Clear();mult.Clear();hits.Clear();seconds.Clear();}};
        var profile=Stack();profile.Visibility=Visibility.Collapsed;
        if(source!=null){
            actions.Children.Add(Key("按练度填面板",()=>profile.Visibility=profile.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible));
            var top=Wrap();
            var phase=F("精英 0–"+(source.Levels.Length-1),grade,top);
            var level=F("等级",null,top);var favor=F("信赖 %",null,top);var rank=F("潜能 1–"+(1+source.Potential.Length),null,top);
            int equipment=0;
            var mods=new[]{"不带模组"}.Concat(source.Equip.Select(q=>q.Name)).ToArray();
            var type=Cycle("模组",0,mods,v=>equipment=v);
            top.Children.Add(Label("模组",type,170));
            var step=F("模组等级",null,top);var skill=F("携带技能",slot>0?slot:null,top);
            var mastery=F("技能等级 1–10",null,top);
            profile.Children.Add(Text("按实有练度填入，专一至专三填 8 至 10。不带技能或模组时，相关项留空。",12,s.Low));
            profile.Children.Add(Text(string.Join("    ",source.Skills.Select((z,i)=>(i+1)+" "+z.Name)),13,s.Ink));
            profile.Children.Add(top);
            profile.Children.Add(Key("带入基础属性",()=>{
                var p=source.At(Number(phase,"精英阶段")??-1,Number(level,"等级")??0,Number(favor,"信赖")??-1,Number(rank,"潜能")??0,
                    equipment,Number(step,"模组等级")??0,Number(skill,"技能")??0,Number(mastery,"技能等级")??0);
                fromLevels=true;
                var u=p.Body!;hp.Text=Num(u.Hp);atk.Text=Num(u.Atk);def.Text=Num(u.Def);res.Text=Num(u.Res);speed.Text=Num(u.Speed);
                role.Content=ActorSpec.Titles[Array.IndexOf(ActorSpec.Roles,p.Job)];job=p.Job;grade=p.Grade;
                choice.Text=u.Slot>0?u.Slot.ToString():"";fromLevels=false;
                buff.Clear();mult.Clear();hits.Clear();seconds.Clear();
                trace=summary.Text=p.Build;charge=p.Charge;
                Message("已带入基础属性。请另核天赋、特性，重填技能加成、倍率、段数与时长。");
                result.Children.Clear();profile.Visibility=Visibility.Collapsed;
            },true));
        }
        pane.Children.Add(profile);
        pane.Children.Add(summary);
        pane.Children.Add(Text("填写未受本组藏品加成的面板，敌方按关卡与难度修正后填写。空项表示待核，面板加成默认 0%，单段倍率默认 100%。",12,s.Low));
        pane.Children.Add(form);
        var scenario=Stack();scenario.Visibility=Visibility.Collapsed;
        Func<Situation> local=Scenario(scenario,name);
        TextBox? remainingSp=null,baseSp=null,deadlineSp=null;
        bool deployed=false,steady=false;
        if(selected!=null?RecoveryCheck.Candidate(selected):data.Held.Any(x=>RecoveryCheck.Candidate(x.Item))){
            var inputs=Wrap();
            scenario.Children.Add(Text("自然回技首开    /    在场干员可选填。请用未计本件的回速，目标从现在算起。",13,s.Ink,true));
            remainingSp=F("首开还差技力",null,inputs,112);
            baseSp=F("原回速 / 秒",null,inputs,112);
            deadlineSp=F("目标秒数（可空）",null,inputs,126);
            inputs.Children.Add(Label("实际部署",Cycle("首开部署",0,new[]{"待确认","本人已在场","暂未上阵"},i=>deployed=i==1),126));
            inputs.Children.Add(Label("回技条件",Cycle("首开条件",0,new[]{"待确认","持续自回，无叠加","锁技或叠加待核"},i=>steady=i==1),161));
            scenario.Children.Add(inputs);
            scenario.Children.Add(Text("仅估技力转好所需时间。锁技、变速、充能与多个同类增益不推算，开技能否命中还要看前摇。",12,s.Low));
        }
        OperatorSheet Sheet(){
            int v=Number(choice,"技能序号",3)??0;
            var sheet=new TestBody{Hp=Dec(hp,"生命"),Atk=Dec(atk,"攻击"),Def=Dec(def,"防御"),Res=Dec(res,"法抗"),Speed=Dec(speed,"攻速"),
                EnemyHp=Dec(enemy,"敌生命"),EnemyDef=Dec(armor,"敌防"),EnemyRes=Dec(resist,"敌法抗"),EnemyAtk=Dec(incomingAtk,"敌攻击"),
                Slot=v,Hit=hit,Incoming=incoming,Buff=Dec(buff,"面板加成"),Scale=Dec(mult,"倍率"),Hits=Number(hits,"等额段数",10000),Seconds=Dec(seconds,"区间秒数")};
            if(!sheet.Safe)throw new ArgumentException("请检查数值。生命、倍率、段数和秒数需为正，法抗上限 100，攻速范围 20 至 600。");
            return new OperatorSheet{Name=name,Job=job,Body=sheet,Build=trace,Grade=grade,
                Charge=v>0&&source!=null&&job==source.Job&&v<=source.Skills.Length?source.Skills[v-1].Type:
                    job==who.Job&&v==body.Slot?charge:""};
        }
        void Render()
        {
            result.Children.Clear();
            var record=Sheet();
            var subject=who with{Job=job,Branch=who.Job==job?who.Branch:"",Tile=who.Job==job?who.Tile:"",Charge=who.Job==job?who.Charge:null};
            var b=record.Body!;
            var actual=local() with{Skill=b.Slot==0?null:b.Slot};
            var items=data.Include(selected);var old=selected==null?Array.Empty<Owned>():data.Held.Where(x=>x.Item.Id!=selected.Id).ToArray();
            var current=RelicMath.Apply(items,subject,actual.With(items));
            var prior=RelicMath.Apply(old,subject,actual.With(old));
            var test=RelicMath.Compare(b,prior,current);
            var pad=Stack(Text(test.Lost?"生存预警   /   原可扛住，现会倒下":"对照    /    未计入  →  计入",15,test.Lost?s.Danger:s.Ink,true));
            var grid=Wrap();
            void Result(string label,decimal? before,decimal? after){
                if(before==null&&after==null)return;
                string Show(decimal? v)=>v==null?"待核":Delta.Fmt(v.Value);
                bool changed=before!=after;
                var value=Text(Show(before)+" → "+Show(after),14,changed?s.Ink:s.Text,true);
                grid.Children.Add(Label(label,value,161));
            }
            var x=test.Before;var y=test.After;
            Result("生命上限",x.Life,y.Life);Result("攻击",x.Attack,y.Attack);Result("防御",x.Defence,y.Defence);
            Result("法抗",x.Resistance,y.Resistance);Result("攻速",x.Speed,y.Speed);
            Result("单击伤害",x.Hit,y.Hit);Result("等额总伤",x.Total,y.Total);Result("区间 DPS",x.Average,y.Average);
            Result("单次承伤",x.Hurt,y.Hurt);Result("满血受击后",x.Remains,y.Remains);Result("可扛同等攻击次数",x.Survives,y.Survives);
            Result("敌方生命上限",x.EnemyLife,y.EnemyLife);Result("敌防",x.EnemyArmour,y.EnemyArmour);
            pad.Children.Add(grid);
            foreach(var text in test.Changes.Where(RelicMargin.Summary)){
                var extra=Text(text,13,s.Ink,true);
                extra.Uid="藏品 · 组合收益";
                pad.Children.Add(extra);
            }
            if(test.Changes.Length==0)pad.Children.Add(Text("当前已知参数下未算出变化，仍需看触发和缺项。",13,s.Low));
            if(test.Percent is decimal pct)pad.Children.Add(Text("本次单击 "+Delta.Sign(pct)+"%    ·    仅对所填目标",13,s.Hot));
            // Use the same conditional comparison as offers and recruitment. No hit count is inferred in the UI.
            foreach(var change in test.Changes.Where(z=>z.StartsWith("满血敌人按等额伤害、不计回复 · ",StringComparison.Ordinal))){
                var hitsLine=Text(change,13,s.Ink,true);
                hitsLine.Uid="藏品 · 满血等额击数";
                AutomationProperties.SetName(hitsLine,change);
                pad.Children.Add(hitsLine);
            }
            if(remainingSp!=null&&baseSp!=null&&deadlineSp!=null&&
                (remainingSp.Text.Trim()!=""||baseSp.Text.Trim()!=""||deadlineSp.Text.Trim()!="")){
                var eligible=data.Roster.Any(x=>x.Name==name&&x.Lineup&&!x.Away)&&job==who.Job;
                var pair=RecoveryCheck.First(subject,actual.Skill,eligible,deployed,steady,
                    Dec(remainingSp,"首开还差技力"),Dec(baseSp,"原回速"),Dec(deadlineSp,"目标秒数"),selected,prior,current);
                string note=pair!=null?RecoveryCheck.Text(pair):
                    "暂不报首开时间。请核实出战和实际部署、自然回复技能、本件触发条件、剩余技力及未加成回速。";
                var entry=Text(note,13,pair!=null?s.Ink:s.Hot,true);
                entry.Uid=pair!=null?"藏品 · 首开对照":"藏品 · 首开待核";
                AutomationProperties.SetName(entry,note);
                pad.Children.Add(entry);
            }
            foreach(var item in current.OrderByDescending(z=>z.Source.Id==selected?.Id).ThenByDescending(z=>z.Adverse)){
                var line=Text(item.Summary+(item.Partial?" · "+item.Source.Text:""),13,item.Adverse?s.Danger:s.Text);
                line.Uid="藏品 · 试算 "+item.Source.Id;
                pad.Children.Add(line);
            }
            if(selected!=null&&current.All(i=>i.Source.Id!=selected.Id))pad.Children.Add(Text(selected.Name+" · 不符合当前条件",13,s.Hot));
            if(test.Caveats.Length>0)pad.Children.Add(Text(string.Join("    /    ",test.Caveats),12,s.Low));
            result.Children.Add(Card(pad,test.Lost?s.Danger:s.Ink));
            Message("");
        }
        form.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler((_,_)=>result.Children.Clear()),true);
        form.AddHandler(Button.ClickEvent,new RoutedEventHandler((_,_)=>result.Children.Clear()),true);
        scenario.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler((_,_)=>result.Children.Clear()),true);
        scenario.AddHandler(Button.ClickEvent,new RoutedEventHandler((_,_)=>result.Children.Clear()),true);
        var row=Wrap(Key("试算前后",()=>{Render();result.UpdateLayout();result.BringIntoView();},true,"计算"),
            Key("设置战斗条件",()=>{scenario.Visibility=scenario.Visibility==Visibility.Collapsed?Visibility.Visible:Visibility.Collapsed;}));
        if(!locked)row.Children.Add(Key("面板用于本局",()=>{
            var pair=Sheet();state.Feedback="已关联本局候选。临时战斗条件未保存。";
            save(p=>p.Save(pair));
        },false,"保存面板"));
        if(!locked&&cache!=null)row.Children.Add(Key("清除本局面板",()=>save(p=>p.Profiles.RemoveAll(x=>x.Name==name))));
        pane.Children.Add(scenario);pane.Children.Add(row);pane.Children.Add(result);
        pane.Children.Add(Text("普通单段模型。满血承受一次攻击，未计护盾、治疗、闪避、复活、复杂天赋、索敌和触发时序。区间总伤按固定等额段数计算，不读取实时剩余生命。",12,s.Low));
        if(cache!=null)Render();
        return pane;
    }
}
