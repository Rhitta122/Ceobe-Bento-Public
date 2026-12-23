// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;

namespace Bento.Strategy;

// Optional, fully local projection. Empty metadata is a supported state.
public sealed class Growth
{
    public string Name {get;set;}="";
    public string Id {get;set;}="";
    public string Job {get;set;}="";
    public string Branch {get;set;}="";
    public string Tile {get;set;}="";
    public int Stars {get;set;}
    public decimal[][][] Levels {get;set;}=Array.Empty<decimal[][]>();
    public decimal[][] Favor {get;set;}=Array.Empty<decimal[]>();
    public decimal[][] Potential {get;set;}=Array.Empty<decimal[]>();
    public Equipment[] Equip {get;set;}=Array.Empty<Equipment>();
    public Move[] Skills {get;set;}=Array.Empty<Move>();
    public Talent[] Talents {get;set;}=Array.Empty<Talent>();
    public ActorSpec Actor=>new(Name,Job,Branch,Tile,Stars,Skills.Select(m=>m.Type).ToArray());
    public sealed class Equipment
    {
        public string Ref {get;set;}="";
        public string Name {get;set;}="";
        public string Icon {get;set;}="";
        public int Level {get;set;}
        public int Phase {get;set;}
        public decimal[][] Steps {get;set;}=Array.Empty<decimal[]>();
    }
    public sealed class Move
    {
        public string Name {get;set;}="";
        public string Type {get;set;}="";
        public int Phase {get;set;}
        public decimal[][] Prices {get;set;}=Array.Empty<decimal[]>();
        public static string Mechanism(string type)=>type switch{
            "INCREASE_WITH_TIME"=>"自然回复","INCREASE_WHEN_ATTACK"=>"攻击回复",
            "INCREASE_WHEN_TAKEN_DAMAGE"=>"受击回复","8"=>"被动 / 特殊",_=>"回技待核"};
    }
    public sealed class Talent
    {
        public string Slot {get;set;}="";
        public string Name {get;set;}="";
        public int Phase {get;set;}
        public int Level {get;set;}
        public int Rank {get;set;}
    }
    public int Max(int phase)=>phase>=0&&phase<Levels.Length?(int)Levels[phase][1][0]:0;
    public OperatorSheet At(int phase,int level,int trust,int rank,int equip,int step,int skill,int mastery)
    {
        if(Max(phase)==0||level<1||level>Max(phase))throw new ArgumentException("精英阶段或等级不符");
        if(trust is <0 or >200||rank<1||rank>1+Potential.Length)throw new ArgumentException("信赖或潜能不符");
        if(equip<0||equip>Equip.Length||step<0||equip==0&&step!=0)throw new ArgumentException("先确认模组");
        if(skill<0||skill>Skills.Length||mastery<0||skill==0&&mastery!=0)throw new ArgumentException("先确认技能");
        var details=new List<string>{$"精 {phase} Lv.{level} · 信赖 {trust}% · 潜能 {rank}"};
        static decimal Point(decimal[][] f,int j,decimal t)=>f[0][j]+(f[1][j]-f[0][j])*t;
        var basis=new decimal[5];
        var ratio=Max(phase)>1?(level-1m)/(Max(phase)-1m):0;
        for(int j=0;j<5;++j){
            decimal baseStat=Point(Levels[phase],j+1,ratio);
            decimal favor=Point(Favor,j+1,Math.Min(trust,100)/100m);
            basis[j]=Math.Round(baseStat,0,MidpointRounding.AwayFromZero)+Math.Round(favor,0,MidpointRounding.AwayFromZero)
                +Potential.Take(rank-1).Sum(x=>x[j]);
        }
        if(equip!=0){
            var item=Equip[equip-1];
            if(phase<item.Phase||phase==item.Phase&&level<item.Level||trust<100||step<1||step>item.Steps.Length)
                throw new ArgumentException($"该模组需精 {item.Phase} Lv.{item.Level}、满信赖加成及有效模组等级");
            details.Add(item.Name+" Lv."+step+" · 仅面板属性");
            for(int j=0;j<5;++j)basis[j]+=item.Steps[step-1][j];
        }
        string charge="";
        if(skill!=0){
            var m=Skills[skill-1];
            if(phase<m.Phase||mastery<1||mastery>m.Prices.Length||mastery>(phase==0?4:phase==1?7:10))
                throw new ArgumentException("技能或专精未解锁");
            var lv=m.Prices[mastery-1];charge=m.Type;
            string cost=lv[1]>0?" · 初始 "+Delta.Fmt(lv[0])+" / 消耗 "+Delta.Fmt(lv[1]):"";
            string span=lv[2]>0?" · "+Delta.Fmt(lv[2])+" 秒":"";
            details.Add(m.Name+(mastery>7?" 专"+(mastery-7):" Lv."+mastery)+" · "+Move.Mechanism(charge)+cost+span);
        }
        var names=Talents.Where(t=>rank>=t.Rank&&(phase>t.Phase||phase==t.Phase&&level>=t.Level))
            .GroupBy(t=>t.Slot).Select(g=>g.OrderBy(t=>t.Phase).ThenBy(t=>t.Level).ThenBy(t=>t.Rank).Last().Name).Distinct();
        if(names.Any())details.Add("天赋另核 "+string.Join(" / ",names));
        if(ratio is >0 and <1||trust is >0 and <100)details.Add("中间等级按区间插值，取整以实际面板为准");
        var b=new TestBody{Hp=basis[0],Atk=basis[1],Def=basis[2],Res=basis[3],Speed=basis[4],Slot=skill};
        if(!b.Safe)throw new ArgumentException("基础属性需要手填");
        return new OperatorSheet{Name=Name,Job=Job,Build=string.Join(" · ",details),Body=b,Charge=charge,Grade=phase};
    }
}
