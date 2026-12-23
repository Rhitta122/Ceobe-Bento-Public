// SPDX-License-Identifier: AGPL-3.0-only
using static Tide.StyleKit;
using Meal=Tide.LunchCoach;
using System.Windows.Automation;
namespace Tide;

// Coordinates in the cue and in the drawing share the same lower-left origin.
// Endpoints are not a walk. Never connect them without a verified intermediate path.
internal static class WaveSketch
{
    static ExpeditionSkin S=>ExpeditionSkin.Now;
    static readonly Lazy<Dictionary<string,string[]>> boards=new(()=>{
        try{
            string f=Path.Combine(Catalog.Base,"data","brief","terrain.json");
            if(File.Exists(f)&&new FileInfo(f).Length<=512*1024)
                return JsonSerializer.Deserialize<Dictionary<string,string[]>>(File.ReadAllBytes(f))??new();
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException){}
        return new();
    });
    static bool Cell(string label,out int[] xy){
        xy=Array.Empty<int>();
        if(label.Length is <2 or >3||label[0] is <'A' or >'Z'||!int.TryParse(label[1..],out var col)||col is <=0 or >48)return false;
        xy=new[]{label[0]-'A',col-1};return true;
    }
    internal static UIElement? Draw(string id,Meal.WaveTrace w){
        if(!Cell(w.From,out var a)||!Cell(w.To,out var b))return null;
        var north=Catalog.Sami?IceIntel.Find(id)?.Terrain:null;
        string[]? grid=north?.grid??boards.Value.GetValueOrDefault(id);
        bool terrain=grid is {Length:>0 and <=26}&&grid[0] is {Length:>0 and <=48}&&grid.All(r=>r!=null&&r.Length==grid[0].Length)&&
            Math.Max(a[0],b[0])<grid.Length&&Math.Max(a[1],b[1])<grid[0].Length;
        int h=terrain?grid!.Length:Math.Max(a[0],b[0])+1;
        int width=terrain?grid![0].Length:Math.Max(a[1],b[1])+1;
        int lo=width>19?Math.Clamp((a[1]+b[1])/2-8,0,width-17):0;
        int hi=width>19?lo+17:width;
        if(a[1]<lo||a[1]>=hi||b[1]<lo||b[1]>=hi){lo=0;hi=width;}
        const int tile=16;
        var c=new Canvas{Width=(hi-lo)*tile+2,Height=h*tile+2,Background=C(S.Deep),IsHitTestVisible=false};
        Point At(int[] p)=>new((p[1]-lo+.5)*tile+1,(h-p[0]-.5)*tile+1);
        for(int r=0;r<h;r++)for(int col=lo;col<hi;col++){
            char t=terrain?grid![r][col]:'.';
            string tint=t switch{'H' or 'h'=>S.Stroke,'+' or 'g'=>S.Active,'#' or 'O'=>S.Deep,_=>S.Tile};
            V2.Put(c,new Border{Width=tile-1,Height=tile-1,Background=C(tint),
                BorderThickness=new Thickness(0,t is 'H' or 'h'?1:0,0,0),BorderBrush=C(S.Ghost)},(col-lo)*tile+1,r*tile+1);
        }
        bool path=false;bool flying=false;
        if(north!=null&&terrain&&w.Route>=0&&w.Route<north.routes.Length){
            var r=north.routes[w.Route];
            if(r.start.SequenceEqual(a)&&r.end.SequenceEqual(b)&&!r.Offset&&r.Transfers==0&&
                r.Steps.All(q=>q.cmd=="MOVE"||q.cmd.StartsWith("WAIT",StringComparison.Ordinal))){
                var walk=r.motion=="FLY"?new[]{a}.Concat(r.Steps.Where(q=>q.cmd=="MOVE").Select(q=>q.at!)).Append(b).ToArray():r.walk;
                if(walk is {Length:>=2}&&walk.All(p=>p is {Length:2}&&p[0]>=0&&p[0]<h&&p[1]>=lo&&p[1]<hi)&&
                    walk[0].SequenceEqual(a)&&walk[^1].SequenceEqual(b)&&
                    (r.motion=="FLY"||walk.Zip(walk.Skip(1)).All(t=>Math.Abs(t.First[0]-t.Second[0])<=1&&Math.Abs(t.First[1]-t.Second[1])<=1))){
                    var stroke=new System.Windows.Shapes.Polyline{Points=new PointCollection(walk.Select(At)),Stroke=C(S.Accent),
                        StrokeThickness=2.5,StrokeLineJoin=PenLineJoin.Round};
                    flying=r.motion=="FLY";
                    if(flying)stroke.StrokeDashArray=new DoubleCollection{2,1};
                    c.Children.Add(stroke);path=true;
                }
            }
        }
        void Pin(int[] p,string mark,string fill){
            var q=At(p);
            V2.Put(c,new Border{Width=tile,Height=tile,Background=C(fill),Child=V2.Center(mark,11,"#121820",true)},q.X-8,q.Y-8);
        }
        string start=S.Id is "sarkaz" or "sui"?"#93D9FF":"#FFAC83";
        if(a.SequenceEqual(b))Pin(a,"◎",S.Accent);
        else{Pin(a,"始",start);Pin(b,"终",S.Accent);}
        string text=path?(flying?"空中路线":"地面路线"):terrain?(lo>0||hi<width?"局部起终点":"起终点"):"相对坐标";
        var top=H(T("R"+w.Route+"   ",13,S.Light,true),T(w.From,13,start,true),T("  →  ",12,S.Dim),T(w.To,13,S.Accent,true));
        var result=V(top,new Viewbox{Child=c,MaxHeight=134,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Left,
            Margin=new Thickness(0,4,0,3)},T(text+(a.SequenceEqual(b)?" · 同格":"")+(path?" · 参考":" · 途经点待核"),11,S.Dim));
        result.Uid="来路图 · "+w.Route;
        result.ToolTip="完整地图左下为 A1。始为起点，终为终点。仅展示当前选中的配置路线。";
        return result;
    }
    internal static UIElement List(Stage stage,(Meal.WaveTrace Route,string Cue)[] rows,int focus,Action<int> inspect){
        var rail=V();
        for(int i=0;i<rows.Length;i++){
            int k=i;var (trace,cue)=rows[i];bool active=k==focus;
            var caption=WrapText(cue,13,active?S.Light:S.Second);
            caption.Uid="关键波 · 路线"+i;
            var face=PickArt.Enemy(trace.Enemy,stage.enemies.FirstOrDefault(t=>t.id==trace.Enemy)?.name??"敌方");
            var button=V2.Flat(PickArt.With(face,caption,7),()=>inspect(k),cue,pad:4);
            button.Uid="关键波 · 选路"+i;
            AutomationProperties.SetName(button,button.Uid);
            AutomationProperties.SetHelpText(button,cue);
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            button.Background=C(active?S.Active:S.Tile);
            button.BorderBrush=C(active?S.Accent:S.Stroke);button.BorderThickness=new Thickness(2,0,0,0);
            button.Margin=new Thickness(0,0,0,3);rail.Children.Add(button);
        }
        var sketch=Draw(stage.id,rows[focus].Route);
        if(sketch==null)return rail;
        var panel=new Grid{Margin=new Thickness(0,4,0,2)};
        panel.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        panel.ColumnDefinitions.Add(new(){Width=new GridLength(0.70,GridUnitType.Star),MaxWidth=256});
        Grid.SetColumn(sketch,1);if(sketch is FrameworkElement v)v.Margin=new Thickness(10,0,0,0);
        panel.Children.Add(rail);panel.Children.Add(sketch);
        return panel;
    }
}
