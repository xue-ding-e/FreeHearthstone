namespace SoloStone.Server.Protocol;

// No player id, clock, role, seed, result or undo flag can be supplied in an online action.
// Event + round + step prevent a stale UI (or a retried request) acting on the next board.
public sealed record TournamentRequest(string Action, string? Event = null, int Round = 0, int Step = -1,
    int Slot = 0, string[]? Keys = null, string? Mode = null, string? Format = null,
    LockDeckDto? Deck = null, string? Profile = null, int? Revision = null);
public sealed record TournamentListing(string Id, string Title, string Mode, string[] Seats, string Stage,
    int Revision, int Regulation, int Overtime, string Profile, bool Ranked = false);
public sealed record SeriesRank(string Mode, string Format, int Revision, int Rank, string Team, int Rating,
    int Wins, int Ties, int Losses, bool Self);
public sealed record SeriesResult(string Id,string Title,string Mode,string Home,string Away,int HomeUnits,
    int AwayUnits,int Winner,string Stage,int Overtime,long Finished,bool Ranked);
public sealed record DraftChoice(string Key, string Label, string? Card = null, int Dbf = 0,
    int Cost = -1, string? Class = null, string? Set = null, string? Text = null);
public sealed record DraftResult(int Step, string Subject, string Intent, string[] One, string[] Two,
    string[] Extra, bool AutoOne, bool AutoTwo);
public sealed record DraftPanel(int Step, string Subject, string Intent, int Count, bool MaySubmit,
    bool Submitted, DraftChoice[] Choices, DraftResult[] Results, string Actors, string Collision, string Timeout,
    string[]? Candidates = null, int Total = 0, int Page = 0);
public sealed record TournamentView(string Stage, TournamentListing[] Rooms, TournamentListing? Room = null,
    int Slot = 0, int Side = 0, bool Captain = false, bool Ready = false, long? RemainingMs = null,
    int Round = 0, int Home = 0, int Away = 0, int Games = 0, int Extra = 0, int? Winner = null,
    DraftPanel? Panel = null, int Decks = 0, DraftChoice[]? Pool = null, string[]? Lineup = null,
    string? Watch = null, bool Paused = false, bool Undo = false, bool Redo = false, string? Reason = null,
    string[]? Schedule = null, string[]? Formats = null, SeriesRank[]? Standings = null,
    SeriesResult[]? History = null);

// Both live and recorded views use this allowlist. In particular, never serialize a
// StateSnapshotDto then depend on a client to hide entities, actions or proofs.
public sealed record WatchRequest(string? Match = null, int? Index = null, int TurnDelta = 0);
public sealed record WatchListing(string Match, string Mode, string Left, string Right, string Role,
    bool Live, int Delay, long Started, int Board, int Table, string? Series);
public sealed record WatchSide(SideDto Public, IReadOnlyList<EntityViewDto>? Hand,
    IReadOnlyList<EntityViewDto>? Secrets, IReadOnlyList<EntityViewDto>? Choices, string? Portrait = null);
public sealed record WatchFrame(int Index, int Turn, int Active, string Phase, int? Winner, string? Reason,
    WatchSide One, WatchSide Two, GameEventDto[] Events, long ElapsedMs, long Version);
public sealed record WatchView(WatchListing[] Items, WatchListing? Current = null, WatchFrame? Frame = null,
    int Count = 0, int[]? Turns = null, string? Engine = null, string? Data = null, string? Profile = null,
    int Revision = 0, bool Verified = false);
