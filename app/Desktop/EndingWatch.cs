using static Tide.EndingBook;
using static Tide.EndingRoute;
using WL=Tide.WindowsList;
namespace Tide;

internal static class EndingWatch {
    internal record Notice(string Label,int[] Options,bool Specific,string Signal="");
    static string Clean(string s)=>string.Concat(s.Where(char.IsLetterOrDigit)).Replace("叽","唧");
    public static Notice? Detect(Run r,Reading read){
        if(r.Done||read.Ambiguous||read.Map?.rewrite==true||read.Prompt.Length>0)return null;
        var choices=Selected(r);
        int floor=read.Map?.floor??(read.Floor>0?read.Floor:r.Floor);
        var words=read.Words.Select(x=>Clean(x.text)).Append(Clean(read.Event)).Append(Clean(read.Match?.name??"")).Where(x=>x!="").ToHashSet();
        if(words.Overlaps(new[]{"收藏品图鉴","探索结算","战术分队","结局图鉴","探索回顾","收藏品一览","个人数据"}))return null;
        if(Catalog.Sami&&words.Any(s=>s.Contains("空无"))&&words.Any(s=>s.Contains("伤痕"))&&
            words.Any(s=>s.Contains("坍缩")&&s.Contains('4')))
            return new("2 · 直至冬夜降临　失与得 · 空无和伤痕，先核对坍缩 +4",new[]{2},true);
        bool Match(string s){
            var key=Clean(s);
            if(key.Length<2)return false;
            if(key=="险路尽头"&&(floor>2||read.Map!=null))return false;
            if(key=="变化")return words.Contains(key)&&(words.Any(w=>w.Contains("邀约")||w.Contains("进入战斗")||w.Contains("信封")||w.Contains("笔迹"))||HasInvite());
            return words.Contains(key)||key.Length>=4&&words.Any(w=>w.Length<=key.Length+6&&w.Contains(key));
        }
        bool HasInvite()=>Catalog.Sami&&Progress(r,All[3])>=1;
        var hits=(from story in All from step in story.Steps
                  from name in step.Signals.Split('|') where Match(name)
                  orderby choices.Contains(story.Id) descending,name.Length descending
                  select (story,step,name)).ToArray();
        if(hits.Length>0){
            var hit=hits[0];
            var match=hits.Where(x=>x.name==hit.name).ToArray();
            var keys=match.Select(x=>x.story.Id).Distinct().ToArray();
            string help=match.Length>1&&!choices.Intersect(keys).Any()?"请核对手里的信物再选分支":hit.step.Task;
            if(choices.Any(id=>keys.All(other=>Pair(id,other)))||Block(r,hit.story)!="")
                help="与本局路线冲突，先核对再选择";
            else if(ChoiceCue(r,choices,floor,hit.story.Id,hit.name) is {} advice)
                help=advice;
            string group=string.Join(" / ",keys)+" 结局";
            if(keys.Length==1)group=hit.story.Id+" · "+hit.story.Title;
            return new(group+"　"+hit.name+(hit.name==help?"":"　"+help),keys,true,hit.name);
        }
        if(read.Map is not {} b||!b.Valid()||!b.auto||b.floor<=0||b.inferred.Count>0)return null;
        if(LunchCoach.ChainLocked(r))return null;
        if(Catalog.Sami&&r.Ignores(floor))return null;
        var allowed=Catalog.Sui&&floor>=9?GardenPlan.LitOptions(b).ToHashSet():null;
        var spots=b.nodes.Where((n,i)=>!n.manual&&!n.current&&(allowed?.Contains(i)??(b.Here==null||Catalog.Topic=="blackflow"||n.col>=b.Here.col))).ToArray();
        if(Catalog.Sami&&(choices.Length==0||choices.Contains(3))&&Network(r,b) is {} clue)return clue;
        if(Catalog.Topic=="blackflow"&&choices.Contains(4)&&Progress(r,All[3])==0&&floor<=2&&
            !spots.Any(x=>x.type=="险路尽头")&&ExitHints(b) is {Count:>0} exits){
            return new("四结局 · 出口候选 "+string.Join(" / ",exits.Select(s=>$"{s.row+1}行{s.col+1}列"))+"　核对险路尽头，救人留 10 锭",new[]{4},false);
        }
        var options=new List<(Branch branch,EndingBook.Step step,Spot pos)>();
        foreach(var branch in All.OrderByDescending(s=>choices.Contains(s.Id))){
            int k=Progress(r,branch);
            if(k==branch.Steps.Length)continue;
            var s=branch.Steps[k];
            if(!s.Here(floor)||Block(r,branch)!="")continue;
            if(choices.Length>0&&!choices.Contains(branch.Id))continue;
            if(choices.Length==0&&branch.Id==1)continue;
            if(Catalog.Topic=="blackflow"&&branch.Id==4&&k==1)continue;
            if(Delay(r,new(branch,k,s),floor)!="")continue;
            foreach(var pos in spots){
                if(!s.Accept(pos.type)||LunchCoach.JobSpent(r,b,pos,out _)||pos.type is "作战" or "紧急作战" or "险路恶敌")continue;
                if(Catalog.Topic=="blackflow"&&branch.Id==2&&k==0&&
                   (pos.type=="不期而遇"&&floor<2||pos.type=="诡意行商"&&floor>3))continue;
                options.Add((branch,s,pos));
            }
        }
        if(options.Count==0)return null;
        var best=options[0];
        var same=options.Where(x=>x.pos.type==best.pos.type).ToArray();
        var ids=same.Select(x=>x.branch.Id).Distinct().ToArray();
        string where=same.Select(x=>x.pos).Distinct().Count()==1?$" · {best.pos.row+1}行{best.pos.col+1}列":" · 多处";
        string what=ids.Length>1?"核对分支选项":best.step.Task;
        return new("候选 "+string.Join("/",ids)+" 结局　"+best.pos.type+where+"　"+what,ids,false);
    }
    static Notice? Network(Run r,Board b){
        if(b.template!="sami"||r.Floor!=b.floor||Progress(r,All[2])!=1||SamiRoute.NetworkFloor(r)+1!=b.floor)return null;
        var c=CampaignGates.Find(b,r,-1,new("三结局",new[]{"悲观者囚笼"},"",false),SamiRoute.Graph(b),-1,SamiRoute.NetworkFloor(r));
        if(c.Nodes.Count!=1)return null;
        return new("三结局候选　底路紧急接命运 · 确认无纵线后找悲观者囚笼",new[]{3},false);
    }
    // Text can identify an event or one of its options. The current commitment
    // comes only from the player's confirmed steps or unspent inventory.
    static string? ChoiceCue(Run r,int[] selected,int floor,int id,string signal){
        var bag=Possessions(r);
        bool Has(string name)=>bag.Contains(name);
        bool Wants(int n)=>selected.Contains(n);
        if(Catalog.Topic=="blackflow"){
            if(id==3&&signal is "未涉足之树" or "尝试探索树的源头"){
                if(Has("怦然信标"))return "已有信标，不必为三线再派人";
                if(Recorded(r,"3.0")>=0)return "已派人，归队再核信标和 2 希望";
                if(signal=="未涉足之树")return "只认「源头」，选「内部」不算";
                return "确认是源头再派人，留住接线和治疗";
            }
            if(id==2&&signal is "窥视箱中" or "好奇心与死"){
                var chain=LunchCoach.Chain(r);
                if(chain.Locked)return "已保护证据，不能再离开补给";
                if(signal=="窥视箱中")return "先整队和补给，保护证据后不能离开";
                if(chain.Discs==2||chain.Marked)return "已有标记，不用再付定位费";
                return chain.Discs==1?"见到 50 锭报价再决定是否定位":"先核沙盘，再看是否需要定位";
            }
        }else if(Catalog.Sui){
            if(id==5&&signal is "点睛" or "点墨生器"){
                if(Has("追忆仪")||Has("小磨唧")||Has("小磨叽")||Progress(r,All[4])>0)
                    return "已记后续进度，核对本局背包";
                return Wants(2)&&Progress(r,All[1])==0?"二接五先换隐蝶墨，点墨清空希望和锭":"点墨清空希望和锭，先核队伍和生命上限";
            }
            if(id==4&&signal is "提请起盒" or "触碰卷轴")
                return "送出后沿途停用，入卷前看谁还能接线";
            if(id==2&&signal is "祠堂口" or "奉碑行仪")
                return Has("墨化残碑")?"打二线要选奉碑行仪":"先核墨化残碑，有墨还要取碑";
            if(id==5&&signal is "谋定" or "望向阴影")
                return "望向阴影不可撤回，普通战选清晰身影";
        }else if(Catalog.Sarkaz){
            if(id==2&&signal is "尾页" or "报出魔王的名讳")
                return Has("巴别塔誓言")?"保二线选报出魔王的名讳":"先核巴别塔誓言，拿齐花瓣地契还要解读";
            if(id==3&&signal is "待诉说的真相" or "用构想补足缺陷" or "用构想弥补缺陷")
                return "抵达后另核 2 缕构想，刷出不算入章";
            if(id==4&&signal=="轻舟共渡")return "选双莲座前先核两名对空和 2 缕构想";
        }else if(Catalog.Sami){
            if(id==2&&signal is "走过萨米的臂膀" or "戴上头盔")
                return Has("树痕之盔")?"二线要戴上头盔，选前进会错过":"先核头盔，宣告后还要搜索营地";
            if(id==4&&Wants(3)&&signal!="视界邀约"){
                if(floor is >=1 and <=5&&Has("维度流质"))return "已持流质，过五层转永恒之尘";
                if(floor is >=1 and <=5)return "三接四先过五层，别提前取流质";
                if(floor is not (6 or 7))return "先核所在层，三接四在六层再取流质";
            }
        }
        return null;
    }
}
public sealed partial class Shell {
    EndingWatch.Notice? endingHit;
    string lastEndingAlert="";
    long endingTick;
    Window? endingToast;
    long closeEndingAt;
    void HideEndingToast(){
        endingToast?.Close();endingToast=null;
    }
    void ResetEndingHit(){
        endingHit=null;lastEndingAlert="";endingTick=0;HideEndingToast();
    }
    // No image is stored. A title or an option is a cue, never an acquisition.
    void ObserveEnding(Reading sample,bool imported){
        var notice=EndingWatch.Detect(run,sample);
        if(!imported&&sample.Map!=null&&live==null)notice=null;
        var before=endingHit;
        endingHit=notice;
        long now=Environment.TickCount64;
        if(notice!=null){
            Say((imported?"截图 · ":"")+notice.Label);
            bool repeat=lastEndingAlert==notice.Label&&now-endingTick<22000;
            bool actionable=notice.Specific||notice.Options.Any(SelectedGoals().Contains);
            if(!repeat&&actionable&&!imported&&!testing&&!example&&!floating&&!previewHud&&focused&&
                target is {} t&&GameInput(t)&&WL.GetForegroundWindow()==t.Handle&&WL.GetClientRect(t.Handle,out var rect)&&rect.r>480){
                var origin=new WL.Pt();
                if(WL.ClientToScreen(t.Handle,ref origin)){
                    HideEndingToast();
                    var pane=Floating(true);
                    var text=T(notice.Label+"   ·   "+hotkey,14,Skin.Light,true);
                    var card=Boxed(text,Skin.Header,0,8);
                    card.BorderBrush=C(Skin.Tab);card.BorderThickness=M(3,0);
                    pane.Content=new Viewbox{Child=card,Stretch=Stretch.Uniform};
                    int width=Math.Min(650,rect.r/2),h=Math.Clamp(rect.b/23,28,51);
                    var scale=VisualTreeHelper.GetDpi(pane);
                    pane.Width=width/scale.DpiScaleX;pane.Height=h/scale.DpiScaleY;
                    pane.Left=(origin.x+(rect.r-width)/2)/scale.DpiScaleX;pane.Top=(origin.y+rect.b*.103)/scale.DpiScaleY;
                    endingToast=pane;closeEndingAt=now+4600;
                    lastEndingAlert=notice.Label;endingTick=now;
                }
            }
        }
        if(before?.Label!=notice?.Label){
            if(floating&&mode is "" or "结局")RefreshHud();
            if(!previewHud&&currentPage==EndingIndex)Nav(EndingIndex);
            if(endingLine!=null)endingLine.Text=EndingSummary();
        }
    }
    int[] SelectedGoals()=>EndingRoute.Selected(run);
}
