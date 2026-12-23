// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Linq;
namespace Bento.Strategy;

internal static class GardenCost
{
    internal static string Condition(Benefit b)
    {
        if(b.Theme!=5||!b.Text.Contains("99及以上")||
           !b.Parts.Any(p=>p.key=="global_buff_normal"&&p.N("cost")==99))return "";
        return (b.Id,b.Name) switch{
            ("rogue_5_relic_richg_4","奔兽战车")=>"生命和阻挡加成",
            ("rogue_5_relic_richg_5","驮垒")=>"目标点周围的反隐和命中削弱",
            ("rogue_5_relic_richg_7","“苍桐”")=>"下一次全场打击的触发时点",
            _=>""
        };
    }
    internal readonly record struct Test(int Now,int Limit,int Cost)
    {
        internal int? Left=>Now>=Cost?Now-Cost:null;
        internal int Floor=>99+Cost;
        internal int MaxPrice=>Limit-99;
        internal bool Retains=>Left>=99;
        internal string Hint {
            get{
                if(Cost>Limit)return "卡面报价超过费用上限，等满也无法直接部署。";
                string first=Left is int n?$"部署后 {Now} → {n} 费。":$"现在还差 {Cost-Now} 费才能部署。";
                if(Retains)return first+"仍在 99 费档，可再花 "+(Left-99)+" 费。";
                if(Limit<99)return first+"当前上限不足 99，先核对关卡限制。";
                if(Floor>Limit)return first+"保档须有 "+Floor+" 费，等满仍少 "+(Floor-Limit)+
                    "。可换 "+MaxPrice+" 费以内的部署，或预备回费。";
                return first+"若来得及，等到 "+Floor+" 费再下，还差 "+(Floor-Now)+" 费可保档。";
            }
        }
    }
    internal static Test? Check(Benefit item,int? now,int? cap,int? price)
    {
        if(Condition(item)==""||now is not (>=0 and <=999)||cap is not (>=0 and <=999)||
           price is not (>=0 and <=999)||cap<now)return null;
        return new(now.Value,cap.Value,price.Value);
    }
}
