using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    // VAC_523 Mixologist (混调师) and VAC_523t Mixologist's Special (大师特调).
    // Mixologist works like Kazakus with the cost choice fixed to (1): pick a first 1-Cost ingredient from three random
    // ones, then a second from three other random 1-Cost ingredients, and receive a custom 1-Cost spell combining both
    // ingredient effects. It reuses the engine's legacy Kazakus ingredient pool (LegacyGenerationV1 "Potion/1", the nine
    // 1-Cost ingredients) and the same MODULAR_ENTITY_PART_1/2 composed-spell recipe that modern Kazakus potions use,
    // wearing the printed VAC_523t token as template/name and executing both ingredient PowerTasks on cast.
    internal static partial class WildIslandTailBatch
    {
        // Static definition continuations so a pending ingredient choice survives CloneExact / SaveSnapshot /
        // LoadSnapshot; registered by WildModules through WildIslandTailBatch.RegisterContinuations.
        internal static readonly CustomTask MixologistFirstContinuation = new CustomTask(MixologistFirstChosen);
        internal static readonly CustomTask MixologistSecondContinuation = new CustomTask(MixologistSecondChosen);

        // Static definition task: composed potions carry this Power into hand/snapshots, so the cast callback must be
        // registered as a definition continuation (via WildIslandTailBatch.RegisterContinuations).
        internal static readonly CustomTask MixologistPotionTask = new CustomTask(CastMixologistPotion);
        private static readonly Power MixologistPotionPower = new Power { PowerTask = MixologistPotionTask };

        private static void ApplyMixologist(Action<int, string, Action<Card>> Add)
        {
            // [VAC_523] Mixologist 鈥?3-mana 2/3 Neutral Epic minion:
            // Battlecry: Craft a custom 1-Cost Potion.
            Add(106374, "VAC_523", card =>
            {
                Require(card, "VAC_523", CardType.MINION, 3, 2, 3, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card[GameTag.BATTLECRY] == 1, "VAC_523", "Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(BeginMixologist) };
            });
            // [VAC_523t] Mixologist's Special 大师特调 鈥?1-mana Neutral token spell, template for the crafted potion.
            Add(109439, "VAC_523t", card =>
            {
                RequireToken(card, "VAC_523t", CardType.SPELL, 1, 0, 0, CardClass.NEUTRAL, Rarity.INVALID);
                card.Power = new Power();
            });
        }

        // The nine 1-Cost Kazakus ingredients from the frozen legacy generation pool ("Potion/1").
        private static Card[] MixologistIngredients() => LegacyGenerationV1.Get("Potion/1").ToArray();

        // Battlecry: first 1-Cost ingredient choice, three distinct random candidates. The chosen offer is pushed on
        // the choice stack by ChoiceAction.STACK; unoffered/chosen offers stay setaside and are never added to hand.
        private static void BeginMixologist(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            Card[] pool = MixologistIngredients();
            if (pool.Length == 0) return;
            Card[] offers = pool.ChooseNElements(Math.Min(3, pool.Length), game.Random);
            if (offers.Length == 0) return;
            Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, ChoiceAction.STACK, offers,
                MixologistFirstContinuation);
        }

        // First ingredient chosen: open the second ingredient choice from three random other 1-Cost ingredients.
        private static void MixologistFirstChosen(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING || target == null || target.Card == null) return;
            string firstId = target.Card.Id;
            Card[] pool = MixologistIngredients().Where(c => c.Id != firstId).ToArray();
            if (pool.Length == 0) return;
            Card[] offers = pool.ChooseNElements(Math.Min(3, pool.Length), game.Random);
            if (offers.Length == 0) return;
            Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, ChoiceAction.STACK, offers,
                MixologistSecondContinuation);
        }

        // Second ingredient chosen: the two chosen ingredient entities are on the choice stack. Build the composed
        // VAC_523t potion and put it into the caster's hand.
        private static void MixologistSecondChosen(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            var chosen = stack?.Playables?.Where(p => p != null && p.Card != null).ToArray();
            if (chosen == null || chosen.Length < 2) return;
            Card first = chosen[chosen.Length - 2].Card;
            Card second = chosen[chosen.Length - 1].Card;
            if (first == null || second == null || first.Id == second.Id) return;
            var components = new[] { first, second }.OrderBy(card => card[GameTag.TAG_SCRIPT_DATA_NUM_1]).ToArray();
            Card template = Cards.FromId("VAC_523t");
            if (template == null) return;
            var tags = new Dictionary<GameTag, int>(template.Tags)
            {
                [GameTag.MODULAR_ENTITY_PART_1] = components[0].AssetId,
                [GameTag.MODULAR_ENTITY_PART_2] = components[1].AssetId,
                [GeneratedDefinitionRules.TextBuilder] = 3
            };
            if (components.Any(card => card[GameTag.AFFECTED_BY_SPELL_POWER] != 0))
                tags[GameTag.AFFECTED_BY_SPELL_POWER] = 1;
            var requirements = new Dictionary<PlayReq, int>();
            foreach (var component in components)
                foreach (var requirement in component.PlayRequirements)
                    requirements.TryAdd(requirement.Key, requirement.Value);
            var raw = tags.Select(pair => new Tag(pair.Key, pair.Value)).Concat(new[]
            {
                new Tag(GameTag.CARDNAME, template.Name),
                new Tag(GameTag.CARDTEXT, string.Join("\n", components.Select(card => card.Text)))
            }).ToArray();
            var potion = new Card(template.Id, template.AssetId, raw, requirements, template.Entourage,
                template.RefTags.Select(pair => new Tag(pair.Key, pair.Value)).ToArray(), preserveText: true)
            {
                Implemented = true,
                ConsumesHistory = components.Any(card => card.ConsumesHistory),
                ExcludeFromLegacyRandomPools = true,
                Power = MixologistPotionPower
            };
            var playable = Entity.FromCard(controller, potion, new EntityData
            {
                [GeneratedDefinitionRules.TextBuilder] = potion[GeneratedDefinitionRules.TextBuilder]
            }, creator: source);
            Generic.AddHandPhase(controller, playable);
        }

        // Casting the composed potion runs both chosen ingredient PowerTasks in their script order (the same recipe as
        // modern Kazakus potions), passing the potion's chosen target through to each ingredient.
        private static void CastMixologistPotion(Game game, Controller owner, IEntity source, IPlayable target, TaskStack stack)
        {
            foreach (var ingredient in GeneratedDefinitionRules.Parts(source.Card))
            {
                if (ingredient.Power?.PowerTask == null) continue;
                ingredient.Power.PowerTask.Process(game, owner, source, target, new TaskStack());
            }
        }
    }
}
