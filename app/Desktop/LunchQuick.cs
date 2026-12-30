using Bento.Strategy;
using Meal=Tide.LunchCoach;
using System.Threading;

namespace Tide;

// At most one live search for this shell. The solver sees an immutable snapshot
// with no image, screen handle or journal. A completed job can serve both views.
internal sealed class LunchSearch
{
    string fingerprint="";
    CancellationTokenSource? stop;
    Task<Advice>? last;
    internal void Clear(){
        fingerprint="";last=null;
        var old=stop;stop=null;
        if(old!=null){old.Cancel();old.Dispose();}
    }
    internal Task<Advice> Start(Expedition map){
        string key=JsonSerializer.Serialize(map);
        if(last is {IsFaulted:false,IsCanceled:false}&&key==fingerprint)return last;
        Clear();fingerprint=key;
        stop=new();var token=stop.Token;
        return last=Task.Run(()=>RoutePlanner.Plan(map,null,token),token);
    }
}

public sealed partial class Shell
{
    readonly LunchSearch lunchSearch=new();
    void DrawLunchWhenReady(FrameworkElement host,Expedition input,Action<Advice> paint,Action<string> failure)
    {
        if(testing){paint(RoutePlanner.Plan(input));return;}
        var owner=run;string balances=LiveWallet.Stamp(owner);
        async void OnShow(object sender,RoutedEventArgs ev){
            if(closed||!Meal.Black||owner!=run||run.Done)return;
            try{
                var advice=await lunchSearch.Start(input);
                if(!closed&&host.IsLoaded&&Meal.Black&&owner==run&&!run.Done&&balances==LiveWallet.Stamp(run))paint(advice);
            }
            catch(OperationCanceledException){}
            catch(Exception err){if(!closed&&host.IsLoaded)failure(err.GetType().Name);}
        }
        host.Loaded+=OnShow;
    }

    FrameworkElement? LunchOnMap(bool game,Board b,BoardView canvas)
    {
        if(!Meal.Black||run.Done||b.floor!=run.Floor||b.rewrite||storyTrial!=null||
            game&&!previewHud&&(live==null||live.Signature()!=b.Signature()))return null;
        bool verify=Meal.VerifyFirst(run)||Meal.Stat(run,"行动力",false,99)==null;
        var seen=MapMeters.For(b);
        string hint=verify?(seen?.ap is int v?"画面候选   行动力 "+v+"   ·   核对余额再选路":"先核对行动力，再按本局干员比较路线"):
            "正在核对当前行动力与连线…";
        var key=Named(B("",()=>{
            OpenLunch(game);
            if(verify)LunchTurn(game,3);
            else if(lunchTab!=0)LunchTurn(game,0);
        },Skin.Deep,Skin.Light,39,null,0),"参谋 · 地图建议");
        var text=T(hint,14,Skin.Light,true);
        var next=T(verify?"核对余额  ›":"完整路线  ›",12,Skin.Accent,true);
        key.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        var tab=Boxed(H(MarginOf(Skin.Emblem(17,Skin.InkOnAccent),M(0,0,7,0)),T("本局参谋",13,Skin.InkOnAccent,true)),
            Skin.Tab,0,0,M(0,0,14,0));tab.Padding=M(10,0,14,0);
        key.VerticalContentAlignment=VerticalAlignment.Stretch;
        key.Margin=M(0,0,0,5);key.Content=Left(tab,Pair(text,MarginOf(next,M(9,0,14))));
        if(verify)return key;
        var input=Meal.Snapshot(run,b,Meal.Diagnose(run,Meal.Target(run)));
        if(input.Scenario==null){text.Text=input.Message;return key;}
        void Quick(Advice a)
        {
            var path=a.Best;
            var first=path.Steps.FirstOrDefault();
            string caution=path.End switch{
                Stop.Pursuit=>"耗尽有追猎风险",Stop.Hint=>"先核对出口",Stop.Scout=>"只看下一步",
                Stop.Overload=>"先整理零件箱",Stop.Unknown=>"核对余额",Stop.AlreadyThere=>input.Scenario.Cells[input.Scenario.Here].Type==Bento.Strategy.Place.Exit?ForestReturn.LastStep(input.Scenario.Energy,true):input.Scenario.Cells[input.Scenario.Here].Type==Bento.Strategy.Place.Shortcut?"小径若选了留下，到参谋路线确认自寻出路。":"已在出口",
                Stop.None=>Meal.NoStep(input.Scenario),Stop.BadMap=>"请核对地图和连线",_=>
                input.CheckZone?"本层方针待核":first?.Via==Gear.Snow?"先核对可选落点":
                path.Fog>0?"途中有待核节点":path.End==Stop.Fight?"先过首领":path.End==Stop.Carry?"小径保留行动力":ForestReturn.LastStep(path.EndEnergy,false)
            };
            if(first==null){
                key.ToolTip=caution;
                text.Text=path.End==Stop.AlreadyThere&&input.Scenario.Energy==0&&
                    input.Scenario.Cells[input.Scenario.Here].Type==Bento.Strategy.Place.Exit?
                    "已在尽头 · 余 0，避追猎选「说服同伴」":caution;
                return;
            }
            if((input.Scenario.Priority&path.Targets)!=input.Scenario.Priority)caution+=" · 未覆盖全部目标";
            if(path.End==Stop.Pursuit&&input.Scenario.Mode!=Intent.Pursuit){
                text.Text=ForestReturn.Held(run.Bag,ForestReturn.Detector)?"当心追猎。查出口与加工品余次，仍有探测先锋时还要核对下区行动力。":"当前方案会耗尽行动力，请先核对出口和加工品余次。";return;
            }
            var at=b.nodes[first.To];
            string title=Meal.RouteName(input.Scenario,b,first);
            string step=Meal.PartsNames[(int)first.Via]+" → "+Meal.Point(at);
            string full=step+"  "+title+"    ·    此步后余 "+first.Energy+" 行动力    ·    "+caution;
            key.ToolTip=full;
            // Keep the actual exit choice on a single line. Unconfirmed paths and
            // warnings about missed targets still need their own explanation.
            bool last=path.End==Stop.Depart&&path.Steps.Length==1&&!input.CheckZone&&first.Via!=Gear.Snow&&
                path.Fog==0&&(input.Scenario.Priority&path.Targets)==input.Scenario.Priority;
            text.Text=last?step+" · 尽头余 "+first.Energy+
                (first.Energy==0?"，避追猎选「说服同伴」":"，先用留存券"):full;
            canvas.Suggested=new[]{first};canvas.InvalidateVisual();
        }
        DrawLunchWhenReady(key,input.Scenario,Quick,_=>text.Text="路线待核，请重新读取。");
        return key;
    }
}
