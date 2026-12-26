using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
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
    /// <summary>
    /// TITANS (set 1858) remaining collectible cards beyond the Titan ability batch. Every script is built on an
    /// existing shared engine primitive (Battlecry/Deathrattle/spell tasks, AFTER_ATTACK / AFTER_SUMMON / TURN_END /
    /// TURN_START / DEAL_DAMAGE triggers, AdaptiveEffect/AdaptiveCostEffect, Forge and the shared Discover recipe).
    /// Official DBF ids, names, texts and printed tags are asserted against facts/violet-hold-2026-09.json at
    /// registration. Registered by <see cref="WildModules"/> and excluded from legacy random pools.
    /// </summary>
    internal static class WildTitansBatch
    {
        internal const int Titans = 1858;

        // --------------------------------------------------------------- discover pools (declared recipes)

        /// <summary>TTN_714 Runefueled Golem: any collectible weapon from any class.</summary>
        internal static readonly OfflinePoolFilter AnyClassWeapon = new OfflinePoolFilter(scope: PoolScope.Standard,
            classMode: PoolClassMode.Any, type: CardType.WEAPON);

        [OfflinePool("TTN_714", 97574)]
        internal static PoolRequirement[] Pools() => new[]
        {
            new PoolRequirement("any-class-weapon", AnyClassWeapon, new[] { "NEUTRAL" })
        };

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

            // ============================================================ NEUTRAL

            // [TTN_832] Trogg Exile — dbf 97358, 3-mana Neutral Common 4/4 with Rush.
            // Battlecry: Deal 4 damage to your hero.
            Add(97358, "TTN_832", card =>
            {
                Require(card, "Trogg Exile", CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 3, 4, 4);
                if (card[GameTag.RUSH] != 1 || card[GameTag.BATTLECRY] != 1 || card[GameTag.DEATHRATTLE] != 0
                    || card.Text != "<b>Rush</b>\n<b>Battlecry:</b> Deal 4 damage to your hero.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_832");
                card.Power = new Power { PowerTask = new DamageTask(4, EntityType.HERO) };
            });

            // [TTN_713] Angry Helhound — dbf 97573, 4-mana Neutral Rare 2/5 Beast with Rush.
            // Has +4 Attack on your turn.
            Add(97573, "TTN_713", card =>
            {
                Require(card, "Angry Helhound", CardType.MINION, CardClass.NEUTRAL, Rarity.RARE, 4, 2, 5);
                if (card[GameTag.RUSH] != 1 || !card.IsRace(Race.BEAST)
                    || card.Text != "<b>Rush</b>\nHas +4 Attack on your turn.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_713");
                card.Power = new Power
                {
                    Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD,
                        p => p.Game.CurrentPlayer == p.Controller ? 4 : 0)
                };
            });

            // [TTN_931] Imposing Anubisath — dbf 98029, 4-mana Neutral Common 7/7 with Taunt.
            // Can't attack. The pinned tag row carries no CANT_ATTACK entry, so the printed restriction is marked
            // through the shared Card.SetPrintedCantAttack helper (the Sunken TSC_065 rule).
            Add(98029, "TTN_931", card =>
            {
                Require(card, "Imposing Anubisath", CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 4, 7, 7);
                if (card[GameTag.TAUNT] != 1 || card.Text != "<b>Taunt</b>\nCan't attack.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_931");
                card.SetPrintedCantAttack();
                card.Power = new Power();
            });

            // [TTN_907] Astral Serpent — dbf 100984, 4-mana Paladin Common 3/3 Beast.
            // At the end of your turn, if this didn't attack, draw 2 cards.
            Add(100984, "TTN_907", card =>
            {
                Require(card, "Astral Serpent", CardType.MINION, CardClass.PALADIN, Rarity.COMMON, 4, 3, 3);
                if (!card.IsRace(Race.DRAGON) || card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "At the end of your turn,\nif this didn't attack,&\ndraw 2 cards.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_907");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        Condition = new SelfCondition(p => p is Minion m && m.NumAttacksThisTurn == 0),
                        SingleTask = new DrawTask(2)
                    }
                };
            });

            // [TTN_812] Victorious Vrykul — dbf 97053, 1-mana Neutral Common 1/2.
            // After this attacks, get a 2/3 Val'kyr that costs (1).
            Add(97053, "TTN_812", card =>
            {
                Require(card, "Victorious Vrykul", CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 1, 1, 2);
                if (card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "After this attacks, get a 2/3 Val'kyr that costs (1).")
                    throw new InvalidOperationException("Unexpected printed card: TTN_812");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new AddCardTo("TTN_812t", EntityType.HAND)
                    }
                };
            });
            // [TTN_812t] Victorious Val'kyr — dbf 97054, 1-mana Neutral noncollectible 2/3 token.
            Add(97054, "TTN_812t", card =>
            {
                Require(card, "Victorious Val'kyr", CardType.MINION, CardClass.NEUTRAL, Rarity.INVALID, 1, 2, 3, false);
                if (card.Text != "") throw new InvalidOperationException("Unexpected printed card: TTN_812t");
                card.Power = new Power();
            });

            // [TTN_733] Relentless Worg — dbf 98051, 3-mana Neutral Common 2/4 Beast with Rush.
            // After this attacks and kills a minion, restore this to full Health.
            Add(98051, "TTN_733", card =>
            {
                Require(card, "Relentless Worg", CardType.MINION, CardClass.NEUTRAL, Rarity.COMMON, 3, 2, 4);
                if (!card.IsRace(Race.BEAST) || card[GameTag.RUSH] != 1
                    || card.Text != "<b>Rush</b>\nAfter this attacks and\nkills a minion, restore this to full Health.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_733");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        Condition = new SelfCondition(p =>
                        {
                            var victim = p.Game.CurrentEventData?.EventTarget as Minion;
                            var self = p as Minion;
                            return victim != null && victim.Health <= 0 && (victim.IsDead || victim.ToBeDestroyed)
                                && self != null && self.Zone == self.Controller.BoardZone && !self.IsDead && self.Health > 0;
                        }),
                        SingleTask = new HealFullTask(EntityType.SOURCE)
                    }
                };
            });

            // [TTN_456] Thornveil Tentacle — dbf 97397, 2-mana Warlock Common 2/2 with Lifesteal.
            // Battlecry: Deal 2 damage to a random enemy minion.
            Add(97397, "TTN_456", card =>
            {
                Require(card, "Thornveil Tentacle", CardType.MINION, CardClass.WARLOCK, Rarity.COMMON, 2, 2, 2);
                if (card[GameTag.LIFESTEAL] != 1 || card[GameTag.BATTLECRY] != 1
                    || card.Text != "[x]<b>Lifesteal</b>\n<b>Battlecry:</b> Deal 2 damage to\na random enemy minion.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_456");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 2)
                };
            });

            // [TTN_861] Disciple of Argus — dbf 98330, 3-mana Demon Hunter Common 2/2.
            // Deathrattle: Summon two 2/2 Elementals with Taunt (TTN_862t4 Crystal Elemental).
            Add(98330, "TTN_861", card =>
            {
                Require(card, "Disciple of Argus", CardType.MINION, CardClass.DEMONHUNTER, Rarity.COMMON, 3, 2, 2);
                if (card[GameTag.DEATHRATTLE] != 1
                    || card.Text != "[x]<b>Deathrattle:</b> Summon two\n2/2 Elementals with <b>Taunt</b>.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_861");
                card.Power = new Power { DeathrattleTask = new SummonTask("TTN_862t4", 2) };
            });
            // TTN_862t4 Crystal Elemental (dbf 98348) is already registered by the Argus, the Emerald Star module.

            // [TTN_714] Runefueled Golem — dbf 97574, 4-mana Neutral Rare 4/4.
            // Battlecry: Discover a weapon from any class.
            Add(97574, "TTN_714", card =>
            {
                Require(card, "Runefueled Golem", CardType.MINION, CardClass.NEUTRAL, Rarity.RARE, 4, 4, 4);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.DISCOVER] != 1
                    || card.Text != "<b>Battlecry:</b> <b>Discover</b> a weapon from any class.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_714");
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/TTN_714/v1",
                        new DiscoverThenContinueTask(AnyClassWeapon, recipeDbfId: 97574),
                        new CustomTask((g, c, s, t, stack) =>
                        {
                            var chosen = stack.Playables.SingleOrDefault();
                            if (chosen != null && Generic.RemoveFromZone(c, chosen))
                                Generic.AddHandPhase(c, chosen);
                        }))
                };
            });

            // ============================================================ WARRIOR

            // [TTN_466] Minotauren — dbf 97678, 6-mana Warrior Rare 5/5 with Rush.
            // Whenever this minion deals damage, gain that much Armor.
            Add(97678, "TTN_466", card =>
            {
                Require(card, "Minotauren", CardType.MINION, CardClass.WARRIOR, Rarity.RARE, 6, 5, 5);
                if (card[GameTag.RUSH] != 1 || card.Text != "[x]<b>Rush</b>\nWhenever this minion\ndeals damage, gain\nthat much Armor.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_466");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEAL_DAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        FastExecution = true,
                        SingleTask = ComplexTask.Create(new GetEventNumberTask(), new ArmorTask())
                    }
                };
            });

            // [TTN_467] Craftsman's Hammer — dbf 97680, 4-mana Warrior Common 3/3 weapon.
            // Whenever your hero attacks, gain 4 Armor.
            Add(97680, "TTN_467", card =>
            {
                Require(card, "Craftsman's Hammer", CardType.WEAPON, CardClass.WARRIOR, Rarity.COMMON, 4, 3, 3);
                if (card.Text != "Whenever your hero attacks, gain 4 Armor.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_467");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        OwnerCondition = new SelfCondition(p => p == p.Controller.Hero.Weapon),
                        SingleTask = new ArmorTask(4)
                    }
                };
            });

            // ============================================================ SHAMAN

            // [TTN_725] Tempest Hammer — dbf 97729, 4-mana Shaman Rare 1/3 weapon.
            // After your hero attacks, deal 3 damage to the lowest Health enemy.
            Add(97729, "TTN_725", card =>
            {
                Require(card, "Tempest Hammer", CardType.WEAPON, CardClass.SHAMAN, Rarity.RARE, 4, 1, 3);
                if (card.Text != "After your hero attacks, deal 3 damage to the lowest Health enemy.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_725");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        OwnerCondition = new SelfCondition(p => p == p.Controller.Hero.Weapon),
                        SingleTask = new CustomTask(DamageLowestHealthEnemy)
                    }
                };
            });

            // [TTN_722] Turn the Tides — dbf 97671, 3-mana Shaman Common Nature spell, Overload: (1).
            // Give your hero +3 Attack this turn. Summon a 3/3 Elemental with Rush.
            Add(97671, "TTN_722", card =>
            {
                Require(card, "Turn the Tides", CardType.SPELL, CardClass.SHAMAN, Rarity.COMMON, 3, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 4 || card[GameTag.OVERLOAD] != 1
                    || card.Text != "[x]Give your hero +3 Attack\nthis turn. Summon a 3/3\nElemental with <b>Rush</b>.\n<b>Overload:</b> (1)")
                    throw new InvalidOperationException("Unexpected printed card: TTN_722");
                card.Overload = 1;
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("TTN_833e1", EntityType.HERO),
                        new SummonTask("TTN_833t"))
                };
            });
            // [TTN_833e1] Wavecrash — dbf 97672, +3 Attack this turn.
            Add(97672, "TTN_833e1", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Wavecrash" || card.Text != "+3 Attack this turn.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_833e1");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(3)) { IsOneTurnEffect = true }
                };
            });
            // [TTN_833t] Waveling — dbf 97673, 3-mana Shaman noncollectible 3/3 Elemental token with Rush.
            Add(97673, "TTN_833t", card =>
            {
                Require(card, "Waveling", CardType.MINION, CardClass.SHAMAN, Rarity.INVALID, 3, 3, 3, false);
                if (!card.IsRace(Race.ELEMENTAL) || card[GameTag.RUSH] != 1 || card.Text != "<b>Rush</b>")
                    throw new InvalidOperationException("Unexpected printed token: TTN_833t");
                card.Power = new Power();
            });

            // [TTN_831] Crash of Thunder — dbf 97355, 5-mana Shaman Common Nature spell.
            // Deal $3 damage to all enemies. Costs (1) less for each Nature spell you've cast this turn.
            Add(97355, "TTN_831", card =>
            {
                Require(card, "Crash of Thunder", CardType.SPELL, CardClass.SHAMAN, Rarity.COMMON, 5, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 4
                    || card.Text != "Deal $3 damage to all enemies. Costs (1) less for each Nature spell you've cast this turn.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_831");
                card.Power = new Power
                {
                    PowerTask = new DamageTask(3, EntityType.ENEMIES, spellDmg: true),
                    Aura = new AdaptiveCostEffect(p => p.Controller.CardsPlayedThisTurn.Count(
                        cardPlayed => cardPlayed.Type == CardType.SPELL && cardPlayed[GameTag.SPELL_SCHOOL] == 4))
                };
            });

            // ============================================================ MAGE

            // [TTN_085] Wisdom of Norgannon — dbf 97132, 5-mana Mage Epic Arcane spell.
            // Draw 2 cards. Costs (1) less for each different spell school you've cast this game.
            Add(97132, "TTN_085", card =>
            {
                Require(card, "Wisdom of Norgannon", CardType.SPELL, CardClass.MAGE, Rarity.EPIC, 5, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 1
                    || card.Text != "Draw 2 cards. Costs (1) less for each different spell school you've cast this game.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_085");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new DrawTask(2),
                    Aura = new AdaptiveCostEffect(p => DistinctSpellSchoolsThisGame(p.Controller))
                };
            });

            // [TTN_478] Inquisitive Creation — dbf 98136, 4-mana Mage Rare 3/4 Elemental.
            // Battlecry: Deal @ damage to all enemy minions. (Improved by each spell school you've cast this game!)
            // Printed TAG_SCRIPT_DATA_NUM_1 = 1 is the base damage; each distinct completed spell school adds one.
            Add(98136, "TTN_478", card =>
            {
                Require(card, "Inquisitive Creation", CardType.MINION, CardClass.MAGE, Rarity.RARE, 4, 3, 4);
                if (!card.IsRace(Race.MECHANICAL) || card[GameTag.BATTLECRY] != 1 || card[GameTag.TAG_SCRIPT_DATA_NUM_1] != 1
                    || card.Text != "[x]<b>Battlecry:</b> Deal @ damage\nto all enemy minions.\n<i>(Improved by each spell school\nyou've cast this game!)</i>")
                    throw new InvalidOperationException("Unexpected printed card: TTN_478");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int damage = 1 + DistinctSpellSchoolsThisGame(c);
                        new DamageTask(damage, EntityType.OP_MINIONS).Process(g, c, s, t, stack);
                    })
                };
            });

            // ============================================================ PRIEST

            // [TTN_483] Serenity — dbf 98248, 4-mana Priest Common Holy spell.
            // Give all enemy minions -2 Attack. Destroy any with 0 Attack.
            Add(98248, "TTN_483", card =>
            {
                Require(card, "Serenity", CardType.SPELL, CardClass.PRIEST, Rarity.COMMON, 4, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 5
                    || card.Text != "Give all enemy minions -2 Attack. Destroy any with 0 Attack.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_483");
                card.Power = new Power { PowerTask = new CustomTask(Serenity) };
            });
            // [TTN_483e] Serene — dbf 98250, -2 Attack.
            Add(98250, "TTN_483e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Serene" || card.Text != "-2 Attack.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_483e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(-2)) };
            });

            // [TTN_486] Monstrous Form — dbf 98278, 1-mana Warlock Common Shadow spell.
            // Give a friendly minion +3/+3 until your next turn.
            Add(98278, "TTN_486", card =>
            {
                Require(card, "Monstrous Form", CardType.SPELL, CardClass.WARLOCK, Rarity.COMMON, 1, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 6
                    || card.Text != "Give a friendly\nminion +3/+3 until your next turn.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_486");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET);
                card.Power = new Power { PowerTask = new AddEnchantmentTask("TTN_486e", EntityType.TARGET) };
            });
            // [TTN_486e] Gift of Flesh — dbf 98416, +3/+3 until next turn: removed at the caster's next TURN_START.
            Add(98416, "TTN_486e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Gift of Flesh" || card.Text != "+3/+3 until next turn.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_486e");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.AttackHealth_N(3)),
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        EitherTurn = true,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (s is Enchantment e && g.CurrentPlayer == (e.Creator?.Controller ?? e.Controller))
                                RemoveEnchantmentTask.Task.Process(g, c, s, t);
                        })
                    }
                };
            });

            // ============================================================ PALADIN

            // [TTN_853] Judge Unworthy — dbf 98055, 4-mana Paladin Epic spell (no printed spell school).
            // Set an enemy minion's Health to 1, then deal $1 damage to all enemies.
            Add(98055, "TTN_853", card =>
            {
                Require(card, "Judge Unworthy", CardType.SPELL, CardClass.PALADIN, Rarity.EPIC, 4, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 0
                    || card.Text != "Set an enemy minion's Health to 1, then deal $1 damage to all enemies.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_853");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("TTN_853e", EntityType.TARGET),
                        new DamageTask(1, EntityType.ENEMIES, spellDmg: true))
                };
            });
            // [TTN_853e] Unworthy! — dbf 98068, Health set to 1.
            Add(98068, "TTN_853e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Unworthy!" || card.Text != "Health set to 1.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_853e");
                card.Power = new Power { Enchant = new Enchant(Effects.SetMaxHealth(1)) };
            });

            // ============================================================ DEMON HUNTER

            // [TTN_841] Momentum — dbf 97477, 5-mana Demon Hunter Rare spell.
            // Give your hero +4 Attack this turn. Costs (1) less for each card you've drawn this turn.
            Add(97477, "TTN_841", card =>
            {
                Require(card, "Momentum", CardType.SPELL, CardClass.DEMONHUNTER, Rarity.RARE, 5, 0, 0);
                if (card.Text != "Give your hero +4 Attack this turn. Costs (1) less for each card you've drawn this turn.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_841");
                card.Power = new Power
                {
                    PowerTask = new AddEnchantmentTask("TTN_841e1", EntityType.HERO),
                    Aura = new AdaptiveCostEffect(p => p.Controller.NumCardsDrawnThisTurn)
                };
            });
            // [TTN_841e1] Agile — dbf 100567, +4 Attack this turn.
            Add(100567, "TTN_841e1", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Agile" || card.Text != "+4 Attack this turn.")
                    throw new InvalidOperationException("Unexpected printed enchantment: TTN_841e1");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(4)) { IsOneTurnEffect = true }
                };
            });

            // [TTN_844] Argunite Golem — dbf 97526, 3-mana Demon Hunter Common 1/5.
            // Has +1 Attack for each card you've drawn this turn.
            Add(97526, "TTN_844", card =>
            {
                Require(card, "Argunite Golem", CardType.MINION, CardClass.DEMONHUNTER, Rarity.COMMON, 3, 1, 5);
                if (card.Text != "[x]Has +1 Attack for each card\nyou've drawn this turn.")
                    throw new InvalidOperationException("Unexpected printed card: TTN_844");
                card.Power = new Power
                {
                    Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD,
                        p => p.Controller.NumCardsDrawnThisTurn)
                };
            });

            // ============================================================ YOGG-SARON MINI-SET (YOG_*)

            // [YOG_515] Eye of Chaos — dbf 101029, 5-mana Neutral Epic 5/4.
            // Battlecry: Get two 1/1 Chaotic Tendrils (YOG_514).
            Add(101029, "YOG_515", card =>
            {
                Require(card, "Eye of Chaos", CardType.MINION, CardClass.NEUTRAL, Rarity.EPIC, 5, 5, 4);
                if (card[GameTag.BATTLECRY] != 1 || card.Text != "<b>Battlecry:</b> Get two\n1/1 Chaotic Tendrils.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_515");
                card.Power = new Power { PowerTask = new AddCardTo("YOG_514", EntityType.HAND, 2) };
            });

            // [YOG_523] Infested Watcher — dbf 101099, 4-mana Shaman Common 4/4 with Taunt.
            // Deathrattle: Get two 1/1 Chaotic Tendrils.
            Add(101099, "YOG_523", card =>
            {
                Require(card, "Infested Watcher", CardType.MINION, CardClass.SHAMAN, Rarity.COMMON, 4, 4, 4);
                if (card[GameTag.TAUNT] != 1 || card[GameTag.DEATHRATTLE] != 1
                    || card.Text != "[x]<b>Taunt</b>\n<b>Deathrattle:</b> Get two\n1/1 Chaotic Tendrils.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_523");
                card.Power = new Power { DeathrattleTask = new AddCardTo("YOG_514", EntityType.HAND, 2) };
            });

            // [YOG_517] Tentacle Tender — dbf 101045, 3-mana Warlock Common 2/5.
            // At the end of your turn, get a 1/1 Chaotic Tendril.
            Add(101045, "YOG_517", card =>
            {
                Require(card, "Tentacle Tender", CardType.MINION, CardClass.WARLOCK, Rarity.COMMON, 3, 2, 5);
                if (card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "At the end of your turn,\nget a 1/1 Chaotic Tendril.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_517");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new AddCardTo("YOG_514", EntityType.HAND) }
                };
            });

            // [YOG_403] Aerosoilizer — dbf 101685, 3-mana Druid Common 2/2.
            // Battlecry and Deathrattle: Summon a 2/2 Treant (the TITANS Treant token TTN_950t2).
            Add(101685, "YOG_403", card =>
            {
                Require(card, "Aerosoilizer", CardType.MINION, CardClass.DRUID, Rarity.COMMON, 3, 2, 2);
                if (card[GameTag.BATTLECRY] != 1 || card[GameTag.DEATHRATTLE] != 1
                    || card.Text != "<b>Battlecry and Deathrattle:</b> Summon a 2/2 Treant.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_403");
                card.Power = new Power
                {
                    PowerTask = new SummonTask("TTN_950t2"),
                    DeathrattleTask = new SummonTask("TTN_950t2")
                };
            });
            // [TTN_950t2] Treant — dbf 99806, 1-mana Druid noncollectible 2/2 token shared by the TITANS Treant cards.
            Add(99806, "TTN_950t2", card =>
            {
                Require(card, "Treant", CardType.MINION, CardClass.DRUID, Rarity.INVALID, 1, 2, 2, false);
                if (card.Text != "") throw new InvalidOperationException("Unexpected printed token: TTN_950t2");
                card.Power = new Power();
            });

            // [YOG_505] Bestial Madness — dbf 100989, 2-mana Hunter Rare Shadow spell.
            // Give +1 Attack to all minions in your hand, deck, and battlefield.
            Add(100989, "YOG_505", card =>
            {
                Require(card, "Bestial Madness", CardType.SPELL, CardClass.HUNTER, Rarity.RARE, 2, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 6
                    || card.Text != "[x]Give +1 Attack to all\nminions in your hand,\ndeck, and battlefield.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_505");
                card.Power = new Power { PowerTask = new CustomTask(BestialMadness) };
            });
            // [YOG_505e] Thrilling — dbf 100990, +1 Attack.
            Add(100990, "YOG_505e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Thrilling" || card.Text != "+1 Attack")
                    throw new InvalidOperationException("Unexpected printed enchantment: YOG_505e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
            });

            // [YOG_508] Twilight Torrent — dbf 101003, 2-mana Priest Common Shadow spell.
            // Choose a character. If it's friendly, restore 6 Health. If it's an enemy, deal 3 damage.
            Add(101003, "YOG_508", card =>
            {
                Require(card, "Twilight Torrent", CardType.SPELL, CardClass.PRIEST, Rarity.COMMON, 2, 0, 0);
                if (card[GameTag.SPELL_SCHOOL] != 6
                    || card.Text != "Choose a character. If it's friendly, restore #6 Health. If it's an enemy, deal $3 damage.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_508");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY);
                card.Power = new Power { PowerTask = new CustomTask(TwilightTorrent) };
            });

            // [YOG_526] Tentacle Grip — dbf 101557, 2-mana Rogue Common spell.
            // Deal $3 damage. Combo: Get a 1/1 Chaotic Tendril.
            Add(101557, "YOG_526", card =>
            {
                Require(card, "Tentacle Grip", CardType.SPELL, CardClass.ROGUE, Rarity.COMMON, 2, 0, 0);
                if (card[GameTag.COMBO] != 1 || card.Text != "Deal $3 damage.\n<b>Combo:</b> Get a 1/1 Chaotic Tendril.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_526");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY);
                card.Power = new Power
                {
                    PowerTask = new DamageTask(3, EntityType.TARGET, spellDmg: true),
                    // Combo replaces the base task in the shared runner, so the Combo branch repeats the damage and
                    // adds the Chaotic Tendril ("Deal $3 damage. Combo: Get a 1/1 Chaotic Tendril.").
                    ComboTask = ComplexTask.Create(
                        new DamageTask(3, EntityType.TARGET, spellDmg: true),
                        new AddCardTo("YOG_514", EntityType.HAND))
                };
            });

            // [YOG_521] Saronite Shambler — dbf 101080, 2-mana Demon Hunter Rare 2/3 Elemental.
            // Battlecry: If you've cast 5 or more spells this game, give your hero +4 Attack this turn.
            Add(101080, "YOG_521", card =>
            {
                Require(card, "Saronite Shambler", CardType.MINION, CardClass.DEMONHUNTER, Rarity.RARE, 2, 2, 3);
                if (!card.IsRace(Race.ELEMENTAL) || card[GameTag.BATTLECRY] != 1 || card[(GameTag)2460] != 5
                    || card.Text != "[x]<b>Battlecry:</b> If you've cast\n5 or more spells this game,\ngive your hero +4 Attack\nthis turn. @ <i>({0} left!)</i>@ <i>(Ready!)</i>")
                    throw new InvalidOperationException("Unexpected printed card: YOG_521");
                card.Power = new Power { PowerTask = new CustomTask(YOG521) };
            });
            // [YOG_521e] Spiky — dbf 101081, +4 Attack this turn.
            Add(101081, "YOG_521e", card =>
            {
                if (card.Type != CardType.ENCHANTMENT || card.Collectible || (int)card.Set != Titans
                    || card.Name != "Spiky" || card.Text != "+4 Attack this turn.")
                    throw new InvalidOperationException("Unexpected printed enchantment: YOG_521e");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(4)) { IsOneTurnEffect = true }
                };
            });

            // [YOG_518] Meddlesome Servant — dbf 101075, 3-mana Mage Rare 3/4.
            // Battlecry: If you've cast 5 or more spells this game, draw 2 cards.
            Add(101075, "YOG_518", card =>
            {
                Require(card, "Meddlesome Servant", CardType.MINION, CardClass.MAGE, Rarity.RARE, 3, 3, 4);
                if (card[GameTag.BATTLECRY] != 1 || card[(GameTag)2460] != 5
                    || card.Text != "<b>Battlecry:</b> If you've cast\n5 or more spells this\ngame, draw 2 cards.@\n<i>({0} left!)</i>@ <i>(Ready!)</i>")
                    throw new InvalidOperationException("Unexpected printed card: YOG_518");
                card.Power = new Power { PowerTask = new CustomTask(YOG518) };
            });

            // [YOG_411] Prison Breaker — dbf 101698, 4-mana Neutral Rare 4/4.
            // Battlecry: If you've cast 5 or more spells this game, deal 2 damage to all enemies.
            Add(101698, "YOG_411", card =>
            {
                Require(card, "Prison Breaker", CardType.MINION, CardClass.NEUTRAL, Rarity.RARE, 4, 4, 4);
                if (card[GameTag.BATTLECRY] != 1 || card[(GameTag)2460] != 5
                    || card.Text != "[x]<b>Battlecry:</b> If you've cast 5\nor more spells this game,\ndeal 2 damage to all\nenemies. @ <i>({0} left!)</i>@ <i>(Ready!)</i>")
                    throw new InvalidOperationException("Unexpected printed card: YOG_411");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (SpellsCastThisGame(c) >= 5)
                            new DamageTask(2, EntityType.ENEMIES).Process(g, c, s, t, stack);
                    })
                };
            });

            // [YOG_528] Contaminated Lasher — dbf 101563, 3-mana Druid Rare 3/3.
            // Battlecry: If you've cast 5 or more spells this game, refresh 4 Mana Crystals.
            Add(101563, "YOG_528", card =>
            {
                Require(card, "Contaminated Lasher", CardType.MINION, CardClass.DRUID, Rarity.RARE, 3, 3, 3);
                if (card[GameTag.BATTLECRY] != 1 || card[(GameTag)2460] != 5
                    || card.Text != "[x]<b>Battlecry:</b> If you've cast 5\nor more spells this game,\n_refresh 4 Mana Crystals.@\n<i>({0} left!)</i>@\n<i>(Ready!)</i>")
                    throw new InvalidOperationException("Unexpected printed card: YOG_528");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (SpellsCastThisGame(c) >= 5)
                            new EffectContext(g, c.Id, s.Id, stack: stack).RefreshMana(4);
                    })
                };
            });

            // [YOG_512] Sickly Grimewalker — dbf 101015, 3-mana Death Knight Common 2/4 Undead.
            // After you summon an Undead, give it Poisonous.
            Add(101015, "YOG_512", card =>
            {
                Require(card, "Sickly Grimewalker", CardType.MINION, CardClass.DEATHKNIGHT, Rarity.COMMON, 3, 2, 4);
                if (!card.IsRace(Race.UNDEAD) || card[GameTag.TRIGGER_VISUAL] != 1
                    || card.Text != "[x]After you summon an\n Undead, give it <b>Poisonous</b>.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_512");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        Condition = new SelfCondition(p => p.Card.IsRace(Race.UNDEAD)),
                        SingleTask = ComplexTask.Poisonous(EntityType.TARGET)
                    }
                };
            });

            // [YOG_402] Mindbender — dbf 101661, 4-mana Demon Hunter Common 4/4.
            // Battlecry: Deal 1 damage for each card you have drawn this turn.
            Add(101661, "YOG_402", card =>
            {
                Require(card, "Mindbender", CardType.MINION, CardClass.DEMONHUNTER, Rarity.COMMON, 4, 4, 4);
                if (card[GameTag.BATTLECRY] != 1
                    || card.Text != "<b>Battlecry:</b> Deal 1 damage for each card you have drawn this turn.@ <i>(@)</i>")
                    throw new InvalidOperationException("Unexpected printed card: YOG_402");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int count = c.NumCardsDrawnThisTurn;
                        if (count > 0 && t is ICharacter target && target.Health > 0 && !target.IsDead)
                            new DamageTask(count, EntityType.TARGET).Process(g, c, s, target, stack);
                    })
                };
            });

            // [YOG_527] Tiny Worldbreaker — dbf 101559, 4-mana Rogue Common 4/4 Mech.
            // Battlecry: If you control another Mech, deal 4 damage.
            Add(101559, "YOG_527", card =>
            {
                Require(card, "Tiny Worldbreaker", CardType.MINION, CardClass.ROGUE, Rarity.COMMON, 4, 4, 4);
                if (!card.IsRace(Race.MECHANICAL) || card[GameTag.BATTLECRY] != 1
                    || card.Text != "<b>Battlecry:</b> If you\ncontrol another Mech,\ndeal 4 damage.")
                    throw new InvalidOperationException("Unexpected printed card: YOG_527");
                Target(card, PlayReq.REQ_TARGET_TO_PLAY);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        bool otherMech = c.BoardZone.Interactable.Any(m => m != s && m.Card.IsRace(Race.MECHANICAL));
                        if (otherMech && t is ICharacter target && target.Health > 0 && !target.IsDead)
                            new DamageTask(4, EntityType.TARGET).Process(g, c, s, target, stack);
                    })
                };
            });
        }

        // ================================================================ shared helpers

        // Distinct nonzero spell schools the controller has completed a cast with this game (Player or Repeat
        // casts, matching Coral Keeper TSC_648 and Flickering Lightbot MIS_918). A countered or school-less spell
        // never counts.
        private static int DistinctSpellSchoolsThisGame(Controller controller) =>
            controller.Game.HistoryFacts.Query.Casts()
                .Where(f => f.ControllerId == controller.Id && f.Outcome == HistoryCastOutcome.Completed
                    && (f.CasterKind == HistoryCastKind.Player || f.CasterKind == HistoryCastKind.Repeat)
                    && f.SpellSchool != 0)
                .Select(f => f.SpellSchool).Distinct().Count();

        // Completed spells cast by this controller this game. Used by YOG_518/YOG_411/YOG_521/YOG_528's
        // "If you've cast 5 or more spells this game" Battlecry condition (same cast ledger as above).
        private static int SpellsCastThisGame(Controller controller) =>
            controller.Game.HistoryFacts.Query.Casts()
                .Count(f => f.ControllerId == controller.Id && f.Outcome == HistoryCastOutcome.Completed
                    && (f.CasterKind == HistoryCastKind.Player || f.CasterKind == HistoryCastKind.Repeat));

        // TTN_483 Serenity: apply TTN_483e (-2 Attack) to every living enemy minion, then destroy each one whose
        // Attack has fallen to 0 or less. Untouchable minions are excluded by the Interactable board view.
        private static void Serenity(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var signature = Cards.FromId("TTN_483e");
            foreach (var enemy in c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray())
                Generic.AddEnchantmentBlock(g, signature, (IPlayable)s, enemy);
            g.AuraUpdate();
            var zero = c.Opponent.BoardZone.Interactable
                .Where(m => !m.IsDead && !m.ToBeDestroyed && m.AttackDamage <= 0).Cast<IPlayable>().ToList();
            if (zero.Count > 0)
                new DestroyTask(EntityType.STACK).Process(g, c, s, null, new TaskStack { Playables = zero });
        }

        // TTN_725 Tempest Hammer: 3 damage to the lowest Health enemy (enemy hero or living enemy minion). Ties are
        // resolved uniformly at random with one OnRandomHappened notification; the hit re-evaluates living enemies.
        private static void DamageLowestHealthEnemy(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var enemies = new List<ICharacter>();
            if (!c.Opponent.Hero.IsDead) enemies.Add(c.Opponent.Hero);
            enemies.AddRange(c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed));
            if (enemies.Count == 0) return;
            int lowest = enemies.Min(e => e.Health);
            var tied = enemies.Where(e => e.Health == lowest).ToArray();
            var pick = tied.Length == 1 ? tied[0] : tied[g.Random.Next(tied.Length)];
            if (tied.Length > 1) g.OnRandomHappened(true);
            new DamageTask(3, EntityType.TARGET).Process(g, c, s, pick, stack);
        }

        // YOG_505 Bestial Madness: +1 Attack to every minion in the controller's hand and deck and every minion on
        // the battlefield (both sides). Documented cards/enchantments keep their printed +1 Attack actor YOG_505e.
        private static void BestialMadness(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var signature = Cards.FromId("YOG_505e");
            foreach (var m in c.HandZone.OfType<Minion>().Where(m => true).ToArray())
                Generic.AddEnchantmentBlock(g, signature, (IPlayable)s, m);
            foreach (var m in c.DeckZone.OfType<Minion>().ToArray())
                Generic.AddEnchantmentBlock(g, signature, (IPlayable)s, m);
            foreach (var m in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).ToArray())
                if (!m.IsDead && !m.ToBeDestroyed)
                    Generic.AddEnchantmentBlock(g, signature, (IPlayable)s, m);
            g.AuraUpdate();
        }

        // YOG_508 Twilight Torrent: friendly target restores 6 Health; enemy target takes $3 damage (Spell Damage
        // applies to the damage branch only; the heal is never scaled).
        private static void TwilightTorrent(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is ICharacter target) || target.IsDead || target.ToBeDestroyed) return;
            if (target.Controller == c)
                new HealTask(6, EntityType.TARGET).Process(g, c, s, target, stack);
            else
                new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(g, c, s, target, stack);
        }

        // YOG_521 Saronite Shambler: with 5+ completed spells this game, the hero gains +4 Attack this turn.
        private static void YOG521(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (SpellsCastThisGame(c) >= 5)
                new AddEnchantmentTask("YOG_521e", EntityType.HERO).Process(g, c, s, t, stack);
        }

        // YOG_518 Meddlesome Servant: with 5+ completed spells this game, draw 2 cards.
        private static void YOG518(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (SpellsCastThisGame(c) >= 5)
                new DrawTask(2).Process(g, c, s, t, stack);
        }
    }
}
