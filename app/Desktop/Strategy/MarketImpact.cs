// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using MB=Bento.Strategy.MerchantBudget;
namespace Bento.Strategy;

internal static partial class MarketMargin
{
    // Verified run fields only. This object never crosses a visit or a change of run.
    internal sealed record Facts(int? Hope,int Hard,Dictionary<string,int> Grades,string Gift="",string Wish="");
    internal static string Book(Benefit b)
    {
        if(!Known(b)||b.Parts.Length!=1||!b.Name.EndsWith(b.Theme==6?"-新典训":"-典训",StringComparison.Ordinal))return "";
        var p=b.Parts[0];
        if(p.key!="immediate_reward"||p.blackboard.Length!=2||p.N("count")!=1)return "";
        for(int i=1;i<ActorSpec.Roles.Length;i++){
            string role=ActorSpec.Roles[i];
            if(p.S("id")=="rogue_"+b.Theme+"_upgrade_ticket_"+role+(b.Theme==6?"_from_relic":"")&&
               b.Text.StartsWith("立即进阶一个【"+ActorSpec.Titles[i]+"】干员（不消耗希望）",StringComparison.Ordinal))return role;
        }
        return "";
    }
    static string ListOf(string[] names)=>string.Join("、",names.Take(4))+(names.Length>4?"等 "+names.Length+" 人":"");
    internal static string ClassNote(RelicShelf shelf,Benefit item,Facts? facts)
    {
        if(!Known(item)||shelf.Scene.Theme!=item.Theme||shelf.Has(item))return "";
        string shared=FieldLinks.SharedTip(item);
        if(shared!="")return shared;
        var role=Book(item);
        if(role!=""){
            string title=ActorSpec.Titles[Array.IndexOf(ActorSpec.Roles,role)];
            var pool=shelf.Roster.Where(a=>!a.Away&&shelf.Find(a.Name).Job==role&&shelf.Find(a.Name).Stars>=4)
                .OrderByDescending(a=>a.Lineup).ToArray();
            int Grade(NameTag q)=>facts?.Grades.GetValueOrDefault(q.Name,-1)??-1;
            var ready=pool.Where(x=>Grade(x)==1).Select(x=>x.Name+(x.Lineup?"":"（未确认出战）")).ToArray();
            if(ready.Length==0)return pool.Any(x=>Grade(x)<0)?
                "先核对"+title+"的精英阶段和可选名单。暂不算进阶收益。":
                "未找到可进阶的精一"+title+"。先招到合适人选，再核对典训。";
            return "可核对 "+ListOf(ready)+"。在进阶页确认一人后免希望，不新增队员。"+
                (item.Theme==6?"附加效果只给实际进阶者。":"");
        }
        var team=shelf.Scene.Team??Array.Empty<ActorSpec>();
        string[] Names(Func<ActorSpec,bool> match)=>team.Where(match).Select(a=>a.Name).Distinct().ToArray();
        string Match(string[] names,string effect,string role)=>team.Length==0?
            "未确认编队，先核对"+role+"。":names.Length==0?"已确认的出战干员中没匹配到"+role+"。先留钱，不为单件改队。":
            "按已确认编队，"+ListOf(names)+effect;
        if(item.Name=="古旧乐谱残章-γ"&&item.Parts.Length==2){
            if(item.Theme==5&&Direct(item)==3&&item.Parts.Any(p=>p.key=="char_attribute_mul"&&p.S("selector.buildable")=="ranged"&&p.N("atk")==0.1m)){
                string[] hit=Names(x=>x.Tile=="ranged");
                return hit.Length>0?"远程 "+ListOf(hit)+" 攻击力 +10%。":"远程单位攻击力 +10%，核对远程出战名单。";
            }
            if(item.Theme!=5&&Direct(item)==4&&item.Parts.Any(p=>p.key=="char_attribute_add"&&!p.Targeted&&p.N("attack_speed")==6))
                return team.Length==0?"我方单位攻速 +6，编队待核。":"编队 "+ListOf(Names(x=>true))+" 攻速 +6。";
        }
        if(item.Name=="折戟-浴血"&&item.Parts.Length==1&&item.Parts[0].Effect=="modify_sp[warrior]"&&item.Parts[0].N("sp")==2)
            return Match(Names(a=>a.Job=="warrior")," 攻击后获得 2 技力。先核对技能能否回技。","近卫");
        if(item.Name=="突击协议-散兵"&&item.Theme is 3 or 4&&item.Parts.Length==1&&item.Parts[0].key=="char_squad_attribute_mul"&&
           item.Parts[0].S("selector.profession")=="pioneer|warrior"&&item.Parts[0].N("def")==0.1m){
            var names=Names(x=>x.Job is "warrior" or "pioneer");
            return Match(names," 各加 "+(10*names.Length)+"% 防御，按 "+names.Length+" 人算。","先锋或近卫");
        }
        if(item.Name=="湖中神盾"&&item.Parts.Any(p=>p.Effect=="rogue_3_increasemaxhpwhenhavingshield"&&p.N("max_hp")==0.6m))
            return "护盾 +1。开战时仍有护盾才加 60% 最大生命，不能当即时治疗。";
        if(item.Name=="贪婪天平"&&item.Id=="rogue_4_relic_res_14")
            return "负荷超过 20 后，每进非战斗节点才得 3 锭。当前购物不预支。";
        if(item.Name=="坎诺特印记")return item.Theme==5?"通关时按持锭转投资余额，当前不加希望。":
            item.Theme is 3 or 4?"先看本笔实收。之后每次在行商购买或失与得交换加 1 希望。":"";
        return "";
    }
    internal static string Step(RelicShelf shelf,Benefit b,int? cash,int? paid)
    {
        if(cash is not (>=0 and <=9999)||paid is not (>=0 and <=9999)||paid>cash||shelf.Has(b)||
           shelf.Scene.Theme!=b.Theme||shelf.Missing.Length>0)return "";
        var notes=new List<string>();
        bool Have(string name)=>shelf.Held.Any(x=>x.Item.Name==name);
        if(b.Name=="金酒之杯"||Have("金酒之杯")){
            int start=Have("金酒之杯")?MB.Cup(cash)!.Value:0,end=MB.Cup(paid)!.Value;
            if(start!=end||b.Name=="金酒之杯")
                notes.Add("金酒攻速 +"+start+" → +"+end+(end==0?"，付后不足 5 锭。":"。"));
        }
        if(b.Theme==5&&(b.Name=="鲍老板的凭证"||Have("鲍老板的凭证"))){
            int start=Have("鲍老板的凭证")?cash.Value/3:0,end=paid.Value/3;
            if(start!=end||b.Name=="鲍老板的凭证")notes.Add("凭证提供的初始部署费 +"+start+" → +"+end+"。");
        }
        return string.Join(" ",notes);
    }
    internal static string Card(RelicShelf data,TeamRelics.Offer offer,Facts? facts,int echo=0)
    {
        var item=offer.Candidate.Item;
        if(!Known(item)||!offer.Confirmed||data.Has(item)||data.Scene.Theme!=item.Theme||offer.Price is not (>=0 and <=999))return "";
        var s=new MB.Shop(data.Scene.Theme,data.Scene.Coins,data.Reserve,Hope:facts?.Hope);
        var b=MB.Buy(s,offer.Price);
        if(b.Status!=MB.Outcome.Enough)return b.Need>0&&s.Cash is >=0?"保留 "+s.Reserve+" 锭后还差 "+b.Need+" 锭。":"";
        var parts=new List<string>();
        if(offer.Price>0&&Admin(item) is {} receipt&&data.Missing.Length==0){
            if(echo!=0)return "额外倍率和到账待核，先按标价留足随身锭。";
            if(receipt.Gold>0&&b.Final is {} paid&&paid+receipt.Gold<=999)
                parts.Add("先付 "+offer.Price+" 锭余 "+paid+"，另得 "+receipt.Gold+" 锭，到账后 "+(paid+receipt.Gold)+" 锭。");
        }
        if(Preview(s,facts?.Hard??0,data,item,offer.Price) is {} w)parts.Add(w.Explain);
        else if(Direct(item)>0)parts.Add("物品希望 +"+Direct(item)+"，实际到账后再算。");
        if(item.Id=="rogue_4_relic_res_4"&&item.Theme==4&&item.Name=="铭记的贺礼"&&
           RelicEconomy.Read(item) is {Weight:5}&&item.Parts.Length==1&&
           data.Missing.Length==0&&facts?.Gift is {Length:>0} gift)parts.Add(gift);
        string impact=ClassNote(data,item,facts);
        if(impact!="")parts.Add(impact);
        string step=Step(data,item,s.Cash,b.Final);
        // A small purchase can stay in the same band until its reward arrives.
        // The paid balance has already passed the reserve test above.
        if(offer.Price>0&&data.Missing.Length==0&&s.Cash is int cash&&
           b.Final is int left&&left<=cash&&RelicEconomy.RevealGold(item) is >0 and var reward){
            if(left+reward<=999&&data.Held.Any(x=>x.Item.Name=="金酒之杯"))
                step=$"金酒攻速  原 +{MB.Cup(cash)} → 付款后 +{MB.Cup(left)} → 到账后 +{MB.Cup(left+reward)}。";
            else if(step!="")step="仅扣标价，"+step;
        }
        if(step!="")parts.Add(step);
        return string.Join(" ",parts);
    }
}
