using System.Windows.Threading;
namespace Tide;

public sealed partial class Shell
{
    internal static void ReviewSwitches(string output,Action<bool,string> check,List<string> timings){
        var ui=Dispatcher.CurrentDispatcher;
        var frame=new DispatcherFrame();
        Exception? fault=null;
        ui.BeginInvoke(new Action(async()=>{
            try{await ReviewAsync(output,check,timings);}
            catch(Exception ex){fault=ex;}
            finally{frame.Continue=false;}
        }));
        Dispatcher.PushFrame(frame);
        if(fault!=null)throw fault;
    }
    static async Task ReviewAsync(string output,Action<bool,string> check,List<string> timings){
        string Folder(string topic)=>System.IO.Path.Combine(output,"travel",topic);
        int owner=Environment.CurrentManagedThreadId;
        Catalog.Set("sami");
        using var source=new Journal(Folder("sami"),SeedExample);
        var win=new Shell(source,true,true,true){ShowActivated=false,ShowInTaskbar=false};
        var snapshot=JsonSerializer.Serialize(source.Current);
        string? applied=null;
        int touches=0;
        void Finish(string id,Journal journal,bool linked){
            using(journal){
                if(!Application.Current.Dispatcher.CheckAccess()||Environment.CurrentManagedThreadId!=owner||linked||id=="sami")
                    throw new InvalidDataException("主题交接线程");
                if(journal.Current.Id==1&&journal.Current.Map!=null&&journal.Current.Bag.Count>0){
                    applied=id;touches++;
                }
            }
        }
        void Start(string id)=>win.SwitchTo(id,Folder,Finish);
        try{
            var pending=new List<long>();
            long began=0;var clock=Stopwatch.StartNew();
            var pulse=new DispatcherTimer(TimeSpan.FromMilliseconds(12),DispatcherPriority.Normal,(_,_)=>{
                pending.Add(clock.ElapsedMilliseconds-began);began=clock.ElapsedMilliseconds;
            },Dispatcher.CurrentDispatcher);
            try{
                foreach(string key in new[]{"sui","sarkaz","blackflow","sui"}){
                    int count=touches;var t0=clock.Elapsed.TotalMilliseconds;
                    Start(key);
                    double caller=clock.Elapsed.TotalMilliseconds-t0;
                    bool ready=win.ThemeLoading;
                    check(Catalog.Sami&&win.Skin.Id=="sami"&&win.run==source.Current,"等待 "+key+" 时留在原主题和原记录");
                    await win.ThemeTask;
                    check(applied==key&&touches==count+1&&Catalog.Sami&&Environment.CurrentManagedThreadId==owner,"回到窗口线程交接 "+key);
                    check(ExpeditionSkin.Needed(key).Length==0&&ExpeditionSkin.Artwork(key)?.IsFrozen==true&&ExpeditionSkin.Artwork("guide-"+key)?.IsFrozen==true,"跨线程图片已冻结 "+key);
                    using var verify=new Journal(Folder(key));
                    check(verify.Current.Map!=null&&verify.Current.Bag.Count>0,"已提交的演示地图和物品 "+key);
                    timings.Add($"prepare {key} caller={caller:F2} total={clock.Elapsed.TotalMilliseconds-t0:F1} ms pending={ready}");
                }
            }finally{pulse.Stop();}
            timings.Add($"dispatcher samples={pending.Count} largest-gap={(pending.Count==0?0:pending.Max())} ms");
            check(pending.Count>0,"后台建档期间窗口线程能继续派发事件");
            int before=touches;
            Start("blackflow");Start("sui");Start("sarkaz");
            await win.ThemeTask;
            check(touches==before+1&&applied=="sarkaz","连续切换只接手最后一项");
            before=touches;
            Start("sui");win.RequestTopic("sami");await win.ThemeTask;
            check(touches==before&&!win.ThemeLoading,"重选当前主题取消在途切换");
            Start("sui");win.memoDrafts["保护"]=("","未保存");await win.ThemeTask;
            check(touches==before&&win.memoDrafts.ContainsKey("保护"),"等待中产生笔记草稿时取消");
            win.memoDrafts.Clear();
            Start("sui");win.busy=true;await win.ThemeTask;win.busy=false;
            check(touches==before&&Catalog.Sami,"等待中开始读图时不交接");
            var blocked=Folder("blocked");File.WriteAllText(blocked,"故障测试");
            win.SwitchTo("blackflow",_=>blocked,Finish);await win.ThemeTask;
            check(touches==before&&win.status.Text.Contains("未切换")&&!win.ThemeLoading,"新路径不可用时仍可继续使用");
            win.following=true;Start("blackflow");win.following=false;await win.ThemeTask;
            check(touches==before,"失去官方游戏前台时停止联动");
            check(Catalog.Sami&&snapshot==JsonSerializer.Serialize(source.Current),"全部尝试保留原档案");
            Start("sui");win.Close();await win.ThemeTask;
            check(touches==before&&win.closed,"窗口关闭后不重开");
            using var empty=await Task.Run(()=>Catalog.Prepare("sarkaz",Folder("fresh"),false));
            check(empty.Current.Sarkaz!=null&&empty.Current.Map==null&&empty.Current.Bag.Count==0&&Catalog.Sami,"实战空档不带演示内容");
        }finally{if(!win.closed)win.Close();}
    }
}
