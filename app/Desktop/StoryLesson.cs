using SL=Tide.StoryLibrary;
using static Tide.V2;
namespace Tide;

internal sealed class StoryHorizon:FrameworkElement
{
    internal StoryHorizon(){IsHitTestVisible=false;ClipToBounds=true;}
    protected override void OnRender(DrawingContext g){
        double w=ActualWidth,h=ActualHeight;
        if(w<=0||h<=0)return;
        StoryChart.Silhouette(g,w,h);
        var glass=new LinearGradientBrush(C("#FC171721").Color,C("#51231B24").Color,10);
        glass.GradientStops.Add(new(C("#C6211E29").Color,.54));
        g.DrawRectangle(glass,null,new(0,0,w,h));
        var tint=C("#55FFC682");
        var orbit=new Point(w*.86,h*.22);
        var size=Math.Min(w*.12,h*.19);
        for(int i=0;i<3;i++)
            g.DrawEllipse(null,new Pen(i==0?tint:C("#22FBD29F"),1),orbit,size+i*7,size+i*7);
        for(int i=0;i<12;i++){
            Vector dir=new(Math.Cos(i*Math.PI/6),Math.Sin(i*Math.PI/6));
            g.DrawLine(new(tint,1),orbit+dir*(size-4),orbit+dir*(size+(i%3==0?24:9)));
        }
        var ray=new Pen(C("#6CE8BC8A"),1);
        foreach(double angle in new[]{0d,Math.PI*.5}){
            Vector p=new(Math.Cos(angle),Math.Sin(angle));
            Vector q=new(-p.Y,p.X);
            foreach(int sign in new[]{-1,1}){
                var end=orbit+p*(sign*size*(angle==0?.39:.7));
                g.DrawLine(ray,orbit+q*4,end);
                g.DrawLine(ray,orbit-q*4,end);
            }
        }
        g.DrawEllipse(C(Amber),null,orbit,2,2);
    }
}

public sealed partial class Shell
{
    int storyLesson;
    // Each example is indexed to an observed change and its original clip.
    // Switching lessons leaves the player's current run and settings alone.
    static readonly (string Key,double Sec,string Title,string Why)[] Lessons={
        ("replays09-23",3228.5,"纵移进店，6 缕为什么剩 4","小唯点刺成锭分队。先付 3 缕开路，进店后回 1。先看能否付清，不能拿进店的回补垫开路费。"),
        ("replays09-23",9678.5,"从阻滞向上走两步","小唯 67/44 时还有 10 缕。先上移进失与得，61/44 已解除阻滞。再上移进兴致盎然，剩 4 缕，仔细翻找另花 2 希望。"),
        ("replays09-22",4123,"得偿刷出来，交易再付一次","维云斯用 1 缕把先行一步改成得偿。巴别塔雇员两次出现确认框，余额都还是 6。选定后实付 3，余 3 缕。"),
        ("replays09-22",5167.5,"留到最后 3 缕再下移","进飞越大水坑前负荷 34，临界点 32。开路后刚好花光构想，转为清晰。要是再付费刷新一次，纵移就差 1 缕。"),
        ("replays09-21",7930.5,"行商改得偿，先解除阻滞","E某人QAQ 刷完仍是 75/42。再添一位分担，临界点升到 59，才进格选交易。另花 3 缕，下一张图余 4 缕。"),
        ("replays09-21",7947.5,"还剩 4 缕，先花 1 缕刷新","下方不期而遇改成得偿所愿。花完只剩 3 缕。若还计划全拿，先看开路要不要另付构想。"),
        ("replays09-20",10675,"三次确认框，只付一次纵移","伊颜轩反复查看紧急建制。每次都显示持有 6 缕。开路后余 3，负荷正好降到 48，清晰进场。"),
        ("replays09-18",5206.5,"刷出好节点，未必还能过去","萧然 Q 把下格改成紧急争议频发，剩下 2 缕，纵移要 3。随后用爆破、舍弃晨间朝阳，改走右侧去伪存真。"),
        ("replays09-19",1749.5,"先行一步，派谁暂离","金乌把普通改成先行一步，派出暗索。把她从当下的出战名单去掉，归队后再安排。"),
        ("replays09-19",1769,"先付入章费，再等暗索回来","进断章后，暗索归队弹窗列出 2 希望、1 构想和 5 源石锭。构想从 2 到 3，负荷也从 17 回到 20。"),
        ("replays09-19",7298.5,"换到得偿，仍差一点","商店改得偿所愿后，20 仍超过阻滞点 19。换分担人让临界点升到 27，余下的构想还能用在别处。"),
        ("replays09-20",7925.5,"纵移到失与得，刚好能走","付 3 缕，负荷从 75 减到 66。临界点是 44，正好等于它的 1.5 倍，仍混乱，已经能走。"),
        ("replays09-16",4454.5,"上移到失与得，刚好清晰","从行商向上，交 3 缕降 9。负荷恰好等于临界点，随后交出强化敌人的霸迩萨狂言，换来疗养特供卡。"),
        ("replays09-16",4572,"免费刷出商店后，改走右边","上方的安全角落免费改成商店，仍需 3 缕开路。这次他另花 1 缕把右侧普通改成紧急争议频发，直接往右。"),
        ("replays09-17",5502.5,"走到思维边界先交 3 缕","紧急假想对冲后向下开路，抵达时还剩 4 缕。接下来是否进断章，要另作决定。"),
        ("replays09-17",5505,"进断章再交 2 缕","这次出发前共有 7 缕，两笔合计 5 缕。交完后剩 2 缕，到断章读数又变成 39/44，继续走之前先读图。"),
        ("replays09-17",9006.5,"加深印象也要留开路费","蓝图分队先退回查看角落，花 2 缕加深印象。此时还没上移。"),
        ("replays09-17",9007.25,"进角落时另交 3 缕","加深后再开路，合计少 5 缕，抵达时仍混乱。角落的收益要等选项出现再算。"),
        ("replays09-15",1778,"先换分担人，再花 3 缕上行","机动队前每缕减 2。罗比菈塔换寻澜，临界点从 20 到 23。抵达时 21/23 清晰，战后读数又到 24/23。"),
        ("replays09-15",2014,"能留在场下分担吗","工业把负荷降至 25，迷迭香接替逻各斯后仍清晰。劳作的清晨带了逻各斯，迷迭香没出战。分担本身不限制出战。"),
        ("replays09-15",8685,"从阻滞退到刚好能走","把不期而遇刷成失与得，负荷回到 66，正好是临界点 44 的 1.5 倍。能走，仍会混乱。"),
        ("replays09-15",8713,"拿沉眠同胞换两件","上格得偿刷成紧急后，他仍进失与得。交出沉眠同胞，藏品从 54 到 53，再拿两件到 55。另留 3 缕下移。"),
        ("replays09-9",5663,"下移到兴致盎然","先付 3 缕，负荷降到临界点以内。节点里的源石锭选项另算。"),
        ("cup09-2",1421,"用驱城解阻滞","48 正好是 32 的 1.5 倍，已经能走。此时仍处于混乱。"),
        ("replays09-9",2021,"把安全的角落刷成失与得","付 1 缕后恢复清晰。再选莲瓣会清空源石锭，先核对购物计划。"),
        ("replays09-4",179.5,"进核心节点后再次阻滞","去伪存真额外给 1 缕，负荷回到 69。解读后再核对产物和新余额。"),
        ("replays09-13",1214,"纵移去先行一步","希望从 2 到 3。派出逻各斯后，下一战只剩 6 人，记得把他标为派遣中。"),
        ("replays09-12",3013.5,"到狭路又被卡住","51 刚好能进。战争诗歌给 1 缕，负荷升至 53。此时还能选花瓣，另付 2 缕转轻舟。"),
        ("replays09-13",5803,"阻滞下仍可打石心双子","66 时能走。抵达后加 1 缕变 69，仍可处理本格。开路时不能预支这 1 缕。"),
        ("replays09-13",5910,"点刺进店返 1 缕","70 是临界点 47 对应的阻滞点。进店后回到 73，继续出发前要再算一次负荷。"),
        ("replays09-14",311,"免费刷新和开路分开计","上格不期而遇免费刷新成行商，构想没变。若想上去，纵移仍标 3 缕。"),
        ("replays09-14",313.25,"两秒后换刷右边的行商","这次花 1 缕，右侧改为紧急坏邻居。上方商人还在，画面上的 3 缕是另一条路的费用。"),
        ("replays09-14",5836,"免费刷新后还是行商","格子没换类型，但能看到成功提示。进入商店时才加 1 缕，构想从 4 到 5，负荷升至 35。"),
        ("replays09-13",4215,"刷新弹窗也可能没成交","余额为零时仍弹出消耗提示。没见到刷新成功，不扣构想，也不把原格当成新结果。")
    };
    UIElement StoryLesson(bool game){
        int i=storyLesson%Lessons.Length;var spec=Lessons[i];
        var v=SL.Films.Value.videos.FirstOrDefault(z=>z.key==spec.Key);
        var d=v?.decisions.FirstOrDefault(z=>z.t==spec.Sec);
        if(v==null||d==null)return Gap(0);
        Mind Read(double[] a)=>new((int)a[1],(int)a[2],(int)a[3]);
        var a=Read(d.before);var z=Read(d.after);
        var action=Pill("换一例  ›",()=>{storyLesson=(i+1)%Lessons.Length;RedrawStory(game);},false,true,26,8);
        var line=Pair(H(T("实战拆解",13,Mint,true),MarginOf(Latin($"{i+1:00} / {Lessons.Length:00}",11,Sub),M(9))),action);
        var link=StoryStamp(v.pool+" · N"+v.difficulty,v.url,d.before[0],v.player+" · "+spec.Title);
        var title=Pair(T(spec.Title,16,Ink,true),link);
        var values=H(T(a.Label,14,a.Status=="清晰"?Mint:Amber,true),T("  →  ",17,Sub),
            T(z.Label,14,z.Status=="清晰"?Mint:Amber,true));
        return Boxed(V(line,Gap(4),title,Gap(6),values,Gap(6),WrapText(spec.Why,13,Ink)),"#E110141E",0,13);
    }
}
