using System.Windows.Automation;
using K=System.Windows.Input.Key;
namespace Tide;

// This is a focus ring for inspecting a drawing in the desktop assistant.
// It never chooses a route or sends input to the client.
internal static class ExpeditionCursor
{
    internal static bool Tap(Point down,Point up)=>
        Math.Abs(down.X-up.X)<=SystemParameters.MinimumHorizontalDragDistance&&
        Math.Abs(down.Y-up.Y)<=SystemParameters.MinimumVerticalDragDistance;

    internal static int Step(Board b,int here,K key){
        if(b.nodes.Count==0)return -1;
        if(here<0||here>=b.nodes.Count)return Math.Max(0,b.nodes.FindIndex(n=>n.current));
        var n=b.nodes[here];
        bool horizontal=key is K.Left or K.Right;
        int sign=key is K.Left or K.Up?-1:1;
        int next=here;
        double best=double.PositiveInfinity;
        for(int i=0;i<b.nodes.Count;i++){
            var other=b.nodes[i];
            double dx=other.col-n.col,dy=other.row-n.row;
            double d=(horizontal?dx:dy)*sign;
            if(d<=0||!horizontal&&dx!=0)continue;
            double cost=horizontal?d*100+Math.Abs(dy):d;
            if(cost<best){best=cost;next=i;}
        }
        return next;
    }
    internal static void Bind(FrameworkElement view,Board b,Func<int> selected,Action<int> preview,Action<int> inspect,Func<bool> allowed){
        if(b.nodes.Count==0)return;
        view.Focusable=true;
        AutomationProperties.SetHelpText(view,"方向键浏览格位，回车查看。只在助手主窗口内操作。");
        int focus=-1;
        int Start()=>selected() is int i&&i>=0&&i<b.nodes.Count?i:Step(b,-1,K.Right);
        void PointAt(int n){
            focus=n;preview(n);view.InvalidateVisual();
            AutomationProperties.SetItemStatus(view,n<0?"":BoardView.Explain(b.nodes[n]));
        }
        view.GotKeyboardFocus+=(_,_)=>{if(allowed()&&Window.GetWindow(view) is Shell)PointAt(Start());};
        view.LostKeyboardFocus+=(_,_)=>{if(focus>=0)PointAt(-1);};
        view.PreviewMouseLeftButtonDown+=(_,_)=>{
            if(allowed()&&Window.GetWindow(view) is Shell shell&&shell.IsActive&&!view.IsKeyboardFocused)view.Focus();
        };
        view.PreviewKeyDown+=(_,e)=>{
            if(Keyboard.Modifiers!=ModifierKeys.None||!allowed()||Window.GetWindow(view) is not Shell)return;
            if(e.Key is K.Left or K.Right or K.Up or K.Down){
                int from=focus>=0?focus:Start();PointAt(Step(b,from,e.Key));e.Handled=true;
            }else if(e.Key==K.Enter&&focus>=0&&focus<b.nodes.Count){
                e.Handled=true;if(!e.IsRepeat)inspect(focus);
            }
        };
    }
}
