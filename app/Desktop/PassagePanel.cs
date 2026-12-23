using static Tide.V2;
namespace Tide;
public sealed partial class Shell {
    int chosenField;
    bool costsOnly;
    UIElement PassagePanel(bool game,FieldNotes.Set d){
        var notes=FieldNotes.Notes;
        int index=Math.Clamp(chosenField,0,notes.Length-1);
        var book=notes[index];var src=book.source;
        var picker=V();
        for(int i=0;i<notes.Length;i++){
            int k=i;
            var n=notes[k];
            bool chosen=k==index;
            int count=n.ledger.Count(x=>x.vertical);
            string rank=(k+1).ToString("00");
            var header=Pair(CoachLabel(rank+"   "+(n.group switch{"focus"=>"专题","additional"=>"抽样","verification"=>"满点复核",_=>"读数复核"}),chosen?Mint:Ink,13),
                T(count==0?"走法对照":$"纵移 {count} 次",12,Sub));
            var item=Flat(V(header,WrapText(n.title,13,chosen?Ink:Sub,M(0,4))),
                ()=>{chosenField=k;costsOnly=false;ShowIcePanel(game,5);},n.source.title,chosen?Slate:Bg,9);
            item.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            picker.Children.Add(MarginOf(item,M(0,0,4,5)));
        }
        var left=Scroll(picker);left.Width=game?265:215;left.Margin=M(0,0,12);
        var timeline=V();
        var lines=book.ledger.ToDictionary(b=>b.at);
        var steps=book.steps.ToDictionary(b=>b.at);
        var times=lines.Keys.Union(steps.Keys).OrderBy(x=>x);
        var intro=V(WrapText(book.title,16,Mint),WrapText(book.lesson,13,Ink,M(0,6)),
            WrapText(src.date+"    "+src.Location+"   ·   "+src.title,11,Sub,M(0,0,4,8)));
        var tabs=new WrapPanel();
        void Switch(bool value){costsOnly=value;ShowIcePanel(game,5);}
        tabs.Children.Add(Pill("完整经过",()=>Switch(false),!costsOnly,false,26,9));
        if(book.ledger.Length>0)tabs.Children.Add(Pill("只看收支  "+lines.Count,()=>Switch(true),costsOnly,false,26,9));
        intro.Children.Add(MarginOf(tabs,M(0,0,0,8)));
        foreach(var t in times){
            bool pay=lines.TryGetValue(t,out var bill);
            if(costsOnly&&!pay&&lines.Count>0)continue;
            var detail=V();
            if(pay)detail.Children.Add(WrapText(bill!.Text(),13,Mint));
            if(steps.TryGetValue(t,out var step))detail.Children.Add(WrapText(step.note,13,Ink,M(0,pay?4:0,0,0)));
            var link=Stamp(src,t,"›",bill?.Text()??step?.note??"");link.Width=101;
            timeline.Children.Add(CoachStrip(StyleKit.Left(MarginOf(link,M(0,0,7)),detail),pay,7));
        }
        var total=notes.Sum(x=>x.ledger.Length);
        var moves=notes.Sum(x=>x.ledger.Count(v=>v.vertical));
        var head=WrapText($"萨米 N15    /    {notes.Length} 段早期录像，抽查 {total} 处收支，含 {moves} 次纵移。纵移先扣，过点才回补，入迷境再扣。",13,Ink,M(0,0,0,10));
        return Area(head,StyleKit.Left(left,Area(intro,Scroll(timeline))),
            WrapText("时码可跳转原片。只列核过的片段，两笔之间可能另有消耗或回补。补充录像与年度预测样本分开。",12,Sub,M(0,5)));
    }
}
