// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;

namespace Bento.Strategy;

// Cosmetic OCR differences are allowed only when exactly one current-theme ID matches.
public static class RelicNames
{
    public static string Fold(string name)=>string.Concat(name.Where(c=>!char.IsWhiteSpace(c)&&
        c is not ('“' or '”' or '「' or '」' or '"'))).Replace("氵酉","酒").Replace('—','-').Replace('－','-').Replace('–','-').Replace('：',':').ToUpperInvariant();
    // Only differences that can be mapped back to a complete name in this
    // chapter are candidates. Do not turn a partial line into a near match.
    static string Normalize(string text)=>Fold(text).Trim('\'','‘','’','＂')
        .Replace("氵少","沙").Replace("氵齐","济").Replace("氵台","治").Replace("氵去","法").Replace("冫京","凉");
    static readonly string[] grade={"-Α","-Β","-Γ"};
    public static string Series(string name){
        string n=Fold(name);
        return grade.Any(x=>n.EndsWith(x,StringComparison.Ordinal))?n.Substring(0,n.Length-2):n;
    }
    public static string[] Read(Dictionary<string,string> keys,string text)
    {
        var q=Normalize(text);
        if(q.Length<2||q.Length>64)return Array.Empty<string>();
        var possible=new HashSet<string>(StringComparer.Ordinal);
        void Try(string name){if(keys.ContainsKey(name))possible.Add(name);}
        Try(q);
        if(q.StartsWith("支暖",StringComparison.Ordinal))Try("支援"+q.Substring(2));
        for(int i=1;i<q.Length;i++)if(q[i] is '·' or '．' or '一' or '•' or '・' or '﹣' or '-' or '−'){
            var head=q.Substring(0,i);var tail=q.Substring(i+1);
            if(tail==""){if(keys.ContainsKey(head+"-Α"))Try(head);continue;}
            Try(head+"-"+tail);
            string mark=tail switch{"A"=>"Α","阝" or "Β"=>"Β","Y"=>"Γ",_=>""};
            if(mark!=""&&keys.ContainsKey(head))Try(head+"-"+mark);
        }
        if(possible.Count!=1)return Array.Empty<string>();
        var exact=possible.First();
        // OCR sometimes drops the entire suffix, including the hyphen. Never
        // promote an ambiguous stem to its lowest tier automatically.
        var result=new List<string>{keys[exact]};
        foreach(string x in grade)if(keys.TryGetValue(exact+x,out var item))result.Add(item);
        return result.ToArray();
    }
    public static Dictionary<string,string> Index(IEnumerable<Benefit> rules,int theme)
        =>rules.Where(x=>x.Theme==theme).GroupBy(b=>Fold(b.Name)).Where(g=>g.Key.Length>=2&&g.Count()==1)
            .ToDictionary(g=>g.Key,g=>g.First().Id);
}
