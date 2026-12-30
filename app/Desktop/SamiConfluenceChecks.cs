namespace Tide;

internal static class SamiConfluenceChecks {
    internal static void Run(Action<bool,string> check){
        if(!Catalog.Sami)throw new InvalidOperationException("请先切换至萨米测试主题");
        const int w=1280,h=720,left=304,right=left+429;
        var p=new byte[w*h*4];Array.Fill(p,(byte)176);
        void Dot(int x,int y,byte tone){
            int i=4*(w*y+x);p[i]=p[i+1]=p[i+2]=tone;p[i+3]=255;
        }
        Spot SpotAt(int x,int y,string name)=>new(){type=name,x=x/(double)w,y=y/(double)h};
        var map=new Board{template="sami",floor=6,auto=true,ok=true,source="可见节点",
            nodes=new(){SpotAt(left,262,"霜与沙"),SpotAt(left,383,"霜与沙"),SpotAt(right,323,"险路恶敌")}};
        List<int[]> Read(bool pair=true)=>SamiLinks.ReadLinks(p,map,true,pair);
        bool Lower(List<int[]> links)=>links.Count==1&&links[0].SequenceEqual(new[]{1,2});
        void Road(int y0,int dx){
            for(int x=left+dx;x<=right-100;x++){
                double u=(1-Math.Tanh(3-6*(x-left-114)/215d))/2;
                int y=(int)Math.Round(y0+2+(y0<323?53:-53)*u);
                for(int k=-2;k<=2;k++)Dot(x,y+k,47);
            }
        }
        void Marker(int side){
            for(int k=0;k<8;k++)for(int j=0;j<8;j++){
                Dot(left+side*(106+k),262-14+j,242);
                Dot(left+side*(106+k),262+10+j,242);
                Dot(left+side*(128+k),262-2+j,242);
            }
        }
        check(Read().Count==0,"萨米远见 · 分列和名称不等于通路");
        Road(383,114);Road(262,161);
        check(Lower(Read()),"萨米远见 · 路头消失时只认另一条完整实线");
        Marker(1);
        check(Lower(Read()),"萨米远见 · 单侧白色标识不能代替路头");
        Marker(-1);
        var joined=Read();
        check(joined.Count==2&&joined.All(e=>e[1]==2)&&Lower(Read(false)),
            "萨米远见 · 双侧选中纹与余下实线同时成立才恢复，普通识图维持原门槛");
        var flat=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,p,w*4);
        var floor=new Box("远见之构",643,46,92,28);
        var captions=new[]{floor,new Box("霜与沙",left+32,298,69,18),new Box("霜与沙",left+32,419,69,18)};
        Reading Scan(params Box[] extra)=>IceReading.Detect(flat,captions.Concat(extra).ToArray(),"",new[]{floor},true);
        check(Scan().Map is {floor:6,nodes.Count:2,edges.Count:0},
            "萨米远见 · 缺首领与作战图标时两条可见弧线不能补点");
        var detail=Scan(new Box("勘察结果",866,124,88,16),new Box("敌方情报",890,337,103,21),new Box("地图",992,337,54,21));
        check(Scanner.SamiCombatDetail(detail) is {Map:null,Match:null,CoveredTitle:true},
            "萨米远见 · 勘察详情页保留原地图，不用同名关卡猜测实选");
        for(int x=left+185;x<=left+250;x++)for(int y=230;y<=320;y++)Dot(x,y,176);
        check(Lower(Read()),"萨米远见 · 选中纹不能补中间的断线");
    }
}
