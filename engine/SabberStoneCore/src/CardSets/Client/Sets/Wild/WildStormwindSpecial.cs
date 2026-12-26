using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// The remaining Stormwind card needed by Illidan's Gift (GIFT_08): [SW_040] Fel Barrage.
    /// Deal 2 damage twice to the lowest-Health enemy (ties are chosen at random; enemy hero included).
    /// Each hit resolves separately so the second hit re-evaluates the living enemies after the first.
    /// </summary>
    internal static class WildStormwindSpecial
    {
        internal const int FelBarrageDbfId = 64393;
        internal const string FelBarrageId = "SW_040";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            register(FelBarrageDbfId, FelBarrageId, card =>
            {
                if (card.Name != "Fel Barrage" || card.AssetId != FelBarrageDbfId || card.Type != CardType.SPELL ||
                    card.Cost != 2 || card.Class != CardClass.DEMONHUNTER || (int)card.Set != 1578 || !card.Collectible)
                    throw new InvalidOperationException("Unexpected printed card: SW_040");
                card.Power = new Power
                {
                    // SplitHits.Inline runs the recipe twice inside one activation. Damage is queued through
                    // EffectContext (spellDamage: true) so Spell Damage applies to each separate 2-damage hit,
                    // while death processing is deferred to the normal spell resolution after the burst.
                    PowerTask = SplitHits.Inline(2, new CustomTask((g, c, s, t, stack) =>
                    {
                        var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.Untouchable).Cast<ICharacter>()
                            .Append(c.Opponent.Hero).Where(e => !e.ToBeDestroyed && e.Health > 0).ToArray();
                        if (enemies.Length == 0) return;
                        int lowest = enemies.Min(e => e.Health);
                        var target = enemies.Where(e => e.Health == lowest).ToArray().Choose(g.Random);
                        new EffectContext(g, c.Id, s.Id, stack: stack).Damage(target.Id, 2, spellDamage: true);
                    }), deathProcessing: false)
                };
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
            });
        }
    }
}
