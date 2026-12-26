using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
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
    internal static class WildRlkCompletion
    {
        private const GameTag RommathUsed = (GameTag)42400, EvenPolarity = (GameTag)42401,
            Journey = (GameTag)42402, Seat = (GameTag)42403;
        private const int Souls = 84245, Questions = 87285, Options = 87286;

        internal static void Apply(Action<int, string, Action<Card>> add)
        {
            WildEffectHooks.SpellHeroLock = c => Has(c, "RLK_218e3");
            WildEffectHooks.HandCost = HandCost;
            // Register the guess recipe while loading definitions, even when the first game is a resumed question.
            var question = StateTaskList.Suspendable("wild/87285/guess/v1",
                new DiscoverThenContinueTask((g, c, s, stack) => PayloadRules.Entries(s, Options).Select(p => p.Card).ToArray(),
                    (s, offer) => offer[Generic.PrivateDecisionOfferTag] = s.Controller.PlayerId),
                new CustomTask(ResolveGuess));
            WildEffectHooks.BeforeTurnDraw = c => Guess(c, question);

            add(84245, "RLK_214", card =>
            {
                StartOfGameRules.ReserveBeforeDeal(card, Consume);
                StartOfGameRules.Declare(card, LeaveSouls);
            });
            add(84246, "RLK_214t", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("wild/84246/soul/v1",
                    new DiscoverThenContinueTask(SoulOffers, DiscoverRealRules.PrepareDiscover), new CustomTask(ReleaseSoul))
            });
            add(87285, "NX2_044", card => card.Power = new Power
            {
                PowerTask = new DecisionBattlecryTask("wild/87285/discover/v1",
                    new DiscoverThenContinueTask(OneCost, RememberOffer), new CustomTask(Sell))
            });
            add(84003, "RLK_803", card => card.Power = new Power { PowerTask = new CustomTask(Rommath) });
            add(84300, "RLK_608", card => card.Power = new Power { PowerTask = new CustomTask(Asvedon) });
            add(93434, "RLK_677", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TARGET)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    Condition = SelfCondition.IsSpellTargetingMinion,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (t is Spell spell && spell.Controller != c && spell.CardTarget != s.Id
                            && s is Minion m && m.Zone == c.BoardZone && !m.IsDead && !m.IsSilenced)
                            spell.CardTarget = m.Id;
                    })
                }
            });
            add(86557, "RLK_218", card =>
            {
                card.SetPrintedSpellPower(2);
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                    Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("RLK_218e3")).ExpireAtEndOfTurn()) };
            });
            add(99174, "RLK_218e3", card => card.Power = new Power { RetainEnchantmentActor = true });

            add(86722, "NX2_033", card =>
            {
                // Quoted at payment time so changing parity immediately updates existing and newly drawn cards.
                WildEffectHooks.TurnStarted = FlipPolarity;
                WildEffectHooks.CopyPolarity = (from, to) =>
                {
                    if (from[EvenPolarity] != 0 && to.Card.IsSameCardAs(card)) to[EvenPolarity] = 1;
                };
            });
            add(86317, "RLK_591", card => card.Power = new Power { DeathrattleTask = new CustomTask(Curse) });
            add(86615, "RLK_591e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(Countdown) }
            });
            add(130009, "RLK_591e1", card => card.Power = new Power { RetainEnchantmentActor = true });
            add(83089, "RLK_527", card => card.Power = new Power { PowerTask = new CustomTask(Timewarden) });
            add(83097, "RLK_527e2", card => card.Power = new Power
            {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.AFTER_SUMMON) { TriggerSource = TriggerSource.MINIONS, SingleTask = new CustomTask(Protect) },
                    new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(ExpireProtection) })
            });
            add(84399, "RLK_919", card => card.Power = new Power { PowerTask = new CustomTask(SendAway) });
            add(84420, "RLK_919e", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_START) { SingleTask = new CustomTask(Return) }
            });

            // The current print revives indefinitely. The two older noncollectible forms still have finite lives.
            void Phoenix(int dbf, string id, string egg) => add(dbf, id, card =>
                card.Power = new Power { DeathrattleTask = new SummonTask(egg) });
            void Egg(int dbf, string id, string body) => add(dbf, id, card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == 2),
                    SingleTask = new TransformTask(body, EntityType.SOURCE, clearNativeKeywords: true)
                }
            });
            Phoenix(93881, "RLK_604", "RLK_604t");
            Egg(84295, "RLK_604t", "RLK_604");
            Phoenix(93882, "RLK_604a", "RLK_604t2");
            Egg(93886, "RLK_604t2", "RLK_604b");
            add(93883, "RLK_604b", card => card.Power = new Power());
        }

        private static bool Has(Controller c, string id) =>
            c.AppliedEnchantments?.Any(e => e.Card.IsSameCardAs(Cards.FromId(id))) == true;

        // Reserve unique identities before the deal. Neither the consumed originals nor their replacements
        // may enter a mulligan. The pool belongs to the player, independent of the weapon or any one spell.
        private static void Consume(IPlayable weapon)
        {
            var c = weapon.Controller;
            var groups = c.DeckZone.Where(p => p is Minion && !StartOfGameRules.Excluded(p))
                .GroupBy(p => p.Card.Identity).ToList();
            foreach (var group in DiscoverRealRules.Take(groups, 3, c.Game))
            {
                var minion = group.ElementAt(c.Game.Random.Next(group.Count()));
                c.DeckZone.Remove(minion);
                minion.NativeTags.Remove(StartOfGameRules.Pending);
                PayloadRules.Retain(c, Souls, minion);
                minion[PayloadRules.Value] = weapon.Id;
                c.SetasideZone.Add(minion);
            }
        }

        private static void LeaveSouls(IPlayable weapon)
        {
            var c = weapon.Controller;
            foreach (var original in PayloadRules.Entries(c, Souls).Where(e => e[PayloadRules.Value] == weapon.Id))
                c.DeckZone.AddGenerated(Cards.FromId("RLK_214t"), weapon, shuffle: true);
        }

        private static Card[] SoulOffers(Game g, Controller c, IEntity s, TaskStack stack) =>
            DiscoverRealRules.Take(PayloadRules.Entries(c, Souls).Select(e => e.Card).ToList(), 3, g).ToArray();

        private static void ReleaseSoul(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var selected = stack.Playables?.LastOrDefault();
            if (selected == null) return;
            var original = PayloadRules.Entries(c, Souls).FirstOrDefault(p => p.Card.IsSameCardAs(selected.Card));
            if (original == null) return;
            PayloadRules.Remove(original);
            Generic.AddHandPhase(c, c.SetasideZone.Remove(selected));
        }

        private static Card[] OneCost(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var pool = RandomCardTask.GetCardList(s, controller: c)
                .Where(card => card.Cost == 1 && CardClassRules.IsAllowedInDeck(card, c.HeroClass))
                .GroupBy(card => card.Identity).Select(group => group.First()).ToList();
            return DiscoverRealRules.Take(pool, 3, g).ToArray();
        }

        // Capture all three definitions privately before the choice moves any option. A separate host
        // per Battlecry lets two Peddlers queue independent guesses even if both die before the next turn.
        private static void RememberOffer(IEntity source, IPlayable offer)
        {
            DiscoverRealRules.PrepareDiscover(source, offer);
            var c = source.Controller;
            var ids = c.Choice.Choices;
            if (offer.Id != ids[0]) return;
            var host = PayloadRules.StoreCard(c.Opponent, Questions, Cards.FromId("NX2_044"), 0);
            foreach (int id in ids)
            {
                var actor = c.Game.IdEntityDic[id];
                actor[DiscoverRealRules.WatchedEntity] = host.Id;
                PayloadRules.StoreCard(host, Options, actor.Card, 0);
            }
        }

        private static void Sell(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            var host = g.IdEntityDic[chosen[DiscoverRealRules.WatchedEntity]];
            host[DiscoverRealRules.CorrectAnswer] = chosen.Card.AssetId;
            chosen.NativeTags.Remove(DiscoverRealRules.WatchedEntity);
            Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
        }

        private static void Guess(Controller c, SuspendableTask question)
        {
            if (c.Game.State == State.COMPLETE || c.Choice != null || c.Game.Resolution.HasSuspendedEffect) return;
            var host = PayloadRules.Entries(c, Questions).FirstOrDefault(p => p[DiscoverRealRules.CorrectAnswer] != 0);
            if (host != null) question.Process(c.Game, c, host, null, null);
        }

        private static void ResolveGuess(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            bool correct = chosen != null && chosen.Card.IsSameCardAs(Cards.FromAssetId(s[DiscoverRealRules.CorrectAnswer]));
            s.NativeTags.Remove(DiscoverRealRules.CorrectAnswer);
            foreach (var option in PayloadRules.Entries(s, Options)) PayloadRules.Remove(option);
            PayloadRules.Remove((IPlayable)s);
            if (!correct) return;
            PayloadRules.MarkCopy(c.Opponent, chosen);
            Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
        }

        private static void Asvedon(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var last = g.HistoryFacts.Query.Plays().LastOrDefault(p =>
                p.ControllerId == c.Opponent.Id && p.CardType == CardType.SPELL);
            if (last != null && last.DefinitionKnown) Cast(g, c, s, last.Definition.ReadDefinition());
        }

        private static void Rommath(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (c[RommathUsed] != 0) return;
            c[RommathUsed] = 1;
            var casts = g.HistoryFacts.Query.Casts().Where(f => f.ControllerId == c.Id &&
                f.CasterKind == HistoryCastKind.Player && f.Outcome == HistoryCastOutcome.Completed &&
                f.DefinitionKnown && f.OriginKnown && !f.StartedInDeck).ToArray();
            // Shuffle the completed player casts once, before a replay can add more history.
            if (casts.Length > 1) casts.Shuffle(g.Random);
            foreach (var cast in casts)
            {
                if (g.State == State.COMPLETE) break;
                Cast(g, c, s, cast.Definition.ReadDefinition());
            }
        }

        private static void Cast(Game g, Controller c, IEntity s, Card card)
        {
            var spell = Entity.FromCard(c, card, new EntityData
            {
                [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id
            });
            new PlayTask(PlayType.SPELL, randTarget: true).Process(g, c, s, null,
                new TaskStack { Playables = new[] { spell } });
            g.DeathProcessingAndAuraUpdate();
        }

        // Polarity is per physical card. A freshly generated copy starts odd, even on a late turn.
        private static void FlipPolarity(Controller c)
        {
            var thaddius = Cards.FromId("NX2_033");
            foreach (var p in c.DeckZone.Concat(c.HandZone).Concat(c.BoardZone.Interactable))
                if (p.Card.IsSameCardAs(thaddius) && !(p is Minion m && m.IsSilenced))
                    p[EvenPolarity] = 1 - p[EvenPolarity];
        }

        private static int HandCost(Playable p, int amount)
        {
            var c = p.Controller;
            if (c.NumCardsPlayedThisTurn == 0 && Has(c, "RLK_591e1")) return 0;
            if (amount == 0) return 0;
            int count = c.BoardZone.CountInteractable(amount % 2 == 0 ? DiscountsEven : DiscountsOdd);
            return count == 0 ? amount : Math.Max(0, amount - count * Cards.FromId("NX2_033")[GameTag.TAG_SCRIPT_DATA_NUM_1]);
        }

        private static bool DiscountsEven(Minion m) => m[EvenPolarity] == 1 && IsActiveThaddius(m);
        private static bool DiscountsOdd(Minion m) => m[EvenPolarity] == 0 && IsActiveThaddius(m);
        private static bool IsActiveThaddius(Minion m) =>
            m.Card.IsSameCardAs(Cards.FromId("NX2_033")) && CostRules.ActiveCostAura(m);

        private static void Curse(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!Has(c, "RLK_591e1"))
                Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("RLK_591e1"));
            Generic.AddEnchantmentBlock(g, Cards.FromId("RLK_591e"), (IPlayable)s, c, 3);
        }

        private static void Countdown(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int remaining = --s[GameTag.TAG_SCRIPT_DATA_NUM_1];
            var discount = c.AppliedEnchantments.FirstOrDefault(e => e.Card.IsSameCardAs(Cards.FromId("RLK_591e1")));
            if (discount != null) discount[GameTag.TAG_SCRIPT_DATA_NUM_1] = Math.Min(remaining, discount[GameTag.TAG_SCRIPT_DATA_NUM_1]);
            if (remaining > 0) return;
            ((Enchantment)s).Remove();
            c.Hero.ToBeDestroyed = true;
            g.DeathProcessingAndAuraUpdate();
            g.CheckDeadHeroes();
        }

        private static void Timewarden(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var actor = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("RLK_527e2"));
            // AFTER_SUMMON of the triggering play is still pending. A later re-summon is a new entry.
            if (s is Minion played) actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = played.OrderOfPlay;
            TurnQueueRules.Arm(actor, c, c == g.CurrentPlayer ? 2 : 1, atEnd: true);
            actor.Power.Trigger.Activate(actor);
        }

        private static void Protect(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion dragon) || dragon.Zone != c.BoardZone || dragon.IsDead || dragon.Untouchable
                || !dragon.IsRace(Race.DRAGON) || dragon == ((Enchantment)s).Creator
                && dragon.OrderOfPlay == s[GameTag.TAG_SCRIPT_DATA_NUM_1]) return;
            Enchantment.GetInstance(c, (IPlayable)s, dragon, s.Card);
            dragon.HasTaunt = true;
            dragon.HasDivineShield = true;
        }

        private static void ExpireProtection(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (TurnQueueRules.Tick(s, atEnd: true)) ((Enchantment)s).Remove();
        }

        // Real entities leave play without dying. Preserve ownership, damage and enchantments, pause
        // attachment triggers, and use a separate clock per Battlecry (including repeated Battlecries).
        private static void SendAway(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var travelers = c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable)
                .Where(m => m != s && !m.IsDead).ToArray();
            if (travelers.Length == 0) return;
            var clock = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("RLK_919e"));
            TurnQueueRules.Arm(clock, c, 2);
            clock.Power.Trigger.Activate(clock);
            int seat = 0;
            foreach (var m in travelers)
            {
                m[Journey] = clock.Id;
                m[Seat] = ++seat;
                if (m.AppliedEnchantments != null)
                    foreach (var e in m.AppliedEnchantments)
                        if (e.ActivatedTrigger != null)
                        {
                            e[Journey] = clock.Id;
                            e.ActivatedTrigger.Remove();
                        }
                m.Controller.SetasideZone.Add(m.Controller.BoardZone.Remove(m));
            }
            g.AuraUpdate();
        }

        private static void Return(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!TurnQueueRules.Tick(s)) return;
            var travelers = c.SetasideZone.Concat(c.Opponent.SetasideZone).OfType<Minion>()
                .Where(m => m[Journey] == s.Id).OrderBy(m => m[Seat]).ToArray();
            ((Enchantment)s).Remove();
            foreach (var m in travelers)
            {
                m.NativeTags.Remove(Journey);
                m.NativeTags.Remove(Seat);
                if (m.Controller.BoardZone.IsFull) continue;
                m.Controller.SetasideZone.Remove(m);
                m.NumAttacksThisTurn = 0;
                m.IsExhausted = false;
                m.AttackableByRush = false;
                if (m.AppliedEnchantments != null)
                    foreach (var e in m.AppliedEnchantments.Where(e => e[Journey] == s.Id))
                    {
                        e.NativeTags.Remove(Journey);
                        e.Power.Trigger?.Activate(e);
                    }
                Generic.SummonBlock(g, m, -1, s);
            }
        }
    }
}
