namespace Tide;
internal static class SamiFragment {
    // When the detail panel fades in, labels stay legible after roads disappear.
    // Don't replace a live map on this floor with disconnected stubs.
    internal static bool Partial(Board? previous,Board? next){
        if(previous is not {template:"sami",source:"窗口 · 可见节点"} old||
           next is not {template:"sami",auto:true,rewrite:false,nodes.Count:>=2} b||
           old.floor!=b.floor||b.floor is <=0 or 8||!b.Valid()||!old.Valid()||
           b.nodes.Any(n=>n.manual)||b.nodes.Max(n=>n.x)-b.nodes.Min(n=>n.x)<.18||
           b.edges.Any(e=>!SamiLinks.IsVertical(b,e)))return false;
        return old.edges.Any(e=>!SamiLinks.IsVertical(old,e));
    }
}
