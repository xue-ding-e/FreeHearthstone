using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

/// <summary>
/// LEGACY / CORE_HIDDEN legacy batch. Every script registered by WildLegacyBatch is exercised here on a real game:
///   Demon Hunter:  BT_036, BT_142, BT_323, BT_740, BT_235, BT_352, BT_495, BT_512, CS3_017 (+ LEG twin), CS3_019
///   Priest:        EX1_194, EX1_195, EX1_196, CS3_013 (+ LEG twin), CS3_027, CS3_028 (+ LEG twin), CS3_014 (Overheal)
///   Hunter:        CS3_015 (+ LEG twin)           Warrior: CS3_008, CS3_009        Druid: CS3_012
///   Warlock:       CS3_021, CS3_003               Rogue: CS3_005
///   Paladin:       CS3_029, CS3_016 Reckoning, TTN_908 (+ LEG twin) Crusader Aura
///   Neutral:       WON_113 + WON_113a/b, WON_145, TOY_101, TOY_102, TOY_103, TOY_100
///   Dragons:       CS3_031..CS3_036 (+ LEG twins), CS3_001 Aegwynn (+ LEG twin), CORE_VAN_EX1_572 Ysera
///   Death Knight:        RLK_079, RLK_082, RLK_085, RLK_101, RLK_115, RLK_125, RLK_224, RLK_226, RLK_710, RLK_715,
///                  RLK_744, RLK_753 (each with its LEG twin)
/// </summary>
internal static class LegacyBatchProof
{
    private const string Yeti = "CS2_182";
    private const string Croc = "CS2_120";
    private const string Wisp = "CS2_231";
    private const string Kobold = "CS2_142";
    private const string Fireball = "CS2_029";
    private const string Frostbolt = "CS2_024";
    private const string FrostNova = "CS2_026";
    private const string ArcaneIntellect = "CS2_023";
    private const string HolyNova = "CS1_112";
    private const string EarthenRing = "CS2_117";
    private const string Recruit = "CS2_101t";
    private const string Whelp = "EX1_116t";
    private const string Axe = "CS2_106";
    private const string HeroicStrike = "CS2_105";
    private const string Dream1 = "DREAM_01", Dream2 = "DREAM_02", Dream5 = "DREAM_05";

    internal static void Run()
    {
        RunCase(RegistrationAndAdmission, "registration and admission");
        RunCase(DemonHunterWeaponsAndTokens, "BT_036 / BT_235 / BT_142 / BT_512 / BT_352 / BT_740");
        RunCase(GlaiveboundAdept, "BT_495 conditional target");
        RunCase(GanargAndKorvas, "CS3_017 Outcast and CS3_019");
        RunCase(PriestBuffs, "EX1_194 / EX1_195 / EX1_196");
        RunCase(ShadowedSpiritAndFocusedWill, "CS3_013 and CS3_027");
        RunCase(DiscoverFromDeck, "BT_323 / CS3_015 / CS3_028");
        RunCase(WarCacheAndNextCosts, "CS3_009 / CS3_008 / CS3_012");
        RunCase(CrimsonClergyOverheal, "CS3_014 Overheal");
        RunCase(RepulsiveGargantuan, "RLK_115 healing lock");
        RunCase(JailerAndVanessa, "CS3_003 and CS3_005");
        RunCase(PursuitAndReckoning, "CS3_029 and CS3_016");
        RunCase(CrusaderAura, "TTN_908 timed attack aura");
        RunCase(ChampionsOfAzeroth, "WON_113 + WON_113a/b");
        RunCase(AvatarOfHearthstone, "WON_145 Standard pack");
        RunCase(RumbleCards, "TOY_101 / TOY_102 / TOY_103 / TOY_100 / CS3_021");
        RunCase(AlexstraszaAndYseraDreamer, "CS3_031 and CS3_033");
        RunCase(OnyxiaMalygosDeathwing, "CS3_032 / CS3_034 / CS3_036");
        RunCase(Aegwynn, "CS3_001 Spell Damage and passing Deathrattle");
        RunCase(ClassicYsera, "CORE_VAN_EX1_572 two Dream cards");
        RunCase(CadaverAndObliterate, "RLK_079 and RLK_125");
        RunCase(Saurfang, "RLK_082 health cost");
        RunCase(Marrowgar, "RLK_085 corpses and overflow");
        RunCase(DefrostAndGeist, "RLK_101 and RLK_753");
        RunCase(RuneforgingAndStitchedGiant, "RLK_715 and RLK_744");
        RunCase(RimefangSword, "RLK_710 random spell discount");
        RunCase(FrigidaraAndYmirjar, "RLK_224 and RLK_226");
        Console.WriteLine("PASS legacy-batch: all 75 LEGACY/CORE_HIDDEN printings (52 scripts, 23 LEG_* twins, WON_145 included); "
            + "registration/admission, tokens/buffs, Outcast, Discover-from-deck, timed costs, Overheal, healing lock, "
            + "Combo/Jailer payload, Secret, timed attack aura, champions, Standard pack, three-target pick, cleave, "
            + "immunity-while-attacking, single/two-target spell damage, Deathrattle, Aegwynn inheritance, Dream cards, "
            + "Whelps, spell draw, discard, health payment, corpses/overflow, weapon tutors, random spell discounts; "
            + "BG31_BOB and GIFT_01 have independent behavior proofs");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("legacy-batch/" + name + ": " + error.Message, error); }
    }

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "LegacyBatch: " + message);

    // ------------------------------------------------------------------ harness

    private static Game NewGame(CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.MAGE, bool corpses = false,
        int seed = 37, string[] p1Board = null, string[] p2Board = null, string[] p1Hand = null, string[] p2Hand = null,
        string[] p1Deck = null, string[] p2Deck = null)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1,
            Player2HeroClass = p2,
            Player1Deck = (p1Deck ?? Enumerable.Repeat(Yeti, 20).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = (p2Deck ?? Enumerable.Repeat(Croc, 20).ToArray()).Select(Cards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, RandomSeed = seed,
            EnableCorpses = corpses,
            Player1StartingHand = p1Hand, Player2StartingHand = p2Hand,
            Player1StartingBoard = p1Board, Player2StartingBoard = p2Board
        };
        var game = new Game(config);
        game.StartGame();
        // StageStartingHand runs before the normal opening deal, so the dealt opening hand is additional. For
        // deterministic hand contents, replace each player's opening hand with exactly the requested cards.
        if (p1Hand != null)
        {
            ClearHand(game.Player1);
            foreach (string id in p1Hand) AddToHand(game.Player1, id);
        }
        if (p2Hand != null)
        {
            ClearHand(game.Player2);
            foreach (string id in p2Hand) AddToHand(game.Player2, id);
        }
        return game;
    }

    private static IPlayable Hand(Controller c, string id) => c.HandZone.First(x => x.Card.Id == id);
    private static int HandCount(Controller c, string id) => c.HandZone.Count(x => x.Card.Id == id);
    private static int BoardCount(Controller c, string id) => c.BoardZone.Count(x => x.Card.Id == id);
    private static Minion OnBoard(Controller c, string id) => c.BoardZone.First(x => x.Card.Id == id);
    private static bool HasEnchant(IPlayable entity, string enchantId) =>
        entity.AppliedEnchantments?.Any(e => e.Card.Id == enchantId) == true;

    private static IPlayable AddToHand(Controller c, string id) => Generic.DrawCard(c, Cards.FromId(id));

    private static void ClearHand(Controller c)
    {
        foreach (var card in c.HandZone.ToArray()) c.SetasideZone.Add(c.HandZone.Remove(card));
    }

    private static void SetDeck(Controller c, params string[] ids)
    {
        foreach (var card in c.DeckZone.ToArray()) c.DeckZone.Remove(card);
        for (int i = 0; i < ids.Length; i++)
            c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(ids[i])), i);
    }

    private static void GiveMana(Controller c, int mana = 10)
    {
        c.BaseMana = Math.Max(c.BaseMana, mana);
        c.UsedMana = 0;
        c.TemporaryMana = 0;
    }

    private static void Play(Game game, IPlayable card, ICharacter target = null)
    {
        GiveMana(card.Controller, 10);
        var task = card.Controller.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id && (target == null ? t.Target == null : t.Target?.Id == target.Id));
        Check(task != null, "legal play option: " + card.Card.Id + (target != null ? " -> " + target.Card.Id : ""));
        Check(game.Process(task), "play accepted: " + card.Card.Id);
        game.AuraUpdate();
    }

    private static void Attack(Game game, Minion attacker, ICharacter target, bool ready = true)
    {
        if (ready) attacker.IsExhausted = false;
        var task = attacker.Controller.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source?.Id == attacker.Id && t.Target?.Id == target.Id);
        Check(task != null, "legal attack option: " + attacker.Card.Id + " -> " + target.Card.Id);
        Check(game.Process(task), "attack accepted: " + attacker.Card.Id);
        game.AuraUpdate();
    }

    private static void HeroAttack(Game game, Controller c, ICharacter target)
    {
        c.Hero.IsExhausted = false; // the proof harness starts mid-loop; a fresh turn's hero is ready to attack
        // HeroAttackTask carries the target only (its Source is filled later from the active controller).
        var task = c.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK
            && t.Target?.Id == target.Id);
        Check(task != null, "legal hero attack option -> " + target.Card.Id + "; atk=" + c.Hero.AttackDamage + " exhausted=" + c.Hero.IsExhausted
            + " frozen=" + c.Hero.IsFrozen + " canAttack=" + c.Hero.CanAttack + " validTargets=" + string.Join(",", c.Hero.ValidAttackTargets.Select(x => x.Id))
            + " options=" + string.Join(",", c.Options().Select(x => x.PlayerTaskType + ":" + (x.Target?.Id ?? 0))));
        Check(game.Process(task), "hero attack accepted");
        game.AuraUpdate();
    }

    private static void EndTurn(Game game) =>
        Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn accepted for " + game.CurrentPlayer.Name);

    private static void Damage(Game game, IPlayable source, ICharacter target, int amount)
    {
        Generic.DamageCharFunc(source, target, amount, false);
        game.DeathProcessingAndAuraUpdate();
    }

    private static void Pick(Game game, Controller c, string cardId = null, int index = 0)
    {
        Check(c.Choice != null, "choice pending");
        int id = cardId == null ? c.Choice.Choices[index] : c.Choice.Choices.First(x => game.IdEntityDic[x].Card.Id == cardId);
        PlayerDecisionProof.Answer(game, id);
    }

    private static void PickEntity(Game game, Controller c, IEntity entity)
    {
        Check(c.Choice != null && c.Choice.Choices.Contains(entity.Id), "entity offered: " + entity.Card?.Id);
        PlayerDecisionProof.Answer(game, entity.Id);
    }

    // ------------------------------------------------------------------ registration and admission

    private static readonly string[] CollectibleLegacy =
    {
        "BT_036", "BT_142", "BT_323", "BT_740", "BT_235", "BT_352", "BT_495", "BT_512",
        "EX1_194", "EX1_195", "EX1_196", "CS3_009", "CS3_012", "CS3_021", "CS3_029", "CS3_008", "CS3_027",
        "CS3_005", "CS3_003", "CS3_019", "CS3_016", "CS3_028", "CS3_017", "CS3_015", "CS3_013", "CS3_001",
        "CS3_031", "CS3_032", "CS3_033", "CS3_034", "CS3_036", "TTN_908", "TOY_101", "TOY_102", "TOY_103", "TOY_100",
        "WON_113", "WON_145",
    };

    private static readonly string[] CollectibleLegacyTwins =
    {
        "LEG_CS3_001", "LEG_CS3_013", "LEG_CS3_015", "LEG_CS3_017", "LEG_CS3_028", "LEG_CS3_031", "LEG_CS3_032",
        "LEG_CS3_033", "LEG_CS3_034", "LEG_CS3_036", "LEG_TTN_908",
    };

    private static readonly string[] CollectibleCoreHidden =
    {
        "CS3_001", "CS3_013", "CS3_015", "CS3_017", "CS3_028", "CS3_031", "CS3_032", "CS3_033", "CS3_034", "CS3_036",
        "RLK_079", "RLK_082", "RLK_085", "RLK_101", "RLK_115", "RLK_710", "RLK_715", "RLK_744", "RLK_125", "RLK_753",
        "RLK_224", "RLK_226", "TTN_908", "CORE_VAN_EX1_572",
    };

    private static readonly string[] CollectibleDkTwins =
    {
        "LEG_RLK_079", "LEG_RLK_082", "LEG_RLK_085", "LEG_RLK_101", "LEG_RLK_115", "LEG_RLK_710", "LEG_RLK_715",
        "LEG_RLK_744", "LEG_RLK_125", "LEG_RLK_753", "LEG_RLK_224", "LEG_RLK_226",
    };

    private static void RegistrationAndAdmission()
    {
        // Every collectible printing in the batch is executable and therefore constructed-legal; the twin printings
        // share the same printed identity (name/cost/type/text) and the same Power implementation shape.
        foreach (string id in CollectibleLegacy.Concat(CollectibleCoreHidden).Concat(CollectibleDkTwins).Distinct())
        {
            Card card = Cards.FromId(id);
            // CS3_021 (cleave tag), RLK_115 (shared healing-lock rule) and CS3_014 (shared Overheal hook) are
            // implemented through engine tags/rules rather than a per-card Power; all other cards carry a script.
            bool ruleOnly = id is "CS3_021" or "RLK_115" or "LEG_RLK_115" or "CS3_014";
            Check(card != null && card.Implemented && (card.Power != null || ruleOnly), id + " is implemented");
            Check(WildCatalog.IsConstructed(id), id + " is constructed-admitted");
        }
        foreach (var pair in new[]
        {
            ("CS3_001", "LEG_CS3_001"), ("CS3_013", "LEG_CS3_013"), ("CS3_015", "LEG_CS3_015"), ("CS3_017", "LEG_CS3_017"),
            ("CS3_028", "LEG_CS3_028"), ("CS3_031", "LEG_CS3_031"), ("CS3_032", "LEG_CS3_032"), ("CS3_033", "LEG_CS3_033"),
            ("CS3_034", "LEG_CS3_034"), ("CS3_036", "LEG_CS3_036"), ("TTN_908", "LEG_TTN_908"),
            ("RLK_079", "LEG_RLK_079"), ("RLK_082", "LEG_RLK_082"), ("RLK_085", "LEG_RLK_085"), ("RLK_101", "LEG_RLK_101"),
            ("RLK_115", "LEG_RLK_115"), ("RLK_710", "LEG_RLK_710"), ("RLK_715", "LEG_RLK_715"), ("RLK_744", "LEG_RLK_744"),
            ("RLK_125", "LEG_RLK_125"), ("RLK_753", "LEG_RLK_753"), ("RLK_224", "LEG_RLK_224"), ("RLK_226", "LEG_RLK_226"),
        })
        {
            Card a = Cards.FromId(pair.Item1), b = Cards.FromId(pair.Item2);
            Check(a != null && b != null && a.Name == b.Name && a.Cost == b.Cost && a.Type == b.Type && a.Text == b.Text,
                pair.Item1 + "/" + pair.Item2 + " share printed data");
            Check(a.Power?.GetType() == b.Power?.GetType(), pair.Item1 + "/" + pair.Item2 + " share script shape");
        }

        // Tokens, enchantments and choice cards registered with the batch.
        foreach (string id in new[]
        {
            "BT_142e", "BT_512e", "BT_352t", "CS3_017e", "EX1_194e", "EX1_195e", "EX1_196e", "CS3_027e",
            "CS3_001e", "CS3_001e2", "CS3_008e", "CS3_012e", "CS3_029e", "CS3_029e2", "TTN_908e", "TTN_908e2",
            "RLK_085e", "RLK_085t", "RLK_710e", "RLK_715e", "RLK_753e", "RLK_226t", "TOY_102e", "WON_113a", "WON_113b",
        })
            Check(Cards.FromId(id)?.Implemented == true, "token/enchant registered: " + id);
        Check(Cards.FromId("WON_113a").Class == CardClass.NEUTRAL && !Cards.FromId("WON_113a").Collectible
            && Cards.FromId("WON_113b").Name == "For the Horde!", "WON_113 choice tokens are the EVENT choice cards");
        Check(Cards.FromId("RLK_085t").IsRace(Race.UNDEAD) && Cards.FromId("RLK_085t").Rush, "Risen Golem token");
        Check(Cards.FromId("RLK_226t")[GameTag.TAUNT] == 1 && Cards.FromId("RLK_226t").IsRace(Race.UNDEAD), "Risen Ymirjar token");

        Check(Cards.FromId("GIFT_01").Power?.PowerTask != null, "Harth has an executable hand replacement");
        Check(Cards.FromId("BG31_BOB") is { Implemented: true }, "BG31_BOB is implemented by the special-tail batch");
        // GIFT_08 Illidan's Gift is enabled by the lead special batch once all three offers are implemented:
        // SW_040 Fel Barrage, CORE_BT_035 Chaos Strike and BT_235 (supplied by this LEGACY batch).
        Check(Cards.FromId("GIFT_08") is { Implemented: true } && Cards.FromId("SW_040") is { Implemented: true },
            "GIFT_08 and its prerequisite SW_040 are enabled by the lead special batch");

        // Printed data spot checks against the pinned facts.
        Check(Cards.FromId("CS3_001").Name == "Aegwynn, the Guardian" && Cards.FromId("CS3_001").Cost == 5
            && Cards.FromId("CS3_001")[GameTag.SPELLPOWER] == 1 && Cards.FromId("CS3_001")[GameTag.DEATHRATTLE] == 1,
            "Aegwynn printed data (SPELLPOWER flag 1, text +2)");
        Check(Cards.FromId("TTN_908")[GameTag.QUEST_PROGRESS_TOTAL] == 3 && Cards.FromId("TTN_908")[(GameTag)3429] == 1,
            "Crusader Aura printed 3-turn aura data");
        Check(Cards.FromId("TOY_102").Power?.Aura != null && Cards.FromId("RLK_115").Implemented, "Footman aura / Gargantuan");
        Check(Cards.FromId("RLK_085").Cost == 8 && Cards.FromId("RLK_085").ATK == 9 && Cards.FromId("RLK_085").Health == 7
            && Cards.FromId("RLK_085t").Name == "Risen Golem" && Cards.FromId("RLK_085t").ATK == 1 && Cards.FromId("RLK_085t").Health == 1,
            "Marrowgar printed data: 8-mana 9/7 and 1/1 Risen Golem");
    }

    // ------------------------------------------------------------------ Demon Hunter

    private static void DemonHunterWeaponsAndTokens()
    {
        // BT_036 Coordinated Strike: three 1/1 Illidari with Rush.
        {
            var game = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Hand: new[] { "BT_036" });
            var p = game.Player1;
            Play(game, Hand(p, "BT_036"));
            Check(BoardCount(p, "BT_036t") == 3 && p.BoardZone.Count == 3, "BT_036 summons three Illidari");
            Check(p.BoardZone.All(m => m.Card.Id == "BT_036t" && m.AttackDamage == 1 && m.Health == 1 && m.IsRush),
                "BT_036 tokens are 1/1 with Rush");
            Check(p.HandZone.Count == 0, "BT_036 left hand; hand=" + p.HandZone.Count + " [" + string.Join(",", p.HandZone.Select(x => x.Card.Id)) + "]");
        }
        // BT_235 Chaos Nova: $4 to ALL minions; Spell Damage +1 from Kobold makes it 5.
        {
            var game = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Board: new[] { Kobold }, p2Board: new[] { Yeti },
                p1Hand: new[] { "BT_235" });
            var p = game.Player1;
            Play(game, Hand(p, "BT_235"));
            Check(p.BoardZone.Count == 0, "BT_235 kills the 2/2 Kobold (5 damage with Spell Damage)");
            Check(game.Player2.BoardZone.Count == 0, "BT_235 kills the 4/5 Yeti through Spell Damage +1");
        }
        {
            var game = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p2Board: new[] { Yeti }, p1Hand: new[] { "BT_235" });
            var p = game.Player1;
            var yeti = OnBoard(game.Player2, Yeti);
            Play(game, Hand(p, "BT_235"));
            Check(yeti.Health == 1 && yeti.Zone == game.Player2.BoardZone, "BT_235 deals 4 without Spell Damage");
        }
        // BT_142 Shadowhoof Slayer: hero +1 Attack this turn. BT_512 Inner Demon: +8 this turn.
        {
            var game = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Hand: new[] { "BT_142", "BT_512" });
            var p = game.Player1;
            Check(p.Hero.AttackDamage == 0, "hero starts at 0 Attack");
            Play(game, Hand(p, "BT_142"));
            Check(p.Hero.AttackDamage == 1, "BT_142 gives +1 Attack");
            Play(game, Hand(p, "BT_512"));
            Check(p.Hero.AttackDamage == 9, "BT_512 adds +8 Attack");
            EndTurn(game);
            Check(p.Hero.AttackDamage == 0, "both temporary hero buffs expire at end of turn");
        }
        // BT_352 Satyr Overseer: after hero attacks summon a 2/2 Satyr. BT_512 provides the Attack to attack with.
        {
            var game = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Hand: new[] { "BT_512", "BT_352" });
            var p = game.Player1;
            Play(game, Hand(p, "BT_512"));
            Play(game, Hand(p, "BT_352"));
            Check(BoardCount(p, "BT_352t") == 0, "no Satyr before the hero attacks");
            HeroAttack(game, p, game.Player2.Hero);
            Check(BoardCount(p, "BT_352t") == 1, "BT_352 summons a Satyr after the hero attacks");
            var satyr = OnBoard(p, "BT_352t");
            Check(satyr.AttackDamage == 2 && satyr.Health == 2, "Satyr is a 2/2");
            Check(game.Player2.Hero.Health == 30 - 8, "hero attacked for 8");
        }
        // BT_740 Soul Cleave: Lifesteal, $2 to two random enemy minions (distinct; Spell Damage +1 makes it 3).
        {
            var game = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Board: new[] { Kobold },
                p2Board: new[] { Yeti, Yeti }, p1Hand: new[] { "BT_740" });
            var p = game.Player1;
            Damage(game, p.Hero, p.Hero, 7);
            int enemyMinionsBefore = game.Player2.BoardZone.Count;
            Play(game, Hand(p, "BT_740"));
            Check(enemyMinionsBefore == 2 && game.Player2.BoardZone.Count == 2, "two enemy minions remain (4/5 -> 2/5 each)");
            Check(game.Player2.BoardZone.All(m => m.Health == 2), "Soul Cleave deals 3 to each of the two random enemy minions");
            Check(p.Hero.Damage == 1, "Lifesteal heals the caster for the 6 total damage dealt");
        }
        {
            // Only one enemy minion: it is hit once, not twice, and the hero heals for that hit.
            var game = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p2Board: new[] { Yeti }, p1Hand: new[] { "BT_740" });
            var p = game.Player1;
            Damage(game, p.Hero, p.Hero, 5);
            Play(game, Hand(p, "BT_740"));
            var yeti = OnBoard(game.Player2, Yeti);
            Check(yeti.Health == 3 && p.Hero.Damage == 3, "BT_740 hits a lone enemy minion once for 2 and heals 2");
        }
    }

    private static void GlaiveboundAdept()
    {
        // Before the hero attacks: no arrow, no target needed, Battlecry does nothing.
        {
            var game = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p2Board: new[] { Yeti }, p1Hand: new[] { "BT_495" });
            var p = game.Player1;
            var yeti = OnBoard(game.Player2, Yeti);
            var adept = Hand(p, "BT_495");
            GiveMana(p, 10);
            Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == adept.Id && t.Target == null),
                "BT_495 can be played without a target before the hero attacks");
            Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == adept.Id && t.Target != null),
                "BT_495 has no targeting arrow before the hero attacks");
            Play(game, adept);
            Check(yeti.Health == 5 && yeti.Damage == 0, "unalerted BT_495 deals no damage");
        }
        // After the hero attacks: a target is required and 4 damage is dealt to the chosen character.
        {
            var game = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p2Board: new[] { Yeti },
                p1Hand: new[] { "BT_512", "BT_495" });
            var p = game.Player1;
            Play(game, Hand(p, "BT_512"));
            HeroAttack(game, p, game.Player2.Hero);
            var yeti = OnBoard(game.Player2, Yeti);
            var adept = Hand(p, "BT_495");
            GiveMana(p, 10);
            Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == adept.Id && t.Target?.Id == yeti.Id),
                "BT_495 offers the enemy Yeti after the hero attacked");
            Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == adept.Id && t.Target == null),
                "BT_495 requires a target after the hero attacked");
            Play(game, adept, yeti);
            Check(yeti.Health == 1 && yeti.Damage == 4, "BT_495 deals 4 damage after the hero attacked");
        }
    }

    private static void GanargAndKorvas()
    {
        // CS3_017 Outcast: +3 Attack this turn only when played from the hand edge.
        {
            var game = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Hand: new[] { "CS3_017" });
            var p = game.Player1;
            Play(game, Hand(p, "CS3_017"));
            Check(p.Hero.AttackDamage == 3, "CS3_017 Outcast gives +3 Attack");
            EndTurn(game);
            Check(p.Hero.AttackDamage == 0, "CS3_017 Attack bonus is this turn only");
        }
        {
            var game = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Hand: new[] { "CS3_017" });
            var p = game.Player1;
            ClearHand(p);
            AddToHand(p, Yeti); AddToHand(p, "CS3_017"); AddToHand(p, Wisp);
            Check(p.HandZone.Count == 3 && p.HandZone[1].Card.Id == "CS3_017" && p.HandZone[1].ZonePosition == 1,
                "Gan'arg is in the middle of the hand");
            Play(game, p.HandZone[1]);
            Check(p.Hero.AttackDamage == 0, "CS3_017 in the middle of the hand does not trigger Outcast");
        }
        {
            // The LEGACY twin behaves the same.
            var game = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Hand: new[] { "LEG_CS3_017" });
            var p = game.Player1;
            Play(game, Hand(p, "LEG_CS3_017"));
            Check(p.Hero.AttackDamage == 3, "LEG_CS3_017 Outcast gives +3 Attack");
        }
        // CS3_019 Kor'vas Bloodthorn: Charge + Lifesteal; after playing an Outcast card, return this to hand.
        {
            var game = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Hand: new[] { "CS3_019" });
            var p = game.Player1;
            var korvas = (Minion)Hand(p, "CS3_019");
            Play(game, korvas);
            Check(korvas.Zone == p.BoardZone && korvas[GameTag.CHARGE] == 1 && korvas[GameTag.LIFESTEAL] == 1, "Kor'vas on board with Charge/Lifesteal");
            // Crimson Sigil Runner (BT_480) is an Outcast card; it is the only other card in hand so it sits on the edge.
            var runner = AddToHand(p, "BT_480");
            Check(runner.ZonePosition == 0 || runner.ZonePosition == p.HandZone.Count - 1, "Outcast card is at the hand edge");
            Play(game, runner);
            Check(BoardCount(p, "CS3_019") == 0 && HandCount(p, "CS3_019") == 1,
                "playing an Outcast card returns Kor'vas to hand");
            Check(HandCount(p, "BT_480") == 0 && p.HandZone.Any(x => x.Card.Id == "CS3_019"), "Kor'vas is the returned card");
        }
        {
            // Non-Outcast friendly card, and an enemy Outcast card, do not return Kor'vas.
            var game = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Hand: new[] { "CS3_019", Yeti }, p2Hand: new[] { "BT_480" });
            var p = game.Player1;
            var korvas = (Minion)Hand(p, "CS3_019");
            Play(game, korvas);
            Play(game, Hand(p, Yeti));
            Check(korvas.Zone == p.BoardZone, "playing a non-Outcast card keeps Kor'vas on board");
            EndTurn(game);
            GiveMana(game.Player2, 10);
            var enemyRunner = Hand(game.Player2, "BT_480");
            Play(game, enemyRunner);
            Check(korvas.Zone == p.BoardZone && BoardCount(p, "CS3_019") == 1, "an enemy Outcast card does not return Kor'vas");
        }
    }

    // ------------------------------------------------------------------ Priest

    private static void PriestBuffs()
    {
        var game = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Board: new[] { Yeti }, p2Board: new[] { Yeti },
            p1Hand: new[] { "EX1_194", "EX1_195", "EX1_196", "CS2_182" });
        var p = game.Player1;
        var ally = OnBoard(p, Yeti);
        var enemy = OnBoard(game.Player2, Yeti);
        // EX1_194 Power Infusion: +2/+6.
        Play(game, Hand(p, "EX1_194"), ally);
        Check(ally.AttackDamage == 6 && ally.Health == 11, "EX1_194 gives +2/+6");
        // EX1_195 Kul Tiran Chaplain: friendly minion +2 Health.
        Play(game, Hand(p, "EX1_195"), ally);
        Check(ally.Health == 13 && ally.AttackDamage == 6, "EX1_195 gives +2 Health only");
        // EX1_196 Scarlet Subjugator: enemy minion -2 Attack until your next turn.
        Play(game, Hand(p, "EX1_196"), enemy);
        Check(enemy.AttackDamage == 2, "EX1_196 gives -2 Attack");
        EndTurn(game);
        Check(game.CurrentPlayer == game.Player2 && enemy.AttackDamage == 2, "debuff persists through the opponent's turn");
        EndTurn(game);
        Check(game.CurrentPlayer == p && enemy.AttackDamage == 4, "debuff expires at the start of the caster's next turn");
        // Restrictions: Kul Tiran Chaplain cannot target enemies, Scarlet Subjugator cannot target allies.
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Card.Id == "EX1_195" && t.Target?.Id == enemy.Id),
            "EX1_195 requires a friendly target");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Card.Id == "EX1_196" && t.Target?.Id == ally.Id),
            "EX1_196 requires an enemy target");
    }

    private static void ShadowedSpiritAndFocusedWill()
    {
        // CS3_013 Shadowed Spirit: Deathrattle 3 to the enemy hero; the LEGACY twin too.
        {
            var game = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Hand: new[] { "CS3_013", "LEG_CS3_013" });
            var p = game.Player1;
            Play(game, Hand(p, "CS3_013"));
            Play(game, Hand(p, "LEG_CS3_013"));
            Check(game.Player2.Hero.Health == 30, "no Deathrattle damage while alive");
            Core2026Proof.Kill(game, OnBoard(p, "CS3_013"));
            Check(game.Player2.Hero.Health == 27, "CS3_013 Deathrattle deals 3 to the enemy hero");
            Core2026Proof.Kill(game, OnBoard(p, "LEG_CS3_013"));
            Check(game.Player2.Hero.Health == 24, "LEG_CS3_013 Deathrattle deals 3 to the enemy hero");
        }
        // CS3_027 Focused Will: Silence a minion, then give it +3 Health.
        {
            var game = NewGame(CardClass.PRIEST, CardClass.MAGE, p2Board: new[] { Yeti }, p1Hand: new[] { "CS3_027" });
            var p = game.Player1;
            var yeti = OnBoard(game.Player2, Yeti);
            Generic.AddEnchantmentBlock(game, Cards.FromId("EX1_194e"), p.Hero, yeti); // 4/5 -> 6/11
            Check(yeti.AttackDamage == 6, "target is buffed before Focused Will");
            Play(game, Hand(p, "CS3_027"), yeti);
            Check(yeti.AttackDamage == 4 && yeti.Health == 8,
                "Focused Will silences the +2/+6 then adds +3 Health to the base 4/5");
            Check(HasEnchant(yeti, "CS3_027e") && yeti[GameTag.SILENCED] == 1, "silenced target carries only the new +3 Health enchant");
        }
    }

    // ------------------------------------------------------------------ Discover / look at deck

    private static void DiscoverFromDeck()
    {
        // BT_323 Sightless Watcher: look at 3 random cards in the deck, put the chosen one on top.
        {
            var game = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, p1Hand: new[] { "BT_323" });
            var p = game.Player1;
            SetDeck(p, "CS2_120", "CS2_182", "CS2_231", "CS2_142", "CS2_029");
            int deckSize = p.DeckZone.Count;
            Play(game, Hand(p, "BT_323"));
            Check(p.Choice != null && p.Choice.Choices.Count == 3, "BT_323 offers three deck cards");
            var bound = p.Choice.Choices.Select(id => game.IdEntityDic[id][DiscoverRealRules.BoundEntity]).ToArray();
            Check(bound.Distinct().Count() == 3 && bound.All(id => game.IdEntityDic[id].Zone == p.DeckZone),
                "offers bind three distinct physical deck cards");
            int chosenReal = bound[1];
            Pick(game, p, index: 1);
            Check(p.Choice == null && !game.Resolution.HasSuspendedEffect, "BT_323 settles after the pick");
            Check(p.DeckZone.Count == deckSize, "BT_323 does not draw or destroy the other deck cards");
            Check(p.DeckZone.Last().Id == chosenReal, "the chosen physical card is now on top of the deck");
            Check(p.HandZone.Count == 0 && BoardCount(p, "BT_323") == 1, "BT_323 is a minion on board and drew nothing");
        }
        // CS3_015 Selective Breeder: Discover a copy of a Beast in your deck (only Beasts offered); LEGACY twin too.
        foreach (string breeder in new[] { "CS3_015", "LEG_CS3_015" })
        {
            var game = NewGame(CardClass.HUNTER, CardClass.MAGE, p1Hand: new[] { breeder });
            var p = game.Player1;
            SetDeck(p, Croc, Yeti, Fireball);
            Play(game, p.HandZone.First(x => x.Card.Id == breeder));
            Check(p.Choice != null && p.Choice.Choices.Count == 1
                && game.IdEntityDic[p.Choice.Choices[0]].Card.Id == Croc,
                breeder + " offers only the Beast in the deck");
            Pick(game, p);
            Check(HandCount(p, Croc) == 1, breeder + " copies the chosen Beast to hand");
            Check(BoardCount(p, breeder) == 1, breeder + " body is on board");
            Check(p.DeckZone.Count(x => x.Card.Id == Croc) == 1 && p.DeckZone.Count == 3,
                breeder + " leaves the original Beast in the deck");
        }
        {
            // No Beast in deck: no Discover, nothing generated, minion still played.
            var game = NewGame(CardClass.HUNTER, CardClass.MAGE, p1Hand: new[] { "CS3_015" });
            var p = game.Player1;
            SetDeck(p, Yeti, Fireball);
            Play(game, Hand(p, "CS3_015"));
            Check(p.Choice == null && HandCount(p, Yeti) == 0 && HandCount(p, Fireball) == 0,
                "CS3_015 with no Beast in deck offers nothing");
        }
        // CS3_028 Thrive in the Shadows: Discover a spell from your deck. Discovering a card from your deck draws the
        // chosen physical card (Master's Call precedent), so both this printing and its LEGACY twin draw it.
        foreach (string thrive in new[] { "CS3_028", "LEG_CS3_028" })
        {
            var game = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Hand: new[] { thrive });
            var p = game.Player1;
            SetDeck(p, Fireball, Yeti, ArcaneIntellect);
            Play(game, p.HandZone.First(x => x.Card.Id == thrive));
            Check(p.Choice != null && p.Choice.Choices.Count == 2
                && p.Choice.Choices.Select(id => game.IdEntityDic[id].Card.Id).OrderBy(x => x)
                    .SequenceEqual(new[] { ArcaneIntellect, Fireball }.OrderBy(x => x)),
                thrive + " offers exactly the two spells in the deck");
            Pick(game, p, Fireball);
            Check(HandCount(p, Fireball) == 1 && HandCount(p, ArcaneIntellect) == 0,
                thrive + " draws the chosen spell into hand");
            Check(p.DeckZone.Count == 2 && p.DeckZone.Count(x => x.Card.Id == Fireball) == 0
                && p.DeckZone.Count(x => x.Card.Id == ArcaneIntellect) == 1,
                thrive + " removes the chosen spell from the deck");
        }
        {
            var game = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Hand: new[] { "CS3_028" });
            var p = game.Player1;
            SetDeck(p, Yeti, Croc);
            Play(game, Hand(p, "CS3_028"));
            Check(p.Choice == null && p.HandZone.Count == 0 && p.DeckZone.Count == 2,
                "CS3_028 with no spell in deck offers nothing");
        }
    }

    // ------------------------------------------------------------------ War Cache / next costs

    private static void WarCacheAndNextCosts()
    {
        // CS3_009 War Cache: one random Warrior minion, spell and weapon.
        {
            var game = NewGame(CardClass.WARRIOR, CardClass.MAGE, p1Hand: new[] { "CS3_009" });
            var p = game.Player1;
            var cache = Hand(p, "CS3_009");
            Play(game, cache);
            var generated = p.HandZone.Where(x => x[GameTag.DISPLAYED_CREATOR] == cache.Id).ToArray();
            Check(generated.Length == 3, "CS3_009 adds three cards");
            Check(generated.Select(x => x.Card.Type).OrderBy(x => x).SequenceEqual(
                new[] { CardType.MINION, CardType.SPELL, CardType.WEAPON }.OrderBy(x => x)), "CS3_009 gives a minion, a spell and a weapon");
            Check(generated.All(x => CardClassRules.IsClassCard(x.Card, CardClass.WARRIOR)), "CS3_009 cards are Warrior cards");
            Check(p.HandZone.Count == 3, "CS3_009 hand contents");
        }
        // CS3_008 Bloodsail Deckhand: next weapon costs (1) less; non-weapons unaffected; only the first weapon.
        {
            var game = NewGame(CardClass.WARRIOR, CardClass.MAGE, p1Hand: new[] { "CS3_008", Axe, Axe, HeroicStrike });
            var p = game.Player1;
            var deckhand = Hand(p, "CS3_008");
            var axe1 = p.HandZone.First(x => x.Card.Id == Axe);
            var axe2 = p.HandZone.Last(x => x.Card.Id == Axe);
            var strike = Hand(p, HeroicStrike);
            Check(axe1.Card.Cost == 3 && strike.Card.Cost == 2, "printed costs before the Battlecry");
            Play(game, deckhand);
            Check(axe1.Cost == 2 && axe2.Cost == 2, "CS3_008 reduces both hand weapons by (1)");
            Check(strike.Cost == 2, "CS3_008 does not reduce a non-weapon");
            Play(game, axe1);
            Check(p.Hero.Weapon?.Card.Id == Axe, "first weapon equipped");
            Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "CS3_008e") != true, "the next-weapon aura is consumed");
            Check(axe2.Cost == 3, "the second weapon pays full Cost after the first was played");
        }
        // CS3_012 Nordrassil Druid: next spell this turn costs (3) less; expires at end of turn; consumed by a cast.
        {
            var game = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { "CS3_012", Fireball, Fireball, Yeti });
            var p = game.Player1;
            var spell1 = p.HandZone.First(x => x.Card.Id == Fireball);
            var spell2 = p.HandZone.Last(x => x.Card.Id == Fireball);
            var yeti = Hand(p, Yeti);
            Play(game, Hand(p, "CS3_012"));
            Check(spell1.Cost == 1 && spell2.Cost == 1, "CS3_012 reduces hand spells by (3)");
            Check(yeti.Cost == 4, "CS3_012 does not reduce minions");
            Play(game, spell1, game.Player2.Hero);
            Check(game.Player2.Hero.Health == 24, "discounted Fireball still deals 6");
            Check(spell2.Cost == 4, "the next-spell aura is consumed by the first spell");
            Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "CS3_012e") != true, "no CS3_012e left after the cast");
        }
        {
            var game = NewGame(CardClass.DRUID, CardClass.MAGE, p1Hand: new[] { "CS3_012", Fireball });
            var p = game.Player1;
            var spell = Hand(p, Fireball);
            Play(game, Hand(p, "CS3_012"));
            Check(spell.Cost == 1, "CS3_012 discount in hand");
            EndTurn(game);
            Check(spell.Cost == 4, "unused CS3_012 discount expires at end of turn");
        }
    }

    // ------------------------------------------------------------------ Overheal / healing lock

    private static void CrimsonClergyOverheal()
    {
        const string Clergy = "CS3_014";
        // Full-health Clergy overheals on Holy Nova's 2 Health to all friendly characters -> draws one card.
        {
            var game = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Board: new[] { Clergy, Yeti }, p1Hand: new[] { HolyNova });
            var p = game.Player1;
            GiveMana(p, 10);
            int drawnBefore = p.NumCardsDrawnThisTurn;
            Play(game, Hand(p, HolyNova));
            Check(p.NumCardsDrawnThisTurn == drawnBefore + 1, "full-health Crimson Clergy overheal draws one card");
            Check(HandCount(p, Yeti) == 1, "the drawn card came from the deck");
        }
        // Damaged Clergy healed exactly to full: no Overheal. Healed for more than missing: Overheal.
        {
            var game = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Board: new[] { Clergy }, p1Hand: new[] { HolyNova, HolyNova });
            var p = game.Player1;
            var clergy = OnBoard(p, Clergy);
            Damage(game, p.Hero, clergy, 2); // 1/3 with 2 damage missing
            Check(clergy.Health == 1 && clergy.Damage == 2, "Clergy is at 1 Health");
            int drawnBefore = p.NumCardsDrawnThisTurn;
            Play(game, Hand(p, HolyNova));
            Check(clergy.Health == 3 && clergy.Damage == 0, "Holy Nova heals 2, exactly to full");
            Check(p.NumCardsDrawnThisTurn == drawnBefore, "healing exactly to full is not Overheal");
            Damage(game, p.Hero, clergy, 1);
            int drawnBefore2 = p.NumCardsDrawnThisTurn;
            Play(game, Hand(p, HolyNova));
            Check(p.NumCardsDrawnThisTurn == drawnBefore2 + 1, "healing 2 into 1 missing Health is Overheal and draws");
        }
        // Silenced Clergy does not draw; dead Clergy does not draw.
        {
            var game = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Board: new[] { Clergy }, p1Hand: new[] { HolyNova, HolyNova });
            var p = game.Player1;
            var clergy = OnBoard(p, Clergy);
            clergy.Silence();
            int drawnBefore = p.NumCardsDrawnThisTurn;
            Play(game, Hand(p, HolyNova));
            Check(p.NumCardsDrawnThisTurn == drawnBefore, "a silenced Crimson Clergy does not trigger Overheal");
            Core2026Proof.Kill(game, clergy);
            int drawnBefore2 = p.NumCardsDrawnThisTurn;
            Play(game, Hand(p, HolyNova));
            Check(p.NumCardsDrawnThisTurn == drawnBefore2, "a dead Crimson Clergy does not trigger Overheal");
        }
    }

    private static void RepulsiveGargantuan()
    {
        // Enemy characters cannot be healed while an unsilenced Repulsive Gargantuan is on the board; the
        // Gargantuan controller's own characters can still be healed. Earthen Ring Farseer (neutral 3/3,
        // Battlecry: Restore 3 Health to a character) is the healing source.
        foreach (string gargantuan in new[] { "RLK_115", "LEG_RLK_115" })
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE,
                p1Hand: new[] { gargantuan, EarthenRing, EarthenRing, EarthenRing, EarthenRing, EarthenRing },
                p2Board: new[] { Yeti }, p2Hand: new[] { EarthenRing });
            var p = game.Player1;
            var enemy = game.Player2;
            Play(game, p.HandZone.First(x => x.Card.Id == gargantuan));
            Check(BoardCount(p, gargantuan) == 1, gargantuan + " on board");
            // Enemy hero damaged: our Earthen Ring Farseer cannot heal it.
            Damage(game, p.Hero, enemy.Hero, 8);
            Check(enemy.Hero.Damage == 8, "enemy hero damaged");
            Play(game, Hand(p, EarthenRing), enemy.Hero);
            Check(enemy.Hero.Damage == 8, gargantuan + " prevents healing the enemy hero");
            // Enemy minion damaged: our Earthen Ring Farseer cannot heal it either.
            var yeti = OnBoard(enemy, Yeti);
            Damage(game, p.Hero, yeti, 2);
            Play(game, Hand(p, EarthenRing), yeti);
            Check(yeti.Damage == 2, gargantuan + " prevents healing an enemy minion");
            // Our own hero can still be healed while we control the Gargantuan.
            Damage(game, p.Hero, p.Hero, 5);
            Play(game, Hand(p, EarthenRing), p.Hero);
            Check(p.Hero.Damage == 2, "the Gargantuan controller's own hero is still healable");
            // The enemy's own heal is blocked too: it is an enemy of the Gargantuan's controller.
            EndTurn(game);
            GiveMana(enemy, 10);
            Play(game, Hand(enemy, EarthenRing), enemy.Hero);
            Check(enemy.Hero.Damage == 8, "enemy's own heal is still blocked by our Gargantuan");
            // Silence the Gargantuan: healing resumes, but only on the Gargantuan controller's turn.
            EndTurn(game);
            OnBoard(p, gargantuan).Silence();
            Play(game, Hand(p, EarthenRing), enemy.Hero);
            Check(enemy.Hero.Damage == 5, "silencing the Gargantuan lifts the healing lock");
            Play(game, Hand(p, EarthenRing), yeti);
            Check(yeti.Damage == 0, "the silenced Gargantuan no longer blocks healing an enemy minion");
        }
    }

    // ------------------------------------------------------------------ Felsoul Jailer / Vanessa

    private static void JailerAndVanessa()
    {
        // CS3_003 Felsoul Jailer: opponent discards a minion; Deathrattle returns it to their hand.
        {
            var game = NewGame(CardClass.WARLOCK, CardClass.MAGE, p1Hand: new[] { "CS3_003" },
                p2Hand: new[] { Yeti, Fireball });
            var p = game.Player1;
            var enemy = game.Player2;
            Play(game, Hand(p, "CS3_003"));
            Check(HandCount(enemy, Yeti) == 0 && HandCount(enemy, Fireball) == 1,
                "Felsoul Jailer discards the opponent's minion only");
            Check(enemy.GraveyardZone.Any(x => x.Card.Id == Yeti), "the discarded minion is in the opponent's graveyard");
            var jailer = OnBoard(p, "CS3_003");
            Core2026Proof.Kill(game, jailer);
            Check(HandCount(enemy, Yeti) == 1 && HandCount(enemy, Fireball) == 1,
                "Felsoul Jailer Deathrattle returns the discarded minion to the opponent's hand");
            Check(enemy.HandZone.First(x => x.Card.Id == Yeti).Controller == enemy, "returned card belongs to the opponent");
        }
        {
            // Opponent has no minion in hand: no discard, and the Deathrattle returns nothing.
            var game = NewGame(CardClass.WARLOCK, CardClass.MAGE, p1Hand: new[] { "CS3_003" }, p2Hand: new[] { Fireball });
            var p = game.Player1;
            var enemy = game.Player2;
            Play(game, Hand(p, "CS3_003"));
            Check(HandCount(enemy, Fireball) == 1 && enemy.GraveyardZone.Count == 0, "no minion to discard: nothing happens");
            Core2026Proof.Kill(game, OnBoard(p, "CS3_003"));
            Check(enemy.HandZone.Count == 1 && HandCount(enemy, Fireball) == 1, "Deathrattle returns nothing when nothing was discarded");
        }
        // CS3_005 Vanessa VanCleef: Combo copies the last card the opponent played.
        {
            var game = NewGame(CardClass.ROGUE, CardClass.MAGE, p1Hand: new[] { "CS3_005" }, p2Hand: new[] { Croc });
            var p = game.Player1;
            var enemy = game.Player2;
            Play(game, Hand(p, "CS3_005"));
            Check(HandCount(p, Croc) == 0 && p.BoardZone.Count == 1, "Vanessa without Combo adds no copy");
        }
        {
            var game = NewGame(CardClass.ROGUE, CardClass.MAGE, p1Hand: new[] { "CS3_005", Wisp }, p2Hand: new[] { Croc });
            var p = game.Player1;
            var enemy = game.Player2;
            EndTurn(game);
            Play(game, Hand(enemy, Croc)); // opponent's last played card is River Crocolisk
            EndTurn(game);
            Check(game.CurrentPlayer == p, "player 1 turn again");
            // The turn-start draw added a card; reset the hand so Vanessa + Wisp are the only cards.
            ClearHand(p);
            var vanessa = AddToHand(p, "CS3_005");
            AddToHand(p, Wisp);
            Play(game, Hand(p, Wisp)); // any earlier card this turn activates Combo
            Check(p.HandZone.Count == 1 && p.HandZone[0].Id == vanessa.Id, "Vanessa is the only card left in hand");
            Play(game, Hand(p, "CS3_005"));
            var copied = p.HandZone.Where(x => x.Card.Id == Croc).ToArray();
            Check(copied.Length == 1, "Combo Vanessa adds a copy of the opponent's last played card");
            Check(copied[0].Zone == p.HandZone && copied[0].Controller == p, "the copy is in Vanessa's controller's hand");
        }
    }

    // ------------------------------------------------------------------ Paladin

    private static void PursuitAndReckoning()
    {
        // CS3_029 Pursuit of Justice: future Silver Hand Recruits you summon get +1 Attack; existing Recruits and
        // other minions are not touched; the effect is playerbound for the rest of the game.
        {
            var game = NewGame(CardClass.PALADIN, CardClass.MAGE, p1Board: new[] { Recruit }, p1Hand: new[] { "CS3_029" });
            var p = game.Player1;
            var oldRecruit = OnBoard(p, Recruit);
            Play(game, Hand(p, "CS3_029"));
            Check(oldRecruit.AttackDamage == 1, "a Recruit summoned before the spell is not retroactively buffed");
            var newRecruit = Core2026Proof.Summon(p, Recruit);
            Check(newRecruit.AttackDamage == 2 && newRecruit.Health == 1, "a Recruit summoned after the spell gets +1 Attack");
            var yeti = Core2026Proof.Summon(p, Yeti);
            Check(yeti.AttackDamage == 4 && yeti.Health == 5, "non-Recruit minions are unaffected");
            EndTurn(game);
            EndTurn(game);
            var lateRecruit = Core2026Proof.Summon(p, Recruit);
            Check(lateRecruit.AttackDamage == 2, "the playerbound effect persists across turns");
            // A second copy stacks.
            Play(game, AddToHand(p, "CS3_029"));
            var stacked = Core2026Proof.Summon(p, Recruit);
            Check(stacked.AttackDamage == 3, "a second Pursuit of Justice stacks +1 Attack");
        }
        // CS3_016 Reckoning: Secret destroys an enemy minion that deals 3 or more damage; 2 damage does not trigger.
        {
            var game = NewGame(CardClass.PALADIN, CardClass.MAGE, p2Board: new[] { Yeti }, p1Hand: new[] { "CS3_016" });
            var p = game.Player1;
            var enemy = game.Player2;
            Play(game, Hand(p, "CS3_016"));
            Check(p.SecretZone.Count == 1 && HandCount(p, "CS3_016") == 0, "Reckoning is armed as a Secret");
            EndTurn(game);
            var yeti = OnBoard(enemy, Yeti);
            Attack(game, yeti, p.Hero);
            Check(p.Hero.Health == 26, "enemy Yeti dealt 4 to our hero");
            Check(yeti.Zone == enemy.GraveyardZone && BoardCount(enemy, Yeti) == 0,
                "Reckoning destroyed the enemy minion that dealt 4; secret=" + p.SecretZone.Count + " yetiZone=" + yeti.Zone?.Type + " yetiHealth=" + yeti.Health + " revealed=" + yeti[GameTag.REVEALED] + " toBeDestroyed=" + yeti.ToBeDestroyed);
            Check(p.SecretZone.Count == 0, "the Secret was revealed and consumed");
        }
        {
            var game = NewGame(CardClass.PALADIN, CardClass.MAGE, p2Board: new[] { Croc }, p1Hand: new[] { "CS3_016" });
            var p = game.Player1;
            var enemy = game.Player2;
            Play(game, Hand(p, "CS3_016"));
            EndTurn(game);
            var croc = OnBoard(enemy, Croc);
            Attack(game, croc, p.Hero);
            Check(p.Hero.Health == 28, "enemy Croc dealt 2 to our hero");
            Check(croc.Zone == enemy.BoardZone && p.SecretZone.Count == 1, "dealing 2 damage does not trigger Reckoning");
        }
        {
            // Enemy hero damage and friendly minion damage do not trigger the enemy-minion Reckoning.
            var game = NewGame(CardClass.PALADIN, CardClass.MAGE, p1Board: new[] { Croc }, p2Board: new[] { Yeti },
                p1Hand: new[] { "CS3_016", "BT_512" });
            var p = game.Player1;
            var enemy = game.Player2;
            Play(game, Hand(p, "CS3_016"));
            Play(game, Hand(p, "BT_512"));
            HeroAttack(game, p, enemy.Hero);
            Check(p.SecretZone.Count == 1, "our own hero dealing 8 damage does not trigger Reckoning");
            EndTurn(game);
            var enemyYeti = OnBoard(enemy, Yeti);
            Attack(game, enemyYeti, OnBoard(p, Croc));
            Check(p.SecretZone.Count == 0 && BoardCount(enemy, Yeti) == 0 && BoardCount(p, Croc) == 0,
                "enemy minion damaging our 2/3 for 4 triggers Reckoning: both the attacker and Croc die");
        }
    }

    private static void CrusaderAura()
    {
        foreach (string auraId in new[] { "TTN_908", "LEG_TTN_908" })
        {
            var game = NewGame(CardClass.PALADIN, CardClass.MAGE, p1Board: new[] { Croc }, p2Board: new[] { Yeti },
                p1Hand: new[] { auraId });
            var p = game.Player1;
            var enemy = game.Player2;
            var aura = (Spell)Hand(p, auraId);
            Play(game, aura);
            // Active Aura spells are tracked in SecretZone.Auras (not in SecretZone.Count).
            Check(p.SecretZone.Auras.Count == 1 && AuraSpellRules.IsActive(aura),
                auraId + " is installed as an active Aura spell");
            var croc = OnBoard(p, Croc);
            Attack(game, croc, enemy.Hero);
            Check(croc.AttackDamage == 4 && croc.Health == 4, auraId + " gives the attacker +2/+1 before combat damage");
            Check(enemy.Hero.Health == 26, auraId + " the +2 Attack is included in the attack (2+2 damage)");
            // Enemy minion attacks: no buff to it.
            var enemyYeti = OnBoard(enemy, Yeti);
            EndTurn(game);
            Attack(game, enemyYeti, p.Hero);
            Check(enemyYeti.AttackDamage == 4 && enemyYeti.Health == 5, auraId + " does not buff enemy attackers");
            // Lasts 3 owner turns: after three owner turn ends the aura expires.
            EndTurn(game); // enemy turn 1 ends
            Check(AuraSpellRules.IsActive(aura) && AuraSpellRules.Remaining(aura) == 2, auraId + " after owner turn 1: 2 left");
            EndTurn(game); // owner turn 2 ends
            EndTurn(game); // enemy turn 2 ends
            Check(AuraSpellRules.Remaining(aura) == 1, auraId + " after owner turn 2: 1 left");
            EndTurn(game); // owner turn 3 ends
            Check(p.SecretZone.Auras.Count == 0 && !AuraSpellRules.IsActive(aura), auraId + " expired after its third owner turn");
            EndTurn(game); // opponent's turn ends; back to the owner for a fresh attack
            var second = Core2026Proof.Summon(p, Croc);
            Attack(game, second, enemy.Hero);
            Check(second.AttackDamage == 2, auraId + " no longer buffs after expiry");
        }
    }

    // ------------------------------------------------------------------ WON_113 / WON_145

    private static readonly string[] Alliance = { "LOE_077", "EX1_559", "EX1_350", "EX1_383", "AT_072" };
    private static readonly string[] Horde = { "BAR_080", "EX1_110", "EX1_016", "RLK_593", "EX1_414" };

    private static void ChampionsOfAzeroth()
    {
        // Choose Alliance: two implemented Alliance Champions, each (2) cheaper.
        {
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { "WON_113" });
            var p = game.Player1;
            var spell = Hand(p, "WON_113");
            Play(game, spell);
            Check(p.Choice != null && p.Choice.Choices.Count == 2, "WON_113 offers the two choice cards");
            Check(p.Choice.Choices.Select(id => game.IdEntityDic[id].Card.Id).OrderBy(x => x)
                .SequenceEqual(new[] { "WON_113a", "WON_113b" }), "offers are For the Alliance! and For the Horde!");
            Pick(game, p, "WON_113a");
            var gifts = p.HandZone.Where(x => x[GameTag.DISPLAYED_CREATOR] == spell.Id).ToArray();
            Check(gifts.Length == 2, "Alliance choice grants two champions");
            Check(gifts.All(x => Alliance.Contains(x.Card.Id) && Cards.FromId(x.Card.Id).Implemented),
                "Alliance champions come from the official implemented pool: " + string.Join(",", gifts.Select(x => x.Card.Id)));
            Check(gifts.All(x => x.Cost == Cards.FromId(x.Card.Id).Cost - 2), "each champion costs (2) less");
        }
        // Choose Horde: only implemented Horde champions are generated.
        {
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { "WON_113" });
            var p = game.Player1;
            var spell = Hand(p, "WON_113");
            Play(game, spell);
            Pick(game, p, "WON_113b");
            var gifts = p.HandZone.Where(x => x[GameTag.DISPLAYED_CREATOR] == spell.Id).ToArray();
            Check(gifts.Length == 2, "Horde choice grants two champions");
            Check(gifts.All(x => Horde.Contains(x.Card.Id) && x.Card.Implemented), "Horde pool filters to implemented champions: "
                + string.Join(",", gifts.Select(x => x.Card.Id)));
            Check(gifts.All(x => x.Cost == Cards.FromId(x.Card.Id).Cost - 2), "each Horde champion costs (2) less");
        }
        // The EVENT choice card itself can be played directly and grants from its own branch.
        {
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { "WON_113b" });
            var p = game.Player1;
            var token = Hand(p, "WON_113b");
            Play(game, token);
            var gifts = p.HandZone.Where(x => x[GameTag.DISPLAYED_CREATOR] == token.Id).ToArray();
            Check(gifts.Length == 2 && gifts.All(x => Horde.Contains(x.Card.Id) && x.Card.Implemented),
                "WON_113b played directly grants two implemented Horde champions");
        }
    }

    private static void AvatarOfHearthstone()
    {
        var game = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { "WON_145" });
        KnownMetaProofFixture.UseBlackEmpire(game);
        var p = game.Player1;
        var avatar = Hand(p, "WON_145");
        Check(Cards.FromId("WON_145").Implemented && WildCatalog.IsConstructed("WON_145"), "WON_145 implemented/admitted");
        Play(game, avatar);
        var packCards = game.IdEntityDic.Values.Where(e => e[GameTag.DISPLAYED_CREATOR] == avatar.Id).ToArray();
        Check(packCards.Length >= 5, "WON_145 opened a Standard pack of five cards (" + packCards.Length + ")");
        Check(p.Choice == null && !game.Resolution.HasSuspendedEffect, "the pack's cards were auto-played and settled");
        Check(BoardCount(p, "WON_145") == 1, "Avatar itself entered the board");
    }

    // ------------------------------------------------------------------ Rumble classics / cleave

    private static void RumbleCards()
    {
        // TOY_101 Night Elf Huntress: 3 damage to three different enemies, targets picked one by one.
        {
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p2Board: new[] { Yeti, Croc, Wisp },
                p1Hand: new[] { "TOY_101" });
            var p = game.Player1;
            var enemy = game.Player2;
            var hunter = Hand(p, "TOY_101");
            var yeti = OnBoard(enemy, Yeti);
            Play(game, hunter, yeti); // first target: Yeti
            Check(yeti.Damage == 3 && enemy.Hero.Health == 30, "first picked target takes 3");
            Check(p.Choice != null, "Huntress asks for the second target");
            var offeredSecond = p.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
            Check(!offeredSecond.Any(x => x.Id == yeti.Id) && offeredSecond.Length == 3 && offeredSecond.Any(x => x.Id == enemy.Hero.Id), "the first target is excluded; the other two minions and the enemy hero are offered");
            PickEntity(game, p, enemy.Hero); // second: enemy hero
            Check(enemy.Hero.Health == 27, "second picked target (enemy hero) takes 3");
            Check(p.Choice != null, "Huntress asks for the third target");
            var offeredThird = p.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
            Check(!offeredThird.Any(x => x.Id == yeti.Id) && !offeredThird.Any(x => x.Id == enemy.Hero.Id),
                "already-hit targets are excluded from the third pick");
            var croc = OnBoard(enemy, Croc);
            PickEntity(game, p, croc);
            Check(croc.Damage == 3 && croc.Zone == enemy.GraveyardZone, "third picked target takes 3 and dies");
            Check(p.Choice == null && !game.Resolution.HasSuspendedEffect, "Huntress settles after three picks");
            Check(yeti.Health == 2 && enemy.Hero.Health == 27, "each target was hit exactly once");
        }
        {
            // Only one enemy minion plus the enemy hero: the Croc dies to the first hit, the hero is the only second
            // target, and with no third enemy the recipe finishes cleanly.
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p2Board: new[] { Croc }, p1Hand: new[] { "TOY_101" });
            var p = game.Player1;
            var enemy = game.Player2;
            var croc = OnBoard(enemy, Croc);
            Play(game, Hand(p, "TOY_101"), croc);
            Check(croc.Zone == enemy.GraveyardZone, "the only enemy minion dies to the first hit");
            Check(p.Choice != null && p.Choice.Choices.Count == 1 && p.Choice.Choices[0] == enemy.Hero.Id,
                "only the enemy hero remains for the second pick");
            PickEntity(game, p, enemy.Hero);
            Check(enemy.Hero.Health == 27, "the second hit goes to the enemy hero");
            Check(p.Choice == null && !game.Resolution.HasSuspendedEffect, "no third enemy remains; Huntress finishes cleanly");
        }
        // TOY_102 Footman: Taunt; adjacent minions are Immune while attacking, others are not.
        {
            var game = NewGame(CardClass.MAGE, CardClass.MAGE,
                p1Board: new[] { Yeti, "TOY_102", Croc, Kobold }, p2Board: new[] { Yeti });
            var p = game.Player1;
            var enemy = game.Player2;
            var footman = OnBoard(p, "TOY_102");
            Check(footman[GameTag.TAUNT] == 1 && footman.AttackDamage == 2 && footman.Health == 5, "Footman is a 2/5 Taunt");
            var ally = OnBoard(p, Yeti);
            var enemyYeti = OnBoard(enemy, Yeti);
            Attack(game, ally, enemyYeti);
            Check(ally.Health == 5 && ally.Damage == 0, "the left adjacent Yeti is Immune while attacking (no retaliation damage)");
            Check(enemyYeti.Health == 1, "the adjacent Yeti still dealt its 4 attack damage");
            var kobold = OnBoard(p, Kobold);
            Attack(game, kobold, enemyYeti);
            Check(kobold.Zone == p.GraveyardZone, "the non-adjacent Kobold is not Immune and dies to the 4-Attack Yeti");
            Check(enemyYeti.Zone == enemy.GraveyardZone, "the enemy Yeti died from the 2 damage");
            // Once Footman leaves, the immunity ends for the neighbours.
            Core2026Proof.Kill(game, footman);
            var croc = OnBoard(p, Croc);
            var freshEnemy = Core2026Proof.Summon(enemy, Yeti);
            Attack(game, croc, freshEnemy);
            Check(croc.Zone == p.GraveyardZone, "Croc loses adjacency immunity after Footman dies and dies to the 4-Attack Yeti");
        }
        // TOY_103 Warsong Grunt: Rush; after attacking and killing a minion it may attack again; a non-lethal hit does not refresh.
        {
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p2Board: new[] { Wisp, Wisp }, p1Hand: new[] { "TOY_103" });
            var p = game.Player1;
            var enemy = game.Player2;
            var grunt = (Minion)Hand(p, "TOY_103");
            Play(game, grunt);
            Check(grunt.IsRush && grunt.AttackDamage == 3 && grunt.Health == 6, "Warsong Grunt is a 3/6 Rush minion");
            var first = enemy.BoardZone[0];
            Attack(game, grunt, first);
            Check(first.Zone == enemy.GraveyardZone, "first Wisp killed");
            Check(!grunt.IsExhausted, "killing a minion refreshes the Grunt so it may attack again");
            Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == grunt.Id),
                "a second attack is selectable");
            Attack(game, grunt, enemy.BoardZone[0], ready: false);
            Check(enemy.BoardZone.Count == 0 && grunt.Health == 4, "the Grunt attacked again and killed the second Wisp (taking 1 twice)");
        }
        {
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p2Board: new[] { Yeti }, p1Hand: new[] { "TOY_103" });
            var p = game.Player1;
            var enemy = game.Player2;
            var grunt = (Minion)Hand(p, "TOY_103");
            Play(game, grunt);
            var yeti = OnBoard(enemy, Yeti);
            Attack(game, grunt, yeti);
            Check(yeti.Zone == enemy.BoardZone && yeti.Health == 2, "Yeti survives with 2 Health");
            Check(grunt.IsExhausted && !p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == grunt.Id),
                "a non-lethal attack does not allow another attack");
        }
        // TOY_100 Gnomelia: Rush, cleave, Deathrattle 2 to all enemies.
        {
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p2Board: new[] { Yeti, Wisp, Yeti },
                p1Hand: new[] { "TOY_100" });
            var p = game.Player1;
            var enemy = game.Player2;
            var gnomelia = (Minion)Hand(p, "TOY_100");
            Play(game, gnomelia);
            Check(gnomelia.IsRush && gnomelia.AttackDamage == 4 && gnomelia.Health == 2, "Gnomelia is a 4/2 Rush minion");
            Attack(game, gnomelia, OnBoard(enemy, Wisp));
            Check(BoardCount(enemy, Wisp) == 0, "Gnomelia killed the middle Wisp");
            Check(enemy.BoardZone.Where(m => m.Card.Id == Yeti).All(m => m.Health == 1), "cleave dealt 4 to both neighbours (4/5 -> 1 Health)");
            Check(gnomelia.Health == 1, "Gnomelia took 1 from the Wisp");
            Core2026Proof.Kill(game, gnomelia);
            Check(enemy.Hero.Health == 28, "Gnomelia Deathrattle deals 2 to the enemy hero");
            Check(enemy.BoardZone.Count == 0, "Gnomelia Deathrattle kills both damaged Yetis");
        }
        // CS3_021 Enslaved Fel Lord: 7-mana 4/10 Taunt with cleave ("Also damages the minions next to whomever this attacks").
        {
            var game = NewGame(CardClass.WARLOCK, CardClass.MAGE, p2Board: new[] { Wisp, Wisp, Wisp },
                p1Hand: new[] { "CS3_021" });
            var p = game.Player1;
            var enemy = game.Player2;
            var lord = (Minion)Hand(p, "CS3_021");
            Play(game, lord);
            Check(lord[GameTag.TAUNT] == 1 && lord.AttackDamage == 4 && lord.Health == 10, "Enslaved Fel Lord is a 4/10 Taunt");
            Attack(game, lord, enemy.BoardZone[1]); // the middle Wisp, with a Wisp on each side
            Check(enemy.BoardZone.Count == 0, "Fel Lord's 4 attack and cleave kill the middle Wisp and both neighbours");
            Check(lord.Zone == p.BoardZone && lord.Health == 9, "Fel Lord survives the Wisp's 1 damage");
        }
        {
            // Cleave is 4 damage, not lethal to a 4/5 Yeti; the middle Wisp still dies.
            var game = NewGame(CardClass.WARLOCK, CardClass.MAGE, p2Board: new[] { Yeti, Wisp, Yeti },
                p1Hand: new[] { "CS3_021" });
            var p = game.Player1;
            var enemy = game.Player2;
            var lord = (Minion)Hand(p, "CS3_021");
            Play(game, lord);
            Attack(game, lord, OnBoard(enemy, Wisp));
            Check(BoardCount(enemy, Wisp) == 0 && enemy.BoardZone.Count == 2
                && enemy.BoardZone.All(m => m.Card.Id == Yeti && m.Health == 1 && m.Damage == 4),
                "cleave deals exactly 4 to both neighbouring Yetis (4/5 -> 1 Health)");
            Check(lord.Zone == p.BoardZone && lord.Health == 9, "Fel Lord took 1 from the Wisp");
        }
    }

    // ------------------------------------------------------------------ Dragons

    private static void AlexstraszaAndYseraDreamer()
    {
        // CS3_031 Alexstrasza the Life-Binder: friendly -> restore 8; enemy -> deal 8.
        {
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p1Board: new[] { Yeti }, p1Hand: new[] { "CS3_031", "LEG_CS3_031" });
            var p = game.Player1;
            var enemy = game.Player2;
            var ally = OnBoard(p, Yeti);
            Damage(game, p.Hero, ally, 3);
            Damage(game, p.Hero, p.Hero, 10);
            Check(ally.Health == 2 && p.Hero.Damage == 10, "targets damaged before Alexstrasza");
            Play(game, Hand(p, "CS3_031"), ally);
            Check(ally.Health == 5 && ally.Damage == 0, "friendly target is restored for 8 (capped at missing Health)");
            Play(game, Hand(p, "LEG_CS3_031"), enemy.Hero);
            Check(enemy.Hero.Health == 22 && enemy.Hero.Damage == 8, "enemy hero takes 8 damage");
            // Enemy minion: 4/5 takes 8 and dies.
            var enemyYeti = Core2026Proof.Summon(enemy, Yeti);
            var third = AddToHand(p, "CS3_031");
            Play(game, third, enemyYeti);
            Check(enemyYeti.Zone == enemy.GraveyardZone, "enemy minion takes 8 damage and dies");
            // Friendly hero can also be chosen: our damaged hero is restored by 8.
            Play(game, AddToHand(p, "CS3_031"), p.Hero);
            Check(p.Hero.Damage == 2, "friendly hero is restored for 8");
        }
        // CS3_033 Ysera the Dreamer: add one of each Dream card to hand. Original and LEGACY twin.
        foreach (string ysera in new[] { "CS3_033", "LEG_CS3_033" })
        {
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { ysera });
            var p = game.Player1;
            Play(game, Hand(p, ysera));
            foreach (string dream in new[] { "DREAM_01", "DREAM_02", "DREAM_03", "DREAM_04", "DREAM_05" })
                Check(HandCount(p, dream) == 1, ysera + " adds exactly one " + dream);
            Check(p.HandZone.Count == 5, ysera + " adds exactly the five Dream cards");
        }
        {
            // Full hand: only the cards that fit are added; the rest are burned (no softlock).
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { "CS3_033" });
            var p = game.Player1;
            for (int i = 0; i < 9; i++) AddToHand(p, Wisp); // hand = 10 with Ysera? 10 cards then play Ysera -> 9
            ClearHand(p);
            for (int i = 0; i < 9; i++) AddToHand(p, Wisp);
            AddToHand(p, "CS3_033");
            Check(p.HandZone.Count == 10, "hand full before Ysera");
            Play(game, Hand(p, "CS3_033"));
            Check(p.HandZone.Count == 10, "hand is full with 1 dream added and 4 burned");
            int dreamsInHand = p.HandZone.Count(x => x.Card.Id.StartsWith("DREAM_"));
            Check(dreamsInHand == 1, "only one Dream card fits in the full hand");
        }
    }

    private static void OnyxiaMalygosDeathwing()
    {
        // CS3_032 Onyxia the Broodmother: at the end of each turn fill your board with 1/1 Whelps.
        foreach (string onyxia in new[] { "CS3_032", "LEG_CS3_032" })
        {
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { onyxia });
            var p = game.Player1;
            var enemy = game.Player2;
            Play(game, Hand(p, onyxia));
            Check(p.BoardZone.Count == 1, "Onyxia alone before end of turn");
            EndTurn(game);
            Check(BoardCount(p, Whelp) == 6 && p.BoardZone.Count == 7, onyxia + " fills the board with six 1/1 Whelps at end of turn");
            Check(p.BoardZone.Where(m => m.Card.Id == Whelp).All(m => m.AttackDamage == 1 && m.Health == 1),
                onyxia + " Whelps are 1/1");
            // Opponent's turn end also refills.
            var whelps = p.BoardZone.Where(m => m.Card.Id == Whelp).ToArray();
            Core2026Proof.Kill(game, whelps[0]);
            Core2026Proof.Kill(game, whelps[1]);
            Check(p.BoardZone.Count == 5, "two Whelps died");
            EndTurn(game);
            Check(p.BoardZone.Count == 7 && BoardCount(p, Whelp) == 6, onyxia + " refills at end of the opponent's turn too");
        }
        // CS3_034 Malygos the Spellweaver: draw spells until hand is full (or no spells remain).
        foreach (string malygos in new[] { "CS3_034", "LEG_CS3_034" })
        {
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { malygos });
            var p = game.Player1;
            SetDeck(p, Fireball, Yeti, ArcaneIntellect, Frostbolt, Yeti);
            Play(game, Hand(p, malygos));
            Check(p.HandZone.Count == 3 && p.HandZone.All(x => x.Card.Type == CardType.SPELL),
                malygos + " draws all three spells and no minions");
            Check(p.HandZone.Select(x => x.Card.Id).OrderBy(x => x)
                .SequenceEqual(new[] { Fireball, ArcaneIntellect, Frostbolt }.OrderBy(x => x)), malygos + " drew the three spells");
            Check(p.DeckZone.Count == 2 && p.DeckZone.All(x => x.Card.Id == Yeti), malygos + " leaves non-spells in the deck");
        }
        {
            // Hand fills first: only spells that fit are drawn.
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { "CS3_034" });
            var p = game.Player1;
            SetDeck(p, Fireball, ArcaneIntellect, Frostbolt, Yeti);
            for (int i = 0; i < 9; i++) AddToHand(p, Wisp);
            Check(p.HandZone.Count == 10, "hand full before Malygos");
            Play(game, Hand(p, "CS3_034"));
            Check(p.HandZone.Count == 10 && p.DeckZone.Count == 3, "Malygos draws one spell to fill the hand, then stops");
            Check(p.DeckZone.Count(x => x.Card.Type == CardType.SPELL) == 2, "two spells remain in the deck");
        }
        // CS3_036 Deathwing the Destroyer: destroy all other minions, discard one card per destroyed minion.
        foreach (string deathwing in new[] { "CS3_036", "LEG_CS3_036" })
        {
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p1Board: new[] { Yeti }, p2Board: new[] { Yeti, Yeti },
                p1Hand: new[] { deathwing, Wisp, Wisp });
            var p = game.Player1;
            var enemy = game.Player2;
            Play(game, Hand(p, deathwing));
            Check(BoardCount(p, "CS3_036") + BoardCount(p, "LEG_CS3_036") == 1 && p.BoardZone.Count == 1,
                deathwing + " is the only minion left on our board");
            Check(enemy.BoardZone.Count == 0, deathwing + " destroyed both enemy Yetis");
            Check(p.HandZone.Count == 0, deathwing + " discarded the three hand cards for the three destroyed minions");
            Check(p.GraveyardZone.Count(x => x.Card.Id == Wisp) == 2, "both Wisp hand cards were discarded");
        }
        {
            // Fewer destroyed minions than hand cards: only that many are discarded; the rest remain.
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p1Board: new[] { Yeti }, p1Hand: new[] { "CS3_036", Wisp, Wisp, Wisp });
            var p = game.Player1;
            Play(game, Hand(p, "CS3_036"));
            Check(p.BoardZone.Count == 1 && p.GraveyardZone.Count(x => x.Card.Id == Yeti) == 1, "one other minion destroyed");
            Check(p.HandZone.Count == 2 && p.HandZone.All(x => x.Card.Id == Wisp), "exactly one card discarded for the one destroyed minion");
        }
    }

    private static void Aegwynn()
    {
        foreach (string aegwynnId in new[] { "CS3_001", "LEG_CS3_001" })
        {
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { aegwynnId });
            var p = game.Player1;
            var enemy = game.Player2;
            var aegwynn = (Minion)Hand(p, aegwynnId);
            Play(game, aegwynn);
            Check(p.CurrentSpellPower == 2 && aegwynn.SpellPower == 1,
                aegwynnId + " gives Spell Damage +2: printed presence flag 1 + controller aura 1");
            // Fireball deals 6 + 2 Spell Damage = 8.
            Play(game, AddToHand(p, Fireball), enemy.Hero);
            Check(enemy.Hero.Health == 22, aegwynnId + " Fireball deals 8 through Spell Damage +2");
            // Silence removes both points.
            aegwynn.Silence();
            game.DeathProcessingAndAuraUpdate();
            Check(p.CurrentSpellPower == 0, aegwynnId + " silenced gives no Spell Damage");
            // Un-silence isn't possible; use a fresh Aegwynn for the Deathrattle inheritance chain below.
        }
        {
            var game = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { "CS3_001" });
            var p = game.Player1;
            SetDeck(p, Fireball, Yeti, Frostbolt);
            var aegwynn = (Minion)Hand(p, "CS3_001");
            Play(game, aegwynn);
            Core2026Proof.Kill(game, aegwynn);
            Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "CS3_001e2") == true, "Aegwynn Deathrattle arms the player legacy");
            Check(p.CurrentSpellPower == 0, "no Spell Damage after Aegwynn died");
            // Drawing a spell does not consume the legacy.
            var fireball = p.DeckZone.First(x => x.Card.Id == Fireball);
            var drawnSpell = Generic.Draw(p, fireball);
            Check(drawnSpell != null && drawnSpell.Zone == p.HandZone && !HasEnchant(drawnSpell, "CS3_001e"),
                "drawing a spell does not inherit or consume the legacy");
            Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "CS3_001e2") == true, "the player legacy is still waiting");
            // The next minion drawn inherits +2 Spell Damage and the passing Deathrattle.
            var yeti = p.DeckZone.First(x => x.Card.Id == Yeti);
            var drawnYeti = (Minion)Generic.Draw(p, yeti);
            Check(HasEnchant(drawnYeti, "CS3_001e") && drawnYeti.SpellPower == 2, "the next minion drawn inherits Guardian's Legacy");
            Check(drawnYeti[GameTag.DEATHRATTLE] == 1 || drawnYeti.HasDeathrattle, "the inheriting minion has a Deathrattle");
            Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "CS3_001e2") != true, "the player legacy is consumed by the minion draw");
            Play(game, drawnYeti);
            Check(p.CurrentSpellPower == 2, "the inherited minion on board gives Spell Damage +2");
            // Still only one inheritance consumed: following spell draw is plain.
            var bolt = p.DeckZone.First(x => x.Card.Id == Frostbolt);
            var drawnBolt = Generic.Draw(p, bolt);
            Check(!HasEnchant(drawnBolt, "CS3_001e") && drawnBolt.Card[GameTag.SPELLPOWER] == 0, "a following spell draw inherits nothing");
            // Passing the legacy on: killing the inheriting minion arms the player legacy again.
            Core2026Proof.Kill(game, drawnYeti);
            Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "CS3_001e2") == true,
                "the inheriting minion's Deathrattle passes the Guardian's Legacy on");
        }
    }

    private static void ClassicYsera()
    {
        var game = NewGame(CardClass.MAGE, CardClass.MAGE, p1Hand: new[] { "CORE_VAN_EX1_572" });
        var p = game.Player1;
        var enemy = game.Player2;
        var ysera = Hand(p, "CORE_VAN_EX1_572");
        Play(game, ysera);
        Check(p.HandZone.Count == 0, "no cards before end of turn");
        EndTurn(game);
        Check(p.HandZone.Count == 2, "CORE_VAN_EX1_572 gets two Dream cards at end of your turn");
        var dreamIds = new[] { "DREAM_01", "DREAM_02", "DREAM_03", "DREAM_04", "DREAM_05" };
        Check(p.HandZone.All(x => dreamIds.Contains(x.Card.Id) && x[GameTag.DISPLAYED_CREATOR] == ysera.Id),
            "both cards are Dream cards from Ysera");
        Check(enemy.HandZone.Count(x => dreamIds.Contains(x.Card.Id)) == 0, "the opponent gets no Dream cards");
        EndTurn(game); // opponent's turn ends and the owner's next turn draws one normal card
        Check(p.HandZone.Count(x => dreamIds.Contains(x.Card.Id)) == 2,
            "the opponent's turn end gives Ysera's owner no additional Dream cards");
    }

    // ------------------------------------------------------------------ Death Knight

    private static void CadaverAndObliterate()
    {
        // RLK_079 Noxious Cadaver: 2 damage to an enemy and your hero. Both twins.
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, p2Board: new[] { Yeti }, p1Hand: new[] { "RLK_079", "LEG_RLK_079" });
            var p = game.Player1;
            var enemy = game.Player2;
            var yeti = OnBoard(enemy, Yeti);
            Play(game, Hand(p, "RLK_079"), yeti);
            Check(yeti.Health == 3 && p.Hero.Health == 28 && enemy.Hero.Health == 30, "RLK_079: enemy minion 2, own hero 2");
            Play(game, Hand(p, "LEG_RLK_079"), enemy.Hero);
            Check(enemy.Hero.Health == 28 && p.Hero.Health == 26, "LEG_RLK_079: enemy hero 2, own hero 2");
            Check(yeti.Zone == enemy.BoardZone, "Noxious Cadaver did not hit other enemies");
        }
        // RLK_125 Obliterate: destroy a minion, then 3 damage to your hero (not amplified by Spell Damage).
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, p1Board: new[] { Kobold }, p2Board: new[] { Yeti, Croc },
                p1Hand: new[] { "RLK_125", "LEG_RLK_125" });
            var p = game.Player1;
            var enemy = game.Player2;
            var yeti = OnBoard(enemy, Yeti);
            Play(game, Hand(p, "RLK_125"), yeti);
            Check(yeti.Zone == enemy.GraveyardZone, "RLK_125 destroys the target minion");
            Check(p.Hero.Health == 27, "RLK_125 deals exactly 3 to our hero even with Spell Damage +1 on board");
            var croc = OnBoard(enemy, Croc);
            Play(game, Hand(p, "LEG_RLK_125"), croc);
            Check(croc.Zone == enemy.GraveyardZone && p.Hero.Health == 24, "LEG_RLK_125 destroys a minion and deals 3 to our hero");
            Check(BoardCount(p, Kobold) == 1 && enemy.BoardZone.Count == 0, "only the target minion is destroyed");
        }
    }

    private static void Saurfang()
    {
        foreach (string saurfangId in new[] { "RLK_082", "LEG_RLK_082" })
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, p1Hand: new[] { saurfangId });
            var p = game.Player1;
            var original = (Minion)Hand(p, saurfangId);
            Check(CostRules.PaymentKind(original) == CostPaymentKind.Mana, saurfangId + " in hand initially costs Mana");
            Play(game, original);
            Check(original.Zone == p.BoardZone && original[GameTag.TAUNT] == 1 && original.AttackDamage == 4 && original.Health == 6,
                saurfangId + " is a 4/6 Taunt on board");
            Core2026Proof.Kill(game, original);
            Check(BoardCount(p, saurfangId) == 0, saurfangId + " died");
            var returned = p.HandZone.SingleOrDefault(x => x.Card.Id == saurfangId);
            Check(returned != null && returned.Id != original.Id, saurfangId + " Deathrattle returns a fresh card to hand");
            Check(returned.Cost == 5, "the returned Saurfang keeps its printed (5) Cost");
            Check(CostRules.PaymentKind(returned) == CostPaymentKind.Health, "the returned Saurfang costs Health instead of Mana");
            // Pay with Health, not Mana: zero mana still allows the play and only Health is spent.
            p.BaseMana = 0; p.UsedMana = 0; p.TemporaryMana = 0;
            int healthBefore = p.Hero.Health;
            var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == returned.Id);
            Check(task != null, "returned Saurfang is playable with no Mana");
            Check(game.Process(task), "returned Saurfang play accepted");
            Check(p.Hero.Health == healthBefore - 5, "the 5 Cost was paid as 5 Health");
            Check(p.UsedMana == 0 && p.RemainingMana == 0, "no Mana was spent on the returned Saurfang");
            Check(BoardCount(p, saurfangId) == 1, "returned Saurfang is back on board");
        }
    }

    private static void Marrowgar()
    {
        // No overflow: 5 Corpses, empty board -> five 1/1 Rush Risen Golems, all Corpses spent.
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, corpses: true, p1Hand: new[] { "RLK_085" });
            var p = game.Player1;
            p[GameTag.CORPSES] = 5;
            var marrowgar = Hand(p, "RLK_085");
            Play(game, marrowgar);
            Check(BoardCount(p, "RLK_085t") == 5 && p.BoardZone.Count == 6, "RLK_085 raises five Risen Golems next to itself");
            Check(p.BoardZone.Where(m => m.Card.Id == "RLK_085t").All(m => m.AttackDamage == 1 && m.Health == 1 && m.IsRush),
                "each Risen Golem is 1/1 with Rush");
            Check(CorpseRules.Available(p) == 0 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 5, "all five Corpses were spent");
        }
        // Overflow: one free slot and 5 Corpses -> one 1/1 Golem receives +2/+2 four times (9/9).
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, corpses: true,
                p1Board: new[] { Wisp, Wisp, Wisp, Wisp, Wisp }, p1Hand: new[] { "RLK_085" });
            var p = game.Player1;
            p[GameTag.CORPSES] = 5;
            Play(game, Hand(p, "RLK_085"));
            var golems = p.BoardZone.Where(m => m.Card.Id == "RLK_085t").ToArray();
            Check(golems.Length == 1 && p.BoardZone.Count == 7, "only one Golem fits; the board is full");
            var golem = golems[0];
            Check(golem.AttackDamage == 9 && golem.Health == 9,
                "the four Corpses that could not fit give the raised Golem +2/+2 four times (1/1 -> 9/9)");
            Check(golem.IsRush, "the buffed Golem still has Rush");
            Check(p.BoardZone.Count(x => x.Card.Id == Wisp) == 5 && p.BoardZone.Where(x => x.Card.Id == Wisp).All(x => x.AttackDamage == 1),
                "existing friendly minions are untouched");
            Check(CorpseRules.Available(p) == 0 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 5,
                "all five Corpses were spent even though four could not be raised");
        }
        // No room at all after Marrowgar: 6 existing minions, 3 Corpses -> all spent, no Golem, no buff.
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, corpses: true,
                p1Board: new[] { Wisp, Wisp, Wisp, Wisp, Wisp, Wisp }, p1Hand: new[] { "RLK_085" });
            var p = game.Player1;
            p[GameTag.CORPSES] = 3;
            Play(game, Hand(p, "RLK_085"));
            Check(p.BoardZone.Count == 7 && BoardCount(p, "RLK_085t") == 0, "no Golem can be raised on a full board");
            Check(CorpseRules.Available(p) == 0 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 3, "all three Corpses were still spent");
            Check(p.BoardZone.Where(m => m.Card.Id == Wisp).All(m => m.AttackDamage == 1 && m.Health == 1), "no friendly minion was buffed");
        }
        // No Corpses: Battlecry does nothing. LEGACY twin exercises the same script.
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, corpses: true, p1Hand: new[] { "LEG_RLK_085" });
            var p = game.Player1;
            Play(game, Hand(p, "LEG_RLK_085"));
            Check(p.BoardZone.Count == 1 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 0, "LEG_RLK_085 with no Corpses does nothing");
            Core2026Proof.Kill(game, OnBoard(p, "LEG_RLK_085"));
            Check(p[GameTag.CORPSES] == 1 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 0, "only the normal death Corpse is gained; nothing was spent");
        }
    }

    private static void DefrostAndGeist()
    {
        // RLK_101 Defrost: draw a card, spend 2 Corpses to draw another. LEGACY twin too.
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, corpses: true, p1Hand: new[] { "RLK_101" });
            var p = game.Player1;
            p[GameTag.CORPSES] = 2;
            SetDeck(p, Yeti, Yeti, Yeti, Yeti);
            Play(game, Hand(p, "RLK_101"));
            Check(p.HandZone.Count == 2 && p.DeckZone.Count == 2, "Defrost draws two cards when 2 Corpses are available");
            Check(p[GameTag.CORPSES_SPENT_THIS_GAME] == 2 && CorpseRules.Available(p) == 0, "Defrost spent 2 Corpses");
        }
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, corpses: true, p1Hand: new[] { "LEG_RLK_101" });
            var p = game.Player1;
            p[GameTag.CORPSES] = 1;
            SetDeck(p, Yeti, Yeti, Yeti);
            Play(game, Hand(p, "LEG_RLK_101"));
            Check(p.HandZone.Count == 1 && p.DeckZone.Count == 2, "LEG_RLK_101 with only 1 Corpse draws one card");
            Check(CorpseRules.Available(p) == 1 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 0, "1 Corpse is not enough: nothing spent");
        }
        // RLK_753 Bonedigger Geist: spend a Corpse to gain +1/+2. LEGACY twin too.
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, corpses: true, p1Hand: new[] { "RLK_753", "LEG_RLK_753" });
            var p = game.Player1;
            p[GameTag.CORPSES] = 1;
            Play(game, Hand(p, "RLK_753"));
            var geist = OnBoard(p, "RLK_753");
            Check(geist.AttackDamage == 3 && geist.Health == 4 && HasEnchant(geist, "RLK_753e"),
                "RLK_753 spends a Corpse and gains +1/+2 (2/2 -> 3/4)");
            Check(CorpseRules.Available(p) == 0 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 1, "one Corpse spent");
            Play(game, Hand(p, "LEG_RLK_753"));
            var twin = OnBoard(p, "LEG_RLK_753");
            Check(twin.AttackDamage == 2 && twin.Health == 2 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 1,
                "LEG_RLK_753 with no Corpse left stays a 2/2 and spends nothing");
        }
    }

    private static void RuneforgingAndStitchedGiant()
    {
        // RLK_715 Runeforging: draw a random weapon; spend a Corpse to reduce its Cost by (1).
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, corpses: true, p1Hand: new[] { "RLK_715" });
            var p = game.Player1;
            p[GameTag.CORPSES] = 1;
            SetDeck(p, Axe, Yeti, Fireball);
            Play(game, Hand(p, "RLK_715"));
            var axe = Hand(p, Axe);
            Check(axe.Cost == 2 && HasEnchant(axe, "RLK_715e"), "RLK_715 draws the weapon and reduces its Cost by (1)");
            Check(p[GameTag.CORPSES_SPENT_THIS_GAME] == 1 && CorpseRules.Available(p) == 0, "Runeforging spent one Corpse");
            Check(p.HandZone.Count == 1 && p.DeckZone.Count == 2 && p.DeckZone.All(x => x.Card.Id != Axe),
                "only the weapon was drawn; the rest of the deck stays");
        }
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, corpses: true, p1Hand: new[] { "LEG_RLK_715" });
            var p = game.Player1;
            SetDeck(p, Axe, Yeti);
            Play(game, Hand(p, "LEG_RLK_715"));
            Check(Hand(p, Axe).Cost == 3 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 0,
                "LEG_RLK_715 draws the weapon at full Cost when no Corpse is available");
        }
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, corpses: true, p1Hand: new[] { "RLK_715" });
            var p = game.Player1;
            p[GameTag.CORPSES] = 2;
            SetDeck(p, Yeti, Fireball);
            Play(game, Hand(p, "RLK_715"));
            Check(p.HandZone.Count == 0 && p.DeckZone.Count == 2 && CorpseRules.Available(p) == 2,
                "no weapon in deck: no draw, no Corpse spent");
        }
        // RLK_744 Stitched Giant: Costs (1) less for each Corpse spent this game.
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, corpses: true, p1Hand: new[] { "RLK_744", "LEG_RLK_744" });
            var p = game.Player1;
            var giant = Hand(p, "RLK_744");
            var twin = Hand(p, "LEG_RLK_744");
            Check(giant.Cost == 9 && twin.Cost == 9, "base Cost 9 with no Corpses spent");
            p[GameTag.CORPSES] = 5;
            Check(CorpseRules.TrySpend(p, 5), "spend five Corpses through the shared Corpse rules");
            game.AuraUpdate(); // the game refreshes adaptive hand costs after a card spends Corpses
            Check(giant.Cost == 4 && twin.Cost == 4,
                "Stitched Giant costs (1) less per Corpse spent this game (9 - 5 = 4); giantCost=" + giant.Cost + " twinCost=" + twin.Cost
                + " spentTag=" + p[GameTag.CORPSES_SPENT_THIS_GAME] + " available=" + CorpseRules.Available(p) + " effect=" + giant.OngoingEffect?.GetType().Name
                + " auraType=" + giant.Card.Power?.Aura?.GetType().Name + " zone=" + giant.Zone?.Type);
            p[GameTag.CORPSES] = 25; // 25 total - 5 already spent = 20 available
            Check(CorpseRules.TrySpend(p, 20), "spend twenty more Corpses");
            game.AuraUpdate();
            Check(giant.Cost == 0 && twin.Cost == 0, "the discount floors the Cost at zero");
        }
    }

    private static void RimefangSword()
    {
        // RLK_710 Rimefang Sword: after your hero attacks, reduce the Cost of a random (here only) spell in hand by (1).
        foreach (string swordId in new[] { "RLK_710", "LEG_RLK_710" })
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, p1Hand: new[] { swordId, Fireball, Yeti });
            var p = game.Player1;
            var enemy = game.Player2;
            var sword = Hand(p, swordId);
            var fireball = Hand(p, Fireball);
            var yeti = Hand(p, Yeti);
            Play(game, sword);
            Check(p.Hero.Weapon?.Card.Id == swordId && p.Hero.AttackDamage == 2, swordId + " equips a 2/3 weapon");
            Check(fireball.Cost == 4 && yeti.Cost == 4, "no discount before attacking");
            HeroAttack(game, p, enemy.Hero);
            Check(enemy.Hero.Health == 28, "hero attacked for 2");
            Check(fireball.Cost == 3 && HasEnchant(fireball, "RLK_710e"), swordId + " reduces the spell in hand by (1)");
            Check(yeti.Cost == 4 && !HasEnchant(yeti, "RLK_710e"), "non-spells in hand are not discounted");
            // Second attack (next turn): the weapon's second durability discounts the spell again.
            EndTurn(game);
            EndTurn(game);
            HeroAttack(game, p, enemy.Hero);
            Check(fireball.Cost == 2 && enemy.Hero.Health == 26, swordId + " discounts again on the second hero attack");
        }
        {
            // No spell in hand: the trigger does nothing and the attack still works.
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, p1Hand: new[] { "RLK_710", Yeti });
            var p = game.Player1;
            var enemy = game.Player2;
            Play(game, Hand(p, "RLK_710"));
            HeroAttack(game, p, enemy.Hero);
            Check(Hand(p, Yeti).Cost == 4 && enemy.Hero.Health == 28, "Rimefang Sword with no spell in hand simply attacks");
        }
    }

    private static void FrigidaraAndYmirjar()
    {
        // RLK_224 Overseer Frigidara: draw 2 spells; if both are Frost, deal 2 to all enemies.
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, p2Board: new[] { Yeti }, p1Hand: new[] { "RLK_224" });
            var p = game.Player1;
            var enemy = game.Player2;
            SetDeck(p, Frostbolt, FrostNova, Fireball, Yeti);
            Play(game, Hand(p, "RLK_224"));
            Check(HandCount(p, Frostbolt) == 1 && HandCount(p, FrostNova) == 1 && HandCount(p, Fireball) == 0,
                "RLK_224 draws exactly the two Frost spells");
            Check(enemy.Hero.Health == 28, "both Frost -> 2 damage to the enemy hero");
            Check(OnBoard(enemy, Yeti).Health == 3, "both Frost -> 2 damage to enemy minions");
            Check(p.DeckZone.Count == 2 && p.DeckZone.All(x => x.Card.Id == Fireball || x.Card.Id == Yeti),
                "non-drawn deck cards remain");
        }
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, p2Board: new[] { Yeti }, p1Hand: new[] { "LEG_RLK_224" });
            var p = game.Player1;
            var enemy = game.Player2;
            SetDeck(p, Frostbolt, Fireball, Yeti);
            Play(game, Hand(p, "LEG_RLK_224"));
            Check(HandCount(p, Frostbolt) == 1 && HandCount(p, Fireball) == 1, "LEG_RLK_224 draws two spells");
            Check(enemy.Hero.Health == 30 && OnBoard(enemy, Yeti).Health == 5,
                "one Frost + one Fire is not both Frost: no AoE damage");
        }
        {
            // Only one spell in the deck: draws one, no AoE.
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, p2Board: new[] { Yeti }, p1Hand: new[] { "RLK_224" });
            var p = game.Player1;
            var enemy = game.Player2;
            SetDeck(p, Frostbolt, Yeti, Yeti);
            Play(game, Hand(p, "RLK_224"));
            Check(HandCount(p, Frostbolt) == 1 && p.DeckZone.Count == 2, "draws the only spell");
            Check(enemy.Hero.Health == 30 && OnBoard(enemy, Yeti).Health == 5, "a single drawn Frost spell is not both Frost");
        }
        // RLK_226 Ymirjar Deathbringer: Taunt; Deathrattle: spend 3 Corpses to summon a 3/3 Risen Ymirjar with Taunt.
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, corpses: true, p1Hand: new[] { "RLK_226", "LEG_RLK_226" });
            var p = game.Player1;
            var first = (Minion)Hand(p, "RLK_226");
            var twin = (Minion)Hand(p, "LEG_RLK_226");
            Play(game, first);
            Check(first.Zone == p.BoardZone && first[GameTag.TAUNT] == 1 && first.AttackDamage == 4 && first.Health == 3, "RLK_226 is a 4/3 Taunt");
            p[GameTag.CORPSES] = 3;
            Core2026Proof.Kill(game, first);
            // The dying Ymirjar leaves one Corpse before its Deathrattle runs: 3 + 1 - 3 = 1 Corpse left.
            Check(BoardCount(p, "RLK_226t") == 1 && CorpseRules.Available(p) == 1 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 3,
                "RLK_226 Deathrattle spends 3 Corpses and summons a Risen Ymirjar");
            var token1 = OnBoard(p, "RLK_226t");
            Check(token1.AttackDamage == 3 && token1.Health == 3 && token1[GameTag.TAUNT] == 1, "Risen Ymirjar is a 3/3 Taunt");
            Play(game, twin);
            p[GameTag.CORPSES] = 8;
            Core2026Proof.Kill(game, OnBoard(p, "LEG_RLK_226"));
            Check(BoardCount(p, "RLK_226t") == 2 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 6,
                "LEG_RLK_226 Deathrattle also spends 3 Corpses and raises a Risen Ymirjar");
        }
        {
            var game = NewGame(CardClass.DEATHKNIGHT, CardClass.MAGE, corpses: true, p1Hand: new[] { "RLK_226" });
            var p = game.Player1;
            p[GameTag.CORPSES] = 1; // plus the Corpse from the dying Ymirjar = 2 < 3
            Play(game, Hand(p, "RLK_226"));
            Core2026Proof.Kill(game, OnBoard(p, "RLK_226"));
            Check(BoardCount(p, "RLK_226t") == 0 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 0 && CorpseRules.Available(p) == 2,
                "with 1 starting Corpse (+1 from its death = 2) the Deathrattle cannot pay 3: no summon, nothing spent");
        }
    }
}
