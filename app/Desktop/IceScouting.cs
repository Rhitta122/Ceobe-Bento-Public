using static Tide.V2;
using K=Tide.KeyNodes;
namespace Tide;

// Interpret a visible detail panel only. Nothing in this reader changes a board,
// forecasts a mystery, credits a transaction, or makes an unobserved route reachable.
internal static class IceScouting {
    internal record Cue(string group,string name,int id,string body,string hint){
        public string Label=>hint.Length>0?hint:group=="EXPEDITION"?"查看侦察选择":body.Split('，')[0];
    }
    internal record Example(string bv,int part,long cid,string sha,string group,double at,string note){
        public bool Valid=>part==1&&double.IsFinite(at)&&at>0&&note?.Length>0&&(bv,cid,sha) switch{
            ("BV1Z5F5efEBQ",28147319620,"8013BA954D255CE364DF3B392C6B162F080B6CB7CB7D73686411D37B44484014")=>at<7367&&group is "EXPEDITION" or "INCIDENT" or "PORTAL",
            ("BV1vqV6z4Eo6",29803286363,"AE289727FC37B92A820A758E5D997A7B0B9565EC0638F09E369C115369ADBAF1")=>at<6816&&group is "EXPEDITION" or "PORTAL" or "GUARD",
            ("BV17CVGzUEVm",29751381929,"CEE14AD06B40A518AF38BE88ABEE2E925908148F08C5892E6C00B9619492977C")=>at<8135&&group=="SHOP",
            ("BV1YDdmYzEoX",29348399190,"1A86BF11B778C3CFA4A5BC3C9BC6DCA20CD2837023652B53019FF9F2FF618A4F")=>at>=3036&&at<=7102.5&&group=="POLLUTION",
            ("BV1oiVJziEtZ",29764027858,"477FB4A718D0F5E8169D00E4FEFD24FF7F3C9D1CD4F3A319E4A7E5DFCAC19C87")=>at>=1126&&at<=1187&&group=="EXPEDITION",
            ("BV1EGxkzvEZg",32939183706,"3D211FEB63CC48B55E8032AEE86EB43E9D0CDC49BA2F4A0E7F74B2A06CF81197")=>group switch {
                "MANTRA"=>at is >=8 and <569 or 930 or 946,
                "PASSAGE"=>at is >=569.016 and <=779.5,
                _=>false
            },
            ("BV1SvtezeEnS",31596086689,"2B5F51EB189ED6B5FFFA7E15A20563BA2E41433F61F7ABEAD539885DDA8E74F4")=>at>=5100.6&&at<=5228&&group=="CHAIN",
            ("BV1pw411K7Mz",1336652834,"A62A5709CB51E2628A08C4A4A628F6FB466FCC9E1F4D588712703BB5AE954587")=>at>=5220&&at<=6354&&group=="TICKET",
            ("BV12w6BY4EsZ",27661501109,"7A3CC732BC15C972A23443BC1B0DBE955FBC3C31352FFC709602E857D45C85C0")=>at<6966&&group=="NET",
            ("BV1Eu4m1M7WN",1471742589,"401DE523EBC2D5ABBBD522842D17D5B611E98D6B129858D4C02BF1ACA839AF86")=>at<6719&&group=="HOPE",
            ("BV1114y1z7Mt",1213904823,"BF250D81F5009F471F6849D5BC96ED6731BE6A54667D01C68D4DE6C88B064966")=>at<6251&&group is "ZERO" or "REST" or "LOAN",
            _=>false};
        public string Url=>IceLessons.Source(bv,part,at);
    }
    internal record Index(string theme,string source,Cue[] entries,Example[] examples);
    static Example[] verified=Array.Empty<Example>();
    internal static IEnumerable<Example> Examples(string group){
        _=items.Value;
        return verified.Where(s=>s.group==group);
    }
    static readonly Lazy<Cue[]> items=new(()=>{
        try{
            var db=Catalog.Read<Index>("data/sami/scouting.json");
            if(db.theme!="sami"||db.source.Length!=64||db.entries.Length!=26||db.entries.Any(c=>c.body.Length==0||c.hint==null)||
                db.entries.Select(c=>(c.group,c.id)).Distinct().Count()!=26)return Array.Empty<Cue>();
            if(db.examples is {Length:220}&&db.examples.All(s=>s!=null&&s.Valid)&&
              db.examples.Select(s=>(s.bv,s.at)).Distinct().Count()==220)verified=db.examples;
            return db.entries;
        }catch(Exception e)when(e is IOException or JsonException or NullReferenceException or ArgumentException or UnauthorizedAccessException){return Array.Empty<Cue>();}
    });
    internal static Cue[] Select(string name)=>items.Value.Where(t=>t.name==name).ToArray();
    static string Clean(string s)=>new(s.Where(char.IsLetterOrDigit).ToArray());
    static readonly HashSet<string> Groups=new(){"失与得","先行一步","树篱之途","安全的角落","兴致盎然","不期而遇"};
    internal static string Heading(Box[] words,int w,int h){
        if(w<=0||h<=0)return "";
        var names=words.Where(q=>q.x>w*.70&&q.y/h is >.11 and <.195&&q.h/h is >=.027 and <.075&&q.w>0)
            .Select(q=>Clean(q.text)).Where(Groups.Contains).Distinct().ToArray();
        return names.Length==1?names[0]:"";
    }
    // A type alone is insufficient. Require a complete modifier and a second cue from the body.
    static bool Supports(string s,string body){
        string key=Clean(body);
        for(int i=0;i+7<=key.Length;i++)if(s.Contains(key.Substring(i,7),StringComparison.Ordinal))return true;
        return false;
    }
    internal static Cue? Parse(Box[] words,int width,int height,Box[]? close=null){
        string heading=Heading(words,width,height);
        if(heading=="")return null;
        string direct=Clean(string.Join("",words.Where(q=>q.x/width>.65&&q.y/height is >.20 and <.365)
            .OrderBy(q=>q.y).ThenBy(q=>q.x).Select(q=>q.text)));
        string near=close==null?"":Clean(string.Join("",close.OrderBy(q=>q.y).ThenBy(q=>q.x).Select(q=>q.text)));
        var pool=Select(heading);
        if(heading=="先行一步")return pool.FirstOrDefault(c=>direct.Contains(Clean(c.body)));
        bool Found(Cue e)=>e.hint!=""&&(direct.Contains(e.hint)||near.Contains(e.hint));
        var options=items.Value.Where(Found).ToArray();
        if(options.Length!=1||options[0].name!=heading||!Supports(direct,options[0].body))return null;
        return options[0];
    }
    internal static async Task<Cue?> Detail(BitmapSource img,Box[] raw){
        int w=img.PixelWidth,h=img.PixelHeight;
        var direct=Parse(raw,w,h);
        if(direct!=null)return direct;
        var label=Heading(raw,w,h);
        if(label==""||label==K.Scout||w<640||h<360)return null;
        var region=new CroppedBitmap(img,new Int32Rect((int)(w*.61),(int)(h*.14),(int)(w*.39),(int)(h*.37)));
        region.Freeze();
        return Parse(raw,w,h,await LocalVision.Read(region));
    }
    internal static Cue? Visible(Reading? r,Board? b){
        if(r?.ScoutPanel is not {} panel||b==null||r.Map==null||b.Signature()!=r.Map.Signature()||
            !b.nodes.Any(p=>!p.manual&&p.type==panel.name))return null;
        return panel;
    }
    internal static string Explain(Cue c)=>c.group switch{
        "SACRIFICE"=>c.id==0?"先留住结局必需品和队伍核心藏品，再看实际交换条件。":"先锁定准备宣告的两块板。检查要换出的板会不会打断当前组合。",
        "PORTAL"=>c.id switch{
            0=>"预留入境的 1 点抗干扰。按连续接战安排费用、生命和编队。结算看见补给再加点。",
            1=>"先看希望与交易需求。可能遇到不同事件，不能提前计入商店或失与得收益。",
            _=>"可优先核对店铺分路，先保留购物资金。具体布局看进境画面，无法据此锁定行商。"},
        "ENTERTAINMENT"=>c.id switch{
            0=>"先留下下一家商店想买的券钱，余款再考虑抽取。",
            1=>"把容错和下一战可能损失的生命单独留出来，核对抽取代价。",
            _=>"先预留已选路线上的纵移和入境费用，再看能否支付。"},
        "REST"=>c.id switch{
            0=>"上限和当前生命分开看，先核对实际增加量。",
            1=>"先比较能立即解锁关键技能的进阶人选。确认拿到免费进阶券后，仅看券上已经招募的人。",
            2=>"对照下一张券的希望缺口，不预支未到账的希望。",
            _=>"携带上限和战场可同时部署人数分开算。"},
        "EXPEDITION"=>"先付上移或下移的抗干扰，归队补给不能抵消当步开销。派出期间无法参战。进入新层或深埋迷境后核对归队，迷境内派出再回原层不能直接视为归队。不派时可比较 2 希望。若有路网选项，先看能否接下额外敌人。",
        _=>c.hint==""?"只有概述，无法确定具体选项。":c.id is 3 or 4?"按有战斗的分支备好队伍，先核对能否承担。":"先核对选项和代价。在事件结算前不计入资源。"};
}

public sealed partial class Shell {
    UIElement? ScoutLookup(string label,bool game){
        var choices=IceScouting.Select(label);
        if(choices.Length==0)return null;
        var answer=new Border();
        void Explain(IceScouting.Cue? info){
            if(info==null){answer.Child=null;return;}
            answer.Child=V(WrapText(info.body,12,Sub,M(0,4)),WrapText(IceScouting.Explain(info),12,Ink,M(0,4)));
        }
        var samples=IceScouting.Examples(choices[0].group).ToArray();
        if(label==KeyNodes.Scout||label==KeyNodes.Tree){
            var example=IceScouting.Examples("PASSAGE").Where(e=>e.at is 569.816 or 771 or 772.5 or 775 or 778 or 779.5).ToArray();
            if(example.Length==6)samples=samples.Concat(example).ToArray();
        }
        var body=V(T("全面勘察   /   手动对照",12,Mint,true),
            WrapText("6 点时可勘察下一步。使用「巡视」后，接近目标再核对。",12,Sub,M(0,3)));
        if(choices.Length>1){
            string[] values=choices.Select(x=>x.Label).Prepend("按游戏里的字句选择").ToArray();
            body.Children.Add(MarginOf(Pick(values[0],values,i=>Explain(i>0?choices[i-1]:null)),M(0,5)));
        }else Explain(choices[0]);
        body.Children.Add(answer);
        if(choices[0].group=="REST"){
            body.Children.Add(WrapText("实际三选一。拿到免费进阶券后，在本局抓位填券面人名，选「免费进阶」。",12,Ink,M(0,4)));
            body.Children.Add(MarginOf(Pill("按已招名单比较  ›",()=>OpenCoach(game,2),false,true,25,7),M(0,4)));
        }
        if(label==KeyNodes.Scout&&samples.Any(x=>x.cid==29764027858&&x.at==1160.967))
            body.Children.Add(WrapText("实录里极境 4 希望入队。上移花 1 点，派出后 10 人暂减至 9。归队时才进阶、回 1 点并带回 2 锭。奖励以本局为准。",12,Mint,M(0,6)));
        if(samples.Any(e=>e.group=="PASSAGE"&&e.at==778))
            body.Children.Add(WrapText("焰影苇草归队实录   /   作战上移到树篱，抗干扰 3 → 2。入迷境再花 1，归队才回 1，最终仍为 2。只有 1 点时别按这一条走。",12,Mint,M(0,6)));
        if(label==KeyNodes.Scout)body.Children.Add(MarginOf(Pill("在本局名单标记派遣  ›",()=>OpenCoach(game,1),false,false,26,7),M(0,6,0,1)));
        if(samples.Length>0){
            var witnesses=V();bool show=false;
            body.Children.Add(MarginOf(Pill("展开或收起实录   "+samples.Length+" 处",()=>{
                witnesses.Children.Clear();show=!show;
                if(!show)return;
                string clip="";
                foreach(var e in samples){
                    if(e.bv!=clip){
                        clip=e.bv;
                        witnesses.Children.Add(WrapText("N15  ·  "+clip,11,Mint,M(0,7,0,0)));
                    }
                    string when=AnnualStudy.Time(e.at);
                    witnesses.Children.Add(MarginOf(Pill("丶明久   "+when+"   ↗",()=>Link(e.Url,e.note),false,false,24,6),M(0,5)));
                    witnesses.Children.Add(WrapText(e.note,12,Sub,M(0,3)));
                }
            },false,true,24,6),M(0,6,0,0)));
            body.Children.Add(witnesses);
        }
        return Boxed(body,"#202F36",0,8,M(0,7));
    }
    static UIElement PanelNotice(IceScouting.Cue c)=>Boxed(V(
        T("本帧勘察   /   "+c.name,12,Mint,true),
        WrapText(c.hint==""?c.body:c.hint,13,Ink,M(0,3)),WrapText("请按游戏右侧面板核对。此处不自动指定格位。",11,Sub,M(0,3))),
        "#193B3F",0,9,M(0,0,0,7));
}

