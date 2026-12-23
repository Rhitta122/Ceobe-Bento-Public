using static Tide.V2;
using GV=Tide.GardenVisits;
namespace Tide;

public sealed partial class Shell
{
    string visitTerms="";
    int visitShelf,visitIndex;
    UIElement GardenVisitDesk(bool game){
        if(GV.All is not {} book)return WrapText("天师府战例暂不可用。分队与入境试算仍可使用。",14,Sub);
        string kind=GV.Shelves[visitShelf];
        var list=book.Clips.Where(t=>t.Fits(kind,GardenLookup.Terms(visitTerms))).ToArray();
        var controls=H();
        controls.Children.Add(Pick(kind,GV.Shelves,j=>{visitShelf=j;visitIndex=0;GardenDraw(game);},109));
        if(!game){
            var query=Input(visitTerms,"通宝、关名或原作编号");query.Name="VisitInput";query.MaxLength=72;query.Width=165;
            System.Windows.Automation.AutomationProperties.SetName(query,"天师府战例关键词");
            void Search(){visitTerms=query.Text.Trim();visitIndex=0;GardenDraw(false);}
            query.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;Search();}};
            var go=Pill("搜索",Search,false,true,30,8);go.Name="VisitSearch";
            controls.Children.Add(MarginOf(query,M(9,0,6,0)));controls.Children.Add(go);
        }
        var reset=Pill("全部战例",()=>{visitShelf=0;visitIndex=0;visitTerms="";GardenDraw(game);},false,true,30,9);
        reset.Name="VisitAll";controls.Children.Add(reset);
        var tally=T($"{book.Author}   /   {list.Length} 条",14,Skin.Accent,true);tally.Name="VisitCount";
        var bar=V(Pair(controls,tally),Rule(9));
        if(list.Length==0)return Area(bar,WrapText("没有符合筛选的战例。点「全部战例」恢复列表。",14,Sub));
        int at=Math.Clamp(visitIndex,0,list.Length-1);
        var body=V();var links=V();var row=list[at];
        for(int i=0;i<list.Length;i++){
            int j=i;var entry=list[j];bool on=j==at;
            var info=V(WrapText(entry.Title,14,on?Skin.Accent:Ink),
                T(entry.Kind+"   /   "+entry.Clock(0)+(entry.Cup?"   /   仙术杯":""),12,Sub,false,M(0,5)));
            var button=Flat(info,()=>{visitIndex=j;GardenDraw(game);},entry.Title,on?Skin.Tile:"Transparent",10);
            button.Name="VisitClip"+j;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            if(on)button.Loaded+=(_,_)=>button.BringIntoView();
            links.Children.Add(MarginOf(button,M(0,0,7,2)));
        }
        body.Children.Add(Pair(T(row.Grade+"    /    "+(row.Cup?"仙术杯 · 选手视角":"天师府分队"),13,Skin.Second,true),
            T(row.Bv,12,Skin.Ghost)));
        body.Children.Add(WrapText(row.Title,20,Skin.Accent,M(0,8,4,7)));
        void Line(string tag,string value){
            body.Children.Add(T(tag,13,Skin.Second,true,M(0,10)));
            body.Children.Add(WrapText(value,14,Ink,M(0,4,9,1)));
        }
        Line("画面",row.Seen);Line("本局怎样用",row.Use);
        body.Children.Add(MarginOf(Boxed(WrapText(GV.Context(run,row),13,Skin.Light),Skin.Tile,0,10),M(0,8,7,2)));
        Line("适用边界",row.Limit);
        var jump=new WrapPanel();
        for(int i=0;i<row.Times.Length;i++){
            int k=i;var button=Pill(row.Clock(k)+" ↗",()=>Link(row.Link(k)),false,true,28,8);
            button.Name="VisitTime"+k;button.ToolTip="打开哔哩哔哩原作，定位到这一秒";
            jump.Children.Add(MarginOf(button,M(0,2,5,2)));
        }
        body.Children.Add(Rule(10));body.Children.Add(jump);
        body.Children.Add(WrapText("时码按公开录像标注。这里只核对画面，不把对局推断登记为实选或胜率。",12,Sub,M(0,6,4,5)));
        return Area(bar,GardenSplit(Scroll(body),Scroll(links),game?265:223,true));
    }
}
