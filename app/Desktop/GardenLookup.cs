using static Tide.V2;
using GS=Tide.GardenStudy;
namespace Tide;
internal static class GardenLookup
{
    internal static string[] Terms(string value)=>value.Trim().Split(
        new[]{' ','　','\n','\t','、',',','，'},StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
    // Only explicitly named operators count for "可用干员". A mention
    // of a possible replacement is searchable but never a recorded hire.
    internal static bool Fits(GS.Case row,int shelf,string[] terms,Stage? stage,string[] available,bool stageOnly,bool partyOnly){
        if(shelf!=0&&row.Shelf!=shelf||stageOnly&&!row.Matches(stage))return false;
        if(partyOnly&&!available.Any(n=>row.Op==n||row.Skills.ContainsKey(n)))return false;
        if(terms.Length==0)return true;
        string fields=string.Join(" ",row.Bv,row.Stage,row.Variant,row.Label,row.Op,row.Seen,row.Use,row.Clock,
            string.Join(" ",row.Skills.Select(t=>t.Key+" S"+t.Value)));
        return terms.All(k=>fields.Contains(k,StringComparison.OrdinalIgnoreCase));
    }
}
public sealed partial class Shell
{
    string gardenFind="";
    bool gardenSameStage,gardenSameParty;
    void ClearGardenLookup(){gardenFind="";gardenSameStage=gardenSameParty=false;gardenReview=-1;}
    UIElement GardenSearch(bool game,Stage? stage,string[] available,int count){
        void Commit(){gardenReview=-1;GardenDraw(game);}
        var controls=H();
        if(!game){
            var input=Input(gardenFind,"干员、关名、机制、BV 或技能。空格隔开多个关键词。");
            input.Width=192;input.MaxLength=72;
            System.Windows.Automation.AutomationProperties.SetName(input,"研习关键词");
            void Search(){gardenFind=input.Text.Trim();Commit();}
            input.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;Search();}};
            var slot=new Grid{Width=192};
            var clue=T("干员、关名或机制",13,Sub,false,M(11,0));
            clue.IsHitTestVisible=false;clue.VerticalAlignment=VerticalAlignment.Center;
            void Hint()=>clue.Visibility=input.Text==""&&!input.IsKeyboardFocusWithin?Visibility.Visible:Visibility.Hidden;
            input.TextChanged+=(_,_)=>Hint();input.IsKeyboardFocusWithinChanged+=(_,_)=>Hint();Hint();
            slot.Children.Add(input);slot.Children.Add(clue);
            controls.Children.Add(MarginOf(slot,M(0,0,6,0)));
            controls.Children.Add(Pill("搜索",Search,false,true,30,7));
        }else if(gardenFind!="")controls.Children.Add(T("含关键词",13,Skin.Second,true,M(0,0,8)));
        var match=Pill("同关",()=>{gardenSameStage=!gardenSameStage;Commit();},gardenSameStage,true,30,7);
        match.ToolTip=stage?.Label??"先在关卡打法里选关";match.IsEnabled=gardenSameStage||stage!=null;
        var squad=Pill("可用干员",()=>{gardenSameParty=!gardenSameParty;Commit();},gardenSameParty,true,30,7);
        squad.ToolTip=available.Length==0?"先在本局干员中确认可用名单":string.Join("、",available);
        squad.IsEnabled=gardenSameParty||available.Length!=0;
        controls.Children.Add(match);controls.Children.Add(squad);
        controls.Children.Add(Pill("清空",()=>{ClearGardenLookup();GardenDraw(game);},false,true,30,7));
        controls.Children.Add(T(count+" 条",13,Skin.Second,true,M(6)));
        var row=V(controls);
        if(gardenSameStage||gardenSameParty||game&&gardenFind!=""){
            var notes=new List<string>();
            if(gardenSameStage)notes.Add("关卡   "+(stage?.Label??"待选"));
            if(gardenSameParty)notes.Add("按 "+available.Length+" 名可用干员核对姓名与技能记录");
            if(game&&gardenFind!="")notes.Add("含 "+gardenFind);
            row.Children.Add(WrapText(string.Join("    /    ",notes),12,Sub,M(0,5)));
        }
        return MarginOf(row,M(0,0,0,7));
    }
}
