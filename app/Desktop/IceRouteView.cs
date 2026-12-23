using System.Globalization;
using System.Windows.Automation;
using I=Tide.IceIntel;
namespace Tide;

// This is a schematic. The only continuous ground line is an offline walkability witness.
// There is no interpolation across a portal, forced movement or a wait.
internal sealed class IceRouteView:FrameworkElement {
    readonly I.StageData stage;
    readonly I.Foe foe;
    readonly I.Spawn spawn;
    public I.Route Route{get;}
    public readonly IceMotion Clock;
    public readonly IceThreat Exposure;
    public Action? BeforeAim,AfterAim;
    public IceReach.Study? Study;
    public Action<int[]>? OnTile;
    public Action<int>? OnWait;
    public IceWaitLabels.Tag[] Tags{get;private set;}=Array.Empty<IceWaitLabels.Tag>();
    internal bool HitWait(Point point){
        if(OnWait==null||Tags.FirstOrDefault(t=>t.Box.Contains(point)) is not {} chosen)return false;
        OnWait(chosen.Stop.op);return true;
    }
    public IceMotion[] Others=Array.Empty<IceMotion>();
    public bool Large;
    public int Position=>Math.Min(Clock.Order,Route.Steps.Length-1);
    public bool Jump=>foe.Blink;
    public bool Air=>foe.Air||Route.motion=="FLY";
    public bool Trace=>Clock.AllowPath||Clock.UseSections;
    public string StyleText=>Clock.Giant?"金框受击区 · 橙色为射程交集":foe.Immobile?"自缚 · 只标起点":Jump?"闪现 · 虚线仅连接落点":Air?(Route.Transfers>0?"空路 · 分段重现":"空路 · 按检查点示意"):Clock.UseSections?"地面分段 · 消失后另起":Trace?"地面 · 可通行示例":"路径点 · 未推算轨迹";
    public string Status=>Position<0?"入口 "+I.Coord(Route.start):I.Describe(Route.Steps[Position]);
    public int[] Location {
        get{for(int i=Position;i>=0;i--)if(Route.Steps[i].at is int[] p)return p;return Route.start;}
    }
    public IceRouteView(I.StageData s,I.Foe who,I.Spawn q){
        stage=s;foe=who;spawn=q;Clock=new IceMotion(s,who,q);Exposure=new(s,Clock);Route=Clock.Route;
        MouseLeftButtonDown+=(_,arg)=>{
            var p=arg.GetPosition(this);
            if(!Exposure.Aiming&&HitWait(p)){arg.Handled=true;return;}
            int c=(int)Math.Floor((p.X-x0)/cell),r=rows-1-(int)Math.Floor((p.Y-y0)/cell);
            if(r<0||r>=rows||c<0||c>=cols)return;
            int[] xy={r,c};HitCell(xy);arg.Handled=true;
        };
        Height=243;VerticalAlignment=VerticalAlignment.Center;
        SnapsToDevicePixels=true;ClipToBounds=true;
        AutomationProperties.SetName(this,s.name+" "+who.name+" "+StyleText);
        MouseMove+=(_,args)=>{
            var p=args.GetPosition(this);
            if(!Exposure.Aiming&&OnWait!=null&&Tags.FirstOrDefault(t=>t.Box.Contains(p)) is {} chosen){
                ToolTip=$"第 {chosen.Number} 次停留  ·  {chosen.Stop.Cell} 第 {chosen.Stop.visit} 次  ·  点此定位，配置值不作倒计时";return;
            }
            int c=(int)Math.Floor((p.X-x0)/cell),r=rows-1-(int)Math.Floor((p.Y-y0)/cell);
            if(r<0||r>=rows||c<0||c>=cols){ToolTip=null;return;}
            int[] xy={r,c};
            string label=stage.Banned(xy)?"本关禁放":stage.Terrain.Tree(xy)?(Study?.Cleared(xy)==true?"已手动标记清障":"积雪银凇 · 在站位页核对是否清除"):Device(xy)?"预置装置":MapLabel(stage.Terrain.Tile(xy));
            if(Exposure.Center!=null)label+="   ·   "+Exposure.Distance(xy,Study);
            if(Exposure.Aiming)label+=Exposure.Eligible(xy,Study)?"   ·   可选":"   ·   此处不可选";
            if(Clock.InBody(xy))label+="   ·   巨型受击区";
            if(Study?.Second.Near(xy)==true)label+=Study.Second.Fire?"   ·   火球近邻格心，仅比距离":"   ·   沙地兽临时索敌";
            string visits=string.Join("、",Route.Steps.Select((u,i)=>(u,i)).Where(x=>x.u.at?.SequenceEqual(xy)==true).Select(x=>(x.i+1).ToString()).Take(5));
            string halts=string.Join("、",Clock.Stops.Select((u,i)=>(u,i)).Where(x=>!x.u.hidden&&x.u.tile.SequenceEqual(xy)).Select(x=>(x.i+1).ToString()));
            string desc=$"{I.Cell(xy)}   ·   {label}"+(halts!=""?"   ·   停留序号 "+halts:visits!=""?"   ·   指令 "+visits:"");
            if((ToolTip as string)!=desc)ToolTip=desc;
        };
        ToolTipService.SetInitialShowDelay(this,110);
    }
    internal void HitCell(int[] xy){
        if(Exposure.Aiming){Exposure.Target(xy,Study);AfterAim?.Invoke();return;}
        OnTile?.Invoke(xy);
    }
    internal void Seek(int i){Clock.Seek(i);InvalidateVisual();}
    public int NextWait(){
        for(int i=Position+1;i<Route.Steps.Length;i++)if(Route.Steps[i].cmd.StartsWith("WAIT"))return i;
        return Array.FindIndex(Route.Steps,q=>q.cmd.StartsWith("WAIT"));
    }
    double cell=1,x0,y0;
    int rows=>stage.Terrain.grid.Length;int cols=>stage.Terrain.grid[0].Length;
    bool Device(int[] xy)=>stage.Terrain.devices?.Any(v=>v.SequenceEqual(xy))==true;
    static string MapLabel(char k)=>k switch{
        'H'=>"高台",'h'=>"高台 · 可能受污染",'+'=>"地面位",'g'=>"地面位 · 可能受污染",'E'=>"保护目标",
        'S'=>"出发点",'F'=>"空中入口",'O'=>"地穴",'i'=>"传送入口",'o'=>"传送出口",'.'=>"通道",_=>"无部署标记"};
    Point At(int[] a)=>new(x0+(a[1]+.5)*cell,y0+(rows-a[0]-.5)*cell);
    protected override void OnRender(DrawingContext g){
        base.OnRender(g);Tags=Array.Empty<IceWaitLabels.Tag>();
        g.DrawRectangle(C("#10191F"),null,new Rect(0,0,ActualWidth,ActualHeight));
        cell=Math.Min((ActualWidth-29)/cols,(ActualHeight-24)/rows);
        if(cell<3){cell=1;return;}
        x0=(ActualWidth-cols*cell+12)/2;y0=(ActualHeight-rows*cell-12)/2;
        double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        void Draw(string s,Point p,string color,double size){
            var t=new FormattedText(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Microsoft YaHei UI"),size,C(color),dpi);
            g.DrawText(t,new Point(p.X-t.Width/2,p.Y-t.Height/2));
        }
        var cover=Study?.Coverage();var second=Study?.Second;var extraArea=second?.Zone();var relayCell=second?.Cell;var axis="#87A0AA";var active=spawn.Optional?Amber:Mint;
        var cross=new Pen(C("#FFA488"),2);
        for(int r=0;r<rows;r++)for(int c=0;c<cols;c++){
            int[] a={r,c};Point center=At(a);char k=stage.Terrain.Tile(a);
            if(r==0)Draw((c+1).ToString(),new Point(center.X,y0+cell*rows+9),axis,10);
            if(c==0)Draw(((char)(65+r)).ToString(),new Point(x0-10,center.Y),axis,10);
            string bg=k switch{
                'h' or 'H'=>"#6A8794",'g' or '+'=>"#364F58",'.'=>"#233039",'S' or 'F'=>"#9F5043",'E'=>"#156AB3",
                'o' or 'i'=>"#654D80",'O'=>"#080B0D",_=>"#17232B"};
            double side=cell-1.8;
            var tile=new Rect(center.X-side/2,center.Y-side/2,side,side);
            g.DrawRectangle(C(bg),null,tile);
            if(k is 'H' or 'h')g.DrawRectangle(C("#98B6C4"),null,new Rect(tile.Left,tile.Top,side,2));
            string mark=stage.Terrain.Tree(a)?(Study?.Cleared(a)==true?"✓":"◇"):Device(a)?"◇":k switch{'E'=>"◆",'S'=>"▸",'F'=>"↑",'O'=>"○",'i'=>"入",'o'=>"出",_=>""};
            if(mark!="")Draw(mark,center,"#F4FAFF",Math.Min(14,cell*.62));
            if(cover?.Contains((r,c))==true)g.DrawRectangle(C("#6246B4FE"),new Pen(C("#997AD5FF"),1),tile);
            if(Exposure.Aiming&&!Exposure.More&&Exposure.Eligible(a,Study)){
                var choice=tile;choice.Inflate(-cell*.1,-cell*.1);
                g.DrawRectangle(C("#32FFE06D"),new Pen(C("#FFF5B7"),1.3),choice);
            }
            if(Exposure.Splash(a,Study))g.DrawRectangle(C("#7DFFE06D"),new Pen(C("#FFF5B7"),1.2),tile);
            if(Clock.InBody(a)&&Study?.TargetLimitation==""&&cover?.Contains((r,c))==true)g.DrawRectangle(C("#B2AB5B26"),new Pen(C("#E1FAC183"),1),tile);
            if(extraArea?.Contains((r,c))==true){
                bool fire=second!.Fire;
                double gap=side*.09;
                var glow=new Rect(tile.Left+gap,tile.Top+gap,side-2*gap,side-2*gap);
                g.DrawRectangle(C(fire?"#58FF9C45":"#5741E4AC"),new Pen(C(fire?"#FFB561":"#65F3BC"),1.6),glow);
            }
            if(Study?.Tile is int[] xy&&xy.SequenceEqual(a)){
                g.DrawRectangle(C("#46427F"),new Pen(C("#B79CFF"),1.8),tile);
                Draw(new[]{"→","↑","←","↓"}[Study.Direction],center,"#FFFFFF",Math.Min(22,cell*.72));
            }
            if(stage.Banned(a)){double d=cell*.28;g.DrawLine(cross,center-new Vector(d,d),center+new Vector(d,d));g.DrawLine(cross,center-new Vector(-d,d),center+new Vector(-d,d));}
        }
        if(Clock.Giant){
            var origin=At(new[]{6,6});double edge=cell*2.95;
            var box=new Rect(origin.X-edge*.5,origin.Y-edge*.5,edge,edge);
            g.DrawRoundedRectangle(C("#25E79F36"),new Pen(C("#FFCA72"),2),box,3,3);
        }
        Point FieldPoint(Point p)=>new(x0+(p.X+.5)*cell,y0+(rows-p.Y-.5)*cell);
        Exposure.Align();
        if(Exposure.Profile is {} zone&&Exposure.Center is Point anchor0){
            g.PushClip(new RectangleGeometry(new Rect(x0,y0,cols*cell,rows*cell)));
            double radius=zone.Range*cell;
            var perimeter=new Pen(C(zone.Tint),1.4){DashStyle=DashStyles.Dash};
            g.DrawEllipse(C("#1D"+zone.Tint[1..]),perimeter,FieldPoint(anchor0),radius,radius);
            if(Exposure.Targeted&&Exposure.Probe is {} target){
                var ground=At(target);
                if(zone.Splash>0&&(zone.Kind!=IceThreat.Mode.Chain||Exposure.More))g.DrawEllipse(C("#20FFD959"),new Pen(C("#FFE689"),1.55),ground,cell*zone.Splash,cell*zone.Splash);
                Point prior=FieldPoint(anchor0);
                foreach(var node in Exposure.Trace){
                    var tile=At(node);
                    if(zone.Kind==IceThreat.Mode.Chain)g.DrawLine(new Pen(C("#FFDD65"),2.6),prior,tile);
                    g.DrawEllipse(null,new Pen(C("#FFF2AA"),2.4),tile,cell*.32,cell*.32);
                    prior=tile;
                }
            }
            g.Pop();
        }
        var pen=new Pen(C(active),2.4){LineJoin=PenLineJoin.Round};
        if(Air||Jump)pen.DashStyle=DashStyles.Dash;
        void Connect(Point a,Point b){
            if((a-b).Length<.1)return;
            g.DrawLine(pen,a,b);
            var d=b-a;d.Normalize();var mid=a+(b-a)*.62;
            if((b-a).Length>cell*.92){
                var v=new Vector(-d.Y,d.X);var edge=new Pen(C(active),1.6);
                g.DrawLine(edge,mid,mid-d*5+v*3);g.DrawLine(edge,mid,mid-d*5-v*3);
            }
        }
        Point TilePoint(Point xy)=>FieldPoint(xy);
        var traces=new HashSet<(int,string,bool)>();
        foreach(var other in Others){
            var line=new Pen(C(other.Spawn.Optional?"#A1F3B660":"#8BADCFEF"),1.5);
            if(other.Spawn.Optional||other.Foe.Blink||other.HasAir)line.DashStyle=DashStyles.Dash;
            if(traces.Add((other.Spawn.route,other.Foe.id,other.Spawn.Optional)))foreach(var leg in other.Legs){
                if(leg.hidden||leg.dwell||leg.jump&&!other.Foe.Blink)continue;
                g.DrawLine(line,TilePoint(leg.Origin),TilePoint(leg.Target));
            }
            var relative=Clock.Time+(spawn.Start??0)-(other.Spawn.Start??0);
            if(other.View(relative) is Point extra)g.DrawEllipse(C(other.Spawn.Optional?"#D7F3B660":"#DDADCFEF"),null,TilePoint(extra),3,3);
        }
        if(Trace){
            foreach(var leg in Clock.Legs)
                if(!leg.hidden&&!leg.jump&&!leg.dwell)Connect(TilePoint(leg.Origin),TilePoint(leg.Target));
        }
        Point? prev=TilePoint(Clock.SpawnPoint);
        int upto=Jump?Math.Min(Route.Steps.Length,Position+7):Route.Steps.Length;
        int start=Jump?Math.Max(0,Position-2):0;
        if(start>0)prev=null;
        for(int i=start;i<upto&&!foe.Immobile;i++){
            var step=Route.Steps[i];
            if(step.cmd=="DISAPPEAR")prev=null;
            if(step.at==null)continue;
            var end=TilePoint(IceMotion.Place(step.at,step.random?null:step.offset));
            if(prev.HasValue&&(Air||Jump)&&step.cmd=="MOVE")Connect(prev.Value,end);
            prev=end;
            g.DrawEllipse(C("#0A1D26"),new Pen(C(active),1.5),end,4,4);
        }
        if(Air&&!Jump&&prev.HasValue&&!foe.Immobile)Connect(prev.Value,At(Route.end));
        if(!foe.Immobile&&!Jump)g.DrawEllipse(null,new Pen(C("#A6DCFF"),2),At(Route.end),cell*.37,cell*.37);
        var tip=Clock.Position is Point xy2?TilePoint(xy2):At(Location);
        var reserved=new List<Point>(3);
        if(Clock.Position!=null)reserved.Add(tip);
        if(Study?.Tile is {} hero)reserved.Add(At(hero));
        if(relayCell!=null){
            bool fire=second!.Fire;
            var center=At(relayCell);
            // Draw the helper above route lines but offset it when the enemy occupies its tile.
            bool shared=Clock.Position!=null&&(center-tip).Length<cell*.67;
            if(shared)center+=new Vector(cell*.32,-cell*.32);
            double radius=cell*(shared?.235:.326);
            reserved.Add(center);
            g.DrawEllipse(C("#FD15222D"),new Pen(C(fire?"#FFB561":"#65F3BC"),1.5),center,radius,radius);
            Draw(fire?"载":"兽",center,"#FFFFFF",Math.Clamp(radius*1.24,7,16));
        }
        if(Large){
            var cabinet=new Rect(x0-2,Math.Max(1,y0-4),cell*cols+4,cell*rows+7);
            Tags=IceWaitLabels.Layout(Clock,cell,cabinet,TilePoint,reserved);
            foreach(var tag in Tags){
                var r=tag.Box;
                var anchor=new Point(Math.Clamp(tag.Site.X,r.Left,r.Right),Math.Clamp(tag.Site.Y,r.Top,r.Bottom));
                var stroke=tag.Stop.op==Clock.Order?Mint:Amber;
                g.DrawLine(new Pen(C(stroke),.95),tag.Site,anchor);
                g.DrawRoundedRectangle(C("#FC202E36"),new Pen(C(stroke),.95),r,2,2);
                Draw(tag.Text,new Point(r.Left+r.Width/2,r.Top+r.Height/2),stroke,10);
            }
        }
        if(Clock.Position!=null){
            g.DrawEllipse(C(active),new Pen(C("#0D151A"),1.5),tip,cell*.35,cell*.35);
            Draw(Clock.Marker,tip,"#101D24",Math.Clamp(cell*.46,8,12));
        }
    }
}
