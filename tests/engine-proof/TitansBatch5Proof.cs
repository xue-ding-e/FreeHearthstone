using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static Core2026Proof;

// TITANS fifth collectible batch (WildTitansBatchE): next-turn/timed hand cost auras, Hodir next-three-minions,
// Crystalline Statue draw awakening, Melted Maker Forge copy, Shapeless Constellation, Mortal Eradication,
// Astral Automaton scaling, Flame Behemoth, Chill-o-matic and Yogg mini-set Void Scripture / Shadowtouched Kvaldir.
internal static class TitansBatch5Proof
{
    private const int Titans = 1858;
    private const string Yeti = "CS2_182";     // 4-mana 4/5
    private const string Boar = "CS2_171";     // 1-mana 1/1
    private const string Croc = "CS2_120";     // 2-mana 2/3
    private const string Ogre = "CS2_200";     // 6-mana 6/7
    private const string Golem = "EX1_556";    // 3-mana 2/3 Mechanical
    private const string Fireball = "CS2_029";
    private const string NatureSpell = "TTN_930"; // Frost Lotus Seedling: 3-mana Druid Nature spell (read only in hand)
    private const string Sanitize = "YOG_502";
    private const int ForgedSanitizeDbf = 100876;

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);

    [GroupProof("titans-batch-5")]
    internal static void Run()
    {
        var cases = new (string Name, Action Run)[]
        {
            ("Registration", Registration),
            ("TTN_830 Flash of Lightning", FlashOfLightning),
            ("TTN_854 Inventor's Aura", InventorsAura),
            ("TTN_752 Hodir, Father of Giants", Hodir),
            ("TTN_729 Melted Maker", MeltedMaker),
            ("TTN_441 Shapeless Constellation", ShapelessConstellation),
            ("TTN_460 Mortal Eradication", MortalEradication),
            ("TTN_401 Astral Automaton", AstralAutomaton),
            ("TTN_716 Flame Behemoth", FlameBehemoth),
            ("TTN_077 Chill-o-matic", ChillOMatic),
            ("YOG_507 Void Scripture", VoidScripture),
            ("YOG_300 Shadowtouched Kvaldir", ShadowtouchedKvaldir)
        };
        var failures = new List<string>();
        foreach (var test in cases)
        {
            try { test.Run(); }
            catch (Exception e) { failures.Add(test.Name + ": " + e.Message); }
        }
        if (failures.Count > 0)
        {
            foreach (string failure in failures) Console.WriteLine("FAIL titans-batch-5 " + failure);
            throw new Exception("titans-batch-5: " + failures.Count + " scenario(s) failed");
        }
        Console.WriteLine("PASS titans-batch-5: 11 TITANS/YOG cards (+9 enchantments/actors) registered and behaviour proven "
            + "(next-turn Nature discount, timed Mech discount, Hodir 8/8 next-three, Forge copy, 8/8 transform copy, random split damage + kills heal, Astral Automaton scaling, random Magnetic Mechs -2, Chill-o-matic freeze on damage standalone + magnetized, Void Scripture conditional cast copy, Kvaldir next-heal-to-damage)");
    }

    // ---------------------------------------------------------------- fixtures

    private static Game NewGame(int seed = 1, CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.WARRIOR)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1, RandomSeed = seed, Shuffle = false, SkipMulligan = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, Player1HeroClass = p1, Player2HeroClass = p2, EnableCorpses = true,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList()
        });
        game.StartGame();
        ClearHand(game.Player1);
        ClearHand(game.Player2);
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            player.BaseMana = 10;
            player.UsedMana = 0;
            player.TemporaryMana = 0;
            player.NumCardsDrawnThisTurn = 0;
        }
        return game;
    }

    private static void ClearHand(Controller player)
    {
        foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
    }

    private static bool HasEnchant(IPlayable p, string id) => p.AppliedEnchantments?.Any(e => e.Card.Id == id) == true;

    private static int EnchantCount(IPlayable p, string id) => p.AppliedEnchantments?.Count(e => e.Card.Id == id) ?? 0;

    private static bool HasControllerEnchant(Controller c, string id) => c.AppliedEnchantments?.Any(e => e.Card.Id == id) == true;

    private static PlayCardTask MagneticDropOption(Controller player, IPlayable token, Minion host) =>
        player.Options().OfType<PlayCardTask>().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == token.Id && t.Target == null
            && t.ZonePosition == host.ZonePosition);

    // ---------------------------------------------------------------- registration

    private static void Registration()
    {
        foreach (string id in new[]
        {
            "TTN_830", "TTN_854", "TTN_752", "TTN_729", "TTN_441", "TTN_460", "TTN_401", "TTN_716",
            "TTN_077", "YOG_507", "YOG_300"
        })
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.ExcludeFromLegacyRandomPools && card.Collectible
                && (int)card.Set == Titans, "registered collectible TITANS card: " + id);
        }
        foreach (string id in new[]
        {
            "TTN_830e", "TTN_830e2", "TTN_854e", "TTN_752e1", "TTN_441e2", "TTN_401e", "TTN_716e",
            "TTN_077e", "YOG_300e"
        })
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && !card.Collectible && (int)card.Set == Titans,
                "noncollectible TITANS actor available: " + id);
        }
        Check(Cards.FromId("TTN_830").Power.PowerTask != null && Cards.FromId("TTN_830e2").Power.Aura != null
            && Cards.FromId("TTN_854e").Power.Aura != null && Cards.FromId("TTN_854e").Power.Trigger != null,
            "Flash of Lightning and Inventor's Aura hand/deck cost auras and triggers installed");
        Check(Cards.FromId("TTN_077").Power.PowerTask is MagneticTask && Cards.FromId("TTN_077").Power.Trigger?.Type == TriggerType.DEAL_DAMAGE
            && Cards.FromId("TTN_401").Power.Trigger is MultiTrigger && Cards.FromId("TTN_716e").Power.Enchant != null
            && Cards.FromId("TTN_752e1").Power.Enchant != null && Cards.FromId("TTN_441e2").Power.Enchant != null
            && Cards.FromId("YOG_300e").Power.Aura != null,
            "Chill-o-matic trigger, Astral Automaton multi-trigger, Stat actors and Kvaldir grant installed");
        Console.WriteLine("titans-batch-5: registration ok for 11 collectible cards + 9 enchantments/actors");
    }

    // ---------------------------------------------------------------- SHAMAN / PALADIN

    private static void FlashOfLightning()
    {
        var g = NewGame(p1: CardClass.SHAMAN); var p = g.Player1;
        ClearHand(p);
        var nature = Add(p, NatureSpell);
        var fire = Add(p, Fireball);
        var card = Add(p, "TTN_830");
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        Check(nature.Cost == 3 && fire.Cost == 4, "fixture: 3-cost Nature spell and 4-cost Fire spell in hand");
        PlayEntity(g, p, card);
        Check(p.HandZone.Count == 3 && p.HandZone.Any(h => h.Card.Id == Yeti), "Flash of Lightning draws a card: hand=" + string.Join(",", p.HandZone.Select(h => h.Card.Id)));
        Check(nature.Cost == 3, "Nature spells are NOT discounted during the turn Flash of Lightning is cast, got " + nature.Cost);
        Check(fire.Cost == 4, "non-Nature spell unaffected on the cast turn, got " + fire.Cost);
        Check(HasControllerEnchant(p, "TTN_830e") && !HasControllerEnchant(p, "TTN_830e2"), "cast attaches the waiting actor, not yet the discount");
        Core2026Proof.End(g); // opponent's turn
        Check(HasControllerEnchant(p, "TTN_830e") && !HasControllerEnchant(p, "TTN_830e2"), "opponent's turn: still waiting, no discount yet");
        Core2026Proof.End(g); // player's next turn starts
        g.AuraUpdate();
        Check(HasControllerEnchant(p, "TTN_830e2") && !HasControllerEnchant(p, "TTN_830e"), "next turn starts: waiting actor swaps into the discount actor");
        Check(nature.Cost == 2, "Nature spell costs (1) less next turn (3 -> 2), got " + nature.Cost);
        Check(fire.Cost == 4, "Fire spell still costs 4 next turn, got " + fire.Cost);
        var drawnNature = Add(p, NatureSpell);
        g.AuraUpdate();
        Check(drawnNature.Cost == 2, "a Nature spell drawn while the next-turn aura is active also costs 2, got " + drawnNature.Cost);
        Core2026Proof.End(g); // end of the discounted turn
        g.AuraUpdate();
        Check(!HasControllerEnchant(p, "TTN_830e2"), "discount actor is removed at the end of the next turn");
        Check(nature.Cost == 3 && drawnNature.Cost == 3, "Nature spell costs return to 3 after the discount expires, got " + nature.Cost + "/" + drawnNature.Cost);
    }

    private static void InventorsAura()
    {
        var g = NewGame(p1: CardClass.PALADIN); var p = g.Player1;
        ClearHand(p);
        var golem = Add(p, Golem); // 3-mana Mechanical
        var yeti = Add(p, Yeti);   // 4-mana non-Mech
        var card = Add(p, "TTN_854");
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        Check(golem.Cost == 3 && yeti.Cost == 4, "fixture: 3-cost Mech and 4-cost non-Mech in hand");
        PlayEntity(g, p, card);
        Check(HasControllerEnchant(p, "TTN_854e"), "Inventor's Aura attaches Empowered Workshop");
        g.AuraUpdate();
        Check(golem.Cost == 2, "Mech in hand costs (1) less immediately (3 -> 2), got " + golem.Cost);
        Check(yeti.Cost == 4, "non-Mech unaffected, got " + yeti.Cost);
        var newMech = Add(p, "TTN_852"); // 2-mana Mechanical
        g.AuraUpdate();
        Check(newMech.Cost == 1, "a Mech added to hand while the aura is active also costs (1) less (2 -> 1), got " + newMech.Cost);
        Core2026Proof.End(g); // opponent's turn
        g.AuraUpdate();
        Check(HasControllerEnchant(p, "TTN_854e") && golem.Cost == 2, "aura persists through the opponent's turn");
        Core2026Proof.End(g); // player's second turn begins
        g.AuraUpdate();
        Check(HasControllerEnchant(p, "TTN_854e") && golem.Cost == 2, "still active on the second turn (3 -> 2), got " + golem.Cost);
        Core2026Proof.End(g); // end of the second turn
        g.AuraUpdate();
        Check(!HasControllerEnchant(p, "TTN_854e"), "Empowered Workshop expires after lasting 2 turns");
        Check(golem.Cost == 3 && newMech.Cost == 2 && yeti.Cost == 4, "Mech costs return to normal after expiry: " + golem.Cost + "/" + newMech.Cost + "/" + yeti.Cost);
    }

    // ---------------------------------------------------------------- NEUTRAL / PRIEST

    private static void Hodir()
    {
        var g = NewGame(); var p = g.Player1;
        ClearHand(p);
        var hodir = (Minion)Play(g, p, "TTN_752");
        Check(hodir.Card.ATK == 8 && hodir.Card.Health == 8 && hodir.AttackDamage == 8 && hodir.Health == 8, "Hodir is an 8/8");
        var yeti = (Minion)Play(g, p, Yeti);
        Check(yeti.AttackDamage == 8 && yeti.Health == 8 && HasEnchant(yeti, "TTN_752e1"), "first minion played becomes 8/8 with Gigantic!, got " + yeti.AttackDamage + "/" + yeti.Health);
        var boar = (Minion)Play(g, p, Boar);
        Check(boar.AttackDamage == 8 && boar.Health == 8 && HasEnchant(boar, "TTN_752e1"), "second minion played becomes 8/8, got " + boar.AttackDamage + "/" + boar.Health);
        var croc = (Minion)Play(g, p, Croc);
        Check(croc.AttackDamage == 8 && croc.Health == 8 && HasEnchant(croc, "TTN_752e1"), "third minion played becomes 8/8, got " + croc.AttackDamage + "/" + croc.Health);
        var ogre = (Minion)Play(g, p, Ogre);
        Check(ogre.AttackDamage == 6 && ogre.Health == 7 && !HasEnchant(ogre, "TTN_752e1"), "fourth minion played keeps its own 6/7 stats, got " + ogre.AttackDamage + "/" + ogre.Health);
        Check(hodir.AttackDamage == 8 && hodir.Health == 8 && EnchantCount(hodir, "TTN_752e1") == 0, "Hodir's own play neither consumed a charge nor changed its 8/8 stats");
    }

    private static void CrystallineStatue()
    {
        var g = NewGame(p1: CardClass.DEMONHUNTER); var p = g.Player1;
        ClearHand(p);
        var statue = (Minion)Play(g, p, "TTN_840");
        Check(statue.Card.AssetId == 97475 && statue.Card.Rarity == Rarity.RARE && statue.Card.IsRace(Race.ELEMENTAL), "Crystalline Statue is a 2-mana 5/4 Demon Hunter Elemental Rare");
        Check(statue.IsDormant && statue.Untouchable, "Starts Dormant: the statue enters play Dormant and Untouchable");
        Check(statue.AttackDamage == 5 && statue.Health == 4 && statue.IsRush, "dormant body keeps 5/4 stats and Rush");
        var victim = Summon(p.Opponent, Croc);
        for (int i = 1; i <= 3; i++)
        {
            var drawn = Generic.Draw(p);
            Check(drawn != null && statue.IsDormant, "still Dormant after " + i + " own draw(s)");
        }
        Generic.Draw(p.Opponent);
        Generic.Draw(p.Opponent);
        Check(statue.IsDormant, "two opponent draws do not advance the statue");
        Generic.Draw(p);
        Check(!statue.IsDormant, "awakens after the fourth own draw");
        Check(statue.Zone == p.BoardZone && !statue.Untouchable && statue.AttackDamage == 5 && statue.Health == 4 && statue.IsRush,
            "awakened statue is an active 5/4 Rush minion on the board");
        var attackOption = p.Options().OfType<MinionAttackTask>().Any(t => t.Source?.Id == statue.Id && t.Target?.Id == victim.Id);
        Check(attackOption, "awakened statue can be selected to attack the enemy minion");
    }

    private static void MeltedMaker()
    {
        var g = NewGame(); var p = g.Player1;
        ClearHand(p);
        var maker = (Minion)Play(g, p, "TTN_729");
        Check(maker.Card.ATK == 3 && maker.Card.Health == 3 && maker.Card.IsRace(Race.ELEMENTAL), "Melted Maker is a 3/3 Elemental");
        var y = Add(p, Sanitize);
        Check(p.HandZone.Count == 1 && y.Card.AssetId == 100875, "fixture: forgeable Sanitize in hand");
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        Check(ForgeCardTask.IsValid(p, y), "fixture: Sanitize can be Forged");
        Check(g.Process(ForgeCardTask.Any(p, y)), "Forge action accepted");
        Check(y.Card.AssetId == ForgedSanitizeDbf, "fixture: Sanitize transformed into forged Sanitize, got " + y.Card.AssetId);
        Check(p.HandZone.Count == 2, "Melted Maker gives a copy of the forged card: hand=" + p.HandZone.Count + " ["
            + string.Join(",", p.HandZone.Select(c => c.Card.Id + ":" + c.Card.AssetId)) + "]");
        Check(p.HandZone.All(c => c.Card.AssetId == ForgedSanitizeDbf), "both the forged original and the granted copy are the forged definition");
        Check(p.HandZone.Count(c => c.Id != y.Id) == 1, "exactly one new copy entity was added beside the forged original");

        // Without Melted Maker, Forging gives no copy.
        var g2 = NewGame(); var p2 = g2.Player1;
        ClearHand(p2);
        var y2 = Add(p2, Sanitize);
        p2.BaseMana = 10; p2.UsedMana = 0; p2.TemporaryMana = 0;
        Check(g2.Process(ForgeCardTask.Any(p2, y2)), "control forge accepted");
        Check(y2.Card.AssetId == ForgedSanitizeDbf && p2.HandZone.Count == 1, "without Melted Maker only the forged original remains, hand=" + p2.HandZone.Count);
    }

    private static void ShapelessConstellation()
    {
        var g = NewGame(p1: CardClass.PRIEST); var p = g.Player1;
        ClearHand(p);
        var handYeti = Add(p, Yeti);
        var card = Add(p, "TTN_441");
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        PlayEntity(g, p, card);
        Check(p.BoardZone.Count == 1, "Shapeless Constellation is the only minion on the board, count=" + p.BoardZone.Count);
        var body = p.BoardZone.Single();
        Check(body.Card.Id == Yeti && body.Card.AssetId == Cards.FromId(Yeti).AssetId, "transformed into a copy of the random hand minion (Chillwind Yeti), got " + body.Card.Id);
        Check(body.AttackDamage == 8 && body.Health == 8 && HasEnchant(body, "TTN_441e2"), "copy is an 8/8 through the official Shapeless actor, got " + body.AttackDamage + "/" + body.Health);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Id == handYeti.Id, "the source minion remains in hand (a copy was made, not consumed)");

        // Two hand minions: one is chosen randomly and copied; both stay in hand.
        var g2 = NewGame(p1: CardClass.PRIEST); var p2 = g2.Player1;
        ClearHand(p2);
        Add(p2, Yeti);
        Add(p2, Boar);
        var card2 = Add(p2, "TTN_441");
        p2.BaseMana = 10; p2.UsedMana = 0; p2.TemporaryMana = 0;
        PlayEntity(g2, p2, card2);
        var body2 = p2.BoardZone.Single();
        Check((body2.Card.Id == Yeti || body2.Card.Id == Boar) && body2.AttackDamage == 8 && body2.Health == 8,
            "with two minions in hand the result is an 8/8 copy of one of them: " + body2.Card.Id + " " + body2.AttackDamage + "/" + body2.Health);
        Check(p2.HandZone.Count == 2 && p2.HandZone.Any(c => c.Card.Id == Yeti) && p2.HandZone.Any(c => c.Card.Id == Boar),
            "both hand minions (Yeti and Boar) remain in hand");
    }

    private static void MortalEradication()
    {
        // Three enemy minions with total 5 Health: all five 1-damage packets must kill all three; heal 2 x 3 = 6.
        var g = NewGame(p1: CardClass.WARLOCK); var p = g.Player1;
        ClearHand(p);
        var b1 = Summon(p.Opponent, Boar);
        var b2 = Summon(p.Opponent, Boar);
        var croc = Summon(p.Opponent, Croc);
        p.Hero.Damage = 10;
        Play(g, p, "TTN_460");
        g.DeathProcessingAndAuraUpdate();
        Check(b1.IsDead && b2.IsDead && croc.IsDead && p.Opponent.BoardZone.Count == 0,
            "5 damage randomly split kills the 1/1, 1/1 and 2/3 (total Health 5); remaining enemy board=" + p.Opponent.BoardZone.Count);
        Check(p.Opponent.Hero.Damage == 0, "the enemy hero is not damaged");
        Check(p.Hero.Damage == 4, "Restore 2 Health per killed minion (3 kills -> 6 healed, 10 -> 4), got " + p.Hero.Damage);

        // One 4/5 Yeti: all 5 damage kills it; heal 2.
        var g2 = NewGame(p1: CardClass.WARLOCK); var p2 = g2.Player1;
        ClearHand(p2);
        var yeti = Summon(p2.Opponent, Yeti);
        p2.Hero.Damage = 10;
        Play(g2, p2, "TTN_460");
        g2.DeathProcessingAndAuraUpdate();
        Check(yeti.IsDead && p2.Opponent.BoardZone.Count == 0, "5 damage kills a lone 4/5 Yeti");
        Check(p2.Hero.Damage == 8, "one kill restores 2 Health (10 -> 8), got " + p2.Hero.Damage);

        // Spell Damage +1 (Kobold Geomancer): total split damage becomes 6 against two 6/7 Ogres; no kills, no heal.
        var g3 = NewGame(p1: CardClass.WARLOCK); var p3 = g3.Player1;
        ClearHand(p3);
        Summon(p3, "CS2_142");
        var o1 = Summon(p3.Opponent, Ogre);
        var o2 = Summon(p3.Opponent, Ogre);
        p3.Hero.Damage = 10;
        Play(g3, p3, "TTN_460");
        g3.DeathProcessingAndAuraUpdate();
        Check(o1.Damage + o2.Damage == 6, "with Spell Damage +1 the spell deals 5 + 1 = 6 damage in total, got " + (o1.Damage + o2.Damage));
        Check(p3.Hero.Damage == 10, "no enemy minion died -> no healing, hero damage stays 10");
    }

    private static void AstralAutomaton()
    {
        var g = NewGame(p1: CardClass.PRIEST); var p = g.Player1;
        ClearHand(p);
        var a1 = (Minion)Play(g, p, "TTN_401");
        Check(a1.Card.ATK == 1 && a1.Card.Health == 2 && a1.AttackDamage == 1 && a1.Health == 2 && EnchantCount(a1, "TTN_401e") == 0,
            "first Astral Automaton is a plain 1/2 with no Defense Matrix Online actor");
        var a2 = (Minion)Play(g, p, "TTN_401");
        Check(a1.AttackDamage == 2 && a1.Health == 3 && a2.AttackDamage == 2 && a2.Health == 3,
            "second Automaton: both are 2/3, got a1=" + a1.AttackDamage + "/" + a1.Health + " a2=" + a2.AttackDamage + "/" + a2.Health);
        Check(EnchantCount(a1, "TTN_401e") == 1 && EnchantCount(a2, "TTN_401e") == 1, "each Automaton has exactly one +1/+1 actor");
        var a3 = Summon(p, "TTN_401");
        Check(a1.AttackDamage == 3 && a2.AttackDamage == 3 && a3.AttackDamage == 3 && a1.Health == 4 && a2.Health == 4 && a3.Health == 4,
            "summoned third Automaton brings all three to 3/4, got " + a1.AttackDamage + "/" + a1.Health + " " + a3.AttackDamage + "/" + a3.Health);
        Check(EnchantCount(a1, "TTN_401e") == 2 && EnchantCount(a2, "TTN_401e") == 2 && EnchantCount(a3, "TTN_401e") == 2,
            "each of the three Automatons carries two +1/+1 actors");
        var yeti = Summon(p, Yeti);
        Check(yeti.AttackDamage == 4 && yeti.Health == 5 && EnchantCount(yeti, "TTN_401e") == 0, "a non-Automaton minion is not buffed");
    }

    private static void FlameBehemoth()
    {
        var g = NewGame(); var p = g.Player1;
        ClearHand(p);
        var body = (Minion)Play(g, p, "TTN_716");
        Check(body.Card.ATK == 4 && body.Card.Health == 5 && body.Card.IsRace(Race.MECHANICAL), "Flame Behemoth is a 4/5 Mechanical minion");
        Check(p.HandZone.Count == 2, "Battlecry adds two cards to hand, got " + p.HandZone.Count);
        foreach (var h in p.HandZone)
        {
            Check(h.Card.Collectible && h.Card.Implemented && h.Card.Type == CardType.MINION && h.Card.Modular
                && h.Card.IsRace(Race.MECHANICAL) && (int)h.Card.Set == Titans,
                "generated card is an implemented TITANS collectible Magnetic Mech: " + h.Card.Id);
            Check(HasEnchant(h, "TTN_716e"), h.Card.Id + " carries 110% Efficiency");
            Check(h.Cost == h.Card.Cost - 2, h.Card.Id + " costs (2) less: printed " + h.Card.Cost + " -> " + h.Cost);
        }
    }

    // ---------------------------------------------------------------- MAGE / YOGG

    private static void ChillOMatic()
    {
        // Standalone: 2-mana 2/3 Mechanical; any character damaged by it is Frozen (enemy hero and minion).
        var g = NewGame(p1: CardClass.MAGE); var p = g.Player1;
        ClearHand(p);
        var chill = (Minion)Play(g, p, "TTN_077");
        Check(chill.Card.ATK == 2 && chill.Card.Health == 3 && chill.Card.IsRace(Race.MECHANICAL), "Chill-o-matic is a 2/3 Mechanical minion");
        Attack(g, chill, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 2 && p.Opponent.Hero.IsFrozen, "the enemy hero damaged by Chill-o-matic is Frozen");
        var croc = Summon(p.Opponent, Croc);
        Attack(g, chill, croc);
        Check(croc.Damage == 2 && croc.IsFrozen, "an enemy minion damaged by Chill-o-matic is Frozen");
        Check(chill.Damage == 2 && !chill.IsFrozen, "Chill-o-matic's own damage from the retaliation does not freeze it");

        // Magnetized onto Harvest Golem: host gets +2/+3 and inherits the freeze-on-damage trigger.
        var g2 = NewGame(p1: CardClass.MAGE); var p2 = g2.Player1;
        var host = Summon(p2, Golem); // 2/3
        var token = Add(p2, "TTN_077");
        var option = MagneticDropOption(p2, token, host);
        Check(option != null && g2.Process(option), "Chill-o-matic can be magnetized onto Harvest Golem");
        Check(host.AttackDamage == 4 && host.Health == 6 && HasEnchant(host, "TTN_077e"),
            "host got +2/+3 from the merge (2/3 -> 4/6) and the TTN_077e merge actor, got " + host.AttackDamage + "/" + host.Health);
        var target = Summon(p2.Opponent, Yeti);
        Attack(g2, host, target);
        Check(target.Damage == 4 && target.Health == 1 && target.IsFrozen, "the magnetized host's damage Freezes the damaged enemy Yeti");
    }

    private static void VoidScripture()
    {
        // Affordable: discovered spell goes to hand and a free copy is cast -> 2 casts recorded (Void Scripture + copy).
        var g = NewGame(p1: CardClass.MAGE); var p = g.Player1;
        ClearHand(p);
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        var card = Add(p, "YOG_507");
        int castsBefore = g.HistoryFacts.Query.Casts().Count(f => f.ControllerId == p.Id && f.Outcome == HistoryCastOutcome.Completed);
        PlayEntity(g, p, card);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Void Scripture opens a three-offer spell Discover");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id]).ToArray();
        Check(offers.All(e => e.Card.Type == CardType.SPELL && e.Card.Collectible),
            "all offers are collectible spells: " + string.Join(",", offers.Select(e => e.Card.Id)));
        int remaining = p.RemainingMana;
        Check(remaining == 8, "fixture: 8 Mana remains after paying 2 for Void Scripture, got " + remaining);
        var pick = offers.Where(e => e.Cost <= remaining).OrderByDescending(e => e.Cost).FirstOrDefault();
        Check(pick != null, "fixture: at least one offered spell is affordable with remaining Mana");
        PlayerDecisionProof.Answer(g, pick.Id);
        g.AuraUpdate();
        Check(p.Choice == null && p.HandZone.Any(c => c.Card.Id == pick.Card.Id), "the discovered spell is added to hand: " + pick.Card.Id);
        var castsNow = g.HistoryFacts.Query.Casts().Where(f => f.ControllerId == p.Id && f.Outcome == HistoryCastOutcome.Completed).ToArray();
        int copyCasts = castsNow.Count(f => f.DefinitionKnown && f.DbfId == pick.Card.AssetId);
        int totalCasts = castsNow.Length - castsBefore;
        Check(copyCasts >= 1, "affordable discovered spell (" + pick.Card.Id + ", cost " + pick.Cost + ") is cast as a copy: casts of its definition=" + copyCasts + ", total new casts=" + totalCasts);
        Check(totalCasts >= 2, "Void Scripture plus the copy produced at least two casts, got " + totalCasts);

        // Unaffordable: only 1 Mana remains; the discovered spell still enters hand but no copy is cast -> 1 cast.
        var g2 = NewGame(p1: CardClass.MAGE); var p2 = g2.Player1;
        ClearHand(p2);
        var card2 = Add(p2, "YOG_507");
        p2.BaseMana = 3; p2.UsedMana = 0; p2.TemporaryMana = 0;
        int before2 = g2.HistoryFacts.Query.Casts().Count(f => f.ControllerId == p2.Id && f.Outcome == HistoryCastOutcome.Completed);
        var play = p2.Options().OfType<PlayCardTask>().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card2.Id);
        Check(play != null && g2.Process(play), "Void Scripture played with 3 Mana");
        Check(p2.RemainingMana == 1, "fixture: 1 Mana remains after paying 2, got " + p2.RemainingMana);
        Check(p2.Choice != null && p2.Choice.Choices.Count == 3, "Void Scripture opens a three-offer spell Discover");
        var offers2 = p2.Choice.Choices.Select(id => g2.IdEntityDic[id]).ToArray();
        var pricey = offers2.Where(e => e.Cost > 1).OrderByDescending(e => e.Cost).FirstOrDefault();
        Check(pricey != null, "fixture: at least one offered spell costs more than the 1 remaining Mana: " + string.Join(",", offers2.Select(e => e.Card.Id + ":" + e.Cost)));
        PlayerDecisionProof.Answer(g2, pricey.Id);
        g2.AuraUpdate();
        Check(p2.Choice == null && p2.HandZone.Any(c => c.Card.Id == pricey.Card.Id), "the unaffordable discovered spell is still added to hand: " + pricey.Card.Id);
        Check(pricey.Cost > p2.RemainingMana, "chosen spell costs " + pricey.Cost + " > remaining Mana " + p2.RemainingMana);
        var casts2 = g2.HistoryFacts.Query.Casts().Where(f => f.ControllerId == p2.Id && f.Outcome == HistoryCastOutcome.Completed).ToArray();
        int copyCasts2 = casts2.Count(f => f.DefinitionKnown && f.DbfId == pricey.Card.AssetId);
        Check(copyCasts2 == 0, "no copy is cast when the remaining Mana is insufficient: casts of the chosen spell definition = " + copyCasts2);
        Check(casts2.Length - before2 == 1, "only Void Scripture itself was cast next: total new casts = " + (casts2.Length - before2));
    }

    private static void ShadowtouchedKvaldir()
    {
        var g = NewGame(p1: CardClass.PRIEST); var p = g.Player1;
        ClearHand(p);
        p.Hero.Damage = 10;
        var kvaldir = (Minion)Play(g, p, "YOG_300");
        Check(kvaldir.Card.ATK == 1 && kvaldir.Card.Health == 3 && kvaldir.Card.IsRace(Race.UNDEAD), "Shadowtouched Kvaldir is a 1/3 Undead");
        Check(HasControllerEnchant(p, "YOG_300e"), "Battlecry attaches the one-shot Twisted to the Core grant");
        p.Hero.HeroPower.IsExhausted = false;
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        Check(g.Process(HeroPowerTask.Any(p, p.Hero)), "fixture: Priest Lesser Heal targeting our damaged hero accepted");
        Check(p.Hero.Damage == 12, "the next healing effect (Lesser Heal 2) deals damage instead: hero damage 10 -> 12, got " + p.Hero.Damage);
        Check(!HasControllerEnchant(p, "YOG_300e"), "the Kvaldir grant is consumed by that first converted heal");
        p.Hero.HeroPower.IsExhausted = false;
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        Check(g.Process(HeroPowerTask.Any(p, p.Hero)), "fixture: second Lesser Heal accepted");
        Check(p.Hero.Damage == 10, "the following healing effect heals normally again (12 -> 10), got " + p.Hero.Damage);
    }
}
