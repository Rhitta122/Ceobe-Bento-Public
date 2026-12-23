// SPDX-License-Identifier: AGPL-3.0-only
namespace Tide;

// No dependencies on the game atlas, the themed image cache or saved profiles.
internal sealed partial class AssetWindow
{
    static SolidColorBrush Ink(string hex){
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));b.Freeze();return b;
    }
    static readonly Brush Paper=Ink("#f3f7fb"), Quiet=Ink("#b4c5d3"), Night=Ink("#101b29"), Line=Ink("#344759");
    Brush accent=Paper;
    readonly TextBlock title=Label(25,Paper,true), detail=Label(14,Quiet), amount=Label(13,Quiet,true),
        hint=Label(13,Quiet),guide=Label(13,Quiet,true);
    readonly ProgressBar meter=new(){Height=5,BorderThickness=new Thickness(0),Background=Line,Maximum=1};
    readonly Button retry=new(), browse=new(), cancel=new(),close=new();
    static TextBlock Label(double size,Brush color,bool bold=false) => new(){
        FontSize=size,Foreground=color,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap
    };
    static T At<T>(Grid grid,T item,int row=0,int col=0)where T:UIElement{
        Grid.SetRow(item,row);Grid.SetColumn(item,col);grid.Children.Add(item);return item;
    }
    static void ActionStyle(Button b,string caption,Brush background,Brush text,double width,bool main=false){
        b.Content=caption;b.Width=width;b.Height=40;b.FontSize=14;b.FontWeight=FontWeights.SemiBold;
        b.Cursor=Cursors.Hand;b.Background=background;b.Foreground=text;
        var frame=new FrameworkElementFactory(typeof(Border));
        frame.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
        frame.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        var content=new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
        content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        frame.AppendChild(content);
        var tpl=new ControlTemplate(typeof(Button)){VisualTree=frame};
        var hover=new Trigger{Property=IsMouseOverProperty,Value=true};
        hover.Setters.Add(new Setter(Control.BackgroundProperty,main?Paper:Ink("#314962")));
        var focus=new Trigger{Property=IsKeyboardFocusedProperty,Value=true};
        focus.Setters.Add(new Setter(Control.BorderBrushProperty,Paper));
        frame.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Control.BorderBrushProperty));
        b.BorderBrush=background;
        var pressed=new Trigger{Property=Button.IsPressedProperty,Value=true};
        pressed.Setters.Add(new Setter(OpacityProperty,0.75));
        var disabled=new Trigger{Property=IsEnabledProperty,Value=false};
        disabled.Setters.Add(new Setter(OpacityProperty,0.54));
        tpl.Triggers.Add(hover);tpl.Triggers.Add(focus);tpl.Triggers.Add(pressed);tpl.Triggers.Add(disabled);
        b.Template=tpl;
    }

    void Compose(string theme,bool demo)
    {
        accent=Ink(theme switch{"sarkaz"=>"#ff967e","sui"=>"#f4ce80","blackflow"=>"#78e0c3",_=>"#63d9f2"});
        Title="小刻的肉鸽便当 · 准备素材";
        Background=Night;FontFamily=new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowActivated=false;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        var area=SystemParameters.WorkArea;
        var scale=Math.Min(1,Math.Min(area.Width/752,area.Height/382));
        Width=736*scale;Height=366*scale;
        var body=new Grid{Width=736,Height=366,Background=Night};
        body.RowDefinitions.Add(new RowDefinition{Height=new GridLength(54)});
        body.RowDefinitions.Add(new RowDefinition());
        var head=At(body,new Grid{Background=Ink("#162434")});
        head.MouseLeftButtonDown+=(_,e)=>{if(!close.IsMouseOver&&e.ButtonState==MouseButtonState.Pressed)DragMove();};
        At(head,new Border{Background=accent,Width=5,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,15,0,15)});
        var brand=At(head,Label(16,Paper,true));brand.Text="小刻的肉鸽便当";brand.Margin=new Thickness(22,0,0,0);
        var mode=At(head,Label(12,accent,true));mode.Margin=new Thickness(0,0,78,0);
        mode.HorizontalAlignment=HorizontalAlignment.Right;
        mode.Text=demo?"演示  /  仅限本机":offline?"严格离线":FirstAssets.Channel.Url.Length==0?"本机素材":"素材准备";
        ActionStyle(close,"✕",Brushes.Transparent,Paper,46);
        close.HorizontalAlignment=HorizontalAlignment.Right;close.Margin=new Thickness(0,0,7,0);
        close.ToolTip="退出启动";System.Windows.Automation.AutomationProperties.SetName(close,"退出启动");
        At(head,close);
        var canvas=At(body,new Grid(),1);
        canvas.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(236)});
        canvas.ColumnDefinitions.Add(new ColumnDefinition());
        At(canvas,new LunchDrawing(accent){ClipToBounds=true});
        var stamp=At(canvas,Label(11,Quiet,true));stamp.Text="C E O B E   /   B E N T O";
        stamp.HorizontalAlignment=HorizontalAlignment.Center;stamp.VerticalAlignment=VerticalAlignment.Bottom;
        stamp.Margin=new Thickness(0,0,0,23);
        var panel=At(canvas,new Grid{Margin=new Thickness(30,27,32,28)},0,1);
        foreach(var n in new[]{40,74,35,60,48})panel.RowDefinitions.Add(new RowDefinition{Height=new GridLength(n)});
        At(panel,title);
        detail.LineHeight=23;detail.VerticalAlignment=VerticalAlignment.Top;
        At(panel,new ScrollViewer{Content=detail,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(0,9,0,0)},1);
        var progress=At(panel,new Grid(),2);
        progress.ColumnDefinitions.Add(new ColumnDefinition());progress.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        guide.Foreground=accent;
        At(panel,guide,2);
        meter.Foreground=accent;At(progress,meter);
        amount.Margin=new Thickness(14,0,0,0);amount.FontFamily=new FontFamily("Consolas, Microsoft YaHei UI");
        At(progress,amount,0,1);
        hint.LineHeight=21;At(panel,hint,3);
        var controls=At(panel,new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Bottom},4);
        ActionStyle(browse,"选择本机目录  ›",accent,Night,164,true);
        ActionStyle(retry,"重新尝试",Ink("#273a4c"),Paper,112);
        ActionStyle(cancel,"停止准备",Ink("#273a4c"),Paper,112);
        retry.Margin=new Thickness(12,0,0,0);
        controls.Children.Add(browse);controls.Children.Add(retry);controls.Children.Add(cancel);
        At(body,new Border{BorderBrush=Line,BorderThickness=new Thickness(1),IsHitTestVisible=false}).SetValue(Grid.RowSpanProperty,2);
        Content=new Viewbox{Stretch=Stretch.Uniform,Child=body};
    }

    void Busy(bool importing)
    {
        title.Text=importing?"正在导入本机素材":"正在准备四主题素材";
        browse.Visibility=retry.Visibility=Visibility.Collapsed;
        cancel.Visibility=Visibility.Visible;cancel.IsEnabled=true;
        hint.Text=importing?"仅读取所选目录内匹配的图片，不会导入个人记录。":
            offline||FirstAssets.Channel.Url.Length==0?"本次仅在本机核对，完成后自动进入。":"优先复用本机图片，仅在缺少素材时下载。";
        guide.Visibility=Visibility.Collapsed;
        meter.Visibility=Visibility.Visible;
        UpdateProgress(new AssetProgress(0,0,"正在核对图鉴、识图资料和模型。"));
    }
    void UpdateProgress(AssetProgress p)
    {
        detail.Text=p.Done>0&&p.Done==p.Total&&p.Total<=10000?"图片已备齐，正在写入并复核。":p.Message;
        bool known=p.Total>0;
        meter.IsIndeterminate=!known&&SystemParameters.ClientAreaAnimation;
        var done=known?Math.Clamp(p.Done,0,p.Total):0;
        meter.Value=known?(double)done/p.Total:0;
        amount.Text=!known?"":p.Total>10000?$"{done/1048576d:0.0} / {p.Total/1048576d:0.0} MiB":$"{done:N0} / {p.Total:N0}";
    }
    void Failed(AssetResult result,bool stopped)
    {
        bool repair=!stopped&&result.Message.Contains("模型或程序资料");
        bool partial=!stopped&&result.Message.Contains("所选目录");
        bool countKnown=partial||result.Message.Contains("严格离线")||result.Message.Contains("未配置图片");
        title.Text=stopped?"已停止准备":repair?"本版资料不完整":
            countKnown&&result.Missing>0?(partial?$"所选目录还缺 {result.Missing:N0} 张图":$"还有 {result.Missing:N0} 张图待补齐"):"素材校验未完成";
        detail.Text=stopped?"已停止本次操作。可重新尝试，或选择本机目录补齐图片。":result.Message;
        meter.IsIndeterminate=false;meter.Visibility=Visibility.Hidden;amount.Text="";
        guide.Visibility=Visibility.Visible;
        guide.Text=repair?"请保留原目录和存档":"如何选择目录";
        hint.Text=repair?"图片导入无法修复缺损的模型或程序文件。\n请将同版本完整包解压到新目录。":
            "选择小刻文件夹，打开后能看到 data 和 vision。\n只补齐匹配的图片，不会覆盖存档。";
        cancel.Visibility=Visibility.Collapsed;
        browse.Visibility=repair?Visibility.Collapsed:Visibility.Visible;
        retry.Margin=new Thickness(repair?0:12,0,0,0);
        retry.Visibility=Visibility.Visible;
    }

    // Original geometric illustration. It must work with zero PNGs installed.
    sealed class LunchDrawing : FrameworkElement
    {
        readonly Brush color;
        internal LunchDrawing(Brush accent){color=accent;}
        protected override void OnRender(DrawingContext dc){
            void Draw(string path,Brush? fill,Brush? stroke=null,double width=1)=>
                dc.DrawGeometry(fill,stroke==null?null:new Pen(stroke,width){LineJoin=PenLineJoin.Round},Geometry.Parse(path));
            dc.DrawRectangle(Ink("#142637"),null,new Rect(0,0,236,312));
            Draw("M0,242 L236,64 V0 H0Z",Ink("#1a2e41"));
            for(int j=-6;j<14;j++)Draw($"M{j*31},0 l-157,312",null,Ink("#20384a"));
            dc.PushOpacity(0.18);
            dc.DrawEllipse(null,new Pen(color,1.5),new Point(116,151),94,94);
            Draw("M7,151 H229 M116,38 V265",null,color);
            dc.Pop();
            Draw("M38,203 L128,169 210,202 117,242Z",Ink("#0c1b2a"));
            Draw("M41,145 L114,119 195,144 123,179Z",Ink("#264158"),color,2);
            Draw("M41,145 L123,175 195,144 188,198 123,228 48,199Z",Ink("#193345"),color,2);
            Draw("M123,175 L195,144 188,198 123,228Z",Ink("#0f2433"),color,2);
            Draw("M46,179 L123,209 191,179 190,190 123,220 47,190Z",color);
            Draw("M52,149 Q60,129 80,131 Q90,112 104,121 Q118,98 134,124 Q158,112 164,135 Q179,133 183,149 L123,173Z",Paper);
            Draw("M95,111 L180,43 M116,110 L196,61",null,Ink("#ffce83"),5);
            Draw("M114,146 L127,140 142,146 128,153Z",Ink("#e48263"));
            Draw("M67,117 C44,93 91,88 72,64 M92,102 C73,82 111,78 94,53",null,color,2.5);
            Draw("M28,70 h12 m-6,-6 v12 M196,100 h16 m-8,-8 v16 M64,234 h10 m-5,-5 v10",null,Paper,1.6);
        }
    }
}
