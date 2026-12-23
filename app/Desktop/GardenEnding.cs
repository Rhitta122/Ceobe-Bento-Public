using GS=Tide.GardenStudy;
namespace Tide;

// Prerequisites are the player's declarations in the current journal. The
// absence of a journal entry is never evidence an event has already failed.
internal static class GardenEnding
{
    internal static readonly string[] Ids={"ro5_b_4","ro5_b_5","ro5_b_6","ro5_b_7","ro5_b_10","ro5_b_9_a","ro5_b_9_b","ro5_b_9_c","ro5_b_9_d","ro5_b_9_e","ro5_b_10_b"};
    internal static string[] Requires(Stage? s)=>s?.id switch{
        "ro5_b_5"=>new[]{"墨化残碑"},
        "ro5_b_5_b"=>new[]{"墨化残碑","无墨长卷"},
        "ro5_b_4_b" or "ro5_b_7"=>new[]{"无墨长卷"},
        "ro5_b_6"=>new[]{"云与漆"},
        "ro5_b_8"=>new[]{"追忆仪"},
        "ro5_b_9_b"=>new[]{"小磨唧","墨化残碑"},
        "ro5_b_9_c"=>new[]{"小磨唧","云与漆"},
        "ro5_b_9_d"=>new[]{"小磨唧","无墨长卷"},
        "ro5_b_9_e" or "ro5_b_10_b"=>new[]{"小磨唧","不息","不赦"},
        _ when GS.Final(s)=>new[]{"小磨唧"},
        _=>Array.Empty<string>()
    };
    static bool Knows(Run r,string key)=>GS.Has(r,key);
    internal static bool Recall(Run r,int floor)=>!r.Done&&floor is >=2 and <=8&&Knows(r,"追忆仪")&&!Knows(r,"小磨唧");
    internal static string[] Brief(Run r,Stage s){
        bool Has(string k)=>Knows(r,k);
        var lines=new List<string>();
        var need=Requires(s);
        if(need.Length!=0){
            var missing=need.Where(k=>!Has(k)).ToArray();
            lines.Add(missing.Length!=0?"本局尚未登记    "+string.Join("、",missing)+"。先在收藏品核对。":"关键收藏品已记下，仍需在游戏中确认事件与解锁条件。");
        }
        if(need.Contains("墨化残碑")&&!Has("墨化残碑")){
            lines.Add(Has("隐蝶墨")?"等岁躯出现。分散单位避开密集区，把握落爪后暴露的机会，压至半血以下。血量跨战斗保留。":"在是非境查看抉择，榆蝶常规价 30 锭换隐蝶墨。留意寅诗壶优惠，等岁躯落爪再压血。");
        }
        if(need.Contains("云与漆")&&!Has("云与漆")){
            lines.Add(Has("无墨长卷")?"已记无墨长卷，与分明的前提冲突。核对本局分支。":
                Has("忘生珍珑")?"去指点迷津核对分明。拿云与漆前预留落地治疗，别让开局持续损血压垮前排。":
                "是非境先备 5 名伺烛客，再找杂疑的执棋。拿忘生珍珑后，指点迷津留意分明。");
        }
        if(need.Contains("无墨长卷")&&!Has("无墨长卷")){
            lines.Add(Has("云与漆")?"已记云与漆，与提请起盒冲突。核实分支。":
                Has("无封长盒")?"在先行一步核对提请起盒，第一人入卷后拿无墨长卷。先保证沿途能少这名干员。":
                "在首个易与留意无封长盒，原价 5 点目标生命。别把护盾算入余额。");
        }
        if(GS.Final(s)){
            if(!Has("小磨唧"))lines.Add(Has("追忆仪")?"到误入奇境找录忆。拿小磨唧后，预留开局回费。":
                "先在故肆的点睛里核对追忆仪。消耗生命上限并清空希望和源石锭，提前使用资源。再到误入奇境打录忆。");
            lines.Add(s.id switch{
                "ro5_b_10"=>"谋定时选清晰的身影。只准备普通版时，别先选望向阴影。",
                "ro5_b_10_b"=>"定本源需不息和不赦，双首领同时在场。规划两边接敌和回复，先核反伤余量。",
                "ro5_b_9_a"=>"化镇抚会加入易。处理身形时，给输出位留治疗覆盖。",
                "ro5_b_9_b"=>"溯承形会加入岁，妄躯延后出现。保留后段爆发。",
                "ro5_b_9_c"=>"改对弈会加入望。先找能覆盖多格的治疗和控制，给中路留机动位。",
                "ro5_b_9_d"=>"塑旧历会加入雕伥。先看处理顺序，别让输出都耗在身形上。",
                _=>"役群兽会合并多种首领威胁。预留多轮技能与回复，留意身形的反伤。"
            });
            if(s.id!="ro5_b_10")lines.Add("在谋定选望向阴影后不能撤回。先核实分支，再按身形、阻挡和回复情况开技能。");
        }
        if(Has("小磨唧"))lines.Add("小磨唧会让自然回费减半。起手费用不足时先保回费和第一处接敌。");
        if(Has("忘生珍珑"))lines.Add("忘生珍珑会削减部署时技力。看落地技力再排第一次爆发。");
        if(Has("云与漆"))lines.Add("云与漆会让刚部署的干员持续流失生命。先覆盖前 60 秒的治疗，注意换位后再次受影响。");
        if(s.name=="末狩")lines.Add("明灭顶的古今交汇可带 7 烛火进今昔境，或先燃烛一人再带 6 点。补入卷机会看杂疑，别把入卷当作燃烛。");
        if(s.name=="谋岁者")lines.Add("收笔前核对可用人员，优先确保首波有站得住的接敌位与治疗。右侧高台先看周围的瑕，再定技能时间。");
        if(s.name is "昔字如烟" or "往昔难忆")lines.Add("先核对奉碑行仪和无墨长卷，避免把两个版本的增援相加。");
        return lines.Distinct().ToArray();
    }
    internal static GardenPlan.Option? Route(Run r,Board b,int i){
        Stage? stage=Catalog.Stages.FirstOrDefault(q=>q.id==r.BossGoal);
        if(stage==null||r.Garden?.Aim!="走结局")return null;
        string n=b.nodes[i].type;
        bool Has(string k)=>Knows(r,k);
        bool Needs(string k)=>Requires(stage).Contains(k)&&!Has(k);
        int? life=GardenData.Life(r);
        GardenPlan.Option Hint(int score,string note)=>new(i,0,score,note);
        if(n=="误入奇境"&&Needs("小磨唧")&&Recall(r,b.floor))
            return Hint(154,"核对凝视仪器。录忆后若拿小磨唧，自然回费减半。");
        if(n=="故肆"&&b.floor==9){
            if(Needs("无墨长卷")&&!Has("无封长盒")&&!Has("云与漆")&&life<=5){
                foreach(var shop in GardenPlan.LitOptions(b).Where(j=>b.nodes[j].type=="易与")){
                    var quote=GardenPurchase.Preview(r,b,shop,5,1);
                    if(quote.Plan is {Meals:>0} p&&p.Market==i)
                        return Hint(144,"若易与仍有原价无封长盒，"+quote.Why);
                }
            }
            if(Needs("小磨唧")&&!Has("追忆仪"))return Hint(139,"核对点睛里的追忆仪。先用希望和锭，确认能承受生命上限损失。");
            if(Needs("不赦"))return Hint(130,"是非境的故肆可核对不赦。先确认能承受敌人强化。");
        }
        if(Needs("墨化残碑")&&!Has("隐蝶墨")&&n=="抉择"&&b.floor==9)
        {
            var wallet=GardenMarket.Budget(r);
            if(wallet.DipsInto(30))return Hint(158,"榆蝶原价 30 锭，换隐蝶墨会动用预留。核对寅诗壶优惠和结局目标。"+wallet.Status);
            return Hint(wallet.Total>=30?158:64,wallet.Total>=30?"榆蝶可用 30 锭换隐蝶墨。留意岁躯后续落爪。":"榆蝶原价 30 锭，先核对锭数和可能的优惠。");
        }
        if(Needs("云与漆")&&!Has("无墨长卷")){
            if(Has("忘生珍珑")&&n=="指点迷津")return Hint(156,"已记忘生珍珑，核对特殊战斗分明和奖励云与漆。");
            if(!Has("忘生珍珑")&&n=="杂疑"&&b.floor==9)
                return GardenPlan.Active(r,true).Length>=5?Hint(141,"核对执棋。已记 5 名以上可用伺烛客，留意忘生珍珑。"):
                    Hint(28,"执棋需要 5 名伺烛客，先确认本局的燃烛人数。");
            if(!Has("忘生珍珑")&&n=="指点迷津"&&GardenPlan.Active(r,true).Length<5)
                return Hint(123,"先补燃烛人数，为是非境执棋做准备。");
        }
        if(Needs("无墨长卷")&&!Has("云与漆")){
            if(!Has("无封长盒")&&n=="易与")return life>5?Hint(150,"在第一次访问易与时找无封长盒。原价 5 点目标生命。"):
                Hint(0,"无封长盒原价 5 点目标生命。先核余量，不能用护盾支付。");
            if(Has("无封长盒")&&n=="先行一步")return Hint(156,"看提请起盒。入卷后沿途少一人，先核对替补。");
        }
        if(n=="杂疑"&&b.floor==10&&(stage.name=="末狩"||Requires(stage).Contains("无墨长卷")))return Hint(125,"今昔境可补入卷。优先补末狩名单里还缺的职责。");
        if(n=="指点迷津"&&Needs("不息")&&Has("小磨唧"))return Hint(124,"核对拆解岁护。拿不息后伺烛客逐层削弱，先给末段留替补。");
        return null;
    }
}
