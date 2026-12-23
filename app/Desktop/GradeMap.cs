// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
namespace Tide;
internal static class GradeMap
{
    // The local inventory records the lower tiers with suffixes a, b and c.
    // Require the full set before folding it. Never infer a variant from a picture.
    static readonly Lazy<HashSet<string>> groups=new(()=>{
        var ids=RelicBridge.All.Select(x=>x.Id).ToHashSet(StringComparer.Ordinal);
        return ids.Where(k=>ids.Contains(k+"_a")&&ids.Contains(k+"_b")&&ids.Contains(k+"_c")).ToHashSet(StringComparer.Ordinal);
    });
    internal static bool Shared(string id)=>groups.Value.Contains(id);
    internal static string Root(string id)=>id.Length>2&&id[^2]=='_'&&(id[^1] is 'a' or 'b' or 'c')&&Shared(id[..^2])?id[..^2]:id;
}
