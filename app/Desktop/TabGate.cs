// Compiled into both Tide and the standalone .NET Framework helper.
namespace Tide {
    internal sealed class TabGate {
        bool armed;
        long releasedAt=-1,last=-1000;
        internal void Reset(){armed=false;releasedAt=-1;}
        internal bool Sample(long ms,bool down,bool modified){
            if(!down){
                if(releasedAt<0)releasedAt=ms;
                if(ms-releasedAt>=65)armed=true;
                return false;
            }
            releasedAt=-1;
            if(!armed)return false;
            armed=false; // also latch Alt+Tab until Tab itself is released
            if(modified||ms-last<210)return false;
            last=ms;
            return true;
        }
    }
}
