using static Tide.V2;
namespace Tide;

public sealed partial class Shell
{
    // Shared navigation for the four map desks, independent from the in-game
    // projection and independent from the difficulty and resource controls.
    static string Alloy=>Catalog.Topic switch {
        "sami"=>"#BCE4F3","sarkaz"=>"#F3BD90","sui"=>"#ECD39C",_=>"#DBC997"
    };
    FrameworkElement MapIdentity(string name){
        var stamp=Skin.Emblem(25,Alloy);
        var title=T(name,18,Skin.Light,true);
        var issue=Latin("IS  "+Skin.Index,11,Alloy);
        var line=new Border{Height=17,Width=1,Background=C(ExpeditionSkin.Alpha(Alloy,"76")),Margin=M(13,0,1,0)};
        var hdr=H(stamp,MarginOf(title,M(7)),MarginOf(issue,M(7,3)),line);
        hdr.VerticalAlignment=VerticalAlignment.Center;return hdr;
    }
    Button MapTab(string label,Action click,bool active,int height=32,int pad=10){
        string tint=active?Skin.Banner:Skin.Dim;
        var key=B(label,click,"Transparent",tint,height,null,pad);
        key.Margin=M(0,0,4,0);
        key.BorderBrush=C(active?Skin.Accent:ExpeditionSkin.Alpha(Skin.Dim,"14"));
        key.BorderThickness=M(0,0,0,active?2:1);
        if(key.Content is TextBlock t){t.FontSize=14;t.FontWeight=active?FontWeights.Bold:FontWeights.Medium;}
        if(active)key.Background=ExpeditionSkin.Gradient(ExpeditionSkin.Alpha(Skin.Accent,"02"),ExpeditionSkin.Alpha(Skin.Accent,"35"),90);
        System.Windows.Automation.AutomationProperties.SetName(key,label);
        return key;
    }
    // Two restrained materials. The routes keep the only high-contrast accents.
    Border MapSurface(UIElement content,bool inGame,int pad){
        var frame=Boxed(content,Skin.Deep,0,pad);
        frame.Background=ExpeditionSkin.Gradient(ExpeditionSkin.Alpha(Skin.Canvas,inGame?"FE":"F8"),ExpeditionSkin.Alpha(Skin.Deep,inGame?"FE":"F3"),64);
        frame.BorderBrush=ExpeditionSkin.Gradient(ExpeditionSkin.Alpha(Alloy,"8E"),ExpeditionSkin.Alpha(Skin.Ghost,"36"),31);
        frame.BorderThickness=new Thickness(1);return frame;
    }
    Border MapSide(UIElement body,int pad){
        var panel=Boxed(body,Skin.Deep,0,pad);
        panel.Background=ExpeditionSkin.Gradient(Skin.Canvas,Skin.Deep,84);
        // A blind-stamped expedition emblem stays behind the content while scrolling.
        var seal=Skin.Emblem(103,Alloy);
        seal.HorizontalAlignment=HorizontalAlignment.Right;seal.VerticalAlignment=VerticalAlignment.Bottom;
        seal.IsHitTestVisible=false;seal.Opacity=SystemParameters.HighContrast?0:.048;
        var underlay=new Grid{ClipToBounds=true};
        panel.Child=null;underlay.Children.Add(seal);underlay.Children.Add(body);panel.Child=underlay;
        panel.BorderBrush=ExpeditionSkin.Gradient(ExpeditionSkin.Alpha(Alloy,"BD"),ExpeditionSkin.Alpha(Skin.Stroke,"53"),76);
        panel.BorderThickness=M(1,2,1,1);
        return panel;
    }
    FrameworkElement MapRule(int margin){
        var ink=ExpeditionSkin.Gradient(ExpeditionSkin.Alpha(Alloy,"7C"),ExpeditionSkin.Alpha(Alloy,"16"),0);
        return new Border{Height=1,Background=ink,Margin=M(0,margin,0,margin),IsHitTestVisible=false};
    }
    static void Inlay(Button button,bool primary){
        var s=ExpeditionSkin.Now;
        button.BorderBrush=C(ExpeditionSkin.Alpha(primary?s.Banner:Alloy,primary?"DD":"56"));
        button.BorderThickness=new Thickness(1);
        button.Background=primary?ExpeditionSkin.Gradient(s.Banner,s.Accent,12):
            ExpeditionSkin.Gradient(ExpeditionSkin.Alpha(s.Tile,"B6"),ExpeditionSkin.Alpha(s.Deep,"66"),97);
    }
    Image GardenMini(string type,string tone){
        var art=new DrawingGroup();
        using(var g=art.Open()){
            g.DrawEllipse(C(GardenTint(type)),Cartography.N(tone,1),new(13,13),12,12);
            Cartography.Symbol(g,type,new(13,13),17,"#FFF9E7","#FFE0A0",true);
        }
        art.Freeze();return new Image{Source=new DrawingImage(art),Height=23,Width=23,Margin=M(0,0,7,0),IsHitTestVisible=false};
    }
}
