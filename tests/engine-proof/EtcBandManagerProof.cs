using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

// E.T.C., Band Manager (ETC_080): three-card controller band, Discover one, consume the chosen slot,
// copied/stolen E.T.C. reads the acting controller's own band, and no band card starts in the deck.
internal static class EtcBandManagerProof
{
    private const string Etc = "ETC_080";
    private static readonly string[] RogueBand = { "ULD_003", "WORK_005", "EX1_015" };
    private static readonly string[] OpponentBand = { "CS2_179", "CS2_200", "EX1_556" };

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);
    private static void Reject(Action action, string message)
    {
        bool rejected = false;
        try { action(); }
        catch (InvalidOperationException) { rejected = true; }
        Check(rejected, message);
    }
    private static void ClearHand(Controller player)
    {
        foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
    }
    private static bool Answer(Game game, int entity)
    {
        var decision = game.GetPendingDecisions().Single();
        return game.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId, new[] { entity }), out _);
    }
    // A legal 40-card Wild Rogue list: E.T.C. + Prince Renathal + 19 distinct implemented neutral non-Legendary
    // minions twice each (no sideboard cards among them).
    private static string[] LegalMain()
    {
        var picks = Cards.All.Where(card => card.Collectible && card.Implemented && card.Type == CardType.MINION
                && card.Rarity != Rarity.LEGENDARY && card.Id != Etc && card.Id != "REV_018"
                && card.Class == CardClass.NEUTRAL && card.Set == CardSet.EXPERT1
                && CardClassRules.IsAllowedInDeck(card, CardClass.ROGUE) && WildCatalog.IsPrinting(card)
                && !FabledRules.IsFabled(card.Id) && !FabledRules.IsCompanion(card.Id)
                && !DeckbuildingRules.HasSideboard(card.Id) && FabledRules.DeckSize(new[] { card.Id }) == 30
                && (card.Power == null || (card.Power.PowerTask == null && card.Power.Trigger == null && card.Power.Aura == null
                    && card.Power.DeathrattleTask == null && card.Power.ComboTask == null && card.Power.TopdeckTask == null
                    && card.Power.OverkillTask == null && card.Power.Enchant == null)))
            .OrderBy(card => card.Cost).ThenBy(card => card.Id, StringComparer.Ordinal)
            .DistinctBy(card => card.Identity).Take(19).Select(card => card.Id).ToArray();
        Check(picks.Length == 19 && picks.All(id => !RogueBand.Contains(id) && !OpponentBand.Contains(id)),
            "legal 40-card main deck fixture: 19 distinct neutral vanilla bodies");
        return new[] { Etc, "REV_018" }.Concat(picks.SelectMany(id => new[] { id, id })).ToArray();
    }
    private static string[] FillerMain()
    {
        var main = new[] { Etc, "REV_018" }.Concat(Enumerable.Repeat("CS2_182", 38)).ToArray();
        return main;
    }
    private static Game New(string[] main, string[] slots, bool start = true, bool skipMulligan = true,
        string[] secondMain = null, string[] secondSlots = null, FormatType format = FormatType.FT_WILD)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1, RandomSeed = 19, Shuffle = true, SkipMulligan = skipMulligan, History = true, Logging = false,
            FormatType = format, Player1HeroClass = CardClass.ROGUE, Player2HeroClass = CardClass.ROGUE,
            Player1Deck = main.Select(Cards.FromId).ToList(),
            Player2Deck = (secondMain ?? Enumerable.Repeat("CS2_182", 30).ToArray()).Select(Cards.FromId).ToList(),
            Player1Sideboards = slots == null ? null : new Dictionary<string, string[]> { [Etc] = slots },
            Player2Sideboards = secondSlots == null ? null : new Dictionary<string, string[]> { [Etc] = secondSlots }
        });
        if (start) { game.StartGame(); ClearHand(game.Player1); ClearHand(game.Player2); }
        return game;
    }

    [GroupProof("etc-band-manager")]
    internal static void Run()
    {
        RegistrationAndDomains();
        ValidationAndCopyLimits();
        OpeningAndStandard();
        DiscoverConsumesControllerBand();
        DuplicateSlotsAndCapacity();
        CopiedOrStolenUsesActingControllerBand();
        Console.WriteLine("PASS etc-band-manager: registration, deckbuilding, opening, discover consumption, duplicates, overflow, copy/steal");
    }

    private static void RegistrationAndDomains()
    {
        var etc = Cards.FromId(Etc);
        Check(etc != null && etc.Implemented && etc.Collectible && etc.AssetId == 90749 && etc.Type == CardType.MINION
            && etc.Cost == 4 && etc.ATK == 4 && etc.Health == 4 && etc[GameTag.BATTLECRY] > 0 && etc[GameTag.DISCOVER] > 0,
            "ETC_080 registered as implemented 4/4 Battlecry Discover minion (dbf 90749)");
        Check(DeckbuildingRules.HasSideboard(Etc) && DeckbuildingRules.SlotCount(Etc) == 3
            && DeckbuildingRules.HasSideboard("JAIL_397") && DeckbuildingRules.SlotCount("JAIL_397") == 1
            && DeckbuildingRules.HasSideboard("JAIL_831") && DeckbuildingRules.SlotCount("JAIL_831") == 3
            && DeckbuildingRules.HasSideboard("TOY_330") && DeckbuildingRules.SlotCount("TOY_330") == 3,
            "ETC has three band slots; Beatrix/Underbelly unchanged; Zilliax now has its three Module sideboard slots");
        Check(WildCatalog.IsConstructed(Etc) && WildCatalog.IsConstructed("ULD_003") && WildCatalog.IsConstructed("WORK_005")
            && WildCatalog.IsConstructed("TOY_330"), "ETC, Zephrys, Quick Pick and the implemented Zilliax are admitted to constructed");

        bool Eligible(string id, FormatType format = FormatType.FT_WILD, CardClass? cls = CardClass.ROGUE)
            => DeckbuildingRules.Eligible(Etc, Cards.FromId(id), format, cls);
        Check(Eligible("ULD_003") && Eligible("WORK_005") && Eligible("EX1_015"), "minion, spell and another implemented card are band-eligible");
        Check(Eligible("CS2_029", FormatType.FT_WILD, null), "without a deck class the band predicate accepts any implemented collectible spell");
        Check(!Eligible("CS2_029"), "a class card of another class is not legal in a Rogue band");
        // Exercise the unsupported-card guard independently of which expansions are complete.
        var unsupported = Cards.FromId("DMF_516").Clone();
        unsupported.Implemented = false;
        Check(Eligible("DMF_516") && !DeckbuildingRules.Eligible(Etc, unsupported, FormatType.FT_WILD, CardClass.ROGUE),
            "only the implemented Shek'zara is eligible in a Rogue band");
        Check(!Eligible("REV_018", FormatType.FT_STANDARD), "Wild-only card is rejected in a Standard band");
        Check(!Eligible("BOT_914") && !Eligible("DAL_800") && !Eligible("TOY_700"), "one-card decks cannot be band members");
        var token = Cards.All.First(card => !card.Collectible && card.Implemented && card.Type == CardType.MINION);
        Check(!Eligible(token.Id), "non-collectible token is rejected");
        Check(!Eligible("WORK_005e") && !Eligible("CS2_182", FormatType.FT_UNKNOWN), "enchantment and unknown format are rejected");
        var standard = StandardBand();
        Check(standard.Length == 3 && standard.All(id => Eligible(id, FormatType.FT_STANDARD)), "Standard-legal implemented cards are band-eligible in Standard");
        Check(Eligible(Etc) && !Eligible(Etc, FormatType.FT_STANDARD), "ETC itself is Wild-only in the installed 37.2 meta");
        Check(Eligible(Etc) && Eligible("TOY_330", FormatType.FT_WILD, null) && !DeckbuildingRules.Eligible(Etc, unsupported, FormatType.FT_WILD, null),
            "ETC itself and the implemented Zilliax are collectible band cards; an unimplemented card is not");
        Console.WriteLine("band cards: " + string.Join(",", RogueBand) + " / opponent " + string.Join(",", OpponentBand)
            + " / standard " + string.Join(",", standard));
    }

    private static string[] StandardBand() => Cards.All.Where(card => card.Collectible && card.Implemented
            && card.Type == CardType.MINION && card.Rarity != Rarity.LEGENDARY
            && !FabledRules.IsFabled(card.Id) && !FabledRules.IsCompanion(card.Id)
            && DeckbuildingRules.Eligible(Etc, card, FormatType.FT_STANDARD, CardClass.ROGUE))
        .OrderBy(card => card.Id, StringComparer.Ordinal).Select(card => card.Id).Distinct().Take(3).ToArray();

    private static Dictionary<string, string[]> Rows(params string[] slots) => new() { [Etc] = slots };

    private static void ValidationAndCopyLimits()
    {
        var main = LegalMain();
        Check(main.Length == 40, "legal Wild Rogue main has 40 cards");
        DeckbuildingRules.Validate(main, Rows(RogueBand), FormatType.FT_WILD);
        DeckbuildingRules.Validate(main, Rows(RogueBand), FormatType.FT_WILD, deckClass: CardClass.ROGUE);
        Reject(() => DeckbuildingRules.Validate(main, null, FormatType.FT_WILD), "Wild ETC deck without a band is rejected");
        Reject(() => DeckbuildingRules.Validate(main, Rows(), FormatType.FT_WILD), "empty band is rejected in a complete deck");
        Reject(() => DeckbuildingRules.Validate(main, Rows(RogueBand[0], RogueBand[1]), FormatType.FT_WILD), "incomplete two-card band is rejected in a complete deck");
        DeckbuildingRules.Validate(main, Rows(RogueBand[0], RogueBand[1]), FormatType.FT_WILD, complete: false, deckClass: CardClass.ROGUE);
        Reject(() => DeckbuildingRules.Validate(main, Rows(RogueBand[0], RogueBand[1], RogueBand[2], "CS2_179"), FormatType.FT_WILD), "more than three band slots rejected");
        DeckbuildingRules.Validate(main, Rows("DMF_516", RogueBand[0], RogueBand[1]), FormatType.FT_WILD, deckClass: CardClass.ROGUE);
        Reject(() => DeckbuildingRules.Validate(main, Rows("TOY_330t97", RogueBand[0], RogueBand[1]), FormatType.FT_WILD), "non-collectible band card rejected");
        Reject(() => DeckbuildingRules.Validate(main, Rows("NOT_A_CARD", RogueBand[0], RogueBand[1]), FormatType.FT_WILD), "unknown band card rejected");
        Reject(() => DeckbuildingRules.Validate(main, Rows("CS2_029", RogueBand[0], RogueBand[1]), FormatType.FT_WILD, deckClass: CardClass.ROGUE),
            "another class's card rejected in a Rogue band");
        Reject(() => DeckbuildingRules.Validate(new[] { "CS2_182" }.Concat(Enumerable.Repeat("CS2_182", 29)).ToArray(), Rows(RogueBand), FormatType.FT_WILD),
            "band without ETC in the main deck rejected");
        var etcNotMain = new[] { "ETC_080", "TOY_330" }.Concat(Enumerable.Repeat("CS2_182", 28)).ToArray();
        Reject(() => DeckbuildingRules.Validate(etcNotMain, new Dictionary<string, string[]> { ["TOY_330"] = RogueBand }, FormatType.FT_WILD),
            "a Zilliax sideboard row holding ordinary band cards is rejected even with ETC in the main deck");

        // Combined main + band copy limits: two ordinary copies, one Legendary copy, across main and band.
        var commonMain = new[] { Etc, "REV_018", "CS2_179", "CS2_179" }.Concat(Enumerable.Repeat("CS2_182", 36)).ToArray();
        Reject(() => DeckbuildingRules.Validate(commonMain, Rows("CS2_179", "EX1_015", "CS2_200"), FormatType.FT_WILD),
            "two main copies plus one band copy of an ordinary card exceeds the combined limit");
        var oneMain = new[] { Etc, "REV_018", "CS2_179" }.Concat(Enumerable.Repeat("CS2_182", 37)).ToArray();
        DeckbuildingRules.Validate(oneMain, Rows("CS2_179", "EX1_015", "CS2_200"), FormatType.FT_WILD);
        Check(true, "one main copy plus one band copy of an ordinary card is legal (combined two)");
        var dupLegend = new[] { Etc, "REV_018", "ULD_003" }.Concat(Enumerable.Repeat("CS2_182", 37)).ToArray();
        Reject(() => DeckbuildingRules.Validate(dupLegend, Rows("ULD_003", "EX1_015", "CS2_200"), FormatType.FT_WILD),
            "Legendary in main and band exceeds the combined one-copy limit");
        Reject(() => DeckbuildingRules.Validate(main, Rows("CS2_179", "CS2_179", "CS2_179"), FormatType.FT_WILD), "three band copies of an ordinary card rejected");
        DeckbuildingRules.Validate(main, Rows("CS2_179", "CS2_179", "EX1_015"), FormatType.FT_WILD);
        Check(true, "two band copies of an ordinary card are legal when the main deck has none");
        var reprintPair = Cards.All.Where(card => card.Collectible && card.Implemented && card.Rarity != Rarity.LEGENDARY
                && CardClassRules.IsAllowedInDeck(card, CardClass.ROGUE) && WildCatalog.IsPrinting(card)
                && !DeckbuildingRules.HasSideboard(card.Id) && !FabledRules.IsFabled(card.Id) && !FabledRules.IsCompanion(card.Id)
                && card.Id != Etc && card.Id != "REV_018" && FabledRules.DeckSize(new[] { card.Id }) == 30
                && card.Id != "EX1_015" && card.Id != "CS2_200")
            .GroupBy(card => card.Identity).First(group => group.Select(card => card.Id).Distinct().Count() >= 2)
            .Select(card => card.Id).Distinct().Take(2).ToArray();
        Check(reprintPair.Length == 2, "fixture: two implemented Rogue/neutral printings share one identity");
        var reprintOneEach = new[] { Etc, "REV_018", reprintPair[0] }.Concat(Enumerable.Repeat("CS2_182", 37)).ToArray();
        DeckbuildingRules.Validate(reprintOneEach, Rows(reprintPair[1], "EX1_015", "CS2_200"), FormatType.FT_WILD);
        Check(true, "one main printing plus one band printing of the same ordinary card is legal (combined two)");
        var reprintMain = new[] { Etc, "REV_018", reprintPair[0], reprintPair[0] }.Concat(Enumerable.Repeat("CS2_182", 36)).ToArray();
        Reject(() => DeckbuildingRules.Validate(reprintMain, Rows(reprintPair[1], "EX1_015", "CS2_200"), FormatType.FT_WILD),
            "reprints share the combined main + band copy limit");

        // Wild/Standard format gates and class legality on the band.
        var standard = StandardBand();
        var standardMain = new[] { Etc, "REV_018" }.Concat(Enumerable.Repeat("CS2_182", 38)).ToArray();
        DeckbuildingRules.Validate(standardMain, Rows(standard), FormatType.FT_STANDARD, deckClass: CardClass.ROGUE);
        Reject(() => DeckbuildingRules.Validate(standardMain, Rows("ULD_003", standard[0], standard[1]), FormatType.FT_STANDARD, deckClass: CardClass.ROGUE),
            "Wild-only band card rejected in Standard");
        var mageCard = Cards.All.First(card => card.Collectible && card.Implemented && card.Class == CardClass.MAGE
            && DeckbuildingRules.Eligible(Etc, card, FormatType.FT_STANDARD, CardClass.MAGE)
            && !FabledRules.IsFabled(card.Id) && !FabledRules.IsCompanion(card.Id)).Id;
        DeckbuildingRules.Validate(standardMain, Rows(mageCard, standard[0], standard[1]), FormatType.FT_STANDARD, deckClass: CardClass.MAGE);
        Reject(() => DeckbuildingRules.Validate(standardMain, Rows(mageCard, standard[0], standard[1]), FormatType.FT_STANDARD, deckClass: CardClass.ROGUE),
            "Standard Mage band card rejected for a Rogue deck");
        Reject(() => DeckbuildingRules.Validate(main, Rows("CS2_029", RogueBand[0], RogueBand[1]), FormatType.FT_WILD, deckClass: CardClass.WARRIOR),
            "Rogue/Wild band checked against the supplied deck class (Warrior)");
    }

    private static void OpeningAndStandard()
    {
        var main = LegalMain();
        var slots = RogueBand;
        var before = New(main, slots, start: false, skipMulligan: true);
        before.StartGame(stopBeforeShuffling: true);
        Core2026Proof.Check(before.Player1.DeckZone.Count == 40 && before.Player1.HandZone.Count == 0,
            "ETC does not add band cards to the starting deck");
        Core2026Proof.Check(before.Player1.DeckCards.Count == 40 && before.Player1.DeckCards.All(card => !slots.Contains(card.Id)),
            "starting deck list keeps 40 main cards and no band card");
        Core2026Proof.Check(DeckbuildingRules.Remaining(before.Player1, Etc).Select(p => p.Card.Id).SequenceEqual(slots),
            "band slots bound to the controller before the opening hand");
        Core2026Proof.Check(before.Player1.SetasideZone.Count(p => slots.Contains(p.Card.Id)) == 3, "band slots live in setaside, not the deck");

        var opening = New(main, slots, start: false, skipMulligan: false);
        opening.StartGame();
        var p = opening.Player1;
        Core2026Proof.Check(p.HandZone.Count is 3 or 4 && p.Choice != null && p.Choice.ChoiceType == ChoiceType.MULLIGAN,
            "opening hand and mulligan offered");
        var handIds = p.HandZone.Select(card => card.Card.Id).ToArray();
        Core2026Proof.Check(handIds.All(id => !slots.Contains(id)) && p.Choice.Choices.All(id => opening.IdEntityDic[id].Card.Id is not ("ULD_003" or "WORK_005" or "EX1_015")),
            "band cards never appear in the opening hand or mulligan offer");
        Core2026Proof.Check(p.DeckZone.Count + p.HandZone.Count == 40 && DeckbuildingRules.Remaining(p, Etc).Length == 3,
            "40 main cards split between deck and hand; all three band slots intact");
        foreach (var player in new[] { opening.Player1, opening.Player2 })
            Core2026Proof.Check(opening.Process(ChooseTask.Mulligan(player, player.Choice.Choices.ToList())), "keep opening hand");
        opening.MainBegin();
        p = opening.Player1;
        Core2026Proof.Check(p.HandZone.Count is 3 or 4 && p.DeckZone.Count + p.HandZone.Count == 40
            && p.HandZone.Concat(p.DeckZone).All(card => !slots.Contains(card.Card.Id)),
            "after mulligan the 40 main cards are split between hand and deck; the band is still outside both");
        Core2026Proof.Check(DeckbuildingRules.Remaining(p, Etc).Length == 3, "mulligan does not consume the band");

        // Standard game binding: ETC's sideboard is gated by the Standard format and Rogue class, even though this
        // 37.2 meta only admits ETC itself in Wild (the server's main-deck admission still rejects it in Standard).
        var standard = StandardBand();
        var standardMain = new[] { Etc, "REV_018" }.Concat(Enumerable.Repeat("CS2_182", 38)).ToArray();
        var g = New(standardMain, standard, format: FormatType.FT_STANDARD);
        Core2026Proof.Check(DeckbuildingRules.Remaining(g.Player1, Etc).Select(p => p.Card.Id).SequenceEqual(standard)
            && g.Player1.DeckZone.All(card => !standard.Contains(card.Card.Id)),
            "Standard ETC band validates and binds without entering the deck");
        Reject(() => New(standardMain, new[] { "ULD_003", standard[0], standard[1] }, format: FormatType.FT_STANDARD, start: false),
            "Game setup rejects a Wild card in a Standard ETC band");
    }

    private static void DiscoverConsumesControllerBand()
    {
        var slots = RogueBand;
        var g = New(LegalMain(), slots);
        var p = g.Player1;
        var etcId = Play(g, p, Etc).Id;
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "ETC Battlecry offers all three band cards");
        Check(p.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(slots), "band offers preserve configured order");
        Check(g.Facts != null && p.Choice.HistoryDiscoverId != 0, "ETC's choice is recorded as a Discover");

        foreach (var x in new[] { g, g.CloneExact(history: true), Game.LoadSnapshot(g.SaveSnapshot()) })
        {
            var owner = x.Player1;
            int chosen = owner.Choice.Choices[1];
            Check(Answer(x, chosen), "band choice accepted through the decision API");
            var reward = owner.HandZone.Single(card => card.Card.Id == slots[1]);
            Check(reward.Zone == owner.HandZone && reward.Cost == reward.Card.Cost,
                "chosen band card enters hand at its printed cost (no Underbelly discount)");
            Check(reward[GameTag.CREATOR] == etcId && reward[GameTag.DISPLAYED_CREATOR] == etcId, "chosen card keeps ETC as creator");
            Check(DeckbuildingRules.Remaining(owner, Etc).Select(p => p.Card.Id).SequenceEqual(new[] { slots[0], slots[2] }),
                "chosen slot consumed and ordered remainder kept");
            ((Minion)x.IdEntityDic[etcId]).Silence();
            Check(DeckbuildingRules.Remaining(owner, Etc).Length == 2, "Silence cannot replenish the controller's band");
        }

        // Replay on the same game: only remaining cards are offered, once each, then the exhausted band is silent-safe.
        var etc = (Minion)p.BoardZone.Single(m => m.Card.Id == Etc);
        p.HandZone.Add(p.BoardZone.Remove(etc));
        PlayEntity(g, p, etc);
        Check(p.Choice != null && p.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { slots[0], slots[2] }),
            "replaying ETC offers only the remaining band cards");
        Check(Answer(g, p.Choice.Choices[1]), "second band choice accepted");
        Check(DeckbuildingRules.Remaining(p, Etc).Select(p => p.Card.Id).SequenceEqual(new[] { slots[0] }) && p.HandZone.Count(c => c.Card.Id == slots[2]) == 1,
            "second choice consumes exactly one slot and gives one card");
        etc = (Minion)p.BoardZone.Single(m => m.Card.Id == Etc);
        p.HandZone.Add(p.BoardZone.Remove(etc));
        PlayEntity(g, p, etc);
        Check(p.Choice != null && p.Choice.Choices.Count == 1 && g.IdEntityDic[p.Choice.Choices[0]].Card.Id == slots[0],
            "the last remaining band card is still offered as a one-card Discover");
        Check(Answer(g, p.Choice.Choices[0]), "last band choice accepted");
        Check(DeckbuildingRules.Remaining(p, Etc).Length == 0 && p.HandZone.Any(card => card.Card.Id == slots[0]),
            "last band slot consumed and its card added to hand");
        etc = (Minion)p.BoardZone.Single(m => m.Card.Id == Etc);
        int handBefore = p.HandZone.Count;
        p.HandZone.Add(p.BoardZone.Remove(etc));
        PlayEntity(g, p, etc);
        Check(p.Choice == null && DeckbuildingRules.Remaining(p, Etc).Length == 0 && p.HandZone.Count == handBefore,
            "exhausted band opens no Discover, adds nothing and does not crash");
        var clones = new[] { g.CloneExact(history: true), Game.LoadSnapshot(g.SaveSnapshot()) };
        Check(clones.All(x => DeckbuildingRules.Remaining(x.Player1, Etc).Length == 0), "band consumption survives clone/snapshot");

        var auto = New(FillerMain(), RogueBand);
        var autoOwner = auto.Player1;
        var autoEtc = Add(autoOwner, Etc);
        Check(AutoPlayRules.Play(autoEtc, autoOwner.Hero, battlecry: true), "auto-play ETC resolves its Discover");
        Check(autoOwner.Choice == null && DeckbuildingRules.Remaining(autoOwner, Etc).Length == 2
            && autoOwner.HandZone.Count(card => RogueBand.Contains(card.Card.Id)) == 1,
            "auto-play chooses one band card through the normal choice and consumes its slot");
    }

    private static void DuplicateSlotsAndCapacity()
    {
        var slots = new[] { "EX1_015", "EX1_015", "CS2_179" };
        DeckbuildingRules.Validate(FillerMain(), Rows(slots), FormatType.FT_WILD, deckClass: CardClass.ROGUE);
        var g = New(FillerMain(), slots);
        var p = g.Player1;
        Play(g, p, Etc);
        Check(p.Choice != null && p.Choice.Choices.Count == 2
            && p.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).SequenceEqual(new[] { "EX1_015", "CS2_179" }),
            "duplicate band slots yield distinct offers");
        int first = p.Choice.Choices.First(id => g.IdEntityDic[id].Card.Id == "EX1_015");
        Check(Answer(g, first), "duplicate choice accepted");
        Check(DeckbuildingRules.Remaining(p, Etc).Count(card => card.Card.Id == "EX1_015") == 1
            && DeckbuildingRules.Remaining(p, Etc).Length == 2, "only one duplicate band slot is consumed");
        var etc = (Minion)p.BoardZone.Single(m => m.Card.Id == Etc);
        p.HandZone.Add(p.BoardZone.Remove(etc));
        PlayEntity(g, p, etc);
        Check(p.Choice != null && p.Choice.Choices.Count == 2, "a duplicate copy remains offerable on replay");
        Check(Answer(g, p.Choice.Choices.First(id => g.IdEntityDic[id].Card.Id == "EX1_015")), "second duplicate choice accepted");
        Check(DeckbuildingRules.Remaining(p, Etc).Select(card => card.Card.Id).SequenceEqual(new[] { "CS2_179" }),
            "both duplicate copies consumed before the distinct card");
        etc = (Minion)p.BoardZone.Single(m => m.Card.Id == Etc);
        p.HandZone.Add(p.BoardZone.Remove(etc));
        PlayEntity(g, p, etc);
        Check(p.Choice != null && p.Choice.Choices.Count == 1 && g.IdEntityDic[p.Choice.Choices[0]].Card.Id == "CS2_179",
            "distinct remaining card offered after duplicates");
        Check(Answer(g, p.Choice.Choices[0]), "distinct remaining choice accepted");

        // Full hand: the chosen card is burned to the graveyard and the slot is still consumed.

        var full = New(FillerMain(), RogueBand);
        var owner = full.Player1;
        Play(full, owner, Etc);
        var chosen = full.IdEntityDic[owner.Choice.Choices[0]].Card.Id;
        while (!owner.HandZone.IsFull) Add(owner, "CS2_182");
        Check(Answer(full, owner.Choice.Choices[0]), "full-hand band choice resolves");
        Check(owner.HandZone.Count == 10 && DeckbuildingRules.Remaining(owner, Etc).Length == 2
            && owner.GraveyardZone.Any(card => card.Card.Id == chosen),
            "overflow burns the chosen band card to the graveyard and consumes its slot");
    }

    private static void CopiedOrStolenUsesActingControllerBand()
    {
        // An opponent with no band of their own who plays a generated/copied ETC gets no Discover and cannot touch P1's band.
        var g = New(FillerMain(), RogueBand);
        End(g);
        var copied = Play(g, g.Player2, Etc);
        Check(g.Player2.Choice == null && g.Player2.HandZone.All(card => !RogueBand.Contains(card.Card.Id)),
            "acting controller with an empty band gets no Discover and no card");
        Check(DeckbuildingRules.Remaining(g.Player1, Etc).Length == 3, "copied ETC does not consume the opponent's band");

        // Both players have a band: stealing P1's played ETC, bouncing it and replaying it as P2 reads P2's own band.
        var main2 = new[] { Etc }.Concat(Enumerable.Repeat("CS2_182", 29)).ToArray();
        var game = New(FillerMain(), RogueBand, secondMain: main2, secondSlots: OpponentBand);
        var p1 = game.Player1;
        var p2 = game.Player2;
        Play(game, p1, Etc);
        Check(Answer(game, p1.Choice.Choices[0]), "P1 first band choice accepted");
        Check(p1.Choice == null && DeckbuildingRules.Remaining(p1, Etc).Select(p => p.Card.Id).SequenceEqual(new[] { RogueBand[1], RogueBand[2] }),
            "P1 consumed its first band slot");
        var etc = (Minion)p1.BoardZone.Single(m => m.Card.Id == Etc);
        new ControlTask(EntityType.TARGET).Process(game, p2, p2.Hero, etc);
        Check(etc.Controller == p2 && etc.Zone == p2.BoardZone && DeckbuildingRules.Remaining(p1, Etc).Length == 2,
            "ETC changes controller without moving the band payload");
        End(game);
        p2.HandZone.Add(p2.BoardZone.Remove(etc));
        PlayEntity(game, p2, etc);
        Check(p2.Choice != null && p2.Choice.Choices.Select(id => game.IdEntityDic[id].Card.Id).SequenceEqual(OpponentBand),
            "stolen/replayed ETC offers the acting controller's own three band cards");
        Check(Answer(game, p2.Choice.Choices[0]), "P2 band choice accepted");
        Check(p2.HandZone.Any(card => card.Card.Id == OpponentBand[0]) && p2.HandZone.All(card => !RogueBand.Contains(card.Card.Id)),
            "P2 receives its own band card, never one from P1's band");
        Check(DeckbuildingRules.Remaining(p2, Etc).Select(p => p.Card.Id).SequenceEqual(new[] { OpponentBand[1], OpponentBand[2] })
            && DeckbuildingRules.Remaining(p1, Etc).Select(p => p.Card.Id).SequenceEqual(new[] { RogueBand[1], RogueBand[2] }),
            "each controller's band is consumed independently");
    }
}
