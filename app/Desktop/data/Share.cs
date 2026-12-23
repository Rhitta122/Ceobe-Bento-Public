using System;
using System.Collections.Generic;
using System.Linq;

namespace Tide;

/// <summary>Tomimi 黑流分享格式 v1。只重建本地明确支持的字段，不发送未知物品名。</summary>
public static class Share
{
    // 这里的顺序是 URL 使用的编号，与道具表及当前持有顺序无关。
    static readonly string[] RelicNames = {
        "追忆","猎犬咖啡","怦然信标","探测先锋","猎印","厄运火杆","竞技场贵宾券","残破合影",
        "恐鱼干","迷迭香之拥","“黑夜呢喃”","《大静谧》","重力蔑视机关","襁褓巨龙","襁褓九头蛇"
    };
    static readonly string[] Effects = { "黑流地脉", "倾斜沙丘", "源石之城" };

    // 读取现有分享参数中的关卡变体。旧背包及天气不应污染另一次运行。
    static (int? Config, int? Elite) ReadVariant(string value)
    {
        string data = value.Replace('-', '+').Replace('_', '/');
        if (data.Length is 0 or > 1024) throw new FormatException("Tomimi 关卡参数长度异常");
        byte[] bytes = Convert.FromBase64String(data.PadRight((data.Length+3)/4*4, '='));
        int i=0;
        int Read()
        {
            int number=0;
            for (int bit=0; bit<=28 && i<bytes.Length; bit+=7)
            {
                int b=bytes[i++];
                if (bit==28 && b>7) break;
                number |= (b&127)<<bit;
                if (b<128) return number;
            }
            throw new FormatException("Tomimi 参数不完整");
        }
        if (Read()!=1 || Read()!=5) throw new FormatException("只支持黑流树海分享格式 v1");
        int flags=Read(), n=Read();
        if (flags>63 || n>bytes.Length) throw new FormatException("Tomimi 参数超出范围");
        for (int j=0;j<n;j++) if ((Read()&1)!=0) Read();
        for (int bit=1;bit<=8;bit*=2) if ((flags&bit)!=0) Read();
        int? config=(flags&16)!=0 ? Read() : null;
        int? elite=(flags&32)!=0 ? Read() : null;
        if (i!=bytes.Length || elite>1) throw new FormatException("Tomimi 关卡变体参数异常");
        return (config,elite);
    }

    public static string Build(string url, int difficulty, int floor, IEnumerable<string> relics, out string[] missing, int? ingots=null)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme!="https" ||
            uri.Host!="tomimi.dev" || !uri.IsDefaultPort || uri.UserInfo.Length>0 ||
            !uri.AbsolutePath.StartsWith("/zh/stages/",StringComparison.Ordinal))
            throw new ArgumentException("需要 Tomimi 中文关卡地址",nameof(url));
        int? config=null,elite=null;
        var query=new List<string>();
        foreach (string part in uri.Query.TrimStart('?').Split('&',StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.StartsWith("state=",StringComparison.Ordinal))
                (config,elite)=ReadVariant(Uri.UnescapeDataString(part[6..]));
            else query.Add(part);
        }

        var omitted=new List<string>();
        var chosen=new List<int>();
        var variations=new Dictionary<int,string>();
        int layers=0;
        foreach(string text in relics)
        {
            string raw=text?.Trim()??"";
            if(raw.Length==0) continue;
            string name=raw.Trim('“','”','"');
            int effect=Array.IndexOf(Effects,name);
            if(effect>=0) { variations.TryAdd(effect,raw); continue; }
            int id=Array.IndexOf(RelicNames,raw);
            if (id<0 && name=="黑夜呢喃") id=10;
            if (id<0 && name=="大静谧") id=11;
            if (id<0) { omitted.Add(raw); continue; }
            if (id==3) layers++;
            if (!chosen.Contains(id)) chosen.Add(id);
        }
        // 同一关只能携带一种地块效果。冲突时不替玩家选，明确返回遗漏项。
        int? variation=variations.Count==1 ? variations.Keys.First() : null;
        if(variations.Count>1) omitted.AddRange(variations.Values);
        if(layers>6) { chosen.Remove(3); omitted.Add("探测先锋（超过 6 层）"); }
        int? diff=difficulty is >=0 and <=16 ? difficulty : null;
        int? chosenFloor=floor is >=1 and <=6 ? floor : null;
        if(difficulty>16) omitted.Add("难度 "+difficulty);
        if(floor>6) omitted.Add("楼层 "+floor);
        missing=omitted.Distinct().ToArray();

        int?[] fields={variation,diff,ingots is >=0 and <=9999?ingots:null,chosenFloor,config,elite};
        int mask=0;
        for (int i=0;i<fields.Length;i++) if (fields[i].HasValue) mask|=1<<i;
        if(mask!=0 || chosen.Count>0)
        {
            var bytes=new List<byte>{1,5,(byte)mask,(byte)chosen.Count};
            foreach(int v in chosen)
            {
                bool stacked=v==3;
                bytes.Add((byte)(v*2+(stacked?1:0)));
                if(stacked) bytes.Add((byte)layers);
            }
            foreach(int? field in fields)
            {
                if(!field.HasValue) continue;
                int x=field.Value;
                while(x>=128) { bytes.Add((byte)((x&127)|128)); x>>=7; }
                bytes.Add((byte)x);
            }
            string token=Convert.ToBase64String(bytes.ToArray()).TrimEnd('=').Replace('+','-').Replace('/','_');
            query.Add("state="+token);
        }
        return uri.GetLeftPart(UriPartial.Path)+(query.Count==0 ? "" : "?"+string.Join("&",query))+uri.Fragment;
    }
}
