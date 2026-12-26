using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client
{
    public static partial class ConstructedPrintings
    {
        static partial void EarlyEffects()
        {
            // Keep the original enchantment actors. The WON recipes borrow buffs from
            // other cards, including the historical +3/+3 version of CFM_752e.
            Edit(2166, "GVG_011a", card =>
            {
                card.Text = "-3 Attack this turn.";
                card.Power = new Power { Enchant = new Enchant(ATK.Effect(EffectOperator.SUB, 3)) { IsOneTurnEffect = true } };
            });
            Edit(1936, "GVG_011", card => card.Power.PowerTask = EarlyBuff("GVG_011a"));
            Edit(2859, "AT_028e", card =>
            {
                card.Text = "+4 Attack.";
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(4)) };
            });
            Edit(2765, "AT_028", card => card.Power.ComboTask = EarlyBuff("AT_028e", self: true));
            Edit(40640, "CFM_816e", card =>
            {
                card.Text = "+3/+3.";
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) };
            });
            Edit(40641, "CFM_816", card => card.Power.PowerTask = EarlyBuff("CFM_816e"));

            // A normal HEAL trigger misses full-health targets and fires on exact heals.
            Edit(2555, "AT_011", card =>
            {
                card.Text = "<b>Overheal:</b> Gain +2 Attack.";
                card.Power = new Power();
            });
            Edit(40381, "CFM_606", card =>
            {
                card.Text = "<b>Overheal:</b> Summon a 2/2 Crystal.";
                card.Power = new Power();
            });

            Edit(2515, "AT_075", card => card.Text = "Your Silver Hand Recruits have +2 Attack and <b>Taunt</b>.");
            Edit(2516, "AT_075e", card =>
            {
                card.Text = "Warhorse Trainer is granting +2 Attack and <b>Taunt</b>.";
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.TauntEff) };
            });

            // This is the set-aside ritual proxy, separate from the collectible OG_280.
            Edit(38856, "OG_279", card => card.SetPrintedCost(8));
            // Use spell Lifesteal once, even with two providers or a spell that already has it.
            Edit(38722, "OG_209", card => card.Power = new Power());

            Edit(39215, "KAR_036", card =>
            {
                card.Text = "After you cast a spell, give this minion +1 Health.";
                card.Power.Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new AddEnchantmentTask("KAR_036e", EntityType.SOURCE)
                };
            });

            Edit(40762, "CFM_020e", card =>
            {
                card.Text = "Your <b>Hero Power</b> costs (0).";
                card.Power = new Power { Aura = new Aura(AuraType.HEROPOWER, Effects.SetCost(0)) };
            });
            Edit(40323, "CFM_020", card =>
            {
                card.Text = "<b>Battlecry:</b> If your deck has no duplicates, your Hero Power costs (0) this game.";
                card.Power.PowerTask = new CustomTask((game, owner, source, target, stack) =>
                {
                    if (SelfCondition.IsNoDupeInDeck.Eval((IPlayable)source))
                        Generic.AddEnchantmentBlock(game, game.MatchCard(Cards.FromId("CFM_020e")), (IPlayable)source, owner);
                });
            });
            Edit(40299, "CFM_066", card =>
            {
                card.Text = "<b>Battlecry:</b> The next <b>Secret</b> you play this turn costs (1).";
                card.Power.PowerTask = new CustomTask((game, owner, source, target, stack) =>
                {
                    // Keep the one-turn actor shared with Kirin Tor Mage, but not its zero-cost aura.
                    var actor = Enchantment.GetInstance(owner, (IPlayable)source, owner, Cards.FromId("EX1_612o"));
                    new Aura(AuraType.HAND, Effects.SetCost(1))
                    {
                        Condition = SelfCondition.IsSecret,
                        RemoveTrigger = (TriggerType.CAST_SPELL, SelfCondition.IsSecret)
                    }.Activate(actor);
                });
            });
            Edit(41841, "CFM_672", card =>
            {
                card.Text = "<b>Battlecry:</b> Choose a friendly minion. Summon any copies of it in your deck.";
                card.TargetingAvailabilityPredicate = null;
                card.Power.PowerTask = new CustomTask((game, owner, source, target, stack) =>
                {
                    if (target is not Minion || target.Zone != owner.BoardZone) return;
                    var copies = owner.DeckZone.OfType<Minion>().Where(m => m.Card.IsSameCardAs(target.Card)).ToArray();
                    foreach (var copy in copies)
                    {
                        if (owner.BoardZone.IsFull) break;
                        if (copy.Zone == owner.DeckZone && Generic.RemoveFromZone(owner, copy))
                            Generic.SummonBlock(game, copy, -1, source);
                    }
                });
            });
        }

        private static ISimpleTask EarlyBuff(string id, bool self = false) =>
            new CustomTask((game, owner, source, target, stack) =>
            {
                if ((self ? source : target) is Minion minion && minion.Zone == minion.Controller.BoardZone)
                    Generic.AddEnchantmentBlock(game, game.MatchCard(Cards.FromId(id)), (IPlayable)source, minion);
            });

        internal static bool EarlySpellLifesteal(Controller owner) =>
            owner.Game.UsesCurrentPrintings && owner.BoardZone.AnyInteractable(m =>
                m.Card.Id == "OG_209" && DeathContextRules.Active(m) && IsCurrentDefinition(m.Card));

        internal static void EarlyOverheal(ICharacter target)
        {
            if (target is not Minion minion || !minion.Game.UsesCurrentPrintings || minion.Game.State != State.RUNNING ||
                !DeathContextRules.Active(minion) || !IsCurrentDefinition(minion.Card)) return;
            ISimpleTask task = ConstructedIds.EffectId(minion.Card.Id) switch
            {
                "AT_011" => new AddEnchantmentTask("AT_011e", EntityType.SOURCE),
                "CFM_606" => new SummonTask("CFM_606t", SummonSide.RIGHT),
                _ => null
            };
            if (task == null) return;
            var game = minion.Game;
            game.TaskQueue.StartEvent();
            try
            {
                game.TaskQueue.Execute(task, minion.Controller, minion, null, historyTrigger: true);
                game.ProcessTasks();
            }
            finally { game.TaskQueue.EndEvent(); }
        }
    }
}
