using SabberStoneCore.Enums;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Private per-match state for the last SPACE (THE_GREAT_DARK_BEYOND) batch. All state lives in native entity
    /// tags in a dedicated block (39500-39699) so CloneExact / SaveSnapshot / LoadSnapshot keep it without new fields
    /// or discovered snapshot types; the block is filtered out of client-facing history snapshots by
    /// <see cref="SabberStoneCore.Kettle.PowerHistoryBuilder.SnapshotTags"/> like the other private rules blocks.
    /// </summary>
    public static class SpaceLastRules
    {
        // SC_013 Grunty: the four Murloc entity ids summoned by the resolving Battlecry, stored on the Grunty agent so a
        // target-choice suspension (and clone/snapshot) keeps pointing at the exact bodies. GruntyNext is the first slot
        // not yet considered and GruntyCurrent the attacker of the pending target choice.
        internal const int GruntyBase = 39500;                  // 39500..39503: summoned Murloc entity ids
        internal const GameTag GruntyNext = (GameTag)39504;     // Grunty: next slot to inspect
        internal const GameTag GruntyCurrent = (GameTag)39505;  // Grunty: attacker entity id of the pending choice

        // GDB_854 Uluu, the Everdrifter: 1 once the in-hand card has gained two random Choose One choices. Read by
        // Playable.ChooseOne so the entity acts as a Choose One card only after the roll (its card definition is not
        // printed with the CHOOSE_ONE tag); ChooseOnePlayables holds the two dynamically created option entities.
        internal const GameTag UluuChoices = (GameTag)39520;

        public static bool IsInternalTag(GameTag tag) => (int)tag >= 39500 && (int)tag < 39700;
    }
}
