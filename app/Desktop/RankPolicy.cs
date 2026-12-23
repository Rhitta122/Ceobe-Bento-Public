using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
namespace Tide;

// Numeric pre-reveal observations only. The caller separately decides whether
// the visible board and the N15 session are eligible for a scouting hint.
internal sealed record RankPolicy(int edition,string baseline,string evidence,string[] labels,
    string[] methods,double[] thresholds,Dictionary<string,NodeKernel.Weights> bank){
    static bool Digest(string? s)=>s is {Length:64}&&s.All(Uri.IsHexDigit);
    internal static RankPolicy? Read(byte[]? input,string expected,string original,string[] names,double[] legacy){
        if(input is not { Length:>0 and <=1200000 }||!Digest(expected)||!Digest(original)||
            !string.Equals(Convert.ToHexString(SHA256.HashData(input)),expected,StringComparison.OrdinalIgnoreCase))return null;
        try{
            var p=JsonSerializer.Deserialize<RankPolicy>(input);
            if(p==null||p.edition!=11||!string.Equals(p.baseline,original,StringComparison.OrdinalIgnoreCase)||!Digest(p.evidence)
                ||p.labels is not {Length:4}||!p.labels.SequenceEqual(names.Take(4))||p.methods is not {Length:4}
                ||!p.methods.All(NodeKernel.Variants.Contains)||p.methods.All(x=>x=="original")
                ||p.thresholds is not {Length:4}||!p.thresholds.All(x=>double.IsFinite(x)&&x>=0&&x<=1)
                ||legacy.Length!=4||p.bank==null)return null;
            for(int j=0;j<4;j++)if(p.methods[j]=="original"&&legacy[j]!=p.thresholds[j])return null;
            var used=p.methods.Select(NodeKernel.Need).Where(x=>x!="").ToHashSet();
            if(!used.SetEquals(p.bank.Keys)||p.bank.Any(t=>t.Value==null||t.Key!=t.Value.mode||!NodeKernel.Valid(t.Value)))return null;
            return p;
        }catch(Exception e)when(e is JsonException or NotSupportedException or ArgumentException){return null;}
    }

    internal bool Apply(NodeKernel.View input,NodeSight.Icon[]? visible,double[] baseScores){
        if(visible==null||visible.Length>128||baseScores.Length!=5||!NodeKernel.Suitable(input)||
            baseScores.Any(t=>!double.IsFinite(t)||t<=0||t>=1))return false;
        var view=NodeSight.Context(input,visible);
        var next=(double[])baseScores.Clone();
        for(int i=0;i<4;i++){
            if(methods[i]=="original")continue;
            double value=NodeKernel.Score(view,methods[i],i,baseScores[i],bank);
            if(!double.IsFinite(value)||value<0||value>1)return false;
            next[i]=value;
        }
        // Independent one-vs-rest decisions. Do not normalise the four
        // results together or shift scores for an unapproved objective.
        Array.Copy(next,baseScores,4);
        return true;
    }
}
