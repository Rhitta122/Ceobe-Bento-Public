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
    static int? Number(TextBox field,string name,int high=999)
    {
        string raw=field.Text.Trim();
        if(raw=="")return null;
        if(!int.TryParse(raw,NumberStyles.None,CultureInfo.InvariantCulture,out var n)||n<0||n>high)
            throw new ArgumentException(name+"请填 0 至 "+high+" 的整数，未知可留空");
        return n;
    }
    StackPanel ItemTitle(Benefit b)
    {
        var row=Stack(Text((data.Has(b)?"持有中":observed.Contains(b)?"画面候选 · 未记入":"取得前预览")+"    /    "+b.Scope,12,s.Ink,true),
            Text(b.Name,23,s.Text,true),Text(b.Text,15,s.Text));
        Tide.PickArt.Lead(row,Tide.PickArt.Relic(b,58),2);
        if(observed.Contains(b)&&observed.Count(p=>RelicNames.Series(p.Name)==RelicNames.Series(b.Name))>1)
            row.Children.Add(Text("同系列有多个等级。这里只试算当前选项，请先核对后缀再确认。",13,s.Hot,true));
        var tag=Text(b.Access,12,s.Low);tag.ToolTip=b.Id;row.Children.Add(tag);return row;
    }
    void Offer(Benefit item,int? price,bool shop=false)
    {
        if(data.Has(item))throw new ArgumentException("已持有这件藏品，先核对是否已消耗或交换。");
        if(state.Selection.Count>=12&&state.Selection.All(o=>o.Candidate.Item.Id!=item.Id))
            throw new ArgumentException("请先移除上一组候选。每次可比较 12 件。");
        bool marked=state.Selection.Any(o=>o.Candidate.Item.Id==item.Id&&o.RequiredForGoal);
        if(visitRevision!=state.Revision)throw new ArgumentException("候选已更新，请重新查看。");
        state.RemoveOffer(item.Id);
        state.Inspect(item.Id,shop);
        state.Selection.Add(new(new Owned(item),price,RequiredForGoal:marked));Go(1,"",item.Id);
        Message("已加入本次比较，背包和余额保持不变。");
    }
    void Confirm(Benefit b,bool add,int? layers)
    {
        if(locked)throw new ArgumentException("当前为回看，无法改动本局。");
        if(visitRevision!=state.Revision)throw new ArgumentException("这组候选已经结束，请重新查看。");
        if(!add)state.Filter=0;
        state.Key=b.Id;
        state.Feedback=add?"已确认持有。锭数与希望请按游戏余额更新。":"已停止计入。可用撤销恢复。";
        store(b,add,layers);
    }
    UIElement Forward()
    {
        if(selected is not {} b)return Text("先在左侧选一件藏品。");
        var page=ItemTitle(b);var actions=Wrap();var held=data.Held.FirstOrDefault(q=>q.Item.Id==b.Id);
        var qty=Input(held?.Stacks?.ToString()??"","本件已核层数",3);
        bool editable=b.Layered&&!b.Parts.Any(p=>p.key=="layer_relic_owned"||p.blackboard.Any(t=>t.key=="stack_by_res"));
        if(editable){
            qty.Width=72;qty.Margin=new(0,0,10,5);actions.Children.Add(Text("已核层数   ",12,s.Hot,false,6));actions.Children.Add(qty);
        }
        if(held==null)actions.Children.Add(Key("比较免费掉落",()=>Offer(b,0),true,"加入比较"));
        if(!locked&&held==null)actions.Children.Add(Key("确认已获得",()=>Confirm(b,true,Number(qty,"层数")),false,"确认已获得"));
        if(!locked&&held!=null){
            if(editable)actions.Children.Add(Key("更新层数",()=>Confirm(b,true,Number(qty,"层数")),true));
            actions.Children.Add(Key(b.Grant is >=9 and <=14?"从记录移除":"已消耗或换出",()=>Confirm(b,false,null),false,"换出"));
        }
        actions.Children.Add(Key("试算前后",()=>Go(3),held!=null));
        if(TeamRelics.ToolNote(b,data.Held) is {Length:>0} device)
            page.Children.Add(Text(device,14,s.Hot,true,5));
        page.Children.Add(actions);
        if(held!=null&&GardenCost.Condition(b) is {Length:>0} condition)page.Children.Add(CostPreview(b,condition));
        if(data.Missing.Length>0)page.Children.Add(Text("已记入但当前资料未匹配 "+data.Missing.Length+" 项。请补充资料或核对背包。",12,s.Hot));
        if(RelicMargin.Flask(b)>0){
            var count=Input("","已有热水壶数量",3);count.Width=72;count.Margin=new(0,0,8,5);
            var preview=Text("只比较多拿一件的收益。试算不改背包和余额。",13,s.Low);
            preview.Uid="藏品 · 再拿一件";
            var more=Key("再拿一件",()=>{
                var n=Number(count,"已有热水壶数量");
                if(held!=null&&n==0)throw new ArgumentException("已记录持有热水壶，请核对件数。");
                preview.Text=RelicMargin.Repeat(b,n);
                preview.Foreground=n==null||n>=100?s.Hot:s.Ink;
                Message("");
            });
            count.TextChanged+=(_,_)=>{
                preview.Text="核对目前的热水壶件数，再点「再拿一件」。";
                preview.Foreground=s.Low;
            };
            page.Children.Add(Card(Stack(Wrap(Text("已有热水壶   ",13,s.Low,false,6),count,more),preview),s.Ink));
        }
        if(b.Grant>0){
            var names=held?.Owners??Array.Empty<string>();
            string target=names.Length==0?"尚未确认归属":string.Join("、",names);
            var notice=Stack(Text("实际获得加成    /    "+target,14,s.Hot,true),
                Text(held==null?"获得并核对对象后，可按姓名记录。选中候选不会分配加成。":
                    "只记录本件实际生效的对象。更换前请先点原姓名取消。",13,s.Low));
            if(b.Grant is >=9 and <=14&&held!=null){
                bool paused=held.Stacks==0&&names.Length==0;
                var status=Text(paused?"暂不推给下一张券。核实领取者后点「分给」，若确认还未使用可恢复预览。":
                    names.Length>0?"只算已核对的领取者。此件不再推给下张券。":
                    "游戏里显示「已使用」时，核对原领取者。姓名不清可暂停预览，避免给下一张券重复算。",
                    13,paused?s.Hot:s.Text,true,4);
                status.Uid="藏品 · 单人归属";
                notice.Children.Add(status);
                if(!locked&&names.Length==0&&held.Stacks is null or 0 or 1){
                    notice.Children.Add(Key(paused?"确认未使用，恢复预览":"已用或待核，暂停预览",()=>{
                        if(visitRevision!=state.Revision)throw new ArgumentException("本次预览已更新，请先核对。");
                        state.Key=b.Id;
                        state.Feedback=paused?"已恢复下张券预览，未指定领取者。":"已暂停下张券预览，藏品仍保留。";
                        store(b,true,paused?null:0);
                    },paused,"核对单人状态"));
                }
            }
            if(!locked&&held!=null&&designate!=null){
                var people=Wrap();
                foreach(var n in names.Concat(data.Roster.Where(t=>b.Fits(data.Find(t.Name))).Select(t=>t.Name)).Distinct()){
                    bool already=held.Assigned(n);
                    people.Children.Add(Key((already?"取消  ":"分给  ")+n,()=>{
                        if(!already&&names.Length>=b.MaxOwners)throw new ArgumentException("本件最多 "+b.MaxOwners+" 人。请先取消原有归属。");
                        var chosen=already?names.Where(q=>q!=n).ToArray():names.Concat(new[]{n}).ToArray();
                        designate(b,chosen);
                    },already,"归属 "+n));
                }
                if(people.Children.Count==0)notice.Children.Add(Text("请先录入已招干员并核对职业。",13,s.Hot));else notice.Children.Add(people);
            }
            page.Children.Add(Card(notice,s.Hot));
        }
        if(b.ExitZone){
            page.Children.Add(Card(Stack(Text("区域效果   /   对敌生效",16,s.Hot,true),
                Text("取得后部署费用上限提高 15 点。当前费用达到 99 时，核对敌人是否进入蓝点周围 12 格。",14,s.Text,false,6),
                Text("在「试算前后 → 设置战斗条件」填写当前部署费用和敌人位置。命中率降低不能保证躲过下一击。",13,s.Low,false,6)),s.Hot));
            return page;
        }
        var pickup=data.OnPickup(b);
        if(pickup.Length>0){
            var details=Stack(Text(held==null?"免费取得试算":"取得时的效果",16,s.Hot,true));
            foreach(var part in pickup)details.Children.Add(Text(part,14,s.Text,false,4));
            if(held==null)details.Children.Add(Text("商店购买请填入标价再比较。确认获得只记录背包，余额以游戏为准。",12,s.Low,false,6));
            page.Children.Add(Card(details,s.Hot));
            return page;
        }
        if(b.OnlyFlow||b.Tool||b.Career&&!b.Actors){
            page.Children.Add(Card(Stack(Text(b.Tool?"按道具使用":"看资源与选择时机",16,s.Hot,true),
                Text("此类作用单独列出，不把希望、费用或席位当作个人伤害加成。",13,s.Low)),s.Hot));
            return page;
        }
        var seen=new List<string>();
        var ordered=data.Roster.OrderBy(x=>x.Away).ThenByDescending(x=>x.Lineup).ThenByDescending(x=>data.Cache.Main.Contains(x.Name)).ToArray();
        var effects=ordered.Select(t=>(tag:t,e:data.Focus(b,t.Name))).ToArray();
        string[] apply=effects.Where(x=>x.e.Relevant).Select(x=>x.tag.Name).ToArray();
        page.Children.Add(Text("本局   /   "+(ordered.Length==0?"尚未记入已招名单":apply.Length+" 人相关，含待核与触发")+"    ·    "+data.Target,14,s.Ink,true,9));
        foreach(var item in effects){
            var r=item.tag;var influence=item.e;
            if(!influence.Relevant){seen.Add(r.Name);continue;}
            string name=r.Name;
            var line=Stack(Text(Place(r)+"   /   "+data.Find(name).Summary+(r.Skill is >0?"   S"+r.Skill:"")+
                    (influence.Adverse?"    有代价":""),15,influence.Adverse?s.Danger:s.Text,true),
                Text(influence.Summary,14,influence.Adverse?s.Hot:s.Text));
            Tide.PickArt.Lead(line,Tide.PickArt.Face(name,46,r.Skill),2);
            var sheet=data.Cache.Saved(name)?.Body;
            bool matched=sheet!=null&&(sheet.Slot==0||r.Skill==null||sheet.Slot==r.Skill);
            if(matched||influence.Amount(Stat.Speed)>0||influence.Amount(Stat.Attack)>0){
                var report=data.Compare(name,matched?sheet!:new TestBody(),b);
                if(report.Changes.Length>0)line.Children.Add(Text(string.Join("     ",report.Changes),13,report.Lost?s.Danger:s.Ink,true));
                if(report.Caveats.Any(z=>z.Contains("叠加待核")))line.Children.Add(Text("部分同类加成叠加待核",12,s.Hot));
                if(report.Caveats.Any(z=>z.Contains("攻速条件待核")))line.Children.Add(Text("先核对当前锭数、实编或触发条件，再算攻速。",12,s.Hot));
            }
            var tools=Wrap(Key("试算",()=>Go(3,name)),Key("反查",()=>Go(2,name)));
            if(!locked&&!r.Away)tools.Children.Add(Key(data.Cache.Main.Contains(name)?"取消主力":"标为主力",()=>save(p=>p.Pin(name)),false,"主力 "+name));
            line.Children.Add(tools);page.Children.Add(Card(line,influence.Adverse?s.Danger:r.Lineup?s.Ink:s.Low));
        }
        if(seen.Count>0)page.Children.Add(Text("未匹配当前选择条件    "+string.Join("、",seen),13,s.Low));
        var tail=Stack();
        var expand=Key("查看全部相关干员",()=>{
            tail.Children.Clear();
            var full=data.All.Select(x=>(x.Name,e:data.Focus(b,x.Name))).Where(x=>x.e.Relevant).ToArray();
            foreach(var group in full.GroupBy(p=>p.e.Lane)){
                tail.Children.Add(Text(group.Key+"   /   "+group.Count(),14,s.Ink,true,8));
                tail.Children.Add(Text(string.Join("、",group.Select(q=>q.Name)),13));
            }
            if(full.Length==0)tail.Children.Add(Text("当前目录中未匹配，仍可核对原说明。",13,s.Low));
        },false,"展开全体");
        page.Children.Add(Text("查看范围为当前资料和手填名单。已招、编队与实际在场分别计算。",12,s.Low, false,9));
        page.Children.Add(expand);page.Children.Add(tail);return page;
    }
    UIElement Inverse()
    {
        if(state.Who=="")return Text("从左侧选择一名干员。也可先在本局招募里填写名字。",15);
        var actor=data.Find(state.Who);
        var pane=Stack(Text("逆向查询    /    "+chapter,12,s.Ink,true),Text(actor.Summary,22,s.Text,true));
        Tide.PickArt.Lead(pane,Tide.PickArt.Face(actor.Name,55),2);
        var cmd=Wrap(Key("试算全部已持有",()=>{selected=null;state.Key="";Go(3,actor.Name);},true,"总面板"));
        if(!locked&&data.Roster.Any(z=>z.Name==actor.Name&&!z.Away))
            cmd.Children.Add(Key(data.Cache.Main.Contains(actor.Name)?"取消主力":"标为主力",()=>save(p=>p.Pin(actor.Name))));
        pane.Children.Add(cmd);
        var owned=data.Held.Select(o=>data.Focus(o.Item,actor.Name)).Where(x=>x.Relevant&&x.Mode!=Channel.Utility).OrderByDescending(x=>x.Adverse).ToArray();
        pane.Children.Add(Text("持有中    "+owned.Length+" 项相关",15,s.Ink,true,10));
        if(owned.Length==0)pane.Children.Add(Text("当前已记的持有物中，暂时没有可确认的匹配项。",13,s.Low));
        foreach(var x in owned){
            var effect=Stack(Text(x.Summary,14,x.Adverse?s.Danger:s.Text,true));
            Tide.PickArt.Lead(effect,Tide.PickArt.Relic(x.Source,40));
            if(x.Terms.Length==0||x.Partial)effect.Children.Add(Text(x.Source.Text,13,s.Low));
            effect.Children.Add(Key("试算这一件",()=>Go(3,actor.Name,x.Source.Id)));
            pane.Children.Add(Card(effect,x.Adverse?s.Danger:s.Ink));
        }
        var available=data.Catalog.Where(b=>!data.Has(b)&&!b.Tool&&!b.OnlyFlow)
            .Select(b=>data.Focus(b,actor.Name)).Where(p=>p.Relevant&&p.Mode!=Channel.Utility)
            .OrderByDescending(p=>p.Mode==Channel.Direct&&p.Terms.Length>0&&!p.Partial).ThenBy(x=>x.Mode).ToArray();
        var rest=Stack();
        void AddRows(int start){
            foreach(var x in available.Skip(start).Take(15)){
                var label=x.Terms.Length>0?x.Value:x.Action+" · "+x.Source.Text;
                rest.Children.Add(Wrap(Tide.PickArt.Relic(x.Source,32),Key(x.Source.Name,()=>Go(0,"",x.Source.Id),false,"反查 "+x.Source.Id),
                    Text(x.Lane+"   "+label,13,x.Adverse?s.Danger:s.Low,false,4)));
            }
            if(start+15<available.Length){
                var more=Key("继续查看",()=>{rest.Children.RemoveAt(rest.Children.Count-1);AddRows(start+15);});
                rest.Children.Add(more);
            }
        }
        pane.Children.Add(Text("尚未记入    "+available.Length+" 项含条件与待核",14,s.Ink,true,10));
        pane.Children.Add(Text("不代表本局能获得。按名称进入取得前预览，触发条件单独核对。",12,s.Low));
        AddRows(0);pane.Children.Add(rest);return pane;
    }
}
