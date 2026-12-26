using System;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// GDB_131 维伦，流亡者领袖 (Velen, Leader of the Exiled): "Taunt. Deathrattle: Trigger the Battlecries and
    /// Deathrattles of all other Draenei you played this game."
    ///
    /// The controller's committed play history (Controller.PlayHistory, recorded by PlayCard for every card actually
    /// played this game) is walked in play order. Every Draenei minion other than Velen itself contributes its printed
    /// Battlecry and then its Deathrattle, each run as a fresh copy of the printed card:
    ///  - Battlecries run through the Shudderwock replay path: a fresh entity supplies the card's task, Velen is the
    ///    source, and the card's own targeting rules pick a random legal target (excluding Velen). This matches the
    ///    official rule that for Battlecries "this minion" refers to Velen.
    ///  - Deathrattles run as their own source (the freshly copied original minion, not Velen), matching the official
    ///    rule that for Deathrattles "this minion" refers to the original minion.
    /// Compulsory Discover / Choose One prompts opened by the replayed cards are resolved with random picks, the same
    /// way Shudderwock's replay resolves them. Velen's own card is never replayed (so a second Velen or a copied
    /// Deathrattle cannot recurse); a re-entrancy guard also stops a nested Velen replay. Battlecries that need a target
    /// but have no legal target are skipped (Shudderwock rule).
    ///
    /// Documented boundaries: Draenei with only triggered/aura text contribute nothing; replayed cards are fresh
    /// definitions, so Deathrattles that inspect the original's current buffs/position/zone state see the fresh copy;
    /// exact retail ordering between a card's Battlecry and Deathrattle is not independently documented and this
    /// implementation uses play order with Battlecry before Deathrattle for each Draenei.
    /// </summary>
    public static class VelenRules
    {
        internal const string VelenId = WildCardIds.VelenExiledId;
        private const int MaxReplays = 160;

        [ThreadStatic] private static int _replaying;

        public static void ReplayDraenei(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game == null || controller == null || game.State != State.RUNNING) return;
            if (_replaying > 0) return;
            _replaying++;
            try
            {
                var velen = source as IPlayable;
                // Committed plays in order; only other Draenei minions (never Velen itself).
                Card[] played = controller.PlayHistory
                    .Where(entry => entry.SourceCard != null && entry.SourceCard.Type == CardType.MINION
                        && entry.SourceCard.IsRace(Race.DRAENEI) && entry.SourceCard.Id != VelenId)
                    .Select(entry => entry.SourceCard)
                    .ToArray();
                int replayed = 0;
                foreach (Card card in played)
                {
                    if (game.State != State.RUNNING || replayed >= MaxReplays) break;
                    if (card[GameTag.BATTLECRY] == 1 && card.Power?.PowerTask != null)
                    {
                        var entity = (Playable)Entity.FromCard(controller, card);
                        ICharacter[] candidates = entity.ValidPlayTargets
                            .Where(t => t != null && !ReferenceEquals(t, velen) && entity.IsValidPlayTarget(t)
                                && !t.IsDead && !t.ToBeDestroyed).ToArray();
                        ICharacter randTarget = candidates.Length == 0 ? null : candidates[game.Random.Next(candidates.Length)];
                        if (randTarget != null) entity.CardTarget = randTarget.Id;
                        if (candidates.Length > 1) game.OnRandomHappened(true);
                        if (!(card.MustHaveTargetToPlay && randTarget == null))
                        {
                            game.TaskQueue.StartEvent();
                            entity.ActivateTask(PowerActivation.POWER, randTarget, 0, velen);
                            game.ProcessTasks();
                            game.TaskQueue.EndEvent();
                            game.DeathProcessingAndAuraUpdate();
                            ResolveChoices(game, controller);
                            replayed++;
                        }
                    }
                    if (game.State != State.RUNNING || replayed >= MaxReplays) break;
                    if (card[GameTag.DEATHRATTLE] == 1 && card.Power?.DeathrattleTask != null)
                    {
                        var entity = (Playable)Entity.FromCard(controller, card);
                        game.TaskQueue.StartEvent();
                        // source = null keeps the fresh entity as the Deathrattle's own source ("the original minion").
                        entity.ActivateTask(PowerActivation.DEATHRATTLE, null, 0, null, fromDeath: false);
                        game.ProcessTasks();
                        game.TaskQueue.EndEvent();
                        game.DeathProcessingAndAuraUpdate();
                        ResolveChoices(game, controller);
                        replayed++;
                    }
                }
            }
            finally { _replaying--; }
        }

        // Resolve compulsory Discover / Choose One prompts opened by a replayed card with a random pick.
        private static void ResolveChoices(Game game, Controller controller)
        {
            for (int guard = 0; controller.Choice != null && guard < 16 && game.State == State.RUNNING; guard++)
            {
                game.TaskQueue.StartEvent();
                Generic.ChoicePick.Invoke(controller, game, controller.Choice.Choices.Choose(game.Random));
                game.ProcessTasks();
                game.TaskQueue.EndEvent();
                game.DeathProcessingAndAuraUpdate();
            }
        }
    }
}
