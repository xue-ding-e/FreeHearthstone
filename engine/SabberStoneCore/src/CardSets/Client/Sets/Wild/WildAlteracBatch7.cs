using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Fractured in Alterac Valley + Onyxia's Lair batch, seventh slice: Wing Commander Ichman's chained Beast
    /// recruitment with the printed one-turn AV_336e repeat trigger, Contraband Stash's replay of up to five
    /// other-class cards played this game, Raid Negotiator's Choose One Discover with the printed ONY_019e
    /// "next Choose One is combined" controller enchantment, and SI:7 Smuggler's history-scaled random minion.
    /// Proofs live in AlteracBatchProof.More6.cs.
    /// </summary>
    internal static class WildAlteracBatch7
    {
        private const int Alterac = 1626;

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + " for " + id);
        }

        internal static OfflinePoolFilter ChooseOneCard() => OfflinePoolFilter.Discover(keyword: GameTag.CHOOSE_ONE);

        [OfflinePool("ONY_019", 71242)]
        internal static PoolRequirement[] RaidNegotiatorPools() =>
            new[] { new PoolRequirement("choose-one-card", ChooseOneCard(), new[] { "DRUID" }) };

        internal static OfflinePoolFilter AnyMinion() => OfflinePoolFilter.Random(type: CardType.MINION);

        // SI:7 Smuggler: "Summon a random @-Cost minion." @ starts at 1 and grows by one for every other SI:7
        // card played this game. The cost binding samples from all collectible minions whose current printed Cost
        // equals the stack number (capped at 10).
        [OfflinePool("ONY_030", 71294)]
        internal static PoolRequirement[] SmugglerPools() =>
            new[]
            {
                new PoolRequirement("smuggler-cost-minion", AnyMinion(), new[] { "ROGUE" },
                    PoolCostBinding.StackNumber, ordinaryCost: 1, destination: PoolDestination.Summon)
            };

        private static bool IsSi7Card(Card card) => card?.Name != null && card.Name.Contains("SI:7");

        // Ichman's Battlecry and AV_336e's repeat trigger: summon a random Beast from the controller's deck to
        // the right, give it Rush (ApplyEffectTask) and attach AV_336e (printed TAG_ONE_TURN_EFFECT => expires at
        // MainCleanup). Each Beast's one-shot AFTER_ATTACK trigger repeats when it kills a minion this turn.
        private static void RecruitBeast(Game g, Controller c, IPlayable source, TaskStack stack)
        {
            if (c.BoardZone.IsFull) return;
            var beasts = c.DeckZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.BEAST)).ToArray();
            if (beasts.Length == 0) return;
            var beast = beasts.Length == 1 ? beasts[0] : beasts[g.Random.Next(beasts.Length)];
            if (beasts.Length > 1) g.OnRandomHappened(true);
            if (!Generic.RemoveFromZone(c, beast)) return;
            Generic.SummonBlock(g, beast, c.BoardZone.SlotCount, source);
            if (beast.Zone != c.BoardZone) return;
            new ApplyEffectTask(EntityType.SOURCE, Effects.Rush).Process(g, c, beast, null, stack);
            Generic.AddEnchantmentBlock(g, Cards.FromId("AV_336e"), beast, beast);
        }

        private static bool IsOtherClassCard(Card card) =>
            card != null && card.Class != CardClass.NEUTRAL && card.Class != CardClass.INVALID
                && !CardClassRules.IsAllowedInDeck(card, CardClass.ROGUE);

        // Contraband Stash: collect every recorded play by the controller that was a class card of another class
        // (Neutral, Rogue and Rogue/X multi-class cards are excluded), shuffle, then replay up to five through
        // AutoPlayRules.Play with random targets preferring enemies (the Slice and Dice replay pipeline).
        private static void ReplayOtherClassCards(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var cards = g.HistoryFacts.Query.Plays()
                .Where(f => f.ControllerId == c.Id && f.DefinitionKnown
                    && IsOtherClassCard(f.Definition.ReadDefinition()))
                .Select(f => f.Definition).ToArray();
            if (cards.Length == 0) return;
            for (int i = cards.Length - 1; i > 0; i--)
            {
                int j = g.Random.Next(i + 1);
                (cards[i], cards[j]) = (cards[j], cards[i]);
            }
            int count = Math.Min(5, cards.Length);
            for (int i = 0; i < count && g.State != State.COMPLETE; i++)
            {
                var replay = Entity.FromCard(c, cards[i].Materialize(),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }, c.SetasideZone);
                AutoPlayRules.Play(replay, s, preferEnemies: true);
            }
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure = null) =>
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });

            // ============================================================ ALTERAC VALLEY

            // [AV_336] Wing Commander Ichman — 9-mana 5/4 Hunter Legendary: Battlecry: Summon a Beast from your deck
            // and give it Rush. If it kills a minion this turn, repeat. The recruit helper is shared by the Battlecry
            // and the printed AV_336e Frightful Pack enchantment (TAG_ONE_TURN_EFFECT; AFTER_ATTACK self trigger
            // when the attack's target died, one-shot per Beast; repeats with the next random Beast from the deck).
            Add(70106, "AV_336", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.HUNTER && card.Cost == 9
                    && card.ATK == 5 && card.Health == 4 && card[GameTag.ELITE] == 1 && (int)card.Set == Alterac,
                    "AV_336", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) => RecruitBeast(g, c, (IPlayable)s, stack))
                };
            });
            Add(70112, "AV_336e", card =>
            {
                Require(card.Type == CardType.ENCHANTMENT && !card.Collectible
                    && card[GameTag.TAG_ONE_TURN_EFFECT] == 1, "AV_336e", "enchantment data");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        // Enchantment owners listen on their bearer via ENCHANTMENT_TARGET; the task's target is
                        // the attacking minion (the event source).
                        TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                        RemoveAfterTriggered = true,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (g.CurrentEventData?.EventTarget is not Minion victim
                                || !(victim.IsDead || victim.ToBeDestroyed)) return;
                            Minion beast = t as Minion ?? (s as Enchantment)?.Target as Minion;
                            if (beast != null) RecruitBeast(g, c, beast, stack);
                        })
                    }
                };
            });

            // [AV_405] Contraband Stash — 5-mana Rogue Rare spell: Replay 5 cards from other classes you've played
            // this game. Uses recorded CardPlayedFacts and the shared AutoPlayRules replay pipeline; up to five
            // random other-class plays (fewer when fewer were played), with random targets preferring enemies.
            Add(70636, "AV_405", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.ROGUE && card.Cost == 5
                    && (int)card.Set == Alterac, "AV_405", "card data");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(ReplayOtherClassCards) };
            });

            // ============================================================ ONYXIA'S LAIR

            // [ONY_019] Raid Negotiator — 4-mana 3/4 Druid Rare: Battlecry: Discover a Choose One card. It has both
            // effects combined. Offers come from the declared Choose One pool (printed CHOOSE_ONE keyword). After
            // the chosen card enters hand, ONY_019e Decisive is attached to the controller, sets ChooseBoth so the
            // next Choose One card executes both branches, and clears that flag when that card is played.
            Add(71242, "ONY_019", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.DRUID && card.Cost == 4
                    && card.ATK == 3 && card.Health == 4 && (int)card.Set == Alterac, "ONY_019", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        ctx.Discover(ChooseOneCard(), ChoiceAction.HAND,
                            afterChoose: new CustomTask((gg, cc, ss, tt, st) =>
                            {
                                cc.ChooseBoth = true;
                                IPlayable actor = ss as IPlayable ?? cc.Hero;
                                Generic.AddEnchantmentBlock(gg, Cards.FromId("ONY_019e"), actor, cc);
                            }),
                            recipeDbfId: 71242);
                    })
                };
            });
            Add(71336, "ONY_019e", card =>
            {
                Require(card.Type == CardType.ENCHANTMENT && !card.Collectible, "ONY_019e", "enchantment data");
                card.Power = new Power
                {
                    // AFTER_PLAY_CARD fires once the combined Choose One branches have resolved; clearing the flag
                    // earlier would make ActivateTask treat the card as an unchosen Choose One card.
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.ChooseOne),
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            c.ChooseBoth = false;
                            if (s is Enchantment e && e.Controller != null)
                                RemoveEnchantmentTask.Task.Process(g, e.Controller, e, null, new TaskStack());
                        })
                    }
                };
            });

            // [ONY_030] SI:7 Smuggler — 3-mana 1/3 Rogue Common: Battlecry: Summon a random @-Cost minion. (Upgraded
            // for each other SI:7 card you have played this game.) Counts recorded plays whose card name contains
            // "SI:7" excluding Smuggler itself; @ = 1 + count (max 10) and drives the StackNumber cost-bound pool.
            Add(71294, "ONY_030", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.ROGUE && card.Cost == 3
                    && card.ATK == 1 && card.Health == 3 && (int)card.Set == Alterac, "ONY_030", "card data");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int otherSi7 = g.HistoryFacts.Query.Plays().Count(f => f.ControllerId == c.Id
                            && f.DefinitionKnown && f.DbfId != 71294 && IsSi7Card(f.Definition.ReadDefinition()));
                        int cost = Math.Min(10, 1 + otherSi7);
                        var binding = new TaskStack { Number = cost };
                        var chosen = new EffectContext(g, c.Id, s.Id, stack: binding)
                            .PickRandomCard(AnyMinion(), PoolCostBinding.StackNumber, recipeDbfId: 71294);
                        if (chosen == null) return;
                        new EffectContext(g, c.Id, s.Id, stack: stack).Summon(chosen.Id);
                    })
                };
            });
        }
    }
}
