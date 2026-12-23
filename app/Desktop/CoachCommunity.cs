using static Tide.V2;
using BG=Tide.BossGuide;
using CC=Tide.Community;
namespace Tide;

public sealed partial class Shell {
    string communityStage="",communityBv="";
    bool communityUnits;
    int communityFilter;
    void ClearCommunity(){communityStage=communityBv="";communityUnits=false;communityFilter=0;}
    UIElement CoachCommunity(bool game){
        var db=CC.Films;
        if(db.Length==0)return WrapText("影语集索引缺失或未通过校验，暂时无法对照。",14,Amber);
        var follow=CC.Auto(run);
        var options=db.DistinctBy(f=>f.stage).ToArray();
        string[] ids=new[]{"","*"}.Concat(options.Select(f=>f.stage)).ToArray();
        string[] labels=new[]{"跟随本局目标","全部关卡"}.Concat(options.Select(f=>f.Label)).ToArray();
        int idx=Math.Max(0,Array.IndexOf(ids,communityStage));
        void Show(){OpenCoach(game,4);}
        void SelectStage(int k){communityStage=ids[k];communityBv="";Show();}
        var choose=Pick(labels[idx],labels,SelectStage,177);
        bool team=coachTeam&&run.Team.Count!=0;
        string[] limits={"全部条件","隐藏拼接等示例","仅站内无附注","仅看拼接等示例"};
        void Filter(int i){communityFilter=i;communityBv="";Show();}
        var filter=Pick(limits[communityFilter],limits,Filter,140);
        filter.ToolTip="包括拼接、概率或操作假设、版本限制，以及实战中阵容切换或补位未核清的例子。未列附注也要核对藏品与精英阶段。";
        var scoped=db.Where(f=>idx==0?(follow.Length==0||follow.Contains(f.stage)):
            idx==1||f.stage==ids[idx]).ToArray();
        var hidden=scoped.Where(f=>f.unavailable!=null).ToArray();
        var list=CC.Match(scoped.Where(f=>f.Includes(communityFilter)),run,team);
        var flip=H(Pill("可用 "+BG.Available(run).Length,()=>{coachTeam=false;communityBv="";Show();},!team,true,28,8));
        if(run.Team.Count>0)flip.Children.Add(Pill("编队 "+run.Team.Count,()=>{coachTeam=true;communityBv="";Show();},team,true,28,8));
        var info=T($"已复盘 {list.Count(x=>x.Data.review!=null)} / {list.Length}",12,Sub,false,M(11,0,0,0));
        if(hidden.Length!=0){
            info.Text+=$"  ·  失效 {hidden.Length}";
            info.ToolTip=string.Join("\n",hidden.Select(f=>f.Label+"  "+f.bv+"  "+f.unavailable));
        }
        var header=MarginOf(Pair(H(choose,MarginOf(filter,M(6,0,0,0)),info),flip),M(0,0,5,8));
        if(scoped.Length>0&&hidden.Length==scoped.Length){
            var x=hidden[0];
            return Area(header,V(WrapText(x.Label+"  ·  "+x.author+"  ·  "+x.bv,14,Ink),Gap(6),
                WrapText(x.unavailable!,14,Amber),Gap(8),
                Pill("查看站内阵表 ↗",()=>Link(x.Index,x.Label+"  ·  仅供查看来源")),
                Gap(8),Pill("浏览全部关卡",()=>SelectStage(1))));
        }
        if(list.Length==0&&communityFilter!=0)return Area(header,V(WrapText("没有符合筛选条件的分享。当前目标不变，可以重看全部条件。",14,Sub),
            Gap(8),Pill("重看全部条件",()=>Filter(0))));
        if(list.Length==0)return Area(header,V(WrapText("所选目标没有收录的分享。普通和紧急分别匹配。",14,Sub),
            Gap(8),Pill("浏览全部关卡",()=>SelectStage(1))));
        var selected=list.FirstOrDefault(m=>m.Data.bv==communityBv)??list[0];
        var left=V();
        foreach(var item in list){
            var f=item.Data;bool active=item==selected;
            string title=f.review?.title??CoachJoin(f.team.Select(t=>t.name));
            string counter=$"同名 {item.Same}/{item.Items.Length}";
            var line=Pair(CoachLabel(f.Label,active?Mint:Ink,13),T(counter,12,active?Mint:Sub));
            var body=V(line,WrapText(title,13,Ink,M(0,5,0,4)),
                WrapText(f.author+"   ·   "+(f.review==null?"只核阵表":f.review.steps.Length+" 处时码"),12,Sub));
            if(f.Caution!="")body.Children.Add(WrapText(f.Caution+"  ·  先核对条件",12,Amber,M(0,3,0,0)));
            var row=Flat(body,()=>{communityBv=f.bv;Show();},f.date+"  ·  "+f.bv,active?Slate:Bg,10);
            row.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            left.Children.Add(MarginOf(row,M(0,0,6,6)));
            if(active&&communityBv!="")row.Loaded+=(_,_)=>row.BringIntoView();
        }
        var rail=Scroll(left);rail.Width=game?286:236;rail.Margin=M(0,0,12);
        var clip=selected.Data;var review=clip.review;
        string credit=clip.Label+"  ·  "+clip.author+"  ·  "+clip.date;
        bool lineup=review==null||communityUnits;
        var tabs=new WrapPanel();
        if(review!=null)tabs.Children.Add(Pill("打法复盘",()=>{communityUnits=false;Show();},!lineup,true,27,8));
        tabs.Children.Add(Pill("对照阵容",()=>{communityUnits=true;Show();},lineup,true,27,8));
        var links=H(Pill("阵表 ↗",()=>Link(clip.Index,credit+"\n打开影语集对应的关卡列表。"),false,true,27,6),
            Pill("原片 ↗",()=>Link(clip.Url(),credit),false,true,27,6));
        var heading=MarginOf(Pair(tabs,links),M(0,0,6,7));
        var right=V();
        right.Children.Add(CoachStrip(V(CoachLabel(review?.title??clip.Label,Mint,15),
            WrapText("N15   /   "+credit,12,Ink,M(0,4)),
            WrapText(clip.conditions.Length==0?"站内没有另列附加条件。仍需核对模组与潜能。":"作者附注   "+clip.conditions,12,Amber,M(0,2))),true,8));
        if(lineup){
            if(review==null)right.Children.Add(WrapText("只核对了公开阵表。本条没有经过画面核实的打法。",13,Amber,M(0,0,0,7)));
            var missing=selected.Items.Where(x=>x.State==CC.Status.Missing).Select(x=>x.Hero.name);
            var waiting=selected.Items.Where(x=>x.State is CC.Status.Locked or CC.Status.Unknown).Select(x=>x.Hero.name);
            right.Children.Add(WrapText((team?"编队未列":"未登记")+"   "+CoachJoin(missing,"无")+"    /    需进阶或核对   "+CoachJoin(waiting,"无"),13,Ink,M(0,0,0,7)));
            foreach(var s in selected.Items){
                string need=BG.Levels[s.Hero.Move?.phase??0];
                string state=s.State switch{
                    CC.Status.Enough=>"满足技能阶段",CC.Status.Locked=>"需"+need,
                    CC.Status.Unknown=>"核对"+need,_=>team?"不在编队":"未登记"
                };
                var ready=s.State==CC.Status.Enough;
                right.Children.Add(CoachStrip(Pair(WrapText(s.Hero.Title,13,Ink),
                    T(state,12,ready?Mint:s.State==CC.Status.Missing?Sub:Amber)),ready,7));
            }
            if(clip.team.Any(u=>u.uncertain))
                right.Children.Add(WrapText("未计入匹配   "+string.Join("、",clip.team.Where(u=>u.uncertain).Select(u=>u.Title)),12,Sub,M(0,0,0,6)));
            if(clip.team.Any(u=>u.extra&&!u.uncertain))
                right.Children.Add(WrapText("原片另见的补位纳入对照，是否必需请看复盘。",12,Amber,M(0,0,0,5)));
            if(review!=null&&clip.Caution!="")right.Children.Add(WrapText(review.condition,12,Amber,M(0,0,0,6)));
            right.Children.Add(WrapText("模组为分享者所带。这里只比较姓名与技能解锁阶段，未推断本局模组、技能等级或部署费用。",12,Sub));
        }else if(review!=null){
            var same=selected.Items.Where(x=>x.State!=CC.Status.Missing).Select(x=>x.Hero.name);
            right.Children.Add(CoachStrip(V(WrapText("同名   "+CoachJoin(same,"暂无重合")+"   /   满足技能阶段 "+selected.Ready+" 人",12,Sub),
                WrapText(review.lesson,14,Ink,M(0,6)),WrapText(review.condition,13,Amber,M(0,3)))));
            foreach(var s in review.steps){
                var btn=Pill("›  "+AnnualStudy.Time((int)s.at),()=>Link(clip.Url(s.at),credit+"\n"+s.text),false,false,26,6);
                btn.Width=83;
                right.Children.Add(CoachStrip(StyleKit.Left(MarginOf(btn,M(0,0,9,0)),WrapText(s.text,13,Ink)),false,7));
            }
        }
        return Area(header,StyleKit.Left(rail,Area(heading,Scroll(right))),
            WrapText("先列有实战复盘的分享，再按名单与技能阶段匹配。时码按原片计，点击确认后打开，名单留在本机。",12,Sub,M(0,5)));
    }
}
