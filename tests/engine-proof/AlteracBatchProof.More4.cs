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
/// Runtime proofs for WildAlteracBatch5 (fifth slice of AV/ONY cards). Runs as part of --alterac-batch-only.
/// </summary>
internal static partial class AlteracBatchProof
{
    private static readonly (string Id, int Dbf, CardType Type, CardClass Class, int Cost, int Atk, int Health)[] Round13Cards =
    {
        ("AV_119", 70012, CardType.SPELL, CardClass.WARRIOR, 2, 0, 0),
        ("ONY_003", 71228, CardType.MINION, CardClass.NEUTRAL, 3, 1, 5),
        ("ONY_029", 71290, CardType.SPELL, CardClass.MAGE, 10, 0, 0),
        ("ONY_032", 71289, CardType.SPELL, CardClass.ROGUE, 2, 0, 0),
        ("ONY_033", 67758, CardType.SPELL, CardClass.WARLOCK, 6, 0, 0),
        ("ONY_036", 68262, CardType.MINION, CardClass.DEMONHUNTER, 4, 5, 4),
    };

    private static readonly (string Id, int Dbf)[] Batch5Tokens =
    {
        ("AV_119e", 70013),
    };

    private static void RunMore4()
    {
        RunCase(Registration5, "registration (fifth slice)");
        RunCase(ToTheFront, "AV_119 To the Front!");
        RunCase(WhelpBonker, "ONY_003 Whelp Bonker");
        RunCase(DrakefireAmulet, "ONY_029 Drakefire Amulet");
        RunCase(ToothOfNefarian, "ONY_032 Tooth of Nefarian");
        RunCase(Impfestation, "ONY_033 Impfestation");
        RunCase(RazorglaiveSentinel, "ONY_036 Razorglaive Sentinel");
    }

    private static void Registration5()
    {
        Check(Round13Cards.Length == 6, "6 collectible cards in the fifth slice");
        foreach (var row in Round13Cards)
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
        Check(Cards.FromId("ONY_029")[GameTag.TRADEABLE] == 1, "ONY_029 keeps its printed Tradeable tag");
        foreach (var row in Batch5Tokens)
        {
            var card = Cards.FromId(row.Id);
            Check(card != null && card.Implemented && card.AssetId == row.Dbf, row.Id + "/" + row.Dbf + " token registered");
            Check(!card.Collectible, row.Id + " is a non-collectible token/enchantment");
        }
    }

    private static void ToTheFront()
    {
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        ClearHand(p);
        ClearHand(p.Opponent);
        var wisp = ToHand(p, "CS2_231");       // 0
        var goldshire = ToHand(p, "CS1_042");  // 1
        var raptor = ToHand(p, "CS2_172");     // 2
        var grizzly = ToHand(p, "CS2_125");    // 3
        var yeti = ToHand(p, "CS2_182");       // 4
        var doomguard = ToHand(p, "EX1_310");  // 5
        var fireball = ToHand(p, "CS2_029");   // 4 spell
        Play(g, p, "AV_119");
        g.AuraUpdate();
        Check(goldshire.Cost == 1 && raptor.Cost == 1 && grizzly.Cost == 1,
            "1-, 2- and 3-Cost minions are floored at (1)");
        Check(yeti.Cost == 2 && doomguard.Cost == 3, "4- and 5-Cost minions get (2) less (4 -> 2, 5 -> 3)");
        Check(wisp.Cost == 1, "even a 0-Cost minion is floored at (1) by 'not less than 1'");
        Check(fireball.Cost == 4, "spells in hand are unaffected");
        var lateYeti = ToHand(p, "CS2_182");
        g.AuraUpdate();
        Check(lateYeti.Cost == 2, "a minion added to hand later this turn also costs (2) less (4 -> 2)");
        Core2026Proof.End(g);
        g.AuraUpdate();
        Check(!(p.AppliedEnchantments?.Any(e => e.Card.Id == "AV_119e") ?? false), "AV_119e expires at end of turn");
        Check(wisp.Cost == 0 && goldshire.Cost == 1 && raptor.Cost == 2 && grizzly.Cost == 3
            && yeti.Cost == 4 && doomguard.Cost == 5 && lateYeti.Cost == 4,
            "all minion Costs return to normal at end of turn");
    }

    private static void WhelpBonker()
    {
        // Honorable Kill (exact 2 damage on a 0-Attack 0/2 Target Dummy), Frenzy (surviving 1 damage), and both
        // triggers coexisting on the same copy.
        var g = NewGame();
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        ClearHand(op);
        var bonker = (Minion)Play(g, p, "ONY_003"); // 1/5
        var dummy1 = Core2026Proof.Summon(op, "GVG_093"); // 0/2 Taunt
        var dummy2 = Core2026Proof.Summon(op, "GVG_093");
        Generic.AddEnchantmentBlock(g, Cards.FromId("AV_401e"), bonker, bonker); // +1/+1 -> 2/6
        Check(bonker.AttackDamage == 2 && bonker.Health == 6 && dummy1.AttackDamage == 0 && dummy1.Health == 2,
            "fixture: Whelp Bonker is buffed to 2/6; Target Dummies are 0/2");
        int deck = p.DeckZone.Count, hand = p.HandZone.Count;
        Core2026Proof.Attack(g, bonker, dummy1);
        Check(dummy1.Zone == op.GraveyardZone && bonker.Health == 6,
            "fixture: 2 Attack kills the 0/2 Target Dummy exactly with no retaliation");
        Check(p.DeckZone.Count == deck - 1 && p.HandZone.Count == hand + 1, "Honorable Kill draws a card");
        deck = p.DeckZone.Count; hand = p.HandZone.Count;
        Ping(g, op.Hero, bonker, 1);
        Check(bonker.Health == 5, "fixture: Whelp Bonker survives 1 damage (6 -> 5)");
        Check(p.DeckZone.Count == deck - 1 && p.HandZone.Count == hand + 1, "Frenzy after surviving damage draws a card");
        deck = p.DeckZone.Count; hand = p.HandZone.Count;
        Ping(g, op.Hero, bonker, 1);
        Check(bonker.Health == 4 && p.DeckZone.Count == deck && p.HandZone.Count == hand,
            "Frenzy triggers only once");
        deck = p.DeckZone.Count; hand = p.HandZone.Count;
        Core2026Proof.Attack(g, bonker, dummy2);
        Check(dummy2.Zone == op.GraveyardZone && p.DeckZone.Count == deck - 1 && p.HandZone.Count == hand + 1,
            "Honorable Kill still draws after Frenzy has been spent");

        // Overkill is not Honorable Kill.
        var g2 = NewGame();
        var p2 = g2.Player1;
        var op2 = p2.Opponent;
        ClearHand(p2);
        ClearHand(op2);
        var overkillBonker = (Minion)Play(g2, p2, "ONY_003");
        Generic.AddEnchantmentBlock(g2, Cards.FromId("AV_125e"), overkillBonker, overkillBonker); // +2/+2 -> 3/7
        var overkillDummy = Core2026Proof.Summon(op2, "GVG_093"); // 0/2
        int deck2 = p2.DeckZone.Count;
        Core2026Proof.Attack(g2, overkillBonker, overkillDummy);
        Check(overkillDummy.Zone == op2.GraveyardZone && overkillBonker.Health == 7,
            "fixture: 3 Attack overkills the 0/2 Target Dummy");
        Check(p2.DeckZone.Count == deck2, "overkill is not an Honorable Kill: no draw");

        // Lethal damage on Whelp Bonker itself is not Frenzy.
        var g3 = NewGame();
        var p3 = g3.Player1;
        ClearHand(p3);
        var dyingBonker = (Minion)Play(g3, p3, "ONY_003");
        int deck3 = p3.DeckZone.Count;
        Ping(g3, p3.Opponent.Hero, dyingBonker, 5);
        Check(dyingBonker.Zone == p3.GraveyardZone, "fixture: 5 damage kills the 1/5 Whelp Bonker");
        Check(p3.DeckZone.Count == deck3, "lethal damage does not trigger Frenzy: no draw");
    }

    private static void DrakefireAmulet()
    {
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        ClearHand(p);
        ClearHand(p.Opponent);
        Play(g, p, "ONY_029");
        Check(p.Choice != null, "the first Discover choice opens");
        var offers1 = p.Choice.Choices.ToArray();
        Check(offers1.Length == 3, "the first Discover offers three cards");
        Check(offers1.All(x => g.IdEntityDic[x].Card.Type == CardType.MINION && g.IdEntityDic[x].Card.IsRace(Race.DRAGON)),
            "every first-Discover offer is a Dragon minion");
        string pick1 = g.IdEntityDic[offers1[0]].Card.Id;
        CoreCostProof.Answer(g, offers1[0]);
        Check(p.Choice != null, "the second Discover choice opens after the first choice");
        var offers2 = p.Choice.Choices.ToArray();
        Check(offers2.Length == 3, "the second Discover offers three cards");
        Check(offers2.All(x => g.IdEntityDic[x].Card.Type == CardType.MINION && g.IdEntityDic[x].Card.IsRace(Race.DRAGON)),
            "every second-Discover offer is a Dragon minion");
        string pick2 = g.IdEntityDic[offers2[0]].Card.Id;
        CoreCostProof.Answer(g, offers2[0]);
        Check(p.Choice == null, "both Discover choices resolve");
        var boardIds = p.BoardZone.Select(m => m.Card.Id).OrderBy(x => x).ToArray();
        var expected = new[] { pick1, pick2 }.OrderBy(x => x).ToArray();
        Check(p.BoardZone.Count == 2 && boardIds.SequenceEqual(expected),
            "both chosen Dragons are summoned onto your board");
        Check(p.HandZone.Count == 0, "the chosen Dragons are summoned, not added to hand");
        Check(p.Opponent.BoardZone.Count == 0, "nothing is summoned for the opponent");
    }

    private static void ToothOfNefarian()
    {
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        ClearHand(op);
        var grizzly = Core2026Proof.Summon(op, "CS2_125"); // 3/3
        Play(g, p, "ONY_032", grizzly);
        Check(grizzly.Health == 0 && grizzly.Damage == 3 && (grizzly.IsDead || grizzly.ToBeDestroyed),
            "3 damage brings the 3/3 minion to exactly 0 Health");
        Check(p.Choice != null, "Honorable Kill opens a Discover choice");
        var offers = p.Choice.Choices.ToArray();
        Check(offers.Length == 3, "Discover offers three spells");
        Check(offers.All(x =>
        {
            var card = g.IdEntityDic[x].Card;
            return card.Type == CardType.SPELL && card.Class != CardClass.ROGUE && card.Class != CardClass.NEUTRAL;
        }), "only spells from another class are offered (no Rogue or Neutral spells)");
        string chosen = g.IdEntityDic[offers[0]].Card.Id;
        CoreCostProof.Answer(g, offers[0]);
        Check(p.Choice == null, "the Discover choice resolves");
        Check(grizzly.Zone == op.GraveyardZone, "after the choice resolves, the mortally wounded 3/3 finishes dying");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == chosen,
            "the chosen other-class spell is added to your hand");
        Check(grizzly.Zone == op.GraveyardZone && !p.HandZone.Any(h => h.Card.Id == "ONY_032"),
            "the source spell went to the graveyard, not back to hand");

        // Non-lethal: no Discover, no card added.
        var g2 = NewGame(CardClass.ROGUE);
        var p2 = g2.Player1;
        var op2 = p2.Opponent;
        ClearHand(p2);
        ClearHand(op2);
        var yeti = Core2026Proof.Summon(op2, "CS2_182"); // 4/5
        Play(g2, p2, "ONY_032", yeti);
        Check(yeti.Damage == 3 && yeti.Zone == op2.BoardZone, "fixture: 4/5 survives 3 damage");
        Check(p2.Choice == null && p2.HandZone.Count == 0, "not lethal: no Discover and nothing added to hand");

        // Overkill: no Discover.
        var g3 = NewGame(CardClass.ROGUE);
        var p3 = g3.Player1;
        var op3 = p3.Opponent;
        ClearHand(p3);
        ClearHand(op3);
        var wisp = Core2026Proof.Summon(op3, "CS2_231"); // 1/1
        Play(g3, p3, "ONY_032", wisp);
        Check(wisp.Zone == op3.GraveyardZone, "fixture: the 1/1 is destroyed by 3 damage");
        Check(p3.Choice == null && p3.HandZone.Count == 0, "overkill is not an Honorable Kill: no Discover");
    }

    private static void Impfestation()
    {
        // The Dread Imp dies to the first enemy: the sweep stops.
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        ClearHand(op);
        var grizzly = Core2026Proof.Summon(op, "CS2_125"); // 3/3
        var wisp = Core2026Proof.Summon(op, "CS2_231");    // 1/1
        var yeti = Core2026Proof.Summon(op, "CS2_182");    // 4/5
        Play(g, p, "ONY_033");
        Check(grizzly.Zone == op.GraveyardZone, "the 3/3 Dread Imp kills the first 3/3 Grizzly in combat");
        Check(!p.BoardZone.Any(m => m.Card.Id == "AV_316t") && p.GraveyardZone.Any(m => m.Card.Id == "AV_316t"),
            "the Dread Imp dies to the Grizzly's retaliation");
        Check(wisp.Zone == op.BoardZone && wisp.Health == 1 && yeti.Zone == op.BoardZone && yeti.Damage == 0,
            "the sweep stops when the Dread Imp dies: later enemy minions are untouched");

        // The Dread Imp attacks each enemy minion in board order until it dies.
        var g2 = NewGame(CardClass.WARLOCK);
        var p2 = g2.Player1;
        var op2 = p2.Opponent;
        ClearHand(p2);
        ClearHand(op2);
        var wispA = Core2026Proof.Summon(op2, "CS2_231"); // 1/1
        var wispB = Core2026Proof.Summon(op2, "CS2_231"); // 1/1
        var yeti2 = Core2026Proof.Summon(op2, "CS2_182"); // 4/5
        Play(g2, p2, "ONY_033");
        Check(wispA.Zone == op2.GraveyardZone && wispB.Zone == op2.GraveyardZone,
            "the Dread Imp attacks and kills the first two 1/1 minions in order");
        Check(yeti2.Zone == op2.BoardZone && yeti2.Damage == 3 && yeti2.Health == 2,
            "it then attacks the 4/5 Yeti for 3 before dying to the 4 retaliation");
        Check(!p2.BoardZone.Any(m => m.Card.Id == "AV_316t") && p2.GraveyardZone.Any(m => m.Card.Id == "AV_316t"),
            "the Dread Imp ends up in the graveyard after the full sweep");
        Check(p2.HandZone.Count == 0, "Impfestation does not add cards to hand");

        // No enemy minions: the Dread Imp is still summoned and stays.
        var g3 = NewGame(CardClass.WARLOCK);
        var p3 = g3.Player1;
        ClearHand(p3);
        ClearHand(p3.Opponent);
        Play(g3, p3, "ONY_033");
        var imp = p3.BoardZone.SingleOrDefault(m => m.Card.Id == "AV_316t");
        Check(imp != null && imp.AttackDamage == 3 && imp.Health == 3 && imp.Zone == p3.BoardZone,
            "with no enemy minions, a 3/3 Dread Imp is simply summoned");
    }

    private static void RazorglaiveSentinel()
    {
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        ClearHand(p);
        ClearHand(p.Opponent);
        var sentinel = (Minion)Play(g, p, "ONY_036"); // 5/4
        Check(sentinel.AttackDamage == 5 && sentinel.Health == 4, "Razorglaive Sentinel is a 5/4 minion");
        var wisp = ToHand(p, "CS2_231");      // leftmost, 0-Cost
        var yeti = ToHand(p, "CS2_182");      // middle, 4-Cost
        var frostbolt = ToHand(p, "CS2_024"); // rightmost, 2-Cost
        Check(p.HandZone.Count == 3 && p.HandZone[0] == wisp && p.HandZone[1] == yeti && p.HandZone[2] == frostbolt,
            "fixture: hand order is [Wisp, Yeti, Frostbolt]");
        int deck = p.DeckZone.Count;
        Core2026Proof.PlayEntity(g, p, yeti); // middle card
        Check(p.HandZone.Count == 2 && p.DeckZone.Count == deck,
            "playing the middle card in hand does not draw");
        Core2026Proof.PlayEntity(g, p, wisp); // now leftmost of [Wisp, Frostbolt]
        Check(p.HandZone.Count == 2 && p.DeckZone.Count == deck - 1,
            "playing the left-most card in hand draws a card");
        deck = p.DeckZone.Count;
        var rightmost = p.HandZone.Last();
        Core2026Proof.PlayEntity(g, p, rightmost); // rightmost of [Frostbolt, drawn]
        Check(p.HandZone.Count == 2 && p.DeckZone.Count == deck - 1,
            "playing the right-most card in hand draws a card");

        // A card played when it is the only card in hand is both left- and right-most.
        var g2 = NewGame(CardClass.DEMONHUNTER);
        var p2 = g2.Player1;
        ClearHand(p2);
        var sentinel2 = (Minion)Play(g2, p2, "ONY_036");
        SetDeck(p2, "CS2_182"); // one Yeti in deck so the edge-triggered draw is observable
        var only = ToHand(p2, "CS2_231"); // 0-Cost Wisp
        Check(p2.HandZone.Count == 1, "fixture: exactly one card in hand");
        int deck2 = p2.DeckZone.Count;
        Core2026Proof.PlayEntity(g2, p2, only);
        Check(p2.DeckZone.Count == deck2 - 1 && p2.HandZone.Count == 1 && p2.HandZone.Single().Card.Id == "CS2_182",
            "playing the only card in hand counts as the left- and right-most card: it draws the top card");
        Check(p2.Hero.Damage == 0, "no fatigue damage was taken");
        Check(sentinel2.Zone == p2.BoardZone && sentinel.Zone == p.BoardZone, "sentinels remain on the board");
    }
}
