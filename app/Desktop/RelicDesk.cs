using Bento.Kitchen;
using Bento.Strategy;
using Meal=Tide.LunchCoach;
namespace Tide;

public sealed partial class Shell
{
    readonly TrayState pantryLog=new(),pantryHud=new();
    string pendingRelic="";
    void OpenRelic(bool game,Benefit? row=null)
    {
        // Prefer the live screen when opening a generic preview, even after an
        // earlier manual calculation. Specific user choices still win.
        pendingRelic=row?.Id??VisibleRelics(reading,Environment.TickCount64).FirstOrDefault()??"*";
        lunchTrial=null;
        if(game){mode="参谋";heldFilter="";hudMap=null;RefreshHud();}
        else Nav(LunchIndex);
    }
    // Manual reads with a shared cover must not default to the first grade
    // in one of the legacy bag lists. Other item types retain the old routing.
    bool PreviewFamily(Reading frame){
        if(frame.Ambiguous||frame.Map!=null||frame.Match!=null||frame.Event!=""||
            frame.Hovered==null&&!frame.Goods.Any(i=>GradeMap.Shared(i.id)))return false;
        var current=VisibleRelics(frame,Environment.TickCount64);
        var first=RelicBridge.Here.FirstOrDefault(x=>current.Contains(x.Id)&&GradeMap.Shared(GradeMap.Root(x.Id)));
        if(first==null)return false;
        OpenRelic(false,first);
        return true;
    }
    void NextRelic(bool game)
    {
        if(pendingRelic=="")return;
        var dest=game?pantryHud:pantryLog;
        if(RelicBridge.Here.FirstOrDefault(z=>z.Id==pendingRelic) is {} row)dest.Preview(row);
        else {dest.Page=0;dest.Filter=0;dest.Query="";}
        lunchTab=5;pendingRelic="";
    }
    internal static void RecordRelic(Run save,Benefit row,bool own,int? layers)
    {
        if(row.Theme!=Meal.Theme||save.Done||layers is <0 or >999)return;
        var item=Catalog.Items.FirstOrDefault(i=>i.id==row.Id&&i.name==row.Name);
        if(item==null)return;
        var pos=save.Bag.FindLastIndex(z=>RelicBridge.Match(z)?.Id==row.Id);
        if(own){
            if(pos>=0){
                save.Bag[pos]=save.Bag[pos] with{Layers=layers};
                save.Log(row.Grant is >=9 and <=14&&layers is null or 0?
                    (layers==0?"暂停下张券预览 · ":"恢复下张券预览 · ")+row.Name:
                    "核对层数 · "+item.name+"  "+(layers?.ToString()??"待核"));
            }else{
                RelicBridge.Swap(save,item);
                save.Bag.Add(new Goods(item.name,item.type,id:item.id){Layers=layers});
                save.Log("确认获得 · "+item.name);
            }
        }
        else if(pos>=0){
            if(Catalog.Sarkaz)save.Bag[pos]=save.Bag[pos] with{used=true};
            else save.Bag.RemoveAt(pos);
            save.Log("已消耗或换出一件 · "+item.name);
        }
    }
    internal static string[] VisibleRelics(Reading? input,long now)
    {
        var ids=(input?.Goods??Array.Empty<Item>()).Select(i=>RelicBridge.Match(i.id,i.name)?.Id)
            .OfType<string>().Distinct().ToList();
        if(input==null)return ids.ToArray();
        if(input.Hovered is {} cover){
            if(now-input.IconTime is <0 or >=4200)ids.Remove(cover.Id);
            else if(GradeMap.Shared(cover.Id)&&!ids.Any(id=>GradeMap.Root(id)==cover.Id))
                ids.AddRange(RelicBridge.Here.Where(b=>GradeMap.Root(b.Id)==cover.Id).Select(b=>b.Id));
        }
        // A tooltip and a clipped label for the same icon can be visible at once.
        // Keep all explicitly read suffixes, never the extra grades inferred from a stem.
        if(ids.Any(GradeMap.Shared)&&input.Words.Length>0){
            var keys=RelicNames.Index(RelicBridge.Here,Meal.Theme);
            var explicitIds=input.Words.Select(b=>RelicNames.Read(keys,b.text)).Where(x=>x.Length==1)
                .Select(x=>x[0]).Where(ids.Contains).ToHashSet(StringComparer.Ordinal);
            var roots=explicitIds.Select(GradeMap.Root).Where(GradeMap.Shared).ToHashSet(StringComparer.Ordinal);
            ids.RemoveAll(id=>roots.Contains(GradeMap.Root(id))&&!explicitIds.Contains(id));
        }
        return ids.ToArray();
    }
    UIElement LunchPantry(bool game,Meal.Field view)
    {
        var session=game?pantryHud:pantryLog;
        session.Bind(run);
        var revision=session.Revision;
        var currentRun=run;
        var context=RelicBridge.View(run,view);
        session.Seen=VisibleRelics(reading,Environment.TickCount64);
        var style=new TrayStyle(C(Skin.Paper),C(Skin.Tile),C(Skin.Light),C(Skin.Dim),C(Skin.Accent),C(Skin.Second),C(Red),
            (title,act,on)=>LunchButton(title,act,on),(value,hint)=>Input(value,hint));
        bool readOnly=run.Done||storyTrial!=null;
        var ui=new RelicWorkspace(context,session,style,RelicBridge.People,
            (item,own,level)=>{
                if(!ReferenceEquals(currentRun,run)||run.Done||storyTrial!=null||!session.SameVisit(run)||
                    session.Revision!=revision||item.Theme!=Meal.Theme||
                    !Catalog.Items.Any(i=>i.id==item.Id&&i.name==item.Name))
                    throw new ArgumentException("已切换地图或记录，请重新核对本局藏品。");
                bool held=run.Bag.Any(x=>RelicBridge.Match(x)?.Id==item.Id);
                if(held!=context.Has(item)||(!own&&!held))
                    throw new ArgumentException("持有记录有变化，请刷新后核对。");
                if(own&&!held&&TeamRelics.Tool(item)&&
                    !RelicBridge.Current(run).SequenceEqual(context.Held.Where(h=>TeamRelics.Tool(h.Item)).Select(h=>h.Item.Name)))
                    throw new ArgumentException("当前支援道具已变，请刷新后再确认替换。");
                if(own&&held&&item.Grant is >=9 and <=14){
                    var copies=run.Bag.Where(x=>RelicBridge.Match(x)?.Id==item.Id).ToArray();
                    var saved=context.Held.Single(x=>x.Item.Id==item.Id);
                    if(copies.Length!=1||copies[0].Recipients is {Length:>0}||copies[0].Layers!=saved.Stacks||
                       copies[0].Layers is not (null or 0 or 1))
                        throw new ArgumentException("有多条记录或归属已变，请先核对背包。");
                }
                if(own&&!held&&!session.Accept(item.Id,true,revision,session.FromShop(item.Id)))
                    throw new ArgumentException("本件已记或候选已清除，请重新核实。");
                try{LunchSave(game,r=>RecordRelic(r,item,own,level));}
                catch{session.NewVisit();throw;}
                if(own){pantryLog.RemoveOffer(item.Id);pantryHud.RemoveOffer(item.Id);}
            },
            edit=>LunchSave(game,r=>edit(r.Cabinet??=new Locker())),readOnly,
            (row,names)=>{
                if(!ReferenceEquals(currentRun,run)||run.Done||storyTrial!=null||!session.SameVisit(run)||
                   session.Revision!=revision||row.Theme!=Meal.Theme||!Owned.Safe(row.Id,names))
                    throw new ArgumentException("本局已变化，请重新核对归属。");
                var list=run.Bag.Where(x=>RelicBridge.Match(x)?.Id==row.Id).ToArray();
                var prior=context.Held.FirstOrDefault(o=>o.Item.Id==row.Id);
                if(list.Length!=1||prior==null||!(list[0].Recipients??Array.Empty<string>()).SequenceEqual(prior.Owners)||
                   list[0].Layers!=prior.Stacks||row.Grant is >=9 and <=14&&prior.Stacks is not (null or 0 or 1))
                    throw new ArgumentException("有多条记录或归属已变，请先核对背包。");
                LunchSave(game,r=>{
                    int i=r.Bag.FindLastIndex(x=>RelicBridge.Match(x)?.Id==row.Id);
                    if(!r.Done&&i>=0){
                        var source=r.Bag[i];
                        bool single=row.Grant is >=9 and <=14;
                        r.Bag[i]=source with{Recipients=names,Layers=single&&names.Length==1&&source.Layers==0?null:
                            single&&names.Length==0&&prior.Owners.Length>0?0:source.Layers};
                    }
                });
            },()=>{
                if(!ReferenceEquals(currentRun,run)||session.Revision!=revision||!session.SameVisit(run))
                    throw new ArgumentException("已切换本局，请重新查看候选。");
                pantryLog.LeaveShop();pantryHud.LeaveShop();
                session.Feedback="已清空本组候选，持有和余额未变。";
                LunchRefresh(game);
            },RouteRead.For(run,Meal.Theme),Meal.ChainLocked(run),RelicBridge.Purchasing(run,context));
        return ui.Root;
    }
    string RelicGlimpse(Benefit b)
    {
        var shelf=RelicBridge.View(run);
        if(b.ExitZone)return b.Scope;
        var pickup=shelf.OnPickup(b);
        if(pickup.Length>0)return shelf.Has(b)?pickup[0]:"免费取得试算  ·  "+string.Join("  /  ",pickup.Take(2));
        if(b.Tool||b.OnlyFlow||b.Career&&!b.Actors)return b.Scope;
        var rows=shelf.Roster.OrderBy(x=>x.Away).ThenByDescending(x=>x.Lineup).ThenByDescending(x=>shelf.Cache.Main.Contains(x.Name))
            .Select(tag=>(tag,v:shelf.Focus(b,tag.Name))).Where(x=>x.v.Relevant).ToArray();
        if(rows.Length==0)return shelf.Roster.Length>0?"当前名单未匹配 · 可进参谋核对":"先在本局参谋中补充已招名单。";
        string people=string.Join("、",rows.Take(4).Select(x=>x.tag.Name+(x.tag.Away?"（暂离）":x.tag.Lineup?"（出战）":"")));
        var first=rows[0].v;
        return people+(rows.Length>4?" 等 "+rows.Length+" 人":"")+"\n"+first.Lane+"    "+(first.Terms.Length>0?first.Value:first.Action);
    }
}
