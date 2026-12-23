// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bento.Strategy;

// Choices here describe a proposed sequence. A paid or skipped earlier step must
// already be reflected in the new balances. The same token cannot pay twice.
internal static class Reconstruction
{
    internal enum Pay { Done, Resource, Helm, Gift, Love, Loss }
    internal enum Priority { Even, Power, Team, Life }
    internal sealed record Stock(int? Signal,int? Coins,int? Hope,int HoldCoins,int HoldHope,
        bool Love,bool Helm,bool Gift,int First=1,Priority Protect=Priority.Even)
    {
        internal bool Valid=>Signal is not (<0 or >99)&&Coins is not (<0 or >9999)&&Hope is not (<0 or >9999)&&
            HoldCoins is >=0 and <=9999&&HoldHope is >=0 and <=9999&&First is >=1 and <=3&&Enum.IsDefined(Protect);
        internal bool Missing=>First==1&&!Signal.HasValue||First<=2&&!Coins.HasValue&&!Helm||!Hope.HasValue&&!Gift;
    }
    internal sealed record Allocation(Pay A,Pay B,Pay C,int? Signal,int? Coins,int? Hope)
    {
        internal Pay Step(int at)=>at switch{1=>A,2=>B,3=>C,_=>throw new ArgumentOutOfRangeException(nameof(at))};
        internal int Count(Pay kind)=>(A==kind?1:0)+(B==kind?1:0)+(C==kind?1:0);
        internal int Losses=>Count(Pay.Loss);
        // Protecting a specific line only breaks ties. No currency exchange rate.
        internal int Exposure(Priority key)=>key!=Priority.Even&&Step((int)key)==Pay.Loss?1:0;
        internal string Label(int at)=>Step(at) switch{
            Pay.Done=>"已过，按新读数",
            Pay.Resource=>at switch{1=>"付 3 抗干扰，余 "+Signal,2=>"付 50 锭，余 "+Coins,_=>"付 20 希望，余 "+Hope},
            Pay.Helm=>"交树痕之盔",Pay.Gift=>"交无垠赠礼",Pay.Love=>"交安玛的爱",
            _=>at switch{1=>"坍缩之种 · 我方攻击与生命 −15%",2=>"空间碎片 · 携带人数 −4",_=>"深度灼痕 · 目标生命上限 −12"}
        };
    }
    // Optional bounds belong to this calculation only. A seat in the squad
    // and a simultaneous deployment slot are different quantities.
    internal readonly record struct Bounds(int? Seats,int? Needed,int? Life,int? Minimum)
    {
        internal bool SeatKnown=>Seats is >0 and <=24;
        internal bool LifeKnown=>Life is >0 and <=999;
        internal bool TeamTest=>SeatKnown&&Needed is >0 and <=24;
        internal bool LifeTest=>LifeKnown&&Minimum is >0 and <=999;
        internal string Check(){
            if(Needed.HasValue&&!TeamTest)return "先核携带上限和必带人数（1 至 24）。";
            if(Minimum.HasValue&&!LifeTest)return "先核目标生命上限和要保留的上限（1 至 999）。";
            if(TeamTest&&Needed>Seats)return "目前就装不下必带人员，先调整名单。";
            if(LifeTest&&Minimum>Life)return "当前上限已低于要求，先核对底线。";
            return "";
        }
        internal int Broken(Allocation p){
            if(Check()!="")return 0;
            return (TeamTest&&p.B==Pay.Loss&&Seats-4<Needed?1:0)+
                (LifeTest&&p.C==Pay.Loss&&Life-12<Minimum&&Minimum>1?1:0);
        }
        internal string Label(Allocation p){
            var rows=new List<string>();
            if(p.A==Pay.Loss)rows.Add("我方攻击与生命 −15%");
            if(p.B==Pay.Loss)rows.Add(SeatKnown&&Seats>4?"携带 "+Seats+" → "+(Seats-4)+" 人":"携带 −4 人");
            if(p.C==Pay.Loss)rows.Add(LifeKnown?(Life>12?"目标生命上限 "+Life+" → "+(Life-12):"目标生命上限 −12，触及下限"):"目标生命上限 −12");
            return rows.Count==0?"不新增负面":string.Join("、",rows);
        }
        internal string Risk(Allocation p){
            if(Check()!="")return Check();
            var rows=new List<string>();
            if(TeamTest&&p.B==Pay.Loss&&Seats-4<Needed)rows.Add("装不下必带的 "+Needed+" 人");
            if(LifeTest&&p.C==Pay.Loss&&Life-12<Minimum&&Minimum>1)rows.Add("低于要保的 "+Minimum+" 点上限");
            return string.Join("、",rows);
        }
    }
    internal static Allocation[] Ranked(Stock s,Bounds limits)
    {
        var all=Plans(s);
        if(s.Missing||!limits.TeamTest&&!limits.LifeTest||limits.Check()!="")return all;
        // Preserve the explicit preference. Use the thresholds only where
        // the player has not distinguished two ways of taking the same loss.
        return all.OrderBy(p=>p.Losses).ThenBy(p=>p.Exposure(s.Protect)).ThenBy(limits.Broken).ToArray();
    }
    internal static Allocation[] Plans(Stock x)
    {
        if(!x.Valid)return Array.Empty<Allocation>();
        IEnumerable<Pay> Choices(int stage)
        {
            if(stage<x.First){yield return Pay.Done;yield break;}
            if(stage==2&&x.Helm)yield return Pay.Helm;
            if(stage==3&&x.Gift)yield return Pay.Gift;
            if(stage switch{1=>x.Signal>=3,2=>x.Coins>=50+x.HoldCoins,_=>x.Hope>=20+x.HoldHope})
                yield return Pay.Resource;
            if(x.Love)yield return Pay.Love;
            yield return Pay.Loss;
        }
        var plans=from a in Choices(1) from b in Choices(2) from c in Choices(3)
            let p=new Allocation(a,b,c,x.Signal-(a==Pay.Resource?3:0),
                x.Coins-(b==Pay.Resource?50:0),x.Hope-(c==Pay.Resource?20:0))
            where p.Count(Pay.Love)<=1
            orderby p.Losses,p.Exposure(x.Protect),p.Count(Pay.Love),p.Count(Pay.Resource)
            select p;
        return plans.ToArray();
    }
}

internal static class TripCost
{
    internal sealed record Stop(int? Actions,int? ToStore,int? Home,int? Pocket,int Held,int? Quote)
    {
        internal bool Valid=>Actions is not (<0 or >999)&&ToStore is not (<0 or >999)&&Home is not (<0 or >999)&&
            Pocket is not (<0 or >9999)&&Held is >=0 and <=9999&&Quote is not (<0 or >9999);
        internal int? Spare=>Valid?Actions-ToStore-Home:null;
        internal int? Left=>Valid?Pocket-Quote:null;
        internal bool? Enough=>Valid&&Quote==0?true:Left is int left?left>=Held:null;
        internal bool? Escape=>Spare is int n?n>=0:null;
    }

    // A proposed price does not modify confirmed balances or spend the user's reserve.
    internal sealed record Ink(int? Coins,int Reserve,int? Price)
    {
        internal int? Left=>Coins is >=0 and <=9999&&Price is >=0 and <=30&&Reserve is >=0 and <=999?Coins-Price:null;
        internal bool? Fits=>Price==0&&Reserve is >=0 and <=999?true:Left is int n?n>=Reserve:null;
    }
}
