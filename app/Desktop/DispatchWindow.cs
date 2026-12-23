// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
namespace Tide;

internal static partial class LunchCoach
{
    // Only inspect the route the player is looking at. Even a fully open
    // path says nothing about the rewards or the squad on the next floor.
    internal sealed record Departure(int Step,int? FirstGuard,int? Battles,bool Last,bool Tree,bool Hold,string Advice);

    internal static Departure? DispatchWindow(Run r,Expedition e,Journey path,bool checkZone)
    {
        if(!Black||r.Done||ChainLocked(r)||VerifyFirst(r)||e.Floor!=r.Floor||r.Floor<=0)return null;
        var moves=path.Steps;
        if(moves.Any(x=>x.To<0||x.To>=e.Cells.Length||x.Land<0||x.Land>=e.Cells.Length))return null;
        int slot=Array.FindIndex(moves,m=>m.Kind==Place.Dispatch&&m.First&&!m.Uncertain&&
            e.Cells[m.To] is {Type:Place.Dispatch,Occupied:false,Done:false});
        if(slot<0)return null;
        int step=slot+1;
        var choice=moves[slot];
        var next=Chain(r);
        string lead="第 "+step+" 步  /  ";
        Departure Check(string reason)=>new(step,null,null,false,false,true,lead+reason);
        if(next.Conflict)return Check("先核对探险者和树源条件，别把派遣算成已经拿到信标。");
        if(checkZone||e.Reroll||moves.Take(step).Any(m=>m.Uncertain||m.Kind.IsUncertain()||m.Kind is Place.Portal or Place.Destiny))
            return Check("先核实沿途变化。派遣能否到达、何时回来都等新图再看。");
        if(moves.Take(slot).Any(m=>m.First&&(m.Kind.IsBattle()||e.Cells[m.To].Occupied||m.Targets!=0)))
            return Check("先打完前面的战斗或确认前置。到「先行一步」再按剩余人手重排。");
        if(choice.Energy<=0)return Check("此处行动力耗尽，先核对追猎和离场，暂别派人。");

        bool tree=next.Third&&!next.Beacon&&!next.Sent&&!next.Other&&e.Floor is >=2 and <=4&&
            ((choice.Targets&8)!=0||EndingRoute.Pending(r,e.Floor).Any(j=>j.Story.Id==3&&j.Now.Accept("先行一步")));
        if(next.Third&&!next.Beacon&&!next.Sent&&!tree)
            return Check("三结局信标未确认，先核对树源分支和所在层。");
        if(next.Other||choice.Targets!=0&&!tree)
            return Check("先核实结局选项，别把同一节点的派遣和补希望一起算。");
        bool opaque=false;
        int fights=0;
        int? guard=null;
        for(int i=step;i<moves.Length;i++){
            var m=moves[i];var c=e.Cells[m.To];
            if(m.Uncertain||m.Kind.IsUncertain()||m.Kind is Place.Portal or Place.Destiny or Place.Encounter or Place.Duel or Place.Dispatch
                ||c.Occupied||m.Targets!=0||c.Affected||m.Life is <=1){opaque=true;break;}
            if(m.Kind.IsBattle()&&(m.First||m.Kind==Place.Guardian)){
                guard??=i+1;fights++;
            }
        }
        bool exit=path.End is (Stop.Depart or Stop.Carry)&&path.ReachesExit&&path.Fog==0&&
            moves[^1].Kind is Place.Exit or Place.Shortcut;
        bool clear=exit&&!opaque&&fights==0&&e.Risk<2&&choice.Life is >1;
        string purpose=tree?"先核树源选项。信标和希望等归队后再核。":"";
        if(guard!=null)return new(step,guard,opaque?null:fights,false,tree,false,
            lead+purpose+"第 "+guard+" 步还要接战。"+(tree?"先找不影响承伤和治疗的替补。":"保住唯一接线、治疗和对空，缺人可以不派。"));
        if(!clear)return new(step,null,null,false,tree,true,
            lead+purpose+"后路还没确认安全，先保留战力，核清下一站再决定。");
        int gain=choice.Hope is int current&&e.Hope is int start?current-start:0;
        string compare=choice.Hope is int h&&gain>=0&&e.HopeCap is int cap&&e.Hope<=cap?
            "不派选「休息」，希望 "+h+"/"+(cap+gain)+" → "+(h+2)+"/"+(cap+gain+2)+"。":
            "也可不派人，休息得 2 希望。先核对到格余额。";
        return new(step,null,0,true,tree,false,
            lead+"到出口没有明牌战斗。"+(tree?purpose+"不要按普通进阶计算。":"可优先试派能进阶的替补。"+compare));
    }
}
