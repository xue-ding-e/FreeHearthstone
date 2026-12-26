using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// ISLAND_VACATION (Perils in Paradise + The Traveling Travel Agency, set 1905) tail batch: the remaining
    /// collectible VAC_/WORK_ gaps that can be built on existing shared primitives, together with the tokens and
    /// enchantments they create. Registered by <see cref="WildModules"/> as Wild effect modules and kept out of the
    /// frozen legacy random pools. Runtime proofs: tests/engine-proof/IslandTailProof.cs.
    ///
    /// Cards in this batch (official zhCN names):
    ///   VAC_431 畅游海底 (Under the Sea)            VAC_907 星夜露宿 (Sleep Under the Stars, + VAC_907t1..t3)
    ///   WORK_025 数据分析狮 (Number Cruncher, + WORK_025a/b, WORK_025ae/be)
    ///   WORK_070 灵魂检索 (Soul Searching)          WORK_001 信任背摔 (Trust Fall, + WORK_001e/e2)
    ///   VAC_957 惬意的沃金 (Chillin' Vol'jin, + VAC_957e)   VAC_444 规划狂人 (Overplanner)
    ///   VAC_702 经理马林 (Marin the Manager, + VAC_702t/t2/t3/t4)
    ///   VAC_959 诚信商家格里伏塔 (Griftah, Trusted Vendor, + seven real and seven phony amulets and three actors)
    ///   VAC_523 混调师 (Mixologist, + VAC_523t Mixologist's Special)
    ///
    /// The two printed "Choose Thrice" cards use the same saved-play sequential recipe facility as EDR_209
    /// (ForestLordCenarius): each choice resolves before the next and may repeat, and the pending choice survives
    /// CloneExact / SaveSnapshot / LoadSnapshot / history canonicalisation.
    /// </summary>
    internal static partial class WildIslandTailBatch
    {
        private const int SetId = 1905;

        // VAC_702's four fantastic treasures (Marin the Manager picks one; the other three are shuffled into the deck).
        private static readonly string[] MarinTreasures = { "VAC_702t", "VAC_702t2", "VAC_702t3", "VAC_702t4" };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Ready(Card card)
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
            }
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card => { Ready(card); configure?.Invoke(card); });
            }

            IslandCompletion.Apply(Add);

            // ================================================================ VAC_431 Under the Sea 畅游海底

            // [VAC_431] Under the Sea 鈥?6-mana Mage Rare spell:
            // Draw a different spell. Summon a random minion of that spell's Cost.
            // "Different" means a spell card other than this card: copies of VAC_431 still in the deck are skipped.
            // One uniform game-RNG pick among the eligible spells, then one uniform pick among the Summon-pool
            // minions whose printed Cost equals the drawn spell's Cost.
            Add(107850, "VAC_431", card =>
            {
                RequireSpell(card, "VAC_431", 6, CardClass.MAGE, Rarity.RARE, 0);
                card.Power = new Power { PowerTask = new CustomTask(UnderTheSea) };
            });

            // ================================================================ VAC_907 Sleep Under the Stars 星夜露宿

            // [VAC_907] Sleep Under the Stars 鈥?8-mana Druid Epic Arcane spell:
            // Choose Thrice - Draw 2 cards; Gain 5 Armor; Refresh 3 Mana Crystals.
            // Three independent saved-play choices over the three printed constellation option cards, each resolving
            // before the next. Any option may be chosen repeatedly (three copies of Draw 2 are legal).
            Add(105813, "VAC_907", card =>
            {
                RequireSpell(card, "VAC_907", 8, CardClass.DRUID, Rarity.EPIC, 1);
                var choice = StateTaskList.Suspendable("client/VAC_907/choice/v1",
                    new DiscoverThenContinueTask("VAC_907t1", "VAC_907t2", "VAC_907t3"),
                    EffectContext.Task(ResolveSleepUnderTheStars));
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/VAC_907/choose-thrice/v1", choice, choice, choice)
                };
            });
            // [VAC_907t1] Cat Constellation 猎豹星座 鈥?8-mana Druid Epic Arcane token spell: Draw 2 cards.
            Add(111996, "VAC_907t1", card =>
            {
                RequireToken(card, "VAC_907t1", CardType.SPELL, 8, 0, 0, CardClass.DRUID, Rarity.EPIC);
                Require(card[GameTag.SPELL_SCHOOL] == 1, "VAC_907t1", "Arcane option token");
                card.Power = new Power();
            });
            // [VAC_907t2] Bear Constellation 巨熊星座 鈥?8-mana Druid Epic Arcane token spell: Gain 5 Armor.
            Add(111997, "VAC_907t2", card =>
            {
                RequireToken(card, "VAC_907t2", CardType.SPELL, 8, 0, 0, CardClass.DRUID, Rarity.EPIC);
                Require(card[GameTag.SPELL_SCHOOL] == 1, "VAC_907t2", "Arcane option token");
                card.Power = new Power();
            });
            // [VAC_907t3] Moonkin Constellation 枭兽星座 鈥?8-mana Druid Epic Arcane token spell: Refresh 3 Mana Crystals.
            Add(111998, "VAC_907t3", card =>
            {
                RequireToken(card, "VAC_907t3", CardType.SPELL, 8, 0, 0, CardClass.DRUID, Rarity.EPIC);
                Require(card[GameTag.SPELL_SCHOOL] == 1, "VAC_907t3", "Arcane option token");
                card.Power = new Power();
            });

            // ================================================================ WORK_025 Number Cruncher 数据分析狮

            // [WORK_025] Number Cruncher 鈥?4-mana 2/1 Druid Rare Beast with Rush and Taunt:
            // Choose Thrice - Gain +2 Attack; or +2 Health.
            // Three saved-play choices between the two printed projection option cards, applied to this minion
            // through the printed WORK_025ae / WORK_025be buff actors. Any option may be chosen repeatedly.
            Add(110789, "WORK_025", card =>
            {
                Require(card, "WORK_025", CardType.MINION, 4, 2, 1, CardClass.DRUID, Rarity.RARE);
                Require(card.IsRace(Race.BEAST) && card[GameTag.RUSH] == 1 && card[GameTag.TAUNT] == 1,
                    "WORK_025", "Rush Taunt Beast body");
                var choice = StateTaskList.Suspendable("client/WORK_025/choice/v1",
                    new DiscoverThenContinueTask("WORK_025a", "WORK_025b"),
                    EffectContext.Task(ResolveNumberCruncher));
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/WORK_025/choose-thrice/v1", choice, choice, choice)
                };
            });
            // [WORK_025a] Aggressive Projections 激进预估 鈥?4-mana Druid token option spell: +2 Attack.
            Add(110790, "WORK_025a", card =>
            {
                RequireToken(card, "WORK_025a", CardType.SPELL, 4, 0, 0, CardClass.DRUID, Rarity.INVALID);
                card.Power = new Power();
            });
            // [WORK_025b] Conservative Forecast 保守预估 鈥?4-mana Druid token option spell: +2 Health.
            Add(110792, "WORK_025b", card =>
            {
                RequireToken(card, "WORK_025b", CardType.SPELL, 4, 0, 0, CardClass.DRUID, Rarity.INVALID);
                card.Power = new Power();
            });
            // [WORK_025ae] Aggressive Projections 鈥?+2 Attack actor.
            Add(110791, "WORK_025ae", card =>
            {
                RequireEnchant(card, "WORK_025ae", CardClass.DRUID, "Aggressive Projections");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) };
            });
            // [WORK_025be] Conservative Forecast 鈥?+2 Health actor.
            Add(110793, "WORK_025be", card =>
            {
                RequireEnchant(card, "WORK_025be", CardClass.DRUID, "Conservative Forecast");
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(2)) };
            });

            // ================================================================ WORK_070 Soul Searching 灵魂检索

            // [WORK_070] Soul Searching 鈥?2-mana Death Knight Common Shadow spell (2 Unholy runes):
            // Discover a card from your deck. Spend 5 Corpses to copy it.
            // A real Discover over the physical cards in the deck: the chosen card is copied into hand (the original
            // stays in the deck). If at least 5 Corpses are available and the hand has room, the printed
            // CORPSE_SPENDER cost is paid and a second copy is generated into hand.
            Add(111485, "WORK_070", card =>
            {
                RequireSpell(card, "WORK_070", 2, CardClass.DEATHKNIGHT, Rarity.COMMON, 6);
                Require(card[GameTag.DISCOVER] == 1 && card[GameTag.COST_UNHOLY] == 2 &&
                    card[GameTag.CORPSE_SPENDER] == 1, "WORK_070", "Unholy Discover corpse-spender spell");
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/WORK_070/v1",
                        new DiscoverThenContinueTask(DiscoverEntitySource.Deck, DiscoverEntityAction.CopyToHand),
                        new CustomTask(SoulSearchingCopy))
                };
            });

            // ================================================================ WORK_001 Trust Fall 信任背摔

            // [WORK_001] Trust Fall 鈥?4-mana Paladin Rare spell with Discover:
            // Discover two minions that cost (5) or less. They gain each other's Attack and Health.
            // Two sequential real Discover choices over the implemented collectible Wild-legal minions of Cost 5 or
            // less. Each chosen minion enters hand; after both picks the printed WORK_001e actor is attached to the
            // first minion (+second minion's Attack and Health) and WORK_001e2 to the second minion (+first minion's
            // Attack and Health). The stats are added, never set to the other minion's stats.
            Add(110844, "WORK_001", card =>
            {
                RequireSpell(card, "WORK_001", 4, CardClass.PALADIN, Rarity.RARE, 0);
                Require(card[GameTag.DISCOVER] == 1 && card[GameTag.USE_DISCOVER_VISUALS] == 1,
                    "WORK_001", "Discover spell");
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/WORK_001/v1",
                        new DiscoverThenContinueTask(TrustFallOffers),
                        new CustomTask(TrustFallRemember),
                        new DiscoverThenContinueTask(TrustFallOffers),
                        new CustomTask(TrustFallFinish))
                };
            });
            // [WORK_001e] Reassured 互相放心 鈥?script-stat actor: the first chosen minion gains the second's Attack/Health.
            Add(110845, "WORK_001e", card =>
            {
                RequireEnchant(card, "WORK_001e", CardClass.NEUTRAL, "Reassured");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)).WithScriptStats() };
            });
            // [WORK_001e2] Trusting 彼此信任 鈥?script-stat actor: the second chosen minion gains the first's Attack/Health.
            Add(110851, "WORK_001e2", card =>
            {
                RequireEnchant(card, "WORK_001e2", CardClass.PALADIN, "Trusting");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)).WithScriptStats() };
            });

            // ================================================================ VAC_957 Chillin' Vol'jin 惬意的沃金

            // [VAC_957] Chillin' Vol'jin 鈥?3-mana 3/3 Priest Legendary (Hunter Tourist):
            // Battlecry: Choose 2 minions. Swap their stats.
            // Two sequential selections over every living minion on both sides (heroes excluded); the second choice
            // excludes the first pick. The printed VAC_957e Spirit Swap actor carries the other minion's current
            // Attack and Health as SET script values. With fewer than two minions nothing is swapped.
            Add(108887, "VAC_957", card =>
            {
                Require(card, "VAC_957", CardType.MINION, 3, 3, 3, CardClass.PRIEST, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "VAC_957", "Battlecry body");
                const string group = "vac-957-voljin";
                var nextPick = new SelectorSpec(SelectorSource.Board, SelectorSide.Both, cardType: CardType.MINION,
                    groupKey: group, excludeEarlierPicks: true);
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/VAC_957/v1",
                        new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board, SelectorSide.Both,
                            cardType: CardType.MINION, groupKey: group, excludeEarlierPicks: true)),
                        new CustomTask(VoljinRememberFirst),
                        new SelectEntityThenContinueTask(nextPick),
                        new CustomTask(VoljinSwap))
                };
            });
            // [VAC_957e] Spirit Swap 灵魂互换 鈥?official stat-swap actor ("Swapped stats.").
            Add(116212, "VAC_957e", card =>
            {
                RequireEnchant(card, "VAC_957e", CardClass.NEUTRAL, "Spirit Swap");
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(0), Effects.SetMaxHealth(0)) { UseScriptTag = true } };
            });

            // ================================================================ VAC_444 Overplanner 规划狂人

            // [VAC_444] Overplanner 鈥?3-mana 3/3 Neutral Common minion:
            // Battlecry: Choose three cards from your deck to put on top in that order.
            // Three sequential deck look-and-pick choices (each samples up to three random cards still in the deck;
            // previously picked physical cards are moved aside and are never offered again). The first pick ends up
            // on top, the second directly beneath it, and the third beneath that.
            Add(108431, "VAC_444", card =>
            {
                Require(card, "VAC_444", CardType.MINION, 3, 3, 3, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1, "VAC_444", "Battlecry body");
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/VAC_444/v1",
                        new DiscoverThenContinueTask(DiscoverEntitySource.DeckLook, DiscoverEntityAction.Select),
                        new CustomTask(OverplannerPick),
                        new DiscoverThenContinueTask(DiscoverEntitySource.DeckLook, DiscoverEntityAction.Select),
                        new CustomTask(OverplannerPick),
                        new DiscoverThenContinueTask(DiscoverEntitySource.DeckLook, DiscoverEntityAction.Select),
                        new CustomTask(OverplannerPick),
                        new CustomTask(OverplannerPlace))
                };
            });

            // ================================================================ VAC_702 Marin the Manager 经理马林

            // [VAC_702] Marin the Manager 鈥?7-mana 6/6 Neutral Legendary Pirate:
            // Battlecry: Choose a fantastic treasure. Shuffle the other 3 into your deck.
            // A four-option choice over the printed treasure cards: the chosen treasure enters hand and the other
            // three are shuffled into the controller's deck through the shared shuffle-into-deck path.
            Add(106682, "VAC_702", card =>
            {
                Require(card, "VAC_702", CardType.MINION, 7, 6, 6, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.BATTLECRY] == 1, "VAC_702", "Pirate Battlecry");
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/VAC_702/v1",
                        new DiscoverThenContinueTask(MarinTreasures[0], MarinTreasures[1], MarinTreasures[2], MarinTreasures[3]),
                        new CustomTask(MarinChosen))
                };
            });
            // [VAC_702t] Zarog's Crown 扎罗格的王冠 鈥?3-mana Neutral Treasure spell:
            // Discover a Legendary minion. Summon two copies of it.
            Add(114400, "VAC_702t", card =>
            {
                RequireToken(card, "VAC_702t", CardType.SPELL, 3, 0, 0, CardClass.NEUTRAL, Rarity.INVALID);
                Require(card[GameTag.DISCOVER] == 1, "VAC_702t", "Discover treasure");
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/VAC_702t/v1",
                        new DiscoverThenContinueTask(ZarogsCrownOffers),
                        new CustomTask(ZarogsCrownSummon))
                };
            });
            // [VAC_702t2] Tolin's Goblet 托林的酒杯 鈥?3-mana Neutral Treasure spell:
            // Draw a card. Fill your hand with copies of it.
            Add(114402, "VAC_702t2", card =>
            {
                RequireToken(card, "VAC_702t2", CardType.SPELL, 3, 0, 0, CardClass.NEUTRAL, Rarity.INVALID);
                card.Power = new Power { PowerTask = new CustomTask(TolinsGoblet) };
            });
            // [VAC_702t3] Wondrous Wand 奇迹之杖 鈥?3-mana Neutral Treasure spell:
            // Draw 3 cards. Set their Cost to (1).
            Add(114403, "VAC_702t3", card =>
            {
                RequireToken(card, "VAC_702t3", CardType.SPELL, 3, 0, 0, CardClass.NEUTRAL, Rarity.INVALID);
                card.Power = new Power { PowerTask = new CustomTask(WondrousWand) };
            });
            // [VAC_702t4] Golden Kobold 黄金狗头人 鈥?3-mana 6/6 Neutral Legendary Treasure minion with Taunt:
            // Battlecry: Replace your hand with Legendary minions. They cost (1) less.
            Add(114404, "VAC_702t4", card =>
            {
                RequireToken(card, "VAC_702t4", CardType.MINION, 3, 6, 6, CardClass.NEUTRAL, Rarity.INVALID);
                Require(card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1, "VAC_702t4", "Taunt Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(GoldenKobold) };
            });

            // VAC_959 Griftah, Trusted Vendor and its seven real / seven phony amulets (partial file).
            ApplyGriftah(Add);

            // VAC_523 Mixologist and its composed 1-Cost potion template (partial file).
            ApplyMixologist(Add);
        }

        // ================================================================ VAC_431 Under the Sea

        // VAC_431: draw one random spell in the deck whose card is not VAC_431, then summon one random minion from
        // the match's Summon pool whose printed Cost equals that spell's Cost. An empty eligible pool does nothing.
        private static void UnderTheSea(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            Card self = Cards.FromId("VAC_431");
            var spells = controller.DeckZone.OfType<Spell>()
                .Where(s => !s.ToBeDestroyed && s.Card != null && !s.Card.IsSameCardAs(self)).ToArray();
            if (spells.Length == 0) return;
            Spell pick = spells.Length == 1 ? spells[0] : spells[game.Random.Next(spells.Length)];
            if (spells.Length > 1) game.OnRandomHappened(true);
            int cost = Math.Max(0, pick.Cost);
            var drawn = Generic.Draw(controller, pick);
            if (drawn != null && drawn.Zone == controller.HandZone) cost = Math.Max(0, drawn.Cost);
            if (game.State != State.RUNNING || controller.BoardZone.IsFull) return;
            var pool = Cards.RandomPool(game, PoolDestination.Summon, source, controller);
            Card[] minions = pool.WithoutSource(pool.MinionsOfCost(cost), source)
                .Where(c => c != null && c.Type == CardType.MINION)
                .GroupBy(c => c.Id, StringComparer.Ordinal).Select(group => group.First())
                .OrderBy(c => c.AssetId).ToArray();
            if (minions.Length == 0) return;
            Card minionCard = PickRandom(game, minions);
            var minion = (Minion)Entity.FromCard(controller, minionCard,
                new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id, [GameTag.CREATOR] = source.Id });
            Generic.SummonBlock(game, minion, -1, source);
        }

        // ================================================================ VAC_907 Sleep Under the Stars

        // One saved-play choice option: Draw 2 / Gain 5 Armor / Refresh 3 Mana Crystals. Runs three times.
        private static TaskState ResolveSleepUnderTheStars(EffectContext ctx)
        {
            switch (ctx.LastChosenCardId)
            {
                case "VAC_907t1":
                    return ctx.Draw(2);
                case "VAC_907t2":
                    return ctx.RunLegacy(new ArmorTask(5));
                case "VAC_907t3":
                    return ctx.RefreshMana(3);
                default:
                    throw new InvalidOperationException("Unexpected VAC_907 option: " + ctx.LastChosenCardId);
            }
        }

        // ================================================================ WORK_025 Number Cruncher

        // One saved-play choice option: +2 Attack / +2 Health on the Number Cruncher. Runs three times.
        private static TaskState ResolveNumberCruncher(EffectContext ctx)
        {
            switch (ctx.LastChosenCardId)
            {
                case "WORK_025a":
                    ctx.GiveBuff(ctx.SourceId, "WORK_025ae");
                    return TaskState.COMPLETE;
                case "WORK_025b":
                    ctx.GiveBuff(ctx.SourceId, "WORK_025be");
                    return TaskState.COMPLETE;
                default:
                    throw new InvalidOperationException("Unexpected WORK_025 option: " + ctx.LastChosenCardId);
            }
        }

        // ================================================================ WORK_070 Soul Searching

        // The Discover has already copied the chosen deck card into hand (stack.Playables.Last()). Spend the 5
        // Corpses and add a second copy when the hand can hold it; without 5 Corpses nothing is spent or copied.
        private static void SoulSearchingCopy(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null || chosen.Zone != controller.HandZone || chosen.Card == null) return;
            if (controller.HandZone.IsFull) return;
            if (!CorpseRules.TrySpend(controller, 5, source)) return;
            Generic.Copy(controller, source, chosen, Zone.HAND);
        }

        // ================================================================ WORK_001 Trust Fall

        // Offers: up to three distinct implemented collectible Wild-legal minions whose printed Cost is 5 or less.
        // The whole class pool is allowed (Discover from any class, as with the other Wild Discover batches).
        private static Card[] TrustFallOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            Card[] pool = Cards.All.Where(c => c != null && c.Collectible && c.Implemented && c.Cost >= 0 && c.Cost <= 5 &&
                    c.Type == CardType.MINION && WildCatalog.IsConstructed(c.Id))
                .GroupBy(c => c.Id, StringComparer.Ordinal).Select(group => group.First())
                .OrderBy(c => c.AssetId).ToArray();
            if (pool.Length == 0) return Array.Empty<Card>();
            return DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
        }

        // Keep the first chosen offer's entity id on the resolving spell until the second Discover resolves.
        private static void TrustFallRemember(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var first = stack?.Playables?.LastOrDefault();
            if (first == null || !(source is IPlayable spell)) return;
            spell[GameTag.TAG_SCRIPT_DATA_ENT_1] = first.Id;
        }

        // Deliver both chosen offers to hand and attach the printed cross-stat actors: WORK_001e on the first
        // minion (+second's Attack and Health) and WORK_001e2 on the second (+first's Attack and Health).
        private static void TrustFallFinish(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable spell)) return;
            int firstId = spell[GameTag.TAG_SCRIPT_DATA_ENT_1];
            spell[GameTag.TAG_SCRIPT_DATA_ENT_1] = 0;
            if (firstId == 0 || !game.IdEntityDic.TryGetValue(firstId, out var firstEntity) || !(firstEntity is Minion first)) return;
            if (!(stack?.Playables?.LastOrDefault() is Minion second)) return;
            if (!DeliverOfferToHand(controller, first) || !DeliverOfferToHand(controller, second)) return;
            int firstAttack = first[GameTag.ATK], firstHealth = first[GameTag.HEALTH];
            int secondAttack = second[GameTag.ATK], secondHealth = second[GameTag.HEALTH];
            Generic.AddEnchantmentBlock(game, Cards.FromId("WORK_001e"), spell, first, secondAttack, secondHealth);
            Generic.AddEnchantmentBlock(game, Cards.FromId("WORK_001e2"), spell, second, firstAttack, firstHealth);
        }

        // Chosen Discover offers sit in setaside until delivered; move the physical offer into hand.
        private static bool DeliverOfferToHand(Controller controller, IPlayable card)
        {
            if (card.Zone == controller.HandZone) return true;
            if (card.Zone != controller.SetasideZone || controller.HandZone.IsFull) return false;
            controller.SetasideZone.Remove(card);
            if (!Generic.AddHandPhase(controller, card)) return false;
            return card.Zone == controller.HandZone;
        }

        // ================================================================ VAC_957 Chillin' Vol'jin

        // Remember the first selected board minion on the resolving Vol'jin.
        private static void VoljinRememberFirst(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable me)) return;
            me[GameTag.TAG_SCRIPT_DATA_ENT_1] = game.Resolution.CurrentEffect?.LastSelectionEntityId ?? 0;
        }

        // Swap the two selected minions' current Attack and Health through the printed VAC_957e SET actor.
        private static void VoljinSwap(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable me)) return;
            int firstId = me[GameTag.TAG_SCRIPT_DATA_ENT_1];
            me[GameTag.TAG_SCRIPT_DATA_ENT_1] = 0;
            int secondId = game.Resolution.CurrentEffect?.LastSelectionEntityId ?? 0;
            if (firstId == 0 || secondId == 0 || firstId == secondId) return;
            if (!game.IdEntityDic.TryGetValue(firstId, out var firstEntity) || !(firstEntity is Minion first)) return;
            if (!game.IdEntityDic.TryGetValue(secondId, out var secondEntity) || !(secondEntity is Minion second)) return;
            if (first.IsDead || second.IsDead || first.Zone != first.Controller.BoardZone || second.Zone != second.Controller.BoardZone) return;
            int firstAttack = first.AttackDamage, firstHealth = first.Health;
            int secondAttack = second.AttackDamage, secondHealth = second.Health;
            var actor = Cards.FromId("VAC_957e");
            Generic.AddEnchantmentBlock(game, actor, me, first, secondAttack, secondHealth);
            Generic.AddEnchantmentBlock(game, actor, me, second, firstAttack, firstHealth);
        }

        // ================================================================ VAC_444 Overplanner

        // Move the picked physical deck card aside and record it in the next free script slot (first, second, third).
        private static void OverplannerPick(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING || !(source is IPlayable me)) return;
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null || chosen.Zone != controller.DeckZone || chosen.Card == null) return;
            if (me[GameTag.TAG_SCRIPT_DATA_NUM_1] == 0) me[GameTag.TAG_SCRIPT_DATA_NUM_1] = chosen.Id;
            else if (me[GameTag.TAG_SCRIPT_DATA_NUM_2] == 0) me[GameTag.TAG_SCRIPT_DATA_NUM_2] = chosen.Id;
            else if (me[GameTag.TAG_SCRIPT_DATA_NUM_3] == 0) me[GameTag.TAG_SCRIPT_DATA_NUM_3] = chosen.Id;
            else return;
            controller.DeckZone.Remove(chosen);
            controller.SetasideZone.Add(chosen);
        }

        // Put the three picked cards back on top: third first, then second, then first, so the first pick ends on top.
        private static void OverplannerPlace(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable me)) return;
            int first = me[GameTag.TAG_SCRIPT_DATA_NUM_1];
            int second = me[GameTag.TAG_SCRIPT_DATA_NUM_2];
            int third = me[GameTag.TAG_SCRIPT_DATA_NUM_3];
            me[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
            me[GameTag.TAG_SCRIPT_DATA_NUM_2] = 0;
            me[GameTag.TAG_SCRIPT_DATA_NUM_3] = 0;
            foreach (int id in new[] { third, second, first })
            {
                if (id == 0 || !game.IdEntityDic.TryGetValue(id, out var entity) || !(entity is IPlayable card)) continue;
                if (card.Zone != controller.SetasideZone) continue;
                controller.DeckZone.PutOnTop(card);
            }
        }

        // ================================================================ VAC_702 Marin the Manager

        // The chosen four-option treasure enters hand and the other three are shuffled into the deck.
        private static void MarinChosen(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null || chosen.Card == null) return;
            string chosenId = chosen.Card.Id;
            if (Array.IndexOf(MarinTreasures, chosenId) < 0) return;
            if (!DeliverOfferToHand(controller, chosen)) return;
            foreach (string id in MarinTreasures)
            {
                if (id == chosenId) continue;
                var shuffled = Entity.FromCard(controller, Cards.FromId(id),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id, [GameTag.CREATOR] = source.Id });
                Generic.ShuffleIntoDeck(controller, (IPlayable)source, shuffled);
            }
        }

        // Zarog's Crown offers: up to three distinct implemented collectible Wild-legal Legendary minions.
        private static Card[] ZarogsCrownOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            Card[] pool = Cards.All.Where(c => c != null && c.Collectible && c.Implemented && c.Rarity == Rarity.LEGENDARY &&
                    c.Type == CardType.MINION && WildCatalog.IsConstructed(c.Id))
                .GroupBy(c => c.Id, StringComparer.Ordinal).Select(group => group.First())
                .OrderBy(c => c.AssetId).ToArray();
            if (pool.Length == 0) return Array.Empty<Card>();
            return DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
        }

        // Summon two fresh copies of the chosen Legendary minion (up to available board space).
        private static void ZarogsCrownSummon(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null || chosen.Card == null) return;
            for (int i = 0; i < 2 && !controller.BoardZone.IsFull; i++)
            {
                var copy = (Minion)Entity.FromCard(controller, chosen.Card,
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id, [GameTag.CREATOR] = source.Id });
                Generic.SummonBlock(game, copy, -1, source);
            }
        }

        // Tolin's Goblet: draw one card, then fill the rest of the hand with fresh copies of the drawn card.
        private static void TolinsGoblet(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            var drawn = Generic.Draw(controller);
            if (drawn == null || drawn.Zone != controller.HandZone) return;
            for (int guard = 0; guard < 20 && !controller.HandZone.IsFull && game.State == State.RUNNING; guard++)
            {
                var copy = Generic.Copy(controller, source, drawn, Zone.HAND);
                if (copy == null || copy.Zone != controller.HandZone) break;
            }
        }

        // Wondrous Wand: draw up to three cards; each card that reaches hand has its Cost permanently set to (1).
        private static void WondrousWand(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            for (int i = 0; i < 3; i++)
            {
                var drawn = Generic.Draw(controller);
                if (drawn == null || drawn.Zone != controller.HandZone) break;
                if (drawn is Playable playable) CostRules.AddModifier(playable, EffectOperator.SET, 1);
            }
        }

        // Golden Kobold: replace the hand with random Legendary minions from the implemented collectible pool; each
        // generated minion costs (1) less. The replaced cards leave the hand for the graveyard.
        private static void GoldenKobold(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            Card[] pool = Cards.All.Where(c => c != null && c.Collectible && c.Implemented && c.Rarity == Rarity.LEGENDARY &&
                    c.Type == CardType.MINION && WildCatalog.IsConstructed(c.Id))
                .GroupBy(c => c.Id, StringComparer.Ordinal).Select(group => group.First())
                .OrderBy(c => c.AssetId).ToArray();
            if (pool.Length == 0) return;
            foreach (var old in controller.HandZone.ToArray())
            {
                controller.HandZone.Remove(old);
                controller.GraveyardZone.Add(old);
            }
            while (!controller.HandZone.IsFull && game.State == State.RUNNING)
            {
                Card picked = PickRandom(game, pool);
                var minion = Entity.FromCard(controller, picked,
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id, [GameTag.CREATOR] = source.Id });
                if (minion is Playable playable) CostRules.AddModifier(playable, EffectOperator.SUB, 1);
                if (!Generic.AddHandPhase(controller, minion)) break;
            }
        }

        // ================================================================ shared helpers

        private static Card PickRandom(Game game, Card[] candidates)
        {
            if (candidates.Length == 1) return candidates[0];
            game.OnRandomHappened(true);
            return candidates[game.Random.Next(candidates.Length)];
        }

        private static void RequireSpell(Card card, string id, int cost, CardClass cardClass, Rarity rarity, int school)
        {
            Require(card, id, CardType.SPELL, cost, 0, 0, cardClass, rarity);
            if (card[GameTag.SPELL_SCHOOL] != school)
                throw new InvalidOperationException("Unexpected printed spell school: " + id);
        }

        private static void RequireToken(Card card, string id, CardType type, int cost, int atk, int health, CardClass cardClass, Rarity rarity = Rarity.INVALID)
        {
            if (card == null || card.Id != id || card.Type != type || card.Cost != cost || card.Class != cardClass ||
                card.Rarity != rarity || (int)card.Set != SetId || card.Collectible ||
                (type == CardType.MINION && (card.ATK != atk || card.Health != health)))
                throw new InvalidOperationException("Unexpected printed token: " + id);
        }

        private static void Require(Card card, string id, CardType type, int cost, int atk, int health,
            CardClass cardClass, Rarity rarity)
        {
            if (card == null || card.Id != id || card.Type != type || card.Cost != cost ||
                card.Class != cardClass || card.Rarity != rarity || (int)card.Set != SetId ||
                (type == CardType.MINION && (card.ATK != atk || card.Health != health)))
                throw new InvalidOperationException("Unexpected printed card: " + id);
        }

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        private static void RequireEnchant(Card card, string id, CardClass cardClass, string name)
        {
            if (card == null || card.Id != id || card.Type != CardType.ENCHANTMENT || card.Class != cardClass || card.Name != name ||
                card.Rarity != Rarity.INVALID || (int)card.Set != SetId || card.Collectible)
                throw new InvalidOperationException("Unexpected printed enchantment: " + id);
        }
    }
}
