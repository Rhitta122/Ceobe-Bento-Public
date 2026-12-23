// SPDX-License-Identifier: AGPL-3.0-only
using System.Windows.Automation;
using Bento.Strategy;
using static Tide.StyleKit;
namespace Tide;

// Display only. All matches come from the typed recommendation, never from prose or OCR.
// The optional portraits are keyed by the exact form's id. Do not collapse alternate forms.
internal static class PickArt
{
    static ExpeditionSkin S=>ExpeditionSkin.Now;
    static bool Key(string s)=>s.Length is >0 and <=100 && s.All(c=>c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_');
    static TextBlock Type(string label,double size,string ink)=>new(){
        Text=label,FontSize=size,FontWeight=FontWeights.Bold,Foreground=C(ink),
        VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
    static FrameworkElement Stamp(BitmapSource? art,string title,string id,string monogram,int size,bool face,int slot=0)
    {
        var skin=S;
        var g=new Grid{Width=size,Height=size,ClipToBounds=true,ToolTip=title,Uid="图鉴 · "+id,
            VerticalAlignment=VerticalAlignment.Center,Background=new LinearGradientBrush(C(skin.Active).Color,C(skin.Deep).Color,58)};
        AutomationProperties.SetName(g,title);
        var frame=new Border{BorderBrush=C(skin.Stroke),BorderThickness=new Thickness(1),IsHitTestVisible=false};
        g.Children.Add(frame);
        if(!face||art==null){
            double edge=size*.58;
            g.Children.Add(new Border{Width=edge,Height=edge,BorderThickness=new Thickness(1),BorderBrush=C(skin.Second),
                Opacity=art==null?.44:.24,RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(45)});
        }
        if(art!=null){
            var icon=new Image{Source=art,Stretch=Stretch.Uniform,Margin=new Thickness(face?1:2)};
            RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
            g.Children.Add(icon);
        }
        else g.Children.Add(Type(monogram,Math.Min(size*.42,20),skin.Light));
        g.Children.Add(new Border{HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,
            Background=C(skin.Accent),Height=2,Width=size*.39});
        if(slot>0&&size>=32){
            var badge=new Border{Child=Type("S"+slot,10,skin.InkOnAccent),Background=C(skin.Accent),Padding=new Thickness(4,0,3,1),
                VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Right};
            badge.Uid="技能位 · "+slot;g.Children.Add(badge);
        }
        return g;
    }
    internal static FrameworkElement Face(string name,int size=38,int? skill=null)
    {
        var p=LunchCoach.People.Value.GetValueOrDefault(name);
        string id=p?.key??"";
        var image=id.StartsWith("char_",StringComparison.Ordinal)&&Key(id)?V2.ImageFor("brief/portraits/"+id):null;
        int slot=p!=null&&skill is >=1 and <=3&&skill<=p.skills.Length?skill.Value:0;
        var title=name+(slot>0?"   /   "+LunchCoach.Skill(name,slot):"");
        var text=name=="医疗阿米娅"?"医":Initial(name);
        return Stamp(image,title,"干员 "+name,text,size,true,slot);
    }
    static string Initial(string text){
        var plain=text.TrimStart('“','”','《','》','「','『','【',' ');
        return plain.Length==0?"?":System.Globalization.StringInfo.GetNextTextElement(plain);
    }
    internal static FrameworkElement Relic(Benefit item,int size=48)
    {
        string id=item.Id;
        string? prefix=item.Theme switch{3=>"sami/",4=>"sarkaz/",5=>"sui/",6=>"",_=>null};
        BitmapSource? art=null;
        bool shared=false;
        if(prefix!=null&&Key(id)&&id.StartsWith("rogue_"+item.Theme+"_",StringComparison.Ordinal)){
            art=V2.ImageFor(prefix+"icons/"+id);
            string family=GradeMap.Root(id);
            if(art==null&&family!=id){art=V2.ImageFor(prefix+"icons/"+family);shared=art!=null;}
        }
        return Stamp(art,item.Name+(shared?"   /   系列共图，品级看全名":""),"藏品 "+id,Initial(item.Name),size,false);
    }
    internal static DockPanel With(FrameworkElement art,UIElement content,int gap=10){
        art.Margin=new Thickness(0,0,gap,0);
        return Left(art,content);
    }
    internal static void Lead(Panel panel,FrameworkElement art,int count=1){
        var part=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        for(int i=0;i<count;i++){
            var line=panel.Children[0];panel.Children.RemoveAt(0);part.Children.Add(line);
        }
        panel.Children.Insert(0,With(art,part));
    }
    internal static UIElement People(IEnumerable<string> names,UIElement content){
        var row=new WrapPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,5,0)};
        foreach(var n in names.Distinct().Take(3)){
            var person=Face(n,28);person.Margin=new Thickness(0,1,3,1);row.Children.Add(person);
        }
        return row.Children.Count==0?content:Left(row,content);
    }
    internal static FrameworkElement Enemy(string id,string label){
        if(Key(id)&&id.StartsWith("enemy_",StringComparison.Ordinal)){
            var art=V2.ImageFor("icons/"+id)??V2.ImageFor("sami/icons/"+id)??V2.ImageFor("brief/enemies/"+id);
            if(art!=null)return Stamp(art,label,"敌方 "+id,Initial(label),34,true);
        }
        return Stamp(null,label,"敌方标记",Initial(label),34,true);
    }
    internal static UIElement Purchase(Benefit item,int? price){
        var copy=V(T(item.Name,14,S.Light,true),T(price is int n?n+" 锭":"标价待核",13,S.Second,true));
        return With(Relic(item,46),copy,8);
    }
    internal static void Shelf(StackPanel panel,Benefit a,int? price,Benefit? b,int? priceB){
        var seq=new WrapPanel{Margin=new Thickness(0,0,0,5),Uid="整店 · 购买图"};
        seq.Children.Add(Purchase(a,price));
        if(b!=null){
            var arrow=Type("→",19,S.Accent);arrow.Margin=new Thickness(16,0,16,0);
            seq.Children.Add(arrow);seq.Children.Add(Purchase(b,priceB));
        }
        panel.Children.Insert(0,seq);
    }
}
