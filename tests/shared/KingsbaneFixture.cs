using System.Linq;

// DBF-only regression vector for the reported 37.2 Wild list. Test assemblies only.
internal static class KingsbaneFixture
{
    internal const int Hero = 930;
    internal static readonly (int dbId, int qty)[] Main =
    {
        (459, 2), (1064, 2), (42665, 2), (42801, 2), (43237, 2), (47035, 1), (60023, 2),
        (61154, 2), (62889, 2), (62892, 1), (63359, 1), (66939, 1), (69623, 2), (71781, 1),
        (72119, 1), (79767, 1), (86092, 1), (88403, 2), (90586, 2), (90749, 1), (90808, 2),
        (97215, 2), (98377, 1), (103662, 1), (107762, 1), (117697, 2),
    };
    internal static readonly (int dbId, int qty, int owner)[] Band =
    {
        (53756, 1, 90749), (72333, 1, 90749), (110756, 1, 90749),
    };
    internal static string Code => DeckCodeText.Write(1, Hero, Main, Band);

    // Alternate permitted printings deliberately mixed with original copies.
    internal static string HistoricalCode => DeckCodeText.Write(1, Hero,
        Main.Select(row => (row.dbId switch { 79767 => 111689, 103662 => 110087, _ => row.dbId },
            row.dbId == 42665 ? 1 : row.qty)).Append((95721, 1)),
        Band.Select(row => (row.dbId == 53756 ? 95744 : row.dbId, row.qty, row.owner)));
}
