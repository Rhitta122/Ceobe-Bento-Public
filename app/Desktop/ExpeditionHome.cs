using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using static Tide.V2;
namespace Tide;
public sealed partial class Shell
{
    const int HomeIndex=6;
    readonly ExpeditionSkin Skin=ExpeditionSkin.Now;
    readonly DockPanel backdrop;
    bool motion,night,showNavigator;
    string lastSection="";
    internal bool OnHome=>currentPage==HomeIndex;
    readonly TraceLight trace;
    internal void RestoreTransitions(){
        Transit.Enabled=motion;
        if(!Transit.Animate)trace.Stop();
    }
    internal void TouchCue(FrameworkElement key,Point pt){
        if(!testing&&Transit.Animate&&key.IsDescendantOf(this)&&key.IsVisible)
            trace.Ping(key.TranslatePoint(pt,trace));
    }
    internal void RestoreSection(Shell previous){
        // Restore only a completed grant in this running app, never a pending request.
        omitBorder=previous.omitBorder&&!previous.askingBorder&&previous.testing==testing&&previous.example==example;
        int from=previous.currentPage==BentoIndex?HomeIndex:previous.currentPage;
        bool draft=from==0&&(previous.Skin.Id=="sami"&&previous.iceTab==4||previous.Skin.Id=="sarkaz"&&previous.storyTab==3||previous.Skin.Id=="sui"&&previous.gardenTab==2);
        bool coach=from==0&&(previous.Skin.Id=="sami"&&previous.iceTab==6||previous.Skin.Id=="sarkaz"&&previous.storyTab==4||previous.Skin.Id=="sui"&&previous.gardenTab==3);
        if(draft||coach){
            if(Catalog.Sami)iceTab=draft?4:6;
            if(Catalog.Sarkaz)storyTab=draft?3:4;
            if(Catalog.Sui)gardenTab=draft?2:3;
        }
        if(from!=currentPage||draft||coach)Nav(from);
        if(previous.previewHud){
            // Carry over the workspace only. No map, squad, trial or draft
            // data from a different expedition can enter this new journal.
            Demo();
            if(previous.mode is "地图" or "藏品" or "计算器" or "备忘录")
                TogglePanel(previous.mode);
        }
    }
    void RequestTopic(string next){
        if(closed)return;
        if(next==Catalog.Topic){CancelTheme();return;}
        if(busy){Say("正在读图，读取结束后可切换主题。");return;}
        if(memoDrafts.Count>0){Say("有未保存的笔记，请先保存或导出。");return;}
        if(!ExpeditionSkin.Keys.Contains(next))return;
        ThemeRequest=next;ChangeTheme?.Invoke();
    }
    bool ExpeditionKey(KeyEventArgs e){
        if(currentPage==LunchIndex&&e.Key==System.Windows.Input.Key.Escape&&!floating&&!previewHud){
            e.Handled=true;if(!e.IsRepeat)Nav(0);return true;
        }
        if(currentPage==BentoIndex&&e.Key==System.Windows.Input.Key.Escape&&!floating&&!previewHud){
            e.Handled=true;if(!e.IsRepeat)Nav(bentoFrom);return true;
        }
        if(Keyboard.FocusedElement is TextBoxBase||e.OriginalSource is TextBoxBase)return false;
        var key=e.Key==System.Windows.Input.Key.System?e.SystemKey:e.Key;
        bool ctrl=Keyboard.Modifiers==ModifierKeys.Control;
        if(ctrl&&key is System.Windows.Input.Key.D1 or System.Windows.Input.Key.D2 or System.Windows.Input.Key.D3 or System.Windows.Input.Key.D4){
            e.Handled=true;if(!e.IsRepeat)RequestTopic(ExpeditionSkin.Keys[(int)key-(int)System.Windows.Input.Key.D1]);return true;
        }
        if(Keyboard.Modifiers==ModifierKeys.Alt&&key==System.Windows.Input.Key.Home){
            e.Handled=true;if(!e.IsRepeat)OpenHome();return true;
        }
        if(Keyboard.Modifiers!=ModifierKeys.None)return false;
        if(key==System.Windows.Input.Key.T&&!floating){
            e.Handled=true;if(!e.IsRepeat)Demo();return true;
        }
        if(key==System.Windows.Input.Key.Escape&&!floating&&!previewHud&&!OnHome){
            e.Handled=true;if(!e.IsRepeat)OpenHome();return true;
        }
        return false;
    }
    void OpenHome(){if(!OnHome||previewHud)Nav(HomeIndex);}
    string AreaCaption=>run.Floor>0&&run.Floor<Catalog.Names.Length?Catalog.Names[run.Floor]:"尚未定位";
    string Stock(string name)=>run.HudStats.GetValueOrDefault(name,"—");
    string StockKey(){
        if(Catalog.Sarkaz)return run.Map?.MindMap?.Meter.Ideas?.ToString()??"—";
        if(Catalog.Sui)return GardenData.Ticket(run)?.ToString()??"—";
        if(!Catalog.Sami)return Stock("行动力");
        if(run.Map is Board m&&m.floor==run.Floor&&SignalFor(m) is (int n,true))return n.ToString();
        return Stock("抗干扰指数");
    }
    string MindBrief(){
        var meter=run.Map?.MindMap?.Meter;
        return (meter?.Weight?.ToString()??"—")+"/"+(meter?.Capacity?.ToString()??"—");
    }
    void MainRoute(){
        if(Catalog.Sami){iceArea=0;iceTab=0;}
        if(Catalog.Sarkaz)storyTab=0;
        if(Catalog.Sui)gardenTab=0;
        preview=null;Nav(0);
    }
    void MainDraft(){
        if(Catalog.Sami){iceTab=4;Nav(0);}
        else if(Catalog.Sarkaz){storyTab=3;Nav(0);}
        else if(Catalog.Sui){gardenTab=2;Nav(0);}
        else{bagTab=1;Nav(2);}
    }
    void GuideSwitch(){showNavigator=!showNavigator;db.Set("navigator",showNavigator?"1":"0");Nav(currentPage);}
    void SwitchSky(){night=!night;db.Set("aurora",night?"1":"0");Nav(currentPage);}
    static Button Named(Button b,string name,string? hint=null){
        AutomationProperties.SetName(b,name);
        if(hint!=null)b.ToolTip=hint;
        return b;
    }
    static TextBlock DisplayName(string text,double size,string ink){
        var t=T(text,size,ink,true);
        if(Catalog.Sarkaz||!Catalog.Sami)t.FontFamily=new FontFamily("Source Han Serif SC, Noto Serif SC, STZhongsong, SimSun, Microsoft YaHei UI");
        return t;
    }
    string Briefing(){
        if(run.Done)return run.Cleared switch{
            true=>"探索通关！博士，烤火鸡出炉啦！\n大鸡腿给你……那另一只归小刻！",
            false=>"挑战失败。咦，鸽子飞走了……\n博士，下次我们一起把它找回来吧！",
            null=>"本局已结算。可以回看路线和队伍，或从个人数据查阅往期探索。"};
        if(Catalog.Sui){
            if(run.Floor is 9 or 10)return "进了岁兽残识，先确认烛火与伺烛客。图上只标可见连线，未揭晓的格子会单独注明。";
            return StockKey()=="—"?"博士，先记下手里的票券。纵移要花 3 张，和重投通宝、刷新商店共用同一笔。":"进入指点迷津前先选好伺烛客。到筹谋时，附着品相和交换通宝的顺序会影响花费。";
        }
        if(Catalog.Sami){
            if(StockKey()=="0")return "抗干扰已经用尽。先看横向通路，纵移和进入深埋迷境都需要再核对。";
            if(run.Map!=null)return "沿实线前进，同列虚线可以纵移。\n纵移消耗 1 点抗干扰，进入迷境另算。";
            return "博士，切回萨米地图后我会核对纵向连线。没有确认的节点，会保留问号。";
        }
        if(Catalog.Sarkaz){
            if(run.Map==null)return "把当前格、下一列和思维负荷留在画面里。我会一起核对构想和路线。";
            return "先核对构想和思维负荷。纵移和刷新分别计费。\n价签不清时，先别把这条路算进去。";
        }
        return run.Map==null?"等地图出现后，我会标出当前位置。将鼠标移到节点上，可以查看候选和步数。":
            "悬停在节点上查候选，点左侧图标固定筛选。\n到零件箱查看总估价。";
    }
    FrameworkElement HomeStats(){
        var row=H();
        void Stat(string label,string value,string color){
            var s=V(T(label,13,Sub),T(value,22,color,true,M(0,4)));
            s.Width=114;row.Children.Add(s);
        }
        var mind=run.Map?.MindMap?.Meter;
        string mindTag=mind is {Weight:not null,Capacity:not null} m?"负荷 · "+m.Status:"思维负荷";
        Stat(Catalog.Sarkaz?mindTag:"希望",Catalog.Sarkaz?MindBrief():Catalog.Sui?GardenData.Hope(run)?.ToString()??"—":Stock("希望"),Catalog.Sarkaz?MindInk(mind??default):"#FFDA67");
        Stat(Skin.KeyResource,StockKey(),Mint);
        Stat("源石锭",(Catalog.Sui?GardenMarket.Ingots(run):run.Gold)?.ToString()??"—","#73E5BC");
        Stat("本局已招",run.Roster.Count+" 人",Ink);
        return row;
    }

    // Artwork is drawn in the same 1340 x 725 frame for all three expeditions.
    // These are static vectors; only the action that receives input moves.
    static System.Windows.Shapes.Path Cut(string geometry,string fill,double opacity=1){
        return new System.Windows.Shapes.Path{Data=Geometry.Parse(geometry),Fill=C(fill),Opacity=opacity,
            IsHitTestVisible=false,Stretch=Stretch.None};
    }
    static Border Slab(double w,double h,string color,double opacity=1)=>new Border{
        Width=w,Height=h,Background=C(color),Opacity=opacity,IsHitTestVisible=false};
    static TextBlock Headline(string text,double size,string color){
        var t=T(text,size,color,true);t.FontWeight=FontWeights.Bold;
        t.FontFamily=new FontFamily("Microsoft YaHei UI, Microsoft YaHei, SimHei");
        return t;
    }
    static FrameworkElement Mark(int i,double size,string tone){
        // Mountain, section, recruit, overlay, and a custom three-axis control.
        string path=i switch{
            0=>"F0 M0,77 L43,7 L53,24 L22,77 Z M33,77 L63,27 L94,77 Z M53,67 L63,49 L74,67 Z M6,84 H100 V89 H6 Z M80,0 L84,9 L94,13 L84,17 L80,27 L76,17 L66,13 L76,9 Z",
            1=>"F0 M0,23 L24,0 H78 L100,23 L82,23 L69,10 H31 L17,23 Z M0,77 L24,100 H78 L100,77 L82,77 L69,90 H31 L17,77 Z M8,50 L50,15 L92,50 L50,85 Z M25,50 L50,30 L75,50 L50,70 Z M39,50 L50,40 L61,50 L50,60 Z",
            2=>"F0 M6,10 H73 V23 H20 V78 H6 Z M28,31 H94 V93 H28 Z M42,79 L45,67 L56,62 L56,58 Q51,55 51,49 Q51,40 61,40 Q71,40 71,49 Q71,55 66,58 V62 L77,67 L80,79 Z",
            3=>"F0 M3,9 H97 V73 H3 Z M14,20 V62 H86 V20 Z M27,86 H43 V71 H57 V86 H74 V94 H27 Z M25,29 H44 V53 H25 Z M50,29 H75 V35 H50 Z M50,41 H70 V47 H50 Z",
            5=>"F0 M4,18 H31 L38,5 H63 L70,18 H96 V91 H4 Z M15,32 V79 H85 V32 Z M26,48 H44 L50,39 H57 L65,48 H75 V65 H65 L57,74 H50 L41,65 H26 Z M45,56 L53,64 L61,56 L53,48 Z",
            _=>"F0 M5,17 H22 V7 H42 V17 H95 V25 H42 V35 H22 V25 H5 Z M5,46 H60 V36 H80 V46 H95 V54 H80 V64 H60 V54 H5 Z M5,75 H32 V65 H52 V75 H95 V83 H52 V93 H32 V83 H5 Z"
        };
        var p=Cut(path,tone);p.Stretch=Stretch.Uniform;p.Width=p.Height=size;
        return p;
    }
    static void Notches(Canvas layer,double x,double y,int count,string color,double opacity){
        for(int i=0;i<count;i++)Put(layer,Cut("M0 7 L5 0 H9 L4 7Z",color,opacity),x+11*i,y);
    }
    Button DeckAction(string key,string label,string sub,int icon,Action tap,double width,double height,string fill,string ink,bool primary=false){
        var b=Named(B("",tap,fill,ink,height,null,0),key);
        b.Width=width;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        var plate=new Canvas{Width=width,Height=height,ClipToBounds=true,IsHitTestVisible=false};
        bool light=ink==Skin.InkOnAccent;
        string quiet=light?Skin.Deep:Alloy;
        b.Background=primary?ExpeditionSkin.Gradient("#FFFDF7",Skin.Banner,8):
            ExpeditionSkin.Gradient(InkAt(Skin.Tile,"FA"),InkAt(Skin.Deep,"F3"),27);
        if(primary){
            // Bespoke cartographic print. The bold arrow stays on the edge of the control.
            Put(plate,Cut("M0 145 L110 0 H160 L50 145Z M60 145 L170 0 H182 L72 145Z",Skin.Active,.085),width-322,0);
            var knot=Skin.Emblem(166,Skin.Active);knot.Opacity=.14;Put(plate,knot,width-253,-12);
            var accent=Put(plate,Cut("M0 141 L94 0 H180 V141 Z",Alloy),width-135,0);
            if(b is TraceButton first){first.BindEdge(accent,33);first.BindRelief(knot);}
            var arrow=Put(plate,Cut("M0 0 L22 23 L0 46 H11 L34 23 L11 0Z M28 0 L50 23 L28 46 H35 L58 23 L35 0 Z",Skin.InkOnAccent),width-79,46);
            if(b is TraceButton primaryButton)primaryButton.BindSymbol(arrow,7);
            Put(plate,Slab(1,84,ink,.27),115,27);
            var ordinal=Latin(run.Floor>0?run.Floor.ToString("00"):"—",51,ink);ordinal.Width=110;ordinal.TextAlignment=TextAlignment.Center;
            Put(plate,ordinal,3,21);
            var here=T(run.Floor>0?"当前区域":"待定位",14,ink,true);here.Width=110;here.TextAlignment=TextAlignment.Center;
            Put(plate,here,3,86);
            Put(plate,Headline(label,38,ink),142,27);
            Put(plate,Latin(sub,14,ink),145,85);
            Put(plate,Slab(width,3,Alloy),0,height-4);
            Put(plate,Slab(108,4,Skin.Active),0,height-4);
            Notches(plate,width-67,10,5,ink,.52);
        }else{
            var accent=Put(plate,Cut("M0 110 L69 0 H77 L8 110Z M14 110 L83 0 H155 V110Z",Alloy,.07),width-109,0);
            if(b is TraceButton second)second.BindEdge(accent,23);
            var emblem=Put(plate,Mark(icon,icon==4?37:43,Alloy),20,(height-(icon==4?37:43))*.5);
            if(b is TraceButton secondaryButton)secondaryButton.BindSymbol(emblem,3);
            Put(plate,Slab(1,44,ink,.26),79,height/2-22);
            Put(plate,Headline(label,icon==4?22:24,ink),96,height*.5-28);
            Put(plate,Latin(sub,12,quiet),98,height*.5+10);
            Put(plate,Slab(width,1,Alloy,.54),0,0);
            Put(plate,Slab(width,1,Alloy,.18),0,height-1);
            Put(plate,Cut("M0 0 L11 0 V11Z",quiet,.74),width-19,8);
            if(!light)Put(plate,Slab(3,26,Skin.Tab),0,height/2-13);
        }
        b.Content=plate;
        return b;
    }
    FrameworkElement ExpeditionHome(){
        var home=new Grid{ClipToBounds=true};
        var wash=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,.09)};
        void Stop(string a,double x)=>wash.GradientStops.Add(new GradientStop(C(ExpeditionSkin.Alpha(Skin.Deep,a)).Color,x));
        Stop("21",0);Stop("00",.24);Stop("36",.44);Stop("B8",.70);Stop("99",1);
        home.Children.Add(new Border{Background=wash,IsHitTestVisible=false});
        home.Children.Add(new Border{Background=ExpeditionSkin.Gradient("#00000000","#48071117",90),IsHitTestVisible=false});
        if(!testing&&Transit.Animate)home.Children.Add(new WeatherPlate(Skin));
        var art=new Canvas{Width=1340,Height=725};
        // Keep large glyphs visible when the scaled canvas is rendered offscreen.
        TextOptions.SetTextRenderingMode(art,TextRenderingMode.Grayscale);
        Put(art,Cut("M0 725 L335 0 H453 L118 725 Z M133 725 L468 0 H471 L136 725 Z",Skin.Deep,.135),390,0);
        var crest=Skin.Emblem(440,Skin.Banner);crest.Opacity=.057;Put(art,crest,848,-57);
        bool intro=!testing&&lastSection!="6.0"&&Transit.Animate;
        void Entry(FrameworkElement part,double x,double y,int step,double dx=40){
            Put(art,part,x,y);
            if(intro){
                if(part is Button||part.IsHitTestVisible)Transit.Reveal(part,true,163,step*21);
                else Transit.Enter(part,true,dx*.35,206,false,step*21);
            }
        }
        bool settled=showNavigator&&run.Done&&run.Cleared.HasValue;
        var special=settled&&!hideBento?BentoArt(run.Cleared):null;
        var sprite=special??(showNavigator&&CuteMode?(CurrentFace.Art??CeobeFace.For(Skin.Id).Art):null);
        var portrait=showNavigator?sprite??ExpeditionSkin.Artwork("guide-"+Skin.Id):null;
        if(sprite!=null){
            // Centre the visible silhouette over the briefing and align its feet to the card.
            double scale=Math.Min(436d/sprite.PixelWidth,438d/sprite.PixelHeight);
            var guide=new Image{Width=sprite.PixelWidth*scale,Height=sprite.PixelHeight*scale,
                Stretch=Stretch.Uniform,Source=sprite,IsHitTestVisible=false};
            RenderOptions.SetBitmapScalingMode(guide,BitmapScalingMode.HighQuality);
            AutomationProperties.SetName(guide,"小刻（刻俄柏）");
            Entry(guide,271-guide.Width/2,512-guide.Height,0,-10);
        }else if(portrait!=null){
            // Fit each illustration to the original tall slot without stretching the face.
            // The bottom of the coat passes behind the briefing. Keep hands above it.
            var guide=new Image{Width=642,Height=856,Stretch=Stretch.Uniform,Source=portrait,
                VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false};
            var edge=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
            edge.GradientStops.Add(new GradientStop(Colors.Transparent,0));
            edge.GradientStops.Add(new GradientStop(Colors.Black,.072));
            edge.Freeze();guide.OpacityMask=edge;
            RenderOptions.SetBitmapScalingMode(guide,BitmapScalingMode.HighQuality);
            AutomationProperties.SetName(guide,"小刻（刻俄柏）");
            Entry(guide,0,14,0,-10);
        }
        // Tall portraits extend to the top edge. Keep the controls left of both ears.
        var tools=new WrapPanel{MaxWidth=portrait!=null&&sprite==null?225:630};
        tools.Children.Add(Named(B(showNavigator?"隐藏向导":"显示向导",GuideSwitch,Skin.Surface,Ink,36,"\uE7B3"),"切换向导"));
        if(Catalog.Sami)tools.Children.Add(MarginOf(Named(B(night?"返回雪原":"极夜天幕",SwitchSky,Skin.Surface,Ink,36,"\uE708"),"切换萨米天幕"),M(4)));
        if(settled)tools.Children.Add(MarginOf(Named(B(hideBento?"结算表情":"日常形象",()=>{hideBento=!hideBento;Nav(HomeIndex);},Skin.Surface,Ink,36),"切换结算表情"),M(4)));
        if(sprite!=null&&special==null)tools.Children.Add(MarginOf(Named(B("换一张",NextFace,Skin.Surface,Ink,36,"\uE72C"),"小刻换一张"),M(4)));
        tools.Children.Add(MarginOf(BentoEntry(),M(4)));
        if(run.Done)tools.Children.Add(MarginOf(Named(B("新一局",NewRun,Skin.Banner,Skin.InkOnAccent,36),"结算后新一局"),M(4)));
        foreach(FrameworkElement action in tools.Children)action.Margin=M(0,0,4,4);
        Put(art,tools,26,23);
        var select=H();
        foreach(string id in ExpeditionSkin.Keys){
            var part=ExpeditionSkin.For(id);bool active=part==Skin;
            var ink=active?Alloy:Skin.Dim;
            var b=Named(B("",()=>RequestTopic(id),active?Skin.Tile:Skin.Surface,ink,46,null,0),"切换到"+part.Name,
                "切换肉鸽与独立记录 · Ctrl + "+(Array.IndexOf(ExpeditionSkin.Keys,id)+1));
            b.Width=151;b.Margin=M(0,0,3);
            var insignia=part.Emblem(23,active?ink:part.Accent);
            if(b is TraceButton selector&&!active)selector.BindSymbol(insignia,-3);
            b.Content=H(insignia,MarginOf(Latin("IS / "+part.Index,12,ink),M(6,1,6)),T(part.Name,15,ink,true));
            b.BorderThickness=M(0,0,0,active?2:1);b.BorderBrush=C(active?Alloy:ExpeditionSkin.Alpha(part.Ghost,"55"));
            select.Children.Add(b);
        }
        Put(art,select,666,23);
        Put(art,EndingBar(),666,78);
        bool resume=run.Map!=null||run.Steps.Count>0;
        var head=new Canvas{Width=606,Height=149};
        var index=Boxed(Latin(" IS  /  "+Skin.Index+" ",15,Skin.InkOnAccent),Skin.Banner,0,4);
        Put(head,index,0,0);
        Put(head,Latin(Skin.Subtitle,15,Skin.Light),90,4);
        var divider=LeafLine(Alloy);divider.Width=590;
        Put(head,divider,0,32);InkReveal(divider,intro);
        var title=Headline(Skin.Title,47,"#FFFDF9");title.Effect=Shade(5,2,.53);
        Put(head,title,-3,43);
        var level=Boxed(T(run.Difficulty<0?"难度未定":" N "+run.Difficulty+" ",15,Skin.InkOnAccent,true),Skin.Tab,0,3);
        var human=H(level,MarginOf(Skin.Emblem(22,Skin.Banner),M(15,0,6)),T(resume?AreaCaption:"集成战略",18,Ink,true),
          T(run.Stage==null?(resume?"   /   已有记录":"   /   等待探索"):"   /   "+run.Stage.Label,16,Skin.Light,false,M(7)));
        var context=new Viewbox{Child=human,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Width=555,Height=30,
            HorizontalAlignment=HorizontalAlignment.Left};
        Put(head,new Border{Width=590,Height=32,Child=context},0,116);
        Entry(head,679,129,0);
        Entry(DeckAction("进入探索地图",run.Done?"回看路线":resume?"继续探索":"探索地图",
            run.Done?"EXPLORE    /    REVIEW":example?"EXPLORE    /    DEMO":resume?"EXPLORE    /    CONTINUE":"EXPLORE    /    MAP",
            0,MainRoute,613,137,"#F1F3F2",Skin.InkOnAccent,true),666,295,1);
        string option=Catalog.Sami||Catalog.Sarkaz||Catalog.Sui?"抓位参考":"零件箱";
        var row=H(DeckAction("进入关卡",Catalog.Sami?"关卡推演":"关卡资料","STAGE",1,()=>Nav(1),303,95,Skin.Surface,Skin.Light),
            MarginOf(DeckAction("进入"+option,option,Catalog.Sami||Catalog.Sarkaz||Catalog.Sui?"RECRUIT":"PARTS",Catalog.Sami||Catalog.Sarkaz||Catalog.Sui?2:5,MainDraft,303,95,Skin.Surface,Skin.Light),M(7)));
        Entry(row,666,440,2);
        var low=H(DeckAction("预览浮栏","预览浮栏","OVERLAY    /    T",3,Demo,303,86,Skin.Surface,Skin.Light),
            MarginOf(DeckAction("进入设置","设置","SETTINGS",4,()=>Nav(5),303,86,Skin.Surface,Skin.Light),M(7)));
        Entry(low,666,543,3);
        var notes=new Canvas{Width=489,Height=196};
        Put(notes,new Border{Width=476,Height=107,Background=ExpeditionSkin.Gradient(Skin.Deep,InkAt(Skin.Canvas,"EB"),8)},0,23);
        Put(notes,Slab(476,1,Alloy,.9),0,23);
        Put(notes,Cut("M0 0 H132 L112 35 H0Z",Alloy),0,0);
        Put(notes,Headline(portrait!=null?"小刻":"探索简报",19,Skin.InkOnAccent),17,3);
        Put(notes,Cut("M0 0 H3 V35 H0Z",Skin.InkOnAccent,.6),7,0);
        Put(notes,Latin("N A V I G A T O R",12,Skin.Light),143,31);
        Put(notes,T(example?"独立演示":"本局记录",13,Skin.Dim),397,29);
        var body=WrapText(Briefing(),15.5,Skin.Light);body.Width=438;body.LineHeight=25;
        Put(notes,body,19,61);
        Put(notes,Slab(476,1,Alloy,.65),0,129);
        Put(notes,Slab(476,68,ExpeditionSkin.Alpha(Skin.Deep,"EF")),0,130);
        Put(notes,HomeStats(),22,138);
        Put(notes,Slab(476,1,Alloy,.52),0,198);
        for(int i=1;i<=3;i++)Put(notes,Slab(1,33,Skin.Light,.22),i*114+4,148);
        Entry(notes,33,485,2,-15);
        var view=new Viewbox{Stretch=Stretch.Uniform,Child=art};home.Children.Add(view);
        return home;
    }
}
