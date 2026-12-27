using System.Globalization;
using System.Text.Json;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using MatchRatingState = SoloStone.Server.Core.MatchRating;

namespace SoloStone.Server.Host;

// Partitioned by this GameServer's journal. No administrative HTTP endpoint is exposed.
// Only public, already finished matches with two device identities enter the projection.
//
// Ladder model (see docs/handbook/MATCHMAKING.md): persistent Glicko-2 MMR derived deterministically
// from the append-only MatchJournal. Every valid finished game in a mode updates both seats, in
// chronological (When, MatchId) order; each mode is its own pool, so ranked and unranked never
// cross-update, and state carries across Beijing calendar months (no monthly MMR reset).
//
// A `yyyy-MM` period is a historical activity snapshot: ratings are computed from all games with a
// finish time up to the end of that Beijing month, while Wins/Losses/Ties/Streak and the active
// player set only count games finished in that month. "all" is everything as of now. There is no
// star ledger, no tier floor, no loss protection and no bonus stars: ranking is ordinal by MMR.
internal sealed partial class ArenaIndex : IMatchLog
{
    private sealed record Player(string Key, string Name, string Hero);
    private sealed record Played(Guid Match, long When, string Season, string Mode, Player A, Player B,
        int? Winner, string Reason, SeriesStamp? Series = null);
    // Persistent per-(mode, player) Glicko-2 state plus the all-time games played in that mode.
    private sealed record Tally(Glicko2Rating Rating, int Games);
    private sealed class Row
    {
        public required Player Player;
        public int Wins, Losses, Ties, Streak;
        public void Add(Player player, int outcome)
        {
            Player = player;
            if (outcome > 0) Wins++; else if (outcome < 0) Losses++; else Ties++;
            Streak = outcome > 0 ? Streak + 1 : 0;
        }
    }

    private const int TopLimit = 100;
    private readonly MatchJournal? journal;
    private readonly object sync = new();
    private readonly Dictionary<Guid, Played> games = [];
    private long revision;
    private sealed record Table(string[] Periods, ArenaRankDto[] Top, Dictionary<string, ArenaRankDto[]> Own,
        Dictionary<string, ArenaUnrankedDto[]> Unranked, Dictionary<string, ArenaPlacementDto[]> Placements,
        Dictionary<string, ArenaHistoryDto[]> History, int Players, long Time);
    private readonly Dictionary<string, Table> cache = new(StringComparer.Ordinal);
    // Current (as-of-now) Glicko-2 state for every mode, derived from `games` at `ratingsRevision`.
    private Dictionary<(string Mode, string Key), Tally>? ratings;
    private long ratingsRevision = -1;

    public ArenaIndex(string? path)
    {
        if (path == null) return;
        journal = new MatchJournal(path);
        foreach (var file in Directory.EnumerateFiles(path, "*.jsonl"))
        {
            // Ignore unfinished, unrelated or damaged records. A broken file should not stop
            // the listener or change an otherwise valid match during a restart.
            try
            {
                var info = new FileInfo(file);
                if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out var key) ||
                    (info.Attributes & FileAttributes.ReparsePoint) != 0 || info.Length is <= 0 or > 67108864) continue;
                using var input = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
                var header = JsonSerializer.Deserialize<MatchHeader>(input.ReadLine() ?? "", ProtocolJson.Options);
                if (header == null || key != header.MatchId) continue;
                string? last = null;
                while (input.ReadLine() is string line) last = line;
                if (last != null && JsonSerializer.Deserialize<ReplayRecord>(last, ProtocolJson.Options) is { } row)
                    Register(header, row, info.LastWriteTimeUtc);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
            { Console.Error.WriteLine("Skipped an unreadable arena history record."); }
        }
    }

    public void Begin(MatchHeader setup) => journal?.Begin(setup);
    public void Append(MatchHeader header, ReplayRecord row)
    {
        journal?.Append(header, row);
        if (row.EndReason == null) return;
        Register(header, row, DateTime.UtcNow);
    }

    private static bool Valid(PlayerSeatSetup? p) => p != null && PlayerIdentity.IsId(p.PlayerId) &&
        p.DisplayName is { Length: >= 1 and <= 32 } && !p.DisplayName.Any(char.IsControl) &&
        p.HeroId is { Length: >= 1 and <= 64 } && !p.HeroId.Any(char.IsControl);

    private static bool Ranked(string mode) => MatchRatingState.Ranked(mode);

    private static int RankedOrder(string mode) => mode == "standard_ranked" ? 0 : 1;

    private void Register(MatchHeader header, ReplayRecord row, DateTime finished)
    {
        if (!Valid(header.First) || !Valid(header.Second) || header.First.PlayerId == header.Second.PlayerId ||
            row.EndReason is not ("disconnect" or "concede" or "game_over" or "timeout") ||
            row.WinnerSeat is not (null or 1 or 2) || row.Seq < 1 ||
            header.Mode is not (MatchMode.StandardCasual or MatchMode.StandardRanked or MatchMode.WildRanked or MatchMode.WildCasual or MatchMode.ClassicCasual)) return;
        if (MatchRatingState.CompletionTime(header, row, finished) is not { } when) return;
        Player Public(PlayerSeatSetup p) => new(p.PlayerId, p.DisplayName, p.HeroId);
        var result = new Played(header.MatchId, when.ToUnixTimeMilliseconds(),
            when.ToOffset(TimeSpan.FromHours(8)).ToString("yyyy-MM", CultureInfo.InvariantCulture),
            MatchModeCodec.Format(header.Mode), Public(header.First), Public(header.Second), row.WinnerSeat, row.EndReason,header.RoomRules?.Tuning?.Series);
        lock (sync)
        {
            if (journal!=null || result.Series!=null) archive.TryAdd(header.MatchId,result);
            if (header.RoomRules?.Tuning?.CountsForRank == false) return;
            if (!games.TryAdd(header.MatchId, result)) return; // duplicate match id: first one wins
            revision++;
            cache.Clear();
            ratings = null;
        }
    }

    public ArenaSummaryDto For(string who, string period)
    {
        if (!PlayerIdentity.IsId(who)) throw new MatchException("identity_required");
        if (period != "all" && (period?.Length != 7 || !DateTime.TryParseExact(period, "yyyy-MM",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out _))) throw new MatchException("invalid_season");
        Table? table;
        lock (sync) cache.TryGetValue(period, out table);
        if (table == null)
        {
            Played[] snapshot;
            long before;
            lock (sync) { snapshot = games.Values.ToArray(); before = revision; }
            var current = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8)).ToString("yyyy-MM", CultureInfo.InvariantCulture);
            var available = snapshot.Select(x => x.Season).Append(current).Distinct().OrderDescending(StringComparer.Ordinal).Take(24).ToArray();
            if (period != "all" && !available.Contains(period)) throw new MatchException("invalid_season");
            table = Build(snapshot, period, available);
            lock (sync) if (before == revision && cache.Count < 25) cache[period] = table;
        }
        var personal = table.Own.GetValueOrDefault(who, []);
        var ranks = table.Top.Select(r => personal.Any(p => p.Mode == r.Mode && p.Rank == r.Rank) ? r with { Self = true } : r)
            .Concat(personal.Where(r => r.Rank > TopLimit).Select(r => r with { Self = true })).ToArray();
        return new(period, table.Periods, ranks, table.History.GetValueOrDefault(who, []), table.Players, table.Time,
            Unranked: table.Unranked.GetValueOrDefault(who, []), Placements: table.Placements.GetValueOrDefault(who, []));
    }

    // Thread-safe snapshot of the current persistent state for one mode pool. Called by the queue
    // under the admission lock at join time: ranked modes use ranked MMR, standard_casual uses its
    // own hidden casual pool (never ranked MMR). Provisional only applies to ranked modes and only
    // until PlacementGames (10) all-time ranked games have been played.
    internal MatchRatingState MatchRating(string mode, string playerId)
    {
        if (!PlayerIdentity.IsId(playerId)) return MatchRatingState.Unrated(mode);
        var current = CurrentRatings();
        return current.TryGetValue((mode, playerId), out var state)
            ? new(state.Rating.Rating, state.Rating.RatingDeviation, state.Rating.Volatility, state.Games,
                Ranked(mode) && state.Games < Glicko2Rating.PlacementGames)
            : MatchRatingState.Unrated(mode);
    }

    // Current ratings cache keyed by the journal revision. The returned dictionary is never mutated
    // after construction, so callers may read it without holding `sync`. The fold itself runs outside
    // the lock; a concurrent settlement simply makes this call return the just-superseded snapshot.
    private Dictionary<(string Mode, string Key), Tally> CurrentRatings()
    {
        Played[] snapshot;
        long before;
        lock (sync)
        {
            if (ratings != null && ratingsRevision == revision) return ratings;
            snapshot = games.Values.ToArray();
            before = revision;
        }
        var computed = FoldRatings(snapshot, null);
        lock (sync) if (before == revision) { ratings = computed; ratingsRevision = revision; }
        return computed;
    }

    // Deterministic fold of all finished games in chronological (When, MatchId) order. Every mode is
    // its own independent Glicko-2 pool; both seats update from the pre-game state of the other seat.
    // `throughSeason` null means all games as of now; otherwise only games up to that Beijing month.
    private static Dictionary<(string Mode, string Key), Tally> FoldRatings(Played[] all, string? throughSeason)
    {
        var states = new Dictionary<(string Mode, string Key), Tally>();
        // Chronological (When, MatchId) with the match id compared in the same "N" form used for the
        // journal file name, so MatchJournal.Standings and this ladder fold same-second games alike.
        var ordered = all.Where(g => throughSeason == null || string.CompareOrdinal(g.Season, throughSeason) <= 0)
            .OrderBy(g => g.When).ThenBy(g => g.Match.ToString("N"), StringComparer.Ordinal);
        foreach (var game in ordered)
        {
            var keyA = (game.Mode, game.A.Key);
            var keyB = (game.Mode, game.B.Key);
            var a = states.GetValueOrDefault(keyA) ?? new Tally(Glicko2Rating.Initial, 0);
            var b = states.GetValueOrDefault(keyB) ?? new Tally(Glicko2Rating.Initial, 0);
            double scoreA = game.Winner == null ? 0.5 : game.Winner == 1 ? 1.0 : 0.0;
            double scoreB = 1.0 - scoreA;
            var nextA = Glicko2.Update(a.Rating, b.Rating, scoreA);
            var nextB = Glicko2.Update(b.Rating, a.Rating, scoreB);
            states[keyA] = new(nextA, a.Games + 1);
            states[keyB] = new(nextB, b.Games + 1);
        }
        return states;
    }

    private static Table Build(Played[] all, string period, string[] periods)
    {
        var rows = new Dictionary<(string Mode, string Key), Row>();
        var gamesByPlayer = new Dictionary<string, Queue<ArenaHistoryDto>>();
        var chosen = all.Where(g => period == "all" || g.Season == period).OrderBy(g => g.When)
            .ThenBy(g => g.Match.ToString("N"), StringComparer.Ordinal);
        foreach (var game in chosen)
        {
            void Side(Player p, Player rival, int seat)
            {
                var k = (game.Mode, p.Key);
                if (!rows.TryGetValue(k, out var row)) rows[k] = row = new Row { Player = p };
                int outcome = game.Winner == null ? 0 : game.Winner == seat ? 1 : -1;
                row.Add(p, outcome);
                if (!gamesByPlayer.TryGetValue(p.Key, out var list)) gamesByPlayer[p.Key] = list = new();
                if (list.Count == 60) list.Dequeue();
                list.Enqueue(new(game.When / 1000, game.Mode, rival.Name, p.Hero, rival.Hero, outcome, game.Reason));
            }
            Side(game.A, game.B, 1);
            Side(game.B, game.A, 2);
        }

        // Persistent MMR as of the end of the selected period; activity rows below stay period-scoped.
        var ratings = FoldRatings(all, period == "all" ? null : period);

        // Ranked ladder: only placed players (>= 10 all-time ranked games) of ranked modes who were
        // active in this period. Ordinal rank per mode by MMR desc, then RD asc, Wins desc, Losses
        // asc, stable player key. A player with 0 ranked games is absent from both Ranks and Placements.
        var ranked = rows.Where(row => Ranked(row.Key.Mode))
            .Select(row => (row.Key, row.Value, Rating: ratings.GetValueOrDefault(row.Key)))
            .Where(x => x.Rating != null && x.Rating.Games >= Glicko2Rating.PlacementGames)
            .GroupBy(x => x.Key.Mode)
            .SelectMany(group => group
                .OrderByDescending(x => x.Rating!.Rating.Rating)
                .ThenBy(x => x.Rating!.Rating.RatingDeviation)
                .ThenByDescending(x => x.Value.Wins)
                .ThenBy(x => x.Value.Losses)
                .ThenBy(x => x.Key.Key, StringComparer.Ordinal)
                .Select((x, index) => (Id: x.Key.Key, Rank: new ArenaRankDto(group.Key, index + 1, x.Value.Player.Name,
                    x.Key.Key[^6..], false, x.Value.Wins, x.Value.Losses, x.Value.Ties,
                    Display(x.Rating!.Rating.Rating), Display(x.Rating.Rating.RatingDeviation), x.Value.Streak))))
            .ToArray();
        var top = ranked.Where(x => x.Rank.Rank <= TopLimit).Select(x => x.Rank).ToArray();
        var own = ranked.GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.Select(x => x.Rank).ToArray());

        // Ordinary per-mode stats for non-ranked modes (standard_casual, wild_casual, and classic_casual finished
        // records). Only the authenticated player sees their own Unranked rows; these never rank.
        var unranked = rows.Where(row => !Ranked(row.Key.Mode))
            .GroupBy(row => row.Key.Key)
            .ToDictionary(g => g.Key, g => g
                .OrderBy(row => row.Key.Mode == "standard_casual" ? 0 : 1).ThenBy(row => row.Key.Mode, StringComparer.Ordinal)
                .Select(row => new ArenaUnrankedDto(row.Key.Mode, row.Value.Wins, row.Value.Losses, row.Value.Ties, row.Value.Streak))
                .ToArray());

        // Placement progress is as-of the period cutoff: ranked modes with 0 < all-time games < 10.
        var placements = ratings.Where(pair => Ranked(pair.Key.Mode) && pair.Value.Games is > 0 and < Glicko2Rating.PlacementGames)
            .GroupBy(pair => pair.Key.Key)
            .ToDictionary(g => g.Key, g => g.OrderBy(pair => RankedOrder(pair.Key.Mode))
                .Select(pair => new ArenaPlacementDto(pair.Key.Mode, pair.Value.Games, Glicko2Rating.PlacementGames)).ToArray());

        return new(periods, top, own, unranked, placements,
            gamesByPlayer.ToDictionary(e => e.Key, e => e.Value.Reverse().ToArray()),
            gamesByPlayer.Count, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    }

    // Display rounding: MMR and RD are exposed as rounded integers only. Glicko-2 has no rating
    // floor, so a rating may legitimately be negative after extreme upsets; saturate at int bounds.
    private static int Display(double value)
    {
        if (double.IsNaN(value)) return 0;
        if (value >= int.MaxValue) return int.MaxValue;
        if (value <= int.MinValue) return int.MinValue;
        return (int)Math.Round(value, MidpointRounding.AwayFromZero);
    }
}
