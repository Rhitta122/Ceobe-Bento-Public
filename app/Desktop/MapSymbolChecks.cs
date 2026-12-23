namespace Tide;
public sealed partial class Shell {
    static void CheckMapSymbols(Action<bool,string> test,BitmapSource picture,Box[] frost){
        var known=new HashSet<string>{"苔手","死囚之夜"};
        SamiLattice.Hit H(int x,int y,string name,int s=860,int gap=200)=>new(x,y,(y-142)/60,name,s,gap);
        Spot T(int x,int y,string name)=>new(){type=name,x=x/1280d,y=y/720d};
        var panel=frost.Append(new Box("死囚之夜",955,112,80,17)).ToArray();
        var example=IceReading.Detect(picture,panel,"",new[]{frost[0]},true);
        test(example.Map?.nodes.Count(n=>n.type=="死囚之夜")==1,"选关面板上方多出同名关名，不计入路线");
        var a=H(220,263,"作战");var b=H(651,324,"诡秘的预感");
        var spots=new List<Spot>();
        SamiLattice.Merge(spots,new(){a,b},known);
        test(spots.Count==0,"没有文字佐证且图标过少，不拼出假地图");
        spots.Add(T(211,263,"苔手"));
        SamiLattice.Merge(spots,new(){a,b,H(620,505,"诡意行商",744),H(1082,445,"失与得",875,99)},known);
        test(spots.Count==2&&spots[0].type=="苔手"&&spots[1].type==b.name,"已有作战标题保留，图标只补足高可信可见节点");
        SamiLattice.Merge(spots,new(){a,H(651,324,"失与得")},known);
        test(spots.Count==1&&spots[0].type=="苔手","同位置问号和揭晓冲突时不猜答案");
        SamiLattice.Merge(spots,new(){a,H(651,324,"诡意行商"),H(651,445,"先行一步"),H(1182,142,"失与得")},known);
        test(spots.Count==3&&spots.All(n=>n.type!="失与得"),"零散图案不算独立列");
        var named=new List<Spot>{T(288,324,"树篱之途"),T(720,324,"新部族")};
        SamiLattice.Merge(named,new(){H(288,324,"树篱之途"),H(720,324,"险路恶敌")},new(){"新部族"});
        test(named.Count==2&&named[1].type=="新部族","险路恶敌对应到已经看清的首领名，不抹掉这个节点");
        named=new(){T(220,263,"作战")};
        SamiLattice.Merge(named,new(){H(220,263,"紧急作战"),b},known);
        test(named.Count==2&&named[0].type=="紧急作战","文字只读到作战，紧急图标清楚时保留风险提示");
        var positions=new (int,int)[]{(419,262),(420,383),(850,141),(851,262),(850,383),(851,504)};
        var fan=new List<int[]>{new[]{0,1},new[]{0,2},new[]{0,3},new[]{1,2},new[]{1,3},new[]{1,4},new[]{1,5},new[]{2,3},new[]{3,4}};
        SamiLinks.RejectSplices(positions,fan);
        test(fan.Count==8&&!fan.Any(e=>e[0]==1&&e[1]==2)&&fan.Any(e=>e[0]==0&&e[1]==1),
            "五层零抗实图，两个扇形交界处不拼出从下格直达第一行的假长线");
        var sparse=new List<int[]>{new[]{0,1},new[]{0,2},new[]{0,3},new[]{1,2}};
        SamiLinks.RejectSplices(positions,sparse);
        test(sparse.Count==4,"缺另一侧印证时，不凭距离删去长边");
        var bg=new byte[1280*720*4];
        for(int i=0;i<bg.Length;i+=4){bg[i]=195;bg[i+1]=162;bg[i+2]=144;bg[i+3]=255;}
        var board=new Board{template="sami",nodes=new(){T(220,324,"作战"),T(651,324,"苔手"),T(651,445,"死囚之夜")}};
        void Ink(int from,int to){
            for(int x=from;x<to;x++)for(int y=323;y<=329;y++){
                int p=4*(1280*y+x);bg[p]=234;bg[p+1]=136;bg[p+2]=184;
            }
        }
        BitmapSource Scene()=>BitmapSource.Create(1280,720,96,96,PixelFormats.Bgra32,null,bg,1280*4);
        Ink(318,371);Ink(510,567);
        test(SamiLinks.Detect(Scene(),board).Count==0,"两端有紫光而中间缺线时不能通行");
        Ink(371,510);
        var edges=SamiLinks.Detect(Scene(),board);
        test(SamiLinks.Detect(Scene(),board,false).Count==0&&edges.Count==1&&edges[0].SequenceEqual(new[]{0,1}),
            "紫色高亮通路贯通才连线，不串入同列另一处作战");
        // Exercise the live learning veto with a synthetic caption and a
        // missing left third. Neither placement nor the hidden type is inferred.
        test(!board.rewrite&&!IceNotice.Match(bg,651,445),"无密文时保留原来可见地图");
        test(!IceNotice.Match(Array.Empty<byte>(),651,445)&&!IceNotice.Match(bg,48,445)&&
            !IceNotice.Match(bg,650,50)&&!IceNotice.Match(bg,1231,719),"密文复核忽略无效帧或裁掉的边界");
        string[] pattern={
            "1111111111111111111111111111111",
            "1101111111110111100011110011001",
            "0000001110000111000000110000000",
            "0010011100000011010011110000000",
            "0010001100000111100001110000000",
            "0010001100010111100000110001001",
            "0010011100000101110011110001001",
            "1000001100000001000000010100000",
            "1111111111111111111111111111110",
        };
        for(int r=0;r<18;r++)for(int j=32;j<94;j++){
            int offset=((445-48+r)*1280+651-47+j)*4;
            byte lv=pattern[r/2][(j-32)/2]=='1'?(byte)218:(byte)110;
            bg[offset]=bg[offset+1]=bg[offset+2]=lv;
        }
        test(!PublicRoutes.HasBanner(bg,651,445)&&IceNotice.Match(bg,651,445)&&IceNotice.Match(bg,648,448),
             "密文左段被遮挡时复核残余字形，允许三像素偏差");
        var guarded=SamiLinks.Detect(Scene(),board);
        test(board.rewrite&&guarded.Count==1&&guarded[0].SequenceEqual(new[]{0,1})&&board.nodes[2].type=="死囚之夜",
             "密文提示只排除学习，不改图标、格位或连线");
        var unrelated=new Board{template="sarkaz",nodes=board.nodes};
        test(SamiLinks.Detect(Scene(),unrelated).Count==0&&!unrelated.rewrite,"萨卡兹不套用萨米密文检查");
        for(int r=0;r<18;r++)for(int j=0;j<48;j++){
            int k=((445-48+r)*1280+651-47+j)*4;
            bg[k]=bg[k+1]=bg[k+2]=100;
        }
        double line=IceNotice.Measure(bg,651,445,out double half);
        test(line is >=.30 and <.56&&half>=.75&&IceNotice.Match(bg,651,445)&&
            !PublicRoutes.HasBanner(bg,651,445),"密文半行被暗弧遮住，整行信号和余下三字在同一位置才拦截");
        board.rewrite=false;
        var clipped=SamiLinks.Detect(Scene(),board);
        test(board.rewrite&&clipped.Count==1&&clipped[0].SequenceEqual(new[]{0,1})&&
            board.nodes[2].type=="死囚之夜","半行提示走正式地图路径，保留原始格子和走线");
        Array.Fill(bg,(byte)210);
        double flat=IceNotice.Measure(bg,50,51,out double flatHalf);
        test(flat==0&&flatHalf==0&&!IceNotice.Match(bg,1230,719),"贴边纯色块没有可比较的字形，不触发学习保护");
        for(int r=0;r<18;r++)for(int j=0;j<94;j++){
            int k=((445-48+r)*1280+651-47+j)*4;
            bg[k]=bg[k+1]=bg[k+2]=(byte)(j<48?96:224);
        }
        test(!IceNotice.Match(bg,651,445),"只有侧栏明暗边界，没有密文字形时不过滤地图");
    }
}

