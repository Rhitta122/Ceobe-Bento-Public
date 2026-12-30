using Bento.Strategy;

namespace Tide;

// Compare a real pair of quotes without recording a sale, advancing the board
// or adding the proposed income to spendable money.
internal static partial class ForestExchange
{
    internal readonly record struct Box(int Recorded,int? Seen,int? Limit){
        public bool Mismatch=>Seen is int n&&n!=Recorded;
        public int? Free=>Mismatch?null:Limit-Recorded;
        public string Caption=>Mismatch?$"已记 {Recorded}，画面或手填 {Seen}/{Limit} · 核对件数":$"{Recorded}/{Limit?.ToString()??"—"}";
    }
    internal static bool ParseBox(string? raw,out int? seen,out int? capacity){
        seen=capacity=null;
        if(string.IsNullOrWhiteSpace(raw))return false;
        var pair=raw.Trim().Replace('／','/').Split('/');
        if(pair.Length is <1 or >2||!Units(pair[^1],out int maximum)||maximum<1)return false;
        if(pair.Length==2){
            if(!Units(pair[0],out int n))return false;
            seen=n;
        }
        capacity=maximum;return true;
        static bool Units(string text,out int n){
            n=0;string s=text.Trim();
            return s.Length is >0 and <=4&&s.All(c=>c is >= '0' and <= '9')&&int.TryParse(s,out n)&&n<=9999;
        }
    }
    internal static Box Read(Run r){
        int count=r.Bag.Count(x=>x.type=="零件"&&!x.used);
        ParseBox(r.Balance("零件容量"),out int? seen,out int? limit);
        return new(count,seen,limit);
    }
    static bool Part(Goods x)=>x.type=="零件"&&!x.used;
    static bool Item(Goods x,string name)=>!x.used&&x.name==name&&
        (x.type=="零件"||x.type=="收藏品")&&Catalog.Items.Any(item=>item.name==name&&item.type==x.type&&
        (string.IsNullOrEmpty(x.id)||x.id==item.id));
    static bool Has(Run r,string n)=>r.Bag.Any(x=>Item(x,n));
    // Keep old, name-only journals visible without promising a discount.
    // A non-stacking relic normally has no Layers field.
    internal enum BedState { Absent, Legacy, Held }
    internal static BedState Bed(Run r){
        bool legacy=false;
        foreach(var g in r.Bag){
            if(g.name!="空床"||g.type!="收藏品"||g.used||g.Layers is <=0)continue;
            if(string.IsNullOrEmpty(g.id))legacy=true;
            else if(g.id=="rogue_6_relic_cargo_3"&&Item(g,"空床"))return BedState.Held;
        }
        return legacy?BedState.Legacy:BedState.Absent;
    }
    internal const string BedCheck="旧档的空床缺少编号，请先核对藏品和箱位。";
    // Use individual current valuations. A quoted sale, a sale receipt and the
    // value printed on the part represent three different pieces of evidence.
    static bool Natural(Goods g)=>Part(g)&&Catalog.Items.Any(x=>x.type=="零件"&&x.name==g.name&&
        (string.IsNullOrEmpty(g.id)||x.id==g.id)&&x.desc.StartsWith("自然物",StringComparison.Ordinal));
    internal static bool Qualified(Goods g)=>g.value is >=50 and <=99999&&Natural(g);
    internal static (long total,int missing) Valuation(IEnumerable<Goods> bag){
        long total=0;int missing=0;
        foreach(var g in bag.Where(Part)){
            if(g.value is >=0 and <=99999)total+=g.value.Value;
            else missing++;
        }
        return (total,missing);
    }
    // Caution is a conservative shop policy, not an estimate of survival.
    // Show the one-point example only with an observed zero shield.
    internal static (bool Caution,string Note) GrassRisk(Run r){
        var hp=LunchCoach.Life(r);
        var shield=LunchCoach.Shield(r);
        if(r.UnclearLayer||hp is not (>0 and <=999)||shield is null)
            return (false,"先核当前生命和护盾。战斗中扣目标生命时会有额外损失。");
        if(hp==1&&shield==0)
            return (true,"按记录只剩 1 生命、0 护盾，已经没有扣血余量。");
        if(hp==2&&shield==0)
            return (true,$"按记录 {hp} 生命、0 护盾，原扣 1 点也可能扣到 2 点。");
        return (false,"战斗中扣目标生命时会额外扣血。护盾会消耗，先看下一战能否守住。");
    }
    static (int Step,string Event,string Risk) Growth(string name)=>name switch{
        "恋心草"=>(6,"场战斗","战斗中扣目标生命时，这株会多扣 1"),
        "回声玉米"=>(3,"次新招","进阶不算，不为涨价花希望"),
        "无缘果"=>(10,"次进店","仅诡意或秘境行商，诡意卖出可能消耗刷新"),
        "血蕈"=>(2,"场作战",""),
        "血橙"=>(2,"次进入非战斗节点",""),
        "霜晶树"=>(4,"场完美作战","非完美会损坏"),
        "雾滚草"=>(1,"次揭示节点",""),
        "板藤"=>(4,"次获得零件",""),
        "多生苔藓"=>(1,"次获得零件",""),
        "生逝"=>(3,"次移动","每次另花 1 锭"),
        _=>(0,"","")
    };
    // This is the effect on one item, without a zone modifier or a sale.
    // Its next selling price and the amount in the wallet are separate.
    static string FruitStep(Goods g){
        if(g.name!="恋家果"||!Natural(g))return "";
        if(g.value is not (>=3 and <=99999))
            return "恋家果每移动一次基础估价 −2，低值或待估时先核现值。";
        int now=g.value.Value;
        return $"若留下，恋家果下次移动的基础估价 {now} → {now-2}。"+
            (now is 50 or 51?"单靠这次变化会跌破 50，其他加成另核。":"")+
            "下家卖价另看。";
    }
    internal static string Threshold(Goods g){
        if(!Natural(g))return "";
        if(g.value is not (>=0 and <=99999))return g.name+" 估价待核";
        int now=g.value.Value;
        if(g.name=="恋家果")return now>=50?$"恋家果 {now} 已达标"+(now<52?"，移动前核价":""):
            $"恋家果 {now}，移动没有基础增值";
        if(now>=50)return $"{g.name} {now} 已达标";
        var (step,unit,risk)=Growth(g.name);
        if(step==0)return $"{g.name} {now}，差 {50-now}，增长待核";
        int steps=(50-now+step-1)/step;
        return $"{g.name} {now} → {now+steps*step}，还需 {steps} {unit}"+(risk.Length>0?"（"+risk+"）":"");
    }
    internal static string Prospects(Run r,string? pick){
        if(!LunchCoach.Black||r.Done||LunchCoach.VerifyFirst(r)||LunchCoach.ChainLocked(r))return "";
        bool held=Has(r,"白模坎诺特");
        if(!held&&pick!="白模坎诺特")return "";
        var box=Read(r);
        if(box.Mismatch)return "白模坎诺特   /   请先核对零件箱件数，再看单件估价。";
        const string gate="白模坎诺特   /   ";
        var naturals=r.Bag.Where(Natural).ToArray();
        var valid=naturals.Where(g=>g.value is >=0 and <=99999).ToArray();
        var qualified=valid.Where(Qualified).OrderBy(g=>g.value).ToArray();
        int missing=naturals.Length-valid.Length;
        var best=valid.Where(g=>g.value<50&&Growth(g.name).Step>0)
            .GroupBy(g=>g.name).Select(group=>group.OrderByDescending(g=>g.value).First())
            .OrderBy(g=>{int step=Growth(g.name).Step;return (50-g.value!.Value+step-1)/step;})
            .ThenByDescending(g=>g.value).Take(3).ToArray();
        string req=(held?"核对激活次数。":"要先取得，再卖。")+"卖出单件估价 ≥ 50 的自然物才可触发一次，同名分开算。";
        string head=qualified.Length>0?"已记 "+qualified.Length+" 件达标，先核可卖与代价。"+
            string.Join(" / ",qualified.Take(3).Select(Threshold)):valid.Length>0?"已核单件最高 "+valid.Max(g=>g.value)+"，未达标。":"尚无已核单件估价。";
        string detail=qualified.Length==0&&best.Length>0?"\n按单件基础增幅试算   "+string.Join(" / ",best.Select(Threshold)):"";
        return gate+req+"\n"+head+(missing>0?$"另有 {missing} 件待估。":"")+detail;
    }
    internal static string Refresh(Run r,int? price,int reserve)=>
        RefreshPage(r,price,reserve,LunchCoach.Gold(r));
    // Use only the current page's confirmed cash. Never fill a missing
    // shelf balance with the last map, an appraisal or a pending sale.
    internal static string RefreshPage(Run r,int? price,int reserve,int? cash){
        return RefreshBudget(r,price,reserve,cash,r.Bag.Count(x=>Item(x,"生逝")));
    }
    static string RefreshBudget(Run r,int? price,int reserve,int? cash,int drain,bool afterSale=false){
        if(!LunchCoach.Black||r.Done||LunchCoach.VerifyFirst(r)||LunchCoach.ChainLocked(r))return "本局状态待核，先不刷新。";
        int keep=ForestMarketHints.TrialFloor(r,reserve);
        if(keep<0||cash is not (>=0 and <=99999)||price is not (>=0 and <=99999))
            return "填本次刷新实价，再核余额、预留与剩余次数。";
        int left=cash.Value-price.Value;
        if(left<0)return afterSale?$"刷新还差 {-left} 锭，先不刷。":$"刷新还差 {-left} 锭，不预支卖价。";
        var note=$"若还有次数，刷新后 {left} 锭，留 {keep} 锭。";
        if(afterSale&&left<keep&&drain>0)return note+$"单是预留就差 {keep-left} 锭，再算下步生逝扣 {drain} 锭，共差 {keep-left+drain} 锭，先留钱。";
        if(left<keep)return note+$"还差 {keep-left} 锭，先留钱。";
        if(left-drain<keep)return note+$"下一步生逝再扣 {drain} 锭，预留还差 {keep+drain-left} 锭。先留钱。";
        if(Has(r,"金酒之杯")&&cash.Value/5>left/5)note+=$"金酒之杯暂少 {(cash.Value/5-left/5)*7} 点攻速。";
        if(drain>0)note+=$"下步生逝还需 {drain} 锭。";
        int room=left-keep-drain;
        if(room==0)return note+"没有余钱买新货，先留钱。";
        return note+$"新货合计最多可花 {room} 锭。按所缺零件决定是否刷新，刷新后重读实价。";
    }
    const string CornCheck="请先核对零件箱件数和仍持有的回声玉米，暂不估算招募涨价。";
    static int? Corns(Run r){
        int n=r.Bag.Count(x=>Part(x)&&x.name=="回声玉米"&&
            (x.id==""||x.id=="rogue_6_scrap_G_04"));
        if(n==0)return 0;
        // A stale part from another theme cannot validate a current stack.
        // Only this estimate uses a filtered count. Keep the original ledger intact.
        int foreign=r.Bag.Count(x=>Part(x)&&x.id?.StartsWith("rogue_",StringComparison.Ordinal)==true&&
            !x.id.StartsWith("rogue_6_",StringComparison.Ordinal));
        var box=Read(r);
        if(foreign!=0)box=box with{Recorded=box.Recorded-foreign};
        return box.Mismatch||box.Free<0?null:n;
    }
    internal static bool Companion(Run r)=>LunchCoach.Black&&Has(r,"同行者");
    internal static string HireNote(Run r,int newNames){
        if(!LunchCoach.Black||r.Done||LunchCoach.VerifyFirst(r)||newNames is <1 or >3)return "";
        if(Corns(r) is not int n)return " "+CornCheck;
        return n==0?"":$" 回声玉米 ×{n}，若这 {newNames} 人首次入队，零件总估价 +{3*n*newNames}。不计入可用锭，不为涨价多雇。";
    }
    internal static string RecruitNote(Run r){
        if(!LunchCoach.Black||r.Done||LunchCoach.VerifyFirst(r))return "";
        if(Corns(r) is not int n)return CornCheck;
        return n<=0?"":$"回声玉米 ×{n}   新招入队后总估价 +{3*n}，进阶不加。未卖出不计随身锭，不能拿它补希望。";
    }
    internal static Gear GearOf(string name){
        int id=Array.FindIndex(LunchCoach.PartsNames,t=>t.Trim('“','”')==name.Trim('“','”'));
        return id<=0?Gear.Walk:(Gear)id;
    }
    static bool Processed(Goods g)=>Part(g)&&GearOf(g.name)!=Gear.Walk&&Item(g,g.name);
    internal static bool PortalFloor(int floor)=>floor is >=3 and <=5;
    internal static string Portal(Run r){
        if(r.Floor is >=1 and <=6&&!PortalFloor(r.Floor))return "本层没有误入奇境。核实区域后再留加工品。";
        int n=r.Bag.Count(Processed);
        if(Read(r).Mismatch)return "先核对零件箱。进黑潭需保留一整件加工品。";
        if(n<1)return "未记可交加工品。想进黑潭先补一件，别用掉最后一件。";
        return n==1?"只有一件加工品，进黑潭要交整件。留住末次，别在到达前损毁。":
               "进黑潭交一整件加工品，按现场候选核对。尽量保留返程用的位移。";
    }
    internal static string Arrive(Run r,Move step){
        if(!LunchCoach.Black||r.Done||step.Kind!=Place.Portal)return "";
        if(step.Via==Gear.Walk)return Portal(r);
        return "先核到达后还有几件加工品。末次用完或祭日之契损毁的不能再交，进黑潭要另交整件。";
    }
    internal enum Decision { Verify, Save, Compare, Enable }
    internal sealed record Plan(Decision Advice,string Why,string Detail="",int? After=null,int? Free=null);
    internal readonly record struct Jump(int Row,int Column,Place Kind);
    internal static bool Reach(Gear gear,Jump target)=>gear!=Gear.Walk&&target.Kind is not (Place.Fog or Place.UnknownEvent or Place.UnknownFight or Place.UnconfirmedExit)&&
        Travel.CanJump(gear,new Cell(0,0,Place.Clear),new Cell(target.Row,target.Column,target.Kind),target.Kind);

    internal static Plan Compare(Run r,int sellIndex,int? offer,string product,int? cost,int reserve,Jump? jump){
        Plan Wait(string why)=>new(Decision.Verify,why);
        Plan Keep(string why)=>new(Decision.Save,why);
        if(!LunchCoach.Black||r.Done||LunchCoach.VerifyFirst(r))return Wait("先核本局的区域和资源。");
        if(LunchCoach.ChainLocked(r))return Wait("已保护证据，先核决战和编队。");
        if(sellIndex<0||sellIndex>=r.Bag.Count||!Part(r.Bag[sellIndex]))
            return Wait("请选一件在箱内、未消耗的零件。");
        var old=r.Bag[sellIndex];
        if(!Catalog.Items.Any(t=>t.type=="零件"&&t.name==old.name&&(string.IsNullOrEmpty(old.id)||old.id==t.id)))
            return Wait("待卖零件的主题或名称需要重核。");
        var item=Catalog.Items.FirstOrDefault(t=>t.type=="零件"&&t.name==product);
        if(item==null||ForestMarketHints.NotSold(product))return Wait("请另选本店实际在售的零件。");
        int? money=LunchCoach.Gold(r);
        int protect=ForestMarketHints.TrialFloor(r,reserve);
        if(money is not (>=0 and <=99999)||cost is not (>=0 and <=99999)||offer is not (>=0 and <=99999)||protect<0)
            return Wait("先核随身锭、出售报价、买价和预留。估价和丢弃补偿不当作售价。");
        var box=Read(r);
        if(box.Free is not (>=0 and <=9999))return Wait("请核容量和已持件数，先处理超载或漏记。");
        int need=product=="多生苔藓"?4:1;
        int free=box.Free.Value+1-need;
        if(free<0)return Keep($"卖出一件后仍少 {-free} 格。多生苔藓和三个球共需四格。");
        int cash=money.Value;
        // The sale must fit on its own, before any later purchase.
        if(cash+offer.Value>99999)return Wait("卖出后余额超出可核范围，请核对本次卖价和随身锭。");
        int after=cash+offer.Value-cost.Value;
        if(after<0)return Keep($"按两张报价仍缺 {-after} 锭，不卖也不买。");
        if(after<protect&&cost.Value>0)return Keep($"若成交剩 {after} 锭，低于预留 {protect}。先留钱。");
        int drain=r.Bag.Count(x=>Part(x)&&x.name=="生逝")-(old.name=="生逝"?1:0)+(product=="生逝"?1:0);
        if(drain>0&&after-drain<protect)return Keep($"换后 {after} 锭，下一步生逝需 {drain} 锭，预留 {protect} 不足。");
        Gear from=GearOf(old.name),to=GearOf(product);
        bool pact=Has(r,"祭日之契"),freeLast=Has(r,"果腹");
        bool fits=jump is {} j&&Reach(to,j);
        bool oldFits=jump is {} a&&Reach(from,a);
        var msg=new List<string>();
        string terms=$"不换 {cash} 锭。若成交 {cash} + {offer} − {cost} = {after} 锭，留 {protect}，空 {free} 格。";
        if(after<protect)msg.Add("即使免费仍未攒够预留。");
        if(drain>0)msg.Add($"下步生逝扣 {drain} 锭，移动后再核余额。");
        if(old.name=="无缘果")msg.Add("若换到诡意行商，卖无缘果可能消耗一次刷新并换货，不能套用旧报价。");
        if(old.name=="回声玉米")msg.Add(product==old.name?
            "若换回同款，下一次新招仍可让这件涨 3 估价。新件估价需重核。":"卖掉后每招一人少涨 3 估价。");
        if(old.name=="恋心草"&&product!="恋心草"){
            bool remains=r.Bag.Where((v,i)=>i!=sellIndex).Any(x=>Item(x,"恋心草"));
            msg.Add(remains?"少一株每战涨 6，余下的恋心草仍有扣血风险。":"不再每战涨 6，也不再受该件额外扣血。");
        }
        if(product=="白模坎诺特"&&!Has(r,"白模坎诺特")&&Natural(old)){
            msg.Add("先卖后买不补触发。新件要在卖出达标自然物前取得。");
            if(cash-cost.Value<protect)msg.Add("先买会动用预留或现金不足，不能用卖价垫付。");
            else if(box.Free==0)msg.Add("先买会超载，须在出发前整理。");
        }
        if(Has(r,"白模坎诺特")&&Natural(old)){
            msg.Add(Qualified(old)?"单件估价达标。先核实白模坎诺特仍可激活，卖出后核对两件随机收藏品。":
                Threshold(old)+(old.name=="恋家果"?"。售价不能替代单件估价。":"。售价不能替代单件估价，卖掉不再成长。"));
        }
        if(old.name=="血橙")msg.Add(product==old.name?
            "若换回同款，下次进入非作战节点，这件仍可涨 2 估价。新件估价需重核。":"卖出这件后，每进一个非作战节点少涨 2 估价。");
        if(Has(r,"装饰性佯谬"))msg.Add("卖出不是丢弃，不加丢弃补偿。");
        int groups=cash/5-after/5;
        bool cup=Has(r,"金酒之杯"),hit=cup&&groups>0,loss=hit;
        if(cup&&groups!=0)msg.Add($"付款后金酒之杯攻速比换前{(groups>0?"减少":"增加")}{7*Math.Abs(groups)} 点。");
        if(cup&&drain>0&&after/5>(after-drain)/5){
            int moved=after-drain,net=moved/5-cash/5;
            hit=true;loss=net<0;
            string change=net==0?"与换前相同":$"比换前{(net<0?"少":"多")} {Math.Abs(net)*7} 点";
            msg.Add($"下次移动后剩 {moved} 锭，金酒攻速比付款后减少{7*(after/5-moved/5)} 点，{change}。");
        }
        if(box.Free>=4&&free<4){
            var bed=Bed(r);
            if(bed==BedState.Held){hit=loss=true;msg.Add("若换后空栏不足四格，会失去空床的 6 点部署费减免。");}
            else if(bed==BedState.Legacy)msg.Add(BedCheck);
        }
        if(Has(r,"悲伤的红"))msg.Add(need==1?"一换一不增加悲伤的红层数。":"净多三件，悲伤的红按实际入箱数重算。");
        if(r.Bag.Where((x,i)=>i!=sellIndex).Any(x=>Item(x,"板藤")))msg.Add("新零件的板藤增值不计现金。");
        if(Has(r,"复得之轮")&&!pact&&to!=Gear.Walk&&Travel.Capacity(to)==1)msg.Add("新件耗尽时的随机补件不能预定去向。");
        if(product is "重弹簧" or "小八界")msg.Add("正常换区前用，进出黑潭不因此损毁。");
        if(free==0)msg.Add("仍满箱，别再预留掉落空位。");
        int remaining=r.Bag.Count(Processed)-(Processed(old)?1:0);
        int bought=to==Gear.Walk?0:Travel.Capacity(to);
        bool survives=bought>1&&!pact;
        if(bought>0)msg.Add(pact?"祭日之契下用一次即损毁。":$"新件满次最多 {bought} 次。");
        bool protectGate=PortalFloor(r.Floor)||r.Floor is <1 or >6;
        if(product is "重弹簧" or "小八界")
            msg.Add("换常规层时不能带走。进出黑潭本身不会使它损毁。");
        if(to==Gear.Snow)msg.Add("用融雪移动后才加 2 希望，不计入当前招募券的预算。移动后请核对余额和上限。");
        if(remaining==0&&protectGate){
            if(!survives)msg.Add(bought==0?"换后未记加工品，无法据此规划黑潭。":"若要进黑潭，别先耗掉唯一能交的加工品。");
            else msg.Add("若先用一次，仍可留整件进黑潭。交出后不能再用。");
        }
        // Match the seven explicit destinations of the sale editor. A fog
        // tile, a pending goal or an inferred destination cannot qualify.
        string? landing=jump?.Kind switch{
            Place.Fight=>"作战节点", Place.Clear=>"非作战节点", Place.Merchant=>"行商",
            Place.Wish=>"得偿所愿", Place.Trade=>"失与得", Place.Scout=>"羽瞰点",
            Place.Rest=>"安全的角落", _=>null
        };
        string? lost=null;
        if(landing!=null&&jump is {} spot){
            bool battle=spot.Kind==Place.Fight;
            string part=battle?"白模鸟":"白模狗";
            // Only the selected index leaves. Two copies may have different
            // remaining activations, so do not deduplicate by title.
            int copies=(product==part?1:0)+r.Bag.Where((v,i)=>i!=sellIndex&&Part(v)).Count(v=>Item(v,part));
            bool kept=copies>0;
            if(!kept&&old.name==part){
                lost=part;
                msg.Add(battle?"卖掉最后一件白模鸟后，本战不能再靠它加攻速或拿战后藏品。":
                    $"卖掉最后一件白模狗后，即使用加工品到{landing}，也拿不到它的随机藏品。");
            }
            if(kept){
                bool route=fits||r.Bag.Where((v,i)=>i!=sellIndex&&Processed(v))
                    .Any(v=>Reach(GearOf(v.name),spot));
                if(!route)
                    msg.Add(oldFits?$"先别卖掉这条路上最后一件可用的加工品。换后徒步不触发{part}。":
                        $"换后未核到能抵达{landing}的加工品。徒步不触发{part}。");
                else if(LunchCoach.Stat(r,"行动力",false,99) is not >0)
                    msg.Add($"先核行动力和加工品余次，再判断{part}收益。徒步不触发。");
                else if(after>=protect){
                    string limit=copies==1?"限一次":$"每件限一次，换后记录 {copies} 件，逐件核余次";
                    msg.Add(battle?$"若成交，核实余次后装载加工品到作战节点可触发白模鸟，本战攻速 +50，战后随机一件藏品，{limit}。徒步不触发。":
                        $"若成交，核实余次后装载加工品到{landing}可触发白模狗，随机一件藏品，{limit}。徒步不触发，落地再核行动力。");
                }
            }
        }
        if(product=="恋心草"){
            var risk=GrassRisk(r);
            msg.Add(risk.Note);
            if(risk.Caution)return new(Decision.Save,"先别换入恋心草，守稳再考虑涨估价。",terms+" "+string.Join(" ",msg),after,free);
        }
        string reason;
        Decision advice=Decision.Compare;
        if(product==old.name)reason="同款先比余次、估价与实付，不按两件叠加。";
        else if(to==Gear.Randomizer)reason="随机落在非作战节点，不能把指定位置当成必达。";
        else if(jump is not {} target)reason="还没核对落点，比较旧件用途后再换。";
        else if(to==Gear.Walk)reason="不提供位移。先比持有收益和卖掉原件的代价。";
        else if(!fits){
            advice=Decision.Save;reason=oldFits?"新件不覆盖这段，旧件范围能到，先核余次。":"这段超出新件范围或节点不符，留钱。";
        }else{
            int energy=Travel.Price(to,bought,freeLast);
            int? have=LunchCoach.Stat(r,"行动力",false,99);
            msg.Add($"新件首次移动需 {energy} 行动力。");
            if(have is null or 0){
                advice=Decision.Verify;reason="行动力未知或耗尽，先核实仍能移动。";
            }else if(have<energy){
                advice=Decision.Save;reason="行动力不足，不能先借落地收益。";
            }else if(lost!=null)reason=$"能到{landing}，但会失去{lost}的收益。先比是否能卖别的零件。";
            else if(oldFits)reason="旧件范围也能到，先看剩余次数和行动代价。";
            else if(r.Bag.Where((v,i)=>i!=sellIndex&&Processed(v)).Any(v=>Reach(GearOf(v.name),target)))
                reason="箱内另有覆盖这段的加工品，先核它的余次。";
            else if(hit||after<protect||protectGate&&remaining==0&&!survives)
                reason=loss?"能补这段，但会损失已生效的藏品加成。":
                    hit?"能补这段。生逝会消耗刚增加的金酒档位，先比较其他方案。":after<protect?"能补这段，但尚未攒够预留。":"能补这段，但要核实下一件可交的加工品。";
            else{
                advice=Decision.Enable;reason="新件能补这段位移范围。确认没有更省的步行路线再换。";
            }
        }
        msg.Add("只比指定距离和节点，不补地图连线。卖出后核实到账、库存和方针扣费再买。");
        return new(advice,reason,terms+" "+string.Join(" ",msg),after,free);
    }
}
