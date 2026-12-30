namespace Tide;

// Call after IceReading.Detect and any same-frame scouting pass, before
// confirmation. A detail heading can enter the caption OCR as a final column.
// Do not collapse repeated names by themselves or treat a panel as a reveal.
internal static class SamiEventGuard {
    static bool EventName(string text)=>text is "树篱之途" or "失与得" or "先行一步" or
        "安全的角落" or "兴致盎然" or "不期而遇" or "迷雾重重" or "得偿所愿";
    static string Clean(string text)=>string.Concat(text.Where(char.IsLetterOrDigit));

    internal static Reading Apply(Reading read){
        if(read.Map is not {template:"sami",source:"可见节点",auto:true,observed:false,rewrite:false,
            nodes.Count:>=3,inferred.Count:0,sweep:null,atlas:null} b||
           !b.Valid()||b.nodes.Any(n=>n.manual)||read.Width<=0||read.Height<=0||
           read.Match!=null||read.Event!=""||read.Held!=null||read.Shop!=null)return read;

        // The detector sorts by column. Only discard a *whole*, isolated
        // last column of one, so every surviving index, row and edge is stable.
        int last=b.nodes.Count-1;
        var tail=b.nodes[last];
        if(b.edges.Count==0){
            // The scouted trader heading sits higher than ordinary events.
            // A scouted drawer is not a new location in the separate region.
            if(b.floor!=8||tail.current||tail.type!="诡意行商"||tail.x is <.72 or >.9||tail.y is <.09 or >.17||
               b.nodes.Take(last).Any(n=>n.x>=.61||n.col==tail.col)||
               b.ScoutSight?.Any(icon=>Math.Abs(icon.x/1280d-tail.x)<.05)==true)return read;
            bool At(Box t,double x,double y,double x2,double y2){
                double cx=(t.x+t.w*.5)/read.Width,cy=(t.y+t.h*.5)/read.Height;
                return cx>=x&&cx<=x2&&cy>=y&&cy<=y2;
            }
            bool Caption(Box t,Spot n)=>SamiVision.Caption(t.text)==n.type&&
                Math.Abs((t.x+t.w)/read.Width-.079-n.x)<.027&&Math.Abs((t.y+t.h*.5)/read.Height-.063-n.y)<.025;
            if(!read.Words.Any(t=>At(t,.72,.14,.94,.23)&&t.h/read.Height is >=.032 and <=.048&&Caption(t,tail))||
               !read.Words.Any(t=>At(t,.65,.19,.85,.32)&&Clean(t.text)=="勘察结果")||
               !read.Words.Any(t=>At(t,.76,.50,.98,.80)&&Clean(t.text) is "出发前往" or "出发湔往" or "之前往")||
               !b.nodes.Take(last).Any(n=>n.type==tail.type&&read.Words.Any(t=>t.x/read.Width<.61&&
                   t.h/read.Height is >=.012 and <=.029&&Caption(t,n))))return read;
            return read with{Map=null,Frame=null,Message="行商勘察详情 · 等待地图恢复"};
        }
        if(!EventName(tail.type)||tail.current||tail.x is <.70 or >.91||tail.y is <.16 or >.25||
           b.nodes.Take(last).Any(p=>p.x>=tail.x-.105||p.col==tail.col)||
           b.edges.Any(e=>e.Contains(last))||
           read.ScoutPanel is {} panel&&panel.name!=tail.type)return read;
        if(b.ScoutSight?.Any(icon=>Math.Abs(icon.x/1280d-tail.x)<.05&&
            Math.Abs((142+icon.row*60.5)/720d-tail.y)<.05)==true)return read;

        double w=read.Width,h=read.Height;
        double Y(Box q)=>(q.y+.5*q.h)/h;
        // Same coordinate transform as IceReading.Detect. A left caption
        // may have been nudged to its detected icon. The heading must not.
        bool Fits(Box q,Spot n,double limit)=>Math.Abs((q.x+q.w)/w-.079-n.x)<limit&&
            Math.Abs(Y(q)-.063-n.y)<limit;
        var right=read.Words.Where(q=>q.x/w>.65&&Y(q) is >.08 and <.87).ToArray();
        if(!right.Any(q=>(q.x+q.w*.5)/w is >.76 and <.97&&Y(q) is >.48 and <.82&&
            (Clean(q.text) is "出发前往" or "出发湔往")))return read;
        var titles=right.Where(q=>q.x/w>.70&&q.y/h is >.18 and <.26&&q.h/h is >=.032 and <=.047&&
            EventName(SamiVision.Caption(q.text))).ToArray();
        if(titles.Length==0||titles.Any(q=>SamiVision.Caption(q.text)!=tail.type||!Fits(q,tail,.016)))return read;
        if(right.Any(q=>q.h/h is >=.012 and <=.030&&SamiVision.Caption(q.text)==tail.type&&
            Fits(q,tail,.035)))return read;
        bool info=right.Any(q=>Y(q)<.55&&Clean(q.text).Equals("INFO",StringComparison.OrdinalIgnoreCase));
        bool description=right.Any(q=>Y(q)>Y(titles[0])+.024&&Y(q)<.56&&
            q.text.Count(c=>c is >= '\u4e00' and <= '\u9fff')>=8);
        if(!info&&!description&&read.ScoutPanel==null)return read;

        bool LeftWitness(int i){
            var n=b.nodes[i];
            return n.x<.64&&n.type==tail.type&&b.edges.Any(e=>e[0]!=e[1]&&e.Contains(i))&&
                read.Words.Any(q=>q.x/w<.64&&q.h/h is >=.012 and <=.030&&q.h*1.3<titles[0].h&&
                    SamiVision.Caption(q.text)==n.type&&Fits(q,n,.04));
        }
        if(!Enumerable.Range(0,last).Any(LeftWitness))return read;

        var map=new Board{
            template=b.template,source=b.source,auto=b.auto,ok=b.ok,floor=b.floor,time=b.time,
            gold=b.gold,ScoutSight=b.ScoutSight,meters=b.meters,savedGold=b.savedGold,
            resources=new(b.resources),auditVersion=b.auditVersion,message=b.message,
            nodes=b.nodes.Take(last).Select(n=>new Spot{
                x=n.x,y=n.y,row=n.row,col=n.col,type=n.type,current=n.current
            }).ToList(),
            edges=b.edges.Select(e=>e.ToArray()).ToList()
        };
        return read with{Map=map,Message=read.Message.Replace($"{b.nodes.Count} 处可见节点",$"{last} 处可见节点")};
    }

    // Synthetic OCR boxes and topology only. Does not load a catalog, open a
    // window, invoke OCR or access a journal. Usable in a plain test process.
    internal static void Run(Action<bool,string> check){
        const string hedge="树篱之途";
        var title=new Box(hedge,1505,242,178,44);
        var small=new Box(hedge,650,360,110,25);
        var other=new Box("紧急作战",650,540,110,25);
        var go=new Box("出发前往",1620,628,150,40);
        var info=new Box("INFO.",1480,184,106,28);
        var body=new Box("枝条旁，叶片外，未探之地就在身边。",1390,338,485,28);
        var all=new[]{title,small,other,go,info,body};
        Reading Make(params Box[] words){
            var b=new Board{template="sami",auto=true,ok=true,source="可见节点",floor=1,gold=16,
                nodes=new(){
                    new Spot{x=.3168,y=.2819,type=hedge,current=true},
                    new Spot{x=.3168,y=.4486,type="紧急作战",row=1},
                    new Spot{x=.7976,y=.1814,type=hedge,col=1}
                },edges=new(){new[]{0,1}}};
            return new Reading(b,null,false,"3 处可见节点",words,Array.Empty<Item>(),1,1920,1080);
        }
        bool Keeps(Reading r)=>ReferenceEquals(r,Apply(r));
        var merchant=Make(new Box("诡意行商",651,540,105,24),new Box("诡意行商",1508,181,168,41),
            new Box("勘察结果",1312,251,79,19),new Box("之前往",1673,684,99,49)) with{Floor=8};
        var photo=merchant.Map!;photo.floor=8;photo.edges.Clear();
        photo.nodes[1].type=photo.nodes[2].type="诡意行商";photo.nodes[2].y=.124;
        check(Apply(merchant).Map==null&&photo.nodes.Count==3&&Keeps(merchant with{Words=merchant.Words.Take(3).ToArray()}),
            "萨米勘察 · 无路线行商大标题不作为第二位商人，证据不足保留原图");
        photo.edges.Add(new[]{1,2});check(Keeps(merchant),"萨米勘察 · 有连线的两位行商保留");
        var original=Make(all);
        var clean=Apply(original);
        check(clean.Map is {nodes.Count:2,edges.Count:1,gold:16} m&&m.nodes[0].type==hedge&&
            m.nodes[0].current&&m.nodes[1].type=="紧急作战"&&m.edges[0].SequenceEqual(new[]{0,1})&&
            original.Map?.nodes.Count==3&&clean.Words==original.Words&&clean.Event==""&&Keeps(clean),
            "萨米详情 · 仅去除孤立大标题，保留真实同名节点、位置与竖线");
        var scaled=Make(all.Select(q=>q with{x=q.x*2,y=q.y*2,w=q.w*2,h=q.h*2}).ToArray())
            with{Width=3840,Height=2160};
        check(Apply(scaled).Map?.nodes.Count==2&&Apply(Make(title,small,other,go,body)).Map?.nodes.Count==2,
            "萨米详情 · 比例缩放及右侧正文佐证");
        var alt=Make(new Box(hedge,1508,242,168,40),small,other,new Box("出发湔往",1624,625,148,39),
            new Box("INFO",1311,334,27,9),new Box(body.text,1307,354,368,21));
        alt.Map!.nodes[2].x=.7939;alt.Map!.nodes[2].y=.1796;
        check(Apply(alt).Map?.nodes.Count==2&&Keeps(Make(title,small,other,go with{text="出发湔往"})),
            "萨米详情 · 允许按钮错字，仍需说明文字佐证");
        check(Keeps(Make(title,small,other))&&Keeps(Make(title,small,other,go))&&
            Keeps(Make(title,small,other,body,info))&&Keeps(Make(title,other,go,info,body)),
            "萨米详情 · 同名或部分界面文字不足以删点");
        var connected=Make(all);connected.Map!.edges.Add(new[]{0,2});
        var visible=Make(all);visible.Map!.ScoutSight=new[]{new NodeSight.Icon(1021,0,hedge,915,182)};
        var shifted=Make(all);shifted.Map!.nodes[2].x=.83;
        var fog=Make(all);fog.Map!.nodes[2].type="诡秘的预感";
        check(Keeps(connected)&&Keeps(visible)&&Keeps(shifted)&&Keeps(fog)&&
            Keeps(Make(title,small,other,go,info,small with{x=1573,y=252}))&&
            Keeps(Make(title with{h=25},small,other,go,body,info)),
            "萨米详情 · 连线、图标、错位、问号及普通字号都不删");
    }
}
