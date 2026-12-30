// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;

namespace Bento.Strategy;

// Stored decisions and manual fields only. No OCR buffer, in-battle switch or candidate list goes here.
public sealed class StoredItem
{
    public string Id {get;set;}="";
    public int? Stacks {get;set;}
    public bool Used {get;set;}
    public string[] Owners {get;set;}=Array.Empty<string>();
}
public sealed class OperatorSheet
{
    public string Name {get;set;}="";
    public string Job {get;set;}="";
    public string Build {get;set;}="";
    public string Charge {get;set;}="";
    public TestBody? Body {get;set;}
    public int? Grade {get;set;}
    public bool Valid=>Name!=null&&Name.Length is >0 and <=48&&Name.Trim()==Name&&!Name.Any(char.IsControl)&&
        Build!=null&&Build.Length<=500&&!Build.Any(char.IsControl)&&ActorSpec.Roles.Contains(Job)&&
        Charge is "" or "INCREASE_WITH_TIME" or "INCREASE_WHEN_ATTACK" or "INCREASE_WHEN_TAKEN_DAMAGE" or "8"&&
        (Body==null||Body.Safe)&&Grade is null or >=0 and <=2;
}
public sealed class Locker
{
    public List<string> Main {get;set;}=new();
    public void Pin(string name)
    {
        if(!Main.Remove(name))Main.Add(name);
    }
    public List<StoredItem> Stock {get;set;}=new();
    public List<OperatorSheet> Profiles {get;set;}=new();
    public bool Valid(int theme)=>Main is {Count:<=500}&&Main.All(p=>!string.IsNullOrEmpty(p)&&p.Length<=48&&!p.Any(char.IsControl))&&Main.Distinct().Count()==Main.Count&&Stock is {Count:<=380}&&Profiles is {Count:<=500}&&
        Profiles.All(p=>p!=null&&p.Valid)&&Profiles.Select(p=>p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==Profiles.Count&&
        Stock.All(x=>x!=null&&x.Id!=null&&x.Id.Length<=60&&Owned.Safe(x.Id,x.Owners)&&x.Id.StartsWith("rogue_"+theme+"_",StringComparison.Ordinal)&&
            x.Id.All(c=>c>='0'&&c<='9'||c>='a'&&c<='z'||c=='_')&&x.Stacks is null or >=0 and <=999)&&
        Stock.Select(x=>x.Id).Distinct().Count()==Stock.Count;
    public OperatorSheet? Saved(string name)=>Profiles.FirstOrDefault(p=>StringComparer.OrdinalIgnoreCase.Equals(p.Name,name));
    public void Save(OperatorSheet p)
    {
        if(!p.Valid)throw new ArgumentException("面板参数超出范围");
        var old=Saved(p.Name);
        if(old!=null)Profiles.Remove(old);
        Profiles.Add(p);
    }
    public void Set(Benefit row,bool own,int? count=null)
    {
        var keep=Stock.FirstOrDefault(t=>t.Id==row.Id&&!t.Used)?.Owners??Array.Empty<string>();
        Stock.RemoveAll(x=>x.Id==row.Id);
        if(own)Stock.Add(new StoredItem{Id=row.Id,Stacks=count,Owners=keep});
    }
}
public sealed record NameTag(string Name,bool Lineup=false,bool Away=false,int? Skill=null,Role Work=Role.None)
{
    // Ephemeral. No inference from the displayed level, skill, formation slot or rarity.
    internal int UpgradeRank {get;init;}=-1;
    internal string UpgradeJob {get;init;}="";
}
public sealed record ItemChoice(Benefit Item,int? Price=null);
public sealed class RelicShelf
{
    public readonly Benefit[] Catalog;
    public readonly NameTag[] Roster;
    public readonly ActorSpec[] All;
    public readonly Locker Cache;
    public readonly Owned[] Held;
    public readonly string[] Missing;
    public readonly Situation Scene;
    public readonly int Reserve;
    public readonly string Target;
    public readonly Role Need;
    public readonly bool Full;
    readonly Dictionary<string,Benefit> id;
    readonly Dictionary<string,Benefit> names;
    readonly Dictionary<string,ActorSpec> people;
    public RelicShelf(Benefit[] source,ActorSpec[] directory,Locker? book,IEnumerable<NameTag> roster,
        Situation context,int reserve=0,string target="",Role needs=Role.None,bool full=false,
        IEnumerable<StoredItem>? stock=null,IEnumerable<string>? unlisted=null)
    {
        Catalog=source.Where(b=>b.Theme==context.Theme).ToArray();
        id=Catalog.ToDictionary(k=>k.Id);names=Catalog.ToDictionary(k=>k.Name);
        Roster=roster.GroupBy(r=>r.Name,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).ToArray();
        Cache=book!=null&&book.Valid(context.Theme)?book:new Locker();
        people=directory.ToDictionary(p=>p.Name,StringComparer.OrdinalIgnoreCase);
        foreach(var who in Roster)if(!people.ContainsKey(who.Name))people.Add(who.Name,new(who.Name));
        foreach(var p in Cache.Profiles)if(!people.ContainsKey(p.Name))people.Add(p.Name,new(p.Name));
        All=people.Keys.Select(Find).ToArray();
        var take=(stock??Cache.Stock).Where(x=>!x.Used).GroupBy(x=>x.Id,StringComparer.Ordinal).ToArray();
        Missing=take.Where(g=>!id.ContainsKey(g.Key)).Select(g=>g.Key).Concat(unlisted??Array.Empty<string>()).Distinct().ToArray();
        Held=take.Where(g=>id.ContainsKey(g.Key)).Select(g=>new Owned(id[g.Key],
            g.Select(x=>x.Stacks).Distinct().Count()==1?g.First().Stacks:null){
                Owners=g.Count()==1&&Owned.Safe(g.Key,g.First().Owners)?g.First().Owners.ToArray():Array.Empty<string>()
            }).ToArray();
        var actors=Roster.Where(r=>r.Lineup&&!r.Away).Select(x=>Find(x.Name)).ToArray();
        Scene=(context with {Team=actors.Length>0?actors:null}).With(Held);
        Reserve=reserve;Target=target;Need=needs;Full=full;
    }
    public Benefit? Item(string key)=>id.TryGetValue(key,out var rule)||names.TryGetValue(key,out rule)?rule:null;
    public ActorSpec Find(string name)
    {
        var source=people.TryGetValue(name,out var p)?p:new ActorSpec(name);
        var set=Cache.Saved(name);
        if(set==null)return source;
        var edited=source.Job!=""&&set.Job!=""&&source.Job!=set.Job;
        string[]? charge=edited?null:source.Charge;
        if(set.Charge!=""&&set.Body?.Slot is >0 and <=3){
            var values=new[]{"","",""};
            for(int i=0;i<values.Length;i++)values[i]=charge!=null&&i<charge.Length?charge[i]:"";
            values[set.Body.Slot-1]=set.Charge;charge=values;
        }
        return source with{Job=set.Job==""?source.Job:set.Job,Branch=edited?"":source.Branch,
            Tile=edited?"":source.Tile,Charge=charge};
    }
    public bool Has(Benefit b)=>Held.Any(o=>o.Item.Id==b.Id);
    // Explicitly free drop only. Paid offers must go through Choose, including reserve.
    public string[] OnPickup(Benefit b){
        if(b.Theme!=Scene.Theme||!id.TryGetValue(b.Id,out var known)||known!=b)return Array.Empty<string>();
        var change=RelicEconomy.Read(b);
        if(change==null)return Array.Empty<string>();
        if(Has(b))return new[]{"已记入背包，不重复计算取得时的收益。"};
        var notes=new List<string>();
        var after=RelicEconomy.Project(Scene,change,Scene.Coins,notes);
        RelicEconomy.GoldBands(Held,Scene.Coins,after.Coins,notes);
        return notes.ToArray();
    }
    public int? Slot(string name)=>Roster.FirstOrDefault(r=>r.Name==name)?.Skill
        ??(Cache.Saved(name)?.Body?.Slot is >0 and <=3?Cache.Saved(name)!.Body!.Slot:null);
    public Owned[] Include(Benefit? pick,int? layers=null){
        if(pick==null||pick.Theme!=Scene.Theme)return Held;
        var sample=Held.FirstOrDefault(o=>o.Item.Id==pick.Id)??new Owned(pick);
        return Held.Where(h=>h.Item.Id!=pick.Id).Concat(new[]{sample with{Stacks=layers??sample.Stacks}}).ToArray();
    }
    public RelicDraft.Estimate? Evaluate(string name,int? skill,int? grade=null,bool rental=false)
    {
        var set=Cache.Saved(name);
        bool different=set?.Grade!=null&&grade!=null&&set.Grade!=grade;
        var env=Scene with{Skill=skill,KnownRank=grade,At=rental?new StageFacts{Who=name,Emergency=true}:null};
        var estimate=RelicMath.ForTicket(Held,Find(name),env,different?null:set?.Body,skill);
        if(estimate==null)return null;
        var changes=estimate.Changes.AsEnumerable();
        if(different)changes=changes.Concat(new[]{"券面精英阶段不同，不套用已存数值"});
        if(Missing.Length>0)changes=changes.Concat(new[]{"有 "+Missing.Length+" 项未对齐，仅作提示"});
        return estimate with{Changes=changes.Distinct().ToArray(),Incomplete=estimate.Incomplete||Missing.Length>0};
    }
    public Influence Focus(Benefit item,string name,Situation? scene=null,int? layers=null)
    {
        var items=Include(item,layers);
        var env=(scene??Scene).With(items);
        return RelicEffect.Resolve(items.FirstOrDefault(x=>x.Item.Id==item.Id)??new(item,layers),
            Find(name),env with{Skill=env.Skill??Slot(name),KnownRank=env.KnownRank??Roster.FirstOrDefault(x=>x.Name==name)?.UpgradeRank});
    }
    public Bench Compare(string name,TestBody body,Benefit? pick,Situation? scene=null,int? layers=null)
    {
        var all=Include(pick,layers);var before=pick==null?Array.Empty<Owned>():Held.Where(x=>x.Item.Id!=pick.Id).ToArray();
        var env=(scene??Scene) with{Skill=body.Slot>0?body.Slot:Slot(name)};
        return RelicMath.Compare(body,RelicMath.Apply(before,Find(name),env.With(before)),
            RelicMath.Apply(all,Find(name),env.With(all)));
    }
    public TeamRelics.Pick[] Choose(TeamRelics.Offer[] options,Situation? preview=null)
    {
        var crew=Roster.Select(r=>{
            bool? active=r.Away?false:Scene.Team==null?null:r.Lineup;
            return new TeamRelics.Teammate(Find(r.Name),r.Work,active,Cache.Main.Contains(r.Name),
                Cache.Saved(r.Name)?.Body,Slot(r.Name)){KnownRank=r.UpgradeRank};
        }).ToArray();
        var picks=TeamRelics.Choose(preview??Scene,crew,Held,options,Need,Reserve);
        if(Missing.Length>0)
            return picks.Select(x=>x.Immediate?x with{Priority=TeamRelics.Tier.Check,Why="有未匹配的持有物，先核对净收益"}:x).ToArray();
        return picks;
    }
    public static string Line(RelicDraft.Row? row,bool detail=false)
    {
        if(row?.Effect is not {} e||e.Items.Length==0)return "";
        var ranked=e.Items.OrderByDescending(p=>p.HpPct<0||p.AttackPct<0||p.DefPct<0||p.SpeedPoints<0||p.Res<0)
            .ThenByDescending(p=>p.Effective).ToArray();
        var words=new List<string>();
        if(detail)words.Add(row.Caption+"  ·  "+row.Why);
        else if(row.Change!=0||row.OldRank!=row.Rank)words.Add(row.Caption);
        else words.Add(row.Why);
        words.AddRange(ranked.Take(detail?ranked.Length:1).Select(z=>z.Detail));
        if(!detail&&ranked.Length>1)words.Add("另 "+(ranked.Length-1)+" 项可展开");
        if(e.Changes.Length>0)words.Add(string.Join("   ",detail?e.Changes:e.Changes.Take(4)));
        if(e.LostSurvival)words.Add("满血承受设定攻击后倒下");
        return string.Join("\n",words.Distinct());
    }
}
