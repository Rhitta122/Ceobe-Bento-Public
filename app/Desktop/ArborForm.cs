using static Tide.V2;
namespace Tide;

public sealed partial class Shell
{
    UIElement ArborForm(ArborEdit e,bool game){
        var key=e.Place;bool shop=key.Shop;
        var latest=ArborPage.Latest(run,key);
        bool here=latest==null||e.Round>=latest.Round;
        string label=shop?$"货架 {e.Round}":key.Kind;
        var heading=GardenTitle(key.Label,shop?"SHOP":key.Kind=="拾遗"?"FINDS":"BATTLE");
        string Hint()=>$"起点 {ArborPlace.At(key.Origin)}"+(shop?"    ·    "+label:"")+
            (run.Done?"    ·    已结算":e.Dirty?"    ·    未保存":e.Proposal!=null?"    ·    预览待核":here?e.Original==null?"    ·    新记录":"    ·    已保存":"    ·    历史货架");
        var state=T(Hint(),13,Skin.Accent,true);state.Name="TreeEditState";
        var top=V(Pair(heading,state),Rule(7));
        if(run.Done)return Area(top,Scroll(WrapText(e.Original==null?"本局已结束，只能查看已保存的手记。":ArborSummary(e.Original),14,Skin.Light)));
        var fields=V();
        var notice=WrapText(e.Status!=""?e.Status:e.Dirty?"还有未保存的更改。":"只记本局，不改资源、背包或游戏。",13,Skin.Second);
        notice.Name="TreeStatus";
        var actions=H();
        var save=Pill("保存手记",()=>ArborStore(game,e),true,true,34,13);
        save.Name="TreeStore";
        if(e.Original!=null){
            var remove=Pill("删除这页",()=>ArborRemove(game,e),false,true,34,9);
            remove.Name="TreeRemove";actions.Children.Add(remove);
        }
        actions.Children.Add(save);
        var foot=V(Rule(7),Pair(notice,actions));
        if(here){
            var take=Pill(shop?"读取易与":"预览游戏单窗",()=>_=ArborCapture(game,e,notice),false,true,32,11);
            take.Name="TreeRead";
            var bar=H(take);
            if(shop&&e.Original!=null&&e.Round<120){
                var next=Pill("刷新后另记",()=>ArborOpen(game,key,e.Original,true),false,true,32,11);
                next.Name="TreeNewShelf";next.ToolTip="先在游戏刷新。原货架保留，新页不会继承商品、价格或已购状态。";
                bar.Children.Add(next);
            }
            fields.Children.Add(Pair(WrapText(shop?"在游戏打开易与，停稳后再读。请确认这家店的格位。":"离开前可预览所选游戏窗口，图片由你决定是否保存。",13,Sub,M(0,5,7)),bar));
            if(e.Preview is not null)fields.Children.Add(ArborPreview(e,game));
        }else fields.Children.Add(WrapText("这是上次保存的货架。可以手动修正，读新画面请选最新一页。",13,Amber,M(0,6)));
        void Edit(){
            e.Dirty=true;
            state.Text=Hint();e.Status=notice.Text="有改动，离开前请保存。";
        }
        TextBox Field(string value,string title,string id,int max,Action<string> edit,bool multi=false){
            var box=StyleKit.Input(value,title,multi);
            box.MaxLength=max;box.Name=id;box.Padding=M(7,4,7,4);
            box.FontSize=13;box.MinHeight=31;
            System.Windows.Automation.AutomationProperties.SetName(box,title);
            box.TextChanged+=(_,_)=>{edit(box.Text);Edit();};
            return box;
        }
        if(shop){
            var fee=Field(e.Fee,"下一次刷新需要几张票","TreeFee",2,s=>e.Fee=s);
            fee.Width=48;fee.HorizontalContentAlignment=HorizontalAlignment.Center;
            fields.Children.Add(MarginOf(Pair(H(T("再刷新",14,Skin.Light,true,M(0,5,8)),fee,T("票",13,Skin.Light,false,M(6,5))),
                T("空白代表待核    ·    0 表示免费",12,Sub,false,M(0,5))),M(0,8,0,6)));
            fields.Children.Add(WrapText("先记上排，再记下排。刷新用票，商品填当前生命值标价。确认买到后，手选「已购」。",12,Sub,M(0,0,0,7)));
            var table=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
            // Preserve positions when two tickets have exactly the same name and price.
            for(int i=0;i<8;i++){
                int j=i;string num=(i+1).ToString();
                var name=Field(e.Names[i],"第 "+num+" 格商品","TreeItem"+num,30,s=>e.Names[j]=s);
                var price=Field(e.Costs[i],"第 "+num+" 格生命值标价","TreePrice"+num,2,s=>e.Costs[j]=s);
                price.Width=43;price.HorizontalContentAlignment=HorizontalAlignment.Center;
                var stateBox=new Border();
                void Switch(int mark){
                    e.Marks[j]=mark;
                    var pick=Pick(ArborSlot.Status[mark],ArborSlot.Status,n=>{Switch(n);Edit();},83);
                    pick.Name="TreeState"+num;pick.ToolTip="第 "+num+" 格状态。售罄只表示该格不再出售。";
                    if(pick.Content is TextBlock t)t.Foreground=C(mark==3?Skin.Accent:mark==2?Amber:mark==1?Skin.Light:Sub);
                    stateBox.Child=pick;
                }
                Switch(e.Marks[i]);
                var line=StyleKit.Left(T("0"+num,13,i<4?Skin.Accent:Skin.Second,true,M(0,6,7)),Pair(name,H(MarginOf(price,M(5,0,5)),stateBox)));
                table.Children.Add(MarginOf(line,M(0,0,i%2==0?16:3,5)));
            }
            fields.Children.Add(table);
        }
        string help=shop?"例如，先留两票，回来再刷新。":key.Kind=="拾遗"?"记下看到的选项和实际带走的东西。":"记下关名、难点和下次的应对。";
        var memo=Field(e.Memo,help,"TreeMemo",360,s=>e.Memo=s,true);
        memo.Height=shop?60:116;
        fields.Children.Add(Pair(T("我的手记",14,Skin.Light,true,M(0,8,0,5)),T("最多 360 字",12,Sub,false,M(0,8))));
        if(!shop)fields.Children.Add(WrapText(help,13,Sub,M(0,0,0,7)));
        fields.Children.Add(memo);
        if(ArborPage.Legacy(run,key) is {Length:>0} legacy)
            fields.Children.Add(WrapText("旧手记未记起点，请核对后再摘录。   "+legacy,13,Amber,M(0,7)));
        return Area(top,Scroll(fields),foot);
    }
    UIElement ArborPreview(ArborEdit e,bool game){
        long token=arborToken;
        var frame=e.Preview;
        var offer=e.Proposal;
        bool CurrentPreview()=>token==arborToken&&frame!=null&&ReferenceEquals(frame,e.Preview)&&
            ReferenceEquals(offer,e.Proposal)&&ArborActive(e,game);
        var keep=Pill(e.WasStored?"已存入相册":"存入本局相册",()=>{if(CurrentPreview())ArborSaveImage(game,e);},false,true,30,9);
        keep.IsEnabled=!e.WasStored;keep.Name="TreeKeep";
        var discard=Pill("收起预览",()=>{if(!CurrentPreview())return;ClearArborPreview();GardenDraw(game);},false,true,30,9);discard.Name="TreeDismiss";
        var actions=H(keep,discard);
        var preview=V(WrapText("仅本机    ·    画面可能包含昵称或账号信息。收起会清除未保存的预览。",12,Sub,M(0,0,0,6)),actions);
        if(e.Proposal is {} sight){
            var check=e.NeedsCheck;
            var fill=Pill(check?"确认同页补空":"只补空项",()=>{if(!CurrentPreview())return;e.Use(samePage:check);GardenDraw(game);},true,true,30,9);fill.Name="TreeFill";
            var apply=Pill("确认同页售罄",()=>{if(!CurrentPreview())return;e.Use(confirmSold:true,samePage:true);GardenDraw(game);},false,true,30,9);apply.Name="TreeCheckSold";
            fill.ToolTip="只补空项，不覆盖已填的价格与状态。游戏已刷新时，请先保存旧页，再点「刷新后另记」。";
            if(check)preview.Children.Add(WrapText("同名同价也可能已刷新。已换货架请另记一页。",12,Amber,M(0,6)));
            apply.ToolTip="确认还是同一页，在补空项的同时允许把已看清的在售格改为售罄，已购不变。";
            var text=sight.Slots.Select((x,i)=>x==null?"":$"{i+1} {x.Name}  {(x.Price==null?"价待核":x.Price+" 生命")}  {ArborSlot.Status[x.State]}").Where(x=>x.Length!=0);
            preview.Children.Add(WrapText((sight.Fee==null?"刷新票数待核":$"再刷新 {sight.Fee} 票")+"     "+string.Join("      ",text),13,Skin.Light,M(0,8)));
            preview.Children.Add(MarginOf(H(fill,apply),M(0,7)));
        }
        var shot=new Image{Source=e.Preview,Width=204,Height=116,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Top};
        return MarginOf(GardenFrame(StyleKit.Left(MarginOf(shot,M(0,0,14)),preview),9,Skin.Tile),M(0,9,0,0));
    }
}
