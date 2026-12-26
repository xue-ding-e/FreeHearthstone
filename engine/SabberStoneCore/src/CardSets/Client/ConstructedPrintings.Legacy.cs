using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client
{
    public static partial class ConstructedPrintings
    {
        static partial void LegacyEffects()
        {
            // These three original printings changed rarity relative to the frozen ledger.
            Edit(1047, "DS1_184", card => card.Tags[GameTag.RARITY] = (int)Rarity.FREE);
            Edit(1361, "CS2_236", card => card.Tags[GameTag.RARITY] = (int)Rarity.COMMON);
            Edit(1650, "CS2_235", card => card.Tags[GameTag.RARITY] = (int)Rarity.COMMON);

            Edit(1009, "EX1_084", card =>
            {
                card.Tags.Remove(GameTag.AURA);
                card.Tags[GameTag.TRIGGER_VISUAL] = 1;
                card.Text = "Whenever you summon a minion with 3 or less Attack, give it <b>Charge</b>.";
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.SUMMON)
                    {
                        TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                        Condition = new SelfCondition(m => SelfCondition.IsStillInPlay.Eval(m) &&
                            ((Minion)m).AttackDamage <= 3),
                        SingleTask = new CustomTask((g, c, s, t, stack) => Effects.Charge.ApplyTo(t))
                    }
                };
            });
            Edit(1713, "CS2_103e2", card =>
            {
                card.Text = "+2 Attack and <b>Charge</b>.";
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Charge) };
            });
            Edit(344, "CS2_103", card =>
            {
                card.Text = "Give a friendly minion +2 Attack and <b>Charge</b>.";
                // AddEnchantmentTask captures the historical definition at registration.
                var buff = Current(Cards.FromId("CS2_103e2"));
                card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
                    Generic.AddEnchantmentBlock(g, buff, (IPlayable)s, t, 0, 0, 0));
            });

            Edit(1068, "CS2_088", card => card.Text = "<b>Taunt</b> " + card.Text);
            Edit(466, "EX1_089", card => card.Text = "<b>Charge</b>. " + card.Text);
            Edit(1372, "EX1_620", card => card.Text = "Costs (1) less for each Health your hero is missing.");

            Edit(291, "CS2_089", card =>
            {
                // Identical untargeted hero heal. Copy the complete targeting contract:
                // SetPlayRequirements alone retains the old mandatory arrow.
                card.UseBehaviourFrom(Read("ONY_018t:71264"));
                card.Power = card.Power.CopyDefinition();
                card.Text = "Restore #8 Health to your hero.";
            });
            Edit(847, "CS2_097", card =>
            {
                card.Text = "Whenever your hero attacks, restore #3 Health to it.";
                card.Power.Trigger = new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new HealTask(3, EntityType.HERO)
                };
            });
            Edit(435, "EX1_365", card =>
            {
                card.Text = "Draw a card and deal damage equal to its Cost to a minion. @spelldmg";
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0
                });
            });
            Edit(163, "NEW1_003", card =>
            {
                card.Text = "Destroy a friendly Demon. Restore #5 Health to your hero.";
                // The historical predicate already checks the race.
                card.SetPlayRequirements(new Dictionary<PlayReq, int>(card.PlayRequirements)
                {
                    [PlayReq.REQ_FRIENDLY_TARGET] = 0, [PlayReq.REQ_MINION_TARGET] = 0
                });
            });
            Edit(1368, "EX1_625", card =>
            {
                card.Text = "Your Hero Power becomes 'Deal 2 damage.'";
                card.Power.PowerTask = new ReplaceHeroPower(Read("EX1_625t:1622"));
            });

            Edit(774, "EX1_258", card =>
            {
                card.Text = "After you play a card with <b>Overload</b>, gain +1/+1.";
                card.Power.Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = SelfCondition.IsOverloadCard,
                    SingleTask = new AddEnchantmentTask("EX1_258e", EntityType.SOURCE)
                };
            });
            Edit(556, "EX1_614", card =>
            {
                card.Name = "Xavius";
                card.Text = "After you play a card, summon a 2/1 Satyr.";
                card.Power.Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new SummonTask("EX1_614t", SummonSide.RIGHT)
                };
            });
            Edit(1751, "EX1_614t", card =>
            {
                card.Name = "Xavian Satyr";
                card.SetPrintedRaces(Race.DEMON);
            });
            Edit(59, "EX1_025t", card => card.SetPrintedRaces(Race.MECHANICAL, Race.DRAGON));
            Edit(102, "EX1_130a", card => card.SetPrintedRaces(Race.DRAENEI));
            Edit(318, "EX1_110t", card =>
            {
                card.SetPrintedCost(5);
                card.SetPrintedStats(5, 5);
            });
            Edit(411, "EX1_560", card => card.Power.Aura = new Aura(AuraType.CONTROLLERS,
                new Effect(GameTag.TIMEOUT, EffectOperator.SET, 15)));
            Edit(1006, "EX1_finkle", card => card.Name = "Pip Quickwit");
            Edit(962, "EX1_577", card => card.Text = "<b>Deathrattle:</b> Summon a 3/3 Pip Quickwit for your opponent.");
        }
    }
}
