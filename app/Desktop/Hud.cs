using System.Windows.Media.Animation;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
namespace Tide;
public sealed partial class Shell{
    static readonly string[] dockOrder={"TOMIMI","路标 Wiki","藏品","地图","备忘录","计算器","设置"};
    void TogglePanel(string name){
        mode=mode==name?"":name;heldFilter="";hudMap=null;RefreshHud();
    }
    FrameworkElement DockButton(string text,Action cb,bool hovered,Action<string> announce,Func<string,int> approach){
        bool selected=mode==text;
        var btn=Named(B("",cb,Skin.Header,Ink,36,null,0),text);
        btn.Width=42;btn.Focusable=false;btn.Margin=M(2,0);
        btn.BorderThickness=M(0,0,0,2);
        var surface=new Grid{Width=42,Height=36,IsHitTestVisible=false,ClipToBounds=true};
        var face=V2.Glyph(text,false,21);var focus=V2.Glyph(text,true,21);
        face.HorizontalAlignment=focus.HorizontalAlignment=HorizontalAlignment.Center;
        face.VerticalAlignment=focus.VerticalAlignment=VerticalAlignment.Center;
        var paint=new Border{Background=C(Skin.Accent),Child=focus,Height=34,VerticalAlignment=VerticalAlignment.Top};
        surface.Children.Add(face);surface.Children.Add(paint);
        // A clipped wipe keeps both glyphs on the same pixel as focus travels.
        var curtain=new ScaleTransform(hovered||selected?1:0,1,21,0);
        paint.Clip=new RectangleGeometry(new Rect(0,0,42,34)){Transform=curtain};
        btn.Content=surface;
        void Highlight(bool on,bool play){
            bool lit=on||selected;
            if(btn is TraceButton animated)animated.OnLight=lit;
            btn.BorderBrush=C(lit?Skin.Banner:ExpeditionSkin.Alpha(Skin.Second,"55"));
            int from=on?approach(text):0;
            if(on&&curtain.ScaleX<.01)curtain.CenterX=from==0?21:from>0?0:42;
            Transit.Toward(curtain,ScaleTransform.ScaleXProperty,lit?1:0,play?lit?135:96:0);
            Transit.Fade(paint,lit?1:0,play?lit?74:97:0);
            Transit.Fade(face,lit?0:1,play?lit?142:69:0);
            if(on)announce(text);
        }
        btn.MouseEnter+=(_,_)=>Highlight(true,true);
        btn.MouseLeave+=(_,_)=>{Highlight(false,true);announce("");};
        Highlight(hovered,false);
        if(!testing&&!dockVisible&&Transit.Animate)
            Transit.Enter(surface,true,-9,153,true,Array.IndexOf(dockOrder,text)*13);
        return btn;
    }
    (string,int) lastSupportCue=("",-1);
    static void OnSupportLoaded(object sender,RoutedEventArgs e){
        if(sender is not TraceButton key)return;
        key.Loaded-=OnSupportLoaded;
        key.Signal();
    }
    // Other tools (including the note editor) also mount this badge.
    // Replace just its child instead of rebuilding the active tool.
    sealed class DockStatus : Border {
        internal Action<string> Explain=_=>{};
        internal Action? SyncStage;
    }
    WeakReference<DockStatus>? dockStatus;
    void SyncDockStage(){
        if(dockStatus is {} reference&&reference.TryGetTarget(out var holder))holder.SyncStage?.Invoke();
    }
    void UpdateDockStatus(){
        if((!floating&&!previewHud)||dockStatus is not {} reference||!reference.TryGetTarget(out var holder))return;
        var normal=DockLegend(out holder.Explain);
        holder.Child=HeldLegend(normal);
    }
    FrameworkElement QuickDock(string hover="")=>BuildDock(hover,false);
    FrameworkElement BuildDock(string hover,bool mounted){
        var line=H();line.HorizontalAlignment=HorizontalAlignment.Right;
        var holder=new DockStatus();
        if(mounted)dockStatus=new(holder);
        var legend=DockLegend(out holder.Explain);
        if(!testing&&!dockVisible)Transit.Enter(legend,true,-11,165);
        holder.Child=HeldLegend(legend);
        line.Children.Add(holder);
        if(!run.Done){
            var cue=Named(B("",()=>OpenEndings(0,true),Skin.Header,Skin.Light,36,null,9),"结局路线");
            cue.Width=412;cue.Focusable=false;cue.Margin=M(3,0,6);
            string scenario=LiveVariant();
            if(scenario!=""){
                cue.Width-=141;
                var button=VariantKey(scenario,true,VariantCaption(scenario));
                button.Height=36;button.Width=136;button.Margin=M(0,0,5);line.Children.Add(button);
                if(gameVariant is {Extra:>0,ManualExtra:false} live&&live.Stage.id==scenario&&
                    (live.Storm||scenario is "ro3_n_4_7" or "ro3_e_4_7")){
                    button.ToolTip=live.Brief+" · 打开核对，手选优先";
                    if(!testing&&Transit.Animate&&lastSupportCue!=(scenario,live.Extra)){
                        lastSupportCue=(scenario,live.Extra);
                        if(button is TraceButton alert)alert.Loaded+=OnSupportLoaded;
                    }
                }
            }
            cue.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            var hint=EndingSummary();
            cue.ToolTip=hint;
            cue.Content=Left(T("结局  ›    ",13,Skin.Accent,true),T(hint,13,endingHit!=null?Amber:Skin.Light));
            line.Children.Add(cue);
            var lunch=LunchKey(true);lunch.Width=96;lunch.Margin=M(0,0,9);line.Children.Add(lunch);
        }
        int previous=-1;
        long previousAt=0;
        int Approach(string text){
            var now=Environment.TickCount64;
            int index=Array.IndexOf(dockOrder,text);
            int direction=previous<0||now-previousAt>540?0:Math.Sign(index-previous);
            previous=index;previousAt=now;
            return direction;
        }
        foreach(string key in dockOrder){
            void Action(){
                switch(key){
                    case "TOMIMI":if(ShownStage() is Stage st)Tomimi(st);else OpenPage(1);break;
                    case "路标 Wiki":Link(Catalog.Sami||Catalog.Sarkaz||Catalog.Sui?"https://www.lubiao.wiki/":"https://www.lubiao.wiki/mechanisms/rogue_6");break;
                    case "设置":OpenPage(5);break;
                    default:if(Catalog.Sui&&key=="地图")gardenTab=0;if(Catalog.Sami&&key=="地图")iceTab=0;if(Catalog.Sarkaz&&key=="地图")storyTab=0;TogglePanel(key);break;
                }
            }
            line.Children.Add(DockButton(key,Action,key==hover,keyName=>holder.Explain(keyName),Approach));
        }
        if(!previewHud){
            var hide=B("",()=>ToggleFloating("鼠标"),"#DD91272A",Ink,36,"\uE8BB",0);
            hide.Width=36;hide.Focusable=false;hide.Margin=M(4);hide.ToolTip="收起小刻浮栏 · "+hotkey;
            System.Windows.Automation.AutomationProperties.SetName(hide,"收起小刻浮栏");
            line.Children.Add(hide);
        }
        var dock=V(line);dock.Width=1450;
        var owner=run;var theme=Catalog.Topic;bool preview=previewHud;
        bool Current()=>ReferenceEquals(owner,run)&&Catalog.Topic==theme&&preview==previewHud;
        FrameworkElement? stageLine=null;
        string? drawn=null;
        bool initialized=false;
        // Keep the calculator, note editor and other open panels intact.
        // Update the label and supplementary row when the confirmed stage changes.
        void SyncStage(){
            var stage=Current()&&!run.Done?ShownStage():null;
            if(initialized&&stage?.id==drawn)return;
            if(initialized&&Current()){
                var normal=DockLegend(out holder.Explain);
                holder.Child=HeldLegend(normal);
            }
            initialized=true;
            drawn=stage?.id;
            if(stageLine!=null){
                stageLine.IsEnabled=false;dock.Children.Remove(stageLine);stageLine=null;
            }
            if(stage==null)return;
            var note=NoteCue&&mode==""?MemoOnScreen():null;
            bool icons=!run.Done&&stage!=null&&stage.enemies.Length>0&&db.Setting("enemies","1")=="1";
            if(note!=null||icons){
                var row=H();row.HorizontalAlignment=HorizontalAlignment.Right;row.Margin=M(0,9);
                if(note!=null)row.Children.Add(JournalCue(note,true));
                double side=icons?Math.Min(36,(note!=null?1050d:1440d)/stage!.enemies.Length-6):36;
                if(icons)foreach(var n in stage!.enemies){
                    var brush=V2.ImageFor("icons/"+n.id);
                    var b=B("",()=>{
                        if(Current()&&!run.Done&&ReferenceEquals(stageLine,row)&&ShownStage()?.id==stage.id)
                            Link("https://prts.wiki/w/"+Uri.EscapeDataString(n.name));
                    },Bg,Ink,side,null,0);b.Width=side;b.Focusable=false;b.Tag=new CornerRadius(0);
                    b.Content=brush!=null?new Rectangle{Width=side-3,Height=side-3,Fill=new ImageBrush(brush){Stretch=Stretch.UniformToFill}}:V2.Picture(n.id,n.name,30);
                    b.Margin=M(3);b.ToolTip=stage.Label+"\n"+n.name+"   × "+n.Count+"    ↗ PRTS";
                    ToolTipService.SetInitialShowDelay(b,160);row.Children.Add(b);
                }
                stageLine=row;dock.Children.Add(row);
            }
        }
        if(mounted)holder.SyncStage=SyncStage;
        SyncStage();
        return dock;
    }
    FrameworkElement Sidebar(BoardView? view){
        var line=V();var btns=new Dictionary<string,Button>();
        void Project(string name){
            heldFilter=name;
            if(view!=null){view.Filter=name==""?filter:name;view.InvalidateVisual();}
            foreach(var kv in btns)kv.Value.Background=C(kv.Key==(name==""?filter:name)?Mint:"Transparent");
        }
        foreach(var name in new[]{"秘境行商","诡意行商","羽瞰点","失与得","不期而遇","安全的角落","得偿所愿","误入奇境","应急助力","紧急作战","作战","险路恶敌"}){
            var btn=V2.Flat(V2.Node(name,43),()=>{filter=filter==name?"":name;Project("");},name+"    悬停高亮，点击固定或取消",filter==name?Mint:"Transparent",6);
            btn.Tag=new CornerRadius(0);btn.Margin=M(0,3,0,3);
            btn.MouseEnter+=(_,_)=>Project(name);btn.MouseLeave+=(_,_)=>Project("");line.Children.Add(btn);btns[name]=btn;
        }
        var sc=Scroll(line);sc.VerticalScrollBarVisibility=ScrollBarVisibility.Hidden;sc.Height=305;
        sc.PreviewMouseWheel+=(_,e)=>{sc.ScrollToVerticalOffset(sc.VerticalOffset-61*Math.Sign(e.Delta));e.Handled=true;};
        var up=V2.Flat(I("\uE70E",11,V2.Snow),()=>sc.ScrollToVerticalOffset(sc.VerticalOffset-61),"上一项");
        var down=V2.Flat(I("\uE70D",11,V2.Snow),()=>sc.ScrollToVerticalOffset(sc.VerticalOffset+61),"下一项");
        return Boxed(V(up,sc,down),"#D110171C",0,6);
    }
    // In fullscreen, leave the game's pause and speed controls above the dock.
    const double InGameDockTop=88;
    bool dockVisible;
    Canvas Hud(string hover=""){
        var canvas=new Canvas{Width=1600,Height=900,ClipToBounds=true};
        var dock=BuildDock(hover,true);
        var dockTop=topSpace>0?6:InGameDockTop;
        var map=previewHud&&!Catalog.Sami?(Catalog.Sui?run.Map:Displayed):live;
        if(mode==""){
            lastLayer="";
            if(run.Done&&run.Cleared.HasValue){
                if(showNavigator&&!hideBento)V2.Put(canvas,SettlementBadge(),1324,topSpace>0?16:146);
            }
            else if(Catalog.Sui){GardenShortcuts(canvas,map);}
            else if(Catalog.Sarkaz){StoryShortcuts(canvas);}
            else if(Catalog.Sami){
                if(previewHud){
                    V2.Put(canvas,IceBackdrop(),0,0);
                    if(!example&&IceLatest(CurrentRegion)==null)V2.Put(canvas,FirstPreview(),566,325);
                }
                IceShortcuts(canvas);IceStops(canvas);
            }
            else if(map!=null){
                if(previewHud){
                    var baseMap=new BoardView(map){Filter=filter,Width=1600,Height=900};
                    V2.Put(canvas,baseMap,0,0);
                    var demoLayer=new Canvas{Width=1600,Height=900};V2.Put(canvas,demoLayer,0,0);
                    baseMap.Highlight=i=>{
                        if(i<0)return;
                        demoLayer.Children.Clear();var card=ClueCard(map,i,()=>demoLayer.Children.Clear(),840);
                        FloatAt(demoLayer,card,baseMap.Position(i),1600,840);
                    };
                    baseMap.MouseLeftButtonDown+=(_,_)=>demoLayer.Children.Clear();
                    V2.Put(canvas,BlackflowTools(baseMap),18,189);
                }else{
                    V2.Put(canvas,BlackflowTools(projected),18,189);
                }
            }
            else V2.Put(canvas,BlackflowTools(null),18,245);
            if(!previewHud)detailLayer=V2.Put(canvas,new Canvas{Width=1600,Height=900},0,0);
        }else{
            double w,h;UIElement body;
            switch(mode){
                case "结局":w=1130;h=616;body=EndingPage(true);break;
                case "参谋":w=1324;h=606;body=LunchPage(true);break;
                case "变局" when Catalog.Sami&&gameVariant!=null:w=1240;h=645;body=VariantPage(gameVariant,true);break;
                case "推演" when Catalog.Sami: w=1340;h=600;body=IceOverlayLab();break;
                case "藏品": w=1280;h=595;body=Catalog.Sui?GardenBag(true):Catalog.Sarkaz?StoryBag(true):Inventory(true);break;
                case "备忘录":
                    w=1150;h=460;var host=new Border();host.Child=FloatingNotes(Scene(),child=>host.Child=child);body=host;break;
                case "计算器": w=326;h=431;body=Calculator();break;
                default:w=1360;h=580;body=Catalog.Sui?GardenDesk(true):Catalog.Sarkaz?StoryDesk(true):Catalog.Sami?SamiPage(true):MapSheet(true);break;
            }
            double x=(1600-w)/2,y=(900-h)/2;
            if(topSpace==0&&dock is StackPanel {Children.Count:>1})
                y=Math.Max(y,dockTop+Extra+8);
            var plate=FlightPanel(body,mode);plate.Width=w;plate.Height=h;AnimateLayer(plate);
            V2.Put(canvas,plate,x,y);
            var close=B("",()=>TogglePanel(mode),"#D49A181D","#FFFFFF",34,"\uE8BB",0);
            close.Focusable=false;close.Width=40;close.ToolTip="关闭面板";close.Tag=new CornerRadius(0);
            System.Windows.Automation.AutomationProperties.SetName(close,"关闭面板");
            V2.Put(canvas,close,x+w+5,y);
        }
        if(topSpace>0){
            // Keep all game content and hover hit tests in client coordinates.
            // topSpace already represents whole screen pixels at this scale.
            // Rounding it again in 1600x900 design units shifts the map.
            var outer=new Canvas{Width=1600,Height=900+topSpace,ClipToBounds=true,UseLayoutRounding=false};
            V2.Put(outer,canvas,0,topSpace);
            canvas=outer;
        }
        dockVisible=true;
        V2.Put(canvas,dock,135,dockTop);
        return canvas;
    }
    FrameworkElement DemoHud(string hover=""){
        var layer=new Grid{Width=1600,Height=900,ClipToBounds=true,Background=C(Bg)};
        if(mode!="")layer.Children.Add(Catalog.Sui?GardenBackdrop():Catalog.Sarkaz?StoryBackdrop():Catalog.Sami?IceBackdrop():new BoardView(Displayed){Opacity=.47,IsHitTestVisible=false});
        layer.Children.Add(Hud(hover));
        var box=new Viewbox{Child=layer,Stretch=Stretch.Uniform};
        return Boxed(box,Bg,0);
    }
    void BackFromPreview(){
        if(!previewHud)return;
        if(mode.Length>0)TogglePanel(mode);else Demo();
    }
    internal void Demo(){
        if(previewHud){Nav(currentPage);return;}
        Off();previewHud=true;topSpace=0;DrawRail();RefreshHud();
        Say(example?"示例数据   ·   悬停节点或试用右上方的七个按钮。按 Esc 逐层返回。":"快捷栏预览   ·   使用本局数据，修改会保存。按 Esc 逐层返回。");
    }
    UIElement Calculator(){
        decimal acc=0;string display="0",op="";bool next=false;
        var line=T(display,31,Ink,true);line.TextAlignment=TextAlignment.Right;line.FontFamily=new FontFamily("Bahnschrift, Microsoft YaHei UI");
        var hint=T("",13,Sub);hint.TextAlignment=TextAlignment.Right;hint.Height=24;
        var keys=new UniformGrid{Columns=4,Rows=5};
        void Press(string key){
            try{
                var inv=System.Globalization.CultureInfo.InvariantCulture;
                if(key=="C"||display=="无法计算"){acc=0;display="0";op="";next=false;}
                else if(key=="⌫"){display=next||display.Trim('-').Length<=1?"0":display[..^1];}
                else if(char.IsDigit(key[0])||key=="."){
                    if(next){display="0";next=false;}
                    if(display.Length<15&&!(key=="."&&display.Contains('.')))display=display=="0"&&key!="."?key:display+key;
                }else{
                    decimal val=decimal.Parse(display,inv);
                    if(key is "%" or "±"){display=(key=="%"?val/100:-val).ToString(inv);next=false;}
                    else{
                        if(!next||op=="")acc=op switch{"+"=>acc+val,"−"=>acc-val,"×"=>acc*val,"÷"=>acc/val,_=>val};
                        display=Math.Round(acc,12).ToString(inv);op=key=="="?"":key;next=true;
                    }
                }
                hint.Text=op==""?"":acc.ToString(inv)+"  "+op;
            }catch(ArithmeticException){display="无法计算";hint.Text="按 C 清除";}
            line.Text=display;line.FontSize=display.Length>14?18:31;
        }
        foreach(var key in new[]{"C","±","%","÷","7","8","9","×","4","5","6","−","1","2","3","+","⌫","0",".","="}){
            bool opKey=key is "÷" or "×" or "−" or "+";
            string fill=key=="="?Mint:key=="C"?"#93252C":opKey?Slate:Lift;
            var b=B("",()=>Press(key),fill,Ink,48);
            b.Content=T(key,19,key=="="?Bg:opKey?Mint:Ink,true);b.Margin=new Thickness(2);b.Tag=new CornerRadius(0);keys.Children.Add(b);
        }
        var header=StyleKit.Left(new Border{Width=3,Background=C(Mint),Margin=M(2,1,8,1)},T("计算器",18,Ink,true));
        var readout=Boxed(V(hint,line),Bg,0,8,M(2,9,2,6));
        return Boxed(Area(V(header,readout),keys),StyleKit.Panel,0,16);
    }
}
