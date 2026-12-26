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
/// Runtime proofs for WildAlteracBatch7 (seventh slice of AV/ONY cards). Runs as part of --alterac-batch-only.
/// </summary>
internal static partial class AlteracBatchProof
{
    private static readonly (string Id, int Dbf, CardType Type, CardClass Class, int Cost, int Atk, int Health)[] Round18Cards =
    {
        ("AV_336", 70106, CardType.MINION, CardClass.HUNTER, 9, 5, 4),
        ("AV_405", 70636, CardType.SPELL, CardClass.ROGUE, 5, 0, 0),
        ("ONY_019", 71242, CardType.MINION, CardClass.DRUID, 4, 3, 4),
        ("ONY_030", 71294, CardType.MINION, CardClass.ROGUE, 3, 1, 3),
    };

    private static readonly (string Id, int Dbf)[] Batch7Tokens =
    {
        ("AV_336e", 70112), ("ONY_019e", 71336),
    };

    private static void RunMore6()
    {
        RunCase(Registration7, "registration (seventh slice)");
        RunCase(WingCommanderIchman, "AV_336 Wing Commander Ichman");
        RunCase(ContrabandStash, "AV_405 Contraband Stash");
        RunCase(RaidNegotiator, "ONY_019 Raid Negotiator");
        RunCase(Si7Smuggler, "ONY_030 SI:7 Smuggler");
    }

    private static void Registration7()
    {
        Check(Round18Cards.Length == 4, "4 collectible cards in the seventh slice");
        foreach (var row in Round18Cards)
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
        foreach (var row in Batch7Tokens)
        {
            var card = Cards.FromId(row.Id);
            Check(card != null && card.Implemented && card.AssetId == row.Dbf, row.Id + "/" + row.Dbf + " token registered");
            Check(!card.Collectible, row.Id + " is a non-collectible token/enchantment");
        }
        Check(Cards.FromId("AV_336e")[GameTag.TAG_ONE_TURN_EFFECT] == 1, "AV_336e keeps its printed one-turn tag");
    }

    private static void WingCommanderIchman()
    {
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        ClearHand(op);
        var wisp1 = Core2026Proof.Summon(op, "CS2_231"); // 1/1
        var wisp2 = Core2026Proof.Summon(op, "CS2_231"); // 1/1
        var wisp3 = Core2026Proof.Summon(op, "CS2_231"); // 1/1
        SetDeck(p, "CS2_125", "CS2_125"); // two Grizzlies (3/3 Beasts)
        Play(g, p, "AV_336"); // 9-mana 5/4
        var first = p.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_125");
        Check(first != null && first.AttackDamage == 3 && first.Health == 3 && first.IsRush && first.Zone == p.BoardZone,
            "Battlecry summons a Beast from the deck (Grizzly 3/3) and gives it Rush");
        Check(first.AppliedEnchantments?.Any(e => e.Card.Id == "AV_336e") == true,
            "the recruited Beast carries the printed Frightful Pack enchantment");
        Check(p.DeckZone.Count == 1, "the first Grizzly left the deck");
        Core2026Proof.Attack(g, first, wisp1);
        Check(wisp1.Zone == op.GraveyardZone, "fixture: the 3/3 Grizzly kills the 1/1 Wisp");
        var beasts = p.BoardZone.Where(m => m.Card.Id == "CS2_125").ToArray();
        Check(beasts.Length == 2 && p.DeckZone.Count == 0,
            "killing a minion this turn repeats: a second Grizzly is summoned from the deck");
        var second = beasts.Single(m => m.Id != first.Id);
        Check(second.IsRush && second.AppliedEnchantments?.Any(e => e.Card.Id == "AV_336e") == true,
            "the repeated Beast also gets Rush and Frightful Pack");
        Core2026Proof.Attack(g, second, wisp2);
        Check(wisp2.Zone == op.GraveyardZone, "fixture: the second Grizzly kills the second Wisp");
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_125") == 2 && p.DeckZone.Count == 0,
            "with no Beasts left in the deck the chain stops");
        Check(wisp3.Zone == op.BoardZone && wisp3.Health == 1 && p.BoardZone.Any(m => m.Card.Id == "AV_336"),
            "the third Wisp and Ichman are untouched");
        Core2026Proof.End(g);
        g.AuraUpdate();
        Check(!p.BoardZone.Where(m => m.Card.Id == "CS2_125")
                .Any(m => m.AppliedEnchantments?.Any(e => e.Card.Id == "AV_336e") == true),
            "Frightful Pack expires at the end of the turn");

        // No kill: no repeat.
        var g2 = NewGame(CardClass.HUNTER);
        var p2 = g2.Player1;
        var op2 = p2.Opponent;
        ClearHand(p2);
        ClearHand(op2);
        var shieldbearer = Core2026Proof.Summon(op2, "EX1_405"); // 0/4 Taunt
        SetDeck(p2, "CS2_125", "CS2_125");
        Play(g2, p2, "AV_336");
        var only = p2.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_125");
        Check(only != null && p2.DeckZone.Count == 1, "fixture: one Grizzly recruited, one remains in deck");
        Core2026Proof.Attack(g2, only, shieldbearer);
        Check(shieldbearer.Zone == op2.BoardZone && shieldbearer.Health == 1 && shieldbearer.Damage == 3,
            "fixture: 3 damage leaves the 0/4 Shieldbearer alive at 1 Health");
        Check(p2.BoardZone.Count(m => m.Card.Id == "CS2_125") == 1 && p2.DeckZone.Count == 1,
            "attacking without killing a minion does not repeat the recruit");
    }

    private static void ContrabandStash()
    {
        // Two Mage Frostbolts (other class, same card played twice) are replayed; Rogue Eviscerate and a Neutral
        // Yeti are not.
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        ClearHand(op);
        SetDeck(p);
        Play(g, p, "CS2_024", op.Hero); // Frostbolt 3 damage
        Play(g, p, "CS2_024", op.Hero); // Frostbolt 3 damage
        Play(g, p, "EX1_124", op.Hero); // Eviscerate 2 damage (Rogue)
        Play(g, p, "CS2_182");          // Yeti (Neutral)
        Check(op.Hero.Damage == 10 && p.BoardZone.Count == 1 && p.HandZone.Count == 0,
            "fixture: two Frostbolts (3+3) + Combo Eviscerate (4) dealt 10; Yeti is on the board; hand is empty");
        Play(g, p, "AV_405");
        Check(op.Hero.Damage == 16,
            "Contraband Stash replays the two other-class Frostbolts (+6 damage); Rogue Eviscerate is not replayed");
        Check(p.BoardZone.Count == 1 && p.BoardZone.Single().Card.Id == "CS2_182",
            "the Neutral Yeti is not replayed");
        Check(p.HandZone.Count == 0, "replayed spells do not add cards to hand");

        // More than five other-class plays: exactly five are replayed.
        var g2 = NewGame(CardClass.ROGUE);
        var p2 = g2.Player1;
        var op2 = p2.Opponent;
        ClearHand(p2);
        ClearHand(op2);
        SetDeck(p2);
        for (int i = 0; i < 7; i++) Play(g2, p2, "CS2_008", op2.Hero); // seven Druid Moonfires (1 damage)
        Check(op2.Hero.Damage == 7 && p2.HandZone.Count == 0, "fixture: seven other-class Moonfires dealt 7 damage");
        Play(g2, p2, "AV_405");
        Check(op2.Hero.Damage == 12,
            "only five other-class plays are replayed: five Moonfires deal 5 more (7 -> 12), not all seven");
        Check(p2.HandZone.Count == 0 && p2.BoardZone.Count == 0, "no other cards were replayed or added");
    }

    private static void RaidNegotiator()
    {
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        ClearHand(op);
        var yeti = Core2026Proof.Summon(op, "CS2_182"); // 4/5
        Play(g, p, "ONY_019"); // 4-mana 3/4
        Check(p.Choice != null, "Battlecry opens a Discover choice");
        var offers = p.Choice.Choices.ToArray();
        Check(offers.Length == 3, "Discover offers three Choose One cards");
        Check(offers.All(x => g.IdEntityDic[x].Card.ChooseOne),
            "every offer is a Choose One card");
        CoreCostProof.Answer(g, offers[0]);
        Check(p.Choice == null, "the Discover resolves");
        var chosen = g.IdEntityDic[offers[0]];
        Check(chosen.Zone == p.HandZone && chosen.Card.ChooseOne, "the chosen Choose One card is added to your hand");
        Check(p.ChooseBoth && p.AppliedEnchantments?.Any(e => e.Card.Id == "ONY_019e") == true,
            "the printed Decisive enchantment makes your next Choose One card combined");
        var wrath = ToHand(p, "EX1_154"); // Wrath: Choose One - 1 damage + draw, or 3 damage
        int handBefore = p.HandZone.Count;
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        var option = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == wrath.Id && t.Target?.Id == yeti.Id);
        Check(option != null, "the combined Wrath has a play option targeting the Yeti");
        Check(g.Process(option), "the combined Wrath is played");
        Check(yeti.Damage == 4, "both Choose One effects execute: Wrath deals 1 and 3 damage (4 total), got "
            + yeti.Damage);
        Check(p.HandZone.Count == handBefore - 1 + 1,
            "the combined Wrath also draws a card; hand count stays " + handBefore);
        Check(p.UsedMana == 2, "Wrath was paid for at its normal Cost (2)");
        Check(!p.ChooseBoth && !(p.AppliedEnchantments?.Any(e => e.Card.Id == "ONY_019e") ?? false),
            "playing the Choose One card consumes Decisive and clears ChooseBoth");
    }

    private static void Si7Smuggler()
    {
        // No other SI:7 card played this game: 1-Cost minion.
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        ClearHand(p);
        ClearHand(p.Opponent);
        SetDeck(p);
        Play(g, p, "ONY_030"); // 3-mana 1/3
        Check(p.BoardZone.Count == 2 && p.BoardZone.Any(m => m.Card.Id == "ONY_030"),
            "Smuggler and one summoned minion are on the board");
        var firstSummon = p.BoardZone.Single(m => m.Card.Id != "ONY_030");
        Check(firstSummon.Card.Cost == 1, "with no other SI:7 card played, it summons a random 1-Cost minion (got "
            + firstSummon.Card.Id + " cost " + firstSummon.Card.Cost + ")");

        // One other SI:7 card played: 2-Cost minion.
        var g2 = NewGame(CardClass.ROGUE);
        var p2 = g2.Player1;
        ClearHand(p2);
        ClearHand(p2.Opponent);
        SetDeck(p2);
        Play(g2, p2, "EX1_134"); // SI:7 Agent (3-mana 3/3 Rogue)
        Check(p2.BoardZone.Any(m => m.Card.Id == "EX1_134"), "fixture: SI:7 Agent was played");
        Play(g2, p2, "ONY_030");
        var summoned = p2.BoardZone.SingleOrDefault(m => m.Card.Id != "ONY_030" && m.Card.Id != "EX1_134");
        Check(summoned != null && summoned.Card.Cost == 2,
            "one other SI:7 card played: it summons a random 2-Cost minion (got "
            + (summoned == null ? "none" : summoned.Card.Id + " cost " + summoned.Card.Cost) + ")");
        Check(p2.BoardZone.Count(m => m.Card.Id == "ONY_030") == 1 && p2.BoardZone.Count == 3,
            "SI:7 Agent, SI:7 Smuggler and the 2-Cost minion are on the board");
    }
}
