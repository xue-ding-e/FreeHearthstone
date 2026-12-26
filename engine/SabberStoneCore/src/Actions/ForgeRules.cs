using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Forge (TITANS), from the official card data: dragging a Forge card from hand to the deck slot spends
    /// Mana (always 2; the printed DECK_ACTION_COST tag) and transforms the card in place into its forged
    /// definition (FORGES_INTO). Forging is not playing the card: it stays in the same hand slot, is never
    /// shuffled into the deck and keeps its in-hand enchantments.
    ///
    /// Every rule is read from the pinned card tags instead of a card-id list. A card can be forged while it
    /// has FORGE=1 and FORGES_INTO names a loaded definition. A normal forged token loses FORGE and FORGES_INTO
    /// (and carries FORGED=1), so it cannot be forged again; Storm Giant's token (TTN_724t) keeps FORGE=1 and
    /// FORGES_INTO=itself, which is the printed "Can be Forged endlessly" exception.
    /// </summary>
    public static class ForgeRules
    {
        /// <summary>Official Forge cost: (2) Mana. Used when the printed DECK_ACTION_COST tag is absent.</summary>
        public const int DefaultManaCost = 2;

        /// <summary>The Mana a Forge action charges: the printed DECK_ACTION_COST (2 on every Forge card), else 2.</summary>
        public static int ManaCost(IPlayable source) =>
            source != null && source.Card.Tags.TryGetValue(GameTag.DECK_ACTION_COST, out int cost) && cost > 0
                ? cost : DefaultManaCost;

        /// <summary>The forged definition a card turns into, or null when the card is not forgeable right now.</summary>
        public static Card ForgedCard(IPlayable source)
        {
            if (source == null || source.Game == null) return null;
            if (source[GameTag.FORGE] != 1) return null;
            int dbf = source[GameTag.FORGES_INTO];
            return dbf > 0 ? Cards.FromAssetId(dbf) : null;
        }

        /// <summary>
        /// Whether <paramref name="source"/> is a legal Forge action for <paramref name="controller"/> right now.
        /// Forging is only available to the current player in the main action step, with no pending choice, for a
        /// card in their own hand, while they can pay the Forge cost. There is no once-per-turn limit.
        /// </summary>
        public static bool CanForge(Controller controller, IPlayable source)
        {
            if (controller == null || source == null) return false;
            Game game = controller.Game;
            if (game == null || game.State != State.RUNNING || game.Step != Step.MAIN_ACTION
                || controller.Choice != null || game.CurrentPlayer != controller) return false;
            if (source.Game != game || source.Controller != controller || source.Zone != controller.HandZone
                || !controller.HandZone.Contains(source)) return false;
            if (ForgedCard(source) == null) return false;
            int cost = ManaCost(source);
            return cost >= 0 && controller.RemainingMana >= cost;
        }

        /// <summary>
        /// Transforms <paramref name="source"/> into its forged definition in place. The caller has already
        /// validated the action and paid the Mana. Enchantments, the hand slot and the entity id are retained;
        /// the returned playable is the transformed card (a different CLR object only for a cross-type forge).
        /// </summary>
        public static IPlayable Forge(IPlayable source)
        {
            if (source == null) return null;
            Controller controller = source.Controller;
            Card forged = ForgedCard(source);
            if (forged == null) return null;

            // The same-type hand transform keeps AppliedEnchantments itself. A cross-type change builds a new
            // playable, so carry the retained attachments across explicitly (as the other held transform does).
            var retained = source.AppliedEnchantments?.ToList();
            var attachments = retained?.ToArray() ?? Array.Empty<Enchantment>();
            IPlayable result = Generic.ChangeEntityBlock(controller, source, forged, false);
            if (!ReferenceEquals(result, source))
            {
                result.AppliedEnchantments = retained ?? new List<Enchantment>();
                foreach (Enchantment attachment in attachments) attachment.RebindCardStateTarget(result);
            }
            // A retained-enchantment transform keeps the old minion stats unless the new printed base is
            // rebased; the old attachments' stat effects are then re-applied on top of the new base.
            if (forged.Type == CardType.MINION && result is Minion minion)
            {
                result.NativeTags.Remove(GameTag.ATK);
                result.NativeTags.Remove(GameTag.HEALTH);
                minion.AttackDamage = forged.ATK;
                minion.BaseHealth = forged.Health;
                foreach (Enchantment attachment in attachments)
                {
                    var enchant = attachment.Card.Power?.Enchant;
                    if (enchant == null) continue;
                    for (int i = 0; i < enchant.Effects.Length; i++)
                    {
                        var effect = enchant.Effects[i];
                        if (effect.Tag != GameTag.ATK && effect.Tag != GameTag.HEALTH) continue;
                        if (enchant.UseScriptTag && i < 2)
                            effect = effect.ChangeValue(i == 1 && attachment.ScriptTag2 >= 0 ? attachment.ScriptTag2 : attachment.ScriptTag1);
                        effect.ApplyTo(result);
                    }
                }
            }

            SyncHistory(result);
            // TITANS payoffs that watch the controller forge a card (TTN_729 Melted Maker) listen on this notification.
            WildEffectHooks.CardForged?.Invoke(result);
            return result;
        }

        /// <summary>
        /// ChangeEntity publishes the new definition's printed COST in its tag delta, and its stat delta before
        /// minion enchantments are rebased. Publish the final effective Cost and stats on the same
        /// CHANGE_ENTITY entry instead, including after the post-action aura/death refresh.
        /// </summary>
        public static void SyncHistory(IPlayable result)
        {
            if (result == null || result.Game?.History != true) return;
            PowerHistoryChangeEntity change = result.Game.PowerHistory.Last
                .OfType<PowerHistoryChangeEntity>().LastOrDefault(entry => entry.Entity.Id == result.Id);
            if (change == null) return;
            change.Entity.Tags[GameTag.COST] = result.Cost;
            if (result is Minion changedMinion)
            {
                change.Entity.Tags[GameTag.ATK] = changedMinion.AttackDamage;
                change.Entity.Tags[GameTag.HEALTH] = changedMinion.BaseHealth;
            }
            change.Entity.Tags[GameTag.FORGE] = result[GameTag.FORGE];
            change.Entity.Tags[GameTag.FORGED] = result[GameTag.FORGED];
            change.Entity.Tags[GameTag.FORGES_INTO] = result[GameTag.FORGES_INTO];
            change.Entity.Tags[GameTag.DECK_ACTION_COST] = result[GameTag.DECK_ACTION_COST];
        }
    }
}
