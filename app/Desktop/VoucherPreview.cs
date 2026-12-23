// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using BG=Tide.BossGuide;
namespace Tide;

public sealed partial class Shell
{
    // This comparison only lives as long as the current rendered ticket.
    // The only place to record an actual recipient remains the bag.
    Action<int>? checkGiftRecipientNow,checkGiftRecipientLater;
    UIElement? NextRecruitView(Meal.VoucherCheck check,Meal.Slate slate,Meal.Quote? target,bool last)
    {
        if(check.Capacity){
            int n=GardenStash.Current(run).Length;
            int? slots=GardenStash.Slots(run);
            string space=slots==null?"请读当前留存上限":n>=slots?"已满，不能替换":"还可存 "+(slots-n)+" 张";
            string msg="临渊符  ·  "+space+"。藏品多给 1 格，按画面总上限记一次。";
            if(lunchKind==Meal.Voucher.Candle)msg+="已出示按实价，不重算优惠。";
            var row=WrapText(msg,13,Skin.Second,M(0,0,0,6));row.Uid="本券 · 留存上限";return row;
        }
        if(check.Next.Length==0)return null;
        if(check.Single is not {} gift||slate.Skipped.Length>0||lunchKind==Meal.Voucher.Emergency){
            string terms=string.Join("、",check.Next.Select(n=>n.Row.Name).Distinct());
            string why=lunchKind==Meal.Voucher.Emergency?"应急雇佣单独看，未确认触发。":
                slate.Skipped.Length!=0?"券面有冲突，先核姓名、动作和价格。":
                "归属、件数或顺序未核，不能直接算到下一人。";
            var warning=WrapText(terms+"  /  "+why+"去藏品页核对实际归属。",13,Amber,M(0,0,0,7));
            warning.Uid="本券 · 归属待核";return warning;
        }
        var section=V();
        var item=gift.Row;int code=item.Grant;
        var options=slate.Options;
        bool detail=false;
        int current=target==null?0:Math.Max(0,Array.IndexOf(options,target));
        Meal.GiftRecipient? later=null;
        var laterList=new Lazy<Meal.GiftRecipient[]>(()=>BG.Actors.Values.Where(a=>!a.loan)
            .OrderByDescending(a=>a.stars).ThenBy(a=>a.job,StringComparer.CurrentCulture).ThenBy(a=>a.name,StringComparer.CurrentCulture)
            .Select(a=>Meal.LaterGift(run,a.name)).OfType<Meal.GiftRecipient>().ToArray());
        TextBlock Line(string key,string message,string tone,int size=13){
            var a=WrapText(message,size,tone,M(0,0,0,4));a.Uid="本券 · "+key;return a;
        }
        void Paint(){
            section.Children.Clear();
            var itemName=T(item.Name,15,Skin.Accent,true);
            var toggle=LunchButton(detail?"收起试算":"试算人选",()=>{detail=!detail;Paint();},detail,"本券 · 试算人选");
            section.Children.Add(Pair(Left(itemName,T("若仍待触发",12,Skin.Second,false,M(8,0,0,0))),toggle));
            section.Children.Add(Line("藏品效果",Meal.GiftEffect(code),code is 10 or 12 or 13?Amber:Skin.Light));
            section.Children.Add(Line("先后","下次招募或进阶都可能接手，0 希望也算。点选和留券不算获得。",Skin.Light));
            if(!detail)return;
            var q=options[current];
            var who=Meal.PresentGift(q);
            var line=new WrapPanel();
            void Here(int i){if((uint)i<(uint)options.Length){current=i;Paint();}}
            void Later(int i){if(i<0||i>laterList.Value.Length)return;later=i==0?null:laterList.Value[i-1];Paint();}
            if(testing&&example){checkGiftRecipientNow=Here;checkGiftRecipientLater=Later;}
            var now=Pick("本券 · "+q.Name,options.Select(x=>x.Verb+" · "+x.Name),Here,155);
            now.Margin=M(0,0,5,4);
            line.Children.Add(Named(now,"本券 · 接手人"));
            if(!last){
                var alt=Pick(later==null?"换个后手看":("后手 · "+later.Name),laterList.Value.Select(x=>x.Verb+" · "+x.Name).Prepend("只看本券"),Later,159);
                alt.Margin=M(0,0,0,4);
                line.Children.Add(Named(alt,"本券 · 后手人"));
            }
            section.Children.Add(line);
            section.Children.Add(Line("取舍",q.Verb+" "+who.Name+"    "+q.Pay+"。"+Meal.GateGift(q,who,run,last),Skin.Light));
            StackPanel Show(Meal.GiftRecipient p,string key){
                var info=V();
                if(!p.Clear)return info;
                string top=p.Name+"   /   "+Meal.Phase(p.Grade);
                if(code is not (10 or 13)){
                    string hint=code switch{
                        9=>"持续出手受益，靠固定间隔的效果要另算。",
                        11=>"先留落地费用和站位，反复部署不重复领。",
                        12=>"攻击力和攻速分开看，别按攻击加成估总伤。",
                        _=>"核对部署位置，谁在范围内才看谁。"
                    };
                    info.Children.Add(Line(key,top+"   ·   "+hint,Skin.Second));return info;
                }
                var skills=Meal.GiftSkills(p);
                info.Children.Add(Line(key,top+(code==13?"   ·   单件基础技力":"   ·   请核对关键技能"),Skin.Accent));
                if(skills.Length==0)info.Children.Add(Line(key+"缺项","当前阶段没有已核对的主动技能数据。",Skin.Dim,12));
                foreach(var s in skills){
                    string how=code==13?s.Release+"    "+s.Pay:s.Release switch{
                        "被动"=>"被动，不推断禁用结果","触发待核"=>"先核技能类型",_=>"不能开"
                    };
                    string label=s.Slot+"  "+s.Name+"   ·   "+how;
                    if(code==13&&s.Warning!="")label+="\n"+s.Warning;
                    info.Children.Add(Line(key+s.Slot,label,Skin.Light,12));
                }
                return info;
            }
            var present=Show(who,"眼前");
            if(last||later==null||later.Name==who.Name){
                section.Children.Add(present);
                if(!last&&later!=null)section.Children.Add(Line("同人","同一人只比较一次，不能重复领。",Skin.Second));
            }else{
                var future=Show(later,"以后");
                var both=new Grid{Uid="本券 · 对照",Margin=M(0,4,0,0)};
                both.ColumnDefinitions.Add(new ColumnDefinition());
                var second=new ColumnDefinition();
                both.ColumnDefinitions.Add(second);
                both.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                both.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                both.Children.Add(present);both.Children.Add(future);
                void LayoutCards(bool wide){
                    second.Width=wide?new GridLength(1,GridUnitType.Star):new GridLength(0);
                    Grid.SetColumn(future,wide?1:0);Grid.SetRow(future,wide?0:1);
                    present.Margin=wide?M(0,0,8,0):M(0,0,0,4);
                    future.Margin=wide?M(8,0,0,0):M(0);
                }
                LayoutCards(false);
                both.SizeChanged+=(_,e)=>{if(e.WidthChanged)LayoutCards(e.NewSize.Width>=552&&who.Clear);};
                section.Children.Add(both);
                section.Children.Add(Line("后手条件","后手按"+later.Verb+"试算。要让"+later.Name+"接手，期间不能招募或进阶，还需遇券且希望足够。",Skin.Second,12));
            }
            string fine=code==13?"技力取整，未算其他折扣。专三只作已练成对照，不代表启动秒数。":"只试算一个人，不叠第二件。";
            section.Children.Add(Line("记录",fine+"核对入队和归属后，到「藏品」记录。",Skin.Dim,12));
        }
        Paint();
        var card=Boxed(section,Skin.Tile,0,10,M(0,0,0,8));
        card.BorderBrush=C(Skin.Accent);card.BorderThickness=M(3,0,0,0);return card;
    }
}
