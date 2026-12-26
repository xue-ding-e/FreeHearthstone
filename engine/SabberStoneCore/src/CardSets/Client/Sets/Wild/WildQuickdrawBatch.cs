using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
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
    /// Quickdraw batch from the Wild West (Showdown in the Badlands) 37.2 catalog: the shared Quickdraw play rule
    /// plus 持枪要挟 (WW_411, Stick Up) and the first implemented other-class Quickdraw cards its Discover pool needs:
    /// 脱水 (WW_325, Dehydrate), 不许乱动 (WW_365, Lay Down the Law), 热浪来袭 (WW_377, Heat Wave),
    /// 袋底藏沙 (WW_403, Pocket Sand) and 补水 (WW_823, Rehydrate).
    ///
    /// Quickdraw is answered by <see cref="QuickdrawRules"/>: the card's bonus is active exactly when the entity
    /// entered its controller's hand during the current turn (drawn, generated/Discovered, returned, stolen/replaced),
    /// never from an opening hand; mulligan replacements count for the first player on turn 1.
    /// </summary>
    internal static class WildQuickdrawBatch
    {
        private const int WildWest = 1892;

        internal const string StickUpId = "WW_411";
        internal const string DehydrateId = "WW_325";
        internal const string LayDownTheLawId = "WW_365";
        internal const string JusticeDispensedId = "WW_365e";
        internal const string HeatWaveId = "WW_377";
        internal const string PocketSandId = "WW_403";
        internal const string RehydrateId = "WW_823";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // [WW_411] 持枪要挟 (Stick Up) — 1-mana Rogue Common spell.
            // Discover a Quickdraw card from another class.
            register(100936, StickUpId, card =>
            {
                if (card.Name != "Stick Up" || card.AssetId != 100936 || card.Type != CardType.SPELL || card.Cost != 1 ||
                    card.Class != CardClass.ROGUE || card.Rarity != Rarity.COMMON || (int)card.Set != WildWest ||
                    !card.Collectible || card[GameTag.DISCOVER] != 1 || card[GameTag.USE_DISCOVER_VISUALS] != 1 ||
                    card[(GameTag)QuickdrawRules.QuickdrawTagId] != 0 || card[GameTag.SPELL_SCHOOL] != 0 ||
                    !card.RefTags.TryGetValue((GameTag)QuickdrawRules.QuickdrawTagId, out int quickdrawRef) || quickdrawRef != 1)
                    throw new InvalidOperationException("Unexpected printed card: WW_411");
                card.Power = new Power { PowerTask = new CustomTask(StickUp) };
                Ready(card);
            });

            // [WW_325] 脱水 (Dehydrate) — 3-mana Shaman Common spell, Lifesteal, Quickdraw.
            // Lifesteal. Deal $4 damage to a minion. Quickdraw: Costs (1).
            register(100015, DehydrateId, card =>
            {
                if (card.Name != "Dehydrate" || card.AssetId != 100015 || card.Type != CardType.SPELL || card.Cost != 3 ||
                    card.Class != CardClass.SHAMAN || card.Rarity != Rarity.COMMON || (int)card.Set != WildWest ||
                    !card.Collectible || card[GameTag.LIFESTEAL] != 1 ||
                    card[(GameTag)QuickdrawRules.QuickdrawTagId] != 1 || card[GameTag.SPELL_SCHOOL] != 0)
                    throw new InvalidOperationException("Unexpected printed card: WW_325");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    // In hand, the adaptive cost sets the card to (1) exactly while Quickdraw is active (entered hand
                    // this turn). Reading Cost after a draw is exact because hand entry starts a fresh CostManager;
                    // the end/start-of-turn AuraUpdate re-evaluates the cached cost when the turn changes, and the
                    // played-card CostManager is rebuilt on the next hand entry.
                    Aura = new AdaptiveCostEffect(p => 1, EffectOperator.SET, new SelfCondition(QuickdrawRules.IsActive)),
                    PowerTask = new DamageTask(4, EntityType.TARGET, spellDmg: true)
                };
                Ready(card);
            });

            // [WW_365] 不许乱动 (Lay Down the Law) — 2-mana Paladin Rare Holy spell, Tradeable, Quickdraw.
            // Tradeable. Set a minion's Attack and Health to 1. Quickdraw: Then deal $1 damage to it.
            register(101142, LayDownTheLawId, card =>
            {
                if (card.Name != "Lay Down the Law" || card.AssetId != 101142 || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.PALADIN || card.Rarity != Rarity.RARE || (int)card.Set != WildWest ||
                    !card.Collectible || card[GameTag.SPELL_SCHOOL] != 5 || card[GameTag.TRADEABLE] != 1 ||
                    card[GameTag.DECK_ACTION_COST] != 1 || card[(GameTag)QuickdrawRules.QuickdrawTagId] != 1)
                    throw new InvalidOperationException("Unexpected printed card: WW_365");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(LayDownTheLaw) };
                Ready(card);
            });

            // [WW_365e] Justice Dispensed — official enchantment token for WW_365: stats become 1/1.
            register(104990, JusticeDispensedId, card =>
            {
                if (card.Name != "Justice Dispensed" || card.AssetId != 104990 || card.Type != CardType.ENCHANTMENT ||
                    card.Class != CardClass.PALADIN || (int)card.Set != WildWest || card.Collectible || card.Rarity != Rarity.INVALID)
                    throw new InvalidOperationException("Unexpected printed card: WW_365e");
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(1), Effects.SetMaxHealth(1)) };
                Ready(card);
            });

            // [WW_377] 热浪来袭 (Heat Wave) — 2-mana Mage Rare Fire spell, Quickdraw.
            // Deal $2 damage to an enemy minion and its neighbors. Quickdraw: To all enemies instead.
            register(101462, HeatWaveId, card =>
            {
                if (card.Name != "Heat Wave" || card.AssetId != 101462 || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.MAGE || card.Rarity != Rarity.RARE || (int)card.Set != WildWest ||
                    !card.Collectible || card[GameTag.SPELL_SCHOOL] != 2 ||
                    card[(GameTag)QuickdrawRules.QuickdrawTagId] != 1)
                    throw new InvalidOperationException("Unexpected printed card: WW_377");
                // The base mode targets an enemy minion; the Quickdraw mode hits all enemies and needs no target.
                // REQ_TARGET_IF_AVAILABLE keeps a target mandatory whenever a legal enemy minion exists in the base
                // mode (the same conditional all-enemies shape as CATA_557 Sylvanas's Triumph), while an empty or
                // untargetable enemy board still permits the base mode to be played and fizzle. The source-targeting
                // predicate is per entity: with Quickdraw active every target is filtered out, so the only legal play
                // is the untargeted all-enemies mode even when enemy minions are present.
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.SourceTargetingPredicate = (source, target) => !QuickdrawRules.IsActive(source);
                card.Power = new Power { PowerTask = new CustomTask(HeatWave) };
                Ready(card);
            });

            // [WW_403] 袋底藏沙 (Pocket Sand) — 2-mana Demon Hunter Common spell, Quickdraw.
            // Deal $3 damage. Quickdraw: Your opponent's next card costs (1) more.
            register(100359, PocketSandId, card =>
            {
                if (card.Name != "Pocket Sand" || card.AssetId != 100359 || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.DEMONHUNTER || card.Rarity != Rarity.COMMON || (int)card.Set != WildWest ||
                    !card.Collectible || card[GameTag.SPELL_SCHOOL] != 0 ||
                    card[(GameTag)QuickdrawRules.QuickdrawTagId] != 1)
                    throw new InvalidOperationException("Unexpected printed card: WW_403");
                // "Deal $3 damage." with no restriction targets any character, like Fireball.
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(PocketSand) };
                Ready(card);
            });

            // [WW_823] 补水 (Rehydrate) — 2-mana Druid Common Nature spell, Quickdraw.
            // Restore #7 Health. Quickdraw: Refresh 2 Mana Crystals.
            register(101054, RehydrateId, card =>
            {
                if (card.Name != "Rehydrate" || card.AssetId != 101054 || card.Type != CardType.SPELL || card.Cost != 2 ||
                    card.Class != CardClass.DRUID || card.Rarity != Rarity.COMMON || (int)card.Set != WildWest ||
                    !card.Collectible || card[GameTag.SPELL_SCHOOL] != 4 ||
                    card[(GameTag)QuickdrawRules.QuickdrawTagId] != 1)
                    throw new InvalidOperationException("Unexpected printed card: WW_823");
                card.Power = new Power { PowerTask = new CustomTask(Rehydrate) };
                Ready(card);
            });
        }

        private static void Ready(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }

        // ---------------------------------------------------------------- WW_411 持枪要挟

        // "Discover a Quickdraw card from another class." The pool is the live catalog filter in QuickdrawRules
        // (collectible, implemented, Wild-admitted, printed QUICKDRAW=1, class other than Rogue; neutral excluded).
        // Offers are up to three distinct identities sampled through the shared Discover choice helper; a pool of
        // three or fewer exposes every available card. The chosen offer is a normal Discover card: the set-aside
        // offer entity moves into the hand (not Temporary), so playing it this turn activates its own Quickdraw
        // bonus through the ordinary hand-entry rule (Discovering is entering the hand; it is not a draw).
        private static void StickUp(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Card[] pool = QuickdrawRules.OtherClassQuickdrawPool();
            if (pool.Length == 0) return;
            Card[] offers = DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
            if (offers.Length == 0) return;

            Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, ChoiceAction.HAND, offers, null);
            Choice choice = controller.Choice;
            while (choice?.NextChoice != null) choice = choice.NextChoice;
            if (choice == null) return;
            // Record the pick as a semantic Discover (history facts, Discover-completion listeners and quests).
            foreach (int id in choice.Choices)
                DiscoverRealRules.PrepareDiscover(source, game.IdEntityDic[id]);
        }

        // ---------------------------------------------------------------- WW_365 不许乱动

        // "Set a minion's Attack and Health to 1. Quickdraw: Then deal $1 damage to it."
        // The official token WW_365e (Justice Dispensed, "1/1.") carries Effects.SetAttack(1)/SetMaxHealth(1):
        // Attack and current/max Health become exactly 1 (damage is cleared), earlier stat buffs are overridden and
        // the effect is a normal enchantment (silence removes it; later buffs and stat auras apply on top). The
        // Quickdraw follow-up is spell-damage-scaled damage to the same target, after the stats have been set, so a
        // Divine Shield absorbs it, a +Spell Damage source can kill the 1/1, and deathrattles resolve normally.
        private static void LayDownTheLaw(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion victim) || victim.IsDead || victim.Zone?.Type != Zone.PLAY) return;
            if (!(source is IPlayable spell)) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId(JusticeDispensedId), spell, victim);
            if (QuickdrawRules.IsActive(spell))
                new DamageTask(1, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
        }

        // ---------------------------------------------------------------- WW_377 热浪来袭

        // "Deal $2 damage to an enemy minion and its neighbors. Quickdraw: To all enemies instead."
        // Quickdraw: the alternative effect ignores targets entirely and hits the enemy hero plus every interactable
        // enemy minion (stealth/elusive included; damage prevention and Divine Shield still apply). Spell Damage is
        // added to every hit.
        // Base: snapshot the target's immediate board neighbors (IncludeAdjacentTask, the shared positional helper),
        // then deal spell-damage-scaled $2 to the target and to each captured neighbor. The snapshot keeps the
        // original neighbors when the centre dies; non-neighbors, the other side and heroes are untouched.
        private static void HeatWave(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable spell)) return;
            if (QuickdrawRules.IsActive(spell))
            {
                new DamageTask(2, EntityType.ENEMIES, spellDmg: true).Process(game, controller, source, null, stack);
                return;
            }
            if (!(target is Minion centre) || centre.IsDead || centre.Zone?.Type != Zone.PLAY) return;
            if (centre.Controller != controller.Opponent) return;
            var neighbors = new TaskStack();
            new IncludeAdjacentTask(EntityType.TARGET).Process(game, controller, source, target, neighbors);
            new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            new DamageTask(2, EntityType.STACK, spellDmg: true).Process(game, controller, source, target, neighbors);
        }

        // ---------------------------------------------------------------- WW_403 袋底藏沙

        // "Deal $3 damage. Quickdraw: Your opponent's next card costs (1) more."
        // Spell Damage applies to the damage. The Quickdraw tax is a persistent controller-scoped one-use surcharge
        // on the opponent (CostRules.AddNextCardSurcharge): it raises the cost shown in the opponent's hand immediately,
        // is charged on their next card played from hand (any card type), stacks when cast more than once, survives
        // turn changes until that card is played, and is not consumed by trading, Hero Powers or attacks.
        private static void PocketSand(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            if (source is IPlayable spell && QuickdrawRules.IsActive(spell))
                CostRules.AddNextCardSurcharge(controller.Opponent, 1);
        }

        // ---------------------------------------------------------------- WW_823 补水

        // "Restore #7 Health. Quickdraw: Refresh 2 Mana Crystals."
        // No target: the heal goes to the controller's hero through the shared healing pipeline (capped at max Health,
        // boosted by healing modifiers, converted by Restore-to-Damage effects, unaffected by Spell Damage because the
        // printed value is #7). Quickdraw then refreshes up to two spent Mana Crystals (it never raises maximum Mana).
        private static void Rehydrate(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new HealTask(7, EntityType.HERO).Process(game, controller, source, target, stack);
            if (source is IPlayable spell && QuickdrawRules.IsActive(spell))
                new EffectContext(game, controller.Id, source.Id, target?.Id, stack: stack).RefreshMana(2);
        }
    }
}
