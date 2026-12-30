using WL=Tide.WindowsList;
namespace Tide;

// Only opt-in windows receive the adjustments. Tab privilege checks stay PC-only.
internal readonly record struct Emulation(int Top,int Right,bool Fit){
    public Int32Rect Rect(int w,int h){
        if(Top<0||Right<0||Top>2048||Right>2048||w-Right<640||h-Top<360||!WithinBudget(w,h))
            throw new InvalidDataException("请检查模拟器画面尺寸和工具栏裁边。");
        int width=w-Right,height=h-Top,x=0,y=Top;
        if(Fit&&Math.Abs(width/(double)height-16d/9)>.004){
            int a=Math.Min(width,(int)Math.Round(height*16d/9)),b=Math.Min(height,(int)Math.Round(width*9d/16));
            x=(width-a)/2;y+=(height-b)/2;width=a;height=b;
        }
        return new Int32Rect(x,y,width,height);
    }
    internal static bool WithinBudget(int w,int h)=>w>0&&h>0&&(long)w*h<=4096L*8192;
    internal BitmapSource Apply(BitmapSource src){
        var r=Rect(src.PixelWidth,src.PixelHeight);
        if(r.Width==src.PixelWidth&&r.Height==src.PixelHeight)return src;
        var result=new CroppedBitmap(src,r);result.Freeze();return result;
    }
}

public sealed partial class Shell{
    Emulation? emulator;
    bool GameInput(WL.Target w)=>WL.Official(w)||(emulator!=null&&w==target);
    async Task<BitmapSource?> GrabGame(WL.Target w,Action? acquired=null,bool manual=false){
        var trim=emulator;
        var reader=capture??=new GameCapture(omitBorder);
        BitmapSource? image;
        try { image=await reader.GrabAsync(w.Handle,w.Pid,manual); if(image!=null)acquired?.Invoke(); }
        finally { if(!closed&&ReferenceEquals(reader,capture))ObserveBorderMode(reader.Mode); }
        if(image!=null)reader.RequireCurrentFrame(w.Handle,w.Pid);
        return image!=null&&trim.HasValue?trim.Value.Apply(image):image;
    }
    void AddDisplayOptions(StackPanel v){
        var data=emulator??new Emulation(0,0,true);
        string dimensions="尚未连接";
        bool connected=target!=null&&WL.Alive(target);
        if(connected&&WL.GetClientRect(target!.Handle,out var area)){
            int w=area.r,h=area.b;
            dimensions=$"{w} × {h}";
            if(!Emulation.WithinBudget(w,h))dimensions+="   ·   超出窗口采集上限";
            else if(emulator is {} em)try{var roi=em.Rect(w,h);dimensions+=$"   →   {roi.Width} × {roi.Height}";}catch(InvalidDataException){dimensions+="   ·   请调整裁边";}
            else dimensions+=Math.Abs(w/(double)Math.Max(1,h)-16d/9)<.004?"   ·   16:9":"   ·   非 16:9";
        }
        v.Children.Add(Pair(T("游戏画面",15,Ink,true),T(dimensions,14,Skin.Accent,true)));
        v.Children.Add(WrapText("推荐 1920 × 1080 或 2560 × 1440。官方 PC 端自动连接。模拟器请先选择窗口，隐藏工具栏后再启用适配。",13,Sub,M(0,6,2,10)));
        var top=Input(data.Top.ToString(),"顶部裁边");top.Width=66;
        var right=Input(data.Right.ToString(),"右侧裁边");right.Width=66;
        var fit=new CheckBox{Content="居中取 16:9",IsChecked=data.Fit,Foreground=C(Ink),VerticalAlignment=VerticalAlignment.Center,Margin=M(14)};
        var msg=WrapText(emulator.HasValue?"已适配。切换窗口后重新设置。":"手动适配只作用于所选窗口。",12,Sub,M(0,7));
        var apply=B(emulator.HasValue?"应用裁边":"启用模拟器适配",()=>{
            if(target is not {} game||!WL.Alive(game)||!WL.GetClientRect(game.Handle,out var r)||WL.Official(game))return;
            if(!int.TryParse(top.Text,out int t)||!int.TryParse(right.Text,out int x)){msg.Text="请输入整数像素。";return;}
            var trim=new Emulation(t,x,fit.IsChecked==true);
            try{_=trim.Rect(r.r,r.b);}catch(InvalidDataException e){msg.Text=e.Message;return;}
            Bind(game);emulator=trim;Track(Signal.Emulator);Nav(5);
        },Slate,Mint,33);
        apply.IsEnabled=connected&&!WL.Official(target!)&&!example;
        var clear=B("还原",()=>{Bind(target);Nav(5);},Lift,Ink,33);clear.IsEnabled=emulator.HasValue;
        var form=new WrapPanel();
        form.Children.Add(MarginOf(H(T("顶部 px  ",13),top,T("右侧 px  ",13,Sub,false,M(12)),right,fit),M(0,0,10,5)));
        form.Children.Add(H(apply,MarginOf(clear,M(7))));
        v.Children.Add(form);v.Children.Add(msg);
        v.Children.Add(WrapText("适配后可跟随主题、读取战场和结算。请用 F5 核对，黑屏时可拖入截图。模拟器不启用管理员 Tab 辅助。",12,Sub,M(0,4)));
        v.Children.Add(Rule(12));
    }
}
