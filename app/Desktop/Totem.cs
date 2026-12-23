using System.Windows.Controls.Primitives;
using static Tide.V2;
namespace Tide;
public sealed partial class Shell
{
    const string BoardKind="密文板", LayoutSide="LOCATION", EffectSide="EFFECT", RepeatMark="延续已触发";
    sealed record Tablet(string id,string name,string pos,string color,string group,string normal,string synergy,string archive);
    sealed record Rhetoric(string id,string name,string desc,string pos);
    static readonly Lazy<Tablet[]> Tablets=new(()=>Catalog.Read<Tablet[]>("data/sami/totems.json"));
    static readonly Lazy<Rhetoric[]> TabletSigns=new(()=>Catalog.Read<Rhetoric[]>("data/sami/enchants.json"));
    static string TabletFamily(string color)=>color switch{
        "RED"=>"族群","GREEN"=>"自然","BLUE"=>"灵魂","ALL"=>"视相",_=>"世相"
    };
    static string TabletHue(string color)=>color switch{
        "RED"=>"#FF9B95","GREEN"=>"#74DFB3","BLUE"=>"#8DCCFA","ALL"=>"#E6C18C",_=>"#D1C8F0"
    };
    static bool Compatible(Tablet a,Tablet b)=>a.pos==LayoutSide&&b.pos==EffectSide&&a.group==b.group;
    static bool Harmonize(Tablet a,Tablet b)=>Compatible(a,b)&&(a.color==b.color||a.color=="ALL");
    static Tablet? FindTablet(string name)=>Tablets.Value.FirstOrDefault(t=>t.name==name);
    static bool OwnedBoard(Goods g,Tablet t)=>g.type==BoardKind&&!g.used&&g.name==t.name&&(string.IsNullOrEmpty(g.id)||g.id==t.id);
    static bool Repeated(Goods g)=>g.memo?.Contains(RepeatMark,StringComparison.Ordinal)==true;
    static bool AcceptSign(Tablet t,string name)=>name==""||t.group=="normal"&&TabletSigns.Value.Any(e=>e.pos==t.pos&&e.name==name);
    internal static (bool valid,bool synergy) TotemPair(string location,string effect){
        var a=FindTablet(location);var b=FindTablet(effect);
        return a==null||b==null?(false,false):(Compatible(a,b),Harmonize(a,b));
    }
    internal static (int valid,int synergy) TotemCounts(){
        int count=0,synergy=0;
        foreach(var a in Tablets.Value.Where(t=>t.pos==LayoutSide))
            foreach(var b in Tablets.Value.Where(t=>t.pos==EffectSide&&Compatible(a,t))){
                ++count;if(Harmonize(a,b))++synergy;
            }
        return (count,synergy);
    }
    // Validate both held copies before touching either. For 延续 only a fresh layout may be retained.
    internal static bool DeclareTotems(Run r,string location,string effect,string left="",string right=""){
        if(!Catalog.Sami)return false;
        var a=FindTablet(location);var b=FindTablet(effect);
        if(a==null||b==null||!Compatible(a,b)||!AcceptSign(a,left)||!AcceptSign(b,right))return false;
        bool keep=left=="延续";
        int first=r.Bag.FindIndex(g=>OwnedBoard(g,a)&&(keep?!Repeated(g):Repeated(g)));
        if(first<0&&!keep)first=r.Bag.FindIndex(g=>OwnedBoard(g,a));
        int second=r.Bag.FindIndex(g=>OwnedBoard(g,b));
        if(first<0||second<0||first==second)return false;
        var before=r.Bag[first];
        r.Bag[first]=keep?before with {memo=((before.memo??"")+" "+RepeatMark).Trim()}:before with {used=true};
        r.Bag[second]=r.Bag[second] with {used=true};
        string Label(string name,string sign)=>name+(sign==""?"":"【"+sign+"】");
        string result=Harmonize(a,b)?TabletFamily(b.color)+"协语":"普通";
        r.Log("密文宣告 · "+Label(a.name,left)+" ＋ "+Label(b.name,right)+" · "+result+(keep?" · 保留布局":""));
        return true;
    }

    bool heldTablets;
    string layoutBoard="",causeBoard="",layoutSign="",causeSign="";
    double layoutOffset,causeOffset;
    void ResetTotems(){
        heldTablets=false;layoutBoard=causeBoard=layoutSign=causeSign="";layoutOffset=causeOffset=0;
    }
    UIElement TotemPage(bool game){
        var root=new Border();
        const string textMuted="#B4B9C1", bg="#172129", amber="#F5C37C";
        bool confirm=false;
        string recent=run.Steps.LastOrDefault()?.text??"";
        // A later resource correction may push an undo state without adding a timeline entry.
        bool undoable=false;
        if(undo.First!=null&&(recent.StartsWith("密文宣告 · ")||recent.StartsWith("获得密文板 · ")||recent.StartsWith("移除密文板 · "))){
            using var previous=JsonDocument.Parse(undo.First.Value);
            undoable=previous.RootElement.GetProperty("Steps").GetArrayLength()+1==run.Steps.Count;
        }
        var cache=Tablets.Value;
        var held=cache.ToDictionary(t=>t.name,t=>run.Bag.Count(g=>OwnedBoard(g,t)));
        int amount=held.Values.Sum();
        int Qty(Tablet item)=>held![item.name];
        void Add(Tablet t){
            Change(r=>{r.Bag.Add(new Goods(t.name,BoardKind,id:t.id));r.Log("获得密文板 · "+t.name);});
            Say("已录入 "+t.name+" 一块。");
        }
        void Draw(){
            var usable=cache!.Where(t=>!heldTablets||Qty(t)>0).ToList();
            var locs=usable.Where(t=>t.pos==LayoutSide).ToArray();
            var causes=usable.Where(t=>t.pos==EffectSide).ToArray();
            var a=locs.FirstOrDefault(t=>t.name==layoutBoard);
            var b=causes.FirstOrDefault(t=>t.name==causeBoard);
            if(a==null&&b==null){
                a=locs.OrderByDescending(t=>Qty(t)>0&&causes.Any(x=>Qty(x)>0&&Compatible(t,x)))
                      .ThenByDescending(t=>Qty(t)>0).FirstOrDefault();
            }
            if(a==null)a=locs.Where(t=>b==null||Compatible(t,b)).OrderByDescending(t=>Qty(t)>0)
                .ThenByDescending(t=>b!=null&&Harmonize(t,b)).FirstOrDefault();
            if(b==null)b=causes.Where(t=>a==null||Compatible(a,t)).OrderByDescending(t=>Qty(t)>0)
                .ThenByDescending(t=>a!=null&&Harmonize(a,t)).FirstOrDefault();
            if(a?.name!=layoutBoard)layoutSign="";
            if(b?.name!=causeBoard)causeSign="";
            layoutBoard=a?.name??"";causeBoard=b?.name??"";
            bool paired=a!=null&&b!=null&&Compatible(a,b);
            bool enhanced=paired&&Harmonize(a!,b!);
            bool owned=paired&&Qty(a!)>0&&Qty(b!)>0;
            bool canKeep=a==null||Qty(a)==0||run.Bag.Any(g=>OwnedBoard(g,a)&&!Repeated(g));
            if(!canKeep&&layoutSign=="延续")layoutSign="";
            void Refresh(){confirm=false;Draw();}
            void Select(Tablet t){
                if(t.pos==LayoutSide){
                    if(layoutBoard!=t.name)layoutSign="";
                    layoutBoard=t.name;
                    if(b!=null&&!Compatible(t,b)){causeBoard=causeSign="";causeOffset=0;}
                }else{
                    if(causeBoard!=t.name)causeSign="";
                    causeBoard=t.name;
                    if(a!=null&&!Compatible(a,t)){layoutBoard=layoutSign="";layoutOffset=0;}
                }
                Refresh();
            }
            void Scope(bool onlyHeld){
                heldTablets=onlyHeld;layoutOffset=causeOffset=0;
                if(onlyHeld){layoutBoard=causeBoard=layoutSign=causeSign="";}
                Refresh();
            }
            var title=H(Pill("全部试配",()=>Scope(false),!heldTablets,true,27,13),
                Pill("本局持有  "+amount,()=>Scope(true),heldTablets,true,27,13));
            int count=locs.Sum(l=>causes.Count(r=>Compatible(l,r)));
            int special=locs.Sum(l=>causes.Count(r=>Harmonize(l,r)));
            title.Children.Add(T($"可配对 {count} 组   ·   协语 {special} 组",12,textMuted,false,M(9)));
            var reverse=Pill("撤销上一步",Undo,false,true,27,11);reverse.IsEnabled=undoable;
            reverse.ToolTip=undoable?recent:"仅可撤销紧邻的密文板操作";
            var header=Pair(title,H(T(undoable?recent:"点选图案试配，点「＋ 录入」记入本局",12,textMuted,false,M(0,0,10)),reverse));
            header.Margin=M(0,0,0,8);

            UIElement Picker(string heading,Tablet[] entries,Tablet? current,bool isLayout){
                var tiles=new UniformGrid{Columns=3};
                var scroll=Scroll(tiles);
                double offset=isLayout?layoutOffset:causeOffset;
                scroll.ScrollToVerticalOffset(offset);
                scroll.ScrollChanged+=(_,e)=>{
                    if(!ReferenceEquals(e.OriginalSource,scroll))return;
                    if(isLayout)layoutOffset=e.VerticalOffset;else causeOffset=e.VerticalOffset;
                };
                foreach(var t in entries){
                    bool on=t==current;
                    var icon=Picture(t.id,t.name,game?39:33);icon.ToolTip=null;icon.IsHitTestVisible=false;
                    var countChip=Qty(t)>0?Boxed(T("×"+Qty(t),10.5,Bg,true),Leaf,7,0):null;
                    var slot=new Grid();
                    slot.Children.Add(icon);
                    if(countChip!=null){
                        countChip.Padding=M(4,0,4,1);countChip.HorizontalAlignment=HorizontalAlignment.Right;
                        countChip.VerticalAlignment=VerticalAlignment.Top;slot.Children.Add(countChip);
                    }
                    string color=TabletHue(t.color);
                    var label=Center(t.name,game?13:12,on?Snow:color,true);
                    var plate=Boxed(V(slot,Gap(1),label),on?"#334954":"#212E36",8,3,null,on?color:"#35454F");
                    var btn=Flat(plate,()=>Select(t),"","Transparent",0);
                    btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    btn.Margin=new Thickness(2);
                    var tip=V(T(t.name+"    "+TabletFamily(t.color)+" · "+heading,14,Ink,true),
                        WrapText(t.archive,13,Ink,M(0,3)),T("本局未使用  "+Qty(t),12,Mint,false,M(0,5)));
                    tip.MaxWidth=275;btn.ToolTip=Boxed(tip,Paper,6,8);
                    ToolTipService.SetInitialShowDelay(btn,180);
                    System.Windows.Automation.AutomationProperties.SetName(btn,heading+" · "+t.name);
                    tiles.Children.Add(btn);
                }
                UIElement content=scroll;
                if(entries.Length==0){
                    var no=V(Center("还没有"+heading,13,textMuted),Gap(10),Pill("去图鉴录入",()=>Scope(false),false,true,28));
                    no.HorizontalAlignment=HorizontalAlignment.Center;no.VerticalAlignment=VerticalAlignment.Center;
                    content=no;
                }
                var add=Pill("＋ 录入",()=>{if(current!=null)Add(current);},false,true,25,8);
                add.IsEnabled=current!=null;
                if(current!=null)add.ToolTip="加入一块"+current.name;
                System.Windows.Automation.AutomationProperties.SetName(add,"录入"+heading);
                var remove=Pill("−",()=>{
                    if(current==null)return;
                    var index=run.Bag.FindLastIndex(g=>OwnedBoard(g,current));
                    if(index<0)return;
                    Change(r=>{r.Bag.RemoveAt(index);r.Log("移除密文板 · "+current.name);});
                },false,true,25,9);
                remove.IsEnabled=current!=null&&Qty(current)>0;
                remove.ToolTip="扣除一块误录的"+current?.name;
                System.Windows.Automation.AutomationProperties.SetName(remove,"移除"+heading);
                var h=Pair(H(T(heading,15,Snow,true,M(4,0,8)),T(current?.name??"未选择",13,current==null?Gray:TabletHue(current.color),true)),H(remove,add));
                return Boxed(Area(MarginOf(h,M(0,0,0,5)),content),bg,10,7);
            }

            var detail=V();
            void Description(Tablet t,string sign){
                bool layout=t.pos==LayoutSide;
                var icon=Picture(t.id,t.name,game?44:38);icon.ToolTip=null;
                var head=H(T(t.name,game?15:14,TabletHue(t.color),true),T("  ×"+Qty(t),11.5,textMuted));
                var tags=H();
                if(t.group=="normal"){
                    foreach(var e in TabletSigns.Value.Where(e=>e.pos==t.pos)){
                        var tag=Pill(e.name,()=>{
                            if(layout)layoutSign=layoutSign==e.name?"":e.name;
                            else causeSign=causeSign==e.name?"":e.name;
                            Refresh();
                        },sign==e.name,true,23,7);
                        tag.ToolTip="修辞 · "+e.desc;
                        if(e.name=="延续"&&!canKeep){tag.IsEnabled=false;tag.ToolTip="持有的这类布局已触发过延续。";}
                        tags.Children.Add(tag);
                    }
                }
                var effect=WrapText(enhanced?t.synergy:t.normal,game?14:13,Snow,M(0,3,4));
                effect.LineHeight=game?20:18;
                var line=V(Pair(head,tags),effect);
                if(sign!=""){
                    string hint=TabletSigns.Value.Single(e=>e.name==sign).desc;
                    line.Children.Add(WrapText(sign+" · "+hint+(layout||enhanced?"":"（本次未触发）"),12,layout||enhanced?Leaf:amber,M(0,2)));
                }
                detail.Children.Add(StyleKit.Left(MarginOf(icon,M(0,1,10)),line));
            }
            string badge=paired?(enhanced?TabletFamily(b!.color)+"协语":"普通组合"):"等待配对";
            var badgeView=Boxed(T(badge,12,enhanced?Leaf:Gray,true),enhanced?"#20463E":Fog,12);
            badgeView.Padding=M(10,3,10,3);
            var top=Pair(T("密文宣告",16,Snow,true),badgeView);top.Margin=M(0,0,0,9);
            if(a!=null)Description(a,layoutSign);
            if(a!=null&&b!=null)detail.Children.Add(new Border{Background=C("#37393E"),Height=1,Margin=M(0,9,0,9)});
            if(b!=null)Description(b,causeSign);
            string note=paired?"需有可选目标，命运所指和首领节点不能转化。":a?.group=="boss"?"「伤痕」只能搭配「空无」。":b?.group=="boss"?"「空无」只能搭配「伤痕」。":"请选择一块布局和一块本因。";
            var help=WrapText(note,11.5,textMuted,M(0,9,4));help.LineHeight=16;detail.Children.Add(help);
            if(paired&&a!.group=="normal"){
                var rules=WrapText("修辞按实物点选。挑战自然 3 起可能出现。",11.5,textMuted,M(0,3,4));rules.LineHeight=16;
                rules.ToolTip=string.Join("\n",TabletSigns.Value.Select(e=>e.name+" · "+e.desc));
                detail.Children.Add(rules);
            }
            UIElement footer;
            if(confirm&&owned){
                var ok=Pill("确认记录",()=>{
                    if(!confirm)return;
                    confirm=false;
                    if(!Catalog.Sami||!run.Bag.Any(g=>OwnedBoard(g,a!))||!run.Bag.Any(g=>OwnedBoard(g,b!)))return;
                    string first=a!.name,second=b!.name,ls=layoutSign,rs=causeSign;
                    Change(r=>{
                        if(!DeclareTotems(r,first,second,ls,rs))throw new InvalidOperationException("密文板已发生变化，请重新选择。");
                        layoutSign=causeSign="";
                    });
                    Say("已记录宣告 · "+first+" ＋ "+second+"。坍缩值请按游戏核对。");
                },true,true,29,12);
                footer=V(WrapText(layoutSign=="延续"?"保留"+a!.name+"，消耗"+b!.name+"。不调整坍缩值。":"消耗"+a!.name+"和"+b!.name+"各一块。不调整坍缩值。",12,amber,M(0,0,0,5)),
                    H(ok,Pill("取消",Refresh,false,true,29)));
            }else{
                var commit=Pill("记录宣告",()=>{if(owned){confirm=true;Draw();}},true,true,29,12);commit.IsEnabled=owned;
                string hint=owned?"仅记录本局消耗":!paired?"需要一组可用板":Qty(a!)==0&&Qty(b!)==0?"本局尚未录入这两块":"本局缺少"+(Qty(a!)==0?a!.name:b!.name);
                footer=Pair(T(hint,12,owned?Leaf:amber),commit);
            }
            var panel=Boxed(Area(top,Scroll(detail),MarginOf((FrameworkElement)footer,M(0,9))),bg,10,12);
            var grid=new Grid();
            void Column(UIElement child,double share){
                int i=grid.ColumnDefinitions.Count;
                grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(share,GridUnitType.Star)});
                Grid.SetColumn(child,i);grid.Children.Add(child);
            }
            Column(MarginOf((FrameworkElement)Picker("布局",locs,a,true),M(0,0,9)),30);
            Column(MarginOf((FrameworkElement)Picker("本因",causes,b,false),M(0,0,9)),30);
            Column(panel,40);
            root!.Child=Area(header,grid);
        }
        Draw();return root;
    }
}
