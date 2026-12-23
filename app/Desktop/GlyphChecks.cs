using Read=Tide.RosterReader;
using SF=Tide.SquadEvidence;
using Badge=Tide.SquadEvidence.Label;
namespace Tide;

public sealed partial class Shell
{
    static void GlyphEvidence(Action<bool,string> check)
    {
        var j=new SF();
        string[] before={"安赛尔","米格鲁"};
        Badge[] text={new(0,before[0]),new(2,before[1])};
        SF.Sample Frame(int n,int slot=8,string name="铃兰")=>new(n,n*500,new(5|256|2048,0),Array.Empty<string>()){
            Observed=text,Glyphs=new[]{new Badge(slot,name)}};
        SF.Verdict Test(SF.Sample f,long window=7,string[]? a=null,int? expected=4)=>
            j.Observe("A",9,window,f,a??before,expected,4,Array.Empty<string>());
        bool Empty(SF.Sample f)=>Test(f).Extra.Length==0;
        var one=Test(Frame(1));
        check(one.Recheck&&one.Extra.Length==0&&one.Names.SequenceEqual(before),"两个人名定位，单帧只申请复读");
        check(Test(Frame(1)).Blocked,"一帧多次比较不能确认");
        check(Empty(Frame(2,11))&&Empty(Frame(3)),"同一人换格后重核");
        var twice=Test(Frame(4));
        check(twice.Names.SequenceEqual(before.Append("铃兰"))&&twice.Extra.SequenceEqual(new[]{"铃兰"})&&!twice.Recheck,"同窗同格再现只补候选");
        check(Empty(Frame(5) with{Glyphs=Array.Empty<Badge>()})&&Empty(Frame(6)),"中间一帧无此人就不借前名");
        check(Empty(Frame(7) with{Time=6300})&&Test(Frame(8) with{Time=6420}).Extra.Length==0,"失效与短间隔均不补名");
        j.Reset();
        check(Empty(Frame(1))&&Test(Frame(2),0).Extra.Length==0&&Empty(Frame(3))&&Test(Frame(4),77).Extra.Length==0,"导入与换窗不借上一帧");
        foreach(var altered in new[]{Frame(2) with{Mask=true},Frame(2) with{Wide=true},Frame(2) with{Transitional=true},
            Frame(2) with{Popup=true},Frame(2) with{Cells=new(261,1)},Frame(2) with{Cells=new(1283,0)},
            Frame(2) with{Observed=Array.Empty<Badge>()},Frame(2,2),Frame(2,3),Frame(2) with{Glyphs=new[]{new Badge(8,"铃兰"),new Badge(11,"铃兰")}}}){
            j.Reset();check(Empty(Frame(1))&&Empty(altered)&&Empty(Frame(3)),"遮挡、错位、冲突、空格或跨人均切断复读");
        }
        j.Reset();check(Empty(Frame(1))&&Test(Frame(2),expected:3).Extra.Length==0&&Empty(Frame(3)),"读出人数与槽位不一致");
        foreach(var (x,y) in new[]{("珊比","蒂比"),("余","令"),("铃兰","梓兰")}){
            j.Reset();var f=Frame(1,8,x);
            var conflict=Frame(2,8,x) with{Observed=text.Append(new Badge(8,y)).ToArray()};
            string[] known=before.Append(y).ToArray();
            check(Empty(f)&&Test(conflict,a:known).Names.SequenceEqual(known)&&Empty(Frame(3,8,x)),
                "同格字形与主读冲突不替换或重复加人 · "+x+" / "+y);
            j.Reset();
            var other=conflict with{Observed=text.Append(new Badge(11,y)).ToArray()};
            check(Empty(f)&&Test(other,a:known).Names.SequenceEqual(known),"相近人名不能跨格合并 · "+x);
        }
        j.Reset();
        SF.Sample Align(int id,int slot)=>Frame(id) with{Aligned=before.Append("芬").ToArray(),Glyphs=Array.Empty<Badge>(),
            Observed=text.Append(new Badge(slot,"芬")).ToArray()};
        check(Empty(Align(1,8))&&Empty(Align(2,11))&&Test(Align(3,11)).Extra.SequenceEqual(new[]{"芬"}),"另一列校正读名也必须同槽位");
        j.BreakSlots();
        check(Empty(Align(4,11)),"离开编队页后重新开始");
        var all=Enumerable.Range(0,13).All(i=>{
            var p=SquadGrid.Corner(i);
            return SquadGlyph.Slot((int)Math.Round(p.R*1600d/854)-148,(int)Math.Round(p.B*900d/480)-24)==i;
        });
        check(all&&SquadGlyph.Slot(387,42)<0&&SquadGlyph.Slot(997,302)<0,"三列 13 个坐标与错位拒绝");
    }

    void CheckGlyphs(Action<bool,string> check,Action<string,int,int> page,Action<string> tap)
    {
        if(!testing||!example)throw new InvalidOperationException("只允许隔离示例");
        GlyphEvidence(check);
        string[] focus={"铃兰","珊比","豆苗","余"};
        var names=BossGuide.Actors.Keys.OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        var full=new Dictionary<string,byte[]>();
        string ReadOne(byte[] row)=>SquadGlyph.Resolve(row).GetAwaiter().GetResult();
        foreach(var (face,phase) in new[]{("Microsoft YaHei",0),("Microsoft YaHei",2),("Microsoft YaHei",1),("SimSun",3)}){
            int seen=0,reject=0;
            var wrong=new List<string>();var hits=new HashSet<string>();
            foreach(bool bold in new[]{false,true}){
                SquadGlyph.Draw(names,face,bold,(n,row)=>{
                    string result=ReadOne(row);seen++;
                    if(result=="")reject++;
                    else if(n!=result)wrong.Add(n+"→"+result);
                    else{hits.Add(n);full.TryAdd(n,row);}
                },phase);
            }
            check((seen==2*names.Length||face=="SimSun"&&seen==0)&&wrong.Count==0,"系统字体干扰检查 · "+face+" · 相位 "+phase+" · "+seen+" 次 · 拒读 "+reject+" · 冲突 "+string.Join("，",wrong.Take(3)));
            check((phase is not (0 or 2)||focus.All(hits.Contains)),"短姓名对照 · "+face+" · 相位 "+phase+" · 匹配 "+string.Join("、",hits));
        }
        check(focus.All(full.ContainsKey)&&ReadOne(new byte[699])==""&&ReadOne(new byte[700])=="","短条与空白不能触发");
        foreach(var n in focus){
            var broken=(byte[])full[n].Clone();
            for(int i=0;i<10;i++)broken[70*i+29]=188;
            check(ReadOne(broken)=="","尾部多字弃判 · "+n);
        }
        var plane=Enumerable.Repeat((byte)211,854*480).ToArray();
        var positions=new Dictionary<int,string>{{0,"铃兰"},{3,"余"},{4,"珊比"},{12,"豆苗"}};
        foreach(var pair in positions){
            var (r,b)=SquadGrid.Corner(pair.Key);
            for(int y=b-58;y<b;y++)Array.Fill(plane,(byte)35,y*854+r-192,192);
            for(int y=0;y<10;y++)Buffer.BlockCopy(full[pair.Value],70*y,plane,(b-13+y)*854+r-78,70);
        }
        var panel=SquadGrid.Analyze(plane,new(1,600));
        Badge[] ReadAll(SF.Sample p)=>SquadGlyph.Read(plane,p).GetAwaiter().GetResult();
        var printed=ReadAll(panel);
        check(printed.Length==4&&printed.All(x=>positions.GetValueOrDefault(x.Slot)==x.Name),"合成全屏格位与短条联读");
        check(ReadAll(panel with{Mask=true}).Length==0&&ReadAll(panel with{Popup=true}).Length==0&&
            ReadAll(panel with{Wide=true}).Length==0&&ReadAll(panel with{Transitional=true}).Length==0,"异常画面不进入短条识别");
        var journal=new SF();
        var kept=new[]{"安赛尔","米格鲁"};
        SF.Verdict Vote(int n)=>journal.Observe(Catalog.Topic,run.Id,1,panel with{Serial=n,Time=n*600,
            Observed=new[]{new Badge(0,kept[0]),new Badge(12,kept[1])},Glyphs=printed.Where(x=>x.Slot is 3 or 4).ToArray()},
            kept,4,4,Array.Empty<string>());
        check(Vote(1).Extra.Length==0,"界面准备首帧无补名");
        var v=Vote(2);
        run.Done=false;run.Roster=new();run.Team=new();run.Elite=new();run.Lunch=null;
        string before=JsonSerializer.Serialize(run);
        RememberLunch(new Read.Result("编队",v.Names,true){Review=v,Strips=v.Count});
        MainRoute();OpenLunch(false);tap("参谋 · 本局设置");tap("参谋 · 编队核实");
        page("review",1152,680);
        check(v.Extra.Length==2&&LiveCard?.Extra.SequenceEqual(v.Extra)==true&&JsonSerializer.Serialize(run)==before,
            "候选同屏可核对，未写本局、技能或希望");
    }
}
