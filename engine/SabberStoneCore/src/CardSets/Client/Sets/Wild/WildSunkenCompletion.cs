using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class WildSunkenCompletion
    {
        private const int Arcane = 1, Fire = 2, Frost = 3, Nature = 4, Holy = 5;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Power power, params PlayReq[] requirements)
            {
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    if (requirements.Length != 0) card.SetPlayRequirements(requirements.ToDictionary(r => r, r => 0));
                    card.Power = power;
                    if (power.RetainInHeldForm) card.CopyHandTrigger = card.ExpiresOnHandExit = true;
                });
            }

            Add(71709, "TSC_023", new Power
            {
                PowerTask = new DecisionSpellTask("wild/TSC_023/v1",
                    new DamageTask(2, EntityType.TARGET, spellDmg: true),
                    new CustomTask((g, c, s, t, k) => k.Flag = WildSunkenBatch.HeldNagaPlays(g, c, s) > 0),
                    new FlagTask(false, EffectContext.Task(_ => TaskState.STOP)),
                    new CustomTask((g, c, s, t, k) => g.DeathProcessingAndAuraUpdate()),
                    new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board, SelectorSide.Enemy,
                        includeHeroes: true, excludePlayTarget: true, ifEmpty: EmptySelectorAction.StopRecipe)),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        int id = g.Resolution.CurrentEffect.LastSelectionEntityId;
                        if (id != 0) new EffectContext(g, c.Id, s.Id, stack: k).Damage(id, 2, spellDamage: true);
                    }))
            }, PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_ENEMY_TARGET);

            Add(71996, "TSC_620", new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(Siren)
                }
            });
            Add(72423, "TSC_635", new Power
            {
                Aura = new Aura(AuraType.HAND, new Effect(GameTag.COST, EffectOperator.SUB, 1))
                {
                    Condition = new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == Nature)
                },
                Trigger = AfterCast(new ArmorTask(3), Frost)
            });
            Add(72585, "TSC_635e", new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });
            Add(78113, "TSC_074", new Power { Trigger = AfterCast(new CustomTask(Kotori), Holy) });

            Add(72024, "TID_709", Nazjar());
            Add(72032, "TID_709t", Nazjar(new CustomTask((g, c, s, t, k) =>
            {
                foreach (var spell in c.HandZone.OfType<Spell>().ToArray())
                    Generic.AddEnchantmentBlock(g, Cards.FromId("TID_709e"), (IPlayable)s, spell);
            })));
            Add(78378, "TID_709e", new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });
            Add(72033, "TID_709t2", Nazjar(new CustomTask(NazjarFire)),
                PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET);
            Add(72034, "TID_709t3", Nazjar(new ArmorTask(8)));

            Add(85810, "TID_744", new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/TID_744/v1",
                    new DiscoverThenContinueTask(DiscoverEntitySource.EnemyHand),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        var card = k.Playables?.LastOrDefault();
                        if (card?.Zone == c.Opponent.HandZone)
                            PlayLockRules.LockHand(card, (IPlayable)s, "TID_744e");
                    }))
            });
            Add(85812, "TID_744e", new Power { Trigger = PlayLockRules.Expiry() });

            Add(72007, "TSC_032", new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/TSC_032/v1",
                    new DiscoverThenContinueTask("TSC_032t", "TSC_032t2"), new CustomTask(ResolveOption)),
                Trigger = new Trigger(TriggerType.CAST_SPELL)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    OwnerCondition = new SelfCondition(p => p is Minion body && Armed(body, "TSC_032t2") != null),
                    FastExecution = true,
                    SingleTask = new CustomTask(CounterSpell)
                }
            });
            Add(72001, "TSC_032t", new Power { PowerTask = new CustomTask(ArmCounter) });
            Add(72003, "TSC_032t2", new Power { PowerTask = new CustomTask(ArmCounter) });
            Add(85926, "TSC_032e3", new Power { RetainEnchantmentActor = true });

            Add(72495, "TSC_934", new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/TSC_934/v1",
                    new DiscoverThenContinueTask(PlunderOffers),
                    new CustomTask(ResolveOption))
            });
            Add(77381, "TSC_934t", new Power { PowerTask = new CustomTask((g, c, s, t, k) => TakeCards(g, c, true)) });
            Add(77503, "TSC_934t2", new Power { PowerTask = new CustomTask((g, c, s, t, k) => TakeCards(g, c, false)) });
            Add(77504, "TSC_934t3", new Power { PowerTask = new CustomTask(TakeShip) });

            Add(72923, "TSC_641", new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/TSC_641/v1",
                    new DiscoverThenContinueTask((g, c, s, k) => WildSunkenBatch.HeldCastCount(g, c, s, 0) >= 3
                        ? new[] { "TSC_641ta", "TSC_641tb", "TSC_641tc", "TSC_641td" }.Select(Cards.FromId).ToArray()
                        : Array.Empty<Card>()),
                    new CustomTask((g, c, s, t, k) =>
                    {
                        if (k.Playables?.LastOrDefault() is IPlayable relic)
                            Generic.AddHandPhase(c, Entity.FromCard(c, relic.Card, Created(s)));
                    }))
            });
            Add(73732, "TSC_641ta", new Power
            {
                HandEntryTask = new CustomTask((g, c, s, t, k) => HandProgressRules.EnrollHeldForm((IPlayable)s, "TSC_641tae"))
            });
            Add(73803, "TSC_641tae", new Power
            {
                RetainInHeldForm = true,
                Enchant = new Enchant(GameTag.SHIFTING_SPELL, EffectOperator.SET, 1),
                Trigger = AfterCast(new CustomTask(Ring))
            });
            Add(73734, "TSC_641tb", new Power { PowerTask = new CustomTask(Horn) });
            Add(73735, "TSC_641tc", new Power
            {
                Trigger = AfterCast(new CustomTask((g, c, s, t, k) =>
                {
                    if (s is not Weapon weapon || c.Hero.Weapon != weapon) return;
                    new DamageTask(2, EntityType.OP_HERO).Process(g, c, s, t, k);
                    weapon.Damage++;
                }))
            });
            Add(73736, "TSC_641td", new Power
            {
                PowerTask = ComplexTask.Create(new CustomTask(Tidestone), new DrawTask(2))
            });
            Add(73731, "TSC_641tde", new Power { Enchant = new Enchant(Effects.SetCost(1)) });
        }

        private static EntityData Created(IEntity source) => new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id };

        private static Trigger AfterCast(ISimpleTask task, int school = 0, bool inHand = false)
        {
            var trigger = new Trigger(TriggerType.AFTER_CAST) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = task };
            if (inHand) trigger.TriggerActivation = TriggerActivation.HAND;
            if (school != 0) trigger.Condition = new SelfCondition(p => p.Card[GameTag.SPELL_SCHOOL] == school);
            return trigger;
        }

        internal static int FireBonus(Controller c) => 2 * c.BoardZone.CountInteractable(m =>
            !m.IsDead && !m.ToBeDestroyed && !m.IsSilenced && m.Card.IsSameCardAs(Cards.FromId("TSC_635")));

        private static void Siren(Game g, Controller c, IEntity s, IPlayable played, TaskStack k)
        {
            if (s == played || played == null || s.Zone != c.BoardZone || s is not Minion { IsSilenced: false, IsDead: false }) return;
            bool spell = s[GameTag.TAG_SCRIPT_DATA_NUM_2] != 0;
            if (spell ? played is not Spell { IsCountered: false } : played is not Minion m || !m.IsRace(Race.NAGA)) return;
            s[GameTag.TAG_SCRIPT_DATA_NUM_2] = spell ? 0 : 1;
            new EffectContext(g, c.Id, s.Id, stack: k).RefreshMana(2);
        }

        private static Power Nazjar(ISimpleTask battlecry = null) => new Power
        {
            PowerTask = battlecry,
            Trigger = AfterCast(new CustomTask((g, c, s, t, k) =>
            {
                if (s is not Minion held || held.Zone != c.HandZone || t is not Spell { IsCountered: false }) return;
                string next = t.Card[GameTag.SPELL_SCHOOL] switch
                {
                    Arcane => "TID_709t",
                    Fire => "TID_709t2",
                    Frost => "TID_709t3",
                    _ => null
                };
                if (next != null && !held.Card.IsSameCardAs(Cards.FromId(next)))
                    Generic.ChangeEntityBlock(c, held, Cards.FromId(next), true);
            }), inHand: true)
        };

        private static void NazjarFire(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            if (t is not Minion enemy || enemy.Zone != c.Opponent.BoardZone) return;
            var neighbors = enemy.GetAdjacentMinions().Where(m => !m.Untouchable && !m.IsDead).ToArray();
            var effect = new EffectContext(g, c.Id, s.Id, stack: k);
            effect.Damage(enemy.Id, 5);
            foreach (var m in neighbors) effect.Damage(m.Id, 2);
        }

        private static void Kotori(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            if (t is not Spell { IsCountered: false } spell || spell[Generic.FriendlyMinionSpellTarget] != s.Id ||
                s is not Minion owner || owner.Zone != c.BoardZone || owner.IsDead || owner.IsSilenced) return;
            var legal = c.BoardZone.Interactable.Where(m => m != owner && !m.IsDead && spell.IsValidPlayTarget(m) &&
                (spell.Card.SourceTargetingPredicate == null || spell.Card.SourceTargetingPredicate(spell, m))).ToArray();
            if (legal.Length == 0) return;
            int branch = c.PlayHistory.LastOrDefault(p => p.SourceId == spell.Id).SubOption;
            Generic.CastAutomaticSpell(c, g, (Spell)Entity.FromCard(c, spell.Card, Created(s)), Pick(g, legal), branch, lockedTarget: true);
        }

        // Resolve a choice as part of its original Battlecry. It isn't a spell cast.
        private static void ResolveOption(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            var option = k.Playables?.LastOrDefault();
            option?.Power.PowerTask.Process(g, c, s, option, k);
        }

        private static void ArmCounter(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            if (s is not Minion body || body.Zone != c.BoardZone || body.IsDead || body.IsSilenced) return;
            // Both choices show the same actor. Its private link survives attachment copies and snapshots.
            var actor = Enchantment.GetInstance(c, body, body, Cards.FromId("TSC_032e3"));
            actor[PayloadRules.Link] = t.Id;
        }

        private static Enchantment Armed(Minion body, string option)
        {
            if (body.IsDead || body.IsSilenced || body.ToBeDestroyed || body.Untouchable ||
                body.Zone != body.Controller.BoardZone) return null;
            return body.AppliedEnchantments?.FirstOrDefault(a => a.Card.IsSameCardAs(Cards.FromId("TSC_032e3")) &&
                body.Game.IdEntityDic.TryGetValue(a[PayloadRules.Link], out var pick) &&
                pick.Card.IsSameCardAs(Cards.FromId(option)));
        }

        internal static Enchantment MinionCounter(Minion played)
        {
            Enchantment first = null;
            foreach (var body in played.Controller.Opponent.BoardZone.Interactable)
            {
                if (body.AppliedEnchantments == null) continue;
                var actor = Armed(body, "TSC_032t");
                if (actor != null && (first == null || actor.OrderOfPlay < first.OrderOfPlay)) first = actor;
            }
            return first;
        }

        private static void CounterSpell(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            if (s is not Minion body || t is not Spell { IsCountered: false } spell) return;
            var actor = Armed(body, "TSC_032t2");
            if (actor == null) return;
            actor.Remove();
            new SetGameTagTask(GameTag.CANT_PLAY, 1, EntityType.TARGET).Process(g, c, s, spell, k ?? new TaskStack());
            Trigger.InvalidateAll(g);
        }

        private static Card[] PlunderOffers(Game g, Controller c, IEntity s, TaskStack k)
        {
            // A bounced and replayed Pirate keeps its earlier summon. Exclude only this incarnation.
            long current = g.HistoryFacts.Board(s.Id)?.Incarnation ?? 0;
            int others = g.HistoryFacts.Query.Summons().Count(f => f.ControllerId == c.Id &&
                f.Incarnation != current && (f.Races.Contains(Race.PIRATE) || f.Races.Contains(Race.ALL)));
            return others < 7 ? Array.Empty<Card>() :
                new[] { "TSC_934t", "TSC_934t2", "TSC_934t3" }.Select(Cards.FromId).ToArray();
        }

        private static T Pick<T>(Game g, T[] pool)
        {
            if (pool.Length == 1) return pool[0];
            g.OnRandomHappened(true);
            return pool[g.Random.Next(pool.Length)];
        }

        private static void TakeCards(Game g, Controller c, bool deck)
        {
            for (int i = 0; i < (deck ? 5 : 2); i++)
            {
                var cards = deck ? c.Opponent.DeckZone.ToArray() : c.Opponent.HandZone.ToArray();
                if (cards.Length == 0) break;
                var stolen = Pick(g, cards);
                stolen.Zone.Remove(stolen);
                stolen.Controller = c;
                stolen[GameTag.CONTROLLER] = c.PlayerId;
                Generic.AddHandPhase(c, stolen);
            }
        }

        private static void TakeShip(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
            if (enemies.Length == 0) return;
            int attack = enemies.Max(m => m.AttackDamage);
            var ship = Pick(g, enemies.Where(m => m.AttackDamage == attack).ToArray());
            new ControlTask(EntityType.TARGET).Process(g, c, s, ship, k);
        }

        private static void Ring(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            if (s is not Enchantment actor || actor.Target is not Spell ring || ring.Zone != c.HandZone ||
                t is not Spell { IsCountered: false } spell || ring == spell) return;
            var copy = HandProgressRules.TransformHeld(ring, spell.Card, actor);
            if (copy == null) return;
            ObjectiveRules.CopyComposition(spell, copy);
            Generic.AddEnchantmentBlock(g, Cards.FromId("TSC_641tde"), spell, copy);
        }

        private static void Horn(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c).All.Where(card =>
                card.Implemented && card.Type == CardType.MINION && card[(GameTag)2247] == 1 &&
                card.ColossalAppendageIds?.Count > 0).ToArray();
            if (pool.Length == 0) return;
            var body = Entity.FromCard(c, Pick(g, pool), Created(s));
            Generic.AddHandPhase(c, body);
            if (body.Zone == c.HandZone) Generic.AddEnchantmentBlock(g, Cards.FromId("TSC_641tde"), (IPlayable)s, body);
        }

        private static void Tidestone(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Deck, s, c).All
                .Where(card => card.Implemented && card.Type == CardType.SPELL && !card.IsSameCardAs(s.Card)).ToArray();
            if (pool.Length == 0) return;
            for (int i = 0; i < 5 && !c.DeckZone.IsFull; i++)
            {
                var spell = Entity.FromCard(c, Pick(g, pool), Created(s));
                Generic.AddEnchantmentBlock(g, Cards.FromId("TSC_641tde"), (IPlayable)s, spell);
                Generic.ShuffleIntoDeck(c, s, spell);
            }
        }
    }
}
