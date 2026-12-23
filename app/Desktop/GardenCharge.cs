using BG=Tide.BossGuide;
using R=Tide.IceReach;
using static Tide.V2;
namespace Tide;

// Shared CN skill data only. No stage assumptions from other themes and no
// substitution of template mastery for a skill confirmed in this run.
internal static class GardenCharge
{
    internal static R.Actor? Index(string name){
        if(!BG.Actors.TryGetValue(name,out var meta)||R.Info?.actors.GetValueOrDefault(name) is not R.Actor a
            ||a.name!=name||a.skills.Length==0||a.skills.Length!=meta.moves.Length)return null;
        for(int i=0;i<a.skills.Length;i++){
            var s=a.skills[i];
            if(s.slot!=i+1||s.rank!=meta.moves[i].phase||s.name!=meta.moves[i].name||s.unlock!=1||
                s.levels.Length is not (7 or 10)||s.type is not ("PASSIVE" or "MANUAL" or "AUTO"))return null;
        }
        return a;
    }
    internal static int Demand(R.Skill s,int level)=>Math.Max(s.rank,level>=8?2:level>=5?1:0);
    internal static string Grade(int level)=>level switch{8=>"专一",9=>"专二",10=>"专三",_=>level+" 级"};
    internal static int? Gap(R.Skill s,int level,int? current=null){
        if(level<=0||level>s.levels.Length||s.type=="PASSIVE")return null;
        var d=s.At(level);
        int max=d.need*Math.Max(1,s.Stocks(level));
        int value=current??d.initial;
        return value<0||value>max||d.need<=0?null:Math.Max(0,d.need-value);
    }
    internal static string Eligibility(R.Skill s,int level,int rank,bool inTeam,bool projected=false){
        string view=projected?$"试算券后精{rank}"+(!inTeam?" · 目标阵容另核":""):!inTeam?"未列入本关可用名单":rank<0?"精英待核":"本局精"+rank;
        int want=Demand(s,level);
        if(!inTeam||rank<0||rank<want)return view+"    ·    仅查表"+(want>0?"，需精"+want:"");
        return view+"    ·    精英条件满足，等级另核";
    }
    internal static string Numbers(R.Skill s,int level){
        if(s.type=="PASSIVE")return "被动生效    ·    无需攒技力，按特性和触发条件核对。";
        var d=s.At(level);
        string n=$"{s.Use}开启    ·    {s.Charge}    ·    初始 {d.initial} / 消耗 {d.need}";
        int uses=s.Stocks(level),max=uses*d.need;
        string cap=uses>1?(SkillReserve.Boost(s.id)?"\n蓄力 ":$"\n{uses} 次上限 ")+max:"";
        string time=s.ammo?"    ·    弹药制":d.duration is >0?$"    ·    基础持续 {d.duration:0.##} 秒":"";
        if(SkillReserve.Boost(s.id)&&d.duration is >0&&SkillReserve.Span(s,level,max) is double full&&full!=d.duration)
            time=$"    ·    普通 {d.duration:0.##} 秒 / 蓄满 {full:0.##} 秒";
        return n+cap+time;
    }
    internal static string Need(R.Skill s,int level,string text){
        if(s.type=="PASSIVE")return "";
        int? amount=null;
        if(text.Length>0){
            if(!int.TryParse(text,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out int amountRead)
                ||amountRead<0||amountRead>999)return "请填非负整数。留空按基础初始技力计算。";
            amount=amountRead;
        }
        var d=s.At(level);int scale=Math.Max(1,s.Stocks(level)),max=scale*d.need;
        int? gap=Gap(s,level,amount);
        if(gap==null)return "超出该档基础上限 "+max+"，请核对技能、等级和本局修正。";
        string state=amount==null?"从初始算":"按已填读数";
        string how=gap==0?"技力够用一次":(amount==null?"首次使用":"这次使用")+$"还差 {gap} 技力";
        if(SkillReserve.Progress(s,level,amount??d.initial) is {Length:>0} reserve)
            how=SkillReserve.Boost(s.id)?(amount??d.initial)==max?reserve+"，本次为强化档":
                    (gap==0?"已够普通档":"普通还差 "+gap+" 技力")+"，"+reserve:
                gap==0?reserve:how+"，"+reserve;
        return state+"，"+how+"。";
    }
    internal static string Tip(R.Skill s)=>s.id switch{
        "skchr_radian_1"=>"对应戴乌。核对阻挡与撤回时机。",
        "skchr_radian_2"=>"对应赛柯。录像中的桑特拉需要三技能。",
        "skchr_radian_3"=>"对应桑特拉。先看协同范围，末波预留回收失败的补位。",
        "skchr_phatm2_2"=>"等待自动启动，再核对「本能的召唤」和部署费用。",
        _ when SkillReserve.Note(s) is {Length:>0} special=>special,
        "skchr_sbell2_3"=>"专一按国服表 36/53。诱导看开技时的范围、免疫与路径。",
        _=>s.type=="PASSIVE"?"":s.ammo?"弹药打完的时机随目标而变，不能按固定时长排后续技能。":
            s.type=="AUTO"?"达到技力后还要满足触发条件，不能当成手动留技。":
            !s.Natural?"攻击或受击次数取决于实际接敌，不能按秒换算。":""
    };
}
public sealed partial class Shell
{
    // Inline disclosure keeps the guide, its scroll position and the voucher intact.
    FrameworkElement GardenSkillLine(bool game,UIElement headline,string name,int rank,bool inTeam,int preferred=0,bool projected=false,Func<bool>? allowedNow=null){
        var slot=new Border{Visibility=Visibility.Collapsed};
        var owner=new Border{Margin=M(9,0,0,0)};
        var result=V(Pair(headline,owner),slot);
        void Toggle(){
            if(slot.Visibility==Visibility.Visible){
                slot.Child=null;slot.Visibility=Visibility.Collapsed;Label(owner,false,Toggle);return;
            }
            if(allowedNow!=null&&!allowedNow())return;
            slot.Visibility=Visibility.Visible;
            slot.Child=GardenCharge.Index(name) is {} a
                ?ChargeCard(game,a,rank,inTeam,preferred,projected)
                :WrapText("技能表缺失或与当前干员资料不符。先核对版本。",12,Amber,M(0,4));
            Label(owner,true,Toggle);
            // Keep the top line with the fold control and the current SP visible even on the compact page.
            for(DependencyObject? p=VisualTreeHelper.GetParent(result);p!=null;p=VisualTreeHelper.GetParent(p)){
                if(p is not ScrollViewer area)continue;
                area.UpdateLayout();
                var y=result.TranslatePoint(new Point(0,0),area).Y;
                double bottom=y+result.ActualHeight-area.ViewportHeight+6;
                if(bottom>0||y<0)area.ScrollToVerticalOffset(Math.Max(0,area.VerticalOffset+Math.Min(y,Math.Max(0,bottom))));
                break;
            }
        }
        static void Label(Border owner,bool shown,Action toggle){
            var b=Pill(shown?"收起  ▴":"技力  ▾",toggle,shown,true,25,7);
            b.ToolTip="按实际技能、等级和当前技力查缺口，不修改本局。";b.Name="ChargeFold";
            owner.Child=b;
        }
        Label(owner,false,Toggle);return result;
    }
    internal UIElement ChargeCard(bool game,R.Actor a,int rank,bool inTeam,int preferred,bool projected=false){
        int num=preferred>=1&&preferred<=a.skills.Length?preferred:1;
        int level=rank==0&&inTeam&&a.skills[num-1].rank==0?4:7;
        var lines=V();var panel=Boxed(lines,Skin.Tile,0,9,M(0,4,6,4));panel.Name="ChargeCard";
        void Build(){
            lines.Children.Clear();
            var s=a.skills[num-1];
            string name=a.name+"    S"+num+" "+s.name;
            lines.Children.Add(WrapText(name+"    /    "+GardenCharge.Grade(level)+"试算",14,Skin.Accent));
            var skills=new WrapPanel{Margin=M(0,5,0,2)};
            foreach(var t in a.skills){
                int i=t.slot;
                var b=Pill("S"+i,()=>{if(num==i)return;num=i;Build();},num==i,true,24,8);b.Name="ChargeS"+i;
                b.ToolTip=t.name;skills.Children.Add(b);
            }
            lines.Children.Add(skills);
            var levels=new WrapPanel();
            foreach(int j in Enumerable.Range(1,s.levels.Length)){
                int v=j;
                var b=Pill(v<=7?v.ToString():GardenCharge.Grade(v),()=>{if(level==v)return;level=v;Build();},v==level,true,24,7);
                b.Name="ChargeL"+v;b.Margin=M(0,1,4,3);
                levels.Children.Add(b);
            }
            lines.Children.Add(levels);
            bool allowed=inTeam&&rank>=GardenCharge.Demand(s,level);
            lines.Children.Add(WrapText(GardenCharge.Eligibility(s,level,rank,inTeam,projected),12,allowed?Skin.Second:Amber,M(0,2)));
            lines.Children.Add(WrapText(GardenCharge.Numbers(s,level),13,Skin.Light,M(0,3)));
            if(s.type!="PASSIVE"){
                var msg=WrapText(GardenCharge.Need(s,level,""),13,Skin.Accent,M(0,3));msg.Name="ChargeNeed";
                bool total=s.Stocks(level)>1;
                if(!game&&!projected){
                    var box=Input("",total?"填当前总技力，含已存次数。留空用基础初始值":"填当前技力，留空用基础初始值");box.MaxLength=4;box.Width=62;box.Name="ChargeReading";
                    box.Padding=M(6,2);box.MinHeight=27;box.Height=27;
                    int selected=level;
                    box.TextChanged+=(_,_)=>msg.Text=GardenCharge.Need(s,selected,box.Text.Trim());
                    lines.Children.Add(Pair(msg,H(T(total?"总技力":"读数",12,Sub,false,M(6,0,5)),box)));
                }else lines.Children.Add(msg);
                lines.Children.Add(WrapText(projected?"本次只按券面预排，不计天赋与藏品。开技还需核对实际等级和本关资格。":game?"基础值未加天赋和藏品。技力差不等于等待秒数。":total?"总数包含已存技力，不计天赋与藏品。技力差不等于秒数。":"基础值未加天赋和藏品。切换后清空读数，技力差不等于等待秒数。",12,Sub,M(0,4)));
            }
            string tip=GardenCharge.Tip(s);
            if(tip.Length>0)lines.Children.Add(WrapText(tip,12,Skin.Second,M(0,3)));
        }
        Build();return panel;
    }
}
