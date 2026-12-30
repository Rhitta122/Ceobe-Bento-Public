namespace Tide;

// Advisory changes at a boundary do not apply to points already read on
// screen. A path only spends observed or explicitly entered points.
internal static class SamiEnvironment {
    internal static readonly string[] Teams={"分队待核","其他分队","科学主义分队"};
    internal static readonly string[] Third={"加成待核","未解锁","已解锁 +1"};
    static int Degree(Run r,int id){
        string key="rogue_3_chaos_"+id;
        return r.ActiveChaos.Contains(key+"_a")?2:r.ActiveChaos.Contains(key)?1:0;
    }
    internal static int Loss(Run r)=>Degree(r,8);
    internal static int Shop(Run r)=>Degree(r,5);
    // A single event at the current reading. Combining speculative future
    // events would mask changes caused by battles and cipher declarations.
    internal static string Collapse(Run r,int delta,string action){
        if(delta==0||r.Difficulty is <0 or >15||
            !int.TryParse(r.Balance("坍缩值"),out int n)||n is <0 or >999)return "";
        int next=Math.Max(0,n+delta);
        int oldLevel=IceData.Level(r.Difficulty,n),level=IceData.Level(r.Difficulty,next);
        string shift=level==oldLevel?$"仍为 {level} 级":$"{oldLevel} → {level} 级";
        return $"按当前坍缩单算，{action}后 {n} → {next}，{shift}。"+
            (level<oldLevel?"具体消退哪项范式不确定。":"");
    }
    // The three stages are separate. This is a shopping and reservation
    // hint, never an instruction to spend points or a source of new points.
    internal static string Rebuild(Run r,int? money,int? gold){
        bool Has(string s)=>r.Bag.Any(x=>!x.used&&x.name==s);
        string reserve=money switch{
            null=>"先核对抗干扰。",
            >=3=>$"过载要 3 点，付后余 {money-3} 点。",
            _=>$"过载还差 {3-money} 点。"+(r.MerchantGone?"行商已离开。":"进店先看设备，买到再算。")
        };
        var hope=DraftGuide.Hope(r);
        string Keep(int? n,int goal,string kind,string item,string risk){
            string amount=n==null?$"核对 {goal} {kind}":n>=goal?$"可留 {goal} {kind}":$"{kind}还差 {goal-n}";
            return amount+(Has(item)?"，也可交"+item:"")+"。强行通过会"+risk+"。";
        }
        return "若还没过重构，按三步核对。清污染 · "+reserve+"硬扛会降低生命和攻击。"+
            "修设施 · "+Keep(gold,50,"锭","树痕之盔","少带 4 人")+
            "供能 · "+Keep(hope,20,"希望","无垠赠礼","减 12 生命上限")+
            (Has("安玛的爱")?"安玛的爱可替代其中一步，交出后不能重复用。":"");
    }
    // This text is also used by the in-game hover window, where the route
    // planner may never have been opened. Show the gross fee, never assume a
    // refund, a lucky roll or that a path into a tree includes entering it.
    internal static string Directions(Board b,int i,RouteChanges? edits=null){
        if(i<0||i>=b.nodes.Count||b.template!="sami")return "";
        if(edits!=null&&edits.For(b)&&edits.Passed(i))return "已走过，试算时不再进入。";
        var origin=b.nodes[i];
        var parts=new List<string>();
        bool vertical=false,tree=origin.type==KeyNodes.Tree;
        foreach(var e in edits!=null&&edits.For(b)?edits.Lines():b.edges){
            if(e.Length!=2||!e.Contains(i))continue;
            int k=e[0]==i?e[1]:e[0];
            if(k<0||k>=b.nodes.Count||k==i)continue;
            var to=b.nodes[k];
            bool side=SamiLinks.IsVertical(b,e);
            string action=side?to.y<origin.y?"↑ 上行":"↓ 下行":to.x<origin.x?"← 来路":
                to.y<origin.y-.04?"↗ 右上":to.y>origin.y+.04?"↘ 右下":"→ 向右";
            parts.Add(action+"   "+to.type+(side?"   −1":""));
            vertical|=side;
            tree|=to.type==KeyNodes.Tree&&(side||to.x>origin.x);
        }
        if(vertical)parts.Add("纵移每段预留 1 点抗干扰。");
        if(tree)parts.Add("进迷境另付 1 点，只经过树篱不扣这笔。");
        return string.Join("\n",parts);
    }
    internal static string Travel(Run r,int floor,int cost){
        var lines=new List<string>();
        int x=Loss(r);
        if(cost>0&&x>0){
            string title=x==2?"趋同性缺失":"趋同性消耗";
            lines.Add($"{title} · 每次实际扣点时生命上限减 {x}。扣 {cost} 次理论上限合计减 {x*cost}，低生命时以画面为准。");
        }
        if(floor==8){
            lines.Add("迷境单看入口效果。离开后按原层重读，不能当作推进主层。");
        }else if(floor==7){
            lines.Add("永恒之尘不触发进层加坍缩和科学主义加点。");
        }else if(floor is >=1 and <=6){
            if(r.Difficulty==15&&floor<5)lines.Add("N15 进主层的坍缩增量逐层多 1，迷境不计。");
            if(floor==1&&r.SamiTeam==2)lines.Add("科学主义首层重设为 0，资源以进图后为准。");
            bool science=r.SamiTeam==2;
            bool goesFourth=r.Bag.Any(b=>!b.used&&b.name=="维度流质")&&floor>=5;
            if(goesFourth){
                lines.Add("下一站若是永恒之尘，科学主义不会加点。重构第一阶段可花 3 点，或核对其他选项。");
            }else if(floor<5){
                int next=floor+1;
                bool penalty=(next is 3 or 5)&&r.Difficulty>=12;
                var effects=new List<string>();
                if(penalty)effects.Add("N12 起 −1");
                if(next==3&&r.ThirdBonus!=1)effects.Add(r.ThirdBonus==2?"已记强化 +1":"强化解锁后 +1");
                if(science)effects.Add("科学主义 +2");
                else if(r.SamiTeam==0&&penalty)effects.Add("若为科学主义 +2");
                if(effects.Count!=0)lines.Add("进 "+next+" 层 · "+string.Join("，",effects)+"。以新图为准。");
                if(science&&penalty&&!r.Bag.Any(b=>!b.used&&b.name=="琥珀伤痕"))
                    lines.Add("接近 6 点时回补可能溢出，别按净增量预留下一层的纵移。");
            }else if(floor==5&&science){
                lines.Add("走六层时科学主义 +2，等进图确认到账。");
            }
        }
        return string.Join("",lines);
    }
}
