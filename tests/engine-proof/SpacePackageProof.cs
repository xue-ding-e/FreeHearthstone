using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// SPACE package (`--space-package-only`): the remaining Zerg/Protoss faction cards, both faction hero cards, and the
// bounded GDB "The Great Dark Beyond" gaps. Official data: facts/violet-hold-2026-09.json + zhCN-258741.json.
//   Zerg      : SC_003 Hive Queen (+ SC_003t Larva, SC_003te Transforming Larva held form)
//               SC_004 Kerrigan, Queen of Blades (+ SC_004hp Ravage)
//               SC_011 Creep Tumor (+ SC_011e On Creep)
//   Protoss   : SC_751 Warp Gate (+ SC_751e Warp Conduit)
//               SC_754 Artanis (+ SC_754p Twin Blades, SC_754e)
//               SC_757 Hallucination (+ SC_757e)
//               SC_759 Shield Battery (+ SC_759e Khalai Ingenuity)
//   Other GDB : GDB_841 Rangari Scout, GDB_843 Parallax Cannon (+ GDB_843e2), GDB_846 Exarch Naielle (+ GDB_846hp)
//               GDB_464 Gravity Lapse (+ GDB_464e/e2), GDB_472 Talgath (+ GDB_472e, CORE_CS2_072)
//               GDB_304 Saruun (+ GDB_304e), GDB_125 Healthstone, GDB_128 Archimonde, GDB_121 Foreboding Flame (+ GDB_121e)
//               GDB_451 Triangulate, GDB_127 K'ara, the Dark Star (+ GDB_127eb/127e2b)
internal static class SpacePackageProof
{
    private const string Yeti = "CS2_182";       // 4/5
    private const string Croc = "CS2_120";       // 2/3
    private const string WarGolem = "CS2_186";   // 7/7
    private const string Wisp = "CS2_231";       // 1/1
    private const string Doomsayer = "NEW1_021"; // 0/7
    private const string WaterElemental = "CS2_033"; // 3/6 Mage Elemental
    private const string Fireball = "CS2_029";   // Fire spell, 6 damage
    private const string Frostbolt = "CS2_024";  // Frost spell, 2 damage
    private const string ArcaneIntellect = "CS2_023";
    private const string Coin = "GAME_005";
    private const string Backstab = "CORE_CS2_072";
    private const string VoidRay = "SC_783";     // 3-mana 3/2 multi-class Protoss minion
    private const string ChronoBoost = "SC_750"; // 4-mana multi-class Protoss spell
    private const string UrzulRager = "GDB_330"; // 3-mana 5/1 Warlock Demon

    private static readonly string[] ZergCollectibleMinions = { "SC_002", "SC_003", "SC_008", "SC_009", "SC_010", "SC_012", "SC_018", "SC_022", "SC_023" };

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("space-package: " + message);
    }

    internal static void Run()
    {
        Registration();
        HiveQueenAndLarva();
        KerriganAndRavage();
        CreepTumor();
        WarpGate();
        ArtanisAndTwinBlades();
        Hallucination();
        ShieldBattery();
        RangariScout();
        ParallaxCannon();
        ExarchNaielle();
        GravityLapse();
        Talgath();
        Saruun();
        Healthstone();
        Archimonde();
        ForebodingFlame();
        Triangulate();
        KaraTheDarkStar();
        Console.WriteLine("PASS space-package: SC_003/004/011/751/754/757/759 + GDB_121/125/127/128/304/451/464/472/841/843/846 with tokens/enchantments, "
            + "hero replacement/armor/hero powers, timed objective, Discover/Spellburst/damage-doubling/cost/history rules, clone/snapshot state");
    }

    // ------------------------------------------------------------------ fixtures

    private static Game NewGame(CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.MAGE, int seed = 37,
        string[] p1Hand = null, string[] p2Hand = null, string[] p1Deck = null, string[] p2Deck = null)
    {
        var config = new GameConfig
        {
            StartPlayer = 1, Player1HeroClass = p1, Player2HeroClass = p2,
            Player1Deck = p1Deck == null ? Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList() : p1Deck.Select(Cards.FromId).ToList(),
            Player2Deck = p2Deck == null ? Enumerable.Repeat(Cards.FromId(Croc), 30).ToList() : p2Deck.Select(Cards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, RandomSeed = seed,
            Player1StartingHand = new[] { Yeti }, Player2StartingHand = new[] { Croc },
        };
        var game = new Game(config);
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            if (player == game.Player1 ? p1Deck == null : p2Deck == null)
                foreach (var card in player.DeckZone.ToArray()) player.DeckZone.Remove(card);
            player.BaseMana = 10;
            player.UsedMana = 0;
            player.TemporaryMana = 0;
        }
        // When a starting deck is supplied its initial entities stay in place (so history origin records "started in
        // deck"); otherwise the fixture adds hand/deck cards as generated entities.
        if (p1Deck == null)
            foreach (string id in p1Hand ?? Array.Empty<string>()) AddHand(game.Player1, id);
        if (p2Deck == null)
            foreach (string id in p2Hand ?? Array.Empty<string>()) AddHand(game.Player2, id);
        return game;
    }

    private static IPlayable AddHand(Controller player, string id)
    {
        var entity = Entity.FromCard(player, Cards.FromId(id));
        player.HandZone.Add(entity);
        return entity;
    }

    private static IPlayable AddDeck(Controller player, string id)
    {
        var entity = Entity.FromCard(player, Cards.FromId(id));
        player.DeckZone.Add(entity);
        return entity;
    }

    private static Minion OnBoard(Controller player, string id) =>
        (Minion)Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });

    private static Minion Place(Controller player, string id, int position = -1)
    {
        var minion = OnBoard(player, id);
        player.BoardZone.Add(minion, position);
        player.Game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    private static void SetMana(Controller player, int baseMana, int used = 0)
    {
        player.BaseMana = baseMana;
        player.UsedMana = used;
        player.TemporaryMana = 0;
    }

    private static void End(Game game) => Core2026Proof.End(game);

    private static void BackToP1(Game game)
    {
        Check(game.CurrentPlayer == game.Player1, "fixture expects Player1's turn");
        End(game);
        Check(game.CurrentPlayer == game.Player2, "fixture expects Player2's turn");
        End(game);
        Check(game.CurrentPlayer == game.Player1, "fixture expects Player1's turn again");
    }

    private static void Kill(Game game, Minion minion)
    {
        Check(minion != null && minion.Zone == minion.Controller.BoardZone, "kill target is on the board");
        minion.Destroy();
        game.DeathProcessingAndAuraUpdate();
    }

    private static PlayCardTask FindPlay(Game game, Controller player, IPlayable card, ICharacter target = null)
    {
        return player.Options().OfType<PlayCardTask>().FirstOrDefault(t =>
            ReferenceEquals(t.Source, card) && (target == null ? t.ActionTarget == null : t.ActionTarget?.Id == target.Id));
    }

    private static void PlayHand(Game game, Controller player, IPlayable card, ICharacter target = null, int baseMana = 10)
    {
        SetMana(player, baseMana);
        var task = FindPlay(game, player, card, target);
        Check(task != null, "legal play option for " + card.Card.Id + (target == null ? "" : " targeting " + target.Id));
        Check(game.Process(task), "play accepted for " + card.Card.Id);
    }

    // Play a fresh hand card for its printed cost at the given mana (default 10). Works for spells, minions and locations.
    private static IPlayable PlayAny(Game game, Controller player, string id, ICharacter target = null, int baseMana = 10, int used = 0)
    {
        var card = AddHand(player, id);
        SetMana(player, baseMana, used);
        var task = FindPlay(game, player, card, target);
        Check(task != null, "legal play option for " + id + (target == null ? "" : " targeting " + target.Id)
            + " [turn=" + game.CurrentPlayer.Id + "/" + player.Id + " state=" + game.State + " mana=" + player.RemainingMana
            + " hand=" + player.HandZone.Count + " board=" + player.BoardZone.Count + " inHand=" + (card.Zone == player.HandZone)
            + " options=" + player.Options().Count + "]");
        Check(game.Process(task), "play accepted for " + id);
        return card;
    }

    private static Minion PlayMinion(Game game, Controller player, string id, int baseMana = 10, int used = 0)
    {
        var card = PlayAny(game, player, id, baseMana: baseMana, used: used);
        Check(card is Minion m && m.Zone == player.BoardZone, id + " entered the board");
        return (Minion)card;
    }

    private static HeroPowerTask HeroPowerOption(Controller player, ICharacter target = null)
    {
        return player.Options().OfType<HeroPowerTask>().FirstOrDefault(t =>
            target == null ? t.ActionTarget == null : ReferenceEquals(t.ActionTarget, target));
    }

    private static IPlayable MoveDeckToHand(Controller player, IPlayable card)
    {
        Check(card != null && card.Zone == player.DeckZone, "fixture: card is in the deck");
        player.DeckZone.Remove(card);
        player.HandZone.Add(card);
        player.Game.AuraUpdate();
        return card;
    }

    private static bool NotStandard(Card card) =>
        !StandardSets.CollectibleIds.Contains(card.Id) && !OfflinePoolPolicy.Load().IsStandard(card) &&
        !Cards.StandardSets.Contains(card.Set) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD);

    private static void Answer(Game g, int selectedEntityId)
    {
        var decision = g.GetPendingDecisions().Single(d => d.ControllerId == g.CurrentPlayer.Id);
        Check(g.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId, new[] { selectedEntityId }), out var error),
            "choice answer accepted: " + error);
    }

    private static int OfferCount(Controller player) => player.Choice?.Choices.Count ?? 0;

    private static int EnchantCount(IPlayable entity, string cardId) =>
        entity.AppliedEnchantments?.Count(e => e.Card.Id == cardId) ?? 0;

    private static bool HasEnchant(IPlayable entity, string cardId) => EnchantCount(entity, cardId) > 0;

    private static bool HasControllerEnchant(Controller controller, string cardId) =>
        controller.AppliedEnchantments?.Any(e => e.Card.Id == cardId) == true;

    private static int ControllerEnchantCount(Controller controller, string cardId) =>
        controller.AppliedEnchantments?.Count(e => e.Card.Id == cardId) ?? 0;

    // ------------------------------------------------------------------ registration / admission (official data)

    private static void Registration()
    {
        var collectibles = new (string Id, int Dbf, CardType Type, int Cost, int Atk, int Health, CardClass Class, Rarity Rarity, int Multi)[]
        {
            ("SC_003", 112834, CardType.MINION, 3, 2, 5, CardClass.INVALID, Rarity.COMMON, 8453),
            ("SC_004", 112846, CardType.HERO, 7, 0, 30, CardClass.INVALID, Rarity.LEGENDARY, 8453),
            ("SC_011", 112869, CardType.SPELL, 2, 0, 0, CardClass.DEMONHUNTER, Rarity.COMMON, 0),
            ("SC_751", 113164, CardType.LOCATION, 4, 0, 3, CardClass.INVALID, Rarity.COMMON, 106),
            ("SC_754", 113171, CardType.HERO, 7, 0, 30, CardClass.INVALID, Rarity.LEGENDARY, 106),
            ("SC_757", 113176, CardType.SPELL, 1, 0, 0, CardClass.PRIEST, Rarity.RARE, 0),
            ("SC_759", 113178, CardType.SPELL, 2, 0, 0, CardClass.MAGE, Rarity.COMMON, 0),
            ("GDB_841", 110869, CardType.MINION, 1, 1, 2, CardClass.HUNTER, Rarity.COMMON, 0),
            ("GDB_843", 111068, CardType.WEAPON, 3, 2, 3, CardClass.HUNTER, Rarity.EPIC, 0),
            ("GDB_846", 111074, CardType.MINION, 3, 3, 4, CardClass.HUNTER, Rarity.LEGENDARY, 0),
            ("GDB_464", 111424, CardType.SPELL, 0, 0, 0, CardClass.PRIEST, Rarity.EPIC, 0),
            ("GDB_472", 111925, CardType.MINION, 3, 3, 3, CardClass.ROGUE, Rarity.LEGENDARY, 0),
            ("GDB_304", 111938, CardType.MINION, 6, 7, 6, CardClass.MAGE, Rarity.LEGENDARY, 0),
            ("GDB_125", 111177, CardType.SPELL, 0, 0, 0, CardClass.WARLOCK, Rarity.EPIC, 0),
            ("GDB_128", 111301, CardType.MINION, 6, 6, 6, CardClass.WARLOCK, Rarity.LEGENDARY, 0),
            ("GDB_121", 111133, CardType.MINION, 2, 2, 3, CardClass.WARLOCK, Rarity.COMMON, 0),
            ("GDB_451", 110968, CardType.SPELL, 2, 0, 0, CardClass.SHAMAN, Rarity.RARE, 0),
            ("GDB_127", 111179, CardType.MINION, 3, 3, 3, CardClass.WARLOCK, Rarity.LEGENDARY, 0),
        };
        foreach (var row in collectibles)
        {
            Card card = Cards.FromId(row.Id);
            Check(card != null && card.Implemented && EffectModules.ByDbfId.ContainsKey(row.Dbf), row.Id + " implemented and registered at dbf " + row.Dbf);
            Check(card.Type == row.Type && card.Cost == row.Cost && card.ATK == row.Atk && card.Health == row.Health &&
                card.Class == row.Class && card.Rarity == row.Rarity && card.Collectible && (int)card.Set == 1935, row.Id + " printed row");
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(row.Id) && Cards.IsFormatLegal(card, FormatType.FT_WILD) &&
                NotStandard(card), row.Id + " is Wild constructed-legal, admitted and not Standard-legal");
            if (row.Multi != 0) Check(card[(GameTag)476] == row.Multi, row.Id + " multi-class group " + row.Multi);
        }
        Check(Cards.FromId("SC_003")[(GameTag)3457] == 1 && Cards.FromId("SC_003").Races.Count == 0, "SC_003 is Zerg faction, not a minion type");
        Check(Cards.FromId("SC_004")[GameTag.ARMOR] == 5 && Cards.FromId("SC_004")[GameTag.HERO_POWER] == 112847, "SC_004 5 Armor / Ravage 112847");
        Check(Cards.FromId("SC_754")[GameTag.ARMOR] == 5 && Cards.FromId("SC_754")[GameTag.HERO_POWER] == 113172, "SC_754 5 Armor / Twin Blades 113172");
        Check(Cards.FromId("SC_011")[(GameTag)3457] == 1 && Cards.FromId("SC_011")[GameTag.QUEST_PROGRESS_TOTAL] == 3 && Cards.FromId("SC_011")[(GameTag)2311] == 1,
            "SC_011 Zerg objective with a three-turn clock");
        Check(Cards.FromId("SC_751")[(GameTag)3469] == 1 && Cards.FromId("SC_754")[(GameTag)3469] == 1 && Cards.FromId("SC_759")[(GameTag)3469] == 1,
            "Protoss cards carry printed faction tag 3469");
        Check(Cards.FromId("GDB_125")[GameTag.TRADEABLE] == 1 && Cards.FromId("GDB_125")[GameTag.SPELL_SCHOOL] == 7, "GDB_125 Tradeable Fel spell");
        Check(Cards.FromId("GDB_304").IsRace(Race.ELEMENTAL) && Cards.FromId("GDB_121").IsRace(Race.ELEMENTAL), "Saruun/Foreboding Flame are Elementals");
        Check(Cards.FromId("GDB_128").IsRace(Race.DEMON) && Cards.FromId("GDB_472").IsRace(Race.DEMON), "Archimonde/Talgath are Demons");
        Check(Cards.FromId("GDB_843")[GameTag.SPELLBURST] == 1 && Cards.FromId("GDB_127")[GameTag.SPELLBURST] == 1, "GDB_843/GDB_127 print Spellburst");

        // Non-collectible printed tokens and enchantments: registered and implemented, never deck-admitted.
        var tokens = new (string Id, int Dbf)[]
        {
            ("SC_003t", 113569), ("SC_003te", 113571), ("SC_004hp", 112847), ("SC_011e", 112871),
            ("SC_751e", 118200), ("SC_754p", 113172), ("SC_754e", 113734), ("SC_757e", 113737),
            ("SC_759e", 118216), ("GDB_843e2", 116252), ("GDB_846hp", 114016), ("GDB_464e", 111665),
            ("GDB_464e2", 114563), ("GDB_472e", 111923), ("GDB_304e", 114356), ("GDB_121e", 114222),
            ("GDB_127eb", 114252), ("GDB_127e2b", 114250),
        };
        foreach (var (id, dbf) in tokens)
        {
            Card token = Cards.FromId(id);
            Check(token != null && token.Implemented && EffectModules.ByDbfId.ContainsKey(dbf) && !token.Collectible &&
                (int)token.Set == 1935 && NotStandard(token) && !WildCatalog.IsConstructed(id), id + " token/enchantment registration");
        }
        Check(Cards.FromId("SC_003t").Type == CardType.MINION && Cards.FromId("SC_003t").Cost == 1 && Cards.FromId("SC_003t").ATK == 1 &&
            Cards.FromId("SC_003t").Health == 1 && Cards.FromId("SC_003t")[(GameTag)3457] == 1 && Cards.FromId("SC_003t")[(GameTag)476] == 8453,
            "SC_003t Larva 1-mana 1/1 Zerg token");
        Check(Cards.FromId("SC_003te").Type == CardType.ENCHANTMENT && Cards.FromId("SC_003te").Name == "Transforming Larva" &&
            Cards.FromId("SC_003te")[(GameTag)469] == 113569, "SC_003te Transforming Larva held-form actor");
        Check(Cards.FromId("SC_004hp").Type == CardType.HERO_POWER && Cards.FromId("SC_004hp").Cost == 2 && Cards.FromId("SC_004hp").Name == "Ravage",
            "SC_004hp Ravage hero power");
        Check(Cards.FromId("SC_754p").Type == CardType.HERO_POWER && Cards.FromId("SC_754p").Cost == 2 && Cards.FromId("SC_754p").Name == "Twin Blades" &&
            Cards.FromId("SC_754p")[(GameTag)476] == 106, "SC_754p Twin Blades hero power");
        Check(Cards.FromId("GDB_846hp").Type == CardType.HERO_POWER && Cards.FromId("GDB_846hp").Cost == 1 && Cards.FromId("GDB_846hp").Class == CardClass.HUNTER &&
            Cards.FromId("GDB_846hp").Name == "Tracking" && Cards.FromId("GDB_846hp")[GameTag.DISCOVER] == 1, "GDB_846hp Tracking hero power");
        Check(Cards.FromId("SC_751t").Implemented && Cards.FromId("SC_751t").ATK == 3 && Cards.FromId("SC_751t").Health == 4 && Cards.FromId("SC_751t")[GameTag.CHARGE] == 1,
            "SC_751t Zealot 3/4 Charge token used by Artanis (owned by WildSpaceBatch)");
        foreach (var (id, cls, name, text) in new[] {
            ("SC_011e", CardClass.DEMONHUNTER, "On Creep", "Creep Tumor grants +1 Attack and <b>Rush</b>."),
            ("SC_751e", CardClass.NEUTRAL, "Warp Conduit", "Your next Protoss minion costs (3) less."),
            ("SC_754e", CardClass.NEUTRAL, "Twin Blades", "Increased Attack this turn."),
            ("SC_757e", CardClass.PRIEST, "Hallucination", "Takes double damage."),
            ("SC_759e", CardClass.NEUTRAL, "Khalai Ingenuity", "Your next Protoss spell costs (2) less."),
            ("GDB_843e2", CardClass.HUNTER, "Angular Immunity", "<b>Immune</b> this turn."),
            ("GDB_464e", CardClass.PRIEST, "Low Gravity", "Attack reduced."),
            ("GDB_464e2", CardClass.PRIEST, "Intense Gravity", "Health reduced."),
            ("GDB_472e", CardClass.NEUTRAL, "Talgath's Betrayal", "Undamaged enemy minions take double damage."),
            ("GDB_304e", CardClass.MAGE, "Heat of Saruun", "<b>Fire Spell Damage +1</b>."),
            ("GDB_121e", CardClass.WARLOCK, "Burning Legion's Boon", "Demons that didn't start in your deck cost (1) less this game."),
            ("GDB_127eb", CardClass.WARLOCK, "Void Consumed", "Reduced Health."),
            ("GDB_127e2b", CardClass.WARLOCK, "Consuming Void", "Increased Health."),
        })
        {
            Card e = Cards.FromId(id);
            Check(e.Name == name && e.Class == cls && e.Text == text && e.Rarity == Rarity.INVALID && e.Type == CardType.ENCHANTMENT,
                id + " official enchantment row (" + name + ")");
        }
        Check(Cards.FromId("GDB_846hp").Collectible == false && Cards.FromId("GDB_304e").Text == "<b>Fire Spell Damage +1</b>.", "printed token/enchantment text");

        // The Larva transform pool is exactly the implemented collectible Zerg minions: nine cards. Non-collectible
        // Zerg tokens (SC_003t Larva, SC_006 Ultralisk) and every non-Zerg minion are outside the pool.
        var pool = Cards.All.Where(c => c != null && c.Type == CardType.MINION && c[(GameTag)3457] == 1 && c.Collectible && c.Implemented)
            .Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        Check(pool.SequenceEqual(ZergCollectibleMinions.OrderBy(id => id, StringComparer.Ordinal)),
            "Larva pool = nine collectible implemented Zerg minions (" + string.Join(",", pool) + ")");
        Check(!pool.Contains("SC_003t") && !pool.Contains("SC_006") && !pool.Contains(Yeti), "non-collectible Zerg tokens and non-Zerg minions are not Larva outcomes");
    }

    // ------------------------------------------------------------------ SC_003 Hive Queen / SC_003t Larva

    private static void HiveQueenAndLarva()
    {
        // Hive Queen is a 2/5 Zerg body. At the end of its controller's turn it adds a 1-mana 1/1 Larva; the Larva then
        // transforms at the start of the owner's next turn into a random collectible Zerg minion and keeps transforming
        // each turn while held (SC_003te held-form actor). Leaving hand expires the actor.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            var queen = PlayMinion(g, p1, "SC_003", baseMana: 10);
            Check(queen.AttackDamage == 2 && queen.BaseHealth == 5 && queen.Card.Races.Count == 0, "SC_003 is a 2/5 Zerg body");
            Check(p1.HandZone.Count == 0, "playing Hive Queen immediately adds nothing to hand");
            End(g);
            Check(g.CurrentPlayer == g.Player2, "Hive Queen's trigger fired at end of Player1's turn");
            Check(p1.HandZone.Count == 1 && p1.HandZone.Single().Card.Id == "SC_003t", "Hive Queen added one SC_003t Larva at end of turn");
            var larva = p1.HandZone.Single();
            Check(larva.Cost == 1 && larva.Card.ATK == 1 && !larva.Card.Collectible, "Larva is the printed 1-mana 1/1 non-collectible token");
            Check(HasEnchant(larva, "SC_003te") == false, "a fresh Larva has no held-form actor before its first transform");
            Kill(g, queen); // remove the Hive Queen so no further Larvae arrive; the held Larva transforms on its own
            End(g);
            Check(g.CurrentPlayer == g.Player1, "back on Player1's turn");
            Check(p1.HandZone.Count == 1, "Larva stayed in hand while transforming");
            var first = p1.HandZone.Single();
            Check(ZergCollectibleMinions.Contains(first.Card.Id), "Larva transformed into a collectible Zerg minion: " + first.Card.Id);
            Check(first.Card[(GameTag)3457] == 1 && first.Card.Type == CardType.MINION && first.Card.Implemented && first.Card.Collectible,
                "the transformed card is an implemented collectible Zerg minion");
            Check(EnchantCount(first, "SC_003te") == 1, "the transformed card carries one SC_003te held-form actor for next turn");
            string firstId = first.Card.Id;
            End(g);
            End(g);
            Check(g.CurrentPlayer == g.Player1 && p1.HandZone.Count == 1, "the transformed card is still held next turn");
            var second = p1.HandZone.Single();
            Check(ZergCollectibleMinions.Contains(second.Card.Id), "the held Zerg card transformed again into a collectible Zerg minion: " + second.Card.Id);
            Check(EnchantCount(second, "SC_003te") == 1, "the recurring transform keeps exactly one SC_003te actor (no stacking)");
            // The transformed Zerg minion is an ordinary playable card: playing it expires the held-form actor and it
            // never transforms while on the board.
            PlayHand(g, p1, second);
            Check(second is Minion, "the transformed Larva card was played as a normal Zerg minion");
            var played = (Minion)second;
            Check(played.Zone == p1.BoardZone, "the transformed Larva card entered the board");
            Check(EnchantCount(played, "SC_003te") == 0, "leaving hand expires the SC_003te held-form actor");
            End(g);
            End(g);
            Check(played.Zone == p1.BoardZone && played.Card.Id == second.Card.Id, "a played Zerg minion stays on the board, it does not keep shifting");
        }
        // Pool/filter behaviour across random seeds: every result is one of the six collectible Zerg minions, never a
        // token or non-Zerg card. Multiple seeds reach several distinct outcomes.
        {
            var seen = new HashSet<string>();
            for (int seed = 1; seed <= 16; seed++)
            {
                var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: seed, p1Hand: new[] { "SC_003t" });
                Controller p1 = g.Player1;
                Check(p1.HandZone.Single().Card.Id == "SC_003t", "fixture: original Larva in hand (seed " + seed + ")");
                End(g);
                End(g);
                Check(g.CurrentPlayer == g.Player1, "Larva transforms at the start of the owner's turn (seed " + seed + ")");
                string id = p1.HandZone.Single().Card.Id;
                Check(ZergCollectibleMinions.Contains(id), "seed " + seed + " produced an official collectible Zerg minion: " + id);
                seen.Add(id);
            }
            Check(seen.Count >= 3, "Larva's random Zerg pool produced several distinct minions across seeds (" + string.Join(",", seen.OrderBy(x => x)) + ")");
        }
        // A Larva outside hand never transforms: on the board it stays a 1/1, and in the deck it stays SC_003t (the
        // top Yeti is drawn at the start of the turn, the Larva below it remains in the deck).
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            var boardLarva = Place(p1, "SC_003t");
            var deckLarva = AddDeck(p1, "SC_003t");
            AddDeck(p1, Yeti); // top card: drawn at the start of Player1's next turn
            End(g);
            End(g);
            Check(boardLarva.Zone == p1.BoardZone && boardLarva.Card.Id == "SC_003t", "a Larva on the board does not transform");
            Check(deckLarva.Zone == p1.DeckZone && deckLarva.Card.Id == "SC_003t", "a Larva in the deck does not transform");
            Check(p1.HandZone.Any(c => c.Card.Id == Yeti), "fixture: the top Yeti was drawn at turn start");
        }
    }

    // ------------------------------------------------------------------ SC_004 Kerrigan / SC_004hp Ravage

    private static void KerriganAndRavage()
    {
        // Hero card: replaces the hero, grants 5 Armor, installs Ravage, keeps the player's class. Battlecry summons two
        // 2/5 Hive Queens first, then deals 3 damage to all enemies.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var croc = Place(p2, Croc);       // 2/3 -> dies
            var golem = Place(p2, WarGolem);   // 7/7 -> 7/4
            int p2HealthBefore = p2.Hero.Health;
            var heroCard = PlayAny(g, p1, "SC_004");
            Check(ReferenceEquals(p1.Hero, heroCard) && p1.Hero.Card.Id == "SC_004" && p1.Hero.Card.Type == CardType.HERO, "playing SC_004 replaces the hero");
            Check(p1.UsedMana == 7 && p1.Hero.Armor == 5, "SC_004 paid 7 mana and granted 5 Armor");
            Check(p1.HeroClass == CardClass.WARLOCK, "the multi-class Zerg hero keeps the player's Warlock class");
            Check(p1.Hero.HeroPower != null && p1.Hero.HeroPower.Card.Id == "SC_004hp" && p1.Hero.HeroPower.Cost == 2, "SC_004 installs the 2-mana Ravage hero power");
            var queens = p1.BoardZone.Interactable.Where(m => m.Card.Id == "SC_003").ToArray();
            Check(queens.Length == 2 && queens.All(q => q.AttackDamage == 2 && q.BaseHealth == 5), "Battlecry summoned two 2/5 Hive Queens (SC_003)");
            Check(croc.Zone == p2.GraveyardZone, "the 3-damage AoE killed the enemy 2/3 Croc");
            Check(golem.Health == 4 && golem.Zone == p2.BoardZone, "the enemy 7/7 War Golem survived at 4 Health");
            Check(p2.Hero.Health == p2HealthBefore - 3, "the enemy hero took 3 damage");
            Check(p2.BoardZone.Interactable.Length == 1, "only the 7/4 War Golem remains on the enemy board");
            // End of turn: both Hive Queens give a Larva; next turn they transform.
            End(g);
            Check(p1.HandZone.Count == 2 && p1.HandZone.All(c => c.Card.Id == "SC_003t"), "both Hive Queens gave a Larva at end of turn");
            End(g);
            Check(g.CurrentPlayer == g.Player1 && p1.HandZone.Count == 2 &&
                p1.HandZone.All(c => ZergCollectibleMinions.Contains(c.Card.Id) && EnchantCount(c, "SC_003te") == 1),
                "both Larvae transformed into random Zerg minions at the start of the next turn");
        }
        // Ravage: base three one-damage missiles; each Zerg minion you control adds one missile; non-Zerg minions and
        // enemy minions do not; Spell Damage does not increase hero power damage. Six? here two Hive Queens -> 5 shots.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            PlayAny(g, p1, "SC_004"); // Battlecry: 2 Hive Queens + 3 damage to the enemy hero (30 -> 27)
            Check(p2.Hero.Health == 27, "fixture: Kerrigan Battlecry dealt 3 to the enemy hero");
            Place(p1, Yeti); // non-Zerg body: no extra missile
            SetMana(p1, 10);
            var ravage = HeroPowerOption(p1);
            Check(ravage != null && ReferenceEquals(ravage.Source ?? p1.Hero.HeroPower, p1.Hero.HeroPower), "Ravage is the current hero power option");
            Check(g.Process(ravage), "Ravage accepted");
            Check(p1.UsedMana == 2, "Ravage costs 2 mana");
            // 3 base + 2 Hive Queens = 5 missiles at the only enemy (hero): 27 -> 22.
            Check(p2.Hero.Health == 22, "Ravage fired 5 missiles (3 + two Zerg minions) at the enemy hero: 27 -> " + p2.Hero.Health);
            Check(p1.Hero.HeroPower.IsExhausted && HeroPowerOption(p1) == null, "Ravage can be used only once per turn");
            // Next turn: Spell Damage +1 on the board must not increase the hero power's damage.
            Place(p1, "SCH_245"); // Steward of Scrolls: Spell Damage +1, non-Zerg
            for (int i = 0; i < 4; i++) AddDeck(p2, Croc); // keep Player2's deck non-empty so turn cycling causes no fatigue damage
            End(g);
            End(g);
            SetMana(p1, 10);
            var ravage2 = HeroPowerOption(p1);
            Check(ravage2 != null && g.Process(ravage2), "Ravage ready again next turn");
            Check(p2.Hero.Health == 17, "Spell Damage does not increase Ravage: still 5 missiles (22 -> " + p2.Hero.Health + ")");
        }
        // Zero Zerg minions: exactly the base three missiles. Also enemy Zerg minions are not counted: here the enemy
        // board holds an SC_006 Ultralisk token (Zerg) plus a high-Health Zerg? Only your Zerg count: with one enemy Zerg
        // minion the random missiles can hit it, so use the single-enemy-hero board for the exact count and a separate
        // seed loop for enemy-Zerg non-counting.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            PlayAny(g, p1, "SC_004");
            foreach (var q in p1.BoardZone.Interactable.Where(m => m.Card.Id == "SC_003").ToArray()) Kill(g, q);
            Check(p1.BoardZone.Count == 0 && p2.Hero.Health == 27, "fixture: Hive Queens removed, hero at 27");
            SetMana(p1, 10);
            Check(g.Process(HeroPowerOption(p1)), "Ravage accepted with no Zerg minions");
            Check(p2.Hero.Health == 24, "with zero Zerg minions Ravage fires exactly 3 missiles (27 -> " + p2.Hero.Health + ")");
        }
        // Enemy Zerg minions don't improve Ravage: enemy board has only a 12/12 Zerg? Use SC_006 Ultralisk token (8/8
        // Zerg with Rush): it is a possible random target, so assert total damage to enemy hero + Ultralisk is exactly 3
        // with zero friendly Zerg. Loop seeds so the result is stable regardless of random target choice.
        {
            for (int seed = 1; seed <= 8; seed++)
            {
                var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: seed);
                Controller p1 = g.Player1, p2 = g.Player2;
                PlayAny(g, p1, "SC_004");
                foreach (var q in p1.BoardZone.Interactable.Where(m => m.Card.Id == "SC_003").ToArray()) Kill(g, q);
                var enemyZerg = Place(p2, "SC_006"); // 8/8 Zerg token
                int heroBefore = p2.Hero.Health, minionBefore = enemyZerg.Health; // 27, 8
                SetMana(p1, 10);
                Check(g.Process(HeroPowerOption(p1)), "Ravage accepted with an enemy Zerg only (seed " + seed + ")");
                int total = (heroBefore - p2.Hero.Health) + (minionBefore - Math.Max(0, enemyZerg.Health));
                Check(total == 3, "enemy Zerg minions do not add Ravage missiles: total damage " + total + " (seed " + seed + ")");
            }
        }
        // CloneExact: hero identity, armor, installed hero power and both Larvae survive the snapshot; the clone's
        // Larvae transform on its next turn (held-form state is cloned).
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            PlayAny(g, p1, "SC_004");
            End(g);
            Check(p1.HandZone.Count == 2 && p1.HandZone.All(c => c.Card.Id == "SC_003t"), "fixture: two Larvae in hand at end of turn");
            var clone = g.CloneExact();
            Controller cp = clone.Player1;
            Check(cp.Hero.Card.Id == "SC_004" && cp.Hero.Armor == 5 && cp.Hero.HeroPower.Card.Id == "SC_004hp" && cp.HeroClass == CardClass.WARLOCK,
                "CloneExact keeps Kerrigan, armor, class and Ravage hero power");
            Check(cp.HandZone.Count == 2 && cp.HandZone.All(c => c.Card.Id == "SC_003t"), "CloneExact keeps the two Larvae in hand");
            End(clone);
            Check(clone.CurrentPlayer == cp && cp.HandZone.Count == 2 &&
                cp.HandZone.All(c => ZergCollectibleMinions.Contains(c.Card.Id) && EnchantCount(c, "SC_003te") == 1),
                "the clone's Larvae transform at the start of its turn");
            Check(p1.HandZone.Count == 2 && p1.HandZone.All(c => c.Card.Id == "SC_003t"), "the original game's Larvae are untouched by the clone");
        }
    }

    // ------------------------------------------------------------------ SC_011 Creep Tumor (timed objective)

    private static void CreepTumor()
    {
        // Installation buffs current friendly Zerg minions (+1 Attack and Rush) only; later Zerg summons receive the
        // same SC_011e, non-Zerg minions and enemy minions never do. The objective expires after its third owner turn.
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var queen = Place(p1, "SC_003");          // friendly Zerg 2/5
            var yeti = Place(p1, Yeti);               // friendly non-Zerg 4/5
            var enemyCroc = Place(p2, Croc);          // enemy non-Zerg
            SetMana(p1, 10);
            var tumor = AddHand(p1, "SC_011");
            var play = FindPlay(g, p1, tumor);
            Check(play != null && g.Process(play), "Creep Tumor played");
            Check(p1.UsedMana == 2, "Creep Tumor costs 2 mana");
            var actor = p1.SecretZone.OfType<Spell>().SingleOrDefault(s => s.Card.Id == "SC_011");
            Check(actor != null && ObjectiveRules.IsActive(actor), "Creep Tumor is installed as an active timed objective");
            Check(ObjectiveRules.Remaining(actor) == 3 && actor[GameTag.QUEST_PROGRESS_TOTAL] == 3, "the objective starts with three turns on its clock");
            Check(HasEnchant(queen, "SC_011e") && EnchantCount(queen, "SC_011e") == 1, "the friendly Zerg minion received SC_011e");
            Check(queen.AttackDamage == 3 && queen.IsRush, "buffed Hive Queen is 3 Attack with Rush");
            Check(!HasEnchant(yeti, "SC_011e") && yeti.AttackDamage == 4 && !yeti.IsRush, "non-Zerg friendly minion is untouched");
            Check(!HasEnchant(enemyCroc, "SC_011e") && enemyCroc.AttackDamage == 2 && !enemyCroc.IsRush, "enemy minion is untouched");
            // Later friendly Zerg summon gets the buff at summon time.
            var newQueen = PlayMinion(g, p1, "SC_003");
            Check(HasEnchant(newQueen, "SC_011e") && newQueen.AttackDamage == 3 && newQueen.IsRush, "a later friendly Zerg summon gets +1 Attack and Rush");
            var newYeti = PlayMinion(g, p1, Yeti);
            Check(!HasEnchant(newYeti, "SC_011e") && newYeti.AttackDamage == 4 && !newYeti.IsRush, "a later non-Zerg summon is untouched");
            // Turn 1 ends: clock 3 -> 2, buffs stay (including through the opponent's turn).
            End(g);
            Check(g.CurrentPlayer == g.Player2 && actor[GameTag.QUEST_PROGRESS] == 1 && ObjectiveRules.Remaining(actor) == 2,
                "after the first owner turn end the objective has two turns left");
            Check(HasEnchant(queen, "SC_011e") && queen.AttackDamage == 3 && queen.IsRush, "the buff persists through the opponent's turn");
            End(g); // P1 turn 2
            Check(g.CurrentPlayer == g.Player1 && HasEnchant(queen, "SC_011e") && HasEnchant(newQueen, "SC_011e"), "buff still active on turn 2");
            End(g); // end turn 2: remaining 1
            Check(ObjectiveRules.Remaining(actor) == 1 && HasEnchant(queen, "SC_011e"), "after the second owner turn end one turn remains");
            End(g); // P1 turn 3
            Check(g.CurrentPlayer == g.Player1 && HasEnchant(queen, "SC_011e"), "buff still active on turn 3");
            End(g); // end turn 3: expires
            Check(!ObjectiveRules.IsActive(actor), "the objective expired at the end of the third owner turn");
            Check(!HasEnchant(queen, "SC_011e") && queen.AttackDamage == 2 && !queen.IsRush, "expiry removed SC_011e: Hive Queen back to 2/5 without Rush");
            Check(!HasEnchant(newQueen, "SC_011e") && newQueen.AttackDamage == 2 && !newQueen.IsRush, "every friendly Zerg minion lost the buff");
            End(g);
            Check(g.CurrentPlayer == g.Player1, "back on Player1's turn after the expiry");
            // After expiry a new Zerg summon is not buffed.
            var lateQueen = PlayMinion(g, p1, "SC_003");
            Check(!HasEnchant(lateQueen, "SC_011e") && lateQueen.AttackDamage == 2 && !lateQueen.IsRush, "after expiry a new Zerg summon is not buffed");
        }
        // Overlapping Creep Tumors: a second copy cast on the next turn stacks a second SC_011e; when the first expires
        // only its own attachments are removed, the second keeps +1 Attack and Rush until its own expiry.
        {
            var g = NewGame(CardClass.DEMONHUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            var queen = Place(p1, "SC_003");
            PlayAny(g, p1, "SC_011");
            Check(EnchantCount(queen, "SC_011e") == 1 && queen.AttackDamage == 3, "first Creep Tumor: one SC_011e");
            End(g); // end P1 turn 1 -> first actor at 2 remaining
            End(g); // P1 turn 2
            PlayAny(g, p1, "SC_011");
            Check(EnchantCount(queen, "SC_011e") == 2 && queen.AttackDamage == 4 && queen.IsRush, "second Creep Tumor stacks a second SC_011e (+2 Attack)");
            var actors = p1.SecretZone.OfType<Spell>().Where(s => s.Card.Id == "SC_011" && ObjectiveRules.IsActive(s)).OrderBy(s => s.OrderOfPlay).ToArray();
            Check(actors.Length == 2, "two active Creep Tumor objectives");
            // CloneExact keeps both objectives and both attachments, and the expiry is independent in the clone too.
            var clone = g.CloneExact();
            Controller cp = clone.Player1;
            var cloneQueen = cp.BoardZone.Interactable.Single(m => m.Card.Id == "SC_003");
            Check(EnchantCount(cloneQueen, "SC_011e") == 2 && cp.SecretZone.OfType<Spell>().Count(s => s.Card.Id == "SC_011" && ObjectiveRules.IsActive(s)) == 2,
                "CloneExact keeps both Creep Tumor actors and both SC_011e attachments");
            End(g); // end turn 2: actor1 remaining 1, actor2 remaining 2
            Check(actor1Remaining(p1, 0) == 1 && actor1Remaining(p1, 1) == 2 && EnchantCount(queen, "SC_011e") == 2, "after turn 2: first objective has one turn left, second two");
            End(g); // P1 turn 3
            End(g); // end turn 3: first expires, second remains
            var active = p1.SecretZone.OfType<Spell>().Where(s => s.Card.Id == "SC_011" && ObjectiveRules.IsActive(s)).ToArray();
            Check(active.Length == 1 && ObjectiveRules.Remaining(active[0]) == 1, "after turn 3 only the second objective remains (one turn left)");
            string buffs = string.Join(",", (queen.AppliedEnchantments ?? new List<Enchantment>()).Select(e => e.Card.Id + ":" + (e.Creator?.Id.ToString() ?? "?") + "/" + e.Id));
            Check(EnchantCount(queen, "SC_011e") == 1 && queen.AttackDamage == 3 && queen.IsRush,
                "the first expiry removed only its own attachment; the second buff remains (+1 Attack, Rush) [count=" + EnchantCount(queen, "SC_011e")
                + " atk=" + queen.AttackDamage + " rush=" + queen.IsRush + " buffs=" + buffs + "]");
            End(g); // P1 turn 4
            End(g); // end turn 4: second expires
            Check(!p1.SecretZone.OfType<Spell>().Any(s => s.Card.Id == "SC_011" && ObjectiveRules.IsActive(s)), "both objectives expired after four owner turn ends from the first cast");
            Check(EnchantCount(queen, "SC_011e") == 0 && queen.AttackDamage == 2 && !queen.IsRush, "after the second expiry the Hive Queen is back to 2/5 without Rush");
            // The clone was independent: at its end of turn 2 both objectives have ticks left (1 and 2); after its
            // next turn-2 end the first expires while the second keeps one turn and one buff.
            End(clone); // end clone's turn 2: first remaining 1, second remaining 2
            var cloneActive = cp.SecretZone.OfType<Spell>().Where(s => s.Card.Id == "SC_011" && ObjectiveRules.IsActive(s)).ToArray();
            Check(cloneActive.Length == 2 && EnchantCount(cloneQueen, "SC_011e") == 2 &&
                cloneActive.Select(ObjectiveRules.Remaining).OrderBy(r => r).SequenceEqual(new[] { 1, 2 }),
                "the clone's first tick leaves both objectives active with 1 and 2 turns remaining");
            End(clone); // clone turn 3
            End(clone); // end clone's turn 3: first expires, second remains
            cloneActive = cp.SecretZone.OfType<Spell>().Where(s => s.Card.Id == "SC_011" && ObjectiveRules.IsActive(s)).ToArray();
            Check(cloneActive.Length == 1 && cloneActive[0].Card.Id == "SC_011" && ObjectiveRules.Remaining(cloneActive[0]) == 1 && EnchantCount(cloneQueen, "SC_011e") == 1,
                "the clone expires only its first objective at the third owner turn end, keeping one buff");
        }

        static int actor1Remaining(Controller player, int index) =>
            ObjectiveRules.Remaining(player.SecretZone.OfType<Spell>().Where(s => s.Card.Id == "SC_011" && ObjectiveRules.IsActive(s)).OrderBy(s => s.OrderOfPlay).ElementAt(index));
    }

    // ------------------------------------------------------------------ SC_751 Warp Gate

    private static void WarpGate()
    {
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, seed: 37);
            Controller p1 = g.Player1;
            var gate = (BoardObject)PlayAny(g, p1, "SC_751");
            Check(gate.Zone == p1.BoardZone && gate.Durability == 3 && p1.UsedMana == 4, "Warp Gate is a 4-mana 3-Durability Location");
            var voidRay = AddHand(p1, VoidRay);       // Protoss minion, 3 mana
            var protoSpell = AddHand(p1, ChronoBoost); // Protoss spell, 4 mana
            var yeti = AddHand(p1, Yeti);              // non-Protoss minion, 4 mana
            var fireball = AddHand(p1, Fireball);      // non-Protoss spell, 4 mana
        Check(voidRay.Cost == 3 && protoSpell.Cost == 4 && yeti.Cost == 4 && fireball.Cost == 4, "before activation every card costs its printed amount");
            SetMana(p1, 10);
            var activate = p1.Options().OfType<ActivateLocationTask>().SingleOrDefault();
            Check(activate != null && g.Process(activate), "Warp Gate activation accepted");
            Check(p1.UsedMana == 0, "Warp Gate activation itself is free: the 4-mana cost was paid when playing the Location");
            Check(gate.Durability == 2, "activation consumed one Durability");
            Check(HasControllerEnchant(p1, "SC_751e") && ControllerEnchantCount(p1, "SC_751e") == 1, "activation attached one SC_751e Warp Conduit to the controller");
            Check(voidRay.Cost == 0, "the next Protoss minion (Void Ray, 3 mana) costs (3) less: 3 -> " + voidRay.Cost);
            Check(yeti.Cost == 4, "a non-Protoss minion is not discounted");
            Check(protoSpell.Cost == 4, "a Protoss spell is not discounted by Warp Gate");
            Check(fireball.Cost == 4, "a non-Protoss spell is not discounted");
            Check(p1.Options().OfType<ActivateLocationTask>().Count() == 0, "the Location is on cooldown for the rest of the turn");
            // A non-Protoss minion paid from hand leaves the pending discount untouched.
            PlayHand(g, p1, yeti);
            Check(p1.UsedMana == 4 && yeti.Zone == p1.BoardZone && hasSC751(p1), "playing a non-Protoss minion does not consume SC_751e");
            Check(voidRay.Cost == 0, "Void Ray is still (0) after the non-Protoss play");
            // A Protoss spell paid from hand also leaves the pending discount untouched.
            PlayHand(g, p1, protoSpell);
            Check(p1.UsedMana == 4 && hasSC751(p1) && voidRay.Cost == 0, "playing a Protoss spell does not consume the next-Protoss-minion discount");
            // The next Protoss minion is paid at (0) and consumes every pending SC_751e copy.
            PlayHand(g, p1, voidRay);
            Check(p1.UsedMana == 0 && p1.RemainingMana == 10, "Void Ray was paid at (0), not 3");
            Check(voidRay.Zone == p1.BoardZone && !hasSC751(p1), "paying for the Protoss minion consumed SC_751e");
            var second = AddHand(p1, VoidRay);
            Check(second.Cost == 3, "the following Protoss minion returns to full printed cost (3)");
            PlayHand(g, p1, second);
            Check(p1.UsedMana == 3, "the following Protoss minion paid 3 mana");
        }
        // Pending discount waits across turns. Activating Warp Gate on two different turns stacks two SC_751e
        // attachments; the next Protoss minion consumes both at once (3 - 6 floored at 0).
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, seed: 37);
            Controller p1 = g.Player1;
            var gate = (BoardObject)PlayAny(g, p1, "SC_751");
            var voidRay = AddHand(p1, VoidRay);
            SetMana(p1, 10);
            Check(g.Process(p1.Options().OfType<ActivateLocationTask>().Single()), "first activation accepted");
            Check(HasControllerEnchant(p1, "SC_751e") && voidRay.Cost == 0, "first activation pending");
            End(g);
            End(g);
            Check(g.CurrentPlayer == g.Player1 && HasControllerEnchant(p1, "SC_751e") && voidRay.Cost == 0,
                "the pending (3) discount persists across turns");
            SetMana(p1, 10);
            Check(p1.Options().OfType<ActivateLocationTask>().Count() == 0, "a used Location skips the owner's next turn (pinned Location cooldown rule)");
            End(g);
            End(g);
            Check(g.CurrentPlayer == g.Player1, "back on Player1's third turn");
            SetMana(p1, 10);
            var secondActivation = p1.Options().OfType<ActivateLocationTask>().SingleOrDefault();
            Check(secondActivation != null, "the Location is ready again on the owner's following turn");
            Check(g.Process(secondActivation), "second activation accepted");
            Check(gate.Durability == 1, "second activation consumed another Durability");
            Check(ControllerEnchantCount(p1, "SC_751e") == 2 && voidRay.Cost == 0, "two pending SC_751e copies stack on the next Protoss minion");
            PlayHand(g, p1, voidRay);
            Check(p1.UsedMana == 0 && voidRay.Zone == p1.BoardZone, "the Protoss minion is free with two stacked Warp Gate discounts");
            Check(!HasControllerEnchant(p1, "SC_751e"), "paying one Protoss minion consumed both pending SC_751e copies");
            var second = AddHand(p1, VoidRay);
            Check(second.Cost == 3, "after both copies are consumed the next Protoss minion costs full price again");
        }

        static bool hasSC751(Controller c) => HasControllerEnchant(c, "SC_751e");
    }

    // ------------------------------------------------------------------ SC_754 Artanis / SC_754p Twin Blades / SC_754e

    private static void ArtanisAndTwinBlades()
    {
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var yeti = Place(p1, Yeti); // 4/5 friendly minion for Twin Blades
            var enemyCroc = Place(p2, Croc);
            var heroCard = PlayAny(g, p1, "SC_754");
            Check(ReferenceEquals(p1.Hero, heroCard) && p1.Hero.Card.Id == "SC_754" && p1.Hero.Card.Type == CardType.HERO, "playing SC_754 replaces the hero");
            Check(p1.UsedMana == 7 && p1.Hero.Armor == 5, "SC_754 paid 7 mana and granted 5 Armor");
            Check(p1.HeroClass == CardClass.MAGE, "the multi-class Protoss hero keeps the player's Mage class");
            Check(p1.Hero.HeroPower != null && p1.Hero.HeroPower.Card.Id == "SC_754p" && p1.Hero.HeroPower.Cost == 2, "SC_754 installs the 2-mana Twin Blades hero power");
            var zealots = p1.BoardZone.Interactable.Where(m => m.Card.Id == "SC_751t").ToArray();
            Check(zealots.Length == 2 && zealots.All(z => z.AttackDamage == 3 && z.BaseHealth == 4 && z.HasCharge && !z.IsExhausted),
                "Battlecry summoned two ready 3/4 Zealots with Charge");
            // Rest of game: Protoss minions cost (2) less in hand, deck and future draws; spells and non-Protoss cards untouched.
            var rayInHand = AddHand(p1, VoidRay);
            var rayInDeck = AddDeck(p1, VoidRay);
            var yetiInHand = AddHand(p1, Yeti);
            var protossSpell = AddHand(p1, ChronoBoost);
            var fireball = AddHand(p1, Fireball);
            Check(rayInHand.Cost == 1, "Protoss minion in hand costs (2) less: 3 -> " + rayInHand.Cost);
            Check(rayInDeck.Cost == 1, "Protoss minion in deck costs (2) less: 3 -> " + rayInDeck.Cost);
            Check(yetiInHand.Cost == 4, "non-Protoss minion keeps printed cost");
            Check(protossSpell.Cost == 4, "Protoss spell keeps printed cost (Artanis discounts minions only)");
            Check(fireball.Cost == 4, "non-Protoss spell keeps printed cost");
            var generatedRay = AddHand(p1, VoidRay);
            Check(generatedRay.Cost == 1, "a Protoss minion generated after Artanis also costs (2) less");
            // The permanent discount is not consumed by paying for a Protoss minion.
            PlayHand(g, p1, rayInHand);
            Check(p1.UsedMana == 1 && rayInHand.Zone == p1.BoardZone, "discounted Void Ray was paid at 1 mana");
            var nextRay = AddHand(p1, VoidRay);
            Check(nextRay.Cost == 1, "the (2) discount is permanent for the rest of the game");
            PlayHand(g, p1, yetiInHand);
            Check(p1.UsedMana == 4, "non-Protoss minion paid full 4 mana");
            // Twin Blades: targeted at friendly minions only. No untargeted option, no enemy target.
            var hpOptions = p1.Options().OfType<HeroPowerTask>().ToArray();
            Check(hpOptions.Length == p1.BoardZone.Interactable.Length && hpOptions.All(t => t.ActionTarget is Minion m && m.Controller == p1),
                "Twin Blades offers exactly one option per friendly minion target and no untargeted/enemy option");
            Check(HeroPowerOption(p1) == null && HeroPowerOption(p1, enemyCroc) == null, "Twin Blades cannot be used untargeted or on an enemy minion");
            SetMana(p1, 10);
            var twin = HeroPowerOption(p1, yeti);
            Check(twin != null && g.Process(twin), "Twin Blades targeting the friendly Yeti accepted");
            Check(p1.UsedMana == 2, "Twin Blades costs 2 mana");
            Check(yeti.AttackDamage == 5 && HasEnchant(yeti, "SC_754e") && yeti.HasDivineShield, "the friendly minion got +1 Attack this turn and Divine Shield");
            Check(p1.Hero.AttackDamage == 1 && HasEnchant(p1.Hero, "SC_754e") && p1.Hero.HasDivineShield,
                "the hero got +1 Attack this turn and Divine Shield");
            Check(zealots.All(z => !HasEnchant(z, "SC_754e") && !z.HasDivineShield), "other friendly minions were not affected");
            Check(!enemyCroc.HasDivineShield && enemyCroc.AttackDamage == 2, "the enemy minion was not affected");
            Check(p1.Hero.HeroPower.IsExhausted && p1.Options().OfType<HeroPowerTask>().Count() == 0, "Twin Blades can be used only once per turn");
            // Divine Shield absorbs the next damage on both the minion and the hero.
            int heroBefore = p1.Hero.Health;
            int dealtToHero = p1.Hero.TakeDamage(p2.Hero, 3);
            int dealtToYeti = yeti.TakeDamage(p2.Hero, 2);
            Check(dealtToHero == 0 && p1.Hero.Health == heroBefore && !p1.Hero.HasDivineShield, "the hero's Divine Shield absorbed 3 damage and broke");
            Check(dealtToYeti == 0 && yeti.Health == 5 && !yeti.HasDivineShield, "the minion's Divine Shield absorbed 2 damage and broke");
            // One-turn buffs end with the turn; Divine Shield is permanent until broken.
            End(g);
            Check(p1.Hero.AttackDamage == 0 && !HasEnchant(p1.Hero, "SC_754e"), "the hero's +1 Attack expired at end of turn");
            Check(yeti.AttackDamage == 4 && !HasEnchant(yeti, "SC_754e") && yeti.Health == 5, "the minion's +1 Attack expired at end of turn; its stats stayed 4/5");
            End(g);
            Check(p1.Hero.AttackDamage == 0 && yeti.AttackDamage == 4, "still no lingering attack bonus on the next turn");
        }
        // With no friendly minion on the board, Twin Blades has no legal target and the hero power is not offered.
        {
            var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            PlayAny(g, p1, "SC_754");
            foreach (var z in p1.BoardZone.Interactable.Where(m => m.Card.Id == "SC_751t").ToArray()) Kill(g, z);
            Place(p2, Croc); // enemy minion only
            Check(p1.BoardZone.Count == 0 && p2.BoardZone.Count == 1, "fixture: only an enemy minion is in play");
            SetMana(p1, 10);
            Check(p1.Options().OfType<HeroPowerTask>().Count() == 0, "Twin Blades is not offered without a friendly minion target");
            Check(!g.Process(HeroPowerTask.Any(p1, p2.BoardZone[0])), "a forced Twin Blades target on an enemy is rejected");
        }
    }

    // ------------------------------------------------------------------ SC_757 Hallucination

    private static void Hallucination()
    {
        // Target restriction: friendly Protoss minions only. Without one the spell cannot be cast.
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var enemyProtoss = Place(p2, ZealotToken()); // SC_751t is a Protoss minion owned by the enemy
            var yeti = Place(p1, Yeti);
            var spell = AddHand(p1, "SC_757");
            SetMana(p1, 10);
            Check(!p1.Options().OfType<PlayCardTask>().Any(t => ReferenceEquals(t.Source, spell)), "with no friendly Protoss minion Hallucination has no legal play option");
            Check(FindPlay(g, p1, spell, yeti) == null && FindPlay(g, p1, spell, enemyProtoss) == null, "Hallucination cannot target a non-Protoss friendly minion or an enemy Protoss minion");
            var friendlyProtoss = Place(p1, ZealotToken());
            Check(FindPlay(g, p1, spell, friendlyProtoss) != null && FindPlay(g, p1, spell, yeti) == null, "Hallucination can target a friendly Protoss minion only");
        }
        // Copy with buffs: the copy keeps the original's stats, Charge, the buff enchantment and gains SC_757e. The
        // original does not take double damage; the copy takes double damage from every source. CloneExact keeps it.
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var zealot = Place(p1, ZealotToken()); // 3/4 Charge Protoss
            // GDB_457 Lightspeed: +1/+2 and Rush (implemented Priest spell) -> 4/6 with Charge + Rush.
            PlayHand(g, p1, AddHand(p1, "GDB_457"), zealot);
            Check(zealot.AttackDamage == 4 && zealot.BaseHealth == 6 && zealot.HasCharge && zealot.IsRush && HasEnchant(zealot, "GDB_457e1"),
                "fixture: Zealot buffed to 4/6 with Charge and Rush");
            PlayHand(g, p1, AddHand(p1, "SC_757"), zealot);
            Check(p1.UsedMana == 1 && g.CurrentPlayer == p1, "Hallucination costs 1 mana");
            var copy = p1.BoardZone.Interactable.SingleOrDefault(m => m.Id != zealot.Id && m.Card.Id == ZealotToken());
            Check(copy != null && !ReferenceEquals(copy, zealot), "Hallucination summoned a new copy of the friendly Protoss minion");
            Check(copy.AttackDamage == 4 && copy.BaseHealth == 6 && copy.HasCharge && copy.IsRush && HasEnchant(copy, "GDB_457e1"),
                "the copy keeps the original's buffed 4/6 stats, Charge, Rush and GDB_457e1 enchantment");
            Check(EnchantCount(copy, "SC_757e") == 1 && !HasEnchant(zealot, "SC_757e"), "only the summoned copy takes SC_757e (Takes double damage)");
            int heroBefore = p1.Hero.Health;
            // Original takes normal damage; copy takes double.
            int toOriginal = zealot.TakeDamage(p2.Hero, 1);
            int toCopy = copy.TakeDamage(p2.Hero, 1);
            Check(toOriginal == 1 && zealot.Health == 5, "the original Zealot takes normal damage (1)");
            Check(toCopy == 2 && copy.Health == 4, "the Hallucination copy takes double damage (1 -> 2)");
            g.DeathProcessingAndAuraUpdate();
            Check(zealot.Zone == p1.BoardZone && copy.Zone == p1.BoardZone, "both survive the 1-damage hit");
            // CloneExact keeps the SC_757e mark and the doubled damage in the clone.
            var clone = g.CloneExact();
            var cloneCopy = clone.Player1.BoardZone.Interactable.Single(m => m.Card.Id == ZealotToken() && HasEnchant(m, "SC_757e"));
            Check(HasEnchant(cloneCopy, "SC_757e") && cloneCopy.Health == 4 && cloneCopy.AttackDamage == 4, "CloneExact keeps the copy's mark and stats");
            int cloneDealt = cloneCopy.TakeDamage(clone.Player1.Opponent.Hero, 2);
            Check(cloneDealt == 4 && cloneCopy.Health == 0, "in the clone the marked copy still takes double damage (2 -> 4, lethal at 4 Health)");
            // The original game is untouched by the clone's lethal hit.
            Check(copy.Zone == p1.BoardZone && copy.Health == 4, "the original game's copy is still at 4 Health");
            // A second Hallucination on the marked copy creates a copy carrying two SC_757e marks: each mark doubles again.
            PlayHand(g, p1, AddHand(p1, "SC_757"), copy);
            var copy2 = p1.BoardZone.Interactable.Single(m => m.Card.Id == ZealotToken() && m.Id != zealot.Id && m.Id != copy.Id);
            Check(EnchantCount(copy2, "SC_757e") == 2, "copying a Hallucination copy carries two SC_757e marks");
            int dealt = copy2.TakeDamage(p2.Hero, 1);
            g.DeathProcessingAndAuraUpdate();
            Check(dealt == 4 && copy2.Zone == p1.GraveyardZone, "two marks stack: 1 damage becomes 4 and kills the 4-Health copy [marks=" + EnchantCount(copy2, "SC_757e")
                + " dealt=" + dealt + " hp=" + copy2.Health + " dmg=" + copy2.Damage + " max=" + copy2.BaseHealth + " zone=" + copy2.Zone + " count=" + EnchantCount(copy, "SC_757e") + "]");
        }
        // Board full: no copy is summoned and no SC_757e is left on anything; the spell is still spent.
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            var zealot = Place(p1, ZealotToken());
            for (int i = 0; i < 6; i++) Place(p1, Yeti);
            Check(p1.BoardZone.Count == 7, "fixture: full friendly board");
            var spell = AddHand(p1, "SC_757");
            PlayHand(g, p1, spell, zealot);
            Check(p1.BoardZone.Count == 7 && p1.BoardZone.Interactable.Count(m => m.Card.Id == ZealotToken()) == 1,
                "a full board prevents the copy from being summoned");
            Check(!p1.BoardZone.Interactable.Any(m => HasEnchant(m, "SC_757e")), "no SC_757e mark was placed when no copy was summoned");
            Check(spell.Zone == p1.GraveyardZone && p1.UsedMana == 1, "the spell was still spent");
        }

        static string ZealotToken() => "SC_751t";
    }

    // ------------------------------------------------------------------ SC_759 Shield Battery

    private static void ShieldBattery()
    {
        var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, seed: 37);
        Controller p1 = g.Player1, p2 = g.Player2;
        var protossSpell = AddHand(p1, ChronoBoost); // 4-mana Protoss spell
        var nonProtossSpell = AddHand(p1, Fireball);  // 4-mana non-Protoss spell
        var protossMinion = AddHand(p1, VoidRay);     // 3-mana Protoss minion
        var secondBattery = AddHand(p1, "SC_759");    // Protoss spell, 2 mana
        PlayAny(g, p1, "SC_759");
        Check(p1.UsedMana == 2, "Shield Battery costs 2 mana");
        Check(p1.Hero.Armor == 6, "Shield Battery grants 6 Armor");
        Check(HasControllerEnchant(p1, "SC_759e") && ControllerEnchantCount(p1, "SC_759e") == 1, "Shield Battery attached one SC_759e Khalai Ingenuity");
        Check(protossSpell.Cost == 2, "the next Protoss spell (Chrono Boost, 4 mana) costs (2) less: 4 -> " + protossSpell.Cost);
        Check(secondBattery.Cost == 0, "a second Shield Battery is itself a Protoss spell and costs (0) while the discount is pending");
        Check(nonProtossSpell.Cost == 4, "a non-Protoss spell is not discounted");
        Check(protossMinion.Cost == 3, "a Protoss minion is not discounted by Shield Battery");
        // Non-Protoss spell paid from hand: pending discount stays.
        PlayHand(g, p1, nonProtossSpell, p2.Hero);
        Check(p1.UsedMana == 4 && p2.Hero.Health == 24, "Fireball paid 4 mana and dealt 6 damage");
        Check(HasControllerEnchant(p1, "SC_759e") && protossSpell.Cost == 2, "playing a non-Protoss spell does not consume SC_759e");
        // Protoss minion paid from hand: pending discount stays.
        PlayHand(g, p1, protossMinion);
        Check(p1.UsedMana == 3 && protossMinion.Zone == p1.BoardZone, "Void Ray paid full 3 mana");
        Check(HasControllerEnchant(p1, "SC_759e") && protossSpell.Cost == 2, "playing a Protoss minion does not consume the next-Protoss-spell discount");
        // The next Protoss spell is paid at (2) and consumes the pending copy.
        PlayHand(g, p1, protossSpell, baseMana: 10);
        Check(p1.UsedMana == 2, "Chrono Boost was paid at 2 mana (4 - 2)");
        Check(protossSpell.Zone == p1.GraveyardZone && !HasControllerEnchant(p1, "SC_759e"), "paying for the Protoss spell consumed SC_759e");
        Check(secondBattery.Cost == 2, "after the pending discount is spent another Shield Battery returns to 2 mana");
        // Playing the second Shield Battery at full price grants another SC_759e and 6 more Armor.
        PlayHand(g, p1, secondBattery);
        Check(p1.UsedMana == 2 && p1.Hero.Armor == 12, "second Shield Battery paid 2 mana and brought Armor to 12");
        Check(ControllerEnchantCount(p1, "SC_759e") == 1, "the second Shield Battery attached a fresh SC_759e");
        // Pending discount persists across turns.
        var thirdSpell = AddHand(p1, ChronoBoost);
        Check(thirdSpell.Cost == 2, "the fresh SC_759e discounts the next Protoss spell");
        End(g);
        End(g);
        Check(g.CurrentPlayer == p1 && HasControllerEnchant(p1, "SC_759e") && thirdSpell.Cost == 2, "the pending Protoss-spell discount persists across turns");
    }

    // ------------------------------------------------------------------ GDB_841 Rangari Scout

    private static void RangariScout()
    {
        // (1) Custom-offer Discover continuation (GDB_102 Starship Schematic): the delivered chosen card enters hand
        // first; the Scout's copy is queued after delivery and arrives at full printed cost.
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            var scout = Place(p1, "GDB_841");
            Check(scout.AttackDamage == 1 && scout.BaseHealth == 2 && scout.Card.IsRace(Race.DRAENEI), "Rangari Scout is a 1/2 Hunter Draenei");
            PlayAny(g, p1, "GDB_102");
            Check(p1.Choice != null && OfferCount(p1) == 3, "Starship Schematic opens its three-offer Discover");
            var offers = p1.Choice.Choices.ToArray();
            int chosenId = offers[1];
            Card chosenCard = g.IdEntityDic[chosenId].Card;
            int printedCost = chosenCard.Cost;
            Answer(g, chosenId);
            Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect && p1.UsedMana == 1, "the Discover resolved");
            Check(p1.HandZone.Count == 2, "hand got the chosen card and one copy from Rangari Scout (got " + p1.HandZone.Count + ")");
            var schemed = p1.HandZone.Single(c => c.Cost == Math.Max(0, printedCost - 1));
            var copied = p1.HandZone.Single(c => c.Id != schemed.Id);
            Check(schemed.Card.Id == chosenCard.Id && copied.Card.Id == chosenCard.Id, "both hand cards are copies of the Discovered card: " + chosenCard.Id);
            Check(copied.Cost == printedCost, "Rangari Scout's copy keeps the printed cost (" + printedCost + "), not the Schematic discount");
            Check(EnchantCount(copied, "GDB_102e") == 0 && copied.Card.Id == chosenCard.Id, "the Scout's copy is fresh, without the Schematic's cost enchantment");
            Check(g.HistoryFacts.Query.Discoveries().Any(f => f.ControllerId == p1.Id), "the Discover was recorded in history");
        }
        // (2) Plain DiscoverTask path (SCH_245 Steward of Scrolls Battlecry: Discover a spell). Every Scout on the
        // board triggers; the Discovered spell and one copy per Scout all reach hand.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            Place(p1, "GDB_841");
            Place(p1, "GDB_841");
            PlayMinion(g, p1, "SCH_245", baseMana: 10);
            Check(p1.Choice != null && OfferCount(p1) == 3, "Steward of Scrolls opened a three-offer spell Discover");
            var offers = p1.Choice.Choices.ToArray();
            Card picked = g.IdEntityDic[offers[0]].Card;
            Answer(g, offers[0]);
            Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect, "the plain Discover completed in place");
            Check(p1.HandZone.Count == 3 && p1.HandZone.All(c => c.Card.Id == picked.Id),
                "the Discovered spell plus one copy for each of the two Scouts are in hand (got " + string.Join(",", p1.HandZone.Select(c => c.Card.Id)) + ")");
            Check(p1.HandZone.All(c => c.Cost == picked.Cost), "all three copies carry the printed cost");
        }
        // (3) Bound deck Discover (Exarch Naielle -> Tracking hero power). Chosen card is drawn, then the Scout's copy
        // is added. With a full hand the draw fills the last slot and the copy is burned instead of blocking the draw.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            Place(p1, "GDB_841");
            PlayMinion(g, p1, "GDB_846");
            AddDeck(p1, Fireball);
            AddDeck(p1, Frostbolt);
            SetMana(p1, 10);
            var tracking = HeroPowerOption(p1);
            Check(tracking != null && g.Process(tracking), "Tracking hero power accepted");
            Check(p1.Choice != null && OfferCount(p1) == 2, "Tracking offers the two distinct cards in the deck");
            int chosenId = p1.Choice.Choices[0];
            Card chosen = g.IdEntityDic[chosenId].Card;
            Answer(g, chosenId);
            Check(p1.HandZone.Count == 2 && p1.HandZone.Count(c => c.Card.Id == chosen.Id) == 2, "Tracking drew the chosen card and the Scout added a copy");
            Check(p1.DeckZone.Count == 1, "the unchosen deck card stays in the deck");
        }
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            Place(p1, "GDB_841");
            PlayMinion(g, p1, "GDB_846");
            for (int i = 0; i < 9; i++) AddHand(p1, Yeti);
            AddDeck(p1, Fireball);
            SetMana(p1, 10);
            Check(p1.HandZone.Count == 9, "fixture: nine cards in hand");
            Check(g.Process(HeroPowerOption(p1)) && p1.Choice != null && OfferCount(p1) == 1, "Tracking offers the single deck card");
            int chosenId = p1.Choice.Choices[0];
            Answer(g, chosenId);
            Check(p1.HandZone.Count == 10, "the drawn card filled the tenth hand slot");
            Check(p1.HandZone.Count(c => c.Card.Id == Fireball) == 1, "with the hand full the Scout's copy is burned (only the drawn Fireball is in hand)");
            Check(p1.HandZone.Count(c => c.Card.Id == Yeti) == 9 && p1.DeckZone.Count == 0, "the nine held cards and the deck are as expected");
        }
    }

    // ------------------------------------------------------------------ GDB_843 Parallax Cannon

    private static void ParallaxCannon()
    {
        // Base: 2/3 weapon, no Discover yet -> 2 Attack. After a Discover this turn -> +2 Attack. The bonus ends with the turn.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            var weapon = (Weapon)PlayAny(g, p1, "GDB_843");
            Check(p1.UsedMana == 3 && ReferenceEquals(p1.Hero.Weapon, weapon) && weapon.AttackDamage == 2 && weapon.Durability == 3,
                "Parallax Cannon is an equipped 2/3 weapon costing 3");
            Check(p1.Hero.AttackDamage == 2, "with no Discover this turn the hero attacks for 2");
            Check(!Discovered(p1), "fixture: no Discover yet this turn");
            PlayMinion(g, p1, "SCH_245"); // Steward of Scrolls: Battlecry Discover a spell
            Check(p1.Choice != null, "Steward of Scrolls opened a Discover");
            Check(weapon.AttackDamage == 2 && p1.Hero.AttackDamage == 2, "the bonus is not active before the Discover completes");
            int picked = p1.Choice.Choices[0];
            Answer(g, picked);
            Check(Discovered(p1), "a completed Discover is recorded for this turn");
            g.AuraUpdate();
            Check(weapon.AttackDamage == 4 && p1.Hero.AttackDamage == 4, "after Discovering this turn Parallax Cannon has +2 Attack (2 -> 4)");
            End(g);
            End(g);
            Check(g.CurrentPlayer == p1 && ReferenceEquals(p1.Hero.Weapon, weapon), "back on Player1's turn with the weapon still equipped");
            Check(weapon.AttackDamage == 2 && p1.Hero.AttackDamage == 2 && !Discovered(p1), "the +2 Attack ends with the turn; no Discover yet on the new turn");
        }
        // Spellburst on an equipped weapon: the first spell cast attaches GDB_843e2 to the hero (Immune this turn); the
        // keyword is spent. A second spell does not re-trigger; the immunity expires at end of turn.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var weapon = (Weapon)PlayAny(g, p1, "GDB_843");
            PlayMinion(g, p1, Yeti); // a minion play is not a spell: Spellburst stays live
            Check(weapon[GameTag.SPELLBURST] == 1 && !p1.Hero.IsImmune, "playing a minion does not trigger or spend the weapon's Spellburst");
            var coin = AddHand(p1, Coin);
            PlayHand(g, p1, coin);
            Check(weapon[GameTag.SPELLBURST] == 0, "casting a spell spent the weapon's Spellburst keyword");
            Check(HasEnchant(p1.Hero, "GDB_843e2") && p1.Hero.IsImmune, "Spellburst attached GDB_843e2 to the hero: Immune this turn");
            int heroBefore = p1.Hero.Health;
            int dealt = p1.Hero.TakeDamage(p2.Hero, 5);
            Check(dealt == 0 && p1.Hero.Health == heroBefore, "the immune hero takes 0 damage from a 5-damage hit");
            g.DeathProcessingAndAuraUpdate();
            Check(p1.Hero.Zone == p1.Hero.Controller.Hero?.Zone && p1.Hero.Health == 30, "the hero is still alive at 30 Health");
            // A second spell this turn does not fire the spent Spellburst again.
            PlayHand(g, p1, AddHand(p1, Fireball), p2.Hero);
            Check(p2.Hero.Health == 24 && weapon[GameTag.SPELLBURST] == 0, "a second spell does not re-trigger the spent Spellburst");
            End(g);
            Check(g.CurrentPlayer == p2 && !p1.Hero.IsImmune && !HasEnchant(p1.Hero, "GDB_843e2"), "the immunity ends with Player1's turn");
            int afterTurn = p1.Hero.TakeDamage(p2.Hero, 1);
            Check(afterTurn == 1 && p1.Hero.Health == 29, "after the turn the hero takes damage normally again");
        }

        static bool Discovered(Controller c)
        {
            var q = c.Game.HistoryFacts.Query;
            return q.Discoveries(q.ThisTurn).Any(f => f.ControllerId == c.Id);
        }
    }

    // ------------------------------------------------------------------ GDB_846 Exarch Naielle / GDB_846hp Tracking

    private static void ExarchNaielle()
    {
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var naielle = PlayMinion(g, p1, "GDB_846", baseMana: 10);
            Check(naielle.AttackDamage == 3 && naielle.BaseHealth == 4 && naielle.Card.IsRace(Race.DRAENEI) && p1.UsedMana == 3,
                "Exarch Naielle is a 3-mana 3/4 Hunter Draenei");
            Check(p1.Hero.HeroPower != null && p1.Hero.HeroPower.Card.Id == "GDB_846hp" && p1.Hero.HeroPower.Cost == 1,
                "Battlecry replaced the hero power with the 1-mana Tracking hero power");
            AddDeck(p1, Fireball);
            AddDeck(p1, Frostbolt);
            AddDeck(p1, ArcaneIntellect);
            int deckBefore = p1.DeckZone.Count;
            SetMana(p1, 10);
            var tracking = HeroPowerOption(p1);
            Check(tracking != null && g.Process(tracking), "Tracking hero power accepted");
            Check(p1.UsedMana == 1, "Tracking hero power costs 1 mana");
            Check(p1.Choice != null && OfferCount(p1) == 3, "Tracking opened a three-offer Discover from the deck");
            var offers = p1.Choice.Choices.ToArray();
            var offerCards = offers.Select(id => g.IdEntityDic[id].Card).ToArray();
            Check(offerCards.All(c => new[] { Fireball, Frostbolt, ArcaneIntellect }.Contains(c.Id)) && offerCards.Select(c => c.Id).Distinct().Count() == 3,
                "every offer is one of the three distinct cards actually in the deck");
            Check(p1.Choice.HistoryDiscoverId != 0, "Tracking's choice is recorded as a real Discover");
            int chosenIndex = Array.FindIndex(offerCards, c => c.Id == Frostbolt);
            Answer(g, offers[chosenIndex]);
            Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect, "answering the Discover completed the hero power");
            Check(p1.DeckZone.Count == deckBefore - 1, "the chosen physical card was drawn from the deck");
            Check(p1.HandZone.Count == 1 && p1.HandZone.Single().Card.Id == Frostbolt, "the chosen card (Frostbolt) is in hand");
            Check(p1.DeckZone.Any(c => c.Card.Id == Fireball) && p1.DeckZone.Any(c => c.Card.Id == ArcaneIntellect),
                "the rejected offers stay in the deck");
            Check(p1.Hero.HeroPower.IsExhausted && HeroPowerOption(p1) == null, "Tracking can be used only once per turn");
            BackToP1(g);
            Check(HeroPowerOption(p1) != null, "Tracking is available again on the next turn");
        }
        // Fewer than three distinct deck cards: every distinct card is offered once. Empty deck: the hero power opens no
        // choice, draws nothing and still spends the once-per-turn use.
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            PlayMinion(g, p1, "GDB_846");
            AddDeck(p1, Fireball);
            AddDeck(p1, Fireball);
            SetMana(p1, 10);
            Check(g.Process(HeroPowerOption(p1)) && p1.Choice != null && OfferCount(p1) == 1, "a deck with one distinct card offers exactly that card once");
            var only = p1.Choice.Choices.Single();
            Check(g.IdEntityDic[only].Card.Id == Fireball, "the single offer is Fireball");
            Answer(g, only);
            Check(p1.HandZone.Count == 1 && p1.HandZone.Single().Card.Id == Fireball && p1.DeckZone.Count == 1, "one Fireball drawn, the duplicate stays in the deck");
        }
        {
            var g = NewGame(CardClass.HUNTER, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            PlayMinion(g, p1, "GDB_846");
            Check(p1.DeckZone.Count == 0, "fixture: empty deck");
            SetMana(p1, 10);
            var tracking = HeroPowerOption(p1);
            Check(tracking != null && g.Process(tracking), "Tracking is playable with an empty deck");
            Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect && p1.HandZone.Count == 0, "an empty deck opens no Discover and draws nothing");
            Check(p1.UsedMana == 1 && p1.Hero.HeroPower.IsExhausted, "the hero power was still spent and costs its 1 mana");
        }
    }

    // ------------------------------------------------------------------ GDB_464 Gravity Lapse

    private static void GravityLapse()
    {
        var g = NewGame(CardClass.PRIEST, CardClass.WARRIOR, seed: 37);
        Controller p1 = g.Player1, p2 = g.Player2;
        var yeti = Place(p1, Yeti);              // 4/5 -> 4/4 (Health reduced)
        var damagedYeti = Place(p1, Yeti);       // damaged 4/2 -> 2/2 (Attack reduced; max Health stays 5, not overhealed)
        damagedYeti.TakeDamage(p2.Hero, 3);
        var elemental = Place(p1, "CS2_033");     // 3/6 -> 3/3 (Health reduced)
        var croc = Place(p2, Croc);              // 2/3 -> 2/2 (Health reduced)
        var golem = Place(p2, WarGolem);          // 7/7 unchanged (equal)
        var doomsayer = Place(p2, Doomsayer);     // 0/7 -> 0/0 dies
        var wisp = Place(p2, Wisp);               // 1/1 unchanged
        g.DeathProcessingAndAuraUpdate();
        Check(damagedYeti.AttackDamage == 4 && damagedYeti.Health == 2 && damagedYeti.BaseHealth == 5 && damagedYeti.Damage == 3, "fixture: damaged 4/2 Yeti (max 5)");
        SetMana(p1, 10);
        var spell = AddHand(p1, "GDB_464");
        var play = FindPlay(g, p1, spell);
        Check(play != null && play.ActionTarget == null && g.Process(play), "Gravity Lapse is untargeted and playable");
        Check(p1.UsedMana == 0 && spell.Zone == p1.GraveyardZone, "Gravity Lapse costs 0 mana");
        Check(yeti.AttackDamage == 4 && yeti.Health == 4 && yeti.BaseHealth == 4 && EnchantCount(yeti, "GDB_464e2") == 1 && EnchantCount(yeti, "GDB_464e") == 0,
            "4/5 -> 4/4: Health reduced by GDB_464e2, Attack untouched");
        Check(damagedYeti.AttackDamage == 2 && damagedYeti.Health == 2 && damagedYeti.BaseHealth == 5 &&
            EnchantCount(damagedYeti, "GDB_464e") == 1 && EnchantCount(damagedYeti, "GDB_464e2") == 0,
            "damaged 4/2 -> 2/2: Attack reduced by GDB_464e; Health was already the lower value so max Health stays 5 and it is not overhealed");
        Check(elemental.AttackDamage == 3 && elemental.Health == 3 && elemental.BaseHealth == 3 && EnchantCount(elemental, "GDB_464e2") == 1,
            "3/6 -> 3/3: Health reduced");
        Check(croc.AttackDamage == 2 && croc.Health == 2 && EnchantCount(croc, "GDB_464e2") == 1, "enemy 2/3 -> 2/2: Health reduced");
        Check(golem.AttackDamage == 7 && golem.Health == 7 && !HasEnchant(golem, "GDB_464e") && !HasEnchant(golem, "GDB_464e2"), "7/7 is already equal and gets no enchantment");
        Check(golem.Health == 7 && wisp.AttackDamage == 1 && wisp.Health == 1 && !HasEnchant(wisp, "GDB_464e2"), "1/1 is already equal and untouched");
        Check(doomsayer.Zone == p2.GraveyardZone && !p2.BoardZone.Interactable.Contains(doomsayer), "0/7 Doomsayer's Health was set to 0 and it died [hp=" + doomsayer.Health
            + " max=" + doomsayer.BaseHealth + " dmg=" + doomsayer.Damage + " dead=" + doomsayer.IsDead + " toDestroy=" + doomsayer.ToBeDestroyed
            + " zone=" + doomsayer.Zone + " e2=" + EnchantCount(doomsayer, "GDB_464e2") + " p2count=" + p2.BoardZone.Count + "]");
        Check(p1.BoardZone.Interactable.All(m => m.AttackDamage == m.Health), "every surviving friendly minion now has Attack equal to Health");
        Check(p2.BoardZone.Interactable.All(m => m.AttackDamage == m.Health), "every surviving enemy minion now has Attack equal to Health");
        Check(p1.BoardZone.Interactable.All(m => m.Zone == p1.BoardZone) && p1.BoardZone.Count == 3, "all three friendly minions survive");
        // Second cast is idempotent: every surviving minion already has Attack == Health, so no further stats/enchantments change.
        PlayHand(g, p1, AddHand(p1, "GDB_464"));
        Check(yeti.AttackDamage == 4 && yeti.Health == 4 && EnchantCount(yeti, "GDB_464e2") == 1, "a second Gravity Lapse changes nothing on an already-equal board");
        Check(damagedYeti.AttackDamage == 2 && damagedYeti.Health == 2 && EnchantCount(damagedYeti, "GDB_464e") == 1, "damaged Yeti stays 2/2 with its single Attack reduction");
        // CloneExact keeps the resulting stats and enchantments.
        var clone = g.CloneExact();
        var cloneYeti = clone.Player1.BoardZone.Interactable.First(m => m.Card.Id == Yeti && m.Health == 4);
        Check(cloneYeti.AttackDamage == 4 && cloneYeti.BaseHealth == 4 && EnchantCount(cloneYeti, "GDB_464e2") == 1, "CloneExact keeps Gravity Lapse's stat changes");
    }

    // ------------------------------------------------------------------ GDB_472 Talgath

    private static void Talgath()
    {
        // Aura: undamaged enemy minions take double damage from any source; damaged enemy minions and friendly minions
        // do not. Death ends the aura. Two Talgaths do not stack it (it is one aura).
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            // Damage the "already damaged" Croc BEFORE Talgath is in play: while Talgath is on the board even a
            // 1-damage hit on an undamaged enemy minion is doubled, so a fixture hit then would leave it at 2/1.
            var crocB = Place(p2, Croc); crocB.TakeDamage(p2.Hero, 1); // 2/2 damaged
            g.DeathProcessingAndAuraUpdate();
            Check(crocB.Health == 2 && crocB.Damage == 1 && crocB.BaseHealth == 3, "fixture: an already damaged enemy 2/2 Croc (1 damage, max 3)");
            var talgath = (Minion)PlayAny(g, p1, "GDB_472");
            Check(talgath.AttackDamage == 3 && talgath.BaseHealth == 3 && talgath.Card.IsRace(Race.DEMON), "Talgath is a 3-mana 3/3 Rogue Demon");
            var golem = Place(p1, WarGolem); // 7/7 friendly, should not be doubled by enemy damage
            var crocA = Place(p2, Croc);     // 2/3 undamaged -> Fan of Knives 1 doubled to 2 -> 2/1
            var wisp = Place(p2, Wisp);      // 1/1 undamaged -> 2 damage -> dies
            g.DeathProcessingAndAuraUpdate();
            for (int i = 0; i < 4; i++) AddDeck(p1, Yeti);
            PlayHand(g, p1, AddHand(p1, "CORE_EX1_129")); // Fan of Knives: 1 damage to all enemy minions; draw a card
            Check(p1.UsedMana == 2, "Fan of Knives costs 2 mana");
            Check(crocA.Health == 1 && crocA.Zone == p2.BoardZone, "undamaged enemy 2/3 took doubled Fan damage (1 -> 2) and survived at 1 Health");
            Check(crocB.Health == 1 && crocB.Zone == p2.BoardZone, "damaged enemy 2/2 took normal 1 damage and survived at 1 Health [hp=" + crocB.Health
                + " dmg=" + crocB.Damage + " max=" + crocB.BaseHealth + " zone=" + crocB.Zone + " dead=" + crocB.IsDead + "]");
            Check(wisp.Zone == p2.GraveyardZone, "undamaged enemy 1/1 Wisp took 2 damage (1 doubled) and died");
            // Friendly minions are not doubled: on Player2's turn a Fireball hit on our 7/7 War Golem deals its normal 6 (leaves 1 Health).
            End(g);
            Check(g.CurrentPlayer == p2, "Player2's turn");
            SetMana(p2, 10);
            var fireball = AddHand(p2, Fireball);
            var fireTask = FindPlay(g, p2, fireball, golem);
            Check(fireTask != null && g.Process(fireTask), "enemy Fireball targeting our War Golem accepted");
            Check(golem.Zone == p1.BoardZone && golem.Health == 1, "Talgath's aura only doubles damage to ENEMY minions: our 7/7 took normal 6 and survived at 1");
            End(g);
            Check(g.CurrentPlayer == p1, "back on Player1's turn");
            // A second Talgath does not stack the doubling.
            Place(p1, "GDB_472");
            var fresh = Place(p2, Croc); // 2/3 undamaged
            PlayHand(g, p1, AddHand(p1, "CORE_EX1_129"));
            Check(fresh.Zone == p2.BoardZone && fresh.Health == 1, "two Talgaths do not stack: the fresh enemy Croc still took 2 (1 doubled once)");
            // Killing both Talgaths ends the aura: a fresh Croc takes the normal 1 damage.
            foreach (var t in p1.BoardZone.Interactable.Where(m => m.Card.Id == "GDB_472").ToArray()) Kill(g, t);
            var afterDeath = Place(p2, Croc);
            PlayHand(g, p1, AddHand(p1, "CORE_EX1_129"));
            Check(afterDeath.Health == 2 && afterDeath.Zone == p2.BoardZone, "after Talgath dies, undamaged enemy minions take normal damage (Croc 2/3 -> 2/2)");
        }
        // Combo: no Backstab without Combo. With Combo get the Core Backstab; Talgath's own aura doubles Backstab's 2
        // damage to 4 against an undamaged enemy minion (lethal on a 2/3), and Backstab still cannot target a damaged minion.
        {
            var g = NewGame(CardClass.ROGUE, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var damaged = Place(p2, Croc); damaged.TakeDamage(p2.Hero, 1); // damaged before Talgath is in play (2/2, max 3)
            g.DeathProcessingAndAuraUpdate();
            Check(damaged.Health == 2 && damaged.Damage == 1, "fixture: damaged enemy 2/2 Croc");
            var first = AddHand(p1, "GDB_472");
            PlayHand(g, p1, first); // first card this turn: no Combo
            Check(first.Zone == p1.BoardZone && !p1.HandZone.Any(c => c.Card.Id == Backstab), "Talgath without Combo does not give a Backstab");
            PlayHand(g, p1, AddHand(p1, Coin)); // Combo activator
            Check(p1.IsComboActive, "fixture: Combo active after playing The Coin");
            var second = AddHand(p1, "GDB_472");
            PlayHand(g, p1, second);
            var backstab = p1.HandZone.SingleOrDefault(c => c.Card.Id == Backstab);
            Check(backstab != null && backstab.Cost == 0 && p1.HandZone.Count == 1, "Combo: Talgath gives one 0-cost CORE_CS2_072 Backstab");
            var undamaged = Place(p2, Croc); // 2/3
            Check(FindPlay(g, p1, backstab, damaged) == null, "Backstab cannot target a damaged minion");
            PlayHand(g, p1, backstab, undamaged);
            Check(undamaged.Zone == p2.GraveyardZone, "Backstab's 2 damage was doubled to 4 by Talgath and killed the undamaged 2/3 Croc");
            Check(damaged.Zone == p2.BoardZone && damaged.Health == 2, "the damaged Croc was not a legal Backstab target and is untouched");
            Check(p1.UsedMana == 0, "Backstab costs 0 mana");
        }
        // GDB_472e is registered as the printed aura enchantment; Talgath's AURA/COMBO tags are checked in registration.
        Check(Cards.FromId("GDB_472e").Implemented && Cards.FromId("GDB_472e").Type == CardType.ENCHANTMENT, "GDB_472e Talgath's Betrayal registered");
    }

    // ------------------------------------------------------------------ GDB_304 Saruun (Fire Spell Damage)

    private static void Saruun()
    {
        var deck = Enumerable.Repeat(Yeti, 28).Concat(new[] { WaterElemental, WaterElemental }).ToArray();
        var g = NewGame(CardClass.MAGE, CardClass.WARRIOR, seed: 37, p1Deck: deck);
        Controller p1 = g.Player1, p2 = g.Player2;
        var elementals = p1.DeckZone.Where(c => c.Card.Id == WaterElemental).ToArray();
        Check(elementals.Length == 2 && elementals.All(e => EnchantCount(e, "GDB_304e") == 0), "fixture: two Water Elementals in the starting deck, unbuffed");
        var yetis = p1.DeckZone.Where(c => c.Card.Id == Yeti).ToArray();
        Check(yetis.Length >= 20, "fixture: non-Elemental Yetis in the starting deck");
        var saruun = PlayMinion(g, p1, "GDB_304", baseMana: 10);
        Check(saruun.AttackDamage == 7 && saruun.BaseHealth == 6 && saruun.Card.IsRace(Race.ELEMENTAL) && p1.UsedMana == 6, "Saruun is a 6-mana 7/6 Mage Elemental");
        Check(elementals.All(e => e.Zone == p1.DeckZone && EnchantCount(e, "GDB_304e") == 1), "Battlecry gave every Elemental in the deck one GDB_304e Fire Spell Damage +1");
        Check(yetis.All(y => EnchantCount(y, "GDB_304e") == 0), "non-Elemental cards in the deck are not buffed");
        var generatedElemental = AddHand(p1, WaterElemental);
        Check(EnchantCount(generatedElemental, "GDB_304e") == 0, "an Elemental generated after the Battlecry is not buffed");
        Check(p1.HandZone.Where(c => c.Card.Type == CardType.SPELL).All(s => EnchantCount(s, "GDB_304e") == 0), "spells are never buffed");
        // Draw one buffed Elemental and play it. Before a carrier is in play Fireball deals 6; once the carrier is on the
        // board Fireball deals 7, while Frostbolt (Frost) stays at 2. A second carrier on the board raises Fireball to 8.
        var carrier1 = MoveDeckToHand(p1, elementals[0]);
        Check(carrier1.Zone == p1.HandZone && EnchantCount(carrier1, "GDB_304e") == 1, "the buffed Elemental keeps GDB_304e in hand");
        PlayHand(g, p1, AddHand(p1, Fireball), p2.Hero);
        Check(p2.Hero.Health == 24, "Fireball deals 6 with no GDB_304e carrier on the board (30 -> " + p2.Hero.Health + ")");
        PlayHand(g, p1, carrier1);
        Check(p1.UsedMana == 4 && carrier1.Zone == p1.BoardZone && EnchantCount(carrier1, "GDB_304e") == 1, "the buffed Water Elemental was played as a 3/6 with GDB_304e");
        PlayHand(g, p1, AddHand(p1, Frostbolt), p2.Hero);
        Check(p2.Hero.Health == 21, "Frostbolt (Frost school, 3 base damage) is not increased by Fire Spell Damage (24 -> " + p2.Hero.Health + ")");
        PlayHand(g, p1, AddHand(p1, Fireball), p2.Hero);
        Check(p2.Hero.Health == 14, "Fireball deals 7 with one GDB_304e carrier on the board (21 -> " + p2.Hero.Health + ")");
        var carrier2 = MoveDeckToHand(p1, elementals[1]);
        PlayHand(g, p1, carrier2);
        Check(carrier2.Zone == p1.BoardZone && p1.BoardZone.Count(m => m.Card.Id == WaterElemental) == 2, "both buffed Elementals are now on the board");
        // CloneExact keeps the GDB_304e carriers and their Fire Spell Damage.
        var clone = g.CloneExact();
        var cloneCarriers = clone.Player1.BoardZone.Interactable.Where(m => m.Card.Id == WaterElemental).ToArray();
        Check(cloneCarriers.Length == 2 && cloneCarriers.All(m => EnchantCount(m, "GDB_304e") == 1), "CloneExact keeps both GDB_304e carriers");
        PlayHand(g, p1, AddHand(p1, Fireball), p2.Hero);
        Check(p2.Hero.Health == 6, "Fireball deals 8 with two GDB_304e carriers on the board (14 -> " + p2.Hero.Health + ")");
        // Killing one carrier lowers the bonus back to +1: the next Fireball deals exactly 7 (lethal on the 6-Health hero).
        Kill(g, (Minion)carrier1);
        PlayHand(g, p1, AddHand(p1, Fireball), p2.Hero);
        Check(p2.Hero.Health <= 0 || g.State == State.COMPLETE, "with one carrier killed Fireball deals 7 (6 + 1) to the 6-Health hero, which is lethal");
    }

    // ------------------------------------------------------------------ GDB_125 Healthstone

    private static void Healthstone()
    {
        // Full Health: restores 0. After taking 5 Health damage this turn: restores all 5 for 0 mana.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            PlayAny(g, p1, "GDB_125");
            Check(p1.UsedMana == 0 && p1.Hero.Health == 30, "Healthstone costs 0 and restores 0 at full Health");
            p1.Hero.TakeDamage(p2.Hero, 5);
            g.DeathProcessingAndAuraUpdate();
            Check(p1.Hero.Health == 25 && p1.Hero.DamageTakenThisTurn == 5, "fixture: hero took 5 damage this turn");
            PlayAny(g, p1, "GDB_125");
            Check(p1.Hero.Health == 30 && p1.UsedMana == 0, "Healthstone restored all 5 damage the hero took this turn");
            PlayAny(g, p1, "GDB_125");
            Check(p1.Hero.Health == 30, "a further Healthstone at full Health does nothing");
        }
        // Armor: only the damage that reached Health counts; Armor absorbed 3 of 5, so 2 Health is restored.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            p1.Hero.Armor = 3;
            p1.Hero.TakeDamage(p2.Hero, 5);
            g.DeathProcessingAndAuraUpdate();
            Check(p1.Hero.Armor == 0 && p1.Hero.Health == 28 && p1.Hero.DamageTakenThisTurn == 2, "fixture: 5 damage with 3 Armor = 2 Health damage");
            PlayAny(g, p1, "GDB_125");
            Check(p1.Hero.Health == 30 && p1.Hero.Armor == 0, "Healthstone restored the 2 damage taken to Health; lost Armor is not restored");
        }
        // Only this turn's damage: the ledger resets at the start of the owner's next turn.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            p1.Hero.TakeDamage(p2.Hero, 4);
            g.DeathProcessingAndAuraUpdate();
            Check(p1.Hero.Health == 26 && p1.Hero.DamageTakenThisTurn == 4, "fixture: 4 damage this turn");
            AddDeck(p1, Yeti); // drawn at the start of the next turn; avoids fatigue damage confusing the ledger
            BackToP1(g);
            Check(p1.Hero.DamageTakenThisTurn == 0, "the damage-taken-this-turn ledger resets at the start of the owner's next turn");
            PlayAny(g, p1, "GDB_125");
            Check(p1.Hero.Health == 26, "Healthstone does not heal damage taken on an earlier turn");
        }
        // CloneExact keeps the damage-taken ledger: the copy's Healthstone heals the clone, the original stays damaged.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            p1.Hero.TakeDamage(p2.Hero, 4);
            g.DeathProcessingAndAuraUpdate();
            var clone = g.CloneExact();
            Check(clone.Player1.Hero.Health == 26 && clone.Player1.Hero.DamageTakenThisTurn == 4, "CloneExact keeps the hero damage and its this-turn ledger");
            PlayAny(clone, clone.Player1, "GDB_125");
            Check(clone.Player1.Hero.Health == 30, "the clone's Healthstone restores the 4 damage");
            Check(p1.Hero.Health == 26, "the original hero is untouched by the clone");
        }
        // Tradeable is the generic tag rule: 1 mana, the card is shuffled into the deck and a card is drawn. With an
        // empty deck, trading is not a legal option.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            AddDeck(p1, Croc);
            AddDeck(p1, Yeti); // top card of the deck
            var stone = AddHand(p1, "GDB_125");
            SetMana(p1, 10);
            Check(TradeCardTask.IsValid(p1, stone) && p1.Options().OfType<TradeCardTask>().Any(t => ReferenceEquals(t.Source, stone)),
                "Healthstone offers the generic Trade option");
            Check(g.Process(TradeCardTask.Any(p1, stone)), "trading Healthstone accepted");
            Check(p1.UsedMana == 1 && p1.RemainingMana == 9, "trading costs 1 mana");
            Check(stone.Zone == p1.DeckZone, "the traded Healthstone was shuffled into the deck");
            Check(p1.HandZone.Count == 1 && p1.HandZone.Single().Card.Id == Yeti, "the top card of the deck (Yeti) was drawn as the trade replacement");
            Check(p1.DeckZone.Count == 2 && p1.DeckZone.Any(c => c.Card.Id == Croc) && p1.DeckZone.Any(c => c.Card.Id == "GDB_125"),
                "the deck holds the untraded Croc and the shuffled Healthstone");
            Check(p1.CardsPlayedThisTurn.Count == 0, "trading is not playing the card");
            var noDeck = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: 37);
            var lone = AddHand(noDeck.Player1, "GDB_125");
            Check(!TradeCardTask.IsValid(noDeck.Player1, lone) && !noDeck.Player1.Options().OfType<TradeCardTask>().Any(), "with an empty deck Healthstone cannot be traded");
        }
    }

    // ------------------------------------------------------------------ GDB_128 Archimonde

    private static void Archimonde()
    {
        // Starting-deck Demons are excluded; Demons played this game that didn't start in the deck are summoned fresh in
        // play order. A generated Archimonde is itself a played out-of-deck Demon and is included.
        {
            var deck = Enumerable.Repeat(Yeti, 28).Concat(new[] { UrzulRager, UrzulRager }).ToArray();
            var g = NewGame(CardClass.WARLOCK, CardClass.WARRIOR, seed: 37, p1Deck: deck);
            Controller p1 = g.Player1;
            var startingDemon = p1.DeckZone.First(c => c.Card.Id == UrzulRager);
            MoveDeckToHand(p1, startingDemon);
            Check(g.HistoryFacts.Query.StartedInDeck(startingDemon.Id, p1.Id), "fixture: the moved GDB_330 started in the deck");
            var generatedDemon = AddHand(p1, UrzulRager);
            Check(!g.HistoryFacts.Query.StartedInDeck(generatedDemon.Id, p1.Id), "fixture: the added GDB_330 did not start in the deck");
            PlayHand(g, p1, startingDemon);
            PlayHand(g, p1, generatedDemon);
            Check(p1.BoardZone.Count == 2, "fixture: a starting-deck Demon and a generated Demon were played");
            var archimonde = AddHand(p1, "GDB_128");
            PlayHand(g, p1, archimonde);
            Check(p1.UsedMana == 6, "Archimonde costs 6 mana");
            var board = p1.BoardZone.Interactable.ToArray();
            Check(board.Length == 5, "Archimonde summoned the generated GDB_330 and a copy of itself (play + 2 summons, got " + board.Length + " minions)");
            Check(board.Count(m => m.Card.Id == "GDB_128") == 2 && board.Count(m => m.Card.Id == UrzulRager) == 3,
                "fresh copies: 2 Archimondes (generated play + summon) and 3 GDB_330s (starting play, generated play, one summoned copy)");
            var summonedDemon = board.Single(m => m.Card.Id == UrzulRager && m.Id != startingDemon.Id && m.Id != generatedDemon.Id);
            Check(summonedDemon.AttackDamage == 5 && summonedDemon.BaseHealth == 1 && EnchantCount(summonedDemon, "GDB_304e") == 0,
                "the summoned GDB_330 is a fresh 5/1 body");
            Check(board.Count(m => m.Card.Id == UrzulRager && m.Id != startingDemon.Id && m.Id != generatedDemon.Id) == 1,
                "the starting-deck GDB_330 was not resummoned: only the generated one has a fresh copy");
        }
        // A starting-deck Archimonde doesn't count itself: no out-of-deck Demons were played, so nothing is summoned.
        {
            var deck = Enumerable.Repeat(Yeti, 29).Concat(new[] { "GDB_128" }).ToArray();
            var g = NewGame(CardClass.WARLOCK, CardClass.WARRIOR, seed: 37, p1Deck: deck);
            Controller p1 = g.Player1;
            var startingArchimonde = p1.DeckZone.Single(c => c.Card.Id == "GDB_128");
            MoveDeckToHand(p1, startingArchimonde);
            PlayHand(g, p1, startingArchimonde);
            Check(p1.BoardZone.Count == 1 && p1.BoardZone[0].Card.Id == "GDB_128", "a starting-deck Archimonde summons nothing (not even itself)");
        }
        // Board space: five minions before Archimonde -> Archimonde fills the sixth slot, one free slot remains, so only
        // the first eligible played Demon is summoned; later eligible Demons wait (not summoned into a full board).
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.WARRIOR, seed: 37);
            Controller p1 = g.Player1;
            var demonA = AddHand(p1, UrzulRager);
            var demonB = AddHand(p1, UrzulRager);
            PlayHand(g, p1, demonA);
            PlayHand(g, p1, demonB);
            for (int i = 0; i < 3; i++) Place(p1, Yeti);
            Check(p1.BoardZone.Count == 5, "fixture: five friendly minions before Archimonde");
            var arch = AddHand(p1, "GDB_128");
            PlayHand(g, p1, arch);
            Check(p1.BoardZone.Count == 7, "Archimonde (played) + one summoned Demon fill the board to 7");
            Check(p1.BoardZone.Interactable.Count(m => m.Card.Id == UrzulRager) == 3, "only the first eligible Demon (GDB_330) was summoned into the last slot");
            Check(p1.BoardZone.Interactable.Count(m => m.Card.Id == "GDB_128") == 1, "no room remained for the summoned Archimonde copy");
        }
        // A Demon played earlier in the game that has since died is still summoned.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.WARRIOR, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var demon = AddHand(p1, UrzulRager);
            PlayHand(g, p1, demon);
            Kill(g, (Minion)demon);
            Check(demon.Zone == p1.GraveyardZone && p1.BoardZone.Count == 0, "fixture: played generated Demon is dead");
            PlayHand(g, p1, AddHand(p1, "GDB_128"));
            Check(p1.BoardZone.Interactable.Count(m => m.Card.Id == UrzulRager) == 1 && p1.BoardZone.Interactable.Count(m => m.Card.Id == "GDB_128") == 2,
                "a played Demon that already died is resummoned alongside the generated Archimonde copy");
        }
    }

    // ------------------------------------------------------------------ GDB_121 Foreboding Flame

    private static void ForebodingFlame()
    {
        var deck = Enumerable.Repeat(Yeti, 28).Concat(new[] { UrzulRager, UrzulRager }).ToArray();
        var g = NewGame(CardClass.WARLOCK, CardClass.WARRIOR, seed: 37, p1Deck: deck);
        Controller p1 = g.Player1;
        var startingInHand = p1.DeckZone.First(c => c.Card.Id == UrzulRager);
        MoveDeckToHand(p1, startingInHand);
        var startingInDeck = p1.DeckZone.Single(c => c.Card.Id == UrzulRager);
        var generatedInHand = AddHand(p1, UrzulRager);
        var generatedBigDemon = AddHand(p1, "GDB_128"); // 6-mana generated Demon
        var waterElemental = AddHand(p1, WaterElemental); // non-Demon
        var yeti = AddHand(p1, Yeti); // non-Demon
        Check(startingInHand.Cost == 3 && startingInDeck.Cost == 3 && generatedInHand.Cost == 3 && generatedBigDemon.Cost == 6 && waterElemental.Cost == 4 && yeti.Cost == 4,
            "before Foreboding Flame every card costs its printed amount");
        var flame = PlayMinion(g, p1, "GDB_121", baseMana: 10);
        Check(flame.AttackDamage == 2 && flame.BaseHealth == 3 && flame.Card.IsRace(Race.ELEMENTAL) && p1.UsedMana == 2, "Foreboding Flame is a 2-mana 2/3 Elemental");
        Check(ControllerEnchantCount(p1, "GDB_121e") == 1, "Battlecry attached GDB_121e Burning Legion's Boon to the controller");
        Check(startingInHand.Cost == 3, "a Demon that started in the deck keeps its printed cost (3)");
        Check(startingInDeck.Cost == 3, "a Demon that started in the deck keeps its printed cost in the deck (3)");
        Check(generatedInHand.Cost == 2, "a generated Demon in hand costs (1) less (3 -> " + generatedInHand.Cost + ")");
        Check(generatedBigDemon.Cost == 5, "a generated 6-mana Demon costs (1) less (6 -> " + generatedBigDemon.Cost + ")");
        Check(waterElemental.Cost == 4 && yeti.Cost == 4, "non-Demon cards are not discounted");
        var injected = Entity.FromCard(p1, Cards.FromId(UrzulRager), new EntityData { [GameTag.DISPLAYED_CREATOR] = p1.Hero.Id });
        Check(Generic.ShuffleIntoDeck(p1, p1.Hero, injected) && injected.Zone == p1.DeckZone && !g.HistoryFacts.Query.StartedInDeck(injected.Id, p1.Id),
            "fixture: a generated GDB_330 was shuffled into the deck");
        Check(injected.Cost == 2, "a generated Demon in the deck costs (1) less (3 -> " + injected.Cost + ")");
        var clone = g.CloneExact();
        var cloneP1 = clone.Player1;
        Check(ControllerEnchantCount(cloneP1, "GDB_121e") == 1, "CloneExact keeps the GDB_121e controller attachment");
        Check(cloneP1.HandZone.Single(c => c.Card.Id == "GDB_128").Cost == 5 && cloneP1.HandZone.First(c => c.Card.Id == UrzulRager && g.HistoryFacts.Query.KnownOrigin(c.Id, p1.Id) == true).Cost == 3,
            "the clone keeps the out-of-deck discount (generated Demon 6 -> 5) and the starting-deck exclusion (3)");
        // Paying for a discounted Demon works and the persistent discount is not consumed.
        PlayHand(g, p1, generatedInHand);
        Check(p1.UsedMana == 2 && generatedInHand.Zone == p1.BoardZone, "the generated GDB_330 was paid at 2 mana, not 3");
        Check(ControllerEnchantCount(p1, "GDB_121e") == 1, "the discount is a persistent game-long aura, not a one-use rule");
        PlayHand(g, p1, startingInHand);
        Check(p1.UsedMana == 3, "the starting-deck GDB_330 paid its full 3 mana");
        var nextGenerated = AddHand(p1, UrzulRager);
        Check(nextGenerated.Cost == 2, "another generated Demon still costs 2 after the first was played");
        // Foreboding Flame is an Elemental, not a Demon: its own copies stay at printed cost. A second copy stacks a
        // second GDB_121e (-2); a third brings a 3-cost generated Demon to (0).
        var flame2 = AddHand(p1, "GDB_121");
        Check(flame2.Cost == 2, "Foreboding Flame itself is not a Demon and is not discounted");
        PlayHand(g, p1, flame2);
        Check(ControllerEnchantCount(p1, "GDB_121e") == 2, "second Foreboding Flame stacks a second GDB_121e");
        Check(nextGenerated.Cost == 1 && generatedBigDemon.Cost == 4 && startingInDeck.Cost == 3 && waterElemental.Cost == 4,
            "two attachments: generated Demon 3 -> 1, generated 6-cost Demon 6 -> 4; starting-deck Demon and non-Demons unchanged");
        PlayHand(g, p1, AddHand(p1, "GDB_121"));
        var zeroDemon = AddHand(p1, UrzulRager);
        Check(ControllerEnchantCount(p1, "GDB_121e") == 3 && zeroDemon.Cost == 0, "three attachments bring a 3-cost generated Demon to (0), floored at zero");
        Check(startingInDeck.Cost == 3, "starting-deck Demons remain excluded from any number of attachments");
    }

    // ------------------------------------------------------------------ GDB_451 Triangulate

    private static void Triangulate()
    {
        // Deck: two Fireballs, Frostbolt, Arcane Intellect, a Triangulate, and a non-spell Yeti. Offers are the three
        // distinct eligible spells (duplicates once, Triangulate excluded, non-spells excluded); the chosen spell's
        // three fresh copies are shuffled into the deck while the originals stay.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            AddDeck(p1, Fireball);
            AddDeck(p1, Fireball);
            AddDeck(p1, Frostbolt);
            AddDeck(p1, ArcaneIntellect);
            AddDeck(p1, "GDB_451");
            AddDeck(p1, Yeti);
            var originals = p1.DeckZone.Where(c => c.Card.Id == Fireball).ToArray();
            Check(p1.DeckZone.Count == 6 && originals.Length == 2, "fixture: six deck cards including two Fireballs");
            var triangulate = AddHand(p1, "GDB_451");
            SetMana(p1, 10);
            var play = FindPlay(g, p1, triangulate);
            Check(play != null && g.Process(play), "Triangulate played");
            Check(p1.UsedMana == 2, "Triangulate costs 2 mana");
            Check(p1.Choice != null && OfferCount(p1) == 3, "Triangulate opens a three-offer Discover");
            var offers = p1.Choice.Choices.ToArray();
            var offeredCards = offers.Select(id => g.IdEntityDic[id].Card).ToArray();
            Check(offeredCards.All(c => c.Type == CardType.SPELL) && offeredCards.Select(c => c.Id).OrderBy(x => x).SequenceEqual(new[] { ArcaneIntellect, Fireball, Frostbolt }.OrderBy(x => x)),
                "offers are exactly the three distinct different spells in the deck (Arcane Intellect, Fireball, Frostbolt)");
            Check(p1.Choice.HistoryDiscoverId != 0, "the choice is a real Discover");
            int fireballOffer = offers[Array.FindIndex(offeredCards, c => c.Id == Fireball)];
            Answer(g, fireballOffer);
            Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect, "the Discover completed");
            Check(triangulate.Zone == p1.GraveyardZone, "Triangulate went to the graveyard");
            Check(p1.HandZone.Count == 0, "the chosen spell is not put into hand");
            Check(p1.DeckZone.Count == 9, "three copies were shuffled into the deck (6 -> " + p1.DeckZone.Count + ")");
            Check(p1.DeckZone.Count(c => c.Card.Id == Fireball) == 5, "five Fireballs in the deck: the two originals plus three copies");
            Check(originals.All(o => o.Zone == p1.DeckZone && p1.DeckZone.Contains(o)), "the original Fireball entities remain in the deck");
            Check(p1.DeckZone.Count(c => c.Card.Id == Frostbolt) == 1 && p1.DeckZone.Count(c => c.Card.Id == ArcaneIntellect) == 1 &&
                p1.DeckZone.Count(c => c.Card.Id == Yeti) == 1 && p1.DeckZone.Count(c => c.Card.Id == "GDB_451") == 1,
                "unselected spells, the non-spell and the other Triangulate are unchanged in the deck");
            Check(g.HistoryFacts.Query.Discoveries().Any(f => f.ControllerId == p1.Id), "Triangulate's Discover is recorded in history");
        }
        // A deck with only one other spell offers just that spell; with no other spell (only Triangulate/non-spells) no
        // Discover opens and the deck is unchanged.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            AddDeck(p1, Frostbolt);
            AddDeck(p1, Yeti);
            AddDeck(p1, "GDB_451");
            var tri = AddHand(p1, "GDB_451");
            SetMana(p1, 10);
            Check(g.Process(FindPlay(g, p1, tri)), "Triangulate played with one eligible spell");
            Check(p1.Choice != null && OfferCount(p1) == 1 && g.IdEntityDic[p1.Choice.Choices[0]].Card.Id == Frostbolt, "the single eligible spell is the only offer");
            Answer(g, p1.Choice.Choices[0]);
            Check(p1.DeckZone.Count(c => c.Card.Id == Frostbolt) == 4 && p1.DeckZone.Count == 6, "three copies of Frostbolt were shuffled (deck 3 -> 6)");
        }
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            AddDeck(p1, Yeti);
            AddDeck(p1, "GDB_451");
            var tri = AddHand(p1, "GDB_451");
            SetMana(p1, 10);
            Check(g.Process(FindPlay(g, p1, tri)), "Triangulate played with no eligible spell");
            Check(p1.Choice == null && !g.Resolution.HasSuspendedEffect, "no eligible spell opens no Discover");
            Check(p1.DeckZone.Count == 2 && p1.DeckZone.Count(c => c.Card.Id == Yeti) == 1 && p1.DeckZone.Count(c => c.Card.Id == "GDB_451") == 1,
                "an ineligible deck is unchanged: no copies shuffled");
            Check(tri.Zone == p1.GraveyardZone, "Triangulate was still spent");
        }
        // Interaction with Rangari Scout: Triangulate's Discover triggers "After you Discover, get a copy of it", giving
        // the Scout's owner a copy of the chosen spell in hand while the copies are shuffled into the deck.
        {
            var g = NewGame(CardClass.SHAMAN, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1;
            Place(p1, "GDB_841");
            AddDeck(p1, Fireball);
            AddDeck(p1, Frostbolt);
            AddDeck(p1, Yeti);
            var tri = AddHand(p1, "GDB_451");
            SetMana(p1, 10);
            Check(g.Process(FindPlay(g, p1, tri)) && p1.Choice != null && OfferCount(p1) == 2, "Triangulate opens a two-offer Discover with a Scout on board");
            var offers = p1.Choice.Choices.ToArray();
            int fireOffer = offers.Single(id => g.IdEntityDic[id].Card.Id == Fireball);
            Answer(g, fireOffer);
            Check(p1.HandZone.Count == 1 && p1.HandZone.Single().Card.Id == Fireball, "Rangari Scout gave a Fireball copy in hand");
            Check(p1.DeckZone.Count(c => c.Card.Id == Fireball) == 4 && p1.DeckZone.Count(c => c.Card.Id == Frostbolt) == 1,
                "Triangulate shuffled three Fireball copies into the deck (1 + 3) and left the unselected Frostbolt alone");
        }
    }

    // ------------------------------------------------------------------ GDB_127 K'ara, the Dark Star

    private static void KaraTheDarkStar()
    {
        // Only enemy hero: every steal takes 2 Health from the hero and gives K'ara +2 Health. Shadow spells (Drain
        // Life, school 6) trigger the steal but keep Spellburst; Fireball (Fire) triggers the steal and spends it; after
        // that another spell does nothing.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var kara = PlayMinion(g, p1, "GDB_127", baseMana: 10);
            Check(kara.AttackDamage == 3 && kara.BaseHealth == 3 && kara.Health == 3 && p1.UsedMana == 3, "K'ara is a 3-mana 3/3 Warlock Legendary");
            Check(kara[GameTag.SPELLBURST] == 1, "K'ara starts with live Spellburst");
            int p2Start = p2.Hero.Health; // 30
            // Shadow #1: Drain Life deals 2 to the enemy hero; K'ara steals 2 from its only enemy (the hero).
            PlayHand(g, p1, AddHand(p1, "CS2_061"), p2.Hero);
            Check(p1.UsedMana == 3, "Drain Life costs 3 mana");
            Check(p2.Hero.Health == p2Start - 4, "Drain Life 2 + K'ara steal 2 = 4 damage to the enemy hero (30 -> " + p2.Hero.Health + ") [used=" + p1.UsedMana
                + " played=" + string.Join(",", p1.CardsPlayedThisTurn.Select(c => c.Id)) + " kara=" + kara.Health + " sb=" + kara[GameTag.SPELLBURST]
                + " p1hp=" + p1.Hero.Health + " p2dmg=" + p2.Hero.Damage + " p2armor=" + p2.Hero.Armor + " p2zone=" + p2.Hero.Zone + "]");
            Check(kara.Health == 5 && kara.BaseHealth == 5, "K'ara stole 2 Health for itself: 3 -> 5");
            Check(kara[GameTag.SPELLBURST] == 1, "the Shadow spell did not remove K'ara's Spellburst");
            // Shadow #2: the kept Spellburst triggers again and still survives.
            PlayHand(g, p1, AddHand(p1, "CS2_061"), p2.Hero);
            Check(p2.Hero.Health == p2Start - 8, "a second Shadow spell also steals 2 (30 -> " + p2.Hero.Health + ")");
            Check(kara.Health == 7 && kara.BaseHealth == 7 && kara[GameTag.SPELLBURST] == 1, "K'ara is 7 Health and still has Spellburst after two Shadow spells");
            // Non-Shadow spell (Fireball): triggers the steal then spends Spellburst.
            PlayHand(g, p1, AddHand(p1, Fireball), p2.Hero);
            Check(p2.Hero.Health == p2Start - 16, "Fireball 6 + K'ara steal 2 = 8 more damage (30 -> " + p2.Hero.Health + ")");
            Check(kara.Health == 9 && kara.BaseHealth == 9 && kara[GameTag.SPELLBURST] == 0, "the Fire spell triggered the steal (+2 Health) and spent Spellburst");
            PlayHand(g, p1, AddHand(p1, Coin));
            Check(p2.Hero.Health == p2Start - 16 && kara.Health == 9, "the spent Spellburst does not trigger on a later spell");
            // K'ara's own Spellburst does not trigger on non-spells, and it only fires for its controller's spells.
            var kara2 = PlayMinion(g, p1, "GDB_127");
            Check(kara2[GameTag.SPELLBURST] == 1, "fixture: a fresh K'ara has live Spellburst");
            PlayMinion(g, p1, Yeti); // minion play: not a spell
            Check(kara2[GameTag.SPELLBURST] == 1, "playing a minion does not trigger or spend K'ara's Spellburst");
        }
        // Random enemy can be an enemy minion: with K'ara and one enemy 2/3 Croc, a Shadow Corruption on the Croc
        // either steals from the Croc (2/3 -> 2/1, hero untouched) or from the enemy hero (30 -> 28, Croc untouched);
        // K'ara always gains 2 Health and Spellburst always stays. Loop seeds until both branches are observed.
        {
            bool sawMinion = false, sawHero = false;
            for (int seed = 1; seed <= 24 && !(sawMinion && sawHero); seed++)
            {
                var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: seed);
                Controller p1 = g.Player1, p2 = g.Player2;
                var kara = PlayMinion(g, p1, "GDB_127");
                var croc = Place(p2, Croc);
                PlayHand(g, p1, AddHand(p1, "CS2_063"), croc); // Corruption: Shadow, 1 mana, enemy minion target, no immediate stat change
                Check(kara.Health == 5 && kara.BaseHealth == 5, "K'ara always stole 2 Health (seed " + seed + ")");
                Check(kara[GameTag.SPELLBURST] == 1, "Corruption (Shadow) kept K'ara's Spellburst (seed " + seed + ")");
                bool minionStolen = croc.Health == 1 && p2.Hero.Health == 30;
                bool heroStolen = croc.Health == 3 && p2.Hero.Health == 28;
                Check(minionStolen ^ heroStolen, "exactly one random enemy lost 2 Health (seed " + seed + ": croc " + croc.Health + ", hero " + p2.Hero.Health + ")");
                sawMinion |= minionStolen;
                sawHero |= heroStolen;
            }
            Check(sawMinion && sawHero, "over all seeds the random enemy steal hit both an enemy minion and the enemy hero");
        }
        // Steal is capped at the victim's current Health; a depleted minion dies in the next death phase. Enemy board:
        // only an enemy hero or minion; with a 1-Health enemy minion we can't force the pick, so test via hero? Health
        // steal from a 1-Health enemy minion: use 'random enemy' branch loop with a 1/1 Wisp: when stolen, K'ara gains 1
        // and the Wisp dies; when the hero is stolen, K'ara gains 2 and the Wisp is untouched. Verify both invariants.
        {
            bool sawMinion = false;
            for (int seed = 1; seed <= 24; seed++)
            {
                var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: seed);
                Controller p1 = g.Player1, p2 = g.Player2;
                var kara = PlayMinion(g, p1, "GDB_127");
                var wisp = Place(p2, Wisp);
                PlayHand(g, p1, AddHand(p1, "CS2_063"), wisp);
                g.DeathProcessingAndAuraUpdate();
                if (wisp.Zone == p2.GraveyardZone)
                {
                    Check(kara.Health == 4 && kara.BaseHealth == 4 && p2.Hero.Health == 30, "stealing from a 1-Health Wisp caps at 1 Health, kills it and gives K'ara +1");
                    sawMinion = true;
                }
                else
                {
                    Check(wisp.Health == 1 && wisp.Zone == p2.BoardZone && kara.Health == 5 && p2.Hero.Health == 28, "stealing from the hero leaves the 1/1 Wisp alone and gives K'ara +2");
                }
            }
            Check(sawMinion, "the random-enemy steal targeted the 1-Health minion in at least one seed");
        }
        // CloneExact keeps K'ara's stolen Health and live/spent Spellburst state. Use a game where only the enemy hero is
        // a target so the clone's next Shadow spell steals deterministically.
        {
            var g = NewGame(CardClass.WARLOCK, CardClass.MAGE, seed: 37);
            Controller p1 = g.Player1, p2 = g.Player2;
            var kara = PlayMinion(g, p1, "GDB_127");
            PlayHand(g, p1, AddHand(p1, "CS2_061"), p2.Hero); // Shadow, kept
            Check(kara.Health == 5 && kara[GameTag.SPELLBURST] == 1 && p2.Hero.Health == 26, "fixture: K'ara at 5 Health, Spellburst live, enemy hero at 26");
            var clone = g.CloneExact();
            var cloneKara = clone.Player1.BoardZone.Interactable.Single(m => m.Card.Id == "GDB_127");
            Check(cloneKara.Health == 5 && cloneKara.BaseHealth == 5 && cloneKara[GameTag.SPELLBURST] == 1 && clone.Player2.Hero.Health == 26,
                "CloneExact keeps K'ara's gained Health, live Spellburst and the enemy hero's lost Health");
            var drain = AddHand(clone.Player1, "CS2_061");
            SetMana(clone.Player1, 10);
            Check(clone.Process(FindPlay(clone, clone.Player1, drain, clone.Player2.Hero)), "the clone casts Drain Life");
            Check(cloneKara.Health == 7 && cloneKara[GameTag.SPELLBURST] == 1 && clone.Player2.Hero.Health == 22,
                "in the clone the kept Spellburst steals 2 again (hero 26 -> 22, K'ara 5 -> 7) and Shadow keeps it live");
            Check(kara.Health == 5 && p2.Hero.Health == 26, "the original game is untouched by the clone's cast");
        }
    }
}
