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

namespace SabberStoneCore.CardSets.Client
{
    public static partial class ConstructedPrintings
    {
        static partial void RavenEffects()
        {
            Edit(47511, "GIL_653", card => card.Power.DeathrattleTask = ComplexTask.Create(
                new RandomTask(1, EntityType.MINIONS),
                new AddEnchantmentTask("GIL_653e", EntityType.STACK)));
            Edit(47553, "GIL_663", card => card.Power.PowerTask = new AddCardTo("GIL_663t", EntityType.HAND, 2));
            Edit(48911, "GIL_663t", card => card.SetPrintedCost(1));
            Edit(47557, "GIL_667", card => card.Power.DeathrattleTask = new HealTask(6, EntityType.HERO));

            // AddEnchantmentTask caches the original printing. Resolve this turn's actor in the match.
            Edit(48837, "BOT_444", card => card.Power.PowerTask = new CustomTask((g, c, s, t, stack) =>
                Generic.AddEnchantmentBlock(g, g.MatchCard(Cards.FromId("BOT_444e")), (IPlayable)s, c)));
            Edit(48836, "BOT_444e", card => card.Power.Trigger = new Trigger(TriggerType.DEATH)
            {
                SingleTask = new CustomTask((g, c, s, t, stack) =>
                    new EffectContext(g, c.Id, s.Id, stack: stack).RefreshMana(1))
            });
            Edit(49168, "BOT_537t", card => card.SetPrintedRaces(Race.MECHANICAL, Race.BEAST));
            Edit(49546, "BOT_558e", card => card.Power.DeathrattleTask = ComplexTask.Create(
                GetCapturedCardTask.Task, new AddStackTo(EntityType.DECK)));
            Edit(49416, "BOT_566", card => card.Power.Aura = new Aura(AuraType.HAND, Effects.ReduceCost(3))
            {
                Condition = SelfCondition.IsDeathrattleMinion
            });

            Edit(51373, "DAL_009", card => card.Power.PowerTask =
                ComplexTask.Scheme(new DamageNumberTask(EntityType.ALLMINIONS, spellDmg: true)));
            Edit(52637, "DAL_177ts", card => card.SetPrintedCost(3));
            Edit(52076, "DAL_373", card => card.Power.PowerTask = new DamageTask(2, EntityType.TARGET, true));
            Edit(54143, "DAL_373ts", card =>
            {
                card.SetPrintedCost(2);
                card.Power.PowerTask = new DamageTask(2, EntityType.TARGET, true);
            });

            // Select returns the bound deck entity. Autoplay removes that exact spell without drawing it.
            Edit(53771, "ULD_236", card => card.Power.PowerTask = new DecisionBattlecryTask(
                "constructed/258741/ULD_236/v1", new DiscoverThenContinueTask(DiscoverEntitySource.DeckSpells),
                new CustomTask((g, c, s, t, stack) =>
                {
                    var spell = stack.Playables?.FirstOrDefault();
                    if (spell != null && spell.Zone == c.DeckZone) AutoPlayRules.Play(spell, s);
                })));

            Edit(57936, "DRG_232t", card => card.Power.Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = new HealTask(3, EntityType.HERO)
            });
        }
    }
}
