using System.Text.RegularExpressions;

namespace Tide;

// Keep only sanitised text and a flattened copy of the picture. Neither a
// filename nor a source path is part of a report or a GitHub request.
internal sealed record IssueDraft(string Title,string Body,SupportReport Visible,string Id){
    static string Code(string text){
        // GitHub indented code block, including angle brackets, fences and mentions.
        return "\n\n    "+text.Replace("\r\n","\n").Replace('\r','\n').Replace("\n","\n    ")+"\n\n";
    }
    internal static IssueDraft Freeze(SupportReport report,string id){
        var title=report.Description.Split('\r','\n')[0].Replace('@','＠');
        if(!Regex.IsMatch(id,@"\A[a-f0-9]{12}\z"))throw new InvalidDataException();
        var body="**小刻的肉鸽便当** · 反馈编号 "+id+Code(report.Description);
        if(report.LogText.Length>0)body+="<details><summary>诊断日志（已脱敏）</summary>"+Code(report.LogText)+"</details>\n\n";
        if(report.Script.Length>0)body+="<details><summary>复现脚本（仅供阅读，请勿直接运行）</summary>"+Code(report.Script)+"</details>\n\n";
        if(report.Photo!=null){
            var img=report.Photo;
            body+=$"<details><summary>截图 · {img.Width} × {img.Height} · 复制下方代码，在小刻的问题反馈中选择「查看工单截图」</summary>"
                +Code(img.Packet)+"</details>\n";
        }
        if(body.Length>62000)throw new InvalidDataException("请缩短脚本或取消截图。");
        return new(title,body,report,id);
    }
    internal static string NewId()=>Guid.NewGuid().ToString("N")[..12];
    internal static byte[] PickedFile(string path,bool image){
        if(!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\",StringComparison.Ordinal)||
            path.AsSpan(2).Contains(':')||new DriveInfo(Path.GetPathRoot(path)!).DriveType==DriveType.Network)
            throw new InvalidDataException();
        string ext=Path.GetExtension(path).ToLowerInvariant();
        if(image?ext is not (".png" or ".jpg" or ".jpeg"):
           ext is not (".txt" or ".json" or ".py" or ".lua" or ".ps1" or ".js" or ".cs" or ".yaml" or ".yml"))
            throw new InvalidDataException();
        using var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(s.Length<1||s.Length>(image?12*1024*1024:20000))throw new InvalidDataException();
        using var bin=new BinaryReader(s);
        return bin.ReadBytes((int)s.Length);
    }
    internal static string ScriptText(byte[] raw){
        if(raw.Length>20000)throw new InvalidDataException();
        var text=new UTF8Encoding(false,true).GetString(raw).TrimStart('\ufeff');
        if(text.Length>6000||text.Any(c=>char.IsControl(c)&&c is not ('\r' or '\n' or '\t'))||
            Regex.IsMatch(text,@"(?i)-----BEGIN|PRIVATE KEY|openssh-key|ssh-(rsa|ed25519)"))throw new InvalidDataException();
        text=SupportReport.Clean(text,6000);
        if(text.Length==0||text.Length>7000)throw new InvalidDataException();
        return text;
    }
}

internal sealed class IssuePhoto {
    const string Prefix="BENTO-JPG-1:";
    const int Max=19500;
    internal readonly byte[] Bytes;
    internal readonly BitmapSource Preview;
    internal int Width=>Preview.PixelWidth;
    internal int Height=>Preview.PixelHeight;
    internal string Packet=>Prefix+Convert.ToBase64String(Bytes);
    IssuePhoto(byte[] bytes){
        Bytes=bytes;
        Preview=Decode(bytes,true);
        Preview.Freeze();
    }
    static BitmapSource Decode(byte[] src,bool small){
        if(src.Length<12||src.Length>(small?Max:12*1024*1024))throw new InvalidDataException();
        bool jpg=src[0]==255&&src[1]==216&&src[2]==255;
        if(!jpg&&(small||!src.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})))throw new InvalidDataException();
        var stream=new MemoryStream(src,false);
        BitmapDecoder reader=jpg?new JpegBitmapDecoder(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnDemand):
            new PngBitmapDecoder(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnDemand);
        var frame=reader.Frames[0];int w=frame.PixelWidth,h=frame.PixelHeight;
        if(w<=0||h<=0||w>10000||h>10000||(long)w*h>36000000||(small&&(w>1280||h>960)))throw new InvalidDataException();
        return frame;
    }
    internal static IssuePhoto Unpack(string text){
        if(text.Length>28000||!text.Trim().StartsWith(Prefix,StringComparison.Ordinal))throw new InvalidDataException();
        return new IssuePhoto(Convert.FromBase64String(text.Trim()[Prefix.Length..]));
    }
    internal static IssuePhoto Compress(byte[] input){
        var src=Decode(input,false);
        double scale=Math.Min(1,Math.Min(1280d/src.PixelWidth,960d/src.PixelHeight));
        // Render on an opaque background to drop metadata and hidden transparent pixels.
        for(int i=0;i<9;i++,scale*=0.79){
            int w=Math.Max(1,(int)(src.PixelWidth*scale)),h=Math.Max(1,(int)(src.PixelHeight*scale));
            var visual=new DrawingVisual();RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
            using(var dc=visual.RenderOpen()){
                var rect=new Rect(0,0,w,h);
                dc.DrawRectangle(Brushes.White,null,rect);dc.DrawImage(src,rect);
            }
            var surface=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            surface.Render(visual);
            foreach(var quality in new[]{84,63}){
                var encoder=new JpegBitmapEncoder{QualityLevel=quality};
                encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(surface,PixelFormats.Bgr24,null,0)));
                using var dest=new MemoryStream();
                encoder.Save(dest);
                if(dest.Length<=Max)return new IssuePhoto(dest.ToArray());
            }
        }
        throw new InvalidDataException();
    }
}
