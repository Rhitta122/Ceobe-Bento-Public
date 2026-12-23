using static Tide.V2;

namespace Tide;

public sealed partial class Shell
{
    string? lightSource;
    int lightTarget=-1,lightStart=-1;
    void ResetLight(){lightSource=null;lightTarget=lightStart=-1;}
    GardenLight.Line? LightLine(Board b,int target,GardenLight.Result result)=>
        result.At(lightTarget==target&&lightSource==b.Signature()?lightStart:-1);

    void LightPanel(StackPanel side,Board b,int target,bool game){
        var menu=GardenLight.Find(run,b,target);
        if(LightLine(b,target,menu) is not {} path){
            var empty=WrapText(menu.Why,13,Amber,M(0,5));empty.Name="LightMissing";side.Children.Add(empty);return;
        }
        int index=Array.IndexOf(menu.Lines,path);
        var head=T("开路试算  /  "+path.Entry(b),14,Skin.Second,true,M(0,4,0,2));head.Name="LightFrom";
        var content=V();
        if(menu.Lines.Length>1){
            var alt=Pill($"换线  {index+1}/{menu.Lines.Length}",()=>{
                lightTarget=target;lightSource=b.Signature();lightStart=menu.Lines[(index+1)%menu.Lines.Length].First;
                GardenDraw(game);
            },false,true,27,7);alt.Name="SwitchLight";
            alt.ToolTip="每个起步格只列一条最短路径。先看耗火，再看相连问号数和本局条件。";
            content.Children.Add(Pair(head,alt));
        }else content.Children.Add(head);
        var trace=WrapText(path.Coordinates(b),14,Skin.Light,M(0,8,0,3));trace.Name="LightPath";content.Children.Add(trace);
        var fee=WrapText($"用 {path.Reveal} 点揭开。"+path.Budget(),14,path.Fire>=path.Through?Skin.Accent:Amber,M(0,5));
        fee.Name="LightBudget";content.Children.Add(fee);
        content.Children.Add(WrapText("首格连着 "+path.Adjacent.Length+" 个问号。金色虚线假定每格一次通过，不计补火。先核能否点选，过一格再看新亮线。",12,Sub,M(0,5)));
        side.Children.Add(MarginOf(GardenFrame(content,10,Skin.Tile),M(0,8)));
    }
}
