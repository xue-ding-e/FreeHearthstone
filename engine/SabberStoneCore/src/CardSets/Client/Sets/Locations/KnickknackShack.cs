using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    /// <summary>VAC_334 Knickknack Shack: draw a card. If you play the card drawn by this activation this turn, reopen this.</summary>
    internal static class KnickknackShack
    {
        internal const int DbfId = 107762;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Task = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is BoardObject location)) return;
                        // Normal draw: fatigue on an empty deck and null (no watched card) when the hand is full.
                        var drawn = new EffectContext(g, c.Id, s.Id, stack: stack).DrawEntity();
                        if (drawn != null && Live(location)) Watch(location, drawn, g.Turn);
                    })
                },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    // Validate only plays that match some pending draw; dispatch then narrows to this trigger's location.
                    Condition = new SelfCondition(played => played is IPlayable card && WatchesAny(card)),
                    OwnerCondition = new SelfCondition(owner => owner is BoardObject location
                        && location.Game.CurrentEventData?.EventSource is IPlayable played && Watches(location, played)),
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is BoardObject location)) return;
                        var played = t as IPlayable ?? g.CurrentEventData?.EventSource as IPlayable;
                        if (played == null || !Live(location) || !Watches(location, played)) return;
                        Forget(location, played);
                        LocationRules.Reopen(location);
                    })
                }
            };
        }

        // Watches live on the location itself, so they follow its lifetime and are carried by clone/snapshot.
        private static void Watch(BoardObject location, IPlayable drawn, int turn)
        {
            var state = location.Location;
            Prune(state, turn);
            state.ReopenCardIds.Add(drawn.Id);
            state.ReopenTurns.Add(turn);
            state.ReopenAssets.Add(drawn.Card.AssetId);
        }

        private static bool WatchesAny(IPlayable played)
        {
            var controller = played?.Controller;
            if (controller == null || played.Game == null) return false;
            foreach (var location in controller.BoardZone.GetLocations())
                if (Watches(location, played)) return true;
            return false;
        }

        // Identity, printed definition and turn all have to match: copies, transformed cards and later turns do not.
        private static bool Watches(BoardObject location, IPlayable played)
        {
            if (location == null || played == null || !Live(location) || played.Controller != location.Controller) return false;
            var state = location.Location;
            int turn = played.Game.Turn;
            for (int i = 0; i < state.ReopenCardIds.Count; i++)
                if (state.ReopenCardIds[i] == played.Id && state.ReopenTurns[i] == turn && state.ReopenAssets[i] == played.Card.AssetId)
                    return true;
            return false;
        }

        private static bool Live(BoardObject location) =>
            location.Zone == location.Controller.BoardZone && !location.ToBeDestroyed && location.Durability > 0 &&
            location.Game.IdEntityDic.TryGetValue(location.Id, out var registered) && ReferenceEquals(registered, location);

        private static void Forget(BoardObject location, IPlayable played)
        {
            var state = location.Location;
            int turn = played.Game.Turn;
            for (int i = state.ReopenCardIds.Count - 1; i >= 0; i--)
                if (state.ReopenCardIds[i] == played.Id && state.ReopenTurns[i] == turn && state.ReopenAssets[i] == played.Card.AssetId)
                {
                    state.ReopenCardIds.RemoveAt(i);
                    state.ReopenTurns.RemoveAt(i);
                    state.ReopenAssets.RemoveAt(i);
                }
        }

        private static void Prune(LocationState state, int turn)
        {
            for (int i = state.ReopenCardIds.Count - 1; i >= 0; i--)
                if (state.ReopenTurns[i] != turn)
                {
                    state.ReopenCardIds.RemoveAt(i);
                    state.ReopenTurns.RemoveAt(i);
                    state.ReopenAssets.RemoveAt(i);
                }
        }
    }
}
