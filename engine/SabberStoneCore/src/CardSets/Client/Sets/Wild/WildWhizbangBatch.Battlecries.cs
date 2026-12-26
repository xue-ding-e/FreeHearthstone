using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class WildWhizbangBatch
    {
        private static readonly string[] Gestures = { "MIS_916a", "MIS_916b", "MIS_916c" };
        private const int GestureKey = 105262;
        private const string ReadyForAction = "TOY_501e";

        private static void RegisterWorkshopBattlecries(Action<int, string, Action<Card>> add)
        {
            add(103080, "TOY_501", ConfigureShudderblock);
            add(108516, "TOY_501t", ConfigureShudderblock);
            add(108517, ReadyForAction, card =>
            {
                card.Power = new Power { RetainEnchantmentActor = true };
                RepeatRules.TripleBattlecryGrant = card;
            });

            ObjectiveRules.ResumeStartQuestions = ResumeChallenges;
            add(105262, "MIS_916", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("client/MIS_916/challenge/v1",
                    new DiscoverThenContinueTask(Gestures[0], Gestures[1], Gestures[2]), new CustomTask(Challenge))
            });
            for (int i = 0; i < Gestures.Length; i++) add(106676 + i, Gestures[i], null);
            add(106680, "MIS_916e", card => card.Power = new Power
            {
                Trigger = Trigger.WithPreservedControllerOnCopy(new Trigger(TriggerType.TURN_START)
                {
                    EitherTurn = true, TriggerSource = TriggerSource.ENEMY, RemoveAfterTriggered = true,
                    SingleTask = new CustomTask(AskOpponent)
                })
            });
        }

        private static void ConfigureShudderblock(Card card) => card.Power = new Power
        {
            PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (c.AppliedEnchantments?.Any(e => e.Card.IsSameCardAs(RepeatRules.TripleBattlecryGrant)) != true)
                    Generic.AddEnchantmentBlock(g, RepeatRules.TripleBattlecryGrant, (IPlayable)s, c);
            })
        };

        private static void Challenge(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var picked = stack.Playables?.LastOrDefault();
            if (picked == null || !(s is Minion host) || host.Zone != c.BoardZone || host.IsDead) return;
            // Only the challenge is public. Store the private gesture on this particular grant:
            // removing/silencing its host cancels it and a copied host gets an independent grant.
            var grant = Cards.FromId("MIS_916e");
            Generic.AddEnchantmentBlock(g, grant, host, host);
            var actor = host.AppliedEnchantments.Last(e => e.Card.IsSameCardAs(grant));
            PayloadRules.StoreCard(actor, GestureKey, picked.Card);
        }

        private static readonly SuspendableTask Reply = StateTaskList.Suspendable("client/MIS_916/reply/v1",
            new DiscoverThenContinueTask("MIS_916a", "MIS_916b", "MIS_916c"), new CustomTask(ShowHands));

        private static void AskOpponent(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Enchantment actor) || !(actor.Target is Minion host) || host.Zone != c.BoardZone
                || host.IsDead || host.IsSilenced || g.CurrentPlayer != c.Opponent) return;
            if (g.Resolution.HasSuspendedEffect)
            {
                // Keep the trigger order across a save, without publishing any gesture.
                var item = PayloadRules.StoreCard(c.Opponent, GestureKey, host.Card, 0);
                item[PayloadRules.Link] = actor.Id;
                return;
            }
            Reply.Process(g, c.Opponent, actor, null, new TaskStack());
        }

        private static void ResumeChallenges(Game game)
        {
            foreach (var pending in PayloadRules.Entries(game.CurrentPlayer, GestureKey))
            {
                PayloadRules.Remove(pending);
                if (!game.IdEntityDic.TryGetValue(pending[PayloadRules.Link], out var source) ||
                    !(source is Enchantment actor) || !(actor.Target is Minion host) ||
                    host.AppliedEnchantments?.Contains(actor) != true) continue;
                AskOpponent(game, actor.Controller, actor, null, null);
                if (game.Resolution.HasSuspendedEffect) break;
            }
        }

        private static void ShowHands(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var actor = (Enchantment)s;
            var first = PayloadRules.Entries(actor, GestureKey).Single();
            var second = stack.Playables.Single();
            int Index(Card card) => Array.FindIndex(Gestures, id => card.IsSameCardAs(Cards.FromId(id)));
            int result = (Index(second.Card) - Index(first.Card) + 3) % 3;
            PayloadRules.Remove(first);
            actor.Remove();
            if (result == 0) return;
            var winner = result == 1 ? c : c.Opponent;
            Generic.Draw(winner);
            if (g.State == State.RUNNING) Generic.Draw(winner);
        }
    }
}
