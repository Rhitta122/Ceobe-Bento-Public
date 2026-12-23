// SPDX-License-Identifier: AGPL-3.0-only
// Copyright (C) 2026 时夜

using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Bento.Strategy;

Console.OutputEncoding = new UTF8Encoding(false);
Console.InputEncoding = new UTF8Encoding(false);
var opts=new JsonSerializerOptions{PropertyNameCaseInsensitive=true,Converters={new JsonStringEnumConverter()}};
#if NET8_0_OR_GREATER
opts.UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow;
#endif
#if NET9_0_OR_GREATER
opts.RespectRequiredConstructorParameters=true;
#endif
if(args.SequenceEqual(new[]{"--test"}))
{
    SelfTest.Check();
    return 0;
}
int errors=0;
if(args.SequenceEqual(new[]{"--rules"}))
{
    Console.WriteLine(JsonSerializer.Serialize(Export.Rules(),opts));
    return 0;
}
if(args.SequenceEqual(new[]{"--help"})){
    Console.WriteLine("Bento: stdin JSON Lines -> stdout JSON Lines; default: routes. Options: --roster | --test | --rules | --help");
    return 0;
}
bool roster=args.SequenceEqual(new[]{"--roster"});
if(!roster&&args.Length!=0){Console.Error.WriteLine("Unknown option. Run with --help.");return 2;}
static void Unique(JsonElement value)
{
    if(value.ValueKind==JsonValueKind.Object){
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var p in value.EnumerateObject()){
            if(!seen.Add(p.Name))throw new JsonException();
            Unique(p.Value);
        }
    }else if(value.ValueKind==JsonValueKind.Array)
        foreach(var item in value.EnumerateArray())Unique(item);
}
static bool MissingId(string? id)=>string.IsNullOrWhiteSpace(id)||id.Length>160;
while(Console.ReadLine() is string text)
{
    try
    {
        if(text.Length>1_048_576)throw new ArgumentException();
        using var parsed=JsonDocument.Parse(text,new JsonDocumentOptions{MaxDepth=16});
        var root=parsed.RootElement;
        if(root.ValueKind!=JsonValueKind.Object)throw new JsonException();
        Unique(root);
        if(roster){
            var d=root.Deserialize<Draft>(opts)??throw new JsonException();
            if(MissingId(d.Id)||d.Needs is not {Length:>0 and <=64} ||d.Crew is not {Length:<=64} ||
               d.Offers is not {Length:<=32} ||d.Seats is <0 or >3 || d.Seats>0&&d.Offers.Length>8 ||
               d.Offers.Any(b=>b==null||b.Member==null) ||
               d.Crew.Concat(d.Offers.Select(b=>b.Member)).Any(m=>m==null||MissingId(m.Id)||
                   m.Options is not {Length:>0 and <=8} || m.Options.Any(s=>s==null))||
               d.Offers.DistinctBy(b=>b.Member.Id).Count()!=d.Offers.Length)
                throw new ArgumentException();
            var team=new Roster(d.Needs,d.Crew,d.Budget,d.Reserve,d.Capacity);
            var ranking=team.Rank(d.Offers);
            var temporary=d.Seats==0?null:team.Hire(d.Offers,d.Seats);
            Console.WriteLine(JsonSerializer.Serialize(new{d.Id,team.Before,ranking,temporary},opts));
            continue;
        }
        var query=root.Deserialize<Query>(opts)??throw new JsonException();
        if(MissingId(query.Id)||query.Map==null||!root.GetPropertyIgnoreCase("Map").HasProperty("Here")||
           query.Limit is {Trials:>500000} or {Width:>8192} or {Horizon:>128})
            throw new ArgumentException();
        var sw=Stopwatch.StartNew();
        var advice=RoutePlanner.Plan(query.Map,query.Limit);
        sw.Stop();
        Console.WriteLine(JsonSerializer.Serialize(new{query.Id,ms=sw.Elapsed.TotalMilliseconds,advice},opts));
    }
    catch(Exception e) when(e is JsonException or ArgumentException or OverflowException)
    {
        errors++;
        Console.WriteLine(JsonSerializer.Serialize(new{error=e.GetType().Name}));
    }
}
return errors>0 ? 1 : 0;
internal record Query(string Id, Expedition Map, SearchLimit? Limit=null);
internal record Draft(string Id, Need[] Needs, Member[] Crew, Bid[] Offers,
    int? Budget=null,int Reserve=0,int Capacity=0,int Seats=0);

internal static class Fields
{
    public static JsonElement GetPropertyIgnoreCase(this JsonElement value,string name)
    {
        foreach(var p in value.EnumerateObject())
            if(p.Name.Equals(name,StringComparison.OrdinalIgnoreCase))return p.Value;
        throw new JsonException();
    }
    public static bool HasProperty(this JsonElement value,string name) =>
        value.EnumerateObject().Any(p=>p.Name.Equals(name,StringComparison.OrdinalIgnoreCase));
}
