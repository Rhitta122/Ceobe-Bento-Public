namespace Tide;

// One early confirmation of an opening in a foreground, automatically
// observed N18 run. Never shorten every tick or weaken either observation.
internal sealed class GardenCadence
{
    long next,due;
    internal void Reset()=>next=due=0;
    internal void Drop()=>due=0;
    internal bool Take(long now){
        if(due==0||now<due)return false;
        long late=now-due;Drop();return late<=450;
    }
    internal const int Default=1900;
    // A partial mid-animation view is not a confirmation. It cancels a
    // pending ordinary pair only if it contradicts both views on a known
    // cell, a resource or the entry. Compare coordinates, never array order.
    internal static bool Contradicts(Board a,Board b){
        if(a.floor!=b.floor||b.rewrite||a.Garden==null||b.Garden==null)return true;
        var left=a.Garden;var right=b.Garden;
        bool Changed(int? u,int? v)=>u.HasValue&&v.HasValue&&u!=v;
        if(Changed(left.Candle,right.Candle)||Changed(left.Life,right.Life)||Changed(left.Hope,right.Hope))return true;
        var src=a.nodes[left.Origin];var dst=b.nodes[right.Origin];
        if(src.row!=dst.row||src.col!=dst.col)return true;
        for(int j=0;j<b.nodes.Count;j++){
            if(right.Weak.Contains(j))continue;
            var node=b.nodes[j];
            int pos=a.nodes.FindIndex(v=>v.row==node.row&&v.col==node.col);
            if(pos>=0&&!left.Weak.Contains(pos)&&node.type!=a.nodes[pos].type)return true;
        }
        return false;
    }
    internal int Delay(long began,long finished,Board? b,bool allow){
        if(!allow||began<next||finished<began||b is not {floor:9 or 10,auto:true,observed:false,rewrite:false,
             source:"窗口识别",Garden:{Eligible:true,Notice:false}}||!b.Valid())return Default;
        next=finished+3100;
        // The UI timer runs every 48 ms. Measure from the original capture,
        // allowing time already spent decoding, with no overlapping reads.
        int gap=(int)Math.Clamp(476-(finished-began),80,476);
        due=finished+gap;
        return gap;
    }
}
public sealed partial class Shell
{
    readonly GardenCadence gardenCadence=new();
    bool CanConfirm=>Catalog.Sui&&focused&&autoScan&&!closed&&!example&&!testing&&!gardenHold&&!run.Done&&run.Difficulty==18;
    void PlanConfirmation(long start,long now,Board? read,bool manual){
        bool can=!manual&&CanConfirm
            &&gardenSeen>0&&read?.Garden?.Eligible==true&&reading?.Map==read&&run.Steps.All(x=>x.board?.floor!=read.floor||x.board.Garden?.Anchor!=true);
        gardenCadence.Delay(start,now,read,can);
    }
    // A supplementary read cannot replace a normal scheduled observation.
    // Never apply a different screen (including a draft) as a confirmation.
    void ConfirmOpening(Reading input){
        var b=input.Map;
        if(!CanConfirm||b is not {auto:true}||!b.Valid()||reading?.Map is not {} prior||
           prior.source!="窗口识别"||prior.observed||prior.floor<9||!prior.Valid())return;
        if(!GardenFlow.SameView(prior,b)||b.rewrite){
            if(GardenCadence.Contradicts(prior,b)){autoPrev="";gardenSeen=0;}
            return;
        }
        Apply(input,false,false);
    }
}
