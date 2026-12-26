using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.Wild
{
    /// <summary>
    /// THE_SUNKEN_CITY (set 1658) batch: the collectible Voyage to the Sunken City cards that are still missing
    /// executable scripts, together with the tokens and enchantments they create. Every effect is built on an
    /// existing shared engine primitive (Battlecry / Deathrattle tasks, AFTER_SUMMON and TURN_END triggers, the
    /// Dormant rule and the printed keyword tags). Registered by <see cref="WildModules"/> as Wild effect modules and
    /// kept out of the frozen legacy random pools. Runtime proofs: tests/engine-proof/SunkenBatchProof.cs.
    /// </summary>
    internal static class WildSunkenBatch
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            WildSunkenCompletion.Apply(register);

            void Ready(Card card)
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
            }
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card => { Ready(card); configure?.Invoke(card); });
            }

            // [TSC_001] 2-mana 0/2 Neutral Common Mech: Deathrattle: Deal 4 damage to the enemy hero.
            Add(71688, "TSC_001", card =>
            {
                Require(card, "TSC_001", CardType.MINION, 2, 0, 2, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.MECHANICAL) && card.Deathrattle, "TSC_001", "Mech Deathrattle");
                card.Power = new Power { DeathrattleTask = new DamageTask(4, EntityType.OP_HERO) };
            });

            // [TSC_007] 5-mana 6/4 Neutral Common Pirate: Dormant for 1 turn. Rush. Immune while attacking.
            // Dormant is the shared turn-timer rule; Rush (791) and Immune while attacking (373) are printed tags.
            Add(71695, "TSC_007", card =>
            {
                Require(card, "TSC_007", CardType.MINION, 5, 6, 4, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.IMMUNE_WHILE_ATTACKING] == 1 && card[GameTag.RUSH] == 1,
                    "TSC_007", "Pirate Rush Immune while attacking");
                card.Dormant = new DormantDefinition(1, null);
                card.Power = new Power();
            });

            // [TSC_013] 3-mana 2/4 Neutral Common Murloc: Dormant for 1 turn. Rush, Poisonous.
            Add(71729, "TSC_013", card =>
            {
                Require(card, "TSC_013", CardType.MINION, 3, 2, 4, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.MURLOC) && card[GameTag.POISONOUS] == 1 && card[GameTag.RUSH] == 1,
                    "TSC_013", "Murloc Rush Poisonous");
                card.Dormant = new DormantDefinition(1, null);
                card.Power = new Power();
            });

            // [TSC_065] 1-mana 4/3 Neutral Rare Beast: Can't attack.
            // The pinned facts row carries no CANT_ATTACK tag, so the script marks the printed restriction on the
            // definition through the shared Card.SetPrintedCantAttack helper (CantAttack flag + tag).
            Add(73799, "TSC_065", card =>
            {
                Require(card, "TSC_065", CardType.MINION, 1, 4, 3, CardClass.NEUTRAL, Rarity.RARE);
                Require(card.IsRace(Race.BEAST), "TSC_065", "Beast");
                card.SetPrintedCantAttack();
                card.Power = new Power();
            });

            // [TSC_614] Voidgill 鈥?2-mana 3/2 Warlock Rare Murloc: Deathrattle: Give all Murlocs in your hand +1/+1.
            Add(71924, "TSC_614", card =>
            {
                Require(card, "TSC_614", CardType.MINION, 2, 3, 2, CardClass.WARLOCK, Rarity.RARE);
                Require(card.IsRace(Race.MURLOC) && card.Deathrattle, "TSC_614", "Murloc Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(BuffHandMurlocs) };
            });
            // [TSC_614e] Void Powered 鈥?+1/+1.
            Add(71969, "TSC_614e", card =>
            {
                RequireEnchant(card, "TSC_614e", CardClass.WARLOCK, "Void Powered");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [TSC_935] Selfish Shellfish 鈥?4-mana 7/7 Neutral Common Beast: Deathrattle: Your opponent draws 2 cards.
            Add(72504, "TSC_935", card =>
            {
                Require(card, "TSC_935", CardType.MINION, 4, 7, 7, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.BEAST) && card.Deathrattle, "TSC_935", "Beast Deathrattle");
                card.Power = new Power { DeathrattleTask = ComplexTask.Repeat(new DrawOpTask(), 2) };
            });

            // [TSC_647] Pelican Diver 鈥?1-mana 4/1 Neutral Common Beast with Rush (printed tag 791).
            // The script has no effect beyond the printed keyword.
            Add(72938, "TSC_647", card =>
            {
                Require(card, "TSC_647", CardType.MINION, 1, 4, 1, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.BEAST) && card[GameTag.RUSH] == 1, "TSC_647", "Beast Rush");
                card.Power = new Power();
            });

            // [TSC_960] Twin-fin Fin Twin 鈥?3-mana 2/1 Neutral Rare Murloc: Rush. Battlecry: Summon a copy of this.
            Add(74652, "TSC_960", card =>
            {
                Require(card, "TSC_960", CardType.MINION, 3, 2, 1, CardClass.NEUTRAL, Rarity.RARE);
                Require(card.IsRace(Race.MURLOC) && card[GameTag.RUSH] == 1 && card[GameTag.BATTLECRY] == 1,
                    "TSC_960", "Murloc Rush Battlecry");
                card.Power = new Power { PowerTask = new SummonCopyTask(EntityType.SOURCE) };
            });

            // [TSC_646] Seascout Operator 鈥?3-mana 2/4 Neutral Common: Battlecry: If you control a Mech,
            // summon two 2/1 Mechafish.
            Add(72932, "TSC_646", card =>
            {
                Require(card, "TSC_646", CardType.MINION, 3, 2, 4, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1 && card.Races.Count == 0, "TSC_646", "Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(SeascoutOperator) };
            });
            // [TSC_646t] Mechafish 鈥?1-mana 2/1 Neutral Common Mech token.
            Add(72934, "TSC_646t", card =>
            {
                Require(card, "TSC_646t", CardType.MINION, 1, 2, 1, CardClass.NEUTRAL, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.MECHANICAL), "TSC_646t", "non-collectible Mech");
                card.Power = new Power();
            });

            // [TSC_941] Guard the City 鈥?2-mana Warrior Common spell: Gain 3 Armor. Summon a 2/3 Naga with Taunt.
            Add(72590, "TSC_941", card =>
            {
                Require(card, "TSC_941", CardType.SPELL, 2, 0, 0, CardClass.WARRIOR, Rarity.COMMON);
                Require(card[GameTag.TAUNT] == 0, "TSC_941", "spell data");
                card.Power = new Power { PowerTask = ComplexTask.Create(new ArmorTask(3), new SummonTask("TSC_941t")) };
            });
            // [TSC_941t] Naga Centaur 鈥?2-mana 2/3 Warrior Common Naga token with Taunt.
            Add(74675, "TSC_941t", card =>
            {
                Require(card, "TSC_941t", CardType.MINION, 2, 2, 3, CardClass.WARRIOR, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.NAGA) && card[GameTag.TAUNT] == 1,
                    "TSC_941t", "non-collectible Naga with Taunt");
                card.Power = new Power();
            });

            // [TSC_631] Schooling 鈥?1-mana Shaman Common spell: Add three 1/1 Piranha Swarmers to your hand.
            Add(72416, "TSC_631", card =>
            {
                Require(card, "TSC_631", CardType.SPELL, 1, 0, 0, CardClass.SHAMAN, Rarity.COMMON);
                card.Power = new Power { PowerTask = new AddCardTo("TSC_638t", EntityType.HAND, 3) };
            });

            // [TSC_922] Anchored Totem 鈥?2-mana 0/3 Shaman Common Totem: After you summon a 1-Cost minion,
            // give it +2/+1. AFTER_SUMMON (MINIONS_EXCEPT_SELF) hands the summoned minion as TARGET, like
            // DMF_237 Carnival Barker; the Totem itself never buffs its own entry.
            Add(72314, "TSC_922", card =>
            {
                Require(card, "TSC_922", CardType.MINION, 2, 0, 3, CardClass.SHAMAN, Rarity.COMMON);
                Require(card.IsRace(Race.TOTEM) && card[GameTag.TRIGGER_VISUAL] == 1, "TSC_922", "Totem trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                        Condition = new SelfCondition(p => p is Minion m && m.Cost == 1),
                        SingleTask = new AddEnchantmentTask("TSC_922e", EntityType.TARGET)
                    }
                };
            });
            // [TSC_922e] Sink or Swim 鈥?+2/+1.
            Add(72599, "TSC_922e", card =>
            {
                RequireEnchant(card, "TSC_922e", CardClass.SHAMAN, "Sink or Swim");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) };
            });

            // [TSC_632] Click-Clocker 鈥?1-mana 1/1 Neutral Common Mech with Divine Shield (printed):
            // Battlecry: Give a random Mech in your hand +1/+1.
            Add(72417, "TSC_632", card =>
            {
                Require(card, "TSC_632", CardType.MINION, 1, 1, 1, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.DIVINE_SHIELD] == 1 && card[GameTag.BATTLECRY] == 1,
                    "TSC_632", "Divine Shield Mech Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(BuffRandomMechInHand) };
            });
            // [TSC_632e] Robo-claws 鈥?+1/+1.
            Add(80796, "TSC_632e", card =>
            {
                RequireEnchant(card, "TSC_632e", CardClass.NEUTRAL, "Robo-claws");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [TID_716] Tidal Revenant 鈥?8-mana 5/8 Warrior Common Elemental:
            // Battlecry: Deal 5 damage. Gain 8 Armor. Target is chosen on play (same shape as Windpeak Wyrm).
            Add(75635, "TID_716", card =>
            {
                Require(card, "TID_716", CardType.MINION, 8, 5, 8, CardClass.WARRIOR, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "TID_716", "Elemental Battlecry");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(new DamageTask(5, EntityType.TARGET), new ArmorTask(8))
                };
            });

            // [TSC_638] Piranha Swarmer 鈥?1-mana 1/1 Neutral Common Beast with Rush (printed):
            // After you summon a Piranha Swarmer, gain +1 Attack.
            // One shared script on the collectible and its four non-collectible art tokens (TSC_638t..TSC_638t4),
            // so every summoned Swarmer buffs each other friendly Swarmer already in play (never itself: the
            // AFTER_SUMMON rule does not validate for the entering minion and MINIONS_EXCEPT_SELF excludes it).
            void PiranhaSwarmer(Card card)
            {
                Require(card, card.Id, CardType.MINION, 1, 1, 1, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.BEAST) && card[GameTag.RUSH] == 1 && card[GameTag.TRIGGER_VISUAL] == 1,
                    card.Id, "Rush Beast trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                        Condition = new SelfCondition(p => p is Minion m && m.Card.Id.StartsWith("TSC_638", StringComparison.Ordinal)),
                        SingleTask = new AddEnchantmentTask("TSC_638e", EntityType.SOURCE)
                    }
                };
            }
            Add(72509, "TSC_638", PiranhaSwarmer);
            Add(80169, "TSC_638t", PiranhaSwarmer);
            Add(80170, "TSC_638t2", PiranhaSwarmer);
            Add(80171, "TSC_638t3", PiranhaSwarmer);
            Add(80172, "TSC_638t4", PiranhaSwarmer);
            // [TSC_638e] Swarming 鈥?Increased Attack (+1 Attack).
            Add(72552, "TSC_638e", card =>
            {
                RequireEnchant(card, "TSC_638e", CardClass.NEUTRAL, "Swarming");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
            });

            // [TSC_640] Reefwalker 鈥?3-mana 3/2 Neutral Common Elemental:
            // Battlecry and Deathrattle: Summon a 1/1 Piranha Swarmer (token TSC_638t3).
            Add(72586, "TSC_640", card =>
            {
                Require(card, "TSC_640", CardType.MINION, 3, 3, 2, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1 && card[GameTag.DEATHRATTLE] == 1,
                    "TSC_640", "Elemental Battlecry Deathrattle");
                card.Power = new Power
                {
                    PowerTask = new SummonTask("TSC_638t3"),
                    DeathrattleTask = new SummonTask("TSC_638t3")
                };
            });

            // [TSC_633] Piranha Poacher 鈥?3-mana 2/5 Shaman Rare Murloc:
            // At the end of your turn, add a 1/1 Piranha Swarmer (token TSC_638t2) to your hand.
            Add(72418, "TSC_633", card =>
            {
                Require(card, "TSC_633", CardType.MINION, 3, 2, 5, CardClass.SHAMAN, Rarity.RARE);
                Require(card.IsRace(Race.MURLOC) && card[GameTag.TRIGGER_VISUAL] == 1, "TSC_633", "Murloc trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new AddCardTo("TSC_638t2", EntityType.HAND)
                    }
                };
            });

            // ================================================================ Azsharan bottom-of-deck cycle
            // DeckZone index 0 is the bottom of the deck (DredgeRules / Radar Detector); PutOnBottom adds a new
            // token copy there through DeckZone.AddGenerated, like ImpGangStooge.

            // [TSC_039] Azsharan Scavenger — 2-mana 2/3 Warlock Common Murloc:
            // Battlecry: Put a 'Sunken Scavenger' on the bottom of your deck.
            Add(72254, "TSC_039", card =>
            {
                Require(card, "TSC_039", CardType.MINION, 2, 2, 3, CardClass.WARLOCK, Rarity.COMMON);
                Require(card.IsRace(Race.MURLOC) && card[GameTag.BATTLECRY] == 1, "TSC_039", "Murloc Battlecry");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => PutOnBottom(g, c, s, "TSC_039t")) };
            });
            // [TSC_039t] Sunken Scavenger — 2-mana 2/3 Warlock Murloc token:
            // Battlecry: Give your other Murlocs +1/+1 (wherever they are). Hand, deck and battlefield Murlocs other
            // than this minion receive the official TSC_039te +1/+1.
            Add(78672, "TSC_039t", card =>
            {
                Require(card, "TSC_039t", CardType.MINION, 2, 2, 3, CardClass.WARLOCK, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.MURLOC) && card[GameTag.BATTLECRY] == 1,
                    "TSC_039t", "non-collectible Murloc Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(BuffOtherMurlocsEverywhere) };
            });
            // [TSC_039te] Mllgggrrrr — +1/+1.
            Add(78674, "TSC_039te", card =>
            {
                RequireEnchant(card, "TSC_039te", CardClass.WARLOCK, "Mllgggrrrr");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [TSC_644] Azsharan Mooncatcher — 3-mana 4/2 Paladin Rare Mech with Divine Shield (printed):
            // Battlecry: Put a 'Sunken Mooncatcher' on the bottom of your deck.
            Add(72926, "TSC_644", card =>
            {
                Require(card, "TSC_644", CardType.MINION, 3, 4, 2, CardClass.PALADIN, Rarity.RARE);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.DIVINE_SHIELD] == 1 && card[GameTag.BATTLECRY] == 1,
                    "TSC_644", "Divine Shield Mech Battlecry");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => PutOnBottom(g, c, s, "TSC_644t")) };
            });
            // [TSC_644t] Sunken Mooncatcher — 3-mana 4/2 Paladin Mech token with Divine Shield (printed):
            // Battlecry: Summon a copy of this.
            Add(74957, "TSC_644t", card =>
            {
                Require(card, "TSC_644t", CardType.MINION, 3, 4, 2, CardClass.PALADIN, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.MECHANICAL) && card[GameTag.DIVINE_SHIELD] == 1 &&
                    card[GameTag.BATTLECRY] == 1, "TSC_644t", "non-collectible Divine Shield Mech Battlecry");
                card.Power = new Power { PowerTask = new SummonCopyTask(EntityType.SOURCE) };
            });

            // [TSC_919] Azsharan Sentinel — 5-mana 5/6 Neutral Common with Taunt (printed):
            // Deathrattle: Put a 'Sunken Sentinel' on the bottom of your deck.
            Add(72212, "TSC_919", card =>
            {
                Require(card, "TSC_919", CardType.MINION, 5, 5, 6, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.TAUNT] == 1 && card.Deathrattle, "TSC_919", "Taunt Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, k) => PutOnBottom(g, c, s, "TSC_919t")) };
            });
            // [TSC_919t] Sunken Sentinel — 5-mana 5/6 Neutral token: Divine Shield, Taunt, Lifesteal (printed tags).
            Add(72213, "TSC_919t", card =>
            {
                Require(card, "TSC_919t", CardType.MINION, 5, 5, 6, CardClass.NEUTRAL, Rarity.INVALID);
                Require(!card.Collectible && card[GameTag.TAUNT] == 1 && card[GameTag.DIVINE_SHIELD] == 1 &&
                    card[GameTag.LIFESTEAL] == 1, "TSC_919t", "non-collectible Divine Shield Taunt Lifesteal");
                card.Power = new Power();
            });

            // [TSC_913] Azsharan Trident — 3-mana 3/2 Warrior Common weapon:
            // Deathrattle: Put a 'Sunken Trident' on the bottom of your deck.
            Add(72113, "TSC_913", card =>
            {
                Require(card, "TSC_913", CardType.WEAPON, 3, 3, 2, CardClass.WARRIOR, Rarity.COMMON);
                Require(card.Deathrattle, "TSC_913", "weapon Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, k) => PutOnBottom(g, c, s, "TSC_913t")) };
            });
            // [TSC_913t] Sunken Trident — 3-mana 3/2 Warrior weapon token:
            // After your hero attacks, deal 2 damage to all enemy minions. Attaches to the controller's hero
            // AfterAttackTrigger while this weapon is equipped (same shape as Outrider's Axe BAR_844).
            Add(72114, "TSC_913t", card =>
            {
                Require(card, "TSC_913t", CardType.WEAPON, 3, 3, 2, CardClass.WARRIOR, Rarity.INVALID);
                Require(!card.Collectible && card[GameTag.TRIGGER_VISUAL] == 1, "TSC_913t", "non-collectible trigger weapon");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        OwnerCondition = new SelfCondition(p => p == p.Controller.Hero.Weapon),
                        SingleTask = new DamageTask(2, EntityType.OP_MINIONS)
                    }
                };
            });

            // [TSC_057] Azsharan Defector — 4-mana 5/3 Demon Hunter Rare with Rush (printed):
            // Deathrattle: Put a 'Sunken Defector' on the bottom of your deck.
            Add(72657, "TSC_057", card =>
            {
                Require(card, "TSC_057", CardType.MINION, 4, 5, 3, CardClass.DEMONHUNTER, Rarity.RARE);
                Require(card[GameTag.RUSH] == 1 && card.Deathrattle, "TSC_057", "Rush Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, k) => PutOnBottom(g, c, s, "TSC_057t")) };
            });
            // [TSC_057t] Sunken Defector — 4-mana 5/3 Demon Hunter Naga token with Charge (printed):
            // After this attacks, deal 5 damage to a random enemy minion.
            Add(75064, "TSC_057t", card =>
            {
                Require(card, "TSC_057t", CardType.MINION, 4, 5, 3, CardClass.DEMONHUNTER, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.NAGA) && card[GameTag.CHARGE] == 1 && card[GameTag.TRIGGER_VISUAL] == 1,
                    "TSC_057t", "non-collectible Charge Naga trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 5)
                    }
                };
            });

            // [TSC_927] Azsharan Gardens — 1-mana Druid Common spell:
            // Give all minions in your hand +1/+1. Put a 'Sunken Gardens' on the bottom of your deck.
            Add(72336, "TSC_927", card =>
            {
                Require(card, "TSC_927", CardType.SPELL, 1, 0, 0, CardClass.DRUID, Rarity.COMMON);
                card.Power = new Power { PowerTask = new CustomTask(AzsharanGardens) };
            });
            // [TSC_927t] Sunken Gardens — 1-mana Druid spell token:
            // Give +1/+1 to all minions in your hand, deck, and battlefield.
            Add(72337, "TSC_927t", card =>
            {
                Require(card, "TSC_927t", CardType.SPELL, 1, 0, 0, CardClass.DRUID, Rarity.INVALID);
                Require(!card.Collectible, "TSC_927t", "non-collectible spell");
                card.Power = new Power { PowerTask = new CustomTask(SunkenGardens) };
            });
            // [TSC_927e] Watered — +1/+1.
            Add(75465, "TSC_927e", card =>
            {
                RequireEnchant(card, "TSC_927e", CardClass.DRUID, "Watered");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [TSC_945] Azsharan Saber — 4-mana 4/3 Hunter Common Beast with Rush (printed):
            // Deathrattle: Put a 'Sunken Saber' on the bottom of your deck.
            Add(72896, "TSC_945", card =>
            {
                Require(card, "TSC_945", CardType.MINION, 4, 4, 3, CardClass.HUNTER, Rarity.COMMON);
                Require(card.IsRace(Race.BEAST) && card[GameTag.RUSH] == 1 && card.Deathrattle, "TSC_945", "Rush Beast Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, k) => PutOnBottom(g, c, s, "TSC_945t")) };
            });
            // [TSC_945t] Sunken Saber — 4-mana 4/3 Hunter Beast token with Rush (printed):
            // Deathrattle: Summon a Beast from your deck (RecruitTask with the printed Beast race condition).
            Add(78159, "TSC_945t", card =>
            {
                Require(card, "TSC_945t", CardType.MINION, 4, 4, 3, CardClass.HUNTER, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.BEAST) && card[GameTag.RUSH] == 1 && card.Deathrattle,
                    "TSC_945t", "non-collectible Rush Beast Deathrattle");
                card.Power = new Power { DeathrattleTask = new RecruitTask(1, SelfCondition.IsRace(Race.BEAST)) };
            });

            // ================================================================ Dredge

            // [TSC_637] Scalding Geyser — 1-mana Shaman Common spell: Deal $2 damage. Dredge.
            // The damage resolves first (spell damage applies), then the bottom-three Dredge choice suspends the
            // recipe and the chosen card is put on top of the deck.
            Add(72508, "TSC_637", card =>
            {
                Require(card, "TSC_637", CardType.SPELL, 1, 0, 0, CardClass.SHAMAN, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 2, "TSC_637", "Fire spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/72508/dredge/v1",
                        new DamageTask(2, EntityType.TARGET, spellDmg: true), DredgeRules.Choose(), DredgeRules.PutOnTop())
                };
            });

            // [TSC_642] Trench Surveyor — 1-mana 2/1 Mage Rare Mech:
            // Battlecry: Dredge. If it's a Mech, draw it.
            Add(72925, "TSC_642", card =>
            {
                Require(card, "TSC_642", CardType.MINION, 1, 2, 1, CardClass.MAGE, Rarity.RARE);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1, "TSC_642", "Mech Battlecry");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/72925/dredge/v1",
                        DredgeRules.Choose(), DredgeRules.PutOnTop(), new CustomTask(DredgeDrawIfMech))
                };
            });

            // [TID_703] Topple the Idol — 4-mana Demon Hunter Rare spell:
            // Dredge. Reveal it and deal damage equal to its Cost to all minions.
            // After the Dredge answer the chosen card sits on top of the deck; its current Cost is dealt to every
            // minion on both sides (not spell damage; zero-Cost choices deal nothing).
            Add(75070, "TID_703", card =>
            {
                Require(card, "TID_703", CardType.SPELL, 4, 0, 0, CardClass.DEMONHUNTER, Rarity.RARE);
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/75070/dredge/v1",
                        DredgeRules.Choose(), DredgeRules.PutOnTop(), new CustomTask(ToppleTheIdol))
                };
            });

            // ================================================================ Hero-attack triggers and conditions

            // [TSC_002] Pufferfist — 3-mana 3/4 Neutral Common Pirate:
            // After your hero attacks, deal 1 damage to all enemies. ENEMIES covers the enemy hero and enemy minions.
            Add(71690, "TSC_002", card =>
            {
                Require(card, "TSC_002", CardType.MINION, 3, 3, 4, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.TRIGGER_VISUAL] == 1, "TSC_002", "Pirate trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new DamageTask(1, EntityType.ENEMIES)
                    }
                };
            });

            // [TSC_085] Cutlass Courier — 3-mana 2/5 Rogue Common Pirate:
            // After your hero attacks, draw a Pirate.
            Add(77208, "TSC_085", card =>
            {
                Require(card, "TSC_085", CardType.MINION, 3, 2, 5, CardClass.ROGUE, Rarity.COMMON);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.TRIGGER_VISUAL] == 1, "TSC_085", "Pirate trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = ComplexTask.DrawFromDeck(1, SelfCondition.IsRace(Race.PIRATE))
                    }
                };
            });

            // [TID_704] Fossil Fanatic — 2-mana 2/2 Demon Hunter Common:
            // After your hero attacks, draw a Fel spell (spell school 7, e.g. Demonfire).
            Add(75072, "TID_704", card =>
            {
                Require(card, "TID_704", CardType.MINION, 2, 2, 2, CardClass.DEMONHUNTER, Rarity.COMMON);
                Require(card[GameTag.TRIGGER_VISUAL] == 1 && card.Races.Count == 0, "TID_704", "trigger body");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = ComplexTask.DrawFromDeck(1, new SelfCondition(p =>
                            p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 7))
                    }
                };
            });

            // [TSC_610] Glaiveshark — 4-mana 4/3 Demon Hunter Common Beast:
            // Battlecry: If your hero attacked this turn, deal 2 damage to all enemies.
            Add(71919, "TSC_610", card =>
            {
                Require(card, "TSC_610", CardType.MINION, 4, 4, 3, CardClass.DEMONHUNTER, Rarity.COMMON);
                Require(card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1, "TSC_610", "Beast Battlecry");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(SelfCondition.HasMyHeroAttackedThisTurn, new DamageTask(2, EntityType.ENEMIES))
                };
            });

            // [TSC_917] Blackscale Brute — 7-mana 5/6 Warrior Rare Naga with Taunt (printed):
            // Battlecry: If you have a weapon equipped, summon a 5/6 Naga with Rush (TSC_917t Firescale Berserker).
            Add(72120, "TSC_917", card =>
            {
                Require(card, "TSC_917", CardType.MINION, 7, 5, 6, CardClass.WARRIOR, Rarity.RARE);
                Require(card.IsRace(Race.NAGA) && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1,
                    "TSC_917", "Taunt Naga Battlecry");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(new SelfCondition(p => p.Controller.Hero.Weapon != null),
                        new SummonTask("TSC_917t"))
                };
            });
            // [TSC_917t] Firescale Berserker — 7-mana 5/6 Warrior Naga token with Rush (printed).
            Add(87697, "TSC_917t", card =>
            {
                Require(card, "TSC_917t", CardType.MINION, 7, 5, 6, CardClass.WARRIOR, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.NAGA) && card[GameTag.RUSH] == 1, "TSC_917t", "non-collectible Rush Naga");
                card.Power = new Power();
            });

            // ================================================================ Spells, counters and weapon spells

            // [TSC_923] Bioluminescence — 4-mana Shaman Epic spell: Give your minions Spell Damage +1.
            Add(72316, "TSC_923", card =>
            {
                Require(card, "TSC_923", CardType.SPELL, 4, 0, 0, CardClass.SHAMAN, Rarity.EPIC);
                card.Power = new Power { PowerTask = new AddEnchantmentTask("TSC_923e", EntityType.MINIONS) };
            });
            // [TSC_923e] Bioluminescent — Spell Damage +1 on the enchanted minion.
            Add(73825, "TSC_923e", card =>
            {
                RequireEnchant(card, "TSC_923e", CardClass.SHAMAN, "Bioluminescent");
                card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)) };
            });

            // [TID_000] Spirit of the Tides — 2-mana 2/2 Druid Rare Elemental:
            // If you have any unspent Mana at the end of your turn, gain +1/+2 (TID_000e).
            Add(75558, "TID_000", card =>
            {
                Require(card, "TID_000", CardType.MINION, 2, 2, 2, CardClass.DRUID, Rarity.RARE);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.TRIGGER_VISUAL] == 1, "TID_000", "Elemental trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask(SpiritOfTheTides)
                    }
                };
            });
            // [TID_000e] Endless Sea — +1/+2.
            Add(75559, "TID_000e", card =>
            {
                RequireEnchant(card, "TID_000e", CardClass.DRUID, "Endless Sea");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) };
            });

            // [TID_710] Snapdragon — 3-mana 3/3 Neutral Rare Beast:
            // Battlecry: Give all Battlecry minions in your deck +1/+1 (TID_710e).
            Add(75579, "TID_710", card =>
            {
                Require(card, "TID_710", CardType.MINION, 3, 3, 3, CardClass.NEUTRAL, Rarity.RARE);
                Require(card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1, "TID_710", "Beast Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(BuffBattlecryMinionsInDeck) };
            });
            // [TID_710e] +1/+1 on a Battlecry minion in the deck (the facts row keeps a placeholder name).
            Add(80542, "TID_710e", card =>
            {
                RequireEnchant(card, "TID_710e", CardClass.NEUTRAL, card.Name);
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [TSC_939] Forged in Flame — 2-mana Warrior Common spell:
            // Destroy your weapon, then draw cards equal to its Attack. The weapon's Attack is read before the
            // destruction; death processing completes (running any weapon Deathrattle) before the draws.
            Add(72587, "TSC_939", card =>
            {
                Require(card, "TSC_939", CardType.SPELL, 2, 0, 0, CardClass.WARRIOR, Rarity.COMMON);
                card.Power = new Power { PowerTask = new CustomTask(ForgedInFlame) };
            });

            // [TSC_828] Priestess Valishj — 1-mana 1/1 Priest Legendary Naga:
            // Battlecry: Refresh an empty Mana Crystal for each spell you've cast this turn.
            Add(71945, "TSC_828", card =>
            {
                Require(card, "TSC_828", CardType.MINION, 1, 1, 1, CardClass.PRIEST, Rarity.LEGENDARY);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TSC_828", "Naga Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(RefreshManaForSpellsThisTurn) };
            });

            // [TSC_213] Queensguard — 2-mana 2/3 Priest Common Naga:
            // Battlecry: Gain +1/+1 for each spell you've cast this turn. Applies the official TSC_213e once per
            // completed player cast this turn.
            Add(72485, "TSC_213", card =>
            {
                Require(card, "TSC_213", CardType.MINION, 2, 2, 3, CardClass.PRIEST, Rarity.COMMON);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TSC_213", "Naga Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(Queensguard) };
            });
            // [TSC_213e] Tides Call — Increased stats (+1/+1).
            Add(73776, "TSC_213e", card =>
            {
                RequireEnchant(card, "TSC_213e", CardClass.PRIEST, "Tides Call");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // ================================================================ Summons, transforms and weapon support

            // [TID_005] Command of Neptulon — 5-mana Shaman Rare Nature spell:
            // Summon two 5/4 Elementals with Rush. Overload: (1). The printed Overload tag is booked by the engine
            // when the spell is cast (Generic.OverloadBlock adds OverloadOwed).
            Add(75590, "TID_005", card =>
            {
                Require(card, "TID_005", CardType.SPELL, 5, 0, 0, CardClass.SHAMAN, Rarity.RARE);
                Require(card[GameTag.OVERLOAD] == 1 && card[GameTag.SPELL_SCHOOL] == 4, "TID_005", "Overload Nature spell");
                card.Power = new Power { PowerTask = new SummonTask("TID_005t", 2) };
            });
            // [TID_005t] Water Revenant — 4-mana 5/4 Shaman Elemental token with Rush (printed).
            Add(75591, "TID_005t", card =>
            {
                Require(card, "TID_005t", CardType.MINION, 4, 5, 4, CardClass.SHAMAN, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.ELEMENTAL) && card[GameTag.RUSH] == 1, "TID_005t", "non-collectible Rush Elemental");
                card.Power = new Power();
            });

            // [TID_075] Shellshot — 3-mana Hunter Rare Nature spell:
            // Deal $3 damage to a random enemy minion. Repeat this with 1 less damage.
            Add(76225, "TID_075", card =>
            {
                Require(card, "TID_075", CardType.SPELL, 3, 0, 0, CardClass.HUNTER, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 4, "TID_075", "Nature spell");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 3, spellDmg: true),
                        ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 2, spellDmg: true),
                        ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 1, spellDmg: true))
                };
            });

            // [TID_708] Polymorph: Jellyfish — 3-mana Mage Common spell:
            // Transform a minion into a 4/1 Jellyfish with Spell Damage +2 (token TID_708t).
            Add(75556, "TID_708", card =>
            {
                Require(card, "TID_708", CardType.SPELL, 3, 0, 0, CardClass.MAGE, Rarity.COMMON);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
                card.Power = new Power { PowerTask = new TransformTask("TID_708t", EntityType.TARGET) };
            });
            // [TID_708t] Jellyfish — 3-mana 4/1 Mage Beast token: Spell Damage +2.
            // The pinned facts row exports SPELLPOWER 1 while the printed text says +2 (other Spell Damage +2
            // minions export 192:2), so the script pins the printed text value through Card.SetPrintedSpellPower(2).
            Add(75557, "TID_708t", card =>
            {
                Require(card, "TID_708t", CardType.MINION, 3, 4, 1, CardClass.MAGE, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.BEAST), "TID_708t", "non-collectible Beast token");
                card.SetPrintedSpellPower(2);
                card.Power = new Power();
            });

            // [TSC_648] Coral Keeper — 5-mana 3/4 Shaman Rare Naga:
            // Battlecry: Summon a 3/3 Elemental for each spell school you've cast this game (token TSC_648t).
            Add(72973, "TSC_648", card =>
            {
                Require(card, "TSC_648", CardType.MINION, 5, 3, 4, CardClass.SHAMAN, Rarity.RARE);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TSC_648", "Naga Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(CoralKeeper) };
            });
            // [TSC_648t] Coral Elemental — 3-mana 3/3 Shaman Elemental token.
            Add(73579, "TSC_648t", card =>
            {
                Require(card, "TSC_648t", CardType.MINION, 3, 3, 3, CardClass.SHAMAN, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.ELEMENTAL), "TSC_648t", "non-collectible Elemental token");
                card.Power = new Power();
            });

            // [TSC_652] Green-Thumb Gardener — 6-mana 5/5 Druid Rare Naga:
            // Battlecry: Refresh empty Mana Crystals equal to the Cost of the highest Cost spell in your hand.
            Add(73465, "TSC_652", card =>
            {
                Require(card, "TSC_652", CardType.MINION, 6, 5, 5, CardClass.DRUID, Rarity.RARE);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TSC_652", "Naga Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(GreenThumbGardener) };
            });

            // [TSC_943] — 5-mana 5/5 Warrior Legendary:
            // Battlecry: Give all weapons in your hand, deck, and battlefield +1/+1 (TSC_943e).
            // The pinned facts row uses a placeholder for the printed name, so only DBF/id/text/stats are checked.
            Add(72594, "TSC_943", card =>
            {
                Require(card, "TSC_943", CardType.MINION, 5, 5, 5, CardClass.WARRIOR, Rarity.LEGENDARY);
                Require(card[GameTag.ELITE] == 1 && card[GameTag.BATTLECRY] == 1 && card.Races.Count == 0, "TSC_943", "Legendary Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(BuffAllWeapons) };
            });
            // [TSC_943e] Rigid Carapace — +1/+1 on a weapon: +1 Attack and +1 Durability.
            Add(72595, "TSC_943e", card =>
            {
                if (card.Id != "TSC_943e" || card.Type != CardType.ENCHANTMENT || card.Class != CardClass.WARRIOR ||
                    card.Name.Trim() != "Rigid Carapace" || card.Rarity != Rarity.INVALID || (int)card.Set != 1658 || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed enchantment: TSC_943e");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1)) };
            });

            // [TSC_072] Conch's Call — 3-mana Hunter Common spell: Draw a Naga and a spell.
            Add(74884, "TSC_072", card =>
            {
                Require(card, "TSC_072", CardType.SPELL, 3, 0, 0, CardClass.HUNTER, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        ComplexTask.DrawFromDeck(1, SelfCondition.IsRace(Race.NAGA)),
                        ComplexTask.DrawFromDeck(1, new SelfCondition(p => p.Card.Type == CardType.SPELL)))
                };
            });

            // [TSC_608] Abyssal Depths — 3-mana Demon Hunter Common Shadow spell: Draw your two lowest Cost minions.
            Add(71922, "TSC_608", card =>
            {
                Require(card, "TSC_608", CardType.SPELL, 3, 0, 0, CardClass.DEMONHUNTER, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 6, "TSC_608", "Shadow spell");
                card.Power = new Power { PowerTask = new CustomTask(AbyssalDepths) };
            });

            // [TSC_963] Filletfighter — 1-mana 3/1 Rogue Common Pirate: Battlecry: Deal 1 damage.
            Add(74890, "TSC_963", card =>
            {
                Require(card, "TSC_963", CardType.MINION, 1, 3, 1, CardClass.ROGUE, Rarity.COMMON);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.BATTLECRY] == 1, "TSC_963", "Pirate Battlecry");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new DamageTask(1, EntityType.TARGET) };
            });

            // [TSC_925] Rock Bottom — 1-mana Warlock Rare spell:
            // Summon a 1/1 Murloc (TSC_925t Coldlight Lurker), then Dredge. If it's also a Murloc, summon one more.
            Add(72320, "TSC_925", card =>
            {
                Require(card, "TSC_925", CardType.SPELL, 1, 0, 0, CardClass.WARLOCK, Rarity.RARE);
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/72320/dredge/v1",
                        new SummonTask("TSC_925t"), DredgeRules.Choose(), DredgeRules.PutOnTop(), new CustomTask(RockBottomSecondMurloc))
                };
            });
            // [TSC_925t] Coldlight Lurker — 1-mana 1/1 Warlock Murloc token.
            Add(73733, "TSC_925t", card =>
            {
                Require(card, "TSC_925t", CardType.MINION, 1, 1, 1, CardClass.WARLOCK, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.MURLOC), "TSC_925t", "non-collectible Murloc token");
                card.Power = new Power();
            });

            // ================================================================ Triggered damage, hand buffs and cost rules

            // [TSC_938] Treasure Guard — 3-mana 1/5 Neutral Common Naga with Taunt (printed): Deathrattle: Draw a card.
            Add(72583, "TSC_938", card =>
            {
                Require(card, "TSC_938", CardType.MINION, 3, 1, 5, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.NAGA) && card[GameTag.TAUNT] == 1 && card.Deathrattle, "TSC_938", "Taunt Naga Deathrattle");
                card.Power = new Power { DeathrattleTask = new DrawTask(1) };
            });

            // [TSC_060] Shimmering Sunfish — 3-mana 2/5 Paladin Rare Beast:
            // Battlecry: If you're holding a Holy spell, gain Taunt and Divine Shield.
            Add(73431, "TSC_060", card =>
            {
                Require(card, "TSC_060", CardType.MINION, 3, 2, 5, CardClass.PALADIN, Rarity.RARE);
                Require(card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1 && card[GameTag.TAUNT] == 0 && card[GameTag.DIVINE_SHIELD] == 0,
                    "TSC_060", "Beast Battlecry");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => p.Controller.HandZone.Any(h => h.Card.Type == CardType.SPELL && h.Card[GameTag.SPELL_SCHOOL] == 5)),
                        ComplexTask.Create(
                            new SetGameTagTask(GameTag.TAUNT, 1, EntityType.SOURCE),
                            new SetGameTagTask(GameTag.DIVINE_SHIELD, 1, EntityType.SOURCE)))
                };
            });

            // [TSC_946] Urchin Spines — 1-mana Hunter Epic spell: Your spells this turn are Poisonous.
            // Applies the official one-turn TSC_946e controller actor; WildModules' PoisonousSpells hook reads it in
            // the shared spell-damage path, so every damage spell this turn destroys the minions it damages.
            Add(72897, "TSC_946", card =>
            {
                Require(card, "TSC_946", CardType.SPELL, 1, 0, 0, CardClass.HUNTER, Rarity.EPIC);
                card.Power = new Power { PowerTask = new AddEnchantmentTask("TSC_946e", EntityType.CONTROLLER) };
            });
            // [TSC_946e] Poisonous Urchin — Your spells are Poisonous. Printed TAG_ONE_TURN_EFFECT expires the actor
            // at the end of the turn; the empty enchant only carries the controller attachment.
            Add(74878, "TSC_946e", card =>
            {
                if (card.Id != "TSC_946e" || card.Type != CardType.ENCHANTMENT || card.Class != CardClass.HUNTER ||
                    card.Name != "Poisonous Urchin" || card.Rarity != Rarity.INVALID || (int)card.Set != 1658 || card.Collectible ||
                    card[GameTag.TAG_ONE_TURN_EFFECT] != 1)
                    throw new InvalidOperationException("Unexpected printed enchantment: TSC_946e");
                card.Power = new Power { Enchant = new Enchant() };
            });

            // [TSC_827] Vicious Slitherspear — 1-mana 1/3 Neutral Rare Naga:
            // After you cast a spell, gain +1 Attack until your next turn.
            Add(71944, "TSC_827", card =>
            {
                Require(card, "TSC_827", CardType.MINION, 1, 1, 3, CardClass.NEUTRAL, Rarity.RARE);
                Require(card.IsRace(Race.NAGA) && card[GameTag.TRIGGER_VISUAL] == 1, "TSC_827", "Naga trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new AddEnchantmentTask("TSC_827e", EntityType.SOURCE)
                    }
                };
            });
            // [TSC_827e] Vicious — +1 Attack until your next turn: removed by its TURN_START trigger at the start of
            // the caster's next turn (the shared EX1_196e "until your next turn" shape).
            Add(75175, "TSC_827e", card =>
            {
                RequireEnchant(card, "TSC_827e", CardClass.NEUTRAL, "Vicious");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(1)),
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        SingleTask = RemoveEnchantmentTask.Task,
                        RemoveAfterTriggered = true
                    }
                };
            });

            // [TSC_073] Raj Naz'jan — 2-mana 2/3 Hunter Legendary Naga:
            // After you cast a spell, deal damage equal to its Cost to the enemy Hero.
            Add(74886, "TSC_073", card =>
            {
                Require(card, "TSC_073", CardType.MINION, 2, 2, 3, CardClass.HUNTER, Rarity.LEGENDARY);
                Require(card.IsRace(Race.NAGA) && card[GameTag.TRIGGER_VISUAL] == 1, "TSC_073", "Naga trigger");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(RajNazjan)
                    }
                };
            });

            // [TSC_829] Naga Giant — 20-mana 8/8 Neutral Epic Naga:
            // Costs (1) less for each Mana you've spent on spells this game.
            Add(71949, "TSC_829", card =>
            {
                Require(card, "TSC_829", CardType.MINION, 20, 8, 8, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card.IsRace(Race.NAGA), "TSC_829", "Naga");
                card.ConsumesHistory = true;
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => ManaSpentOnSpells(p, holyOnly: false)) };
            });

            // [TSC_061] The Garden's Grace — 10-mana Paladin Epic Holy spell:
            // Give a minion +4/+4 and Divine Shield. Costs (1) less for each Mana you've spent on Holy spells this game.
            Add(73434, "TSC_061", card =>
            {
                Require(card, "TSC_061", CardType.SPELL, 10, 0, 0, CardClass.PALADIN, Rarity.EPIC);
                Require(card[GameTag.SPELL_SCHOOL] == 5, "TSC_061", "Holy spell");
                card.ConsumesHistory = true;
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => ManaSpentOnSpells(p, holyOnly: true)),
                    PowerTask = new AddEnchantmentTask("TSC_061e", EntityType.TARGET)
                };
            });
            // [TSC_061e] Graced — +4/+4 and Divine Shield.
            Add(77864, "TSC_061e", card =>
            {
                RequireEnchant(card, "TSC_061e", CardClass.PALADIN, "Graced");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(4), Effects.Health_N(4), new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1))
                };
            });

            // [TSC_932] Blood in the Water — 6-mana Rogue Common spell:
            // Deal $3 damage to an enemy. Summon a 5/5 Shark with Rush (token TSC_932t Tiger Shark).
            Add(72473, "TSC_932", card =>
            {
                Require(card, "TSC_932", CardType.SPELL, 6, 0, 0, CardClass.ROGUE, Rarity.COMMON);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 } });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(new DamageTask(3, EntityType.TARGET, spellDmg: true), new SummonTask("TSC_932t"))
                };
            });
            // [TSC_932t] Tiger Shark — 5-mana 5/5 Rogue Beast token with Rush (printed).
            Add(72532, "TSC_932t", card =>
            {
                Require(card, "TSC_932t", CardType.MINION, 5, 5, 5, CardClass.ROGUE, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.BEAST) && card[GameTag.RUSH] == 1, "TSC_932t", "non-collectible Rush Beast");
                card.Power = new Power();
            });

            // [TSC_957] Chum Bucket — 2-mana Warlock Epic spell:
            // Give all Murlocs in your hand +1/+1. Repeat for each Murloc you control.
            Add(73443, "TSC_957", card =>
            {
                Require(card, "TSC_957", CardType.SPELL, 2, 0, 0, CardClass.WARLOCK, Rarity.EPIC);
                card.Power = new Power { PowerTask = new CustomTask(ChumBucket) };
            });
            // [TSC_957e] Empty Bucket — +1/+1.
            Add(73444, "TSC_957e", card =>
            {
                RequireEnchant(card, "TSC_957e", CardClass.WARLOCK, "Empty Bucket");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [TID_707] Submerged Spacerock — 2-mana 2/2 Mage Rare Elemental:
            // Deathrattle: Add two random Arcane Mage spells to your hand. They are Temporary.
            Add(75555, "TID_707", card =>
            {
                Require(card, "TID_707", CardType.MINION, 2, 2, 2, CardClass.MAGE, Rarity.RARE);
                Require(card.IsRace(Race.ELEMENTAL) && card.Deathrattle, "TID_707", "Elemental Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(SubmergedSpacerock) };
            });

            // [TID_931] Jackpot! — 2-mana Rogue Common spell:
            // Add two random spells from other classes that cost (5) or more to your hand.
            Add(80121, "TID_931", card =>
            {
                Require(card, "TID_931", CardType.SPELL, 2, 0, 0, CardClass.ROGUE, Rarity.COMMON);
                card.Power = new Power { PowerTask = new CustomTask(Jackpot) };
            });

            // [TSC_645] Stormcoil Mothership — 6-mana 5/4 Neutral Rare Mech with Rush (printed):
            // Deathrattle: Summon two random Mechs that cost (3) or less.
            Add(72931, "TSC_645", card =>
            {
                Require(card, "TSC_645", CardType.MINION, 6, 5, 4, CardClass.NEUTRAL, Rarity.RARE);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.RUSH] == 1 && card.Deathrattle, "TSC_645", "Rush Mech Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(StormcoilMothership) };
            });

            // [TID_715] Clash of the Colossals — 3-mana Warrior Rare spell:
            // Add a random Colossal minion to both players' hands. Yours costs (2) less.
            Add(75633, "TID_715", card =>
            {
                Require(card, "TID_715", CardType.SPELL, 3, 0, 0, CardClass.WARRIOR, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(ClashOfTheColossals) };
            });
            // [TID_715e] Colossal Advantage — Costs (2) less.
            Add(75634, "TID_715e", card =>
            {
                RequireEnchant(card, "TID_715e", CardClass.WARRIOR, "Colossal Advantage");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) };
            });

            // [TID_920] Drown — 4-mana Priest Rare Shadow spell: Put an enemy minion on the bottom of your deck.
            Add(80120, "TID_920", card =>
            {
                Require(card, "TID_920", CardType.SPELL, 4, 0, 0, CardClass.PRIEST, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 6, "TID_920", "Shadow spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Drown) };
            });

            // [TSC_933] Bootstrap Sunkeneer — 5-mana 4/4 Rogue Epic Pirate:
            // Combo: Put an enemy minion on the bottom of your opponent's deck.
            Add(72480, "TSC_933", card =>
            {
                Require(card, "TSC_933", CardType.MINION, 5, 4, 4, CardClass.ROGUE, Rarity.EPIC);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.COMBO] == 1, "TSC_933", "Pirate Combo");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { ComboTask = new CustomTask(BootstrapSunkeneer) };
            });

            // [TSC_217] Wayward Sage — 2-mana 2/2 Demon Hunter Epic Naga with Outcast (printed):
            // Outcast: Reduce the Cost of the left and right-most cards in your hand by (1).
            Add(73721, "TSC_217", card =>
            {
                Require(card, "TSC_217", CardType.MINION, 2, 2, 2, CardClass.DEMONHUNTER, Rarity.EPIC);
                Require(card.IsRace(Race.NAGA) && card[GameTag.OUTCAST] == 1, "TSC_217", "Outcast Naga");
                card.Power = new Power { PowerTask = new CustomTask(WaywardSage) };
            });
            // [TSC_217e] Found the Wrong Way — Costs (1) less.
            Add(73722, "TSC_217e", card =>
            {
                RequireEnchant(card, "TSC_217e", CardClass.DEMONHUNTER, "Found the Wrong Way");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
            });

            // [TSC_054] Mecha-Shark — 3-mana 4/3 Mage Common Mech:
            // After you summon a Mech, deal 3 damage randomly split among all enemies.
            Add(72649, "TSC_054", card =>
            {
                Require(card, "TSC_054", CardType.MINION, 3, 4, 3, CardClass.MAGE, Rarity.COMMON);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.TRIGGER_VISUAL] == 1, "TSC_054", "Mech trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                        Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.MECHANICAL)),
                        SingleTask = new EnqueueTask(3, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1))
                    }
                };
            });

            // [TSC_055] Seafloor Gateway — 3-mana Mage Rare spell:
            // Draw a Mech. Reduce the Cost of Mechs in your hand by (1).
            Add(72650, "TSC_055", card =>
            {
                Require(card, "TSC_055", CardType.SPELL, 3, 0, 0, CardClass.MAGE, Rarity.RARE);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        ComplexTask.DrawFromDeck(1, SelfCondition.IsRace(Race.MECHANICAL)),
                        new CustomTask(SeafloorGateway))
                };
            });
            // [TSC_055e] Mechanical Marvel — Costs (1) less.
            Add(78120, "TSC_055e", card =>
            {
                RequireEnchant(card, "TSC_055e", CardClass.MAGE, "Mechanical Marvel");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
            });

            // ================================================================ Dredge payoffs and next-card cost rules

            // [TSC_942] Obsidiansmith — 2-mana 3/2 Warrior Rare Pirate:
            // Battlecry: Dredge. If it's a minion or a weapon, give it +1/+1.
            Add(72592, "TSC_942", card =>
            {
                Require(card, "TSC_942", CardType.MINION, 2, 3, 2, CardClass.WARRIOR, Rarity.RARE);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.BATTLECRY] == 1, "TSC_942", "Pirate Battlecry");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/72592/dredge/v1",
                        DredgeRules.Choose(), DredgeRules.PutOnTop(), new CustomTask(Obsidiansmith))
                };
            });
            // [TSC_942e] Flameforged — +1/+1 on a minion.
            Add(72593, "TSC_942e", card =>
            {
                RequireEnchant(card, "TSC_942e", CardClass.WARRIOR, "Flameforged");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [TSC_083] Seafloor Savior — 2-mana 2/2 Paladin Common Mech:
            // Battlecry: Dredge. If it's a minion, give it this minion's Attack and Health.
            Add(77018, "TSC_083", card =>
            {
                Require(card, "TSC_083", CardType.MINION, 2, 2, 2, CardClass.PALADIN, Rarity.COMMON);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1, "TSC_083", "Mech Battlecry");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/77018/dredge/v1",
                        DredgeRules.Choose(), DredgeRules.PutOnTop(), new CustomTask(SeafloorSavior))
                };
            });
            // [TSC_083e] Lamplight — Increased stats: sets Attack and Health to the script-tag values.
            Add(80795, "TSC_083e", card =>
            {
                RequireEnchant(card, "TSC_083e", CardClass.NEUTRAL, "Lamplight");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.SetAttack(0), Effects.SetMaxHealth(0)) { UseScriptTag = true }
                };
            });

            // [TSC_086] Swordfish — 3-mana 2/3 Rogue Rare weapon:
            // Battlecry: Dredge. If it's a Pirate, give this weapon and the Pirate +2 Attack.
            Add(77210, "TSC_086", card =>
            {
                Require(card, "TSC_086", CardType.WEAPON, 3, 2, 3, CardClass.ROGUE, Rarity.RARE);
                Require(card[GameTag.BATTLECRY] == 1, "TSC_086", "weapon Battlecry");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/77210/dredge/v1",
                        DredgeRules.Choose(), DredgeRules.PutOnTop(), new CustomTask(Swordfish))
                };
            });
            // [TSC_086e] Sharp Point — +2 Attack.
            Add(77212, "TSC_086e", card =>
            {
                RequireEnchant(card, "TSC_086e", CardClass.ROGUE, "Sharp Point");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) };
            });

            // [TID_099] K9-0tron — 2-mana 2/3 Hunter Common Mech:
            // Battlecry: Dredge. If it's a 1-Cost minion, summon it.
            Add(76223, "TID_099", card =>
            {
                Require(card, "TID_099", CardType.MINION, 2, 2, 3, CardClass.HUNTER, Rarity.COMMON);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1, "TID_099", "Mech Battlecry");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/76223/dredge/v1",
                        DredgeRules.Choose(), DredgeRules.PutOnTop(), new CustomTask(K9Otron))
                };
            });

            // [TID_003] Tidelost Burrower — 4-mana 4/4 Shaman Common Murloc:
            // Battlecry: Dredge. If it's a Murloc, summon a 2/2 copy of it (token actor TID_003e2 "Revealed").
            Add(75586, "TID_003", card =>
            {
                Require(card, "TID_003", CardType.MINION, 4, 4, 4, CardClass.SHAMAN, Rarity.COMMON);
                Require(card.IsRace(Race.MURLOC) && card[GameTag.BATTLECRY] == 1, "TID_003", "Murloc Battlecry");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/75586/dredge/v1",
                        DredgeRules.Choose(), DredgeRules.PutOnTop(), new CustomTask(TidelostBurrower))
                };
            });
            // [TID_003e2] Revealed — 2/2.
            Add(76467, "TID_003e2", card =>
            {
                if (card.Id != "TID_003e2" || card.Type != CardType.ENCHANTMENT || card.Class != CardClass.SHAMAN ||
                    card.Name != "Revealed" || card.Rarity != Rarity.INVALID || (int)card.Set != 1658 || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed enchantment: TID_003e2");
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(2), Effects.SetMaxHealth(2)) };
            });

            // [TSC_823] Murkwater Scribe — 2-mana 3/2 Neutral Common Naga:
            // Battlecry: The next spell you play costs (1) less. One-use controller cost rule anchored to TSC_823e
            // (the same shape as Nature Studies SCH_333 / its SCH_333e actor).
            Add(71917, "TSC_823", card =>
            {
                Require(card, "TSC_823", CardType.MINION, 2, 3, 2, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TSC_823", "Naga Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(MurkwaterScribe) };
            });
            // [TSC_823e] Murky — Your next spell costs (1) less. Actor only; the rule is consumed at payment.
            Add(71918, "TSC_823e", card =>
            {
                RequireEnchant(card, "TSC_823e", CardClass.NEUTRAL, "Murky");
                card.Power = new Power();
            });

            // [TSC_936] Swiftscale Trickster — 6-mana 4/4 Rogue Rare Naga:
            // Battlecry: Your next spell this turn costs (0). A next-card rule with setCost 0 and expiryTurn = current
            // turn, anchored to the official one-turn TSC_936e actor.
            Add(72533, "TSC_936", card =>
            {
                Require(card, "TSC_936", CardType.MINION, 6, 4, 4, CardClass.ROGUE, Rarity.RARE);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TSC_936", "Naga Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(SwiftscaleTrickster) };
            });
            // [TSC_936e] Fooled the Audience — Your next spell this turn costs (0). Actor only.
            Add(72535, "TSC_936e", card =>
            {
                if (card.Id != "TSC_936e" || card.Type != CardType.ENCHANTMENT || card.Class != CardClass.ROGUE ||
                    card.Name != "Fooled the Audience" || card.Rarity != Rarity.INVALID || (int)card.Set != 1658 || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed enchantment: TSC_936e");
                card.Power = new Power();
            });

            // ================================================================ "While holding this" Naga / spell family
            // Every card below asks whether a qualifying spell was cast (or Naga played) after this exact card last
            // entered its controller's hand. The condition is evaluated from the shared HistoryFacts ledger at
            // resolution (or quote) time: the latest HandEnteredFact of this entity is the boundary, a cast must
            // have STARTED after it (so the spell that drew this card does not count), and a Naga play is a committed
            // CardPlayedFact with the Naga race. No new engine hook is needed.

            // [TSC_017] Baba Naga — 4-mana 4/4 Neutral Common Naga:
            // Battlecry: If you've cast a spell while holding this, deal 3 damage.
            Add(71701, "TSC_017", card =>
            {
                Require(card, "TSC_017", CardType.MINION, 4, 4, 4, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TSC_017", "Naga Battlecry");
                card.ConsumesHistory = true;
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                    if (HeldCastCount(g, c, s, 0) > 0) new DamageTask(3, EntityType.TARGET).Process(g, c, s, t, k);
                }) };
            });

            // [TSC_826] Crushclaw Enforcer — 3-mana 3/4 Neutral Rare Naga:
            // Battlecry: If you've cast a spell while holding this, draw a Naga.
            Add(71940, "TSC_826", card =>
            {
                Require(card, "TSC_826", CardType.MINION, 3, 3, 4, CardClass.NEUTRAL, Rarity.RARE);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TSC_826", "Naga Battlecry");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                    if (HeldCastCount(g, c, s, 0) > 0)
                        ComplexTask.DrawFromDeck(1, SelfCondition.IsRace(Race.NAGA)).Process(g, c, s, t, k);
                }) };
            });

            // [TSC_212] Handmaiden — 3-mana 3/2 Priest Rare Naga:
            // Battlecry: If you've cast three spells while holding this, draw 3 cards.
            Add(72484, "TSC_212", card =>
            {
                Require(card, "TSC_212", CardType.MINION, 3, 3, 2, CardClass.PRIEST, Rarity.RARE);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TSC_212", "Naga Battlecry");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                    if (HeldCastCount(g, c, s, 0) >= 3) new DrawTask(3).Process(g, c, s, t, k);
                }) };
            });

            // [TSC_609] Coilskar Commander — 6-mana 3/7 Demon Hunter Epic Naga with Taunt (printed):
            // Battlecry: If you've cast three spells while holding this, summon two copies of this.
            Add(71921, "TSC_609", card =>
            {
                Require(card, "TSC_609", CardType.MINION, 6, 3, 7, CardClass.DEMONHUNTER, Rarity.EPIC);
                Require(card.IsRace(Race.NAGA) && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1, "TSC_609", "Taunt Naga Battlecry");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                    if (HeldCastCount(g, c, s, 0) < 3) return;
                    for (int i = 0; i < 2; i++)
                        new SummonCopyTask(EntityType.SOURCE, side: SummonSide.RIGHT).Process(g, c, s, t, k);
                }) };
            });

            // [TSC_064] Slithering Deathscale — 7-mana 5/9 Neutral Epic Naga:
            // Battlecry: If you've cast three spells while holding this, deal 3 damage to all enemies.
            Add(73792, "TSC_064", card =>
            {
                Require(card, "TSC_064", CardType.MINION, 7, 5, 9, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TSC_064", "Naga Battlecry");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                    if (HeldCastCount(g, c, s, 0) >= 3) new DamageTask(3, EntityType.ENEMIES).Process(g, c, s, t, k);
                }) };
            });

            // [TID_074] Ancient Krakenbane — 3-mana 3/3 Hunter Rare Naga:
            // Battlecry: If you've cast three spells while holding this, deal 5 damage.
            Add(76224, "TID_074", card =>
            {
                Require(card, "TID_074", CardType.MINION, 3, 3, 3, CardClass.HUNTER, Rarity.RARE);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TID_074", "Naga Battlecry");
                card.ConsumesHistory = true;
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                    if (HeldCastCount(g, c, s, 0) >= 3) new DamageTask(5, EntityType.TARGET).Process(g, c, s, t, k);
                }) };
            });

            // [TSC_087] Commander Sivara — 4-mana 3/5 Mage Legendary Naga:
            // Battlecry: If you've cast three spells while holding this, add those spells back to your hand.
            Add(77609, "TSC_087", card =>
            {
                Require(card, "TSC_087", CardType.MINION, 4, 3, 5, CardClass.MAGE, Rarity.LEGENDARY);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1 && card[GameTag.ELITE] == 1, "TSC_087", "Legendary Naga Battlecry");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(CommanderSivara) };
            });

            // [TSC_071] Twinbow Terrorcoil — 4-mana 4/4 Hunter Rare Naga:
            // Battlecry: If you've cast a spell while holding this, your next spell casts twice.
            // RepeatRules.Grant attaches the official TSC_071e actor to the controller; the shared repeat pipeline
            // recasts the next spell played and consumes the charge.
            Add(74881, "TSC_071", card =>
            {
                Require(card, "TSC_071", CardType.MINION, 4, 4, 4, CardClass.HUNTER, Rarity.RARE);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TSC_071", "Naga Battlecry");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                    if (HeldCastCount(g, c, s, 0) > 0) RepeatRules.Grant(c, (IPlayable)s, "TSC_071e", 1);
                }) };
            });
            // [TSC_071e] Twinned — Your next spell casts twice. Controller actor only (RepeatRules.EDR_464e2 shape).
            Add(74883, "TSC_071e", card =>
            {
                RequireEnchant(card, "TSC_071e", CardClass.HUNTER, "Twinned");
                card.Power = new Power();
            });

            // [TID_002] Herald of Nature — 3-mana 3/3 Druid Common Naga:
            // Battlecry: If you've cast a Nature spell while holding this, give your other minions +1/+1.
            Add(75560, "TID_002", card =>
            {
                Require(card, "TID_002", CardType.MINION, 3, 3, 3, CardClass.DRUID, Rarity.COMMON);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TID_002", "Naga Battlecry");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                    if (HeldCastCount(g, c, s, 4) > 0) new AddEnchantmentTask("TID_002e", EntityType.MINIONS_NOSOURCE).Process(g, c, s, t, k);
                }) };
            });
            // [TID_002e] Nature's Bounty — +1/+1.
            Add(75561, "TID_002e", card =>
            {
                RequireEnchant(card, "TID_002e", CardClass.DRUID, "Nature's Bounty");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [TID_085] Herald of Light — 3-mana 3/4 Priest Common Naga:
            // Battlecry: If you've cast a Holy spell while holding this, restore 6 Health to all friendly characters.
            Add(76583, "TID_085", card =>
            {
                Require(card, "TID_085", CardType.MINION, 3, 3, 4, CardClass.PRIEST, Rarity.COMMON);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TID_085", "Naga Battlecry");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                    if (HeldCastCount(g, c, s, 5) > 0) new HealTask(6, EntityType.FRIENDS).Process(g, c, s, t, k);
                }) };
            });

            // [TID_706] Herald of Chaos — 3-mana 3/4 Demon Hunter Common Naga with Lifesteal (printed):
            // Battlecry: If you've cast a Fel spell while holding this, gain Rush.
            Add(75552, "TID_706", card =>
            {
                Require(card, "TID_706", CardType.MINION, 3, 3, 4, CardClass.DEMONHUNTER, Rarity.COMMON);
                Require(card.IsRace(Race.NAGA) && card[GameTag.LIFESTEAL] == 1 && card[GameTag.BATTLECRY] == 1, "TID_706", "Lifesteal Naga Battlecry");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                    if (HeldCastCount(g, c, s, 7) > 0) new AddEnchantmentTask("TID_706e", EntityType.SOURCE).Process(g, c, s, t, k);
                }) };
            });
            // [TID_706e] Felfused — Has Rush.
            Add(78498, "TID_706e", card =>
            {
                RequireEnchant(card, "TID_706e", CardClass.DEMONHUNTER, "Felfused");
                card.Power = new Power { Enchant = new Enchant(Effects.Rush) };
            });

            // [TID_717] Herald of Shadows — 3-mana 4/2 Warlock Common Naga:
            // Battlecry: If you've cast a Shadow spell while holding this, steal 2 Health from a minion.
            Add(73445, "TID_717", card =>
            {
                Require(card, "TID_717", CardType.MINION, 3, 4, 2, CardClass.WARLOCK, Rarity.COMMON);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TID_717", "Naga Battlecry");
                card.ConsumesHistory = true;
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(HeraldOfShadows) };
            });
            // [TID_717e] Siphoned — Reduced Health: script-tag Health loss (HealthLossRules steal actor).
            Add(74676, "TID_717e", card =>
            {
                RequireEnchant(card, "TID_717e", CardClass.WARLOCK, "Siphoned");
                card.Power = new Power { Enchant = new Enchant(Health.Effect(EffectOperator.SUB, 0)) { UseScriptTag = true } };
            });
            // [TID_717e2] Shadow Siphon — Increased Health: script-tag Health gain.
            Add(79577, "TID_717e2", card =>
            {
                RequireEnchant(card, "TID_717e2", CardClass.WARLOCK, "Shadow Siphon");
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(0)) { UseScriptTag = true } };
            });

            // [TSC_651] Seaweed Strike — 3-mana Druid Epic Nature spell:
            // Deal $4 damage to a minion. If you played a Naga while holding this, also give your hero +4 Attack this turn.
            Add(73464, "TSC_651", card =>
            {
                Require(card, "TSC_651", CardType.SPELL, 3, 0, 0, CardClass.DRUID, Rarity.EPIC);
                Require(card[GameTag.SPELL_SCHOOL] == 4, "TSC_651", "Nature spell");
                card.ConsumesHistory = true;
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(SeaweedStrike) };
            });
            // [TSC_651e] Explosive — +4 Attack this turn (printed one-turn actor for the hero).
            Add(79736, "TSC_651e", card =>
            {
                RequireEnchant(card, "TSC_651e", CardClass.DRUID, "Explosive");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(4)) { IsOneTurnEffect = true } };
            });

            // [TSC_215] Serpent Wig — 1-mana Priest Epic spell:
            // Give a minion +1/+2. If you played a Naga while holding this, add a Serpent Wig to your hand.
            Add(72487, "TSC_215", card =>
            {
                Require(card, "TSC_215", CardType.SPELL, 1, 0, 0, CardClass.PRIEST, Rarity.EPIC);
                card.ConsumesHistory = true;
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(SerpentWig) };
            });
            // [TSC_215e] Snakes for Hair — +1/+2.
            Add(73907, "TSC_215e", card =>
            {
                RequireEnchant(card, "TSC_215e", CardClass.PRIEST, "Snakes for Hair");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) };
            });

            // [TSC_948] Gifts of Azshara — 2-mana Mage Rare Arcane spell:
            // Draw a card. If you played a Naga while holding this, do it again.
            Add(72929, "TSC_948", card =>
            {
                Require(card, "TSC_948", CardType.SPELL, 2, 0, 0, CardClass.MAGE, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 1, "TSC_948", "Arcane spell");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                    new DrawTask(1).Process(g, c, s, t, k);
                    if (HeldNagaPlays(g, c, s) > 0) new DrawTask(1).Process(g, c, s, t, k);
                }) };
            });

            // [TSC_058] Predation — 2-mana Demon Hunter Rare Fel spell:
            // Deal $2 damage. Costs (0) if you played a Naga while holding this.
            // AdaptiveCostEffect subtracts 2 from the printed cost while a Naga played after its hand entry is on record.
            Add(72984, "TSC_058", card =>
            {
                Require(card, "TSC_058", CardType.SPELL, 2, 0, 0, CardClass.DEMONHUNTER, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 7, "TSC_058", "Fel spell");
                card.ConsumesHistory = true;
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => HeldNagaPlays(p.Game, p.Controller, p) > 0 ? 2 : 0),
                    PowerTask = new DamageTask(2, EntityType.TARGET, spellDmg: true)
                };
            });

            // [TSC_947] Naga's Pride — 3-mana Hunter Rare spell:
            // Summon two 2/2 Lionfish. If you played a Naga while holding this, give them +1/+1.
            Add(72928, "TSC_947", card =>
            {
                Require(card, "TSC_947", CardType.SPELL, 3, 0, 0, CardClass.HUNTER, Rarity.RARE);
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(NagasPride) };
            });
            // [TSC_947t] Lionfish — 2-mana 2/2 Hunter Beast token.
            Add(86800, "TSC_947t", card =>
            {
                Require(card, "TSC_947t", CardType.MINION, 2, 2, 2, CardClass.HUNTER, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.BEAST), "TSC_947t", "non-collectible Beast token");
                card.Power = new Power();
            });
            // [TSC_947e] Well-fed Fish — +1/+1.
            Add(74880, "TSC_947e", card =>
            {
                RequireEnchant(card, "TSC_947e", CardClass.HUNTER, "Well-fed Fish");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // ================================================================ Casts-When-Drawn, Echo, cost, curse-adjacent and delayed effects

            // [TSC_776] Azsharan Sweeper — 3-mana 3/4 Mage Common Mech: Battlecry: Put a 'Sunken Sweeper' on the bottom of your deck.
            Add(77016, "TSC_776", card =>
            {
                Require(card, "TSC_776", CardType.MINION, 3, 3, 4, CardClass.MAGE, Rarity.COMMON);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1, "TSC_776", "Mech Battlecry");
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => PutOnBottom(g, c, s, "TSC_776t")) };
            });
            // [TSC_776t] Sunken Sweeper — 3-mana 3/4 Mage Mech token:
            // Battlecry: Add 3 random Mechs to your hand. They cost (1) less.
            Add(77017, "TSC_776t", card =>
            {
                Require(card, "TSC_776t", CardType.MINION, 3, 3, 4, CardClass.MAGE, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1, "TSC_776t", "non-collectible Mech Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(SunkenSweeper) };
            });

            // [TSC_912] Azsharan Vessel — 5-mana Rogue Epic spell:
            // Summon two 3/3 Pirates with Stealth. Put a 'Sunken Vessel' on the bottom of your deck.
            // The summoned Azsharan Pirates use TSC_912t3; the Sunken Vessel's Casts When Drawn effect summons the
            // Sunken Pirates (TSC_912t2).
            Add(72111, "TSC_912", card =>
            {
                Require(card, "TSC_912", CardType.SPELL, 5, 0, 0, CardClass.ROGUE, Rarity.EPIC);
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new SummonTask("TSC_912t3", 2),
                        new CustomTask((g, c, s, t, k) => PutOnBottom(g, c, s, "TSC_912t")))
                };
            });
            // [TSC_912t] Sunken Vessel — 5-mana Rogue spell token with printed CASTSWHENDRAWN:
            // Casts When Drawn: Summon two 3/3 Pirates with Stealth. The shared draw pipeline casts TopdeckTask.
            Add(72112, "TSC_912t", card =>
            {
                Require(card, "TSC_912t", CardType.SPELL, 5, 0, 0, CardClass.ROGUE, Rarity.INVALID);
                Require(!card.Collectible && card[GameTag.CASTSWHENDRAWN] == 1, "TSC_912t", "non-collectible Casts When Drawn spell");
                var cast = new SummonTask("TSC_912t2", 2);
                card.Power = new Power { PowerTask = cast, TopdeckTask = cast };
            });
            // [TSC_912t3] Azsharan Pirate — 3-mana 3/3 Rogue Pirate token with Stealth (printed).
            Add(72579, "TSC_912t3", card =>
            {
                Require(card, "TSC_912t3", CardType.MINION, 3, 3, 3, CardClass.ROGUE, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.PIRATE) && card.Stealth, "TSC_912t3", "non-collectible Stealth Pirate");
                card.Power = new Power();
            });
            // [TSC_912t2] Sunken Pirate — 3-mana 3/3 Rogue Pirate token with Stealth (printed).
            Add(72118, "TSC_912t2", card =>
            {
                Require(card, "TSC_912t2", CardType.MINION, 3, 3, 3, CardClass.ROGUE, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.PIRATE) && card.Stealth, "TSC_912t2", "non-collectible Stealth Pirate");
                card.Power = new Power();
            });

            // [TSC_911] Excavation Specialist — 4-mana 3/6 Neutral Common: Battlecry: Dredge. Reduce its Cost by (1).
            // ApplyEffectTask's direct cost effect is applied to the chosen physical deck card after PutOnTop.
            Add(72109, "TSC_911", card =>
            {
                Require(card, "TSC_911", CardType.MINION, 4, 3, 6, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1, "TSC_911", "Battlecry");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/72109/dredge/v1",
                        DredgeRules.Choose(), DredgeRules.PutOnTop(), new CustomTask(ExcavationSpecialist))
                };
            });

            // [TSC_952] Holy Maki Roll — 1-mana Paladin Rare Holy spell: Restore #2 Health. Repeatable this turn.
            // Printed NON_KEYWORD_ECHO (tag 1114): the shared Echo pipeline returns a ghostly copy to hand on play and
            // expires it at the end of the turn; the script only heals.
            Add(73424, "TSC_952", card =>
            {
                Require(card, "TSC_952", CardType.SPELL, 1, 0, 0, CardClass.PALADIN, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 5 && card[GameTag.NON_KEYWORD_ECHO] == 1, "TSC_952", "Holy Repeatable spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new HealTask(2, EntityType.TARGET) };
            });

            // [TSC_056] Volcanomancy — 2-mana Mage Epic Fire spell:
            // Choose a minion. When it dies, deal 3 damage to all other minions.
            Add(72651, "TSC_056", card =>
            {
                Require(card, "TSC_056", CardType.SPELL, 2, 0, 0, CardClass.MAGE, Rarity.EPIC);
                Require(card[GameTag.SPELL_SCHOOL] == 2, "TSC_056", "Fire spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("TSC_056e", EntityType.TARGET) };
            });
            // [TSC_056e] Explosive — When this dies, deal 3 damage to all other minions. An attached Deathrattle
            // enchantment: the dying minion is the task source, so ALLMINIONS_NOSOURCE is every other minion on both sides.
            Add(78671, "TSC_056e", card =>
            {
                RequireEnchant(card, "TSC_056e", CardClass.MAGE, "Explosive");
                card.Power = new Power
                {
                    Enchant = new Enchant(GameTag.DEATHRATTLE, EffectOperator.SET, 1),
                    DeathrattleTask = new DamageTask(3, EntityType.ALLMINIONS_NOSOURCE)
                };
            });

            // [TID_719] Commander Ulthok — 5-mana 7/7 Warlock Legendary:
            // Battlecry: Your opponent's cards cost Health instead of Mana next turn.
            Add(75639, "TID_719", card =>
            {
                Require(card, "TID_719", CardType.MINION, 5, 7, 7, CardClass.WARLOCK, Rarity.LEGENDARY);
                Require(card[GameTag.ELITE] == 1 && card[GameTag.BATTLECRY] == 1 && card.Races.Count == 0, "TID_719", "Legendary Battlecry body");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("TID_719e", EntityType.OP_CONTROLLER) };
            });
            // [TID_719e] Blood Squeeze — Your cards cost Health instead of Mana this turn. The actor is attached to the
            // opponent controller (creator = the Warlock, target = the opponent), so an OP_HAND aura (the CFM_699e
            // CARD_COSTS_HEALTH shape) makes the opponent's hand cost Health. Its EitherTurn TURN_END trigger removes
            // the actor only when the ending player is the enchanted opponent (BT_753e pattern), i.e. after their turn.
            Add(75640, "TID_719e", card =>
            {
                RequireEnchant(card, "TID_719e", CardClass.WARLOCK, "Blood Squeeze");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.OP_HAND, new Effect(GameTag.CARD_COSTS_HEALTH, EffectOperator.SET, 1)),
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        EitherTurn = true,
                        OwnerCondition = new SelfCondition(p => p is Enchantment e && e.Target == p.Game.CurrentPlayer),
                        RemoveAfterTriggered = true,
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                };
            });

            // ================================================================ Choose One, Deathrattle, holding, secrets and multi-step spells

            // [TSC_650] Flipper Friends — 5-mana Druid Common Choose One spell.
            // The two branch spells TSC_650a (Order the Orca) and TSC_650d (Romp of Otters) are already scripted by
            // CoreFlipperFriends; the original printing only needs its effect-module registration like CORE_TSC_650.
            // Its option ids use the a/d suffix pair (no TSC_650b exists), so register the Choose One override like
            // the other wild batches do for their reprint branches.
            SabberStoneCore.Loader.ChooseOneOptions.Overrides["TSC_650"] = new[] { "TSC_650a", "TSC_650d" };
            Add(73462, "TSC_650", card =>
            {
                Require(card, "TSC_650", CardType.SPELL, 5, 0, 0, CardClass.DRUID, Rarity.COMMON);
                Require(card.ChooseOne, "TSC_650", "Choose One spell");
                card.Power = new Power();
            });

            // [TSC_653] Bottomfeeder — 1-mana 1/3 Druid Epic Beast:
            // Deathrattle: Add a Bottomfeeder to the bottom of your deck with permanent +2/+2.
            Add(73466, "TSC_653", card =>
            {
                Require(card, "TSC_653", CardType.MINION, 1, 1, 3, CardClass.DRUID, Rarity.EPIC);
                Require(card.IsRace(Race.BEAST) && card.Deathrattle, "TSC_653", "Beast Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(Bottomfeeder) };
            });

            // [TSC_658] Hedra the Heretic — 7-mana 4/5 Druid Legendary Naga:
            // Battlecry: For each spell you've cast while holding this, summon a minion of that spell's Cost.
            Add(73713, "TSC_658", card =>
            {
                Require(card, "TSC_658", CardType.MINION, 7, 4, 5, CardClass.DRUID, Rarity.LEGENDARY);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1 && card[GameTag.ELITE] == 1, "TSC_658", "Legendary Naga Battlecry");
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(HedraTheHeretic) };
            });

            // [TSC_067] Ambassador Faelin — 4-mana 4/5 Neutral Legendary:
            // Battlecry: Put 3 Colossal minions on the bottom of your deck.
            Add(74907, "TSC_067", card =>
            {
                Require(card, "TSC_067", CardType.MINION, 4, 4, 5, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1 && card[GameTag.ELITE] == 1 && card.Races.Count == 0, "TSC_067", "Legendary Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(AmbassadorFaelin) };
            });

            // [TSC_211] Whispers of the Deep — 1-mana Priest Rare Shadow spell:
            // Silence a friendly minion, then deal damage equal to its Attack randomly split among all enemy minions.
            Add(72483, "TSC_211", card =>
            {
                Require(card, "TSC_211", CardType.SPELL, 1, 0, 0, CardClass.PRIEST, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 6, "TSC_211", "Shadow spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(WhispersOfTheDeep) };
            });

            // [TSC_702] Switcheroo — 5-mana Priest Common spell: Draw 2 minions. Swap their Health.
            Add(80118, "TSC_702", card =>
            {
                Require(card, "TSC_702", CardType.SPELL, 5, 0, 0, CardClass.PRIEST, Rarity.COMMON);
                card.Power = new Power { PowerTask = new CustomTask(Switcheroo) };
            });
            // [TSC_702e] Switcheroo'd — Swapped Health: script-tag Health set (each drawn minion gets the other's Health).
            Add(80119, "TSC_702e", card =>
            {
                RequireEnchant(card, "TSC_702e", CardClass.PRIEST, "Switcheroo'd");
                card.Power = new Power { Enchant = new Enchant(Effects.SetMaxHealth(0)) { UseScriptTag = true } };
            });

            // [TID_713] Bubbler — 1-mana 2/4 Neutral Common Elemental:
            // After this minion takes exactly one damage, destroy it. (Pop!)
            Add(71646, "TID_713", card =>
            {
                Require(card, "TID_713", CardType.MINION, 1, 2, 4, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.TRIGGER_VISUAL] == 1, "TID_713", "Elemental trigger");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(Bubbler)
                    }
                };
            });

            // [TID_080] Inkveil Ambusher — 2-mana 1/2 Rogue Rare Naga with Stealth and Immune while attacking (printed):
            // Has +3 Attack and Immune while attacking. TID_080e2 is attached by the ATTACK event before combat damage
            // and removes itself from the minion's AfterAttackTrigger when the attack action ends.
            Add(76261, "TID_080", card =>
            {
                Require(card, "TID_080", CardType.MINION, 2, 1, 2, CardClass.ROGUE, Rarity.RARE);
                Require(card.IsRace(Race.NAGA) && card.Stealth && card[GameTag.IMMUNE_WHILE_ATTACKING] == 1, "TID_080", "Stealth Immune-while-attacking Naga");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new AddEnchantmentTask("TID_080e2", EntityType.SOURCE)
                    }
                };
            });
            // [TID_080e2] Inked — Immune and +3 Attack while attacking. Removed when the enchanted minion's attack ends.
            Add(79989, "TID_080e2", card =>
            {
                RequireEnchant(card, "TID_080e2", CardClass.ROGUE, "Inked");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(3), Effects.Immune),
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                        RemoveAfterTriggered = true,
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                };
            });

            // [TID_004] Clownfish — 3-mana 3/2 Shaman Common Murloc:
            // Battlecry: Your next two Murlocs cost (2) less. The first discount is a one-use controller cost rule
            // anchored to TID_004e; that actor listens for the first Murloc played after it (AFTER_PLAY_CARD) and then
            // adds the second identical rule anchored to TID_004e2 before removing itself. Each Murloc payment
            // therefore consumes exactly one rule (CostRules consumes every applied rule per payment).
            Add(75589, "TID_004", card =>
            {
                Require(card, "TID_004", CardType.MINION, 3, 3, 2, CardClass.SHAMAN, Rarity.COMMON);
                Require(card.IsRace(Race.MURLOC) && card[GameTag.BATTLECRY] == 1, "TID_004", "Murloc Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(Clownfish) };
            });
            // [TID_004e] Clownfish Car — Your next two Murlocs cost (2) less. First-use actor and second-rule listener.
            Add(77566, "TID_004e", card =>
            {
                RequireEnchant(card, "TID_004e", CardClass.SHAMAN, "Clownfish Car");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(ClownfishSecondCar)
                    }
                };
            });
            // [TID_004e2] Clownin' Around — Costs (2) less. Actor for the second one-use Murloc rule.
            Add(77567, "TID_004e2", card =>
            {
                RequireEnchant(card, "TID_004e2", CardClass.SHAMAN, "Clownin' Around");
                card.Power = new Power();
            });

            // [TSC_772] Azsharan Scroll — 1-mana Shaman Rare spell:
            // Discover a Fire, Frost or Nature spell. Put a 'Sunken Scroll' on the bottom of your deck.
            // Offers are sampled from the controller's class+neutral pool (implemented spells of schools Fire=2,
            // Frost=3, Nature=4); the chosen offer leaves the setaside zone into the hand, then the token goes bottom.
            Add(77209, "TSC_772", card =>
            {
                Require(card, "TSC_772", CardType.SPELL, 1, 0, 0, CardClass.SHAMAN, Rarity.RARE);
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/77209/v1",
                        new DiscoverThenContinueTask(FireFrostNatureSpellOffers, MarkDiscover),
                        new CustomTask(PutDiscoveredCardInHand),
                        new CustomTask((g, c, s, t, k) => PutOnBottom(g, c, s, "TSC_772t")))
                };
            });
            // [TSC_772t] Sunken Scroll — 1-mana Shaman spell token:
            // Add a Fire, Frost, and Nature spell from your class to your hand.
            Add(77211, "TSC_772t", card =>
            {
                Require(card, "TSC_772t", CardType.SPELL, 1, 0, 0, CardClass.SHAMAN, Rarity.INVALID);
                Require(!card.Collectible, "TSC_772t", "non-collectible token spell");
                card.Power = new Power { PowerTask = new CustomTask(SunkenScroll) };
            });

            // [TID_700] Disarming Elemental — 4-mana 4/4 Priest Rare Elemental:
            // Battlecry: Dredge for your opponent. Set its Cost to (6).
            // The caster makes the choice among the opponent's bottom three deck cards (offers copied from the
            // opponent's cards), the chosen physical card is put on top of the opponent's deck and gets TID_700e.
            Add(74988, "TID_700", card =>
            {
                Require(card, "TID_700", CardType.MINION, 4, 4, 4, CardClass.PRIEST, Rarity.RARE);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "TID_700", "Elemental Battlecry");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/74988/v1",
                        new DiscoverThenContinueTask(OpponentDredgeOffers, PrepareOpponentDredge),
                        new CustomTask(DisarmingElemental))
                };
            });
            // [TID_700e] Disarmed — Costs (6). Applied to the chosen card of the opponent's deck.
            Add(78239, "TID_700e", card =>
            {
                RequireEnchant(card, "TID_700e", CardClass.PRIEST, "Disarmed");
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(6)) };
            });

            // [TID_718] Immolate — 4-mana Warlock Rare Fire spell:
            // Light every card in the opponent's hand on fire. In 3 turns, any still in hand are destroyed!
            Add(75637, "TID_718", card =>
            {
                Require(card, "TID_718", CardType.SPELL, 4, 0, 0, CardClass.WARLOCK, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 2, "TID_718", "Fire spell");
                card.Power = new Power { PowerTask = new CustomTask(Immolate) };
            });
            // [TID_718e] Engulfed in Flame — In 3 turns, destroy the opponent's cards that are on fire.
            // Controller actor attached to the opponent with a 3-turn countdown in script tag 1. Its EitherTurn
            // TURN_START trigger only ticks on the enchanted opponent's turn starts (BT_753e OwnerCondition pattern).
            Add(75638, "TID_718e", card =>
            {
                RequireEnchant(card, "TID_718e", CardClass.WARLOCK, "Engulfed in Flame");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        EitherTurn = true,
                        OwnerCondition = new SelfCondition(p => p is Enchantment e && e.Target == p.Game.CurrentPlayer),
                        SingleTask = new CustomTask(TickImmolate)
                    }
                };
            });
            // [TID_718e2] Engulfed in Flame — This card is on fire! Marker enchantment on each lit hand card.
            Add(79479, "TID_718e2", card =>
            {
                RequireEnchant(card, "TID_718e2", CardClass.WARLOCK, "Engulfed in Flame");
                card.Power = new Power { Enchant = new Enchant() };
            });

            // [TSC_775] Azsharan Ritual — 4-mana Priest Rare spell:
            // Silence a minion and summon a copy of it. Put a 'Sunken Ritual' on the bottom of your deck.
            Add(77374, "TSC_775", card =>
            {
                Require(card, "TSC_775", CardType.SPELL, 4, 0, 0, CardClass.PRIEST, Rarity.RARE);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => AzsharanRitual(g, c, s, t, k, 1, "TSC_775t")) };
            });
            // [TSC_775t] Sunken Ritual — 4-mana Priest spell token: Silence a minion and summon 2 copies of it.
            Add(77378, "TSC_775t", card =>
            {
                Require(card, "TSC_775t", CardType.SPELL, 4, 0, 0, CardClass.PRIEST, Rarity.INVALID);
                Require(!card.Collectible, "TSC_775t", "non-collectible token spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
                card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => AzsharanRitual(g, c, s, t, k, 2, null)) };
            });

            // [TSC_006] Multi-Strike — 2-mana Demon Hunter Rare Fel spell:
            // Give your hero +2 Attack this turn. They may attack an additional enemy minion.
            Add(71694, "TSC_006", card =>
            {
                Require(card, "TSC_006", CardType.SPELL, 2, 0, 0, CardClass.DEMONHUNTER, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 7, "TSC_006", "Fel spell");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("TSC_006e", EntityType.HERO),
                        ComplexTask.ExtraAttacksThisTurn(EntityType.HERO))
                };
            });
            // [TSC_006e] Soulbound — +2 Attack this turn (one-turn hero enchant; the extra attack comes from EXTRA_ATTACKS_THIS_TURN).
            Add(72601, "TSC_006e", card =>
            {
                RequireEnchant(card, "TSC_006e", CardClass.DEMONHUNTER, "Soulbound");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) { IsOneTurnEffect = true } };
            });

            // [TSC_944] The Fires of Zin-Azshari — 2-mana Warrior Epic Fire spell:
            // Replace your deck with minions that cost (5) or more. They cost (5).
            Add(72632, "TSC_944", card =>
            {
                Require(card, "TSC_944", CardType.SPELL, 2, 0, 0, CardClass.WARRIOR, Rarity.EPIC);
                Require(card[GameTag.SPELL_SCHOOL] == 2, "TSC_944", "Fire spell");
                card.Power = new Power { PowerTask = new CustomTask(FiresOfZinAzshari) };
            });
            // [TSC_944e] The Fiery Deep — Costs (5). Applied to each replacement minion in the deck.
            Add(74893, "TSC_944e", card =>
            {
                RequireEnchant(card, "TSC_944e", CardClass.WARRIOR, "The Fiery Deep");
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(5)) };
            });

            // [TSC_753] Bloodscent Vilefin — 3-mana 3/4 Warlock Rare Murloc:
            // Battlecry: Dredge. If it's a Murloc, change its Cost to Health instead of Mana.
            Add(76926, "TSC_753", card =>
            {
                Require(card, "TSC_753", CardType.MINION, 3, 3, 4, CardClass.WARLOCK, Rarity.RARE);
                Require(card.IsRace(Race.MURLOC) && card[GameTag.BATTLECRY] == 1, "TSC_753", "Murloc Battlecry");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/76926/dredge/v1",
                        DredgeRules.Choose(), DredgeRules.PutOnTop(), new CustomTask(BloodscentVilefin))
                };
            });
            // [TSC_753e] Fresh Scent — Costs Health instead of Mana. Marker enchant on the Dredged Murloc; the payment
            // kind itself is installed with CostRules.AddPaymentOverride on the same physical card.
            Add(80051, "TSC_753e", card =>
            {
                RequireEnchant(card, "TSC_753e", CardClass.WARLOCK, "Fresh Scent");
                card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.CARD_COSTS_HEALTH, EffectOperator.SET, 1)) };
            });

            // [TID_949] Front Lines — 9-mana Paladin Epic spell:
            // Summon a minion from each player's deck. Repeat until either side of the battlefield is full.
            Add(80117, "TID_949", card =>
            {
                Require(card, "TID_949", CardType.SPELL, 9, 0, 0, CardClass.PALADIN, Rarity.EPIC);
                card.Power = new Power { PowerTask = new CustomTask(FrontLines) };
            });

            // [TSC_643] Spellcoiler — 2-mana 2/3 Mage Common Naga:
            // Battlecry: If you've cast a spell while holding this, Discover a spell.
            // The offers callback returns nothing unless the HistoryFacts holding window has a completed cast, so the
            // DecisionBattlecryTask simply runs through without a choice in the negative case.
            Add(72924, "TSC_643", card =>
            {
                Require(card, "TSC_643", CardType.MINION, 2, 2, 3, CardClass.MAGE, Rarity.COMMON);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TSC_643", "Naga Battlecry");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/72924/v1",
                        new DiscoverThenContinueTask(SpellcoilerOffers, MarkDiscover),
                        new CustomTask(PutDiscoveredCardInHand))
                };
            });

            // [TSC_630] Wrathspine Enchanter — 7-mana 5/4 Shaman Epic Naga:
            // Battlecry: Cast a copy of a Fire, Frost, and Nature spell in your hand (targets chosen randomly).
            // One random spell per school (Fire=2, Frost=3, Nature=4) is copied through PlayTask(PlayType.SPELL,
            // randTarget: true); the originals stay in hand.
            Add(72415, "TSC_630", card =>
            {
                Require(card, "TSC_630", CardType.MINION, 7, 5, 4, CardClass.SHAMAN, Rarity.EPIC);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TSC_630", "Naga Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(WrathspineEnchanter) };
            });

            // [TSC_649] Ini Stormcoil — 5-mana 4/4 Neutral Legendary:
            // Battlecry: Choose a friendly Mech. Summon a copy of it with Rush, Windfury, and Divine Shield.
            Add(73068, "TSC_649", card =>
            {
                Require(card, "TSC_649", CardType.MINION, 5, 4, 4, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1 && card[GameTag.ELITE] == 1 && card.Races.Count == 0, "TSC_649", "Legendary Battlecry body");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 },
                    { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.MECHANICAL }
                });
                card.Power = new Power { PowerTask = new CustomTask(IniStormcoil) };
            });

            // [TSC_218] Lady S'theno — 3-mana 1/4 Demon Hunter Legendary Naga with Immune while attacking (printed):
            // After you cast a spell, attack the lowest Health enemy. The AFTER_CAST trigger uses the shared forced
            // AttackTask so each friendly spell lets S'theno attack again immediately.
            Add(73723, "TSC_218", card =>
            {
                Require(card, "TSC_218", CardType.MINION, 3, 1, 4, CardClass.DEMONHUNTER, Rarity.LEGENDARY);
                Require(card.IsRace(Race.NAGA) && card[GameTag.ELITE] == 1 && card[GameTag.IMMUNE_WHILE_ATTACKING] == 1 && card[GameTag.TRIGGER_VISUAL] == 1,
                    "TSC_218", "Legendary Immune-while-attacking Naga trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(LadyStheno)
                    }
                };
            });

            // [TSC_659] Trenchstalker — 9-mana 8/9 Warrior Epic Beast:
            // Battlecry: Attack three different random enemies. Picks up to three different enemy characters (hero and
            // minions) and resolves each with the shared forced AttackTask; stops if Trenchstalker leaves play.
            Add(74672, "TSC_659", card =>
            {
                Require(card, "TSC_659", CardType.MINION, 9, 8, 9, CardClass.WARRIOR, Rarity.EPIC);
                Require(card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1, "TSC_659", "Beast Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(Trenchstalker) };
            });

            // ================================================================ Abyssal Curse package (TSC_924 / TSC_955 / TSC_956 / TSC_959)

            // [TSC_955] Sira'kess Cultist — 3-mana 3/4 Warlock Common Naga:
            // Battlecry: Give your opponent an Abyssal Curse.
            Add(73436, "TSC_955", card =>
            {
                Require(card, "TSC_955", CardType.MINION, 3, 3, 4, CardClass.WARLOCK, Rarity.COMMON);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TSC_955", "Naga Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(GiveAbyssalCurse) };
            });

            // [TSC_955t] Abyssal Curse — 2-mana Warlock Shadow spell token (printed script tags: 1 damage, 2 turns):
            // At the start of your turn, take {0} damage. Each Curse is worse than the last. ({1} turns remaining).
            // The token carries its own HAND-activated TURN_START trigger: on each of the cursed player's turn starts it
            // deals its script-tag damage (escalating by 1 each turn), decrements the remaining turns, heals the giver
            // when an unsilenced Za'qul is on their board, and after the last turn moves itself from hand to graveyard.
            Add(74927, "TSC_955t", card =>
            {
                Require(card, "TSC_955t", CardType.SPELL, 2, 0, 0, CardClass.WARLOCK, Rarity.INVALID);
                Require(!card.Collectible && card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1 && card[GameTag.TAG_SCRIPT_DATA_NUM_2] == 2,
                    "TSC_955t", "non-collectible Warlock Curse spell token with printed 1 damage / 2 turns");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        SingleTask = new CustomTask(TickAbyssalCurse)
                    }
                };
            });

            // [TSC_956] Dragged Below — 3-mana Warlock Common Shadow spell:
            // Deal $4 damage to a minion. Give your opponent an Abyssal Curse.
            Add(73442, "TSC_956", card =>
            {
                Require(card, "TSC_956", CardType.SPELL, 3, 0, 0, CardClass.WARLOCK, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 6, "TSC_956", "Shadow spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(4, EntityType.TARGET, spellDmg: true),
                        new CustomTask(GiveAbyssalCurse))
                };
            });

            // [TSC_959] Za'qul — 5-mana 6/5 Warlock Legendary:
            // Your Abyssal Curses heal you for the damage they deal. Battlecry: Give your opponent an Abyssal Curse.
            // TSC_959e Cursed is attached to the controller as the aura marker; the Curse tick itself checks whether an
            // unsilenced Za'qul is on the giver's board before healing (so the aura ends if Za'qul dies or is silenced).
            Add(73446, "TSC_959", card =>
            {
                Require(card, "TSC_959", CardType.MINION, 5, 6, 5, CardClass.WARLOCK, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1 && card[GameTag.ELITE] == 1 && card.Races.Count == 0, "TSC_959", "Legendary Battlecry body");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("TSC_959e", EntityType.CONTROLLER),
                        new CustomTask(GiveAbyssalCurse))
                };
            });
            // [TSC_959e] Cursed — Your Abyssal Curses heal you for the damage they deal. Controller aura marker.
            Add(89022, "TSC_959e", card =>
            {
                RequireEnchant(card, "TSC_959e", CardClass.WARLOCK, "Cursed");
                card.Power = new Power();
            });

            // [TSC_924] Abyssal Wave — 6-mana Warlock Epic Shadow spell:
            // Deal $4 damage to all minions. Give your opponent an Abyssal Curse.
            Add(72318, "TSC_924", card =>
            {
                Require(card, "TSC_924", CardType.SPELL, 6, 0, 0, CardClass.WARLOCK, Rarity.EPIC);
                Require(card[GameTag.SPELL_SCHOOL] == 6, "TSC_924", "Shadow spell");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(4, EntityType.ALLMINIONS, spellDmg: true),
                        new CustomTask(GiveAbyssalCurse))
                };
            });

            // [TSC_052] School Teacher — 4-mana 5/4 Neutral Epic Naga:
            // Battlecry: Add a 1/1 Nagaling to your hand. Discover a spell that costs (3) or less to teach it.
            // Same three-step DecisionBattlecryTask shape as HighborneMentor (TIME_704): add the pupil token, run the
            // Discover over implemented class+neutral spells costing (3) or less, then store the chosen spell on the
            // token through PayloadRules.StoreCard (PayloadPolicy.Copy | Silence | ShowOwner) and script tag 1.
            Add(72598, "TSC_052", card =>
            {
                Require(card, "TSC_052", CardType.MINION, 4, 5, 4, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TSC_052", "Naga Battlecry");
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/72598/v1",
                        new CustomTask(AddNagaling),
                        new DiscoverThenContinueTask(TaughtSpellOffers, DiscoverRealRules.PrepareDiscover),
                        new CustomTask(TeachNagaling))
                };
            });
            // [TSC_052t] Nagaling — 1-mana 1/1 Neutral Naga spell-token with Battlecry: Cast {0}.
            // TaughtSpellRules.ConfigureBattlecry wires REQ_TARGET_IF_AVAILABLE, the taught-spell targeting predicate
            // and the Battlecry that casts the stored spell (targeting the played target when the spell needs one).
            Add(72597, "TSC_052t", card =>
            {
                Require(card, "TSC_052t", CardType.MINION, 1, 1, 1, CardClass.NEUTRAL, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "TSC_052t", "non-collectible Naga Battlecry token");
                card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, PayloadRules.FirstReference);
                TaughtSpellRules.ConfigureBattlecry(card);
            });

            // [TSC_070] Harpoon Gun — 3-mana 3/2 Hunter Rare weapon:
            // After your hero attacks, Dredge. If it's a Beast, reduce its Cost by (2).
            // Weapon AFTER_ATTACK HERO trigger resolved through the shared AfterAttackRules.Register recipe
            // (TheLeviathan / StaffOfTrickery / TinyPal pattern) so the Dredge choice can suspend mid-attack.
            Add(74755, "TSC_070", card =>
            {
                Require(card, "TSC_070", CardType.WEAPON, 3, 0, 0, CardClass.HUNTER, Rarity.RARE);
                Require(card.ATK == 3 && card[GameTag.DURABILITY] == 2 && card[GameTag.TRIGGER_VISUAL] == 1, "TSC_070", "3/2 weapon with trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = AfterAttackRules.Register(74755,
                            DredgeRules.Choose(), DredgeRules.PutOnTop(), new CustomTask(HarpoonGun))
                    }
                };
            });

            // [TSC_209] Whirlpool — 8-mana Priest Epic Nature spell:
            // Destroy all minions and all copies of them (wherever they are).
            Add(72481, "TSC_209", card =>
            {
                Require(card, "TSC_209", CardType.SPELL, 8, 0, 0, CardClass.PRIEST, Rarity.EPIC);
                Require(card[GameTag.SPELL_SCHOOL] == 4, "TSC_209", "Nature spell");
                card.Power = new Power { PowerTask = new CustomTask(Whirlpool) };
            });

            // [TSC_929] Emergency Maneuvers — 2-mana Hunter Epic Secret:
            // When a friendly minion dies, summon a copy of it. It's Dormant for 1 turn.
            // Death-trigger Secret shaped like Redemption/Getaway Kodo: TriggerSource MINIONS + ComplexTask.Secret,
            // whose CustomTask receives the dying friendly minion as its TARGET. The copy is made with Generic.Copy
            // (fresh graveyard copy enters PLAY) and then put to sleep through DormantRules.Make(copy, 1, null, secret).
            Add(72340, "TSC_929", card =>
            {
                Require(card, "TSC_929", CardType.SPELL, 2, 0, 0, CardClass.HUNTER, Rarity.EPIC);
                Require(card.IsSecret && card[GameTag.SECRET] == 1, "TSC_929", "Secret spell");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEATH)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, k) => EmergencyManeuvers(g, c, s, t, 1))),
                        RemoveAfterTriggered = true
                    }
                };
            });
            // [TSC_929t] Improved Emergency Maneuvers — 2-mana Hunter non-collectible Secret token:
            // When a friendly minion dies, summon two copies of it. They're Dormant for 1 turn.
            Add(77245, "TSC_929t", card =>
            {
                Require(card, "TSC_929t", CardType.SPELL, 2, 0, 0, CardClass.HUNTER, Rarity.INVALID);
                Require(!card.Collectible && card.IsSecret && card[GameTag.ELITE] == 1 && card[GameTag.SECRET] == 1, "TSC_929t", "non-collectible upgraded Secret spell");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEATH)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        SingleTask = ComplexTask.Secret(new CustomTask((g, c, s, t, k) => EmergencyManeuvers(g, c, s, t, 2))),
                        RemoveAfterTriggered = true
                    }
                };
            });

            // [TSC_657] Dozing Kelpkeeper — 1-mana 4/4 Druid Rare Naga with Rush (printed): Starts Dormant.
            // After you've cast 5 Mana worth of spells, awaken.
            // Condition-based Dormancy like AshWorm (MEND_040): DormantDefinition(null, "TSC_657e", awakenCondition)
            // creates the TSC_657e helper on entry (AwakenCondition is evaluated every aura update by DormantRules.
            // CheckConditions). The condition sums the committed Mana payments of the controller's spell plays
            // recorded after this minion's own CardPlayedFact.
            Add(73712, "TSC_657", card =>
            {
                Require(card, "TSC_657", CardType.MINION, 1, 4, 4, CardClass.DRUID, Rarity.RARE);
                Require(card.IsRace(Race.NAGA) && card[GameTag.RUSH] == 1, "TSC_657", "Rush Naga");
                card.ConsumesHistory = true;
                card.Dormant = new DormantDefinition(null, "TSC_657e", awakenCondition: new SelfCondition(source => KelpkeeperManaSpent(source) >= 5));
            });
            // [TSC_657e] Aquatic Slumber — Dormant. Awaken after you cast 5 Mana worth of spells. Marker enchantment.
            Add(73717, "TSC_657e", card =>
            {
                RequireEnchant(card, "TSC_657e", CardClass.DRUID, "Aquatic Slumber");
                card.Power = new Power();
            });

            // [TID_078] Shattershambler — 1-mana 1/3 Rogue Rare Elemental:
            // Battlecry: Your next Deathrattle minion costs (1) less, but immediately dies when played.
            // TID_078e (In Shambles) is attached to the controller with both an AuraType.HAND COST -1 aura limited to
            // Deathrattle minions in hand and an AFTER_PLAY_CARD listener: the first Deathrattle minion played is
            // destroyed right after its play resolves (after its Battlecry) and the actor is removed, which also ends
            // the discount for any remaining hand cards.
            Add(76259, "TID_078", card =>
            {
                Require(card, "TID_078", CardType.MINION, 1, 1, 3, CardClass.ROGUE, Rarity.RARE);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "TID_078", "Elemental Battlecry");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("TID_078e", EntityType.CONTROLLER) };
            });
            // [TID_078e] In Shambles — Your next Deathrattle minion costs (1) less, but immediately dies when played.
            Add(89054, "TID_078e", card =>
            {
                RequireEnchant(card, "TID_078e", CardClass.DRUID, "In Shambles ");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, new Effect(GameTag.COST, EffectOperator.SUB, 1))
                    {
                        Condition = new SelfCondition(p => p.Card.Type == CardType.MINION && p.Card.Deathrattle)
                    },
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(ShattershamblerPlayed)
                    }
                };
            });

            // [TSC_020] Barbaric Sorceress — 6-mana 3/7 Neutral Common Naga with Taunt (printed):
            // Battlecry: Swap the Cost of a random spell in each player's hand.
            Add(71705, "TSC_020", card =>
            {
                Require(card, "TSC_020", CardType.MINION, 6, 3, 7, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.NAGA) && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1, "TSC_020", "Taunt Naga Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(BarbaricSorceress) };
            });
            // [TSC_020e2] Barbarous — Cost was swapped. Marker enchant placed on both spells whose Costs were exchanged.
            Add(78379, "TSC_020e2", card =>
            {
                RequireEnchant(card, "TSC_020e2", CardClass.NEUTRAL, "Barbarous");
                card.Power = new Power();
            });

            // [TSC_069] Amalgam of the Deep — 2-mana 2/3 Neutral Epic All-type minion:
            // Battlecry: Choose a friendly minion. Discover a minion of the same minion type.
            // The chosen friendly target's entity id is remembered on the Amalgam in script tag 1 by the first recipe
            // step; the offers callback then samples implemented class+neutral minions sharing at least one printed
            // minion type with that target (none when the target has no type, which skips the Discover).
            Add(73906, "TSC_069", card =>
            {
                Require(card, "TSC_069", CardType.MINION, 2, 2, 3, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card[GameTag.BATTLECRY] == 1, "TSC_069", "Battlecry");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/73906/v1",
                        new CustomTask(AmalgamChoose),
                        new DiscoverThenContinueTask(AmalgamOffers, MarkDiscover),
                        new CustomTask(PutDiscoveredCardInHand))
                };
            });
        }

        // Multi-Strike/other helpers start below.

        // Amalgam of the Deep: remember the chosen friendly minion's entity id on the Amalgam for the offers callback.
        private static void AmalgamChoose(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target is Minion chosen && source is Playable playable) playable[GameTag.TAG_SCRIPT_DATA_NUM_1] = chosen.Id;
        }

        // Offers: up to three different implemented class+neutral minions sharing a printed minion type with the
        // remembered friendly target. A target with no minion type (or no implemented minions of that type) offers none.
        private static Card[] AmalgamOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            int targetId = source[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (!game.IdEntityDic.TryGetValue(targetId, out var entity) || !(entity is Minion chosen)) return Array.Empty<Card>();
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            var candidates = pool.WithoutSource(pool.ClassAndNeutral(controller.HeroClass), source)
                .Where(card => card.Implemented && card.Type == CardType.MINION && card.Races.Any(race => chosen.Card.IsRace(race))).ToArray();
            return candidates.Length == 0 ? Array.Empty<Card>() : DiscoverTask.GetChoices(new[] { candidates }, 3, game.Random);
        }

        // Dozing Kelpkeeper awakening condition: total Mana paid for the controller's spell plays whose history was
        // recorded after this minion's own play. (Fallback to the Dormancy checkpoint for non-played entries such as
        // summoned copies; a fresh entry with neither anchor never counts spells.)
        private static int KelpkeeperManaSpent(IPlayable source)
        {
            if (source.Game == null) return 0;
            var query = source.Game.HistoryFacts.Query;
            var selfPlay = query.Plays().LastOrDefault(f => f.ControllerId == source.Controller.Id && f.EntityId == source.Id);
            long since = selfPlay != null ? selfPlay.Sequence : DormantRules.SleepCheckpoint(source);
            if (selfPlay == null && since <= 0) return 0;
            var plays = query.Plays().Where(f => f.ControllerId == source.Controller.Id && f.CardType == CardType.SPELL && f.Sequence > since)
                .Select(f => f.PlayId).ToHashSet();
            if (plays.Count == 0) return 0;
            return query.Payments().Where(f => f.ControllerId == source.Controller.Id && plays.Contains(f.RelatedPlayId)).Sum(f => f.Mana);
        }

        // Shattershambler's In Shambles listener: the first Deathrattle minion played after the Battlecry is destroyed
        // immediately after its play resolves, and the In Shambles actor is removed (ending the Hand aura discount).
        private static void ShattershamblerPlayed(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(game.CurrentEventData?.EventSource is Minion played)) return;
            if (!played.Card.Deathrattle && !played.HasDeathrattle) return;
            if (!(source is Enchantment actor) || actor.Target != controller) return;
            new DestroyTask(EntityType.TARGET).Process(game, controller, source, played, stack);
            RemoveEnchantmentTask.Task.Process(game, controller, source, target, stack);
            game.DeathProcessingAndAuraUpdate();
        }

        // Barbaric Sorceress: with at least one spell in each hand, pick a random spell from each and exchange their
        // current Costs via permanent CostRules.Set modifiers, tagging both with TSC_020e2. Non-spell cards untouched.
        private static void BarbaricSorceress(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var own = controller.HandZone.OfType<Spell>().ToArray();
            var theirs = controller.Opponent.HandZone.OfType<Spell>().ToArray();
            if (own.Length == 0 || theirs.Length == 0) return;
            Spell mine = own.Length == 1 ? own[0] : own[game.Random.Next(own.Length)];
            if (own.Length > 1) game.OnRandomHappened(true);
            Spell other = theirs.Length == 1 ? theirs[0] : theirs[game.Random.Next(theirs.Length)];
            if (theirs.Length > 1) game.OnRandomHappened(true);
            int mineCost = mine.Cost, otherCost = other.Cost;
            if (mineCost == otherCost) return;
            CostRules.AddModifier(mine, EffectOperator.SET, otherCost);
            CostRules.AddModifier(other, EffectOperator.SET, mineCost);
            var marker = Cards.FromId("TSC_020e2");
            Generic.AddEnchantmentBlock(game, marker, (IPlayable)source, mine);
            Generic.AddEnchantmentBlock(game, marker, (IPlayable)source, other);
        }

        // Emergency Maneuvers: the dying friendly minion arrives as target; summon 1 (TSC_929) or 2 (TSC_929t) fresh
        // copies for the Secret's controller and mark each copy Dormant for 1 turn through the shared DormantRules timer.
        private static void EmergencyManeuvers(Game game, Controller controller, IEntity secret, IPlayable target, int copies)
        {
            if (!(target is Minion fallen)) return;
            for (int i = 0; i < copies && !controller.BoardZone.IsFull; i++)
            {
                var copy = Generic.Copy(controller, secret, fallen, Zone.PLAY) as Minion;
                if (copy != null) DormantRules.Make(copy, 1, null, secret);
            }
        }

        // Harpoon Gun: after Dredge puts the chosen card on top of the deck, a Beast gets a direct -2 Cost effect
        // (ApplyEffectTask, the TSC_911 pattern); non-Beasts are left unchanged.
        private static void HarpoonGun(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = DredgedCard(game, stack);
            if (chosen == null || !chosen.Card.IsRace(Race.BEAST)) return;
            new ApplyEffectTask(EntityType.TARGET, Effects.ReduceCost(2)).Process(game, controller, source, chosen, stack);
        }

        // Whirlpool: collect the card ids of every minion that DestroyTask(ALLMINIONS) is about to destroy, remove every
        // copy of those cards from both players' hands and decks (hand/deck -> graveyard), then destroy all minions
        // through the shared DestroyTask and resolve deaths. Non-minion cards and minions that are not copies of a
        // destroyed board minion are untouched.
        private static void Whirlpool(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var kinds = new List<Card>();
            foreach (var minion in controller.BoardZone.Interactable) if (!minion.IsDead && !minion.ToBeDestroyed) kinds.Add(minion.Card);
            foreach (var minion in controller.Opponent.BoardZone.Interactable) if (!minion.IsDead && !minion.ToBeDestroyed) kinds.Add(minion.Card);
            if (kinds.Count > 0)
            {
                foreach (var player in new[] { controller, controller.Opponent })
                {
                    foreach (var card in player.HandZone.ToArray())
                        if (kinds.Any(k => k.IsSameCardAs(card.Card))) player.GraveyardZone.Add(player.HandZone.Remove(card));
                    foreach (var card in player.DeckZone.ToArray())
                        if (kinds.Any(k => k.IsSameCardAs(card.Card))) player.GraveyardZone.Add(player.DeckZone.Remove(card));
                }
            }
            new DestroyTask(EntityType.ALLMINIONS).Process(game, controller, source, null, stack);
            game.DeathProcessingAndAuraUpdate();
        }

        // School Teacher: add a fresh Nagaling token to hand and remember its entity id in stack.Number (the
        // Discover continuation clears stack.Playables, so the id travels in Number like HighborneMentor TIME_704).
        private static void AddNagaling(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pupil = Entity.FromCard(controller, Cards.FromId("TSC_052t"), new EntityData
            {
                [GameTag.CREATOR] = source.Id,
                [GameTag.DISPLAYED_CREATOR] = source.Id
            });
            stack.Number = pupil.Id;
            Generic.AddHandPhase(controller, pupil);
        }

        // Implemented spells of the controller's class+neutral pool costing (3) or less, sampled to three offers.
        private static Card[] TaughtSpellOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            var candidates = pool.WithoutSource(pool.ClassAndNeutral(controller.HeroClass), source)
                .Where(card => card.Implemented && card.Type == CardType.SPELL && card.Cost <= 3).ToArray();
            return candidates.Length == 0 ? Array.Empty<Card>() : DiscoverTask.GetChoices(new[] { candidates }, 3, game.Random);
        }

        // Store the chosen Discover spell on the Nagaling that is still in hand (PayloadRules entry 1 + script tag 1).
        private static void TeachNagaling(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!game.IdEntityDic.TryGetValue(stack.Number, out var pupil) || pupil.Zone != controller.HandZone) return;
            var chosen = stack.Playables?.FirstOrDefault();
            if (chosen == null) return;
            var taught = PayloadRules.StoreCard(pupil, 1, chosen.Card, PayloadPolicy.Copy | PayloadPolicy.Silence | PayloadPolicy.ShowOwner);
            pupil[GameTag.TAG_SCRIPT_DATA_NUM_1] = taught.Id;
        }

        // Abyssal Curse: give the opponent a fresh TSC_955t token in hand. Its printed script tags start at 1 damage /
        // 2 turns; the token's own HAND TURN_START trigger takes over from there. A full opponent hand burns it.
        private static void GiveAbyssalCurse(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var victim = controller.Opponent;
            var curse = Entity.FromCard(victim, Cards.FromId("TSC_955t"), new EntityData
            {
                [GameTag.CREATOR] = source.Id,
                [GameTag.DISPLAYED_CREATOR] = source.Id
            });
            if (victim.HandZone.IsFull) { victim.GraveyardZone.Add(curse); return; }
            Generic.AddHandPhase(victim, curse);
        }

        // TSC_955t HAND trigger: fires at the start of the cursed player's turn. Deals NUM_1 damage to their hero,
        // escalates NUM_1 by 1 ("Each Curse is worse than the last"), stores NUM_2 - 1 turns remaining and, when no
        // turns remain, moves the Curse itself from hand to the graveyard. When the giver still controls an unsilenced
        // Za'qul (TSC_959) and the damage actually reduced the cursed hero's Health, the giver's hero is healed for it.
        private static void TickAbyssalCurse(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Playable curse) || curse.Zone != controller.HandZone) return;
            int damage = curse[GameTag.TAG_SCRIPT_DATA_NUM_1];
            int turns = curse[GameTag.TAG_SCRIPT_DATA_NUM_2];
            if (damage <= 0) damage = 1;
            if (turns <= 0) turns = 1;
            var giver = controller.Opponent;
            int healthBefore = controller.Hero.Health;
            new DamageTask(damage, EntityType.HERO).Process(game, controller, source, null, stack);
            int dealt = Math.Max(0, healthBefore - controller.Hero.Health);
            if (dealt > 0 && !giver.Hero.IsDead &&
                giver.BoardZone.Interactable.Any(m => m.Card.Id == "TSC_959" && !m.IsSilenced && m.Health > 0))
                new HealTask(dealt, EntityType.HERO).Process(game, giver, source, null, stack);
            curse[GameTag.TAG_SCRIPT_DATA_NUM_1] = damage + 1;
            if (turns <= 1)
            {
                var removed = controller.HandZone.Remove(curse);
                controller.GraveyardZone.Add(removed);
            }
            else
            {
                curse[GameTag.TAG_SCRIPT_DATA_NUM_2] = turns - 1;
            }
        }

        // Spellcoiler: only when a spell was cast after this card entered hand does it offer three implemented
        // class/neutral spells (Mage + neutral spell pool); otherwise the empty offer list skips the Discover entirely
        // and the continuation is a no-op.
        private static Card[] SpellcoilerOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            if (HeldCastCount(game, controller, source, 0) <= 0) return Array.Empty<Card>();
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            var candidates = pool.WithoutSource(pool.ClassAndNeutral(controller.HeroClass), source)
                .Where(card => card.Implemented && card.Type == CardType.SPELL).ToArray();
            return candidates.Length == 0 ? Array.Empty<Card>() : DiscoverTask.GetChoices(new[] { candidates }, 3, game.Random);
        }

        // Wrathspine Enchanter: for each of Fire (2), Frost (3), Nature (4), pick one random spell of that school in
        // hand and cast a fresh copy with a randomly chosen target through PlayTask; the hand originals are untouched.
        private static void WrathspineEnchanter(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var recast = new PlayTask(PlayType.SPELL, randTarget: true);
            for (int school = 2; school <= 4; school++)
            {
                if (game.State == State.COMPLETE) break;
                var candidates = controller.HandZone.OfType<Spell>()
                    .Where(spell => spell.Id != source.Id && spell.Card[GameTag.SPELL_SCHOOL] == school).ToArray();
                if (candidates.Length == 0) continue;
                Spell chosen = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
                if (candidates.Length > 1) game.OnRandomHappened(true);
                var copy = Entity.FromCard(controller, chosen.Card, new EntityData
                {
                    [GameTag.CREATOR] = source.Id,
                    [GameTag.DISPLAYED_CREATOR] = source.Id
                });
                recast.Process(game, controller, source, null, new TaskStack { Playables = new[] { copy } });
                game.DeathProcessingAndAuraUpdate();
            }
        }

        // Ini Stormcoil: summon a copy of the chosen friendly Mech for the controller and give the copy Rush,
        // Windfury and Divine Shield through a directly bound keyword enchant (no official TSC_649e row exists).
        private static void IniStormcoil(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion mech) || mech.Zone != controller.BoardZone || !mech.Card.IsRace(Race.MECHANICAL)) return;
            var copy = Generic.Copy(controller, (IPlayable)source, mech, Zone.PLAY);
            if (copy is Minion copyMinion)
                new Enchant(Effects.Rush, Effects.Windfury, new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1))
                    .ActivateBoundTo(copyMinion, 0, 0, 0, false);
        }

        // Lady S'theno: after each friendly spell cast, attack the lowest-Health enemy character (enemy hero included,
        // stealthed minions excluded). Ties keep the first in hero-then-board order; the forced AttackTask resolves
        // combat immediately and the printed Immune while attacking prevents retaliation damage.
        private static void LadyStheno(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || me.IsDead || me.ToBeDestroyed) return;
            if (me.AttackDamage <= 0) return;
            var enemy = controller.Opponent;
            var candidates = new List<ICharacter>();
            if (!enemy.Hero.IsDead && enemy.Hero.Health > 0) candidates.Add(enemy.Hero);
            foreach (var minion in enemy.BoardZone.Interactable)
                if (!minion.IsDead && !minion.ToBeDestroyed && minion.Health > 0 && !minion.HasStealth)
                    candidates.Add(minion);
            if (candidates.Count == 0) return;
            ICharacter lowest = candidates[0];
            foreach (var candidate in candidates)
                if (candidate.Health < lowest.Health) lowest = candidate;
            new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, source, lowest, stack);
        }

        // Trenchstalker: choose up to three different enemy characters (hero if alive plus enemy minions) at random
        // and attack them one by one with AttackTask; each chosen enemy is attacked at most once and the sequence ends
        // if Trenchstalker dies or leaves the board.
        private static void Trenchstalker(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone) return;
            var enemy = controller.Opponent;
            var pool = new List<ICharacter>();
            if (!enemy.Hero.IsDead && enemy.Hero.Health > 0) pool.Add(enemy.Hero);
            foreach (var minion in enemy.BoardZone.Interactable)
                if (!minion.IsDead && !minion.ToBeDestroyed && minion.Health > 0)
                    pool.Add(minion);
            int count = Math.Min(3, pool.Count);
            var picks = new List<ICharacter>();
            for (int i = 0; i < count; i++)
            {
                int index = pool.Count == 1 ? 0 : game.Random.Next(pool.Count);
                if (pool.Count > 1) game.OnRandomHappened(true);
                picks.Add(pool[index]);
                pool.RemoveAt(index);
            }
            foreach (var victim in picks)
            {
                if (me.IsDead || me.ToBeDestroyed || me.Zone != controller.BoardZone || game.State == State.COMPLETE) break;
                if (victim is Minion minion && (minion.IsDead || minion.ToBeDestroyed || minion.Zone != enemy.BoardZone || minion.Health <= 0)) continue;
                if (victim is Hero hero && (hero.IsDead || hero.Health <= 0)) continue;
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, source, victim, stack);
            }
        }


        // The Fires of Zin-Azshari: every card currently in the controller's deck is replaced, in place, by a random
        // implemented collectible minion whose printed Cost is 5 or more; each replacement enters the deck carrying
        // TSC_944e "Costs (5)". The deck size is preserved and the old cards leave the deck.
        private static void FiresOfZinAzshari(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            var candidates = new List<Card>();
            foreach (var card in pool.All)
                if (card.Implemented && card.Collectible && card.Type == CardType.MINION && card.Cost >= 5 && !card.IsSameCardAs(source.Card))
                    candidates.Add(card);
            if (candidates.Count == 0) return;
            var old = controller.DeckZone.ToArray();
            foreach (var card in old) controller.DeckZone.Remove(card);
            var enchant = Cards.FromId("TSC_944e");
            for (int i = 0; i < old.Length && !controller.DeckZone.IsFull; i++)
            {
                Card chosen = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
                if (candidates.Count > 1) game.OnRandomHappened(true);
                var added = controller.DeckZone.AddGenerated(chosen, (IPlayable)source, position: 0, reveal: false);
                if (added != null) Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, added);
            }
        }

        // Bloodscent Vilefin: after Dredge puts the chosen card on top of the deck, a Murloc gets TSC_753e Fresh Scent
        // and a persistent payment override that makes it cost Health instead of Mana; any other card is unchanged.
        private static void BloodscentVilefin(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = DredgedCard(game, stack);
            if (chosen == null || !chosen.Card.IsRace(Race.MURLOC)) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("TSC_753e"), (IPlayable)source, chosen);
            CostRules.AddPaymentOverride((Playable)chosen, CostPaymentKind.Health);
        }

        // Front Lines: repeat pairs of RecruitTask(1) summons (one for each player) while both boards have room and
        // both decks still contain a minion; the loop ends as soon as either battlefield is full.
        private static void FrontLines(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var opponent = controller.Opponent;
            while (!controller.BoardZone.IsFull && !opponent.BoardZone.IsFull)
            {
                if (!controller.DeckZone.OfType<Minion>().Any() || !opponent.DeckZone.OfType<Minion>().Any()) break;
                new RecruitTask(1).Process(game, controller, source, null, stack);
                new RecruitTask(1).Process(game, opponent, source, null, stack);
            }
        }

        // Azsharan Scroll offers: up to three different implemented Fire/Frost/Nature spells from the controller's
        // class + neutral pool (the shared DiscoverTask.GetChoices sampler, as other wild Discover cards do).
        private static Card[] FireFrostNatureSpellOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            var candidates = pool.WithoutSource(pool.ClassAndNeutral(controller.HeroClass), source)
                .Where(card => card.Implemented && card.Type == CardType.SPELL && IsFireFrostNature(card)).ToArray();
            return candidates.Length == 0 ? Array.Empty<Card>() : DiscoverTask.GetChoices(new[] { candidates }, 3, game.Random);
        }

        private static bool IsFireFrostNature(Card card)
        {
            int school = card[GameTag.SPELL_SCHOOL];
            return school == 2 || school == 3 || school == 4;
        }

        private static void MarkDiscover(IEntity source, IPlayable offer)
        {
            if (source.Controller.Choice?.HistoryDiscoverId == 0) source.Game.Facts.MarkDiscover(source.Controller);
        }

        // Chosen Discover offer: move it from the setaside zone into the controller's hand (WildWhizbang TOY_006 pattern).
        private static void PutDiscoveredCardInHand(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            Generic.AddHandPhase(controller, controller.SetasideZone.Remove(chosen));
            stack.Playables.Clear();
        }

        // Sunken Scroll: add one random implemented Shaman spell of each school Fire, Frost and Nature (a spell that
        // is not available for a school is skipped). Class membership comes from the pool member's class list.
        private static void SunkenScroll(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            string own = OfflineCardPools.ClassName(controller.HeroClass);
            var all = pool.All;
            var members = pool.Members;
            for (int school = 2; school <= 4; school++)
            {
                var candidates = new List<Card>();
                for (int i = 0; i < all.Count; i++)
                {
                    Card card = all[i];
                    if (!card.Implemented || card.Type != CardType.SPELL || card[GameTag.SPELL_SCHOOL] != school) continue;
                    if (!members[i].Classes.Contains(own)) continue;
                    if (card.IsSameCardAs(source.Card)) continue;
                    candidates.Add(card);
                }
                if (candidates.Count == 0) continue;
                Card chosen = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
                if (candidates.Count > 1) game.OnRandomHappened(true);
                var entity = Entity.FromCard(controller, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.AddHandPhase(controller, entity);
            }
        }

        // Disarming Elemental: Dredge offers are the top three Card definitions of the opponent's deck, taken from
        // the bottom (DeckZone.Take(3)), with each offer bound to the matching opponent deck entity.
        private static Card[] OpponentDredgeOffers(Game game, Controller controller, IEntity source, TaskStack stack)
            => controller.Opponent.DeckZone.Take(3).Select(p => p.Card).ToArray();

        private static void PrepareOpponentDredge(IEntity source, IPlayable offer)
        {
            var c = source.Controller;
            int index = c.Choice.Choices.IndexOf(offer.Id);
            offer[Generic.PrivateDecisionOfferTag] = c.PlayerId;
            offer[DiscoverRealRules.BoundEntity] = c.Opponent.DeckZone[index].Id;
            DiscoverRealRules.CopyDisplay(offer, c.Opponent.DeckZone[index]);
        }

        // The chosen opponent card is moved to the top of the opponent's deck and gets TID_700e "Costs (6)".
        private static void DisarmingElemental(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var offer = stack.Playables?.LastOrDefault();
            if (offer == null || !game.IdEntityDic.TryGetValue(offer[DiscoverRealRules.BoundEntity], out var real) || real.Zone != controller.Opponent.DeckZone)
                return;
            controller.Opponent.DeckZone.PutOnTop(real);
            Generic.AddEnchantmentBlock(game, Cards.FromId("TID_700e"), (IPlayable)source, real);
        }

        // Immolate: light every card currently in the opponent's hand with the TID_718e2 marker and attach the
        // TID_718e countdown actor (script tag 1 = 3 turns) to the opponent controller.
        private static void Immolate(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var victim = controller.Opponent;
            var fire = Cards.FromId("TID_718e2");
            foreach (var card in victim.HandZone.ToArray())
                Generic.AddEnchantmentBlock(game, fire, (IPlayable)source, card);
            Generic.AddEnchantmentBlock(game, Cards.FromId("TID_718e"), (IPlayable)source, victim, num1: 3);
        }

        // TID_718e trigger: each opponent turn start decrements the countdown; on the third, every still-in-hand card
        // carrying TID_718e2 is destroyed (hand -> graveyard) and the actor removes itself. Cards played earlier and
        // cards drawn after Immolate was cast are unaffected.
        private static void TickImmolate(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Enchantment actor) || !(actor.Target is Controller victim)) return;
            int remaining = actor[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (remaining > 1)
            {
                actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = remaining - 1;
                return;
            }
            foreach (var card in victim.HandZone.ToArray())
            {
                if (card.AppliedEnchantments?.Any(e => e.Card.Id == "TID_718e2") != true) continue;
                victim.GraveyardZone.Add(victim.HandZone.Remove(card));
            }
            RemoveEnchantmentTask.Task.Process(game, controller, source, target, stack);
        }

        // Azsharan Ritual: silence the targeted minion, then summon 1 (TSC_775) or 2 (TSC_775t) fresh silenced copies
        // of its printed card for the caster; TSC_775 also puts TSC_775t on the bottom of the caster's deck.
        private static void AzsharanRitual(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack, int copies, string bottom)
        {
            if (!(target is Minion victim) || victim.Zone != victim.Controller.BoardZone) return;
            new SilenceTask(EntityType.TARGET).Process(game, controller, source, target, stack);
            for (int i = 0; i < copies && !controller.BoardZone.IsFull; i++)
            {
                var copy = (Minion)Entity.FromCard(controller, victim.Card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.SummonBlock.Invoke(game, copy, -1, (IPlayable)source);
                new SilenceTask(EntityType.TARGET).Process(game, controller, source, copy, stack);
            }
            if (bottom != null) PutOnBottom(game, controller, source, bottom);
        }

        // Bottomfeeder: a fresh Bottomfeeder enters the deck at position 0 (bottom) carrying +2/+2 (1/3 -> 3/5).
        private static void Bottomfeeder(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            controller.DeckZone.AddGenerated(Cards.FromId("TSC_653"), source, position: 0, reveal: true, prepare: entity => {
                Effects.Attack_N(2).ApplyTo(entity);
                Effects.Health_N(2).ApplyTo(entity);
            });
        }

        // Hedra the Heretic: for every spell cast while holding it, summon one random implemented minion of that
        // spell's paid Cost (the CardPlayedFact of the cast's entity supplies PaidCost; the definition Cost is the
        // fallback). A Cost with no candidate minion is skipped.
        private static void HedraTheHeretic(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var casts = HeldCasts(game, controller, source, 0);
            if (casts.Length == 0) return;
            var plays = game.HistoryFacts.Query.Plays().Where(f => f.ControllerId == controller.Id).ToArray();
            var pool = Cards.RandomPool(game, PoolDestination.Summon, source, controller);
            foreach (var cast in casts)
            {
                if (controller.BoardZone.IsFull) break;
                int cost = cast.DefinitionKnown ? cast.Definition.ReadDefinition().Cost : -1;
                var play = plays.LastOrDefault(f => f.EntityId == cast.EntityId);
                if (play != null) cost = play.PaidCost;
                if (cost < 0) continue;
                var candidates = new List<Card>();
                foreach (var card in pool.All)
                    if (card.Implemented && card.Type == CardType.MINION && card.Cost == cost && !card.IsSameCardAs(source.Card))
                        candidates.Add(card);
                candidates = pool.WithoutSource(candidates, source).ToList();
                if (candidates.Count == 0) continue;
                Card chosen = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
                if (candidates.Count > 1) game.OnRandomHappened(true);
                new SummonTask(card: chosen).Process(game, controller, source, null, stack);
            }
        }

        // Ambassador Faelin: three different random Colossal minions (printed Colossal tag 2247 with declared
        // appendages) go to the bottom of the deck in turn; a full deck stops the insertion.
        private static void AmbassadorFaelin(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            var candidates = new List<Card>();
            foreach (var card in pool.All)
            {
                if (!card.Implemented || card.Type != CardType.MINION || card[(GameTag)2247] != 1) continue;
                if (card.ColossalAppendageIds == null || card.ColossalAppendageIds.Count == 0) continue;
                if (card.IsSameCardAs(source.Card)) continue;
                candidates.Add(card);
            }
            for (int i = 0; i < 3 && candidates.Count > 0 && !controller.DeckZone.IsFull; i++)
            {
                Card chosen = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
                if (candidates.Count > 1) game.OnRandomHappened(true);
                candidates.Remove(chosen);
                controller.DeckZone.AddGenerated(chosen, source, position: 0, reveal: false);
            }
        }

        // Whispers of the Deep: silence the friendly target first, then read its (post-silence) Attack and fire that
        // many 1-damage missiles at random enemy minions through the shared EnqueueTask pipeline.
        private static void WhispersOfTheDeep(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion ally) || ally.Zone != controller.BoardZone) return;
            new SilenceTask(EntityType.TARGET).Process(game, controller, source, target, stack);
            int attack = Math.Max(0, ally.AttackDamage);
            if (attack <= 0 || controller.Opponent.BoardZone.CountExceptUntouchables == 0) return;
            new EnqueueTask(attack, ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 1)).Process(game, controller, source, target, stack);
        }

        // Switcheroo: draw up to two random minions from the deck, then exchange their Health values through the
        // script-tag TSC_702e actor. With fewer than two minions in the deck nothing is swapped.
        private static void Switcheroo(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var remaining = controller.DeckZone.OfType<Minion>().ToList();
            var drawn = new List<Minion>();
            for (int i = 0; i < 2 && remaining.Count > 0; i++)
            {
                int index = remaining.Count == 1 ? 0 : game.Random.Next(remaining.Count);
                if (remaining.Count > 1) game.OnRandomHappened(true);
                Minion pick = remaining[index];
                remaining.RemoveAt(index);
                Generic.Draw(controller, pick);
                drawn.Add(pick);
            }
            if (drawn.Count < 2) return;
            int firstHealth = drawn[0].Health, secondHealth = drawn[1].Health;
            var enchant = Cards.FromId("TSC_702e");
            Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, drawn[0], secondHealth);
            Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, drawn[1], firstHealth);
        }

        // Bubbler: when this minion is still alive after a damage event, look up the DamageResolved fact that was
        // just recorded for it; exactly 1 total damage destroys it (0 from Divine Shield / larger hits do not).
        private static void Bubbler(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || me.IsDead || me.ToBeDestroyed) return;
            var hit = game.HistoryFacts.Query.Damage().LastOrDefault(f => f.VictimId == me.Id);
            if (hit != null && hit.Amount == 1) new DestroyTask(EntityType.SOURCE).Process(game, controller, source, target, stack);
        }

        // Clownfish: attach two TID_004e actors to the controller. The first anchors the first one-use "next Murloc
        // costs (2) less" rule and is retired by CostRules when that rule is consumed at payment; the second is the
        // listener that survives that payment, arms the identical second rule anchored to TID_004e2, then removes
        // itself. (A single actor cannot do both: retiral happens at payment, before AFTER_PLAY_CARD fires.)
        private static void Clownfish(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var car = Cards.FromId("TID_004e");
            Generic.AddEnchantmentBlock(game, car, (IPlayable)source, controller, num1: source.Id);
            Generic.AddEnchantmentBlock(game, car, (IPlayable)source, controller, num1: source.Id);
            var actors = controller.AppliedEnchantments?.Where(e => e.Card.Id == "TID_004e").ToArray();
            if (actors == null || actors.Length < 2) return;
            CostRules.AddNextCardRule(controller, cardType: CardType.MINION, race: Race.MURLOC, reduction: 2, enchantmentId: actors[actors.Length - 1].Id);
        }

        // TID_004e trigger: the first Murloc played after the Clownfish that is not the Clownfish itself consumes the
        // first rule; this adds the identical second rule (anchored to TID_004e2) and removes the listener.
        private static void ClownfishSecondCar(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(game.CurrentEventData?.EventSource is IPlayable played)) return;
            if (!(played is Minion m) || !m.Card.IsRace(Race.MURLOC)) return;
            if (played.Id == source[GameTag.TAG_SCRIPT_DATA_NUM_1]) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("TID_004e2"), (IPlayable)source, controller);
            var actor = controller.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "TID_004e2");
            if (actor != null)
                CostRules.AddNextCardRule(controller, cardType: CardType.MINION, race: Race.MURLOC, reduction: 2, enchantmentId: actor.Id);
            RemoveEnchantmentTask.Task.Process(game, controller, source, target, stack);
        }

        // Sunken Sweeper: three independently random implemented Mechs enter the controller's hand and each receives
        // TSC_055e (Mechanical Marvel, Costs (1) less), the set's Mage Mech discount actor.
        private static void SunkenSweeper(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            var candidates = new List<Card>();
            foreach (var card in pool.All)
                if (card.Implemented && card.Type == CardType.MINION && card.IsRace(Race.MECHANICAL) && !card.IsSameCardAs(source.Card))
                    candidates.Add(card);
            if (candidates.Count == 0) return;
            var enchant = Cards.FromId("TSC_055e");
            for (int i = 0; i < 3; i++)
            {
                Card chosen = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
                if (candidates.Count > 1) game.OnRandomHappened(true);
                var entity = Entity.FromCard(controller, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.AddHandPhase(controller, entity);
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, entity);
            }
        }

        // Excavation Specialist: the Dredged physical card receives a direct -1 Cost effect (ApplyEffectTask), which
        // stays with the card when it is later drawn and played.
        private static void ExcavationSpecialist(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = DredgedCard(game, stack);
            if (chosen == null) return;
            new ApplyEffectTask(EntityType.TARGET, Effects.ReduceCost(1)).Process(game, controller, source, chosen, stack);
        }

        // Sequence at which this card most recently entered its controller's hand (latest HandEnteredFact). 0 means
        // no entry is on record, which is the opening-hand case: every later cast/play in the ledger happened while
        // it was held.
        private static long HeldSince(Game game, Controller controller, IEntity source)
        {
            var entry = game.HistoryFacts.Query.HandEntries().LastOrDefault(f => f.EntityId == source.Id && f.ControllerId == controller.Id);
            return entry?.Sequence ?? 0;
        }

        // Completed friendly casts whose cast STARTED after this card entered hand (school 0 = any school, otherwise
        // the printed spell school). Comparing against the Started fact excludes the spell that drew this card:
        // its resolution (and the card's hand entry) precede its Completed fact.
        private static SpellCastFact[] HeldCasts(Game game, Controller controller, IEntity source, int school)
        {
            long since = HeldSince(game, controller, source);
            var casts = game.HistoryFacts.Query.Casts().Where(f => f.ControllerId == controller.Id).ToArray();
            var started = new Dictionary<long, long>();
            foreach (var f in casts)
                if (f.Outcome == HistoryCastOutcome.Started)
                    started[f.CastId] = started.TryGetValue(f.CastId, out long s) ? Math.Min(s, f.Sequence) : f.Sequence;
            return casts.Where(f => f.Outcome == HistoryCastOutcome.Completed &&
                    (f.CasterKind == HistoryCastKind.Player || f.CasterKind == HistoryCastKind.Repeat) &&
                    (school == 0 || f.SpellSchool == school) &&
                    (started.TryGetValue(f.CastId, out long start) ? start > since : f.Sequence > since))
                .OrderBy(f => f.Sequence).ToArray();
        }

        internal static int HeldCastCount(Game game, Controller controller, IEntity source, int school)
            => HeldCasts(game, controller, source, school).Length;

        // FromPlayId is the payment sequence. A summon from an effect has no play, and a
        // countered Naga has a payment and play record but never enters the battlefield.
        internal static int HeldNagaPlays(Game game, Controller controller, IEntity source)
        {
            long since = HeldSince(game, controller, source);
            return game.HistoryFacts.Query.Summons().Count(f => f.ControllerId == controller.Id &&
                f.FromPlayId > since && (f.Races.Contains(Race.NAGA) || f.Races.Contains(Race.ALL)));
        }

        // Commander Sivara: after at least three casts while held, each spell cast while holding enters the hand
        // again as a fresh copy (duplicates for repeated casts). Definitions come from the frozen history rows.
        private static void CommanderSivara(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var casts = HeldCasts(game, controller, source, 0);
            if (casts.Length < 3) return;
            foreach (var cast in casts)
            {
                if (!cast.DefinitionKnown) continue;
                Card definition = cast.Definition.ReadDefinition();
                var copy = Entity.FromCard(controller, definition, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.AddHandPhase(controller, copy);
            }
        }

        // Herald of Shadows: steal 2 Health from the targeted minion (capped at its current Health). The victim loses
        // Health through TID_717e and this minion gains the same amount through TID_717e2 (HealthLossRules pattern).
        private static void HeraldOfShadows(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (HeldCastCount(game, controller, source, 6) <= 0) return;
            if (!(target is Minion victim) || victim.Zone != victim.Controller.BoardZone || victim.IsDead) return;
            int amount = HealthLossRules.StealAmount(victim, 2);
            if (amount <= 0) return;
            var ctx = new EffectContext(game, controller.Id, source.Id, target.Id, stack: stack);
            ctx.GiveBuff(victim.Id, "TID_717e", amount);
            ctx.GiveBuff(source.Id, "TID_717e2", amount);
            HealthLossRules.MarkIfDepleted(victim);
            game.DeathProcessingAndAuraUpdate();
        }

        // Seaweed Strike: 4 damage to the targeted minion (spell damage applies), then +4 Attack this turn on the
        // caster's hero when a Naga was played while holding this.
        private static void SeaweedStrike(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new DamageTask(4, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            if (HeldNagaPlays(game, controller, source) > 0)
                Generic.AddEnchantmentBlock(game, Cards.FromId("TSC_651e"), (IPlayable)source, controller.Hero);
        }

        // Serpent Wig: +1/+2 on the targeted minion, and when a Naga was played while holding this, another Serpent
        // Wig card enters the hand. The fresh card's own hand entry starts a new holding window.
        private static void SerpentWig(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new AddEnchantmentTask("TSC_215e", EntityType.TARGET).Process(game, controller, source, target, stack);
            if (HeldNagaPlays(game, controller, source) > 0)
                new AddCardTo("TSC_215", EntityType.HAND).Process(game, controller, source, target, stack);
        }

        // Naga's Pride: summon two 2/2 Lionfish; when a Naga was played while holding this, the two new tokens each
        // get TSC_947e +1/+1.
        private static void NagasPride(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var before = new HashSet<int>(controller.BoardZone.Interactable.Select(m => m.Id));
            new SummonTask("TSC_947t", 2).Process(game, controller, source, target, stack);
            if (HeldNagaPlays(game, controller, source) <= 0) return;
            var enchant = Cards.FromId("TSC_947e");
            foreach (var token in controller.BoardZone.Interactable.Where(m => m.Card.Id == "TSC_947t" && !before.Contains(m.Id)).ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, token);
        }

        // Physical card behind the latest Dredge answer: stack.Playables holds the chosen offer proxy, whose
        // BoundEntity is the bottom-deck card that DredgeRules.PutOnTop just moved to the top of the deck.
        private static IPlayable DredgedCard(Game game, TaskStack stack)
        {
            var offer = stack?.Playables?.LastOrDefault();
            if (offer == null) return null;
            return game.IdEntityDic.TryGetValue(offer[DiscoverRealRules.BoundEntity], out var chosen) ? chosen : null;
        }

        // Obsidiansmith: +1/+1 to the Dredged minion (TSC_942e) or weapon (the set's weapon +1/+1 actor TSC_943e:
        // +1 Attack and +1 Durability). Spells and other card types are left alone.
        private static void Obsidiansmith(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = DredgedCard(game, stack);
            if (chosen is Weapon)
                Generic.AddEnchantmentBlock(game, Cards.FromId("TSC_943e"), (IPlayable)source, chosen);
            else if (chosen is Minion)
                Generic.AddEnchantmentBlock(game, Cards.FromId("TSC_942e"), (IPlayable)source, chosen);
        }

        // Seafloor Savior: the Dredged minion's Attack and Health are set to this minion's current values through
        // the script-tag driven TSC_083e Lamplight actor.
        private static void SeafloorSavior(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            var chosen = DredgedCard(game, stack);
            if (!(chosen is Minion)) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("TSC_083e"), (IPlayable)source, chosen, me.AttackDamage, me.Health);
        }

        // Swordfish: when the Dredged card is a Pirate, both this weapon and the Pirate get TSC_086e +2 Attack.
        private static void Swordfish(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = DredgedCard(game, stack);
            if (!(chosen is Minion m) || !m.Card.IsRace(Race.PIRATE)) return;
            var enchant = Cards.FromId("TSC_086e");
            Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, chosen);
            Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, (IPlayable)source);
        }

        // K9-0tron: a Dredged 1-Cost minion is removed from the top of the deck and summoned (RecruitTask's
        // RemoveFromZone + SummonBlock handoff); any other card stays on top of the deck.
        private static void K9Otron(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = DredgedCard(game, stack);
            if (!(chosen is Minion m) || m.Cost != 1 || controller.BoardZone.IsFull) return;
            if (Generic.RemoveFromZone.Invoke(controller, m))
                Generic.SummonBlock.Invoke(game, m, -1, (IPlayable)source);
        }

        // Tidelost Burrower: when the Dredged card is a Murloc, summon a fresh 2/2 copy of it (TID_003e2 Revealed);
        // the original stays on top of the deck.
        private static void TidelostBurrower(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = DredgedCard(game, stack);
            if (!(chosen is Minion m) || !m.Card.IsRace(Race.MURLOC) || controller.BoardZone.IsFull) return;
            var copy = (Minion)Entity.FromCard(controller, m.Card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.AddEnchantmentBlock(game, Cards.FromId("TID_003e2"), (IPlayable)source, copy);
            Generic.SummonBlock(game, copy, -1, (IPlayable)source);
        }

        // Murkwater Scribe: the next spell played costs (1) less (one-use controller cost rule).
        private static void MurkwaterScribe(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var actor = Enchantment.GetInstance(controller, (IPlayable)source, controller, Cards.FromId("TSC_823e"));
            CostRules.AddNextCardRule(controller, cardType: CardType.SPELL, enchantmentId: actor.Id, reduction: 1);
        }

        // Swiftscale Trickster: the next spell played this turn costs (0); the rule expires with the turn.
        private static void SwiftscaleTrickster(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var actor = Enchantment.GetInstance(controller, (IPlayable)source, controller, Cards.FromId("TSC_936e"));
            CostRules.AddNextCardRule(controller, cardType: CardType.SPELL, setCost: 0, expiryTurn: game.Turn, enchantmentId: actor.Id);
        }

        // Mana actually paid for completed player spell plays this game (all schools, or Holy = 5 only). Payments are
        // joined to their play through RelatedPlayId, the same shape as YshaarjTitanBane's minion-spend counter.
        private static int ManaSpentOnSpells(IPlayable source, bool holyOnly)
        {
            var query = source.Game.HistoryFacts.Query;
            var plays = query.Plays()
                .Where(f => f.ControllerId == source.Controller.Id && f.CardType == CardType.SPELL && (!holyOnly || f.SpellSchool == 5))
                .Select(f => f.PlayId).ToHashSet();
            return query.Payments()
                .Where(f => f.ControllerId == source.Controller.Id && plays.Contains(f.RelatedPlayId))
                .Sum(f => f.Mana);
        }

        // Raj Naz'jan: after a friendly spell resolves, deal damage equal to its committed modified Cost to the enemy
        // hero. TAG_LAST_KNOWN_COST_IN_HAND is the cost sampled at play time (the ChaosSupplicant cost pattern).
        private static void RajNazjan(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || me.IsSilenced) return;
            if (!(target is Spell)) return;
            int cost = Math.Max(0, target[GameTag.TAG_LAST_KNOWN_COST_IN_HAND]);
            if (cost > 0) new DamageTask(cost, EntityType.OP_HERO).Process(game, controller, source, null, stack);
        }

        // Chum Bucket: every Murloc in the controller's hand gets TSC_957e +1/+1 once, then once more for each Murloc
        // the controller has on the battlefield.
        private static void ChumBucket(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var murlocs = controller.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.MURLOC)).ToArray();
            if (murlocs.Length == 0) return;
            int repeats = 1 + controller.BoardZone.CountInteractable(m => m.IsRace(Race.MURLOC));
            var enchant = Cards.FromId("TSC_957e");
            for (int i = 0; i < repeats; i++)
                foreach (var murloc in murlocs)
                    Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, murloc);
        }

        // Submerged Spacerock: two random Temporary Arcane (school 1) Mage spells. The pool is walked through
        // All/Members so the same filter works in legacy and new random-pool modes (WildWhizbangBatch's pattern).
        private static void SubmergedSpacerock(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            var all = pool.All;
            var members = pool.Members;
            var candidates = new List<Card>();
            for (int i = 0; i < all.Count; i++)
            {
                Card card = all[i];
                if (!card.Implemented || card.Type != CardType.SPELL || card[GameTag.SPELL_SCHOOL] != 1) continue;
                if (!members[i].Classes.Contains("MAGE")) continue;
                if (card.IsSameCardAs(source.Card)) continue;
                candidates.Add(card);
            }
            AddTemporaryRandom(game, controller, source, candidates, 2);
        }

        // Adds up to count independently random cards from pool to the controller's hand, each marked Temporary.
        private static void AddTemporaryRandom(Game game, Controller controller, IEntity source, List<Card> pool, int count)
        {
            if (pool == null || pool.Count == 0) return;
            for (int i = 0; i < count; i++)
            {
                Card card = pool.Count == 1 ? pool[0] : pool[game.Random.Next(pool.Count)];
                if (pool.Count > 1) game.OnRandomHappened(true);
                var entity = Entity.FromCard(controller, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                TemporaryRules.Make(entity);
                Generic.AddHandPhase(controller, entity);
            }
        }

        // Jackpot!: two independently random spells that belong to classes other than the controller's (neutral and
        // own/multi-class cards that list the controller's class are excluded via the pool member class list).
        private static void Jackpot(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            string own = OfflineCardPools.ClassName(controller.HeroClass);
            var all = pool.All;
            var members = pool.Members;
            var candidates = new List<Card>();
            for (int i = 0; i < all.Count; i++)
            {
                Card card = all[i];
                if (!card.Implemented || card.Type != CardType.SPELL || card.Cost < 5) continue;
                var member = members[i];
                if (member.Classes.Contains("NEUTRAL") || member.Classes.Contains(own)) continue;
                if (card.IsSameCardAs(source.Card)) continue;
                candidates.Add(card);
            }
            if (candidates.Count == 0) return;
            for (int i = 0; i < 2; i++)
            {
                Card card = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
                if (candidates.Count > 1) game.OnRandomHappened(true);
                var entity = Entity.FromCard(controller, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.AddHandPhase(controller, entity);
            }
        }

        // Stormcoil Mothership: summon two independently random Mechs that cost (3) or less from the Summon pool,
        // never the Mothership itself. Each enters through the shared SummonTask.
        private static void StormcoilMothership(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Summon, source, controller);
            var eligible = new List<Card>();
            foreach (var card in pool.All)
                if (card.Implemented && card.Type == CardType.MINION && card.Cost <= 3 && card.IsRace(Race.MECHANICAL))
                    eligible.Add(card);
            var candidates = pool.WithoutSource(eligible, source);
            for (int i = 0; i < 2 && !controller.BoardZone.IsFull && candidates.Count > 0; i++)
            {
                Card chosen = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
                if (candidates.Count > 1) game.OnRandomHappened(true);
                new SummonTask(card: chosen).Process(game, controller, source, null, stack);
            }
        }

        // Clash of the Colossals: one random Colossal minion (printed Colossal tag 2247, declared appendages) enters
        // both players' hands; the controller's copy receives the official TID_715e "Costs (2) less" actor.
        private static void ClashOfTheColossals(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            var candidates = new List<Card>();
            foreach (var card in pool.All)
            {
                if (!card.Implemented || card.Type != CardType.MINION || card[(GameTag)2247] != 1) continue;
                if (card.ColossalAppendageIds == null || card.ColossalAppendageIds.Count == 0) continue;
                if (card.IsSameCardAs(source.Card)) continue;
                candidates.Add(card);
            }
            if (candidates.Count == 0) return;
            Card chosen = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
            if (candidates.Count > 1) game.OnRandomHappened(true);
            var mine = Entity.FromCard(controller, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            var theirs = Entity.FromCard(controller.Opponent, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.AddHandPhase(controller, mine);
            Generic.AddHandPhase(controller.Opponent, theirs);
            Generic.AddEnchantmentBlock(game, Cards.FromId("TID_715e"), (IPlayable)source, mine);
        }

        // Moves a battlefield minion to position 0 (the bottom) of destination's deck. Mirrors MoveToDeck/Generic's
        // board-to-deck handoff: remove from the board zone, Reset, transfer ownership, then insert at the bottom.
        private static void PutMinionOnBottomOfDeck(Game game, Controller destination, Minion minion)
        {
            if (destination.DeckZone.IsFull) return;
            var removed = minion.Zone?.Remove(minion) ?? minion;
            removed.Reset();
            if (removed.Controller != destination)
            {
                removed.Controller = destination;
                removed[GameTag.CONTROLLER] = destination.PlayerId;
            }
            if (game.History)
            {
                removed[GameTag.ZONE_POSITION] = 0;
                game.PowerHistory.Add(PowerHistoryBuilder.TagChange(removed.Id, GameTag.ZONE_POSITION, 0));
                game.PowerHistory.Add(PowerHistoryBuilder.HideEntity(removed.Id, Zone.DECK));
            }
            removed[GameTag.ZONE] = (int)Zone.DECK;
            destination.DeckZone.Add(removed, 0);
        }

        // Drown: put the targeted enemy minion on the bottom of the caster's deck.
        private static void Drown(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target is Minion m && m.Zone == controller.Opponent.BoardZone && m.Controller == controller.Opponent)
                PutMinionOnBottomOfDeck(game, controller, m);
        }

        // Bootstrap Sunkeneer (Combo): put the targeted enemy minion on the bottom of its owner's (the opponent's) deck.
        private static void BootstrapSunkeneer(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target is Minion m && m.Zone == controller.Opponent.BoardZone && m.Controller == controller.Opponent)
                PutMinionOnBottomOfDeck(game, controller.Opponent, m);
        }

        // Wayward Sage (Outcast): the left-most and right-most cards left in hand each get TSC_217e "Costs (1) less".
        // A single card is both left-most and right-most and receives the reduction twice.
        private static void WaywardSage(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!OutcastRules.PlayedFromEdge((IPlayable)source)) return;
            var hand = controller.HandZone.OrderBy(p => p.ZonePosition).ToArray();
            if (hand.Length == 0) return;
            var enchant = Cards.FromId("TSC_217e");
            Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, hand[0]);
            Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, hand[hand.Length - 1]);
        }

        // Seafloor Gateway: every Mech in the controller's hand (including a Mech just drawn by the first step)
        // receives the official TSC_055e "Costs (1) less" actor.
        private static void SeafloorGateway(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var enchant = Cards.FromId("TSC_055e");
            foreach (var mech in controller.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.MECHANICAL)).ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, mech);
        }

        // Coral Keeper: one 3/3 Coral Elemental per distinct spell school the controller has completed a cast with
        // this game (Player or Repeat casts, like the Holy-spell cost counter). School 0 (no school) never counts.
        private static void CoralKeeper(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int schools = game.HistoryFacts.Query.Casts()
                .Where(f => f.ControllerId == controller.Id && f.Outcome == HistoryCastOutcome.Completed &&
                    (f.CasterKind == HistoryCastKind.Player || f.CasterKind == HistoryCastKind.Repeat) && f.SpellSchool != 0)
                .Select(f => f.SpellSchool).Distinct().Count();
            if (schools <= 0) return;
            new SummonTask("TSC_648t", schools).Process(game, controller, source, target, stack);
        }

        // Green-Thumb Gardener: refresh Mana equal to the highest current Cost among spells in the controller's hand.
        private static void GreenThumbGardener(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int highest = controller.HandZone.Where(p => p.Card.Type == CardType.SPELL)
                .Select(p => Math.Max(0, p.Cost)).DefaultIfEmpty(0).Max();
            if (highest <= 0) return;
            new EffectContext(game, controller.Id, source.Id, target?.Id, stack: stack).RefreshMana(highest);
        }

        // TSC_943: TSC_943e (+1 Attack, +1 Durability) to every weapon in the controller's hand, deck and battlefield
        // (the equipped weapon on the hero).
        private static void BuffAllWeapons(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var enchant = Cards.FromId("TSC_943e");
            if (controller.Hero.Weapon != null) Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, controller.Hero.Weapon);
            foreach (var w in controller.HandZone.OfType<Weapon>().ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, w);
            foreach (var w in controller.DeckZone.OfType<Weapon>().ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, w);
        }

        // Abyssal Depths: draw the two lowest-Cost minions in the controller's deck, lowest first. Ties are drawn in
        // deck order (bottom to top); non-minions and higher-Cost minions stay in the deck.
        private static void AbyssalDepths(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var remaining = controller.DeckZone.OfType<Minion>().ToList();
            for (int i = 0; i < 2 && remaining.Count > 0; i++)
            {
                Minion lowest = remaining[0];
                for (int j = 1; j < remaining.Count; j++)
                    if (remaining[j].Cost < lowest.Cost) lowest = remaining[j];
                remaining.Remove(lowest);
                Generic.Draw(controller, lowest);
            }
        }

        // Rock Bottom: after the Dredge choice is put on top, summon one more Coldlight Lurker when the chosen
        // card is a Murloc.
        private static void RockBottomSecondMurloc(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var offer = stack?.Playables?.LastOrDefault();
            if (offer == null) return;
            if (!game.IdEntityDic.TryGetValue(offer[DiscoverRealRules.BoundEntity], out var chosen)) return;
            if (chosen.Card.IsRace(Race.MURLOC))
                new SummonTask("TSC_925t").Process(game, controller, source, target, stack);
        }

        // Bottom of the deck is DeckZone index 0; a full deck skips the insertion. The token is a fresh entity
        // whose displayed creator is the card that put it there.
        private static void PutOnBottom(Game game, Controller controller, IEntity source, string cardId)
        {
            if (controller.DeckZone.IsFull) return;
            controller.DeckZone.AddGenerated(Cards.FromId(cardId), source, position: 0, reveal: true);
        }

        // Sunken Scavenger: every other friendly Murloc in hand, deck and battlefield gets TSC_039te +1/+1.
        private static void BuffOtherMurlocsEverywhere(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var enchant = Cards.FromId("TSC_039te");
            foreach (var m in controller.BoardZone.Interactable.Where(m => !ReferenceEquals(m, source) && m.IsRace(Race.MURLOC)).ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, m);
            foreach (var m in controller.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.MURLOC)).ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, m);
            foreach (var m in controller.DeckZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.MURLOC)).ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, m);
        }

        // Azsharan Gardens: +1/+1 to every minion in the controller's hand, then Sunken Gardens goes on the bottom.
        private static void AzsharanGardens(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var enchant = Cards.FromId("TSC_927e");
            foreach (var m in controller.HandZone.OfType<Minion>().ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, m);
            PutOnBottom(game, controller, source, "TSC_927t");
        }

        // Sunken Gardens: +1/+1 to every friendly minion in hand, deck and on the battlefield.
        private static void SunkenGardens(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var enchant = Cards.FromId("TSC_927e");
            foreach (var m in controller.BoardZone.Interactable)
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, m);
            foreach (var m in controller.HandZone.OfType<Minion>().ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, m);
            foreach (var m in controller.DeckZone.OfType<Minion>().ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, m);
        }

        // Trench Surveyor: after DredgeRules.PutOnTop the chosen physical card sits on top of the deck. Draw it
        // only when it is a Mech; otherwise it stays on top. An empty deck offers nothing.
        private static void DredgeDrawIfMech(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var offer = stack?.Playables?.LastOrDefault();
            if (offer == null) return;
            if (!game.IdEntityDic.TryGetValue(offer[DiscoverRealRules.BoundEntity], out var chosen)) return;
            if (chosen.Zone != controller.DeckZone) return;
            if (chosen.Card.Type == CardType.MINION && chosen.Card.IsRace(Race.MECHANICAL))
                new DrawTask(1).Process(game, controller, source, target, stack);
        }

        // Topple the Idol: the chosen card's current Cost is dealt to every minion on both sides. The damage is not
        // spell damage; a zero-Cost choice deals nothing.
        private static void ToppleTheIdol(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var offer = stack?.Playables?.LastOrDefault();
            if (offer == null) return;
            if (!game.IdEntityDic.TryGetValue(offer[DiscoverRealRules.BoundEntity], out var chosen)) return;
            int cost = Math.Max(0, chosen.Cost);
            if (cost > 0) new DamageTask(cost, EntityType.ALLMINIONS).Process(game, controller, source, target, stack);
        }

        // Spirit of the Tides: at the end of the controller's turn, gain TID_000e +1/+2 when any Mana is unspent.
        private static void SpiritOfTheTides(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.RemainingMana <= 0) return;
            if (!(source is Minion me) || me.Zone != controller.BoardZone) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("TID_000e"), (IPlayable)source, me);
        }

        // Snapdragon: every Battlecry minion in the controller's deck gets TID_710e +1/+1.
        private static void BuffBattlecryMinionsInDeck(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var enchant = Cards.FromId("TID_710e");
            foreach (var m in controller.DeckZone.OfType<Minion>().Where(m => m.Card[GameTag.BATTLECRY] == 1).ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, m);
        }

        // Forged in Flame: destroy the equipped weapon, then draw cards equal to its Attack before the weapon was
        // destroyed. Death processing runs right after the destruction so a weapon Deathrattle resolves before the
        // draws (a broken Azsharan Trident puts its Sunken Trident on the bottom first).
        private static void ForgedInFlame(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var weapon = controller.Hero.Weapon;
            if (weapon == null || weapon.ToBeDestroyed) return;
            int attack = Math.Max(0, weapon.AttackDamage);
            new DestroyTask(EntityType.WEAPON, true).Process(game, controller, source, target, stack);
            if (attack > 0) new DrawTask(attack).Process(game, controller, source, target, stack);
        }

        // Priestess Valishj: refresh one used Mana Crystal per completed player spell cast this turn.
        private static void RefreshManaForSpellsThisTurn(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int count = game.HistoryFacts.Query.PlayerCastsThisTurn(controller.Id).Count();
            if (count > 0) new EffectContext(game, controller.Id, source.Id, target?.Id, stack: stack).RefreshMana(count);
        }

        // Queensguard: one TSC_213e +1/+1 per completed player spell cast this turn.
        private static void Queensguard(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int count = game.HistoryFacts.Query.PlayerCastsThisTurn(controller.Id).Count();
            if (count <= 0 || !(source is Minion me) || me.Zone != controller.BoardZone) return;
            var enchant = Cards.FromId("TSC_213e");
            for (int i = 0; i < count; i++)
                Generic.AddEnchantmentBlock(game, enchant, me, me);
        }

        // All Murlocs in the dying Voidgill's controller's hand receive the official TSC_614e +1/+1. The dying
        // Murloc itself is on the board, so only hand Murlocs are touched.
        private static void BuffHandMurlocs(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            foreach (var murloc in controller.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.MURLOC)).ToArray())
                Generic.AddEnchantmentBlock(game, Cards.FromId("TSC_614e"), (IPlayable)source, murloc);
        }

        // "If you control a Mech, summon two 2/1 Mechafish." The controller's own board is checked at resolution
        // (any friendly Mech, including one summoned earlier in the same Battlecry chain); the two tokens enter
        // through the shared SummonTask.
        private static void SeascoutOperator(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!controller.BoardZone.AnyInteractable(m => m.IsRace(Race.MECHANICAL) && !m.ToBeDestroyed)) return;
            new SummonTask("TSC_646t", 2).Process(game, controller, source, target, stack);
        }

        // Gives one uniformly chosen Mech in the controller's hand the official TSC_632e +1/+1. No Mech in hand
        // leaves the Battlecry without effect; several Mechs consume one game RNG draw.
        private static void BuffRandomMechInHand(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var mechs = controller.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.MECHANICAL)).ToArray();
            if (mechs.Length == 0) return;
            Minion chosen = mechs.Length == 1 ? mechs[0] : mechs[game.Random.Next(mechs.Length)];
            if (mechs.Length > 1) game.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(game, Cards.FromId("TSC_632e"), (IPlayable)source, chosen);
        }

        private static void Require(Card card, string id, CardType type, int cost, int atk, int health,
            CardClass cardClass, Rarity rarity)
        {
            if (card.Id != id || card.Type != type || card.Cost != cost ||
                card.Class != cardClass || card.Rarity != rarity || (int)card.Set != 1658 ||
                (type == CardType.MINION && (card.ATK != atk || card.Health != health)))
                throw new InvalidOperationException("Unexpected printed card: " + id);
        }

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        private static void RequireEnchant(Card card, string id, CardClass cardClass, string name)
        {
            if (card.Id != id || card.Type != CardType.ENCHANTMENT || card.Class != cardClass || card.Name != name ||
                card.Rarity != Rarity.INVALID || (int)card.Set != 1658 || card.Collectible)
                throw new InvalidOperationException("Unexpected printed enchantment: " + id);
        }
    }
}
