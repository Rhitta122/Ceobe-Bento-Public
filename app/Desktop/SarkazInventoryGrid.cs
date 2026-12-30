using Bento.Kitchen;
namespace Tide;

// A narrow, read-only Sarkaz inventory reader. Resolve an individual
// cyan title first. An icon can veto it, never supply or correct a name.
internal static class SarkazInventoryGrid {
    sealed record Mark(int Col,int X,int Y,Box Word);
    static bool Conflict(Box[] words){
        string[] negatives={"确认","选择","选取","购买","出售","已售","售罄","已购","已使用","已消耗",
            "投资系统","商店","刷新","售价","折扣","价格","结算","探索结束","本次探索","战斗结束",
            "奖励","招募","战利品","领取","放弃","兑换","¥","￥","$","战斗胜利","行动结束","战斗失败"};
        int prices=0;
        foreach(var box in words){
            string s=box.text.Replace(" ","");
            if(negatives.Any(t=>s.Contains(t,StringComparison.Ordinal)))return true;
            if(s.Length is >0 and <=4&&s.All(char.IsDigit)&&(s.Length>=2||++prices>=2))return true;
        }
        return false;
    }
    static int Middle(IEnumerable<int> src){
        var sorted=src.OrderBy(v=>v).ToArray();return sorted[sorted.Length/2];
    }

    // true/null vetoes fallback on a recognized but ambiguous shifted
    // grid. A normal header layout keeps its existing reader.
    internal static bool TryRead(BitmapSource src,Box[] words,bool headed,out HeldSheet? answer){
        answer=null;
        int w=src.PixelWidth,h=src.PixelHeight;
        if(!Catalog.Sarkaz||w<800||h<430||!headed&&words.Length<14)return false;
        int Column(double x)=>(x/w) switch{
            >=.105 and <=.235=>0,>=.375 and <=.555=>1,>=.66 and <=.895=>2,_=>-1
        };
        var titles=words.Where(p=>p.w>=.031*h&&p.w<.235*w&&p.h>=.014*h&&p.h<.044*h&&
            p.y>0&&p.y+p.h<.965*h&&p.x+p.w<=w&&Column(p.x)>=0&&p.text.Length is >=2 and <=24).ToArray();
        if(!headed&&(titles.Length<10||Enumerable.Range(0,3).Any(j=>titles.Count(p=>Column(p.x)==j)<2)))return false;
        // Skip the full pixel copy on unrelated automatic readings.
        if(!headed&&titles.Where(p=>Catalog.Items.Any(i=>i.type=="收藏品"&&i.name==p.text))
                         .Select(p=>p.text).Distinct().Take(3).Count()<3)return false;
        if(src.Format!=PixelFormats.Bgra32&&src.Format!=PixelFormats.Bgr32&&src.Format!=PixelFormats.Pbgra32)
            src=new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0);
        var buf=new byte[4*w*h];src.CopyPixels(buf,w*4,0);
        bool Cyan(Box p){
            int count=0,n=0,dim=0;
            int step=Math.Max(1,h/720);
            for(int y=(int)p.y;y<p.y+p.h;y+=step)
                for(int x=(int)p.x;x<p.x+p.w;x+=step){
                    int k=(y*w+x)*4;
                    int b=buf[k],g=buf[k+1],r=buf[k+2];
                    if(Math.Min(b,g)>110&&Math.Min(b,g)-r>45&&Math.Abs(b-g)<65)count++;
                    if(Math.Max(b,Math.Max(g,r))<125)dim++;
                    n++;
                }
            return n>0&&count>=n*.078&&dim>=n*.3;
        }
        var marks=titles.Where(Cyan).Select(p=>new Mark(Column(p.x),(int)Math.Round(p.x),
            (int)Math.Round(p.y+p.h*.5),p)).ToArray();
        bool shifted=headed&&marks.Count(m=>m.X>w*.79||m.Col==1&&m.X>w*.481)>=2;
        if(marks.Length<8||Enumerable.Range(0,3).Any(c=>marks.Count(m=>m.Col==c)<2))return shifted;
        var x0=Enumerable.Range(0,3).Select(c=>Middle(marks.Where(m=>m.Col==c).Select(m=>m.X))).ToArray();
        double span=(x0[2]-x0[0])*.5;
        if(headed&&span<w*.300)return false;
        if(span<w*.260||span>w*.357||Math.Abs(x0[0]+x0[2]-2*x0[1])>w*.012)return shifted;
        if(Conflict(words))return true;
        var aligned=marks.Where(m=>Math.Abs(m.X-x0[m.Col])<=w*.009).OrderBy(m=>m.Y).ToArray();
        var rows=new List<List<Mark>>();
        foreach(var m in aligned){
            if(rows.Count==0||m.Y-rows[^1][0].Y>h*.009)rows.Add(new());
            rows[^1].Add(m);
        }
        // Only isolate four middle rows when extrapolation puts BOTH
        // neighbouring title centres at the actual clipping boundaries.
        var core=rows.Where(g=>g[0].Y>.025*h&&g[0].Y<.93*h).ToList();
        bool doubleCut=false;
        if(core.Count==4){
            int first=Middle(core[0].Select(m=>m.Y)),last=Middle(core[^1].Select(m=>m.Y));
            double step=(last-first)/3d;
            if(Math.Abs(first-step)<.065*step&&Math.Abs(last+step-.958*h)<.065*step){
                doubleCut=true;
                rows=core;
            }
        }
        if(rows.Count is <4 or >6||rows.Any(g=>g.Count<2||g.Select(m=>m.Col).Distinct().Count()!=g.Count))return true;
        var ys=rows.Select(g=>Middle(g.Select(m=>m.Y))).ToArray();
        double pitch=(ys[^1]-ys[0])/(double)(rows.Count-1);
        if(pitch<h*.146||pitch>h*.217||span/pitch is <2.88 or >3.34||
           ys.Where((y,j)=>Math.Abs(ys[0]+j*pitch-y)>h*.009).Any())return true;
        // If a further row of titles is cut across the frame or footer,
        // do not advertise the middle rows as a complete page.
        int Partial(double cy){
            if(cy<-.07*pitch||cy>h)return 0;
            int hit=0;
            foreach(int x in x0){
                int ink=0;
                for(int py=Math.Max(0,(int)(cy-.08*pitch));py<Math.Min(h,cy+.08*pitch);py++)
                    for(int px=x;px<Math.Min(w,x+.53*pitch);px++){
                        int k=4*(py*w+px);
                        if(Math.Min(buf[k],buf[k+1])>110&&Math.Min(buf[k],buf[k+1])-buf[k+2]>45)ink++;
                    }
                if(ink>pitch*pitch*.002)hit++;
            }
            return hit;
        }
        int above=Partial(ys[0]-pitch),below=Partial(ys[^1]+pitch);
        if(doubleCut){
            if(above<2||below<2)return true;
        }else if(above>=2||below>=2)return true;
        // Aligned description text is independent of title color. Ignore
        // the final row if its description is clipped by the screen edge.
        if(rows.Take(rows.Count-1).Any(g=>g.Count(m=>words.Any(p=>p.text.Length>=4&&
            Math.Abs(p.x-m.X)<.018*w&&p.y+p.h*.5-m.Y>.15*pitch&&p.y+p.h*.5-m.Y<.31*pitch))<2))return true;
        // A title and icon establish identity only. Mask a suspect badge in
        // the title strip; descriptive text below ("未使用...") is not a badge.
        var found=new List<Item>();var cut=new List<string>();
        var seen=new HashSet<string>(StringComparer.Ordinal);int[] byColumn=new int[3];
        int complete=0;
        foreach(var row in rows){
            // Require the body of each item, not a title or a sliver above the footer.
            // Keep the original rectangle as denominator, including a clipped last row.
            if(row.Any(m=>m.Y+.55*pitch>h*.958))continue;
            complete++;
            int before=found.Count;
            foreach(var mark in row.OrderBy(m=>m.Col)){
                var it=HeldReader.Resolve(mark.Word.text);
                if(it==null)continue;
                if(!seen.Add(it.id))return true;
                if(!Matches(it,buf,w,h,x0[mark.Col],mark.Y,pitch))continue;
                if(Obscured(x0[mark.Col],mark.Y,mark.Word,words,pitch,buf,w,h))continue;
                found.Add(it);byColumn[mark.Col]++;
                // The status badge is to the right of the name. The item may be
                // visible even if the status is outside this particular capture.
                if(x0[mark.Col]+2.2*pitch>w)cut.Add(it.id);
            }
            if(found.Count-before<2)return true;
        }
        // Visibility only affects the confidence denominator. Clipped
        // cells remain pending in the full detected rectangle.
        int total=rows.Count*3+(doubleCut?above+below:0),fullCells=complete*3;
        if(complete>=4&&found.Count>=10&&found.Count*4>=fullCells*3&&byColumn.Min()>=2)
            answer=new HeldSheet(found.ToArray(),total-found.Count){CroppedStatus=cut.ToArray()};
        return true;
    }

    internal static bool Obscured(int x,int y,Box title,Box[] words,double pitch,byte[] buf,int w,int h){
        if(words.Any(t=>t.x>=x-.03*pitch&&t.x<x+2.22*pitch&&
            Math.Abs(t.y+t.h*.5-y)<.145*pitch&&
            (t.text.Replace(" ","").Contains("使用")||t.text.Replace(" ","").Contains("已用")||t.text.Replace(" ","").Contains("消耗")||
             t.x>x+1.25*pitch&&t.text.Trim().Length is >=1 and <=5&&
             t.text.Any(c=>"已巳己使用消耗".Contains(c)))))return true;
        // Exclude red or bright overlay strokes in the status strip even
        // when OCR missed all of them. Missing right-side pixels alone
        // neither prove availability nor cancel other columns.
        // Title and status have different expected backgrounds. Only veto
        // local red ink over a title (cyan and grey are common there).
        int over=0,shade=0;
        for(int py=Math.Max(0,(int)title.y);py<Math.Min(h,title.y+title.h);py++)
        for(int px=Math.Max(0,(int)title.x);px<Math.Min(w,title.x+title.w);px++){
            int k=4*(py*w+px),r=buf[k+2];
            if(r>72&&r-buf[k+1]>22&&r-buf[k]>13)over++;
        }
        if(over>pitch*pitch*.002)return true;
        int red=0,light=0;
        for(int py=Math.Max(0,(int)(y-.11*pitch));py<Math.Min(h,y+.11*pitch);py++)
        for(int px=(int)(x+1.43*pitch);px<Math.Min(w,x+2.13*pitch);px++){
            int k=4*(py*w+px),r=buf[k+2],g=buf[k+1],b=buf[k];
            if(r>72&&r-g>21&&r-b>8)red++;
            // Compare the same x on either side. Ignore a global dim,
            // shadows crossing the full panel or one-sided gradients.
            if(Math.Max(r,Math.Max(b,g))-Math.Min(r,Math.Min(b,g))<9){
                int above=Math.Max(0,(int)(y-.126*pitch)),below=Math.Min(h-1,(int)(y+.126*pitch));
                int top=4*(above*w+px),low=4*(below*w+px);
                if(Math.Abs(buf[top+1]-buf[low+1])<=8&&g+10<Math.Min(buf[top+1],buf[low+1])){
                    // Ignore small patterned strokes visible through the inventory.
                    // A solid strip must stay flat on both sides of the sample.
                    int span=(int)Math.Round(.074*pitch);
                    if(px>=span && px+span<w &&
                       Math.Abs(g-buf[k+1-4*span])<=4 && Math.Abs(g-buf[k+1+4*span])<=4)
                        shade++;
                }
            }
            if(Math.Min(r,Math.Min(g,b))>145)light++;
        }
        return red>pitch*pitch*.002||light>pitch*pitch*.004||shade>pitch*pitch*.012;
    }

    // Test only the title's own bundled image. No dictionary-wide search.
    // Correlation rejects plain cyan text and empty icon placeholders.
    internal static bool Matches(Item it,byte[] pixels,int width,int height,int x,int y,double pitch,bool trimmed=false,bool strict=false,bool silhouette=false){
        if(!it.id.StartsWith("rogue_4_",StringComparison.Ordinal)||
            it.id.Any(c=>!char.IsLetterOrDigit(c)&&c!='_'))return false;
        // Tiers share an image. Only a fully resolved title can choose a tier.
        // Missing local art must only disqualify this card.
        BitmapSource? icon;
        try{icon=IconLibrary.LocalImage(Path.Combine(CatalogIcons.Folder(4),GradeMap.Root(it.id)+".png"));}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException or NotSupportedException or FormatException){return false;}
        if(icon==null)return false;
        int w=icon.PixelWidth,h=icon.PixelHeight,step=Math.Max(2,Math.Max(w,h)/20);
        var src=new byte[w*h*4];icon.CopyPixels(src,w*4,0);
        // Transparent padding differs for long, asymmetric icons. The wider
        // search is allowed only on the drawer's independently located cells,
        // and demands higher structural agreement than a central match.
        for(int pass=0;pass<=(trimmed?1:0);pass++){
        int span=pass==0?2:5;
        for(int scale=-1;scale<=1;scale++)
        for(int sx=-span;sx<=span;sx++)
        for(int sy=-span;sy<=span;sy++){
            if(pass==1&&scale==0&&Math.Abs(sx)<=2&&Math.Abs(sy)<=2)continue;
            double mult=pitch*(.72+scale*(pass==0?.04:.07))/180;
            double cx=x+pitch*(-.47+sx*.01),cy=y+pitch*(.29+sy*.01);
            int n=0;double err=0,u=0,v=0,uu=0,vv=0,uv=0;
            for(int j=0;j<h;j+=step)for(int i=0;i<w;i+=step){
                int k=(j*w+i)*4;if(src[k+3]<=205)continue;
                int px=(int)Math.Round(cx+(i-w*.5)*mult),py=(int)Math.Round(cy+(j-h*.5)*mult);
                if(px<0||py<0||px>=width||py>=height*.958)continue;
                int q=(py*width+px)*4;
                double a=0,b=0;
                for(int t=0;t<3;t++){err+=Math.Abs(src[k+t]-pixels[q+t]);a+=src[k+t];b+=pixels[q+t];}
                u+=a;v+=b;uu+=a*a;vv+=b*b;uv+=a*b;n++;
            }
            if(n<28||err>(strict?33:pass==0?41:38)*3*n)continue;
            double d=(uu*n-u*u)*(vv*n-v*v);
            if(d>0&&uv*n-u*v>(strict?.75:pass==0?.55:.66)*Math.Sqrt(d))return true;
        }
        }
        // A near-name can request this pass only after the caller has
        // validated the complete cell and a matching line of description.
        // Compare strokes AND gaps more strictly. Never choose a tier here.
        if(!silhouette||!trimmed||x-.95*pitch<0||y-.16*pitch<0||y+.75*pitch>=height)return false;
        int stride=Math.Max(2,Math.Max(w,h)/42),samples=0,solid=0;
        double sum=0,sumSquares=0;
        bool premul=icon.Format==PixelFormats.Pbgra32;
        double Reference(int k){
            int alpha=src[k+3];
            return (src[k]+src[k+1]+src[k+2])/3d*(premul?1:alpha/255d)+15*(1-alpha/255d);
        }
        for(int j=0;j<h;j+=stride)for(int i=0;i<w;i+=stride){
            int k=(j*w+i)*4;double z=Reference(k);
            if(src[k+3]>205)solid++;
            sum+=z;sumSquares+=z*z;samples++;
        }
        if(solid<60||solid<samples*.05||solid>samples*(strict?.30:.25)||samples<320)return false;
        double variance=sumSquares*samples-sum*sum;
        if(variance<400d*samples*samples)return false;
        for(int mag=-2;mag<=2;mag++)
        for(int sy=-2;sy<=2;sy++)for(int sx=-2;sx<=2;sx++){
            double unit=pitch*(.72+.02*mag)/180;
            double cx=x+pitch*(-.47+.02*sx),cy=y+pitch*(.29+.02*sy);
            double v=0,vv=0,uv=0,err=0;
            for(int j=0;j<h;j+=stride)for(int i=0;i<w;i+=stride){
                int px=(int)Math.Round(cx+(i-w*.5)*unit),py=(int)Math.Round(cy+(j-h*.5)*unit);
                if(px<0||py<0||px>=width||py>=height)return false;
                int q=(py*width+px)*4;
                double b=(pixels[q]+pixels[q+1]+pixels[q+2])/3d;
                double a=Reference((j*w+i)*4);
                v+=b;vv+=b*b;uv+=a*b;err+=Math.Abs(a-b);
            }
            double den=variance*(vv*samples-v*v);
            if(den>0&&err<(strict?18:19)*samples&&uv*samples-sum*v>(strict?.86:.82)*Math.Sqrt(den))return true;
        }
        return false;
    }
}
