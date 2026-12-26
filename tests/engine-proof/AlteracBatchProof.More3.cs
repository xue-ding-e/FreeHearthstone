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
/// Runtime proofs for WildAlteracBatch4 (fourth slice of AV/ONY cards). Runs as part of --alterac-batch-only.
/// </summary>
internal static partial class AlteracBatchProof
{
    private static readonly (string Id, int Dbf, CardType Type, CardClass Class, int Cost, int Atk, int Health)[] Round9Cards =
    {
        ("AV_128", 70228, CardType.MINION, CardClass.NEUTRAL, 4, 6, 7),
        ("AV_143", 70258, CardType.MINION, CardClass.NEUTRAL, 4, 3, 5),
        ("AV_224", 67241, CardType.SPELL, CardClass.HUNTER, 4, 0, 0),
        ("AV_256", 79979, CardType.MINION, CardClass.NEUTRAL, 3, 2, 4),
        ("AV_259", 67833, CardType.SPELL, CardClass.SHAMAN, 2, 0, 0),
        ("AV_298", 70395, CardType.MINION, CardClass.ROGUE, 6, 3, 5),
        ("AV_333", 70103, CardType.SPELL, CardClass.HUNTER, 3, 0, 0),
        ("AV_345", 72810, CardType.MINION, CardClass.PALADIN, 3, 2, 2),
        ("ONY_004", 71333, CardType.MINION, CardClass.NEUTRAL, 10, 8, 8),
        ("ONY_016", 71239, CardType.SPELL, CardClass.DEMONHUNTER, 1, 0, 0),
        ("ONY_031", 71293, CardType.SPELL, CardClass.ROGUE, 8, 0, 0),
    };

    private static readonly (string Id, int Dbf)[] Batch4Tokens =
    {
        ("AV_259e", 81891), ("ONY_016t", 72808), ("ONY_016t2", 72809),
    };

    private static void RunMore3()
    {
        RunCase(Registration4, "registration (fourth slice)");
        RunCase(FrozenMammoth, "AV_128 Frozen Mammoth");
        RunCase(KorrakTheBloodrager, "AV_143 Korrak the Bloodrager");
        RunCase(SpringTheTrap, "AV_224 Spring the Trap");
        RunCase(ReflectoEngineer, "AV_256 Reflecto Engineer");
        RunCase(Frostbite, "AV_259 Frostbite");
        RunCase(WildpawGnoll, "AV_298 Wildpaw Gnoll");
        RunCase(RevivePet, "AV_333 Revive Pet");
        RunCase(SaidanTheScarlet, "AV_345 Saidan the Scarlet");
        RunCase(RaidBossOnyxia, "ONY_004 Raid Boss Onyxia");
        RunCase(WingsOfHate, "ONY_016 Wings of Hate (Rank 1)");
        RunCase(Smokescreen, "ONY_031 Smokescreen");
    }

    private static void Registration4()
    {
        Check(Round9Cards.Length == 11, "11 collectible cards in the fourth slice");
        foreach (var row in Round9Cards)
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
        foreach (var row in Batch4Tokens)
        {
            var card = Cards.FromId(row.Id);
            Check(card != null && card.Implemented && card.AssetId == row.Dbf, row.Id + "/" + row.Dbf + " token registered");
            Check(!card.Collectible, row.Id + " is a non-collectible token/enchantment");
        }
    }

    private static void FrozenMammoth()
    {
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        ClearHand(p);
        var mammoth = (Minion)Play(g, p, "AV_128"); // 6/7 Beast
        Check(mammoth.AttackDamage == 6 && mammoth.Health == 7, "Frozen Mammoth is a 6/7 Beast");
        Check(mammoth.IsFrozen, "Frozen Mammoth enters play Frozen");
        Core2026Proof.End(g);
        Core2026Proof.End(g); // own turn 2
        Check(mammoth.IsFrozen, "it stays Frozen on later turns until a Fire spell is cast");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == mammoth.Id),
            "a Frozen minion cannot attack");
        Core2026Proof.PlayEntity(g, p, ToHand(p, "CS2_024"), p.Opponent.Hero); // Frostbolt, Frost school
        Check(mammoth.IsFrozen, "casting a Frost spell does not unfreeze it");
        Core2026Proof.PlayEntity(g, p, ToHand(p, "CS2_029"), p.Opponent.Hero); // Fireball, Fire school
        Check(!mammoth.IsFrozen, "casting a Fire spell unfreezes it");
        Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == mammoth.Id),
            "once unfrozen, it can attack");
        Core2026Proof.Attack(g, mammoth, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 15, "Frostbolt 3 + Fireball 6 + Mammoth attack 6 = 15 damage to the enemy hero");

        // An opponent's Fire spell does not unfreeze it.
        var g2 = NewGame(CardClass.MAGE, CardClass.MAGE);
        var p2 = g2.Player1;
        ClearHand(p2);
        ClearHand(p2.Opponent);
        var mammoth2 = (Minion)Play(g2, p2, "AV_128");
        Core2026Proof.End(g2);
        Core2026Proof.PlayEntity(g2, p2.Opponent, ToHand(p2.Opponent, "CS2_029"), p2.Hero); // opponent's Fireball
        Check(mammoth2.IsFrozen && p2.Hero.Damage == 6, "only the controller's own Fire spell unfreezes it");
    }

    private static void KorrakTheBloodrager()
    {
        // Destroyed without Honorable Kill: resummon.
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        var korrak = (Minion)Play(g, p, "AV_143"); // 3/5
        int firstId = korrak.Id;
        Core2026Proof.Kill(g, korrak);
        var bodies = p.BoardZone.Where(m => m.Card.Id == "AV_143").ToArray();
        Check(bodies.Length == 1 && bodies[0].Id != firstId && bodies[0].AttackDamage == 3 && bodies[0].Health == 5,
            "destroyed without Honorable Kill: resummons a fresh 3/5 Korrak");
        Check(korrak.Zone == p.GraveyardZone, "the dead Korrak stays in the graveyard");
        Check(p.BoardZone.Count == 1 && !p.BoardZone.Any(m => m.Id == firstId), "only the resummoned copy is on the board");

        // Exactly lethal damage by the opponent on the opponent's turn: no resummon.
        var g2 = NewGame(CardClass.MAGE, CardClass.MAGE);
        var p2 = g2.Player1;
        var op2 = p2.Opponent;
        ClearHand(p2);
        ClearHand(op2);
        var korrak2 = (Minion)Play(g2, p2, "AV_143");
        Core2026Proof.End(g2);
        Core2026Proof.PlayEntity(g2, op2, ToHand(op2, "AV_212"), korrak2); // Siphon Mana: 2 damage
        Check(korrak2.Health == 3 && korrak2.Zone == p2.BoardZone, "fixture: Siphon Mana deals 2 (5 -> 3)");
        Core2026Proof.PlayEntity(g2, op2, ToHand(op2, "CS2_024"), korrak2); // Frostbolt: 3 damage, exactly lethal
        Check(korrak2.Zone == p2.GraveyardZone, "fixture: 2 + 3 damage kills Korrak");
        Check(!p2.BoardZone.Any(m => m.Card.Id == "AV_143"),
            "Honorably Killed (exact lethal by the opponent on the opponent's turn): not resummoned");

        // Overkill by the opponent: resummon.
        var g3 = NewGame(CardClass.MAGE, CardClass.MAGE);
        var p3 = g3.Player1;
        var op3 = p3.Opponent;
        ClearHand(p3);
        ClearHand(op3);
        var korrak3 = (Minion)Play(g3, p3, "AV_143");
        Core2026Proof.End(g3);
        Core2026Proof.PlayEntity(g3, op3, ToHand(op3, "CS2_029"), korrak3); // Fireball: 6 damage to 5 Health
        Check(korrak3.Zone == p3.GraveyardZone, "fixture: Fireball kills Korrak");
        Check(p3.BoardZone.Any(m => m.Card.Id == "AV_143"),
            "overkill is not exact lethal: Korrak is resummoned");
    }

    private static void SpringTheTrap()
    {
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        ClearHand(p);
        SetDeck(p, "EX1_610", "EX1_611", "CS2_182"); // Explosive Trap, Freezing Trap, Yeti
        var grizzly = Core2026Proof.Summon(p.Opponent, "CS2_125"); // 3/3
        Play(g, p, "AV_224", grizzly);
        Check(grizzly.Zone == p.Opponent.GraveyardZone, "3 damage kills the 3/3 minion exactly");
        Check(p.SecretZone.Count == 2 && p.SecretZone.Any(s => s.Card.Id == "EX1_610")
            && p.SecretZone.Any(s => s.Card.Id == "EX1_611"), "Honorable Kill: two Secrets from the deck are cast and active");
        Check(p.DeckZone.Count == 1 && p.DeckZone.GetAll().Single().Card.Id == "CS2_182",
            "both Secrets left the deck; the non-Secret card stays");

        // Non-lethal: only one Secret is cast.
        var g2 = NewGame(CardClass.HUNTER);
        var p2 = g2.Player1;
        ClearHand(p2);
        SetDeck(p2, "EX1_610", "EX1_611", "CS2_182");
        var yeti = Core2026Proof.Summon(p2.Opponent, "CS2_182"); // 4/5
        Play(g2, p2, "AV_224", yeti);
        Check(yeti.Damage == 3 && yeti.Zone == p2.Opponent.BoardZone, "fixture: 4/5 survives 3 damage");
        Check(p2.SecretZone.Count == 1 && p2.DeckZone.Count == 2, "not lethal: only one Secret is cast");

        // Overkill: only one Secret is cast.
        var g3 = NewGame(CardClass.HUNTER);
        var p3 = g3.Player1;
        ClearHand(p3);
        SetDeck(p3, "EX1_610", "EX1_611");
        var wisp = Core2026Proof.Summon(p3.Opponent, "CS2_231"); // 1/1
        Play(g3, p3, "AV_224", wisp);
        Check(wisp.Zone == p3.Opponent.GraveyardZone, "fixture: the 1/1 is destroyed by 3 damage");
        Check(p3.SecretZone.Count == 1 && p3.DeckZone.Count == 1, "overkill is not an Honorable Kill: only one Secret is cast");
    }

    private static void ReflectoEngineer()
    {
        var g = NewGame();
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        ClearHand(op);
        var handYeti = (Minion)ToHand(p, "CS2_182");       // 4/5
        var handSpell = ToHand(p, "CS2_029");
        var enemyYeti = (Minion)ToHand(op, "CS2_182");     // 4/5
        var enemyGrizzly = (Minion)ToHand(op, "CS2_127");  // 1/4 Silverback
        var boardAlly = Core2026Proof.Summon(p, "CS2_182"); // 4/5 on board
        var engineer = (Minion)Play(g, p, "AV_256");       // 2/4
        Check(engineer.AttackDamage == 2 && engineer.Health == 4, "Reflecto Engineer itself is not swapped");
        Check(handYeti.AttackDamage == 5 && handYeti.Health == 4, "a friendly 4/5 in hand becomes 5/4");
        Check(enemyYeti.AttackDamage == 5 && enemyYeti.Health == 4, "an enemy 4/5 in hand becomes 5/4");
        Check(enemyGrizzly.AttackDamage == 4 && enemyGrizzly.Health == 1, "an enemy 1/4 in hand becomes 4/1");
        Check(handSpell.Card.Id == "CS2_029" && handSpell.Cost == 4, "a spell in hand is untouched");
        Check(boardAlly.AttackDamage == 4 && boardAlly.Health == 5, "a minion already on the board is untouched");
        Check(boardAlly.Zone == p.BoardZone && handYeti.Zone == p.HandZone && enemyYeti.Zone == op.HandZone,
            "minions stay in their zones");
    }

    private static void Frostbite()
    {
        var g = NewGame(CardClass.SHAMAN, CardClass.MAGE);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        ClearHand(op);
        var grizzly = Core2026Proof.Summon(op, "CS2_125"); // 3/3
        var fireball = ToHand(op, "CS2_029"); // 4
        var frostbolt = ToHand(op, "CS2_024"); // 2
        var yeti = ToHand(op, "CS2_182"); // 4
        Play(g, p, "AV_259", grizzly);
        Check(grizzly.Zone == op.GraveyardZone, "3 damage kills the 3/3 minion exactly");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "AV_259e") == true,
            "Honorable Kill attaches the printed Frostbitten enchantment to the caster");
        g.AuraUpdate();
        Check(fireball.Cost == 6 && frostbolt.Cost == 4, "the opponent's spells cost (2) more (Fireball 4 -> 6, Frostbolt 2 -> 4)");
        Check(yeti.Cost == 4, "the opponent's minion is unaffected");
        Core2026Proof.End(g); // opponent's turn
        Core2026Proof.PlayEntity(g, op, yeti); // non-spell card
        g.AuraUpdate();
        Check(fireball.Cost == 6 && frostbolt.Cost == 4, "playing a minion does not consume the next-spell tax");
        Core2026Proof.PlayEntity(g, op, frostbolt, p.Hero);
        Check(p.Hero.Damage == 3, "Frostbolt resolves after paying the taxed Cost");
        Check(!(p.AppliedEnchantments?.Any(e => e.Card.Id == "AV_259e") ?? false),
            "the opponent's first spell consumes the tax enchantment");
        g.AuraUpdate();
        Check(fireball.Cost == 4, "remaining opponent spells return to their normal Cost");

        // Non-lethal: no tax.
        var g2 = NewGame(CardClass.SHAMAN, CardClass.MAGE);
        var p2 = g2.Player1;
        var op2 = p2.Opponent;
        ClearHand(p2);
        ClearHand(op2);
        var enemyYeti = Core2026Proof.Summon(op2, "CS2_182"); // 4/5
        var opFireball = ToHand(op2, "CS2_029");
        Play(g2, p2, "AV_259", enemyYeti);
        g2.AuraUpdate();
        Check(enemyYeti.Damage == 3 && enemyYeti.Zone == op2.BoardZone, "fixture: 4/5 survives 3 damage");
        Check(!(p2.AppliedEnchantments?.Any(e => e.Card.Id == "AV_259e") ?? false) && opFireball.Cost == 4,
            "not lethal: no tax is applied");
    }

    private static void WildpawGnoll()
    {
        var g = NewGame(CardClass.ROGUE, CardClass.MAGE);
        var p = g.Player1;
        ClearHand(p);
        ClearHand(p.Opponent);
        var gnoll = ToHand(p, "AV_298"); // 6-Cost 3/5 Rush
        Check(gnoll.Cost == 6 && gnoll.Card[GameTag.RUSH] == 1 && gnoll.Card.ATK == 3 && gnoll.Card.Health == 5,
            "Wildpaw Gnoll starts at 6 Cost as a 3/5 with Rush");
        var mage = Entity.FromCard(p, Cards.FromId("CS2_029")); // Fireball, Mage
        p.DeckZone.Add(mage, 0);
        Generic.Draw(p, mage);
        g.AuraUpdate();
        Check(gnoll.Cost == 5, "one non-Rogue class card added to your hand: costs (1) less (6 -> 5)");
        var neutral = Entity.FromCard(p, Cards.FromId("CS2_182"));
        p.DeckZone.Add(neutral, 0);
        Generic.Draw(p, neutral);
        g.AuraUpdate();
        Check(gnoll.Cost == 5, "a Neutral card added to hand does not reduce the Cost");
        var rogueCard = Entity.FromCard(p, Cards.FromId("EX1_124")); // Eviscerate, Rogue
        p.DeckZone.Add(rogueCard, 0);
        Generic.Draw(p, rogueCard);
        g.AuraUpdate();
        Check(gnoll.Cost == 5, "a Rogue card added to hand does not reduce the Cost");
        new AddCardTo("CS2_024", EntityType.HAND).Process(g, p, p.Hero, null, new TaskStack()); // generated Frostbolt, Mage
        g.AuraUpdate();
        Check(gnoll.Cost == 4, "another non-Rogue class card generated into hand: costs (2) less (4)");
    }

    private static void RevivePet()
    {
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        ClearHand(op);
        var allyBeast = Core2026Proof.Summon(p, "CS2_125"); // friendly Grizzly
        var enemyBeast = Core2026Proof.Summon(op, "CS2_125"); // enemy Grizzly
        var allyNonBeast = Core2026Proof.Summon(p, "CS2_182"); // friendly Yeti
        Core2026Proof.Kill(g, allyBeast);
        Core2026Proof.Kill(g, enemyBeast);
        Core2026Proof.Kill(g, allyNonBeast);
        Play(g, p, "AV_333");
        Check(p.Choice != null, "Revive Pet opens a Discover choice from dead friendly Beasts");
        var offers = p.Choice.Choices.ToArray();
        Check(offers.Length == 1 && g.IdEntityDic[offers[0]].Card.Id == "CS2_125",
            "only the friendly dead Beast (Grizzly) is offered; enemy Beast and friendly non-Beast are excluded");
        CoreCostProof.Answer(g, offers[0]);
        Check(p.Choice == null, "the Discover choice resolves");
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_125" && m.AttackDamage == 3 && m.Health == 3) == 1,
            "the chosen Beast is summoned onto your board as a fresh 3/3");
        Check(p.HandZone.Count == 0 && !p.BoardZone.Any(m => m.Card.Id == "CS2_182"),
            "it is summoned, not added to hand; the non-Beast is not revived");

        // No friendly Beast died: no Discover and no summon.
        var g2 = NewGame(CardClass.HUNTER);
        var p2 = g2.Player1;
        ClearHand(p2);
        ClearHand(p2.Opponent);
        var yeti = Core2026Proof.Summon(p2, "CS2_182");
        var deadEnemyBeast = Core2026Proof.Summon(p2.Opponent, "CS2_125");
        Core2026Proof.Kill(g2, yeti);
        Core2026Proof.Kill(g2, deadEnemyBeast);
        Play(g2, p2, "AV_333");
        Check(p2.Choice == null && p2.BoardZone.Count == 0, "no friendly Beast died: nothing is offered or summoned");
    }

    private static void SaidanTheScarlet()
    {
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        ClearHand(p);
        var ally = Core2026Proof.Summon(p, "CS2_182"); // 4/5
        var saidan = (Minion)Play(g, p, "AV_345"); // 2/2 Rush
        Check(saidan.IsRush && saidan.AttackDamage == 2 && saidan.Health == 2, "Saidan the Scarlet is a 2/2 with Rush");
        Generic.AddEnchantmentBlock(g, Cards.FromId("AV_125e"), saidan, saidan); // +2/+2
        Check(saidan.AttackDamage == 6 && saidan.Health == 6, "+2/+2 is doubled to +4/+4 (2/2 -> 6/6)");
        Check(ally.AttackDamage == 4 && ally.Health == 5, "a non-Saidan minion is not affected");
        Generic.AddEnchantmentBlock(g, Cards.FromId("AV_136e"), saidan, saidan); // +2 Health only
        Check(saidan.AttackDamage == 6 && saidan.Health == 10, "gaining +2 Health only is doubled (6/6 -> 6/10)");
        Generic.AddEnchantmentBlock(g, Cards.FromId("AV_125e"), ally, ally); // +2/+2 on another minion
        Check(ally.AttackDamage == 6 && ally.Health == 7, "a non-Saidan minion's gain is not doubled (4/5 -> 6/7)");

        // "Wherever this is": the same doubling applies while Saidan is in hand.
        var g2 = NewGame(CardClass.PALADIN);
        var p2 = g2.Player1;
        ClearHand(p2);
        var handSaidan = (Minion)ToHand(p2, "AV_345");
        Generic.AddEnchantmentBlock(g2, Cards.FromId("AV_125e"), handSaidan, handSaidan);
        Check(handSaidan.AttackDamage == 6 && handSaidan.Health == 6,
            "Saidan in hand also doubles a +2/+2 hand buff (2/2 -> 6/6)");
    }

    private static void RaidBossOnyxia()
    {
        var g = NewGame();
        var p = g.Player1;
        ClearHand(p);
        var onyxia = (Minion)Play(g, p, "ONY_004"); // 10-mana 8/8 Rush
        Check(onyxia.AttackDamage == 8 && onyxia.Health == 8 && onyxia.IsRush, "Raid Boss Onyxia is an 8/8 with Rush");
        var whelps = p.BoardZone.Where(m => m.Card.Id == "ONY_001t").ToArray();
        Check(whelps.Length == 6 && whelps.All(w => w.AttackDamage == 2 && w.Health == 1 && w.IsRush),
            "Battlecry summons six 2/1 Onyxian Whelps with Rush");
        g.AuraUpdate();
        Check(onyxia.IsImmune, "while you control a Whelp, Raid Boss Onyxia is Immune");
        Core2026Proof.Kill(g, whelps[0]);
        g.AuraUpdate();
        Check(onyxia.IsImmune, "still Immune while at least one Whelp remains");
        foreach (var w in whelps.Skip(1).ToArray()) Core2026Proof.Kill(g, w);
        g.AuraUpdate();
        Check(!onyxia.IsImmune, "with no friendly Whelp left, Onyxia loses Immunity");
        var newWhelp = Core2026Proof.Summon(p, "ONY_001t");
        g.AuraUpdate();
        Check(onyxia.IsImmune, "summoning another Whelp restores Immunity");
    }

    private static void WingsOfHate()
    {
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        ClearHand(p);
        SetDeck(p);
        p.BaseMana = 4; p.UsedMana = 0; p.TemporaryMana = 0;
        var wings = Core2026Proof.Add(p, "ONY_016");
        Check(wings.Card.Id == "ONY_016", "at 4 Mana Crystals, the drawn Wings of Hate stays Rank 1");
        Check(Generic.ChangeManaCrystal(p, 1, false), "fixture: Mana Crystals grow to 5");
        Check(wings.Card.Id == "ONY_016t", "reaching 5 Mana Crystals upgrades it to Rank 2 (ONY_016t)");
        Check(Generic.ChangeManaCrystal(p, 5, false), "fixture: Mana Crystals grow to 10");
        Check(wings.Card.Id == "ONY_016t2", "reaching 10 Mana Crystals upgrades it to Rank 3 (ONY_016t2)");
        Check(wings.Cost == 1, "the upgraded spell keeps its 1 Cost");
        Core2026Proof.PlayEntity(g, p, wings);
        var felwings = p.BoardZone.Where(m => m.Card.Id == "BT_922t").ToArray();
        Check(felwings.Length == 4 && felwings.All(f => f.AttackDamage == 1 && f.Health == 1),
            "Rank 3 Wings of Hate summons four 1/1 Felwings");

        // Rank 1 at 1 Mana: two Felwings.
        var g2 = NewGame(CardClass.DEMONHUNTER);
        var p2 = g2.Player1;
        ClearHand(p2);
        SetDeck(p2);
        p2.BaseMana = 1; p2.UsedMana = 0; p2.TemporaryMana = 0;
        var rank1 = Core2026Proof.Add(p2, "ONY_016");
        Check(rank1.Card.Id == "ONY_016", "at 1 Mana Crystal the drawn spell stays Rank 1");
        var play1 = p2.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == rank1.Id);
        Check(play1 != null && g2.Process(play1), "Rank 1 Wings of Hate is played for (1)");
        Check(p2.BoardZone.Count(m => m.Card.Id == "BT_922t") == 2
            && p2.BoardZone.All(m => m.Card.Id == "BT_922t" && m.AttackDamage == 1 && m.Health == 1),
            "Rank 1 summons two 1/1 Felwings");

        // Drawn at 5 Mana Crystals: arrives as Rank 2 and summons three.
        var g3 = NewGame(CardClass.DEMONHUNTER);
        var p3 = g3.Player1;
        ClearHand(p3);
        SetDeck(p3);
        p3.BaseMana = 5; p3.UsedMana = 0; p3.TemporaryMana = 0;
        var rank2 = Core2026Proof.Add(p3, "ONY_016");
        Check(rank2.Card.Id == "ONY_016t", "a Wings of Hate drawn at 5 Mana Crystals arrives already at Rank 2");
        var play2 = p3.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == rank2.Id);
        Check(play2 != null && g3.Process(play2), "Rank 2 Wings of Hate is played for (1)");
        Check(p3.BoardZone.Count(m => m.Card.Id == "BT_922t") == 3, "Rank 2 summons three 1/1 Felwings");
    }

    private static void Smokescreen()
    {
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        ClearHand(p);
        SetDeck(p, "AV_309", "CS2_182", "CS2_182", "CS2_182", "CS2_182"); // Piggyback Imp (Deathrattle: summon a 4/1 Imp) + 4 Yetis
        Play(g, p, "ONY_031");
        Check(p.DeckZone.Count == 0 && p.HandZone.Count == 5, "Smokescreen draws all 5 cards");
        Check(p.HandZone.Any(h => h.Card.Id == "AV_309"), "the drawn Piggyback Imp stays in hand");
        var imps = p.BoardZone.Where(m => m.Card.Id == "AV_309t").ToArray();
        Check(imps.Length == 1 && imps[0].AttackDamage == 4 && imps[0].Health == 1,
            "the drawn Deathrattle minion's Deathrattle triggers: a 4/1 Imp is summoned");

        var g2 = NewGame(CardClass.ROGUE);
        var p2 = g2.Player1;
        ClearHand(p2);
        SetDeck(p2, "CS2_182", "CS2_182", "CS2_182", "CS2_182", "CS2_182");
        Play(g2, p2, "ONY_031");
        Check(p2.HandZone.Count == 5 && p2.DeckZone.Count == 0 && p2.BoardZone.Count == 0,
            "no Deathrattle among the drawn cards: nothing is summoned");
    }
}
