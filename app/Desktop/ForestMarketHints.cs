using System;
using System.Collections.Generic;
using System.Linq;

using Place=Bento.Strategy.Place;

namespace Tide;

// Advice only. No transaction, recognition, store or save writes.
internal static class ForestMarketHints
{
    internal enum Goal { Unknown, Fight, Quiet, Merchant, Wish, Loss, Reveal, Safe, Sell, Grow }
    internal enum Verdict { Verify, Save, Compare, Prefer }
    internal sealed record Result(Verdict Choice,string Why,string Terms);
    internal sealed record Context(int? Cash,int Reserve,int? Free,string[] Held,
        Goal Next,bool Reachable,bool HasEngine,bool HighNatural,bool IsCurrent=true){
        public string[]? Carriers {get;init;}
        public int? Hope {get;init;}
        public int? AfterPrice {get;init;}
        public int? RefreshFee {get;init;}
        public int KeepHope {get;init;}
    }
    // Check the kind of landing only. The player still verifies distance,
    // uses remaining, action points and the exact uncovered destination.
    internal static bool Fits(string part,Goal goal)=>part switch{
        "白模鸟" or "涂装黎博利"=>goal==Goal.Fight,
        "白模狗"=>goal is Goal.Quiet or Goal.Merchant or Goal.Wish or Goal.Loss or Goal.Reveal or Goal.Safe,
        "白模鱼"=>Landing(goal)!=Place.Fog,
        "涂装佩洛"=>goal==Goal.Wish,
        "涂装阿戈尔"=>goal==Goal.Loss,
        "洛伦茨之眼"=>goal==Goal.Reveal,
        "涂装坎诺特"=>goal==Goal.Safe,
        _=>false
    };
    internal static Place Landing(Goal goal)=>goal switch{
        Goal.Fight=>Place.Fight,Goal.Quiet=>Place.Clear,Goal.Merchant=>Place.Merchant,
        Goal.Wish=>Place.Wish,Goal.Loss=>Place.Trade,Goal.Reveal=>Place.Scout,
        Goal.Safe=>Place.Rest,_=>Place.Fog
    };
    internal static string[] Carriers(Run r,Goal goal){
        var place=Landing(goal);
        if(place==Place.Fog)return Array.Empty<string>();
        // A neighbouring straight cell is the shortest legal range for each
        // directional gear. A positive result never certifies an actual edge.
        var test=new ForestExchange.Jump(0,1,place);
        return r.Bag.Where(g=>!g.used&&g.type=="零件"&&V2.Info(g) is {type:"零件"} hit&&
            g.name==hit.name&&hit.desc.StartsWith("加工品",StringComparison.Ordinal)&&
            ForestExchange.Reach(ForestExchange.GearOf(hit.name),test))
            .Select(g=>g.name).Distinct(StringComparer.Ordinal).ToArray();
    }
    // Shop acquisition only. The nine non-sale parts stay in the inventory,
    // the route planner and the encyclopedia; a manual quote cannot sell them.
    internal static bool NotSold(string name)=>name is "结构性原理" or "“简易遥控器”" or
        "枯苔藓球" or "板藤" or "恋家果" or "光彩松露" or "笼控器" or "旅行绒" or "无缘果";
    internal static string SourceHint(string name)=>name switch{
        "无缘果"=>"入店先核估价。仅在诡意行商出售时消耗一次剩余刷新，次数用完就不会刷新。",
        "板藤"=>"已持有时再拿零件可提升估价，未卖出不计入余额。",
        "枯苔藓球"=>"多生苔藓附带的三个球也占格。",
        "“简易遥控器”"=>"已持有时才考虑相邻八格。移动后再核增加的 3 点行动力。",
        _=>"已取得的零件仍可在零件箱中核对。"
    };


    // The trial box can protect more cash, never spend through the run's
    // declared reserve. The confirmed locator is separate from manual savings.
    internal static int TrialFloor(Run r,int trial){
        if(trial is <0 or >99999)return -1;
        int effective=Math.Max(LunchCoach.GoldReserve(r),trial+LunchCoach.MarkerReserve(r));
        return effective>99999?-1:effective;
    }
    // Both shop views report whether any processed gear exists. A non-combat
    // piece cannot replace an engine on the confirmed path into this fight.
    // Keep comparing if any equipped part is unknown, mixed or out of date.
    static bool OnlyNonCombatParts(Run r,Context s){
        if(s.Held.Length==0||!s.Held.SequenceEqual(r.Bag
            .Where(g=>!g.used&&g.type is "零件" or "收藏品").Select(g=>g.name)))return false;
        bool found=false;
        foreach(var g in r.Bag){
            if(g.used||g.type!="零件")continue;
            if(string.IsNullOrEmpty(g.id)||V2.Info(g) is not {type:"零件"} item||
                item.id!=g.id||item.name!=g.name)return false;
            if(item.desc.StartsWith("自然物",StringComparison.Ordinal)||
                item.desc.StartsWith("概念体",StringComparison.Ordinal))continue;
            if(g.name is not ("老妈妈的融雪" or "坎诺特的触须")||
                !item.desc.StartsWith("加工品",StringComparison.Ordinal))return false;
            found=true;
        }
        return found&&Carriers(r,Goal.Fight).Length==0;
    }
    internal static string TravelHold(Run r){
        if(r.PoolHold||LunchCoach.VerifyFirst(r))return "先重新核对本区位置和行动力。";
        int? ap=LunchCoach.Stat(r,"行动力",false,99);
        if(ap==0)return "行动力为 0。先看本格和离场提示，不按还能移动来买。";
        return ap==null&&r.WindowOwns("行动力")?"行动力读数待核。重新确认后再比较落点。":"";
    }
    internal static Result ForRun(Run r,string name,string kind,int? cost,Context s){
        if(!s.IsCurrent||!LunchCoach.Black||r.Done||LunchCoach.VerifyFirst(r))
            return new(Verdict.Verify,"先在当前区域核对本局余额，再试算。","");
        if(LunchCoach.ChainLocked(r))
            return new(Verdict.Verify,"已保护证据，本战停止补买。","先核对决战与编队。");
        string hold=s.Next is >=Goal.Fight and <=Goal.Safe&&
            (kind=="加工品"||kind=="概念体"&&name!="白模坎诺特")?TravelHold(r):"";
        if(hold!="")s=s with{Reachable=false};
        int keep=TrialFloor(r,s.Reserve);
        if(kind=="概念体"&&name!="白模坎诺特"){
            var carriers=Carriers(r,s.Next);
            s=s with{Carriers=carriers,HasEngine=carriers.Length>0,
                Reachable=s.Reachable&&carriers.Length>0&&Fits(name,s.Next)};
        }
        bool needFightMove=s.HasEngine&&s.Next==Goal.Fight&&s.Reachable&&kind=="加工品"&&
            (name is "标准引擎" or "气垫底座")&&OnlyNonCombatParts(r,s);
        if(needFightMove)s=s with{HasEngine=false};
        var result=QuoteCore(name,kind,cost,s with{Reserve=keep},ForestExchange.Bed(r));
        if(hold!=""&&result.Choice is Verdict.Prefer or Verdict.Compare)
            result=result with{Choice=Verdict.Verify,Why=hold};
        if(needFightMove&&result.Choice==Verdict.Prefer)
            result=result with{Why="现有加工品不能用于这次作战移动。"+result.Why};
        if(keep<0)return result;
        if(name=="恋心草"&&kind=="自然物"&&result.Choice==Verdict.Compare){
            var risk=ForestExchange.GrassRisk(r);
            if(risk.Caution)result=result with{Choice=Verdict.Save,Why=risk.Note+" 先稳住，别为涨估价冒险。"};
            else result=result with{Why="战后估价 +6，卖出才有锭。"+risk.Note};
        }
        int fixedCash=LunchCoach.MarkerReserve(r);
        string note=fixedCash>0?$"含已选定位 {fixedCash} 锭，另留 {keep-fixedCash} 锭。":
            LunchCoach.GoldReserve(r)>Math.Clamp(LunchCoach.Read(r).ReserveGold,0,999)
                ?"含险路尽头救援 10 锭，核实信物后解除。":
            keep>s.Reserve?$"本局已手填预留 {keep} 锭。":"";
        return note==""?result:result with{Terms=(result.Terms+" "+note).Trim()};
    }

    // The synthetic, name-only quote assumes a confirmed inventory. Both
    // player views use ForRun and verify the actual entry before quoting.
    internal static Result Quote(string name,string kind,int? cost,Context s)=>
        QuoteCore(name,kind,cost,s,ForestExchange.BedState.Held);
    static Result QuoteCore(string name,string kind,int? cost,Context s,ForestExchange.BedState state)
    {
        var held=new HashSet<string>(s.Held,StringComparer.Ordinal);
        bool pact=held.Contains("祭日之契");
        bool move=s.Next is Goal.Fight or Goal.Quiet or Goal.Merchant or Goal.Wish or Goal.Loss or Goal.Reveal or Goal.Safe;
        bool travel=move&&s.Reachable;
        var notes=new List<string>();
        Result Decide(Verdict v,string why)=>new(v,why,string.Join("  ",notes));
        Result Save(string why)=>Decide(Verdict.Save,why);
        Result Maybe(string why)=>Decide(Verdict.Compare,why);
        Result Check(string why)=>Decide(Verdict.Verify,why);
        if(!s.IsCurrent||string.IsNullOrWhiteSpace(name)||kind is not ("加工品" or "自然物" or "概念体"))
            return Check("先回零件箱核对本局，再选当前在售的零件。");
        if(s.Cash is not (>=0 and <=99999)||s.Reserve is <0 or >99999||cost is not (>=0 and <=99999))
            return Check("请核对随身锭、实价和预留。投资余额与零件估价均不计入。");
        int cash=s.Cash.Value,after=cash-cost.Value;
        int drain=s.Held.Count(x=>x=="生逝")+(name=="生逝"?1:0);
        if(after<0)return Save($"随身锭还差 {-after}。等待实际卖出到账。");
        if(after<s.Reserve&&cost.Value>0)return Save($"买后剩 {after} 锭，距预留还差 {s.Reserve-after}。先留钱。");
        if(after<s.Reserve)notes.Add($"免费不动余额，距预留还差 {s.Reserve-after} 锭。");
        else if(drain>0&&after-drain<s.Reserve)notes.Add($"买后剩 {after} 锭，计划留 {s.Reserve} 锭。");
        else notes.Add($"买后剩 {after} 锭，已留 {s.Reserve} 锭。");
        if(s.Free is <0 and >=-9999)return Check($"已超载 {-s.Free.Value} 件。可在店里整理，动身前先解除超载。");
        if(s.Free is not (>=0 and <=999))return Check("请在零件箱核对容量和持有件数。");
        int need=name=="多生苔藓"?4:1;
        if(s.Free<need){
            if(need==1){
                if(name=="标准引擎"&&held.Contains("报废轮子"))
                    notes.Add(pact?"能补相邻斜向，祭日之契下最多一步。":"标准引擎可走相邻八格、满次三次。换掉轮子会少直线两格的手段。");
                return Save("已满箱。若先买会超载一件，动身前须清出一格。可点换件试算。");
            }
            return Save("连同三个枯苔藓球需预留四格，暂缓。");
        }
        if(NotSold(name))return Check("常规商店非卖品。"+SourceHint(name));
        // Recheck the next carried cost even before choosing a destination.
        // Use the post-purchase count. No movement or sale is booked here.
        if(drain>0){
            if(after-drain<s.Reserve)
                return Save($"若带着生逝出发，下步扣 {drain} 锭后离预留还差 {s.Reserve+drain-after} 锭。先处理生逝或留钱。");
            notes.Add($"若带着生逝移动，下步共扣 {drain} 锭，估价不能抵扣。");
        }
        bool cup=held.Contains("金酒之杯")&&cash/5>after/5;
        if(cup)notes.Add($"金酒之杯会暂失 {(cash/5-after/5)*7} 点攻速，先算下场战斗。");
        if(drain>0&&held.Contains("金酒之杯")&&after/5>(after-drain)/5){
            cup=true;
            notes.Add("若带着生逝移动，还会跌过金酒档位。落地后核实到账再算。");
        }
        // Unverified names retain the comparison ceiling, never the discount.
        bool bed=held.Contains("空床")&&s.Free>=4&&s.Free-need<4;
        if(bed)notes.Add(state switch{
            ForestExchange.BedState.Held=>$"若买入后只剩 {s.Free-need} 个空栏，会失去空床的 6 点部署费减免。",
            ForestExchange.BedState.Legacy=>ForestExchange.BedCheck,
            _=>"同名记录未核实生效，请核对藏品编号与层数。"
        });
        if(held.Contains("悲伤的红"))notes.Add($"悲伤的红在箱内净增 {need} 件时，生命和攻击各加 {need*8}%（移出后重算）。");
        bool last=s.Free==need;
        if(last)notes.Add("买后满箱，后续奖励可能装不下。");
        if(held.Contains("板藤"))notes.Add("新零件可养板藤，估价尚未兑现。");
        Result Good(string why)=>Decide(after<s.Reserve||cup||bed||last?Verdict.Compare:Verdict.Prefer,why);
        if(kind=="加工品"){
            if(pact)notes.Add("祭日之契使加工品移动后损毁，本件最多按一步算。");
            else if(held.Contains("复得之轮"))notes.Add("耗尽可换随机加工品，下一件落点不确定。");
            if(!pact&&held.Contains("果腹"))notes.Add("果腹只免最后一次的行动消耗。");
            if(name=="小八界")return Maybe("随机去非作战点。换常规层时损毁，进出黑潭本身不损毁。不能保送黄店或指定出口。");
            if(name=="坎诺特的触须"&&s.Next!=Goal.Merchant)return Save("只去行商，先确认有合适的店。");
            if(name=="鸣笛"&&s.Next!=Goal.Fight)return Save("只去周围 12 格内作战点，无法替代进商店的路线。");
            if(name=="紧急逃生座椅")return Maybe("只去险路尽头、险路小径或险路恶敌，先确认对应落点。");
            if(name=="坎诺特特快")return Maybe("只去不期而遇并将其转为诡意行商，先确认有可达事件和购物预算。");
            if(name=="老妈妈的融雪"){
                if(s.Next==Goal.Fight)return Save("只能落到非作战节点，无法送到这场战斗。");
                if(!travel)return Maybe("先核实非作战落点和行动力。买下不加希望，成功移动后才加 2。");
                if(s.AfterPrice is not (>=0 and <=999)||s.Hope is not (>=0 and <=999)||s.KeepHope is <0 or >999)
                    return Maybe("到达非作战点后希望 +2。未核到达后的券价或当前希望，先不计入抓位。");
                int have=s.Hope.Value,ask=s.AfterPrice.Value,keep=s.KeepHope,needed=ask+keep,missing=needed-have;
                notes.Add($"希望 {have}，落地后预计 {have+2}，券价 {ask}，另留 {keep}。");
                if(missing<=0)return Maybe("当前已够这张券，不必单为希望花钱。");
                if(missing>2)return Maybe($"成功移动后还差 {missing-2} 希望，先别按能招来规划。");
                if(held.Contains(name))return Maybe("已记有融雪，先查是否还有可用次数。");
                return Good($"还差 {missing} 希望。须先移动、后开券，确认到账再招。");
            }
            if(!travel)return Maybe("先确认目标、移动范围、可用次数和行动力，别为刷配件花光钱。");
            if(name=="力反馈方向盘")return Maybe("只能同行或同列直达，先对照整层地图。"+(pact?"契约下最多一次。":"最多按两次规划。"));
            if(name=="鸣笛")return Maybe("只去周围 12 格内作战点一次，先核实距离与战力。");
            if(name=="坎诺特的触须")return Good("可去行商，抵达后才加 4 锭。");
            if(name is "一次性喷气背包" or "重弹簧")
                return Good("可免行动去已核实的目标。"+(name=="重弹簧"?"仅限周围 12 格。换常规层时损毁，进出黑潭本身不损毁。":""));
            if(name is "标准引擎" or "气垫底座"){
                string n=pact?"一次":name=="标准引擎"?"三次":"两次";
                int same=s.Held.Count(x=>x==name);
                if(same>0)
                    return Maybe($"已记 {same} 件{name}，逐件看剩余次数。够走计划中的路就先留钱。"+
                        (name=="标准引擎"&&held.Contains("报废轮子")?"另有轮子可走直线两格内一次。":""));
                if(name=="标准引擎"&&held.Contains("报废轮子"))
                    return Maybe($"轮子直线两格内一次。标准引擎补相邻斜向，最多{n}，先比剩余次数。");
                if(s.HasEngine)return Maybe("已有加工品，先核余次和范围，避免重复购买。");
                var priority=Good($"补齐这段移动，最多按{n}规划。");
                // This is the cost of losing a known option, not the price
                // or probability of seeing it again on the next shelf.
                if(priority.Choice==Verdict.Prefer&&cost>0&&s.RefreshFee is >0 and <=99999){
                    int spendable=cash-s.RefreshFee.Value-s.Reserve-drain;
                    if(spendable>=0&&spendable<cost.Value)
                        return priority with{Terms=priority.Terms+
                            $" 刷新后可动用 {spendable} 锭，同价货还差 {cost.Value-spendable} 锭。"+
                            "这段路非它不可就先别刷，原路能走就留钱。"};
                }
                return priority;
            }
            if(name is "报废轮子" or "报废假肢" or "试作外骨骼"){
                string range=name=="报废轮子"?"直线两格内":name=="报废假肢"?"相邻八格":"直线三格内";
                string count=name=="试作外骨骼"&&!pact?"两次":"一次";
                return Maybe($"限{range}，至多{count}。图上本来能走到就先留钱。");
            }
            return Maybe("逐项检查目标限制和代价，先和已有移动手段比较。");
        }
        if(kind=="概念体"){
            if(name=="白模坎诺特")return s.Next==Goal.Sell&&s.HighNatural
                ?Good("卖出单件估价至少 50 锭的自然物可触发一次，先核实可卖。")
                :Save("需单件估价至少 50 锭的自然物和卖出机会，总估价不算。");
            if(!Fits(name,s.Next))return Save(s.Next==Goal.Unknown
                ?"先选下一步，核对概念体的触发条件。":"当前去向不触发这件概念体，先留钱。");
            if(!s.HasEngine||s.Carriers is not {Length:>0} via)
                return Save("箱内未核到匹配去向的加工品。徒步和待买的零件都不算。");
            notes.Add(travel?(via.Length==1?"按已核实的"+via[0]+"移动试算。":"按已核实的一件加工品移动试算。"):"请核对"+string.Join("、",via)+"的落点、余次和行动力。");
            if(!travel)return Save("先核实能用加工品到达。徒步不触发。");
            return name switch {
                "白模鸟" when s.Next==Goal.Fight=>Good("本战攻速 +50，战后随机一件藏品，限一次。"),
                "涂装黎博利" when s.Next==Goal.Fight=>Good("加工品进作战点，本战攻速 +35。"),
                "白模狗" when s.Next!=Goal.Fight=>Good("进非作战点随机拿一件藏品，限一次。"),
                "白模鱼"=>Good("加工品移动补 3 护盾一次，先核护盾余量。"),
                "涂装佩洛" when s.Next==Goal.Wish=>Good("进得偿所愿可取一件随机藏品。"),
                "涂装阿戈尔" when s.Next==Goal.Loss=>Good("进失与得可取两件随机藏品。"),
                "洛伦茨之眼" when s.Next==Goal.Reveal=>Good("进羽瞰点可揭露全图一次，已明图则省下。"),
                "涂装坎诺特" when s.Next==Goal.Safe=>Good("进安全的角落可得一件随机加工品。"),
                _=>Save("当前落点未核实能触发这件概念体，先留钱。")
            };
        }
        return name switch {
            "多生苔藓" when held.Contains("板藤")&&s.Next==Goal.Grow=>Good("可用额外零件养板藤，先安排清箱或卖出。"),
            "薄葬草" when s.Next==Goal.Loss=>Maybe("失与得可以换更稀有的自然物，先核实愿意交换的目标。"),
            "种荚"=>Maybe("换区后才给种子，先核还有没有下一区域和空位。"),
            "血蕈"=>Maybe("每战估价 +2，后面还要打几场、能否卖出都要算。"),
            "回声玉米"=>Maybe("每招一人估价 +3，不能为了估价花掉预留希望。"),
            "雾滚草"=>Maybe("每揭示一个节点估价 +1。已知节点多时留钱。"),
            "血橙"=>Maybe("进非战斗点估价 +2，连打作战不用优先。"),
            "生逝"=>Maybe($"保持预留最多可付 {(after-s.Reserve)/drain} 次移动。每份每次增加 3 估价，卖出才计收入。"),
            "种子"=>Maybe("先找到可培育的秘境行商，再决定要不要占格。"),
            "霜晶树"=>Maybe("完美作战估价 +4，一旦漏怪即有损毁风险。"),
            "恋心草"=>Maybe("每战估价 +6。战斗中扣目标生命时有额外损失，先核生命与护盾。"),
            "浪花"=>Maybe("移动后估价随机变化，别把涨价算成保底。"),
            _=>Maybe("以实际卖出和格子周转为准，没合适目标就留给下一家。")
        };
    }
}
