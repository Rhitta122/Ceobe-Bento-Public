// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
using Risk=Tide.LunchCoach.ForkRisk;
namespace Tide;

internal static partial class LunchCoach
{
    static void GardenFork(Junction x)
    {
        var r=x.Run;int f=x.Floor;var h=x.H;
        bool two=x.Live(2),three=x.Live(3),four=x.Live(4),five=x.Live(5);
        bool ink=x.Got("隐蝶墨"),tablet=x.Got("墨化残碑"),cloud=x.Got("云与漆"),
            scroll=x.Got("无墨长卷"),clock=x.Got("追忆仪"),final=x.Got("小磨唧")||x.Got("小磨叽");
        bool pre=f<=5||f>=9;
        bool first=!SceneNow(x,2)&&two&&!ink&&!tablet&&x.Step(2)==0&&pre;
        if(first){
            bool pot=x.Got("寅诗壶");
            bool varied=pot&&h.Price is >=0 and <=5;
            bool standard=h.Price==null||h.Price==30;
            var sale=x.Ink=new(h.Coins,x.Hold,varied?h.Price:standard?30:null);
            string cost=sale.Price is int ask?(varied?"本次核价 ":"按原价 ")+ask+" 锭"+
                (sale.Left is not int n?"，余额待核。":n<0?"，还差 "+(-n)+" 锭。":
                    "，买后余 "+n+" 锭。"+(sale.Fits==false?"会动用预留。":"")):"报价待核，先停。";
            bool beforeClock=five&&x.Reset&&!clock&&!final;
            string next=beforeClock?"先核墨，再点睛。":five?"已过点墨，按现款补墨。":"只认是非境里的抉择。";
            string wait=beforeClock?"先保现有队伍。若放弃二线，再重新权衡点睛。":
                "先保当前战。核对还能否遇到榆蝶，别把后续收入算进手头。";
            x.Add(sale.Fits==true?"ink":"ink-check","榆蝶 · 隐蝶墨",next,
                cost+(pot&&!varied?"有壶也要看到优惠。":"")+"先带她回去会交出全部锭，结果不定。",
                sale.Fits==true?"先确认拿到墨，战后还要拿碑。":wait,sale.Fits==true?Risk.Window:Risk.Check,5);
        }else if(two&&x.Step(2)<3){
            if(SceneNow(x,2))x.Add("tablet-stage","核对是否已到"+r.Stage!.name,"若已到本关，直接看本次投出。",
                "重投后再核对两边的攻防。","若只是预览，请回到当前关卡核对隐蝶墨与残碑。",Risk.Check,8);
            else if(!pre)x.Add("ink-late","二线 · 已换区","已过常规祠堂口，核对实际第五层战斗。",
                "补记时分清压岁躯与奉碑。","别为已过的抉择继续留钱。",Risk.Check,21);
            else if(!tablet)x.Add("claw","奉碑之前",ink?"等岁躯落爪，抓暴露窗口压到半血以下。":"先核对墨或残碑是否在手。",
                "别把压过一次血当成已经取碑。伤害可跨战累积。",
                "避免主力扎堆被拍走。祠堂口仍无碑时先看其余可达线。",Risk.Window,11);
            else x.Add("rite","祠堂口","要打二线仍须选择奉碑行仪。",
                scroll?"已入卷时预备往昔难忆。":"未入卷按昔字如烟准备。","别把持有残碑当成已经奉碑。",Risk.Window,10);
        }
        if(five){
            if(SceneNow(x,5)&&r.StageId=="ro5_b_8")x.Add("clock-stage","核对是否已进录忆","先保住当前作战。",
                "打完再确认是否取到小磨唧，别把回费减半提前算进这场。","只查关就回到当前关，再算点睛前的花费。",Risk.Check,2);
            else if(SceneNow(x,5))x.Add("memory-stage","来去处 · 核对终战","若已进"+r.Stage!.name+"，按当前战斗准备。",
                "先核主动回费和接线。","若只是查关，回到所在关卡再看谋定。选分支后不能反选。",Risk.Check,2);
            else if(!final&&f!=8){
                if(!clock&&x.Reset){
                    string cap=h.Cap is >0 and <=999?"上限 "+h.Cap+" → "+Math.Max(1,h.Cap.Value-5):"上限 −5，最低留 1";
                    x.Add("reset",f>=9?"故肆 · 点睛":"点睛 · 一次结清",first?"先别点墨，留出买墨的钱。":"先看当前券和可买的补位，再决定点墨。",
                        cap+"。希望 "+Count(h.Hope)+"、锭 "+Count(h.Coins)+" 都清零，之后战斗经验与锭减半。",
                        x.Hold+x.HoldHope>0?"预留也会消失。先保当前战，别为花完而买差货。":"不预支后续奖励。若首波离不开回费，先补人再接五。",Risk.Caution,first?9:6);
                }else x.Add("clock","录忆",clock?"在误入奇境选凝视仪器，打完核对小磨唧。":"先查追忆仪、小磨唧和已记进度。",
                    "持有追忆仪本身不等于打完录忆。","拿到小磨唧后自然回费减半，先核低费接线。",Risk.Window,13);
            }else if(!final)x.Add("memory","已到来去处","按实际背包核对小磨唧再排分支。","不要再安排跨区找点睛。","若记录漏了，先核实后补。",Risk.Check,2);
            else if(x.Step(5)<3){
                bool both=x.Got("不赦")&&x.Got("不息");
                var options=new List<string>{"化镇抚"};
                if(tablet)options.Add("溯承形");if(cloud)options.Add("改对弈");if(scroll)options.Add("塑旧历");
                if(both)options.Add("役群兽、定本源");
                string block=both?"两件齐了仍须核对实际选项。":"役群兽和定本源还需"+(x.Got("不赦")?"不息":x.Got("不息")?"不赦":"不息与不赦")+"。";
                x.Add(h.Shadow?"shadow":"normal-final","来去处 · 谋定",h.Shadow?"已选阴影，不能退回普通战。":"先看阵容。只打定乾坤就选清晰身影。",
                    "按持有核对阴影里的"+string.Join("、",options)+"。"+block,h.Shadow?"复核反伤、落地回复和前排轮换。":
                    "望向阴影后不能撤回。自然回费减半，低费起手没把握就别选加难。",Risk.Caution,f==8?2:28);
            }
        }
        if(four&&x.Step(4)<3&&f==7){
            x.Add("scroll-list","末狩 · 再核队伍","只用已在卷内的干员排当前战。","未入卷的替补不能直接补位。","若后接五线，换层再看实际回归。",Risk.Check,7);
        }else if(four&&x.Step(4)<3&&f!=8){
            if(!scroll&&!x.Got("无封长盒")){
                bool has=h.Life is >5 and <=999;
                x.Add("box","首个易与",has?"无封长盒原价扣 5 点目标生命，付后余 "+(h.Life-5)+"。":"先核生命，不能按护盾余额买盒。",
                    "盒子只打开机会，还要在先行一步提请起盒，挑人入卷。",
                    "承伤不稳先保命，别先送走唯一治疗。",has?Risk.Window:Risk.Check,12);
            }else x.Add("scroll","大狩维天",scroll?"卷内外分开排。未入卷的人不能打末狩。":"先选人入卷，核对无墨长卷。",
                "送出的干员沿途不能出战。今昔境还有补人机会，未核对前不借未来的替补。",
                "卷外缺口先补，卷内另留接线、治疗和输出。",Risk.Window,10);
        }
        if(SceneNow(x,3)&&r.StageId=="ro5_dv_5")
            x.Add("chess-stage","指点迷津 · 分明","若已进分明，不再回头凑执棋人数。",
                AboutCandles(x),"若只是查关，回到实际关卡核对棋盘。此处不代记取得。",Risk.Check,5);
        else if(three&&x.Step(3)<3&&f!=8&&f!=6){
            int lit=GardenPlan.Active(r,true).Length;
            x.Add("candle","收笔",cloud?"收笔后只排伺烛客。":x.Got("忘生珍珑")?"去指点迷津核对分明，胜后再取云与漆。":
                "执棋前先备 5 名伺烛客，当前可核 "+lit+" 人。",
                "忘生珍珑影响初始技力。云与漆使落地后持续失血。",
                "燃烛优先补当前缺的治疗和接线，别把全部已招当作终战队伍。",Risk.Window,12);
        }
        if(three&&f==6&&x.Step(3)<3)x.Add("lit-stage","六层 · 谋岁者","核对可出战的伺烛客，先看治疗和接敌。",
            "普通已招不能直接填终战缺口。","若已持云与漆，注意前 60 秒的失血。",Risk.Check,8);
        Stage? StageById(string id)=>Catalog.Stages.FirstOrDefault(s=>s.id==id);
        var last=StageById("ro5_b_10");
        if(last==null)return;
        if(f==8&&five){
            var back=Routable(r,last,true);
            var seats=BranchSeats(r,last,back,CoreSeats);
            x.Team=new(seats,seats,null,"来去处",Array.Empty<string>(),"",Array.Empty<Role>(),Array.Empty<Role>());
            x.Add("return","回归复核","收笔或大狩造成的禁用在来去处解除。","能重新选人，不沿用上一战的可用人数。",
                "暂离另算。先重核编队和费用，不自动补进主力。",Risk.Window,4);
        }else if(f!=8&&(four&&x.Step(4)<3||three&&x.Step(3)<3)){
            var end=StageById(four?"ro5_b_7":"ro5_b_6");
            if(end==null)return;
            NextWatch(x,four?"末狩 · 卷内":"谋岁者 · 伺烛客",
                Routable(r,null,true),Routable(r,end),null,end,CoreSeats,
                !five?null:Routable(r,last),last);
        }
    }
}
