using SoloStone.MatchLink;
using SoloStone.Server.Protocol;

namespace SoloStone.MatchLab;

internal sealed class BoardLink(string directory)
{
    private readonly Queue<BoardDisplay> queued = new();
    private BoardStamp? latest, delivered;
    private long consumed;
    private BoardResult? result;
    private bool returned;
    private bool? lockedPoison;
    private (long Version,long Due)? clock;
    internal bool OpeningConsumed => delivered != null;

    internal void DetachBoard()
    {
        queued.Clear();
        delivered = latest = null;
        result = null;
        returned = false;
        lockedPoison = null;
        clock = null;
        consumed = 0;
        foreach (string name in new[] { SeatChannel.BoardFile, SeatChannel.BoardReceipt, SeatChannel.BoardAction,
            SeatChannel.ResultFile, SeatChannel.ReturnFile, SeatChannel.ContinueFile, SeatChannel.ClockFile })
            File.Delete(Path.Combine(directory, name));
    }

    // The last state can precede the last signed visual frame. Keep the original result
    // stamp stable for the return receipt even if a newer presentation arrives afterwards.
    internal bool PublishResult(StateSnapshotDto? state)
    {
        if (result != null || latest == null || state is not { Phase: "finished", PlayerView: { } view } ||
            !Guid.TryParse(state.MatchId, out var id) || id != latest.Match || latest.Seat != view.Seat ||
            state.Version < latest.Version || state.WinnerSeat is not (null or 1 or 2)) return false;
        var next = new BoardResult(latest with { Version = state.Version }, state.WinnerSeat ?? 0, state.Turn,
            state.EndReason switch { "game_over" => 1, "concede" => 2, "disconnect" => 3, "timeout" => 4, _ => 0 });
        SeatChannel.PublishResult(directory, next);
        result = next;
        return true;
    }

    internal bool TakeReturn()
    {
        string path = Path.Combine(directory, SeatChannel.ReturnFile);
        if (result == null || returned || !File.Exists(path)) return false;
        try { returned = SeatChannel.ReadReturn(directory) == result.Stamp; }
        catch (Exception error) when (error is InvalidDataException or EndOfStreamException) { return false; }
        finally { File.Delete(path); }
        return returned;
    }

    internal bool AskContinue()
    {
        if (result == null || returned) return false;
        SeatChannel.AskContinue(directory, result.Stamp);
        return true;
    }

    // MatchClient authenticates frames before the UI receives them. A slow game must not cause a gap.
    internal void Enqueue(BoardFrameDto frame, RoomInfoDto room)
    {
        var lasting = SoloStone.Server.Rules.RulesetCatalog.BoardUsesLastingPoison(room);
        Enqueue(frame, room.Mode, lasting);
    }

    internal void Enqueue(BoardFrameDto frame, string mode, bool lasting = true)
    {
        if (lockedPoison.HasValue && lockedPoison.Value != lasting)
            throw new InvalidDataException("board_rule_changed");
        var stamp = new BoardStamp(Guid.ParseExact(frame.Challenge, "N"), Guid.Parse(frame.Match),
            frame.Seat, frame.Sequence, frame.Version);
        if (queued.Count >= 48 || stamp.Sequence != (latest?.Sequence ?? 0) + 1 ||
            latest != null && (stamp.Binding != latest.Binding || stamp.Match != latest.Match ||
            stamp.Seat != latest.Seat || stamp.Version < latest.Version))
            throw new InvalidDataException("board_delivery_gap");
        int format = mode switch
        {
            "standard_casual" or "standard_ranked" => 0,
            "wild_ranked" => 1, "classic_casual" => 2,
            _ => throw new InvalidDataException("unsupported_board_format")
        };
        latest = stamp;
        lockedPoison = lasting;
        queued.Enqueue(new(stamp, format, frame.Finished,
            frame.Packets.Select(p => new DisplayPacket(p.Kind, p.Bytes)).ToArray(), lasting));
        if (queued.Count == 1) SeatChannel.PublishBoard(directory, queued.Peek());
    }

    internal BoardInputDto? PollBoard(StateSnapshotDto? state, bool ready)
    {
        if (latest == null) return null;
        if (state?.DisplayUntilUtcMs is long due && Guid.TryParse(state.MatchId,out var matchId) &&
            latest.Match==matchId && state.Version==latest.Version && state.PlayerView?.Seat==latest.Seat)
        {
            if (clock!=(state.Version,due))
            {
                SeatChannel.PublishClock(directory,latest,due);
                clock=(state.Version,due);
            }
        }
        else if (clock!=null)
        {
            File.Delete(Path.Combine(directory,SeatChannel.ClockFile));
            clock=null;
        }
        string ackFile = Path.Combine(directory, SeatChannel.BoardReceipt);
        if (File.Exists(ackFile))
        {
            var ack = SeatChannel.ReadAcknowledgment(directory);
            File.Delete(ackFile);
            if (queued.Count != 0 && queued.Peek().Stamp == ack)
            {
                delivered = queued.Dequeue().Stamp;
                if (queued.Count > 0) SeatChannel.PublishBoard(directory, queued.Peek());
                else File.Delete(Path.Combine(directory, SeatChannel.BoardFile));
            }
        }
        string moveFile = Path.Combine(directory, SeatChannel.BoardAction);
        if (!File.Exists(moveFile)) return null;
        var gesture = SeatChannel.ReadGesture(directory);
        var stamp = gesture.Stamp;
        // The game may finish the receipt and the gesture between the two file checks above.
        // Leave it for the next tick if the matching receipt has not been consumed yet.
        if (stamp.Binding == latest.Binding && stamp.Sequence <= latest.Sequence &&
            stamp.Sequence > (delivered?.Sequence ?? 0) && queued.Count > 0) return null;
        File.Delete(moveFile);
        if (!ready || state == null || delivered == null || stamp.Binding != delivered.Binding ||
            stamp.Match != delivered.Match || stamp.Seat != delivered.Seat || stamp.Sequence > delivered.Sequence ||
            stamp.Sequence <= consumed || stamp.Version != state.Version ||
            !Guid.TryParse(state.MatchId, out Guid match) || stamp.Match != match || state.PlayerView?.Seat != stamp.Seat)
            return null;
        consumed = stamp.Sequence;
        return new BoardInputDto(gesture.Kind, gesture.Id, gesture.Index, gesture.Target, gesture.Sub,
            gesture.Position, gesture.Picks);
    }
}
