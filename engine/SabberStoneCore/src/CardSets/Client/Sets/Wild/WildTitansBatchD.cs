using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// TITANS (set 1858) fourth collectible batch: draw scaling, Choose One combination, history-based cost, excess
    /// damage, Magnetic cards and their merge actors, deck Discover, hand locks, a location and the last tractable
    /// Yogg-Saron mini-set cards. Built on existing shared primitives plus one minimal Magnetic notification hook.
    /// </summary>
    internal static class WildTitansBatchD
    {
        internal const int Titans = 1858;
        private const string Coin = "GAME_005";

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

            void Require(Card card, string name, CardType type, CardClass cls, Rarity rarity, int cost,
                int attack, int health, bool collectible = true)
            {
                if (card == null || card.AssetId <= 0 || card.Name != name || card.Type != type || card.Class != cls
                    || card.Rarity != rarity || card.Cost != cost || card.ATK != attack || card.Health != health
                    || card.Collectible != collectible || (int)card.Set != Titans)
                    throw new InvalidOperationException("Unexpected printed card: " + (card?.Id ?? "<null>") + " got "
                        + card?.AssetId + "/" + card?.Name + "/" + card?.Type + "/" + card?.Class + "/" + card?.Rarity
                        + "/" + card?.Cost + "/" + card?.ATK + "/" + card?.Health + "/" + card?.Collectible + "/" + (int?)card?.Set
                        + " expected " + name + "/" + type + "/" + cls + "/" + rarity + "/" + cost + "/" + attack
                        + "/" + health + "/" + collectible + "/" + Titans);
            }

            void Target(Card card, params PlayReq[] reqs) =>
                card.SetPlayRequirements(reqs.ToDictionary(r => r, r => 0));

            void Buff(int dbf, string name, params IEffect[] effects) => Add(dbf, name, card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans)
                    throw new InvalidOperationException("Unexpected printed enchantment: " + name);
                card.Power = new Power { Enchant = new Enchant(effects) };
            });

            // ============================================================ MAGE

            // [TTN_475] Unchained Gladiator — dbf 98097, 4-mana Mage Rare 4/4 Elemental.
            // Battlecry: Draw a card. Repeat for each Elemental you played last turn.
            Add(98097, "TTN_475", card =>
            {
                Require(card, "Unchained Gladiator", CardType.MINION, CardClass.MAGE, Rarity.RARE, 4, 4, 4);
                if (!card.IsRace(Race.ELEMENTAL) || card[GameTag.BATTLECRY] != 1
                    || card.Text != "[x]<b>Battlecry:</b> Draw a card.\nRepeat for each Elemental\nyou played last turn.@ <i>(@)</i>")
                    throw new InvalidOperationException("Unexpected printed card: TTN_475");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        new DrawTask(1 + c.NumElementalsPlayedLastTurn).Process(g, c, s, t, stack))
                };
            });

            // ============================================================ DRUID

            // [TTN_503] Disciple of Eonar — dbf 98328, 4-mana Druid Epic 4/4.
            // Battlecry: Your next Choose One card or power has both effects combined.
            Add(98328, "TTN_503", card =>
            {
                Require(card, "Disciple of Eonar", CardType.MINION, CardClass.DRUID, Rarity.EPIC, 4, 4, 4);
                if (card[GameTag.BATTLECRY] != 1
                    || card.Text != "<b>Battlecry:</b> Your next \n<b>Choose One</b> card\nor power has both\neffects combined.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_503");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("TTN_503e", EntityType.CONTROLLER) };
            });
            // [TTN_503e] Symbiotic — dbf 98329: next Choose One card or hero power gets both effects; consumed by it.
            Add(98329, "TTN_503e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Symbiotic" || card.Text != "")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_503e");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.CHOOSE_BOTH, EffectOperator.ADD, 1)),
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.AFTER_PLAY_CARD)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            Condition = new SelfCondition(p => p.Card.ChooseOne),
                            SingleTask = RemoveEnchantmentTask.Task
                        },
                        new Trigger(TriggerType.INSPIRE)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            Condition = new SelfCondition(p => p.Card.ChooseOne),
                            SingleTask = RemoveEnchantmentTask.Task
                        })
                };
            });

            // [YOG_529] Forbidden Fruit — dbf 101566, 3-mana Druid Rare Choose One spell.
            // Spend all your Mana. Choose One — Gain that much Attack this turn; or twice as much Armor.
            ChooseOneOptions.Overrides["YOG_529"] = new[] { "YOG_529a", "YOG_529b" };
            Add(101566, "YOG_529", card =>
            {
                Require(card, "Forbidden Fruit", CardType.SPELL, CardClass.DRUID, Rarity.RARE, 0, 0, 0);
                if (card[GameTag.CHOOSE_ONE] != 1
                    || card.Text != "[x]Spend all your Mana.\n<b>Choose One -</b> Gain that\nmuch Attack this turn; or\ntwice as much Armor.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_529");
                card.Power = new Power();
            });
            // [YOG_529a] Sinful Sampling — dbf 101569: spend all Mana, gain that much Attack this turn.
            Add(101569, "YOG_529a", card =>
            {
                Require(card, "Sinful Sampling", CardType.SPELL, CardClass.DRUID, Rarity.INVALID, 0, 0, 0, false);
                if (card.Text != "[x]Spend all your Mana.\nGain that much\nAttack this turn.")
                    throw new InvalidOperationException("Unexpected printed branch: YOG_529a");
                card.Power = new Power { PowerTask = new CustomTask(SpendAllGainAttack) };
            });
            // [YOG_529b] Reject Temptation — dbf 101578: spend all Mana, gain twice as much Armor.
            Add(101578, "YOG_529b", card =>
            {
                Require(card, "Reject Temptation", CardType.SPELL, CardClass.DRUID, Rarity.INVALID, 0, 0, 0, false);
                if (card.Text != "[x]Spend all your Mana.\nGain twice as\nmuch Armor.")
                    throw new InvalidOperationException("Unexpected printed branch: YOG_529b");
                card.Power = new Power { PowerTask = new CustomTask(SpendAllGainArmor) };
            });
            // [YOG_529e] Forbidden Fruit — dbf 101581: one-turn Attack equal to the Mana spent (script-tag value).
            Add(101581, "YOG_529e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Forbidden Fruit" || card.Text != "")
                    throw new InvalidOperationException("Unexpected printed enchantment: YOG_529e");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true, IsOneTurnEffect = true }
                };
            });

            // ============================================================ HUNTER

            // [TTN_079] Always a Bigger Jormungar — dbf 97049, 2-mana Hunter Rare spell.
            // Give a minion +2 Attack and "Excess damage dealt by attacks hits the enemy hero."
            Add(97049, "TTN_079", card =>
            {
                Require(card, "Always a Bigger Jormungar", CardType.SPELL, CardClass.HUNTER, Rarity.RARE, 2, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 0
                    || card.Text != "Give a minion +2_Attack and \"Excess damage dealt by attacks hits the enemy hero.\"")
                    throw new InvalidOperationException("Unexpected printed card: TTN_079");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("TTN_079e", EntityType.TARGET),
                        new AddEnchantmentTask("TTN_079e1", EntityType.TARGET))
                };
            });
            // [TTN_079e] Gift of the Hunt — dbf 97050: Excess damage hits the enemy hero (DeathContextRules.ExcessCombat).
            Add(97050, "TTN_079e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Gift of the Hunt" || card.Text != "Excess damage hits the enemy hero.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_079e");
                card.Power = new Power
                {
                    Enchant = new Enchant(new Effect(DeathContextRules.ExcessCombat, EffectOperator.SET, 1))
                };
            });
            // [TTN_079e1] Strength of the Hunt — dbf 102257: +2 Attack.
            Buff(102257, "TTN_079e1", Effects.Attack_N(2));

            // ============================================================ WARLOCK

            // [TTN_462] Imprisoned Horror — dbf 97614, 9-mana Warlock Epic 4/4.
            // Costs (1) less for each damage you've taken on your turns this game.
            Add(97614, "TTN_462", card =>
            {
                Require(card, "Imprisoned Horror", CardType.MINION, CardClass.WARLOCK, Rarity.EPIC, 9, 4, 4);
                if (card.Text != "[x]Costs (1) less for each\ndamage you've taken on\nyour turns this game.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_462");
                card.ConsumesHistory = true;
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => OwnTurnDamageTaken(p.Controller)) };
            });

            // [TTN_487] Loken, Jailer of Yogg-Saron — dbf 98280, 6-mana Warlock Legendary 3/3.
            // Battlecry: Discover a minion from your deck. Summon a Tentacle with its stats and Taunt.
            Add(98280, "TTN_487", card =>
            {
                Require(card, "Loken, Jailer of Yogg-Saron", CardType.MINION, CardClass.WARLOCK, Rarity.LEGENDARY, 6, 3, 3);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.DISCOVER] != 1
                    || card.Text != "[x]<b>Battlecry:</b> <b>Discover</b> a\nminion from your deck.\nSummon a Tentacle with\nits stats and <b>Taunt</b>.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_487");
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/TTN_487/v1",
                        new DiscoverThenContinueTask(DiscoverEntitySource.DeckMinions, DiscoverEntityAction.Draw),
                        new CustomTask(SummonTentacleFromDiscoveredMinion))
                };
            });
            // [TTN_487t] Escaped Tentacle — dbf 100853, 1-mana Warlock noncollectible 1/1 Taunt token.
            Add(100853, "TTN_487t", card =>
            {
                Require(card, "Escaped Tentacle", CardType.MINION, CardClass.WARLOCK, Rarity.INVALID, 1, 1, 1, false);
                if (card[GameTag.TAUNT] != 1 || card.Text != "<b>Taunt</b>")
                    throw new InvalidOperationException("Unexpected printed token: TTN_487t");
                card.Power = new Power();
            });

            // [TTN_465] Forge of Wills — dbf 97623, 3-mana Warlock Rare Location.
            // Choose a friendly minion. Summon a Giant with its stats and Rush.
            Add(97623, "TTN_465", card =>
            {
                if (card.AssetId != 97623 || card.Name != "Forge of Wills" || card.Type != CardType.LOCATION
                    || card.Class != CardClass.WARLOCK || card.Rarity != Rarity.RARE || card.Cost != 3
                    || card.Health != 2 || card.Collectible != true || (int)card.Set != Titans
                    || card.Text != "Choose a friendly minion. Summon a Giant with its stats and <b>Rush</b>.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_465");
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Target = LocationTargetKind.Minion,
                        TargetCondition = (controller, target) => target.Controller == controller
                            && target.Zone == controller.BoardZone
                            && (!(target is Minion tm) || (!tm.IsDead && !tm.ToBeDestroyed)),
                        Task = new CustomTask(ForgeOfWills)
                    }
                };
            });
            // [TTN_465t] Ironbound Giant — dbf 97624, 1-mana Warlock noncollectible 1/1 Rush Giant token.
            Add(97624, "TTN_465t", card =>
            {
                Require(card, "Ironbound Giant", CardType.MINION, CardClass.WARLOCK, Rarity.INVALID, 1, 1, 1, false);
                if (card[GameTag.RUSH] != 1 || card.Text != "<b>Rush</b>")
                    throw new InvalidOperationException("Unexpected printed token: TTN_465t");
                card.Power = new Power();
            });

            // [TTN_700] Containment Unit — dbf 97569, 7-mana Neutral Common 6/6 Mechanical, Magnetic.
            // Deathrattle: Summon a random 8-Cost minion. The official merge actor carries the same Deathrattle
            // for the host it is magnetized onto.
            Add(97569, "TTN_700", card =>
            {
                Require(card, "Containment Unit", CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 7, 6, 6);
                if (!card.IsRace(Race.MECHANICAL) || !card.Modular || card[GameTag.MODULAR] != 1
                    || card[(GameTag)2787] != 98178 || card[GameTag.DEATHRATTLE] != 1
                    || card.Text != "[x]<b>Magnetic</b>\n<b>Deathrattle:</b> Summon a\nrandom 8-Cost minion.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_700");
                card.Power = new Power
                {
                    PowerTask = new MagneticTask(),
                    DeathrattleTask = new CustomTask(SummonRandom8Cost)
                };
            });
            Add(98178, "TTN_700e1", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Containment Unit" || card.Text != "Deathrattle: Summon a random 8-Cost minion.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_700e1");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(0)).WithScriptStats(),
                    DeathrattleTask = new CustomTask(SummonRandom8Cost)
                };
            });

            // ============================================================ NEUTRAL

            // [TTN_732] Invent-o-matic — dbf 98023, 2-mana Neutral Common 2/3 Mechanical.
            // Whenever you Magnetize a minion, give it +1/+1. MagneticTask.Attach notifies WildEffectHooks.Magnetized.
            Add(98023, "TTN_732", card =>
            {
                Require(card, "Invent-o-matic", CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 2, 2, 3);
                if (!card.IsRace(Race.MECHANICAL) || card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "Whenever you <b>Magnetize</b>\na minion, give it +1/+1.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_732");
                card.Power = new Power();
            });
            Buff(100980, "TTN_732e", Effects.AttackHealth_N(1));

            // [YOG_520] Soulburner Varia — dbf 101077, 3-mana Priest Legendary 1/5 Undead.
            // After a friendly Undead dies, deal 2 damage to the enemy hero and get a random Shadow Priest spell.
            Add(101077, "YOG_520", card =>
            {
                Require(card, "Soulburner Varia", CardType.MINION, CardClass.PRIEST, Rarity.LEGENDARY, 3, 1, 5);
                if (!card.IsRace(Race.UNDEAD) || card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "[x]After a friendly Undead dies,\ndeal 2 damage to the enemy\nhero and get a random\nShadow Priest spell.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_520");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEATH)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card.IsRace(Race.UNDEAD)),
                        SingleTask = new CustomTask(SoulburnerVaria)
                    }
                };
            });

            // ============================================================ PALADIN

            // [TTN_852] Noble Minibot — dbf 98054, 2-mana Paladin Common 2/3 Mechanical, Magnetic.
            // After this attacks, give a random minion in your hand +1/+1. The trigger rides the value-minion card
            // (MagneticTask aggregates it onto the host); TTN_852e is the official merge actor.
            Add(98054, "TTN_852", card =>
            {
                Require(card, "Noble Minibot", CardType.MINION, CardClass.PALADIN, Rarity.COMMON, 2, 2, 3);
                if (!card.IsRace(Race.MECHANICAL) || !card.Modular || card[GameTag.MODULAR] != 1
                    || card[(GameTag)2787] != 98066 || card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "<b>Magnetic</b>\nAfter this attacks,\ngive a random minion in your hand +1/+1.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_852");
                card.Power = new Power
                {
                    PowerTask = new MagneticTask(),
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(NobleMinibotAttack)
                    }
                };
            });
            // [TTN_852e] Noble Minibot — dbf 98066: official Magnetic merge actor (script stats +2/+3; trigger is on the card).
            Add(98066, "TTN_852e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Noble Minibot"
                    || card.Text != "After this attacks, give a random minion in your hand +1/+1.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_852e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0)).WithScriptStats() };
            });
            // [TTN_852e2] Mechanical Nobility — dbf 98067, +1/+1.
            Buff(98067, "TTN_852e2", Effects.AttackHealth_N(1));

            // ============================================================ ROGUE

            // [TTN_921] Coppertail Snoop — dbf 97109, 3-mana Rogue Common 4/3 Mechanical, Magnetic.
            // Whenever this attacks, get a Coin. Trigger aggregated onto the host when magnetized.
            Add(97109, "TTN_921", card =>
            {
                Require(card, "Coppertail Snoop", CardType.MINION, CardClass.ROGUE, Rarity.COMMON, 3, 4, 3);
                if (!card.IsRace(Race.MECHANICAL) || !card.Modular || card[GameTag.MODULAR] != 1
                    || card[(GameTag)2787] != 97110 || card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "[x]<b>Magnetic</b>\nWhenever this attacks,\nget a Coin.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_921");
                card.Power = new Power
                {
                    PowerTask = new MagneticTask(),
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new AddCardTo(Coin, EntityType.HAND)
                    }
                };
            });
            // [TTN_921e] Coppertail Snoop — dbf 97110: official Magnetic merge actor (script stats +4/+3; trigger is on the card).
            Add(97110, "TTN_921e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Coppertail Snoop" || card.Text != "Whenever this attacks, get a Coin.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_921e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0)).WithScriptStats() };
            });

            // [TTN_728] Pit Stop — dbf 97825, 2-mana Rogue Rare spell.
            // Discover a Mech from your deck. Give it +2/+1.
            Add(97825, "TTN_728", card =>
            {
                Require(card, "Pit Stop", CardType.SPELL, CardClass.ROGUE, Rarity.RARE, 2, 0, 0);
                if (card.Text != "<b>Discover</b> a Mech\nfrom your deck.\nGive it +2/+1.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_728");
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/TTN_728/v1",
                        new DiscoverThenContinueTask(PitStopOffers, DiscoverRealRules.PrepareDiscover),
                        new CustomTask(BuffDiscoveredMech))
                };
            });
            Buff(102050, "TTN_728e1", Effects.Attack_N(2), Effects.Health_N(1));

            // ============================================================ DEATH KNIGHT

            // [TTN_735] Northern Navigation — dbf 98282, 2-mana Death Knight Common Frost spell.
            // Discover a spell from your deck. If it's a Frost spell, Freeze a random enemy minion.
            Add(98282, "TTN_735", card =>
            {
                Require(card, "Northern Navigation", CardType.SPELL, CardClass.DEATHKNIGHT, Rarity.COMMON, 2, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 3 || card[GameTag.DISCOVER] != 1
                    || card.Text != "<b>Discover</b> a spell from your deck. If it's\na Frost spell, <b>Freeze</b> a random enemy minion. ")
                    throw new InvalidOperationException("Unexpected printed card: TTN_735");
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/TTN_735/v1",
                        new DiscoverThenContinueTask(DiscoverEntitySource.DeckSpells, DiscoverEntityAction.Draw),
                        new CustomTask(FreezeIfDiscoveredFrost))
                };
            });

            // [TTN_744] Frozen Over — dbf 98427, 2-mana Death Knight Rare Frost spell.
            // Both players draw 2 cards. Your opponent can not play them next turn.
            Add(98427, "TTN_744", card =>
            {
                Require(card, "Frozen Over", CardType.SPELL, CardClass.DEATHKNIGHT, Rarity.RARE, 2, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 3
                    || card.Text != "[x]Both players draw 2\ncards. Your opponent can\nnot play them next turn.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_744");
                card.Power = new Power { PowerTask = new CustomTask(FrozenOver) };
            });
            // [TTN_744e1] Frozen Solid — dbf 98458: hand lock on each card the opponent drew; expires at the end of the
            // opponent's next turn (PlayLockRules.LockHand ownerEnds 1 + Expiry trigger).
            Add(98458, "TTN_744e1", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Frozen Solid" || card.Text != "Can't be played next turn.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_744e1");
                card.Power = new Power { Trigger = PlayLockRules.Expiry() };
            });
        }

        // ================================================================ helpers

        // TTN_462: damage to the controller's hero recorded on that controller's own turns (armor + health).
        private static int OwnTurnDamageTaken(Controller c) => c.Game.HistoryFacts.Query.Damage()
            .Where(f => f.VictimType == CardType.HERO && f.VictimControllerId == c.Id && f.ActiveControllerId == c.Id)
            .Sum(f => f.Amount);

        // YOG_529a: spend all remaining Mana, then gain that much Attack this turn through the script-tag actor.
        private static void SpendAllGainAttack(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int mana = c.RemainingMana;
            if (mana <= 0) return;
            c.UsedMana += mana;
            Generic.AddEnchantmentBlock(g, Cards.FromId("YOG_529e"), (IPlayable)s, c.Hero, num1: mana);
        }

        // YOG_529b: spend all remaining Mana, then gain twice as much Armor.
        private static void SpendAllGainArmor(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            int mana = c.RemainingMana;
            if (mana <= 0) return;
            c.UsedMana += mana;
            c.Hero.GainArmor((IPlayable)s, 2 * mana);
        }

        // TTN_487 Loken: the chosen deck minion was drawn to hand; summon an Escaped Tentacle token with its stats
        // (the bound offer proxy carries the stats the player saw, even if the hand was full and the card burned).
        private static void SummonTentacleFromDiscoveredMinion(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null || c.BoardZone.IsFull) return;
            IPlayable info = chosen;
            foreach (var offer in c.SetasideZone.GetAll())
            {
                if (offer[DiscoverRealRules.BoundEntity] != chosen.Id) continue;
                if (offer[GameTag.CREATOR] != s.Id) continue;
                if (offer[Generic.PrivateDecisionOfferTag] != c.PlayerId) continue;
                info = offer;
                break;
            }
            int attack = info is Minion infoMinion ? infoMinion.AttackDamage : info.Card.ATK;
            int health = info is Minion infoHealth ? infoHealth.Health : info.Card.Health;
            var tentacle = (Minion)Entity.FromCard(c, Cards.FromAssetId(100853), new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            tentacle.AttackDamage = attack;
            tentacle.BaseHealth = health;
            int position = s is Minion self && self.Zone == c.BoardZone ? self.ZonePosition + 1 : c.BoardZone.SlotCount;
            Generic.SummonBlock(g, tentacle, position, s);
            if (tentacle.Health <= 0) tentacle.ToBeDestroyed = true;
        }

        // TTN_465 Forge of Wills: summon an Ironbound Giant token with the chosen friendly minion's current stats and
        // its printed Rush.
        private static void ForgeOfWills(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion chosen) || chosen.Zone != c.BoardZone || chosen.IsDead || chosen.ToBeDestroyed
                || c.BoardZone.IsFull) return;
            var giant = (Minion)Entity.FromCard(c, Cards.FromAssetId(97624), new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
            giant.AttackDamage = chosen.AttackDamage;
            giant.BaseHealth = chosen.Health;
            Generic.SummonBlock(g, giant, c.BoardZone.SlotCount, s);
            if (giant.Health <= 0) giant.ToBeDestroyed = true;
        }

        // TTN_700 / TTN_700e1: summon a random 8-Cost minion.
        private static void SummonRandom8Cost(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            ComplexTask.SummonRandomMinion(GameTag.COST, 8).Process(g, c, s, t, stack);
        }

        // TTN_732 Invent-o-matic: every live, unsilenced Invent-o-matic gives the magnetized host +1/+1 (TTN_732e).
        // Invoked by MagneticTask.Attach through WildEffectHooks.Magnetized.
        internal static void OnMagnetized(Controller controller, Minion host)
        {
            if (controller == null || host == null || host.Zone != controller.BoardZone || host.IsDead || host.ToBeDestroyed)
                return;
            var game = controller.Game;
            foreach (var smith in controller.BoardZone.Interactable
                .Where(m => m.Card.Id == "TTN_732" && !m.IsSilenced && !m.IsDead && !m.ToBeDestroyed).ToArray())
                Generic.AddEnchantmentBlock(game, Cards.FromId("TTN_732e"), (IPlayable)smith, host);
        }

        // TTN_852 Noble Minibot: after attacking (standalone or as the aggregated trigger on a magnetized host),
        // give one uniformly random minion in the controller's hand +1/+1 (TTN_852e2).
        private static void NobleMinibotAttack(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var minions = c.HandZone.OfType<Minion>().Where(m => !m.ToBeDestroyed).ToArray();
            if (minions.Length == 0) return;
            var pick = minions.Length == 1 ? minions[0] : minions[g.Random.Next(minions.Length)];
            if (minions.Length > 1) g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_852e2"), (IPlayable)s, pick);
        }

        // TTN_728 Pit Stop: up to three distinct Mech identities from the actual deck (the shared DeckMinions source
        // samples every minion, while Pit Stop is limited to Mechs).
        private static Card[] PitStopOffers(Game g, Controller c, IEntity s, TaskStack stack)
        {
            var cards = c.DeckZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.MECHANICAL) && !m.ToBeDestroyed)
                .GroupBy(m => m.Card.Identity).Select(gr => gr.First().Card).ToArray();
            if (cards.Length == 0) return Array.Empty<Card>();
            int take = Math.Min(3, cards.Length);
            for (int i = 0; i < take; i++)
            {
                int j = i + g.Random.Next(cards.Length - i);
                var tmp = cards[i]; cards[i] = cards[j]; cards[j] = tmp;
            }
            if (cards.Length > 1) g.OnRandomHappened(true);
            return cards.Take(take).ToArray();
        }

        // TTN_728 Pit Stop: draw the physical Mech matching the chosen offer, then give that hand card +2/+1 (TTN_728e1).
        private static void BuffDiscoveredMech(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null) return;
            if (chosen.Zone == c.SetasideZone) c.SetasideZone.Remove(chosen);
            var physical = c.DeckZone.OfType<Minion>()
                .FirstOrDefault(m => m.Card.IsSameCardAs(chosen.Card) && m.Card.IsRace(Race.MECHANICAL) && !m.ToBeDestroyed);
            if (physical == null) return;
            var drawn = Generic.Draw(c, physical);
            if (drawn != null && drawn.Zone == c.HandZone && !drawn.ToBeDestroyed)
                Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_728e1"), (IPlayable)s, drawn);
        }

        // TTN_735 Northern Navigation: if the chosen deck spell was Frost, Freeze a random living enemy minion.
        private static void FreezeIfDiscoveredFrost(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null) return;
            IPlayable info = chosen;
            foreach (var offer in c.SetasideZone.GetAll())
            {
                if (offer[DiscoverRealRules.BoundEntity] != chosen.Id) continue;
                if (offer[GameTag.CREATOR] != s.Id) continue;
                if (offer[Generic.PrivateDecisionOfferTag] != c.PlayerId) continue;
                info = offer;
                break;
            }
            if (info.Card.Type != CardType.SPELL || info.Card[GameTag.SPELL_SCHOOL] != 3) return;
            var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
            if (enemies.Length == 0) return;
            var pick = enemies.Length == 1 ? enemies[0] : enemies[g.Random.Next(enemies.Length)];
            if (enemies.Length > 1) g.OnRandomHappened(true);
            g.Facts.Freeze(pick, s);
        }

        // TTN_744 Frozen Over: both players draw 2; each card the opponent drew is locked in hand until the end of
        // their next turn ("Frozen Solid"), so it cannot be played next turn.
        private static void FrozenOver(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            for (int i = 0; i < 2; i++) Generic.Draw(c);
            for (int i = 0; i < 2; i++)
            {
                var drawn = Generic.Draw(c.Opponent);
                if (drawn != null) PlayLockRules.LockHand(drawn, (IPlayable)s, "TTN_744e1", 1);
            }
        }

        // YOG_520 Soulburner Varia: 2 damage to the enemy hero and a random Shadow Priest spell from the hand
        // generation pool (collected after the damage so a lethal hit still resolves the full trigger).
        private static void SoulburnerVaria(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            new DamageTask(2, EntityType.OP_HERO).Process(g, c, s, t, stack);
            var pool = Cards.RandomPool(g, PoolDestination.Hand, (IPlayable)s, c).All
                .Where(card => card.Type == CardType.SPELL && card.Class == CardClass.PRIEST
                    && card[GameTag.SPELL_SCHOOL] == 6).ToArray();
            if (pool.Length == 0) return;
            var chosen = pool.Length == 1 ? pool[0] : pool[g.Random.Next(pool.Length)];
            if (pool.Length > 1) g.OnRandomHappened(true);
            Generic.AddHandPhase(c, Entity.FromCard(c, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }));
        }
    }
}
