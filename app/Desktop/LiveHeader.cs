namespace Tide;

internal sealed partial class HeaderGlyphs {
    // The life cap belongs to the same native HUD as the current value.
    // Reading it does not make the fragment eligible for routing.
    internal static bool RegisteredFragment(Reading input,BitmapSource frame)=>
        Catalog.Topic=="blackflow"&&input.Map==null&&input.Width==frame.PixelWidth&&
        input.Height==frame.PixelHeight&&input.Goods.Length==0&&
        input.Glimpse is {source:"局部回看",ok:true,auto:false,floor:>=1 and <=5} piece&&
        input.Floor==piece.floor&&piece.Here!=null&&
        piece.template.StartsWith($"floor-{piece.floor}-",StringComparison.Ordinal)&&AtlasUnion.Accept(piece);
    internal static string? LevelOnPartialBoard(Reading input,BitmapSource frame){
        if(input.CommandMeter!=null||!RegisteredFragment(input,frame))return null;
        // OffsetLevel checks two neighbouring fits of the same original HUD
        // and a shared companion counter. LiveWallet still needs another frame.
        return FramedLevel(frame,false);
    }
}

internal static class LiveHeader {
    // Not a balance. Keep a multi-digit match only as the first observation.
    // A clipped single digit must start over after the animation ends.
    internal sealed class Counting : Dictionary<string,string> {
        internal string? First {get;}
        internal Counting(Dictionary<string,string> values):base(values){
            if(Remove("源石锭",out var text)&&text.Length>=2)First=text;
        }
    }

    // The two class vouchers share a centered "or". A name in a card, the
    // open roster, a shop or a confirmation alone cannot identify this view.
    internal static bool ClassPair(Reading r){
        if(Catalog.Topic!="blackflow"||r.Width<640||r.Height<360||
           r.Map!=null||r.Glimpse!=null||r.Ambiguous||r.Match!=null||r.MovementPanel||
           r.CoveredTitle||r.Event!=""||r.Prompt!=""||r.Held!=null||r.Shop!=null||
           r.RosterCandidates is {Eligible:true} or {Names.Length:>0})return false;
        bool ClassTitle(string s)=>s is "先锋招募券" or "近卫招募券" or "重装招募券" or "狙击招募券"
            or "术师招募券" or "医疗招募券" or "辅助招募券" or "特种招募券";
        var row=r.Words.Where(x=>x.w>0&&x.h>0&&x.x>=0&&x.x+x.w<=r.Width&&x.y>=0&&x.y+x.h<=r.Height)
            .Select(b=>(s:b.text.Trim(),x:(b.x+.5*b.w)/r.Width,y:(b.y+.5*b.h)/r.Height))
            .Where(b=>b.y is >.32 and <.59&&(b.s=="或是"||ClassTitle(b.s)))
            .OrderBy(b=>b.x).ToArray();
        return row.Length==3&&row[1].s=="或是"&&row[1].x is >.46 and <.54&&
            ClassTitle(row[0].s)&&ClassTitle(row[2].s)&&row[0].s!=row[2].s&&
            row[0].x is >.26 and <.45&&row[2].x is >.55 and <.74&&
            Math.Abs(row[0].x+row[2].x-2*row[1].x)<.05&&
            row.Max(b=>b.y)-row.Min(b=>b.y)<.032;
    }

    // A stage card needs two readable counters. A rejected HP value is never
    // one of them. Only a distinct footprint counter can support the level.
    internal static bool CheckFootprint(Reading input,bool obscured,Dictionary<string,string> values)=>
        obscured&&Catalog.Topic=="blackflow"&&input.Map==null&&!input.Ambiguous&&input.Event==""&&
        input.Held==null&&input.Shop==null&&input.RosterCandidates?.Eligible!=true&&
        input.Match?.id?.StartsWith("ro6_",StringComparison.Ordinal)==true&&
        values.Count==1&&values.ContainsKey("指挥等级");
    // Read only the original, verified client region. Never use a resized
    // HUD as numerical evidence. Inner coordinates belong to a local copy.
    internal static bool RestoreClient(ref Reading input,ref BitmapSource frame){
        if(input.Map?.Garden is not {Framed:true} g)return true;
        if(!Catalog.Sui||!g.HudFit||!input.Map.Valid()||g.HeaderViewport is not {Length:4} q||
           input.CommandMeter!=null||input.Shop!=null||input.Match!=null||input.Ambiguous||
           frame.PixelWidth!=q[0]||frame.PixelHeight!=q[1]||input.Width!=q[0]||input.Height!=q[1])return false;
        int x=q[2],y=q[3];
        if(x<0||y<0||x>=q[0]/4||y>=q[1]/4||(x>0)==(y>0))return false;
        int w=q[0]-2*x,h=q[1]-2*y;
        if(h<370||w<660||Math.Abs(w/(double)h-16d/9)>.02)return false;
        var words=input.Words.Where(t=>t.x>=x&&t.x+t.w<=x+w&&t.y>=y&&t.y+t.h<=y+h)
            .Select(t=>t with{x=t.x-x,y=t.y-y}).ToArray();
        var field=new CroppedBitmap(frame,new Int32Rect(x,y,w,h));field.Freeze();
        frame=field;
        input=input with{Width=w,Height=h,Words=words};
        return true;
    }
    // Runs on the existing frame worker. No new screen source or retained pixels.
    internal static Dictionary<string,string> Read(Reading input,BitmapSource frame){
        var empty=new Dictionary<string,string>();
        if(input.Prompt==Reading.UnclearCard||input.PartsAlert||input.SalePending||input.Held!=null||input.Shop!=null||input.RosterCandidates?.Eligible==true)return empty;
        try{
            if(input.Map?.Garden is {Framed:true}){
                // A whole-window meter cannot authorize a crop or supply
                // numbers. Recompute it on the same verified client as the HUD.
                input=input with{CommandMeter=null};
                if(!RestoreClient(ref input,ref frame))return empty;
                input=input with{CommandMeter=CommandForecast.ReadClient(input with{Frame=frame})};
            }
            bool clear=!input.Ambiguous&&input.Event==""&&input.Match==null&&input.Prompt==""&&
                !input.CoveredTitle&&!input.MovementPanel;
            bool fragment=clear&&input.Glimpse is {source:"局部回看",template:"zoom-grid",ok:true,auto:false} piece&&
                AtlasUnion.Accept(piece);
            // A recognized but incomplete map identifies the HUD, never a route.
            // Keep normal partial-screen conflict checks and the wallet's two-frame rule.
            bool moving=Catalog.Topic=="blackflow"&&input.MovementObscured&&input.Prompt==Reading.MovementWait&&
                input.Width==frame.PixelWidth&&input.Height==frame.PixelHeight&&input.Floor is >=1 and <=5&&
                input.Map==null&&input.Glimpse==null&&!input.Ambiguous&&input.Match==null&&input.Event==""&&
                !input.MovementPanel&&input.Goods.Length==0;
            var result=HeaderGlyphs.ReadLiveScene(clear?input:null,frame,clear&&input.Map is {ok:true},fragment||moving,
                            out bool obscured,out bool hopeConflict,out var disputed,input.Words.Length>0,
                            clear&&HeaderGlyphs.RegisteredFragment(input,frame),out bool counting);
            bool footprints=CheckFootprint(input,obscured,result);
            if(footprints)LiveWoods.Read(input,frame,result);
            // A drawer can hide the next column with the actual HUD still
            // in plain sight. Keep the ordinary non-map top-bar checks.
            if(Catalog.Sui&&input.CoveredTitle&&result.Count<2)return empty;
            // A positively located drawer can supply a second independent
            // counter, but only from a valid zone label plus signal pixels.
            bool pane=Catalog.Sami&&input.VerifiedSamiDetail&&input.Match!=null&&input.Map==null&&
                      !input.Ambiguous&&input.Event==""&&input.Prompt==""&&!input.CoveredTitle&&
                      !input.MovementPanel&&result.Count<=1;
            if(pane){
                bool isolated=result.Count==0;
                LiveSami.Read(input,frame,result);
                if(!result.TryGetValue("抗干扰指数",out var value))return empty;
                // An identified combat panel and zone are independent of the
                // signal disc. Preserve only the disc, never infer HP, money
                // or hope from it. LiveWallet and SignalMeter still need a pair.
                if(isolated){
                    if(input.Width!=frame.PixelWidth||input.Height!=frame.PixelHeight)return empty;
                    var regions=Enumerable.Range(1,Catalog.IceAreas.Length-1).Where(i=>input.Words.Any(b=>
                        (b.x+b.w*.5)/input.Width is >.45 and <.62&&(b.y+b.h*.5)/input.Height is >.04 and <.12&&
                        b.text.Contains(Catalog.IceAreas[i]))).ToArray();
                    if(regions.Length!=1||regions[0]>7||input.Floor!=0&&input.Floor!=regions[0]||
                        !SamiMemory.InRegion(input.Match!,regions[0]))return empty;
                    return new(){{"抗干扰指数",value}};
                }
            }
            if(input.Map==null&&(input.Match!=null||input.Ambiguous||input.Event!=""||
           input.Prompt==Reading.PreviousBattle)&&result.Count<2)return empty;
            if(Catalog.Sami){if(!pane)LiveSami.Read(input,frame,result);}
            else if(Catalog.Sui||Catalog.Sarkaz)LiveStory.Read(input,frame,result);
            else if(Catalog.Topic=="blackflow"&&!footprints)LiveWoods.Read(input,frame,result);
            // A missing road blocks route planning, not the visible command
            // title. Keep this scoped to an independently located footprint.
            if(clear&&!obscured&&!hopeConflict&&disputed==HeaderGlyphs.Dispute.None&&
               result.Count==1&&result.ContainsKey("行动力")&&
               HeaderGlyphs.LevelOnPartialBoard(input,frame) is {} levelText)
                result["指挥等级"]=levelText;
            var rejected=new HashSet<string>();
            void Compare(string key,int? actual,string? text=null){
                if(actual is not >=0||rejected.Contains(key))return;
                if(result.TryGetValue(key,out var other)&&other.Split('/')[0]!=actual.ToString()){
                    rejected.Add(key);result.Remove(key);return;
                }
                if(text!=null||!result.ContainsKey(key))result[key]=text??actual.ToString()!;
            }
            // The XP fraction is a second check on the medallion. It is only
            // useful in its own slot and when the denominator is unambiguous.
            if(result.Count>=2&&input.Width>=640&&input.Height>=360&&input.CommandMeter==null){
                var candidates=new HashSet<int>();
                foreach(var word in input.Words){
                    double x=(word.x+.5*word.w)/input.Width,y=(word.y+.5*word.h)/input.Height;
                    if(x is <.22 or >.34||y is <.035 or >.088)continue;
                    var parts=word.text.Trim().Replace('／','/').Split('/');
                    if(parts.Length!=2||parts[0].Length is <1 or >2||parts[1].Length!=2||
                       !int.TryParse(parts[0],out int xp)||!int.TryParse(parts[1],out int cost)||xp<0||xp>=cost)continue;
                    foreach(int level in Enumerable.Range(1,CommandForecast.Limit(true)-1))
                        if(CommandForecast.Need(level,true)==cost)candidates.Add(level);
                }
                if(candidates.Count==1)Compare("指挥等级",candidates.Single());
            }
            if(input.CommandMeter is {} meter){
                Compare("指挥等级",meter.Level);
                if(meter.Balance is int n&&meter.Cap>=n)Compare("希望",n,n+"/"+meter.Cap);
            }
            if(input.Map is {ok:true} map){
                if(map.Garden is {} g){
                    Compare("目标生命值",g.Life);
                    Compare("希望",g.Hope);
                }
                if(MapMeters.For(map) is {} old){
                    Compare("目标生命值",old.At("目标生命值"));
                    Compare("希望",old.At("希望"));
                    if(Catalog.Topic=="blackflow"&&old.At("源石锭") is int coins&&
                       result.TryGetValue("源石锭",out var found)&&found!=coins.ToString()){
                        rejected.Add("源石锭");result.Remove("源石锭");
                    }
                }
                if(Catalog.Sami||Catalog.Topic=="blackflow")Compare("源石锭",map.gold);
            }
            if(result.TryGetValue("指挥等级",out var lv)&&(!int.TryParse(lv,out var l)||l<1||l>CommandForecast.Limit(true)))
                result.Remove("指挥等级");
            // Do not revive a disputed value from a second reader on this same frame.
            if(hopeConflict)result.Remove("希望");
            if((disputed&HeaderGlyphs.Dispute.Ingot)!=0)result.Remove("源石锭");
            if((disputed&HeaderGlyphs.Dispute.Level)!=0)result.Remove("指挥等级");
            if((disputed&HeaderGlyphs.Dispute.Life)!=0)result.Remove("目标生命值");
            if((disputed&HeaderGlyphs.Dispute.Shield)!=0)result.Remove("护盾");
            return counting?new Counting(result):result;
        }catch(Exception e)when(e is not OutOfMemoryException){return empty;}
    }
}

// A separate, per-run in-memory cache. Journal snapshots and manual overrides
// are never written by the capture loop. No map signature in the confirmation key.
internal sealed class LiveWallet {
    readonly string topic=Catalog.Topic;
    readonly int floor,seenFloor;
    sealed record Piece(string Value,long Seen,bool Ready);
    readonly Dictionary<string,Piece> items=new();
    readonly HashSet<string> expired=new();
    Dictionary<string,string> pending=new();
    long at=-1,delivered=-1;
    const long Active=15000, Keep=45000;
    internal const long PairSpan=5500;
    internal LiveWallet(int floor,int layer){this.floor=floor;seenFloor=layer;}
    internal bool Matches(Run r)=>topic==Catalog.Topic&&r.Floor==floor&&!r.Done;
    internal static string? Manual(Run r,string key){
        if(key=="源石锭")return Catalog.Sui&&r.Garden?.GoldChecked!=true?null:r.GoldOverride?.ToString();
        if(Catalog.Sui){
            var garden=r.Garden;
            if(key=="目标生命值")return garden?.OverLife?.ToString();
            if(key=="希望")return garden?.OverHope?.ToString();
            if(key=="票券"&&garden?.Bound!=true||key=="护盾"&&garden?.ShieldChecked!=true)return null;
            if(key=="烛火")return garden?.Candles?.ToString();
        }
        if(Catalog.Sarkaz){
            if(key=="目标生命值"&&r.Sarkaz?.Life is int l)return l.ToString();
            if(key=="护盾"&&r.Sarkaz?.Shields is int s)return s.ToString();
        }
        return r.HudStats.GetValueOrDefault(key);
    }
    internal string? Seen(Run r,string key){
        if(!Matches(r)||!items.TryGetValue(key,out var p)||!p.Ready||Environment.TickCount64-p.Seen>Active)return null;
        return p.Value;
    }
    internal bool Known(Run r,string key)=>Matches(r)&&(key=="源石锭"||items.ContainsKey(key)||expired.Contains(key)||pending.ContainsKey(key));
    internal static string Stamp(Run r)=>string.Join("|",r.Gold,r.Balance("希望"),r.Balance("目标生命值"),r.Balance("护盾"),r.Balance("行动力"));
    internal string? Hint(Run r,string key)=>Matches(r)&&items.TryGetValue(key,out var p)&&Environment.TickCount64-p.Seen<=Keep?p.Value:null;
    internal bool Sweeping(long now)=>pending.Count>0&&now-at<=PairSpan;
    internal void Forget(string key){items.Remove(key);expired.Add(key);pending.Remove(key);}
    internal void Break(){pending.Clear();returnView=null;}
    string? returnView;
    internal const string PoolHint="黑潭 · 原层地图只供回看。返回后停稳重读全图和行动力，手填值有变请核对。";
    internal static bool PoolTitle(Reading frame)=>!frame.PartsAlert&&Catalog.Topic=="blackflow"&&frame.Width>0&&frame.Height>0&&
        frame.Words.Any(w=>w.w>0&&w.h>0&&w.y>=0&&w.y<frame.Height*.075&&
            (w.x+w.w*.5)/frame.Width is >.35 and <.65&&
            w.text.Replace(" ","").Replace("　","")=="未萌生的摇篮");
    internal static bool EnterPool(Run r){
        if(r.Done||r.PoolHold)return false;
        r.PoolHold=true;
        r.Wallet?.Forget("行动力");
        return true;
    }
    // A title going away (battle, popup, or OCR skip) is not a return.
    // Require the numbered title as well as the map, even for a manual F5.
    static string? NormalView(Reading frame){
        if(frame.Map is not {auto:true,ok:true,rewrite:false,source:"窗口识别",floor:>=1 and <=5} b||
           frame.Floor!=b.floor||frame.Ambiguous||frame.MovementPanel||frame.Match!=null||
           frame.Shop!=null||frame.Held!=null||frame.Glimpse!=null||frame.Event!=""||
           !b.template.StartsWith("floor-",StringComparison.Ordinal)||!b.Valid()||
           b.nodes.Count(n=>n.current)!=1||b.nodes.Any(n=>n.manual)||
           frame.Width<=0||frame.Height<=0||!frame.Words.Any(w=>w.w>0&&w.h>0&&w.y>=0&&w.y<frame.Height*.075&&
               (w.x+w.w*.5)/frame.Width is >.35 and <.65&&
               w.text.Replace(" ","").Replace("　","")==Catalog.BlackNames[b.floor]))return null;
        return b.Signature();
    }
    // The two lines of the broken part notice slide into view from
    // the right. They may briefly lose both suffixes. Only suspend
    // unread balances. This does not move the player or identify a road.
    static bool MovementTransition(Reading input){
        double w=input.Width,h=input.Height;
        if(w<=0||h<=0)return false;
        static string Label(Box b)=>b.text.Replace(" ","").Replace("　","");
        bool InAlert(Box b)=>b.x>=w*.70&&b.x+b.w<=w&&b.w>=w*.055&&b.w<=w*.27&&
            b.y>=h*.075&&b.y+b.h<=h*.26&&b.h>=h*.012&&b.h<=h*.06;
        foreach(var line in input.Words){
            if(!InAlert(line)||Label(line)!="自动切换为徒步跋涉")continue;
            foreach(var head in input.Words){
                if(!InAlert(head)||Math.Abs(head.x-line.x)>w*.015||
                   Math.Abs(head.h-line.h)>head.h*.40||line.y-head.y<head.h*.85||
                   line.y-head.y>head.h*2.1)continue;
                if(Label(head) is "当前装载的加工品已" or "当前装载的加工品已损毁")return true;
            }
        }
        return false;
    }
    // A paid choice can close onto a reward with no HUD. It is evidence of
    // risk only. Never book the price or infer what the player selected.
    static bool PaidPartsPrompt(Reading f){
        if(f.Width<=0||f.Height<=0||f.Words.Length<4)return false;
        bool title=false;
        double confirm=-1,focus=-1;
        int options=0;
        foreach(var w in f.Words){
            if(w.w<=0||w.h<=0||w.x<0||w.y<0||w.x+w.w>f.Width||w.y+w.h>f.Height)continue;
            double x=(w.x+.5*w.w)/f.Width,y=(w.y+.5*w.h)/f.Height;
            if(y is <.10 or >.85||x<.13)continue;
            if(w.text.Length<4||w.text.Length>35)continue;
            string name=w.text.Replace(" ","").Replace("　","");
            if(x is >.14 and <.36&&y>.60&&name=="货从口出"){title=true;continue;}
            if(x>.83&&name is ("确定这么做？" or "确定这么做?")){confirm=y;continue;}
            if(x is <.59 or >.91)continue;
            int bit=name.Replace(',','，') switch {
                "消耗4源石锭，获得1件随机加工品"=>1,
                "消耗4源石锭，获得1件随机概念体"=>2,
                "消耗4源石锭，获得1件随机自然物"=>4,
                _=>0
            };
            if(bit==0)continue;
            options|=bit;
            if(x<.75)focus=y;
        }
        return title&&confirm>0&&focus>0&&Math.Abs(confirm-focus)<.08&&(options&(options-1))!=0;
    }
    long partsChoice=-1;
    bool HoldPartsGold(Reading frame,Dictionary<string,string> values,long now){
        if(topic!="blackflow"||now<=at)return false;
        bool pendingChoice=partsChoice>=0&&now-partsChoice<=Active;
        bool prompt=PaidPartsPrompt(frame);
        partsChoice=prompt?now:-1;
        if(!(pendingChoice||prompt)||values.ContainsKey("源石锭")||
           !items.TryGetValue("源石锭",out var gold)||!gold.Ready)return false;
        items["源石锭"]=gold with{Ready=false};
        return true;
    }
    internal void EnterShop(){
        partsChoice=-1;
        Break();
        if(items.TryGetValue("源石锭",out var gold))items["源石锭"]=gold with{Ready=false};
        expired.Add("源石锭");
    }
    // A repeated shelf can list a single kettle even when several cells
    // have already been sold. Neither a price nor a stamp proves a receipt.
    // Withhold the affected automatic counters pending a fresh HUD pair.
    internal bool CheckShelf(Stall panel){
        EnterShop();
        if(topic!="blackflow"||panel.Mechanic!=null||panel.SellNotice!=null)return false;
        bool pendingChange=false;
        void Pause(string key){
            if(items.TryGetValue(key,out var old)&&old.Ready){
                items[key]=old with{Ready=false};
                pendingChange=true;
            }
        }
        foreach(var slot in panel.Rows){
            // A clearly priced, available item is only an offer. Do not
            // suppress the verified pre-shop budget on that evidence.
            if(!slot.Sold&&slot.Price.HasValue)continue;
            var item=slot.Item;
            if(item.type!="收藏品"||!item.id.StartsWith("rogue_6_relic_",StringComparison.Ordinal))continue;
            if(item.desc.StartsWith("希望+",StringComparison.Ordinal)||item.desc.Contains("，希望+"))Pause("希望");
            if(item.desc.StartsWith("目标生命上限+",StringComparison.Ordinal))Pause("目标生命值");
        }
        return pendingChange;
    }
    internal bool Expire(long now){
        bool changed=false;
        foreach(var (key,p) in items.ToArray()){
            if(now-p.Seen>Keep){items.Remove(key);expired.Add(key);changed=true;}
            else if(p.Ready&&now-p.Seen>Active){items[key]=p with{Ready=false};changed=true;}
        }
        return changed;
    }
    bool Withdraw(Dictionary<string,string> values,bool onMap){
        bool changed=false;
        foreach(var (key,p) in items.ToArray()){
            // Hide the old amount from decisions immediately on disagreement.
            // A temporarily occluded field remains visible with a pending label.
            if(p.Ready&&(values.TryGetValue(key,out var val)?val!=p.Value:onMap&&key is not ("坍缩值" or "钥匙"))){
                items[key]=p with{Ready=false};changed=true;
            }
        }
        return changed;
    }
    internal bool Observe(Dictionary<string,string> values,long now,bool onMap){
        bool changed=Expire(now);
        // Direct synchronous redelivery must not destroy a genuine first sample.
        // No timestamp, pending data or visibility is renewed by the duplicate.
        if(now==at&&pending.Count!=0&&values is not LiveHeader.Counting&&
           pending.Count==values.Count&&values.All(pair=>pending.GetValueOrDefault(pair.Key)==pair.Value))
            return changed;
        if(now-at>PairSpan||now<=at)Break();
        if(Withdraw(values,onMap))changed=true;
        // An old reading may withdraw confidence, but must not become the
        // first half of the next pair, advance the clock, or extend its age.
        if(now<=at)return changed;
        foreach(var (k,v) in values){
            if(pending.GetValueOrDefault(k)!=v)continue;
            if(!items.TryGetValue(k,out var prev)||prev.Value!=v||!prev.Ready)changed=true;
            expired.Remove(k);items[k]=new(v,now,true);
        }
        pending=new(values);at=now;
        if(values is LiveHeader.Counting {First: {} first})pending["源石锭"]=first;
        return changed;
    }
    // Capture is serial. Require both the two observations and their two
    // deliveries to be fresh. Slow first recognition must not compress a gap.
    internal static bool PushCaptured(Run r,Reading input,Dictionary<string,string> values,long observedAt,long completedAt){
        var old=r.Wallet;
        if(observedAt>completedAt||observedAt<0||old!=null&&old.Matches(r)&&
           (observedAt<=old.at||observedAt<old.delivered||completedAt<=old.delivered)){
            old?.Break();
            if(old==null||!old.Matches(r))return false;
            // A conflicting duplicate can invalidate, never renew or seed a pair.
            return old.Withdraw(values,true);
        }
        if(old!=null&&completedAt-old.delivered>PairSpan)old.Break();
        bool changed=Push(r,input,values,observedAt);
        if(r.Wallet is {} accepted)accepted.delivered=completedAt;
        return changed;
    }
    internal static bool Push(Run r,Reading input,Dictionary<string,string> values,long now){
        if(r.Done){r.Wallet=null;r.UnclearLayer=r.PoolHold=false;return false;}
        if(input.PartsAlert){
            if(r.Wallet is not {} previous)return false;
            // Overflow interrupts the route and may follow a trade. The forced
            // inventory hides the counters. Treat them as obscured, just as on
            // a covered map. Keep a pending display, never a spendable amount.
            previous.Break();
            return Catalog.Topic=="blackflow"&&previous.Matches(r)&&previous.Observe(new(),now,onMap:true);
        }
        bool pool=PoolTitle(input),entered=pool&&EnterPool(r);
        int board=pool?0:input.Map?.floor??input.Glimpse?.floor??0;
        int layer=pool?0:board>0?board:Math.Max(0,input.Floor);
        // Readings from a cropped view can confirm counters, never a location.
        // A fresh unlocated run may track them in a display-only layer scope.
        // A located run must not attach them to a different strategic map.
        if(board>0&&input.Floor>0&&input.Floor!=board||r.Floor>0&&layer>0&&r.Floor!=layer){
            bool clear=r.Wallet!=null||!r.UnclearLayer;
            r.Wallet=null;r.UnclearLayer=true;return clear;
        }
        if(r.UnclearLayer&&layer==0)return false;
        r.UnclearLayer=false;
        bool start=r.Wallet?.Matches(r)!=true||
            r.Floor==0&&r.Wallet.seenFloor!=layer;
        if(start)r.Wallet=new(r.Floor,layer);
        var wallet=r.Wallet!;
        if(input.SalePending){
            bool hadGold=wallet.Seen(r,"源石锭")!=null;
            wallet.EnterShop();
            return start||hadGold;
        }
        if(input.Shop!=null){
            // A visible shop has its own balance. An earlier map must not
            // authorize a purchase, even if its 15-second timer has not expired.
            // ReceiveMarket also does this before rendering. Replay has no UI.
            bool hadMapGold=wallet.Seen(r,"源石锭")!=null;
            bool shelfChanged=wallet.CheckShelf(input.Shop);
            return start||hadMapGold||shelfChanged;
        }
        if(wallet.HoldPartsGold(input,values,now))start=true;
        bool onMap=input.Map!=null||input.Glimpse!=null||values.Count!=0||values is LiveHeader.Counting||
            // Moving can spend coins or action points while the drawer hides
            // every counter. A detected transition is still a covered HUD
            // when there is no usable board. Keep only independently read fields.
            Catalog.Topic=="blackflow"&&(input.MovementPanel||input.MovementObscured||
                Scanner.MovementNotice(input.Words,input.Width,input.Height)||MovementTransition(input));
        if(!r.PoolHold)return wallet.Observe(values,now,onMap)||start;
        // Keep hope, health and coins on their own normal confirmation path.
        // Never combine action observations across map changes, gaps or imports.
        string? view=pool?null:NormalView(input);
        if(view==null||view!=wallet.returnView)wallet.Forget("行动力");
        if(view==null&&values.ContainsKey("行动力")){
            values=new(values);values.Remove("行动力");
        }
        bool changed=wallet.Observe(values,now,onMap);
        wallet.returnView=view;
        if(view!=null&&r.Map?.Signature()==view&&r.Floor==input.Floor&&
           wallet.Seen(r,"行动力") is {} current&&values.GetValueOrDefault("行动力")==current&&
           (Manual(r,"行动力") is not {} hand||hand.Split('/')[0]==current)){
            r.PoolHold=false;wallet.returnView=null;return true;
        }
        return start||entered||changed;
    }
}

public sealed partial class Shell {
    WeakReference<FrameworkElement>? resourceEditor;
    void UpdateCounters(){
        lunchSearch.Clear();
        if(!previewHud&&!closed)refreshForestQuote?.Invoke();
        if(previewHud||closed||run.Done||Keyboard.FocusedElement is TextBox||storyEditing||storyTrial!=null)return;
        bool plan=lunchTab is 0 or 1 or 5 && lunchTrial==null;
        bool bag=!(resourceEditor?.TryGetTarget(out var panel)==true&&panel.IsLoaded)&&deskHeld==null&&deskMarket==null;
        if((currentPage==0&&deskRecall==null&&onDesk==null&&deskWindow==null||
            currentPage==LunchIndex&&plan||currentPage==2&&bag||currentPage==HomeIndex)&&!HasTurn(currentPage))Nav(currentPage);
        if(floating&&(mode==""||mode=="地图"&&hudRecall==null&&onHud==null||
            mode=="参谋"&&plan||mode=="藏品"&&hudHeld==null&&hudMarket==null))RefreshHud();
    }
}
