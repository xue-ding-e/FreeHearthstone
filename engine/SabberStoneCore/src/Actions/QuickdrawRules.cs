using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Quickdraw (Showdown in the Badlands), from the official rule: "A bonus if this entered your hand this turn."
    /// The bonus applies when the card is played from hand on the same turn it entered its controller's hand, whether it
    /// was drawn, generated or Discovered, returned to hand, or stolen/replaced into the hand. Opening-hand cards were
    /// dealt before gameplay and never qualify; mulligan replacements count for the first player on turn 1 (the
    /// replacements are dealt during turn 1) and therefore never qualify for the second player, whose first turn is 2.
    /// A card that was held across a turn loses the bonus, and only playing the card triggers it (trading does not).
    ///
    /// Tracking is one engine-private tag on the hand entity itself: the global turn in which that entity last entered
    /// a hand. It is written only for cards carrying the printed QUICKDRAW tag (2905), only while the entity is live in
    /// a hand entry, and is deliberately not published to PowerHistory. A generated copy starts with fresh NativeTags,
    /// so it qualifies only when it itself enters a hand; bouncing resets the entity and re-entering marks the new turn.
    /// HsSim.Canonical.State/RecordedState exclude this private tag so existing canonical bytes and replay fingerprints
    /// are unchanged (the observable behavior is already represented by COST tags and board/hand state).
    /// </summary>
    public static class QuickdrawRules
    {
        /// <summary>Official GameTag QUICKDRAW (2905). Wild West cards carry it on the printed definition.</summary>
        public const int QuickdrawTagId = 2905;

        /// <summary>Engine-private hand-entry turn. Never published to PowerHistory; excluded from canonical state.</summary>
        public const GameTag EnteredHandTurn = (GameTag)34860;

        /// <summary>True when the definition itself carries the Quickdraw play keyword.</summary>
        public static bool IsQuickdrawCard(Card card) => card != null && card[(GameTag)QuickdrawTagId] == 1;

        /// <summary>The global turn in which this entity last entered a hand, or 0 when it never qualified.</summary>
        public static int EnteredHandOn(IPlayable card) =>
            card != null && card.NativeTags.TryGetValue(EnteredHandTurn, out int turn) ? turn : 0;

        /// <summary>
        /// Whether <paramref name="card"/> currently has Quickdraw active: it carries the keyword and its latest hand
        /// entry happened during the current global turn. This stays true while the card is being played from hand
        /// (the spell or minion has already left the hand when its effect resolves) because the marker is not cleared
        /// on hand exit; it only stops matching once the turn changes.
        /// </summary>
        public static bool IsActive(IPlayable card)
        {
            if (card == null || card.Game == null || !IsQuickdrawCard(card.Card)) return false;
            return card.NativeTags.TryGetValue(EnteredHandTurn, out int turn) && turn == card.Game.Turn;
        }

        /// <summary>
        /// Records a hand entry for <paramref name="card"/>. Called from <see cref="Model.Zones.HandZone"/> when an
        /// entity actually enters a hand. Opening deals (BEGIN_DRAW) and staged opening hands/start-of-game additions
        /// (MAIN_BEGIN) are not "this turn" entries; mulligan replacements (BEGIN_MULLIGAN) and every gameplay phase
        /// from MAIN_READY onward are. Non-Quickdraw cards never receive the tag.
        /// </summary>
        internal static void OnHandEntered(IPlayable card)
        {
            if (card == null || card.Game == null) return;
            if (!IsQuickdrawCard(card.Card))
            {
                card.NativeTags.Remove(EnteredHandTurn);
                return;
            }
            Step step = card.Game.Step;
            bool enteredDuringPlay = step == Step.BEGIN_MULLIGAN || step >= Step.MAIN_READY;
            if (enteredDuringPlay)
                card.NativeTags[EnteredHandTurn] = card.Game.Turn;
            else
                card.NativeTags.Remove(EnteredHandTurn);
        }

        /// <summary>
        /// The Discover pool of 持枪要挟 (WW_411): collectible, implemented, Wild-admitted cards carrying the Quickdraw
        /// keyword that belong to a class other than Rogue (neutral cards are excluded - the 37.2 game data keeps them
        /// out of this pool). Built from the loaded catalog each call, so implementing another other-class Quickdraw
        /// card adds it automatically; unimplemented cards are never offered because they cannot be played.
        /// </summary>
        public static Card[] OtherClassQuickdrawPool()
        {
            return Cards.All
                .Where(card => card != null && card.Collectible && card.Implemented
                    && card[(GameTag)QuickdrawTagId] == 1
                    && card.Class != CardClass.ROGUE && card.Class != CardClass.NEUTRAL && card.Class != CardClass.INVALID
                    && WildCatalog.IsConstructed(card.Id))
                .GroupBy(card => card.Id, StringComparer.Ordinal)
                .Select(group => group.First())
                .OrderBy(card => card.AssetId)
                .ToArray();
        }
    }
}
