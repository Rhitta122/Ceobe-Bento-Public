// SPDX-License-Identifier: AGPL-3.0-only
using Meal=Tide.LunchCoach;
namespace Tide;

public sealed partial class Shell
{
    // The budget exists only while this one view exists. Opening the trial
    // never edits the roster, hand, run, or journal. All controls work by tap.
    UIElement CallPanel(Meal.CallUnit spec)
    {
        string key="落地 · "+spec.Owner+" · ";
        var row=V();
        var tool=V();
        var tip=WrapText(spec.Summary,13,Skin.Second,M(0,5,0,4));tip.Uid=key+"基础";
        int? money=null,places=null,tokenPrice=null,ownerPrice=null;
        bool? deployed=null,free=null;
        Meal.TowerMastery? mastery=null;
        var pad=new TallyPad(this,key);pad.Repaint=Show;
        void Show(){
            tool.Children.Clear();
            var line=new WrapPanel();
            void Add(string text,bool active,Action choose){
                line.Children.Add(LunchButton(text,()=>{pad.Close();choose();Show();},active,key+text));
            }
            Add("本人在场",deployed==true,()=>deployed=true);
            Add("连本人一起下",deployed==false,()=>deployed=false);
            tool.Children.Add(line);
            var current=spec.AtMastery(mastery);
            tip.Text=current.Summary;
            if(spec.CheckTower){
                tool.Children.Add(WrapText(spec.SlotUnknown?
                    "战斗精通Ⅰ按到过的界园层数生效。第 1 层起减 9 费，精二提升Ⅱ到第 4 层才免位。":
                    "界园战斗精通Ⅰ从第 1 层起减 9 费。只算电弧的召唤物。",12,Skin.Second,M(0,3)));
                line=new WrapPanel();
                void Option(string caption,Meal.TowerMastery state)=>
                    Add(caption,mastery==state,()=>mastery=mastery==state?null:state);
                Option("未生效",Meal.TowerMastery.Inactive);
                Option("减 9 费",Meal.TowerMastery.Discount);
                if(spec.SlotUnknown)Option("减费且免位",Meal.TowerMastery.FreeSlot);
                tool.Children.Add(line);
            }
            if(spec.CheckRig){
                line=new WrapPanel();
                Add("装置占 1 位",free==false,()=>free=false);
                Add("已核免位",free==true,()=>free=true);
                tool.Children.Add(line);
            }
            if(spec.CheckCamera){
                line=new WrapPanel();
                Add("模组首车免位",free==true,()=>free=true);
                Add("追加或无模组",free==false,()=>free=false);
                tool.Children.Add(line);
            }
            var fields=new List<(string,int?,int,string,Action<int?>)>{
                ("可用费用",money,3,"待核",x=>money=x),
                ("剩余部署位",places,2,"待核",x=>places=x),
                (spec.Token+"实价",tokenPrice,3,current.ConfirmPrice?"待核":"估 "+current.Estimate,x=>tokenPrice=x)
            };
            if(deployed==false)fields.Add((spec.Owner+"实价",ownerPrice,3,spec.CheckOwner?"待核":"估 "+spec.OwnerCost,x=>ownerPrice=x));
            if(deployed==false&&ownerPrice==null&&spec.OwnerChange!="")
                tool.Children.Add(WrapText(spec.Owner+"首放  "+spec.OwnerChange,13,Skin.Second,M(0,3)));
            tool.Children.Add(pad.Fields(fields.ToArray()));
            var budget=deployed.HasValue?current.Test(money,places,deployed.Value,tokenPrice,ownerPrice,free):null;
            string summary=budget?.Detail??(deployed==null?"先选"+spec.Owner+"是否在场。":
                current.SlotUnknown?"请核对战斗精通Ⅰ是否减费、免位。":
                current.CheckTower&&tokenPrice==null?"请选择精通效果，或直接填召唤物实价。":
                spec.CheckRig&&free==null?"请按场上效果核对装置是否占部署位。":
                spec.CheckCamera&&free==null?"请确认首车是否免位。":
                money==null||places==null?"读右下角，填可用费用和剩余部署位。":
                deployed==false&&spec.CheckOwner&&ownerPrice==null?"还缺"+spec.Owner+"的实价。":"还缺"+spec.Token+"的实价。");
            var report=WrapText(summary,14,budget==null?Skin.Light:budget.Fits?Skin.Accent:Amber,M(0,4,0,3));
            report.Uid=key+"结果";tool.Children.Add(report);
            string caution=spec.Token=="结构性原理"?"先确认机械师在场、装置就绪和近战空格。挡 3 不能单接要求挡 4 的敌人。":
                spec.Owner=="酒神"?"猫仍需可用近战格。确认技能、冷却和通路，酒神退场会收猫。":
                "再核数量上限、冷却和"+spec.Tile+"。不把协同攻击当作独立部署。";
            tool.Children.Add(WrapText(caution+" 实价含所有加减费，覆盖估价。两笔之间不预支回费。",12,Skin.Dim,M(0,2)));
        }
        var toggle=LunchButton("试算落地",()=>{},false,key+"展开");
        toggle.Click+=(_,_)=>{
            bool open=tool.Children.Count==0;
            if(open)Show();else {tool.Children.Clear();money=places=ownerPrice=tokenPrice=null;deployed=free=null;mastery=null;tip.Text=spec.Summary;pad.Close();}
            toggle.Content=open?"收起试算":"试算落地";
        };
        row.Children.Add(tip);row.Children.Add(toggle);row.Children.Add(tool);
        return row;
    }
}
