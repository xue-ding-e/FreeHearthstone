using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client
{
    // The frozen catalog predates the 258741 Battlecries. Save the original definition
    // before replacing its Power so old replays retain both the printed tags and timing.
    internal static class WildBattlecryUpdates
    {
        private static readonly Dictionary<Card, Card> Historical = new Dictionary<Card, Card>();

        internal static Card ForReplay(Card card) =>
            Historical.TryGetValue(card, out var prior) ? prior : card;

        private static void Battlecry(Card card, string text, Power power)
        {
            Historical.Add(card, card.Clone());
            card.Tags[GameTag.BATTLECRY] = 1;
            card.Text = text;
            card.Power = power;
            card.Implemented = true;
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Inspire(Card card, string text)
            {
                var trigger = card.Power.Trigger;
                Battlecry(card, "<b>Battlecry and Inspire:</b> " + text,
                    new Power { PowerTask = trigger.SingleTask, Trigger = trigger });
            }

            register(2551, "AT_012", card =>
            {
                Inspire(card, "Deal 4 damage to each hero.");
                card.SetPrintedCost(5);
                card.SetPrintedStats(5, 5);
            });
            register(2556, "AT_018", card => Inspire(card, "Summon a random <b>Legendary</b> minion."));
            register(2615, "AT_049", card => Inspire(card, "Give your Totems +2 Attack."));
            register(41927, "UNG_846", card =>
            {
                Battlecry(card, "<b>Battlecry:</b> Add a random Mage spell to your hand.",
                    new Power { PowerTask = card.Power.DeathrattleTask });
                card.SetPrintedDeathrattle(false);
                card.SetPrintedStats(2, 2);
            });
            register(2249, "GVG_123", card =>
            {
                Battlecry(card, "<b>Spell Damage +1</b> <b>Battlecry:</b> If you control another Mech, get a random Fire spell.",
                    new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!c.BoardZone.Interactable.Any(m => m != s && m.IsRace(Race.MECHANICAL))) return;
                        var spells = Cards.RandomPool(g, PoolDestination.Hand, s, c).All
                            .Where(x => x.Type == CardType.SPELL && x[GameTag.SPELL_SCHOOL] == 2).ToArray();
                        if (spells.Length == 0) return;
                        if (spells.Length > 1) g.OnRandomHappened(true);
                        Generic.DrawCard(c, spells.Length == 1 ? spells[0] : spells[g.Random.Next(spells.Length)]);
                    }) });
                card.SetPrintedStats(3, 4);
            });

            register(49997, "TRL_254b", card =>
            {
                Historical.Add(card, card.Clone());
                card.Power = new Power { PowerTask = new SummonTask("TRL_254t", 2) };
            });
        }

        internal static void UpdateArchaeologist(Card card)
        {
            var power = new Power { PowerTask = new DecisionBattlecryTask("client/ULD_309/v1",
                new DiscoverThenContinueTask(), new CustomTask((g, c, s, t, stack) =>
                {
                    var pick = stack.Playables.FirstOrDefault();
                    if (pick == null || !Generic.RemoveFromZone(c, pick)) return;
                    Generic.AddEnchantmentBlock(g, Cards.FromId("ULD_309e"), (IPlayable)s, pick);
                    Generic.AddHandPhase(c, pick);
                })) };
            Battlecry(card, "<b>Battlecry</b>: <b>Discover</b> a card. Reduce its Cost by (1).", power);
            card.Tags[GameTag.DISCOVER] = 1;
            card.SetPrintedCost(3);
            card.SetPrintedStats(3, 3);
        }
    }
}
