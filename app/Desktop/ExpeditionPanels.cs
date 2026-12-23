using System.Windows.Automation;
using static Tide.V2;
namespace Tide;
public sealed partial class Shell
{
    int optionsSection;
    string pendingSwitch="";
    double pendingOffset;
    Button StateSwitch(string name,bool selected,Action turn,string whenOn="已开启",string whenOff="已关闭"){
        string text=selected?whenOn:whenOff,ink=selected?Skin.InkOnAccent:Skin.Dim;
        var t=new TranslateTransform(selected?17:0,0);
        var btn=Named(B("",()=>{
            pendingOffset=t.X;pendingSwitch=name;
            try{turn();}finally{pendingSwitch="";}
        },selected?Skin.Tab:Skin.Tile,ink,36,null,10),name+"，"+text);
        var track=new Grid{Width=34,Height=16,VerticalAlignment=VerticalAlignment.Center};
        btn.BorderBrush=C(InkAt(selected?Alloy:Skin.Ghost,"9E"));
        btn.BorderThickness=new Thickness(1);
        btn.Background=ExpeditionSkin.Gradient(selected?Skin.Banner:Skin.Tile,selected?Alloy:Skin.Deep,20);
        track.Children.Add(new Border{Height=2,Background=C(ink),Opacity=.6});
        var handle=Cut("M8 0L16 8 8 16 0 8Z M8 4L4 8 8 12 12 8Z",ink);
        handle.HorizontalAlignment=HorizontalAlignment.Left;
        track.Children.Add(handle);
        handle.RenderTransform=t;
        if(pendingSwitch==name&&!testing)Transit.From(t,TranslateTransform.XProperty,pendingOffset,t.X,173);
        btn.Content=H(T(text,13,ink,true,M(0,0,11)),track);
        btn.MinWidth=108;
        return btn;
    }
    UIElement OptionsDesk(StackPanel[] sheets){
        string[] labels={"主题与外观","识图与浮栏","本局参数","数据与隐私","学习与检验","开荒笔记","AI 接入中心","版本更新","问题反馈"};
        string[] marks={"APPEARANCE","OVERLAY","EXPEDITION","LOCAL DATA","FIELD STUDY","FIELD NOTES","API","UPDATES","FEEDBACK"};
        var rail=V();var paper=new Border();
        var head=new Grid{Height=88,Background=Skin.Art(Catalog.Sami&&night?"-night":"")};
        head.Children.Add(new Border{Background=ExpeditionSkin.Gradient("#11000000",Skin.Header,89)});
        var headLabel=new Border{Child=H(Skin.Emblem(32),MarginOf(V(Latin("IS    /    "+Skin.Index,12,Skin.GlyphColor),
              T(Skin.Name,20,Ink,true)),M(12))),Margin=M(17,0,0,15),VerticalAlignment=VerticalAlignment.Bottom};
        head.Children.Add(headLabel);
        var watermark=Skin.Emblem(117,Skin.Banner);
        watermark.Opacity=.16;watermark.HorizontalAlignment=HorizontalAlignment.Right;
        head.ClipToBounds=true;head.Children.Add(watermark);
        var launch=Named(B(deskWindow==null?"独立设置窗口   ↗":"返回便当",()=>{if(deskWindow==null)OpenDesk();else deskWindow.Close();},Skin.Tile,Ink,34),"设置窗口");
        var menu=Lacquer(Area(head,Scroll(MarginOf(rail,M(0,4))),MarginOf(launch,M(8,5,8,7))),0,true);menu.Width=235;menu.Margin=M(0,0,12);
        // Nine pages must remain discoverable in the smallest normal and detached windows.
        bool compact=false;
        menu.SizeChanged+=(_,e)=>{
            bool useSmall=e.NewSize.Height<520;
            if(compact==useSmall)return;
            compact=useSmall;
            head.Height=compact?48:88;headLabel.Margin=M(17,0,0,compact?4:15);
            foreach(Button b in rail.Children)b.Height=compact?36:41;
        };
        var rules=new FrameworkElement[sheets.Length];
        var viewers=sheets.Select((v,j)=>Lacquer(Area(
            FolioBanner(5,labels[j],marks[j],T("设置     /     "+(j+1).ToString("00"),13,Alloy,true),captureLine:x=>rules[j]=x),
            MarginOf(Scroll(v),M(20,16,17,12))),0)).ToArray();
        void Select(int item,bool animate){
            int previous=optionsSection;optionsSection=item;rail.Children.Clear();
            for(int j=0;j<labels.Length;j++){
                int n=j;bool on=j==item;string ink=on?Alloy:Ink;
                var b=Named(B("",()=>{if(optionsSection!=n)Select(n,true);},on?Skin.Banner:"Transparent",ink,compact?36:41,null,15),"设置 · "+labels[j]);
                var number=Latin((j+1).ToString("00"),20,on?Alloy:Skin.Ghost);
                number.Width=29;
                if(b is TraceButton row)row.BindSymbol(number,3);
                b.Content=H(number,MarginOf(V(T(labels[j],15,ink,true),Latin(marks[j],10.5,on?Skin.Light:Skin.Ghost)),M(12)));
                if(on)LeafRow(b,true,Alloy);
                else {b.BorderThickness=M(3,0,0,1);b.BorderBrush=C(InkAt(Skin.Stroke,"55"));}
                b.HorizontalContentAlignment=HorizontalAlignment.Left;
                rail.Children.Add(b);
                if(on)b.Loaded+=(_,_)=>b.BringIntoView();
            }
            paper.Child=viewers[item];
            InkReveal(rules[item],!testing,item<previous?1:0);
            Transit.Reveal(viewers[item],animate&&!testing,169);
            Transit.Reveal(sheets[item],animate&&!testing,175,22);
        }
        Select(optionsSection,false);
        return StyleKit.Left(menu,paper);
    }
    static FrameworkElement TerrainBadge(IceIntel.StageData stage){
        var rows=stage.Terrain.grid;int size=9;
        var drawing=new DrawingGroup();
        using(var dc=drawing.Open()){
            dc.DrawRectangle(C("#A90B151C"),null,new Rect(0,0,rows[0].Length*size+5,rows.Length*size+5));
            for(int y=0;y<rows.Length;y++)for(int x=0;x<rows[y].Length;x++){
                int[] cell={rows.Length-y-1,x};char k=rows[y][x];
                string tone=k switch{
                    'H' or 'h'=>"#91AEBD",'+' or 'g'=>"#446475",'.'=>"#263C4B",'S' or 'F'=>"#FF765C",
                    'E'=>"#58C8FF",'o' or 'i'=>"#AE85CB",'O'=>"#050A0D",_=>"#152733"};
                var box=new Rect(x*size+3,y*size+3,size-1,size-1);
                dc.DrawRectangle(C(tone),null,box);
                if(stage.Banned(cell))dc.DrawLine(new Pen(C("#FFB17A"),1),box.BottomLeft,box.TopRight);
                if(stage.Terrain.devices?.Any(t=>t.SequenceEqual(cell))==true)
                    dc.DrawEllipse(C("#F5D699"),null,new Point(box.X+4,box.Y+4),1.85,1.85);
            }
        }
        drawing.Freeze();
        var image=new Image{Source=new DrawingImage(drawing),Width=145,Height=83,Stretch=Stretch.Uniform,Margin=M(8,0,0,0)};
        image.ToolTip="地形示意 · 红色入口，蓝色保护目标。禁放与装置请在行进预览里核对。";
        AutomationProperties.SetName(image,"本关地形 "+stage.id);
        return image;
    }
    FrameworkElement StageBand(Stage stage,IceIntel.StageData? chart){
        var g=new Grid{Background=Skin.Art(),Height=120,ClipToBounds=true};
        g.Children.Add(new Border{Background=ExpeditionSkin.Gradient(Skin.Header,ExpeditionSkin.Alpha(Skin.Deep,"79"),0)});
        var etched=Skin.Emblem(152,Alloy);etched.Opacity=.13;etched.HorizontalAlignment=HorizontalAlignment.Right;etched.Margin=M(0,0,208,0);
        g.Children.Add(etched);
        var caption=V(Latin(stage.code+"    /    "+stage.id,14,Alloy),
            H(T(stage.name,24,Ink,true),T(stage.kind,14,stage.kind=="紧急"?Amber:Skin.Accent,true,M(15,3))),
            T(stage.Quantity,14,Sub,false,M(0,6)));
        caption.VerticalAlignment=VerticalAlignment.Center;
        FrameworkElement map;
        if(chart!=null)map=Flat(TerrainBadge(chart),()=>{labStage=stage.id;Nav(1);},"查看本关行进预览");
        else {map=Skin.Emblem(75,Skin.Second);map.Opacity=.65;}
        g.Children.Add(MarginOf(Pair(caption,map),M(17,9,17,9)));
        var rule=LeafLine(Alloy);rule.VerticalAlignment=VerticalAlignment.Bottom;
        g.Children.Add(rule);InkReveal(rule,!testing);
        var band=Boxed(g,Skin.Header,0,0);band.BorderThickness=M(2);band.BorderBrush=C(Alloy);return band;
    }
}
