using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

/// <summary>
/// Runtime proofs for WildAlteracBatch: Fractured in Alterac Valley (set 1626) + Onyxia's Lair cards that build on
/// shared engine primitives (Freeze, timed Objectives, cost rules, Discover, Deathrattle, triggered draw/buff).
/// Every registered collectible card is exercised on a real game with positive and negative controls.
/// </summary>
internal static partial class AlteracBatchProof
{
    private const int Alterac = 1626;

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "alterac-batch: " + message);

    private static readonly List<string> Failures = new();

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error)
        {
            var detail = error;
            while (detail.InnerException != null) detail = detail.InnerException;
            Failures.Add(name + ": " + error.Message + (detail != error ? " => " + detail.Message : ""));
        }
    }

    internal static void Run()
    {
        RunCase(Registration, "registration and Wild admission");
        RunCase(Glaciate, "AV_107 Glaciate");
        RunCase(BattleVicar, "ONY_022 Battle Vicar");
        RunCase(Boomkin, "ONY_018 Boomkin");
        RunCase(Popsicooler, "AV_102 Popsicooler");
        RunCase(SnowblindHarpy, "AV_112 Snowblind Harpy");
        RunCase(TowerSergeant, "AV_125 Tower Sergeant");
        RunCase(BunkerSergeant, "AV_126 Bunker Sergeant");
        RunCase(BloodGuard, "AV_129 Blood Guard");
        RunCase(Legionnaire, "AV_130 Legionnaire");
        RunCase(KoboldTaskmaster, "AV_136 Kobold Taskmaster");
        RunCase(DireFrostwolf, "AV_211 Dire Frostwolf");
        RunCase(RamCommander, "AV_219 Ram Commander");
        RunCase(WardenOfChains, "AV_262 Warden of Chains");
        RunCase(ClawfuryAdept, "AV_294 Clawfury Adept");
        RunCase(Scrapsmith, "AV_323 Scrapsmith");
        RunCase(SneakingUp, "AV_335 Hunter Common");
        RunCase(CheatySnobold, "AV_251 Cheaty Snobold");
        RunCase(LuminousGeode, "AV_326 Luminous Geode");
        RunCase(VitalitySurge, "AV_213 Vitality Surge");
        RunCase(FelfireInTheHole, "AV_281 Felfire in the Hole!");
        RunCase(GiftOfTheNaaru, "AV_330 Gift of the Naaru");
        RunCase(ShadowWordDevour, "AV_324 Shadow Word: Devour");
        RunCase(UndyingDisciple, "AV_325 Undying Disciple");
        RunCase(SpiritGuide, "AV_328 Spirit Guide");
        RunCase(StormpikeBattleRam, "AV_334 Stormpike Battle Ram");
        RunCase(IrondeepTrogg, "AV_137 Irondeep Trogg");
        RunCase(TemplarCaptain, "AV_339 Templar Captain");
        RunCase(CavalryHorn, "AV_341 Cavalry Horn");
        RunCase(ProtectTheInnocent, "AV_342 Protect the Innocent");
        RunCase(SnowballFight, "AV_250 Snowball Fight!");
        RunCase(SnowedIn, "AV_322 Snowed In");
        RunCase(MassPolymorph, "AV_218 Mass Polymorph");
        RunCase(BuildASnowman, "AV_282 Build a Snowman");
        RunCase(HeartOfTheWild, "AV_292 Heart of the Wild");
        RunCase(DunBaldarBunker, "AV_147 Dun Baldar Bunker");
        RunCase(WildpawCavern, "AV_268 Wildpaw Cavern");
        RunCase(FrostwolfKennels, "AV_360 Frostwolf Kennels");
        RunCase(DesecratedGraveyard, "AV_657 Desecrated Graveyard");
        RunCase(IcebloodGarrison, "AV_660 Iceblood Garrison");
        RunCase(StormpikeAidStation, "AV_664 Stormpike Aid Station");
        RunCase(DeepBreath, "ONY_006 Deep Breath");
        RunCase(Haleh, "ONY_007 Haleh, Matron Protectorate");
        RunCase(DontStandInTheFire, "ONY_011 Don't Stand in the Fire!");
        RunCase(BracingCold, "ONY_013 Bracing Cold");
        RunCase(HitItVeryHard, "ONY_023 Hit It Very Hard");
        RunCase(ShoulderCheck, "ONY_025 Shoulder Check");
        RunCase(OnyxianDrake, "ONY_024 Onyxian Drake");
        RunMore();
        RunMore2();
        RunMore3();
        RunMore4();
        RunMore5();
        RunMore6();
        RunMore7();
        if (Failures.Count > 0)
            throw new Exception("alterac-batch: " + Failures.Count + " failing case(s):\n" + string.Join("\n", Failures));
        Console.WriteLine("PASS alterac-batch: " + (BatchCards.Length + Batch2Cards.Length + Batch3Cards.Length + Round9Cards.Length + Round13Cards.Length + Round16Cards.Length + Round18Cards.Length + Round20Cards.Length) + " collectible Alterac Valley / Onyxia's Lair cards and " +
            (TokenCards.Length + Batch2Tokens.Length + Batch3Tokens.Length + Batch4Tokens.Length + Batch5Tokens.Length + Batch6Tokens.Length + Batch7Tokens.Length + Batch8Tokens.Length + 1) + " tokens/enchantments registered and verified");
    }

    // ------------------------------------------------------------------ fixtures

    private static readonly (string Id, int Dbf, CardType Type, CardClass Class, int Cost, int Atk, int Health)[] BatchCards =
    {
        ("AV_102", 66887, CardType.MINION, CardClass.NEUTRAL, 3, 3, 3),
        ("AV_107", 67192, CardType.SPELL, CardClass.SHAMAN, 6, 0, 0),
        ("AV_112", 67352, CardType.MINION, CardClass.NEUTRAL, 3, 3, 4),
        ("AV_125", 70225, CardType.MINION, CardClass.NEUTRAL, 4, 4, 4),
        ("AV_126", 70226, CardType.MINION, CardClass.NEUTRAL, 3, 2, 4),
        ("AV_129", 70231, CardType.MINION, CardClass.NEUTRAL, 5, 4, 7),
        ("AV_130", 70232, CardType.MINION, CardClass.NEUTRAL, 6, 9, 3),
        ("AV_136", 70240, CardType.MINION, CardClass.NEUTRAL, 3, 2, 4),
        ("AV_137", 70241, CardType.MINION, CardClass.NEUTRAL, 1, 1, 2),
        ("AV_147", 71321, CardType.SPELL, CardClass.HUNTER, 2, 0, 0),
        ("AV_211", 67209, CardType.MINION, CardClass.DRUID, 4, 4, 4),
        ("AV_213", 67211, CardType.SPELL, CardClass.PALADIN, 2, 0, 0),
        ("AV_218", 67224, CardType.SPELL, CardClass.MAGE, 7, 0, 0),
        ("AV_219", 67233, CardType.MINION, CardClass.NEUTRAL, 2, 2, 2),
        ("AV_250", 67751, CardType.SPELL, CardClass.SHAMAN, 3, 0, 0),
        ("AV_251", 67761, CardType.MINION, CardClass.SHAMAN, 3, 3, 4),
        ("AV_262", 67887, CardType.MINION, CardClass.DEMONHUNTER, 4, 2, 6),
        ("AV_268", 68187, CardType.SPELL, CardClass.SHAMAN, 4, 0, 0),
        ("AV_281", 70003, CardType.SPELL, CardClass.WARLOCK, 5, 0, 0),
        ("AV_282", 70005, CardType.SPELL, CardClass.MAGE, 3, 0, 0),
        ("AV_292", 70249, CardType.SPELL, CardClass.DRUID, 3, 0, 0),
        ("AV_294", 70295, CardType.MINION, CardClass.DRUID, 2, 2, 3),
        ("AV_322", 68246, CardType.SPELL, CardClass.WARRIOR, 3, 0, 0),
        ("AV_323", 68255, CardType.MINION, CardClass.WARRIOR, 3, 2, 4),
        ("AV_324", 70020, CardType.SPELL, CardClass.PRIEST, 1, 0, 0),
        ("AV_325", 70021, CardType.MINION, CardClass.PRIEST, 6, 3, 7),
        ("AV_326", 70022, CardType.MINION, CardClass.PRIEST, 2, 1, 4),
        ("AV_328", 70024, CardType.MINION, CardClass.PRIEST, 5, 5, 5),
        ("AV_330", 70026, CardType.SPELL, CardClass.PRIEST, 1, 0, 0),
        ("AV_334", 70104, CardType.MINION, CardClass.HUNTER, 4, 4, 3),
        ("AV_335", 70105, CardType.MINION, CardClass.HUNTER, 3, 4, 3),
        ("AV_339", 70262, CardType.MINION, CardClass.PALADIN, 8, 8, 8),
        ("AV_341", 70264, CardType.WEAPON, CardClass.PALADIN, 5, 3, 2),
        ("AV_342", 70263, CardType.SPELL, CardClass.PALADIN, 5, 0, 0),
        ("AV_360", 73528, CardType.SPELL, CardClass.DRUID, 3, 0, 0),
        ("AV_657", 72440, CardType.SPELL, CardClass.WARLOCK, 3, 0, 0),
        ("AV_660", 72460, CardType.SPELL, CardClass.WARRIOR, 2, 0, 0),
        ("AV_664", 72563, CardType.SPELL, CardClass.PRIEST, 3, 0, 0),
        ("ONY_006", 71229, CardType.SPELL, CardClass.MAGE, 5, 0, 0),
        ("ONY_007", 71230, CardType.MINION, CardClass.MAGE, 8, 4, 12),
        ("ONY_011", 71234, CardType.SPELL, CardClass.SHAMAN, 5, 0, 0),
        ("ONY_013", 71236, CardType.SPELL, CardClass.SHAMAN, 2, 0, 0),
        ("ONY_018", 71241, CardType.MINION, CardClass.DRUID, 5, 4, 5),
        ("ONY_022", 71248, CardType.MINION, CardClass.PALADIN, 2, 1, 3),
        ("ONY_023", 71249, CardType.SPELL, CardClass.WARRIOR, 1, 0, 0),
        ("ONY_024", 71250, CardType.MINION, CardClass.WARRIOR, 4, 4, 5),
        ("ONY_025", 71251, CardType.SPELL, CardClass.WARRIOR, 1, 0, 0),
    };

    private static readonly (string Id, int Dbf)[] TokenCards =
    {
        ("AV_125e", 80081), ("AV_129e", 74939), ("AV_130e", 70233), ("AV_136e", 73746), ("AV_136t", 71424),
        ("AV_211t", 72718), ("AV_218t", 72677), ("AV_219t", 67247), ("AV_257t", 72818), ("AV_262e2", 71376),
        ("AV_282t", 70006), ("AV_282t2", 70007), ("AV_282t3", 70008), ("AV_282t4", 70009), ("AV_282t5", 70010),
        ("AV_292e", 70250), ("AV_292e2", 74750), ("AV_294e", 70296), ("AV_323t", 71040), ("AV_324e2", 76050),
        ("AV_324e3", 76057), ("AV_326e", 71092), ("AV_335e", 70111), ("AV_342t", 71151), ("AV_657t", 72441),
        ("AV_664e2", 73454), ("ONY_023e", 71262), ("ONY_025e", 80068),
    };

    private static Game NewGame(CardClass p1Class = CardClass.MAGE, CardClass p2Class = CardClass.MAGE, int seed = 53,
        string[] p1Deck = null, string[] p2Deck = null)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            Player1Deck = (p1Deck ?? Enumerable.Repeat("CS2_182", 30).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = (p2Deck ?? Enumerable.Repeat("CS2_182", 30).ToArray()).Select(Cards.FromId).ToList(),
            Shuffle = false,
            SkipMulligan = true,
            SkipCoin = true,
            History = true,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            RandomSeed = seed
        };
        var game = new Game(config);
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in p.HandZone.ToArray()) { p.HandZone.Remove(card); p.SetasideZone.Add(card); }
            p.BaseMana = 10;
            p.UsedMana = 0;
            p.TemporaryMana = 0;
        }
        return game;
    }

    private static void ClearHand(Controller c)
    {
        foreach (var card in c.HandZone.ToArray()) { c.HandZone.Remove(card); c.SetasideZone.Add(card); }
    }

    private static void SetDeck(Controller c, params string[] ids)
    {
        foreach (var card in c.DeckZone.ToArray()) c.DeckZone.Remove(card);
        for (int i = 0; i < ids.Length; i++)
            c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(ids[i])), i);
    }

    private static IPlayable ToHand(Controller c, string id)
    {
        var entity = Entity.FromCard(c, Cards.FromId(id));
        c.HandZone.Add(entity);
        return entity;
    }

    private static IPlayable Play(Game g, Controller c, string id, ICharacter target = null)
    {
        var card = ToHand(c, id);
        Core2026Proof.PlayEntity(g, c, card, target);
        return card;
    }

    private static IPlayable Choose(Game g, Controller p, string id, int branch, ICharacter target = null)
    {
        var card = Core2026Proof.Add(p, id);
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.Source?.Id == card.Id && t.ChooseOne == branch
            && t.Target?.Id == target?.Id);
        Check(task != null, id + " option enumerated: branch " + branch);
        Check(g.Process(task), id + " option accepted: branch " + branch);
        return card;
    }

    // Direct damage through the ordinary DamageTask pipeline (events, triggers and lethal marking included).
    private static void Ping(Game g, IPlayable source, ICharacter target, int amount)
    {
        new DamageTask(amount, EntityType.TARGET).Process(g, source.Controller, source, target, new TaskStack());
        g.DeathProcessingAndAuraUpdate();
    }

    // ------------------------------------------------------------------ registration

    private static void Registration()
    {
        Check(BatchCards.Length == 47, "47 collectible cards in this batch");
        foreach (var row in BatchCards)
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
        foreach (var row in TokenCards)
        {
            var card = Cards.FromId(row.Id);
            Check(card != null && card.Implemented && card.AssetId == row.Dbf, row.Id + "/" + row.Dbf + " token registered");
            Check(!card.Collectible, row.Id + " is a non-collectible token/enchantment");
        }
        Check(Cards.FromId("ONY_025")[GameTag.TRADEABLE] == 1, "ONY_025 carries printed Tradeable");
        Check(Cards.FromId("ONY_011")[GameTag.OVERLOAD] == 1, "ONY_011 carries printed Overload (1)");
        Check(Cards.FromId("AV_226") is { Implemented: true, IsSecret: true, AssetId: 67243 },
            "Ice Trap uses the countered spell return hook");
    }

    // ------------------------------------------------------------------ Core reprints

    private static void Glaciate()
    {
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var card = ToHand(p, "AV_107");
        Core2026Proof.PlayEntity(g, p, card);
        Check(p.Choice != null, "AV_107 opens a Discover choice");
        var offers = p.Choice.Choices.ToArray();
        Check(offers.Length == 3, "three Discover offers");
        Check(offers.All(x => g.IdEntityDic[x].Card.Type == CardType.MINION && g.IdEntityDic[x].Card.Cost == 8),
            "all offers are 8-Cost minions");
        int chosenId = offers[1];
        string chosenCardId = g.IdEntityDic[chosenId].Card.Id;
        CoreCostProof.Answer(g, chosenId);
        Check(p.Choice == null && !g.Resolution.HasSuspendedEffect, "Discover answer completes the cast");
        var summoned = p.BoardZone.SingleOrDefault(m => m.Card.Id == chosenCardId);
        Check(summoned != null && summoned.IsFrozen, "selected 8-Cost minion is summoned and Frozen");
        Check(card.Zone == p.GraveyardZone, "Glaciate goes to the graveyard");
        Check(p.HandZone.Count == 0, "the spell does not add cards to hand");
    }

    private static void BattleVicar()
    {
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var card = ToHand(p, "ONY_022");
        Core2026Proof.PlayEntity(g, p, card);
        Check(p.Choice != null, "ONY_022 opens a Discover choice");
        var offers = p.Choice.Choices.ToArray();
        Check(offers.Length == 3, "three Discover offers");
        Check(offers.All(x => g.IdEntityDic[x].Card.Type == CardType.SPELL
            && g.IdEntityDic[x].Card[GameTag.SPELL_SCHOOL] == 5), "all offers are Holy spells");
        int chosenId = offers[1];
        string chosenCardId = g.IdEntityDic[chosenId].Card.Id;
        CoreCostProof.Answer(g, chosenId);
        Check(p.Choice == null && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == chosenCardId,
            "selected Holy spell is added to hand");
        Check(card.Zone == p.BoardZone && p.BoardZone.Any(m => m.Card.Id == "ONY_022"),
            "Battle Vicar enters play after its Discover resolves");
    }

    private static void Boomkin()
    {
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        p.Hero.Damage = 12;
        Choose(g, p, "ONY_018", 1);
        Check(p.Hero.Damage == 4 && p.Opponent.Hero.Damage == 0, "heal branch restores 8 Health to own hero only");
        Check(p.BoardZone.Any(m => m.Card.Id == "ONY_018"), "Boomkin enters play on the heal branch");

        var g2 = NewGame(CardClass.DRUID);
        var p2 = g2.Player1;
        Choose(g2, p2, "ONY_018", 2, p2.Opponent.Hero);
        Check(p2.Opponent.Hero.Damage == 4 && p2.Hero.Damage == 0, "damage branch deals 4 to the chosen enemy");
        Check(p2.BoardZone.Any(m => m.Card.Id == "ONY_018"), "Boomkin enters play on the damage branch");
    }

    // ------------------------------------------------------------------ Neutral / Druid / Shaman minions

    private static void Popsicooler()
    {
        var g = NewGame();
        var p = g.Player1;
        var op = p.Opponent;
        var popsi = Core2026Proof.Summon(p, "AV_102");
        var a = Core2026Proof.Summon(op, "CS2_182");
        var b = Core2026Proof.Summon(op, "CS2_182");
        var c = Core2026Proof.Summon(op, "CS2_182");
        Core2026Proof.Kill(g, popsi);
        var frozen = new[] { a, b, c }.Count(m => m.IsFrozen);
        Check(frozen == 2, "Deathrattle Freezes exactly two random enemy minions (" + frozen + ")");
        Check(a.Zone == op.BoardZone && b.Zone == op.BoardZone && c.Zone == op.BoardZone
            && a.Damage == 0 && b.Damage == 0 && c.Damage == 0, "Freeze does not damage or remove minions");
        Check(!op.Hero.IsFrozen && !p.Hero.IsFrozen, "heroes are not Frozen");

        var g1 = NewGame(seed: 59);
        var p1 = g1.Player1;
        var popsi1 = Core2026Proof.Summon(p1, "AV_102");
        var only = Core2026Proof.Summon(p1.Opponent, "CS2_182");
        Core2026Proof.Kill(g1, popsi1);
        Check(only.IsFrozen, "one enemy minion: it is Frozen");

        var g0 = NewGame(seed: 61);
        var popsi0 = Core2026Proof.Summon(g0.Player1, "AV_102");
        Core2026Proof.Kill(g0, popsi0);
        Check(g0.State == State.RUNNING && g0.Player1.Opponent.BoardZone.Count == 0,
            "no enemy minions: Deathrattle resolves harmlessly");
    }

    private static void SnowblindHarpy()
    {
        var g = NewGame();
        var p = g.Player1;
        ToHand(p, "AV_266"); // Windchill, a Frost spell
        Play(g, p, "AV_112");
        Check(p.Hero.Armor == 5, "holding a Frost spell grants 5 Armor");

        var g2 = NewGame();
        var p2 = g2.Player1;
        ToHand(p2, "CS2_029"); // Fireball, not Frost
        Play(g2, p2, "AV_112");
        Check(p2.Hero.Armor == 0, "holding a non-Frost spell grants no Armor");

        var g3 = NewGame();
        var p3 = g3.Player1;
        ToHand(p3, "CS2_024"); // Frostbolt, a Frost spell
        ToHand(p3, "CS2_029");
        Play(g3, p3, "AV_112");
        Check(p3.Hero.Armor == 5, "one Frost spell among other cards is enough");
    }

    private static void TowerSergeant()
    {
        var g0 = NewGame();
        var solo = (Minion)Play(g0, g0.Player1, "AV_125");
        Check(solo.AttackDamage == 4 && solo.Health == 4, "no other minions: stays 4/4");

        var g1 = NewGame();
        Core2026Proof.Summon(g1.Player1, "CS2_182");
        var one = (Minion)Play(g1, g1.Player1, "AV_125");
        Check(one.AttackDamage == 4 && one.Health == 4, "exactly one other minion: stays 4/4");

        var g2 = NewGame();
        Core2026Proof.Summon(g2.Player1, "CS2_182");
        Core2026Proof.Summon(g2.Player1, "CS2_182");
        var two = (Minion)Play(g2, g2.Player1, "AV_125");
        Check(two.AttackDamage == 6 && two.Health == 6, "two other minions: gains +2/+2 (4/4 -> 6/6)");
        Check(g2.Player1.BoardZone.Count == 3, "all three friendly minions are present");
    }

    private static void BunkerSergeant()
    {
        var g0 = NewGame();
        var p0 = g0.Player1;
        var only = Core2026Proof.Summon(p0.Opponent, "CS2_182");
        Play(g0, p0, "AV_126");
        Check(only.Damage == 0, "opponent has one minion: no damage");

        var g1 = NewGame();
        var p1 = g1.Player1;
        var ally = Core2026Proof.Summon(p1, "CS2_182");
        var e1 = Core2026Proof.Summon(p1.Opponent, "CS2_182");
        var e2 = Core2026Proof.Summon(p1.Opponent, "CS2_182");
        Play(g1, p1, "AV_126");
        Check(e1.Damage == 1 && e2.Damage == 1, "two enemy minions: both take 1 damage");
        Check(ally.Damage == 0 && p1.Opponent.Hero.Damage == 0, "friendly minion and enemy hero untouched");
    }

    private static void BloodGuard()
    {
        var g = NewGame();
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var guard = (Minion)Play(g, p, "AV_129");
        Ping(g, guard, guard, 2);
        Check(guard.Damage == 2 && guard.AttackDamage == 5, "Blood Guard takes damage and gains +1 Attack itself (5 Attack)");
        Check(ally.AttackDamage == 5, "other friendly minion gains +1 Attack");
        Check(enemy.AttackDamage == 4, "enemy minion is not buffed");
        Ping(g, guard, guard, 2);
        Check(guard.Health == 3 && guard.AttackDamage == 6 && ally.AttackDamage == 6,
            "a second damage event triggers the buff again");
    }

    private static void Legionnaire()
    {
        var g = NewGame();
        var p = g.Player1;
        var handMinion = (Minion)ToHand(p, "CS2_182");
        var handSpell = ToHand(p, "CS2_029");
        var legion = (Minion)Play(g, p, "AV_130");
        Core2026Proof.Kill(g, legion);
        Check(handMinion.AttackDamage == 6 && handMinion.Health == 7 && handMinion.BaseHealth == 7,
            "minion in hand gets +2/+2 (4/5 -> 6/7)");
        Check(handSpell.Card.Id == "CS2_029" && handSpell.Cost == 4, "spell in hand is not buffed");
    }

    private static void KoboldTaskmaster()
    {
        var g = NewGame();
        var p = g.Player1;
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Play(g, p, "AV_136");
        var scraps = p.HandZone.Where(h => h.Card.Id == "AV_136t").ToArray();
        Check(scraps.Length == 2 && scraps.All(h => h.Card.Type == CardType.SPELL && h.Cost == 1),
            "Battlecry adds two 1-Cost Armor Scraps to hand");
        Core2026Proof.PlayEntity(g, p, scraps[0], enemy);
        Check(enemy.AttackDamage == 4 && enemy.Health == 7 && enemy.Damage == 0,
            "Armor Scrap gives a minion +2 Health (4/5 -> 4/7)");
        Check(p.HandZone.Count(h => h.Card.Id == "AV_136t") == 1, "only the played Armor Scrap is consumed");
    }

    private static void DireFrostwolf()
    {
        var g = NewGame();
        var p = g.Player1;
        var wolf = (Minion)Play(g, p, "AV_211");
        Check(wolf.HasStealth, "Dire Frostwolf enters with printed Stealth");
        Core2026Proof.Kill(g, wolf);
        var cub = p.BoardZone.SingleOrDefault(m => m.Card.Id == "AV_211t");
        Check(cub != null && cub.AttackDamage == 2 && cub.Health == 2 && cub.HasStealth,
            "Deathrattle summons a 2/2 Frostwolf Cub with Stealth");
    }

    private static void RamCommander()
    {
        var g = NewGame();
        var p = g.Player1;
        Play(g, p, "AV_219");
        var rams = p.HandZone.Where(h => h.Card.Id == "AV_219t").ToArray();
        Check(rams.Length == 2, "Battlecry adds two Battle Rams to hand");
        Check(rams.All(h => h.Card.Type == CardType.MINION && h.Card.ATK == 1 && h.Card.Health == 1
            && h.Card[GameTag.RUSH] == 1), "each Battle Ram is a 1/1 with Rush");
        var ram = (Minion)rams[0];
        Core2026Proof.PlayEntity(g, p, ram);
        Check(ram.Zone == p.BoardZone && ram.AttackDamage == 1 && ram.Health == 1 && ram.IsRush,
            "a Battle Ram can be played as a 1/1 Rush minion");
    }

    private static void WardenOfChains()
    {
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        ToHand(p, "EX1_310"); // Doomguard, 5-Cost Demon
        var warden = (Minion)Play(g, p, "AV_262");
        Check(warden.AttackDamage == 3 && warden.Health == 8, "holding a 5+ Cost Demon gives +1/+2 (2/6 -> 3/8)");
        Check(warden.HasTaunt, "Warden of Chains has printed Taunt");

        var g2 = NewGame(CardClass.DEMONHUNTER);
        var p2 = g2.Player1;
        ToHand(p2, "CS2_065"); // Voidwalker, 1-Cost Demon
        var warden2 = (Minion)Play(g2, p2, "AV_262");
        Check(warden2.AttackDamage == 2 && warden2.Health == 6, "a cheap Demon does not trigger the buff");
    }

    private static void ClawfuryAdept()
    {
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        var adept = (Minion)Play(g, p, "AV_294");
        Check(p.Hero.AttackDamage == 1, "friendly hero gains +1 Attack this turn");
        Check(ally.AttackDamage == 5, "other friendly minion gains +1 Attack this turn");
        Check(adept.AttackDamage == 2, "Clawfury Adept itself is excluded");
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0 && ally.AttackDamage == 4 && adept.AttackDamage == 2,
            "the +1 Attack expires at end of turn");
    }

    private static void Scrapsmith()
    {
        var g = NewGame();
        var p = g.Player1;
        var smith = (Minion)Play(g, p, "AV_323");
        Check(smith.HasTaunt && smith.AttackDamage == 2 && smith.Health == 4, "Scrapsmith is a 2/4 with Taunt");
        var grunts = p.HandZone.Where(h => h.Card.Id == "AV_323t").ToArray();
        Check(grunts.Length == 2, "Battlecry adds two Scrappy Grunts to hand");
        Check(grunts.All(h => h.Card.Type == CardType.MINION && h.Card.Cost == 3 && h.Card.ATK == 2
            && h.Card.Health == 4 && h.Card[GameTag.TAUNT] == 1), "each Grunt is a 3-Cost 2/4 with Taunt");
        var grunt = (Minion)grunts[0];
        Core2026Proof.PlayEntity(g, p, grunt);
        Check(grunt.Zone == p.BoardZone && grunt.HasTaunt && grunt.AttackDamage == 2 && grunt.Health == 4,
            "a Scrappy Grunt can be played as a 2/4 Taunt");
    }

    private static void SneakingUp()
    {
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Play(g, p, "EX1_610"); // Explosive Trap, Hunter Secret
        Check(p.SecretZone.Count == 1, "fixture: a Hunter Secret is active");
        var sneak = (Minion)Play(g, p, "AV_335");
        Check(sneak.AttackDamage == 5 && sneak.Health == 4, "controlling a Secret gives +1/+1 (4/3 -> 5/4)");
        Check(sneak.HasStealth, "controlling a Secret grants Stealth");

        var g2 = NewGame(CardClass.HUNTER);
        var p2 = g2.Player1;
        var plain = (Minion)Play(g2, p2, "AV_335");
        Check(plain.AttackDamage == 4 && plain.Health == 3 && !plain.HasStealth,
            "without a Secret it stays a plain 4/3 without Stealth");
    }

    private static void CheatySnobold()
    {
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var snobold = Core2026Proof.Summon(p, "AV_251");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Play(g, p, "AV_266", enemy); // Windchill Freezes the enemy
        Check(enemy.IsFrozen && enemy.Damage == 3 && enemy.Health == 2,
            "after an enemy is Frozen, Cheaty Snobold deals 3 damage to it");
        Check(ally.Damage == 0 && snobold.Damage == 0, "friendly minions are unaffected");
        Play(g, p, "AV_266", ally);
        Check(ally.IsFrozen && ally.Damage == 0,
            "Freezing a friendly minion does not trigger the enemy-only effect");
        Check(snobold.Damage == 0, "Snobold stays unharmed");
    }

    private static void LuminousGeode()
    {
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var geode = (Minion)Play(g, p, "AV_326");
        var ally = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Ping(g, geode, ally, 2);
        Check(ally.Damage == 2 && ally.AttackDamage == 4, "fixture: friendly minion is damaged");
        ally.TakeHeal(geode, 2);
        Check(ally.Damage == 0 && ally.AttackDamage == 6, "after a friendly minion is healed, it gets +2 Attack");
        Check(geode.AttackDamage == 1 && enemy.AttackDamage == 4, "Geode itself and enemies are unchanged");
        ally.TakeHeal(geode, 2);
        Check(ally.AttackDamage == 6, "healing an undamaged minion does not trigger again");
    }

    // ------------------------------------------------------------------ spells

    private static void VitalitySurge()
    {
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        ClearHand(p);
        SetDeck(p, "CS2_029", "CS2_200", "CS2_024"); // Fireball, Boulderfist Ogre (6), Frostbolt
        p.Hero.Damage = 10;
        Play(g, p, "AV_213");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_200",
            "draws a minion (Boulderfist Ogre)");
        Check(p.Hero.Damage == 4, "restores Health to hero equal to its Cost (6)");

        var g2 = NewGame(CardClass.PALADIN);
        var p2 = g2.Player1;
        ClearHand(p2);
        SetDeck(p2, "CS2_029", "CS2_024"); // spells only
        p2.Hero.Damage = 10;
        Play(g2, p2, "AV_213");
        Check(p2.HandZone.Count == 0 && p2.DeckZone.Count == 2 && p2.Hero.Damage == 10,
            "no minion in deck: no draw and no healing");
    }

    private static void FelfireInTheHole()
    {
        // Fel spell in deck (another AV_281 is a Fel spell).
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        SetDeck(p, "AV_281", "CS2_182");
        var e1 = Core2026Proof.Summon(op, "CS2_182");
        var e2 = Core2026Proof.Summon(op, "CS2_182");
        p.Hero.Damage = 1;
        Play(g, p, "AV_281");
        Check(p.HandZone.Any(h => h.Card.Id == "AV_281"), "draws a spell (Fel AV_281)");
        Check(op.Hero.Damage == 3 && e1.Damage == 3 && e2.Damage == 3,
            "drawing a Fel spell deals 3 damage to all enemies");
        Check(p.Hero.Damage == 1, "own hero is not damaged");

        // Non-Fel spell in deck.
        var g2 = NewGame(CardClass.WARLOCK);
        var p2 = g2.Player1;
        var op2 = p2.Opponent;
        ClearHand(p2);
        SetDeck(p2, "CS2_029", "CS2_182"); // Fireball
        var f1 = Core2026Proof.Summon(op2, "CS2_182");
        Play(g2, p2, "AV_281");
        Check(p2.HandZone.Any(h => h.Card.Id == "CS2_029"), "draws the non-Fel spell");
        Check(op2.Hero.Damage == 2 && f1.Damage == 2, "non-Fel spell: only 2 damage to all enemies");

        // Empty deck.
        var g3 = NewGame(CardClass.WARLOCK);
        var p3 = g3.Player1;
        ClearHand(p3);
        SetDeck(p3);
        Play(g3, p3, "AV_281");
        Check(p3.Opponent.Hero.Damage == 2, "no spell drawn: still deals 2 damage to all enemies");
    }

    private static void GiftOfTheNaaru()
    {
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        p.Hero.Damage = 2;
        op.Hero.Damage = 5;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Ping(g, p.Hero, ally, 4);
        var enemy = Core2026Proof.Summon(op, "CS2_182");
        Ping(g, op.Hero, enemy, 1);
        int deckBefore = p.DeckZone.Count;
        Play(g, p, "AV_330");
        Check(p.Hero.Damage == 0 && op.Hero.Damage == 2, "all heroes heal 3 (capped at full Health)");
        Check(ally.Damage == 1 && enemy.Damage == 0, "all minions heal 3");
        Check(p.HandZone.Count == 1 && p.DeckZone.Count == deckBefore - 1,
            "an enemy hero is still damaged, so a card is drawn");

        var g2 = NewGame(CardClass.PRIEST);
        var p2 = g2.Player1;
        ClearHand(p2);
        int deckBefore2 = p2.DeckZone.Count;
        Play(g2, p2, "AV_330");
        Check(p2.HandZone.Count == 0 && p2.DeckZone.Count == deckBefore2,
            "when no character is still damaged, no card is drawn");
    }

    private static void ShadowWordDevour()
    {
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        var chosen = Core2026Proof.Summon(p, "CS2_182"); // 4/5
        var weak = Core2026Proof.Summon(p, "CS2_231");    // 1/1
        var sturdy = Core2026Proof.Summon(p, "CS2_125");  // 3/3
        var enemyWeak = Core2026Proof.Summon(op, "CS2_231"); // 1/1
        var enemySturdy = Core2026Proof.Summon(op, "CS2_125"); // 3/3
        Play(g, p, "AV_324", chosen);
        Check(weak.Zone == p.GraveyardZone && enemyWeak.Zone == op.GraveyardZone,
            "1-Health minions lose their last Health and die");
        Check(chosen.AttackDamage == 4 && chosen.BaseHealth == 9 && chosen.Health == 9,
            "chosen minion steals 1 Health from each of the 4 other minions (+4 Health, 4/5 -> 4/9)");
        Check(sturdy.BaseHealth == 2 && sturdy.Health == 2 && sturdy.Damage == 0,
            "friendly 3/3 loses 1 Health as a stat change, not damage");
        Check(enemySturdy.BaseHealth == 2 && enemySturdy.Health == 2 && enemySturdy.Damage == 0,
            "enemy 3/3 loses 1 Health as a stat change, not damage");

        var g2 = NewGame(CardClass.PRIEST);
        var p2 = g2.Player1;
        var alone = Core2026Proof.Summon(p2, "CS2_182");
        Play(g2, p2, "AV_324", alone);
        Check(alone.BaseHealth == 5 && alone.Health == 5, "only minion on board: no Health to steal");
    }

    private static void UndyingDisciple()
    {
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var op = p.Opponent;
        var disciple = Core2026Proof.Summon(p, "AV_325");
        var weak = Core2026Proof.Summon(op, "CS2_125"); // 3/3
        var sturdy = Core2026Proof.Summon(op, "CS2_182"); // 4/5
        Core2026Proof.Kill(g, disciple);
        Check(weak.Zone == op.GraveyardZone, "3 Attack damage kills the 3/3 enemy minion");
        Check(sturdy.Zone == op.BoardZone && sturdy.Damage == 3 && sturdy.Health == 2,
            "4/5 enemy minion takes 3 damage");
        Check(op.Hero.Damage == 0 && p.Hero.Damage == 0, "heroes are not damaged");

        // Current Attack applies: a +2/+2 buff makes it deal 5.
        var g2 = NewGame(CardClass.PRIEST);
        var p2 = g2.Player1;
        var buffed = Core2026Proof.Summon(p2, "AV_325");
        Generic.AddEnchantmentBlock(g2, Cards.FromId("AV_125e"), buffed, buffed);
        Check(buffed.AttackDamage == 5, "fixture: Disciple buffed to 5 Attack");
        var victim = Core2026Proof.Summon(p2.Opponent, "CS2_182");
        Core2026Proof.Kill(g2, buffed);
        Check(victim.Zone == p2.Opponent.GraveyardZone, "Deathrattle uses current Attack (5): the 4/5 dies");
    }

    private static void SpiritGuide()
    {
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        ClearHand(p);
        SetDeck(p, "CS2_029", "AV_330", "CS2_182", "AV_324"); // Fire spell, Holy spell, minion, Shadow spell
        var guide = (Minion)Play(g, p, "AV_328");
        Check(guide.HasTaunt && guide.AttackDamage == 5 && guide.Health == 5, "Spirit Guide is a 5/5 with Taunt");
        Core2026Proof.Kill(g, guide);
        var drawn = p.HandZone.Select(h => h.Card.Id).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Check(drawn.Length == 2 && drawn[0] == "AV_324" && drawn[1] == "AV_330",
            "Deathrattle draws exactly the Holy spell (AV_330) and the Shadow spell (AV_324)");
        Check(p.DeckZone.Count == 2 && p.DeckZone.GetAll().Any(c => c.Card.Id == "CS2_029")
            && p.DeckZone.GetAll().Any(c => c.Card.Id == "CS2_182"), "other cards remain in the deck");
    }

    private static void StormpikeBattleRam()
    {
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var ram = Core2026Proof.Summon(p, "AV_334");
        Check(ram.IsRush, "printed Rush");
        var beastA = (Minion)ToHand(p, "CS2_125"); // Ironfur Grizzly, 3-Cost Beast
        var beastB = (Minion)ToHand(p, "CS2_125");
        var nonBeast = (Minion)ToHand(p, "CS2_182"); // 4-Cost non-Beast
        Core2026Proof.Kill(g, ram);
        Check(beastA.Cost == 1 && beastB.Cost == 1 && nonBeast.Cost == 4,
            "Deathrattle: next Beasts cost (2) less (3 -> 1), non-Beasts unchanged");
        Core2026Proof.PlayEntity(g, p, nonBeast);
        Check(beastA.Cost == 1, "playing a non-Beast does not consume the Beast discount");
        Core2026Proof.PlayEntity(g, p, beastA);
        Check(beastA.Zone == p.BoardZone, "discounted Beast is played");
        Check(beastB.Cost == 3 && beastB.Zone == p.HandZone,
            "the one-use discount is consumed by the first Beast; the next Beast pays full Cost");
    }

    private static void IrondeepTrogg()
    {
        var g = NewGame(CardClass.MAGE, CardClass.MAGE);
        var p = g.Player1;
        var op = p.Opponent;
        var trogg = (Minion)Play(g, p, "AV_137");
        Check(p.BoardZone.Count == 1, "one Irondeep Trogg on board");
        // Own spell does not trigger it.
        Play(g, p, "CS2_029", op.Hero);
        Check(p.BoardZone.Count == 1, "own spell does not summon another Irondeep Trogg");
        Core2026Proof.End(g);
        ToHand(op, "CS2_029");
        Play(g, op, "CS2_029", p.Hero); // opponent casts a spell
        var troggs = p.BoardZone.Where(m => m.Card.Id == "AV_137").ToArray();
        Check(troggs.Length == 2, "after the opponent casts a spell, another Irondeep Trogg is summoned");
        Check(p.Hero.Damage == 6 && trogg.Damage == 0, "the enemy Fireball hit the hero, not the new Trogg");
    }

    private static void TemplarCaptain()
    {
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var captain = (Minion)Play(g, p, "AV_339");
        Check(captain.IsRush && captain.AttackDamage == 8 && captain.Health == 8, "Templar Captain is an 8/8 with Rush");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Attack(g, captain, enemy);
        Check(enemy.Zone == p.Opponent.GraveyardZone, "Templar Captain kills the attacked minion");
        var defender = p.BoardZone.SingleOrDefault(m => m.Card.Id == "AV_342t");
        Check(defender != null && defender.AttackDamage == 5 && defender.Health == 5 && defender.HasTaunt,
            "attacking a minion summons a 5/5 Stormpike Defender with Taunt");

        // Attacking the enemy hero does not summon.
        var g2 = NewGame(CardClass.PALADIN);
        var p2 = g2.Player1;
        var captain2 = (Minion)Play(g2, p2, "AV_339");
        Core2026Proof.End(g2);
        Core2026Proof.End(g2);
        Core2026Proof.Attack(g2, captain2, p2.Opponent.Hero);
        Check(p2.Opponent.Hero.Damage == 8, "fixture: Captain attacked the enemy hero");
        Check(!p2.BoardZone.Any(m => m.Card.Id == "AV_342t"),
            "attacking the enemy hero does not summon a Defender");
    }

    private static void CavalryHorn()
    {
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Play(g, p, "AV_341");
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "AV_341" && weapon.AttackDamage == 3 && weapon.Durability == 2,
            "Cavalry Horn equips as a 3/2 weapon");
        var grizzly = (Minion)ToHand(p, "CS2_125"); // 3-Cost
        var yeti = (Minion)ToHand(p, "CS2_182"); // 4-Cost
        var fireball = ToHand(p, "CS2_029");
        weapon.ToBeDestroyed = true;
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_125") is Minion summoned
            && summoned.AttackDamage == 3 && summoned.Health == 3,
            "Deathrattle summons the lowest-Cost minion in hand (3-Cost Grizzly)");
        Check(p.HandZone.Any(h => h.Card.Id == "CS2_182") && p.HandZone.Any(h => h.Card.Id == "CS2_029")
            && !p.HandZone.Any(h => h.Card.Id == "CS2_125"), "higher-Cost minion and spell stay in hand");

        var g2 = NewGame(CardClass.PALADIN);
        var p2 = g2.Player1;
        Play(g2, p2, "AV_341");
        ToHand(p2, "CS2_029");
        p2.Hero.Weapon.ToBeDestroyed = true;
        g2.DeathProcessingAndAuraUpdate();
        Check(p2.BoardZone.Count == 0, "no minion in hand: Deathrattle summons nothing");
    }

    private static void ProtectTheInnocent()
    {
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        ClearHand(p);
        Play(g, p, "AV_342");
        Check(p.BoardZone.Count == 1 && p.BoardZone.Single().Card.Id == "AV_342t"
            && p.BoardZone.Single().AttackDamage == 5 && p.BoardZone.Single().Health == 5
            && p.BoardZone.Single().HasTaunt, "summons a 5/5 Defender with Taunt");

        var g2 = NewGame(CardClass.PALADIN);
        var p2 = g2.Player1;
        ClearHand(p2);
        p2.Hero.Damage = 5;
        var healSource = ToHand(p2, "CS2_089");
        p2.Hero.TakeHeal(healSource, 3);
        Check(p2.Hero.Damage == 2 && p2.AmountHeroHealedThisTurn == 3, "fixture: hero healed 3 this turn");
        Play(g2, p2, "AV_342");
        Check(p2.BoardZone.Count == 2 && p2.BoardZone.All(m => m.Card.Id == "AV_342t"),
            "hero was healed this turn: summons a second Defender");
    }

    private static void SnowballFight()
    {
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var a = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var b = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var c = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Play(g, p, "AV_250", b);
        Check(a.Damage == 1 && b.Damage == 1 && c.Damage == 1, "1 damage is dealt to all three surviving minions");
        Check(a.IsFrozen && b.IsFrozen && c.IsFrozen, "each minion hit by the chain is Frozen");
        Check(p.Opponent.Hero.Damage == 0 && p.BoardZone.Count == 0, "enemy hero and friendly board untouched");

        var g2 = NewGame(CardClass.SHAMAN);
        var p2 = g2.Player1;
        var fragile = Core2026Proof.Summon(p2.Opponent, "CS2_231"); // 1/1
        var survivorA = Core2026Proof.Summon(p2.Opponent, "CS2_182");
        var survivorB = Core2026Proof.Summon(p2.Opponent, "CS2_182");
        Play(g2, p2, "AV_250", fragile);
        Check(fragile.Zone == p2.Opponent.GraveyardZone, "a minion killed by the 1 damage does not survive");
        Check(survivorA.Damage == 0 && survivorB.Damage == 0 && !survivorA.IsFrozen && !survivorB.IsFrozen,
            "the chain stops when the hit minion dies");
    }

    private static void SnowedIn()
    {
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        var target = Core2026Proof.Summon(op, "CS2_182");
        Ping(g, p.Hero, target, 2);
        var otherEnemy = Core2026Proof.Summon(op, "CS2_125");
        var ally = Core2026Proof.Summon(p, "CS2_125");
        var card = ToHand(p, "AV_322");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id
            && t.Target?.Id == otherEnemy.Id), "an undamaged minion is not a legal target");
        Core2026Proof.PlayEntity(g, p, card, target);
        Check(target.Zone == op.GraveyardZone, "the damaged target is destroyed");
        Check(otherEnemy.IsFrozen && ally.IsFrozen, "all other minions (both sides) are Frozen");
        Check(!p.Hero.IsFrozen && !op.Hero.IsFrozen, "heroes are not Frozen");
        Check(otherEnemy.Damage == 0 && ally.Damage == 0, "Freeze deals no damage");
    }

    private static void MassPolymorph()
    {
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        var grizzly = Core2026Proof.Summon(p, "CS2_125");
        var imp = Core2026Proof.Summon(p, "AV_309"); // Deathrattle: Summon a 4/1 Imp (AV_309t)
        var enemy = Core2026Proof.Summon(op, "CS2_182");
        Play(g, p, "AV_218");
        Check(p.BoardZone.Count == 2 && op.BoardZone.Count == 1, "minion count is unchanged");
        var all = p.BoardZone.Concat(op.BoardZone).ToArray();
        Check(all.All(m => m.Card.Id == "AV_218t" && m.AttackDamage == 1 && m.Health == 1),
            "every minion becomes a 1/1 Sheep");
        Check(!p.BoardZone.Any(m => m.Card.Id == "AV_309t"),
            "transformed Piggyback Imp does not trigger its Deathrattle");
        Check(!all.Any(m => m.Card.Id == "CS2_125" || m.Card.Id == "AV_309" || m.Card.Id == "CS2_182"),
            "no original minion card remains on the board");
    }

    private static void BuildASnowman()
    {
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        ClearHand(p);
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Play(g, p, "AV_282");
        var snowman = p.BoardZone.SingleOrDefault(m => m.Card.Id == "AV_282t");
        Check(snowman != null && snowman.AttackDamage == 3 && snowman.Health == 3 && snowman.Freeze,
            "summons a 3/3 Snowman whose damage Freezes");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "AV_282t2" && p.HandZone.Single().Cost == 6,
            "adds Build a Snowbrute (6-Cost) to hand");
        var bruteSpell = p.HandZone.Single();
        Core2026Proof.PlayEntity(g, p, bruteSpell);
        var brute = p.BoardZone.SingleOrDefault(m => m.Card.Id == "AV_282t3");
        Check(brute != null && brute.AttackDamage == 6 && brute.Health == 6 && brute.Freeze,
            "Build a Snowbrute summons a 6/6 Snowbrute that Freezes");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "AV_282t4" && p.HandZone.Single().Cost == 9,
            "adds Build a Snowgre (9-Cost) to hand");
        Core2026Proof.PlayEntity(g, p, p.HandZone.Single());
        var snowgre = p.BoardZone.SingleOrDefault(m => m.Card.Id == "AV_282t5");
        Check(snowgre != null && snowgre.AttackDamage == 9 && snowgre.Health == 9 && snowgre.Freeze,
            "Build a Snowgre summons a 9/9 Snowgre that Freezes");
        Check(p.HandZone.Count == 0, "the chain ends after Build a Snowgre");
        // The 6/6 Snowbrute attacks a 4/5 Yeti: the Yeti survives and is Frozen.
        Core2026Proof.Attack(g, brute, enemy);
        Check(enemy.IsFrozen && enemy.Damage == 6, "Snowbrute freezes the character it damages");
        Check(brute.Zone == p.BoardZone && brute.Damage == 4, "Snowbrute survives the combat");
    }

    private static void HeartOfTheWild()
    {
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        ClearHand(p);
        var bear = Core2026Proof.Summon(p, "CS2_125"); // 3/3 Beast
        var otherBear = Core2026Proof.Summon(p, "CS2_125");
        var nonBeast = Core2026Proof.Summon(p, "CS2_182");
        var enemyBear = Core2026Proof.Summon(p.Opponent, "CS2_125");
        Play(g, p, "AV_292", bear);
        Check(bear.AttackDamage == 6 && bear.Health == 6, "target Beast gets +2/+2 then +1/+1 (3/3 -> 6/6)");
        Check(otherBear.AttackDamage == 4 && otherBear.Health == 4, "another friendly Beast gets +1/+1 (3/3 -> 4/4)");
        Check(nonBeast.AttackDamage == 4 && nonBeast.Health == 5, "non-Beast target is not a Beast, stays 4/5");
        Check(enemyBear.AttackDamage == 3 && enemyBear.Health == 3, "enemy Beast is not buffed");
    }

    // ------------------------------------------------------------------ timed objectives

    private static void DunBaldarBunker()
    {
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        ClearHand(p);
        SetDeck(p, "EX1_610", "EX1_287", "EX1_610", "CS2_182");
        var bunker = Play(g, p, "AV_147");
        Check(bunker.Zone == p.SecretZone && ObjectiveRules.IsActive(bunker),
            "objective is installed and active in the Secret zone");
        Core2026Proof.End(g); // end of own turn 1
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card[GameTag.SECRET] == 1 && p.HandZone.Single().Cost == 1,
            "end of own turn draws a Secret and sets its Cost to (1)");
        Check(p.DeckZone.Count == 3 && bunker.Zone == p.SecretZone, "one card drawn, objective still active");
        Core2026Proof.End(g); // opponent's turn end -> own turn 2 start draws normally
        Check(p.DeckZone.Count == 2 && p.HandZone.Count == 2,
            "no objective trigger on the opponent's turn; only the normal turn draw happens");
        Check(p.HandZone.Count(h => h.Cost == 1) == 1, "only the objective-drawn Secret has its Cost set to (1)");
        Core2026Proof.End(g); // own turn 2 end
        Check(p.HandZone.Count(h => h.Cost == 1) == 2 && p.DeckZone.Count == 1,
            "second own turn end draws another Secret set to (1)");
        Core2026Proof.End(g); // opponent turn end -> own turn 3 start draws Yeti
        Check(p.HandZone.Count == 4 && p.HandZone.Any(h => h.Card.Id == "CS2_182"), "fixture: turn 3 normal draw");
        Core2026Proof.End(g); // own turn 3 end -> ticks to 3, expires
        Check(bunker.Zone == p.GraveyardZone && p.HandZone.Count == 4, "objective expires after its third own turn end");
        Core2026Proof.End(g); // opponent end
        Core2026Proof.End(g); // own turn 4 end: no fourth draw
        Check(p.HandZone.Count == 4, "no trigger after the objective expired");
    }

    private static void WildpawCavern()
    {
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        ClearHand(p);
        var cavern = Play(g, p, "AV_268");
        Check(cavern.Zone == p.SecretZone, "Wildpaw Cavern is installed as an objective");
        Core2026Proof.End(g); // own end 1
        var token = p.BoardZone.SingleOrDefault(m => m.Card.Id == "AV_257t");
        Check(token != null && token.AttackDamage == 3 && token.Health == 4 && token.Freeze,
            "end of turn summons a 3/4 Frozen Stagguard that Freezes");
        Check(cavern.Zone == p.SecretZone, "objective stays active after the first tick");
        Core2026Proof.End(g); // opponent end
        Check(p.BoardZone.Count == 1, "no summon on the opponent's turn end");
        Core2026Proof.End(g); // own end 2
        Check(p.BoardZone.Count(m => m.Card.Id == "AV_257t") == 2, "second own turn end summons a second Stagguard");
        Core2026Proof.End(g); // opponent end
        Core2026Proof.End(g); // own end 3 -> third summon and expiry
        Check(p.BoardZone.Count(m => m.Card.Id == "AV_257t") == 3, "third own turn end summons the third Stagguard");
        Check(cavern.Zone == p.GraveyardZone, "objective expires after three turns");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(p.BoardZone.Count(m => m.Card.Id == "AV_257t") == 3, "no summons after expiry");
    }

    private static void FrostwolfKennels()
    {
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        ClearHand(p);
        var kennels = Play(g, p, "AV_360");
        Check(kennels.Zone == p.SecretZone, "Frostwolf Kennels is installed as an objective");
        Core2026Proof.End(g); // own end 1
        var cub = p.BoardZone.SingleOrDefault(m => m.Card.Id == "AV_211t");
        Check(cub != null && cub.AttackDamage == 2 && cub.Health == 2 && cub.HasStealth,
            "end of turn summons a 2/2 Wolf with Stealth");
        Core2026Proof.End(g); // opponent end
        Check(p.BoardZone.Count == 1, "no summon on opponent's turn end");
        Core2026Proof.End(g); // own end 2
        Check(p.BoardZone.Count(m => m.Card.Id == "AV_211t") == 2, "second own turn end summons another Wolf");
        Core2026Proof.End(g);
        Core2026Proof.End(g); // own end 3 -> third and expiry
        Check(p.BoardZone.Count(m => m.Card.Id == "AV_211t") == 3, "third own turn end summons the third Wolf");
        Check(kennels.Zone == p.GraveyardZone, "objective expires after three turns");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(p.BoardZone.Count(m => m.Card.Id == "AV_211t") == 3, "no summons after expiry");
    }

    private static void DesecratedGraveyard()
    {
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        var wisp = Core2026Proof.Summon(p, "CS2_231");    // 1/1 lowest Attack
        var yeti = Core2026Proof.Summon(p, "CS2_182");    // 4/5
        var enemy = Core2026Proof.Summon(op, "CS2_182");
        var graveyard = Play(g, p, "AV_657");
        Check(graveyard.Zone == p.SecretZone, "Desecrated Graveyard is installed as an objective");
        Core2026Proof.End(g); // own end 1
        Check(wisp.Zone == p.GraveyardZone, "lowest-Attack friendly minion is destroyed");
        Check(yeti.Zone == p.BoardZone && yeti.Damage == 0 && yeti.Health == 5, "higher-Attack friendly minion untouched");
        Check(enemy.Zone == op.BoardZone && enemy.Damage == 0, "enemy minion untouched");
        var shade = p.BoardZone.SingleOrDefault(m => m.Card.Id == "AV_657t");
        Check(shade != null && shade.AttackDamage == 4 && shade.Health == 4, "summons a 4/4 Desecrated Shade");
        Check(graveyard.Zone == p.SecretZone, "objective still active after the first tick");
        Core2026Proof.End(g); // opponent end
        Core2026Proof.End(g); // own end 2
        Core2026Proof.End(g);
        Core2026Proof.End(g); // own end 3 -> expires
        Check(graveyard.Zone == p.GraveyardZone, "objective expires after three own turn ends");

        var g2 = NewGame(CardClass.WARLOCK);
        var p2 = g2.Player1;
        ClearHand(p2);
        var empty = Play(g2, p2, "AV_657");
        Core2026Proof.End(g2); // own end 1 with no friendly minion
        Check(p2.BoardZone.Count == 0, "no friendly minion: nothing is destroyed or summoned");
        Core2026Proof.End(g2);
        Core2026Proof.End(g2);
        Core2026Proof.End(g2);
        Core2026Proof.End(g2); // own end 3
        Check(empty.Zone == p2.GraveyardZone, "objective still expires on schedule with no targets");
    }

    private static void IcebloodGarrison()
    {
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        var ally = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(op, "CS2_182");
        var garrison = Play(g, p, "AV_660");
        Core2026Proof.End(g); // own end 1
        Check(ally.Damage == 1 && enemy.Damage == 1, "deals 1 damage to all minions (both sides)");
        Check(p.Hero.Damage == 0 && op.Hero.Damage == 0, "heroes are not damaged");
        Core2026Proof.End(g); // opponent end
        Check(ally.Damage == 1 && enemy.Damage == 1, "does not tick on the opponent's turn end");
        Core2026Proof.End(g); // own end 2
        Check(ally.Damage == 2 && enemy.Damage == 2, "second own turn end deals 1 again");
        Core2026Proof.End(g);
        Core2026Proof.End(g); // own end 3
        Check(ally.Damage == 3 && enemy.Damage == 3, "third own turn end deals 1 again");
        Check(garrison.Zone == p.GraveyardZone, "objective expires after three turns");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(ally.Damage == 3 && enemy.Damage == 3, "no damage after expiry");
    }

    private static void StormpikeAidStation()
    {
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        var ally = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(op, "CS2_182");
        var station = Play(g, p, "AV_664");
        Core2026Proof.End(g); // own end 1
        Check(ally.BaseHealth == 7 && ally.Health == 7, "friendly minion gets +2 Health (4/5 -> 4/7)");
        Check(enemy.BaseHealth == 5 && enemy.Health == 5, "enemy minion is not buffed");
        Core2026Proof.End(g); // opponent end
        Check(ally.BaseHealth == 7, "does not tick on the opponent's turn end");
        Core2026Proof.End(g); // own end 2
        Check(ally.BaseHealth == 9 && ally.Health == 9, "second +2 Health (4/9)");
        Core2026Proof.End(g);
        Core2026Proof.End(g); // own end 3
        Check(ally.BaseHealth == 11 && ally.Health == 11, "third +2 Health (4/11)");
        Check(station.Zone == p.GraveyardZone, "objective expires after three turns");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(ally.BaseHealth == 11, "no buffs after expiry");
    }

    // ------------------------------------------------------------------ Onyxia's Lair spells and minions

    private static void DeepBreath()
    {
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        ClearHand(p);
        var left = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var center = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var right = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var far = Core2026Proof.Summon(p.Opponent, "CS2_182");
        ToHand(p, "CS2_029");
        ToHand(p, "CS2_024");
        ToHand(p, "CS2_182");
        Play(g, p, "ONY_006", center);
        Check(left.Damage == 4 && center.Damage == 4 && right.Damage == 4,
            "2 base + one per other spell in hand (2 spells) = 4 damage to target and both neighbours");
        Check(far.Damage == 0, "non-adjacent minion is untouched");
        Check(p.Opponent.Hero.Damage == 0, "enemy hero is untouched");

        var g2 = NewGame(CardClass.MAGE);
        var p2 = g2.Player1;
        ClearHand(p2);
        var onlyLeft = Core2026Proof.Summon(p2.Opponent, "CS2_182");
        var onlyRight = Core2026Proof.Summon(p2.Opponent, "CS2_182");
        Play(g2, p2, "ONY_006", onlyLeft);
        Check(onlyLeft.Damage == 2 && onlyRight.Damage == 2,
            "no other spells in hand: 2 damage to the left-most target and its only neighbour");
    }

    private static void Haleh()
    {
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        var haleh = (Minion)Play(g, p, "ONY_007");
        var a = Core2026Proof.Summon(op, "CS2_182");
        var b = Core2026Proof.Summon(op, "CS2_182");
        Play(g, p, "CS2_024", op.Hero); // Frostbolt: 3 damage to enemy hero
        int total = op.Hero.Damage + a.Damage + b.Damage;
        Check(total == 7, "after a spell, 4 damage is split among enemies (3 from Frostbolt + 4 from Haleh = 7)");
        Check(a.Zone == op.BoardZone && b.Zone == op.BoardZone, "enemy minions survive the split");
        Check(p.Hero.Damage == 0 && haleh.Damage == 0, "own hero and Haleh are unharmed");

        // Opponent's spell does not trigger Haleh.
        var g2 = NewGame(CardClass.MAGE);
        var p2 = g2.Player1;
        var haleh2 = (Minion)Play(g2, p2, "ONY_007");
        Core2026Proof.End(g2);
        ToHand(p2.Opponent, "CS2_024");
        Play(g2, p2.Opponent, "CS2_024", p2.Hero);
        Check(p2.Hero.Damage == 3 && haleh2.Damage == 0,
            "enemy spell only deals its own damage; Haleh triggers only for its controller's spells");
    }

    private static void DontStandInTheFire()
    {
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var op = p.Opponent;
        ClearHand(p);
        var a = Core2026Proof.Summon(op, "CS2_182"); // 4/5
        var b = Core2026Proof.Summon(op, "CS2_182"); // 4/5
        Play(g, p, "ONY_011");
        Check(op.BoardZone.Count == 0 && a.Zone == op.GraveyardZone && b.Zone == op.GraveyardZone,
            "10 damage split among enemy minions kills both 4/5 Yetis (10 total Health)");
        Check(op.Hero.Damage == 0 && p.Hero.Damage == 0, "heroes are not hit");
        Check(p.OverloadOwed == 1, "printed Overload (1) is owed");
    }

    private static void BracingCold()
    {
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        ClearHand(p);
        p.Hero.Damage = 7;
        var fireball = ToHand(p, "CS2_029");
        var frostbolt = ToHand(p, "CS2_024");
        var yeti = ToHand(p, "CS2_182");
        Play(g, p, "ONY_013");
        Check(p.Hero.Damage == 2, "restores 5 Health to the hero");
        int fireballCost = fireball.Cost;
        int frostboltCost = frostbolt.Cost;
        Check((fireballCost == 2 && frostboltCost == 2) || (fireballCost == 4 && frostboltCost == 0),
            "exactly one random spell in hand gets -2 Cost (Fireball " + fireballCost + ", Frostbolt " + frostboltCost + ")");
        Check(yeti.Cost == 4, "minion in hand is unaffected");
        Check(p.HandZone.Count == 3, "no cards are drawn or discarded");
    }

    private static void HitItVeryHard()
    {
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Check(p.Hero.AttackDamage == 0 && !p.Hero.CantAttackHeroes, "fixture: hero has 0 Attack");
        Play(g, p, "ONY_023");
        Check(p.Hero.AttackDamage == 10, "hero gains +10 Attack");
        Check(p.Hero.CantAttackHeroes, "hero cannot attack heroes this turn");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var attacks = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK).ToArray();
        Check(attacks.Any(t => t.Target?.Id == enemy.Id), "hero can still attack an enemy minion");
        Check(!attacks.Any(t => t.Target is Hero), "hero cannot attack the enemy hero this turn");
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0 && !p.Hero.CantAttackHeroes,
            "both +10 Attack and the hero-attack restriction expire at end of turn");
    }

    private static void ShoulderCheck()
    {
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182"); // 4/5
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Play(g, p, "ONY_025", ally);
        Check(ally.AttackDamage == 6 && ally.Health == 6, "+2/+1 turns the 4/5 into a 6/6");
        Check(ally.IsRush, "target gains Rush");
        Core2026Proof.Attack(g, ally, enemy);
        Check(enemy.Zone == p.Opponent.GraveyardZone, "Rush lets the buffed minion attack a minion immediately");
        Check(ally.Zone == p.BoardZone && ally.Health == 2, "attacker survives the retaliation with 2 Health");
    }

    private static void OnyxianDrake()
    {
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        ClearHand(p);
        var target = Core2026Proof.Summon(p.Opponent, "CS2_182");
        p.Hero.Armor = 4;
        var drake = (Minion)Play(g, p, "ONY_024", target);
        Check(drake.AttackDamage == 4 && drake.Health == 5 && drake.HasTaunt, "Onyxian Drake is a 4/5 with Taunt");
        Check(target.Damage == 4 && target.Health == 1, "Battlecry deals damage equal to Armor (4) to the enemy minion");
        Check(p.Opponent.Hero.Damage == 0 && p.Hero.Armor == 4, "enemy hero untouched and Armor is not spent");

        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        ClearHand(p2);
        var target2 = Core2026Proof.Summon(p2.Opponent, "CS2_182");
        Play(g2, p2, "ONY_024", target2);
        Check(target2.Damage == 0 && target2.Health == 5, "0 Armor deals 0 damage");

        // With no enemy minion, the Battlecry can be played without a target.
        var g3 = NewGame(CardClass.WARRIOR);
        var p3 = g3.Player1;
        ClearHand(p3);
        p3.Hero.Armor = 3;
        var drake3 = (Minion)Play(g3, p3, "ONY_024");
        Check(drake3.Zone == p3.BoardZone && p3.Hero.Armor == 3, "no enemy minion: played untargeted with no effect");
    }
}
