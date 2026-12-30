using System.Security.Cryptography;
namespace Tide;

// Kept by one shell and called on its serialized capture worker. No frame,
// screenshot or derived pixels outlive this read. Only offer names can change.
internal sealed class TicketAssist {
    internal readonly record struct Scope(string Topic,int Epoch,long Run,long Window);
    Scope? active;
    string? key;
    string[]? saved;
    long last,after;
    internal int Passes{get;private set;}
    internal int Reuses{get;private set;}
    void Drop(){key=null;saved=null;}
    internal static bool Conflict(Reading r)=>r.Map!=null||r.Glimpse!=null||r.Held!=null||r.Shop!=null||
        r.Match!=null||r.Ambiguous||r.Prompt!=""||r.Event!=""||r.MovementPanel||r.CoveredTitle||
        r.ScoutPanel!=null||r.BattleBoxes.Length!=0||r.BattleProof.Length!=0||r.Tempo!=IceTempo.None||r.Goods.Length!=0;
    internal async Task<Reading> Read(Reading read,BitmapSource frame,Scope? scope,long now){
        if(active!=scope||now<last||now-last>6500){
            Drop();active=scope;after=0;
        }
        last=now;
        if(scope is not {} s||s.Window==0||s.Topic!=Catalog.Topic||Conflict(read)||
           read.Width!=frame.PixelWidth||read.Height!=frame.PixelHeight||
           read.RosterCandidates is not {Source:"招募列表",Eligible:false,Panel:null,Mark:not null} hit){
            Drop();return read;
        }
        try{
            var sample=RosterReader.PrepareTicket(frame,read.Words,hit);
            if(sample==null){Drop();return read;}
            // Always compare the same normalized name strips used for this vote.
            // Loose visual similarity cannot carry one voucher into another.
            string token=Convert.ToHexString(SHA256.HashData(sample.Pixels));
            if(token==key){
                Reuses++;
                if(saved==null||saved.Length<=hit.Names.Length||hit.Names.Except(saved).Any())return read;
                return read with{RosterCandidates=hit with{Names=saved.ToArray()}};
            }
            Drop();
            if(now<after||!SquadLabels.PrepareTicketFont().IsCompletedSuccessfully)return read;
            after=now+4100;
            Passes++;
            var fit=await RosterReader.ExpandTicket(sample,hit).ConfigureAwait(false);
            if(Catalog.Topic!=s.Topic){Drop();return read;}
            key=token;
            if(ReferenceEquals(fit,hit))return read;
            saved=fit.Names.ToArray();
            return read with{RosterCandidates=fit};
        }catch(Exception e)when(e is not (OutOfMemoryException or OperationCanceledException)){
            Drop();return read;
        }
    }
}

// All timings are local to this shell. Retain the normal due time when making
// short re-reads, not the previous cards, images or a claim of acquisition.
internal sealed class NarrowTicketPace {
    TicketAssist.Scope? owner;
    long due,allowAfter;
    int extra;
    bool latched;
    internal static bool Matches(Reading read,LunchCard? card){
        if(read.RosterCandidates is not {Source:"招募列表",Eligible:false,Mark:not null,
                Panel:null,Opening:null,Selected:null,Review:null} hit||
            card is not {Ticket:true}||hit.Names.Length<6||card.Names.Length!=hit.Names.Length||
            read.Hovered!=null||TicketAssist.Conflict(read))return false;
        return CompactTicket.Locate(read.Words,read.Width,read.Height,out _,out _,out _);
    }
    // Coalesce with earlier map, hover or receipt deadlines. Never leave a
    // background timer polling a static voucher.
    internal long Next(TicketAssist.Scope? scope,bool visible,long start,long finish,long ordinary){
        if(scope is not {Topic:"blackflow",Window:not 0} current||finish<start){
            owner=null;due=0;latched=false;return ordinary;
        }
        if(owner!=current){due=0;latched=false;owner=current;}
        if(!visible)latched=false;
        // A ticket first seen while cooling down must not start a burst
        // several seconds later without any new transition.
        else if(start<allowAfter)latched=true;
        if(start>=due)due=0;
        long elapsed=finish-start;
        const int delay=390;
        if(due==0&&!latched&&visible&&elapsed<=850&&start>=allowAfter){
            due=finish+1900;
            allowAfter=finish+8200;
            latched=true;extra=0;
        }
        if(due==0)return ordinary;
        if(visible&&extra<2&&elapsed<=850&&finish+delay+Math.Max(600,elapsed+205+48)<=due){
            extra++;
            return Math.Min(ordinary,finish+delay);
        }
        // A focus confirmation may be earlier than the regular deadline.
        // Honor it without silently discarding the original capture.
        if(ordinary<due)return ordinary;
        long resume=Math.Max(finish+205,due);
        due=0;
        return Math.Min(ordinary,resume);
    }
}
