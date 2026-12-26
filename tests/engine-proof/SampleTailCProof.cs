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
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// Mixed-feedback sample + mech-paladin tail batch proof.
//   WW_819  戏水雏龙 (Splish-Splash Whelp)      — implemented here
//   WW_826  沙漠巢母 (Desert Nestmatron)        — implemented here
//   DEEP_025 破碎映像 (Shattered Reflections)   — implemented here
//   LEG_CS3_033 沉睡者伊瑟拉 (Ysera the Dreamer) + DREAM_01..05 — already implemented at base
//               448cd87c by WildLegacyDragons + Shaladrassil; independently re-verified here, never re-registered.
//   SC_412  恶火 (Hellion)                      — now implemented by the Starship batch (StarshipRules +
//               WildStarshipPaladin, SC_412t 恶蝠); StarshipBoundary re-verifies its row and admission.
// All card identity checks are against the pinned official rows (facts/violet-hold-2026-09.json overlay and
// the 37.2.0.258741 zhCN export; official zhCN names are used in the comments).
internal static class SampleTailCProof
{
    private static readonly (string Id, int Dbf)[] Implemented =
    {
        ("WW_819", 101051), ("WW_826", 101978), ("DEEP_025", 102423),
    };

    private static readonly string[] DreamIds = { "DREAM_01", "DREAM_02", "DREAM_03", "DREAM_04", "DREAM_05" };

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "tail-c-batch: " + message);

    internal static void Run()
    {
        RunCase(Registration, "registration and Wild admission");
        RunCase(Whelp, "WW_819 戏水雏龙");
        RunCase(Nestmatron, "WW_826 沙漠巢母");
        RunCase(Reflections, "DEEP_025 破碎映像");
        RunCase(Dreamer, "LEG_CS3_033 沉睡者 + Dream tokens (pre-existing support)");
        RunCase(StarshipBoundary, "SC_412/SC_412t implemented by the Starship batch; remaining Starship support cards stay gaps");
        Console.WriteLine("PASS tail-c-batch: WW_819/WW_826/DEEP_025 implemented and verified; LEG_CS3_033 + DREAM_01..05 already supported at base and re-verified; SC_412/SC_405 now implemented by the Starship batch");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("tail-c-batch/" + name + ": " + error.Message, error); }
    }

    // ------------------------------------------------------------------ helpers

    private static Game NewGame(CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.MAGE,
        string[] p1Hand = null, string[] p2Hand = null, string[] p1Deck = null, string[] p2Deck = null, int seed = 37)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1,
            Player2HeroClass = p2,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_120"), 30).ToList(),
            Shuffle = false,
            SkipMulligan = true,
            SkipCoin = true,
            History = true,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            RandomSeed = seed,
            Player1StartingHand = new[] { "CS2_182" },
            Player2StartingHand = new[] { "CS2_120" },
        };
        var game = new Game(config);
        game.StartGame();
        // The engine always deals an opening hand, so replace both hands and decks with the test fixture.
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            foreach (var card in player.DeckZone.ToArray()) player.DeckZone.Remove(card);
        }
        foreach (string id in p1Hand ?? Array.Empty<string>()) Add(game.Player1, id);
        foreach (string id in p2Hand ?? Array.Empty<string>()) Add(game.Player2, id);
        foreach (string id in p1Deck ?? Enumerable.Repeat("CS2_182", 20).ToArray()) AddDeck(game.Player1, id);
        foreach (string id in p2Deck ?? Enumerable.Repeat("CS2_120", 20).ToArray()) AddDeck(game.Player2, id);
        return game;
    }

    private static IPlayable Add(Controller player, string id)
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

    private static Minion OnBoard(Controller player, string id, int position = -1)
    {
        var minion = (Minion)Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });
        player.BoardZone.Add(minion, position);
        player.Game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    private static IPlayable Hand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);
    private static Minion Board(Controller player, string id) => player.BoardZone.First(m => m.Card.Id == id);
    private static bool HasEnchant(IPlayable entity, string enchantId) =>
        entity.AppliedEnchantments?.Any(e => e.Card.Id == enchantId) == true;

    private static void SetMana(Controller player, int baseMana, int usedMana, int temporaryMana = 0, int overloadLocked = 0)
    {
        player.BaseMana = baseMana;
        player.UsedMana = usedMana;
        player.TemporaryMana = temporaryMana;
        player.OverloadLocked = overloadLocked;
    }

    private static void Play(Game game, IPlayable card, ICharacter target = null)
    {
        var player = card.Controller;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id && (target == null ? t.Target == null : t.Target?.Id == target.Id));
        Check(task != null, "legal play option for " + card.Card.Id + (target != null ? " -> " + target.Card.Id : ""));
        Check(game.Process(task), "play accepted for " + card.Card.Id + " (cost " + card.Cost + ")");
    }

    private static void End(Game game) => Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn accepted");

    private static void Kill(Game game, Minion minion)
    {
        minion.ToBeDestroyed = true;
        game.DeathProcessingAndAuraUpdate();
    }

    private static bool WildLegal(Card card) =>
        card != null && WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(card.Id) &&
        Cards.IsFormatLegal(card, FormatType.FT_WILD);

    private static bool NotStandard(Card card) =>
        !StandardSets.CollectibleIds.Contains(card.Id) && !OfflinePoolPolicy.Load().IsStandard(card) &&
        !Cards.StandardSets.Contains(card.Set) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD);

    // ------------------------------------------------------------------ registration / admission

    private static void Registration()
    {
        foreach (var (id, dbf) in Implemented)
        {
            Card card = Cards.FromId(id);
            Check(card != null && card.AssetId == dbf && card.Id == id, id + " dbf " + dbf + " loaded");
            Check(card.Implemented, id + " Implemented");
            Check(card.ExcludeFromLegacyRandomPools, id + " excluded from legacy random pools");
            Check(EffectModules.ByDbfId.TryGetValue(dbf, out string module) && module == id, id + " registered effect module");
            Check(WildLegal(card), id + " Wild printing, constructed-admitted and Wild-legal");
            Check(NotStandard(card), id + " stays out of Standard");
        }
        // SC_412/SC_412t/SC_405 moved from this batch's blocked boundary to the shared Starship batch
        // (StarshipRules + WildStarshipPaladin); their rows and admission are re-verified in StarshipBoundary below.
        Check(EffectModules.ByDbfId.ContainsKey(113855) && Cards.FromId("SC_412").Implemented,
            "SC_412 is registered and marked implemented by the Starship batch");
        Check(WildCatalog.IsPrinting(Cards.FromId("SC_412")) && WildCatalog.IsConstructed("SC_412"),
            "SC_412 is Wild constructed-admitted by the Starship batch");
    }

    // ------------------------------------------------------------------ WW_819 戏水雏龙

    private static void Whelp()
    {
        Card card = Cards.FromId("WW_819");
        Check(card.AssetId == 101051 && card.Name == "Splish-Splash Whelp" &&
            card.Text == "<b>Battlecry:</b> If you're holding a Dragon, gain an empty Mana Crystal.", "WW_819 official dbF/name/text");
        Check(card.Type == CardType.MINION && card.Class == CardClass.DRUID && card.Cost == 2 && card.ATK == 2 &&
            card.Health == 1 && card.Rarity == Rarity.RARE && (int)card.Set == 1892 && card.Collectible,
            "WW_819 official type/class/cost/stats/rarity/set");
        Check(card.Races.Count == 1 && card.IsRace(Race.DRAGON) && card[GameTag.CARDRACE] == (int)Race.DRAGON &&
            card[GameTag.BATTLECRY] == 1 && card[GameTag.TAUNT] == 0 && card[GameTag.CLASS] == (int)CardClass.DRUID &&
            card[GameTag.RARITY] == (int)Rarity.RARE && card[GameTag.COLLECTIBLE] == 1 && card[(GameTag)2355] == 1,
            "WW_819 official tags/keywords (Dragon, Battlecry, no Taunt, Druid Rare)");

        // Holding a Dragon (plus a non-Dragon): 0, 5, 9 and 10 maximum crystals, temporary Mana and Overload.
        foreach (var (label, b, u, temp, overload, expectedB, expectedU, expectedTemp) in new[]
        {
            ("max 0 with 2 temporary Mana", 0, 0, 2, 0, 1, 1, 0),
            ("max 5 fresh", 5, 0, 0, 0, 6, 3, 0),
            ("max 5 spent 3 with 1 temporary Mana", 5, 3, 1, 0, 6, 5, 0),
            ("max 9 spent 4", 9, 4, 0, 0, 10, 7, 0),
            ("max 10 spent 3", 10, 3, 0, 0, 10, 5, 0),
            ("max 10 spent 7", 10, 7, 0, 0, 10, 9, 0),
            ("max 6 with 2 Overloaded", 6, 0, 0, 2, 7, 3, 0),
        })
        {
            var g = NewGame(p1Hand: new[] { "WW_819", "WW_826", "CS2_182" });
            var p = g.Player1; var enemy = g.Player2;
            OnBoard(enemy, "EX1_572"); // enemy board Dragon is irrelevant
            var whelp = Hand(p, "WW_819");
            SetMana(p, b, u, temp, overload);
            int beforeRemaining = p.RemainingMana;
            Check(beforeRemaining == b + temp - (u + overload), label + ": fixture remaining Mana");
            Play(g, whelp);
            Check(p.BaseMana == expectedB, label + ": BaseMana " + p.BaseMana + ", want " + expectedB);
            Check(p.UsedMana == expectedU, label + ": UsedMana " + p.UsedMana + ", want " + expectedU);
            Check(p.RemainingMana == beforeRemaining - 2, label + ": empty crystal leaves available Mana unchanged beyond the 2 paid");
            Check(p.TemporaryMana == expectedTemp && p.OverloadLocked == overload, label + ": temporary/Overloaded Mana accounting unchanged by the empty crystal");
            Check(p.BoardZone.Count(m => m.Card.Id == "WW_819") == 1 && whelp.Zone == p.BoardZone, label + ": Whelp entered the battlefield");
            Check(p.HandZone.Count == 2 && p.HandZone.Any(c => c.Card.Id == "WW_826") && p.HandZone.Any(c => c.Card.Id == "CS2_182"),
                label + ": held Dragon and non-Dragon stayed in hand");
            Check(p.GraveyardZone.Count == 0 && p.HandZone.All(c => !c.Card.Id.StartsWith("EXCESS", StringComparison.Ordinal)),
                label + ": no burn or Excess Mana at the 10-crystal cap");
        }

        // A normal Dragon (Ysera) and an all-type minion (Nightmare Amalgam) both count as "holding a Dragon".
        foreach (string dragon in new[] { "EX1_572", "GIL_681" })
        {
            var g = NewGame(p1Hand: new[] { "WW_819", dragon, "CS2_182" });
            var p = g.Player1;
            Check(Cards.FromId(dragon).IsRace(Race.DRAGON), dragon + " is a Dragon for the held check");
            SetMana(p, 5, 0);
            Play(g, Hand(p, "WW_819"));
            Check(p.BaseMana == 6 && p.UsedMana == 3 && p.RemainingMana == 3,
                dragon + " in hand satisfies the Battlecry and the new crystal is empty");
        }

        // No Dragon in hand: a friendly board Dragon, an enemy board Dragon and an enemy held Dragon do not count.
        {
            var g = NewGame(p1Hand: new[] { "WW_819", "CS2_182", "CS2_120" });
            var p = g.Player1; var enemy = g.Player2;
            OnBoard(p, "EX1_572");
            OnBoard(enemy, "GIL_681");
            Add(enemy, "EX1_572");
            SetMana(p, 5, 0);
            Play(g, Hand(p, "WW_819"));
            Check(p.BaseMana == 5 && p.UsedMana == 2 && p.RemainingMana == 3,
                "no held Dragon: no crystal gained despite friendly/enemy Dragons on the board and one in the opponent's hand");
        }

        // The Whelp itself is a Dragon but leaves the hand before the Battlecry resolves, so it never counts itself.
        {
            var g = NewGame(p1Hand: new[] { "WW_819" });
            var p = g.Player1;
            SetMana(p, 5, 0);
            Play(g, Hand(p, "WW_819"));
            Check(p.BaseMana == 5 && p.UsedMana == 2 && p.RemainingMana == 3 && p.HandZone.Count == 0,
                "WW_819 never counts itself as the held Dragon");
        }

        // Battlecry only: a Whelp summoned rather than played does not change Mana.
        {
            var g = NewGame(p1Hand: new[] { "WW_826" });
            var p = g.Player1;
            OnBoard(p, "WW_819");
            SetMana(p, 5, 0);
            Check(p.BaseMana == 5 && p.UsedMana == 0 && p.RemainingMana == 5,
                "WW_819 summoned rather than played does not trigger its Battlecry");
        }

        // Clone and snapshot keep the gained crystal, spent Mana and held Dragon.
        {
            var g = NewGame(p1Hand: new[] { "WW_819", "WW_826" });
            var p = g.Player1;
            SetMana(p, 5, 0);
            Play(g, Hand(p, "WW_819"));
            foreach (var branch in new[] { g.CloneExact(history: true), Game.LoadSnapshot(g.SaveSnapshot()) })
            {
                var bp = branch.Player1;
                Check(bp.BaseMana == 6 && bp.UsedMana == 3 && bp.RemainingMana == 3 &&
                    bp.BoardZone.Any(m => m.Card.Id == "WW_819") && bp.HandZone.Any(c => c.Card.Id == "WW_826"),
                    "clone/snapshot keeps the gained crystal, spent Mana and held Dragon");
            }
        }

        // A full hand after the play (9 other cards left) does not affect the Battlecry.
        {
            var hand = new List<string> { "WW_819", "WW_826" };
            for (int i = 0; i < 8; i++) hand.Add("CS2_182");
            var g = NewGame(p1Hand: hand.ToArray());
            var p = g.Player1;
            SetMana(p, 5, 0);
            Play(g, Hand(p, "WW_819"));
            Check(p.BaseMana == 6 && p.HandZone.Count == 9 && p.HandZone.Any(c => c.Card.Id == "WW_826"),
                "a nearly full hand does not prevent the held-Dragon empty crystal");
        }
    }

    // ------------------------------------------------------------------ WW_826 沙漠巢母

    private static void Nestmatron()
    {
        Card card = Cards.FromId("WW_826");
        Check(card.AssetId == 101978 && card.Name == "Desert Nestmatron" &&
            card.Text == "<b>Taunt</b>. <b>Battlecry:</b> If you're holding a Dragon, refresh 4 Mana Crystals.",
            "WW_826 official dbf/name/text");
        Check(card.Type == CardType.MINION && card.Class == CardClass.DRUID && card.Cost == 4 && card.ATK == 3 &&
            card.Health == 5 && card.Rarity == Rarity.RARE && (int)card.Set == 1892 && card.Collectible,
            "WW_826 official type/class/cost/stats/rarity/set");
        Check(card.Races.Count == 1 && card.IsRace(Race.DRAGON) && card[GameTag.CARDRACE] == (int)Race.DRAGON &&
            card[GameTag.BATTLECRY] == 1 && card[GameTag.TAUNT] == 1 && card[GameTag.CLASS] == (int)CardClass.DRUID &&
            card[GameTag.RARITY] == (int)Rarity.RARE && card[GameTag.COLLECTIBLE] == 1,
            "WW_826 official tags/keywords (Dragon, Taunt, Battlecry, Druid Rare)");

        // Printed and active Taunt: the enemy's ready minion may only attack the Nestmatron.
        {
            var g = NewGame(p1Hand: new[] { "WW_826", "CS2_182" });
            var p = g.Player1; var enemy = g.Player2;
            SetMana(p, 10, 0);
            Play(g, Hand(p, "WW_826"));
            var nest = Board(p, "WW_826");
            Check(nest.HasTaunt && nest.Card[GameTag.TAUNT] == 1, "WW_826 has Taunt on the battlefield");
            var attacker = OnBoard(enemy, "CS2_182");
            attacker.IsExhausted = false;
            End(g);
            var targets = enemy.Options().Where(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == attacker.Id)
                .Select(t => t.Target?.Id ?? 0).Distinct().ToArray();
            Check(targets.Length == 1 && targets[0] == nest.Id, "Taunt restricts the enemy's attack options to WW_826");
        }

        // Normal 4-Cost play with a held Dragon (WW_819 stays in hand).
        foreach (var (label, b, u, expectedB, expectedU, expectedRemaining) in new[]
        {
            ("max 6 fresh", 6, 0, 6, 0, 6),
            ("max 10 spent 6: only 4 spent after the play are refreshed", 10, 6, 10, 6, 4),
            ("max 10 spent 2", 10, 2, 10, 2, 8),
        })
        {
            var g = NewGame(p1Hand: new[] { "WW_826", "WW_819" });
            var p = g.Player1;
            SetMana(p, b, u);
            int before = p.RemainingMana;
            Play(g, Hand(p, "WW_826"));
            Check(p.BaseMana == expectedB && p.UsedMana == expectedU,
                label + ": BaseMana/UsedMana " + p.BaseMana + "/" + p.UsedMana + ", want " + expectedB + "/" + expectedU);
            Check(p.RemainingMana == expectedRemaining && p.RemainingMana == before - 4 + Math.Min(4, u + 4),
                label + ": available Mana " + p.RemainingMana + ", want " + expectedRemaining + " (before " + before + ")");
            Check(p.BaseMana <= 10, label + ": refresh never raises maximum Mana above 10");
            Check(p.OverloadLocked == 0 && p.TemporaryMana == 0, label + ": no Overload or temporary Mana was created");
            Check(p.BoardZone.Count(m => m.Card.Id == "WW_826") == 1 && p.HandZone.Any(c => c.Card.Id == "WW_819"),
                label + ": Nestmatron entered play and the held Dragon stayed in hand");
        }

        // Spent-Mana boundaries at 0/2/4/6/10: a free Nestmatron (Cost set to 0 through the shared cost rule) lets
        // the Battlecry resolve against every boundary without the 4-Cost payment masking the amount refreshed.
        foreach (var (label, b, u, temp, overload, expectedB, expectedU, expectedTemp, expectedOverload, expectedRemaining) in new[]
        {
            ("spent 0", 8, 0, 0, 0, 8, 0, 0, 0, 8),
            ("spent 2", 8, 2, 0, 0, 8, 0, 0, 0, 8),
            ("spent 4", 8, 4, 0, 0, 8, 0, 0, 0, 8),
            ("spent 6", 8, 6, 0, 0, 8, 2, 0, 0, 6),
            ("spent 10", 10, 10, 0, 0, 10, 6, 0, 0, 4),
            ("3 spent, 2 Overloaded, 1 temporary Mana", 10, 3, 1, 2, 10, 0, 1, 2, 9),
        })
        {
            var g = NewGame(p1Hand: new[] { "WW_826", "WW_819" });
            var p = g.Player1;
            var nest = Hand(p, "WW_826");
            CostRules.AddModifier((Playable)nest, EffectOperator.SET, 0);
            Check(nest.Cost == 0, label + ": fixture Nestmatron costs 0");
            SetMana(p, b, u, temp, overload);
            int before = p.RemainingMana;
            Play(g, nest);
            Check(p.BaseMana == expectedB, label + ": BaseMana " + p.BaseMana + ", want " + expectedB);
            Check(p.UsedMana == expectedU, label + ": UsedMana " + p.UsedMana + ", want " + expectedU);
            Check(p.TemporaryMana == expectedTemp && p.OverloadLocked == expectedOverload,
                label + ": temporary Mana and Overload locks untouched");
            Check(p.RemainingMana == expectedRemaining,
                label + ": available Mana " + p.RemainingMana + ", want " + expectedRemaining);
            if (label.StartsWith("spent 6", StringComparison.Ordinal) || label.StartsWith("spent 10", StringComparison.Ordinal))
                Check(p.RemainingMana > before, label + ": the refresh really returned Mana");
            Check(p.BoardZone.Any(m => m.Card.Id == "WW_826" && m.HasTaunt), label + ": Nestmatron is on the board with Taunt");
        }

        // No held Dragon: non-Dragon hand, only the Nestmatron itself (a Dragon that has left the hand), and
        // opponent-held/boarded Dragons all leave the 4 spent Mana alone.
        {
            var g = NewGame(p1Hand: new[] { "WW_826", "CS2_182", "CS2_120" });
            var p = g.Player1; var enemy = g.Player2;
            OnBoard(p, "EX1_572");
            OnBoard(enemy, "EX1_572");
            Add(enemy, "GIL_681");
            SetMana(p, 10, 0);
            Play(g, Hand(p, "WW_826"));
            Check(p.BaseMana == 10 && p.UsedMana == 4 && p.RemainingMana == 6,
                "no held Dragon: the Battlecry does not refresh even with Dragons on either board or in the opponent's hand");
        }
        {
            var g = NewGame(p1Hand: new[] { "WW_826" });
            var p = g.Player1;
            SetMana(p, 10, 0);
            Play(g, Hand(p, "WW_826"));
            Check(p.UsedMana == 4 && p.RemainingMana == 6,
                "WW_826 never counts itself as the held Dragon after leaving the hand");
        }

        // All-type Nightmare Amalgam counts as a held Dragon.
        {
            var g = NewGame(p1Hand: new[] { "WW_826", "GIL_681" });
            var p = g.Player1;
            SetMana(p, 10, 2);
            Play(g, Hand(p, "WW_826"));
            Check(p.BaseMana == 10 && p.UsedMana == 2 && p.RemainingMana == 8,
                "an all-type minion in hand satisfies the held-Dragon refresh");
        }

        // Battlecry only: summoning a Nestmatron while 5 Mana is spent does not refresh it.
        {
            var g = NewGame(p1Hand: new[] { "WW_819" });
            var p = g.Player1;
            OnBoard(p, "WW_826");
            SetMana(p, 10, 5);
            Check(p.UsedMana == 5 && p.RemainingMana == 5,
                "WW_826 summoned rather than played does not trigger its Battlecry");
        }

        // Clone/snapshot keep the refreshed Mana and Taunt body.
        {
            var g = NewGame(p1Hand: new[] { "WW_826", "WW_819" });
            var p = g.Player1;
            SetMana(p, 10, 6);
            Play(g, Hand(p, "WW_826"));
            Check(p.BaseMana == 10 && p.UsedMana == 6 && p.RemainingMana == 4, "refresh before snapshot");
            foreach (var branch in new[] { g.CloneExact(history: true), Game.LoadSnapshot(g.SaveSnapshot()) })
            {
                var bp = branch.Player1;
                Check(bp.BaseMana == 10 && bp.UsedMana == 6 && bp.RemainingMana == 4 &&
                    bp.BoardZone.Any(m => m.Card.Id == "WW_826" && m.HasTaunt) && bp.HandZone.Any(c => c.Card.Id == "WW_819"),
                    "clone/snapshot keeps the refreshed Mana, Taunt body and held Dragon");
            }
        }
    }

    // ------------------------------------------------------------------ DEEP_025 破碎映像

    private static void Reflections()
    {
        Card card = Cards.FromId("DEEP_025");
        Check(card.AssetId == 102423 && card.Name == "Shattered Reflections" &&
            card.Text == "[x]Choose a minion.\nAdd a copy to your hand,\ndeck, and battlefield.",
            "DEEP_025 official dbf/name/text");
        Check(card.Type == CardType.SPELL && card.Class == CardClass.PRIEST && card.Cost == 5 &&
            card.Rarity == Rarity.RARE && (int)card.Set == 1892 && card.Collectible,
            "DEEP_025 official type/class/cost/rarity/set");
        // Pinned facts/zhCN export: dual-class Druid/Priest (mask 34), mini-set tag 1824, and no spell-school
        // tag 1635 (the official zhCN row has no spellSchool field). The engine must not invent a school.
        Check(card[GameTag.MULTIPLE_CLASSES] == 34 && card[GameTag.SPELL_SCHOOL] == 0 && card[(GameTag)1824] == 1 &&
            card[GameTag.COLLECTIBLE] == 1 && card[GameTag.CARDTYPE] == (int)CardType.SPELL,
            "DEEP_025 official tags (dual-class Druid/Priest, mini-set, no printed spell school)");
        Check(CardClassRules.IsAllowedInDeck(card, CardClass.PRIEST) && CardClassRules.IsAllowedInDeck(card, CardClass.DRUID) &&
            !CardClassRules.IsAllowedInDeck(card, CardClass.MAGE) && !CardClassRules.IsAllowedInDeck(card, CardClass.NEUTRAL),
            "DEEP_025 is a Druid and Priest deck card only");
        Check(card.PlayRequirements.TryGetValue(PlayReq.REQ_TARGET_TO_PLAY, out int required) && required == 0 &&
            card.PlayRequirements.TryGetValue(PlayReq.REQ_MINION_TARGET, out int minionOnly) && minionOnly == 0 &&
            !card.PlayRequirements.ContainsKey(PlayReq.REQ_FRIENDLY_TARGET) && !card.PlayRequirements.ContainsKey(PlayReq.REQ_ENEMY_TARGET),
            "DEEP_025 requires a minion target on either side");

        Targeting();
        FriendlyTarget();
        EnemyBuffedTarget();
        CapacityEdges();
    }

    private static void Targeting()
    {
        var g = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Hand: new[] { "DEEP_025" });
        var p = g.Player1; var enemy = g.Player2;
        // No minion on the board: a target is mandatory, so the spell cannot be played.
        SetMana(p, 10, 0);
        var spell = Hand(p, "DEEP_025");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == spell.Id),
            "DEEP_025 cannot be played with no minion on the board");

        var ally = OnBoard(p, "CS2_182");               // plain friendly minion: targetable
        var allyStealth = OnBoard(p, "EX1_010");        // friendly Stealth: own spells may still target it
        var allyElusive = OnBoard(p, "DREAM_01");       // friendly Elusive: cannot be targeted by spells
        var foe = OnBoard(enemy, "CS2_120");            // plain enemy minion: targetable
        var foeStealth = OnBoard(enemy, "EX1_010");     // enemy Stealth: cannot be targeted
        var foeElusive = OnBoard(enemy, "DREAM_01");    // enemy Elusive: cannot be targeted
        Check(!ally.HasStealth && allyStealth.HasStealth && allyElusive.CantBeTargetedBySpells &&
            allyElusive.CantBeTargetedByHeroPowers && !foe.HasStealth && foeStealth.HasStealth &&
            foeElusive.CantBeTargetedBySpells,
            "targeting fixture has plain, Stealth and Elusive minions");
        var options = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == spell.Id).ToArray();
        var targets = options.Select(t => t.Target?.Id ?? 0).ToArray();
        Check(options.All(t => t.Target != null) && targets.Length == 3 &&
            targets.OrderBy(x => x).SequenceEqual(new[] { ally.Id, allyStealth.Id, foe.Id }.OrderBy(x => x)),
            "DEEP_025 offers exactly the plain friendly, friendly-Stealth and plain enemy minions (no heroes, no enemy Stealth, no Elusive); got " +
            string.Join(",", targets));
        Check(options.All(t => t.Target is Minion && t.Target.Controller != null),
            "DEEP_025 never offers a hero as its target");

        // Only untargetable minions left: still unplayable.
        Kill(g, ally); Kill(g, allyStealth); Kill(g, foe);
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == spell.Id),
            "DEEP_025 is unplayable when only enemy Stealth and Elusive minions remain");
        Check(p.HandZone.Any(c => c.Id == spell.Id) && spell.Zone == p.HandZone, "unplayable DEEP_025 stays in hand");
    }

    private static void FriendlyTarget()
    {
        var g = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Hand: new[] { "DEEP_025" },
            p1Deck: new[] { "CS2_182", "CS2_120", "CS2_182" }, p2Hand: new[] { "CS2_120" },
            p2Deck: new[] { "CS2_120", "CS2_120", "CS2_182" });
        var p = g.Player1; var enemy = g.Player2;
        var original = OnBoard(p, "EX1_556"); // Harvest Golem 2/3, printed Deathrattle
        var spell = Hand(p, "DEEP_025");
        int handBefore = p.HandZone.Count, deckBefore = p.DeckZone.Count, boardBefore = p.BoardZone.Count;
        int enemyHandBefore = enemy.HandZone.Count, enemyDeckBefore = enemy.DeckZone.Count, enemyBoardBefore = enemy.BoardZone.Count;
        var summoned = new List<Minion>();
        void Observe(IEntity entity) { if (entity is Minion m) summoned.Add(m); }
        g.TriggerManager.AfterSummonTrigger += Observe;
        SetMana(p, 10, 0);
        Play(g, spell, original);
        g.TriggerManager.AfterSummonTrigger -= Observe;

        var boardCopies = p.BoardZone.Where(m => m.Card.Id == "EX1_556" && m.Id != original.Id).ToArray();
        var handCopies = p.HandZone.OfType<Minion>().Where(m => m.Card.Id == "EX1_556").ToArray();
        var deckCopies = p.DeckZone.OfType<Minion>().Where(m => m.Card.Id == "EX1_556").ToArray();
        Check(boardCopies.Length == 1 && handCopies.Length == 1 && deckCopies.Length == 1,
            "DEEP_025 adds exactly one copy to hand, deck and battlefield");
        var handCopy = handCopies[0]; var deckCopy = deckCopies[0]; var boardCopy = boardCopies[0];
        Check(new[] { original.Id, handCopy.Id, deckCopy.Id, boardCopy.Id }.Distinct().Count() == 4,
            "all three copies are separate entities from the original and from each other");
        Check(handCopy.Zone == p.HandZone && handCopy.Controller == p && handCopy.Card.Id == "EX1_556" &&
            handCopy.AttackDamage == 2 && handCopy.Health == 3 && handCopy.Damage == 0 &&
            handCopy.HasDeathrattle && (handCopy.AppliedEnchantments?.Count ?? 0) == 0,
            "hand copy is a fresh Harvest Golem card: base 2/3, full Health, printed Deathrattle, no battlefield attachments");
        Check(deckCopy.Zone == p.DeckZone && deckCopy.Controller == p && deckCopy.Card.Id == "EX1_556" &&
            deckCopy.AttackDamage == 2 && deckCopy.Health == 3 && deckCopy.Damage == 0 &&
            deckCopy.HasDeathrattle && (deckCopy.AppliedEnchantments?.Count ?? 0) == 0,
            "deck copy is a fresh Harvest Golem card shuffled into the controller's own deck");
        Check(boardCopy.Zone == p.BoardZone && boardCopy.Controller == p && boardCopy.Card.Id == "EX1_556" &&
            boardCopy.AttackDamage == 2 && boardCopy.Health == 3 && boardCopy.Damage == 0 && boardCopy.HasDeathrattle &&
            (boardCopy.AppliedEnchantments?.Count ?? 0) == 0,
            "battlefield copy is summoned under the spell's controller with the printed 2/3 stats and Deathrattle");
        Check(original.Zone == p.BoardZone && original.Controller == p && original.AttackDamage == 2 && original.Health == 3 &&
            original.Damage == 0 && original.HasDeathrattle, "the original minion remains on the board untouched");
        Check(original.Id != handCopy.Id && original.Id != deckCopy.Id && original.Id != boardCopy.Id,
            "original identity is distinct from every copy");
        Check(p.HandZone.Count == handBefore && p.DeckZone.Count == deckBefore + 1 && p.BoardZone.Count == boardBefore + 1,
            "hand count stays (spell left, copy entered), deck +1, board +1");
        Check(enemy.HandZone.Count == enemyHandBefore && enemy.DeckZone.Count == enemyDeckBefore &&
            enemy.BoardZone.Count == enemyBoardBefore,
            "friendly-target resolution does not change the opponent's zones");
        Check(summoned.Count(m => m.Id == boardCopy.Id) == 1 && summoned.All(m => m.Id != handCopy.Id && m.Id != deckCopy.Id),
            "the battlefield copy passes through the normal summon trigger; hand and deck copies are not summoned");
        Check(handCopy[GameTag.DISPLAYED_CREATOR] == spell.Id && deckCopy[GameTag.DISPLAYED_CREATOR] == spell.Id &&
            boardCopy[GameTag.DISPLAYED_CREATOR] == spell.Id, "all three copies record the spell as displayed creator");

        // The hand copy is a real playable card: it enters as the printed 2/3 Harvest Golem and its Deathrattle works.
        SetMana(p, 10, 0);
        Play(g, handCopy);
        Check(handCopy.Zone == p.BoardZone && handCopy.Controller == p && handCopy.AttackDamage == 2 && handCopy.Health == 3 &&
            handCopy.HasDeathrattle, "hand copy can be played as the printed 2/3 Harvest Golem with Deathrattle");
        Kill(g, handCopy);
        Check(p.BoardZone.Any(m => m.Card.Id == "skele21"), "the played hand copy's printed Deathrattle summons its 2/1 Damaged Golem");

        // The deck copy is a real card in the deck: it can be drawn and keeps its printed identity and Deathrattle.
        var drawn = Generic.Draw(p, deckCopy);
        Check(drawn != null && drawn.Id == deckCopy.Id && deckCopy.Zone == p.HandZone && deckCopy.Controller == p &&
            deckCopy.Card.Id == "EX1_556" && deckCopy.HasDeathrattle && deckCopy.AttackDamage == 2 && deckCopy.Health == 3,
            "deck copy can be drawn from the deck as the printed Harvest Golem");
    }

    private static void EnemyBuffedTarget()
    {
        var g = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Hand: new[] { "DEEP_025" },
            p1Deck: new[] { "CS2_182", "CS2_120", "CS2_182" }, p2Hand: new[] { "CS2_120", "CS2_182" },
            p2Deck: new[] { "CS2_120", "CS2_120", "CS2_182", "CS2_120" });
        var p = g.Player1; var enemy = g.Player2;
        var target = OnBoard(enemy, "EX1_556"); // enemy Harvest Golem 2/3, Deathrattle
        Generic.AddEnchantmentBlock(g, Cards.FromId("CS2_009e"), p.Hero, target); // Mark of the Wild: +2/+2 and Taunt
        Generic.AddEnchantmentBlock(g, Cards.FromId("CS2_004e"), p.Hero, target); // +2 Health
        target.IsFrozen = true;
        target.Damage = 2;
        g.DeathProcessingAndAuraUpdate();
        Check(target.Controller == enemy && target.AttackDamage == 4 && target.BaseHealth == 7 && target.Health == 5 &&
            target.Damage == 2 && target.HasTaunt && target.IsFrozen && target.HasDeathrattle && HasEnchant(target, "CS2_009e") &&
            HasEnchant(target, "CS2_004e"), "enemy target fixture: 4/5 max 7 with damage 2, Taunt, Freeze, Deathrattle and two attachments");
        int enemyHandBefore = enemy.HandZone.Count, enemyDeckBefore = enemy.DeckZone.Count, enemyBoardBefore = enemy.BoardZone.Count;
        var spell = Hand(p, "DEEP_025");
        var summonedCopies = new List<(int Id, int Attack, int Health, bool Taunt, bool Frozen)>();
        void ObserveCopy(IEntity entity)
        {
            if (entity is Minion m && m.Card.Id == "EX1_556" && m.Id != target.Id)
                summonedCopies.Add((m.Id, m.AttackDamage, m.Health, m.HasTaunt, m.IsFrozen));
        }
        g.TriggerManager.AfterSummonTrigger += ObserveCopy;
        SetMana(p, 10, 0);
        Play(g, spell, target);
        g.TriggerManager.AfterSummonTrigger -= ObserveCopy;

        // Copies all belong to the spell's controller, even though the chosen minion is an enemy.
        var handCopies = p.HandZone.OfType<Minion>().Where(m => m.Card.Id == "EX1_556").ToArray();
        var deckCopies = p.DeckZone.OfType<Minion>().Where(m => m.Card.Id == "EX1_556").ToArray();
        var boardCopies = p.BoardZone.Where(m => m.Card.Id == "EX1_556").ToArray();
        Check(handCopies.Length == 1 && deckCopies.Length == 1 && boardCopies.Length == 1,
            "enemy target: exactly one copy each in the caster's hand, deck and battlefield");
        var handCopy = handCopies[0]; var deckCopy = deckCopies[0]; var boardCopy = boardCopies[0];
        Check(handCopy.Controller == p && handCopy.Zone == p.HandZone && handCopy.AttackDamage == 2 && handCopy.Health == 3 &&
            handCopy.Damage == 0 && !handCopy.HasTaunt && !handCopy.IsFrozen && handCopy.HasDeathrattle &&
            (handCopy.AppliedEnchantments?.Count ?? 0) == 0,
            "enemy target hand copy is a fresh 2/3 Harvest Golem: battlefield buffs, Taunt, Freeze and damage are not carried");
        Check(deckCopy.Controller == p && deckCopy.Zone == p.DeckZone && deckCopy.AttackDamage == 2 && deckCopy.Health == 3 &&
            deckCopy.Damage == 0 && !deckCopy.HasTaunt && !deckCopy.IsFrozen && deckCopy.HasDeathrattle &&
            (deckCopy.AppliedEnchantments?.Count ?? 0) == 0,
            "enemy target deck copy is a fresh 2/3 Harvest Golem in the caster's deck");
        Check(boardCopy.Controller == p && boardCopy.Zone == p.BoardZone && boardCopy.AttackDamage == 4 && boardCopy.BaseHealth == 7 &&
            boardCopy.Health == 5 && boardCopy.Damage == 2 && boardCopy.HasTaunt && boardCopy.IsFrozen && boardCopy.HasDeathrattle &&
            HasEnchant(boardCopy, "CS2_009e") && HasEnchant(boardCopy, "CS2_004e"),
            "enemy target battlefield copy is an exact 4/5 (max 7, damage 2) copy on the caster's side with Taunt, Freeze, Deathrattle and independent attachments");
        Check(boardCopy.Id != target.Id && boardCopy.AppliedEnchantments.All(e =>
            target.AppliedEnchantments.All(te => te.Id != e.Id)), "battlefield copy owns independent enchantment instances");
        Check(summonedCopies.Count == 1 && summonedCopies[0] == (boardCopy.Id, 4, 5, true, true),
            "enemy target battlefield copy enters through the normal summon trigger already carrying 4/5 stats, Taunt and Freeze");
        Check(target.Zone == enemy.BoardZone && target.Controller == enemy && target.AttackDamage == 4 && target.Health == 5 &&
            target.Damage == 2 && target.HasTaunt && target.IsFrozen && target.HasDeathrattle &&
            HasEnchant(target, "CS2_009e") && HasEnchant(target, "CS2_004e"),
            "the enemy original keeps its exact state");
        Check(enemy.HandZone.Count == enemyHandBefore && enemy.DeckZone.Count == enemyDeckBefore &&
            enemy.BoardZone.Count == enemyBoardBefore,
            "enemy target: the opponent's hand, deck and board counts are unchanged");

        // Clone and snapshot preserve all three copies and their separate state.
        byte[] snapshot = g.SaveSnapshot();
        foreach (var branch in new[] { g.CloneExact(history: true), Game.LoadSnapshot(snapshot) })
        {
            var bp = branch.Player1; var be = branch.Player2;
            Check(bp.HandZone.OfType<Minion>().Count(m => m.Card.Id == "EX1_556" && m.AttackDamage == 2 && m.Health == 3 && m.Damage == 0 && !m.HasTaunt && m.HasDeathrattle) == 1 &&
                bp.DeckZone.OfType<Minion>().Count(m => m.Card.Id == "EX1_556" && m.AttackDamage == 2 && m.Damage == 0 && !m.HasTaunt && m.HasDeathrattle) == 1 &&
                bp.BoardZone.Count(m => m.Card.Id == "EX1_556" && m.AttackDamage == 4 && m.Health == 5 && m.Damage == 2 && m.HasTaunt && m.IsFrozen && m.HasDeathrattle) == 1 &&
                be.BoardZone.Any(m => m.Id == target.Id && m.Controller == be && m.AttackDamage == 4 && m.Health == 5 && m.HasTaunt && m.IsFrozen),
                "clone/snapshot keeps the fresh hand/deck copies and the exact buffed battlefield copy on the caster's side");
            var bcopy = bp.BoardZone.Single(m => m.Card.Id == "EX1_556" && m.Id != target.Id);
            Check(HasEnchant(bcopy, "CS2_009e") && HasEnchant(bcopy, "CS2_004e") && bcopy.AppliedEnchantments.All(e => e.Target == bcopy),
                "clone/snapshot re-binds the copied attachments to the copy");
        }

        // Killing the enemy original leaves every copy intact.
        Kill(g, target);
        Check(target.Zone == enemy.GraveyardZone, "the enemy original dies");
        Check(boardCopy.Zone == p.BoardZone && boardCopy.AttackDamage == 4 && boardCopy.Health == 5 && boardCopy.HasTaunt &&
            boardCopy.IsFrozen && HasEnchant(boardCopy, "CS2_009e") && handCopy.Zone == p.HandZone && deckCopy.Zone == p.DeckZone,
            "killing the original leaves the three copies and their independent state intact");

        // Silencing the battlefield copy removes its copied buffs, Taunt, Freeze and Deathrattle without touching the original's copies.
        boardCopy.Silence();
        g.DeathProcessingAndAuraUpdate();
        // The shared Silence rule removes the copied +2/+2, +2 Health, Taunt, Freeze and Deathrattle (and its
        // local Health-buff bookkeeping collapses the damage back to the printed 2/3 base body).
        Check(boardCopy.AttackDamage == 2 && boardCopy.BaseHealth == 3 && boardCopy.Health == 3 &&
            !boardCopy.HasTaunt && !boardCopy.HasDeathrattle && !boardCopy.IsFrozen &&
            (boardCopy.AppliedEnchantments?.Count ?? 0) == 0,
            "Silence strips the copied buffs and keywords from the battlefield copy only (atk=" + boardCopy.AttackDamage +
            " base=" + boardCopy.BaseHealth + " hp=" + boardCopy.Health + " taunt=" + boardCopy.HasTaunt +
            " deathrattle=" + boardCopy.HasDeathrattle + " frozen=" + boardCopy.IsFrozen +
            " ench=" + (boardCopy.AppliedEnchantments?.Count ?? 0) + ")");
        Check(handCopy.Zone == p.HandZone && handCopy.HasDeathrattle && handCopy.AttackDamage == 2 && handCopy.Health == 3 &&
            deckCopy.Zone == p.DeckZone && deckCopy.HasDeathrattle && deckCopy.AttackDamage == 2,
            "Silence on the battlefield copy leaves the hand and deck copies untouched");
    }

    private static void CapacityEdges()
    {
        // Playing from a full 10-card hand frees the spell's own slot before it resolves, so the hand copy fits
        // and nothing is burned: hand stays at 10 with the Harvest Golem copy, deck +1 and board +1.
        {
            var hand = new List<string> { "DEEP_025" };
            for (int i = 0; i < 9; i++) hand.Add("CS2_182");
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Hand: hand.ToArray(),
                p1Deck: new[] { "CS2_182", "CS2_120", "CS2_182" });
            var p = g.Player1;
            var target = OnBoard(p, "EX1_556");
            var spell = Hand(p, "DEEP_025");
            Check(p.HandZone.Count == 10 && p.HandZone.IsFull, "normal full-hand fixture");
            SetMana(p, 10, 0);
            Play(g, spell, target);
            Check(p.HandZone.Count == 10 && p.HandZone.OfType<Minion>().Count(m => m.Card.Id == "EX1_556" && m.HasDeathrattle) == 1 &&
                p.GraveyardZone.OfType<Minion>().All(m => m.Card.Id != "EX1_556"),
                "normal play from a full hand: the spell's own slot is reused by the hand copy, so nothing is burned");
            Check(p.DeckZone.Count == 4 && p.DeckZone.OfType<Minion>().Count(m => m.Card.Id == "EX1_556") == 1 &&
                p.BoardZone.Count(m => m.Card.Id == "EX1_556") == 2,
                "normal play from a full hand: deck and battlefield copies still resolve");
        }

        // Full hand at resolution: the hand copy is burned; the deck and battlefield copies still resolve. The spell is invoked
        // directly with the hand already full because a spell played from hand frees one slot before resolving.
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Hand: new[] { "DEEP_025" },
                p1Deck: new[] { "CS2_182", "CS2_120", "CS2_182" });
            var p = g.Player1;
            var target = OnBoard(p, "EX1_556");
            for (int i = 0; i < 9; i++) Add(p, "CS2_182");
            var spell = Hand(p, "DEEP_025");
            Check(p.HandZone.IsFull && p.HandZone.Count == 10 && p.DeckZone.Count == 3 && !p.BoardZone.IsFull, "full-hand fixture");
            SetMana(p, 10, 0);
            Cards.FromId("DEEP_025").Power.PowerTask.Process(g, p, spell, target, new TaskStack());
            g.DeathProcessingAndAuraUpdate();
            var burned = p.GraveyardZone.OfType<Minion>().Where(m => m.Card.Id == "EX1_556" && m.Id != target.Id).ToArray();
            Check(p.HandZone.Count == 10 && p.HandZone.Count(c => c.Card.Id == "EX1_556") == 0,
                "full hand: the hand copy is not added and the held cards are unchanged");
            Check(burned.Length == 1 && burned[0].Zone == p.GraveyardZone, "full hand: the hand copy is burned to the graveyard");
            Check(p.DeckZone.Count == 4 && p.DeckZone.OfType<Minion>().Count(m => m.Card.Id == "EX1_556") == 1,
                "full hand: the deck copy is still shuffled into the deck");
            Check(p.BoardZone.Count == 2 && p.BoardZone.Count(m => m.Card.Id == "EX1_556") == 2 &&
                p.BoardZone.Any(m => m.Card.Id == "EX1_556" && m.Id != target.Id), "full hand: the battlefield copy is still summoned");
            Check(target.Zone == p.BoardZone && target.Damage == 0, "full hand: the original target is untouched");
        }

        // Full board: no summon, but the hand and deck copies still resolve. Try a friendly and an enemy target.
        foreach (bool enemyTarget in new[] { false, true })
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Hand: new[] { "DEEP_025" },
                p1Deck: new[] { "CS2_182", "CS2_120", "CS2_182" });
            var p = g.Player1; var enemy = g.Player2;
            Minion target;
            if (enemyTarget)
            {
                for (int i = 0; i < 7; i++) OnBoard(p, "CS2_182");
                target = OnBoard(enemy, "EX1_556");
            }
            else
            {
                target = OnBoard(p, "EX1_556");
                for (int i = 0; i < 6; i++) OnBoard(p, "CS2_182");
            }
            Check(p.BoardZone.IsFull && p.BoardZone.Count == 7, "full-board fixture (" + (enemyTarget ? "enemy" : "friendly") + " target)");
            var spell = Hand(p, "DEEP_025");
            int enemyBoardBefore = enemy.BoardZone.Count, enemyHandBefore = enemy.HandZone.Count, enemyDeckBefore = enemy.DeckZone.Count;
            SetMana(p, 10, 0);
            Play(g, spell, target);
            Check(p.BoardZone.Count == 7 && p.BoardZone.Count(m => m.Card.Id == "EX1_556") == (enemyTarget ? 0 : 1) &&
                p.GraveyardZone.All(m => m.Card.Id != "EX1_556"),
                "full board (" + (enemyTarget ? "enemy" : "friendly") + " target): no copy is summoned or destroyed");
            Check(p.HandZone.OfType<Minion>().Count(m => m.Card.Id == "EX1_556" && m.AttackDamage == 2 && m.Health == 3 && m.HasDeathrattle) == 1 &&
                p.DeckZone.OfType<Minion>().Count(m => m.Card.Id == "EX1_556" && m.AttackDamage == 2 && m.HasDeathrattle) == 1,
                "full board (" + (enemyTarget ? "enemy" : "friendly") + " target): hand and deck copies still resolve");
            Check(target.Zone == target.Controller.BoardZone && target.Damage == 0 &&
                enemy.BoardZone.Count == enemyBoardBefore && enemy.HandZone.Count == enemyHandBefore && enemy.DeckZone.Count == enemyDeckBefore,
                "full board (" + (enemyTarget ? "enemy" : "friendly") + " target): original and opponent zones unchanged");
        }

        // Full deck: the deck copy is suppressed without leaving an unzoned entity behind; hand and battlefield copies resolve.
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Hand: new[] { "DEEP_025" });
            var p = g.Player1;
            while (!p.DeckZone.IsFull) AddDeck(p, "CS2_120");
            var target = OnBoard(p, "EX1_556");
            var spell = Hand(p, "DEEP_025");
            Check(p.DeckZone.Count == DeckZone.DeckMaximumCapcity, "full-deck fixture");
            SetMana(p, 10, 0);
            Play(g, spell, target);
            Check(p.DeckZone.Count == DeckZone.DeckMaximumCapcity && p.DeckZone.OfType<Minion>().All(m => m.Card.Id != "EX1_556"),
                "full deck: no deck copy is added");
            Check(g.IdEntityDic.Values.OfType<Minion>().All(m => m.Card.Id != "EX1_556" || m.Zone != null),
                "full deck: no unzoned Harvest Golem copy is left behind");
            Check(p.HandZone.OfType<Minion>().Count(m => m.Card.Id == "EX1_556" && m.AttackDamage == 2 && m.HasDeathrattle) == 1 &&
                p.BoardZone.Count(m => m.Card.Id == "EX1_556") == 2,
                "full deck: hand and battlefield copies still resolve");
            Check(g.IdEntityDic.Values.OfType<Minion>().Count(m => m.Card.Id == "EX1_556") == 3,
                "full deck: exactly the original, the hand copy and the battlefield copy exist");
        }

        // Hand and board at the same time: only the deck copy resolves; the hand copy burns and the board stays full.
        {
            var g = NewGame(CardClass.PRIEST, CardClass.MAGE, p1Hand: new[] { "DEEP_025" }, p1Deck: new[] { "CS2_182", "CS2_120" });
            var p = g.Player1;
            var target = OnBoard(p, "EX1_556");
            for (int i = 0; i < 6; i++) OnBoard(p, "CS2_182");
            for (int i = 0; i < 9; i++) Add(p, "CS2_182");
            var spell = Hand(p, "DEEP_025");
            Check(p.HandZone.IsFull && p.BoardZone.IsFull, "full-hand/full-board fixture");
            SetMana(p, 10, 0);
            Cards.FromId("DEEP_025").Power.PowerTask.Process(g, p, spell, target, new TaskStack());
            g.DeathProcessingAndAuraUpdate();
            Check(p.HandZone.Count == 10 && p.HandZone.Count(c => c.Card.Id == "EX1_556") == 0 &&
                p.GraveyardZone.OfType<Minion>().Count(m => m.Card.Id == "EX1_556" && m.Id != target.Id) == 1,
                "full hand + full board: the hand copy is burned");
            Check(p.BoardZone.Count == 7 && p.BoardZone.Count(m => m.Card.Id == "EX1_556") == 1,
                "full hand + full board: the battlefield copy is suppressed");
            Check(p.DeckZone.OfType<Minion>().Count(m => m.Card.Id == "EX1_556") == 1 && p.DeckZone.Count == 3,
                "full hand + full board: the deck copy still resolves");
        }
    }

    // ------------------------------------------------------------------ LEG_CS3_033 沉睡者伊瑟拉 + Dream tokens (pre-existing)

    private static void Dreamer()
    {
        Card ysera = Cards.FromId("LEG_CS3_033");
        Check(ysera.AssetId == 113184 && ysera.Name == "Ysera the Dreamer" &&
            ysera.Text == "<b>Battlecry:</b> Add one of each Dream card to your hand.", "LEG_CS3_033 official dbf/name/text");
        Check(ysera.Type == CardType.MINION && ysera.Class == CardClass.NEUTRAL && ysera.Cost == 9 && ysera.ATK == 4 &&
            ysera.Health == 12 && ysera.Rarity == Rarity.LEGENDARY && (int)ysera.Set == 1635 && ysera.Collectible &&
            ysera.Races.Count == 1 && ysera.IsRace(Race.DRAGON) && ysera[GameTag.BATTLECRY] == 1 && ysera[GameTag.ELITE] == 1 &&
            ysera[GameTag.CLASS] == (int)CardClass.NEUTRAL && ysera[GameTag.CARDRACE] == (int)Race.DRAGON &&
            ysera[GameTag.RARITY] == (int)Rarity.LEGENDARY && ysera[(GameTag)858] == 66868 && ysera[(GameTag)4392] == 1,
            "LEG_CS3_033 official type/class/cost/stats/rarity/set/keywords/tags");
        Check(ysera.Implemented && ysera.ExcludeFromLegacyRandomPools &&
            EffectModules.ByDbfId.TryGetValue(113184, out string module) && module == "LEG_CS3_033",
            "LEG_CS3_033 already implemented and registered by the WildLegacyDragons twin");
        Check(WildLegal(ysera) && NotStandard(ysera), "LEG_CS3_033 Wild-legal and outside Standard");
        Card twin = Cards.FromId("CS3_033");
        Check(twin != null && twin.Implemented && twin.AssetId == 66868 && twin.Name == ysera.Name && twin.Cost == ysera.Cost &&
            twin.ATK == ysera.ATK && twin.Health == ysera.Health && twin.Text == ysera.Text,
            "CS3_033 twin shares the printed identity and implementation");

        // The five Dream tokens exist as implemented non-collectible cards. Their live 37.2 definitions are the
        // pinned overlay snapshots (DREAM_01 欢笑的姐妹 is the cost-2 3/5 Elusive Laughing Sister, tag 1211), while
        // the frozen legacy XML base row for DREAM_01 is the historical 3-Cost targeting version; generation must
        // use the live rows (Shaladrassil and HopefulDryad already do).
        Check(DreamIds.All(id => Cards.FromId(id) != null && Cards.FromId(id).Implemented && !Cards.FromId(id).Collectible),
            "DREAM_01..05 exist, are implemented as non-collectible Dream tokens");

        // Battlecry: add one of each live Dream card to hand; the LEG printing is the tested one.
        {
            var g = NewGame(p1Hand: new[] { "LEG_CS3_033" });
            var p = g.Player1; var enemy = g.Player2;
            var yseraEntity = Hand(p, "LEG_CS3_033");
            SetMana(p, 10, 0);
            Play(g, yseraEntity);
            Check(p.BoardZone.Count(m => m.Card.Id == "LEG_CS3_033") == 1, "LEG_CS3_033 is on the battlefield");
            Check(p.HandZone.Count == 5 && p.HandZone.Select(c => c.Card.Id).OrderBy(x => x, StringComparer.Ordinal)
                .SequenceEqual(DreamIds.OrderBy(x => x, StringComparer.Ordinal)), "LEG_CS3_033 adds exactly one of each Dream card");
            Check(DreamIds.All(id => p.HandZone.Single(c => c.Card.Id == id)[GameTag.DISPLAYED_CREATOR] == yseraEntity.Id),
                "each generated Dream card records Ysera as displayed creator");
            Check(enemy.HandZone.Count == 0 && enemy.DeckZone.Count == 20, "the opponent receives no Dream cards");

            // Official 37.2 token rows (overlay snapshots), including the live cost-2 Elusive Laughing Sister.
            Card sister = Hand(p, "DREAM_01").Card, awakens = Hand(p, "DREAM_02").Card, green = Hand(p, "DREAM_03").Card,
                dream = Hand(p, "DREAM_04").Card, nightmare = Hand(p, "DREAM_05").Card;
            Check(sister.AssetId == 340 && sister.Name == "Laughing Sister" && sister.Type == CardType.MINION && sister.Cost == 2 &&
                sister.ATK == 3 && sister.Health == 5 && sister.Class == CardClass.DREAM && sister[(GameTag)1211] == 1 &&
                sister.CantBeTargetedBySpells && sister.CantBeTargetedByHeroPowers,
                "generated DREAM_01 is the official 2-mana 3/5 Elusive Laughing Sister");
            Check(awakens.AssetId == 301 && awakens.Name == "Ysera Awakens" && awakens.Type == CardType.SPELL && awakens.Cost == 2 &&
                awakens.Class == CardClass.DREAM && awakens[GameTag.SPELL_SCHOOL] == 4, "generated DREAM_02 is the official 2-mana Nature Ysera Awakens");
            Check(green.AssetId == 489 && green.Type == CardType.MINION && green.Cost == 4 && green.ATK == 7 && green.Health == 6 &&
                green.Class == CardClass.DREAM && green.IsRace(Race.DRAGON), "generated DREAM_03 is the official 4-mana 7/6 Dragon");
            Check(dream.AssetId == 808 && dream.Name == "Dream" && dream.Type == CardType.SPELL && dream.Cost == 0 &&
                dream.Class == CardClass.DREAM && dream[GameTag.SPELL_SCHOOL] == 4, "generated DREAM_04 is the official 0-mana Nature Dream");
            Check(nightmare.AssetId == 217 && nightmare.Name == "Nightmare" && nightmare.Type == CardType.SPELL && nightmare.Cost == 0 &&
                nightmare.Class == CardClass.DREAM && nightmare[GameTag.SPELL_SCHOOL] == 6, "generated DREAM_05 is the official 0-mana Shadow Nightmare");

            // DREAM_01 Laughing Sister: 3/5 Elusive, cannot be targeted by either side's spells.
            SetMana(p, 10, 0);
            Play(g, Hand(p, "DREAM_01"));
            var sisterOnBoard = p.BoardZone.Single(m => m.Card.Id == "DREAM_01");
            Check(sisterOnBoard.AttackDamage == 3 && sisterOnBoard.Health == 5 && sisterOnBoard.CantBeTargetedBySpells &&
                sisterOnBoard.CantBeTargetedByHeroPowers, "generated DREAM_01 is a playable 3/5 Elusive Laughing Sister");

            // DREAM_03: 7/6 Dragon minion.
            SetMana(p, 10, 0);
            Play(g, Hand(p, "DREAM_03"));
            var greenOnBoard = p.BoardZone.Single(m => m.Card.Id == "DREAM_03");
            Check(greenOnBoard.AttackDamage == 7 && greenOnBoard.Health == 6 && greenOnBoard.IsRace(Race.DRAGON),
                "generated DREAM_03 is a playable 7/6 Dragon");

            // DREAM_04 Dream: return a minion (enemy) to its owner's hand, resetting its state.
            var returnTarget = OnBoard(enemy, "CS2_182");
            Generic.AddEnchantmentBlock(g, Cards.FromId("CS2_009e"), p.Hero, returnTarget);
            returnTarget.Damage = 1;
            Check(returnTarget.AttackDamage == 6 && returnTarget.BaseHealth == 7 && returnTarget.Health == 6 && returnTarget.HasTaunt,
                "DREAM_04 target fixture: buffed 6/7 Yeti with 1 damage and Taunt");
            SetMana(p, 10, 0);
            Play(g, Hand(p, "DREAM_04"), returnTarget);
            Check(returnTarget.Zone == enemy.HandZone && enemy.HandZone.Contains(returnTarget) &&
                returnTarget.AttackDamage == 4 && returnTarget.Health == 5 && returnTarget.Damage == 0 &&
                (returnTarget.AppliedEnchantments?.Count ?? 0) == 0 && !returnTarget.HasTaunt,
                "generated DREAM_04 returns the enemy minion to its owner's hand as a fresh printed Yeti");

            // DREAM_05 Nightmare: +5/+5 on an enemy minion; destroyed at the start of the caster's next turn.
            var nightmareTarget = OnBoard(enemy, "CS2_120"); // 2/3 Crocolisk
            SetMana(p, 10, 0);
            Play(g, Hand(p, "DREAM_05"), nightmareTarget);
            Check(nightmareTarget.AttackDamage == 7 && nightmareTarget.Health == 8 && nightmareTarget.BaseHealth == 8 &&
                HasEnchant(nightmareTarget, "DREAM_05e"), "generated DREAM_05 gives the enemy minion +5/+5 and attaches DREAM_05e");
            End(g); // end the caster's turn: the enemy's turn starts, the marked minion survives its own turn start
            Check(nightmareTarget.Zone == enemy.BoardZone && nightmareTarget.AttackDamage == 7, "Nightmare's target survives the start of the enemy's turn");
            End(g); // the caster's next turn starts: the marked minion is destroyed
            Check(nightmareTarget.Zone == enemy.GraveyardZone, "Nightmare destroys the marked minion at the start of the caster's next turn");

            // DREAM_02 Ysera Awakens: 5 damage to all characters except Ysera (the LEG printing here).
            var otherFriendly = p.BoardZone.Single(m => m.Card.Id == "DREAM_03");
            var enemyAwakenTarget = OnBoard(enemy, "CS2_182");
            var heroBefore = p.Hero.Damage; var enemyHeroBefore = enemy.Hero.Damage;
            int yseraHealth = Board(p, "LEG_CS3_033").Health;
            SetMana(p, 10, 0);
            Play(g, Hand(p, "DREAM_02"));
            Check(Board(p, "LEG_CS3_033").Zone == p.BoardZone && Board(p, "LEG_CS3_033").Health == yseraHealth &&
                Board(p, "LEG_CS3_033").Damage == 0, "DREAM_02 does not damage Ysera (LEG_CS3_033)");
            Check(p.Hero.Damage == heroBefore + 5 && enemy.Hero.Damage == enemyHeroBefore + 5,
                "DREAM_02 deals 5 damage to both heroes");
            Check(sisterOnBoard.Zone == p.GraveyardZone && otherFriendly.Health == 1 && otherFriendly.Damage == 5 &&
                enemyAwakenTarget.Zone == enemy.GraveyardZone,
                "DREAM_02 deals 5 damage to every non-Ysera minion: 3/5 and 4/5 die, the 7/6 survives at 1 Health");
            Check(!p.HandZone.Any(c => c.Card.Id.StartsWith("DREAM_", StringComparison.Ordinal)),
                "all five generated Dream cards were played");
        }

        // CORE_VAN_EX1_572 伊瑟拉: "At the end of your turn, get two random Dream cards." The shared WildLegacyDragons
        // generator now draws those from the same live tokens, so a random Laughing Sister is also the cost-2 Elusive one.
        bool sawSister = false;
        for (int seed = 1; seed <= 24; seed++)
        {
            var g = NewGame(p1Hand: new[] { "CORE_VAN_EX1_572" }, seed: seed);
            var p = g.Player1;
            var yseraEntity = Hand(p, "CORE_VAN_EX1_572");
            SetMana(p, 10, 0);
            Play(g, yseraEntity);
            End(g);
            var drawnDreams = p.HandZone.Where(c => c.Card.Id.StartsWith("DREAM_", StringComparison.Ordinal)).ToArray();
            Check(drawnDreams.Length == 2 && drawnDreams.All(c => c[GameTag.DISPLAYED_CREATOR] == yseraEntity.Id),
                "CORE_VAN_EX1_572 seed " + seed + ": two random Dream cards from Ysera");
            foreach (var d in drawnDreams)
            {
                Check(DreamIds.Contains(d.Card.Id), "random Dream card is one of DREAM_01..05");
                if (d.Card.Id == "DREAM_01")
                {
                    sawSister = true;
                    Check(d.Cost == 2 && d.Card.Cost == 2 && d.Card[(GameTag)1211] == 1 && d.Card.CantBeTargetedBySpells,
                        "CORE_VAN_EX1_572's random Laughing Sister is the live 2-mana Elusive token");
                }
                if (d.Card.Id == "DREAM_04" || d.Card.Id == "DREAM_05")
                    Check(d.Cost == 0, "random Dream/Nightmare is 0-Cost");
            }
        }
        Check(sawSister, "the seeded random Dream samples include DREAM_01 to check its live cost and Elusive tag");

        // Full hand: only the first Dream card fits; the other four are burned, and the game continues.
        {
            var hand = new List<string> { "LEG_CS3_033" };
            for (int i = 0; i < 9; i++) hand.Add("CS2_182");
            var g = NewGame(p1Hand: hand.ToArray());
            var p = g.Player1;
            Check(p.HandZone.Count == 10 && p.HandZone.IsFull, "full-hand fixture before Ysera");
            SetMana(p, 10, 0);
            Play(g, Hand(p, "LEG_CS3_033"));
            Check(p.HandZone.Count == 10 && p.HandZone.Count(c => c.Card.Id == "DREAM_01") == 1 &&
                p.HandZone.Count(c => c.Card.Id.StartsWith("DREAM_", StringComparison.Ordinal)) == 1,
                "full hand: only DREAM_01 is added, the other four Dream cards do not fit");
            Check(DreamIds.Skip(1).All(id => p.GraveyardZone.Count(c => c.Card.Id == id) == 1),
                "full hand: the four overflow Dream cards are burned to the graveyard");
            Check(p.BoardZone.Count(m => m.Card.Id == "LEG_CS3_033") == 1, "full hand: Ysera itself resolves and enters play");
        }
    }

    // ------------------------------------------------------------------ SC_412 恶火 (now implemented by the Starship batch)

    private static void StarshipBoundary()
    {
        // Official printed row: 4-mana 4/4 Paladin Rare Mechanical with AURA, "Starship" referenced tag, and the
        // conditional text "(Transforms if you launched a Starship this game.)". Its upgraded form is SC_412t
        // 恶蝠 (Hellbat): 4-mana 4/4 "Your other minions have +2 Attack and Rush."
        Card hellion = Cards.FromId("SC_412");
        Check(hellion.AssetId == 113855 && hellion.Name == "Hellion" && hellion.Type == CardType.MINION &&
            hellion.Class == CardClass.PALADIN && hellion.Cost == 4 && hellion.ATK == 4 && hellion.Health == 4 &&
            hellion.Rarity == Rarity.RARE && (int)hellion.Set == 1935 && hellion.Collectible &&
            hellion.IsRace(Race.MECHANICAL) && hellion[GameTag.AURA] == 1 && hellion[(GameTag)3458] == 1 &&
            hellion[(GameTag)1724] == 1 && hellion[(GameTag)1824] == 1 &&
            hellion.RefTags.TryGetValue((GameTag)3555, out int starshipRef) && starshipRef == 1 &&
            hellion.Text == "[x]Your other minions\nhave +1 Attack.\n<i>(Transforms if you launched\na <b>Starship</b> this game.)</i>",
            "SC_412 official printed row with the Starship transform condition");
        Card hellbat = Cards.FromId("SC_412t");
        Check(hellbat.AssetId == 113858 && hellbat.Name == "Hellbat" && hellbat.Type == CardType.MINION &&
            hellbat.Class == CardClass.PALADIN && hellbat.Cost == 4 && hellbat.ATK == 4 && hellbat.Health == 4 &&
            !hellbat.Collectible && hellbat[GameTag.AURA] == 1 &&
            hellbat.Text == "Your other minions have +2 Attack and <b>Rush</b>.", "SC_412t official upgraded form");

        // The Starship batch (StarshipRules + WildStarshipPaladin + WildStarshipPaladin token registrations) now implements
        // Hellion/Hellbat and the generic Starship build/launch tracking. Behaviour is proven in StarshipBatchProof.
        Check(hellion.Implemented && hellbat.Implemented && EffectModules.ByDbfId.ContainsKey(113855) &&
            EffectModules.ByDbfId.ContainsKey(113858), "SC_412 and SC_412t are implemented and registered by the Starship batch");
        Check(WildCatalog.IsConstructed("SC_412") && WildLegal(hellion) &&
            DeckbuildingRules.Eligible("ETC_080", hellion, FormatType.FT_WILD),
            "SC_412 is Wild constructed-legal and can be picked by E.T.C.'s band pool");
        Check(NotStandard(hellion), "SC_412 SPACE set is not Standard-legal");
        Card capacitor = Cards.FromId("SC_405");
        Check(capacitor != null && capacitor.Implemented && EffectModules.ByDbfId.ContainsKey(112866) &&
            WildCatalog.IsConstructed("SC_405") && WildLegal(capacitor) && NotStandard(capacitor),
            "SC_405 is implemented and Wild constructed-legal by the Starship batch");
        // The Starship expansion batch (WildStarshipSpaces, proof --starship-expansion-only) now scripts the launch
        // discounts, launch-trigger Pieces, Starport/Lift Off tokens, transform-in-hand Siege Tank/Thor and the
        // Starship-condition cards. They are implemented and Wild constructed-legal; only SC_400 (hero card) still waits.
        foreach (string id in new[] { "SC_401", "SC_403", "SC_404", "SC_406", "SC_407", "SC_408", "SC_409", "SC_410", "SC_411", "SC_413", "SC_414" })
        {
            Card starshipCard = Cards.FromId(id);
            Check(starshipCard != null && starshipCard.Implemented && EffectModules.ByDbfId.ContainsKey(starshipCard.AssetId) &&
                WildCatalog.IsConstructed(id) && WildLegal(starshipCard) && NotStandard(starshipCard),
                id + " Starship/launch support card is implemented by the Starship expansion batch and Wild constructed-legal");
        }
        // SC_400 Jim Raynor (Terran hero: relaunch every launched Starship) and SC_400p Stimpack are scripted by the
        // Starship expansion batch as well.
        Card raynor = Cards.FromId("SC_400");
        Check(raynor != null && raynor.Implemented && raynor.Type == CardType.HERO && EffectModules.ByDbfId.ContainsKey(112815) &&
            EffectModules.ByDbfId.ContainsKey(112818) && WildCatalog.IsConstructed("SC_400") && WildLegal(raynor) && NotStandard(raynor),
            "SC_400 Jim Raynor and SC_400p Stimpack are implemented by the Starship expansion batch and SC_400 is Wild constructed-legal");
    }
}
