namespace Tide;

internal static class SamiDetailChecks {
    // A generated blank image and synthetic OCR boxes only. No journal or capture.
    internal static void Run(Action<bool,string> check){
        if(!Catalog.Sami)throw new InvalidOperationException("请先切换至萨米测试主题");
        const int w=1280,h=720;
        var pic=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,new byte[w*h*4],w*4);
        pic.Freeze();
        var floor=new Box("初霜湖泽",643,46,92,28);
        var left=new[]{floor,new Box("苔手",666,299,52,17),new Box("死囚之夜",629,420,89,17)};
        var title=new Box("死囚之夜",(.8077+.079)*w-88,(.1889+.063)*h-9,88,18);
        var normal=new Box("作战",945,90,62,20);
        var urgent=normal with{text="紧急作战"};
        var enemy=new Box("敌方情报",924,439,103,24);
        var tab=new Box("地图",1100,436,67,24);
        var go=new Box("出发前往",991,590,144,34);
        Reading Detect(params Box[] extra)=>IceReading.Detect(pic,left.Concat(extra).ToArray(),"",new[]{floor},true);
        var raw=Detect(title,normal,enemy,tab,go);
        check(raw.Map is {nodes.Count:3,edges.Count:0} b&&b.nodes.Any(n=>Math.Abs(n.x-.8077)<.001&&Math.Abs(n.y-.1889)<.001),
            "萨米详情 · 复现左侧两格与右侧同名标题形成三点零线");
        var found=Scanner.SamiCombatDetail(raw);
        check(found is {Map:null,Frame:null,Match.id:"ro3_n_1_1",Ambiguous:false,Floor:1}&&raw.Map?.nodes.Count==3,
            "萨米详情 · 保留普通关卡，不修改原始观察，不提交详情为地图");
        Reading? Detail(params Box[] boxes)=>Scanner.SamiCombatDetail(raw with{Words=left.Concat(boxes).ToArray()});
        check(Detail(title,urgent,enemy,go,normal with{x=150})?.Match?.id=="ro3_e_1_1",
            "萨米详情 · 右侧紧急作战独立消歧，左侧作战标签不投票");
        check(Detail(title,normal,urgent,tab,go) is {Map:null,Match:null,Ambiguous:true}&&
            Detail(title,enemy,tab) is {Map:null,Match:null,Ambiguous:true},
            "萨米详情 · 冲突或缺少变体时不猜关卡");
        check(Detail(normal,enemy,go) is {Map:null,Match:null}&&
            Detail(title,title with{text="苔手"},normal,enemy,go) is {Map:null,Match:null},
            "萨米详情 · 标题缺失或相互矛盾时不借用左侧关名");
        var one=Detect();
        var survey=new Box("勘察绡果",898,118,82,15);
        var obscured=Detect(survey,enemy,tab);
        check(Scanner.SamiCombatDetail(obscured) is {Map:null,Match:null,CoveredTitle:true} held&&
            !held.Words.Any(b=>b.text=="死囚之夜")&&obscured.Map?.nodes.Count==2,
            "萨米详情 · 右侧勘察标题被遮挡，不把左侧选项当作新地图或实选");
        check(Scanner.SamiCombatDetail(Detect(survey,enemy))==null&&
            Scanner.SamiCombatDetail(Detect(survey with{x=100},enemy,tab))==null,
            "萨米详情 · 仅勘察文字、控件不足或跨区均不触发遮挡判断");
        check(one.Map is {nodes.Count:2,edges.Count:0}&&Scanner.SamiCombatDetail(one)==null&&
            Detail(title,normal)==null&&Detail(title,normal,tab)==null&&
            Detail(title,normal,enemy with{x=160},go with{x=310})==null,
            "萨米详情 · 正常无连线单列、同名关卡与左侧文字不触发详情防护");
        check(Detail(new Box("诡秘的预感",971,125,106,22),enemy,go)==null&&
            Scanner.SamiCombatDetail(raw with{Map=new Board{template="sami",nodes=raw.Map!.nodes,edges=new(){new[]{0,1}}}})==null,
            "萨米详情 · 不改变问号和已有连线的正常地图");
        var tall=title with{y=title.y-4,h=26};
        var lane=Detect(tall,normal,enemy,tab,go with{text="出发湔往"});
        lane.Map!.edges.Add(new[]{0,1});
        check(Scanner.SamiCombatDetail(lane) is {Map:null,Match.id:"ro3_n_1_1"},
            "战前单列仍有纵路，孤立大标题不算地图节点");
        lane.Map.edges.Add(new[]{0,2});
        check(Scanner.SamiCombatDetail(lane)==null,"真实右侧连线拒绝删点");
    }
}
