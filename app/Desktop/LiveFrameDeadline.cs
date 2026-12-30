using System.Threading;
namespace Tide;

// Live inputs only. The inherited deadline spans retries and cross-theme probes,
// never timers, UI callbacks, file imports or a later capture. It bounds admission
// and delivery, not the lifetime of an OCR call that still owns its bitmap.
internal sealed class LiveFrameDeadline
{
    internal sealed class Expired : OperationCanceledException { }
    static readonly AsyncLocal<long?> active=new();
    readonly long end;
    internal LiveFrameDeadline(long started)=>end=started+9000;
    internal static long Limit(long local)=>Math.Min(local,active.Value??long.MaxValue);
    internal static void CheckActive(){
        if(active.Value is long at && Environment.TickCount64>=at)throw new Expired();
    }
    internal void Check(){
        if(Environment.TickCount64>=end)throw new Expired();
    }
    internal Task<T> Run<T>(Func<Task<T>> read)=>Task.Run(async()=>{
        var saved=active.Value;
        active.Value=Limit(end);
        try{
            CheckActive();
            var result=await read().ConfigureAwait(false);
            CheckActive();
            return result;
        }catch(Exception ex)when(ex is not (Expired or OutOfMemoryException)){
            // A late failure belongs to this discarded sample, too.
            CheckActive();
            throw;
        }finally{active.Value=saved;}
    });
}
