using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// E.T.C., Band Manager (ETC_080): "While building your deck, assemble a band of 3 cards. Battlecry: Discover one!"
    /// The band belongs to the controller, not to the card: each chosen card leaves that controller's band for the rest
    /// of the game, and a copied or stolen E.T.C. reads the acting controller's own remaining band (possibly empty).
    /// The chosen card enters the hand at its printed cost. Registered by <see cref="WildModules"/>.
    /// </summary>
    internal static class WildEtcBandManager
    {
        internal const int DbfId = 90749;
        internal const string Id = "ETC_080";

        internal static void Apply(Action<int, string, Action<Card>> register) => register(DbfId, Id, Configure);

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/ETC_080/v1",
                new DiscoverThenContinueTask(Offers, MarkDiscover),
                new CustomTask((g, c, s, t, k) => DeckbuildingRules.ReceiveBand(c, k.Playables.FirstOrDefault()))) };
        }

        private static Card[] Offers(Game game, Controller controller, IEntity source, TaskStack stack) =>
            DeckbuildingRules.Remaining(controller, DeckbuildingRules.Etc).Select(p => p.Card)
                .Distinct(CardIdentity.Comparer).ToArray();

        private static void MarkDiscover(IEntity source, IPlayable offer)
        {
            if (source.Controller.Choice.HistoryDiscoverId == 0) source.Game.Facts.MarkDiscover(source.Controller);
        }
    }
}
