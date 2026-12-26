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

namespace SabberStoneCore.CardSets.Client
{
    internal static class ExperimentalDecks
    {
        private const string Morph = "TOY_700t13e", Discount = "TOY_700t12e";
        internal static Card[] Treasures => Sets.Wild.AlteracCompletion.ExperimentalTreasures();
        private static readonly string[] Quests = { "UNG_942", "ULD_291", "SW_031" };

        internal static bool Ready(SingleCardDecks.Recipe recipe)
        {
            var cards = recipe.Main;
            if (recipe.Class == CardClass.ROGUE)
                return cards.Length == 22 && Treasures.Length == 26 &&
                    Treasures.Select(card => card.AssetId).Distinct().Count() == 26 &&
                    Treasures.All(card => !card.Collectible && card.Implemented);
            if (recipe.Class == CardClass.SHAMAN)
                return cards.Length == 40 && cards.Count(c => c.AssetId == 108886) == 1 &&
                    Quests.All(id => Cards.FromId(id).Implemented);
            if (recipe.Class == CardClass.WARLOCK) return cards.Length == 20;
            if (cards.Length != 30) return false;
            return recipe.Class switch
            {
                CardClass.HUNTER => cards.GroupBy(c => c.Identity).All(g => g.Count() == 2) &&
                    cards.All(c => c.Rarity == Rarity.LEGENDARY || FabledRules.IsCompanion(c.Id)),
                CardClass.PRIEST => cards.Count(c => c.Id == "TTN_401") == 9,
                CardClass.DEMONHUNTER => cards.Count(c => c.AssetId == 113341) == 3,
                CardClass.DRUID => cards.Count(c => c.AssetId == 105092) == 15,
                CardClass.MAGE => cards.All(c => c.AssetId == 106486) && Cards.FromId(Morph).Implemented,
                CardClass.WARRIOR => Cards.FromId(Discount).Implemented,
                CardClass.PALADIN or CardClass.DEATHKNIGHT => true,
                _ => false
            };
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card =>
                {
                    if (card.Collectible || (int)card.Set != 1897) throw new InvalidOperationException(id);
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Implemented = true;
                    configure(card);
                });
            }
            // Markers announce the selected rules at the opening. Copycat was not
            // released. The other ten deck-building effects are in their actual lists.
            foreach (int n in new[] { 1, 2, 3, 4, 6, 7, 8, 9, 10, 11, 12 })
                Add(n == 12 ? 108932 : 106242 + n, "TOY_700t" + n, card =>
                {
                    card.Power = new Power();
                    StartOfGameRules.Declare(card, Reveal);
                });
            Add(129314, Discount, card => card.Power = new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.SetCost(0))
                {
                    Condition = new SelfCondition(candidate => candidate.Card[GameTag.MARK_OF_EVIL] == 1)
                }
            });
            Add(108886, "TOY_700t14", card =>
            {
                StartOfGameRules.ReserveOpeningSlot(card);
                card.Power = new Power { PowerTask = new CustomTask(BeginQuests) };
            });
            Add(105092, "TOY_700t", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("wild/TOY_700t/v1",
                    new DiscoverThenContinueTask(Discovery, DiscoverRealRules.PrepareDiscover), new CustomTask(Receive))
            });
            Add(113341, "TOY_700t9t2", card => card.Power = new Power
            {
                PowerTask = new DecisionSpellTask("wild/TOY_700t9t2/v1",
                    new DiscoverThenContinueTask((g, c, s, k) => ZephrysWish.Offers(g, c, s)), new CustomTask(Receive))
            });
            Add(106486, "TOY_700t13", card =>
            {
                card.PlayAvailabilityPredicate = (c, _) => false;
                card.Power = new Power { Trigger = Shift(TriggerActivation.HAND) };
            });
            Add(106493, Morph, card =>
            {
                card.CopyHandTrigger = true;
                card.ExpiresOnHandExit = true;
                card.Power = new Power
                {
                    RetainInHeldForm = true,
                    Enchant = new Enchant(new Effect(GameTag.SHIFTING, EffectOperator.SET, 1), Effects.ReduceCost(1)),
                    Trigger = Shift(TriggerActivation.PLAY)
                };
            });
        }

        private static void Reveal(IPlayable marker)
        {
            marker[GameTag.REVEALED] = 1;
            if (marker.Card.AssetId != 108932) return;
            var player = marker.Controller;
            var actor = Enchantment.GetInstance(player, marker, player, Cards.FromId(Discount));
            actor.Power.Aura.Activate(actor);
        }

        private static void BeginQuests(Game game, Controller player, IEntity source, IPlayable target, TaskStack stack)
        {
            QuestRules.BeginTogether((IPlayable)source, Quests.Select(Cards.FromId).ToArray());
            void DrawOne(Func<Card, bool> predicate)
            {
                var chosen = player.DeckZone.Reverse().FirstOrDefault(c => predicate(c.Card));
                if (chosen != null) Generic.Draw(player, chosen);
            }
            DrawOne(card => card.IsRace(Race.MURLOC));
            DrawOne(card => card.HasOverload);
        }

        private static void Receive(Game game, Controller player, IEntity source, IPlayable target, TaskStack stack)
        {
            var selected = stack.Playables?.LastOrDefault();
            if (selected != null && selected.Zone == player.SetasideZone)
                Generic.AddHandPhase(player, player.SetasideZone.Remove(selected));
        }

        private static Card[] Discovery(Game game, Controller player, IEntity source, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, player);
            var affordable = pool.ClassAndNeutral(CardClass.DRUID).Where(card =>
                card.Implemented && card.Cost <= player.RemainingMana).Distinct(CardIdentity.Comparer).ToArray();
            var result = new List<Card>(3);
            void Offer(CardType type, bool neutral)
            {
                var candidates = affordable.Where(c => c.Type == type &&
                    (neutral ? c.Class == CardClass.NEUTRAL : CardClassRules.IsClassCard(c, CardClass.DRUID))).ToArray();
                if (candidates.Length == 0) return;
                game.OnRandomHappened(true);
                result.Add(candidates[game.Random.Next(candidates.Length)]);
            }
            Offer(CardType.SPELL, false);
            Offer(CardType.MINION, false);
            Offer(CardType.MINION, true);
            return result.ToArray();
        }

        private static Trigger Shift(TriggerActivation activation) => new Trigger(TriggerType.TURN_START)
        {
            TriggerActivation = activation,
            SingleTask = new CustomTask((game, player, source, target, stack) =>
            {
                if (game.CurrentPlayer != player) return;
                var actor = source as Enchantment;
                var held = (actor?.Target ?? source) as IPlayable;
                if (held == null || held.Zone != player.HandZone) return;
                var pool = Cards.RandomPool(game, PoolDestination.Hand, held, player);
                var candidates = pool.ClassAndNeutral(CardClass.MAGE).Where(c =>
                    c.Implemented && c.Cost <= player.RemainingMana + 1 &&
                    (c.Type != CardType.MINION && c.Type != CardType.LOCATION || !player.BoardZone.IsFull) &&
                    c.IsPlayableByCardReq(player) && (!c.MustHaveTargetToPlay || c.GetValidPlayTargets(player).Count > 0) &&
                    (!c.IsSecret || !player.SecretZone.IsFull && !player.SecretZone.HasSameCard(c)) &&
                    (!c.IsQuest || QuestRules.CanInstall(player, c))).Distinct(CardIdentity.Comparer).ToArray();
                if (candidates.Length == 0) return;
                game.OnRandomHappened(true);
                var changed = HandProgressRules.TransformHeld(held, candidates[game.Random.Next(candidates.Length)], actor);
                if (changed != null && actor == null) HandProgressRules.EnrollHeldForm(changed, Morph);
            })
        };
    }
}
