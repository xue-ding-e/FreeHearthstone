using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SoloStone.Server.Core;
using SoloStone.Server.Host;
using SoloStone.Server.Protocol;
using static SoloStone.Server.Protocol.ProtocolMessageTypes;
using static TestChecks;

// Focused checks for the MMR redesign: Glicko-2 projection (no floors/top-drop), placement,
// ordinary-vs-ranked isolation, historical season snapshots, and MMR-aware quick matching.
internal static class MatchmakingChecks
{
    private static ECDsa NewKey() => ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private static string Id(ECDsa key) => PlayerIdentity.Id(key);

    // Synthetic finished journal record. ArenaIndex only trusts the two-seat header and the final
    // replay row; full replay verification is covered by the engine/Challenge/Direct suites.
    private static void WriteGame(string folder, string mode, ECDsa first, ECDsa second, int? winner,
        DateTimeOffset finished, string firstName, string secondName, DateTimeOffset? recorded = null,
        string? policy = null)
    {
        Directory.CreateDirectory(folder);
        var match = Guid.NewGuid();
        var parsed = MatchModeCodec.Parse(mode);
        var header = new MatchHeader(match, parsed,
            new RulesetIdentity(RulesetIdentity.IdFor(parsed), "mmr-test", "mmr-test", 1), 1,
            new PlayerSeatSetup(Id(first), firstName, "HERO_08", []),
            new PlayerSeatSetup(Id(second), secondName, "HERO_01", []),
            "private-proof-test", [], new RoomRulesDto(), policy);
        var final = new ReplayRecord(1, 1, "synthetic-finish", 0, 1,
            new ClientActionDto { Kind = ClientActionKind.Concede },
            "sha256:" + new string('0', 64), "game_over", winner, null, recorded?.ToUnixTimeMilliseconds());
        string path = Path.Combine(folder, match.ToString("N") + ".jsonl");
        File.WriteAllText(path,
            JsonSerializer.Serialize(header, ProtocolJson.Options) + "\n" +
            JsonSerializer.Serialize(final, ProtocolJson.Options) + "\n",
            new UTF8Encoding(false));
        File.SetLastWriteTimeUtc(path, finished.UtcDateTime);
    }

    private static int Display(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
    private static bool Near(double actual, double expected, double tolerance = 0.02) => Math.Abs(actual - expected) <= tolerance;

    private static void JournalTimeChecks()
    {
        using var data = new TempDirectory("fh-rating-chronology-");
        using var key = NewKey(); using var other = NewKey();
        var start = new DateTimeOffset(2026, 2, 28, 15, 59, 59, 100, TimeSpan.Zero);
        // A backup copied these in reverse order across a Beijing month boundary.
        WriteGame(data.Path, "wild_ranked", key, other, 1, start.AddMonths(2), "A", "B", start, MatchRating.Policy);
        WriteGame(data.Path, "wild_ranked", key, other, 2, start.AddMonths(1), "A", "B", start.AddMilliseconds(600), MatchRating.Policy);
        WriteGame(data.Path, "wild_ranked", key, other, 1, start.AddMonths(3), "A", "B", start, "unknown-policy");
        WriteGame(data.Path, "wild_ranked", key, other, 1, start.AddMonths(4), "A", "B", null, MatchRating.Policy);
        double Expected()
        {
            var one = Glicko2.Update(Glicko2Rating.Initial, Glicko2Rating.Initial, 1);
            var two = Glicko2.Update(Glicko2Rating.Initial, Glicko2Rating.Initial, 0);
            return Glicko2.Update(one, two, 0).Rating;
        }
        for (int pass = 0; pass < 2; pass++)
        {
            var index = new ArenaIndex(data.Path);
            var rating = index.MatchRating("wild_ranked", Id(key));
            var row = new MatchJournal(data.Path).Standings().Single(x => x.PlayerId == Id(key));
            Check(row.Games == 2 && rating.Games == 2 && Near(row.Rating, Expected(), 1e-7) &&
                Near(rating.Rating, row.Rating, 1e-7), "rating version, subsecond order and operator parity");
            var view = index.For(Id(key), "2026-02");
            Check(view.History.Length == 2 && view.History.All(g => g.EndedUtc == start.ToUnixTimeSeconds()),
                "the month and public UTC seconds come from the authoritative settlement");
            foreach (var file in Directory.EnumerateFiles(data.Path, "*.jsonl"))
                File.SetLastWriteTimeUtc(file, start.AddMonths(6).UtcDateTime);
        }
        Console.WriteLine("PASS settlement version/time survive journal migration, preserve order and reject incomplete or unknown policies");
    }

    private static void QueueWindowChecks()
    {
        // Pure formulas: base = clamp(1.25*RD,80,450), growth 12/s, cap 700.
        Check(Near(QueueWindows.BaseWindow(50), 80) && Near(QueueWindows.BaseWindow(80), 100) &&
            Near(QueueWindows.BaseWindow(350), 437.5) && Near(QueueWindows.BaseWindow(400), 450), "base window formula");
        Check(Near(QueueWindows.WindowAt(80, 0), 100) && Near(QueueWindows.WindowAt(80, 10), 220) &&
            Near(QueueWindows.WindowAt(80, 100), 700) && Near(QueueWindows.WindowAt(200, -5), 250), "wait window formula");
        var provisionalLate = new QueueCandidate(1500, 350, true, 8, 1);
        var provisionalEarly = new QueueCandidate(1500, 350, true, 7.9, 2);
        var placed = new QueueCandidate(1500, 80, false, 0, 3);
        Check(QueueWindows.Accepts(provisionalLate, provisionalLate with { Order = 2 }) &&
            QueueWindows.Accepts(placed, placed with { Order = 4 }), "same placement state accepts equal ratings");
        Check(!QueueWindows.Accepts(provisionalEarly, placed) && !QueueWindows.Accepts(placed, provisionalEarly),
            "mixed provisional/placed is gated on the provisional player's 8s wait");
        Check(QueueWindows.Accepts(provisionalLate, placed) && QueueWindows.Accepts(placed, provisionalLate),
            "mixed fallback opens at 8s when both rating windows accept");
        Check(!QueueWindows.Accepts(placed, placed with { Rating = 1399, Order = 4 }) &&
            QueueWindows.Accepts(placed, placed with { Rating = 1400, Order = 4 }), "both rating windows must accept the gap");
        Check(!QueueWindows.Accepts(placed, placed with { Rating = 1419, Deviation = 50, Order = 4 }) &&
            QueueWindows.Accepts(placed, placed with { Rating = 1420, Deviation = 50, Order = 4 }),
            "small-RD player keeps a narrow 80-point window");
        Check(QueueWindows.WaitGrowthPerSecond == 12 && QueueWindows.MaxWindow == 700 &&
            QueueWindows.PlacementFallbackSeconds == 8, "documented queue constants");
        // The old star ledger must be gone from every public/operator shape.
        Check(typeof(ArenaRankDto).GetProperty("Stars") == null && typeof(RankLine).GetProperty("Stars") == null &&
            typeof(ArenaSummaryDto).GetProperty("Stars") == null, "stars are removed from ranked DTOs");
        Console.WriteLine("PASS MMR queue windows, mixed provisional fallback and no-star DTOs");
    }

    private static void SyntheticLadderChecks()
    {
        using var ladderFolder = new TempDirectory("solostone-mmr-ladder-");
        using var hKey = NewKey(); using var mKey = NewKey(); using var lKey = NewKey();
        using var dhKey = NewKey(); using var dmKey = NewKey(); using var dlKey = NewKey();
        string h = Id(hKey), m = Id(mKey), l = Id(lKey);
        DateTimeOffset t = DateTimeOffset.UtcNow.AddMinutes(-20);
        DateTimeOffset Next() => t = t.AddSeconds(2);
        // H 20-0, M 10-0, L 0-10 against separate dummies: all placed with known distinct MMRs.
        for (int i = 0; i < 20; i++) WriteGame(ladderFolder.Path, "standard_ranked", hKey, dhKey, 1, Next(), "H", "dummyH");
        for (int i = 0; i < 10; i++) WriteGame(ladderFolder.Path, "standard_ranked", mKey, dmKey, 1, Next(), "M", "dummyM");
        for (int i = 0; i < 10; i++) WriteGame(ladderFolder.Path, "standard_ranked", dlKey, lKey, 1, Next(), "dummyL", "L");
        var index = new ArenaIndex(ladderFolder.Path);
        var h0 = index.MatchRating("standard_ranked", h);
        var m0 = index.MatchRating("standard_ranked", m);
        var l0 = index.MatchRating("standard_ranked", l);
        Check(Near(h0.Rating, 1889.321448) && Near(h0.RatingDeviation, 181.69796) && h0.Games == 20 && !h0.Provisional,
            $"H seeded rating {h0.Rating}/{h0.RatingDeviation}/{h0.Games}");
        Check(Near(m0.Rating, 1841.972962) && m0.Games == 10 && !m0.Provisional, "M seeded rating");
        Check(Near(l0.Rating, 1158.027038) && l0.Games == 10 && !l0.Provisional, "L seeded rating");
        var hView = index.For(h, "all");
        var hRow0 = hView.Ranks.Single(r => r.Self);
        Check(hRow0.Rank == 1 && hRow0.Rating == Display(h0.Rating) && hRow0.Wins == 20 && hRow0.Losses == 0 &&
            hRow0.RatingDeviation == Display(h0.RatingDeviation) && hView.Ranks.All(r => r.Mode == "standard_ranked") &&
            hView.Unranked is { Length: 0 } && hView.Placements is { Length: 0 }, "placed top player projection");
        Check(hView.Ranks.Zip(hView.Ranks.Skip(1)).All(pair => pair.First.Rating >= pair.Second.Rating),
            "ranked ladder sorted by MMR descending");
        var hJson = JsonSerializer.Serialize(hView, ProtocolJson.Options);
        Check(!hJson.Contains("\"stars\"", StringComparison.Ordinal) && !hJson.Contains("private_proof", StringComparison.Ordinal),
            "summary JSON has no stars or private fields");
        var standings0 = new MatchJournal(ladderFolder.Path).Standings();
        var opH0 = standings0.Single(r => r.PlayerId == h);
        Check(Math.Abs(opH0.Rating - h0.Rating) < 1e-9 && opH0.Wins == 20 && opH0.Games == 20 && !opH0.Provisional &&
            standings0.Select(r => r.Rating).SequenceEqual(standings0.Select(r => r.Rating).OrderDescending()),
            "operator standings use the same precise Glicko MMR and order");

        // No floor, no protection: the top player loses to the lowest-rated placed player three
        // times. Every loss lower MMR, and the top player falls below both peers. Nothing clamps.
        double previous = h0.Rating;
        for (int loss = 1; loss <= 3; loss++)
        {
            WriteGame(ladderFolder.Path, "standard_ranked", lKey, hKey, 1, Next(), "L", "H");
            index = new ArenaIndex(ladderFolder.Path);
            var now = index.MatchRating("standard_ranked", h);
            Check(now.Rating < previous - 1.0, $"top player loss {loss} must lower MMR: {previous:F3} -> {now.Rating:F3}");
            previous = now.Rating;
        }
        var hAfter = index.MatchRating("standard_ranked", h);
        var lAfter = index.MatchRating("standard_ranked", l);
        Check(Near(hAfter.Rating, 1530.5980, 0.2) || hAfter.Rating < 1600, $"top player dropped to {hAfter.Rating:F3}");
        Check(lAfter.Rating > l0.Rating + 300, $"low player rose after upset wins: {l0.Rating:F3} -> {lAfter.Rating:F3}");
        Check(hAfter.Rating > 1500 && hAfter.Games == 23 && !hAfter.Provisional, "no artificial floor or reset after losses");
        var hViewAfter = index.For(h, "all");
        var hRowAfter = hViewAfter.Ranks.Single(r => r.Self);
        int mRank = index.For(m, "all").Ranks.Single(r => r.Self).Rank;
        int lRank = index.For(l, "all").Ranks.Single(r => r.Self).Rank;
        Check(hRowAfter.Rank > hRow0.Rank && hRowAfter.Rank > mRank && hRowAfter.Rank > lRank,
            $"top player rank must drop below peers (was {hRow0.Rank}, now {hRowAfter.Rank}; M {mRank}, L {lRank})");
        Check(hRowAfter.Rating == Display(hAfter.Rating) && hRowAfter.Wins == 20 && hRowAfter.Losses == 3 && hRowAfter.Streak == 0,
            "ladder row reflects losses, MMR and broken streak");
        var opAfter = new MatchJournal(ladderFolder.Path).Standings();
        Check(Math.Abs(opAfter.Single(r => r.PlayerId == h).Rating - hAfter.Rating) < 1e-9 &&
            opAfter.Single(r => r.PlayerId == h).Losses == 3, "operator MMR follows the same losses");
        Console.WriteLine("PASS Glicko-2 synthetic ladder: placement, top player falls, no floor, operator parity");

        // Placement boundary: 9/8-game players stay off the ladder with progress; one real game
        // between them places the winner and leaves the loser at 9/10. Normal stats never mix in.
        using var placeFolder = new TempDirectory("solostone-mmr-placement-");
        using var aKey = NewKey(); using var bKey = NewKey(); using var cKey = NewKey();
        using var daKey = NewKey(); using var dbKey = NewKey(); using var dcKey = NewKey();
        string a = Id(aKey), b = Id(bKey), c = Id(cKey);
        DateTimeOffset p = DateTimeOffset.UtcNow.AddMinutes(-15);
        DateTimeOffset NextP() => p = p.AddSeconds(2);
        for (int i = 0; i < 9; i++) WriteGame(placeFolder.Path, "standard_ranked", aKey, daKey, 1, NextP(), "A", "dummyA");
        for (int i = 0; i < 8; i++) WriteGame(placeFolder.Path, "standard_ranked", bKey, dbKey, 1, NextP(), "B", "dummyB");
        for (int i = 0; i < 10; i++) WriteGame(placeFolder.Path, "standard_ranked", cKey, dcKey, 1, NextP(), "C", "dummyC");
        var place = new ArenaIndex(placeFolder.Path);
        var aBefore = place.MatchRating("standard_ranked", a);
        var bBefore = place.MatchRating("standard_ranked", b);
        var cBefore = place.MatchRating("standard_ranked", c);
        Check(aBefore.Games == 9 && aBefore.Provisional && bBefore.Games == 8 && bBefore.Provisional &&
            cBefore.Games == 10 && !cBefore.Provisional, "seeded placement counts");
        var aView = place.For(a, "all");
        var bView = place.For(b, "all");
        Check(aView.Ranks.All(r => !r.Self) && bView.Ranks.All(r => !r.Self) &&
            aView.Placements is [{ Mode: "standard_ranked", Games: 9, Required: 10 }] &&
            bView.Placements is [{ Mode: "standard_ranked", Games: 8, Required: 10 }],
            "9 and 8 game players are provisional with their own progress only");
        Check(place.For(c, "all").Ranks.Any(r => r.Self) && place.For(c, "all").Placements is { Length: 0 },
            "10-game player is placed with no placement progress");
        WriteGame(placeFolder.Path, "standard_ranked", aKey, bKey, 1, NextP(), "A", "B");
        var placed = new ArenaIndex(placeFolder.Path);
        var aAfter = placed.MatchRating("standard_ranked", a);
        var bAfter = placed.MatchRating("standard_ranked", b);
        Check(aAfter.Games == 10 && !aAfter.Provisional && bAfter.Games == 9 && bAfter.Provisional &&
            aAfter.Rating > aBefore.Rating && bAfter.Rating < bBefore.Rating,
            "one ranked game crosses A's placement and lowers B without placing B");
        var aSelf = placed.For(a, "all").Ranks.Single(r => r.Self);
        Check(aSelf.Rank == 1 && aSelf.Rating > Display(cBefore.Rating) && aSelf.Wins == 10 && aSelf.Losses == 0 &&
            placed.For(a, "all").Placements is { Length: 0 }, "newly placed winner enters above C and leaves placements");
        var bAfterView = placed.For(b, "all");
        Check(bAfterView.Ranks.All(r => !r.Self) && bAfterView.Placements is [{ Mode: "standard_ranked", Games: 9, Required: 10 }],
            "loser stays provisional at 9/10");
        Console.WriteLine("PASS placement boundary, no skip, ranked losses lower MMR");

        // Ordinary mode: its hidden Glicko pool is entirely separate from the ranked ladder.
        using var casualFolder = new TempDirectory("solostone-mmr-casual-");
        using var xKey = NewKey(); using var yKey = NewKey(); using var dKey = NewKey();
        string x = Id(xKey), y = Id(yKey);
        DateTimeOffset q = DateTimeOffset.UtcNow.AddMinutes(-10);
        for (int i = 0; i < 20; i++) WriteGame(casualFolder.Path, "standard_casual", xKey, dKey, 1, q = q.AddSeconds(2), "X", "dummy");
        var casual = new ArenaIndex(casualFolder.Path);
        var hidden = casual.MatchRating("standard_casual", x);
        var rankedX = casual.MatchRating("standard_ranked", x);
        Check(Near(hidden.Rating, 1889.321448) && hidden.Games == 20 && !hidden.Provisional &&
            Near(rankedX.Rating, 1500) && rankedX.Games == 0 && rankedX.Provisional, "casual and ranked pools never cross-update");
        var xView = casual.For(x, "all");
        Check(xView.Ranks is { Length: 0 } && xView.Placements is { Length: 0 } &&
            xView.Unranked is [{ Mode: "standard_casual", Wins: 20, Losses: 0, Ties: 0, Streak: 20 }],
            "normal games appear only in the player's unranked record");
        Check(casual.For(y, "all") is { Ranks.Length: 0, Unranked.Length: 0, History.Length: 0 },
            "another player cannot read normal stats");
        Check(new MatchJournal(casualFolder.Path).Standings().Count == 0, "normal games never enter operator standings");
        Console.WriteLine("PASS normal matching keeps a separate hidden pool and no ranking row");

        // Persistent MMR + monthly activity snapshot: previous-month games build placement; a
        // current-month win carries MMR forward; monthly rows only count that month's games.
        using var seasonFolder = new TempDirectory("solostone-mmr-season-");
        using var sA = NewKey(); using var sB = NewKey(); using var sC = NewKey();
        string sa = Id(sA), sb = Id(sB), sc = Id(sC);
        var nowBj = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8));
        var previousBj = nowBj.AddMonths(-1);
        string previousPeriod = previousBj.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        string currentPeriod = nowBj.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var previousStart = new DateTimeOffset(previousBj.Year, previousBj.Month, 10, 12, 0, 0, TimeSpan.FromHours(8)).ToUniversalTime();
        DateTimeOffset prevWhen = previousStart;
        for (int i = 0; i < 10; i++) WriteGame(seasonFolder.Path, "standard_ranked", sA, sB, 1, prevWhen = prevWhen.AddSeconds(2), "A", "B");
        WriteGame(seasonFolder.Path, "standard_ranked", sA, sC, 1, DateTimeOffset.UtcNow.AddSeconds(30), "A", "C");
        var season = new ArenaIndex(seasonFolder.Path);
        var prevView = season.For(sa, previousPeriod);
        var prevRow = prevView.Ranks.Single(r => r.Self);
        var prevB = prevView.Ranks.Single(r => r.Name == "B");
        Check(prevView.Ranks.Length == 2 && prevRow.Rank == 1 && Near(prevRow.Rating, 1842, 1.0) &&
            prevRow.Wins == 10 && prevRow.Losses == 0 && Near(prevB.Rating, 1158, 1.0) &&
            prevView.History.Length == 10 && prevView.Participants == 2 && prevView.Placements is { Length: 0 },
            "previous-month snapshot keeps that month's MMR, rows and history");
        var currentView = season.For(sa, currentPeriod);
        var currentRow = currentView.Ranks.Single(r => r.Self);
        Check(currentView.Ranks.Length == 1 && currentRow.Rank == 1 && currentRow.Wins == 1 && currentRow.Losses == 0 &&
            currentRow.Rating > prevRow.Rating && currentView.History.Length == 1 && currentView.Participants == 2 &&
            currentView.Ranks.All(r => r.Name != "B"), "current month carries MMR, lists active placed players only");
        var cView = season.For(sc, currentPeriod);
        Check(cView.Ranks.All(r => !r.Self) && cView.Placements is [{ Mode: "standard_ranked", Games: 1, Required: 10 }],
            "provisional current player is absent from ladder with 1/10 progress");
        var bCurrent = season.For(sb, currentPeriod);
        Check(bCurrent.Ranks.All(r => !r.Self) && bCurrent.Placements is { Length: 0 } && bCurrent.History.Length == 0,
            "inactive placed player is delisted from this month without losing placement");
        var allView = season.For(sa, "all");
        var allRow = allView.Ranks.Single(r => r.Self);
        Check(allRow.Rating == currentRow.Rating && allRow.Wins == 11 && allRow.Losses == 0 &&
            allView.Ranks.Any(r => r.Name == "B" && r.Wins == 0 && r.Losses == 10 && Near(r.Rating, 1158, 1.0)) &&
            allView.Placements is { Length: 0 } && allView.Participants == 3,
            "all-time view carries MMR across months and combines activity; no monthly reset");
        string twoBack = nowBj.AddMonths(-2).ToString("yyyy-MM", CultureInfo.InvariantCulture);
        try { season.For(sa, twoBack); Check(false, "unknown historical season must be rejected"); }
        catch (MatchException ex) { Check(ex.Code == "invalid_season", "invalid historical season code"); }
        Console.WriteLine("PASS persistent MMR, monthly snapshots, activity delisting and placement as-of cutoff");
    }

    private static async Task WithServer(string folder, Func<GameServer, IPEndPoint, CancellationToken, Task> body)
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        using var host = new GameServer(new(IPAddress.Loopback, 0, folder));
        var endpoint = host.Start();
        var pump = host.RunAsync(cancel.Token);
        try { await body(host, endpoint, cancel.Token); }
        finally
        {
            cancel.Cancel();
            try { await pump; } catch (OperationCanceledException) { }
        }
    }

    private static async Task<MatchClient> Join(GameServer host, IPEndPoint endpoint, ECDsa key, string name, CancellationToken ct)
    {
        var player = await MatchClient.ConnectAsync(endpoint, host.Rulesets, ct, PlayerIdentity.AssignmentClient);
        try
        {
            await player.SendAsync(IdentityNonce, new { }, ct);
            var nonce = (await Expect(player, IdentityNonce, ct)).Read<IdentityNonceDto>();
            await player.SendAsync(IdentifyPlayer, PlayerIdentity.Sign(key, nonce, name), ct);
            await Expect(player, PlayerRoster, ct);
            return player;
        }
        catch { await player.DisposeAsync(); throw; }
    }

    private static async Task<QueueStateDto> Queue(MatchClient player, string mode, bool join, string expected, CancellationToken ct)
    {
        await player.SendAsync(ArenaQueue, new QueueRequestDto(mode, join), ct);
        var state = (await Expect(player, ArenaQueue, ct)).Read<QueueStateDto>();
        Check(state.Status == expected && state.Queued == (expected == "queued") && state.Mode == mode,
            $"queue {mode}/{join}: expected {expected}, got {state.Status}/{state.Mode}");
        return state;
    }

    private static async Task Decline(MatchClient a, MatchClient b, ChallengeNoticeDto notice, CancellationToken ct)
    {
        // Receiver declining is the cleanest teardown: both get the same declined notice.
        await b.SendAsync(AnswerChallenge, new ChallengeAnswerDto(notice.Id, false), ct);
        foreach (var player in new[] { a, b })
            Check((await Expect(player, ChallengeEnded, ct)).Read<ChallengeEndDto>().Reason == "declined", "declined teardown");
    }

    // Closest eligible candidate wins over FIFO: H waits, far L joins and stays queued, then M
    // joins and must pick H (47 points away) rather than older L (684 away). L gets no notice.
    private static async Task ClosestCandidateChecks()
    {
        using var folder = new TempDirectory("solostone-mmr-pick-");
        using var hk = NewKey(); using var mk = NewKey(); using var lk = NewKey();
        using var dh = NewKey(); using var dm = NewKey(); using var dl = NewKey();
        DateTimeOffset t = DateTimeOffset.UtcNow.AddMinutes(-5);
        for (int i = 0; i < 20; i++) WriteGame(folder.Path, "standard_ranked", hk, dh, 1, t = t.AddSeconds(2), "H", "dummyH");
        for (int i = 0; i < 10; i++) WriteGame(folder.Path, "standard_ranked", mk, dm, 1, t = t.AddSeconds(2), "M", "dummyM");
        for (int i = 0; i < 10; i++) WriteGame(folder.Path, "standard_ranked", dl, lk, 1, t = t.AddSeconds(2), "dummyL", "L");
        await WithServer(folder.Path, async (host, endpoint, ct) =>
        {
            await using var h = await Join(host, endpoint, hk, "H", ct);
            await using var l = await Join(host, endpoint, lk, "L", ct);
            await using var m = await Join(host, endpoint, mk, "M", ct);
            await Queue(h, "standard_ranked", true, "queued", ct);
            await Queue(l, "standard_ranked", true, "queued", ct);
            await Queue(m, "standard_ranked", true, "matched", ct);
            var hMatched = (await Expect(h, ArenaQueue, ct)).Read<QueueStateDto>();
            Check(hMatched.Status == "matched" && !hMatched.Queued, "waiting H is matched when M joins");
            var hNotice = (await Expect(h, ChallengeNotice, ct)).Read<ChallengeNoticeDto>();
            var mNotice = (await Expect(m, ChallengeNotice, ct)).Read<ChallengeNoticeDto>();
            Check(hNotice.Id == mNotice.Id && hNotice.Assigned && hNotice.From.Name == "H" && hNotice.To.Name == "M" &&
                mNotice.From.Name == "H" && mNotice.To.Name == "M", "M paired with closest H, not older far L");
            // L is still waiting: a duplicate join returns queued rather than challenge_pending.
            await Queue(l, "standard_ranked", true, "queued", ct);
            await Queue(l, "standard_ranked", false, "cancelled", ct);
            await Decline(h, m, hNotice, ct);
        });
        Console.WriteLine("PASS MMR proximity picks closest eligible candidate and leaves far older waiter queued");
    }

    // Wait-time widening actually runs from the periodic sweeper (no third join required). A
    // 6-loss player (1194.46, RD 217.46, base 271.82) is 305.54 away from a fresh 1500 player;
    // both accept only after ~2.8s, when the sweeper pairs them unsolicited.
    private static async Task WindowWideningChecks()
    {
        using var folder = new TempDirectory("solostone-mmr-widen-");
        using var weakKey = NewKey(); using var freshKey = NewKey(); using var dummyKey = NewKey();
        DateTimeOffset t = DateTimeOffset.UtcNow.AddMinutes(-5);
        for (int i = 0; i < 6; i++) WriteGame(folder.Path, "standard_ranked", dummyKey, weakKey, 1, t = t.AddSeconds(2), "dummy", "Weak");
        var seed = new ArenaIndex(folder.Path);
        var weakRating = seed.MatchRating("standard_ranked", Id(weakKey));
        Check(Near(weakRating.Rating, 1194.46, 0.2) && Near(weakRating.RatingDeviation, 217.46, 0.2) &&
            weakRating.Games == 6 && weakRating.Provisional, "weak seed rating");
        await WithServer(folder.Path, async (host, endpoint, ct) =>
        {
            await using var weak = await Join(host, endpoint, weakKey, "Weak", ct);
            await using var fresh = await Join(host, endpoint, freshKey, "Fresh", ct);
            await Queue(weak, "standard_ranked", true, "queued", ct);
            await Queue(fresh, "standard_ranked", true, "queued", ct);
            // Both are provisional; neither is paired at t=0 because the gap exceeds the narrower
            // window. The next messages must arrive from the periodic sweeper after it widens.
            var weakMatched = (await Expect(weak, ArenaQueue, ct)).Read<QueueStateDto>();
            var freshMatched = (await Expect(fresh, ArenaQueue, ct)).Read<QueueStateDto>();
            Check(weakMatched.Status == "matched" && freshMatched.Status == "matched", "sweeper pairs widened window");
            var weakNotice = (await Expect(weak, ChallengeNotice, ct)).Read<ChallengeNoticeDto>();
            var freshNotice = (await Expect(fresh, ChallengeNotice, ct)).Read<ChallengeNoticeDto>();
            Check(weakNotice.Id == freshNotice.Id && weakNotice.From.Name == "Weak" && weakNotice.To.Name == "Fresh",
                "widened pair joins the original waiter with the newcomer");
            await Decline(weak, fresh, weakNotice, ct);
        });
        Console.WriteLine("PASS periodic sweeper widens MMR window without needing another arrival");
    }

    // Provisional vs placed: rating gap fits both windows immediately, but the mixed pair must
    // wait for the provisional player's own 8s eligibility. P (10-0, 1841.97) joins first; Q
    // (1-0, 1662.31) joins second and must stay queued until Q's wait reaches 8s.
    private static async Task PlacementFallbackChecks()
    {
        using var folder = new TempDirectory("solostone-mmr-fallback-");
        using var pKey = NewKey(); using var qKey = NewKey(); using var dpKey = NewKey(); using var dqKey = NewKey();
        DateTimeOffset t = DateTimeOffset.UtcNow.AddMinutes(-5);
        for (int i = 0; i < 10; i++) WriteGame(folder.Path, "standard_ranked", pKey, dpKey, 1, t = t.AddSeconds(2), "P", "dummyP");
        WriteGame(folder.Path, "standard_ranked", qKey, dqKey, 1, t = t.AddSeconds(2), "Q", "dummyQ");
        var seed = new ArenaIndex(folder.Path);
        var pSeed = seed.MatchRating("standard_ranked", Id(pKey));
        var qSeed = seed.MatchRating("standard_ranked", Id(qKey));
        Check(!pSeed.Provisional && pSeed.Games == 10 && qSeed.Provisional && qSeed.Games == 1 &&
            Math.Abs(pSeed.Rating - qSeed.Rating) < Math.Min(QueueWindows.BaseWindow(pSeed.RatingDeviation), QueueWindows.BaseWindow(qSeed.RatingDeviation)),
            "seed pair is inside both rating windows, differing only in placement state");
        await WithServer(folder.Path, async (host, endpoint, ct) =>
        {
            await using var q = await Join(host, endpoint, qKey, "Q", ct);
            await using var p = await Join(host, endpoint, pKey, "P", ct);
            await Queue(q, "standard_ranked", true, "queued", ct);
            await Queue(p, "standard_ranked", true, "queued", ct);
            // P's join reply is queued: the mixed pair was not allowed before Q's 8s wait.
            var qMatched = (await Expect(q, ArenaQueue, ct)).Read<QueueStateDto>();
            var pMatched = (await Expect(p, ArenaQueue, ct)).Read<QueueStateDto>();
            Check(qMatched.Status == "matched" && pMatched.Status == "matched", "provisional fallback pairs when wait reaches 8s");
            var qNotice = (await Expect(q, ChallengeNotice, ct)).Read<ChallengeNoticeDto>();
            var pNotice = (await Expect(p, ChallengeNotice, ct)).Read<ChallengeNoticeDto>();
            Check(qNotice.Id == pNotice.Id && qNotice.From.Name == "Q" && qNotice.To.Name == "P",
                "fallback sent to provisional original waiter and placed joiner");
            await Decline(q, p, qNotice, ct);
        });
        Console.WriteLine("PASS provisional-vs-placed waits for 8s fallback then pairs through sweeper");
    }

    // Normal queue uses the hidden casual rating; ranked queue uses ranked MMR. A has 20 casual
    // wins (1889.32, RD181.7), so a fresh B is 389.32 away: outside A's 227.12 base window and it
    // must stay queued in normal mode. In ranked mode both are unrated at 1500 and pair instantly.
    private static async Task ModePoolIsolationChecks()
    {
        using var folder = new TempDirectory("solostone-mmr-pools-");
        using var aKey = NewKey(); using var bKey = NewKey(); using var dKey = NewKey();
        DateTimeOffset t = DateTimeOffset.UtcNow.AddMinutes(-5);
        for (int i = 0; i < 20; i++) WriteGame(folder.Path, "standard_casual", aKey, dKey, 1, t = t.AddSeconds(2), "A", "dummy");
        var seed = new ArenaIndex(folder.Path);
        var casualA = seed.MatchRating("standard_casual", Id(aKey));
        var rankedA = seed.MatchRating("standard_ranked", Id(aKey));
        Check(Near(casualA.Rating, 1889.32, 0.1) && casualA.Games == 20 &&
            Near(rankedA.Rating, 1500) && rankedA.Games == 0, "seed casual vs ranked pools");
        await WithServer(folder.Path, async (host, endpoint, ct) =>
        {
            await using var a = await Join(host, endpoint, aKey, "A", ct);
            await using var b = await Join(host, endpoint, bKey, "B", ct);
            await Queue(a, "standard_casual", true, "queued", ct);
            await Queue(b, "standard_casual", true, "queued", ct);
            await Queue(b, "standard_casual", true, "queued", ct); // still waiting: hidden MMR gap too wide at t=0
            await Queue(a, "standard_casual", false, "cancelled", ct);
            await Queue(b, "standard_casual", false, "cancelled", ct);
            // Ranked pool: A's casual history must not affect ranked matching; both start 1500 provisional.
            await Queue(a, "standard_ranked", true, "queued", ct);
            await Queue(b, "standard_ranked", true, "matched", ct);
            var aMatched = (await Expect(a, ArenaQueue, ct)).Read<QueueStateDto>();
            Check(aMatched.Status == "matched", "ranked queue pairs A using ranked pool, not casual rating");
            var aNotice = (await Expect(a, ChallengeNotice, ct)).Read<ChallengeNoticeDto>();
            var bNotice = (await Expect(b, ChallengeNotice, ct)).Read<ChallengeNoticeDto>();
            Check(aNotice.Id == bNotice.Id && aNotice.Mode == "standard_ranked", "ranked pair notice uses ranked mode");
            await Decline(a, b, aNotice, ct);
            // Cancel messages for the casual waiters may have been interleaved before this point;
            // read them now in the order that matches each sender's request stream.
        });
        // Fresh index after queues: only the synthetic casual history exists; no ranked row/rating was created.
        var after = new ArenaIndex(folder.Path);
        var aAgain = after.MatchRating("standard_casual", Id(aKey));
        Check(Near(aAgain.Rating, casualA.Rating, 0.001) && after.For(Id(aKey), "all").Ranks.Length == 0 &&
            after.For(Id(aKey), "all").Unranked is [{ Mode: "standard_casual", Wins: 20 }],
            "queueing, cancelling and declining never mutate ratings or create ranked rows");
        Console.WriteLine("PASS normal queue uses hidden casual pool; ranked queue uses ranked pool; no state mutation without settlement");
    }

    private static async Task WildCasualChecks()
    {
        using var folder = new TempDirectory("solostone-wild-casual-");
        using var first = NewKey(); using var second = NewKey();
        var when = DateTimeOffset.UtcNow.AddMinutes(-1);
        WriteGame(folder.Path, "wild_casual", first, second, 1, when, "A", "B");
        WriteGame(folder.Path, "wild_casual", first, second, null, when.AddSeconds(5), "A", "B");
        var index = new ArenaIndex(folder.Path);
        string me = Id(first);
        var casual = index.MatchRating("wild_casual", me);
        Check(casual.Games == 2 && casual.Rating > 1500 && !casual.Provisional, "Wild casual has its own hidden MMR");
        Check(new[] { "wild_ranked", "standard_ranked", "standard_casual" }.All(mode =>
            index.MatchRating(mode, me).Games == 0), "Wild casual leaves all other pools untouched");
        var summary = index.For(me, "all");
        Check(summary.Unranked is [{ Mode: "wild_casual", Wins: 1, Losses: 0, Ties: 1 }] &&
            summary.History.Length == 2 && summary.History.All(h => h.Mode == "wild_casual") &&
            summary.Ranks.Length == 0 && summary.Placements is { Length: 0 } &&
            new MatchJournal(folder.Path).Standings().Count == 0, "Wild casual is history, never a player or operator rank");
        await WithServer(folder.Path, async (server, endpoint, ct) =>
        {
            await using var a = await Join(server, endpoint, first, "A", ct);
            await using var b = await Join(server, endpoint, second, "B", ct);
            await a.SendAsync(ArenaSummary, new ArenaQueryDto("all", 1), ct);
            var wire = (await Expect(a, ArenaSummary, ct)).Read<ArenaSummaryDto>();
            Check(wire.Unranked is [{ Mode: "wild_casual", Wins: 1, Ties: 1 }] && wire.Ranks.Length == 0,
                "Wild casual personal history survives protocol validation");
            await Queue(a, "wild_casual", true, "queued", ct);
            await Queue(b, "wild_ranked", true, "queued", ct);
            await Queue(b, "wild_ranked", false, "cancelled", ct);
            await Queue(b, "wild_casual", true, "matched", ct);
            var joined = (await Expect(a, ArenaQueue, ct)).Read<QueueStateDto>();
            var offer = (await Expect(a, ChallengeNotice, ct)).Read<ChallengeNoticeDto>();
            var peer = (await Expect(b, ChallengeNotice, ct)).Read<ChallengeNoticeDto>();
            Check(joined.Mode == "wild_casual" && joined.Status == "matched" && offer.Mode == "wild_casual" &&
                offer.RulesetId == RulesetIdentity.Wild && peer.Id == offer.Id, "separate queue shares the Wild rule set");
            await Decline(a, b, offer, ct);
        });
        Check(new ArenaIndex(folder.Path).MatchRating("wild_casual", me) == casual, "decline must not mutate an MMR");
        Console.WriteLine("PASS Wild casual: separate queue, hidden rating, private history and zero ranked changes");
    }

    internal static async Task Run()
    {
        QueueWindowChecks();
        JournalTimeChecks();
        SyntheticLadderChecks();
        await ClosestCandidateChecks();
        await WindowWideningChecks();
        await PlacementFallbackChecks();
        await ModePoolIsolationChecks();
        await WildCasualChecks();
        Console.WriteLine("MATCHMAKING_TESTS PASS MMR proximity, sweeper widening, placement fallback and unranked isolation");
    }

    private sealed class TempDirectory : IDisposable
    {
        internal string Path { get; }
        private readonly DirectoryInfo info;
        internal TempDirectory(string prefix)
        {
            info = Directory.CreateTempSubdirectory(prefix);
            Path = info.FullName;
        }
        public void Dispose()
        {
            try { info.Delete(true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
