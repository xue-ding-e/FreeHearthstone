using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client
{
    internal static class HarthStonebrew
    {
        private const GameTag Used = (GameTag)45000;

        // 258741 hand order matters for Outcast. The three rune hands share a
        // single class roll. Exact identities include the first-edition DH cards.
        private static readonly (int dbf, string id)[][] Hands =
        {
            new[] // Death Knight - Blood
            {
                (81206, "RLK_730"), (81963, "RLK_741"), (80819, "RLK_720"), (80644, "RLK_706"),
                (78345, "RLK_051"), (113196, "LEG_RLK_125"), (79503, "RLK_087"), (113199, "LEG_RLK_071"),
            },
            new[] // Death Knight - Frost
            {
                (81973, "RLK_512"), (80708, "RLK_713"), (72598, "TSC_052"), (78355, "RLK_063"),
                (78317, "RLK_015"), (78325, "RLK_025"), (86731, "RLK_223"), (78338, "RLK_042"),
            },
            new[] // Death Knight - Unholy
            {
                (73906, "TSC_069"), (80645, "RLK_707"), (78354, "RLK_062"), (87301, "RLK_970"),
                (86190, "RLK_958"), (86733, "RLK_225"), (78320, "RLK_018"), (78353, "RLK_061"),
            },
            new[] // Demon Hunter
            {
                (102323, "TOY_400t3"), (102322, "TOY_401t"), (102334, "TOY_400t7"), (102321, "TOY_401t2"),
                (102331, "TOY_400t6"), (102327, "TOY_400t4"), (102330, "TOY_400t5"), (102335, "TOY_400t8"),
            },
            new[] // Druid
            {
                (46589, "LOOT_541"), (46107, "LOOT_392"), (43417, "ICC_832"), (233, "EX1_161"),
                (46874, "GIL_198"), (43288, "LOOT_051"), (42656, "ICC_054"), (43294, "LOOT_054"),
            },
            new[] // Hunter
            {
                (43363, "LOOT_080"), (43359, "LOOT_079"), (1091, "EX1_533"), (585, "EX1_610"),
                (102190, "CORE_KAR_004"), (43398, "ICC_828"), (76299, "CORE_KAR_006"), (69604, "CORE_EX1_611"),
            },
            new[] // Mage
            {
                (581, "EX1_561"), (192, "EX1_295"), (587, "CS2_026"), (138, "NEW1_021"),
                (172, "CS2_031"), (315, "CS2_029"), (662, "CS2_024"), (1080, "EX1_559"),
            },
            new[] // Paladin
            {
                (57476, "BT_334"), (56556, "BT_026"), (56554, "BT_024"), (59039, "SCH_248"),
                (61949, "YOP_011"), (56394, "BT_011"), (56555, "BT_025"), (56445, "BT_020"),
            },
            new[] // Priest
            {
                (57416, "DRG_660"), (57160, "BT_198"), (55907, "DRG_099"), (55210, "DRG_050"),
                (55166, "DRG_242"), (54874, "DRG_303"), (54871, "DRG_300"), (55245, "DRG_246"),
            },
            new[] // Rogue
            {
                (415, "EX1_049"), (2304, "BRM_007"), (1158, "EX1_145"), (1016, "EX1_050"),
                (2949, "LOE_077"), (2037, "GVG_069"), (365, "EX1_144"), (68548, "VAN_NEW1_004"),
            },
            new[] // Shaman
            {
                (46067, "LOOT_373"), (95744, "CORE_ICC_466"), (45995, "LOOT_358"), (102227, "CORE_UNG_205"),
                (76310, "CORE_LOOT_516"), (76320, "CORE_GIL_622"), (48111, "GIL_820"), (41159, "UNG_025"),
            },
            new[] // Warlock
            {
                (46299, "LOOT_420"), (45195, "LOOT_161"), (43415, "ICC_831"), (69676, "CORE_EX1_564"),
                (631, "EX1_310"), (46056, "LOOT_368"), (95688, "CORE_ICC_041"), (43128, "LOOT_017"),
            },
            new[] // Warrior
            {
                (636, "EX1_400"), (2279, "BRM_019"), (22, "EX1_607"), (69535, "CORE_CS2_108"),
                (69645, "CORE_EX1_604"), (1805, "FP1_021"), (2262, "BRM_028"), (69549, "CORE_EX1_084"),
            },

        };

        internal static void VerifyHands()
        {
            if (Hands.Length != 13 || Hands.Any(hand => hand.Length != 8))
                throw new InvalidOperationException("Invalid hand replacement data.");
            foreach (var (dbf, id) in Hands.SelectMany(h => h))
                if (!Cards.TryFromId(id, out var card) || card.AssetId != dbf || !card.Implemented ||
                    !ReferenceEquals(card, Cards.FromAssetId(dbf)))
                    throw new InvalidOperationException("Missing Harth dependency " + id + "/" + dbf);
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            register(103654, "GIFT_01", card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask((game, player, source, target, stack) =>
                {
                    if (player[Used] != 0) return;
                    player[Used] = 1;
                    game.OnRandomHappened(true);
                    int hero = game.Random.Next(11);
                    int index = hero == 0 ? game.Random.Next(3) : hero + 2;
                    using (player.HandZone.BeginCardStateMutation())
                    {
                        foreach (var old in player.HandZone.ToArray()) HandTimelineRules.RetireHiddenCard(old);
                        foreach (var row in Hands[index])
                        {
                            var member = Entity.FromCard(player, Cards.FromId(row.id),
                                new EntityData { [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id });
                            Generic.AddHandPhase(player, member);
                        }
                    }
                }) };
            });
        }
    }
}
