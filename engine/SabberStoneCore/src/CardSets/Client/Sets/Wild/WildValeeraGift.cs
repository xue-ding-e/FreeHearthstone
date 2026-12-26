using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    // GIFT_09 瓦莉拉的礼物 (Valeera's Gift): Discover a Temporary Backstab, Deadly Poison, or Fan of Knives.
    // The three offers are the CORE printings exposed by the pinned 258741 catalog
    // (CORE_CS2_072 背刺 / CORE_CS2_074 致命药膏 / CORE_EX1_129 刀扇), in printed order.
    // The chosen offer is the fresh entity created for the choice; mark it Temporary before it enters hand
    // so the shared hand-entry and end-of-turn rules apply exactly as for other temporary grants.
    internal static class WildValeeraGift
    {
        internal const int DbfId = 103662;
        internal const string RecipeKey = "wild/103662/v1";
        private static readonly string[] OfferIds = { "CORE_CS2_072", "CORE_CS2_074", "CORE_EX1_129" };

        internal static void Apply(Action<int, string, Action<Card>> register) => register(DbfId, "GIFT_09", Configure);

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask(RecipeKey,
                new DiscoverThenContinueTask(Offers, DiscoverRealRules.PrepareDiscover),
                new CustomTask(GrantChosen)) };
        }

        // Fixed ordered offers, never sampled. The delegate is stable so PrepareDiscover is found on open.
        private static Card[] Offers(Game game, Controller controller, IEntity source, TaskStack stack) =>
            Array.ConvertAll(OfferIds, Cards.FromId);

        private static void GrantChosen(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack.Playables.SingleOrDefault();
            if (chosen == null) return;
            Generic.RemoveFromZone(controller, chosen);
            TemporaryRules.Make(chosen);
            Generic.AddHandPhase(controller, chosen);
        }
    }
}
