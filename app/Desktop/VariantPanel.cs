using static Tide.V2;
using I=Tide.IceIntel;
using VPlan=Tide.SamiVariants;
namespace Tide;

public sealed partial class Shell {
    const int VariantIndex=9;
    VPlan? deskVariant,gameVariant;
    int variantOrigin=1;
    void ClearVariants(){deskVariant=gameVariant=null;lastVariantSample=null;cacheId="";variantOrigin=1;variantStage="";if(mode=="变局")mode="";}
    string LiveVariant(){
        if(!Catalog.Sami||run.Done)return "";
        if(iceMark is {Confirmed:true} mark&&VPlan.Find(mark.Stage.id)!=null)return mark.Stage.id;
        if(variantStage!="")return variantStage;
        if(endingHit is {Specific:true,Signal:"变化" or "出示视界邀约" or "黄沙幻境"})return VPlan.Sand;
        return "";
    }
    void OpenVariants(string id,bool game){
        if(!Catalog.Sami||VPlan.Find(id)==null||I.Find(id) is not {} stage)return;
        if(game){
            if(gameVariant?.Stage.id!=id)gameVariant=new(stage);
            mode="变局";RefreshHud();
        }else{
            variantOrigin=currentPage==EndingIndex?EndingIndex:1;
            if(deskVariant?.Stage.id!=id)deskVariant=new(stage);
            if(gameVariant is {Seen:true} live)deskVariant.SyncFrom(live);
            Nav(VariantIndex);
        }
    }
    FrameworkElement VariantKey(string id,bool game,string text,Action? first=null){
        var b=Named(B(text,()=>{first?.Invoke();OpenVariants(id,game);},Skin.Tab,Skin.InkOnAccent,32,null,10),"分支打法 "+id);
        b.Focusable=false;b.FontSize=13;return b;
    }
    FrameworkElement VariantPage(VPlan model,bool game){
        var root=new Border{Background=C(Skin.Surface),Padding=M(17,14,17,14)};
        var stage=model.Stage;
        string feedback="";
        void Back(){
            if(game){mode="";RefreshHud();}
            else Nav(variantOrigin);
        }
        void Route(){
            if(game){ArmIce(stage);if(iceMark?.Stage.id!=stage.id)iceMark=IceBookmark.Default(stage);mode="推演";RefreshHud();}
            else{selectedStage=Catalog.Stages.First(t=>t.id==stage.id);labStage=stage.id;Nav(1);}
        }
        void Draw(){
            Button ActionKey(string label,string name,Action click,bool on=false,int height=30){
                var btn=Named(Pill(label,click,on,true,height,10),name);
                btn.FontSize=13;return btn;
            }
            void Saved(){feedback="";SaveVariantManual(model);Draw();}
            var head=Pair(H(Headline(stage.name,23,Skin.Light),T("    /    "+model.Rule.Key,16,Skin.Accent,true),
                T("    "+stage.kind,13,Skin.Dim)),
                H(ActionKey(model.Paused?"继续识别":"暂停识别","切换分支识别",()=>{
                    model.Paused=!model.Paused;model.BreakSequence();
                    if(!game&&gameVariant!=null&&!model.Paused)model.SyncFrom(gameVariant);
                    Draw();
                  },model.Paused),
                  ActionKey("恢复自动","恢复自动",()=>{model.Follow();if(!game&&gameVariant!=null)model.SyncFrom(gameVariant);Draw();},!model.Paused&&!model.Locked),
                  ActionKey("上次手选","上次手选",()=>{RecallVariant(model);feedback=model.Locked?"已调回上次手选":"本关暂无手选记录";Draw();}),
                  ActionKey("重置","重置分支",()=>{model.Reset();feedback="";Draw();}),
                  ActionKey("行进预览","分支行进预览",Route),
                  ActionKey(game?"收起":variantOrigin==EndingIndex?"返回结局":"返回关卡","退出分支",Back,true)));
            FrameworkElement Options(VPlan.Choice choice,bool secondary){
                var line=H();
                bool held=secondary?model.ManualExtra:model.ManualFirst;
                bool guided=model.Seen&&(secondary?model.AutoExtra:model.AutoFirst)>=0&&!held;
                var cap=T(choice.Title+(held?" · 手选":guided?" · 已识别":""),13,held?Amber:Skin.Second,true);cap.Width=138;line.Children.Add(cap);
                int selected=secondary?model.Extra:model.First;
                for(int index=-1;index<choice.Options.Length;index++){
                    int at=index;
                    string title=at<0?"自动":choice.Options[at];
                    line.Children.Add(ActionKey(title,choice.Title+" "+title,()=>{model.Choose(secondary,at);Saved();},at==selected,33));
                }
                line.Margin=M(0,6,0,0);return line;
            }
            var top=V(head,WrapText(model.Rule.Look,13,Skin.Second,M(0,5)),Options(model.Rule.First,false));
            if(model.Rule.Extra is {} extra)top.Children.Add(Options(extra,true));
            top.Margin=M(0,0,0,12);
            var grid=new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(56,GridUnitType.Star)});
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(44,GridUnitType.Star)});
            FrameworkElement map=VariantDiagram(model,Saved);
            var under=V();
            if(model.Storm){
                var tools=H(ActionKey("标记破墙","标记破墙",()=>{model.EditFixed=false;Draw();},!model.EditFixed),
                            ActionKey("标记加固","标记加固",()=>{model.EditFixed=true;Draw();},model.EditFixed),
                            T("   已加固 "+model.Fixed.Count+" / 2",12,Skin.Accent,true));
                under.Children.Add(tools);
                under.Children.Add(WrapText(model.EditFixed?(model.Fixed.Count==2?"两套已用完，点「固」可撤回。":"点墙记为已加固，再点撤回。已破墙须先还原。"):
                    "点墙标记破损，再点恢复。数字表示建议加固顺序。",12,Skin.Second,M(0,4)));
            }
            var legend=WrapText(model.Storm?"青色为背风格，深青色已有加固。灰色不保证挡风。":"标记按所选情况展示，问号表示尚未确认的位置。",12,Skin.Second,M(0,4));
            under.Children.Add(legend);
            var mapArea=Area(Pair(T("地形推演",15,Skin.Light,true),T("左下 A1   ·   红进蓝出",12,Skin.Dim)),map,under);
            grid.Children.Add(Boxed(mapArea,"#0E1A24",0,13,M(0,0,12)));
            var rail=V();
            foreach(var tip in model.Tips){
                var piece=V(T(tip.Title,15,Skin.Light,true),WrapText(tip.Body,13,Skin.Second,M(0,4)));
                var card=Boxed(piece,Skin.Tile,0,11,M(0,0,4,7));
                card.BorderThickness=M(3,0);card.BorderBrush=C(tip.Title.StartsWith("0")?Amber:Skin.Tab);
                rail.Children.Add(card);
            }
            var summary=T(model.Brief,14,Skin.Accent,true,M(0,0,0,9));
            var notes=Area(summary,Scroll(rail));Grid.SetColumn(notes,1);grid.Children.Add(notes);
            string status=model.Paused?"识别已暂停":!autoScan?"窗口自动读取已关闭":model.Seen?model.Evidence:"等待对应战斗画面";
            var info=WrapText(feedback!=""?feedback:status+"   /   "+(model.Locked?"手选优先，已在本机保存。点「恢复自动」解除锁定。":"连续画面一致才更新。手选只锁定对应项，新战斗可调回上次手选。"),12,Skin.Second,M(0,8));
            FrameworkElement foot=info;
            if(game&&model.Rule.Key is not("气流" or "密语仪")){
                var record=ActionKey("记住特征","记住分支特征",()=>{feedback=RememberReference(model);Draw();});
                record.ToolTip="手选后点此记住当前局部色差，供以后比对。黄沙只记录支援。不会保存截图。";
                var clear=ActionKey("清除特征","清除分支特征",()=>{feedback=RememberReference(model,true);Draw();});
                clear.ToolTip="只清除此关的画面特征，保留手选记录。";
                foot=Pair(info,H(record,clear));
            }
            root.Child=Area(top,grid,foot);
        }
        Draw();return root;
    }
    FrameworkElement VariantDiagram(VPlan plan,Action redraw){
        var layout=plan.Stage.Terrain;
        int rows=layout.grid.Length,cols=layout.grid[0].Length;
        const double step=47;
        var canvas=new Canvas{Width=step*(cols+.65),Height=step*(rows+.65)};
        void Put(FrameworkElement child,double x,double y,double w=43,double h=43){
            child.Height=h;child.Width=w;Canvas.SetLeft(child,x);Canvas.SetTop(child,y);canvas.Children.Add(child);
        }
        TextBlock Center(string value,double size,string color){
            var t=T(value,size,color,true);t.TextAlignment=TextAlignment.Center;return t;
        }
        for(int col=0;col<cols;col++)Put(Center((col+1).ToString(),15,Skin.Dim),col*step+27,step*rows+3,43,24);
        for(int row=0;row<rows;row++){
            double top=(rows-1-row)*step;
            Put(Center(((char)('A'+row)).ToString(),16,Skin.Dim),0,top+11,23,28);
            for(int col=0;col<cols;col++){
                string k=VPlan.Key(row,col);
                var tile=layout.Tile(new[]{row,col});
                string value=tile switch{'S'=>"入",'E'=>"出",'H' or 'h'=>"高",'+' or 'g'=>"地",'O'=>"坑",_=>""};
                string bg=tile switch{'S'=>"#8A3941",'E'=>"#2066A1",'H' or 'h'=>"#394F60",'+' or 'g'=>"#263946",'.'=>"#1D303E",_=>"#111F2B"};
                string color=tile is 'S' or 'E'?Skin.Light:"#96ADBB";
                string hint=k;
                bool wall=plan.Storm&&VPlan.Walls.Contains(k);
                if(plan.Pins.TryGetValue(k,out var p)){
                    value=p.Icon;hint+="  "+p.Meaning;
                    (bg,color)=p.Tone switch{
                        "cool"=>("#136479","#E2FBFF"),"solid"=>("#107465","#F1FFFA"),
                        "lee"=>("#6AD9E4","#092735"),"hot"=>("#FFD05A","#251704"),
                        "off"=>("#4D3942","#FC9290"),_=>("#855634","#FFFFE4")};
                }
                FrameworkElement cell;
                if(wall){
                    bool held=(plan.Held&(1<<Array.IndexOf(VPlan.Walls,k)))!=0;
                    var button=Named(B("",()=>{plan.ChooseWall(k);redraw();},bg,color,43,null,0),"结构 "+k,hint+(held?" · 手选锁定":""));
                    button.Content=V(Center(value,17,color),Center(k+(held?" 手":""),11,color));button.Focusable=false;
                    cell=button;
                }else{
                    var label=Center(value,15,color);label.VerticalAlignment=VerticalAlignment.Center;
                    cell=Boxed(label,bg,0);cell.ToolTip=hint;
                }
                Put(cell,col*step+27,top);
            }
        }
        return new Viewbox{Child=canvas,Stretch=Stretch.Uniform,Margin=M(0,9,0,6)};
    }
}
