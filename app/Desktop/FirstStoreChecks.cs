// SPDX-License-Identifier: AGPL-3.0-only
namespace Tide;

public sealed partial class Shell {
    void CheckStoreTrace(Action<bool,string> ok,string folder,string input){
        if(Catalog.Topic!="blackflow")return;
        ok(testing&&example&&target==null,"首层读图 · 隔离档");
        var paths=Directory.GetFiles(input,"*.png").OrderBy(f=>f,StringComparer.Ordinal).ToArray();
        ok(paths.Length is >=2 and <=300,"首层读图 · 片段范围");
        db.NewRun();atlasSweep.Reset();autoPrev=lastMap="";reading=null;deskRecall=hudRecall=null;Nav(0);
        foreach(var path in paths){
            string file=Path.GetFileName(path);
            var read=Task.Run(()=>SamiScale.ReadAsync(LocalVision.Load(path),0,false)).GetAwaiter().GetResult();
            var board=read.Map??read.Glimpse;
            int[] Cells(Board? b)=>b==null?Array.Empty<int>():Enumerable.Range(0,b.nodes.Count)
                .Where(i=>Clues.TraderHint(b,i)).Select(i=>10*b.nodes[i].row+b.nodes[i].col).ToArray();
            string before=JsonSerializer.Serialize(board);
            var hints=Cells(board);
            ok(before==JsonSerializer.Serialize(board),"首层线索 · 只读 "+file);
            Apply(read,false,false);
            File.AppendAllText(Path.Combine(folder,"first-store.jsonl"),JsonSerializer.Serialize(new{
                file,board,hints,saved=run.Map?.template,shown=Cells(run.Map),count=run.Steps.Count})+"\n");
        }
    }

    void CheckFirstStore(Action<bool,string> ok,Action<FrameworkElement,int,int,string> paint){
        if(Catalog.Topic!="blackflow")return;
        ok(testing&&example&&target==null,"首层构型 · 隔离档");
        string save=JsonSerializer.Serialize(run);
        var slim=new Box[]{new("玻利瓦尔肤层",520,6,111,18),new("收藏品",121,692,48,17),
            new("行动力",1035,72,40,11),new("险路尽头",752,377,51,12),new("编队",990,692,33,16)};
        bool Eligible(Box[] raw,int hint=0,int floor=1,int count=1,int width=1152)=>
            Scanner.CanRetestFloor(width,720,hint,floor,count,raw);
        ok(Eligible(slim)&&Eligible(slim,1,1,2),"缩小首层 · 可复读两种稀疏文字");
        for(int j=0;j<slim.Length;j++)
            ok(!Eligible(slim.Where((a,k)=>k!=j).ToArray()),"缩小首层 · 缺标记停 "+j);
        foreach(string name in new[]{"前往","敌方情报","选择移动方式","刷新","价格","购买","已领取"})
            ok(!Eligible(slim.Append(new Box(name,743,300,66,18)).ToArray()),"缩小首层 · 其他界面停 "+name);
        ok(!Eligible(slim,0,2)&&!Eligible(slim,2)&&!Eligible(slim,0,1,0)&&!Eligible(slim,0,1,3)&&
            !Eligible(slim,0,1,2,1280),"缩小首层 · 楼层和窗口范围隔离");
        const string shop="诡意行商",fog="未知的诡秘";
        string[] keys={"floor-1-single-exit","floor-1-vertical-fork","floor-1-horizontal-fork"};
        int[][] targets={new[]{13},new[]{1,14},new[]{13}};
        static int Id(Spot n)=>n.row*10+n.col;
        static int At(Board b,int id)=>b.nodes.FindIndex(n=>Id(n)==id);
        static int[] Hints(Board b)=>Enumerable.Range(0,b.nodes.Count).Where(i=>Clues.TraderHint(b,i)).Select(i=>Id(b.nodes[i])).OrderBy(x=>x).ToArray();
        Board Make(string name){
            var l=Catalog.Maps.Single(k=>k.id==name);
            var b=Board.Preview(l);b.source="窗口识别";b.auto=true;
            foreach(var n in b.nodes){
                n.current=n.type=="起点";
                n.type=n.type=="终点"?"险路尽头":n.current?"空节点":fog;
            }
            return b;
        }
        int slots=0,opposites=0;
        for(int t=0;t<keys.Length;t++){
            var template=keys[t];
            var b=Make(template);
            var initial=JsonSerializer.Serialize(b);
            ok(Hints(b).SequenceEqual(targets[t])&&ForestScout.Validate(b)==null,"首层单独提示，不充当深层规划 "+template);
            int edges=b.edges.Count;
            for(int j=0;j<edges;j++){
                var temp=Make(template);temp.edges.RemoveAt(j);
                ok(Hints(temp).Length==0,"每条路都要核对 "+template+" "+j);
            }
            void No(string why,Action<Board> alter){
                var copy=Make(template);alter(copy);
                ok(Hints(copy).Length==0,template+" · "+why);
            }
            No("补线",v=>v.inferred.Add(v.edges[0]));
            No("重复",v=>v.edges[0]=v.edges[1]);
            No("越界",v=>v.edges[0][0]=v.nodes.Count);
            No("重叠",v=>v.nodes.Add(v.nodes[0]));
            No("孤点",v=>v.nodes.Add(new Spot{row=6,col=7}));
            No("层数错误",v=>v.floor=2);
            No("六层",v=>v.floor=6);
            No("事件改写",v=>v.rewrite=true);
            No("手动",v=>v.nodes[0].manual=true);
            No("历史局部",v=>v.source="局部回看");
            No("演示推演",v=>v.source="构型预览");
            No("自动未确认",v=>v.auto=false);
            No("窗口缺口",v=>v.ok=false);
            No("起点矛盾",v=>v.nodes.First(z=>!z.current&&z.type==fog).type="起点");
            No("位置不明",v=>v.nodes.Single(z=>z.current).current=false);
            No("出口遮挡",v=>v.nodes.First(z=>z.type=="险路尽头").type=fog);
            No("出口伪装",v=>v.nodes.First(z=>z.type=="险路尽头").type="作战");
            No("另一构型",v=>v.template=keys[(t+1)%keys.Length]);
            No("多出商人",v=>v.nodes.First(z=>!targets[t].Contains(Id(z))&&z.type==fog).type=shop);
            foreach(int k in targets[t]){
                int i=At(b,k);slots++;
                int expected=t==2?3:k==1?2:4;
                ok(Clues.Distance(b,i)==expected&&Clues.TraderHint(b,i)&&Clues.For(b,i).Contains(Clues.GreenTitle),
                    "按出生点和行列核准 "+template+" "+k);
                ok(Clues.Candidates(b,i).SequenceEqual(new[]{shop})&&Clues.Events(b,i).Length==0&&
                   new[]{shop,"秘境行商","险路小径","不期而遇"}.All(n=>Clues.Frequency(b,i,n)=="")&&
                   Clues.For(b,i).All(s=>!s.Contains('%')),"无概率、无事件 "+k);
                ok(BoardView.Relevant(b,i,shop)&&!BoardView.Relevant(b,i,"秘境行商")&&!BoardView.Relevant(b,i,"险路小径"),"入口筛选 "+k);
                var copy=Make(template);var at=copy.nodes[i];
                foreach(var known in new[]{shop,"秘境行商","空节点","作战","不期而遇","未知","未知的凶戾"}){
                    at.type=known;
                    ok(!Clues.TraderHint(copy,i)&&!Clues.Candidates(copy,i).Contains(shop)&&
                        !Clues.For(copy,i).Contains(Clues.GreenTitle)&&
                        (known!="不期而遇"||Clues.Events(copy,i).Length>0),"揭示、离店或不明优先 "+known+" "+k);
                }
                copy=Make(template);copy.nodes.Single(n=>n.current).current=false;
                copy.nodes[i].current=true;ok(!Clues.TraderHint(copy,i),"当前位置不能猜店 "+k);
                foreach(string conflict in new[]{"秘境行商","不期而遇"})No("定点冲突 "+conflict,v=>v.nodes[i].type=conflict);
                var ongoing=Make(template);ongoing.nodes.Single(n=>n.current).current=false;
                var other=ongoing.nodes.First(n=>n.type==fog&&!targets[t].Contains(Id(n)));
                other.current=true;other.type="空节点";
                ok(Clues.TraderHint(ongoing,i)&&Clues.Distance(ongoing,i)==expected,"已移动仍按原起点 "+k);
                var reversed=Make(template);reversed.nodes.Reverse();
                reversed.edges=reversed.edges.AsEnumerable().Reverse().Select(e=>e.Reverse().Select(j=>b.nodes.Count-1-j).ToArray()).ToList();
                ok(Hints(reversed).SequenceEqual(targets[t]),"节点和边顺序均无关 "+k);
                foreach(var pair in b.nodes.Select((node,j)=>(node,j))){
                    if(pair.node.type!=fog||targets[t].Contains(Id(pair.node))||Clues.Distance(b,pair.j)!=expected)continue;
                    opposites++;
                    ok(!Clues.TraderHint(b,pair.j)&&!Clues.Candidates(b,pair.j).Contains(shop),"同距离不同格 "+template+" "+Id(pair.node));
                }
                foreach(bool small in new[]{false,true}){
                    var panel=ClueCard(b,i,()=>{},480,small);
                    panel.Width=small?274:330;
                    paint(panel,small?290:356,227,"first-"+t+"-"+k+(small?"-side":"-tab"));
                    var text=String.Join(" ",ThemeElements<TextBlock>(panel).Select(x=>x.Text));
                    ok(text.Contains(Clues.GreenTitle)&&text.Contains("未计入路线收益")&&!text.Contains('%')&&!text.Contains("本层事件"),
                        "线索卡 "+t+" "+k+" "+small);
                }
            }
            ok(JsonSerializer.Serialize(b)==initial,"不把构型作为已见 "+template);
        }
        ok(slots==4&&opposites==6,"三个构型四个商格，六个同距离对照");
        var left=Make(keys[1]);int pick=At(left,1);
        left.nodes[At(left,14)].type=shop;ok(Clues.TraderHint(left,pick),"双商格之一已亮，另一格独立");
        left.nodes[At(left,14)].type="空节点";ok(Clues.TraderHint(left,pick)&&Hints(left).Length==1,"离开一店不复活它");
        var contrast=Make(keys[1]);int alt=At(contrast,3);
        ok(Clues.Distance(contrast,alt)==4&&Clues.MeasuredAt(contrast,alt,"险路小径").Contains("985/985"),"同类四步不表示该格命中");
        var otherCard=ClueCard(contrast,alt,()=>{},540);
        paint(otherCard,360,500,"first-control");
        var lines=ThemeElements<TextBlock>(otherCard).Select(y=>y.Text).ToArray();
        ok(lines.Any(x=>x.Contains("985/985"))&&!lines.Any(x=>x.Contains("100%")||x==Clues.GreenTitle),"保留分母，不给百分百承诺");
        foreach(var l in Catalog.Maps.Where(o=>o.floor!=1))
            ok(Hints(Make(l.id)).Length==0,"不套用到 "+l.id);
        ok(save==JsonSerializer.Serialize(run),"查看不能写入档案");
    }
}
