namespace Tide;

// Explicitly selected game-window pictures live in the local journal. They are not in Run JSON,
// undo copies, diagnostic messages, Markdown exports or a feedback attachment list.
internal sealed record ArborPicture(long RunId,string Id,ArborPlace Place,int Round,long Ticks);
public sealed partial class Journal
{
    bool HasArborAlbum(){
        using var c=Command();
        c.CommandText="SELECT EXISTS(SELECT 1 FROM sqlite_master WHERE type='table' AND name='arbor_album')";
        return (long)c.ExecuteScalar()! ==1;
    }
    internal List<ArborPicture> Pictures(long runId){
        var list=new List<ArborPicture>();
        if(!Catalog.Sui||runId<=0||!HasArborAlbum())return list;
        using var c=Command();
        c.CommandText="SELECT token,area,origin,cell,kind,turn,stamp FROM arbor_album WHERE owner=$run ORDER BY stamp DESC,rowid DESC LIMIT 40";
        c.Parameters.AddWithValue("$run",runId);
        using var reader=c.ExecuteReader();
        while(reader.Read()){
            var key=new ArborPlace(reader.GetInt32(1),reader.GetInt32(2),reader.GetInt32(3),reader.GetString(4));
            int turn=reader.GetInt32(5);long stamp=reader.GetInt64(6);
            if(!key.Valid||stamp<0||stamp>DateTime.MaxValue.Ticks||turn is <1 or >120)continue;
            list.Add(new(runId,reader.GetString(0),key,turn,stamp));
        }
        return list;
    }
    internal ArborPicture SaveArborPicture(Run owner,ArborPlace place,int turn,BitmapSource frame){
        if(!Catalog.Sui||!ReferenceEquals(Current,owner)||owner.Id<=0||owner.Done||!place.Valid||
           turn is <1 or >120||frame.PixelWidth<32||frame.PixelHeight<32)
            throw new InvalidOperationException("位置已变化。");
        if(Pictures(owner.Id).Count>=40)throw new InvalidOperationException("相册已满。");
        int w=frame.PixelWidth,h=frame.PixelHeight;
        double k=Math.Min(1,Math.Min(1920d/w,1080d/h));
        BitmapSource copy=k==1?frame:new TransformedBitmap(frame,new ScaleTransform(k,k));
        if(copy.Format!=PixelFormats.Bgr24)copy=new FormatConvertedBitmap(copy,PixelFormats.Bgr24,null,0);
        var enc=new JpegBitmapEncoder{QualityLevel=88};
        enc.Frames.Add(BitmapFrame.Create(copy,null,null,null));
        using var stream=new MemoryStream();enc.Save(stream);
        if(stream.Length is <128 or >2097152)throw new InvalidOperationException("无法保存该尺寸。");
        string token=Guid.NewGuid().ToString("N");long now=DateTime.Now.Ticks;
        using var c=Command();
        c.CommandText="CREATE TABLE IF NOT EXISTS arbor_album(owner INTEGER NOT NULL,token TEXT NOT NULL,area INTEGER NOT NULL,origin INTEGER NOT NULL,cell INTEGER NOT NULL,kind TEXT NOT NULL,turn INTEGER NOT NULL,stamp INTEGER NOT NULL,jpg BLOB NOT NULL,PRIMARY KEY(owner,token))";
        c.ExecuteNonQuery();
        c.CommandText="INSERT INTO arbor_album(owner,token,area,origin,cell,kind,turn,stamp,jpg) VALUES($run,$id,$area,$gate,$cell,$name,$turn,$t,$data)";
        c.Parameters.AddWithValue("$run",owner.Id);c.Parameters.AddWithValue("$id",token);
        c.Parameters.AddWithValue("$area",place.Area);c.Parameters.AddWithValue("$gate",place.Origin);
        c.Parameters.AddWithValue("$cell",place.Cell);c.Parameters.AddWithValue("$name",place.Kind);
        c.Parameters.AddWithValue("$turn",turn);c.Parameters.AddWithValue("$t",now);
        c.Parameters.AddWithValue("$data",stream.ToArray());
        if(c.ExecuteNonQuery()!=1)throw new IOException();
        return new(owner.Id,token,place,turn,now);
    }
    internal BitmapSource? ReadArborPicture(ArborPicture p){
        if(!Catalog.Sui||!HasArborAlbum())return null;
        using var c=Command();
        c.CommandText="SELECT jpg FROM arbor_album WHERE owner=$run AND token=$id AND length(jpg) BETWEEN 128 AND 2097152";
        c.Parameters.AddWithValue("$run",p.RunId);c.Parameters.AddWithValue("$id",p.Id);
        if(c.ExecuteScalar() is not byte[] data)return null;
        using var s=new MemoryStream(data,false);
        var f=new JpegBitmapDecoder(s,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnDemand).Frames[0];
        if(f.PixelWidth is <1 or >1920||f.PixelHeight is <1 or >1080)return null;
        var result=new WriteableBitmap(f);result.Freeze();return result;
    }
    internal bool RemoveArborPicture(ArborPicture p){
        if(!Catalog.Sui||!HasArborAlbum())return false;
        using var c=Command();
        c.CommandText="DELETE FROM arbor_album WHERE owner=$run AND token=$id";
        c.Parameters.AddWithValue("$run",p.RunId);c.Parameters.AddWithValue("$id",p.Id);
        return c.ExecuteNonQuery()==1;
    }
}
