namespace Tide;
public sealed partial class Shell {
    void OpenExample(){
        if(example||testing||Environment.ProcessPath==null)return;
        try { Process.Start(new ProcessStartInfo(Environment.ProcessPath,"--demo --"+Catalog.Topic){UseShellExecute=false}); }
        catch(Exception ex){Say("无法启动示例。"+ex.Message);}
    }
    // Demo runs use the same single support slot as a real run. Never migrate an existing save here.
    static IEnumerable<Item> ExampleRelics(){
        bool occupied=false;
        foreach(var it in Catalog.Items.Where(x=>x.type=="收藏品")){
            if(RelicBridge.Tool(it)){
                if(occupied)continue;
                occupied=true;
            }
            yield return it;
        }
    }
    static void SeedIce(Journal db){
        var r=db.Current;
        if(db.Setting("sami-demo")=="1"||r.Steps.Count>0||r.Bag.Count>0||r.Id!=1)return;
        r.Difficulty=12;
        r.HudStats=new(){{"目标生命值","13/13"},{"希望","9/38"},{"抗干扰指数","3"},{"坍缩值","13"},{"钥匙","2"}};
        var b=new Board{floor=4,template="sami",source="路线示例",ok=true,gold=22};
        void Node(int col,int row,string t,bool here=false)=>b.nodes.Add(new Spot{x=.11+.195*col,y=.47+.276*(row-1),row=row,col=col,type=t,current=here});
        Node(0,1,"诡意行商");Node(1,0,"作战");Node(1,2,"得偿所愿");Node(2,0,"凶戾的预感");Node(2,1,"紧急作战",true);Node(2,2,"先行一步");Node(3,0,"不期而遇");Node(3,2,"诡秘的预感");Node(4,1,"安全的角落");
        b.edges=new[]{(0,1),(0,2),(1,3),(1,4),(2,4),(2,5),(3,6),(3,4),(4,5),(4,6),(4,7),(5,7),(6,8),(7,8)}.Select(p=>new[]{p.Item1,p.Item2}).ToList();
        r.Take(b);r.Log("途经 · 诡意行商");r.Log("途经 · 作战");r.StageId="ro3_e_4_4";r.Log("示例 · "+r.Stage?.Label);
        foreach(var item in ExampleRelics().Take(38).Concat(new[]{"英雄","歌唱","到来","疑惑","巡视","伤痕","空无","水面","砂石"}.Select(name=>Catalog.Items.Single(t=>t.type=="密文板"&&t.name==name))))
            r.Bag.Add(new Goods(item.name,item.type,id:item.id));
        r.ActiveChaos.Add(IceData.Info.chaos[0].id);
        r.Team=new(){"芬","克洛丝","斑点","安赛尔","史都华德","梓兰"};r.Roster=new(r.Team);
        db.Save();db.Set("offline","1");db.Set("sami-demo","1");
    }
    public static void SeedExample(Journal store){
        if(Catalog.Sui){SeedGarden(store);return;}
        if(Catalog.Sarkaz){SeedStory(store);return;}
        if(Catalog.Sami){SeedIce(store);return;}
        if(store.Setting("demoVersion")=="2")return;
        var r=store.Current;
        if(r.Id!=1||r.Steps.Count>0||r.Bag.Count>0)return;
        r.HudStats=new(){{"目标生命值","8/16"},{"护盾","6"},{"指挥等级","9"},{"希望","4/11"},{"行动力","2"},{"零件容量","17"}};
        var board=Catalog.Read<Board>("data/example.json");
        board.source="演示样本";board.time=DateTime.Now;
        r.Take(board);r.StageId="ro6_n_3_7";r.Log("演示 · "+r.Stage?.Label);
        var items=ExampleRelics().Where(t=>!t.name.EndsWith("α")&&!t.name.EndsWith("β")&&!t.name.EndsWith("γ"));
        foreach(var x in items.Take(62))r.Bag.Add(new Goods(x.name,x.type,id:x.id,used:r.Bag.Count==3));
        int parts=0;
        foreach(var x in Catalog.Items.Where(t=>t.type=="零件").Take(17))r.Bag.Add(new Goods(x.name,x.type,28+(parts++*23)%57,id:x.id));
        r.Team.AddRange(new[]{"芬","克洛丝","斑点","安赛尔","史都华德","梓兰"});
        r.Roster.AddRange(r.Team);r.Roster.AddRange(new[]{"玫兰莎","卡缇"});
        r.StoreNote="示例 · 第三层行商，还可以刷新一次。";
        var path=store.NotePath("关卡 · "+r.Stage?.Label);
        if(!File.Exists(path))File.WriteAllText(path,"演示笔记\n\n先确认敌人名单和本局编队，再决定是否进入这场作战。");
        store.Save();store.Set("offline","1");store.Set("demoVersion","2");
    }
}
