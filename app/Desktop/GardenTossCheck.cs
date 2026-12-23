namespace Tide;
public sealed partial class Shell
{
    static void CheckToss(Action<bool,string> check){
        Goods Silk()=>new("花-茧成绢","通宝");
        Goods shield=new("花-平沙之盾","通宝");
        Goods Cast(Goods item,int? basis)=>GardenToss.Note(GardenToss.Mark(item,true),basis);
        string Info(Goods coin,int? amount=999)=>GardenMoney.CoinInfo(coin,amount,amount);
        check(Enumerable.Range(0,10000).All(n=>GardenToss.Amount(Silk(),null,n).Contains("可得 "+Math.Min(99,n/4)+" 锭")),"茧成绢 · 每 4 锭向下取整，单次最多 99");
        check(Info(Cast(Silk(),395)).Contains("98 锭")&&Info(Cast(Silk(),396)).Contains("99 锭")&&Info(Cast(Silk(),9999)).Contains("99 锭"),"茧成绢 · 封顶边界与旧余额");
        check(Info(new Goods("花-火上之灶","通宝"),31).Contains("攻速 +45")&&Info(Cast(shield,15),1).Contains("75%"),"火上之灶和平沙之盾 · 以投出数折算");
        check(!Info(Silk() with{used=true}).Contains("可得")&&!Info(shield with{used=true}).Contains("4995"),"旧档不把当前余额当作投出时余额");
        check(Info(Cast(Silk(),0)).Contains("可得 0 锭")&&Info(Cast(Silk(),null)).Contains("未记"),"投出数的零与未记分开");
        check(Cast(shield,1000).Toss==null&&Cast(Silk(),10000).Toss==null&&Cast(Silk(),-1).Toss==null,"超界录入无效");
        var r=new Run{Floor=1};var g=GardenData.Info(r);g.Reserve=4;g.TossFee=1;
        NoteIngots(r,7);NoteShields(r,15);SetTickets(r,8,4);g.OverLife=12;g.OverHope=9;g.Candles=3;
        r.HudStats["目标生命值"]="18";r.HudStats["希望"]="12";
        r.Bag.AddRange(new[]{Cast(Silk(),31),Cast(Silk(),31),Cast(shield,15),new Goods("花-烽火台","通宝"),new Goods("藏品","收藏品",used:true)});
        var before=r.Bag.ToArray();
        check(GardenMoney.HasFlower(r)&&!GardenToss.Eligible(r,before,new[]{1,2,3})&&!GardenToss.Eligible(r,before,new[]{1,1})&&
              !GardenToss.Eligible(r,before,new[]{-1})&&!GardenToss.Eligible(r,before,new[]{3})&&!GardenToss.Eligible(r,before,new[]{4}),"留钱拒绝重复序号、非投出及不投出的通宝");
        r.Bag.Reverse(0,2);
        check(!GardenToss.Rethrown(r,before,new[]{1})&&g.TossFee==1&&r.Bag[0].used,"同值同名换位不保存旧表");
        r.Bag.Reverse(0,2);
        check(GardenToss.Quote(2,4).Contains("差 1")&&GardenToss.Quote(2,5).Contains("余 0")&&GardenToss.Quote(1,null).Contains("先核对")&&
              GardenToss.Cost(0)==0&&GardenToss.Cost(1)==1&&GardenToss.Cost(2)==5&&GardenToss.Cost(3)==null,"留钱 0 / 1 / 5，未知余额不报剩余");
        check(!GardenToss.Rethrown(r,before,new[]{0,1,2})&&r.Steps.Count==0&&GardenToss.Rethrown(r,before,new[]{1,2}),"最多保留两枚，非法组合无副作用");
        check(!r.Bag[0].used&&r.Bag[0].Toss==null&&GardenToss.Kept(r.Bag[1])&&GardenToss.Kept(r.Bag[2])&&r.Bag[4].used,"按实例位置留钱，非通宝不改");
        check(!GardenMoney.HasFlower(r)&&Info(r.Bag[1]).Contains("不再加锭")&&Info(r.Bag[1]).Contains("7 锭")&&Info(r.Bag[2]).Contains("75%"),"留钱带原数，不重复记分队票券或加锭");
        check(g.TossFee==null&&g.Reserve==4&&GardenData.Ticket(r)==null&&GardenMarket.Ingots(r)==null&&GardenMarket.Shields(r)==null&&
              GardenData.Hope(r)==null&&GardenData.Life(r)==null&&r.GoldOverride==7&&r.HudStats["票券"]=="8","重投后需重新核对资源，保留旧读数和预留");
        check(!GardenToss.Rethrown(r,before,new[]{1}),"旧重投操作不能重复提交");
        var q=JsonSerializer.Deserialize<Run>(JsonSerializer.Serialize(r))!;
        check(q.Bag.SequenceEqual(r.Bag)&&GardenToss.Kept(q.Bag[1])&&!JsonSerializer.Serialize(q.Bag[4]).Contains("Toss"),"钱盒存盘后留钱可回读，其他主题格式不变");
        check(GardenToss.Rethrown(q,q.Bag.ToArray(),new[]{1})&&GardenToss.Kept(q.Bag[1])&&!q.Bag[2].used&&q.Bag[1].Toss?.Basis==31,"二次留钱保留原数");
        check(GardenToss.Rethrown(q,q.Bag.ToArray(),Array.Empty<int>())&&!q.Bag[1].used&&q.Bag[1].Toss==null,"全重投清空留钱");
        var y=GardenToss.Gild(r.Bag[1],"引光");
        check(!y.used&&y.memo=="引光"&&y.Toss==null&&ReferenceEquals(GardenToss.Gild(r.Bag[1],""),r.Bag[1]),"附着新效果取消已投出与留钱，选择原项不变");
        check(!GardenToss.Gild(new Goods("花-界园行","通宝",used:true),"引光").used,"实拍界园行附着后失效");
        r.Bag.Add(new Goods("衡-庆丰收","通宝",memo:"相合",used:true));
        check(GardenMoney.HasFlower(r),"新投出的相合计花钱");
        r.Take(GardenExample(4));
        check(r.Bag.All(x=>x.type!="通宝"||!x.used&&x.Toss==null)&&!GardenMoney.HasFlower(r),"换图进残识清空投出状态");
        g.TossFee=2;r.Bag[1]=Cast(Silk(),40);GardenFlow.Invalidate(r);
        check(g.TossFee==null&&!r.Bag[1].used&&r.Bag[1].Toss==null,"手动定层同样清除当前投出");
    }
}
