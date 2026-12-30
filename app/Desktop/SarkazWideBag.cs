using Bento.Kitchen;
namespace Tide;

// Centered 20:9 Sarkaz inventory. The expanded strip and the title ink are
// independent of OCR. Read only complete cells, never infer the next row.
internal static class SarkazWideBag {
    sealed record Cell(int Col,int Y,bool Tool);
    static bool Conflict(Box[] words,int h){
        string[] veto={"确认","选择","选取","购买","出售","已售","售罄","已购","已消耗","结算","投资系统",
            "商店","刷新成功","售价","折扣","价格","探索结束","本次探索","奖励","招募","领取",
            "放弃","兑换","¥","￥","$","战斗胜利","行动结束","战斗失败","出发前往","通道封锁"};
        return words.Any(p=>{
            var s=p.text.Replace(" ","");
            return s=="刷新"||veto.Any(k=>s.Contains(k,StringComparison.Ordinal))||
                p.y<h*.88&&s.Length>0&&s!="0"&&s.All(char.IsDigit);
        });
    }
    internal static HeldSheet? Read(BitmapSource src,Box[] words){
        int w=src.PixelWidth,h=src.PixelHeight;
        if(!Catalog.Sarkaz||h<480||w/(double)h is <2.14 or >2.30||words.Length<24||Conflict(words,h))return null;
        int X(double dx)=>(int)Math.Round(.5*w+h*dx);
        int Row(double y)=>(int)Math.Round(h*y);
        int Lane(int c)=>X(-.102+(c-1)*.542);
        bool Footer(string name,double dx)=>words.Any(t=>t.text==name&&Math.Abs(t.x-X(dx))<.038*h&&
            t.y>.93*h&&t.y+t.h<h&&t.h/h is >.014 and <.044);
        if(!Footer("干员",.59)||!Footer("编队",.8))return null;
        if(src.Format!=PixelFormats.Bgra32&&src.Format!=PixelFormats.Bgr32&&src.Format!=PixelFormats.Pbgra32)
            src=new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0);
        var buf=new byte[4*w*h];src.CopyPixels(buf,w*4,0);
        // Only the expanded shelf has both the downward chevron and the
        // white left-hand frame. Footer numbers never count as item evidence.
        bool White(double dx,double dy){
            int r=Math.Max(1,Row(.0025));
            for(int y=Row(dy)-r;y<=Row(dy)+r;y++)for(int x=X(dx)-r;x<=X(dx)+r;x++){
                int k=4*(w*y+x);
                if(Math.Min(buf[k+2],Math.Min(buf[k],buf[k+1]))>190)return true;
            }
            return false;
        }
        if(!White(-.89,.945)||!White(-.86,.898)||!White(-.86,.986)||
           !White(-.828,.916)||!White(-.828,.941)||!White(-.841,.928)||!White(-.815,.928)||
           White(-.841,.916)||White(-.815,.916))return null;
        // A notification may cover the last column even if OCR missed its
        // text. The left two lanes may not stand in for that column.
        if(White(.677,.144)&&White(.677,.163)&&White(.677,.178)&&
           White(.64,.161)&&White(.715,.161)&&White(.677,.126)&&White(.677,.196))return null;
        if(words.Any(p=>p.x>X(.73)&&p.y>h*.10&&p.y<h*.25&&p.text.Length>=3))return null;
        // A loot heading is a veto, unless the entire phrase is proven to
        // be part of this cell's description after matching its name AND icon.
        var loot=words.Where(t=>t.text.Replace(" ","").Contains("战利品")).ToList();
        int bottom=Row(.88);
        var cells=new List<Cell>();
        bool Cyan(int x,int y){
            int k=4*(y*w+x);
            return Math.Min(buf[k],buf[k+1])>110&&Math.Min(buf[k],buf[k+1])-buf[k+2]>46&&
                Math.Abs(buf[k]-buf[k+1])<56;
        }
        bool Tool(int x,int y)=>words.Any(t=>Math.Abs(t.x-x)<.02*h&&Math.Abs(t.y+t.h*.5-y)<.01*h&&
            Catalog.Items.Any(i=>i.type=="支援道具"&&i.name==t.text));
        for(int c=0;c<3;c++){
            int x=Lane(c),start=-1,end=-1;
            for(int y=0;y<=bottom;y++){
                int ink=0;
                if(y<bottom)for(int px=x-Row(.01);px<x+Row(.105);px++)if(Cyan(px,y))ink++;
                if(ink>=Math.Max(2,h/650)){if(start<0)start=y;end=y;}
                else if(start>=0&&(y-end>Math.Max(2,h/270)||y==bottom)){
                    int cy=(start+end+1)/2;
                    if(start>0&&end-start+1>=.011*h&&end-start+1<.035*h){
                        bool tool=c==0&&cy<h*.20&&Tool(x,cy);
                        // The first support tool has a caption directly
                        // above it. Its name sits one text line lower.
                        cells.Add(new(c,tool?cy-Row(.028):cy,tool));
                    }
                    start=-1;
                }
            }
        }
        var rows=new List<List<Cell>>();
        foreach(var cell in cells.OrderBy(m=>m.Y)){
            if(rows.Count==0||cell.Y-rows[^1][0].Y>h*.01)rows.Add(new());
            rows[^1].Add(cell);
        }
        if(rows.Count is <4 or >5)return null;
        var ys=rows.Select(g=>g.Average(t=>t.Y)).ToArray();
        double pitch=(ys[^1]-ys[0])/(ys.Length-1);
        if(pitch/h is <.165 or >.185||ys[0]>.18*h||
           ys.Where((y,j)=>Math.Abs(ys[0]+j*pitch-y)>.009*h).Any())return null;

        // Pink state badges are checked locally even when OCR omits them
        // or reads 巳使用. Never reinstate a used item or learn a stack count.
        bool OnLabel(Box word,int x,int y)=>word.x>=x&&word.x<x+.39*h&&Math.Abs(word.y+word.h*.5-y)<.029*h;
        // An unlocated spent marker could belong to any item. Do not silently
        // treat the other rows as usable until the badge can be placed.
        if(words.Any(t=>(t.text.Replace(" ","") is "已使用" or "巳使用" or "己使用" or "已用")&&
            !cells.Any(m=>OnLabel(t,Lane(m.Col),m.Y))))return null;
        bool Used(int x,int y){
            int ink=0;
            for(int py=Math.Max(0,y-Row(.019));py<Math.Min(bottom,y+Row(.019));py++)
            for(int px=x+Row(.255);px<x+Row(.37);px++){
                int k=(py*w+px)*4,r=buf[k+2];
                if(r>102&&r-buf[k+1]>21&&r-buf[k]>8)ink++;
            }
            return ink>h*h*.00006||words.Any(t=>OnLabel(t,x,y)&&
                (t.text.Replace(" ","").Contains("使用")||t.text.Replace(" ","")=="已用"||t.text.Contains("消耗")));
        }
        var found=new List<Item>();var seen=new HashSet<string>(StringComparer.Ordinal);
        int[] byColumn=new int[3];int full=0;
        for(int j=0;j<rows.Count;j++){
            var row=rows[j].OrderBy(m=>m.Col).ToArray();
            if(row.Length<2||row.Length>3||row.Where((m,c)=>m.Col!=c).Any()||
               j!=rows.Count-1&&row.Length!=3)return null;
            // A partial last row contributes observed titles to Unread only.
            // Do not assume the final unoccupied slot contains a third title.
            if(ys[j]+.67*pitch>bottom)continue;
            if(ys[j]-.10*pitch<0)return null;
            full++;
            int before=found.Count,descriptions=0;
            foreach(var m in row){
                int x=Lane(m.Col),y=m.Y;
                if(m.Tool)continue;
                if(words.Any(p=>p.text.Length>=4&&Math.Abs(p.x-x)<.047*h&&
                    p.y+p.h*.5-y>.14*pitch&&p.y+p.h*.5-y<.33*pitch))descriptions++;
                if(Used(x,y))continue;
                var labels=words.Where(p=>Math.Abs(p.x-x)<.026*h&&Math.Abs(p.y+p.h*.5-y)<.009*h&&
                    p.h/h is >=.014 and <=.04&&p.w/h is >=.035 and <=.38).ToArray();
                if(labels.Length!=1)continue;
                var it=HeldReader.Resolve(labels[0].text);
                if(it==null||!SarkazInventoryGrid.Matches(it,buf,w,h,x,y,pitch))continue;
                if(!seen.Add(it.id))return null;
                loot.RemoveAll(p=>p.text.Length>=8&&Math.Abs(p.x-x)<.03*h&&p.x+p.w<x+.38*h&&
                    p.y+p.h*.5-y>.14*pitch&&p.y+p.h*.5-y<.62*pitch&&
                    it.desc?.Contains(p.text,StringComparison.Ordinal)==true);
                found.Add(it);byColumn[m.Col]++;
            }
            if(descriptions<2||found.Count-before<2)return null;
        }
        if(loot.Count>0||full<4||byColumn.Min()<2||found.Count<10||found.Count*4<full*9)return null;
        return new HeldSheet(found.ToArray(),cells.Count-found.Count);
    }
}
