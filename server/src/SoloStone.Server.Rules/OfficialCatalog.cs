using System.Text;
using SabberStoneCore.Model;

namespace SoloStone.Server.Rules;

// The same generated catalog powers the desktop library, the CLI and MCP. IDs, never localized
// strings, are wire identifiers. An unverified label must not be silently turned into a translation.
public sealed record CatalogEntry(int Dbf,string Id,string Name,string Class,int Set,int Flags)
{
    public bool Standard=>(Flags&1)!=0;
    public bool Wild=>(Flags&2)!=0;
    public bool Implemented=>(Flags&8)!=0;
}
public static class OfficialCatalog
{
    private static readonly Lazy<IReadOnlyDictionary<string,CatalogEntry>> Loaded=new(Read);
    public static IEnumerable<CatalogEntry> All=>Loaded.Value.Values;
    public static string Name(string? id) => string.IsNullOrWhiteSpace(id)?"—":
        Loaded.Value.TryGetValue(id,out var record)?record.Name:id;
    public static SoloStone.Server.Protocol.PlayerViewDto Localize(SoloStone.Server.Protocol.PlayerViewDto input)
    {
        SoloStone.Server.Protocol.EntityViewDto Label(SoloStone.Server.Protocol.EntityViewDto entity)=>
            entity with {Name=Name(entity.CardId),Text=null};
        SoloStone.Server.Protocol.SideDto Side(SoloStone.Server.Protocol.SideDto side)=> side with {
            Hero=Label(side.Hero),Power=Label(side.Power),Weapon=side.Weapon==null?null:Label(side.Weapon),
            Board=side.Board.Select(Label).ToArray()
        };
        return input with {Own=Side(input.Own),Opponent=Side(input.Opponent),Hand=input.Hand.Select(Label).ToArray(),
            Choices=input.Choices.Select(Label).ToArray(),Secrets=input.Secrets.Select(Label).ToArray()};
    }
    private static IReadOnlyDictionary<string,CatalogEntry> Read()
    {
        var rows=new Dictionary<string,CatalogEntry>(StringComparer.Ordinal);
        using var source=typeof(OfficialCatalog).Assembly.GetManifestResourceStream("FreeHearthstone.Catalog");
        if(source==null) return rows;
        using var input=new StreamReader(source,new UTF8Encoding(false,true));
        if(input.ReadLine()!="arena-card-index-v1\t"+OfflinePoolPolicy.Load().ActiveMetaId)
            throw new InvalidDataException("catalog_pool_mismatch");
        while(input.ReadLine() is string text)
        {
            var f=text.Split('\t');
            if(f.Length!=6 || !int.TryParse(f[0],out int dbf) || !int.TryParse(f[3],out int set) ||
                !int.TryParse(f[4],out int flags) || !Cards.TryFromId(f[1],out var c) || c.AssetId!=dbf ||
                f[5].Length==0 || f[5].Any(char.IsControl)) throw new InvalidDataException("catalog_pair_mismatch");
            rows.Add(c.Id,new(dbf,c.Id,f[5],f[2],set,flags));
        }
        return rows;
    }
}
