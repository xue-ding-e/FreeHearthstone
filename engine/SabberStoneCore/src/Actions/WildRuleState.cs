using SabberStoneCore.Enums;

namespace SabberStoneCore.Actions
{
    /// <summary>Server and snapshot state only. Never project these tags to either player.</summary>
    public static class WildRuleState
    {
        public static bool IsInternalTag(GameTag tag) => (int)tag >= 40000 && (int)tag < 46000
            || SpaceFinalRules.IsInternalTag(tag) || SpaceLastRules.IsInternalTag(tag);
    }
}
