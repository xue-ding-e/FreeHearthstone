using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// TITANS YOG_522 电流导联 (Conductivity): "The next spell you cast this turn also targets adjacent minions."
    /// Casting Conductivity attaches the official YOG_522e "Conductive" actor to its controller, stamped with the
    /// current turn and scheduled to expire at the end of that turn. The next spell the controller plays from hand
    /// that turn consumes the actor: when its (post-redirection) target is a living minion, the adjacent minions are
    /// snapshotted at that moment and, after the original spell has resolved, a copy of the spell is cast on each
    /// still-living, still-targetable adjacent minion through the engine's automatic-spell path (the Zentimo
    /// "cast it again on its neighbors" rule). The extra casts do not re-enter PlaySpell, so they do not count as
    /// additional spells cast, do not re-consume Conductivity and do not double the after-cast triggers; they keep
    /// the original Choose One branch. A spell that targets no minion (or an untargeted spell) consumes the actor
    /// without any extra cast. An adjacent minion that has died, left play, or is not a legal target for the spell
    /// (Elusive, Stealth, Immune, Untouchable/Dormant, or failing the spell's own targeting requirements) is skipped.
    /// The snapshot is stored as private native tags on the resolving spell entity (never published to PowerHistory)
    /// so it survives CloneExact/snapshots while a decision spell waits for a choice.
    /// </summary>
    public static class ConductivityRules
    {
        internal const string ActorId = "YOG_522e";
        private const GameTag NeighborLeft = (GameTag)32460, NeighborRight = (GameTag)32461,
            Armed = (GameTag)32462, ChooseOneTag = (GameTag)32463;

        public static bool IsInternalTag(GameTag tag) => (int)tag >= 32460 && (int)tag <= 32463;

        /// <summary>YOG_522 resolved: arm the controller's next spell this turn (one actor; a second casting replaces/expires cleanly).</summary>
        internal static void Arm(Game game, Controller controller, IPlayable source)
        {
            if (game == null || controller == null || game.State != State.RUNNING) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId(ActorId), source ?? controller.Hero, controller);
            Card actorCard = Cards.FromId(ActorId);
            var actor = controller.AppliedEnchantments?.LastOrDefault(e => e.Card.IsSameCardAs(actorCard));
            if (actor == null) return;
            actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = game.Turn;
            actor.ExpireAtEndOfTurn();
        }

        /// <summary>
        /// PlaySpell, after Spellbender/Mayor target redirection and before the body resolves: consume the actor and
        /// snapshot the adjacent minions of a minion target. Non-minion/untargeted spells still consume the actor.
        /// </summary>
        internal static void Capture(Game game, Spell spell, ICharacter target, int chooseOne)
        {
            if (game == null || spell == null || spell.Controller == null) return;
            Controller owner = spell.Controller;
            Card actorCard = Cards.FromId(ActorId);
            var actors = owner.AppliedEnchantments?.Where(e => e.Card.IsSameCardAs(actorCard)).ToArray();
            if (actors == null || actors.Length == 0) return;
            bool active = false;
            foreach (var actor in actors)
            {
                if (actor[GameTag.TAG_SCRIPT_DATA_NUM_1] == game.Turn) active = true;
                actor.Remove();
            }
            if (!active) return;
            spell.NativeTags.Remove(NeighborLeft);
            spell.NativeTags.Remove(NeighborRight);
            spell.NativeTags.Remove(Armed);
            spell.NativeTags.Remove(ChooseOneTag);
            if (!(target is Minion centre) || centre.IsDead || centre.ToBeDestroyed
                || centre.Zone != centre.Controller.BoardZone || centre.Untouchable) return;
            var neighbours = centre.GetAdjacentMinions();
            if (neighbours == null || neighbours.Length == 0) return;
            spell[NeighborLeft] = neighbours[0].Id;
            if (neighbours.Length > 1) spell[NeighborRight] = neighbours[1].Id;
            spell[ChooseOneTag] = chooseOne;
            spell[Armed] = 1;
        }

        /// <summary>
        /// FinishSpellPlay (both the ordinary and DecisionSpell paths), before after-cast triggers: cast a copy of
        /// the spell on each snapshotted adjacent minion that is still alive and a legal target right now.
        /// </summary>
        internal static void Conduct(Controller controller, Game game, Spell spell)
        {
            if (game == null || controller == null || spell == null || spell[Armed] == 0) return;
            int left = spell[NeighborLeft], right = spell[NeighborRight], chooseOne = spell[ChooseOneTag];
            spell.NativeTags.Remove(NeighborLeft);
            spell.NativeTags.Remove(NeighborRight);
            spell.NativeTags.Remove(Armed);
            spell.NativeTags.Remove(ChooseOneTag);
            if (game.State != State.RUNNING) return;
            foreach (int id in new[] { left, right })
            {
                if (id == 0 || game.State != State.RUNNING) continue;
                if (!game.IdEntityDic.TryGetValue(id, out var entity) || !(entity is Minion neighbour)) continue;
                if (neighbour.IsDead || neighbour.ToBeDestroyed || neighbour.Zone != neighbour.Controller.BoardZone) continue;
                var copy = (Spell)Entity.FromCard(controller, spell.Card,
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = spell.Id });
                bool legal = copy.IsValidPlayTarget(neighbour)
                    && (copy.Card.SourceTargetingPredicate == null || copy.Card.SourceTargetingPredicate(copy, neighbour));
                if (!legal)
                {
                    // The copy was never placed in a zone; retire the unused definition straight to the graveyard.
                    controller.GraveyardZone.Add(copy);
                    continue;
                }
                Generic.CastAutomaticSpell(controller, game, copy, neighbour, chooseOne, lockedTarget: true);
                game.DeathProcessingAndAuraUpdate();
            }
        }
    }
}
