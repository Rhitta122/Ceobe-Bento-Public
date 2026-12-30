// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using Job=Tide.LunchCoach.Challenge;
using Source=Tide.LunchCoach.Supply;
using Phase=Tide.LunchCoach.Standby;
namespace Tide;

public sealed partial class Shell
{
    Button WaveEntry(Grid host,Meal.Field field,Meal.Slate slate,HopeBudget.Aim aim,bool game,bool draft)
    {
        var open=LunchButton(Meal.Specific(run,field)?"关键波次":"关键波次 · 先选关",()=>{
            if(host.Children.Count!=1||!Meal.Specific(run,field)){
                LunchTurn(game,4);return;
            }
            var prior=host.Children[0];
            void Display(UIElement content){host.Children.Clear();host.Children.Add(content);}
            Display(WavePanel(field,slate,aim,draft,()=>Display(prior)));
        },false,"关键波 · 打开");
        open.HorizontalAlignment=HorizontalAlignment.Left;
        open.ToolTip="选定具体关卡，核对来路、空余阻挡和开技时限。分支待定时先选目标。";
        return open;
    }

    UIElement WavePanel(Meal.Field field,Meal.Slate slate,HopeBudget.Aim aim,bool draft,Action back)
    {
        const string key="关键波 · ";
        var stage=field.Target!;
        string id=stage.id;
        var ticket=draft?lunchKind:Meal.Voucher.Normal;
        var board=Meal.ContactRoster(run,field,slate,aim,ticket,waves:true);
        bool guarded=Meal.WaveProtect(run,field,board);
        bool seal=id=="ro4_b_8";
        var breaks=Meal.Breaks(id);
        int at=0;
        var pick=breaks[0];
        var state=new Meal.WaveInput{Job=pick.Job,Need=pick.Block};
        bool showPaths=false,adjust=false;
        int trace=0;
        string edit="";
        var pad=new TallyPad(this,key);
        var cardPad=new TallyPad(this,key+"牌 ");
        var left=V();var right=V();
        var lsc=Scroll(left);var rsc=Scroll(right);
        void Reset(bool live){
            pick=breaks[at];
            state=new(){Job=pick.Job,Need=pick.Block,Live=live||pick.LotusOnly,LotusOnly=pick.LotusOnly};
            adjust=false;edit="";
        }
        void Draw(){
            left.Children.Clear();right.Children.Clear();
            void Line(Panel panel,string uid,string body,string color,int size=13){
                if(body=="")return;
                var label=WrapText(body,size,color,M(0,2,0,4));
                label.Uid=key+uid;panel.Children.Add(label);
            }
            void Hint(string u,string msg,string color,int size=13)=>Line(left,u,msg,color,size);
            void Read(string u,string msg,string color,int size=13)=>Line(right,u,msg,color,size);
            Button Btn(string code,string caption,bool selected,Action action){
                var b=LunchButton(caption,()=>{pad.Close();cardPad.Close();action();Draw();},selected,key+code);
                b.MinWidth=46;b.Padding=M(9,0,9,0);return b;
            }
            void Group(Panel target,params Button[] controls){
                var box=new WrapPanel();
                foreach(var control in controls)box.Children.Add(control);
                target.Children.Add(box);
            }
            var head=LunchHeading("WAVE    /    关键波次",stage.name);
            left.Children.Add(Pair(head,LunchButton(draft?"返回招募":"返回打法",back,false,key+"返回")));
            if(!Meal.Specific(run,field)){
                Hint("暂停","已换关或目标还未确定，请重新选择。",Amber);
                return;
            }
            Group(left,breaks.Select((step,i)=>Btn("节点"+i,(i+1).ToString("00")+"  "+step.Title,at==i,()=>{
                if(i!=at){at=i;Reset(state.Live);}
            })).ToArray());
            Hint("战术",pick.Advice,Skin.Light,14);
            var routes=Meal.Directions(id).Select(w=>(Route:w,Cue:Meal.PathCue(id,w))).Where(t=>t.Cue!="").ToArray();
            if(routes.Length>0){
                var route=Btn("来路",showPaths?"收起路线":"展开路线  /  "+routes.Length,showPaths,()=>showPaths=!showPaths);
                route.HorizontalAlignment=HorizontalAlignment.Left;left.Children.Add(route);
                if(showPaths){
                    left.Children.Add(WaveSketch.List(stage,routes,trace,i=>{trace=i;Draw();}));
                    Hint("坐标","点敌人切换路线，左下为 A1。按关卡配置显示，随机组、隐藏组与转场另核。",Skin.Dim,12);
                }
            }else Hint("坐标","没有可单列的常规主波路线。按现场选职责，特殊战另核出场规则。",Amber,12);
            if(Catalog.Sui)Hint("出战",GardenStudy.Scope(run,stage),Skin.Second,12);
            if(board.Status!=""){Hint("暂停",board.Status,Amber);return;}
            left.Children.Add(Rule());
            var reset=Btn("重填","换区重填",false,()=>Reset(true));
            if(pick.LotusOnly){
                Hint("莲座","无忧觉 · 本战手牌限定。点右侧姓名确认送达，再核落地费和技能。",Amber);
                Group(left,reset);
            }else Group(left,Btn("战前","战前试排",!state.Live,()=>{if(state.Live)Reset(false);}),
                Btn("实战","本战手牌",state.Live,()=>{if(!state.Live)Reset(true);}),reset);
            var focus=new WrapPanel();
            foreach(Job job in Enum.GetValues<Job>()){
                if(job==Job.Lure&&!Meal.Wood(id))continue;
                focus.Children.Add(Btn(Meal.CheckLabel(job),Meal.CheckLabel(job),state.Job==job,()=>{
                    if(state.Job==job)return;
                    state.Job=job;edit="";
                }));
            }
            left.Children.Add(focus);
            bool hold=state.Job==Job.Block;
            if(hold)Group(left,Enumerable.Range(1,4).Select(x=>Btn("挡"+x,"单人挡 "+x,state.Need==x,()=>state.Need=x)).ToArray());
            var data=new List<(string,int?,int,string,Action<int?>)>{
                ("可用费",state.Cash,3,"待核",v=>state.Cash=v),
                ("空部署位",state.Places,2,"待核",v=>state.Places=v),
                ("可用秒数",state.Lead,3,"待核",v=>state.Lead=v)
            };
            if(hold)data.Add(("需撑秒数",state.Span,3,"待核",v=>state.Span=v));
            left.Children.Add(pad.Fields(data.ToArray()));
            Hint("时限","从现在到要接敌或开技还剩几秒？请扣掉操作与前摇。按游戏秒填，可用时间向下取整，冷却向上取整。",Skin.Second,12);
            if(hold)Hint("余挡","一人单独接住。新落地按空挡估，已有敌人占位请改用「本战手牌」。",Skin.Dim,12);
            Hint("口径",state.Live?"切换目标、节点或换区要重填。只核对本战编队，状态由你确认。":
                "默认首次部署、技能 7 级与每秒 1 点自回。仅核单项门槛，不保证站得住、能覆盖或能击杀。",Skin.Dim,12);
            var result=Meal.PlayWave(id,board,state,!guarded);
            string label=hold?"单人挡 "+state.Need:Meal.CheckLabel(state.Job);
            right.Children.Add(LunchHeading(state.Live?"CHECK    /    现场手填":"PLAN    /    条件试排",
                result.First==null?label+"   ·   待核":label+"   /   "+result.First.Label));
            void Present(string tag,Meal.WavePick r){
                var x=r.Card;
                string team=x.Pool switch{Source.Team=>state.Live?"已核":"编队",Source.Bench=>"替补",_=>"本券"};
                string hope=x.Pool==Source.Voucher?"花 "+x.Price+" 希望，余 "+x.Left+"。":"";
                string who=tag=="首选"?team:tag+" · "+team;
                int start=right.Children.Count;
                Read(tag,who+"    "+r.Line,tag=="首选"?Skin.Accent:Skin.Light,14);
                string budget=state.Cash is int a?(at==2&&id=="ro6_t_7"?"只算人手余 ":"剩 ")+(a-r.Fee)+" 费。":"";
                if(state.Lead.HasValue&&r.Wait>0)budget+="距时限还剩 "+(state.Lead-r.Wait)+" 秒。";
                Read(tag+"余量",hope+budget+r.Caution,Skin.Second,12);
                var line=right.Children[start];right.Children.RemoveAt(start);
                right.Children.Insert(start,PickArt.With(PickArt.Face(x.Name,40,x.Move.Slot),line));
            }
            if(at==2)Read("装置",Meal.VaultMargin(id,state.Cash,result.First?.Fee),Skin.Second,13);
            if(result.First is {} lead)Present("首选",lead);
            else Read("提醒",result.Stop,Amber);
            if(result.Second is {} alt)Present("备选",alt);
            if(result.Near is {} near){
                string why=near.Blocked+(near.Missing==""?"":"  待核"+near.Missing);
                Read("差距",near.Line+"   /   "+why,Amber);
                var hint=right.Children[right.Children.Count-1];right.Children.Remove(hint);
                right.Children.Add(PickArt.With(PickArt.Face(near.Card.Name,38,near.Card.Move.Slot),hint));
            }
            foreach(var message in result.Questions.Take(2))Read("待核"+message,message,Amber,12);
            if(result.First==null&&!state.Live&&!id.Contains("_duel_")&&!id.Contains("_fs_"))
                Read("下张","条件备选    "+Meal.NextPost(state.Job,state.Need),Skin.Second,12);
            if(guarded&&draft)Read("保守","先核沿途生存、编队与分工。暂不为目标关推荐招新人。",Amber,12);
            if(seal)Read("解封","每张牌单填落地后到解封的等待。已解封填 0，未知先空着。",Skin.Second,12);
            if(state.Job==Job.Lure)
                Read("诱导","酒神二技能要先预热并留猫费，圣聆初雪三技能看自身范围。先确认诱导路线可达，再看输出。",Skin.Second,12);
            right.Children.Add(Rule());
            var hand=board.Cards.Where(x=>Meal.WavePost(x,state.Job,Meal.Wood(id))&&
                    (!state.Live||x.Pool==Source.Team&&x.ChangeFrom==0)&&
                    (!guarded||x.Pool!=Source.Voucher)).ToArray();
            var people=hand.DistinctBy(o=>o.Name).ToArray();
            if(people.Length>0){
                Read("手牌",state.Live?"点选本战同技能人手，逐张核状态":"点姓名核实花费与专精，改带只作战前参考",Skin.Second);
                Group(right,people.Select(x=>{
                    var status=state.Read(x);
                    string mark=state.Live?status.State switch{Phase.OnSite=>" · 场",Phase.InHand=>" · 手牌",Phase.Returning=>" · 回",Phase.Out=>" ×",_=>""}:
                        x.Pool==Source.Voucher?" · 券":x.Pool==Source.Bench?" · 备":"";
                    string title=(state.Live?x.Assigned:x.Name)+mark;
                    var keyButton=Btn("看"+x.Name,title,edit==x.Name,()=>edit=edit==x.Name?"":x.Name);
                    keyButton.Content=PickArt.With(PickArt.Face(x.Name,25),new TextBlock{Text=title,VerticalAlignment=VerticalAlignment.Center},6);
                    return keyButton;
                }).ToArray());
            }else Read("无牌",state.Live?"先核对编队与所带技能。战内不改带、不补人。":"这些人里未核到适配者，请先查技能和精英。",Skin.Second);
            if(people.FirstOrDefault(o=>o.Name==edit) is {} current){
                var s=state.Edit(edit);
                bool available=!state.LotusOnly||s.Carried;
                if(state.LotusOnly)
                    Group(right,Btn("送达",s.Carried?"已送达 · 撤回":"确认莲座已送达",s.Carried,()=>state.Carry(edit,!s.Carried)));
                if(state.Live&&available){
                    Group(right,Enum.GetValues<Phase>().Select(mode=>{
                        string caption=mode switch{Phase.Out=>"不计",Phase.OnSite=>"在场",Phase.InHand=>"待放",Phase.Returning=>"冷却",_=>"未核"};
                        return Btn(caption,caption,s.State==mode,()=>{if(s.State!=mode)state.Shift(edit,mode);});
                    }).ToArray());
                }
                if(available&&(!state.Live||s.State is Phase.InHand or Phase.OnSite or Phase.Returning)){
                    bool here=s.State==Phase.OnSite;
                    var values=new List<(string,int?,int,string,Action<int?>)>();
                    if(!here)values.Add(("牌面费用",s.Price,3,!state.Live&&current.FirstDP.HasValue?"估 "+current.FirstDP:"待核",v=>s.Price=v));
                    if(s.State==Phase.Returning)values.Add(("回场秒数",s.Cool,3,"待核",v=>s.Cool=v));
                    if(seal)values.Add(("解封秒数",s.Unseal,3,"待核",v=>s.Unseal=v));
                    if(here&&hold){
                        values.Add(("单人余挡",s.Free,2,"待核",v=>s.Free=v));
                        values.Add(("维持秒数",s.Last,3,"常驻填 0",v=>s.Last=v));
                    }
                    if(here&&(state.Job==Job.Lure||state.Job==Job.Burst)){
                        values.Add(("待开秒数",s.Ready,3,"就绪填 0",v=>s.Ready=v));
                        if(state.Job==Job.Lure&&edit=="酒神")
                            values.Add(("猫冷却",s.Token,3,"就绪填 0",v=>s.Token=v));
                    }
                    if(values.Count>0)right.Children.Add(cardPad.Fields(values.ToArray()));
                    if(here&&hold)Read("挡数","填当前空出的挡数，含已生效技能。临时加挡填还剩几秒，结束会掉挡。",Skin.Second,12);
                    if(!here&&hand.Any(o=>o.Name==edit&&Meal.WaveMaster(o))&&state.Job is Job.Burst or Job.Lure or Job.Block)
                        Group(right,Btn("专三",s.Master?"按专三试算":"改按专三",s.Master,()=>s.Master=!s.Master));
                    if(current.Note!=""&&!here)Read("牌注",current.Note,Skin.Second,12);
                }
            }
            if(!state.Live&&board.Actual&&board.Room<=0&&board.Team.Length>0&&board.Cards.Any(x=>x.Pool!=Source.Team)){
                var tools=new WrapPanel();
                tools.Children.Add(Btn("替换",state.Replace==""?"试换一人":"换下"+state.Replace,adjust,()=>adjust=!adjust));
                if(board.Room<0)tools.Children.Add(Btn("空席","确认空席",state.Room,()=>{state.Room=!state.Room;state.Replace="";adjust=false;}));
                right.Children.Add(tools);
                if(adjust)Group(right,board.Team.Select(n=>Btn("换"+n,n,state.Replace==n,()=>{state.Replace=state.Replace==n?"":n;state.Room=false;})).ToArray());
            }
            foreach(string q in result.Questions.Skip(2).Concat(board.Notes))Read("说明"+q,q,Skin.Dim,12);
            Read("边界","每次只比一个岗位。临时借调、冲突分工和未定资源另核。换波重算，试算不会改动本局。",Skin.Dim,12);
        }
        pad.Repaint=()=>{cardPad.Close();Draw();};
        cardPad.Repaint=()=>{pad.Close();Draw();};
        Draw();
        return LunchBlock(lsc,rsc,52);
    }
}
