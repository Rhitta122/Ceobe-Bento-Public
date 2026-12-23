namespace Tide;

public sealed partial class Shell
{
    static void BandChecks(Action<bool,string> check){
        CheckViewRoutes(check);
        var blank=new Run();
        check(!JsonSerializer.Serialize(blank).Contains("GardenBandId")&&GardenBand.Selected(blank)==0&&
            GardenBand.Extra(blank,4)==null&&!GardenBand.Change(blank,5),"分队 · 旧档不增字段，其他规则不默认天师府");
        foreach(int n in Enumerable.Range(1,4)){
            var profile=Catalog.Items.Single(q=>q.id==GardenBand.Ids[n]);
            check(profile.type=="分队"&&profile.name==(n==1?"花团锦簇分队":"天师府分队")&&
                (n==1||profile.desc.Contains("安全的角落")&&profile.desc.Contains(n==4?"+2":"+1"))&&
                (n!=4||profile.desc.Contains("所有拾遗、传说、杂疑、祸乱节点")),"分队 · 国服规则编号 "+n);
            var r=new Run{Difficulty=18};var b=GardenExample(1);r.Take(b);
            var g=GardenData.Info(r);
            g.ThirdChosen=true;g.Exchanges=3;
            GardenStash.Capacity(r,2);GardenStash.Store(r,"caster");
            var sig=b.Signature();
            check(GardenBand.Change(r,n)&&GardenBand.Selected(r)==n&&!g.ThirdChosen&&g.Exchanges==3&&g.Flower==(n==1)
                &&GardenStash.Current(r).Length==1&&GardenStash.Slots(r)==null&&b.Signature()==sig,"分队 · 保留实际券和交换次数，重核上限 "+n);
            var back=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(r))!;
            check(GardenBand.Selected(back)==n&&!GardenBand.Change(back,n)&&back.Map?.Signature()==sig,
                "分队 · 保存读回档位 "+n);
            bool exact=true;
            for(int f=0;f<=10;f++){
                int? expected=f<1||f>8||n==1?null:n==2?f==2||f==4?1:0:n==3?1:2;
                if(GardenBand.Extra(r,f)!=expected)exact=false;
            }
            check(exact,"分队 · 入境加成核对内外层与档位 "+n);
            check(GardenBand.Entrance(r,b,0)&&GardenBand.Entrance(r,b,2)==(n>1)&&!GardenBand.Entrance(r,b,3)&&
                !GardenBand.Entrance(r,b,-1)&&!GardenBand.Entrance(r,b,9999),"分队 · 奇境与角落，指点不算入口 "+n);
            var inner=GardenExample(3);r.Take(inner);
            var before=GardenData.Candle(r,inner);
            int loot=10;var note=GardenBand.Clue(r,inner,loot);
            check((before==GardenData.Candle(r,inner))&&(note.Contains("另有 1 处同类")&&!note.Contains("最后一处"))== (n==4)&&
                GardenBand.Outline(r,inner).Contains("亮线可查")== (n==4)&&GardenPlan.Explain(r,inner,18).Value==0,
                "分队 · 入境不重复加火，只有最高档核对分类奖励，无伺烛客不推祸乱 "+n);
            check(GardenBand.Clue(r,inner,6).Contains("若核实这是最后一处")== (n==4),"分队 · 只有一处亮格时仍要手核 "+n);
            inner.Garden!.Weak=new[]{loot};
            check(GardenBand.Clue(r,inner,loot)==""&&!GardenPlan.LitOptions(inner).Contains(loot),
                "分队 · 轮廓弱不计入收尾的可查列表 "+n);
            inner.Garden.Notice=true;
            check(GardenBand.Outline(r,inner)==""&&GardenPlan.Best(r,inner).Count==0,"分队 · 改写状态不计 "+n);
            check(GardenBand.Change(r,n==1?4:1)&&r.Garden!.Flower==(n!=1)&&(r.GardenBandId==null)==(n!=1),
                "分队 · 花队天师府互斥 "+n);
            r.Done=true;check(!GardenBand.Change(r,0),"分队 · 结束不改 "+n);
        }
        var gate=GardenExample(1);var testRun=new Run{Difficulty=18};testRun.Take(gate);
        GardenBand.Change(testRun,4);testRun.Garden!.Aim=GardenBand.Seek;
        gate.nodes[4].type="安全的角落";
        SetTickets(testRun,8,1);
        var order=GardenPlan.Best(testRun,gate);
        check(order[0].First==4&&order[0].Cost==0&&order[0].Why.Contains("可在此入境")&&
            order.Any(t=>t.First==0&&t.Cost==3),"进残识 · 角落与奇境同级优先不花票，保留合法纵移");
        GardenBand.Change(testRun,1);
        check(GardenPlan.Best(testRun,gate).First().First==0,"进残识 · 花队的角落不能作入口");
        SetTickets(testRun,3,1);
        check(!GardenPlan.Best(testRun,gate).Any(t=>t.First==0),"进残识 · 纵移不动用预留");
        gate.nodes[4].type="先行一步";gate.nodes[9].type="安全的角落";GardenBand.Change(testRun,3);
        var possible=GardenPlan.Best(testRun,gate).First();
        check(possible.First==4&&possible.Next==9&&possible.Cost==0,"进残识 · 只找再往前一步有实线的入口");
        gate.nodes[9].type="未知";
        check(GardenPlan.Best(testRun,gate).All(z=>GardenBand.Tier(testRun,gate,z)==0),"进残识 · 未知不当作入口");
        testRun.Garden.Aim="走结局";gate.nodes[4].type="安全的角落";
        check(GardenPlan.Best(testRun,gate).All(z=>GardenBand.Tier(testRun,gate,z)==0),"进残识 · 不覆盖结局优先级");
        var coin=new Goods("花-载道远","通宝"){memo="受引"};
        check(GardenMoney.CoinInfo(coin,null,null).Contains("受引可能多投")&&
          GardenMoney.CoinInfo(coin,null,null).Contains("界园投出后"),"通宝 · 受引载道远不预支随机额外次数");
    }
}
