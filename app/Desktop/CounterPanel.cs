// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell
{
    // Shared by the desktop and overlay. Selection uses the same target field
    // as the original stage picker. It neither claims the ending nor spends.
    UIElement CounterPanel(Meal.Field v,bool game,bool quick=false)
    {
        if(v.Prep is not {} p)return Gap(0);
        var stack=V();
        stack.Uid="备战 · 对策分工";
        bool warning=p.GuardRoad||p.State!="";
        var role=p.Gap;
        string cover=p.Line.Filled+" / "+p.Match.Posts.Length;
        string who=p.Certain?p.Label:p.Label+" · 待核分支";
        var lure=Meal.Lure(run,v,p);
        string request=lure?.Search==true?"木裂  /  诱导改道":role==Role.None?"已有分工":Meal.Title(role);
        if(p.Match.Posts.Count(x=>x==role)>1&&p.Match.Posts.Select((x,i)=>(x,i)).Any(q=>q.x==role&&p.Line.Hands[q.i]!=""))
            request="第二路"+request;
        stack.Children.Add(Pair(AtlasText("决战准备    /    "+who,13,Skin.Second,true),
            T(cover,14,warning?Amber:Skin.Accent,true)));
        stack.Children.Add(AtlasText(p.State!=""?"先核实人手与出战条件":p.GuardRoad?"先保沿途接线和治疗":request,18,warning?Amber:Skin.Accent,true));
        string hint=Meal.CounterHint(run,v,p);
        stack.Children.Add(WrapText(hint,13,Skin.Light,M(0,4)));
        void Cue(string key,string text){
            if(text.Length==0)return;
            var note=WrapText(text,13,Skin.Accent,M(0,6,0,3));note.Uid="备战 · "+key;stack.Children.Add(note);
        }
        Cue("畸症束缚",Meal.CoreAdvice(run,v,p));
        Cue("哨兵起手",Meal.SentinelFire(run,v,p));
        Cue("换线",Meal.ReliefCue(run,v,p));
        if(!warning)Cue("已有反隐",Meal.ReadyReveal(run,v));
        if(!warning)Cue("对策条件",Meal.PrepTransfer(run,v,p));
        if(lure is {} cat){
            string line=hint==cat.Advice?"":cat.Advice;
            if(!quick&&p.Comparing&&p.State==""&&!p.GuardRoad)line+=Meal.CatPlay(cat);
            if(line!=""){
                var cue=WrapText(line,13,Skin.Accent,M(0,6,0,3));
                cue.Uid="备战 · 木裂诱导";stack.Children.Add(cue);
            }
        }
        if(quick){
            stack.Children.Add(AtlasText(p.Match.Task+"  ·  "+p.Match.Tactic,13,Skin.Second));
        }else{
            var slots=V();
            for(int i=0;i<p.Match.Posts.Length;i++){
                var post=p.Match.Posts[i];string id=p.Line.Hands[i];
                string person=id==""?"待补":Meal.HorizonName(v,id);
                var job=AtlasText((i+1).ToString("00")+"   "+Meal.Title(post),13,id==""?Amber:Skin.Second);
                job.Width=108;
                var label=AtlasText(person,14,id==""?Amber:Skin.Light,true);
                if(id!=""&&v.Plan.Skills.TryGetValue(id,out var skill))
                    label.Text+="   /   "+Meal.Skill(person,skill.Slot);
                var row=Left(job,id==""?label:PickArt.With(PickArt.Face(person,32,v.Plan.Skills.GetValueOrDefault(id)?.Slot),label,7));
                row.Margin=M(0,0,0,3);
                row.Uid="备战 · 分工 "+i;
                slots.Children.Add(row);
            }
            stack.Children.Add(slots);
            stack.Children.Add(WrapText(p.Match.Task+"    "+p.Match.Tactic,13,Skin.Second,M(0,6,0,0)));
            if(lure==null&&Meal.TechCard(run,v,p) is {Length:>0} tactic){
                var point=WrapText(tactic,13,Skin.Accent,M(0,5,0,0));point.Uid="备战 · 技能对照";
                stack.Children.Add(point);
            }
            if(Meal.ExamplesFor(run,v,p) is {Length:>0} watch)
                stack.Children.Add(WrapText(watch,13,Skin.Accent,M(0,6,0,0)));
            if(Meal.Following(run,p) is {Length:>0} next)
                stack.Children.Add(WrapText(next,13,Skin.Light,M(0,6,0,0)));
            stack.Children.Add(WrapText("按所选技能分开站位试算。兼任、练度和实际射程需另核。",12,Skin.Dim,M(0,4,0,0)));
        }
        if(!quick&&p.Variants.Length is >0 and <=4){
            var choose=new WrapPanel{Margin=M(0,6,0,0)};
            foreach(string id in p.Variants){
                var s=Catalog.Stages.FirstOrDefault(z=>z.id==id);
                if(s==null)continue;
                var b=LunchButton(s.Label,()=>LunchSet(game,x=>x.Target=id),false,"备战 · 选 "+id);
                b.ToolTip="只把参谋目标设为 "+s.id+"，不改变结局进度。";b.IsEnabled=storyTrial==null;
                choose.Children.Add(b);
            }
            stack.Children.Add(choose);
        }
        if(!quick&&Meal.Read(run).Target!=""){
            var clear=LunchButton("恢复跟随当前关和结局",()=>LunchSet(game,x=>x.Target=""),false,"备战 · 恢复跟随");
            clear.Margin=M(0,7,0,0);clear.IsEnabled=storyTrial==null;
            stack.Children.Add(clear);
        }
        var tile=Boxed(stack,Skin.Tile,0,11,M(0,4,0,12));
        tile.BorderThickness=new Thickness(3,0,0,0);tile.BorderBrush=C(warning?Amber:Skin.Accent);
        return tile;
    }

    UIElement CounterTrace(Meal.Field field,SquadHorizon.Look look)
    {
        var note=field.Prep is {} p&&!run.Done&&!Meal.ChainLocked(run)&&!Meal.VerifyFirst(run)?Meal.CounterFrom(run,p,look,field):null;
        if(note==null)return Gap(0);
        var label=AtlasText(note,13,Skin.Accent,true);
        label.Uid="备战 · 路线机会";
        return Boxed(label,Skin.Tile,0,9,M(0,6,0,8));
    }
}
