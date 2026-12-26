using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// GDB_854 乌鲁，泛天巨兽 (Uluu, the Everdrifter): "Each turn this is in your hand, gain two random Choose One
    /// choices. Choose One - {0}; or {1}."
    ///
    /// A HAND TURN_START trigger rolls two random Choose One choice cards at the start of each of the controller's
    /// turns while Uluu is in hand. The pool is every option card of a collectible Choose One card that is legal in the
    /// current format (Wild option cards in a Wild game, Standard ones in a Standard game), restricted to spell options
    /// with an executable POWER task. Options that transform their own source are excluded: the Druid transform forms
    /// are Minion-type option cards, and Fatespinner's ICC_047a/b are spell options whose POWER task is a ChangeEntityTask
    /// on the source. Two distinct options are sampled; if the first needs a target, the second is taken from the
    /// non-target options so the two choices never both require a target (official ruling). The two option entities are
    /// created in the set-aside zone (like a printed Choose One card's branches), stored in Uluu's
    /// <see cref="Playable.ChooseOnePlayables"/> and marked with the private SpaceLastRules.UluuChoices tag, which makes
    /// <see cref="Playable.ChooseOne"/> true for this entity only (the printed card has no CHOOSE_ONE tag). The printed
    /// script tags 1 and 2 carry the two option entity ids for the client's choice-text builder. The standard Choose One
    /// play pipeline then offers the two branches (or both at once under Fandral Staghelm's Choose Both), runs the
    /// chosen option's task with Uluu as the source, and SpellDamageRules.Bonus suppresses Spell Damage for that source
    /// (official 31.2 bug fix: Uluu's Choose One effects are not affected by Spell Damage). Rolling again next turn
    /// replaces the previous two options and retires the old option entities from set-aside.
    ///
    /// Documented boundaries: two distinct option cards are sampled (the retail duplicate weighting is not documented);
    /// parent cards that are implemented without a printable option task are skipped; Choose One options that depend on
    /// the parent's buffs or a non-spell power task are outside this generated pool; the client text builder relies on
    /// script tags 1/2 pointing at the option entities.
    /// </summary>
    public static class UluuRules
    {
        internal const string UluuId = WildCardIds.UluuId;

        // GDB_854 TURN_START hand trigger: reroll the two Choose One choices while Uluu is in its owner's hand.
        public static void Roll(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game == null || controller == null || game.State != State.RUNNING) return;
            var ulul = source as Minion;
            if (ulul == null || ulul.Controller != controller || ulul.Zone != controller.HandZone) return;
            Card[] pool = OptionPool(game, controller);
            if (pool.Length < 2) return;
            int first = pool.Length == 1 ? 0 : game.Random.Next(pool.Length);
            int[] secondCandidates;
            if (RequiresTarget(pool[first]))
            {
                secondCandidates = Enumerable.Range(0, pool.Length).Where(i => i != first && !RequiresTarget(pool[i])).ToArray();
                if (secondCandidates.Length == 0)
                    secondCandidates = Enumerable.Range(0, pool.Length).Where(i => i != first).ToArray();
            }
            else
                secondCandidates = Enumerable.Range(0, pool.Length).Where(i => i != first).ToArray();
            if (secondCandidates.Length == 0) return;
            int second = secondCandidates.Length == 1 ? secondCandidates[0] : secondCandidates[game.Random.Next(secondCandidates.Length)];
            game.OnRandomHappened(true);
            SetChoices(controller, ulul, pool[first], pool[second]);
        }

        /// <summary>
        /// Install <paramref name="first"/>/<paramref name="second"/> as the card's two Choose One options: two fresh
        /// option entities in the controller's set-aside zone, assigned to ChooseOnePlayables, tagged as Uluu's dynamic
        /// choices and referenced from script tags 1 and 2. Exposed so the proof can pin a deterministic option pair.
        /// </summary>
        public static void SetChoices(Controller controller, IPlayable ulul, Card first, Card second)
        {
            if (controller == null || ulul == null || first == null || second == null || first.Type != CardType.SPELL
                || second.Type != CardType.SPELL) return;
            if (ulul.ChooseOnePlayables != null)
                foreach (IPlayable old in ulul.ChooseOnePlayables)
                    if (old != null && old.Zone == controller.SetasideZone) controller.SetasideZone.Remove(old);
            IPlayable[] options =
            {
                Entity.FromCard(controller, first, new EntityData { [GameTag.CREATOR] = ulul.Id, [GameTag.PARENT_CARD] = ulul.Id }, controller.SetasideZone),
                Entity.FromCard(controller, second, new EntityData { [GameTag.CREATOR] = ulul.Id, [GameTag.PARENT_CARD] = ulul.Id }, controller.SetasideZone)
            };
            ulul.ChooseOnePlayables = options;
            ulul[SpaceLastRules.UluuChoices] = 1;
            ulul[GameTag.TAG_SCRIPT_DATA_NUM_1] = options[0].Id;
            ulul[GameTag.TAG_SCRIPT_DATA_NUM_2] = options[1].Id;
        }

        /// <summary>Legal collectible Choose One option spell cards for Uluu's roll in the game's format.</summary>
        public static Card[] OptionPool(Game game, Controller controller)
        {
            FormatType format = game.FormatType == FormatType.FT_STANDARD ? FormatType.FT_STANDARD : FormatType.FT_WILD;
            var seen = new HashSet<int>();
            var result = new List<Card>();
            foreach (Card parent in Cards.All)
            {
                if (parent == null || !parent.Collectible || !parent.ChooseOne || parent.Id == UluuId) continue;
                if (!Cards.IsFormatLegal(parent, format)) continue;
                Card[] resolved;
                try { resolved = ChooseOneOptions.Resolve(parent); }
                catch { continue; }
                if (resolved == null || resolved.Length < 2) continue;
                foreach (Card option in resolved)
                {
                    if (option == null || option.Type != CardType.SPELL || option.Power?.PowerTask == null) continue;
                    if (TransformsSource(option.Power.PowerTask)) continue;
                    if (!seen.Add(option.Identity)) continue;
                    result.Add(option);
                }
            }
            return result.OrderBy(card => card.AssetId).ToArray();
        }

        public static bool RequiresTarget(Card option) =>
            option != null && (option.MustHaveTargetToPlay || option.TargetingType != TargetingType.None);

        // Options that transform their own source (Fatespinner's ICC_047a/b are ChangeEntityTask on SOURCE; the Druid
        // transform forms are Minion-type option cards already excluded by the spell-only filter) cannot be Uluu's.
        private static bool TransformsSource(ISimpleTask task)
        {
            if (task == null) return false;
            if (task is ChangeEntityTask || task is TransformTask) return true;
            string text = task.ToString() ?? "";
            return text.IndexOf("ChangeEntityTask", StringComparison.Ordinal) >= 0
                || text.IndexOf("TransformTask", StringComparison.Ordinal) >= 0;
        }
    }
}
