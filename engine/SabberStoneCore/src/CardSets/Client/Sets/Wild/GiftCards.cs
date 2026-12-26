using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// The Gift cards (GIFT_02..GIFT_12): 1-Cost class spells that Discover one of three fixed cards
    /// and add it to the controller's hand as a Temporary card. Only printings whose three offered
    /// cards are implemented, playable and resolvable in this engine are registered.
    ///
    /// The CORE_GIFT_* identities are CORE_HIDDEN printings. The pinned facts file does not load them
    /// as separate Card definitions; ConstructedIds.tsv maps their DBFs to these GIFT_* cards as
    /// equivalent print rows, so the identities resolve to the same card and behaviour.
    /// </summary>
    internal static class GiftCards
    {
        internal sealed class Gift
        {
            internal string Id { get; }
            internal int DbfId { get; }
            internal string CoreId { get; }
            internal int CoreDbfId { get; }
            internal CardClass Class { get; }
            internal string[] Offers { get; }

            internal Gift(string id, int dbfId, string coreId, int coreDbfId, CardClass cardClass, params string[] offers)
            {
                Id = id;
                DbfId = dbfId;
                CoreId = coreId;
                CoreDbfId = coreDbfId;
                Class = cardClass;
                Offers = offers;
            }
        }

        // GIFT_01 Harth Stonebrew (hand replacement) and GIFT_09 Valeera's Gift are outside this module.
        // GIFT_08 Illidan's Gift is available now that all three offers are implemented: SW_040 Fel Barrage
        // (WildStormwindSpecial), CORE_BT_035 Chaos Strike and BT_235 (WildLegacyBatch).
        internal static readonly Gift[] Registered =
        {
            // Jaina's Gift (Mage): Frostbolt, Arcane Intellect, Fireball.
            new Gift("GIFT_02", 103655, "CORE_GIFT_02", 110082, CardClass.MAGE,
                "CORE_CS2_024", "CORE_CS2_023", "CORE_CS2_029"),
            // Rexxar's Gift (Hunter): Quick Shot, Deadly Shot, Explosive Shot.
            new Gift("GIFT_03", 103656, "CORE_GIFT_03", 110084, CardClass.HUNTER,
                "CORE_BRM_013", "EX1_617", "EX1_537"),
            // Arthas's Gift (DeathKnight): Dark Transformation, Howling Blast, Death Strike.
            new Gift("GIFT_04", 103657, "CORE_GIFT_04", 110077, CardClass.DEATHKNIGHT,
                "RLK_057", "RLK_015", "RLK_024"),
            // Uther's Gift (Paladin): Equality, Consecration, Blessing of Kings.
            new Gift("GIFT_05", 103658, "CORE_GIFT_05", 110086, CardClass.PALADIN,
                "CORE_EX1_619", "CORE_CS2_093", "CS2_092"),
            // Thrall's Gift (Shaman): Lightning Storm, Hex, Bloodlust.
            new Gift("GIFT_06", 103659, "CORE_GIFT_06", 110085, CardClass.SHAMAN,
                "CORE_EX1_259", "CORE_EX1_246", "CS2_046"),
            // Garrosh's Gift (Warrior): Execute, Shield Block, Brawl.
            new Gift("GIFT_07", 103660, "CORE_GIFT_07", 110078, CardClass.WARRIOR,
                "CORE_CS2_108", "CORE_EX1_606", "EX1_407"),
            // Illidan's Gift (Demon Hunter): Fel Barrage, Chaos Strike, Chaos Nova.
            new Gift("GIFT_08", 103661, "CORE_GIFT_08", 110081, CardClass.DEMONHUNTER,
                "SW_040", "CORE_BT_035", "BT_235"),
            // Malfurion's Gift (Druid): Feral Rage, Wild Growth, Swipe.
            new Gift("GIFT_10", 103663, "CORE_GIFT_10", 110083, CardClass.DRUID,
                "CORE_OG_047", "CS2_013", "CS2_012"),
            // Gul'dan's Gift (Warlock): Mortal Coil, Siphon Soul, Twisting Nether.
            new Gift("GIFT_11", 103664, "CORE_GIFT_11", 110079, CardClass.WARLOCK,
                "CORE_EX1_302", "CORE_EX1_309", "CORE_EX1_312"),
            // Anduin's Gift (Priest): Power Word: Shield, Shadow Word: Pain, Mind Control.
            new Gift("GIFT_12", 103665, "CORE_GIFT_12", 110076, CardClass.PRIEST,
                "CORE_CS2_004", "CS2_234", "CS1_113"),
        };

        // Kept for documentation and proof coverage; no Gift remains blocked.
        internal static readonly Gift[] Blocked = new Gift[0];

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            foreach (Gift gift in Registered)
                register(gift.DbfId, gift.Id, Configure(gift));
        }

        private static Action<Card> Configure(Gift gift)
        {
            return card =>
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/" + gift.Id + "/v1",
                        new DiscoverThenContinueTask(gift.Offers[0], gift.Offers[1], gift.Offers[2]),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var chosen = stack?.Playables?.LastOrDefault();
                            if (chosen == null) return;
                            Generic.RemoveFromZone(c, chosen);
                            TemporaryRules.Make(chosen);
                            Generic.AddHandPhase(c, chosen);
                        }))
                };
            };
        }
    }
}
