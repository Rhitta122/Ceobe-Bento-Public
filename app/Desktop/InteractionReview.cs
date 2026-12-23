using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Threading;

namespace Tide;

public sealed partial class Shell
{
    // Offscreen only. Exercise ButtonBase state changes without injecting desktop input,
    // opening any game window, starting the helper or touching a player's journal.
    sealed class KeyProbe:TraceButton {
        internal void Push(bool value)=>IsPressed=value;
        internal void Commit()=>OnClick();
    }
    static void ReviewInteraction(string dest,Action<bool,string> check){
        static void Advance(int ms){
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(ms)};
            timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};
            timer.Start();Dispatcher.PushFrame(frame);
        }
        static void PlaceAt(FrameworkElement x,int width,int height){
            x.Measure(new Size(width,height));x.Arrange(new Rect(0,0,width,height));x.UpdateLayout();
        }
        static IEnumerable<E> Find<E>(DependencyObject root) where E:DependencyObject{
            if(root is E e)yield return e;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
                foreach(var kid in Find<E>(VisualTreeHelper.GetChild(root,i)))yield return kid;
        }
        static void Hover(Button b,bool on)=>b.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,Environment.TickCount){
            RoutedEvent=on?Mouse.MouseEnterEvent:Mouse.MouseLeaveEvent});
        foreach(var topic in ExpeditionSkin.Keys){
            Catalog.Set(topic);ExpeditionSkin.SetResources(Application.Current);
            using var db=new Journal(Path.Combine(dest,topic),SeedExample);
            var shell=new Shell(db,true,true,true){ShowActivated=false,ShowInTaskbar=false};
            var root=(FrameworkElement)shell.Content;
            void Layout(int width,int height)=>PlaceAt(root,width,height);
            Button HomeKey()=>Find<Button>(root).Single(x=>AutomationProperties.GetName(x)=="进入探索地图");
            foreach(var size in new[]{(950,580),(1140,732),(1280,720),(1366,768),(1600,900),(1920,1080),(1024,768)}){
                Layout(size.Item1,size.Item2);
                var controls=Find<Button>(shell.page).Where(k=>k.IsVisible||k.ActualWidth>0).ToArray();
                var rects=controls.Select(b=>b.TransformToAncestor(root).TransformBounds(new Rect(new Point(),b.RenderSize))).ToArray();
                check(rects.Length>=9&&rects.All(r=>r.Left>=0&&r.Right<=size.Item1+.5&&r.Top>=0&&r.Bottom<size.Item2&&r.Height>=24&&r.Width>44),
                    $"首页按钮均可见 {size.Item1}×{size.Item2}");
                check(!rects.Where((r,i)=>rects.Skip(i+1).Any(x=>Rect.Intersect(r,x).Width>1&&Rect.Intersect(r,x).Height>1)).Any(),
                    $"按钮热区无重叠 {size.Item1}×{size.Item2}");
            }
            Layout(1366,768);
            var key=HomeKey();
            var face=(ContentPresenter)key.Template.FindName("face",key);
            var line=(Border)key.Template.FindName("sweep",key);
            var beam=(ScaleTransform)line.RenderTransform;
            var pos=key.TransformToAncestor(root).Transform(new Point());
            Hover(key,true);Advance(235);
            check(beam.ScaleX>.99&&key.TransformToAncestor(root).Transform(new Point())==pos,"悬停完成，点击区域不偏移");
            Hover(key,false);Hover(key,true);Hover(key,false);Advance(210);
            check(beam.ScaleX<.001&&((TranslateTransform)face.RenderTransform).Y==0,"快速移入移出复位");
            var pb=new KeyProbe{Template=key.Template,Content="进入探索地图",Height=50,Width=218,Background=C(shell.Skin.Tab)};
            int clicks=0;pb.Click+=(_,_)=>clicks++;
            PlaceAt(pb,218,50);
            var travel=(TranslateTransform)((ContentPresenter)pb.Template.FindName("face",pb)).RenderTransform;
            var confirm=(Border)pb.Template.FindName("confirm",pb);
            pb.Push(true);Advance(124);
            check(Transit.Animate?travel.Y>1.5:travel.Y==0,Transit.Animate?"按下位移到位":"系统减少动效时按压不移动");
            pb.Push(false);pb.Commit();
            if(Transit.Animate)check(confirm.HasAnimatedProperties,"单次触发确认反馈");
            for(int i=0;i<8;i++){pb.Push(true);pb.Push(false);pb.Commit();}
            Advance(300);
            check(clicks==9&&Math.Abs(travel.Y)<.001&&confirm.Opacity==0,"九次按压只触发九次，文字和确认层复位");
            pb.Push(true);pb.IsEnabled=false;Advance(160);
            check(travel.Y==0&&pb.Opacity<.6,"中途禁用不残留位移");
            pb.Push(false);pb.IsEnabled=true;Transit.Enabled=false;
            pb.Push(true);check(travel.Y==0,"关闭动画时按下无位移");
            pb.Push(false);pb.Commit();
            check(clicks==10&&travel.Y==0&&confirm.Opacity==0,"关闭动画仍正常执行");
            var peer=new ButtonAutomationPeer(key);
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)!).Invoke();Advance(200);
            check(!shell.OnHome&&shell.currentPage==0,"辅助功能调用进入地图");
            Layout(950,580);
            check(Find<Button>(shell.rail).All(k=>k.ActualWidth>0&&k.TransformToAncestor(root).TransformBounds(new Rect(new Point(),k.RenderSize)).Right<=951),"窄窗导航可用");
            shell.RestoreTransitions();
            // Test transitions through the same navigation functions used in live
            // mode. The demo never calls Show or registers a desktop hotkey.
            shell.testing=false;
            try{
                shell.OpenHome();Layout(1366,768);
                var enter=HomeKey();
                var glyphs=Find<System.Windows.Shapes.Path>(enter).Where(x=>x.RenderTransform is TranslateTransform).ToArray();
                check(glyphs.Length==1,"主入口单独移动箭头，保留文字和按钮坐标");
                Advance(390);
                var shine=(Border)enter.Template.FindName("shine",enter);
                var prism=(TranslateTransform)((TransformGroup)shine.RenderTransform).Children[1];
                var plate=Find<System.Windows.Shapes.Path>(enter).First(item=>item.RenderTransform is TransformGroup g&&g.Children.Count==1&&g.Children[0] is TranslateTransform);
                var edge=(TranslateTransform)((TransformGroup)plate.RenderTransform).Children[0];
                var crest=Find<System.Windows.Shapes.Path>(enter).Single(p=>p.RenderTransform is ScaleTransform);
                var relief=(ScaleTransform)crest.RenderTransform;
                Hover(enter,true);
                var track=(Canvas)enter.Template.FindName("glossTrack",enter);
                check(!track.IsHitTestVisible&&(!Transit.Animate||track.Clip!=null&&track.Clip.Bounds.Left>=enter.ActualWidth-158),"主入口扫光仅限右侧翼，避开标题");
                check(!shine.IsHitTestVisible&&prism.HasAnimatedProperties==Transit.Animate,"斜光按需启动且不拦截点击");
                Advance(265);
                check(edge.X==(Transit.Animate?-33:0),"色块与箭头反向联动");
                check(Math.Abs(relief.ScaleX-(Transit.Animate?1.055:1))<.001&&Math.Abs(relief.ScaleY-relief.ScaleX)<.001,"首页主题印记等比浮起");
                ((TraceButton)enter).SamplePress(true);Advance(115);
                check(Math.Abs(relief.ScaleX-(Transit.Animate ? .962 : 1))<.001,"按下时仅印记缩进");
                ((TraceButton)enter).SamplePress(false);Advance(250);
                check(((TranslateTransform)glyphs[0].RenderTransform).X==(Transit.Animate?7:0),"主入口悬停位移与系统动效一致");
                Hover(enter,false);
                Advance(185);check(relief.ScaleX==1&&relief.ScaleY==1,"移开后印记恢复原尺寸");
                check(prism.X<0&&track.Clip==null,"移开后扫光和裁剪层均复位");
                check(!shell.trace.IsHitTestVisible&&Find<WeatherPlate>(root).Count()==(Transit.Animate?1:0),"首页主题层按开关显示，确认层不拦截输入");
                shell.trace.Ping(new Point(500,300));
                shell.MainRoute();Layout(1366,768);
                check(shell.trace.HasAnimatedProperties==Transit.Animate&&Find<WeatherPlate>(root).Count()==0,"点击动效跨页保留，地图不加载环境动效");
                check(shell.page.Child.HasAnimatedProperties==Transit.Animate,"首页到地图转场");
                shell.Nav(5);Layout(1366,768);
                check(shell.selectedRail!=null&&AutomationProperties.GetName(shell.selectedRail)=="设置","底部导航同步选中");
                var travelBar=Find<Border>(shell.rail).Single(x=>x.Name=="SelectedSectionRule");
                check(!travelBar.IsHitTestVisible&&travelBar.ActualHeight>=1&&
                    Math.Abs(travelBar.ActualWidth-shell.selectedRail!.ActualWidth)<.1,"指示条覆盖选中入口且不拦截输入");
                check((travelBar.RenderTransform is TranslateTransform)==Transit.Animate,"底部指示条转移");
                for(int j=0;j<5;j++)shell.trace.Ping(new Point(560+j,300));
                Advance(53);
                check(!Transit.Animate||(shell.trace.Phase>0&&shell.trace.Phase<1&&shell.trace.Wipe>0&&shell.trace.Wipe<1),"连点反馈与切页光轨并行");
                shell.Nav(2);shell.Nav(0);Layout(950,580);Advance(405);
                check(shell.trace.Phase==1&&shell.trace.Wipe==1&&(shell.railTracker?.X??0)==0,"短时间连按后无光轨和指示条残留");
                shell.trace.Ping(new Point(700,180));shell.trace.Page(-1);
                shell.motion=false;shell.RestoreTransitions();
                check(shell.trace.Phase==1&&shell.trace.Wipe==1&&!shell.trace.HasAnimatedProperties,"中途关闭动效立即撤去点击和转场层");
                shell.motion=true;shell.RestoreTransitions();
                check(shell.page.Child.Opacity==1&&shell.selectedRail!=null&&AutomationProperties.GetName(shell.selectedRail)=="地图","快速跨页后地图复位");
                shell.Demo();Layout(1366,768);
                check(shell.previewHud&&shell.dockVisible,"首次显示预览浮栏");
                var deck=Find<TraceButton>(shell.page).Where(b=>dockOrder.Contains(AutomationProperties.GetName(b))).Take(7).ToArray();
                check(deck.Length==7&&deck.All(d=>d.Content is Grid{IsHitTestVisible:false}),"浮栏只动内部图标");
                var xs=deck.Select(b=>b.TranslatePoint(new Point(),root)).ToArray();
                foreach(var b in deck){Hover(b,true);Hover(b,false);}
                Hover(deck[3],true);Advance(255);
                double Tint(int index)=>((Grid)deck[index].Content).Children[1].Opacity;
                check(xs.SequenceEqual(deck.Select(b=>b.TranslatePoint(new Point(),root)))&&Tint(3)==1&&Tint(2)==0,"扫过七个图标后位置固定，仅停留项点亮");
                double RevealAt(int i)=>((ScaleTransform)((Grid)deck[i].Content).Children[1].Clip.Transform).ScaleX;
                check(RevealAt(3)==1&&RevealAt(2)==0,"浮栏只展开当前图标的裁剪层");
                Hover(deck[3],false);Advance(185);
                check(deck.All(b=>((ScaleTransform)((Grid)b.Content).Children[1].Clip.Transform).ScaleX==0),"离开后清除全部选中底色");
                check(deck.All(b=>((Grid)b.Content).Children[1].Opacity==0),"离开浮栏后还原全部图标");
                shell.TogglePanel("地图");Layout(1366,768);
                check(shell.lastLayer.StartsWith("地图."),"浮栏进入地图面板");
                shell.BackFromPreview();shell.BackFromPreview();Layout(1366,768);
                check(!shell.previewHud&&shell.currentPage==0,"关闭面板及预览后保留工作区");
            }finally{shell.testing=true;}
            check(shell.target==null&&shell.panel==null&&!shell.floating,"无外部窗口与游戏输入");
            shell.Close();
        }
    }
}
