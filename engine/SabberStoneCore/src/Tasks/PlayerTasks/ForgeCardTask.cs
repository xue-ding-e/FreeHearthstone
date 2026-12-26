using System;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Tasks.PlayerTasks
{
    /// <summary>
    /// Forge: spend the Forge cost (2 Mana) and transform a forgeable card in hand into its forged definition.
    /// This is a deck action, not a play: the card keeps its hand position and enchantments, is not cast and
    /// does not trigger play/cast effects. History is a DECK_ACTION block around the same entity id; the
    /// client recognises it through IS_USING_FORGE_OPTION and the source card's FORGE/FORGES_INTO tags.
    /// </summary>
    public sealed class ForgeCardTask : PlayerTask
    {
        private ForgeCardTask(Controller controller, IPlayable source)
        {
            PlayerTaskType = PlayerTaskType.FORGE_CARD;
            Game = controller.Game;
            Controller = controller;
            Source = source;
        }

        public static ForgeCardTask Any(Controller controller, IPlayable source) => new ForgeCardTask(controller, source);

        public static bool IsValid(Controller controller, IPlayable source) => ForgeRules.CanForge(controller, source);

        public override bool Process()
        {
            if (!IsValid(Controller, Source)) return false;
            Card forged = ForgeRules.ForgedCard(Source);
            if (forged == null) return false;

            int cost = ForgeRules.ManaCost(Source);
            if (Game.History)
                Game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.DECK_ACTION, Source.Id, "", 0, 0));

            Source[GameTag.IS_USING_FORGE_OPTION] = 1;
            int temporary = Math.Min(Controller.TemporaryMana, cost);
            Controller.TemporaryMana -= temporary;
            Controller.UsedMana += cost - temporary;
            Controller.TotalManaSpentThisGame += cost;
            Game.Facts.Paid(Controller, Source, cost, action: SabberStoneCore.Model.HistoryPaymentKind.Forge);

            IPlayable result = ForgeRules.Forge(Source);
            if (result == null || !result.Card.IsSameCardAs(forged))
            {
                // The definition was validated above and the source is still in hand, so the transform cannot
                // be refused; keep the action flag clean if a future replacement rule ever does refuse it.
                Source[GameTag.IS_USING_FORGE_OPTION] = 0;
                if (Game.History) Game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
                return false;
            }
            result[GameTag.IS_USING_FORGE_OPTION] = 0;
            Game.DeathProcessingAndAuraUpdate();
            // Aura updates can settle the retained effective Cost/stats after ChangeEntity ran; publish the final values.
            ForgeRules.SyncHistory(result);
            if (Game.History) Game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            return true;
        }

        public override string FullPrint() => $"ForgeCardTask => [{Controller.Name}] forge {Source}";
    }
}
