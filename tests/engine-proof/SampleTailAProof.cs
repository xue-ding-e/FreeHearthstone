using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

/// <summary>
/// Runtime proofs for WildSampleTailA, the mech-paladin / feedback sample tail batch:
/// 石炉守备官 (AV_343 + AV_343e), 忙碌机器人 (WORK_002 + WORK_002e), 安保自动机 (TSC_928 + TSC_928e),
/// 雷达探测 (TSC_079) and 频率振荡机 (ETC_106 + ETC_106e).
/// Deterministic: fixed seeds, no client files, no network.
/// </summary>
internal static class SampleTailAProof
{
    private static readonly (string Id, int Dbf, string ZhCn)[] Collectibles =
    {
        ("AV_343", 70265, "石炉守备官"), ("WORK_002", 110751, "忙碌机器人"), ("TSC_928", 72338, "安保自动机"),
        ("TSC_079", 76250, "雷达探测"), ("ETC_106", 92249, "频率振荡机"),
    };

    private static readonly (string Id, int Dbf)[] Enchantments =
    {
        ("AV_343e", 71152), ("WORK_002e", 110752), ("TSC_928e", 72887), ("ETC_106e", 95141),
    };

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "sample-tail-a: " + message);

    internal static void Run()
    {
        Registration();
        StonehearthVindicator();
        BusyBot();
        SecurityAutomaton();
        RadarDetector();
        FrequencyOscillator();
        Console.WriteLine("PASS sample-tail-a: AV_343 石炉守备官, WORK_002 忙碌机器人, TSC_928 安保自动机, TSC_079 雷达探测, ETC_106 频率振荡机 (+ AV_343e/WORK_002e/TSC_928e/ETC_106e)");
    }

    // ------------------------------------------------------------------ helpers

    private static Game NewGame(CardClass p1 = CardClass.PALADIN, CardClass p2 = CardClass.MAGE, int seed = 37)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = p1, Player2HeroClass = p2,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
        });
        game.StartGame();
        // The engine deals an opening hand; replace both sides with the exact fixture for each proof.
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            foreach (var card in player.DeckZone.ToArray()) player.DeckZone.Remove(card);
            player.BaseMana = 10;
            player.UsedMana = 0;
            player.TemporaryMana = 0;
        }
        return game;
    }

    private static IPlayable Hand(Controller player, string id)
    {
        var entity = Entity.FromCard(player, Cards.FromId(id));
        player.HandZone.Add(entity);
        return entity;
    }

    // Adds in deck-index order: callers pass bottom-to-top, so the first card added is the bottom card.
    private static IPlayable DeckBottom(Controller player, string id)
    {
        var entity = Entity.FromCard(player, Cards.FromId(id));
        player.DeckZone.Add(entity);
        return entity;
    }

    private static string DeckIds(Controller player) => string.Join(",", player.DeckZone.Select(p => p.Card.Id));

    private static bool SameCards(string left, string right) =>
        left.Split(',').OrderBy(id => id, StringComparer.Ordinal).SequenceEqual(right.Split(',').OrderBy(id => id, StringComparer.Ordinal));

    private static int AuraCount(Controller player, string enchantmentId) =>
        player.AppliedEnchantments?.Count(e => e.Card.Id == enchantmentId) ?? 0;

    private static int BuffCount(Minion minion, string enchantmentId) =>
        minion.AppliedEnchantments?.Count(e => e.Card.Id == enchantmentId) ?? 0;

    // ------------------------------------------------------------------ registration / admission

    private static void Registration()
    {
        foreach (var (id, dbf, zhCn) in Collectibles)
        {
            Card card = Cards.FromId(id);
            Check(card != null && card.AssetId == dbf && card.Id == id && card.Name.Length > 0, id + " " + zhCn + " loaded at DBF " + dbf);
            Check(card.Implemented, id + " Implemented");
            Check(card.ExcludeFromLegacyRandomPools, id + " excluded from legacy random pools");
            Check(EffectModules.ByDbfId.TryGetValue(dbf, out string module) && module == id, id + " registered effect module");
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(id), id + " Wild printing and constructed-admitted");
            Check(Cards.IsFormatLegal(card, FormatType.FT_WILD), id + " legal in Wild decks");
            Check(!WildCatalog.IsAdmitted(id), id + " does not change the frozen booster-wave catalog");
            Check(!Cards.FormatTypeCards(FormatType.FT_WILD).Contains(card) && !Cards.FormatTypeCards(FormatType.FT_STANDARD).Contains(card),
                id + " stays out of the frozen legacy random pools");
            Check(!StandardSets.CollectibleIds.Contains(id) && !Cards.StandardSets.Contains(card.Set)
                && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD) && !OfflinePoolPolicy.Load().IsStandard(card),
                id + " " + zhCn + " is not Standard-legal in the 37.2 meta");
        }
        foreach (var (id, dbf) in Enchantments)
        {
            Card card = Cards.FromId(id);
            Check(card != null && card.AssetId == dbf && card.Id == id, id + " loaded at DBF " + dbf);
            Check(card.Implemented && card.ExcludeFromLegacyRandomPools, id + " registered as an excluded effect module");
            Check(EffectModules.ByDbfId.TryGetValue(dbf, out string module) && module == id, id + " registered effect module");
            Check(!card.Collectible && !WildCatalog.IsPrinting(card) && !WildCatalog.IsConstructed(id)
                && !Cards.IsFormatLegal(card, FormatType.FT_WILD), id + " stays an uncollectible, non-deck enchantment");
        }
        Check(Collectibles.Length == 5 && Enchantments.Length == 4, "five cards and four official enchantments registered");
    }

    // ------------------------------------------------------------------ AV_343 石炉守备官

    private static Game VindicatorGame(out Controller player, IEnumerable<string> deck, out IPlayable vindicator, int seed = 37)
    {
        var g = NewGame(CardClass.PALADIN, seed: seed);
        player = g.Player1;
        vindicator = Hand(player, "AV_343");
        foreach (string id in deck) DeckBottom(player, id);
        return g;
    }

    private static void StonehearthVindicator()
    {
        // Basic tutor: only the 2-Cost spell is eligible; the 4-Cost spell, weapon and minions stay in the deck.
        {
            var g = VindicatorGame(out var p, new[] { "CS2_024", "CS2_029", "CS2_106", "CS2_182", "CS2_120" }, out var av);
            var other = Hand(p, "CS2_029"); // an unrelated 4-Cost spell already in hand must keep its cost
            var deckBefore = DeckIds(p);
            Core2026Proof.PlayEntity(g, p, av);
            Check(p.UsedMana == 3 && p.BoardZone.Single(m => m.Card.Id == "AV_343").AttackDamage == 3,
                "AV_343 is a 3-Cost 3/1 body whose Battlecry still fires");
            var drawn = p.HandZone.SingleOrDefault(c => c.Card.Id == "CS2_024");
            Check(drawn != null && drawn.Zone == p.HandZone, "AV_343 draws the eligible 2-Cost spell Frostbolt (CS2_024)");
            Check(drawn.Cost == 0, "drawn spell costs (0) for the rest of this turn");
            Check(drawn.AppliedEnchantments?.Any(e => e.Card.Id == "AV_343e" && e.IsOneTurnActive) == true,
                "drawn spell carries the official one-turn AV_343e enchantment");
            Check(other.Cost == 4 && other.Zone == p.HandZone, "another spell already in hand is unaffected");
            Check(p.DeckZone.Count == 4 && DeckIds(p) == "CS2_029,CS2_106,CS2_182,CS2_120",
                "non-spells and the 4-Cost spell remain in the deck, in place");
            Check(p.HandZone.Count == 2 && p.Hero.Health == 30 && p.Opponent.Hero.Health == 30, "one card drawn so far; no fatigue damage");
            Check(g.OneTurnEffectEnchantments.Count == 1, "exactly one one-turn cost enchantment is scheduled");

            // Play the drawn spell this turn: it is paid at 0 and the other spell still costs 4.
            Core2026Proof.PlayEntity(g, p, drawn, p.Opponent.Hero);
            Check(p.UsedMana == 0 && drawn[GameTag.TAG_LAST_KNOWN_COST_IN_HAND] == 0,
                "the discounted spell is paid at (0) mana");
            Check(p.Opponent.Hero.Damage == 3 && p.Opponent.Hero.IsFrozen, "Frostbolt resolves normally (3 damage and Freeze)");
            Check(other.Cost == 4 && other.Zone == p.HandZone, "the unrelated hand spell still costs (4) after the discounted spell is played");
            Check(drawn.Zone == p.GraveyardZone, "the played spell went to the graveyard");
        }

        // Expiry: the cost (0) effect ends with the turn even when the spell is kept in hand.
        {
            var g = VindicatorGame(out var p, new[] { "CS2_024" }, out var av);
            Core2026Proof.PlayEntity(g, p, av);
            var drawn = p.HandZone.Single(c => c.Card.Id == "CS2_024");
            Check(drawn.Cost == 0 && AuraCountAll(drawn) == 1, "Frostbolt in hand costs (0) with AV_343e attached");
            var clone = g.CloneExact(history: true);
            var loaded = Game.LoadSnapshot(g.SaveSnapshot());
            Check(Canonical.State(g) == Canonical.State(clone) && Canonical.State(g) == Canonical.State(loaded),
                "cloned and snapshot-loaded games keep the AV_343e cost state");
            var cloneDrawn = clone.Player1.HandZone.Single(c => c.Card.Id == "CS2_024");
            var loadedDrawn = loaded.Player1.HandZone.Single(c => c.Card.Id == "CS2_024");
            Check(cloneDrawn.Cost == 0 && loadedDrawn.Cost == 0, "drawn spell still costs (0) in the clone and snapshot");

            Core2026Proof.End(g); // end the caster's turn: one-turn effects expire in MainCleanUp
            Check(drawn.Zone == p.HandZone && drawn.Cost == 2, "the kept spell returns to its printed (2) cost at end of turn");
            Check(AuraCountAll(drawn) == 0 && g.OneTurnEffectEnchantments.Count == 0,
                "AV_343e and the one-turn overlay expire at end of turn");
            Check(!CostRules.HasTurnExpiry(g, g.Turn), "no cost overlay is left to expire at the end of a later turn");

            Core2026Proof.End(clone); // same end-of-turn expiry in the cloned game
            Check(cloneDrawn.Cost == 2 && clone.Player1.HandZone.Contains(cloneDrawn),
                "clone expires the discount on its own end of turn");
            Core2026Proof.End(loaded);
            Check(loadedDrawn.Cost == 2 && loaded.Player1.HandZone.Contains(loadedDrawn),
                "snapshot-loaded game expires the discount on its own end of turn");
            Core2026Proof.End(g);
            Core2026Proof.End(g);
            Check(drawn.Zone == p.HandZone && drawn.Cost == 2, "the spell still costs (2) on the caster's next turn");
        }

        // Current cost is what counts: a printed 4-Cost spell reduced to 3 by a deck cost modifier becomes eligible,
        // is drawn and costs (0) this turn, then returns to its reduced (3) cost after the turn.
        {
            var g = VindicatorGame(out var p, new[] { "CS2_029", "CS2_182" }, out var av);
            var fireball = (Playable)p.DeckZone.Single(c => c.Card.Id == "CS2_029");
            Check(fireball.Card.Cost == 4 && fireball.Cost == 4, "Fireball starts as a 4-Cost spell in the deck");
            CostRules.AddModifier(fireball, EffectOperator.SUB, 1);
            Check(fireball.Cost == 3, "current deck cost is reduced to (3)");
            Core2026Proof.PlayEntity(g, p, av);
            Check(fireball.Zone == p.HandZone && p.HandZone.Contains(fireball), "AV_343 tutors by current cost: the reduced 4-Cost spell is drawn");
            Check(fireball.Cost == 0 && AuraCountAll(fireball) == 1, "current-cost tutor then applies the (0) this turn enchantment");
            Check(p.DeckZone.Count == 1 && p.DeckZone.Single().Card.Id == "CS2_182", "the minion stays in the deck");
            Core2026Proof.End(g);
            Check(fireball.Zone == p.HandZone && fireball.Cost == 3, "after the turn the spell returns to its reduced (3) current cost");
        }

        // Random uniform tutor among several eligible spells; ineligible cards are never chosen.
        {
            var seen = new HashSet<string>();
            for (int seed = 1; seed <= 24; seed++)
            {
                var g = VindicatorGame(out var p, new[] { "CS2_024", "TSC_079", "CS2_029", "CS2_182", "CS2_106" }, out var av, seed);
                Core2026Proof.PlayEntity(g, p, av);
                var drawnIds = p.HandZone.Select(c => c.Card.Id).ToArray();
                Check(drawnIds.Length == 1 && (drawnIds[0] == "CS2_024" || drawnIds[0] == "TSC_079"),
                    "AV_343 draws exactly one of the two eligible spells (seed " + seed + ")");
                Check(p.HandZone.Single().Cost == 0, "every tutored spell costs (0) this turn");
                Check(p.DeckZone.Count == 4 && p.DeckZone.Any(c => c.Card.Id == "CS2_029")
                    && p.DeckZone.Any(c => c.Card.Id == "CS2_182") && p.DeckZone.Any(c => c.Card.Id == "CS2_106"),
                    "ineligible spell, minion and weapon stay in the deck");
                seen.Add(drawnIds[0]);
            }
            Check(seen.SetEquals(new[] { "CS2_024", "TSC_079" }), "both eligible spells are selected across seeds (uniform random tutor)");
        }

        // No eligible spell: nothing is drawn, no fatigue, normal hand/deck state.
        {
            var g = VindicatorGame(out var p, new[] { "CS2_029", "CS2_182", "CS2_106" }, out var av);
            Core2026Proof.PlayEntity(g, p, av);
            Check(p.HandZone.Count == 0 && p.DeckZone.Count == 3 && p.Hero.Health == 30 && p.Opponent.Hero.Health == 30,
                "no eligible spell: no draw and no fatigue");
            Check(DeckIds(p) == "CS2_029,CS2_182,CS2_106", "no eligible spell: every deck card stays in place");
        }
        {
            var g = VindicatorGame(out var p, Array.Empty<string>(), out var av);
            Core2026Proof.PlayEntity(g, p, av);
            Check(p.HandZone.Count == 0 && p.DeckZone.Count == 0 && p.Hero.Health == 30,
                "empty deck: AV_343 draws nothing and takes no fatigue");
        }

        // Normal overdraw: Brann doubles the Battlecry; the first draw fills a 10-card hand and the second burns.
        {
            var g = NewGame(CardClass.PALADIN);
            var p = g.Player1;
            var brann = Hand(p, "LOE_077");
            Core2026Proof.PlayEntity(g, p, brann);
            Check(p.BoardZone.Any(m => m.Card.Id == "LOE_077"), "Brann Bronzebeard (double Battlecry) is on the board");
            var av = Hand(p, "AV_343");
            for (int i = 0; i < 9; i++) Hand(p, "CS2_182");
            Check(p.HandZone.Count == 10, "hand is full before playing AV_343");
            DeckBottom(p, "CS2_024");        // eligible Frostbolt
            DeckBottom(p, "TSC_079");        // eligible Radar Detector
            DeckBottom(p, "CS2_182");        // ineligible minion
            Core2026Proof.PlayEntity(g, p, av);
            Check(p.HandZone.Count == 10, "the first doubled draw fills the hand to 10 and the second is burned");
            var discounted = p.HandZone.Where(c => c.Card.Id == "CS2_024" || c.Card.Id == "TSC_079").ToArray();
            Check(discounted.Length == 1 && discounted[0].Cost == 0 && AuraCountAll(discounted[0]) == 1,
                "the spell that entered the hand costs (0) this turn");
            var burned = p.GraveyardZone.Where(c => c.Card.Id == "CS2_024" || c.Card.Id == "TSC_079").ToArray();
            Check(burned.Length == 1 && burned[0].Zone == p.GraveyardZone,
                "the over-drawn spell is burned to the graveyard, not kept in hand");
            Check(burned[0].AppliedEnchantments == null || burned[0].AppliedEnchantments.Count == 0,
                "a burned spell gets no AV_343e cost enchantment");
            Check(burned[0].Cost == 2 && burned[0][GameTag.ZONE] == (int)Zone.GRAVEYARD,
                "the burned spell keeps its printed (2) cost and carries no cost (0) overlay");
            Check(p.DeckZone.Count == 1 && p.DeckZone.Single().Card.Id == "CS2_182", "both eligible spells left the deck");
            Check(burned[0].Card.Id != discounted[0].Card.Id, "the burned and kept spells are the two different eligible cards");
        }
    }

    private static int AuraCountAll(IPlayable card) =>
        card.AppliedEnchantments?.Count(e => e.Card.Id == "AV_343e") ?? 0;

    // ------------------------------------------------------------------ WORK_002 忙碌机器人

    private static void BusyBot()
    {
        // Snapshot of current Attack == 1: buffs each 1-Attack friendly minion once (+1/+1), leaves 0/2/4-Attack
        // friendly minions, the enemy board and the 3-Attack Busy-Bot itself alone.
        {
            var g = NewGame(CardClass.PALADIN);
            var p = g.Player1;
            var wisp = Core2026Proof.Summon(p, "CS2_231");             // 1/1 -> 2/2
            var attendant = Core2026Proof.Summon(p, "CS2_235");         // Northshire Cleric 1/3, damaged to 2 Health -> 2/4 with 1 damage
            int attendantAttack = attendant.AttackDamage, attendantHealth = attendant.Health;
            Check(wisp.AttackDamage == 1 && wisp.Health == 1, "CS2_231 Wisp is a 1/1 friendly minion");
            Check(attendantAttack == 1 && attendantHealth == 3, "CS2_235 Northshire Cleric is a 1/3 friendly minion");
            attendant.Damage = 1;
            var yeti = Core2026Proof.Summon(p, "CS2_182");             // 4/5
            var croc = Core2026Proof.Summon(p, "CS2_120");             // 2/3
            var shieldbearer = Core2026Proof.Summon(p, "EX1_100");     // Lorewalker Cho 0/4
            var enemyWisp = Core2026Proof.Summon(p.Opponent, "CS2_231"); // enemy 1/1
            Check(yeti.AttackDamage == 4 && croc.AttackDamage == 2 && shieldbearer.AttackDamage == 0,
                "setup: friendly 4-, 2- and 0-Attack minions");
            int crocAttack = croc.AttackDamage, crocHealth = croc.Health;
            int shieldAttack = shieldbearer.AttackDamage, shieldHealth = shieldbearer.Health;

            var busy = (Minion)Hand(p, "WORK_002");
            Core2026Proof.PlayEntity(g, p, busy);
            Check(p.UsedMana == 2 && busy.Zone == p.BoardZone && busy.AttackDamage == 3 && busy.Health == 2,
                "Busy-Bot is a 3/2 body for 2 mana and is not a 1-Attack minion itself");
            Check(wisp.AttackDamage == 2 && wisp.Health == 2 && BuffCount(wisp, "WORK_002e") == 1,
                "a 1/1 friendly minion gets exactly +1/+1 (the new 2-Attack is not selected again)");
            Check(attendant.AttackDamage == 2 && attendant.Health == 3 && attendant.Damage == 1 && BuffCount(attendant, "WORK_002e") == 1,
                "a damaged 1-Attack minion gains +1/+1 (max and current Health both rise by 1, damage stays)");
            Check(yeti.AttackDamage == 4 && yeti.Health == 5 && BuffCount(yeti, "WORK_002e") == 0, "a 4-Attack friendly minion is untouched");
            Check(croc.AttackDamage == crocAttack && croc.Health == crocHealth && BuffCount(croc, "WORK_002e") == 0,
                "a 2-Attack friendly minion is untouched");
            Check(shieldbearer.AttackDamage == shieldAttack && shieldbearer.Health == shieldHealth && BuffCount(shieldbearer, "WORK_002e") == 0,
                "a 0-Attack friendly minion is untouched");
            Check(enemyWisp.AttackDamage == 1 && enemyWisp.Health == 1 && BuffCount(enemyWisp, "WORK_002e") == 0,
                "an enemy 1-Attack minion is untouched");
            Check(BuffCount(busy, "WORK_002e") == 0, "Busy-Bot's own 3/2 body is not buffed");
            Check(p.BoardZone.Sum(m => BuffCount(m, "WORK_002e")) == 2, "exactly the two 1-Attack friendly minions were buffed");

            // Buffs are permanent across turns.
            Core2026Proof.End(g);
            Core2026Proof.End(g);
            Check(wisp.AttackDamage == 2 && wisp.Health == 2 && attendant.AttackDamage == 2 && attendant.Health == 3
                && BuffCount(wisp, "WORK_002e") == 1 && BuffCount(attendant, "WORK_002e") == 1,
                "the +1/+1 buffs are permanent and remain on the next turn");

            var clone = g.CloneExact(history: true);
            Check(Canonical.State(g) == Canonical.State(clone), "clone preserves the Busy-Bot buff state");
            Check(((Minion)clone.IdEntityDic[wisp.Id]).AttackDamage == 2 && ((Minion)clone.IdEntityDic[attendant.Id]).Health == 3,
                "cloned minions keep the WORK_002e stats");
        }

        // A Divine Shield 1-Attack minion gets +1/+1 and keeps the shield.
        {
            var g = NewGame(CardClass.PALADIN);
            var p = g.Player1;
            var shielded = Core2026Proof.Summon(p, "EX1_008"); // Argent Squire, 1/1 Divine Shield
            Check(shielded.HasDivineShield && shielded.AttackDamage == 1 && shielded.Health == 1, "setup: shielded 1/1");
            Core2026Proof.Play(g, p, "WORK_002");
            Check(shielded.AttackDamage == 2 && shielded.Health == 2 && shielded.HasDivineShield && BuffCount(shielded, "WORK_002e") == 1,
                "a Divine Shield 1-Attack minion gets +1/+1 and keeps Divine Shield");
        }

        // "your minions" includes Busy-Bot itself when its Attack is exactly 1 at resolution. A -2 Attack hand
        // enchantment (official EDR_495e) makes the played Busy-Bot a 1-Attack minion before its Battlecry.
        {
            var g = NewGame(CardClass.PALADIN);
            var p = g.Player1;
            var wisp = Core2026Proof.Summon(p, "CS2_231");
            var busy = (Minion)Hand(p, "WORK_002");
            Generic.AddEnchantmentBlock(g, Cards.FromId("EDR_495e"), p.Hero, busy);
            Check(busy.AttackDamage == 1 && busy.Health == 2, "setup: the Busy-Bot in hand is a 1/2 minion under a -2 Attack modifier");
            Core2026Proof.PlayEntity(g, p, busy);
            Check(busy.Zone == p.BoardZone && busy.AttackDamage == 2 && busy.Health == 3 && BuffCount(busy, "WORK_002e") == 1,
                "Busy-Bot itself was a 1-Attack minion at resolution and received +1/+1");
            Check(wisp.AttackDamage == 2 && wisp.Health == 2, "the other 1-Attack friendly minion was buffed too");
            Core2026Proof.End(g);
            Core2026Proof.End(g);
            Check(busy.AttackDamage == 2 && busy.Health == 3 && BuffCount(busy, "WORK_002e") == 1
                && wisp.AttackDamage == 2 && wisp.Health == 2,
                "the self-buff is permanent: Busy-Bot stays 2/3 (3/2 under -2 Attack plus +1/+1) on the next turn; actual busy="
                + busy.AttackDamage + "/" + busy.Health);
        }
    }

    // ------------------------------------------------------------------ TSC_928 安保自动机

    private static void SecurityAutomaton()
    {
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        // Playing the Automaton itself: it is a Mech, but its own "after summon" trigger is not live for its entry.
        var a = (Minion)Core2026Proof.Play(g, p, "TSC_928");
        Check(a.Zone == p.BoardZone && a.AttackDamage == 1 && a.Health == 3 && BuffCount(a, "TSC_928e") == 0,
            "playing Security Automaton does not trigger itself (+1/+1 is not applied to its own summon)");

        // Playing another friendly Mech triggers it.
        var played = (Minion)Core2026Proof.Play(g, p, "EX1_556"); // Harvest Golem, a Mech
        Check(a.AttackDamage == 2 && a.Health == 4 && BuffCount(a, "TSC_928e") == 1,
            "after you play another friendly Mech, Security Automaton gains +1/+1");
        Check(played.AttackDamage == 2 && played.Health == 3 && BuffCount(played, "TSC_928e") == 0, "the summoned Harvest Golem is not buffed");

        // Non-Mechs and enemy Mechs never trigger it.
        Core2026Proof.Play(g, p, "CS2_182"); // Chillwind Yeti, non-Mech
        Check(a.AttackDamage == 2 && a.Health == 4, "playing a friendly non-Mech does not trigger Security Automaton");
        var enemyMech = Core2026Proof.Summon(p.Opponent, "EX1_556");
        Check(enemyMech.Zone == p.Opponent.BoardZone && a.AttackDamage == 2 && a.Health == 4,
            "an enemy Mech never triggers a friendly Security Automaton");

        // Any friendly summon path counts: direct summon (spell/hero/effect summon) and a Deathrattle token.
        var summoned = Core2026Proof.Summon(p, "EX1_556");
        Check(summoned.Zone == p.BoardZone && a.AttackDamage == 3 && a.Health == 5 && BuffCount(a, "TSC_928e") == 2,
            "a friendly Mech summoned by an effect triggers the +1/+1");
        Core2026Proof.Kill(g, played);
        Check(played.Zone == p.GraveyardZone && p.BoardZone.Any(m => m.Card.Id == "skele21"),
            "Harvest Golem's Deathrattle summons the 2/1 Damaged Golem (skele21, a Mech token)");
        Check(a.AttackDamage == 4 && a.Health == 6 && BuffCount(a, "TSC_928e") == 3,
            "the Deathrattle-summoned Mech token triggers the +1/+1");

        // A second Automaton does not buff itself, but an existing Automaton triggers on its summon.
        var b = (Minion)Core2026Proof.Play(g, p, "TSC_928");
        Check(a.AttackDamage == 5 && a.Health == 7 && b.AttackDamage == 1 && b.Health == 3 && BuffCount(b, "TSC_928e") == 0,
            "the existing Automaton triggers on the second Automaton's summon; the second one does not buff itself");

        // Another Mech triggers each Automaton once.
        Core2026Proof.Play(g, p, "EX1_556");
        Check(a.AttackDamage == 6 && a.Health == 8 && BuffCount(a, "TSC_928e") == 5,
            "every Automaton accumulates one +1/+1 per friendly Mech summoned after it");
        Check(b.AttackDamage == 2 && b.Health == 4 && BuffCount(b, "TSC_928e") == 1,
            "the second Automaton also gains +1/+1 for the new Mech");

        // Clone: trigger subscriptions and accumulated stats survive an exact clone; both copies react to a new Mech.
        var clone = g.CloneExact(history: true);
        Check(Canonical.State(g) == Canonical.State(clone), "clone preserves Security Automaton stats and enchantments");
        Core2026Proof.Play(g, p, "EX1_556");
        Core2026Proof.Play(clone, clone.Player1, "EX1_556");
        Check(a.AttackDamage == 7 && a.Health == 9 && b.AttackDamage == 3 && b.Health == 5,
            "the original Automatons gain +1/+1 for the new Mech");
        Check(((Minion)clone.IdEntityDic[a.Id]).AttackDamage == 7 && ((Minion)clone.IdEntityDic[a.Id]).Health == 9
            && ((Minion)clone.IdEntityDic[b.Id]).AttackDamage == 3 && ((Minion)clone.IdEntityDic[b.Id]).Health == 5,
            "the cloned Automatons keep their stats and trigger for the cloned game's new Mech");

        // A dead Automaton no longer triggers; the surviving one still does.
        Core2026Proof.Kill(g, a);
        Check(!p.BoardZone.Contains(a) && a.Zone == p.GraveyardZone, "the first Automaton dies");
        Core2026Proof.Play(g, p, "EX1_556");
        Check(b.AttackDamage == 4 && b.Health == 6 && BuffCount(b, "TSC_928e") == 3,
            "after the first Automaton dies, the surviving one still gains +1/+1 for a new friendly Mech");
    }

    // ------------------------------------------------------------------ TSC_079 雷达探测

    private static void AddRadarDeck(Controller p) =>
        // bottom -> top: bottom five = [Yeti(non-Mech), ETC_106(Mech), Frostbolt, Fiery War Axe, Harvest Golem(Mech)].
        AddDeck(p, "CS2_182", "ETC_106", "CS2_024", "CS2_106", "EX1_556",
            "CS2_120", "CS2_179", "CS2_029", "CS2_182", "CS2_182", "CS2_182");

    private static void AddDeck(Controller p, params string[] ids)
    {
        foreach (string id in ids) DeckBottom(p, id);
    }

    private static void RadarDetector()
    {
        // Scan the bottom five, draw both Mechs among them (top-down in the window), leave other cards and cards
        // above the window in the deck, then shuffle the remaining deck (even though only two cards were drawn).
        {
            var g = NewGame(CardClass.PALADIN, seed: 1);
            var p = g.Player1;
            var radar = Hand(p, "TSC_079");
            AddRadarDeck(p);
            const string unshuffled = "CS2_182,CS2_024,CS2_106,CS2_120,CS2_179,CS2_029,CS2_182,CS2_182,CS2_182";
            Check(DeckIds(p) == "CS2_182,ETC_106,CS2_024,CS2_106,EX1_556,CS2_120,CS2_179,CS2_029,CS2_182,CS2_182,CS2_182",
                "setup: known bottom five and six cards above them");

            var clone = g.CloneExact(history: true);
            var loaded = Game.LoadSnapshot(g.SaveSnapshot());
            Core2026Proof.PlayEntity(g, p, radar);
            Check(radar.Zone == p.GraveyardZone && p.UsedMana == 2, "Radar Detector resolves for its 2 mana and goes to the graveyard");
            Check(p.HandZone.Select(c => c.Card.Id).SequenceEqual(new[] { "EX1_556", "ETC_106" }),
                "both Mechs from the bottom five are drawn, top of the scan window first");
            Check(p.DeckZone.Count == 9 && SameCards(DeckIds(p), unshuffled),
                "the three non-Mech cards from the window and all six cards above it remain in the deck");
            Check(DeckIds(p) != unshuffled, "the remaining deck is shuffled into a different order (seed 1)");
            Check(p.HandZone.Count == 2 && p.Hero.Health == 30 && p.Opponent.Hero.Health == 30, "two cards drawn; no fatigue");

            // Clone and snapshot: same deck, same RNG state -> same shuffle order and fully equal state.
            foreach (var copy in new[] { clone, loaded })
            {
                var copyPlayer = copy.Player1;
                Core2026Proof.PlayEntity(copy, copyPlayer, copyPlayer.HandZone.Single(c => c.Card.Id == "TSC_079"));
                Check(copyPlayer.HandZone.Select(c => c.Card.Id).SequenceEqual(new[] { "EX1_556", "ETC_106" }),
                    "clone/snapshot draws the same two Mechs from its copied bottom five");
                Check(DeckIds(copyPlayer) == DeckIds(p), "clone/snapshot shuffles the remaining deck identically");
            }
            Check(Canonical.State(g) == Canonical.State(clone), "clone after the shuffle has canonical state identical to the original");
            Check(Canonical.State(g) == Canonical.State(loaded), "snapshot-loaded game after the shuffle has canonical state identical to the original");

            // A later normal draw consumes the shuffled order, not the pre-shuffle order.
            string topBefore = DeckIds(p).Split(',').Last();
            Generic.Draw(p);
            Check(p.HandZone.Last().Card.Id == topBefore, "the next normal draw takes the top of the shuffled deck");
        }

        // Different seeds produce different shuffled orders; every seed preserves the same card multiset.
        {
            const string unshuffled = "CS2_182,CS2_024,CS2_106,CS2_120,CS2_179,CS2_029,CS2_182,CS2_182,CS2_182";
            var orders = new HashSet<string>();
            foreach (int seed in new[] { 1, 2, 3, 7, 11, 29 })
            {
                var g = NewGame(CardClass.PALADIN, seed: seed);
                var p = g.Player1;
                var radar = Hand(p, "TSC_079");
                AddRadarDeck(p);
                Core2026Proof.PlayEntity(g, p, radar);
                Check(SameCards(DeckIds(p), unshuffled), "seed " + seed + " keeps exactly the nine remaining cards");
                Check(p.HandZone.Select(c => c.Card.Id).SequenceEqual(new[] { "EX1_556", "ETC_106" }),
                    "seed " + seed + " draws the same two Mechs");
                orders.Add(DeckIds(p));
            }
            Check(orders.Count > 1, "different game seeds shuffle the remaining deck into different orders");
            Check(orders.Any(order => order != unshuffled), "the shuffle changes the order of the remaining deck");
        }

        // No Mech in the bottom five: nothing is drawn (even though a Mech sits just above the window), and the
        // whole deck is still shuffled.
        {
            const string unshuffled = "CS2_182,CS2_024,CS2_106,CS2_120,CS2_179,EX1_556,CS2_029,CS2_182,CS2_182,CS2_182";
            bool anyShuffled = false;
            foreach (int seed in new[] { 1, 2, 3, 5, 8 })
            {
                var g = NewGame(CardClass.PALADIN, seed: seed);
                var p = g.Player1;
                var radar = Hand(p, "TSC_079");
                AddDeck(p, "CS2_182", "CS2_024", "CS2_106", "CS2_120", "CS2_179", "EX1_556", "CS2_029", "CS2_182", "CS2_182", "CS2_182");
                Core2026Proof.PlayEntity(g, p, radar);
                Check(p.HandZone.Count == 0, "no Mech in the bottom five: no card is drawn (seed " + seed + ")");
                Check(p.DeckZone.Count == 10 && p.DeckZone.Any(c => c.Card.Id == "EX1_556"),
                    "the Mech just above the bottom five stays in the deck");
                Check(SameCards(DeckIds(p), unshuffled), "all ten cards remain after the shuffle");
                if (DeckIds(p) != unshuffled) anyShuffled = true;
            }
            Check(anyShuffled, "the deck is shuffled even when no Mech was found in the bottom five");
        }

        // Deck of exactly five cards, all Mechs: all five are drawn (the "draw 5 Mechs" case); the deck empties.
        {
            var g = NewGame(CardClass.PALADIN, seed: 3);
            var p = g.Player1;
            var radar = Hand(p, "TSC_079");
            AddDeck(p, "ETC_106", "TSC_928", "EX1_556", "WORK_002", "ETC_106");
            Core2026Proof.PlayEntity(g, p, radar);
            Check(p.DeckZone.Count == 0 && p.HandZone.Count == 5,
                "a five-card deck of Mechs draws all five and leaves the deck empty without fatigue");
            Check(p.HandZone.Select(c => c.Card.Id).SequenceEqual(new[] { "ETC_106", "WORK_002", "EX1_556", "TSC_928", "ETC_106" }),
                "all five Mechs are drawn top-down within the window");
            Check(p.Hero.Health == 30 && p.Opponent.Hero.Health == 30, "drawing the last card is not a fatigue draw");
        }

        // Fewer than five cards in the deck: the scan is the whole deck; Mechs are drawn and the rest shuffled.
        {
            var g = NewGame(CardClass.PALADIN, seed: 4);
            var p = g.Player1;
            var radar = Hand(p, "TSC_079");
            AddDeck(p, "CS2_182", "ETC_106", "CS2_024", "EX1_556"); // four cards: two Mechs, two non-Mechs
            Core2026Proof.PlayEntity(g, p, radar);
            Check(p.HandZone.Select(c => c.Card.Id).SequenceEqual(new[] { "EX1_556", "ETC_106" }),
                "a four-card deck is fully scanned: both Mechs are drawn");
            Check(p.DeckZone.Count == 2 && SameCards(DeckIds(p), "CS2_182,CS2_024"),
                "the two non-Mech cards remain in the deck");
            bool sawSwap = DeckIds(p) == "CS2_024,CS2_182";
            for (int seed = 1; seed <= 12 && !sawSwap; seed++)
            {
                var gg = NewGame(CardClass.PALADIN, seed: seed);
                var pp = gg.Player1;
                var rr = Hand(pp, "TSC_079");
                AddDeck(pp, "CS2_182", "ETC_106", "CS2_024", "EX1_556");
                Core2026Proof.PlayEntity(gg, pp, rr);
                if (DeckIds(pp) == "CS2_024,CS2_182") sawSwap = true;
            }
            Check(sawSwap, "even a two-card remainder is randomized (a seed swaps the two non-Mech cards)");
        }

        // Full hand: the first Mech (top of the window) enters the last hand slot, the second is burned normally.
        {
            var g = NewGame(CardClass.PALADIN, seed: 1);
            var p = g.Player1;
            var radar = Hand(p, "TSC_079");
            for (int i = 0; i < 9; i++) Hand(p, "CS2_182");
            AddDeck(p, "CS2_182", "ETC_106", "CS2_024", "CS2_106", "EX1_556", "CS2_120", "CS2_179", "CS2_029");
            Core2026Proof.PlayEntity(g, p, radar);
            Check(p.HandZone.Count == 10, "the first drawn Mech fills the 10-card hand");
            Check(p.HandZone.Count(c => c.Card.Id == "EX1_556") == 1 && p.HandZone.All(c => c.Card.Id != "ETC_106"),
                "the higher Mech (EX1_556) entered the hand; the second Mech (ETC_106) is not in hand");
            var burned = p.GraveyardZone.SingleOrDefault(c => c.Card.Id == "ETC_106");
            Check(burned != null && burned.Zone == p.GraveyardZone, "the second drawn Mech is burned to the graveyard");
            Check(burned.AppliedEnchantments == null || burned.AppliedEnchantments.Count == 0, "the burned Mech carries no enchantment");
            Check(p.DeckZone.Count == 6 && SameCards(DeckIds(p), "CS2_182,CS2_024,CS2_106,CS2_120,CS2_179,CS2_029"),
                "both Mechs left the deck even when one was burned; the six other cards remain");
            Check(p.GraveyardZone.Count(c => c.Card.Id == "TSC_079") == 1, "the spell itself is in the graveyard");
        }
    }

    // ------------------------------------------------------------------ ETC_106 频率振荡机

    private static void FrequencyOscillator()
    {
        // One ETC_106: the next Mech in hand costs (1) less; non-Mech plays, a spell and the turn boundary do not
        // consume the discount; the next Mech pays the discount and consumes the rule; later Mechs pay full price.
        {
            var g = NewGame(CardClass.PALADIN);
            var p = g.Player1;
            var etc = Hand(p, "ETC_106");
            var yeti = Hand(p, "CS2_182");       // non-Mech minion
            var fireball = Hand(p, "CS2_029");   // non-Mech spell
            var golem = Hand(p, "EX1_556");      // Mech, 3-Cost
            var busy = Hand(p, "WORK_002");      // Mech, 2-Cost
            Check(etc.Cost == 1 && golem.Cost == 3 && busy.Cost == 2 && yeti.Cost == 4 && fireball.Cost == 4,
                "setup: printed costs before the Battlecry");

            Core2026Proof.PlayEntity(g, p, etc);
            Check(p.UsedMana == 1 && p.BoardZone.Any(m => m.Card.Id == "ETC_106" && m.AttackDamage == 2 && m.Health == 1),
                "Frequency Oscillator is a 1-Cost 2/1 Mech; its own Battlecry does not discount itself");
            Check(AuraCount(p, "ETC_106e") == 1, "the Battlecry attaches one official ETC_106e controller enchantment");
            Check(golem.Cost == 2 && busy.Cost == 1, "every Mech card in hand gets (1) less");
            Check(yeti.Cost == 4 && fireball.Cost == 4, "non-Mech cards in hand keep their cost");

            Core2026Proof.PlayEntity(g, p, yeti);
            Check(p.UsedMana == 4 && yeti.Zone == p.BoardZone && AuraCount(p, "ETC_106e") == 1 && golem.Cost == 2 && busy.Cost == 1,
                "playing a non-Mech minion at full cost does not consume the next-Mech discount");

            Core2026Proof.PlayEntity(g, p, fireball, p.Opponent.Hero);
            Check(p.UsedMana == 4 && p.Opponent.Hero.Damage == 6 && AuraCount(p, "ETC_106e") == 1 && golem.Cost == 2 && busy.Cost == 1,
                "casting a non-Mech spell at full cost does not consume the discount");

            Core2026Proof.End(g);
            Core2026Proof.End(g);
            Check(AuraCount(p, "ETC_106e") == 1 && golem.Cost == 2 && busy.Cost == 1,
                "the next-Mech discount persists across turns until a Mech is played");
            Check(Canonical.State(g) == Canonical.State(g.CloneExact(history: true)), "clone keeps the pending ETC_106e rule");

            // Clone and snapshot both keep the pending rule and consume it on their next Mech.
            var clone = g.CloneExact(history: true);
            var loaded = Game.LoadSnapshot(g.SaveSnapshot());
            Check(Canonical.State(g) == Canonical.State(clone) && Canonical.State(g) == Canonical.State(loaded),
                "cloned and snapshot-loaded games preserve the controller cost rule");
            foreach (var copy in new[] { clone, loaded })
            {
                var cp = copy.Player1;
                Check(AuraCount(cp, "ETC_106e") == 1 && cp.HandZone.Single(c => c.Card.Id == "EX1_556").Cost == 2,
                    "the copied game has the ETC_106e attachment and the discounted Mech in hand");
                Core2026Proof.PlayEntity(copy, cp, cp.HandZone.Single(c => c.Card.Id == "EX1_556"));
                Check(cp.UsedMana == 2 && AuraCount(cp, "ETC_106e") == 0 && cp.HandZone.Single(c => c.Card.Id == "WORK_002").Cost == 2,
                    "the copied game pays the discounted cost and consumes its rule");
            }
            Check(AuraCount(p, "ETC_106e") == 1 && golem.Cost == 2, "playing in a clone does not touch the original pending discount");

            Core2026Proof.PlayEntity(g, p, golem);
            Check(p.UsedMana == 2 && golem.Zone == p.BoardZone && golem[GameTag.TAG_LAST_KNOWN_COST_IN_HAND] == 2,
                "the next Mech is paid at (2) (3 minus 1) and records the discounted paid cost");
            Check(AuraCount(p, "ETC_106e") == 0 && busy.Cost == 2,
                "playing the Mech consumes the ETC_106e rule and the following Mech returns to full cost");
            Core2026Proof.PlayEntity(g, p, busy);
            Check(p.UsedMana == 2 && busy.Zone == p.BoardZone, "the following Mech pays its full (2) cost");
        }

        // Brann doubles ETC_106's Battlecry: two pending rules stack (-2); a 0-Cost Mech still consumes all of them.
        {
            var g = NewGame(CardClass.PALADIN);
            var p = g.Player1;
            var brann = Hand(p, "LOE_077");
            var etc = Hand(p, "ETC_106");
            var busy = Hand(p, "WORK_002");
            var golem = Hand(p, "EX1_556");
            Core2026Proof.PlayEntity(g, p, brann);
            Check(p.BoardZone.Any(m => m.Card.Id == "LOE_077"), "Brann Bronzebeard is on the board");
            Core2026Proof.PlayEntity(g, p, etc);
            Check(AuraCount(p, "ETC_106e") == 2, "the doubled Battlecry adds two ETC_106e rules");
            Check(busy.Cost == 0 && golem.Cost == 1, "two pending rules stack: 2-Cost Mech -> 0, 3-Cost Mech -> 1");
            Core2026Proof.PlayEntity(g, p, busy);
            Check(p.UsedMana == 0 && busy[GameTag.TAG_LAST_KNOWN_COST_IN_HAND] == 0,
                "a Mech whose cost was reduced to (0) is played for 0 and still consumes the pending rules");
            Check(AuraCount(p, "ETC_106e") == 0 && golem.Cost == 3,
                "both stacked rules are consumed at payment; the next Mech is back to full (3) cost");
            Core2026Proof.PlayEntity(g, p, golem);
            Check(p.UsedMana == 3, "the following Mech pays full price");
        }

        // Chained ETC_106s: the second Oscillator is itself a Mech, so it uses the pending discount before its
        // own Battlecry grants the next one; a third Oscillator repeats the chain.
        {
            var g = NewGame(CardClass.PALADIN);
            var p = g.Player1;
            var e1 = Hand(p, "ETC_106");
            var e2 = Hand(p, "ETC_106");
            var e3 = Hand(p, "ETC_106");
            var golem = Hand(p, "EX1_556");
            Core2026Proof.PlayEntity(g, p, e1);
            Check(p.UsedMana == 1 && AuraCount(p, "ETC_106e") == 1 && e2.Cost == 0 && e3.Cost == 0 && golem.Cost == 2,
                "after the first Oscillator, the other two Oscillators and Harvest Golem are discounted");
            Core2026Proof.PlayEntity(g, p, e2);
            Check(p.UsedMana == 0 && e2[GameTag.TAG_LAST_KNOWN_COST_IN_HAND] == 0 && AuraCount(p, "ETC_106e") == 1,
                "the second Oscillator is a Mech: it consumes the pending discount and adds its own rule");
            Check(e3.Cost == 0 && golem.Cost == 2, "the new rule discounts remaining Mechs by 1");
            Core2026Proof.PlayEntity(g, p, e3);
            Check(p.UsedMana == 0 && AuraCount(p, "ETC_106e") == 1, "the third Oscillator also uses the rule and adds a fresh one");
            Check(golem.Cost == 2, "Harvest Golem still gets (1) less");
            Core2026Proof.PlayEntity(g, p, golem);
            Check(p.UsedMana == 2 && AuraCount(p, "ETC_106e") == 0, "Harvest Golem pays (2) and consumes the last rule");
        }

        // A Mech drawn after the Battlecry is discounted; a summoned (not played from hand) Mech neither consumes
        // the rule nor receives the hand discount; the rule survives across turns.
        {
            var g = NewGame(CardClass.PALADIN);
            var p = g.Player1;
            var etc = Hand(p, "ETC_106");
            var topMech = DeckBottom(p, "EX1_556");
            Core2026Proof.PlayEntity(g, p, etc);
            Check(AuraCount(p, "ETC_106e") == 1 && topMech.Zone == p.DeckZone && topMech.Cost == 3,
                "the Battlecry does not discount cards in the deck");
            Core2026Proof.End(g);
            Core2026Proof.End(g);
            Check(AuraCount(p, "ETC_106e") == 1, "the rule survives a full round of turns");
            Generic.Draw(p);
            Check(topMech.Zone == p.HandZone && topMech.Cost == 2, "a Mech drawn later is discounted while the rule is pending");
            Core2026Proof.Summon(p, "EX1_556");
            Check(AuraCount(p, "ETC_106e") == 1 && topMech.Cost == 2 && topMech.Zone == p.HandZone,
                "summoning a Mech (not playing it from hand) does not consume the pending rule");
            Core2026Proof.PlayEntity(g, p, topMech);
            Check(p.UsedMana == 2 && AuraCount(p, "ETC_106e") == 0, "playing the drawn Mech consumes the rule and pays (2)");
        }
    }
}
