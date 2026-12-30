namespace Tide;

// Synthetic OCR coordinates and currency ink. No captured frames or journal.
internal static class CompactStallChecks {
    internal static void Run(Action<bool,string> check){
        if(!Catalog.Sami)throw new InvalidOperationException("紧凑行商测试需要萨米主题");
        var names=Catalog.Items.Where(t=>t.type=="收藏品"&&t.name.Length is >=3 and <=6&&
            !t.name.Contains("投资")&&!t.name.Contains("购买")&&!t.name.Contains("招募券")&&
            HeldReader.Resolve(t.name)?.id==t.id).DistinctBy(t=>t.id).Take(6).Select(t=>t.name).ToArray();
        if(names.Length!=6)throw new InvalidOperationException("缺少测试所需的萨米藏品");
        var prices=new[]{8,16,1,12,8,8};
        var pixels=new byte[1920*1080*4];
        var words=new List<Box>{
            new("坎诺特",88,640,120,32),new("离开",1670,833,90,40),
            new("前瞻性投资系统",683,248,201,27),new("217",762,378,77,50),
            new("招募券",1517,247,108,28)
        };
        void Triangle(int left,int cy){
            for(int j=0;j<=30;j++)for(int i=-(j*3/5);i<=j*3/5;i++){
                int p=4*((cy-15+j)*1920+left+18+i);
                pixels[p]=206;pixels[p+1]=225;pixels[p+2]=34;pixels[p+3]=255;
            }
        }
        BitmapSource Paper(){
            var image=BitmapSource.Create(1920,1080,96,96,PixelFormats.Bgra32,null,pixels,1920*4);
            image.Freeze();return image;
        }
        Stall? Scan(BitmapSource image,params Box[] extra)=>
            StallReader.Read(image,words.Concat(extra).ToArray()).GetAwaiter().GetResult();
        Slot? At(Stall? shelf,int index)=>shelf?.Rows.SingleOrDefault(r=>r.Item.name==names[index]);
        int[] xs={669,948,1224,1503};
        for(int i=0;i<6;i++){
            int x=xs[i<2?i+1:i-2],top=i<2?234:518,bottom=i<2?502:784;
            string text=prices[i].ToString();
            words.Add(new Box(names[i],x+14,top+12,26*names[i].Length,27));
            words.Add(new Box("价格",x+207,bottom-76,42,18));
            words.Add(new Box(text,x+250-19*text.Length,bottom-44,19*text.Length,29));
            if(i!=2)Triangle(x+202-19*text.Length,bottom-30);
        }
        var missing=Scan(Paper());
        check(At(missing,2) is {Price:null}&&At(missing,3)?.Price==12,"紧凑行商 · 缺货币标志不借邻格价格");
        Triangle(xs[0]+183,754);
        var full=Paper();
        var result=Scan(full);
        check(result is {Rows.Length:6,Money:null,Detail:false}&&
            Enumerable.Range(0,6).All(i=>At(result,i)?.Price==prices[i]),
            "紧凑行商 · 双排分格 8、16 / 1、12、8、8，投资和券不当作藏品或余额");
        var conflict=Scan(full,new Box("2",1179,740,19,29),new Box("售罄",1574,643,76,25));
        check(At(conflict,3) is {Price:null}&&At(conflict,5) is {Sold:true,Price:null}&&At(conflict,1)?.Price==16,
            "紧凑行商 · 重叠数字及售罄不报价，不影响同列另一行");
        foreach(var text in new[]{"确认出售","确认投资","确认刷新","余额不足","确认购买"})
            check(Scan(full,new Box(text,1340,714,132,28))==null,"紧凑行商 · 货架被弹窗遮挡时拒绝 "+text);
        // Wallet and exit remain still while the shelf scrolls vertically.
        var fixedWords=words.ToArray();
        words.Clear();words.AddRange(fixedWords.Take(2));
        words.AddRange(fixedWords.Skip(2).Select(b=>b with{y=b.y+101}));
        Array.Clear(pixels,0,pixels.Length);
        for(int i=0;i<6;i++){
            int x=xs[i<2?i+1:i-2],bottom=i<2?502:784;
            Triangle(x+202-19*prices[i].ToString().Length,bottom+71);
        }
        var scrolled=Scan(Paper());
        check(scrolled?.Rows.Length==6&&Enumerable.Range(0,6).All(i=>At(scrolled,i)?.Price==prices[i]),
            "紧凑行商 · 上下滚动后的双排仍按格匹配");
        words.Clear();words.AddRange(fixedWords);
        // Check the original layout on the same theme and viewport.
        Array.Clear(pixels,0,pixels.Length);
        words.RemoveRange(2,words.Count-2);
        for(int i=0;i<3;i++){
            double x=(619+207*i)*1.5;
            words.Add(new Box(names[i],x+18,265,26*names[i].Length,32));
            words.Add(new Box("价格",x+217,462,42,21));
            words.Add(new Box(prices[i].ToString(),x+218,501,34,32));
            Triangle((int)x+166,520);
        }
        var standard=Scan(Paper());
        check(standard?.Rows.Length==3&&Enumerable.Range(0,3).All(i=>At(standard,i)?.Price==prices[i]),
            "紧凑行商 · 同分辨率普通货架仍用原列距");
    }
}
