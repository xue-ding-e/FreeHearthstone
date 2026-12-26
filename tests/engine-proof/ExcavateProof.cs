using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using HsSim;

/// <summary>
/// Runtime proofs for the Showdown in the Badlands Excavate mechanic (ExcavateRules), WildExcavateBatch's 23
/// collectibles, 25 treasure tokens and 14 enchantments. Every case drives the real engine: tier/class pools,
/// random treasure into hand, cost modifiers, full-hand burn, Brann/repeat, Pile of Bones' delayed respawn,
/// Slagmaw's Dormant acceleration, the "Excavated twice" payoffs, WW_003 Bounty Board interactions, counter
/// persistence through CloneExact/canonical state and every treasure token's script.
/// </summary>
internal static class ExcavateProof
{
    private const int WildWest = 1892;
    private const string Yeti = "CS2_182";       // 4-mana 4/5
    private const string Croc = "CS2_120";       // 2-mana 2/3
    private const string Boar = "CS2_171";       // 1-mana 1/1
    private const string Raptor = "CS2_172";     // 2-mana 3/2
    private const string Ogre = "CS2_200";       // 6-mana 6/7
    private const string WarGolem = "CS2_186";   // 7-mana 7/7
    private const string Thalnos = "EX1_012";    // 1/1 Spell Damage +1
    private const string Counterspell = "EX1_287";

    internal static readonly (string Id, int Dbf)[] Collectibles =
    {
        ("WW_001", 98762), ("WW_002", 98768), ("WW_009", 99221), ("WW_322", 99957), ("WW_324", 99959),
        ("WW_334", 100114), ("WW_349", 100546), ("WW_352", 100595), ("WW_356", 100616), ("WW_375", 101454),
        ("WW_378", 101464), ("WW_380", 101480), ("WW_412", 100937), ("WW_413", 100938), ("WW_417", 100944),
        ("WW_426", 101875), ("WW_432", 101939), ("WW_437", 103463), ("WW_442", 102904),
        ("DEEP_007", 102163), ("DEEP_009", 102173), ("DEEP_018", 104526), ("DEEP_033", 102728)
    };

    internal static readonly (string Id, int Dbf)[] Treasures =
    {
        ("WW_001t", 98738), ("WW_001t2", 98739), ("WW_001t3", 98740), ("WW_001t4", 98741), ("WW_001t18", 98859),
        ("DEEP_999t1", 104576),
        ("WW_001t5", 98742), ("WW_001t7", 98747), ("WW_001t8", 98748), ("WW_001t9", 98749), ("WW_001t16", 98744),
        ("DEEP_999t2", 104578),
        ("WW_001t11", 98755), ("WW_001t12", 98759), ("WW_001t13", 98760), ("WW_001t14", 98761), ("WW_001t17", 98857),
        ("DEEP_999t3", 104579),
        ("WW_001t23", 102067), ("WW_001t24", 102027), ("WW_001t25", 102068), ("WW_001t26", 102069), ("WW_001t27", 102039),
        ("DEEP_999t4", 104581), ("DEEP_999t5", 104584)
    };

    internal static readonly (string Id, int Dbf)[] Enchantments =
    {
        ("DEEP_999t1e", 104577), ("WW_001t8e", 98860), ("WW_001t11e", 98758), ("WW_001t14e", 99205),
        ("WW_001t23e", 109378), ("WW_001t25e", 104995), ("WW_001t25e2", 105093), ("WW_001t26e", 109436),
        ("WW_324e", 99960), ("WW_356e", 104459), ("WW_375e", 103568), ("WW_375e2", 103569),
        ("DEEP_999t4e", 104582), ("DEEP_999t5e", 109427)
    };

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "excavate: " + message);

    private static Game NewGame(CardClass p1Class, string[] p1Hand = null, string[] p1Deck = null,
        string[] p2Hand = null, string[] p2Deck = null, string[] p1Board = null, string[] p2Board = null,
        CardClass p2Class = CardClass.MAGE, int seed = 37)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            Player1Deck = (p1Deck ?? Enumerable.Repeat(Yeti, 20).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = (p2Deck ?? Enumerable.Repeat(Yeti, 20).ToArray()).Select(Cards.FromId).ToList(),
            Shuffle = false,
            SkipMulligan = true,
            SkipCoin = true,
            StartAtDecision = true,
            Player1SkipOpeningDraws = true,
            Player2SkipOpeningDraws = true,
            History = true,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            RandomSeed = seed,
            Player1StartingHand = p1Hand,
            Player2StartingHand = p2Hand,
            Player1StartingBoard = p1Board,
            Player2StartingBoard = p2Board
        };
        var game = new Game(config);
        game.StartGame();
        return game;
    }

    private static IPlayable InHand(Controller c, string id) => c.HandZone.First(x => x.Card.Id == id);

    private static PlayerTask[] PlayOptions(Controller c, IPlayable card) =>
        c.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id).ToArray();

    private static void GiveMana(Controller c, int mana = 10)
    {
        c.BaseMana = Math.Max(c.BaseMana, mana);
        c.UsedMana = 0;
        c.TemporaryMana = 0;
    }

    private static void PlayFromHand(Game game, Controller c, IPlayable card, ICharacter target = null, int mana = 10,
        bool giveMana = true)
    {
        int usedBefore = c.UsedMana;
        if (giveMana) GiveMana(c, mana);
        int costBefore = card.Cost;
        var task = PlayOptions(c, card).FirstOrDefault(t => (t.Target?.Id ?? 0) == (target?.Id ?? 0));
        Check(task != null, "play option exists for " + card.Card.Id + (target == null ? " (untargeted)" : " -> " + target.Card.Id));
        Check(task != null && game.Process(task), "play accepted: " + card.Card.Id);
        if (giveMana)
            Check(c.UsedMana == costBefore || c.UsedMana == usedBefore + costBefore, card.Card.Id + " paid its cost (" + costBefore + "), used=" + c.UsedMana);
    }

    private static void EndTurn(Game game, Controller c) =>
        Check(game.Process(EndTurnTask.Any(c)), "end turn accepted: " + c.Name);

    private static void PassRound(Game game, Controller p1)
    {
        EndTurn(game, p1);
        EndTurn(game, p1.Opponent);
    }

    private static void Pick(Game game, Controller c, int index)
    {
        Check(c.Choice != null && index >= 0 && index < c.Choice.Choices.Count, "choice with option " + index + " available");
        Check(game.Process(ChooseTask.Pick(c, c.Choice.Choices[index])), "choice pick accepted");
    }

    // Suspendable Discover (StateTaskList/DiscoverThenContinueTask) is answered through the pending-decision API.
    private static void AnswerDecision(Game game, int selected)
    {
        var pending = game.GetPendingDecisions();
        Check(pending.Count == 1, "one pending decision (got " + pending.Count + ")");
        Check(game.TryAnswer(new DecisionAnswer(pending[0].Id, pending[0].ControllerId, new[] { selected }), out string error),
            "decision answer accepted: " + error);
    }

    private static void Kill(Game game, Minion minion)
    {
        minion.Destroy();
        game.DeathProcessingAndAuraUpdate();
    }

    private static HashSet<int> HandIds(Controller c) => c.HandZone.Select(x => x.Id).ToHashSet();

    private static IPlayable NewlyAddedTreasure(Controller c, HashSet<int> before)
    {
        var added = c.HandZone.Where(x => !before.Contains(x.Id)).ToArray();
        Check(added.Length == 1, "exactly one card entered hand (was " + added.Length + ")");
        Check(added[0].Card[(GameTag)ExcavateRules.TreasureTagId] == 1, "the card that entered hand is an Excavation Treasure");
        return added[0];
    }

    private static void AddToHand(Controller c, string id) =>
        Generic.AddHandPhase.Invoke(c, Entity.FromCard(c, Cards.FromId(id)));

    internal static void Run()
    {
        RunCase(Registration, "registration, official data, pools, Wild admission and out-of-Standard");
        RunCase(TierProgression, "tier progression 1→2→3→legendary/reset for every class, class legendary mapping");
        RunCase(RandomPools, "random pool membership: every Common/Rare/Epic treasure is reachable; full-hand burn");
        RunCase(ExcavateCards, "WW_001/WW_002/WW_009/WW_322/WW_334/WW_352/WW_378/WW_380/WW_412/WW_442 and DEEP_009/DEEP_018");
        RunCase(ExcavatePayoffs, "WW_349/WW_356/WW_413/WW_432/WW_437 and DEEP_007 'Excavated twice' payoffs");
        RunCase(DrillyAndBrann, "WW_417 Battlecry/Quickdraw/Deathrattle and Brann/repeat interactions");
        RunCase(PileOfBones, "WW_324 Pile of Bones delayed respawn, stacking and non-Excavate independence");
        RunCase(Slagmaw, "WW_375 Slagmaw Dormant 6 turns, Excavate -2 acceleration and natural tick");
        RunCase(Blastmage, "WW_426 Blastmage Miner Excavate-then-hand-size damage");
        RunCase(BountyBoard, "WW_003 Bounty Board discount covers Excavate cards and leaves treasures alone");
        RunCase(CommonTreasures, "WW_001t Rock, t2 Water Source, t3 Fool's Azerite, t4 Trogg, t18 Pouch of Coins, DEEP_999t1 Heartblossom");
        RunCase(RareTreasures, "WW_001t5 Stalactite, t7 Canary, t8 Glowing Glyph, t9 Azerite Chunk, t16 Living Stone, DEEP_999t2 Deepholm Geode");
        RunCase(EpicTreasures, "WW_001t11 Ogrefist Boulder, t12 Collapse!, t13 Steelhide Mole, t14 Azerite Gem, t17 Motherlode Drake, DEEP_999t3 World Pillar Fragment");
        RunCase(AzeriteLegendariesA, "WW_001t23 Scorpion, t24 Hawk, t25 Snake");
        RunCase(AzeriteLegendariesB, "WW_001t26 Rat, t27 Ox, DEEP_999t4 Dragon, DEEP_999t5 Murloc");
        RunCase(CounterPersistence, "counter clone/canonical persistence and history-free behaviour");
        Console.WriteLine("PASS excavate: ExcavateRules + " + Collectibles.Length + " collectibles + " + Treasures.Length +
            " treasures + " + Enchantments.Length + " enchantments registered and verified (" +
            string.Join(" ", Collectibles.Select(c => c.Id)) + ")");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("excavate/" + name + ": " + error.Message, error); }
    }

    // ------------------------------------------------------------------ registration and official data

    private static void Registration()
    {
        Check(Collectibles.Length == 23 && Treasures.Length == 25 && Enchantments.Length == 14,
            "fixture: 23 collectibles, 25 treasure tokens and 14 enchantments");

        void WildOnly(Card card, string id, params CardClass[] legalOwners)
        {
            Check(card.Implemented && card.ExcludeFromLegacyRandomPools && card.Collectible,
                id + " is registered implemented/collectible and out of legacy random pools");
            Check((int)card.Set == WildWest, id + " belongs to WILD_WEST (1892)");
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(id), id + " is a Wild printing and constructed-admitted");
            foreach (var owner in legalOwners)
                Check(CardClassRules.IsAllowedInDeck(card, owner), id + " legal in " + owner + " deck");
            Check(!OfflinePoolPolicy.Load().IsStandard(card) && !StandardSets.CollectibleIds.Contains(id)
                && !Cards.StandardSets.Contains(card.Set), id + " stays out of Standard at 37.2");
            Check(EffectModules.ByDbfId.GetValueOrDefault(card.AssetId) == id, id + " registered as an effect module");
        }

        foreach (var (id, dbf) in Collectibles)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.AssetId == dbf && card.Id == id, id + " dbf " + dbf + " identity");
            WildOnly(card, id, id == "DEEP_007" ? new[] { CardClass.PALADIN, CardClass.SHAMAN } : new[] { card.Class });
        }
        foreach (var (id, dbf) in Enchantments)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.AssetId == dbf && card.Id == id, id + " dbf " + dbf + " identity");
            Check(card.Implemented && card.ExcludeFromLegacyRandomPools && !card.Collectible && card.Type == CardType.ENCHANTMENT && (int)card.Set == WildWest,
                id + " registered implemented non-collectible WILD_WEST enchantment");
        }
        foreach (var (id, dbf) in Treasures)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.AssetId == dbf && card.Id == id, id + " dbf " + dbf + " identity");
            Check(card.Implemented && !card.Collectible, id + " registered implemented non-collectible treasure");
            Check(id == "WW_001t" || card.ExcludeFromLegacyRandomPools, id + " is out of the legacy random pools");
            Check((int)card.Set == WildWest && card[(GameTag)ExcavateRules.TreasureTagId] == 1, id + " official treasure tag 2823 = 1");
        }

        // Pool table: six Common, six Rare, six Epic; seven class-unique Legendary treasures; no other class has one.
        var legendary = new Dictionary<CardClass, string>
        {
            { CardClass.DEATHKNIGHT, "WW_001t26" }, { CardClass.MAGE, "WW_001t24" }, { CardClass.PALADIN, "DEEP_999t4" },
            { CardClass.ROGUE, "WW_001t23" }, { CardClass.SHAMAN, "DEEP_999t5" }, { CardClass.WARLOCK, "WW_001t25" },
            { CardClass.WARRIOR, "WW_001t27" }
        };
        var seen = new HashSet<string>();
        foreach (var cls in new[] { CardClass.DEATHKNIGHT, CardClass.DRUID, CardClass.HUNTER, CardClass.MAGE, CardClass.PALADIN,
            CardClass.PRIEST, CardClass.ROGUE, CardClass.SHAMAN, CardClass.WARLOCK, CardClass.WARRIOR, CardClass.DEMONHUNTER })
        {
            var c = new GameStub(cls);
            int cycle = legendary.ContainsKey(cls) ? 4 : 3;
            Check(ExcavateRules.CycleLength(c.Controller) == cycle, cls + " cycle length " + cycle);
            for (int tier = 0; tier < 3; tier++)
            {
                var pool = ExcavateRules.PoolFor(c.Controller, tier);
                Check(pool.Length == 6, cls + " tier " + tier + " has six treasures");
                foreach (var id in pool)
                {
                    var card = Cards.FromId(id);
                    Check(card != null && card.Rarity == ExcavateRules.RarityOfTier(tier) && card.Cost == tier + 1,
                        id + " matches tier " + tier + " rarity/cost");
                }
            }
            var fourth = ExcavateRules.PoolFor(c.Controller, 3);
            if (legendary.TryGetValue(cls, out string expected))
            {
                Check(fourth.Length == 1 && fourth[0] == expected, cls + " fourth Excavate yields its unique legendary " + expected);
                var lc = Cards.FromId(expected);
                Check(lc.Class == cls && lc.Rarity == Rarity.LEGENDARY && lc.Cost == 4 && lc.Type == CardType.MINION, expected + " is the 4-mana " + cls + " legendary minion");
            }
            else
                Check(fourth.Length == 0, cls + " has no legendary treasure");
        }
        foreach (var id in ExcavateRules.CommonPool.Concat(ExcavateRules.RarePool).Concat(ExcavateRules.EpicPool).Concat(ExcavateRules.LegendaryPool.Values))
            Check(seen.Add(id), id + " appears in exactly one pool slot");
        Check(seen.Count == 25 && seen.SetEquals(Treasures.Select(t => t.Id)), "the 25 official treasures are exactly the pool table");

        // Declared official names/schools/tags used by the scripts.
        Check(Cards.FromId("WW_001").Name == "Kobold Miner" && Cards.FromId("WW_001").ATK == 1 && Cards.FromId("WW_001").Health == 1, "WW_001 is the official 2-mana 1/1 Kobold Miner");
        Check(Cards.FromId("WW_412").ATK == 1 && Cards.FromId("WW_412").Health == 3, "WW_412 is the official 1/3 weapon");
        Check(Cards.FromId("DEEP_999t4").Class == CardClass.PALADIN && Cards.FromId("DEEP_999t5").Class == CardClass.SHAMAN, "DEEP_999t4/t5 are the Paladin/Shaman legendaries");
        Check(Cards.FromId("WW_003").Implemented && Cards.FromId("WW_437t").Implemented, "WW_003 and WW_437t are already implemented by WildWestBatch");
        Check(Cards.FromId("WW_001t").Implemented && EffectModules.ByDbfId[98738] == "WW_001t", "WW_001t Rock is already implemented by Rockskipper (THE_LOST_CITY) and reused");
        Check(Cards.FromId("LOEA10_3").Name == "Murloc Tinyfin" && Cards.FromId("LOEA10_3").ATK == 1 && Cards.FromId("LOEA10_3").Health == 1
            && Cards.FromId("LOEA10_3").IsRace(Race.MURLOC), "DEEP_007's 1/1 Murloc token (Murloc Tinyfin, engine printing LOEA10_3; official CORE_LOEA10_3 dbf 69723) exists");
    }

    // Minimal controller holder for pool lookups that only need HeroClass (a real game/controller follows).
    private sealed class GameStub
    {
        internal readonly Controller Controller;
        internal GameStub(CardClass cls)
        {
            var game = NewGame(cls);
            Controller = game.Player1;
        }
    }

    // ------------------------------------------------------------------ tier progression

    private static readonly Dictionary<CardClass, string> LegendaryByClass = new Dictionary<CardClass, string>
    {
        { CardClass.DEATHKNIGHT, "WW_001t26" }, { CardClass.MAGE, "WW_001t24" }, { CardClass.PALADIN, "DEEP_999t4" },
        { CardClass.ROGUE, "WW_001t23" }, { CardClass.SHAMAN, "DEEP_999t5" }, { CardClass.WARLOCK, "WW_001t25" },
        { CardClass.WARRIOR, "WW_001t27" }
    };

    private static void TierProgression()
    {
        foreach (var cls in new[] { CardClass.DEATHKNIGHT, CardClass.MAGE, CardClass.PALADIN, CardClass.ROGUE, CardClass.SHAMAN,
            CardClass.WARLOCK, CardClass.WARRIOR, CardClass.DRUID, CardClass.HUNTER, CardClass.PRIEST, CardClass.DEMONHUNTER })
        {
            int cycle = LegendaryByClass.ContainsKey(cls) ? 4 : 3;
            var g = NewGame(cls, p1Hand: Enumerable.Repeat("WW_001", 8).ToArray());
            var p = g.Player1;
            Check(ExcavateRules.Count(p) == 0 && ExcavateRules.NextTier(p) == 0, cls + " starts at Common");
            for (int i = 0; i < 8; i++)
            {
                int tier = i % cycle;
                var before = HandIds(p);
                Check(p.HandZone.Any(x => x.Card.Id == "WW_001"),
                    cls + " iteration " + i + " has a WW_001 in hand; hand=[" + string.Join(",", p.HandZone.Select(x => x.Card.Id)) + "] count=" + p.HandZone.Count + " excavated=" + ExcavateRules.Count(p));
                PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
                var treasure = NewlyAddedTreasure(p, before);
                Check(p.HandZone.Count == 8, cls + " iter " + i + " hand count " + p.HandZone.Count + " [" + string.Join(",", p.HandZone.Select(x => x.Card.Id)) + "]");
                Check(ExcavateRules.Count(p) == i + 1, cls + " Excavate " + (i + 1) + " counted");
                Check(treasure.Card.Rarity == ExcavateRules.RarityOfTier(tier), cls + " Excavate " + (i + 1) + " rarity tier " + tier);
                Check(treasure.Card.Cost == tier + 1 && treasure.Cost == tier + 1, cls + " Excavate " + (i + 1) + " treasure costs " + (tier + 1));
                Check(ExcavateRules.PoolFor(p, tier).Contains(treasure.Card.Id), cls + " Excavate " + (i + 1) + " treasure from tier pool");
                if (tier == 3)
                    Check(treasure.Card.Id == LegendaryByClass[cls], cls + " fourth Excavate is its unique legendary " + LegendaryByClass[cls]);
                Check(ExcavateRules.NextTier(p) == (i + 1) % cycle, cls + " next tier after " + (i + 1) + " Excavates");
                Check(ExcavateRules.HasExcavatedTwice(p) == (i + 1 >= 2), cls + " 'Excavated twice' after " + (i + 1));
                // Free the board slot so the eighth (and any later) card can be played.
                Kill(g, p.BoardZone.GetAll().Single(m => m.Card.Id == "WW_001"));
            }
            Check(ExcavateRules.Count(p) == 8, cls + " cumulative counter is 8 after 8 Excavates");
            Check(p.HandZone.Count == 8 && p.HandZone.All(x => x.Card[(GameTag)ExcavateRules.TreasureTagId] == 1),
                cls + " eight treasures in hand: count=" + p.HandZone.Count + " [" + string.Join(",", p.HandZone.Select(x => x.Card.Id + ":" + x.Card[(GameTag)ExcavateRules.TreasureTagId])) + "]");
        }
    }

    private static void RandomPools()
    {
        var seenCommon = new HashSet<string>();
        var seenRare = new HashSet<string>();
        var seenEpic = new HashSet<string>();
        for (int seed = 1; seed <= 60; seed++)
        {
            var g = NewGame(CardClass.DRUID, p1Hand: Array.Empty<string>(), seed: seed);
            var p = g.Player1;
            for (int tier = 0; tier < 3; tier++)
            {
                var treasure = ExcavateRules.Excavate(g, p, p.Hero);
                Check(treasure != null && treasure.Zone == p.HandZone, "Excavate adds a treasure to hand");
                Check(treasure.Card.Rarity == ExcavateRules.RarityOfTier(tier), "direct Excavate tier " + tier + " rarity");
                (tier == 0 ? seenCommon : tier == 1 ? seenRare : seenEpic).Add(treasure.Card.Id);
            }
        }
        Check(seenCommon.Count == 6 && seenCommon.SetEquals(ExcavateRules.CommonPool), "all six Common treasures roll");
        Check(seenRare.Count == 6 && seenRare.SetEquals(ExcavateRules.RarePool), "all six Rare treasures roll");
        Check(seenEpic.Count == 6 && seenEpic.SetEquals(ExcavateRules.EpicPool), "all six Epic treasures roll");
        Check(ExcavateRules.CommonPool.All(id => Cards.FromId(id).Rarity == Rarity.COMMON && Cards.FromId(id).Cost == 1), "Common pool rarity/cost");
        Check(ExcavateRules.RarePool.All(id => Cards.FromId(id).Rarity == Rarity.RARE && Cards.FromId(id).Cost == 2), "Rare pool rarity/cost");
        Check(ExcavateRules.EpicPool.All(id => Cards.FromId(id).Rarity == Rarity.EPIC && Cards.FromId(id).Cost == 3), "Epic pool rarity/cost");

        // Full hand: the Excavated treasure is burned, but the Excavate still counts and advances the tier.
        var full = NewGame(CardClass.WARRIOR, p1Hand: Enumerable.Repeat(Yeti, 10).ToArray());
        var p1 = full.Player1;
        Check(p1.HandZone.Count == 10 && p1.HandZone.IsFull, "fixture: full hand");
        var burned = ExcavateRules.Excavate(full, p1, p1.Hero);
        Check(burned != null && burned.Zone == p1.GraveyardZone, "treasure burned to graveyard when the hand is full");
        Check(p1.HandZone.Count == 10 && !p1.HandZone.Any(x => x.Card[(GameTag)ExcavateRules.TreasureTagId] == 1), "full hand unchanged, no treasure kept");
        Check(ExcavateRules.Count(p1) == 1 && ExcavateRules.NextTier(p1) == 1, "burned Excavate still counted and advanced the tier");
        for (int i = 0; i < 4; i++) p1.HandZone.Remove(p1.HandZone.First());
        var rare = ExcavateRules.Excavate(full, p1, p1.Hero);
        Check(rare.Zone == p1.HandZone && rare.Card.Rarity == Rarity.RARE, "next Excavate after the burn yields the Rare tier");
    }

    // ------------------------------------------------------------------ simple Excavate cards

    private static void ExcavateCards()
    {
        // WW_001 狗头人矿工: 2-mana 1/1 Battlecry Excavate.
        {
            var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_001" });
            var p = g.Player1;
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            var m = p.BoardZone.GetAll().Single();
            Check(m.Card.Id == "WW_001" && m.AttackDamage == 1 && m.Health == 1, "WW_001 enters as a 1/1");
            var t = NewlyAddedTreasure(p, before);
            Check(t.Card.Rarity == Rarity.COMMON && ExcavateRules.Count(p) == 1, "WW_001 Battlecry Excavated a Common treasure");
        }
        // WW_002 破地钻机: 5-mana 6/5 Rush Battlecry Excavate.
        {
            var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_002" });
            var p = g.Player1;
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "WW_002"), mana: 10);
            var m = p.BoardZone.GetAll().Single();
            Check(m.Card.Id == "WW_002" && m.AttackDamage == 6 && m.Health == 5 && m[GameTag.RUSH] == 1, "WW_002 is a 6/5 Rush");
            NewlyAddedTreasure(p, before);
            Check(ExcavateRules.Count(p) == 1, "WW_002 Battlecry Excavated");
        }
        // WW_009 低温贮藏: Freeze an enemy (hero or minion), Excavate.
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_009" });
            var p = g.Player1;
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "WW_009"), p.Opponent.Hero, mana: 10);
            Check(p.Opponent.Hero[GameTag.FROZEN] == 1, "WW_009 freezes the enemy hero");
            NewlyAddedTreasure(p, before);
            Check(ExcavateRules.Count(p) == 1, "WW_009 Excavated");
        }
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_009" }, p2Board: new[] { Yeti });
            var p = g.Player1;
            var before = HandIds(p);
            var yeti = p.Opponent.BoardZone.GetAll().Single();
            PlayFromHand(g, p, InHand(p, "WW_009"), yeti, mana: 10);
            Check(yeti[GameTag.FROZEN] == 1 && ExcavateRules.Count(p) == 1, "WW_009 freezes the enemy minion and Excavates");
            NewlyAddedTreasure(p, before);
        }
        // WW_322 骷髅矿工: Battlecry Excavate a treasure, it costs (0). Repeated Battlecry (Brann) Excavates twice, both (0).
        {
            var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_322" });
            var p = g.Player1;
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "WW_322"), mana: 10);
            var t = NewlyAddedTreasure(p, before);
            Check(t.Cost == 0 && t.Card.Rarity == Rarity.COMMON, "WW_322's treasure costs (0)");
            Check(ExcavateRules.Count(p) == 1, "WW_322 Excavated once");
        }
        {
            var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_322" });
            var p = g.Player1;
            p.ExtraBattlecry = true;
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "WW_322"), mana: 10);
            var added = p.HandZone.Where(x => !before.Contains(x.Id)).ToArray();
            Check(added.Length == 2 && added.All(x => x.Cost == 0), "Brann WW_322 Excavates twice and both treasures cost (0)");
            Check(added.Any(x => x.Card.Rarity == Rarity.COMMON) && added.Any(x => x.Card.Rarity == Rarity.RARE), "Brann WW_322 yields Common then Rare");
            Check(ExcavateRules.Count(p) == 2, "Brann WW_322 counted twice");
        }
        // WW_334 加固护板: Gain 6 Armor, Excavate.
        {
            var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_334" });
            var p = g.Player1;
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "WW_334"), mana: 10);
            Check(p.Hero.Armor == 6, "WW_334 grants 6 Armor");
            NewlyAddedTreasure(p, before);
            Check(ExcavateRules.Count(p) == 1, "WW_334 Excavated");
        }
        // WW_352 自埋自收: Deal $3 damage, Excavate (any target; Spell Damage +1 -> 4).
        {
            var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_352" });
            var p = g.Player1;
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "WW_352"), p.Opponent.Hero, mana: 10);
            Check(p.Opponent.Hero.Health == 27, "WW_352 deals 3 to the enemy hero");
            NewlyAddedTreasure(p, before);
            Check(ExcavateRules.Count(p) == 1, "WW_352 Excavated");
        }
        {
            var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_352" }, p1Board: new[] { Thalnos }, p2Board: new[] { Yeti });
            var p = g.Player1;
            var yeti = p.Opponent.BoardZone.GetAll().Single();
            PlayFromHand(g, p, InHand(p, "WW_352"), yeti, mana: 10);
            Check(yeti.Damage == 4, "WW_352 deals 4 with Spell Damage +1");
            Check(ExcavateRules.Count(p) == 1, "WW_352 (Spell Damage) Excavated");
        }
        // WW_378 列车烟囱: Deal $1 to a minion; only a lethal hit Excavates (Divine Shield / survival: no Excavate).
        {
            var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_378" }, p2Board: new[] { Boar });
            var p = g.Player1;
            var before = HandIds(p);
            var boar = p.Opponent.BoardZone.GetAll().Single();
            PlayFromHand(g, p, InHand(p, "WW_378"), boar, mana: 10);
            Check(ExcavateRules.Count(p) == 1 && p.Opponent.BoardZone.Count == 0, "WW_378 lethal hit Excavated and killed the 1/1");
            NewlyAddedTreasure(p, before);
        }
        {
            var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_378" }, p2Board: new[] { Croc });
            var p = g.Player1;
            var croc = p.Opponent.BoardZone.GetAll().Single();
            PlayFromHand(g, p, InHand(p, "WW_378"), croc, mana: 10);
            Check(croc.Health == 2 && ExcavateRules.Count(p) == 0 && !p.HandZone.Any(x => x.Card[(GameTag)ExcavateRules.TreasureTagId] == 1),
                "WW_378 non-lethal hit does not Excavate");
        }
        {
            var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_378" }, p1Board: new[] { Thalnos }, p2Board: new[] { Raptor });
            var p = g.Player1;
            var raptor = p.Opponent.BoardZone.GetAll().Single();
            PlayFromHand(g, p, InHand(p, "WW_378"), raptor, mana: 10);
            Check(ExcavateRules.Count(p) == 1 && p.Opponent.BoardZone.Count == 0, "WW_378 at Spell Damage +1 deals 2, kills the 3/2 Raptor and Excavates");
        }
        {
            var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_378" }, p1Board: new[] { Boar });
            var p = g.Player1;
            var boar = p.BoardZone.GetAll().Single();
            PlayFromHand(g, p, InHand(p, "WW_378"), boar, mana: 10);
            Check(ExcavateRules.Count(p) == 1 && p.BoardZone.Count == 0, "WW_378 may target a friendly minion; its death Excavates");
        }
        // WW_380 起爆炸药: destroy a damaged enemy minion, Excavate. Only damaged enemy minions are legal targets.
        {
            var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_380" }, p2Board: new[] { Yeti, Croc });
            var p = g.Player1;
            var yeti = p.Opponent.BoardZone.GetAll().First(m => m.Card.Id == Yeti);
            var croc = p.Opponent.BoardZone.GetAll().First(m => m.Card.Id == Croc);
            yeti.Damage = 2;
            var card = InHand(p, "WW_380");
            GiveMana(p, 10);
            var options = PlayOptions(p, card);
            Check(options.Length >= 1 && options.All(o => o.Target?.Id == yeti.Id),
                "WW_380 only offers the damaged enemy minion as target; options=[" + string.Join(";", options.Select(o => (o.Target?.Card.Id ?? "null") + "#" + (o.Target?.Id ?? 0))) + "] yeti=" + yeti.Id + " croc=" + croc.Id);
            var before = HandIds(p);
            PlayFromHand(g, p, card, yeti, mana: 10);
            Check(yeti.Zone == p.Opponent.GraveyardZone && croc.Zone == p.Opponent.BoardZone, "WW_380 destroys the damaged enemy minion only");
            Check(ExcavateRules.Count(p) == 1, "WW_380 Excavated");
            NewlyAddedTreasure(p, before);
        }
        {
            var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_380" }, p1Board: new[] { Croc }, p2Board: new[] { Boar });
            var p = g.Player1;
            p.BoardZone.GetAll().Single().Damage = 1;
            GiveMana(p, 10);
            Check(PlayOptions(p, InHand(p, "WW_380")).Length == 0, "WW_380 unplayable without a damaged enemy minion");
        }
        // WW_412 血石牌铁铲: 1-mana 1/3 weapon, Deathrattle Excavate.
        {
            var g = NewGame(CardClass.ROGUE, p1Hand: new[] { "WW_412" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_412"), mana: 10);
            Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "WW_412" && p.Hero.Weapon[GameTag.ATK] == 1 && p.Hero.Weapon.Durability == 3,
                "WW_412 equips as a 1/3 weapon");
            Check(ExcavateRules.Count(p) == 0, "equipping the weapon does not Excavate");
            var before = HandIds(p);
            p.Hero.Weapon.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(p.Hero.Weapon == null && ExcavateRules.Count(p) == 1, "WW_412 Deathrattle Excavated when the weapon was destroyed");
            NewlyAddedTreasure(p, before);
        }
        // WW_442 钻拳莫尔葛: 4/5 Taunt Demon/Mech, Deathrattle Excavate; full hand burns the treasure.
        {
            var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_442" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_442"), mana: 10);
            var boss = p.BoardZone.GetAll().Single();
            Check(boss.Card.Id == "WW_442" && boss.AttackDamage == 4 && boss.Health == 5 && boss[GameTag.TAUNT] == 1, "WW_442 is a 4/5 Taunt");
            var before = HandIds(p);
            Kill(g, boss);
            Check(ExcavateRules.Count(p) == 1, "WW_442 Deathrattle Excavated");
            NewlyAddedTreasure(p, before);
        }
        {
            var g = NewGame(CardClass.WARLOCK, p1Hand: Enumerable.Repeat(Yeti, 10).ToArray(), p1Board: new[] { "WW_442" });
            var p = g.Player1;
            var boss = p.BoardZone.GetAll().Single();
            Kill(g, boss);
            Check(ExcavateRules.Count(p) == 1 && p.HandZone.Count == 10, "WW_442 Deathrattle with a full hand burns the treasure but counts the Excavate");
            Check(p.GraveyardZone.Any(c => c.Card[(GameTag)ExcavateRules.TreasureTagId] == 1), "burned treasure is in the graveyard");
        }
        // DEEP_009 向下深挖: Deal $8 damage to a minion, Excavate. Any minion (friendly target allowed).
        {
            var g = NewGame(CardClass.SHAMAN, p1Hand: new[] { "DEEP_009" }, p1Board: new[] { Ogre }, p2Board: new[] { Yeti });
            var p = g.Player1;
            var yeti = p.Opponent.BoardZone.GetAll().Single();
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "DEEP_009"), yeti, mana: 10);
            Check(yeti.Zone == p.Opponent.GraveyardZone, "DEEP_009's 8 damage kills a 4/5");
            NewlyAddedTreasure(p, before);
            Check(ExcavateRules.Count(p) == 1, "DEEP_009 Excavated");
        }
        {
            var g = NewGame(CardClass.SHAMAN, p1Hand: new[] { "DEEP_009" }, p1Board: new[] { Ogre });
            var p = g.Player1;
            var ogre = p.BoardZone.GetAll().Single();
            PlayFromHand(g, p, InHand(p, "DEEP_009"), ogre, mana: 10);
            Check(ogre.Zone == p.GraveyardZone && ExcavateRules.Count(p) == 1, "DEEP_009 may target a friendly minion");
        }
        // DEEP_018 魔菇采掘: Give a minion Divine Shield, Excavate. Any minion may be targeted.
        {
            var g = NewGame(CardClass.PALADIN, p1Hand: new[] { "DEEP_018" }, p1Board: new[] { Boar }, p2Board: new[] { Yeti });
            var p = g.Player1;
            var boar = p.BoardZone.GetAll().Single();
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "DEEP_018"), boar, mana: 10);
            Check(boar[GameTag.DIVINE_SHIELD] == 1, "DEEP_018 gives the friendly minion Divine Shield");
            NewlyAddedTreasure(p, before);
            Check(ExcavateRules.Count(p) == 1, "DEEP_018 Excavated");
        }
        {
            var g = NewGame(CardClass.PALADIN, p1Hand: new[] { "DEEP_018" }, p2Board: new[] { Yeti });
            var p = g.Player1;
            var yeti = p.Opponent.BoardZone.GetAll().Single();
            PlayFromHand(g, p, InHand(p, "DEEP_018"), yeti, mana: 10);
            Check(yeti[GameTag.DIVINE_SHIELD] == 1 && ExcavateRules.Count(p) == 1, "DEEP_018 may also give an enemy minion Divine Shield");
        }
        // DEEP_033 化石水晶龙: randomly gain two Bonus Effects, Excavate; Brann repeats both clauses.
        {
            var g = NewGame(CardClass.PALADIN, p1Hand: new[] { "DEEP_033" });
            var p = g.Player1;
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "DEEP_033"), mana: 10);
            var m = p.BoardZone.GetAll().Single();
            int active = BonusEffects.Pool.Count(k => BonusEffects.Active(m, k));
            Check(m.Card.Id == "DEEP_033" && active == 2, "DEEP_033 gained two random Bonus Effects (" + active + ")");
            NewlyAddedTreasure(p, before);
            Check(ExcavateRules.Count(p) == 1, "DEEP_033 Excavated");
        }
        {
            var g = NewGame(CardClass.PALADIN, p1Hand: new[] { "DEEP_033" });
            var p = g.Player1;
            p.ExtraBattlecry = true;
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "DEEP_033"), mana: 10);
            var m = p.BoardZone.GetAll().Single();
            int active = BonusEffects.Pool.Count(k => BonusEffects.Active(m, k));
            var added = p.HandZone.Where(x => !before.Contains(x.Id)).ToArray();
            Check(active == 4 && added.Length == 2 && added.Any(x => x.Card.Rarity == Rarity.COMMON) && added.Any(x => x.Card.Rarity == Rarity.RARE),
                "Brann DEEP_033 grants four Bonus Effects and Excavates twice (Common then Rare)");
        }
    }

    // ------------------------------------------------------------------ "Excavated twice" payoffs

    private static void ExcavatePayoffs()
    {
        // WW_349 荒芜之地乱斗打手: Brawl; always wins after two Excavates.
        {
            bool sawBrawlerSurvive = false, sawBrawlerDie = false;
            for (int seed = 1; seed <= 24; seed++)
            {
                var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_349" }, p1Board: new[] { Boar, Croc },
                    p2Board: new[] { Yeti, Raptor }, seed: seed);
                var p = g.Player1;
                PlayFromHand(g, p, InHand(p, "WW_349"), mana: 10);
                var remaining = p.BoardZone.GetAll().Concat(p.Opponent.BoardZone.GetAll()).ToArray();
                Check(remaining.Length == 1, "WW_349 without two Excavates leaves exactly one minion from the brawl");
                if (remaining[0].Card.Id == "WW_349") sawBrawlerSurvive = true; else sawBrawlerDie = true;
            }
            Check(sawBrawlerSurvive && sawBrawlerDie, "WW_349 without two Excavates is a random brawl (Brawler wins and loses across seeds)");
        }
        foreach (int excavates in new[] { 1, 2 })
        {
            var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_001", "WW_001", "WW_349" }, p1Board: new[] { Boar },
                p2Board: new[] { Yeti, Raptor });
            var p = g.Player1;
            for (int i = 0; i < excavates; i++) PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "WW_349"), mana: 10);
            var remaining = p.BoardZone.GetAll().Concat(p.Opponent.BoardZone.GetAll()).ToArray();
            if (excavates == 2)
                Check(remaining.Length == 1 && remaining[0].Card.Id == "WW_349" && p.Opponent.BoardZone.Count == 0,
                    "WW_349 always wins after two Excavates; every other minion is destroyed");
            else
                Check(remaining.Length == 1, "WW_349 with only one Excavate still brawls normally");
        }

        // WW_356 泥犁耕牛: after two Excavates, next card this turn costs (7) less; one-use; expires at end of turn.
        {
            var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_356", "WW_349", "WW_349" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_356"), mana: 10);
            Check(InHand(p, "WW_349").Cost == 7 && !(p.AppliedEnchantments?.Any(e => e.Card.Id == "WW_356e") ?? false),
                "WW_356 without two Excavates gives no discount");
        }
        {
            var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_001", "WW_001", "WW_356", "WW_349", "WW_349" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "WW_356"), mana: 10);
            Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "WW_356e") == true, "WW_356's one-turn actor WW_356e is attached");
            Check(InHand(p, "WW_349").Cost == 0, "WW_356 makes the next card cost (7) less: 7 -> 0");
            GiveMana(p, 10);
            PlayFromHand(g, p, InHand(p, "WW_349"), mana: 10);
            Check(p.UsedMana == 0, "the discounted next card was paid at 0");
            Check(InHand(p, "WW_349").Cost == 7, "the discount is one-use; the following card is back to 7");
        }
        {
            var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_001", "WW_001", "WW_356", "WW_349" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "WW_356"), mana: 10);
            Check(InHand(p, "WW_349").Cost == 0, "WW_356 discount active this turn");
            EndTurn(g, p);
            EndTurn(g, p.Opponent);
            Check(InHand(p, "WW_349").Cost == 7, "WW_356's discount expires at end of turn");
        }
        {
            // Exactly one Excavate is not enough.
            var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_001", "WW_356", "WW_349" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "WW_356"), mana: 10);
            Check(InHand(p, "WW_349").Cost == 7, "WW_356 needs two Excavates");
        }

        // WW_413 古董投手: conditional targeted Battlecry destroy.
        {
            var g = NewGame(CardClass.ROGUE, p1Hand: new[] { "WW_413" }, p2Board: new[] { Yeti });
            var p = g.Player1;
            var card = InHand(p, "WW_413");
            GiveMana(p, 10);
            var options = PlayOptions(p, card);
            Check(options.Length == 1 && options[0].Target == null, "WW_413 without two Excavates offers only the untargeted play");
            PlayFromHand(g, p, card, mana: 10);
            Check(p.Opponent.BoardZone.Count == 1 && p.Opponent.BoardZone.GetAll().Single().Card.Id == Yeti, "WW_413 without the condition destroys nothing");
        }
        {
            var g = NewGame(CardClass.ROGUE, p1Hand: new[] { "WW_001", "WW_413" }, p2Board: new[] { Yeti });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            var card = InHand(p, "WW_413");
            GiveMana(p, 10);
            var options = PlayOptions(p, card);
            Check(options.Length >= 1 && options.All(o => o.Target == null),
                "WW_413 with only one Excavate still has no destroy target; options=[" + string.Join(";", options.Select(o => (o.Target?.Card.Id ?? "null") + "#" + (o.Target?.Id ?? 0))) + "]");
        }
        {
            var g = NewGame(CardClass.ROGUE, p1Hand: new[] { "WW_001", "WW_001", "WW_413" }, p2Board: new[] { Yeti });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            var card = InHand(p, "WW_413");
            var yeti = p.Opponent.BoardZone.GetAll().Single();
            GiveMana(p, 10);
            var options = PlayOptions(p, card);
            Check(options.Any(o => o.Target?.Id == yeti.Id),
                "WW_413 after two Excavates offers the enemy minion as target; options=[" + string.Join(";", options.Select(o => (o.Target?.Card.Id ?? "null") + "#" + (o.Target?.Id ?? 0))) + "] yeti=" + yeti.Id);
            PlayFromHand(g, p, card, yeti, mana: 10);
            Check(yeti.Zone == p.Opponent.GraveyardZone && ExcavateRules.Count(p) == 2, "WW_413 destroys the targeted enemy minion");
        }

        // WW_437 列车司机杰里: after two Excavates, summon six 3/3 Rush Tram Cars; board cap respected.
        {
            var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_437" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_437"), mana: 10);
            Check(p.BoardZone.Count == 1 && p.BoardZone.GetAll().Single().Card.Id == "WW_437", "WW_437 without two Excavates summons no Tram Cars");
        }
        {
            var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_001", "WW_001", "WW_437" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            Kill(g, p.BoardZone.GetAll().Single(m => m.Card.Id == "WW_001"));
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            Kill(g, p.BoardZone.GetAll().Single(m => m.Card.Id == "WW_001"));
            PlayFromHand(g, p, InHand(p, "WW_437"), mana: 10);
            var cars = p.BoardZone.GetAll().Where(m => m.Card.Id == "WW_437t").ToArray();
            Check(cars.Length == 6 && p.BoardZone.Count == 7, "WW_437 after two Excavates summons six Tram Cars (board full at 7)");
            Check(cars.All(c => c.AttackDamage == 3 && c.Health == 3 && c[GameTag.RUSH] == 1), "each Tram Car is a 3/3 with Rush");
        }
        {
            var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_001", "WW_001", "WW_437" }, p1Board: new[] { Boar, Croc, Raptor });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            Kill(g, p.BoardZone.GetAll().Single(m => m.Card.Id == "WW_001"));
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            Kill(g, p.BoardZone.GetAll().Single(m => m.Card.Id == "WW_001"));
            PlayFromHand(g, p, InHand(p, "WW_437"), mana: 10);
            var cars = p.BoardZone.GetAll().Where(m => m.Card.Id == "WW_437t").ToArray();
            Check(cars.Length == 3 && p.BoardZone.Count == 7, "WW_437's six summons are capped by board space (3 free slots -> 3 Tram Cars)");
        }
        {
            var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_001", "WW_437" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "WW_437"), mana: 10);
            Check(!p.BoardZone.Any(m => m.Card.Id == "WW_437t"), "WW_437 with only one Excavate summons no Tram Cars");
        }

        // DEEP_007 无畏爵士芬利: after two Excavates, transform all enemy minions into 1/1 Murlocs.
        {
            var g = NewGame(CardClass.PALADIN, p1Hand: new[] { "DEEP_007" }, p2Board: new[] { Yeti, Ogre });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "DEEP_007"), mana: 10);
            Check(p.Opponent.BoardZone.GetAll().Select(m => m.Card.Id).OrderBy(x => x).SequenceEqual(new[] { Ogre, Yeti }.OrderBy(x => x)),
                "DEEP_007 without two Excavates leaves enemy minions unchanged");
        }
        {
            var g = NewGame(CardClass.PALADIN, p1Hand: new[] { "WW_001", "WW_001", "DEEP_007" }, p2Board: new[] { Yeti, Ogre });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            var enemies = p.Opponent.BoardZone.GetAll().ToArray();
            PlayFromHand(g, p, InHand(p, "DEEP_007"), mana: 10);
            Check(p.Opponent.BoardZone.Count == 2, "DEEP_007 keeps two enemy minion slots");
            Check(enemies.All(m => m.Card.Id == "LOEA10_3" && m.Card.Type == CardType.MINION && m.Card.IsRace(Race.MURLOC)
                && m.AttackDamage == 1 && m.Health == 1), "DEEP_007 transforms all enemy minions into 1/1 Murlocs");
            Check(p.BoardZone.GetAll().Any(m => m.Card.Id == "DEEP_007" && m.AttackDamage == 2 && m.Health == 3), "DEEP_007 itself is unchanged");
        }
        {
            var g = NewGame(CardClass.SHAMAN, p1Hand: new[] { "WW_001", "WW_001", "DEEP_007" }, p2Board: new[] { Yeti });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "DEEP_007"), mana: 10);
            Check(p.Opponent.BoardZone.GetAll().Single().Card.Id == "LOEA10_3", "DEEP_007 works from its Shaman half as well");
        }

        // WW_432 神圣遗物学会研究员: after two Excavates, cast two random Mage Secrets (distinct, not already active).
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_432" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_432"), mana: 10);
            Check(p.SecretZone.Count == 0, "WW_432 without two Excavates casts no Secrets");
        }
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_001", "WW_001", "WW_432" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "WW_432"), mana: 10);
            var secrets = p.SecretZone.ToArray();
            Check(secrets.Length == 2, "WW_432 casts two Mage Secrets");
            Check(secrets.Select(s => s.Card.Id).Distinct().Count() == 2, "the two cast Secrets are distinct");
            Check(secrets.All(s => s.Card.Class == CardClass.MAGE && s.Card[GameTag.SECRET] == 1 && s.Card.Type == CardType.SPELL
                && s.Card.Implemented && s.Card.Collectible), "both are implemented collectible Mage Secrets");
            Check(ExcavateRules.Count(p) == 2, "WW_432 itself does not Excavate");
        }
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { Counterspell, "WW_001", "WW_001", "WW_432" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, Counterspell), mana: 10);
            Check(p.SecretZone.Count == 1 && p.SecretZone.Any(s => s.Card.Id == Counterspell), "fixture: Counterspell already active");
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "WW_432"), mana: 10);
            var secrets = p.SecretZone.ToArray();
            Check(secrets.Length == 3 && secrets.Select(s => s.Card.Id).Distinct().Count() == 3,
                "WW_432 never recasts an already active Mage Secret; all three active Secrets are distinct");
        }
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_001", "WW_432" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "WW_432"), mana: 10);
            Check(p.SecretZone.Count == 0, "WW_432 with only one Excavate casts no Secrets");
        }
    }

    // ------------------------------------------------------------------ WW_417 Drilly the Kid + Brann

    private static void DrillyAndBrann()
    {
        // Opening-hand Drilly (not Quickdraw): Battlecry Excavates once; Deathrattle Excavates again.
        {
            var g = NewGame(CardClass.ROGUE, p1Hand: new[] { "WW_417" });
            var p = g.Player1;
            var drilly = InHand(p, "WW_417");
            Check(!QuickdrawRules.IsActive(drilly), "opening-hand Drilly is not Quickdraw");
            var before = HandIds(p);
            PlayFromHand(g, p, drilly, mana: 10);
            var m = p.BoardZone.GetAll().Single();
            Check(m.Card.Id == "WW_417" && m.AttackDamage == 4 && m.Health == 3, "WW_417 enters as a 4/3");
            var first = NewlyAddedTreasure(p, before);
            Check(first.Card.Rarity == Rarity.COMMON && ExcavateRules.Count(p) == 1, "WW_417 Battlecry Excavated a Common treasure");
            var beforeDeath = HandIds(p);
            Kill(g, m);
            var second = NewlyAddedTreasure(p, beforeDeath);
            Check(second.Card.Rarity == Rarity.RARE && ExcavateRules.Count(p) == 2, "WW_417 Deathrattle Excavated a Rare treasure");
        }
        // Quickdraw (entered hand this turn): Battlecry + Quickdraw = two Excavates on play; Deathrattle the third.
        {
            var g = NewGame(CardClass.ROGUE, p1Hand: Array.Empty<string>());
            var p = g.Player1;
            AddToHand(p, "WW_417");
            var drilly = InHand(p, "WW_417");
            Check(QuickdrawRules.IsActive(drilly), "Drilly drawn/added this turn is Quickdraw-active");
            var before = HandIds(p);
            PlayFromHand(g, p, drilly, mana: 10);
            var added = p.HandZone.Where(x => !before.Contains(x.Id)).ToArray();
            Check(added.Length == 2, "Quickdraw Drilly Excavates twice on play");
            Check(added.Any(x => x.Card.Rarity == Rarity.COMMON) && added.Any(x => x.Card.Rarity == Rarity.RARE), "Quickdraw Drilly yields Common then Rare");
            Check(ExcavateRules.Count(p) == 2, "Quickdraw Drilly counted two Excavates");
            var m = p.BoardZone.GetAll().Single();
            var beforeDeath = HandIds(p);
            Kill(g, m);
            var third = NewlyAddedTreasure(p, beforeDeath);
            Check(third.Card.Rarity == Rarity.EPIC && ExcavateRules.Count(p) == 3, "Drilly Deathrattle is the third Excavate (Epic)");
        }
        // Brann repeats the Battlecry only: opening-hand Drilly -> two Battlecry Excavates.
        {
            var g = NewGame(CardClass.ROGUE, p1Hand: new[] { "WW_417" });
            var p = g.Player1;
            p.ExtraBattlecry = true;
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "WW_417"), mana: 10);
            var added = p.HandZone.Where(x => !before.Contains(x.Id)).ToArray();
            Check(added.Length == 2 && added.Any(x => x.Card.Rarity == Rarity.COMMON) && added.Any(x => x.Card.Rarity == Rarity.RARE),
                "Brann + non-Quickdraw Drilly: two Battlecry Excavates (Common, Rare), no Quickdraw");
            Check(ExcavateRules.Count(p) == 2, "Brann non-Quickdraw Drilly counted two Excavates");
        }
        // Brann + Quickdraw Drilly: Battlecry x2 plus one Quickdraw = three Excavates (Common, Rare, Epic).
        {
            var g = NewGame(CardClass.ROGUE, p1Hand: Array.Empty<string>());
            var p = g.Player1;
            p.ExtraBattlecry = true;
            AddToHand(p, "WW_417");
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "WW_417"), mana: 10);
            var added = p.HandZone.Where(x => !before.Contains(x.Id)).ToArray();
            Check(added.Length == 3, "Brann + Quickdraw Drilly Excavates three times on play (two Battlecry + one Quickdraw)");
            Check(added.Any(x => x.Card.Rarity == Rarity.COMMON) && added.Any(x => x.Card.Rarity == Rarity.RARE) && added.Any(x => x.Card.Rarity == Rarity.EPIC),
                "Brann + Quickdraw Drilly yields Common, Rare and Epic");
            Check(ExcavateRules.Count(p) == 3, "Brann + Quickdraw Drilly counted three Excavates");
            var beforeDeath = HandIds(p);
            Kill(g, p.BoardZone.GetAll().Single());
            var fourth = NewlyAddedTreasure(p, beforeDeath);
            Check(fourth.Card.Id == "WW_001t23" && ExcavateRules.Count(p) == 4, "the fourth Excavate from Drilly's Deathrattle is the Rogue legendary WW_001t23");
        }
        // Brann + plain Excavate Battlecry (WW_001): two Excavates, Common then Rare.
        {
            var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_001" });
            var p = g.Player1;
            p.ExtraBattlecry = true;
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            var added = p.HandZone.Where(x => !before.Contains(x.Id)).ToArray();
            Check(added.Length == 2 && added.Any(x => x.Card.Rarity == Rarity.COMMON) && added.Any(x => x.Card.Rarity == Rarity.RARE),
                "Brann repeats WW_001's Battlecry: Common then Rare");
            Check(ExcavateRules.Count(p) == 2, "Brann WW_001 counted twice");
        }
    }

    // ------------------------------------------------------------------ WW_324 Pile of Bones

    private static void PileOfBones()
    {
        var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_324", "WW_001", "WW_001", "WW_001" });
        var p = g.Player1;
        var bones = InHand(p, "WW_324");
        PlayFromHand(g, p, bones, mana: 10);
        Check(p.BoardZone.GetAll().Single().Card.Id == "WW_324" && p.BoardZone.GetAll().Single().AttackDamage == 2 && p.BoardZone.GetAll().Single().Health == 1,
            "WW_324 enters as a 2/1");
        Check(ExcavateRules.PendingPileOfBonesCount(p) == 0, "no pending respawn before Pile of Bones dies");
        Kill(g, (Minion)bones);
        Check(p.BoardZone.Count == 0 && ExcavateRules.PendingPileOfBonesCount(p) == 1, "Pile of Bones' Deathrattle arms one pending respawn (WW_324e)");

        // A non-Excavate play does not trigger the pending respawn.
        AddToHand(p, Yeti);
        PlayFromHand(g, p, InHand(p, Yeti), mana: 10);
        Check(ExcavateRules.PendingPileOfBonesCount(p) == 1, "pending WW_324e respawn stays armed after a non-Excavate play");
        Check(p.BoardZone.GetAll().All(m => m.Card.Id == Yeti), "no Pile of Bones before the next Excavate");

        var before = HandIds(p);
        PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
        Check(ExcavateRules.PendingPileOfBonesCount(p) == 0, "the next Excavate consumes the pending WW_324e respawn");
        var revived = p.BoardZone.GetAll().Where(m => m.Card.Id == "WW_324").ToArray();
        Check(revived.Length == 1 && revived[0].AttackDamage == 2 && revived[0].Health == 1 && revived[0].Zone == p.BoardZone,
            "the next Excavate summons a fresh 2/1 Pile of Bones again");
        NewlyAddedTreasure(p, before);
        Check(ExcavateRules.Count(p) == 1, "one Excavate counted");

        // The re-summoned Pile of Bones can die again and arm a new pending respawn for the following Excavate.
        Kill(g, revived[0]);
        Check(ExcavateRules.PendingPileOfBonesCount(p) == 1, "the re-summoned Pile of Bones arms a fresh pending respawn on death");
        PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
        Check(p.BoardZone.GetAll().Count(m => m.Card.Id == "WW_324") == 1 && ExcavateRules.Count(p) == 2, "second Excavate summons the re-armed Pile of Bones");

        // Two Pile of Bones deaths before the next Excavate summon two copies; the second copy's own pending is
        // consumed only by the following Excavate.
        var g2 = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_324", "WW_324", "WW_001" });
        var p2 = g2.Player1;
        PlayFromHand(g2, p2, InHand(p2, "WW_324"), mana: 10);
        PlayFromHand(g2, p2, InHand(p2, "WW_324"), mana: 10);
        Check(ExcavateRules.PendingPileOfBonesCount(p2) == 0, "nothing pending while both are alive");
        foreach (var pile in p2.BoardZone.GetAll().ToArray()) Kill(g2, pile);
        Check(p2.BoardZone.Count == 0 && ExcavateRules.PendingPileOfBonesCount(p2) == 2, "two deaths arm two pending WW_324e respawns");
        PlayFromHand(g2, p2, InHand(p2, "WW_001"), mana: 10);
        Check(ExcavateRules.PendingPileOfBonesCount(p2) == 0, "both pending respawns consumed by one Excavate");
        Check(p2.BoardZone.GetAll().Count(m => m.Card.Id == "WW_324") == 2, "two Pile of Bones deaths summon two fresh copies on the next Excavate");
        Check(p2.BoardZone.GetAll().Where(m => m.Card.Id == "WW_324").All(m => m.AttackDamage == 2 && m.Health == 1), "both copies are fresh 2/1s");
    }

    // ------------------------------------------------------------------ WW_375 Slagmaw the Slumbering

    private static void Slagmaw()
    {
        // Excavating accelerates the 6-turn Dormant clock by 2 turns per Excavate; reaching 0 awakens immediately.
        var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_375", "WW_001", "WW_001", "WW_001" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_375"), mana: 10);
        var m = p.BoardZone.Slots.OfType<Minion>().Single();
        Check(m.Card.Id == "WW_375" && m.AttackDamage == 16 && m.Health == 16 && m[GameTag.TAUNT] == 1 && m[GameTag.RUSH] == 1,
            "WW_375 enters as a 16/16 Rush Taunt");
        Check(m.IsDormant && m[GameTag.DORMANT] == 1 && m[GameTag.UNTOUCHABLE] == 1 && DormantRules.TurnsRemaining(m) == 6,
            "WW_375 enters Dormant with 6 turns remaining");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "WW_375e") != true && m.AppliedEnchantments?.Any(e => e.Card.Id == "WW_375e") == true,
            "WW_375e Slumbering helper is attached to the sleeper");
        var before = HandIds(p);
        PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
        NewlyAddedTreasure(p, before);
        Check(m.IsDormant && DormantRules.TurnsRemaining(m) == 4, "one Excavate reduces Dormant from 6 to 4 turns (2 turns sooner)");
        PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
        Check(m.IsDormant && DormantRules.TurnsRemaining(m) == 2, "second Excavate reduces Dormant to 2 turns");
        PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
        Check(!m.IsDormant && m[GameTag.DORMANT] == 0 && m[GameTag.UNTOUCHABLE] == 0, "third Excavate takes Remaining to 0 and awakens Slagmaw immediately");
        Check(m.Zone == p.BoardZone && m.AttackDamage == 16 && m.Health == 16 && !m.IsExhausted, "awakened Slagmaw is a ready 16/16 with Rush");
        Check(m.AppliedEnchantments?.Any(e => e.Card.Id == "WW_375e" || e.Card.Id == "WW_375e2") != true, "Dormant helper enchantments are removed on awakening");

        // Natural clock: start-of-controller-turn ticks (6 -> 5 -> ... -> 1 -> awakened).
        var g2 = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_375" });
        var p2 = g2.Player1;
        PlayFromHand(g2, p2, InHand(p2, "WW_375"), mana: 10);
        var m2 = p2.BoardZone.Slots.OfType<Minion>().Single();
        Check(m2.IsDormant && DormantRules.TurnsRemaining(m2) == 6, "natural clock: starts Dormant 6");
        for (int round = 1; round <= 5; round++)
        {
            PassRound(g2, p2);
            Check(m2.IsDormant && DormantRules.TurnsRemaining(m2) == 6 - round, "natural clock: after " + round + " controller turns remaining " + (6 - round));
        }
        PassRound(g2, p2);
        Check(!m2.IsDormant && m2.Zone == p2.BoardZone && m2.Health == 16, "natural clock: awakens on the sixth controller turn start");

        // Only the excavating controller's Slagmaw accelerates; the opponent's Excavate leaves it asleep.
        var g3 = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_375", "WW_001" }, p2Class: CardClass.MAGE,
            p2Hand: new[] { "WW_001" });
        var p3 = g3.Player1;
        PlayFromHand(g3, p3, InHand(p3, "WW_375"), mana: 10);
        var m3 = p3.BoardZone.Slots.OfType<Minion>().Single();
        EndTurn(g3, p3);
        var q3 = p3.Opponent;
        PlayFromHand(g3, q3, InHand(q3, "WW_001"), mana: 10);
        Check(ExcavateRules.Count(q3) == 1 && ExcavateRules.Count(p3) == 0, "opponent Excavated once");
        Check(m3.IsDormant && DormantRules.TurnsRemaining(m3) == 6, "opponent's Excavate does not accelerate Slagmaw");
    }

    // ------------------------------------------------------------------ WW_426 Blastmage Miner

    private static void Blastmage()
    {
        // Only the Miner in hand: after Excavate the hand holds exactly the new treasure -> 1 damage to the enemy hero.
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_426" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_426"), mana: 10);
            Check(p.BoardZone.GetAll().Single().Card.Id == "WW_426" && p.BoardZone.GetAll().Single().AttackDamage == 4, "WW_426 is a 4/4");
            Check(ExcavateRules.Count(p) == 1 && p.Opponent.Hero.Health == 29,
                "WW_426 Excavates first; the new treasure counts toward hand size -> 1 damage to the enemy hero");
        }
        // More hand cards: damage equals the hand size after Excavate (hand 3 incl. Miner -> 3 cards after Excavate).
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_426", Yeti, Croc }, p2Board: new[] { Ogre });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_426"), mana: 10);
            var ogre = p.Opponent.BoardZone.GetAll().Single();
            int total = (30 - p.Opponent.Hero.Health) + ogre.Damage;
            Check(p.HandZone.Count == 3, "fixture: hand holds 3 cards after Excavate");
            Check(total == 3, "WW_426 dealt 3 total damage (one per card in hand after Excavate), got " + total);
            Check(p.Opponent.BoardZone.Count == 1 && ogre.Card.Id == Ogre, "random enemy damage can hit minions; Ogre survives 3 hits");
        }
        // Hand full before Excavate is impossible for a played minion (it leaves hand first): 10 cards -> 9 + treasure.
        {
            var g = NewGame(CardClass.MAGE, p1Hand: Enumerable.Repeat(Yeti, 9).Prepend("WW_426").ToArray());
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_426"), mana: 10);
            Check(p.HandZone.Count == 10 && p.HandZone.Any(x => x.Card[(GameTag)ExcavateRules.TreasureTagId] == 1), "10-card hand: play frees a slot, Excavated treasure enters hand");
            Check(p.Opponent.Hero.Health == 20, "hand size 10 -> ten 1-damage hits to the enemy hero");
        }
    }

    // ------------------------------------------------------------------ WW_003 Bounty Board interaction

    private static void BountyBoard()
    {
        var hand = new[] { "WW_003", "WW_001", "WW_334", "WW_322", "WW_349", "WW_413", "WW_432", "WW_437", "DEEP_007", "WW_417" };
        var g = NewGame(CardClass.WARRIOR, p1Hand: hand);
        var p = g.Player1;
        // Bounty Board is already in play: use a second game with the board set.
        var g2 = NewGame(CardClass.WARRIOR, p1Hand: hand.Where(x => x != "WW_003").ToArray(), p1Board: new[] { "WW_003" });
        var q = g2.Player1;
        Check(q.BoardZone.GetAll().Single().Card.Id == "WW_003", "fixture: Bounty Board on the board");
        int CostOf(Controller c, string id) => c.HandZone.First(x => x.Card.Id == id).Cost;
        Check(CostOf(q, "WW_001") == 1, "WW_001 (Excavate tag 3114) costs 1 with Bounty Board (2 -> 1)");
        Check(CostOf(q, "WW_334") == 2, "WW_334 (Excavate) costs 2 with Bounty Board (3 -> 2)");
        Check(CostOf(q, "WW_322") == 3, "WW_322 (Excavate) costs 3 with Bounty Board (4 -> 3)");
        Check(CostOf(q, "WW_349") == 7, "WW_349 (Epic, no Excavate tag) is not discounted: 7");
        Check(CostOf(q, "WW_413") == 3, "WW_413 (Rare, no Excavate tag) is not discounted: 3");
        Check(CostOf(q, "WW_432") == 4, "WW_432 (Epic, no Excavate tag) is not discounted: 4");
        Check(CostOf(q, "WW_437") == 6, "WW_437 (Legendary + printed Excavate tag 3114) costs 6 (7 -> 6)");
        Check(CostOf(q, "DEEP_007") == 2, "DEEP_007 (Legendary + printed Excavate tag 3114) costs 2 (3 -> 2)");
        Check(CostOf(q, "WW_417") == 3, "WW_417 (Legendary + Excavate) costs 3 (4 -> 3)");
        // Moved: without Bounty Board the same cards cost their printed values.
        Check(CostOf(p, "WW_001") == 2 && CostOf(p, "WW_334") == 3 && CostOf(p, "WW_322") == 4 && CostOf(p, "WW_417") == 4,
            "without Bounty Board the Excavate cards cost their printed values");
        // The Excavated treasure itself is not an Excavate card: a 1-cost Common treasure stays at 1 under Bounty Board.
        var before = HandIds(q);
        PlayFromHand(g2, q, InHand(q, "WW_001"), mana: 10);
        var t = NewlyAddedTreasure(q, before);
        Check(t.Card.Rarity == Rarity.COMMON && t.Cost == 1, "a Common Excavated treasure is not discounted by WW_003 (stays 1)");
        // WW_322's "it costs (0)" overrides any Bounty Board discount and the treasure stays (0).
        var g3 = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_322" }, p1Board: new[] { "WW_003" });
        var r = g3.Player1;
        var before3 = HandIds(r);
        PlayFromHand(g3, r, InHand(r, "WW_322"), mana: 10);
        var zero = NewlyAddedTreasure(r, before3);
        Check(zero.Cost == 0 && zero.Card.Rarity == Rarity.COMMON, "WW_322's Excavated treasure costs (0) even with Bounty Board in play");
        Check(r.UsedMana == 3, "WW_322 itself was discounted to 3 by Bounty Board");
    }

    // ------------------------------------------------------------------ Common treasures

    private static void CommonTreasures()
    {
        // WW_001t 石头: Deal $3 damage, any character; Spell Damage +1 -> 4.
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_001t" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001t"), p.Opponent.Hero, mana: 10);
            Check(p.Opponent.Hero.Health == 27 && ExcavateRules.Count(p) == 0, "Rock deals 3 to the enemy hero and is not itself an Excavate");
        }
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_001t" }, p1Board: new[] { Thalnos }, p2Board: new[] { Yeti });
            var p = g.Player1;
            var yeti = p.Opponent.BoardZone.GetAll().Single();
            PlayFromHand(g, p, InHand(p, "WW_001t"), yeti, mana: 10);
            Check(yeti.Damage == 4, "Rock deals 4 with Spell Damage +1");
        }
        // WW_001t2 喷涌水源: Restore #3 Health, draw a card.
        {
            var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "WW_001t2" });
            var p = g.Player1;
            p.Hero.Damage = 5;
            PlayFromHand(g, p, InHand(p, "WW_001t2"), p.Hero, mana: 10);
            Check(p.Hero.Damage == 2, "Water Source restores 3 Health to the chosen hero");
            Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == Yeti, "Water Source draws a card");
        }
        {
            var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "WW_001t2" }, p1Board: new[] { Thalnos }, p2Board: new[] { Yeti });
            var p = g.Player1;
            var yeti = p.Opponent.BoardZone.GetAll().Single();
            yeti.Damage = 5;
            PlayFromHand(g, p, InHand(p, "WW_001t2"), yeti, mana: 10);
            Check(yeti.Damage == 1, "Water Source's #3 restores 4 with Spell Damage +1");
        }
        // WW_001t3 愚人艾泽里特: Discover a 2-Cost card, it costs (0).
        DiscoverCostCardZero("WW_001t3", 2);
        // WW_001t4 脱逃的穴居人: 1-mana 2/3 Rush.
        {
            var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_001t4" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001t4"), mana: 10);
            var m = p.BoardZone.GetAll().Single();
            Check(m.Card.Id == "WW_001t4" && m.AttackDamage == 2 && m.Health == 3 && m[GameTag.RUSH] == 1, "Escaping Trogg is a 2/3 Rush");
        }
        // WW_001t18 钱袋: get two Coins.
        {
            var g = NewGame(CardClass.ROGUE, p1Hand: new[] { "WW_001t18" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001t18"), mana: 10);
            Check(p.HandZone.Count == 2 && p.HandZone.All(x => x.Card.Id == "GAME_005"), "Pouch of Coins adds two Coins to hand");
        }
        // DEEP_999t1 心灵之花: friendly minion +2/+2 (DEEP_999t1e), then $2 to a random enemy minion.
        {
            var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "DEEP_999t1" }, p1Board: new[] { Croc }, p2Board: new[] { Ogre, WarGolem });
            var p = g.Player1;
            var ally = p.BoardZone.GetAll().Single();
            PlayFromHand(g, p, InHand(p, "DEEP_999t1"), ally, mana: 10);
            Check(ally.AttackDamage == 4 && ally.Health == 5 && ally.AppliedEnchantments.Any(e => e.Card.Id == "DEEP_999t1e"),
                "Heartblossom gives the friendly minion +2/+2 (2/3 -> 4/5)");
            var enemies = p.Opponent.BoardZone.GetAll().ToArray();
            Check(enemies.Sum(m => m.Damage) == 2 && enemies.Count(m => m.Damage == 2) == 1, "Heartblossom deals 2 to exactly one random enemy minion");
            Check(p.Opponent.Hero.Health == 30, "Heartblossom does not hit the enemy hero");
        }
        {
            var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "DEEP_999t1" }, p1Board: new[] { Croc, Thalnos }, p2Board: new[] { Ogre, WarGolem });
            var p = g.Player1;
            var ally = p.BoardZone.GetAll().First(m => m.Card.Id == Croc);
            PlayFromHand(g, p, InHand(p, "DEEP_999t1"), ally, mana: 10);
            var enemies = p.Opponent.BoardZone.GetAll().ToArray();
            Check(enemies.Sum(m => m.Damage) == 3 && enemies.Count(m => m.Damage == 3) == 1, "Heartblossom's $2 deals 3 with Spell Damage +1");
        }
    }

    private static void DiscoverCostCardZero(string treasureId, int cost)
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { treasureId });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, treasureId), mana: 10);
        Check(p.Choice != null, treasureId + " opens a Discover");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id]).ToArray();
        Check(offers.Length == 3, treasureId + " offers three cards");
        Check(offers.Select(o => o.Card.Id).Distinct().Count() == 3, treasureId + " offers three distinct cards");
        Check(offers.All(o => o.Card.Cost == cost && o.Card.Implemented && o.Card.Collectible), treasureId + " offers only implemented " + cost + "-Cost collectible cards");
        int chosenId = p.Choice.Choices[1];
        bool accepted = g.Process(ChooseTask.Pick(p, chosenId));
        Check(accepted, treasureId + " pick accepted; offers=[" + string.Join(",", offers.Select(o => o.Card.Id)) + "] picked=" + g.IdEntityDic[chosenId].Card.Id + " step=" + g.Step + " choice=" + (p.Choice != null));
        var chosen = p.HandZone.SingleOrDefault(x => x.Id == chosenId);
        Check(chosen != null && chosen.Card.Cost == cost && chosen.Cost == 0, treasureId + ": the chosen " + cost + "-Cost card entered hand and costs (0)");
        Check(chosen.AppliedEnchantments != null && chosen.AppliedEnchantments.Any(e => e.Card.Id == "WW_001t14e"), treasureId + ": WW_001t14e Azerite Glow is attached");
        Check(p.HandZone.Count == 1 && offers.Where(o => o.Id != chosenId).All(o => o.Zone == p.SetasideZone || o.Zone == p.GraveyardZone),
            treasureId + ": only the chosen card enters hand");
        Check(ExcavateRules.Count(p) == 0, treasureId + " does not count as an Excavate");
    }

    // ------------------------------------------------------------------ Rare treasures

    private static void RareTreasures()
    {
        // WW_001t5 钟乳落石: Deal $3 to a minion and the enemy hero; Spell Damage applies to both.
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_001t5" }, p2Board: new[] { Yeti });
            var p = g.Player1;
            var yeti = p.Opponent.BoardZone.GetAll().Single();
            PlayFromHand(g, p, InHand(p, "WW_001t5"), yeti, mana: 10);
            Check(yeti.Damage == 3 && p.Opponent.Hero.Health == 27, "Falling Stalactite deals 3 to the minion and 3 to the enemy hero");
        }
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_001t5" }, p1Board: new[] { Thalnos }, p2Board: new[] { Ogre });
            var p = g.Player1;
            var ogre = p.Opponent.BoardZone.GetAll().Single();
            PlayFromHand(g, p, InHand(p, "WW_001t5"), ogre, mana: 10);
            Check(ogre.Damage == 4 && p.Opponent.Hero.Health == 26, "Falling Stalactite deals 4+4 with Spell Damage +1");
        }
        // WW_001t7 金丝雀: Battlecry return an enemy minion to its owner's hand; full hand destroys it.
        {
            var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_001t7" }, p2Board: new[] { Yeti });
            var p = g.Player1;
            var yeti = p.Opponent.BoardZone.GetAll().Single();
            PlayFromHand(g, p, InHand(p, "WW_001t7"), yeti, mana: 10);
            var bird = p.BoardZone.GetAll().Single();
            Check(bird.Card.Id == "WW_001t7" && bird.AttackDamage == 2 && bird.Health == 2, "Canary is a 2/2 Beast");
            Check(p.Opponent.BoardZone.Count == 0 && p.Opponent.HandZone.Any(x => x.Card.Id == Yeti), "Canary returns the enemy minion to its owner's hand");
        }
        {
            var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_001t7" }, p2Hand: Enumerable.Repeat(Croc, 10).ToArray(), p2Board: new[] { Yeti });
            var p = g.Player1;
            var yeti = p.Opponent.BoardZone.GetAll().Single();
            PlayFromHand(g, p, InHand(p, "WW_001t7"), yeti, mana: 10);
            Check(p.Opponent.BoardZone.Count == 0 && p.Opponent.HandZone.Count == 10 && yeti.Zone == p.Opponent.GraveyardZone,
                "Canary with a full enemy hand destroys the returned minion instead");
        }
        // WW_001t8 辐光雕文: Give a minion and its neighbors +1/+2.
        {
            var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "WW_001t8" }, p1Board: new[] { Boar, Croc, Raptor });
            var p = g.Player1;
            var minions = p.BoardZone.GetAll().ToArray();
            var left = minions[0]; var centre = minions[1]; var right = minions[2];
            Check(left.Card.Id == Boar && centre.Card.Id == Croc && right.Card.Id == Raptor, "fixture: Boar, Croc, Raptor in order");
            PlayFromHand(g, p, InHand(p, "WW_001t8"), centre, mana: 10);
            Check(left.AttackDamage == 2 && left.Health == 3, "Glowing Glyph: left neighbor 1/1 -> 2/3");
            Check(centre.AttackDamage == 3 && centre.Health == 5, "Glowing Glyph: target 2/3 -> 3/5");
            Check(right.AttackDamage == 4 && right.Health == 4, "Glowing Glyph: right neighbor 3/2 -> 4/4");
            Check(new[] { left, centre, right }.All(m => m.AppliedEnchantments.Any(e => e.Card.Id == "WW_001t8e")), "each affected minion has WW_001t8e");
        }
        // WW_001t9 大块艾泽里特: Discover a 3-Cost card, it costs (0).
        DiscoverCostCardZero("WW_001t9", 3);
        // WW_001t16 活体石头: 2/4 Taunt; Deathrattle summon a random 2-Cost minion.
        {
            var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_001t16" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001t16"), mana: 10);
            var stone = p.BoardZone.GetAll().Single();
            Check(stone.AttackDamage == 2 && stone.Health == 4 && stone[GameTag.TAUNT] == 1, "Living Stone is a 2/4 Taunt");
            Kill(g, stone);
            var summoned = p.BoardZone.GetAll().SingleOrDefault();
            Check(summoned != null && summoned.Card.Type == CardType.MINION && summoned.Card.Cost == 2 && summoned.Card.Implemented && summoned.Card.Collectible,
                "Living Stone's Deathrattle summoned a random 2-Cost minion");
            Check(summoned.Card.Id != "WW_001t16", "the summoned 2-Cost minion is a collectible minion, not the token itself");
        }
        // DEEP_999t2 深岩之洲晶簇: end of YOUR turn, deal 2 damage to all enemies (hero + minions); not on the opponent's turn end.
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "DEEP_999t2" }, p2Board: new[] { Yeti });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "DEEP_999t2"), mana: 10);
            var geode = p.BoardZone.GetAll().Single();
            Check(geode.AttackDamage == 1 && geode.Health == 2, "Deepholm Geode is a 1/2");
            var yeti = p.Opponent.BoardZone.GetAll().Single();
            EndTurn(g, p);
            Check(p.Opponent.Hero.Health == 28 && yeti.Damage == 2, "Deepholm Geode deals 2 to the enemy hero and all enemy minions at the end of your turn");
            Check(p.Hero.Health == 30 && geode.Damage == 0, "Deepholm Geode does not damage friendly characters");
            EndTurn(g, p.Opponent);
            Check(p.Opponent.Hero.Health == 28 && yeti.Damage == 2, "Deepholm Geode does not trigger at the end of the opponent's turn");
        }
    }

    // ------------------------------------------------------------------ Epic treasures

    private static void EpicTreasures()
    {
        // WW_001t11 魔拳岩: 3-mana 2-durability Location; activate to change a minion's stats to 6/7.
        {
            var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_001t11" }, p1Board: new[] { Croc }, p2Board: new[] { Yeti, Ogre });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001t11"), mana: 10);
            var loc = p.BoardZone.GetLocations().SingleOrDefault();
            Check(loc != null && loc.Card.Id == "WW_001t11" && loc.Durability == 2, "Ogrefist Boulder enters as a 2-Durability location");
            var yeti = p.Opponent.BoardZone.GetAll().First(m => m.Card.Id == Yeti);
            var ogre = p.Opponent.BoardZone.GetAll().First(m => m.Card.Id == Ogre);
            yeti.Damage = 2;
            Check(LocationRules.Activate(p, loc, yeti), "Ogrefist Boulder accepts an enemy minion target");
            Check(yeti.AttackDamage == 6 && yeti.Health == 7, "Ogrefist Boulder changes a damaged 4/5 Yeti to 6/7 (full Health)");
            Check(yeti.AppliedEnchantments.Any(e => e.Card.Id == "WW_001t11e"), "Good Stats (WW_001t11e) is attached to the target");
            Check(loc.Durability == 1 && loc.Zone == p.BoardZone && ExcavateRules.Count(p) == 0, "the location loses one Durability and stays in play");
            PassRound(g, p);
            loc.IsExhausted = false;
            loc[GameTag.EXHAUSTED] = 0;
            loc[GameTag.LOCATION_ACTION_COOLDOWN] = 0;
            Check(LocationRules.Activate(p, loc, ogre), "Ogrefist Boulder's final charge accepts any enemy minion");
            Check(ogre.AttackDamage == 6 && ogre.Health == 7, "Ogrefist Boulder changes a 6/7 Ogre to 6/7");
            Check(p.BoardZone.GetLocations().Count() == 0, "Ogrefist Boulder is destroyed after its final charge");
        }
        {
            var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_001t11" }, p1Board: new[] { Croc, Yeti });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001t11"), mana: 10);
            var loc = p.BoardZone.GetLocations().Single();
            var yeti = p.BoardZone.GetAll().First(m => m.Card.Id == Yeti);
            Check(LocationRules.Activate(p, loc, yeti), "Ogrefist Boulder accepts a friendly minion target too");
            Check(yeti.AttackDamage == 6 && yeti.Health == 7, "friendly Yeti changed to 6/7");
        }
        // WW_001t12 塌陷: Deal $3 damage to all enemies; Spell Damage +1 -> 4.
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_001t12" }, p1Board: new[] { Boar }, p2Board: new[] { Ogre, WarGolem });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001t12"), mana: 10);
            Check(p.Opponent.Hero.Health == 27 && p.Opponent.BoardZone.Count == 2, "Collapse! deals 3 to the enemy hero and both enemies survive (6/7, 7/7)");
            Check(p.Opponent.BoardZone.GetAll().All(m => m.Damage == 3), "Collapse! deals 3 to all enemy minions");
            Check(p.BoardZone.GetAll().Single().Health == 1 && p.Hero.Health == 30, "Collapse! leaves friendly characters untouched");
        }
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_001t12" }, p1Board: new[] { Thalnos }, p2Board: new[] { Ogre });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001t12"), mana: 10);
            Check(p.Opponent.Hero.Health == 26 && p.Opponent.BoardZone.GetAll().Single().Damage == 4, "Collapse! deals 4 with Spell Damage +1");
        }
        // WW_001t13 铁皮鼹鼠: 3/7 Taunt, Reborn, Elusive.
        {
            var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_001t13" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001t13"), mana: 10);
            var m = p.BoardZone.GetAll().Single();
            Check(m.AttackDamage == 3 && m.Health == 7 && m[GameTag.TAUNT] == 1 && m[GameTag.REBORN] == 1 && m[(GameTag)1211] == 1,
                "Steelhide Mole is a 3/7 Taunt/Reborn/Elusive");
        }
        // WW_001t14 艾泽里特晶石: Discover a 5-Cost card, it costs (0).
        DiscoverCostCardZero("WW_001t14", 5);
        // WW_001t17 主矿区幼龙: 4/3 Rush, Divine Shield, Lifesteal.
        {
            var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_001t17" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001t17"), mana: 10);
            var m = p.BoardZone.GetAll().Single();
            Check(m.AttackDamage == 4 && m.Health == 3 && m.Card.IsRace(Race.DRAGON) && m[GameTag.RUSH] == 1
                && m[GameTag.DIVINE_SHIELD] == 1 && m[GameTag.LIFESTEAL] == 1, "Motherlode Drake is a 4/3 Rush/Divine Shield/Lifesteal Dragon");
        }
        // DEEP_999t3 世界之柱碎片: Discover an Elemental and summon it; add the other two offers to hand.
        {
            var g = NewGame(CardClass.SHAMAN, p1Hand: new[] { "DEEP_999t3" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "DEEP_999t3"), mana: 10);
            Check(p.Choice != null, "World Pillar Fragment opens a Discover");
            var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id]).ToArray();
            Check(offers.Length == 3 && offers.Select(o => o.Card.Id).Distinct().Count() == 3, "World Pillar Fragment offers three distinct Elementals");
            Check(offers.All(o => o.Card.Type == CardType.MINION && o.Card.IsRace(Race.ELEMENTAL) && o.Card.Implemented && o.Card.Collectible),
                "all three offers are implemented collectible Elemental minions");
            int[] ids = p.Choice.Choices.ToArray();
            AnswerDecision(g, ids[1]);
            var board = p.BoardZone.GetAll().ToArray();
            Check(board.Length == 1 && board[0].Id == ids[1] && board[0].Card.IsRace(Race.ELEMENTAL), "the chosen Elemental is summoned");
            var hand = p.HandZone.ToArray();
            Check(hand.Length == 2 && hand.Select(h => h.Id).OrderBy(x => x).SequenceEqual(new[] { ids[0], ids[2] }.OrderBy(x => x)),
                "the two rejected Elemental offers are added to hand");
            Check(hand.All(h => h.Card.IsRace(Race.ELEMENTAL) && h.Card.Type == CardType.MINION), "the rejected offers keep their Elemental identities in hand");
        }
        {
            // Full board: the chosen Elemental cannot be summoned; the other two still enter hand.
            var g = NewGame(CardClass.SHAMAN, p1Hand: new[] { "DEEP_999t3" }, p1Board: new[] { Boar, Croc, Raptor, Yeti, Ogre, WarGolem, Boar });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "DEEP_999t3"), mana: 10);
            int[] ids = p.Choice.Choices.ToArray();
            AnswerDecision(g, ids[0]);
            Check(p.BoardZone.Count == 7 && p.BoardZone.GetAll().All(m => m.Card.Id != "DEEP_999t3"), "full board: no Elemental is summoned");
            Check(p.HandZone.Count == 2 && p.HandZone.Select(h => h.Id).OrderBy(x => x).SequenceEqual(new[] { ids[1], ids[2] }.OrderBy(x => x)),
                "full board: the two rejected offers still enter hand");
        }
    }

    // ------------------------------------------------------------------ Azerite legendary treasures (part A)

    private static void AzeriteLegendariesA()
    {
        // WW_001t23 艾泽里特蝎: 4 random spells; each costs (1) less per Excavate this game, at least (1).
        {
            var g = NewGame(CardClass.ROGUE, p1Hand: new[] { "WW_001t23" });
            var p = g.Player1;
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "WW_001t23"), mana: 10);
            var m = p.BoardZone.GetAll().Single();
            Check(m.Card.Id == "WW_001t23" && m.AttackDamage == 5 && m.Health == 5, "The Azerite Scorpion is a 5/5");
            var spells = p.HandZone.Where(x => !before.Contains(x.Id)).ToArray();
            Check(spells.Length == 4 && spells.All(x => x.Card.Type == CardType.SPELL && x.Card.Collectible && x.Card.Implemented),
                "The Azerite Scorpion adds 4 random implemented spells to hand");
            Check(spells.All(x => x.Cost == x.Card.Cost), "with zero Excavates the spells keep their printed Costs");
        }
        {
            var g = NewGame(CardClass.ROGUE, p1Hand: new[] { "WW_001", "WW_001", "WW_001t23" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            Check(ExcavateRules.Count(p) == 2, "fixture: two Excavates before The Azerite Scorpion");
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "WW_001t23"), mana: 10);
            Check(ExcavateRules.Count(p) == 2, "playing the Scorpion does not itself Excavate");
            var spells = p.HandZone.Where(x => !before.Contains(x.Id)).ToArray();
            Check(spells.Length == 4 && spells.All(x => x.Card.Type == CardType.SPELL), "4 random spells added with two Excavates banked");
            foreach (var spell in spells)
            {
                int printed = spell.Card.Cost;
                int expected = printed == 0 ? 0 : Math.Max(1, printed - 2);
                Check(spell.Cost == expected, "Scorpion spell " + spell.Card.Id + " (printed " + printed + ") costs " + expected + ", got " + spell.Cost);
                Check(spell.AppliedEnchantments != null && spell.AppliedEnchantments.Any(e => e.Card.Id == "WW_001t23e"),
                    "Scorpion spell carries WW_001t23e Scorpion's Sting");
            }
            // One more Excavate while the spells sit in hand does not change the locked discount.
            AddToHand(p, "WW_001");
            PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
            foreach (var spell in spells)
            {
                int printed = spell.Card.Cost;
                int expected = printed == 0 ? 0 : Math.Max(1, printed - 2);
                Check(spell.Cost == expected, "Scorpion spell discount stays locked after another Excavate");
            }
        }
        // WW_001t24 艾泽里特鹰: get a random Titan; it costs (1).
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_001t24" });
            var p = g.Player1;
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "WW_001t24"), mana: 10);
            var m = p.BoardZone.GetAll().Single();
            Check(m.Card.Id == "WW_001t24" && m.AttackDamage == 5 && m.Health == 5, "The Azerite Hawk is a 5/5");
            var added = p.HandZone.Where(x => !before.Contains(x.Id)).ToArray();
            Check(added.Length == 1, "The Azerite Hawk adds one card to hand");
            var titan = added[0];
            Check(titan.Card[(GameTag)2772] == 1 && titan.Card.Collectible && titan.Card.Implemented && titan.Card.Type == CardType.MINION,
                "the card added is an implemented collectible Titan minion: " + titan.Card.Id);
            Check(titan.Cost == 1, "the Titan's Cost is set to (1)");
            var titanPool = Cards.All.Where(card => card != null && card.Collectible && card.Implemented && card[(GameTag)2772] == 1
                && WildCatalog.IsConstructed(card.Id)).GroupBy(card => card.Id).Select(grp => grp.First()).ToArray();
            var expectedTitans = new[] { "TTN_429", "TTN_903", "TTN_415", "TTN_075", "TTN_800", "TTN_092", "TTN_721", "TTN_960", "TTN_858", "TTN_737", "TTN_862", "YOG_516" };
            Check(titanPool.Length == expectedTitans.Length && expectedTitans.All(id => titanPool.Any(card => card.Id == id)),
                "the implemented Titan pool is all twelve 37.2 Titans (TTN_429/TTN_903 plus the ten Titan-abilities Titans)");
            Check(titanPool.Any(card => card.Id == titan.Card.Id), "the Hawk drew from that Titan pool");
        }
        // WW_001t25 艾泽里特蛇: your hero steals 10 Health from the enemy hero.
        {
            var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_001t25" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001t25"), mana: 10);
            var m = p.BoardZone.GetAll().Single();
            Check(m.Card.Id == "WW_001t25" && m.AttackDamage == 5 && m.Health == 5, "The Azerite Snake is a 5/5");
            Check(p.Opponent.Hero.Health == 20 && p.Opponent.Hero[GameTag.HEALTH] == 20, "enemy hero loses 10 Health (30 -> 20)");
            Check(p.Hero.Health == 40 && p.Hero[GameTag.HEALTH] == 40, "your hero gains 10 Health (30 -> 40)");
            Check(p.Opponent.Hero.AppliedEnchantments.Any(e => e.Card.Id == "WW_001t25e") && p.Hero.AppliedEnchantments.Any(e => e.Card.Id == "WW_001t25e2"),
                "Azerite Deficiency / Azerite Strength enchantments are attached to the two heroes");
            Check(p.Hero.Damage == 0 && p.Opponent.Hero.Damage == 0, "Health was changed directly, not through damage");
        }
        {
            // Armor does not absorb a Health steal, and a hero at low Health dies when depleted to 0.
            var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_001t25" });
            var p = g.Player1;
            p.Opponent.Hero.Armor = 5;
            p.Opponent.Hero.Damage = 25;
            PlayFromHand(g, p, InHand(p, "WW_001t25"), mana: 10);
            Check(g.State != State.RUNNING || p.Opponent.Hero.Health <= 0, "enemy hero at 5 Health depleted by the 10-Health steal dies (armor not touched)");
            Check(p.Opponent.Hero.Armor == 5, "enemy Armor is not reduced by the Health steal");
        }
    }

    // ------------------------------------------------------------------ Azerite legendary treasures (part B)

    private static void AzeriteLegendariesB()
    {
        // WW_001t26 艾泽里特鼠: resurrect the highest-Cost friendly dead minion; give it +2/+2, Reborn, Lifesteal.
        {
            var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_001t26", Croc, Yeti });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, Croc), mana: 10);
            PlayFromHand(g, p, InHand(p, Yeti), mana: 10);
            var croc = p.BoardZone.GetAll().First(m => m.Card.Id == Croc);
            var yeti = p.BoardZone.GetAll().First(m => m.Card.Id == Yeti);
            Kill(g, croc);
            Kill(g, yeti);
            Check(p.BoardZone.Count == 0, "fixture: both friendly minions died");
            PlayFromHand(g, p, InHand(p, "WW_001t26"), mana: 10);
            Check(p.BoardZone.Count == 2, "The Azerite Rat plus one resurrected minion are on the board");
            var rat = p.BoardZone.GetAll().First(m => m.Card.Id == "WW_001t26");
            var revived = p.BoardZone.GetAll().First(m => m.Card.Id != "WW_001t26");
            Check(revived.Card.Id == Yeti, "the highest-Cost dead minion (Chillwind Yeti, Cost 4) is resurrected, not the 2-Cost Crocodile");
            Check(revived.AttackDamage == 6 && revived.Health == 7, "the resurrected 4/5 Yeti gets +2/+2 -> 6/7");
            Check(revived[GameTag.REBORN] == 1 && revived[GameTag.LIFESTEAL] == 1 && revived.AppliedEnchantments.Any(e => e.Card.Id == "WW_001t26e"),
                "the resurrected minion has Reborn, Lifesteal and WW_001t26e Azerite Soul");
            Check(revived.Zone == p.BoardZone && revived.HasDeathrattle == false && revived.Card.Id == Yeti, "resurrected body is a fresh base Yeti");
            Check(rat.AttackDamage == 5 && rat.Health == 5, "The Azerite Rat is a 5/5 and did not buff itself");
        }
        {
            var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_001t26" });
            var p = g.Player1;
            PlayFromHand(g, p, InHand(p, "WW_001t26"), mana: 10);
            Check(p.BoardZone.Count == 1 && p.BoardZone.GetAll().Single().Card.Id == "WW_001t26", "The Azerite Rat with no friendly deaths resurrects nothing");
        }
        // WW_001t27 艾泽里特牛: Discover two 8-Cost minions; summon them.
        {
            var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_001t27" });
            var p = g.Player1;
            var before = HandIds(p);
            PlayFromHand(g, p, InHand(p, "WW_001t27"), mana: 10);
            Check(p.Choice != null, "The Azerite Ox opens the first Discover");
            var firstOffers = p.Choice.Choices.Select(id => g.IdEntityDic[id]).ToArray();
            Check(firstOffers.Length == 3 && firstOffers.Select(o => o.Card.Id).Distinct().Count() == 3, "first Discover offers three distinct 8-Cost minions");
            Check(firstOffers.All(o => o.Card.Type == CardType.MINION && o.Card.Cost == 8 && o.Card.Implemented && o.Card.Collectible), "first Discover offers only implemented 8-Cost minions");
            int firstPick = p.Choice.Choices[0];
            Pick(g, p, 0);
            Check(p.Choice != null, "The Azerite Ox opens the second Discover after the first pick");
            var secondOffers = p.Choice.Choices.Select(id => g.IdEntityDic[id]).ToArray();
            Check(secondOffers.Length == 3 && secondOffers.Select(o => o.Card.Id).Distinct().Count() == 3, "second Discover offers three distinct 8-Cost minions");
            Check(secondOffers.All(o => o.Card.Type == CardType.MINION && o.Card.Cost == 8 && o.Card.Implemented && o.Card.Collectible), "second Discover offers only implemented 8-Cost minions");
            int secondPick = p.Choice.Choices[0];
            Pick(g, p, 0);
            var board = p.BoardZone.GetAll().ToArray();
            Check(board.Length == 3, "The Azerite Ox itself plus the two Discovered minions are on the board");
            Check(board.Any(m => m.Id == firstPick && m.Card.Cost == 8) && board.Any(m => m.Id == secondPick && m.Card.Cost == 8),
                "both chosen 8-Cost minions were summoned");
            Check(p.HandZone.Count(x => !before.Contains(x.Id)) == 0 && p.HandZone.Count == 0, "the Discovered minions are summoned, not added to hand");
        }
        // DEEP_999t4 艾泽里特龙: give all OTHER minions in hand, deck and battlefield +3/+3.
        {
            var g = NewGame(CardClass.PALADIN, p1Hand: new[] { "DEEP_999t4", Croc, Yeti }, p1Board: new[] { Boar }, p2Board: new[] { Ogre });
            var p = g.Player1;
            var croc = (Minion)InHand(p, Croc);
            var yeti = (Minion)InHand(p, Yeti);
            var boar = p.BoardZone.GetAll().Single();
            var enemy = p.Opponent.BoardZone.GetAll().Single();
            int deckBefore = p.DeckZone.Count;
            PlayFromHand(g, p, InHand(p, "DEEP_999t4"), mana: 10);
            var dragon = p.BoardZone.GetAll().First(m => m.Card.Id == "DEEP_999t4");
            Check(dragon.AttackDamage == 5 && dragon.Health == 5, "The Azerite Dragon itself is not buffed (5/5)");
            Check(croc.AttackDamage == 5 && croc.Health == 6 && croc.AppliedEnchantments.Any(e => e.Card.Id == "DEEP_999t4e"), "hand Croc 2/3 -> 5/6 with DEEP_999t4e");
            Check(yeti.AttackDamage == 7 && yeti.Health == 8 && yeti.AppliedEnchantments.Any(e => e.Card.Id == "DEEP_999t4e"), "hand Yeti 4/5 -> 7/8 with DEEP_999t4e");
            Check(boar.AttackDamage == 4 && boar.Health == 4, "board Boar 1/1 -> 4/4");
            var deckMinions = p.DeckZone.OfType<Minion>().ToArray();
            Check(deckBefore == 20 && deckMinions.Length == 20 && deckMinions.All(m => m.AttackDamage == 7 && m.Health == 8
                && m.AppliedEnchantments.Any(e => e.Card.Id == "DEEP_999t4e")), "all 20 deck Yetis 4/5 -> 7/8");
            Check(enemy.AttackDamage == 6 && enemy.Health == 7 && enemy.AppliedEnchantments == null || enemy.AppliedEnchantments?.Any(e => e.Card.Id == "DEEP_999t4e") != true,
                "enemy minions are untouched");
        }
        // DEEP_999t5 艾泽里特鱼人: transform all your other minions (hand, deck, battlefield) into ones costing (3) more;
        // hand and deck cards keep their original Costs.
        {
            var g = NewGame(CardClass.SHAMAN, p1Hand: new[] { "DEEP_999t5", Croc, Yeti }, p1Board: new[] { Boar, Raptor }, p2Board: new[] { Ogre });
            var p = g.Player1;
            var croc = InHand(p, Croc);
            var yeti = InHand(p, Yeti);
            var boar = p.BoardZone.GetAll().First(m => m.Card.Id == Boar);
            var raptor = p.BoardZone.GetAll().First(m => m.Card.Id == Raptor);
            var enemy = p.Opponent.BoardZone.GetAll().Single();
            int boarId = boar.Id, raptorId = raptor.Id, crocId = croc.Id, yetiId = yeti.Id;
            int deckCountBefore = p.DeckZone.Count;
            PlayFromHand(g, p, InHand(p, "DEEP_999t5"), mana: 10);
            var murloc = p.BoardZone.GetAll().First(m => m.Card.Id == "DEEP_999t5");
            Check(murloc.AttackDamage == 5 && murloc.Health == 5, "The Azerite Murloc itself is unchanged (5/5)");
            var boarAfter = (Minion)g.IdEntityDic[boarId];
            var raptorAfter = (Minion)g.IdEntityDic[raptorId];
            Check(boarAfter.Zone == p.BoardZone && boarAfter.Card.Type == CardType.MINION && boarAfter.Card.Cost == 4 && boarAfter.Card.Implemented && boarAfter.Card.Collectible,
                "board 1-Cost Boar transformed into an implemented 4-Cost minion (" + boarAfter.Card.Id + ")");
            Check(raptorAfter.Zone == p.BoardZone && raptorAfter.Card.Type == CardType.MINION && raptorAfter.Card.Cost == 5 && raptorAfter.Card.Implemented && raptorAfter.Card.Collectible,
                "board 2-Cost Raptor transformed into an implemented 5-Cost minion (" + raptorAfter.Card.Id + ")");
            var crocAfter = p.HandZone.FirstOrDefault(x => x.Id == crocId);
            Check(crocAfter != null && crocAfter.Card.Type == CardType.MINION && crocAfter.Card.Cost == 5 && crocAfter.Cost == 2
                && crocAfter.AppliedEnchantments.Any(e => e.Card.Id == "DEEP_999t5e"),
                "hand 2-Cost Croc transformed into a 5-Cost minion (" + crocAfter?.Card.Id + ") while keeping its original Cost (2)");
            var yetiAfter = p.HandZone.FirstOrDefault(x => x.Id == yetiId);
            Check(yetiAfter != null && yetiAfter.Card.Type == CardType.MINION && yetiAfter.Card.Cost == 7 && yetiAfter.Cost == 4
                && yetiAfter.AppliedEnchantments.Any(e => e.Card.Id == "DEEP_999t5e"),
                "hand 4-Cost Yeti transformed into a 7-Cost minion (" + yetiAfter?.Card.Id + ") while keeping its original Cost (4)");
            var deck = p.DeckZone.OfType<Minion>().ToArray();
            Check(deck.Length == deckCountBefore && deckCountBefore == 20 && deck.All(m => m.Card.Type == CardType.MINION && m.Card.Cost == 7
                && m.Cost == 4 && m.AppliedEnchantments.Any(e => e.Card.Id == "DEEP_999t5e")),
                "all 20 deck Yetis transformed into 7-Cost minions while keeping their original Cost (4)");
            Check(enemy.Card.Id == Ogre && enemy.AttackDamage == 6 && enemy.Health == 7, "the enemy Ogre is untouched");
        }
    }

    // ------------------------------------------------------------------ counter persistence: clone, canonical state, history-free

    private static void CounterPersistence()
    {
        // CloneExact copies the controller counter; canonical state includes it once non-zero and is unchanged at zero.
        var g = NewGame(CardClass.ROGUE, p1Hand: new[] { "WW_001", "WW_001", "WW_001" });
        var p = g.Player1;
        var zeroState = Canonical.State(g);
        PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
        PlayFromHand(g, p, InHand(p, "WW_001"), mana: 10);
        Check(ExcavateRules.Count(p) == 2, "two Excavates counted");
        var state2 = Canonical.State(g);
        Check(state2 != zeroState && state2.Contains(((int)ExcavateRules.ExcavatedThisGame).ToString()), "canonical state records the non-zero Excavate counter");
        var clone = g.CloneExact();
        var cp = clone.Player1;
        Check(ExcavateRules.Count(cp) == 2 && ExcavateRules.NextTier(cp) == 0 + 2 && ExcavateRules.HasExcavatedTwice(cp), "CloneExact preserves the Excavate counter and tier");
        // Playing one more Excavate on the clone yields the Epic tier (third Excavate), independent of the original.
        var treasure = ExcavateRules.Excavate(clone, cp, cp.Hero);
        Check(treasure.Card.Rarity == Rarity.EPIC && ExcavateRules.Count(cp) == 3, "the cloned game continues at the next tier (Epic)");
        Check(ExcavateRules.Count(p) == 2 && clone.State == State.RUNNING, "the original game's counter is untouched by the clone");

        // A zero counter leaves canonical state identical to a game that never touches Excavate: compare two fresh games.
        var a = NewGame(CardClass.WARRIOR, p1Hand: new[] { Yeti });
        var b = NewGame(CardClass.WARRIOR, p1Hand: new[] { Yeti });
        Check(Canonical.State(a) == Canonical.State(b) && ExcavateRules.Count(a.Player1) == 0, "fresh games have zero Excavate state and identical canonical state");

        // History-off game: Excavate and Bounty-Board-style cost rules still work; counter, treasures and Pile of Bones
        // pending actor do not depend on PowerHistory.
        var config = new GameConfig
        {
            StartPlayer = 1, Player1HeroClass = CardClass.DEATHKNIGHT, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(Yeti, 20).ToArray().Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat(Yeti, 20).ToArray().Select(Cards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, StartAtDecision = true, Player1SkipOpeningDraws = true, Player2SkipOpeningDraws = true,
            History = false, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, RandomSeed = 37,
            Player1StartingHand = new[] { "WW_324", "WW_001" }, Player2StartingHand = Array.Empty<string>()
        };
        var h = new Game(config);
        h.StartGame();
        var hp = h.Player1;
        PlayFromHand(h, hp, InHand(hp, "WW_324"), mana: 10);
        Kill(h, (Minion)hp.BoardZone.GetAll().Single());
        Check(ExcavateRules.PendingPileOfBonesCount(hp) == 1, "history-off: the pending Pile of Bones respawn still exists");
        var before = HandIds(hp);
        PlayFromHand(h, hp, InHand(hp, "WW_001"), mana: 10);
        Check(hp.BoardZone.GetAll().Any(m => m.Card.Id == "WW_324") && hp.HandZone.Any(x => !before.Contains(x.Id) && x.Card[(GameTag)ExcavateRules.TreasureTagId] == 1),
            "history-off: Excavate yields a treasure and triggers Pile of Bones");
        Check(ExcavateRules.Count(hp) == 1, "history-off: Excavate counter advances");
    }
}
