using Bento.Strategy;
using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    internal record DispatchRow(string Name,string Consequence,bool Covered,bool OnTeam,bool CouldAdvance,bool Candle);
    internal record DispatchPlan(string Head,string Choice,string? Special,DispatchRow[] Rows,string? Suggestion);
    // A single roster omission at a time. Do not let a prediction mark a departure,
    // advance an ending, consume life or borrow any on-return income.
    internal static DispatchPlan Dispatch(Run r,Field planned,bool nearExit=false)
    {
        var road=OnRoad(r,planned);
        var active=road.Active.ToDictionary(BG.Identity,StringComparer.Ordinal);
        Absence[] main=road.Fit.CheckAbsences();
        var other=ReferenceEquals(road,planned)?null:planned.Fit.CheckAbsences().ToDictionary(a=>a.Id);
        var project=EndingRoute.Pending(r,r.Floor).FirstOrDefault(j=>j.Now.Accept("先行一步"));
        bool scroll=Catalog.Sui&&Carry(r,"无封长盒")&&!Carry(r,"云与漆");
        bool network=Catalog.Sami&&r.Floor is >=2 and <=4&&!Carry(r,"路网")&&
            (project?.Story.Id==3||r.BossGoal=="3"&&!EndingRoute.Active(r));
        bool tree=Black&&project?.Story.Id==3;
        string? special=tree?"三结局选「尝试探索树的源头」。派出者下层带回怦然信标和 2 希望，不进阶。信标使我方生命 −40%，敌方生命 +20%。":
            network?"三结局先核对「征求凛视的意见」。拿路网与派遣是不同选项，取得后再记楼层。":
            scroll?"「提请起盒」会入卷，无法按普通派遣下层归队。末狩只用卷内人，另核卷内外缺口。":
            project?.Now.Advice;
        string choice="普通分支不派可选「"+StayOption()+"」取 2 希望。";
        if(!Black&&special==null&&CompareBranch(r,null,0) is {} normal)
            choice=normal.Entry>0?"进格奖励另算。不派可选「"+StayOption()+"」再得 2 希望。":"若从当前余额不派，"+RestLine(normal);
        if(special!=null)choice="结局选项与普通派遣、补希望不能兼得。";
        choice+=Black?"「喙」已点亮时，普通派遣归来可带回随机加工品。":
            Catalog.Sui?(Life(r) is >=2?"「提请引烛」另耗 1 生命，归来时燃烛。":"没确认能付 1 生命并留命，先别引烛。"):
            Catalog.Sarkaz?"派出者下层归队。回来再核进阶、思绪和负荷。":
            "抗干扰归队时才补。迷境中派出，回原层不归队。";
        string Name(string id)=>active.GetValueOrDefault(id)??planned.Active.FirstOrDefault(n=>BG.Identity(n)==id)??id;
        string Loss(Absence a)=>a.Loss.Length==0?(a.Selected?"当前分工可维持":"未占拟上场席位"):
            a.Backup!=null?"待核后备 "+Name(a.Backup)+(a.Slot>0?" S"+a.Slot:"")+" 能否接替"+Join(a.Loss)+"，先核换人条件与代价":
            "少"+Join(a.Loss)+(a.Loss.Length>3?"等 "+a.Loss.Length+" 项":"");
        var rows=new List<DispatchRow>();
        foreach(var a in main)
        {
            var target=other?.GetValueOrDefault(a.Id);
            string name=Name(a.Id);
            var words=Loss(a);
            if(target!=null)words+="。目标关"+Loss(target);
            int phase=BG.Rank(r,name);
            bool ready=phase>=0&&a.PreservesCoverage&&target?.PreservesCoverage!=false&&
                a.Backup==null&&target?.Backup==null&&!OneBattle(r,name);
            bool crown=phase==1&&BG.Top(BG.Actors[name])==2;
            bool unlit=Catalog.Sui&&r.Garden?.Guests.Contains(a.Id)!=true;
            rows.Add(new(name,(phase<0?"精英待核。":"")+words,ready,a.Selected,crown,unlit));
        }
        bool shortTeam=road.Plan.Skills.Count<3||road.Active.Length<=3||road.Risk>=2||
            road.Plan.Strength.GetValueOrDefault(Role.Heal)<2||road.Plan.Strength.GetValueOrDefault(Role.Block)<2;
        bool verify=road.Unverified>0||road.Unknown.Length>0||VerifyFirst(r)||road.Active.Any(n=>OneBattle(r,n));
        bool separate=scroll||network;
        string? pick=shortTeam||verify||separate||r.Done?null:rows.Where(x=>x.Covered)
            .OrderBy(x=>x.OnTeam).ThenByDescending(x=>Black&&nearExit&&!tree&&x.CouldAdvance).ThenByDescending(x=>Catalog.Sui&&Life(r)>=2&&x.Candle)
            .ThenByDescending(x=>!Black&&x.CouldAdvance).Select(x=>x.Name).FirstOrDefault();
        string head=network?"先核对路网分支":scroll?"入卷与普通派遣分开核对":
            rows.Count==0?"先登记本局可用干员":verify?"先核实名单、精英和余额":
            shortTeam?"可用战力偏紧，先保留接线和治疗":
            pick!=null?"可先看"+pick+"，"+rows.First(x=>x.Name==pick).Consequence:
            "当前没找到不减分工的一人替换";
        return new(head,choice,special,rows.ToArray(),pick);
    }
}

public sealed partial class Shell
{
    UIElement DispatchPreview(Meal.Field field,bool compact,bool nearExit=false,bool treeOnly=false)
    {
        var p=Meal.Dispatch(run,field,nearExit);
        var card=V(WrapText("先行一步　·　"+p.Head,14,Skin.Accent,M(0,4)));
        if(p.Special!=null)card.Children.Add(WrapText(p.Special,13,Amber,M(0,3)));
        if(!treeOnly)card.Children.Add(WrapText(p.Choice,13,Skin.Light,M(0,3)));
        if(!compact){
            card.Children.Add(WrapText("每次只试一人。其他人保持当前技能，最多换入一名候补。这里只核对分工，输出量和站位仍要看现场。",12,Skin.Dim,M(0,4)));
            foreach(var item in p.Rows.OrderByDescending(x=>x.Name==p.Suggestion).ThenBy(x=>x.Covered))
                card.Children.Add(PickArt.With(PickArt.Face(item.Name,32),LunchLine(item.Name,item.Consequence,item.Name==p.Suggestion)));
        }
        return Boxed(card,Skin.Surface,0,10,M(0,6));
    }
}
