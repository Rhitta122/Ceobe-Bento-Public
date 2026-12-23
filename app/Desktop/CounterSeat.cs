// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
namespace Tide;

public sealed partial class Shell
{
    UIElement SeatPicker(Meal.Field f,Meal.Slate slate,Meal.Quote q,HopeBudget.Aim aim,Meal.SeatBid? featured=null)
    {
        string id="满编 · "+q.Name+" · ";
        var body=V();
        var inner=V();
        Meal.SeatTable? pick=null;
        string selected="";
        void Render(){
            inner.Children.Clear();
            if(pick==null)return;
            void Label(string key,string text,string color){
                var line=WrapText(text,13,color,M(0,3));line.Uid=id+key;inner.Children.Add(line);
            }
            Label("预算",pick.Caption,Skin.Second);
            if(pick.Rows.Length==0)return;
            var keys=new WrapPanel();
            foreach(var option in pick.Rows){
                string label=option.Opens?(option.CheckStart?"核开局  ":option.VerifyLoss?"先核  ":"可试  "):"保留  ";
                keys.Children.Add(LunchButton(label+option.Out,()=>{
                    selected=option.Out;Render();
                },selected==option.Out,id+option.Out));
            }
            inner.Children.Add(keys);
            if(pick.Rows.FirstOrDefault(x=>x.Out==selected) is {} seat){
                string who=q.Name+(seat.Slot>0?" · "+Meal.Skill(q.Name,seat.Slot):"");
                string left=seat.Out+(seat.Old>0?" "+seat.Old+" 技":"");
                Label("分工","试换下 "+left+"，换入 "+who+"。"+seat.Reason,seat.Opens?Skin.Accent:Amber);
                if(seat.Opens&&f.Prep is {} plan&&seat.Hands.Length==plan.Match.Posts.Length){
                    string Duty(int i){
                        string who=seat.Hands[i];
                        return Meal.Title(plan.Match.Posts[i])+" "+(who.Length==0?"缺人":who==q.Result.Bid.Member.Id?q.Name:Meal.HorizonName(f,who));
                    }
                    Label("换后","试换后   /   "+string.Join("    ",Enumerable.Range(0,seat.Hands.Length).Select(Duty)),Skin.Light);
                }
                if(seat.Note!="")Label("代价",seat.Note,Skin.Second);
                if(seat.Opens&&seat.Start!=null)inner.Children.Add(OpeningPanel(seat.Start,id));
            }
            else if((featured?.Move??pick.Rows.FirstOrDefault(x=>x.Opens&&x.CheckStart&&!x.HasInvestment)) is {CheckStart:true,HasInvestment:false,Start:{} start} risk){
                var costs=start.Compare().Where(pair=>pair.Review).Select(pair=>pair.Change).ToArray();
                Label("分工",costs.Length==0?"换下"+risk.Out+"前先核实动态牌价。点名字看开局。":
                    "换下"+risk.Out+"会吃紧。"+start.Basis+"   "+string.Join("    ",costs)+"。点名字核对手牌。",Amber);
            }
            else Label("分工",pick.Rows.Any(x=>x.Opens)?"先核开局和原有投入。点选干员看换位代价。":
                "暂时保留原阵容。点选干员查看原因。",Skin.Second);
            Label("边界","试换不动编队和希望。核对实际伤害、地块与换人限制，可在藏品页标记要保留的主力。",Skin.Dim);
        }
        void Draw(){
            body.Children.Clear();
            body.Children.Add(LunchButton(pick==null?(featured==null?"满编 · 试换一人":"看"+q.Name+"可换谁"):"收起满编试算",()=>{
                pick=pick==null?(featured?.Data??Meal.Exchange(run,f,slate,q,aim)):null;
                selected=pick==null?"":
                    featured!=null?(featured.Move.VerifyLoss?"":featured.Move.Out):
                    pick.Rows.FirstOrDefault(c=>c.Opens&&!c.VerifyLoss)?.Out??"";
                Draw();
            },pick!=null,id+"展开"));
            if(pick!=null){Render();body.Children.Add(inner);}
        }
        Draw();return body;
    }
}
