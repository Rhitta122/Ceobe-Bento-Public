using Microsoft.Win32;
using System.Windows.Controls.Primitives;

namespace Tide;

public sealed partial class Shell
{
    static string MemoTheme=>Catalog.Theme;
    Action? memoRefresh=null;
    bool memoShowParents=true;
    int? memoNextFloor;
    readonly Dictionary<string,(string original,string text)> memoDrafts=new();

    static string MemoFloor(int n)=>n==0?MemoTheme:Catalog.AreaName(n);
    static string MemoNode(int n,string node)=>node.Length==0?MemoFloor(n):MemoFloor(n)+" · "+node;
    static string MemoStage(Stage s)=>"关卡 · "+s.Label;
    static string MemoKind(Stage s)=>s.kind switch{
        "普通"=>"作战","紧急"=>"紧急作战","首领"=>"险路恶敌",
        _ when s.kind.StartsWith("事件",StringComparison.Ordinal)=>"不期而遇",
        _=>s.kind
    };

    void Folder(string path){
        if(testing)return;
        try{
            if(!Directory.Exists(path)){Say("目录不存在。"+path);return;}
            Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
        }catch(Exception ex){Say("无法打开目录。"+ex.Message);}
    }

    UIElement Notes(){
        if(noteKey.Length==0)noteKey=Scene();
        var refresh=memoRefresh;
        int? initial=memoNextFloor;
        memoNextFloor=null;
        return MemoBody(noteKey,initial,(next,floor)=>{
            noteKey=next;memoNextFloor=floor;
            if(refresh!=null)refresh();else Nav(3);
        });
    }
    // Keep popup navigation local even if the main window has a different note open.
    UIElement FloatingNotes(string initialKey,Action<UIElement> replace){
        void Switch(string next,int? hint)=>replace(MemoBody(next,hint,Switch));
        return MemoBody(string.IsNullOrWhiteSpace(initialKey)?Scene():initialKey,null,Switch);
    }
    // The v0.1 stage key follows the variant across floors. Node notes can be global or per floor.
    UIElement MemoBody(string key,int? initialFloor,Action<string,int?> navigate){
        string path=db.NotePath(key), dir=Path.GetDirectoryName(path)!;
        var floors=Enumerable.Range(0,Catalog.Names.Length).ToArray();
        var nodes=new[]{""}.Concat(Catalog.Types.Skip(1)).Concat(Catalog.Stages.Select(MemoKind)).Distinct().ToArray();
        Stage? stage=Catalog.Stages.FirstOrDefault(s=>MemoStage(s)==key);
        int floor=0;
        string node="";
        bool known=stage!=null;
        if(stage!=null){
            int preferred=initialFloor??run.Floor;
            floor=stage.floors.Contains(preferred)?preferred:stage.floors.Length==1?stage.floors[0]:0;
            node=MemoKind(stage);
        }else{
            foreach(int n in floors){
                var match=nodes.FirstOrDefault(x=>MemoNode(n,x)==key);
                if(match!=null){floor=n;node=match;known=true;break;}
            }
        }
        void Open(string next,int? nextFloor=null)=>navigate(next,nextFloor);
        var saved=T("自动保存到本机   ·   Markdown",12,Sub);
        string original="";
        bool failed=false;
        if(memoDrafts.TryGetValue(key,out var pending)){
            original=pending.original;
            saved.Text="草稿尚未保存，请继续编辑或导出";saved.Foreground=C(Red);
        }else{
            try{original=ReadNote(key);}
            catch(Exception ex){Track(Signal.NoteReadFailed,ex);failed=true;saved.Text="读取失败，请重新打开";saved.Foreground=C(Red);saved.ToolTip=ex.Message;}
        }
        var editor=Input(pending.text??original,key,true);
        editor.IsReadOnly=failed;editor.AcceptsTab=true;editor.FontSize=15;
        editor.FontFamily=new FontFamily("Cascadia Mono, Microsoft YaHei UI");
        editor.Background=Brushes.Transparent;editor.Foreground=C(Ink);editor.CaretBrush=C(Mint);
        editor.BorderThickness=M();editor.Padding=M(14,12,10,12);
        editor.VerticalContentAlignment=VerticalAlignment.Top;
        var hint=WrapText("在这里记下提醒、路线或作战思路…",15,Muted,M(14,10));
        hint.IsHitTestVisible=false;hint.VerticalAlignment=VerticalAlignment.Top;
        hint.Visibility=editor.Text.Length==0&&!failed?Visibility.Visible:Visibility.Collapsed;
        var writing=new Grid{Background=Brushes.Transparent};writing.Children.Add(editor);writing.Children.Add(hint);
        var focusBar=new Border{Width=2,Background=C(Line),HorizontalAlignment=HorizontalAlignment.Left,IsHitTestVisible=false};
        writing.Children.Add(focusBar);
        var letters=Latin(editor.Text.Length.ToString("N0")+"  字符",12,Skin.Ghost);
        letters.FontFamily=editor.FontFamily;
        editor.IsKeyboardFocusWithinChanged+=(_,_)=>{
            bool focus=editor.IsKeyboardFocusWithin;
            focusBar.Background=C(focus?Alloy:Line);
            if(focus&&!testing)Transit.From(focusBar,OpacityProperty,.3,1,163);
        };
        editor.TextChanged+=(_,_)=>{
            if(failed)return;
            string content=editor.Text;letters.Text=content.Length.ToString("N0")+"  字符";
            hint.Visibility=content.Length==0?Visibility.Visible:Visibility.Collapsed;
            try{
                string? backup=MemoWrite(path,original,content);
                original=content;memoDrafts.Remove(key);
                saved.Foreground=C(backup==null?Mint:Amber);
                saved.Text=backup==null?"已保存   "+DateTime.Now.ToString("HH:mm:ss"):"已保存，外部版本已另存";
                if(backup!=null){saved.ToolTip=backup;Say("外部修改已另存为 "+Path.GetFileName(backup));}
            }catch(Exception ex){
                Track(Signal.NoteWriteFailed,ex);memoDrafts[key]=(original,content);
                saved.Foreground=C(Red);saved.Text="保存失败，请导出草稿";saved.ToolTip=ex.Message;Say(ex.Message);
            }
        };
        var share=V2.Pill("分享",()=>MemoExport(editor,path));
        share.ToolTip="仅将当前笔记另存为 Markdown 文件，不包含上级内容";share.IsEnabled=!failed;
        var actions=H(share,V2.Pill("打开目录",()=>Folder(dir)),V2.Pill("当前场景",()=>Open(Scene()),true));
        var heading=FolioBanner(3,"备忘录","FIELD NOTES",actions,true);

        var fields=new UniformGrid{Columns=4,Rows=1,Margin=M(0,15,0,12)};
        void Field(string title,string value,string[] options,Action<int> action){
            var b=Pick(value,options,action);
            b.Content=Pair(T(value,13,Ink,true),I("\uE70D",11,Mint));
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Tag=new CornerRadius(0);
            b.IsEnabled=options.Length>1||title=="主题";b.ToolTip=value;
            fields.Children.Add(MarginOf(V(H(Latin((fields.Children.Count+1).ToString("00"),12,Alloy),T(title,12,Sub,false,M(7,0,0,0))),Gap(5),b),M(0,0,9)));
        }
        var details=Catalog.Stages.Where(s=>(floor==0||s.floors.Contains(floor))&&(node==""||MemoKind(s)==node)).ToArray();
        var floorLabels=floors.Select(n=>n==0?"全部层数":Catalog.Sami&&n>=6?Catalog.Names[n]:MemoFloor(n)+" · "+Catalog.Names[n]).ToArray();
        Field("主题",MemoTheme,new[]{MemoTheme},_=>Open(MemoTheme));
        Field("层数",floorLabels[floor],floorLabels,i=>Open(MemoFloor(i)));
        Field("节点",node==""?"全部节点":node,nodes.Select(v=>v==""?"全部节点":v).ToArray(),i=>Open(MemoNode(floor,nodes[i])));
        Field("详情",stage?.Label??(known?"未指定":key),new[]{"未指定"}.Concat(details.Select(s=>s.Label)).ToArray(),
            i=>Open(i==0?MemoNode(floor,node):MemoStage(details[i-1]),floor));

        var parents=new List<string>();
        if(known){
            parents.Add(MemoTheme);
            if(floor>0)parents.Add(MemoFloor(floor));
            if(node!=""){parents.Add(MemoNode(0,node));parents.Add(MemoNode(floor,node));}
        }
        var ancestors=parents.Distinct().Where(s=>s!=key).ToArray();
        var toggle=new CheckBox{Content="显示上级内容",IsChecked=memoShowParents,IsEnabled=ancestors.Length>0,
            Foreground=C(Sub),FontSize=13,VerticalAlignment=VerticalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
        var memoTitle=StyleKit.Left(new Border{Width=3,Height=16,Background=C(Mint),Margin=M(0,0,9)},T(key,15,Ink,true));
        var top=V(heading,fields,Pair(memoTitle,toggle));
        var preview=V();
        foreach(string parent in ancestors){
            string text;
            try{text=ReadNote(parent);}catch(Exception){text="上级笔记暂时无法读取。";}
            if(string.IsNullOrWhiteSpace(text))continue;
            string p=parent;
            var label=B(p,()=>Open(p),"Transparent",Mint,23,null,0);
            label.HorizontalAlignment=HorizontalAlignment.Left;label.ToolTip="打开这条上级笔记";
            preview.Children.Add(label);preview.Children.Add(WrapText(text,13,Sub,M(0,1,0,5)));
        }
        if(preview.Children.Count==0)preview.Children.Add(T("暂无上级笔记",12,Muted));
        var readOnly=Scroll(preview);readOnly.MaxHeight=70;
        var upper=Boxed(readOnly,"#A4213840",0,0,M(0,9,0,2));upper.Padding=M(12,6,9,6);
        void UpdateParents(){upper.Visibility=ancestors.Length>0&&memoShowParents?Visibility.Visible:Visibility.Collapsed;}
        toggle.Click+=(_,_)=>{memoShowParents=toggle.IsChecked==true;UpdateParents();};UpdateParents();
        top.Children.Add(upper);top.Children.Add(Gap(9));
        var files=new List<string>();
        try{files.AddRange(Directory.GetFiles(dir,"*.md").Select(f=>Path.GetFileNameWithoutExtension(f)).OrderBy(f=>f));}
        catch(Exception ex){Say("无法列出笔记。"+ex.Message);}
        files.AddRange(memoDrafts.Keys.Except(files).ToArray());
        var browse=Pick("本地笔记",files,i=>Open(files[i]),112);browse.IsEnabled=files.Count>0;
        var footer=V(Gap(9),Pair(H(I("\uE74E",13,Alloy),MarginOf(saved,M(8))),H(letters,MarginOf(browse,M(16)))));
        return Lacquer(Area(top,LedgerBackdrop(writing,185,true),footer),13);
    }

    // Replace atomically and check the displaced file itself so edits made during a save are retained.
    static string? MemoWrite(string path,string original,string content){
        string uid=Guid.NewGuid().ToString("N");
        string temp=Path.Combine(Path.GetDirectoryName(path)!,"."+uid+".tmp");
        try{
            File.WriteAllText(temp,content,new UTF8Encoding(false));
            if(!File.Exists(path)){File.Move(temp,path);return null;}
            string backup=path[..^3]+" - 外部版本 "+DateTime.Now.ToString("yyyyMMddHHmmssfff")+"-"+uid[..6]+".md";
            File.Replace(temp,path,backup);
            try{
                string previous=File.ReadAllText(backup);
                if(previous==original||previous==content){File.Delete(backup);return null;}
            }catch(IOException){}catch(UnauthorizedAccessException){}
            return backup;
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    void MemoExport(TextBox editor,string path){
        var dialog=new SaveFileDialog{Title="分享当前笔记 · 保存到本机",Filter="Markdown 文档|*.md",DefaultExt=".md",
            FileName=Path.GetFileNameWithoutExtension(path)+" - 分享.md",OverwritePrompt=true};
        if(dialog.ShowDialog(Window.GetWindow(editor)??this)!=true)return;
        try{
            if(string.Equals(Path.GetFullPath(dialog.FileName),Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase)){
                Say("请另选一个文件名，保留原笔记。");return;
            }
            File.WriteAllText(dialog.FileName,editor.Text,new UTF8Encoding(false));
            Say("已导出当前笔记到 "+dialog.FileName);
        }catch(Exception ex){Say("导出笔记失败。"+ex.Message);}
    }
}
