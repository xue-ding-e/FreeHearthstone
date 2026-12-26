using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Rogue sample-deck support batch, from the pinned 37.2.0.258741 catalog:
    /// 军情七处的要挟 (SW_412, SI:7 Extortion), 简略情报 (SW_405, Sketchy Information),
    /// 锯齿骨刺 (REV_939, Serrated Bone Spike), 假面狂欢者 (REV_015, Masked Reveler) and
    /// 天灾幻术师 (RLK_217, Scourge Illusionist).
    ///
    /// 持枪要挟 (WW_411, Stick Up) is registered by <see cref="WildQuickdrawBatch"/> together with the shared
    /// Quickdraw play rule and the first implemented other-class Quickdraw cards its Discover pool offers.
    /// </summary>
    internal static class WildRogueBatch
    {
        private const int Stormwind = 1578;
        private const int Revendreth = 1691;
        private const int ReturnOfTheLichKing = 1776;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // [SW_412] 军情七处的要挟 (SI:7 Extortion) — 1-mana Rogue Rare spell, Tradeable.
            // Tradeable. Deal $3 damage to an undamaged character.
            register(64033, "SW_412", card =>
            {
                if (card.Name != "SI:7 Extortion" || card.Type != CardType.SPELL || card.Cost != 1 ||
                    card.Class != CardClass.ROGUE || card.Rarity != Rarity.RARE || (int)card.Set != Stormwind ||
                    card[GameTag.TRADEABLE] != 1 || card[GameTag.DECK_ACTION_COST] != 1)
                    throw new InvalidOperationException("Unexpected printed card: SW_412");
                // "Character" includes both heroes and minions, friendly or enemy; only an undamaged one
                // (Damage == 0) is a legal target. This is the same requirement pair as Seal Fate (DRG_247).
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_UNDAMAGED_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new DamageTask(3, EntityType.TARGET, spellDmg: true) };
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
            });

            // [SW_405] 简略情报 (Sketchy Information) — 4-mana Rogue Rare spell.
            // Draw a Deathrattle card that costs (4) or less. Trigger its Deathrattle.
            register(63955, "SW_405", card =>
            {
                if (card.Name != "Sketchy Information" || card.Type != CardType.SPELL || card.Cost != 4 ||
                    card.Class != CardClass.ROGUE || card.Rarity != Rarity.RARE || (int)card.Set != Stormwind)
                    throw new InvalidOperationException("Unexpected printed card: SW_405");
                card.Power = new Power { PowerTask = new CustomTask(SketchyInformation) };
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
            });

            // [REV_939] 锯齿骨刺 (Serrated Bone Spike) — 2-mana Rogue Rare spell.
            // Deal $3 damage to a minion. If it dies, your next card this turn costs (2) less.
            register(77557, "REV_939", card =>
            {
                if (card.Name != "Serrated Bone Spike" || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.ROGUE || card.Rarity != Rarity.RARE || (int)card.Set != Revendreth)
                    throw new InvalidOperationException("Unexpected printed card: REV_939");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(SerratedBoneSpike) };
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
            });

            // [REV_015] 假面狂欢者 (Masked Reveler) — 6-mana Neutral Common 4/4 minion, Rush, Deathrattle.
            // Deathrattle: Summon a 2/2 copy of another minion in your deck.
            register(79563, "REV_015", card =>
            {
                if (card.Name != "Masked Reveler" || card.Type != CardType.MINION || card.Cost != 6 ||
                    card.ATK != 4 || card.Health != 4 || card.Class != CardClass.NEUTRAL ||
                    card.Rarity != Rarity.COMMON || (int)card.Set != Revendreth || card.Races.Count != 0 ||
                    !card.Rush || card[GameTag.DEATHRATTLE] != 1)
                    throw new InvalidOperationException("Unexpected printed minion: REV_015");
                card.Power = new Power { DeathrattleTask = new CustomTask(MaskedReveler) };
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
            });

            // [RLK_217] 天灾幻术师 (Scourge Illusionist) — 4-mana Rogue Epic 4/4 Undead minion, Deathrattle.
            // Deathrattle: Add a 4/4 copy of another Deathrattle minion in your deck to your hand.
            // It costs (4) less.
            register(84385, "RLK_217", card =>
            {
                if (card.Name != "Scourge Illusionist" || card.Type != CardType.MINION || card.Cost != 4 ||
                    card.ATK != 4 || card.Health != 4 || card.Class != CardClass.ROGUE ||
                    card.Rarity != Rarity.EPIC || (int)card.Set != ReturnOfTheLichKing ||
                    !card.IsRace(Race.UNDEAD) || card.Races.Count != 1 || card[GameTag.DEATHRATTLE] != 1)
                    throw new InvalidOperationException("Unexpected printed minion: RLK_217");
                card.Power = new Power { DeathrattleTask = new CustomTask(ScourgeIllusionist) };
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
            });

            // WW_411 持枪要挟 (Stick Up) lives in WildQuickdrawBatch with the Quickdraw rule and its Discover pool.
        }

        // ---------------------------------------------------------------- SW_405

        // "Draw a Deathrattle card that costs (4) or less. Trigger its Deathrattle."
        // "Card" is not restricted to minions: every deck card with a Deathrattle (minion, weapon or
        // location, printed or granted) is eligible. "Costs (4) or less" is the card's current Cost in
        // the deck, so a reduced five-cost card qualifies and an increased four-cost card does not.
        // The chosen card is drawn through the normal draw pipeline (draw triggers and overdraw burn
        // included); its Deathrattle still resolves when the hand overflow burns it, matching Nine Lives.
        private static void SketchyInformation(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            IPlayable[] candidates = controller.DeckZone.Where(card => card.HasDeathrattle && card.Cost <= 4).ToArray();
            if (candidates.Length == 0) return;
            IPlayable chosen;
            if (candidates.Length == 1) chosen = candidates[0];
            else
            {
                game.OnRandomHappened(true);
                chosen = candidates[game.Random.Next(candidates.Length)];
            }

            IPlayable drawn = Generic.Draw(controller, chosen);
            if (drawn == null || !drawn.HasDeathrattle) return;

            // Printed (or instance-tag) Deathrattle first; attached Deathrattles follow, as in
            // ActivateDeathrattleTask. fromDeath: false marks this as a triggered Deathrattle, not a death.
            drawn.ActivateTask(PowerActivation.DEATHRATTLE, fromDeath: false);
            if (drawn.AppliedEnchantments == null) return;
            foreach (Enchantment enchantment in drawn.AppliedEnchantments.ToArray())
                if (enchantment.Power?.DeathrattleTask != null)
                    game.TaskQueue.Enqueue(enchantment.Power.DeathrattleTask, enchantment.Target.Controller,
                        enchantment.Target, enchantment, triggerKeyword: (int)GameTag.DEATHRATTLE);
        }

        // ---------------------------------------------------------------- REV_939

        // "Deal $3 damage to a minion. If it dies, your next card this turn costs (2) less."
        // Spell Damage applies to the damage through DamageTask(spellDmg: true). The discount is a
        // controller-scoped one-use CostRules rule (the same mechanism as Nature Studies): it applies to
        // the next card the controller plays this turn and is consumed by that payment, expires at the
        // end of the turn, and is not consumed by trading, preparing or a Hero Power.
        private static void SerratedBoneSpike(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            if (!(target is Minion victim) || victim.Zone?.Type != Zone.PLAY) return;
            new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            // Lethal damage marks the victim before the death phase; a Divine Shield or a surviving target
            // leaves IsDead false, so only a minion that dies to this damage grants the discount.
            if (victim.IsDead || victim.ToBeDestroyed)
                CostRules.AddNextCardRule(controller, reduction: 2, expiryTurn: game.Turn);
        }

        // ---------------------------------------------------------------- REV_015

        // "Deathrattle: Summon a 2/2 copy of another minion in your deck."
        // "Another" is relative to this entity, not the printed Masked Reveler: a second copy in the deck
        // is a different minion and can be chosen (the same distinction as the retail 26.4 Masked Reveler
        // fix). Any other minion in the deck is eligible regardless of its printed Cost, and the source
        // card stays in the deck; the summoned copy keeps text, keywords and minion types but has 2/2 stats.
        private static void MaskedReveler(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            if (controller.BoardZone.IsFull) return;
            Minion[] candidates = controller.DeckZone.OfType<Minion>()
                .Where(minion => source == null || minion.Id != source.Id).ToArray();
            if (candidates.Length == 0) return;
            Minion chosen;
            if (candidates.Length == 1) chosen = candidates[0];
            else
            {
                game.OnRandomHappened(true);
                chosen = candidates[game.Random.Next(candidates.Length)];
            }

            Generic.Copy(controller, source, chosen, Zone.PLAY, initialize: copy =>
            {
                if (!(copy is Minion copyMinion)) return;
                copyMinion.AttackDamage = 2;
                copyMinion.BaseHealth = 2;
            });
        }

        // ---------------------------------------------------------------- RLK_217

        // "Deathrattle: Add a 4/4 copy of another Deathrattle minion in your deck to your hand.
        // It costs (4) less."
        // Only minions (Scourge Illusionist was hotfixed to minions in 25.4); a Deathrattle weapon or
        // location is never offered. The source entity is not in the deck while its Deathrattle resolves,
        // and the explicit Id check keeps "another" entity-relative if a card ever triggers this from deck.
        // The copy stays in the deck's owner's hand with text, keywords and types preserved but 4/4 stats,
        // and gets a persistent -4 Cost modifier floored at 0. Hand overflow burns the copy normally.
        private static void ScourgeIllusionist(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            Minion[] candidates = controller.DeckZone.OfType<Minion>()
                .Where(minion => minion.HasDeathrattle && (source == null || minion.Id != source.Id)).ToArray();
            if (candidates.Length == 0) return;
            Minion chosen;
            if (candidates.Length == 1) chosen = candidates[0];
            else
            {
                game.OnRandomHappened(true);
                chosen = candidates[game.Random.Next(candidates.Length)];
            }

            Generic.Copy(controller, source, chosen, Zone.HAND, initialize: copy =>
            {
                if (copy is Minion copyMinion)
                {
                    copyMinion.AttackDamage = 4;
                    copyMinion.BaseHealth = 4;
                }
                if (copy is Playable playable)
                    CostRules.AddModifier(playable, EffectOperator.SUB, 4);
            });
        }
    }
}
