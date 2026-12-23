namespace Tide;

public sealed partial class Shell
{
    Stage? confirmedMemo;
    bool NoteCue => db.Setting("notecue","1")=="1";
    void AcceptStageNote(Stage stage,Reading frame){
        if(frame.Ambiguous||frame.Map!=null||run.Done||!Catalog.Stages.Contains(stage))return;
        confirmedMemo=stage;
        sceneKey=MemoStage(stage);
    }
    Stage? MemoOnScreen(){
        if(run.Done)return null;
        if(previewHud)return run.Stage;
        return confirmedMemo is {} st && reading is {Ambiguous:false,Map:null} r &&
            r.Match?.id==st.id && run.StageId==st.id && autoPrev!="" ? st : null;
    }
    string MemoLine(Stage s){
        var key=MemoStage(s);
        try {
            var value=memoDrafts.TryGetValue(key,out var draft)?draft.text:ReadNote(key);
            return value.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
                .FirstOrDefault()??"";
        } catch(IOException){return "读取失败，请打开检查";}
          catch(UnauthorizedAccessException){return "没有读取权限";}
    }
    void EnterJournal(Stage st,bool hud){
        if(hud&&MemoOnScreen()?.id!=st.id){Say("关卡已变化，请重新确认。");return;}
        var key=MemoStage(st);
        if(hud){
            sceneKey=key;
            if(mode=="备忘录"){RefreshHud();return;}
            TogglePanel("备忘录");
        }else{
            noteKey=key;memoNextFloor=null;Nav(3);
        }
    }
    Button JournalCue(Stage stage,bool hud){
        var snippet=MemoLine(stage);
        bool saved=snippet.Length!=0;
        string caption=saved?"回看笔记":"写开荒笔记";
        var b=Named(B("",()=>EnterJournal(stage,hud),hud?Skin.Header:Skin.Tile,Ink,hud?36:44,null,10),"开荒笔记 · "+stage.Label);
        b.BorderThickness=new Thickness(3,0,0,0);
        b.BorderBrush=C(saved?Amber:Skin.Accent);
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        b.ToolTip=stage.Label+"  ·  "+(saved?"本机已有记录":"自动保存到本机");
        if(hud){b.Width=366;b.Margin=M(0,3,7,3);b.Focusable=false;}
        var title=H(FieldIcon(3,16,saved?Amber:Skin.Accent),T(caption,14,saved?Amber:Skin.Accent,true,M(8,0,14)));
        var summary=hud?stage.Label:saved?snippet:"记下开局站位、技能时机和容易漏掉的敌人";
        b.Content=Pair(StyleKit.Left(title,T(summary,13,hud?Ink:Sub)),T("›",20,Skin.Accent,true,M(8)));
        return b;
    }
    StackPanel JournalSettings(){
        var list=V(WrapText("识别到关卡后，按 "+hotkey+" 在浮栏打开笔记。普通与紧急作战分开保存，切换主题也会切换笔记本。",14,Sub),
            Rule(13),Pair(T("战前显示笔记入口",15,Ink,true),StateSwitch("战前显示笔记入口",NoteCue,()=>{
                db.Set("notecue",NoteCue?"0":"1");Nav(5);RefreshHud();
            })),Rule(13));
        var history=V();
        var notes=new List<(Stage stage,DateTime time)>();
        foreach(var st in Catalog.Stages){
            var file=db.NotePath(MemoStage(st));
            try{if(new FileInfo(file) is {Exists:true,Length:>0})notes.Add((st,File.GetLastWriteTimeUtc(file)));}
            catch(IOException){}catch(UnauthorizedAccessException){}
        }
        list.Children.Add(Pair(T($"本主题的关卡笔记    {notes.Count}",16,Ink,true),B("打开本地目录",()=>Folder(Path.Combine(db.Root,"笔记")))));
        if(notes.Count==0)list.Children.Add(WrapText("还没有开荒笔记。也可以在「关卡」页先选一关，写好第一次行动的计划。",14,Sub,M(0,14)));
        foreach(var entry in notes.OrderByDescending(q=>q.time)){
            var st=entry.stage;
            var btn=B("",()=>EnterJournal(st,false),Skin.Tile,Ink,46);
            btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            btn.Content=Pair(T(st.Label,14,Ink,true),T(entry.time.ToLocalTime().ToString("yyyy-MM-dd  HH:mm")+"     ›",13,Sub));
            history.Children.Add(MarginOf(btn,M(0,7,2)));
        }
        list.Children.Add(history);
        return list;
    }
}
