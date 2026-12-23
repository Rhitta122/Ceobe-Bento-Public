// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using BG=Tide.BossGuide;
namespace Tide;

internal static partial class LunchCoach
{
    internal sealed record Pursuit(string Stage,string Label,Matchup Match,CounterLine.Report Line,
        HashSet<string> Excluded,bool Certain,bool Comparing,bool GuardRoad,string State,string[] Variants)
    {
        internal Role Gap=>Line.Gap;
        internal bool CanGuide=>Comparing&&State==""&&!GuardRoad;
    }

    // The advice is recomputed from this run. A map preview is not a receipt
    // for an ending token, a terminal node, a deployment or a successful battle.
    internal static Pursuit? Pursue(Run r,Field v)
    {
        if(r.Done||ChainLocked(r)||VerifyFirst(r))return null;
        var prefs=Read(r);
        var exact=v.Target;
        if(prefs.Target!=""&&exact?.id!=prefs.Target)exact=Catalog.Stages.FirstOrDefault(p=>p.id==prefs.Target);
        string key=exact?.id??"";
        var book=CounterBook(key,r.Difficulty);
        bool manual=prefs.Target!=""||r.BossGoal.StartsWith("ro",StringComparison.Ordinal);
        bool site=r.Stage!=null&&r.StageId==key;
        // Never let the goal behind a manual ordinary-stage selection overrule it.
        if(prefs.Target!=""&&book==null)return null;
        bool direct=book!=null&&(manual||site);
        bool compare=book!=null&&v.Target?.id==key;
        string label=exact?.name??"";
        string[] variants=Array.Empty<string>();
        if(!direct){
            var pending=Next(r).FirstOrDefault();
            if(pending==null)return null;
            var branches=pending.Options.Where(s=>CounterBook(s.id,r.Difficulty)!=null).ToArray();
            if(branches.Length==0)return null;
            if(pending.Preview!=null&&CounterBook(pending.Preview.id,r.Difficulty)==null)return null;
            key=pending.Preview?.id??"";
            exact=pending.Preview;
            compare=v.Target?.id==exact?.id;
            if(Catalog.Sami&&pending.Id==3){
                label="三结局";book=new("先备共通位","先备续航与爆发。确认哨兵后再分两路对空，园丁按地面分线。",Role.Heal,Role.Burst);
            }
            else if(exact!=null){
                label=exact.name;book=CounterBook(key,r.Difficulty);
                if(book==null)return null;
                if(branches.Length>1){
                    // Test each role count separately. An unobserved alternate
                    // cannot demand its own exclusive counter from the voucher.
                    var all=branches.Select(s=>CounterBook(s.id,r.Difficulty)!).ToArray();
                    var common=book.Posts.Where((p,i)=>all.All(m=>m.Posts.Count(x=>x==p)>=book.Posts.Take(i+1).Count(x=>x==p))).ToArray();
                    if(common.Length==0)return null;
                    string why=(Catalog.Sui&&pending.Id==5?"止变与定乾坤按实见分支再分配。":"确认变体再补专用位。");
                    book=new("先备共通位",why+"目标关可手选，换关后重新核对。",common);
                }else direct=true;
            }else return null;
            if(!direct)variants=branches.Select(x=>x.id).ToArray();
        }
        if(book==null)return null;
        if(r.Stage!=null&&r.StageId!=key)compare=false;
        // A future restriction is not retroactively applied to the trip.
        // Do not count unverified, dispatched or one-battle recruits as permanent.
        var possible=Ready(r,exact,v.TeamOnly).Select(BG.Identity).ToHashSet();
        var exclude=v.Active.Where(n=>!possible.Contains(BG.Identity(n))||BG.Rank(r,n)<0||OneBattle(r,n))
                            .Select(BG.Identity).ToHashSet();
        var cover=CounterLine.Assign(book.Posts,v.Plan.Skills,exclude);
        bool critical=v.Risk>=2||!v.Plan.Skills.Values.Any(a=>a.Coverage(Role.Heal)==2)||
            !v.Plan.Skills.Values.Any(a=>a.Coverage(Role.Block)==2);
        string check=v.Active.Length==0?"先录入本局能用的人。":
            v.Unknown.Length+v.Unverified>0?"先核对姓名和精英阶段。":
            v.Plan.Limited?"编队只做了有限搜索，先核实可用位置。":
            v.Fit.Capacity>0&&v.Fit.Capacity<book.Posts.Length?"编队位不足，先比较换人或分时接替。":
            exclude.Count>0?"已排除应急或不适用人手，先复核后续名单。":
            !compare?"这是后续目标。当前券照眼前这战比较。":
            v.TeamOnly?"只看当前编队，切回本局干员再比较招募。":"";
        return new(key,label,book,cover,exclude,direct,compare,critical,check,variants);
    }

    internal static string TicketFor(Role role)=>role switch{
        Role.Air=>"狙击 / 术师",Role.Heal or Role.Element=>"医疗",Role.Guard or Role.Block=>"重装",
        Role.Relief=>"特种 / 先锋",Role.Reveal=>"先锋 / 近卫",Role.Income=>"先锋",Role.Area=>"术师 / 近卫",
        Role.Reach=>"狙击 / 术师",Role.Burst=>"近卫 / 术师",Role.Arts=>"术师",_=>"核对职业"
    };
    internal static string CounterHint(Run r,Field f,Pursuit p)
    {
        if(p.State!="")return p.State;
        if(p.GuardRoad)return "先保沿途接线和治疗，别为决战透支。";
        if(Lure(r,f,p) is {} lure&&(p.Gap==Role.None||lure.Search))return lure.Advice;
        if(p.Gap==Role.None)return "这些位置已有分工，先留希望。另核强度、费用和开技时机。";
        if(SwapFirst(r,f,p) is {Length:>0} free)return free;
        bool Direct(string n)=>BG.Actors.TryGetValue(n,out var who)&&BG.Top(who)>=2&&BG.Rank(r,n)==1&&
            !p.Excluded.Contains(BG.Identity(n))&&Pinned(r,f.Target,n)==0&&
            !Member(n,1).Options.Any(a=>a.Coverage(p.Gap)==2);
        foreach(var n in f.Active.Where(Direct)){
            var skill=Member(n,2).Options.FirstOrDefault(a=>a.Coverage(p.Gap)==2);
            if(skill==null||p.Line.Hands.Contains(BG.Identity(n)))continue;
            if(p.Gap==Role.Reveal)return "留意"+BG.Actors[n].job+"券 · "+n+"进阶精二后靠天赋反隐，核实范围和原分工。";
            return "先看"+BG.Actors[n].job+"券 · "+n+"精二可核"+Title(p.Gap)+"（"+Skill(n,skill.Slot)+"）。进阶另看标价和原分工。";
        }
        return "优先核对"+TicketFor(p.Gap)+"券，按本券实价和已留希望比较。";
    }
    internal static string CounterLineup(Field f,Pursuit p)
    {
        var bits=p.Match.Posts.Select((post,i)=>{
            string who=p.Line.Hands[i];
            return Title(post)+"  "+(who==""?"待补":HorizonName(f,who));
        });
        return string.Join("   ·   ",bits);
    }
    // Compare the same positions after changing one already-owned skill, with
    // its field restrictions. Do not ascribe a free reassignment to a new bid.
    internal static string SwapFirst(Run r,Field f,Pursuit p)
    {
        if(!p.CanGuide||p.Gap==Role.None)return "";
        var table=f.Plan.Skills.ToDictionary(x=>x.Key,x=>x.Value);
        foreach(var n in f.Active){
            string id=BG.Identity(n);
            if(!table.TryGetValue(id,out var original)||p.Excluded.Contains(id))continue;
            foreach(var option in Equipped(r,f.Target,n,BG.Rank(r,n)).Options){
                if(option.Slot==0||option.Slot==original.Slot)continue;
                if(f.Fit.Needs.Any(d=>d.Coverage(option)<d.Coverage(original)&&
                   table.Where(x=>x.Key!=id).Count(x=>d.Coverage(x.Value)==2)<d.Count))continue;
                table[id]=option;
                var other=CounterLine.Assign(p.Match.Posts,table,p.Excluded);
                table[id]=original;
                if(other.Filled>p.Line.Filled&&other.Keeps(p.Line))
                    return "先试"+n+"换"+Skill(n,option.Slot)+"，"+Transfer(f,p.Line,other,id,n)+"。不花希望。";
            }
        }
        return "";
    }
    // Name the actual assignee for each change. A physical attacker who
    // frees a caster for arts damage is not an arts damage source.
    static string Transfer(Field f,CounterLine.Report prior,CounterLine.Report after,string id,string name)
    {
        var posts=after.Posts;
        var changes=Enumerable.Range(0,posts.Length)
            .Where(i=>after.Hands[i]!=""&&(after.Hands[i]==id||after.Hands[i]!=prior.Hands[i]))
            .OrderByDescending(i=>after.Hands[i]==id)
            .Select(i=>{
                string n=after.Hands[i]==id?name:HorizonName(f,after.Hands[i]);
                string side=posts.Take(i).Contains(posts[i])?"第二路":"";
                return n+"接"+side+Title(posts[i]);
            });
        return string.Join("，",changes);
    }
    internal sealed record OptionProof(CounterLine.Report Cover,Role NewPost,string Line,bool Clean,string Change);
    internal static OptionProof? CounterUse(Run r,Field f,Pursuit p,Quote q)
    {
        if(!p.Comparing||p.Gap==Role.None||q.Verb=="应急"||q.Proposed is not {Limited:false} after||
           q.Result.Slot is not >0||!q.Fits||!q.Result.Bid.Eligible||!q.Result.Bid.CanField||
           !after.Skills.TryGetValue(q.Result.Bid.Member.Id,out var skill)||OneBattle(r,q.Name))return null;
        var cover=CounterLine.Assign(p.Match.Posts,after.Skills,p.Excluded);
        var post=cover.Added(p.Line);
        if(post==Role.None||cover.Filled<=p.Line.Filled||!cover.Keeps(p.Line))return null;
        int hand=Array.IndexOf(cover.Hands,q.Result.Bid.Member.Id);
        if(hand<0)return null;
        var without=after.Skills.ToDictionary(a=>a.Key,a=>a.Value);
        without.Remove(q.Result.Bid.Member.Id);
        if(q.Own&&f.Plan.Skills.TryGetValue(q.Result.Bid.Member.Id,out var prior))without[q.Result.Bid.Member.Id]=prior;
        if(CounterLine.Assign(p.Match.Posts,without,p.Excluded).Filled>=cover.Filled)return null;
        bool safe=p.CanGuide&&q.Quoted&&q.Spend&&q.Result.Left>=Math.Clamp(Read(r).ReserveHope,0,999)
             &&q.Impact?.Effect?.LostSurvival!=true&&!q.Result.Limited&&q.Result.Loses.Length==0&&
             CounterLine.Protects(f.Plan,after);
        string change=Transfer(f,p.Line,cover,q.Result.Bid.Member.Id,q.Name);
        string line=p.Label+" · "+Skill(q.Name,skill.Slot)+"。"+change+"，分工 "+p.Line.Filled+" → "+cover.Filled+
            " / "+p.Match.Posts.Length+(safe?"。":"。仅试算，先核预算和原分工。");
        return new(cover,post,line,safe,change);
    }

    internal static Quote[] CounterOrder(Run r,Field f,Quote[] order,Voucher type,bool incomplete)
    {
        if(type==Voucher.Emergency||order.Length==0||f.Prep is not {Comparing:true} p||p.Gap==Role.None)return order;
        for(int i=0;i<order.Length;i++)
            if(CounterUse(r,f,p,order[i]) is {} why)order[i]=order[i] with{Counter=why};
        var first=order[0];
        // Use a true tie only. A paid counter cannot buy its way past recovery,
        // fielding rules, assigned roles, a better relic fit or hope held back.
        if(first.Mechanism!=""||!p.CanGuide||incomplete||SwapFirst(r,f,p)!=""||!first.Spend||!first.Quoted||first.Result.Limited||
           first.Result.Loses.Length>0||first.Impact?.Effect?.LostSurvival==true||first.Proposed is not {Limited:false} basePlan||
           order.Any(x=>!x.Quoted&&x.Spend))return order;
        var existing=CounterLine.Assign(p.Match.Posts,basePlan.Skills,p.Excluded);
        var next=order.Skip(1).Where(q=>q.Counter is {Clean:true} h&&h.Cover.Score>existing.Score
             &&h.Cover.Keeps(existing)&&q.Result.Utility==first.Result.Utility&&q.Result.Gain==first.Result.Gain&&q.Price<=first.Price&&
             q.Result.Bid.Tie>=first.Result.Bid.Tie&&q.Proposed is {} pick&&CounterLine.Protects(basePlan,pick)&&
             (q.Impact?.Change??0)>=(first.Impact?.Change??0)).OrderByDescending(q=>q.Counter!.Cover.Score).FirstOrDefault();
        if(next==null)return order;
        return new[]{next with{TieNote="原补位收益相同，能多分出独立人手。"}}.Concat(order.Where(x=>!ReferenceEquals(x,next))).ToArray();
    }
}
