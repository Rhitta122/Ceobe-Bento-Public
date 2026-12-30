using static Tide.V2;
using GS=Tide.GardenStudy;
using BG=Tide.BossGuide;
namespace Tide;
public sealed partial class Shell
{
    bool gardenRecap;
    long gardenHistory;
    int gardenIndex=-1,gardenLogLimit=80;
    UIElement GardenEvidence(bool game){
        var model=GS.Model;
        int Get(string k)=>model.Stats.GetValueOrDefault(k);
        string[] labels={"全部","战斗","招募与进阶","通宝","路线与资格","检验结果","影语集","岔路","天师府"};
        var nav=H();
        for(int j=0;j<labels.Length;j++){
            int index=j;nav.Children.Add(Pill(labels[j],()=>{gardenFilter=index;fieldPage=0;gardenReview=-1;GardenDraw(game);},j==gardenFilter,true,31,8));
        }
        var top=V(Pair(GardenTitle("录像研习","FIELD NOTES"),Pill("机制 ↗",()=>Link(Catalog.Wiki),false,true,28)),Gap(9),nav,Rule(7));
        if(gardenFilter==8)return GardenFrame(Area(top,GardenVisitDesk(game)));
        if(gardenFilter==7)return GardenFrame(Area(top,GardenPaths(game)));
        if(gardenFilter==6)return GardenFrame(Area(top,GardenSources(game)));
        if(gardenFilter==5)return GardenFrame(Area(top,fieldPage!=0&&GardenFieldbook.Read() is {} book?FieldView(game,book):GardenReport(game)));
        var stage=GS.Resolve(run,gardenTarget);
        var available=GS.Roster(run,stage);
        var terms=GardenLookup.Terms(gardenFind);
        var group=model.Reviewed.Where(q=>GardenLookup.Fits(q,gardenFilter,terms,stage,available,gardenSameStage,gardenSameParty)).ToArray();
        top.Children.Add(GardenSearch(game,stage,available,group.Length));
        int current=gardenReview<0||gardenReview>=group.Length?Math.Max(0,group.Length-1):gardenReview;
        var body=V();
        var list=V();
        if(group.Length==0){
            body.Children.Add(WrapText("没有符合条件的片段。可以清空筛选，或切回全部。",15,Skin.Accent,M(0,6)));
        }else{
            void Select(int j){gardenReview=Math.Clamp(j,0,group.Length-1);GardenDraw(game);}
            var q=group[current];
            var back=Pill("上一条",()=>Select(current-1),false,true);back.IsEnabled=current>0;
            var next=Pill("下一条",()=>Select(current+1),false,true);next.IsEnabled=current+1<group.Length;
            body.Children.Add(Pair(WrapText("N18   ·   "+q.Bv+"    /    "+(current+1)+"  /  "+group.Length,13,Skin.Ghost),H(back,next)));
            body.Children.Add(GardenProof(q,game,true));
            for(int i=group.Length-1;i>=0;i--){
                int j=i;var entry=group[j];var on=current==j;
                string line=entry.Stage!=""?entry.Stage:entry.Label;
                if(entry.Op!="")line+="  ·  "+entry.Op;
                var title=V(WrapText(line,14,on?Skin.Accent:Ink),T($"第 {entry.No} 段   {entry.Clock}   {entry.Label}",12,Sub,false,M(0,3)));
                var button=Flat(title,()=>Select(j),line,on?Skin.Tile:"Transparent",9);
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                if(on)button.Loaded+=(_,_)=>button.BringIntoView();
                list.Children.Add(MarginOf(button,M(0,0,6,3)));
            }
        }
        body.Children.Add(Rule(9));body.Children.Add(GardenTitle("训练集","LOCAL"));
        var meta=V(
            T(model.Uploads+" 稿   /   "+Get("parts")+" 段   /   "+(Get("seconds")/3600d).ToString("0.0")+" 小时",16,Skin.Accent,true,M(0,10)),
            WrapText("稳定战前编队 "+Get("formations")+" 次    ·    招募证据 "+Get("verifiedPicks")+" 条    ·    人工复核片段 "+model.Reviewed.Length+" 条",13,Skin.Light,M(0,7)),
            WrapText("同一作者的 N18 通关稿，按整稿隔离训练与检验。残识编队不计入统计。同一稿同一人最多计一次，面板选人和释放技能分开。",12,Sub,M(0,9)),
            WrapText("抓位参考    "+(model.Rule switch{"stage"=>"同关记录","context"=>"关卡和队友","party"=>"同队记录",_=>"编队频次"})+"。无法从这些通关稿估算实际胜率。",12,Skin.Second,M(0,7)));
        body.Children.Add(meta);
        return GardenFrame(Area(top,GardenSplit(Scroll(body),Scroll(list),240,true)));
    }
    UIElement GardenRecords(){
        var runs=new[]{run}.Concat(db.Recent(gardenLogLimit)).ToArray();
        if(gardenRecap)return GardenRecap(runs);
        var selected=runs.FirstOrDefault(q=>q.Id==gardenHistory)??run;
        var saved=selected.Steps.Where(q=>q.board?.Garden!=null&&q.board.Valid()).ToArray();
        int index=gardenIndex<0||gardenIndex>=saved.Length?saved.Length-1:gardenIndex;
        var list=V();var main=V();
        foreach(var r in runs){
            bool on=r.Id==selected.Id;
            var code="#"+r.Id+"   "+Grade(r.Difficulty)+"   "+GardenData.Area(r.Floor);
            string when=r.At.ToString("MM-dd  HH:mm")+"   "+(r.Done?Outcome(r):r.Id==run.Id?"本局":"未结算")+(r.Score is int sc?"   "+sc+" 分":"");
            var panel=V(T(code,14,on?Skin.Accent:Ink,true),T(when,12,Sub,false,M(0,5)),T("已招 "+BG.Members(r).Length+"   地图 "+r.Steps.Count(t=>t.board!=null),12,Skin.Second,false,M(0,5)));
            var record=Flat(panel,()=>{gardenHistory=r.Id;gardenIndex=-1;Nav(4);},code,on?Skin.Tile:"Transparent",10);
            LeafRow(record,on,Alloy);list.Children.Add(MarginOf(record,M(0,0,7,5)));
        }
        if(runs.Length>gardenLogLimit)list.Children.Add(Pill("更早记录",()=>{gardenLogLimit+=80;Nav(4);},false,true));
        if(index<0)main.Children.Add(WrapText("本局还没有地图。读取成功后，可在这里翻看节点和资源。",14,Sub,M(0,5)));
        else{
            var row=saved[index];var b=row.board!;
            void Move(int j){gardenIndex=Math.Clamp(j,0,saved.Length-1);Nav(4);}
            var prev=Pill("上一张",()=>Move(index-1),false,true,29,7);prev.IsEnabled=index>0;
            var next=Pill("下一张",()=>Move(index+1),false,true,29,7);next.IsEnabled=index+1<saved.Length;
            var toolbar=H(prev,next,Pill("最新",()=>Move(saved.Length-1),false,true,29,7));
            main.Children.Add(Pair(WrapText(GardenData.Area(b.floor)+"    "+row.time.ToString("HH:mm:ss")+"    "+(index+1)+" / "+saved.Length,15,Skin.Accent),toolbar));
            string source=b.source+"  ·  "+(b.observed?"窗口复核":"单独记录");
            if(b.floor>8)source+="   烛火 "+Num(b.Garden?.Candle);
            main.Children.Add(WrapText(source+"    生命 "+Num(b.Garden?.Life)+"    希望 "+Num(b.Garden?.Hope),13,Sub,M(0,6)));
            main.Children.Add(new Border{Height=352,Child=GardenChart(b,false,false,owner:selected)});
        }
        main.Children.Add(Rule(8));
        foreach(var audit in GardenAudit.Review(selected)){
            main.Children.Add(T(GardenData.Area(audit.Zone)+"   /   开图复核",15,Skin.Accent,true,M(0,4)));
            main.Children.Add(WrapText($"已核 {audit.Closed} 格，吻合 {audit.Correct} 格    待核 {audit.Waiting}    冲突排除 {audit.Conflict}",13,Ink,M(0,5)));
            foreach(var z in audit.Rows.OrderBy(x=>x.Tile))
                main.Children.Add(T($"{z.Tile}    {z.Suggestion}   评分 {z.Score}    /    {z.Result}",13,z.Right?Skin.Second:Sub,false,M(0,4)));
            main.Children.Add(WrapText("只核本局首次开图的提示，按格位对照后续窗口双帧。评分用于排序，不代表命中率。",12,Sub,M(0,6)));
            main.Children.Add(Rule(7));
        }
        var known=BG.Members(selected);
        string team=known.Length==0?"尚未记录":string.Join("、",known);
        main.Children.Add(WrapText("本局已招    "+team,14,Skin.Second));
        if(selected.Garden is {} g){
            if(g.InScroll.Count>0)main.Children.Add(WrapText("已入卷    "+string.Join("、",g.InScroll),13,Sub,M(0,5)));
            if(g.Guests.Count>0)main.Children.Add(WrapText("伺烛客    "+string.Join("、",g.Guests),13,Sub,M(0,5)));
            foreach(var (k,v) in g.Notes)main.Children.Add(WrapText(k+"   "+v,13,Skin.Accent,M(0,5)));
        }
        ArborArchive(main,selected);
        foreach(var step in selected.Steps.Where(q=>q.board==null).Reverse().Take(150))
            main.Children.Add(WrapText(step.time.ToString("HH:mm:ss")+"    "+step.text,13,Sub,M(0,4)));
        var review=Pill("开图对照",()=>{gardenRecap=true;Nav(4);},true,true,30,10);review.Name="OpenRevisit";
        var head=V(FolioBanner(4,"我的探索","JOURNAL",H(MarginOf(TurnLaunch(selected),M(0,0,7)),review,MarginOf(Pill("录像研习",()=>GardenGo(false,5),false,true,30,10),M(7))),true),Gap(10));
        return Lacquer(Area(head,GardenSplit(Scroll(main),Scroll(list),231,true),selected.Id==run.Id?RecScore():null),14);
    }
}
