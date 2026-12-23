using System.Text.RegularExpressions;

namespace Tide;

// lockedCoverDesc has conditions on availability. description describes
// effects. A requirement alone never debits the route or a player's journal.
internal static class SamiEvents {
    internal record Advice(string Detail,bool Short);
    internal static bool UsesSignal(IceData.EventInfo e)=>e.choices.Any(c=>c.minimum>0||
        c.desc.Contains("抗干扰指数"));
    internal static Advice Explain(Run r,IceData.EventInfo e,IceData.Choice c,int? reading){
        if(reading is <0 or >99)reading=null;
        bool shortfall=false;
        var lines=new List<string>();
        if(c.gate is {Length:>0} g){
            if(c.minimum>0){
                int min=c.minimum;
                bool extra=g.Contains("且");
                string also=extra?"，另"+g.Split('且')[0]:"";
                shortfall=reading is int n&&n<min;
                string status=reading is null?"点数待核":shortfall?$"差 {min-reading} 点":"点数够";
                lines.Add($"至少 {min} 点抗干扰 · {status}"+also+"。");
            }else if(g.StartsWith("需要"))lines.Add(g+"。");
        }
        bool Has(string key)=>r.Bag.Any(x=>!x.used&&x.name==key);
        var inc=Regex.Match(c.desc,@"(?:提升|获得)(\d+)抗干扰指数");
        var drop=Regex.Match(c.desc,@"消耗(\d+)抗干扰指数");
        if(inc.Success||drop.Success){
            if(reading is int before){
                int n=int.Parse((inc.Success?inc:drop).Groups[1].Value);
                bool amber=Has("琥珀伤痕");
                int after=inc.Success?new SamiPassage(before,false,SamiCredit.None,false).Collected(n,amber):before-n;
                if(after<0){
                    shortfall=true;lines.Add("点数不足，无法支付。");
                }else if(after==before)lines.Add("按已记藏品试算，当前点数已满。");
                else{
                    lines.Add($"若生效，{before} → {after} 点 · "+SamiRoute.View(after)+"。");
                    if(after<before&&SamiEnvironment.Loss(r)>0)
                        lines.Add("记得核对趋同性范式的生命上限损失。");
                }
            }
        }
        var chaos=Regex.Match(c.desc,@"(提升|降低)(\d+)坍缩值");
        if(chaos.Success){
            int n=int.Parse(chaos.Groups[2].Value)*(chaos.Groups[1].Value=="提升"?1:-1);
            lines.Add(SamiEnvironment.Collapse(r,n,"选择"));
        }
        if(c.desc.Contains("一组特别的密文板")){
            if(Has("树痕之盔"))lines.Add("已经有树痕之盔，核对是否仍需这条线。");
            else if(Has("伤痕")&&Has("空无"))lines.Add("两块板都已记下，先核对能否直接宣告。");
            else lines.Add("二结局找伤痕与空无，宣告后找木裂前兆。");
        }
        if(e.name=="木裂前兆"&&c.name=="搜索营地")lines.Add("二结局在这里拿树痕之盔。");
        if(e.name=="探寻前路"){
            if(c.name=="征求凛视的意见")lines.Add("三结局取路网，下一层看底路紧急作战和悲观者囚笼。");
            if(c.name=="派遣科考队员")lines.Add("先看下一场。不要派走唯一能守线或治疗的人。");
        }
        if(e.name=="悲观者囚笼"&&c.name=="捧起祭坛上的花"){
            lines.Add("三结局拿无垠赠礼，坍缩值 +3。");
            lines.Add(SamiEnvironment.Collapse(r,3,"取赠礼"));
        }
        return new(string.Join(" ",lines.Where(x=>!string.IsNullOrEmpty(x))),shortfall);
    }
    internal static void Check(Action<bool,string> ok){
        var es=IceData.Info.events;
        var gates=es.SelectMany(e=>e.choices.Where(c=>c.minimum>0).Select(c=>(e,c))).ToArray();
        var r=new Run{Difficulty=15};r.HudStats["坍缩值"]="14";
        var snap=JsonSerializer.Serialize(r);
        ok(gates.Length==14&&gates.All(x=>x.c.gate!.EndsWith("大于"+(x.c.minimum-1))&&
            Explain(r,x.e,x.c,x.c.minimum-1).Short&&!Explain(r,x.e,x.c,x.c.minimum).Short&&
            Explain(r,x.e,x.c,null).Detail.Contains("待核")),
            "14 个勘察门槛逐个核对，严格大于，不把门槛当费用。未核时不判定可选");
        Advice Test(string name,string choice,int value){
            var e=es.Single(z=>z.name==name);
            return Explain(r,e,e.choices.Single(c=>c.name==choice),value);
        }
        ok(!Test("鲍勃杂货店","选择他脚边的货品",3).Short&&
            Test("鲍勃杂货店","选择仓库深处的货品",3).Short&&
            Test("野外生存专家","重金酬谢",3).Detail.Contains("4源石锭")&&
            Test("随行人员","偷听他们聊天",2).Detail.Contains("3目标生命"),
            "保留锭和生命条件，3 点到鲍勃杂货店仍够不到仓库深处");
        ok(Test("疗愈仪式","谨慎尝试",0).Short&&
            Test("疗愈仪式","谨慎尝试",3).Detail.Contains("3 → 2")&&
            Test("负伤的主树","凝视族树",5).Detail.Contains("5 → 6")&&
            Test("安玛塔卢","寻求“树痕”的踪迹",4).Detail.Contains("14 → 18")&&
            Test("悲观者囚笼","捧起祭坛上的花",4).Detail.Contains("14 → 17")&&
            JsonSerializer.Serialize(r)==snap,"事件费用、补点上限、二三结局坍缩代价单独试算，未改本局");
    }
}

