using SoloStone.Server.Core;
using SoloStone.Server.Protocol;

namespace SoloStone.Server.Host;

internal sealed partial class MatchRoom
{
    internal string? Series { get; private set; }
    internal int Board { get; private set; }
    internal int Table { get; private set; }
    private MatchTimeline? recording;
    private bool stopped;
    private long startedAt;
    internal int SeatFor(string id) => seats[0]?.Player.PlayerId == id ? 1 : seats[1]?.Player.PlayerId == id ? 2 : 0;

    // Prepare both tables completely before binding any connection. All callers hold admission.
    internal void PrepareTable(string series, int board, int table, JoinMatchRequestDto join)
    {
        Series = series;
        Board = board;
        Table = table;
        AdmitGuest(join);
        StartRecording();
    }

    internal void OpenTable(Peer one, Peer two, Peer actor, string request)
    {
        lock (gate)
        {
            Bind(one,1,one == actor ? request : Guid.NewGuid().ToString("N"));
            Bind(two,2,two == actor ? request : Guid.NewGuid().ToString("N"));
            expires=DateTimeOffset.UtcNow.AddHours(1);
            Publish(one,null);
            Publish(two,null);
        }
    }

    internal (bool Closed, bool Done, int Winner) Outcome()
    {
        lock(gate) return (closed,game?.Phase==MatchPhase.Finished,game?.BuildSnapshot(1).WinnerSeat ?? 0);
    }

    private void StartRecording()
    {
        if (recording != null || stopped || game == null || seats[1] == null || info.Practice ||
            !seats.All(s => PlayerIdentity.IsId(s!.Player.PlayerId))) return;
        startedAt=Environment.TickCount64;
        recording=new MatchTimeline();
        Record([]);
    }

    private void Record(IReadOnlyList<GameEventDto> events)
    {
        if(recording==null)return;
        try { recording.Capture(game!,events,Environment.TickCount64-startedAt); }
        catch(MatchException) { recording=null; stopped=true; }
    }

    internal (MatchTimeline Tape, WatchListing Listing, long Cutoff)? Playback(string role,int delay)
    {
        lock(gate)
        {
            if (recording==null || closed) return null;
            long cutoff=Environment.TickCount64-startedAt-delay*1000L;
            if(cutoff<0)return null;
            var listing=new WatchListing(Id.ToString("N"),info.Mode,seats[0]!.Player.DisplayName,seats[1]!.Player.DisplayName,
                role,!recording.EndedAt(cutoff),delay,created.ToUnixTimeMilliseconds(),Board,Table,Series);
            return (recording,listing,cutoff);
        }
    }
}
