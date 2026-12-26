namespace SoloStone.Server.Core;

// Current persistent MMR snapshot for matchmaking, derived from the append-only match journal.
// Each mode is its own pool: standard_ranked and wild_ranked keep separate ranked ladders, while
// standard_casual (and any other unranked mode) keeps its own hidden casual rating. Ranked and
// unranked never cross-update and normal queues never read ranked MMR.
//
// Provisional is only meaningful for ranked modes: it is true until the player has finished
// PlacementGames (10) all-time ranked games in that mode. Unranked ratings are never provisional.
public readonly record struct MatchRating(double Rating, double RatingDeviation, double Volatility, int Games, bool Provisional)
{
    // Covers per-game Glicko-2 parameters, placement rules and queue windows for this build.
    public const string Policy = "glicko2-1v1-v1";

    // Old journals predate the timestamp. Retain their exact historical ordering. A new
    // record with a missing date or an unknown policy cannot silently use a different era.
    public static DateTimeOffset? CompletionTime(MatchHeader header, ReplayRecord final, DateTime legacyFileUtc)
    {
        if (header.RatingPolicy == null && final.SettledUtcMs == null)
        {
            var fallback = new DateTimeOffset(legacyFileUtc, TimeSpan.Zero);
            return DateTimeOffset.FromUnixTimeSeconds(fallback.ToUnixTimeSeconds());
        }
        if (header.RatingPolicy != Policy || final.SettledUtcMs is not long ms || ms <= 0 || ms > 253402271999999L)
            return null;
        return DateTimeOffset.FromUnixTimeMilliseconds(ms);
    }

    public static bool Ranked(string mode) => mode is "standard_ranked" or "wild_ranked";

    public static MatchRating Unrated(string mode) => new(Glicko2Rating.Initial.Rating,
        Glicko2Rating.Initial.RatingDeviation, Glicko2Rating.Initial.Volatility, 0, Ranked(mode));
}
