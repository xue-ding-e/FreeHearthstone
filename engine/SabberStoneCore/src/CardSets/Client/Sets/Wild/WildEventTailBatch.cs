using System;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Tail cards of the 37.2 event batch.
    ///
    /// WON_143 永恒融合怪 (Infinite Amalgam, dbf 102689) — 4-mana Neutral Epic 2/4 All-type minion in the WONDERS
    /// (Caverns of Time, set 1898) Wild release. Official zhCN text:
    /// "激励，暴怒，法术迸发，荣誉消灭，超杀：随机召唤一个法力值消耗为（1）的随从。"
    /// Official enUS text: "Inspire, Frenzy, Spellburst, Honorable Kill, and Overkill: Summon a random 1-Cost minion."
    /// Each of the five keyword effects is an independent listener that resolves the same action: summon one random
    /// 1-Cost minion through the shared match summon pool (ComplexTask.SummonRandomMinion(GameTag.COST, 1)).
    ///   * Inspire: the existing TriggerType.INSPIRE rule; one trigger per hero-power use on the controller's turn.
    ///   * Frenzy: the shared one-shot WildBarrensBatch.Frenzy rule (only after surviving positive damage; spent once).
    ///   * Spellburst: the shared SpellburstRules.AfterSpell rule (once after the controller casts a spell; spends
    ///     SPELLBURST and removes the listener; a board copy of a spent minion stays spent, a fresh summon is live).
    ///   * Honorable Kill: a SELF DEAL_DAMAGE listener. Official rule (hearthstone.wiki.gg/wiki/Honorable_Kill):
    ///     "Honorable Kill triggers when a minion or spell deals exact damage required to kill a character, during
    ///     the owner's turn." Exact lethal means the victim is dead with remaining Health 0 (Overkill leaves negative
    ///     Health, underkill positive Health, Divine Shield absorbs the packet without damage, and reducing a hero
    ///     to 0 counts). Like Overkill it can hit either side and a hero: friendly exact kills (Keen Reflex / hero
    ///     power wiping own tokens) and lethal on the enemy hero both trigger on the source controller's turn.
    ///   * Overkill: the existing Power.OverkillTask hook in Character.TakeDamage (source controller's turn, victim
    ///     left at negative Health; works for a minion attacking or defending, friendly or enemy, and a hero). The
    ///     shared Overkill hook reads Minion.HasOverkill, which now respects Silence (silence clears the keyword).
    ///
    /// BE_EVENT_104 最初的被腐蚀者 (The First Corrupted, dbf 132666) and BE_EVENT_105 堕落的霍鲁萨斯 (Fallen Horusath,
    /// dbf 132665) intentionally stay unregistered: no reusable corrupted-card pool / Yogg-Saron Wheel of Fate
    /// implementation exists in the engine yet. See WildEventCards for the collection-only event registration.
    /// </summary>
    internal static class WildEventTailBatch
    {
        private const int Wonders = 1898;

        private static void Require(bool condition, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + " for WON_143");
        }

        /// <summary>
        /// Official Honorable Kill: exact lethal damage to a character (minion or hero) during the source controller's
        /// turn. The event is raised by Character.TakeDamage for the dealer with the resolved packet number and victim;
        /// the victim is still on its board when a killing packet lands, so a minion in the graveyard is a later
        /// repeat/corpse hit and does not count again.
        /// </summary>
        private static readonly SelfCondition HonorableKill = new SelfCondition(p =>
        {
            Game game = p.Game;
            EventMetaData hit = game?.CurrentEventData;
            if (game == null || hit == null || hit.EventNumber <= 0 || !ReferenceEquals(hit.EventSource, p)) return false;
            if (p.Controller == null || p.Controller != game.CurrentPlayer) return false;
            if (!(hit.EventTarget is ICharacter victim) || victim.Health != 0 || !victim.IsDead) return false;
            // A repeat cast can land on a corpse in the graveyard; that is not a fresh exact-lethal kill.
            return !(victim is Minion m) || m.Zone == m.Controller.BoardZone;
        });

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            register(102689, "WON_143", card =>
            {
                Require(card.Id == "WON_143" && card.AssetId == 102689, "identity");
                Require(card.Name == "Infinite Amalgam", "name");
                Require(card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL, "type/class");
                Require(card.Set == (CardSet)Wonders, "set");
                Require(card.Rarity == Rarity.EPIC && card.Collectible, "rarity/collectible");
                Require(card.Cost == 4 && card.ATK == 2 && card.Health == 4, "stats");
                Require(card.IsRace(Race.ALL) && card[GameTag.CARDRACE] == (int)Race.ALL, "race");
                Require(card.Overkill && card[GameTag.INSPIRE] == 1 && card[GameTag.SPELLBURST] == 1
                    && card[GameTag.FRENZY] == 1 && card[GameTag.HONORABLE_KILL] == 1,
                    "keyword tags (Inspire, Frenzy, Spellburst, Honorable Kill, Overkill)");

                ISimpleTask SummonRandomOneCost() => ComplexTask.SummonRandomMinion(GameTag.COST, 1);

                card.Power = new Power
                {
                    // Overkill: the shared Character.TakeDamage hook runs Power.OverkillTask (controller's turn, excess
                    // lethal leaving Health < 0). Minion.HasOverkill is silence-aware, so Silence removes it too.
                    OverkillTask = SummonRandomOneCost(),
                    Trigger = new MultiTrigger(
                        // Inspire: each use of the controller's hero power on their turn fires once (not one-shot).
                        new Trigger(TriggerType.INSPIRE)
                        {
                            SingleTask = SummonRandomOneCost()
                        },
                        // Frenzy: shared one-shot after surviving positive damage; lethal/Divine Shield/zero damage do not arm it.
                        WildBarrensBatch.Frenzy(SummonRandomOneCost()),
                        // Spellburst: shared one-shot after the controller casts a spell; spends the SPELLBURST keyword tag.
                        SpellburstRules.AfterSpell(SummonRandomOneCost()),
                        // Honorable Kill: exact lethal damage on the controller's turn, to a minion or hero, either side.
                        new Trigger(TriggerType.DEAL_DAMAGE)
                        {
                            TriggerSource = TriggerSource.SELF,
                            Condition = HonorableKill,
                            SingleTask = SummonRandomOneCost()
                        })
                };
                card.ExcludeFromLegacyRandomPools = true;
                card.Implemented = true;
            });
        }
    }
}
