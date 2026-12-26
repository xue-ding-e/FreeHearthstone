using System;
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
    /// <summary>
    /// Priest sample-deck support batch for the 37.2 "quest-big-priest" deck:
    ///   DEEP_026 大地坠饰 (Pendant of Earth) — 3-mana Druid/Priest Nature spell:
    ///     Discover a minion from your deck. Restore Health to your hero equal to its Cost.
    ///   DMF_187 解读手相 (Palm Reading) — 3-mana Priest Shadow spell:
    ///     Discover a spell. Reduce the Cost of spells in your hand by (1).
    ///   SW_441 纳鲁碎片 (Shard of the Naaru) — 1-mana Priest Holy spell, Tradeable:
    ///     Silence all enemy minions.
    /// Registered by <see cref="WildModules"/> as Wild effect modules. Each registration asserts the pinned
    /// 37.0.0.254477 facts row (ID/DBF/name/text/cost/class/type/rarity/tags) before attaching its script.
    /// </summary>
    internal static class WildPriestSupportBatch
    {
        internal const int PendantOfEarthDbf = 102426;
        internal const string PendantOfEarthId = "DEEP_026";
        internal const int PalmReadingDbf = 61282;
        internal const string PalmReadingId = "DMF_187";
        internal const int PalmReadingDiscountDbf = 62042;
        internal const string PalmReadingDiscountId = "DMF_187e";
        internal const int ShardOfTheNaaruDbf = 64391;
        internal const string ShardOfTheNaaruId = "SW_441";

        // MINI_SET (1824) is present in the pinned facts but the legacy GameTag enum does not name it.
        private const GameTag MiniSetTag = (GameTag)1824;

        // 大地坠饰 (DEEP_026, Pendant of Earth):
        // "Discover a minion from your deck" draws the chosen minion (it is put into hand, not copied: the wiki's
        // Discover rule and Master's Call's "Put into hand" precedent), then the hero is healed for that minion's
        // current Cost. The shared DeckMinions source samples up to three distinct card identities from the actual
        // deck minions, binds each offer to its physical deck entity and copies its current Cost/display, so a
        // cost-reduced minion shows and heals for its reduced Cost. The offered proxy stays in SETASIDE during the
        // resolution, which lets the continuation read the Cost the player saw on the chosen offer even after the
        // physical card has been drawn (or burned when the hand is full).
        private static readonly SuspendableTask PendantRecipe = StateTaskList.Suspendable("wild/DEEP_026/v1",
            new DiscoverThenContinueTask(DiscoverEntitySource.DeckMinions, DiscoverEntityAction.Draw),
            new CustomTask(HealFromChosenMinionCost));

        // 解读手相 (DMF_187, Palm Reading):
        // Discover a spell from the default class-and-neutral pool (Priest spells + neutral spells, implemented cards
        // of the match pool, never the source itself). The discovered spell enters the hand first, so the following
        // hand-wide -1 discount also covers it; every other spell in hand receives one DMF_187e "Costs (1) less."
        // enchantment (reducing future spells is not part of this effect). Non-spells and the opponent's hand are
        // untouched. A normal Discover in hand is still offered when the hand is full; the chosen spell is then
        // burned and only the spells already in hand are discounted.
        private static readonly SuspendableTask PalmReadingRecipe = StateTaskList.Suspendable("wild/DMF_187/v1",
            new DiscoverThenContinueTask(CardType.SPELL),
            new CustomTask(DeliverDiscoveredSpellAndDiscountHand));

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            register(PendantOfEarthDbf, PendantOfEarthId, ConfigurePendantOfEarth);
            register(PalmReadingDbf, PalmReadingId, ConfigurePalmReading);
            register(PalmReadingDiscountDbf, PalmReadingDiscountId, ConfigurePalmReadingDiscount);
            register(ShardOfTheNaaruDbf, ShardOfTheNaaruId, ConfigureShardOfTheNaaru);
        }

        // ---------------------------------------------------------------- registration

        private static void ConfigurePendantOfEarth(Card card)
        {
            if (card.Id != PendantOfEarthId || card.AssetId != PendantOfEarthDbf || card.Name != "Pendant of Earth"
                || card.Text != "[x]<b>Discover</b> a minion\n from your deck. Restore\nHealth to your hero\nequal to its Cost."
                || card.Type != CardType.SPELL || card.Cost != 3 || card.Class != CardClass.PRIEST
                || card.Rarity != Rarity.COMMON || (int)card.Set != 1892 || !card.Collectible
                || card[GameTag.ELITE] != 0 || card[GameTag.DISCOVER] != 1
                || card[GameTag.USE_DISCOVER_VISUALS] != 1 || card[GameTag.MULTIPLE_CLASSES] != 34
                || card[GameTag.SPELL_SCHOOL] != 4 || card[GameTag.AFFECTED_BY_HEALING_DOES_DAMAGE] != 1
                || card[MiniSetTag] != 1 || card.RefTags.Count != 0)
                throw new InvalidOperationException("Unexpected printed data for DEEP_026 (DBF 102426).");
            card.ExcludeFromLegacyRandomPools = true;
            card.Implemented = true;
            card.Power = new Power { PowerTask = PendantRecipe };
        }

        private static void ConfigurePalmReading(Card card)
        {
            if (card.Id != PalmReadingId || card.AssetId != PalmReadingDbf || card.Name != "Palm Reading"
                || card.Text != "<b>Discover</b> a spell. Reduce the Cost of spells in your hand by (1)."
                || card.Type != CardType.SPELL || card.Cost != 3 || card.Class != CardClass.PRIEST
                || card.Rarity != Rarity.RARE || (int)card.Set != 1466 || !card.Collectible
                || card[GameTag.ELITE] != 0 || card[GameTag.DISCOVER] != 1
                || card[GameTag.USE_DISCOVER_VISUALS] != 1 || card[GameTag.MULTIPLE_CLASSES] != 0
                || card[GameTag.SPELL_SCHOOL] != 6 || card.RefTags.Count != 0)
                throw new InvalidOperationException("Unexpected printed data for DMF_187 (DBF 61282).");
            card.ExcludeFromLegacyRandomPools = true;
            card.Implemented = true;
            card.Power = new Power { PowerTask = PalmReadingRecipe };
        }

        private static void ConfigurePalmReadingDiscount(Card card)
        {
            // DMF_187e "Palm Reading" — 0-cost Neutral enchantment (enchantment class 12, set 1466), invisible
            // ("Costs (1) less."). It is attached only to DMF_187's discounted hand spells.
            if (card.Id != PalmReadingDiscountId || card.AssetId != PalmReadingDiscountDbf || card.Name != "Palm Reading"
                || card.Text != "Costs (1) less." || card.Type != CardType.ENCHANTMENT || card.Cost != 0
                || card.Class != CardClass.NEUTRAL || (int)card.Set != 1466 || card.Collectible
                || card[GameTag.ELITE] != 0 || card[GameTag.ENCHANTMENT_INVISIBLE] != 1
                || card[GameTag.ENCHANTMENT_BIRTH_VISUAL] != 0 || card[GameTag.ENCHANTMENT_IDLE_VISUAL] != 0
                || card.RefTags.Count != 0)
                throw new InvalidOperationException("Unexpected printed data for DMF_187e (DBF 62042).");
            card.ExcludeFromLegacyRandomPools = true;
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
        }

        private static void ConfigureShardOfTheNaaru(Card card)
        {
            // SW_441 纳鲁碎片 (Shard of the Naaru) — 1-mana Priest Holy spell, Tradeable (1), Common, Stormwind 1578.
            // The untargeted area silence uses the engine's shared OP_MINIONS selection (the opponent's interactable
            // board minions, so Stealth minions are included while Dormant/untouchable ones are skipped), the same
            // norm Mass Dispel uses. Tradeable itself is already modeled by TradeCardTask from the printed tags.
            if (card.Id != ShardOfTheNaaruId || card.AssetId != ShardOfTheNaaruDbf || card.Name != "Shard of the Naaru"
                || card.Text != "<b>Tradeable</b>\n<b>Silence</b> all enemy minions."
                || card.Type != CardType.SPELL || card.Cost != 1 || card.Class != CardClass.PRIEST
                || card.Rarity != Rarity.COMMON || (int)card.Set != 1578 || !card.Collectible
                || card[GameTag.ELITE] != 0 || card[GameTag.SPELL_SCHOOL] != 5
                || card[GameTag.TRADEABLE] != 1 || card[GameTag.DECK_ACTION_COST] != 1
                || card[GameTag.MULTIPLE_CLASSES] != 0
                || !card.RefTags.TryGetValue(GameTag.SILENCE, out int silence) || silence != 1)
                throw new InvalidOperationException("Unexpected printed data for SW_441 (DBF 64391).");
            card.ExcludeFromLegacyRandomPools = true;
            card.Implemented = true;
            card.Power = new Power { PowerTask = new SilenceTask(EntityType.OP_MINIONS) };
        }

        // ---------------------------------------------------------------- DEEP_026

        private static void HealFromChosenMinionCost(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null) return;
            // The chosen offer proxy still carries the display Cost copied from the deck entity when Discover opened.
            // Its BoundEntity links it to the physical minion that the Draw action moved to hand (or burned), and its
            // CREATOR is this exact spell entity, so stale offer proxies from an earlier DEEP_026 cast are ignored.
            int cost = -1;
            IPlayable offerProxy = null;
            foreach (var offer in controller.SetasideZone.GetAll())
            {
                if (offer[DiscoverRealRules.BoundEntity] != chosen.Id) continue;
                if (offer[GameTag.CREATOR] != source.Id) continue;
                if (offer[Generic.PrivateDecisionOfferTag] != controller.PlayerId) continue;
                cost = offer.Cost;
                offerProxy = offer;
                break;
            }
            if (offerProxy == null)
            {
                // Defensive fallback for a proxy already removed from SETASIDE: the delivered card's current Cost.
                cost = chosen.Cost;
            }
            if (cost <= 0) return;
            new HealTask(cost, EntityType.HERO).Process(game, controller, source, target, stack);
        }

        // ---------------------------------------------------------------- DMF_187

        private static void DeliverDiscoveredSpellAndDiscountHand(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            using (controller.HandZone.DeferCardStateEntry())
            {
                if (chosen != null && chosen.Zone == controller.SetasideZone)
                {
                    Generic.RemoveFromZone(controller, chosen);
                    // Adds the discovered spell to hand, or burns it when the hand is full (AddHandPhase handles both).
                    Generic.AddHandPhase(controller, chosen);
                }
                var enchantment = Cards.FromId(PalmReadingDiscountId);
                // "Spells in your hand" is read after the Discover delivery: the newly generated spell, when it entered
                // hand, receives the same single -1 as every spell already held. Non-spells and future spells do not.
                foreach (var spell in controller.HandZone.OfType<Spell>().ToArray())
                    Generic.AddEnchantmentBlock(game, enchantment, (IPlayable)source, spell);
            }
        }
    }
}
