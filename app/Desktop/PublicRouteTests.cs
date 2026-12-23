namespace Tide;

// Synthetic masked windows constrained by published route descriptions.
// These are consistency checks, not independent games or accuracy measurements.
internal static class PublicRouteTests {
    public static void Check(Action<bool,string> test,string path){
        const string b="作战",e="不期而遇",s="诡意行商",l="失与得",p="先行一步",
            r="得偿所愿",d="命运所指",x="险路恶敌",c="兴致盎然",f="凶戾的预感",m="诡秘的预感";
        var routes=new List<(int area,string[][] cells)>();
        void Add(int floor,params string[][] cells)=>routes.Add((floor,cells));
        Add(1,new[]{b,b},new[]{e,e,e},new[]{e,b},new[]{s,s});
        Add(2,new[]{b,e},new[]{b,p,e},new[]{l,e},new[]{r,r});
        Add(3,new[]{b,e,b},new[]{e,b,e},new[]{p,e,b},new[]{b,l},new[]{x});
        Add(4,new[]{b,b,e},new[]{l,b},new[]{p,e,b},new[]{e,b,p},new[]{r,r,r});
        Add(5,new[]{b,e,b},new[]{l,b},new[]{b,e},new[]{e,p},new[]{d},new[]{x});
        Add(6,new[]{s},new[]{e,e},new[]{b,b},new[]{x});
        Add(7,new[]{s},new[]{d},new[]{b},new[]{d},new[]{x});
        Add(8,new[]{s,s,s},new[]{s,s,s});
        Add(8,new[]{e,l},new[]{l,e});
        Add(8,new[]{e,e},new[]{l,e},new[]{e,l});
        Add(8,new[]{b,b},new[]{e,l,e},new[]{c});
        Add(8,new[]{b,b},new[]{e,l},new[]{e});
        Add(8,new[]{b,b},new[]{b,b,b},new[]{e,e});
        Add(8,new[]{b,b,b},new[]{r});
        Add(8,new[]{b,b,b},new[]{b,b});
        Add(8,new[]{b,b},new[]{b,b,b});
        int masks=0,single=0,nonBattle=0;
        var log=new List<string>{"模板遮挡检查。以下均为规则合成的局部地图，非实战准确率。"};
        foreach(var (area,cells) in routes){
            int count=0,certain=0;
            for(int w=2;w<=Math.Min(3,cells.Length);w++)
            for(int start=0;start+w<=cells.Length;start++){
                var map=new Board{ok=true,template="sami",floor=area};
                for(int col=0;col<w;col++){
                    var part=cells[start+col];int from=map.nodes.Count;
                    for(int row=0;row<part.Length;row++){
                        int idx=map.nodes.Count;
                        map.nodes.Add(new(){type=part[row],col=col,row=row,x=.14+col*.35156,y=.5+(row-(part.Length-1)*.5)*.168});
                        if(col>0)map.edges.Add(new[]{from-1,idx});
                    }
                }
                for(int i=0;i<map.nodes.Count;i++){
                    var n=map.nodes[i];string truth=n.type;if(truth is d or x)continue;
                    n.type=truth==b?f:m;
                    var prior=PublicRoutes.Infer(map,i);
                    if(prior.Note==""||!prior.Permits(truth)||prior.Unique!=""&&prior.Unique!=truth)
                        throw new InvalidDataException($"公开结构冲突 {area} / {start} / {i} / {truth}");
                    if(prior.Unique!=""){single++;certain++;}
                    if(n.type==m)nonBattle++;
                    n.type=truth;masks++;count++;
                }
            }
            log.Add($"{Catalog.IceAreas[area]}　遮挡 {count} 个位置，结构唯一 {certain}，其余保留候选。");
        }
        log.Add($"合成遮挡 {masks} 次，含 {nonBattle} 次非战斗，结构唯一 {single} 次。");
        File.WriteAllLines(Path.Combine(path,"public-route-tests.txt"),log);
        test(masks>100&&single>0&&single<nonBattle&&routes.Count==16,$"16 类公开结构 · {masks} 个合成遮挡位置保留正确候选，未将规则样本写入历史");
    }
}
