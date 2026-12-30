// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
namespace Tide;

internal static partial class LunchCoach
{
    internal sealed record WaveTrace(string Enemy,int Wave,int Route,string From,string To);
    internal enum Challenge { Block,Air,Heal,Reveal,Burst,Lure }
    internal static string CheckLabel(Challenge p)=>p switch{
        Challenge.Block=>"接线",Challenge.Air=>"对空",Challenge.Reveal=>"反隐",Challenge.Heal=>"治疗",
        Challenge.Lure=>"诱导",_=>"爆发"
    };
    internal sealed record Breakpoint(string Title,string Advice,Challenge Job,int Block=1,bool LotusOnly=false);
    internal static bool Specific(Run r,Field f)
    {
        if(r.Done||f.Target is not {} s||Target(r)?.id!=s.id||s.id.StartsWith("ro"+Theme+"_",StringComparison.Ordinal)==false)return false;
        if(r.Stage!=null&&r.StageId!=s.id||f.Prep is {Comparing:false} or {Certain:false})return false;
        return s.id==Read(r).Target||s.id==r.StageId||s.id==r.BossGoal||
               Preview(r) is {Options.Length:1} one&&one.Options[0].id==s.id;
    }
    internal static IReadOnlyList<WaveTrace> Directions(string id)=>WaveIndex.TryGetValue(id,out var v)?v:Array.Empty<WaveTrace>();
    internal static string PathCue(string id,WaveTrace w)
    {
        var foe=Dangers.Value.GetValueOrDefault(id)?.enemies.FirstOrDefault(o=>o.id==w.Enemy&&o.min>0);
        return foe==null?"":$"第 {w.Wave} 波   {foe.name}   ·   {w.From} → {w.To}   R{w.Route}";
    }
    // The device charges DP now. Its part is only a post-battle reward.
    // Keep the comparison separate from inventory, ingots, and the wave solver.
    internal static string VaultMargin(string id,int? cash,int? reserve)
    {
        if(!Black||id!="ro6_t_7")return "";
        const int fee=50;
        if(cash is not (>=0 and <=999))return "款到出货要 50 部署费。先填可用费，再看能否兼顾守线。";
        int left=cash.Value-fee;
        if(left<0)return $"款到出货还差 {-left} 点部署费，先守线。";
        if(reserve is not (>=0 and <=999))return $"仅开装置后余 {left} 费。守线用量待核，先别急着开。";
        int both=left-reserve.Value;
        return both<0?$"首选留 {reserve} 费后，款到出货还差 {-both} 费。先保首选。":
            $"首选留 {reserve} 费，再花 50 开一次，余 {both} 费。另核拾取人手和费用。";
    }
    internal static Breakpoint[] Breaks(string stage)
    {
        static Breakpoint B(string t,string msg,int need)=>new(t,msg,Challenge.Block,need);
        static Breakpoint A(string t,string msg)=>new(t,msg,Challenge.Air);
        static Breakpoint D(string t,string msg)=>new(t,msg,Challenge.Burst);
        // These are milestones or trigger conditions. Never time a rush from the
        // configured wave index. A map may change phase without spawning a wave.
        switch(stage){
            case "ro6_c_2":return new[]{
                B("选一个口接敌","蓝门左右上下各有一格。先定人手守哪边，再用路障逐步封另外三边。缺费时先挡眼前会漏的一路。",1),
                B("留费等改道","例如守右边，路障先左、再上、再下。若每块 10 费，三块加 11 费先锋和 24 费重装共要 65 费，分批下。路障也要等再部署。",1),
                D("汇流时转火","把输出覆盖到汇流格和前一格，见角兽聚拢再交群伤。检查阻挡余量和技能空窗，别把已编队的治疗当成已经部署。")
            };
            case "ro6_n_7_2":case "ro6_e_7_2":
                bool urgent=stage=="ro6_e_7_2";
                return new[]{
                    A(urgent?"紧急开局":"开局对空",urgent?
                        "三个蓝门横向的掩体都没了。开局多 2 名战场深视炮手、4 名法术大师 A2。先护住第一处输出高台，检查 H13 到 G1 的对空。":
                        "先看 H13 到 G1 的法术大师和蓝门前的掩体。对空够用再补地面，留一轮技能给下一批。"),
                    A("校车接近","庆典校车近地悬浮，能载两名乘客，自身不攻击。先核 G11 到 G1 的射程，留一轮输出接乘客。别只看车还剩多少血。"),
                    B("四挡缺口","G10 往 C1 的撼地遗众，单人要空出四挡。挡不住就提早集中高频火力，每 10 次有效损血能再叠一层流血。",4),
                    D("马特奥上尉","看 B12 往 C1 的上尉。先确认能选中，再交爆发。若前排离场，先核部署位和再部署倒计时，准备好替补。")
                };
            case "ro6_t_7":return new[]{
                D("打破保险柜","先守通往蓝门的路，再让输出覆盖保险柜。破柜后派干员到掉落格拾取。先保住防线，再争取在结束前多捡几件。"),
                D("留人拾取","先用低费、已转好的牌去捡，核对能否落在奖励格。拾取后人若离场，别把这张牌算进守线。右边试算的是火力。"),
                D("款到出货","装置亮起后，守得住再考虑花 50 部署费，战后得 1 个零件。箱满先想好留哪件，实际到账再记。")
            };
            // Random packs in level_rogue6_t-2. Do not add any one pack to the fixed wave index.
            case "ro6_t_2":return new[]{
                D("追踪真身","盯真圆仔上车。按车辆最初的上、中、下三排，分别守中、下、上路。已经换位又没跟住时，不指定一路，先留能转火的输出。"),
                B("只拦真车","两辆替身车会在门前掉坑。拦真车须单人空出三挡，按战斗栏费用核对能否及时落地，也可在到门前击破。",3),
                D("车破后接力","把第二段伤害留给下车的圆仔。注意车的位置和攻击覆盖，打掉车不等于结束。")
            };
            case "ro6_b_6":return new[]{
                B("先接豕兽","I10 来的狂暴凶豕兽一只占两挡。别让猎手先占掉余量。",2),
                A("双线飞行","第 2、3 波看 F1 和 H1，核对 F12、D10 附近的对空覆盖。首领升空后重新核射程。"),
                B("撼地遗众","第 3 波看 I10。一只要单人空出四挡。清掉身前杂兵，撑不住就用高频伤害提前削血，每 10 次有效损血可再叠一层。",4),
                D("转阶段","确认重生或形态切换后再接输出。不要把一轮技能分给两个阶段。")
            };
            case "ro5_b_7":return new[]{
                B("矩兽前段","E11 出发，先往 H11。首次跌破半血前占三挡。别让同路小怪先占位。",3),
                B("矩兽首次低于半血","矩兽改占四挡，移速和攻击提高。压血前先清身前，单人余挡够再开火。",4),
                new Breakpoint("击倒前","提前抬全队血线，分清矩兽击倒与后兽转阶段。先核治疗覆盖，再交最后一轮。",Challenge.Heal),
                D("后兽转场","后兽登场满 360 秒或矩兽退场会转阶段。其他敌人可能改道，确认能打再交第二轮。")
            };
            case "ro4_b_8":return new[]{
                D("首区解封","沿 E2 这一路看封列。先借「仅剩的创意」解封，再交输出。新落地的人不按立刻能动算。"),
                D("跨区回场","前区封列会强制退场。换区重看牌价和冷却，费用封顶也可能来不及。解封前另留接替人。"),
                new Breakpoint("重铺续航","先看谁能解封、谁吃真伤，再补治疗。避开即将封印的列，换区把上一手清空重填。",Challenge.Heal)
            };
            case "ro3_b_5":case "ro3_b_5_b":{
                var flip=stage=="ro3_b_5_b";
                return new[]{
                    A(flip?"炮火中枢":"先看空路",flip?"D1 来机经 D10、F10 向 H3。先保对空，木裂走另一条线。":"D1 一侧注意飞行敌人和寒霜减攻速。确认高台能持续打到，不要把诱导物算对空。"),
                    new Breakpoint("诱导回拉",flip?"木裂从 G12 经 C11、G8 转向左上。远离 H2 找可达近战格回拉。":"木裂从 H2 经 C3、G6 转向右上。远离 G12 找可达近战格回拉。",Challenge.Lure),
                    D("减伤后接爆发","首次到 70%、40%、10% 血线各触发 3 秒加速和八成物法减伤，连触能叠时间。看状态结束再交下一轮。")
                };
            }
            case "ro3_b_7":case "ro3_b_7_b":return new[]{
                D("双王交错","E2 出发的大地之鞭靠连续伤害叠攻速与攻击。D12 来的历法之王能穿过阻挡者。别把两个起点都当站桩位。"),
                new Breakpoint("交叉点名","征服打历法之王周围，物理。敕令打大地之鞭周围，法术。两者都能晕，治疗与接线分开站。",Challenge.Heal),
                D("一王离场","另一位提速、双抗提高，技能转向我方。先给第二位留好输出和承伤，别同时交空。")
            };
            case "ro4_b_7":return new[]{
                new Breakpoint("扑灭尼卢火","火越多，奎隆受的物法伤害越低。先核谁能治疗火所在格，再准备爆发。",Challenge.Heal),
                A("护送莲座","核实圣杯来路与高台覆盖。尽早把决战要用的人送到保护目标，别只顾眼前清场。"),
                D("棒喝之前","转场会清场。先确认莲座已经送达所需人手，再压进决战。"),
                new Breakpoint("无忧觉","只核莲座已送达的人。转场时清空这批人的再部署冷却，费用按决战手牌重看。后续撤退要再核冷却。",Challenge.Burst,LotusOnly:true)
            };
            case "ro3_b_6_b":return new[]{
                A("无人机分路","首组先认御4或护障·P。第二组从 I7 分路，看清朝向再分配对空，不能从开局猜第二组。"),
                new Breakpoint("影刃","对照 D13、F7 的隐匿来路，确认破隐范围或阻挡格。",Challenge.Reveal),
                D("克雷松停留","H7 起步，先看 H12、D12，再看 B11。等闪现落点、设施和实际可打状态，重复停留分开算。")
            };
        }
        var picks=new List<Breakpoint>();
        // Extra advice should not displace other selected threats such as air and stealth.
        if(stage is "ro6_b_4" or "ro6_b_4_b"){
            picks.Add(new("分担痛吼","卡德霍优先打阻挡数最高的人。痛吼由范围内单位分摊物伤，先核承伤和治疗，再调站位。",Challenge.Heal));
            picks.Add(D("化身接力",stage=="ro6_b_4_b"?"痛楚化身分别看 C3、C11、G7。留第二轮清场，别把三路压在同一个开技窗口。":"卡德霍倒下后还要应付猎犬和痛楚化身。盯住 G4 来路，预留下一轮输出。"));
        }
        if(stage is "ro5_b_2" or "ro5_b_2_b"){
            bool alt=stage=="ro5_b_2_b";
            string healer=alt?"昭烈君":"玉双剑",blade=alt?"文衡君":"枣大刀";
            picks.Add(D("拆开互保",healer+"会治疗三者中生命最低的一位并清异常，另两人在场时自身有物法减伤。先核集火窗口。"));
            picks.Add(D("穿挡追击",blade+"被挡后会加速穿挡并伤及周围，提前在后段补远程火力，别只堆挡数。"));
        }
        if(stage is "ro6_e_5_3" or "ro4_n_5_4" or "ro4_e_5_4" or "ro5_sv_7" or "ro5_sv_7_dlc1"){
            picks.Add(new("骑士爆炸箭","凋零骑士的爆炸箭会波及目标周围四格。错开高台，确认治疗能同时覆盖。",Challenge.Heal));
            picks.Add(D("双骑退场","凋零骑士先退场时，仍在场的腐败骑士会强化。留好输出和接线，别让两人同时压到门前。"));
        }
        if(Dangers.Value.TryGetValue(stage,out var info)){
            bool customBoss=picks.Any(p=>p.Job==Challenge.Burst);
            var bosses=new HashSet<string>();
            foreach(var row in Directions(stage)){
                var foe=info.enemies.FirstOrDefault(o=>o.id==row.Enemy&&o.min>0);
                if(foe==null)continue;
                string where=$"第 {row.Wave} 波 · {row.From} 一侧";
                bool Mark(string m)=>foe.marks.Contains(m);
                void Include(Breakpoint b){
                    if(!picks.Any(p=>p.Job==b.Job&&p.Block==b.Block))picks.Add(b);
                }
                int n=Mark("hold4")?4:Mark("hold3")?3:Mark("hold2")?2:0;
                if(n>0)Include(B("单人挡"+n,where+"，对照"+foe.name+"的占位。先核词条、形态与挡数变化，再看余挡。",n));
                if(Mark("air")||Mark("hover"))Include(A(Mark("air")?"空中来敌":"低空状态",where+"，先核"+foe.name+"的高度、可选中状态和射程。"));
                if(Mark("hidden"))Include(new("反隐",where+"，先看"+foe.name+"是否仍隐匿。核显形区域，另留阻挡。",Challenge.Reveal));
                if(Mark("boss")&&bosses.Add(row.Enemy)&&!customBoss){
                    string name=foe.name.Split('，')[0];
                    picks.Add(D("首领 · "+name+" R"+row.Route,where+"，对照"+foe.name+"的阶段和可打窗口，别把复活或转场算进输出时间。"));
                }
            }
        }
        if(picks.Count==0)picks.Add(B("手动核对","按眼前路线选职责和时限，特殊出场、随机分支和无法阻挡的目标另核。",1));
        return picks.ToArray();
    }
}
