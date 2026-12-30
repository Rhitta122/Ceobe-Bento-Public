namespace Tide;

internal sealed partial class SamiLattice {
    // At the far end of 远见之构 a pair of combat cards can lead to a
    // single large boss. Keep OCR unchanged unless this frame proves all
    // three endpoints and both roads, even if the boss caption has faded.
    internal static void RecoverConfluence(BitmapSource image,Board board,Box[] words){
        int w=image.PixelWidth,h=image.PixelHeight;
        if(board is not {template:"sami",floor:6,auto:true,rewrite:false,edges.Count:0,nodes.Count:2 or 3}||
           !Catalog.Sami||h<450||Math.Abs(w/(double)h-W/(double)H)>.022||
           board.nodes.Any(n=>n.current||n.manual||SamiMemory.Hidden(n.type))||
           words.Any(b=>b.x+b.w*.5>w*.65&&b.y>h*.07&&b.text.Replace(" ","") is
               "敌方情报" or "地图" or "出发前往" or "出发湔往" or "勘察结果" or "附加条件")||
           Model.Value is not {} model)return;
        if(image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32&&image.Format!=PixelFormats.Bgr32)
            image=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        if(w!=W||h!=H)image=new TransformedBitmap(image,new ScaleTransform(W/(double)w,H/(double)h));
        if(image.PixelWidth!=W||image.PixelHeight!=H)return;
        byte[] raw=new byte[W*H*4],p=new byte[W*H];
        image.CopyPixels(raw,W*4,0);
        var combat=model.Match(raw,p).Where(t=>SamiMemory.Generic(t.name)).ToArray();
        if(combat.Length!=2)return;
        var a=combat.MinBy(t=>t.y)!;var b=combat.MaxBy(t=>t.y)!;
        if(b.row-a.row!=2||Math.Abs(a.x-b.x)>5)return;
        var boss=model.Boss(raw,p,(a.x+b.x)/2,a.row+1);
        if(boss==null)return;
        var aligned=new[]{a,b,boss};
        var names=aligned.Select(t=>t.name).ToArray();
        var used=new HashSet<int>();
        foreach(var n in board.nodes){
            int i=Array.FindIndex(aligned,t=>Math.Abs(t.x-n.x*W)<=42&&Math.Abs(t.y-n.y*H)<=24);
            if(i<0||!used.Add(i))return;
            if(n.type==names[i]||n.type=="作战"&&names[i]=="紧急作战")continue;
            if(!Catalog.Stages.Any(s=>s.name==n.type&&SamiMemory.InRegion(s,6)&&
                (i==2?s.kind=="首领":s.kind is "普通" or "紧急")))return;
            names[i]=n.type;
        }
        var probe=new Board{template="sami",floor=6,auto=true,ok=true,source="可见节点",
            nodes=aligned.Select((t,i)=>new Spot{x=t.x/(double)W,y=t.y/(double)H,type=names[i],col=i/2,row=i%2}).ToList()};
        var links=SamiLinks.ReadLinks(raw,probe,true,true);
        if(probe.rewrite||links.Count!=2||links.Any(e=>e[1]!=2))return;
        board.nodes=probe.nodes;
        board.edges=links;
    }

    // The drawer starts on the right. Its first animation frames can
    // obscure half of the crest. Check the full gradient and the visible
    // left side of the red card. This never changes ordinary icon scores.
    Hit? Boss(byte[] raw,byte[] p,int from,int row){
        var v=new int[966];
        double best=0,gap=0;int x=0,y=0;
        for(int cy=centers[row]-3;cy<=centers[row]+3;cy++)
        for(int cx=from+423;cx<=Math.Min(W-25,from+444);cx++){
            var mag=Compute(p,cy*W+cx,v,false);
            if(mag<410)continue;
            double boss=0,other=0;
            for(int i=0;i<icons.Length;i++){
                var score=Score(v,icons[i].v,mag*norms[i]);
                if(icons[i].name=="险路恶敌")boss=Math.Max(boss,score);
                else other=Math.Max(other,score);
            }
            if(boss>best){best=boss;gap=boss-other;x=cx;y=cy;}
        }
        if(best<.51||gap<.25||offsets.Count(off=>p[y*W+x+off]>=222)<24)return null;
        int red=0;
        for(int yy=y-48;yy<=y+50;yy+=2)for(int xx=x-64;xx<x;xx+=2){
            int i=4*(yy*W+xx);int r=raw[i+2];
            if(r>120&&r-Math.Max(raw[i],raw[i+1])>64)red++;
        }
        return red<400?null:new Hit(x,y,row,"险路恶敌",(int)Math.Round(best*1000),(int)Math.Round(gap*1000));
    }
}
