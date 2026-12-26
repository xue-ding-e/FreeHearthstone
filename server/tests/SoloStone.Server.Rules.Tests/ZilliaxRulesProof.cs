using System.Text.Json;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

// Zilliax Deluxe 3000 (TOY_330) through the authoritative server rules: both feedback sample decks (mech-paladin
// Pylon+Ticking and the 40-card mixed sample Twin+Perfect), deck codes, inspection, wrong-configuration rejections,
// pool/bans and an authoritative opening/mulligan with the assembled minion in each player's deck.
internal static class ZilliaxRulesProof
{
    private const string Zilliax = "TOY_330", Pylon = "TOY_330t95", Ticking = "TOY_330t98", Twin = "TOY_330t97",
        Perfect = "TOY_330t99", Art = "TOY_330t11";
    private const int ZilliaxDbf = 102983, PylonDbf = 104947, TickingDbf = 104950, TwinDbf = 104949, PerfectDbf = 104951, ArtDbf = 110446;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
    private static void Reject(Action action, string code, string message)
    {
        try { action(); }
        catch (MatchException error) when (error.Code == code) { return; }
        catch (MatchException error) { throw new InvalidOperationException(message + ": got " + error.Code); }
        throw new InvalidOperationException(message + ": accepted");
    }

    private sealed record Sample(string Key, string HeroId, int HeroDbf, string[] Main, Dictionary<string, string[]> Sideboards);

    private static string FixturePath()
    {
        foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
            {
                string candidate = Path.Combine(dir.FullName, "tests", "deck-codes", "expected-260747.json");
                if (File.Exists(candidate)) return candidate;
            }
        }
        throw new FileNotFoundException("tests/deck-codes/expected-260747.json not found from the test directory.");
    }

    private static Sample[] Samples()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(FixturePath()));
        return document.RootElement.GetProperty("decks").EnumerateArray().Select(deck =>
        {
            string[] Expand(JsonElement rows) => rows.EnumerateArray().SelectMany(row =>
                Enumerable.Repeat(row.GetProperty("id").GetString()!, row.GetProperty("count").GetInt32())).ToArray();
            var sideboards = deck.TryGetProperty("sideboards", out var boards) && boards.ValueKind == JsonValueKind.Array
                ? boards.EnumerateArray().ToDictionary(board => board.GetProperty("ownerId").GetString()!, board => Expand(board.GetProperty("cards")))
                : new Dictionary<string, string[]>();
            return new Sample(deck.GetProperty("key").GetString()!, deck.GetProperty("heroId").GetString()!,
                deck.GetProperty("heroDbf").GetInt32(), Expand(deck.GetProperty("main")), sideboards);
        }).ToArray();
    }

    private static PlayerSeatSetup Seat(Sample sample, string[] main = null, Dictionary<string, string[]> sideboards = null, string id = "a")
        => new(id, id, sample.HeroId, main ?? sample.Main, sideboards ?? sample.Sideboards);

    private static string Code(Sample sample, string[] main = null, Dictionary<string, string[]> sideboards = null)
    {
        var mainRows = (main ?? sample.Main).GroupBy(id => Cards.FromId(id).AssetId).Select(g => (g.Key, g.Count())).ToArray();
        var sideRows = (sideboards ?? sample.Sideboards).SelectMany(pair => pair.Value.GroupBy(id => Cards.FromId(id).AssetId)
            .Select(g => (g.Key, g.Count(), Cards.FromId(pair.Key).AssetId))).ToArray();
        return DeckCodeText.Write(1, sample.HeroDbf, mainRows, sideRows);
    }

    internal static void Run(RulesetCatalog catalog)
    {
        var samples = Samples();
        var mech = samples.Single(s => s.Key == "mech-paladin");
        var mixed = samples.Single(s => s.Main.Length == 40);
        Check(mech.Main.Length == 30 && mech.Sideboards.ContainsKey("JAIL_397") && mech.Sideboards.ContainsKey(Zilliax)
            && mech.Sideboards[Zilliax].SequenceEqual(new[] { Pylon, Ticking, Art }),
            "fixture: mech-paladin is 30 main cards with Beatrix and the Pylon+Ticking+art11 Zilliax group");
        Check(mixed.Main.Length == 40 && mixed.Sideboards.Count == 2 && mixed.Sideboards.ContainsKey("ETC_080")
            && mixed.Sideboards[Zilliax].SequenceEqual(new[] { Twin, Perfect, Art }),
            "fixture: the 40-card mixed sample has ETC and the Twin+Perfect+art11 Zilliax group");

        // The supplied lists must pass intact, including every original sideboard.
        foreach (var sample in new[] { mech, mixed })
        {
            var code = Code(sample);
            var report = DeckInspection.Inspect(MatchMode.WildRanked, code);
            var zilliaxRows = report.Cards.Where(row => row.Id == Zilliax || row.OwnerDbf == ZilliaxDbf).ToArray();
            Check(zilliaxRows.Length == 4, sample.Key + ": inspection reports the main TOY_330 and its three sideboard picks");
            Check(zilliaxRows.All(row => row.Problem == null && row.Implemented && row.WildCollection == (row.OwnerDbf == null)),
                sample.Key + ": Zilliax main + Module/Art rows all inspect with no problem (tokens stay non-printing sideboard-only)");
            Check(zilliaxRows.Where(row => row.OwnerDbf == ZilliaxDbf).Select(row => row.Id).SequenceEqual(sample.Sideboards[Zilliax])
                && zilliaxRows.Where(row => row.OwnerDbf == ZilliaxDbf).All(row => row.OwnerDbf == ZilliaxDbf && row.RulesId == row.Id),
                sample.Key + ": inspection preserves the configured Module/Art order under owner TOY_330");
            Check(report.Playable && report.Error == null && report.BlockedCopies == 0 &&
                report.Cards.All(row => row.Problem == null) && report.Count == sample.Main.Length &&
                report.Sideboards == sample.Sideboards.Sum(pair => pair.Value.Length),
                sample.Key + " must pass admission unchanged: " + report.Error);
            catalog.ValidateDeck(MatchMode.WildRanked, Seat(sample));
            var preset = new PresetDto("zilliax-" + sample.Key, "Zilliax " + sample.Key, sample.HeroId, sample.Main, sample.Sideboards);
            var decoded = DeckCodes.Decode(MatchMode.WildRanked, DeckCodes.Encode(MatchMode.WildRanked, preset));
            Check(decoded.Cards.Order().SequenceEqual(sample.Main.Order()) &&
                decoded.Sideboards.Count == sample.Sideboards.Count && sample.Sideboards.All(pair =>
                    decoded.Sideboards.TryGetValue(pair.Key, out var entries) && entries.Order().SequenceEqual(pair.Value.Order())),
                sample.Key + " round-trips every original main and sideboard entry");
            Console.WriteLine($"PASS {sample.Key} unchanged: {report.Count} main + {report.Sideboards} sideboard");
        }

        // Wrong configurations are rejected with the proper codes on the Paladin sample.
        var good = Seat(mech); var goodMain = mech.Main;
        PlayerSeatSetup Mut(string[] slots, string[] main = null) => new("bad", "bad", good.HeroId, main ?? goodMain, new Dictionary<string, string[]> { [Zilliax] = slots });
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, new PlayerSeatSetup("bad", "bad", good.HeroId, goodMain, null)), "invalid_sideboard", "missing Zilliax sideboard rejected");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Mut(new[] { Pylon, Ticking })), "invalid_sideboard", "two Modules without an Art Piece rejected");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Mut(new[] { Pylon })), "invalid_sideboard", "one Module rejected");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Mut(new[] { Pylon, Pylon, Art })), "invalid_sideboard", "duplicate Module rejected");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Mut(new[] { Pylon, Ticking, Art, Twin })), "invalid_sideboard", "four sideboard picks rejected");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Mut(new[] { Pylon, Ticking, Perfect })), "invalid_sideboard", "three Modules without an Art Piece rejected");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Mut(new[] { Pylon, Art, Art })), "copy_limit", "two copies of the same Legendary Art Piece rejected");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Mut(new[] { Pylon, Art, "TOY_330t5" })), "invalid_sideboard", "two different Art Pieces rejected");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Mut(new[] { Pylon, Ticking, "CS2_182" })), "invalid_sideboard", "ordinary collectible card in the Zilliax sideboard rejected");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Mut(new[] { Pylon, Ticking, Zilliax })), "invalid_sideboard", "base TOY_330 cannot stand in as the Art Piece");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Mut(new[] { Pylon, Ticking, "TOY_330t94e" })), "invalid_sideboard", "enchantment token rejected as a Zilliax pick");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Mut(new[] { Pylon, Ticking, "NOT_A_CARD" })), "invalid_sideboard", "unknown card in the Zilliax sideboard rejected");
        var withoutMain = goodMain.Select((id, index) => id == Zilliax ? "CS2_182" : id).ToArray();
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, new PlayerSeatSetup("bad", "bad", good.HeroId, withoutMain, new Dictionary<string, string[]> { [Zilliax] = new[] { Pylon, Ticking, Art } })),
            "invalid_sideboard", "Zilliax sideboard row without TOY_330 in the main deck rejected");
        var etcRowOnly = new Dictionary<string, string[]> { ["ETC_080"] = new[] { "ULD_003", "WORK_005", "EX1_015" } };
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, new PlayerSeatSetup("bad", "bad", good.HeroId, goodMain, etcRowOnly)),
            "invalid_sideboard", "Zilliax main deck with only an ETC row rejected");
        var moduleInMain = goodMain.Append(Pylon).ToArray();
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, new PlayerSeatSetup("bad", "bad", good.HeroId, moduleInMain, new Dictionary<string, string[]> { [Zilliax] = new[] { Pylon, Ticking, Art } })),
            "unsupported_card", "a Zilliax Module cannot be played as a main-deck card");
        var artInMain = goodMain.Append(Art).ToArray();
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, new PlayerSeatSetup("bad", "bad", good.HeroId, artInMain, new Dictionary<string, string[]> { [Zilliax] = new[] { Pylon, Ticking, Art } })),
            "unsupported_card", "a Zilliax Art Piece cannot be played as a main-deck card");
        int firstOther = Array.FindIndex(goodMain, id => id != Zilliax);
        var doubleZilliax = goodMain.Select((id, index) => index == firstOther ? Zilliax : id).ToArray();
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, new PlayerSeatSetup("bad", "bad", good.HeroId, doubleZilliax, new Dictionary<string, string[]> { [Zilliax] = new[] { Pylon, Ticking, Art } })),
            "copy_limit", "two Legendary TOY_330 copies in the main deck rejected");
        Reject(() => catalog.ValidateDeck(MatchMode.StandardRanked, good), "card_not_in_format", "Wild-only Zilliax deck rejected in Standard at the main card");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, new PlayerSeatSetup("bad", "bad", good.HeroId, goodMain, new Dictionary<string, string[]> { [Zilliax] = new[] { Pylon, Ticking, Art }, ["JAIL_397"] = new[] { "CS2_182" } })),
            "invalid_sideboard", "unmodelled/Beatrix row in a deck without Beatrix rejected");

        // Deck-inspection rows for an invalid configuration: the offending row or the config-level error is reported.
        var dupCode = Code(mech, goodMain, new Dictionary<string, string[]> { [Zilliax] = new[] { Pylon, Pylon, Art } });
        var dupReport = DeckInspection.Inspect(MatchMode.WildRanked, dupCode);
        var dupRows = dupReport.Cards.Where(row => row.OwnerDbf == ZilliaxDbf).ToArray();
        Check(!dupReport.Playable && dupReport.Error == "invalid_sideboard" && dupReport.Sideboards == 3
            && dupRows.Sum(row => row.Copies) == 3 && dupRows.Any(row => row.Id == Pylon && row.Copies == 2) && dupRows.Any(row => row.Id == Art && row.Copies == 1)
            && dupRows.All(row => row.Problem == null),
            "inspection rejects a duplicate-Module sideboard with invalid_sideboard and reports the picks (Pylon x2, Art x1)");
        var badRowCode = Code(mech, goodMain, new Dictionary<string, string[]> { [Zilliax] = new[] { Pylon, Ticking, "CS2_182" } });
        var badRowReport = DeckInspection.Inspect(MatchMode.WildRanked, badRowCode);
        Check(!badRowReport.Playable && badRowReport.Error == "invalid_sideboard"
            && badRowReport.Cards.Any(row => row.Id == "CS2_182" && row.OwnerDbf == ZilliaxDbf && row.Problem == "invalid_sideboard")
            && badRowReport.Cards.Where(row => row.OwnerDbf == ZilliaxDbf && row.Id != "CS2_182").All(row => row.Problem == null),
            "inspection marks the ineligible Zilliax sideboard card invalid_sideboard while eligible picks stay clean");
        var noBoardCode = Code(mech, goodMain, new Dictionary<string, string[]>());
        var noBoardReport = DeckInspection.Inspect(MatchMode.WildRanked, noBoardCode);
        Check(!noBoardReport.Playable && noBoardReport.Error == "invalid_sideboard" && noBoardReport.Cards.Single(row => row.Id == Zilliax).Problem == null,
            "inspection rejects a Zilliax main deck with no sideboard rows as invalid_sideboard");

        // Pools, bans and the Zilliax sideboard picker.
        var wildMainPool = RulesetCatalog.CardPool(MatchMode.WildRanked, "HERO_04", new RoomRulesDto()).Select(card => card.Id).ToHashSet();
        Check(wildMainPool.Contains(Zilliax) && !wildMainPool.Contains(Pylon) && !wildMainPool.Contains(Art),
            "Wild main pool offers collectible TOY_330 and never Module/Art tokens");
        Check(!RulesetCatalog.CardPool(MatchMode.StandardRanked, "HERO_04", new RoomRulesDto()).Any(card => card.Id == Zilliax)
            && !RulesetCatalog.CardPool(MatchMode.StandardRanked, "HERO_04", new RoomRulesDto(), Zilliax).Any(),
            "Standard main pool excludes TOY_330; its sideboard token pool is empty in Standard");
        var pickPool = RulesetCatalog.CardPool(MatchMode.WildRanked, "HERO_04", new RoomRulesDto(), Zilliax).Select(card => card.Id).ToHashSet();
        Check(new[] { "TOY_330t92", "TOY_330t93", "TOY_330t94", "TOY_330t95", "TOY_330t96", "TOY_330t97", "TOY_330t98", "TOY_330t99" }.All(pickPool.Contains)
            && new[] { "TOY_330t5", "TOY_330t6", "TOY_330t7", "TOY_330t8", "TOY_330t9", "TOY_330t10", "TOY_330t11", "TOY_330t12" }.All(pickPool.Contains)
            && !pickPool.Contains(Zilliax) && !pickPool.Contains("CS2_182") && !pickPool.Contains("TOY_330t94e") && pickPool.Count == 16,
            "Zilliax sideboard pool offers exactly the 8 Modules and 8 Art Pieces and no collectible/enchantment card");
        var pickBanned = RulesetCatalog.CardPool(MatchMode.WildRanked, "HERO_04", new RoomRulesDto(BannedCards: new[] { Pylon }), Zilliax).Select(card => card.Id).ToHashSet();
        Check(!pickBanned.Contains(Pylon) && pickBanned.Contains(Ticking) && pickBanned.Count == 15, "Zilliax sideboard pool excludes a banned Module");
        var banModule = RoomPolicy.Normalize(new RoomRulesDto(BannedCards: new[] { Pylon }));
        Reject(() => catalog.CheckBans(MatchMode.WildRanked, banModule, good), "banned_card", "banned Module pick rejected");
        var banMain = RoomPolicy.Normalize(new RoomRulesDto(BannedCards: new[] { Zilliax }));
        Reject(() => catalog.CheckBans(MatchMode.WildRanked, banMain, good), "banned_card", "banned TOY_330 rejected");
        catalog.CheckBans(MatchMode.WildRanked, RoomPolicy.Normalize(new RoomRulesDto(BannedCards: new[] { "CS2_182" })), good);
        Check(true, "unrelated ban does not reject the Zilliax deck");

        // Authoritative opening: both players' assembled Zilliax is in hand/deck before mulligan, survives the mulligan
        // choice processing and is still the combined card after MainBegin.
        var paladin = Seat(mech); var druid = Seat(mixed);
        var (game, _) = SabberStoneRuleEngine.Start(RulesetCatalog.Format(MatchMode.WildRanked), 4242, paladin with { PlayerId = "a" }, druid with { PlayerId = "b" });
        Check(game.Player1.HandZone.Concat(game.Player1.DeckZone).Any(c => c.Card.Id == Zilliax)
            && game.Player2.HandZone.Concat(game.Player2.DeckZone).Any(c => c.Card.Id == Zilliax),
            "both players' starting hand/deck hold their configured TOY_330");
        var p1z = (Minion)game.Player1.HandZone.Concat(game.Player1.DeckZone).Single(c => c.Card.Id == Zilliax);
        var p2z = (Minion)game.Player2.HandZone.Concat(game.Player2.DeckZone).Single(c => c.Card.Id == Zilliax);
        Check(ZilliaxRules.IsComposed(p1z.Card) && p1z.Card.Cost == 7 && p1z.Card.ATK == 3 && p1z.Card.Health == 5
            && p1z.Card[GameTag.MODULAR_ENTITY_PART_1] == PylonDbf && p1z.Card[GameTag.MODULAR_ENTITY_PART_2] == TickingDbf,
            "mech-paladin opening entity is assembled as 7-mana 3/5 Pylon+Ticking (MODULAR_ENTITY_PART_1/2)");
        Check(ZilliaxRules.IsComposed(p2z.Card) && p2z.Card.Cost == 9 && p2z.Card.ATK == 6 && p2z.Card.Health == 5
            && p2z.Card.DivineShield && p2z.Card.Taunt && p2z.Card.LifeSteal && p2z.Card.Rush && p2z.Card[GameTag.BATTLECRY] != 0
            && p2z.Card[GameTag.MODULAR_ENTITY_PART_1] == TwinDbf && p2z.Card[GameTag.MODULAR_ENTITY_PART_2] == PerfectDbf,
            "40-card sample opening entity is assembled as 9-mana 6/5 Twin+Perfect with Battlecry and DS/Taunt/Lifesteal/Rush");
        var started = catalog.Create(MatchMode.WildRanked, 4242, paladin with { PlayerId = "a" }, druid with { PlayerId = "b" });
        Check(started.Phase == MatchPhase.Mulligan,
            "authoritative server session starts at Mulligan with both validated Zilliax decks");
        if (game.Player1.Choice != null && game.Player2.Choice != null)
        {
            var p1Mulligan = new List<int>();
            var p2Mulligan = new List<int>();
            if (p1z.Zone == game.Player1.HandZone) p1Mulligan.Add(p1z.Id);
            if (p2z.Zone == game.Player2.HandZone) p2Mulligan.Add(p2z.Id);
            Check(game.Process(ChooseTask.Mulligan(game.Player1, p1Mulligan)) && game.Process(ChooseTask.Mulligan(game.Player2, p2Mulligan)),
                "both mulligan decisions accepted (Zilliax mulliganed when in the opening hand)");
            game.MainBegin();
            p1z = (Minion)game.Player1.HandZone.Concat(game.Player1.DeckZone).Single(c => c.Card.Id == Zilliax);
            p2z = (Minion)game.Player2.HandZone.Concat(game.Player2.DeckZone).Single(c => c.Card.Id == Zilliax);
            Check(ZilliaxRules.IsComposed(p1z.Card) && p1z.Card.Cost == 7 && p1z.Card.ATK == 3 && p1z.Card.Health == 5 && p1z.Card[GameTag.MODULAR_ENTITY_PART_1] == PylonDbf
                && ZilliaxRules.IsComposed(p2z.Card) && p2z.Card.Cost == 9 && p2z.Card.ATK == 6 && p2z.Card.Health == 5 && p2z.Card.DivineShield && p2z.Card[GameTag.MODULAR_ENTITY_PART_1] == TwinDbf,
                "after mulligan/MainBegin both players still hold their own assembled Zilliax definition");
            Console.WriteLine("PASS opening/mulligan: " + p1z.Card.Id + " 7/3/5 Pylon+Ticking and " + p2z.Card.Id + " 9/6/5 Twin+Perfect remain assembled");
        }
        else Check(game.CurrentPlayer != null, "server opening advanced beyond mulligan");

        Console.WriteLine("PASS zilliax-rules: both feedback samples validated through server rules, wrong configs rejected, pools/bans enforced, assembled opening and mulligan");
    }
}
