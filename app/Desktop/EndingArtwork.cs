using static Tide.V2;
using System.Windows.Controls.Primitives;
namespace Tide;

public sealed partial class Shell {
    // Each seal is a separate original silhouette in a shared 48-unit frame.
    // Index by title, so adding a branch never changes an older branch's image.
    static string StoryStroke(string title)=>title switch {
        "越过群山"=>"M6 34 L18 14 23 22 29 11 42 34 Z M14 22 L18 24 21 20 M18 34 L23 22 M24 20 L29 23 33 19",
        "直至冬夜降临"=>"M28 9 A15 15 0 1 0 39 30 A14 14 0 0 1 28 9 Z M33 11 V23 M27 17 H39 M15 24 L19 30",
        "自深处的一瞥"=>"M6 24 Q24 3 42 24 Q24 45 6 24 Z M24 16 A8 8 0 1 0 24 32 A8 8 0 1 0 24 16 M24 20 V28 M24 7 V11 M24 37 V41",
        "终始"=>"M12 38 V20 A12 12 0 0 1 36 20 V38 M7 38 H41 M24 14 L30 24 24 33 18 24 Z M24 5 V10",
        "憧憬未来"=>"M6 14 Q14 11 24 18 Q34 11 42 14 V34 Q34 31 24 38 Q14 31 6 34 Z M24 18 V38 M12 20 L18 22 M30 22 L36 20 M24 5 V12",
        "双王记"=>"M11 31 L7 14 18 23 24 9 30 23 41 14 37 31 Z M12 37 H36 M24 22 V30",
        "天使之城"=>"M24 8 L29 19 V36 H19 V19 Z M14 32 L7 25 5 15 14 20 V32 M34 32 L41 25 43 15 34 20 V32 M24 26 V36",
        "遁入阇那"=>"M24 8 Q11 22 24 35 Q37 22 24 8 Z M15 20 L7 16 Q6 35 24 35 Q42 35 41 16 L33 20 M17 40 H31",
        "无瑕之日"=>"M24 14 A10 10 0 1 1 24 34 A10 10 0 1 1 24 14 M24 6 V11 M24 37 V42 M6 24 H11 M37 24 H42 M11 11 L15 15 M33 33 L37 37 M11 37 L15 33 M33 15 L37 11",
        "依律镇抚"=>"M6 20 Q18 16 24 8 Q30 16 42 20 Z M12 25 H36 M16 25 V36 M32 25 V36 M24 25 V32 M8 37 H40",
        "长卷留痕"=>"M12 10 H37 A4 4 0 0 1 37 18 H33 M33 14 V34 Q33 38 29 38 H10 A4 4 0 0 1 10 30 H27 M12 10 V30 M18 17 H27 M18 23 H24",
        "黑白入玄"=>"M24 8 A16 16 0 1 0 24 40 A16 16 0 1 0 24 8 M24 8 A8 8 0 1 1 24 24 A8 8 0 1 0 24 40 M22 16 H26 M22 32 H26",
        "无中生有"=>"M13 36 H35 M24 36 V18 Q20 8 8 11 Q9 24 24 24 Q39 24 40 11 Q28 8 24 18 M16 30 L13 27 M32 30 L35 27",
        "落子无悔"=>"M9 9 H39 V39 H9 Z M19 9 V39 M29 9 V22 M9 19 H39 M9 29 H22 M29 24 A5 5 0 1 0 29 34 A5 5 0 1 0 29 24",
        "强制重启"=>"M16 12 A15 15 0 1 0 32 12 M24 6 V25 M8 9 L9 18 18 18",
        "维度重构"=>"M24 6 L39 15 V33 L24 42 9 33 V15 Z M9 15 L24 24 39 15 M24 24 V42 M16 10 L31 19 V27",
        "纠缠，调和"=>"M24 24 C4 50 0 0 24 24 C48 48 44 -2 24 24 M19 11 L24 6 29 11 M19 37 L24 42 29 37",
        "旧日重燃"=>"M10 26 A14 14 0 0 1 38 26 M24 4 V8 M7 13 L11 16 M41 13 L37 16 M5 30 H16 M32 30 H43 M24 41 Q11 36 21 25 L23 29 27 18 Q39 34 24 41 Z",
        _=>"M24 8 L40 24 24 40 8 24 Z M24 16 V28 M24 32 V34"
    };
    static Image StorySeal(string title,double size,string tone,bool frame){
        var ink=C(tone);var art=new DrawingGroup();
        using(var g=art.Open()){
            g.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,48,48));
            if(frame){
                g.PushOpacity(.10);g.DrawGeometry(ink,null,Geometry.Parse("M1 10 L10 1 H47 V38 L38 47 H1 Z"));g.Pop();
                g.PushOpacity(.52);g.DrawGeometry(null,new Pen(ink,1.4),Geometry.Parse("M1 19 V10 L10 1 H19 M29 47 H38 L47 38 V29"));g.Pop();
            }
            g.DrawGeometry(null,new Pen(ink,frame?2.45:3){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},
                Geometry.Parse(StoryStroke(title)));
        }
        art.Freeze();
        return new Image{Source=new DrawingImage(art),Uid="结局图 · "+title,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
    }
    static FrameworkElement? StoryToken(string name,double size){
        var item=Catalog.Items.FirstOrDefault(it=>it.name.Trim('“','”')==name);
        return item!=null&&ImageFor("icons/"+item.id)!=null?Picture(item.id,name,size):null;
    }
    static UIElement IllustratedStep(EndingBook.Step step,StackPanel strip){
        // Only a single required item or node gets a thumbnail. Never imply a
        // particular one of several eligible alternatives was already chosen.
        FrameworkElement? image=step.Item.Length>0?StoryToken(step.Item,34):null;
        if(image==null&&NodeBitmap(step.Nodes)!=null)image=V2.Node(step.Nodes,32);
        if(image==null)return strip;
        image.VerticalAlignment=VerticalAlignment.Top;
        return Left(MarginOf(image,M(0,4,10)),strip);
    }
    static readonly (string Name,string Role,string Effect)[] SunTokens={
        ("谒日之祈","开启余径","在一、二层的险路尽头留 10 锭救人。第三层血色空脉的险路恶敌会加强，预留加工品进入熄日余径。"),
        ("破碎噩兆","一次救援","探险者首次倒下后，找无标记的不期而遇。在手术祭坛移除电极，代价是一半目标生命上限。已有噩兆就已用掉救援。"),
        ("祭日之契","通往熄日","灰坑里的探险者不再回费。先看对空和首轮费用。护到 240 技力，探险者自动开技。持契后余径消失，干员再部署时间延长 50%，用于移动的加工品会损毁。"),
        ("生命蓝图","可选加难","制图桌可跳过。蓝图使敌人攻击和移速提高 30%，生命上限提高 50%。精英和领袖登场后的前 30 秒内物法减伤 50%，熄日还会增兵。")
    };
    static int SunFocus(HashSet<string> bag)=>bag.Contains("祭日之契")?bag.Contains("生命蓝图")?3:2:
        bag.Contains("破碎噩兆")?1:bag.Contains("谒日之祈")?2:0;
    FrameworkElement SunGuide(){
        var held=EndingRoute.Possessions(run);
        var tabs=new UniformGrid{Rows=1,Columns=4};
        var explanation=WrapText("",13,Skin.Light,M(2,5,2,0));explanation.Uid="余径说明";
        void Select(int index){
            explanation.Text=SunTokens[index].Effect;
            for(int i=0;i<tabs.Children.Count;i++){
                var tab=(Button)tabs.Children[i];
                tab.BorderBrush=C(i==index?Skin.Tab:Skin.Stroke);
                tab.Background=C(i==index?Skin.Header:Skin.Surface);
                tab.BorderThickness=M(0,0,0,i==index?3:1);
            }
        }
        foreach(var token in SunTokens){
            int index=tabs.Children.Count;
            bool have=held.Contains(token.Name);
            var key=Named(B("",()=>Select(index),Skin.Surface,Skin.Light,49,null,4),"查阅 · "+token.Name,token.Effect);
            var icon=StoryToken(token.Name,34)??StorySeal("旧日重燃",34,Skin.Accent,true);
            key.Content=Left(MarginOf(icon,M(0,0,7)),V(T(token.Name,14,Skin.Light,true),
                T((have?"已记 · ":"")+token.Role,12,have?Skin.Accent:Skin.Second)));
            key.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            key.Margin=M(0,0,3);tabs.Children.Add(key);
        }
        Select(SunFocus(held));
        return Boxed(V(tabs,explanation),Skin.Tile,0,7,M(0,5,0,2));
    }
}
