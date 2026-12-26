using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class WildTitansForge
    {
        private const GameTag ForgedThisGame = (GameTag)44000;
        private static readonly int[] Blanks = { 96479, 96480, 96481 };
        private static readonly int[] Traits = { 96486, 96488, 96489, 96490, 100075 };
        // Rows are the printed weapon tiers. Columns are Hodir, Tyr, Mimiron, Jotun and Freya.
        private static readonly int[][] EffectsByTier =
        {
            new[] { 96491, 96492, 100079, 100085, 100090 },
            new[] { 100088, 100077, 100080, 100086, 100091 },
            new[] { 100089, 100078, 100081, 100087, 100092 }
        };

        internal static void RecordForge(IPlayable forged) => forged.Controller.NativeTags[ForgedThisGame] = 1;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, CardType type, Power power)
            {
                register(dbf, id, card =>
                {
                    if (card.AssetId != dbf || card.Type != type || (int)card.Set != WildTitansLastBatch.Titans)
                        throw new InvalidOperationException("Unexpected TITANS definition " + id);
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Implemented = true;
                    card.Power = power;
                });
            }

            Add(98520, "TTN_751", CardType.MINION, new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/TTN_751/craft/v1",
                    new DiscoverThenContinueTask((g, c, s, stack) => c[ForgedThisGame] != 0
                        ? Blanks.Select(Cards.FromAssetId).ToArray() : Array.Empty<Card>()),
                    new DiscoverThenContinueTask(TraitOffers),
                    new DiscoverThenContinueTask(EffectOffers),
                    new CustomTask(Finish))
            });
            Add(96479, "TTN_060t", CardType.WEAPON, new Power());
            Add(96480, "TTN_060t1", CardType.WEAPON, new Power());
            Add(96481, "TTN_060t2", CardType.WEAPON, new Power());

            // The first three choices contribute printed keywords, the fourth contributes cleave.
            Add(96486, "TTN_060t3", CardType.SPELL, new Power());
            Add(96488, "TTN_060t4", CardType.SPELL, new Power());
            Add(96489, "TTN_060t5", CardType.SPELL, new Power());
            Add(96490, "TTN_060t6", CardType.SPELL, new Power());
            Add(100075, "TTN_060t9", CardType.SPELL, new Power
            {
                Aura = new Aura(AuraType.HERO, new Effect(GameTag.IMMUNE_WHILE_ATTACKING, EffectOperator.ADD, 1))
            });

            for (int tier = 0; tier < Blanks.Length; tier++)
            {
                string suffix = new[] { "", "t", "t1" }[tier];
                var ids = EffectsByTier[tier];
                int amount = 2 << tier;
                Add(ids[0], "TTN_060t7" + suffix, CardType.SPELL,
                    new Power { DeathrattleTask = new DamageTask(amount / 2, EntityType.ENEMIES) });
                Add(ids[1], "TTN_060t8" + suffix, CardType.SPELL, AfterAttack(new ArmorTask(amount)));
                Add(ids[2], "TTN_060t10" + suffix, CardType.SPELL, AfterAttack(ComplexTask.Create(
                    new RandomMinionTask(GameTag.COST, amount), new SummonTask())));
                Add(ids[3], "TTN_060t12" + suffix, CardType.SPELL,
                    new Power { PowerTask = new DamageTask(2 * (tier + 1), EntityType.TARGET) });
                Add(ids[4], "TTN_060t13" + suffix, CardType.SPELL, AfterAttack(new DrawTask(tier + 1)));
            }
        }

        private static Power AfterAttack(ISimpleTask task) => new Power
        {
            Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                OwnerCondition = new SelfCondition(p => p == p.Controller.Hero.Weapon),
                SingleTask = task
            }
        };

        // The scheduler saves the first two selections as DBFs, independent of transient offer entities.
        private static Card[] TraitOffers(Game game, Controller owner, IEntity source, TaskStack stack)
        {
            if (stack.Playables.Count == 0) return Array.Empty<Card>();
            stack.Number1 = stack.Playables.Single().Card.AssetId;
            return Traits.Select(Cards.FromAssetId).ToArray().ChooseNElements(3, game.Random);
        }

        private static Card[] EffectOffers(Game game, Controller owner, IEntity source, TaskStack stack)
        {
            if (stack.Playables.Count == 0) return Array.Empty<Card>();
            stack.Number2 = stack.Playables.Single().Card.AssetId;
            int tier = Array.IndexOf(Blanks, stack.Number1);
            return EffectsByTier[tier].Select(Cards.FromAssetId).ToArray().ChooseNElements(3, game.Random);
        }

        private static void Finish(Game game, Controller owner, IEntity source, IPlayable target, TaskStack stack)
        {
            if (stack.Playables.Count == 0) return;
            var blank = Cards.FromAssetId(stack.Number1);
            var trait = Cards.FromAssetId(stack.Number2);
            var effect = stack.Playables.Single().Card;
            var tags = new Dictionary<GameTag, int>(blank.Tags)
            {
                [GameTag.MODULAR_ENTITY_PART_1] = trait.AssetId,
                [GameTag.MODULAR_ENTITY_PART_2] = effect.AssetId,
                [GeneratedDefinitionRules.TextBuilder] = 3
            };
            foreach (var key in new[] { GameTag.POISONOUS, GameTag.LIFESTEAL, GameTag.WINDFURY,
                GameTag.TRIGGER_VISUAL, GameTag.BATTLECRY, GameTag.DEATHRATTLE })
                if (trait[key] != 0 || effect[key] != 0) tags[key] = 1;
            if (trait.IsSameCardAs(Cards.FromAssetId(96490))) tags[CombatRules.Cleave] = 1;
            var requirements = new Dictionary<PlayReq, int>();
            if (effect.Power.PowerTask != null) requirements[PlayReq.REQ_TARGET_TO_PLAY] = 0;

            // Preserve the physical definition, including its targeting and executable components, on every copy.
            var weapon = GeneratedDefinitionRules.Build(blank, tags, trait.Text + "\n" + effect.Text, requirements);
            weapon.Power = new Power
            {
                Aura = trait.Power.Aura,
                PowerTask = effect.Power.PowerTask,
                Trigger = effect.Power.Trigger,
                DeathrattleTask = effect.Power.DeathrattleTask
            };
            Generic.AddHandPhase(owner, Entity.FromCard(owner, weapon, new EntityData
            {
                [GeneratedDefinitionRules.TextBuilder] = weapon[GeneratedDefinitionRules.TextBuilder]
            }, creator: source));
        }
    }
}
