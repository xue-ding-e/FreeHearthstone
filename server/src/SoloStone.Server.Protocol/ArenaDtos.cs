namespace SoloStone.Server.Protocol;

// An opt-in, read-only player view. The connection supplies the authenticated identity.
// Full replay headers, proof keys, private cards, addresses and opponent IDs are not fields.
public sealed record ArenaQueryDto(string Season = "all", int? Capabilities = null);
public sealed record QueueRequestDto(string Mode, bool Join);
public sealed record QueueStateDto(string Mode, bool Queued, string Status);
public sealed record ArenaRankDto(string Mode, int Rank, string Name, string Tag, bool Self,
    int Wins, int Losses, int Ties, int Stars, int Streak);
public sealed record ArenaHistoryDto(long EndedUtc, string Mode, string Rival, string Hero,
    string OpponentHero, int Outcome, string Reason);
public sealed record ArenaSummaryDto(string Season, string[] Available, ArenaRankDto[] Ranks,
    ArenaHistoryDto[] History, int Participants, long UpdatedUtc, RuleOption[]? Profiles = null);
