using static Tide.V2;
using System.Text.RegularExpressions;
namespace Tide;

// PRTS, each theme's "指挥等级 / 升级需求经验值 / 等级效果" table.
// Costs are indexed by the level BEFORE the gain. Gains are indexed by arrival.
internal static class CommandForecast {
    static readonly int[] Early={0,10,24,36,40,55,65,70,75,80};
    static readonly int[] Later={0,10,24,36,40,55,65,75,90,95,95,95,95,95,95};
    static readonly int[] Sami={0,0,4,4,5,6,6,6,7,8,8};
    static readonly int[] Modern={0,0,4,4,5,5,6,6,6,6,8};
    static readonly int[] Garden={0,0,4,4,5,5,5,5,5,5,6,8,6,6,6,6};
    internal static int Limit(bool extended)=>Catalog.Sui&&extended?15:10;
    internal static int Need(int level,bool extended)=>level>0&&level<Limit(extended)?(Catalog.Sami?Early:Later)[level]:0;
    internal static int Gain(int to)=>to>=2&&to<=Limit(true)?(Catalog.Sami?Sami:Catalog.Sui?Garden:Modern)[to]:0;
    internal static (int XP,int Hope) Until(int current,int xp,int target,bool extended){
        if(current<1||target<=current||target>Limit(extended)||xp<0||xp>=Need(current,extended))return (0,0);
        int n=-xp,g=0;
        for(int i=current;i<target;i++){n+=Need(i,extended);g+=Gain(i+1);}
        return(n,g);
    }
    internal sealed record Meter(int Level,int Xp,int? Balance=null,int? Cap=null,int Goal=0);
    // Garden Lv.10 normally ends progression. A validated 10 and a 95-XP
    // progress meter together are evidence that the run can advance to Lv.11.
    internal static bool Extended(int level,Meter? meter)=>Catalog.Sui&&
        (level>10||level==10&&meter is {Level:10,Goal:95});
    internal static int NextGain(int level,Meter? meter)=>
        level>0&&level<Limit(Extended(level,meter))?Gain(level+1):0;
    // Read only the narrow gold and grey counters on the map header. Normalize
    // contrast for the existing shop digit matcher. Other themes have different HUDs.
    static int? Counter(BitmapSource frame,bool gold){
        int W=frame.PixelWidth,H=frame.PixelHeight;
        int Left(double f)=>(int)Math.Round(W*f);
        int x=Left(gold?.741:.779),w=Left(gold?.779:.822)-x;
        int y=(int)(H*.020),h=(int)(H*.045);
        var patch=new CroppedBitmap(frame,new Int32Rect(x,y,w,h));
        var bytes=new byte[w*h*4];
        new FormatConvertedBitmap(patch,PixelFormats.Bgra32,null,0).CopyPixels(bytes,w*4,0);
        for(int i=0;i<bytes.Length;i+=4){
            int b=bytes[i],g=bytes[i+1],r=bytes[i+2];
            int strength=gold?Math.Min(r-b-53,g-b-25):Math.Min(Math.Min(r,g),b)-92;
            byte v=(byte)Math.Clamp(strength*(gold?2:5),0,255);
            bytes[i]=bytes[i+1]=bytes[i+2]=v;bytes[i+3]=255;
        }
        // The filled portion of the hope gauge can reach into the crop.
        // Its lower edge extends below the numerals, even when the gauge is full.
        for(int j=0;j<w;j++){
            int n=0;
            for(int k=0;k<h;k++)if(bytes[(k*w+j)*4]>=143)n++;
            if(n>h*.62)for(int k=0;k<h;k++)bytes[(k*w+j)*4]=0;
        }
        var sample=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,bytes,w*4);
        return TillDigits.Read(sample,new Int32Rect(0,0,w,h),4) is int nRead&&nRead<1000?nRead:null;
    }
    internal static Meter? Read(Reading r){
        // XP and level coordinates are relative to the game, not its black
        // bars. A text-only retry in ObserveLevel has no verified frame.
        if(r.Map?.Garden is {Framed:true}){
            if(r.Frame is not {} frame||!LiveHeader.RestoreClient(ref r,ref frame))return null;
            r=r with{Frame=frame};
        }
        return ReadClient(r);
    }
    internal static Meter? ReadClient(Reading r){
        if(r.Width<640||r.Height<360||r.Map is not {ok:true}||r.Held!=null||r.Shop!=null||r.Ambiguous)return null;
        var top=r.Words.Where(b=>(b.y+b.h*.5)/r.Height is >.004 and <.092).ToArray();
        double X(Box z)=>(z.x+z.w*.5)/r.Width;
        string Clean(Box b)=>b.text.Replace(" ","").Replace("／","/").Replace("Lv.","").Replace("LV.","").Replace("LV","");
        var labels=top.Where(b=>X(b) is >.20 and <.38&&Clean(b).Contains("指挥等级")).ToArray();
        if(labels.Length==0)return null;
        var bar=top.Where(b=>X(b) is >.21 and <.35).ToArray();
        var levels=bar.Where(z=>X(z)<.263).Select(Clean).Where(v=>Regex.IsMatch(v,@"^[1-9]$|^1[0-5]$"))
            .Select(int.Parse).Distinct().ToArray();
        // In the numeric experience field, Windows OCR can emit O/IO for 0/10.
        var ratios=bar.Select(Clean).Select(s=>s.Replace('O','0').Replace('I','1').Replace('l','1'))
           .Select(z=>Regex.Match(z,@"^(?:指挥等级)?([0-9]{1,2})/([0-9]{2})$"))
           .Where(m=>m.Success).Select(m=>(xp:int.Parse(m.Groups[1].Value),goal:int.Parse(m.Groups[2].Value))).Distinct().ToArray();
        if(ratios.Length!=1||levels.Length>1)return null;
        var (xp,n)=ratios[0];
        var match=Enumerable.Range(1,Limit(true)-1).Where(i=>Need(i,true)==n&&
            (levels.Length==0?i<=9:levels[0]==i)).ToArray();
        if(match.Length!=1||xp>=n||Catalog.Sui&&n==95&&levels.Length==0)return null;
        int? balance=null,cap=null;
        if(Catalog.Sami){
            int? Count(double left,double right){
                var values=top.Where(b=>X(b)>left&&X(b)<right)
                    .Select(b=>b.text.Trim(' ','◀','◁','<','＜','◂')).Where(z=>Regex.IsMatch(z,@"^[0-9]{1,3}$"))
                    .Select(int.Parse).Distinct().ToArray();
                return values.Length==1?values[0]:null;
            }
            int? a=Count(.744,.769),b=Count(.77,.808);
            if(r.Frame is {} frame&&frame.PixelHeight>=448&&Math.Abs(frame.PixelWidth/(double)frame.PixelHeight-16d/9)<.018){
                int? available=Counter(frame,true),limit=Counter(frame,false);
                if(a.HasValue&&available.HasValue&&a!=available||b.HasValue&&limit.HasValue&&b!=limit)
                    return new(match[0],xp,Goal:n);
                a??=available;b??=limit;
            }
            if(a.HasValue&&b>0&&b>=a){balance=a;cap=b;}
        }
        return new(match[0],xp,balance,cap,n);
    }
}
public sealed partial class Shell {
    sealed class ForecastEdit {
        internal Run Run;
        internal int Level,XP,Target,Money=-1;
        internal bool Extended;
        internal readonly BattleTrial Battle;
        internal ForecastEdit(Run r,int lv,CommandForecast.Meter? meter){
            Battle=new(r);Run=r;Level=lv;XP=meter?.Xp??0;Extended=CommandForecast.Extended(lv,meter);
            Target=Math.Min(lv+1,CommandForecast.Limit(Extended));
        }
    }
    ForecastEdit? onDesk,onHud;
    CommandForecast.Meter? priorMeter,lastMeter;
    Run? levelRun;
    int levelFloor;
    long levelAt;
    void ClearLevelReadings(){
        run.Wallet=null;run.UnclearLayer=false;priorMeter=lastMeter=null;levelRun=null;levelFloor=0;levelAt=0;
    }
    void ObserveLevel(Reading read,bool file){
        if(file||levelRun!=run||run.Done||read.Map?.floor!=levelFloor||Environment.TickCount64-levelAt>10000){
            lastMeter=priorMeter=null;
        }
        if(file||read.Map==null||run.Done){priorMeter=null;return;}
        var now=read.CommandMeter??CommandForecast.Read(read with{Frame=null});
        levelRun=run;levelFloor=read.Map.floor;levelAt=Environment.TickCount64;
        if(now!=null&&now==priorMeter)lastMeter=now;
        else if(now!=lastMeter)lastMeter=null;
        priorMeter=now;
    }
    CommandForecast.Meter? ActiveLevel(){
        if(!run.Done&&run==levelRun&&run.Floor==levelFloor&&Environment.TickCount64-levelAt<15000&&lastMeter!=null)return lastMeter;
        return null;
    }
    int ManualLevel()=>int.TryParse(run.Balance("指挥等级"),out int n)&&n>=1&&n<=CommandForecast.Limit(true)?n:0;
    Button HopeEntry(bool game){
        var meter=ActiveLevel();int level=meter?.Level??ManualLevel();
        int next=CommandForecast.NextGain(level,meter);
        string label=level==0?"升级希望":next==0?"希望表":"升级 +"+next;
        var b=RecallPill(label,()=>{
            var value=ActiveLevel();
            var state=new ForecastEdit(run,value?.Level??Math.Max(1,ManualLevel()),value);
            if(game)onHud=state;else onDesk=state;
            SetRecall(game,null);
        },false,true,28,6);
        b.Foreground=C(Amber);b.ToolTip="指挥等级 · 各级希望、还差多少经验、升级后能否招募";
        System.Windows.Automation.AutomationProperties.SetName(b,"升级希望");
        return b;
    }
    UIElement? ForecastPage(bool game){
        var state=game?onHud:onDesk;
        if(state==null||state.Run!=run){if(game)onHud=null;else onDesk=null;return null;}
        void Back(){if(game)onHud=null;else onDesk=null;SetRecall(game,null);}
        var panel=new Border();
        void Draw(){
            int max=CommandForecast.Limit(state.Extended);
            int level=Math.Clamp(state.Level,1,max);state.Level=level;
            int cost=CommandForecast.Need(level,state.Extended);
            int xp=Math.Clamp(state.XP,0,Math.Max(0,cost-1));state.XP=xp;
            int goal=state.Target=Math.Clamp(state.Target,Math.Min(level+1,max),max);
            var meter=ActiveLevel();
            int? balance=state.Money>=0?state.Money:LiveWallet.Manual(run,"希望")!=null?LunchCoach.Hope(run):meter?.Balance??LunchCoach.Hope(run);
            int? cap=state.Money<0&&LiveWallet.Manual(run,"希望")==null?meter?.Cap:null;
            var plan=CommandForecast.Until(level,xp,goal,state.Extended);
            var go=RecallPill("返回地图",Back,true,true,32);
            var head=Pair(H(T("升级希望",21,Ink,true),T("  /  指挥等级",13,Skin.Accent,true,M(6,5))),go);
            var bar=H(T("当前",13,Sub,true,M(0,6,7)),Pick("Lv. "+level,Enumerable.Range(1,max).Select(i=>"Lv. "+i),i=>{
                state.Level=i+1;state.XP=0;state.Target=i+2;Draw();
            },98));
            if(cost>0){
                bar.Children.Add(T("经验",13,Sub,true,M(14,6,7)));
                bar.Children.Add(Pick(xp+" / "+cost,Enumerable.Range(0,cost).Select(i=>i+" / "+cost),i=>{state.XP=i;Draw();},108));
            }
            bar.Children.Add(T("现有希望",13,Sub,true,M(14,6,7)));
            bar.Children.Add(Pick(balance?.ToString()??"待填",new[]{"沿用本局"}.Concat(Enumerable.Range(0,200).Select(i=>i.ToString())),i=>{state.Money=i-1;Draw();},97));
            if(Catalog.Sui)bar.Children.Add(MarginOf(RecallPill(state.Extended?"上限 15 ✓":"上限 10",()=>{
                state.Extended=!state.Extended;Draw();
            },state.Extended,true,31),M(12)));
            var from=meter!=null&&level==meter.Level&&xp==meter.Xp?"双帧读数":
                ManualLevel()==level&&xp==0?"本局等级 · 经验按 0 试算":"手动试算 · 请核对等级和经验";
            string money=balance==null?"当前希望待填":$"届时可用 {balance+plan.Hope}"+(cap.HasValue?$" / {cap+plan.Hope}":"")+" 希望";
            string summary=cost==0?"已到本次试算上限":$"升至 Lv. {goal}    还差 {plan.XP} 经验    ·    希望 +{plan.Hope}    ·    {money}";
            var panelTop=V(head,Gap(12),bar,Gap(9),WrapText(from+"　｜　只计算基础升级收益，不提前记入余额。"+
                (Catalog.Sui?"仅岁影回音获得上限 +5 时选 15 级。":""),12,Sub),Gap(9),
                Boxed(T(summary,16,Amber,true),Skin.Surface,0,11),Gap(10));
            var list=V(BattlePanel(state,level,xp,balance,Draw),Gap(2));
            for(int i=2;i<=max;i++){
                int to=i,threshold=CommandForecast.Need(i-1,state.Extended);
                var total=CommandForecast.Until(level,xp,to,state.Extended);
                var name=T($"Lv. {i-1}   →   {i}",14,Ink,true);name.Width=132;
                var gain=T($"希望 +{CommandForecast.Gain(i)}",14,Amber,true);gain.Width=120;
                var exp=T($"本级需要 {threshold} 经验",13,Sub);exp.Width=173;
                var row=RecallPill("试算至 "+i+" 级",()=>{state.Target=to;Draw();},false,true,35,9);
                row.HorizontalContentAlignment=HorizontalAlignment.Stretch;row.HorizontalAlignment=HorizontalAlignment.Stretch;
                row.Background=C(i==goal&&i>level?Skin.Surface:i%2==0?"#29000000":"#13000000");
                row.Content=Pair(H(name,gain,exp),T(to<=level?"已过此级":$"还差 {total.XP} 经验   ·   累计 +{total.Hope}  ›",13,to>level?Skin.Accent:Sub,true));
                row.IsEnabled=to>level;list.Children.Add(row);
            }
            panel.Child=Boxed(Area(panelTop,Scroll(list),WrapText("选择目标等级查看累计收益。试算仅在此页有效，关闭后保留原有资源和招募预算。",12,Sub,M(0,9,0,0))),"#FB0D1822",0,16);
        }
        Draw();return panel;
    }
}
