namespace SoloStone.Server.Protocol;

// An opt-in, read-only player view. The connection supplies the authenticated identity.
// Full replay headers, proof keys, private cards, addresses and opponent IDs are not fields.
//
// The ladder is a pure Glicko-2 MMR ladder: no stars, no tier floors, no loss protection and no
// monthly MMR reset. `Rating` is the display-rounded MMR integer and `RatingDeviation` the rounded
// rating deviation. `Ranks` only contains placed ranked players (standard_ranked, wild_ranked);
// ordinary unranked per-mode records are exposed separately in `Unranked` to the player themself,
// and `Placements` reports the player's own placement progress for ranked modes.
public sealed record ArenaQueryDto(string Season = "all", int? Capabilities = null);
public sealed record QueueRequestDto(string Mode, bool Join);
public sealed record QueueStateDto(string Mode, bool Queued, string Status);
public sealed record ArenaRankDto(string Mode, int Rank, string Name, string Tag, bool Self,
    int Wins, int Losses, int Ties, int Rating, int RatingDeviation, int Streak);
public sealed record ArenaUnrankedDto(string Mode, int Wins, int Losses, int Ties, int Streak);
public sealed record ArenaPlacementDto(string Mode, int Games, int Required);
public sealed record ArenaHistoryDto(long EndedUtc, string Mode, string Rival, string Hero,
    string OpponentHero, int Outcome, string Reason);
public sealed record ArenaSummaryDto(string Season, string[] Available, ArenaRankDto[] Ranks,
    ArenaHistoryDto[] History, int Participants, long UpdatedUtc, RuleOption[]? Profiles = null,
    ArenaUnrankedDto[]? Unranked = null, ArenaPlacementDto[]? Placements = null);
