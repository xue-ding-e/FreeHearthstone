using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// Priest sample-deck ("quest-big-priest") support batch:
//   DEEP_026 大地坠饰 (Pendant of Earth) — Discover a minion from your deck. Restore Health to your hero equal to its Cost.
//   DMF_187 解读手相 (Palm Reading) — Discover a spell. Reduce the Cost of spells in your hand by (1).
//   SW_441 纳鲁碎片 (Shard of the Naaru) — Tradeable. Silence all enemy minions.
// Official 37.2.0.258741 zhCN rows (names/DBF/cost/class/type/rarity/mechanics) were checked against the engine's
// pinned facts; registration re-asserts the facts row. Discover-from-deck draws the chosen physical card (wiki rule:
// "Cards that Discover a card from your deck ... will draw the card"; Master's Call precedent), and Palm Reading's
// discovered spell is discounted because the Discover resolves first (wiki note).
internal static class PriestBatchProof
{
    private const string Pendant = "DEEP_026";
    private const string Palm = "DMF_187";
    private const string PalmEnchant = "DMF_187e";
    private const string Shard = "SW_441";
    private const string PendantText = "[x]<b>Discover</b> a minion\n from your deck. Restore\nHealth to your hero\nequal to its Cost.";
    private const string PalmText = "<b>Discover</b> a spell. Reduce the Cost of spells in your hand by (1).";
    private const string ShardText = "<b>Tradeable</b>\n<b>Silence</b> all enemy minions.";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "PriestBatch: " + message);

    private static Game NewGame(int seed = 37, bool history = true)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1,
            RandomSeed = seed,
            Shuffle = false,
            SkipMulligan = true,
            SkipCoin = true,
            History = history,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = CardClass.PRIEST,
            Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_120"), 20).ToList()
        });
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray())
                player.SetasideZone.Add(player.HandZone.Remove(card));
            player.BaseMana = 10;
            player.UsedMana = 0;
            player.TemporaryMana = 0;
        }
        game.DeathProcessingAndAuraUpdate();
        return game;
    }

    private static IPlayable ToHand(Controller player, string id)
    {
        var card = Entity.FromCard(player, Cards.FromId(id));
        player.HandZone.Add(card);
        return card;
    }

    private static IPlayable ToDeck(Controller player, string id)
    {
        var card = Entity.FromCard(player, Cards.FromId(id));
        player.DeckZone.Add(card);
        return card;
    }

    private static Minion OnBoard(Controller player, string id)
    {
        var minion = (Minion)Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });
        player.BoardZone.Add(minion);
        player.Game.AuraUpdate();
        return minion;
    }

    private static void ClearDeck(Controller player)
    {
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
    }

    private static void ClearHand(Controller player)
    {
        foreach (var card in player.HandZone.ToArray())
            player.SetasideZone.Add(player.HandZone.Remove(card));
    }

    private static void PlayCard(Game game, Controller player, IPlayable card)
    {
        player.BaseMana = 10;
        player.UsedMana = 0;
        player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id && t.Target == null);
        Check(task != null && game.Process(task), "play card accepted: " + card.Card.Id);
    }

    private static void AnswerChoice(Game game, int optionIndex, string what)
    {
        var decision = game.GetPendingDecisions().Single();
        Check(optionIndex >= 0 && optionIndex < decision.Options.Count, what + ": option index in range");
        Check(game.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId,
            new[] { decision.Options[optionIndex].OptionId }), out var why), what + ": choice accepted " + why);
    }

    private static IPlayable OfferProxy(Game game, int optionIndex)
    {
        var decision = game.GetPendingDecisions().Single();
        return (IPlayable)game.IdEntityDic[decision.Options[optionIndex].OptionId];
    }

    private static int OfferIndexFor(Game game, string cardId)
    {
        var decision = game.GetPendingDecisions().Single();
        for (int i = 0; i < decision.Options.Count; i++)
            if (((IPlayable)game.IdEntityDic[decision.Options[i].OptionId]).Card.Id == cardId) return i;
        return -1;
    }

    private static int BuffCount(IPlayable card, string enchantId) =>
        card.AppliedEnchantments?.Count(e => e.Card.Id == enchantId) ?? 0;

    [GroupProof("priest-batch")]
    internal static void Run()
    {
        RunCase(Registration, "registration");
        RunCase(PendantOffers, "DEEP_026 offers from deck minions");
        RunCase(PendantDrawAndHeal, "DEEP_026 draw and heal");
        RunCase(PendantCurrentCost, "DEEP_026 modified current Cost");
        RunCase(PendantRepeatedCasts, "DEEP_026 repeated casts use the current offer Cost");
        RunCase(PendantEdges, "DEEP_026 zero cost, overdraw, no minions, empty deck");
        RunCase(PendantCloneSnapshot, "DEEP_026 clone and snapshot");
        RunCase(PalmReadingDiscovery, "DMF_187 Discover and hand discount");
        RunCase(PalmReadingPool, "DMF_187 pool across seeds");
        RunCase(PalmReadingStackAndFuture, "DMF_187 stacking, future spells and turn persistence");
        RunCase(PalmReadingFullHand, "DMF_187 full hand");
        RunCase(PalmReadingCloneSnapshot, "DMF_187 clone and snapshot");
        RunCase(ShardSilence, "SW_441 silence scope and effects");
        RunCase(ShardEmptyBoard, "SW_441 empty enemy board");
        RunCase(ShardTrade, "SW_441 trade and replay");
        Console.WriteLine("PASS priest-batch: DEEP_026 DMF_187 SW_441 registered and verified");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("priest-batch/" + name + ": " + error.Message, error); }
    }

    // ---------------------------------------------------------------- registration & admission

    private static void Registration()
    {
        Card pendant = Cards.FromId(Pendant);
        Check(pendant != null && pendant.Id == Pendant && pendant.AssetId == 102426 && pendant.Name == "Pendant of Earth"
            && pendant.Text == PendantText && pendant.Type == CardType.SPELL && pendant.Cost == 3
            && pendant.Class == CardClass.PRIEST && pendant.Rarity == Rarity.COMMON && (int)pendant.Set == 1892
            && pendant.Collectible, "DEEP_026 DBF 102426, official facts name/text, 3-mana Priest Common spell, Wild West 1892");
        Check(pendant[GameTag.ELITE] == 0 && pendant[GameTag.DISCOVER] == 1 && pendant[GameTag.USE_DISCOVER_VISUALS] == 1
            && pendant[GameTag.MULTIPLE_CLASSES] == 34 && pendant[GameTag.SPELL_SCHOOL] == 4
            && pendant[GameTag.AFFECTED_BY_HEALING_DOES_DAMAGE] == 1 && pendant[(GameTag)1824] == 1
            && pendant.RefTags.Count == 0,
            "DEEP_026 pinned mechanics: Discover visuals, Druid/Priest mask 34, Nature 4, healing-conversion tag, Mini-set");
        Check(pendant.Implemented && pendant.ExcludeFromLegacyRandomPools && pendant.Power?.PowerTask != null
            && EffectModules.ByDbfId.TryGetValue(102426, out string pendantModule) && pendantModule == Pendant,
            "DEEP_026 registered as an implemented Wild effect module, out of legacy random pools");
        Check(WildCatalog.IsPrinting(pendant) && WildCatalog.IsConstructed(Pendant)
            && LocalDecks.IsLegalWildCard(Pendant) && LocalDecks.IsAdmittedWildCard(Pendant)
            && LocalDecks.IsPlayableWildCard(Pendant),
            "DEEP_026 is a Wild printing admitted to Wild constructed by engine and plugin gates");
        Check(Cards.IsFormatLegal(pendant, FormatType.FT_WILD) && !Cards.IsFormatLegal(pendant, FormatType.FT_STANDARD),
            "DEEP_026 legal in Wild, not in the current Standard meta");
        Check(CardClassRules.IsAllowedInDeck(pendant, CardClass.PRIEST) && CardClassRules.IsAllowedInDeck(pendant, CardClass.DRUID)
            && !CardClassRules.IsAllowedInDeck(pendant, CardClass.MAGE) && !CardClassRules.IsAllowedInDeck(pendant, CardClass.HUNTER),
            "DEEP_026 official Druid/Priest dual-class mask 34 is allowed only in Druid and Priest decks");

        Card palm = Cards.FromId(Palm);
        Check(palm != null && palm.Id == Palm && palm.AssetId == 61282 && palm.Name == "Palm Reading"
            && palm.Text == PalmText && palm.Type == CardType.SPELL && palm.Cost == 3
            && palm.Class == CardClass.PRIEST && palm.Rarity == Rarity.RARE && (int)palm.Set == 1466
            && palm.Collectible, "DMF_187 DBF 61282, official facts name/text, 3-mana Priest Rare spell, Darkmoon Faire 1466");
        Check(palm[GameTag.ELITE] == 0 && palm[GameTag.DISCOVER] == 1 && palm[GameTag.USE_DISCOVER_VISUALS] == 1
            && palm[GameTag.MULTIPLE_CLASSES] == 0 && palm[GameTag.SPELL_SCHOOL] == 6 && palm.RefTags.Count == 0,
            "DMF_187 pinned mechanics: Discover visuals, Shadow 6, single-class Priest");
        Check(palm.Implemented && palm.ExcludeFromLegacyRandomPools && palm.Power?.PowerTask != null
            && EffectModules.ByDbfId.TryGetValue(61282, out string palmModule) && palmModule == Palm,
            "DMF_187 registered as an implemented Wild effect module, out of legacy random pools");
        Check(WildCatalog.IsPrinting(palm) && WildCatalog.IsConstructed(Palm)
            && LocalDecks.IsLegalWildCard(Palm) && LocalDecks.IsAdmittedWildCard(Palm)
            && LocalDecks.IsPlayableWildCard(Palm),
            "DMF_187 is a Wild printing admitted to Wild constructed by engine and plugin gates");
        Check(Cards.IsFormatLegal(palm, FormatType.FT_WILD) && !Cards.IsFormatLegal(palm, FormatType.FT_STANDARD),
            "DMF_187 legal in Wild, not in the current Standard meta");
        Check(CardClassRules.IsAllowedInDeck(palm, CardClass.PRIEST) && !CardClassRules.IsAllowedInDeck(palm, CardClass.MAGE)
            && !CardClassRules.IsAllowedInDeck(palm, CardClass.DRUID),
            "DMF_187 is a Priest-only class spell");

        Card enchant = Cards.FromId(PalmEnchant);
        Check(enchant != null && enchant.Id == PalmEnchant && enchant.AssetId == 62042 && enchant.Name == "Palm Reading"
            && enchant.Text == "Costs (1) less." && enchant.Type == CardType.ENCHANTMENT && enchant.Cost == 0
            && enchant.Class == CardClass.NEUTRAL && (int)enchant.Set == 1466 && !enchant.Collectible
            && enchant[GameTag.ELITE] == 0 && enchant[GameTag.ENCHANTMENT_INVISIBLE] == 1
            && enchant[GameTag.ENCHANTMENT_BIRTH_VISUAL] == 0 && enchant[GameTag.ENCHANTMENT_IDLE_VISUAL] == 0
            && enchant.RefTags.Count == 0,
            "DMF_187e DBF 62042, invisible Neutral enchantment (set 1466) with official 'Costs (1) less.' text");
        Check(enchant.Implemented && enchant.Power?.Enchant != null
            && EffectModules.ByDbfId.TryGetValue(62042, out string enchantModule) && enchantModule == PalmEnchant,
            "DMF_187e registered with its cost-reduction enchantment");
        Check(!WildCatalog.IsPrinting(enchant) && !WildCatalog.IsConstructed(PalmEnchant),
            "DMF_187e is an enchantment, not a constructed printing");

        Card shard = Cards.FromId(Shard);
        Check(shard != null && shard.Id == Shard && shard.AssetId == 64391 && shard.Name == "Shard of the Naaru"
            && shard.Text == ShardText && shard.Type == CardType.SPELL && shard.Cost == 1
            && shard.Class == CardClass.PRIEST && shard.Rarity == Rarity.COMMON && (int)shard.Set == 1578
            && shard.Collectible, "SW_441 DBF 64391, official facts name/text, 1-mana Priest Common spell, Stormwind 1578");
        Check(shard[GameTag.ELITE] == 0 && shard[GameTag.SPELL_SCHOOL] == 5 && shard[GameTag.TRADEABLE] == 1
            && shard[GameTag.DECK_ACTION_COST] == 1 && shard[GameTag.MULTIPLE_CLASSES] == 0
            && shard.RefTags.TryGetValue(GameTag.SILENCE, out int silenceTag) && silenceTag == 1,
            "SW_441 pinned mechanics: Tradeable for (1), Holy 5, Silence referenced tag");
        Check(shard.Implemented && shard.ExcludeFromLegacyRandomPools
            && shard.Power?.PowerTask is SilenceTask shardSilence && shardSilence.Type == EntityType.OP_MINIONS
            && EffectModules.ByDbfId.TryGetValue(64391, out string shardModule) && shardModule == Shard,
            "SW_441 registered as an implemented Wild effect module with the shared OP_MINIONS silence task, out of legacy random pools");
        Check(WildCatalog.IsPrinting(shard) && WildCatalog.IsConstructed(Shard)
            && LocalDecks.IsLegalWildCard(Shard) && LocalDecks.IsAdmittedWildCard(Shard)
            && LocalDecks.IsPlayableWildCard(Shard),
            "SW_441 is a Wild printing admitted to Wild constructed by engine and plugin gates");
        Check(Cards.IsFormatLegal(shard, FormatType.FT_WILD) && !Cards.IsFormatLegal(shard, FormatType.FT_STANDARD),
            "SW_441 legal in Wild, not in the current Standard meta");
        Check(CardClassRules.IsAllowedInDeck(shard, CardClass.PRIEST) && !CardClassRules.IsAllowedInDeck(shard, CardClass.MAGE),
            "SW_441 is a Priest-only class spell");
        Check(ReferenceEquals(ConstructedIds.DeckCard(102200), shard),
            "CORE_SW_441 print identity (DBF 102200) resolves to the implemented SW_441 printing");
    }

    // ---------------------------------------------------------------- DEEP_026 大地坠饰

    private static void PendantOffers()
    {
        var game = NewGame(seed: 37);
        var p = game.Player1;
        ClearDeck(p);
        var croc = ToDeck(p, "CS2_120");     // 2-cost minion
        var yeti = ToDeck(p, "CS2_182");     // 4-cost minion
        var ogre = ToDeck(p, "CS2_200");     // 6-cost minion
        var crocCopy = ToDeck(p, "CS2_120"); // duplicate card identity
        var fireball = ToDeck(p, "CS2_029"); // spell, never offered
        var axe = ToDeck(p, "CS2_106");      // weapon, never offered
        var handMinion = ToHand(p, "CS2_171");
        var handYeti = ToHand(p, "CS2_182"); // same identity as a deck minion, but not in the deck
        var boardMinion = OnBoard(p, "CS2_231");
        var pendant = ToHand(p, Pendant);
        p.Hero.Damage = 20;
        int handBefore = p.HandZone.Count;
        int deckBefore = p.DeckZone.Count;

        Core2026Proof.PlayEntity(game, p, pendant);
        Check(p.Choice != null && game.Resolution.HasSuspendedEffect, "DEEP_026 suspends on a Discover decision when the deck holds minions");
        var decision = game.GetPendingDecisions().Single();
        Check(decision.Options.Count == 3, "offers exactly three choices for three distinct minion cards in the deck");
        var proxies = decision.Options.Select(o => (IPlayable)game.IdEntityDic[o.OptionId]).ToArray();
        var bound = proxies.Select(x => game.IdEntityDic[x[DiscoverRealRules.BoundEntity]]).ToArray();
        Check(bound.All(x => x.Zone == p.DeckZone && x is Minion), "every offer is bound to a physical minion entity still in the deck");
        Check(bound.Select(x => x.Card.Id).OrderBy(x => x, StringComparer.Ordinal)
                .SequenceEqual(new[] { "CS2_120", "CS2_182", "CS2_200" }),
            "duplicates collapse to one offer; deck spells/weapons, hand minions and board minions are not offered");
        Check(proxies.Select(x => x.Cost).SequenceEqual(bound.Select(x => x.Cost)),
            "each offer displays the bound minion's current Cost");
        Check(p.HandZone.Count == handBefore - 1 && p.DeckZone.Count == deckBefore, "playing DEEP_026 only removes the spell; no card leaves the deck before the choice");
        Check(p.Hero.Health == 10 && p.Hero.Damage == 20, "no Health is restored before the choice is answered");
        Check(p.Choice.Choices.All(id => game.IdEntityDic[id].Zone == p.SetasideZone), "Discover offers are private SETASIDE proxies, not copies moved out of the deck");

        int yetiIndex = OfferIndexFor(game, "CS2_182");
        Check(yetiIndex >= 0, "the deck's Yeti is offered");
        int drawnBefore = p.NumCardsDrawnThisTurn;
        int eventsBefore = WildWarriorSupport.CeaselessExpanseEvents(game);
        AnswerChoice(game, yetiIndex, "DEEP_026 choose Yeti");
        var chosen = bound[yetiIndex];
        Check(chosen == yeti && yeti.Zone == p.HandZone && p.HandZone.Contains(yeti),
            "the chosen physical Yeti is drawn into the hand; it is not copied and the offer proxy is not delivered");
        Check(p.HandZone.Count == handBefore && p.HandZone.Count(c => c.Card.Id == "CS2_182") == 2,
            "hand gains the drawn Yeti; the existing hand Yeti is untouched (two distinct Yeti entities in hand)");
        Check(croc.Zone == p.DeckZone && crocCopy.Zone == p.DeckZone && ogre.Zone == p.DeckZone
            && fireball.Zone == p.DeckZone && axe.Zone == p.DeckZone && p.DeckZone.Count == deckBefore - 1,
            "unchosen offered cards and all non-minion cards remain in the deck");
        Check(p.NumCardsDrawnThisTurn == drawnBefore + 1 && WildWarriorSupport.CeaselessExpanseEvents(game) == eventsBefore + 1,
            "the chosen card counts as a real draw (draw counters advance)");
        Check(p.Hero.Health == 14 && p.Hero.Damage == 16, "restores 4 Health for the chosen 4-Cost Yeti (its Cost, not its 5 Health)");
        Check(p.Choice == null && !game.Resolution.HasSuspendedEffect, "DEEP_026 finishes after one choice");
    }

    private static void PendantDrawAndHeal()
    {
        // Full Health: healing is capped at missing Health and no restored-Health event is recorded.
        {
            var game = NewGame();
            var p = game.Player1;
            ClearDeck(p);
            var ogre = ToDeck(p, "CS2_200"); // 6 Cost, 6/7
            var pendant = ToHand(p, Pendant);
            Core2026Proof.PlayEntity(game, p, pendant);
            Check(p.Choice != null && p.Hero.Health == 30, "full-Health hero waits for the choice");
            AnswerChoice(game, 0, "DEEP_026 choose Ogre at full Health");
            Check(ogre.Zone == p.HandZone && p.Hero.Health == 30 && p.Hero.Damage == 0 && p.Hero.BaseHealth == 30,
                "full Health: the restore does not overheal");
            Check(!HealingRules.RestoredHealthThisTurn(p), "full Health: no Health was actually restored, so no restored-Health event");
        }

        // Damaged hero: restores exactly the chosen minion's Cost (6), not its 7 Health.
        {
            var game = NewGame();
            var p = game.Player1;
            ClearDeck(p);
            var ogre = ToDeck(p, "CS2_200"); // 6 Cost, 6/7
            p.Hero.Damage = 20;
            var pendant = ToHand(p, Pendant);
            Core2026Proof.PlayEntity(game, p, pendant);
            AnswerChoice(game, 0, "DEEP_026 choose Ogre when damaged");
            Check(ogre.Zone == p.HandZone && p.Hero.Health == 16 && p.Hero.Damage == 14,
                "damaged hero restores Health equal to the chosen minion's 6 Cost (not its 7 Health)");
            Check(HealingRules.RestoredHealthThisTurn(p), "actual restoration is recorded for restored-Health-this-turn effects");
        }

        // Near-full hero: the restore is capped at the missing Health (29 + 4 -> 30).
        {
            var game = NewGame();
            var p = game.Player1;
            ClearDeck(p);
            ToDeck(p, "CS2_182"); // 4 Cost
            p.Hero.Damage = 1;
            var pendant = ToHand(p, Pendant);
            Core2026Proof.PlayEntity(game, p, pendant);
            AnswerChoice(game, 0, "DEEP_026 choose Yeti at 29 Health");
            Check(p.Hero.Health == 30 && p.Hero.Damage == 0, "restore is capped at missing Health (29 + 4 -> 30, no overheal)");
        }

        // Auchenai Soulpriest converts the restore into damage (DEEP_026 carries AFFECTED_BY_HEALING_DOES_DAMAGE).
        {
            var game = NewGame(seed: 39);
            var p = game.Player1;
            ClearDeck(p);
            var auchenai = OnBoard(p, "EX1_591");
            var yeti = ToDeck(p, "CS2_182"); // 4 Cost
            p.Hero.Damage = 20;              // 10 Health
            var pendant = ToHand(p, Pendant);
            Core2026Proof.PlayEntity(game, p, pendant);
            AnswerChoice(game, 0, "DEEP_026 choose Yeti under Auchenai Soulpriest");
            Check(auchenai.Zone == p.BoardZone && yeti.Zone == p.HandZone, "Auchenai stays in play and the chosen Yeti is still drawn");
            Check(p.Hero.Health == 6 && p.Hero.Damage == 24 && p.Hero.Armor == 0,
                "Auchenai Soulpriest converts the 4-Cost restore into 4 damage to the hero (10 -> 6 Health)");
            Check(!HealingRules.RestoredHealthThisTurn(p), "converted healing is not recorded as restored Health");
        }
    }

    private static void PendantCurrentCost()
    {
        var game = NewGame(seed: 41);
        var p = game.Player1;
        ClearDeck(p);
        var creator = ToHand(p, "CS2_029");
        var yeti = ToDeck(p, "CS2_182"); // printed 4, discounted in deck to 3
        ToDeck(p, "CS2_120");
        ToDeck(p, "CS2_200");
        Generic.AddEnchantmentBlock(game, Cards.FromId("DED_004e"), creator, yeti);
        Check(yeti.Cost == 3, "test setup: the deck Yeti currently costs 3");
        p.Hero.Damage = 20;
        var pendant = ToHand(p, Pendant);
        Core2026Proof.PlayEntity(game, p, pendant);
        var decision = game.GetPendingDecisions().Single();
        var yetiProxy = decision.Options.Select(o => (IPlayable)game.IdEntityDic[o.OptionId])
            .Single(x => x[DiscoverRealRules.BoundEntity] == yeti.Id);
        Check(yetiProxy.Cost == 3 && yetiProxy[GameTag.COST] == 3, "the Discover offer shows the discounted current Cost (3), not printed 4");
        int index = OfferIndexFor(game, "CS2_182");
        Check(index >= 0, "discounted Yeti is offered");
        AnswerChoice(game, index, "DEEP_026 choose discounted Yeti");
        Check(yeti.Zone == p.HandZone && yeti.Cost == 3, "the deck cost discount follows the drawn Yeti to hand");
        Check(p.Hero.Health == 13 && p.Hero.Damage == 17, "restores the chosen minion's current Cost at selection (3), not the printed 4");
    }

    private static void PendantRepeatedCasts()
    {
        var game = NewGame(seed: 42);
        var p = game.Player1;
        ClearDeck(p);
        var creator = ToHand(p, "CS2_029");
        var first = ToDeck(p, "CS2_120");  // River Crocolisk, Cost 2
        var second = ToDeck(p, "CS2_182"); // Chillwind Yeti, Cost 4 then discounted to 3
        p.Hero.Damage = 24;                // 6 Health
        var firstPendant = ToHand(p, Pendant);
        Core2026Proof.PlayEntity(game, p, firstPendant);
        Check(game.GetPendingDecisions().Single().Options.Count == 2, "first cast offers both deck minions");
        AnswerChoice(game, OfferIndexFor(game, "CS2_120"), "DEEP_026 first cast pick Crocolisk");
        Check(first.Zone == p.HandZone && second.Zone == p.DeckZone && p.Hero.Health == 8,
            "first cast draws the chosen Crocolisk and heals its 2 Cost (6 -> 8 Health)");

        // The unchosen Yeti's offer proxy from the first cast is now stale. Discount the physical Yeti in the deck
        // so only the second cast's freshly copied offer display carries the new current Cost (3).
        Generic.AddEnchantmentBlock(game, Cards.FromId("DED_004e"), creator, second);
        Check(second.Zone == p.DeckZone && second.Cost == 3, "unchosen Yeti stays in deck and now currently costs 3");
        var secondPendant = ToHand(p, Pendant);
        Core2026Proof.PlayEntity(game, p, secondPendant);
        var proxy = game.GetPendingDecisions().Single().Options.Select(o => (IPlayable)game.IdEntityDic[o.OptionId]).Single();
        Check(proxy[DiscoverRealRules.BoundEntity] == second.Id && proxy[GameTag.CREATOR] == secondPendant.Id,
            "second cast's offer is bound to the physical Yeti and created by the second DEEP_026 entity");
        Check(proxy.Cost == 3, "second cast's offer proxy shows the new current Cost (3), not the stale first-cast Cost (4)");
        AnswerChoice(game, OfferIndexFor(game, "CS2_182"), "DEEP_026 second cast pick discounted Yeti");
        Check(second.Zone == p.HandZone && p.HandZone.Contains(second), "second cast draws the discounted physical Yeti");
        Check(p.Hero.Health == 11 && p.Hero.Damage == 19,
            "second cast restores its freshly displayed current Cost (3): 8 -> 11 Health, not the stale offer Cost (4)");
    }

    private static void PendantEdges()
    {
        // 0-Cost chosen minion: drawn, heals 0 and emits no restored-Health event.
        {
            var game = NewGame();
            var p = game.Player1;
            ClearDeck(p);
            var wisp = ToDeck(p, "CS2_231");
            p.Hero.Damage = 20;
            var pendant = ToHand(p, Pendant);
            Core2026Proof.PlayEntity(game, p, pendant);
            var decision = game.GetPendingDecisions().Single();
            Check(decision.Options.Count == 1 && ((IPlayable)game.IdEntityDic[decision.Options[0].OptionId]).Cost == 0,
                "a 0-Cost minion is offered at Cost 0");
            AnswerChoice(game, 0, "DEEP_026 choose Wisp");
            Check(wisp.Zone == p.HandZone && p.Hero.Health == 10 && !HealingRules.RestoredHealthThisTurn(p),
                "chosen 0-Cost minion is drawn; 0 Health restored and no restored-Health event");
        }

        // Hand becomes full while the Discover choice is pending: the chosen minion is drawn and burned;
        // the hero still restores Health equal to the Cost the chosen offer showed.
        {
            var game = NewGame(seed: 43);
            var p = game.Player1;
            ClearDeck(p);
            var croc = ToDeck(p, "CS2_120");
            var yeti = ToDeck(p, "CS2_182");
            var pendant = ToHand(p, Pendant);
            for (int i = 0; i < 9; i++) ToHand(p, "CS2_029");
            Check(p.HandZone.Count == 10, "test setup: hand starts with 10 cards including DEEP_026");
            p.Hero.Damage = 20;
            Core2026Proof.PlayEntity(game, p, pendant);
            Check(p.Choice != null && p.HandZone.Count == 9, "DEEP_026 opens its Discover with one hand slot free after the spell leaves hand");
            ToHand(p, "CS2_029"); // the hand fills before the player answers
            Check(p.HandZone.IsFull, "test setup: hand is full when the choice is answered");
            int drawnBefore = p.NumCardsDrawnThisTurn;
            int index = OfferIndexFor(game, "CS2_182");
            Check(index >= 0, "Yeti offered before overdraw");
            AnswerChoice(game, index, "DEEP_026 choose Yeti with a full hand");
            Check(yeti.Zone == p.GraveyardZone && !p.DeckZone.Contains(yeti) && !p.HandZone.Contains(yeti),
                "overdrawn chosen minion leaves the deck and is burned to the graveyard");
            Check(p.HandZone.Count == 10 && p.HandZone.Count(c => c.Card.Id == "CS2_029") == 10,
                "hand stays at 10 cards; the chosen minion does not enter it");
            Check(p.Hero.Health == 14 && p.Hero.Damage == 16, "overdraw still restores Health equal to the chosen minion's Cost (4)");
            Check(p.NumCardsDrawnThisTurn == drawnBefore + 1 && p.DeckZone.Count == 1 && croc.Zone == p.DeckZone,
                "the burned card counts as the chosen draw; the unchosen minion stays in the deck");
            Check(p.Choice == null && !game.Resolution.HasSuspendedEffect, "DEEP_026 completes after the full-hand choice");
        }

        // No minions in the deck: hand/board minions are not eligible, no choice, no heal, no draw/fatigue.
        {
            var game = NewGame(seed: 45);
            var p = game.Player1;
            ClearDeck(p);
            ToDeck(p, "CS2_029");
            ToDeck(p, "CS2_106");
            var handMinion = ToHand(p, "CS2_120");
            var boardMinion = OnBoard(p, "CS2_182");
            p.Hero.Damage = 15;
            int drawnBefore = p.NumCardsDrawnThisTurn;
            var pendant = ToHand(p, Pendant);
            Core2026Proof.PlayEntity(game, p, pendant);
            Check(p.Choice == null && !game.Resolution.HasSuspendedEffect, "no minions in deck: DEEP_026 resolves without a Discover choice");
            Check(p.Hero.Health == 15 && p.Hero.Fatigue == 0 && p.NumCardsDrawnThisTurn == drawnBefore,
                "no minions in deck: no heal (including no Auchenai-style conversion target), no draw or fatigue");
            Check(pendant.Zone == p.GraveyardZone && handMinion.Zone == p.HandZone && boardMinion.Zone == p.BoardZone
                && p.DeckZone.Count == 2, "the spell is consumed; hand and board minions are not offered; deck is unchanged");
        }

        // Empty deck: same resolution with no Discover, no heal and no fatigue.
        {
            var game = NewGame(seed: 46);
            var p = game.Player1;
            ClearDeck(p);
            p.Hero.Damage = 15;
            int fatigueBefore = p.Hero.Fatigue;
            int drawnBefore = p.NumCardsDrawnThisTurn;
            var pendant = ToHand(p, Pendant);
            Core2026Proof.PlayEntity(game, p, pendant);
            Check(p.Choice == null && !game.Resolution.HasSuspendedEffect && p.DeckZone.IsEmpty
                && p.Hero.Health == 15 && p.Hero.Fatigue == fatigueBefore && p.NumCardsDrawnThisTurn == drawnBefore
                && pendant.Zone == p.GraveyardZone,
                "empty deck: no Discover choice, no heal, no fatigue damage; the spell still resolves");
        }
    }

    private static void PendantCloneSnapshot()
    {
        var game = NewGame(seed: 47);
        var p = game.Player1;
        ClearDeck(p);
        var croc = ToDeck(p, "CS2_120");
        var yeti = ToDeck(p, "CS2_182");
        var ogre = ToDeck(p, "CS2_200");
        ToDeck(p, "CS2_029");
        p.Hero.Damage = 20;
        var pendant = ToHand(p, Pendant);
        Core2026Proof.PlayEntity(game, p, pendant);
        Check(p.Choice != null && game.GetPendingDecisions().Single().Options.Count == 3, "DEEP_026 choice is pending before cloning/snapshot");
        byte[] bytes = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(bytes);
        Check(bytes.SequenceEqual(restored.SaveSnapshot()), "pending DEEP_026 choice snapshot round-trips byte-identically");
        var clone = game.CloneExact(history: true);
        var originalOptions = game.GetPendingDecisions().Single().Options.Select(o => o.OptionId).ToArray();
        Check(originalOptions.SequenceEqual(clone.GetPendingDecisions().Single().Options.Select(o => o.OptionId)),
            "exact clone keeps the same pending Discover offer entities");
        Check(originalOptions.SequenceEqual(restored.GetPendingDecisions().Single().Options.Select(o => o.OptionId)),
            "snapshot restore keeps the same pending Discover offer entities");

        int index = OfferIndexFor(game, "CS2_182");
        Check(index >= 0, "Yeti is offered before cloning");
        AnswerChoice(game, index, "DEEP_026 original pick");
        AnswerChoice(clone, OfferIndexFor(clone, "CS2_182"), "DEEP_026 clone pick");
        AnswerChoice(restored, OfferIndexFor(restored, "CS2_182"), "DEEP_026 restored pick");
        var cloneP = clone.Player1;
        var restoredP = restored.Player1;
        Check(p.Hero.Health == 14 && cloneP.Hero.Health == 14 && restoredP.Hero.Health == 14,
            "original, exact clone and snapshot restore all heal 4 for the chosen Yeti");
        Check(yeti.Zone == p.HandZone && clone.IdEntityDic[yeti.Id].Zone == cloneP.HandZone
            && restored.IdEntityDic[yeti.Id].Zone == restoredP.HandZone,
            "each game draws the chosen physical Yeti into hand");
        Check(croc.Zone == p.DeckZone && ogre.Zone == p.DeckZone && clone.IdEntityDic[croc.Id].Zone == cloneP.DeckZone
            && restored.IdEntityDic[ogre.Id].Zone == restoredP.DeckZone,
            "unchosen minions stay in each deck");
        Check(Canonical.State(game) == Canonical.State(clone), "resolving DEEP_026 is clone-exact");
        Check(Canonical.State(game) == Canonical.State(restored), "resolving DEEP_026 after snapshot restore matches the original");
    }

    // ---------------------------------------------------------------- DMF_187 解读手相

    private static void PalmReadingDiscovery()
    {
        var game = NewGame(seed: 53);
        var p = game.Player1;
        var o = p.Opponent;
        var palm = ToHand(p, Palm);
        var fireball = ToHand(p, "CS2_029");   // spell, Cost 4 -> 3
        var pain = ToHand(p, "CS2_234");       // Priest spell, Cost 2 -> 1
        var divine = ToHand(p, "CS2_236");     // Priest spell, Cost 2 -> 1
        var mirror = ToHand(p, "CS2_027");     // spell, Cost 1 -> 0
        var yeti = ToHand(p, "CS2_182");       // non-spell minion, Cost 4
        var axe = ToHand(p, "CS2_106");        // non-spell weapon, Cost 3
        var oppSpell = ToHand(o, "CS2_029");   // opponent's spell, Cost 4
        var deckSpell = ToDeck(p, "CS2_025");  // spell in deck, Cost 2
        int handBefore = p.HandZone.Count;
        int drawnBefore = p.NumCardsDrawnThisTurn;

        Core2026Proof.PlayEntity(game, p, palm);
        Check(p.Choice != null && game.Resolution.HasSuspendedEffect, "DMF_187 suspends on its Discover");
        var decision = game.GetPendingDecisions().Single();
        Check(decision.Options.Count == 3, "Discover a spell offers exactly three options from the full spell pool");
        var offers = decision.Options.Select(x => (IPlayable)game.IdEntityDic[x.OptionId]).ToArray();
        Check(offers.Select(x => x.Card.Id).Distinct(StringComparer.Ordinal).Count() == 3, "the three offered spells are distinct");
        var pool = Cards.RandomPool(game, PoolDestination.Hand, palm, p);
        Check(!pool.Legacy, "proof match uses the modern non-legacy match pool");
        var eligible = pool.WithoutSource(pool.ClassAndNeutral(CardClass.PRIEST).Where(c => c.Type == CardType.SPELL).ToArray(), palm);
        Check(offers.All(x => x.Card.Type == CardType.SPELL && x.Card.Implemented && eligible.Contains(x.Card)
            && CardClassRules.IsAllowedInDeck(x.Card, CardClass.PRIEST)),
            "every offer is an implemented Priest-or-neutral spell from the match Discover pool");
        Check(!eligible.Any(c => c.IsSameCardAs(palm.Card)) && offers.All(x => !x.Card.IsSameCardAs(palm.Card)),
            "DMF_187 cannot Discover itself; its own definition is excluded from the random pool");
        Check(fireball.Cost == 4 && pain.Cost == 2 && divine.Cost == 2 && mirror.Cost == 1
            && yeti.Cost == 4 && axe.Cost == 3 && oppSpell.Cost == 4 && deckSpell.Cost == 2,
            "no hand spell is discounted before the choice is answered");
        Check(BuffCount(fireball, PalmEnchant) == 0 && BuffCount(pain, PalmEnchant) == 0, "no DMF_187e enchantment exists before the choice is answered");

        int pick = 1;
        string chosenId = offers[pick].Card.Id;
        int chosenBaseCost = offers[pick].Card.Cost;
        AnswerChoice(game, pick, "DMF_187 pick " + chosenId);
        var chosen = (IPlayable)game.IdEntityDic[offers[pick].Id];
        Check(p.Choice == null && !game.Resolution.HasSuspendedEffect, "DMF_187 Discover completes");
        Check(chosen.Zone == p.HandZone && p.HandZone.Contains(chosen), "the chosen spell enters the caster's hand");
        Check(BuffCount(chosen, PalmEnchant) == 1 && chosen.Cost == Math.Max(0, chosenBaseCost - 1),
            "the discovered spell is also discounted by (1), since the Discover happens first");
        Check(fireball.Cost == 3 && BuffCount(fireball, PalmEnchant) == 1
            && pain.Cost == 1 && BuffCount(pain, PalmEnchant) == 1
            && divine.Cost == 1 && BuffCount(divine, PalmEnchant) == 1
            && mirror.Cost == 0 && BuffCount(mirror, PalmEnchant) == 1,
            "all spells already in hand are reduced by (1) with one DMF_187e each; the current Cost floors at 0");
        Check(yeti.Cost == 4 && BuffCount(yeti, PalmEnchant) == 0 && axe.Cost == 3 && BuffCount(axe, PalmEnchant) == 0,
            "non-spell cards in hand are untouched");
        Check(oppSpell.Cost == 4 && BuffCount(oppSpell, PalmEnchant) == 0, "the opponent's spells are untouched");
        Check(deckSpell.Cost == 2 && BuffCount(deckSpell, PalmEnchant) == 0, "spells in the deck are not part of 'spells in your hand'");
        Check(p.HandZone.Count == handBefore - 1 + 1 && p.NumCardsDrawnThisTurn == drawnBefore,
            "palm leaves hand, the discovered spell enters, and no card is drawn");
        Check(chosen.AppliedEnchantments.Count(e => e.Card.Id == PalmEnchant) == 1 && fireball.AppliedEnchantments.Count(e => e.Card.Id == PalmEnchant) == 1,
            "exactly one cost enchantment per discounted spell");
    }

    private static void PalmReadingPool()
    {
        for (int seed = 1; seed <= 8; seed++)
        {
            var game = NewGame(seed: seed);
            var p = game.Player1;
            var palm = ToHand(p, Palm);
            ToHand(p, "CS2_029");
            Core2026Proof.PlayEntity(game, p, palm);
            var decision = game.GetPendingDecisions().Single();
            Check(decision.Options.Count == 3, "seed " + seed + ": Discover a spell offers 3 options from the full pool");
            var offers = decision.Options.Select(x => (IPlayable)game.IdEntityDic[x.OptionId]).ToArray();
            Check(offers.Select(x => x.Card.Id).Distinct(StringComparer.Ordinal).Count() == 3, "seed " + seed + ": the three offers are distinct cards");
            var pool = Cards.RandomPool(game, PoolDestination.Hand, palm, p);
            var eligible = pool.WithoutSource(pool.ClassAndNeutral(CardClass.PRIEST).Where(c => c.Type == CardType.SPELL).ToArray(), palm);
            Check(offers.All(x => x.Card.Type == CardType.SPELL && eligible.Contains(x.Card)
                && CardClassRules.IsAllowedInDeck(x.Card, CardClass.PRIEST) && !x.Card.IsSameCardAs(palm.Card)),
                "seed " + seed + ": every offer is an eligible non-source Priest/neutral spell");
            int pick = seed % 3;
            AnswerChoice(game, pick, "DMF_187 seed " + seed + " pick");
            Check(p.HandZone.OfType<Spell>().All(s => BuffCount(s, PalmEnchant) == 1),
                "seed " + seed + ": every spell in hand after the cast carries one discount");
        }
    }

    private static void PalmReadingStackAndFuture()
    {
        var game = NewGame(seed: 59);
        var p = game.Player1;
        ClearDeck(p);
        for (int i = 0; i < 6; i++) ToDeck(p, "CS2_182"); // minions only: later natural draws cannot change hand spell Costs
        var firstPalm = ToHand(p, Palm);
        var secondPalm = ToHand(p, Palm);
        var fireball = ToHand(p, "CS2_029"); // 4
        var pain = ToHand(p, "CS2_234");     // 2
        var divine = ToHand(p, "CS2_236");   // 2
        var mirror = ToHand(p, "CS2_027");   // 1
        var yetiHand = ToHand(p, "CS2_182"); // non-spell
        int handBefore = p.HandZone.Count;

        Core2026Proof.PlayEntity(game, p, firstPalm);
        var offers1 = game.GetPendingDecisions().Single().Options.Select(x => (IPlayable)game.IdEntityDic[x.OptionId]).ToArray();
        AnswerChoice(game, 0, "DMF_187 first cast pick");
        var firstChosen = (IPlayable)game.IdEntityDic[offers1[0].Id];
        Check(firstChosen.Zone == p.HandZone && BuffCount(firstChosen, PalmEnchant) == 1,
            "first discovered spell enters hand with one discount");
        Check(secondPalm.Cost == 2 && BuffCount(secondPalm, PalmEnchant) == 1,
            "another Palm Reading already in hand is a spell and receives the first cast's -1 (3 -> 2)");
        Check(fireball.Cost == 3 && BuffCount(fireball, PalmEnchant) == 1
            && pain.Cost == 1 && BuffCount(pain, PalmEnchant) == 1
            && divine.Cost == 1 && BuffCount(divine, PalmEnchant) == 1
            && mirror.Cost == 0 && BuffCount(mirror, PalmEnchant) == 1,
            "first cast reduces every other spell in hand by (1)");

        // Second cast: the already discounted Palm Reading costs 2; PlayEntity checks the charged Mana equals its current Cost.
        Core2026Proof.PlayEntity(game, p, secondPalm);
        Check(p.UsedMana == 2, "second Palm Reading is played for its discounted current Cost (2)");
        Check(p.Choice != null, "second Palm Reading opens its own Discover");
        var offers2 = game.GetPendingDecisions().Single().Options.Select(x => (IPlayable)game.IdEntityDic[x.OptionId]).ToArray();
        Check(offers2.Length == 3, "second cast also offers 3 spells");
        AnswerChoice(game, 1, "DMF_187 second cast pick");
        var secondChosen = (IPlayable)game.IdEntityDic[offers2[1].Id];
        Check(secondChosen.Zone == p.HandZone && BuffCount(secondChosen, PalmEnchant) == 1
            && secondChosen.Cost == Math.Max(0, secondChosen.Card.Cost - 1),
            "second discovered spell gets only the second cast's (1) reduction");
        Check(fireball.Cost == 2 && BuffCount(fireball, PalmEnchant) == 2,
            "second cast stacks another -1 on a spell still in hand (4 -> 3 -> 2)");
        Check(pain.Cost == 0 && BuffCount(pain, PalmEnchant) == 2
            && divine.Cost == 0 && BuffCount(divine, PalmEnchant) == 2
            && mirror.Cost == 0 && BuffCount(mirror, PalmEnchant) == 2,
            "reductions stack; the current Cost floors at 0 while both enchantments remain attached");
        Check(firstChosen.Cost == Math.Max(0, firstChosen.Card.Cost - 2) && BuffCount(firstChosen, PalmEnchant) == 2,
            "the first discovered spell receives both reductions while still in hand");
        Check(yetiHand.Cost == 4 && BuffCount(yetiHand, PalmEnchant) == 0, "non-spells remain untouched after stacking");
        Check(p.HandZone.Count == handBefore - 2 + 2, "both played Palm Readings leave hand and both discovered spells enter");

        // Discounts persist across turns for spells that stay in hand.
        Check(game.Process(EndTurnTask.Any(p)) && game.Process(EndTurnTask.Any(p.Opponent)), "end turn round-trip accepted");
        Check(fireball.Cost == 2 && BuffCount(fireball, PalmEnchant) == 2 && pain.Cost == 0 && BuffCount(pain, PalmEnchant) == 2,
            "hand spell cost reductions persist across turns");
        Check(fireball.Zone == p.HandZone && yetiHand.Zone == p.HandZone, "discounted spells stay in hand across the turn cycle");

        // Spells entering hand after the effect are not discounted.
        var lateSpell = ToHand(p, "CS2_025"); // Arcane Explosion, Cost 2
        Check(lateSpell.Cost == 2 && BuffCount(lateSpell, PalmEnchant) == 0,
            "a spell that enters hand after the casts is not reduced (future spells unaffected)");
    }

    private static void PalmReadingFullHand()
    {
        var game = NewGame(seed: 61);
        var p = game.Player1;
        var palm = ToHand(p, Palm);
        var fireball = ToHand(p, "CS2_029"); // 4 -> 3
        var pain = ToHand(p, "CS2_234");     // 2 -> 1
        ToHand(p, "CS2_182");                // non-spell filler
        for (int i = 0; i < 6; i++) ToHand(p, "CS2_182");
        Check(p.HandZone.Count == 10, "test setup: hand starts with 10 cards including DMF_187");
        Core2026Proof.PlayEntity(game, p, palm);
        Check(p.Choice != null && p.HandZone.Count == 9, "DMF_187 still opens Discover with one hand slot free after the spell leaves hand");
        ToHand(p, "CS2_106"); // fill the last slot with a non-spell before answering
        Check(p.HandZone.IsFull, "test setup: hand is full when the Discover choice is answered");
        var offers = game.GetPendingDecisions().Single().Options.Select(x => (IPlayable)game.IdEntityDic[x.OptionId]).ToArray();
        AnswerChoice(game, 0, "DMF_187 pick with a full hand");
        var chosen = (IPlayable)game.IdEntityDic[offers[0].Id];
        Check(chosen.Zone == p.GraveyardZone && !p.HandZone.Contains(chosen) && p.HandZone.Count == 10,
            "chosen spell is burned when the hand is full; hand stays at 10");
        Check(BuffCount(chosen, PalmEnchant) == 0, "the burned spell never entered hand and receives no discount");
        Check(fireball.Cost == 3 && BuffCount(fireball, PalmEnchant) == 1
            && pain.Cost == 1 && BuffCount(pain, PalmEnchant) == 1,
            "spells already in hand are still reduced by (1) when the discovered card is burned");
        Check(p.HandZone.Count(x => x.Card.Id == "CS2_106") == 1 && p.HandZone.Count(x => x.Card.Id == "CS2_182") == 7,
            "non-spell cards in the full hand are untouched");
    }

    private static void PalmReadingCloneSnapshot()
    {
        var game = NewGame(seed: 67);
        var p = game.Player1;
        var palm = ToHand(p, Palm);
        var fireball = ToHand(p, "CS2_029");
        var pain = ToHand(p, "CS2_234");
        var yeti = ToHand(p, "CS2_182");
        Core2026Proof.PlayEntity(game, p, palm);
        Check(p.Choice != null && game.Resolution.HasSuspendedEffect, "DMF_187 choice is pending before cloning/snapshot");
        byte[] bytes = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(bytes);
        Check(bytes.SequenceEqual(restored.SaveSnapshot()), "pending DMF_187 choice snapshot round-trips byte-identically");
        var clone = game.CloneExact(history: true);
        var originalOptions = game.GetPendingDecisions().Single().Options.Select(o => o.OptionId).ToArray();
        Check(originalOptions.SequenceEqual(clone.GetPendingDecisions().Single().Options.Select(o => o.OptionId)),
            "exact clone keeps the same pending spell offers");
        Check(originalOptions.SequenceEqual(restored.GetPendingDecisions().Single().Options.Select(o => o.OptionId)),
            "snapshot restore keeps the same pending spell offers");
        int pick = 1;
        AnswerChoice(game, pick, "DMF_187 original pick");
        AnswerChoice(clone, pick, "DMF_187 clone pick");
        AnswerChoice(restored, pick, "DMF_187 restored pick");
        var cloneP = clone.Player1;
        var restoredP = restored.Player1;
        Check(fireball.Cost == 3 && BuffCount(fireball, PalmEnchant) == 1
            && ((IPlayable)clone.IdEntityDic[fireball.Id]).Cost == 3
            && ((IPlayable)restored.IdEntityDic[fireball.Id]).Cost == 3,
            "original, exact clone and snapshot restore each discount the held Fireball to 3");
        Check(pain.Cost == 1 && ((IPlayable)clone.IdEntityDic[pain.Id]).Cost == 1
            && ((IPlayable)restored.IdEntityDic[pain.Id]).Cost == 1,
            "original, exact clone and snapshot restore each discount the held Shadow Word: Pain to 1");
        Check(((IPlayable)clone.IdEntityDic[yeti.Id]).Cost == 4 && ((IPlayable)restored.IdEntityDic[yeti.Id]).Cost == 4,
            "non-spell remains untouched after clone and snapshot restore");
        Check(p.HandZone.Count == 4 && cloneP.HandZone.Count == 4 && restoredP.HandZone.Count == 4,
            "all three games hold Fireball, Shadow Word: Pain, Yeti and the discovered spell");
        Check(Canonical.State(game) == Canonical.State(clone), "resolving DMF_187 is clone-exact");
        Check(Canonical.State(game) == Canonical.State(restored), "resolving DMF_187 after snapshot restore matches the original");
    }

    // ---------------------------------------------------------------- SW_441 纳鲁碎片

    private static void ShardSilence()
    {
        var game = NewGame(seed: 71);
        var p = game.Player1;
        var o = p.Opponent;
        ClearDeck(o);
        // Enemy board (seven slots): Deathrattle, Taunt, Stealth, aura, plain, second Deathrattle, dormant/untouchable.
        var enemyLoot = OnBoard(o, "EX1_096");      // Loot Hoarder: Deathrattle draw a card
        var enemySenjin = OnBoard(o, "CS2_179");    // Taunt
        var enemyWorgen = OnBoard(o, "EX1_010");    // Stealth
        var enemyWolf = OnBoard(o, "EX1_162");      // adjacent minions have +1 Attack
        var enemyCroc = OnBoard(o, "CS2_120");      // adjacent to the Wolf: 2/3 with +1 Attack
        var enemyGolem = OnBoard(o, "EX1_556");     // Harvest Golem: Deathrattle summon 2/1
        var enemyDormant = OnBoard(o, "CS2_065");   // Voidwalker, put to sleep below
        Check(DormantRules.Make(enemyDormant, 2, "TIME_046e", o.Hero) && enemyDormant.IsDormant,
            "test setup: enemy Voidwalker is Dormant/Untouchable");
        // Friendly board: the same kinds of minions, plus a friendly aura pair, must remain untouched.
        var friendlyLoot = OnBoard(p, "EX1_096");
        var friendlySenjin = OnBoard(p, "CS2_179");
        var friendlyBoar = OnBoard(p, "CS2_171");
        var friendlyWolf = OnBoard(p, "EX1_162");
        var friendlyCroc = OnBoard(p, "CS2_120");
        var shard = ToHand(p, Shard);
        var keep = ToHand(p, "CS2_182");

        Check(enemyCroc.AttackDamage == 3 && enemyWorgen.AttackDamage == 3 && enemyWolf.AttackDamage == 2,
            "before: Dire Wolf aura gives both adjacent enemy minions +1 Attack");
        Check(enemyLoot.HasDeathrattle && enemyGolem.HasDeathrattle && enemySenjin.HasTaunt
            && enemyWorgen.HasStealth,
            "before: enemy minions have their printed Deathrattle/Stealth/Taunt keywords");
        Check(!enemyLoot.IsSilenced && !enemySenjin.IsSilenced && !enemyWorgen.IsSilenced && !enemyWolf.IsSilenced
            && !enemyCroc.IsSilenced && !enemyGolem.IsSilenced,
            "before: no enemy minion is silenced");
        Check(friendlyCroc.AttackDamage == 3 && friendlyLoot.HasDeathrattle && friendlySenjin.HasTaunt
            && friendlyBoar.HasCharge && !friendlyLoot.IsSilenced && !friendlyCroc.IsSilenced,
            "before: friendly board has the same keywords and an active friendly Dire Wolf aura");

        var playTask = p.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == shard.Id);
        Check(playTask != null && playTask.Target == null, "SW_441 is offered as an untargeted spell, even with a Stealthed enemy minion present");
        Core2026Proof.PlayEntity(game, p, shard);
        Check(shard.Zone == p.GraveyardZone && p.UsedMana == 1 && p.HandZone.Count == 1 && keep.Zone == p.HandZone,
            "SW_441 costs 1 mana and resolves immediately without a choice; the spell goes to the graveyard");

        Check(enemyLoot.IsSilenced && enemySenjin.IsSilenced && enemyWorgen.IsSilenced && enemyWolf.IsSilenced
            && enemyCroc.IsSilenced && enemyGolem.IsSilenced,
            "every enemy minion (including the Stealthed Worgen) is silenced");
        Check(!enemyLoot.HasDeathrattle && !enemyGolem.HasDeathrattle && !enemySenjin.HasTaunt
            && !enemyWorgen.HasStealth && !enemyCroc.HasTaunt,
            "silence removes enemy Deathrattle, Taunt and Stealth keywords");
        Check(enemyCroc.AttackDamage == 2 && enemyWorgen.AttackDamage == 2 && enemyWolf.AttackDamage == 2,
            "silencing the enemy Dire Wolf Alpha stops its aura (adjacent minions return to 2 Attack)");
        Check(enemyCroc.Health == 3 && enemySenjin.Health == 5 && enemyWolf.Health == 2 && enemyLoot.Health == 1,
            "silence changes no enemy Health values");
        Check(enemyDormant.IsDormant && !enemyDormant.IsSilenced && enemyDormant.HasTaunt,
            "Dormant/Untouchable enemy minion is skipped by the shared area-silence selection and keeps its Taunt");
        Check(!friendlyLoot.IsSilenced && !friendlySenjin.IsSilenced && !friendlyBoar.IsSilenced
            && !friendlyWolf.IsSilenced && !friendlyCroc.IsSilenced,
            "all friendly minions are untouched (not silenced)");
        Check(friendlyLoot.HasDeathrattle && friendlySenjin.HasTaunt && friendlyBoar.HasCharge
            && friendlyCroc.AttackDamage == 3 && friendlyWolf.AttackDamage == 2,
            "friendly Deathrattle/Taunt/Charge keywords and friendly Dire Wolf aura remain active");
        Check(p.Hero.Health == 30 && o.Hero.Health == 30 && p.Hero.Armor == 0 && o.Hero.Armor == 0,
            "SW_441 deals no damage to either hero and grants no Armor");

        // Deathrattles on silenced enemy minions no longer fire.
        int enemyDrawnBefore = o.NumCardsDrawnThisTurn;
        int enemyDeckBefore = o.DeckZone.Count;
        Core2026Proof.Kill(game, enemyLoot);
        Check(enemyLoot.Zone == o.GraveyardZone && o.NumCardsDrawnThisTurn == enemyDrawnBefore && o.DeckZone.Count == enemyDeckBefore,
            "silenced enemy Loot Hoarder dies without drawing a card");
        int enemyBoardBefore = o.BoardZone.Count;
        Core2026Proof.Kill(game, enemyGolem);
        Check(enemyGolem.Zone == o.GraveyardZone && o.BoardZone.Count == enemyBoardBefore - 1
            && o.BoardZone.All(m => m.Card.Id != "EX1_556t"),
            "silenced enemy Harvest Golem dies without summoning a Damaged Golem");
        // Friendly Loot Hoarder still has its Deathrattle and draws when it dies.
        int friendlyDrawnBefore = p.NumCardsDrawnThisTurn;
        int friendlyHandBefore = p.HandZone.Count;
        int friendlyDeckBefore = p.DeckZone.Count;
        Core2026Proof.Kill(game, friendlyLoot);
        Check(friendlyLoot.Zone == p.GraveyardZone && p.NumCardsDrawnThisTurn == friendlyDrawnBefore + 1
            && p.HandZone.Count == friendlyHandBefore + 1 && p.DeckZone.Count == friendlyDeckBefore - 1,
            "friendly Loot Hoarder keeps its Deathrattle and draws a card when it dies");
    }

    private static void ShardEmptyBoard()
    {
        var game = NewGame(seed: 73);
        var p = game.Player1;
        var o = p.Opponent;
        var friendly = OnBoard(p, "CS2_182");
        var friendlyTaunt = OnBoard(p, "CS2_179");
        var shard = ToHand(p, Shard);
        var keep = ToHand(p, "CS2_120");
        Check(o.BoardZone.Count == 0, "test setup: no enemy minions");
        Core2026Proof.PlayEntity(game, p, shard);
        Check(shard.Zone == p.GraveyardZone && p.UsedMana == 1 && p.Choice == null && !game.Resolution.HasSuspendedEffect,
            "SW_441 plays normally with an empty enemy board and no target");
        Check(o.BoardZone.Count == 0 && p.Hero.Health == 30 && o.Hero.Health == 30,
            "empty enemy board: nothing silences, no damage, no new minions");
        Check(friendly.Zone == p.BoardZone && !friendly.IsSilenced && friendly.HasTaunt == false
            && friendlyTaunt.Zone == p.BoardZone && friendlyTaunt.HasTaunt && !friendlyTaunt.IsSilenced
            && keep.Zone == p.HandZone,
            "friendly minions and hand cards are untouched on an empty enemy board");
    }

    private static void ShardTrade()
    {
        var game = NewGame(seed: 79);
        var p = game.Player1;
        var o = p.Opponent;
        ClearDeck(p);
        var shard = ToHand(p, Shard);
        var keep = ToHand(p, "CS2_182");
        var second = ToDeck(p, "CS2_120");
        var third = ToDeck(p, "CS2_182");
        var top = ToDeck(p, "CS2_200"); // ToDeck appends; the last card added is the top card drawn by Trade
        var enemyLoot = OnBoard(o, "EX1_096");
        var enemySenjin = OnBoard(o, "CS2_179");
        var enemyWolf = OnBoard(o, "EX1_162");
        var enemyCroc = OnBoard(o, "CS2_120");
        p.BaseMana = 10;
        p.UsedMana = 0;
        p.TemporaryMana = 0;
        int handBefore = p.HandZone.Count;
        int deckBefore = p.DeckZone.Count;
        int spentBefore = p.TotalManaSpentThisGame;
        int drawnBefore = p.NumCardsDrawnThisTurn;
        int playedBefore = p.NumCardsPlayedThisTurn;

        var options = p.Options();
        var tradeOption = options.FirstOrDefault(t => t is TradeCardTask && t.Source?.Id == shard.Id);
        var playOption = options.FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == shard.Id);
        Check(tradeOption != null && tradeOption.Target == null, "SW_441 is offered for Trade with no target");
        Check(playOption != null && playOption.Target == null, "SW_441 is also offered as an untargeted play for 1 mana");
        Check(TradeCardTask.IsValid(p, shard), "TradeCardTask.IsValid for SW_441 with mana and a non-empty deck");

        var clone = game.CloneExact(history: true);
        Check(game.Process(TradeCardTask.Any(p, shard)), "trade accepted");
        Check(clone.Process(TradeCardTask.Any(clone.Player1, (IPlayable)clone.IdEntityDic[shard.Id])), "exact clone trade accepted");
        Check(Canonical.State(game) == Canonical.State(clone), "trade uses cloneable game RNG/state");
        Check(p.UsedMana == 1 && p.TotalManaSpentThisGame == spentBefore + 1 && p.TemporaryMana == 0,
            "trading SW_441 costs 1 mana");
        Check(p.HandZone.Count == handBefore && p.DeckZone.Count == deckBefore,
            "trade swaps one card out and one card in: hand and deck sizes unchanged");
        Check(shard.Zone == p.DeckZone && p.DeckZone.Contains(shard),
            "the traded SW_441 is shuffled into the deck as the same entity");
        Check(top.Zone == p.HandZone && p.HandZone.Contains(top) && second.Zone == p.DeckZone && p.DeckZone.Contains(second),
            "the original top card is drawn; the rest of the deck stays in the deck");
        Check(p.NumCardsDrawnThisTurn == drawnBefore + 1 && p.NumCardsPlayedThisTurn == playedBefore,
            "trade draws one card and plays nothing");
        Check(!p.GraveyardZone.Contains(shard) && shard.Zone == p.DeckZone, "trading does not cast or discard SW_441");
        Check(!enemyLoot.IsSilenced && !enemySenjin.IsSilenced && !enemyWolf.IsSilenced && !enemyCroc.IsSilenced
            && enemyLoot.HasDeathrattle && enemySenjin.HasTaunt && enemyCroc.AttackDamage == 3,
            "trading SW_441 triggers no silence: enemy keywords, Deathrattle and Dire Wolf aura remain active");
        Check(p.Hero.Health == 30 && o.Hero.Health == 30 && keep.Zone == p.HandZone
            && keep is Minion keepMinion && !keepMinion.IsSilenced,
            "trading SW_441 deals no damage and leaves other hand cards untouched");

        // Draw the traded card again and play it: the same traded definition still has Tradeable and the silence script.
        Check(shard.Zone == p.DeckZone, "traded SW_441 is still in the deck");
        Generic.Draw(p, shard);
        Check(shard.Zone == p.HandZone && p.HandZone.Contains(shard), "traded SW_441 can be drawn back into hand");
        Core2026Proof.PlayEntity(game, p, shard);
        Check(shard.Zone == p.GraveyardZone && p.UsedMana == 1, "the traded/drawn copy is playable for 1 mana and goes to the graveyard");
        Check(enemyLoot.IsSilenced && enemySenjin.IsSilenced && enemyWolf.IsSilenced && enemyCroc.IsSilenced
            && !enemyLoot.HasDeathrattle && !enemySenjin.HasTaunt && enemyCroc.AttackDamage == 2,
            "playing the previously traded copy silences all enemy minions and stops Deathrattle/Taunt/aura");
        Check(keep.Zone == p.HandZone && p.HandZone.Contains(top), "other hand cards remain untouched by the replay");

        // Trade unavailable with an empty deck.
        var emptyDeckGame = NewGame(seed: 83);
        var q = emptyDeckGame.Player1;
        ClearDeck(q);
        var lone = ToHand(q, Shard);
        Check(!TradeCardTask.IsValid(q, lone)
            && !q.Options().Any(t => t is TradeCardTask && t.Source?.Id == lone.Id)
            && !emptyDeckGame.Process(TradeCardTask.Any(q, lone)),
            "trade is unavailable and rejected when the deck is empty");

        // Trade unavailable without the 1 mana.
        ToDeck(q, "CS2_182");
        q.BaseMana = 1;
        q.UsedMana = 1;
        q.TemporaryMana = 0;
        Check(!TradeCardTask.IsValid(q, lone)
            && !q.Options().Any(t => t is TradeCardTask && t.Source?.Id == lone.Id)
            && !emptyDeckGame.Process(TradeCardTask.Any(q, lone)),
            "trade is unavailable and rejected without the 1 mana cost");
    }
}
