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
    UIElement Market()
    {
        if(combatLocked)return Stack(Text("已保护证据",20,s.Ink,true),Text("本战不能离开。获得与收益仍可在藏品页手动核对，战后再比较购物。",14,s.Text));
        string cash=data.Scene.Coins?.ToString()??"待核";
        var pane=showLadder?Stack(Text("全图鉴梯度    /    "+data.Target,16,s.Text,true)):
            Stack(Text("本次选择    /    "+data.Target,12,s.Ink,true),Text("按当前队伍选藏品",21,s.Text,true),
            Text("持有 "+cash+" 锭    预留 "+data.Reserve+" 锭    ·    掉落按免费，商店请填当前实价。",13,s.Low));
        pane.Children.Add(LadderTools());
        pane.Children.Add(Outing());
        if(showLadder)return BrowseLadder(pane);
        bool dropsOnly=state.Selection.All(x=>!state.FromShop(x.Candidate.Item.Id));
        var advice=state.Selection.Count==0?Array.Empty<RelicLadder.Line>():
            RelicLadder.RankSelection(data,state.Selection.ToArray(),hopeGap,growth,forecast,dropsOnly);
        if(!locked&&data.Scene.Theme==4&&purchase?.Wish is {Length:>0} trade&&state.Selection.Count==3&&
            state.Selection.All(x=>x.Confirmed&&x.Price==0&&!data.Has(x.Candidate.Item))&&
            state.Selection.Select(x=>x.Candidate.Item.Id).Distinct().Count()==3){
            var compare=Text(trade,14,s.Hot,true);
            compare.Uid="美愿 · 全拿与留路";
            pane.Children.Add(Card(compare,s.Hot));
        }
        TextBox? editing=null;
        if(selected is {} b)
        {
            var offer=state.Selection.FirstOrDefault(x=>x.Candidate.Item.Id==b.Id);
            bool quoted=offer!=null&&state.FromShop(b.Id);
            var price=Input((quoted||offer?.Price is >0)?(offer?.Price?.ToString()??""):"","商店价格",4);
            if(!quoted&&offer?.Price==0)editing=price;
            price.Width=84;price.Margin=new(0,0,8,6);
            var buttons=Wrap(Key("免费掉落",()=>Offer(b,0),!quoted&&(offer?.Price is null or 0),"免费掉落"),
                Text("    锭   ",13,s.Low,false,6),price,Key(offer==null?"按标价比较":"改标价",()=>Offer(b,Number(price,"标价",9999),true),quoted||offer?.Price>0,"标价比较"),
                Key("查看对象",()=>Go(0,"",b.Id)));
            if(!data.Has(b)&&!locked)buttons.Children.Add(Key("确认已获得",()=>Confirm(b,true,null),false,"确认已获得"));
            var block=Stack(Text(b.Name+(data.Has(b)?"  ·  已持有":""),16,s.Text,true),Text(b.Text,13,s.Low));
            Tide.PickArt.Lead(block,Tide.PickArt.Relic(b,50),2);
            // Keep the selected actor's marginal change visible above the fold, even in the HUD.
            var line=advice.FirstOrDefault(x=>x.Pick.Entry.Candidate.Item.Id==b.Id);
            if(line!=null){
                var p=line.Pick;
                var person=p.People.Where(x=>x.Place is "主力" or "出战"&&x.Changes.Any(RelicMargin.Summary))
                    .OrderByDescending(x=>x.Contributes).ThenByDescending(x=>x.Place=="主力").FirstOrDefault();
                if(person!=null){
                    string cost=offer?.Price is >0?offer.Price+" 锭"+(p.Remaining>=0?"，购后 "+p.Remaining+" 锭":""):offer?.Price==null?"标价待核":quoted?"标价 0 锭":"免费";
                    var label=Text(line.Label+"   /   "+cost+"    "+person.Name+"    "+person.Changes.First(RelicMargin.Summary),14,Tone(line.Grade),true,2);
                    label.Uid="藏品 · 当前净值";
                    string original=price.Text;string caption=label.Text;
                    price.TextChanged+=(_,_)=>{
                        bool dirty=price.Text.Trim()!=original;
                        label.Text=dirty?"标价有改动。点击改标价后更新净值，下方仍按原条件比较。":caption;
                        label.Foreground=dirty?s.Hot:Tone(line.Grade);
                    };
                    block.Children.Add(Tide.PickArt.With(Tide.PickArt.Face(person.Name,30),label,7));
                }
            }
            block.Children.Add(buttons);
            pane.Children.Add(Card(block,s.Ink));
        }
        pane.Children.Add(Text("本组  "+state.Selection.Count+" / 12    ·    各项与当前持有单独对照。确认已获得只记背包。",12,s.Low));
        if(observed.Any(b=>!data.Has(b))){
            pane.Children.Add(Key("核对画面候选  "+ObservedCount,()=>{state.Filter=2;state.Query="";Draw();},false,"确认画面候选"));
        }
        if(state.Selection.Count==0){
            pane.Children.Add(Text("依次选左侧藏品，点击「免费掉落」或填标价加入比较。尚未选择时不会改变抓位。",15,s.Text,false,9));return pane;
        }
        pane.Children.Add(LadderSummary(advice));
        if(!locked&&dropsOnly&&state.Selection.Count==2&&RelicLadder.FreeChoice(data,advice,hopeGap) is {Length:>0} pick){
            var why=Text(pick,14,s.Text,true);
            why.Uid="藏品 · 希望与席位";
            if(editing is {} input)
                input.TextChanged+=(_,_)=>why.Text=string.IsNullOrWhiteSpace(input.Text)?pick:
                    "正在填写标价。请先点「改标价」，再按商店实价比较。";
            pane.Children.Add(Card(why,s.Hot));
        }
        if(advice.Any(r=>r.Pick.Entry.Price>0)&&data.Scene.Coins==null)
            pane.Children.Add(Text(data.Scene.Theme==5?"先在资源页核实随身锭，票券单独结算。":"先核对随身锭，再看付款后的余额。",13,s.Hot));
        else if(advice.Length>0&&advice.All(r=>r.Pick.Entry.Price>0)&&!advice.Any(MarketMargin.Priority))
            pane.Children.Add(Text("本组先留钱。若下一战缺关键位，先核对能立即补位的商品和券面。",13,s.Hot));
        foreach(var row in advice){
            var choice=row.Pick;
            var itm=choice.Entry.Candidate.Item;
            var color=Tone(row.Grade);
            string sign=row.Label;
            string cost=choice.Entry.Price switch{0 when state.FromShop(itm.Id)=>"标价 0 锭",0=>"免费",null=>"标价待核",_=>choice.Entry.Price+" 锭"};
            string remain=choice.Remaining is >=0&&choice.Entry.Price>0?"   购后 "+choice.Remaining+" 锭":"";
            bool pending=row.Grade is RelicLadder.Band.Check or RelicLadder.Band.Risk or RelicLadder.Band.Blocked;
            string reach=choice.Coverage==0?"":pending?"     潜在匹配 "+choice.Coverage+" 人":
                "     主力受益 "+choice.CoreCount+" 人     与职责匹配 "+choice.Coverage+" 人";
            var headline=Text(sign+"    /    "+itm.Name,16,color,true);
            headline.Uid="藏品 · 本组梯度 "+itm.Id;
            var block=Stack(headline,Text(row.Reason,14,s.Text,true),
                Text(cost+remain+reach,13,s.Low));
            Tide.PickArt.Lead(block,Tide.PickArt.Relic(itm,56),3);
            if(!locked&&Tide.LunchCoach.LookAhead(data,choice.Entry) is {Length:>0} opening){
                var cue=Text(opening,13,s.Ink);cue.Uid="藏品 · 首放 "+itm.Id;block.Children.Add(cue);
            }
            string facts=MarketMargin.Card(data,choice.Entry,purchase);
            if(facts.Length!=0){
                var note=Text(facts,13,s.Ink);note.Uid="藏品 · 试算 "+itm.Id;block.Children.Add(note);
            }
            if(choice.People.Length==0)block.Children.Add(Text(itm.Text,13,s.Text));
            int visible=row.ProjectedGrowth?0:4;
            foreach(var warn in choice.Notices.Take(visible))block.Children.Add(Text(warn,13,s.Hot));
            var links=choice.People.OrderByDescending(l=>l.Contributes).ThenBy(l=>l.Place switch{"主力"=>0,"出战"=>1,"已招待定"=>2,_=>3}).ToArray();
            void Show(TeamRelics.Link link){
                string detail=link.Detail;
                var person=data.Roster.FirstOrDefault(t=>t.Name==link.Name);
                string place=person?.Away==true?"暂离":link.Place;
                block.Children.Add(Tide.PickArt.With(Tide.PickArt.Face(link.Name,30),Text(place+"   "+link.Name+"    "+detail,13,link.Contributes?s.Text:s.Low,link.Contributes,3),8));
                if(link.Changes.Length>0){
                var gains=Text(string.Join("    ",link.Changes),13,s.Ink);
                gains.Uid="藏品 · 收益 "+itm.Id+" "+link.Name;
                block.Children.Add(gains);
            }
            }
            foreach(var person in links.Take(visible))Show(person);
            var tools=Wrap(Key("详情",()=>Go(0,"",itm.Id)),Key("移除候选",()=>{
                state.RemoveOffer(itm.Id);Draw();},false,"移除候选 "+itm.Id));
            bool marked=choice.Entry.RequiredForGoal;
            tools.Children.Add(Key(marked?"取消结局前置":"确认是结局必需品",()=>{
                int index=state.Selection.FindIndex(o=>o.Candidate.Item.Id==itm.Id);
                if(index<0)return;
                state.Selection[index]=state.Selection[index] with{RequiredForGoal=!marked};
                Draw();
                Message(marked?"已取消前置标记。":"仅在本组候选中优先。未记录获得，也未标记结局进度。");
            },marked,"前置 "+itm.Id));
            if(links.Length>visible||choice.Notices.Length>visible)tools.Children.Add(Key(row.ProjectedGrowth?"查看触发条件":"展开其余",()=>{
                foreach(var person in links.Skip(visible))Show(person);
                foreach(var msg in choice.Notices.Skip(visible))block.Children.Add(Text(msg,13,s.Hot));
                tools.Children.RemoveAt(tools.Children.Count-1);
            }));
            block.Children.Add(tools);
            pane.Children.Add(Card(block,color));
        }
        pane.Children.Add(Key("离店并清空本组候选",()=>{
            if(visitRevision!=state.Revision)throw new ArgumentException("这组候选已变动，请重新核对。");
            if(leaveShop!=null){leaveShop();return;}
            state.ClearOffers();hopeGap=null;previewRows=null;Go(1);Message("已清空候选，持有和余额未变。");
        },false,"清空本组候选"));
        return pane;
    }
}
