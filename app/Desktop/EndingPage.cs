using static Tide.EndingBook;
using static Tide.EndingRoute;
using static Tide.V2;
namespace Tide;

public sealed partial class Shell {
    const int EndingIndex=8;
    int endingFocus=1;
    TextBlock? endingLine;
    void OpenEndings(int id=0,bool game=false){
        endingFocus=id>0?id:endingHit?.Options.FirstOrDefault()??SelectedGoals().FirstOrDefault();
        if(endingFocus<1||endingFocus>All.Length)endingFocus=1;
        if(game)TogglePanel("结局");else Nav(EndingIndex);
    }
    void EndingsRefresh(bool game){
        if(game)RefreshHud();else Nav(EndingIndex);
    }
    void WriteEnding(Action<Run> commit,bool game){
        if(run.Done||storyTrial!=null)return;
        routeOption=0;ResetEndingHit();
        Change(commit,!game);
        if(game&&mode=="结局")RefreshHud();
    }
    string EndingSummary(){
        if(run.Done)return "本局已结算　·　查看原计划";
        if(endingHit is {Specific:true}){
            if(Catalog.Topic=="blackflow"&&Active(run)&&(live??(floating&&!previewHud?null:run.Map)) is {} here){
                if(LunchCoach.ChainLocked(run))return "已保护证据，本战不能离开。先完成战斗，转层后重核资源。";
                if(LunchCoach.PursuitHere(run,here))return LunchCoach.PursuitNotice;
            }
            return endingHit.Label;
        }
        if(Catalog.Topic=="blackflow"&&Active(run)&&(live??(floating&&!previewHud?null:run.Map)) is {} map){
            var path=EndingRoute.Flow(run,map);
            if(path.Length>0)return path;
        }
        if(endingHit!=null)return endingHit.Label;
        if(SelectedGoals().Length==0)return "随缘探索　·　选择结局或查看前置条件";
        return Next(run,run.Floor);
    }
    FrameworkElement EndingBar(){
        var row=H();
        var ids=SelectedGoals();
        var tab=Named(B("结局  ›",()=>OpenEndings(),Skin.Tab,Skin.InkOnAccent,36,null,4),"选择结局");
        tab.Width=78;
        row.Children.Add(tab);
        foreach(var b in All){
            bool on=ids.Contains(b.Id);
            var key=Named(B(b.Title,()=>OpenEndings(b.Id),on?Skin.Banner:Skin.Surface,on?Skin.InkOnAccent:Skin.Light,36,null,3),"结局 · "+b.Title,b.Unlock+"\n"+b.Steps[0].Task);
            key.Content=H(MarginOf(StorySeal(b.Title,21,on?Skin.InkOnAccent:Skin.Accent,false),M(0,0,4)),
                T(b.Title,13,on?Skin.InkOnAccent:Skin.Light,true));
            key.Width=Math.Floor(534d/All.Length)-3;key.Margin=M(3);key.FontSize=13;
            key.BorderThickness=M(0,0,0,on?3:1);key.BorderBrush=C(on?Skin.Tab:Skin.Stroke);
            row.Children.Add(key);
        }
        return row;
    }
    UIElement WithEnding(UIElement map){
        endingLine=T(EndingSummary(),13,Skin.Light,true);endingLine.HorizontalAlignment=HorizontalAlignment.Left;
        var chip=Named(B("",()=>OpenEndings(),Skin.Surface,Skin.Light,32,null,8),"结局与连打");
        chip.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        chip.Background=ExpeditionSkin.Gradient(Skin.Canvas,Skin.Header,0);
        chip.BorderThickness=M(2,0,0,0);chip.BorderBrush=C(Alloy);chip.Padding=M(12,0,13,0);
        chip.Content=Left(T("结局  /  "+(SelectedGoals().Length==0?"自选":string.Join(" → ",SelectedGoals()))+"     ",13,Alloy,true),
                          Pair(endingLine,T("查看前置  ›",12,Skin.Second)));
        chip.Margin=M(0,0,0,5);
        var advisor=LunchKey(false);Inlay(advisor,true);
        advisor.Content=H(MarginOf(Skin.Emblem(16,Skin.InkOnAccent),M(0,0,6)),T("本局参谋",14,Skin.InkOnAccent,true));advisor.Margin=M(7,0,0,5);
        return Area(Pair(chip,advisor),map);
    }
    string BranchCaution(){
        var g=SelectedGoals();
        if(Catalog.Sami){
            if(g.Contains(3)&&g.Contains(4))return "三接四　先取无垠赠礼，进六层远见之构再出示邀约、打黄沙幻境拿流质。";
            if(g.Contains(2)&&g.Contains(3))return "二接三　尽早拿路网，五层底路可能覆盖戴盔事件。";
            return "一与二择一。可继续打三、四。取路网后记得核对下一层底路。";
        }
        if(Catalog.Sui)return "三与四择一。二接五先留 30 锭换隐蝶墨，再取追忆仪。入卷要给末狩留队伍。";
        if(Catalog.Sarkaz)return "三的方盒与四的莲瓣互斥。二层戴冠式别漏掉，五的铸钥可同时准备。";
        return "先选五层首领，再接三或四。救探险者会关掉探索树源的选项。";
    }
    FrameworkElement EndingPage(bool game){
        var list=V();var ids=SelectedGoals();
        bool edit=!run.Done&&storyTrial==null;
        void Focus(int id){endingFocus=id;EndingsRefresh(game);}
        void Back(){if(game)TogglePanel("结局");else MainRoute();}
        var head=Pair(H(MarginOf(Skin.Emblem(34,Skin.Accent),M(0,0,12)),
                V(Headline("结局路线",24,Skin.Light),Latin(Skin.Subtitle+"    /    ENDINGS",12,Skin.Second))),
                Choices(Named(Pill("仅提醒",()=>WriteEnding(r=>EndingRoute.Set(r,Array.Empty<int>(),true),game),Read(run)?.Quiet==true,true,34),"仅提醒"),
                    Pill(game?"收起":"回到地图",Back,true,true,34),Pill("首页",()=>{if(game)OpenPage(HomeIndex);else OpenHome();},false,true,34)));
        foreach(var s in All){
            bool planned=ids.Contains(s.Id),focus=endingFocus==s.Id;
            var key=Named(B("",()=>Focus(s.Id),focus?Skin.Banner:Skin.Tile,Skin.Light,60,null,12),"查看"+s.Title);
            key.HorizontalContentAlignment=HorizontalAlignment.Stretch;key.Margin=M(0,0,0,5);
            string ink=focus?Skin.InkOnAccent:Skin.Light;
            key.Content=Pair(Left(H(MarginOf(StorySeal(s.Title,41,focus?ink:Skin.Accent,true),M(0,0,9)),
                    MarginOf(Latin("0"+s.Id,14,focus?ink:Skin.Second),M(0,0,8))),T(s.Title,16,ink,true)),
                    T(planned?"已选 ✓":"›",13,focus?ink:Skin.Accent,true));
            key.ToolTip=s.Unlock+"\n"+s.Steps[0].Task;
            key.BorderThickness=M(planned?4:0,0);key.BorderBrush=C(Skin.Tab);list.Children.Add(key);
        }
        list.Children.Add(WrapText(BranchCaution(),13,Skin.Second,M(0,9,4)));
        list.Children.Add(WrapText("确认专属信物可自动加入路线。仅提醒会关闭自动加入。下一局重新选择。",12,Skin.Dim,M(0,9,3)));
        var branch=All[Math.Clamp(endingFocus,1,All.Length)-1];
        int id=branch.Id;
        var conflict=ids.Where(o=>EndingRoute.Pair(id,o)).ToArray();
        bool chosen=ids.Contains(id);
        var label=chosen?"移出路线":conflict.Length>0?"改走此线":"加入路线";
        var toggle=Named(B(label,()=>{
            var next=chosen?ids.Except(new[]{id}).ToArray():ids.Except(conflict).Append(id).ToArray();
            WriteEnding(r=>EndingRoute.Set(r,next,next.Length==0),game);
        },chosen?Skin.Tile:Skin.Tab,chosen?Skin.Light:Skin.InkOnAccent,38,null,15),label+" · "+branch.Title);
        toggle.IsEnabled=edit;
        var detail=V(Pair(Headline(branch.Title,23,Skin.Light),toggle),
            WrapText("解锁条件　"+branch.Unlock,14,Skin.Second,M(0,3)));
        if(Catalog.Topic=="blackflow"&&id==4)detail.Children.Add(SunGuide());
        if(Catalog.Sami&&id==4)
            detail.Children.Add(MarginOf(VariantKey(SamiVariants.Sand,game,"黄沙幻境　/　四向风沙与加固"),M(0,6)));
        if(conflict.Length>0)detail.Children.Add(WrapText("改线将移除 "+string.Join("、",conflict.Select(j=>All[j-1].Title))+"，其他目标保留。",13,Amber));
        string block=Block(run,branch);
        if(block!=""){detail.Children.Add(WrapText(block,13,Amber));if(!chosen)toggle.IsEnabled=false;}
        int progress=Progress(run,branch);
        if(chosen&&edit&&block==""&&LunchCoach.CounterFor(LunchCoach.Fork(run,LunchCoach.ForkInput.From(run)),id) is {} tactic){
            var first=WrapText("结局对策    /    "+tactic.Lead,15,Skin.Accent);first.FontWeight=FontWeights.Bold;
            first.Uid="结局对策 · 题头";
            var plan=WrapText(tactic.Detail,13,Skin.Light,M(0,4,0,0));plan.Uid="结局对策 · 说明";
            var tile=V(first,plan);
            if(tactic.Crew!="")tile.Children.Add(WrapText(tactic.Crew,13,Skin.Second,M(0,4,0,0)));
            detail.Children.Add(Boxed(tile,Skin.Tile,0,10,M(0,6,0,2),Skin.Accent));
        }
        bool atStage=chosen&&edit&&block==""&&progress<branch.Steps.Length&&LunchCoach.EndingScene(run,id)!=null;
        if(atStage)detail.Children.Add(WrapText("以下为路线记录。查关不会替你标记前置或领取信物。",13,Sub,M(0,5)));
        var marks=Read(run)?.Marks;
        for(int i=0;i<branch.Steps.Length;i++){
            int idx=i;var s=branch.Steps[i];var job=new Job(branch,i,s);
            bool done=i<progress,now=!atStage&&i==progress;
            string delay=now?Delay(run,job,run.Floor):"";
            bool marked=marks?.ContainsKey(job.Key)==true;
            bool routeItem=Catalog.Sami&&id==3&&i==0;
            string tag=marked?"撤回":done?"已核对":"完成这步";
            int stamp=Recorded(run,job.Key);
            var mark=Pill(tag,()=>WriteEnding(r=>EndingRoute.Mark(r,branch,idx,r.Floor),game),marked,true,28,9);
            mark.IsEnabled=edit&&(marked||chosen&&!done&&block=="")&&(!routeItem||marked||run.Floor is >=2 and <=4);
            mark.ToolTip=marked?"撤销这一步和后续手动标记。背包记录保留。":"仅在游戏中已经完成时标记。后面的步骤会覆盖之前的进度。";
            var strip=V(Pair(T((done?"✓  ":now?"◆  ":"◇  ")+(i+1)+"    "+s.Task,15,now?Skin.Accent:Skin.Light,true),mark),
                WrapText(s.Advice,13,Sub,M(0,2,4)));
            if(now&&delay.Length>0)strip.Children.Add(WrapText(delay,13,Amber,M(0,3)));
            if(routeItem&&chosen&&edit){
                int floor=SamiRoute.NetworkFloor(run);
                var picks=H(T("路网取得层    ",12,Sub));
                foreach(int f in new[]{2,3,4}){
                    var p=Pill(f+" 层",()=>WriteEnding(r=>{
                        if(SamiRoute.NetworkFloor(r)==f&&Recorded(r,"3.0")==f)EndingRoute.Mark(r,branch,0,f);
                        else {if(Recorded(r,"3.0")>=0)EndingRoute.Mark(r,branch,0,f);EndingRoute.Mark(r,branch,0,f);}
                    },game),floor==f,true,25,7);
                    picks.Children.Add(MarginOf(p,M(0,0,6)));
                }
                strip.Children.Add(MarginOf(picks,M(0,5)));
            }
            var piece=Boxed(IllustratedStep(s,strip),now?Skin.Tile:Skin.Surface,0,10,M(0,7,0,0));
            piece.BorderThickness=M(3,0);piece.BorderBrush=C(now?Skin.Tab:Skin.Stroke);detail.Children.Add(piece);
        }
        var columns=new Grid();
        columns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(.29,GridUnitType.Star)});
        columns.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(.71,GridUnitType.Star)});
        columns.Children.Add(Scroll(list));
        var sc=Scroll(detail);Grid.SetColumn(sc,1);sc.Margin=M(18,0,0,0);columns.Children.Add(sc);
        var frame=new Grid();
        var box=V(Pair(T("本局    "+Chain(run),16,Skin.Accent,true),JunctionKey(frame,game,"结局")),
            WrapText(EndingSummary(),13,Skin.Light,M(0,3,0)));
        var info=Boxed(box,Skin.Tile,0,10,M(0,12,0,12));
        var foot=WrapText(edit?"路线按首领顺序显示，前置可交叉完成。只有最后一个计入结算。看到选项不代表已提交，标记不会改动背包。":"当前为回看或试算，不能改动目标。",12,Skin.Dim,M(0,9));
        frame.Children.Add(Boxed(Area(V(head,info),columns,foot),Skin.Surface,0,16));
        return frame;
    }
}
