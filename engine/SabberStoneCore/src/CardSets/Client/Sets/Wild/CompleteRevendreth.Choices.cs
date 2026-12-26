using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client
{
    internal static partial class CompleteRevendreth
    {
        // Each pending question owns its original printed offers and answer, independent of
        // the discovered card moving, changing definition or leaving the game before the guess.
        private const GameTag First = (GameTag)40401, Second = (GameTag)40402, Third = (GameTag)40403,
            Answer = (GameTag)40404;
        private const int OpeningIds = 40410;

        private static void RegisterChoices(Action<int, string, Action<Card>> add)
        {
            void Suspicious(int dbf, string id) => add(dbf, id, card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/" + id + "/v1",
                    new DiscoverThenContinueTask(Offers, DiscoverRealRules.PrepareDiscover),
                    new CustomTask(RememberAnswer))
            });
            Suspicious(75866, "REV_000");
            Suspicious(75910, "REV_006");
            Suspicious(75922, "REV_002");
            add(75867, "REV_000e", card => card.Power = new Power
            {
                RetainEnchantmentActor = true,
                PowerTask = StateTaskList.Suspendable("wild/REV_000e/v1",
                    new DiscoverThenContinueTask(GuessOffers), new CustomTask(AwardGuess))
            });

            add(76984, "REV_238", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/REV_238/v1",
                    // ConditionTask stops on an empty zone. Neither hand may be revealed if exchange is impossible.
                    new ConditionTask(EntityType.HAND, Array.Empty<SelfCondition>()),
                    new ConditionTask(EntityType.OP_HAND, Array.Empty<SelfCondition>()),
                    new DiscoverThenContinueTask(DiscoverEntitySource.EnemyHand, markDiscover: true),
                    new CustomTask((g, c, s, t, stack) => stack.Number = Chosen(g, stack)?.Id ?? 0),
                    new DiscoverThenContinueTask(DiscoverEntitySource.Hand, markDiscover: true),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var ours = Chosen(g, stack);
                        if (ours?.Zone == c.HandZone && g.IdEntityDic.TryGetValue(stack.Number, out var theirs)
                            && theirs.Zone == c.Opponent.HandZone)
                            SwapRules.TransferHandCard(theirs, c, s, ours);
                    }))
            });
            add(78275, "REV_959", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/REV_959/v1",
                    new IncludeTask(EntityType.SOURCE),
                    new FilterStackTask(new SelfCondition(p => p.Controller.SecretZone.Any(x => x.Card.IsSecret))),
                    new ConditionTask(EntityType.STACK, Array.Empty<SelfCondition>()),
                    new DiscoverThenContinueTask(DiscoverEntitySource.EnemyHand),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var chosen = Chosen(g, stack);
                        if (chosen?.Zone != c.Opponent.HandZone) return;
                        var moved = c.Opponent.HandZone.Remove(chosen);
                        moved.Reset();
                        if (!Generic.ShuffleIntoDeck(c.Opponent, s, moved)) c.Opponent.GraveyardZone.Add(moved);
                    }))
            });

            add(79935, "REV_022", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/REV_022/v1",
                    new DiscoverThenContinueTask((g, c, s, k) => Clue(g, c, s, k, 0)),
                    new CustomTask((g, c, s, t, k) => k.Number1 = Solve(k)),
                    new DiscoverThenContinueTask((g, c, s, k) => Clue(g, c, s, k, 1)),
                    new CustomTask((g, c, s, t, k) => k.Number2 = Solve(k)),
                    new DiscoverThenContinueTask((g, c, s, k) => Clue(g, c, s, k, 2)),
                    new CustomTask(AwardClues))
            });
        }

        private static IPlayable Chosen(Game g, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen != null && g.IdEntityDic.TryGetValue(chosen[DiscoverRealRules.BoundEntity], out var real))
                return real;
            return chosen;
        }

        private static Card[] Offers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var type = Is(s, "REV_000") ? CardType.SPELL : Is(s, "REV_006") ? CardType.WEAPON : CardType.MINION;
            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c);
            var eligible = pool.All.Where(x => x.Type == type && !x.IsQuest && x.Implemented
                && CardClassRules.IsAllowedInDeck(x, c.HeroClass) && !x.IsSameCardAs(s.Card)
                && (type != CardType.MINION || x.Rarity == Rarity.LEGENDARY)).Distinct(CardIdentity.Comparer).ToArray();
            if (eligible.Length == 0) return Array.Empty<Card>();
            var offers = DiscoverTask.GetChoices(new[] { eligible }, 3, g.Random);
            stack.Number = offers[0].AssetId;
            stack.Number1 = offers.ElementAtOrDefault(1)?.AssetId ?? 0;
            stack.Number2 = offers.ElementAtOrDefault(2)?.AssetId ?? 0;
            return offers;
        }

        private static void RememberAnswer(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            var question = Enchantment.GetInstance(c.Opponent, (IPlayable)s, c.Opponent, Cards.FromId("REV_000e"));
            question.NativeTags[First] = stack.Number;
            question.NativeTags[Second] = stack.Number1;
            question.NativeTags[Third] = stack.Number2;
            question.NativeTags[Answer] = chosen.Card.AssetId;
            question.NativeTags[Original] = chosen.Id;
            Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
        }

        internal static bool OpenGuess(Controller c)
        {
            var question = c.AppliedEnchantments?.FirstOrDefault(e => Is(e, "REV_000e"));
            if (question == null) return false;
            question.Power.PowerTask.Process(c.Game, c, question, null, new TaskStack());
            return c.Game.Resolution.HasSuspendedEffect;
        }

        private static Card[] GuessOffers(Game g, Controller c, IEntity s, TaskStack stack)
            => new[] { s[First], s[Second], s[Third] }.Where(i => i > 0).Select(i => Cards.FromAssetId(i)).ToArray();

        private static void AwardGuess(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen != null && chosen.Card.IsSameCardAs(Cards.FromAssetId(s[Answer])))
            {
                MarkOpponentCopy(c.Opponent, chosen, s[Original]);
                Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
            }
            ((Enchantment)s).Remove();
        }

        internal static bool NeedsClues(Game g) =>
            (!g.LegacyPoolReplay && !g.UnversionedRandomPoolReplay && g.PoolFormat == Config.GenerationFormat.Wild)
            || new[] { g.Player1, g.Player2 }.Any(p => p.HandZone.Any(x => Is(x, "REV_022"))
                || p.DeckCards.Any(x => x.IsSameCardAs(Cards.FromId("REV_022"))));

        internal static void CaptureClues(Controller c, IPlayable[] cards)
        {
            for (int i = 0; i < cards.Length; i++) c.NativeTags[(GameTag)(OpeningIds + i)] = cards[i].Id;
        }

        internal static void RedactClues(Controller c, int count)
        {
            for (int i = 0; i < count; i++) c.NativeTags.Remove((GameTag)(OpeningIds + i));
        }

        // The answer is sampled from the requested zone. Every other valid name in that
        // zone is excluded from the decoys, including equivalent printings.
        private static Card[] Clue(Game g, Controller c, IEntity source, TaskStack stack, int stage)
        {
            if ((stage >= 1 && stack.Number1 <= 0) || (stage == 2 && stack.Number2 <= 0))
                return Array.Empty<Card>();
            var enemy = c.Opponent;
            var answers = stage == 0
                ? TurnQueueRules.MulliganHand(enemy).Select((card, i) => (card, id: enemy[(GameTag)(OpeningIds + i)])).ToArray()
                : (stage == 1 ? enemy.HandZone.AsEnumerable() : enemy.DeckZone.AsEnumerable())
                    .Select(x => (card: x.Card, id: x.Id)).ToArray();
            if (answers.Length == 0) return Array.Empty<Card>();
            var right = answers[g.Random.Next(answers.Length)];
            stack.Number3 = right.card.AssetId;
            stack.Number4 = right.id;
            var excluded = new HashSet<Card>(answers.Select(x => x.card), CardIdentity.Comparer);
            var decoys = enemy.DeckCards.Concat(enemy.HandZone.Concat(enemy.DeckZone).Select(x => x.Card))
                .Where(excluded.Add).ToList();
            if (decoys.Count < 2)
            {
                var pool = Cards.RandomPool(g, PoolDestination.Hand, source, c);
                var extras = pool.All.Where(x => CardClassRules.IsAllowedInDeck(x, enemy.HeroClass)
                    && x.Implemented && excluded.Add(x)).ToList();
                decoys.AddRange(DiscoverRealRules.Take(extras, 2 - decoys.Count, g));
            }
            var offers = DiscoverRealRules.Take(decoys, 2, g);
            offers.Insert(g.Random.Next(offers.Count + 1), right.card);
            return offers.ToArray();
        }

        private static int Solve(TaskStack stack)
        {
            var pick = stack.Playables?.LastOrDefault();
            if (pick == null || !pick.Card.IsSameCardAs(Cards.FromAssetId(stack.Number3))) return 0;
            pick.NativeTags[Original] = stack.Number4;
            return pick.Id;
        }

        private static void AwardClues(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int last = Solve(stack);
            if (stack.Number1 <= 0 || stack.Number2 <= 0 || last <= 0) return;
            foreach (int id in new[] { stack.Number1, stack.Number2, last })
            {
                var reward = g.IdEntityDic[id];
                MarkOpponentCopy(c.Opponent, reward, reward[Original]);
                Generic.AddHandPhase(c, c.SetasideZone.Remove(reward));
            }
        }
    }
}
