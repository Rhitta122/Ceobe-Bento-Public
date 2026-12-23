// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell
{
    // Entirely local to the current comparison. Repricing, replacing the
    // ticket or changing the field disposes both the selection and its clock.
    UIElement? RelayWindow(Meal.Field field,Meal.Slate draw,Meal.EntryCosts held,
                           Meal.SeatVerdict? menu,HopeBudget.Aim aim)
    {
        if(Meal.VerifyFirst(run)||Meal.ChainLocked(run)||draw.Options.Length==0||field.TeamOnly)return null;
        var usable=new List<(string Key,string Label,Meal.ReturnCard Clock,bool Budget)>();
        foreach(var q in draw.Options){
            if(!q.Fits||!q.Result.Bid.Eligible||!q.Result.Bid.CanField||q.Result.Status is Actionability.Invalid or Actionability.OffTeam)continue;
            int? slot=menu?.For(q)?.Move.Slot??q.Result.Slot;
            if(Meal.ReturnFor(held,q.Name,slot,q.Grade) is {} card){
                string fee=!q.Quoted||q.Price==null?"核价":q.Price+" 希望";
                bool budget=q.Quoted&&q.Price!=null&&q.Result.Left>=0&&aim.Valid&&aim.Here==null&&
                    (q.Price==0||q.Result.Left>=aim.Floor(Math.Clamp(Meal.Read(run).ReserveHope,0,999)));
                if(q.Quoted&&q.Price!=null){
                    int? left=q.Result.Left;
                    if(left==null)fee+=" · 核余额";
                    else if(left<0)fee+=" · 不足";
                    else if(!aim.Valid||aim.Here!=null)fee+=" · 另核目标";
                    else if(q.Price>0&&left<aim.Floor(Math.Clamp(Meal.Read(run).ReserveHope,0,999)))fee+=" · 会动预留";
                }
                string label=q.Name+(slot>0?" "+slot+" 技":"")+"   /   "+fee;
                usable.Add((q.Name,label,card,budget));
            }
        }
        if(usable.Count==0)return null;
        int requested=usable.Count;
        foreach(var pair in field.Plan.Skills){
            if(field.Prep?.Excluded.Contains(pair.Key)==true)continue;
            string who=Meal.HorizonName(field,pair.Key);
            if(usable.Any(u=>u.Key==who))continue;
            if(Meal.ReturnFor(held,who,pair.Value.Slot,BG.Rank(run,who)) is {} card)
                usable.Add(("原阵 "+who,"拟编 · "+who+(pair.Value.Slot>0?" "+pair.Value.Slot+" 技":""),card,true));
        }
        var panel=V();int seconds=20;bool open=false,adjust=false;
        string? stage=Meal.RelayStage(field);
        bool debate=Catalog.Sami,marshal=Meal.Marshal(stage);
        string caveat=Meal.ClockCaveat(stage,held);
        var header=V();panel.Children.Add(header);
        var details=V();panel.Children.Add(details);
        void Show(){
            details.Children.Clear();header.Children.Clear();
            var toggle=LunchButton(open?"收起换线试算":"撤退后，谁能赶回来？",()=>{open=!open;Show();},false,"换线 · 展开");
            var tag=AtlasText("本券 "+requested+" 人",12,Skin.Second);
            header.Children.Add(Pair(toggle,tag));
            if(!open)return;
            var line=WrapText("假设撤退后，下一波还有 "+seconds+" 秒",14,Skin.Accent,M(0,7,0,2));
            line.Uid="换线 · 间隔";details.Children.Add(line);
            var steps=new WrapPanel();
            void Step(string text,int amount){
                var click=LunchButton(text,()=>{seconds=Math.Clamp(amount,1,120);Show();},text.EndsWith("秒")&&seconds==amount,"换线 · "+text);
                click.Margin=M(0,2,4,2);steps.Children.Add(click);
            }
            Step("−1",seconds-1);
            foreach(int t in new[]{15,20,25,35,40,60})Step(t+"秒",t);
            Step("+1",seconds+1);
            details.Children.Add(steps);
            if(caveat.Length!=0){
                var hazard=WrapText(caveat+(caveat.Contains("停表")?"填能正常读秒的时间，扣去停表。":""),13,Amber,M(0,6,0,2));
                hazard.Uid="换线 · 条件";details.Children.Add(hazard);
            }
            bool blocked=caveat.Length!=0&&!(stage=="ro4_b_6"&&adjust);
            if(debate||marshal){
                string option=debate?"本格「辩论」−30%":"圣卫在场 · 手撤 ×2";
                var state=LunchButton((adjust?"已选 · ":"试算 · ")+option,()=>{adjust=!adjust;Show();},
                    adjust,"换线 · 条件试算");
                state.Margin=M(0,5,0,1);details.Children.Add(state);
                if(adjust)details.Children.Add(WrapText(debate?"只算已核准的这场密文效果。":"只算在场时手动撤退。被击倒不套用。",12,Skin.Second,M(0,1,0,2)));
            }
            string plan=adjust?Meal.CheckReturn(run,field,draw,held,menu,aim,seconds,debate,marshal)
                              :Meal.BeforeWave(run,field,draw,held,menu,aim,seconds);
            if(plan.Length>0){
                var take=WrapText(plan,14,blocked?Amber:Skin.Accent,M(0,5,0,2));
                take.Uid="换线 · 首看";details.Children.Add(take);
            }
            var help=WrapText("单项估算，潜能、模组和队伍修正未计。余量不足一秒先核底栏，另看费用和落点。",12,Skin.Second,M(0,5,0,5));
            details.Children.Add(help);
            foreach(var (key,title,raw,budget) in usable){
                var clock=!adjust?raw:raw.Single(debate?"本格辩论":"手撤",debate?0.7m:2m);
                string balance=(blocked&&clock.Mobile?"正常计时才成立 · ":"")+clock.Check(seconds);
                bool fits=!blocked&&budget&&clock.Room(seconds);
                var h=WrapText(title+"   ·   "+balance,13,fits?Skin.Accent:Amber,M(0,3,0,2));
                h.Uid="换线 · "+key;details.Children.Add(h);
                var m=WrapText(clock.Timing+"。"+clock.Note,12,Skin.Light,M(0,0,0,6));
                m.Uid="换线 · 提醒 "+key;details.Children.Add(m);
            }
        }
        Show();
        return Boxed(panel,Skin.Tile,0,10,M(0,2,0,9));
    }
}
