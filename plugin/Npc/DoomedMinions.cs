using System;
using System.Collections.Concurrent;
using System.Linq;
using SabberStoneCore.Model.Entities;

// doomed-minions: a minion that carries a delayed self-destroy (Nightmare, Corruption, Power Overwhelming, ...).
// Only use public definitions and attachments in the fair view. Look for an unconditional turn trigger
// that destroys its own minion or its enchantment target. Silence removes attachments and printed triggers.
internal static class DoomedMinions
{
#if ENGINE_SOURCE
    private static readonly ConcurrentDictionary<string, bool> definitions = new ConcurrentDictionary<string, bool>(StringComparer.Ordinal);
    private static readonly Func<string, bool> describe = id => {
        try { return Dooms(SabberStoneCore.Model.Cards.FromId(id).Power?.Trigger, true); } catch (Exception) { return false; }
    };

    private static readonly System.Reflection.PropertyInfo targetType = typeof(SabberStoneCore.Tasks.SimpleTasks.DestroyTask)
        .GetProperty("TargetType", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
    // A printed trigger that unconditionally destroys, on a turn boundary, the enchanted minion (onTarget) or the minion
    // carrying the trigger itself (!onTarget). Conditional or compound tasks stay unknown, so they are not doomed.
    internal static bool Dooms(SabberStoneCore.Triggers.Trigger trigger, bool onTarget)
    {
        var multi = trigger as SabberStoneCore.Triggers.MultiTrigger;
        if (multi != null) return multi.Any(t => Dooms(t, onTarget));
        if (trigger == null || trigger.Type != SabberStoneCore.Enums.TriggerType.TURN_START && trigger.Type != SabberStoneCore.Enums.TriggerType.TURN_END
            || trigger.Condition != null || trigger.OwnerCondition != null) return false;
        var destroy = trigger.SingleTask as SabberStoneCore.Tasks.SimpleTasks.DestroyTask;
        if (destroy == null || targetType == null) return false;
        var kind = (SabberStoneCore.Tasks.SimpleTasks.EntityType)targetType.GetValue(destroy);
        // An enchantment is its own SOURCE, so SOURCE there would remove only the attachment; the enchanted minion is TARGET.
        return kind == (onTarget ? SabberStoneCore.Tasks.SimpleTasks.EntityType.TARGET : SabberStoneCore.Tasks.SimpleTasks.EntityType.SOURCE);
    }
    internal static bool EnchantmentDooms(string enchantmentCardId) => enchantmentCardId != null && definitions.GetOrAdd(enchantmentCardId, describe);
    // Caller guarantees a minion on a board.
    internal static bool Of(Minion minion)
    {
        var attached = minion.AppliedEnchantments;
        if (attached != null)
            for (int i = 0; i < attached.Count; i++) {
                var effect = attached[i];
                if (effect.ActivatedTrigger != null && EnchantmentDooms(effect.Card.Id)
                    && effect.ActivatedTrigger.SingleTask == effect.Card.Power?.Trigger?.SingleTask) return true;
            }
        return !minion.IsSilenced && Dooms(minion.Card.Power?.Trigger, false);
    }
#else
    internal static bool Of(Minion minion) => false;
#endif
}
