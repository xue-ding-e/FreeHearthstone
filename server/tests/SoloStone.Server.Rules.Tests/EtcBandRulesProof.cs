using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

// E.T.C., Band Manager through the authoritative server rules: 40-card Wild Rogue admission, band-only rules,
// combined copy limits, class/format eligibility, bans and the deck pool/inspection surfaces.
internal static class EtcBandRulesProof
{
    private const string Etc = "ETC_080", Rogue = "HERO_03";
    private static readonly string[] Band = { "ULD_003", "WORK_005", "EX1_015" };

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
    private static string[] Fillers(int count) => Cards.All.Where(card => card.Collectible && card.Implemented
            && card.Type == CardType.MINION && card.Rarity != Rarity.LEGENDARY && card.Class == CardClass.NEUTRAL
            && card.Set == CardSet.EXPERT1 && card.Id != Etc && card.Id != "REV_018" && !Band.Contains(card.Id)
            && CardClassRules.IsAllowedInDeck(card, CardClass.ROGUE) && WildCatalog.IsConstructed(card.Id)
            && FabledRules.DeckSize(new[] { card.Id }) == 30 && !FabledRules.IsFabled(card.Id)
            && !FabledRules.IsCompanion(card.Id) && !DeckbuildingRules.HasSideboard(card.Id))
        .OrderBy(card => card.Id, StringComparer.Ordinal).DistinctBy(card => card.Identity).Take(count).Select(card => card.Id).ToArray();
    private static Dictionary<string, string[]> Board(params string[] cards) => new() { [Etc] = cards };
    private static PlayerSeatSetup Seat(IReadOnlyList<string> main, IReadOnlyDictionary<string, string[]> sideboards)
        => new("a", "A", Rogue, main, sideboards);

    internal static void Run(RulesetCatalog catalog)
    {
        var fillers = Fillers(20);
        Check(fillers.Length == 20, "fixture: twenty implemented neutral Wild fillers");
        var main = new[] { Etc, "REV_018" }.Concat(fillers.Take(19).SelectMany(id => new[] { id, id })).ToArray();
        Check(main.Length == 40, "fixture: legal 40-card Wild Rogue main deck");
        var player = Seat(main, Board(Band));
        catalog.ValidateDeck(MatchMode.WildRanked, player);
        Check(true, "40-card Wild Rogue E.T.C. deck with a three-card band validates");

        var preset = new PresetDto("etc-rogue", "ETC Rogue", Rogue, main, Board(Band));
        var code = DeckCodes.Encode(MatchMode.WildRanked, preset);
        var decoded = DeckCodes.Decode(MatchMode.WildRanked, code);
        Check(decoded.Cards.OrderBy(id => id, StringComparer.Ordinal).SequenceEqual(main.OrderBy(id => id, StringComparer.Ordinal))
            && decoded.Sideboards.Count == 1 && decoded.Sideboards.TryGetValue(Etc, out var decodedBand)
            && decodedBand.OrderBy(id => id, StringComparer.Ordinal).SequenceEqual(Band.OrderBy(id => id, StringComparer.Ordinal)),
            "the E.T.C. band round-trips through the Wild deck code");
        var inspection = DeckInspection.Inspect(MatchMode.WildRanked, code);
        Check(inspection.Playable && inspection.Error == null && inspection.Count == 40 && inspection.Sideboards == 3
            && inspection.Cards.Count(row => row.OwnerDbf == 90749) == 3
            && inspection.Cards.Any(row => row.Id == Etc && row.Implemented && row.Problem == null)
            && inspection.Cards.Where(row => row.OwnerDbf == 90749).All(row => row.Problem == null),
            "deck inspection accepts E.T.C. and its three band cards");

        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Seat(main, null)), "invalid_sideboard", "missing band rejected");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Seat(main, Board(Band.Take(2).ToArray()))), "invalid_sideboard", "incomplete band rejected");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Seat(main, Board(Band.Append("CS2_200").ToArray()))), "invalid_sideboard", "four-card band rejected");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Seat(main, new Dictionary<string, string[]> { ["TOY_330"] = Band })),
            "invalid_sideboard", "Zilliax sideboard row without TOY_330 in the main deck rejected");
        catalog.ValidateDeck(MatchMode.WildRanked, Seat(main, Board("DMF_516", Band[0], Band[1])));
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Seat(main, Board("TOY_330t97", Band[0], Band[1]))),
            "invalid_sideboard", "a Zilliax module cannot enter E.T.C.'s band");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Seat(main, Board("NOT_A_CARD", Band[0], Band[1]))),
            "invalid_sideboard", "unknown band card rejected");
        var mageCard = Cards.All.First(card => card.Collectible && card.Implemented && card.Class == CardClass.MAGE
            && card.Type == CardType.SPELL && WildCatalog.IsConstructed(card.Id) && !FabledRules.IsFabled(card.Id)).Id;
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Seat(main, Board(mageCard, Band[0], Band[1]))),
            "invalid_sideboard", "band card of another class rejected");

        var noEtcMain = new[] { "REV_018" }.Concat(fillers.Take(19).SelectMany(id => new[] { id, id })).Concat(new[] { fillers[19] }).ToArray();
        Check(noEtcMain.Length == 40, "fixture: 40-card Rogue main without E.T.C.");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Seat(noEtcMain, Board(Band))), "invalid_sideboard", "band without E.T.C. in the main deck rejected");

        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Seat(main, Board(fillers[0], Band[1], Band[2]))),
            "copy_limit", "main two copies plus one band copy exceeds the combined ordinary copy limit");
        var legendMain = new[] { Etc, "ULD_003" }.Concat(fillers.Take(14).SelectMany(id => new[] { id, id })).ToArray();
        Check(legendMain.Length == 30, "fixture: 30-card main containing E.T.C. and Legendary Zephrys");
        Reject(() => catalog.ValidateDeck(MatchMode.WildRanked, Seat(legendMain, Board(Band))),
            "copy_limit", "Legendary in main and band exceeds the combined one-copy limit");
        var oneMain = new[] { Etc, "REV_018", fillers[0] }.Concat(fillers.Skip(1).Take(18).SelectMany(id => new[] { id, id }))
            .Concat(new[] { fillers[19] }).ToArray();
        Check(oneMain.Length == 40, "fixture: 40-card Rogue main with one copy of a band card");
        catalog.ValidateDeck(MatchMode.WildRanked, Seat(oneMain, Board(fillers[0], Band[1], Band[2])));
        Check(true, "one main copy plus one band copy of an ordinary card is legal");

        var banBand = RoomPolicy.Normalize(new RoomRulesDto(BannedCards: new[] { "ULD_003" }));
        Reject(() => catalog.CheckBans(MatchMode.WildRanked, banBand, player), "banned_card", "banned band card rejected");
        var banEtc = RoomPolicy.Normalize(new RoomRulesDto(BannedCards: new[] { Etc }));
        Reject(() => catalog.CheckBans(MatchMode.WildRanked, banEtc, player), "banned_card", "banned E.T.C. rejected");
        var noBan = RoomPolicy.Normalize(new RoomRulesDto(BannedCards: new[] { "CS2_182" }));
        catalog.CheckBans(MatchMode.WildRanked, noBan, player);
        Check(true, "unrelated ban does not reject the E.T.C. deck");

        var pool = RulesetCatalog.CardPool(MatchMode.WildRanked, Rogue, new RoomRulesDto(), Etc).Select(card => card.Id).ToArray();
        Check(pool.Contains("ULD_003") && pool.Contains("WORK_005") && pool.Contains("EX1_015")
            && !pool.Contains(mageCard) && pool.Contains("TOY_330") && pool.Contains("DMF_516") && !pool.Contains("TOY_330t97"),
            "ETC band pool offers Rogue and neutral cards and excludes other classes and module tokens");
        var bannedPool = RulesetCatalog.CardPool(MatchMode.WildRanked, Rogue, new RoomRulesDto(BannedCards: new[] { "ULD_003" }), Etc)
            .Select(card => card.Id).ToArray();
        Check(!bannedPool.Contains("ULD_003") && bannedPool.Contains("WORK_005"), "ETC band pool excludes banned cards");
        Check(!RulesetCatalog.CardPool(MatchMode.StandardRanked, Rogue, new RoomRulesDto()).Any(card => card.Id == Etc)
            && RulesetCatalog.CardPool(MatchMode.StandardRanked, Rogue, new RoomRulesDto(), Etc).Any(),
            "ETC is Wild-only in the 37.2 Standard main pool; its band predicate still lists Standard cards");
        Console.WriteLine("PASS etc-band-rules: Wild admission, codes, inspection, band rules, combined copy limits, bans, pool");
    }
}
