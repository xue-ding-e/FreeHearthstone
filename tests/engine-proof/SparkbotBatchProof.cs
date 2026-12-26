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

// TITANS Sparkbot batch: TTN_860 无人机拆解器, TTN_719 废料回收 and the eight 火花机器人 tokens
// (TTN_719t..t7), including their Magnetic merge with the official TTN_719e..e7 enchantments.
internal static class SparkbotBatchProof
{
    private const string Drone = "TTN_860";
    private const string Scrapheap = "TTN_719";
    private const string MechHost = "EX1_556";        // Harvest Golem: 3-mana 2/3 Mechanical
    private const string NonMech = "CS2_182";         // Chillwind Yeti: 4-mana 4/5
    private const string Brann = "LOE_077";           // Brann Bronzebeard: Battlecries trigger twice
    private const string SpellDamageBody = "CS2_142"; // Kobold Geomancer: Spell Damage +1

    private const int Titans = 1858;
    private const GameTag MagneticEnchantmentTag = (GameTag)2787;

    // Expected official data from facts/violet-hold-2026-09.json (English name/text/tags/DBF), cross-checked with
    // the pinned 37.2.0.258741 zhCN catalog. Declared independently of WildSparkbotBatch so the proof catches drift.
    private static readonly string[] TokenIds =
    {
        "TTN_719t", "TTN_719t1", "TTN_719t2", "TTN_719t3", "TTN_719t4", "TTN_719t5", "TTN_719t6", "TTN_719t7"
    };
    private static readonly int[] TokenDbfs = { 97630, 97631, 97632, 97633, 97634, 97635, 97636, 97637 };
    private static readonly int[] EnchantDbfs = { 97639, 104883, 104884, 104885, 104886, 104887, 104888, 104889 };
    private static readonly string[] EnchantIds =
    {
        "TTN_719e", "TTN_719e1", "TTN_719e2", "TTN_719e3", "TTN_719e4", "TTN_719e5", "TTN_719e6", "TTN_719e7"
    };
    private static readonly GameTag[] TokenKeywords =
    {
        GameTag.DIVINE_SHIELD, GameTag.TAUNT, GameTag.RUSH, GameTag.WINDFURY,
        GameTag.POISONOUS, BonusEffects.Elusive, GameTag.REBORN, GameTag.LIFESTEAL
    };
    private static readonly string[] TokenTexts =
    {
        "<b>Magnetic</b>\n<b>Divine Shield</b>", "<b>Magnetic</b>\n<b>Taunt</b>",
        "<b>Magnetic</b>\n<b>Rush</b>", "<b>Magnetic</b>\n<b>Windfury</b>",
        "<b>Magnetic</b>\n<b>Poisonous</b>", "<b>Magnetic</b>\n<b>Elusive</b>",
        "<b>Magnetic</b>\n<b>Reborn</b>", "<b>Magnetic</b>\n<b>Lifesteal</b>"
    };

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);

    [GroupProof("sparkbot-batch")]
    internal static void Run()
    {
        Registration();
        DroneDeconstructorGeneration();
        FromTheScrapheapGeneration();
        ReachabilityAndIndependence();
        DoubleBattlecryAndOverflow();
        TokenStandalonePlay();
        TokenMagneticAttach();
        KeywordEffects();
        FullBoardMagnetic();
        SnapshotAndHistory();
        Console.WriteLine("PASS sparkbot-batch: TTN_860 无人机拆解器 / TTN_719 废料回收 / 8 火花机器人 registration, "
            + "uniform 8-token generation, Brann repeat, full-hand burn, standalone play, Magnetic +1/+1+keyword merge for all "
            + "eight tokens (Shield/Taunt/Rush/Windfury/Poisonous/Elusive/Reborn/Lifesteal), full-board drop, clone/snapshot/history");
    }

    // ---------------------------------------------------------------- fixtures

    private static Game NewGame(int seed, CardClass p1 = CardClass.ROGUE, CardClass p2 = CardClass.MAGE)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1, RandomSeed = seed, Shuffle = false, SkipMulligan = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, Player1HeroClass = p1, Player2HeroClass = p2,
            Player1Deck = Enumerable.Repeat(Cards.FromId(NonMech), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(NonMech), 30).ToList()
        });
        game.StartGame();
        ClearHand(game.Player1);
        ClearHand(game.Player2);
        return game;
    }

    private static void ClearHand(Controller player)
    {
        foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
    }

    private static void RefreshMana(Controller player)
    {
        player.BaseMana = 10;
        player.UsedMana = 0;
        player.TemporaryMana = 0;
    }

    private static void FillHand(Controller player, int count, string id = NonMech)
    {
        while (player.HandZone.Count < count) Add(player, id);
    }

    private static PlayCardTask MagneticDropOption(Controller player, IPlayable token, Minion host) =>
        player.Options().OfType<PlayCardTask>().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == token.Id && t.Target == null
            && t.ZonePosition == host.ZonePosition);

    private static string[] ExpectedDraws(Game game, int count)
    {
        var probe = game.CloneExact(history: true);
        return Enumerable.Range(0, count).Select(_ => TokenIds[probe.Random.Next(TokenIds.Length)]).ToArray();
    }

    private static bool ActiveKeyword(Minion minion, int index) => index switch
    {
        0 => minion.HasDivineShield,
        1 => minion.HasTaunt,
        2 => minion.IsRush,
        3 => minion.HasWindfury,
        4 => minion.Poisonous,
        5 => minion.CantBeTargetedBySpells && minion.CantBeTargetedByHeroPowers,
        6 => minion[GameTag.REBORN] == 1 && minion[GameTag.HAS_BEEN_REBORN] == 0,
        7 => minion.HasLifeSteal,
        _ => false
    };

    private static int ActiveKeywordCount(Minion minion) => Enumerable.Range(0, TokenIds.Length).Count(i => ActiveKeyword(minion, i));

    private static Minion NewHostWith(int index, int seed, out Game game, out Controller owner,
        CardClass p1 = CardClass.ROGUE, CardClass p2 = CardClass.MAGE)
    {
        game = NewGame(seed, p1, p2);
        owner = game.Player1;
        RefreshMana(owner);
        var host = Summon(owner, MechHost);
        Check(host.Card.IsRace(Race.MECHANICAL) && host.AttackDamage == 2 && host.Health == 3 && host.HasDeathrattle
            && (host.AppliedEnchantments?.Count ?? 0) == 0, "Mech host fixture starts as an unbuffed 2/3 Harvest Golem");
        var token = Add(owner, TokenIds[index]);
        var option = MagneticDropOption(owner, token, host);
        Check(option != null && game.Process(option), "Magnetic drop onto the friendly Mech accepted: " + TokenIds[index]);
        Check(token.Zone == owner.SetasideZone && host.AttackDamage == 3 && host.BaseHealth == 4 && host.Health == 4
            && host.AppliedEnchantments.Count == 1 && host.AppliedEnchantments[0].Card.Id == EnchantIds[index],
            "host fixture received +1/+1 and the official TTN_719e* merge actor: " + TokenIds[index]);
        return host;
    }

    // ---------------------------------------------------------------- registration and admission

    private static void Registration()
    {
        var drone = Cards.FromId(Drone);
        Check(drone != null && drone.AssetId == 98105 && drone.Name == "Drone Deconstructor"
            && drone.Type == CardType.MINION && drone.Class == CardClass.NEUTRAL && drone.Rarity == Rarity.COMMON
            && drone.Cost == 1 && drone.ATK == 1 && drone.Health == 2 && drone.Collectible && (int)drone.Set == Titans
            && drone.IsRace(Race.MECHANICAL) && drone[GameTag.CLASS] == (int)CardClass.NEUTRAL
            && drone[GameTag.CARDRACE] == (int)Race.MECHANICAL && drone[GameTag.CARDTYPE] == (int)CardType.MINION
            && drone[GameTag.COST] == 1 && drone[GameTag.ATK] == 1 && drone[GameTag.HEALTH] == 2
            && drone[GameTag.BATTLECRY] == 1 && drone[GameTag.DEATHRATTLE] == 0 && !drone.Modular && drone[GameTag.MODULAR] == 0
            && drone[MagneticEnchantmentTag] == 0
            && drone.Text == "[x]<b>Battlecry:</b> Get a 1/1\n<b>Magnetic</b> Sparkbot with a\nrandom <b>Bonus Effect</b>."
            && drone.Implemented && drone.ExcludeFromLegacyRandomPools
            && drone.Power?.PowerTask is CustomTask && drone.Power.DeathrattleTask == null && drone.Power.Trigger == null
            && drone.Power.Aura == null,
            "TTN_860 无人机拆解器 registered with official DBF/name/cost/type/class/rarity/stats/set/race/keywords/tags/text and its Battlecry task");

        var spell = Cards.FromId(Scrapheap);
        Check(spell != null && spell.AssetId == 97638 && spell.Name == "From the Scrapheap"
            && spell.Type == CardType.SPELL && spell.Class == CardClass.ROGUE && spell.Rarity == Rarity.COMMON
            && spell.Cost == 2 && spell.ATK == 0 && spell.Health == 0 && spell.Collectible && (int)spell.Set == Titans
            && spell[GameTag.CLASS] == (int)CardClass.ROGUE && spell[GameTag.CARDTYPE] == (int)CardType.SPELL
            && spell[GameTag.COST] == 2 && spell[GameTag.RARITY] == (int)Rarity.COMMON && spell[GameTag.COLLECTIBLE] == 1
            && spell[GameTag.BATTLECRY] == 0 && spell[GameTag.DEATHRATTLE] == 0 && spell[GameTag.SPELL_SCHOOL] == 0
            && spell[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == 97631
            && !spell.Modular && spell[GameTag.MODULAR] == 0 && spell[MagneticEnchantmentTag] == 0
            && spell.Text == "Get three 1/1 <b>Magnetic</b> Sparkbots with random <b>Bonus Effects</b>."
            && spell.Implemented && spell.ExcludeFromLegacyRandomPools && !spell.MustHaveTargetToPlay
            && spell.Power?.PowerTask is CustomTask && spell.Power.DeathrattleTask == null && spell.Power.Trigger == null
            && spell.Power.Aura == null,
            "TTN_719 废料回收 registered as a 2-mana Rogue Common targetless spell with official DBF/name/type/class/rarity/cost/tags/text and its custom spell task");

        for (int i = 0; i < TokenIds.Length; i++)
        {
            var card = Cards.FromId(TokenIds[i]);
            Check(card != null && card.AssetId == TokenDbfs[i] && card.Name == "Sparkbot" && card.Type == CardType.MINION
                && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.INVALID && card.Cost == 1 && card.ATK == 1
                && card.Health == 1 && !card.Collectible && card[GameTag.COLLECTIBLE] == 0 && (int)card.Set == Titans
                && card[GameTag.CLASS] == (int)CardClass.NEUTRAL && card[GameTag.CARDRACE] == (int)Race.MECHANICAL
                && card[GameTag.CARDTYPE] == (int)CardType.MINION && card[GameTag.COST] == 1 && card[GameTag.ATK] == 1
                && card[GameTag.HEALTH] == 1 && card.IsRace(Race.MECHANICAL) && card.Modular && card[GameTag.MODULAR] == 1
                && card[GameTag.BATTLECRY] == 0 && card[GameTag.DEATHRATTLE] == 0
                && card[MagneticEnchantmentTag] == EnchantDbfs[i] && card.Text == TokenTexts[i]
                && card.Implemented && card.ExcludeFromLegacyRandomPools
                && card.Power?.PowerTask is MagneticTask && card.Power.DeathrattleTask == null && card.Power.Trigger == null
                && card.Power.Aura == null,
                "Sparkbot token registered with official DBF/name/cost/type/class/rarity/stats/set/race/Magnetic/keyword/tags/text and MagneticTask: " + TokenIds[i]);
            for (int k = 0; k < TokenKeywords.Length; k++)
                Check(card[TokenKeywords[k]] == (k == i ? 1 : 0), "printed keyword tag " + TokenKeywords[k] + " on " + TokenIds[i]);
            Check(card.DivineShield == (i == 0) && card.Taunt == (i == 1) && card.Rush == (i == 2) && card.Windfury == (i == 3)
                && card.Poisonous == (i == 4) && card.CantBeTargetedBySpells == (i == 5) && card.CantBeTargetedByHeroPowers == (i == 5)
                && card.LifeSteal == (i == 7),
                "native keyword flags match the one printed effect: " + TokenIds[i]);

            // The official 火花机器人 merge enchantment TTN_719e* remains the shared Bonus Effects actor with the same
            // public enchant shape (one keyword effect, no UseScriptTag) so pinned actor-grant game states are unchanged.
            // Its internal Magnetic script-stat support is proven behaviourally by the +1/+1 merges below.
            var enchant = Cards.FromId(EnchantIds[i]);
            Check(enchant != null && enchant.AssetId == EnchantDbfs[i] && enchant.Name == "Sparkbot"
                && enchant.Type == CardType.ENCHANTMENT && !enchant.Collectible && (int)enchant.Set == Titans
                && enchant.Modular && enchant[GameTag.MODULAR] == 1 && enchant.Implemented && enchant.ExcludeFromLegacyRandomPools
                && enchant.Power?.Enchant != null && !enchant.Power.Enchant.UseScriptTag
                && enchant.Power.Enchant.Effects.Length == 1
                && enchant.Power.Enchant.Effects[0].Tag == (i == 5 ? GameTag.CANT_BE_TARGETED_BY_SPELLS : TokenKeywords[i]),
                "official merge enchantment installed with the shared Sparkbot actor's keyword shape: " + EnchantIds[i]);
        }

        // Wild-only TITANS collectibles are admitted to Wild constructed; tokens are never main-deck cards and no
        // collectible/token definition changes Standard legality or the frozen legacy pools.
        Check(WildCatalog.IsPrinting(drone) && WildCatalog.IsPrinting(spell)
            && WildCatalog.IsConstructed(Drone) && WildCatalog.IsConstructed(Scrapheap),
            "TTN_860 and TTN_719 are Wild printings and constructed-admitted");
        Check(WildCatalog.ConstructedAdditions.Contains(Drone) && WildCatalog.ConstructedAdditions.Contains(Scrapheap),
            "Wild constructed additions include the two TITANS collectibles");
        foreach (string id in new[] { Drone, Scrapheap })
        {
            var card = Cards.FromId(id);
            Check(Cards.IsFormatLegal(card, FormatType.FT_WILD) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD),
                id + " is legal in Wild only at 37.2 (TITANS is Wild-only)");
        }
        foreach (string id in TokenIds)
        {
            var token = Cards.FromId(id);
            Check(!WildCatalog.IsPrinting(token) && !WildCatalog.IsConstructed(id)
                && !Cards.IsFormatLegal(token, FormatType.FT_WILD) && !Cards.IsFormatLegal(token, FormatType.FT_STANDARD),
                "noncollectible Sparkbot is not a constructed main card: " + id);
            Check(!Cards.Wild.Values.SelectMany(list => list).Any(c => c.Id == id)
                && !Cards.Standard.Values.SelectMany(list => list).Any(c => c.Id == id),
                "noncollectible Sparkbot stays out of the frozen legacy class pools: " + id);
        }
        foreach (string id in new[] { Drone, Scrapheap })
            Check(!Cards.Wild.Values.SelectMany(list => list).Any(c => c.Id == id)
                && !Cards.Standard.Values.SelectMany(list => list).Any(c => c.Id == id),
                "ExcludeFromLegacyRandomPools keeps the implementable collectible out of the frozen legacy pools: " + id);
    }

    // ---------------------------------------------------------------- TTN_860 Battlecry

    private static void DroneDeconstructorGeneration()
    {
        var g = NewGame(11);
        var p = g.Player1;
        RefreshMana(p);
        var drone = Add(p, Drone);
        Check(drone.Zone == p.HandZone && p.HandZone.Count == 1, "TTN_860 in hand fixture");
        var probe = g.CloneExact(history: true);
        string expected = TokenIds[probe.Random.Next(TokenIds.Length)];
        int randomEvents = 0;
        g.RandomHappenedEvent += (_, happened) => { if (happened) randomEvents++; };
        Check(g.Process(PlayCardTask.Minion(p, drone)), "TTN_860 play accepted");
        Check(drone.Zone == p.BoardZone && p.BoardZone.Count == 1 && p.UsedMana == 1
            && ((Minion)drone).AttackDamage == 1 && ((Minion)drone).Health == 2,
            "TTN_860 enters as the printed 1-mana 1/2 with no target");
        Check(p.HandZone.Count == 1, "Battlecry adds exactly one Sparkbot");
        var token = p.HandZone[0];
        Check(token.Card.Id == expected && TokenIds.Contains(token.Card.Id),
            "TTN_860 picks one uniform token with game.Random (got " + token.Card.Id + ", expected " + expected + ")");
        Check(token.Card.Type == CardType.MINION && token.Card.Cost == 1 && token.Cost == 1
            && token is Minion tm && tm.AttackDamage == 1 && tm.Health == 1 && tm.BaseHealth == 1
            && tm.Card.IsRace(Race.MECHANICAL) && tm.Card.Modular && tm.Card[TokenKeywords[Array.IndexOf(TokenIds, token.Card.Id)]] == 1,
            "generated Sparkbot is the printed 1-mana 1/1 Mechanical Magnetic token with its keyword");
        Check(token.Power?.PowerTask is MagneticTask && token.Zone == p.HandZone && token.ZonePosition == 0,
            "generated token keeps its Magnetic power and enters at the hand's end");
        Check(token[GameTag.CREATOR] == drone.Id && token[GameTag.DISPLAYED_CREATOR] == drone.Id,
            "generated token credits TTN_860 as creator and displayed creator");
        Check(p.Choice == null && !g.HistoryFacts.Query.Discoveries().Any() && randomEvents == 1,
            "Battlecry is a plain random add: no Discover and exactly one random event");
        var entry = g.HistoryFacts.Query.HandEntries().SingleOrDefault(f => f.EntityId == token.Id);
        Check(entry != null && entry.EntryKind == HistoryHandEntryKind.Generated && entry.ControllerId == p.Id
            && entry.SourceId == drone.Id,
            "history records one Generated hand entry attributed to TTN_860");
        Check(g.Random.CaptureState().Equals(probe.Random.CaptureState()),
            "TTN_860 consumes exactly one game.Random.Next(8)");

        // Same seed replays the same token and RNG state.
        var replay = NewGame(11);
        var rp = replay.Player1;
        RefreshMana(rp);
        var replayDrone = Add(rp, Drone);
        Check(replay.Process(PlayCardTask.Minion(rp, replayDrone)), "seeded TTN_860 replay accepted");
        Check(rp.HandZone.Count == 1 && rp.HandZone[0].Card.Id == token.Card.Id
            && replay.Random.CaptureState().Equals(g.Random.CaptureState()),
            "same seed yields the same Sparkbot and final RNG state");
    }

    // ---------------------------------------------------------------- TTN_719 spell

    private static void FromTheScrapheapGeneration()
    {
        var g = NewGame(12);
        var p = g.Player1;
        RefreshMana(p);
        var spell = Add(p, Scrapheap);
        Check(spell.Zone == p.HandZone && spell.Card.Type == CardType.SPELL && p.HandZone.Count == 1, "TTN_719 in hand fixture");
        var probe = g.CloneExact(history: true);
        var expected = Enumerable.Range(0, 3).Select(_ => TokenIds[probe.Random.Next(TokenIds.Length)]).ToArray();
        int randomEvents = 0;
        g.RandomHappenedEvent += (_, happened) => { if (happened) randomEvents++; };
        var options = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == spell.Id).ToArray();
        Check(options.Length == 1 && options[0].Target == null, "TTN_719 offers exactly one targetless play option");
        Check(g.Process(options[0]), "TTN_719 cast accepted");
        Check(spell.Zone == p.GraveyardZone && p.UsedMana == 2 && p.UsedMana == spell.Card.Cost,
            "TTN_719 costs 2 Mana and resolves to the graveyard");
        Check(p.HandZone.Count == 3 && p.HandZone.Select(c => c.Card.Id).SequenceEqual(expected),
            "TTN_719 adds three independently drawn Sparkbots in draw order: " + string.Join(",", expected));
        for (int i = 0; i < 3; i++)
        {
            var token = p.HandZone[i];
            Check(token is Minion tm && tm.Card.Type == CardType.MINION && tm.Card.Cost == 1 && tm.Cost == 1
                && tm.AttackDamage == 1 && tm.Health == 1 && tm.BaseHealth == 1 && TokenIds.Contains(tm.Card.Id)
                && tm.Power?.PowerTask is MagneticTask && tm.Zone == p.HandZone && tm.ZonePosition == i,
                "TTN_719 token " + i + " is the printed 1-mana 1/1 Sparkbot in hand order: " + token.Card.Id);
            Check(token[GameTag.CREATOR] == spell.Id && token[GameTag.DISPLAYED_CREATOR] == spell.Id,
                "TTN_719 token " + i + " credits the spell as creator and displayed creator");
        }
        Check(p.Choice == null && !g.HistoryFacts.Query.Discoveries().Any() && randomEvents == 3,
            "TTN_719 draws three independent random tokens: no Discover, three random events");
        var tokenIds = p.HandZone.Select(c => c.Id).ToHashSet();
        var entries = g.HistoryFacts.Query.HandEntries().Where(f => tokenIds.Contains(f.EntityId)).ToArray();
        Check(entries.Length == 3 && entries.All(f => f.EntryKind == HistoryHandEntryKind.Generated
            && f.SourceId == spell.Id && f.ControllerId == p.Id),
            "history records three Generated hand entries attributed to TTN_719");
        Check(g.HistoryFacts.Query.Casts().Any(c => c.EntityId == spell.Id && c.ControllerId == p.Id && c.CardType == CardType.SPELL),
            "history records the TTN_719 spell cast");
        Check(g.Random.CaptureState().Equals(probe.Random.CaptureState()),
            "TTN_719 consumes exactly three game.Random.Next(8) draws");

        // Brann does not repeat TTN_719: it is a spell, not a Battlecry.
        var brannGame = NewGame(13);
        var bp = brannGame.Player1;
        RefreshMana(bp);
        Summon(bp, Brann);
        Check(bp.ExtraBattlecry, "Brann fixture active");
        var brannSpell = Add(bp, Scrapheap);
        Check(brannGame.Process(PlayCardTask.Spell(bp, brannSpell)), "TTN_719 accepted with Brann in play");
        Check(bp.HandZone.Count == 3 && bp.HandZone.All(c => TokenIds.Contains(c.Card.Id) && c[GameTag.DISPLAYED_CREATOR] == brannSpell.Id),
            "TTN_719 has no Battlecry: Brann does not repeat it (still three Sparkbots)");

        // Spell Damage is irrelevant: still three printed 1/1s at Cost 1 and no damage is dealt.
        var sdGame = NewGame(14);
        var sp = sdGame.Player1;
        RefreshMana(sp);
        Summon(sp, SpellDamageBody);
        Check(sp.CurrentSpellPower == 1 && sp.Opponent.Hero.Health == 30 && sp.Hero.Health == 30 && sp.Opponent.Hero.Damage == 0,
            "Spell Damage +1 fixture active");
        int sdGraveBefore = sp.GraveyardZone.Count;
        var sdSpell = Add(sp, Scrapheap);
        Check(sdGame.Process(PlayCardTask.Spell(sp, sdSpell)), "TTN_719 accepted with Spell Damage +1");
        Check(sp.HandZone.Count == 3 && sp.HandZone.All(c => c is Minion m && m.Card.Cost == 1 && m.Cost == 1
            && m.AttackDamage == 1 && m.Health == 1 && TokenIds.Contains(m.Card.Id)),
            "Spell Damage does not change TTN_719's token count, Cost or stats");
        Check(sp.GraveyardZone.Count == sdGraveBefore + 1 && sp.GraveyardZone.Contains(sdSpell),
            "TTN_719 deals no damage and only the spell itself reaches the graveyard");
    }

    // ---------------------------------------------------------------- reachability, duplicates and independence

    private static void ReachabilityAndIndependence()
    {
        var seenFromDrone = new HashSet<string>();
        var droneOrder = new List<string>();
        for (int seed = 1; seed <= 64; seed++)
        {
            var g = NewGame(seed);
            var p = g.Player1;
            RefreshMana(p);
            var drone = Add(p, Drone);
            Check(g.Process(PlayCardTask.Minion(p, drone)), "TTN_860 play accepted in seed sweep " + seed);
            Check(p.HandZone.Count == 1 && TokenIds.Contains(p.HandZone[0].Card.Id) && p.HandZone[0].Cost == 1,
                "TTN_860 adds one of the eight printed Sparkbots: seed " + seed);
            string id = p.HandZone[0].Card.Id;
            seenFromDrone.Add(id);
            droneOrder.Add(id);
        }
        Check(seenFromDrone.Count == 8, "all eight Sparkbots reachable from TTN_860 over seeds 1..64; saw " + string.Join(",", seenFromDrone.OrderBy(x => x)));
        Check(droneOrder.Distinct().Count() > 1, "TTN_860's token varies with the seeded game.Random");

        var seenFromSpell = new HashSet<string>();
        bool duplicatesObserved = false;
        var triplets = new List<string[]>();
        for (int seed = 1; seed <= 64; seed++)
        {
            var g = NewGame(seed);
            var p = g.Player1;
            RefreshMana(p);
            var spell = Add(p, Scrapheap);
            var probe = g.CloneExact(history: true);
            var expected = Enumerable.Range(0, 3).Select(_ => TokenIds[probe.Random.Next(TokenIds.Length)]).ToArray();
            Check(g.Process(PlayCardTask.Spell(p, spell)), "TTN_719 cast accepted in seed sweep " + seed);
            var actual = p.HandZone.Select(c => c.Card.Id).ToArray();
            Check(actual.SequenceEqual(expected) && actual.All(TokenIds.Contains),
                "TTN_719 pick is exactly three seeded game.Random draws: seed " + seed + " got " + string.Join(",", actual));
            duplicatesObserved |= actual.Distinct().Count() < 3;
            triplets.Add(actual);
            foreach (string id in actual) seenFromSpell.Add(id);
        }
        Check(seenFromSpell.Count == 8, "all eight Sparkbots reachable from TTN_719 over seeds 1..64; saw " + string.Join(",", seenFromSpell.OrderBy(x => x)));
        Check(duplicatesObserved, "three independent TTN_719 draws can contain a duplicate Sparkbot");
        Console.WriteLine("sparkbot-batch: TTN_860 saw " + seenFromDrone.Count + "/8, TTN_719 saw " + seenFromSpell.Count
            + "/8 with duplicates over " + triplets.Count + " seeded triplets");
    }

    // ---------------------------------------------------------------- Brann repeat and hand overflow

    private static void DoubleBattlecryAndOverflow()
    {
        // TTN_860 with a full hand at Battlecry resolution: the one generated token is burned.
        {
            var g = NewGame(21);
            var p = g.Player1;
            RefreshMana(p);
            FillHand(p, 10);
            var forced = (Minion)Entity.FromCard(p, Cards.FromId(Drone), zone: p.SetasideZone);
            Check(p.HandZone.Count == 10 && p.HandZone.All(c => c.Card.Id == NonMech), "fixture hand is full with ten Yetis");
            var probe = g.CloneExact(history: true);
            string expected = TokenIds[probe.Random.Next(TokenIds.Length)];
            Check(Generic.PlayCard(p, forced, null, -1, 0, skipPrePhase: true), "forced TTN_860 play into a full hand accepted");
            Check(forced.Zone == p.BoardZone && p.UsedMana == 1, "TTN_860 enters and pays 1 with a full hand");
            Check(p.HandZone.Count == 10 && p.HandZone.All(c => c.Card.Id == NonMech), "full hand keeps all ten Yetis; no generated token enters");
            var burned = p.GraveyardZone.OfType<Minion>().Where(c => c[GameTag.DISPLAYED_CREATOR] == forced.Id).ToArray();
            Check(burned.Length == 1 && burned[0].Card.Id == expected && burned[0].Cost == 1 && burned[0].AttackDamage == 1
                && burned[0].Health == 1 && burned[0][GameTag.CREATOR] == forced.Id && burned[0].Zone == p.GraveyardZone,
                "full-hand Battlecry burns the generated Sparkbot at printed 1/1 stats with creator metadata");
            // Generic.AddHandPhase destroys a generated token into the graveyard directly; HistoryFacts.CardBurned
            // records only draw-kind overflow facts, so a generated-card burn has no CardBurnedFact and no HandEntry.
            Check(!g.HistoryFacts.Query.Burns().Any() && !g.HistoryFacts.Query.HandEntries().Any(f => f.EntityId == burned[0].Id),
                "a burned generated Sparkbot is destroyed without a draw-burn or hand-entry fact");
            Check(p.HandZone.Concat(p.SetasideZone).All(c => c.Id != burned[0].Id) && !p.BoardZone.Contains(burned[0]),
                "the burned Sparkbot exists only in the graveyard");
            Check(g.Random.CaptureState().Equals(probe.Random.CaptureState()), "the burned draw still consumed exactly one game.Random draw");
        }

        // TTN_860 played from a ten-card hand: the played card frees the tenth slot and the token fills it.
        {
            var g = NewGame(22);
            var p = g.Player1;
            RefreshMana(p);
            FillHand(p, 9);
            var drone = Add(p, Drone);
            Check(p.HandZone.Count == 10, "fixture hand holds nine Yetis and TTN_860");
            var probe = g.CloneExact(history: true);
            string expected = TokenIds[probe.Random.Next(TokenIds.Length)];
            Check(g.Process(PlayCardTask.Minion(p, drone)), "TTN_860 from a ten-card hand accepted");
            Check(p.HandZone.Count == 10 && p.HandZone.Take(9).All(c => c.Card.Id == NonMech)
                && p.HandZone[9].Card.Id == expected && p.HandZone[9][GameTag.DISPLAYED_CREATOR] == drone.Id,
                "the freed tenth hand slot receives the generated Sparkbot");
            Check(!p.GraveyardZone.Any(), "nothing is burned or killed in the ordinary ten-card play");
        }

        // Brann repeats TTN_860's Battlecry: two independent random Sparkbots.
        {
            var g = NewGame(23);
            var p = g.Player1;
            RefreshMana(p);
            var brann = Summon(p, Brann);
            Check(brann.Zone == p.BoardZone && p.ExtraBattlecry, "Brann fixture active for double Battlecry");
            var drone = Add(p, Drone);
            var probe = g.CloneExact(history: true);
            var expected = Enumerable.Range(0, 2).Select(_ => TokenIds[probe.Random.Next(TokenIds.Length)]).ToArray();
            int randomEvents = 0;
            g.RandomHappenedEvent += (_, happened) => { if (happened) randomEvents++; };
            Check(g.Process(PlayCardTask.Minion(p, drone)), "TTN_860 under Brann accepted");
            Check(p.HandZone.Count == 2 && p.HandZone.Select(c => c.Card.Id).SequenceEqual(expected),
                "Brann repeats TTN_860's Battlecry: two independent Sparkbots in draw order: " + string.Join(",", expected));
            Check(p.HandZone[0].Id != p.HandZone[1].Id && p.HandZone.All(c => c[GameTag.CREATOR] == drone.Id
                && c[GameTag.DISPLAYED_CREATOR] == drone.Id && c.Cost == 1 && c.Power?.PowerTask is MagneticTask),
                "the two Brann tokens are distinct physical cards that credit TTN_860");
            Check(randomEvents == 2 && g.Random.CaptureState().Equals(probe.Random.CaptureState()),
                "Brann's repeat consumes two independent game.Random.Next(8) draws");
        }

        // Brann + a ten-card hand: first Battlecry fills the freed slot, the repeated Battlecry burns.
        {
            var g = NewGame(24);
            var p = g.Player1;
            RefreshMana(p);
            Summon(p, Brann);
            FillHand(p, 9);
            var drone = Add(p, Drone);
            Check(p.HandZone.Count == 10 && p.ExtraBattlecry, "Brann and a ten-card hand fixture");
            var probe = g.CloneExact(history: true);
            var expected = Enumerable.Range(0, 2).Select(_ => TokenIds[probe.Random.Next(TokenIds.Length)]).ToArray();
            Check(g.Process(PlayCardTask.Minion(p, drone)), "TTN_860 under Brann with a full hand accepted");
            Check(p.HandZone.Count == 10 && p.HandZone.Take(9).All(c => c.Card.Id == NonMech)
                && p.HandZone[9].Card.Id == expected[0] && p.HandZone[9][GameTag.DISPLAYED_CREATOR] == drone.Id,
                "first Battlecry fills the freed tenth hand slot");
            var burned = p.GraveyardZone.OfType<Minion>().Where(c => c[GameTag.DISPLAYED_CREATOR] == drone.Id).ToArray();
            Check(burned.Length == 1 && burned[0].Card.Id == expected[1] && burned[0].Cost == 1
                && burned[0][GameTag.CREATOR] == drone.Id && burned[0].Zone == p.GraveyardZone,
                "Brann's repeated Battlecry burns the second Sparkbot to the graveyard with creator metadata");
            Check(!g.HistoryFacts.Query.HandEntries().Any(f => f.EntityId == burned[0].Id)
                && p.HandZone.Count(c => c[GameTag.DISPLAYED_CREATOR] == drone.Id) == 1,
                "only the first Sparkbot has a hand entry; the second never enters hand");
            Check(g.Random.CaptureState().Equals(probe.Random.CaptureState()), "both draws consumed under Brann with a full hand");
        }

        // TTN_719 with 8/9/10 cards in hand (the spell is one of them): only the slots freed by the cast take tokens.
        for (int handBefore = 8; handBefore <= 10; handBefore++)
        {
            var g = NewGame(30 + handBefore);
            var p = g.Player1;
            RefreshMana(p);
            FillHand(p, handBefore - 1);
            var spell = Add(p, Scrapheap);
            Check(p.HandZone.Count == handBefore && p.HandZone[handBefore - 1] == spell, "TTN_719 overflow fixture with " + handBefore + " cards");
            var probe = g.CloneExact(history: true);
            var expected = Enumerable.Range(0, 3).Select(_ => TokenIds[probe.Random.Next(TokenIds.Length)]).ToArray();
            Check(g.Process(PlayCardTask.Spell(p, spell)), "TTN_719 accepted from a " + handBefore + "-card hand");
            int yetis = handBefore - 1;
            int kept = Math.Min(3, 10 - yetis);
            int burnedCount = 3 - kept;
            Check(p.HandZone.Count == yetis + kept && p.HandZone.Take(yetis).All(c => c.Card.Id == NonMech),
                "TTN_719 from " + handBefore + " cards: " + yetis + " Yetis and " + kept + " Sparkbots remain in hand");
            Check(p.HandZone.Skip(yetis).Select(c => c.Card.Id).SequenceEqual(expected.Take(kept))
                && p.HandZone.Skip(yetis).All(c => c[GameTag.DISPLAYED_CREATOR] == spell.Id && c.Cost == 1),
                "TTN_719 keeps the first " + kept + " Sparkbot(s) in draw order: " + string.Join(",", expected.Take(kept)));
            var burned = p.GraveyardZone.OfType<Minion>().Where(c => c[GameTag.DISPLAYED_CREATOR] == spell.Id).ToArray();
            Check(burned.Length == burnedCount && burned.Select(c => c.Card.Id).SequenceEqual(expected.Skip(kept))
                && burned.All(c => c.Cost == 1 && c[GameTag.CREATOR] == spell.Id && c.Zone == p.GraveyardZone),
                "TTN_719 burns the overflow Sparkbot(s) to the graveyard in draw order: " + string.Join(",", expected.Skip(kept)));
            var keptIds = p.HandZone.Skip(yetis).Select(c => c.Id).ToHashSet();
            var generatedEntries = g.HistoryFacts.Query.HandEntries().Where(f => f.SourceId == spell.Id
                && f.EntryKind == HistoryHandEntryKind.Generated).ToArray();
            Check(generatedEntries.Length == kept && generatedEntries.All(f => keptIds.Contains(f.EntityId))
                && burned.All(c => !g.HistoryFacts.Query.HandEntries().Any(f => f.EntityId == c.Id)),
                "only the kept Sparkbots record Generated hand entries; burned ones never enter hand history (hand " + handBefore + ")");
            Check(!g.HistoryFacts.Query.Burns().Any(), "generated-card overflow adds no draw-burn fact (hand " + handBefore + ")");
            Check(g.Random.CaptureState().Equals(probe.Random.CaptureState()),
                "all three draws (kept or burned) still consume the three game.Random draws (hand " + handBefore + ")");
        }

        // TTN_719 forced onto an already-full hand at resolution: all three Sparkbots are burned in order.
        {
            var g = NewGame(35);
            var p = g.Player1;
            RefreshMana(p);
            FillHand(p, 10);
            var forced = (Spell)Entity.FromCard(p, Cards.FromId(Scrapheap), zone: p.SetasideZone);
            var probe = g.CloneExact(history: true);
            var expected = Enumerable.Range(0, 3).Select(_ => TokenIds[probe.Random.Next(TokenIds.Length)]).ToArray();
            Check(Generic.PlayCard(p, forced, null, -1, 0, skipPrePhase: true), "forced TTN_719 onto a full hand accepted");
            Check(forced.Zone == p.GraveyardZone && p.HandZone.Count == 10 && p.HandZone.All(c => c.Card.Id == NonMech),
                "full hand is unchanged and the spell resolves to the graveyard");
            var burned = p.GraveyardZone.OfType<Minion>().Where(c => c[GameTag.DISPLAYED_CREATOR] == forced.Id).ToArray();
            Check(burned.Length == 3 && burned.Select(c => c.Card.Id).SequenceEqual(expected)
                && burned.All(c => c.Cost == 1 && c[GameTag.CREATOR] == forced.Id),
                "all three Sparkbots are burned to the graveyard in draw order");
            Check(!g.HistoryFacts.Query.HandEntries().Any(f => f.SourceId == forced.Id || burned.Any(c => c.Id == f.EntityId))
                && !g.HistoryFacts.Query.Burns().Any(),
                "no burned Sparkbot produces a hand-entry or draw-burn fact");
            Check(g.Random.CaptureState().Equals(probe.Random.CaptureState()), "three draws consumed for the three burns");
        }
    }

    // ---------------------------------------------------------------- standalone play

    private static void TokenStandalonePlay()
    {
        for (int i = 0; i < TokenIds.Length; i++)
        {
            var g = NewGame(40 + i);
            var p = g.Player1;
            RefreshMana(p);
            var token = Add(p, TokenIds[i]);
            int setasideBefore = p.SetasideZone.Count;
            Check(token.Cost == 1 && token.Zone == p.HandZone, "standalone Sparkbot in hand: " + TokenIds[i]);
            Check(g.Process(PlayCardTask.Minion(p, token)), "standalone Sparkbot play accepted without a host: " + TokenIds[i]);
            var minion = (Minion)token;
            Check(minion.Zone == p.BoardZone && p.BoardZone.Count == 1 && p.BoardZone[0] == minion && p.UsedMana == 1,
                "played without a friendly Mech the Sparkbot enters as a normal minion: " + TokenIds[i]);
            Check(minion.Card.Id == TokenIds[i] && minion.Card.Cost == 1 && minion.BaseHealth == 1 && minion.Health == 1
                && minion.AttackDamage == 1 && minion.Damage == 0 && (minion.AppliedEnchantments?.Count ?? 0) == 0,
                "standalone Sparkbot keeps its printed 1-mana 1/1 body: " + TokenIds[i]);
            Check(ActiveKeyword(minion, i) && ActiveKeywordCount(minion) == 1,
                "standalone Sparkbot keeps its one printed keyword: " + TokenIds[i]);
            Check(!p.GraveyardZone.Any() && p.SetasideZone.Count == setasideBefore,
                "standalone Sparkbot does not merge or leave play: " + TokenIds[i]);
        }

        // A non-Mech neighbor is not a Magnetic host: the token still enters as its own 1/1.
        {
            var g = NewGame(48);
            var p = g.Player1;
            RefreshMana(p);
            var yeti = Summon(p, NonMech);
            var token = Add(p, "TTN_719t");
            Check(g.Process(PlayCardTask.Any(p, token, null, zonePosition: 1)), "Sparkbot next to a non-Mech accepted");
            Check(token.Zone == p.BoardZone && p.BoardZone.Count == 2 && token.ZonePosition == 1
                && ((Minion)token).AttackDamage == 1 && ((Minion)token).Health == 1 && ((Minion)token).HasDivineShield,
                "a non-Mech right neighbor is not a Magnetic host; the Sparkbot enters as a normal 1/1");
            Check(yeti.Zone == p.BoardZone && yeti.AttackDamage == 4 && yeti.Health == 5 && yeti.Damage == 0,
                "the non-Mech neighbor is unchanged");
        }
    }

    // ---------------------------------------------------------------- Magnetic attach for all eight tokens

    private static void TokenMagneticAttach()
    {
        for (int i = 0; i < TokenIds.Length; i++)
        {
            var g = NewGame(50 + i);
            var p = g.Player1;
            RefreshMana(p);
            var host = Summon(p, MechHost);
            var token = Add(p, TokenIds[i]);
            Check(token.Cost == 1 && token.Power?.PowerTask is MagneticTask && token.Card.Modular, "token fixture is Magnetic: " + TokenIds[i]);
            var options = p.Options().OfType<PlayCardTask>().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
                && t.Source?.Id == token.Id && t.Target == null).ToArray();
            var drop = options.FirstOrDefault(t => t.ZonePosition == host.ZonePosition);
            Check(drop != null && options.Length > 1 && options.Any(t => t.ZonePosition == host.ZonePosition + 1),
                "Magnetic token offers all board slots; the friendly Mech's slot is the merge drop: " + TokenIds[i]);
            Check(g.Process(drop), "Magnetic drop onto the friendly Mech accepted: " + TokenIds[i]);
            Check(token.Zone == p.SetasideZone && !p.BoardZone.Contains(token) && !p.HandZone.Contains(token) && p.UsedMana == 1,
                "merged Sparkbot leaves play for SETASIDE and spends its 1 Mana: " + TokenIds[i]);
            Check(host.Zone == p.BoardZone && host.ZonePosition == 0 && p.BoardZone.Count == 1
                && host.AttackDamage == 3 && host.BaseHealth == 4 && host.Health == 4 && host.Damage == 0,
                "Magnetic merge adds the Sparkbot's printed +1/+1 to the friendly Mech host: " + TokenIds[i]
                + " host=" + host.AttackDamage + "/" + host.BaseHealth + "/" + host.Health + "/" + host.Damage
                + " attaches=" + (host.AppliedEnchantments?.Count ?? 0)
                + " script=" + (host.AppliedEnchantments?.Count > 0 ? host.AppliedEnchantments[0][GameTag.TAG_SCRIPT_DATA_NUM_1] + "/" + host.AppliedEnchantments[0][GameTag.TAG_SCRIPT_DATA_NUM_2] : "none"));
            Check(host.AppliedEnchantments.Count == 1 && host.AppliedEnchantments[0].Card.Id == EnchantIds[i]
                && host.AppliedEnchantments[0].Creator == token && host.AppliedEnchantments[0].Target == host,
                "the official TTN_719e* merge actor is attached once to the host, created by the Sparkbot: " + TokenIds[i]);
            Check(ActiveKeyword(host, i) && ActiveKeywordCount(host) == 1,
                "merged host gains exactly the Sparkbot's printed keyword: " + TokenIds[i]);
            Check(!p.GraveyardZone.Any(), "Magnetic merge is not a death or burn: " + TokenIds[i]);
            // Kangor's Endless Army re-attaches each retained Modular actor with its stored ScriptTag1/2. The official
            // actor's Magnetic stat support must rebuild the same +1/+1 and keyword on a fresh Mech.
            var actor = host.AppliedEnchantments[0];
            Check(actor.ScriptTag1 == 1 && actor.ScriptTag2 == 1, "merge actor stores the Sparkbot's 1/1 script values: " + TokenIds[i]);
            var rebuilt = Summon(p, MechHost);
            Generic.AddEnchantmentBlock(g, actor.Card, (IPlayable)token, rebuilt, actor.ScriptTag1, actor.ScriptTag2);
            Check(rebuilt.AttackDamage == 3 && rebuilt.BaseHealth == 4 && rebuilt.Health == 4 && rebuilt.Damage == 0
                && rebuilt.AppliedEnchantments.Count == 1 && rebuilt.AppliedEnchantments[0].Card.Id == EnchantIds[i]
                && ActiveKeyword(rebuilt, i) && ActiveKeywordCount(rebuilt) == 1,
                "re-attaching the stored merge actor (Kangor path) rebuilds +1/+1 and the keyword: " + TokenIds[i]);
        }
    }

    // ---------------------------------------------------------------- each keyword's actual gameplay

    private static void KeywordEffects()
    {
        // 0 TTN_719t Divine Shield: absorbs the first incoming damage and breaks.
        {
            var host = NewHostWith(0, 60, out var g, out var p);
            var yeti = Summon(p.Opponent, NonMech);
            Check(host.HasDivineShield, "Divine Shield active on host");
            Attack(g, host, yeti);
            Check(yeti.Zone == p.Opponent.BoardZone && yeti.Damage == 3 && yeti.Health == 2, "host dealt 3 combat damage to the 4/5 Yeti");
            Check(host.Zone == p.BoardZone && host.Health == 4 && host.Damage == 0 && !host.HasDivineShield,
                "Divine Shield absorbed the Yeti's 4 damage and broke");
        }

        // 1 TTN_719t1 Taunt: enemy minion attacks can only target the Taunt host.
        {
            var host = NewHostWith(1, 61, out var g, out var p);
            var ally = Summon(p, NonMech);
            var enemy = Summon(p.Opponent, "CS2_120"); // River Crocolisk 2/3: weaker than the 3/4 host
            End(g);
            var q = p.Opponent;
            Check(g.CurrentPlayer == q && !enemy.IsExhausted && host.HasTaunt && !ally.HasTaunt, "opponent's turn: enemy attacker ready, only the host has Taunt");
            var attacks = q.Options().Where(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == enemy.Id).ToArray();
            Check(attacks.Length > 0 && attacks.All(t => t.Target?.Id == host.Id),
                "Taunt forces every enemy attack option onto the Taunt host");
            Check(!q.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == enemy.Id
                && (t.Target?.Id == ally.Id || t.Target?.Id == p.Hero.Id || t.Target?.Id == p.Hero.HeroPower?.Id)),
                "Taunt host shields the non-Taunt ally and the hero from enemy minion attacks");
            Check(!g.Process(MinionAttackTask.Any(q, enemy, ally)) && enemy.NumAttacksThisTurn == 0,
                "an enemy minion cannot bypass Taunt to attack the non-Taunt ally");
            Check(g.Process(MinionAttackTask.Any(q, enemy, host)) && enemy.NumAttacksThisTurn == 1,
                "an enemy minion can attack the Taunt host");
            Check(host.Zone == p.BoardZone && host.Health == 2 && host.Damage == 2 && host.HasTaunt
                && enemy.Damage == 3 && enemy.Health == 0 && enemy.Zone == q.GraveyardZone,
                "Taunt host took the 2 retaliation damage, killed the 2/3 attacker with its 3 Attack and remains on board with Taunt");
        }

        // 2 TTN_719t2 Rush: a Mech summoned this turn can attack an enemy minion immediately but not the hero.
        {
            var host = NewHostWith(2, 62, out var g, out var p);
            Check(host.IsRush && !host.IsExhausted && host.CanAttack,
                "Rush merge readies the newly summoned Mech for an immediate attack");
            var enemy = Summon(p.Opponent, "EX1_396"); // Mogu'shan Warden 1/7 Taunt
            var attacks = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == host.Id).ToArray();
            Check(attacks.Any(t => t.Target?.Id == enemy.Id), "Rush host can attack an enemy minion immediately");
            Check(attacks.All(t => t.Target?.Id != p.Opponent.Hero.Id), "Rush host cannot attack the enemy hero on the turn it entered");
            Check(g.Process(MinionAttackTask.Any(p, host, enemy)), "Rush host attacks the enemy minion immediately");
            Check(host.NumAttacksThisTurn == 1 && host.IsExhausted && host.Health == 3 && host.Damage == 1
                && enemy.Zone == p.Opponent.BoardZone && enemy.Damage == 3 && enemy.Health == 4,
                "Rush attack resolves once: 3 damage to the 1/7 target, 1 retaliation to the 3/4 host");
        }

        // 3 TTN_719t3 Windfury: two attacks in one turn, never a third.
        {
            var host = NewHostWith(3, 63, out var g, out var p);
            Check(host.HasWindfury, "Windfury active on host");
            End(g);
            End(g);
            var enemyHero = p.Opponent.Hero;
            int start = enemyHero.Health;
            Check(g.CurrentPlayer == p && !host.IsExhausted && host.AttackDamage == 3, "owner's next turn: Windfury host ready with 3 Attack");
            Check(g.Process(MinionAttackTask.Any(p, host, enemyHero)) && enemyHero.Health == start - 3
                && host.NumAttacksThisTurn == 1 && !host.IsExhausted && host.CanAttack,
                "Windfury first attack deals 3 and leaves the host ready for a second");
            Check(g.Process(MinionAttackTask.Any(p, host, enemyHero)) && enemyHero.Health == start - 6
                && host.NumAttacksThisTurn == 2 && host.IsExhausted,
                "Windfury second attack deals 3 and exhausts the host");
            Check(!g.Process(MinionAttackTask.Any(p, host, enemyHero)) && enemyHero.Health == start - 6,
                "Windfury allows exactly two attacks; the third is rejected");
        }

        // 4 TTN_719t4 Poisonous: any positive combat damage destroys the damaged minion.
        {
            var host = NewHostWith(4, 64, out var g, out var p);
            var target = Summon(p.Opponent, "EX1_396"); // 1/7 Taunt: 7 Health > 3 Attack
            Check(host.Poisonous && target.Health == 7 && target.AttackDamage == 1, "Poisonous host against a 7-Health minion fixture");
            Attack(g, host, target);
            Check(target.Zone == p.Opponent.GraveyardZone && target.IsDead,
                "Poisonous destroys the 7-Health minion that took only 3 damage");
            Check(host.Zone == p.BoardZone && host.Health == 3 && host.Damage == 1 && host.Poisonous,
                "Poisonous host survives the 1 retaliation with Poisonous intact");
        }

        // 5 TTN_719t5 Elusive: neither spells nor Hero Powers can target the host, from either side.
        {
            var host = NewHostWith(5, 65, out var g, out var p, CardClass.MAGE, CardClass.MAGE);
            var bystander = Summon(p, NonMech);
            Check(host.CantBeTargetedBySpells && host.CantBeTargetedByHeroPowers,
                "Elusive merge maps to both targeting protections");
            RefreshMana(p);
            var fireball = Add(p, "CS2_029");
            var spellOptions = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == fireball.Id).ToArray();
            Check(spellOptions.Any(t => t.Target?.Id == bystander.Id) && spellOptions.Any(t => t.Target?.Id == p.Opponent.Hero.Id)
                && spellOptions.All(t => t.Target?.Id != host.Id),
                "own Fireball can target the ordinary friendly minion and heroes but never the Elusive host");
            var powerOptions = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER).ToArray();
            Check(p.Hero.HeroPower != null && powerOptions.Length > 0 && powerOptions.All(t => t.Target?.Id != host.Id),
                "own hero power cannot target the Elusive host");
            Check(!g.Process(PlayCardTask.Any(p, fireball, host)) && fireball.Zone == p.HandZone && p.UsedMana == 0,
                "Fireball aimed at the Elusive host is rejected without spending Mana");
            End(g);
            var q = p.Opponent;
            RefreshMana(q);
            var enemyFireball = Add(q, "CS2_029");
            Check(!q.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == enemyFireball.Id && t.Target?.Id == host.Id),
                "opponent's Fireball cannot target the Elusive host either");
            Check(!g.Process(PlayCardTask.Any(q, enemyFireball, host)) && enemyFireball.Zone == q.HandZone,
                "opponent's Fireball aimed at the Elusive host is rejected");
            Check(host.Zone == p.BoardZone && host.Health == 4 && host.Damage == 0, "Elusive host untouched");
        }

        // 6 TTN_719t6 Reborn: dying returns the base host with 1 Health and Reborn spent.
        {
            var host = NewHostWith(6, 66, out var g, out var p);
            Check(host[GameTag.REBORN] == 1 && host[GameTag.HAS_BEEN_REBORN] == 0, "Reborn armed on the host");
            Kill(g, host);
            Check(host.Zone == p.GraveyardZone && host.IsDead, "the original 3/4 host died");
            var reborn = p.BoardZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == MechHost && m[GameTag.HAS_BEEN_REBORN] == 1);
            Check(reborn != null && reborn.Id != host.Id && reborn.Zone == p.BoardZone,
                "Reborn summoned a new physical copy of the host");
            Check(reborn.AttackDamage == 2 && reborn.BaseHealth == 3 && reborn.Health == 1 && reborn.Damage == 2
                && reborn[GameTag.REBORN] == 0 && !reborn.HasDivineShield && (reborn.AppliedEnchantments?.Count ?? 0) == 0,
                "Reborn copy is the base 2/3 host at 1 Health with Reborn spent and no Magnetic buff");
            Check(!p.BoardZone.Any(m => m.Card.Id == MechHost && m[GameTag.REBORN] == 1 && m[GameTag.HAS_BEEN_REBORN] == 0),
                "the spent Reborn host cannot trigger Reborn a second time");
        }

        // 7 TTN_719t7 Lifesteal: combat damage heals the controller's hero.
        {
            var host = NewHostWith(7, 67, out var g, out var p);
            p.Hero.Damage = 5;
            int start = p.Opponent.Hero.Health;
            Check(host.HasLifeSteal && p.Hero.Health == 25, "Lifesteal host and a damaged friendly hero fixture");
            Attack(g, host, p.Opponent.Hero);
            Check(p.Opponent.Hero.Health == start - 3, "Lifesteal host deals 3 to the enemy hero");
            Check(p.Hero.Damage == 2 && p.Hero.Health == 28, "Lifesteal heals the controller's hero for the 3 damage actually dealt");
        }
    }

    // ---------------------------------------------------------------- full-board Magnetic drop

    private static void FullBoardMagnetic()
    {
        var g = NewGame(70);
        var p = g.Player1;
        RefreshMana(p);
        var left = Summon(p, NonMech);
        var host = Summon(p, MechHost);
        for (int i = 0; i < 5; i++) Summon(p, NonMech);
        Check(p.BoardZone.IsFull && p.BoardZone.Count == 7 && host.ZonePosition == 1 && left.ZonePosition == 0,
            "full board fixture with a friendly Mech at slot 1");
        var token = Add(p, "TTN_719t1"); // Taunt
        var options = p.Options().OfType<PlayCardTask>().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == token.Id && t.Target == null).ToArray();
        Check(options.Length == 1 && options[0].ZonePosition == host.ZonePosition,
            "on a full board the Sparkbot offers only the friendly Mech's slot as a Magnetic drop");
        Check(g.Process(options[0]), "full-board Magnetic drop accepted");
        Check(p.BoardZone.IsFull && p.BoardZone.Count == 7 && p.BoardZone[1] == host && host.ZonePosition == 1
            && host.AttackDamage == 3 && host.BaseHealth == 4 && host.Health == 4 && host.HasTaunt
            && host.AppliedEnchantments.Count == 1 && host.AppliedEnchantments[0].Card.Id == "TTN_719e1",
            "full-board merge adds +1/+1 and Taunt without taking a board slot");
        Check(token.Zone == p.SetasideZone && !p.BoardZone.Contains(token) && !p.HandZone.Contains(token)
            && p.UsedMana == 1 && !p.GraveyardZone.Any(),
            "the merged Sparkbot moves to SETASIDE, not the graveyard, and spends 1 Mana");
        Check(p.BoardZone[0] == left && left.AttackDamage == 4 && left.Health == 5 && left.Damage == 0,
            "the non-Mech neighbor is never merged");
    }

    // ---------------------------------------------------------------- clone/snapshot/history continuity

    private static void CheckForks(Game g, Controller owner, IPlayable generator, string[] expectedIds, string scene)
    {
        var baseline = Canonical.State(g);
        foreach (var fork in new[] { g.CloneExact(history: true), Game.LoadSnapshot(g.SaveSnapshot()) })
        {
            Check(Canonical.State(fork) == baseline, scene + ": clone/snapshot preserves the full generated-hand state");
            var fp = fork.Player1;
            var held = fp.HandZone.Where(c => c[GameTag.DISPLAYED_CREATOR] == generator.Id).ToArray();
            Check(held.Length == expectedIds.Length && held.Select(c => c.Card.Id).SequenceEqual(expectedIds),
                scene + ": fork keeps the generated Sparkbots and their hand order: " + string.Join(",", expectedIds));
            for (int i = 0; i < held.Length; i++)
            {
                Check(held[i][GameTag.CREATOR] == generator.Id && held[i].Cost == 1 && held[i].Card.Cost == 1
                    && held[i].Power?.PowerTask is MagneticTask && TokenIds.Contains(held[i].Card.Id),
                    scene + ": fork keeps token creator, 1 Cost and Magnetic power: " + held[i].Card.Id);
            }
            var entries = fork.HistoryFacts.Query.HandEntries().Where(f => held.Any(c => c.Id == f.EntityId)).ToArray();
            Check(entries.Length == held.Length && entries.All(f => f.EntryKind == HistoryHandEntryKind.Generated
                && f.SourceId == generator.Id && f.ControllerId == fp.Id),
                scene + ": fork keeps the Generated hand-entry history attributed to " + generator.Card.Id);
            // A restored generated token is still playable as Magnetic and merges +1/+1 and its keyword.
            RefreshMana(fp);
            var host = Summon(fp, MechHost);
            var first = held[0];
            int index = Array.IndexOf(TokenIds, first.Card.Id);
            var option = MagneticDropOption(fp, first, host);
            Check(option != null && fork.Process(option), scene + ": restored token is playable as Magnetic: " + first.Card.Id);
            Check(first.Zone == fp.SetasideZone && host.AttackDamage == 3 && host.BaseHealth == 4 && host.Health == 4
                && host.AppliedEnchantments.Count == 1 && host.AppliedEnchantments[0].Card.Id == EnchantIds[index]
                && ActiveKeyword(host, index) && ActiveKeywordCount(host) == 1,
                scene + ": restored token still merges +1/+1 and its keyword: " + first.Card.Id);
            var roundTrip = Game.LoadSnapshot(fork.SaveSnapshot());
            Check(Canonical.State(roundTrip) == Canonical.State(fork), scene + ": fork after the merge remains snapshot-stable");
        }
        Check(Canonical.State(g) == baseline, scene + ": original game is untouched by clone/snapshot probes");
    }

    private static void SnapshotAndHistory()
    {
        // TTN_719: three generated tokens in hand survive clone/snapshot and remain playable as Magnetic.
        {
            var g = NewGame(80);
            var p = g.Player1;
            RefreshMana(p);
            var spell = Add(p, Scrapheap);
            Check(g.Process(PlayCardTask.Spell(p, spell)), "TTN_719 cast for clone/snapshot proof accepted");
            var ids = p.HandZone.Select(c => c.Card.Id).ToArray();
            Check(ids.Length == 3 && ids.All(TokenIds.Contains), "three generated Sparkbots in hand before fork");
            CheckForks(g, p, spell, ids, "TTN_719");
        }

        // TTN_860: the single generated token survives clone/snapshot and remains playable as Magnetic.
        {
            var g = NewGame(81);
            var p = g.Player1;
            RefreshMana(p);
            var drone = Add(p, Drone);
            Check(g.Process(PlayCardTask.Minion(p, drone)), "TTN_860 play for clone/snapshot proof accepted");
            var ids = p.HandZone.Where(c => c[GameTag.DISPLAYED_CREATOR] == drone.Id).Select(c => c.Card.Id).ToArray();
            Check(ids.Length == 1, "one generated Sparkbot in hand before fork");
            CheckForks(g, p, drone, ids, "TTN_860");
        }

        // Burned-token history survives clone/snapshot (TTN_719 forced onto a full hand).
        {
            var g = NewGame(82);
            var p = g.Player1;
            RefreshMana(p);
            FillHand(p, 10);
            var forced = (Spell)Entity.FromCard(p, Cards.FromId(Scrapheap), zone: p.SetasideZone);
            Check(Generic.PlayCard(p, forced, null, -1, 0, skipPrePhase: true), "forced TTN_719 for burn-history fork accepted");
            var baseline = Canonical.State(g);
            foreach (var fork in new[] { g.CloneExact(history: true), Game.LoadSnapshot(g.SaveSnapshot()) })
            {
                Check(Canonical.State(fork) == baseline, "clone/snapshot preserves the full-hand burn state");
                var burned = fork.Player1.GraveyardZone.OfType<Minion>().Where(c => c[GameTag.DISPLAYED_CREATOR] == forced.Id).ToArray();
                Check(burned.Length == 3 && burned.All(c => c.Cost == 1 && c[GameTag.CREATOR] == forced.Id)
                    && !fork.HistoryFacts.Query.HandEntries().Any(f => f.SourceId == forced.Id || burned.Any(c => c.Id == f.EntityId)),
                    "fork keeps all three burned Sparkbots in the graveyard with no hand entries");
                Check(fork.Player1.HandZone.Count == 10 && fork.Player1.HandZone.All(c => c.Card.Id == NonMech),
                    "fork keeps the full hand untouched");
            }
        }
    }
}
