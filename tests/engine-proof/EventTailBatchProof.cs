using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// Tail of the 37.2 event batch.
// WON_143 永恒融合怪 (Infinite Amalgam, dbf 102689): 4-mana Neutral Epic 2/4 All-type WONDERS (1898) Wild minion.
// Official zhCN text: "激励，暴怒，法术迸发，荣誉消灭，超杀：随机召唤一个法力值消耗为（1）的随从。"
// Official enUS text (facts/violet-hold-2026-09.json, the engine's printed data):
//   "[x]<b>Inspire, Frenzy, <b>Spellburst</b>,\nHonorable Kill, and Overkill:</b>\nSummon a random\n1-Cost minion."
// All five keyword listeners independently resolve the same action: summon one random 1-Cost minion from the shared
// match summon pool. Honorable Kill and Overkill are corroborated by hearthstone.wiki.gg: "Honorable Kill triggers when
// a minion or spell deals exact damage required to kill a character, during the owner's turn" (it also triggers when a
// hero is reduced to exactly 0, and Overkill does not trigger it); "Overkill ... activates whenever a card with the
// keyword deals damage to a character with less Health than the damage dealt during your turn" (any character,
// including friendly targets, and a defending minion on its controller's turn; see BEEEES!!! / Blast Wave rulings).
// BE_EVENT_104 最初的被腐蚀者 and BE_EVENT_105 堕落的霍鲁萨斯 are implemented by WildSpecialTailBatch (proof:
// SpecialTailProof) with the complete corrupted-card pool and Yogg-Saron's Wheel of Fate; this proof pins that boundary.
internal static class EventTailBatchProof
{
    private const string Amalgam = "WON_143";
    private const string Moonfire = "CS2_008";
    private const string Fireball = "CS2_029";
    private const string BloodfenRaptor = "CS2_172"; // 3/2
    private const string RiverCrocolisk = "CS2_120"; // 2/3
    private const string Wisp = "CS2_231";           // 1/1
    private const string KnifeJuggler = "NEW1_019";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "event-tail-batch: " + message);

    internal static void Run()
    {
        Registration();
        Inspire();
        ControllerOwnership();
        Frenzy();
        Spellburst();
        HonorableKill();
        Overkill();
        RandomOneCostPoolAndSummon();
        BoardFullAndHandUntouched();
        SilenceAndDeath();
        CloneSnapshotAndCopy();
        MultipleTriggersOneEvent();
        EventDependencyBlockers();
        Console.WriteLine("PASS event-tail-batch: WON_143 five keyword listeners, pool/board/silence/clone edges; BE_EVENT_104/105, corrupted pool and Wheel of Fate implemented (special-tail)");
    }

    // ------------------------------------------------------------------ helpers

    private static Game NewGame(CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.MAGE, int seed = 37,
        string[] p1Hand = null, string[] p2Hand = null)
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
        };
        var game = new Game(config);
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            foreach (var card in player.DeckZone.ToArray()) player.DeckZone.Remove(card);
        }
        foreach (string id in p1Hand ?? Array.Empty<string>()) AddToHand(game.Player1, id);
        foreach (string id in p2Hand ?? Array.Empty<string>()) AddToHand(game.Player2, id);
        return game;
    }

    private static IPlayable AddToHand(Controller player, string id)
    {
        var entity = Entity.FromCard(player, Cards.FromId(id));
        player.HandZone.Add(entity);
        return entity;
    }

    private static Minion OnBoard(Controller player, string id, int position = -1)
    {
        var minion = (Minion)Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });
        player.BoardZone.Add(minion, position);
        player.Game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    private static Minion Summon(Controller player, string id)
    {
        var minion = (Minion)Entity.FromCard(player, Cards.FromId(id));
        Generic.SummonBlock(player.Game, minion, -1, null);
        player.Game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    private static void GiveMana(Controller player, int mana = 10)
    {
        player.BaseMana = Math.Max(player.BaseMana, mana);
        player.UsedMana = 0;
        player.TemporaryMana = 0;
    }

    private static IPlayable Play(Game game, Controller player, IPlayable card, ICharacter target = null)
    {
        GiveMana(player);
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id
            && (target == null ? t.Target == null : t.Target?.Id == target.Id));
        Check(task != null, "play option for " + card.Card.Id + (target != null ? " on " + target.Card.Id : ""));
        Check(game.Process(task), "play accepted for " + card.Card.Id);
        return card;
    }

    private static IPlayable Play(Game game, Controller player, string id, ICharacter target = null)
    {
        var card = player.HandZone.FirstOrDefault(c => c.Card.Id == id) ?? AddToHand(player, id);
        return Play(game, player, card, target);
    }

    private static void HeroPower(Game game, Controller player, ICharacter target = null)
    {
        GiveMana(player);
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER
            && (target == null ? t.Target == null : t.Target?.Id == target.Id));
        Check(task != null, "hero power option for " + player.Name);
        Check(game.Process(task), "hero power accepted for " + player.Name);
    }

    private static void EndTurn(Game game) => Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn accepted");

    private static void Deal(Game game, Controller owner, IPlayable target, int amount)
    {
        new DamageTask(amount, EntityType.TARGET).Process(game, owner, owner.Hero, target, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
    }

    // Forced combat: the same AttackTask path used by Provoke / BEEEES!!! / Mass Hysteria. The controller argument is
    // the attacker's controller (AttackTask itself reads attacker.Controller); it lets a test attack with an enemy or
    // friendly minion without waiting for an ordinary attack option, exactly like the forced-combat cards do.
    private static void ForcedAttack(Game game, ICharacter attacker, ICharacter defender)
    {
        new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, attacker.Controller, (IEntity)attacker, (IPlayable)defender, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
    }

    // BoardZone.GetAll() hides untouchable minions (Dormant ones). A 1-Cost Dormant minion is a legal random summon and
    // occupies a board slot, so the proof reads the raw minion slots (indexer over Count) instead of the interactable view.
    private static Minion[] AllBoardMinions(Controller player)
    {
        var result = new Minion[player.BoardZone.Count];
        for (int i = 0; i < result.Length; i++) result[i] = player.BoardZone[i];
        return result;
    }

    private static int[] BoardIds(Controller player) => AllBoardMinions(player).Select(m => m.Id).ToArray();

    private static Minion[] NewBoardMinions(Controller player, int[] before) =>
        AllBoardMinions(player).Where(m => !before.Contains(m.Id)).ToArray();

    private static void CheckOneCostSummons(Minion[] summons, Controller owner, string context, int expected)
    {
        Check(summons.Length == expected, context + ": expected " + expected + " new minion(s), got " + summons.Length
            + " [" + string.Join(",", summons.Select(m => m.Card.Id)) + "]");
        foreach (var m in summons)
        {
            Check(m.Controller == owner, context + ": summon controlled by " + owner.Name);
            Check(m.Card.Type == CardType.MINION && m.Card.Cost == 1, context + ": random 1-Cost minion " + m.Card.Id
                + " has type " + m.Card.Type + " cost " + m.Card.Cost);
            Check(m.Card.Implemented, context + ": generated card is implemented (" + m.Card.Id + ")");
            Check(m.Card.Collectible, context + ": generated card is collectible (" + m.Card.Id + ")");
            Check(m.Card.Id != Amalgam, context + ": 4-Cost WON_143 is not in the 1-Cost pool");
        }
    }

    // ------------------------------------------------------------------ registration / printed data

    private static void Registration()
    {
        Card card = Cards.FromId(Amalgam);
        Check(card != null && card.Id == Amalgam && card.AssetId == 102689, "WON_143 dbf 102689 loaded");
        Check(card.Name == "Infinite Amalgam", "WON_143 facts name (official zhCN 永恒融合怪)");
        Check(card.Text == "[x]<b>Inspire, Frenzy, <b>Spellburst</b>,\nHonorable Kill, and Overkill:</b>\nSummon a random\n1-Cost minion.",
            "WON_143 printed text (official zhCN: 激励，暴怒，法术迸发，荣誉消灭，超杀：随机召唤一个法力值消耗为（1）的随从。)");
        Check(card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.EPIC && card.Collectible,
            "WON_143 minion / Neutral / Epic / collectible");
        Check(card.Cost == 4 && card.ATK == 2 && card.Health == 4, "WON_143 4-mana 2/4");
        Check((int)card.Set == 1898 && card[GameTag.CARD_SET] == 1898, "WON_143 WONDERS set 1898");
        Check(card.IsRace(Race.ALL) && card[GameTag.CARDRACE] == (int)Race.ALL, "WON_143 All-type race");
        Check(card.Overkill && card[GameTag.OVERKILL] == 1, "WON_143 Overkill tag");
        Check(card[GameTag.INSPIRE] == 1 && card[GameTag.FRENZY] == 1 && card[GameTag.SPELLBURST] == 1
            && card[GameTag.HONORABLE_KILL] == 1, "WON_143 Inspire/Frenzy/Spellburst/Honorable Kill tags");
        Check(card.Implemented && card.ExcludeFromLegacyRandomPools, "WON_143 implemented and out of frozen legacy pools");
        Check(EffectModules.ByDbfId.TryGetValue(102689, out string module) && module == Amalgam, "WON_143 effect module registered");
        Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(Amalgam), "WON_143 Wild printing and constructed admission");
        Check(!StandardSets.CollectibleIds.Contains(Amalgam) && !Cards.StandardSets.Contains(card.Set), "WON_143 stays out of Standard");
        Check(card.Power?.Trigger is MultiTrigger multi && multi.Count == 4, "WON_143 has Inspire/Frenzy/Spellburst/Honorable Kill listeners");
        Check(card.Power?.OverkillTask != null, "WON_143 Overkill task installed");
        Check(card.Power?.PowerTask == null && card.Power?.DeathrattleTask == null && card.Power?.Aura == null, "WON_143 has no unrelated power parts");
    }

    // ------------------------------------------------------------------ Inspire

    private static void Inspire()
    {
        // One trigger per use of the controller's hero power on their own turn; reusable each use, not once per turn.
        {
            var g = NewGame();
            var p = g.Player1;
            var won = OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            HeroPower(g, p, p.Opponent.Hero);
            var first = NewBoardMinions(p, before);
            CheckOneCostSummons(first, p, "Inspire first hero power", 1);
            Check(won.Zone == p.BoardZone && !won.IsDead, "WON_143 stays on board after Inspire");

            // A second hero-power use in the same turn (as allowed by Coldarra Drake / extra-use effects) fires again.
            p.Hero.HeroPower.IsExhausted = false;
            HeroPower(g, p, p.Opponent.Hero);
            var both = NewBoardMinions(p, before);
            CheckOneCostSummons(both, p, "Inspire second hero power same turn", 2);
        }
        // Only the controller's hero power; opponent's use on their turn does not fire the friendly WON_143.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            OnBoard(p, Amalgam);
            int[] pBefore = BoardIds(p);
            EndTurn(g);
            HeroPower(g, q, p.Hero);
            CheckOneCostSummons(NewBoardMinions(p, pBefore), p, "opponent hero power must not Inspire", 0);
        }
        // Two copies each listen independently for one hero power use.
        {
            var g = NewGame();
            var p = g.Player1;
            OnBoard(p, Amalgam);
            OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            HeroPower(g, p, p.Opponent.Hero);
            CheckOneCostSummons(NewBoardMinions(p, before), p, "two WON_143 copies Inspire independently", 2);
        }
    }

    // ------------------------------------------------------------------ controller ownership

    private static void ControllerOwnership()
    {
        // p2 owns WON_143: p1's hero power must not trigger it; p2's own hero power does, summoning on p2's board.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            OnBoard(q, Amalgam);
            int[] qBefore = BoardIds(q);
            HeroPower(g, p, q.Hero);
            CheckOneCostSummons(NewBoardMinions(q, qBefore), q, "opponent's hero power does not Inspire an enemy-owned WON_143", 0);
            EndTurn(g);
            HeroPower(g, q, p.Hero);
            CheckOneCostSummons(NewBoardMinions(q, qBefore), q, "enemy-owned WON_143 triggers for its own controller's hero power", 1);
        }
        // p2 owns WON_143 and attacks on p2's turn: exact lethal (Honorable Kill) and excess lethal (Overkill) each
        // summon on p2's board; p1's board receives none of them.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(q, Amalgam);
            var exact = OnBoard(p, BloodfenRaptor);
            var excess = OnBoard(p, Wisp);
            exact.AttackDamage = 0;
            excess.AttackDamage = 0;
            int[] qBefore = BoardIds(q);
            int[] pBefore = BoardIds(p);
            EndTurn(g);
            ForcedAttack(g, won, exact);
            ForcedAttack(g, won, excess);
            Check(exact.IsDead && exact.Health == 0, "enemy-owned WON_143 killed the 2-Health minion exactly");
            Check(excess.IsDead && excess.Health <= -1, "enemy-owned WON_143 overkilled the 1-Health minion");
            CheckOneCostSummons(NewBoardMinions(q, qBefore), q, "enemy-owned WON_143 Honorable Kill + Overkill summon for its controller", 2);
            Check(NewBoardMinions(p, pBefore).Length == 0, "the other player's board gets none of the enemy-owned WON_143 summons");
        }
    }

    // ------------------------------------------------------------------ Frenzy

    private static void Frenzy()
    {
        // Positive damage that leaves WON_143 alive triggers exactly once; a second nonlethal hit does not trigger again.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            Deal(g, q, won, 1);
            Check(won.Zone == p.BoardZone && won.Health == 3, "Frenzy: WON_143 survived the first 1 damage");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Frenzy after surviving damage", 1);
            Deal(g, q, won, 1);
            Check(won.Zone == p.BoardZone && won.Health == 2, "Frenzy: WON_143 survived the second 1 damage");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Frenzy is one-shot per minion", 1);
        }
        // Zero damage is not damage: it must neither arm nor spend Frenzy.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            Deal(g, q, won, 0);
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Frenzy ignores a zero-damage event", 0);
            Deal(g, q, won, 1);
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Frenzy still armed after zero damage", 1);
        }
        // Divine Shield absorbs the packet (no damage, no Frenzy, not spent); the next real damage triggers it once.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            won.HasDivineShield = true;
            int[] before = BoardIds(p);
            Deal(g, q, won, 1);
            Check(won.Health == 4 && !won.HasDivineShield, "Frenzy: Divine Shield absorbed the damage");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Frenzy does not trigger through Divine Shield", 0);
            Deal(g, q, won, 1);
            Check(won.Health == 3, "Frenzy: the next real damage landed");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Frenzy triggers after the shield is gone", 1);
        }
        // Lethal damage: WON_143 dies and never triggers Frenzy.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            Deal(g, q, won, 4);
            Check(won.Zone == p.GraveyardZone || won.IsDead, "Frenzy: 4 damage killed WON_143");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Frenzy does not trigger on lethal damage", 0);
        }
        // Enemy attack on the opponent's turn that leaves WON_143 alive still triggers Frenzy (Frenzy is not turn-gated).
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var wisp = OnBoard(q, Wisp);
            int[] before = BoardIds(p);
            EndTurn(g);
            ForcedAttack(g, wisp, won);
            Check(won.Zone == p.BoardZone && won.Health == 3, "Frenzy: enemy Wisp hit WON_143 for 1 on the opponent's turn");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Frenzy fires on damage from an enemy attack", 1);
        }
        // A brand-new / resummoned WON_143 starts with a fresh Frenzy.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var first = OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            Deal(g, q, first, 1);
            Check(NewBoardMinions(p, before).Length == 1, "Frenzy first instance triggered");
            first.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var second = OnBoard(p, Amalgam);
            int[] beforeSecond = BoardIds(p);
            Deal(g, q, second, 1);
            CheckOneCostSummons(NewBoardMinions(p, beforeSecond), p, "resummoned WON_143 has fresh Frenzy", 1);
        }
    }

    // ------------------------------------------------------------------ Spellburst

    private static void Spellburst()
    {
        // After the controller casts a spell: one summon and the keyword is spent; a second spell does nothing.
        {
            var g = NewGame(p1Hand: new[] { Moonfire, Moonfire });
            var p = g.Player1;
            var won = OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            Play(g, p, Moonfire, p.Opponent.Hero);
            Check(won[GameTag.SPELLBURST] == 0, "Spellburst: SPELLBURST tag spent after the first spell");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Spellburst after a friendly spell", 1);
            Play(g, p, Moonfire, p.Opponent.Hero);
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Spellburst fires only once", 1);
        }
        // An opponent's spell does not trigger the friendly Spellburst.
        {
            var g = NewGame(p2Hand: new[] { Moonfire });
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            EndTurn(g);
            Play(g, q, Moonfire, p.Hero);
            Check(won[GameTag.SPELLBURST] == 1, "opponent spell leaves friendly SPELLBURST live");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "opponent spell does not trigger friendly Spellburst", 0);
        }
        // A spell that kills WON_143 removes the listener before the after-spell dispatch: no Spellburst, no summon.
        {
            var g = NewGame(p1Hand: new[] { Fireball });
            var p = g.Player1;
            var won = OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            Play(g, p, Fireball, won);
            Check(won.IsDead, "Fireball killed WON_143");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Spellburst does not trigger when the spell kills its owner", 0);
        }
        // Two copies each fire once for the same spell; a second spell triggers neither.
        {
            var g = NewGame(p1Hand: new[] { Moonfire, Moonfire });
            var p = g.Player1;
            OnBoard(p, Amalgam);
            OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            Play(g, p, Moonfire, p.Opponent.Hero);
            CheckOneCostSummons(NewBoardMinions(p, before), p, "two WON_143 copies Spellburst on one spell", 2);
            Play(g, p, Moonfire, p.Opponent.Hero);
            CheckOneCostSummons(NewBoardMinions(p, before), p, "both Spellbursts spent", 2);
        }
        // A freshly played (fresh entity) WON_143 has a fresh Spellburst after the first one was spent.
        {
            var g = NewGame(p1Hand: new[] { Moonfire, Moonfire, Amalgam });
            var p = g.Player1;
            var first = OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            Play(g, p, Moonfire, p.Opponent.Hero);
            CheckOneCostSummons(NewBoardMinions(p, before), p, "first WON_143 Spellburst spent", 1);
            first.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Play(g, p, Amalgam);
            var fresh = p.BoardZone.GetAll().Single(m => m.Card.Id == Amalgam);
            before = BoardIds(p);
            Play(g, p, Moonfire, p.Opponent.Hero);
            Check(fresh[GameTag.SPELLBURST] == 0, "freshly played WON_143 has a fresh Spellburst");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "freshly played WON_143 Spellburst fires", 1);
        }
    }

    // ------------------------------------------------------------------ Honorable Kill

    private static void HonorableKill()
    {
        // Enemy minion, exact lethal (WON_143's 2 Attack kills a 2-Health minion): one summon, not two.
        // The dummy attacker has 0 Attack so WON_143 takes no damage here: Frenzy cannot confound the Honorable Kill count.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var raptor = OnBoard(q, BloodfenRaptor); // 3/2
            raptor.AttackDamage = 0;
            int[] before = BoardIds(p);
            ForcedAttack(g, won, raptor);
            Check(raptor.IsDead && raptor.Zone == q.GraveyardZone, "Honorable Kill: 2 damage killed the 3/2 exactly");
            Check(won.Zone == p.BoardZone && won.Health == 4, "Honorable Kill: dummy dealt no retaliation damage");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Honorable Kill exact lethal minion summon", 1);
        }
        // Underkill: 2 damage to a 3-Health minion leaves it alive: no summon.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var croc = OnBoard(q, RiverCrocolisk); // 2/3
            croc.AttackDamage = 0;
            int[] before = BoardIds(p);
            ForcedAttack(g, won, croc);
            Check(croc.Zone == q.BoardZone && croc.Health == 1, "Honorable Kill: 2 damage to a 2/3 is underkill");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "underkill does not summon", 0);
        }
        // Overkill: 2 damage to a 1-Health minion is excess, so Overkill (not Honorable Kill) gives exactly one summon.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var wisp = OnBoard(q, Wisp); // 1/1
            wisp.AttackDamage = 0;
            int[] before = BoardIds(p);
            ForcedAttack(g, won, wisp);
            Check(wisp.IsDead && wisp.Health <= -1, "Overkill: 2 damage to a 1-Health Wisp left it below 0");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Overkill (not Honorable Kill) gives exactly one summon", 1);
        }
        // Divine Shield prevents the exact-lethal packet: no Honorable Kill; the second hit (shield gone) kills exactly.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var raptor = OnBoard(q, BloodfenRaptor); // 3/2
            raptor.AttackDamage = 0;
            raptor.HasDivineShield = true;
            int[] before = BoardIds(p);
            ForcedAttack(g, won, raptor);
            Check(raptor.Zone == q.BoardZone && raptor.Health == 2 && !raptor.HasDivineShield, "Divine Shield absorbed WON_143's 2 damage");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Divine Shield packet is not an Honorable Kill", 0);
            ForcedAttack(g, won, raptor);
            Check(raptor.IsDead && raptor.Health == 0, "second hit killed the unshielded 2-Health raptor exactly");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Honorable Kill after the shield is gone", 1);
        }
        // Friendly exact kill (forced combat; the WON_143 controller is the current player): a friendly 2-Health minion attacks
        // WON_143, WON_143's 2 damage kills it exactly. Official: Honorable Kill triggers for any character, including
        // friendly minions (hearthstone.wiki.gg/wiki/Honorable_Kill; Keen Reflex / hero power wiping own tokens).
        {
            var g = NewGame();
            var p = g.Player1;
            var won = OnBoard(p, Amalgam);
            var own = OnBoard(p, BloodfenRaptor); // 3/2, friendly
            own.AttackDamage = 0; // isolate Honorable Kill from the Frenzy the 3 Attack would also trigger
            int[] before = BoardIds(p);
            ForcedAttack(g, own, won);
            Check(own.IsDead && own.Health == 0, "friendly 3/2 died to WON_143's exact 2 damage");
            Check(won.Zone == p.BoardZone && won.Health == 4, "dummy friendly attacker dealt no damage to WON_143");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Honorable Kill triggers on a friendly exact kill", 1);
        }
        // Hero target: exact lethal to the enemy hero (2 Health, 2 Attack) triggers Honorable Kill.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            q.Hero.Damage = q.Hero.BaseHealth - 2;
            int[] before = BoardIds(p);
            ForcedAttack(g, won, q.Hero);
            Check(q.Hero.Health == 0 && q.Hero.IsDead, "enemy hero was reduced to exactly 0 Health");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Honorable Kill triggers on exact lethal to the enemy hero", 1);
        }
        // Hero target overkill (1 Health, 2 Attack): Overkill triggers, Honorable Kill does not; exactly one summon.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            q.Hero.Damage = q.Hero.BaseHealth - 1;
            int[] before = BoardIds(p);
            ForcedAttack(g, won, q.Hero);
            Check(q.Hero.Health == -1 && q.Hero.IsDead, "enemy hero was overkilled to -1 Health");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Overkill on the enemy hero gives exactly one summon (no extra Honorable Kill)", 1);
        }
        // Repeatable: WON_143 attacks two 2-Health minions in the same turn; the second exact kill still triggers
        // even though WON_143 dies to the second retaliation (Honorable Kill triggers before death, even if the
        // source is about to die; hearthstone.wiki.gg/wiki/Honorable_Kill notes). The second enemy has 4 Attack so
        // WON_143 dies outright (4 Health -> 0), which also keeps lethal-damage Frenzy out of the count.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var a = OnBoard(q, BloodfenRaptor);
            var b = OnBoard(q, BloodfenRaptor);
            a.AttackDamage = 0;
            b.AttackDamage = 4;
            int[] before = BoardIds(p);
            ForcedAttack(g, won, a);
            Check(won.Zone == p.BoardZone && won.Health == 4, "first exact kill left WON_143 unhurt");
            Check(NewBoardMinions(p, before).Length == 1, "first Honorable Kill summon");
            ForcedAttack(g, won, b);
            Check(b.IsDead && b.Health == 0, "second 2-Health minion killed exactly");
            Check(won.IsDead && won.Zone == p.GraveyardZone, "WON_143 died to the second retaliation");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Honorable Kill still triggers on the killing blow that kills WON_143", 2);
        }
        // Owner's-turn rule: enemy attacks into WON_143 on the opponent's turn; WON_143's exact lethal retaliation is
        // not an Honorable Kill (and its Overkill is not an Overkill either). 0 Attack keeps Frenzy out. No summon.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var exact = OnBoard(q, BloodfenRaptor); // 3/2
            exact.AttackDamage = 0;
            int[] before = BoardIds(p);
            EndTurn(g);
            ForcedAttack(g, exact, won);
            Check(exact.IsDead && exact.Health == 0, "on the opponent's turn WON_143's retaliation killed the 3/2 exactly");
            Check(won.Zone == p.BoardZone && won.Health == 4, "the dummy attacker dealt no damage");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Honorable Kill is gated to the controller's turn", 0);
        }
        // Spell damage is not WON_143's damage: Moonfire (1 damage) kills an enemy 1/1 exactly. Spellburst fires once,
        // but WON_143's Honorable Kill must not fire off the spell's damage (exactly one summon).
        {
            var g = NewGame(p1Hand: new[] { Moonfire });
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var wisp = OnBoard(q, Wisp);
            int[] before = BoardIds(p);
            Play(g, p, Moonfire, wisp);
            Check(wisp.IsDead && wisp.Health == 0, "Moonfire killed the enemy Wisp exactly");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "a spell's exact lethal does not trigger WON_143's Honorable Kill (Spellburst only)", 1);
        }
        // Defender-side exact lethal on the controller's own turn (forced combat like BEEEES!!! attacking own WON_143):
        // an enemy 2-Health minion attacks WON_143 during WON_143's controller's turn; WON_143's retaliation is exact
        // lethal and is an Honorable Kill. 0 Attack keeps Frenzy out of this isolated count.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var raptor = OnBoard(q, BloodfenRaptor);
            raptor.AttackDamage = 0;
            int[] before = BoardIds(p);
            ForcedAttack(g, raptor, won); // current player is still p1: forced combat on WON_143's controller's turn
            Check(raptor.IsDead && raptor.Health == 0, "defending WON_143 dealt exact lethal retaliation on its controller's turn");
            Check(won.Zone == p.BoardZone && won.Health == 4, "WON_143 was not hurt by the dummy attacker");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Honorable Kill fires when WON_143 is the defending source on its controller's turn", 1);
        }
    }

    // ------------------------------------------------------------------ Overkill

    private static void Overkill()
    {
        // Excess damage to an enemy minion (2 Attack into a 1-Health Wisp) triggers one summon. 0 Attack on the dummy
        // victim keeps Frenzy out of the isolated Overkill count.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var wisp = OnBoard(q, Wisp);
            wisp.AttackDamage = 0;
            int[] before = BoardIds(p);
            ForcedAttack(g, won, wisp);
            Check(wisp.IsDead && wisp.Health <= -1, "Overkill: Wisp left at negative Health");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Overkill after excess lethal damage", 1);
        }
        // Defending on the controller's own turn (forced combat; same as BEEEES!!! on own Linecracker / Provoke):
        // enemy 1/1 attacks WON_143 on p1's turn; WON_143's 2 damage overkills it. No attack action was taken by WON_143.
        // A 0-Attack dummy cannot hurt WON_143, so Frenzy is not involved in this isolated Overkill count.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var wisp = OnBoard(q, Wisp);
            wisp.AttackDamage = 0;
            int[] before = BoardIds(p);
            ForcedAttack(g, wisp, won);
            Check(wisp.IsDead && wisp.Health <= -1, "Overkill: attacking Wisp was overkilled by the defending WON_143");
            Check(won.Zone == p.BoardZone && won.Health == 4, "WON_143 took no damage from the dummy");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Overkill fires for a defending WON_143 on its controller's turn", 1);
        }
        // Friendly overkill on the controller's turn (friendly 1/1 attacks WON_143 in forced combat): Overkill,
        // not Honorable Kill (2 damage into 1 Health), gives exactly one summon.
        {
            var g = NewGame();
            var p = g.Player1;
            var won = OnBoard(p, Amalgam);
            var own = OnBoard(p, Wisp);
            own.AttackDamage = 0;
            int[] before = BoardIds(p);
            ForcedAttack(g, own, won);
            Check(own.IsDead && own.Health <= -1, "friendly Wisp was overkilled by WON_143");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Overkill triggers on a friendly excess kill", 1);
        }
        // Underkill never triggers Overkill.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var croc = OnBoard(q, RiverCrocolisk); // 2/3
            croc.AttackDamage = 0;
            int[] before = BoardIds(p);
            ForcedAttack(g, won, croc);
            Check(croc.Zone == q.BoardZone && croc.Health == 1, "Overkill: 2 damage into 3 Health is underkill");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "underkill does not trigger Overkill", 0);
        }
        // Exact lethal is Honorable Kill, not Overkill: exactly one summon.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var raptor = OnBoard(q, BloodfenRaptor); // 3/2
            raptor.AttackDamage = 0;
            int[] before = BoardIds(p);
            ForcedAttack(g, won, raptor);
            Check(raptor.IsDead && raptor.Health == 0, "exact lethal left the raptor at exactly 0");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "exact lethal gives a single summon (no Overkill bonus)", 1);
        }
        // Opponent's turn: enemy 1/1 attacks WON_143 on p2's turn; WON_143 overkills it, but Overkill is gated to the
        // source controller's turn, so no summon. 0 Attack keeps Frenzy out.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var wisp = OnBoard(q, Wisp);
            wisp.AttackDamage = 0;
            int[] before = BoardIds(p);
            EndTurn(g);
            ForcedAttack(g, wisp, won);
            Check(wisp.IsDead && wisp.Health <= -1, "WON_143 overkilled the attacker on the opponent's turn");
            Check(won.Zone == p.BoardZone && won.Health == 4, "the dummy attacker dealt no damage");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Overkill is gated to the controller's turn", 0);
        }
        // The Overkill source dying to retaliation still triggers (hook runs during the lethal damage packet).
        // WON_143 attacks a 1-Health minion with 4 Attack on the enemy side; the enemy hits back for 4 and kills WON_143.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var brute = OnBoard(q, BloodfenRaptor);
            brute.AttackDamage = 4; // 4/1: WON_143 overkills it for 2, then dies to the 4 Attack retaliation.
            brute.BaseHealth = 1;
            brute.Health = 1;
            Check(brute.Health == 1 && brute.AttackDamage == 4, "fixture: enemy 4/1");
            int[] before = BoardIds(p);
            ForcedAttack(g, won, brute);
            Check(brute.IsDead && brute.Health == -1, "Overkill: 2 damage overkilled the 1-Health 4/1");
            Check(won.IsDead && won.Zone == p.GraveyardZone, "WON_143 died to the 4 Attack retaliation");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Overkill still triggers when WON_143 dies to retaliation", 1);
        }
        // Mixed exact + excess on the same turn: both distinct keywords each summon once.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var exact = OnBoard(q, BloodfenRaptor); // 3/2 -> exact 2 is Honorable Kill
            var excess = OnBoard(q, Wisp);          // 1/1 -> 2 is Overkill
            exact.AttackDamage = 0;
            excess.AttackDamage = 0;
            int[] before = BoardIds(p);
            ForcedAttack(g, won, exact);
            ForcedAttack(g, won, excess);
            Check(won.Zone == p.BoardZone && won.Health == 4, "the dummy targets dealt no damage back");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Honorable Kill and Overkill each fire once on one turn", 2);
        }
    }

    // ------------------------------------------------------------------ random 1-Cost pool, determinism, AFTER_SUMMON

    private static void RandomOneCostPoolAndSummon()
    {
        // Determinism by seed: the same WON_143 action in two identical games yields the same summoned card.
        {
            string[] SummonedFor(int seed)
            {
                var g = NewGame(seed: seed, p1Hand: new[] { Moonfire });
                var p = g.Player1;
                OnBoard(p, Amalgam);
                int[] before = BoardIds(p);
                Play(g, p, Moonfire, p.Opponent.Hero);
                return NewBoardMinions(p, before).Select(m => m.Card.Id).ToArray();
            }
            string[] a = SummonedFor(101);
            string[] b = SummonedFor(101);
            Check(a.Length == 1 && a.SequenceEqual(b), "random 1-Cost summon is deterministic for a fixed seed");
        }
        // Candidate sweep: every observed summon is an implemented 1-Cost minion controlled by the owner, and the
        // random choice is not a single fixed card. The shared summon pool contains only implemented match cards.
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int seed = 1; seed <= 24; seed++)
            {
                var g = NewGame(seed: seed);
                var p = g.Player1;
                OnBoard(p, Amalgam);
                int[] before = BoardIds(p);
                HeroPower(g, p, p.Opponent.Hero);
                var summons = NewBoardMinions(p, before);
                CheckOneCostSummons(summons, p, "pool seed " + seed, 1);
                seen.Add(summons[0].Card.Id);
            }
            Check(seen.Count >= 2, "random 1-Cost pool is not a fixed card (saw " + seen.Count + " distinct in 24 samples)");
        }
        // AFTER_SUMMON fires for the summoned 1-Cost minion: Knife Juggler (after you summon a minion, deal 1 damage to
        // a random enemy) is on board; Fireblast hits the enemy hero for 1 and Inspire's summon adds the Juggler ping.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var juggler = OnBoard(p, KnifeJuggler);
            Check(juggler.Card.Implemented && juggler.Card.Name.Contains("Juggler", StringComparison.OrdinalIgnoreCase), "Knife Juggler fixture implemented");
            int beforeDamage = q.Hero.Damage;
            int[] before = BoardIds(p);
            HeroPower(g, p, q.Hero);
            var summons = NewBoardMinions(p, before);
            CheckOneCostSummons(summons, p, "Inspire summon with Knife Juggler", 1);
            Check(q.Hero.Damage == beforeDamage + 2, "AFTER_SUMMON fired for the Inspire summon (Fireblast 1 + Knife Juggler 1)");
        }
        // A summoned 1-Cost minion does NOT resolve its Battlecry. With the fixed seed 12 the pool picks KAR_009 Babbling
        // Book (1/1, Battlecry: Add a random Mage spell to your hand); its summon must leave the owner's hand untouched.
        {
            var g = NewGame(seed: 12);
            var p = g.Player1;
            var q = g.Player2;
            OnBoard(p, Amalgam);
            int handBefore = p.HandZone.Count;
            int[] before = BoardIds(p);
            HeroPower(g, p, q.Hero);
            var summons = NewBoardMinions(p, before);
            CheckOneCostSummons(summons, p, "Battlecry minion summon", 1);
            Check(summons[0].Card.Id == "KAR_009" && summons[0].Card[GameTag.BATTLECRY] == 1,
                "fixture: seed 12 summons KAR_009 Babbling Book (Battlecry)");
            Check(p.HandZone.Count == handBefore, "summoned 1-Cost Battlecry minion did not resolve its Battlecry (hand untouched)");
        }
    }

    private static void BoardFullAndHandUntouched()
    {
        // Full friendly board: Inspire's summon fails cleanly (no crash, no extra board entity, no hand card).
        {
            var g = NewGame(p1Hand: new[] { Moonfire });
            var p = g.Player1;
            var won = OnBoard(p, Amalgam);
            for (int i = 0; i < 6; i++) OnBoard(p, Wisp);
            Check(p.BoardZone.Count == 7, "fixture: friendly board full");
            int handBefore = p.HandZone.Count;
            int[] before = BoardIds(p);
            HeroPower(g, p, p.Opponent.Hero);
            Check(p.BoardZone.Count == 7 && BoardIds(p).SequenceEqual(before), "Inspire summon on a full board leaves the board unchanged");
            Check(p.HandZone.Count == handBefore, "Inspire summon on a full board does not add cards to hand");
            Check(g.State == State.RUNNING, "full-board Inspire summon does not crash or end the game");
            // Spellburst through a spell on the same full board also fails cleanly.
            Play(g, p, Moonfire, p.Opponent.Hero);
            Check(p.BoardZone.Count == 7 && BoardIds(p).SequenceEqual(before), "Spellburst summon on a full board leaves the board unchanged");
            Check(p.HandZone.Count == handBefore - 1, "Spellburst on a full board only consumed the cast Moonfire");
            Check(g.State == State.RUNNING, "full-board Spellburst summon does not crash");
        }
        // Hand untouched by a normal success: no card is added to the owner's hand by the summon itself.
        {
            var g = NewGame();
            var p = g.Player1;
            OnBoard(p, Amalgam);
            int handBefore = p.HandZone.Count;
            HeroPower(g, p, p.Opponent.Hero);
            Check(AllBoardMinions(p).Count(m => m.Card.Cost == 1) == 1, "summon put the 1-Cost minion on the board");
            Check(p.HandZone.Count == handBefore, "summon leaves the owner's hand count unchanged");
        }
    }

    // ------------------------------------------------------------------ Silence and death remove every keyword

    private static void SilenceAndDeath()
    {
        // Silence removes all five keyword effects: no Inspire, Frenzy, Spellburst, Honorable Kill or Overkill.
        {
            var g = NewGame(p1Hand: new[] { Moonfire });
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            won.Silence();
            g.DeathProcessingAndAuraUpdate();
            Check(won.IsSilenced && won[GameTag.SPELLBURST] == 0 && won[GameTag.INSPIRE] == 0, "silence cleared WON_143 keyword tags");
            int[] before = BoardIds(p);
            // Enemy minions have 0 Attack so WON_143 survives the two attacks; both are on p1's turn.
            var exact = OnBoard(q, BloodfenRaptor); // 3/2
            var excess = OnBoard(q, Wisp);          // 1/1
            exact.AttackDamage = 0;
            excess.AttackDamage = 0;
            ForcedAttack(g, won, exact); // exact lethal would be Honorable Kill
            ForcedAttack(g, won, excess); // excess lethal would be Overkill
            Check(exact.IsDead && excess.IsDead, "silenced WON_143 still killed both enemies");
            Deal(g, q, won, 1); // would be Frenzy
            Play(g, p, Moonfire, q.Hero); // would be Spellburst
            HeroPower(g, p, q.Hero); // would be Inspire
            Check(won.Zone == p.BoardZone, "silenced WON_143 is still on the board");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "silence removes all five WON_143 keyword triggers", 0);
        }
        // A dead WON_143 (killed by damage) cannot trigger: no Frenzy on the lethal packet, and later spell/hero power do nothing.
        {
            var g = NewGame(p1Hand: new[] { Moonfire });
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            Deal(g, q, won, 4);
            Check(won.IsDead && won.Zone == p.GraveyardZone, "WON_143 died to 4 damage");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "lethal damage does not trigger Frenzy", 0);
            Play(g, p, Moonfire, q.Hero);
            HeroPower(g, p, q.Hero);
            CheckOneCostSummons(NewBoardMinions(p, before), p, "a dead WON_143 no longer listens to spells or hero powers", 0);
        }
    }

    // ------------------------------------------------------------------ clone / snapshot / copy

    private static void CloneSnapshotAndCopy()
    {
        // Spend Spellburst only (no damage to WON_143): Frenzy and Inspire remain live, Spellburst is spent.
        // CloneExact and SaveSnapshot/LoadSnapshot must preserve that live trigger state.
        {
            var g = NewGame(p1Hand: new[] { Moonfire, Moonfire, Moonfire });
            var p = g.Player1;
            var won = OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            Play(g, p, Moonfire, p.Opponent.Hero);
            CheckOneCostSummons(NewBoardMinions(p, before), p, "original: Spellburst spent once", 1);
            var clone = g.CloneExact(history: true);
            var loaded = Game.LoadSnapshot(g.SaveSnapshot());
            foreach (var (variant, name) in new[] { (clone, "CloneExact"), (loaded, "snapshot") })
            {
                var vp = variant.Player1;
                var vq = variant.Player2;
                var vwon = vp.BoardZone.GetAll().Single(m => m.Card.Id == Amalgam);
                Check(vwon[GameTag.SPELLBURST] == 0, name + ": spent SPELLBURST stays spent");
                int[] vBefore = BoardIds(vp);
                // Copy a spell into hand for the variant and cast it: spent Spellburst must not fire.
                AddToHand(vp, Moonfire);
                Play(variant, vp, Moonfire, vq.Hero);
                CheckOneCostSummons(NewBoardMinions(vp, vBefore), vp, name + ": spent Spellburst stays silent after clone/snapshot", 0);
                // Frenzy was never spent: a nonlethal hit still fires once.
                Deal(variant, vq, vwon, 1);
                CheckOneCostSummons(NewBoardMinions(vp, vBefore), vp, name + ": unspent Frenzy still fires once after clone/snapshot", 1);
                // Inspire still fires on the controller's hero power.
                HeroPower(variant, vp, vq.Hero);
                CheckOneCostSummons(NewBoardMinions(vp, vBefore), vp, name + ": unspent Inspire still fires after clone/snapshot", 2);
            }
        }
        // Resummon/reset: after every one-shot keyword was spent, a fresh entity from the card definition is live again.
        {
            var g = NewGame(p1Hand: new[] { Moonfire, Moonfire, Amalgam });
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            Play(g, p, Moonfire, q.Hero); // spends Spellburst, summons #1
            Deal(g, q, won, 1);           // spends Frenzy, summons #2
            CheckOneCostSummons(NewBoardMinions(p, before), p, "original spent both one-shot triggers", 2);
            won.Destroy();
            g.DeathProcessingAndAuraUpdate();
            var fresh = OnBoard(p, Amalgam);
            int[] freshBefore = BoardIds(p);
            Deal(g, q, fresh, 1); // fresh Frenzy
            Play(g, p, Moonfire, q.Hero); // fresh Spellburst
            CheckOneCostSummons(NewBoardMinions(p, freshBefore), p, "fresh entity has live Frenzy and Spellburst", 2);
        }
        // Board copy of a spent-Spellburst WON_143: Spellburst is live board state, so a board copy stays spent
        // (shared SpellburstRules/Copy.cs rule). A fresh summon from the definition starts from the printed keyword.
        {
            var g = NewGame(p1Hand: new[] { Moonfire, Moonfire, Moonfire });
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            Play(g, p, Moonfire, q.Hero);
            Check(won[GameTag.SPELLBURST] == 0, "original Spellburst spent before copy");
            var copied = (Minion)Generic.Copy(p, p.Hero, won, Zone.PLAY);
            g.DeathProcessingAndAuraUpdate();
            Check(copied != null && copied.Card.Id == Amalgam && copied[GameTag.SPELLBURST] == 0, "board copy carries the spent SPELLBURST tag");
            int[] copyBefore = BoardIds(p);
            Play(g, p, Moonfire, q.Hero);
            CheckOneCostSummons(NewBoardMinions(p, copyBefore), p, "spent Spellburst on the board copy does not fire", 0);
        }
    }

    // ------------------------------------------------------------------ several applicable triggers for one event

    private static void MultipleTriggersOneEvent()
    {
        // Moonfire on own WON_143: 1 damage leaves it alive, so Frenzy fires during the spell; after the spell resolves
        // Spellburst fires too. Two independent summons for one spell. Neither is Honorable Kill/Overkill (the spell,
        // not WON_143, is the damage source).
        {
            var g = NewGame(p1Hand: new[] { Moonfire });
            var p = g.Player1;
            var won = OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            Play(g, p, Moonfire, won);
            Check(won.Zone == p.BoardZone && won.Health == 3, "Moonfire dealt 1 to WON_143 and it survived");
            Check(won[GameTag.SPELLBURST] == 0, "Spellburst spent by the same Moonfire");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Frenzy + Spellburst both summon for one self-damage spell", 2);
        }
        // A hero power that damages WON_143 (Mage Fireblast on own WON_143, 1 damage, survives): Inspire + Frenzy both
        // fire for one hero-power use. Order gives two independent summons.
        {
            var g = NewGame();
            var p = g.Player1;
            var won = OnBoard(p, Amalgam);
            int[] before = BoardIds(p);
            HeroPower(g, p, won);
            Check(won.Zone == p.BoardZone && won.Health == 3, "Fireblast dealt 1 to own WON_143 and it survived");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Inspire + Frenzy both summon for one self-damaging hero power", 2);
        }
        // Forced combat where the defending WON_143 takes real damage and survives: a 3/2 attacker hits it on its
        // controller's turn; WON_143 takes 3 (Frenzy fires) and retaliates 2 exact (Honorable Kill fires). Two summons.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var raptor = OnBoard(q, BloodfenRaptor); // 3/2, real 3 Attack
            int[] before = BoardIds(p);
            ForcedAttack(g, raptor, won);
            Check(won.Zone == p.BoardZone && won.Health == 1, "defending WON_143 took 3 and survived at 1");
            Check(raptor.IsDead && raptor.Health == 0, "WON_143's 2 damage killed the 3/2 exactly");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Frenzy + Honorable Kill both summon for one combat", 2);
        }
        // Forced combat with a real 1-Attack Wisp attacking the defending WON_143 on its controller's turn: WON_143
        // takes 1 (Frenzy fires) and overkills the 1/1 (Overkill fires). Two summons.
        {
            var g = NewGame();
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var wisp = OnBoard(q, Wisp); // 1/1, real 1 Attack
            int[] before = BoardIds(p);
            ForcedAttack(g, wisp, won);
            Check(won.Zone == p.BoardZone && won.Health == 3, "defending WON_143 took 1 and survived");
            Check(wisp.IsDead && wisp.Health <= -1, "WON_143's 2 damage overkilled the 1/1");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "Frenzy + Overkill both summon for one combat", 2);
        }
        // A spell that kills WON_143 triggers none of Frenzy/Spellburst (and the spell is not WON_143's damage).
        {
            var g = NewGame(p1Hand: new[] { Fireball });
            var p = g.Player1;
            var q = g.Player2;
            var won = OnBoard(p, Amalgam);
            var wisp = OnBoard(q, Wisp);
            int[] before = BoardIds(p);
            Play(g, p, Fireball, won);
            Check(won.IsDead && wisp.Zone == q.BoardZone, "Fireball killed WON_143; the enemy Wisp was untouched");
            CheckOneCostSummons(NewBoardMinions(p, before), p, "lethal spell on WON_143 triggers no summon", 0);
        }
    }

    // ------------------------------------------------------------------ event dependency boundary (not faked)

    private static void EventDependencyBlockers()
    {
        // BE_EVENT_104 最初的被腐蚀者 and BE_EVENT_105 堕落的霍鲁萨斯 are implemented by WildSpecialTailBatch: the holding
        // watcher + complete 33-card corrupted pool, and the played-an-Old-God condition + Yogg-Saron's Wheel of Fate
        // (DMF_004 and its six outcome tokens). Their behaviour is proved in SpecialTailProof; this proof pins the
        // catalog boundary so the event batch never regresses to collection-only gaps.
        Card firstCorrupted = Cards.FromId("BE_EVENT_104");
        Check(firstCorrupted != null && WildCatalog.IsPrinting(firstCorrupted), "BE_EVENT_104 is a known event printing");
        Check(firstCorrupted.Implemented && WildCatalog.IsConstructed("BE_EVENT_104"),
            "BE_EVENT_104 is implemented and constructed-admitted by the special-tail batch");
        Card horusath = Cards.FromId("BE_EVENT_105");
        Check(horusath != null && WildCatalog.IsPrinting(horusath), "BE_EVENT_105 is a known event printing");
        Check(horusath.Implemented && WildCatalog.IsConstructed("BE_EVENT_105"),
            "BE_EVENT_105 is implemented and constructed-admitted by the special-tail batch");
        // Wheel of Fate: Yogg-Saron, Master of Fate and all six official wheel outcomes are registered with scripts.
        Card yogg = Cards.FromId("DMF_004");
        Check(yogg != null && yogg.Implemented && WildCatalog.IsConstructed("DMF_004"),
            "DMF_004 Yogg-Saron, Master of Fate is implemented and constructed-admitted");
        foreach (string outcome in new[] { "DMF_004t1", "DMF_004t2", "DMF_004t3", "DMF_004t4", "DMF_004t5", "DMF_004t6" })
        {
            Card wheel = Cards.FromId(outcome);
            Check(wheel != null && wheel.Implemented && !wheel.Collectible, outcome + " Wheel of Fate outcome is implemented as a non-collectible token");
        }
        // Corrupted pool: both previously missing official members now carry executable scripts in WildSpecialTailBatch;
        // the full 33-card pool is pinned and exercised by SpecialTailProof.
        foreach (string supplied in new[] { "DMF_105t", "SCH_199t26t" })
        {
            Card corrupted = Cards.FromId(supplied);
            Check(corrupted != null && corrupted[(GameTag)1551] == 1, supplied + " is a printed CORRUPTED pool member");
            Check(corrupted.Implemented, supplied + " now has an executable script (special-tail batch)");
        }
    }
}
