using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Support batch for cards that show up in the Warrior sample decks and other feedback decks:
    /// 无界空宇 (GDB_142, The Ceaseless Expanse), 自助大餐 (VAC_528, All You Can Eat) and
    /// 无语的证人 (MAW_032, Tight-Lipped Witness). Registered by <see cref="WildModules"/> as Wild effect modules.
    /// </summary>
    internal static class WildWarriorSupport
    {
        // Retail's runtime GameTag SECRET_LOCKED (2676) is documented as "Used for Tight-Lipped Witness and similar cards".
        // The engine answers the same lock at trigger validation/dispatch, so the tag itself never has to be serialized.
        internal const string TightLippedWitnessId = "MAW_032";

        // Engine-private controller counters for GDB_142. Controller tags above 1000 are never published to PowerHistory;
        // Controller._data is cloned and snapshotted, so the counters survive SaveSnapshot/LoadSnapshot and rewind.
        // HsSim.Canonical.RecordedState excludes them from published replay fingerprints: they are bookkeeping whose only
        // observable effect (the card's cost) is already read through the COST tag and Canonical.State.
        internal const GameTag CardsDrawnThisGame = (GameTag)34810;
        internal const GameTag CardsPlayedThisGame = (GameTag)34811;
        internal const GameTag CardsDestroyedThisGame = (GameTag)34812;

        // The concrete minion types a drawn minion can be assigned, in the engine's Menagerie convention: a multi-type
        // minion (including an all-type minion) may fill any one of its types, and a typeless minion fits no slot.
        private static readonly Race[] MinionTypes =
        {
            Race.BEAST, Race.DEMON, Race.DRAGON, Race.ELEMENTAL, Race.MECHANICAL, Race.MURLOC,
            Race.PIRATE, Race.TOTEM, Race.QUILBOAR, Race.NAGA, Race.UNDEAD, Race.DRAENEI
        };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // [GDB_142] 无界空宇 (The Ceaseless Expanse) — 10/10 Neutral Legendary, cost 100.
            // Costs (1) less for each time a card was drawn, played, or destroyed; Battlecry: Destroy all other minions.
            register(111914, "GDB_142", card =>
            {
                if (card.Type != CardType.MINION || card.Cost != 100 || card.ATK != 10 || card.Health != 10 ||
                    card.Class != CardClass.NEUTRAL || card.Races.Count != 0)
                    throw new InvalidOperationException("Unexpected printed body: GDB_142");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power
                {
                    // Re-evaluated whenever the cost is read; the engine clamps at zero (CostManager.GetCost).
                    Aura = new AdaptiveCostEffect(p => CeaselessExpanseDiscount(p.Game)),
                    PowerTask = new DestroyTask(EntityType.ALLMINIONS_NOSOURCE)
                };
            });

            // [VAC_528] 自助大餐 (All You Can Eat) — 3-mana Warrior spell.
            // Draw three minions of different minion types.
            register(106382, "VAC_528", card =>
            {
                if (card.Type != CardType.SPELL || card.Cost != 3 || card.Class != CardClass.WARRIOR)
                    throw new InvalidOperationException("Unexpected printed card: VAC_528");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask(DrawDifferentMinionTypes)
                };
            });

            // [MAW_032] 无语的证人 (Tight-Lipped Witness) — 3-mana 2/5 Neutral Epic Undead minion.
            // Your Secrets can't be revealed. The lock is answered by <see cref="SecretsLocked"/> from Trigger.
            register(79779, "MAW_032", card =>
            {
                if (card.Type != CardType.MINION || card.Cost != 3 || card.ATK != 2 || card.Health != 5 ||
                    card.Class != CardClass.NEUTRAL || !card.IsRace(Race.UNDEAD))
                    throw new InvalidOperationException("Unexpected printed body: MAW_032");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
            });
        }

        // ---------------------------------------------------------------- GDB_142 counters

        internal static void OnCardDrawn(Controller controller)
        {
            if (controller == null || controller.Game.LegacyJournalCounters) return;
            controller[CardsDrawnThisGame] = controller[CardsDrawnThisGame] + 1;
            RefreshExpanseCosts(controller.Game);
        }

        internal static void OnCardPlayed(Controller controller)
        {
            if (controller == null || controller.Game.LegacyJournalCounters) return;
            controller[CardsPlayedThisGame] = controller[CardsPlayedThisGame] + 1;
            RefreshExpanseCosts(controller.Game);
        }

        /// <summary>A committed play the rules treat as never played (a Counterspelled spell).</summary>
        internal static void OnCardPlayVoided(Controller controller)
        {
            if (controller == null || controller.Game.LegacyJournalCounters) return;
            int played = controller[CardsPlayedThisGame];
            if (played > 0) controller[CardsPlayedThisGame] = played - 1;
            RefreshExpanseCosts(controller.Game);
        }

        internal static void OnCardDestroyed(IPlayable card)
        {
            Controller controller = card?.Controller;
            if (controller == null || controller.Game.LegacyJournalCounters) return;
            controller[CardsDestroyedThisGame] = controller[CardsDestroyedThisGame] + 1;
            RefreshExpanseCosts(controller.Game);
        }

        /// <summary>
        /// Invalidates the cached adaptive cost of every 无界空宇 in either hand. A read then re-evaluates the event
        /// counters immediately, without waiting for the next AuraUpdate (which still publishes the COST tag change).
        /// </summary>
        private static void RefreshExpanseCosts(Game game)
        {
            if (game == null) return;
            Invalidate(game.Player1);
            Invalidate(game.Player2);

            static void Invalidate(Controller owner)
            {
                if (owner?.HandZone == null) return;
                var hand = owner.HandZone;
                for (int i = 0; i < hand.Count; i++)
                {
                    IPlayable card = hand[i];
                    if (card.Card.Id == "GDB_142" && card is Playable playable)
                        playable._costManager?.UpdateAdaptiveEffect();
                }
            }
        }

        /// <summary>Total cards drawn, played or destroyed this game by both players (100 minus this is GDB_142's cost).</summary>
        internal static int CeaselessExpanseEvents(Game game)
        {
            if (game == null) return 0;
            return Count(game.Player1) + Count(game.Player2);

            static int Count(Controller c) =>
                c[CardsDrawnThisGame] + c[CardsPlayedThisGame] + c[CardsDestroyedThisGame];
        }

        internal static int CeaselessExpanseDiscount(Game game) => CeaselessExpanseEvents(game);

        // ---------------------------------------------------------------- VAC_528

        private static void DrawDifferentMinionTypes(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            // Pre-select distinct minion entities from the actual deck (never from generated offers), preferring the
            // largest set of minions whose types can be assigned pairwise differently. No eligible minion means no draw
            // (and therefore no fatigue); fewer than three available types draw only what exists.
            IPlayable[] deck = controller.DeckZone
                .Where(p => p.Card.Type == CardType.MINION && p.Card.Races.Count != 0)
                .ToArray();
            if (deck.Length == 0) return;

            List<IPlayable[]> candidates = null;
            int size = Math.Min(3, deck.Length);
            for (; size >= 1; size--)
            {
                candidates = new List<IPlayable[]>();
                for (int a = 0; a < deck.Length; a++)
                {
                    if (size == 1) { if (Assignable(new[] { deck[a] }, 0, 0)) candidates.Add(new[] { deck[a] }); continue; }
                    for (int b = a + 1; b < deck.Length; b++)
                    {
                        if (size == 2) { if (DistinctTypes(deck[a], deck[b], null)) candidates.Add(new[] { deck[a], deck[b] }); continue; }
                        for (int c = b + 1; c < deck.Length; c++)
                            if (DistinctTypes(deck[a], deck[b], deck[c])) candidates.Add(new[] { deck[a], deck[b], deck[c] });
                    }
                }
                if (candidates.Count != 0) break;
            }
            if (candidates == null || candidates.Count == 0) return;

            IPlayable[] chosen = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
            // Draw the chosen minions in random order; the subset is distinct entities, so a card can never be drawn twice.
            bool random = candidates.Count > 1 || chosen.Length > 1;
            for (int i = chosen.Length - 1; i > 0; i--)
            {
                int j = game.Random.Next(i + 1);
                (chosen[i], chosen[j]) = (chosen[j], chosen[i]);
            }
            if (random) game.OnRandomHappened(true);
            if (game.History) game.PowerHistory.SelectTargets(chosen);
            foreach (IPlayable pick in chosen)
                if (pick.Zone == controller.DeckZone)
                    Generic.Draw(controller, pick);
        }

        private static bool DistinctTypes(IPlayable first, IPlayable second, IPlayable third)
        {
            IPlayable[] picks = third == null ? new[] { first, second } : new[] { first, second, third };
            return Assignable(picks, 0, 0);
        }

        private static bool Assignable(IPlayable[] picks, int index, int used)
        {
            if (index == picks.Length) return true;
            for (int i = 0; i < MinionTypes.Length; i++)
                if ((used & (1 << i)) == 0 && picks[index].Card.IsRace(MinionTypes[i]) &&
                    Assignable(picks, index + 1, used | (1 << i)))
                    return true;
            return false;
        }

        // ---------------------------------------------------------------- MAW_032

        /// <summary>
        /// True while <paramref name="owner"/> controls an unsilenced, living 无语的证人 (MAW_032): that player's Secrets
        /// can't be revealed (triggered). Destroying or stealing a Secret is not revealing it, so those effects still work.
        /// </summary>
        internal static bool SecretsLocked(Controller owner)
        {
            if (owner == null) return false;
            return owner.BoardZone.AnyInteractable(m =>
                m.Card.Id == TightLippedWitnessId && !m.IsSilenced && !m.IsDead);
        }
    }
}
