using static Tide.V2;
namespace Tide;

public sealed partial class Shell
{
    static WrapPanel Choices(params UIElement[] items){
        var w=new WrapPanel();
        foreach(var it in items)w.Children.Add(MarginOf(new Border{Child=it},M(0,0,5,5)));
        return w;
    }
    static readonly Dictionary<string,string> UpgradeNames=new(){
        {"REST","安全的角落"},{"BATTLE_SHOP","诡意行商"},{"ALCHEMY","去伪存真"}
    };
    void ShowStoryBag(bool game,string name=""){
        itemQuery=name;storyItem=storyOther="";itemType="";
        if(game){mode="藏品";RefreshHud();}else Nav(2);
    }
    void StoryToggle(bool game,string name){
        var v=Catalog.Items.FirstOrDefault(x=>x.name==name&&x.type is "收藏品" or "灵感" or "遗愿" or "支援道具");
        if(v==null||run.Done)return;
        StorySave(game,r=>{
            var ix=r.Bag.FindLastIndex(x=>x.id==v.id&&!x.used);
            if(ix>=0)r.Bag[ix]=r.Bag[ix] with{used=true};
            else {RelicBridge.Swap(r,v);r.Bag.Add(new(v.name,v.type,id:v.id));}
            r.Log((ix>=0?"已失去 · ":"持有 · ")+name);
        });
    }
    UIElement StoryInspirationControl(bool game,bool explain=false){
        bool keep=Story.PreserveInspiration;
        var button=Pill(keep?"保护生效灵感 · 已开":"保护生效灵感 · 关",()=>StorySave(game,r=>{
            r.Sarkaz!.PreserveInspiration=!keep;
            r.Log(!keep?"减负试算 · 保护生效灵感":"减负试算 · 可替换灵感");
        }),keep,true,29,8);
        button.IsEnabled=!run.Done;
        string note="这是本局的试算偏好。想保留已用灵感时打开，只考虑舍弃备用灵感。战后按需关闭。";
        button.ToolTip=note;
        var view=V(MarginOf(button,M(0,4,0,2)));
        if(explain)view.Children.Add(WrapText(note,12,Sub,M(0,3)));
        return view;
    }
    UIElement StoryWorld(bool game){
        var e=StoryEnv;var now=Story;
        var all=Catalog.Items;
        var bands=all.Where(i=>i.type=="分队").OrderBy(v=>v.id.Contains("band_22_"))
            .ThenBy(i=>i.name).ToArray();
        string Label(Item i){
            var options=bands.Where(t=>t.name==i.name).ToArray();
            int idx=Array.IndexOf(options,i);
            return i.name+(options.Length==1?"":i.name=="异想天开分队"?(idx==0?" · 随机":" · 组合 "+idx):" · "+(idx+1));
        }
        var band=bands.FirstOrDefault(i=>i.id==now.BandId);
        var era=all.FirstOrDefault(i=>i.name==now.Era&&i.type=="年代");
        var ages=all.Where(i=>i.type=="年代").Select(i=>i.name).ToArray();
        var bandLabels=bands.Select(Label).Prepend("选择分队").ToArray();
        var selector=Pick(band==null?"选择分队":Label(band),bandLabels,i=>{
            storyTrace.Reset();
            StorySave(game,r=>r.Sarkaz!.BandId=i==0?"":bands[i-1].id);
        },185);
        var agePicker=Pick(era?.name??"无年代影响",ages.Prepend("无年代影响"),i=>
            StorySave(game,r=>r.Sarkaz!.Era=i==0?"":ages[i-1]),178);
        var left=V(Pair(FieldTitle("本局环境","CONDITIONS"),Pill("回到路线",()=>StoryGo(game,0),true,true)),Gap(7),
            Choices(selector,agePicker),
            WrapText(band?.desc??"分队同名时，按实际加成选择对应版本。未指定时不预设首刷免费。",13,band==null?Amber:Ink));
        if(era!=null)left.Children.Add(WrapText(era.desc,13,Amber,M(0,4)));
        left.Children.Add(Rule(10));
        string[] ends={"二 · 双王记","三 · 天使之城","四 · 遁入阇那","五 · 无瑕之日"};
        bool[] active={now.Second,now.Third,now.Fourth,now.Fifth};
        var toggle=Choices(ends.Select((s,i)=>(UIElement)Pill(s,()=>StorySave(game,r=>{
            var config=r.Sarkaz!;
            switch(i){
                case 0:config.Second=!config.Second;break;
                case 1:config.Third=!config.Third;if(config.Third)config.Fourth=false;break;
                case 2:config.Fourth=!config.Fourth;if(config.Fourth)config.Third=false;break;
                case 3:config.Fifth=!config.Fifth;break;
            }
            if(EndingRoute.Read(r) is {} plan){
                bool[] mask={false,false,config.Second,config.Third,config.Fourth,config.Fifth};
                plan.Goals=Enumerable.Range(2,4).Where(j=>mask[j]).ToList();
                plan.Quiet=false;
            }
        }),active[i],true,30,8)).ToArray());
        left.Children.Add(toggle);
        var goals=SarkazObjective.For(e).ToArray();
        if(goals.Length==0)left.Children.Add(WrapText("常规路线会保留更多选择。可同时追二、五，再选三或四。方盒与莲瓣互斥。"));
        foreach(var g in goals)
            left.Children.Add(StoryStrip(g.Label+"　"+g.Step,g.Tip));
        left.Children.Add(Rule(10));
        left.Children.Add(Pair(FieldTitle("关键物品","EFFECTS"),Pill("思绪与藏品",()=>ShowStoryBag(game))));
        left.Children.Add(WrapText("点亮表示已持有，再点标为失去。解读或交换后更新两边。",12,Sub,M(0,5,0,8)));
        var important=new List<string>{"随身画笔","死魂灵残躯","贪婪天平"};
        important.Add("未叙魔王残片");
        if(now.Second)important.AddRange(new[]{"纯白花瓣","无字地契","巴别塔誓言","滚动先祖"});
        if(now.Third)important.AddRange(new[]{"先知长角","时与光"});
        if(now.Fourth)important.AddRange(new[]{"片瓣","阿纳萨羯磨"});
        if(now.Fifth)important.AddRange(new[]{"预言显像","绝望","拯救","停止","无终之钥","终结的骨架","终结的躯体","终结的实相"});
        left.Children.Add(Choices(important.Where(name=>all.Any(x=>x.name==name)).Select(name=>(UIElement)
            Pill(name,()=>StoryToggle(game,name),e.Has(name),true,28,7)).ToArray()));
        left.Children.Add(Rule(12));
        left.Children.Add(FieldTitle("历史重构 · 路线","DEVELOPMENT"));
        left.Children.Add(WrapText("只勾选已解锁的加成。开路先全额付费，进格奖励可用于随后的事件。",12,Sub,M(0,5)));
        left.Children.Add(Choices(
            Pill("战争诗歌",()=>StorySave(game,r=>r.Sarkaz!.WarPoetry=!now.WarPoetry),now.WarPoetry,true),
            Pill("未来遐想",()=>StorySave(game,r=>r.Sarkaz!.ScoutHope=!now.ScoutHope),now.ScoutHope,true),
            Pill("乱流打捞",()=>StorySave(game,r=>r.Sarkaz!.ScoutIdea=!now.ScoutIdea),now.ScoutIdea,true)));
        left.Children.Add(WrapText("依次为狭路相逢 +1 缕、先行一步 +1 希望、派遣归队可带回 1 缕。归队前不预支。",12,Sub,M(0,4)));
        left.Children.Add(StoryStamp("凉笙づ · 开路、进格与轻舟","https://www.bilibili.com/video/BV1FQjtzgE88/?p=1",5433,"7 缕开路后剩 4，进格得 1，再花 2 缕选轻舟"));
        left.Children.Add(Rule(12));
        left.Children.Add(FieldTitle("思维负荷干员","CAPACITY"));
        left.Children.Add(Gap(6));left.Children.Add(StoryBearers(game,e));
        left.Children.Add(Rule(12));
        left.Children.Add(FieldTitle("印象重建","UPGRADES"));
        left.Children.Add(WrapText("固化等级填本次画面所示。临时加深与刷新、通行分别付费，收益等实际出现后计入。",12,Sub,M(0,5)));
        foreach(var (key,title)in UpgradeNames){
            var set=SarkazData.World.Value.boosts[key];int count=set.permItemList.Length;
            int lv=Math.Clamp(now.Boosts.GetValueOrDefault(key),0,count);
            var change=Pick(title+" §"+lv,Enumerable.Range(0,count+1).Select(i=>title+" §"+i),i=>
                StorySave(game,r=>{
                    r.Sarkaz!.Boosts[key]=i;
                    if(i<count)r.Sarkaz.Temporary.RemoveAll(id=>set.tempItemList.Any(t=>t.upgradeId==id));
                }),137);
            var cost=lv<count?set.permItemList[lv]:set.tempItemList[0];
            left.Children.Add(MarginOf(Pair(change,T((lv<count?"下级 ":"临时 ")+cost.costItemCount+" 缕",13,Amber,true)),M(0,9,4)));
            if(lv<count)left.Children.Add(WrapText(set.permItemList[lv].desc,12,Sub,M(0,3)));
            else{
                left.Children.Add(WrapText("仅点亮游戏里已生效的临时效果。每次额外支付的构想按新读数为准。",12,Sub,M(0,3)));
                foreach(var item in set.tempItemList){
                    string id=item.upgradeId;
                    left.Children.Add(MarginOf(Pill(item.desc,()=>StorySave(game,r=>{
                        var list=r.Sarkaz!.Temporary;
                        if(!list.Remove(id))list.Add(id);
                    }),now.Temporary.Contains(id),true,28,6),M(0,4)));
                }
            }
            if(key=="REST"&&lv>=5)left.Children.Add(WrapText("上下路可通行，仍要准备纵移费用。听场史诗未必出现。",12,Amber));
        }
        var right=V(FieldTitle("通路预算","BALANCE"),Gap(9));
        if(run.Map is Board map&&map.Valid()){right.Children.Add(StoryMeters(game,map));right.Children.Add(Rule(8));}
        var weights=Enumerable.Range(1,9).Select(i=>$"每缕 {i}").Prepend("自动负荷").ToArray();
        var priority=SarkazData.Names.Skip(1).Take(13).Prepend("不指定").ToArray();
        right.Children.Add(Choices(
            PickN("生命",now.Life,1,99,n=>StorySave(game,r=>r.Sarkaz!.Life=n),true,85),
            PickN("护盾",now.Shields,0,99,n=>StorySave(game,r=>r.Sarkaz!.Shields=n),true,93),
            PickN("预留",now.Reserve,0,30,n=>StorySave(game,r=>r.Sarkaz!.Reserve=n??0),false,85),
            PickN("锭",run.Gold,0,200,n=>StorySave(game,r=>r.GoldOverride=n),true,83),
            Pick(weights[Math.Clamp(now.CustomWeight,0,9)],weights,n=>StorySave(game,r=>r.Sarkaz!.CustomWeight=n),109),
            Pick(now.Priority==""?"优先节点":now.Priority,priority,n=>StorySave(game,r=>r.Sarkaz!.Priority=n==0?"":priority[n]),134)));
        right.Children.Add(WrapText(now.Durability(now.Life) is int hp?$"登记耐久 {hp}　战后请核对生命和护盾。":"生命填当前值，护盾另填。未知保留横线。",12,Sub,M(0,1,0,6)));
        string price=e.Vertical is int v?$"纵移 {v} 缕，每缕负荷 {e.Weight}":"未选难度，不预判纵移";
        right.Children.Add(StoryStrip(price,"默认每缕 3。随身画笔 −1，时与光 +1，奇观年代依阶段再加 1 或 2。"+(now.CustomWeight>0?"当前以手填为准。":""),Amber));
        right.Children.Add(MarginOf(Pill(run.MerchantGone?"坎诺特已离开":"坎诺特仍在",()=>StorySave(game,r=>r.MerchantGone=!r.MerchantGone),run.MerchantGone,true),M(0,7)));
        right.Children.Add(Rule(11));
        right.Children.Add(T("抵达后再检查负荷",15,Ink,true));
        right.Children.Add(WrapText("超过临界点即混乱，超过 1.5 倍向下取整的阻滞点不能进入。先扣到达前的费用，再看能否进格。",13,Gray,M(0,4)));
        right.Children.Add(WrapText(SarkazTravel.ConfusionHint(e,true)+"。",13,Amber,M(0,5)));
        right.Children.Add(StoryInspirationControl(game,true));
        if(e.DeployExtra>0)right.Children.Add(WrapText($"结局物品再加部署费 {e.DeployExtra}。",13,Amber));
        if(e.Difficulty>=0){
            right.Children.Add(Rule(10));
            right.Children.Add(T("难度变化",14,Ink,true));
            foreach(var entry in all.Where(i=>i.type=="难度"&&int.TryParse(i.rarity.AsSpan(1),out int lv)&&lv<=e.Difficulty&&
                (lv>0||e.Difficulty==0)).Reverse())
                right.Children.Add(WrapText(entry.rarity+"　"+entry.desc,12,Sub,M(0,4)));
        }
        string subject=$"{run.Id}-{run.Floor}";
        return Split(StoryScroll(game,"world",subject,left),Card(StoryScroll(game,"endings",subject,right),12),322);
    }
    UIElement StoryBearers(bool game,SarkazEffects env){
        var cfg=env.Settings;
        var all=SarkazBearers.Members(run,env);
        var mark=all.Where(x=>x.Active).ToArray();
        var stamp=SarkazBearers.Stamp(env,all);
        bool confirmed=stamp!=""&&stamp==cfg.ConfirmedBearers;
        var w=V(WrapText("按已解锁的历史重构点亮加成，再选游戏里当前分担的干员。",13,Sub),Gap(6));
        void ChangePerk(Action<SarkazRun> edit)=>StorySave(game,r=>{edit(r.Sarkaz!);r.Sarkaz!.ConfirmedBearers="";});
        var buffs=Choices(Pill("通视 · N9 起",()=>ChangePerk(s=>s.Foresight=!s.Foresight),cfg.Foresight,true),
            Pill("异象脱敏",()=>ChangePerk(s=>s.Desensitized=!s.Desensitized),cfg.Desensitized,true));
        buffs.Children.Add(Pill("应急管道 · 部署 +1",()=>StorySave(game,r=>r.Sarkaz!.EmergencyChannel=!cfg.EmergencyChannel),cfg.EmergencyChannel,true));
        if(all.Any(t=>t.Name=="锡人"))buffs.Children.Add(Pill("锡人潜能 ≥3",()=>ChangePerk(s=>s.TinThree=!s.TinThree),cfg.TinThree,true));
        w.Children.Add(buffs);
        w.Children.Add(WrapText("通视使 4–6★ 的负荷值 +1，异象脱敏使 4–5★ 再 +1。"+(cfg.Foresight&&env.Difficulty<9?"当前难度未启用通视。":""),12,Sub,M(0,1,0,5)));
        if(all.Length>0){
            w.Children.Add(Choices(all.OrderByDescending(t=>t.Active).Select(t=>{
                var b=Pill(t.Name+" +"+t.Size+(t.Known?"":"*"),()=>ChangePerk(state=>{
                    var names=state.Bearers;
                    names.RemoveAll(n=>all.All(h=>h.Name!=n));
                    if(!names.Remove(t.Name)&&names.Count<3)names.Add(t.Name);
                }),t.Active,true,28,7);
                b.IsEnabled=mark.Length<3||t.Active;return (UIElement)b;
            }).ToArray()));
            var confirm=Pill(confirmed?"已核对 · 取消":"确认当前分担人",()=>StorySave(game,r=>{
                r.Sarkaz!.ConfirmedBearers=confirmed?"":stamp;
            }),confirmed,true,29,8);
            confirm.IsEnabled=stamp!=""&&!run.Done;
            w.Children.Add(Choices(confirm,Pill("清空选择",()=>ChangePerk(s=>s.Bearers.Clear()),false,true,29,8),
                Pill("校对练度",()=>StoryGo(game,2),false,true,29,8)));
            w.Children.Add(WrapText($"已选 {mark.Length}/3，合计 +{mark.Sum(t=>t.Size)}。"+
                (stamp==""?"先清理过期选择或补齐星号标出的精英等级。":confirmed?"改选后的增量可用于减负试算。":"确认前不把换人算进路线。"),12,confirmed?Mint:Amber));
            if(all.Any(t=>t.Name=="锡人"))w.Children.Add(WrapText("锡人天赋已计入。精一额外 +3，精二 +9，潜能 3 起再 +1。",12,Sub));
            var current=run.Map?.MindMap?.Meter??new();
            var protect=SarkazBearers.Protect(run,env,current);
            if(protect!=null)w.Children.Add(WrapText(protect.Text+$"。调整后 {current.Weight}/{current.Capacity+protect.Gain} 仍清晰，能减轻本次编队的攻击损失。",13,Mint,M(0,5)));
            var change=SarkazBearers.Upgrades(run,env,current).LastOrDefault();
            if(change!=null)w.Children.Add(WrapText("最多可"+change.Text+"。在游戏里更换后再核对读数。",13,Mint,M(0,5)));
        }else w.Children.Add(WrapText("先在本局队伍里确认名单和练度。"));
        if(env.Has("未叙魔王残片")){
            var affected=string.Join("、",mark.Where(x=>x.Fighting).Select(x=>x.Name));
            string alert=run.Team.Count==0?"先确认这场编队。":affected==""?"注意更换编队后重新核对。":
                (confirmed?"当前编队受影响的有":"待核对的编队交集有")+affected+"。";
            w.Children.Add(WrapText("未叙魔王残片使负荷干员攻击力 −30%。"+alert,13,Amber,M(0,5)));
        }
        w.Children.Add(WrapText("分担不妨碍出战，先行一步期间仍能分担。只能在地图换人，当前临界点以画面为准。",12,Sub,M(0,4)));
        w.Children.Add(WrapText("机动队前用寻澜替换罗比菈塔，27/20 变 27/23。纵移花 3 缕，入场降到 21，保住清晰。",13,Ink,M(0,4)));
        w.Children.Add(StoryStamp("凉笙づ · 先撤回开路","https://www.bilibili.com/video/BV11gj1zcEQ2/?p=1",1771,"开路预告从混乱到清晰"));
        w.Children.Add(StoryStamp("用工业后改让迷迭香分担","https://www.bilibili.com/video/BV11gj1zcEQ2/?p=1",1995,"25/26 仍清晰，下一战有逻各斯，没带迷迭香"));
        w.Children.Add(StoryStamp("凉笙づ · 调整分担人","https://www.bilibili.com/video/BV1fVikBgEJm/?p=3",2340,"同一局更换负荷干员"));
        return w;
    }
}

