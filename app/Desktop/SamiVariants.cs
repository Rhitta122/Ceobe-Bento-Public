using I=Tide.IceIntel;
namespace Tide;

// Variant coordinates use IceIntel.Cell: rows A.. from the bottom, columns 1.. from the left.
// The initial observation never guesses a random outcome. No journal or map labels are written.
internal sealed partial class SamiVariants {
    internal const string Sand="ro3_ev_8";
    internal record Choice(string Title,params string[] Options);
    internal record Spec(string Key,string Look,Choice First,Choice? Extra=null);
    internal record Tip(string Title,string Body);
    internal record Pin(string Icon,string Meaning,string Tone);
    internal static readonly string[] Stages={Sand,"ro3_n_2_2","ro3_e_2_2","ro3_n_4_7","ro3_e_4_7","ro3_n_5_6","ro3_e_5_6","ro3_b_1_b","ro3_b_6_b","ro3_b_6"};
    static readonly Choice Shield=new("密文板盾卫","未召唤","B8 右向","H6 左向");
    internal static Spec? Find(string id)=>id switch {
        Sand=>new("风向与加固","看沙粒往哪边飞。选移动方向，别按来风方向选。",new("沙粒移动","→ 向右","← 向左","↑ 向上","↓ 向下"),new("宣告支援","未见支援","看无人机","看盾卫")),
        "ro3_n_2_2" or "ro3_e_2_2"=>new("气流","看右侧第三台风机在上路还是下路。",new("风机位置","上侧 E9","下侧 C10")),
        "ro3_n_4_7" or "ro3_e_4_7"=>new("空角","开局数三架炮火先兆者，选缺少敌人的角。",new("开局空角","左上 G4","右上 G10","左下 C4","右下 C10"),new("密文板盾卫","未召唤","左右各一","上下各一")),
        "ro3_n_5_6" or "ro3_e_5_6"=>new("密语仪","上下各看一组，先确认离队伍近的那座。",new("上排位置","E5","E6","E8"),new("下排位置","C5","C6","C7")),
        "ro3_b_1_b"=>new("碎石","看上路三处碎石位，选择开局空着的那一格。",new("上路缺口","左侧 F4","中间 F6","右侧 F8")),
        "ro3_b_6_b"=>new("无人机","开局与第二波分别确认，御4 增防，护障·P 增法抗。",new("开局机型","御4","护障·P"),new("第二波左路","左御4 · 右护障","左护障 · 右御4")),
        "ro3_b_6"=>new("盾卫落点","仅在宣告召来盾卫时核对落点，常规开局选未召唤。",Shield),
        _=>null};
    internal I.StageData Stage {get;}
    internal Spec Rule {get;}
    internal int First=-1,Extra=-1;
    internal bool EditFixed;
    internal readonly HashSet<string> Down=new(),Fixed=new(),Shelter=new();
    internal readonly Dictionary<string,Pin> Pins=new();
    internal readonly List<Tip> Tips=new();
    internal readonly List<string> Priority=new();
    internal string Brief="";
    internal bool Storm=>Stage.id==Sand;
    internal static readonly string[] Walls={"E2","E8","D5","D7","F5","F10","B8"};
    internal static readonly string[][] Order={
        new[]{"E2","F5","E8","D5","D7","B8"},
        new[]{"F10","E8","F5","D7","D5","B8"},
        new[]{"D5","D7","B8","E8","E2","F5"},
        new[]{"F10","D7","F5","E8","D5","E2"}};
    static readonly (int row,int col)[] Travel={(0,1),(0,-1),(1,0),(-1,0)};
    internal static int[] At(string name)=>new[]{name[0]-'A',int.Parse(name.Substring(1))-1};
    internal static string Key(int y,int x)=>I.Cell(new[]{y,x});
    internal SamiVariants(I.StageData z){
        Stage=z;Rule=Find(z.id)??throw new ArgumentException("无此关卡分支");Build();
    }
    internal void Reset(){ForgetReadings();First=Extra=-1;EditFixed=false;Down.Clear();Fixed.Clear();Build();}
    internal void Pick(bool second,int index){
        var choices=second?Rule.Extra:Rule.First;
        if(choices==null||index< -1||index>=choices.Options.Length)return;
        if(second)Extra=index;else First=index;
        Build();
    }
    internal void Wall(string name){
        if(!Storm||!Walls.Contains(name))return;
        if(EditFixed){
            if(!Fixed.Remove(name)&&Fixed.Count<2&&!Down.Contains(name))Fixed.Add(name);
        }else if(!Fixed.Contains(name)&&!Down.Remove(name))Down.Add(name);
        Build();
    }
    void Mark(string k,string icon,string why,string tone="warm")=>Pins[k]=new(icon,why,tone);
    void Add(string title,string note)=>Tips.Add(new(title,note));
    void Build(){
        Pins.Clear();Tips.Clear();Priority.Clear();Shelter.Clear();
        Brief=First<0?"待现场确认":Rule.First.Options[First];
        if(Stage.id=="ro3_b_6_b"&&First<0&&Extra>=0)Brief="开局未确认";
        if(Extra>=0)Brief+="  /  "+Rule.Extra!.Options[Extra];
        switch(Stage.id){
            case Sand:SandPlan();break;
            case "ro3_n_2_2":case "ro3_e_2_2":Blower();break;
            case "ro3_n_4_7":case "ro3_e_4_7":Corners();break;
            case "ro3_n_5_6":case "ro3_e_5_6":Flags();break;
            case "ro3_b_1_b":Stones();break;
            case "ro3_b_6_b":Drones();break;
            case "ro3_b_6":Shields();break;
        }
        if(Stage.emergency)Add("紧急作战",Stage.bonus??"核对本局紧急附加条件。");
    }
    bool Inside(int r,int c)=>r>=0&&c>=0&&r<Stage.Terrain.grid.Length&&c<Stage.Terrain.grid[0].Length;
    internal bool Place(int r,int c){
        if(!Inside(r,c)||Stage.Terrain.Tile(new[]{r,c}) is not('H' or '+')||Stage.Banned(new[]{r,c}))return false;
        return !Storm||Key(r,c)!="B9"&&!Walls.Contains(Key(r,c));
    }
    internal IEnumerable<string> Covered(string name){
        if(!Storm||First<0||Down.Contains(name)||!Walls.Contains(name))yield break;
        var at=At(name);var (dr,dc)=Travel[First];
        for(int y=at[0]+dr,x=at[1]+dc;Inside(y,x);y+=dr,x+=dc)
            if(Place(y,x))yield return Key(y,x);
    }
    internal IEnumerable<(string point,string arrow)> Tools(string name){
        var a=At(name);
        foreach(var (dr,dc,s) in new[]{(1,0,"↓"),(-1,0,"↑"),(0,-1,"→"),(0,1,"←")})
            if(Place(a[0]+dr,a[1]+dc))yield return (Key(a[0]+dr,a[1]+dc),s);
    }
    void SandPlan(){
        Mark("B9","探","侦测器，15 技力，手动开启 20 秒","cool");
        foreach(var w in Walls){
            if(Down.Contains(w))Mark(w,"×","已破，点此恢复","off");
            else if(Fixed.Contains(w))Mark(w,"固","已加固","cool");
            else Mark(w,"墙","土石结构");
        }
        if(First<0){
            Add("开局看沙粒","自动模式会等迎风墙出现受损证据。也可直接点沙粒移动的方向。只有两套加固装置，风向未定时先留费和相邻落点。");
        }else{
            foreach(string w in Walls)Shelter.UnionWith(Covered(w));
            var secure=new HashSet<string>(Fixed.SelectMany(Covered));
            foreach(var w in Order[First]){
                if(Priority.Count+Fixed.Count>=2)break;
                if(Down.Contains(w)||Fixed.Contains(w)||!Covered(w).Except(secure).Any())continue;
                Priority.Add(w);secure.UnionWith(Covered(w));
            }
            foreach(string tile in Shelter){
                bool solid=Fixed.Any(w=>Covered(w).Contains(tile));
                Mark(tile,Stage.Terrain.Tile(At(tile))=='H'?"高":"地",solid?"已加固墙背风":"暂时背风，留意上风墙的耐久",solid?"solid":"lee");
            }
            foreach(var w in Priority){
                int i=Priority.IndexOf(w)+1;
                Mark(w,i.ToString(),"建议第 "+i+" 处加固","hot");
                string tools=string.Join(" 或 ",Tools(w).Select(o=>o.point+" "+o.arrow));
                Add("0"+i+"   保 "+w+"   /   "+tools,"护住 "+string.Join("、",Covered(w))+"。"+(i==1?
                    "在上方坐标放装置，按箭头朝墙。约 10 秒后装置撤退，再补干员。":
                    "留出第二套的 5 费。若下路来不及接敌，先放阻挡，再确认墙还在。"));
            }
            if(Priority.Count==0)Add(Fixed.Count==2?"两套已用完":"没有可补强的有效墙",Fixed.Count==2?
                "优先用深青色稳定位。若剩余墙倒下，在图上点掉对应墙，检查失去掩护的干员。":
                "先补治疗与控场，缩短暴露时间。已破墙不能再加固，按实际可用的部署位换防。");
            else if(Priority.Count==1&&Fixed.Count==0)Add("第二套先留着","剩余墙不能增加当前可用的背风格，不必为了用完装置挤占部署位。");
            string[] focus={
                "从左往右吹。先守中排，再覆盖上路。右侧近战压力大时，也可以改保 D5 或 D7 为 D10、D11 挡风。",
                "从右往左吹。上路用背风高台处理隐匿敌人，中部补输出。若左侧高台仍暴露，先用治疗托住。",
                "从下往上吹。先占背风的中上高台，给下路猎犬留减速。想改守右侧时，B8 可护 C8 和 F8。",
                "从上往下吹。优先保出口侧和下半场，留对空与范围输出。要用中路高台，也可改保 F5。"};
            string highs=string.Join("、",Shelter.Where(k=>Stage.Terrain.Tile(At(k))=='H').OrderBy(k=>k));
            Add("布防取舍",Down.Count==0&&Fixed.Count==0?focus[First]:
                highs.Length>0?"目前背风高台有 "+highs+"。优先让治疗和主输出站在加固墙后，按射程选位。":
                "没有背风高台。先看地面阻挡和回复，留控制接住根除者，别让脆皮在风沙里久站。");
        }
        if(Extra==1){
            foreach(var k in new[]{"F6","E6","D6"})Mark(k,"机","斗志昂扬无人机起点","cool");
            Add("宣告   /   斗志昂扬无人机","三架开局停在中列约 120 秒。能控制击落时机时，留到两路同时接敌前再打。先清下路猎犬，别把所有对空技能耗在开局。");
        }else if(Extra==2){
            foreach(var k in new[]{"F11","E11"})Mark(k,"盾","宣告盾卫落点","cool");
            Add("宣告   /   盾卫","盾卫在右侧 F11、E11，先在下路补输出和回复。随时检查盾卫能否接住敌人，留一名近战补漏。");
        }else Add("开局   /   先挡下路","加固每次 5 费，最多两次。先处理左下的三只猎犬，别占加固位。未看到支援时，右侧出口要自己留阻挡。");
        Add("中段   /   同时照看两路","下路渗透者受击后会留下幻影，留范围伤害。上路根除者未被阻挡时隐匿，能远程打到全场暴露在风沙中的我方单位。进 B9 侦测范围再手动开，范围外另备反隐或阻挡。");
        Add("后段   /   保留最后一轮","上路根除者在出怪片段约 40、90、130 秒出现，下路渗透者从约 33 秒起每隔 24 秒一只，共六只。第三名根除者后仍有下路来敌。以实战出场为准。");
        Add("墙破时   /   先救输出","暴露的我方每 2 秒受 100 真伤、攻击减半，再部署时间变为 150%。同一行或列还有上风墙时，后方仍有掩护。背风只免风沙，不免敌人伤害。");
    }
    void Blower(){
        Mark("B5","↑","固定向上");Mark("F2","→","固定向右");
        string[] side={"E9","C10"};
        for(int i=0;i<2;i++)if(First<0||First==i)Mark(side[i],First<0?"?":"←","向左的第三台风机");
        Add("开局看右侧",First<0?"上侧查 E9，下侧查 C10。先预留下路对空，再按实际气流摆朝向。":First==0?
            "E9 向左吹到 E8、E7、E6。E8 高台可向左覆盖中线，先查攻击范围，再定对空位。":
            "C10 占用下侧高台，向左吹过 C9 至 C7。不要把风口和坑当落点，把对空交给邻近可用高台。");
        Add("固定两股风","B5 向上，F2 向右，分别看前方三格。同向部署增伤，逆向会减伤。先看敌人走向，再把技能留给顺风加速通过的敌人。");
        Add("弧光突击队","起飞后地面阻挡会失效，准备对空、眩晕或冻结。击落点后面留阻挡，不把所有输出压在同一侧。");
        Add("若宣告召来盾卫","留意 F8 朝左的盾卫。上路接敌稳定后再向下路补输出，没见到盾卫就自行补阻挡。");
    }
    void Corners(){
        string[] pts={"G4","G10","C4","C10"};
        for(int i=0;i<4;i++)Mark(pts[i],First<0?"?":i==First?"空":"敌","初始停留角",i==First?"cool":"warm");
        if(Extra>0)foreach(var pos in Extra==1?new[]{"E6","E8"}:new[]{"F7","D7"})Mark(pos,"盾","宣告盾卫","cool");
        Add("先看四角",First<0?"确认缺哪一架，别在两架火力重叠处堆后排。":"开局 "+pts[First]+" 暂空。先从这一侧附近的可部署格展开，优先处理 "+pts[First^1]+" 一侧的威胁，再看另一排。");
        Add("敌机会移动","角落标记只表示开局。见锁定标记把脆皮与承伤位分开，约 3 秒后原处结算，别立刻在同格补人。");
        Add("盾卫支援",Extra<1?"未核实盾卫时，蓝门两侧都留接敌余量。":Extra==1?"左右有支援，优先补上下两路。":"上下有支援，优先补左右两路。");
    }
    void Flags(){
        string[] top={"E5","E6","E8"},low={"C5","C6","C7"};
        for(int i=0;i<3;i++){
            if(First<0||First==i)Mark(top[i],First<0?"?":"仪","上排密语仪");
            if(Extra<0||Extra==i)Mark(low[i],Extra<0?"?":"仪","下排密语仪");
        }
        Add("选首个集火点",First<0||Extra<0?"每排各有一座。先查另一排，别把未确认的高台留给主力。":
            "两座在 "+top[First]+" 和 "+low[Extra]+"。"+(First==Extra&&First<2?"同列，先看能否用覆盖上下两排的范围技能同时处理。":"不在同列，先打射程内的一座，再转火另一排。"));
        Add("留意落点",First<0?"密语仪会占据对应格。":First==2?"上排偏右，给右侧路线预留拦截，避免空等转火。":"上排在中央附近，先核对中线射程再落主输出。");
        Add("双仪在场","每座都让敌人攻速增加 25、移速变为 115%，效果可叠加。先减掉一层增益，技能覆盖不够就先控住再拆。");
        Add("若宣告召来盾卫","核对 D4 与 B8 是否已有盾卫。有支援时可先集火密语仪，没支援先留拦截位。");
    }
    void Stones(){
        string[] gaps={"F4","F6","F8"};
        for(int i=0;i<3;i++)Mark(gaps[i],First<0?"?":i==First?"通":"石","上路碎石",i==First?"cool":"warm");
        Add("看通路，不占缺口",First<0?"上排三处只刷两块石头。先确认通路，三格都不能直接部署。":
            gaps[First]+" 空出。"+new[]{"左侧较早转入，先布左中拦截。","先把中间通路纳入射程，避免把技能耗在边路。","右侧较晚汇合，右端先留阻挡和单体输出。"}[First]);
        Add("第二阶段","留意游荡者的国度范围，别把输出和接替位叠在一起。上路石头变化后，以实际转向为准。");
        Add("若宣告召来盾卫","G5 的盾卫可以分担上侧压力。仍要检查缺口另一侧的射程，别把两路的控制都交在盾卫身前。");
    }
    void Drones(){
        if(First>=0&&Extra<0)Mark(First==0?"H9":"H8",First==0?"御":"障","开场停留位置");
        if(Extra>=0){
            Mark("H6",Extra==0?"御":"障","第二波左侧路径","cool");
            Mark("H8",Extra==0?"障":"御","第二波右侧路径","cool");
        }
        Add("开场右上",First<0?"等待右上方机型确认。若已错过开局，第二波仍会单独识别。":First==0?
            "御4 使附近敌人防御提高 600，优先法伤、真伤或先击落增防机。":"护障·P 增加附近敌人 30 法抗，优先物理、真伤或先清增抗机。");
        Add("第二波分流",Extra<0?"从上方分流，左右两侧各两架。先留两侧对空，选左边机型后查看具体分工。":Extra==0?
            "左侧优先法伤，右侧优先物理。先清主力被克制那边的无人机。":"左侧优先物理，右侧优先法伤。若一边吃紧，先把对空技能留给那边。");
        if(Extra>=0)(Tips[0],Tips[1])=(Tips[1],Tips[0]);
        Add("苗圃变化","第二波标记表示经过位置。克雷松移动时再看实际污染格，预留可替换的安全位，点行进预览核对停留点。");
        Add("若宣告召来盾卫","B8 有盾卫就先补上半区，H6 有盾卫就先补下半区。H6 同时是第二波左侧无人机经过的位置，仍需安排对空。");
    }
    void Shields(){
        if(First>0)Mark(First==1?"B8":"H6","盾","宣告支援","cool");
        Add("接敌分配",First<1?"没有看到盾卫时两边都保留接敌位。开局未宣告时不会固定提供盾卫。":First==1?
            "盾卫在下方 B8，上半区优先补阻挡与回复。":"盾卫在上方 H6，下半区优先补阻挡与回复。");
        Add("转阶段","盾卫只分担一路，随克雷松移动复查苗圃和治疗覆盖，别依赖单一固定站位。");
    }
}
