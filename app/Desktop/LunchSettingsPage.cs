using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell
{
    // Edits stay in this shell until confirmed. A different board invalidates them.
    readonly Dictionary<string,string> lunchEdits=new();
    string lunchEditStamp="";
    string lunchScrollKey="";
    double lunchLeftOffset,lunchRightOffset;
    string LunchEditStamp(Board? board)=>string.Join("|",Catalog.Topic,run.Id,run.Floor,board?.Signature(),run.GoldOverride,LiveWallet.Stamp(run),Meal.Read(run).Stale,
        string.Join(",",new[]{"目标生命值","护盾","希望","行动力"}.Select(k=>run.HudStats.GetValueOrDefault(k,""))));
    UIElement LunchSettingsPanel(bool game,Meal.Field field,Board? map)
    {
        var s=Meal.Read(run);
        var owner=run;string token=LunchEditStamp(map);
        bool changed=lunchEdits.Count>0&&lunchEditStamp!=token;
        if(lunchEditStamp!=token){lunchEdits.Clear();lunchEditStamp=token;}
        bool verify=Meal.VerifyFirst(run);
        var reading=Meal.Black&&!run.PoolHold?MapMeters.For(map):null;
        var left=V(LunchHeading("RESOURCES    /    资源","按当前画面核对","只保存你确认的数值。留空表示未核，生命和希望可以填当前值 / 上限。"));
        var hint=WrapText("",13,Skin.Second);
        bool editable=!run.Done&&storyTrial==null;
        var edits=new Dictionary<string,(TextBox box,string old)>();
        var fields=new WrapPanel();
        void Number(string label,int? value)
        {
            if(Meal.NeedsFloorRead(run))value=null;
            else if(verify)value=label=="源石锭"?run.Gold:Meal.Stat(run,label);
            string initial=Meal.BalanceText(run,label,value,null);
            string offer=Meal.BalanceText(run,label,value,reading,verify);
            if(label=="行动力"&&run.PoolHold)offer=initial=LiveWallet.Manual(run,label)??"";
            var box=Input(lunchEdits.GetValueOrDefault(label,offer),label);
            box.TextChanged+=(_,_)=>{if(owner==run&&token==lunchEditStamp)lunchEdits[label]=box.Text;};
            bool changedByReader=offer!=initial;
            box.Width=85;box.MaxLength=11;box.IsReadOnly=game;
            edits[label]=(box,initial);
            var labelText=run.PoolHold&&label=="行动力"?label+" · 原层":changedByReader?label+" · 图":verify&&initial!=""&&reading?.At(label)==null?label+" · 旧":label;
            fields.Children.Add(MarginOf(V(T(labelText,12,changedByReader?Skin.Accent:Skin.Dim,false,M(0,0,0,4)),box),M(0,0,8,8)));
        }
        Number("目标生命值",Meal.Life(run));Number("护盾",Meal.Shield(run));Number("希望",Meal.Hope(run));Number("源石锭",Meal.Gold(run));
        if(Meal.Black)Number("行动力",Meal.Stat(run,"行动力"));
        left.Children.Add(fields);
        if(reading!=null){
            var seen=string.Join("   ",edits.Keys.Where(k=>reading.At(k)!=null).Select(k=>k+" "+reading.At(k)));
            if(seen.Length>0){
                var use=LunchButton("填入候选",()=>{
                    if(run!=owner||token!=LunchEditStamp(LunchMap(game))){hint.Text="读数已更新，请重新核对。";return;}
                    foreach(var (key,pair) in edits)
                        if(reading.At(key) is int n&&pair.box.Text.Replace('／','/').Split('/')[0]!=n.ToString())pair.box.Text=n.ToString();
                    hint.Text="已填入，请核对后确认。";
                });
                use.IsEnabled=editable;
                left.Children.Add(Left(use,WrapText("画面候选   "+seen,13,Skin.Accent,M(6,5,0,4))));
            }
        }
        if(changed)hint.Text="地图或资源已更新，上次未确认的输入已清除。";
        if(game){
            var select=new WrapPanel();
            foreach(var k in edits.Keys){
                int max=k=="源石锭"?120:k=="行动力"?35:48;
                select.Children.Add(MarginOf(Pick(k,new[]{"待核"}.Concat(Enumerable.Range(0,max+1).Select(n=>n.ToString())),n=>edits[k].box.Text=n==0?"":(n-1).ToString(),94),M(0,0,5,6)));
            }
            left.Children.Add(select);
        }
        if(Meal.NeedsFloorRead(run))left.Children.Add(WrapText("已转层。请按本层重填，留空的旧读数会清除。",13,Skin.Second,M(0,0,0,6)));
        else if(verify)left.Children.Add(WrapText("位置或资源已变。图示为画面候选，旧值来自上一步，核对后再保存。",13,Skin.Second,M(0,0,0,6)));
        void Save(){
            if(!editable||run!=owner||token!=LunchEditStamp(LunchMap(game))){hint.Text="记录已变，重新打开后再核对。";return;}
            foreach(var (key,pair) in edits)
                if(Meal.ValidateBalance(key,pair.box.Text) is string issue){hint.Text=issue;return;}
            lunchEdits.Clear();
            bool freshFloor=Meal.NeedsFloorRead(run);
            LunchSave(game,r=>{
                foreach(var (key,pair) in edits){
                    if(freshFloor||pair.old!=pair.box.Text || key=="行动力"&&verify)Meal.Balance(r,key,pair.box.Text);
                }
                r.Log("本局参谋 · 已核余额");
            });
        }
        var save=LunchButton("确认余额",Save,true);save.IsEnabled=editable;
        var mode=LunchButton("回路线",()=>LunchTurn(game,0));
        left.Children.Add(H(save,mode));left.Children.Add(hint);
        int high=Catalog.Sami?15:Meal.Black?16:18;
        var cfg=new WrapPanel();
        Button Selector(string title,IEnumerable<string> values,Action<int> commit,double w=133){
            var p=Pick(title,values,commit,w);
            p.IsEnabled=editable;p.Margin=M(0,0,6,7);return p;
        }
        left.Children.Add(Rule());left.Children.Add(T("难度与预留",14,Skin.Light,true,M(0,0,0,7)));
        cfg.Children.Add(Selector(run.Difficulty<0?"难度待核":"难度  "+run.Difficulty,
            Enumerable.Range(-1,high+2).Select(i=>i<0?"难度待核":"难度  "+i),
            i=>LunchSave(game,r=>r.Difficulty=i-1),112));
        cfg.Children.Add(Selector("留 "+s.ReserveHope+" 希望",Enumerable.Range(0,21).Select(i=>"留 "+i+" 希望"),
            i=>LunchSet(game,a=>a.ReserveHope=i),126));
        cfg.Children.Add(Selector("留 "+s.ReserveGold+" 锭",Enumerable.Range(0,61).Select(i=>"留 "+i+" 锭"),
            i=>LunchSet(game,a=>a.ReserveGold=i),108));
        string Capacity(int i)=>i is >0 and <=24?"编队上限 "+i+" 人":"编队上限待核";
        var slots=Selector(Capacity(s.Capacity),Enumerable.Range(0,25).Select(Capacity),i=>LunchSet(game,a=>a.Capacity=i),151);
        Named(slots,"参谋 · 编队上限");
        slots.ToolTip="按本局实际可带入关卡的人数填写。未填时比较全部可用人选。特殊关卡另受席位限制。";
        cfg.Children.Add(slots);
        if(Meal.Black || Catalog.Sui&&GardenBand.Selected(run)==0){
            var bands=Meal.Black?Meal.Squads:Meal.Squads.Where(t=>t is not ("文明开化" or "文明开化·强化" or "团结阵线" or "本源研修")).ToArray();
            var squad=Selector(s.Squad==""?"常规 / 其他":s.Squad,bands,i=>LunchSet(game,a=>a.Squad=i>0?bands[i]:""),154);
            cfg.Children.Add(Named(squad,"参谋 · 分队"));
        }
        if(Meal.Black){
            cfg.Children.Add(Selector("留存券 "+s.Saved,Enumerable.Range(0,11).Select(i=>"留存券 "+i),i=>LunchSet(game,a=>a.Saved=i),117));
            var vessel=LunchButton(s.Vessels?"血管已点亮":"血管未确认",()=>LunchSet(game,a=>a.Vessels=!a.Vessels),s.Vessels);
            vessel.IsEnabled=editable;cfg.Children.Add(vessel);
        }
        left.Children.Add(cfg);
        if(Meal.Purse(run) is {Reserve:>0} wallet)
            left.Children.Add(WrapText(wallet.Status+Meal.MoneyHint(run,wallet.Reserve)+"选路和可选支出按可用额算。",13,Skin.Second,M(0,6)));
        if(Meal.Black){
            if(s.Squad is "文明开化" or "文明开化·强化" or "团结阵线")
                left.Children.Add(WrapText(Meal.BandHelp(s),13,Skin.Second));
            if(map!=null && Meal.LocalMap(run,map)) DistrictControls(left,game,map,editable,field.Target);
            left.Children.Add(Rule());
            left.Children.Add(LunchHeading("ENGINE    /    加工品","可用余次","先在零件箱登记加工品。只用此位置核过的次数，换位置或更换零件后请再核。"));
            if(map!=null){
                var parts=Meal.Parts(run,map);
                if(parts.Length==0)left.Children.Add(WrapText("还没有可核对的移动加工品。",13,Skin.Dim));
                foreach(var item in parts){
                    var shown=run.Bag[item.Index];
                    var button=Selector(item.Remaining==0?"不计入":"余 "+item.Remaining+" 次",
                        Enumerable.Range(0,item.Max+1).Select(i=>i==0?"不计入":"余 "+i+" 次"),
                        i=>{
                            if(run!=owner||item.Index>=run.Bag.Count||!ReferenceEquals(run.Bag[item.Index],shown)){
                                Say("零件已变化，请重新核对余次。");return;
                            }
                            LunchSave(game,r=>{if(!Meal.ConfirmPart(r,map,item.Index,i))Say("地图已变化，请重读。");});
                        },112);
                    if(item.Gear==Bento.Strategy.Gear.Randomizer)button.IsEnabled=false;
                    left.Children.Add(Pair(T((item.Index+1).ToString("00")+"   "+item.Name+
                        (button.IsEnabled?"":"  ·  不计定向落点"),13,Skin.Light),button));
                }
            }
            else left.Children.Add(WrapText("定位本局地图后可核对余次。",13,Skin.Second));
            left.Children.Add(LunchButton("查看零件箱",()=>{bagTab=1;if(game)TogglePanel("藏品");else Nav(2);}));
        }
        else left.Children.Add(WrapText("专属资源、暂离与结局信物请在本主题的地图和藏品页记录。",13,Skin.Dim));

        var right=V(LunchHeading("ROSTER    /    可用名单","这局招到的干员","记录名单不会扣费。点名字右侧可改精英阶段。编队上限按能带进关卡的人数填写，部署位单独核对。"));
        var tag=LunchButton(s.TeamOnly?"只看编队":"本局可用",()=>LunchSet(game,x=>x.TeamOnly=!x.TeamOnly),s.TeamOnly,"参谋 · 切换编队");
        tag.IsEnabled=editable;
        var input=Input(lunchPerson,"输入已招干员的名字");input.MaxLength=48;input.IsReadOnly=game;
        string[] names=BG.Actors.Values.OrderByDescending(x=>x.stars).ThenBy(x=>x.name,StringComparer.CurrentCulture).Select(x=>x.name).ToArray();
        input.TextChanged+=(_,_)=>lunchPerson=input.Text;
        var picker=Selector("选择",names,i=>input.Text=names[i],86);
        var inputStatus=WrapText("",12,Skin.Second);
        void Confirm(){
            string n=BG.Canon(input.Text);
            if(!BG.Actors.ContainsKey(n)||BG.Members(run).Any(m=>BG.Identity(m)==BG.Identity(n))){
                inputStatus.Text="请填一名尚未记录的干员，已招人员可直接在名单里核对。";return;
            }
            lunchPerson="";LunchSave(game,r=>Meal.AddMember(r,n,-1));
        }
        var add=LunchButton("记入本局",Confirm,true);add.IsEnabled=editable;add.Margin=M(5,0,0,5);
        var scan=LunchButton("读编队",()=>_=ReadLunch(game,false,inputStatus),false,"参谋 · 读编队");
        scan.IsEnabled=editable;
        right.Children.Add(H(tag,scan,LunchButton("管理名单",()=>{bagTab=3;if(game)TogglePanel("藏品");else Nav(2);})));
        var dispatch=new Border();
        var reveal=LunchButton("先行一步 · 试派",()=>{
            dispatch.Child=dispatch.Child==null?DispatchPreview(field,false):null;
        },false,"参谋 · 试派");
        if(Meal.ChainLocked(run)){reveal.IsEnabled=false;reveal.ToolTip="已保护证据，本战不能派遣。";}
        reveal.Click+=(_,_)=>reveal.Content=T(dispatch.Child==null?"先行一步 · 试派":"收起试派结果",13,Skin.Light,true);
        if(!run.Done){
            right.Children.Add(new WrapPanel{Children={FormationKey(game),reveal}});
            right.Children.Add(dispatch);
        }
        if(CurrentReceipt is {} note)right.Children.Add(TicketNotice(game,note));
        LunchCandidates(right,game,editable,inputStatus);
        right.Children.Add(Pair(Left(picker,input),add));
        right.Children.Add(inputStatus);
        var members=BG.Members(run);
        var avail=field.Active.ToHashSet();
        foreach(string name in members){
            var line=H();bool active=avail.Contains(name);
            if(BG.Actors.TryGetValue(name,out var person)){
                int level=BG.Rank(run,name);
                line.Children.Add(Selector(Meal.Phase(level),Enumerable.Range(-1,BG.Top(person)+2).Select(Meal.Phase),
                    i=>LunchSave(game,r=>Meal.AddMember(r,name,i-1)),110));
            }
            if(Meal.Black){
                string key=BG.Identity(name);
                var toggle=LunchButton(s.Out.Contains(key)?"归队":"暂离",()=>LunchSet(game,x=>{
                    if(!x.Out.Add(key))x.Out.Remove(key);
                }));
                toggle.IsEnabled=editable;line.Children.Add(toggle);
            }
            var duty=Meal.Status(run,name);
            string suffix=duty!=Meal.Duty.Normal?Meal.DutyLabel(duty):active?"":"不计";
            right.Children.Add(Pair(T(name+(suffix==""?"":"  ·  "+suffix),13,active?Skin.Light:Skin.Ghost,true),line));
        }
        if(members.Length==0)right.Children.Add(WrapText("还没有已招记录。可以先录入关键干员。",13,Skin.Dim,M(0,8)));
        if(!editable)right.Children.Add(WrapText("当前只读。",13,Skin.Second));
        // Rebuilding after a disclosure or drop-down edit must not jump back to the top.
        string keyForView=string.Join("|",Catalog.Topic,run.Id,run.Floor,game,map==null?"":Meal.Current(map));
        if(lunchPrevious!=3||lunchScrollKey!=keyForView)lunchLeftOffset=lunchRightOffset=0;
        lunchScrollKey=keyForView;
        ScrollViewer Column(UIElement child,bool first){
            var sc=Scroll(child);
            double top=first?lunchLeftOffset:lunchRightOffset;
            if(top>0)sc.Loaded+=(_,_)=>{if(lunchScrollKey==keyForView)sc.ScrollToVerticalOffset(top);};
            sc.ScrollChanged+=(_,args)=>{
                if(args.OriginalSource!=sc||!sc.IsLoaded||lunchScrollKey!=keyForView||args.VerticalChange==0)return;
                if(first)lunchLeftOffset=sc.VerticalOffset;else lunchRightOffset=sc.VerticalOffset;
            };
            return sc;
        }
        return LunchBlock(Column(left,true),Column(right,false),55);
    }
}
