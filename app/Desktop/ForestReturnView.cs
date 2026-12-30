using static Tide.V2;
using Swap=Tide.ForestReturn;

namespace Tide;

public sealed partial class Shell
{
    UIElement ForestReturnView(Action close){
        var summary=WrapText("",15,Mint);summary.Uid="复原建议";
        var switches=new Border();
        var list=V();var scrolling=Scroll(list);
        var marked=new HashSet<string>(StringComparer.Ordinal);
        Swap.Row[] rows=Array.Empty<Swap.Row>();
        bool checkedList=false,paid=false,keyPaid=false;
        int? level=null;
        int area=0,renderId=0;
        bool invalid=false;
        int? KeyLevel()=>run.UnclearLayer||run.PoolHold||run.Done||run.Floor is <1 or >6?null:
            RouteRead.For(run,6).RecordedLevel;
        long journal=run.Id;Goods[] records=Array.Empty<Goods>();
        bool Current(){
            if(invalid)return false;
            bool same=journal==run.Id&&records.SequenceEqual(run.Bag)&&LunchCoach.Black;
            if(same&&(!rows.Any(r=>r.Id==Swap.LostKey)||(area==run.Floor&&level==KeyLevel())))return true;
            invalid=true;
            marked.Clear();switches.Child=null;list.Children.Clear();
            checkedList=paid=keyPaid=false;
            summary.Text=same?"等级或区域已变化，请点「重选」再核对失落之钥。":"背包已变化，请重选这一轮能交出的藏品。";
            return false;
        }
        void Reset(){
            journal=run.Id;records=run.Bag.ToArray();
            invalid=false;area=run.Floor;
            level=records.Any(g=>g.id==Swap.LostKey||g.name=="失落之钥")?KeyLevel():null;
            rows=Swap.InspectAtLevel(records,level);marked.Clear();keyPaid=paid=checkedList=false;
            Render();scrolling.ScrollToTop();
        }
        void Render(){
            if(!Current())return;
            int token=++renderId;
            var plan=Swap.AfterReceipt(rows,marked,checkedList,paid,keyPaid);
            summary.Text=plan.Cue;
            string confirm=rows.Any(r=>r.Id==Swap.Detector)?"清单和猎印":"可交清单";
            var tools=H(Named(Pill((checkedList?"已核":"核对")+confirm,()=>{checkedList=!checkedList;if(!checkedList)keyPaid=false;Render();},checkedList,true,30),"核清复原清单"));
            if(rows.Any(r=>r.Kind==Swap.Group.Immediate&&marked.Contains(r.Id)))
                tools.Children.Add(Named(Pill(paid?"已核到账":"确认一次性收益已到账",()=>{paid=!paid;Render();},paid,true,30),"核清复原所得"));
            tools.Children.Add(T("  勾选 "+marked.Count+" 项",13,Sub));
            bool confirmKey=marked.Contains(Swap.LostKey)&&rows.Any(r=>r.Kind==Swap.Group.CappedKey);
            switches.Child=confirmKey?V(tools,Gap(4),
                Named(Pill(keyPaid?"已核这把钥匙的 50 锭":"确认 10 级且这把钥匙的 50 锭已到账",()=>{
                    if(token!=renderId||!Current())return;
                    keyPaid=!keyPaid;Render();
                },keyPaid,true,30),"核清钥匙到账")):tools;
            list.Children.Clear();
            foreach(var r in rows){
                bool on=marked.Contains(r.Id);
                var pick=Named(Pill(on?"已勾选":"勾选",()=>{
                    if(!marked.Remove(r.Id))marked.Add(r.Id);
                    checkedList=paid=keyPaid=false;Render();
                },on,true,30),"复原可选 · "+r.Name);
                var badge=r.Kind switch{Swap.Group.Chase=>"追猎负担",Swap.Group.Immediate=>"一次性",Swap.Group.Keep=>"留意代价",Swap.Group.CappedKey=>"核对到账",_=>"待核"};
                var color=plan.Suggestion==r.Id?Mint:r.Kind==Swap.Group.Keep?Amber:Sub;
                var title=Pair(T(r.Name,15,Ink,true),T(badge,13,color,true));
                var text=V(title,Gap(3),WrapText(r.Detail,13,Gray));
                var content=Pair(StyleKit.Left(MarginOf(Picture(r.Id,r.Name,42),M(0,0,10,0)),text),MarginOf(pick,M(12,0,0,0)));
                list.Children.Add(Boxed(content,on?"#23444B":Coal,7,10,M(0,0,0,5)));
            }
            if(rows.Length==0)list.Children.Add(WrapText("这里只比已录入、未使用、能对应黑流图鉴的藏品。核对全名后再来。",14,Gray));
        }
        Reset();
        var head=Pair(T("失与得   /   复原藏品",19,Ink,true),
            H(Named(Pill("重选",Reset,false,true,30),"清空复原试算"),Named(Pill("返回背包",close,false,true,30),"退出复原试算")));
        var top=V(head,Gap(6),WrapText("对照「复原藏品」只勾本次可交的。猎印会影响取舍，请核对背包是否记全。",13,Sub),
            Gap(9),switches,Gap(9),summary,MapRule(8));
        var foot=V(MapRule(7),WrapText("这里只试算。实际换成后，在背包移除交出的那一件，再补记实收。继续赞助时请重选。",13,Gray));
        return Area(top,scrolling,foot);
    }
}
