// SPDX-License-Identifier: AGPL-3.0-only
using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;
namespace Tide;

internal static partial class LunchCoach
{
    // Current CN Sarkaz. Older runs predating the second expansion lack
    // 烟花之手. Do not learn a priority from their final reward screen.
    internal enum WishKind { Check, Hand, Disk, Cup, Toy, King, Lord, Unknown }
    internal sealed record Wish(WishKind Kind,string Name,string Why,int? Threshold=null)
    {
        internal string Line=>Name+(Why!=""?" · "+Why:"");
    }
    sealed record WishBranch(string Suffix,string Hand,string[] Jobs,int Disk=0,string Book="");
    static readonly WishBranch[] WishOrder={
        new("hand_6","轰鸣之手",new[]{"aoesniper","phalanx","bombarder"}),
        new("hand_4","久居之手",new[]{"stalker","merchant","geek"},4,"锈刃-久居"),
        new("hand_5","奥秘之手",new[]{"corecaster","primcaster","ritualist"}),
        new("hand_7","烟花之手",new[]{"fastshot","loopshooter","shotprotector"}),
        new("hand_3","波纹之手",new[]{"splashcaster","chain","funnel"},3,"断杖-波纹"),
        new("legacy_165","扣挠之手",new[]{"slower","underminer","blessing"}),
        new("hand_1","掠食之手",new[]{"pioneer","charger","tactician"},1,"钝爪-掠食"),
        new("hand_2","裂岩之手",new[]{"reaper","musha","fighter"},2,"折戟-裂岩")
    };
    internal static bool WishHeld(Run r)=>Catalog.Sarkaz&&!r.Done&&FieldRelic(r,"rogue_4_relic_explore_6","美愿时代的留恋");
    // Uses recruited members, including reserves. A dispatch does not
    // erase a recruit. Purchases and future income never touch the journal.
    internal static Wish? ForecastWish(Run r,int? cash,int? life,int? maximum,string? recruit=null,string? acquired=null)
    {
        if(!WishHeld(r))return null;
        bool Has(string suffix,string name)=>FieldRelic(r,"rogue_4_relic_"+suffix,name)||
            acquired=="rogue_4_relic_"+suffix;
        var names=BG.Members(r).Where(n=>Status(r,n)!=Duty.Gone).ToList();
        if(recruit is {} x&&!names.Any(n=>BG.Identity(n)==BG.Identity(x)))names.Add(x);
        if(names.Count==0||names.Any(n=>!BG.Actors.ContainsKey(n)||Status(r,n) is Duty.Verify or Duty.Last or Duty.Waiting))
            return new(WishKind.Check,"核对已招干员","缺人或去留待核，先不押锭数奖励");
        var members=names.Select(n=>BG.Actors[n]).ToArray();
        var books=new List<(string Name,string Who)>();
        foreach(var h in WishOrder){
            var known=members.Where(m=>m.stars>=5&&h.Jobs.Contains(m.branch)).OrderByDescending(m=>m.stars).FirstOrDefault();
            if(known==null)continue;
            if(!Has(h.Suffix,h.Hand)){
                if(known.stars==6)return new(WishKind.Hand,h.Hand,known.name+" 对应的手优先于磁盘和锭数");
            }
            else if(h.Disk>0&&!Has("book_"+h.Disk,h.Book))books.Add((h.Book,known.name));
        }
        if(books.Count>0)return new(WishKind.Disk,string.Join(" / ",books.Select(b=>b.Name)),
            books.Count>1?"多个磁盘符合，顺序待核":books[0].Who+" 已有对应的手，先看磁盘");
        bool cup=!Has("legacy_146","金酒之杯"),toy=!Has("legacy_174","投币玩具");
        if((cup||toy)&&cash is not (>=0 and <=9999))return new(WishKind.Check,"核对随身锭",
            (cup?"150 看金酒之杯":"")+(cup&&toy?"，":"")+(toy?"80 看投币玩具":""));
        if(cup&&cash>=150)return new(WishKind.Cup,"金酒之杯",cash==150?"刚好 150 锭，别多花 1 锭":"高出门槛 "+(cash-150)+" 锭，另核对预留",150);
        if(toy&&cash>=80)return new(WishKind.Toy,"投币玩具","再花 "+(cash-79)+" 锭就不足 80"+(cup?"，距金酒差 "+(150-cash)+" 锭":""),80);
        var king=new[]{("legacy_150","国王的新枪"),("legacy_154","诸王的冠冕"),("fight_7","国王的铠甲"),("fight_8","国王的延伸")}
            .FirstOrDefault(p=>!Has(p.Item1,p.Item2)).Item2;
        var lord=Has("fight_27","王命凡形")?new[]{("fight_14","魔王的床榻"),("fight_15","魔王的旗帜"),("fight_28","魔王的祭器")}
            .FirstOrDefault(p=>!Has(p.Item1,p.Item2)).Item2:null;
        if((king!=null||lord!=null)&&(life is not (>=1 and <=999)||maximum is <1 or >999||maximum<life))
            return new(WishKind.Check,"核对目标生命","护盾不计入生命");
        if(king!=null&&life==1)return new(WishKind.King,king,"目标生命 1。不要为此冒险漏怪");
        if(lord!=null){
            if(maximum==null)return new(WishKind.Check,"核对生命上限","已有王命凡形，满血再看魔王系列");
            if(life==maximum)return new(WishKind.Lord,lord,"已有王命凡形且目标生命达到上限");
        }
        return new(WishKind.Unknown,"随机未获得藏品","没有命中定向条件");
    }
    static int? WishCap(Run r)=>Life(r)==Stat(r,"目标生命值")?Stat(r,"目标生命值",true):null;
    internal static Wish? CurrentWish(Run r,int? cash,string? recruit=null,string? acquired=null)=>
        ForecastWish(r,cash,Life(r),WishCap(r),recruit,acquired);
    internal static string WishTrade(Run r)
    {
        if(!WishHeld(r))return "";
        const string prefix="若在得偿所愿看到「我们做笔交易吧」，全拿另付 3 缕。";
        var e=new SarkazEffects(r,r.Floor);
        if(r.Map is not {ok:true,template:"sarkaz",MindMap.Meter:{Valid:true,Complete:true} m} b||
           b.floor!=r.Floor||b.floor<1||m.Ideas is not int n||n*e.Weight>m.Weight)
            return prefix+"先核对抵达后的构想和预留。";
        return prefix+"若本层上次读数就是进格后的余额，"+SarkazTravel.WishBudget(e,n);
    }
    internal static string WishRecruit(Run r,Quote q)
    {
        if(!q.Result.Bid.Eligible||q.Own||q.Verb=="应急"||!WishHeld(r)||
            !BG.Actors.TryGetValue(q.Name,out var actor)||actor.stars<5)return "";
        var now=CurrentWish(r,Gold(r));var after=CurrentWish(r,Gold(r),q.Name);
        return now!=null&&after?.Kind is WishKind.Hand or WishKind.Disk&&now.Name!=after.Name?
            "美愿 · 若招入且仍在队，得偿所愿先看"+after.Name+"（原先 "+now.Name+"）。":"";
    }
    internal static string WishPurchase(Run r,int? cash,int? price,string acquired)
    {
        if(cash is not (>=0 and <=9999)||price is not >=0||cash<price||!WishHeld(r))return "";
        var now=CurrentWish(r,cash);
        var next=CurrentWish(r,cash-price,acquired:acquired);
        if(now==null||next==null||now.Name==next.Name)return "";
        return "美愿 · 只计付款和新增藏品，"+now.Name+" → "+next.Name+"。返锭、生命变动请到账后重算。";
    }
}

public sealed partial class Shell
{
    UIElement WishPreview()
    {
        const string id="美愿 · ";
        var content=V();
        bool open=false;
        int? pocket=Meal.Purse(run).Total,spend=0,earn=0,hp=Meal.Life(run);
        int? top=hp==Meal.Stat(run,"目标生命值")?Meal.Stat(run,"目标生命值",true):null;
        var pad=new TallyPad(this,id);
        void Paint(){
            content.Children.Clear();
            if(!Meal.WishHeld(run))return;
            void Line(string tag,string text,string color){
                var label=WrapText(text,13,color,M(0,4));label.Uid=id+tag;content.Children.Add(label);
            }
            var current=Meal.CurrentWish(run,Meal.Gold(run))!;
            Line("当前","得偿所愿   /   按已录名单先看 "+current.Line,Skin.Accent);
            content.Children.Add(LunchButton(open?"收起美愿试算":"试算得偿所愿",()=>{
                open=!open;pad.Close();Paint();
            },open,id+"展开"));
            if(!open)return;
            Line("条件","美愿时代的留恋   ·   先查已招六星对应的手，再看磁盘、随身锭与生命。已招替补也算，请补齐名单和背包。",Skin.Second);
            content.Children.Add(pad.Fields(("随身锭",pocket,4,"待核",n=>pocket=n),("先花",spend,4,"待核",n=>spend=n),
                ("再收",earn,4,"待核",n=>earn=n),("到达生命",hp,3,"待核",n=>hp=n),("生命上限",top,3,"待核",n=>top=n)));
            var wallet=Meal.Purse(run,pocket);
            int? projected=pocket-spend+earn;
            if(spend>pocket)Line("结果","先花的钱不够。后续收入不能提前用。",Amber);
            else if(projected is not (>=0 and <=9999))Line("结果","先核对每笔金额，空白不按零算。",Amber);
            else if(hp<=0||top<=0||hp>top)Line("结果","请检查到达时的目标生命和上限。",Amber);
            else{
                var pick=Meal.ForecastWish(run,projected,hp,top)!;
                Line("结果",pocket+" − "+spend+" ＋ "+earn+" ＝ "+projected+" 锭    /    "+pick.Line,Skin.Accent);
                if(wallet.DipsInto(spend!.Value))Line("预留","这笔会动用预留的 "+wallet.Reserve+" 锭，先保结局和救命钱。",Amber);
                if(pick.Threshold is {} floor)Line("余量","若要保住此档和预留，到达后最多再动 "+
                    Math.Max(0,projected.Value-Math.Max(floor,wallet.Reserve))+" 锭。",Skin.Second);
            }
            Line("边界","假设途中名单和藏品不变。「再收」只做假设，不含投资余额。刷新未必出现此节点，全拿另备 3 缕。",Skin.Dim);
        }
        pad.Repaint=Paint;Paint();return content;
    }
}
