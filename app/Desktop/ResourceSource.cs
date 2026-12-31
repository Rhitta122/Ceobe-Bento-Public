namespace Tide;
internal static class ResourceSource {
    internal const string Repo="Rhitta122/Ceobe-Bento-Public";
    internal const string Pin="3218491bf9fa5c5919d30bc6ed0e869b66fd885c8e535141c2da591ef93ad5be";
    internal static readonly Pantry.Pref Official=new(Repo,Pin);
    internal static readonly Dictionary<string,string> Paths=new(StringComparer.Ordinal){
        ["vision/corridor.onnx"]="blackflow",
        ["vision/detectors.npz"]="blackflow",
        ["data/sami/sami-coach-082.json"]="sami",
        ["data/sami/tactics-v1.json"]="sami",
        ["data/sami/upgrade11.json"]="sami",
        ["data/sami/year-study.json"]="sami",
        ["vision/sarkaz/bank.npz"]="sarkaz",
        ["vision/sarkaz/duo.npz"]="sarkaz",
        ["vision/sarkaz/meter.npz"]="sarkaz",
        ["vision/sarkaz/selection.npz"]="sarkaz",
        ["vision/sarkaz/verbs.npz"]="sarkaz",
        ["vision/sui/bank.npz"]="sui",
        ["vision/sui/cloud.npz"]="sui",
        ["vision/sui/extra.npz"]="sui",
        ["vision/sui/extra2.npz"]="sui",
        ["vision/sui/north.npz"]="sui",
        ["vision/sui/resource.npz"]="sui",
        ["vision/sui/resource2.npz"]="sui",
    };
    internal static bool IsFile(Pantry.Part p)=>Paths.TryGetValue(p.Kind,out var theme)&&theme==p.Theme;
    internal static bool Ranking(string kind)=>kind is "recruit" or "reward" or "store";
    internal static bool Special(Pantry.Part p)=>Ranking(p.Kind)||IsFile(p);
    internal static string Original(string id)=>Path.Combine(AppContext.BaseDirectory,id.Replace('/',Path.DirectorySeparatorChar));
}
