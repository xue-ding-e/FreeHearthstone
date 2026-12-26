using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.CardSets.Client
{
    public static partial class ConstructedPrintings
    {
        static partial void ModernEffects()
        {
            // The printed amount is two. The parent must not itself incur
            // Overload: only the second option books the crystals, even with both.
            Edit(59542, "SCH_612", card =>
            {
                card.Overload = card.Tags[GameTag.OVERLOAD] = 2;
                card.HasOverload = false;
            });

            // Installation already uses these totals. Keep the printed stages in sync too.
            void Stage(int dbf, string id, int required)
            {
                Edit(dbf, id, card =>
                {
                    card.ConsumesHistory = true;
                    card.Text = card.Text.Replace($"Draw {card[GameTag.QUEST_PROGRESS_TOTAL]} cards", $"Draw {required} cards");
                    card.Tags[GameTag.QUEST_PROGRESS_TOTAL] = required;
                });
            }

            Stage(64375, WildDemonHunterQuestline.FinalShowdownId, WildDemonHunterQuestline.FinalShowdownRequired);
            Stage(64376, WildDemonHunterQuestline.GainMomentumId, WildDemonHunterQuestline.GainMomentumRequired);
            Stage(65243, WildDemonHunterQuestline.CloseThePortalId, WildDemonHunterQuestline.CloseThePortalRequired);

            // These faction cards have a class mask but no single CLASS. Include their
            // generated forms so returning one to hand uses the same membership rule.
            void Faction(int dbf, string id) => Edit(dbf, id, card => card.Tags[CardClassRules.UsePrintedClassMask] = 1);
            Faction(112799, "SC_000");
            Faction(112834, "SC_003");
            Faction(113569, "SC_003t");
            Faction(112846, "SC_004");
            Faction(112847, "SC_004hp");
            Faction(112867, "SC_010");
            Faction(113576, "SC_015");
            Faction(112815, "SC_400");
            Faction(112818, "SC_400p");
            Faction(112820, "SC_401");
            Faction(112856, "SC_403");
            Faction(113237, "SC_403a");
            Faction(113240, "SC_403b");
            Faction(113242, "SC_403c");
            Faction(113244, "SC_403d");
            Faction(113247, "SC_403f");
            Faction(112861, "SC_403t");
            Faction(112912, "SC_408");
            Faction(113211, "SC_410");
            Faction(114363, "SC_999t");
            Faction(113163, "SC_750");
            Faction(113164, "SC_751");
            Faction(113732, "SC_751t");
            Faction(113168, "SC_753");
            Faction(113171, "SC_754");
            Faction(113172, "SC_754p");
            Faction(113733, "SC_783");

            // The enchantment and targeting predicate already implement these restrictions.
            Edit(77298, "REV_246", card => card.Text = card.Text.Replace("(3)", "(2)"));
            Edit(78404, "REV_246e2", card => card.Text = card.Text.Replace("(3)", "(2)"));
            Edit(103238, "WON_335", card => card.Text = card.Text.Replace("Destroy a minion", "Destroy a non-<b>Legendary</b> minion"));
        }

        // Both intermediate rewards affect just the draws that advanced this stage.
        // Count departed cards in the window before filtering to surviving hand entries.
        internal static bool DiscountShowdownDraws(Spell quest)
        {
            if (!quest.Game.UsesCurrentPrintings) return false;
            var query = quest.Game.HistoryFacts.Query;
            var owner = quest.Controller;
            var draws = query.HandEntries(query.ThisTurn)
                .Where(entry => entry.ControllerId == owner.Id &&
                    (entry.EntryKind == HistoryHandEntryKind.Draw || entry.EntryKind == HistoryHandEntryKind.TurnStartDraw))
                .TakeLast(quest.QuestTotalProgress).ToArray();
            foreach (var draw in draws)
            {
                if (!quest.Game.IdEntityDic.TryGetValue(draw.EntityId, out var card) || card.Zone != owner.HandZone ||
                    query.LatestHandEntry(draw.EntityId)?.Sequence != draw.Sequence) continue;
                Generic.AddEnchantmentBlock(quest.Game, Cards.FromId(WildDemonHunterQuestline.FastMovesId), quest, card);
            }
            return true;
        }
    }
}
