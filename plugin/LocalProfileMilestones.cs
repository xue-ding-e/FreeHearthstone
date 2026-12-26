using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

public sealed partial class LocalProfile
{
    // NPC world seams (spec S9). The plugin wires them to NpcWorldRuntime (LocalProfileNpcWorld.cs); tests may set fakes.
    // Null = legacy: no Legend numbers, no Challengers, deck-named opponents. A failing seam never blocks a settlement.
    internal static Func<double, int, int?> NpcLegendNumber;            // (rating, settled match count) -> Legend number
    internal static Func<int, double> NpcLegendTopRating;               // settled match count -> #1 field rating
    internal static Func<int, int, double?> NpcRatingAtPlace;             // offline rank and games -> field rating
    internal static Func<string, IReadOnlyList<string>> NpcChallengers; // milestone id -> notable NPC ids of that band
    internal static Func<string, string> NpcDisplayName;                // NPC id -> display name

    private static T Seam<T>(Func<T> lookup) where T : class
    {
        try { return lookup(); } catch (Exception) { return null; }
    }

    private static int? LegendNumberAt(double rating, int matchCount)
    {
        try {
            int? number = NpcLegendNumber?.Invoke(rating, matchCount);
            return number.HasValue && number.Value >= 1 ? number : null;
        } catch (Exception) { return null; }
    }

    public LocalMilestoneCatchUp PendingMilestoneCatchUp => data.MilestoneCatchUp == null || data.MilestoneCatchUp.Acknowledged
        ? null : Clone(data.MilestoneCatchUp);

    public bool AcknowledgeMilestoneCatchUp(string id)
    {
        if (data.MilestoneCatchUp == null || data.MilestoneCatchUp.Id != id)
            throw new InvalidOperationException("Unknown milestone catch-up acknowledgement.");
        if (data.MilestoneCatchUp.Acknowledged) return false;
        var next = Snapshot();
        next.MilestoneCatchUp.Acknowledged = true;
        Commit(next);
        return true;
    }

    // Runs on every load: floors at or below the best that are still unpaid (pre-catalogue progress, or floors a
    // later catalogue adds) are paid once; an existing receipt keeps its grants and becomes unacknowledged again.
    private void ApplyMilestoneCatchUp()
    {
        // A seeded Legend tier is not earned historical progress, including after its first settlement.
        if (profileOptions.StartLegendOne) return;
        var ladder = LadderOf(data);
        var rewards = LocalLadderMilestones.EvaluateCatchUp(Math.Max(data.LadderState?.BestStarIndex ?? 0, ladder.BestStarIndex),
            data.LadderState?.FloorsRewarded ?? new List<string>(), MilestoneCatalog.V1);
        if (rewards.Count == 0) return;
        var next = Snapshot();
        if (next.LadderState == null) next.LadderState = new LocalLadderState { StarIndex = ladder.StarIndex, BestStarIndex = ladder.BestStarIndex };
        var granted = ApplyMilestoneGrants(next, rewards, null, null);
        if (next.MilestoneCatchUp == null) next.MilestoneCatchUp = new LocalMilestoneCatchUp { Id = "catchup:v1" };
        next.MilestoneCatchUp.TierRewards.AddRange(granted);
        next.MilestoneCatchUp.Acknowledged = false;
        Commit(next);
    }

    internal const string CreationReceiptId = "creation:v1";

    // Start at Legend #1 already holds every floor, Legend, top 100 and #1: pay them once inside the creation
    // transaction, acknowledged (no catch-up popup), so the first settled match never pays them, win or loss. The same
    // hidden rating seeds every supported ranked ladder (Standard, Wild and, when available, Classic) at Legend #1, so
    // each format really holds the seeded position, its milestones and its Legend deck/card back.
    private static void GrantLegendOneCreation(LocalProfileData next, double rating)
    {
        string utc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        var rewards = LocalLadderMilestones.EvaluateCreation(LadderRules.LegendIndex, 1, MilestoneCatalog.V1);
        next.LadderState = new LocalLadderState { StarIndex = LadderRules.LegendIndex, BestStarIndex = LadderRules.LegendIndex, LegendReached = true };
        var granted = ApplyMilestoneGrants(next, rewards, null, null, CreationReceiptId,
            utc);
        next.MilestoneCatchUp = new LocalMilestoneCatchUp { Id = CreationReceiptId, TierRewards = granted, Acknowledged = true };
        var seeds = next.LegendSeeds ?? (next.LegendSeeds = new List<LocalLegendSeed>());
        seeds.Add(new LocalLegendSeed { Format = StandardFormat, Rating = rating, MatchCount = 0, CashInsBefore = 0, Utc = utc });
        foreach (string format in SupportedLegendFormats())
            if (format != StandardFormat) seeds.Add(SeedSideLegend(next, format, rating, 0, 0, utc));
    }

    // Every ranked ladder this build actually supports: Standard always, Wild when its card pool is admitted, Classic
    // when its starter decks/catalog are available on this client.
    private static IReadOnlyList<string> SupportedLegendFormats()
    {
        var formats = new List<string> { StandardFormat };
        if (LocalDecks.WildEnabled) formats.Add(WildFormat);
        if (LocalDecks.ClassicStarters.Count != 0) formats.Add(ClassicFormat);
        return formats;
    }

    // The Wild/Classic ladder pays one pack of its own format and 50 gold for every floor (15..135), then the same
    // again plus its Legend deck (and the Classic Legend card back) at Legend. Creation and Legend #1 seeds pay every
    // id not already in FloorsRewarded, in this order; matches later pay only ids still missing.
    private static IEnumerable<string> SideLegendMilestones()
    {
        for (int threshold = 15; threshold <= 135; threshold += 15)
            yield return threshold.ToString(CultureInfo.InvariantCulture);
        yield return "legend";
    }

    private static List<string> PaySideLegendMilestones(LocalProfileData next, string format, LocalLadderState state)
    {
        bool wild = format == WildFormat;
        string prefix = wild ? "wild-" : "classic-";
        string packType = wild ? FairPackRules.Wild : FairPackRules.Classic;
        var paid = new List<string>();
        foreach (string milestone in SideLegendMilestones())
        {
            string id = prefix + milestone;
            if (state.FloorsRewarded.Contains(id)) continue;
            state.FloorsRewarded.Add(id);
            AddPacks(next, packType, 1);
            next.GoldBalance = checked(next.GoldBalance + ClassicMilestoneGold);
            paid.Add(id);
            if (milestone != "legend") continue;
            if (wild)
            {
                if (next.WildLegendDeck == null) next.WildLegendDeck = new LocalLegendDeck { Legacy = true };
            }
            else
            {
                if (next.ClassicLegendDeck == null) next.ClassicLegendDeck = new LocalLegendDeck { Legacy = true };
                RestoreClassicLegendCardBack(next);
            }
        }
        return paid;
    }

    // Puts one side format's ladder at the seeded Legend #1 position (rule version 2 so the position is a real, persisted
    // ladder state), keeps its first-time milestone history and pays whatever side milestones it has not been paid yet.
    private static LocalLadderState ResetSideLegendState(LocalProfileData next, string format, double rating)
    {
        bool classic = format == ClassicFormat;
        var state = (classic ? next.ClassicLadderState : next.WildLadderState) ?? new LocalLadderState();
        state.FloorsRewarded = state.FloorsRewarded ?? new List<string>();
        var start = CheatLegendOne(rating);
        state.StarIndex = start.StarIndex; state.BestStarIndex = start.BestStarIndex; state.Multiplier = start.Multiplier;
        state.StreakWins = start.StreakWins; state.PlacementGames = start.PlacementGames;
        state.HiddenRating = start.Rating; state.LegendReached = start.LegendReached;
        if (classic) { next.ClassicLadderState = state; next.ClassicLadderRuleVersion = LadderRules.RuleVersion; next.ClassicLadderCalibration = null; }
        else { next.WildLadderState = state; next.WildLadderRuleVersion = LadderRules.RuleVersion; next.WildLadderCalibration = null; }
        return state;
    }

    private static LocalLegendSeed SeedSideLegend(LocalProfileData next, string format, double rating, int matchCount, int cashInsBefore, string utc)
    {
        var state = ResetSideLegendState(next, format, rating);
        return new LocalLegendSeed { Format = format, Rating = rating, MatchCount = matchCount, CashInsBefore = cashInsBefore, Utc = utc,
            Milestones = PaySideLegendMilestones(next, format, state) };
    }

    // Puts Standard's ladder at the seeded Legend #1 position. Creation keeps the V10 rule-version-0 reservation until
    // the first settled match; a seed taken on an existing save persists a rule-2 state (with its calibration marker,
    // if any, kept for the legacy prefix), so turning the cheat flag off never erases the seeded rank.
    private static void ResetStandardLegendState(LocalProfileData next, double rating)
    {
        var state = next.LadderState ?? (next.LadderState = new LocalLadderState());
        state.FloorsRewarded = state.FloorsRewarded ?? new List<string>();
        var start = CheatLegendOne(rating);
        state.StarIndex = start.StarIndex; state.BestStarIndex = start.BestStarIndex; state.Multiplier = start.Multiplier;
        state.StreakWins = start.StreakWins; state.PlacementGames = start.PlacementGames;
        state.HiddenRating = start.Rating; state.LegendReached = start.LegendReached;
        if (next.LadderRuleVersion == 0 && next.Matches.Any(match => match.Mode == null)) next.LadderRuleVersion = LadderRules.RuleVersion;
    }

    // Creation-style Standard milestones an existing save has not been paid yet, granted once and merged into the
    // acknowledged creation receipt so the linked Legend achievements can be validated against it.
    private static List<LocalTierReward> PayStandardLegendMilestones(LocalProfileData next, string utc)
    {
        var state = next.LadderState ?? (next.LadderState = new LocalLadderState());
        state.FloorsRewarded = state.FloorsRewarded ?? new List<string>();
        var rewards = LocalLadderMilestones.EvaluateCreation(LadderRules.LegendIndex, 1, MilestoneCatalog.V1)
            .Where(reward => !state.FloorsRewarded.Contains(reward.MilestoneId)).ToArray();
        var granted = rewards.Length == 0 ? new List<LocalTierReward>() : ApplyMilestoneGrants(next, rewards, null, null, CreationReceiptId, utc);
        if (next.MilestoneCatchUp == null && granted.Count == 0) return granted;
        if (next.MilestoneCatchUp == null) next.MilestoneCatchUp = new LocalMilestoneCatchUp { Id = CreationReceiptId, Acknowledged = true };
        next.MilestoneCatchUp.Id = CreationReceiptId;
        if (next.MilestoneCatchUp.TierRewards == null) next.MilestoneCatchUp.TierRewards = new List<LocalTierReward>();
        var known = new HashSet<string>(next.MilestoneCatchUp.TierRewards.Select(row => row.MilestoneId), StringComparer.Ordinal);
        foreach (var receipt in granted) if (known.Add(receipt.MilestoneId)) next.MilestoneCatchUp.TierRewards.Add(receipt);
        // A pending catch-up popup keeps its unacknowledged state and shows the merged receipts; a completed creation
        // receipt stays acknowledged.
        GrantSeededLegendAchievements(next);
        return granted;
    }

    private static LocalLegendSeed SeedStandardLegend(LocalProfileData next, double rating, int matchCount, int cashInsBefore, string utc)
    {
        ResetStandardLegendState(next, rating);
        PayStandardLegendMilestones(next, utc);
        return new LocalLegendSeed { Format = StandardFormat, Rating = rating, MatchCount = matchCount, CashInsBefore = cashInsBefore, Utc = utc };
    }

    // Applies a live StartLegendOne (or a changed LegendRating) to the open save: each supported format gets a seed at
    // its current ranked-match boundary, its ladder state moves to Legend #1 at the given hidden rating, and creation-
    // style milestones already awarded are skipped, so toggling it again never pays a reward twice. With
    // onlyMissingFormats a format that already carries a seed is left exactly where it is (e.g. a format that became
    // available after the save was created, or any unrelated Play settings change while Legend #1 stays on).
    private static void SeedLegendOneForCurrentSave(LocalProfileData next, double rating, bool onlyMissingFormats = false, int? place = null)
    {
        if (double.IsNaN(rating) || double.IsInfinity(rating) || rating <= 0) throw new InvalidOperationException("Unsupported save options.");
        string utc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        var seeds = next.LegendSeeds ?? (next.LegendSeeds = new List<LocalLegendSeed>());
        foreach (string format in SupportedLegendFormats())
        {
            var existing = LegendSeedFor(next, format);
            if (onlyMissingFormats && existing != null) continue;
            int count = RankedMatches(next, format).Count;
            if (place.HasValue)
            {
                double? local = place == 1 ? NpcLegendTopRating?.Invoke(count) ?? LegendOneCreationRating()
                    : NpcRatingAtPlace?.Invoke(place.Value, count);
                if (place <= 0 || !local.HasValue || double.IsNaN(local.Value) || double.IsInfinity(local.Value) || local.Value <= 0)
                    throw new ArgumentOutOfRangeException(nameof(place), "Legend position unavailable for this local season.");
                rating = local.Value;
            }
            int cashIns = next.SeasonCashIns.Count(receipt => receipt != null && receipt.Format == format);
            if (existing != null && existing.MatchCount == count && existing.CashInsBefore == cashIns)
            {
                // Same boundary: a fresh enabling while still at the seeded position needs no new replay event; a
                // rating change updates the existing boundary and state instead of stacking two events at one match.
                if (existing.Rating != rating || existing.Number != place.GetValueOrDefault())
                {
                    existing.Rating = rating;
                    existing.Number = place.GetValueOrDefault();
                    existing.Utc = utc;
                    if (format == StandardFormat) ResetStandardLegendState(next, rating);
                    else ResetSideLegendState(next, format, rating);
                }
                continue;
            }
            var applied = format == StandardFormat ? SeedStandardLegend(next, rating, count, cashIns, utc)
                : SeedSideLegend(next, format, rating, count, cashIns, utc);
            applied.Number = place.GetValueOrDefault();
            seeds.Add(applied);
        }
    }

    // Upgrading a save created by the old single-ladder Legend #1 cheat: its Standard reservation or receipts already
    // start from the creation seed, so record that seed (at match 0) without touching its progress; every other
    // supported ladder that has no progress of its own receives the same Legend #1 start and side milestones now.
    private bool BackfillLegendSeeds(LocalProfileData loaded, ProfileOptions options)
    {
        if (loaded.LegendSeeds != null && loaded.LegendSeeds.Count != 0) return false;
        if (options?.StartLegendOne != true || options.LegendRating <= 0 || double.IsNaN(options.LegendRating) || double.IsInfinity(options.LegendRating)) return false;
        double rating = options.LegendRating;
        string utc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        var seeds = loaded.LegendSeeds ?? (loaded.LegendSeeds = new List<LocalLegendSeed>());
        if (loaded.LadderRuleVersion == 0 && !loaded.Matches.Any(match => match.Mode == null))
        {
            // The V10 reservation becomes a persisted rule-2 Legend state seeded at its hidden rating.
            var state = loaded.LadderState ?? (loaded.LadderState = new LocalLadderState());
            state.FloorsRewarded = state.FloorsRewarded ?? new List<string>();
            var start = CheatLegendOne(rating);
            state.StarIndex = start.StarIndex; state.BestStarIndex = start.BestStarIndex; state.Multiplier = start.Multiplier;
            state.StreakWins = start.StreakWins; state.PlacementGames = start.PlacementGames;
            state.HiddenRating = start.Rating; state.LegendReached = start.LegendReached;
            loaded.LadderRuleVersion = LadderRules.RuleVersion;
        }
        seeds.Add(new LocalLegendSeed { Format = StandardFormat, Rating = rating, MatchCount = 0, CashInsBefore = 0, Utc = utc });
        foreach (string format in SupportedLegendFormats())
        {
            if (format == StandardFormat) continue;
            bool classic = format == ClassicFormat;
            if (RankedMatches(loaded, format).Count != 0) continue;
            if ((classic ? loaded.ClassicLadderRuleVersion : loaded.WildLadderRuleVersion) != 0) continue;
            if ((classic ? loaded.ClassicLadderState : loaded.WildLadderState) != null) continue;
            seeds.Add(SeedSideLegend(loaded, format, rating, 0, 0, utc));
        }
        return true;
    }

    internal const string ClassicLegendMilestone = "classic-legend";
    internal static int LegendCardBack => LocalShop.LadderExclusiveCardBacks["Legend"];

    internal static bool EarnedClassicLegend(LocalProfileData profile) =>
        profile.ClassicLadderState?.LegendReached == true
        || profile.ClassicLadderState?.FloorsRewarded?.Contains(ClassicLegendMilestone) == true;

    private static bool RestoreClassicLegendCardBack(LocalProfileData profile)
    {
        if (!EarnedClassicLegend(profile) || profile.OwnedCardBacks == null
            || profile.OwnedCardBacks.Contains(LegendCardBack)) return false;
        profile.OwnedCardBacks.Add(LegendCardBack);
        return true;
    }

    private const int ClassicMilestoneGold = 50;

    private static List<LocalTierReward> SettleMilestones(LocalProfileData next, LocalMatchRecord match)
    {
        var context = new MatchMilestoneContext(next, match);
        if (match.Mode == CasualRules.ClassicRanked || match.Mode == CasualRules.WildRanked) {
            bool wild = match.Mode == CasualRules.WildRanked;
            string prefix = wild ? "wild-" : "classic-";
            string packType = wild ? FairPackRules.Wild : FairPackRules.Classic;
            var state = wild ? next.WildLadderState : next.ClassicLadderState;
            var paid = new List<LocalTierReward>();
            foreach (string floor in match.Ladder.FloorsReached.Concat(match.Ladder.LegendReached ? new[] { "legend" } : Array.Empty<string>())) {
                string id = prefix + floor;
                if (state.FloorsRewarded.Contains(id)) continue;
                state.FloorsRewarded.Add(id);
                AddPacks(next, packType, 1);
                next.GoldBalance = checked(next.GoldBalance + ClassicMilestoneGold);
                var receipt = new LocalTierReward { MilestoneId = id, FirstTime = true };
                receipt.Grants.Add(new LocalTierGrant { Kind = LocalTierGrantKind.Gold, Ref = "gold", Count = ClassicMilestoneGold });
                receipt.Grants.Add(new LocalTierGrant { Kind = LocalTierGrantKind.Pack, Ref = packType, Count = 1 });
                if (floor == "legend") {
                    var legendDeck = context.DeckSnapshot ?? new LocalLegendDeck { Legacy = true };
                    if (wild) next.WildLegendDeck = legendDeck;
                    else
                    {
                        next.ClassicLegendDeck = legendDeck;
                        if (RestoreClassicLegendCardBack(next))
                            receipt.Grants.Add(new LocalTierGrant { Kind = LocalTierGrantKind.CardBack,
                                Ref = LegendCardBack.ToString(CultureInfo.InvariantCulture), Count = 1 });
                    }
                    receipt.Grants.Add(new LocalTierGrant { Kind = LocalTierGrantKind.LegendDeck, Ref = prefix + "legend", Count = 1 });
                }
                paid.Add(receipt);
            }
            return paid;
        }
        var rewards = LocalLadderMilestones.Evaluate(match.Ladder.StarsBefore, match.Ladder.StarsAfter,
            match.Result == "Abandoned" ? null : match.Ladder.LegendNumberAfter, next.LadderState.FloorsRewarded, MilestoneCatalog.V1, context);
        if (match.Ladder.LadderRuleVersion >= 2) {
            // Ladder receipts store floor indices, omit Legend, and report only new best floors.
            var expected = match.Ladder.FloorsReached.Select(floor => MilestoneCatalog.V1.Milestones.Single(m =>
                m.Kind == "StarIndex" && m.Threshold.ToString(CultureInfo.InvariantCulture) == floor).Id)
                .Concat(match.Ladder.LegendReached ? new[] { "legend" } : Array.Empty<string>())
                .Where(id => !next.LadderState.FloorsRewarded.Contains(id));
            // Legend-number milestones are not in the receipt; they follow the NPC field.
            if (!expected.SequenceEqual(rewards.Select(r => r.MilestoneId).Where(id => MilestoneCatalog.V1.Milestones
                .Single(m => m.Id == id).Kind == "StarIndex")))
                throw new InvalidOperationException("Milestone rewards differ from the ladder receipt.");
        }
        return ApplyMilestoneGrants(next, rewards, match,
            rewards.Any(r => r.MilestoneId == "legend") ? context.DeckSnapshot : null);
    }

    // First-time-only grants: FloorsRewarded survives every season reset, so a second climb that re-crosses paid
    // floors pays nothing and must carry no receipts for them (#608 review). `rewarded` replays the set; only an id
    // newly added by it may appear in the match's TierRewards, and FloorsRewarded is exactly the ids in first-grant order.
    // Legend #1 seeds may pay Wild/Classic floor and Legend milestones before any match; each seed records the ids it
    // paid, which replay at that seed's match boundary (right before that match, or after the last match for a fresh save).
    private static bool ValidateSideMilestones(LocalProfileData profile, List<LocalMatchRecord> matches, bool wild)
    {
        string format = wild ? WildFormat : ClassicFormat;
        string prefix = wild ? "wild-" : "classic-";
        string packType = wild ? FairPackRules.Wild : FairPackRules.Classic;
        var canonical = SideLegendMilestones().Select(id => prefix + id).ToArray();
        var creation = new List<(int MatchCount, string Id)>();
        foreach (var seed in LegendSeedsFor(profile, format))
        {
            int previous = -1;
            foreach (string id in seed.Milestones)
            {
                int position = Array.IndexOf(canonical, id);
                if (position <= previous) throw new InvalidOperationException("Invalid " + (wild ? "Wild" : "Classic") + " milestone seed.");
                previous = position;
                creation.Add((seed.MatchCount, id));
            }
        }
        var rewarded = new HashSet<string>();
        var order = new List<string>();
        string legendMatch = null;
        bool creationLegend = false;
        int cursor = 0;
        void ApplyCreation(int at)
        {
            while (cursor < creation.Count && creation[cursor].MatchCount == at)
            {
                string id = creation[cursor++].Id;
                if (!rewarded.Add(id)) throw new InvalidOperationException((wild ? "Wild" : "Classic") + " milestone receipt disagrees with the rank change.");
                order.Add(id);
                if (id == prefix + "legend") creationLegend = true;
            }
            if (cursor < creation.Count && creation[cursor].MatchCount < at)
                throw new InvalidOperationException("Invalid " + (wild ? "Wild" : "Classic") + " milestone seed.");
        }
        for (int i = 0; i < matches.Count; i++) {
            ApplyCreation(i);
            var match = matches[i];
            var ladder = match.Ladder;
            if (ladder?.FloorsReached == null || match.TierRewards == null)
                throw new InvalidOperationException("Missing " + (wild ? "Wild" : "Classic") + " ranked receipt.");
            var expected = ladder.FloorsReached.Select(id => prefix + id)
                .Concat(ladder.LegendReached ? new[] { prefix + "legend" } : Array.Empty<string>())
                .Where(id => rewarded.Add(id)).ToList();
            if (!expected.SequenceEqual(match.TierRewards.Select(t => t.MilestoneId)))
                throw new InvalidOperationException((wild ? "Wild" : "Classic") + " milestone receipt disagrees with the rank change.");
            foreach (var tier in match.TierRewards) {
                bool legend = tier.MilestoneId == prefix + "legend";
                bool classicLegendBack = !wild && legend && tier.Grants.Any(g => g.Kind == LocalTierGrantKind.CardBack
                    && g.Ref == LegendCardBack.ToString(CultureInfo.InvariantCulture) && g.Count == 1);
                if (!tier.FirstTime || tier.Grants.Count != (legend ? 3 : 2) + (classicLegendBack ? 1 : 0) ||
                    !tier.Grants.Any(g => g.Kind == LocalTierGrantKind.Gold && g.Ref == "gold" && g.Count == ClassicMilestoneGold) ||
                    !tier.Grants.Any(g => g.Kind == LocalTierGrantKind.Pack && g.Ref == packType && g.Count == 1) ||
                    legend && !tier.Grants.Any(g => g.Kind == LocalTierGrantKind.LegendDeck && g.Ref == prefix + "legend" && g.Count == 1))
                    throw new InvalidOperationException("Invalid " + (wild ? "Wild" : "Classic") + " milestone grant.");
                if (legend) legendMatch = match.Id;
            }
            order.AddRange(expected);
        }
        ApplyCreation(matches.Count);
        if (cursor != creation.Count)
            throw new InvalidOperationException("Invalid " + (wild ? "Wild" : "Classic") + " milestone seed.");
        var state = wild ? profile.WildLadderState : profile.ClassicLadderState;
        var deck = wild ? profile.WildLegendDeck : profile.ClassicLegendDeck;
        if (!(order.SequenceEqual(state?.FloorsRewarded ?? new List<string>()) && (legendMatch != null || creationLegend) == (deck != null)))
            throw new InvalidOperationException((wild ? "Wild" : "Classic") + " milestone history disagrees with the save.");
        if (deck != null && !deck.Legacy) {
            if (legendMatch == null || deck.MatchId != legendMatch) throw new InvalidOperationException("Invalid " + (wild ? "Wild" : "Classic") + " Legend match.");
            if (wild) LocalDecks.WildDraft(deck.DeckName, deck.Hero, deck.Cards.ToArray(), deck.Sideboards, true);
            else LocalDecks.ClassicDraft(deck.DeckName, deck.Hero, deck.Cards.ToArray(), deck.Sideboards, true, stored: true);
        }
        return true;
    }

    private static void ValidateClassicMilestones(LocalProfileData profile, List<LocalMatchRecord> matches) =>
        ValidateSideMilestones(profile, matches, wild: false);

    private static void ValidateWildMilestones(LocalProfileData profile, List<LocalMatchRecord> matches) =>
        ValidateSideMilestones(profile, matches, wild: true);

    private static List<LocalTierReward> ApplyMilestoneGrants(LocalProfileData next,
        IReadOnlyList<MilestoneTierReward> rewards, LocalMatchRecord match, LocalLegendDeck snapshot,
        string origin = "catchup:v1", string originUtc = "1970-01-01T00:00:00.0000000Z")
    {
        var receipts = new List<LocalTierReward>();
        foreach (var reward in rewards) {
            var receipt = new LocalTierReward { MilestoneId = reward.MilestoneId, FirstTime = reward.FirstTime,
                OpponentNpcId = reward.OpponentNpcId, OpponentName = reward.OpponentName };
            foreach (var grant in reward.Grants) {
                var kind = (LocalTierGrantKind)Enum.Parse(typeof(LocalTierGrantKind), grant.Kind);
                string reference = grant.Ref;
                switch (kind) {
                    case LocalTierGrantKind.Pack:
                        // match.Packs is reserved for the economy's one-pack bonus; milestone packs have their own receipt.
                        AddPacks(next, FairPackRules.Standard, grant.Count);
                        break;
                    case LocalTierGrantKind.Token:
                        switch (grant.Ref) {
                            case "COMMON": next.CardTokens.Common = checked(next.CardTokens.Common + grant.Count); break;
                            case "RARE": next.CardTokens.Rare = checked(next.CardTokens.Rare + grant.Count); break;
                            case "EPIC": next.CardTokens.Epic = checked(next.CardTokens.Epic + grant.Count); break;
                            case "LEGENDARY": next.CardTokens.Legendary = checked(next.CardTokens.Legendary + grant.Count); break;
                            default: throw new InvalidOperationException("Unknown milestone token rarity.");
                        }
                        break;
                    case LocalTierGrantKind.DeckKit:
                        next.DeckKits.Add(new LocalDeckKit { Id = "kit:" + reward.MilestoneId,
                            MilestoneId = reward.MilestoneId, GoldCap = MilestoneCatalog.V1.DeckKitGoldCap });
                        break;
                    case LocalTierGrantKind.CardBack:
                        int back = LocalShop.LadderExclusiveCardBacks.Single(pair =>
                            "cardback:ladder-" + pair.Key.ToLowerInvariant() == grant.Ref).Value;
                        reference = back.ToString(CultureInfo.InvariantCulture);
                        if (!next.OwnedCardBacks.Contains(back)) next.OwnedCardBacks.Add(back);
                        break;
                    case LocalTierGrantKind.Trophy:
                        // V10 requires both fields, even for catch-up where no historical match is known.
                        next.Trophies.Add(new LocalTrophy { Id = grant.Ref, MilestoneId = reward.MilestoneId,
                            MatchId = match?.Id ?? origin, Utc = match?.StartedUtc ?? originUtc });
                        break;
                    case LocalTierGrantKind.LegendDeck:
                        if (next.LegendDeck == null) next.LegendDeck = match == null || snapshot == null || grant.Ref == "Legacy"
                            ? new LocalLegendDeck { Legacy = true } : Clone(snapshot);
                        break;
                    case LocalTierGrantKind.Recipe:
                        if (!next.OwnedRecipes.Contains(grant.Ref)) next.OwnedRecipes.Add(grant.Ref);
                        break;
                    case LocalTierGrantKind.Challengers:
                        break;
                    default: throw new InvalidOperationException("Unknown milestone grant kind.");
                }
                // Native card-back ids make presentation a direct integer parse; recipes retain Count when already owned.
                receipt.Grants.Add(new LocalTierGrant { Kind = kind, Ref = reference, Count = grant.Count });
            }
            next.LadderState.FloorsRewarded.Add(reward.MilestoneId);
            receipts.Add(receipt);
        }
        return receipts;
    }

    // Lookups here must never throw: a match must always settle. The deck snapshot is resolved only when a
    // Legend promotion asks for it, with the same rules as ResolveDeckHero; unresolvable means a Legacy claim.
    private sealed class MatchMilestoneContext : IMilestoneContext
    {
        private readonly LocalProfileData profile;
        private readonly LocalMatchRecord match;
        private readonly LocalDeck opponent;
        private LocalLegendDeck snapshot;
        private bool resolved;
        private readonly string npcName;
        public string OpponentNpcId { get; }
        // A world NPC is named only by the world (null when unresolved), never by a legacy deck or its raw id.
        public string OpponentName => match.NpcId != null ? npcName : opponent?.Opponent ?? OpponentNpcId;
        public bool HasLegendDeckSnapshot => DeckSnapshot != null;
        public IReadOnlyList<string> ChallengersFor(string milestoneId)
        {
            var lookup = NpcChallengers;
            return (lookup == null ? null : Seam(() => lookup(milestoneId)?.Where(LocalShop.ValidId).Distinct(StringComparer.Ordinal).ToArray()))
                ?? Array.Empty<string>();
        }
        private static IEnumerable<LocalDeck> Decks => LocalDecks.ClassicStarters.Concat(LocalDecks.All).Concat(LocalDecks.TestLoaners).Concat(LocalDecks.TestOpponents)
            .Concat(LocalDecks.PlayerStarterDecks).Concat(LocalDecks.NpcDecks);

        internal MatchMilestoneContext(LocalProfileData profile, LocalMatchRecord match)
        {
            this.profile = profile; this.match = match;
            OpponentNpcId = match.NpcId ?? match.Opponent;
            opponent = Decks.FirstOrDefault(d => d.Id == match.Opponent);
            var name = NpcDisplayName;
            if (match.NpcId != null && name != null) {
                string value = Seam(() => name(match.NpcId));
                npcName = string.IsNullOrWhiteSpace(value) || value.Length > 128 || value.Any(char.IsControl) ? null : value;
            }
        }

        public LocalLegendDeck DeckSnapshot
        {
            get
            {
                if (!resolved) { snapshot = ResolveSnapshot(); resolved = true; }
                return snapshot;
            }
        }

        private LocalLegendDeck ResolveSnapshot()
        {
            string key = match.Deck;
            if (key == null) return null;
            LocalCustomDeck saved = null;
            if (key == "custom") saved = profile.CustomDecks.Count == 1 ? profile.CustomDecks[0] : null;
            else if (key.StartsWith("custom:", StringComparison.Ordinal)
                && long.TryParse(key.Substring(7), NumberStyles.None, CultureInfo.InvariantCulture, out long id))
                saved = profile.CustomDecks.FirstOrDefault(d => d.Id == id);
            if (saved != null) return new LocalLegendDeck { MatchId = match.Id, DeckName = saved.Name,
                Hero = saved.Hero, Cards = saved.Cards.ToList(), Sideboards = saved.Sideboards.Select(Clone).ToList() };
            var deck = LocalDecks.Resolve(Decks, key);
            return deck == null ? null : new LocalLegendDeck { MatchId = match.Id, DeckName = deck.Name,
                Hero = deck.Hero, Cards = deck.CardIds.ToList(), Sideboards = deck.Sideboards.Select(pair =>
                    new LocalSideboard { Source = pair.Key, Cards = pair.Value.ToList() }).ToList() };
        }

        public string ResolveOpponentRecipe()
        {
            if (opponent == null) return null;
            // shortcut: recipes have no source-deck/archetype mapping; use exact lists until the library supplies one.
            return LocalShop.Default.Recipes.FirstOrDefault(recipe => recipe.Hero == opponent.Hero
                && Sorted(Expand(recipe.Cards)).SequenceEqual(Sorted(opponent.CardIds))
                && recipe.Sideboards.Count == opponent.Sideboards.Count
                && recipe.Sideboards.All(board => opponent.Sideboards.TryGetValue(board.Owner, out var cards)
                    && Sorted(Expand(board.Cards)).SequenceEqual(Sorted(cards))))?.Id;
        }

        private static IEnumerable<string> Expand(IEnumerable<RecipeCard> rows) => rows.SelectMany(row => Enumerable.Repeat(row.Id, row.Count));
        private static IEnumerable<string> Sorted(IEnumerable<string> ids) => ids.OrderBy(id => id, StringComparer.Ordinal);
    }
}
