using static Tide.V2;
namespace Tide;

public sealed partial class Shell
{
    string storyOther="";
    // Desk and HUD may both be mounted. A replaced page must not stay alive
    // through the scan loop or redirect a later manual read back to this tab.
    sealed class StoryBagTabs:WrapPanel { internal bool CandidateFilter; internal Action? SyncCandidates; }
    WeakReference<StoryBagTabs>? deskStoryBagTabs,hudStoryBagTabs;
    // Only the explicit candidate filter keeps a manual read on this tab.
    Action? StoryCandidateUpdate(bool game)=>StoryRowUpdate(game,true);
    Action? StoryRowUpdate(bool game,bool candidatesOnly=false){
        if(!Catalog.Sarkaz||closed)return null;
        var reference=game?hudStoryBagTabs:deskStoryBagTabs;
        if(reference==null||!reference.TryGetTarget(out var tabs)||tabs.SyncCandidates==null)return null;
        if(candidatesOnly&&!tabs.CandidateFilter)return null;
        var host=game&&!previewHud?panel?.Content as System.Windows.Media.Visual:page;
        return host?.IsAncestorOf(tabs)==true?tabs.SyncCandidates:null;
    }
    void SyncStoryCandidates(){
        StoryRowUpdate(false)?.Invoke();
        StoryRowUpdate(true)?.Invoke();
    }
    UIElement StoryBag(bool game){
        if(PanelForBag(game) is {} pageView)return pageView;
        var env=StoryEnv;
        var active=run.Bag.Where(x=>!x.used).GroupBy(x=>x.id).Select(g=>(it:g.First(),n:g.Count())).ToArray();
        var owner=run;
        var search=Input(itemQuery,"可搜名称和效果");AccentInput(search);
        var pool=V();var list=Scroll(pool);var tabs=new StoryBagTabs();
        if(game)hudStoryBagTabs=new(tabs);else deskStoryBagTabs=new(tabs);
        string category=itemType;
        var total=T("",12,Sub);
        var labels=new[]{"全部","画面候选","已持有","收藏品","遗愿","灵感","构想","支援道具","分队","年代","难度"};
        int limit=24;
        void Mark(Item item,int step){
            if(run.Done||!Catalog.Sarkaz||!ReferenceEquals(owner,run))return;
            StorySave(game,r=>{
                int idx=r.Bag.FindLastIndex(v=>v.id==item.id&&!v.used);
                if(step>0){
                    if(idx>=0&&item.type is not ("灵感" or "遗愿"))return;
                    RelicBridge.Swap(r,item);
                    r.Bag.Add(new(item.name,item.type,id:item.id));
                }else if(idx>=0)r.Bag[idx]=r.Bag[idx] with{used=true};else return;
                r.Log((step>0?"获得":"移除")+item.type+" · "+item.name);
            });
        }
        void Fill(){
            pool.Children.Clear();
            // The page can stay open through automatic scans or a window switch.
            // Take a fresh snapshot on a filter/search change, then validate the
            // clicked row against the current source before making a journal edit.
            var read=(reading?.Goods??Array.Empty<Item>()).Select(i=>i.id).ToHashSet();
            int source=epoch;
            bool window=lastFrameIsGame;
            string t=search.Text.Trim();
            bool candidates=category=="画面候选";
            bool fromPicture=candidates||t=="";
            void Change(Item item,int step,FrameworkElement row){
                // Buttons may outlive their row after a redraw. Even a new
                // frame with the same item ID does not remount an old row.
                var host=game&&!previewHud?panel?.Content as System.Windows.Media.Visual:page;
                if(closed||host?.IsAncestorOf(tabs)!=true||
                   !ReferenceEquals(owner,run)||run.Done||!Catalog.Sarkaz)return;
                if(!pool.IsAncestorOf(row)||fromPicture&&read.Contains(item.id)&&(source!=epoch||window!=lastFrameIsGame||
                   reading?.Goods.Any(i=>i.id==item.id)!=true)){
                    if(pool.IsAncestorOf(row))Fill();
                    total.Text=step>0?"画面已变化，未记入。请重新核对。":"画面已变化，未移除。请重新核对。";
                    return;
                }
                Mark(item,step);
            }
            var set=Catalog.Items.Where(i=>(category switch{
                "" or "全部"=>true,"已持有"=>active.Any(z=>z.it.id==i.id),
                "画面候选"=>read.Contains(i.id),_=>i.type==category
            })&&(i.name.Contains(t,StringComparison.OrdinalIgnoreCase)||i.desc.Contains(t,StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(i=>t!=""&&i.name==t).ThenByDescending(i=>read.Contains(i.id)).ToArray();
            tabs.CandidateFilter=candidates;
            // The catalogue also shows live badges. Leave unrelated manual
            // rows in place when only candidates outside this filter change.
            tabs.SyncCandidates=()=>{
                if(!ReferenceEquals(owner,run))return;
                var next=reading?.Goods??Array.Empty<Item>();
                if(read.Count==0&&next.Length==0)return;
                if(source==epoch&&window==lastFrameIsGame){
                    if(read.SetEquals(next.Select(i=>i.id)))return;
                    if(!candidates&&set.All(i=>read.Contains(i.id)==next.Any(n=>n.id==i.id)))return;
                }
                // Keep the search box, scroll viewer, expanded limit and side panel.
                Fill();
            };
            total.Text="共 "+set.Length+" 项　已记 "+active.Sum(z=>z.n)+" 件";
            if(set.Length==0)pool.Children.Add(WrapText(!candidates?"换个名称、效果或分类试试。":
                read.Count>0&&t!=""?"当前画面有候选，但没有匹配的物品。清空搜索即可查看。":
                "这次画面没有可确认的物品。可在游戏里打开物品页再识别，或切回全部搜索。",14,Sub,M(6)));
            foreach(var it in set.Take(limit)){
                int n=active.FirstOrDefault(x=>x.it.id==it.id).n;
                var detail=SarkazData.Attributes.Value[it.id];
                bool clue=read.Contains(it.id),mix=detail.fragmentType!=null,hold=it.type is "收藏品" or "灵感" or "遗愿" or "支援道具";
                var row=H();
                if(mix)row.Children.Add(Pill("试合",()=>{
                    if(storyItem==""||storyOther!=""){storyItem=it.name;storyOther="";}else storyOther=it.name;
                    RedrawStory(game);
                },storyItem==it.name||storyOther==it.name,true));
                if(it.type=="收藏品")row.Children.Add(Pill("谁能用",()=>OpenRelic(game,RelicBridge.Match(it.id,it.name)),false,true));
                if(hold&&!run.Done){
                    if(n>0)row.Children.Add(Pill("移除",()=>Change(it,-1,row),false,true));
                    if(n==0||mix)row.Children.Add(Pill(n==0?"记入":"＋1",()=>Change(it,1,row),n==0,true));
                }
                if(!mix&&!hold)row.Children.Add(Pill("环境",()=>StoryGo(game,1),false,true));
                var h=WrapText(it.name+(n>0?" ×"+n:""),15,n>0?Mint:Ink);
                var info=it.type+"　"+it.rarity+(clue?n>0?"　待核对":"　待核对 · 未确认获得":"")+(mix?"　当前负荷 "+SarkazThoughts.Weight(detail,env):"");
                var content=V(Pair(h,row),T(info,12,clue?Amber:Sub),WrapText(it.desc,13,Gray,M(0,4)));
                AddResourceRelic(content,it.id);
                if(SarkazThoughts.Keep(it.name) is string warn)content.Children.Add(WrapText(warn,12,Amber,M(0,3)));
                var stripe=CoachStrip(content,n>0);
                stripe.Background=ExpeditionSkin.Gradient(InkAt(n>0?Skin.Active:Skin.Tile,"C8"),InkAt(Skin.Deep,"DD"),9);
                stripe.BorderBrush=C(n>0?Alloy:InkAt(Skin.Stroke,"95"));stripe.BorderThickness=M(n>0?3:1,0,0,1);
                pool.Children.Add(MarginOf(stripe,M(0,0,6,5)));
            }
            if(set.Length>limit)pool.Children.Add(Pill("再看 24 项",()=>{limit+=24;Fill();},false,true));
        }
        void Tabs(){
            tabs.Children.Clear();
            foreach(var name in labels){
                var b=MapTab(name,()=>{itemType=category=name;limit=24;Tabs();Fill();list.ScrollToTop();Transit.Reveal(list,!testing,148);},category==name||category==""&&name=="全部",29,6);
                b.Padding=M(4,0,4);
                if(b.Content is TextBlock caption)caption.FontSize=13;
                tabs.Children.Add(MarginOf(b,M(0,0,3,4)));
            }
        }
        search.TextChanged+=(_,_)=>{itemQuery=search.Text;limit=24;Fill();list.ScrollToTop();};
        Tabs();Fill();
        var queryBox=new Grid();
        var emptyHint=T("搜索名称或效果",13,Skin.Ghost,false,M(12));emptyHint.IsHitTestVisible=false;
        void Hint()=>emptyHint.Visibility=search.Text.Length==0&&!search.IsKeyboardFocused?Visibility.Visible:Visibility.Collapsed;
        queryBox.Children.Add(search);queryBox.Children.Add(emptyHint);
        search.TextChanged+=(_,_)=>Hint();search.IsKeyboardFocusedChanged+=(_,_)=>Hint();Hint();
        var head=V(Pair(FolioHeading(2,"思绪与藏品","COLLECTION",true),BagShortcut(game) is {} bagKey?H(total,bagKey):total),Gap(6),queryBox,Gap(6),tabs,Gap(5));
        var main=Area(head,list);
        var side=V(Pair(FieldTitle("解读试算","PAIR"),Pill("回路线",()=>StoryGo(game,0),false,true)),Gap(5));
        string[] names=SarkazThoughts.Cards.Value.Keys.OrderByDescending(v=>active.Any(x=>x.it.name==v))
            .ThenBy(s=>s).ToArray();
        string Label(string name)=>name!=""?name:"选择思绪";
        void Choose(string a,string b){storyItem=a;storyOther=b;RedrawStory(game);}
        side.Children.Add(H(Pick(Label(storyItem),names,i=>Choose(names[i],storyOther),137),
            T(" ＋ ",15,Sub),Pick(Label(storyOther),names,i=>Choose(storyItem,names[i]),137)));
        side.Children.Add(Gap(7));
        var mix=SarkazThoughts.Mix(storyItem,storyOther,Story.BandId);
        if(mix!=null){
            int weight=new[]{storyItem,storyOther}.Sum(s=>SarkazThoughts.Weight(SarkazThoughts.Cards.Value[s],env));
            var award=Catalog.Items.FirstOrDefault(i=>i.name==mix.Product);
            side.Children.Add(StoryStrip("投入负荷 "+weight,mix.Summary+(award!=null?"\n"+award.desc:"")));
            string settled=SarkazThoughts.Preview(run,storyItem,storyOther,env);
            if(settled.Length>0)side.Children.Add(WrapText(settled,13,Sub,M(0,5)));
            if(mix.Product is "拯救" or "停止")
                side.Children.Add(StoryStamp("凉笙づ · 连续解读","https://www.bilibili.com/video/BV1kYBxBgEzV/?p=4",183.5,"拟态死仇第三局下半场"));
            foreach(string key in new[]{storyItem,storyOther}.Distinct())
                if(SarkazThoughts.Keep(key) is string warn)side.Children.Add(WrapText(warn,13,Amber,M(0,5)));
            side.Children.Add(Pill("清空试算",()=>Choose("",""),false,true));
        }else side.Children.Add(WrapText("选两枚思绪，查看固定配方或三类奖励的基础概率。分队按本局设置计算。",13,Ink));
        side.Children.Add(WrapText("试算不消耗存货。负荷和构想以地图读数为准，固定配方以外的额外掉落请在游戏中核对。",12,Gray,M(0,5)));
        side.Children.Add(Rule(10));
        side.Children.Add(StoryInspirationControl(game,true));
        if(run.Map?.MindMap is SarkazMap map){
            string option=SarkazThoughts.Relief(run,env,map.Meter);
            if(option!=""){
                side.Children.Add(StoryStrip(env.Settings.PreserveInspiration?"舍弃备用灵感 · 仅试算":"使用灵感 · 仅试算",option+" 按已记入且尚未移除的数量计算。"));
                side.Children.Add(Gap(7));
            }
        }
        side.Children.Add(T("本局持有",15,Ink,true));
        if(active.Length==0)side.Children.Add(WrapText("点记入确认。画面中的候选可能尚未获得，支援道具只保留最近确认的一件。",13,Sub,M(0,5)));
        else side.Children.Add(Choices(active.Select(z=>(UIElement)Pill(z.it.name+(z.n>1?" ×"+z.n:""),()=>{
            itemType="已持有";itemQuery=z.it.name;RedrawStory(game);
        },true,true,26,6)).ToArray()));
        side.Children.Add(Rule(10));
        side.Children.Add(T("已知组合",15,Ink,true));
        foreach(var x in SarkazData.World.Value.mix){
            var button=Pill(x.a+" ＋ "+x.b+" → "+x.reward,()=>Choose(x.a,x.b),false,true,27,5);
            side.Children.Add(MarginOf(button,M(0,3)));
        }
        return Lacquer(Split(main,Lacquer(Scroll(side),12,true),344),game?16:12);
    }
}
