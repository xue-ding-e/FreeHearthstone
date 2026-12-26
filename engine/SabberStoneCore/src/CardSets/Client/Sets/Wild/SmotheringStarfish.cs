using System;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// [TSC_926] Smothering Starfish (DBF 72333): 3-mana 2/4 Neutral Epic Beast.
    /// Battlecry: Silence ALL other minions.
    /// ALLMINIONS_NOSOURCE is the shared board-selection norm for "all other minions": both boards through
    /// BoardZone.GetAll (which already skips Untouchable/dormant minions) minus the battlecry source itself,
    /// so the Starfish keeps its own body and text while friendly and enemy minions are silenced.
    /// </summary>
    internal static class SmotheringStarfish
    {
        internal const int DbfId = 72333;
        internal const string CardId = "TSC_926";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            register(DbfId, CardId, card =>
            {
                if (card.Type != CardType.MINION || card.Cost != 3 || card.ATK != 2 || card.Health != 4
                    || !card.IsRace(Race.BEAST) || card.Class != CardClass.NEUTRAL || card.Rarity != Rarity.EPIC
                    || (int)card.Set != 1658 || !card.Collectible || card[GameTag.BATTLECRY] != 1)
                    throw new InvalidOperationException("Unexpected printed data for " + CardId + " (DBF " + DbfId + ").");
                card.ExcludeFromLegacyRandomPools = true;
                card.Implemented = true;
                card.Power = new Power { PowerTask = new SilenceTask(EntityType.ALLMINIONS_NOSOURCE) };
            });
        }
    }
}
