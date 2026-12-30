using static Tide.V2;
using System.Windows.Automation;
namespace Tide;
public sealed partial class Shell
{
    // In a battle or unknown view the quick bar must never suggest that an
    // archived map's resource count has been seen in the live frame.
    string LiveFieldNotice{
        get{
            if(Catalog.Topic!="blackflow"||run.Done||previewHud||mode!=""||
               !lastFrameIsGame||sizeNotice!=null||reading==null)return "";
            if(reading.PartsAlert)return PartsOverload.Label(reading);
            if(reading.MovementObscured)return "路线未读全 · 等移动提示消失";
            return reading.MovementPanel?"选择移动方式 · 地图暂不更新":"";
        }
    }
    string Sightline(){
        if(LiveFieldNotice is {Length:>0} warning)return warning;
        if(run.Done)return "第 "+run.Id+" 局   /   "+Outcome(run);
        if(ShownStage() is Stage s&&(!previewHud||mode=="推演"))return s.name+"  /  "+s.kind;
        var b=previewHud?run.Map:live;
        if(Catalog.Sui&&b?.Garden is {} g)return GardenData.Area(b.floor)+(b.floor>8?"   烛火 "+(GardenData.Candle(run,b)?.ToString()??"—"):"   票券手记 "+(GardenData.Ticket(run)?.ToString()??"—"));
        if(b==null)return previewHud?(Catalog.Sami||Catalog.Sui?"尚未读取地图":"示意图 · 非本局"):mode==""?"等待画面":"本局工具";
        if(Catalog.Sarkaz&&b.MindMap!=null){
            var value=b.MindMap.Meter;
            return "构想 "+(value.Ideas?.ToString()??"—")+"   负荷 "+(value.Weight?.ToString()??"—")+"/"+(value.Capacity?.ToString()??"—");
        }
        if(Catalog.Sami){
            var (digit,agreed)=SignalFor(b);
            int? wallet=run.AutoNumber("抗干扰指数");
            int? signal=agreed?digit:(previewHud||digit==wallet?wallet:null);
            return signal!=null?"图示抗干扰   "+signal:"手记抗干扰   "+(LiveWallet.Manual(run,"抗干扰指数")??"—");
        }
        return (run.Auto("行动力")!=null&&LiveWallet.Manual(run,"行动力")==null?"图示行动力  ":"手记行动力  ")+Stock("行动力")+"   零件  "+run.Bag.Count(g=>g.type=="零件");
    }
    Border DockLegend(out Action<string> announce){
        var tint=Skin.Accent;
        string initial=Sightline();
        var text=T(initial,14,Ink,true);
        var prefix=T(Skin.Name,13,tint,true,M(9,0,10));
        var band=StyleKit.Left(H(Skin.Emblem(20),prefix),new Viewbox{Child=text,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left});
        var frame=new Grid();
        frame.Children.Add(band);
        var end=Cut("M0 36 L22 0 H26 L4 36Z M9 36 L31 0 H33 L11 36Z",tint,.28);
        end.HorizontalAlignment=HorizontalAlignment.Right;end.Margin=M(0,0,-8);frame.Children.Add(end);
        var outer=Boxed(frame,Skin.Header,0,0,M(0,0,4));
        outer.BorderBrush=C(Skin.Tab);outer.BorderThickness=M(3);outer.Padding=M(10,0,9);outer.Height=36;
        outer.Width=Catalog.Sami?242:Catalog.Sarkaz?275:310;outer.IsHitTestVisible=false;
        announce=key=>{
            text.Text=key==""?initial:key=="TOMIMI"?"关卡资料  ↗":key=="路标 Wiki"?"路标 Wiki  ↗":
                (key==mode?"收起  /  ":"打开  /  ")+key;
            text.Foreground=C(key==""?Ink:Skin.Banner);
            // Only animate the explanatory text. The seven hit targets never move.
            if(key!=""&&!testing)Transit.Enter(text,true,4,110,true);
        };
        return outer;
    }
    FrameworkElement ThemedShortcut(UIElement icon,string label,Action tap,bool first,bool active=false){
        var b=B("",tap,active?Skin.Accent:first?Skin.Ribbon:Skin.Overlay,Ink,36,null,0);
        b.Content=H(icon,T(label,13.5,active?Bg:Ink,true,M(7)));
        b.Width=93;b.HorizontalContentAlignment=HorizontalAlignment.Left;
        b.Padding=M(9,0);b.Margin=M(0,1,0,1);b.Focusable=false;
        b.BorderBrush=C(first?Skin.Tab:ExpeditionSkin.Alpha(Skin.Second,"66"));
        b.BorderThickness=M(first?3:1,0,0,1);b.ToolTip=Skin.Name+"    /    "+label;
        AutomationProperties.SetName(b,label);return b;
    }
    static Border FlightPanel(UIElement child,string action){
        var skin=ExpeditionSkin.Now;
        var g=new Grid();
        g.Children.Add(new Border{Background=skin.Art(),Opacity=.17,IsHitTestVisible=false});
        g.Children.Add(new Border{Child=child});
        var corner=Cut("M0 0 H44 L33 11 H26 L33 4 H0 Z M40 4 H44 L37 11 H33 Z",skin.Tab);
        corner.VerticalAlignment=VerticalAlignment.Top;corner.HorizontalAlignment=HorizontalAlignment.Right;
        g.Children.Add(corner);
        var plate=Boxed(g,skin.Overlay,0,0);
        plate.BorderBrush=C(skin.Tab);plate.BorderThickness=M(0,2,0,0);
        AutomationProperties.SetName(plate,skin.Name+" · "+action);
        return plate;
    }
    string lastLayer="";
    void AnimateLayer(FrameworkElement plate){
        string section=mode+"."+((mode=="地图")?(Catalog.Sami?iceTab:Catalog.Sarkaz?storyTab:Catalog.Sui?gardenTab:0):mode=="藏品"?bagTab:0);
        Transit.Reveal(plate,!testing&&section!=lastLayer,143);lastLayer=section;
    }
    FrameworkElement FirstPreview(){
        var buttons=H(Named(B("打开独立演示",OpenExample,Skin.Accent,Skin.InkOnAccent,38,null,16),"空档演示"),
            MarginOf(Named(B("导入截图",Import,Lift,Ink,38,null,15),"空档导入"),M(7)),
            MarginOf(Named(B("返回",Demo,Lift,Ink,38,null,15),"空档返回"),M(7)));
        var guide=V(H(Skin.Emblem(24),T("浮栏预览",17,Mint,true,M(8)),T("TAB    /    "+Skin.Name,13,Sub,false,M(14))),
            Gap(15),T("尚未读到本局地图",25,Ink,true),Gap(9),
            WrapText("打开独立演示可试用竖向通路和密文板。已有萨米截图时，直接拖进窗口即可。",15,Sub),Gap(20),buttons);
        var outer=Boxed(guide,Skin.Surface,0,23);outer.Width=468;
        outer.BorderBrush=C(Skin.Accent);outer.BorderThickness=M(3);
        return outer;
    }
    FrameworkElement BlackflowTools(BoardView? map){
        var stack=V();
        void Choose(int tab){bagTab=tab;TogglePanel("藏品");}
        stack.Children.Add(ThemedShortcut(Skin.Emblem(17),"零件箱",()=>Choose(1),true));
        stack.Children.Add(ThemedShortcut(FieldIcon(4,16,Ink),"队伍",()=>Choose(2),false));
        if(map==null)return stack;
        var filters=Sidebar(map);filters.HorizontalAlignment=HorizontalAlignment.Left;
        stack.Children.Add(MarginOf(filters,M(0,6)));
        return stack;
    }
}
