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
/// Runtime proofs for WildAlteracBatch6 (sixth slice of AV/ONY cards). Runs as part of --alterac-batch-only.
/// </summary>
internal static partial class AlteracBatchProof
{
    private static readonly (string Id, int Dbf, CardType Type, CardClass Class, int Cost, int Atk, int Health)[] Round16Cards =
    {
        ("AV_290", 70204, CardType.SPELL, CardClass.MAGE, 10, 0, 0),
        ("AV_296", 70333, CardType.MINION, CardClass.DRUID, 3, 2, 4),
        ("AV_308", 67826, CardType.MINION, CardClass.WARLOCK, 1, 2, 1),
        ("AV_710", 70202, CardType.SPELL, CardClass.ROGUE, 2, 0, 0),
    };

    private static readonly (string Id, int Dbf)[] Batch6Tokens =
    {
        ("AV_296e", 70334), ("AV_710e", 70209),
    };

    private static void RunMore5()
    {
        RunCase(Registration6, "registration (sixth slice)");
        RunCase(IcebloodTower, "AV_290 Iceblood Tower");
        RunCase(PrideSeeker, "AV_296 Pride Seeker");
        RunCase(GraveDefiler, "AV_308 Grave Defiler");
        RunCase(Reconnaissance, "AV_710 Reconnaissance");
    }

    private static void Registration6()
    {
        Check(Round16Cards.Length == 4, "4 collectible cards in the sixth slice");
        foreach (var row in Round16Cards)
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
        Check(Cards.FromId("AV_290")[(GameTag)2311] == 1 && Cards.FromId("AV_290")[GameTag.QUEST_PROGRESS_TOTAL] == 3,
            "AV_290 keeps its exported objective identity and 3-turn clock");
        foreach (var row in Batch6Tokens)
        {
            var card = Cards.FromId(row.Id);
            Check(card != null && card.Implemented && card.AssetId == row.Dbf, row.Id + "/" + row.Dbf + " token registered");
            Check(!card.Collectible, row.Id + " is a non-collectible token/enchantment");
        }
    }

    private static void IcebloodTower()
    {
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        ClearHand(p);
        ClearHand(p.Opponent);
        // Six Fireballs cover both the normal turn-start draws and the three end-of-turn casts.
        SetDeck(p, "CS2_029", "CS2_029", "CS2_029", "CS2_029", "CS2_029", "CS2_029");
        var tower = Play(g, p, "AV_290"); // 10-mana objective
        Check(ObjectiveRules.IsActive(tower), "Iceblood Tower is installed as an active objective");
        Check(p.DeckZone.Count == 6 && p.HandZone.Count == 0, "fixture: six Fireballs in deck, empty hand");
        int d0 = p.Hero.Damage + p.Opponent.Hero.Damage;
        Core2026Proof.End(g); // end of your first turn: cast one spell from deck
        int d1 = p.Hero.Damage + p.Opponent.Hero.Damage;
        Check(p.DeckZone.Count == 5 && p.HandZone.Count == 0 && d1 - d0 == 6,
            "at the end of your turn one spell is cast from your deck: a Fireball deals 6 to a hero");
        Check(p.HandZone.Count == 0 && ObjectiveRules.IsActive(tower), "the cast spell is consumed, not kept in hand; the objective stays");
        Core2026Proof.End(g); // opponent's turn ends: your turn starts and draws one Fireball, no cast
        Check(p.DeckZone.Count == 4 && p.HandZone.Count == 1 && p.Hero.Damage + p.Opponent.Hero.Damage == d1,
            "the objective does not trigger at the end of the opponent's turn (only the normal turn-start draw happens)");
        Core2026Proof.End(g); // your second turn end
        int d2 = p.Hero.Damage + p.Opponent.Hero.Damage;
        Check(p.DeckZone.Count == 3 && p.HandZone.Count == 1 && d2 - d0 == 12,
            "second end of turn: a second Fireball is cast from the deck (deck 4 -> 3)");
        Core2026Proof.End(g);
        Core2026Proof.End(g); // your third turn end
        int d3 = p.Hero.Damage + p.Opponent.Hero.Damage;
        Check(p.DeckZone.Count == 1 && p.HandZone.Count == 2 && d3 - d0 == 18,
            "third end of turn: the third Fireball is cast from the deck (deck 2 -> 1)");
        Check(!ObjectiveRules.IsActive(tower) && tower.Zone == p.GraveyardZone,
            "after three turns the objective retires to the graveyard");
        Core2026Proof.End(g);
        Core2026Proof.End(g); // fourth turn end: nothing left
        Check(p.DeckZone.Count == 0 && p.HandZone.Count == 3 && p.Hero.Damage + p.Opponent.Hero.Damage == d3,
            "no further spell is cast after the objective expires");
    }

    private static void PrideSeeker()
    {
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        ClearHand(p);
        ClearHand(p.Opponent);
        var druid = ToHand(p, "EX1_165"); // Druid of the Claw: 5-Cost Choose One minion
        var yeti = ToHand(p, "CS2_182");  // 4-Cost non-Choose-One minion
        int baseCost = druid.Cost;
        Check(druid.Card.ChooseOne && baseCost >= 2 && yeti.Cost == 4,
            "fixture: Druid of the Claw is a Choose One card costing " + baseCost + "; Yeti is a 4-Cost non-Choose-One card");
        Play(g, p, "AV_296"); // 3-mana 2/4
        g.AuraUpdate();
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "AV_296e") == true,
            "Battlecry attaches the printed Grown Up enchantment to the controller");
        Check(druid.Cost == baseCost - 2 && yeti.Cost == 4,
            "the next Choose One card costs (2) less (Druid " + baseCost + " -> " + (baseCost - 2)
            + "); non-Choose-One cards are unchanged");
        Core2026Proof.PlayEntity(g, p, yeti); // non-Choose-One card
        g.AuraUpdate();
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "AV_296e") == true && druid.Cost == baseCost - 2,
            "playing a non-Choose-One card does not consume the discount");
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        var branch = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == druid.Id && t.ChooseOne == 1);
        Check(branch != null, "the discounted Choose One card has a play branch");
        Check(g.Process(branch), "the discounted Choose One card is played");
        Check(p.UsedMana == baseCost - 2,
            "the Choose One card is played for its discounted Cost (" + (baseCost - 2) + "), UsedMana=" + p.UsedMana);
        g.AuraUpdate();
        Check(!(p.AppliedEnchantments?.Any(e => e.Card.Id == "AV_296e") ?? false),
            "playing a Choose One card consumes Grown Up");
        Check(druid.Cost == baseCost, "remaining Choose One cards return to their full Cost (" + baseCost + ")");
        Check(p.BoardZone.Count(m => m.Controller == p && m.Card.Id.StartsWith("EX1_165")) == 1,
            "the discounted Choose One card was played (board: " + string.Join(",", p.BoardZone.Select(m => m.Card.Id)) + ")");
    }

    private static void GraveDefiler()
    {
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        ClearHand(p);
        ClearHand(p.Opponent);
        var felfire = ToHand(p, "AV_281");       // Felfire, Fel spell
        var fullBlown = ToHand(p, "AV_285");     // Full-Blown Evil, Fel spell
        var fireball = ToHand(p, "CS2_029");     // Fire spell (not Fel)
        var yeti = ToHand(p, "CS2_182");         // minion
        Play(g, p, "AV_308"); // 1-mana 2/1
        Check(p.Choice != null, "Battlecry opens a hand selection");
        var offers = p.Choice.Choices.ToArray();
        Check(offers.Length == 2 && offers.Contains(felfire.Id) && offers.Contains(fullBlown.Id)
            && !offers.Contains(fireball.Id) && !offers.Contains(yeti.Id),
            "only Fel spells in hand are offered (Felfire and Full-Blown Evil; Fireball and Yeti excluded)");
        CoreCostProof.Answer(g, offers.First(x => x == fullBlown.Id));
        Check(p.Choice == null, "the selection resolves");
        Check(p.HandZone.Count == 5 && p.HandZone.Count(h => h.Card.Id == "AV_285") == 2
            && p.HandZone.Count(h => h.Card.Id == "AV_281") == 1
            && p.HandZone.Count(h => h.Card.Id == "CS2_029") == 1
            && p.HandZone.Count(h => h.Card.Id == "CS2_182") == 1,
            "you get a copy of the chosen Fel spell; the other hand cards remain single");
        var copies = p.HandZone.Where(h => h.Card.Id == "AV_285").ToArray();
        Check(copies.Length == 2 && copies[0].Id != copies[1].Id && copies.Any(c => c.Id == fullBlown.Id),
            "the copy is a distinct card entity and the original stays in hand");
        Check(copies.All(c => c.Cost == 3), "the copy has the same printed Cost as the original (3)");

        // No Fel spell in hand: no selection and no copy.
        var g2 = NewGame(CardClass.WARLOCK);
        var p2 = g2.Player1;
        ClearHand(p2);
        ClearHand(p2.Opponent);
        ToHand(p2, "CS2_029"); // Fire spell
        ToHand(p2, "CS2_182"); // minion
        ToHand(p2, "CS2_231"); // minion
        Play(g2, p2, "AV_308");
        Check(p2.Choice == null && p2.HandZone.Count == 3,
            "with no Fel spell in hand the Battlecry does nothing (no choice, no copy)");
    }

    private static void Reconnaissance()
    {
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        ClearHand(p);
        ClearHand(p.Opponent);
        Play(g, p, "AV_710"); // 2-mana Rogue spell
        Check(p.Choice != null, "Discover opens a choice of three cards");
        var offers = p.Choice.Choices.ToArray();
        Check(offers.Length == 3, "Discover offers three Deathrattle minions");
        Check(offers.All(x =>
        {
            var card = g.IdEntityDic[x].Card;
            return card.Type == CardType.MINION && card.Class != CardClass.ROGUE
                && card.Class != CardClass.NEUTRAL && card[GameTag.DEATHRATTLE] == 1;
        }), "every offer is a Deathrattle minion from another class (no Rogue or Neutral card)");
        int chosenId = offers[0];
        var chosen = (Minion)g.IdEntityDic[chosenId];
        string chosenCardId = chosen.Card.Id;
        int printedCost = chosen.Card.Cost;
        CoreCostProof.Answer(g, chosenId);
        Check(p.Choice == null, "the Discover choice resolves");
        Check(chosen.Zone == p.HandZone && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == chosenCardId,
            "the chosen Deathrattle minion is added to your hand");
        Check(chosen.AppliedEnchantments?.Any(e => e.Card.Id == "AV_710e") == true,
            "it receives the printed Contracted enchantment");
        Check(chosen.Cost == Math.Max(0, printedCost - 2),
            "the discovered minion costs (2) less while in hand (" + printedCost + " -> " + chosen.Cost + ")");
    }
}
