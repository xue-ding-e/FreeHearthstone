using System.Text;
using SabberStoneCore.Model;
using SabberStoneCore.Loader;
using SabberStoneCore.Actions;

namespace SoloStone.Server.Rules;

// The same generated catalog powers the desktop library, the CLI and MCP. IDs, never localized
// strings, are wire identifiers. An unverified label must not be silently turned into a translation.
public sealed record CatalogEntry(int Dbf,string Id,string Name,string Class,int Set,int Flags)
{
    public string? RulesText => LeechingPoisonRules.PlainText(Id, LeechingPoisonRules.DefaultLasting);
    public string? LifestealDuration => LeechingPoisonRules.IsAffected(Id)
        ? (LeechingPoisonRules.DefaultLasting ? "weapon" : "turn") : null;
    public bool Standard=>(Flags&1)!=0;
    public bool Wild=>(Flags&2)!=0;
    public bool Implemented=>!HeroPortrait && (Flags&8)!=0;
    public bool WildCollection=>(Flags&32)!=0;
    public bool HeroPortrait=>(Flags&64)!=0;
    public bool EquivalentPrinting=>(Flags&128)!=0;
    public bool DifferentPrinting=>(Flags&256)!=0;
    public string? CanonicalId=>EquivalentPrinting||HeroPortrait ? ConstructedIds.Lookup(Dbf)?.Target : null;
}
public static class OfficialCatalog
{
    // These bits admit a token only inside the corresponding assembled sideboard.
    // They cannot authorize a main-deck slot, collectible grant or format change.
    public static int ComponentFlags(Card card) =>
        DeckbuildingRules.Eligible(DeckbuildingRules.Zilliax, card, SabberStoneCore.Enums.FormatType.FT_WILD)
            ? ZilliaxRules.IsModule(card) ? 512 : 1024 : 0;
    private static readonly Lazy<IReadOnlyDictionary<string,CatalogEntry>> Loaded=new(Read);
    public static IEnumerable<CatalogEntry> All=>Loaded.Value.Values;
    public static string Name(string? id) => string.IsNullOrWhiteSpace(id)?"—":
        Loaded.Value.TryGetValue(id,out var record)?record.Name:id;
    public static SoloStone.Server.Protocol.PlayerViewDto Localize(SoloStone.Server.Protocol.PlayerViewDto input,
        bool lastingPoison = LeechingPoisonRules.DefaultLasting)
    {
        SoloStone.Server.Protocol.EntityViewDto Label(SoloStone.Server.Protocol.EntityViewDto entity)=>
            entity with {Name=Name(entity.CardId),Text=LeechingPoisonRules.PlainText(entity.CardId,lastingPoison)};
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
                !int.TryParse(f[4],out int flags) || dbf<=0 || (flags&~2047)!=0 ||
                f[5].Length==0 || f[5].Any(char.IsControl)) throw new InvalidDataException("catalog_pair_mismatch");
            var row=ConstructedIds.Lookup(dbf);
            int expected=row==null ? 0 : row.Portrait ? 64 : row.Equivalent ? 128 : 256;
            if ((flags&448)!=expected || (flags&1536) != ComponentFlags(Cards.FromAssetId(dbf)) || (row==null
                ? !Cards.TryFromId(f[1],out var c) || c.AssetId!=dbf
                : row.Id!=f[1] || row.TargetCard()?.Class.ToString()!=f[2] ||
                  (row.Portrait || !row.Equivalent) && (flags&3)!=0))
                throw new InvalidDataException("catalog_pair_mismatch");
            rows.Add(f[1],new(dbf,f[1],f[5],f[2],set,flags));
        }
        return rows;
    }
}
