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
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card =>
                {
                    card.Implemented = true;
                    card.ExcludeFromLegacyRandomPools = true;
                    configure?.Invoke(card);
                });
            }

            WildEffectHooks.ChooseOneCast = RememberBranch;
            Add(67207, "AV_210", card => card.Power = new Power { PowerTask = new CustomTask(Pathmaker) });
            Add(67208, "AV_210e", card => card.Power = new Power { RetainEnchantmentActor = true });
            Add(67243, "AV_226", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.CAST_SPELL)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    OwnerCondition = new SelfCondition(p => p is Spell secret && secret.Zone == secret.Controller.SecretZone),
                    SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, k) =>
                        WildHeroesLastBatch.ReturnCounteredSpell(g, c, s, t, k, "AV_226e"))),
                    FastExecution = true
                }
            });
            Add(67813, "AV_226e", card => card.Power = new Power { Enchant = new Enchant(Effects.AddCost(1)) });
            Add(70239, "AV_135", card =>
            {
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(_ => 1, EffectOperator.SET, new SelfCondition(MarshalActive))
                };
            });
            Add(70011, "AV_283", card => card.Power = new Power { PowerTask = new CustomTask(Rune) });
            Add(70015, "AV_284", card => card.Power = new Power { PowerTask = new CustomTask(Balinda) });
            Add(75815, "AV_284e", card => card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } });
            Add(81871, "AV_284e2", card => card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(0)) { UseScriptTag = true } });
            Add(81874, "AV_284e3", card => card.Power = new Power { Enchant = new Enchant(Effects.SetMaxHealth(0)) { UseScriptTag = true } });
            Add(70523, "AV_403", card => card.Power = new Power { PowerTask = new CustomTask(Fleetrunner) });
            Add(73041, "AV_403e2", card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });
            Add(76041, "AV_601", card => card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(Lieutenant)
                }
            });
            Add(76043, "AV_601e", card => card.Power = new Power
            {
                Enchant = new Enchant(Effects.SetAttack(2), Effects.SetMaxHealth(2), Effects.Rush)
            });
            RegisterTreasures(Add);
        }

        private static Enchantment TrackedBranch(Controller c) =>
            c.AppliedEnchantments?.FirstOrDefault(e => e.Card.IsSameCardAs(Cards.FromId("AV_210e")));

        // The printed marker belongs to the player, not a particular hand copy. Store the actual option
        // on resolution, including automatic casts, after Secrets have had a chance to counter the spell.
        private static void RememberBranch(Spell spell, int mode)
        {
            if (!spell.Game.TracksBranchAndSecretHistory || spell.Game.FormatType == FormatType.FT_CLASSIC) return;
            TrackedBranch(spell.Controller)?.Remove();
            if (Generic.UsesChooseBoth(spell) || spell.ChooseOnePlayables?.Length != 2 || mode is not (1 or 2))
                return;
            var option = spell.ChooseOnePlayables[2 - mode];
            Generic.AddEnchantmentBlock(spell.Game, Cards.FromId("AV_210e"), spell, spell.Controller,
                num1: option.Card.AssetId, capturedCard: option.Card);
        }

        private static void Pathmaker(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (TrackedBranch(c)?.CapturedCard is Card other)
                AutoPlayRules.Play(Generated(c, s, other), s);
        }

        private static IPlayable Generated(Controller c, IEntity s, Card card) =>
            Entity.FromCard(c, card, new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });

        private static bool MarshalActive(IPlayable p)
        {
            var c = p.Controller;
            var history = p.Game.HistoryFacts.Query;
            return p.Game.CurrentPlayer == c && history.Damage(new HistoryWindow(p.Game.Turn - 1))
                .Where(d => d.ActiveControllerId == c.Opponent.Id && d.VictimType == CardType.HERO && d.VictimControllerId == c.Id)
                .Sum(d => (long)d.Amount) >= 5;
        }

        private static void Rune(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var pool = Cards.RandomPool(g, PoolDestination.Other, s, c);
            var mage = pool.Legacy ? pool.All.Where(card => card.Class == CardClass.MAGE) : pool.ClassOnly(CardClass.MAGE);
            var spells = mage.Where(card => card.Type == CardType.SPELL && !card.IsQuest
                && card.Implemented && !card.HideStat && !card.IsSameCardAs(Cards.FromId("AV_283"))).ToArray();
            int remaining = 20;
            while (remaining > 0 && g.State == State.RUNNING)
            {
                var eligible = spells.Where(card => card.Cost <= remaining).ToArray();
                if (!eligible.Any(card => card.Cost > 0)) break;
                var next = eligible.Choose(g.Random);
                g.OnRandomHappened(true);
                remaining -= next.Cost; // A failed cast spends its printed cost too.
                AutoPlayRules.Play(Generated(c, s, next), s, preferEnemies: true);
            }
        }

        private static void Balinda(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not Minion body) return;
            var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
            for (int slot = 0; slot < 2; slot++)
            {
                var spell = ctx.DrawWhere(p => p is Spell);
                if (spell == null || spell.Zone != c.HandZone || body.Zone != c.BoardZone) continue;
                int value = slot == 0 ? body.AttackDamage : body.Health;
                int cost = spell.Cost;
                Generic.AddEnchantmentBlock(g, Cards.FromId("AV_284e"), body, spell, value);
                Generic.AddEnchantmentBlock(g, Cards.FromId(slot == 0 ? "AV_284e2" : "AV_284e3"), body, body, cost);
            }
        }

        private static void Fleetrunner(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var own = OfflineCardPools.ClassName(c.HeroClass);
            foreach (var destination in new[] { PoolDestination.Hand, PoolDestination.Deck })
            {
                var pool = Cards.RandomPool(g, destination, s, c);
                var others = pool.All.Where((card, i) => card.Type == CardType.MINION && card.Implemented
                    && (pool.Legacy ? card.Class != c.HeroClass && card.Class != CardClass.NEUTRAL
                        : !pool.Members[i].Classes.Contains(own) && !pool.Members[i].Classes.Contains("NEUTRAL"))).ToArray();
                if (others.Length == 0) continue;
                var cards = destination == PoolDestination.Hand ? c.HandZone.ToArray() : c.DeckZone.ToArray();
                for (int i = 0; i < cards.Length; i++)
                {
                    if (cards[i] is not Minion minion) continue;
                    var definition = others.Choose(g.Random);
                    g.OnRandomHappened(true);
                    // Replacement creates a new card. A former deck original must not lend its
                    // starting-deck identity, buffs or hand-entry time to the generated minion.
                    RetireHidden(minion);
                    IPlayable replacement;
                    if (destination == PoolDestination.Hand)
                    {
                        replacement = Generated(c, s, definition);
                        Generic.AddHandPhaseAt(c, replacement, i);
                    }
                    else replacement = c.DeckZone.AddGenerated(definition, s, position: i);
                    if (replacement != null)
                        Generic.AddEnchantmentBlock(g, Cards.FromId("AV_403e2"), (IPlayable)s, replacement);
                }
            }
        }

        private static void Lieutenant(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (s is not Minion self || self.Zone != c.BoardZone || self.IsDead
                || g.CurrentEventData?.EventSource is not Minion played || played == self || !played.HasDeathrattle
                || played.Zone != c.BoardZone || played.IsDead || played.Untouchable) return;
            new TransformCopyTask().Process(g, c, self, played, stack);
            Generic.AddEnchantmentBlock(g, Cards.FromId("AV_601e"), self, self);
        }
    }
}
