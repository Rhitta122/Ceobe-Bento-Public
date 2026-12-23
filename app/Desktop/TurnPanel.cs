// SPDX-License-Identifier: AGPL-3.0-only
using System.Windows.Automation;
using TP=Tide.TurningPoint;

namespace Tide;

public sealed partial class Shell
{
    // Lives only inside one visit to the records page. A new run or theme must not
    // inherit decisions from a previous one. No writes to the journal or settings.
    sealed class TurnDesk
    {
        internal readonly long Owner,Number;
        internal readonly int Topic=LunchCoach.Theme;
        internal readonly Step[] Steps;
        internal int Position;
        internal string Outcome="未定";
        internal TP.Kind Mode=TP.Kind.Life;
        internal readonly Dictionary<(int,TP.Kind),TurnDraft> Drafts=new();
        internal TurnDesk(Run from,Run current){
            Owner=current.Id;Number=from.Id;Steps=from.Steps.ToArray();
            Position=Math.Max(0,Steps.Length-1);
            if(from.Done&&from.Cleared==true)Outcome="通关";
            // A non-clear does not establish whether the player restarted.
        }
        internal TurnDraft Draft{
            get{
                if(!Drafts.TryGetValue((Position,Mode),out var d))
                    Drafts[(Position,Mode)]=d=new TurnDraft(Topic,Mode);
                return d;
            }
        }
        internal IEnumerable<TP.Entry> Checked()=>Drafts.Values
            .Where(d=>d.Held!=null).Select(d=>d.Held!).OrderBy(e=>e.Index).ThenBy(e=>e.Mode);
        internal TP.Entry? First=>TP.First(Checked());
    }
    sealed class TurnDraft
    {
        internal readonly string[] Data;
        internal string A="",B="";
        internal bool Confirm;
        internal TP.Entry? Held;
        internal TurnDraft(int topic,TP.Kind mode){Data=Enumerable.Repeat("",TP.Describe(topic,mode).Fields.Length).ToArray();}
    }
    TurnDesk? turns;
    const string TurnKey="转折复盘 · ";
    Button TurnLaunch(Run selected)=>Named(B("转折复盘",()=>{
        turns=new(selected,run);Nav(4);
    },Lift,Ink,31,null,11),TurnKey+"打开","只试算你选中的探索，返回后清空试算");
    bool HasTurn(int i){
        if(i!=4||turns?.Owner!=run.Id||turns.Topic!=LunchCoach.Theme)turns=null;
        return turns!=null;
    }
    UIElement TurnPanel(TurnDesk book){
        int p=book.Position,count=book.Steps.Length;
        var step=book.Steps.ElementAtOrDefault(p);
        var form=TP.Describe(book.Topic,book.Mode);
        var draft=book.Draft;
        const string key=TurnKey;
        var available=book.Checked().ToArray();
        Button Act(string label,string id,Action click,bool on=false,int h=29,int pad=10)=>
            Named(B(label,click,on?Mint:Lift,on?Bg:Ink,h,null,pad),key+id);
        void Go(int to,TP.Kind? kind=null){
            book.Position=Math.Clamp(to,0,Math.Max(0,count-1));
            if(kind is {} selected)book.Mode=selected;
            Nav(4);
        }
        string Slot(int index)=>count==0?"手填":$"#{index+1:00}";
        var filters=new WrapPanel();
        foreach(string s in new[]{"未定","失败","重开","险胜","通关"})
            filters.Children.Add(MarginOf(Act(s,"标注 "+s,()=>{book.Outcome=s;Nav(4);},book.Outcome==s,28,9),M(4)));
        var heading=Pair(StyleKit.Left(MarginOf(Act("‹  返回","返回",()=>{turns=null;Nav(4);}),M(0,0,12)),
            T("转折复盘   /   第 "+book.Number+" 局",18,Ink,true)),filters);

        var left=V();
        void Add(UIElement e)=>left.Children.Add(MarginOf((FrameworkElement)e,M(0,0,6,6)));
        Add(T("时序   /   "+(count>0?count+" 步":"未录步骤"),14,Ink,true));
        var arrows=H();
        void Jump(string label,int to){
            var b=Act(label,label,()=>Go(to),false,26,8);
            b.IsEnabled=count>0&&to>=0&&to<count&&to!=p;
            arrows.Children.Add(MarginOf(b,M(0,0,4)));
        }
        Jump("最初",0);Jump("上页",(p/10)*10-1);Jump("下页",(p/10+1)*10);Jump("末步",count-1);
        Add(arrows);
        if(count==0)Add(WrapText("按同一时点手填一组对照。没有先后记录，不推断其他步骤。",12,Sub));
        var marks=available.Select(e=>e.Index).ToHashSet();
        for(int j=p/10*10;j<Math.Min(count,p/10*10+10);j++){
            int k=j;
            Step x=book.Steps[j];
            bool on=p==j;
            var btn=Act("",Slot(k),()=>Go(k),on,47,9);
            string stamp=$"{Slot(k)}   {x.time:HH:mm:ss}   {x.floor} 层"+(marks.Contains(k)?"  ◆":"");
            btn.Content=V(T(stamp,12,on?Bg:Mint,true),T(x.text,12,on?Bg:Sub,false,M(0,2)));
            btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            btn.ToolTip=x.text;
            Add(btn);
        }

        var first=book.First;
        string earliest=first!=null?(count==0?"手填可改":("已核中最早可改  "+Slot(first.Index)))+"   ·   "+TP.Describe(book.Topic,first.Mode).Title:
            available.Length>0?"已核项目中还没有可确认的改选":"先对照当时的两种做法";
        var lead=T(earliest,16,first!=null?Mint:Ink,true);
        var focus=V(first!=null&&!(p==first.Index&&book.Mode==first.Mode)?Pair(lead,Act("回到这一步","回到最早",()=>Go(first.Index,first.Mode))):lead,
            WrapText(first!=null?first.PlanA+"  →  "+first.PlanB+"。按已加入的对照计算，不保证逆转。":
                "结果只作标注。先看当时已有的资源和选择，不把结算时的阵容倒推回去。",12,Sub,M(0,3)));
        if(first!=null)focus.Children.Add(WrapText("原案　"+first.Result.Original+"　 /　备选　"+first.Result.Alternative,12,Ink,M(0,3)));
        var body=V(Boxed(focus,Slate,0,11),Gap(9),
            WrapText(Slot(p)+"   /   "+(step?.text??"无快照，按记得的局面手填"),14,Ink),
            WrapText(TP.AtStep(book.Topic,step),12,Sub,M(0,2)));
        if(step!=null&&Catalog.Stages.FirstOrDefault(x=>x.id==step.stage) is {} stage&&
           LunchCoach.Breaks(step.stage).FirstOrDefault() is {} point)
            body.Children.Add(WrapText("关卡参考　"+stage.name+"  ·  "+point.Title+"　"+point.Advice,12,Amber,M(0,3)));
        var modes=new WrapPanel();
        foreach(var m in Enum.GetValues<TP.Kind>()){
            var label=TP.Describe(book.Topic,m).Title;
            modes.Children.Add(MarginOf(Act(label,"比较 "+m,()=>Go(p,m),book.Mode==m,29,10),M(0,0,5,4)));
        }
        body.Children.Add(MarginOf(modes,M(0,10)));
        var hints=TP.Hints(book.Topic,book.Mode,step);
        var focusHint=TP.Focus(book.Topic,step?.stage,book.Mode);
        var help=WrapText(form.Help+focusHint,13,Sub,M(0,1,8,6));
        if(hints.Any(e=>string.IsNullOrWhiteSpace(draft.Data[e.Key]))){
            var fill=Act("带入快照","带入",()=>{
                foreach(var e in hints)if(string.IsNullOrWhiteSpace(draft.Data[e.Key]))draft.Data[e.Key]=e.Value;
                draft.Confirm=false;Nav(4);
            });
            fill.ToolTip="只补空格。锭数须一致，手填和回看记录请再核对。";
            body.Children.Add(Pair(help,fill));
        }else body.Children.Add(help);

        var details=V();
        var confirm=new CheckBox{Content=WrapText("我已核对读数，备选当时可选、能接手原任务，其他代价也可承受。",12,Ink),IsChecked=draft.Confirm,Margin=M(0,5,0,7)};
        AutomationProperties.SetName(confirm,key+"条件");
        bool evidence=form.Fields.Length>0;
        var firstLine=T("",14,Ink,true);
        var note=WrapText("",13,Sub,M(0,4));
        var oldLine=WrapText("",13,Sub,M(0,3));
        var altLine=WrapText("",13,Sub,M(0,3));
        var button=Act("加入对照","加入",Hold,true,32);
        var remove=Act("移除","移除",()=>{draft.Held=null;Nav(4);},false,32);
        TP.Report Calc()=>TP.Evaluate(book.Topic,book.Mode,draft.Data,draft.Confirm&&!string.IsNullOrWhiteSpace(draft.A)&&
            !string.IsNullOrWhiteSpace(draft.B)&&draft.A.Trim()!=draft.B.Trim());
        Action refresh=()=>{
            var answer=Calc();
            bool needsNames=evidence&&draft.Confirm&&answer.Status==TP.State.Check&&
                (draft.A.Trim()==draft.B.Trim()||draft.A.Trim()==""||draft.B.Trim()=="");
            firstLine.Text=answer.Title;firstLine.Foreground=C(answer.Changed?Mint:Amber);
            note.Text=needsNames?"写清两种不同的做法，方便回看。":answer.Advice;
            oldLine.Text=answer.Original.Length==0?"":"原案　"+answer.Original;
            altLine.Text=answer.Alternative.Length==0?"":"备选　"+answer.Alternative;
            oldLine.Visibility=altLine.Visibility=oldLine.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
            button.IsEnabled=answer.Status!=TP.State.Missing&&!needsNames;
            button.Opacity=button.IsEnabled?1:.5;
        };
        void Hold(){
            var answer=Calc();
            if(answer.Status==TP.State.Missing)return;
            draft.Held=new(p,book.Mode,draft.A.Trim(),draft.B.Trim(),answer);
            Nav(4);
        }
        void Change(){
            // Keep the previous entry intact until an explicit update; never carry a
            // previous confirmation through an edit to either plan or its numbers.
            draft.Confirm=false;confirm.IsChecked=false;refresh();
        }
        void Confirm(object sender,RoutedEventArgs e){draft.Confirm=confirm.IsChecked==true;refresh();}
        confirm.Checked+=Confirm;confirm.Unchecked+=Confirm;
        FrameworkElement Cell(string title,string value,double width,Action<string> edit,int length=10){
            var field=Input(value,title);
            field.Width=width;field.MaxLength=length;
            AutomationProperties.SetName(field,key+title);
            field.TextChanged+=(_,_)=>{edit(field.Text);Change();};
            return MarginOf(V(T(title,12,Sub,false,M(0,0,0,3)),field),M(0,0,7,5));
        }
        var line=new WrapPanel{MaxWidth=form.Fields.Length==8?464:580,HorizontalAlignment=HorizontalAlignment.Left};
        if(evidence){
            var plans=new WrapPanel();
            plans.Children.Add(Cell("原案",draft.A,212,s=>draft.A=s,28));
            plans.Children.Add(Cell("备选",draft.B,212,s=>draft.B=s,28));
            body.Children.Add(plans);
            for(int j=0;j<form.Fields.Length;j++){
                int k=j;line.Children.Add(Cell(form.Fields[k],draft.Data[k],109,s=>draft.Data[k]=s));
            }
            body.Children.Add(line);body.Children.Add(confirm);
        }
        details.Children.Add(firstLine);details.Children.Add(oldLine);details.Children.Add(altLine);details.Children.Add(note);
        var row=H(button);
        if(draft.Held!=null){
            button.Content=T("更新对照",13,Bg,true);
            row.Children.Add(MarginOf(remove,M(6)));
        }
        body.Children.Add(Boxed(Area(details,new Border(),MarginOf(row,M(0,9))),StyleKit.Panel,0,12));
        if(available.Length>0){
            body.Children.Add(T("已加入   /   "+available.Length+"   ·   编辑后点更新才替换",13,Ink,true,M(0,12,0,5)));
            foreach(var e in available){
                var lineItem=Act(Slot(e.Index)+"   ·   "+TP.Describe(book.Topic,e.Mode).Title,"查看 "+e.Index+" "+e.Mode,()=>Go(e.Index,e.Mode));
                string hint=e.Result.Title+"　"+e.PlanA+(e.PlanB.Length==0?"":" → "+e.PlanB);
                var summary=WrapText(hint,13,e.Result.Changed?Mint:Sub);
                summary.ToolTip=e.Result.Original+"\n"+e.Result.Alternative+"\n"+e.Result.Advice;
                body.Children.Add(MarginOf(StyleKit.Left(MarginOf(lineItem,M(0,0,10)),summary),M(0,0,0,5)));
            }
        }
        refresh();
        var rail=Boxed(Scroll(left),StyleKit.Panel,0,9);rail.Width=227;
        var aside=StyleKit.Left(MarginOf(rail,M(0,0,13)),Scroll(MarginOf(body,M(0,0,8))));
        var paper=Boxed(Area(MarginOf(heading,M(0,0,0,11)),aside,
            WrapText("只读试算   /   离开复盘清空对照，原记录不变。"+TP.ThemeNote(book.Topic),12,Sub,M(0,9))),RecPaper,0,14);
        paper.MaxWidth=1152;
        return paper;
    }
}
