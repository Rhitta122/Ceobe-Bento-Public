using static Tide.V2;
namespace Tide;
public sealed partial class Shell {
    int survey;
    UIElement SurveyPanel(){
        var content=new Border();
        var example=Surveys.List[survey];int option=example.Goal,money=example.Budget;
        int start=example.Begin,receipt=-1;
        bool watch=false,other=false,revised=false,apply=true;
        void Reset(){start=example.Begin;option=example.Goal;money=example.Budget;other=watch=revised=false;receipt=-1;apply=true;}
        void Render(){
            bool after=example.Edit is {} change&&(watch?receipt<0||example.Changes![receipt].Time>=change.Time:revised);
            var b=example.Map(after);
            var view=new IceBoard(b);
            view.Caption=i=>SamiEnvironment.Directions(b,i);
            var side=V();
            var nav=new WrapPanel();
            foreach(var item in Surveys.List){
                int k=Array.IndexOf(Surveys.List,item);
                string caption=k switch{3=>"连走三格",4=>"下行进迷境",5=>"失与得接行商",6=>"四次纵移",7=>"路网接失与得",8=>"异德归队",9=>"双树篱",10=>"商后追失",11=>"出洞上行",12=>"进店绕紧急",13=>"上行进迷境",14=>"两场大迁徙",_=>item.Floor+" 层试走"};
                nav.Children.Add(Pill(caption,()=>{survey=k;example=item;Reset();Render();},k==survey,false,27,5));
            }
            nav.Children.Add(Pill(watch?"回到试算":"看实走",()=>{watch=!watch;receipt=-1;Render();},watch,false,27,6));
            bool midway=example.Begin>=0;
            var note=WrapText("N15  ·  "+(example.Life.HasValue?"生命 "+example.Life+" / ":"")+(example.Gold.HasValue?example.Gold+" 锭 / ":"")+
                (watch||!after?(midway?"本段":"进层")+"抗干扰 "+example.Budget:"宣告时抗干扰 "+example.Edit!.Money),12,Sub);
            var title=Pair(nav,note);
            if(watch){
                var ledger=example.Ledger().ToArray();
                int count=receipt<0?example.Walk.Length:Array.IndexOf(example.Walk,ledger[receipt].Event.Node)+1;
                view.ShowRoute(example.Walk.Take(count).ToArray());
                side.Children.Add(CoachLabel("实走片段   /   丶明久",Mint,15));
                if(ledger.Length>0){
                    side.Children.Add(WrapText("抗干扰逐笔核对 · 点一笔看走到哪里",12,Sub,M(0,4)));
                    for(int line=0;line<ledger.Length;line++){
                        int selected=line;var row=ledger[line];
                        string time=AnnualStudy.Time(row.Event.Time);
                        side.Children.Add(Pill(time+"   "+row.Line,()=>{receipt=receipt==selected?-1:selected;Render();},receipt==line,false,25,7));
                    }
                    if(receipt>=0)side.Children.Add(Pill("看完整路线",()=>{receipt=-1;Render();},false,true,25,7));
                }
                side.Children.Add(WrapText(example.Evidence,13,Ink,M(0,7)));
                var part=AnnualStudy.Parts.Concat(FieldNotes.Notes.Select(n=>n.source)).Concat(IceExamples.List.Select(e=>e.source)).FirstOrDefault(p=>p.bv==example.Bv&&p.part==1);
                if(part!=null){
                    var marks=new WrapPanel();
                    foreach(var item in example.Marks)
                        marks.Children.Add(Stamp(part,item.T,item.Label,"原片核对 · "+example.Bv));
                    side.Children.Add(marks);
                }
                side.Children.Add(WrapText(example.Walk.Length==1?"金框标出已核实的选择，不补画来路。":"金线只连能核对的片段。图上保留当时的信息，后续结果不回填。",12,Sub,M(0,6)));
            }else{
                if(example.Edit is {} edit){
                    side.Children.Add(Pill(revised?"回宣告前":"看宣告后",()=>{
                        revised=!revised;other=false;
                        start=revised?edit.At:example.Begin;money=revised?edit.Money:example.Budget;
                        Render();
                    },revised,false,27,8));
                    if(revised)side.Children.Add(WrapText("下行已花 1 点。右下已改为先行一步，选凛视拿路网，留 1 点上行。",12,Mint,M(0,4)));
                }
                var goal=Pick(SamiRoute.Goals[option],SamiRoute.Goals.Skip(1),i=>{option=i+1;other=false;Render();},116);
                var labels=Enumerable.Range(0,Math.Max(7,example.Budget+1)).Select(i=>"抗干扰 "+i).ToArray();
                var cost=Pick(labels[money],labels,i=>{money=i;other=false;Render();},102);
                side.Children.Add(H(goal,cost));
                if(example.NetworkAt is int road){
                    side.Children.Add(WrapText(road+" 层拿到路网。两支之间没有纵向通路。",12,Mint,M(0,4)));
                    side.Children.Add(Pill(start==1?"从树篱重选":"试走上方紧急",()=>{start=start==1?example.Begin:1;other=false;Render();},false,true,25,7));
                }
                if(survey==8&&start==example.Begin&&option==example.Goal)
                    side.Children.Add(Pill(money==2?"换成 3 点试走":"只带 2 点试走",()=>{money=money==2?3:2;other=false;Render();},false,true,25,7));
                if(survey==10&&start==example.Begin&&option==example.Goal)
                    side.Children.Add(Pill(money==1?"留足 2 点":"只剩 1 点",()=>{money=money==1?2:1;other=false;Render();},false,true,25,7));
                if(survey is 12 or 13&&start==example.Begin&&option==example.Goal)
                    side.Children.Add(Pill(money==1?$"恢复 {example.Budget} 点":"只带 1 点",()=>{money=money==1?example.Budget:1;other=false;Render();},false,true,25,7));
                if(example.FullTrees!=null){
                    side.Children.Add(H(Pill(apply?"按普通树篱":"恢复迁徙协语",()=>{apply=!apply;other=false;Render();},false,true,25,6),
                        Pill(money==1?"换成 6 点":"只带 1 点",()=>{money=money==1?6:1;other=false;Render();},false,true,25,6)));
                    side.Children.Add(WrapText(apply?"两处均有迁徙协语，起点不重复加点。":"假设两处都不回补。",12,Mint,M(0,4)));
                }
                var result=example.Compare(b,option,money,start,apply);
                var primary=result.Main;var alternate=result.Alternate;
                var route=other?alternate??primary:primary;
                if(route!=null){
                    view.ShowRoute(route.Ids);
                    string move=start<0?"入口":route.Steps[0].Vertical?(b.nodes[route.First].y<b.nodes[start].y?"上行":"下行"):"向右";
                    string head=start==SamiRoute.Entrances?$"入口从上第 {b.nodes[route.First].row+1} 格":$"{move} · {route.Steps[0].Name}";
                    string tag=result.Tied?(other?"同分 B":"同分 A"):other?"备选":"建议";
                    side.Children.Add(WrapText(tag+"   "+head,14,"#FFDD72",M(0,7,0,3)));
                    side.Children.Add(WrapText(route.Plan,13,Ink));
                    side.Children.Add(WrapText(route.Bill(money),12,Mint,M(0,5)));
                }
                var actions=H();
                if(alternate!=null)actions.Children.Add(Pill(other?"回到首条":"切换路线",()=>{other=!other;Render();},false,true,25,8));
                actions.Children.Add(Pill(midway?"回到起点":"重新选入口",()=>{start=revised?example.Edit!.At:example.Begin;other=false;Render();},false,true,25,8));
                side.Children.Add(actions);
                side.Children.Add(WrapText(other?result.AlternateNote:result.Note,12,Amber));
                if(!revised)side.Children.Add(WrapText(example.Lesson,13,Ink,M(0,6)));
                view.SelectSpot=n=>{start=b.nodes.IndexOf(n);other=false;Render();};
            }
            var help=WrapText((midway?$"取第 {example.Floor} 层途中 {example.Columns.Length} 列可见节点。":"按进层时的画面拼接可见连线，普通战斗合并显示。")+"试算时点图中任一格，可从这里继续。模拟收支不改本局。",12,Sub,M(0,5,0,0));
            content.Child=Area(V(title,Gap(7)),Split(view,Scroll(side),258),help);
        }
        Render();return content;
    }
}
