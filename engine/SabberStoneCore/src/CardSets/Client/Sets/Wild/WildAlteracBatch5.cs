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
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Fractured in Alterac Valley + Onyxia's Lair batch, fifth slice: Whelp Bonker's Frenzy/Honorable Kill draws,
    /// To the Front!'s temporary minion discount with a Cost floor of (1), Drakefire Amulet's double Dragon Discover
    /// and summon, Tooth of Nefarian's Honorable Kill other-class spell Discover, Impfestation's Dread Imp attacking
    /// each enemy minion, and Razorglaive Sentinel's hand-edge draw trigger. Proofs live in AlteracBatchProof.More4.cs.
    /// </summary>
    internal static class WildAlteracBatch5
    {
        private const int Alterac = 1626;

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + " for " + id);
        }

        /// <summary>WildEffectHooks.CostFloor: To the Front! makes friendly minions cost (2) less this turn, but
        /// not less than (1). The printed AV_119e controller enchantment is the active marker; Razorscale's (2)
        /// floor is merged by CostRules.CardCostFloor.</summary>
        internal static int CostFloor(Playable source)
        {
            if (source?.Card == null || source.Card.Type != CardType.MINION
                || source.Controller == null || source.Zone != source.Controller.HandZone) return 0;
            return source.Controller.AppliedEnchantments?.Exists(e => e.Card.Id == "AV_119e") == true ? 1 : 0;
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure = null) =>
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });

            // ============================================================ ALTERAC VALLEY

            // [AV_119] To the Front! — 2-mana Warrior Rare spell: Your minions cost (2) less this turn (but not less
            // than 1). The printed AV_119e controller enchantment carries TAG_ONE_TURN_EFFECT, so Game.MainCleanup
            // expires its HAND aura at end of turn. CostRules.CardCostFloor asks WildEffectHooks.CostFloor for the
            // minimum (1) while AV_119e is attached; 0-Cost minions stay at 0 and spells are untouched.
            Add(70012, "AV_119", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.WARRIOR && card.Cost == 2
                    && (int)card.Set == Alterac, "AV_119", "card data");
                card.Power = new Power
                {
                    PowerTask = new AddEnchantmentTask("AV_119e", EntityType.CONTROLLER)
                };
            });
            Add(70013, "AV_119e", card =>
            {
                Require(card.Type == CardType.ENCHANTMENT && !card.Collectible
                    && card[GameTag.TAG_ONE_TURN_EFFECT] == 1, "AV_119e", "enchantment data");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) { Condition = SelfCondition.IsMinion }
                };
            });

            // ============================================================ ONYXIA'S LAIR

            // [ONY_003] Whelp Bonker — 3-mana 1/5 Neutral Rare: Frenzy and Honorable Kill: Draw a card.
            // Two independent triggers in one MultiTrigger: TAKE_DAMAGE self that survived with positive Health
            // (one-shot, RemoveAfterTriggered only retires that ancillary subtrigger) and AFTER_ATTACK self whose
            // target died at exactly 0 Health. Both draw one card, and both can fire on the same copy.
            Add(71228, "ONY_003", card =>
            {
                Require(card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 1 && card.Health == 5
                    && (int)card.Set == Alterac, "ONY_003", "card data");
                card.Power = new Power
                {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.TAKE_DAMAGE)
                        {
                            TriggerSource = TriggerSource.SELF,
                            Condition = new SelfCondition(p => p is Minion m && m.Zone == m.Controller.BoardZone
                                && !m.IsDead && m.Health > 0 && !m.ToBeDestroyed
                                && m.Game.CurrentEventData != null && m.Game.CurrentEventData.EventNumber > 0),
                            RemoveAfterTriggered = true,
                            SingleTask = new DrawTask(1)
                        },
                        new Trigger(TriggerType.AFTER_ATTACK)
                        {
                            TriggerSource = TriggerSource.SELF,
                            Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget is Minion victim
                                && (victim.IsDead || victim.ToBeDestroyed) && victim.Health == 0),
                            SingleTask = new DrawTask(1)
                        })
                };
            });

            // [ONY_029] Drakefire Amulet — 10-mana Mage Common Fire spell with Tradeable (printed): Discover 2 Dragons.
            // Summon them. Two sequential Discover choices from the existing Dragon pool declaration
            // (CORE_KAR_062, dbf 120172: minion + Dragon race, any class); each chosen Dragon leaves the offer zone
            // and is summoned onto the controller's board. Board-full offers are discarded without entering hand.
            Add(71290, "ONY_029", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.MAGE && card.Cost == 10
                    && card[GameTag.SPELL_SCHOOL] == 2 && card[GameTag.TRADEABLE] == 1 && (int)card.Set == Alterac,
                    "ONY_029", "card data");
                void SummonChosen(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
                {
                    foreach (var chosen in stack.Playables.ToArray())
                    {
                        if (chosen is not Minion dragon) continue;
                        Generic.RemoveFromZone(c, dragon);
                        if (!c.BoardZone.IsFull)
                            Generic.SummonBlock(g, dragon, c.BoardZone.SlotCount, (IPlayable)s);
                    }
                    stack.Playables.Clear();
                }
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/ONY_029/v1",
                        new DiscoverThenContinueTask(CoreCostPools.Dragon(), recipeDbfId: 120172),
                        new CustomTask(SummonChosen),
                        new DiscoverThenContinueTask(CoreCostPools.Dragon(), recipeDbfId: 120172),
                        new CustomTask(SummonChosen))
                };
            });

            // [ONY_032] Tooth of Nefarian — 2-mana Rogue Common spell: Deal $3 damage. Honorable Kill: Discover a spell
            // from another class. Spell-damage-aware damage; only exact lethal on a minion (died at Health 0 on the
            // source's turn) opens a Discover from the existing other-class spell pool (CATA_158t, dbf 127003:
            // class cards of other classes, spell type; Neutral and Rogue excluded). The chosen spell is added to hand.
            Add(71289, "ONY_032", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.ROGUE && card.Cost == 2
                    && (int)card.Set == Alterac, "ONY_032", "card data");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t == null) return;
                        new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(g, c, s, t, stack);
                        if (t is not Minion victim || !(victim.IsDead || victim.ToBeDestroyed) || victim.Health != 0)
                            return;
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        ctx.Discover(CataclysmPools.HeraldOtherClassSpell(), ChoiceAction.HAND, recipeDbfId: 127003);
                    })
                };
            });

            // [ONY_033] Impfestation — 6-mana Warlock Rare Fel spell: Summon a 3/3 Dread Imp to attack each enemy minion.
            // Summons the existing AV_316t Dread Imp (dbf 67773); it then makes one forced AttackTask against each
            // enemy minion present at resolution, in board order. Combat is real (retaliation, deaths, Divine Shield,
            // etc.); a dead Dread Imp stops the sweep and surviving enemies stay as they are.
            Add(67758, "ONY_033", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.WARLOCK && card.Cost == 6
                    && card[GameTag.SPELL_SCHOOL] == 7 && (int)card.Set == Alterac, "ONY_033", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        int summonedId = ctx.Summon("AV_316t");
                        if (summonedId == 0 || !g.IdEntityDic.TryGetValue(summonedId, out var entity)
                            || entity is not Minion imp || imp.Controller != c || imp.Zone != c.BoardZone) return;
                        var enemies = c.Opponent.BoardZone.Interactable
                            .Where(m => !m.IsDead && !m.Untouchable).OrderBy(m => m.ZonePosition).ToArray();
                        foreach (var enemy in enemies)
                        {
                            if (g.State != State.RUNNING) break;
                            if (imp.IsDead || imp.Zone != c.BoardZone || g.IdEntityDic[imp.Id] != imp) break;
                            if (enemy.IsDead || enemy.Zone != c.Opponent.BoardZone || enemy.Untouchable) continue;
                            new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, imp, enemy, stack);
                            g.DeathProcessingAndAuraUpdate();
                        }
                    })
                };
            });

            // [ONY_036] Razorglaive Sentinel — 4-mana 5/4 Demon Hunter Common: After you play the left or right-most
            // card in your hand, draw a card. CardPlayedFact records HandPosition/HandCount at play time; the latest
            // play of the event's card is left or right-most when its position is 0 or HandCount-1.
            Add(68262, "ONY_036", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.DEMONHUNTER && card.Cost == 4
                    && card.ATK == 5 && card.Health == 4 && (int)card.Set == Alterac, "ONY_036", "card data");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p =>
                        {
                            var play = p.Game.HistoryFacts.Query.LatestPlay(p.Id);
                            return play != null && play.HandPosition >= 0
                                && (play.HandPosition == 0 || play.HandPosition == play.HandCount - 1);
                        }),
                        SingleTask = new DrawTask(1)
                    }
                };
            });
        }
    }
}
