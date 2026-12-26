using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// Warrior cards shared by the Hundred-Armor and Odyn archetypes:
    /// DED_527 Blacksmithing Hammer, SW_023 Provoke, ETC_417 Blackrock 'n' Roll and TID_714 Igneous Lavagorger.
    /// Each registration asserts the pinned 37.0.0.254477 definition before attaching its script.
    /// </summary>
    internal static class WildWarriorWeapons
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card =>
                {
                    configure(card);
                    card.ExcludeFromLegacyRandomPools = true;
                    card.Implemented = true;
                });
            }

            // DED_527 铁匠锤 — 4-mana 5/1 Warrior weapon, Tradeable.
            // After you Trade this, gain +2 Durability. The traded copy keeps the buff:
            // TradeCardTask applies DED_527e to that same card entity once it is back in the deck.
            Add(64197, "DED_527", card =>
            {
                if (card.Type != CardType.WEAPON || card.Cost != 4 || card.ATK != 5 || card[GameTag.DURABILITY] != 1 ||
                    card[GameTag.TRADEABLE] != 1 || card[GameTag.DECK_ACTION_COST] != 1)
                    throw new InvalidOperationException("Unexpected printed weapon: DED_527");
                card.Power = new Power();
                TradeCardTask.RegisterTradeBuff(card, "DED_527e");
            });
            Add(80585, "DED_527e", card => card.Power = new Power {
                Enchant = new Enchant(GameTag.DURABILITY, EffectOperator.ADD, 2) });

            // SW_023 挑衅 — 0-mana Warrior spell, Tradeable.
            // Choose a friendly minion. Enemy minions attack it.
            Add(64198, "SW_023", card =>
            {
                if (card.Type != CardType.SPELL || card.Cost != 0 || card[GameTag.TRADEABLE] != 1 ||
                    card[GameTag.DECK_ACTION_COST] != 1)
                    throw new InvalidOperationException("Unexpected printed spell: SW_023");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Provoke) };
            });

            // ETC_417 黑石摇滚 — 5-mana Warrior spell.
            // Give all minions in your deck Attack and Health equal to their Cost (current Cost while in deck).
            Add(90678, "ETC_417", card =>
            {
                if (card.Type != CardType.SPELL || card.Cost != 5 || card[GameTag.ELITE] != 1 ||
                    card[GameTag.SPELL_SCHOOL] != 2)
                    throw new InvalidOperationException("Unexpected printed spell: ETC_417");
                card.Power = new Power { PowerTask = new CustomTask(BlackrockNRoll) };
            });
            Add(94247, "ETC_417e", card => card.Power = new Power {
                Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true } });

            // TID_714 火成熔岩吞食者 — 4-mana 3/5 Elemental/Beast Warrior minion, Taunt.
            // Battlecry: Dredge. Gain Armor equal to the chosen card's Cost.
            Add(75631, "TID_714", card =>
            {
                if (card.Type != CardType.MINION || card.Cost != 4 || card.ATK != 3 || card.Health != 5 || !card.Taunt ||
                    card[GameTag.BATTLECRY] != 1 || !card.IsRace(Race.ELEMENTAL) || !card.IsRace(Race.BEAST) ||
                    card.Races.Count != 2)
                    throw new InvalidOperationException("Unexpected printed minion: TID_714");
                card.Power = new Power {
                    PowerTask = new DecisionBattlecryTask("wild/75631/dredge/v1",
                        DredgeRules.Choose(), DredgeRules.PutOnTop(), new CustomTask(GainArmorFromDredge))
                };
            });
        }

        // Forced attacks apply even to minions that are exhausted, Frozen or cannot attack; each attacker
        // resolves through the ordinary forced AttackTask (combat damage, retaliation, deaths, triggers).
        // The attackers are fixed when the spell resolves and attack by entry order (oldest first). If the
        // chosen minion leaves play the remaining attackers cannot attack it and stay.
        private static void Provoke(Game game, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion chosen) || chosen.Controller != c || chosen.Zone != c.BoardZone ||
                chosen.IsDead || chosen.ToBeDestroyed || chosen.Untouchable)
                return;
            var opponents = c.Opponent;
            var attackers = opponents.BoardZone.Interactable
                .Where(m => !m.IsDead && !m.ToBeDestroyed && m.Controller == opponents)
                .OrderBy(m => m.OrderOfPlay).ThenBy(m => m.ZonePosition).ToArray();
            foreach (var attacker in attackers)
            {
                if (game.State != State.RUNNING) break;
                if (chosen.Zone != c.BoardZone || chosen.IsDead || chosen.ToBeDestroyed || chosen.Untouchable) break;
                if (attacker.Zone != opponents.BoardZone || attacker.IsDead || attacker.ToBeDestroyed ||
                    attacker.Untouchable || attacker.Controller != opponents) continue;
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, attacker.Controller, attacker, chosen);
            }
        }

        // Every minion card in the controller's deck gets one ETC_417e attachment sized to its Cost at
        // resolution. Hand, board, the opponent's deck and non-minion deck cards are untouched.
        private static void BlackrockNRoll(Game game, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            var enchantment = Cards.FromId("ETC_417e");
            foreach (var minion in c.DeckZone.OfType<Minion>().ToArray())
            {
                int cost = Math.Max(0, minion.Cost);
                Generic.AddEnchantmentBlock(game, enchantment, (IPlayable)source, minion, cost, cost);
            }
        }

        // Runs after DredgeRules.PutOnTop: stack.Playables holds the chosen offer proxy whose Cost was
        // copied from the physical bottom-deck card. An empty deck leaves no offer and gains no Armor.
        private static void GainArmorFromDredge(Game game, Controller c, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null) return;
            int cost = Math.Max(0, chosen.Cost);
            if (cost > 0) new ArmorTask(cost).Process(game, c, source, target, stack);
        }
    }
}
