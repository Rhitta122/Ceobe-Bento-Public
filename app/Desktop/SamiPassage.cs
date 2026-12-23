namespace Tide;

// The price of a dotted line must be affordable before arriving. The effect
// of confirmed tablets applies in declaration order, before entering the maze.
// Other returns (shopping, dispatch, random drops) are observations only.
internal enum SamiCredit { None,Migration,Plunder,Full }
internal readonly record struct SamiPassage(int Before,bool Vertical,SamiCredit Credit,bool Maze,bool Amber=false,
    SamiCredit[]? Extra=null,bool OnVictory=false){
    internal const int Cap=6;
    internal int Charges=>(Vertical?1:0)+(Maze?1:0);
    internal int AtNode=>Before-(Vertical?1:0);
    int Apply(int from,SamiCredit kind)=>kind switch{
        SamiCredit.Full=>Math.Max(Cap,from),
        SamiCredit.Migration or SamiCredit.Plunder=>Math.Min(Amber?99:Math.Max(Cap,from),from+1),
        _=>from
    };
    internal int Available{
        get{
            int n=Apply(AtNode,Credit);
            if(Extra!=null)foreach(var kind in Extra)n=Apply(n,kind);
            return n;
        }
    }
    internal int After=>Available-(Maze?1:0);
    internal bool Valid=>Before is >=0 and <=99&&AtNode>=0&&After>=0&&Credit is >=SamiCredit.None and <=SamiCredit.Full&&
        (Extra is not {Length:>0}||Credit!=SamiCredit.None&&Extra.All(k=>k is >SamiCredit.None and <=SamiCredit.Full))&&
        !(Maze&&OnVictory);
    internal static string Caption(SamiCredit credit)=>credit switch{
        SamiCredit.Full=>"迁徙协语",SamiCredit.Plunder=>"掠夺协语",SamiCredit.Migration=>"普通迁徙",_=>"无回补"
    };
    internal int Collected(int reward,bool amber){
        if(!Valid||reward is <0 or >99)throw new ArgumentOutOfRangeException(nameof(reward));
        return Math.Min(amber?99:Math.Max(Cap,After),After+reward);
    }
    internal IEnumerable<string> Lines(){
        if(!Valid)throw new InvalidOperationException("抗干扰不足");
        if(Vertical)yield return "纵移 −1 余 "+AtNode;
        if(Credit!=SamiCredit.None){
            int here=AtNode;
            foreach(var kind in (Extra??Array.Empty<SamiCredit>()).Prepend(Credit)){
                int next=Apply(here,kind);
                yield return (OnVictory?"若战后领取":"")+Caption(kind)+(next>here?
                    (kind==SamiCredit.Full?"回至 ":" +1 余 ")+next:here==Cap?"已满 "+Cap+" 点":"维持 "+here+" 点");
                here=next;
            }
        }
        if(Maze)yield return "入迷境 −1 余 "+After;
    }
    internal static void Check(Action<bool,string> ok){
        // BV1a4421X7Jx 27:06 / 28:50 / 28:52 / 28:53.
        var first=new SamiPassage(6,true,SamiCredit.None,false);
        ok(first.Valid&&first.Charges==1&&first.After==5&&first.Collected(1,false)==6,
            "弄假成真 · 6 点纵移后 5 点，战后实际领到 1 才恢复到 6");
        var second=new SamiPassage(0,false,SamiCredit.Full,true);
        ok(second.Valid&&second.AtNode==0&&second.Available==6&&second.After==5&&second.Charges==1&&
            !(second with{Vertical=true}).Valid&&!(second with{Credit=SamiCredit.None}).Valid,
            "迁徙 · 零点沿横线到树篱，回满再进洞余 5。节点奖励不能垫付到达费");
        // BV14Pz3Y7Ekk 22:43, two separate drops in a single move.
        var both=new SamiPassage(6,true,SamiCredit.Full,true);
        ok(both.Valid&&both.Charges==2&&both.After==5&&
            string.Join("，",both.Lines())=="纵移 −1 余 5，迁徙协语回至 6，入迷境 −1 余 5",
            "迁徙协语 · 到达前纵移一次，回满再扣入洞费。趋同性按两次扣费计算");
        ok(first.Collected(2,false)==6&&first.Collected(2,true)==7&&
            new SamiPassage(0,false,SamiCredit.None,false).Charges==0&&!new SamiPassage(1,true,SamiCredit.None,true).Valid,
            "到账才认回补，常规上限六，琥珀伤痕单列。普通树篱纵移兼入洞至少需要两点");
        var paid=new SamiPassage(4,true,SamiCredit.Plunder,false);
        var shop=paid with{Before=paid.After};
        ok(paid.AtNode==3&&paid.After==4&&shop.AtNode==3&&shop.After==4&&
            paid.Charges+shop.Charges==2&&!(paid with{Before=0}).Valid,
            "灌木掠夺 · 先纵移到失与得、再到行商，两个确认框都显示 4 减 1，两次过点各回 1");
        var plus=new SamiPassage(6,false,SamiCredit.Migration,false);
        ok(plus.After==6&&(plus with{Amber=true}).After==7&&(plus with{Before=8,Credit=SamiCredit.Full}).After==8&&
            (plus with{Before=0,Maze=true}).After==0&&!(plus with{Before=0,Vertical=true}).Valid,
            "普通迁徙只回一点，即使明确标记也不能用未到手的回补预付纵移");
    }
}
