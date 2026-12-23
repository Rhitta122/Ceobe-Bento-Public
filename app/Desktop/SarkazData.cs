namespace Tide;
public sealed record SarkazStage(string id,int baseLimit,int cost,int cols,int rows,bool variant,string level);
public sealed record SarkazItem(string id,string name,string type,string desc,string rarity,bool canSacrifice,int weight,int value,string? fragmentType);
public sealed record ThoughtMix(string a,string b,string reward,int count);
public sealed record ThoughtRecipe(string[] fragmentTypeList,int fragmentSquareSum,string poolRarity,
    double relicProp,double shieldProp,double populationProp,string[]? overrideConditionBandIds,string? overrideRecipeId);
public sealed record BoostLevel(int costItemCount,string desc,string upgradeId);
public sealed record BoostGroup(BoostLevel[] permItemList,BoostLevel[] tempItemList);
public sealed record SarkazEnvironment(Dictionary<string,string[]> pool,ThoughtMix[] mix,
    Dictionary<string,BoostGroup> boosts,ThoughtRecipe[] recipe);
public static class SarkazData
{
    public static readonly string[] Areas={"自动","熔魂之始","锻铁根须","灰铸迷城","或然歧域","虚实疆界","辉光天顶","逍遥兰若","无终安息","诡谲断章"};
    public static readonly string[] Names={"未知","作战","紧急作战","不期而遇","失与得","诡意行商","先行一步","思维边界","狭路相逢","安全的角落","得偿所愿","兴致盎然","去伪存真","命运所指","险路恶敌","迷雾重重"};
    public static int Key(string label)=>Math.Max(0,Array.IndexOf(Names,label));
    public static string Name(int code)=>code>=0&&code<Names.Length?Names[code]:Names[0];
    public static string Area(int zone)=>zone>0&&zone<Areas.Length?Areas[zone]:"区域待定";
    public static T Read<T>(string stem)=>Catalog.Read<T>("data/sarkaz/"+stem+".json");
    public static readonly Lazy<Stage[]> Stages=new(()=>Read<Stage[]>("stages"));
    public static readonly Lazy<Item[]> Items=new(()=>Read<Item[]>("items"));
    public static readonly Lazy<Dictionary<string,SarkazStage>> Details=new(()=>Read<SarkazStage[]>("stages").ToDictionary(x=>x.id));
    public static readonly Lazy<Dictionary<string,SarkazItem>> Attributes=new(()=>Read<SarkazItem[]>("items").ToDictionary(x=>x.id));
    public static readonly Lazy<SarkazEnvironment> World=new(()=>Read<SarkazEnvironment>("environment"));
}

