namespace Tide;

// One journal per theme, one Arbor list per Run. Node order and visible column offsets are not identity.
public sealed record ArborPlace(int Area,int Origin,int Cell,string Kind)
{
    internal static readonly string[] Types={"拾遗","易与","祸乱"};
    internal static int Index(Spot p)=>p.row*7+p.col;
    internal static string At(int pos)=>pos is >=0 and <35?$"{(char)('A'+pos%7)}{pos/7+1}":"?";
    internal string Label=>GardenData.Area(Area)+" · "+At(Cell)+" "+Kind;
    internal string Target=>Label+"    起点 "+At(Origin);
    internal bool Shop=>Kind=="易与";
    internal bool Valid=>Cell is >=0 and <35&&Cell!=Origin&&Types.Contains(Kind)&&
        (Area==9&&Origin==17||Area==10&&Origin is 15 or 17 or 19);
    internal bool SameTile(ArborPlace other)=>Area==other.Area&&Origin==other.Origin&&Cell==other.Cell;
    internal static ArborPlace? Locate(Board? b,int i){
        if(b?.Garden is not {} g||b.floor is not (9 or 10)||!b.Valid()||i<0||i>=b.nodes.Count||
            g.Weak.Contains(i)||g.Weak.Contains(g.Origin))return null;
        var point=b.nodes[i];
        var key=new ArborPlace(b.floor,Index(b.nodes[g.Origin]),Index(point),point.type);
        return key.Valid?key:null;
    }
}
public sealed record ArborSlot(string Name,int? Price,int State)
{
    internal static readonly string[] Status={"待核","在售","售罄","已购"};
    internal bool Valid=>Name is {Length:>0 and <=30}&&!string.IsNullOrWhiteSpace(Name)&&
        Price is null or >=0 and <=99&&State is >=0 and <=3;
    // Same page, same position only. Keep a manual purchase over a sold stamp.
    internal static ArborSlot? Fill(ArborSlot? old,ArborSlot? sight,out bool conflict){
        conflict=false;
        if(sight is not {Valid:true}||sight.State==3)return old;
        if(old==null)return sight;
        if(old.Name!=sight.Name||old.Price!=null&&sight.Price!=null&&old.Price!=sight.Price||
            old.State!=0&&sight.State!=0&&old.State!=sight.State&&!(old.State==3&&sight.State==2)){
            conflict=true;return old;
        }
        return old with{Price=old.Price??sight.Price,State=old.State==0?sight.State:old.State};
    }
}
public sealed record ArborPage(ArborPlace Place,int Round,string Text,int? Fee,ArborSlot?[] Slots,DateTime Saved)
{
    internal bool Valid=>Place is {Valid:true}&&Round is >=1 and <=120&&Text is {Length:<=360}&&
        (Place.Shop?Fee is null or >=0 and <=99&&Slots is {Length:8}&&Slots.All(x=>x==null||x.Valid):
            Round==1&&Fee==null&&Slots is {Length:0});
    internal string Caption=>Place.Shop?$"货架 {Round}   ·   再刷新 "+(Fee is int n?$"{n} 票":"待核"):"节点手记";
    internal static IEnumerable<ArborPage> Of(Run? r)=>(r?.Garden?.Arbor??Enumerable.Empty<ArborPage>()).Where(p=>p is {Valid:true});
    internal static bool Conflict(Run owner,ArborPlace key)=>Of(owner).Any(x=>x.Place.SameTile(key)&&x.Place!=key);
    internal static ArborPage? Latest(Run owner,ArborPlace key)=>Of(owner).Where(x=>x.Place==key).MaxBy(x=>x.Round);
    internal static string? Legacy(Run owner,ArborPlace key)=>owner.Garden?.Notes?.GetValueOrDefault(key.Label);
    internal static bool Accepts(Run owner,ArborPage? original,ArborPage change){
        if(owner.Done||!Catalog.Sui||!change.Valid||Conflict(owner,change.Place))return false;
        var others=Of(owner).Where(x=>x.Place==change.Place).ToList();
        if(original!=null)return original.Place==change.Place&&original.Round==change.Round&&
            others.Count(x=>x.Round==change.Round)==1&&others.Any(x=>ReferenceEquals(x,original));
        return change.Round==(others.Count==0?1:others.Max(p=>p.Round)+1)&&Of(owner).Count()<320;
    }
    internal static void Store(Run owner,ArborPage? original,ArborPage change){
        if(!Accepts(owner,original,change))throw new InvalidOperationException("旧页面，请重新核对。");
        var archive=GardenData.Info(owner).Arbor??=new();
        if(original!=null)archive.RemoveAt(archive.FindIndex(p=>ReferenceEquals(p,original)));
        archive.Add(change);
    }
}

internal sealed class ArborEdit
{
    internal readonly Run Owner;
    internal readonly ArborPlace Place;
    internal readonly int Round;
    internal readonly ArborPage? Original;
    internal string Memo="",Fee="",Status="";
    internal string[] Names=Enumerable.Repeat("",8).ToArray(),Costs=Enumerable.Repeat("",8).ToArray();
    internal int[] Marks=new int[8];
    internal bool Dirty;
    internal BitmapSource? Preview;
    internal ArborReading? Proposal;
    internal bool WasStored;
    internal ArborEdit(Run owner,ArborPlace key,ArborPage? target,bool next=false){
        Owner=owner;Place=key;Original=next?null:target;
        Round=next?(target?.Round??0)+1:target?.Round??1;
        if(Original!=null)Load(Original);
    }
    internal void Load(ArborPage page){
        Memo=page.Text;Fee=page.Fee?.ToString()??"";
        for(int i=0;i<page.Slots.Length;i++){
            var item=page.Slots[i];
            Names[i]=item?.Name??"";Costs[i]=item?.Price?.ToString()??"";Marks[i]=item?.State??0;
        }
    }
    static bool Amount(string value,out int? result){
        result=null;string s=value.Trim();if(s=="")return true;
        if(s.Length>2||s.Any(c=>c<'0'||c>'9'))return false;
        result=int.Parse(s,System.Globalization.CultureInfo.InvariantCulture);return true;
    }
    internal string Build(out ArborPage? page,bool allowEmpty=false){
        page=null;
        if(!Amount(Fee,out int? n))return "刷新票数填 0 到 99。不清楚就留空。";
        var slots=new ArborSlot?[Place.Shop?8:0];
        for(int i=0;i<slots.Length;i++){
            string name=Names[i].Trim();
            if(!Amount(Costs[i],out int? p))return $"第 {i+1} 格的价格填 0 到 99。不清楚就留空。";
            if(name==""&&p==null&&Marks[i]==0)continue;
            if(name=="")return $"第 {i+1} 格先写商品名，或者清空价格并选待核。";
            slots[i]=new(name,p,Marks[i]);
        }
        var q=new ArborPage(Place,Round,Memo.Trim(),n,slots,DateTime.Now);
        if(!q.Valid)return "请检查节点、商品名和页数。";
        if(!allowEmpty&&q.Text==""&&q.Fee==null&&slots.All(x=>x==null))return "写点内容再保存。只留图可单独存入相册。";
        page=q;return "";
    }
    internal bool NeedsCheck=>Original!=null||Memo.Trim()!=""||Fee.Trim()!=""||
        Names.Any(s=>s.Trim()!="")||Costs.Any(s=>s.Trim()!="")||Marks.Any(x=>x!=0);
    internal void Use(bool confirmSold=false,bool samePage=false){
        if(!Place.Shop||Proposal is not {} read||read.Slots.Length!=8)return;
        var error=Build(out var page,true);if(page==null){Status=error;return;}
        // Identical names, prices and refresh costs do not identify a page.
        // Never upgrade a sighting into a purchase, even in a partial read.
        if(read.Fee is <0 or >99||read.Slots.Any(x=>x!=null&&(!x.Valid||x.State==3))){
            Status="这份识别结果有冲突，未填入。请重读或手填。";return;
        }
        if(NeedsCheck&&!samePage){
            Status="请确认还是同一页。已刷新请另记一页。";return;
        }
        int clashes=0;int updates=0;
        // A different printed name or price can be a refresh, never silently mix pages.
        for(int i=0;i<8;i++){
            var old=page.Slots[i];var x=read.Slots[i];
            if(old?.State is 2 or 3&&x?.State==1){
                Status="售罄或已购的格子又显示在售。请核对是否刷新，整页未填入。";return;
            }
            if(old!=null&&x!=null&&(old.Name!=x.Name||old.Price!=null&&x.Price!=null&&old.Price!=x.Price)){
                Status="商品或价格变了。先核对格位。已经刷新请另记一页。";return;
            }
        }
        if(page.Fee!=null&&read.Fee!=null&&page.Fee!=read.Fee){
            Status="两次刷新报价不同。已刷新请另记一页。";return;
        }
        if(page.Fee==null&&read.Fee!=null){Fee=read.Fee.Value.ToString();updates++;}
        for(int i=0;i<8;i++){
            var old=page.Slots[i];var see=read.Slots[i];
            if(confirmSold&&old?.State==1&&see?.State==2)old=old with{State=0};
            var merged=ArborSlot.Fill(old,see,out var conflict);
            if(conflict){clashes++;continue;}
            if(merged==null||merged==page.Slots[i])continue;
            Names[i]=merged.Name;Costs[i]=merged.Price?.ToString()??"";Marks[i]=merged.State;updates++;
        }
        Dirty|=updates>0;
        Status=(updates>0?$"已填 {updates} 处，请核对并保存。":"没有可补的空项。")+
            (clashes>0?$"有 {clashes} 格状态不同，保留原记录。":"");
    }
}
