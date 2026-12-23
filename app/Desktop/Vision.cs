global using System;
global using System.IO;
global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Media.Imaging;
global using System.Collections.Generic;
global using System.Linq;
global using System.Text;
global using System.Text.Json;
global using System.Threading.Tasks;
global using System.Diagnostics;
global using System.Runtime.InteropServices;
global using System.Windows.Interop;
global using System.Windows.Input;
global using System.Windows.Threading;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Globalization;
using System.Runtime.InteropServices.WindowsRuntime;

namespace Tide;
public record Box(string text, double x, double y, double w, double h);
public static class LocalVision
{
    public static BitmapSource Load(string file)
    {
        using var input = File.OpenRead(file);
        var d = System.Windows.Media.Imaging.BitmapDecoder.Create(input, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnDemand);
        var first = d.Frames[0];
        if (first.PixelWidth < 10 || first.PixelHeight < 10 || (long) first.PixelWidth * first.PixelHeight > 34000000)
            throw new InvalidDataException("图片尺寸超出范围，请截取游戏窗口。");
        var pic = new FormatConvertedBitmap(first, PixelFormats.Bgra32, null, 0);
        int stride = (pic.PixelWidth * 4);
        var buf = new byte[pic.PixelHeight * stride];
        pic.CopyPixels(buf,stride,0);
        var result = BitmapSource.Create(pic.PixelWidth,pic.PixelHeight,96,96,PixelFormats.Bgra32,null,buf,stride);
        result.Freeze(); return result;
    }
    public static void Save(BitmapSource image,string path)
    {
        using var stream = File.Create(path);
        var enc = new PngBitmapEncoder(); enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image)); enc.Save(stream);
    }
    public static async Task<Box[]> Read(BitmapSource image)
    {
        var ocr = OcrEngine.TryCreateFromLanguage(new Language("zh-CN"));
        if(ocr == null) throw new Exception("Windows 未安装中文 OCR，请先手动选关。");
        double factor = Math.Min(2,Math.Min(OcrEngine.MaxImageDimension/(double)Math.Max(image.PixelWidth,image.PixelHeight),2400.0/image.PixelWidth));
        BitmapSource src=image;
        if (Math.Abs(factor-1)>0.01) src=new TransformedBitmap(image,new ScaleTransform(factor,factor));
        if(src.Format!=PixelFormats.Bgra32) src=new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0);
        int w=src.PixelWidth,h=src.PixelHeight;
        var pixels=new byte[w*h*4]; src.CopyPixels(pixels,w*4,0);
        using var data=SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(),BitmapPixelFormat.Bgra8,w,h,BitmapAlphaMode.Ignore);
        var lines=(await ocr.RecognizeAsync(data)).Lines;
        var list=new List<Box>();
        foreach(var line in lines){
            var words=line.Words;
            var part=new List<OcrWord>();
            void Emit(){
                if(part.Count==0)return;
                var x=part.Min(r=>r.BoundingRect.Left);var y=part.Min(r=>r.BoundingRect.Top);
                var r=part.Max(r=>r.BoundingRect.Right);var b=part.Max(r=>r.BoundingRect.Bottom);
                list.Add(new Box(string.Concat(part.Select(k=>k.Text)),Math.Round(x/factor,1),Math.Round(y/factor,1),Math.Round((r-x)/factor,1),Math.Round((b-y)/factor,1)));
                part.Clear();
            }
            foreach(var word in words){
                if(part.Count>0 && word.BoundingRect.Left-part.Last().BoundingRect.Right>Math.Max(10,word.BoundingRect.Height*.95))Emit();
                part.Add(word);
            }
            Emit();
        }
        return list.ToArray();
    }
}

