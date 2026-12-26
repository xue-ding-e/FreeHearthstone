using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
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
    internal static partial class WildBarrensComplete
    {
        internal static void Apply(Action<int, string, Action<Card>> add)
        {
            ConfigureGolems(add);
            add(62176, "BAR_080", card => TargetMinion(card, new CustomTask(SwapFromHand)));
            add(62879, "BAR_315", card => TargetMinion(card, new CustomTask(StealStats), enemy: true));
            add(65593, "BAR_315e1", card => card.Power = new Power { Enchant = Enchants.Enchants.AddAttackScriptTag });
            add(65594, "BAR_315e2", card => card.Power = new Power { Enchant = Enchants.Enchants.AddHealthScriptTag });
            add(68228, "BAR_315e3", card => card.Power = new Power
            {
                Enchant = new Enchant(ATK.Effect(EffectOperator.SUB, 0)) { UseScriptTag = true }
            });
            add(68229, "BAR_315e4", card => card.Power = new Power
            {
                Enchant = new Enchant(Health.Effect(EffectOperator.SUB, 0)) { UseScriptTag = true }
            });

            add(62811, "BAR_031", card => card.Power = new Power
            {
                Trigger = WildBarrensBatch.Frenzy(new CustomTask((g, c, s, t, stack) =>
                {
                    // Only the inherited base grows. Ordinary buffs and damage don't travel backwards.
                    var next = s.Card.WithBaseStats(s.Card.ATK + 2, s.Card.Health + 1);
                    Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, next, creator: s));
                }))
            });
            add(63274, "BAR_334", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = ComplexTask.Create(new CustomTask(ReviveFrenzy),
                    new DamageTask(1, EntityType.ALLMINIONS_NOSOURCE)) };
            });
            add(63070, "BAR_042", card => card.Power = new Power { PowerTask = new CustomTask(Protect) });
            add(63380, "BAR_081", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/63380/v1",
                    new DiscoverThenContinueTask(DiscoverEntitySource.EnemyDeck, DiscoverEntityAction.Select),
                    new CustomTask((g, c, s, t, stack) =>
                    {
                        var original = stack.Playables?.LastOrDefault();
                        if (original?.Zone != c.Opponent.DeckZone) return;
                        Generic.Copy(c, s, original, Zone.HAND);
                        Generic.Draw(c.Opponent, original);
                    }))
            });
            add(63591, "BAR_721", card => card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                    Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, Cards.FromId("BAR_721t"), creator: s)))
            });
            add(63593, "BAR_721t", card => card.Power = new Power
            {
                PowerTask = new CustomTask(FindMankrik),
                TopdeckTask = new CustomTask((g, c, s, t, stack) =>
                {
                    FindMankrik(g, c, s, t, stack);
                    if (s is Spell wife && wife.Zone == c.SetasideZone)
                        c.GraveyardZone.Add(c.SetasideZone.Remove(wife));
                    if (g.State == State.RUNNING) Generic.Draw(c);
                })
            });
            add(63594, "BAR_721t2", null);

            add(62976, "BAR_879", card => card.Power = new Power { PowerTask = new CustomTask(BecomeSoldiers) });
            add(62977, "BAR_879e", card => card.Power = new Power { RetainEnchantmentActor = true });
            add(63327, "BAR_879t", card => card.Power = new Power
            {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    var secret = PayloadRules.Entries(s, 1).FirstOrDefault()?.Card;
                    if (secret == null || c.SecretZone.IsFull || c.SecretZone.HasSameCard(secret)) return;
                    ComplexTask.PlaceSecret((Spell)Entity.FromCard(c, secret, creator: s));
                })
            });

            add(63219, "BAR_919", card =>
            {
                card.PoweredUpWhen(EmptyDeck);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    if (EmptyDeck((IPlayable)s) && !c.BoardZone.IsFull)
                        new SummonTask("BAR_919t").Process(g, c, s, null, stack);
                }) };
            });
            add(65578, "BAR_919t", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int count = c.BoardZone.FreeSpace;
                        if (count > 0) new SummonTask("BAR_914t3", count).Process(g, c, s, null, stack);
                    })
                }
            });

            add(63432, "WC_035", card => card.Dormant = new DormantDefinition(2, "WC_035e2", "WC_035e"));
            add(74915, "WC_035e2", card => card.Power = new Power());
            add(68190, "WC_035e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (s is not Enchantment helper || helper.Target is not Minion sleeper ||
                            // untouchable-ok: only the attached parent may generate dreams while asleep.
                            !sleeper.IsDormant || sleeper.Controller != c || sleeper.IsSilenced ||
                            !sleeper.AppliedEnchantments.Contains(helper)) return;
                        WildLegacyDragons.AddRandomDream(g, c, sleeper);
                    })
                }
            });
            ConfigureRogue(add);
        }

        private static bool EmptyDeck(IPlayable p) => p.Controller.DeckZone.Count == 0;

        private static void TargetMinion(Card card, ISimpleTask task, bool enemy = false)
        {
            var requirements = new Dictionary<PlayReq, int>
            {
                [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0, [PlayReq.REQ_MINION_TARGET] = 0
            };
            if (enemy) requirements[PlayReq.REQ_ENEMY_TARGET] = 0;
            card.SetPlayRequirements(requirements);
            card.Power = new Power { PowerTask = task };
        }

        private static void StealStats(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not Minion self || t is not Minion victim || victim.Untouchable || victim.IsDead) return;
            int Transfer(int own, int other) => own > other ? 0 : (other - own) / 2 + 1;
            int attack = Transfer(self.AttackDamage, victim.AttackDamage);
            int health = Transfer(self.Health, victim.Health);
            if (attack > 0)
            {
                Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_315e3"), self, victim, attack);
                Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_315e1"), self, self, attack);
            }
            if (health > 0)
            {
                Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_315e4"), self, victim, health);
                Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_315e2"), self, self, health);
                if (victim.Health <= 0) victim.ToBeDestroyed = true;
            }
        }

        private static void SwapFromHand(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (t is not Minion victim || victim.Untouchable || victim.IsDead || victim.Zone != victim.Controller.BoardZone) return;
            var owner = victim.Controller;
            int slot = victim.ZonePosition;
            var pool = owner.HandZone.OfType<Minion>().ToArray();
            // Reserve the incoming body before bouncing, even at ten cards. No candidate still means a bounce.
            var replacement = Pick(g, pool);
            if (replacement != null) owner.HandZone.Remove(replacement);
            if (!Generic.ReturnToHandFromEffect(s, victim))
            {
                if (replacement != null) owner.HandZone.Add(replacement);
                return;
            }
            if (replacement != null) Generic.SummonBlock(g, replacement, slot, s);
        }

        private static T Pick<T>(Game g, T[] pool) where T : class
        {
            if (pool.Length < 2) return pool.FirstOrDefault();
            g.OnRandomHappened(true);
            return pool[g.Random.Next(pool.Length)];
        }

        private static void ReviveFrenzy(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var dead = g.HistoryFacts.Query.FriendlyDeaths(c.Id)
                .Where(d => d.Definition.ReadDefinition()[GameTag.FRENZY] != 0).ToArray();
            int count = Math.Min(2, Math.Min(dead.Length, c.BoardZone.FreeSpace));
            if (count == 0) return;
            g.OnRandomHappened(dead.Length > 1);
            foreach (var death in dead.ChooseNElements(count, g.Random))
                if (!c.BoardZone.IsFull) ComplexTask.SummonRecordedDeath(c, s, death);
        }

        private static void Protect(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var spells = c.DeckZone.OfType<Spell>().ToArray();
            if (spells.Length == 0) return;
            int cost = spells.Max(x => x.Cost);
            var spell = Pick(g, spells.Where(x => x.Cost == cost).ToArray());
            Generic.Draw(c, spell);
            if (c.BoardZone.IsFull) return;
            var pool = Cards.RandomPool(g, PoolDestination.Summon, s, c).All
                .Where(card => card.Type == CardType.MINION && card.Cost == cost).ToArray();
            var chosen = Pick(g, pool);
            if (chosen != null) Generic.SummonBlock(g, (Minion)Entity.FromCard(c, chosen, creator: s), -1, s);
        }

        private static void FindMankrik(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c.BoardZone.IsFull) return;
            var attacker = (Minion)Entity.FromCard(c, Cards.FromId("BAR_721t2"), creator: s);
            Generic.SummonBlock(g, attacker, -1, s);
            if (attacker.Zone == c.BoardZone && !attacker.IsDead)
                new AttackTask(EntityType.SOURCE, EntityType.OP_HERO).Process(g, c, attacker, null);
        }

        private static void BecomeSoldiers(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var secrets = c.SecretZone.Where(secret => secret.IsSecret).ToList();
            if (secrets.Count > 1) { g.OnRandomHappened(true); secrets.Shuffle(g.Random); }
            foreach (var secret in secrets)
            {
                if (c.BoardZone.IsFull) break;
                secret.ActivatedTrigger?.Remove();
                c.SetasideZone.Add(c.SecretZone.Remove(secret));
                var soldier = (Minion)Entity.FromCard(c, Cards.FromId("BAR_879t"), creator: s);
                PayloadRules.StoreCard(soldier, 1, secret.Card,
                    PayloadPolicy.Copy | PayloadPolicy.Silence | PayloadPolicy.ShowOwner);
                Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_879e"), (IPlayable)s, soldier);
                Generic.SummonBlock(g, soldier, -1, s);
            }
        }
    }
}
