// SPDX-License-Identifier: AGPL-3.0-only
using System.Globalization;

namespace Tide;

// One counterfactual at a time. Never use the inventory, roster, result or score at the
// end of the run as evidence for an earlier decision. No implicit ordering by timestamps.
internal static class TurningPoint
{
    internal enum Kind { Life,Deploy,Skill,Timing,Route,Hope,Shop,Vision,Chance }
    internal enum State { Missing,ReadBack,Random,Check,Neither,Keep,Both,Change }
    internal sealed record Form(string Title,string Unit,string Help,params string[] Fields);
    internal sealed record Report(State Status,string Title,string Original,string Alternative,string Advice)
    {
        internal bool Changed=>Status==State.Change;
    }
    internal sealed record Entry(int Index,Kind Mode,string PlanA,string PlanB,Report Result);
    internal static Entry? First(IEnumerable<Entry> entries)=>entries
        .Where(x=>x.Index>=0&&x.Result.Changed).OrderBy(x=>x.Index).FirstOrDefault();
    internal static Form Describe(int topic,Kind mode)=>mode switch {
        Kind.Life=>new("放漏","生命","选同一口径。按战斗合计就填总扣点，按纯生命就只填穿盾后的损失。快照须核对，别重复抵盾。计数走满仍可能扣血。",
            "目标生命","原扣血","改后扣血","至少保留"),
        Kind.Deploy=>new("落地","费","只看这一刻。普通干员需一格，豁免填 0。按现价，冷却红圈消失再填 0。暂等不下人按 0 费、0 位、0 秒，另核空窗。",
            "手头费用","原费用","改后费用","剩余位置","原占位","改后占位","原冷却 / 秒","改后冷却 / 秒"),
        Kind.Skill=>new("储能","次","看已亮的可用次数。8 / 13 可能是下一次的进度。只比较现在能放几次，锁技、间隔与留给下波的次数另算。",
            "已有次数","原消耗","改后消耗","留给下波"),
        Kind.Timing=>new("接敌","秒","填同一倍速下的战斗秒数，去掉暂停。分别算到实际生效，含回场、技力、前摇和弹道。刚好压线需逐帧核实。",
            "危险前余时","原需时","改后需时","安全余量"),
        Kind.Hope=>new("希望","希望","只算可用希望与同券实价。跳过填 0，进阶不新增席位。要核实临时、暂离与下一战缺口，未开的券不算战力。",
            "可用希望","原开销","改后开销","后续预留"),
        Kind.Shop=>new("商店","锭","用手持锭，不借投资余额。取锭后重读，刷新另开一步。比较只买一件、留钱离店等可见选择，保留结局与持锭档位。",
            "随身锭","原总价","改后总价","必须留下"),
        Kind.Vision=>new("识别分歧","","对照当步完整画面，查价格、券面、是否已拿到或是否仍在场。读数冲突先校正，单帧疑点不归责操作。"),
        Kind.Chance=>new("随机揭晓","","当时还未揭晓的敌人分支、商店、券面或奖励，不能当成已知。退回选择前，只比较那时能确认的保底。"),
        Kind.Route when topic==6=>new("行动力","点","同层比较，分别填走完分支的行动消耗，给回程或出口留底。零件格不算行动，换层、融雪或消耗留存券后要重读。",
            "当层行动","原路消耗","改路消耗","回程预留"),
        Kind.Route when topic==5=>new("入画准备","生命","比较付目标生命的选择，如无封长盒原价 5。护盾和通宝不能代付，至少留 1。另核燃烛和画里实际可用的人。",
            "目标生命","原路扣血","改路扣血","至少保留"),
        Kind.Route when topic==4=>new("构想","缕","出发价含刷新和纵移。先验付后负荷，再付事件，没落袋的返还不借用。两路用相同每缕负荷，如改变临界点需分步核。",
            "现有构想","原出发价","改出发价","最后预留","思绪负荷","临界点","每缕负荷","原事件价","改事件价"),
        Kind.Route when topic==3=>new("抗干扰","点","只比一跳。纵移与进树篱各填 0 或 1。中途只算已核实的一次常规 +1，填 1，否则填 0。特殊回满、多重改写和突破上限请分步。",
            "当前指数","原纵移","改纵移","最后预留","原进树篱","改进树篱","原途中 +1","改途中 +1"),
        _=>throw new ArgumentOutOfRangeException(nameof(mode))
    };

    internal static string Focus(int topic,string? stage,Kind mode)=>(topic,stage,mode) switch {
        (3,"ro3_b_7" or "ro3_b_7_b",Kind.Life)=>"双王的基础目标价值各为 30。先核减免和护盾，不能把一位首领算成一点。",
        (3,"ro3_b_7" or "ro3_b_7_b",Kind.Skill or Kind.Timing)=>"一王退场后另一位提速。按提速后的抵达时间倒推第二轮技能。",
        (4,"ro4_b_7",Kind.Life or Kind.Timing)=>"转场后计数走满也要看终点。分批核掉血，查最后一只到达前还有谁能拦。",
        (5,"ro5_b_4" or "ro5_b_5_b",Kind.Deploy)=>"看本战剩余位，别用编队人数。核投出通宝是否减位、撤下后谁接手。",
        (5,"ro5_b_7",Kind.Life or Kind.Skill)=>"目标只剩一点时先保眼前。两次技能就绪之间，还要核是否用过又转好。",
        (6,"ro6_b_6",Kind.Life)=>"按连续扣血分段，先看剩余目标能否承受下一批。扣得多不等于这步失误。",
        _=>""
    };

    internal static string ThemeNote(int topic)=>topic switch {
        6=>"本层行动力与零件箱分开。融雪前后分步，留存券先核实还能否用。",
        5=>"画内先查编队限制和伺烛客，通宝与随身锭分账。生命代价不能拿护盾支付。",
        4=>"出发付构想后先验阻滞，混乱另查走步扣血、部署费和技力。",
        3=>"先付纵移，再核密文板效果，进树篱另付。临时与派遣干员单独核。",
        _=>""
    };
    // Only a reading/display hint from this exact visit. Manual or unverified
    // values must never graduate to a checked branch on their own.
    internal static string AtStep(int topic,Step? step){
        var b=step?.board;
        if(b==null)return "这一步没有地图快照。请按当时画面填写。";
        if(b.floor!=step!.floor||b.rewrite)return "层数不符或地图经过改写，先核原图。";
        var lines=new List<string>();
        void Put(string name,int? n){if(n is >=0 and <=9999)lines.Add(name+" "+n);}
        if(topic==6&&MapMeters.For(b) is {} m){
            foreach(string k in new[]{"行动力","目标生命值","希望"})Put(k,m.At(k));
        }else if(topic==5&&b.Garden is {} g){
            Put("生命",g.Life);Put("希望",g.Hope);Put("烛",g.Candle);
        }else if(topic==4&&b.MindMap?.Meter is {Valid:true} mind){
            lines.Add("构想 "+mind.Label);
        }else if(topic==3&&b.template=="sami"){
            if(b.resources.TryGetValue("抗干扰指数",out var v)&&int.TryParse(v,out int n))Put("记录指数",n);
        }
        if(b.gold!=null&&b.savedGold!=null&&b.savedGold!=b.gold)lines.Add("锭数不一致，查原图");
        else Put(b.gold!=null?"画面锭":"记录锭",b.gold??b.savedGold);
        return lines.Count>0?"这一步的快照参考　"+string.Join("　",lines)+"。复核后再用。":"快照没有可核的数值，按原图补。";
    }

    // Imports are opt-in and for empty cells only. A stale manual override must not pair
    // with a window value; importing a number never imports confirmation.
    internal static Dictionary<int,string> Hints(int topic,Kind mode,Step? step){
        var hints=new Dictionary<int,string>();
        var b=step?.board;
        if(b==null||b.rewrite||b.floor<1||b.floor!=step!.floor||!b.ok||b.nodes.Any(n=>n.manual))return hints;
        bool matches=topic switch{
            6=>MapMeters.For(b)!=null,
            5=>b.template=="sui"&&b.Garden!=null,
            4=>b.template=="sarkaz"&&b.MindMap!=null,
            3=>b.template=="sami",
            _=>false
        };
        if(!matches)return hints;
        void Add(int? v,int i=0,int limit=999){if(v is >=0&&v<=limit)hints[i]=v.Value.ToString(CultureInfo.InvariantCulture);}
        if(mode==Kind.Shop){
            if(b.gold==b.savedGold&&b.gold is >=0&&(topic!=6||MapMeters.For(b)?.VerifiedGold(b.gold)!=null))Add(b.gold,0,9999);
        }else if(mode==Kind.Route){
            if(topic==6)Add(MapMeters.For(b)?.At("行动力"));
            if(topic==5)Add(b.Garden?.Life);
            if(topic==4&&b.MindMap?.Meter is {Valid:true} m){Add(m.Ideas);Add(m.Weight,4);if(m.Capacity>0)Add(m.Capacity,5);}
            if(topic==3&&b.resources.TryGetValue("抗干扰指数",out var v)&&int.TryParse(v,out int n))Add(n,0,99);
        }else if(mode==Kind.Hope)Add(topic==5?b.Garden?.Hope:MapMeters.For(b)?.At("希望"));
        else if(mode==Kind.Life)Add(topic==5?b.Garden?.Life:MapMeters.For(b)?.At("目标生命值"));
        return hints;
    }
    readonly record struct Side(bool? Safe,string Note);
    static string N(decimal v)=>v.ToString("0.###",CultureInfo.InvariantCulture);
    internal static Report Evaluate(int topic,Kind mode,string[] fields,bool confirmed){
        Report Pending(string message)=>new(State.Missing,"缺少当时信息","","",message);
        if(topic is <3 or >6||!Enum.IsDefined(mode))return Pending("主题或比较项不符。");
        var form=Describe(topic,mode);
        if(mode==Kind.Vision)return new(State.ReadBack,"识别待核","","",form.Help);
        if(mode==Kind.Chance)return new(State.Random,"保留随机性","","",form.Help);
        if(fields.Length!=form.Fields.Length)return Pending("两边条件未填全。");
        var a=new decimal[fields.Length];
        for(int i=0;i<a.Length;i++){
            string name=form.Fields[i],s=fields[i]?.Trim()??"";
            bool seconds=mode==Kind.Timing||mode==Kind.Deploy&&i>=6;
            int max=mode==Kind.Route&&topic==4?999:mode==Kind.Route&&topic==3?99:9999;
            if(s.Length==0)return Pending("先补「"+name+"」。看不清就留空，不按零算。");
            if(s.Length>10||!decimal.TryParse(s,seconds?NumberStyles.AllowDecimalPoint:NumberStyles.None,CultureInfo.InvariantCulture,out a[i])
               ||s.EndsWith('.')||a[i]<0||a[i]>max||decimal.Round(a[i],3)!=a[i])
                return Pending("检查「"+name+"」的范围，填 0 至 "+max+(seconds?"，秒数最多三位小数。":" 的整数。"));
        }
        int I(int i)=>(int)a[i];
        if(mode==Kind.Route&&topic==3&&new[]{1,2,4,5,6,7}.Any(i=>a[i]>1))return Pending("本次只核一跳，每项填 0 或 1。");
        if(mode==Kind.Route&&topic==4&&(a[5]<=0||a[6] is <1 or >9||a[0]*a[6]>a[4]))return Pending("负荷、临界点或每缕负荷有冲突。先核画笔、年代与修正。");
        bool life=mode==Kind.Life||mode==Kind.Route&&topic==5;
        if(life&&a[0]==0)return Pending("当时目标生命已归零，请回到扣血前一步。");
        var floor=life?Math.Max(1,a[3]):a[3];
        Side Balance(decimal balance,string path=""){
            string unit=form.Unit;
            string exp=path+"余 "+N(balance)+" "+unit+"，底线 "+N(floor);
            if(balance<floor)return new(false,exp+"，差 "+N(floor-balance)+" "+unit);
            return new(true,exp+"，守住底线");
        }
        Side Compare(int i){
            var cost=a[i];
            if(mode==Kind.Deploy){
                var blocked=new List<string>();
                if(cost>a[0])blocked.Add("差 "+N(cost-a[0])+" 费");
                if(a[i+3]>a[3])blocked.Add("差 "+N(a[i+3]-a[3])+" 个位置");
                if(a[i+5]>0)blocked.Add("回场还要 "+N(a[i+5])+" 秒");
                if(cost==0 && a[i+3]==0 && a[i+5]==0)return new(true,"此刻不花费、不占位，另核空窗与实际能否接敌");
                return blocked.Count>0?new(false,string.Join("，",blocked)):new(true,"可付 "+N(cost)+" 费，余 "+N(a[0]-cost)+" 费、"+N(a[3]-a[i+3])+" 位，冷却已好");
            }
            if(mode==Kind.Timing){
                decimal slack=a[0]-cost-floor;
                return slack==0?new(null,"扣安全余量后刚好压线，核生效帧"):new(slack>0,slack>0?"余量外还早 "+N(slack)+" 秒":"安全线差 "+N(-slack)+" 秒");
            }
            if(mode==Kind.Route&&topic==3){
                var pass=new SamiPassage(I(0),I(i)==1,I(i+5)==1?SamiCredit.Migration:SamiCredit.None,I(i+3)==1);
                if(pass.AtNode<0)return new(false,"纵移前差 1 点，不能先借回补");
                string line="纵移后 "+pass.AtNode+" → 回补后 "+pass.Available+" → ";
                if(!pass.Valid)return new(false,line+"进树篱差 1 点");
                return Balance(pass.After,line);
            }
            if(mode==Kind.Route&&topic==4){
                if(cost>a[0])return new(false,"出发还差 "+N(cost-a[0])+" 缕");
                var entry=new Mind(I(0)-I(i),I(4)-I(i)*I(6),I(5));
                if(entry.Status=="阻滞")return new(false,SarkazTravel.ReleaseHint(entry)+"。不能先抵扣事件价。");
                string line="抵达负荷 "+entry.Weight+"/"+entry.Capacity+" "+entry.Status+" → ";
                decimal left=a[0]-cost-a[i+6];
                return left<0?new(false,line+"不借返还，事件还差 "+N(-left)+" 缕"):Balance(left,line);
            }
            if(cost>a[0]&&!life)return new(false,"当时还差 "+N(cost-a[0])+" "+form.Unit);
            if(life&&cost>=a[0])return new(false,"净扣 "+N(cost)+"，目标生命无法保住");
            return Balance(a[0]-cost);
        }
        Side left=Compare(1),right=Compare(2);
        Report Answer(State status,string title,string hint)=>new(status,title,left.Note,right.Note,hint);
        if(!confirmed||left.Safe==null||right.Safe==null)return Answer(State.Check,"先核对条件",
            !confirmed?"只算这道门槛。备选必须当时可见、可选，能守住原职责并承担代价。未确认不列为转折。":"卡在时间线上，核对先后帧。");
        if(left.Safe==true&&right.Safe==true)return Answer(State.Both,"两手都过线","两种做法都守得住这条底线。再比较后续威胁与替换代价，不凭余额改选。");
        if(right.Safe!=true)return left.Safe==true
            ?Answer(State.Keep,"保留原案","备选反而过不了这道门槛。检查下一步，不把这一手判错。")
            :Answer(State.Neither,"两手都受限","这个备选救不了当前缺口。往前查预留、编队或接敌时机，不推断必败。");
        string advise=mode switch{
            Kind.Life=>"先处理高扣血目标，按净损失重新分配漏怪预算。若挡不住或换守会漏别路，撤回这个改选。",
            Kind.Skill=>"把可用次数留到危险波。若存不住或早开才能保人，先保当下。",
            Kind.Timing=>"从接敌倒推提前量。实际攻击范围、技力或相位有变就重算。",
            Kind.Deploy when a[2]==0&&a[5]==0=>"先核已有阵容能否守到费用或位置腾出。0 费、0 位不代表一定有替补可下，若要等到回场，还要比较接敌时间。",
            Kind.Deploy when a[6]>0=>"优先能立即落地的替补，回场中的人不能救这一下。替补挡不住就提前查上一波撤退点。",
            Kind.Deploy=>"按当前标价和剩余部署位核对。费用、位置有变化就重算，另查地块、朝向与开技，不能据此判定接得住。",
            Kind.Route=>ThemeNote(topic)+" 改路后重新看目标条件。",
            Kind.Shop=>"少买或留锭离店，先守硬预留。若原商品是眼前唯一救命手段，先重评这笔底线。",
            _=>"考虑低价补位或跳过，留够下一笔希望。缺唯一职责时先保这场。"
        };
        bool operation=mode is Kind.Life or Kind.Skill or Kind.Timing or Kind.Deploy;
        return Answer(State.Change,operation?"操作可调整":"运营可调整",advise);
    }
}
