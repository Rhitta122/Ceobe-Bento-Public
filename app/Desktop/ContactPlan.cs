// SPDX-License-Identifier: AGPL-3.0-only
// A local counterfactual, scoped to this hand and two distinct deployment posts.
using Bento.Strategy;
namespace Tide;

internal static partial class LunchCoach
{
    internal enum WatchPost { Front, Hold, Air, Heal, Reveal, Burst }
    internal enum Supply { Team, Bench, Voucher }
    internal enum Arrival { First, Later, Unavailable }
    internal static string WatchName(WatchPost job)=>job switch{
        WatchPost.Front=>"挡一", WatchPost.Hold=>"挡二", WatchPost.Air=>"对空",
        WatchPost.Heal=>"治疗", WatchPost.Reveal=>"反隐", WatchPost.Burst=>"爆发", _=>"待核"};
    internal sealed record CheckIn(string Name,string Id,Supply Pool,int Price,int? Left,
        int? FirstDP,string Basis,Ability Move,int Block,int? Charge,string Note,int Rank)
    {
        // Block is capped for the original two-person opening. Keep the full
        // stable capacity independent of any timed skill for the lane check.
        internal int Grade {get;init;}=-1;
        internal int Stable {get;init;}
        internal int ChangeFrom {get;init;}
        internal int? For(WatchPost job)=>job switch{
            WatchPost.Front when Block>=1=>0,
            WatchPost.Hold when Block>=2=>0,
            WatchPost.Air when Move.Coverage(Role.Air)==2=>0,
            WatchPost.Heal when Move.Coverage(Role.Heal)==2=>0,
            WatchPost.Reveal when Move.Coverage(Role.Reveal)==2=>0,
            WatchPost.Burst when Move.Coverage(Role.Burst)==2=>Charge,
            _=>null
        };
        internal string Assigned=>Name+(Move.Slot>0?" "+Move.Slot+"技":"");
    }
    // Cumulative spend ceilings are measured when the respective cards can be played.
    // No DP income, refunds, cooldowns or cross-wave stays are inferred from elapsed video time.
    internal sealed class WatchInputs
    {
        internal WatchPost First=WatchPost.Front,Second=WatchPost.Air;
        internal int? Initial,Total,Slots,Lead;
        internal readonly Dictionary<string,int> Prices=new();
        internal readonly Dictionary<string,Arrival> When=new();
        internal string Replace="";
        internal bool Spare;
        internal Arrival At(CheckIn x)=>When.GetValueOrDefault(x.Name);
        internal int? DP(CheckIn x)=>Prices.TryGetValue(x.Name,out var amount)?amount:
            At(x)!=Arrival.First?null:x.FirstDP;
        internal string? Invalid()
        {
            if(!Enum.IsDefined(First)||!Enum.IsDefined(Second)||Initial is <0 or >999||
               Total is <0 or >999||Slots is <0 or >99||Lead is <0 or >999||
               Prices.Values.Any(n=>n is <0 or >999)||When.Values.Any(a=>!Enum.IsDefined(a)))
                return "请核对输入范围。";
            if(Initial>Total)return "合计预算要包含第一张。不要只填第一次落地后的余费。";
            if(Slots is <2)return "要同时留两个人，至少要有两个普通部署位。请改为分次部署或先腾位置。";
            return null;
        }
    }
    internal sealed record JointMove(CheckIn One,CheckIn Two,int First,int Total,int Wait,int Missing,int Seconds)
    {
        internal CheckIn? Join=>One.Pool!=Supply.Team?One:Two.Pool!=Supply.Team?Two:null;
        internal string Who=>Join?.Name??"";
        internal bool Fits=>Missing==0&&Seconds==0;
        internal string Pair=>One.Assigned+" → "+Two.Assigned;
        internal string Budget=>"首张 "+First+" 费，合计 "+Total+" 费";
        internal string Why(WatchInputs w)
        {
            var shortfalls=new List<string>();
            if(w.Initial is int first&&First>first)shortfalls.Add("首张差 "+(First-first)+" 费");
            if(w.Total is int total&&Total>total)shortfalls.Add("合计差 "+(Total-total)+" 费");
            if(Seconds>0)shortfalls.Add("首动差 "+Seconds+" 秒");
            return string.Join("，",shortfalls);
        }
    }
    internal sealed record WatchRead(JointMove? Lead,JointMove? Alternate,JointMove? Blocked,
        string Check,string[] Issues,bool Estimate,bool Preview)
    {
        internal static WatchRead Stop(string msg)=>new(null,null,null,msg,Array.Empty<string>(),false,true);
    }
    internal sealed record WatchBoard(CheckIn[] Cards,string[] Notes,string Status,bool Actual,
        int Room,string[] Team,Func<CheckIn,string,string> Swap)
    {
        // Work on known first deployments only. A later-ready card must have its own
        // new quote. A replacement and its outgoing member cannot both take a post.
        internal WatchRead Solve(WatchInputs input)
        {
            if(input.Invalid() is string error)return WatchRead.Stop(error);
            if(Status.Length>0)return WatchRead.Stop(Status);
            bool full=Room==0;
            bool hasSlot=Room>0||Room<0&&input.Spare;
            bool picked=input.Replace.Length>0;
            if(picked&&!Team.Contains(input.Replace))return WatchRead.Stop("换下的人已不在这次编队，请重新核对。");
            var options=new List<JointMove>();
            var issues=new List<string>();
            var seen=new Dictionary<CheckIn,string>();
            var seenFee=new HashSet<string>();
            void Flag(string s){if(s.Length>0&&!issues.Contains(s))issues.Add(s);}
            foreach(var x in Cards.Where(x=>x.For(input.First)!=null&&input.At(x)==Arrival.First))
            foreach(var y in Cards.Where(y=>y.For(input.Second)!=null&&input.At(y)!=Arrival.Unavailable))
            {
                if(x.Id==y.Id||x.Pool!=Supply.Team&&y.Pool!=Supply.Team)continue;
                var add=x.Pool!=Supply.Team?x:y.Pool!=Supply.Team?y:null;
                if(add!=null){
                    if(picked){
                        if(x.Name==input.Replace||y.Name==input.Replace)continue;
                        if(!seen.TryGetValue(add,out var stop))seen[add]=stop=Swap(add,input.Replace);
                        if(stop.Length>0){Flag(stop);continue;}
                    }else if(!hasSlot){
                        Flag(full?"满编，先选可替换的人。":"编队上限待核。确认另有一席或点选换下谁。");
                        continue;
                    }
                }
                int? a=input.DP(x),b=input.DP(y);
                if(a==null||b==null){
                    if(a==null)seenFee.Add(x.Name);
                    if(b==null)seenFee.Add(y.Name);
                    continue;
                }
                int wait=Math.Max(x.For(input.First)!.Value,y.For(input.Second)!.Value);
                if(wait>0&&input.Lead==null){Flag("先填从落地到需要开技的可用秒数。");continue;}
                int total=a.Value+b.Value;
                int miss=Math.Max(Math.Max(0,a.Value-(input.Initial??a.Value)),total-(input.Total??total));
                options.Add(new(x,y,a.Value,total,wait,miss,Math.Max(0,wait-(input.Lead??0))));
            }
            if(seenFee.Count>0)Flag(string.Join("、",seenFee.Take(4))+"需核实当前牌价。");
            if(options.Count==0&&issues.Count==0){
                bool first=Cards.Any(c=>input.At(c)==Arrival.First&&c.For(input.First)!=null);
                bool later=Cards.Any(c=>input.At(c)!=Arrival.Unavailable&&c.For(input.Second)!=null);
                Flag(!first&&!later?"两项都要补。核对本战能用的人、技能和实价。":
                    !first?"首手缺"+WatchName(input.First)+"。先看本战可用的人。":
                    !later?"第二手缺"+WatchName(input.Second)+"。检查下一张券或备选技能。":
                    "两处需要不同的人，这次只能加一名。请调整编队再比。");
            }
            // Spending hope is the last resort. Do not replace an active pair with a
            // redundant off-team unit or recommend a purchase solely because of a relic.
            var ranked=options.Where(p=>p.Fits).OrderBy(p=>p.Join?.Pool??Supply.Team)
                .ThenBy(p=>p.Join?.Price??0).ThenBy(p=>p.Wait).ThenBy(p=>p.Total)
                .ThenBy(p=>p.First).ThenBy(p=>p.Join?.Rank??0).ThenBy(p=>p.Pair,StringComparer.Ordinal).ToArray();
            var lead=ranked.FirstOrDefault();
            var alt=ranked.FirstOrDefault(p=>lead!=null&&(lead.Join!=null?p.Who!=lead.Who:
                p.Join==null&&(p.One.Id!=lead.One.Id||p.Two.Id!=lead.Two.Id)));
            var blocked=options.Where(p=>!p.Fits&&(lead==null||p.Who!=lead.Who))
                .OrderBy(p=>p.Join?.Pool??Supply.Team).ThenBy(p=>p.Join?.Price??0)
                .ThenBy(p=>p.Missing).ThenBy(p=>p.Seconds).ThenBy(p=>p.Total).FirstOrDefault();
            bool open=input.Initial==null||input.Total==null||input.Slots==null;
            bool estimated=lead!=null&&(!input.Prices.ContainsKey(lead.One.Name)||!input.Prices.ContainsKey(lead.Two.Name));
            string summary=lead==null?(blocked!=null?"暂时接不上两处":
                "还缺一手，或条件没核清"):lead.Join switch{
                    null=>Actual?"先用编队，保留希望":"已招中可试排，先核编队",
                    {Pool:Supply.Bench}=>lead.Who+"可补位，不必为此新招",
                    _=>"这两个位置优先看 "+lead.Who
                };
            if(lead?.Join?.Pool==Supply.Voucher&&(seenFee.Count>0||Notes.Any(x=>x.Contains("待核")||x.Contains("实价"))))
                summary="仅看可核人选："+lead.Who+"，另有条件待核";
            return new(lead,alt,blocked,summary,issues.Concat(Notes).Distinct().ToArray(),estimated,open||!Actual);
        }
    }
}
