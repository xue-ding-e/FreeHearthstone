using System.Diagnostics;
using System.Text;
using System.Text.Json;
using SabberStoneCore.Model;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

namespace SoloStone.MatchLab;

// Standalone checks for the local host-rules preference file and the restore policy. Run with:
//   dotnet run -c Release --project server/tests/SoloStone.MatchLab.Tests -- --host-rules
// No game window, server or player identity is created; all files live in a temp directory.
internal static class HostRulesChecks
{
    internal static int Run()
    {
        var originalRoot = DisplaySettings.Root;
        var baseDir = Directory.CreateTempSubdirectory("solo-host-rules-").FullName;
        var root = Path.Combine(baseDir, "settings");
        Directory.CreateDirectory(root);
        DisplaySettings.Root = root;
        var links = new List<string>();
        try
        {
            var cards = Cards.All.Select(c => c.Id).Where(HostRules.KnownCard).Distinct(StringComparer.Ordinal).ToArray();
            var heroes = RulesetCatalog.Heroes(MatchMode.StandardRanked).ToArray();
            Check(cards.Length >= 300, "card catalog too small for host-rules checks");
            Check(heroes.Length >= 8, "hero catalog too small for host-rules checks");
            var store = new HostRulesStore();

            Check(HostRules.IsLocalHostSeat(false, false, false, false), "standalone local host must own local rules");
            Check(HostRules.IsLocalHostSeat(false, false, true, true), "direct peer host must own local rules even when Arena drives the seat");
            Check(!HostRules.IsLocalHostSeat(true, false, true, true), "joining guest must not own host rules");
            Check(!HostRules.IsLocalHostSeat(false, false, true, false), "server gateway follow platform, not local host rules");
            Check(!HostRules.IsLocalHostSeat(false, true, false, false), "offline practice has no host rules tab");
            CheckPathAndRoundTrip(store, root, cards, heroes);
            CheckBadFiles(store, cards, heroes);
            CheckSizeLimit(store, cards, heroes);
            CheckSaveValidation(store, cards, heroes);
            CheckReparsePoints(baseDir, cards, heroes, links);
            CheckRestore(cards, heroes);
            CheckRealServerValidation(cards, heroes);
            CheckEditor(cards, heroes);
            Console.WriteLine("PASS host rules: path, round-trip, strict fallback, size limit, atomic replace, links, restore, server validation, editor");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
        finally
        {
            DisplaySettings.Root = originalRoot;
            foreach (string link in links) RemoveJunction(link);
            try { Directory.Delete(baseDir, recursive: true); } catch (Exception) { }
        }
    }

    private static void CheckPathAndRoundTrip(HostRulesStore store, string root, string[] cards, string[] heroes)
    {
        Check(store.FilePath == Path.Combine(root, "host-rules.json"), "default file is fixed under DisplaySettings.Root");
        Check(!File.Exists(store.FilePath), "fresh settings root has no rules file");
        IsEmpty(store.Load(), "missing file returns default empty rules");
        Check(Directory.GetFiles(root).Length == 0, "Load must not create the file");

        var first = new RoomRulesDto(new[] { cards[0], cards[1] }, new[] { heroes[0], heroes[1] },
            new[] { "npc-pure-paladin", "npc-wild-secret-mage" }, BanPick: true);
        Check(store.TrySave(first), "save first rules");
        Check(File.Exists(store.FilePath), "save created host-rules.json");
        using (var document = JsonDocument.Parse(File.ReadAllBytes(store.FilePath)))
        {
            var members = document.RootElement.EnumerateObject().Select(p => p.Name).ToArray();
            Check(members.SequenceEqual(new[] { "schema", "bannedCards", "bannedHeroes", "bannedDecks", "banPick", "heroBanPick" }),
                "schema member names and order: " + string.Join(",", members));
            Check(document.RootElement.GetProperty("schema").GetInt32() == 1, "schema is 1");
            Check(document.RootElement.GetProperty("bannedCards").EnumerateArray().Select(x => x.GetString()).SequenceEqual(new[] { cards[0], cards[1] }), "saved cards");
            Check(document.RootElement.GetProperty("bannedHeroes").EnumerateArray().Select(x => x.GetString()).SequenceEqual(new[] { heroes[0], heroes[1] }), "saved heroes");
            Check(document.RootElement.GetProperty("bannedDecks").EnumerateArray().Select(x => x.GetString()).SequenceEqual(new[] { "npc-pure-paladin", "npc-wild-secret-mage" }), "saved decks");
            Check(document.RootElement.GetProperty("banPick").GetBoolean(), "saved banPick");
            Check(!document.RootElement.GetProperty("heroBanPick").GetBoolean(), "saved heroBanPick");
        }
        var loaded = store.Load();
        Same(loaded, first, "round-trip first rules");
        Check(File.ReadAllText(store.FilePath).Length <= 64 * 1024, "stored file within limit");

        var second = new RoomRulesDto(new[] { cards[2] }, new[] { heroes[2] }, new[] { "npc-classic-axe-infantry" },
            BanPick: false, HeroBanPick: true);
        Check(store.TrySave(second), "overwrite with second rules");
        Same(store.Load(), second, "overwrite replaces the whole rule set");
        var files = Directory.GetFiles(root).Select(Path.GetFileName).Order().ToArray();
        Check(files.SequenceEqual(new[] { "host-rules.json" }), "no temp or stale files after overwrite: " + string.Join(",", files));

        // Empty rules are a valid stored value, and the default file also accepts all-empty lists.
        Check(store.TrySave(HostRules.Empty()), "save empty rules");
        IsEmpty(store.Load(), "empty rules round-trip");
        Check(store.TrySave(second), "restore second rules for later checks");
        Same(store.Load(), second, "second rules readable again");
    }

    private static void CheckBadFiles(HostRulesStore store, string[] cards, string[] heroes)
    {
        var goodCards = "[" + string.Join(",", new[] { cards[0], cards[1] }.Select(id => JsonSerializer.Serialize(id))) + "]";
        var goodHeroes = "[" + JsonSerializer.Serialize(heroes[0]) + "]";
        var goodDecks = "[" + JsonSerializer.Serialize("npc-pure-paladin") + "]";
        var valid = Doc(goodCards, goodHeroes, goodDecks, banPick: true);
        File.WriteAllText(store.FilePath, valid);
        Same(store.Load(), new RoomRulesDto(new[] { cards[0], cards[1] }, new[] { heroes[0] }, new[] { "npc-pure-paladin" }, true),
            "control valid document");

        void Bad(string name, string json)
        {
            File.WriteAllText(store.FilePath, json);
            IsEmpty(store.Load(), name);
        }

        Bad("empty file", "");
        Bad("not JSON", "{not json");
        Bad("root array", "[]");
        Bad("root null", "null");
        Bad("empty object", "{}");
        Bad("truncated object", valid[..^1]);
        Bad("trailing garbage", valid + "x");
        Bad("trailing comma", valid[..^1] + ",}");
        Bad("comment", "/*x*/" + valid);
        Bad("wrong schema 2", valid.Replace("\"schema\":1", "\"schema\":2"));
        Bad("wrong schema type", valid.Replace("\"schema\":1", "\"schema\":\"1\""));
        Bad("missing schema", valid.Replace("\"schema\":1,", ""));
        Bad("missing heroBanPick", valid.Replace(",\"heroBanPick\":false", ""));
        Bad("unknown member", valid[..^1] + ",\"note\":\"x\"}");
        Bad("unknown profile member", valid[..^1] + ",\"profile\":\"x\"}");
        Bad("unknown BOM-like member", valid[..^1] + ",\"banPick2\":false}");
        Bad("duplicate JSON member", valid.Replace("\"schema\":1", "\"schema\":1,\"schema\":1"));
        Bad("duplicate bannedCards member", valid.Replace("\"bannedCards\":" + goodCards, "\"bannedCards\":" + goodCards + ",\"bannedCards\":" + goodCards));
        Bad("wrong case member", valid.Replace("\"bannedCards\"", "\"BannedCards\""));
        Bad("cards not array", Doc("\"x\"", goodHeroes, goodDecks));
        Bad("cards contain number", Doc("[1]", goodHeroes, goodDecks));
        Bad("cards contain null", Doc("[null]", goodHeroes, goodDecks));
        Bad("banPick not bool", valid.Replace("\"banPick\":true", "\"banPick\":\"true\""));
        Bad("heroBanPick not bool", valid.Replace("\"heroBanPick\":false", "\"heroBanPick\":0"));
        Bad("array member null", Doc(goodCards, goodHeroes, goodDecks).Replace(goodHeroes, "null"));
        Bad("unknown card id", Doc("[" + JsonSerializer.Serialize("ZZZ_NOT_A_CARD") + "]", goodHeroes, goodDecks));
        Bad("invalid card id format", Doc("[" + JsonSerializer.Serialize("../../evil") + "]", goodHeroes, goodDecks));
        Bad("one bad card among good", Doc("[" + JsonSerializer.Serialize(cards[0]) + "," + JsonSerializer.Serialize("ZZZ_NOT_A_CARD") + "]", goodHeroes, goodDecks));
        Bad("invalid hero", Doc(goodCards, "[" + JsonSerializer.Serialize("HERO_99") + "]", goodDecks));
        Bad("cosmetic hero", Doc(goodCards, "[" + JsonSerializer.Serialize("HERO_01a") + "]", goodDecks));
        Bad("invalid deck id format", Doc(goodCards, goodHeroes, "[" + JsonSerializer.Serialize("bad deck id") + "]"));
        Bad("empty deck id", Doc(goodCards, goodHeroes, "[\"\"]"));
        Bad("duplicate cards", Doc("[" + JsonSerializer.Serialize(cards[0]) + "," + JsonSerializer.Serialize(cards[0]) + "]", goodHeroes, goodDecks));
        Bad("duplicate heroes", Doc(goodCards, "[" + JsonSerializer.Serialize(heroes[0]) + "," + JsonSerializer.Serialize(heroes[0]) + "]", goodDecks));
        Bad("duplicate decks", Doc(goodCards, goodHeroes, "[" + JsonSerializer.Serialize("npc-pure-paladin") + "," + JsonSerializer.Serialize("npc-pure-paladin") + "]"));
        Bad("conflicting draft flags", Doc(goodCards, goodHeroes, goodDecks, banPick: true, heroBanPick: true));
        var overCards = JsonSerializer.Serialize(cards.Take(257).ToArray());
        Bad("257 banned cards", Doc(overCards, goodHeroes, goodDecks));
        var overHeroes = Enumerable.Repeat(heroes[0], 257).ToArray();
        Bad("257 banned heroes", Doc(goodCards, JsonSerializer.Serialize(overHeroes), goodDecks));
        var overDecks = Enumerable.Range(0, 257).Select(i => "npc-deck-" + i).ToArray();
        Bad("257 banned decks", Doc(goodCards, goodHeroes, JsonSerializer.Serialize(overDecks)));

        // A BOM is tolerated, member order is irrelevant, and whitespace is fine for valid data.
        File.WriteAllBytes(store.FilePath, Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(valid)).ToArray());
        Same(store.Load(), new RoomRulesDto(new[] { cards[0], cards[1] }, new[] { heroes[0] }, new[] { "npc-pure-paladin" }, true),
            "BOM-prefixed valid file");
        var reordered = "{\"heroBanPick\":false,\"banPick\":true,\"bannedDecks\":[" + JsonSerializer.Serialize("npc-pure-paladin") +
            "],\"bannedHeroes\":[" + JsonSerializer.Serialize(heroes[0]) + "],\"bannedCards\":" + goodCards + ",\"schema\":1}";
        File.WriteAllText(store.FilePath, " \r\n" + reordered + "\r\n ");
        Same(store.Load(), new RoomRulesDto(new[] { cards[0], cards[1] }, new[] { heroes[0] }, new[] { "npc-pure-paladin" }, true),
            "reordered valid file");

        // Corruption falls back to the default and a later valid save replaces it without temp residue.
        File.WriteAllText(store.FilePath, "{broken");
        IsEmpty(store.Load(), "corrupt file after valid read");
        var replacement = new RoomRulesDto(new[] { cards[3] }, new[] { heroes[3] }, new[] { "npc-wild-mech-mage" }, false, true);
        Check(store.TrySave(replacement), "save over corrupt file");
        Same(store.Load(), replacement, "valid save after corruption");
        Check(Directory.GetFiles(store.PathRoot(), "*.tmp").Length == 0, "no tmp after recovery write");
    }

    private static void CheckSizeLimit(HostRulesStore store, string[] cards, string[] heroes)
    {
        var rules = new RoomRulesDto(new[] { cards[0] }, new[] { heroes[0] }, new[] { "npc-pure-paladin" }, true);
        Check(store.TrySave(rules), "seed valid rules for size checks");
        byte[] compact = File.ReadAllBytes(store.FilePath);
        Check(compact.Length < 64 * 1024, "compact rules fit the limit");

        byte[] atLimit = Enumerable.Repeat((byte)' ', 64 * 1024).ToArray();
        Array.Copy(compact, atLimit, compact.Length);
        File.WriteAllBytes(store.FilePath, atLimit);
        Same(store.Load(), rules, "65536-byte file with trailing whitespace is accepted");

        byte[] overLimit = Enumerable.Repeat((byte)' ', 64 * 1024 + 1).ToArray();
        Array.Copy(compact, overLimit, compact.Length);
        File.WriteAllBytes(store.FilePath, overLimit);
        IsEmpty(store.Load(), "65537-byte file falls back to empty");

        // 256 items is the per-list maximum; 257 is rejected on read and on save.
        var maximal = new RoomRulesDto(cards.Take(256).ToArray(), heroes.Take(1).ToArray(), null, false);
        Check(store.TrySave(maximal), "256 banned cards accepted");
        Same(store.Load(), maximal, "256 banned cards round-trip");
        byte[] before = File.ReadAllBytes(store.FilePath);
        Check(!store.TrySave(new RoomRulesDto(cards.Take(257).ToArray(), null, null, false)), "257 banned cards rejected on save");
        Check(File.ReadAllBytes(store.FilePath).SequenceEqual(before), "rejected over-limit save leaves file untouched");

        // Long but valid deck ids: 256 * 96-character ids still fit under 64 KiB.
        var longDecks = Enumerable.Range(0, 256).Select(i => i.ToString("D3") + new string('a', 93)).ToArray();
        var longDeckRules = new RoomRulesDto(null, null, longDecks, false);
        Check(store.TrySave(longDeckRules), "256 maximal-length deck ids accepted");
        Same(store.Load(), longDeckRules, "256 maximal-length deck ids round-trip");
        Check(new FileInfo(store.FilePath).Length <= 64 * 1024, "maximal stored payload stays under 64 KiB");
        Check(!store.TrySave(new RoomRulesDto(null, null, longDecks.Append("zzz").ToArray(), false)), "257 long deck ids rejected");
        Same(store.Load(), longDeckRules, "rejected 257th deck leaves prior file");
        Check(Directory.GetFiles(store.PathRoot(), "*.tmp").Length == 0, "no tmp after size checks");
    }

    private static void CheckSaveValidation(HostRulesStore store, string[] cards, string[] heroes)
    {
        var good = new RoomRulesDto(new[] { cards[0] }, new[] { heroes[0] }, new[] { "npc-pure-paladin" }, false);
        Check(store.TrySave(good), "seed valid rules for save validation");
        byte[] before = File.ReadAllBytes(store.FilePath);

        void Rejected(string name, RoomRulesDto rules)
        {
            Check(!store.TrySave(rules), name + " must be rejected");
            Check(File.ReadAllBytes(store.FilePath).SequenceEqual(before), name + " must leave the existing file untouched");
            Same(store.Load(), good, name + " keeps prior valid file readable");
            Check(Directory.GetFiles(store.PathRoot(), "*.tmp").Length == 0, name + " must not leave tmp files");
        }

        Rejected("unknown card", new RoomRulesDto(new[] { "ZZZ_NOT_A_CARD" }, null, null, false));
        Rejected("invalid card format", new RoomRulesDto(new[] { "bad card" }, null, null, false));
        Rejected("unknown hero", new RoomRulesDto(null, new[] { "HERO_99" }, null, false));
        Rejected("invalid deck format", new RoomRulesDto(null, null, new[] { "bad deck" }, false));
        Rejected("duplicate cards", new RoomRulesDto(new[] { cards[0], cards[0] }, null, null, false));
        Rejected("duplicate heroes", new RoomRulesDto(null, new[] { heroes[0], heroes[0] }, null, false));
        Rejected("duplicate decks", new RoomRulesDto(null, null, new[] { "npc-pure-paladin", "npc-pure-paladin" }, false));
        Rejected("conflicting draft flags", new RoomRulesDto(null, null, null, BanPick: true, HeroBanPick: true));
        Rejected("257 deck ids", new RoomRulesDto(null, null, Enumerable.Range(0, 257).Select(i => "npc-deck-" + i).ToArray(), false));

        // The editor path de-duplicates harmless repeated text tokens before the store sees them.
        Check(HostRules.TryCanonicalize(new RoomRulesDto(new[] { cards[0], cards[1], cards[0] }, new[] { heroes[1], heroes[1] }, new[] { "npc-a", "npc-b", "npc-a" }, false), dedupe: true, out var deduped),
            "editor canonicalization accepts duplicates");
        Check(deduped.BannedCards!.SequenceEqual(new[] { cards[0], cards[1] }), "duplicate card tokens collapse in order");
        Check(deduped.BannedHeroes!.SequenceEqual(new[] { heroes[1] }), "duplicate hero tokens collapse");
        Check(deduped.BannedDecks!.SequenceEqual(new[] { "npc-a", "npc-b" }), "duplicate deck tokens collapse");
        Check(!HostRules.TryCanonicalize(new RoomRulesDto(new[] { cards[0], cards[0] }, null, null, false), dedupe: false, out _), "strict canonicalization rejects duplicates");
        Check(!HostRules.TryCanonicalize(new RoomRulesDto(new[] { "ZZZ_NOT_A_CARD" }, null, null, false), dedupe: true, out _), "editor canonicalization rejects unknown cards");
        Check(store.TrySave(deduped), "canonicalized editor rules save");
        Same(store.Load(), deduped, "canonicalized editor rules round-trip");
        Check(Directory.GetFiles(store.PathRoot(), "*.tmp").Length == 0, "no tmp after editor save");
    }

    private static void CheckReparsePoints(string baseDir, string[] cards, string[] heroes, List<string> links)
    {
        var linkedBase = Path.Combine(baseDir, "links");
        var targetDir = Path.Combine(linkedBase, "target");
        Directory.CreateDirectory(targetDir);
        var targetStore = new HostRulesStore(Path.Combine(targetDir, "host-rules.json"));
        var first = new RoomRulesDto(new[] { cards[0] }, new[] { heroes[0] }, new[] { "npc-pure-paladin" }, true);
        var second = new RoomRulesDto(new[] { cards[1] }, new[] { heroes[1] }, new[] { "npc-wild-mech-mage" }, false);
        Check(targetStore.TrySave(first), "seed junction target");

        var rootLink = Path.Combine(linkedBase, "linked-root");
        if (TryCreateJunction(rootLink, targetDir))
        {
            links.Add(rootLink);
            var viaRoot = new HostRulesStore(Path.Combine(rootLink, "host-rules.json"));
            IsEmpty(viaRoot.Load(), "linked settings directory is not read through");
            Check(!viaRoot.TrySave(second), "linked settings directory is not written through");
            Same(targetStore.Load(), first, "junction target keeps its rules after refused write");
            Check(Directory.GetFiles(targetDir).Select(Path.GetFileName).SequenceEqual(new[] { "host-rules.json" }), "no temp written into junction target");
            // Also exercise the default-path form with DisplaySettings.Root pointing at a junction.
            var previous = DisplaySettings.Root;
            try
            {
                DisplaySettings.Root = rootLink;
                var byDefault = new HostRulesStore();
                IsEmpty(byDefault.Load(), "default store rejects a junction root");
                Check(!byDefault.TrySave(second), "default store refuses to write a junction root");
            }
            finally { DisplaySettings.Root = previous; }
            RemoveJunction(rootLink);
            links.Remove(rootLink);
            Same(targetStore.Load(), first, "target still intact after root junction removed");
        }
        else Console.WriteLine("SKIP root junction check (mklink /J unavailable)");

        var fileLinkRoot = Path.Combine(linkedBase, "linked-file-root");
        var fileLinkTarget = Path.Combine(linkedBase, "linked-file-target");
        Directory.CreateDirectory(fileLinkRoot);
        Directory.CreateDirectory(fileLinkTarget);
        var fileLink = Path.Combine(fileLinkRoot, "host-rules.json");
        if (TryCreateJunction(fileLink, fileLinkTarget))
        {
            links.Add(fileLink);
            var viaFile = new HostRulesStore(fileLink);
            IsEmpty(viaFile.Load(), "junction at host-rules.json is not read as a file");
            Check(!viaFile.TrySave(first), "junction at host-rules.json is not replaced or written through");
            Check(Directory.GetFileSystemEntries(fileLinkTarget).Length == 0, "nothing written through file junction");
            Check(Directory.GetFileSystemEntries(fileLinkRoot).Length == 1, "no temp left next to file junction");
            RemoveJunction(fileLink);
            links.Remove(fileLink);
        }
        else Console.WriteLine("SKIP file junction check (mklink /J unavailable)");
    }

    private static void CheckRestore(string[] cards, string[] heroes)
    {
        PresetDto Deck(string id, string hero, params string[] deckCards) => new(id, id, hero, deckCards);

        // 1. Keep only local additions that are still eligible; stale ids/options are ignored.
        var eligible = new[]
        {
            Deck("npc-r-1", heroes[0], cards[2]),
            Deck("npc-r-2", heroes[1], cards[3]),
            Deck("npc-r-3", heroes[2], cards[4]),
            Deck("npc-r-4", heroes[3], cards[5]),
            Deck("npc-r-5", heroes[4], cards[6]),
            Deck("npc-r-6", heroes[5], cards[7]),
        };
        var saved = new RoomRulesDto(
            new[] { cards[0], cards[1], "ZZZ_NOT_A_CARD", cards[0] },
            new[] { heroes[0], "HERO_99", heroes[7], heroes[0] },
            new[] { "npc-r-1", "npc-r-removed", "npc-r-1" },
            BanPick: true);
        var restored = HostRules.Restore(saved, eligible, new RoomRulesDto());
        Check(restored.BannedCards!.SequenceEqual(new[] { cards[0], cards[1] }), "restore keeps known saved cards only");
        Check(restored.BannedHeroes!.SequenceEqual(new[] { heroes[0] }), "restore keeps saved heroes still in the candidate list");
        Check(restored.BannedDecks!.SequenceEqual(new[] { "npc-r-1" }), "restore keeps saved decks still in the candidate list");
        Check(restored.BanPick && !restored.HeroBanPick, "restore brings back a valid saved draft option");

        // 2. Platform bans and forced draft choices win, even if eligible is passed unfiltered.
        var six = new[]
        {
            Deck("npc-p-1", heroes[0], cards[0]),
            Deck("npc-p-2", heroes[1], cards[1]),
            Deck("npc-p-3", heroes[2], cards[2]),
            Deck("npc-p-4", heroes[3], cards[3]),
            Deck("npc-p-5", heroes[4], cards[4]),
            Deck("npc-p-6", heroes[5], cards[5]),
        };
        var platform = new RoomRulesDto(new[] { cards[0] }, new[] { heroes[0], heroes[1] }, new[] { "npc-p-1" }, BanPick: true);
        var savedAgainstPlatform = new RoomRulesDto(
            new[] { cards[0], cards[1], cards[2] },
            new[] { heroes[0], heroes[1], heroes[2], heroes[3] },
            new[] { "npc-p-1", "npc-p-2", "npc-p-3" },
            BanPick: false, HeroBanPick: true);
        var filtered = HostRules.Restore(savedAgainstPlatform, six, platform);
        Check(filtered.BannedCards!.SequenceEqual(new[] { cards[1], cards[2] }), "platform-banned cards are left to the platform");
        Check(filtered.BannedHeroes!.SequenceEqual(new[] { heroes[2], heroes[3] }), "platform-banned heroes are left to the platform");
        Check(filtered.BannedDecks!.SequenceEqual(new[] { "npc-p-3" }), "platform-banned decks are left to the platform");
        Check(filtered.BanPick && !filtered.HeroBanPick, "platform-forced draft option wins over saved hero draft");
        var normalized = RoomPolicy.Normalize(filtered, platform);
        Check(normalized.BannedCards!.SequenceEqual(new[] { cards[0], cards[1], cards[2] }.Order(StringComparer.Ordinal)), "RoomPolicy merges platform and restored cards");
        Check(!normalized.BannedDecks!.Contains("npc-p-2") && normalized.BannedDecks!.Contains("npc-p-3"), "removed/non-candidate deck is not restored");

        var platformHeroDraft = new RoomRulesDto(BannedHeroes: new[] { heroes[0] }, HeroBanPick: true);
        var savedDeckDraft = new RoomRulesDto(new[] { cards[0] }, new[] { heroes[0], heroes[1] }, new[] { "npc-p-1" }, BanPick: true);
        var filteredHero = HostRules.Restore(savedDeckDraft, six, platformHeroDraft);
        Check(filteredHero.HeroBanPick && !filteredHero.BanPick, "platform hero draft wins over saved deck draft");
        Check(filteredHero.BannedHeroes!.SequenceEqual(new[] { heroes[1] }), "saved banned hero still restored under platform hero draft");

        // 3. Saved draft flags: alone, conflicting, below the four-choice minimum, local bans reducing choices.
        var heroOnly = HostRules.Restore(new RoomRulesDto(HeroBanPick: true, BannedHeroes: new[] { heroes[0] }), six, new RoomRulesDto());
        Check(heroOnly.HeroBanPick && !heroOnly.BanPick && heroOnly.BannedHeroes!.SequenceEqual(new[] { heroes[0] }), "saved hero draft restored when four heroes remain");
        var heroDraftTooMany = HostRules.Restore(new RoomRulesDto(HeroBanPick: true, BannedHeroes: heroes.Take(3).ToArray()), six, new RoomRulesDto());
        Check(!heroDraftTooMany.HeroBanPick && !heroDraftTooMany.BanPick, "saved hero draft is not restored when fewer than four heroes remain");
        Check(heroDraftTooMany.BannedHeroes!.Count == 3, "hero bans themselves are still restored");

        var deckOnly = HostRules.Restore(new RoomRulesDto(BannedDecks: new[] { "npc-p-1" }, BanPick: true), six, new RoomRulesDto());
        Check(deckOnly.BanPick && !deckOnly.HeroBanPick && deckOnly.BannedDecks!.SequenceEqual(new[] { "npc-p-1" }), "saved deck draft restored when four decks remain");
        var deckDraftTooMany = HostRules.Restore(new RoomRulesDto(BannedDecks: new[] { "npc-p-1", "npc-p-2", "npc-p-3" }, BanPick: true), six, new RoomRulesDto());
        Check(!deckDraftTooMany.BanPick && !deckDraftTooMany.HeroBanPick, "saved deck draft is not restored when fewer than four decks remain");
        Check(deckDraftTooMany.BannedDecks!.Count == 3, "deck bans themselves are still restored");

        var conflicting = HostRules.Restore(new RoomRulesDto(BanPick: true, HeroBanPick: true), six, new RoomRulesDto());
        Check(!conflicting.BanPick && !conflicting.HeroBanPick, "conflicting saved draft flags are not restored");
        var shortList = HostRules.Restore(new RoomRulesDto(BanPick: true), six.Take(3), new RoomRulesDto());
        Check(!shortList.BanPick, "deck draft is not restored with only three eligible decks");
        var shortHeroes = HostRules.Restore(new RoomRulesDto(HeroBanPick: true), six.Take(3), new RoomRulesDto());
        Check(!shortHeroes.HeroBanPick, "hero draft is not restored with only three eligible heroes");

        // A local banned card or hero can reduce the eligible deck count below four; BanPick must
        // then not be restored while the bans themselves are still applied to the editor.
        var cardReduced = new[]
        {
            Deck("npc-c-1", heroes[0], cards[0]),
            Deck("npc-c-2", heroes[1], cards[0]),
            Deck("npc-c-3", heroes[2], cards[1]),
            Deck("npc-c-4", heroes[3], cards[1]),
            Deck("npc-c-5", heroes[4], cards[1]),
        };
        var cardDraftOff = HostRules.Restore(new RoomRulesDto(new[] { cards[0] }, null, null, BanPick: true), cardReduced, new RoomRulesDto());
        Check(!cardDraftOff.BanPick && cardDraftOff.BannedCards!.SequenceEqual(new[] { cards[0] }), "deck draft respects decks removed by a local card ban");
        var cardReducedOne = new[]
        {
            Deck("npc-c-1", heroes[0], cards[0]),
            Deck("npc-c-2", heroes[1], cards[1]),
            Deck("npc-c-3", heroes[2], cards[1]),
            Deck("npc-c-4", heroes[3], cards[1]),
            Deck("npc-c-5", heroes[4], cards[1]),
        };
        var cardDraftOn = HostRules.Restore(new RoomRulesDto(new[] { cards[0] }, null, null, BanPick: true), cardReducedOne, new RoomRulesDto());
        Check(cardDraftOn.BanPick && cardDraftOn.BannedCards!.SequenceEqual(new[] { cards[0] }), "deck draft restored when a local card ban still leaves four decks");
        var heroReduced = new[]
        {
            Deck("npc-h-1", heroes[0], cards[0]),
            Deck("npc-h-2", heroes[1], cards[0]),
            Deck("npc-h-3", heroes[1], cards[1]),
            Deck("npc-h-4", heroes[2], cards[1]),
            Deck("npc-h-5", heroes[3], cards[1]),
        };
        var heroBanDraftOff = HostRules.Restore(new RoomRulesDto(null, new[] { heroes[1] }, null, BanPick: true), heroReduced, new RoomRulesDto());
        Check(!heroBanDraftOff.BanPick && heroBanDraftOff.BannedHeroes!.SequenceEqual(new[] { heroes[1] }), "deck draft respects decks removed by a local hero ban");
        var heroReducedOne = new[]
        {
            Deck("npc-h-1", heroes[0], cards[0]),
            Deck("npc-h-2", heroes[1], cards[0]),
            Deck("npc-h-3", heroes[2], cards[1]),
            Deck("npc-h-4", heroes[3], cards[1]),
            Deck("npc-h-5", heroes[4], cards[1]),
        };
        var heroBanDraftOn = HostRules.Restore(new RoomRulesDto(null, new[] { heroes[1] }, null, BanPick: true), heroReducedOne, new RoomRulesDto());
        Check(heroBanDraftOn.BanPick && heroBanDraftOn.BannedHeroes!.SequenceEqual(new[] { heroes[1] }), "deck draft restored when a local hero ban still leaves four decks");

        // 4. Null/empty inputs and a large saved list never throw or overflow the rule limits.
        var emptyRestore = HostRules.Restore(null, null, null);
        IsEmpty(emptyRestore, "restore with no inputs is empty");
        var overSaved = new RoomRulesDto(cards.Take(300).ToArray(), heroes, null, false);
        var capped = HostRules.Restore(overSaved, six, new RoomRulesDto());
        Check(capped.BannedCards!.Count == 256, "restore caps saved cards at 256");
        var allRestored = HostRules.Restore(new RoomRulesDto(cards.Take(256).ToArray(), heroes.Take(8).ToArray(), six.Select(d => d.Id).ToArray(), false), six, new RoomRulesDto());
        Check(allRestored.BannedCards!.Count == 256 && allRestored.BannedHeroes!.Count == 6 && allRestored.BannedDecks!.Count == 6, "restore accepts maximum card list and candidate-bounded heroes/decks");
    }

    private static void CheckRealServerValidation(string[] cards, string[] heroes)
    {
        var catalog = new RulesetCatalog();
        var mode = MatchMode.StandardCasual;
        var presets = catalog.Presets(mode);
        var modeHeroes = RulesetCatalog.Heroes(mode).ToArray();
        Check(presets.Count >= 8 && modeHeroes.Length >= 6, "standard catalog available for restore validation");

        // The server hands RulesetCatalog a normalized policy whose ban lists are non-null.
        var platform = RoomPolicy.Normalize(new RoomRulesDto(new[] { cards[0] }, new[] { modeHeroes[0] }, new[] { presets[0].Id }, false));
        var eligible = catalog.Eligible(mode, platform).ToArray();
        Check(eligible.Length >= 8, "platform-filtered eligible list available");
        var eligibleHeroes = eligible.Select(p => p.HeroId).Distinct().Order(StringComparer.Ordinal).ToArray();
        Check(eligibleHeroes.Length >= 4, "enough eligible heroes under the platform policy");
        var saved = new RoomRulesDto(
            new[] { cards[0], cards[1] },
            new[] { modeHeroes[0], eligibleHeroes[0] },
            new[] { presets[0].Id, eligible[^1].Id, eligible[^2].Id },
            BanPick: true);
        var restored = HostRules.Restore(saved, eligible, platform);
        Check(restored.BannedCards!.SequenceEqual(new[] { cards[1] }), "restore removes platform-banned card from local additions");
        Check(!restored.BannedHeroes!.Contains(modeHeroes[0]) && restored.BannedHeroes!.Contains(eligibleHeroes[0]), "restore removes platform-banned hero and keeps the eligible saved hero");
        Check(!restored.BannedDecks!.Contains(presets[0].Id) && restored.BannedDecks!.Contains(eligible[^1].Id) && restored.BannedDecks!.Contains(eligible[^2].Id), "restore removes platform-banned deck and keeps eligible saved decks");
        Check(restored.BanPick, "restore keeps deck draft under a non-forced platform");
        var normalized = RoomPolicy.Normalize(restored, platform);
        catalog.ValidateBans(mode, normalized); // throws MatchException if a restored rule is illegal
        foreach (string deck in restored.BannedDecks!) Check(presets.Any(p => p.Id == deck), "restored deck id is a real preset: " + deck);
        Check(normalized.BannedCards!.Order(StringComparer.Ordinal).SequenceEqual(new[] { cards[0], cards[1] }.Order(StringComparer.Ordinal)), "normalized rules include platform and restored cards");
        Check(normalized.BannedHeroes!.Order(StringComparer.Ordinal).SequenceEqual(new[] { modeHeroes[0], eligibleHeroes[0] }.Order(StringComparer.Ordinal)), "normalized rules include platform and restored heroes");
        Check(normalized.BannedDecks!.Contains(presets[0].Id) && normalized.BannedDecks!.Contains(eligible[^1].Id) && normalized.BannedDecks!.Contains(eligible[^2].Id), "normalized rules include platform and restored decks");
        Check(normalized.BanPick && !normalized.HeroBanPick, "normalized draft option matches restored rules");

        var heroPlatform = RoomPolicy.Normalize(new RoomRulesDto(BannedHeroes: new[] { modeHeroes[0] }, HeroBanPick: true));
        var heroEligible = catalog.Eligible(mode, heroPlatform).ToArray();
        var heroSaved = new RoomRulesDto(null, new[] { modeHeroes[1], modeHeroes[0] }, null, BanPick: true);
        var heroRestored = HostRules.Restore(heroSaved, heroEligible, heroPlatform);
        Check(heroRestored.HeroBanPick && !heroRestored.BanPick, "platform hero draft keeps precedence in real catalog");
        var heroNormalized = RoomPolicy.Normalize(heroRestored, heroPlatform);
        catalog.ValidateBans(mode, heroNormalized);
        Check(heroNormalized.BannedHeroes!.Order(StringComparer.Ordinal).SequenceEqual(new[] { modeHeroes[0], modeHeroes[1] }.Order(StringComparer.Ordinal)), "normalized hero draft bans merge platform and restored heroes");
    }

    private static void CheckEditor(string[] cards, string[] heroes)
    {
        using var editor = new RoomEditor { Visible = true };
        editor.CreateControl();
        PresetDto Deck(string id, string hero, string card) => new(id, id, hero, new[] { card });
        var eligible = new[]
        {
            Deck("npc-ui-1", heroes[0], cards[0]),
            Deck("npc-ui-2", heroes[1], cards[1]),
            Deck("npc-ui-3", heroes[2], cards[2]),
            Deck("npc-ui-4", heroes[3], cards[3]),
            Deck("npc-ui-5", heroes[4], cards[4]),
            Deck("npc-ui-6", heroes[5], cards[5]),
        };
        int changes = 0;
        editor.Changed += (_, _) => changes++;
        var platform = new RoomRulesDto(new[] { cards[0] }, new[] { heroes[0] }, new[] { "npc-ui-1" }, BanPick: true);
        var saved = new RoomRulesDto(
            new[] { cards[0], cards[1], cards[2] },
            new[] { heroes[0], heroes[1], heroes[2] },
            new[] { "npc-ui-1", "npc-ui-2", "npc-ui-3", "npc-ui-gone" },
            BanPick: false, HeroBanPick: true);
        editor.SetChoices(eligible, platform);
        Check(changes == 0 && !editor.Edited, "SetChoices is programmatic and raises no Changed");
        Check(editor.DraftEnabled && editor.Read().BanPick, "SetChoices still applies platform draft flags");
        editor.ApplySaved(saved, eligible, platform);
        Check(changes == 0 && !editor.Edited, "ApplySaved is programmatic and clears edited");
        var read = editor.Read();
        Check(read.BannedCards!.SequenceEqual(new[] { cards[1], cards[2] }), "editor text shows only valid non-platform saved card bans");
        Check(read.BannedHeroes!.SequenceEqual(new[] { heroes[1], heroes[2] }), "editor restores only eligible saved hero bans");
        Check(read.BannedDecks!.SequenceEqual(new[] { "npc-ui-2", "npc-ui-3" }), "editor restores only eligible saved deck bans");
        Check(read.BanPick && !read.HeroBanPick, "editor keeps platform forced draft choice");
        Check(editor.DraftEnabled, "editor draft state reflects platform after ApplySaved");

        // With no platform draft, a saved draft option is restored and shows through Read().
        editor.SetChoices(eligible, new RoomRulesDto());
        editor.ApplySaved(new RoomRulesDto(new[] { cards[0] }, new[] { heroes[1] }, new[] { "npc-ui-2" }, BanPick: false, HeroBanPick: true), eligible, new RoomRulesDto());
        read = editor.Read();
        Check(read.BannedCards!.SequenceEqual(new[] { cards[0] }), "editor text restored without platform");
        Check(read.BannedHeroes!.SequenceEqual(new[] { heroes[1] }), "editor hero ban restored without platform");
        Check(read.BannedDecks!.SequenceEqual(new[] { "npc-ui-2" }), "editor deck ban restored without platform");
        Check(read.HeroBanPick && !read.BanPick, "editor restores saved hero draft when platform does not force draft");
        Check(changes == 0 && !editor.Edited, "second restore raises no Changed");

        // Typing is a user edit: Read() reflects it immediately, Edited blocks a blind re-apply,
        // and MarkSaved clears the guard only after a successful store write.
        editor.TestTypeCards(cards[0] + ", " + cards[1] + ", " + cards[0]);
        Check(changes == 1 && editor.Edited, "text edit raises Changed and marks edited");
        Check(editor.Read().BannedCards!.SequenceEqual(new[] { cards[0], cards[1], cards[0] }), "Read returns the current UI text tokens");
        Check(HostRules.TryCanonicalize(editor.Read(), dedupe: true, out var savedFromEditor) &&
              savedFromEditor.BannedCards!.SequenceEqual(new[] { cards[0], cards[1] }), "editor save canonicalization collapses repeated tokens");
        editor.TestTypeCards(cards[0] + ", ZZZ_NOT_A_CARD");
        Check(HostRules.TryCanonicalize(editor.Read(), dedupe: true, out _) == false, "invalid typed card is not persisted");
        Check(editor.Edited, "invalid edit stays marked as unsaved");
        editor.MarkSaved();
        Check(!editor.Edited, "MarkSaved clears the guard after a successful save");
        editor.EnableDraft(heroes: false);
        Check(editor.Edited && editor.Read().BanPick && !editor.Read().HeroBanPick, "draft checkbox edit raises Changed and settles mutual exclusion");
    }

    private static string Doc(string cards, string heroes, string decks, bool banPick = false, bool heroBanPick = false) =>
        "{\"schema\":1,\"bannedCards\":" + cards + ",\"bannedHeroes\":" + heroes + ",\"bannedDecks\":" + decks +
        ",\"banPick\":" + (banPick ? "true" : "false") + ",\"heroBanPick\":" + (heroBanPick ? "true" : "false") + "}";

    private static string PathRoot(this HostRulesStore store) => Path.GetDirectoryName(store.FilePath)!;

    private static void Same(RoomRulesDto actual, RoomRulesDto expected, string context)
    {
        Check((actual.BannedCards ?? []).SequenceEqual(expected.BannedCards ?? [], StringComparer.Ordinal), context + ": bannedCards");
        Check((actual.BannedHeroes ?? []).SequenceEqual(expected.BannedHeroes ?? [], StringComparer.Ordinal), context + ": bannedHeroes");
        Check((actual.BannedDecks ?? []).SequenceEqual(expected.BannedDecks ?? [], StringComparer.Ordinal), context + ": bannedDecks");
        Check(actual.BanPick == expected.BanPick && actual.HeroBanPick == expected.HeroBanPick, context + ": draft flags");
    }

    private static void IsEmpty(RoomRulesDto rules, string context)
    {
        Check(rules.BannedCards != null && rules.BannedCards.Count == 0, context + ": no banned cards");
        Check(rules.BannedHeroes != null && rules.BannedHeroes.Count == 0, context + ": no banned heroes");
        Check(rules.BannedDecks != null && rules.BannedDecks.Count == 0, context + ": no banned decks");
        Check(!rules.BanPick && !rules.HeroBanPick, context + ": no draft flags");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("host-rules check failed: " + message);
    }

    private static bool TryCreateJunction(string link, string target)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            });
            if (process == null) return false;
            process.StandardOutput.ReadToEnd();
            process.StandardError.ReadToEnd();
            if (!process.WaitForExit(10000)) { try { process.Kill(true); } catch (Exception) { } return false; }
            return process.ExitCode == 0 && Directory.Exists(link);
        }
        catch (Exception) { return false; }
    }

    private static void RemoveJunction(string link)
    {
        try
        {
            if (!Directory.Exists(link)) return;
            Directory.Delete(link, recursive: false);
        }
        catch (Exception) { }
        if (!Directory.Exists(link)) return;
        try
        {
            using var process = Process.Start(new ProcessStartInfo("cmd.exe", "/c rmdir \"" + link + "\"")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            });
            process?.WaitForExit(10000);
        }
        catch (Exception) { }
    }
}

internal sealed partial class RoomEditor
{
    // Test hook: text is private to the control. Typing through this sets the same Text property
    // and raises the same TextChanged event a player's keystrokes would.
    internal void TestTypeCards(string text) => cards.Text = text;
}
