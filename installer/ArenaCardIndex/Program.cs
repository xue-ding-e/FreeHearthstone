using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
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
        if (row.TryGetProperty("name",out var label) && label.GetString() is { Length: > 0 } title)
            names.Add((row.GetProperty("dbfId").GetInt32(),row.GetProperty("id").GetString()!),title);
}
var meta = OfflinePoolPolicy.Load();
meta.ValidateRegistration();
var standard = RulesetCatalog.Heroes(MatchMode.StandardRanked).SelectMany(h => RulesetCatalog.CardPool(MatchMode.StandardRanked,h,new()))
    .Select(c=>c.AssetId).ToHashSet();
var wild = RulesetCatalog.Heroes(MatchMode.WildRanked).SelectMany(h => RulesetCatalog.CardPool(MatchMode.WildRanked,h,new()))
    .Select(c=>c.AssetId).ToHashSet();
var all = Cards.All.Where(c=>c.AssetId>0 && Cards.FromAssetId(c.AssetId)?.Id==c.Id)
    .OrderBy(c=>c.AssetId).ToArray();
var ids = new HashSet<string>(StringComparer.Ordinal);
var dbfs = new HashSet<int>();
using var output=new StreamWriter(new FileStream(args[0],FileMode.CreateNew,FileAccess.Write,FileShare.None),new UTF8Encoding(false));
output.WriteLine("arena-card-index-v1\t"+meta.ActiveMetaId);
foreach (var card in all)
{
    if (!dbfs.Add(card.AssetId) || !ids.Add(card.Id)) throw new InvalidDataException("ambiguous dbf");
    int flags=(standard.Contains(card.AssetId)?1:0)|(wild.Contains(card.AssetId)?2:0)|
        (FabledRules.IsCompanion(card.Id)?4:0)|(card.Implemented?8:0)|(DeckbuildingRules.HasSideboard(card.Id)?16:0);
    bool found=names.TryGetValue((card.AssetId,card.Id),out var zh);
    if (args.Length==2 && !found && (flags&3)!=0) throw new InvalidDataException("Missing official name for "+card.Id);
    string label=found?zh!:card.Id;
    string name=string.Concat(label.Where(c=>!char.IsControl(c))).Trim();
    output.WriteLine(string.Join("\t",card.AssetId,card.Id,card.Class,(int)card.Set,flags,name));
}
Console.WriteLine($"pool={meta.ActiveMetaId} records={ids.Count} standard={standard.Count} wild={wild.Count}");
Console.WriteLine($"zhCN={all.Count(c=>names.ContainsKey((c.AssetId,c.Id)))}");
foreach(var prefix in new[]{"CAP_","BE_","JAIL_"})
    Console.WriteLine($"{prefix} admitted={all.Count(c=>c.Id.StartsWith(prefix,StringComparison.Ordinal)&&standard.Contains(c.AssetId))}");
