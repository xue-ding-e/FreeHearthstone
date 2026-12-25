using System.Globalization;
using System.Text.Json;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;

namespace SoloStone.Server.Host;

// Partitioned by this GameServer's journal. No administrative HTTP endpoint is exposed.
// Only public, already finished matches with two device identities enter the projection.
internal sealed class ArenaIndex : IMatchLog
{
    private sealed record Player(string Key, string Name, string Hero);
    private sealed record Played(Guid Match, long When, string Season, string Mode, Player A, Player B,
        int? Winner, string Reason);
    private sealed class Row
    {
        public required Player Player;
        public int Wins, Losses, Ties, Streak;
        public int Points => Math.Max(0, Wins - Losses);
        public void Add(Player player, int outcome)
        {
            Player = player;
            if (outcome > 0) Wins++; else if (outcome < 0) Losses++; else Ties++;
            Streak = outcome > 0 ? Streak + 1 : 0;
        }
    }

    private readonly MatchJournal? journal;
    private readonly object sync = new();
    private readonly Dictionary<Guid, Played> games = [];
    private long revision;
    private sealed record Table(string[] Periods, ArenaRankDto[] Top, Dictionary<string,ArenaRankDto[]> Own,
        Dictionary<string,ArenaHistoryDto[]> History, int Players, long Time);
    private readonly Dictionary<string,Table> cache = new(StringComparer.Ordinal);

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
        if (row.EndReason != null) Register(header, row, DateTime.UtcNow);
    }
    private static bool Valid(PlayerSeatSetup? p) => p != null && PlayerIdentity.IsId(p.PlayerId) &&
        p.DisplayName is { Length: >= 1 and <= 32 } && !p.DisplayName.Any(char.IsControl) &&
        p.HeroId is { Length: >= 1 and <= 64 } && !p.HeroId.Any(char.IsControl);

    private void Register(MatchHeader header, ReplayRecord row, DateTime finished)
    {
        if (header.RoomRules?.Tuning?.CountsForRank == false ||
            !Valid(header.First) || !Valid(header.Second) || header.First.PlayerId == header.Second.PlayerId ||
            row.EndReason is not ("disconnect" or "concede" or "game_over" or "timeout") ||
            row.WinnerSeat is not (null or 1 or 2) || row.Seq < 1 ||
            header.Mode is not (MatchMode.StandardCasual or MatchMode.StandardRanked or MatchMode.WildRanked)) return;
        var when = new DateTimeOffset(finished, TimeSpan.Zero);
        Player Public(PlayerSeatSetup p) => new(p.PlayerId, p.DisplayName, p.HeroId);
        var result = new Played(header.MatchId, when.ToUnixTimeSeconds(),
            when.ToOffset(TimeSpan.FromHours(8)).ToString("yyyy-MM", CultureInfo.InvariantCulture),
            MatchModeCodec.Format(header.Mode), Public(header.First), Public(header.Second), row.WinnerSeat, row.EndReason);
        lock (sync)
        {
            if (!games.TryAdd(header.MatchId, result)) return;
            revision++;
            cache.Clear();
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
            .Concat(personal.Where(r => r.Rank > 100).Select(r => r with { Self = true })).ToArray();
        return new(period, table.Periods, ranks, table.History.GetValueOrDefault(who, []), table.Players, table.Time);
    }

    private static Table Build(Played[] all, string period, string[] periods)
    {
        var rows = new Dictionary<(string Mode, string Key), Row>();
        var gamesByPlayer = new Dictionary<string, Queue<ArenaHistoryDto>>();
        var chosen = all.Where(g => period == "all" || g.Season == period).OrderBy(g => g.When).ThenBy(g => g.Match);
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
                list.Enqueue(new(game.When, game.Mode, rival.Name, p.Hero, rival.Hero, outcome, game.Reason));
            }
            Side(game.A, game.B, 1);
            Side(game.B, game.A, 2);
        }
        var ranked = rows.GroupBy(k => k.Key.Mode).SelectMany(group => group
            .OrderByDescending(k => group.Key == "standard_casual" ? k.Value.Wins : k.Value.Points)
            .ThenByDescending(k => k.Value.Wins).ThenBy(k => k.Value.Losses).ThenBy(k => k.Key.Key, StringComparer.Ordinal)
            .Select((k, index) => (Id: k.Key.Key, Rank: new ArenaRankDto(group.Key, index + 1, k.Value.Player.Name,
                k.Key.Key[^6..], false, k.Value.Wins, k.Value.Losses, k.Value.Ties,
                group.Key == "standard_casual" ? 0 : k.Value.Points, k.Value.Streak)))).ToArray();
        return new(periods, ranked.Where(x => x.Rank.Rank <= 100).Select(x => x.Rank).ToArray(),
            ranked.GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.Select(x => x.Rank).ToArray()),
            gamesByPlayer.ToDictionary(e => e.Key, e => e.Value.Reverse().ToArray()),
            gamesByPlayer.Count, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    }
}
