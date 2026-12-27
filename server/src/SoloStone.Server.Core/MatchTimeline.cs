using SoloStone.Server.Protocol;

namespace SoloStone.Server.Core;

// This is internal match state. Its only output is a projection for a host-chosen perspective.
public sealed class MatchTimeline
{
    private readonly object sync = new();
    private readonly List<WatchFrame> frames = [];
    private readonly List<int> turns = [];
    private string? left, right;
    public int SeatOf(string id) => left == id ? 1 : right == id ? 2 : 0;
    public Guid Id { get; private set; }
    public RulesetIdentity Identity { get; private set; } = null!;
    public MatchTuning? Tuning { get; private set; }
    public bool Finished { get { lock (sync) return frames.Count != 0 && frames[^1].Phase == "finished"; } }

    public bool EndedAt(long cutoff)
    {
        lock(sync) return Finished && frames[^1].ElapsedMs <= cutoff;
    }

    // Caller holds the room lock or owns the private, not-yet-published replay.
    public void Capture(GameSession game, IReadOnlyList<GameEventDto> events, long millis)
    {
        var first = game.BuildSnapshot(1);
        var second = game.BuildSnapshot(2);
        WatchSide Side(PlayerViewDto player) =>
            new(player.Own, player.Hand, player.Secrets, player.Choices,game.VisiblePortrait(player));
        lock (sync)
        {
            if (frames.Count == 0)
            {
                Id = game.MatchId;
                left = first.PlayerView!.PlayerId;
                right = second.PlayerView!.PlayerId;
                Identity = game.Ruleset;
                Tuning = game.RoomRules.Tuning;
            }
            if (Id != game.MatchId || Finished || frames.Count >= 16384) throw new MatchException("timeline_limit");
            if (frames.Count == 0 || frames[^1].Turn != first.Turn ||
                frames[^1].Phase == "mulligan" && first.Phase == "main_turn") turns.Add(frames.Count);
            long elapsed = Math.Max(millis, frames.Count == 0 ? 0 : frames[^1].ElapsedMs);
            frames.Add(new(frames.Count, first.Turn, first.ActiveSeat, first.Phase, first.WinnerSeat, first.EndReason,
                Side(first.PlayerView!), Side(second.PlayerView!), events.ToArray(), elapsed, first.Version));
        }
    }

    public WatchView Project(WatchListing listing, WatchRequest query, int visibleSeats, long cutoff, bool verified)
    {
        lock (sync)
        {
            if (visibleSeats is <0 or >3 || query.TurnDelta is < -1 or > 1 ||
                query.Match != Id.ToString("N") || query.Index < 0) throw new MatchException("invalid_watch");
            int count = frames.FindLastIndex(f => f.ElapsedMs <= cutoff) + 1;
            var available = turns.TakeWhile(i => i < count).ToArray();
            if (query.Index >= count) throw new MatchException("frame_unavailable");
            if (count == 0) return new([], listing, Turns: []);
            int index = query.Index ?? count - 1;
            if (query.TurnDelta < 0) index = available.LastOrDefault(i => i < index);
            if (query.TurnDelta > 0) index = available.FirstOrDefault(i => i > index, count - 1);
            static WatchSide Public(WatchSide side) => new(side.Public, null, null, null,side.Portrait);
            var frame = frames[index];
            var masked = frame with
            {
                One = (visibleSeats & 1) != 0 ? frame.One : Public(frame.One),
                Two = (visibleSeats & 2) != 0 ? frame.Two : Public(frame.Two)
            };
            return new([], listing, masked, count, available, Identity.EngineBuild, Identity.CardDataVersion,
                Tuning?.Id, Tuning?.Revision ?? 0, verified);
        }
    }
}
