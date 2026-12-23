using static Tide.V2;
namespace Tide;

// These cards are read-only release notes. Neither the evidence nor the
// displayed comparisons feed local predictions, journals or player stats.
internal static class TopicReview
{
    // The comparison ranks a masked member of a published team among members
    // of the same class. It cannot establish who was offered, chosen or won.
    internal static Line[] Current(string topic)=>topic switch{
        "blackflow"=>new[]{
            new Line("本层行动力","127 关    /    81 张底图","16 种加工品逐项核对范围、目标和余次。随机落点不按定向移动算。行动力待核时先确认余额，出口标记仍可能是未知事件。"),
            new Line("加工品路线","164 个构型    /    922 道可比题","留出 984 道模拟题，62 道穷举超限。默认搜索与完整对照的目标值一致次数从 885 提高到 916。结论只适用于已设的收益口径。"),
            new Line("三至五层复核","6 张留出图    /    81 道可比题","真实尺寸的底图上模拟资源和加工品。120 题中 39 题穷举超限，其余从 73 提高到 80 道吻合。二层保留原策略。不能据此推算隐藏节点或胜率。"),
            new Line("同职业对照","21 份阵容    /    43 题","被遮去的成员排进前三的次数从 32 到 35，但分值与实际命中的一致性变差，保留原有抓位依据。")
        },
        "sui"=>new[]{
            new Line("界园出战","178 关    /    130 张底图","根据当前区域和秉烛情况判断谁能出战。外层纵移看票券，进入岁兽残识后另核通路和烛火。"),
            new Line("换烛和回血","5,760 组换烛试算","有预留时按可动用的锭和票券核对。生命付费须留命，故肆重复用锭换烛的净收益另算。选结局前仍看总额与实际价格。"),
            new Line("同职业对照","19 份阵容    /    60 题","被遮去的成员排进前三的次数从 46 降至 44。抓位先看实际券价、当前希望与本战缺口，未引入该排序。")
        },
        "sarkaz"=>new[]{
            new Line("关卡与席位","126 关    /    77 张底图","按本关出战限制分配技能。报名单时保留候补，再结合构想、思维负荷和目标结局核对路线。"),
            new Line("先行一步","沿途和目标关分开核对","已暂离者不能再次派出。每次试派一人，按当前技能看候补能否接替。归队才有的回报不垫付。"),
            new Line("同职业对照","56 份阵容    /    182 题","被遮去的成员排进前三的次数从 120 到 121。仅在同职业六星、补位收益和价格相同等条件下辅助排序。")
        },
        "sami"=>new[]{
            new Line("关卡与分支","99 关    /    63 张底图","保留哨兵开局和第二波分流。黄沙补给机与双盾卫、禁区两种盾卫排列只能试认，尚缺目标关卡的直接正例。冲突时以手选为准。"),
            new Line("商店试算","1,080 笔模拟报价","核对锭与希望预留、免锭和翻倍希望。先行一步可拿路网或派人，不能同时预支两项。纵移和进树篱分别扣点。"),
            new Line("同职业对照","67 份阵容    /    237 题","被遮去的成员排进前三的次数从 172 到 178。仅在同职业六星、补位收益和价格相同等条件下辅助排序。")
        },
        _=>Array.Empty<Line>()
    };
    internal sealed record Line(string Title,string Figure,string Detail){
        internal bool Valid=>Title is {Length:>0 and <=32}&&Figure is {Length:>0 and <=44}&&Detail is {Length:>0 and <=240};
    }
    internal sealed record Sheet(int Edition,string Id,bool Final,string Scope,string Action,string Proof,Line[] Evidence){
        internal bool Valid(string id)=>Edition==11&&id==Id&&ExpeditionSkin.Keys.Contains(id)
           &&Scope is {Length:>0 and <=210}&&Action is {Length:>0 and <=160}
           &&Proof is {Length:64}&&Proof.All(Uri.IsHexDigit)&&Evidence is {Length:>0 and <=12}&&Evidence.All(x=>x?.Valid==true);
    }
    internal static Sheet? Read(string topic){
        if(!ExpeditionSkin.Keys.Contains(topic))return null;
        try{
            var page=Catalog.Read<Sheet>(Path.Combine("data",topic,"validation11.json"));
            return page!=null&&page.Valid(topic)?page:null;
        }catch(Exception e)when(e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException){return null;}
    }
}
public sealed partial class Shell
{
    StackPanel ReviewSettings(){
        var s=TopicReview.Read(Skin.Id);
        if(s==null)return V(WrapText("未读到本主题的核验记录，当前无法列出数据。",14,Sub));
        var stack=V(Pair(T(Skin.Name,21,Ink,true),T("v0.35.1    /    本局参谋",13,Skin.Accent,true)),
            WrapText("以本局可用队伍、当前资源和券面为准。攻略阵容按作者隔离后遮去一人做对照，无法据此推算实际抓位或胜率。",14,Sub,M(0,7,5)));
        void Line(TopicReview.Line line){
            var headline=Pair(T(line.Title,15,Ink,true),T(line.Figure,14,Skin.Accent,true));
            var block=V(headline,WrapText(line.Detail,13,Sub,M(0,6,14,1)));
            stack.Children.Add(Rule(11));stack.Children.Add(MarginOf(block,M(0,2,8)));
        }
        foreach(var line in TopicReview.Current(Skin.Id))Line(line);
        stack.Children.Add(Rule(15));
        stack.Children.Add(T(s.Final?"v0.11.1    /    前版核验":"v0.11.1    /    开发记录",14,Skin.Accent,true));
        stack.Children.Add(WrapText(s.Scope,14,Sub,M(0,7,5)));
        stack.Children.Add(MarginOf(Boxed(WrapText(s.Action,14,Skin.Light),Skin.Tile,0,12),M(0,13,4,2)));
        foreach(var line in s.Evidence)Line(line);
        stack.Children.Add(Rule(13));
        stack.Children.Add(WrapText("以上为公开样本和离线检查，不计入个人记录。",12,Muted,M(0,0,6,12)));
        return stack;
    }
}
