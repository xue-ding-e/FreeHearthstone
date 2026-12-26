using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class WildBarrensComplete
    {
        private static void ConfigureRogue(Action<int, string, Action<Card>> add)
        {
            add(63517, "BAR_552", card => card.Power = new Power
            {
                ComboTask = new CustomTask((g, c, s, t, stack) =>
                {
                    Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_552o"), (IPlayable)s, c);
                    CostRules.AddNextCardRule(c, reduction: 2, count: 2, expiryTurn: g.Turn,
                        enchantmentId: c.AppliedEnchantments.Last(e => e.Card.IsSameCardAs(Cards.FromId("BAR_552o"))).Id);
                })
            });
            add(63518, "BAR_552o", card => card.Power = new Power { RetainEnchantmentActor = true });
            add(63519, "BAR_552e", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });

            add(63358, "WC_016", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    for (int i = 0; i < 2; i++)
                    {
                        var minion = Pick(g, c.DeckZone.OfType<Minion>().ToArray());
                        if (minion == null) break;
                        Generic.Draw(c, minion);
                        if (minion.Zone == c.HandZone)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("WC_016e"), (IPlayable)s, minion);
                    }
                })
            });
            add(63698, "WC_016e", card => card.Power = new Power { RetainEnchantmentActor = true });
            add(71680, "WC_016e2", card => card.Power = Power.OneTurnStealthEnchantmentPower);
            // Only a completed play qualifies. A summon from hand never calls this hook.
            WildEffectHooks.MinigameMinionPlayed += CloakPlayedMinion;

            add(62894, "BAR_323", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("wild/62894/v1",
                    new DiscoverThenContinueTask(PowerOffers, DiscoverRealRules.PrepareDiscover),
                    new CustomTask(BorrowPower))
            });
            add(65738, "BAR_323e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.SetCost(0)),
                Trigger = new Trigger(TriggerType.INSPIRE)
                {
                    TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                    SingleTask = new CustomTask(CountActivation)
                }
            });
        }

        private static void CloakPlayedMinion(Minion minion)
        {
            var marker = minion.AppliedEnchantments?.FirstOrDefault(e => e.Card.IsSameCardAs(Cards.FromId("WC_016e")));
            if (marker == null) return;
            marker.Remove();
            if (!minion.HasStealth && !minion.IsDead && minion.Zone == minion.Controller.BoardZone)
                Generic.AddEnchantmentBlock(minion.Game, Cards.FromId("WC_016e2"), minion, minion);
        }

        private static Card[] PowerOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var classes = new[] { CardClass.DRUID, CardClass.HUNTER, CardClass.MAGE, CardClass.PALADIN,
                CardClass.PRIEST, CardClass.ROGUE, CardClass.SHAMAN, CardClass.WARLOCK, CardClass.WARRIOR,
                CardClass.DEMONHUNTER, CardClass.DEATHKNIGHT };
            var pool = classes.Select(cls => Cards.FromId(BasicHeroPowerRules.PowerId(cls)))
                .Where(p => !p.IsSameCardAs(c.Hero.HeroPower.Card)).ToArray();
            return DiscoverTask.GetChoices(new[] { pool }, 3, g.Random);
        }

        private static void BorrowPower(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables.FirstOrDefault();
            if (chosen == null) return;
            var original = c.Hero.HeroPower;
            var power = (HeroPower)Entity.FromCard(c, chosen.Card, new EntityData
            {
                [GameTag.CREATOR] = s.Id,
                [GameTag.TAG_SCRIPT_DATA_ENT_1] = original.Id,
                [GameTag.TAG_SCRIPT_DATA_NUM_1] = 2
            });
            BasicHeroPowerRules.DetachPowerAuras(original);
            c.SetasideZone.Add(original);
            c.Hero.HeroPower = power;
            BasicHeroPowerRules.EnrollPowerAuras(c, power);
            Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_323e"), (IPlayable)s, power);
        }

        private static void CountActivation(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not Enchantment actor || actor.Target is not HeroPower power || power != c.Hero.HeroPower) return;
            if (--power[GameTag.TAG_SCRIPT_DATA_NUM_1] > 0) return;
            if (!g.IdEntityDic.TryGetValue(power[GameTag.TAG_SCRIPT_DATA_ENT_1], out var previous)
                || previous is not HeroPower original || original.Zone != c.SetasideZone) return;
            actor.Remove();
            BasicHeroPowerRules.DetachPowerAuras(power);
            c.SetasideZone.Add(power);
            c.SetasideZone.Remove(original);
            original[GameTag.ZONE] = (int)Zone.PLAY;
            original.IsExhausted = false;
            c.Hero.HeroPower = original;
            BasicHeroPowerRules.EnrollPowerAuras(c, original);
            g.AuraUpdate();
        }
    }
}
