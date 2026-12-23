using System.Windows.Controls.Primitives;
namespace Tide;

// Only shipped artwork is addressable. Journal values are IDs, never filenames.
internal sealed record CeobeFace(string Id,string Name,int L,int T,int R,int B)
{
    static readonly CeobeFace[] Themes={
        new("sami","扶帽探路",31,13,591,613),new("sarkaz","挥手问好",35,14,605,614),
        new("blackflow","垂耳寻路",24,48,591,611),new("sui","偷笑饼干",31,16,604,612)
    };
    static readonly CeobeFace[] Variations={
        new("alt-sami","雪原探路",55,76,1185,1212),new("alt-sarkaz","眨眼挥手",38,56,1217,1208),
        new("alt-blackflow","迷路啦",45,95,1207,1201),new("alt-sui","爪印饼干",54,75,1192,1202)
    };
    internal static readonly CeobeFace[] Expressions={
        new("7494-2-3","垂耳",43,52,584,620),new("8647-1-3","发呆",33,16,582,618),
        new("7494-2-2","倾听",41,36,577,618),new("9022-1-3","欢迎",24,11,588,618),
        new("8647-1-4","盯蛋糕",45,20,583,610),new("1563-2-1","星星眼",33,25,570,610),
        new("2867-1-4","惊讶",27,28,585,600),
        new("7494-1-1","看布丁",32,79,603,583),new("7494-1-2","端走啦",39,17,574,608),
        new("7494-2-4","乖乖坐",116,27,553,609),new("9022-1-4","聊天",83,18,553,619),
        new("9022-2-4","大勺子",39,15,618,610),new("5740-2-4","开饭",10,30,582,599),
        new("8629-2-3","扑过来",22,11,610,599),new("8647-1-1","饿啦",44,16,584,601),
        new("6313-2-4","打盹",50,45,579,606),new("0290-1-1","炸毛",57,16,572,606),
        new("0290-1-4","暖手",14,18,571,610),new("3166-1-2","等你",42,9,579,606),
        new("3166-1-4","闻闻",30,35,553,605),new("0202-1-2","追飞盘",63,54,557,619),
        new("0202-1-3","起跳",76,23,580,606),new("0202-1-4","接住啦",37,28,592,607)
    };
    internal static CeobeFace For(string topic)=>Themes.First(x=>x.Id==topic);
    internal static CeobeFace Variation(string topic)=>Variations.First(x=>x.Id=="alt-"+topic);
    internal string Label=>Themes.Contains(this)?"主题款":Variations.Contains(this)?"星光款":Name;
    internal static CeobeFace Resolve(string topic,string choice)=>
        choice=="alt-"+topic?Variation(topic):Expressions.FirstOrDefault(x=>x.Id==choice)??For(topic);
    internal string Key=>"ceobe/"+Id;
    internal static CeobeFace? Find(string key)=>key.StartsWith("ceobe/",StringComparison.Ordinal)
        ?Themes.Concat(Variations).Concat(Expressions).FirstOrDefault(x=>x.Key==key):null;
    internal BitmapSource? Art=>ExpeditionSkin.Artwork(Key);

    // Ignore the uneven transparent gutters in the expression sheets for layout only.
    internal BitmapSource Frame(BitmapSource source){
        if(R>source.PixelWidth||B>source.PixelHeight)return source;
        int x=Math.Max(0,L-6),y=Math.Max(0,T-6);
        var image=new CroppedBitmap(source,new Int32Rect(x,y,
            Math.Min(R+6,source.PixelWidth)-x,Math.Min(B+6,source.PixelHeight)-y));
        image.Freeze();return image;
    }
}

public sealed partial class Shell
{
    bool CuteMode=>db.Setting("ceobe-style","cute")=="cute";
    bool RandomFaces=>db.Setting("ceobe-face").Length==0;
    CeobeFace? rolled;
    long rolledRun;
    CeobeFace CurrentFace {
        get{
            var fixedId=db.Setting("ceobe-face");
            if(fixedId.Length!=0)return CeobeFace.Resolve(Skin.Id,fixedId);
            if(!CuteMode||!showNavigator)return rolled??CeobeFace.For(Skin.Id);
            return rolled!=null&&rolledRun==run.Id?rolled:RollFace();
        }
    }
    // Keep a bag of remaining IDs per theme. Repainting the home screen never advances it.
    CeobeFace RollFace(CeobeFace? avoid=null){
        var choices=FaceChoices.ToDictionary(f=>f.Id);
        string saved=db.Setting("ceobe-shuffle");
        var ids=saved.Length is >0 and <1024?saved.Split('|'):Array.Empty<string>();
        if(ids.Length>choices.Count||!ids.All(choices.ContainsKey)||ids.Distinct().Count()!=ids.Length)
            ids=Array.Empty<string>();
        var last=avoid?.Id??rolled?.Id??ids.FirstOrDefault();
        var bag=ids.Skip(1).ToList();
        // Missing files are skipped. Loading a single face does not decode the entire album.
        for(int pass=0;pass<2;pass++){
            if(bag.Count==0){
                bag=choices.Keys.ToList();
                for(int i=bag.Count-1;i>0;i--){
                    int j=Random.Shared.Next(i+1);
                    (bag[i],bag[j])=(bag[j],bag[i]);
                }
            }
            if(bag.Count>1&&bag[0]==last){
                int other=Random.Shared.Next(1,bag.Count);
                (bag[0],bag[other])=(bag[other],bag[0]);
            }
            while(bag.Count!=0){
                var next=choices[bag[0]];bag.RemoveAt(0);
                if(next.Art==null||next.Id==last&&pass==0)continue;
                rolledRun=run.Id;rolled=next;
                try{db.Set("ceobe-shuffle",string.Join("|",bag.Prepend(next.Id)));}
                catch(Microsoft.Data.Sqlite.SqliteException){/* Keep this session stable even on a read-only volume. */}
                return next;
            }
        }
        rolledRun=run.Id;return rolled=CeobeFace.For(Skin.Id);
    }
    IEnumerable<CeobeFace> FaceChoices=>CeobeFace.Expressions.Prepend(CeobeFace.Variation(Skin.Id)).Prepend(CeobeFace.For(Skin.Id));
    void SelectFace(CeobeFace face){
        db.Set("ceobe-face",face.Id);
        Nav(currentPage);
    }
    void NextFace(){
        if(RandomFaces){RollFace();Nav(currentPage);return;}
        var faces=FaceChoices.Where(f=>f.Art!=null).ToArray();
        if(faces.Length>0)SelectFace(faces[(Array.IndexOf(faces,CurrentFace)+1)%faces.Length]);
    }
    UIElement NavigatorSettings(){
        bool cute=CuteMode;
        var selected=CurrentFace;
        Button Choice(bool variant,string name){
            bool active=variant==cute;
            var button=Named(B(name,()=>{
                if(active)return;
                db.Set("ceobe-style",variant?"cute":"classic");
                Nav(5);
            },active?Skin.Banner:Skin.Tile,active?Skin.InkOnAccent:Ink,36,null,15),"向导形象 · "+name);
            button.BorderThickness=M(0,0,0,3);
            button.BorderBrush=C(active?Skin.Tab:Skin.Stroke);
            return button;
        }
        var controls=H(Choice(false,"经典立绘"),Choice(true,"可爱小刻"),
            MarginOf(StateSwitch("向导立绘",showNavigator,GuideSwitch,"显示","隐藏"),M(10)));
        string Desc()=>showNavigator?Skin.Name+"首页 · "+(cute?selected.Name:"正常比例立绘"):
            "向导已隐藏，开启显示后可在首页查看。";
        var info=WrapText(Desc(),12,Sub,M(0,4,12));
        var result=V(Pair(V(T("向导形象",15,Ink,true),info),controls));
        if(!cute)return result;
        var modeSlot=new Border();
        var caption=V(T("随机展示",14,Ink,true),WrapText("进入主题或新开一局时换一张。点选下方形象可固定。",12,Sub,M(0,3,10,0)));
        result.Children.Add(MarginOf(Pair(caption,modeSlot),M(0,11,0,0)));
        var strip=V();
        result.Children.Add(strip);
        void DrawFaces(){
          bool shuffle=RandomFaces;
          modeSlot.Child=StateSwitch("随机展示",shuffle,()=>{
              if(shuffle)db.Set("ceobe-face",selected.Id);
              else{
                  db.Set("ceobe-face","");
                  selected=RollFace(selected);
              }
              info.Text=Desc();DrawFaces();
          });
          strip.Children.Clear();
          var choices=FaceChoices.ToArray();
          UniformGrid? faces=null;
          for(int n=0;n<choices.Length;n++){
            if(n==0||n==9||n==17){
                faces=new UniformGrid{Rows=1,Columns=n==0?9:8,Margin=M(-2,n==0?11:4,-2)};
                strip.Children.Add(faces);
            }
            var face=choices[n];
            bool active=face==selected;
            var text=face.Label;
            var art=face.Art;
            var button=Named(B("",()=>{
                if(!shuffle&&selected==face)return;
                db.Set("ceobe-face",face.Id);
                selected=face;info.Text=Desc();DrawFaces();
            },active?Skin.Banner:Skin.Tile,Ink,78,null,0),
                "小刻表情 · "+text,(n<2?text+" · ":"漫画重绘 · ")+face.Name);
            button.IsEnabled=art!=null;
            button.Margin=M(2,0,2);
            button.BorderBrush=C(active?Skin.Tab:Skin.Stroke);
            button.BorderThickness=M(0,0,0,active?3:1);
            var icon=new Image{Width=46,Height=46,Source=art,Stretch=Stretch.Uniform,IsHitTestVisible=false};
            RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
            var label=T(text,12,active?Skin.InkOnAccent:Skin.Light,true,M(0,4));
            label.TextAlignment=TextAlignment.Center;
            button.Content=V(icon,label);
            faces!.Children.Add(button);
          }
        }
        DrawFaces();
        return result;
    }
}
