namespace Tide;
public sealed partial class Shell {
    // Optional on-device fixtures. The program carries no captured frames or labels.
    void ProbeShop(string folder,string source,Action<bool,string> check,Action<string,int,int> page){
        if(!testing||!example||!Path.IsPathFullyQualified(source))throw new InvalidOperationException("需要本机验证目录");
        var tests=Directory.GetFiles(source,Catalog.Topic+"-*.png");
        check(tests.Length>0,"本机商店验证样本");
        foreach(var path in tests){
            var picture=LocalVision.Load(path);
            var r=Task.Run(()=>SamiScale.ReadAsync(picture,0,false)).GetAwaiter().GetResult();
            var sh=r.Shop;
            var title=Path.GetFileNameWithoutExtension(path);
            var expected=File.ReadAllLines(Path.ChangeExtension(path,".txt"));
            var actual=sh==null?new[]{"-"}:new[]{sh.Money+"/"+sh.Detail+"/"+sh.Short}.Concat(sh.Rows.Select(t=>t.Item.name+"/"+t.Price)).ToArray();
            check(r.Held==null&&expected.OrderBy(t=>t).SequenceEqual(actual.OrderBy(t=>t)),title+"  "+string.Join(" · ",actual));
            if(sh!=null){
                string before=JsonSerializer.Serialize(run);
                Apply(r,true,true);page(title,1366,768);
                check(JsonSerializer.Serialize(run)==before&&(!sh.Short||QuoteShop(sh).Top==null),"商店截图不记获得，余额不足不引导购买");
            }
        }
    }
}
