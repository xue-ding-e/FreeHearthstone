using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

// TITANS third collectible batch (WildTitansBatchC): Choose One pairs, Earthen/Treant token synergy, resurrect,
// fatigue, Secrets, Temporary copies, next-spell Spell Damage, Smelt and Runes of Darkness.
internal static class TitansBatch3Proof
{
    private const int Titans = 1858;
    private const string Yeti = "CS2_182";     // Chillwind Yeti: 4-mana 4/5
    private const string Boar = "CS2_171";     // Stonetusk Boar: 1-mana 1/1 Charge
    private const string Croc = "CS2_120";     // River Crocolisk: 2-mana neutral 2/3 Beast
    private const string Fireball = "CS2_029"; // 4-mana Fire spell (6 damage)
    private const string Treant = "TTN_950t2";
    private const string Ancient = "TTN_903t4";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);

    [GroupProof("titans-batch-3")]
    internal static void Run()
    {
        var cases = new (string Name, Action Run)[]
        {
            ("Registration", Registration),
            ("TTN_071 Sif", Sif),
            ("TTN_504 Bait and Switch", BaitAndSwitch),
            ("YOG_082 Celestial Shot", CelestialShot),
            ("TTN_803 Smelt", Smelt),
            ("YOG_500 General Vezax", GeneralVezax),
            ("TTN_857 Tyr", Tyr),
            ("TTN_927 Conservator Nymph", ConservatorNymph),
            ("TTN_926 Ancient of Growth", AncientOfGrowth),
            ("TTN_940 Freya, Keeper of Nature", FreyaKeeperOfNature),
            ("TTN_900 Stoneheart King / TTN_856 Disciple of Amitus", EarthenLine),
            ("TTN_718 Starlight Whelp", StarlightWhelp),
            ("TTN_742 Celestial Projectionist", CelestialProjectionist),
            ("YOG_301 Encroaching Insanity", EncroachingInsanity),
            ("YOG_511 Runes of Darkness", RunesOfDarkness)
        };
        var failures = new List<string>();
        foreach (var test in cases)
        {
            try { test.Run(); }
            catch (Exception e) { failures.Add(test.Name + ": " + e.Message); }
        }
        if (failures.Count > 0)
        {
            foreach (string failure in failures) Console.WriteLine("FAIL titans-batch-3 " + failure);
            throw new Exception("titans-batch-3: " + failures.Count + " scenario(s) failed");
        }
        Console.WriteLine("PASS titans-batch-3: 15 TITANS/YOG cards (+5 branch/token cards, 5 enchantments) registered and behaviour proven "
            + "(spell-damage scaling, Secrets, next-spell Spell Damage, Armor costs/repeat, Armor deathrattle resummon, class resurrect, Treant transforms, Choose One, Earthen scaling, Temporary copy, fatigue, weapon Discover/Corpses)");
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

    private static bool IsDead(Minion m) => m.IsDead || m.ToBeDestroyed || m.Zone.Type == Zone.GRAVEYARD;

    private static bool HasEnchant(IPlayable p, string id) => p.AppliedEnchantments?.Any(e => e.Card.Id == id) == true;

    private static int EnchantCount(IPlayable p, string id) => p.AppliedEnchantments?.Count(e => e.Card.Id == id) ?? 0;

    // Enumerate a Choose One play option by its 1-based branch index (the shared option enumeration).
    private static IPlayable Choose(Game g, Controller p, string id, int branch, ICharacter target = null)
    {
        var card = Add(p, id);
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.Source?.Id == card.Id && t.ChooseOne == branch
            && t.Target?.Id == target?.Id);
        Check(task != null, id + " option enumerated: branch " + branch);
        Check(g.Process(task), id + " option accepted: branch " + branch);
        return card;
    }

    // ---------------------------------------------------------------- registration

    private static void Registration()
    {
        var ids = new[]
        {
            "TTN_071", "TTN_504", "TTN_718", "TTN_742", "TTN_857", "TTN_927", "TTN_926", "TTN_940", "TTN_900",
            "TTN_856", "TTN_803", "YOG_301", "YOG_500", "YOG_511", "YOG_082"
        };
        foreach (string id in ids)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.ExcludeFromLegacyRandomPools && card.Collectible
                && (int)card.Set == Titans, "registered collectible TITANS card: " + id);
        }
        foreach (string id in new[] { "TTN_926a", "TTN_926b", "TTN_940a", "TTN_940b", "TTN_900t", Treant, Ancient })
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && !card.Collectible && (int)card.Set == Titans,
                "noncollectible TITANS branch/token available: " + id);
        }
        foreach (string id in new[] { "TTN_504e", "TTN_803e", "TTN_900e2", "YOG_082e", "YOG_511e" })
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Type == CardType.ENCHANTMENT && card.Implemented && !card.Collectible
                && card.Power != null && (card.Power.Enchant != null || card.Power.Aura != null),
                "registered enchantment actor: " + id);
        }
        Check(Cards.FromId("YOG_511e").Power.Enchant.Effects.Length == 2
            && Cards.FromId("YOG_511e").Power.Enchant.Effects.Any(e => e.Tag == GameTag.DURABILITY),
            "YOG_511e is +1 Attack and +1 Durability");
        Check(Cards.FromId("TTN_900e2").Power.Enchant.Effects.Length == 2, "TTN_900e2 is +2/+2");
        Check(Cards.FromId("YOG_082e").Power.Aura != null && Cards.FromId("YOG_082e").Power.Trigger?.Type == TriggerType.AFTER_CAST,
            "YOG_082e is a next-spell controller aura consumed on AFTER_CAST");
        Check(Cards.FromId("TTN_071").Power.Trigger?.Type == TriggerType.AFTER_CAST && Cards.FromId("TTN_071").Power.PowerTask != null,
            "Sif refreshes on entry and after friendly casts");
        Check(Cards.FromId("TTN_504").Power.Trigger?.Type == TriggerType.ATTACK && Cards.FromId("TTN_504")[GameTag.SECRET] == 1,
            "TTN_504 is a Secret listening to enemy attacks");
        Check(ChooseOneOptions.Overrides.TryGetValue("TTN_926", out var b926) && b926.SequenceEqual(new[] { "TTN_926a", "TTN_926b" })
            && ChooseOneOptions.Overrides.TryGetValue("TTN_940", out var b940) && b940.SequenceEqual(new[] { "TTN_940a", "TTN_940b" }),
            "Choose One override tables for TTN_926 and TTN_940");
        Check(Cards.FromId("TTN_900").Power.DeathrattleTask != null && Cards.FromId("TTN_856").Power.Trigger?.Type == TriggerType.TURN_END,
            "Earthen summoners installed");
        Console.WriteLine("titans-batch-3: registration ok for 15 collectible cards + 5 branch/token cards + 5 enchantments");
    }

    // ---------------------------------------------------------------- MAGE / HUNTER

    private static void Sif()
    {
        var g = NewGame(p1: CardClass.MAGE); var p = g.Player1;
        var sif = (Minion)Play(g, p, "TTN_071");
        Check(sif.Card.ATK == 4 && sif.Card.Health == 6 && sif.Card.Class == CardClass.MAGE && sif.Card.Rarity == Rarity.LEGENDARY,
            "TTN_071 is a 6-mana 4/6 Mage Legendary");
        Check(p.CurrentSpellPower == 1 && sif.SpellPower == 1,
            "Sif starts at Spell Damage +1 with no spell schools cast, got " + p.CurrentSpellPower + "/" + sif.SpellPower);
        Play(g, p, "TTN_483"); // Holy
        Check(sif.SpellPower == 2 && p.CurrentSpellPower == 2,
            "one distinct school (Holy) raises Sif to Spell Damage +2, got " + p.CurrentSpellPower);
        Play(g, p, "TTN_483"); // Holy again: same school
        Check(sif.SpellPower == 2 && p.CurrentSpellPower == 2,
            "a second spell of the same school does not improve Sif, got " + p.CurrentSpellPower);
        Play(g, p, "TTN_722"); // Nature
        Check(sif.SpellPower == 3 && p.CurrentSpellPower == 3,
            "a second distinct school (Nature) raises Sif to Spell Damage +3, got " + p.CurrentSpellPower);
        Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball 6 + 3 Spell Damage = 9
        Check(p.Opponent.Hero.Damage == 9, "Fireball with Sif at +3 Spell Damage deals 9, got " + p.Opponent.Hero.Damage);
        Check(sif.SpellPower == 4 && p.CurrentSpellPower == 4,
            "the Fire spell itself is the third distinct school; Sif rises to +4 after the cast, got " + sif.SpellPower);
    }

    private static void BaitAndSwitch()
    {
        var g = NewGame(p1: CardClass.HUNTER); var p = g.Player1;
        var defender = Summon(p, Yeti);
        Play(g, p, "TTN_504");
        Check(p.SecretZone.Count == 1 && p.BoardZone.Contains(defender), "TTN_504 is played as a Secret");
        Check(defender.AttackDamage == 4, "fixture: defender is an unbuffed 4/5 Yeti");
        Core2026Proof.End(g);
        var attacker = Summon(p.Opponent, Yeti);
        Attack(g, attacker, defender);
        Check(p.SecretZone.Count == 0, "Bait and Switch triggers and leaves the Secret zone when a friendly minion is attacked");
        Check(defender.AttackDamage == 7 && defender.Health == 4 && defender.Damage == 4 && defender.Zone == p.BoardZone,
            "defender got +3/+3 (7 Attack, 8 max Health) before combat and took 4, got " + defender.AttackDamage + "/" + defender.Health);
        Check(HasEnchant(defender, "TTN_504e"), "defender carries the official TTN_504e +3/+3 actor");
        Check(IsDead(attacker), "the buffed 7-Attack defender kills the 4/5 attacker");
    }

    private static void CelestialShot()
    {
        var g = NewGame(p1: CardClass.HUNTER); var p = g.Player1;
        var yeti = Summon(p.Opponent, Yeti);
        Play(g, p, "YOG_082", yeti);
        Check(yeti.Damage == 3, "Celestial Shot deals 3 to its target (not boosted by its own next-spell effect), got " + yeti.Damage);
        Check(p.CurrentSpellPower == 2, "the next spell has Spell Damage +2, got " + p.CurrentSpellPower);
        Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball 6 + 2 = 8
        Check(p.Opponent.Hero.Damage == 8, "the next spell gets +2 Spell Damage (Fireball 6 -> 8), got " + p.Opponent.Hero.Damage);
        Check(p.CurrentSpellPower == 0, "the +2 Spell Damage is consumed by that spell, got " + p.CurrentSpellPower);
        Play(g, p, "CS2_029", p.Opponent.Hero); // plain 6
        Check(p.Opponent.Hero.Damage == 14, "the following spell has no bonus (8 + 6 = 14), got " + p.Opponent.Hero.Damage);
        Check(p.BoardZone.Count == 0 && p.HandZone.Count == 0, "Celestial Shot leaves no body or lingering hand card");
    }

    // ---------------------------------------------------------------- WARRIOR

    private static void Smelt()
    {
        // 5 Armor: first +3/+3, lose 3 Armor, repeat once on the only hand minion -> 10/11.
        var g = NewGame(p1: CardClass.WARRIOR); var p = g.Player1;
        var yeti = Add(p, Yeti) as Minion;
        p.Hero.Armor = 5;
        Play(g, p, "TTN_803");
        Check(yeti.AttackDamage == 10 && yeti.Health == 11 && EnchantCount(yeti, "TTN_803e") == 2,
            "Smelt with 5 Armor buffs the only hand minion twice (+6/+6): 4/5 -> 10/11, got " + yeti.AttackDamage + "/" + yeti.Health);
        Check(p.Hero.Armor == 2, "Smelt lost 3 Armor for the repeat (5 -> 2), got " + p.Hero.Armor);
        Check(yeti.Zone == p.HandZone, "the buffed minion stays in hand");

        // 2 Armor: one +3/+3 only, no Armor loss.
        var g2 = NewGame(p1: CardClass.WARRIOR); var p2 = g2.Player1;
        var yeti2 = Add(p2, Yeti) as Minion;
        p2.Hero.Armor = 2;
        Play(g2, p2, "TTN_803");
        Check(yeti2.AttackDamage == 7 && yeti2.Health == 8 && EnchantCount(yeti2, "TTN_803e") == 1,
            "Smelt with only 2 Armor buffs once (4/5 -> 7/8), got " + yeti2.AttackDamage + "/" + yeti2.Health);
        Check(p2.Hero.Armor == 2, "Smelt does not lose Armor it cannot pay (still 2), got " + p2.Hero.Armor);

        // No minion in hand: nothing happens and Armor is not lost.
        var g3 = NewGame(p1: CardClass.WARRIOR); var p3 = g3.Player1;
        p3.Hero.Armor = 5;
        Play(g3, p3, "TTN_803");
        Check(p3.Hero.Armor == 5 && p3.HandZone.Count == 0, "Smelt with no hand minion does nothing and loses no Armor, armor=" + p3.Hero.Armor);
    }

    private static void GeneralVezax()
    {
        var g = NewGame(p1: CardClass.WARRIOR); var p = g.Player1;
        var vezax = (Minion)Play(g, p, "YOG_500");
        Check(vezax.Card.ATK == 7 && vezax.Card.Health == 6 && vezax.Card.Rarity == Rarity.LEGENDARY && vezax.IsRush,
            "General Vezax is a 7/6 Rush Warrior Legendary");
        Check(p.Hero.Armor == 4, "Battlecry gains 4 Armor, got " + p.Hero.Armor);
        Kill(g, vezax);
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.Armor == 0, "Deathrattle lost the 4 Armor to resummon, got " + p.Hero.Armor);
        Check(p.BoardZone.Count == 1, "General Vezax resummoned itself, board=" + p.BoardZone.Count);
        var copy = p.BoardZone.Single();
        Check(copy.Card.Id == "YOG_500" && copy.AttackDamage == 7 && copy.Health == 6 && copy.IsRush && copy.Card.Deathrattle,
            "the resummoned copy is a fresh 7/6 Rush minion with its Deathrattle");
        Kill(g, copy);
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Count == 0 && p.Hero.Armor == 0,
            "with 0 Armor the second death cannot pay and does not resummon, board=" + p.BoardZone.Count);

        // Less than 4 Armor: cannot pay, no resummon, Armor untouched.
        var g2 = NewGame(p1: CardClass.WARRIOR); var p2 = g2.Player1;
        var vezax2 = (Minion)Play(g2, p2, "YOG_500");
        p2.Hero.Armor = 2;
        Kill(g2, vezax2);
        g2.DeathProcessingAndAuraUpdate();
        Check(p2.BoardZone.Count == 0 && p2.Hero.Armor == 2,
            "with 2 Armor General Vezax does not resummon and keeps the remaining Armor, board=" + p2.BoardZone.Count + " armor=" + p2.Hero.Armor);
    }

    // ---------------------------------------------------------------- PALADIN

    private static void Tyr()
    {
        var g = NewGame(p1: CardClass.PALADIN); var p = g.Player1;
        var a2 = Summon(p, "EX1_362");  // Argent Protector: Paladin 2/2 (2 Attack)
        var a3 = Summon(p, "LOE_017");  // Keeper of Uldaman: Paladin 3/4 (3 Attack)
        var a4 = Summon(p, "KAR_057");  // Ivory Knight: Paladin 4/4 (4 Attack)
        var neutral = Summon(p, "CS2_120"); // neutral 2/3 (2 Attack) — must be ignored (not our class)
        Check(a2.Card.ATK == 2 && a2.Card.Class == CardClass.PALADIN && a3.Card.ATK == 3 && a3.Card.Class == CardClass.PALADIN
            && a4.Card.ATK == 4 && a4.Card.Class == CardClass.PALADIN && neutral.Card.ATK == 2 && neutral.Card.Class == CardClass.NEUTRAL,
            "fixture: 2-, 3-, 4-Attack Paladin minions plus a neutral 2-Attack minion");
        Kill(g, a2);
        Kill(g, a3);
        Kill(g, a4);
        Kill(g, neutral);
        ClearHand(p);
        var tyr = (Minion)Play(g, p, "TTN_857");
        Check(tyr.Card.ATK == 4 && tyr.Card.Health == 5 && tyr.Card.Class == CardClass.PALADIN, "TTN_857 is a 6-mana 4/5 Paladin Legendary");
        var revived = p.BoardZone.Where(m => m != tyr).ToArray();
        Check(revived.Length == 3, "Tyr resurrects exactly three minions (2-, 3-, 4-Attack), got " + revived.Length);
        Check(revived.Count(m => m.Card.Id == "EX1_362") == 1 && revived.Count(m => m.Card.Id == "LOE_017") == 1
            && revived.Count(m => m.Card.Id == "KAR_057") == 1,
            "revived the Paladin 2-, 3- and 4-Attack minions: " + string.Join(",", revived.Select(m => m.Card.Id)));
        Check(!revived.Any(m => m.Card.Id == "CS2_120"), "the neutral 2-Attack minion is not resurrected (from your class only)");
        Check(revived.Single(m => m.Card.Id == "EX1_362").AttackDamage == 2 && revived.Single(m => m.Card.Id == "LOE_017").AttackDamage == 3
            && revived.Single(m => m.Card.Id == "KAR_057").AttackDamage == 4, "revived bodies keep their printed stats (2, 3, 4 Attack)");
    }

    private static void ConservatorNymph()
    {
        var g = NewGame(p1: CardClass.DRUID); var p = g.Player1;
        Play(g, p, "YOG_403"); // Aerosoilizer + 2/2 Treant token
        var treant = p.BoardZone.Single(m => m.Card.AssetId == 99806);
        Check(treant.AttackDamage == 2 && treant.Health == 2 && !treant.HasTaunt, "fixture: friendly 2/2 Treant");
        var nymph = Add(p, "TTN_927");
        PlayEntity(g, p, nymph, treant);
        var ancient = p.BoardZone.Single(m => m.Card.AssetId == 97457);
        Check(ancient.Card.Id == Ancient || ancient.Card.AssetId == 97457, "the targeted Treant is now the Timeless Ancient token");
        Check(ancient.AttackDamage == 5 && ancient.Health == 5 && ancient.HasTaunt && ancient.Zone == p.BoardZone,
            "Conservator Nymph transforms the friendly Treant into a 5/5 Ancient with Taunt, got " + ancient.AttackDamage + "/" + ancient.Health + " taunt=" + ancient.HasTaunt);
        Check(p.BoardZone.Count == 3 && ((Minion)nymph).AttackDamage == 3 && ((Minion)nymph).Health == 4,
            "board holds Aerosoilizer + Ancient + the 3/4 Nymph, got " + p.BoardZone.Count);
    }

    // ---------------------------------------------------------------- DRUID

    private static void AncientOfGrowth()
    {
        // Branch 1: Summon three 2/2 Treants.
        var g = NewGame(p1: CardClass.DRUID); var p = g.Player1;
        Choose(g, p, "TTN_926", 1);
        var body = p.BoardZone.SingleOrDefault(m => m.Card.Id == "TTN_926");
        var treants = p.BoardZone.Where(m => m.Card.AssetId == 99806).ToArray();
        Check(body != null && body.AttackDamage == 5 && body.Health == 5, "Ancient of Growth enters play as a 5/5");
        Check(treants.Length == 3 && treants.All(t => t.AttackDamage == 2 && t.Health == 2),
            "branch 1 (Treant Growth) summons three 2/2 Treants, got " + treants.Length);
        Check(p.BoardZone.Count == 4, "board is Ancient of Growth + three Treants, got " + p.BoardZone.Count);

        // Branch 2: Transform your Treants into 5/5 Ancients with Taunt.
        var g2 = NewGame(p1: CardClass.DRUID); var p2 = g2.Player1;
        Play(g2, p2, "YOG_403"); // one friendly 2/2 Treant
        var treant = p2.BoardZone.Single(m => m.Card.AssetId == 99806);
        Choose(g2, p2, "TTN_926", 2);
        var body2 = p2.BoardZone.SingleOrDefault(m => m.Card.Id == "TTN_926");
        var ancients = p2.BoardZone.Where(m => m.Card.AssetId == 97457).ToArray();
        Check(body2 != null && body2.AttackDamage == 5 && body2.Health == 5, "branch 2 still puts the 5/5 Ancient of Growth into play");
        Check(p2.BoardZone.Count(m => m.Card.AssetId == 99806) == 0, "no Treants remain after Ancient Growth");
        Check(ancients.Length == 1 && ancients[0] == treant && treant.Card.AssetId == 97457 && treant.AttackDamage == 5
            && treant.Health == 5 && treant.HasTaunt,
            "branch 2 (Ancient Growth) transforms the friendly Treant in place into a 5/5 Ancient with Taunt");
    }

    private static void FreyaKeeperOfNature()
    {
        // Branch 1: Summon copies of all other friendly minions (Freya itself excluded).
        var g = NewGame(p1: CardClass.DRUID); var p = g.Player1;
        Summon(p, Yeti);
        Summon(p, Boar);
        Choose(g, p, "TTN_940", 1);
        var freya = p.BoardZone.SingleOrDefault(m => m.Card.Id == "TTN_940");
        Check(freya != null && freya.AttackDamage == 4 && freya.Health == 6, "Freya enters play as a 4/6 Legendary");
        Check(p.BoardZone.Count == 5, "Freya + original Yeti/Boar + one copy of each = 5 minions, got " + p.BoardZone.Count);
        Check(p.BoardZone.Count(m => m.Card.Id == Yeti) == 2 && p.BoardZone.Count(m => m.Card.Id == Boar) == 2 && p.BoardZone.Count(m => m.Card.Id == "TTN_940") == 1,
            "branch 1 (Guardians of Life) summons copies of the other friendly minions only (two Yetis, two Boars, one Freya)");
        Check(p.BoardZone.Where(m => m.Card.Id == Yeti).All(m => m.AttackDamage == 4 && m.Health == 5)
            && p.BoardZone.Where(m => m.Card.Id == Boar).All(m => m.AttackDamage == 1 && m.Health == 1),
            "summoned copies keep the originals' stats");

        // Branch 2: Duplicate your hand.
        var g2 = NewGame(p1: CardClass.DRUID); var p2 = g2.Player1;
        Add(p2, Yeti);
        Add(p2, Fireball);
        Choose(g2, p2, "TTN_940", 2);
        Check(p2.BoardZone.Count == 1 && p2.BoardZone.Single().Card.Id == "TTN_940", "branch 2 puts only Freya on the board");
        Check(p2.HandZone.Count == 4 && p2.HandZone.Count(c => c.Card.Id == Yeti) == 2 && p2.HandZone.Count(c => c.Card.Id == Fireball) == 2,
            "branch 2 (Seeds of the Future) duplicates the hand: two Yetis and two Fireballs, got " + string.Join(",", p2.HandZone.Select(c => c.Card.Id)));
    }

    // ---------------------------------------------------------------- Earthen token line

    private static void EarthenLine()
    {
        var g = NewGame(p1: CardClass.PALADIN); var p = g.Player1;
        var king = Summon(p, "TTN_900");
        Check(king.Card.ATK == 3 && king.Card.Health == 2 && king.Card.Rarity == Rarity.RARE, "TTN_900 Stoneheart King is a 3/2 Paladin Rare");
        ClearHand(p);
        Kill(g, king);
        g.DeathProcessingAndAuraUpdate();
        var e1 = p.BoardZone.SingleOrDefault(m => m.Card.AssetId == 101547);
        Check(e1 != null && e1.Card.Id == "TTN_900t" && e1.AttackDamage == 2 && e1.Health == 2 && !HasEnchant(e1, "TTN_900e2"),
            "the first Earthen is a plain 2/2 (no earlier Earthen to scale from)");

        var king2 = Summon(p, "TTN_900");
        Kill(g, king2);
        g.DeathProcessingAndAuraUpdate();
        var earthen = p.BoardZone.Where(m => m.Card.AssetId == 101547 && m != e1).ToArray();
        Check(earthen.Length == 1, "second Stoneheart King summons a second Earthen, got " + earthen.Length);
        var e2 = earthen[0];
        Check(e2.AttackDamage == 4 && e2.Health == 4 && EnchantCount(e2, "TTN_900e2") == 1,
            "the second Earthen gains +2/+2 for the one earlier Earthen (4/4), got " + e2.AttackDamage + "/" + e2.Health);

        var amitus = (Minion)Play(g, p, "TTN_856");
        Check(amitus.Card.ATK == 4 && amitus.Card.Health == 5 && amitus.Card.Rarity == Rarity.EPIC, "TTN_856 Disciple of Amitus is a 4/5 Paladin Epic");
        Check(p.BoardZone.Count == 3, "board before end of turn: two Earthen + Disciple of Amitus, got " + p.BoardZone.Count);
        Core2026Proof.End(g);
        g.DeathProcessingAndAuraUpdate();
        var third = p.BoardZone.Where(m => m.Card.AssetId == 101547 && m != e1 && m != e2).ToArray();
        Check(third.Length == 1, "Disciple of Amitus summons one Earthen at the end of your turn, got " + third.Length);
        var e3 = third[0];
        Check(e3.AttackDamage == 6 && e3.Health == 6 && EnchantCount(e3, "TTN_900e2") == 2,
            "the third Earthen gains +2/+2 for each of the two earlier Earthen (2/2 -> 6/6), got " + e3.AttackDamage + "/" + e3.Health);
        Check(p.BoardZone.Count == 4 && p.BoardZone.Contains(amitus), "all three Earthen and the Disciple remain on the board");
    }

    // ---------------------------------------------------------------- NEUTRAL

    private static void StarlightWhelp()
    {
        // A deck that contains Starlight Whelp records the post-mulligan starting hand (TurnQueueRules capture).
        var deck = new List<Card> { Cards.FromId(Yeti), Cards.FromId(Yeti), Cards.FromId(Yeti), Cards.FromId("TTN_718") };
        deck.AddRange(Enumerable.Repeat(Cards.FromId(Yeti), 26));
        var g = new Game(new GameConfig
        {
            StartPlayer = 1, RandomSeed = 1, Shuffle = false, SkipMulligan = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = deck, Player2Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList()
        });
        g.StartGame();
        var p = g.Player1;
        ClearHand(p);
        ClearHand(g.Player2);
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0; p.NumCardsDrawnThisTurn = 0;
        var opening = p.OpeningHand;
        Check(opening != null && opening.Count > 0, "fixture: opening hand is recorded");
        Check(opening.Count == 3 || opening.Count == 4, "fixture: starting hand holds the dealt opening cards, count=" + opening.Count);
        var card = Add(p, "TTN_718");
        PlayEntity(g, p, card);
        var whelp = (Minion)card;
        Check(whelp.Card.Id == "TTN_718" && whelp.AttackDamage == 4 && whelp.Health == 3 && whelp.Card.IsRace(Race.DRAGON),
            "Starlight Whelp is a 4/3 Dragon");
        Check(p.HandZone.Count == 1, "Battlecry adds one card from the starting hand, got " + p.HandZone.Count);
        Check(opening.Any(c => c.Id == p.HandZone.Single().Card.Id),
            "the added card is one of the starting-hand cards: " + p.HandZone.Single().Card.Id);
        Check(p.HandZone.Single().Card.Cost >= 0 && opening.Count(c => c.Id == p.HandZone.Single().Card.Id) >= 1,
            "the returned starting-hand card keeps its printed identity");
    }

    private static void CelestialProjectionist()
    {
        var g = NewGame(); var p = g.Player1;
        var yeti = Summon(p, Yeti);
        var card = Add(p, "TTN_742");
        PlayEntity(g, p, card, yeti);
        Check(((Minion)card).AttackDamage == 3 && ((Minion)card).Health == 2, "Celestial Projectionist is a 3/2");
        Check(p.BoardZone.Count == 2 && p.BoardZone.Contains(yeti), "the Projectionist and the chosen Yeti stay in play");
        Check(p.HandZone.Count == 1, "one Temporary copy is added to hand, got " + p.HandZone.Count);
        var copy = p.HandZone.Single();
        Check(copy.Card.Id == Yeti && copy.Card.ATK == 4 && copy.Card.Health == 5, "the copy is a 4/5 Chillwind Yeti");
        Check(copy[TemporaryRules.Temporary] == 1, "the copy is marked Temporary");
        Core2026Proof.End(g);
        Check(p.HandZone.Count == 0, "the Temporary copy is discarded at end of turn, hand=" + p.HandZone.Count);
        Check(p.BoardZone.Count == 2, "the real minions are unaffected by the Temporary discard");
    }

    // ---------------------------------------------------------------- YOGG-SARON MINI-SET

    private static void EncroachingInsanity()
    {
        var g = NewGame(p1: CardClass.WARLOCK); var p = g.Player1;
        Play(g, p, "YOG_301");
        Check(p.Hero.Fatigue == 2 && p.Opponent.Hero.Fatigue == 2,
            "both heroes advanced Fatigue twice, got " + p.Hero.Fatigue + "/" + p.Opponent.Hero.Fatigue);
        Check(p.Hero.Damage == 3 && p.Opponent.Hero.Damage == 3,
            "both heroes took 1 + 2 = 3 Fatigue damage, got " + p.Hero.Damage + "/" + p.Opponent.Hero.Damage);
        Play(g, p, "YOG_301");
        Check(p.Hero.Fatigue == 4 && p.Opponent.Hero.Fatigue == 4, "a second cast advances both Fatigue counters to 4");
        Check(p.Hero.Damage == 10 && p.Opponent.Hero.Damage == 10,
            "the second cast adds 3 + 4 = 7 Fatigue damage to each hero (10 total), got " + p.Hero.Damage + "/" + p.Opponent.Hero.Damage);
    }

    private static void RunesOfDarkness()
    {
        // 3 Corpses: Discover a weapon, add it to hand, spend 3 Corpses and give it +1 Attack/+1 Durability.
        var g = NewGame(p1: CardClass.DEATHKNIGHT); var p = g.Player1;
        ClearHand(p);
        CorpseRules.Gain(p, 3);
        Check(CorpseRules.Available(p) == 3, "fixture: 3 Corpses available, got " + CorpseRules.Available(p));
        var card = Add(p, "YOG_511");
        PlayEntity(g, p, card);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "YOG_511 opens a three-offer Discover");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.WEAPON && c.Collectible), "all offers are collectible weapons");
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "three distinct weapon offers");
        int chosenId = p.Choice.Choices[1];
        string chosenCardId = g.IdEntityDic[chosenId].Card.Id;
        PlayerDecisionProof.Answer(g, chosenId);
        Check(p.Choice == null, "Runes of Darkness Discover resolved");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == chosenCardId && p.HandZone.Single().Card.Type == CardType.WEAPON,
            "the chosen weapon is added to hand");
        var weapon = (Weapon)p.HandZone.Single();
        Check(HasEnchant(weapon, "YOG_511e"), "spending 3 Corpses attaches the official YOG_511e Dark Design actor");
        Check(weapon.AttackDamage == weapon.Card.ATK + 1, "weapon gained +1 Attack, got " + weapon.AttackDamage + " base " + weapon.Card.ATK);
        Check(weapon.Durability == weapon.Card.Health + 1, "weapon gained +1 Durability, got " + weapon.Durability + " base " + weapon.Card.Health);
        Check(CorpseRules.Available(p) == 0, "3 Corpses were spent, remaining=" + CorpseRules.Available(p));
        Check(card.Zone == p.GraveyardZone, "Runes of Darkness is a spell and leaves play after resolving");

        // 0 Corpses: still Discover and add the weapon, but no Corpses spent and no Dark Design buff.
        var g2 = NewGame(p1: CardClass.DEATHKNIGHT); var p2 = g2.Player1;
        ClearHand(p2);
        var card2 = Add(p2, "YOG_511");
        PlayEntity(g2, p2, card2);
        Check(p2.Choice != null && p2.Choice.Choices.Count == 3, "YOG_511 opens a Discover even with no Corpses");
        int chosen2 = p2.Choice.Choices[0];
        PlayerDecisionProof.Answer(g2, chosen2);
        var weapon2 = (Weapon)p2.HandZone.Single();
        Check(weapon2.Card.Type == CardType.WEAPON && !HasEnchant(weapon2, "YOG_511e"),
            "with no Corpses the weapon gets no Dark Design buff");
        Check(weapon2.AttackDamage == weapon2.Card.ATK && weapon2.Durability == weapon2.Card.Health,
            "without Corpses the weapon keeps its printed stats");
        Check(CorpseRules.Available(p2) == 0, "no Corpses were spent");
    }
}
