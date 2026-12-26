using SabberStoneCore.Actions;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Tasks.PlayerTasks
{
    /// <summary>
    /// Launch the controller's waiting Permanent Starship for 5 mana. Offered from
    /// <see cref="Model.Entities.Controller.Options"/> while <see cref="StarshipRules.CanLaunch"/> holds; the task is
    /// bound to the decision boundary like the other board actions, so a stale/replayed option is rejected by Game.Process.
    /// </summary>
    public sealed class LaunchStarshipTask : PlayerTask
    {
        internal long DecisionId { get; }
        public LaunchStarshipTask(Controller owner, Minion source)
        {
            PlayerTaskType = PlayerTaskType.LAUNCH_STARSHIP;
            Game = owner.Game; Controller = owner; Source = source; DecisionId = Game.OptionsDecisionId;
        }
        public override bool Process() => Source is Minion starship && StarshipRules.Launch(Controller, starship);
        public override string FullPrint() => $"LaunchStarshipTask => [{Controller.Name}] {Source}";
    }
}
