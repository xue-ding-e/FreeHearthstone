using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client
{
    public static partial class ConstructedPrintings
    {
        static partial void StandardEffects()
        {
            // Both the powered-up predicate and the battlecry read the printed threshold.
            Edit(132348, "BE_012", card => card.Tags[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1);
            Edit(132340, "BE_013t2e1", card => card.Power.Enchant = new Enchant(Effects.AttackHealth_N(2)));
            Edit(132341, "BE_013t2e2", card => card.Power.Enchant = new Enchant(Effects.AttackHealth_N(8)));
            Edit(132343, "BE_013t3", card => card.SetPrintedLifesteal(true));
            Edit(132349, "BE_013t5", card => card.SetPrintedStats(2, 2));
            Edit(129795, "BE_085t", card => {
                card.SetPrintedCost(3);
                card.SetPrintedStats(2, 4);
            });

            Edit(132440, "BE_207e", card => card.Power.Enchant = new Enchant(Effects.Attack_N(1)));
            Edit(131236, "BE_207", card => card.Power.DeathrattleTask = new CustomTask((g, c, s, t, stack) => {
                var buff = g.MatchCard(Cards.FromId("BE_207e"));
                foreach (var minion in c.HandZone.OfType<Minion>().ToArray())
                    Generic.AddEnchantmentBlock(g, buff, (IPlayable)s, minion);
            }));

            // The next Shadow spell receives only the summon, never another repeat grant.
            var summon = new SummonTask("BE_222t", 2);
            Edit(130406, "BE_222t", card => {
                card.SetPrintedCost(3);
                card.SetPrintedStats(3, 4);
            });
            Edit(130560, "BE_222e", card => card.Power.PowerTask = summon);
            Edit(130403, "BE_222", card => card.Power.PowerTask = new CustomTask((g, c, s, t, stack) => {
                summon.Process(g, c, s, t, stack);
                RepeatRules.GrantPayload(c, (IPlayable)s, "BE_222e");
            }));

            Edit(130115, "BE_721", card => card.Power.PowerTask = new DrawTask(2));
            Edit(130118, "BE_722", card => card.Power.DeathrattleTask = new CustomTask(
                (g, c, s, t, stack) => Larvae.Generate(c, s, 2, free: true)));

            // Immediate and delayed trials resolve the same saved component DBFs.
            Edit(132843, "CAP_405t3", card => card.Power.PowerTask = GodfatherKazakus.Steal(1));
            Edit(132846, "CAP_405t5e", card => card.Power.Enchant = new Enchant(Effects.AttackHealth_N(2)));
            Edit(132850, "CAP_405t6", card => card.Power.PowerTask = new CustomTask((g, c, s, t, stack) => {
                // The archived manifest can put a repriced minion in a different bucket.
                var pool = Cards.RandomPool(g, PoolDestination.Summon, s, c);
                var candidates = pool.MinionsOfCost(2);
                for (int i = 0; i < 3 && candidates.Count > 0 && !c.BoardZone.IsFull; i++)
                {
                    var selected = candidates[g.Random.Next(candidates.Count)];
                    new SummonTask(SummonSide.DEFAULT, selected).Process(g, c, s, t, stack);
                }
            }));

            Edit(117545, "TLC_817t", card => card.Tags[GameTag.QUEST_PROGRESS_TOTAL] = 6);
            Edit(119726, "TLC_817t2", card => card.Tags[GameTag.QUEST_PROGRESS_TOTAL] = 6);
            Edit(118406, "DINO_402", card => card.AddTargetingPredicate(target => target.Card.Rarity != Rarity.LEGENDARY));
            Edit(118495, "DINO_410t", card => card.SetPrintedTaunt(false));
        }
    }
}
