using static Tide.V2;
using GS=Tide.GardenStudy;
using BG=Tide.BossGuide;
namespace Tide;
public sealed partial class Shell
{
    Button GardenGoalPicker(bool game){
        var targets=GardenEnding.Ids.Select(k=>Catalog.Stages.Single(s=>s.id==k)).ToArray();
        var goal=targets.FirstOrDefault(s=>s.id==run.BossGoal);
        string Name(Stage s)=>GardenData.Tag(s.id) is {Length:>0} t?s.name+" · "+t:s.name;
        var b=Pick(goal==null?"设结局目标":"目标 · "+Name(goal),new[]{"清除目标"}.Concat(targets.Select(Name)),i=>{
            gardenTarget="";
            GardenChange(game,r=>{
                r.BossGoal=i==0?"":targets[i-1].id;
                r.Log(i==0?"清除结局目标":"结局目标 · "+Name(targets[i-1]));
            });
        },179);
        b.ToolTip="选择本局目标，在路线偏好选「走结局」后会影响节点顺序。";return b;
    }
    internal static string MeteorNotes(Run r){
        const string first="正式开战后约 30 秒起落雷，单段 600 基础法伤，间隔约 0.4 秒。";
        if(GardenMarket.Ingots(r) is not int coins)return first+"基础 1 段，每 4 锭多 1 段。先核对源石锭，场内费用不算。";
        int count=1+coins/4;
        string span=(.4*(count-1)).ToString("0.#");
        return first+"按 "+coins+" 锭估计每台 "+count+" 段"+(count==1?"。":"，首末相隔约 "+span+" 秒。")+
            (coins>=152?"若只剩 15 秒，不能推定全部命中。":"结算前重新核对锭数。");
    }
    internal static string TrialTeam(Stage s,Run r,string[] members){
        var titles=members.Where(n=>r.Garden?.Guests.Contains(BG.Identity(n))!=true).Distinct().ToArray();
        if(members.Length==0)return "先登记本局可上场的干员。已暂离或入卷的不算人手。";
        var line=titles.Length==0?"名单中都已标记燃烛，先检查有无待试炼的人。":
           "待燃烛 "+titles.Length+" 人。先保能补残识缺口的干员，协助者可站在台外。";
        if(s.name!="赴陨"||!members.Contains("斩业星熊")||BG.Rank(r,"斩业星熊")<2)return line;
        int? money=GardenMarket.Ingots(r);
        return line+" 若带斩业星熊三技能，先看台位是否都在范围内。技力到位后开技，主动关闭才进入 11 秒代承致命伤害阶段，结束时强制退场。"+
          (money>=112?"按现有锭数，整串伤害跨度超过 11 秒，需另备保护。":"提前关技会缩短能覆盖落雷的时间，预留治疗。");
    }
    internal static string TrialNotes(Stage stage,Run r)=>stage.name switch{
        "谤天"=>"首击在 5 秒，基础 1000 法伤。后续每 5 秒加重 25%。台位与上下左右四格都受击，治疗和辅助尽量避开相邻格。",
        "迎雷"=>"每 5 秒承受相当于自身生命上限 40% 的真伤。堆生命也会抬高单次治疗需求，核对两次落雷间的治疗量。",
        "蔑震"=>"每 5 秒按试炼者自身攻击力结算物理伤害。先核攻击面板和防御，再决定是否给攻击增益。",
        "赴陨"=>MeteorNotes(r),
        "斥洪"=>"没有周期落雷。台上更容易被选中，且承受物理和法术伤害提高 50%。先让试炼者进入治疗范围，再引入后续敌人。",
        _=>""
    };
    UIElement GardenProof(GS.Case sample,bool game,bool card=false){
        string title=sample.Stage==""?sample.Label:sample.Stage+(sample.Label=="实战"?"":" · "+sample.Label);
        if(sample.Variant is {Length:>0} id&&Catalog.Stages.FirstOrDefault(w=>id==w.id)is {} specific)title=specific.Label;
        var jump=Pill("P"+sample.Part+"  "+sample.Clock+" ↗",()=>Link(sample.Link,sample.Bv+"   "+sample.Clock+"   仅打开公开视频"),false,true,27,9);
        jump.ToolTip=sample.Bv;
        var v=V(Pair(WrapText("第 "+sample.No+" 段    "+title+"   "+sample.Op,14,Skin.Second),jump));
        void Note(string text,string color,int size=13)=>v.Children.Add(WrapText(text,size,color,M(0,6,2,1)));
        Note(sample.TimeText,Skin.Light);
        if(sample.Use.Length>0)Note("本局参考    "+sample.Use,Skin.Accent);
        if(sample.Skills.Count>0){
            var marks=sample.Skills.Select(x=>{
                string who=x.Key;var move=BG.Actors[who].moves[x.Value-1];
                int level=BG.Rank(run,who);
                return who+" S"+x.Value+(level<0?"":level<move.phase?"（精英不足）":"");
            });
            Note("所见技能    "+string.Join("  ·  ",marks)+"。仅见选择面板不能确认开技。",Sub,12);
        }
        if(card){
            var matches=Catalog.Stages.Where(q=>sample.Matches(q)).ToArray();
            if(matches.Length==1)v.Children.Add(MarginOf(Pill("按本局看打法",()=>{gardenTarget=matches[0].id;GardenGo(game,3);},false,true),M(0,8)));
            else if(matches.Length>1)Note("有多个同名版本，先核分支和实际阵容。",Muted,12);
        }else if(string.IsNullOrEmpty(sample.Variant)&&Catalog.Stages.Count(q=>q.name==sample.Stage)>1)Note("同名关卡参考，版本未锁定。",Muted,12);
        return Boxed(v,Skin.Tile,0,12,M(0,2,4,7));
    }
    UIElement GardenBattle(bool game){
        var s=GS.Resolve(run,gardenTarget);
        if(s?.name=="末狩")gardenTeam=false;
        var team=GS.Roster(run,s,gardenTeam);
        var view=H(GardenTarget(game,s),MarginOf(GardenGoalPicker(game),M(7)));
        var lineup=Pill(gardenTeam?"只看编队":"可用名单",()=>{gardenTeam=!gardenTeam;GardenDraw(game);},gardenTeam,true,32,8);
        lineup.IsEnabled=s?.name!="末狩";
        var head=V(Pair(view,lineup),WrapText((gardenTarget!=""?"指定关卡":run.Stage!=null?"当前关卡":s==null?"可提前选关，或识别当前关卡":"结局目标")+"    /    "+
            (Garden.Aim=="走结局"?"路线参考已登记的结局目标":"选择「走结局」可按目标查找前置节点"),12,Muted,M(0,7,0,8)));
        var v=V();
        void Note(string text,string? col=null,int size=13)=>v.Children.Add(WrapText(text,size,col??Sub,M(0,5,5,3)));
        var model=GS.Model;
        if(s==null){
            v.Children.Add(GardenTitle("准备哪一战","TARGET"));
            Note("先选关卡，或在右侧登记本局干员。已识别的同名版本需要核对后才用对应变体。");
            foreach(var x in new[]{"ro5_b_5","ro5_b_6","ro5_b_7","ro5_b_9_c","ro5_b_9_e","ro5_b_10","ro5_fs_5","ro5_sv_5_b"}){
                var item=Catalog.Stages.Single(q=>q.id==x);
                v.Children.Add(MarginOf(Pill(item.Label,()=>{gardenTarget=x;GardenDraw(game);},false,true,34),M(0,6,7)));
            }
        }else{
            var b=H();
            if(!game)b.Children.Add(Pill("关卡详情",()=>{selectedStage=s;kind=query="";Nav(1);},false,true,29,8));
            b.Children.Add(Pill("出怪图 ↗",()=>Link("https://map.ark-nights.com/map/"+s.id),false,true,29,7));
            v.Children.Add(Pair(GardenTitle(s.Label,s.code),b));
            if(s.kind.StartsWith("明烛")){
                Note(s.note);Note(TrialNotes(s,run),Skin.Accent,14);Note(TrialTeam(s,run,team),Skin.Second);
            }
            if(s.kind.StartsWith("祸乱"))Note(s.note,Skin.Second);
            foreach(var p in GardenEnding.Brief(run,s))Note(p,Skin.Second);
            var cases=model.Reviewed.Where(q=>q.Matches(s)).OrderByDescending(q=>q.Variant==s.id)
                .ThenByDescending(q=>team.Contains(q.Op)).ThenByDescending(q=>q.Skills.Keys.Count(team.Contains)).ToArray();
            v.Children.Add(GardenStageInfo(s));v.Children.Add(Rule(8));
            v.Children.Add(GardenReferences(game,s,team));
            if(GardenForks.All.FirstOrDefault(z=>z.Stage==s.id) is {} fork){
                v.Children.Add(MarginOf(Pill("回看岔路    N18 · "+fork.Prefix,()=>OpenGardenPath(fork,game),false,true,30,8),M(0,0,4,8)));
            }
            v.Children.Add(GardenTitle("实战对照","N18"));
            if(cases.Length==0)Note("暂无人工核对的对应战例，以下仅列本局技能与编队证据。");
            else foreach(var q in cases)v.Children.Add(GardenProof(q,game));
            if(team.Length!=0){
                v.Children.Add(Rule(8));v.Children.Add(GardenTitle("按本局练度核对","SKILLS"));
                int denom=model.StageBase.GetValueOrDefault(s.name);
                Note(denom>0?"按同名关合并的战前编队共 "+denom+" 稿，未必是同一变体。下列 MAA 设置仅用于查技能。":"没有可用的同名战前编队样本。下列 MAA 设置仅用于查技能。",Muted,12);
                foreach(var name in team){
                    if(!BG.Actors.TryGetValue(name,out var a))continue;
                    int rank=BG.Rank(run,name);string[] slots=GS.Skills(name,rank);
                    string text=rank<0?"精英待核":slots.Length>0?string.Join("  ",slots):"无主动技能记录";
                    int count=model.ByStage.GetValueOrDefault(s.name)?.GetValueOrDefault(name)??0;
                    var seen=model.MAA.GetValueOrDefault(name)?.Where(k=>k>=1&&k<=slots.Length).Select(k=>"S"+k).ToArray();
                    var source=(denom>0?"同名关 "+count+" / "+denom+" 稿    ":"")+(seen?.Length>0?"MAA  "+string.Join(" / ",seen):"");
                    var what=Pair(T(name,14,Skin.Light,true),WrapText(source,12,Muted,M(6,0,6,0)));
                    var line=a.moves.Length==0?(FrameworkElement)what:GardenSkillLine(game,what,name,rank,true);
                    v.Children.Add(MarginOf(line,M(0,12,8,0)));Note(text,rank<0?Amber:Sub);
                    if(GS.Practice(run,s,name,rank) is {Length:>0} drill)Note(drill,Skin.Second);
                }
            }
            v.Children.Add(Rule(8));v.Children.Add(T(s.Quantity,14,Skin.Second,true));Note(string.Join("  ·  ",s.enemies.Select(q=>q.name).Distinct()));
        }
        return GardenSplit(GardenFrame(Area(head,Scroll(v)),15),GardenPrep(game,s,team,true),303);
    }
}
