using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using static Core2026Proof;

internal static class ReservePrintingProof
{
    [GroupProof("reserve-printings")]
    internal static void Run()
    {
        foreach (var (id, dbf) in new[] { ("CORE_ICC_466", 95744), ("CORE_ICC_910", 95757), ("CORE_MAW_017", 118027) })
        {
            var card = Cards.FromId(id);
            var other = Cards.FromId(id.Substring(5));
            Core2026Proof.Check(card.AssetId == dbf && ConstructedIds.DeckCard(dbf) == card && card.IsSameCardAs(other) &&
                card.Implemented && WildCatalog.IsConstructed(id) && !WildCatalog.IsAdmitted(id),
                id + " is its own playable printing with a shared copy limit");
        }
        var game = WildSetsProof.CreateGame(702, GenerationFormat.Wild);
        var player = game.Player1;
        var gang = Add(player, "CORE_ICC_466");
        Generic.AddEnchantmentBlock(game, Cards.FromId("AT_045e"), gang, gang);
        PlayEntity(game, player, gang);
        Core2026Proof.Check(player.BoardZone.Count == 2 && player.BoardZone[1].Id != gang.Id &&
            player.BoardZone[1].Card.AssetId == 95744 && player.BoardZone[1].Health == 4 &&
            player.BoardZone[1].HasTaunt, "reserve summon inherits the enchantment");
        Play(game, player, "CORE_ICC_910", player.Opponent.Hero);
        Core2026Proof.Check(player.Opponent.Hero.Damage == 1, "reserve Combo still targets a hero");
        Core2026Proof.Check(Cards.FromId("MAW_017").IsRace(Race.DRAENEI) && Cards.FromId("CORE_MAW_017").Races.Count == 0,
            "only the original Class Action Lawyer counts as a Draenei");
        var target = Summon(player.Opponent, "CS2_182");
        Play(game, player, "CORE_MAW_017");
        Core2026Proof.Check(target.Health == 5, "the reserve lawyer still checks for Neutral cards");
        foreach (var card in player.DeckZone.ToArray()) player.DeckZone.Remove(card);
        Play(game, player, "CORE_MAW_017", target);
        Core2026Proof.Check(target.Health == 1 && target.AttackDamage == 1, "reserve lawyer activates on a pure deck");
        Core2026Proof.Check(HsSim.Canonical.State(game) == HsSim.Canonical.State(
            Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools)), "reserve snapshot and printings");
        Console.WriteLine("PASS reserve printings: CORE_ICC_466, CORE_ICC_910, CORE_MAW_017");
    }
}
