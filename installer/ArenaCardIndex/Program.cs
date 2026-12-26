using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Loader;
using SoloStone.Server.Core;
using SoloStone.Server.Rules;

// Only the engine can grant admission. Optionally localize display names by exact
// DBF + card id pairs in a pinned public HearthstoneJSON file. No client or saves.
if (args.Length is <1 or >2 || File.Exists(args[0])) throw new ArgumentException("Expected a fresh TSV output and optional zhCN data.");
var names = new Dictionary<(int,string),string>();
if (args.Length == 2)
{
    var info = new FileInfo(args[1]);
    if (info.Length > 64*1024*1024 || info.Attributes.HasFlag(FileAttributes.ReparsePoint))
        throw new InvalidDataException("Unexpected localization file.");
    byte[] data = File.ReadAllBytes(info.FullName);
    if (Convert.ToHexStringLower(SHA256.HashData(data)) != "7106ef0f0de5de78e10b0e8e0358efe6b1db780c90614ef933a2461aa47a7029")
        throw new InvalidDataException("Use the pinned 258741 zhCN cards.json.");
    using var json = JsonDocument.Parse(data);
    foreach (var row in json.RootElement.EnumerateArray())
    {
        var id = row.GetProperty("id").GetString()!;
        if (id is "ICC_221" or "ICC_221e" or "CORE_ICC_221" or "FB_Champs_ICC_221" or "FB_Champs_ICC_221e")
        {
            bool original=id.StartsWith("FB_Champs_",StringComparison.Ordinal);
            string rulesId=id.EndsWith("e",StringComparison.Ordinal)?LeechingPoisonRules.EnchantmentId:LeechingPoisonRules.SpellId;
            int expected=id switch {
                "FB_Champs_ICC_221"=>55784, "FB_Champs_ICC_221e"=>55783,
                "CORE_ICC_221"=>LeechingPoisonRules.ReprintDbf,
                "ICC_221"=>LeechingPoisonRules.SpellDbf, _=>LeechingPoisonRules.EnchantmentDbf
            };
            if (row.GetProperty("dbfId").GetInt32()!=expected ||
                row.GetProperty("text").GetString()!=LeechingPoisonRules.ChineseText(rulesId,original))
                throw new InvalidDataException("Check poison text "+id);
        }
        if (row.TryGetProperty("name",out var label) && label.GetString() is { Length: > 0 } title)
            names.Add((row.GetProperty("dbfId").GetInt32(),row.GetProperty("id").GetString()!),title);
    }
}
var meta = OfflinePoolPolicy.Load();
meta.ValidateRegistration();
var standard = RulesetCatalog.Heroes(MatchMode.StandardRanked).SelectMany(h => RulesetCatalog.CardPool(MatchMode.StandardRanked,h,new()))
    .Select(c=>c.AssetId).ToHashSet();
var wild = RulesetCatalog.Heroes(MatchMode.WildRanked).SelectMany(h => RulesetCatalog.CardPool(MatchMode.WildRanked,h,new()))
    .Select(c=>c.AssetId).ToHashSet();
var all = Cards.All.Where(c=>c.AssetId>0 && Cards.FromAssetId(c.AssetId)?.Id==c.Id)
    .Select(SabberStoneCore.CardSets.Client.ConstructedPrintings.Current)
    .OrderBy(c=>c.AssetId).ToArray();
var ids = new HashSet<string>(StringComparer.Ordinal);
var dbfs = new HashSet<int>();
using var output=new StreamWriter(new FileStream(args[0],FileMode.CreateNew,FileAccess.Write,FileShare.None),new UTF8Encoding(false));
output.WriteLine("arena-card-index-v1\t"+meta.ActiveMetaId);
foreach (var card in all)
{
    if (!dbfs.Add(card.AssetId) || !ids.Add(card.Id)) throw new InvalidDataException("ambiguous dbf");
    int flags=OfficialCatalog.ComponentFlags(card)|(ConstructedIds.Lookup(card.AssetId)?.Portrait==true?64:0)|
        (standard.Contains(card.AssetId)?1:0)|(wild.Contains(card.AssetId)?2:0)|
        (FabledRules.IsCompanion(card.Id)?4:0)|(card.Implemented?8:0)|(DeckbuildingRules.HasSideboard(card.Id)?16:0)|(WildCatalog.IsPrinting(card)?32:0);
    bool found=names.TryGetValue((card.AssetId,card.Id),out var zh);
    if (args.Length==2 && !found && (flags&3)!=0) throw new InvalidDataException("Missing official name for "+card.Id);
    string label=found?zh!:card.Id;
    string name=string.Concat(label.Where(c=>!char.IsControl(c))).Trim();
    output.WriteLine(string.Join("\t",card.AssetId,card.Id,card.Class,(int)card.Set,flags,name));
}
// Identity-only rows never add a second collectible, portrait or combat script.
foreach (var row in ConstructedIds.All.OrderBy(v=>v.Dbf))
{
    if (dbfs.Contains(row.Dbf))
    {
        if (Cards.FromAssetId(row.Dbf)?.Id!=row.Id) throw new InvalidDataException("conflicting identity");
        continue;
    }
    var target=SabberStoneCore.CardSets.Client.ConstructedPrintings.Current(row.TargetCard())
        ?? throw new InvalidDataException("missing target "+row.Id);
    if (!dbfs.Add(row.Dbf) || !ids.Add(row.Id)) throw new InvalidDataException("duplicate identity");
    int flags=row.Portrait?64:row.Equivalent?128:256;
    if (row.Equivalent)
    {
        if (ConstructedIds.DeckCard(row.Dbf)?.Id!=row.Target) throw new InvalidDataException("invalid printing "+row.Id);
        flags|=(standard.Contains(target.AssetId)?1:0)|(wild.Contains(target.AssetId)?2:0)|
            (target.Implemented?8:0)|(DeckbuildingRules.HasSideboard(target.Id)?16:0)|32;
    }
    if (!names.TryGetValue((row.Dbf,row.Id),out var zh) && args.Length==2)
        throw new InvalidDataException("Missing official name for "+row.Id);
    output.WriteLine(string.Join("\t",row.Dbf,row.Id,target.Class,row.Portrait?17:1810,flags,
        string.Concat((zh??row.Id).Where(c=>!char.IsControl(c))).Trim()));
}
Console.WriteLine($"pool={meta.ActiveMetaId} records={ids.Count} standard={standard.Count} wild={wild.Count}");
Console.WriteLine($"zhCN={all.Count(c=>names.ContainsKey((c.AssetId,c.Id)))}");
foreach(var prefix in new[]{"CAP_","BE_","JAIL_"})
    Console.WriteLine($"{prefix} admitted={all.Count(c=>c.Id.StartsWith(prefix,StringComparison.Ordinal)&&standard.Contains(c.AssetId))}");
