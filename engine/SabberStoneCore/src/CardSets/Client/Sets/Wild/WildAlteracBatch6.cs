using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Fractured in Alterac Valley + Onyxia's Lair batch, sixth slice: Pride Seeker's next-Choose-One discount,
    /// Grave Defiler's choose-a-Fel-spell-in-hand copy, Iceblood Tower's three-turn end-of-turn deck cast, and
    /// Reconnaissance's other-class Deathrattle Discover with a (2) discount. Proofs live in AlteracBatchProof.More5.cs.
    /// </summary>
    internal static class WildAlteracBatch6
    {
        private const int Alterac = 1626;

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + " for " + id);
        }

        internal static OfflinePoolFilter OtherClassDeathrattleMinion() =>
            new OfflinePoolFilter(classMode: PoolClassMode.OtherClass, type: CardType.MINION, keyword: GameTag.DEATHRATTLE);

        // AV_710 Reconnaissance: Discover a Deathrattle minion from another class (class cards only; Rogue and
        // Neutral excluded). The discovered offer becomes a hand card and then receives the printed AV_710e
        // Contracted enchantment (Costs (2) less).
        [OfflinePool("AV_710", 70202)]
        internal static PoolRequirement[] ReconnaissancePools() =>
            new[]
            {
                new PoolRequirement("other-class-deathrattle-minion", OtherClassDeathrattleMinion(), new[] { "ROGUE" })
            };

        // Iceblood Tower: at the end of your turn, cast another spell from your deck. A random spell currently
        // in the controller's deck is cast automatically; the cast consumes the original deck card, chooses a
        // random legal target (and a random Choose One branch) and resolves any automatic choices. Minions,
        // empty decks and non-spell cards are left alone.
        private static void CastAnotherSpellFromDeck(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (g.State != State.RUNNING) return;
            var spells = c.DeckZone.OfType<Spell>().ToArray();
            if (spells.Length == 0) return;
            var spell = spells.Length == 1 ? spells[0] : spells[g.Random.Next(spells.Length)];
            if (spells.Length > 1) g.OnRandomHappened(true);
            int chooseOne;
            ICharacter target;
            if (spell.ChooseOne)
            {
                chooseOne = g.Random.Next(1, spell.ChooseOnePlayables.Length + 1);
                var profile = Generic.SpellTargetingProfile(spell, chooseOne);
                var legal = profile.ValidPlayTargets.Where(profile.IsValidPlayTarget).ToArray();
                target = legal.Length == 0 ? null : legal[g.Random.Next(legal.Length)];
                if (target != null) spell.CardTarget = target.Id;
            }
            else
            {
                target = spell.GetRandomValidTarget();
                chooseOne = spell.IsSecret && c.SecretZone.IsFull ? 0 : g.Random.Next(1, 3);
            }
            Choice saved = c.Choice;
            c.Choice = null;
            g.TaskQueue.StartEvent();
            Generic.CastSpell.Invoke(c, g, spell, target, chooseOne);
            if (g.State == State.RUNNING) g.DeathProcessingAndAuraUpdate();
            g.TaskQueue.EndEvent();
            while (c.Choice != null)
            {
                g.TaskQueue.StartEvent();
                Generic.ChoicePick.Invoke(c, g, c.Choice.Choices.Choose(g.Random));
                g.ProcessTasks();
                g.TaskQueue.EndEvent();
                g.DeathProcessingAndAuraUpdate();
            }
            c.Choice = saved;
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

            // [AV_290] Iceblood Tower — 10-mana Mage Rare spell (exported objective identity T2311=1, 3 turns):
            // At the end of your turn, cast another spell from your deck. Lasts 3 turns. ObjectiveRules ticks at
            // each owner turn end, runs the cast task every tick and retires the objective after the third tick.
            Add(70204, "AV_290", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.MAGE && card.Cost == 10
                    && (int)card.Set == Alterac && card[(GameTag)2311] == 1
                    && card[GameTag.QUEST_PROGRESS_TOTAL] == 3, "AV_290", "card data");
                ObjectiveRules.Declare(card, 3, new CustomTask(CastAnotherSpellFromDeck), ownerEnd: true, everyTick: true);
            });

            // [AV_296] Pride Seeker — 3-mana 2/4 Druid Rare: Battlecry: Your next Choose One card costs (2) less.
            // The printed AV_296e Grown Up controller enchantment carries a HAND Aura ReduceCost(2) restricted to
            // Choose One cards; its PLAY_CARD trigger consumes the enchantment when the next friendly Choose One
            // card is played. Non-Choose-One cards neither receive the discount nor consume it.
            Add(70333, "AV_296", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.DRUID && card.Cost == 3
                    && card.ATK == 2 && card.Health == 4 && (int)card.Set == Alterac, "AV_296", "card data");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("AV_296e", EntityType.CONTROLLER) };
            });
            Add(70334, "AV_296e", card =>
            {
                Require(card.Type == CardType.ENCHANTMENT && !card.Collectible, "AV_296e", "enchantment data");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) { Condition = new SelfCondition(p => p.ChooseOne) },
                    Trigger = new Trigger(TriggerType.PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.ChooseOne),
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                };
            });

            // [AV_308] Grave Defiler — 1-mana 2/1 Warlock Common: Battlecry: Choose a Fel spell in your hand. Get a
            // copy of it. A suspendable DecisionBattlecry selector lists only friendly hand spells whose spell school
            // is Fel (7); the chosen hand card is copied into the hand as a distinct entity (CopyTask TARGET -> HAND),
            // leaving the original and all non-Fel cards untouched.
            Add(67826, "AV_308", card =>
            {
                Require(card.Type == CardType.MINION && card.Class == CardClass.WARLOCK && card.Cost == 1
                    && card.ATK == 2 && card.Health == 1 && (int)card.Set == Alterac, "AV_308", "card data");
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/AV_308/v1",
                        new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Hand,
                            cardType: CardType.SPELL, spellSchool: 7)),
                        EffectContext.Task(ctx => ctx.LastChosenEntityId == 0 ? TaskState.COMPLETE
                            : ctx.RunLegacy(new CopyTask(EntityType.TARGET, Zone.HAND), ctx.LastChosenEntityId)))
                };
            });

            // [AV_710] Reconnaissance — 2-mana Rogue Common spell: Discover a Deathrattle minion from another class.
            // It costs (2) less. Offers come from the declared other-class Deathrattle minion pool; the chosen hand
            // card receives the printed AV_710e Contracted cost reduction ((2) less, floored at 0 by CostRules).
            Add(70202, "AV_710", card =>
            {
                Require(card.Type == CardType.SPELL && card.Class == CardClass.ROGUE && card.Cost == 2
                    && (int)card.Set == Alterac, "AV_710", "card data");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                        ctx.Discover(OtherClassDeathrattleMinion(), ChoiceAction.HAND,
                            afterChoose: new CustomTask((gg, cc, ss, tt, st) =>
                            {
                                if (tt is IPlayable chosen)
                                    Generic.AddEnchantmentBlock(gg, Cards.FromId("AV_710e"), chosen, chosen);
                            }),
                            recipeDbfId: 70202);
                    })
                };
            });
            Add(70209, "AV_710e", card =>
            {
                Require(card.Type == CardType.ENCHANTMENT && !card.Collectible, "AV_710e", "enchantment data");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) };
            });
        }
    }
}
