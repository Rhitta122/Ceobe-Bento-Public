// SPDX-License-Identifier: AGPL-3.0-only
using Bento.Strategy;
using Meal=Tide.LunchCoach;
using Post=Tide.LunchCoach.WatchPost;
using Source=Tide.LunchCoach.Supply;
using Phase=Tide.LunchCoach.Arrival;
namespace Tide;

public sealed partial class Shell
{
    // No state leaves the open ticket. Any edit, refresh or theme change discards this hand.
    UIElement ContactPanel(Meal.Field field,Meal.Slate slate,HopeBudget.Aim aim,Action back)
    {
        const string key="接敌 · ";
        var board=Meal.ContactRoster(run,field,slate,aim,lunchKind);
        var state=new Meal.WatchInputs();
        var here=run.Team.Count>0?Meal.Diagnose(run,field.Target,true):field;
        var prep=here.Prep is {Comparing:true,Certain:true} actual&&actual.Stage==field.Target?.id?actual:null;
        string boss="";
        if(prep!=null){
            var action=prep.CanGuide?Meal.CoreAdvice(run,here,prep):"";
            boss=prep.Label+"   /   "+prep.Match.Tactic;
            if(action==""&&(Meal.Wood(prep.Stage)||!prep.CanGuide))action=Meal.CounterHint(run,here,prep);
            if(action!="")boss+=" "+action;
        }
        var list=V();
        var pad=new TallyPad(this,key);
        bool hand=false,replace=false;string edit="";
        var pricePad=new TallyPad(this,key+"实价 ");
        void Draw(){
            list.Children.Clear();
            void TextLine(string uid,string body,string color,int size=13){
                if(body.Length==0)return;
                var line=WrapText(body,size,color,M(0,2,0,3));line.Uid=key+uid;list.Children.Add(line);
            }
            Button Ctrl(string id,string text,bool on,Action action)=>LunchButton(text,()=>{
                pad.Close();pricePad.Close();action();Draw();
            },on,key+id);
            var head=Pair(T("首波补位",17,Skin.Light,true),LunchButton("返回比较",back,false,key+"返回"));
            list.Children.Add(head);
            if(board.Status.Length>0){TextLine("暂停",board.Status,Amber);return;}
            var see=board.Solve(state);
            string seat=board.Room<0?"上限待核":board.Room==0?"已满":"可加 "+board.Room+" 人";
            string label=board.Actual?"编队 "+run.Team.Count+" · 本战名单 "+board.Team.Length:
                "未录编队 · 用已招试排";
            TextLine("来源",label+"   /   "+seat+"   ·   两处各站一人，同格兼顾看原榜",Skin.Second,12);
            void Posts(bool early){
                var line=new WrapPanel();string mark=early?"先":"再";
                line.Children.Add(T(mark,13,early?Skin.Accent:Skin.Second,true,M(0,6,8,0)));
                foreach(Post post in Enum.GetValues<Post>()){
                    var caption=Meal.WatchName(post);
                    var pick=Ctrl(mark+caption,caption,(early?state.First:state.Second)==post,()=>{
                        if(early)state.First=post;else state.Second=post;
                    });
                    pick.MinWidth=42;pick.Padding=M(7,0);line.Children.Add(pick);
                }
                list.Children.Add(line);
            }
            Posts(true);Posts(false);
            var inputs=new List<(string,int?,int,string,Action<int?>)>{
                ("首张可用费",state.Initial,3,"待核",v=>state.Initial=v),
                ("两人总预算",state.Total,3,"待核",v=>state.Total=v),
                ("剩余部署位",state.Slots,2,"待核",v=>state.Slots=v)
            };
            bool burst=state.First==Post.Burst||state.Second==Post.Burst;
            if(burst)inputs.Add(("可蓄力秒数",state.Lead,3,"待核",v=>state.Lead=v));
            list.Children.Add(pad.Fields(inputs.ToArray()));
            TextLine("预算口径","总预算含第一张。等开场字幕消失再核牌价，别预支回费。",Skin.Dim,12);
            if(burst)TextLine("首动","填落地到需开技间的秒数。只看七级手动、自回首动，每秒 1 点。另核前摇和锁技。",Skin.Second,12);
            list.Children.Add(Rule());
            var best=see.Lead;
            string prefix=best==null?"":see.Preview?"条件试排   /   ":see.Estimate?"估算   /   ":"本次试算   /   ";
            TextLine("结论",prefix+see.Check,best==null?Amber:Skin.Accent,15);
            string Describe(Meal.JointMove row){
                string entry=row.Join==null?"":(state.Replace.Length>0?"换下"+state.Replace+"，":"")+
                    (row.Join.Pool==Source.Bench?"启用替补":row.Join.Price==0?"不花希望":"花 "+row.Join.Price+" 希望，余 "+row.Join.Left)+"。";
                string cost=state.Prices.ContainsKey(row.One.Name)&&state.Prices.ContainsKey(row.Two.Name)?"手填":"估算";
                string ready=row.Wait>0?" · 首动至少 "+row.Wait+" 秒":"";
                return entry+row.Pair+"   /   "+cost+row.Budget+ready;
            }
            if(best!=null){
                TextLine("排法",Describe(best),Skin.Light,14);
                string balance=(state.Initial is int a?"首张后余 "+(a-best.First)+" 费。":"")+
                    (state.Total is int b?"两人后余 "+(b-best.Total)+" 费。":"");
                if(best.Join!=null&&state.Replace.Length>0)balance+="换人前核对投入、站位和后续战斗。";
                TextLine("余量",balance,Skin.Second);
                if(see.Alternate is {} alt)TextLine("备选","备选   "+Describe(alt),Skin.Second);
                foreach(var card in new[]{best.One,best.Two}){
                    if(card.Note.Length>0)TextLine("提示"+card.Name,card.Name+"   "+card.Note,Skin.Second,12);
                }
            }
            if(see.Blocked is {} other)TextLine("门槛",other.Pair+"   /   "+other.Budget+"，"+other.Why(state)+"。",Amber);
            if(boss!="")TextLine("首领",boss,Skin.Second,12);
            if(see.Issues.FirstOrDefault() is {} why)TextLine("核对",why,Amber,12);
            var buttons=new WrapPanel();
            buttons.Children.Add(Ctrl("手牌",hand?"收起手牌":"核手牌与冷却",hand,()=>hand=!hand));
            if(board.Room<0)
                buttons.Children.Add(Ctrl("有空","还有一席",state.Spare,()=>{state.Spare=!state.Spare;state.Replace="";replace=false;}));
            if(board.Actual&&board.Room<=0&&board.Team.Length>0)
                buttons.Children.Add(Ctrl("调整",state.Replace!=""?"换下"+state.Replace:"试换一人",replace,()=>replace=!replace));
            buttons.Children.Add(Ctrl("重填","重填",false,()=>{state=new();replace=hand=false;edit="";}));
            list.Children.Add(buttons);
            if(replace){
                var people=new WrapPanel();people.Children.Add(Ctrl("保留","原编队",state.Replace=="",()=>state.Replace=""));
                foreach(string n in board.Team)
                    people.Children.Add(Ctrl("换下"+n,n,state.Replace==n,()=>{state.Replace=n;state.Spare=false;}));
                list.Children.Add(people);
            }
            if(hand){
                TextLine("牌价说明","换区或费用变化时点「重填」。点牌价填实际部署费，冷却能赶上时选「后手」再填价，赶不上选「不计」。",Skin.Light,12);
                foreach(var card in board.Cards.DistinctBy(c=>c.Name)){
                    string name=card.Name;
                    string group=card.Pool switch{Source.Team=>board.Actual?"编队":"已招",Source.Bench=>"替补",_=>"本券"};
                    var stage=state.At(card);var buttons2=new WrapPanel();
                    void PhaseKey(string label,Phase step){
                        var button=Ctrl(name+label,label,stage==step,()=>{
                            if(state.At(card)!=step){state.Prices.Remove(name);edit=name;}
                            state.When[name]=step;
                        });
                        button.Padding=M(6,0);button.MinWidth=45;buttons2.Children.Add(button);
                    }
                    PhaseKey("首放",Phase.First);PhaseKey("后手",Phase.Later);PhaseKey("不计",Phase.Unavailable);
                    string tip=stage==Phase.First?card.Basis:stage==Phase.Later?"确认在第二手前转好":"本次忽略";
                    TextLine("底价"+name,group+"   /   "+name+"   ·   "+tip,Skin.Second,12);
                    if(stage!=Phase.Unavailable){
                        var price=Ctrl("改价"+name,state.Prices.TryGetValue(name,out int v)?v+" 费":
                            stage==Phase.Later||card.FirstDP==null?"填牌价":"估 "+card.FirstDP+" 费",edit==name,()=>edit=edit==name?"":name);
                        price.MinWidth=72;buttons2.Children.Insert(0,price);
                    }
                    list.Children.Add(buttons2);
                    if(stage!=Phase.Unavailable&&edit==name){
                        list.Children.Add(pricePad.Fields((name,state.Prices.TryGetValue(name,out int v2)?v2:null,3,"填实价",
                            (int? x)=>{if(x.HasValue)state.Prices[name]=x.Value;else state.Prices.Remove(name);})));
                    }
                }
                foreach(var why2 in see.Issues.Skip(1))TextLine("明细"+why2,why2,Skin.Second,12);
            }
            if(!hand&&see.Issues.Length>1)
                TextLine("待核数","还有 "+(see.Issues.Length-1)+" 条提醒，展开「核手牌与冷却」查看。",Skin.Second,12);
            string tipTheme=Meal.Theme switch{
                6=>"行动力与部署费分开看。先核融雪和留存券，临时人手本战后重读。",
                5=>"以当前画内外名单为准。通宝看实际生效，不按背包重减费。",
                4=>"构想和灵感另核，多场地换区后重排费用与再部署。",
                _=>"先核改写后的路线。纵移扣抗干扰，密文板只持有未改写时不算生效。"};
            TextLine("主题",tipTheme,Skin.Second,12);
            TextLine("限制","先用编队，再看替补和实价新人，最多试换一人。低费不保证能扛住，另核站位、技能和治疗。临招与进阶看原榜。试算不改记录。",Skin.Dim,12);
        }
        pad.Repaint=Draw;pricePad.Repaint=Draw;Draw();return list;
    }
}
