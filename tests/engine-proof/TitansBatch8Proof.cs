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
using static Core2026Proof;

// TITANS eighth collectible batch (WildTitansBatchH): the two in-hand Seedling growers on the shared HandProgressRules
// owner-turn-end counter. TTN_950 Forest Seedlings (1-mana Druid Common: Summon two 1/1 Saplings; blossoms in 2 turns)
// and TTN_930 Frost Lotus Seedling (3-mana Druid Rare Nature: Draw 1 card, gain 5 Armor; blossoms in 3 turns), their
// grown spell tokens TTN_950t3 Forest Blossoms / TTN_930t Frost Lotus Blossom and the 1/1 Sapling token.
internal static class TitansBatch8Proof
{
    private const int Titans = 1858;
    private const string Yeti = "CS2_182";
    private const string Sapling = "TTN_950t"; // 1/1 Druid token, dbf 97585
    private const string Treant = "TTN_950t2";  // 2/2 Druid token, dbf 99806 (WildTitansBatch)
    private const string ForestSeedlings = "TTN_950";
    private const string ForestBlossoms = "TTN_950t3";
    private const string FrostLotusSeedling = "TTN_930";
    private const string FrostLotusBlossom = "TTN_930t";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "titans-seedlings: " + message);

    [GroupProof("titans-seedlings")]
    internal static void Run()
    {
        var cases = new (string Name, Action Run)[]
        {
            ("Registration", Registration),
            ("TTN_950 Forest Seedlings / TTN_950t3 Forest Blossoms", ForestSeedlingsGrowth),
            ("TTN_930 Frost Lotus Seedling / TTN_930t Frost Lotus Blossom", FrostLotusGrowth),
            ("Clone and snapshot of in-hand growth", CloneAndSnapshot)
        };
        var failures = new List<string>();
        foreach (var test in cases)
        {
            try { test.Run(); }
            catch (Exception e) { failures.Add(test.Name + ": " + e); }
        }
        if (failures.Count > 0)
        {
            foreach (string failure in failures) Console.WriteLine("FAIL titans-seedlings " + failure);
            throw new Exception("titans-seedlings: " + failures.Count + " scenario(s) failed");
        }
        Console.WriteLine("PASS titans-seedlings: TTN_950 Forest Seedlings / TTN_950t3 Forest Blossoms and TTN_930 Frost Lotus Seedling / "
            + "TTN_930t Frost Lotus Blossom (+1/1 Sapling token) registered and proven (immediate summon/draw+Armor, printed 2/3-turn "
            + "in-hand blossom counter advanced only at the controller's turn ends, grown spells' Treant summon and draw 2 + Armor 10, "
            + "exact clone and saved snapshot continue the countdown and upgrade; old cards unchanged)");
    }

    // ---------------------------------------------------------------- fixtures

    private static Game NewGame(int seed = 1, CardClass p1 = CardClass.DRUID, CardClass p2 = CardClass.MAGE)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1, RandomSeed = seed, Shuffle = false, SkipMulligan = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, Player1HeroClass = p1, Player2HeroClass = p2, EnableCorpses = true,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList()
        });
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            player.BaseMana = 10;
            player.UsedMana = 0;
            player.TemporaryMana = 0;
        }
        return game;
    }

    private static IPlayable Hand(Game g, int id) => g.IdEntityDic[id];

    private static void PlayHand(Game g, Controller p, IPlayable card)
    {
        p.BaseMana = Math.Max(p.BaseMana, 10);
        p.UsedMana = 0;
        p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id && t.Target == null);
        Check(task != null, "legal play missing for " + card.Card.Id);
        Check(g.Process(task), "play rejected for " + card.Card.Id);
    }

    // ---------------------------------------------------------------- registration

    private static void Registration()
    {
        var seedlings = new (string Id, int Dbf, string Name, Rarity Rarity, int Cost, string Text)[]
        {
            (ForestSeedlings, 97584, "Forest Seedlings", Rarity.COMMON, 1,
                "Summon two\n1/1 Saplings.\n<i>(Blossoms in @ |4(turn, turns).)</i>"),
            (FrostLotusSeedling, 97627, "Frost Lotus Seedling", Rarity.RARE, 3,
                "Draw 1 card.\nGain 5 Armor.\n<i>(Blossoms in @ |4(turn, turns).)</i>")
        };
        foreach (var row in seedlings)
        {
            var card = Cards.FromId(row.Id);
            Check(card != null && card.AssetId == row.Dbf && card.Name == row.Name && card.Type == CardType.SPELL
                && card.Class == CardClass.DRUID && card.Rarity == row.Rarity && card.Cost == row.Cost
                && card.ATK == 0 && card.Health == 0 && card.Collectible && card.Implemented
                && card.ExcludeFromLegacyRandomPools && (int)card.Set == Titans && card.Text == row.Text,
                "registered collectible " + row.Id + " official DBF/name/spell/class/rarity/cost/text");
            Check(Cards.IsFormatLegal(card, FormatType.FT_WILD) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD),
                row.Id + " is Wild-legal and Standard-illegal at 37.2");
            Check(card.PlayRequirements == null || card.PlayRequirements.Count == 0, row.Id + " is untargeted");
        }
        var forest = Cards.FromId(ForestSeedlings);
        Check(forest[GameTag.SPELL_SCHOOL] == 0 && forest[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2,
            "TTN_950 prints no spell school and the 2-turn script counter");
        Check(forest.HandProgress != null && forest.HandProgress.TargetId == ForestBlossoms
            && forest.HandProgress.Initial == 2 && forest.HandProgress.Mode == HandProgressMode.OwnerTurnEnds,
            "TTN_950 hand progress: Forest Blossoms after 2 controller turn ends");
        var lotus = Cards.FromId(FrostLotusSeedling);
        Check(lotus[GameTag.SPELL_SCHOOL] == 4 && lotus[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3,
            "TTN_930 is a Nature spell with the 3-turn script counter");
        Check(lotus.HandProgress != null && lotus.HandProgress.TargetId == FrostLotusBlossom
            && lotus.HandProgress.Initial == 3 && lotus.HandProgress.Mode == HandProgressMode.OwnerTurnEnds,
            "TTN_930 hand progress: Frost Lotus Blossom after 3 controller turn ends");

        var sapling = Cards.FromId(Sapling);
        Check(sapling != null && sapling.AssetId == 97585 && sapling.Name == "Sapling" && sapling.Type == CardType.MINION
            && sapling.Class == CardClass.DRUID && sapling.Rarity == Rarity.INVALID && sapling.Cost == 1
            && sapling.ATK == 1 && sapling.Health == 1 && !sapling.Collectible && sapling.Implemented
            && sapling.ExcludeFromLegacyRandomPools && (int)sapling.Set == Titans && sapling.Text == "",
            "Sapling token dbf 97585: 1-mana 1/1 Druid noncollectible minion");
        var blossoms = Cards.FromId(ForestBlossoms);
        Check(blossoms != null && blossoms.AssetId == 100985 && blossoms.Name == "Forest Blossoms"
            && blossoms.Type == CardType.SPELL && blossoms.Class == CardClass.DRUID && blossoms.Rarity == Rarity.COMMON
            && blossoms.Cost == 1 && !blossoms.Collectible && blossoms.Implemented && blossoms.ExcludeFromLegacyRandomPools
            && (int)blossoms.Set == Titans && blossoms[GameTag.SPELL_SCHOOL] == 0
            && blossoms.Text == "Summon two\n2/2 Treants." && blossoms.Power.PowerTask != null,
            "TTN_950t3 Forest Blossoms: 1-mana Druid Common noncollectible spell token");
        var lotusBlossom = Cards.FromId(FrostLotusBlossom);
        Check(lotusBlossom != null && lotusBlossom.AssetId == 97628 && lotusBlossom.Name == "Frost Lotus Blossom"
            && lotusBlossom.Type == CardType.SPELL && lotusBlossom.Class == CardClass.DRUID && lotusBlossom.Rarity == Rarity.RARE
            && lotusBlossom.Cost == 3 && !lotusBlossom.Collectible && lotusBlossom.Implemented
            && lotusBlossom.ExcludeFromLegacyRandomPools && (int)lotusBlossom.Set == Titans
            && lotusBlossom[GameTag.SPELL_SCHOOL] == 4 && lotusBlossom.Text == "Draw 2 cards.\nGain 10 Armor."
            && lotusBlossom.Power.PowerTask != null,
            "TTN_930t Frost Lotus Blossom: 3-mana Druid Rare Nature noncollectible spell token");
        var treant = Cards.FromId(Treant);
        Check(treant != null && treant.Implemented && treant.AssetId == 99806 && treant.Type == CardType.MINION
            && treant.Cost == 1 && treant.ATK == 2 && treant.Health == 2,
            "shared TITANS 2/2 Treant token (dbf 99806, 1-mana token) is registered by WildTitansBatch");
        Check(forest.Power.PowerTask is SabberStoneCore.Tasks.SimpleTasks.SummonTask
            && lotus.Power.PowerTask != null && blossoms.Power.PowerTask is SabberStoneCore.Tasks.SimpleTasks.SummonTask,
            "Forest Seedlings/Forest Blossoms summon tasks and Frost Lotus Seedling draw+Armor task installed");
        Console.WriteLine("titans-seedlings: registration ok for 2 collectible cards + 3 tokens");
    }

    // ---------------------------------------------------------------- TTN_950

    private static void ForestSeedlingsGrowth()
    {
        var g = NewGame(seed: 71);
        var p = g.Player1;
        var opp = g.Player2;
        var held = Add(p, ForestSeedlings);
        Check(held.Zone == p.HandZone && held.Cost == 1 && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2,
            "a held Forest Seedlings starts with the printed 2-turn blossom counter");

        // Immediate effect: summon two 1/1 Saplings for 1 Mana. The held copy is untouched.
        Play(g, p, ForestSeedlings);
        var saplings = p.BoardZone.Where(m => m.Card.Id == Sapling).ToArray();
        Check(saplings.Length == 2 && saplings.All(m => m.AttackDamage == 1 && m.Health == 1
            && m.Card.Type == CardType.MINION && !m.Card.Collectible && m.Controller == p && m.Zone == p.BoardZone),
            "Forest Seedlings summons two 1/1 Saplings");
        Check(p.BoardZone.Count == 2 && p.UsedMana == 1 && opp.BoardZone.Count == 0,
            "only the two Saplings are summoned, for 1 Mana, on the caster's board");
        Check(held.Zone == p.HandZone && held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2,
            "the held Seedling copy is not changed by casting a different copy");

        // Counter advances only at the controller's own turn ends: 2 -> 1 after the first, then 0 -> Forest Blossoms.
        End(g);
        Check(g.CurrentPlayer == opp, "fixture: first own turn ended");
        var afterOne = Hand(g, held.Id);
        Check(afterOne.Zone == p.HandZone && afterOne.Card.Id == ForestSeedlings && afterOne[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1,
            "after one of the controller's turn ends the held Seedling has 1 turn left");
        End(g);
        Check(g.CurrentPlayer == p && Hand(g, held.Id).Card.Id == ForestSeedlings
            && Hand(g, held.Id)[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1,
            "the opponent's turn end does not advance the countdown");
        Check(p.BoardZone.Count(m => m.Card.Id == Sapling) == 2, "the Saplings stay on board while the spell blossoms in hand");
        End(g);
        Check(g.CurrentPlayer == opp, "fixture: second own turn ended");
        var mature = Hand(g, held.Id);
        Check(mature.Card.Id == ForestBlossoms && mature.Card.Name == "Forest Blossoms" && mature.Cost == 1
            && mature.Card.Type == CardType.SPELL && mature.Zone == p.HandZone,
            "after two of the controller's turn ends, the held Seedling transforms in hand into Forest Blossoms");
        Check(mature[GameTag.TAG_SCRIPT_DATA_NUM_1] == 0, "the grown spell no longer carries a countdown");

        // Playing the grown form summons two 2/2 Treants; the original Saplings remain.
        End(g);
        Check(g.CurrentPlayer == p, "fixture: the controller's third turn started");
        PlayHand(g, p, mature);
        var treants = p.BoardZone.Where(m => m.Card.Id == Treant).ToArray();
        Check(treants.Length == 2 && treants.All(m => m.AttackDamage == 2 && m.Health == 2 && m.Card.Type == CardType.MINION),
            "Forest Blossoms summons two 2/2 Treants");
        Check(p.BoardZone.Count == 4 && p.BoardZone.Count(m => m.Card.Id == Sapling) == 2,
            "the two Saplings remain and two Treants join them (4 friendly minions)");
        Check(p.UsedMana == 1 && mature.Zone != p.HandZone, "the grown spell costs 1 Mana and leaves hand when played");
        Check(g.HistoryFacts.Query.Casts().Any(f => f.EntityId == mature.Id && f.CasterKind == HistoryCastKind.Player
            && f.Outcome == HistoryCastOutcome.Completed), "the grown Forest Blossoms is recorded as a completed player cast");
    }

    // ---------------------------------------------------------------- TTN_930

    private static void FrostLotusGrowth()
    {
        var g = NewGame(seed: 72);
        var p = g.Player1;
        var opp = g.Player2;
        var first = Add(p, FrostLotusSeedling);
        Check(first.Zone == p.HandZone && first.Cost == 3 && first[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3,
            "a held Frost Lotus Seedling starts with the printed 3-turn blossom counter");
        int deckBefore = p.DeckZone.Count;
        PlayHand(g, p, first);
        Check(p.Hero.Armor == 5, "Frost Lotus Seedling grants 5 Armor immediately, got " + p.Hero.Armor);
        Check(p.DeckZone.Count == deckBefore - 1 && p.HandZone.Count == 1 && p.HandZone[0].Card.Id == Yeti,
            "Frost Lotus Seedling draws exactly one card");
        Check(p.UsedMana == 3 && p.BoardZone.Count == 0 && opp.BoardZone.Count == 0 && opp.Hero.Armor == 0,
            "Frost Lotus Seedling costs 3 Mana and only affects the caster");

        // Held copy: three of its controller's turn ends are required (opponent turn ends do not count).
        var held = Add(p, FrostLotusSeedling);
        Check(held[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3, "the second held Seedling starts at 3");
        End(g); End(g); // own turn end #1: 3 -> 2, then back to own turn
        Check(g.CurrentPlayer == p && Hand(g, held.Id).Card.Id == FrostLotusSeedling
            && Hand(g, held.Id)[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2,
            "after one own turn end two turns remain");
        End(g); End(g); // own turn end #2: 2 -> 1
        Check(g.CurrentPlayer == p && Hand(g, held.Id).Card.Id == FrostLotusSeedling
            && Hand(g, held.Id)[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1,
            "after two own turn ends one turn remains");
        End(g); // own turn end #3: blossoms
        var mature = Hand(g, held.Id);
        Check(mature.Card.Id == FrostLotusBlossom && mature.Card.Name == "Frost Lotus Blossom" && mature.Cost == 3
            && mature[GameTag.SPELL_SCHOOL] == 4 && mature.Zone == p.HandZone && mature[GameTag.TAG_SCRIPT_DATA_NUM_1] == 0,
            "after three of the controller's turn ends the held Seedling transforms into Frost Lotus Blossom");
        End(g);
        Check(g.CurrentPlayer == p && p.Hero.Armor == 5, "fixture: back on the controller's turn with 5 Armor");

        int armorBefore = p.Hero.Armor;
        int handBefore = p.HandZone.Count;
        int deckBeforeMature = p.DeckZone.Count;
        PlayHand(g, p, mature);
        Check(p.Hero.Armor == armorBefore + 10, "Frost Lotus Blossom grants 10 Armor (5 -> 15), got " + p.Hero.Armor);
        Check(p.DeckZone.Count == deckBeforeMature - 2 && p.HandZone.Count == handBefore + 1,
            "Frost Lotus Blossom draws 2 cards (hand -1 spell +2 cards = +1)");
        Check(p.UsedMana == 3 && mature.Zone != p.HandZone && g.HistoryFacts.Query.Casts().Any(f => f.EntityId == mature.Id
            && f.CasterKind == HistoryCastKind.Player && f.Outcome == HistoryCastOutcome.Completed),
            "the grown Frost Lotus Blossom costs 3 Mana and is recorded as a completed player cast");

        // A freshly added Seedling after a blossom starts its own 3-turn countdown from scratch.
        var fresh = Add(p, FrostLotusSeedling);
        Check(fresh[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3 && fresh.Card.Id == FrostLotusSeedling,
            "a newly held Seedling starts a fresh 3-turn countdown");
    }

    // ---------------------------------------------------------------- clone / snapshot

    private static void CloneAndSnapshot()
    {
        var g = NewGame(seed: 73);
        var p = g.Player1;
        var held = Add(p, FrostLotusSeedling);
        End(g); End(g); // one own turn end: 3 -> 2
        Check(g.CurrentPlayer == p && Hand(g, held.Id).Card.Id == FrostLotusSeedling
            && Hand(g, held.Id)[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "fixture: one turn elapsed, two remaining");

        // Exact clone keeps the in-hand countdown and continues it independently of the original.
        var clone = g.CloneExact(history: true);
        var cp = clone.Player1;
        Check(clone.CurrentPlayer == cp && Hand(clone, held.Id).Card.Id == FrostLotusSeedling
            && Hand(clone, held.Id)[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2,
            "exact clone keeps the held Seedling and its remaining two turns");
        End(clone);
        Check(Hand(clone, held.Id).Card.Id == FrostLotusSeedling && Hand(clone, held.Id)[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1,
            "clone continuation: the first copied own turn end leaves one turn");
        End(clone);
        Check(clone.CurrentPlayer == cp && Hand(clone, held.Id).Card.Id == FrostLotusSeedling,
            "clone continuation: the opponent's turn end does not advance the copied countdown");
        End(clone);
        Check(Hand(clone, held.Id).Card.Id == FrostLotusBlossom && Hand(clone, held.Id).Zone == cp.HandZone,
            "clone continuation: the copied Seedling blossoms into Frost Lotus Blossom");
        Check(g.CurrentPlayer == p && Hand(g, held.Id).Card.Id == FrostLotusSeedling
            && Hand(g, held.Id)[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2,
            "the original game still holds an unblossomed Seedling after the clone continued");

        // Saved snapshot restores the held progress; the loaded game blossoms and plays the grown spell.
        var loaded = Game.LoadSnapshot(g.SaveSnapshot());
        var lp = loaded.Player1;
        Check(loaded.CurrentPlayer == lp && Hand(loaded, held.Id).Card.Id == FrostLotusSeedling
            && Hand(loaded, held.Id)[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2,
            "saved snapshot restores the held Seedling with two turns remaining");
        End(loaded);
        Check(Hand(loaded, held.Id).Card.Id == FrostLotusSeedling && Hand(loaded, held.Id)[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1,
            "snapshot continuation: first own turn end leaves one turn");
        End(loaded);
        End(loaded);
        var mature = Hand(loaded, held.Id);
        Check(mature.Card.Id == FrostLotusBlossom && mature.Zone == lp.HandZone && mature[GameTag.TAG_SCRIPT_DATA_NUM_1] == 0,
            "snapshot continuation: the Seedling blossoms into Frost Lotus Blossom after the remaining own turn ends");
        End(loaded);
        Check(loaded.CurrentPlayer == lp, "fixture: loaded controller's turn started");
        int armorBefore = lp.Hero.Armor;
        int handBefore = lp.HandZone.Count;
        int deckBefore = lp.DeckZone.Count;
        PlayHand(loaded, lp, mature);
        Check(lp.Hero.Armor == armorBefore + 10 && lp.DeckZone.Count == deckBefore - 2 && lp.HandZone.Count == handBefore + 1,
            "snapshot continuation: the grown Frost Lotus Blossom draws 2 cards and grants 10 Armor");
        Check(Hand(g, held.Id).Card.Id == FrostLotusSeedling && Hand(g, held.Id)[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2
            && g.Player1.Hero.Armor == 0 && g.CurrentPlayer == p,
            "the original process is unaffected by the loaded snapshot's continuation");
    }
}
