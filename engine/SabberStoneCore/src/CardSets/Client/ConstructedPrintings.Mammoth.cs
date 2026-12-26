using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client
{
    public static partial class ConstructedPrintings
    {
        static partial void MammothEffects()
        {
            // AddEnchantmentTask caches the historical definition. Keep the actor and
            // resolve its Power in the caster's match before applying the enchantment.
            static CustomTask EnchantTarget(string id) => new CustomTask((g, c, s, t, stack) =>
            {
                if (t != null) Generic.AddEnchantmentBlock(g, g.MatchCard(Cards.FromId(id)), (IPlayable)s, t);
            });

            Edit(41129, "UNG_004e", card =>
            {
                card.Text = "Stats changed to 7/14.";
                card.Power.Enchant = new Enchant(Effects.SetAttack(7), Effects.SetMaxHealth(14));
            });
            Edit(41130, "UNG_004", card =>
            {
                card.Text = "Set a minion's stats to 7/14.";
                card.Power.PowerTask = EnchantTarget("UNG_004e");
            });
            Edit(41155, "UNG_022", card =>
            {
                card.Text = "<b>Battlecry:</b> Choose a minion. Summon a 1/1 copy of it.";
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0, [PlayReq.REQ_MINION_TARGET] = 0
                });
            });
            Edit(41162, "UNG_027", card => card.Text = "<b>Deathrattle:</b> Return this to your hand as a 6/6 that costs (4).");
            Edit(41164, "UNG_027t2", card =>
            {
                card.Text = "<b>Deathrattle:</b> Return this to your hand as a 10/10 that costs (8).";
                card.SetPrintedCost(4);
                card.SetPrintedRaces(Race.ELEMENTAL, Race.BEAST);
            });
            Edit(41166, "UNG_027t4", card =>
            {
                card.SetPrintedCost(8);
                card.SetPrintedRaces(Race.ELEMENTAL, Race.BEAST);
            });
            Edit(41176, "UNG_034", card =>
            {
                card.Text = "Your spells cost (1) less <i>(but not less than 1)</i>.";
                card.Power.Aura = new Aura(AuraType.HAND, Cost.Effect(EffectOperator.SUB_TO_ONE, 1))
                    { Condition = SelfCondition.IsSpell };
            });
            Edit(41207, "UNG_057", card => card.Text = "Add two Razorpetals to your hand that deal 2 damage.");
            Edit(41208, "UNG_058", card => card.Text = "<b>Battlecry:</b> Add a Razorpetal to your hand that deals 2 damage.");
            Edit(41206, "UNG_057t1", card =>
            {
                card.Text = "Deal $2 damage.";
                card.Power.PowerTask = new DamageTask(2, EntityType.TARGET, true);
            });

            // Existing triggers track the qualifying events. QuestProgressTask reads
            // the total on the live spell, including when resuming a partial quest.
            Edit(41222, "UNG_067", card =>
            {
                card.Text = card.Text.Replace("five", "four");
                card.Tags[GameTag.QUEST_PROGRESS_TOTAL] = 4;
            });
            Edit(41099, "UNG_116", card =>
            {
                card.Text = card.Text.Replace("5 minions", "4 minions");
                card.Tags[GameTag.QUEST_PROGRESS_TOTAL] = 4;
            });
            Edit(41494, "UNG_940", card =>
            {
                card.Text = card.Text.Replace("7 <b>Deathrattle", "6 <b>Deathrattle");
                card.Tags[GameTag.QUEST_PROGRESS_TOTAL] = 6;
            });
            Edit(41868, "UNG_954", card =>
            {
                card.Text = card.Text.Replace("6 spells", "5 spells");
                card.Tags[GameTag.QUEST_PROGRESS_TOTAL] = 5;
            });

            Edit(41873, "UNG_833", card =>
            {
                card.Text = "<b>Taunt</b>\n<b>Battlecry:</b> Discard your two lowest-Cost cards.";
                card.Power.PowerTask = ComplexTask.Repeat(ComplexTask.DiscardLowestCostCard, 2);
            });
            Edit(41874, "UNG_834", card =>
            {
                card.Text = "Deal $3 damage to a minion. Summon three 1/1 Pterrordaxes and <b>Adapt</b> them.";
                card.Power.PowerTask = ComplexTask.Create(new DamageTask(3, EntityType.TARGET, true),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        // A full board stops SummonTask early. Still adapt every surviving
                        // token from this cast, including extra summons, in a single choice.
                        var before = c.BoardZone.Interactable.Select(m => m.Id).ToHashSet();
                        new SummonTask("UNG_834t1", 3).Process(g, c, s, t, stack);
                        stack.Playables = c.BoardZone.Interactable.Where(m => !before.Contains(m.Id)
                            && m.Card.Id == "UNG_834t1" && !m.IsDead).Cast<IPlayable>().ToList();
                    }), new AdaptTask(EntityType.STACK));
            });
            Edit(41935, "UNG_851", card =>
            {
                card.Text = "<b>Battlecry:</b> Shuffle a sealed <b>Un'Goro</b> pack into your deck. If your deck has no duplicates, draw it.";
                card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (c.DeckZone.IsFull) return;
                    var pack = Entity.FromCard(c, Cards.FromId("UNG_851t1"));
                    pack[GameTag.DISPLAYED_CREATOR] = s.Id;
                    if (Generic.ShuffleIntoDeck(c, s, pack, revealGenerated: true)
                        && pack.Zone == c.DeckZone && SelfCondition.IsNoDupeInDeck.Eval((IPlayable)s))
                        Generic.Draw(c, pack);
                });
            });
            Edit(41350, "UNG_910", card =>
            {
                card.Text = "Deal $3 damage to a minion and $1 damage to adjacent ones.";
                card.Power.PowerTask = ComplexTask.Create(new DamageTask(3, EntityType.TARGET, true),
                    new IncludeAdjacentTask(EntityType.TARGET), new DamageTask(1, EntityType.STACK, true));
            });
            Edit(41357, "UNG_914", card => card.Text = "<b>Deathrattle:</b> Shuffle a 4/5 Raptor into your deck.");
            Edit(41356, "UNG_914t1", card => card.SetPrintedStats(4, 5));
            Edit(41363, "UNG_917", card => card.Text = card.Text.Replace("+2/+2", "+3/+3"));
            Edit(41362, "UNG_917t1", card =>
            {
                card.Text = "Give a Beast +3/+3.";
                card.Power.PowerTask = EnchantTarget("UNG_917e");
            });
            Edit(41361, "UNG_917e", card =>
            {
                card.Text = "+3/+3.";
                card.Power.Enchant = new Enchant(Effects.AttackHealth_N(3));
            });
            Edit(41890, "UNG_957", card => card.Text = "<b>Taunt</b>\n<b>Deathrattle:</b> Shuffle an 8/12 Direhorn with <b>Taunt</b> into your deck.");
            Edit(41889, "UNG_957t1", card => card.SetPrintedStats(8, 12));

            // Secret choices have the same visible body and a private, copyable
            // option. Only the combined form exposes both deathrattles.
            static ISimpleTask SecretChoice(string option) => ComplexTask.Create(
                new ChangeEntityTask("ICC_047t"), new CustomTask((g, c, s, t, stack) =>
                    PayloadRules.StoreCard(s, 1, Cards.FromId(option))));
            var damage = new DamageTask(3, EntityType.ALLMINIONS);
            var buff = new AddEnchantmentTask("ICC_047e", EntityType.ALLMINIONS);
            Edit(42615, "ICC_047", card => card.Power.PowerTask = new ChangeEntityTask("ICC_047t2"));
            Edit(43431, "ICC_047t2", card => card.Power.DeathrattleTask = ComplexTask.Create(damage, buff));
            Edit(43437, "ICC_047a", card => card.Power.PowerTask = SecretChoice(card.Id));
            Edit(43436, "ICC_047b", card => card.Power.PowerTask = SecretChoice(card.Id));
            Edit(43430, "ICC_047t", card =>
            {
                card.SetPrintedRaces(Race.UNDEAD);
                card.Power.DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    ISimpleTask effect = PayloadRules.Entries(s, 1).Any(p => p.Card.Id == "ICC_047a") ? buff : damage;
                    effect.Process(g, c, s, t, stack);
                });
            });
            Edit(46119, "ICC_828t", card => card.SetPrintedRaces(Race.UNDEAD, Race.BEAST));
            Edit(46050, "ICC_832pa", card => card.SetPrintedCost(2));
            Edit(46051, "ICC_832pb", card => card.SetPrintedCost(2));

            Edit(43128, "LOOT_017", card =>
            {
                card.Text = "Destroy a friendly minion. Restore #8 Health to your hero.";
                card.Power.PowerTask = ComplexTask.Create(new DestroyTask(EntityType.TARGET), new HealTask(8, EntityType.HERO));
            });
            // HEAL is dispatched on the recipient, OVERLOAD on the card causing it.
            static Trigger Upgrade(TriggerType type, TriggerSource source, string next) => new Trigger(type)
            {
                TriggerActivation = TriggerActivation.HAND, TriggerSource = source,
                FastExecution = type == TriggerType.OVERLOAD,
                SingleTask = ComplexTask.ProgressSpellStoneUpdateUsingEventNumber(next)
            };
            Edit(43331, "LOOT_064", card => card.Power.Trigger =
                Upgrade(TriggerType.OVERLOAD, TriggerSource.FRIENDLY, "LOOT_064t1"));
            Edit(43333, "LOOT_064t1", card => card.Power.Trigger =
                Upgrade(TriggerType.OVERLOAD, TriggerSource.FRIENDLY, "LOOT_064t2"));
            Edit(43382, "LOOT_091", card => card.Power.Trigger =
                Upgrade(TriggerType.HEAL, TriggerSource.FRIENDLY_EVENT_SOURCE, "LOOT_091t1"));
            Edit(43381, "LOOT_091t1", card => card.Power.Trigger =
                Upgrade(TriggerType.HEAL, TriggerSource.FRIENDLY_EVENT_SOURCE, "LOOT_091t2"));
            Edit(46286, "LOOT_417", card =>
            {
                card.Text = "Destroy all minions. Discard 2 cards.";
                card.Power.PowerTask = ComplexTask.Create(new DestroyTask(EntityType.ALLMINIONS), ComplexTask.DiscardRandomCard(2));
            });
            Edit(46303, "LOOT_504", card =>
            {
                card.Text = "<b>Echo</b>\nTransform a friendly minion into one that costs (1) more.";
                card.SetPrintedEcho();
                card.Power = new Power { PowerTask = new TransformMinionTask(EntityType.TARGET, 1) };
            });
            Edit(45727, "LOOT_998k", card =>
            {
                card.Text = "<b>Taunt</b>\n<b>Battlecry:</b> Replace your hand with <b>Legendary</b> minions. They cost (1) less.";
                var replace = card.Power.PowerTask;
                card.Power.PowerTask = ComplexTask.Create(replace,
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        foreach (var generated in c.HandZone.Where(p => p[GameTag.CREATOR] == s.Id))
                            Effects.ReduceCost(1).ApplyTo(generated);
                    }));
            });
            Edit(45726, "LOOT_998l", card =>
            {
                card.Text = "Draw 3 cards. Set their Cost to (1).";
                card.Power.PowerTask = ComplexTask.Create(new DrawTask(true, 3),
                    new FilterStackTask(new SelfCondition(p => p.Zone == p.Controller.HandZone)),
                    new ApplyEffectTask(EntityType.STACK, Effects.SetCost(1)));
            });
        }
    }
}
