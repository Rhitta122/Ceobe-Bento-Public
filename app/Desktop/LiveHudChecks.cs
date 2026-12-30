namespace Tide;
public sealed partial class Shell {
    // Evidence for replay lives on the video clock. CPU time and file names are not
    // frame identifiers. A frame without provenance still contributes field accuracy.
    sealed record PriorHud(string Scope,long Time,int Layer,Reading Read,Dictionary<string,string> Fields);
    static string PixelKey(BitmapSource image){
        int stride=checked((image.PixelWidth*image.Format.BitsPerPixel+7)/8);
        var pixels=new byte[checked(stride*image.PixelHeight)];
        image.CopyPixels(pixels,stride,0);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(pixels));
    }
    static string? ReplayTag(JsonElement e,string key)=>
        e.TryGetProperty(key,out var tag)&&tag.ValueKind==JsonValueKind.String?tag.GetString()?.Trim():null;
    // A projection for debugging a recorded sweep, not a new observation or a label.
    // Never enter Apply/Change, touch the real journal, or treat a larger view as truth.
    static object? ReplayRoads(Run trace,Board? raw,long stamp){
        if(raw==null)return null;
        var b=JsonSerializer.Deserialize<Board>(JsonSerializer.Serialize(raw))!;
        b.time=DateTime.UnixEpoch.AddMilliseconds(stamp);
        if(b.source!="局部回看")b.source=Catalog.Sami?"窗口 · 可见节点":"窗口识别";
        if(!(Catalog.Sami?b.Valid()&&RecallMaps.Eligible(b):AtlasUnion.Accept(b)))return null;
        var old=trace.Steps.LastOrDefault()?.board;
        if(old!=null&&!Catalog.Sami&&!AtlasUnion.Compatible(old,b))trace.Steps.Clear();
        trace.Floor=b.floor;
        trace.Steps.Add(new Step(b.time,"录像临时观察",b.floor,"",b));
        if(trace.Steps.Count>25)trace.Steps.RemoveAt(0);
        var frames=RecallMaps.Frames(trace);
        if(frames.Length!=trace.Steps.Count)return null;
        var v=RecallMaps.Project(trace,frames,frames.Length-1);
        // Retain the endpoints of multi-view garden drawings for offline
        // comparison. Equal edge counts alone may hide swapped branches.
        if(Catalog.Sui&&v.Count>1)return new{parts=v.Count,nodes=v.Map.nodes.Count,edges=v.Map.edges.Count,
            cells=v.Map.nodes.Select(n=>new[]{n.col,n.row}).ToArray(),roads=v.Map.edges.ToArray()};
        return new{parts=v.Count,nodes=v.Map.nodes.Count,edges=v.Map.edges.Count};
    }
    static bool SameVideoMap(Reading prior,Reading next){
        var a=prior.Map??prior.Glimpse;var b=next.Map??next.Glimpse;
        if(a==null||b==null||a.nodes.Count<2||a.edges.Count==0||a.rewrite||b.rewrite||
            a.inferred.Count!=0||b.inferred.Count!=0||a.Signature()!=b.Signature())return false;
        return a.nodes.Zip(b.nodes).All(p=>Math.Abs(p.First.x-p.Second.x)<.035&&Math.Abs(p.First.y-p.Second.y)<.035);
    }
    static string VideoScene(Reading r)=>
        r.MovementPanel?"movement":r.CoveredTitle?"detail":r.Ambiguous?"ambiguous":r.Held!=null?"held":r.Shop!=null?"shop":
        r.RosterCandidates?.Eligible==true?"roster":r.Match!=null||r.ScoutPanel!=null?"detail":
        r.Event!=""||r.Prompt!=""?"event":r.Goods.Length>0?"items":
        r.Map!=null||r.Glimpse!=null?"map":"unknown";
    void ReplayHud(string folder,string path,Action<bool,string> check){
        using var file=JsonDocument.Parse(File.ReadAllBytes(path));
        if(!Catalog.Sami&&!File.Exists(Scanner.Runtime))throw new IOException("录像回放缺少地图运行环境");
        var list=new List<object>();
        PriorHud? previous=null;
        var seen=new HashSet<(string Scope,string PixelKey)>();
        var clock=new Dictionary<string,long>();
        var trace=new Run();
        foreach(var entry in file.RootElement.EnumerateArray()){
            if(entry.GetProperty("theme").GetString()!=Catalog.Topic){previous=null;continue;}
            string source=entry.GetProperty("path").GetString()!;
            var image=LocalVision.Load(source);
            var read=Task.Run(()=>SamiScale.ReadAsync(image,0,false)).GetAwaiter().GetResult();
            var timer=Stopwatch.StartNew();
            var values=LiveHeader.Read(read,image);
            double ms=timer.Elapsed.TotalMilliseconds;
            object? trend=null;string evidence="single";
            var last=previous;previous=null;
            int layer=read.Map?.floor??read.Glimpse?.floor??read.Floor;
            bool passive=entry.TryGetProperty("passive",out var flag)&&flag.ValueKind==JsonValueKind.True;
            string scene=VideoScene(read);
            if(ReplayTag(entry,"sequence") is {Length:>0} id){
                var active=new Run{Floor=layer,Difficulty=10};
                LunchCoach.Edit(active).ReserveHope=2;LunchCoach.Edit(active).ReserveGold=3;
                var scope=new[]{Catalog.Topic,ReplayTag(entry,"origin"),ReplayTag(entry,"episode"),ReplayTag(entry,"area"),id,passive?"video":"control"};
                string key=JsonSerializer.Serialize(scope);
                if(scope.Any(string.IsNullOrWhiteSpace)||!entry.TryGetProperty("timeMs",out var stamp)||
                   stamp.ValueKind!=JsonValueKind.Number||!stamp.TryGetInt64(out long at)||at<0||at>253402300799999L)evidence="no-source-time";
                else if(clock.TryGetValue(key,out var high)&&at<=high)evidence="out-of-order";
                else{
                    clock[key]=at;
                    if((passive?ReplayTag(entry,"scene")!="observe"||scene!="map"||layer<1:ReplayTag(entry,"scene")!="map")||
                        read.Shop!=null||read.Held!=null||read.Ambiguous||read.MovementPanel||read.CoveredTitle||
                        read.Match!=null||read.Event!=""||read.Prompt!=""||read.RosterCandidates?.Eligible==true||
                        (layer>0&&read.Floor>0&&layer!=read.Floor))evidence="other-scene";
                    else if(!seen.Add((key,PixelKey(image))))evidence="repeat";
                    else{
                        previous=new(key,at,layer,read,values);
                        if(last==null||last.Scope!=key||last.Layer!=layer)evidence="first";
                        else if(at-last.Time>LiveWallet.PairSpan)evidence="gap";
                        else if(passive&&!SameVideoMap(last.Read,read))evidence="map-change";
                        else{
                            // Replay just the adjacent pair at its original spacing. Never
                            // carry a previous scene's wallet, route, or player settings.
                            long now=Environment.TickCount64;
                            LiveWallet.Push(active,last.Read,last.Fields,now-(at-last.Time));
                            LiveWallet.Push(active,read,values,now);
                            evidence="pair";
                        }
                    }
                }
                trend=new{hope=LunchCoach.Hope(active),free=LunchCoach.FreeHope(active),coins=RelicBridge.View(active).Scene.Coins,
                    spendable=LunchCoach.Purse(active).Spendable,ap=LunchCoach.Stat(active,"行动力")};
            }
            if(!passive||evidence is not ("pair" or "map-change"))trace.Steps.Clear();
            if(passive){
                var b=read.Map??read.Glimpse;
                // Mirror ApplyGarden's window source on this throw-away reading only.
                if(Catalog.Sui&&b!=null&&b.auto&&b.source=="界园读图")b.source="窗口识别";
                var projection=evidence!="pair"?null:ReplayRoads(trace,b,previous!.Time);
                Board? slide=evidence=="map-change"&&last!=null&&previous!=null&&b!=null?
                    GardenSlide.Confirm(last.Read.Map,b,previous.Time-last.Time):null;
                bool crop=Catalog.Sarkaz&&b is {nodes.Count:>0,edges.Count:0}&&b.nodes.All(p=>p.col==b.nodes[0].col);
                if(projection==null&&evidence!="map-change")trace.Steps.Clear();
                list.Add(new{origin=ReplayTag(entry,"origin"),sequence=ReplayTag(entry,"sequence"),
                    timeMs=entry.TryGetProperty("timeMs",out var t)&&t.ValueKind==JsonValueKind.Number&&t.TryGetInt64(out long pts)?(long?)pts:null,
                    scene,layer,evidence,values,trend,projection,nodes=b?.nodes.Count,edges=b?.edges.Count,
                    spots=b?.nodes.Select(n=>new{n.x,n.y,n.col,n.row,n.type}).ToArray(),links=b?.edges.ToArray(),
                    partial=read.Map==null&&b!=null,shop=read.Shop?.Rows.Length,prices=read.Shop?.Rows.Count(t=>t.Price!=null),
                    stall=read.Shop is {} s?new{money=s.Money,detail=s.Detail,blocked=s.Short,buttonUnknown=s.ButtonUnknown,
                        rows=s.Rows.Select(r=>new{id=r.Item.id,price=r.Price,sold=r.Sold}).ToArray()}:null,
                    ambiguous=read.Ambiguous,crop,
                    marketCheck=entry.TryGetProperty("checkParts",out var flagParts)&&flagParts.ValueKind==JsonValueKind.True?
                        MarketReplay.Read(image):null,
                    grid=b?.Garden is {} garden?new{mode=garden.Mode,fit=garden.DeskFit,b.auto,b.source,
                        accepted=AtlasUnion.Accept(b),valid=b.Valid()}:null,
                    sliding=slide==null?null:new{nodes=slide.nodes.Count,edges=slide.edges.Count,
                        unknown=slide.nodes.Count(n=>n.type=="未知"),roads=slide.edges.ToArray()},
                    sold=read.Shop?.Rows.Count(t=>t.Sold),held=read.Held?.Items.Length,unread=read.Held?.Unread,
                    roster=read.RosterCandidates?.Names.Length,expected=read.RosterCandidates?.Expected,goods=read.Goods.Length,
                    useAsLabel=false});
            }
            else list.Add(new{source,ms,values,trend,evidence,layer,map=read.Map?.floor,read.Ambiguous,stage=read.Match?.id,read.Event,read.Width,read.Height,read.CommandMeter,top=read.Words.Where(z=>z.y<read.Height*.48).ToArray()});
        }
        File.WriteAllText(Path.Combine(folder,"read.json"),JsonSerializer.Serialize(list));
        check(list.Count==file.RootElement.EnumerateArray().Count(e=>ReplayTag(e,"theme")==Catalog.Topic),"原图读取计数 "+list.Count+" 帧，连续性另验");
    }
}
