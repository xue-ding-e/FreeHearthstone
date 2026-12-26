using System.Xml.Serialization;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;

// Current-save Play settings: "Start at Legend #1" seeds every supported ranked ladder (Standard, Wild and, when
// available, Classic) at Legend #1, both at creation and when enabled on an existing save; the other ProfileOptions
// fields (including LegendRating) stay live on the open save, persist, roll back as one transaction and never pay a
// creation-style milestone twice.
internal static class PlaySettingsSaveChecks
{
    private static void Check(bool value, string message) { if (!value) throw new Exception("Play settings save: " + message); }

    private static LocalProfileData Read(string path)
    {
        using var stream = File.OpenRead(path);
        return (LocalProfileData)new XmlSerializer(typeof(LocalProfileData)).Deserialize(stream);
    }

    private static void Write(string path, LocalProfileData data)
    {
        using var stream = File.Create(path);
        new XmlSerializer(typeof(LocalProfileData)).Serialize(stream, data);
    }

    private static readonly string[] MechMagePairs = {
        "GVG_001", "GVG_002", "GVG_006", "GVG_013", "GVG_078", "GVG_084",
        "GVG_091", "GVG_093", "GVG_094", "GVG_102", "GVG_106", "AT_096",
        "CORE_GVG_085", "CORE_CS2_023", "CORE_CS2_029"
    };

    private static string[] ExpectedFormats()
    {
        var formats = new List<string> { LocalProfile.StandardFormat };
        if (LocalDecks.WildEnabled) formats.Add(LocalProfile.WildFormat);
        if (LocalDecks.ClassicStarters.Count != 0) formats.Add(LocalProfile.ClassicFormat);
        return formats.ToArray();
    }

    private static string[] SideMilestones(string format)
    {
        string prefix = format == LocalProfile.WildFormat ? "wild-" : "classic-";
        return Enumerable.Range(1, 9).Select(step => prefix + (step * 15)).Concat(new[] { prefix + "legend" }).ToArray();
    }

    internal static void Run(string root, bool installClassic = false)
    {
        Directory.CreateDirectory(root);
        var previousTop = LocalProfile.NpcLegendTopRating;
        var previousNumber = LocalProfile.NpcLegendNumber;
        try
        {
            LocalProfile.NpcLegendTopRating = _ => 1900;
            LocalProfile.NpcLegendNumber = (rating, count) => count == 0 ? 1 : rating >= 1900 ? 1 : 2;
            if (installClassic)
            {
                InstallClassicCatalog();
                Check(LocalDecks.ClassicStarters.Count > 0, "standalone save suite requires the Classic catalog");
            }
            CreationSeedsEveryLadder(Path.Combine(root, "creation-legend"));
            ExistingSaveLiveEdit(Path.Combine(root, "existing-legend"));
            LegendRatingAndRollback(Path.Combine(root, "rating-rollback"));
            NumericEdits(Path.Combine(root, "numeric-edits"));
            ProgressionEdits(Path.Combine(root, "progression-edits"));
            LegacyCreationBackfill(Path.Combine(root, "legacy-backfill"));
            UiSourcePin();
            if (LocalDecks.ClassicStarters.Count > 0) ClassicLadderWhenAvailable(Path.Combine(root, "classic-legend"));
        }
        finally
        {
            LocalProfile.NpcLegendTopRating = previousTop;
            LocalProfile.NpcLegendNumber = previousNumber;
        }
        Console.WriteLine("PASS Play settings on the open save: Legend #1 in " + string.Join("/", ExpectedFormats())
            + ", live editing seeds existing saves, rates, relogin and rollback");
    }

    // Classic is a supported ranked ladder only when its catalog is available on this client; the headless progression
    // suite has no client install, so this installs the same synthetic 503-definition Classic catalog the Classic proofs
    // use in --play-settings-save before any card access. The aggregate progression suite exercises
    // the catalogs it already loaded. The engine cannot switch its installed catalog mid-process.
    private static void InstallClassicCatalog()
    {
        var pool = new[] { "CS2_118", "CS2_119", "CS2_120", "CS2_121", "CS2_125", "CS2_131", "CS2_168",
            "CS2_171", "CS2_172", "CS2_179", "CS2_182", "CS2_200", "CS2_201", "CS2_231", "CS2_222" };
        var collectible = pool.Select(id => (Id: id, Rarity: Rarity.FREE))
            .Concat(new[] { "EX1_561", "EX1_012", "EX1_298", "EX1_016", "NEW1_030", "EX1_110" }.Select(id => (Id: id, Rarity: Rarity.LEGENDARY)))
            .Concat(new[] { "EX1_005", "EX1_564", "NEW1_021", "EX1_105" }.Select(id => (Id: id, Rarity: Rarity.EPIC)))
            .Concat(new[] { "NEW1_019", "EX1_284", "NEW1_020", "EX1_055" }.Select(id => (Id: id, Rarity: Rarity.RARE)))
            .Concat(new[] { "EX1_029", "EX1_008", "EX1_096", "EX1_011" }.Select(id => (Id: id, Rarity: Rarity.COMMON))).ToArray();
        var fixture = new InstalledClassicDefinitions();
        for (int i = 0; i < 503; i++)
        {
            string id = i < collectible.Length ? "VAN_" + collectible[i].Id : i == 502 ? "VAN_EX1_tk9" : "VAN_fixture_" + i;
            int dbf = i + 990000;
            fixture.AddCard(dbf, id, id, "");
            fixture.AddTag(dbf, (int)GameTag.COLLECTIBLE, i < 382 ? 1 : 0, false);
            fixture.AddTag(dbf, (int)GameTag.CARDTYPE, (int)CardType.MINION, false);
            fixture.AddTag(dbf, (int)GameTag.CLASS, (int)CardClass.NEUTRAL, false);
            fixture.AddTag(dbf, (int)GameTag.RARITY, (int)(i < collectible.Length ? collectible[i].Rarity : Rarity.COMMON), false);
            fixture.AddTag(dbf, (int)GameTag.HEALTH, 3, false);
            fixture.AddTag(dbf, (int)GameTag.COST, 2, false);
        }
        fixture.Install();
        foreach (var card in collectible.Where(x => x.Rarity == Rarity.RARE || x.Rarity == Rarity.EPIC))
            Check(LocalDecks.StoredCard("VAN_" + card.Id).Rarity == card.Rarity, "Classic season fixture rarity " + card.Id);
    }

    private static void ClassicLadderWhenAvailable(string root)
    {
        Check(ExpectedFormats().Contains(LocalProfile.ClassicFormat), "Classic fixture makes Classic a supported ladder");
        Directory.CreateDirectory(root);
        string legacy = Path.Combine(root, "profile.xml");
        var slot = ProfileCatalog.Create(legacy, "Classic Legend", new ProfileOptions { StartLegendOne = true });
        string path = ProfileCatalog.ProfilePathForId(legacy, slot.Id);
        var created = Read(path);
        var classicSeed = created.LegendSeeds.Single(seed => seed.Format == LocalProfile.ClassicFormat);
        Check(created.ClassicLadderRuleVersion == LadderRules.RuleVersion && created.ClassicLadderState != null
            && created.ClassicLadderState.StarIndex == LadderRules.LegendIndex && created.ClassicLadderState.BestStarIndex == LadderRules.LegendIndex
            && created.ClassicLadderState.HiddenRating == 1900 && created.ClassicLadderState.LegendReached
            && created.ClassicLadderState.Multiplier == 1 && created.ClassicLadderState.PlacementGames == LadderRules.PlacementLength
            && created.ClassicLadderState.FloorsRewarded.SequenceEqual(SideMilestones(LocalProfile.ClassicFormat))
            && classicSeed.Milestones.SequenceEqual(SideMilestones(LocalProfile.ClassicFormat)) && classicSeed.Rating == 1900
            && created.ClassicLegendDeck?.Legacy == true && created.ClassicSeason == 0 && created.ClassicSeasonResetMatch == 0
            && !created.SeasonCashIns.Any(),
            "Classic creation holds a real Legend #1 state, pays its floor/Legend milestones once and keeps its season counters untouched");
        int sideGold = SideMilestones(LocalProfile.WildFormat).Length * 50 + SideMilestones(LocalProfile.ClassicFormat).Length * 50;
        Check(created.GoldBalance == LocalWelcomeGift.Gold + sideGold
            && created.UnopenedPacks.Single(pack => pack.PackType == FairPackRules.Wild).Count == SideMilestones(LocalProfile.WildFormat).Length
            && created.UnopenedPacks.Single(pack => pack.PackType == FairPackRules.Classic).Count == SideMilestones(LocalProfile.ClassicFormat).Length,
            "Classic and Wild creation milestones grant their own packs and gold once");
        using (var profile = new LocalProfile(path))
        {
            Check(profile.ClassicLadder.LegendReached && profile.ClassicLadder.StarIndex == LadderRules.LegendIndex
                && profile.ClassicLadder.Rating == 1900 && profile.ClassicLegendNumber == 1
                && profile.LadderStars(LocalProfile.ClassicFormat) == LadderRules.LegendIndex && profile.LadderRank(LocalProfile.ClassicFormat) == "Legend"
                && profile.LadderSeason(LocalProfile.ClassicFormat) == 1,
                "open save shows Classic Legend #1 with its own Legend number and season");
            Check(!profile.CanCashInRank(LocalProfile.ClassicFormat) && profile.CashInBlockReason(LocalProfile.ClassicFormat) == "Play a ranked match first."
                && !profile.CanCashInRank(LocalProfile.WildFormat) && !profile.CanCashInRank(),
                "a freshly seeded ladder must play a ranked match before cash-in (reset count would be zero)");
            var starter = LocalDecks.ClassicStarters[0];
            var match = profile.Begin(starter.Id, starter.Id, 51, null, null, null, CasualRules.ClassicRanked);
            var loss = profile.Settle(match.Id, "Lost", 8, false, new LocalRewardFacts(), 1800);
            profile.AcknowledgeRewardPresentation(match.Id);
            Check(loss.Ladder.StarsBefore == LadderRules.LegendIndex && loss.Ladder.StarsAfter == LadderRules.LegendIndex
                && loss.Ladder.RatingBefore == 1900 && loss.Ladder.RatingAfter < 1900 && loss.TierRewards.Count == 0
                && loss.AchievementGrants.Count == 0 && profile.ClassicLadder.LegendReached && profile.ClassicLadder.Rating == loss.Ladder.RatingAfter
                && profile.ClassicRankedHistory.Count == 1, "first Classic loss settles from the seeded Legend #1 rating and pays nothing again");
            Check(profile.CanCashInRank(LocalProfile.ClassicFormat), "after one settled Classic match the seeded ladder can cash in");
            var receipt = profile.CashInRank(LocalProfile.ClassicFormat);
            Check(receipt.Format == LocalProfile.ClassicFormat && receipt.Season == 2 && receipt.Stars == LadderRules.LegendIndex
                && receipt.RankLabel == "Legend" && receipt.ResetMatchCount == 1 && receipt.PackType == FairPackRules.Classic
                && profile.ClassicLadder.StarIndex == 0 && !profile.ClassicLadder.LegendReached
                && profile.Ledger.ClassicSeason == 2 && profile.Ledger.ClassicSeasonResetMatch == 1
                && profile.LadderSeason(LocalProfile.ClassicFormat) == 2
                && profile.Ladder.LegendReached && profile.Ladder.Rating == 1900 && profile.WildLadder.LegendReached && profile.WildLadder.Rating == 1900,
                "Classic cash-in resets only Classic, records the reset after match 1 and leaves Standard/Wild seeded");
            Check(Read(path).ClassicLadderState.FloorsRewarded.SequenceEqual(SideMilestones(LocalProfile.ClassicFormat)),
                "Classic cash-in keeps the first-time floor/Legend milestones");
        }
        using (var reopened = new LocalProfile(path))
        {
            Check(reopened.ClassicLadder.StarIndex == 0 && !reopened.ClassicLadder.LegendReached
                && reopened.LadderSeason(LocalProfile.ClassicFormat) == 2 && reopened.ClassicRankedHistory.Count == 1
                && reopened.Ledger.ClassicSeasonResetMatch == 1,
                "relogin replays the Classic seed, its first loss and the cash-in reset boundary in order");
            Check(reopened.Ladder.LegendReached && reopened.Ladder.Rating == 1900 && reopened.WildLadder.LegendReached
                && reopened.WildLadder.Rating == 1900 && reopened.PendingMilestoneCatchUp == null,
                "Classic cash-in leaves the other seeded ladders and the acknowledged creation receipt alone");
            var starter = LocalDecks.ClassicStarters[0];
            var win = reopened.Begin(starter.Id, starter.Id, 52, null, null, null, CasualRules.ClassicRanked);
            var won = reopened.Settle(win.Id, "Won", 8, false, new LocalRewardFacts(), 1800);
            reopened.AcknowledgeRewardPresentation(win.Id);
            Check(won.Ladder.StarsBefore == 0 && won.Ladder.StarsAfter > 0 && won.TierRewards.Count == 0
                && reopened.ClassicLadder.StarIndex > 0 && reopened.LadderSeason(LocalProfile.ClassicFormat) == 2,
                "the new Classic season climbs from Bronze 10 without re-paying paid milestones");
        }
        using (var reopened = new LocalProfile(path))
            Check(reopened.ClassicLadder.StarIndex > 0 && reopened.ClassicRankedHistory.Count == 2
                && reopened.Ladder.LegendReached && reopened.WildLadder.LegendReached
                && Read(path).MilestoneCatchUp.TierRewards.Count == MilestoneCatalog.V1.Milestones.Count,
                "relogin after the post-cash-in Classic win replays the full seed/reset/receipt chain");
    }

    private static void CreationSeedsEveryLadder(string root)
    {
        Directory.CreateDirectory(root);
        string legacy = Path.Combine(root, "profile.xml");
        var formats = ExpectedFormats();
        var slot = ProfileCatalog.Create(legacy, "Legend all ladders", new ProfileOptions { StartLegendOne = true, AllCards = true });
        string path = ProfileCatalog.ProfilePathForId(legacy, slot.Id);
        var options = ProfileCatalog.OptionsForProfile(legacy, path);
        Check(options.StartLegendOne && options.LegendRating == 1900, "creation freezes the Legend #1 hidden rating in the options sidecar");
        var created = Read(path);
        var allMilestones = MilestoneCatalog.V1.Milestones.Select(row => row.Id).ToArray();
        var linked = new[] { "welcome-to-legend", "among-the-hundred", "there-can-be-only-one" };
        Check(created.LadderRuleVersion == 0 && created.LadderState.StarIndex == LadderRules.LegendIndex
            && created.LadderState.BestStarIndex == LadderRules.LegendIndex && created.LadderState.LegendReached,
            "Standard keeps the V10 rule-0 reservation at Legend #1");
        Check(created.LegendSeeds.Count == formats.Length && formats.All(format => created.LegendSeeds.Count(seed => seed.Format == format) == 1),
            "one seed per supported ranked format: " + string.Join("/", formats));
        Check(created.MilestoneCatchUp?.Id == LocalProfile.CreationReceiptId && created.MilestoneCatchUp.Acknowledged
            && created.MilestoneCatchUp.TierRewards.Select(row => row.MilestoneId).SequenceEqual(allMilestones)
            && created.LadderState.FloorsRewarded.SequenceEqual(allMilestones)
            && created.Trophies.Select(row => row.Id).OrderBy(id => id, StringComparer.Ordinal).SequenceEqual(new[] { "trophy:legend", "trophy:legend-1" })
            && created.LegendDeck?.Legacy == true,
            "Standard creation pays its milestones, trophies and Legend deck once");
        Check(created.Achievements.Unlocks.Where(row => row.Provenance == "Creation").Select(row => row.Id).OrderBy(id => id, StringComparer.Ordinal)
            .SequenceEqual(linked.OrderBy(id => id, StringComparer.Ordinal)), "Standard creation grants its linked Legend achievements");
        int sideGold = 0, sidePacks = 0;
        foreach (string format in formats)
        {
            var seed = created.LegendSeeds.Single(row => row.Format == format);
            Check(seed.Rating == 1900 && seed.MatchCount == 0 && seed.CashInsBefore == 0
                && DateTime.TryParse(seed.Utc, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind, out _), "seed keeps the hidden #1 rating: " + format);
            if (format == LocalProfile.StandardFormat) continue;
            bool wild = format == LocalProfile.WildFormat;
            var state = wild ? created.WildLadderState : created.ClassicLadderState;
            int version = wild ? created.WildLadderRuleVersion : created.ClassicLadderRuleVersion;
            var expectedMilestones = SideMilestones(format);
            Check(version == LadderRules.RuleVersion && state != null && state.StarIndex == LadderRules.LegendIndex
                && state.BestStarIndex == LadderRules.LegendIndex && state.Multiplier == 1 && state.StreakWins == 0
                && state.PlacementGames == LadderRules.PlacementLength && state.HiddenRating == 1900 && state.LegendReached,
                format + " has a real persisted Legend #1 ladder state at rule version 2");
            Check(state.FloorsRewarded.SequenceEqual(expectedMilestones) && seed.Milestones.SequenceEqual(expectedMilestones),
                format + " pays and records every floor and Legend milestone once");
            Check((wild ? created.WildLegendDeck : created.ClassicLegendDeck)?.Legacy == true, format + " creation Legend deck is a Legacy claim");
            sideGold += expectedMilestones.Length * 50;
            sidePacks += expectedMilestones.Length;
        }
        Check(created.GoldBalance == LocalWelcomeGift.Gold + sideGold, "creation wallet includes side-ladder Legend #1 milestone gold once");
        int standardMilestonePacks = created.MilestoneCatchUp.TierRewards.SelectMany(row => row.Grants)
            .Where(grant => grant.Kind == LocalTierGrantKind.Pack).Sum(grant => grant.Count);
        Check(created.UnopenedPacks.Single(row => row.PackType == FairPackRules.Standard).Count == LocalWelcomeGift.Packs + standardMilestonePacks,
            "Standard pack inventory keeps welcome plus Standard milestone packs");
        if (formats.Contains(LocalProfile.WildFormat))
            Check(created.UnopenedPacks.Single(row => row.PackType == FairPackRules.Wild).Count == SideMilestones(LocalProfile.WildFormat).Length,
                "Wild pack inventory has each Wild floor/Legend pack once");
        if (formats.Contains(LocalProfile.ClassicFormat))
            Check(created.UnopenedPacks.Single(row => row.PackType == FairPackRules.Classic).Count == SideMilestones(LocalProfile.ClassicFormat).Length,
                "Classic pack inventory has each Classic floor/Legend pack once");
        Check(LocalShop.LadderExclusiveCardBacks.Values.All(created.OwnedCardBacks.Contains), "creation owns every ladder-exclusive card back");

        using (var profile = new LocalProfile(path))
        {
            Check(profile.Ladder.StarIndex == LadderRules.LegendIndex && profile.Ladder.Rating == 1900 && profile.Ladder.LegendReached
                && profile.Stars == LadderRules.LegendIndex && profile.Rank == "Legend" && profile.LadderStars() == LadderRules.LegendIndex
                && profile.LadderRank() == "Legend", "open save shows Standard Legend #1 from the seed");
            Check(profile.CurrentLegendNumber(LocalProfile.StandardFormat) == 1, "Standard current Legend number is #1 at the seed");
            foreach (string format in formats)
            {
                Check(profile.LadderStars(format) == LadderRules.LegendIndex && profile.LadderRank(format) == "Legend"
                    && profile.LadderSeason(format) == 1 && profile.CurrentLegendNumber(format) == 1,
                    "open save shows real Legend #1 rank/season/Legend number for " + format);
                Check(profile.ArrivedByWin(format) == false, "seeded rank did not arrive by a win: " + format);
            }
            Check(profile.PendingMilestoneCatchUp == null, "creation receipts stay acknowledged");
        }
        byte[] createdBytes = File.ReadAllBytes(path);
        using (var profile = new LocalProfile(path)) { }
        Check(File.ReadAllBytes(path).SequenceEqual(createdBytes), "relogin of a seeded creation changes no bytes");

        int history;
        using (var profile = new LocalProfile(path))
        {
            var standard = profile.Begin("mage", "warrior", 17);
            var loss = profile.Settle(standard.Id, "Lost", 8, false, new LocalRewardFacts(), 1800);
            profile.AcknowledgeRewardPresentation(standard.Id);
            Check(loss.Ladder != null && loss.Ladder.StarsBefore == LadderRules.LegendIndex && loss.Ladder.StarsAfter == LadderRules.LegendIndex
                && loss.Ladder.RatingBefore == 1900 && loss.Ladder.RatingAfter < 1900 && loss.TierRewards.Count == 0
                && loss.AchievementGrants.Count == 0 && profile.Ladder.LegendReached,
                "first Standard loss settles from the seeded Legend #1 rating and pays nothing again");
            if (LocalDecks.WildEnabled && formats.Contains(LocalProfile.WildFormat))
            {
                var pairs = MechMagePairs.SelectMany(id => new[] { id, id }).ToArray();
                var draft = profile.CreateDraft("Mech Mage", "HERO_08", LocalProfile.WildFormat);
                profile.SaveDraft(draft.Id, "Mech Mage", "HERO_08", pairs, draft.SortOrder, format: LocalProfile.WildFormat);
                Check(profile.IsDeckComplete(draft.Id), "Wild deck for the first settlement is complete");
                var match = profile.Begin("custom:" + draft.Id, "priest", 18, null, null, null, CasualRules.WildRanked);
                var result = profile.Settle(match.Id, "Lost", 8, false, new LocalRewardFacts(), 1800);
                profile.AcknowledgeRewardPresentation(match.Id);
                Check(result.Ladder.StarsBefore == LadderRules.LegendIndex && result.Ladder.StarsAfter == LadderRules.LegendIndex
                    && result.Ladder.RatingBefore == 1900 && result.Ladder.RatingAfter < 1900 && result.TierRewards.Count == 0
                    && profile.WildLadder.LegendReached && profile.WildLadder.Rating == result.Ladder.RatingAfter
                    && profile.WildRankedHistory.Count == 1,
                    "first Wild loss settles from the seeded Legend #1 rating and pays nothing again");
            }
            if (formats.Contains(LocalProfile.ClassicFormat))
            {
                var starter = LocalDecks.ClassicStarters[0];
                var match = profile.Begin(starter.Id, starter.Id, 19, null, null, null, CasualRules.ClassicRanked);
                var result = profile.Settle(match.Id, "Lost", 8, false, new LocalRewardFacts(), 1800);
                profile.AcknowledgeRewardPresentation(match.Id);
                Check(result.Ladder.StarsBefore == LadderRules.LegendIndex && result.Ladder.StarsAfter == LadderRules.LegendIndex
                    && result.Ladder.RatingBefore == 1900 && result.Ladder.RatingAfter < 1900 && result.TierRewards.Count == 0
                    && profile.ClassicLadder.LegendReached && profile.ClassicLadder.Rating == result.Ladder.RatingAfter
                    && profile.ClassicRankedHistory.Count == 1,
                    "first Classic loss settles from the seeded Legend #1 rating and pays nothing again");
            }
            history = profile.History.Count;
        }
        byte[] settledBytes = File.ReadAllBytes(path);
        using (var reopened = new LocalProfile(path))
        {
            Check(reopened.History.Count == history && reopened.Ladder.LegendReached && reopened.Ladder.StarIndex == LadderRules.LegendIndex
                && reopened.Ladder.Rating < 1900, "relogin replays the Standard seeded receipt");
            if (formats.Contains(LocalProfile.WildFormat))
                Check(reopened.WildLadder.LegendReached && reopened.WildLadder.StarIndex == LadderRules.LegendIndex
                    && reopened.WildLadder.Rating < 1900 && reopened.WildRankedHistory.Count == 1, "relogin replays the Wild seeded receipt");
            if (formats.Contains(LocalProfile.ClassicFormat))
                Check(reopened.ClassicLadder.LegendReached && reopened.ClassicLadder.StarIndex == LadderRules.LegendIndex
                    && reopened.ClassicLadder.Rating < 1900 && reopened.ClassicRankedHistory.Count == 1, "relogin replays the Classic seeded receipt");
            var saved = Read(path);
            Check(saved.MilestoneCatchUp.TierRewards.Count == allMilestones.Length && saved.MilestoneCatchUp.TierRewards.Select(row => row.MilestoneId).SequenceEqual(allMilestones)
                && saved.Achievements.Unlocks.Count(row => row.Provenance == "Creation") == linked.Length
                && saved.Trophies.Count == 2, "first seeded settlements paid no milestone or achievement reward again");
        }
        Check(File.ReadAllBytes(path).SequenceEqual(settledBytes), "relogin after first seeded settlements changes no bytes");
    }

    private static void ExistingSaveLiveEdit(string root)
    {
        Directory.CreateDirectory(root);
        string legacy = Path.Combine(root, "profile.xml");
        var formats = ExpectedFormats();
        var slot = ProfileCatalog.Create(legacy, "Existing", new ProfileOptions());
        string path = ProfileCatalog.ProfilePathForId(legacy, slot.Id);
        string optionsPath = Path.Combine(Path.GetDirectoryName(path)!, "profile-options.xml");
        byte[] creationBytes = File.ReadAllBytes(optionsPath);
        int beforeHistory, beforeStandardCount, beforeClassicCount;
        string[] beforeDeckCards; string beforeDeckName;
        using (var profile = new LocalProfile(path))
        {
            var standard = profile.Begin("mage", "warrior", 31);
            var won = profile.Settle(standard.Id, "Won", 10, false, new LocalRewardFacts(), 1800);
            profile.AcknowledgeRewardPresentation(standard.Id);
            Check(won.Ladder != null && profile.Ladder.StarIndex > 0 && !profile.Ladder.LegendReached, "ordinary save climbs Standard before the edit");
            if (formats.Contains(LocalProfile.ClassicFormat))
            {
                var starter = LocalDecks.ClassicStarters[0];
                var match = profile.Begin(starter.Id, starter.Id, 32, null, null, null, CasualRules.ClassicRanked);
                var result = profile.Settle(match.Id, "Won", 10, false, new LocalRewardFacts(), 1800);
                profile.AcknowledgeRewardPresentation(match.Id);
                Check(result.Ladder != null && profile.ClassicLadder.StarIndex > 0 && !profile.ClassicLadder.LegendReached,
                    "ordinary save climbs Classic before the edit");
            }
            profile.SaveDeck("Keep me", "HERO_08", LocalDecks.Get("mage").CardIds);
            beforeDeckName = profile.CustomDecks.Single().Name;
            beforeDeckCards = profile.CustomDecks.Single().Cards.ToArray();
            beforeHistory = profile.History.Count;
            beforeStandardCount = profile.RankedHistory.Count;
            beforeClassicCount = profile.ClassicRankedHistory.Count;
        }
        var before = Read(path);
        Check((before.PlayOptions == null || !before.PlayOptions.StartLegendOne) && before.LegendSeeds.Count == 0, "ordinary save starts with no Legend seed");
        int savedGold; int[] savedPackCounts; string[] packTypes;
        using (var profile = new LocalProfile(path))
        {
            savedGold = profile.StoredGoldBalance;
            packTypes = profile.PackInventory.Select(pack => pack.PackType).ToArray();
            savedPackCounts = profile.PackInventory.Select(pack => pack.Count).ToArray();
            var state = profile.PlaySettings;
            Check(!state.StartLegendOne && state.LegendRating == 0, "live settings start without Legend #1");
            ProfileCatalog.SetLegendOne(state, true);
            Check(state.StartLegendOne && state.LegendRating == 1900, "the Legend #1 toggle fills in the current top rating");
            profile.ChangePlaySettings(state);
            var now = profile.PlaySettings;
            Check(now.StartLegendOne && now.LegendRating == 1900, "live Play settings keep StartLegendOne/LegendRating");
            Check(profile.Ladder.StarIndex == LadderRules.LegendIndex && profile.Ladder.BestStarIndex == LadderRules.LegendIndex
                && profile.Ladder.Rating == 1900 && profile.Ladder.LegendReached && profile.Stars == LadderRules.LegendIndex,
                "enabling Legend #1 on an existing save sets Standard to Legend #1");
            foreach (string format in formats)
            {
                Check(profile.LadderStars(format) == LadderRules.LegendIndex && profile.LadderRank(format) == "Legend"
                    && profile.CurrentLegendNumber(format) == 1, "enabled save shows Legend #1 in " + format);
            }
            Check(profile.History.Count == beforeHistory && profile.History[0].Id == before.Matches[0].Id && profile.History[0].Result == "Won"
                && profile.RankedHistory.Count == beforeStandardCount && profile.ClassicRankedHistory.Count == beforeClassicCount,
                "enabling Legend #1 preserves match history and per-format counts");
            Check(profile.CustomDecks.Count == 1 && profile.CustomDecks.Single().Name == beforeDeckName
                && profile.CustomDecks.Single().Cards.SequenceEqual(beforeDeckCards), "enabling Legend #1 preserves saved decks");
            var saved = Read(path);
            Check(saved.LegendSeeds.Count == formats.Length, "enabling Legend #1 records one seed per supported format");
            foreach (string format in formats)
            {
                var seed = saved.LegendSeeds.Single(row => row.Format == format);
                int count = LocalProfile.RankedMatches(saved, format).Count;
                Check(seed.Rating == 1900 && seed.MatchCount == count && seed.CashInsBefore == 0, "seed starts at the current ranked boundary: " + format);
            }
            var wild = saved.LegendSeeds.SingleOrDefault(row => row.Format == LocalProfile.WildFormat);
            var classic = saved.LegendSeeds.SingleOrDefault(row => row.Format == LocalProfile.ClassicFormat);
            if (wild != null) Check(wild.Milestones.SequenceEqual(SideMilestones(LocalProfile.WildFormat)), "existing save pays each Wild floor/Legend milestone once");
            if (classic != null) Check(classic.Milestones.SequenceEqual(SideMilestones(LocalProfile.ClassicFormat)), "existing save pays each Classic floor/Legend milestone once");
            int sidePaid = (wild?.Milestones.Count ?? 0) + (classic?.Milestones.Count ?? 0);
            Check(saved.GoldBalance == savedGold + sidePaid * 50, "existing save pays side milestone gold exactly once");
            var allMilestones = MilestoneCatalog.V1.Milestones.Select(row => row.Id).ToArray();
            Check(saved.MilestoneCatchUp?.Id == LocalProfile.CreationReceiptId && saved.MilestoneCatchUp.Acknowledged
                && saved.MilestoneCatchUp.TierRewards.Select(row => row.MilestoneId).SequenceEqual(allMilestones)
                && saved.LadderState.FloorsRewarded.SequenceEqual(allMilestones)
                && saved.LegendDeck?.Legacy == true && saved.Trophies.Count == 2,
                "existing save receives unpaid creation-style Standard milestones and Legend receipt once");
            var linked = new[] { "welcome-to-legend", "among-the-hundred", "there-can-be-only-one" };
            Check(linked.All(id => saved.Achievements.Unlocks.Any(row => row.Id == id && row.Provenance == "Creation" && row.MatchId == null)),
                "existing save gains the linked Legend achievements");
            Check(new[] { LocalProfile.StandardFormat, LocalProfile.WildFormat, LocalProfile.ClassicFormat }
                .Where(formats.Contains).All(format => saved.LegendSeeds.Any(seed => seed.Format == format)), "all supported ladders seeded");
            if (formats.Contains(LocalProfile.WildFormat))
                Check(saved.WildLadderRuleVersion == LadderRules.RuleVersion && saved.WildLadderState.LegendReached
                    && saved.WildLadderState.StarIndex == LadderRules.LegendIndex && saved.WildLadderState.HiddenRating == 1900
                    && saved.WildLegendDeck?.Legacy == true, "Wild ladder state is a real Legend #1 seed");
            if (formats.Contains(LocalProfile.ClassicFormat))
                Check(saved.ClassicLadderRuleVersion == LadderRules.RuleVersion && saved.ClassicLadderState.LegendReached
                    && saved.ClassicLadderState.StarIndex == LadderRules.LegendIndex && saved.ClassicLadderState.HiddenRating == 1900
                    && saved.ClassicLegendDeck?.Legacy == true, "Classic ladder state is a real Legend #1 seed");
            // Save these for the relogin comparison.
            savedGold = saved.GoldBalance;
            savedPackCounts = saved.UnopenedPacks.Select(pack => pack.Count).ToArray();
            packTypes = saved.UnopenedPacks.Select(pack => pack.PackType).ToArray();
        }
        Check(File.ReadAllBytes(optionsPath).SequenceEqual(creationBytes), "live Play settings never rewrite the creation options sidecar");
        byte[] afterEnable = File.ReadAllBytes(path);
        using (var reopened = new LocalProfile(path))
        {
            Check(reopened.PlaySettings.StartLegendOne && reopened.PlaySettings.LegendRating == 1900, "live Legend settings persist across reopen");
            Check(reopened.Ladder.LegendReached && reopened.Ladder.StarIndex == LadderRules.LegendIndex && reopened.Ladder.Rating == 1900
                && formats.Where(format => format != LocalProfile.StandardFormat).All(format => reopened.CurrentLegendNumber(format) == 1
                    && reopened.LadderStars(format) == LadderRules.LegendIndex && reopened.LadderRank(format) == "Legend"),
                "relogin keeps every supported ladder at Legend #1");
            Check(reopened.History.Count == beforeHistory && reopened.CustomDecks.Single().Name == beforeDeckName
                && reopened.CustomDecks.Single().Cards.SequenceEqual(beforeDeckCards), "relogin keeps history and decks after the edit");
            Check(reopened.StoredGoldBalance == savedGold && reopened.PackInventory.Select(pack => pack.Count).SequenceEqual(savedPackCounts)
                && reopened.PackInventory.Select(pack => pack.PackType).SequenceEqual(packTypes), "relogin changes no reward inventory");
            Check(formats.All(format => reopened.CurrentLegendNumber(format) == 1), "relogin keeps Legend number #1 on every supported ladder");
        }
        Check(File.ReadAllBytes(path).SequenceEqual(afterEnable), "relogin of the live-edited save changes no bytes");

        // First settlement after the live edit starts from the seeded rating and pays no milestone twice.
        using (var profile = new LocalProfile(path))
        {
            var match = profile.Begin("mage", "warrior", 33);
            var loss = profile.Settle(match.Id, "Lost", 8, false, new LocalRewardFacts(), 1800);
            profile.AcknowledgeRewardPresentation(match.Id);
            Check(loss.Ladder.StarsBefore == LadderRules.LegendIndex && loss.Ladder.StarsAfter == LadderRules.LegendIndex
                && loss.Ladder.RatingBefore == 1900 && loss.Ladder.RatingAfter < 1900 && loss.TierRewards.Count == 0
                && loss.AchievementGrants.Count == 0 && profile.History.Count == beforeHistory + 1, "first settlement after live edit uses the seed and pays once");
        }
        byte[] settledBytes = File.ReadAllBytes(path);
        using (var reopened = new LocalProfile(path))
        {
            Check(reopened.History.Count == beforeHistory + 1 && reopened.Ladder.LegendReached && reopened.Ladder.Rating < 1900
                && reopened.StoredGoldBalance == savedGold, "relogin after the first seeded settlement replays cleanly");
            Check(reopened.PlaySettings.StartLegendOne && reopened.PlaySettings.LegendRating == 1900, "live Legend settings survive the first settlement");
        }
        Check(File.ReadAllBytes(path).SequenceEqual(settledBytes), "relogin after the first live-seeded settlement changes no bytes");

        // Turning the flag off only removes the cheat flag: the seeded rank, progress, milestones and decks stay.
        int goldBeforeOff = Read(path).GoldBalance;
        using (var profile = new LocalProfile(path))
        {
            double standardRating = profile.Ladder.Rating, wildRating = profile.WildLadder.Rating, classicRating = profile.ClassicLadder.Rating;
            int standardStars = profile.Ladder.StarIndex, wildStars = profile.WildLadder.StarIndex, classicStars = profile.ClassicLadder.StarIndex;
            int standardMatches = profile.RankedHistory.Count, wildMatches = profile.WildRankedHistory.Count, classicMatches = profile.ClassicRankedHistory.Count;
            var state = profile.PlaySettings;
            ProfileCatalog.SetLegendOne(state, false);
            Check(!state.StartLegendOne && state.LegendRating == 0, "turning Legend #1 off clears its hidden rating");
            profile.ChangePlaySettings(state);
            Check(!profile.PlaySettings.StartLegendOne && profile.PlaySettings.LegendRating == 0, "live settings persist the disabled flag");
            Check(profile.Ladder.Rating == standardRating && profile.Ladder.StarIndex == standardStars && profile.Ladder.LegendReached
                && (!formats.Contains(LocalProfile.WildFormat) || profile.WildLadder.Rating == wildRating && profile.WildLadder.StarIndex == wildStars && profile.WildLadder.LegendReached)
                && (!formats.Contains(LocalProfile.ClassicFormat) || profile.ClassicLadder.Rating == classicRating && profile.ClassicLadder.StarIndex == classicStars && profile.ClassicLadder.LegendReached),
                "turning Legend #1 off keeps every ladder at its current seeded position");
            Check(profile.RankedHistory.Count == standardMatches && profile.WildRankedHistory.Count == wildMatches
                && profile.ClassicRankedHistory.Count == classicMatches && profile.CustomDecks.Count == 1, "turning Legend #1 off keeps history and decks");
        }
        var off = Read(path);
        Check(off.GoldBalance == goldBeforeOff && off.LegendSeeds.Count == formats.Length
            && off.MilestoneCatchUp.TierRewards.Count == MilestoneCatalog.V1.Milestones.Count && off.LadderRuleVersion == LadderRules.RuleVersion
            && (!formats.Contains(LocalProfile.WildFormat) || off.WildLadderState.LegendReached)
            && (!formats.Contains(LocalProfile.ClassicFormat) || off.ClassicLadderState.LegendReached),
            "turning Legend #1 off erases no ladder state, seed, milestone or reward");
        byte[] offBytes = File.ReadAllBytes(path);
        using (var reopened = new LocalProfile(path))
            Check(!reopened.PlaySettings.StartLegendOne && reopened.Ladder.LegendReached
                && formats.Where(format => format != LocalProfile.StandardFormat).All(format => reopened.LadderStars(format) == LadderRules.LegendIndex),
                "relogin with Legend #1 off keeps the seeded rank");
        Check(File.ReadAllBytes(path).SequenceEqual(offBytes), "relogin after turning Legend #1 off changes no bytes");

        // Turning it back on after more play resets every supported ladder to Legend #1 again, but pays nothing twice.
        var beforeOn = Read(path);
        int goldBeforeOn = beforeOn.GoldBalance;
        int packsBeforeOn = beforeOn.UnopenedPacks.Sum(pack => pack.Count);
        int achievementsBeforeOn = beforeOn.Achievements.Unlocks.Count;
        int receiptsBeforeOn = beforeOn.MilestoneCatchUp.TierRewards.Count;
        int trophiesBeforeOn = beforeOn.Trophies.Count;
        int milestonesBeforeOn = beforeOn.LadderState.FloorsRewarded.Count;
        using (var profile = new LocalProfile(path))
        {
            int standardMatches = profile.RankedHistory.Count, wildMatches = profile.WildRankedHistory.Count, classicMatches = profile.ClassicRankedHistory.Count;
            var state = profile.PlaySettings;
            ProfileCatalog.SetLegendOne(state, true);
            Check(state.LegendRating == 1900, "re-enabling Legend #1 refreshes the top rating");
            profile.ChangePlaySettings(state);
            Check(profile.Ladder.LegendReached && profile.Ladder.StarIndex == LadderRules.LegendIndex && profile.Ladder.Rating == 1900
                && formats.Where(format => format != LocalProfile.StandardFormat).All(format => profile.LadderStars(format) == LadderRules.LegendIndex
                    && profile.LadderRank(format) == "Legend" && (format == LocalProfile.WildFormat ? profile.WildLadder.Rating : profile.ClassicLadder.Rating) == 1900),
                "re-enabling Legend #1 returns every supported ladder to Legend #1");
            Check(profile.RankedHistory.Count == standardMatches && profile.WildRankedHistory.Count == wildMatches
                && profile.ClassicRankedHistory.Count == classicMatches, "re-enabling Legend #1 keeps all match history");
            var saved = Read(path);
            Check(saved.GoldBalance == goldBeforeOn && saved.UnopenedPacks.Sum(pack => pack.Count) == packsBeforeOn
                && saved.Achievements.Unlocks.Count == achievementsBeforeOn
                && saved.MilestoneCatchUp.TierRewards.Count == receiptsBeforeOn && saved.Trophies.Count == trophiesBeforeOn
                && saved.LadderState.FloorsRewarded.Count == milestonesBeforeOn
                && saved.MilestoneCatchUp.TierRewards.Select(row => row.MilestoneId).Distinct().Count() == receiptsBeforeOn,
                "re-enabling Legend #1 pays no milestone, achievement or reward twice");
            foreach (string format in formats)
            {
                var seeds = saved.LegendSeeds.Where(seed => seed.Format == format).ToArray();
                Check(seeds.Length >= 1 && seeds[^1].MatchCount == LocalProfile.RankedMatches(saved, format).Count && seeds[^1].Rating == 1900,
                    "re-enabling records a later seed boundary for " + format);
            }
        }
        byte[] onAgainBytes = File.ReadAllBytes(path);
        using (var reopened = new LocalProfile(path))
        {
            Check(reopened.History.Count == beforeHistory + 1 && reopened.Ladder.LegendReached && reopened.Ladder.Rating == 1900
                && formats.Where(format => format != LocalProfile.StandardFormat).All(format => reopened.LadderStars(format) == LadderRules.LegendIndex),
                "relogin replays multiple seeds in order");
            Check(reopened.StoredGoldBalance == goldBeforeOn && reopened.Achievements.Unlocks.Count == achievementsBeforeOn
                && reopened.PendingMilestoneCatchUp == null, "reopened multi-seed save keeps its single reward history");
        }
        Check(File.ReadAllBytes(path).SequenceEqual(onAgainBytes), "relogin after re-enabling Legend #1 changes no bytes");

        // A second settlement after re-enabling starts from the new seed at the later match boundary.
        using (var profile = new LocalProfile(path))
        {
            var match = profile.Begin("mage", "warrior", 34);
            var loss = profile.Settle(match.Id, "Lost", 8, false, new LocalRewardFacts(), 1800);
            profile.AcknowledgeRewardPresentation(match.Id);
            Check(loss.Ladder.StarsBefore == LadderRules.LegendIndex && loss.Ladder.RatingBefore == 1900 && loss.TierRewards.Count == 0,
                "a later seed replays from its own boundary after relogin");
        }
        using (var reopened = new LocalProfile(path))
            Check(reopened.History.Count == beforeHistory + 2 && reopened.Ladder.LegendReached && reopened.Ladder.Rating < 1900
                && formats.Where(format => format != LocalProfile.StandardFormat).All(format => (format == LocalProfile.WildFormat ? reopened.WildLadder.Rating : reopened.ClassicLadder.Rating) == 1900),
                "relogin after the second seeded settlement replays both seeds");
    }

    private static void ProgressionEdits(string root)
    {
        Directory.CreateDirectory(root);
        string legacy = Path.Combine(root, "profile.xml");
        var slot = ProfileCatalog.Create(legacy, "Progression", new ProfileOptions {
            GrindTier = GrindTiers.Default.Id, NpcDifficulty = NpcDifficultyIds.Medium
        });
        string path = ProfileCatalog.ProfilePathForId(legacy, slot.Id);
        string original = Path.Combine(Path.GetDirectoryName(path), "profile-options.xml");
        var creation = File.ReadAllBytes(original);
        using (var profile = new LocalProfile(path))
        {
            profile.SaveDeck("My finishes", "HERO_08", LocalDecks.Get("mage").CardIds);
            var before = profile.CustomDecks.Single().CardEntries.Select(c => (c.Id, c.Premium)).ToArray();
            Check(before.Length > 0 && before.Any(c => c.Premium == 0), "existing ordinary prints before F7");
            var changes = profile.PlaySettings;
            changes.AllCosmetics = changes.PreferGoldenDecks = true;
            var unchanged = File.ReadAllBytes(path);
            foreach (var (pace, difficulty) in new[] {
                (GrindTiers.Retail.Id, NpcDifficultyIds.Extreme), ("unknown", NpcDifficultyIds.Easy) })
            {
                bool refused = false;
                try { profile.ChangePlaySettings(changes, gold: 37, pace: pace, difficulty: difficulty); }
                catch (ArgumentOutOfRangeException) { refused = true; }
                Check(refused && File.ReadAllBytes(path).SequenceEqual(unchanged) && !profile.PlaySettings.PreferGoldenDecks,
                    "invalid pace or locked difficulty cannot apply any part of an edit");
            }
            profile.ChangePlaySettings(changes, gold: 37, pace: GrindTiers.Retail.Id, difficulty: NpcDifficultyIds.Easy);
            Check(profile.Gold == 37 && profile.GrindTier.Id == GrindTiers.Retail.Id && profile.NpcDifficulty == NpcDifficultyIds.Easy,
                "F7 commits live pace, difficulty and balance together");
            Check(profile.PlaySettings.PreferGoldenDecks &&
                before.SequenceEqual(profile.CustomDecks.Single().CardEntries.Select(c => (c.Id, c.Premium))),
                "new deck preference keeps every existing printing and finish");
            profile.ChangePlaySettings(profile.PlaySettings, dust: 27);
        }
        using (var profile = new LocalProfile(path))
        {
            Check(profile.GrindTier.Id == GrindTiers.Retail.Id && profile.NpcDifficulty == NpcDifficultyIds.Easy &&
                profile.Gold == 37 && profile.DustBalance == 27 && creation.SequenceEqual(File.ReadAllBytes(original)),
                "an unrelated edit and restart preserve the live options and original creation receipt");
            profile.ArmNpcDifficulty(profile.NpcDifficulty);
            var play = profile.Begin("player-core-mage", "npc-core-priest", 47, "npc.b", "npc-core-priest", 980);
            Check(play.GrindTier == GrindTiers.Retail.Id && play.NpcDifficulty == NpcDifficultyIds.Easy,
                "next offline match uses the selected pace and difficulty");
            bool busy = false;
            try { profile.ChangePlaySettings(profile.PlaySettings, gold: 400, pace: GrindTiers.Default.Id); }
            catch (InvalidOperationException) { busy = true; }
            Check(busy && profile.GrindTier.Id == GrindTiers.Retail.Id && profile.Gold == 37,
                "active matches cannot be partially edited from F7");
        }
    }

    private static void NumericEdits(string root)
    {
        Directory.CreateDirectory(root);
        string legacy = Path.Combine(root, "profile.xml");
        var slot = ProfileCatalog.Create(legacy, "Numeric", new ProfileOptions { InfiniteGold = true, InfiniteDust = true });
        string path = ProfileCatalog.ProfilePathForId(legacy, slot.Id);
        var originalSlots = ProfileCatalog.List(legacy).Select(s => s.Id).ToArray();
        var savedLookup = LocalProfile.NpcRatingAtPlace;
        try
        {
            LocalProfile.NpcRatingAtPlace = (place, count) => place == 7 ? 1763.5 + count : (double?)null;
            using (var profile = new LocalProfile(path))
            {
                profile.ChangePlaySettings(profile.PlaySettings, gold: 0, legendPlace: 7);
                Check(profile.Gold == 0 && !profile.InfiniteGold && profile.InfiniteDust, "independent finite gold edit");
                Check(ExpectedFormats().All(f => profile.CurrentLegendNumber(f) == 7), "manual position across every offline format");
                profile.ChangePlaySettings(profile.PlaySettings, dust: 14500);
                Check(ExpectedFormats().All(f => profile.CurrentLegendNumber(f) == 7), "unrelated save edit keeps each position");
                Check(profile.StoredDustBalance == 14500 && !profile.InfiniteDust && profile.Gold == 0,
                    "dust edit preserves the other balance and never pays a seed twice");
                var play = profile.Begin("mage", "warrior", 112);
                var receipt = profile.Settle(play.Id, "Lost", 8, false, new LocalRewardFacts(), 1800);
                profile.AcknowledgeRewardPresentation(play.Id);
                Check(receipt.Ladder.LegendNumberBefore == 7 && receipt.Ladder.LegendNumberAfter == 2,
                    $"selected place applies once, then settlement takes over: {receipt.Ladder.LegendNumberBefore} -> {receipt.Ladder.LegendNumberAfter}, rating {receipt.Ladder.RatingBefore} -> {receipt.Ladder.RatingAfter}");
                profile.ChangePlaySettings(profile.PlaySettings, 876, 5000, 1);
                Check(profile.History.Count == 1 && profile.CurrentLegendNumber(LocalProfile.StandardFormat) == 1 &&
                    profile.WildLegendNumber == 1 && profile.Gold == 876 && profile.DustBalance == 5000,
                    "a fresh placement supersedes the last receipt without rewriting history");
                var before = File.ReadAllBytes(path);
                bool refused = false;
                try { profile.ChangePlaySettings(profile.PlaySettings, 0, 0, 999); }
                catch (ArgumentOutOfRangeException) { refused = true; }
                Check(refused && File.ReadAllBytes(path).SequenceEqual(before) && profile.Gold == 876 && profile.DustBalance == 5000,
                    "no partial change on an unsupported rank");
            }
            using (var reopened = new LocalProfile(path))
            {
                Check(reopened.History.Count == 1 && reopened.Gold == 876 && reopened.DustBalance == 5000 &&
                    ExpectedFormats().All(f => reopened.CurrentLegendNumber(f) == 1), "numeric edit survives reopening");
                var play = reopened.Begin("mage", "warrior", 113);
                var receipt = reopened.Settle(play.Id, "Lost", 8, false, new LocalRewardFacts(), 1800);
                reopened.AcknowledgeRewardPresentation(play.Id);
                Check(receipt.Ladder.LegendNumberBefore == 1 && receipt.TierRewards.Count == 0,
                    "next game starts at the new seed and grants no duplicate reward");
            }
            var stable = File.ReadAllBytes(path);
            using (var profile = new LocalProfile(path, phase => { if (phase == "write") throw new IOException("test"); }))
            {
                bool failed = false;
                try { profile.ChangePlaySettings(profile.PlaySettings, 20, 99, 7); }
                catch (IOException) { failed = true; }
                Check(failed && File.ReadAllBytes(path).SequenceEqual(stable),
                    "a failed balance and rank write preserves the entire previous file");
            }
            Check(originalSlots.SequenceEqual(ProfileCatalog.List(legacy).Select(s => s.Id)), "no new slot created for edits");
            Console.WriteLine("PASS current-save numeric edits, independent finite balances, placed rank after a loss, replay and atomic rollback");
        }
        finally { LocalProfile.NpcRatingAtPlace = savedLookup; }
    }

    private static void LegendRatingAndRollback(string root)
    {
        Directory.CreateDirectory(root);
        string legacy = Path.Combine(root, "profile.xml");
        var slot = ProfileCatalog.Create(legacy, "Rollback", new ProfileOptions());
        string path = ProfileCatalog.ProfilePathForId(legacy, slot.Id);
        using (var profile = new LocalProfile(path))
        {
            var standard = profile.Begin("mage", "warrior", 41);
            profile.Settle(standard.Id, "Won", 10, false, new LocalRewardFacts(), 1800);
            profile.AcknowledgeRewardPresentation(standard.Id);
        }
        byte[] before = File.ReadAllBytes(path);
        using (var profile = new LocalProfile(path, phase => { if (phase == "write") throw new IOException("intentional"); }))
        {
            var state = profile.PlaySettings;
            ProfileCatalog.SetLegendOne(state, true);
            bool failed = false;
            try { profile.ChangePlaySettings(state); } catch (IOException) { failed = true; }
            Check(failed && !profile.PlaySettings.StartLegendOne && profile.PlaySettings.LegendRating == 0
                && File.ReadAllBytes(path).SequenceEqual(before), "failed write rolls back the live Legend #1 seed and options");
        }
        Check(Read(path).LegendSeeds.Count == 0 && Read(path).MilestoneCatchUp == null, "failed write stored no seed or milestone receipt");
        using (var reopened = new LocalProfile(path))
            Check(!reopened.PlaySettings.StartLegendOne && !reopened.Ladder.LegendReached && reopened.Ladder.StarIndex < LadderRules.LegendIndex,
                "reopen after the failed write shows the original ladder");

        // LegendRating is live: a custom hidden rating is adopted, persisted and used by the seed on an existing save.
        int goldBefore = Read(path).GoldBalance;
        using (var profile = new LocalProfile(path))
        {
            var state = profile.PlaySettings;
            Check(!state.StartLegendOne && state.LegendRating == 0, "rating starts cleared while Legend #1 is off");
            state.StartLegendOne = true;
            state.LegendRating = 1777.5;
            profile.ChangePlaySettings(state);
            Check(profile.PlaySettings.StartLegendOne && profile.PlaySettings.LegendRating == 1777.5, "a caller-supplied LegendRating is adopted live");
            Check(profile.Ladder.LegendReached && profile.Ladder.StarIndex == LadderRules.LegendIndex && profile.Ladder.Rating == 1777.5,
                "the live LegendRating seeds the real ladder hidden rating");
            var saved = Read(path);
            Check(saved.LegendSeeds.All(seed => seed.Rating == 1777.5), "the live LegendRating is recorded in every seed");
            Check(saved.GoldBalance == goldBefore + (ExpectedFormats().Length - 1) * 500, "custom rating pays the side milestones once, same as the default");
        }
        byte[] customBytes = File.ReadAllBytes(path);
        using (var reopened = new LocalProfile(path))
            Check(reopened.PlaySettings.LegendRating == 1777.5 && reopened.Ladder.Rating == 1777.5
                && reopened.PendingMilestoneCatchUp == null, "custom LegendRating survives reopen");
        Check(File.ReadAllBytes(path).SequenceEqual(customBytes), "relogin with a custom LegendRating changes no bytes");
        using (var profile = new LocalProfile(path))
        {
            // Changing the rating while enabled updates the existing boundary in place and re-seeds the ratings.
            var state = profile.PlaySettings;
            state.LegendRating = 1888.25;
            profile.ChangePlaySettings(state);
            Check(profile.PlaySettings.LegendRating == 1888.25 && profile.Ladder.Rating == 1888.25
                && ExpectedFormats().Where(format => format != LocalProfile.StandardFormat)
                    .All(format => (format == LocalProfile.WildFormat ? profile.WildLadder.Rating : profile.ClassicLadder.Rating) == 1888.25),
                "changing LegendRating while enabled re-seeds every ladder at the new rating");
            var saved = Read(path);
            Check(saved.LegendSeeds.All(seed => seed.Rating == 1888.25) && saved.LegendSeeds.Count == ExpectedFormats().Length,
                "rating change at the same boundary updates the seed in place");
            Check(saved.GoldBalance == goldBefore + (ExpectedFormats().Length - 1) * 500, "rating change pays no reward again");
        }
        using (var reopened = new LocalProfile(path))
            Check(reopened.Ladder.Rating == 1888.25 && ExpectedFormats().Where(format => format != LocalProfile.StandardFormat)
                    .All(format => (format == LocalProfile.WildFormat ? reopened.WildLadder.Rating : reopened.ClassicLadder.Rating) == 1888.25),
                "updated LegendRating replays cleanly on reopen");

        // ValidateOptions stays strict for creation options; the toggle keeps the pair consistent.
        bool rejected = false;
        try { ProfileCatalog.ValidateOptions(new ProfileOptions { StartLegendOne = true, LegendRating = 0 }); } catch (InvalidOperationException) { rejected = true; }
        Check(rejected, "creation validation still rejects StartLegendOne without a hidden rating");
        rejected = false;
        try { ProfileCatalog.ValidateOptions(new ProfileOptions { StartLegendOne = false, LegendRating = 12.5 }); } catch (InvalidOperationException) { rejected = true; }
        Check(rejected, "creation validation still rejects a hidden rating without StartLegendOne");
        var toggle = new ProfileOptions();
        ProfileCatalog.SetLegendOne(toggle, true);
        ProfileCatalog.ValidateOptions(toggle);
        Check(toggle.StartLegendOne && toggle.LegendRating == 1900, "SetLegendOne fills the top rating");
        ProfileCatalog.SetLegendOne(toggle, false);
        ProfileCatalog.ValidateOptions(toggle);
        Check(!toggle.StartLegendOne && toggle.LegendRating == 0, "SetLegendOne clears the rating when turned off");

        // A plain save enabling Legend #1 through the API with a blank rating also gets the default #1 rating.
        string blankLegacy = Path.Combine(root, "blank", "profile.xml"); Directory.CreateDirectory(Path.GetDirectoryName(blankLegacy)!);
        var blankSlot = ProfileCatalog.Create(blankLegacy, "Blank rating", new ProfileOptions());
        using (var blank = new LocalProfile(ProfileCatalog.ProfilePathForId(blankLegacy, blankSlot.Id)))
        {
            var state = blank.PlaySettings;
            state.StartLegendOne = true;
            state.LegendRating = 0;
            blank.ChangePlaySettings(state);
            Check(blank.PlaySettings.LegendRating == 1900 && blank.Ladder.Rating == 1900 && blank.Ladder.LegendReached,
                "enabling Legend #1 with a blank rating fills the current top rating");
        }
        // PlaySettingsNeedReload drives the native reload decision: every collection/format/Legend change rebuilds,
        // currency-only changes refresh in place.
        var beforeOptions = new ProfileOptions();
        var legendChanged = beforeOptions.Clone();
        ProfileCatalog.SetLegendOne(legendChanged, true);
        Check(ProfileCatalog.PlaySettingsNeedReload(beforeOptions, legendChanged), "an enable rebuilds the open profile");
        var ratingChanged = legendChanged.Clone();
        ratingChanged.LegendRating = 1777.5;
        Check(ProfileCatalog.PlaySettingsNeedReload(legendChanged, ratingChanged), "a LegendRating change rebuilds the open profile");
        var offAgain = legendChanged.Clone();
        ProfileCatalog.SetLegendOne(offAgain, false);
        Check(ProfileCatalog.PlaySettingsNeedReload(legendChanged, offAgain), "disabling Legend #1 rebuilds the open profile");
        var currencyOnly = beforeOptions.Clone();
        currencyOnly.InfiniteGold = true;
        currencyOnly.InfiniteDust = true;
        Check(!ProfileCatalog.PlaySettingsNeedReload(beforeOptions, currencyOnly), "currency-only changes refresh in place");
        var same = legendChanged.Clone();
        Check(!ProfileCatalog.PlaySettingsNeedReload(legendChanged, same), "unchanged options need no reload");
        var collections = new[] {
            (new ProfileOptions { AllCards = true }, "AllCards"), (new ProfileOptions { AllCosmetics = true }, "AllCosmetics"),
            (new ProfileOptions { AllDecks = true }, "AllDecks"), (new ProfileOptions { ShowLegacyTemplates = true }, "ShowLegacyTemplates"),
            (new ProfileOptions { AllCosmetics = true, PreferGoldenDecks = true }, "PreferGoldenDecks") };
        foreach (var (changed, name) in collections)
            Check(ProfileCatalog.PlaySettingsNeedReload(beforeOptions, changed), name + " changes rebuild the open profile");
    }

    // A save created by the old single-ladder Legend #1 cheat carries no seeds and only Standard's seeded state. On
    // upgrade: its Standard reservation/receipts keep their hidden rating, every other supported ladder with no progress
    // gets the same Legend #1 start and its milestones once, and the save stays byte-stable and replayable.
    private static void LegacyCreationBackfill(string root)
    {
        Directory.CreateDirectory(root);
        string legacy = Path.Combine(root, "profile.xml");
        var formats = ExpectedFormats();
        int sideGold = 50 * formats.Where(format => format != LocalProfile.StandardFormat).Sum(format => SideMilestones(format).Length);
        int sidePacks = formats.Where(format => format != LocalProfile.StandardFormat).Sum(format => SideMilestones(format).Length);
        var standardMilestones = MilestoneCatalog.V1.Milestones.Select(row => row.Id).ToArray();
        LocalProfileData MakeLegacy(string name, bool playedStandard)
        {
            var slot = ProfileCatalog.Create(legacy, name, new ProfileOptions { StartLegendOne = true });
            string path = ProfileCatalog.ProfilePathForId(legacy, slot.Id);
            if (playedStandard)
                using (var profile = new LocalProfile(path))
                {
                    var match = profile.Begin("mage", "warrior", 61);
                    profile.Settle(match.Id, "Lost", 8, false, new LocalRewardFacts(), 1800);
                    profile.AcknowledgeRewardPresentation(match.Id);
                }
            var old = Read(path);
            old.LegendSeeds = new List<LocalLegendSeed>();
            old.WildLadderState = null; old.WildLadderRuleVersion = 0; old.WildLegendDeck = null; old.WildLadderCalibration = null;
            old.ClassicLadderState = null; old.ClassicLadderRuleVersion = 0; old.ClassicLegendDeck = null; old.ClassicLadderCalibration = null;
            old.GoldBalance -= sideGold;
            old.UnopenedPacks.RemoveAll(pack => pack.PackType == FairPackRules.Wild || pack.PackType == FairPackRules.Classic);
            if (!playedStandard)
            {
                old.LadderRuleVersion = 0;
                old.LadderState.HiddenRating = null;
                old.LadderCalibration = null;
            }
            Write(path, old);
            return old;
        }

        // (1) Old creation cheat with its Standard reservation still untouched (no ranked matches).
        var reservation = MakeLegacy("Old Legend reservation", false);
        string reservationPath = ProfileCatalog.ProfilePathForId(legacy, ProfileCatalog.List(legacy).Single(row => row.Name == "Old Legend reservation").Id);
        string optionsPath = Path.Combine(Path.GetDirectoryName(reservationPath)!, "profile-options.xml");
        byte[] optionsBytes = File.ReadAllBytes(optionsPath);
        Check(reservation.LegendSeeds.Count == 0 && reservation.LadderRuleVersion == 0 && reservation.WildLadderState == null,
            "fixture: old single-ladder reservation has no seeds and only the Standard state");
        int reservationGold = reservation.GoldBalance;
        int reservationPacks = reservation.UnopenedPacks.Single(pack => pack.PackType == FairPackRules.Standard).Count;
        using (var profile = new LocalProfile(reservationPath))
        {
            Check(profile.Ladder.LegendReached && profile.Ladder.StarIndex == LadderRules.LegendIndex && profile.Ladder.Rating == 1900
                && profile.LadderStars() == LadderRules.LegendIndex && profile.Rank == "Legend", "upgraded old reservation keeps Standard Legend #1 at its frozen rating");
            foreach (string format in formats.Where(format => format != LocalProfile.StandardFormat))
                Check(profile.LadderStars(format) == LadderRules.LegendIndex && profile.LadderRank(format) == "Legend"
                    && profile.CurrentLegendNumber(format) == 1, "upgrade seeds " + format + " at Legend #1 too");
            var saved = Read(reservationPath);
            Check(saved.LegendSeeds.Count == formats.Length && saved.LegendSeeds.All(seed => seed.Rating == 1900 && seed.MatchCount == 0 && seed.CashInsBefore == 0)
                && saved.LadderRuleVersion == LadderRules.RuleVersion && saved.LadderState.HiddenRating == 1900
                && saved.LadderState.FloorsRewarded.SequenceEqual(standardMilestones)
                && saved.MilestoneCatchUp.TierRewards.Count == standardMilestones.Length
                && saved.Achievements.Unlocks.Count(row => row.Provenance == "Creation") == 3,
                "upgrade persists seeds, a rule-2 Legend state and pays no Standard milestone or achievement again");
            foreach (string format in formats.Where(format => format != LocalProfile.StandardFormat))
            {
                bool wild = format == LocalProfile.WildFormat;
                var state = wild ? saved.WildLadderState : saved.ClassicLadderState;
                Check((wild ? saved.WildLadderRuleVersion : saved.ClassicLadderRuleVersion) == LadderRules.RuleVersion
                    && state != null && state.LegendReached && state.StarIndex == LadderRules.LegendIndex && state.HiddenRating == 1900
                    && state.FloorsRewarded.SequenceEqual(SideMilestones(format))
                    && saved.LegendSeeds.Single(seed => seed.Format == format).Milestones.SequenceEqual(SideMilestones(format))
                    && (wild ? saved.WildLegendDeck : saved.ClassicLegendDeck)?.Legacy == true,
                    "upgrade seeds " + format + " state, deck and milestones once");
            }
            Check(saved.GoldBalance == reservationGold + sideGold
                && saved.UnopenedPacks.Single(pack => pack.PackType == FairPackRules.Standard).Count == reservationPacks
                && saved.UnopenedPacks.Sum(pack => pack.Count) == reservation.UnopenedPacks.Sum(pack => pack.Count) + sidePacks,
                "upgrade pays only the new side-ladder milestone packs and gold");
        }
        byte[] upgradedBytes = File.ReadAllBytes(reservationPath);
        using (var reopened = new LocalProfile(reservationPath))
            Check(reopened.Ladder.LegendReached && reopened.Ladder.Rating == 1900
                && formats.Where(format => format != LocalProfile.StandardFormat).All(format => reopened.LadderStars(format) == LadderRules.LegendIndex),
                "upgraded old reservation replays cleanly on relogin");
        Check(File.ReadAllBytes(reservationPath).SequenceEqual(upgradedBytes), "relogin of the upgraded old reservation changes no bytes");
        Check(File.ReadAllBytes(optionsPath).SequenceEqual(optionsBytes), "upgrade never rewrites the old creation options sidecar");
        using (var profile = new LocalProfile(reservationPath))
        {
            var state = profile.PlaySettings;
            ProfileCatalog.SetLegendOne(state, false);
            profile.ChangePlaySettings(state);
            Check(!profile.PlaySettings.StartLegendOne && profile.Ladder.LegendReached && profile.Ladder.Rating == 1900
                && formats.Where(format => format != LocalProfile.StandardFormat).All(format => profile.LadderStars(format) == LadderRules.LegendIndex),
                "turning Legend #1 off on an upgraded old save keeps every seeded rank");
        }
        using (var reopened = new LocalProfile(reservationPath))
            Check(!reopened.PlaySettings.StartLegendOne && reopened.Ladder.LegendReached
                && formats.Where(format => format != LocalProfile.StandardFormat).All(format => reopened.LadderStars(format) == LadderRules.LegendIndex),
                "upgraded old save with Legend #1 off replays cleanly");

        // (2) Old creation cheat that already settled a Standard loss: its receipts start from the old creation seed;
        // upgrading records that seed without resetting the current Standard position, and seeds the other ladders.
        var played = MakeLegacy("Old Legend played", true);
        string playedPath = ProfileCatalog.ProfilePathForId(legacy, ProfileCatalog.List(legacy).Single(row => row.Name == "Old Legend played").Id);
        double settledRating = played.LadderState.HiddenRating.Value;
        int playedGold = played.GoldBalance;
        Check(played.LegendSeeds.Count == 0 && played.LadderRuleVersion == LadderRules.RuleVersion && played.Matches.Count == 1
            && settledRating < 1900, "fixture: old played cheat has a rule-2 Standard receipt chain without seeds");
        using (var profile = new LocalProfile(playedPath))
        {
            Check(profile.History.Count == 1 && profile.Ladder.LegendReached && profile.Ladder.Rating == settledRating
                && profile.Ladder.StarIndex == LadderRules.LegendIndex, "upgrade keeps the old played Standard position and history");
            foreach (string format in formats.Where(format => format != LocalProfile.StandardFormat))
                Check(profile.LadderStars(format) == LadderRules.LegendIndex && profile.LadderRank(format) == "Legend",
                    "upgrade seeds the unplayed " + format + " at Legend #1");
            var saved = Read(playedPath);
            var standardSeed = saved.LegendSeeds.Single(seed => seed.Format == LocalProfile.StandardFormat);
            Check(saved.LegendSeeds.Count == formats.Length && standardSeed.MatchCount == 0 && standardSeed.Rating == 1900
                && saved.LadderState.HiddenRating == settledRating && saved.MilestoneCatchUp.TierRewards.Count == standardMilestones.Length
                && saved.GoldBalance == playedGold + sideGold,
                "upgrade records the creation Standard seed at match 0 without resetting state or re-paying Standard rewards");
            var standard = saved.Matches.Single().Ladder;
            Check(standard.RatingBefore == 1900 && standard.RatingAfter == settledRating, "old Standard receipt still starts from the creation Legend #1 seed");
        }
        byte[] playedBytes = File.ReadAllBytes(playedPath);
        int goldAfterSecond = 0;
        using (var reopened = new LocalProfile(playedPath))
        {
            Check(reopened.History.Count == 1 && reopened.Ladder.Rating == settledRating && reopened.Ladder.LegendReached
                && formats.Where(format => format != LocalProfile.StandardFormat).All(format => reopened.LadderStars(format) == LadderRules.LegendIndex),
                "upgraded old played save replays cleanly on relogin");
            int goldBeforeMatch = reopened.StoredGoldBalance;
            var match = reopened.Begin("mage", "warrior", 62);
            var next = reopened.Settle(match.Id, "Lost", 8, false, new LocalRewardFacts(), 1800);
            reopened.AcknowledgeRewardPresentation(match.Id);
            goldAfterSecond = reopened.StoredGoldBalance;
            Check(next.Ladder.StarsBefore == LadderRules.LegendIndex && next.Ladder.RatingBefore == settledRating && next.TierRewards.Count == 0,
                "a match after upgrading the old played save continues from its real current rating");
            Check(goldAfterSecond == goldBeforeMatch + next.Gold + next.RivalGold, "the post-upgrade match pays only its ordinary match gold");
        }
        using (var reopened = new LocalProfile(playedPath))
            Check(reopened.History.Count == 2 && reopened.Ladder.LegendReached && reopened.Ladder.Rating < settledRating
                && Read(playedPath).MilestoneCatchUp.TierRewards.Count == standardMilestones.Length
                && Read(playedPath).GoldBalance == goldAfterSecond,
                "relogin after the post-upgrade match replays the old seed and the new receipts");
        Check(playedBytes.Length > 0, "old played save exists");
    }

    // NativeProfileSelector is compiled only with the game references; this source pin checks the edit-mode UI wiring
    // that the headless suites cannot instantiate: the Legend #1 toggle is no longer creation-only, its rating row is
    // available on the open save, the toggle keeps the options pair consistent and Apply reloads on Legend changes.
    private static void UiSourcePin()
    {
        string root = null;
        foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (var at = new DirectoryInfo(start); at != null; at = at.Parent)
            {
                if (File.Exists(Path.Combine(at.FullName, "plugin", "NativeProfileSelector.cs"))) { root = at.FullName; break; }
                if (File.Exists(Path.Combine(at.FullName, "global.json"))) break;
            }
        Check(root != null, "repository root with plugin/NativeProfileSelector.cs is discoverable");
        string source = File.ReadAllText(Path.Combine(root, "plugin", "NativeProfileSelector.cs"));
        Check(!source.Contains("if (creating) Toggle(kit, \"ProfileLegendOne\"") && source.Contains("Toggle(kit, \"ProfileLegendOne\"")
            && source.Contains("ProfileCatalog.SetLegendOne(options, value)") && source.Contains("LegendRatingRow()")
            && source.Contains("editedPlace = editPlaySettings && value ? (int?)1")
            && source.Contains("save.edit-pace:") && source.Contains("save.edit-difficulty:")
            && source.Contains("NumberRow(SaveNumber.Place") && source.Contains("NumberRow(SaveNumber.Gold")
            && source.Contains("NumberRow(SaveNumber.Dust") && source.Contains("current.ChangePlaySettings(choice, gold, dust, legendNumber, pace, difficulty)")
            && source.Contains("ProfileCatalog.PlaySettingsNeedReload(previous, choice)")
            && source.Contains("save.legend-rating"),
            "Play settings exposes Legend #1 and its rating on the open save and reloads on Legend changes");
        string catalog = File.ReadAllText(Path.Combine(root, "plugin", "ProfileCatalog.cs"));
        Check(catalog.Contains("internal static void SetLegendOne(") && catalog.Contains("internal static bool PlaySettingsNeedReload("),
            "ProfileCatalog owns the shared Legend toggle and reload rules");
        foreach (string locale in new[] { "enUS.json", "zhCN.json" })
        {
            string text = File.ReadAllText(Path.Combine(root, "data", "ui-strings", locale));
            Check(text.Contains("\"save.legend\"") && text.Contains("\"save.legend-rating\"") && text.Contains("\"save.refresh-hint\"")
                && text.Contains("\"save.progression\""),
                "Play settings strings exist in " + locale);
        }
        Console.WriteLine("PASS Play settings UI source pins: edit-mode Legend #1 toggle, LegendRating row, reload trigger and strings");
    }
}
