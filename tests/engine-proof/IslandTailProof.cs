using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// ISLAND_VACATION tail (`--island-tail-only`): the executable remaining VAC_/WORK_ gaps on top of the integrated
// WildIslandBatch baseline. Official data: facts/violet-hold-2026-09.json overlay + zhCN-258741.json + wiki.gg notes.
//   VAC_431  Under the Sea (畅游海底)          VAC_907  Sleep Under the Stars (星夜露宿) + VAC_907t1..t3
//   WORK_025 Number Cruncher (数据分析狮) + WORK_025a/b + WORK_025ae/be
//   WORK_070 Soul Searching (灵魂检索)         WORK_001 Trust Fall (信任背摔) + WORK_001e/e2
//   VAC_702  Marin the Manager (经理马林) + VAC_702t/t2/t3/t4
internal static partial class IslandTailProof
{
    private const string Yeti = "CS2_182";       // 4/5 vanilla
    private const string Croc = "CS2_120";       // 2/3 vanilla
    private const string Wisp = "CS2_231";       // 1/1 vanilla
    private const string WarGolem = "CS2_186";   // 7/7 vanilla
    private const string ArcaneIntellect = "CS2_023"; // 3-mana Arcane spell, draw 2
    private const string Frostbolt = "CS2_024";  // 2-mana Frost spell, 3 damage

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("island-tail: " + message);
    }

    private static bool NotStandard(Card card) =>
        !StandardSets.CollectibleIds.Contains(card.Id) && !OfflinePoolPolicy.Load().IsStandard(card) &&
        !Cards.StandardSets.Contains(card.Set) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD);

    internal static void Run()
    {
        Registration();
        UnderTheSea();
        SleepUnderTheStars();
        NumberCruncher();
        SoulSearching();
        TrustFall();
        ChillinVoljin();
        Overplanner();
        MarinTheManager();
        Griftah();
        Mixologist();
        Console.WriteLine("PASS island-tail: VAC_431/VAC_907/WORK_025/WORK_070/WORK_001/VAC_957/VAC_444/VAC_702/VAC_959/VAC_523 with tokens and enchantments, "
            + "real deck Discover + 5-Corpse copy, two cross-stat Discovers, Choose Thrice repeated options, "
            + "two-minion stat swap, ordered three-card deck picks, four Marin treasures, seven real + seven phony amulets, "
            + "custom 1-Cost Kazakus-style potion crafting, clone/snapshot/history/canonical state");
    }

    // ------------------------------------------------------------------ fixtures

    private static Game NewGame(CardClass heroClass, string[] playerDeck = null, string[] opponentDeck = null,
        int seed = 31, bool corpses = false)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true,
            EnableCorpses = corpses, Logging = false, FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = heroClass, Player2HeroClass = CardClass.MAGE,
            Player1Deck = (playerDeck ?? Enumerable.Repeat(Yeti, 30)).Select(Cards.FromId).ToList(),
            Player2Deck = (opponentDeck ?? Enumerable.Repeat(Croc, 30)).Select(Cards.FromId).ToList(),
        });
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) { player.HandZone.Remove(card); player.SetasideZone.Add(card); }
            player.BaseMana = 10;
            player.UsedMana = 0;
            player.TemporaryMana = 0;
        }
        return game;
    }

    // Replace the controller's deck with an explicit bottom-to-top list (last entry is the top card).
    private static void SetDeck(Controller owner, params string[] ids)
    {
        foreach (var card in owner.DeckZone.ToArray()) { owner.DeckZone.Remove(card); owner.SetasideZone.Add(card); }
        foreach (var id in ids) owner.DeckZone.Add(Entity.FromCard(owner, Cards.FromId(id)));
    }

    // Answer the single pending decision by option index.
    // No player-facing choice or suspended saved-play effect remains; normal play options are available again.
    private static bool NoChoice(Game game) =>
        game.Player1.Choice == null && game.Player2.Choice == null && !game.Resolution.HasSuspendedEffect;

    private static void Answer(Game game, int optionIndex)
    {
        var pending = game.GetPendingDecisions();
        Check(pending.Count == 1, "exactly one pending decision (got " + pending.Count + ")");
        var view = pending[0];
        Check(optionIndex >= 0 && optionIndex < view.Options.Count, "option index in range");
        Check(game.TryAnswer(new DecisionAnswer(view.Id, view.ControllerId, new[] { view.Options[optionIndex].OptionId }), out var error),
            "decision answer accepted: " + error);
    }

    private static void AnswerCard(Game game, string cardId)
    {
        var pending = game.GetPendingDecisions();
        Check(pending.Count == 1, "exactly one pending decision (got " + pending.Count + ")");
        var view = pending[0];
        var option = view.Options.SingleOrDefault(o => game.IdEntityDic[o.EntityId].Card.Id == cardId);
        Check(option != null, "offered option " + cardId);
        Check(game.TryAnswer(new DecisionAnswer(view.Id, view.ControllerId, new[] { option.OptionId }), out var error),
            "decision answer accepted: " + error);
    }

    // Snapshot restore reproduces the exact canonical PowerHistory of the live game.
    private static bool HistorySame(Game game) =>
        Canonical.History(game) == Canonical.History(Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools));

    // CloneExact / snapshot round trip plus canonical state; history replay equality on snapshot restore as well.
    private static void CloneAndSnapshot(Game game, string label)
    {
        BlackTempleProof.VerifyCloneAndSnapshot(game, label);
        Check(HistorySame(game), label + " history replay");
    }

    private static void CheckIdentity(string id, int cost, CardType type, CardClass cardClass, Rarity rarity, int atk = 0, int health = 0)
    {
        var card = Cards.FromId(id);
        Check(card != null && card.Implemented, id + " is implemented");
        Check(card.Type == type && card.Cost == cost && card.Class == cardClass && card.Rarity == rarity, id + " printed cost/type/class/rarity");
        if (type == CardType.MINION) Check(card.ATK == atk && card.Health == health, id + " printed stats");
        Check((int)card.Set == 1905 && card.Collectible, id + " ISLAND_VACATION collectible printing");
        Check(card.ExcludeFromLegacyRandomPools, id + " excluded from frozen legacy random pools");
        Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(id) && Cards.IsFormatLegal(card, FormatType.FT_WILD) &&
            NotStandard(card), id + " admitted to Wild, illegal in Standard");
    }

    // ------------------------------------------------------------------ registration / admission (official data)

    private static void Registration()
    {
        var collectibles = new (string Id, int Dbf, CardType Type, int Cost, int Atk, int Health, CardClass Class, Rarity Rarity, string Name)[]
        {
            ("VAC_431", 107850, CardType.SPELL, 6, 0, 0, CardClass.MAGE, Rarity.RARE, "Under the Sea"),
            ("VAC_907", 105813, CardType.SPELL, 8, 0, 0, CardClass.DRUID, Rarity.EPIC, "Sleep Under the Stars"),
            ("WORK_025", 110789, CardType.MINION, 4, 2, 1, CardClass.DRUID, Rarity.RARE, "Number Cruncher"),
            ("WORK_070", 111485, CardType.SPELL, 2, 0, 0, CardClass.DEATHKNIGHT, Rarity.COMMON, "Soul Searching"),
            ("WORK_001", 110844, CardType.SPELL, 4, 0, 0, CardClass.PALADIN, Rarity.RARE, "Trust Fall"),
            ("VAC_957", 108887, CardType.MINION, 3, 3, 3, CardClass.PRIEST, Rarity.LEGENDARY, "Chillin' Vol'jin"),
            ("VAC_444", 108431, CardType.MINION, 3, 3, 3, CardClass.NEUTRAL, Rarity.COMMON, "Overplanner"),
            ("VAC_702", 106682, CardType.MINION, 7, 6, 6, CardClass.NEUTRAL, Rarity.LEGENDARY, "Marin the Manager"),
        };
        foreach (var row in collectibles)
        {
            Card card = Cards.FromId(row.Id);
            Check(card != null && card.Implemented && EffectModules.ByDbfId.ContainsKey(row.Dbf), row.Id + " implemented and registered at dbf " + row.Dbf);
            Check(card.AssetId == row.Dbf, row.Id + " DBF " + row.Dbf + " (got " + card.AssetId + ")");
            Check(card.Name == row.Name, row.Id + " official name " + row.Name + " (got " + card.Name + ")");
            Check(card.Type == row.Type && card.Cost == row.Cost && card.ATK == row.Atk && card.Health == row.Health &&
                card.Class == row.Class && card.Rarity == row.Rarity && card.Collectible && (int)card.Set == 1905, row.Id + " printed row");
            Check(card.ExcludeFromLegacyRandomPools, row.Id + " kept out of the frozen legacy random pools");
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(row.Id) && Cards.IsFormatLegal(card, FormatType.FT_WILD) &&
                NotStandard(card), row.Id + " is Wild constructed-legal, admitted and not Standard-legal");
            Check(card[GameTag.ELITE] == 0 || card.Rarity == Rarity.LEGENDARY, row.Id + " elite/legendary consistency");
        }

        var tokens = new (string Id, int Dbf, CardType Type, int Cost, int Atk, int Health, CardClass Class, Rarity Rarity, string Name)[]
        {
            ("VAC_907t1", 111996, CardType.SPELL, 8, 0, 0, CardClass.DRUID, Rarity.EPIC, "Cat Constellation"),
            ("VAC_907t2", 111997, CardType.SPELL, 8, 0, 0, CardClass.DRUID, Rarity.EPIC, "Bear Constellation"),
            ("VAC_907t3", 111998, CardType.SPELL, 8, 0, 0, CardClass.DRUID, Rarity.EPIC, "Moonkin Constellation"),
            ("WORK_025a", 110790, CardType.SPELL, 4, 0, 0, CardClass.DRUID, Rarity.INVALID, "Aggressive Projections"),
            ("WORK_025b", 110792, CardType.SPELL, 4, 0, 0, CardClass.DRUID, Rarity.INVALID, "Conservative Forecast"),
            ("VAC_702t", 114400, CardType.SPELL, 3, 0, 0, CardClass.NEUTRAL, Rarity.INVALID, "Zarog's Crown"),
            ("VAC_702t2", 114402, CardType.SPELL, 3, 0, 0, CardClass.NEUTRAL, Rarity.INVALID, "Tolin's Goblet"),
            ("VAC_702t3", 114403, CardType.SPELL, 3, 0, 0, CardClass.NEUTRAL, Rarity.INVALID, "Wondrous Wand"),
            ("VAC_702t4", 114404, CardType.MINION, 3, 6, 6, CardClass.NEUTRAL, Rarity.INVALID, "Golden Kobold"),
        };
        foreach (var row in tokens)
        {
            Card token = Cards.FromId(row.Id);
            Check(token != null && token.Implemented && EffectModules.ByDbfId.ContainsKey(row.Dbf) && token.AssetId == row.Dbf,
                row.Id + " token registered at dbf " + row.Dbf);
            Check(token.Name == row.Name && token.Type == row.Type && token.Cost == row.Cost && token.Class == row.Class &&
                token.Rarity == row.Rarity && !token.Collectible && (int)token.Set == 1905, row.Id + " official token row");
            if (row.Type == CardType.MINION) Check(token.ATK == row.Atk && token.Health == row.Health, row.Id + " printed token stats");
            Check(token.ExcludeFromLegacyRandomPools && NotStandard(token) && !WildCatalog.IsConstructed(row.Id), row.Id + " token pool isolation");
        }

        var enchants = new (string Id, int Dbf, CardClass Class, string Name)[]
        {
            ("WORK_025ae", 110791, CardClass.DRUID, "Aggressive Projections"),
            ("WORK_025be", 110793, CardClass.DRUID, "Conservative Forecast"),
            ("WORK_001e", 110845, CardClass.NEUTRAL, "Reassured"),
            ("WORK_001e2", 110851, CardClass.PALADIN, "Trusting"),
            ("VAC_957e", 116212, CardClass.NEUTRAL, "Spirit Swap"),
        };
        foreach (var row in enchants)
        {
            Card actor = Cards.FromId(row.Id);
            Check(actor != null && actor.Implemented && EffectModules.ByDbfId.ContainsKey(row.Dbf) && actor.AssetId == row.Dbf,
                row.Id + " enchantment registered at dbf " + row.Dbf);
            Check(actor.Type == CardType.ENCHANTMENT && actor.Class == row.Class && actor.Name == row.Name && !actor.Collectible &&
                (int)actor.Set == 1905 && actor.ExcludeFromLegacyRandomPools && NotStandard(actor), row.Id + " official enchantment row");
        }

        // Official rows: keywords, schools and runes from facts overlay + zhCN.
        Check(Cards.FromId("VAC_431").Name == "Under the Sea" && Cards.FromId("VAC_431")[GameTag.SPELL_SCHOOL] == 0,
            "VAC_431 Under the Sea physical-school spell row");
        Check(Cards.FromId("VAC_907").Name == "Sleep Under the Stars" && Cards.FromId("VAC_907")[GameTag.SPELL_SCHOOL] == 1,
            "VAC_907 Sleep Under the Stars Arcane spell row");
        foreach (string id in new[] { "VAC_907t1", "VAC_907t2", "VAC_907t3" })
            Check(Cards.FromId(id)[GameTag.SPELL_SCHOOL] == 1, id + " Arcane option token");
        Check(Cards.FromId("WORK_025").Name == "Number Cruncher" && Cards.FromId("WORK_025").IsRace(Race.BEAST) &&
            Cards.FromId("WORK_025")[GameTag.RUSH] == 1 && Cards.FromId("WORK_025")[GameTag.TAUNT] == 1,
            "WORK_025 2/1 Rush Taunt Beast");
        Check(Cards.FromId("WORK_070").Name == "Soul Searching" && Cards.FromId("WORK_070")[GameTag.SPELL_SCHOOL] == 6 &&
            Cards.FromId("WORK_070")[GameTag.COST_UNHOLY] == 2 && Cards.FromId("WORK_070")[GameTag.DISCOVER] == 1 &&
            Cards.FromId("WORK_070")[GameTag.CORPSE_SPENDER] == 1 && Cards.FromId("WORK_070")[GameTag.USE_DISCOVER_VISUALS] == 1,
            "WORK_070 Shadow 2-Unholy Discover corpse-spender row");
        Check(Cards.FromId("WORK_001").Name == "Trust Fall" && Cards.FromId("WORK_001")[GameTag.DISCOVER] == 1 &&
            Cards.FromId("WORK_001")[GameTag.USE_DISCOVER_VISUALS] == 1 && Cards.FromId("WORK_001e").Class == CardClass.NEUTRAL &&
            Cards.FromId("WORK_001e2").Class == CardClass.PALADIN, "WORK_001 Discover spell and printed actor classes");
        Check(Cards.FromId("VAC_957").Name == "Chillin' Vol'jin" && Cards.FromId("VAC_957")[GameTag.BATTLECRY] == 1 &&
            Cards.FromId("VAC_957e").Name == "Spirit Swap" && Cards.FromId("VAC_957e").Type == CardType.ENCHANTMENT,
            "VAC_957 Battlecry body and VAC_957e Spirit Swap actor");
        Check(Cards.FromId("VAC_444").Name == "Overplanner" && Cards.FromId("VAC_444")[GameTag.BATTLECRY] == 1,
            "VAC_444 Overplanner Battlecry body");
        Check(Cards.FromId("VAC_702").Name == "Marin the Manager" && Cards.FromId("VAC_702").IsRace(Race.PIRATE) &&
            Cards.FromId("VAC_702")[GameTag.BATTLECRY] == 1, "VAC_702 Pirate Battlecry body");
        Check(Cards.FromId("VAC_702t").Name == "Zarog's Crown" && Cards.FromId("VAC_702t")[GameTag.DISCOVER] == 1 &&
            Cards.FromId("VAC_702t4").Name == "Golden Kobold" && Cards.FromId("VAC_702t4")[GameTag.TAUNT] == 1 &&
            Cards.FromId("VAC_702t4")[GameTag.BATTLECRY] == 1, "VAC_702t/t4 printed treasure mechanics");
    }

    // ------------------------------------------------------------------ VAC_431 Under the Sea

    private static void UnderTheSea()
    {
        CheckIdentity("VAC_431", 6, CardType.SPELL, CardClass.MAGE, Rarity.RARE);
        Check(Cards.FromId("VAC_431").Name == "Under the Sea", "VAC_431 official name");

        // Only one eligible spell: the second VAC_431 copy in the deck is "this card" and is skipped.
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        SetDeck(p, Yeti, ArcaneIntellect, Yeti, "VAC_431", Yeti);
        var arcane = p.DeckZone.Single(c => c.Card.Id == ArcaneIntellect);
        Core2026Proof.Play(g, p, "VAC_431");
        g.DeathProcessingAndAuraUpdate();
        Check(p.UsedMana == 6, "VAC_431 costs 6 Mana");
        Check(p.HandZone.Count == 1 && ReferenceEquals(p.HandZone[0], arcane), "draws the only eligible other spell as the actual deck card");
        Check(p.DeckZone.Count == 4 && p.DeckZone.Any(c => c.Card.Id == "VAC_431"), "a second copy of Under the Sea stays in the deck");
        var summoned = p.BoardZone.SingleOrDefault(m => m.Card.Type == CardType.MINION);
        Check(summoned != null && summoned.Card.Cost == 3 && summoned.Card.Collectible && summoned.Card.Implemented &&
            WildCatalog.IsConstructed(summoned.Card.Id), "summons one implemented collectible 3-Cost minion matching the drawn spell's Cost");
        Check(summoned.Controller == p && summoned.Zone == p.BoardZone, "the minion is summoned for the caster");
        Check(g.HistoryFacts.Query.Casts().Any(f => f.DbfId == 107850 && f.Outcome == HistoryCastOutcome.Completed),
            "history records the completed Under the Sea cast");
        Check(g.HistoryFacts.Query.Plays().Any(f => f.DbfId == 107850),
            "history records Under the Sea as the played card");

        // Two eligible spells of different Costs: exactly one is drawn and the minion matches its Cost.
        var g2 = NewGame(CardClass.MAGE, seed: 43);
        var q = g2.Player1;
        SetDeck(q, Yeti, Frostbolt, Croc, ArcaneIntellect, WarGolem);
        Core2026Proof.Play(g2, q, "VAC_431");
        g2.DeathProcessingAndAuraUpdate();
        var drawn2 = q.HandZone.SingleOrDefault(c => c.Card.Type == CardType.SPELL);
        Check(drawn2 != null && (drawn2.Card.Id == Frostbolt || drawn2.Card.Id == ArcaneIntellect), "draws one of the two eligible spells");
        var minion2 = q.BoardZone.SingleOrDefault(m => m.Card.Type == CardType.MINION);
        Check(minion2 != null && minion2.Card.Cost == drawn2.Cost && minion2.Card.Cost == (drawn2.Card.Id == Frostbolt ? 2 : 3),
            "the summoned minion's Cost equals the drawn spell's Cost (" + drawn2.Card.Id + ")");
        Check(q.DeckZone.Count == 4 && q.DeckZone.Count(c => c.Card.Type == CardType.SPELL) == 1, "only the drawn spell left the deck");

        // No eligible spell: only VAC_431 copies and minions in the deck -> no draw, no summon, no random roll.
        var g3 = NewGame(CardClass.MAGE);
        var r = g3.Player1;
        SetDeck(r, Yeti, "VAC_431", Croc, "VAC_431", Yeti);
        Core2026Proof.Play(g3, r, "VAC_431");
        g3.DeathProcessingAndAuraUpdate();
        Check(r.HandZone.Count == 0 && r.BoardZone.Count == 0 && r.DeckZone.Count == 5, "only-this-card deck: nothing drawn or summoned");
        Check(r.DeckZone.All(c => c.Card.Id == Yeti || c.Card.Id == Croc || c.Card.Id == "VAC_431"), "the deck is untouched");

        // Empty deck: nothing happens.
        var g4 = NewGame(CardClass.MAGE);
        var s = g4.Player1;
        SetDeck(s);
        Core2026Proof.Play(g4, s, "VAC_431");
        g4.DeathProcessingAndAuraUpdate();
        Check(s.HandZone.Count == 0 && s.BoardZone.Count == 0 && s.DeckZone.Count == 0, "empty deck: nothing drawn or summoned");

        // Full board: the spell still draws, but no additional minion can be summoned.
        var g5 = NewGame(CardClass.MAGE);
        var t = g5.Player1;
        SetDeck(t, Yeti, ArcaneIntellect, Croc);
        for (int i = 0; i < 7; i++) Core2026Proof.Summon(t, Yeti);
        Core2026Proof.Play(g5, t, "VAC_431");
        g5.DeathProcessingAndAuraUpdate();
        Check(t.HandZone.Count == 1 && t.HandZone[0].Card.Id == ArcaneIntellect, "full board: the eligible spell is still drawn");
        Check(t.BoardZone.Count == 7 && t.BoardZone.All(m => m.Card.Id == Yeti), "full board: no eighth minion is summoned");
        Check(t.DeckZone.Count == 2, "full board: the other two deck cards remain");

        // Clone / snapshot / history: same spell drawn and same Cost minion summoned in every branch.
        var g6 = NewGame(CardClass.MAGE, seed: 47);
        var u = g6.Player1;
        SetDeck(u, Yeti, Frostbolt, Croc, ArcaneIntellect, WarGolem);
        Core2026Proof.Add(u, "VAC_431");
        BlackTempleProof.VerifyCloneAndSnapshot(g6, "VAC_431 Under the Sea before play", branch =>
        {
            var bp = branch.Player1;
            var card = bp.HandZone.Single(c => c.Card.Id == "VAC_431");
            Core2026Proof.PlayEntity(branch, bp, card);
            branch.DeathProcessingAndAuraUpdate();
            var drawn = bp.HandZone.SingleOrDefault(c => c.Card.Type == CardType.SPELL);
            var minion = bp.BoardZone.SingleOrDefault(m => m.Card.Type == CardType.MINION);
            Check(drawn != null && minion != null && minion.Card.Cost == drawn.Cost, "clone/restore: drawn spell and matching minion");
        });
        Check(HistorySame(g6), "VAC_431 history replay on the clone");
    }

    // ------------------------------------------------------------------ VAC_907 Sleep Under the Stars

    private static void SleepUnderTheStars()
    {
        CheckIdentity("VAC_907", 8, CardType.SPELL, CardClass.DRUID, Rarity.EPIC);
        Check(Cards.FromId("VAC_907").Name == "Sleep Under the Stars", "VAC_907 official name");

        var deck = new[] { Yeti, Croc, WarGolem, Wisp, Yeti, Croc, WarGolem, Wisp };

        // Draw 2 three times: every choice resolves before the next and the same option may repeat.
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        SetDeck(p, deck);
        var order = p.DeckZone.Select(c => c.Id).ToArray(); // bottom -> top
        var spell = Core2026Proof.Play(g, p, "VAC_907");
        Check(p.UsedMana == 8, "VAC_907 costs 8 Mana");
        for (int stage = 0; stage < 3; stage++)
        {
            var view = g.GetPendingDecisions().Single();
            Check(view.ControllerId == p.Id && view.SourceId == spell.Id,
                "choice " + stage + " belongs to the caster and the resolving spell");
            Check(view.Options.Select(o => g.IdEntityDic[o.EntityId].Card.Id).SequenceEqual(new[] { "VAC_907t1", "VAC_907t2", "VAC_907t3" }),
                "choice " + stage + " offers the three printed constellation options in order");
            Answer(g, 0);
            if (stage < 2) Check(p.Choice != null && g.Resolution.HasSuspendedEffect && g.GetPendingDecisions().Count == 1,
                "after choice " + stage + " the next saved-play choice is pending");
            else Check(NoChoice(g), "after the third choice the saved-play recipe is complete");
            Check(p.HandZone.Count == 2 * (stage + 1), "choice " + stage + " drew two cards");
        }
        Check(p.HandZone.Count == 6 && p.HandZone.Select(c => c.Id).SequenceEqual(order.Skip(2).Reverse()),
            "three Draw 2 choices drew the top six cards in exact order");
        Check(p.DeckZone.Count == 2, "two cards remain in the deck");
        Check(p.Hero.Armor == 0 && p.UsedMana == 8, "Draw 2 does not gain Armor or refresh Mana");
        Check(p.Choice == null && !g.Resolution.HasSuspendedEffect, "three choices complete the saved-play recipe");
        Check(HistorySame(g), "VAC_907 history replay on the clone");

        // Gain 5 Armor; Refresh 3 Mana Crystals; Refresh again: 8 used -> 5 -> 2; armor stacks.
        var g2 = NewGame(CardClass.DRUID);
        var q = g2.Player1;
        SetDeck(q, deck);
        Core2026Proof.Play(g2, q, "VAC_907");
        Check(q.UsedMana == 8 && q.Hero.Armor == 0, "fixture: 8 Mana used before the choices");
        Answer(g2, 1);
        Check(q.Hero.Armor == 5 && q.UsedMana == 8 && q.HandZone.Count == 0, "Gain 5 Armor: +5 Armor, no draw, no refresh");
        Answer(g2, 2);
        Check(q.UsedMana == 5 && q.Hero.Armor == 5, "Refresh 3 Mana Crystals restores exactly 3 used Crystals");
        Answer(g2, 2);
        Check(q.UsedMana == 2 && q.Hero.Armor == 5 && NoChoice(g2), "second Refresh restores 3 more (8 -> 2)");
        Check(q.DeckZone.Count == deck.Length, "no cards were drawn by Armor/Refresh choices");

        // Refresh clamps at zero; mixed options combine independently. Clone/snapshot/history while suspended.
        var g3 = NewGame(CardClass.DRUID, seed: 53);
        var r = g3.Player1;
        SetDeck(r, deck);
        Core2026Proof.Play(g3, r, "VAC_907");
        Answer(g3, 0); // Draw 2
        Check(r.HandZone.Count == 2 && g3.GetPendingDecisions().Count == 1, "one choice resolved, two pending");
        BlackTempleProof.VerifyCloneAndSnapshot(g3, "VAC_907 mid Choose Thrice with two choices left", branch => Answer(branch, 1));
        Check(r.Hero.Armor == 5 && r.HandZone.Count == 2 && g3.GetPendingDecisions().Count == 1,
            "after the second choice (Armor) the clone/restore branches match: 5 Armor and one pending choice");
        Check(HistorySame(g3), "VAC_907 suspended history replay");
        Answer(g3, 2); // Refresh 3: 8 -> 5
        Check(r.UsedMana == 5 && r.Hero.Armor == 5 && r.HandZone.Count == 2, "mixed Draw 2 / Armor / Refresh resolves independently");
        Check(NoChoice(g3) && r.Choice == null && !g3.Resolution.HasSuspendedEffect, "mixed recipe completed");

        var g4 = NewGame(CardClass.DRUID);
        var s = g4.Player1;
        SetDeck(s, deck);
        Core2026Proof.Play(g4, s, "VAC_907");
        Answer(g4, 2);
        Answer(g4, 2);
        Answer(g4, 2);
        Check(s.UsedMana == 0 && s.Hero.Armor == 0 && s.HandZone.Count == 0 && s.DeckZone.Count == deck.Length,
            "three Refresh choices clamp used Mana at zero");
        Check(HistorySame(g4), "VAC_907 completed history replay");
        Check(g4.HistoryFacts.Query.Casts().Any(f => f.DbfId == 105813 && f.Outcome == HistoryCastOutcome.Completed),
            "history records the completed Sleep Under the Stars cast");
    }

    // ------------------------------------------------------------------ WORK_025 Number Cruncher

    private static void NumberCruncher()
    {
        CheckIdentity("WORK_025", 4, CardType.MINION, CardClass.DRUID, Rarity.RARE, 2, 1);
        Check(Cards.FromId("WORK_025").Name == "Number Cruncher", "WORK_025 official name");

        // +2 Attack three times: 2/1 -> 8/1 with three printed actors.
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WORK_025");
        var body = p.BoardZone.OfType<Minion>().Single(m => m.Card.Id == "WORK_025");
        Check(body.AttackDamage == 2 && body.Health == 1 && body.IsRace(Race.BEAST) && body.HasTaunt && body.IsRush,
            "Number Cruncher enters as a 2/1 Beast with Rush and Taunt");
        for (int stage = 0; stage < 3; stage++)
        {
            var view = g.GetPendingDecisions().Single();
            Check(view.ControllerId == p.Id && view.SourceId == body.Id, "choice " + stage + " belongs to the played Number Cruncher");
            Check(view.Options.Select(o => g.IdEntityDic[o.EntityId].Card.Id).SequenceEqual(new[] { "WORK_025a", "WORK_025b" }),
                "choice " + stage + " offers Aggressive Projections then Conservative Forecast");
            // The opponent cannot answer the caster's choice; the rejected answer does not consume the decision.
            Check(!g.TryAnswer(new DecisionAnswer(view.Id, g.Player2.Id, new[] { view.Options[0].OptionId }), out _),
                "opponent cannot answer the caster's Number Cruncher choice");
            Answer(g, 0);
            Check(body.AttackDamage == 2 + 2 * (stage + 1) && body.Health == 1, "after Attack choice " + stage + " stats are +2 Attack");
        }
        Check(p.UsedMana == 4 && body.AttackDamage == 8 && body.Health == 1, "three Attack choices make the Number Cruncher 8/1");
        Check(body.AppliedEnchantments != null && body.AppliedEnchantments.Count(e => e.Card.Id == "WORK_025ae") == 3 &&
            body.AppliedEnchantments.All(e => e.Card.Id != "WORK_025be"), "three WORK_025ae actors, no WORK_025be actor");
        Check(NoChoice(g) && p.Choice == null && !g.Resolution.HasSuspendedEffect, "three choices completed");
        Check(g.HistoryFacts.Query.Plays().Any(f => f.DbfId == 110789),
            "history records Number Cruncher as the played card");
        Check(HistorySame(g), "WORK_025 history replay on the clone");

        // +2 Health three times: 2/1 -> 2/7 with three printed actors.
        var g2 = NewGame(CardClass.DRUID, seed: 37);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "WORK_025");
        var body2 = q.BoardZone.OfType<Minion>().Single(m => m.Card.Id == "WORK_025");
        Answer(g2, 1);
        Answer(g2, 1);
        Answer(g2, 1);
        Check(body2.AttackDamage == 2 && body2.Health == 7, "three Health choices make the Number Cruncher 2/7");
        Check(body2.AppliedEnchantments.Count(e => e.Card.Id == "WORK_025be") == 3 &&
            body2.AppliedEnchantments.All(e => e.Card.Id != "WORK_025ae"), "three WORK_025be actors, no WORK_025ae actor");

        // Mixed: Attack, Health, Attack -> +4/+2 -> 6/3. Clone/snapshot/history while suspended between choices.
        var g3 = NewGame(CardClass.DRUID, seed: 41);
        var r = g3.Player1;
        Core2026Proof.Play(g3, r, "WORK_025");
        var body3 = r.BoardZone.OfType<Minion>().Single(m => m.Card.Id == "WORK_025");
        Answer(g3, 0);
        Check(body3.AttackDamage == 4 && body3.Health == 1, "first Attack choice: 4/1");
        BlackTempleProof.VerifyCloneAndSnapshot(g3, "WORK_025 suspended with two choices left", branch => Answer(branch, 1));
        Check(body3.AttackDamage == 4 && body3.Health == 3 && g3.GetPendingDecisions().Count == 1,
            "clone/restore branches answered Health identically: 4/3 with one pending choice");
        Check(HistorySame(g3), "WORK_025 suspended history replay");
        Answer(g3, 0);
        Check(body3.AttackDamage == 6 && body3.Health == 3, "Attack / Health / Attack choices make the Number Cruncher 6/3");
        Check(body3.AppliedEnchantments.Count(e => e.Card.Id == "WORK_025ae") == 2 &&
            body3.AppliedEnchantments.Count(e => e.Card.Id == "WORK_025be") == 1, "two Attack actors and one Health actor");
        Check(NoChoice(g3) && r.Choice == null && !g3.Resolution.HasSuspendedEffect, "mixed recipe completed");
    }

    // ------------------------------------------------------------------ WORK_070 Soul Searching

    private static void SoulSearching()
    {
        CheckIdentity("WORK_070", 2, CardType.SPELL, CardClass.DEATHKNIGHT, Rarity.COMMON);
        Check(Cards.FromId("WORK_070").Name == "Soul Searching", "WORK_070 official name");

        // Seven Corpses: Discover a real card from the deck, copy it to hand, spend 5 and add a second copy.
        var g = NewGame(CardClass.DEATHKNIGHT, corpses: true);
        var p = g.Player1;
        string[] deck = { Yeti, Croc, WarGolem, Wisp, ArcaneIntellect };
        SetDeck(p, deck);
        var originals = p.DeckZone.ToArray();
        CorpseRules.Gain(p, 7);
        Check(CorpseRules.Available(p) == 7, "fixture: 7 Corpses available");
        Core2026Proof.Play(g, p, "WORK_070");
        g.DeathProcessingAndAuraUpdate();
        Check(p.UsedMana == 2, "Soul Searching costs 2 Mana");
        var view = g.GetPendingDecisions().Single();
        Check(view.ControllerId == p.Id, "the Discover belongs to the caster");
        Check(p.Choice != null && p.Choice.HistoryDiscoverId != 0, "Soul Searching opens a semantic Discover");
        Check(view.Options.Count == 3, "three distinct deck cards are offered");
        var offers = view.Options.Select(o => g.IdEntityDic[o.EntityId].Card).ToArray();
        Check(offers.Select(c => c.Id).Distinct().Count() == 3 && offers.All(c => originals.Any(d => d.Card.Id == c.Id)),
            "offers are three distinct cards actually in the deck");
        int chosenOfferEntity = view.Options[0].EntityId;
        string chosenId = offers[0].Id;
        Answer(g, 0);
        g.DeathProcessingAndAuraUpdate();
        Check(NoChoice(g) && p.Choice == null && !g.Resolution.HasSuspendedEffect, "the single Discover resolved");
        var hand = p.HandZone.ToArray();
        Check(hand.Length == 2 && hand.All(c => c.Card.Id == chosenId), "two copies of the chosen card enter hand (Discover copy + 5-Corpse copy)");
        Check(hand.All(c => c.Id != chosenOfferEntity), "the hand cards are generated copies, not the offer proxy");
        Check(p.DeckZone.Count == 5 && p.DeckZone.Any(c => c.Card.Id == chosenId) &&
            originals.All(o => p.DeckZone.Any(d => ReferenceEquals(d, o))), "the original chosen card stays in the deck");
        Check(hand[0].Id != hand[1].Id, "the two copies are independent entities");
        Check(CorpseRules.Available(p) == 2, "exactly 5 Corpses were spent (7 -> 2)");
        Check(g.HistoryFacts.Query.CorpsesSpent().Any(f => f.Amount == 5 && f.SourceControllerId == p.Id),
            "history records the 5-Corpse spend");
        Check(g.HistoryFacts.Query.Plays().Any(f => f.DbfId == 111485),
            "history records Soul Searching as the played card");
        Check(HistorySame(g), "WORK_070 history replay on the clone");

        // Exactly 5 Corpses: still copied, leaving 0.
        var g2 = NewGame(CardClass.DEATHKNIGHT, corpses: true, seed: 37);
        var q = g2.Player1;
        SetDeck(q, deck);
        CorpseRules.Gain(q, 5);
        Core2026Proof.Play(g2, q, "WORK_070");
        string chosen2 = g2.IdEntityDic[g2.GetPendingDecisions().Single().Options[0].EntityId].Card.Id;
        Answer(g2, 0);
        Check(q.HandZone.Count == 2 && q.HandZone.All(c => c.Card.Id == chosen2) && CorpseRules.Available(q) == 0,
            "exactly 5 Corpses: second copy still generated and all 5 spent");

        // Four Corpses: only the Discover copy; nothing is spent.
        var g3 = NewGame(CardClass.DEATHKNIGHT, corpses: true, seed: 41);
        var r = g3.Player1;
        SetDeck(r, deck);
        CorpseRules.Gain(r, 4);
        Core2026Proof.Play(g3, r, "WORK_070");
        string chosen3 = g3.IdEntityDic[g3.GetPendingDecisions().Single().Options[0].EntityId].Card.Id;
        Answer(g3, 0);
        Check(r.HandZone.Count == 1 && r.HandZone[0].Card.Id == chosen3, "4 Corpses: only the Discover copy enters hand");
        Check(CorpseRules.Available(r) == 4 && !g3.HistoryFacts.Query.CorpsesSpent().Any(f => f.SourceControllerId == r.Id),
            "4 Corpses: nothing is spent and no CorpseSpent fact exists");
        Check(r.DeckZone.Count == 5, "the original stays in the deck without corpses");

        // Zero Corpses: same as under the threshold.
        var g4 = NewGame(CardClass.DEATHKNIGHT, corpses: true);
        var s = g4.Player1;
        SetDeck(s, deck);
        Core2026Proof.Play(g4, s, "WORK_070");
        Answer(g4, 0);
        Check(s.HandZone.Count == 1 && s.HandZone[0].Card.Type != CardType.INVALID && CorpseRules.Available(s) == 0 &&
            s.DeckZone.Count == 5, "0 Corpses: one Discover copy, original kept, nothing spent");

        // Empty deck: the Discover has no candidates; the spell resolves without a choice, draw or spend.
        var g5 = NewGame(CardClass.DEATHKNIGHT, corpses: true);
        var t = g5.Player1;
        SetDeck(t);
        CorpseRules.Gain(t, 6);
        Core2026Proof.Play(g5, t, "WORK_070");
        g5.DeathProcessingAndAuraUpdate();
        Check(NoChoice(g5) && t.Choice == null && !g5.Resolution.HasSuspendedEffect, "empty deck: no pending decision");
        Check(t.HandZone.Count == 0 && t.DeckZone.Count == 0 && CorpseRules.Available(t) == 6, "empty deck: nothing copied and no Corpses spent");

        // Full hand after the Discover copy: the second copy cannot be added, so the 5 Corpses are not spent.
        var g6 = NewGame(CardClass.DEATHKNIGHT, corpses: true);
        var u = g6.Player1;
        SetDeck(u, deck);
        for (int i = 0; i < 9; i++) Core2026Proof.Add(u, Croc);
        CorpseRules.Gain(u, 7);
        Check(u.HandZone.Count == 9, "fixture: nine cards in hand before playing Soul Searching");
        Core2026Proof.Play(g6, u, "WORK_070");
        string chosen6 = g6.IdEntityDic[g6.GetPendingDecisions().Single().Options[0].EntityId].Card.Id;
        Answer(g6, 0);
        Check(u.HandZone.Count == 10, "full hand: the Discover copy fills the hand to 10");
        Check(u.HandZone.Count(c => c.Card.Id == chosen6) == 1, "full hand: only one copy entered");
        Check(CorpseRules.Available(u) == 7 && !g6.HistoryFacts.Query.CorpsesSpent().Any(f => f.SourceControllerId == u.Id),
            "full hand: the 5 Corpses are left unspent");

        // Clone / snapshot / history with a pending deck Discover.
        var g7 = NewGame(CardClass.DEATHKNIGHT, corpses: true, seed: 59);
        var v = g7.Player1;
        SetDeck(v, deck);
        CorpseRules.Gain(v, 7);
        Core2026Proof.Play(g7, v, "WORK_070");
        string chosen7 = g7.IdEntityDic[g7.GetPendingDecisions().Single().Options[0].EntityId].Card.Id;
        BlackTempleProof.VerifyCloneAndSnapshot(g7, "WORK_070 pending deck Discover", branch => Answer(branch, 0));
        Check(v.HandZone.Count == 2 && v.HandZone.All(c => c.Card.Id == chosen7) && CorpseRules.Available(v) == 2 &&
            v.DeckZone.Count == 5, "clone/restore: two copies, 2 Corpses left, original kept");
        Check(HistorySame(g7), "WORK_070 pending history replay");
    }

    // ------------------------------------------------------------------ WORK_001 Trust Fall

    private static void TrustFall()
    {
        CheckIdentity("WORK_001", 4, CardType.SPELL, CardClass.PALADIN, Rarity.RARE);
        Check(Cards.FromId("WORK_001").Name == "Trust Fall", "WORK_001 official name");

        // Normal: two sequential three-offer Discovers over minions costing (5) or less; stats are added crosswise.
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WORK_001");
        Check(p.UsedMana == 4, "Trust Fall costs 4 Mana");
        var firstView = g.GetPendingDecisions().Single();
        Check(firstView.ControllerId == p.Id && firstView.Options.Count == 3, "first Discover offers three options");
        var firstOffers = firstView.Options.Select(o => g.IdEntityDic[o.EntityId]).ToArray();
        Check(firstOffers.All(m => m.Card.Type == CardType.MINION && m.Card.Collectible && m.Card.Implemented &&
            m.Card.Cost >= 0 && m.Card.Cost <= 5 && WildCatalog.IsConstructed(m.Card.Id)), "every first offer is an implemented collectible minion costing (5) or less");
        Check(firstOffers.Select(m => m.Card.Id).Distinct().Count() == 3, "three distinct first offers");
        int firstEntityId = firstOffers[0].Id;
        Card firstCard = firstOffers[0].Card;
        Answer(g, 0);
        Check(p.HandZone.Count == 0 && g.GetPendingDecisions().Count == 1, "after the first pick the hand is still empty and a second Discover is pending");
        var secondView = g.GetPendingDecisions().Single();
        Check(secondView.ControllerId == p.Id && secondView.Options.Count == 3, "second Discover offers three options");
        var secondOffers = secondView.Options.Select(o => g.IdEntityDic[o.EntityId]).ToArray();
        Check(secondOffers.All(m => m.Card.Type == CardType.MINION && m.Card.Collectible && m.Card.Implemented &&
            m.Card.Cost >= 0 && m.Card.Cost <= 5 && WildCatalog.IsConstructed(m.Card.Id)), "every second offer is an implemented collectible minion costing (5) or less");
        Check(secondOffers.Select(m => m.Card.Id).Distinct().Count() == 3, "three distinct second offers");
        int secondEntityId = secondOffers[1].Id;
        Card secondCard = secondOffers[1].Card;
        Answer(g, 1);
        g.DeathProcessingAndAuraUpdate();
        Check(NoChoice(g) && p.Choice == null && !g.Resolution.HasSuspendedEffect, "both Discovers resolved");
        Check(p.HandZone.Count == 2, "both chosen minions enter hand");
        var first = p.HandZone.OfType<Minion>().SingleOrDefault(m => m.Id == firstEntityId);
        var second = p.HandZone.OfType<Minion>().SingleOrDefault(m => m.Id == secondEntityId);
        Check(first != null && second != null && first.Card.Id == firstCard.Id && second.Card.Id == secondCard.Id,
            "the delivered cards are the two chosen offers, in the caster's hand");
        int sumAttack = firstCard.ATK + secondCard.ATK, sumHealth = firstCard.Health + secondCard.Health;
        Check(first.AttackDamage == sumAttack && first.Health == sumHealth, "first chosen minion gained the second's Attack and Health (added, not set)");
        Check(second.AttackDamage == sumAttack && second.Health == sumHealth, "second chosen minion gained the first's Attack and Health (added, not set)");
        Check(first.AppliedEnchantments != null && first.AppliedEnchantments.Count(e => e.Card.Id == "WORK_001e") == 1 &&
            first.AppliedEnchantments.All(e => e.Card.Id != "WORK_001e2"), "first minion carries WORK_001e Reassured");
        Check(second.AppliedEnchantments != null && second.AppliedEnchantments.Count(e => e.Card.Id == "WORK_001e2") == 1 &&
            second.AppliedEnchantments.All(e => e.Card.Id != "WORK_001e"), "second minion carries WORK_001e2 Trusting");
        Check(g.HistoryFacts.Query.Plays().Any(f => f.DbfId == 110844),
            "history records Trust Fall as the played card");
        Check(HistorySame(g), "WORK_001 history replay on the clone");

        // The actors really are +other-stats additions: with a same-card pair (X + X) the result is 2X, and choosing
        // the same card id twice is allowed as two independent offers.
        var g2 = NewGame(CardClass.PALADIN, seed: 67);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "WORK_001");
        var v1 = g2.GetPendingDecisions().Single();
        var o1 = v1.Options.Select(o => g2.IdEntityDic[o.EntityId]).ToArray();
        Card c1 = o1[2].Card; int e1 = o1[2].Id;
        Answer(g2, 2);
        var v2 = g2.GetPendingDecisions().Single();
        var o2 = v2.Options.Select(o => g2.IdEntityDic[o.EntityId]).ToArray();
        Card c2 = o2[0].Card; int e2 = o2[0].Id;
        Answer(g2, 0);
        var m1 = q.HandZone.OfType<Minion>().Single(m => m.Id == e1);
        var m2 = q.HandZone.OfType<Minion>().Single(m => m.Id == e2);
        Check(m1.AttackDamage == c1.ATK + c2.ATK && m1.Health == c1.Health + c2.Health &&
            m2.AttackDamage == c1.ATK + c2.ATK && m2.Health == c1.Health + c2.Health,
            "different picks (" + c1.Id + " and " + c2.Id + "): both minions end with the summed Attack/Health");

        // Clone / snapshot / history with pending Discover choices (first and second).
        var g3 = NewGame(CardClass.PALADIN, seed: 71);
        var r = g3.Player1;
        Core2026Proof.Play(g3, r, "WORK_001");
        int firstClonedEntity = g3.GetPendingDecisions().Single().Options[0].EntityId;
        string firstClonedId = g3.IdEntityDic[firstClonedEntity].Card.Id;
        BlackTempleProof.VerifyCloneAndSnapshot(g3, "WORK_001 pending first Discover", branch => Answer(branch, 0));
        Check(g3.GetPendingDecisions().Count == 1 && r.HandZone.Count == 0, "clone/restore: first pick recorded, second Discover pending");
        int secondClonedEntity = g3.GetPendingDecisions().Single().Options[0].EntityId;
        string secondClonedId = g3.IdEntityDic[secondClonedEntity].Card.Id;
        BlackTempleProof.VerifyCloneAndSnapshot(g3, "WORK_001 pending second Discover", branch => Answer(branch, 0));
        Check(r.HandZone.Count == 2, "clone/restore: both chosen minions delivered to hand");
        var cm1 = r.HandZone.OfType<Minion>().Single(m => m.Id == firstClonedEntity);
        var cm2 = r.HandZone.OfType<Minion>().Single(m => m.Id == secondClonedEntity);
        Check(cm1.Card.Id == firstClonedId && cm2.Card.Id == secondClonedId, "clone/restore: delivered identities match each choice");
        int expA = Cards.FromId(firstClonedId).ATK + Cards.FromId(secondClonedId).ATK;
        int expH = Cards.FromId(firstClonedId).Health + Cards.FromId(secondClonedId).Health;
        Check(cm1.AttackDamage == expA && cm1.Health == expH && cm2.AttackDamage == expA && cm2.Health == expH,
            "clone/restore: cross-stat additions identical in every branch");
        Check(HistorySame(g3), "WORK_001 history replay on the clone");
    }

    // ------------------------------------------------------------------ VAC_957 Chillin' Vol'jin

    private static void ChillinVoljin()
    {
        CheckIdentity("VAC_957", 3, CardType.MINION, CardClass.PRIEST, Rarity.LEGENDARY, 3, 3);
        Check(Cards.FromId("VAC_957").Name == "Chillin' Vol'jin" && Cards.FromId("VAC_957")[GameTag.BATTLECRY] == 1,
            "VAC_957 official Battlecry body");
        Check(Cards.FromId("VAC_957e").Name == "Spirit Swap" && Cards.FromId("VAC_957e").Type == CardType.ENCHANTMENT,
            "VAC_957e Spirit Swap actor");

        // Four other minions on both sides: both picks come from all living minions, heroes excluded, first pick
        // excluded from the second choice, and only the two chosen minions exchange Attack and Health.
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var ownYeti = Core2026Proof.Summon(p, Yeti);          // 4/5
        var ownCroc = Core2026Proof.Summon(p, Croc);          // 2/3
        var enemyGolem = Core2026Proof.Summon(p.Opponent, WarGolem); // 7/7
        var enemyWisp = Core2026Proof.Summon(p.Opponent, Wisp);      // 1/1
        Core2026Proof.Play(g, p, "VAC_957");
        g.DeathProcessingAndAuraUpdate();
        var body = p.BoardZone.OfType<Minion>().Single(m => m.Card.Id == "VAC_957");
        Check(body.AttackDamage == 3 && body.Health == 3, "Chillin' Vol'jin enters as a 3/3");
        var view = g.GetPendingDecisions().Single();
        Check(view.ControllerId == p.Id && view.SourceId == body.Id && view.Options.Count == 5, "first choice belongs to Vol'jin and offers all five living minions");
        Check(view.Options.Select(o => o.EntityId).OrderBy(x => x)
                .SequenceEqual(new[] { ownYeti.Id, ownCroc.Id, enemyGolem.Id, enemyWisp.Id, body.Id }.OrderBy(x => x)),
            "first choice offers every minion on both sides (and never a hero)");
        AnswerCard(g, Yeti);
        Check(p.Choice != null && g.Resolution.HasSuspendedEffect && g.GetPendingDecisions().Count == 1, "after the first pick the second selection is pending");
        var second = g.GetPendingDecisions().Single();
        Check(second.Options.Count == 4 && second.Options.All(o => o.EntityId != ownYeti.Id), "second choice excludes the first picked minion");
        Check(second.Options.Select(o => o.EntityId).OrderBy(x => x)
                .SequenceEqual(new[] { ownCroc.Id, enemyGolem.Id, enemyWisp.Id, body.Id }.OrderBy(x => x)),
            "second choice offers the four remaining living minions");
        AnswerCard(g, WarGolem);
        g.DeathProcessingAndAuraUpdate();
        Check(NoChoice(g), "both Vol'jin choices resolved");
        Check(ownYeti.AttackDamage == 7 && ownYeti.Health == 7, "the friendly Yeti took the enemy War Golem's 7/7 stats");
        Check(enemyGolem.AttackDamage == 4 && enemyGolem.Health == 5, "the enemy War Golem took the Yeti's 4/5 stats");
        Check(ownCroc.AttackDamage == 2 && ownCroc.Health == 3 && enemyWisp.AttackDamage == 1 && enemyWisp.Health == 1 &&
            body.AttackDamage == 3 && body.Health == 3, "unselected minions keep their printed stats");
        Check(ownYeti.Controller == p && enemyGolem.Controller == p.Opponent, "control of both minions is unchanged");
        Check(ownYeti.AppliedEnchantments != null && ownYeti.AppliedEnchantments.Count(e => e.Card.Id == "VAC_957e") == 1 &&
            enemyGolem.AppliedEnchantments != null && enemyGolem.AppliedEnchantments.Count(e => e.Card.Id == "VAC_957e") == 1,
            "both swapped minions carry one VAC_957e Spirit Swap actor");
        Check(ownCroc.AppliedEnchantments == null || ownCroc.AppliedEnchantments.All(e => e.Card.Id != "VAC_957e") &&
            enemyWisp.AppliedEnchantments == null || enemyWisp.AppliedEnchantments.All(e => e.Card.Id != "VAC_957e"),
            "unselected minions carry no Spirit Swap actor");
        Check(g.HistoryFacts.Query.Plays().Any(f => f.DbfId == 108887), "history records Chillin' Vol'jin as the played card");
        Check(HistorySame(g), "VAC_957 history replay on snapshot restore");

        // Only Vol'jin on the board: the first choice offers only itself, then there is no second minion to pick.
        var g2 = NewGame(CardClass.PRIEST, seed: 103);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "VAC_957");
        var body2 = q.BoardZone.OfType<Minion>().Single(m => m.Card.Id == "VAC_957");
        var loneView = g2.GetPendingDecisions().Single();
        Check(loneView.Options.Count == 1 && loneView.Options[0].EntityId == body2.Id,
            "with only Vol'jin on the board the first choice offers only Vol'jin itself");
        Answer(g2, 0);
        Check(NoChoice(g2), "without a second minion the recipe ends without a second choice");
        Check(body2.AttackDamage == 3 && body2.Health == 3 &&
            (body2.AppliedEnchantments == null || body2.AppliedEnchantments.All(e => e.Card.Id != "VAC_957e")),
            "a single minion is never swapped with itself");

        // Clone / snapshot / history with the second minion choice pending.
        var g3 = NewGame(CardClass.PRIEST, seed: 107);
        var r = g3.Player1;
        var a = Core2026Proof.Summon(r, Yeti);
        var b = Core2026Proof.Summon(r.Opponent, Croc);
        Core2026Proof.Play(g3, r, "VAC_957");
        AnswerCard(g3, Yeti);
        Check(g3.GetPendingDecisions().Count == 1 && g3.Resolution.HasSuspendedEffect, "clone fixture: the second minion choice is pending");
        BlackTempleProof.VerifyCloneAndSnapshot(g3, "VAC_957 pending second minion choice", branch => AnswerCard(branch, Croc));
        Check(a.AttackDamage == 2 && a.Health == 3 && b.AttackDamage == 4 && b.Health == 5,
            "clone/restore: both minions swapped stats identically in every branch");
        Check(HistorySame(g3), "VAC_957 pending history replay on snapshot restore");
    }

    // ------------------------------------------------------------------ VAC_444 Overplanner

    private static void Overplanner()
    {
        CheckIdentity("VAC_444", 3, CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 3, 3);
        Check(Cards.FromId("VAC_444").Name == "Overplanner" && Cards.FromId("VAC_444")[GameTag.BATTLECRY] == 1,
            "VAC_444 official Battlecry body");

        // Six-card deck: three sequential three-card looks; first pick ends on top, then second, then third.
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        SetDeck(p, Yeti, Croc, WarGolem, Wisp, ArcaneIntellect, Frostbolt);
        var originals = p.DeckZone.ToArray();
        Core2026Proof.Play(g, p, "VAC_444");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Any(m => m.Card.Id == "VAC_444" && m.AttackDamage == 3 && m.Health == 3), "Overplanner enters as a 3/3");
        var picked = new List<string>();
        for (int round = 0; round < 3; round++)
        {
            var view = g.GetPendingDecisions().Single();
            Check(view.ControllerId == p.Id, "deck choice " + round + " belongs to the caster");
            Check(p.Choice != null && p.Choice.HistoryDiscoverId == 0, "deck choice " + round + " is a look-and-pick, not a Discover");
            var offers = view.Options.Select(o => g.IdEntityDic[o.EntityId].Card).ToArray();
            Check(view.Options.Count == 3 && offers.Select(c => c.Id).Distinct().Count() == 3, "round " + round + " offers three distinct cards");
            Check(offers.All(c => p.DeckZone.Any(d => d.Card.Id == c.Id)), "round " + round + " offers only cards still in the deck");
            Check(offers.All(c => !picked.Contains(c.Id)), "round " + round + " never offers an earlier pick");
            string chosenId = offers[round].Id;
            picked.Add(chosenId);
            Answer(g, round);
            if (round < 2) Check(p.DeckZone.Count == 5 - round, "after round " + round + " the picked card is set aside in the deck count");
            else Check(p.DeckZone.Count == 6, "after round 2 the three picked cards are placed back on top");
        }
        Check(NoChoice(g), "three deck picks complete the Battlecry");
        Check(p.DeckZone.Count == 6, "all six deck cards are back in the deck");
        var topOrder = p.DeckZone.Skip(3).Select(c => c.Card.Id).ToArray();
        Check(topOrder.SequenceEqual(new[] { picked[2], picked[1], picked[0] }),
            "deck bottom-to-top tail is third, second, first: the first pick is on top");
        Check(p.DeckZone.Take(3).Select(c => c.Card.Id).OrderBy(x => x).SequenceEqual(
            originals.Select(c => c.Card.Id).Where(id => !picked.Contains(id)).OrderBy(x => x)), "the three unpicked cards keep their relative order beneath the pick");
        var d1 = Generic.Draw(p);
        var d2 = Generic.Draw(p);
        var d3 = Generic.Draw(p);
        Check(d1.Card.Id == picked[0] && d2.Card.Id == picked[1] && d3.Card.Id == picked[2],
            "drawing the next three cards yields the first pick, then the second, then the third");
        Check(ReferenceEquals(d1, originals.Single(o => o.Card.Id == picked[0])) &&
            ReferenceEquals(d2, originals.Single(o => o.Card.Id == picked[1])) &&
            ReferenceEquals(d3, originals.Single(o => o.Card.Id == picked[2])), "the actual physical deck cards are placed on top in order");
        Check(p.DeckZone.Count == 3 && p.DeckZone.All(c => !picked.Contains(c.Card.Id)), "the remaining three cards stay in the deck");
        Check(g.HistoryFacts.Query.Plays().Any(f => f.DbfId == 108431), "history records Overplanner as the played card");
        Check(HistorySame(g), "VAC_444 history replay on snapshot restore");

        // Two-card deck: round one offers both, round two offers the remaining card, then both return in pick order.
        var g2 = NewGame(CardClass.MAGE, seed: 109);
        var q = g2.Player1;
        SetDeck(q, Yeti, Croc);
        Core2026Proof.Play(g2, q, "VAC_444");
        var v1 = g2.GetPendingDecisions().Single();
        Check(v1.Options.Count == 2, "two-card deck: round one offers both cards");
        string pick1 = g2.IdEntityDic[v1.Options[0].EntityId].Card.Id;
        string remain = g2.IdEntityDic[v1.Options[1].EntityId].Card.Id;
        Answer(g2, 0);
        var v2 = g2.GetPendingDecisions().Single();
        Check(v2.Options.Count == 1 && g2.IdEntityDic[v2.Options[0].EntityId].Card.Id == remain, "two-card deck: round two offers only the remaining card");
        Answer(g2, 0);
        g2.DeathProcessingAndAuraUpdate();
        Check(NoChoice(g2) && q.DeckZone.Count == 2, "two-card deck: recipe completes with both cards back in the deck");
        Check(Generic.Draw(q).Card.Id == pick1 && Generic.Draw(q).Card.Id == remain, "two-card deck: first pick on top, remaining card beneath");

        // One-card deck: a single pick, then the recipe ends without further choices; the card returns to the deck.
        var g3 = NewGame(CardClass.MAGE, seed: 113);
        var r = g3.Player1;
        SetDeck(r, Yeti);
        var only = r.DeckZone[0];
        Core2026Proof.Play(g3, r, "VAC_444");
        var v3 = g3.GetPendingDecisions().Single();
        Check(v3.Options.Count == 1 && g3.IdEntityDic[v3.Options[0].EntityId].Card.Id == Yeti, "one-card deck: only that card is offered");
        Answer(g3, 0);
        Check(NoChoice(g3), "one-card deck: no further choice is opened and the recipe completes");
        Check(r.DeckZone.Count == 1 && ReferenceEquals(r.DeckZone[0], only), "one-card deck: the same physical card is put back on top");

        // Empty deck: no choice at all, no crash, deck stays empty.
        var g4 = NewGame(CardClass.MAGE);
        var s = g4.Player1;
        SetDeck(s);
        Core2026Proof.Play(g4, s, "VAC_444");
        g4.DeathProcessingAndAuraUpdate();
        Check(NoChoice(g4) && s.DeckZone.Count == 0 && s.BoardZone.Any(m => m.Card.Id == "VAC_444"), "empty deck: Overplanner resolves without a choice");

        // Clone / snapshot / history with the second and third deck picks pending.
        var g5 = NewGame(CardClass.MAGE, seed: 127);
        var t = g5.Player1;
        SetDeck(t, Yeti, Croc, WarGolem, Wisp, ArcaneIntellect, Frostbolt);
        Core2026Proof.Play(g5, t, "VAC_444");
        string c0 = g5.IdEntityDic[g5.GetPendingDecisions().Single().Options[0].EntityId].Card.Id;
        Answer(g5, 0);
        string c1 = g5.IdEntityDic[g5.GetPendingDecisions().Single().Options[1].EntityId].Card.Id;
        Check(g5.GetPendingDecisions().Count == 1 && g5.Resolution.HasSuspendedEffect, "clone fixture: second deck pick pending");
        BlackTempleProof.VerifyCloneAndSnapshot(g5, "VAC_444 pending second deck pick", branch => Answer(branch, 1));
        string c2 = g5.IdEntityDic[g5.GetPendingDecisions().Single().Options[2].EntityId].Card.Id;
        Check(g5.GetPendingDecisions().Count == 1 && g5.Resolution.HasSuspendedEffect, "after the second pick the third deck pick is pending");
        BlackTempleProof.VerifyCloneAndSnapshot(g5, "VAC_444 pending third deck pick", branch => Answer(branch, 2));
        Check(NoChoice(g5) && t.DeckZone.Count == 6, "clone/restore: three picks complete with every card back in the deck");
        Check(Generic.Draw(t).Card.Id == c0 && Generic.Draw(t).Card.Id == c1 && Generic.Draw(t).Card.Id == c2,
            "clone/restore: the three picks sit on top in the same order");
        Check(HistorySame(g5), "VAC_444 pending history replay on snapshot restore");
    }

    // ------------------------------------------------------------------ VAC_702 Marin the Manager

    private static void MarinTheManager()
    {
        CheckIdentity("VAC_702", 7, CardType.MINION, CardClass.NEUTRAL, Rarity.LEGENDARY, 6, 6);
        Check(Cards.FromId("VAC_702").Name == "Marin the Manager", "VAC_702 official name");
        string[] treasures = { "VAC_702t", "VAC_702t2", "VAC_702t3", "VAC_702t4" };

        // Every one of the four options: the chosen treasure enters hand, the other three are shuffled into the deck.
        for (int pick = 0; pick < 4; pick++)
        {
            var g = NewGame(CardClass.MAGE, seed: 79 + pick);
            var p = g.Player1;
            SetDeck(p, Yeti, Croc, WarGolem);
            Core2026Proof.Play(g, p, "VAC_702");
            g.DeathProcessingAndAuraUpdate();
            var view = g.GetPendingDecisions().Single();
            Check(view.ControllerId == p.Id, "Marin's choice belongs to the caster");
            Check(view.Options.Select(o => g.IdEntityDic[o.EntityId].Card.Id).SequenceEqual(treasures),
                "Marin offers the four printed treasures in order");
            Check(p.BoardZone.Any(m => m.Card.Id == "VAC_702" && m.AttackDamage == 6 && m.Health == 6 && m.IsRace(Race.PIRATE)),
                "Marin enters as a 6/6 Pirate");
            Answer(g, pick);
            g.DeathProcessingAndAuraUpdate();
            Check(NoChoice(g) && p.Choice == null && !g.Resolution.HasSuspendedEffect, "Marin's choice resolved");
            Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == treasures[pick] && p.HandZone[0].Cost == 3,
                "the chosen treasure " + treasures[pick] + " enters hand");
            var shuffled = p.DeckZone.Where(c => c.Card.Id.StartsWith("VAC_702t")).Select(c => c.Card.Id).OrderBy(x => x).ToArray();
            var expected = treasures.Where(x => x != treasures[pick]).OrderBy(x => x).ToArray();
            Check(shuffled.SequenceEqual(expected), "the other three treasures are shuffled into the deck (pick " + pick + ")");
            Check(p.DeckZone.Count == 6 && p.DeckZone.Count(c => c.Card.Id == Yeti || c.Card.Id == Croc || c.Card.Id == WarGolem) == 3,
                "the original three deck cards remain alongside the three shuffled treasures");
            Check(p.HandZone.Concat(p.DeckZone).All(c => c.Card.Id != treasures[pick] || c == p.HandZone[0] || p.DeckZone.Count(d => d.Card.Id == treasures[pick]) == 0),
                "the chosen treasure is not also shuffled into the deck");
        }

        // History: Marin's play is recorded.
        var gh = NewGame(CardClass.MAGE);
        var ph = gh.Player1;
        Core2026Proof.Play(gh, ph, "VAC_702");
        Answer(gh, 0);
        Check(gh.HistoryFacts.Query.Plays().Any(f => f.DbfId == 106682),
            "history records Marin the Manager as the played card");
        Check(HistorySame(gh), "VAC_702 history replay on the clone");

        // Clone / snapshot / history with Marin's four-option choice pending.
        var gc = NewGame(CardClass.MAGE, seed: 83);
        var pc = gc.Player1;
        SetDeck(pc, Yeti, Croc);
        Core2026Proof.Play(gc, pc, "VAC_702");
        BlackTempleProof.VerifyCloneAndSnapshot(gc, "VAC_702 pending treasure choice", branch => Answer(branch, 2));
        Check(pc.HandZone.Count == 1 && pc.HandZone[0].Card.Id == "VAC_702t3" && pc.DeckZone.Count(c => c.Card.Id.StartsWith("VAC_702t")) == 3,
            "clone/restore: Wondrous Wand chosen, other three treasures shuffled into deck");
        Check(HistorySame(gc), "VAC_702 pending history replay");

        // ---- VAC_702t Zarog's Crown: Discover a Legendary minion; summon two copies of it.
        var gz = NewGame(CardClass.MAGE);
        var pz = gz.Player1;
        SetDeck(pz, Yeti, Croc);
        Core2026Proof.Play(gz, pz, "VAC_702t");
        var zv = gz.GetPendingDecisions().Single();
        Check(zv.ControllerId == pz.Id && zv.Options.Count == 3, "Zarog's Crown opens a three-offer Discover");
        var zOffers = zv.Options.Select(o => gz.IdEntityDic[o.EntityId].Card).ToArray();
        Check(zOffers.All(c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY && c.Collectible && c.Implemented &&
            WildCatalog.IsConstructed(c.Id)), "every Zarog's Crown offer is an implemented collectible Wild-legal Legendary minion");
        Check(zOffers.Select(c => c.Id).Distinct().Count() == 3, "three distinct Legendary minion offers");
        string zChosenId = zOffers[1].Id;
        Answer(gz, 1);
        gz.DeathProcessingAndAuraUpdate();
        Check(NoChoice(gz) && pz.Choice == null, "Zarog's Crown Discover resolved");
        var zCopies = pz.BoardZone.Where(m => m.Card.Id == zChosenId).ToArray();
        Check(zCopies.Length == 2 && zCopies.All(m => m.Controller == pz && m.Zone == pz.BoardZone),
            "Zarog's Crown summons two copies of the chosen Legendary minion (" + zChosenId + ")");
        Check(zCopies[0].Id != zCopies[1].Id && pz.HandZone.Count == 0, "the two copies are independent and nothing enters hand");
        Check(HistorySame(gz), "VAC_702t history replay on the clone");

        // Six minions already in play: only one board slot, so only one copy is summoned.
        var gz2 = NewGame(CardClass.MAGE);
        var pz2 = gz2.Player1;
        for (int i = 0; i < 6; i++) Core2026Proof.Summon(pz2, Yeti);
        Core2026Proof.Play(gz2, pz2, "VAC_702t");
        string zChosen2 = gz2.IdEntityDic[gz2.GetPendingDecisions().Single().Options[0].EntityId].Card.Id;
        Answer(gz2, 0);
        gz2.DeathProcessingAndAuraUpdate();
        Check(pz2.BoardZone.Count == 7 && pz2.BoardZone.Count(m => m.Card.Id == zChosen2) == 1,
            "Zarog's Crown respects board capacity: one slot left summons one copy");

        // Clone / snapshot with Zarog's Crown's Discover pending.
        var gz3 = NewGame(CardClass.MAGE, seed: 89);
        var pz3 = gz3.Player1;
        Core2026Proof.Play(gz3, pz3, "VAC_702t");
        string zChosen3 = gz3.IdEntityDic[gz3.GetPendingDecisions().Single().Options[0].EntityId].Card.Id;
        BlackTempleProof.VerifyCloneAndSnapshot(gz3, "VAC_702t pending Discover", branch => Answer(branch, 0));
        Check(pz3.BoardZone.Count(m => m.Card.Id == zChosen3) == 2, "clone/restore: two copies summoned identically");
        Check(HistorySame(gz3), "VAC_702t pending history replay");

        // ---- VAC_702t2 Tolin's Goblet: Draw a card. Fill your hand with copies of it.
        var gt = NewGame(CardClass.MAGE);
        var pt = gt.Player1;
        SetDeck(pt, WarGolem, Croc, Yeti); // top card is Yeti
        Core2026Proof.Add(pt, Croc);
        Core2026Proof.Add(pt, Wisp);
        var top = pt.DeckZone.Last();
        Check(top.Card.Id == Yeti, "fixture: top card is a Yeti");
        Core2026Proof.Play(gt, pt, "VAC_702t2");
        gt.DeathProcessingAndAuraUpdate();
        Check(pt.HandZone.Count == 10, "Tolin's Goblet fills the hand to ten cards");
        Check(pt.HandZone.Any(c => ReferenceEquals(c, top)), "the drawn card is the actual top deck card");
        Check(pt.HandZone.Count(c => c.Card.Id == Yeti) == 8, "the drawn Yeti plus seven copies fill the hand (8 Yetis)");
        Check(pt.HandZone.Count(c => c.Card.Id == Yeti && !ReferenceEquals(c, top)) == 7 &&
            pt.HandZone.Count(c => c.Card.Id == Yeti && c.Id != top.Id) == 7, "seven independent copies of the drawn Yeti");
        Check(pt.HandZone.Count(c => c.Card.Id == Croc) == 1 && pt.HandZone.Count(c => c.Card.Id == Wisp) == 1, "the other hand cards are unchanged");
        Check(pt.DeckZone.Count == 2 && pt.DeckZone.All(c => c.Card.Id == WarGolem || c.Card.Id == Croc), "only the drawn card left the deck");
        Check(NoChoice(gt), "Tolin's Goblet opens no choice");
        Check(HistorySame(gt), "VAC_702t2 history replay on the clone");

        // Empty deck: no card is drawn and no copies are created.
        var gt2 = NewGame(CardClass.MAGE);
        var pt2 = gt2.Player1;
        SetDeck(pt2);
        Core2026Proof.Add(pt2, Yeti);
        Core2026Proof.Play(gt2, pt2, "VAC_702t2");
        gt2.DeathProcessingAndAuraUpdate();
        Check(pt2.HandZone.Count == 1 && pt2.HandZone[0].Card.Id == Yeti && pt2.DeckZone.Count == 0,
            "empty deck: Tolin's Goblet draws nothing and creates no copies");

        // Hand with one slot left: the drawn card fills it and no copies fit.
        var gt3 = NewGame(CardClass.MAGE);
        var pt3 = gt3.Player1;
        SetDeck(pt3, Croc, Yeti);
        for (int i = 0; i < 9; i++) Core2026Proof.Add(pt3, Croc);
        Core2026Proof.Play(gt3, pt3, "VAC_702t2");
        gt3.DeathProcessingAndAuraUpdate();
        Check(pt3.HandZone.Count == 10 && pt3.HandZone.Count(c => c.Card.Id == Yeti) == 1 && pt3.HandZone.Count(c => c.Card.Id == Croc) == 9,
            "hand with one free slot: only the drawn Yeti is added, no copies");

        // Clone / snapshot: Goblet's fill runs identically in every branch.
        var gt4 = NewGame(CardClass.MAGE, seed: 97);
        var pt4 = gt4.Player1;
        SetDeck(pt4, WarGolem, Croc, Yeti);
        Core2026Proof.Add(pt4, "VAC_702t2");
        BlackTempleProof.VerifyCloneAndSnapshot(gt4, "VAC_702t2 Tolin's Goblet before play", branch =>
        {
            var bp = branch.Player1;
            Core2026Proof.PlayEntity(branch, bp, bp.HandZone.Single(c => c.Card.Id == "VAC_702t2"));
            branch.DeathProcessingAndAuraUpdate();
            Check(bp.HandZone.Count == 10 && bp.HandZone.All(c => c.Card.Id == Yeti), "clone/restore: Goblet filled the hand with Yeti copies");
        });

        // ---- VAC_702t3 Wondrous Wand: Draw 3 cards. Set their Cost to (1).
        var gw = NewGame(CardClass.MAGE);
        var pw = gw.Player1;
        SetDeck(pw, WarGolem, Yeti, Croc, Wisp, ArcaneIntellect); // top: Arcane Intellect, then Wisp, Croc
        Core2026Proof.Play(gw, pw, "VAC_702t3");
        gw.DeathProcessingAndAuraUpdate();
        var wandHand = pw.HandZone.ToArray();
        Check(wandHand.Length == 3, "Wondrous Wand draws three cards");
        Check(wandHand.Select(c => c.Card.Id).OrderBy(x => x).SequenceEqual(new[] { ArcaneIntellect, Croc, Wisp }.OrderBy(x => x)),
            "the top three cards were drawn (Arcane Intellect, Wisp, Croc)");
        Check(wandHand.All(c => c.Cost == 1), "all three drawn cards now cost (1)");
        Check(wandHand.Single(c => c.Card.Id == Croc).Card.Cost == 2 && wandHand.Single(c => c.Card.Id == ArcaneIntellect).Card.Cost == 3,
            "the printed Costs were 2 and 3: the reduction is a real Cost change");
        Check(pw.DeckZone.Count == 2 && NoChoice(gw), "two cards remain in the deck and no choice opened");
        var ai = pw.HandZone.Single(c => c.Card.Id == ArcaneIntellect);
        Core2026Proof.PlayEntity(gw, pw, ai);
        gw.DeathProcessingAndAuraUpdate();
        Check(pw.UsedMana == 1 && pw.HandZone.Count == 4 && pw.HandZone.Any(c => c.Card.Id == WarGolem),
            "the drawn Arcane Intellect is really played for 1 Mana and draws two more cards");
        Check(HistorySame(gw), "VAC_702t3 history replay on the clone");

        // Empty deck: nothing drawn, nothing crashes.
        var gw2 = NewGame(CardClass.MAGE);
        var pw2 = gw2.Player1;
        SetDeck(pw2);
        Core2026Proof.Play(gw2, pw2, "VAC_702t3");
        gw2.DeathProcessingAndAuraUpdate();
        Check(pw2.HandZone.Count == 0 && pw2.DeckZone.Count == 0 && NoChoice(gw2),
            "empty deck: Wondrous Wand draws nothing");

        var gw3 = NewGame(CardClass.MAGE, seed: 101);
        var pw3 = gw3.Player1;
        SetDeck(pw3, WarGolem, Yeti, Croc, Wisp, ArcaneIntellect);
        Core2026Proof.Add(pw3, "VAC_702t3");
        BlackTempleProof.VerifyCloneAndSnapshot(gw3, "VAC_702t3 Wondrous Wand before play", branch =>
        {
            var bp = branch.Player1;
            Core2026Proof.PlayEntity(branch, bp, bp.HandZone.Single(c => c.Card.Id == "VAC_702t3"));
            branch.DeathProcessingAndAuraUpdate();
            Check(bp.HandZone.Count == 3 && bp.HandZone.All(c => c.Cost == 1), "clone/restore: Wand draws three 1-Cost cards");
        });

        // ---- VAC_702t4 Golden Kobold: 3-mana 6/6 Taunt; Battlecry: Replace your hand with Legendary minions.
        //      They cost (1) less.
        var gk = NewGame(CardClass.MAGE);
        var pk = gk.Player1;
        SetDeck(pk, Yeti);
        for (int i = 0; i < 5; i++) Core2026Proof.Add(pk, Croc);
        Core2026Proof.Play(gk, pk, "VAC_702t4");
        gk.DeathProcessingAndAuraUpdate();
        var kobold = pk.BoardZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == "VAC_702t4");
        Check(kobold != null && kobold.AttackDamage == 6 && kobold.Health == 6 && kobold.HasTaunt, "Golden Kobold enters as a 6/6 Taunt");
        Check(pk.HandZone.Count == 10, "Golden Kobold fills the replaced hand to ten cards");
        Check(pk.HandZone.All(c => c.Card.Type == CardType.MINION && c.Card.Rarity == Rarity.LEGENDARY && c.Card.Collectible &&
            c.Card.Implemented && WildCatalog.IsConstructed(c.Card.Id)), "every replacement card is an implemented collectible Legendary minion");
        Check(pk.HandZone.All(c => c.Cost == Math.Max(0, c.Card.Cost - 1)), "every generated Legendary minion costs (1) less");
        Check(pk.HandZone.All(c => c.Id != kobold.Id), "Golden Kobold itself is not in hand");
        Check(pk.GraveyardZone.Count(c => c.Card.Id == Croc) == 5, "the five replaced Crocs went to the graveyard");
        Check(pk.DeckZone.Count == 1 && pk.DeckZone[0].Card.Id == Yeti, "the deck is untouched by the hand replacement");
        Check(NoChoice(gk) && gk.HistoryFacts.Query.Plays().Any(f => f.DbfId == 114404),
            "history records Golden Kobold as the played card");
        Check(HistorySame(gk), "VAC_702t4 history replay on the clone");

        // Empty hand on play: fills all ten slots with Legendary minions costing (1) less.
        var gk2 = NewGame(CardClass.MAGE);
        var pk2 = gk2.Player1;
        SetDeck(pk2, Yeti);
        Core2026Proof.Play(gk2, pk2, "VAC_702t4");
        gk2.DeathProcessingAndAuraUpdate();
        // Some Legendary minions carry their own adaptive/alternate in-hand cost rule (e.g. JAM_030 settles to 1),
        // so the Kobold's -1 is an upper bound rather than an exact equality for every generated card.
        Check(pk2.HandZone.Count == 10 && pk2.HandZone.All(c => c.Card.Rarity == Rarity.LEGENDARY && c.Card.Type == CardType.MINION &&
            c.Cost <= Math.Max(0, c.Card.Cost - 1)), "empty hand: Golden Kobold still generates a full hand of discounted Legendary minions");
        Check(pk2.DeckZone.Count == 1, "empty-hand Golden Kobold leaves the deck untouched");

        var gk3 = NewGame(CardClass.MAGE, seed: 107);
        var pk3 = gk3.Player1;
        SetDeck(pk3, Yeti);
        Core2026Proof.Add(pk3, "VAC_702t4");
        BlackTempleProof.VerifyCloneAndSnapshot(gk3, "VAC_702t4 Golden Kobold before play", branch =>
        {
            var bp = branch.Player1;
            Core2026Proof.PlayEntity(branch, bp, bp.HandZone.Single(c => c.Card.Id == "VAC_702t4"));
            branch.DeathProcessingAndAuraUpdate();
            Check(bp.HandZone.Count == 10 && bp.HandZone.All(c => c.Card.Rarity == Rarity.LEGENDARY && c.Card.Type == CardType.MINION &&
                c.Cost <= Math.Max(0, c.Card.Cost - 1)), "clone/restore: Golden Kobold generated the same full discounted Legendary hand");
        });
    }
}
