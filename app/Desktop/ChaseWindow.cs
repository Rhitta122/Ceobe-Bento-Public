// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;

namespace Tide;

internal static partial class ForestReturn
{
    const string Needle=P+"cargo_16",Sap=P+"artifact_3",Converted=P+"artifact_4";
    const string ExperienceCaution="追猎经验单独核对，结算前不预支升级希望。";

    internal static string ChaseEffects(IEnumerable<Goods> bag){
        if(Catalog.Topic!="blackflow")return "";
        var active=bag.Where(x=>!x.used&&x.Layers is not <=0&&x.type=="收藏品").ToArray();
        // An old name-only save can be matched. Conflicting IDs, duplicates
        // and overlapping quest stages cannot confirm a trigger.
        bool Has(string id){
            var item=Catalog.Items.FirstOrDefault(x=>x.id==id);
            if(item==null)return false;
            var group=active.Where(x=>x.id==id||x.name==item.name).Take(2).ToArray();
            return group.Length==1&&Key(group[0])==id;
        }
        string detail="";
        if(Has(Needle))detail+="每触发一次追猎，“鸡尾酒针”使全队干员攻速 +20。";
        if(Has(Sap)&&!active.Any(x=>x.id==Converted||x.name=="犬植浆"))
            detail+="带着植浆打完追猎才能拿到犬植浆。";
        bool detector=ConfirmedPartner(active,Detector,out _);
        bool seal=ConfirmedPartner(active,Seal,out bool hasSeal);
        if(detector)detail+="持有探测先锋完成追猎会再叠 1 层，下区初始行动力 −1。每层令猎犬proto生命和攻击力 +20%"+
            (seal?"，猎印同时给我方法抗 +10。":hasSeal?"。猎印记录待核，暂不计搭配。":"。");
        else if(Held(active,Detector))detail+="探测先锋记录重复或冲突，先核实层数与下区行动力代价。";
        return detail;
    }

    // Use the same movement and landing rules for both choices. Only compare
    // two concrete one-step outcomes. Never feed forecast loot into either search.
    internal static string Contrast(Expedition e,Journey current,bool checkZone,IEnumerable<Goods> bag){
        if(Catalog.Topic!="blackflow"||checkZone||e.Energy!=1||e.Rescue||e.NeedCrossing||e.Priority!=0||
           e.Mode is Intent.Preserve or Intent.Rush||e.Risk is <0 or >1||e.Life is not >0||e.Shield==null||
           e.Life+e.Shield<=3||e.Overloaded||e.Reroll||e.Breaks||e.LastFree||e.Drain!=0||
           e.Charge!=Toll.None||e.Cells.Any(c=>c.Target!=0))return "";
        bool hunting=e.Mode==Intent.Pursuit;
        bool Fits(Journey choice,bool chase){
            if(choice.Fog!=0||choice.Steps.Length!=1)return false;
            var step=choice.Steps[0];
            if(step.From!=e.Here||step.Land!=step.To||step.Price!=1||step.Restore!=0||step.Energy!=0||
               step.Uncertain||step.Targets!=0||step.To<0||step.To>=e.Cells.Length||
               step.Via is Gear.Randomizer or Gear.Express||step.Life!=e.Life||step.Shield!=e.Shield)return false;
            if(step.Via==Gear.Walk){
                if(!e.Roads.Any(r=>r.From==step.From&&r.To==step.To||r.BothWays&&r.To==step.From&&r.From==step.To))return false;
            }else if(step.Slot<0||step.Slot>=e.Parts.Length||e.Parts[step.Slot].Type!=step.Via||
                e.Parts[step.Slot].Left<1||e.Here<0||e.Here>=e.Cells.Length||
                !Travel.CanJump(step.Via,e.Cells[e.Here],e.Cells[step.To],step.Kind))return false;
            var cell=e.Cells[step.To];
            if(cell.Type!=step.Kind||cell.Affected||cell.Occupied||cell.Source)return false;
            return chase?choice.End==Stop.Pursuit&&step.Kind==Place.Fight&&step.First&&!cell.Done:
                choice.End==Stop.Depart&&step.Kind==Place.Exit||choice.End==Stop.Carry&&step.Kind==Place.Shortcut;
        }
        if(!Fits(current,hunting))return "";
        var other=RoutePlanner.Plan(e with{Mode=hunting?Intent.Balance:Intent.Pursuit},
            new SearchLimit(Width:0,Trials:1024,Horizon:1,UseRanker:false));
        if(other.Limited||!Fits(other.Best,!hunting))return "";
        var alt=other.Best.Steps[0];
        var cell=e.Cells[alt.To];
        string leg=LunchCoach.PartsNames[(int)alt.Via]+"到"+(cell.Row+1)+"行"+(cell.Column+1)+"列";
        if(hunting)return $"想避开两战，切到「均衡」。{leg}的"+(cell.Type==Place.Exit?"尽头":"小径")+"，直接转区。别把普通战和追猎奖励提前入账。";
        string effect=ChaseEffects(bag);
        return $"「主动追猎」可走另一边。{leg}，先争取普通战奖励，归零后再打追猎。"+
            (effect.Length==0?"":effect)+"两战没把握就走出口。"+ExperienceCaution;
    }
}
