// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using P=Bento.Strategy.Reconstruction;
namespace Tide;

internal static partial class LunchCoach
{
    // Only a selected, still attainable route has a live advisory. A preview,
    // an old run and a branch that has already been settled have none.
    internal sealed record Hedge(string Lead,string Detail,string Crew){
        internal Role[] Posts{get;init;}=Array.Empty<Role>();
    }
    // The operator pair is a first-deployment estimate. Only compare the
    // optional two barriers with the fixed bonus, never the unknown live DP.
    internal static string PitOpening(int pair,int bonus){
        int total=pair+10,rest=total-bonus;
        return $"若两只路障各 5 费，连人共 {total} 费。"+
            (rest>0?$"单算加费还差 {rest}，先看场上余费。":"仅靠加费就够，仍要等路障冷却。");
    }
    internal static Hedge? CounterFor(Junction x,int id)
    {
        var r=x.Run;
        if(!x.Current||id<1||id>EndingBook.All.Length||!x.Live(id)||x.Step(id)>=EndingBook.All[id-1].Steps.Length||
            x.Lines.Any(v=>v.Key is "exclusive" or "zone" or "locked")||ChainLocked(r))return null;
        bool Has(string s)=>x.Got(s);
        int f=x.Floor;
        var scene=Catalog.Sami&&id==4&&x.H.PastRepairs==false&&!x.Paid?null:EndingScene(r,id);
        Hedge Show(string lead,string detail,params Role[] roles){
            // Use the same matching and availability rules as the live rehearsal.
            // A placeholder or an ambiguous skill is not a confirmed answer.
            string prefix=scene==null?"":scene.name+"  ·  ";
            if(scene!=null)detail="若已到本关，"+detail;
            if(Catalog.Sami&&id==3&&scene?.id is "ro3_b_6_b" or "ro3_b_6")
                detail+=FieldLinks.Cresson(r.Bag.Select(g=>RelicBridge.Match(g)).OfType<Benefit>().ToArray(),scene.id=="ro3_b_6_b");
            lead=prefix+lead;
            if(roles.Length==0)return new(lead,detail,"");
            if(x.Team?.Moving.Length>0)return new(lead,detail,"试派中，请先按试派后的名单核对人手。");
            bool formation=scene!=null&&r.Team.Count>0;
            var ready=scene==null?Routable(r,null):Ready(r,scene,formation||Read(r).TeamOnly);
            if(ready.Length==0)return new Hedge(lead,detail,"未核到可用名单。当前券先看"+string.Join("、",roles.Select(Title))+"。"){Posts=roles};
            var fit=BranchSeats(r,scene,ready,roles);
            string have=string.Join("、",fit.At.Where(s=>s!=""));
            string who=have.Length>0?(formation?"本场编队 ":scene==null?"候选 ":"未核编队，候选 ")+have+"。":"";
            return new Hedge(lead,detail,who+(fit.Gaps.Length>0?
                "先核"+string.Join("、",fit.Gaps.Select(Title))+"，有缺口再用券。":
                "先核首开与站位，别为同一职责重复花希望。")+(fit.Unclear>0?"部分技能待核。":"")){Posts=roles};
        }
        string EndCost()=>"敌方物法受伤 −20%。"+(Has("终结的实相")?"实相还会让敌攻 +20%，终战再添敌人。":
            Has("终结的躯体")?"躯体还会让敌攻 +20%。":Has("终结的骨架")?"骨架按基础代价准备。":"核实所铸的终结藏品，再看敌攻与增援。");
        bool fivePassed=Catalog.Sarkaz?f is 6 or 7 or 8:Catalog.Sui?f is 6 or 7 or 8:Catalog.Sami?f is 6 or 7:f>5;
        if(fivePassed&&id<=2||(Catalog.Sui||Catalog.Sarkaz)&&f==8&&id!=5)return null;
        if(scene!=null){
            if(Catalog.Sui){
                if(id==3&&scene.id=="ro5_dv_5")return Show("先核首开和治疗",AboutCandles(x),Role.Heal,Role.Block);
                if(id==5&&scene.id=="ro5_b_8")return Show("先保录忆这场","凝视仪器后还得打完录忆。战后核对小磨唧，拿到才按自然回费减半排下一战。",Role.Block,Role.Heal);
                if(id==5){
                    string opening=(Has("小磨唧")||Has("小磨叽"))?"自然回费减半，先接低费，再开主动回费。":"先核小磨唧与回费速度，别预支首轮技能。";
                    return Show("按本场部署",opening+(scene.name=="止变"?"已选分支不能退回，检查实际变体再排爆发。":"按实战核首轮敌人，不再改选阴影。"),Role.Income,Role.Block);
                }
                if(id==1||id==2)return Show("重投后再排开场",
                    "按最后投出的通宝核对条件和代价。敌攻也提高时先保接敌与治疗，别只算我方伤害。"+(x.Live(5)?"连打再留主动回费。":""),Role.Block,Role.Heal);
                if(id==3)return Show("只排可用伺烛客",
                    Has("云与漆")?"落地后 60 秒每秒流失 2% 最大生命，先让治疗覆盖再下输出。":"先核云与漆和开场失血，卷外名单不代表已燃烛。",Role.Heal,Role.Block);
                if(id==4)return Show("按已入卷的人排接敌","先查卷内的阻挡和治疗，再看第一轮输出。不能从卷外借人。",Role.Block,Role.Heal,Role.Burst);
            }
            if(Catalog.Sarkaz){
                if(id==1){
                    var env=new SarkazEffects(r,f);
                    return Show("按首费排接线",PageSeats(r,scene,env)+MixedPage(env)+CombinedCost(x),
                        Role.Block,Role.Relief,Role.Heal,Role.Burst);
                }
                if(id==2)return Show("首费和残影分开看",CombinedCost(x)+
                    (Has("十戒")?"十戒只让残影最大生命减半，不削本体。":"未确认十戒，按残影完整生命预留清场。"),Role.Income,Role.Block);
                if(id==3)return Show("核首费再放主力","先排低费接线。费用足够时保留第二轮爆发，不必专门多抓回费。"+CombinedCost(x),Role.Block,Role.Burst);
                if(id==4)return Show("先让治疗够到尼卢火",
                    "每多一处火，奎隆所受物法伤害再乘 0.8，四处约剩 41%。能奶满消火再交爆发。换场先核莲座送达名单。",Role.Heal,Role.Burst);
                if(id==5)return Show("按三个场地排接替",CombinedCost(x)+"核对每处留下的干员与再部署时间。"+EndCost(),Role.Income,Role.Burst);
            }
            if(Black&&id==2)return Show("先保模块，再排输出",ModuleAdvice(x),Role.Heal,Role.Income);
            if(Black&&id==1)return Show("先查起手费用","先下能及时接敌的低费位。沙盘会抬价，手里有牌不等于能马上部署。",Role.Block,Role.Income);
            if(Black&&id==3)return Show("按实际调谐效果开场",
                "先核怦然信标和调谐结果。"+(Has("怦然信标")?"我方生命 −40%，先查承伤与治疗。":"确认减益再算承伤。")+"已交的材料不能重复用。",Role.Guard,Role.Heal);
            if(Black&&id==4)return Show("为熄日留接班人",
                (Has("祭日之契")?"持契再部署时间延长 50%。":"先核祭日之契与再部署时间。")+
                (Has("生命蓝图")?"蓝图会强化敌人，首轮优先接线。":"按当前可上场名单排轮换，别让同一人同时负责两路。"),Role.Heal,Role.Block);
            if(Catalog.Sami&&id==1)return Show("保住首轮接敌","先确认治疗能跟上第一轮，再留爆发处理首领。不要回头补戴盔。",Role.Block,Role.Heal);
            if(Catalog.Sami&&id==3&&scene.id=="ro3_b_6")return Show("看装置再开爆发",
                "园丁等克雷松进入射程再开设施。普通解除无敌 5 秒，蓄满后 10 秒并清范围内苗圃。",Role.Burst,Role.Heal);
            if(Catalog.Sami&&id==4)return Show("核对重构后的队伍",
                (x.Paid?"按现有代价排接敌。":"先核重构是否已过，未交完再到连打取舍试算余下步骤。")+
                (Has("空间碎片")?"携带 −4，先看谁能兼任。":"核实携带人数。")+
                (Has("坍缩之种")?"攻击和生命已降，留接替位。":"")+
                (Has("深度灼痕")?"已减目标生命上限，不把护盾算进上限。":""),Role.Heal,Role.Burst);
            if(Catalog.Sami&&id==2)return Show("核落点再留爆发",
                "冲刺途中别硬挡。等冲刺结束再接敌，减伤结束再交爆发。酒神二技能还要核首开与覆盖，变体按当场路径排。",Role.Block,Role.Relief);
        }
        if(Catalog.Sami){
            if(id==1)return Show(Has("树痕之盔")?"带盔也能走常规线":"保住五层常规入口",
                "选前进，别戴盔。"+(x.Is(4)?"盔可留给重构修设施。":"先排接敌和治疗，爆发留给首领。"),Role.Block,Role.Heal);
            if(id==2){
                if(x.Step(2)>=4)return Show("已记戴盔，先分清实际首领","木裂冲刺结束再阻挡。虚无之偶另核实战变体。酒神二技能要能按时启动，别只按名字抓。",Role.Block,Role.Relief);
                string first=Has("树痕之盔")?"持盔还要在五层选择戴盔。":
                    x.Step(2)>=2?"已记宣告，先找可达的木裂前兆，搜营地后核实头盔。":
                    x.Step(2)==1?"先合并宣告，核实右侧改写点可以走到。":"取密文要承受 4 点坍缩，宣告右侧还得可达。";
                return Show("给木裂留第二个落点",first+"冲刺结束后再接手，别把替补提前放在冲刺路线上。",Role.Block,Role.Relief);
            }
            if(id==3&&Has("维度流质")&&f<=5)return Show("先核对是否还能去远见之构","五层带流质会转向永恒之尘，先确认路线，不为尚未确认的战斗花希望。");
            if(id==3&&f==7)return null;
            if(id==3&&scene?.id=="ro3_b_6_b")return Show("两路对空，转火先交接影刃",
                "先辨开局无人机，第二波重看左右。留阻挡或反隐接影刃，别撤空。等克雷松落点对齐爆发再开设施，2.5 秒可打，蓄满延至 5 秒并清范围内苗圃。",Role.Air,Role.Air,Role.Heal,Role.Burst);
            if(id==3&&(f==6||Has("无垠赠礼")||x.Step(3)>=2))
                return Show("先分清园丁和哨兵",(f==6?"路网不再加怪。":"已记赠礼，五层先别拿流质。")+
                    "先留续航和爆发。确认哨兵再拆两路对空、核反隐，园丁看装置窗口。",Role.Heal,Role.Burst);
            if(id==3){
                int picked=SamiRoute.NetworkFloor(r);
                if(picked>=2&&f>picked+1||f==5&&x.Step(3)==0&&picked<2)return Show("先核三线是否可达",
                    "核实路网取得层和无垠赠礼。确实错过时别再为这条线花希望。");
                return Show("为底路紧急留清杂位",(x.Step(3)==0?"先行一步征求凛视的意见，记下层数。":"先核路网取得层。")+
                    "路网加敌。下一层走底部紧急接命运，同名也要看红标和连线。两格都没有纵连。有纵移先扣抗干扰，直达不扣。捧花坍缩 +3。",Role.Area,Role.Air);
            }
            if(x.AskRepairs||x.LateSami&&x.H.PastRepairs==true||
                Has("坍缩之种")||Has("深度灼痕")||Has("空间碎片"))
                return Show("先核对已交的步骤","按实物和剩余步骤核算。"+(Has("空间碎片")?"携带已减 4，先查一人能兼顾的职责。":"")+
                    (Has("坍缩之种")?"攻击、生命已降，留接替位。":"")+(Has("深度灼痕")?"目标生命上限已降，不要把护盾当上限。":"")+
                    "在连打取舍核实进度，已交过的不用再留钱。",Role.Heal,Role.Burst);
            if(x.H.First>1)return Show("按剩余步骤复核","此前支付不再重算。只使用已重新确认的余额和替代物。",Role.Heal,Role.Burst);
            bool helm=Has("树痕之盔"),gift=Has("无垠赠礼"),love=Has("安玛的爱");
            var prep=helm?"树痕之盔可顶修设施的 50 锭。":f<5?
                "缺 50 锭可考虑木裂前兆搜营地。先算坍缩 +4 和绕路。"+(x.Is(2)?"二线仍要在五层戴盔。":"取盔后仍可选前进。"):"缺盔就比较 50 锭与携带 −4。";
            prep+=gift?"无垠赠礼可顶供能的 20 希望。":"供能另算 20 希望，有赠礼可替。";
            prep+=love?"安玛的爱只抵一次，定期维护换走后不能再交。":"遇到安玛的爱先比较买后余额。";
            return Show("修复星门前先分配替代物",(x.Live(3)&&f<=5?"三接四先守住三线，别提前拿流质。":"")+"清污染留 3 抗干扰。"+prep+"点「连打取舍」看逐步支付。",Role.Income,Role.Burst);
        }
        if(Catalog.Sarkaz){
            if(id==1)return Show("五层保常规战","尾页不报出名讳。负荷能通行也可能混乱，先看连打取舍。给弗莱蒙特转阶段留接替，按卡面费用补位。",Role.Block,Role.Burst);
            if(id==2){
                if(MayTakeCrown(x))return Show("戴冠前先算两件遗愿",
                    AtCrown(x)+"一起解读能卸下两件负荷，但誓言使部署费 +3。先保接敌，后续十戒只减残影生命。",Role.Income,Role.Block);
                string route=Has("巴别塔誓言")?CombinedCost(x):
                    Has("纯白花瓣")&&Has("无字地契")?"两件齐了，先到去伪存真解读，取得誓言才计部署费 +3。":
                    f>2&&f!=9?"先核是否漏记二层材料或誓言，错过戴冠式就保当前战。":"二层戴冠式选互戴冠冕。花瓣和地契要一起解读。";
                return Show(Has("十戒")?"十戒只削弱尊主的残影":"找能削弱残影的事件",
                    route+(Has("十戒")?"残影最大生命减半，首领本体按原强度准备。":
                      "取得誓言后若遇离去者的庭院，查看阿米娅纪念碑取十戒，只减残影一半生命上限。"),Role.Income,Role.Block);
            }
            if(id==3){
                if(fivePassed||Has("时与光"))return Show("检查下一战与思绪负荷",Has("时与光")?"每缕思绪负荷 +1，不再刷新找真相。先核行动能否通过。":"已过五层，核对是否进辉光天顶，不为过去的事件再花构想。",Role.Block,Role.Burst);
                if(f==9||x.Step(3)>=2)return Show("先看断章里的选项","核实是不是对应的断章。找扣响异音取时与光，已交过的 2 缕不再扣。",Role.Block,Role.Burst);
                return Show("给真相和赶路分开留构想",Has("先知长角")?
                    (x.H.InPlace||x.H.TruthOnMap?"真相已露就不用再刷。":"先看刷新是否免费。")+"用构想补足缺陷还要 2 缕，纵移另算。":
                    "先找失与得的方盒。拿到长角还要能刷新，入章另留 2 缕。选了莲瓣就不能两头走。",Role.Block,Role.Burst);
            }
            if(id==4&&Has("阿纳萨羯磨"))return Show("准备两轮精英输出","精英与领袖生命提高 50%，保留爆发轮换。",Role.Burst,Role.Heal);
            if(id==4&&fivePassed)return Show("先核实际六层","不能回头补狭路，先确认有无羯磨，再排两轮精英输出。",Role.Burst,Role.Heal);
            if(id==4)return Show("先算片瓣后的收入",
                (Has("片瓣")?"已拿片瓣，战斗收入按减半规划。":"若还没取片瓣，先买急需品再清锭。")+"双莲座先配两名独立对空，再查剩余构想。",Role.Air,Role.Air);
            bool made=Has("无终之钥")||Has("终结的骨架")||Has("终结的躯体")||Has("终结的实相");
            if(made||f==8||x.Step(5)>=3){
                return Show("按已铸的钥匙备战","别再重排遗愿。"+CombinedCost(x)+EndCost(),Role.Income,Role.Burst);
            }
            if(x.LastCheck&&x.H.LastOnly)return Show("先保最后一战","没有确认剩余事件，就别把遗愿算成已铸钥匙。",Role.Heal,Role.Burst);
            return Show("只求通关就少解读",(Has("绝望")?"孤注一掷交绝望就能铸钥。":Has("拯救")?"拯救会加敌攻，求稳别再解读成停止。":
                Has("停止")?"停止还要防终战增援。":"先取绝望就够。升拯救会加敌攻，停止还会增援。")+"铸钥基础代价是部署费 +2、敌方物法受伤 −20%。",Role.Income,Role.Burst);
        }
        if(Catalog.Sui){
            if(id==1)return Show("祠堂口直接行仪","只走常规线时，避免为可选分支损失技力或减慢回费。连打另看下一战。",Role.Block,Role.Heal);
            if(id==2&&x.Step(2)>0&&!Has("隐蝶墨")&&!Has("墨化残碑"))
                return Show("先核墨与残碑","步骤有记录，当前背包未见实物。别急着再买墨，也不要预判能奉碑。",Role.Reach,Role.Burst);
            if(id==2)return Show(Has("隐蝶墨")||Has("墨化残碑")?"墨钱不用再留":"先算榆蝶的交易",
                Has("墨化残碑")?"祠堂口选奉碑行仪，别再为拿碑追岁躯。":
                Has("隐蝶墨")?"岁躯血量跨场，落爪后集中打，战后确认残碑。":
                (Has("寅诗壶")?"持壶掷出至少一枚花钱才有优惠，至多 5 锭。没见实价仍按 30 留。":"备 30 锭走出钱选项，别把交清随身锭当作必得。")+
                (x.Live(5)&&x.Reset?"先取墨再点睛，免得余额清零。":""),Role.Reach,Role.Burst);
            if(id==3){
                bool cloud=Has("云与漆"),chess=Has("忘生珍珑");
                string start=cloud?"已持云与漆。":chess?"持棋盘找指点迷津，选棋盘对火、字盘对光，分明战后核实云与漆。":
                    "执棋前要凑齐 5 名伺烛客。掀翻棋盘后还得选取走棋盘，别只数已招人数。";
                return Show("先核落地治疗",start+(chess?"忘生珍珑会减去落地技力的 50%。":"")+
                    "云与漆让干员部署后 60 秒每秒流失 2% 最大生命。先查治疗能否及时开技。",Role.Heal,Role.Block);
            }
            if(id==4)return Show("卷内、卷外都要能接线",Has("无墨长卷")||f==7?
                "末狩只看已入卷人员。卷外王牌不能接班，先查阻挡、治疗和输出。可选人数不等于已入卷数。":
                (Has("无封长盒")?"先查雕伥是否清完，精英与领袖更硬。":"首家易与要付 5 点当前生命，护盾不抵。")+
                "提请起盒前，别送走沿途唯一治疗。查「连打取舍」再选人。");
            bool slow=Has("小磨唧")||Has("小磨叽");
            if(f==8)return Show("谋定前先核当前选项",!slow?"已经到了来去处，先看实际背包，不回头准备点睛。":
                x.H.Shadow?"若已经望向阴影，不再按可退回规划。先查反伤和轮换。":"求稳选清晰身影，望向阴影后不能撤回。自然回费减半，先补主动回费。",Role.Income,Role.Block);
            if(!slow&&!Has("追忆仪")&&x.Step(5)>0)
                return Show("先查仪器与实际余额","已记点睛，别重复清零。先核追忆仪、录忆战和小磨唧的实物。",Role.Income,Role.Block);
            return Show(slow?"自然回费减半，重排第一波":Has("追忆仪")?"录忆前留回费位":"先花会被清掉的资源",
                slow?"留主动回费和低费接线。求稳就跳过故肆额外加难的选项，别把它当通关条件。":
                Has("追忆仪")?"战后经验与锭已减半，别重复清空余额。录忆前先找回费。":
                (x.Live(2)&&x.Step(2)==0?"先核隐蝶墨。":"")+"点睛选点墨生器后，再确认点墨会扣 5 生命上限、清空希望和锭。先用有价值的券，录忆前留主动回费。",Role.Income,Role.Block);
        }
        if(id==1)return Show("别为原首领凑双盘","沿常规险路恶敌前进。多拿沙盘会增加部署费，留钱补队伍。",Role.Block,Role.Income);
        if(id==2)return Show("定位与部署费一起算",
            (Has("沙盘α")&&Has("沙盘β")?"双盘已定位，不再留定位费。部署费共 +5。":
                Has("沙盘α")||Has("沙盘β")?(Has("沙盘α")?"α 盘部署费 +2。":"β 盘部署费 +3。")+"查五层标记与实际报价。能再找就不先扣 50 锭，双盘会涨到 +5。":
                "商店 β 盘部署费 +3，线人选受雇取得 α 盘则 +2。双盘定位要付出合计 +5，首波紧先保接线。")+
            (Has("祭日之契")?"求稳可不选失恒常量。":""),Role.Income,Role.Block);
        if(id==4&&f<=2&&!Has("谒日之祈")&&!Has("祭日之契"))return Show("先保住救援的 10 锭","一、二层找险路尽头，先别把钱全投掉。后续灰坑需要持续保护探险者。",Role.Heal,Role.Block);
        if(id==4&&f>2&&!Has("谒日之祈")&&!Has("祭日之契"))
            return Show("先核救援进度","没见信物就先核已经做过的选择。不要回头留 10 锭或假定灰坑已开放。",Role.Heal,Role.Block);
        if(id==4&&f==6)return Show("按熄日现有队员准备",Has("祭日之契")?"持契使再部署时间延长 50%。看谁能及时接班，别重复排跨区。":"先确认区域与信物，别靠层号认定一定会打熄日。",Role.Heal,Role.Block);
        // Stage selection and holding the prayer do not prove either the
        // explorer's survival or the outcome of the button encounter.
        if(Black&&id==4&&f is >=3 and <=5&&Has("谒日之祈")&&!Has("祭日之契")){
            if(x.Step(4)>=2)
                return Show("先核对祭日之契","已记灰坑步骤，背包里还没核到契。先查战后收藏品，再安排移动和轮换。");
            // Keep the first reliable anti-air option ahead of an income bid.
            // A short-lived substitute or an uncertain skill cannot cover it.
            var ready=Routable(r,null);
            var first=FitCrew(r,null,ready,out var openings,Role.Air,Role.Block);
            string caution=Has("生命蓝图")?"已有蓝图，精英和领袖登场后的前 30 秒有物法减伤。":"求稳可跳过制图桌的生命蓝图。";
            string pit="按大红按钮前先确认探险者还在。灰坑里他不回费，也不能直接治疗。治疗留给接敌干员。";
            const string end="护到 240 技力会自动开技，战后核对祭日之契。";
            if(Read(r).Capacity==1)
                return Show("灰坑先核编队上限",pit+"目前只记了 1 个编队位，核对出战名单再排对空和接敌。"+end+caution);
            if(BranchSeats(r,null,ready,Role.Air).Gaps.Length!=0)
                return Show("灰坑先补稳定对空",pit+"别为回费换下唯一的防空人选。"+end+caution,Role.Air);
            if(first.Gaps.Length!=0)
                return Show("灰坑先补接敌",pit+"先留住对空人选，补一名能及时挡住地面敌人的干员。"+end+caution,Role.Air,Role.Block);
            // Only the fixed starting bonus counts here, not stage DP, future
            // income, the relic price, or a guess at the player's current DP.
            var costs=EntryCosts.For(r);
            if(first.Unclear==0&&costs.FlatStart>0&&x.Team is not {Moving.Length:>0}){
                // A valid assignment may not be affordable. For two distinct roles,
                // at most one cheaper eligible name can be taken by the other role.
                var prices=openings.Select(o=>(o.Id,o.Stable,Fee:costs.Card(o.Id,BossGuide.Rank(r,o.Id))?.First))
                    .Where(o=>o.Fee is >0&&o.Fee<costs.FlatStart)
                    .OrderBy(o=>o.Fee).ThenBy(o=>o.Id,StringComparer.Ordinal).ToArray();
                var sky=prices.Where(o=>(o.Stable&Role.Air)!=0).Take(2);
                var guard=prices.Where(o=>(o.Stable&Role.Block)!=0).Take(2);
                var pairs=from air in sky from ground in guard
                          where air.Id!=ground.Id
                          let total=air.Fee.GetValueOrDefault()+ground.Fee.GetValueOrDefault()
                          where total<=costs.FlatStart
                          orderby total
                          select new{Air=air.Id,Ground=ground.Id,Total=total};
                if(pairs.FirstOrDefault() is {} pair){
                    var note=Show("灰坑先核首轮费用，够用就留希望",
                        $"藏品给开场 +{costs.FlatStart} 费。{pair.Air}和{pair.Ground}首放估计共 {pair.Total} 费，实价和站位合适就先省希望。"+
                        PitOpening(pair.Total,costs.FlatStart)+pit+end+caution,Role.Air,Role.Block);
                    return note with{Crew=$"候选 对空 {pair.Air}、接敌 {pair.Ground}。先核首开与站位，别为同一职责重复花希望。"};
                }
            }
            return Show("灰坑先看对空覆盖和首轮费用",
                pit+"先保对空和接敌，开场费不够再补回费。"+end+caution,Role.Air,Role.Income);
        }
        if(id==4)return Show(Has("生命蓝图")?"蓝图已拿，开场先接线":"制图桌可跳过",
            (Has("生命蓝图")?"精英与领袖登场后的前 30 秒物法减伤，爆发别全交在开头。":"求稳别取生命蓝图，会强化敌人并增加终战敌人。")+
            (Has("祭日之契")?"持契再部署时间延长 50%，用常驻或轮换。":"灰坑的探险者不回费。护到 240 技力，他会自动开技。"),Role.Heal,Role.Block);
        if(Chain(r).Untuned)return Show("本局已选不调谐","按原机制留轮换和治疗，不再为削弱绕路。",Role.Guard,Role.Heal);
        if(!Has("怦然信标")){
            bool sent=Chain(r).Sent||x.Step(3)>0;
            return Show(sent?"等归队再核信标":"先查树源派遣",sent?
                "先核同伴归队、怦然信标和实际希望。不再安排第二次派人，没到账的 2 希望不能用。":
                f>4?"已过常规窗口，先核对有无派出。未见信标就保当前首领。":
                "选探索树的源头，别选内部。送走一人后还得能接敌和治疗。信标使我方生命降低 40%。",Role.Block,Role.Heal);
        }
        if(x.Ritual is not {} tune)return null;
        return Show(tune.Lead,tune.Advice,Role.Guard,Role.Heal);
    }
}
