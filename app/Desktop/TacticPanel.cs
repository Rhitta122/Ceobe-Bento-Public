using static Tide.V2;
using BG=Tide.BossGuide;
using KB=Tide.TacticLibrary;
using Tactic=Tide.TacticLibrary.Entry;
namespace Tide;

public sealed partial class Shell {
    int tacStage,tacMove,tacMode,tacReturn=-1;
    string tacText="",tacSelected="";
    readonly Dictionary<string,string> tacticDrafts=new();
    void ClearTactics(){
        tacStage=tacMove=tacMode=0;tacText=tacSelected="";tacReturn=-1;tacticDrafts.Clear();
    }
    void ShowTactic(bool game,Tactic e,int back){
        tacStage=Array.IndexOf(KB.Stages,e.stage);tacMove=tacMode=0;
        tacText=e.actor;tacSelected=e.Id;tacReturn=back;OpenCoach(game,5);
    }
    UIElement TacticPanel(bool game,BG.Plan? plan){
        Tactic[] entries=KB.All;
        if(entries.Length==0)return CoachStrip(V(CoachLabel("战术资料暂不可用",Amber,15),
            WrapText("请检查 data/sami 中的战术资料及同版复盘文件。其他打法与券面仍可使用。",13,Ink,M(0,5))));
        HashSet<string> marked=entries.Where(e=>db.Setting(KB.StarKey(e))=="1").Select(e=>e.Id).ToHashSet();
        Dictionary<string,string> notes=entries.ToDictionary(e=>e.Id,e=>db.Setting(KB.NoteKey(e)));
        HashSet<string> available=KB.ForTeam(plan,run).Select(e=>e.Id).ToHashSet();
        TacticAddons additions=TacticAddons.Load(db);
        var search=Input(tacText,"搜索干员、别名、动作、实战细节或个人笔记");
        search.Name="TacticFind";search.MaxLength=60;
        StackPanel results=V();ScrollViewer list=Scroll(results);
        StackPanel card=V();ScrollViewer body=Scroll(card);
        TextBlock count=T("",12,Sub,true,M(2,1,0,6));
        var left=Area(count,list);left.Width=game?229:241;left.Margin=M(0,0,12,0);
        void Reset(){
            tacStage=tacMove=tacMode=0;tacText=tacSelected="";OpenCoach(game,5);
        }
        void Filter(int stage,int action,int mode){
            tacStage=stage;tacMove=action;tacMode=mode;tacSelected="";OpenCoach(game,5);
        }
        var filters=new WrapPanel();
        filters.Children.Add(MarginOf(Pick(KB.Stages[tacStage],KB.Stages,i=>Filter(i,tacMove,tacMode),119),M(0,1,5,2)));
        filters.Children.Add(MarginOf(Pick(KB.Actions[tacMove],KB.Actions,i=>Filter(tacStage,i,tacMode),112),M(0,1,5,2)));
        filters.Children.Add(MarginOf(Pick(KB.Modes[tacMode],KB.Modes,i=>Filter(tacStage,tacMove,i),116),M(0,1,5,2)));
        filters.Children.Add(Pill("重置",Reset,false,true,32,8));
        if(!game&&!example)filters.Children.Add(Pill("导入速读",ImportTacticBriefs,false,true,32,7));
        if(tacReturn>=0)filters.Children.Add(Pill(tacReturn==2?"回到券面":tacReturn==6?"回到权重":"回到打法",()=>{
            int to=tacReturn;tacReturn=-1;OpenCoach(game,to);
        },true,true,32,8));
        var top=Pair(StyleKit.Left(T("搜索",13,Sub,true,M(0,9,7,0)),search),MarginOf(filters,M(10,0,0,0)));
        void Detail(Tactic e){
            card.Children.Clear();body.ScrollToTop();
            bool star=marked.Contains(e.Id);
            var src=AnnualStudy.Parts.Single(p=>p.cid==e.cid);
            var title=CoachLabel(e.actor+"   /   "+e.Action,Mint,18);
            var fav=Pill(star?"已收藏":"收藏",()=>{
                db.Set(KB.StarKey(e),star?"0":"1");
                if(star)marked.Remove(e.Id);else marked.Add(e.Id);
                Refresh(false);
            },star,true,27,9);
            var head=V(Pair(title,H(Stamp(src,e.before,"原片",e.stage+" · "+e.actor+" · "+e.Action),fav)));
            head.Children.Add(WrapText(e.stage+"    N15   ·   "+(e.opening?"开局   ·   ":"")+e.Meters,13,Ink,M(0,5)));
            if(e.Brief)head.Children.Add(WrapText("API 速读   /   "+e.Summary,14,Ink,M(0,9,0,1)));
            if(e.tag=="preview")head.Children.Add(WrapText("这里只看到取消预览，未确认下场。",12,Amber,M(0,5)));
            card.Children.Add(CoachStrip(head,true,12));
            if(e.tag=="slot"&&plan?.Target.Name==e.stage&&TacticTrainer.Eligible(run,plan).Contains(e.actor)){
                var learner=TacticTrainer.Load(db);
                card.Children.Add(FeedbackCard(game,plan,e.actor,learner,()=>Refresh(false)));
            }
            if(additions.rows.TryGetValue(e.Id,out var extra)){
                var label=CoachLabel(extra.approved?"已采用 · 本地速读":"待核 · 尚未用于推荐",extra.approved?Mint:Amber,13);
                var actions=H();
                if(!game){
                    actions.Children.Add(Pill(extra.approved?"撤销采用":"采用速读",()=>{
                        additions.rows[e.Id]=extra with{approved=!extra.approved};
                        additions.Save(db);tacMode=extra.approved?5:6;Refresh(false);
                    },true,true,26,8));
                    actions.Children.Add(Pill("移除",()=>{
                        if(MessageBox.Show(this,"仅移除这条导入速读？原片依据、收藏和个人笔记都将保留。","小刻的肉鸽便当 · 战术库",
                            MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
                        additions.rows.Remove(e.Id);additions.Save(db);Refresh(false);
                    },false,true,26,7));
                }
                card.Children.Add(CoachStrip(V(Pair(label,actions),WrapText(extra.row.Summary,13,Ink,M(0,4)))));
            }
            var notePanel=V(CoachLabel("怎么用",Ink,14),WrapText(e.lesson,14,Ink,M(0,4)),
                WrapText("适用限制   /   "+e.limit,13,Amber,M(0,7)),Rule(9),
                CoachLabel("原片观察",Sub,13),WrapText(e.seen,13,Ink,M(0,4)),
                WrapText(src.Location+"  ·  "+AnnualStudy.Time(e.before)+" → "+e.Clock+
                         (e.capture=="supplement"?"  ·  补充复核":""),12,Sub,M(0,5)));
            card.Children.Add(CoachStrip(notePanel));
            var before=entries.Where(x=>x.cid==e.cid&&x.stage==e.stage&&x.Id!=e.Id).OrderBy(x=>x.at).ToArray();
            if(before.Length>0){
                var jumps=new WrapPanel();
                jumps.Children.Add(MarginOf(T("同场记录",12,Sub,true),M(0,5,8,0)));
                foreach(var x in before){
                    var go=Pill(x.Clock+"  "+x.actor+" · "+x.Action,()=>{
                        tacText="";tacMove=tacMode=0;tacStage=Array.IndexOf(KB.Stages,x.stage);
                        tacSelected=x.Id;OpenCoach(game,5);
                    },false,true,26,7);
                    jumps.Children.Add(MarginOf(go,M(0,0,5,4)));
                }
                card.Children.Add(MarginOf(jumps,M(0,2,0,7)));
            }
            var personal=Input(tacticDrafts.GetValueOrDefault(e.Id,notes[e.Id]),"只保存在本机，不加入预测或推荐样本",true);
            personal.Name="TacticNote";personal.MaxLength=600;personal.Height=67;
            var state=WrapText(personal.Text==notes[e.Id]?"只保存在本机":"尚未保存",12,Sub);
            personal.TextChanged+=(_,_)=>{
                tacticDrafts[e.Id]=personal.Text;
                state.Text=personal.Text==notes[e.Id]?"只保存在本机":"尚未保存";
            };
            var save=Pill("保存笔记",()=>{
                var value=personal.Text.Trim();
                db.Set(KB.NoteKey(e),value);
                notes[e.Id]=value;tacticDrafts.Remove(e.Id);
                state.Text=value.Length==0?"已清空":"已保存";
                if(tacMode==4||tacText.Length>0)Refresh(false);
            },true,true,26,9);
            card.Children.Add(CoachStrip(V(Pair(CoachLabel("我的笔记",Ink,13),H(MarginOf(state,M(0,4,10,0)),save)),Gap(5),personal)));
        }
        void Refresh(bool reset){
            results.Children.Clear();card.Children.Clear();
            var found=entries.Where(e=>(tacStage==0||e.stage==KB.Stages[tacStage])&&
                (tacMove==0||e.Action==KB.Actions[tacMove])&&
                (tacMode switch{1=>available.Contains(e.Id),2=>e.Brief,3=>marked.Contains(e.Id),4=>notes[e.Id]!="",
                 5=>additions.rows.TryGetValue(e.Id,out var p)&&!p.approved,6=>additions.rows.TryGetValue(e.Id,out var q)&&q.approved,_=>true})&&
                (additions.rows.GetValueOrDefault(e.Id)?.row??e).Matches(tacText,notes[e.Id])).OrderByDescending(e=>available.Contains(e.Id))
                .ThenByDescending(e=>marked.Contains(e.Id)).ThenByDescending(e=>e.Brief)
                .ThenBy(e=>e.tag=="slot"?0:e.tag=="rotate"?1:2).ThenBy(e=>e.number).ThenBy(e=>e.at).ToArray();
            count.Text=$"{found.Length} 条记录    /    {found.Select(e=>e.actor).Distinct().Count()} 名干员";
            if(reset)list.ScrollToTop();
            if(found.Length==0){
                string help=tacMode switch{
                    1=>"请选定 N15 具体首领，核对编队、精英阶段及技能，再试一次。",
                    3=>"点战术详情右上角的「收藏」保存记录，也可以调整筛选。",
                    4=>"在战术详情里保存个人笔记，或换一个搜索词。",
                    5=>"主窗口可导入与原片依据匹配的本地速读包。导入后，先和原复盘核对再采用。",
                    6=>"未找到已采用的增补速读。请先查看「待核速读」。",
                    _=>"换个干员名或试试「高台」「右路」「预览」。"};
                card.Children.Add(CoachStrip(V(CoachLabel("没有匹配的战术",Mint,16),Gap(7),WrapText(help,13,Ink),Gap(10),
                    Pill("查看全部",Reset,true,true))));
                return;
            }
            var current=found.FirstOrDefault(x=>x.Id==tacSelected)??found[0];tacSelected=current.Id;
            foreach(var e in found){
                bool focus=e==current;
                string extras=(available.Contains(e.Id)?"  本局":"")+(marked.Contains(e.Id)?"  ★":"")+(notes[e.Id]!=""?"  笔记":"");
                var name=Pair(CoachLabel(e.actor,focus?Mint:Ink,14),T(e.Action,12,e.tag=="preview"?Amber:Sub));
                var label=WrapText(e.stage+"  ·  "+e.Clock+(e.Brief?"  速读":"")+extras,12,Sub,M(0,3));
                var button=Flat(V(name,label),()=>{tacSelected=e.Id;Refresh(false);},e.Summary,focus?Slate:Bg,9);
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                button.BorderBrush=C(focus?Mint:"#384B54");button.BorderThickness=M(3,0,0,0);
                results.Children.Add(MarginOf(button,M(0,0,4,5)));
            }
            Detail(current);
        }
        search.TextChanged+=(_,_)=>{tacText=search.Text;tacSelected="";Refresh(true);};
        Refresh(true);
        return Area(MarginOf(top,M(0,0,0,9)),StyleKit.Left(left,body),
            WrapText(additions.damaged?"本地增补数据与当前版本不匹配，已停用增补，保留原始资料。":"仅为实战个案。费用与部署位取自录像。点原片并确认后才会打开浏览器。",12,additions.damaged?Amber:Sub,M(0,6,0,0)));
    }
}
