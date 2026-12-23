using System.Windows.Automation;
using static Tide.V2;

namespace Tide;

public sealed partial class Shell
{
    internal const string AppName="小刻的肉鸽便当";
    const int BentoIndex=7;
    int bentoFrom=HomeIndex;
    bool hideBento;
    FrameworkElement? bentoView;
    string bentoInitialScore="";
    static BitmapSource? BentoArt(bool? cleared)=>ExpeditionSkin.Artwork(cleared switch{
        true=>"bento/feast",false=>"bento/empty",null=>"bento/pigeon"});
    static string Outcome(Run r)=>!r.Done?"":r.Cleared switch{true=>"通关",false=>"挑战失败",null=>"已结算"};

    Button BentoEntry(TextBox? points=null){
        var button=B(run.Done?"查看结算":"本局结算",()=>{
            bentoFrom=currentPage==4?4:HomeIndex;
            bentoInitialScore=points?.Text??run.Score?.ToString()??"";
            Nav(BentoIndex);
        },points==null?Skin.Surface:Skin.Tile,Skin.Accent,36,"\uE73E",12);
        return Named(button,"本局结算","选择本次探索的结果，或只记录分数");
    }

    // All three journal layouts use the same commit and undo transaction.
    bool FinishBento(int? score,bool? cleared,bool goHome,bool automatic=false){
        if(run.Done&&run.Score==score&&run.Cleared==cleared){
            Say("本局结算已经保存。");
            if(goHome){hideBento=false;Nav(HomeIndex);}
            return false;
        }
        Change(r=>{
            bool first=!r.Done;
            r.Score=score;r.Done=true;r.Cleared=cleared;
            if(Catalog.Sami&&first)r.LocalReview=FogAudit.Review(r.ActiveForecasts);
            r.Log((automatic?"自动结算":first?"结算":"更正结算")+(cleared.HasValue?" · "+Outcome(r):"")+
                (score.HasValue?" · "+score+" 分":""));
        },!goHome&&!automatic);
        settlement.WaitForDeparture();
        if(goHome){hideBento=false;Nav(HomeIndex);}
        Say((automatic?"自动结算    ·    ":"")+$"第 {run.Id} 局    /    {Outcome(run)}"+(score.HasValue?"    ·    "+score+" 分":"")+
            (example?"    ·    仅保存到演示记录":"    ·    已保存到本机"));
        return true;
    }

    FrameworkElement BentoPage(){
        long id=run.Id;
        bool? choice=run.Done?run.Cleared:null;
        var sheet=new Canvas{Width=1060,Height=496,ClipToBounds=true,Background=C(Skin.Deep)};
        TextOptions.SetTextRenderingMode(sheet,TextRenderingMode.Grayscale);
        var left=Put(sheet,Cut("M0 0 H485 L398 496 H0 Z","#FFF2D6"),0,0);
        Put(sheet,Cut("M478 0 H486 L399 496 H391 Z",Skin.Accent),0,0);
        Put(sheet,Cut("M0 0 H17 L0 97 Z M24 0 H29 L0 165 V136Z",Skin.Deep,.14),0,0);
        var mascot=Put(sheet,new Image{Stretch=Stretch.Uniform,Width=376,Height=376,IsHitTestVisible=false},29,51);
        RenderOptions.SetBitmapScalingMode(mascot,BitmapScalingMode.HighQuality);
        Put(sheet,Latin("CEOBE'S   BENTO",14,"#624233"),30,22);
        var stamp=Put(sheet,Latin("",14,"#624233"),30,454);
        Put(sheet,Slab(490,1,Skin.Stroke),515,78);
        Put(sheet,Skin.Emblem(25,Skin.Accent),515,38);
        Put(sheet,T(Skin.Title,17,Skin.Light,true),552,38);
        var number=T((example?"演示   /   ":"")+"第 "+id+" 局",14,Skin.Dim);
        number.TextAlignment=TextAlignment.Right;number.Width=195;Put(sheet,number,810,40);
        var title=Put(sheet,Headline("",35,Skin.Light),513,98);
        var line=Put(sheet,T("",17,Skin.Dim),516,157);
        var score=Input(bentoInitialScore,"非负整数，最多 8 位");
        AutomationProperties.SetName(score,"结算分数");
        score.MaxLength=8;score.Width=172;score.Height=40;score.FontSize=16;
        score.Background=C(Skin.Canvas);score.BorderBrush=C(Skin.Stroke);
        Put(sheet,T("结算分数",16,Skin.Light,true),516,294);
        var hint=Put(sheet,T("",14,Skin.Dim),606,296);
        Put(sheet,score,833,286);
        var note=Put(sheet,T("",14,Skin.Dim),516,347);
        AutomationProperties.SetLiveSetting(note,AutomationLiveSetting.Polite);
        void Reminder(){
            note.Foreground=C(Skin.Dim);
            note.Text=run.Done?"保存会更新本局结算。取消可保留原记录。":
                example?"只写入演示记录，确认后可在首页查看。":"确认后会将本局标为已结束，可在个人数据里回看。";
        }
        void Save(){
            if(currentPage!=BentoIndex||id!=run.Id||closed)return;
            int? points=null;
            string text=score.Text.Trim();
            if(text.Length>0&&text.Length<=8&&int.TryParse(text,System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,out int n))points=n;
            if(!points.HasValue&&(text.Length>0||choice==null)){
                note.Foreground=C("#FFAE91");
                note.Text=text.Length>0?"分数请填写 0 至 99999999 的整数。":"请选择通关或挑战失败，或填写本局分数。";
                score.Focus();return;
            }
            FinishBento(points,choice,true);
        }
        score.TextChanged+=(_,_)=>Reminder();
        score.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;if(!e.IsRepeat)Save();}};
        var choices=new List<(Button key,bool? value,string label)>();
        void RenderChoice(){
            mascot.Source=BentoArt(choice)??BentoArt(null);
            AutomationProperties.SetName(mascot,choice switch{true=>"小刻捧着烤火鸡",false=>"白鸽飞走，小刻看着空饭盒",null=>"小刻与白鸽便当"});
            left.Fill=C(choice switch{true=>"#FFEBC3",false=>"#E4EFF4",null=>"#FFF2D6"});
            (stamp.Text,title.Text,line.Text)=choice switch{
                true=>("EXPEDITION   /   CLEAR","开饭啦！","博士，大鸡腿给你，另一只归小刻！"),
                false=>("EXPEDITION   /   FAILED","咦，鸽子呢？","它飞走了……博士，下次一起把它找回来吧！"),
                null=>("EXPEDITION   /   LOG","本局结算","博士，这一趟探险怎么样？")};
            hint.Text=choice.HasValue?"选填":"仅记分数时必填";
            foreach(var (key,value,label) in choices){
                bool active=value==choice;
                key.Background=C(active?Skin.Banner:Skin.Tile);
                key.Content=T((active?"✓   ":"")+label,16,active?Skin.InkOnAccent:Skin.Light,true);
                key.BorderBrush=C(Skin.Tab);key.BorderThickness=M(0,0,0,active?4:0);
                AutomationProperties.SetItemStatus(key,active?"已选中":"未选中");
            }
            Reminder();
        }
        void Option(string label,bool? value,int x){
            var key=Named(B("",()=>{
                if(choice==value)return;
                choice=value;RenderChoice();
                if(!testing&&Transit.Animate)Transit.Enter(mascot,true,-10,200);
            },Skin.Tile,Skin.Light,52,null,0),label);
            key.Width=158;choices.Add((key,value,label));Put(sheet,key,x,210);
        }
        Option("通关",true,515);Option("挑战失败",false,681);Option("仅记分数",null,847);
        var cancel=Named(B("取消",()=>Nav(bentoFrom),Skin.Tile,Ink,54),"取消结算");
        cancel.Width=158;Put(sheet,cancel,515,401);
        var ok=Named(B("",Save,Skin.Tab,Skin.InkOnAccent,54),"确认结算");
        ok.Content=T(run.Done?"保存修改":"确认结算",18,Skin.InkOnAccent,true);ok.Width=324;
        Put(sheet,ok,681,401);
        RenderChoice();
        var view=new Viewbox{Child=sheet,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Margin=M(24,18,24,18)};
        return new Border{Background=C(ExpeditionSkin.Alpha(Skin.Deep,"76")),Child=view};
    }
}
