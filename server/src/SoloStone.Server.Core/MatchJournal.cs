using System.Text;
using System.Text.Json;
using SoloStone.Server.Protocol;

namespace SoloStone.Server.Core;

// Private append-only journal. No resume tokens or network addresses. Keep the whole folder outside the client.
public sealed class MatchJournal : IMatchLog
{
    private readonly string directory;

    public MatchJournal(string directory)
    {
        this.directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(this.directory);
    }

    public string PathFor(Guid match) => Path.Combine(directory, match.ToString("N") + ".jsonl");

    public void Begin(MatchHeader setup)
    {
        byte[] bytes = Encode(setup);
        using var stream = new FileStream(PathFor(setup.MatchId), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        stream.Write(bytes);
        stream.Flush(true);
    }

    public void Append(MatchHeader setup, ReplayRecord row)
    {
        byte[] bytes = Encode(row);
        using var stream = new FileStream(PathFor(setup.MatchId), FileMode.Open, FileAccess.Write, FileShare.Read);
        long offset = stream.Seek(0, SeekOrigin.End);
        try
        {
            stream.Write(bytes);
            stream.Flush(true);
        }
        catch
        {
            stream.SetLength(offset);
            throw;
        }
    }

    private static byte[] Encode<T>(T value) =>
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value, ProtocolJson.Options) + "\n");

    public static GameSession Verify(string path, IRuleFactory rules, bool requireResult = true) =>
        VerifyCore(path, rules, requireResult, null);

    // Keep every accepted transition (including the two version-zero mulligan states).
    // Nothing is released if even the final journal record fails verification.
    public static MatchTimeline VerifyTimeline(string path, IRuleFactory rules)
    {
        var tape = new MatchTimeline();
        VerifyCore(path, rules, true, tape);
        return tape;
    }

    private static GameSession VerifyCore(string path, IRuleFactory rules, bool requireResult, MatchTimeline? tape)
    {
        using var reader = new StreamReader(path, new UTF8Encoding(false, true));
        var header = JsonSerializer.Deserialize<MatchHeader>(reader.ReadLine() ?? throw new InvalidDataException("empty_replay"),
            ProtocolJson.Options) ?? throw new InvalidDataException("missing_setup");
        if (rules.Identity(header.Mode) != header.Ruleset) throw new InvalidDataException("wrong_engine_or_data");
        var session = new GameSession(header.MatchId, header.Mode, header.Ruleset.RulesetId, header.Seed, header.First,
            rules, roomRules: header.RoomRules, replayKey: header.PrivateProofKey);
        session.Join(header.Second);
        if (!Equal(header.OpeningProofs, session.BuildSnapshot(1).OpeningProofs))
            throw new InvalidDataException("opening_proof_mismatch");
        tape?.Capture(session, [], 0);
        long seq = 0;
        long revision = header.OpeningProofs[^1].Revision;
        while (reader.ReadLine() is string line)
        {
            var row = JsonSerializer.Deserialize<ReplayRecord>(line, ProtocolJson.Options)
                ?? throw new InvalidDataException("invalid_record");
            if (row.Seq != ++seq || row.VersionBefore != session.Version)
                throw new InvalidDataException($"invalid_sequence_{seq}");
            bool disconnect = row.EndReason == "disconnect";
            if (disconnect && (row.RequestId != "system-disconnect-" + row.Seat
                || !Equal(row.Action, new ClientActionDto { Kind = ClientActionKind.Concede })))
                throw new InvalidDataException($"invalid_disconnect_{seq}");
            bool timeout = row.RequestId == "system-timeout-" + row.Seat + "-" + row.VersionBefore;
            if (timeout && (row.Action == null || row.Action.Kind is not (ClientActionKind.Mulligan or ClientActionKind.Concede) ||
                !Equal(row.Action,new ClientActionDto { Kind=row.Action.Kind })))
                throw new InvalidDataException("invalid_deadline_action");
            var result = disconnect ? session.Disconnect(row.Seat) : timeout ? session.Deadline(row.Seat,row.Action.Kind==ClientActionKind.Mulligan)
                : session.ApplyAction(row.Seat, row.RequestId, row.VersionBefore, row.Action);
            var view = result.Snapshot;
            if (!result.Accepted || result.Duplicate || view == null || view.Version != row.VersionAfter
                || row.WinnerSeat != view.WinnerSeat || row.EndReason != view.EndReason
                || row.PublicHash != view.PublicHash || !Equal(row.NewProof, view.DeckProof!.Revision == revision ? null : view.DeckProof))
                throw new InvalidDataException($"replay_mismatch_{seq}");
            revision = view.DeckProof.Revision;
            tape?.Capture(session, result.Events, 0);
        }
        if (requireResult && session.Phase != MatchPhase.Finished) throw new InvalidDataException("incomplete_match");
        return session;

        static bool Equal<T>(T left, T right) => JsonSerializer.Serialize(left, ProtocolJson.Options)
            == JsonSerializer.Serialize(right, ProtocolJson.Options);
    }

    // Each finished match has exactly one final row. Fold it once, including after a restart.
    // Ranked games (standard_ranked / wild_ranked only) use the same persistent Glicko-2 ladder as
    // ArenaIndex: chronological by authoritative settlement time then match id, per-game online
    // update for both seats, draws count for both. Training profiles with CountsForRank == false,
    // incomplete or damaged files, and duplicate match ids (first one wins) are excluded. There is
    // no star ledger, no monthly reset and no rating floor: RankLine.Rating is the live Glicko-2 MMR.
    public IReadOnlyList<RankLine> Standings()
    {
        var tallies = new Dictionary<(MatchMode Mode, string PlayerId), Tally>();
        var seen = new HashSet<Guid>();
        // Keep just the result, never retain a player's original deck or private proof key for sorting.
        var results = new List<RatingResult>();
        foreach (var file in new DirectoryInfo(directory).EnumerateFiles("*.jsonl"))
        {
            try
            {
                if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file.Name), "N", out var fileId) ||
                    (file.Attributes & FileAttributes.ReparsePoint) != 0 || file.Length is <= 0 or > 67108864) continue;
                using var input = new StreamReader(new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
                var header = JsonSerializer.Deserialize<MatchHeader>(input.ReadLine() ?? "", ProtocolJson.Options);
                if (header == null || header.MatchId != fileId || header.RoomRules?.Tuning?.CountsForRank == false ||
                    header.Mode is not (MatchMode.StandardRanked or MatchMode.WildRanked) ||
                    !ValidSeat(header.First) || !ValidSeat(header.Second) ||
                    header.First.PlayerId == header.Second.PlayerId) continue;
                string? last = null;
                while (input.ReadLine() is string line) last = line;
                if (last == null) continue;
                var final = JsonSerializer.Deserialize<ReplayRecord>(last, ProtocolJson.Options);
                if (final == null || final.EndReason is not ("disconnect" or "concede" or "game_over" or "timeout") ||
                    final.WinnerSeat is not (null or 1 or 2) || final.Seq < 1 || !seen.Add(header.MatchId)) continue;
                if (MatchRating.CompletionTime(header, final, file.LastWriteTimeUtc) is not { } finished) continue;
                results.Add(new(finished, fileId, header.Mode, header.First.PlayerId, header.Second.PlayerId, final.WinnerSeat));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
            { Console.Error.WriteLine("Skipped an unreadable standings record."); }
        }
        foreach (var result in results.OrderBy(r => r.When).ThenBy(r => r.Match.ToString("N"), StringComparer.Ordinal))
        {
            var keyA = (result.Mode, result.First);
            var keyB = (result.Mode, result.Second);
            var a = tallies.GetValueOrDefault(keyA) ?? new Tally(Glicko2Rating.Initial, 0, 0, 0);
            var b = tallies.GetValueOrDefault(keyB) ?? new Tally(Glicko2Rating.Initial, 0, 0, 0);
            var nextA = Glicko2.Update(a.Rating, b.Rating, Score(result.Winner, 1));
            var nextB = Glicko2.Update(b.Rating, a.Rating, Score(result.Winner, 2));
            tallies[keyA] = new(nextA, a.Wins + (result.Winner == 1 ? 1 : 0), a.Losses + (result.Winner == 2 ? 1 : 0),
                a.Ties + (result.Winner == null ? 1 : 0));
            tallies[keyB] = new(nextB, b.Wins + (result.Winner == 2 ? 1 : 0), b.Losses + (result.Winner == 1 ? 1 : 0),
                b.Ties + (result.Winner == null ? 1 : 0));
        }
        return tallies.Select(pair => new RankLine(pair.Key.Mode, pair.Key.PlayerId,
                pair.Value.Wins, pair.Value.Losses, pair.Value.Ties,
                pair.Value.Rating.Rating, pair.Value.Rating.RatingDeviation, pair.Value.Wins + pair.Value.Losses + pair.Value.Ties))
            .OrderByDescending(r => r.Rating).ThenBy(r => r.RatingDeviation).ThenByDescending(r => r.Wins)
            .ThenBy(r => r.Losses).ThenBy(r => r.PlayerId, StringComparer.Ordinal).ToArray();
    }

    private sealed record RatingResult(DateTimeOffset When, Guid Match, MatchMode Mode, string First, string Second, int? Winner);
    private sealed record Tally(Glicko2Rating Rating, int Wins, int Losses, int Ties);

    private static double Score(int? winner, int seat) => winner == null ? 0.5 : winner == seat ? 1.0 : 0.0;

    // Operator standings cover every finished ranked room accepted by MatchRoom (including raw
    // operator/scheduled player ids such as "alpha"/"beta"); the player-facing ArenaIndex ladder
    // still admits only verified device identities. MatchRoom validates ids with GameSession.ValidId.
    private static bool ValidSeat(PlayerSeatSetup? seat) => seat != null && GameSession.ValidId(seat.PlayerId) &&
        seat.DisplayName is { Length: >= 1 and <= 32 } && !seat.DisplayName.Any(char.IsControl) &&
        seat.HeroId is { Length: >= 1 and <= 64 } && !seat.HeroId.Any(char.IsControl);
}

// Operator/platform ladder row. Rating is the persistent Glicko-2 MMR (precise, not display-rounded);
// Wins/Losses/Ties are all-time ranked counts. There are no stars, tiers or floors. Provisional is
// true until the player has completed PlacementGames (10) all-time ranked games in that mode.
public sealed record RankLine(MatchMode Mode, string PlayerId, int Wins, int Losses, int Ties,
    double Rating, double RatingDeviation, int Games)
{
    public bool Provisional => Games < Glicko2Rating.PlacementGames;
}
