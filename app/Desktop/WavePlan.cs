// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
namespace Tide;

internal static partial class LunchCoach
{
    internal enum Standby { Unread,InHand,Returning,OnSite,Out }
    internal sealed class WaveCard
    {
        internal Standby State;
        internal int? Price,Cool,Ready,Free,Last,Unseal,Token;
        internal bool Master,Carried;
    }
    internal sealed class WaveInput
    {
        internal Challenge Job;
        internal int Need=1;
        internal int? Cash,Places,Lead,Span;
        internal bool Live,Room,LotusOnly;
        internal string Replace="";
        readonly Dictionary<string,WaveCard> reads=new();
        internal WaveCard Read(CheckIn x)=>reads.TryGetValue(x.Name,out var status)?status:new();
        internal WaveCard Edit(string name)=>reads.TryGetValue(name,out var status)?status:reads[name]=new();
        internal void Shift(string name,Standby to)=>reads[name]=new(){State=to,Carried=LotusOnly&&reads.GetValueOrDefault(name)?.Carried==true};
        internal void Carry(string name,bool yes)=>reads[name]=new(){Carried=yes};
        internal bool Valid=>Enum.IsDefined(Job)&&Need is >=1 and <=4&&
            Cash is not (<0 or >999)&&Places is not (<0 or >99)&&Lead is not (<0 or >999)&&Span is not (<0 or >999)&&
            (!Live||Replace.Length==0&&!Room);
    }

    internal sealed record WavePick(CheckIn Card,int Fee,int Wait,int? Span,int? Free,bool Powered,
        string Explain,string Caution,string Missing,string Blocked)
    {
        internal bool Clear=>Missing==""&&Blocked=="";
        internal string Label=>Card.Assigned+(Card.ChangeFrom>0?"（改带）":"");
        internal string Line=>Label+"  ·  "+Fee+" 费   /   "+Explain;
    }
    internal sealed record WaveVerdict(WavePick? First,WavePick? Second,WavePick? Near,string Stop,
                                       string[] Questions,int Tried);
    internal static MoveInfo? WaveSkill(CheckIn x)=>People.Value.TryGetValue(x.Name,out var p)&&
        x.Move.Slot>0&&x.Move.Slot<=p.skills.Length?p.skills[x.Move.Slot-1]:null;
    internal static bool WaveMaster(CheckIn x)=>x.Grade>=2&&WaveSkill(x)?.m3 is {total:>0};
    internal static bool WavePost(CheckIn x,Challenge post,bool wood)
    {
        var move=WaveSkill(x);
        return post switch{
            Challenge.Block=>x.Stable>0,
            // The summoner and her deployable are different damage sources.
            // Only the operator is counted here. This doesn't grant a post to a token.
            Challenge.Air=>x.For(WatchPost.Air)==0||x.Name=="电弧"&&
                move?.key is ("skchr_radian_1" or "skchr_radian_2" or "skchr_radian_3"),
            Challenge.Heal=>x.For(WatchPost.Heal)==0,
            Challenge.Reveal=>x.For(WatchPost.Reveal)==0,
            Challenge.Burst=>x.Move.Coverage(Role.Burst)==2||move?.key is "skchr_ebnhlz_3" or "skchr_hsgma2_3",
            Challenge.Lure=>wood&&(move?.key=="skchr_phatm2_2"&&x.Grade>=1||move?.key=="skchr_sbell2_3"&&x.Grade>=2),
            _=>false
        };
    }

    internal static bool WaveProtect(Run r,Field field,WatchBoard board)
    {
        if(!board.Actual||field.Target is not {} s||!Specific(r,field)||
            s.id.Contains("_duel_",StringComparison.Ordinal)||s.id.Contains("_fs_",StringComparison.Ordinal)||
            field.Prep is {CanGuide:false}||field.Plan.Limited||field.Unverified>0||field.Unknown.Length>0)return true;
        var crew=Diagnose(r,s,true);
        return crew.Prep is {GuardRoad:true}||crew.Unknown.Length>0||crew.Unverified>0||crew.Plan.Limited||
            crew.Risk>=2||!crew.Plan.Skills.Values.Any(a=>a.Coverage(Role.Heal)==2)||
            !crew.Plan.Skills.Values.Any(a=>a.Coverage(Role.Block)==2);
    }
    internal static string NextPost(Challenge job,int min)=>job switch{
        Challenge.Block when min>=4=>"先核重装券里的余、黍、年或蛇屠箱二技能。若缺站场时间，留远程多段输出，别靠两人凑挡。",
        Challenge.Block=>"重装券先核单人余挡。来不及等费用，就挑更早能站住的先锋，再补治疗。",
        Challenge.Air=>"狙击券先找费用够、普攻能覆盖这一路的人。火力来不及时，提前留高台。",
        Challenge.Heal=>"医疗券先核治疗距离、伤害类型和落地费。确认关键人能被治疗。",
        Challenge.Reveal=>"先锋券看精二伊内丝，近卫券看精二银灰。未到精二，先核能否阻挡显形。",
        Challenge.Lure=>"辅助券先核精一酒神二技能。已有可用的圣聆初雪三技能时，先比较落点，不急着再花希望。",
        _=>"先找在场能接下一轮的人。还没解决起手或治疗时，不要为了后场爆发把希望花完。"
    };

    // One post for one window. The choice neither buys an operator nor changes a skill pin.
    // All offsets are player-supplied game seconds, never wall clock or route waiting time.
    internal static WaveVerdict PlayWave(string stage,WatchBoard deck,WaveInput entry,bool canSpend=true)
    {
        WaveVerdict Stop(string why)=>new(null,null,null,why,Array.Empty<string>(),0);
        if(entry.LotusOnly&&(!entry.Live||stage!="ro4_b_7"))return Stop("无忧觉只用本战已送达的手牌。");
        if(!entry.Valid)return Stop("请核对时限、费用和岗位。");
        if(deck.Status.Length>0)return Stop(deck.Status);
        if((stage.Contains("_duel_",StringComparison.Ordinal)||stage.Contains("_fs_",StringComparison.Ordinal))&&!entry.Live)
            return Stop("限定出场。先核实专属规则和名单，可用本战手牌逐人复核。");
        if(entry.Live&&!deck.Actual)return Stop("先确认本战编队，再核实当前手牌。");
        if(entry.Replace!=""&&(!deck.Actual||!deck.Team.Contains(entry.Replace)))return Stop("换下的人不在当前编队。");
        bool wood=Wood(stage),seal=stage=="ro4_b_8";
        var all=new List<WavePick>();
        var questions=new List<string>();
        void Flag(string q){if(q!=""&&!questions.Contains(q))questions.Add(q);}
        bool block=entry.Job==Challenge.Block;
        int tried=0;
        foreach(var x in deck.Cards){
            if(!WavePost(x,entry.Job,wood))continue;
            if(entry.Live&&(x.Pool!=Supply.Team||x.ChangeFrom!=0)||!canSpend&&x.Pool==Supply.Voucher)continue;
            var seen=entry.Read(x);
            if(entry.LotusOnly&&!seen.Carried)continue;
            if(seen.State==Standby.Out)continue;
            if(entry.Live&&seen.State==Standby.Unread)continue;
            if(!Enum.IsDefined(seen.State)||!entry.Live&&seen.State!=Standby.Unread||
               new[]{seen.Price,seen.Cool,seen.Ready,seen.Last,seen.Free,seen.Unseal,seen.Token}.Any(a=>a is <0 or >999)||
               seen.Free>12||seen.Master&&x.Grade<2)return Stop("本张牌的条件有变，请重填。");
            if(x.Pool!=Supply.Team){
                if(entry.Replace.Length>0){
                    var loss=deck.Swap(x,entry.Replace);
                    if(loss!=""){Flag(loss);continue;}
                }
                else if(deck.Room==0||deck.Room<0&&!entry.Room){Flag("先留出编队位或试换一人。");continue;}
            }else if(x.Name==entry.Replace)continue;
            bool field=seen.State==Standby.OnSite,returning=seen.State==Standby.Returning;
            bool less=x.ChangeFrom!=0;
            var skill=WaveSkill(x);
            var key=skill?.key??"";
            var power=seen.Master&&WaveMaster(x)?skill?.m3:skill?.l7;
            bool bait=entry.Job==Challenge.Lure&&key=="skchr_phatm2_2";
            int? ask=field?0:seen.Price??(entry.Live?null:x.FirstDP);
            int? cool=returning?seen.Cool:0;
            int? release=seal?seen.Unseal:0;
            int? spare=block?field?seen.Free:x.Stable:null;
            var gaps=new List<string>();
            if(ask==null)gaps.Add("牌价");
            if(cool==null)gaps.Add("回场");
            if(release==null)gaps.Add("解封");
            if(block&&spare==null)gaps.Add("余挡");
            if(block&&field&&seen.Last==null)gaps.Add("维持");
            if(bait&&field&&seen.Token==null)gaps.Add("猫冷却");
            if(gaps.Count>0){Flag(x.Name+"待核"+string.Join("、",gaps)+"。");continue;}
            int deadline=entry.Lead??0;
            int bill=ask.GetValueOrDefault()+(bait?5:0);
            int arrive=cool.GetValueOrDefault()+release.GetValueOrDefault();
            int wait=arrive;
            string notes="",reason="";
            void Note(string t){if(t!="")notes+=t;}
            var fail=new List<string>();
            var missing=new List<string>();
            if(entry.Cash is int money){
                if(bill>money)fail.Add("差 "+(bill-money)+" 费");
            }else if(bill>0)missing.Add("可用费");
            if(!field){
                if(entry.Places==null)missing.Add("部署位");
                else if(entry.Places<1)fail.Add("没有部署位");
            }
            if(!deck.Actual)missing.Add("本战名单");
            if(less)Note("战前从 "+x.ChangeFrom+" 技切换，再核原分工。");
            int? span=field&&block&&seen.Last>0?seen.Last:null;
            int delta=block&&!field&&spare<entry.Need?Math.Max(0,BlockDelta(key)):0;
            bool timed=delta>0&&spare+delta>=entry.Need;
            bool powered=timed||entry.Job is Challenge.Burst or Challenge.Lure;
            if(powered){
                int warm;
                if(field){
                    if(!seen.Ready.HasValue){Flag(x.Name+"待核可开技前还要几秒。");continue;}
                    warm=seen.Ready.Value;
                }else{
                    if(x.Grade<1){Flag(x.Name+"还未精一，不能按七级首动算。");continue;}
                    if(power is not {type:"INCREASE_WITH_TIME",total:>0}||
                       TriggerFor(key)!=(bait?Activation.Automatic:Activation.Manual)||
                       !People.Value.TryGetValue(x.Name,out var who)||who.branch=="duelist"||
                       timed&&power.seconds<=0){
                        Flag(x.Assigned+"要另核回技条件或持续时间。");continue;
                    }
                    warm=Math.Max(0,power.total-power.init);
                }
                // For a deployed caster the token cools concurrently. A fresh
                // cast does not inherit a previous token's ready state.
                wait=arrive+(bait&&field?Math.Max(warm,seen.Token.GetValueOrDefault()):warm);
                reason=(returning?"回场 "+cool+" + ":"")+(seal?"解封 "+release+" + ":"")+
                    (field?"待开 "+warm+" 秒":(seen.Master&&WaveMaster(x)?"专三预热 ":"7 级预热 ")+warm+" 秒");
                if(bait){
                    if(field)reason+="，猫还差 "+seen.Token+" 秒";
                    Note("含猫 5 费，另核近战格、部署限制和可达路径。最多拉 4 个，先到会收猫。落猫起另计 25 秒。");
                    if(returning){missing.Add("本体回场后的猫状态");}
                }else if(entry.Job==Challenge.Lure)Note("确认技能范围和身边通路，开技即拉，别把木裂引向蓝门。");
                if(key=="skchr_ebnhlz_3")Note("只打精英或领袖。");
                if(key=="skchr_mlynar_3")Note("只算开技，不含特性蓄满。");
                if(timed){
                    span=(int)Math.Floor(power!.seconds);
                    spare+=delta;
                    Note("按接敌时开技，技能结束会少 "+delta+" 挡。");
                    if(key=="skchr_yu_2")Note("开技还会拉其他敌人，先查占位。");
                    if(key=="skchr_gvial2_3")Note("收招后还有延迟伤害。");
                }
            }
            if(!powered&&arrive>0)reason=(returning?"回场 "+cool+" 秒":"")+(seal?" 解封 "+release+" 秒":"");
            string when=reason==""?(field?"当前在场":"落地可用"):reason+((returning||seal||bait&&field)?"，最早 "+wait+" 秒":"");
            if(block){
                if(spare<entry.Need)fail.Add("单人少 "+(entry.Need-spare)+" 挡");
                when+=" · 空 "+spare+" 挡";
                if(span.HasValue){
                    when+=field?"，还撑 "+span+" 秒":"，持续 "+span+" 秒";
                    if(entry.Span is not >0)missing.Add("需撑秒数");
                    else if(!field&&span<entry.Span)fail.Add("覆盖少 "+(entry.Span-span)+" 秒");
                    else if(field&&entry.Lead!=null&&span<deadline+entry.Span)fail.Add("接敌后少 "+(deadline+entry.Span-span)+" 秒");
                }
            }
            if(entry.Lead==null&&(wait>0||field&&span!=null||entry.Live))missing.Add("可用秒数");
            else if(entry.Lead.HasValue&&wait>deadline)fail.Add("晚 "+(wait-deadline)+" 秒");
            if(x.Pool==Supply.Team&&entry.Live&&entry.Job==Challenge.Heal)Note("复核目标可被治疗以及射程。 ");
            if(field&&entry.Job==Challenge.Air)Note("按当前仍能普攻对空试算。");
            if(entry.Job==Challenge.Air&&x.Name=="电弧")
                Note(key=="skchr_radian_2"?"只算电弧本体普攻，二技能赛柯的子弹打不到空中目标。":"只算电弧本体普攻。召唤物的落点、费用和目标另核。");
            if(seal)Note("保守按解封后计时。");
            if(x.Note!=""&&!powered)Note(x.Note);
            if(x.Pool!=Supply.Team&&entry.Replace!="")Note("先换下"+entry.Replace+"，核对原位。");
            all.Add(new(x,bill,wait,span,spare,powered,when,notes,string.Join("、",missing),string.Join("、",fail)));tried++;
        }
        var ready=all.Where(p=>p.Clear)
            .OrderBy(p=>p.Card.Pool).ThenBy(p=>p.Card.Price)
            .ThenBy(p=>p.Card.ChangeFrom>0).ThenBy(p=>p.Span!=null).ThenBy(p=>p.Fee)
            .ThenBy(p=>p.Wait).ThenBy(p=>p.Card.Rank)
            .DistinctBy(p=>p.Card.Id).ToArray();
        var near=all.Where(p=>!p.Clear&&ready.All(q=>q.Card.Id!=p.Card.Id))
            .OrderBy(p=>p.Card.Pool).ThenBy(p=>p.Blocked=="")
            .ThenBy(p=>p.Blocked.Count(c=>c=='、')).ThenBy(p=>p.Fee).ThenBy(p=>p.Wait).FirstOrDefault();
        string stop=ready.Length>0?"":
            near?.Blocked==""?"补齐条件再比较。":entry.Live&&tried==0?"点手牌核对状态，只看已确认的本战编队。":
            block?"还没有单人能按时接线的证据。先清杂，换技能或提早削血。":
            entry.Job==Challenge.Lure?"先核酒神二技能或圣聆初雪三技能，也可以改看减伤后的爆发。":
            "没有已核实的方案。先查技能、费用和可用人手。";
        return new(ready.FirstOrDefault(),ready.Skip(1).FirstOrDefault(),near,stop,questions.ToArray(),tried);
    }
}
