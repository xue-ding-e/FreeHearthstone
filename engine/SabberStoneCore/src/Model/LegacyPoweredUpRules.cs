using System.Linq;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Model
{
    /// <summary>Legacy play conditions shared by powers and their hand glow.</summary>
    internal static class LegacyPoweredUpRules
    {
        internal static readonly SelfCondition LowHealth = SelfCondition.IsHealth(12, RelaSign.LEQ);
        internal static readonly SelfCondition Beast = SelfCondition.IsControllingRace(Race.BEAST);
        internal static readonly SelfCondition ShadowformTwo = SelfCondition.IsHeroPowerCard("EX1_625t");
        internal static readonly SelfCondition ShadowformVoid = SelfCondition.IsHeroPowerCard("ICC_830p");
        internal static readonly SelfCondition CthunAttackTen = SelfCondition.IsCthunGameTag(GameTag.ATK, 10, RelaSign.GEQ);
        private static readonly SelfCondition ElementalLastTurn = SelfCondition.ElementalPlayedLastTurn;

        internal static bool NoDuplicates(IPlayable source) => SelfCondition.IsNoDupeInDeck.Eval(source);
        internal static bool StartedWithoutDuplicates(IPlayable source) => source.Controller.StartedWithoutDuplicates;
        internal static bool HoldingDragon(IPlayable source) => source.Controller.HandZone
            .Any(p => p != source && p is ICharacter character && character.IsRace(Race.DRAGON));
        internal static bool AnotherMech(IPlayable source) => source.Controller.BoardZone
            .AnyInteractable(p => p != source && p.IsRace(Race.MECHANICAL));
        internal static bool AnotherBeast(IPlayable source) => source.Controller.BoardZone
            .AnyInteractable(p => p != source && p.IsRace(Race.BEAST));
        internal static bool ControlsBeast(IPlayable source) => Beast.Eval(source);
        internal static bool HasBattlecryTarget(IPlayable source) => source.HasAnyValidPlayTargets;
        internal static bool EmptyHand(IPlayable source) => !source.Controller.HandZone.Any(p => p != source);
        internal static bool FourEnemyMinions(IPlayable source) => source.Controller.Opponent.BoardZone.CountExceptUntouchables >= 4;
        internal static bool MortalStrike(IPlayable source) => LowHealth.Eval(source.Controller.Hero);
        internal static bool WeaponEquipped(IPlayable source) => SelfCondition.IsAnyWeaponEquiped.Eval(source.Controller.Hero);
        internal static bool InShadowform(IPlayable source) => !source.Game.UsesCurrentPrintings && (ShadowformTwo.Eval(source) || ShadowformVoid.Eval(source));
        internal static bool CthunEmpowered(IPlayable source) => CthunAttackTen.Eval(source);
        internal static bool PlayedElementalLastTurn(IPlayable source) => ElementalLastTurn.Eval(source);
        /// <summary>True when the controller cast (played from hand) a completed spell on their previous own turn.</summary>
        internal static bool CastSpellLastTurn(IPlayable source)
        {
            var history = source.Game.HistoryFacts.Query;
            return history.Casts(history.PreviousTurnOf(source.Controller.Id))
                .Any(f => f.ControllerId == source.Controller.Id && f.CasterKind == HistoryCastKind.Player
                    && f.Outcome == HistoryCastOutcome.Completed);
        }
    }
}
