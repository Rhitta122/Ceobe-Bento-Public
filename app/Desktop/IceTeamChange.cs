using static Tide.V2;
using BG=Tide.BossGuide;
namespace Tide;

// Hypothetical ticket and team change. The cap on field deployments is unrelated to
// carrying capacity. Only a user can say whether the party has an empty slot.
internal static class IceTeamChange {
    internal record Projection(string Incoming,string Leaving,BG.Plan Before,BG.Plan After){
        public string[] Gained=>Changes(1);
        public string[] Weaker=>Changes(-1);
        string[] Changes(int sign)=>After.Needs.Select(n=>n.Key)
            .Where(k=>Math.Sign(After.Cover(k)-Before.Cover(k))==sign).ToArray();
        public string[] Openers=>After.Names("开局");
        public string[] RemovedOpeners=>Before.Names("开局").Except(Openers).ToArray();
        public string Opening(){
            if(Openers.Length==0)return "开局缺回费人选。先算落地费用，或保留能回费的先锋。";
            var names=string.Join("、",Openers);
            if(RemovedOpeners.Length>0)return "开局改由"+names+"承担。"+
                (Openers.All(n=>BG.Actors[n].branch=="agent")?"需要有敌人可打，开场无目标时回费会慢。":"请核对首轮回费和阻挡。");
            return "开局仍由"+names+"承担。";
        }
    }
    internal static Projection? Preview(Run r,BG.Plan pool,BG.Pick pick,string leaving){
        var target=BG.Resolve(r);
        if(r.Sarkaz!=null||target==null||target!=pool.Target||!BG.Active(r)||pool.TeamOnly||
            !pick.Enough||BG.Away(r,pick.Person.name)||pick.Skill.name!=pick.Person.name)return null;
        var team=BG.Available(r,true).ToList();
        string name=pick.Person.name;
        if(team.Count==0||team.Contains(name)&&leaving!=""||leaving!=""&&!team.Contains(leaving))return null;
        var shadow=new Run{Floor=r.Floor,Difficulty=r.Difficulty,BossGoal=r.BossGoal,StageId=r.StageId,
            Roster=BG.Available(r).ToList(),Team=team,HudStats=new(r.HudStats),Elite=new(r.Elite)};
        if(!BG.Confirm(shadow,pick))return null;
        if(leaving!="")team.Remove(leaving);
        if(!team.Contains(name))team.Add(name);
        var before=BG.Build(r,target,true);
        var after=BG.Build(shadow,target,true,pick.Skill);
        if(!after.Selected.TryGetValue(name,out var assigned)||assigned.slot!=pick.Skill.slot||
            assigned.phase!=pick.Skill.phase)return null;
        return new(name,leaving,before,after);
    }
}

public sealed partial class Shell {
    UIElement? TrialTeam(BG.Plan pool,BG.Pick pick,Func<bool> edited){
        var available=BG.Available(run,true);
        if(available.Length==0||!pick.Enough||!BG.Active(run)||run.Sarkaz!=null)return null;
        string name=pick.Person.name;
        bool already=available.Contains(name);
        var labels=already?new[]{"原位进阶"}:available.Select(n=>"换下 "+n).Prepend("若有空位").ToArray();
        var view=V();var host=new Border();bool show=false;
        void Draw(int slot){
            if(edited()||slot<0||slot>=labels.Length){host.Child=null;return;}
            var z=IceTeamChange.Preview(run,pool,pick,slot==0?"":available[slot-1]);
            if(z==null){host.Child=WrapText("编队或券面已变，请重算。",12,Amber);return;}
            var panel=V();
            if(!already){
                var choose=H(Pill("‹",()=>Draw((slot+labels.Length-1)%labels.Length),false,true,30,10),
                    MarginOf(Pick(labels[slot],labels,Draw),M(4,0)),Pill("›",()=>Draw((slot+1)%labels.Length),false,true,30,10));
                panel.Children.Add(MarginOf(choose,M(0,4,0,2)));
            }
            var s=z.After.Selected[name];
            panel.Children.Add(WrapText(z.After.Target.Name+"   /   "+name+" · "+s.Title,13,Mint,M(0,5)));
            panel.Children.Add(WrapText("加强  "+CoachJoin(z.Gained,"暂无")+"    减弱  "+CoachJoin(z.Weaker,"暂无"),
                12,z.Weaker.Length>0?Amber:Ink,M(0,3)));
            panel.Children.Add(WrapText(z.Opening(),12,z.Openers.Length==0||z.RemovedOpeners.Length>0?Amber:Ink,M(0,3)));
            var front=z.After.Names("前排");
            panel.Children.Add(WrapText(front.Length>0?"前排  "+CoachJoin(front):"还缺前排，请单独留能接敌的人。",12,front.Length==0?Amber:Ink,M(0,3)));
            var changes=z.After.Selected.Values.Where(t=>t.name!=name&&z.Before.Selected.TryGetValue(t.name,out var a)&&a.slot!=t.slot)
                .Select(t=>t.name+t.Short).ToArray();
            if(changes.Length>0)panel.Children.Add(WrapText("还需调整技能  "+CoachJoin(changes),12,Amber,M(0,3)));
            if(z.After.Unrated.Length>0)panel.Children.Add(WrapText("尚未计入  "+CoachJoin(z.After.Unrated),12,Sub,M(0,3)));
            if(name=="玛恩纳"&&pick.Promote&&s.slot==3&&run.Difficulty==15){
                var examples=IceScouting.Examples("GUARD").ToArray();
                if(examples.Length>0){
                    var links=new WrapPanel();
                    foreach(var (t,caption) in new[]{(2504.767,"券面"),(2528.5,"换人"),(2565.5,"落地")}){
                        var shot=examples.SingleOrDefault(a=>a.at==t);if(shot==null)continue;
                        var link=Pill(caption+" ↗",()=>Link(shot.Url,shot.note),false,false,23,6);
                        link.ToolTip=shot.note;links.Children.Add(MarginOf(link,M(0,4,4,0)));
                    }
                    panel.Children.Add(WrapText("以守代攻实录 · 花 3 希望进阶，换下桃金娘时仍有伊内丝。落地另花 11 费。请按你的券价和部署费重算。",12,Sub,M(0,4)));
                    panel.Children.Add(links);
                }
            }
            panel.Children.Add(WrapText("仅试排编队。按所选结局重排技能，未登记招募、换人或扣费。",11,Sub,M(0,4)));
            panel.Loaded+=(_,_)=>{if(show&&panel.IsVisible)view.BringIntoView();};
            host.Child=Boxed(panel,"#203339",0,8,M(0,5));
        }
        var open=Pill("试排编队   ▾",()=>{
            if(edited())return;
            show=!show;if(!show)host.Child=null;else Draw(0);
        },false,true,25,8);
        open.ToolTip=already?"比较这名干员进阶前后。":"假设券面已确认。试试有空位或换下已编队干员两种情况。";
        view.Children.Add(MarginOf(open,M(0,5,0,0)));
        view.Children.Add(host);return view;
    }
}
