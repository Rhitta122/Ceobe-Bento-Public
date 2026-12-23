using I=Tide.IceIntel;
using static Tide.V2;
namespace Tide;

// Configuration review. Group names start over in each fragment. Retain holes
// in the attainable set and avoid adding independent per-enemy maxima.
internal static class IceTotals {
    internal record Summary(int Fixed,int Groups,int[] Main,int[] Side,bool Flags,bool Conflict) {
        internal string Counts=>Conflict?"待核":Describe(Main);
        internal string Caption=>Conflict?"随机编组待核":"主波 "+Counts+(Flags?" · 特殊计数":"");
    }
    static string Describe(int[] values){
        var text=new List<string>();int i=0;
        while(i<values.Length){
            int start=values[i],end=start;
            while(++i<values.Length&&values[i]==end+1)end++;
            text.Add(end==start?start.ToString():end==start+1?start+"、"+end:start+"–"+end);
        }
        return string.Join("、",text);
    }
    internal static Summary Solve(I.StageData z,bool road){
        var main=new List<I.Spawn>();var eventList=new List<I.Spawn>();
        bool special=false,disputed=false;
        foreach(var p in z.entries)foreach(var q in p.schedule){
            if(q.Extra||q.hidden!=null&&!(q.Road&&road))continue;
            if(p.extra&&!q.Road){eventList.Add(q);continue;}
            main.Add(q);
            special|=q.specialCount||p.skipCounter;
            disputed|=p.disputed;
        }
        (int fixedSize,int groups,int[] sums) Sums(List<I.Spawn> items){
            var fixedSize=items.Where(q=>q.group==null&&q.pack==null).Sum(q=>q.count);
            var sums=new[]{fixedSize};int groups=0;
            foreach(var set in items.Where(q=>q.group!=null||q.pack!=null).GroupBy(q=>(q.wave,q.fragment,q.group))){
                if(set.Key.group==null)disputed=true;
                var sizes=new HashSet<int>();groups++;
                foreach(var packet in set.GroupBy(e=>e.pack is string tag?"p"+tag:"i"+e.index)){
                    if(packet.Any(e=>e.pack!=null)&&packet.Count(e=>e.anchor)!=1)disputed=true;
                    sizes.Add(packet.Sum(e=>e.count));
                }
                if(set.Any(e=>e.blankOption))sizes.Add(0);
                sums=sums.SelectMany(x=>sizes.Select(y=>x+y)).Distinct().OrderBy(x=>x).ToArray();
            }
            return (fixedSize,groups,sums);
        }
        var basic=Sums(main);var visitors=Sums(eventList);
        return new(basic.fixedSize,basic.groups,disputed?Array.Empty<int>():basic.sums,visitors.sums,special,disputed);
    }
    internal static string Brief(Stage stage,I.StageData z){
        var p=Solve(z,false);
        return stage.enemies.Length+" 种敌人  ·  "+p.Caption;
    }
}
public sealed partial class Shell {
    UIElement SpawnTotals(I.StageData z,bool preview){
        bool hasRoad=IceRoad.Applies(z);
        var baseSet=IceTotals.Solve(z,false);
        bool active=hasRoad&&IceRoad.Holds(run);
        var bonus=hasRoad?IceTotals.Solve(z,true):null;
        var here=(active||preview)&&bonus!=null?bonus:baseSet;
        var content=V();
        void Add(string note,bool warn=false)=>content.Children.Add(WrapText(note,12,warn?Amber:Sub,M(0,5)));
        if(here.Conflict)
            Add("同一包出现多个随机组标记，国服与简表有差异。保留路线供核对，不把每个候选相加。",true);
        else{
            Add($"主波固定 {here.Fixed}，随机组 {here.Groups} 组。同一波的同一段里每组只选一项，整包一起计。");
            if(bonus!=null)Add($"常规 {baseSet.Counts}  /  计入路网 {bonus.Counts}。"+
                (active?"本局已登记。":preview?"本次只作试算。":"本局未登记。"));
            if(here.Side.SequenceEqual(new[]{0,1}))Add("另有 0 或 1 名可选来客。鸭爵、高普尼克和流泪小子互斥。");
            if(here.Flags)Add("含特殊计数单位。这里按配置出场次数列出，无法直接换成面板进度。",true);
            if(z.id is "ro3_n_5_7" or "ro3_e_5_7")Add("末波木裂战士上路 2 或 3，下路 3 或 4。路网多 10 只染污躯壳。看到 57 仍要核对两路。");
        }
        Add("不计密文隐藏组、触发分支及战斗中召唤。面板总数以本局为准，不能用来倒推剩余时间。");
        content.Visibility=Visibility.Collapsed;
        var toggle=Pill("核对出敌数  ▾",()=>content.Visibility=content.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible,
            false,true,25,6);
        return MarginOf(V(Pair(WrapText(((active||preview)&&bonus!=null?"路网 · ":"")+here.Caption,12,here.Conflict||here.Flags?Amber:Mint,M(0,4)),toggle),content),M(0,6,0,0));
    }
}
