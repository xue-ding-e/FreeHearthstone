using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using HsSim;

/// <summary>
/// Runtime proofs for WildWestBatch2 (Showdown in the Badlands second batch): the remaining non-Excavate
/// collectible gaps in this base, with their tokens and enchantment. Every test drives the real engine on a
/// deterministic game: Battlecry / Deathrattle / Discover / Finale / Sigil / adaptive cost / mode-switching triggers.
/// </summary>
internal static class WildWestExpansionProof
{
    private const int WildWest = 1892;
    private const string Fireball = "CS2_029";
    private const string Yeti = "CS2_182";
    private const string ArcaneExplosion = "CS2_025";
    private const string FireElemental = "CS2_042";

    // The cards of this batch (DBF ids from the pinned 37.2.0.258741 catalog / facts overlay).
    internal static readonly (string Id, int Dbf)[] Collectibles =
    {
        ("WW_025", 100234), ("WW_026", 100288), ("WW_424", 101873), ("WW_428", 101877), ("WW_809", 100173),
        ("DEEP_029", 102434), ("DEEP_017", 102418), ("DEEP_013", 102252), ("WW_430", 101880), ("WW_402", 100358),
        ("WW_400", 100296)
    };

    internal static readonly (string Id, int Dbf)[] Tokens =
    {
        ("DEEP_013t", 105103), ("DEEP_017e", 102420), ("WW_430e", 101962), ("WW_400t1", 100302), ("WW_400t2", 100304),
        ("WW_400t3", 100305), ("WW_400t4", 100306), ("WW_400t5", 100307), ("WW_400t6", 100308)
    };

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "wildwest-expansion: " + message);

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
        int cost = card.Cost;
        var task = PlayOptions(c, card).FirstOrDefault(t => (t.Target?.Id ?? 0) == (target?.Id ?? 0));
        Check(task != null, "play option exists for " + card.Card.Id + (target == null ? " (untargeted)" : " -> " + target.Card.Id));
        Check(task != null && game.Process(task), "play accepted: " + card.Card.Id);
        int expectedUsed = giveMana ? cost : usedBefore + cost;
        Check(c.UsedMana == expectedUsed, card.Card.Id + " paid its current cost (" + cost + "); used=" + c.UsedMana + " expected=" + expectedUsed);
    }

    private static void EndTurn(Game game, Controller c) =>
        Check(game.Process(EndTurnTask.Any(c)), "end turn accepted: " + c.Name);

    private static void PassRound(Game game, Controller p1)
    {
        EndTurn(game, p1);
        EndTurn(game, p1.Opponent);
    }

    // Replace the deck contents; the last id is the top card drawn by Generic.Draw.
    private static void SetDeck(Controller c, params string[] ids)
    {
        foreach (var card in c.DeckZone.ToArray()) c.DeckZone.Remove(card);
        for (int i = 0; i < ids.Length; i++) c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(ids[i])), i);
    }

    private static void Pick(Game game, Controller c, int index)
    {
        Check(c.Choice != null && index >= 0 && index < c.Choice.Choices.Count, "choice with option " + index + " available");
        Check(game.Process(ChooseTask.Pick(c, c.Choice.Choices[index])), "choice pick accepted");
    }

    // Waiting Sigils live in SecretZone's shared aura/sigil list (OccupiedSecretSlots), not in SecretZone.Count.
    private static Spell SigilFor(Game game, Controller c) =>
        game.IdEntityDic.Values.OfType<Spell>()
            .FirstOrDefault(s => s.Card.Id == "DEEP_013t" && s.Controller == c && SigilRules.IsActive(s));

    internal static void Run()
    {
        RunCase(Registration, "registration, official data, Wild admission and out-of-Standard");
        RunCase(AzeriteGiant, "WW_025 艾泽里特巨人 cost, streak, gap, clone/snapshot and history");
        RunCase(Skarr, "WW_026 灾变飓风斯卡尔 damage, streak, self-exclusion, clone/snapshot and history");
        RunCase(OverflowSurger, "WW_424 溢流熔岩 copies, streak, board cap, clone/snapshot and history");
        RunCase(ErodedSediment, "WW_428 侵蚀沉积岩 condition, Elemental Discover pool, pending clone/snapshot");
        RunCase(SkeletonCow, "WW_809 骷髅牛 Attack threshold, fresh copy, no chain, clone/snapshot");
        RunCase(TroggGemtosser, "DEEP_029 穴居人宝石投掷者 Finale, Mana Crystals, clone/snapshot");
        RunCase(MiningCasualties, "DEEP_017 采矿事故 Recruits, Frail Ghouls, end-of-turn death, board cap, clone/snapshot");
        RunCase(FelFissure, "DEEP_013 邪能陷隙 two waves, Sigil timing, spell damage, clone/snapshot");
        RunCase(TaeThelan, "WW_430 泰瑟兰·血望者 generated-card discount, floor, aura drop, clone/snapshot");
        RunCase(BlindeyeSharpshooter, "WW_402 盲眼神射手 alternating modes, wrong-mode ignore, clone/snapshot");
        RunCase(SnakeEyes, "WW_400 蛇眼 dice, Discover costs, doubles, tokens, pending clone/snapshot");
        Console.WriteLine("PASS wildwest-expansion: " + Collectibles.Length + " WILD_WEST collectibles + " + Tokens.Length +
            " tokens/enchantments registered and verified (" + string.Join(" ", Collectibles.Select(c => c.Id)) + " " +
            string.Join(" ", Tokens.Select(t => t.Id)) + ")");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("wildwest-expansion/" + name + ": " + error.Message, error); }
    }

    // ------------------------------------------------------------------ registration and official data

    private static void Registration()
    {
        void WildOnly(Card card, string id, CardClass owner)
        {
            Check(card.Implemented && card.ExcludeFromLegacyRandomPools && card.Collectible,
                id + " is registered implemented/collectible and out of legacy random pools");
            Check((int)card.Set == WildWest, id + " belongs to WILD_WEST (1892)");
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(id), id + " is a Wild printing and constructed-admitted");
            Check(CardClassRules.IsAllowedInDeck(card, owner), id + " legal in its own class deck");
            Check(!OfflinePoolPolicy.Load().IsStandard(card) && !StandardSets.CollectibleIds.Contains(id)
                && !Cards.StandardSets.Contains(card.Set), id + " stays out of Standard at 37.2");
            Check(EffectModules.ByDbfId.GetValueOrDefault(card.AssetId) == id, id + " registered as an effect module");
        }

        Check(Collectibles.Length == 11 && Tokens.Length == 9, "fixture: 11 collectibles and 9 tokens/enchantments");
        foreach (var (id, dbf) in Collectibles)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.AssetId == dbf && card.Id == id, id + " dbf " + dbf + " identity");
        }

        var ww025 = Cards.FromId("WW_025");
        WildOnly(ww025, "WW_025", CardClass.NEUTRAL);
        Check(ww025.Name == "Azerite Giant" && ww025.Type == CardType.MINION && ww025.Cost == 8 && ww025.ATK == 8 && ww025.Health == 8
            && ww025.Class == CardClass.NEUTRAL && ww025.Rarity == Rarity.EPIC && ww025.IsRace(Race.ELEMENTAL)
            && ww025.Text.Contains("Costs (1) less") && ww025.Text.Contains("Elemental")
            && ww025.Power?.Aura is AdaptiveCostEffect, "WW_025 艾泽里特巨人 official data and adaptive cost aura");

        var ww026 = Cards.FromId("WW_026");
        WildOnly(ww026, "WW_026", CardClass.SHAMAN);
        Check(ww026.Name == "Skarr, the Catastrophe" && ww026.Type == CardType.MINION && ww026.Cost == 7 && ww026.ATK == 7 && ww026.Health == 7
            && ww026.Class == CardClass.SHAMAN && ww026.Rarity == Rarity.LEGENDARY && ww026.IsRace(Race.ELEMENTAL)
            && ww026[GameTag.BATTLECRY] == 1 && ww026[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1
            && ww026.Text.Contains("Battlecry") && ww026.Text.Contains("all enemies") && ww026.Power?.PowerTask is CustomTask,
            "WW_026 灾变飓风斯卡尔 official data and Battlecry script");

        var ww424 = Cards.FromId("WW_424");
        WildOnly(ww424, "WW_424", CardClass.MAGE);
        Check(ww424.Name == "Overflow Surger" && ww424.Type == CardType.MINION && ww424.Cost == 4 && ww424.ATK == 3 && ww424.Health == 2
            && ww424.Class == CardClass.MAGE && ww424.Rarity == Rarity.COMMON && ww424.IsRace(Race.ELEMENTAL)
            && ww424[GameTag.BATTLECRY] == 1 && ww424.Text.Contains("Summon a") && ww424.Text.Contains("copy of this")
            && ww424.Power?.PowerTask is CustomTask, "WW_424 溢流熔岩 official data and Battlecry script");

        var ww428 = Cards.FromId("WW_428");
        WildOnly(ww428, "WW_428", CardClass.NEUTRAL);
        Check(ww428.Name == "Eroded Sediment" && ww428.Type == CardType.MINION && ww428.Cost == 3 && ww428.ATK == 4 && ww428.Health == 3
            && ww428.Class == CardClass.NEUTRAL && ww428.Rarity == Rarity.COMMON && ww428.IsRace(Race.ELEMENTAL)
            && ww428[GameTag.BATTLECRY] == 1 && ww428[GameTag.DISCOVER] == 1
            && ww428.Text.Contains("Elemental last turn") && ww428.Text.Contains("Discover")
            && ww428.Power?.PowerTask is CustomTask, "WW_428 侵蚀沉积岩 official data and Battlecry script");

        var ww809 = Cards.FromId("WW_809");
        WildOnly(ww809, "WW_809", CardClass.HUNTER);
        Check(ww809.Name == "Bovine Skeleton" && ww809.Type == CardType.MINION && ww809.Cost == 3 && ww809.ATK == 3 && ww809.Health == 3
            && ww809.Class == CardClass.HUNTER && ww809.Rarity == Rarity.RARE && ww809.IsRace(Race.BEAST)
            && ww809[GameTag.DEATHRATTLE] == 1 && ww809.Text.Contains("Deathrattle") && ww809.Text.Contains("4")
            && ww809.Power?.DeathrattleTask is CustomTask, "WW_809 骷髅牛 official data and Deathrattle script");

        var deep029 = Cards.FromId("DEEP_029");
        WildOnly(deep029, "DEEP_029", CardClass.DRUID);
        Check(CardClassRules.IsAllowedInDeck(deep029, CardClass.WARLOCK), "DEEP_029 legal in its Warlock half as well");
        Check(deep029.Name == "Trogg Gemtosser" && deep029.Type == CardType.MINION && deep029.Cost == 3 && deep029.ATK == 3 && deep029.Health == 2
            && deep029.Class == CardClass.DRUID && deep029.Rarity == Rarity.COMMON && deep029[(GameTag)2820] == 1
            && deep029.Text.Contains("Finale") && deep029.Text.Contains("random enemy") && deep029.Power?.PowerTask is CustomTask,
            "DEEP_029 穴居人宝石投掷者 official data, Finale tag and Battlecry script");

        var deep013 = Cards.FromId("DEEP_013");
        WildOnly(deep013, "DEEP_013", CardClass.DEMONHUNTER);
        Check(deep013.Name == "Fel Fissure" && deep013.Type == CardType.SPELL && deep013.Cost == 4 && deep013.Class == CardClass.DEMONHUNTER
            && deep013.Rarity == Rarity.RARE && deep013[GameTag.SPELL_SCHOOL] == 7 && deep013.PlayRequirements.Count == 0
            && deep013.Text.Contains("all minions") && deep013.Text.Contains("next turn") && deep013.Power?.PowerTask is CustomTask,
            "DEEP_013 邪能陷隙 official data and spell script");

        var deep017 = Cards.FromId("DEEP_017");
        WildOnly(deep017, "DEEP_017", CardClass.DEATHKNIGHT);
        Check(CardClassRules.IsAllowedInDeck(deep017, CardClass.PALADIN), "DEEP_017 legal in its Paladin half as well");
        Check(deep017.Name == "Mining Casualties" && deep017.Type == CardType.SPELL && deep017.Cost == 2 && deep017.Class == CardClass.DEATHKNIGHT
            && deep017.Rarity == Rarity.COMMON && deep017.PlayRequirements.Count == 0 && deep017[GameTag.MULTIPLE_CLASSES] == 17
            && deep017.Text.Contains("Silver Hand Recruits") && deep017.Text.Contains("Deathrattle") && deep017.Power?.PowerTask is CustomTask,
            "DEEP_017 采矿事故 official data, dual-class tag and spell script");

        var ww430 = Cards.FromId("WW_430");
        WildOnly(ww430, "WW_430", CardClass.MAGE);
        Check(ww430.Name == "Tae'thelan Bloodwatcher" && ww430.Type == CardType.MINION && ww430.Cost == 4 && ww430.ATK == 2 && ww430.Health == 5
            && ww430.Class == CardClass.MAGE && ww430.Rarity == Rarity.LEGENDARY && ww430[GameTag.AURA] == 1
            && ww430.Text.Contains("didn't start in") && ww430.Text.Contains("(4) less")
            && ww430.Power?.Aura is Aura, "WW_430 泰瑟兰·血望者 official data and hand aura");

        var ww402 = Cards.FromId("WW_402");
        WildOnly(ww402, "WW_402", CardClass.DEMONHUNTER);
        Check(ww402.Name == "Blindeye Sharpshooter" && ww402.Type == CardType.MINION && ww402.Cost == 3 && ww402.ATK == 1 && ww402.Health == 3
            && ww402.Class == CardClass.DEMONHUNTER && ww402.Rarity == Rarity.EPIC && ww402.IsRace(Race.NAGA)
            && ww402[GameTag.TRIGGER_VISUAL] == 1 && ww402[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2
            && ww402.Text.Contains("After you play a Naga") && ww402.Text.Contains("Then switch")
            && ww402.Power?.Trigger is MultiTrigger, "WW_402 盲眼神射手 official data and dual trigger");

        var ww400 = Cards.FromId("WW_400");
        WildOnly(ww400, "WW_400", CardClass.DEMONHUNTER);
        Check(ww400.Name == "Snake Eyes" && ww400.Type == CardType.MINION && ww400.Cost == 3 && ww400.ATK == 2 && ww400.Health == 4
            && ww400.Class == CardClass.DEMONHUNTER && ww400.Rarity == Rarity.LEGENDARY && ww400.IsRace(Race.NAGA)
            && ww400[GameTag.BATTLECRY] == 1 && ww400[GameTag.DISCOVER] == 1
            && ww400.Text.Contains("Roll two dice") && ww400.Text.Contains("Discover")
            && ww400.Power?.PowerTask is CustomTask, "WW_400 蛇眼 official data and Battlecry script");

        foreach (var (id, dbf) in Tokens)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.AssetId == dbf && card.Implemented && card.ExcludeFromLegacyRandomPools && !card.Collectible,
                id + " token/enchantment dbf " + dbf + " is registered as a non-collectible effect module");
            Check((int)card.Set == WildWest && EffectModules.ByDbfId.GetValueOrDefault(dbf) == id, id + " Wild West token registration");
        }

        var echo = Cards.FromId("DEEP_013t");
        Check(echo.Type == CardType.SPELL && echo.Cost == 4 && echo.Class == CardClass.DEMONHUNTER && echo.Rarity == Rarity.RARE
            && echo[GameTag.SPELL_SCHOOL] == 7 && echo[SigilRules.Sigil] == 1 && echo.PlayRequirements.Count == 0
            && echo.Text.Contains("start of your next turn") && echo.Power?.PowerTask == null && echo.Power?.Trigger != null,
            "DEEP_013t 邪能陷隙 is a non-collectible Fel Sigil token with only a TURN_START trigger");
        var findings = Cards.FromId("WW_430e");
        Check(findings.Type == CardType.ENCHANTMENT && findings.Class == CardClass.MAGE && findings.Name == "Reliquary Findings"
            && findings.Power?.Enchant != null && findings.Text.Contains("(4) less"), "WW_430e 搜寻遗物 is the cost-reduction enchantment");
        var fate = Cards.FromId("DEEP_017e");
        Check(fate.Type == CardType.ENCHANTMENT && fate.Class == CardClass.NEUTRAL && fate.Name == "Unfortunate Fate"
            && fate.Text.Contains("Deathrattle") && fate.Text.Contains("Charge") && fate.Power?.DeathrattleTask != null,
            "DEEP_017e 悲惨命运 is the Deathrattle Charge enchantment carrying the Frail Ghoul task");
        string[] rolledNames = { "Rolled a One!", "Rolled a Two!", "Rolled a Three!", "Rolled a Four!", "Rolled a Five!", "Rolled a Six!" };
        for (int i = 0; i < 6; i++)
        {
            var token = Cards.FromId("WW_400t" + (i + 1));
            Check(token.Type == CardType.SPELL && token.Cost == i + 1 && token.Class == CardClass.DEMONHUNTER
                && token.Rarity == Rarity.INVALID && token.Name == rolledNames[i] && token.Power?.PowerTask is CustomTask,
                "WW_400t" + (i + 1) + " is the " + (i + 1) + "-Cost Discover token");
        }
    }

    // ------------------------------------------------------------------ WW_025 Azerite Giant

    private static void AzeriteGiant()
    {
        const string Giant = "WW_025";
        const string Firefly = "UNG_809";
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { Giant, Firefly, Firefly, Firefly, Firefly, Yeti });
        var p1 = g.Player1;
        var p2 = g.Player2;
        var giant = InHand(p1, Giant);
        Check(giant.Cost == 8 && giant[GameTag.COST] == 8, "a fresh Azerite Giant costs its printed 8");
        Check(!g.HistoryFacts.Query.Plays().Any(f => f.ControllerId == p1.Id && f.Races.Contains(Race.ELEMENTAL)),
            "history starts with no Elemental plays");

        PlayFromHand(g, p1, InHand(p1, Firefly));
        Check(g.HistoryFacts.Query.Plays().Any(f => f.ControllerId == p1.Id && f.Turn == g.Turn && f.Races.Contains(Race.ELEMENTAL)),
            "playing a Firefly records an Elemental play in HistoryFacts for this turn");
        Check(giant.Cost == 7 && giant[GameTag.COST] == 7, "the current turn counts as soon as an Elemental is played (8 -> 7)");

        PassRound(g, p1);
        Check(g.CurrentPlayer == p1 && giant.Cost == 7, "one completed streak turn keeps the Giant at 7");
        PlayFromHand(g, p1, InHand(p1, Firefly));
        Check(giant.Cost == 6, "a second consecutive Elemental turn reduces the Giant to 6 (current turn counted live)");

        string state = Canonical.State(g);
        var clone = g.CloneExact(history: true);
        var snap = Game.LoadSnapshot(g.SaveSnapshot());
        foreach (var (label, copy) in new[] { ("CloneExact", clone), ("snapshot", snap) })
        {
            var c1 = copy.Player1;
            var cGiant = InHand(c1, Giant);
            Check(cGiant.Cost == 6, label + ": the cloned Giant keeps the same streak cost (6)");
            Check(Canonical.State(copy) == state, label + ": canonical state is identical before continuing");
            PlayFromHand(copy, c1, InHand(c1, Firefly));
            Check(cGiant.Cost == 6, label + ": a second Elemental on the same turn does not add another streak turn (still 6)");
            PassRound(copy, c1);
            Check(copy.CurrentPlayer == c1 && cGiant.Cost == 6, label + ": at the start of the next turn the two-turn streak still gives 6");
            PlayFromHand(copy, c1, InHand(c1, Firefly));
            Check(cGiant.Cost == 5, label + ": the copy's next Elemental turn extends only its streak to 3 (6 -> 5)");
            Check(giant.Cost == 6 && InHand(p1, Giant).Cost == 6, label + ": the original Giant remains at 6");
        }

        // Original game: two completed turns are in the streak; skip the next turn with no Elemental, then check the reset.
        PassRound(g, p1);
        Check(giant.Cost == 6, "two completed Elemental turns give a 6-Cost Giant at the start of the next turn");
        PassRound(g, p1);
        Check(giant.Cost == 8, "a turn without any Elemental resets the streak and the Giant returns to 8");

        // A non-Elemental play is not an Elemental turn.
        PlayFromHand(g, p1, InHand(p1, Yeti));
        Check(giant.Cost == 8, "playing a non-Elemental does not start a new streak");
        PlayFromHand(g, p1, InHand(p1, Firefly));
        Check(giant.Cost == 7, "an Elemental played after a missed turn starts a fresh one-turn streak");
    }

    // ------------------------------------------------------------------ WW_026 Skarr, the Catastrophe

    private static void Skarr()
    {
        const string SkarrId = "WW_026";
        const string Firefly = "UNG_809";

        // A. No prior Elemental turns and no other Elemental this turn: base 1 damage, Skarr itself excluded from its own count.
        var a = NewGame(CardClass.SHAMAN, p1Hand: new[] { SkarrId }, p2Board: new[] { Yeti, "CS2_171" });
        var a1 = a.Player1;
        var a2 = a.Player2;
        var boar = a2.BoardZone.Single(m => m.Card.Id == "CS2_171");
        PlayFromHand(a, a1, InHand(a1, SkarrId));
        Check(a1.BoardZone.Any(m => m.Card.Id == SkarrId), "Skarr is in play");
        Check(a2.Hero.Health == 29 && a2.Hero.Damage == 1, "fresh Skarr deals its base 1 to the enemy hero (Skarr's own play does not count)");
        var yetiA = a2.BoardZone.Single(m => m.Card.Id == Yeti);
        Check(yetiA.Health == 4 && yetiA.Damage == 1, "the enemy Yeti takes 1 damage");
        Check(!a2.BoardZone.Contains(boar) && a1.Hero.Health == 30, "the 1/1 Boar dies to the 1 damage and the friendly hero is untouched");
        Check(a.HistoryFacts.Query.Plays().Any(f => f.ControllerId == a1.Id && f.Races.Contains(Race.ELEMENTAL)),
            "the Skarr play itself is recorded as an Elemental play for later turns");

        // B. Prior consecutive turn with an Elemental, none yet this turn: 1 + 1 = 2 damage. Clone/snapshot before the play.
        var b = NewGame(CardClass.SHAMAN, p1Hand: new[] { SkarrId, Firefly }, p2Board: new[] { Yeti });
        var b1 = b.Player1;
        var b2 = b.Player2;
        PlayFromHand(b, b1, InHand(b1, Firefly));
        PassRound(b, b1);
        var yetiB = b2.BoardZone.Single(m => m.Card.Id == Yeti);
        Check(b.CurrentPlayer == b1 && b2.Hero.Health == 30 && yetiB.Health == 5, "fixture: turn 2, full enemy health");
        string state = Canonical.State(b);
        var clone = b.CloneExact(history: true);
        var snap = Game.LoadSnapshot(b.SaveSnapshot());
        foreach (var (label, copy) in new[] { ("CloneExact", clone), ("snapshot", snap) })
        {
            var c1 = copy.Player1;
            var c2 = copy.Player2;
            PlayFromHand(copy, c1, InHand(c1, SkarrId));
            Check(c2.Hero.Health == 28 && c2.BoardZone.Single(m => m.Card.Id == Yeti).Health == 3,
                label + ": the restored game replays Skarr with a 1-turn streak for 2 damage");
            Check(b2.Hero.Health == 30 && yetiB.Health == 5, label + ": the original game was not touched by the copy's play");
        }
        Check(Canonical.State(clone) != state, "the copy diverged from its pre-play canonical state");
        PlayFromHand(b, b1, InHand(b1, SkarrId));
        Check(b2.Hero.Health == 28 && yetiB.Health == 3, "original turn-2 Skarr deals 2 damage (1 base + 1 consecutive turn)");

        // C. Two turns in a row: turn 1 Firefly; turn 2 Firefly then Skarr (current-turn Elemental counts): 1 + 2 = 3.
        var c = NewGame(CardClass.SHAMAN, p1Hand: new[] { SkarrId, Firefly, Firefly }, p2Board: new[] { Yeti });
        var c1p = c.Player1;
        var c2p = c.Player2;
        PlayFromHand(c, c1p, InHand(c1p, Firefly));
        PassRound(c, c1p);
        PlayFromHand(c, c1p, InHand(c1p, Firefly));
        PlayFromHand(c, c1p, InHand(c1p, SkarrId));
        Check(c2p.Hero.Health == 27 && c2p.Hero.Damage == 3 && c2p.BoardZone.Single(m => m.Card.Id == Yeti).Health == 2,
            "Firefly on turn 1 then Firefly + Skarr on turn 2 deals 3 (1 base + 2 consecutive Elemental turns)");

        // D. A missed Elemental turn breaks the streak: Firefly turn 1, non-Elemental turn 2, Skarr turn 3 -> base 1 again.
        var d = NewGame(CardClass.SHAMAN, p1Hand: new[] { SkarrId, Firefly, Yeti }, p2Board: new[] { Yeti });
        var d1 = d.Player1;
        var d2 = d.Player2;
        PlayFromHand(d, d1, InHand(d1, Firefly));
        PassRound(d, d1);
        PlayFromHand(d, d1, InHand(d1, Yeti));
        PassRound(d, d1);
        Check(d2.Hero.Health == 30, "fixture: no damage before Skarr");
        PlayFromHand(d, d1, InHand(d1, SkarrId));
        Check(d2.Hero.Health == 29 && d2.BoardZone.Single(m => m.Card.Id == Yeti).Health == 4,
            "a skipped Elemental turn resets Skarr to 1 damage");

        // E. A Spell Damage minion does not increase a Battlecry.
        var e = NewGame(CardClass.SHAMAN, p1Hand: new[] { SkarrId }, p1Board: new[] { "CS2_142" }, p2Board: new[] { Yeti });
        var e1 = e.Player1;
        var e2 = e.Player2;
        PlayFromHand(e, e1, InHand(e1, SkarrId));
        Check(e2.Hero.Health == 29 && e2.BoardZone.Single(m => m.Card.Id == Yeti).Health == 4,
            "Spell Damage +1 does not increase Skarr's Battlecry damage");
    }

    // ------------------------------------------------------------------ WW_424 Overflow Surger

    private static void OverflowSurger()
    {
        const string Surger = "WW_424";
        const string Firefly = "UNG_809";

        // A. Fresh game: the Surger's own play does not pay for one of its own copies -> only the source is summoned.
        var a = NewGame(CardClass.MAGE, p1Hand: new[] { Surger }, p2Board: new[] { Yeti });
        var a1 = a.Player1;
        PlayFromHand(a, a1, InHand(a1, Surger));
        Check(a1.BoardZone.Count(m => m.Card.Id == Surger) == 1, "with no streak Overflow Surger summons no copy of itself");
        Check(a1.BoardZone.Single(m => m.Card.Id == Surger).AttackDamage == 3, "the source is the printed 3/2");

        // B. One prior Elemental turn: one copy -> two 3/2 Surgers in play. Clone/snapshot before the play.
        var b = NewGame(CardClass.MAGE, p1Hand: new[] { Surger, Firefly }, p2Board: new[] { Yeti });
        var b1 = b.Player1;
        PlayFromHand(b, b1, InHand(b1, Firefly));
        PassRound(b, b1);
        var state = Canonical.State(b);
        var clone = b.CloneExact(history: true);
        var snap = Game.LoadSnapshot(b.SaveSnapshot());
        foreach (var (label, copy) in new[] { ("CloneExact", clone), ("snapshot", snap) })
        {
            var c1 = copy.Player1;
            PlayFromHand(copy, c1, InHand(c1, Surger));
            Check(c1.BoardZone.Count(m => m.Card.Id == Surger) == 2, label + ": the copy summons one extra Surger for the one prior streak turn");
            Check(c1.BoardZone.Where(m => m.Card.Id == Surger).All(m => m.AttackDamage == 3 && m.Health == 2), label + ": the copies are 3/2");
            Check(Canonical.State(copy) != state, label + ": the copy's board diverged from the pre-play state");
            Check(b1.BoardZone.Count(m => m.Card.Id == Surger) == 0, label + ": the original board is untouched");
        }
        PlayFromHand(b, b1, InHand(b1, Surger));
        Check(b1.BoardZone.Count(m => m.Card.Id == Surger) == 2 && b1.BoardZone.Count(m => m.Card.Id == Firefly) == 1,
            "original: one prior Elemental turn summons one copy -> two Surgers plus the turn-1 Firefly");
        Check(b.HistoryFacts.Query.Plays().Count(f => f.ControllerId == b1.Id && f.Races.Contains(Race.ELEMENTAL)) == 2,
            "history holds the Firefly and the Surger as two Elemental plays");

        // C. Two turns in a row with another Elemental on the current turn: two copies -> three Surgers.
        var c = NewGame(CardClass.MAGE, p1Hand: new[] { Surger, Firefly, Firefly }, p2Board: new[] { Yeti });
        var c1p = c.Player1;
        PlayFromHand(c, c1p, InHand(c1p, Firefly));
        PassRound(c, c1p);
        PlayFromHand(c, c1p, InHand(c1p, Firefly));
        PlayFromHand(c, c1p, InHand(c1p, Surger));
        Check(c1p.BoardZone.Count(m => m.Card.Id == Surger) == 3,
            "Firefly turn 1 + Firefly then Overflow Surger turn 2 summons two copies -> three Surgers");

        // D. Missed turn resets: Firefly turn 1, nothing Elemental turn 2, Surger turn 3 -> no copy.
        var d = NewGame(CardClass.MAGE, p1Hand: new[] { Surger, Firefly }, p2Board: new[] { Yeti });
        var d1 = d.Player1;
        PlayFromHand(d, d1, InHand(d1, Firefly));
        PassRound(d, d1);
        PassRound(d, d1);
        PlayFromHand(d, d1, InHand(d1, Surger));
        Check(d1.BoardZone.Count(m => m.Card.Id == Surger) == 1, "a missed Elemental turn resets the Surger to zero copies");

        // E. Board cap: 4 starting Yetis + turn-1 Firefly = 5; the turn-2 Surger takes slot 6 and exactly one copy fits in slot 7.
        var e = NewGame(CardClass.MAGE, p1Hand: new[] { Surger, Firefly }, p1Board: Enumerable.Repeat(Yeti, 4).ToArray());
        var e1 = e.Player1;
        PlayFromHand(e, e1, InHand(e1, Firefly));
        PassRound(e, e1);
        PlayFromHand(e, e1, InHand(e1, Surger));
        Check(e1.BoardZone.Count(m => m.Card.Id == Surger) == 2,
            "with two free board slots the Surger and exactly one copy are summoned; the excess copy is not created");
        Check(e1.BoardZone.IsFull && e1.BoardZone.Count == 7, "the board is full at 7 minions");

        // F. Board cap with no room for a copy: 5 starting Yetis + turn-1 Firefly = 6; the turn-2 Surger fills slot 7 with no room left.
        var f = NewGame(CardClass.MAGE, p1Hand: new[] { Surger, Firefly }, p1Board: Enumerable.Repeat(Yeti, 5).ToArray());
        var f1 = f.Player1;
        // Turn 1: the played Firefly brings the board to 6 while the streak is 1.
        PlayFromHand(f, f1, InHand(f1, Firefly));
        Check(f1.BoardZone.Count == 6, "fixture: six friendly minions before ending turn 1");
        PassRound(f, f1);
        PlayFromHand(f, f1, InHand(f1, Surger));
        Check(f1.BoardZone.IsFull && f1.BoardZone.Count == 7 && f1.BoardZone.Count(m => m.Card.Id == Surger) == 1,
            "with no free slot after the source is played, the copy cannot be summoned");
    }

    // ------------------------------------------------------------------ WW_428 Eroded Sediment

    private static void ErodedSediment()
    {
        const string Sediment = "WW_428";
        const string Firefly = "UNG_809";

        // A. No Elemental last turn -> no Discover.
        var a = NewGame(CardClass.MAGE, p1Hand: new[] { Sediment });
        var a1 = a.Player1;
        PlayFromHand(a, a1, InHand(a1, Sediment));
        Check(a1.Choice == null, "without an Elemental last turn Eroded Sediment opens no Discover");
        Check(a1.BoardZone.Any(m => m.Card.Id == Sediment), "the Sediment itself is still summoned");

        // B. An Elemental only on the current turn is not "last turn" -> no Discover.
        var b = NewGame(CardClass.MAGE, p1Hand: new[] { Sediment, Firefly });
        var b1 = b.Player1;
        PlayFromHand(b, b1, InHand(b1, Firefly));
        Check(b1.NumElementalsPlayedThisTurn == 0 || b1.NumElementalsPlayedLastTurn == 0, "fixture: current-turn Elemental does not fill the last-turn counter yet");
        PlayFromHand(b, b1, InHand(b1, Sediment));
        Check(b1.Choice == null, "an Elemental played this turn (not last turn) does not enable the Discover");

        // C. Elemental last turn -> Discover an implemented Elemental from the shared pool; pending choice clone/snapshot, then pick.
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { Sediment, Firefly });
        var p1 = g.Player1;
        PlayFromHand(g, p1, InHand(p1, Firefly));
        PassRound(g, p1);
        Check(g.CurrentPlayer == p1 && p1.NumElementalsPlayedLastTurn == 1, "fixture: turn 2 with an Elemental played last turn");
        int handBefore = p1.HandZone.Count;
        var sediment = InHand(p1, Sediment);
        PlayFromHand(g, p1, sediment);
        Check(p1.Choice != null, "Eroded Sediment opens a Discover when an Elemental was played last turn");
        var choice = p1.Choice;
        Check(choice.ChoiceType == ChoiceType.GENERAL && choice.ChoiceAction == ChoiceAction.HAND && choice.Choices.Count == 3
            && choice.HistoryDiscoverId != 0, "the Discover has three options and is recorded as a semantic Discover");
        var offers = choice.Choices.Select(id => g.IdEntityDic[id]).ToArray();
        Check(offers.Select(o => o.Card.Id).Distinct().Count() == 3, "three distinct card identities are offered");
        Check(offers.All(o => o.Card.Type == CardType.MINION && o.Card.IsRace(Race.ELEMENTAL)),
            "every offer is an Elemental minion");
        var elementalPool = new HashSet<string>(RandomCardTask.GetCardList(p1.BoardZone.Single(m => m.Card.Id == Sediment),
            CardType.MINION, race: Race.ELEMENTAL, controller: p1).Select(c => c.Id));
        Check(offers.All(o => elementalPool.Contains(o.Card.Id) && o.Card.Implemented && o.Card.Collectible),
            "every offer belongs to the shared implemented Elemental pool and is a collectible");
        Check(offers.All(o => o.Zone == p1.SetasideZone && o[GameTag.CREATOR] == sediment.Id),
            "offers wait set aside with the Sediment as creator");
        Check(p1.HandZone.Count == handBefore - 1, "the played Sediment left hand and no card has been chosen yet");

        string state = Canonical.State(g);
        var clone = g.CloneExact(history: true);
        var snap = Game.LoadSnapshot(g.SaveSnapshot());
        foreach (var (label, copy) in new[] { ("CloneExact", clone), ("snapshot", snap) })
        {
            var c1 = copy.Player1;
            Check(c1.Choice != null && c1.Choice.Choices.SequenceEqual(choice.Choices),
                label + ": the pending Discover survives with the same three offers");
            Check(Canonical.State(copy) == state, label + ": canonical state is identical with the pending Discover");
            Pick(copy, c1, 0);
            Check(c1.Choice == null, label + ": picking closes the copy's Discover");
            Check(c1.HandZone.Any(h => h.Card.Id == offers[0].Card.Id), label + ": the chosen Elemental enters the copy's hand");
            Check(p1.Choice != null && p1.HandZone.Count == handBefore - 1 && !p1.HandZone.Any(h => h.Card.Id == offers[0].Card.Id),
                label + ": the original game remains pending and unchanged");
        }

        Pick(g, p1, 0);
        Check(p1.Choice == null, "picking closes the Discover");
        var chosen = p1.HandZone.Single(h => h.Card.Id == offers[0].Card.Id);
        Check(chosen.Card.Type == CardType.MINION && chosen.Card.IsRace(Race.ELEMENTAL) && elementalPool.Contains(chosen.Card.Id),
            "the chosen card is an implemented Elemental from the shared pool");
        Check(p1.HandZone.Count == handBefore, "the Sediment leaves hand and the chosen Elemental enters: net hand count unchanged");
        Check(chosen.Cost == chosen.Card.Cost && !TemporaryRules.IsTemporary(chosen), "the chosen Elemental is a normal copy at its printed cost");
        Check(g.HistoryFacts.Query.Discoveries().Any(d => d.ControllerId == p1.Id), "the completed Discover is recorded in HistoryFacts");
    }

    // ------------------------------------------------------------------ WW_809 Skeleton Cow

    private static void SkeletonCow()
    {
        const string Cow = "WW_809";

        // A. Printed 3 Attack: no summon on death.
        var a = NewGame(CardClass.HUNTER, p1Hand: new[] { Cow });
        var a1 = a.Player1;
        PlayFromHand(a, a1, InHand(a1, Cow));
        var plain = a1.BoardZone.Single(m => m.Card.Id == Cow);
        Check(plain.AttackDamage == 3 && plain.Health == 3, "Skeleton Cow enters as a 3/3 Beast");
        Core2026Proof.Kill(a, plain);
        Check(a1.BoardZone.Count == 0 && a1.GraveyardZone.Contains(plain), "a 3-Attack Skeleton Cow dies without summoning another");

        // B. 4 Attack via a real +1 Attack enchantment: summons one fresh 3/3. Clone/snapshot before the death.
        var g = NewGame(CardClass.HUNTER, p1Hand: new[] { Cow });
        var p1 = g.Player1;
        PlayFromHand(g, p1, InHand(p1, Cow));
        var cow = p1.BoardZone.Single(m => m.Card.Id == Cow);
        Generic.AddEnchantmentBlock(g, Cards.FromId("WW_342e"), cow, cow);
        Check(cow.AttackDamage == 4 && cow.Health == 3, "fixture: the Cow is buffed to 4 Attack");
        string state = Canonical.State(g);
        var clone = g.CloneExact(history: true);
        var snap = Game.LoadSnapshot(g.SaveSnapshot());
        foreach (var (label, copy) in new[] { ("CloneExact", clone), ("snapshot", snap) })
        {
            var c1 = copy.Player1;
            var cCow = c1.BoardZone.Single(m => m.Card.Id == Cow);
            Check(cCow.AttackDamage == 4, label + ": the buffed 4-Attack Cow survives the copy");
            Check(Canonical.State(copy) == state, label + ": canonical state is identical before the death");
            Core2026Proof.Kill(copy, cCow);
            var summoned = c1.BoardZone.SingleOrDefault(m => m.Card.Id == Cow);
            Check(summoned != null && summoned.AttackDamage == 3 && summoned.Health == 3, label + ": the 4-Attack death summons a fresh 3/3 Skeleton Cow");
            Check(summoned != null && (summoned.AppliedEnchantments == null || !summoned.AppliedEnchantments.Any(e => e.Card.Id == "WW_342e")),
                label + ": the summoned Cow is the printed card without the old Attack buff");
            Check(c1.GraveyardZone.Any(c => c.Id == cCow.Id), label + ": the buffed Cow is in the graveyard");
            Check(p1.BoardZone.Single(m => m.Card.Id == Cow).AttackDamage == 4 && p1.BoardZone.Count == 1,
                label + ": the original game still has its live buffed Cow");
        }

        int handBeforeKill = p1.HandZone.Count;
        int deckBeforeKill = p1.DeckZone.Count;
        Core2026Proof.Kill(g, cow);
        var fresh = p1.BoardZone.Single(m => m.Card.Id == Cow);
        Check(fresh.AttackDamage == 3 && fresh.Health == 3 && !ReferenceEquals(fresh, cow), "Deathrattle summons one fresh 3/3 Skeleton Cow");
        Check(p1.HandZone.Count == handBeforeKill && p1.DeckZone.Count == deckBeforeKill, "the Deathrattle does not draw or add cards to hand");
        Check(g.HistoryFacts.Query.Deaths().Any(d => d.DefinitionKnown && d.Definition.ReadDefinition()?.Id == Cow),
            "the Cow's death is recorded in HistoryFacts");
        Core2026Proof.Kill(g, fresh);
        Check(p1.BoardZone.Count == 0, "the freshly summoned 3/3 Cow has only 3 Attack and does not chain");
    }

    // ------------------------------------------------------------------ DEEP_029 Trogg Gemtosser

    private static void TroggGemtosser()
    {
        const string Trogg = "DEEP_029";

        // A. Not Finale (1 Mana left over): no damage.
        var a = NewGame(CardClass.DRUID, p1Hand: new[] { Trogg }, p2Board: new[] { Yeti });
        var a1 = a.Player1;
        var a2 = a.Player2;
        PlayFromHand(a, a1, InHand(a1, Trogg), mana: 4);
        Check(a1.RemainingMana == 1, "fixture: 4 Mana paid 3 leaves 1, so Finale is not active");
        Check(a2.Hero.Health == 30 && a2.BoardZone.Single(m => m.Card.Id == Yeti).Health == 5, "without Finale Trogg Gemtosser deals no damage");

        // B. Finale at exactly three Mana Crystals: three random enemy hits.
        var b = NewGame(CardClass.DRUID, p1Hand: new[] { Trogg }, p2Board: new[] { Yeti, "CS2_171" });
        var b1 = b.Player1;
        var b2 = b.Player2;
        var yeti = b2.BoardZone.Single(m => m.Card.Id == Yeti);
        var boar = b2.BoardZone.Single(m => m.Card.Id == "CS2_171");
        PlayFromHand(b, b1, InHand(b1, Trogg), mana: 3);
        Check(b1.RemainingMana == 0 && b1.BaseMana == 3, "fixture: 3 Mana Crystals, all spent at resolution (Finale active)");
        int heroDamage = b2.Hero.Damage;
        int minionDamage = (5 - yeti.Health) + (boar.Zone == b2.GraveyardZone ? 1 : 1 - boar.Health);
        Check(heroDamage + minionDamage == 3, "Finale deals exactly 3 damage, one per Mana Crystal (hero " + heroDamage + " + minions " + minionDamage + ")");
        Check(b1.Hero.Health == 30 && b2.BoardZone.All(m => m.Card.Id == Trogg || m.Health >= 0), "only enemies are hit and the friendly hero is untouched");
        Check(b.HistoryFacts.Query.Plays().Any(f => f.ControllerId == b1.Id), "the Gemtosser play is recorded in HistoryFacts");

        // C. Clone/snapshot before the play: the copy's Finale hits only the copy's enemies.
        var c = NewGame(CardClass.DRUID, p1Hand: new[] { Trogg }, seed: 11);
        var c1p = c.Player1;
        var c2p = c.Player2;
        string state = Canonical.State(c);
        var clone = c.CloneExact(history: true);
        var snap = Game.LoadSnapshot(c.SaveSnapshot());
        foreach (var (label, copy) in new[] { ("CloneExact", clone), ("snapshot", snap) })
        {
            var p1c = copy.Player1;
            var p2c = copy.Player2;
            PlayFromHand(copy, p1c, InHand(p1c, Trogg), mana: 3);
            Check(p2c.Hero.Health == 27 && p2c.Hero.Damage == 3, label + ": the restored game replays the three Finale hits on the enemy hero");
            Check(Canonical.State(copy) != state, label + ": the copy's state diverged after the play");
            Check(c2p.Hero.Health == 30 && c2p.Hero.Damage == 0, label + ": the original game is untouched");
        }
        PlayFromHand(c, c1p, InHand(c1p, Trogg), mana: 3);
        Check(c2p.Hero.Damage == 3, "original: Finale deals 3 to the enemy hero on an empty enemy board");

        // D. Ten Mana Crystals spent down to 0 (War Golem 7 + Gemtosser 3): ten hits go face on an empty enemy board.
        var d = NewGame(CardClass.DRUID, p1Hand: new[] { Trogg, "CS2_186" });
        var d1 = d.Player1;
        var d2 = d.Player2;
        GiveMana(d1, 10);
        PlayFromHand(d, d1, InHand(d1, "CS2_186"), mana: 10, giveMana: false);
        Check(d1.RemainingMana == 3 && d2.Hero.Health == 30, "fixture: 7 of 10 Mana spent, War Golem did not damage the enemy hero");
        PlayFromHand(d, d1, InHand(d1, Trogg), mana: 10, giveMana: false);
        Check(d1.RemainingMana == 0 && d1.BaseMana == 10, "fixture: all 10 Mana Crystals spent at resolution");
        Check(d2.Hero.Health == 20 && d2.Hero.Damage == 10, "Finale with 10 Mana Crystals deals 10 damage to the enemy hero");
    }

    // ------------------------------------------------------------------ DEEP_017 Mining Casualties

    private static void MiningCasualties()
    {
        const string Casualties = "DEEP_017";
        const string Recruit = "CS2_101t";
        const string Ghoul = "HERO_11bpt";

        var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { Casualties }, p2Board: new[] { Yeti });
        var p1 = g.Player1;
        var p2 = g.Player2;
        Check(Cards.FromId(Casualties).PlayRequirements.Count == 0, "Mining Casualties is untargeted");
        PlayFromHand(g, p1, InHand(p1, Casualties));
        var recruits = p1.BoardZone.Where(m => m.Card.Id == Recruit).ToArray();
        Check(recruits.Length == 2 && recruits.All(m => m.AttackDamage == 1 && m.Health == 1 && m.Zone == p1.BoardZone),
            "Mining Casualties summons two 1/1 Silver Hand Recruits");
        Check(recruits.All(m => m.AppliedEnchantments?.Any(e => e.Card.Id == "DEEP_017e") == true),
            "each Recruit carries the printed DEEP_017e Unfortunate Fate enchantment");
        Check(p1.GraveyardZone.Any(c => c.Card.Id == Casualties) && p2.BoardZone.Single(m => m.Card.Id == Yeti).Health == 5,
            "the spell goes to the graveyard and the enemy board is untouched");

        // Clone/snapshot before the first death: the enchanted Recruits survive; the copy's deaths stay in the copy.
        string state = Canonical.State(g);
        var clone = g.CloneExact(history: true);
        var snap = Game.LoadSnapshot(g.SaveSnapshot());
        int firstRecruitId = recruits[0].Id;
        foreach (var (label, copy) in new[] { ("CloneExact", clone), ("snapshot", snap) })
        {
            var c1 = copy.Player1;
            var cRecruits = c1.BoardZone.Where(m => m.Card.Id == Recruit).ToArray();
            Check(cRecruits.Length == 2 && cRecruits.All(m => m.AppliedEnchantments?.Any(e => e.Card.Id == "DEEP_017e") == true),
                label + ": both enchanted Recruits survive the copy");
            Check(Canonical.State(copy) == state, label + ": canonical state is identical before the deaths");
            var victim = cRecruits.First(m => m.Id == firstRecruitId);
            Core2026Proof.Kill(copy, victim);
            var cGhoul = c1.BoardZone.SingleOrDefault(m => m.Card.Id == Ghoul);
            Check(cGhoul != null && cGhoul.AttackDamage == 1 && cGhoul.Health == 1 && cGhoul[GameTag.CHARGE] == 1,
                label + ": the Recruit Deathrattle summons a 1/1 Frail Ghoul with Charge");
            Check(c1.BoardZone.Count(m => m.Card.Id == Recruit) == 1, label + ": the other Recruit remains");
            Check(p1.BoardZone.Count(m => m.Card.Id == Recruit) == 2 && !p1.BoardZone.Any(m => m.Card.Id == Ghoul),
                label + ": the original game still has two Recruits and no Ghoul");
        }
        Check(Canonical.State(clone) != state, "the copy diverged after its Recruit died");

        // Original: kill both Recruits -> two Frail Ghouls; they die at the end of the controller's turn.
        var first = p1.BoardZone.Single(m => m.Id == firstRecruitId);
        Core2026Proof.Kill(g, first);
        var ghoul1 = p1.BoardZone.Single(m => m.Card.Id == Ghoul);
        Check(ghoul1.AttackDamage == 1 && ghoul1.Health == 1 && ghoul1[GameTag.CHARGE] == 1,
            "the first Recruit's Deathrattle summons a 1/1 Frail Ghoul with Charge");
        Check(p1.BoardZone.Count(m => m.Card.Id == Recruit) == 1 && p2.BoardZone.Single(m => m.Card.Id == Yeti).Health == 5,
            "the second Recruit stays and the enemy board is untouched");
        var second = p1.BoardZone.Single(m => m.Card.Id == Recruit);
        Core2026Proof.Kill(g, second);
        Check(p1.BoardZone.Count(m => m.Card.Id == Ghoul) == 2, "the second Recruit's Deathrattle summons a second Frail Ghoul");
        EndTurn(g, p1);
        Check(!p1.BoardZone.Any(m => m.Card.Id == Ghoul) && p1.GraveyardZone.Count(c => c.Card.Id == Ghoul) == 2,
            "both Frail Ghouls die at the end of their controller's turn");
        Check(g.CurrentPlayer == p2 && p2.BoardZone.Single(m => m.Card.Id == Yeti).Health == 5, "the opponent's board is untouched by the end-of-turn deaths");

        // Board cap: with six minions in play, only one Recruit fits; the spell is still playable and that Recruit is enchanted.
        var e = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { Casualties }, p1Board: Enumerable.Repeat(Yeti, 6).ToArray());
        var e1 = e.Player1;
        PlayFromHand(e, e1, InHand(e1, Casualties));
        Check(e1.BoardZone.IsFull && e1.BoardZone.Count == 7, "the board is full at 7 minions");
        var only = e1.BoardZone.Where(m => m.Card.Id == Recruit).ToArray();
        Check(only.Length == 1 && only[0].AttackDamage == 1 && only[0].Health == 1
            && only[0].AppliedEnchantments?.Any(en => en.Card.Id == "DEEP_017e") == true,
            "with one free slot only one enchanted Recruit is summoned and the excess summon is skipped");
    }

    // ------------------------------------------------------------------ DEEP_013 Fel Fissure

    private static void FelFissure()
    {
        const string Fissure = "DEEP_013";
        const string Echo = "DEEP_013t";

        var g = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { Fissure }, p2Board: new[] { Yeti, "CS2_120" });
        var p1 = g.Player1;
        var p2 = g.Player2;
        var yeti = p2.BoardZone.Single(m => m.Card.Id == Yeti);
        var croc = p2.BoardZone.Single(m => m.Card.Id == "CS2_120");
        PlayFromHand(g, p1, InHand(p1, Fissure));
        Check(yeti.Health == 3 && yeti.Damage == 2 && croc.Health == 1 && croc.Damage == 2,
            "Fel Fissure deals 2 to every minion on cast (Yeti 5 -> 3, Croc 3 -> 1)");
        Check(p2.Hero.Health == 30 && p1.Hero.Health == 30, "the first wave hits minions only");
        var sigil = SigilFor(g, p1);
        Check(sigil != null && sigil.Zone == p1.SecretZone && p1.SecretZone.OccupiedSecretSlots == 1,
            "the DEEP_013t Sigil is installed in the controller's Secret zone");
        Check(sigil != null && sigil.ActivatedTrigger != null && p1.SecretZone.Count == 0,
            "a waiting Sigil lives in the shared Secret area (OccupiedSecretSlots), not in the ordinary secret list");
        Check(p1.GraveyardZone.Any(c => c.Card.Id == Fissure), "the Fel Fissure spell itself goes to the graveyard");
        Check(!p2.BoardZone.Any(m => m.Health <= 0), "the second wave has not resolved yet");

        // Clone/snapshot with the pending Sigil.
        string state = Canonical.State(g);
        var clone = g.CloneExact(history: true);
        var snap = Game.LoadSnapshot(g.SaveSnapshot());
        foreach (var (label, copy) in new[] { ("CloneExact", clone), ("snapshot", snap) })
        {
            var c1 = copy.Player1;
            var c2 = copy.Player2;
            var cSigil = SigilFor(copy, c1);
            Check(cSigil != null && cSigil.Zone == c1.SecretZone && c1.SecretZone.OccupiedSecretSlots == 1,
                label + ": the pending Sigil survives the copy");
            Check(Canonical.State(copy) == state, label + ": canonical state is identical with the pending Sigil");
            EndTurn(copy, c1);
            Check(c2.BoardZone.Single(m => m.Card.Id == Yeti).Health == 3, label + ": the Sigil does not fire at the start of the enemy turn");
            EndTurn(copy, c2);
            Check(copy.CurrentPlayer == c1, label + ": the controller's next turn started");
            var cYeti = c2.BoardZone.Single(m => m.Card.Id == Yeti);
            Check(cYeti.Health == 1, label + ": the start-of-next-turn echo deals 2 more to the Yeti (3 -> 1)");
            Check(!c2.BoardZone.Any(m => m.Card.Id == "CS2_120"), label + ": the 1-Health Croc dies to the echo");
            Check(SigilFor(copy, c1) == null && c1.SecretZone.OccupiedSecretSlots == 0 && c1.GraveyardZone.Any(c => c.Card.Id == Echo),
                label + ": the Sigil retires to the graveyard after firing");
            Check(yeti.Health == 3 && SigilFor(g, p1) != null && p1.SecretZone.OccupiedSecretSlots == 1,
                label + ": the original game is untouched");
        }

        // Original: opponent's turn start does not fire the Sigil; the controller's next turn start does.
        EndTurn(g, p1);
        Check(SigilFor(g, p1) != null && yeti.Health == 3 && croc.Health == 1, "the Sigil waits through the start of the opponent's turn");
        EndTurn(g, p2);
        Check(g.CurrentPlayer == p1, "fixture: the controller's next turn started");
        Check(yeti.Health == 1 && yeti.Damage == 4, "original: the second wave deals 2 more to the Yeti (5 -> 3 -> 1)");
        Check(!p2.BoardZone.Contains(croc) && p2.GraveyardZone.Contains(croc), "original: the Croc dies in the second wave");
        Check(SigilFor(g, p1) == null && p1.SecretZone.OccupiedSecretSlots == 0 && p1.GraveyardZone.Any(c => c.Card.Id == Echo),
            "original: the Sigil is retired to the graveyard");
        Check(p1.GraveyardZone.Any(c => c.Card.Id == Fissure), "original: Fel Fissure is in the graveyard");
        Check(p2.Hero.Health == 30 && p1.Hero.Health == 30, "neither wave damages a hero");

        // Spell Damage applies to the first wave; with a Spell Damage +1 Kobold the first wave deals 3.
        var s = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { Fissure }, p1Board: new[] { "CS2_142" }, p2Board: new[] { Yeti, "CS2_120" });
        var s1 = s.Player1;
        var s2 = s.Player2;
        PlayFromHand(s, s1, InHand(s1, Fissure));
        Check(s2.BoardZone.Single(m => m.Card.Id == Yeti).Health == 2, "Spell Damage +1 makes the first wave deal 3 (Yeti 5 -> 2)");
        Check(!s2.BoardZone.Any(m => m.Card.Id == "CS2_120"), "the 3-Health Croc dies to the spell-damage-boosted first wave");
        Check(s1.BoardZone.Count == 0, "the friendly Kobold Geomancer also takes the 3 damage and dies");

        // A second cast while a Sigil is already waiting stacks two independent echoes.
        var t = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { Fissure, Fissure }, p2Board: new[] { "CS2_186" });
        var t1 = t.Player1;
        var t2 = t.Player2;
        var golem = t2.BoardZone.Single(m => m.Card.Id == "CS2_186");
        PlayFromHand(t, t1, InHand(t1, Fissure));
        PlayFromHand(t, t1, InHand(t1, Fissure));
        Check(t1.SecretZone.OccupiedSecretSlots == 2 && golem.Health == 3,
            "two Fel Fissures leave two Sigils and deal 4 to a 7/7 War Golem (7 -> 3)");
        PassRound(t, t1);
        Check(!t2.BoardZone.Contains(golem), "both waiting Sigils fire at the start of the next turn and deal 2 + 2, killing the 3-Health Golem");
        Check(t1.SecretZone.OccupiedSecretSlots == 0 && SigilFor(t, t1) == null, "both Sigils retire after firing");
    }

    // ------------------------------------------------------------------ WW_430 Tae'thelan Bloodwatcher

    private static void TaeThelan()
    {
        const string Watcher = "WW_430";
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { Watcher }, p1Deck: new[] { Yeti, Yeti, Fireball }, p2Hand: new[] { Fireball });
        var p1 = g.Player1;
        var p2 = g.Player2;
        // The three-card test deck was drawn as the opening hand, so this Fireball is a real initial-deck entity and
        // HistoryFacts knows it started in the deck (a staged starting-hand entity or a SetDeck replacement would not be).
        var openingFireball = InHand(p1, Fireball);
        Check(openingFireball.Card.Id == Fireball && openingFireball.Cost == 4
            && g.HistoryFacts.Query.KnownOrigin(openingFireball.Id, p1.Id) == true, "fixture: the opening-hand Fireball started in the deck");
        var openingP2Fireball = InHand(p2, Fireball);
        var generatedFireball = Entity.FromCard(p1, Cards.FromId(Fireball));
        p1.HandZone.Add(generatedFireball);
        var generatedElemental = Entity.FromCard(p1, Cards.FromId(FireElemental));
        p1.HandZone.Add(generatedElemental);
        var generatedP2 = Entity.FromCard(p2, Cards.FromId(Fireball));
        p2.HandZone.Add(generatedP2);
        Check(openingFireball.Cost == 4 && generatedFireball.Cost == 4 && generatedElemental.Cost == 6 && generatedP2.Cost == 4,
            "before Tae'thelan every card costs its printed amount");

        PlayFromHand(g, p1, InHand(p1, Watcher));
        var watcher = p1.BoardZone.Single(m => m.Card.Id == Watcher);
        Check(openingFireball.Cost == 4 && openingFireball[GameTag.COST] == 4, "a Fireball that started in the deck keeps its 4 Cost");
        Check(generatedFireball.Cost == 1 && generatedFireball[GameTag.COST] == 1, "a generated 4-Cost card is reduced by 4 but not below 1 (4 -> 1)");
        Check(generatedElemental.Cost == 2 && generatedElemental[GameTag.COST] == 2, "a generated 6-Cost card is reduced by 4 (6 -> 2)");
        Check(generatedP2.Cost == 4 && openingP2Fireball.Cost == 4, "the opponent's generated and opening cards are not discounted");
        // Clone/snapshot before playing the discounted generated card and before the aura leaves play.
        string state = Canonical.State(g);
        var clone = g.CloneExact(history: true);
        var snap = Game.LoadSnapshot(g.SaveSnapshot());
        foreach (var (label, copy) in new[] { ("CloneExact", clone), ("snapshot", snap) })
        {
            var c1 = copy.Player1;
            var c2 = copy.Player2;
            var cGen = c1.HandZone.Single(h => h.Card.Id == FireElemental);
            var cWatcher = c1.BoardZone.Single(m => m.Card.Id == Watcher);
            var cOpening = c1.HandZone.First(h => h.Card.Id == Fireball);
            Check(cGen.Cost == 2 && cOpening.Cost == 4, label + ": the discounted and undiscounted hand costs survive the copy");
            Check(c2.HandZone.All(h => h.Card.Id != Fireball || h.Cost == 4), label + ": the opponent's hand is not discounted in the copy");
            PlayFromHand(copy, c1, c1.HandZone.First(h => h.Card.Id == Fireball && h.Cost == 1), c2.Hero, mana: 10);
            Check(c2.Hero.Damage == 6, label + ": the generated Fireball is playable for 1 Mana and deals its 6 damage");
            Core2026Proof.Kill(copy, cWatcher);
            Check(cGen.Cost == 6, label + ": killing Tae'thelan removes the aura and the generated 6-Cost card returns to 6");
            Check(cOpening.Cost == 4, label + ": the opening Fireball stays at 4 after the aura is gone");
            Check(generatedElemental.Cost == 2 && p2.Hero.Damage == 0, label + ": the original game's costs and hero are untouched");
        }

        PlayFromHand(g, p1, generatedFireball, p2.Hero, mana: 10);
        Check(p2.Hero.Damage == 6 && p2.Hero.Health == 24, "the original generated Fireball was paid at 1 Mana and deals 6 damage");
        Check(openingFireball.Cost == 4, "the deck-origin Fireball still costs 4 after the discounted generated card is played");
        Check(generatedElemental.Cost == 2, "generated Elemental still costs 2 while Tae'thelan is in play");

        // Leaving play removes the aura: generated cards return to printed cost and a later generated card starts at 6.
        Core2026Proof.Kill(g, watcher);
        Check(generatedElemental.Cost == 6 && generatedElemental[GameTag.COST] == 6, "after Tae'thelan dies the generated Fire Elemental returns to 6");
        Check(openingFireball.Cost == 4, "after Tae'thelan dies the deck-origin Fireball remains 4");
        var generatedSecond = Entity.FromCard(p1, Cards.FromId(FireElemental));
        p1.HandZone.Add(generatedSecond);
        Check(generatedSecond.Cost == 6, "a freshly generated card after the aura left is back at printed 6");
        Check(generatedSecond[GameTag.COST] == 6 && openingFireball.Cost == 4, "the printed WW_430e actor is inert on its own; the hand aura is the single source of the discount");

        // Playing Tae'thelan twice is not possible here; the aura is a board presence, not a permanent hero enchantment (checked above).
        Check(p1.GraveyardZone.Contains(watcher), "Tae'thelan is in the graveyard after being killed");
    }

    // ------------------------------------------------------------------ WW_402 Blindeye Sharpshooter

    private static void BlindeyeSharpshooter()
    {
        const string Blindeye = "WW_402";
        // WW_332 Snake Oil Seller is a plain 4-mana 4/5 Naga (Deathrattle only), so it exercises "play a Naga" without
        // opening the dice Discover of WW_400.
        const string Naga = "WW_332";
        // A cheap friendly spell that does not create board tokens (Arcane Explosion on an empty enemy board is a no-op),
        // so the board never fills while the test repeatedly plays Nagas and casts spells.
        const string Spell = ArcaneExplosion;

        var g = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { Naga, Naga, Naga, Spell, Spell }, p1Board: new[] { Blindeye });
        var p1 = g.Player1;
        var p2 = g.Player2;
        var blind = p1.BoardZone.Single(m => m.Card.Id == Blindeye);
        Check(blind[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "Blindeye starts in Naga mode (printed tag 2)");
        // Deck top order: first a spell for the Naga-mode draw, then a Naga for the spell-mode draw, then a spell again.
        SetDeck(p1, Yeti, Yeti, Spell, Naga, Spell);
        int deckBefore = p1.DeckZone.Count;

        // 1. In Naga mode a friendly spell is ignored (no damage, no draw, mode stays Naga).
        int handBeforeSpell = p1.HandZone.Count;
        PlayFromHand(g, p1, InHand(p1, Spell), mana: 10);
        Check(p2.Hero.Health == 30 && p2.Hero.Damage == 0, "a spell cast in Naga mode deals no damage");
        Check(blind[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "a spell cast in Naga mode does not switch the mode");
        Check(p1.HandZone.Count == handBeforeSpell - 1 && p1.DeckZone.Count == deckBefore, "a spell cast in Naga mode draws nothing");

        // 2. Playing a Naga in Naga mode: 2 damage to the enemy hero, draw a spell, switch to spell mode (tag 1).
        int handBeforeNaga = p1.HandZone.Count;
        var playedNaga = InHand(p1, Naga);
        PlayFromHand(g, p1, playedNaga, mana: 10);
        Check(p2.Hero.Health == 28 && p2.Hero.Damage == 2, "Naga mode deals 2 damage to the random enemy (hero is the only enemy)");
        Check(blind[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "the Naga trigger switches Blindeye to spell mode (tag 1)");
        Check(p1.DeckZone.Count == deckBefore - 1 && p1.HandZone.Count(h => h.Card.Id == Spell) == 2,
            "Naga mode draws the top spell (Arcane Explosion) from the deck");
        Check(p1.HandZone.Count == handBeforeNaga - 1 + 1, "the played Naga left hand and the drawn spell entered");

        // 3. In spell mode a friendly Naga is ignored (no damage, no draw, mode stays spell).
        int handBeforeWrongNaga = p1.HandZone.Count;
        PlayFromHand(g, p1, InHand(p1, Naga), mana: 10);
        Check(p2.Hero.Health == 28 && blind[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "a Naga played in spell mode deals no damage and does not switch");
        Check(p1.HandZone.Count(h => h.Card.Id == Naga) == 1 && p1.DeckZone.Count == deckBefore - 1,
            "a Naga played in spell mode draws nothing (the second Naga was not drawn from the deck)");

        // 4. Clone/snapshot in spell mode: the mode tag and pending draw are preserved; the copy's spell triggers only the copy.
        string state = Canonical.State(g);
        var clone = g.CloneExact(history: true);
        var snap = Game.LoadSnapshot(g.SaveSnapshot());
        foreach (var (label, copy) in new[] { ("CloneExact", clone), ("snapshot", snap) })
        {
            var c1 = copy.Player1;
            var c2 = copy.Player2;
            var cBlind = c1.BoardZone.Single(m => m.Card.Id == Blindeye);
            Check(cBlind[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, label + ": the copy keeps spell mode (tag 1)");
            Check(Canonical.State(copy) == state, label + ": canonical state is identical with the mode tag");
            Check(c1.HandZone.Count(h => h.Card.Id == Spell) == 2, label + ": the copy has the two Arcane Explosions in hand");
            PlayFromHand(copy, c1, c1.HandZone.First(h => h.Card.Id == Spell), mana: 10);
            Check(c2.Hero.Damage == 4, label + ": casting a spell in spell mode deals 2 more damage to the enemy hero");
            Check(cBlind[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, label + ": the spell trigger switches the copy back to Naga mode (tag 2)");
            Check(c1.HandZone.Any(h => h.Card.Id == Naga) && c1.HandZone.Count(h => h.Card.Id == Naga) == 2,
                label + ": spell mode draws a Naga from the deck");
            Check(p2.Hero.Damage == 2 && blind[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1 && p1.HandZone.Count(h => h.Card.Id == Naga) == 1,
                label + ": the original game is untouched by the copy's cast");
        }

        // 5. Original: cast a spell in spell mode -> 2 damage, draw a Naga, switch back to Naga mode (tag 2).
        int spellCountBefore = p1.HandZone.Count(h => h.Card.Id == Spell);
        PlayFromHand(g, p1, InHand(p1, Spell), mana: 10);
        Check(p2.Hero.Health == 26 && p2.Hero.Damage == 4, "spell mode deals 2 damage to the enemy hero (28 -> 26)");
        Check(blind[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "the spell trigger switches Blindeye back to Naga mode (tag 2)");
        Check(p1.HandZone.Count(h => h.Card.Id == Naga) == 2, "spell mode draws the top Naga from the deck");
        Check(p1.HandZone.Count(h => h.Card.Id == Spell) == spellCountBefore - 1, "the cast spell left hand");
        Check(p1.DeckZone.Count == deckBefore - 2, "two cards were drawn from the deck in total");

        // 6. Back in Naga mode: the next Naga again deals 2, draws the next spell, and switches to spell mode.
        PlayFromHand(g, p1, InHand(p1, Naga), mana: 10);
        Check(p2.Hero.Health == 24 && p2.Hero.Damage == 6, "the alternated Naga trigger again deals 2 to the enemy hero (26 -> 24)");
        Check(blind[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "the second Naga trigger switches to spell mode again");
        Check(p1.HandZone.Count(h => h.Card.Id == Spell) == spellCountBefore, "the second Naga trigger draws the next spell from the deck");
        Check(p1.DeckZone.Count == deckBefore - 3, "three cards were drawn from the deck in total");

        // 7. Empty deck: the mode still switches even when nothing is drawn.
        SetDeck(p1);
        // Put Blindeye in Naga mode: cast a spell to switch back from spell mode (tag 1 -> 2), then play a Naga with an empty deck.
        PlayFromHand(g, p1, InHand(p1, Spell), mana: 10);
        Check(blind[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "fixture: spell cast with an empty deck switches to Naga mode");
        int handBeforeEmptyNaga = p1.HandZone.Count;
        PlayFromHand(g, p1, InHand(p1, Naga), mana: 10);
        Check(blind[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "Naga mode still switches on an empty deck");
        Check(p1.HandZone.Count == handBeforeEmptyNaga - 1, "an empty deck draws nothing");
    }

    // ------------------------------------------------------------------ WW_400 Snake Eyes

    private static (int First, int Second, int Count, int[] Costs) SnakeEyesRoll(int seed)
    {
        var g = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { "WW_400" }, seed: seed);
        var p1 = g.Player1;
        PlayFromHand(g, p1, InHand(p1, "WW_400"), mana: 10);
        var costs = new List<int>();
        var choice = p1.Choice;
        while (choice != null)
        {
            Check(choice.Choices.Count == 3, "probe seed " + seed + ": each Discover offers three cards");
            var offers = choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
            Check(offers.All(c => c.Cost == offers[0].Cost), "probe seed " + seed + ": every offer in a Discover has the same Cost");
            costs.Add(offers[0].Cost);
            choice = choice.NextChoice;
        }
        Check(costs.Count >= 2, "probe seed " + seed + ": at least the two dice Discover are queued");
        return (costs[0], costs[1], costs.Count, costs.ToArray());
    }

    private static void SnakeEyes()
    {
        const string Snake = "WW_400";
        int doubleSeed = -1, distinctSeed = -1;
        for (int seed = 0; seed < 300 && (doubleSeed < 0 || distinctSeed < 0); seed++)
        {
            var roll = SnakeEyesRoll(seed);
            Check(roll.First >= 1 && roll.First <= 6 && roll.Second >= 1 && roll.Second <= 6, "dice are d6 values");
            if (roll.First == roll.Second)
            {
                Check(roll.Count == 3 && roll.Costs.All(c => c == roll.First), "a double queues a third Discover of the same Cost");
                if (doubleSeed < 0) doubleSeed = seed;
            }
            else
            {
                Check(roll.Count == 2 && roll.Costs[0] == roll.First && roll.Costs[1] == roll.Second,
                    "distinct dice queue exactly two Discovers, in roll order");
                if (distinctSeed < 0) distinctSeed = seed;
            }
        }
        Check(doubleSeed >= 0 && distinctSeed >= 0, "fixture: deterministic seeds found for doubles and distinct dice");

        foreach (var (seed, doubles) in new[] { (doubleSeed, true), (distinctSeed, false) })
        {
            var g = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { Snake }, seed: seed);
            var p1 = g.Player1;
            var p2 = g.Player2;
            int deckBefore = p1.DeckZone.Count;
            int handBefore = p1.HandZone.Count;
            PlayFromHand(g, p1, InHand(p1, Snake), mana: 10);
            Check(p1.HandZone.Count == handBefore - 1 && p1.BoardZone.Single().Card.Id == Snake, "Snake Eyes is in play and opened the Discover chain");
            var choices = new List<Choice>();
            var choice = p1.Choice;
            while (choice != null) { choices.Add(choice); choice = choice.NextChoice; }
            Check(choices.Count == (doubles ? 3 : 2), "seed " + seed + ": " + (doubles ? "doubles queue three Discovers" : "distinct dice queue two Discovers"));
            var offerIds = new List<int[]>();
            var diceCosts = new List<int>();
            foreach (var ch in choices)
            {
                Check(ch.ChoiceType == ChoiceType.GENERAL && ch.ChoiceAction == ChoiceAction.HAND && ch.HistoryDiscoverId != 0,
                    "each die Discover is a semantic three-option hand Discover");
                var offers = ch.Choices.Select(id => g.IdEntityDic[id]).ToArray();
                Check(offers.Length == 3 && offers.Select(o => o.Card.Id).Distinct().Count() == 3, "three distinct cards are offered per die");
                int die = offers[0].Card.Cost;
                Check(die >= 1 && die <= 6 && offers.All(o => o.Card.Cost == die), "all offers have exactly the rolled Cost (" + die + ")");
                Check(offers.All(o => o.Card.Implemented && o.Card.Collectible && WildCatalog.IsConstructed(o.Card.Id)),
                    "offers are implemented, collectible, Wild-admitted cards of that Cost");
                Check(offers.All(o => o.Zone == p1.SetasideZone && o[GameTag.CREATOR] == p1.BoardZone.Single().Id),
                    "the die offers wait set aside with Snake Eyes as creator");
                offerIds.Add(offers.Select(o => o.Id).ToArray());
                diceCosts.Add(die);
            }
            Check(diceCosts[0] >= 1 && diceCosts[0] <= 6 && diceCosts[1] >= 1 && diceCosts[1] <= 6, "two valid d6 results");
            Check(doubles ? diceCosts[0] == diceCosts[1] && diceCosts[2] == diceCosts[0] : diceCosts[0] != diceCosts[1],
                "the Cost sequence matches the dice pattern");

            // Pending chain clone/snapshot: answer in the copy; the original stays pending with no new cards.
            string state = Canonical.State(g);
            var clone = g.CloneExact(history: true);
            var snap = Game.LoadSnapshot(g.SaveSnapshot());
            foreach (var (label, copy) in new[] { ("CloneExact", clone), ("snapshot", snap) })
            {
                var c1 = copy.Player1;
                int needed = choices.Count;
                for (int i = 0; i < needed; i++)
                {
                    Check(c1.Choice != null, label + ": pending die Discover " + (i + 1) + " exists in the copy");
                    Pick(copy, c1, 0);
                }
                Check(c1.Choice == null, label + ": all die Discovers resolve in the copy");
                Check(c1.HandZone.Count == handBefore - 1 + needed, label + ": the copy received one chosen card per Discover (" + needed + ")");
                Check(p1.Choice != null && p1.HandZone.Count == handBefore - 1, label + ": the original game remains pending and has not received a chosen card");
                for (int i = 0; i < needed; i++)
                    Check(c1.HandZone.Any(h => h.Id == offerIds[i][0]), label + ": the copy holds the first offer of Discover " + (i + 1));
            }
            Check(Canonical.State(clone) != state, "the copy's canonical state changed after answering the Discovers");

            int expectedHand = handBefore - 1;
            for (int i = 0; i < choices.Count; i++)
            {
                Check(p1.Choice != null, "original: die Discover " + (i + 1) + " is pending");
                Check(p1.Choice.Choices.SequenceEqual(offerIds[i]), "original: the pending offers are unchanged after the copies were answered");
                Pick(g, p1, 0);
                expectedHand++;
                Check(p1.HandZone.Count == expectedHand, "original: one chosen card entered hand for Discover " + (i + 1));
                var chosen = p1.HandZone.Single(h => h.Id == offerIds[i][0]);
                Check(chosen.Card.Cost == diceCosts[i] && chosen.Cost == diceCosts[i],
                    "original: the chosen card has the rolled Cost (" + diceCosts[i] + ") and enters at printed cost");
                Check(chosen.Zone == p1.HandZone && !TemporaryRules.IsTemporary(chosen), "the chosen card is a normal hand card");
            }
            Check(p1.Choice == null, "original: the whole Discover chain is resolved");
            Check(p1.DeckZone.Count == deckBefore && p1.BoardZone.Any(m => m.Card.Id == Snake), "Snake Eyes stays on the board and no card was drawn from the deck");
            Check(g.HistoryFacts.Query.Discoveries().Count(d => d.ControllerId == p1.Id) == choices.Count,
                "HistoryFacts records one completed Discover per die (including the doubles extra)");
            Check(p2.Hero.Health == 30 && p2.Hero.Damage == 0, "Snake Eyes' Discoveries do not damage the opponent");
        }

        // A printed Rolled token resolves its own Cost-filtered Discover when cast.
        var t = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { "WW_400t3" });
        var t1 = t.Player1;
        var token = InHand(t1, "WW_400t3");
        PlayFromHand(t, t1, token, mana: 10);
        Check(t1.Choice != null && t1.Choice.Choices.Count == 3, "the WW_400t3 token opens a Discover");
        var tokenOffers = t1.Choice.Choices.Select(id => t.IdEntityDic[id]).ToArray();
        Check(tokenOffers.All(o => o.Card.Cost == 3), "Rolled a Three! offers only 3-Cost cards");
        Pick(t, t1, 0);
        Check(t1.HandZone.Any(h => h.Card.Id != "WW_400t3" && h.Cost == 3), "the chosen 3-Cost card enters hand");
    }
}
