using KB=Tide.TacticLibrary;
using TacRow=Tide.TacticLibrary.Entry;
namespace Tide;

// An import can only add a short reading to an already verified observation.
// Personal approval is scoped to that exact observation, never to a whole batch.
internal sealed class TacticAddons {
    internal const string Key="sami-tactics-v1.briefs";
    internal record Extra(TacRow row,bool approved);
    internal readonly Dictionary<string,Extra> rows=new();
    internal bool damaged;
    internal static bool Fits(TacRow x,TacRow baseline){
        static bool Safe(string? s)=>!string.IsNullOrWhiteSpace(s)&&s.Length<=80&&
            !s.Any(ch=>char.IsControl(ch)||char.GetUnicodeCategory(ch)==System.Globalization.UnicodeCategory.Format)&&
            !s.Contains("://")&&!s.Contains("www.",StringComparison.OrdinalIgnoreCase);
        return x!=null&&Safe(x.quick)&&Safe(x.caution)&&
            x with{quick="",caution=""}==baseline with{quick="",caution=""};
    }
    internal static TacticAddons Load(Journal db){
        var store=new TacticAddons();
        var raw=db.Setting(Key);
        if(raw=="")return store;
        try{
            if(raw.Length>1000000)throw new JsonException();
            var list=JsonSerializer.Deserialize<Extra[]>(raw);
            if(list==null||list.Length>KB.All.Length)throw new JsonException();
            foreach(var item in list){
                if(item?.row==null)throw new JsonException();
                var orig=KB.All.FirstOrDefault(x=>x.Id==item.row.Id);
                if(orig==null||!Fits(item.row,orig)||(!orig.Brief&&!store.rows.TryAdd(orig.Id,item)))throw new JsonException();
            }
        }catch(JsonException){store.damaged=true;store.rows.Clear();}
        return store;
    }
    internal TacRow Approved(TacRow x)=>rows.TryGetValue(x.Id,out var a)&&a.approved?a.row:x;
    internal TacRow[] Inspect(byte[] bytes){
        if(damaged||bytes.Length is <2 or >1024000)throw new InvalidDataException();
        var pkg=JsonSerializer.Deserialize<KB.Pack>(bytes);
        if(pkg is not {theme:"sami",difficulty:15,schema:1,records:{Length:>0 and <=1500}})throw new InvalidDataException();
        var fresh=new List<TacRow>();var seen=new HashSet<string>();
        foreach(var x in pkg.records){
            if(x==null||!seen.Add(x.Id))throw new InvalidDataException();
            var orig=KB.All.FirstOrDefault(e=>e.Id==x.Id);
            if(orig==null)throw new InvalidDataException();
            if(x==orig)continue;
            if(!Fits(x,orig)||orig.Brief)throw new InvalidDataException();
            if(rows.TryGetValue(orig.Id,out var prior)){
                if(prior.row!=x)throw new InvalidDataException();
            }else fresh.Add(x);
        }
        return fresh.ToArray();
    }
    internal void Save(Journal db){
        if(damaged)throw new InvalidDataException();
        db.Set(Key,rows.Count==0?"":JsonSerializer.Serialize(rows.Values));
    }
}
public sealed partial class Shell {
    void ImportTacticBriefs(){
        if(closed||example||!Catalog.Sami)return;
        var chooser=new Microsoft.Win32.OpenFileDialog{Title="导入本地战术速读包",Filter="战术速读包 (*.json)|*.json",Multiselect=false};
        if(chooser.ShowDialog(this)!=true)return;
        try{
            var source=new FileInfo(chooser.FileName);
            if(source.Length is <2 or >1024000)throw new InvalidDataException();
            var store=TacticAddons.Load(db);
            var entries=store.Inspect(File.ReadAllBytes(source.FullName));
            if(entries.Length==0){Say("速读均已收录，没有重复写入。");return;}
            if(MessageBox.Show(this,$"匹配到 {entries.Length} 条新速读。存入战术库的待核列表？逐条采用后才会用于打法提示。","小刻的肉鸽便当 · 导入速读",
                MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes||closed||!Catalog.Sami)return;
            foreach(var x in entries)store.rows.Add(x.Id,new(x,false));
            store.Save(db);
            tacSelected=entries[0].Id;tacText="";tacStage=tacMove=0;tacMode=5;tacReturn=-1;
            OpenCoach(false,5);Say($"已导入 {entries.Length} 条待核速读，原片记录保留。");
        }catch(Exception e)when(e is JsonException or ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException){
            Say("导入未完成。请检查包格式、原片依据、重复记录与速读冲突。");
        }
    }
}
