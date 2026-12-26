using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

internal static class SingleCardRulesProof
{
    internal static void Run(RulesetCatalog catalog)
    {
        const MatchMode wild = MatchMode.WildRanked;
        static void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException(reason);
        }
        static void Refuses(Action action, string code)
        {
            try { action(); }
            catch (MatchException failure) when (failure.Code == code) { return; }
            throw new InvalidOperationException("Expected " + code);
        }
        foreach (var (id, dbf, banned) in new[] {
            ("BOT_914", 50477, "EDR_527"), ("DAL_800", 56047, "ULD_291"), ("TOY_700", 104819, "TTN_401") })
        {
            var code = DeckCodeText.Write(1, 930, [(dbf, 1)], null);
            var report = DeckInspection.Inspect(wild, code);
            Check(report is { Playable: true, Count: 1, Sideboards: 0, BlockedCopies: 0 } &&
                report.Cards.Single().Id == id, "one-card inspection " + id);
            var deck = DeckCodes.Decode(wild, code);
            Check(deck.Cards.Single() == id && DeckCodes.Encode(wild, deck) == code, "unchanged deck code " + id);
            var first = DeckDraftEditor.Player(deck) with { PlayerId = "first" };
            var second = first with { PlayerId = "second" };
            var match = catalog.Create(wild, 307, first, second);
            var replay = catalog.Create(wild, 307, first, second);
            Check(match.Phase == MatchPhase.Mulligan && match.InitialShuffle.SameAs(replay.InitialShuffle),
                "seeded deck expansion " + id);
            foreach (int seat in new[] { 1, 2 })
            {
                var own = match.View(seat).Player;
                Check(own.MulliganOffer.Count is 3 or 4 && own.Own.DeckCount >= 16 &&
                    !own.Hand.Any(c => c.CardId == id) && own.Own.Hero.CardId == replay.View(seat).Player.Own.Hero.CardId,
                    "draw recipe cards after the class is selected");
            }
            Check(first.DeckCardIds.SequenceEqual([id]) && second.DeckCardIds.SequenceEqual([id]), "preserve submissions");
            Refuses(() => catalog.ValidateDeck(wild, first with { DeckCardIds = [id, "CS2_182"] }), "deck_must_have_1_cards");
            Refuses(() => catalog.ValidateDeck(MatchMode.StandardRanked, first), "card_not_in_format");
            Refuses(() => catalog.CreateWithRules(wild, 307, first, second, new RoomRulesDto(BannedCards: [banned])), "banned_card");
            Refuses(() => catalog.CreateWithRules(wild, 307, first, second, new RoomRulesDto(BannedHeroes: ["HERO_02"])), "banned_hero");
            Console.WriteLine("PASS " + id + " one-card deck, seeded replay, both seats, wrong-size and ban checks");
        }
    }
}
