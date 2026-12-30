using System.Threading;
using Meal=Tide.LunchCoach;
namespace Tide;
public sealed partial class Shell {
    FrameworkElement ScoutBar(Board b,BoardView view,bool current){
        TextBlock text=WrapText("按整层道路筛选，金圈仅为候选。",12,Skin.Second,M(5,0));
        var keys=H();var row=Left(keys,text);row.Margin=M(0,1,0,5);
        List<Button> buttons=new();
        int mode=0;bool choosing=false;var seeds=new HashSet<int>();
        CancellationTokenSource? pending=null;
        var prior=view.Chosen;
        Button confirm=null!,more=null!;
        void Status(string label,string? tooltip=null){
            text!.Text=label;text.ToolTip=tooltip??label;
            text.Uid="寻点说明";
        }
        void Reset(){
            pending?.Cancel();pending=null;
            mode=0;choosing=false;seeds.Clear();view.Chosen=prior;
            view.ScoutKnown.Clear();view.ScoutMarks.Clear();view.ScoutSeeds.Clear();view.ScoutBest=null;view.InvalidateVisual();
            confirm.Visibility=more.Visibility=Visibility.Collapsed;
            foreach(var key in buttons!)key.Background=C(Skin.Tile);
            Status("按整层道路筛选，金圈仅为候选。");
        }
        row.Unloaded+=(_,_)=>Reset();
        async void Recount(ForestScout.Proof proof,bool direct=false){
            pending?.Cancel();pending=null;
            var hits=direct?view.ScoutKnown.ToArray():ForestScout.Find(b,proof,mode,seeds);
            if(!direct&&ForestScout.NoFilter(b,proof,mode,hits)){
                Status($"覆盖全部 {hits.Length} 个诡秘，无法缩小范围。沿用原路线。");return;
            }
            view.ScoutMarks=direct?new():hits.ToHashSet();view.ScoutSeeds=new(seeds);view.ScoutBest=null;view.InvalidateVisual();
            if(!direct&&mode==3&&seeds.Count==0){Status("点选 1–3 个初始居民空格，再点撤销。");return;}
            if(hits.Length==0){Status(mode==3?"线索没有交集，暂不判断。再点空格撤销。":"没有符合条件的未明格。");return;}
            var (lo,hi)=ForestScout.Band(b.floor,mode);
            string title=direct?$"青圈 · 已明 {hits.Length} 处":(mode==3?$"{seeds.Count} 格各 5 步内":$"出生点 {lo}–{hi} 步")+" · "+hits.Length+" 处候选，未必命中";
            string clues=title+"　"+string.Join("、",hits.Select(i=>Meal.Point(b.nodes[i])))+(direct?"\n按地图已明标签导航，不计入预测。":"\n金圈仅为猜测。即使只剩一格也可能是其他节点。");
            if(mode==1)clues+="\n"+ForestExchange.Portal(run);
            Status(title+" · 正在试算出口",clues);
            using var scope=new CancellationTokenSource();
            pending=scope;
            try{
                var input=Meal.Snapshot(run,b,Meal.Diagnose(run,Meal.Target(run)));
                if(input.Scenario==null||input.CheckZone){
                    Status(title+" · "+(input.CheckZone?"先核方针及影响格":input.Message),clues);return;
                }
                string before=b.Signature();
                var reply=testing?ForestScout.Probe(input.Scenario,hits,scope.Token,direct):
                    await Task.Run(()=>ForestScout.Probe(input.Scenario,hits,scope.Token,direct),scope.Token);
                if(pending!=scope||scope.IsCancellationRequested)return;
                if(run.PoolHold||b.Signature()!=before||run.Done||run.Floor!=b.floor||b!=run.Map&&b!=live){Reset();return;}
                view.ScoutBest=reply.Mark;view.InvalidateVisual();
                string toll=mode==1?" · 进黑潭留一件加工品":"";
                Status(title+" · "+reply.Text+toll,clues+"\n"+(reply.Detail!=""?reply.Detail:reply.Text));
            }catch(OperationCanceledException){}catch(Exception){if(pending==scope)Status(title+" · 暂停试算，请核实地图和资源",clues);}
            finally{if(pending==scope)pending=null;}
        }
        void Start(int kind,bool first=false){
            bool off=kind==mode&&!first;Reset();if(off||kind==0)return;
            var visible=ForestScout.Revealed(b,kind);
            bool known=!first&&visible.Length>0;
            if(run.PoolHold){Status(LiveWallet.PoolHint);return;}
            if(!current||b!=run.Map&&b!=live||run.Done||run.Floor!=b.floor||run.Ignores(b.floor)){
                Status("仅支持本局常规整层。请重读道路、出生点和出口，独立区域不推断。");return;
            }
            if(ForestScout.Validate(b,known) is not {} proof){
                var missing=ForestScout.ExitChecks(b);
                if(missing.Length>0&&(kind==3||ForestScout.Band(b.floor,kind).lo>=0)){
                    string cells=string.Join("、",missing);
                    Status("出口待核 · "+cells+"，暂不猜点",
                        "按整层路网，"+cells+" 对应的出口还没看清。若被面板挡住，收起后停稳重读。仍在迷雾里就等揭示，先保已知出口的行动力。");
                }else Status("仅支持本局常规整层。请重读道路、出生点和出口，独立区域不推断。");
                return;
            }
            if(kind!=3&&ForestScout.Band(b.floor,kind).lo<0){Status("树洞和狭路仅在常规第 3–5 层筛选。");return;}
            mode=kind;buttons[mode-1].Background=C(Skin.Active);
            view.ScoutKnown=visible.ToHashSet();view.InvalidateVisual();
            if(known){
                if(kind==2&&b.floor==4&&visible.Length==1&&proof.Complete)more.Visibility=Visibility.Visible;
                Recount(proof,true);return;
            }
            if(kind!=3){Recount(proof);return;}
            if(!ForestScout.CanStart(run,b,proof)){Status("需 N4 及以上，常规第 2、4、5 层首次进图且未移动。");return;}
            if(!first){
                confirm.Visibility=Visibility.Visible;
                Status("仅在首次进入常规主区、居民尚未移动时确认。");return;
            }
            choosing=true;
            view.Chosen=i=>{
                if(!choosing)return;
                if(i<0||i>=b.nodes.Count||i==proof.Spawn||b.nodes[i].type!="空节点"){
                    Status("只点居民开局所在的空格。出生格和当前占领标记不算。");return;
                }
                if(!seeds.Remove(i)){
                    if(seeds.Count>=3){Status("最多三格。再点蓝圈撤销。");return;}
                    seeds.Add(i);
                }
                Recount(proof);
            };
            Recount(proof);
        }
        Button Add(string label,Action click){
            var key=Named(B(label,click,Skin.Tile,Skin.Light,28,null,8),label);
            key.Margin=M(0,0,3);keys.Children.Add(key);buttons.Add(key);return key;
        }
        Add("找树洞",()=>Start(1));Add("找狭路",()=>Start(2));Add("找据点",()=>Start(3));
        confirm=Add("确认首访",()=>Start(3,true));confirm.Visibility=Visibility.Collapsed;
        more=Add("找第二处",()=>Start(2,true));more.Visibility=Visibility.Collapsed;
        Add("清除寻找",Reset);
        return row;
    }
}
