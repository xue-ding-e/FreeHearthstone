namespace SoloStone.Server.Protocol;

// A client can request a registered profile by key. Only the host may issue a snapshot.
// Omit unused fields on the wire so a stock, non-tournament session stays compatible.
public sealed record EffectSelection(string CardId, string Property, string Value);
public sealed record ActionClock(int MulliganSeconds = 0, int TurnSeconds = 0, int ChoiceSeconds = 0);
public sealed record MatchTuning(string Id, int Revision, string Title, EffectSelection[] Effects,
    ActionClock Clock, bool CountsForRank = false, int FirstSeat = 0, SeriesStamp? Series = null);
public sealed record SeriesStamp(string Id, string Format, int Revision, int Board, int Table);
public sealed record RuleOption(string Id, string Title, string[] Modes, int Revision, bool CountsForRank=false);
