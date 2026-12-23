using System.Windows.Shapes;
using static Tide.V2;
using GF=Tide.GardenFieldbook;
namespace Tide;

public sealed partial class Shell
{
    int fieldPage,fieldIssue,fieldMode,fieldSpot=-1;
    void ChangeField(int page,bool game){
        fieldPage=page;fieldIssue=fieldMode=0;fieldSpot=-1;
        gardenFilter=5;GardenGo(game,5);
    }
    UIElement FieldView(bool game,GF.Book book){
        var host=new Border();
        void Show(){
            var row=book.Card[fieldIssue];
            void Issue(int j){fieldIssue=(j+book.Card.Length)%book.Card.Length;fieldSpot=-1;fieldMode=0;Show();}
            var controls=H();
            Button Step(string name,string title,Action action,bool on=false,int pad=9){
                var button=Pill(title,action,on,true,30,pad);
                button.Name=name;button.Margin=M(0,0,4,0);
                return button;
            }
            controls.Children.Add(Step("FieldExit","‹  检验结果",()=>ChangeField(0,game)));
            if(fieldPage==2){
                host.Child=FieldPayment(book.Payment,game,controls);return;
            }
            controls.Children.Add(Step("FieldPrev","‹",()=>Issue(fieldIssue-1),false,10));
            var select=Pick(row.Label,book.Card.Select(e=>e.Label),Issue,106);
            select.Name="FieldPick";controls.Children.Add(MarginOf(select,M(0,0,4,0)));
            controls.Children.Add(Step("FieldNext","›",()=>Issue(fieldIssue+1),false,10));
            var mode=new[]{"开局","试算","揭晓"};
            for(int i=0;i<mode.Length;i++){
                int k=i;controls.Children.Add(Step("FieldMode"+i,mode[i],()=>{fieldMode=k;Show();},k==fieldMode));
            }
            var bar=V(Pair(controls,T("是非境   /   拾遗复盘",14,Skin.Accent,true)),Gap(8));
            var choose=row.Tiles.FirstOrDefault(t=>t[0]==fieldSpot);
            var a=V(T($"N18   ·   凉笙づ      {fieldIssue+1:00} / 08",13,Skin.Second,true),
                WrapText("开局未明 "+row.Hidden+" 格    ·    "+row.Time(row.At),13,Sub,M(0,6)));
            var status=WrapText(fieldMode switch{
                0=>"点一个问号，先看它在图上的位置。再选「试算」或「揭晓」。",
                1=>row.Hit==0?"开局没有可靠的边列问号，本稿不作提示。":$"试算标出 {row.Hit} 格，与按规则只选最外两列相同。",
                _=>$"命中 {row.Hit} 格    漏掉 {row.Missed.Length} 格\n等量对照命中 {row.Compare} 格。"
            },14,Skin.Accent,M(0,9,0,3));status.Name="FieldStatus";a.Children.Add(status);
            a.Children.Add(Rule(7));
            if(choose!=null){
                int tick=choose[2];bool fog=tick>0;bool hit=choose[3]==1;
                string title=GF.Pos(fieldSpot)+"    "+(!fog?"明牌  ·  "+GF.Name(choose[1]):fieldMode==2?"实读  ·  "+GF.Name(choose[1]):
                    fieldMode==1&&hit?"试算  ·  拾遗":"未明");
                var now=T(title,16,Skin.Light,true,M(0,4));now.Name="FieldSelected";a.Children.Add(now);
                string note=!fog?"开局已能辨认，未参与候选比较。":fieldMode==0?"先看位置。揭晓前不展示后来的实读。":
                    fieldMode==1?hit?"外侧的格子。先找能走的亮线，再核烛火与奖励。":"这格未被标出，仍可能是拾遗。":
                    (hit?"当时标出，后来确认为拾遗。":choose[1]==4?"中间五列也有拾遗。这一格当时没标出。":"没有提示拾遗。")+
                    (choose[4]==1?"等量对照也选了这格。":"等量对照未选此格。");
                a.Children.Add(WrapText(note,13,Sub,M(0,6)));
                if(fog&&fieldMode==2)a.Children.Add(MarginOf(Step("FieldJump","揭晓  "+row.Time(tick)+"  ↗",()=>Link(row.Link(tick)),true),M(0,9)));
                if(fog&&fieldMode<2)a.Children.Add(MarginOf(Step("FieldOpen","看揭晓",()=>{fieldMode=2;Show();},true),M(0,8)));
            }
            if(fieldMode==2){
                var miss=new WrapPanel{Margin=M(0,5,0,5)};
                foreach(int m in row.Missed)miss.Children.Add(Step("FieldMiss"+m,"漏  "+GF.Pos(m),()=>{fieldSpot=m;Show();},fieldSpot==m));
                if(miss.Children.Count>0)a.Children.Add(miss);
            }
            a.Children.Add(MarginOf(Step("FieldOrigin","开局  "+row.Time(row.At)+"  ↗",()=>Link(row.Link(row.At))),M(0,9)));
            a.Children.Add(WrapText("点击时码看原稿。揭晓图汇总多个时刻，只画读出的连线。",12,Muted,M(0,8,4,4)));
            string foot=fieldMode switch{
                0=>"问号为开局未明。留白或缺线也可能是没读到，不能据此判断不通。",
                1=>"金色「试」只选最外两列的问号。连线按开局实读，缺线不代表不通。",
                _=>"金色「中」为命中。橙色「漏」是后来揭晓的其他拾遗。"
            };
            var grid=Area(new Border(),FieldBoard(row,j=>{fieldSpot=j;Show();}),WrapText(foot,12,Sub,M(0,7,6,0)));
            var cards=GardenSplit(grid,GardenFrame(Scroll(a),11,Skin.Surface),game?240:246);
            host.Child=Area(bar,cards);
        }
        Show();return host;
    }
    UIElement FieldBoard(GF.Entry row,Action<int> select){
        var field=new Canvas{Width=770,Height=436};
        double X(int i)=>84+103*(i%7);
        double Y(int i)=>65+81*(i/7);
        bool trial=fieldMode==1,seen=fieldMode==2;
        for(int c=0;c<7;c++){
            var txt=Center(((char)('A'+c)).ToString(),17,(trial||seen)&&c is 0 or 6?Skin.Accent:Skin.Ghost,true);
            txt.Width=30;Put(field,txt,X(c)-15,4);
        }
        for(int r=0;r<5;r++)Put(field,T((r+1).ToString(),18,Skin.Ghost,true),8,Y(r*7)-12);
        foreach(var u in row.Lines){
            var line=new Line{X1=X(u[0]),Y1=Y(u[0]),X2=X(u[1]),Y2=Y(u[1]),
                Stroke=C(u[2]==1?"#F78A78":"#799597"),StrokeThickness=u[2]==1?4:2.5,IsHitTestVisible=false};
            field.Children.Add(line);
        }
        foreach(var t in row.Tiles){
            int j=t[0];bool focus=j==fieldSpot,marked=t[3]==1&&fieldMode>0,lost=seen&&t[2]>0&&t[1]==4&&!marked;
            bool fog=t[2]>0&&!seen;
            string name=fog?marked?"拾遗":"未明":GF.Name(t[1]);
            string tag=marked?seen?"中":"试":lost?"漏":"";
            string tone=lost?"#FF997B":marked?Skin.Accent:GardenColor(name);
            string ink=focus?Skin.Deep:tone;
            var inner=new Grid{Height=61};
            var outline=new Rectangle{Stroke=C(focus?"#FFFFFF":tone),StrokeThickness=focus||marked||lost?2.7:1.2};
            if(fog&&!focus)outline.StrokeDashArray=new DoubleCollection{4,3};
            inner.Children.Add(outline);
            var icon=GardenGlyph(name,23,ink);icon.HorizontalAlignment=HorizontalAlignment.Center;
            var label=V(icon,Center(name,17,ink,true));label.VerticalAlignment=VerticalAlignment.Center;inner.Children.Add(label);
            string hint=GF.Pos(j)+"    "+name+(tag!=""?"    "+tag:"");
            var b=Named(B("",()=>select(j),focus?Skin.Accent:marked?"#3E3221":lost?"#462820":"#0B2327",ink,61,null,0),hint,hint);
            b.Name="FieldSpot"+j;b.Width=80;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.VerticalContentAlignment=VerticalAlignment.Stretch;b.Content=inner;
            Put(field,b,X(j)-40,Y(j)-30);
            if(tag.Length!=0){
                var badge=new Border{Background=C(tone),Child=Center(tag,15,Skin.Deep,true),Width=23,Height=23,IsHitTestVisible=false};
                Put(field,badge,X(j)+24,Y(j)-35);
            }
        }
        var bg=new Grid{ClipToBounds=true,Background=Skin.Art()};
        bg.Children.Add(new Border{Background=ExpeditionSkin.Gradient("#DA09191B","#EE0C1C1F",55)});
        bg.Children.Add(new Viewbox{Child=field,Stretch=Stretch.Uniform,Margin=M(5)});return bg;
    }
    UIElement FieldPayment(GF.Fare p,bool game,StackPanel controls){
        var stage=V(Pair(GardenTitle("离域检查","N18"),T("凉笙づ   /   天师府",13,Skin.Second)),Gap(8));
        string[] labels={"地图选中","费用确认","进入关卡","通过关卡","战后奖励","通宝选择","领完奖励","回到地图"};
        string[] notes={"票券 19。竖线旁是 ×3。","画面明确询问是否花 3 张票券打开纵向通路。","关名与出发前的选择一致。","先核对是否通过，再看战后余额。","票券 16。刚好等于 19 减去 3。","仍为 16，可与战后第一张画面对照。","票券 17。中途余额净增 1，来源未判定。","回图仍为 17。下一条竖线需要重新核价。"};
        void Jump(int k){
            var b=Pill(p.Time(k)+"    "+labels[k]+"  ↗",()=>Link(p.Link(k)),false,true,30,8);
            b.Name="FieldFare"+k;b.Width=183;
            stage.Children.Add(MarginOf(StyleKit.Left(b,WrapText(notes[k],14,Ink,M(12,6,5,5))),M(0,1,7,4)));
        }
        for(int i=0;i<labels.Length;i++)Jump(i);
        var memo=V(T("票券   /   一次纵移",14,Skin.Ghost,true),
            T($"{p.Before}  →  {p.After}  →  {p.Return}",24,Skin.Accent,true,M(0,12)),
            WrapText("出发前有 19 张。纵移花掉 3 张，战后读到 16。领完奖励才变成 17。",15,Skin.Light,M(0,10)),
            Rule(12),WrapText("只看出发和回图，会误算成花了 2 张。核对这步看确认框，规划下一步用回图余额。",14,Skin.Second),
            WrapText("点击时码打开原作。这里只复盘公开录像，试算不会改动本局余额。",12,Muted,M(0,13)));
        return Area(V(Pair(controls,T("界园   /   票券复盘",14,Skin.Accent,true)),Gap(10)),
            GardenSplit(Scroll(stage),GardenFrame(Scroll(memo),14,Skin.Surface),game?245:260));
    }
}
