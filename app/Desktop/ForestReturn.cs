using Bento.Strategy;

namespace Tide;

// 只读试算。持有、这一次能交出、交换完成是三件事。选择不写回 Run。
internal static partial class ForestReturn
{
    const string P="rogue_6_relic_";
    internal const string Detector=P+"fight_30",Seal=P+"cargo_12";
    internal const string LostKey=P+"legacy_93";
    internal enum Group { Chase, Immediate, Keep, Check, CappedKey }
    internal sealed record Row(string Id,string Name,Group Kind,string Detail);
    internal sealed record Plan(Row[] Rows,string? Suggestion,string Cue);

    static string Key(Goods g){
        if(g.used||g.Layers is <=0||g.type!="收藏品"||string.IsNullOrWhiteSpace(g.name))return "";
        // 老档只记了全名。显式 ID 若有冲突就不能靠名字越过。
        var items=Catalog.Items.Where(i=>i.type==g.type&&i.name==g.name&&
            i.id.StartsWith(P,StringComparison.Ordinal)&&(string.IsNullOrEmpty(g.id)||i.id==g.id)).Take(2).ToArray();
        return items.Length==1?items[0].id:"";
    }
    // Inventory verification and route advice must agree on the pair.
    // Either an explicit ID or the old full name can reveal a conflict.
    // Inputs here are active collectibles only.
    static bool ConfirmedPartner(Goods[] active,string id,out bool present){
        var name=id==Detector?"探测先锋":"猎印";
        var records=active.Where(g=>g.name==name||g.id==id).Take(2).ToArray();
        present=records.Length!=0;
        return records.Length==1&&Key(records[0])==id&&records[0].Recipients is not {Length:>0}&&
            (id==Detector||!records[0].Layers.HasValue);
    }

    internal static bool Held(IEnumerable<Goods> bag,string id)=>Catalog.Topic=="blackflow"&&bag.Any(g=>Key(g)==id);

    internal static string Pursuit(IEnumerable<Goods> bag,bool spent){
        string text=spent?"行动力已耗尽，先核对当前位置和追猎。":"这条路会耗尽行动力，先查能否改去出口。";
        return text+"只经过出口再折返，仍可能触发追猎。"+ChaseEffects(bag)+ExperienceCaution;
    }
    internal static string AtEnd(Place type,int? left){
        if(type==Place.Shortcut)return "小径可保留行动力。先核对下一区域的结局条件。";
        if(type==Place.Guardian)return "先核对首领战和结局条件，别按险路尽头折算希望。";
        if(type!=Place.Exit)return "先核对出口种类和结局要求。";
        string price=left is >0?$"剩余 {left} 点行动力可等量转成希望，先看上限。":
            left==0?"当前无多余行动力可换希望。":"剩余行动力可等量转成希望，先核数值。";
        string leaving=left switch{
            0=>"行动力已用完。选「离开黑池」会留在本区，可能立刻触发追猎。",
            >0=>"选「离开黑池」会留在本区，继续探索要留够返程行动力。",
            _=>"选「离开黑池」会留在本区。先查行动力，归零时有追猎风险。"
        };
        return leaving+"先用留存券，再选「说服同伴」转区。"+price;
    }
    internal static string LastStep(int? left,bool here){
        if(left==0)return here?"已在尽头，行动力为 0。选「说服同伴」转区，「离开黑池」有追猎风险。":
            "到尽头余 0。避追猎选「说服同伴」，别误点「离开黑池」。";
        return here?"已在尽头。先用留存券，选「说服同伴」才转区换希望。":"尽头可取留存券";
    }

    internal static Row[] Inspect(IEnumerable<Goods> bag)=>InspectAtLevel(bag,null);

    internal static Row[] InspectAtLevel(IEnumerable<Goods> bag,int? level){
        if(Catalog.Topic!="blackflow")return Array.Empty<Row>();
        var raw=bag.Where(g=>!g.used&&g.Layers is not <=0&&g.type=="收藏品").ToArray();
        bool seal=ConfirmedPartner(raw,Seal,out bool sealMentioned);
        bool detector=ConfirmedPartner(raw,Detector,out _);
        var rows=new List<Row>();
        foreach(var set in raw.GroupBy(g=>Key(g))){
            string id=set.Key;
            if(id.Length==0)continue;
            var g=set.First();
            var item=Catalog.Items.First(i=>i.id==id);
            var kind=Group.Keep;
            string detail;
            if(set.Skip(1).Any()||g.Recipients is {Length:>0}||g.Layers.HasValue&&id!=Detector){
                kind=Group.Check;detail="有重复、层数或归属记录。先核对单件和生效对象。";
            }else if((id==Detector&&(!detector||sealMentioned&&!seal))||(id==Seal&&!seal)){
                kind=Group.Check;detail="先核对猎印与探测先锋的名称、归属和层数，暂不按搭配取舍。";
            }else if(id==Detector){
                kind=seal?Group.Keep:Group.Chase;
                detail=seal?"持有猎印时，探测先锋每层给我方 10 点法抗，也让猎犬生命、攻击各 +20%。":
                    "每层让猎犬 proto 的生命、攻击各 +20%。完成追猎还会叠 1 层，下区初始行动力 −1。";
            }else if(id==LostKey){
                // A level cap is not a receipt. Never infer payout from the current wallet.
                if(raw.Count(x=>x.id==LostKey||x.name==item.name)!=1){
                    kind=Group.Check;detail="失落之钥记录有冲突。先核对手里这一件。";
                }else if(level==10){
                    kind=Group.CappedKey;
                    detail="已到 10 级。先查这把钥匙的 50 锭是否到账，再比较交换。交出会失去 30% 战斗经验加成。";
                }else if(level is >=1 and <10){
                    detail="未到 10 级。先留经验 +30% 和到级的 50 锭，未到账不算可用。";
                }else{
                    kind=Group.Check;detail="先核对指挥等级。战斗经验 +30%，到 10 级的 50 锭另看到账。";
                }
            }else if(id==Seal)detail="压低猎犬 proto 的攻击，并按探测先锋层数加我方法抗。";
            else if(id==P+"cargo_13")detail="99 锭到账后仍有事件用途。先核对结局，不当作空壳。";
            else if(id==P+"artifact_5")detail="还可能让你重进本区，先核是否生效。";
            else if(id==P+"cargo_1")detail="增加 4 个零件位。先查超载和下一步移动。";
            else if(id is P+"cargo_7" or P+"cargo_8" or P+"legacy_45" or P+"legacy_46" or P+"legacy_47"
                or P+"legacy_47_a" or P+"legacy_47_b" or P+"legacy_47_c" or P+"legacy_48" or P+"legacy_49" or P+"legacy_50"){
                kind=Group.Immediate;
                detail=item.desc+"。只比较已经结算的一次性收益。";
            }else{
                kind=Group.Check;
                detail=System.Text.RegularExpressions.Regex.Replace(item.desc,@"<[^>]*>","");
            }
            rows.Add(new(id,g.name,kind,detail));
        }
        return rows.OrderBy(x=>x.Kind).ToArray();
    }

    internal static Plan Compare(Row[] rows,ISet<string> visible,bool complete,bool paid)=>
        AfterReceipt(rows,visible,complete,paid,false);

    internal static Plan AfterReceipt(Row[] rows,ISet<string> visible,bool complete,bool paid,bool keyPaid){
        Plan Hold(string cue)=>new(rows,null,cue);
        if(rows.Length==0)return Hold("还没有核实的藏品。先回背包补上实收记录。");
        if(!complete)return Hold("把游戏里的可交清单翻到底。仅勾这一次可选的，再核对搭配。");
        var offers=rows.Where(x=>visible.Contains(x.Id)).ToArray();
        if(offers.Length==0)return Hold("还没勾到可交项，先核对。也可以直接离开。");
        var risk=offers.FirstOrDefault(x=>x.Kind==Group.Chase);
        if(risk!=null)return new(rows,risk.Id,"担心追猎负担，先考虑交出探测先锋。换掉也不会免战，别提前补回行动力。");
        var direct=offers.Where(x=>x.Kind==Group.Immediate).ToArray();
        if(direct.Length>0&&paid){
            string more=direct.Length>1?" 等 "+direct.Length+" 件同档":"";
            bool paired=offers.Any(x=>x.Id==Detector&&x.Kind==Group.Keep)&&rows.Any(x=>x.Id==Seal&&x.Kind==Group.Keep);
            string why=paired?"先保留猎印和探测先锋的法抗搭配，若扛不住猎犬再重评。":"留住持续增益和结局道具，下一件不一定更强。";
            return new(rows,direct.Length==1?direct[0].Id:null,"可考虑交出 "+direct[0].Name+more+"。"+why);
        }
        if(direct.Length>0)return Hold("先确认这些一次性收益已经到账。拿不准就保留，下一件未知。");
        if(offers.Any(x=>x.Id==LostKey&&x.Kind==Group.CappedKey)){
            if(!keyPaid)return Hold("已到 10 级。核对这把失落之钥的 50 锭是否到账，没看清就先留。");
            return new(rows,LostKey,"若不再需要经验加成，可考虑交出失落之钥。下一件未知，换出不会再领 50 锭。");
        }
        return Hold("暂不建议换。核对持续能力、任务和下一战，缺少低代价选项时可离开。");
    }
}
