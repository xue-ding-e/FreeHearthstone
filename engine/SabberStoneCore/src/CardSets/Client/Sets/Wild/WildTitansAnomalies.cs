using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    internal static class WildTitansAnomalies
    {
        // 37.2: only the 19 related spells tagged 2895. TTN_002t29, the old test modifier
        // and unused enchantments are not members of the constructed pool.
        private const GameTag Anomaly = (GameTag)2895;
        private const GameTag Golden = (GameTag)44001;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var pool = new List<string>();
            void Add(int dbf, string id, CardType type, Action<Card> configure)
            {
                register(dbf, id, card =>
                {
                    if (card.AssetId != dbf || card.Type != type || (int)card.Set != WildTitansLastBatch.Titans)
                        throw new InvalidOperationException("Unexpected TITANS definition " + id);
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Implemented = true;
                    configure(card);
                });
            }
            void Rule(int dbf, string id, Action<IPlayable> resolve)
            {
                pool.Add(id);
                Add(dbf, id, CardType.SPELL, card =>
                {
                    if (card[Anomaly] != 1) throw new InvalidOperationException("Missing anomaly flag on " + id);
                    StartOfGameRules.Declare(card, resolve, priority: int.MinValue);
                });
            }
            void Both(int dbf, string id, Action<Controller> effect) => Rule(dbf, id, source =>
            {
                effect(source.Game.FirstPlayer);
                effect(source.Game.FirstPlayer.Opponent);
            });
            void Persistent(int dbf, string id, int actorDbf, string actor, Power power)
            {
                Add(actorDbf, actor, CardType.ENCHANTMENT, card => card.Power = power);
                // Controller enchantments inherit the creator's controller. Bind each side to its own hero.
                Both(dbf, id, c => Generic.AddEnchantmentBlock(c.Game, Cards.FromId(actor), c.Hero, c));
            }

            Both(95096, "TTN_002t1", UpgradePower);
            Both(95098, "TTN_002t11", c => c.BaseMana++);
            Both(95085, "TTN_002t14", c => Generic.DrawCard(c, Cards.FromId("OG_134")));
            Both(95106, "TTN_002t5", c => { Generic.Draw(c); Generic.Draw(c); });
            Both(95226, "TTN_002t24", c => c.Hero.BaseHealth += 5);
            Both(98543, "TTN_002t36", c =>
            {
                for (int i = 0; i < 2; i++) Generic.DrawCard(c, Cards.FromId("OG_123"));
            });
            Both(105444, "TTN_002t50", c => Generic.DrawCard(c, Cards.FromId("TTN_922")));
            Rule(95225, "TTN_002t22", CopyHands);
            Rule(98140, "TTN_002t35", MakeGolden);

            Add(95121, "TTN_002t13e1", CardType.ENCHANTMENT,
                card => card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });
            Both(98134, "TTN_002t32", c =>
            {
                foreach (var card in c.HandZone.ToArray())
                    Generic.AddEnchantmentBlock(c.Game, Cards.FromId("TTN_002t13e1"), c.Hero, card);
            });

            Persistent(95108, "TTN_002t9", 95117, "TTN_002t9e",
                new Power { Aura = new Aura(AuraType.HEROPOWER, Effects.ReduceCost(1)) });
            Persistent(95087, "TTN_002t15", 95114, "TTN_002t15e", AtEnd(c =>
            {
                if (c.RemainingMana > 0) Generic.Draw(c);
            }));
            Persistent(95222, "TTN_002t20", 103122, "TTN_002t20e", AtEnd(c =>
            {
                if (c.RemainingMana > 0) Generic.DrawCard(c, Cards.FromId("GAME_005"));
            }));
            Persistent(98122, "TTN_002t30", 105445, "TTN_002t30e", AtEnd(c =>
            {
                var minions = c.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
                if (minions.Length > 0) Effects.Health_N(1).ApplyTo(minions.Choose(c.Game.Random));
            }));
            Persistent(95224, "TTN_002t21", 103542, "TTN_002t21e", new Power
            {
                Trigger = new Trigger(TriggerType.PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Controller == p.Game.CurrentPlayer &&
                        p.Controller.NumCardsPlayedThisTurn == 1),
                    SingleTask = new CustomTask((g, c, s, played, stack) =>
                    {
                        if (played == null || c.DeckZone.IsFull) return;
                        using (g.Facts.Shuffle(c.Id)) Generic.Copy(c, s, played, Zone.DECK);
                    })
                }
            });
            Persistent(101720, "TTN_002t41", 103543, "TTN_002t41e", new Power
            {
                Aura = new Aura(AuraType.HERO, Effects.Attack_N(1))
                {
                    Restless = true,
                    Condition = new SelfCondition(p => p.Controller == p.Game.CurrentPlayer)
                }
            });
            Persistent(101723, "TTN_002t43", 101724, "TTN_002t43e", DiscountFirst(CardType.MINION));
            Persistent(101799, "TTN_002t45", 103545, "TTN_002t45e1", DiscountFirst(CardType.SPELL));
            Persistent(101740, "TTN_002t44", 101741, "TTN_002t44e", new Power { RetainEnchantmentActor = true });

            Add(101841, "YOG_530", CardType.MINION, card =>
            {
                if (card[GameTag.TAUNT] != 1 || card[GameTag.LIFESTEAL] != 1 || card[(GameTag)2] != 50)
                    throw new InvalidOperationException("Unexpected Cho'gall keywords or chance");
                StartOfGameRules.DeclareBeforeDeal(card, (game, copies) =>
                {
                    // Both decks share one roll and at most one rule. Reveal the rule, never the hidden minion.
                    if (copies == 1 && game.Random.Next(2) != 0) return;
                    string id = pool.Choose(game.Random);
                    var owner = game.FirstPlayer;
                    StartOfGameRules.AddLoadout(owner, new[] { id });
                    if (game.History)
                        game.PowerHistory.Add(PowerHistoryBuilder.ShowEntity(owner.SetasideZone.Last()));
                });
            });
        }

        private static Power AtEnd(Action<Controller> effect) => new Power
        {
            Trigger = new Trigger(TriggerType.TURN_END)
            {
                SingleTask = new CustomTask((g, c, s, t, stack) => effect(c))
            }
        };

        private static Power DiscountFirst(CardType type) => new Power
        {
            Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
            {
                Restless = true,
                Condition = new SelfCondition(p => p.Card.Type == type && p.Controller == p.Game.CurrentPlayer
                    && p.Controller.CardsPlayedThisTurn.All(card => card.Type != type))
            }
        };

        private static void UpgradePower(Controller owner)
        {
            var basic = owner.Hero.HeroPower.Card;
            int upgrade = basic[(GameTag)1086];
            if (upgrade != 0)
                new ReplaceHeroPower(Cards.FromAssetId(upgrade)).Process(owner.Game, owner, owner.Hero, null);
            else if (basic.IsSameCardAs(Cards.FromId("HERO_08bp")))
                new ReplaceHeroPower(Cards.FromId("AT_132_MAGE")).Process(owner.Game, owner, owner.Hero, null);
            else
                SpecificTask.JusticarTrueheart.Process(owner.Game, owner, owner.Hero, null, new TaskStack());
        }

        private static void CopyHands(IPlayable source)
        {
            var first = source.Game.FirstPlayer;
            var second = first.Opponent;
            // Freeze both offers before either hand grows.
            IPlayable[] Pick(Controller c) => c.HandZone.ToArray().ChooseNElements(Math.Min(2, c.HandZone.Count), source.Game.Random);
            var fromFirst = Pick(first);
            var fromSecond = Pick(second);
            foreach (var card in fromSecond) Generic.Copy(first, source, card, Zone.HAND);
            foreach (var card in fromFirst) Generic.Copy(second, source, card, Zone.HAND);
        }

        internal static bool GoldenCards(Game game) => game.NativeTags.ContainsKey(Golden);

        private static void MakeGolden(IPlayable source)
        {
            source.Game.NativeTags[Golden] = 1;
            foreach (var card in source.Game.IdEntityDic.Values.OfType<Playable>())
                if (card != source) card[GameTag.PREMIUM] = 1;
        }

        internal static IPlayable AffordableDraw(Controller owner)
        {
            if (owner.DeckZone.IsEmpty || owner.AppliedEnchantments?.Any(e =>
                e.Card.IsSameCardAs(Cards.FromAssetId(101741))) != true) return null;
            // Since 28.2 an affordable top card wins. Otherwise sample among affordable cards,
            // without reordering the remaining deck. No match leaves normal draw/fatigue intact.
            bool Affordable(IPlayable card) => CostRules.CanPay(owner, CostRules.Quote(owner, card));
            var deck = owner.DeckZone;
            if (!deck.DrawWithRandom && Affordable(deck.TopCard)) return deck.TopCard;
            var eligible = deck.Where(Affordable).ToArray();
            return eligible.Length == 0 ? null : eligible.Choose(owner.Game.Random);
        }
    }
}
