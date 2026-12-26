using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

// Tourist (Perils in Paradise, set 1905): "Your deck may include {class} cards from Perils in Paradise."
// The proof covers all 13 pinned Tourist cards, the main-deck-only window (Perils in Paradise, the granted class,
// one Tourist), the DK-Tourist three-rune budget, and the shared server validation, inspection, pool and editor
// surfaces. Deck IDs are official 37.2.0.258741 cards; only engine-implemented/admitted printings enter matches:
// VAC_519 (Druid -> Mage), VAC_507 (Paladin -> Rogue) and VAC_501 (Demon Hunter -> Priest). Other Tourists and
// the Warlock -> Death Knight VAC_503 stay in the helper/rune proofs until their card batches are implemented.
internal static class TouristRulesProof
{
    private const MatchMode Mode = MatchMode.WildRanked;
    private const string Druid = "HERO_06", Paladin = "HERO_04", DemonHunter = "HERO_10";
    private const string Vistah = "VAC_519", Lynessa = "VAC_507", Aranna = "VAC_501", GoWithTheFlow = "VAC_428";
    private const string Fireball = "CS2_029", RoguePick = "WORK_005", PriestSpell = "VAC_457", DkTourist = "VAC_503";
    private static int checks;

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("FAIL " + label);
        checks++;
        Console.WriteLine("PASS " + label);
    }

    private static void Reject(Action action, string code, string label)
    {
        try { action(); }
        catch (MatchException error) when (error.Code == code) { checks++; Console.WriteLine("PASS " + label); return; }
        catch (MatchException error) { throw new InvalidOperationException("FAIL " + label + ": got " + error.Code); }
        throw new InvalidOperationException("FAIL " + label + ": accepted");
    }

    private static PlayerSeatSetup Seat(string hero, IEnumerable<string> ids) => new("a", "A", hero, ids.ToArray());

    private static string[] Fillers(string heroId, int count, IEnumerable<string> avoid)
    {
        var blocked = new HashSet<int>((avoid ?? Array.Empty<string>()).Select(id => Cards.FromId(id).Identity));
        var pool = RulesetCatalog.CardPool(Mode, heroId, new()).Where(card => card.Collectible && card.Implemented
                && card.MaxAllowedInDeck == 2 && !DeckbuildingRules.HasSideboard(card.Id) && !FabledRules.IsFabled(card.Id)
                && !FabledRules.IsCompanion(card.Id) && FabledRules.DeckSize(new[] { card.Id }) == 30
                && !blocked.Contains(card.Identity))
            .DistinctBy(card => card.Identity).OrderBy(card => card.Id, StringComparer.Ordinal).Select(card => card.Id).ToArray();
        if (pool.Length < count) throw new InvalidOperationException("fixture: " + pool.Length + " filler cards for " + heroId + ", need " + count);
        return pool.Take(count).ToArray();
    }

    // 30-card list: the supplied cards (official ids, in order) plus plain same-class/Neutral fillers, two copies at a time.
    private static string[] Deck(string heroId, params (string id, int qty)[] cards)
    {
        var ids = cards.SelectMany(row => Enumerable.Repeat(row.id, row.qty)).ToList();
        if (ids.Count > 30) throw new InvalidOperationException("fixture: more than 30 special cards");
        int remaining = 30 - ids.Count;
        var avoid = ids.ToArray();
        foreach (string filler in Fillers(heroId, (remaining + 1) / 2, avoid))
        {
            for (int copy = 0; copy < 2 && remaining > 0; copy++, remaining--) ids.Add(filler);
        }
        if (ids.Count != 30) throw new InvalidOperationException("fixture: deck has " + ids.Count + " cards");
        return ids.ToArray();
    }

    private static string Code(string heroId, IEnumerable<string> ids, IEnumerable<(string owner, string id, int qty)> side = null)
    {
        var main = ids.GroupBy(id => Cards.FromId(id).AssetId).Select(group => (Db: group.Key, Qty: group.Count())).ToArray();
        var boards = (side ?? Enumerable.Empty<(string owner, string id, int qty)>())
            .Select(row => (Db: Cards.FromId(row.id).AssetId, Qty: row.qty, Owner: Cards.FromId(row.owner).AssetId)).ToArray();
        return DeckCodeText.Write(1, Cards.FromId(heroId).AssetId, main, boards.Length == 0 ? null : boards);
    }

    private static void Facts()
    {
        // Official Perils in Paradise Tourist roster pinned by facts/violet-hold-2026-09.json: the tag names the class
        // the Tourist opens. VAC_503 (Warlock) grants Death Knight; WORK_063 is the second Mage Tourist.
        var expected = new Dictionary<string, CardClass>
        {
            ["VAC_336"] = CardClass.WARLOCK,       // Rogue Tourist
            ["VAC_340"] = CardClass.DRUID,         // Warrior Tourist
            ["VAC_413"] = CardClass.WARRIOR,       // Hunter Tourist
            ["VAC_424"] = CardClass.PALADIN,       // Mage Tourist
            ["VAC_437"] = CardClass.SHAMAN,        // Death Knight Tourist
            ["VAC_450"] = CardClass.DEMONHUNTER,   // Shaman Tourist
            ["VAC_501"] = CardClass.PRIEST,        // Demon Hunter Tourist
            ["VAC_503"] = CardClass.DEATHKNIGHT,   // Warlock Tourist
            ["VAC_507"] = CardClass.ROGUE,         // Paladin Tourist
            ["VAC_519"] = CardClass.MAGE,          // Druid Tourist
            ["VAC_957"] = CardClass.HUNTER,        // Priest Tourist
            ["WORK_013"] = CardClass.HUNTER,       // Shaman Tourist
            ["WORK_063"] = CardClass.ROGUE         // Mage Tourist
        };
        var tagged = Cards.All.Where(card => card[(GameTag)3228] != 0).ToArray();
        Check(tagged.Length == expected.Count && tagged.All(card => expected.ContainsKey(card.Id)),
            "13 pinned Tourist-tagged cards found (including WORK_063 and VAC_503)");
        foreach (var card in tagged)
        {
            Check(card.Collectible && card.Type == CardType.MINION && (int)card.Set == TouristRules.PerilsInParadise
                && TouristRules.IsTourist(card) && TouristRules.GrantedClass(card) == expected[card.Id]
                && card.Class != expected[card.Id]
                && CardClassRules.IsAllowedInDeck(card, card.Class),
                card.Id + ": collectible Perils in Paradise minion, " + card.Class + " card granting " + expected[card.Id]);
            Check(!TouristRules.IsGrantedClassCard(card, expected[card.Id]),
                card.Id + ": a Tourist is not a granted-class pick of its own grant");
        }
        Check(TouristRules.GrantedClass(Cards.FromId(Fireball)) == null && !TouristRules.IsTourist(Cards.FromId(Fireball)),
            "an ordinary class card is not a Tourist");

        // The base rule is unchanged: VAC_428 is a Mage card, VAC_519 a Druid card, CS2_029 a Mage card.
        Check(CardClassRules.IsAllowedInDeck(Cards.FromId(Vistah), CardClass.DRUID)
            && !CardClassRules.IsAllowedInDeck(Cards.FromId(Vistah), CardClass.MAGE)
            && !CardClassRules.IsAllowedInDeck(Cards.FromId(GoWithTheFlow), CardClass.DRUID)
            && CardClassRules.IsAllowedInDeck(Cards.FromId(GoWithTheFlow), CardClass.MAGE)
            && CardClassRules.IsAllowedInDeck(Cards.FromId(Fireball), CardClass.MAGE)
            && !CardClassRules.IsAllowedInDeck(Cards.FromId(Fireball), CardClass.DRUID),
            "CardClassRules keeps its single-card contract without a Tourist context");
        Check(TouristRules.IsGrantedClassCard(Cards.FromId(GoWithTheFlow), CardClass.MAGE)
            && !TouristRules.IsGrantedClassCard(Cards.FromId(GoWithTheFlow), CardClass.ROGUE)
            && !TouristRules.IsGrantedClassCard(Cards.FromId(Fireball), CardClass.MAGE)
            && !TouristRules.IsGrantedClassCard(Cards.FromId("VAC_938"), CardClass.MAGE),
            "granted-class picks: Perils in Paradise class card only; Neutral and older-set cards never need or get the allowance");
    }

    private static void HelperRules()
    {
        Card vistah = Cards.FromId(Vistah), lynessa = Cards.FromId(Lynessa), flow = Cards.FromId(GoWithTheFlow);
        Card fireball = Cards.FromId(Fireball), rogue1905 = Cards.FromId(RoguePick), aranna = Cards.FromId(Aranna);
        Card maestra = Cards.FromId("VAC_336"), rayla = Cards.FromId("VAC_424"), skyla = Cards.FromId("WORK_063");
        Card darkmarrow = Cards.FromId(DkTourist), dk2Frost = Cards.FromId("VAC_513"), dk1B1F = Cards.FromId("VAC_426"), dk1Unholy = Cards.FromId("VAC_445");

        var druidTourist = new[] { vistah, flow, flow };
        Check(TouristRules.ValidateMainDeck(druidTourist, CardClass.DRUID) == MainDeckViolation.None
            && TouristRules.IsAllowedInDeck(flow, CardClass.DRUID, druidTourist)
            && TouristRules.GrantedClass(druidTourist, CardClass.DRUID) == CardClass.MAGE,
            "Druid + Vistah + Perils Mage cards is legal; Vistah grants Mage");
        Check(TouristRules.ValidateMainDeck(new[] { flow, flow }, CardClass.DRUID) == MainDeckViolation.WrongClass
            && !TouristRules.IsAllowedInDeck(flow, CardClass.DRUID, new[] { flow, flow }),
            "Druid + VAC_428 without Vistah is wrong class");
        Check(TouristRules.ValidateMainDeck(new[] { vistah, flow, fireball }, CardClass.DRUID) == MainDeckViolation.WrongClass
            && !TouristRules.IsAllowedInDeck(fireball, CardClass.DRUID, new[] { vistah, flow }),
            "a Mage card from another set (Fireball) stays wrong class even with Vistah");
        Check(TouristRules.ValidateMainDeck(new[] { vistah, flow, rogue1905 }, CardClass.DRUID) == MainDeckViolation.WrongClass
            && !TouristRules.IsAllowedInDeck(rogue1905, CardClass.DRUID, new[] { vistah, flow }),
            "a Perils in Paradise card of a different class (Rogue WORK_005) stays wrong class for Druid + Vistah");
        Check(TouristRules.ValidateMainDeck(new[] { lynessa, rogue1905 }, CardClass.PALADIN) == MainDeckViolation.None
            && TouristRules.GrantedClass(new[] { lynessa, rogue1905 }, CardClass.PALADIN) == CardClass.ROGUE,
            "Paladin + Lynessa + Perils Rogue card is legal; Lynessa grants Rogue");
        Check(TouristRules.ValidateMainDeck(new[] { aranna, Cards.FromId(PriestSpell) }, CardClass.DEMONHUNTER) == MainDeckViolation.None,
            "Demon Hunter + Aranna + Perils Priest card is legal; Aranna grants Priest");
        Check(TouristRules.ValidateMainDeck(new[] { aranna, flow }, CardClass.DEMONHUNTER) == MainDeckViolation.WrongClass,
            "Demon Hunter + Aranna does not open Mage's Go with the Flow");
        Check(TouristRules.ValidateMainDeck(new[] { vistah, flow }, CardClass.PALADIN) == MainDeckViolation.WrongClass
            && TouristRules.GrantedClass(new[] { vistah, flow }, CardClass.PALADIN) == null,
            "a Tourist the hero cannot play (Druid Vistah in Paladin) opens nothing and is wrong class");

        // Only one Tourist, including two copies of the same Tourist and two different Tourists where the second is
        // class-legal only through the first one's allowance.
        Check(TouristRules.ValidateMainDeck(new[] { vistah, vistah, flow }, CardClass.DRUID) == MainDeckViolation.TooManyTourists,
            "two copies of the same Tourist are too many Tourists (even though Go with the Flow is class-legal via the first)");
        Check(TouristRules.ValidateMainDeck(new[] { lynessa, maestra, rogue1905 }, CardClass.PALADIN) == MainDeckViolation.TooManyTourists
            && TouristRules.IsAllowedInDeck(maestra, CardClass.PALADIN, new[] { lynessa, maestra })
            && TouristRules.IsGrantedClassCard(maestra, CardClass.ROGUE),
            "Paladin + Lynessa + second Rogue Tourist Maestra is too many Tourists (not wrong class)");
        Check(TouristRules.ValidateMainDeck(new[] { rayla, skyla }, CardClass.MAGE) == MainDeckViolation.TooManyTourists
            && TouristRules.ValidateMainDeck(new[] { rayla, skyla }, CardClass.MAGE) != MainDeckViolation.WrongClass,
            "two different same-class Tourists (Mage Raylla + Skyla) are too many Tourists");
        Check(TouristRules.ValidateMainDeck(new[] { maestra, lynessa }, CardClass.PALADIN) == MainDeckViolation.TooManyTourists,
            "the anchor Tourist may appear after a granted-class Tourist: Lynessa still anchors and the pair hits the limit");
        Check(TouristRules.ValidateMainDeck(new[] { lynessa, maestra, rayla }, CardClass.PALADIN) == MainDeckViolation.WrongClass,
            "a second Tourist's granted class (Maestra's Warlock/Raylla's Paladin card) is not opened: only wrong class remains");
        Check(TouristRules.ValidateMainDeck(new[] { maestra, rayla }, CardClass.DRUID) == MainDeckViolation.WrongClass,
            "cross-class Tourists without a base-legal anchor are wrong class, not a Tourist-limit list");
        Check(TouristRules.GrantedClass(new[] { lynessa, maestra }, CardClass.PALADIN) == null, "two Tourists grant nothing to the deck helper");

        // A Tourist granting Death Knight subjects the whole list to the three-rune budget; no Tourist means the
        // old non-Death-Knight behaviour (the extra-class cards are rejected by the class pass, runes stay irrelevant).
        var runeLegal = new[] { darkmarrow, dk2Frost, dk1B1F };
        var runeIllegal = new[] { darkmarrow, dk2Frost, dk1B1F, dk1Unholy };
        Check(TouristRules.ValidateMainDeck(runeLegal, CardClass.WARLOCK) == MainDeckViolation.None
            && RuneRules.FromCards(runeLegal).Total == 3
            && RuneRules.IsLegalForDeck(RuneRules.FromCards(runeLegal), CardClass.WARLOCK, runeLegal),
            "Warlock + Darkmarrow: 2 Frost with 1 Blood/1 Frost is a legal three-rune combination");
        Check(TouristRules.ValidateMainDeck(runeIllegal, CardClass.WARLOCK) == MainDeckViolation.None
            && RuneRules.FromCards(runeIllegal).Total == 4
            && !RuneRules.IsLegalForDeck(RuneRules.FromCards(runeIllegal), CardClass.WARLOCK, runeIllegal),
            "Warlock + Darkmarrow: adding 1 Unholy exceeds the three-rune budget");
        Check(RuneRules.IsLegalForDeck(RuneRules.FromCards(runeIllegal), CardClass.WARLOCK, new[] { dk2Frost, dk1B1F, dk1Unholy })
            && RuneRules.IsLegalForClass(RuneRules.FromCards(runeIllegal), CardClass.MAGE)
            && !RuneRules.IsLegalForClass(RuneRules.FromCards(runeIllegal), CardClass.DEATHKNIGHT)
            && !RuneRules.IsLegalForDeck(RuneRules.FromCards(runeIllegal), CardClass.DEATHKNIGHT, runeIllegal),
            "rune budget follows a main-deck DK Tourist, while the Death Knight hero and the class-only helper keep their contracts");
        var doubleDark = new[] { darkmarrow, darkmarrow, dk2Frost, dk1B1F, dk1Unholy };
        Check(TouristRules.ValidateMainDeck(doubleDark, CardClass.WARLOCK) == MainDeckViolation.TooManyTourists
            && RuneRules.IsLegalForDeck(RuneRules.FromCards(doubleDark), CardClass.WARLOCK, doubleDark),
            "a second Tourist does not anchor a rune budget; the Tourist-limit rule rejects that list instead");
    }

    private static void ServerRules(RulesetCatalog catalog)
    {
        string[] druidTourist = Deck(Druid, (Vistah, 1), (GoWithTheFlow, 2));
        string[] druidNoTourist = Deck(Druid, (GoWithTheFlow, 2));
        string[] druidOldMage = Deck(Druid, (Vistah, 1), (GoWithTheFlow, 2), (Fireball, 1));
        string[] druidRoguePick = Deck(Druid, (Vistah, 1), (RoguePick, 1));
        string[] druidTwoTourists = Deck(Druid, (Vistah, 2), (GoWithTheFlow, 2));
        string[] paladinTourist = Deck(Paladin, (Lynessa, 1), (RoguePick, 2));
        string[] paladinWrongTourist = Deck(Paladin, (Lynessa, 1), (Aranna, 1));
        string[] dhTourist = Deck(DemonHunter, (Aranna, 1), (PriestSpell, 2));
        string[] dhWrongClass = Deck(DemonHunter, (Aranna, 1), (GoWithTheFlow, 2));
        Check(druidTourist.Count(id => id == Vistah) == 1 && druidTourist.Count(id => id == GoWithTheFlow) == 2
            && paladinTourist.Contains(RoguePick) && dhTourist.Count(id => id == PriestSpell) == 2,
            "fixtures: 30-card Tourist lists with the official Perils in Paradise cross-class picks");

        foreach (var (hero, deck, label) in new[] {
            (Druid, druidTourist, "Druid + Vistah + Go with the Flow x2"),
            (Paladin, paladinTourist, "Paladin + Lynessa + Rogue WORK_005 x2"),
            (DemonHunter, dhTourist, "Demon Hunter + Aranna + Priest VAC_457 x2") })
        {
            var seat = Seat(hero, deck);
            catalog.ValidateDeck(Mode, seat);
            var started = catalog.Create(Mode, 120, seat with { PlayerId = "a" }, seat with { PlayerId = "b" });
            Check(started.Phase == MatchPhase.Mulligan, label + ": server validation passes and the engine starts at mulligan");
            string code = Code(hero, deck);
            var report = DeckInspection.Inspect(Mode, code);
            Check(report.Playable && report.Error == null && report.BlockedCopies == 0 && report.Count == 30
                && report.Cards.All(row => row.Problem == null && row.Implemented),
                label + ": inspection reports 30 playable cards with no blocked copies");
            var decoded = DeckCodes.Decode(Mode, code);
            Check(decoded.Cards.Order(StringComparer.Ordinal).SequenceEqual(deck.Order(StringComparer.Ordinal))
                && DeckInspection.Inspect(Mode, DeckCodes.Encode(Mode, decoded)).Playable,
                label + ": deck code round-trips through the Tourist-aware validator");
        }

        // A Tourist in an E.T.C. band is a sideboard pick: it neither counts towards the one-Tourist limit nor opens
        // the main deck's class window. The band keeps its existing base-class eligibility.
        string[] sideboardTourist = Deck(Druid, (DeckbuildingRules.Etc, 1), (GoWithTheFlow, 2));
        var etcBand = new Dictionary<string, string[]> { [DeckbuildingRules.Etc] = new[] { Vistah, "CS2_182", "CS2_179" } };
        var sideboardSeat = new PlayerSeatSetup("a", "A", Druid, sideboardTourist, etcBand);
        Check(DeckbuildingRules.Eligible(DeckbuildingRules.Etc, Cards.FromId(Vistah), FormatType.FT_WILD, CardClass.DRUID)
            && !DeckbuildingRules.Eligible(DeckbuildingRules.Etc, Cards.FromId(GoWithTheFlow), FormatType.FT_WILD, CardClass.DRUID),
            "E.T.C. band accepts the Druid Tourist as a sideboard card but not the cross-class Perils card (existing base-class rule)");
        Reject(() => catalog.ValidateDeck(Mode, sideboardSeat), "wrong_class",
            "a Tourist only in the E.T.C. band does not open Go with the Flow for the Druid main deck");
        var sideReport = DeckInspection.Inspect(Mode, Code(Druid, sideboardTourist,
            etcBand.SelectMany(row => row.Value.Select(id => (row.Key, id, 1)))));
        Check(!sideReport.Playable && sideReport.Error == "wrong_class"
            && sideReport.Cards.Single(row => row.Id == GoWithTheFlow).Problem == "wrong_class"
            && sideReport.Cards.Single(row => row.Id == Vistah).Problem == null,
            "inspection keeps the sideboard Tourist neutral and flags the unbacked main-deck Go with the Flow");

        // Wrong class: no Tourist, another set, another class, another Tourist's grant, and an unplayable Tourist.
        Reject(() => catalog.ValidateDeck(Mode, Seat(Druid, druidNoTourist)), "wrong_class", "Druid + Go with the Flow without Vistah rejected");
        Reject(() => catalog.ValidateDeck(Mode, Seat(Druid, druidOldMage)), "wrong_class", "Druid + Vistah + old-set Mage Fireball rejected");
        Reject(() => catalog.ValidateDeck(Mode, Seat(Druid, druidRoguePick)), "wrong_class", "Druid + Vistah + Rogue Perils card rejected");
        Reject(() => catalog.ValidateDeck(Mode, Seat(DemonHunter, dhWrongClass)), "wrong_class", "Demon Hunter + Aranna + Mage Go with the Flow rejected");
        Reject(() => catalog.ValidateDeck(Mode, Seat(Paladin, paladinWrongTourist)), "wrong_class", "Paladin + Lynessa + Demon Hunter Tourist Aranna rejected (Rogue is the only grant)");

        var noTouristReport = DeckInspection.Inspect(Mode, Code(Druid, druidNoTourist));
        Check(!noTouristReport.Playable && noTouristReport.Error == "wrong_class" && noTouristReport.BlockedCopies == 2
            && noTouristReport.Cards.Single(row => row.Id == GoWithTheFlow).Problem == "wrong_class",
            "inspection: without Vistah both Go with the Flow copies are wrong_class");
        var oldMageReport = DeckInspection.Inspect(Mode, Code(Druid, druidOldMage));
        Check(!oldMageReport.Playable && oldMageReport.Error == "wrong_class" && oldMageReport.BlockedCopies == 1
            && oldMageReport.Cards.Single(row => row.Id == Fireball).Problem == "wrong_class"
            && oldMageReport.Cards.Single(row => row.Id == GoWithTheFlow).Problem == null
            && oldMageReport.Cards.Single(row => row.Id == Vistah).Problem == null,
            "inspection: Vistah opens Perils Mage cards only; Fireball is the sole wrong_class row");
        var rogueReport = DeckInspection.Inspect(Mode, Code(Druid, druidRoguePick));
        Check(!rogueReport.Playable && rogueReport.Error == "wrong_class" && rogueReport.BlockedCopies == 1
            && rogueReport.Cards.Single(row => row.Id == RoguePick).Problem == "wrong_class"
            && rogueReport.Cards.Single(row => row.Id == Vistah).Problem == null,
            "inspection: Rogue WORK_005 is wrong_class in Druid + Vistah");
        var wrongGrantReport = DeckInspection.Inspect(Mode, Code(Paladin, paladinWrongTourist));
        Check(!wrongGrantReport.Playable && wrongGrantReport.Error == "wrong_class" && wrongGrantReport.BlockedCopies == 1
            && wrongGrantReport.Cards.Single(row => row.Id == Aranna).Problem == "wrong_class"
            && wrongGrantReport.Cards.Single(row => row.Id == Lynessa).Problem == null,
            "inspection: Paladin + Lynessa flags Aranna (wrong class), not Lynessa");
        var dhWrongReport = DeckInspection.Inspect(Mode, Code(DemonHunter, dhWrongClass));
        Check(!dhWrongReport.Playable && dhWrongReport.Error == "wrong_class" && dhWrongReport.BlockedCopies == 2
            && dhWrongReport.Cards.Single(row => row.Id == GoWithTheFlow).Problem == "wrong_class"
            && dhWrongReport.Cards.Single(row => row.Id == Aranna).Problem == null,
            "inspection: Aranna opens Priest only, so Go with the Flow copies are wrong_class");

        // Only one Tourist: two copies of Vistah (the same implemented Tourist) are rejected as invalid_deck, not
        // wrong_class and not copy_limit, because the class pass first accepts Go with the Flow through the anchor.
        Reject(() => catalog.ValidateDeck(Mode, Seat(Druid, druidTwoTourists)), "invalid_deck",
            "Druid + two Vistah copies rejected as invalid_deck (tourist limit)");
        var twoTouristReport = DeckInspection.Inspect(Mode, Code(Druid, druidTwoTourists));
        Check(!twoTouristReport.Playable && twoTouristReport.Error == "invalid_deck" && twoTouristReport.BlockedCopies == 2
            && twoTouristReport.Cards.Single(row => row.Id == Vistah).Problem == "invalid_deck"
            && twoTouristReport.Cards.Single(row => row.Id == GoWithTheFlow).Problem == null,
            "inspection: the excess Vistah copies are invalid_deck while Go with the Flow stays legal through the first Vistah");

        // The deck editor follows the current draft: the Perils pool opens when the anchor enters, granted cards
        // cannot be added before it, removing the anchor is refused, and a second Tourist is refused.
        Check(!RulesetCatalog.CardPool(Mode, Druid, new()).Any(card => card.Id == GoWithTheFlow)
            && RulesetCatalog.CardPool(Mode, Druid, new()).Any(card => card.Id == Vistah)
            && RulesetCatalog.CardPool(Mode, Druid, new()).Any(card => card.Id == "VAC_938"),
            "base Druid pool: Vistah and Neutral Perils cards, no cross-class Go with the Flow without a deck");
        var draftPool = RulesetCatalog.CardPool(Mode, Druid, new(), mainDeck: new[] { Cards.FromId(Vistah), Cards.FromId(GoWithTheFlow) })
            .Select(card => card.Id).ToHashSet(StringComparer.Ordinal);
        Check(draftPool.Contains(GoWithTheFlow) && draftPool.Contains("VAC_938") && !draftPool.Contains(RoguePick) && !draftPool.Contains(Fireball)
            && draftPool.Contains(Vistah),
            "Druid pool with Vistah adds Perils Mage cards only (Go with the Flow; no Rogue, Fireball, or other Mage-set cards)");
        var paladinPool = RulesetCatalog.CardPool(Mode, Paladin, new(), mainDeck: new[] { Cards.FromId(Lynessa) })
            .Select(card => card.Id).ToHashSet(StringComparer.Ordinal);
        Check(paladinPool.Contains(RoguePick) && paladinPool.Contains("VAC_334") && !paladinPool.Contains(GoWithTheFlow),
            "Paladin pool with Lynessa adds Perils Rogue cards (WORK_005, VAC_334) and not Mage cards");
        var dhPool = RulesetCatalog.CardPool(Mode, DemonHunter, new(), mainDeck: new[] { Cards.FromId(Aranna) })
            .Select(card => card.Id).ToHashSet(StringComparer.Ordinal);
        Check(dhPool.Contains(PriestSpell) && !dhPool.Contains(GoWithTheFlow) && !dhPool.Contains(RoguePick),
            "Demon Hunter pool with Aranna adds Perils Priest cards (VAC_457) only");
        using (var editor = new DeckDraftEditor(catalog, Mode, new(), new PresetDto("", "tourist-draft", Druid, [])))
        {
            Check(!editor.Pool().Any(card => card.Id == GoWithTheFlow), "editor: empty Druid draft pool has no cross-class Go with the Flow");
            Reject(() => editor.Add(GoWithTheFlow), "wrong_class", "editor: adding Go with the Flow before Vistah is rejected");
            Check(editor.Deck.Cards.Count == 0, "editor: rejected add leaves the draft unchanged");
            editor.Add(Vistah);
            Check(editor.Pool().Any(card => card.Id == GoWithTheFlow) && !editor.Pool().Any(card => card.Id == RoguePick),
                "editor: adding Vistah opens Perils Mage cards in the pool");
            editor.Add(GoWithTheFlow);
            editor.Add(GoWithTheFlow);
            Check(editor.Deck.Cards.SequenceEqual(new[] { Vistah, GoWithTheFlow, GoWithTheFlow }), "editor: granted Perils cards enter the draft");
            Reject(() => editor.Remove(0), "wrong_class", "editor: removing Vistah while Go with the Flow stays is rejected");
            Check(editor.Deck.Cards.SequenceEqual(new[] { Vistah, GoWithTheFlow, GoWithTheFlow }), "editor: rejected remove leaves the draft unchanged");
            Reject(() => editor.Add(Vistah), "invalid_deck", "editor: adding a second Tourist is rejected as invalid_deck");
            Check(editor.Deck.Cards.Count == 3, "editor: rejected second Tourist leaves the draft unchanged");
        }
    }

    internal static void Run(RulesetCatalog catalog)
    {
        Facts();
        HelperRules();
        ServerRules(catalog);
        Console.WriteLine("PASS tourist-rules: " + checks + " checks (13 Tourist cards, main-deck window, one-Tourist limit, DK runes, server validation/inspection/pool/editor)");
    }
}
