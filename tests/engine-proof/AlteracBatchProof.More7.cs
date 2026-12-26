using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

/// <summary>
/// Runtime proofs for WildAlteracBatch8 (eighth slice of AV cards). Runs as part of --alterac-batch-only.
/// </summary>
internal static partial class AlteracBatchProof
{
    private static readonly (string Id, int Dbf, CardType Type, CardClass Class, int Cost, int Atk, int Health)[] Round20Cards =
    {
        ("AV_115", 67873, CardType.MINION, CardClass.MAGE, 2, 2, 3),
        ("AV_317", 67825, CardType.SPELL, CardClass.WARLOCK, 4, 0, 0),
        ("AV_331", 70027, CardType.MINION, CardClass.PRIEST, 4, 1, 4),
    };

    private static readonly (string Id, int Dbf)[] Batch8Tokens =
    {
        ("AV_115e5", 75840), ("AV_317e", 70000), ("AV_331e2", 82325),
    };

    private static void RunMore7()
    {
        RunCase(Registration8, "registration (eighth slice)");
        RunCase(AmplifiedSnowflurry, "AV_115 Amplified Snowflurry");
        RunCase(TamsinsPhylactery, "AV_317 Tamsin's Phylactery");
        RunCase(NajakHexxen, "AV_331 Najak Hexxen");
    }

    private static void Registration8()
    {
        Check(Round20Cards.Length == 3, "3 collectible cards in the eighth slice");
        foreach (var row in Round20Cards)
        {
            var card = Cards.FromId(row.Id);
            Check(card != null && card.Implemented, row.Id + " is implemented");
            Check(card.AssetId == row.Dbf, row.Id + " DBF matches " + row.Dbf);
            Check(card.Type == row.Type && card.Class == row.Class && card.Cost == row.Cost,
                row.Id + " printed type/class/cost");
            if (row.Type == CardType.MINION || row.Type == CardType.WEAPON)
                Check(card.ATK == row.Atk && card.Health == row.Health, row.Id + " printed stats");
            Check((int)card.Set == Alterac, row.Id + " belongs to Alterac Valley set 1626");
            Check(card.ExcludeFromLegacyRandomPools, row.Id + " excluded from legacy random pools");
            Check(WildCatalog.IsConstructed(row.Id), row.Id + " is Wild deck legal");
        }
        foreach (var row in Batch8Tokens)
        {
            var card = Cards.FromId(row.Id);
            Check(card != null && card.Implemented && card.AssetId == row.Dbf, row.Id + "/" + row.Dbf + " token registered");
            Check(!card.Collectible, row.Id + " is a non-collectible token/enchantment");
        }
    }

    private static void AmplifiedSnowflurry()
    {
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        ClearHand(op);
        var yeti = Core2026Proof.Summon(op, "CS2_182"); // 4/5
        Play(g, p, "AV_115"); // 2-mana 2/3
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "AV_115e5") == true,
            "Battlecry attaches the printed Icy enchantment to the controller");
        p.BaseMana = 0; p.UsedMana = 0; p.TemporaryMana = 0;
        var power = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER
            && t.Target?.Id == yeti.Id);
        Check(power != null, "the next hero power costs (0) and is usable with 0 Mana on a target");
        Check(g.Process(power), "the discounted Fireblast resolves");
        Check(p.UsedMana == 0, "the hero power was free (0 Mana spent)");
        Check(yeti.Damage == 1 && yeti.Zone == op.BoardZone, "Fireblast deals 1 damage to the targeted Yeti");
        Check(yeti.IsFrozen, "the target of the next hero power is Frozen");
        Check(!(p.AppliedEnchantments?.Any(e => e.Card.Id == "AV_115e5") ?? false),
            "Icy is consumed by the hero power");
        p.Hero.HeroPower.IsExhausted = false;
        p.BaseMana = 0; p.UsedMana = 0; p.TemporaryMana = 0;
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER),
            "afterwards the hero power costs (2) again and cannot be used with 0 Mana");

        // A hero power without a target still costs (0) and consumes Icy without errors.
        var g2 = NewGame(CardClass.SHAMAN);
        var p2 = g2.Player1;
        ClearHand(p2);
        ClearHand(p2.Opponent);
        Play(g2, p2, "AV_115");
        p2.BaseMana = 0; p2.UsedMana = 0; p2.TemporaryMana = 0;
        var totemPower = p2.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
        Check(totemPower != null && g2.Process(totemPower) && p2.UsedMana == 0,
            "a non-targeted hero power (Totemic Call) is also free");
        Check(p2.BoardZone.Count == 2 && p2.BoardZone.Any(m => m.Card.Id == "AV_115")
            && p2.BoardZone.Any(m => m.Card.Id != "AV_115") && p2.Hero.HeroPower != null,
            "Totemic Call summons a totem (board=" + string.Join(",", p2.BoardZone.Select(m => m.Card.Id))
            + ", hp=" + p2.Hero.HeroPower?.Card.Id + ", used=" + p2.UsedMana + ")");
        Check(!(p2.AppliedEnchantments?.Any(e => e.Card.Id == "AV_115e5") ?? false),
            "Icy is consumed by a non-targeted hero power too");
    }

    private static void TamsinsPhylactery()
    {
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        ClearHand(op);
        var leper = Core2026Proof.Summon(p, "EX1_029"); // Leper Gnome: Deathrattle deal 2 to enemy hero
        var friendlyWisp = Core2026Proof.Summon(p, "CS2_231"); // no Deathrattle
        var enemyWisp = Core2026Proof.Summon(op, "CS2_231");
        Core2026Proof.Kill(g, leper);
        Core2026Proof.Kill(g, friendlyWisp);
        Core2026Proof.Kill(g, enemyWisp);
        Check(op.Hero.Damage == 2 && p.Hero.Damage == 0,
            "fixture: the friendly Leper Gnome's Deathrattle dealt 2 to the enemy hero");
        var yeti1 = Core2026Proof.Summon(p, "CS2_182"); // 4/5
        var yeti2 = Core2026Proof.Summon(p, "CS2_182"); // 4/5
        var enemyGrizzly = Core2026Proof.Summon(op, "CS2_125");
        Play(g, p, "AV_317"); // 4-mana Warlock spell
        Check(p.Choice != null, "the Discover choice opens from recorded friendly Deathrattle deaths");
        var offers = p.Choice.Choices.ToArray();
        Check(offers.Length == 1 && g.IdEntityDic[offers[0]].Card.Id == "EX1_029",
            "only the friendly dead Leper Gnome is offered (dead friendly Wisp and enemy minions excluded)");
        CoreCostProof.Answer(g, offers[0]);
        Check(p.Choice == null, "the Discover choice resolves");
        Check(yeti1.AppliedEnchantments?.Any(e => e.Card.Id == "AV_317e") == true
            && yeti2.AppliedEnchantments?.Any(e => e.Card.Id == "AV_317e") == true,
            "every friendly minion receives the printed Lich Perfume enchantment");
        Check(!(enemyGrizzly.AppliedEnchantments?.Any(e => e.Card.Id == "AV_317e") ?? false),
            "enemy minions do not receive the copied Deathrattle");
        Core2026Proof.Kill(g, yeti1);
        Check(op.Hero.Damage == 4,
            "when an enchanted friendly minion dies, the copied Leper Gnome Deathrattle triggers (enemy hero 2 -> 4)");
        Check(yeti2.Zone == p.BoardZone, "the other enchanted Yeti is still alive");
        Core2026Proof.Kill(g, yeti2);
        Check(op.Hero.Damage == 6,
            "the second enchanted minion also triggers the copied Deathrattle (enemy hero 4 -> 6)");
        Core2026Proof.Kill(g, enemyGrizzly);
        Check(op.Hero.Damage == 6, "killing the unenchanted enemy minion triggers no copied Deathrattle");

        // No friendly Deathrattle death: no Discover and no enchantment.
        var g2 = NewGame(CardClass.WARLOCK);
        var p2 = g2.Player1;
        ClearHand(p2);
        ClearHand(p2.Opponent);
        var wisp = Core2026Proof.Summon(p2, "CS2_231");
        var yeti = Core2026Proof.Summon(p2, "CS2_182");
        Core2026Proof.Kill(g2, wisp);
        Play(g2, p2, "AV_317");
        Check(p2.Choice == null && !(yeti.AppliedEnchantments?.Any(e => e.Card.Id == "AV_317e") ?? false)
            && p2.HandZone.Count == 0,
            "no friendly Deathrattle minion died: nothing is offered and no Deathrattle is granted");
    }

    private static void NajakHexxen()
    {
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        ClearHand(op);
        var grizzly = Core2026Proof.Summon(op, "CS2_125"); // 3/3
        var najak = (Minion)Play(g, p, "AV_331", grizzly); // 4-mana 1/4
        Check(grizzly.Controller == p && grizzly.Zone == p.BoardZone && !op.BoardZone.Any(m => m.Id == grizzly.Id),
            "Battlecry takes control of the targeted enemy minion");
        Check(p.BoardZone.Count == 2 && najak.Zone == p.BoardZone && op.BoardZone.Count == 0,
            "Najak and the stolen Grizzly are on your board; the opponent's board is empty");
        Check(najak[GameTag.TAG_SCRIPT_DATA_NUM_1] == grizzly.Id
            && najak.AppliedEnchantments?.Any(e => e.Card.Id == "AV_331e2") == true,
            "Najak records the stolen entity and carries the printed Dark Concoction marker");
        Core2026Proof.Kill(g, najak);
        Check(grizzly.Controller == op && grizzly.Zone == op.BoardZone && !p.BoardZone.Any(m => m.Id == grizzly.Id),
            "Deathrattle: when Najak dies, the stolen Grizzly is given back to its owner");
        Check(grizzly.AttackDamage == 3 && grizzly.Health == 3 && grizzly.Zone == op.BoardZone,
            "the returned minion keeps its 3/3 stats");
        Check(p.BoardZone.Count == 0 && op.BoardZone.Count == 1, "only the returned Grizzly remains on the board");

        // If the stolen minion died first, Najak's Deathrattle gives nothing back.
        var g2 = NewGame(CardClass.PRIEST);
        var p2 = g2.Player1;
        var op2 = p2.Opponent;
        ClearHand(p2);
        ClearHand(op2);
        var grizzly2 = Core2026Proof.Summon(op2, "CS2_125");
        var najak2 = (Minion)Play(g2, p2, "AV_331", grizzly2);
        Check(grizzly2.Controller == p2 && p2.BoardZone.Count == 2, "fixture: the Grizzly was stolen");
        Core2026Proof.Kill(g2, grizzly2);
        Check(grizzly2.Zone == p2.GraveyardZone && p2.BoardZone.Count == 1, "fixture: the stolen Grizzly dies first");
        Core2026Proof.Kill(g2, najak2);
        Check(op2.BoardZone.Count == 0 && !op2.BoardZone.Any(m => m.Card.Id == "CS2_125") && p2.BoardZone.Count == 0,
            "if the stolen minion already died, Najak's Deathrattle gives nothing back");
    }
}
