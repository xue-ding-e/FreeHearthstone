using SabberStoneCore.Actions;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Tasks.PlayerTasks
{
    /// <summary>Use one of a Titan's abilities. The ability itself (and any target) is chosen through the recipe choice that follows.</summary>
    public sealed class ActivateTitanAbilityTask : PlayerTask
    {
        internal long DecisionId { get; }
        public ActivateTitanAbilityTask(Controller owner, Minion source)
        {
            PlayerTaskType = PlayerTaskType.ACTIVATE_TITAN_ABILITY;
            Game = owner.Game; Controller = owner; Source = source; DecisionId = Game.OptionsDecisionId;
        }
        public override bool Process() => Source is Minion body && TitanRules.Activate(Controller, body);
        public override string FullPrint() => $"ActivateTitanAbilityTask => [{Controller.Name}] {Source}";
    }
}
