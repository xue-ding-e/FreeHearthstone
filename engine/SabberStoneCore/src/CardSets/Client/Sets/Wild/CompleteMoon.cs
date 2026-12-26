using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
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
    internal static class CompleteMoon
    {
        private static readonly CardDefinitionSet PieceCards = new CardDefinitionSet();
        private static readonly CardDefinitionSet OptionalOverload = new CardDefinitionSet();
        private const GameTag Pieces = (GameTag)42000;
        private const GameTag BothSpells = (GameTag)42001;

        internal static void Apply(Action<int, string, Action<Card>> add, Action<string, string> corrupt)
        {
            void Effect(int dbf, string id, ISimpleTask task) =>
                add(dbf, id, card => card.Power = new Power { PowerTask = task });

            Effect(61162, "DMF_516", new DecisionBattlecryTask("wild/DMF_516/v1",
                new DiscoverThenContinueTask(DiscoverEntitySource.Deck), new CustomTask(DrawCopies)));

            add(63280, "DMF_074a", null);
            add(63281, "DMF_074b", null);
            Effect(61640, "DMF_074", new DecisionBattlecryTask("wild/DMF_074/v1",
                new DiscoverThenContinueTask((g, c, s, k) => s.Controller == c
                    ? new[] { Cards.FromId("DMF_074a"), Cards.FromId("DMF_074b") }
                    : Array.Empty<Card>()), new CustomTask(Rotate)));

            add(61650, "DMF_075a", null);
            add(61651, "DMF_075a2", null);
            Effect(61649, "DMF_075", new DecisionSpellTask("wild/DMF_075/v1",
                new DiscoverThenContinueTask(WeightChoices), new CustomTask(CheckWeight)));

            add(61839, "DMF_088", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = AfterAttackRules.Register(card.AssetId, SecretChoice(), new CustomTask(CastSecret))
                }
            });
            // WildSpecialTailBatch owns the two-step Corrupted token.
            corrupt("DMF_105", "DMF_105t");
            Effect(61291, "DMF_105", new DecisionSpellTask("wild/DMF_105/v1",
                SecretChoice(), new CustomTask(CastSecret)));
            Effect(61306, "DMF_195", new DecisionSpellTask("wild/DMF_195/v1",
                new DiscoverThenContinueTask((g, c, s, k) => Sample(g, ClassPool(g, c, s)
                    .Where(card => card.Type == CardType.SPELL)), DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = TakeOffer(c, k);
                    if (chosen != null) HealingRules.Heal((IPlayable)s, new[] { c.Hero }, chosen.Card.Cost);
                })));

            // The CORE reprint owns the discount actor and the declared Outcast pool.
            Effect(61939, "YOP_001", new DecisionSpellTask("wild/YOP_001/v1",
                new DiscoverThenContinueTask(CoreCostPools.Outcast(), recipeDbfId: IllidariStudies.DbfId),
                new CustomTask((g, c, s, t, k) => TakeOffer(c, k)),
                new AddEnchantmentTask("YOP_001e", EntityType.CONTROLLER)));

            add(71162, "YOP_018e", card => card.Power = new Power { RetainEnchantmentActor = true });
            add(61956, "YOP_018", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/YOP_018/v1",
                    new DiscoverThenContinueTask((g, c, s, k) => Sample(g,
                        Cards.RandomPool(g, PoolDestination.Hand, s, c).All.Where(DualClassSpell)),
                        DiscoverRealRules.PrepareDiscover),
                    new CustomTask(RememberSpell)),
                Trigger = SpellburstRules.AfterSpell(new CustomTask(RecallSpells))
            });

            add(63148, "YOP_024t", null);
            add(61962, "YOP_024", card =>
            {
                OptionalOverload.Add(card);
                card.Power = new Power { PowerTask = new DecisionSpellTask("wild/YOP_024/v1",
                    new DiscoverThenContinueTask(GuidanceOffers), new CustomTask(ResolveGuidance)) };
            });
            Effect(61967, "YOP_029", new DecisionSpellTask("wild/YOP_029/v1",
                new DiscoverThenContinueTask(PouchOffers, DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) => TakeOffer(c, k))));

            add(61955, "YOP_017", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.DRAW)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    Condition = new SelfCondition(p => p.Controller.NumCardsDrawnThisTurn == 2 &&
                        p.Zone == p.Controller.HandZone),
                    FastExecution = true,
                    SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, k) =>
                        Generic.ChangeEntityBlock(t.Controller, t, Cards.FromId("EX1_014t"), true)))
                }
            });
            add(67182, "DMF_236t", card => card.Power = new Power { RetainEnchantmentActor = true });
            add(61187, "DMF_236", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.CAST_SPELL)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    Condition = new SelfCondition(p => p is Spell cast && !cast.IsCountered),
                    FastExecution = true,
                    SingleTask = ComplexTask.Secret(new CustomTask(ReplaceSpell))
                }
            });
            RegisterShattered(add);
        }

        private static Card[] Sample(Game game, IEnumerable<Card> candidates, int count = 3) =>
            DiscoverRealRules.Take(CardIdentity.Distinct(candidates.ToArray()).ToList(), count, game).ToArray();

        private static IEnumerable<Card> ClassPool(Game game, Controller c, IEntity source)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, c);
            return pool.WithoutSource(pool.ClassAndNeutral(c.HeroClass), source);
        }

        private static IPlayable TakeOffer(Controller c, TaskStack stack)
        {
            var pick = stack.Playables?.LastOrDefault();
            if (pick == null || !Generic.RemoveFromZone(c, pick)) return null;
            Generic.AddHandPhase(c, pick);
            return pick;
        }

        private static void DrawCopies(Game game, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            // Snapshot the physical copies before any draw can transform one or shuffle more into the deck.
            foreach (var card in c.DeckZone.Where(p => p.Card.IsSameCardAs(chosen.Card)).ToArray())
                if (card.Zone == c.DeckZone && game.State != State.COMPLETE) Generic.Draw(c, card);
        }

        private static Card[] WeightChoices(Game game, Controller c, IEntity source, TaskStack stack)
        {
            var drawn = Generic.Draw(c);
            if (drawn == null || c.DeckZone.IsEmpty || game.State == State.COMPLETE) return Array.Empty<Card>();
            stack.Number = drawn.Card.Cost;
            return new[] { Cards.FromId("DMF_075a"), Cards.FromId("DMF_075a2") };
        }

        private static void CheckWeight(Game game, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            var guess = stack.Playables?.LastOrDefault();
            if (guess == null || c.DeckZone.IsEmpty) return;
            var top = c.DeckZone[c.DeckZone.NextDrawIndex()];
            bool more = guess.Card.IsSameCardAs(Cards.FromId("DMF_075a"));
            if (more ? top.Card.Cost > stack.Number : top.Card.Cost < stack.Number) Generic.Draw(c, top);
        }

        private static DiscoverThenContinueTask SecretChoice() =>
            new DiscoverThenContinueTask((g, c, s, k) =>
            {
                var pool = Cards.RandomPool(g, PoolDestination.Hand, s, c);
                bool Available(Card card) => card.IsSecret && !c.SecretZone.HasSameCard(card);
                var secrets = pool.ClassAndNeutral(c.HeroClass).Where(card => card.IsSecret).ToArray();
                if (secrets.Length == 0) secrets = pool.ClassAndNeutral(s.Card.Class).ToArray();
                return Sample(g, secrets.Where(Available));
            }, DiscoverRealRules.PrepareDiscover);

        private static void CastSecret(Game game, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            if (stack.Playables?.LastOrDefault() is Spell secret && Generic.RemoveFromZone(c, secret))
                Generic.CastSpell(c, game, secret, null, 0);
        }

        private static bool DualClassSpell(Card card)
        {
            int classes = card[GameTag.MULTIPLE_CLASSES];
            int remaining = classes & (classes - 1);
            return card.Type == CardType.SPELL && remaining != 0 && (remaining & (remaining - 1)) == 0;
        }

        private static void RememberSpell(Game game, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = TakeOffer(c, stack);
            if (chosen != null && source is Minion body && body.Zone == c.BoardZone && !body.IsSilenced)
                Generic.AddEnchantmentBlock(game, Cards.FromId("YOP_018e"), body, body, capturedCard: chosen.Card);
        }

        private static void RecallSpells(Game game, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            // Each battlecry leaves its own captured printing, including when the same spell was picked twice.
            if (source.AppliedEnchantments == null) return;
            foreach (var actor in source.AppliedEnchantments.Where(e => e.Card.IsSameCardAs(Cards.FromId("YOP_018e"))).ToArray())
                if (actor.CapturedCard != null)
                    Generic.AddHandPhase(c, Entity.FromCard(c, actor.CapturedCard, creator: (IPlayable)source));
        }

        private static Card[] GuidanceOffers(Game game, Controller c, IEntity source, TaskStack stack)
        {
            source.NativeTags.Remove(BothSpells);
            var options = Sample(game, ClassPool(game, c, source).Where(card => card.Type == CardType.SPELL), 2);
            if (options.Length != 2) return options;
            stack.Number = options[0].AssetId;
            stack.Number1 = options[1].AssetId;
            return options.Append(Cards.FromId("YOP_024t")).ToArray();
        }

        private static void ResolveGuidance(Game game, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            if (!chosen.Card.IsSameCardAs(Cards.FromId("YOP_024t")))
            {
                TakeOffer(c, stack);
                return;
            }
            source.NativeTags[BothSpells] = 1;
            foreach (int dbf in new[] { stack.Number, stack.Number1 })
                Generic.AddHandPhase(c, Entity.FromCard(c, Cards.FromAssetId(dbf), creator: (IPlayable)source));
        }

        internal static bool SkipOptionalOverload(IPlayable source) =>
            OptionalOverload.Includes(source.Card) && !source.NativeTags.Remove(BothSpells);

        private static Card[] PouchOffers(Game game, Controller c, IEntity source, TaskStack stack)
        {
            var best = ClassPool(game, c, source).Where(card => card.Cost <= c.RemainingMana)
                .GroupBy(card => card.Cost).OrderByDescending(group => group.Key).FirstOrDefault();
            return best == null ? Array.Empty<Card>() : Sample(game, best);
        }

        private static void Rotate(Game game, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            // If the first rotation gave Silas away, his original controller no longer directs
            // the repeated battlecry. The ordinary activation always waits for its printed choice.
            bool clockwise = source.Controller != c ? game.Random.Next(2) == 0
                : chosen.Card.IsSameCardAs(Cards.FromId("DMF_074a"));
            Adventures.DalaranHeist.HeistCardScripts.RotateMinions(c, source, clockwise);
        }

        private static void ReplaceSpell(Game game, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Spell spell)) return;
            // The paid cost survives hand exit, including an actual zero-cost play. Only
            // the exact original printing is excluded here. Its CORE counterpart may still roll.
            int cost = spell[GameTag.TAG_LAST_KNOWN_COST_IN_HAND];
            var options = Cards.RandomPool(game, PoolDestination.Other, source, spell.Controller).All
                .Where(card => card.Type == CardType.SPELL && card.Cost == cost &&
                    !ReferenceEquals(card, spell.Card)).ToArray();
            if (options.Length == 0)
            {
                spell.IsCountered = true;
                return;
            }
            game.OnRandomHappened(true);
            Card replacement = options[game.Random.Next(options.Length)];
            Generic.ChangeEntityBlock(spell.Controller, spell, replacement, true);
            Generic.AddEnchantmentBlock(game, Cards.FromId("DMF_236t"), (IPlayable)source, spell);
            spell.CardTarget = 0;
        }

        private static void RegisterShattered(Action<int, string, Action<Card>> add)
        {
            void Piece(int dbf, string id, int bit, ISimpleTask task, params PlayReq[] requirements)
            {
                add(dbf, id, card =>
                {
                    if (requirements.Length != 0)
                        card.SetPlayRequirements(requirements.ToDictionary(req => req,
                            req => req == PlayReq.REQ_NUM_MINION_SLOTS ? 1 : 0));
                    PieceCards.Add(card);
                    card.Power = new Power
                    {
                        HandEntryTask = new CustomTask((g, c, s, t, k) => ShowProgress(c, s)),
                        PowerTask = new CustomTask((game, c, source, target, stack) =>
                        {
                            task.Process(game, c, source, target, stack);
                            // Progress belongs to the caster, even if a piece was stolen or cast by an effect.
                            int seen = c[Pieces] | bit;
                            if (seen != 15) c.NativeTags[Pieces] = seen;
                            else
                            {
                                c.NativeTags.Remove(Pieces);
                                Shuffle(c, (IPlayable)source, "DMF_254");
                            }
                            foreach (var held in c.HandZone)
                                if (PieceCards.Includes(held.Card)) ShowProgress(c, held);
                        })
                    };
                });
            }

            add(61503, "DMF_254", card =>
            {
                StartOfGameRules.Declare(card, BreakApart, neverOpening: true);
                card.Power = new Power { PowerTask = SplitHits.Inline(30,
                    ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1), deathProcessing: false) };
            });
            Piece(61873, "DMF_254t3", 1, SplitHits.Inline(7,
                ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1), deathProcessing: false, spellDmg: true));
            Piece(61874, "DMF_254t4", 2, new DamageTask(3, EntityType.ALLMINIONS, spellDmg: true));
            Piece(61875, "DMF_254t5", 4, new SummonTask("DMF_254t5t"), PlayReq.REQ_NUM_MINION_SLOTS);
            add(61879, "DMF_254t5t", null);
            Piece(61877, "DMF_254t7", 8, new DestroyTask(EntityType.TARGET),
                PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET);
        }

        private static void ShowProgress(Controller c, IEntity piece)
        {
            int count = 0;
            for (int mask = c[Pieces]; mask != 0; mask &= mask - 1) count++;
            piece[GameTag.TAG_SCRIPT_DATA_NUM_1] = count;
        }

        private static void BreakApart(IPlayable source)
        {
            var c = source.Controller;
            if (source.Zone != c.DeckZone) return;
            c.SetasideZone.Add(c.DeckZone.Remove(source));
            foreach (string id in new[] { "DMF_254t3", "DMF_254t4", "DMF_254t5", "DMF_254t7" })
                Shuffle(c, source, id);
        }

        private static void Shuffle(Controller c, IPlayable source, string id)
        {
            Generic.ShuffleIntoDeck(c, source, Entity.FromCard(c, Cards.FromId(id), creator: source),
                revealGenerated: true);
        }
    }
}
