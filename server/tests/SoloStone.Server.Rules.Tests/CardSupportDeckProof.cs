using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

// Regression for the reported 40-card Wild Kingsbane Rogue list. Card IDs are official
// 37.2.0.258741 printings; the sideboard uses E.T.C.'s three-band-member owner.
internal static class CardSupportDeckProof
{
    public static void Run(RulesetCatalog catalog)
    {
        const MatchMode mode = MatchMode.WildRanked;
        static void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException(reason);
        }
        var main = KingsbaneFixture.Main;
        var side = KingsbaneFixture.Band;
        var standard = MatchMode.StandardRanked;
        var mage = RulesetCatalog.Hero(standard, "HERO_08");
        var original = DeckCodeText.Write(2, mage.AssetId, new[] { (1659, 1) });
        var core = DeckCodeText.Write(2, mage.AssetId, new[] { (76316, 1) });
        Check(DeckCodes.Decode(standard, core).Cards.Single() == "CORE_EX1_007",
            "the exact Core printing is legal in the current Standard draft");
        try { DeckCodes.Decode(standard, original); throw new InvalidOperationException("original was silently swapped for Core"); }
        catch (MatchException ex) when (ex.Code == "card_not_in_format") { }
        var invalidPrinting = DeckInspection.Inspect(standard, original);
        Check(invalidPrinting.BlockedCopies == 1 && invalidPrinting.Cards.Single() is
            { Id: "EX1_007", Dbf: 1659, Problem: "card_not_in_format" }, "report the original out-of-format printing");
        Check(main.Sum(row => row.qty) == 40 && side.Length == 3, "fixture shape");
        string code = KingsbaneFixture.Code;
        foreach (string damaged in new[] {
            Convert.ToBase64String(Convert.FromBase64String(code).Append((byte)1).ToArray()),
            Convert.ToBase64String(Convert.FromBase64String(code)[..^1]) })
        {
            try { DeckCodes.Decode(mode, damaged); throw new InvalidOperationException("trailing or truncated band accepted"); }
            catch (MatchException ex) when (ex.Code == "invalid_deck_code") { }
        }
        var report = DeckInspection.Inspect(mode, code);
        Check(report.Playable && report.Error == null && report.BlockedCopies == 0 && report.Count == 40 &&
            report.Sideboards == 3 && report.HeroId == "HERO_03",
            "Kingsbane Rogue 40 diagnostic: playable=" + report.Playable + " error=" + report.Error +
            " blocked=" + report.BlockedCopies + " count=" + report.Count + " sideboards=" + report.Sideboards +
            " blockedCards=" + string.Join(",", report.Cards.Where(c => c.Problem != null).Select(c => (c.Id ?? c.Dbf.ToString()) + ":" + c.Problem)));
        Check(report.Cards.Count == main.Length + side.Length, "diagnostic reports every main and sideboard row");
        Check(report.Cards.All(c => c.Implemented && c.Problem == null), "all reported cards implemented with no problem");
        var etc = report.Cards.Single(c => c.Id == "ETC_080");
        Check(etc.OwnerDbf == null && etc.RulesId == "ETC_080", "ETC in main deck");
        var band = report.Cards.Where(c => c.OwnerDbf.HasValue).ToArray();
        Check(band.Length == 3 && band.All(c => c.OwnerDbf == 90749) &&
            band.Select(c => c.Id).Order().SequenceEqual(new[] { "TSC_926", "ULD_003", "WORK_005" }),
            "ETC band contains Zephrys, Smothering Starfish and Quick Pick");
        var deck = DeckCodes.Decode(mode, code);
        Check(deck.Cards.Count == 40 && deck.Sideboards != null && deck.Sideboards.Count == 1 &&
            deck.Sideboards["ETC_080"].Length == 3, "decoded code preserves 40 main cards and ETC sideboard");
        var saved = DeckCodeText.TryDecode(DeckCodes.Encode(mode, deck));
        Check(saved?.Hero == KingsbaneFixture.Hero && saved.Format == 1 &&
            saved.Cards.Order().SequenceEqual(main.Order()) && saved.Sideboards.Order().SequenceEqual(side.Order()),
            "the original printings, multiplicities and sideboard owner must survive export");
        foreach (bool inBand in new[] { false, true })
        {
            var badMain = main.ToArray();
            var badBand = side.ToArray();
            if (inBand) badBand[0].dbId = int.MaxValue;
            else badMain[0].dbId = int.MaxValue;
            var bad = DeckCodeText.Write(1, KingsbaneFixture.Hero, badMain, badBand);
            var rejected = DeckInspection.Inspect(mode, bad);
            Check(!rejected.Playable && rejected.Count == 40 && rejected.Sideboards == 3 &&
                rejected.BlockedCopies == (inBand ? 1 : 2) &&
                rejected.Cards.Single(c => c.Dbf == int.MaxValue).Problem == "unknown_deck_code_card",
                "diagnose all copies of an unknown printing without shrinking the deck");
            try { DeckCodes.Decode(mode, bad); throw new InvalidOperationException("partial deck accepted"); }
            catch (MatchException ex) when (ex.Code == "unknown_deck_code_card") { }
        }
        var seat = DeckDraftEditor.Player(deck) with { PlayerId = "a" };
        catalog.ValidateDeck(mode, seat);
        var started = catalog.Create(mode, 120, seat, seat with { PlayerId = "b" });
        Check(started.Phase == MatchPhase.Mulligan, "authoritative game starts at mulligan with the full deck");
        foreach (int player in new[] { 1, 2 })
        {
            var view = started.View(player).Player;
            Check(view.MulliganOffer.Count is 3 or 4 && view.Own.DeckCount + view.MulliganOffer.Count == 40 &&
                view.Own.Hero.MaxHealth == 40, "Renathal must apply to both seats before opening choices");
        }
        var alternate = DeckCodes.Decode(mode, KingsbaneFixture.HistoricalCode);
        Check(DeckCodes.Encode(mode, alternate) == KingsbaneFixture.HistoricalCode &&
            alternate.Cards.Contains("CORE_REV_018") && alternate.Cards.Contains("CORE_ICC_221") &&
            alternate.Cards.Contains("ICC_221") && alternate.Sideboards["ETC_080"].Contains("CORE_ICC_466"),
            "alternate main and band IDs round trip without canonicalization");
        var other = DeckDraftEditor.Player(alternate) with { PlayerId = "b" };
        var mixed = catalog.Create(mode, 120, seat, other);
        Check(mixed.Phase == MatchPhase.Mulligan && mixed.View(2).Player.Own.Hero.MaxHealth == 40,
            "reserve Renathal keeps the 40-card opening rule");
        Console.WriteLine("PASS 40-card Kingsbane Rogue: 40 main / 3 ETC band / 0 blocked / mulligan");
    }
}
