// SPDX-License-Identifier: AGPL-3.0-only
namespace Tide;

public sealed partial class Shell {
    void CheckFieldReplay(Action<bool,string> ok,Board b,int views,string dir,Func<Board,string> roads){
        var frames=RecallMaps.Frames(run);
        if(Catalog.Sui){
            ok(frames.Length==10,"两种境各五组双帧");
            int[] candles={5,5,4,4,4,4,4,3,3,5};
            for(int i=0;i<10;i++){
                var frame=frames[i].Map;var view=RecallMaps.Project(run,frames,i);var m=view.Map;
                int first=i<5?0:5;
                ok(m.floor==(i<5?9:10)&&m.nodes.Count==(i<5?28:25)&&
                    roads(m)==roads(frames[first].Map)&&m.edges.Count==(i<5?30:27),"整境逐边复核 "+i);
                if(frame.nodes.Count<m.nodes.Count)ok(view.Count>1&&frame.nodes.Count==(i<5?21:19),"遮挡补图 "+i);
                ok(m.Garden!.Candle==candles[i]&&JsonSerializer.Serialize(m.Garden.Lit)==JsonSerializer.Serialize(frame.Garden!.Lit)&&
                   m.Garden.Paid.SequenceEqual(frame.Garden.Paid),"火数、亮线与已付仅取当前帧 "+i);
                string At(int x,int y)=>m.nodes.Single(v=>v.col==x&&v.row==y).type;
                ok(i<5?i<2?At(2,1)=="未明"&&At(1,2)=="未明"&&At(2,3)=="未明":
                   At(2,1)=="祸乱"&&At(1,2)=="传说"&&At(2,3)=="杂疑":At(2,4)==(i<7?"未明":"杂疑"),"揭晓不倒灌 "+i);
            }
            ok(!AtlasUnion.Compatible(frames[4].Map,frames[5].Map),"两境隔离");
            return;
        }
        string Kind(int col,int row)=>b.nodes.Single(n=>n.col==col&&n.row==row).type;
        ok(views>1&&b.nodes.Select(n=>(n.col,n.row)).Distinct().Count()==b.nodes.Count,"黑流无重复");
        if(Path.GetFileName(dir)=="horizontal"){
            ok(b.floor==4&&b.nodes.Count==22&&b.edges.Count==25&&roads(b)==
                "0010 0111 1020 1121 2021 2030 2131 2232 3040 3132 3141 3242 4041 4050 4142 4151 4252 5051 5060 5161 6061 6171 6272 7071 7172","横移原片累计 8 列 22 格，人工逐线一致");
            ok(Kind(2,0)=="空节点"&&Kind(3,0)=="失与得"&&Kind(5,0)=="诡意行商"&&
               Kind(0,1)=="得偿所愿"&&Kind(5,2)=="曲折密道"&&b.nodes.All(n=>n.type!="未知"),"横移低对比与人物遮挡五格");
            ok(run.Map==null&&b.nodes.Count(n=>n.current)<=1&&!b.nodes.Any(n=>n.row==2&&n.col<2),"无填格、无伪当前位置、局部不接管路线");
        }else{
            ok(Path.GetFileName(dir)=="islands"&&b.floor==3&&b.nodes.Count==37&&b.edges.Count==39&&roads(b)==
                "0102 0111 0212 0414 101102 10191 10292 1121 1213 1222 1314 1424 2021 2030 2122 2131 2223 2232 2324 2434 3132 3141 3233 3334 3343 4041 4151 4353 4454 5161 5262 5354 5363 6162 6364 8182 8191 8283 8393","独立区人工逐线复核");
            ok(!b.nodes.Any(n=>n.col==7)&&b.nodes.Count(n=>n.col>=8)==8&&
               b.nodes.Select((n,i)=>n.col<7||b.Distance(i)==null).All(v=>v)&&b.edges.Count(e=>b.nodes[e[0]].col>=8)==7,
               "独立区无桥、无可步行路径");
            ok(Kind(9,2)=="命运所指"&&Kind(3,4)=="未知的诡秘"&&b.nodes.All(n=>n.type!="未知"),"岛内端点与原始迷雾");
            ok(run.Map is {nodes.Count:35}&&frames.Last().Map.source=="局部回看","局部补图不改主地图");
            var injected=SarkazMemory.Copy(b);injected.atlas=null;
            int a=injected.nodes.FindIndex(n=>n.col==6&&n.row==1),c=injected.nodes.FindIndex(n=>n.col==8&&n.row==1);
            int j=injected.nodes.Count;
            injected.nodes.Add(new Spot{col=7,row=1,type="空节点"});injected.edges.Add(new[]{a,j});injected.edges.Add(new[]{j,c});
            var u=new AtlasUnion(b);
            ok(!u.Include(injected)&&u.Draw().Map.nodes.Count==37,"伪桥帧拒绝");
            var fake=SarkazMemory.Copy(b);
            fake.atlas=new(injected.nodes.Select(n=>new AtlasCell(n.col,n.row,n.type)).ToArray(),injected.edges.ToArray());
            u.Import(fake);ok(u.Draw().Map.nodes.Count==37,"重开时拒绝伪桥");
        }
    }
}
