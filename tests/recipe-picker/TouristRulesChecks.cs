using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// Tourist (Perils in Paradise, set 1905) through the plugin's deckbuilding surfaces: LocalDecks main-deck
// validation and rune budget, NativeDeckCodeImport planning (ordinary and lossless Wild), PlayableDeck/import
// completeness, the shipped recipe validator, and the Warlock -> Death Knight Tourist rune helper.
internal static class TouristRulesChecks
{
    private const string Druid = "HERO_06", Paladin = "HERO_04", DemonHunter = "HERO_10", Warlock = "HERO_07";
    private const string Vistah = "VAC_519", Lynessa = "VAC_507", Aranna = "VAC_501", GoWithTheFlow = "VAC_428";
    private const string Fireball = "CS2_029", RoguePick = "WORK_005", PriestSpell = "VAC_457", DkTourist = "VAC_503";
    private static int checks;
    private static void Check(bool ok, string label) { if (!ok) throw new Exception("FAIL " + label); checks++; Console.WriteLine("PASS " + label); }
    private static void Rejects(Action action, string fragment, string label)
    {
        try { action(); }
        catch (Exception error) when (error is InvalidOperationException || error is ArgumentException || error is DeckCodeRefusal)
        {
            if (fragment != null && !error.Message.Contains(fragment, StringComparison.Ordinal))
                throw new Exception("FAIL " + label + ": unexpected message " + error.Message);
            checks++; Console.WriteLine("PASS " + label); return;
        }
        throw new Exception("FAIL accepted " + label);
    }

    private static string[] Fillers(string hero, int count, params string[] avoid)
    {
        var cls = LocalDecks.HeroClass(hero);
        var avoidIds = new HashSet<string>(avoid, StringComparer.Ordinal);
        var avoidIdentities = new HashSet<int>(avoid.Select(id => Cards.FromId(id).Identity));
        var pool = LocalDecks.WildCards.Value.Where(card => card.Collectible && LocalDecks.IsPlayableWildCard(card.Id)
                && LocalDecks.IsAllowedInDeck(card, cls) && !LocalDecks.IsTouristCard(card) && card.MaxAllowedInDeck == 2
                && !LocalDecks.HasModelledSideboard(card.Id) && LocalDecks.FabledBundle(card.Id).Count == 0
                && LocalDecks.DeckSize(new[] { card.Id }) == 30
                && !avoidIds.Contains(card.Id) && !avoidIdentities.Contains(card.Identity))
            .GroupBy(card => card.Identity).Select(group => group.OrderBy(card => card.Id, StringComparer.Ordinal).First())
            .Select(card => card.Id).OrderBy(id => id, StringComparer.Ordinal).Take(count).ToArray();
        if (pool.Length < count) throw new Exception("FAIL fixture: " + pool.Length + " Wild fillers for " + hero + ", need " + count);
        return pool;
    }

    private static string[] Deck(string hero, params (string id, int qty)[] cards)
    {
        var ids = cards.SelectMany(row => Enumerable.Repeat(row.id, row.qty)).ToList();
        if (ids.Count > 30) throw new Exception("FAIL fixture: more than 30 special cards");
        int remaining = 30 - ids.Count;
        foreach (string filler in Fillers(hero, (remaining + 1) / 2, ids.ToArray()))
            for (int copy = 0; copy < 2 && remaining > 0; copy++, remaining--) ids.Add(filler);
        if (ids.Count != 30) throw new Exception("FAIL fixture: deck has " + ids.Count + " cards");
        return ids.ToArray();
    }

    private static DeckRecipe RecipeFor(string[] deck) => new DeckRecipe {
        Id = "tourist-proof", Name = "Tourist Druid", Class = "DRUID", Hero = Druid, Archetype = "tourist", Role = "fun",
        Difficulty = "easy", Tag = "fan", Style = "midrange", Preview = "A Tourist Druid proof recipe.", Format = LocalProfile.WildFormat,
        Guide = new RecipeGuide { Strategy = "Play Vistah, then cast Mage spells.", Mulligan = "Keep Vistah.",
            StrategyCards = new() { deck.Contains(Vistah) ? Vistah : GoWithTheFlow }, KeepCards = new() { GoWithTheFlow } },
        Source = new RecipeSource { Site = "proof", Url = "https://example.invalid/tourist", Accessed = "2026-12-26", Patch = "37.2", DeckCode = "PROOF", Changes = "Initial proof list." },
        Cards = deck.GroupBy(id => id).Select(group => new RecipeCard { Id = group.Key, Count = group.Count() }).ToList()
    };

    internal static int Run()
    {
        var druidClass = LocalDecks.HeroClass(Druid);
        Card vistah = Cards.FromId(Vistah), flow = Cards.FromId(GoWithTheFlow), fireball = Cards.FromId(Fireball);
        string[] druidTourist = Deck(Druid, (Vistah, 1), (GoWithTheFlow, 2));
        string[] druidNoTourist = Deck(Druid, (GoWithTheFlow, 2));
        string[] druidOldMage = Deck(Druid, (Vistah, 1), (GoWithTheFlow, 2), (Fireball, 1));
        string[] druidRoguePick = Deck(Druid, (Vistah, 1), (RoguePick, 1));
        string[] druidTwoTourists = Deck(Druid, (Vistah, 2), (GoWithTheFlow, 2));
        string[] paladinTourist = Deck(Paladin, (Lynessa, 1), (RoguePick, 2));
        string[] dhTourist = Deck(DemonHunter, (Aranna, 1), (PriestSpell, 2));
        Check(druidTourist.Count(id => id == GoWithTheFlow) == 2 && paladinTourist.Contains(RoguePick) && dhTourist.Count(id => id == PriestSpell) == 2,
            "fixtures: 30-card Tourist lists with Perils in Paradise cross-class picks");

        // Shared main-deck helper behind LocalDecks.Custom / WildDraft / PlayableDeck / recipe validation.
        LocalDecks.ValidateMainDeck(new[] { vistah, flow }, druidClass);
        Check(LocalDecks.IsAllowedInDeck(flow, druidClass, new[] { vistah }), "main-deck helper: Vistah opens Go with the Flow for Druid");
        Rejects(() => LocalDecks.ValidateMainDeck(new[] { flow }, druidClass), "selected class", "main-deck helper: Go with the Flow without Vistah is wrong class");
        Rejects(() => LocalDecks.ValidateMainDeck(new[] { vistah, flow, fireball }, druidClass), "selected class", "main-deck helper: Fireball stays wrong class with Vistah");
        Rejects(() => LocalDecks.ValidateMainDeck(new[] { vistah, flow, Cards.FromId(RoguePick) }, druidClass), "selected class", "main-deck helper: Rogue Perils card stays wrong class for Druid + Vistah");
        Rejects(() => LocalDecks.ValidateMainDeck(new[] { vistah, vistah, flow }, druidClass), "only one Tourist", "main-deck helper: two Vistahs hit the one-Tourist limit");
        LocalDecks.ValidateMainDeck(new[] { Cards.FromId(Lynessa), Cards.FromId(RoguePick) }, LocalDecks.HeroClass(Paladin));
        LocalDecks.ValidateMainDeck(new[] { Cards.FromId(Aranna), Cards.FromId(PriestSpell) }, LocalDecks.HeroClass(DemonHunter));
        Check(true, "main-deck helper: Paladin + Lynessa and Demon Hunter + Aranna open their own granted classes");

        // Warlock + Darkmarrow chooses a Rune combination like a Death Knight deck; without the main-deck Tourist the old non-DK rule stands.
        var warlockClass = LocalDecks.HeroClass(Warlock);
        Card darkmarrow = Cards.FromId(DkTourist), dk2Frost = Cards.FromId("VAC_513"), dk1B1F = Cards.FromId("VAC_426"), dk1Unholy = Cards.FromId("VAC_445");
        LocalDecks.ValidateRunes(new[] { darkmarrow, dk2Frost, dk1B1F }, warlockClass);
        Check(true, "plugin runes: Warlock + Darkmarrow with a legal three-rune combination passes");
        Rejects(() => LocalDecks.ValidateRunes(new[] { darkmarrow, dk2Frost, dk1B1F, dk1Unholy }, warlockClass), "three runes",
            "plugin runes: Warlock + Darkmarrow with four runes is refused");
        LocalDecks.ValidateRunes(new[] { dk2Frost, dk1B1F, dk1Unholy }, warlockClass);
        Check(true, "plugin runes: a non-DK deck without a DK Tourist keeps the old rune-agnostic behaviour");

        // Explicit deck construction through the plugin: complete lists accept a legal Tourist, everything else is refused.
        var built = LocalDecks.WildDraft("Tourist Druid", Druid, druidTourist, null, true);
        Check(built.CardIds.Count == 30 && built.Build().Count == 30, "WildDraft builds a complete Druid Tourist deck");
        var playable = LocalProfile.PlayableDeck("Tourist Druid", Druid, druidTourist, null, LocalProfile.WildFormat);
        Check(playable.CardIds.Count == 30 && playable.CardIds.Count(id => id == GoWithTheFlow) == 2 && playable.CardIds.Count(id => id == Vistah) == 1,
            "PlayableDeck accepts the Druid Tourist list for Wild");
        Rejects(() => LocalProfile.PlayableDeck("No Tourist", Druid, druidNoTourist, null, LocalProfile.WildFormat), null,
            "PlayableDeck refuses Go with the Flow without Vistah");
        Rejects(() => LocalProfile.PlayableDeck("Old Mage", Druid, druidOldMage, null, LocalProfile.WildFormat), null,
            "PlayableDeck refuses Fireball in Druid + Vistah");
        Rejects(() => LocalProfile.PlayableDeck("Rogue Perils", Druid, druidRoguePick, null, LocalProfile.WildFormat), null,
            "PlayableDeck refuses Rogue WORK_005 in Druid + Vistah");
        Rejects(() => LocalProfile.PlayableDeck("Two Tourists", Druid, druidTwoTourists, null, LocalProfile.WildFormat), "only one Tourist",
            "PlayableDeck refuses two Vistahs as too many Tourists");
        Check(LocalProfile.PlayableDeck("Tourist Paladin", Paladin, paladinTourist, null, LocalProfile.WildFormat).CardIds.Count == 30
            && LocalProfile.PlayableDeck("Tourist DH", DemonHunter, dhTourist, null, LocalProfile.WildFormat).CardIds.Count == 30,
            "PlayableDeck accepts Paladin + Lynessa + Rogue Perils and Demon Hunter + Aranna + Priest Perils");

        // Ordinary Wild import: class legality is decided over the whole candidate list, so the Tourist may appear after its granted cards.
        static IEnumerable<(string, int)> Rows(IEnumerable<string> ids) => ids.Select(id => ((string, int))(id, 1));
        var plan = NativeDeckCodeImport.Plan(Druid, "Tourist Druid", "New deck", Rows(druidTourist), null, wild: true);
        Check(plan.Dropped == 0 && plan.WrongClass == 0 && plan.OverLimit == 0 && plan.AwaitingSupport == 0
            && plan.Cards.SequenceEqual(druidTourist), "ordinary Wild import accepts Druid + Vistah + Go with the Flow with nothing dropped");
        var reordered = new List<string>(druidTourist);
        reordered.Remove(Vistah);
        reordered.Insert(2, Vistah);
        var late = NativeDeckCodeImport.Plan(Druid, "Late Tourist", "New deck", Rows(reordered), null, wild: true);
        Check(late.Dropped == 0 && late.Cards.SequenceEqual(reordered) && late.Cards.Count(id => id == Vistah) == 1 && late.Cards.Count(id => id == GoWithTheFlow) == 2,
            "ordinary Wild import: Vistah after Go with the Flow still anchors the list and keeps code order");
        var paladinPlan = NativeDeckCodeImport.Plan(Paladin, "Tourist Paladin", "New deck", Rows(paladinTourist), null, wild: true);
        var dhPlan = NativeDeckCodeImport.Plan(DemonHunter, "Tourist DH", "New deck", Rows(dhTourist), null, wild: true);
        Check(paladinPlan.Dropped == 0 && paladinPlan.Cards.SequenceEqual(paladinTourist)
            && dhPlan.Dropped == 0 && dhPlan.Cards.SequenceEqual(dhTourist),
            "ordinary Wild import accepts Paladin + Lynessa and Demon Hunter + Aranna Tourist lists");
        var noTouristPlan = NativeDeckCodeImport.Plan(Druid, "No Tourist", "New deck", Rows(druidNoTourist), null, wild: true);
        Check(noTouristPlan.WrongClass == 2 && noTouristPlan.Dropped == 2 && noTouristPlan.Cards.Count == 28 && !noTouristPlan.Cards.Contains(GoWithTheFlow),
            "ordinary Wild import drops Go with the Flow without Vistah as wrong class");
        var oldMagePlan = NativeDeckCodeImport.Plan(Druid, "Old Mage", "New deck", Rows(druidOldMage), null, wild: true);
        Check(oldMagePlan.WrongClass == 1 && oldMagePlan.Dropped == 1 && oldMagePlan.Cards.Count == 29 && !oldMagePlan.Cards.Contains(Fireball)
            && oldMagePlan.Cards.Count(id => id == GoWithTheFlow) == 2 && oldMagePlan.Cards.Contains(Vistah),
            "ordinary Wild import drops only Fireball from Druid + Vistah + Go with the Flow");
        var roguePlan = NativeDeckCodeImport.Plan(Druid, "Rogue Perils", "New deck", Rows(druidRoguePick), null, wild: true);
        Check(roguePlan.WrongClass == 1 && roguePlan.Dropped == 1 && !roguePlan.Cards.Contains(RoguePick) && roguePlan.Cards.Contains(Vistah),
            "ordinary Wild import drops Rogue WORK_005 from Druid + Vistah as wrong class");
        var twoTouristPlan = NativeDeckCodeImport.Plan(Druid, "Two Tourists", "New deck", Rows(druidTwoTourists), null, wild: true);
        Check(twoTouristPlan.WrongClass == 0 && twoTouristPlan.OverLimit == 1 && twoTouristPlan.Dropped == 1 && twoTouristPlan.Cards.Count == 29
            && twoTouristPlan.Cards.Count(id => id == Vistah) == 1 && twoTouristPlan.Cards.Count(id => id == GoWithTheFlow) == 2,
            "ordinary Wild import trims the second Vistah as over the one-Tourist limit and keeps its granted Go with the Flow copies");
        Rejects(() => NativeDeckCodeImport.RequireCompleteImport(twoTouristPlan), "不符合构筑规则", "ordinary import of two Vistahs is refused as incomplete");

        // Lossless Wild import keeps every known official card as a draft (like other cross-class picks); playability then
        // validates the Tourist rules. A valid Tourist deck is both lossless and playable.
        var lossless = NativeDeckCodeImport.Plan(Druid, "Tourist Druid", "New deck", Rows(druidTourist), null, wild: true, preserveUnsupported: true);
        Check(lossless.Dropped == 0 && lossless.AwaitingSupport == 0 && lossless.Cards.SequenceEqual(druidTourist),
            "lossless Wild import keeps the whole Druid Tourist list with no pending cards");
        var losslessNoTourist = NativeDeckCodeImport.Plan(Druid, "No Tourist", "New deck", Rows(druidNoTourist), null, wild: true, preserveUnsupported: true);
        Check(losslessNoTourist.Dropped == 0 && losslessNoTourist.AwaitingSupport == 0 && losslessNoTourist.Cards.SequenceEqual(druidNoTourist),
            "lossless Wild import keeps Go with the Flow without Vistah as a saved draft (no lossy drop)");
        Rejects(() => LocalProfile.PlayableDeck("No Tourist", Druid, losslessNoTourist.Cards.ToArray(), null, LocalProfile.WildFormat), null,
            "the preserved no-Tourist draft is not playable");
        string[] twoDifferentTourists = Deck(Paladin, (Lynessa, 1), (Aranna, 1));
        var losslessTwo = NativeDeckCodeImport.Plan(Paladin, "Two Tourists", "New deck", Rows(twoDifferentTourists), null, wild: true, preserveUnsupported: true);
        Check(losslessTwo.Dropped == 0 && losslessTwo.AwaitingSupport == 0 && losslessTwo.Cards.Contains(Lynessa) && losslessTwo.Cards.Contains(Aranna),
            "lossless Wild import keeps two different Tourists as a saved draft");
        Rejects(() => LocalProfile.PlayableDeck("Two Tourists", Paladin, losslessTwo.Cards.ToArray(), null, LocalProfile.WildFormat), null,
            "a draft with Lynessa and Aranna is not playable (Aranna is not a Rogue card and the pair breaks the one-Tourist rule)");

        // Recipe validation and the unlocked profile path share the same main-deck rule.
        var recipeErrors = NativeRecipeLibrary.Current.Validate(RecipeFor(druidTourist));
        Check(recipeErrors.Count == 0, "RecipeLibrary.Validate accepts a Druid Tourist recipe");
        var noTouristErrors = NativeRecipeLibrary.Current.Validate(RecipeFor(druidNoTourist));
        Check(noTouristErrors.Count == 1 && noTouristErrors[0].Contains("Card does not belong to selected class.", StringComparison.Ordinal),
            "RecipeLibrary.Validate rejects Go with the Flow without Vistah: " + string.Join(" | ", noTouristErrors));
        var twoTouristErrors = NativeRecipeLibrary.Current.Validate(RecipeFor(druidTwoTourists));
        Check(twoTouristErrors.Any(error => error.Contains("only one Tourist", StringComparison.Ordinal)),
            "RecipeLibrary.Validate rejects two Vistahs as too many Tourists: " + string.Join(" | ", twoTouristErrors));

        string root = Path.Combine(Path.GetTempPath(), "tourist-rules-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            using var profile = new LocalProfile(Path.Combine(root, "profile.xml"));
            var settings = profile.PlaySettings;
            settings.SetFullUnlock(true);
            profile.ChangePlaySettings(settings);
            var good = profile.CreateDraftFromCode("Tourist Druid", Druid, druidTourist, null, LocalProfile.WildFormat, imported: true);
            Check(!good.IncompleteImport && profile.IsDeckComplete(good.Id), "unlocked profile: imported Druid Tourist deck is complete and playable");
            var noTourist = profile.CreateDraftFromCode("No Tourist", Druid, druidNoTourist, null, LocalProfile.WildFormat, imported: true);
            Check(!noTourist.IncompleteImport && !profile.IsDeckComplete(noTourist.Id) && profile.NotPlayableReason(noTourist.Id).Contains("请检查狂野套牌"),
                "unlocked profile: Go with the Flow without Vistah is saved but not playable");
            var oldMage = profile.CreateDraftFromCode("Old Mage", Druid, druidOldMage, null, LocalProfile.WildFormat, imported: true);
            Check(!oldMage.IncompleteImport && !profile.IsDeckComplete(oldMage.Id), "unlocked profile: Fireball in Druid + Vistah is saved but not playable");
            Rejects(() => profile.CreateDraftFromCode("Two Vistahs", Druid, druidTwoTourists, null, LocalProfile.WildFormat, imported: true), null,
                "unlocked profile: two Vistah copies exceed the Legendary copy limit at import");
            var two = profile.CreateDraftFromCode("Two Tourists", Paladin, losslessTwo.Cards.ToArray(), null, LocalProfile.WildFormat, imported: true);
            Check(!two.IncompleteImport && !profile.IsDeckComplete(two.Id), "unlocked profile: Lynessa + Aranna draft is saved but not playable");
            var paladin = profile.CreateDraftFromCode("Tourist Paladin", Paladin, paladinTourist, null, LocalProfile.WildFormat, imported: true);
            var dh = profile.CreateDraftFromCode("Tourist DH", DemonHunter, dhTourist, null, LocalProfile.WildFormat, imported: true);
            Check(profile.IsDeckComplete(paladin.Id) && profile.IsDeckComplete(dh.Id), "unlocked profile: Paladin + Lynessa and Demon Hunter + Aranna Tourist decks are complete");
        }
        finally { Directory.Delete(root, true); }
        return checks;
    }
}
