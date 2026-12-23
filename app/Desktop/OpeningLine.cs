// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
using Meal=Tide.LunchCoach;
namespace Tide;

internal static partial class LunchCoach
{
    // Opening costs refer only to ordinary first deployments. A player can
    // inspect the static trade even if the two seats never coexist in a hand.
    internal sealed record Anchor(string Name,int Block,int Cost);
    internal sealed record GateLine(Anchor[] Members,int? Fee)
    {
        internal bool Pending {get;init;}
        internal string Names=>string.Join(" + ",Members.Select(a=>a.Name));
        internal string Describe(string prefix,int? money,int? places,bool manual)
        {
            if(Pending)return prefix+"   有人会改价，先填提示待核的牌价";
            if(Fee is not int total)return prefix+"   暂无可核实的常规人选";
            string note=manual?"手填":"估算";
            string dp=money is int n?(n<total?"差 "+(total-n)+" 费":"余 "+(n-total)+" 费"):"费用待核";
            string pos=places is int x?(x<Members.Length?"差 "+(Members.Length-x)+" 位":"余 "+(x-Members.Length)+" 位"):"部署位待核";
            return prefix+"   "+Names+"   "+note+" "+total+" 费   /   "+dp+" · "+pos;
        }
    }
    internal sealed record GatePair(string Label,GateLine Before,GateLine After)
    {
        internal bool Review=>!After.Pending&&Before.Fee is int prior&&(After.Fee==null||After.Fee>prior);
        internal string Change=>Before.Fee is int v?Label+" "+v+" → "+(After.Fee?.ToString()??"待补"):Label+" 待核";
    }
    internal static Anchor? OpeningCard(string name,int grade,int skill)
    {
        if(!People.Value.TryGetValue(name,out var p)||!BG.Actors.TryGetValue(name,out var actor)||
           !p.ground||actor.stars==1||grade<0||grade>=p.block.Length||grade>=p.cost.Length||
           p.branch is "librator" or "skywalker" or "bearer" or "merchant"||
           name=="卡夫卡"||skill<0||skill>p.skills.Length)return null;
        var move=skill>0?p.skills[skill-1]:null;
        if(move==null&&p.skills.Length>0||move!=null&&(move.phase>grade||move.flags.Contains("CannotBlock")||
            move.key is "skchr_ines_3" or "skchr_yato2_3"))return null;
        int block=p.block[grade]-(move?.key=="skchr_hpsts_2"?1:0);
        return block>0?new(name,Math.Min(2,block),p.cost[grade]):null;
    }

    internal sealed record Opening(Anchor[] Before,Anchor[] After)
    {
        static readonly string[] Labels={"首人挡一","单人挡二","分守两路"};
        internal EntryCosts Sheet {get;init;}=EntryCosts.Empty;
        internal EntryPrice Quote(Anchor a)=>Sheet.At(a.Name,a.Cost);
        internal bool Touched=>Before.Concat(After).Any(a=>Quote(a).Changed);
        internal string Basis=>Touched?"首放试算":"基础费";
        internal bool Accepts(Anchor a,int index)=>index!=1||a.Block+Quote(a).ExtraBlock>=2;
        internal GatePair[] Compare(IReadOnlyDictionary<string,int>? prices=null)
        {
            GateLine Best(Anchor[] pool,int index){
                int count=index==2?2:1;
                var eligible=pool.DistinctBy(a=>BG.Identity(a.Name)).Where(a=>Accepts(a,index)).ToArray();
                if(eligible.Length<count)return new(Array.Empty<Anchor>(),null);
                var options=new List<Anchor>();
                foreach(var a in eligible){
                    int? fee=prices!=null&&prices.TryGetValue(a.Name,out int n)&&n is >=0 and <=999?n:Quote(a).First;
                    if(fee==null)return new(Array.Empty<Anchor>(),null){Pending=true};
                    options.Add(a with{Cost=fee.Value});
                }
                var best=options.OrderBy(a=>a.Cost).ThenBy(a=>a.Name,StringComparer.Ordinal).Take(count).ToArray();
                return new(best,best.Sum(a=>a.Cost));
            }
            return Labels.Select((label,i)=>new GatePair(label,Best(Before,i),Best(After,i))).ToArray();
        }
    }

    internal static Anchor[] Anchors(Run r,IReadOnlyDictionary<string,string> names,
        IEnumerable<KeyValuePair<string,Ability>> skills)
    {
        return skills.Select(t=>{
            string n=names[t.Key];
            return BattleAllowed(r,n)&&!LockRisk(r,n,false)?OpeningCard(n,BG.Rank(r,n),t.Value.Slot):null;
        }).OfType<Anchor>().ToArray();
    }
    internal static Opening SwapOpening(Anchor[] current,string outgoing,string incoming,int grade,int skill)
    {
        var after=current.Where(a=>BG.Identity(a.Name)!=BG.Identity(outgoing)).ToList();
        if(OpeningCard(incoming,grade,skill) is {} added)after.Add(added);
        return new(current,after.ToArray());
    }
}

public sealed partial class Shell
{
    // Scratch values are destroyed with this particular row/offer. No default
    // turns an unknown DP balance into zero or deploys a not-yet-hired actor.
    UIElement OpeningPanel(Meal.Opening opening,string id)
    {
        string key=id+"开局 · ";
        var view=V();var pad=new TallyPad(this,key);
        int? cash=null,places=null;
        var cards=opening.Before.Concat(opening.After).DistinctBy(q=>q.Name)
            .OrderBy(q=>q.Cost).ThenBy(q=>q.Name,StringComparer.Ordinal).ToArray();
        var prices=new Dictionary<string,int>(StringComparer.Ordinal);
        var original=opening.Compare();
        int index=Array.FindIndex(original,t=>t.Review);
        if(index<0)index=Array.FindIndex(original,t=>t.Before.Fee!=null||t.After.Fee!=null);
        if(index<0&&cards.Length>0)index=0;
        bool expanded=false;
        void Line(string uid,string text,string color){
            var message=WrapText(text,13,color,M(0,4,0,2));message.Uid=key+uid;view.Children.Add(message);
        }
        void Draw(){
            view.Children.Clear();
            if(index<0){Line("提示","开局暂无可核实的常规阻挡人选。先看地块、召唤和手牌。",Amber);return;}
            var sheet=opening.Compare(prices);var line=sheet[index];
            var alerts=sheet.Where(t=>t.Review).Select(t=>t.Change).ToArray();
            if(alerts.Length>0)Line("风险","先核开局   /   "+(prices.Count==0?opening.Basis:"含手填")+"   "+string.Join("    ",alerts),Amber);
            else if(sheet.Any(q=>q.Before.Pending||q.After.Pending))Line("风险","牌价会变，展开核实首波能否接住。",Amber);
            view.Children.Add(LunchButton(expanded?"收起开局试算":"对照开局费用",()=>{
                pad.Close();expanded=!expanded;cash=places=null;prices.Clear();Draw();
            },expanded,key+"展开"));
            if(!expanded)return;
            var filters=new WrapPanel();
            for(int j=0;j<sheet.Length;j++){
                int chosen=j;
                filters.Children.Add(LunchButton(sheet[j].Label,()=>{pad.Close();index=chosen;Draw();},
                    j==index,key+sheet[j].Label));
            }
            view.Children.Add(filters);
            bool complete=cards.Where(a=>opening.Accepts(a,index)).All(a=>prices.ContainsKey(a.Name));
            Line("原阵",line.Before.Describe("原阵",cash,places,complete),Skin.Second);
            Line("换后",line.After.Describe("换后",cash,places,complete),line.Review?Amber:Skin.Light);
            Line("说明",complete?"当前分工按手填费比较。同一人两边同价，请核对是否仍适用。":
                opening.Touched?"空白只计已核实的固定修正。填写最终牌价，已含的增减费不重算。":"空白按基础费算。比较同一时点，另看地块、潜能、藏品和生存。",Skin.Second);
            foreach(var card in cards.Where(a=>opening.Accepts(a,index))){
                var offer=opening.Quote(card);
                if(!offer.Changed)continue;
                string effect=prices.TryGetValue(card.Name,out int actual)?"实价 "+actual+" 费":offer.Text;
                if(offer.ExtraBlock>0)effect+=" · 摘花多挡一人";
                Line("估价 "+card.Name,card.Name+"   "+effect,offer.First==null&&!prices.ContainsKey(card.Name)?Amber:Skin.Second);
            }
            if(opening.Sheet.StartNote() is {Length:>0} cue)Line("开场",cue,Skin.Light);
            var fields=new List<(string,int?,int,string,Action<int?>)>{
                ("开场可用费",cash,3,"待核",x=>cash=x),
                ("剩余部署位",places,2,"待核",x=>places=x)
            };
            foreach(var card in cards.Where(a=>opening.Accepts(a,index))){
                string n=card.Name;
                var preview=opening.Quote(card);
                string hint=preview.First is not int charge?"待核":preview.Changed?"估 "+charge:"基础 "+card.Cost;
                fields.Add((n,prices.TryGetValue(n,out int cost)?cost:null,3,hint,x=>{
                    if(x.HasValue)prices[n]=x.Value;else prices.Remove(n);
                }));
            }
            view.Children.Add(pad.Fields(fields.ToArray()));
            Line("限制","按预排技能保守筛选。技能会改变阻挡、持续扣费、一星与召唤物另核。只比较普通阻挡，不预支回费。",Skin.Dim);
        }
        pad.Repaint=Draw;Draw();return view;
    }
}
