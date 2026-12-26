using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using static Core2026Proof;

internal static class HarthStonebrewProof
{
    private static readonly int[][] Expected =
    {
        [81206, 81963, 80819, 80644, 78345, 113196, 79503, 113199],
        [81973, 80708, 72598, 78355, 78317, 78325, 86731, 78338],
        [73906, 80645, 78354, 87301, 86190, 86733, 78320, 78353],
        [102323, 102322, 102334, 102321, 102331, 102327, 102330, 102335],
        [46589, 46107, 43417, 233, 46874, 43288, 42656, 43294],
        [43363, 43359, 1091, 585, 102190, 43398, 76299, 69604],
        [581, 192, 587, 138, 172, 315, 662, 1080],
        [57476, 56556, 56554, 59039, 61949, 56394, 56555, 56445],
        [57416, 57160, 55907, 55210, 55166, 54874, 54871, 55245],
        [415, 2304, 1158, 1016, 2949, 2037, 365, 68548],
        [46067, 95744, 45995, 102227, 76310, 76320, 48111, 41159],
        [46299, 45195, 43415, 69676, 631, 46056, 95688, 43128],
        [636, 2279, 22, 69535, 69645, 1805, 2262, 69549]
    };

    [GroupProof("harth-stonebrew")]
    internal static void Run()
    {
        for (int i = 0; i < Expected.Length; i++)
        {
            var game = WildSetsProof.CreateGame(101 + i, GenerationFormat.Wild);
            var player = game.Player1;
            var old = Enumerable.Range(0, i % 10).Select(_ => Add(player, "CS2_182")).ToArray();
            var other = Add(player.Opponent, "CS2_029");
            Summon(player, "LOE_077");
            game.Random.ConfigurePuzzle(i < 3 ? [11, 3] : [11], i < 3 ? [0, i] : [i - 2]);
            int deckSize = player.DeckZone.Count;
            var source = Play(game, player, i % 2 == 0 ? "GIFT_01" : "CORE_GIFT_01");
            Core2026Proof.Check(player.HandZone.Select(c => c.Card.AssetId).SequenceEqual(Expected[i]) &&
                player.HandZone.All(c => c.Card.Implemented && c[GameTag.CREATOR] == source.Id),
                "hand order, exact versions and creation source " + i);
            Core2026Proof.Check(old.All(c => c[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME &&
                !player.DiscardedEntities.Contains(c.Id)) && player.Opponent.HandZone.Single() == other &&
                player.DeckZone.Count == deckSize, "private replacement does not discard or draw");
            var snapshot = Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools);
            var state = HsSim.Canonical.State(game);
            foreach (var copy in new[] { snapshot, game.CloneExact(history: true) })
            {
                Core2026Proof.Check(HsSim.Canonical.State(copy) == state, "Harth state restores exactly");
                var restored = copy.Player1;
                var before = restored.HandZone.Select(c => c.Id).ToArray();
                var rng = copy.Random.DrawCount;
                Play(copy, copy.Player1, "GIFT_01");
                Core2026Proof.Check(before.SequenceEqual(restored.HandZone.Select(c => c.Id)) &&
                    rng == copy.Random.DrawCount, "another Battlecry cannot reroll the hand");
            }
            if (i == 0)
            {
                End(game);
                Play(game, game.Player2, "GIFT_01");
                Core2026Proof.Check(game.Player2.HandZone.Count == 8, "the limit belongs to each player");
            }
        }
        var tags = new Dictionary<GameTag,int> { [GameTag.HEALTH] = 30 };
        foreach (var key in new[] {39000, 39520, 40000, 45000, 45999}) tags[(GameTag)key] = 1;
        Core2026Proof.Check(PowerHistoryBuilder.SnapshotTags(tags).Single().Key == GameTag.HEALTH,
            "the client cannot see per-player state from these modules");
        Console.WriteLine("PASS Harth: 13 ordered hands, Brann, reserve ID, clone, snapshot, per-player use and privacy");
    }
}
