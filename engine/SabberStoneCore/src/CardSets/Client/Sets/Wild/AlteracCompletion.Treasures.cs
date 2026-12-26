using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static partial class AlteracCompletion
    {
        // Ordered bit positions belong to the saved decision recipe. The finished weapon is never an offer.
        private static readonly int[] TreasureDbfs =
        {
            75790, 75791, 75794, 75795, 75796, 75797, 75798, 75799, 75854, 75801, 75802, 75853, 75804,
            75806, 75816, 75821, 75822, 75824, 75826, 75827, 75829, 75830, 81895,
            75831, 75832, 75833, 82089, 82090
        };

        // The experimental Rogue deck also includes the completed weapon and
        // omits Mutating Injection, Pure Cold and Clockwork Assistant.
        internal static Card[] ExperimentalTreasures() => TreasureDbfs
            .Where(dbf => dbf != 75791 && dbf != 75795 && dbf != 75802)
            .Append(82091).Select(Cards.FromAssetId).ToArray();

        private static void RegisterTreasures(Action<int, string, Action<Card>> add)
        {
            void PowerOf(int dbf, string suffix, Power power) =>
                add(dbf, "ONY_005" + suffix, card => card.Power = power);

            void Targeted(int dbf, string suffix, ISimpleTask task, bool battlecry = false, PlayReq? side = null)
            {
                add(dbf, "ONY_005" + suffix, card =>
                {
                    var requirements = new Dictionary<PlayReq, int>
                    {
                        [battlecry ? PlayReq.REQ_TARGET_IF_AVAILABLE : PlayReq.REQ_TARGET_TO_PLAY] = 0,
                        [PlayReq.REQ_MINION_TARGET] = 0
                    };
                    if (side.HasValue) requirements[side.Value] = 0;
                    card.SetPlayRequirements(requirements);
                    card.Power = new Power { PowerTask = task };
                });
            }

            add(71684, "ONY_005", card =>
            {
                card.ConsumesHistory = true;
                card.PoweredUpWhen(CanCraft);
                var steps = new List<ISimpleTask> { new CustomTask(BeginCraft) };
                for (int pick = 0; pick < 5; pick++)
                {
                    // Crafting uses private three-way choices and does not charge Discover listeners.
                    steps.Add(new DiscoverThenContinueTask(Offers, (source, offer) =>
                        offer[Generic.PrivateDecisionOfferTag] = source.Controller.PlayerId));
                    steps.Add(new CustomTask(KeepTreasure));
                }
                steps.Add(new CustomTask(FinishCraft));
                card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/ONY_005/v1", steps.ToArray()) };
            });

            Targeted(75790, "ta1", new DestroyTask(EntityType.TARGET));
            Targeted(75791, "ta2", new AddEnchantmentTask("ONY_005ta2e", EntityType.TARGET));
            PowerOf(75792, "ta2e", new Power
            {
                Enchant = new Enchant(Effects.AttackHealth_N(4).Append(Effects.TauntEff).ToArray())
            });
            PowerOf(75794, "ta3", new Power
            {
                Trigger = new Trigger(TriggerType.TARGET)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (g.CurrentEventData?.EventTarget is Minion victim)
                            new SilenceTask(EntityType.TARGET).Process(g, c, s, victim, k);
                    })
                }
            });
            PowerOf(75795, "ta4", new Power
            {
                PowerTask = ComplexTask.Create(new DamageTask(8, EntityType.OP_HERO, spellDmg: true),
                    new CustomTask((g, c, s, t, k) => c.Opponent.Hero.IsFrozen = true))
            });
            Targeted(75796, "ta5", new CustomTask(Bubba), battlecry: true, side: PlayReq.REQ_ENEMY_TARGET);
            add(81861, "ONY_005ta5t", null);
            Targeted(75797, "ta6", new CustomTask(HolyBook));
            Targeted(75798, "ta7", new CustomTask(Crusty), battlecry: true);
            PowerOf(81909, "ta7e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true } });
            PowerOf(75799, "ta8", new Power { PowerTask = ComplexTask.Create(new DrawTask(2), new ArmorTask(4)) });
            PowerOf(75854, "ta9", new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Minion me && me.Zone == c.BoardZone && !me.IsDead && g.CurrentEventData?.EventTarget is Minion)
                            Generic.TransformBlock(c, Cards.FromId("ONY_005ta9t"), me);
                    })
                }
            });
            add(75835, "ONY_005ta9t", null);
            PowerOf(75801, "ta10", new Power { PowerTask = new CustomTask(Spyglass) });
            add(75802, "ONY_005ta11", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new MultiAura(new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD, SpellsCast),
                        new AdaptiveEffect(GameTag.HEALTH, EffectOperator.ADD, SpellsCast))
                };
            });
            PowerOf(75853, "ta12", new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, k) =>
                    {
                        if (s is Minion m && m.Zone == c.BoardZone && !m.IsDead && !c.BoardZone.IsFull)
                            Generic.Copy(c, s, m, Zone.PLAY, preserveBoardMinionState: true);
                    })
                }
            });
            PowerOf(75804, "ta13", new Power { PowerTask = new TransformMinionTask(EntityType.ALLMINIONS, 3) });

            PowerOf(75806, "tb1", new Power
            {
                Aura = new Aura(AuraType.HERO, "ONY_005tb1e")
            });
            PowerOf(75807, "tb1e", new Power
            {
                Enchant = new Enchant(new Effect(GameTag.IMMUNE_WHILE_ATTACKING, EffectOperator.ADD, 1))
            });
            Targeted(75816, "tb2", new AddEnchantmentTask("ONY_005tb2e", EntityType.TARGET));
            PowerOf(81896, "tb2e", new Power
            {
                Enchant = new Enchant(Effects.Rush, Effects.Windfury, new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1),
                    Effects.Lifesteal, new Effect(GameTag.POISONOUS, EffectOperator.SET, 1), Effects.TauntEff, Effects.StealthEff)
            });
            PowerOf(75821, "tb4", new Power
            {
                PowerTask = ComplexTask.Create(new SilenceTask(EntityType.OP_MINIONS), new DestroyTask(EntityType.OP_MINIONS))
            });
            PowerOf(75822, "tb5", new Power { PowerTask = new SummonTask("ONY_005tb5t", 3) });
            add(80534, "ONY_005tb5t", null);
            PowerOf(75824, "tb7", new Power { PowerTask = new AddEnchantmentTask("ONY_005tb7e", EntityType.MINIONS) });
            PowerOf(75825, "tb7e", new Power
            {
                DeathrattleTask = ComplexTask.Create(new RandomMinionTask(GameTag.RARITY, (int)Rarity.LEGENDARY),
                    new SummonTask(SummonSide.DEATHRATTLE))
            });
            Targeted(75826, "tb8", new CustomTask((g, c, s, t, k) => Copies(g, c, s, t, true)));
            PowerOf(81907, "tb8e", new Power { Enchant = new Enchant(Effects.SetAttackHealth(1)) });
            Targeted(75827, "tb9", new CustomTask((g, c, s, t, k) => Copies(g, c, s, t, false)), side: PlayReq.REQ_FRIENDLY_TARGET);
            PowerOf(81897, "tb9e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            PowerOf(75829, "tb12", new Power { PowerTask = new SummonTask("GVG_110t", 7) });
            PowerOf(75830, "tb13", new Power { DeathrattleTask = new SummonTask("ONY_005tb13", SummonSide.DEATHRATTLE) });
            Targeted(81895, "tb14", new CustomTask((g, c, s, t, k) =>
            {
                if (t is not Minion m) return;
                int health = m.Health;
                var ctx = new EffectContext(g, c.Id, s.Id, stack: k);
                ctx.Destroy(m.Id);
                ctx.Heal(c.Hero.Id, health);
            }));

            PowerOf(75831, "tc1", new Power { PowerTask = new CustomTask(Embers) });
            add(75832, "ONY_005tc2", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Deaths().Count()),
                    PowerTask = new DamageTask(7, EntityType.ENEMIES, spellDmg: true)
                };
            });
            PowerOf(75833, "tc3", new Power { PowerTask = new CustomTask(Horn) });
            add(82089, "ONY_005tc5", null);
            Targeted(82090, "tc6", new AddEnchantmentTask("ONY_005tc6e", EntityType.TARGET));
            PowerOf(82095, "tc6e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) });
            PowerOf(82091, "tc7", new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new DamageTask(4, EntityType.ENEMIES)
                }
            });
            PowerOf(82098, "tc7t", new Power { PowerTask = new CustomTask(ForgeWeapon) });
        }

        // The current Battlecry has no completed play yet. A bounced Dragon's previous play still counts.
        private static bool CanCraft(IPlayable p) => p.Game.HistoryFacts.Query.CompletedPlays()
            .Count(f => f.ControllerId == p.Controller.Id && f.CardType == CardType.MINION && f.DefinitionKnown
                && f.Definition.ReadDefinition().IsRace(Race.DRAGON)) >= 4;

        private static void BeginCraft(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            stack.Number4 = CanCraft((IPlayable)s) ? 0 : -1;
            if (stack.Number4 < 0) return;
            foreach (var card in c.DeckZone.ToArray()) RetireHidden(card);
        }

        private static void RetireHidden(IPlayable card)
        {
            CardStateBoundary.EnrollAttachments(card);
            card[CardStateBoundary.ReplacedHiddenZone] = (int)card.Zone.Type;
            card.Controller.SetasideZone.Add(card.Zone.Remove(card));
        }

        private static Card[] Offers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            if (stack.Number4 < 0) return Array.Empty<Card>();
            var pool = TreasureDbfs.Where((_, i) => (stack.Number4 & (1 << i)) == 0).Select(Cards.FromAssetId).ToArray();
            g.OnRandomHappened(true);
            return DiscoverTask.GetChoices(new[] { pool }, 3, g.Random);
        }

        private static void KeepTreasure(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (stack.Number4 < 0) return;
            int index = Array.IndexOf(TreasureDbfs, stack.Playables.Single().Card.AssetId);
            if (index < 0 || (stack.Number4 & (1 << index)) != 0) throw new InvalidOperationException("Invalid treasure choice.");
            stack.Number4 |= 1 << index;
        }

        private static void FinishCraft(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (stack.Number4 < 0) return;
            var chosen = TreasureDbfs.Where((_, i) => (stack.Number4 & (1 << i)) != 0).ToList();
            foreach (int dbf in chosen)
                for (int i = 0; i < 2; i++)
                    c.DeckZone.AddGenerated(Cards.FromAssetId(dbf), s);

            // The printed forging helper is a subeffect, not a cast or a sixth draft choice.
            if (chosen.Contains(82089) && chosen.Contains(82090))
                Cards.FromId("ONY_005tc7t").Power.PowerTask.Process(g, c, s, null, stack);
            // Replacing the deck does not trigger individual "shuffle a card into your deck" effects.
            c.DeckZone.Shuffle();
        }

        private static void ForgeWeapon(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var parts = c.DeckZone.Concat(c.HandZone).ToArray();
            var blades = parts.Where(p => p.Card.IsSameCardAs(Cards.FromId("ONY_005tc5"))).Take(2);
            var hilts = parts.Where(p => p.Card.IsSameCardAs(Cards.FromId("ONY_005tc6"))).Take(2);
            foreach (var pair in blades.Zip(hilts, (blade, hilt) => (blade, hilt)))
            {
                RetireHidden(pair.hilt);
                Generic.ChangeEntityBlock(c, pair.blade, Cards.FromId("ONY_005tc7"), true);
            }
        }

        private static void Bubba(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            var hounds = new List<Minion>();
            for (int i = 0; i < 6 && !c.BoardZone.IsFull; i++)
            {
                int id = ctx.Summon("ONY_005ta5t");
                if (g.IdEntityDic.TryGetValue(id, out var entity) && entity is Minion hound) hounds.Add(hound);
            }
            if (t is not Minion victim) return;
            foreach (var hound in hounds)
            {
                if (victim.IsDead || victim.Zone != c.Opponent.BoardZone || g.State != State.RUNNING) break;
                if (!hound.IsDead && hound.Zone == c.BoardZone)
                    new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, c, hound, victim, stack);
            }
        }

        private static void HolyBook(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion victim) return;
            var original = victim.Card;
            new SilenceTask(EntityType.TARGET).Process(g, c, s, victim, stack);
            new DestroyTask(EntityType.TARGET, forcedDeathPhase: true).Process(g, c, s, victim, stack);
            if (c.BoardZone.IsFull) return;
            var copy = (Minion)Generated(c, s, original);
            // Fresh text, with the same removable 10/10 stat enchantment as the deck-copy effect.
            Generic.AddEnchantmentBlock(g, Cards.FromId("DMF_055e"), (IPlayable)s, copy);
            Generic.SummonBlock(g, copy, -1, s);
        }

        private static void Crusty(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion victim || s is not Minion me) return;
            int attack = victim.AttackDamage, health = victim.Health;
            new DestroyTask(EntityType.TARGET).Process(g, c, s, victim, stack);
            if (me.Zone == c.BoardZone)
                Generic.AddEnchantmentBlock(g, Cards.FromId("ONY_005ta7e"), me, me, attack, health);
        }

        private static int SpellsCast(Playable p) => p.Game.HistoryFacts.Query.Casts()
            .Count(f => f.ControllerId == p.Controller.Id && f.Outcome == HistoryCastOutcome.Completed);

        private static void Spyglass(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var hand = c.Opponent.HandZone;
            if (hand.Count == 0 || c.HandZone.IsFull) return;
            var pick = hand[g.Random.Next(hand.Count)];
            g.OnRandomHappened(true);
            if (Generic.Copy(c, s, pick, Zone.HAND) is Playable copy)
                CostRules.AddModifier(copy, EffectOperator.SUB, 3);
        }

        private static void Copies(Game g, Controller c, IEntity s, IPlayable t, bool reflections)
        {
            if (t is not Minion m) return;
            if (!reflections) Generic.AddEnchantmentBlock(g, Cards.FromId("ONY_005tb9e"), (IPlayable)s, m);
            int count = reflections ? c.BoardZone.FreeSpace : 2;
            for (int i = 0; i < count && !c.BoardZone.IsFull && m.Zone == m.Controller.BoardZone; i++)
                Generic.Copy(c, s, m, Zone.PLAY, preserveBoardMinionState: true, initialize: copy =>
                {
                    if (reflections) Generic.AddEnchantmentBlock(g, Cards.FromId("ONY_005tb8e"), (IPlayable)s, copy);
                });
        }

        private static void Embers(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            for (int i = 0; i < 3 && g.State == State.RUNNING && c.Opponent.Hero.Health > 0; i++)
            {
                var targets = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).Cast<ICharacter>()
                    .Append(c.Opponent.Hero).ToArray();
                g.OnRandomHappened(true);
                new DamageTask(8, EntityType.TARGET, spellDmg: true).Process(g, c, s, targets.Choose(g.Random), stack);
            }
        }

        private static readonly string[] Annoying = { "ETC_109", "GVG_085", "BOT_911", "OG_145", "ETC_321" };

        private static void Horn(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            for (int n = c.BoardZone.FreeSpace; n > 0 && !c.BoardZone.IsFull; n--)
            {
                g.OnRandomHappened(true);
                ctx.Summon(Annoying.Choose(g.Random));
            }
        }
    }
}
