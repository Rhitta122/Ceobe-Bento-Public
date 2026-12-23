using static Tide.V2;
using BG=Tide.BossGuide;
namespace Tide;
public sealed partial class Shell {
    static readonly string[] AmiyaNames={"阿米娅","近卫阿米娅","医疗阿米娅"};
    // This is a correction to the operator the player already owns. Keep
    // rank, team membership, temporary absence and the existing bearer slot.
    static bool SetCoachForm(Run r,string next){
        if(r.Done||!AmiyaNames.Contains(next)||!BG.Actors.ContainsKey(next))return false;
        bool Same(string s)=>BG.Identity(BG.Canon(s))=="阿米娅";
        var old=BG.Members(r).FirstOrDefault(Same);
        if(old==null||old==next)return false;
        var cfg=r.Sarkaz;
        var environment=cfg==null?null:new SarkazEffects(r,r.Floor);
        bool verified=environment!=null&&cfg!.ConfirmedBearers!=""&&
            cfg.ConfirmedBearers==SarkazBearers.Stamp(environment,SarkazBearers.Members(r,environment));
        int elite=BG.Rank(r,old);
        void Convert(List<string> list){
            int i=list.FindIndex(Same);
            if(i<0)return;
            list.RemoveAll(Same);list.Insert(i,next);
        }
        Convert(r.Roster);Convert(r.Team);
        foreach(var key in AmiyaNames)r.Elite.Remove(key);
        BG.SetRank(r,next,elite);
        if(cfg!=null){
            Convert(cfg.Bearers);
            if(verified)cfg.ConfirmedBearers=SarkazBearers.Stamp(environment!,SarkazBearers.Members(r,environment!));
        }
        return true;
    }
    static void CoachDrop(Run r,string name){
        if(r.Done)return;
        bool Same(string n)=>BG.Identity(BG.Canon(n))==BG.Identity(name);
        r.Team.RemoveAll(Same);r.Roster.RemoveAll(Same);BG.TrimState(r);
        r.Garden?.InScroll.RemoveAll(Same);r.Garden?.Guests.RemoveAll(Same);r.Garden?.Away.RemoveAll(Same);
        if(r.SamiScouts!=null){
            r.SamiScouts.Remove(BG.Identity(BG.Canon(name)));
            if(r.SamiScouts.Count==0)r.SamiScouts=null;
        }
        if(r.Sarkaz is SarkazRun cfg){
            cfg.Away.RemoveAll(Same);
            if(cfg.Bearers.RemoveAll(Same)>0)cfg.ConfirmedBearers="";
        }
        r.Log("从本局移除 · "+name);
    }
    static bool CoachAdd(Run r,string name,bool team=false){
        name=BG.Canon(name);
        if(r.Done||!BG.Actors.ContainsKey(name)||team&&BG.Away(r,name))return false;
        bool Same(string n)=>BG.Identity(BG.Canon(n))==BG.Identity(name);
        if(BG.Members(r).Any(n=>n!=name&&Same(n)))return false;
        if(!r.Roster.Any(Same))r.Roster.Add(name);
        if(team&&!r.Team.Any(Same))r.Team.Add(name);
        return true;
    }
    void CoachPut(bool game,IEnumerable<string> raw,bool team=false,bool replace=false){
        var names=raw.Select(BG.Canon).Distinct().ToArray();
        if(names.Length==0||run.Done)return;
        var invalid=names.Where(n=>!BG.Actors.ContainsKey(n)).ToArray();
        if(invalid.Length>0){
            coachNote="请核对姓名  ·  "+CoachJoin(invalid);OpenCoach(game,1);return;
        }
        var conflict=names.GroupBy(BG.Identity).FirstOrDefault(g=>g.Count()>1)??
            BG.Members(run).Concat(names).Distinct().GroupBy(BG.Identity)
                .FirstOrDefault(g=>g.Count()>1&&(!replace||g.Key!="阿米娅"));
        if(conflict!=null){
            coachNote="一人只留一种形态，可在已招名单里切换  ·  "+CoachJoin(conflict);
            OpenCoach(game,1);return;
        }
        if(team&&names.Any(n=>BG.Away(run,n))){
            coachNote=(Catalog.Sui?"暂离  ·  ":"侦察中  ·  ")+CoachJoin(names.Where(n=>BG.Away(run,n)))+"。请先在本局干员中确认归队。";
            OpenCoach(game,1);return;
        }
        if(replace&&(!team||!coachReplace))return;
        coachNote=(replace?"已核对编队  ·  ":team?"加入编队  ·  ":"本局已招  ·  ")+CoachJoin(names);
        coachSearch="";coachReplace=false;
        Change(r=>{
            if(replace){
                foreach(string form in names.Where(AmiyaNames.Contains))SetCoachForm(r,form);
                foreach(string former in r.Team){
                    if(!r.Roster.Any(n=>BG.Identity(BG.Canon(n))==BG.Identity(BG.Canon(former))))r.Roster.Add(former);
                }
                r.Team.Clear();
                coachTeam=true;
                foreach(string key in coachInbox.Where(p=>p.Value=="编队").Select(p=>p.Key).ToArray())coachInbox.Remove(key);
                coachSquad=Array.Empty<string>();
            }
            foreach(var name in names){CoachAdd(r,name,team);coachInbox.Remove(name);}
            r.Log(coachNote);
        },!game);
    }
    UIElement CoachRoster(bool game,string[] names){
        var input=Input(coachSearch,"输入姓名，多个以空格或顿号分隔");
        input.MaxLength=360;input.TextChanged+=(_,_)=>coachSearch=input.Text;
        bool editing=coachReplace;
        var add=editing?Pill("取消校对",()=>{coachSearch=coachNote="";coachReplace=false;OpenCoach(game,1);},false,true,36):
            Pill("记为已招",()=>CoachPut(game,BG.Split(input.Text)),true,true,36);
        var equip=Pill(editing?"确认编队":"加入编队",()=>CoachPut(game,BG.Split(input.Text),true,editing),editing,true,36);
        add.IsEnabled=equip.IsEnabled=!run.Done;input.IsReadOnly=run.Done;
        input.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter&&!editing){CoachPut(game,BG.Split(input.Text));e.Handled=true;}};
        void Wipe(){coachInbox.Clear();coachSquad=Array.Empty<string>();coachNote="";OpenCoach(game,1);}
        var candidates=new WrapPanel();var reserve=new WrapPanel();
        foreach(var entry in coachInbox){
            bool squad=entry.Value=="编队";
            var btn=Pill("+ "+entry.Key,()=>CoachPut(game,new[]{entry.Key},squad),false,true,27,7);
            btn.ToolTip=entry.Value+(squad?" · 点选确认本局已招并加入编队":" · 仅记为已招，请自行校对精英阶段");
            btn.Margin=M(0,2,4,2);(squad?candidates:reserve).Children.Add(btn);
        }
        var body=V();
        if(coachNote!="")body.Children.Add(WrapText(coachNote,12,Amber,M(1,1,0,6)));
        var batch=coachSquad;
        bool readyBatch=batch.Length>=2&&!batch.ToHashSet().SetEquals(run.Team.Select(BG.Canon));
        if(!editing&&(coachInbox.Count>0||readyBatch)&&!run.Done){
            var buttons=H(Pill("清空候选",Wipe,false,true,26,7));
            if(readyBatch)buttons.Children.Add(Pill("校对整队 "+batch.Length+" 人",()=>{
                // The button confirms this visible snapshot only. Never use
                // the most recent background result in place of its contents.
                coachSearch=string.Join(" ",batch);coachReplace=true;coachNote="";OpenCoach(game,1);
            },true,true,26,8));
            var card=V(Pair(CoachLabel(candidates.Children.Count==0?"识别候选":"识别候选  ·  点名字单独加入编队",Mint,13),buttons),candidates);
            if(readyBatch){
                if(batch.Any(AmiyaNames.Contains))card.Children.Add(WrapText("请核对阿米娅的职业。只写「阿米娅」按术师处理，校对整队时可改为「近卫阿米娅」或「医疗阿米娅」。",12,Amber,M(0,4)));
                card.Children.Add(WrapText("本次编队  ·  "+CoachJoin(batch),12,Ink,M(0,5,0,0)));
                if(coachExpected is int cap&&cap!=batch.Length)
                    card.Children.Add(WrapText($"画面显示 {cap} 人，读到 {batch.Length} 人。请把鼠标移出姓名后重读，或点「校对整队」修改。",12,Amber,M(0,4,0,0)));
                else if(coachExpected==null&&coachStrips is int count&&count>batch.Length)
                    card.Children.Add(WrapText($"约有 {count} 张名牌，只读到 {batch.Length} 人。请核对缺少的名字，再替换上场名单。",12,Amber,M(0,4,0,0)));
            }
            if(reserve.Children.Count>0){
                card.Children.Add(WrapText("点选以下名字只记已招，进阶与否请自行核对",12,Sub,M(0,4,0,2)));
                card.Children.Add(reserve);
            }
            body.Children.Add(CoachStrip(card,true));
        }
        if(editing){
            var list=WrapText("",13,Ink,M(0,4));
            var bench=WrapText("",12,Amber,M(0,1));
            var formWarning=WrapText("",12,Amber,M(0,1));
            void Update(){
                var review=BG.Split(input.Text).Select(BG.Canon).Distinct().ToArray();
                equip.IsEnabled=review.Length>0&&!run.Done;
                list.Text="将上场 "+review.Length+" 人  ·  "+CoachJoin(review,"空名单不能覆盖编队");
                var form=review.FirstOrDefault(AmiyaNames.Contains);
                formWarning.Text=form!=null&&names.Any(n=>AmiyaNames.Contains(n)&&n!=form)
                    ?"同步切换形态  ·  "+(form=="阿米娅"?"术师阿米娅":form)+"，保留已记的精英等级":"";
                formWarning.Visibility=formWarning.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
                bench.Text="转为替补  ·  "+CoachJoin(run.Team.Select(BG.Canon).Where(n=>!review.Any(x=>BG.Identity(x)==BG.Identity(n))),"无");
            }
            Update();input.TextChanged+=(_,_)=>Update();
            body.Children.Add(CoachStrip(V(CoachLabel("确认前请补上漏读的人，删去误识别的人。",Mint,13),list,bench,formWarning),true));
        }
        var summary=Pair(CoachLabel($"本局已招  {names.Length}    /    已编队  {run.Team.Count}",Ink,14),
            H(Pill("看打法",()=>OpenCoach(game)),Pill("看抓位",()=>OpenCoach(game,2))));
        body.Children.Add(MarginOf(summary,M(0,2,0,7)));
        if(names.Length==0&&!editing)body.Children.Add(CoachStrip(V(CoachLabel("先记下本局能使用的干员",Mint,15),
            WrapText("在游戏编队页点「识别名单」，或在主窗口导入完整的编队截图。也可以直接输入已招干员的姓名，如「伊内丝 锏 纯烬艾雅法拉」。",13,Ink,M(0,5)),
            WrapText("每局名单独立。可选干员和未确认的识别结果不会进入队伍。",12,Sub,M(0,5))),true,15));
        foreach(string name in names){
            bool Same(string s)=>BG.Identity(BG.Canon(s))==BG.Identity(name);
            bool ready=run.Team.Any(Same);var act=BG.Actors.GetValueOrDefault(name);
            bool sent=BG.Away(run,name);
            var head=V(CoachLabel(name+(sent?Catalog.Sui?run.Garden?.InScroll.Contains(BG.Identity(name))==true?"   ·  入卷":"   ·  暂离":"   ·  侦察中":""),sent?Amber:ready?Mint:Ink),T(act!=null?$"{act.stars}★   {act.job}":"待校对",12,Sub));
            var controls=new WrapPanel();
            if(BG.Identity(name)=="阿米娅"){
                var choices=new[]{"术师","近卫","医疗"};
                var profession=Pick(choices[Array.IndexOf(AmiyaNames,name)],choices,i=>{
                    string form=AmiyaNames[i];
                    if(form==name||run.Done)return;
                    coachNote="本局形态  ·  "+form;
                    Change(r=>{if(SetCoachForm(r,form))r.Log(coachNote);},!game);
                },80);
                profession.ToolTip="按本局职分切换，保留精英等级与编队状态";
                controls.Children.Add(MarginOf(profession,M(0,0,6)));
            }
            if(act!=null){
                int rank=BG.Rank(run,name);
                var opts=new[]{"未核对"}.Concat(BG.Levels.Take(BG.Top(act)+1)).ToArray();
                controls.Children.Add(MarginOf(Pick(opts[Math.Clamp(rank+1,0,opts.Length-1)],opts,i=>Change(r=>{
                    BG.SetRank(r,name,i-1);r.Log(name+" · "+opts[i]);
                },!game),102),M(0,0,10)));
            }
            if(Catalog.Sui&&act!=null){
                var who=BG.Identity(name);
                bool guest=run.Garden?.Guests.Contains(who)==true;
                bool away=run.Garden?.Away.Contains(who)==true;
                var light=Pill(guest?"伺烛客 ✓":"标伺烛客",()=>Change(r=>{
                    var list=GardenData.Info(r).Guests;
                    if(!list.Remove(who))list.Add(who);
                    r.Log((guest?"取消伺烛客 · ":"伺烛客 · ")+name);
                },!game),guest,true,30,6);
                light.ToolTip="按本局实际身份确认，可保留暂离干员的标记";controls.Children.Add(light);
                var leave=Pill(away?"确认归队":"暂离",()=>Change(r=>{
                    var list=GardenData.Info(r).Away;
                    if(!list.Remove(who)){list.Add(who);r.Team.RemoveAll(Same);}
                    r.Log((away?"归队 · ":"暂离 · ")+name);
                },!game),away,true,30,6);
                bool scroll=Garden.InScroll.Contains(who);
                leave.ToolTip="暂离时从编队撤下，仍计入已招名单";
                if(!scroll)controls.Children.Add(leave);
                if(!away){
                    var entry=Pill(scroll?"取消入卷":"入卷",()=>Change(r=>{
                        var list=GardenData.Info(r).InScroll;
                        if(!list.Remove(who)){list.Add(who);r.Team.RemoveAll(Same);}
                        r.Log((scroll?"取消入卷标记 · ":"已入卷 · ")+name);
                    },!game),scroll,true,30,6);
                    entry.ToolTip="入卷期间不参加沿途作战。末狩按入卷名单预排，来去处另核回归。不会自动进阶。";controls.Children.Add(entry);
                }
            }
            if(Catalog.Sami&&act!=null&&run.Sarkaz==null){
                var scout=Pill(sent?"确认归队":"已派遣",()=>Change(r=>{
                    if(BG.Dispatch(r,name,!sent))coachNote=sent?"已归队，请核对精英等级和资源。需要上场时再加入编队。":"侦察中，暂不参加战术、抓位与站位计算。";
                },!game),sent,true,30,7);
                scout.ToolTip=sent?"恢复可用状态。不会自动进阶或增加资源。":"在游戏确认派出后点选。暂时从编队移出，保留已招记录。";
                controls.Children.Add(scout);
            }
            if(!sent&&run.Garden?.Away.Contains(BG.Identity(name))!=true)controls.Children.Add(Pill(ready?"移出编队":"加入编队",()=>Change(r=>{
                if(ready){
                    r.Team.RemoveAll(Same);if(!r.Roster.Any(Same))r.Roster.Add(name);
                }else r.Team.Add(name);
                r.Log((ready?"移出编队 · ":"加入编队 · ")+name);
            },!game),ready,true,30));
            controls.Children.Add(Pill("删除",()=>Change(r=>CoachDrop(r,name),!game),false,true,30));
            controls.IsEnabled=!run.Done;
            body.Children.Add(CoachStrip(Pair(head,controls),ready,8));
        }
        var top=V(WrapText(editing?"编辑框内的名单将替换当前编队。原成员仍保留在本局已招中。":Catalog.Sui?"姓名用空格或顿号分隔。入卷者沿途暂离，末狩按入卷名单预排。":"填写已招姓名，用空格或顿号分隔。未核对时按最高精一估计。",12,Sub,M(0,0,0,5)),
            Pair(input,MarginOf(H(add,equip),M(6))),Gap(8));
        return Area(top,Scroll(body),WrapText("移出编队后仍在本局名单里。删除可用撤销恢复。新建探索会清空本局名单与候选。",12,Sub,M(0,6)));
    }
}
