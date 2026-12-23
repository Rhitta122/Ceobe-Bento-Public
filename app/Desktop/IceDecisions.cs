using static Tide.V2;
using BG=Tide.BossGuide;
namespace Tide;

// Read-only interpretation. The sources are omitted from all learning, queue and result types.
internal static class IceLessons {
    internal record Shot(string bv,int part,double at,string author,string digest);
    internal record Card(string id,string topic,string title,string observation,string rule,string limit,string when,Shot[] clips);
    internal record Author(string uid,string bv,string name,int second,int third);
    internal record Book(int schema,int difficulty,Card[] cards,Author[] critics,string @operator);
    static readonly string[] Topics={"path2","path5","pair","loss","shop","two","bank","draft"};
    public static readonly Book? Library=Read();
    public static bool Accept(Book b){
        if(b.schema!=1||b.difficulty!=15||b.@operator!="圣聆初雪"||b.critics?.Length!=2||
            b.cards?.Length!=8||!b.cards.Select(c=>c.id).SequenceEqual(Topics))return false;
        if(b.critics.Any(t=>(t.uid,t.bv,t.second,t.third) is not
            (("1683678","BV1km1FBJEWa",842,1091) or ("432131619","BV12NCABZEa3",513,630)))||
            b.critics.Select(a=>a.uid).Distinct().Count()!=2)return false;
        return b.cards.All(c=>c.clips.Length>0&&c.clips.All(x=>
           (x.bv,x.part) is ("BV17DAzzYEm5",1) or ("BV1481EByEst",4 or 5)
            &&x.at>=0&&x.at<12000&&x.digest.Length==64&&x.digest.All(Uri.IsHexDigit)));
    }
    static Book? Read(){
        try{
            var b=Catalog.Read<Book>("data/sami/decisions.json");
            return Accept(b)?b:null;
        }catch(Exception e)when(e is IOException or JsonException or NullReferenceException or ArgumentException or UnauthorizedAccessException){return null;}
    }
    public static string Source(string id,int part,double at)=>
        $"https://www.bilibili.com/video/{id}/?p={part}&t={Math.Max(0,(int)Math.Floor(at)-1)}";
    // The current voucher, price, elite level and party remain authoritative. The clip cannot add a candidate.
    public static string Guidance(BG.Pick p,BG.Plan plan,bool exact){
        if(exact&&plan.Target.Wood&&p.Person.name=="酒神"&&p.Skill.slot==2){
            if(!p.Enough)return p.Check?"先核希望余额。":"先核希望与手动预留，暂不算入本战。";
            return "精一 S2 自然回技，按基础速度从部署算，7 级约 30 秒、专三 25 秒。猫另留 5 费，实战看再部署。";
        }
        if(!exact||p.Person.name!="圣聆初雪"||p.Skill.slot is not (2 or 3))return "";
        if(!p.Enough)return p.Check?"先核对这张券的希望余额。":"希望不足，暂不把她计入下一战。";
        var entry=IceReach.Info?.actors.GetValueOrDefault(p.Person.name)?.skills.FirstOrDefault(k=>k.slot==p.Skill.slot);
        if(entry?.levels.Length!=10)return "";
        int Gap(int level){var data=entry.At(level);return data.need-data.initial;}
        bool elite2=p.Direct||p.Promote;
        if(p.Skill.slot==3){
            if(!elite2)return "三技能需要精二。";
            return $"精二后 S3 从部署到就绪，7 级约 {Gap(7)} 秒、专一 {Gap(8)} 秒、专三 {Gap(10)} 秒。"+
                "需诱导时，开技当刻目标就要在扩大范围内。另核免疫和落点。";
        }
        string more=plan.Cover("开局")==0||plan.Cover("前排")==0?"先补能撑过前段的人。":"请单独核对早期清线。";
        return $"S2 自动暖机，7 级约 {Gap(7)} 秒"+(elite2?$"，专三约 {Gap(10)} 秒。":"。")+more;
    }
    public static string Decision(Card c,Run r,bool closed){
        if(closed)return c.id switch {
            "two" or "bank"=>"已有替代或当前价格不值，先保留源石锭。储备兑换按本局确认框重新核价。",
            "draft"=>"短板已有对应人选。即使零希望，也先看队伍容量和下一关的实际需要。",
            _=>"通路不成立，划掉这个选项。竖移需实线和抗干扰指数，想进树篱还要另留 1 点。"};
        if(c.id is "two" or "bank"){
            int cost=c.id=="two"?6:4;
            var wallet=LunchCoach.Purse(r);
            if(wallet.Total is not int n)return "本局源石锭待核。按画面实际价格与当前缺口重算。";
            if(wallet.DipsInto(cost))return wallet.Status+$"按录像的 {cost} 锭会动用预留。先核对实际价格和希望。";
            string delta=n<cost?$"还差 {cost-n} 锭":$"购买后余 {n-cost} 锭";
            return $"本局记录 {n} 锭。假设仍按录像的 {cost} 锭计算，{delta}。核对商店现价和希望后再决定。";
        }
        if(c.id=="draft"){
            int? hope=DraftGuide.Hope(r);
            var goal=BG.Resolve(r);
            string gap=goal==null||!BG.Active(r)?"请先核对难度和目标结局。":BG.Available(r).Length==0?"请先登记本局干员。":
                BG.Build(r,goal).Cover("前排")==0?"本局还缺前排，可先比较零希望自疗位。":"已有前排人选，另核续航与对空。";
            return (hope.HasValue?$"记录剩余 {hope} 希望。":"希望待核。")+gap;
        }
        if(c.id is "shop" or "loss")return "用最新明牌核对可达性。原生节点和密文改写分别记录，改写前的建议不能沿用。";
        return "只比较已确认连线。每次竖移消耗 1 点抗干扰指数，进树篱还需另留 1 点。";
    }
}

public sealed partial class Shell{
    UIElement DecisionPanel(bool game,int start=0){
        if(IceLessons.Library is not {} dbk)return WrapText("未读到跨作者案例，当前仍可使用年度样本。");
        var frame=new Border();
        int index=Math.Clamp(start,0,dbk.cards.Length-1);
        bool blocked=false;
        void Draw(){
            var card=dbk.cards[index];
            var left=V(T("萨米   /   N15    ·    8 个选择",14,Mint,true,M(0,0,0,8)));
            for(int i=0;i<dbk.cards.Length;i++){
                int id=i;
                var c=dbk.cards[id];
                var pick=Pill((id+1).ToString("00")+"    "+c.title,()=>{index=id;blocked=false;Draw();},id==index,true,32,9);
                pick.HorizontalAlignment=HorizontalAlignment.Stretch;
                pick.HorizontalContentAlignment=HorizontalAlignment.Left;
                pick.ToolTip=c.when;left.Children.Add(MarginOf(pick,M(0,0,0,4)));
            }
            left.Children.Add(WrapText("路线、商店和招募案例仅供对照，不计入问号样本或抓位得分。",12,Sub,M(1,7,3,0)));
            var body=V(T(card.topic+"    /    "+card.title,16,Mint,true),
                WrapText(card.when,13,Amber,M(0,5,0,8)),T("录像里能确认",12,Muted,true),
                WrapText(card.observation,14,Ink,M(0,3,0,6)));
            var refs=new WrapPanel();
            foreach(var s in card.clips){
                string label=s.author+"   P"+s.part+"   "+AnnualStudy.Time(s.at);
                var t=Pill(label,()=>Link(IceLessons.Source(s.bv,s.part,s.at),label),false,false,25,8);
                t.ToolTip=s.bv+"    "+s.at.ToString("0.###")+" 秒";
                refs.Children.Add(MarginOf(t,M(0,1,6,3)));
            }
            body.Children.Add(refs);
            body.Children.Add(Rule(9));
            string on=card.id switch{"draft"=>"还缺位置","bank" or "two"=>"券有用",_=>"通路已核"};
            string off=card.id switch{"draft"=>"已有替代","bank" or "two"=>"没有缺口",_=>"路不通"};
            var options=H(T("假设",12,Muted,true,M(0,5,9,0)),
                Pill(on,()=>{blocked=false;Draw();},!blocked,true,26,8),Pill(off,()=>{blocked=true;Draw();},blocked,true,26,8));
            body.Children.Add(options);
            if(!blocked)body.Children.Add(WrapText(card.rule,13,Ink,M(0,5)));
            body.Children.Add(WrapText(IceLessons.Decision(card,run,blocked),13,Mint,M(0,6)));
            body.Children.Add(WrapText("边界   /   "+card.limit,12,Sub,M(0,6)));
            if(card.id is "bank" or "two" or "draft"){
                body.Children.Add(MarginOf(Pill("按本局券面与希望比较  ›",()=>OpenCoach(game,2),false,true,28,8),M(0,10,0,3)));
            }
            if(card.id is "bank" or "shop" or "two")body.Children.Add(ShopDesk(game));
            var ls=Scroll(left);ls.Width=game?242:254;ls.Margin=M(0,0,13,0);
            frame.Child=StyleKit.Left(ls,Scroll(body));
        }
        Draw();return frame;
    }
    UIElement SnowEvidence(int slot){
        var row=new WrapPanel();
        row.Children.Add(T("机制核对",11,Sub,true,M(0,4,6,0)));
        foreach(var author in IceLessons.Library!.critics){
            int at=slot==3?author.third:author.second;
            string label=author.name+" "+AnnualStudy.Time(at);
            row.Children.Add(Pill(label,()=>Link(IceLessons.Source(author.bv,1,at),label),false,false,25,7));
        }
        row.Children.Add(Pill("PRTS ↗",()=>Link("https://prts.wiki/w/圣聆初雪","圣聆初雪 · 国服机制"),false,false,25,7));
        return MarginOf(row,M(0,4));
    }
}
