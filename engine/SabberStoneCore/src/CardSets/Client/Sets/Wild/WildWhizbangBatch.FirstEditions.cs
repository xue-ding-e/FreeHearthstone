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
        // the attack enchantment are reached from their parents and cannot be rolled directly.
        private static readonly string[] FirstEdition =
        {
            "TOY_401t", "TOY_401t2", "TOY_400t3", "TOY_400t4", "TOY_400t5", "TOY_400t6",
            "TOY_400t7", "TOY_400t8", "TOY_913t1", "TOY_913t2", "TOY_913t3"
        };

        private static void RegisterFirstEditions(Action<int, string, Action<Card>> add)
        {
            add(103169, "TOY_913", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    MintCard(g, c, s);
                    // Outcast is a separate reward for this hand play, not another Battlecry.
                    if (!OutcastRules.PlayedFromEdge((IPlayable)s)) return;
                    OutcastRules.Clear((IPlayable)s);
                    MintCard(g, c, s);
                }),
                DeathrattleTask = new CustomTask((g, c, s, t, stack) => MintCard(g, c, s))
            });
            add(103174, "TOY_913t1", null); // Printed 2/3 weapon with Lifesteal.
            add(103175, "TOY_913t2", Battlefiend.Configure);
            add(103176, "TOY_913t3", WildLegacyBatch.ConfigureGlaiveboundAdept);

            add(102321, "TOY_401t2", WildDemonHunterCards.ConfigureAltruis);
            add(102322, "TOY_401t", card => card.Power = new Power
            {
                PowerTask = new CustomTask(WildDemonHunterCards.DrawSkullCards)
            });
            add(102323, "TOY_400t3", card => card.Power = new Power
            {
                PowerTask = ComplexTask.Create(new AddEnchantmentTask("TOY_400t3e", EntityType.HERO),
                    new AddCardTo("TOY_400t3t", EntityType.HAND))
            });
            add(102325, "TOY_400t3e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.Attack_N(1)) { IsOneTurnEffect = true }
            });
            add(102326, "TOY_400t3t", card => card.Power = new Power
            {
                PowerTask = new AddEnchantmentTask("TOY_400t3e", EntityType.HERO)
            });
            add(102327, "TOY_400t4", card => card.Dormant = new DormantDefinition(2, null,
                onAwaken: ComplexTask.Repeat(ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1), 10)));
            add(102330, "TOY_400t5", PriestessOfFury.Configure);
            add(102331, "TOY_400t6", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) => WildDemonHunterCards.StartBlast(c, s, "TOY_400t6p"))
            });
            add(102332, "TOY_400t6p", WildDemonHunterCards.ConfigureDemonicBlast);
            add(102333, "TOY_400t6p2", WildDemonHunterCards.ConfigureDemonicBlast);
            add(102334, "TOY_400t7", WildDemonHunterCards.ConfigureWarglaives);
            add(102335, "TOY_400t8", card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0
                });
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => 0, EffectOperator.SET, new SelfCondition(p =>
                        p.Zone == p.Controller.HandZone && (p.ZonePosition == 0 ||
                        p.ZonePosition == CostRules.HandCountForCost(p) - 1))),
                    PowerTask = new DamageTask(3, EntityType.TARGET, true)
                };
            });
        }

        private static void MintCard(Game g, Controller c, IEntity s)
        {
            Generic.AddHandPhase(c, WorkshopCard(c, s, Cards.FromId(WorkshopPick(g, FirstEdition))));
        }
    }
}
