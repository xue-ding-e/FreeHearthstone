using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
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
    /// ISLAND_VACATION (Perils in Paradise, set 1905) batch: collectible VAC_/WORK_ cards that were still missing
    /// executable scripts, together with the tokens and enchantments they create. Every effect is built on an
    /// existing shared engine primitive (Battlecry / Deathrattle tasks, after-play and turn-end triggers, adaptive
    /// cost auras and the printed keyword tags). Registered by <see cref="WildModules"/> as Wild effect modules and
    /// kept out of the frozen legacy random pools. Runtime proofs: tests/engine-proof/IslandBatchProof.cs.
    /// </summary>
    internal static class WildIslandBatch
    {
        private const int SetId = 1905;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            void Ready(Card card)
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
            }
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card => { Ready(card); configure?.Invoke(card); });
            }

            // ================================================================ Simple Battlecry / Deathrattle bodies

            // [VAC_940] Party Fiend — 1-mana 1/1 Warlock Common Demon:
            // Battlecry: Summon two 1/1 Felbeasts. Deal 3 damage to your hero.
            Add(107797, "VAC_940", card =>
            {
                Require(card, "VAC_940", CardType.MINION, 1, 1, 1, CardClass.WARLOCK, Rarity.COMMON);
                Require(card.IsRace(Race.DEMON) && card[GameTag.BATTLECRY] == 1, "VAC_940", "Demon Battlecry");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(new SummonTask("VAC_940t", 2), new DamageTask(3, EntityType.HERO))
                };
            });
            // [VAC_940t] Felbeast — 1-mana 1/1 Warlock Demon token.
            Add(107798, "VAC_940t", card =>
            {
                Require(card, "VAC_940t", CardType.MINION, 1, 1, 1, CardClass.WARLOCK, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.DEMON), "VAC_940t", "non-collectible Demon token");
                card.Power = new Power();
            });

            // [VAC_934] Beached Whale — 7-mana 4/20 Neutral Common Beast with Taunt (printed):
            // Battlecry: Deal 10 damage to this minion.
            Add(106714, "VAC_934", card =>
            {
                Require(card, "VAC_934", CardType.MINION, 7, 4, 20, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.BEAST) && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1,
                    "VAC_934", "Taunt Beast Battlecry");
                card.Power = new Power { PowerTask = new DamageTask(10, EntityType.SOURCE) };
            });

            // [VAC_514] Dreadhound Handler — 2-mana 2/2 Death Knight Common Pirate with Rush (printed):
            // Deathrattle: Summon a 1/1 Dreadhound with Reborn (VAC_514t carries the printed Reborn tag).
            Add(105855, "VAC_514", card =>
            {
                Require(card, "VAC_514", CardType.MINION, 2, 2, 2, CardClass.DEATHKNIGHT, Rarity.COMMON);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.RUSH] == 1 && card.Deathrattle,
                    "VAC_514", "Rush Pirate Deathrattle");
                card.Power = new Power { DeathrattleTask = new SummonTask("VAC_514t") };
            });
            // [VAC_514t] Dreadhound — 1-mana 1/1 Death Knight Undead token with Reborn (printed tag).
            Add(111484, "VAC_514t", card =>
            {
                Require(card, "VAC_514t", CardType.MINION, 1, 1, 1, CardClass.DEATHKNIGHT, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.REBORN] == 1,
                    "VAC_514t", "non-collectible Reborn Undead token");
                card.Power = new Power();
            });

            // [VAC_412] Catch of the Day — 1-mana 3/3 Hunter Common Beast with Rush (printed):
            // Battlecry: Summon a 2/1 Worm (VAC_412t) for your opponent.
            Add(106636, "VAC_412", card =>
            {
                Require(card, "VAC_412", CardType.MINION, 1, 3, 3, CardClass.HUNTER, Rarity.COMMON);
                Require(card.IsRace(Race.BEAST) && card[GameTag.RUSH] == 1 && card[GameTag.BATTLECRY] == 1,
                    "VAC_412", "Rush Beast Battlecry");
                card.Power = new Power { PowerTask = new SummonOpTask("VAC_412t") };
            });
            // [VAC_412t] Delicious Worm — 1-mana 2/1 Hunter Beast token.
            Add(109325, "VAC_412t", card =>
            {
                Require(card, "VAC_412t", CardType.MINION, 1, 2, 1, CardClass.HUNTER, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.BEAST), "VAC_412t", "non-collectible Beast token");
                card.Power = new Power();
            });

            // [VAC_947] Wave Pool Thrasher — 4-mana 4/5 Neutral Common Elemental:
            // Battlecry: Give all other minions -1/-1 (VAC_947e1). Deathrattle: Give all other minions +1/+1 (VAC_947e2).
            // ALLMINIONS_NOSOURCE resolves to every other minion on both sides at that moment.
            Add(107824, "VAC_947", card =>
            {
                Require(card, "VAC_947", CardType.MINION, 4, 4, 5, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL) && card.Deathrattle && card[GameTag.BATTLECRY] == 1,
                    "VAC_947", "Elemental Battlecry Deathrattle");
                card.Power = new Power
                {
                    PowerTask = new AddEnchantmentTask("VAC_947e1", EntityType.ALLMINIONS_NOSOURCE),
                    DeathrattleTask = new AddEnchantmentTask("VAC_947e2", EntityType.ALLMINIONS_NOSOURCE)
                };
            });
            // [VAC_947e1] Low Tide — -1/-1.
            Add(107825, "VAC_947e1", card =>
            {
                RequireEnchant(card, "VAC_947e1", CardClass.NEUTRAL, "Low Tide");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(-1), Effects.Health_N(-1)) };
            });
            // [VAC_947e2] High Tide — +1/+1.
            Add(107826, "VAC_947e2", card =>
            {
                RequireEnchant(card, "VAC_947e2", CardClass.NEUTRAL, "High Tide");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [VAC_943] Sacrificial Imp — 3-mana 1/6 Warlock Rare Demon:
            // Deathrattle: If it's your turn, summon a 6/6 Imp with Taunt (VAC_943t).
            Add(107813, "VAC_943", card =>
            {
                Require(card, "VAC_943", CardType.MINION, 3, 1, 6, CardClass.WARLOCK, Rarity.RARE);
                Require(card.IsRace(Race.DEMON) && card.Deathrattle, "VAC_943", "Demon Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(SacrificialImp) };
            });
            // [VAC_943t] Monstrous Imp — 6-mana 6/6 Warlock Demon token with Taunt (printed).
            Add(107814, "VAC_943t", card =>
            {
                Require(card, "VAC_943t", CardType.MINION, 6, 6, 6, CardClass.WARLOCK, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.DEMON) && card[GameTag.TAUNT] == 1,
                    "VAC_943t", "non-collectible Taunt Demon token");
                card.Power = new Power();
            });

            // ================================================================ Triggered draw / hand buffs

            // [VAC_413] Ranger Gilly — 5-mana 4/6 Hunter Legendary:
            // At the end of your turn, get a 2/3 Island Crocolisk (VAC_413t).
            // Deathrattle: Give all minions in your hand +2/+3 (VAC_413e3).
            Add(106638, "VAC_413", card =>
            {
                Require(card, "VAC_413", CardType.MINION, 5, 4, 6, CardClass.HUNTER, Rarity.LEGENDARY);
                Require(card[GameTag.TRIGGER_VISUAL] == 1 && card.Deathrattle, "VAC_413", "trigger Deathrattle body");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new AddCardTo("VAC_413t", EntityType.HAND)
                    },
                    DeathrattleTask = ComplexTask.Create(
                        new IncludeTask(EntityType.HAND),
                        new FilterStackTask(SelfCondition.IsMinion),
                        new AddEnchantmentTask("VAC_413e3", EntityType.STACK))
                };
            });
            // [VAC_413t] Island Crocolisk — 2-mana 2/3 Hunter Beast token.
            Add(113343, "VAC_413t", card =>
            {
                Require(card, "VAC_413t", CardType.MINION, 2, 2, 3, CardClass.HUNTER, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.BEAST), "VAC_413t", "non-collectible Beast token");
                card.Power = new Power();
            });
            // [VAC_413e3] Toothy — +2/+3.
            Add(111676, "VAC_413e3", card =>
            {
                RequireEnchant(card, "VAC_413e3", CardClass.HUNTER, "Toothy");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(3)) };
            });

            // [VAC_917] Grillmaster — 4-mana 3/4 Paladin Common:
            // Battlecry: Draw your lowest Cost card. Deathrattle: Draw your highest Cost card.
            // Ties keep the first card in deck order; an empty deck consumes no draw.
            Add(106435, "VAC_917", card =>
            {
                Require(card, "VAC_917", CardType.MINION, 4, 3, 4, CardClass.PALADIN, Rarity.COMMON);
                Require(card.Deathrattle && card[GameTag.BATTLECRY] == 1, "VAC_917", "Battlecry Deathrattle body");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) => DrawExtremeCostCard(g, c, highest: false)),
                    DeathrattleTask = new CustomTask((g, c, s, t, stack) => DrawExtremeCostCard(g, c, highest: true))
                };
            });

            // ================================================================ Paladin spells and Auras

            // [VAC_915] Power Spike — 6-mana Paladin Common Holy spell:
            // Deal $4 damage. Give a random friendly minion +4/+4 (VAC_915e).
            // Damage resolves first; the random friendly minion is chosen among the survivors.
            Add(106432, "VAC_915", card =>
            {
                Require(card, "VAC_915", CardType.SPELL, 6, 0, 0, CardClass.PALADIN, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 5, "VAC_915", "Holy spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(PowerSpike) };
            });
            // [VAC_915e] Power Spike — +4/+4.
            Add(107921, "VAC_915e", card =>
            {
                RequireEnchant(card, "VAC_915e", CardClass.PALADIN, "Power Spike");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(4)) };
            });

            // [VAC_414] Hot Coals — 3-mana Priest Common Fire spell:
            // Deal $2 damage to all enemies. If your hero took damage this turn, deal $1 more.
            Add(106640, "VAC_414", card =>
            {
                Require(card, "VAC_414", CardType.SPELL, 3, 0, 0, CardClass.PRIEST, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 2, "VAC_414", "Fire spell");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(SelfCondition.IsMyHeroDamagedThisTurn,
                        new DamageTask(3, EntityType.ENEMIES, spellDmg: true),
                        new DamageTask(2, EntityType.ENEMIES, spellDmg: true))
                };
            });

            // [VAC_950] Bouldering Buddy — 7-mana 6/7 Druid Common Elemental with Rush and Taunt (printed):
            // Costs (1) if you have at least 10 Mana Crystals.
            Add(107892, "VAC_950", card =>
            {
                Require(card, "VAC_950", CardType.MINION, 7, 6, 7, CardClass.DRUID, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.RUSH] == 1 && card[GameTag.TAUNT] == 1,
                    "VAC_950", "Rush Taunt Elemental");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => 1, EffectOperator.SET,
                        new SelfCondition(p => p.Controller.BaseMana >= 10))
                };
            });

            // [VAC_429] Snow Shredder — 4-mana 4/4 Death Knight Rare Undead:
            // Costs (1) if a character is Frozen (any minion on either side or either hero).
            Add(107790, "VAC_429", card =>
            {
                Require(card, "VAC_429", CardType.MINION, 4, 4, 4, CardClass.DEATHKNIGHT, Rarity.RARE);
                Require(card.IsRace(Race.UNDEAD), "VAC_429", "Undead body");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => 1, EffectOperator.SET, new SelfCondition(p => AnyCharacterFrozen(p.Game)))
                };
            });

            // ================================================================ Warrior and Death Knight tools

            // [WORK_010] Travel Security — 6-mana 2/2 Death Knight Common Undead with Taunt (printed):
            // Deathrattle: Summon a random 8-Cost minion.
            Add(110762, "WORK_010", card =>
            {
                Require(card, "WORK_010", CardType.MINION, 6, 2, 2, CardClass.DEATHKNIGHT, Rarity.COMMON);
                Require(card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1 && card.Deathrattle,
                    "WORK_010", "Taunt Undead Deathrattle");
                card.Power = new Power { DeathrattleTask = ComplexTask.SummonRandomMinion(GameTag.COST, 8) };
            });

            // [WORK_032] Job Shadower — 3-mana 4/3 Priest Common Undead:
            // Battlecry: If your hero took damage this turn, summon a copy of this.
            Add(110850, "WORK_032", card =>
            {
                Require(card, "WORK_032", CardType.MINION, 3, 4, 3, CardClass.PRIEST, Rarity.COMMON);
                Require(card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "WORK_032", "Undead Battlecry");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(SelfCondition.IsMyHeroDamagedThisTurn,
                        new SummonCopyTask(EntityType.SOURCE))
                };
            });

            // [WORK_028] Eternal Layover — 4-mana Death Knight Rare spell:
            // Give ALL minions Reborn, then destroy all minions. Every living minion on both sides gets a fresh
            // Reborn (HAS_BEEN_REBORN reset), then the shared DestroyTask + death processing resolves the resummons.
            Add(112372, "WORK_028", card =>
            {
                Require(card, "WORK_028", CardType.SPELL, 4, 0, 0, CardClass.DEATHKNIGHT, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(EternalLayover) };
            });

            // [WORK_022] Punch Card — 3-mana Warrior Rare spell:
            // Give your hero +3 Attack and "Also damages adjacent minions" this turn.
            // The printed WORK_022e one-turn enchant grants both the +3 Attack and the shared CombatRules.Cleave flag.
            Add(110783, "WORK_022", card =>
            {
                Require(card, "WORK_022", CardType.SPELL, 3, 0, 0, CardClass.WARRIOR, Rarity.RARE);
                card.Power = new Power { PowerTask = new AddEnchantmentTask("WORK_022e", EntityType.HERO) };
            });
            // [WORK_022e] Punched In — +3 Attack this turn; hero attacks also damage adjacent minions.
            Add(110784, "WORK_022e", card =>
            {
                RequireEnchant(card, "WORK_022e", CardClass.WARRIOR, "Punched In");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(3), new Effect(CombatRules.Cleave, EffectOperator.SET, 1))
                    {
                        IsOneTurnEffect = true
                    }
                };
            });

            // ================================================================ Priest and Paladin utility

            // [WORK_003] Vacation Planning — 4-mana Paladin Common spell:
            // Restore #4 Health. Summon 3 Silver Hand Recruits (CS2_101t). Draw 2 cards.
            Add(110753, "WORK_003", card =>
            {
                Require(card, "WORK_003", CardType.SPELL, 4, 0, 0, CardClass.PALADIN, Rarity.COMMON);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(new HealTask(4, EntityType.TARGET), new SummonTask("CS2_101t", 3),
                        new DrawTask(2))
                };
            });

            // [WORK_031] Envoy of Prosperity — 2-mana 4/4 Priest Rare:
            // Battlecry: Put the highest Cost card in your hand on top of your deck.
            // Ties keep the left-most hand card; an empty hand does nothing.
            Add(110849, "WORK_031", card =>
            {
                Require(card, "WORK_031", CardType.MINION, 2, 4, 4, CardClass.PRIEST, Rarity.RARE);
                Require(card[GameTag.BATTLECRY] == 1 && card.Deathrattle == false, "WORK_031", "Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(EnvoyOfProsperity) };
            });

            // ================================================================ Demon Hunter attack triggers

            // [VAC_930] All Terrain Voidhound — 7-mana 5/8 Demon Hunter Common Demon:
            // Whenever this attacks, give your hero +5 Attack this turn (VAC_930e).
            Add(106615, "VAC_930", card =>
            {
                Require(card, "VAC_930", CardType.MINION, 7, 5, 8, CardClass.DEMONHUNTER, Rarity.COMMON);
                Require(card.IsRace(Race.DEMON) && card[GameTag.TRIGGER_VISUAL] == 1, "VAC_930", "Demon trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new AddEnchantmentTask("VAC_930e", EntityType.HERO)
                    }
                };
            });
            // [VAC_930e] Off Road — +5 Attack this turn.
            Add(115883, "VAC_930e", card =>
            {
                RequireEnchant(card, "VAC_930e", CardClass.DEMONHUNTER, "Off Road");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(5)) { IsOneTurnEffect = true } };
            });

            // [VAC_927] Adrenaline Fiend — 2-mana 2/2 Demon Hunter Common Demon:
            // After a friendly Pirate attacks, give your hero +1 Attack this turn (VAC_927e).
            Add(106584, "VAC_927", card =>
            {
                Require(card, "VAC_927", CardType.MINION, 2, 2, 2, CardClass.DEMONHUNTER, Rarity.COMMON);
                Require(card.IsRace(Race.DEMON) && card[GameTag.TRIGGER_VISUAL] == 1, "VAC_927", "Demon trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        Condition = SelfCondition.IsRace(Race.PIRATE),
                        SingleTask = new AddEnchantmentTask("VAC_927e", EntityType.HERO)
                    }
                };
            });
            // [VAC_927e] Adrenaline — +1 Attack this turn.
            Add(109441, "VAC_927e", card =>
            {
                RequireEnchant(card, "VAC_927e", CardClass.DEMONHUNTER, "Adrenaline");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) { IsOneTurnEffect = true } };
            });

            // ================================================================ Death Knight Reborn support

            // [VAC_436] Brittlebone Buccaneer — 2-mana 1/4 Death Knight Rare Undead:
            // Whenever you play a Deathrattle minion, give it Reborn.
            // AFTER_PLAY_MINION hands the played minion as TARGET; only friendly Deathrattle minions still on the
            // board receive a fresh Reborn (HAS_BEEN_REBORN reset).
            Add(107920, "VAC_436", card =>
            {
                Require(card, "VAC_436", CardType.MINION, 2, 1, 4, CardClass.DEATHKNIGHT, Rarity.RARE);
                Require(card.IsRace(Race.UNDEAD) && card[GameTag.TRIGGER_VISUAL] == 1, "VAC_436", "Undead trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card.Deathrattle),
                        SingleTask = new CustomTask(GivePlayedMinionReborn)
                    }
                };
            });

            // ================================================================ Mana, spells and hand cost effects

            // [VAC_508] Trail Mix — 2-mana Druid Common spell: Gain 2 Mana Crystals next turn only.
            // TemporaryRules.NextTurnMana books next-turn-only temporary Mana; ControllerStart grants it at the start
            // of the controller's next turn and TemporaryMana clears after that turn.
            Add(105795, "VAC_508", card =>
            {
                Require(card, "VAC_508", CardType.SPELL, 2, 0, 0, CardClass.DRUID, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        TemporaryRules.NextTurnMana(c);
                        TemporaryRules.NextTurnMana(c);
                    })
                };
            });

            // [VAC_949] New Heights — 3-mana Druid Epic spell:
            // Increase your maximum Mana by 3 and gain an empty Mana Crystal.
            Add(107891, "VAC_949", card =>
            {
                Require(card, "VAC_949", CardType.SPELL, 3, 0, 0, CardClass.DRUID, Rarity.EPIC);
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        c[GameTag.MAXRESOURCES] += 3;
                        new ManaCrystalEmptyTask(1).Process(g, c, s, t, stack);
                    })
                };
            });

            // [VAC_305] Frosty Décor — 5-mana Shaman Rare Frost spell:
            // Summon two 2/4 Elementals with Taunt and "Deathrattle: Gain 4 Armor" (VAC_305t).
            Add(106307, "VAC_305", card =>
            {
                Require(card, "VAC_305", CardType.SPELL, 5, 0, 0, CardClass.SHAMAN, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 3, "VAC_305", "Frost spell");
                card.Power = new Power { PowerTask = new SummonTask("VAC_305t", 2) };
            });
            // [VAC_305t] Ice Sculpture — 3-mana 2/4 Shaman Elemental token with Taunt and Deathrattle: Gain 4 Armor.
            Add(109353, "VAC_305t", card =>
            {
                Require(card, "VAC_305t", CardType.MINION, 3, 2, 4, CardClass.SHAMAN, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.ELEMENTAL) && card[GameTag.TAUNT] == 1 && card.Deathrattle,
                    "VAC_305t", "non-collectible Taunt Elemental Deathrattle token");
                card.Power = new Power { DeathrattleTask = new ArmorTask(4) };
            });

            // [WORK_011] Hydration Totem — 2-mana 0/3 Shaman Common Totem:
            // At the end of your turn, give adjacent minions +1/+1 (WORK_011e).
            Add(110763, "WORK_011", card =>
            {
                Require(card, "WORK_011", CardType.MINION, 2, 0, 3, CardClass.SHAMAN, Rarity.COMMON);
                Require(card.IsRace(Race.TOTEM) && card[GameTag.TRIGGER_VISUAL] == 1, "WORK_011", "Totem trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var neighbors = new TaskStack();
                            new IncludeAdjacentTask(EntityType.SOURCE).Process(g, c, s, t, neighbors);
                            new AddEnchantmentTask("WORK_011e", EntityType.STACK).Process(g, c, s, t, neighbors);
                        })
                    }
                };
            });
            // [WORK_011e] Chatting — +1/+1.
            Add(110764, "WORK_011e", card =>
            {
                RequireEnchant(card, "WORK_011e", CardClass.SHAMAN, "Chatting");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [VAC_954] Cabaret Headliner — 4-mana 3/3 Shaman Rare Naga:
            // Battlecry: Reduce the Cost of a spell of each school in your hand by (2) (VAC_954e1).
            // One random spell per spell school present in hand; schools with a single spell are deterministic.
            Add(108338, "VAC_954", card =>
            {
                Require(card, "VAC_954", CardType.MINION, 4, 3, 3, CardClass.SHAMAN, Rarity.RARE);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "VAC_954", "Naga Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(CabaretHeadliner) };
            });
            // [VAC_954e1] Siren Serenade — Costs (2) less.
            Add(111648, "VAC_954e1", card =>
            {
                RequireEnchant(card, "VAC_954e1", CardClass.SHAMAN, "Siren Serenade");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) };
            });

            // [VAC_437] Buttons — 4-mana 4/4 Death Knight Legendary Undead:
            // Battlecry: Draw a spell of each spell school. One random spell per school present in the deck.
            Add(107926, "VAC_437", card =>
            {
                Require(card, "VAC_437", CardType.MINION, 4, 4, 4, CardClass.DEATHKNIGHT, Rarity.LEGENDARY);
                Require(card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "VAC_437", "Undead Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(ButtonsDraw) };
            });

            // [VAC_700] Snatch and Grab — 8-mana Rogue Epic spell:
            // Destroy two random enemy minions. Costs (1) less for each card you've played from another class.
            // PlayHistory holds the controller's committed plays; CardClassRules rejects Neutral and own-class cards.
            Add(106681, "VAC_700", card =>
            {
                Require(card, "VAC_700", CardType.SPELL, 8, 0, 0, CardClass.ROGUE, Rarity.EPIC);
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Controller.PlayHistory.Count(play =>
                        CardClassRules.IsFromAnotherClass(play.SourceCard, p.Controller.HeroClass))),
                    PowerTask = ComplexTask.DestroyRandomTargets(2, EntityType.OP_MINIONS)
                };
            });

            // [VAC_435] Marooned Archmage — 3-mana 3/4 Mage Common:
            // Your first spell each turn costs (2) less. A persistent hand aura discounts spells while the controller
            // has no completed player spell cast this turn; the turn's first cast turns the condition off.
            Add(107878, "VAC_435", card =>
            {
                Require(card, "VAC_435", CardType.MINION, 3, 3, 4, CardClass.MAGE, Rarity.COMMON);
                Require(card[GameTag.AURA] == 1, "VAC_435", "persistent aura body");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                    {
                        // Restless re-evaluates on every AuraUpdate. PlayCard records the spell in CardsPlayedThisTurn
                        // before the cast resolves, so the first spell's payment consumes the window for the rest of
                        // the turn; the next turn starts with an empty list and the discount returns.
                        Restless = true,
                        Condition = new SelfCondition(p => p.Card.Type == CardType.SPELL &&
                            p.Controller.CardsPlayedThisTurn.All(card => card.Type != CardType.SPELL))
                    }
                };
            });

            // [VAC_463] Concierge — 3-mana 3/4 Neutral Common Pirate:
            // Your cards from another class cost (1) less.
            Add(109440, "VAC_463", card =>
            {
                Require(card, "VAC_463", CardType.MINION, 3, 3, 4, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.AURA] == 1, "VAC_463", "Pirate aura body");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                    {
                        Condition = new SelfCondition(p => CardClassRules.IsFromAnotherClass(p.Card, p.Controller.HeroClass))
                    }
                };
            });

            // [VAC_440] Customs Enforcer — 3-mana 2/5 Neutral Rare Pirate:
            // Enemy cards that didn't start in their deck cost (2) more.
            Add(107931, "VAC_440", card =>
            {
                Require(card, "VAC_440", CardType.MINION, 3, 2, 5, CardClass.NEUTRAL, Rarity.RARE);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.AURA] == 1, "VAC_440", "Pirate aura body");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(2))
                    {
                        Condition = new SelfCondition(p => !p.Game.HistoryFacts.Query.StartedInDeck(p.Id, p.Controller.Id))
                    }
                };
            });

            // ================================================================ Damage triggers and deathrattles

            // [VAC_512] Brain Masseuse — 1-mana 2/3 Priest Common Undead:
            // Whenever this minion takes damage, also deal that amount to your hero.
            // TAKE_DAMAGE(SELF) exposes the resolved damage as CurrentEventData.EventNumber.
            Add(105815, "VAC_512", card =>
            {
                Require(card, "VAC_512", CardType.MINION, 1, 2, 3, CardClass.PRIEST, Rarity.COMMON);
                Require(card.IsRace(Race.UNDEAD) && card[GameTag.TRIGGER_VISUAL] == 1, "VAC_512", "Undead trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            int amount = g.CurrentEventData?.EventNumber ?? 0;
                            if (amount > 0 && g.State == State.RUNNING)
                                new DamageTask(amount, EntityType.HERO).Process(g, c, s, t, stack);
                        })
                    }
                };
            });

            // [VAC_402] Frostbitten Freebooter — 3-mana 2/2 Death Knight Epic Undead:
            // Deathrattle: Freeze 3 random enemies. Any that were already Frozen take 5 damage instead.
            Add(106497, "VAC_402", card =>
            {
                Require(card, "VAC_402", CardType.MINION, 3, 2, 2, CardClass.DEATHKNIGHT, Rarity.EPIC);
                Require(card.IsRace(Race.UNDEAD) && card.Deathrattle, "VAC_402", "Undead Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(FrostbittenFreebooter) };
            });

            // [VAC_518] Tortollan Traveler — 3-mana 1/5 Druid Common with Taunt (printed):
            // Deathrattle: Draw another Taunt minion. Reduce its Cost by (2) (VAC_518e).
            Add(105892, "VAC_518", card =>
            {
                Require(card, "VAC_518", CardType.MINION, 3, 1, 5, CardClass.DRUID, Rarity.COMMON);
                Require(card[GameTag.TAUNT] == 1 && card.Deathrattle, "VAC_518", "Taunt Deathrattle body");
                card.Power = new Power { DeathrattleTask = new CustomTask(TortollanTraveler) };
            });
            // [VAC_518e] Travelling — Costs (2) less.
            Add(111933, "VAC_518e", card =>
            {
                RequireEnchant(card, "VAC_518e", CardClass.DRUID, "Travelling");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) };
            });

            // [VAC_958] Adaptive Amalgam — 1-mana 1/2 Neutral Rare with all minion types; Deathrattle: Shuffle this
            // into your deck. It keeps any enchantments. Reuses the shared ImmortalPrelate deathrattle task.
            Add(108950, "VAC_958", card =>
            {
                Require(card, "VAC_958", CardType.MINION, 1, 1, 2, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card.IsRace(Race.ALL) && card.Deathrattle, "VAC_958", "all-type Deathrattle body");
                card.Power = new Power { DeathrattleTask = SpecificTask.ImmortalPrelate };
            });

            // ================================================================ Draw and hand manipulation

            // [VAC_928] Paraglide — 3-mana Demon Hunter Rare spell with Outcast (printed):
            // Both players draw 3 cards. Outcast: Only you do.
            Add(106591, "VAC_928", card =>
            {
                Require(card, "VAC_928", CardType.SPELL, 3, 0, 0, CardClass.DEMONHUNTER, Rarity.RARE);
                Require(card[GameTag.OUTCAST] == 1, "VAC_928", "Outcast spell");
                card.Power = new Power { PowerTask = new CustomTask(Paraglide) };
            });

            // [VAC_337] Line Cook — 3-mana 2/4 Warrior Common with Tradeable and Taunt (printed):
            // When you draw this, get a copy of it. A HAND-activated self DRAW trigger copies the drawn entity to hand.
            Add(107766, "VAC_337", card =>
            {
                Require(card, "VAC_337", CardType.MINION, 3, 2, 4, CardClass.WARRIOR, Rarity.COMMON);
                Require(card[GameTag.TAUNT] == 1 && card[GameTag.TRADEABLE] == 1, "VAC_337", "Tradeable Taunt body");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            IPlayable drawn = t as IPlayable ?? s as IPlayable;
                            if (drawn == null || drawn.Card.Id != "VAC_337" || drawn.Zone != c.HandZone) return;
                            Generic.Copy(c, drawn, drawn, Zone.HAND);
                        })
                    }
                };
            });

            // [WORK_040] Clumsy Steward — 3-mana 2/4 Neutral Rare:
            // After ANY card is drawn, make it Temporary. The ALL-source DRAW trigger sees both players' draws and
            // marks the drawn card through TemporaryRules.Make; Temporary cards are discarded at their owner's turn end.
            Add(110853, "WORK_040", card =>
            {
                Require(card, "WORK_040", CardType.MINION, 3, 2, 4, CardClass.NEUTRAL, Rarity.RARE);
                Require(card[GameTag.TRIGGER_VISUAL] == 1, "WORK_040", "trigger body");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.ALL,
                        SingleTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            if (t is Playable drawn && drawn.Zone == drawn.Controller.HandZone)
                                TemporaryRules.Make(drawn);
                        })
                    }
                };
            });

            // [WORK_013] Turbulus — 3-mana 3/3 Shaman Legendary Elemental:
            // Battlecry: Give +1/+1 to all other Battlecry minions in your hand, deck, and battlefield (WORK_013e).
            Add(110765, "WORK_013", card =>
            {
                Require(card, "WORK_013", CardType.MINION, 3, 3, 3, CardClass.SHAMAN, Rarity.LEGENDARY);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "WORK_013", "Elemental Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(Turbulus) };
            });
            // [WORK_013e] Turbulence — +1/+1.
            Add(110766, "WORK_013e", card =>
            {
                RequireEnchant(card, "WORK_013e", CardClass.SHAMAN, "Turbulence");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [WORK_015] Spirit Peddler — 6-mana 6/6 Demon Hunter Common Demon with Rush (printed):
            // Deathrattle: Reduce the Cost of a random minion in your hand by (6) (WORK_015e).
            Add(110768, "WORK_015", card =>
            {
                Require(card, "WORK_015", CardType.MINION, 6, 6, 6, CardClass.DEMONHUNTER, Rarity.COMMON);
                Require(card.IsRace(Race.DEMON) && card[GameTag.RUSH] == 1 && card.Deathrattle, "WORK_015", "Rush Demon Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(SpiritPeddler) };
            });
            // [WORK_015e] Peddled — Costs (6) less.
            Add(111554, "WORK_015e", card =>
            {
                RequireEnchant(card, "WORK_015e", CardClass.NEUTRAL, "Peddled");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(6)) };
            });

            // ================================================================ Drinks cycle (3 uses -> 2 -> last)

            // [VAC_520] Seabreeze Chalice — 1-mana Mage Common Frost spell:
            // Deal $2 damage randomly split among all enemy minions. (3 Drinks left!) -> VAC_520t (2) -> VAC_520t2 (last).
            // Each damage point is a separate 1-damage hit re-rolled over the surviving enemy minions; Spell Damage
            // adds to the number of hits (SplitHits.Inline spellDmg).
            void Seabreeze(int dbf, string id, string next)
            {
                Add(dbf, id, card =>
                {
                    RequireSpell(card, id, 1, CardClass.MAGE, Rarity.COMMON, 3);
                    card.Power = new Power
                    {
                        PowerTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            SplitHits.Inline(2, ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 1),
                                deathProcessing: true, spellDmg: true).Process(g, c, s, t, stack);
                            if (next != null) new AddCardTo(next, EntityType.HAND).Process(g, c, s, t, stack);
                        })
                    };
                });
            }
            Seabreeze(106369, "VAC_520", "VAC_520t");
            Seabreeze(106370, "VAC_520t", "VAC_520t2");
            Seabreeze(106371, "VAC_520t2", null);

            // [VAC_404] Nightshade Tea — 1-mana Priest Rare Shadow spell:
            // Deal $2 damage to a minion. Deal $2 damage to your hero. (3 Drinks left!) -> VAC_404t1 -> VAC_404t2.
            // The minion damage scales with Spell Damage; the self damage is a fixed 2.
            void Nightshade(int dbf, string id, string next)
            {
                Add(dbf, id, card =>
                {
                    RequireSpell(card, id, 1, CardClass.PRIEST, Rarity.RARE, 6);
                    card.SetPlayRequirements(new Dictionary<PlayReq, int>
                    {
                        { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                    });
                    ISimpleTask damage = ComplexTask.Create(new DamageTask(2, EntityType.TARGET, spellDmg: true),
                        new DamageTask(2, EntityType.HERO));
                    card.Power = new Power
                    {
                        PowerTask = next == null ? damage : ComplexTask.Create(damage, new AddCardTo(next, EntityType.HAND))
                    };
                });
            }
            Nightshade(106521, "VAC_404", "VAC_404t1");
            Nightshade(108856, "VAC_404t1", "VAC_404t2");
            Nightshade(108857, "VAC_404t2", null);

            // [VAC_323] Malted Magma — 2-mana Shaman Common Fire spell:
            // Deal $1 damage to all enemies. (3 Drinks left!) -> VAC_323t -> VAC_323t2.
            void MaltedMagma(int dbf, string id, string next)
            {
                Add(dbf, id, card =>
                {
                    RequireSpell(card, id, 2, CardClass.SHAMAN, Rarity.COMMON, 2);
                    ISimpleTask damage = new DamageTask(1, EntityType.ENEMIES, spellDmg: true);
                    card.Power = new Power
                    {
                        PowerTask = next == null ? damage : ComplexTask.Create(damage, new AddCardTo(next, EntityType.HAND))
                    };
                });
            }
            MaltedMagma(106532, "VAC_323", "VAC_323t");
            MaltedMagma(108858, "VAC_323t", "VAC_323t2");
            MaltedMagma(108859, "VAC_323t2", null);

            // [VAC_951] "Health" Drink — 3-mana Warlock Rare Fel spell, Lifesteal (printed):
            // Deal $3 damage to a minion. (3 Drinks left!) -> VAC_951t -> VAC_951t2.
            void HealthDrink(int dbf, string id, string next)
            {
                Add(dbf, id, card =>
                {
                    RequireSpell(card, id, 3, CardClass.WARLOCK, Rarity.RARE, 7);
                    Require(card[GameTag.LIFESTEAL] == 1, id, "Lifesteal spell");
                    card.SetPlayRequirements(new Dictionary<PlayReq, int>
                    {
                        { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                    });
                    ISimpleTask damage = new DamageTask(3, EntityType.TARGET, spellDmg: true);
                    card.Power = new Power
                    {
                        PowerTask = next == null ? damage : ComplexTask.Create(damage, new AddCardTo(next, EntityType.HAND))
                    };
                });
            }
            HealthDrink(107923, "VAC_951", "VAC_951t");
            HealthDrink(111600, "VAC_951t", "VAC_951t2");
            HealthDrink(111601, "VAC_951t2", null);

            // [VAC_338] Cup o' Muscle — 1-mana Warrior Common spell (no school):
            // Give a minion in your hand +2/+1. (3 Drinks left!) -> VAC_338t -> VAC_338t2.
            // One random minion in hand receives the official VAC_338e +2/+1; spells and weapons are untouched.
            void CupOMuscle(int dbf, string id, string next)
            {
                Add(dbf, id, card =>
                {
                    Require(card, id, CardType.SPELL, 1, 0, 0, CardClass.WARRIOR, Rarity.COMMON);
                    card.Power = new Power
                    {
                        PowerTask = new CustomTask((g, c, s, t, stack) =>
                        {
                            var minions = c.HandZone.OfType<Minion>().ToArray();
                            if (minions.Length > 0)
                            {
                                Minion pick = minions.Length == 1 ? minions[0] : minions[g.Random.Next(minions.Length)];
                                if (minions.Length > 1) g.OnRandomHappened(true);
                                Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_338e"), (IPlayable)s, pick);
                            }
                            if (next != null) new AddCardTo(next, EntityType.HAND).Process(g, c, s, t, stack);
                        })
                    };
                });
            }
            CupOMuscle(107767, "VAC_338", "VAC_338t");
            CupOMuscle(110330, "VAC_338t", "VAC_338t2");
            CupOMuscle(110331, "VAC_338t2", null);
            // [VAC_338e] Meal in a Cup — +2/+1.
            Add(107768, "VAC_338e", card =>
            {
                RequireEnchant(card, "VAC_338e", CardClass.WARRIOR, "Meal in a Cup");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) };
            });

            // [VAC_916] Divine Brew — 1-mana Paladin Rare Holy spell:
            // Give a character Divine Shield. (3 Drinks left!) -> VAC_916t2 -> VAC_916t3.
            // The printed name is a facts placeholder, so only id/type/cost/class/rarity/school/text data are pinned.
            void DivineBrew(int dbf, string id, string next)
            {
                Add(dbf, id, card =>
                {
                    RequireSpell(card, id, 1, CardClass.PALADIN, Rarity.RARE, 5);
                    card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                    ISimpleTask shield = ComplexTask.DivineShield(EntityType.TARGET);
                    card.Power = new Power
                    {
                        PowerTask = next == null ? shield : ComplexTask.Create(shield, new AddCardTo(next, EntityType.HAND))
                    };
                });
            }
            DivineBrew(106433, "VAC_916", "VAC_916t2");
            DivineBrew(107066, "VAC_916t2", "VAC_916t3");
            DivineBrew(107069, "VAC_916t3", null);

            // [VAC_461] Drink Server — 2-mana 2/2 Neutral Common Pirate:
            // Deathrattle: Get a random Drink spell. (It has 3 uses!) Randomly selects one of the six base Drinks
            // (the 3-use versions), so the received card always starts a fresh Drink cycle.
            Add(109334, "VAC_461", card =>
            {
                Require(card, "VAC_461", CardType.MINION, 2, 2, 2, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.PIRATE) && card.Deathrattle, "VAC_461", "Pirate Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(GiveRandomDrink) };
            });

            // ================================================================ Adaptive costs from history

            // [VAC_418] Sauna Regular — 5-mana 5/5 Priest Rare Undead with Taunt (printed):
            // Costs (1) less for each time your hero has taken damage on your turn.
            // Each resolved damage event on the controller's hero while the controller was the active player counts
            // one; damage taken on the opponent's turn does not.
            Add(106708, "VAC_418", card =>
            {
                Require(card, "VAC_418", CardType.MINION, 5, 5, 5, CardClass.PRIEST, Rarity.RARE);
                Require(card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1, "VAC_418", "Taunt Undead body");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Damage().Count(f =>
                        f.VictimType == CardType.HERO && f.VictimControllerId == p.Controller.Id &&
                        f.ActiveControllerId == p.Controller.Id))
                };
            });

            // [VAC_439] Seaside Giant — 10-mana 8/8 Neutral Rare:
            // Costs (2) less for each time you've used a location this game. PlayerActionFact.ActivateLocation is
            // recorded once per accepted location activation (LocationRules.Activate -> AcceptPlayerAction).
            Add(107929, "VAC_439", card =>
            {
                Require(card, "VAC_439", CardType.MINION, 10, 8, 8, CardClass.NEUTRAL, Rarity.EPIC);
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => 2 * p.Game.HistoryFacts.Query.PlayerActions().Count(f =>
                        f.ControllerId == p.Controller.Id && f.Kind == HistoryPlayerActionKind.ActivateLocation))
                };
            });

            // ================================================================ Weapons, spells and utility

            // [VAC_921] Volley Maul — 3-mana 3/2 Paladin Common weapon:
            // After your hero attacks, get a 1-Cost Sunscreen (VAC_917t) that gives +1/+2 (VAC_917e).
            Add(106444, "VAC_921", card =>
            {
                Require(card, "VAC_921", CardType.WEAPON, 3, 3, 2, CardClass.PALADIN, Rarity.COMMON);
                Require(card[GameTag.TRIGGER_VISUAL] == 1, "VAC_921", "weapon trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        OwnerCondition = new SelfCondition(p => p == p.Controller.Hero.Weapon),
                        SingleTask = new AddCardTo("VAC_917t", EntityType.HAND)
                    }
                };
            });
            // [VAC_917t] Sunscreen — 1-mana Paladin spell token: Give a minion +1/+2.
            Add(106548, "VAC_917t", card =>
            {
                RequireToken(card, "VAC_917t", CardType.SPELL, 1, 0, 0, CardClass.PALADIN);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("VAC_917e", EntityType.TARGET) };
            });
            // [VAC_917e] Sunscreen — +1/+2.
            Add(110736, "VAC_917e", card =>
            {
                RequireEnchant(card, "VAC_917e", CardClass.PALADIN, "Sunscreen");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) };
            });

            // [VAC_701] Swarthy Swordshiner — 3-mana 3/3 Rogue Epic Pirate:
            // Battlecry: Set the Attack and Durability of your weapon to 3. VAC_701e sets both weapon stats to 3.
            Add(106675, "VAC_701", card =>
            {
                Require(card, "VAC_701", CardType.MINION, 3, 3, 3, CardClass.ROGUE, Rarity.EPIC);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.BATTLECRY] == 1, "VAC_701", "Pirate Battlecry");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (c.Hero.Weapon is Weapon weapon && !weapon.ToBeDestroyed)
                            Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_701e"), (IPlayable)s, weapon);
                    })
                };
            });
            // [VAC_701e] Polished Sheen — Set to 3/3.
            Add(111480, "VAC_701e", card =>
            {
                RequireEnchant(card, "VAC_701e", CardClass.NEUTRAL, "Polished Sheen");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.SetAttack(3), new Effect(GameTag.DURABILITY, EffectOperator.SET, 3))
                };
            });

            // [VAC_423] Twilight Medium — 5-mana 4/5 Priest Rare with Taunt (printed):
            // Battlecry: Set the Cost of the top card of your deck to (0).
            Add(106724, "VAC_423", card =>
            {
                Require(card, "VAC_423", CardType.MINION, 5, 4, 5, CardClass.PRIEST, Rarity.EPIC);
                Require(card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1, "VAC_423", "Taunt Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(TwilightMedium) };
            });
            // [VAC_423e4] Candle Lit — Costs (0).
            Add(112255, "VAC_423e4", card =>
            {
                RequireEnchant(card, "VAC_423e4", CardClass.NEUTRAL, "Candle Lit");
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) };
            });

            // [VAC_513] Slippery Slope — 2-mana Death Knight Epic Frost spell:
            // Freeze a character. Draw a card for each Frozen character.
            Add(105854, "VAC_513", card =>
            {
                RequireSpell(card, "VAC_513", 2, CardClass.DEATHKNIGHT, Rarity.EPIC, 3);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(SlipperySlope) };
            });

            // [VAC_301] Razzle-Dazzler — 7-mana 4/4 Shaman Epic Naga:
            // Battlecry: Summon a random 5-Cost minion. Repeat for each spell school you've cast this game.
            // One summon plus one repeat per distinct spell school the controller has completed a cast with this game.
            Add(106303, "VAC_301", card =>
            {
                Require(card, "VAC_301", CardType.MINION, 7, 4, 4, CardClass.SHAMAN, Rarity.EPIC);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "VAC_301", "Naga Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(RazzleDazzler) };
            });

            // [VAC_417] Sensory Deprivation — 6-mana Priest Epic Shadow spell:
            // Summon a copy of an enemy minion. If you have 20 or less Health, destroy the original.
            Add(106705, "VAC_417", card =>
            {
                RequireSpell(card, "VAC_417", 6, CardClass.PRIEST, Rarity.EPIC, 6);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(SensoryDeprivation) };
            });

            // [VAC_416] Death Roll — 5-mana Hunter Epic spell:
            // Destroy an enemy minion. Deal damage equal to its Attack randomly split among all enemies.
            // The Attack is read before the destruction; each point is a separate 1-damage hit over the living enemies.
            Add(106679, "VAC_416", card =>
            {
                RequireSpell(card, "VAC_416", 5, CardClass.HUNTER, Rarity.EPIC, 0);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(DeathRoll) };
            });

            // ================================================================ Locations and sigils

            // [VAC_425] Horizon's Edge — 4-mana Death Knight Rare location (5 Durability):
            // Deal 3 damage randomly split among all enemies. After a friendly minion dies, reopen this.
            // Three separate 1-damage hits over the living enemy characters; DEATH(MINIONS) reopens the location.
            Add(107719, "VAC_425", card =>
            {
                Require(card, "VAC_425", CardType.LOCATION, 4, 0, 5, CardClass.DEATHKNIGHT, Rarity.RARE);
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Task = new CustomTask((g, c, s, t, stack) =>
                            SplitHits.Inline(3, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1), deathProcessing: true)
                                .Process(g, c, s, t, stack))
                    },
                    Trigger = new Trigger(TriggerType.DEATH)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        SingleTask = new CustomTask(ReopenLocation)
                    }
                };
            });

            // [VAC_929] Dangerous Cliffside — 4-mana Demon Hunter Rare location (3 Durability):
            // Summon two 1/1 Pirates with Charge (VAC_926t). After your hero attacks, reopen this.
            Add(106614, "VAC_929", card =>
            {
                Require(card, "VAC_929", CardType.LOCATION, 4, 0, 3, CardClass.DEMONHUNTER, Rarity.RARE);
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation { Task = new SummonTask("VAC_926t", 2) },
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask(ReopenLocation)
                    }
                };
            });

            // [VAC_956] XB-931 Housekeeper — 2-mana 2/3 Neutral Common Mech:
            // After you use a location, gain 3 Armor. The shared WildEffectHooks.LocationUsed notification from
            // LocationRules.Complete reaches every live XB-931 on the activating controller's board.
            Add(108449, "VAC_956", card =>
            {
                Require(card, "VAC_956", CardType.MINION, 2, 2, 3, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.TRIGGER_VISUAL] == 1, "VAC_956", "Mech trigger body");
                card.Power = new Power();
            });

            // [VAC_922] Lifesaving Aura — 1-mana Paladin Rare Holy Aura spell:
            // At the end of your turn, get a 1-Cost Sunscreen that gives +1/+2. Lasts 3 turns.
            // Timed Aura recipe: installs in the Secret zone and ticks at the owner's end of turn for three turns.
            Add(106446, "VAC_922", card =>
            {
                RequireSpell(card, "VAC_922", 1, CardClass.PALADIN, Rarity.RARE, 5);
                AuraSpellRules.Declare(card, 3, AuraSpellClock.OwnerEnd, effect: new AddCardTo("VAC_917t", EntityType.HAND));
            });

            // [VAC_925] Sigil of Skydiving — 2-mana Demon Hunter Common Fel Sigil spell:
            // At the start of your next turn, summon two 1/1 Pirates with Charge (VAC_926t).
            Add(106582, "VAC_925", card =>
            {
                RequireSpell(card, "VAC_925", 2, CardClass.DEMONHUNTER, Rarity.COMMON, 7);
                Require(card[SigilRules.Sigil] == 1, "VAC_925", "printed Sigil tag");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        RemoveAfterTriggered = true,
                        SingleTask = new SummonTask("VAC_926t", 2)
                    }
                };
            });

            // ================================================================ Next-card costs and cast triggers

            // [VAC_332] Sea Shill — 3-mana 3/2 Rogue Common Pirate:
            // Battlecry: The next card you play from another class costs (2) less.
            // VAC_332e is a controller enchantment: a hand aura discounts another-class cards and its AFTER_PLAY_CARD
            // listener removes the enchantment once such a card is played; own-class and Neutral plays do not consume it.
            Add(107757, "VAC_332", card =>
            {
                Require(card, "VAC_332", CardType.MINION, 3, 3, 2, CardClass.ROGUE, Rarity.COMMON);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.BATTLECRY] == 1, "VAC_332", "Pirate Battlecry");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("VAC_332e", EntityType.CONTROLLER) };
            });
            // [VAC_332e] Sea Shill — The next card you play from another class costs (2) less.
            Add(107758, "VAC_332e", card =>
            {
                RequireEnchant(card, "VAC_332e", CardClass.ROGUE, "Sea Shill");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                    {
                        Condition = new SelfCondition(p => CardClassRules.IsFromAnotherClass(p.Card, p.Controller.HeroClass))
                    },
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => CardClassRules.IsFromAnotherClass(p.Card, p.Controller.HeroClass)),
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                };
            });

            // [VAC_424] Raylla, Sand Sculptor — 4-mana 2/6 Mage Legendary (Paladin Tourist):
            // After you cast a spell, summon a random 2-Cost minion and give it Divine Shield.
            Add(107187, "VAC_424", card =>
            {
                Require(card, "VAC_424", CardType.MINION, 4, 2, 6, CardClass.MAGE, Rarity.LEGENDARY);
                Require(card[GameTag.TRIGGER_VISUAL] == 1, "VAC_424", "Mage trigger body");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = ComplexTask.Create(
                            new RandomMinionTask(GameTag.COST, 2),
                            new SummonTask(),
                            new SetGameTagTask(GameTag.DIVINE_SHIELD, 1, EntityType.STACK))
                    }
                };
            });

            // [VAC_426] Eliza Goreblade — 4-mana 4/3 Death Knight Legendary Pirate:
            // Deathrattle: For the rest of the game, your minions have +1 Attack.
            // VAC_426e is a perpetual controller enchantment whose board aura grants every friendly minion +1 Attack.
            Add(107720, "VAC_426", card =>
            {
                Require(card, "VAC_426", CardType.MINION, 4, 4, 3, CardClass.DEATHKNIGHT, Rarity.LEGENDARY);
                Require(card.IsRace(Race.PIRATE) && card.Deathrattle, "VAC_426", "Pirate Deathrattle body");
                card.Power = new Power { DeathrattleTask = new AddEnchantmentTask("VAC_426e", EntityType.CONTROLLER) };
            });
            // [VAC_426e] Vitality Shift — For the rest of the game, your minions have +1 Attack.
            Add(108860, "VAC_426e", card =>
            {
                RequireEnchant(card, "VAC_426e", CardClass.PRIEST, "Vitality Shift");
                card.Power = new Power { Aura = new Aura(AuraType.BOARD, Effects.Attack_N(1)) };
            });

            // ================================================================ Summon-and-attack spell

            // [VAC_509] Tsunami — 8-mana Mage Epic Frost spell:
            // Summon three 3/6 Water Elementals that Freeze. They attack random enemies.
            // VAC_509t carries the printed FREEZE tag (208): any character damaged by it is Frozen.
            Add(105797, "VAC_509", card =>
            {
                RequireSpell(card, "VAC_509", 8, CardClass.MAGE, Rarity.EPIC, 3);
                card.Power = new Power { PowerTask = new CustomTask(Tsunami) };
            });
            // [VAC_509t] Water Elemental — 4-mana 3/6 Mage Elemental token: Freeze any character damaged by this minion.
            Add(111536, "VAC_509t", card =>
            {
                RequireToken(card, "VAC_509t", CardType.MINION, 4, 3, 6, CardClass.MAGE);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.FREEZE] == 1, "VAC_509t", "Freeze Elemental token");
                card.Power = new Power();
            });

            // ================================================================ Summon-and-attack and triggered bodies

            // [VAC_445] Ghouls' Night — 4-mana Death Knight Common spell:
            // Summon five 1/1 Ghouls (VAC_445t) that attack random enemies.
            // Each Ghoul enters through SummonBlock and then makes one ordinary forced attack (AttackTask) on a random
            // living enemy character; Ghouls that have died or cannot attack are skipped.
            Add(108436, "VAC_445", card =>
            {
                RequireSpell(card, "VAC_445", 4, CardClass.DEATHKNIGHT, Rarity.COMMON, 0);
                card.Power = new Power { PowerTask = new CustomTask(GhoulsNight) };
            });
            // [VAC_445t] Slumbering Ghoul — 1-mana 1/1 Death Knight Undead token.
            Add(108437, "VAC_445t", card =>
            {
                RequireToken(card, "VAC_445t", CardType.MINION, 1, 1, 1, CardClass.DEATHKNIGHT);
                Require(card.IsRace(Race.UNDEAD), "VAC_445t", "Undead token");
                card.Power = new Power();
            });

            // [VAC_410] Furious Fowls — 6-mana Hunter Rare spell:
            // Choose an enemy. Summon two 3/3 Birds with Immune while attacking (VAC_410t) to attack it.
            Add(106585, "VAC_410", card =>
            {
                RequireSpell(card, "VAC_410", 6, CardClass.HUNTER, Rarity.RARE, 0);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(FuriousFowls) };
            });
            // [VAC_410t] Angry Bird — 3-mana 3/3 Hunter Beast token with Immune while attacking (printed tag 373).
            Add(107903, "VAC_410t", card =>
            {
                RequireToken(card, "VAC_410t", CardType.MINION, 3, 3, 3, CardClass.HUNTER);
                Require(card.IsRace(Race.BEAST) && card[GameTag.IMMUNE_WHILE_ATTACKING] == 1, "VAC_410t", "Immune while attacking Beast token");
                card.Power = new Power();
            });

            // [VAC_521] Bumbling Bellhop — 3-mana 3/3 Neutral Rare Undead with Taunt (printed):
            // Battlecry: If you're holding a spell that costs (5) or more, summon a copy of this.
            Add(106372, "VAC_521", card =>
            {
                Require(card, "VAC_521", CardType.MINION, 3, 3, 3, CardClass.NEUTRAL, Rarity.RARE);
                Require(card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1,
                    "VAC_521", "Taunt Undead Battlecry");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Conditional(
                        new SelfCondition(p => p.Controller.HandZone.Any(c => c.Card.Type == CardType.SPELL && c.Cost >= 5)),
                        new SummonCopyTask(EntityType.SOURCE))
                };
            });

            // [VAC_531] Bayfin Bodybuilder — 5-mana 4/7 Neutral Common Murloc:
            // After a minion is summoned for your opponent during your turn, Silence and destroy it.
            // AFTER_SUMMON(OP_MINIONS) hands the summoned minion as TARGET; the condition requires the summoner's
            // opponent (this minion's controller) to be the active player.
            Add(106387, "VAC_531", card =>
            {
                Require(card, "VAC_531", CardType.MINION, 5, 4, 7, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.MURLOC) && card[GameTag.TRIGGER_VISUAL] == 1, "VAC_531", "Murloc trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.OP_MINIONS,
                        Condition = new SelfCondition(p => p is Minion m && !m.IsDead && !m.ToBeDestroyed &&
                            p.Controller.Game.CurrentPlayer == p.Controller.Opponent),
                        SingleTask = new CustomTask(BayfinBodybuilder)
                    }
                };
            });

            // [VAC_532] Coconut Cannoneer — 2-mana 1/4 Neutral Common Pirate:
            // After an adjacent minion attacks, deal 1 damage to a random enemy.
            // AFTER_ATTACK(MINIONS) fires for friendly attackers; the task checks that the attacker's board position
            // (LastBoardPosition if it died in combat) is immediately next to this minion.
            Add(106388, "VAC_532", card =>
            {
                Require(card, "VAC_532", CardType.MINION, 2, 1, 4, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.TRIGGER_VISUAL] == 1, "VAC_532", "Pirate trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        SingleTask = new CustomTask(CoconutCannoneer)
                    }
                };
            });

            // [VAC_339] Muensterosity — 9-mana 6/9 Warrior Common Elemental with Taunt (printed):
            // At the end of your turn, summon an Elemental with stats equal to this minion's (VAC_339t).
            Add(107769, "VAC_339", card =>
            {
                Require(card, "VAC_339", CardType.MINION, 9, 6, 9, CardClass.WARRIOR, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.TAUNT] == 1 && card[GameTag.TRIGGER_VISUAL] == 1,
                    "VAC_339", "Taunt Elemental trigger");
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(Muensterosity) } };
            });
            // [VAC_339t] Cheese Elemental — 1-mana 1/1 Warrior Elemental token.
            Add(109192, "VAC_339t", card =>
            {
                RequireToken(card, "VAC_339t", CardType.MINION, 1, 1, 1, CardClass.WARRIOR);
                Require(card.IsRace(Race.ELEMENTAL), "VAC_339t", "Elemental token");
                card.Power = new Power();
            });

            // [VAC_340] Hamm, the Hungry — 6-mana 3/3 Warrior Legendary with Taunt (printed):
            // At the end of your turn, eat a minion in the enemy's deck to gain +2/+2 (VAC_340e).
            Add(107770, "VAC_340", card =>
            {
                Require(card, "VAC_340", CardType.MINION, 6, 3, 3, CardClass.WARRIOR, Rarity.LEGENDARY);
                Require(card[GameTag.TAUNT] == 1 && card[GameTag.TRIGGER_VISUAL] == 1, "VAC_340", "Taunt trigger body");
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(HammTheHungry) } };
            });
            // [VAC_340e] Stuffed — +2/+2.
            Add(109193, "VAC_340e", card =>
            {
                RequireEnchant(card, "VAC_340e", CardClass.WARRIOR, "Stuffed");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // [VAC_341] Undercooked Calamari — 4-mana 3/4 Warrior Rare Beast:
            // Battlecry: Destroy an enemy minion with Attack less than or equal to this minion's.
            Add(107771, "VAC_341", card =>
            {
                Require(card, "VAC_341", CardType.MINION, 4, 3, 4, CardClass.WARRIOR, Rarity.RARE);
                Require(card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1, "VAC_341", "Beast Battlecry");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(UndercookedCalamari) };
            });

            // [VAC_446] A. F. Kay — 5-mana 0/5 Neutral Legendary:
            // At the end of your turn, give all other friendly minions that didn't attack +2/+2 (VAC_446e).
            Add(108499, "VAC_446", card =>
            {
                Require(card, "VAC_446", CardType.MINION, 5, 0, 5, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card[GameTag.TRIGGER_VISUAL] == 1, "VAC_446", "trigger body");
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(AfkEndTurn) } };
            });
            // [VAC_446e] AFK — +2/+2.
            Add(109435, "VAC_446e", card =>
            {
                RequireEnchant(card, "VAC_446e", CardClass.NEUTRAL, "AFK");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // [VAC_942] Fearless Flamejuggler — 2-mana 1/1 Warlock Common Demon:
            // Battlecry: Gain stats equal to the damage your hero has taken this turn.
            Add(107812, "VAC_942", card =>
            {
                Require(card, "VAC_942", CardType.MINION, 2, 1, 1, CardClass.WARLOCK, Rarity.COMMON);
                Require(card.IsRace(Race.DEMON) && card[GameTag.BATTLECRY] == 1, "VAC_942", "Demon Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(FearlessFlamejuggler) };
            });
            // [VAC_942e] Hectic Plans — +1/+1 per point of damage taken; stacked once per point of hero damage.
            Add(109709, "VAC_942e", card =>
            {
                RequireEnchant(card, "VAC_942e", CardClass.WARLOCK, "Hectic Plans");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [VAC_944] Cursed Souvenir — 2-mana Warlock Epic Shadow spell:
            // Give a minion +3/+3 and "At the start of your turn, deal 3 damage to your hero." (VAC_944e).
            Add(107815, "VAC_944", card =>
            {
                RequireSpell(card, "VAC_944", 2, CardClass.WARLOCK, Rarity.EPIC, 6);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new AddEnchantmentTask("VAC_944e", EntityType.TARGET) };
            });
            // [VAC_944e] Cursed Souvenir — +3/+3 and a TURN_START trigger dealing 3 to the enchanted minion's hero.
            Add(107817, "VAC_944e", card =>
            {
                RequireEnchant(card, "VAC_944e", CardClass.WARLOCK, "Cursed Souvenir");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.AttackHealth_N(3)),
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        SingleTask = new DamageTask(3, EntityType.HERO)
                    }
                };
            });

            // [VAC_447] Dread Deserter — 6-mana 6/6 Neutral Epic Pirate:
            // Has Charge if this didn't start in your deck. The play-time script checks the shared history origin:
            // a generated/copied card gets CHARGE and is ready; a card that started in the deck enters exhausted.
            Add(108612, "VAC_447", card =>
            {
                Require(card, "VAC_447", CardType.MINION, 6, 6, 6, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card.IsRace(Race.PIRATE), "VAC_447", "Pirate body");
                card.Power = new Power { PowerTask = new CustomTask(DreadDeserter) };
            });

            // [VAC_960] Trusty Fishing Rod — 3-mana 1/2 Hunter Common weapon:
            // After your hero attacks, summon a 1-Cost minion from your deck.
            Add(109323, "VAC_960", card =>
            {
                Require(card, "VAC_960", CardType.WEAPON, 3, 1, 2, CardClass.HUNTER, Rarity.COMMON);
                Require(card.ATK == 1 && card.Health == 2 && card[GameTag.TRIGGER_VISUAL] == 1, "VAC_960", "1/2 trigger weapon");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        OwnerCondition = new SelfCondition(p => p == p.Controller.Hero.Weapon),
                        SingleTask = new RecruitTask(1, new SelfCondition(p => p.Cost == 1))
                    }
                };
            });

            // ================================================================ Discover, next-card discounts and draws

            // [VAC_432] Resort Valet — 4-mana 3/5 Neutral Common Pirate:
            // Battlecry: Discover a card from the newest expansion. The pool is every implemented, collectible,
            // Wild-legal card of ISLAND_VACATION (set 1905), excluding the source itself.
            Add(107851, "VAC_432", card =>
            {
                Require(card, "VAC_432", CardType.MINION, 4, 3, 5, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.BATTLECRY] == 1, "VAC_432", "Pirate Battlecry");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        DiscoverFromPool(g, c, s, DiscoverableCards(x => (int)x.Set == SetId)))
                };
            });

            // [VAC_438] Travel Agent — 2-mana 2/2 Neutral Rare Pirate:
            // Battlecry: Discover a location from any class. Every implemented, collectible, Wild-legal location.
            Add(107928, "VAC_438", card =>
            {
                Require(card, "VAC_438", CardType.MINION, 2, 2, 2, CardClass.NEUTRAL, Rarity.RARE);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.BATTLECRY] == 1, "VAC_438", "Pirate Battlecry");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        DiscoverFromPool(g, c, s, DiscoverableCards(x => x.Type == CardType.LOCATION)))
                };
            });

            // [VAC_430] Bloodsail Recruiter — 2-mana 4/1 Neutral Common Pirate:
            // Battlecry: Discover a Pirate. Every implemented, collectible, Wild-legal Pirate from any class.
            Add(107799, "VAC_430", card =>
            {
                Require(card, "VAC_430", CardType.MINION, 2, 4, 1, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.BATTLECRY] == 1, "VAC_430", "Pirate Battlecry");
                card.Power = new Power
                {
                    PowerTask = new CustomTask((g, c, s, t, stack) =>
                        DiscoverFromPool(g, c, s, DiscoverableCards(x => x.IsRace(Race.PIRATE))))
                };
            });

            // [VAC_517] Hiking Trail — 3-mana Druid Rare location (3 Durability):
            // Discover a Taunt minion. After you gain Armor, reopen this.
            Add(105891, "VAC_517", card =>
            {
                Require(card, "VAC_517", CardType.LOCATION, 3, 0, 3, CardClass.DRUID, Rarity.RARE);
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Task = new CustomTask((g, c, s, t, stack) =>
                            DiscoverFromPool(g, c, s, DiscoverableCards(x => x.Type == CardType.MINION && x[GameTag.TAUNT] == 1)))
                    },
                    Trigger = new Trigger(TriggerType.ARMOR)
                    {
                        TriggerSource = TriggerSource.HERO,
                        FastExecution = true,
                        Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventNumber > 0),
                        SingleTask = new CustomTask(ReopenLocation)
                    }
                };
            });

            // [VAC_522] Tide Pools — 3-mana Mage Common location (3 Durability):
            // Discover a spell that costs (3) or less. After you cast a spell, reopen this.
            Add(106373, "VAC_522", card =>
            {
                Require(card, "VAC_522", CardType.LOCATION, 3, 0, 3, CardClass.MAGE, Rarity.COMMON);
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Task = new CustomTask((g, c, s, t, stack) =>
                            DiscoverFromPool(g, c, s, DiscoverableCards(x => x.Type == CardType.SPELL && x.Cost >= 0 && x.Cost <= 3)))
                    },
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(ReopenLocation)
                    }
                };
            });

            // [VAC_409] Parrot Sanctuary — 2-mana Hunter Rare location (3 Durability):
            // Your next Battlecry minion costs (1) less. After you play a Battlecry minion, reopen this.
            // Activation attaches the printed VAC_409e controller enchantment (hand aura for Battlecry minions); its
            // own AFTER_PLAY_MINION listener consumes the discount, while the location's listener reopens it.
            Add(106576, "VAC_409", card =>
            {
                Require(card, "VAC_409", CardType.LOCATION, 2, 0, 3, CardClass.HUNTER, Rarity.RARE);
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Task = new AddEnchantmentTask("VAC_409e", EntityType.CONTROLLER)
                    },
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Minion m && m.Card[GameTag.BATTLECRY] == 1),
                        SingleTask = new CustomTask(ReopenLocation)
                    }
                };
            });
            // [VAC_409e] Parroting — Your next Battlecry minion costs (1) less.
            Add(114950, "VAC_409e", card =>
            {
                RequireEnchant(card, "VAC_409e", CardClass.NEUTRAL, "Parroting");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                    {
                        Condition = new SelfCondition(p => p.Card.Type == CardType.MINION && p.Card[GameTag.BATTLECRY] == 1)
                    },
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p is Minion m && m.Card[GameTag.BATTLECRY] == 1),
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                };
            });

            // [VAC_952] Felfire Bonfire — 4-mana Warlock Rare Fel spell:
            // Deal $4 damage to a minion. If it dies, your next Deathrattle minion costs (3) less (VAC_952e).
            Add(107925, "VAC_952", card =>
            {
                RequireSpell(card, "VAC_952", 4, CardClass.WARLOCK, Rarity.RARE, 7);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(FelfireBonfire) };
            });
            // [VAC_952e] Ample Offering — Your next Deathrattle minion costs (3) less. Controller enchantment: a hand
            // aura discounts Deathrattle minions; its AFTER_PLAY_CARD listener consumes the discount for the next one.
            Add(115824, "VAC_952e", card =>
            {
                RequireEnchant(card, "VAC_952e", CardClass.WARLOCK, "Ample Offering");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(3))
                    {
                        Condition = new SelfCondition(p => p.Card.Type == CardType.MINION && p.Card.Deathrattle)
                    },
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card.Type == CardType.MINION && p.Card.Deathrattle),
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                };
            });

            // [VAC_427] Corpsicle — 2-mana Death Knight Common Frost spell:
            // Deal $3 damage. Spend 3 Corpses to return this to your hand at the end of your turn.
            // A successful CorpseRules.TrySpend attaches the printed VAC_427e controller enchantment whose one-shot
            // TURN_END trigger adds a fresh Corpsicle to hand.
            Add(107775, "VAC_427", card =>
            {
                RequireSpell(card, "VAC_427", 2, CardClass.DEATHKNIGHT, Rarity.COMMON, 3);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(Corpsicle) };
            });
            // [VAC_427e] Corpsicle — Get a Corpsicle at the end of the turn.
            Add(111611, "VAC_427e", card =>
            {
                RequireEnchant(card, "VAC_427e", CardClass.NEUTRAL, "Corpsicle");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        RemoveAfterTriggered = true,
                        SingleTask = new AddCardTo("VAC_427", EntityType.HAND)
                    }
                };
            });

            // [VAC_441] Package Dealer — 6-mana 6/7 Neutral Rare:
            // After you draw a card, 50% chance to draw another. One game-RNG roll per friendly draw; each extra draw
            // fires the DRAW listener again, chaining until a roll fails or the deck is empty.
            Add(107933, "VAC_441", card =>
            {
                Require(card, "VAC_441", CardType.MINION, 6, 6, 7, CardClass.NEUTRAL, Rarity.RARE);
                Require(card[GameTag.TRIGGER_VISUAL] == 1, "VAC_441", "trigger body");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(PackageDealer)
                    }
                };
            });

            // ================================================================ Random generation and hand manipulation

            // [VAC_335] Petty Theft — 1-mana Rogue Common spell:
            // Get two random 1-Cost spells from other classes. Two independent uniform picks from the live Hand
            // generation pool (collectible, implemented, generated-legal spells costing 1 that are not Rogue/Neutral).
            Add(107763, "VAC_335", card =>
            {
                RequireSpell(card, "VAC_335", 1, CardClass.ROGUE, Rarity.COMMON, 0);
                card.Power = new Power { PowerTask = new CustomTask(PettyTheft) };
            });

            // [VAC_308] Siren Song — 2-mana Shaman Rare spell:
            // Get two random spells from spell schools you haven't cast this game. The completed-cast history defines
            // the excluded schools; the live Hand generation pool provides the two independent random spells.
            Add(106310, "VAC_308", card =>
            {
                RequireSpell(card, "VAC_308", 2, CardClass.SHAMAN, Rarity.RARE, 0);
                card.Power = new Power { PowerTask = new CustomTask(SirenSong) };
            });

            // [WORK_012] Huddle Up — 7-mana Mage Common spell: Fill your board with random Naga.
            // Each slot receives a fresh minion from the Summon generation pool filtered to Naga.
            Add(110794, "WORK_012", card =>
            {
                RequireSpell(card, "WORK_012", 7, CardClass.MAGE, Rarity.COMMON, 0);
                card.Power = new Power { PowerTask = new CustomTask(HuddleUp) };
            });

            // [VAC_329] Natural Talent — 3-mana Shaman Epic Nature spell:
            // Get a random Naga and a random spell. They cost (2) less.
            // Both are added to hand and their current Cost is reduced by 2 (floored at 0).
            Add(106536, "VAC_329", card =>
            {
                RequireSpell(card, "VAC_329", 3, CardClass.SHAMAN, Rarity.EPIC, 4);
                card.Power = new Power { PowerTask = new CustomTask(NaturalTalent) };
            });

            // [WORK_014] Demonic Deal — 2-mana Demon Hunter Rare Fel spell with Lifesteal (printed):
            // Deal $4 damage to a minion. Put a random Demon that costs (5) or more on top of your deck.
            Add(110767, "WORK_014", card =>
            {
                RequireSpell(card, "WORK_014", 2, CardClass.DEMONHUNTER, Rarity.RARE, 7);
                Require(card[GameTag.LIFESTEAL] == 1, "WORK_014", "Lifesteal spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(DemonicDeal) };
            });

            // [WORK_021] Reserved Spot — 3-mana Warrior Rare spell:
            // Give a random minion in your hand +4/+4 (WORK_021e). If it's the only minion there, also reduce its Cost by (2).
            Add(110780, "WORK_021", card =>
            {
                RequireSpell(card, "WORK_021", 3, CardClass.WARRIOR, Rarity.RARE, 0);
                card.Power = new Power { PowerTask = new CustomTask(ReservedSpot) };
            });
            // [WORK_021e] Reserved — +4/+4.
            Add(117638, "WORK_021e", card =>
            {
                RequireEnchant(card, "WORK_021e", CardClass.WARRIOR, "Reserved");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(4)) };
            });

            // [WORK_063] Portalmancer Skyla — 6-mana 4/5 Mage Legendary (Rogue Tourist):
            // Battlecry: Swap the Costs of the lowest and highest Cost spells in your hand.
            Add(110965, "WORK_063", card =>
            {
                Require(card, "WORK_063", CardType.MINION, 6, 4, 5, CardClass.MAGE, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "WORK_063", "Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(PortalmancerSkyla) };
            });

            // [WORK_024] Handle with Bear — 2-mana Druid Rare Nature spell:
            // Get two 3/3 Careful Bears with Taunt (WORK_024t). Each turn they are in your hand, they gain +1/+1.
            Add(110786, "WORK_024", card =>
            {
                RequireSpell(card, "WORK_024", 2, CardClass.DRUID, Rarity.RARE, 4);
                card.Power = new Power { PowerTask = new AddCardTo("WORK_024t", EntityType.HAND, 2) };
            });
            // [WORK_024t] Careful Bear — 3-mana 3/3 Druid Beast token with Taunt:
            // At the start of your turn, if this is in your hand, gain +1/+1 (WORK_024te). The pinned facts row omits
            // the printed TAUNT tag, so the script pins it through Card.SetPrintedTaunt.
            Add(110787, "WORK_024t", card =>
            {
                RequireToken(card, "WORK_024t", CardType.MINION, 3, 3, 3, CardClass.DRUID);
                Require(card.IsRace(Race.BEAST), "WORK_024t", "Beast token");
                card.SetPrintedTaunt();
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.FRIENDLY,
                        OwnerCondition = new SelfCondition(owner => owner is IPlayable card && card.Zone == card.Controller.HandZone),
                        SingleTask = new AddEnchantmentTask("WORK_024te", EntityType.SOURCE)
                    }
                };
            });
            // [WORK_024te] Careful — +1/+1.
            Add(110788, "WORK_024te", card =>
            {
                RequireEnchant(card, "WORK_024te", CardClass.NEUTRAL, "Careful");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [VAC_526] Char — 4-mana Warrior Rare Fire spell:
            // Deal $7 damage to a minion. Give a random minion in your hand stats equal to the excess damage.
            // Excess is the resolved damage beyond the minion's pre-hit Health (VAC_526e +1/+1 per point).
            Add(106379, "VAC_526", card =>
            {
                RequireSpell(card, "VAC_526", 4, CardClass.WARRIOR, Rarity.RARE, 2);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(Char) };
            });
            // [VAC_526e] Toasty — +1/+1 per point of excess damage.
            Add(106380, "VAC_526e", card =>
            {
                RequireEnchant(card, "VAC_526e", CardClass.NEUTRAL, "Toasty");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [VAC_533] Food Fight — 3-mana Warrior Epic spell:
            // Summon a 0/4 Entrée for your opponent. When it dies, summon a minion from your deck.
            Add(106390, "VAC_533", card =>
            {
                RequireSpell(card, "VAC_533", 3, CardClass.WARRIOR, Rarity.EPIC, 0);
                card.Power = new Power { PowerTask = new SummonOpTask("VAC_533t") };
            });
            // [VAC_533t] Entrée — 3-mana 0/4 Warrior token: Deathrattle: Your opponent summons a minion from their deck.
            Add(106391, "VAC_533t", card =>
            {
                RequireToken(card, "VAC_533t", CardType.MINION, 3, 0, 4, CardClass.WARRIOR);
                Require(card.Deathrattle, "VAC_533t", "Deathrattle token");
                card.Power = new Power { DeathrattleTask = new CustomTask(EntreeDeathrattle) };
            });

            // [VAC_924] Weapons Attendant — 6-mana 6/4 Neutral Common Pirate:
            // Battlecry: If you control another Pirate, equip a random weapon from your deck.
            Add(106580, "VAC_924", card =>
            {
                Require(card, "VAC_924", CardType.MINION, 6, 6, 4, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.BATTLECRY] == 1, "VAC_924", "Pirate Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(WeaponsAttendant) };
            });

            // [VAC_421] Snoozin' Zookeeper — 7-mana 5/8 Neutral Common Beast:
            // Battlecry: Summon an 8/8 Beast for your opponent. It attacks all of their minions.
            Add(106720, "VAC_421", card =>
            {
                Require(card, "VAC_421", CardType.MINION, 7, 5, 8, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1, "VAC_421", "Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(SnoozinZookeeper) };
            });
            // [VAC_421t] Rampaging Beast — 8-mana 8/8 Neutral Beast token.
            Add(106721, "VAC_421t", card =>
            {
                RequireToken(card, "VAC_421t", CardType.MINION, 8, 8, 8, CardClass.NEUTRAL);
                Require(card.IsRace(Race.BEAST), "VAC_421t", "Beast token");
                card.Power = new Power();
            });

            // [WORK_041] Busy Peon — 2-mana 2/3 Neutral Common:
            // Deathrattle: Your next location costs (2) less. Attaches the printed WORK_041e controller enchantment:
            // a hand cost aura for Location cards, consumed by the first friendly Location played.
            Add(110855, "WORK_041", card =>
            {
                Require(card, "WORK_041", CardType.MINION, 2, 2, 3, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.Deathrattle, "WORK_041", "Deathrattle body");
                card.Power = new Power { DeathrattleTask = new AddEnchantmentTask("WORK_041e", EntityType.CONTROLLER) };
            });
            // [WORK_041e] Zug Zug — Costs (2) less (Location cards in hand while active).
            Add(110856, "WORK_041e", card =>
            {
                RequireEnchant(card, "WORK_041e", CardClass.HUNTER, "Zug Zug");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                    {
                        Condition = new SelfCondition(p => p.Card.Type == CardType.LOCATION)
                    },
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card.Type == CardType.LOCATION),
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                };
            });

            // [VAC_324] Matching Outfits — 4-mana Shaman Common spell:
            // Transform a minion into a random one that costs (1) more, then summon a copy of it.
            // Uses the shared TransformMinionTask.Candidates evolve bands (Cost+1) and Generic.TransformBlock; the copy
            // is then summoned for the spell's controller.
            Add(106535, "VAC_324", card =>
            {
                RequireSpell(card, "VAC_324", 4, CardClass.SHAMAN, Rarity.COMMON, 0);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(MatchingOutfits) };
            });

            // [VAC_450] Carefree Cookie — 3-mana 2/2 Shaman Legendary Murloc:
            // After a friendly minion dies, summon a random minion that costs (1) more.
            // DEATH(MINIONS) hands the dying friendly minion as the event target; the Summon generation pool supplies
            // a random minion one printed Cost higher than the dead minion.
            Add(108965, "VAC_450", card =>
            {
                Require(card, "VAC_450", CardType.MINION, 3, 2, 2, CardClass.SHAMAN, Rarity.LEGENDARY);
                Require(card.IsRace(Race.MURLOC) && card[GameTag.TRIGGER_VISUAL] == 1, "VAC_450", "Murloc trigger");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEATH)
                    {
                        TriggerSource = TriggerSource.MINIONS,
                        SingleTask = new CustomTask(CarefreeCookie)
                    }
                };
            });

            // ================================================================ Locations, brochures and combat modifiers

            // [VAC_506] Cruise Captain Lora — 6-mana 4/5 Druid Legendary Pirate:
            // Battlecry: Summon 2 random locations. Two independent random picks from the live Hand generation pool,
            // filtered to collectible implemented locations, enter play through Generic.PlayLocation(automatic)
            // so their triggers/auras are armed without firing play events.
            Add(105546, "VAC_506", card =>
            {
                Require(card, "VAC_506", CardType.MINION, 6, 4, 5, CardClass.DRUID, Rarity.LEGENDARY);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.BATTLECRY] == 1, "VAC_506", "Pirate Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(CruiseCaptainLora) };
            });

            // [VAC_529] Scrapbooking Student — 5-mana 5/5 Neutral Common:
            // Battlecry: Summon a copy of a friendly location. Targets only friendly active locations through the
            // new LocationTargetKind.FriendlyLocation branch; the copy is the shared Copy(Zone.PLAY) BoardObject
            // path (same remaining Durability/state) with the copied location's triggers and auras re-armed.
            Add(106385, "VAC_529", card =>
            {
                Require(card, "VAC_529", CardType.MINION, 5, 5, 5, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1, "VAC_529", "Battlecry body");
                card.Power = new Power
                {
                    BattlecryLocationTarget = LocationTargetKind.FriendlyLocation,
                    PowerTask = new CustomTask(ScrapbookingStudent)
                };
            });

            // [VAC_931] Skirting Death — 3-mana Demon Hunter Rare Shadow spell:
            // Choose a minion. This turn, your hero steals 4 Attack from it. VAC_931e applies -4 Attack this turn to
            // the target; the hero gains VAC_931e1 (+1 Attack this turn) once per Attack actually lost (capped by the
            // minion's current Attack), so a 2-Attack minion yields +2 and a 7-Attack minion yields +4.
            Add(106616, "VAC_931", card =>
            {
                RequireSpell(card, "VAC_931", 3, CardClass.DEMONHUNTER, Rarity.RARE, 6);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(SkirtingDeath) };
            });
            // [VAC_931e] Skirting Death — -4 Attack this turn.
            Add(106617, "VAC_931e", card =>
            {
                RequireEnchant(card, "VAC_931e", CardClass.DEMONHUNTER, "Skirting Death");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(-4)) { IsOneTurnEffect = true } };
            });
            // [VAC_931e1] Skirted — +1 Attack this turn (one copy per stolen Attack point).
            Add(110684, "VAC_931e1", card =>
            {
                RequireEnchant(card, "VAC_931e1", CardClass.DEMONHUNTER, "Skirted");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) { IsOneTurnEffect = true } };
            });

            // [VAC_936] Octo-masseuse — 4-mana 1/8 Neutral Rare Beast: Deals octuple damage to minions.
            // Passive combat/damage rule: WildEffectHooks.DamageToMinion -> ModifyDamageToMinion multiplies by 8 any
            // outgoing damage from this unsilenced minion to a minion (heroes keep the printed 1).
            Add(106718, "VAC_936", card =>
            {
                Require(card, "VAC_936", CardType.MINION, 4, 1, 8, CardClass.NEUTRAL, Rarity.RARE);
                Require(card.IsRace(Race.BEAST), "VAC_936", "Beast body");
                card.Power = new Power();
            });

            // [WORK_043] Travelmaster Dungar — 10-mana 3/3 Neutral Legendary:
            // Battlecry: Summon three minions from your deck that are from different expansions. Random expansion
            // groups (by printed Card.Set) are picked without repetition, then one random minion of each group is
            // removed from the deck and summoned.
            Add(110859, "WORK_043", card =>
            {
                Require(card, "WORK_043", CardType.MINION, 10, 3, 3, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "WORK_043", "Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(TravelmasterDungar) };
            });

            // [VAC_926] Cliff Dive — 6-mana Demon Hunter Rare spell:
            // Summon 2 minions from your deck and give them Rush. They go back at the end of your turn.
            // Two random deck minions are removed and summoned; each gets RUSH this turn through the keyword-gain
            // readiness path and the printed VAC_926e Bungee Jumping enchantment, whose TURN_END trigger shuffles
            // the minion back into its owner's deck through MoveToDeck.
            Add(106583, "VAC_926", card =>
            {
                RequireSpell(card, "VAC_926", 6, CardClass.DEMONHUNTER, Rarity.EPIC, 0);
                card.Power = new Power { PowerTask = new CustomTask(CliffDive) };
            });
            // [VAC_926e] Bungee Jumping — Returns to deck at end of turn.
            Add(111677, "VAC_926e", card =>
            {
                RequireEnchant(card, "VAC_926e", CardClass.NEUTRAL, "Bungee Jumping");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        RemoveAfterTriggered = true,
                        SingleTask = new CustomTask(BungeeJumpingReturn)
                    }
                };
            });

            // ---- Brochure cycle: each physical card flips into its counterpart at the start of its controller's
            // turn while held in hand (TURN_START / TriggerActivation.HAND / OwnerCondition hand check), via the
            // shared Generic.ChangeEntityBlock in-hand transform which re-activates the counterpart's hand trigger.

            // [WORK_017] Silvermoon Brochure — 2-mana Priest Rare Holy spell:
            // Give a minion Immune this turn (WORK_017e) and +2/+2 (WORK_017e2). Flips each turn.
            Add(110771, "WORK_017", card =>
            {
                RequireSpell(card, "WORK_017", 2, CardClass.PRIEST, Rarity.RARE, 5);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    Trigger = FlipEachTurnTrigger(),
                    PowerTask = ComplexTask.Create(
                        new AddEnchantmentTask("WORK_017e2", EntityType.TARGET),
                        new AddEnchantmentTask("WORK_017e", EntityType.TARGET))
                };
            });
            // [WORK_017t] Gilneas Brochure — 2-mana Priest Rare Shadow spell:
            // Silence a minion and give it -2/-2 (WORK_017te). Flips each turn.
            Add(112379, "WORK_017t", card =>
            {
                RequireToken(card, "WORK_017t", CardType.SPELL, 2, 0, 0, CardClass.PRIEST, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 6 && card.Name == "Gilneas Brochure", "WORK_017t", "Gilneas Brochure token");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    Trigger = FlipEachTurnTrigger(),
                    PowerTask = ComplexTask.Create(
                        new SilenceTask(EntityType.TARGET),
                        new AddEnchantmentTask("WORK_017te", EntityType.TARGET))
                };
            });
            // [WORK_017e] In Flight — Immune this turn.
            Add(110770, "WORK_017e", card =>
            {
                RequireEnchant(card, "WORK_017e", CardClass.NEUTRAL, "In Flight");
                card.Power = new Power { Enchant = new Enchant(Effects.Immune) { IsOneTurnEffect = true } };
            });
            // [WORK_017e2] Silvermoon Souvenir — +2/+2.
            Add(112378, "WORK_017e2", card =>
            {
                RequireEnchant(card, "WORK_017e2", CardClass.NEUTRAL, "Silvermoon Souvenir");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });
            // [WORK_017te] Gilnean Curse — -2/-2.
            Add(112380, "WORK_017te", card =>
            {
                RequireEnchant(card, "WORK_017te", CardClass.NEUTRAL, "Gilnean Curse");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(-2)) };
            });

            // [WORK_030] Icecrown Brochure — 2-mana Shaman Rare Frost spell:
            // Deal $3 damage to a minion and Freeze its neighbors. Flips each turn.
            Add(110848, "WORK_030", card =>
            {
                RequireSpell(card, "WORK_030", 2, CardClass.SHAMAN, Rarity.RARE, 3);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { Trigger = FlipEachTurnTrigger(), PowerTask = new CustomTask(IcecrownBrochure) };
            });
            // [WORK_030t] Blackrock Brochure — 2-mana Shaman Rare Fire spell:
            // Deal $3 damage to a minion and $1 to its neighbors. Flips each turn.
            Add(110847, "WORK_030t", card =>
            {
                RequireToken(card, "WORK_030t", CardType.SPELL, 2, 0, 0, CardClass.SHAMAN, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 2 && card.Name == "Blackrock Brochure", "WORK_030t", "Blackrock Brochure token");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { Trigger = FlipEachTurnTrigger(), PowerTask = new CustomTask(BlackrockBrochure) };
            });

            // [WORK_050] Un'Goro Brochure — 4-mana Druid Common Nature spell:
            // Draw two minions. Give them +2/+2 (WORK_050e). Flips each turn.
            Add(110882, "WORK_050", card =>
            {
                RequireSpell(card, "WORK_050", 4, CardClass.DRUID, Rarity.COMMON, 4);
                card.Power = new Power { Trigger = FlipEachTurnTrigger(), PowerTask = new CustomTask(UngoroBrochure) };
            });
            // [WORK_050t] Dalaran Brochure — 4-mana Druid Common Arcane spell:
            // Draw two spells. They cost (1) less. Flips each turn.
            Add(112389, "WORK_050t", card =>
            {
                RequireToken(card, "WORK_050t", CardType.SPELL, 4, 0, 0, CardClass.DRUID, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 1 && card.Name == "Dalaran Brochure", "WORK_050t", "Dalaran Brochure token");
                card.Power = new Power { Trigger = FlipEachTurnTrigger(), PowerTask = new CustomTask(DalaranBrochure) };
            });
            // [WORK_050e] Exotic Destination — +2/+2.
            Add(112388, "WORK_050e", card =>
            {
                RequireEnchant(card, "WORK_050e", CardClass.NEUTRAL, "Exotic Destination");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // ================================================================ Damage caps, excess damage and hand/deck utilities

            // [VAC_527] Draconic Delicacy — 8-mana 6/6 Warrior Rare Dragon with Rush and Elusive (client tag 1211):
            // Can only take 1 damage at a time. The WildEffectHooks.DamageToMinion modifier caps incoming minion damage
            // to 1 for this unsilenced minion (after source multipliers such as VAC_936).
            Add(106381, "VAC_527", card =>
            {
                Require(card, "VAC_527", CardType.MINION, 8, 6, 6, CardClass.WARRIOR, Rarity.EPIC);
                Require(card.IsRace(Race.DRAGON) && card[GameTag.RUSH] == 1 && card.Tags.ContainsKey((GameTag)1211),
                    "VAC_527", "Rush Elusive Dragon");
                card.Power = new Power();
            });

            // [WORK_008] Fine Print — 4-mana Warlock Rare Shadow spell:
            // Deal $4 damage to all minions. Excess damage beyond each minion's pre-hit Health is summed and dealt to
            // the caster's hero (shielded/immune/surviving minions contribute no excess).
            Add(110760, "WORK_008", card =>
            {
                RequireSpell(card, "WORK_008", 4, CardClass.WARLOCK, Rarity.RARE, 6);
                card.Power = new Power { PowerTask = new CustomTask(FinePrint) };
            });

            // [VAC_524] King Tide — 4-mana 4/4 Mage Legendary:
            // Battlecry: Both players' spells cost (5) until the end of your next turn.
            // VAC_524e Waveriding (caster) and VAC_524e2 Waveriding Rival (opponent) are controller enchantments with a
            // HAND SetCost(5) aura restricted to spells; the caster's own TURN_END trigger removes both once the
            // caster's next turn (castTurn + 2) ends.
            Add(106375, "VAC_524", card =>
            {
                Require(card, "VAC_524", CardType.MINION, 4, 4, 4, CardClass.MAGE, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "VAC_524", "Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(KingTide) };
            });
            // [VAC_524e] Waveriding — All spells cost (5).
            Add(106376, "VAC_524e", card =>
            {
                RequireEnchant(card, "VAC_524e", CardClass.MAGE, "Waveriding");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.SetCost(5)) { Condition = SelfCondition.IsSpell },
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(KingTideExpire)
                    }
                };
            });
            // [VAC_524e2] Waveriding Rival — All spells cost (5) (the opponent's half of King Tide).
            Add(109149, "VAC_524e2", card =>
            {
                RequireEnchant(card, "VAC_524e2", CardClass.MAGE, "Waveriding Rival");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.SetCost(5)) { Condition = SelfCondition.IsSpell }
                };
            });

            // [VAC_948] Hydration Station — 8-mana Druid Rare spell:
            // Resurrect three of your different highest Cost Taunt minions. Distinct card identities in the friendly
            // graveyard are ordered by printed Cost and up to three fresh copies are summoned.
            Add(107856, "VAC_948", card =>
            {
                RequireSpell(card, "VAC_948", 8, CardClass.DRUID, Rarity.RARE, 0);
                card.Power = new Power { PowerTask = new CustomTask(HydrationStation) };
            });

            // [WORK_004] Agency Espionage — 4-mana Rogue Rare spell:
            // Shuffle a card from each other class into your deck. They cost (1). Draw one.
            // One random implemented collectible card of each class other than the caster's is shuffled into the deck
            // and receives the printed WORK_004e Espionage! cost-(1) enchantment; the controller then draws one card.
            Add(110754, "WORK_004", card =>
            {
                RequireSpell(card, "WORK_004", 4, CardClass.ROGUE, Rarity.RARE, 0);
                card.Power = new Power { PowerTask = new CustomTask(AgencyEspionage) };
            });
            // [WORK_004e] Espionage! — Costs (1).
            Add(110755, "WORK_004e", card =>
            {
                RequireEnchant(card, "WORK_004e", CardClass.NEUTRAL, "Espionage!");
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(1)) };
            });

            // [WORK_020] Monkey Business — 4-mana Hunter Rare spell:
            // Add 8 Bananas (the classic EX1_014t Bananas card) to your hand. Any that can't fit (hand cap 10) are
            // randomly fed to friendly minions in play, each granting EX1_014te (+1/+1).
            Add(110776, "WORK_020", card =>
            {
                RequireSpell(card, "WORK_020", 4, CardClass.HUNTER, Rarity.RARE, 0);
                card.Power = new Power { PowerTask = new CustomTask(MonkeyBusiness) };
            });

            // ================================================================ Lifesteal grants, weapon upkeep, streaks and eruptions

            // [VAC_919] Lifeguard — 4-mana 2/7 Paladin Rare with Taunt:
            // Battlecry: The next spell you cast has Lifesteal. Attaches VAC_919e Protection to the controller; the
            // HealingRules.BeginDamage hook treats the next spell as having Lifesteal while that enchantment is present,
            // and VAC_919e's AFTER_CAST trigger removes it once any friendly spell finishes casting.
            Add(106439, "VAC_919", card =>
            {
                Require(card, "VAC_919", CardType.MINION, 4, 2, 7, CardClass.PALADIN, Rarity.RARE);
                Require(card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1, "VAC_919", "Taunt Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(LifeguardBattlecry) };
            });
            // [VAC_919e] Protection — Your next spell has Lifesteal.
            Add(106549, "VAC_919e", card =>
            {
                RequireEnchant(card, "VAC_919e", CardClass.PALADIN, "Protection");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = RemoveEnchantmentTask.Task
                    }
                };
            });

            // [VAC_932] Climbing Hook — 6-mana 5/2 Demon Hunter Epic weapon:
            // Doesn't lose Durability while you control a minion with 5 or more Attack. Attack.cs asks the
            // WildEffectHooks.PreventWeaponDurabilityLoss hook before spending weapon Durability.
            Add(106618, "VAC_932", card =>
            {
                Require(card, "VAC_932", CardType.WEAPON, 6, 5, 2, CardClass.DEMONHUNTER, Rarity.EPIC);
                card.Power = new Power();
            });

            // [VAC_442] Lamplighter — 4-mana 4/3 Neutral Common Elemental:
            // Battlecry: Deal @ damage (Improved by each turn in a row you've played an Elemental).
            // Printed script value 1 is the base; each consecutive Elemental turn adds 1. The current turn counts because
            // Lamplighter itself is an Elemental being played, so the minimum is 2. The target may be any character.
            Add(108328, "VAC_442", card =>
            {
                Require(card, "VAC_442", CardType.MINION, 4, 4, 3, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "VAC_442", "Elemental Battlecry");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(Lamplighter) };
            });

            // [VAC_946] Terrible Chef — 3-mana 2/1 Neutral Common:
            // Battlecry: Summon a 0/2 Nerubian Egg (the classic FP1_007). Deathrattle: Destroy it.
            // The summoned Egg carries CREATOR/DISPLAYED_CREATOR = this Chef's entity id so its Deathrattle destroys the
            // exact Egg it created (leaving other Eggs alone) and lets the Egg's own Deathrattle hatch the 4/4 Nerubian.
            Add(107822, "VAC_946", card =>
            {
                Require(card, "VAC_946", CardType.MINION, 3, 2, 1, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1 && card.Deathrattle, "VAC_946", "Battlecry Deathrattle body");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(TerribleChefBattlecry),
                    DeathrattleTask = new CustomTask(TerribleChefDeathrattle)
                };
            });

            // [VAC_321] Incindius — 7-mana 2/10 Neutral Legendary Elemental:
            // Battlecry: Shuffle 5 Eruptions (VAC_321t) into your deck. At the end of your turn, upgrade your Eruptions.
            // Each Eruption stores its damage in TAG_SCRIPT_DATA_NUM_1 (printed value 1); Incindius's TURN_END trigger
            // increments every Eruption in the controller's deck and hand. An Eruption is Casts When Drawn: its
            // PowerTask deals that much spell-damage-scaled damage to all enemies, and its TopdeckTask plays it (spell)
            // and draws the replacement through the established Casts-When-Drawn pattern.
            Add(106301, "VAC_321", card =>
            {
                Require(card, "VAC_321", CardType.MINION, 7, 2, 10, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card.IsRace(Race.ELEMENTAL), "VAC_321", "Elemental body");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(IncindiusBattlecry),
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(IncindiusUpgrade)
                    }
                };
            });
            // [VAC_321t] Eruption — 1-mana Neutral Fire spell token: Casts When Drawn. Deal $@ damage to all enemies.
            Add(106364, "VAC_321t", card =>
            {
                Require(card.Id == "VAC_321t" && card.Name == "Eruption" && card.Type == CardType.SPELL && card.Cost == 1 &&
                    card.Rarity == Rarity.INVALID && (int)card.Set == SetId && !card.Collectible &&
                    card[GameTag.CASTSWHENDRAWN] == 1 && card[GameTag.SPELL_SCHOOL] == 2 &&
                    card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "VAC_321t", "Eruption token");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(EruptionDamage),
                    TopdeckTask = ComplexTask.Create(new IncludeTask(EntityType.SOURCE), new PlayTask(PlayType.SPELL), new DrawTask())
                };
            });

            // ================================================================ Stat-gain listeners, held-spell history and Cheese

            // [VAC_920] Service Ace — 2-mana 2/3 Paladin Epic:
            // After this minion gains Attack, reduce the Cost of the highest Cost card in your hand by (1).
            // StatGainRules.DeclareListener is the shared stat-change listener registry (same mechanism as Wickerfang /
            // Dalaran Champion); each Attack gain while Service Ace is on the board adds VAC_920e Excellent Service
            // (ReduceCost(1)) to one highest-Current-Cost card in hand (ties chosen uniformly by game RNG).
            Add(106442, "VAC_920", card =>
            {
                Require(card, "VAC_920", CardType.MINION, 2, 2, 3, CardClass.PALADIN, Rarity.EPIC);
                Require(card[GameTag.TRIGGER_VISUAL] == 1, "VAC_920", "trigger body");
                card.Power = new Power();
                StatGainRules.DeclareListener(card, (ace, gain) =>
                {
                    if (gain.TargetId != ace.Id || gain.Attack <= 0 || ace.Controller == null || ace.Zone != ace.Controller.BoardZone) return;
                    var hand = ace.Controller.HandZone.Where(c => c != null && c.Zone == ace.Controller.HandZone).ToArray();
                    if (hand.Length == 0) return;
                    int highest = hand.Max(c => c.Cost);
                    var tied = hand.Where(c => c.Cost == highest).ToArray();
                    IPlayable pick = tied.Length == 1 ? tied[0] : tied[ace.Game.Random.Next(tied.Length)];
                    if (tied.Length > 1) ace.Game.OnRandomHappened(true);
                    Generic.AddEnchantmentBlock(ace.Game, Cards.FromId("VAC_920e"), ace, pick);
                });
            });
            // [VAC_920e] Excellent Service — Costs less.
            Add(110733, "VAC_920e", card =>
            {
                RequireEnchant(card, "VAC_920e", CardClass.PALADIN, "Excellent Service");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
            });

            // [VAC_304] Tidepool Pupil — 2-mana 2/2 Neutral Common:
            // Battlecry: If you've cast 3 spells while holding this, Discover one of them.
            // The card's latest HandEnteredFact sequence anchors the residence; completed player casts by the same
            // controller after that sequence are the spells cast while holding it. With at least 3 such casts, the
            // first three cast spells are offered through the shared custom-pool Discover engine.
            Add(106306, "VAC_304", card =>
            {
                Require(card, "VAC_304", CardType.MINION, 2, 2, 2, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1, "VAC_304", "Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(TidepoolPupil) };
            });

            // [VAC_945] Party Planner Vona — 6-mana 4/4 Warlock Legendary:
            // Battlecry: If you've taken 8 damage on your turns, summon Ourobos.
            // Sums DamageResolvedHistoryFact.Amount where the victim is the controller's hero and the active controller
            // is the controller (damage taken during their own turns); at 8 or more, summon VAC_945t Ourobos.
            Add(107816, "VAC_945", card =>
            {
                Require(card, "VAC_945", CardType.MINION, 6, 4, 4, CardClass.WARLOCK, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "VAC_945", "Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(PartyPlannerVona) };
            });
            // [VAC_945t] Ourobos, World Serpent — 8-mana 8/8 Warlock Beast token: Taunt. Deathrattle: Give a minion in
            // your hand "Deathrattle: Summon Ourobos." (VAC_945e Necessary Expenditures).
            Add(110862, "VAC_945t", card =>
            {
                RequireToken(card, "VAC_945t", CardType.MINION, 8, 8, 8, CardClass.WARLOCK);
                Require(card.IsRace(Race.BEAST) && card[GameTag.TAUNT] == 1 && card.Deathrattle, "VAC_945t", "Taunt Deathrattle Beast token");
                card.Power = new Power { DeathrattleTask = new CustomTask(OurobosDeathrattle) };
            });
            // [VAC_945e] Necessary Expenditures — Deathrattle: Summon Ourobos, World Serpent.
            Add(107818, "VAC_945e", card =>
            {
                RequireEnchant(card, "VAC_945e", CardClass.WARLOCK, "Necessary Expenditures");
                card.Power = new Power { DeathrattleTask = new SummonTask("VAC_945t", SummonSide.DEATHRATTLE) };
            });

            // [VAC_955] Gorgonzormu — 3-mana 3/3 Neutral Legendary Dragon:
            // Battlecry: Get a 2-Cost Cheese that summons three 1-Cost minions. It upgrades each turn.
            // The Delicious Cheese token (VAC_955t / VAC_955t) stores its minion Cost in
            // TAG_SCRIPT_DATA_NUM_1 (printed 1) and always costs that value + 1. A HAND TURN_START trigger (same pattern
            // as the Brochure flip) increments both: 2-Cost/1-Cost -> 3-Cost/2-Cost -> 4-Cost/3-Cost. Casting it summons
            // three random implemented minions of exactly that Cost from the Summon generation pool.
            Add(108346, "VAC_955", card =>
            {
                Require(card, "VAC_955", CardType.MINION, 3, 3, 3, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card.IsRace(Race.DRAGON) && card[GameTag.BATTLECRY] == 1, "VAC_955", "Dragon Battlecry");
                card.Power = new Power { PowerTask = new AddCardTo("VAC_955t", EntityType.HAND) };
            });
            // [VAC_955t] Delicious Cheese — 2-Cost Neutral spell token: Summon three random @-Cost minions.
            Add(109395, "VAC_955t", card =>
            {
                RequireToken(card, "VAC_955t", CardType.SPELL, 2, 0, 0, CardClass.NEUTRAL);
                Require(card.Name == "Delicious Cheese" && card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "VAC_955t", "Delicious Cheese token");
                card.Power = new Power
                {
                    Trigger = CheeseUpgradeTrigger(),
                    PowerTask = new CustomTask(DeliciousCheese)
                };
            });

            // ================================================================ Dormant sleepers and replay history

            // [VAC_511] Dozing Dragon — 5-mana 3/5 Druid Rare Dragon:
            // Dormant for 2 turns. While Dormant, summon a 3/5 Dragon with Taunt at the end of your turn.
            // Uses the shared intrinsic DormantDefinition: timed sleep (2 turns, condition helper VAC_511e2 Sleepy) with
            // while-dormant actor VAC_511e Oversleeping whose TURN_END trigger summons VAC_511t Restless Whelp for the
            // controller while the parent remains Dormant (pattern of Ancient of Yore's while-dormant listener).
            Add(105810, "VAC_511", card =>
            {
                Require(card, "VAC_511", CardType.MINION, 5, 3, 5, CardClass.DRUID, Rarity.RARE);
                Require(card.IsRace(Race.DRAGON), "VAC_511", "Dragon body");
                card.Dormant = new DormantDefinition(2, "VAC_511e2", "VAC_511e");
                card.Power = new Power();
            });
            // [VAC_511e2] Sleepy — Dormant. Awaken in @ turns (display helper for the 2-turn timer; tag 451 = 2).
            Add(108946, "VAC_511e2", card =>
            {
                RequireEnchant(card, "VAC_511e2", CardClass.DRUID, "Sleepy");
                card.Power = new Power();
            });
            // [VAC_511e] Oversleeping — End of turn summon (while-dormant listener).
            Add(105811, "VAC_511e", card =>
            {
                RequireEnchant(card, "VAC_511e", CardClass.DRUID, "Oversleeping");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(OversleepingSummon)
                    }
                };
            });
            // [VAC_511t] Restless Whelp — 4-mana 3/5 Druid Dragon token with Taunt.
            Add(108947, "VAC_511t", card =>
            {
                RequireToken(card, "VAC_511t", CardType.MINION, 4, 3, 5, CardClass.DRUID);
                Require(card.IsRace(Race.DRAGON) && card[GameTag.TAUNT] == 1, "VAC_511t", "Taunt Dragon token");
                card.Power = new Power();
            });

            // [VAC_415] Sasquawk — 7-mana 4/5 Hunter Legendary Beast:
            // Battlecry: Repeat each card you played last turn. HistoryFacts PreviousTurnOf(controller) defines the
            // controller's most recent completed turn; every card played in that window (ordered by play sequence) is
            // replayed as a fresh automatic play through AutoPlayRules.Play, with Battlecries activated for Battlecry
            // cards (same automatic-play/cast engine used by automatic spell effects).
            Add(106671, "VAC_415", card =>
            {
                Require(card, "VAC_415", CardType.MINION, 7, 4, 5, CardClass.HUNTER, Rarity.LEGENDARY);
                Require(card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1, "VAC_415", "Beast Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(Sasquawk) };
            });

            // [VAC_961] Pet Parrot — 2-mana 1/1 Hunter Common Beast:
            // Battlecry: Repeat the last 1-Cost card you played. The controller's most recent recorded play whose paid
            // Cost was 1 is replayed as a fresh automatic play (AutoPlayRules.Play); non-1-Cost plays after it are skipped.
            Add(109326, "VAC_961", card =>
            {
                Require(card, "VAC_961", CardType.MINION, 2, 1, 1, CardClass.HUNTER, Rarity.COMMON);
                Require(card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1, "VAC_961", "Beast Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(PetParrot) };
            });

            // [VAC_333] Conniving Conman — 4-mana 4/4 Rogue Rare Pirate:
            // Battlecry: Replay the last card you played from another class. Walks the controller's plays backwards and
            // picks the most recent card whose printed class is neither the hero's class nor Neutral; replays it through
            // AutoPlayRules.Play (same automatic play/cast path as VAC_415/VAC_961).
            Add(107759, "VAC_333", card =>
            {
                Require(card, "VAC_333", CardType.MINION, 4, 4, 4, CardClass.ROGUE, Rarity.RARE);
                Require(card.IsRace(Race.PIRATE) && card[GameTag.BATTLECRY] == 1, "VAC_333", "Pirate Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(ConnivingConman) };
            });

            // [VAC_406] Sleepy Resident — 4-mana 3/5 Neutral Common with Taunt:
            // Deathrattle: ALL other minions fall asleep. In the same sense as Sunstruck Henchman's "fall asleep", each
            // other minion currently in play becomes exhausted (IsExhausted = true) so it cannot attack; minions recover
            // when their controller's next turn begins through the normal turn-start exhaustion reset.
            Add(106542, "VAC_406", card =>
            {
                Require(card, "VAC_406", CardType.MINION, 4, 3, 5, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.TAUNT] == 1 && card.Deathrattle, "VAC_406", "Taunt Deathrattle body");
                card.Power = new Power { DeathrattleTask = new CustomTask(SleepyResidentDeathrattle) };
            });

            // [VAC_407] Chatty Macaw — 3-mana 3/3 Hunter Epic Beast:
            // Battlecry: Repeat the last spell you cast at an enemy (at a random enemy if possible).
            // PlayerActionFact (Kind=PlayCard) records the source spell and its chosen target id; the most recent such play
            // whose source is an implemented Spell and whose target was an enemy character is replayed through
            // AutoPlayRules.Play(..., preferEnemies: true), which selects a random enemy target when one is legal.
            Add(106571, "VAC_407", card =>
            {
                Require(card, "VAC_407", CardType.MINION, 3, 3, 3, CardClass.HUNTER, Rarity.EPIC);
                Require(card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1, "VAC_407", "Beast Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(ChattyMacaw) };
            });

            // [VAC_443] Surfalopod — 5-mana 4/4 Mage Rare Beast:
            // Battlecry: The next spell you draw is Cast When Drawn. Attaches VAC_443e Ride the Wave to the controller.
            // Draw.cs consults WildEffectHooks.DrawnSpellAutoCast after a spell enters hand; the hook consumes
            // VAC_443e and Draw.cs then casts that spell automatically (preferEnemies random target) and draws a
            // replacement card. Non-spell draws leave the enchantment in place.
            Add(108348, "VAC_443", card =>
            {
                Require(card, "VAC_443", CardType.MINION, 5, 4, 4, CardClass.MAGE, Rarity.RARE);
                Require(card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1, "VAC_443", "Beast Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(SurfalopodBattlecry) };
            });
            // [VAC_443e] Ride the Wave — The next spell you draw is Cast When Drawn.
            Add(109394, "VAC_443e", card =>
            {
                RequireEnchant(card, "VAC_443e", CardClass.MAGE, "Ride the Wave");
                card.Power = new Power();
            });

            // ================================================================ Deck Discover buffs, Fortune copies and burning hand cards

            // [VAC_408] Birdwatching — 2-mana Hunter Rare spell:
            // Discover a minion from your deck. Give all copies of it +2/+1 (wherever they are).
            // A real Discover over the actual minions in the deck (DiscoverThenContinueTask DeckMinions/Select keeps the
            // chosen physical card in the deck); the continuation reads the chosen minion from stack.Playables and gives
            // every copy of that card identity in hand, deck and battlefield VAC_408e A Bird in the Hand (+2/+1).
            Add(106574, "VAC_408", card =>
            {
                RequireSpell(card, "VAC_408", 2, CardClass.HUNTER, Rarity.RARE, 0);
                card.Power = new Power
                {
                    PowerTask = new DecisionSpellTask("client/VAC_408/v1",
                        new DiscoverThenContinueTask(DiscoverEntitySource.DeckMinions, DiscoverEntityAction.Select),
                        new CustomTask(BirdwatchingBuff))
                };
            });
            // [VAC_408e] A Bird in the Hand — +2/+1.
            Add(114951, "VAC_408e", card =>
            {
                RequireEnchant(card, "VAC_408e", CardClass.HUNTER, "A Bird in the Hand");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) };
            });

            // [VAC_420] Narain Soothfancy — 4-mana 4/4 Priest Legendary:
            // Battlecry: Get two Fortunes that are copies of the top card of your deck.
            // The two Fortunes are created as two independent copies of the top deck card (Generic.Copy to HAND, the
            // official Fortune wrapper transforming into that top card); the top card stays in the deck.
            Add(106713, "VAC_420", card =>
            {
                Require(card, "VAC_420", CardType.MINION, 4, 4, 4, CardClass.PRIEST, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "VAC_420", "Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(NarainSoothfancy) };
            });

            // [WORK_026] Burndown — 3-mana Mage Rare Fire spell:
            // Draw 3 cards and light them on fire. In 3 turns, any still in hand are destroyed!
            // Uses the Keeper of Flame burning-card timer pattern: each drawn card that reaches hand receives the
            // printed WORK_026e2 on-fire marker and WORK_026e3 Engulfed in Flame timer (TURN_START, CopyHandTrigger,
            // ExpiresOnHandExit, script value 3 and play-turn generation); after three controller turn starts the card
            // is moved from hand to the graveyard. Playing or otherwise moving a lit card out of hand removes the timer.
            Add(110795, "WORK_026", card =>
            {
                RequireSpell(card, "WORK_026", 3, CardClass.MAGE, Rarity.RARE, 2);
                card.Power = new Power { PowerTask = new CustomTask(Burndown) };
            });
            // [WORK_026e2] This is Fine — This card is on fire! (visual marker; expires when leaving hand).
            Add(113340, "WORK_026e2", card =>
            {
                RequireEnchant(card, "WORK_026e2", CardClass.WARLOCK, "This is Fine");
                card.CopyHandTrigger = true;
                card.ExpiresOnHandExit = true;
                card.Power = new Power();
            });
            // [WORK_026e3] Engulfed in Flame — This card is on fire! (3-turn hand timer; destroys the card if still held).
            Add(123428, "WORK_026e3", card =>
            {
                RequireEnchant(card, "WORK_026e3", CardClass.WARLOCK, "Engulfed in Flame");
                card.CopyHandTrigger = true;
                card.ExpiresOnHandExit = true;
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        SingleTask = new CustomTask(BurningCardTick)
                    }
                };
            });

            // ================================================================ Character-target spell cost, Hero Discover

            // [VAC_558] Sea Shanty — 10-mana Paladin Epic spell:
            // Summon three 5/5 Pirates (VAC_558t Chorus Corsair). Costs (1) less for each spell you've cast on characters this game.
            // AdaptiveCostEffect subtracts the count of the controller's PlayCard player actions whose played card is a Spell
            // and whose recorded TargetId was a character (hero or minion, either side), maintained via ConsumesHistory.
            Add(109262, "VAC_558", card =>
            {
                RequireSpell(card, "VAC_558", 10, CardClass.PALADIN, Rarity.EPIC, 0);
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => SpellsCastOnCharacters(p.Game, p.Controller)),
                    PowerTask = new SummonTask("VAC_558t", 3)
                };
            });
            // [VAC_558t] Chorus Corsair — 5-mana 5/5 Paladin Pirate token.
            Add(109261, "VAC_558t", card =>
            {
                RequireToken(card, "VAC_558t", CardType.MINION, 5, 5, 5, CardClass.PALADIN);
                Require(card.IsRace(Race.PIRATE), "VAC_558t", "Pirate token");
                card.Power = new Power();
            });

            // [VAC_336] Maestra, Mask Merchant — 2-mana 3/2 Rogue Legendary (Warlock Tourist):
            // Battlecry: Discover a Hero card from the past (from another class). The live custom-pool Discover samples
            // three distinct implemented collectible Hero cards (CardType.HERO) whose class is neither the hero's class
            // nor Neutral; the chosen Hero card enters hand as a normal collectible card.
            Add(107764, "VAC_336", card =>
            {
                Require(card, "VAC_336", CardType.MINION, 2, 3, 2, CardClass.ROGUE, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "VAC_336", "Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(MaestraMaskMerchant) };
            });

            // [VAC_935] Carry-On Grub — 4-mana 5/4 Neutral Rare Beast:
            // Battlecry: Get a 1-Cost Suitcase. Pack the top 2 cards of your deck into it.
            // The top two deck cards are moved (as actual entities, preserving buffs/cost) into the controller's setaside
            // zone and their entity ids are stored in the Suitcase spell's script tags. Playing the Suitcase returns every
            // still-packed card from setaside to hand. Two packed cards use VAC_935t ("Get {0} and {1}."); zero/one uses
            // VAC_935t2 ("Get {0}.").
            Add(106715, "VAC_935", card =>
            {
                Require(card, "VAC_935", CardType.MINION, 4, 5, 4, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1, "VAC_935", "Beast Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(CarryOnGrub) };
            });
            // [VAC_935t] Carry-On Suitcase — 1-Cost Neutral spell token: Get {0} and {1}.
            Add(106716, "VAC_935t", card =>
            {
                RequireToken(card, "VAC_935t", CardType.SPELL, 1, 0, 0, CardClass.NEUTRAL);
                Require(card.Name == "Carry-On Suitcase", "VAC_935t", "Carry-On Suitcase token");
                card.Power = new Power { PowerTask = new CustomTask(CarryOnSuitcase) };
            });
            // [VAC_935t2] Carry-On Suitcase — 1-Cost Neutral spell token: Get {0}.
            Add(114077, "VAC_935t2", card =>
            {
                RequireToken(card, "VAC_935t2", CardType.SPELL, 1, 0, 0, CardClass.NEUTRAL);
                Require(card.Name == "Carry-On Suitcase", "VAC_935t2", "Carry-On Suitcase token");
                card.Power = new Power { PowerTask = new CustomTask(CarryOnSuitcase) };
            });

            // ================================================================ Rotating-cost tutor and Sandwich weapon

            // [WORK_006] Robocaller — 3-mana 3/2 Rogue Rare Mech:
            // Battlecry: Draw an {0}, {1}, and {2}-Cost card. (Numbers dialed randomly each turn!)
            // Printed script values 8, 8, 8 are the starting dial. While held in hand, a TURN_START hand trigger rerolls
            // all three tags to independent uniform values in 0..9 each of the controller's turns (game RNG recorded per
            // roll). The Battlecry then draws one random card of each dialed Cost from the deck, skipping costs with no
            // matching card and allowing repeated Costs/draws.
            Add(110757, "WORK_006", card =>
            {
                Require(card, "WORK_006", CardType.MINION, 3, 3, 2, CardClass.ROGUE, Rarity.RARE);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1, "WORK_006", "Mech Battlecry");
                Require(card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 8 && card[GameTag.TAG_SCRIPT_DATA_NUM_2] == 8 &&
                    card[GameTag.TAG_SCRIPT_DATA_NUM_3] == 8, "WORK_006", "initial dial 8,8,8");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.FRIENDLY,
                        OwnerCondition = new SelfCondition(owner => owner is IPlayable held && held.Zone == held.Controller.HandZone),
                        SingleTask = new CustomTask(RobocallerDial)
                    },
                    PowerTask = new CustomTask(RobocallerBattlecry)
                };
            });

            // [VAC_525] The Ryecleaver — 5-mana 4/2 Warrior Legendary weapon:
            // Battlecry and Deathrattle: Get a Slice of Bread. (Get 2 to Sandwich any minions in between!)
            // Battlecry adds the first Slice of Bread (VAC_525t1, unplayable 0-Cost spell) to the right side of hand.
            // Deathrattle adds a second Slice to the right side; any minion cards now between the first and second Slice
            // are removed from hand into setaside, recorded by entity id on one printed VAC_525e Sandwich Tracker enchant
            // per packed minion attached to a VAC_525t2 Minion Sandwich card, which is added to hand. Playing the Sandwich
            // summons all recorded packed minions.
            Add(106377, "VAC_525", card =>
            {
                Require(card, "VAC_525", CardType.WEAPON, 5, 4, 2, CardClass.WARRIOR, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1 && card[GameTag.DEATHRATTLE] == 1, "VAC_525", "Battlecry and Deathrattle weapon");
                card.Power = new Power
                {
                    PowerTask = new AddCardTo("VAC_525t1", EntityType.HAND),
                    DeathrattleTask = new CustomTask(RyecleaverDeathrattle)
                };
            });
            // [VAC_525t1] Slice of Bread — unplayable 0-Cost Warrior spell token (HIDE_STATS printed tag 402).
            Add(109194, "VAC_525t1", card =>
            {
                RequireToken(card, "VAC_525t1", CardType.SPELL, 0, 0, 0, CardClass.WARRIOR);
                Require(card.Name == "Slice of Bread" && card[GameTag.HIDE_STATS] == 1, "VAC_525t1", "Slice of Bread token");
                card.PlayAvailabilityPredicate = (c, _) => false;
                card.Power = new Power();
            });
            // [VAC_525t2] Minion Sandwich — 2-Cost Warrior spell token: Summon the minions stuffed in this Sandwich.
            Add(109195, "VAC_525t2", card =>
            {
                RequireToken(card, "VAC_525t2", CardType.SPELL, 2, 0, 0, CardClass.WARRIOR);
                Require(card.Name == "Minion Sandwich", "VAC_525t2", "Minion Sandwich token");
                card.Power = new Power { PowerTask = new CustomTask(MinionSandwich) };
            });
            // [VAC_525e] Sandwich Tracker — metadata carrier; each instance stores one packed minion's entity id in num1.
            Add(106378, "VAC_525e", card =>
            {
                RequireEnchant(card, "VAC_525e", CardClass.WARRIOR, "Sandwich Tracker");
                card.Power = new Power();
            });

            // [WORK_042] Carnivorous Cubicle — 5-mana 4/6 Neutral Epic:
            // Battlecry: Destroy a friendly minion. Summon a copy of it at the end of your turns.
            // The friendly-minion-only targeting is enforced by printed play requirements. The Battlecry records the
            // destroyed minion's definition DBF in the Cubicle's first script tag and destroys the chosen friendly minion.
            // A FRIENDLY TURN_END trigger (active only while this minion remains alive on the board) summons a fresh copy
            // of that recorded minion at the end of each of the controller's turns.
            Add(110858, "WORK_042", card =>
            {
                Require(card, "WORK_042", CardType.MINION, 5, 4, 6, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card[GameTag.BATTLECRY] == 1, "WORK_042", "Battlecry body");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(CubicleEndTurn)
                    },
                    PowerTask = new CustomTask(CubicleBattlecry)
                };
            });
        }

        // ---------------------------------------------------------------- shared conditions and tasks

        private static bool AnyCharacterFrozen(Game game) =>
            game.Player1.Hero.IsFrozen || game.Player2.Hero.IsFrozen ||
            game.Player1.BoardZone.AnyInteractable(m => m.IsFrozen) || game.Player2.BoardZone.AnyInteractable(m => m.IsFrozen);

        // Sacrificial Imp: only when its controller is the active player.
        private static void SacrificialImp(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State == State.RUNNING && game.CurrentPlayer == controller)
                new SummonTask("VAC_943t").Process(game, controller, source, target, stack);
        }

        // Grillmaster: draw the lowest/highest current-Cost card in the controller's deck. Ties keep the first card
        // in deck order; an empty deck consumes no draw.
        private static void DrawExtremeCostCard(Game game, Controller controller, bool highest)
        {
            var deck = controller.DeckZone.ToArray();
            if (deck.Length == 0) return;
            IPlayable pick = deck[0];
            for (int i = 1; i < deck.Length; i++)
                if (highest ? deck[i].Cost > pick.Cost : deck[i].Cost < pick.Cost)
                    pick = deck[i];
            Generic.Draw(controller, pick);
        }

        // Power Spike: deal $4 damage (Spell Damage applies), then give a random friendly minion VAC_915e +4/+4.
        private static void PowerSpike(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new DamageTask(4, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            if (game.State != State.RUNNING) return;
            var minions = controller.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
            if (minions.Length == 0) return;
            Minion pick = minions.Length == 1 ? minions[0] : minions[game.Random.Next(minions.Length)];
            if (minions.Length > 1) game.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_915e"), (IPlayable)source, pick);
        }

        // Eternal Layover: every living minion on both sides gets Reborn, then all minions are destroyed.
        private static void EternalLayover(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            foreach (var minion in controller.BoardZone.Interactable.Concat(controller.Opponent.BoardZone.Interactable).ToArray())
            {
                if (minion.IsDead || minion.ToBeDestroyed) continue;
                minion[GameTag.HAS_BEEN_REBORN] = 0;
                minion[GameTag.REBORN] = 1;
            }
            new DestroyTask(EntityType.ALLMINIONS, true).Process(game, controller, source, target, stack);
        }

        // Envoy of Prosperity: put the highest-Cost card in hand on top of the deck. Ties keep the left-most card;
        // an empty hand does nothing and a full deck leaves the hand untouched.
        private static void EnvoyOfProsperity(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var hand = controller.HandZone.ToArray();
            if (hand.Length == 0 || controller.DeckZone.IsFull) return;
            IPlayable pick = hand[0];
            for (int i = 1; i < hand.Length; i++)
                if (hand[i].Cost > pick.Cost)
                    pick = hand[i];
            controller.DeckZone.PutOnTop(pick);
        }

        // Brittlebone Buccaneer: the friendly Deathrattle minion just played gets Reborn for its next death.
        private static void GivePlayedMinionReborn(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target is Minion minion && minion.Controller == controller && minion.Zone == controller.BoardZone &&
                !minion.IsDead && !minion.ToBeDestroyed && !minion.Untouchable)
            {
                minion[GameTag.HAS_BEEN_REBORN] = 0;
                minion[GameTag.REBORN] = 1;
            }
        }

        // Cabaret Headliner: one random spell of each spell school present in hand gets VAC_954e1 (-2 Cost).
        private static void CabaretHeadliner(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var groups = controller.HandZone.OfType<Spell>()
                .GroupBy(spell => spell.Card[GameTag.SPELL_SCHOOL]).Where(group => group.Key != 0).ToArray();
            foreach (var group in groups)
            {
                var spells = group.ToArray();
                Spell pick = spells.Length == 1 ? spells[0] : spells[game.Random.Next(spells.Length)];
                if (spells.Length > 1) game.OnRandomHappened(true);
                Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_954e1"), (IPlayable)source, pick);
            }
        }

        // Buttons: draw one random spell of each spell school present in the deck. Schools without a spell are skipped.
        private static void ButtonsDraw(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            for (int school = 1; school <= 11; school++)
            {
                int wanted = school;
                var spells = controller.DeckZone.OfType<Spell>().Where(p => p.Card[GameTag.SPELL_SCHOOL] == wanted).ToArray();
                if (spells.Length == 0) continue;
                Spell pick = spells.Length == 1 ? spells[0] : spells[game.Random.Next(spells.Length)];
                if (spells.Length > 1) game.OnRandomHappened(true);
                Generic.Draw(controller, pick);
            }
        }

        // Frostbitten Freebooter: pick up to three distinct random enemies (the enemy hero and enemy minions).
        // Each chosen character that was already Frozen takes 5 damage instead of being Frozen.
        private static void FrostbittenFreebooter(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var candidates = new List<ICharacter> { controller.Opponent.Hero };
            candidates.AddRange(controller.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed));
            int count = Math.Min(3, candidates.Count);
            if (candidates.Count > count)
            {
                for (int i = 0; i < count; i++)
                {
                    int j = game.Random.Next(i, candidates.Count);
                    (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
                }
                game.OnRandomHappened(true);
            }
            for (int i = 0; i < count; i++)
            {
                ICharacter victim = candidates[i];
                if (victim.IsDead || victim.ToBeDestroyed) continue;
                if (victim.IsFrozen)
                    new DamageTask(5, EntityType.TARGET).Process(game, controller, source, victim, stack);
                else
                    game.Facts.Freeze(victim, source);
            }
        }

        // Tortollan Traveler: draw a random Taunt minion from the deck and give it VAC_518e (-2 Cost).
        private static void TortollanTraveler(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var taunts = controller.DeckZone.OfType<Minion>().Where(m => m.Card[GameTag.TAUNT] == 1 || m.HasTaunt).ToArray();
            if (taunts.Length == 0) return;
            Minion pick = taunts.Length == 1 ? taunts[0] : taunts[game.Random.Next(taunts.Length)];
            if (taunts.Length > 1) game.OnRandomHappened(true);
            IPlayable drawn = Generic.Draw(controller, pick);
            if (drawn != null && drawn.Zone == controller.HandZone)
                Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_518e"), (IPlayable)source, drawn);
        }

        // Paraglide: Outcast draws only for the controller; otherwise both players draw 3 cards.
        private static void Paraglide(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new DrawTask(3).Process(game, controller, source, target, stack);
            if (game.State != State.RUNNING || OutcastRules.PlayedFromEdge((IPlayable)source)) return;
            ComplexTask.Repeat(new DrawOpTask(), 3).Process(game, controller, source, target, stack);
        }

        // Turbulus: every other Battlecry minion in the controller's hand, deck and battlefield gets WORK_013e +1/+1.
        private static void Turbulus(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var enchant = Cards.FromId("WORK_013e");
            foreach (var m in controller.BoardZone.Interactable
                .Where(m => !ReferenceEquals(m, source) && !m.IsDead && m.Card[GameTag.BATTLECRY] == 1).ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, m);
            foreach (var m in controller.HandZone.OfType<Minion>().Where(m => m.Card[GameTag.BATTLECRY] == 1).ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, m);
            foreach (var m in controller.DeckZone.OfType<Minion>().Where(m => m.Card[GameTag.BATTLECRY] == 1).ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, m);
        }

        // Spirit Peddler: one random minion in the controller's hand gets WORK_015e (-6 Cost).
        private static void SpiritPeddler(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var minions = controller.HandZone.OfType<Minion>().ToArray();
            if (minions.Length == 0) return;
            Minion pick = minions.Length == 1 ? minions[0] : minions[game.Random.Next(minions.Length)];
            if (minions.Length > 1) game.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(game, Cards.FromId("WORK_015e"), (IPlayable)source, pick);
        }

        // The six base Drink spells: each starts a fresh 3-use cycle, so the received card is always the base version.
        private static readonly string[] DrinkSpells = { "VAC_520", "VAC_404", "VAC_323", "VAC_951", "VAC_338", "VAC_916" };

        // Drink Server: one uniformly random base Drink spell to hand (the 3-use version).
        private static void GiveRandomDrink(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            string id = DrinkSpells[game.Random.Next(DrinkSpells.Length)];
            game.OnRandomHappened(true);
            new AddCardTo(id, EntityType.HAND).Process(game, controller, source, target, stack);
        }

        // Twilight Medium: set the current top card of the controller's deck to Cost (0) through VAC_423e4.
        private static void TwilightMedium(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.DeckZone.Count == 0) return;
            var top = controller.DeckZone[controller.DeckZone.Count - 1];
            Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_423e4"), (IPlayable)source, top);
        }

        // Slippery Slope: Freeze the chosen character, then draw one card for every Frozen character in play
        // (both heroes and every minion on either side).
        private static void SlipperySlope(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            ComplexTask.Freeze(EntityType.TARGET).Process(game, controller, source, target, stack);
            int frozen = (controller.Hero.IsFrozen ? 1 : 0) + (controller.Opponent.Hero.IsFrozen ? 1 : 0) +
                controller.BoardZone.CountInteractable(m => m.IsFrozen) + controller.Opponent.BoardZone.CountInteractable(m => m.IsFrozen);
            if (frozen > 0) new DrawTask(frozen).Process(game, controller, source, target, stack);
        }

        // Razzle-Dazzler: a random 5-Cost minion once, plus one repeat per distinct spell school the controller has
        // completed a cast with this game (Player or Repeat casts; school 0 never counts).
        private static void RazzleDazzler(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int schools = game.HistoryFacts.Query.Casts()
                .Where(f => f.ControllerId == controller.Id && f.Outcome == HistoryCastOutcome.Completed &&
                    (f.CasterKind == HistoryCastKind.Player || f.CasterKind == HistoryCastKind.Repeat) && f.SpellSchool != 0)
                .Select(f => f.SpellSchool).Distinct().Count();
            for (int i = 0; i < 1 + schools; i++)
                ComplexTask.SummonRandomMinion(GameTag.COST, 5).Process(game, controller, source, target, stack);
        }

        // Sensory Deprivation: summon a copy of the enemy minion; if the caster has 20 or less Health, destroy the
        // original after the copy has been summoned.
        private static void SensoryDeprivation(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion enemy) || enemy.Controller != controller.Opponent ||
                enemy.Zone != controller.Opponent.BoardZone || enemy.ToBeDestroyed) return;
            if (!controller.BoardZone.IsFull)
                Generic.Copy(controller, (IPlayable)source, enemy, Zone.PLAY);
            if (controller.Hero.Health <= 20 && enemy.Zone == controller.Opponent.BoardZone && !enemy.ToBeDestroyed)
                new DestroyTask(EntityType.TARGET, true).Process(game, controller, source, target, stack);
        }

        // Death Roll: destroy the enemy minion, then deal its Attack as separate 1-damage hits over all living enemies.
        private static void DeathRoll(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion enemy) || enemy.Controller != controller.Opponent ||
                enemy.Zone != controller.Opponent.BoardZone || enemy.ToBeDestroyed) return;
            int attack = Math.Max(0, enemy.AttackDamage);
            new DestroyTask(EntityType.TARGET, true).Process(game, controller, source, target, stack);
            if (attack > 0 && game.State == State.RUNNING)
                SplitHits.Inline(game, controller, source, attack, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1), true);
        }

        // One uniform random pick over a non-empty candidate array; records the game RNG use when there is a choice.
        private static Card PickRandom(Game game, Card[] candidates)
        {
            if (candidates.Length == 1) return candidates[0];
            game.OnRandomHappened(true);
            return candidates[game.Random.Next(candidates.Length)];
        }

        // Petty Theft: two independent random 1-Cost spells from other classes (Hand generation pool).
        private static void PettyTheft(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            Card[] candidates = pool.WithoutSource(pool.All, source)
                .Where(c => c.Type == CardType.SPELL && c.Cost == 1 &&
                    CardClassRules.IsFromAnotherClass(c, controller.HeroClass)).ToArray();
            if (candidates.Length == 0) return;
            for (int i = 0; i < 2; i++)
                new AddCardTo(PickRandom(game, candidates), EntityType.HAND).Process(game, controller, source, target, stack);
        }

        // Siren Song: two independent random spells whose spell school the controller has not cast this game.
        private static void SirenSong(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var castSchools = new HashSet<int>(game.HistoryFacts.Query.Casts()
                .Where(f => f.ControllerId == controller.Id && f.Outcome == HistoryCastOutcome.Completed &&
                    (f.CasterKind == HistoryCastKind.Player || f.CasterKind == HistoryCastKind.Repeat) && f.SpellSchool != 0)
                .Select(f => f.SpellSchool));
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            Card[] candidates = pool.WithoutSource(pool.All, source)
                .Where(c => c.Type == CardType.SPELL && c[GameTag.SPELL_SCHOOL] != 0 &&
                    !castSchools.Contains(c[GameTag.SPELL_SCHOOL])).ToArray();
            if (candidates.Length == 0) return;
            for (int i = 0; i < 2; i++)
                new AddCardTo(PickRandom(game, candidates), EntityType.HAND).Process(game, controller, source, target, stack);
        }

        // Huddle Up: fill every free board slot with a fresh random Naga minion from the Summon generation pool.
        private static void HuddleUp(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Summon, source, controller);
            Card[] nagas = pool.WithoutSource(pool.All, source)
                .Where(c => c.Type == CardType.MINION && c.IsRace(Race.NAGA)).ToArray();
            if (nagas.Length == 0) return;
            while (!controller.BoardZone.IsFull)
            {
                var pick = PickRandom(game, nagas);
                var minion = (Minion)Entity.FromCard(controller, pick, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.SummonBlock(game, minion, -1, source);
            }
        }

        // Natural Talent: one random Naga minion and one random spell enter hand and cost (2) less.
        private static void NaturalTalent(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source, controller);
            IReadOnlyList<Card> cards = pool.WithoutSource(pool.All, source);
            Card[] nagas = cards.Where(c => c.Type == CardType.MINION && c.IsRace(Race.NAGA)).ToArray();
            Card[] spells = cards.Where(c => c.Type == CardType.SPELL).ToArray();
            if (nagas.Length == 0 || spells.Length == 0) return;
            Card nagaCard = PickRandom(game, nagas);
            Card spellCard = PickRandom(game, spells);
            foreach (Card card in new[] { nagaCard, spellCard })
            {
                var entity = Entity.FromCard(controller, card);
                Generic.AddHandPhase(controller, entity);
                entity.Cost = Math.Max(0, entity.Cost - 2);
            }
        }

        // Demonic Deal: deal 4 spell-damage-scaled damage to the target minion (the printed Lifesteal heals the hero
        // for the damage dealt), then put a random Demon costing (5) or more from the Deck generation pool on top.
        private static void DemonicDeal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion)) return;
            new DamageTask(4, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            if (game.State != State.RUNNING || controller.DeckZone.IsFull) return;
            var pool = Cards.RandomPool(game, PoolDestination.Deck, source, controller);
            Card[] demons = pool.WithoutSource(pool.All, source)
                .Where(c => c.Type == CardType.MINION && c.IsRace(Race.DEMON) && c.Cost >= 5).ToArray();
            if (demons.Length == 0) return;
            Card chosen = PickRandom(game, demons);
            var entity = Entity.FromCard(controller, chosen);
            controller.DeckZone.PutOnTop(entity);
        }

        // Reserved Spot: one random hand minion gets WORK_021e +4/+4; if it was the only minion in hand, its Cost is
        // reduced by (2).
        private static void ReservedSpot(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var minions = controller.HandZone.OfType<Minion>().Where(m => !m.ToBeDestroyed).ToArray();
            if (minions.Length == 0) return;
            Minion pick = minions.Length == 1 ? minions[0] : minions[game.Random.Next(minions.Length)];
            if (minions.Length > 1) game.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(game, Cards.FromId("WORK_021e"), (IPlayable)source, pick);
            if (minions.Length == 1) pick.Cost = Math.Max(0, pick.Cost - 2);
        }

        // Portalmancer Skyla: swap the current Costs of the lowest- and highest-Cost spells in hand (ties keep the
        // first spell; a single spell or all-equal costs are unchanged).
        private static void PortalmancerSkyla(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var spells = controller.HandZone.OfType<Spell>().ToArray();
            if (spells.Length < 2) return;
            Spell low = spells[0], high = spells[0];
            foreach (var spell in spells.Skip(1))
            {
                if (spell.Cost < low.Cost) low = spell;
                if (spell.Cost > high.Cost) high = spell;
            }
            if (ReferenceEquals(low, high)) return;
            int lowCost = low.Cost, highCost = high.Cost;
            low.Cost = highCost;
            high.Cost = lowCost;
        }

        // Char: deal 7 spell-damage-scaled damage to the target minion; excess beyond its pre-hit Health gives a random
        // hand minion one VAC_526e (+1/+1) per excess point.
        private static void Char(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion victim)) return;
            int before = victim.Health;
            new DamageTask(7, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            int lost = before - victim.Health;
            int excess = Math.Max(0, lost - before);
            if (excess <= 0 || game.State != State.RUNNING) return;
            var minions = controller.HandZone.OfType<Minion>().Where(m => !m.ToBeDestroyed).ToArray();
            if (minions.Length == 0) return;
            Minion pick = minions.Length == 1 ? minions[0] : minions[game.Random.Next(minions.Length)];
            if (minions.Length > 1) game.OnRandomHappened(true);
            for (int i = 0; i < excess; i++)
                Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_526e"), (IPlayable)source, pick);
        }

        // Entrée (VAC_533t): the owner's opponent (the caster) summons a random minion from their own deck.
        private static void EntreeDeathrattle(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Controller caster = controller.Opponent;
            if (caster.BoardZone.IsFull) return;
            var minions = caster.DeckZone.OfType<Minion>().Where(m => !m.ToBeDestroyed).ToArray();
            if (minions.Length == 0) return;
            Minion pick = minions.Length == 1 ? minions[0] : minions[game.Random.Next(minions.Length)];
            if (minions.Length > 1) game.OnRandomHappened(true);
            caster.DeckZone.Remove(pick);
            Generic.SummonBlock(game, pick, -1, source);
        }

        // Weapons Attendant: with another friendly Pirate on board, equip one random weapon from the controller's deck
        // (the actual deck entity is removed and equipped through the same activation path as WeaponTask).
        private static void WeaponsAttendant(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!controller.BoardZone.Interactable.Any(m => !ReferenceEquals(m, source) && !m.IsDead && !m.ToBeDestroyed && m.IsRace(Race.PIRATE)))
                return;
            var weapons = controller.DeckZone.OfType<Weapon>().Where(w => !w.ToBeDestroyed).ToArray();
            if (weapons.Length == 0) return;
            Weapon pick = weapons.Length == 1 ? weapons[0] : weapons[game.Random.Next(weapons.Length)];
            if (weapons.Length > 1) game.OnRandomHappened(true);
            controller.DeckZone.Remove(pick);
            pick.Card.Power?.Aura?.Activate(pick);
            pick.Card.Power?.Trigger?.Activate(pick);
            controller.Hero.AddWeapon(pick);
        }

        // Snoozin' Zookeeper: summon the 8/8 Rampaging Beast for the opponent, then it attacks each of their other
        // minions in board order until it dies or no target remains.
        private static void SnoozinZookeeper(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Controller opponent = controller.Opponent;
            if (opponent.BoardZone.IsFull) return;
            var beast = (Minion)Entity.FromCard(opponent, Cards.FromId("VAC_421t"),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id, [GameTag.CREATOR] = source.Id });
            Generic.SummonBlock(game, beast, -1, source);
            if (beast.Zone != opponent.BoardZone || beast.IsDead) return;
            var victims = opponent.BoardZone.Interactable
                .Where(m => !ReferenceEquals(m, beast) && !m.IsDead && !m.ToBeDestroyed).ToArray();
            foreach (var victim in victims)
            {
                if (beast.Zone != opponent.BoardZone || beast.IsDead || beast.ToBeDestroyed) break;
                if (victim.Zone != opponent.BoardZone || victim.IsDead || victim.ToBeDestroyed) continue;
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, opponent, beast, victim, stack);
            }
        }

        // Matching Outfits: transform the target minion into a random minion one Cost higher (shared evolve band
        // candidates) and then summon a copy of the transformed minion for the spell's controller.
        private static void MatchingOutfits(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.IsDead || minion.Zone != minion.Controller.BoardZone) return;
            var pool = Cards.RandomPool(game, PoolDestination.Transform, source, controller);
            IReadOnlyList<Card> candidates = TransformMinionTask.Candidates(pool, source, minion, 1);
            if (candidates.Count == 0) return;
            Card chosen = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
            if (candidates.Count > 1) game.OnRandomHappened(true);
            var owner = minion.Controller;
            int position = minion.ZonePosition;
            // The replacement keeps the target's board slot and controller. Only the copy belongs to the caster.
            if (!Generic.TransformBlock(owner, chosen, minion) || controller.BoardZone.IsFull) return;
            var transformed = owner.BoardZone.Interactable.FirstOrDefault(m => m.ZonePosition == position);
            if (transformed != null && !transformed.IsDead && !transformed.ToBeDestroyed)
                Generic.Copy(controller, source, transformed, Zone.PLAY);
        }

        // Carefree Cookie: after a friendly minion dies, summon a random minion costing exactly (1) more than the dead
        // minion's printed Cost from the Summon generation pool.
        private static void CarefreeCookie(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion cookie) || cookie.Zone != controller.BoardZone || cookie.IsDead || cookie.ToBeDestroyed) return;
            if (controller.BoardZone.IsFull) return;
            var dead = target as Minion ?? game.CurrentEventData?.EventSource as Minion;
            if (dead == null || dead.Controller != controller) return;
            int cost = dead.Card.Cost + 1;
            var pool = Cards.RandomPool(game, PoolDestination.Summon, source, controller);
            if (!pool.TryMinionsOfCost(cost, out var bucket)) return;
            IReadOnlyList<Card> candidates = pool.WithoutSource(bucket, source);
            if (candidates.Count == 0) return;
            Card pick = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
            if (candidates.Count > 1) game.OnRandomHappened(true);
            var summoned = (Minion)Entity.FromCard(controller, pick,
                new EntityData { [GameTag.DISPLAYED_CREATOR] = cookie.Id, [GameTag.CREATOR] = cookie.Id });
            Generic.SummonBlock(game, summoned, -1, cookie);
        }

        // VAC_936 Octo-masseuse: outgoing damage from the unsilenced 1/8 minion to any minion is multiplied by 8.
        // Called from Character.ApplyDamage after CombatRules.Outgoing for minion recipients only (heroes keep 1).
        internal static int ModifyDamageToMinion(IPlayable source, Minion target, int damage)
        {
            if (damage <= 0) return damage;
            // VAC_936 Octo-masseuse: outgoing damage from the unsilenced 1/8 minion to any minion is multiplied by 8.
            if (source is Minion dealer && dealer.Card.Id == "VAC_936" && !dealer.IsSilenced)
                damage = (int)Math.Min(int.MaxValue, (long)damage * 8);
            // VAC_527 Draconic Delicacy: an unsilenced copy on the board can only take 1 damage at a time (applied after
            // source multipliers, so an 8-damage hit from VAC_936 is still capped to 1).
            if (target.Card.Id == "VAC_527" && !target.IsSilenced && target.Zone == target.Controller?.BoardZone)
                damage = Math.Min(damage, 1);
            return damage;
        }

        // Fine Print: deal 4 spell-damage-scaled damage to all minions, then deal the total excess (overkill beyond
        // each minion's pre-hit Health) to the caster's hero as one hit.
        private static void FinePrint(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Minion[] victims = controller.BoardZone.Interactable.Concat(controller.Opponent.BoardZone.Interactable)
                .Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
            int[] before = victims.Select(m => m.Health).ToArray();
            new DamageTask(4, EntityType.ALLMINIONS, spellDmg: true).Process(game, controller, source, target, stack);
            int excess = 0;
            for (int i = 0; i < victims.Length; i++)
            {
                int lost = before[i] - victims[i].Health;
                excess += Math.Max(0, lost - before[i]);
            }
            if (excess > 0 && game.State == State.RUNNING)
                new DamageTask(excess, EntityType.HERO).Process(game, controller, source, controller.Hero, stack);
        }

        // King Tide: attach Waveriding to the caster and Waveriding Rival to the opponent; both store the cast turn in
        // script data so the caster's TURN_END trigger can remove both once the caster's next turn ends.
        private static void KingTide(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int castTurn = game.Turn;
            Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_524e"), (IPlayable)source, controller, castTurn);
            // The rival enchantment must be owned by the opponent for its HAND aura to evaluate the opponent's hand,
            // so its creator is the opponent's hero (creator.Controller becomes the enchantment's controller).
            Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_524e2"), controller.Opponent.Hero, controller.Opponent, castTurn);
            game.DeathProcessingAndAuraUpdate();
        }

        private static void KingTideExpire(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Enchantment self)) return;
            int castTurn = self[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (castTurn == 0 || game.Turn < castTurn + 2) return;
            self.Remove();
            var rival = controller.Opponent.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == "VAC_524e2");
            rival?.Remove();
            game.DeathProcessingAndAuraUpdate();
        }

        // Hydration Station: up to three different highest-Cost Taunt minions from the controller's graveyard return
        // as fresh copies. Duplicate identities are collapsed; non-Taunt minions are ignored.
        private static void HydrationStation(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Minion[] dead = controller.GraveyardZone.OfType<Minion>()
                .Where(m => m.Card.Type == CardType.MINION && (m.Card[GameTag.TAUNT] == 1 || m[GameTag.TAUNT] == 1))
                .GroupBy(m => m.Card.Identity)
                .Select(group => group.First())
                .OrderByDescending(m => m.Card.Cost).ThenBy(m => m.Card.AssetId)
                .Take(3).ToArray();
            foreach (Minion m in dead)
            {
                if (controller.BoardZone.IsFull) break;
                var revived = (Minion)Entity.FromCard(controller, m.Card,
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id, [GameTag.CREATOR] = source.Id });
                Generic.SummonBlock(game, revived, -1, source);
            }
        }

        // Agency Espionage: one random implemented collectible card from each class other than the caster's enters the
        // deck with WORK_004e (cost 1); the controller then draws one card.
        private static void AgencyEspionage(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            CardClass[] classes = Cards.HeroClasses.Concat(new[] { CardClass.DEMONHUNTER, CardClass.DEATHKNIGHT })
                .Where(cls => cls != controller.HeroClass && cls != CardClass.NEUTRAL && cls != CardClass.INVALID)
                .Distinct().ToArray();
            foreach (CardClass cls in classes)
            {
                Card[] candidates = Cards.All.Where(c => c != null && c.Collectible && c.Implemented &&
                    WildCatalog.IsConstructed(c.Id) && c.Class == cls).OrderBy(c => c.AssetId).ToArray();
                if (candidates.Length == 0) continue;
                Card chosen = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
                if (candidates.Length > 1) game.OnRandomHappened(true);
                var entity = Entity.FromCard(controller, chosen);
                Generic.ShuffleIntoDeck(controller, (IPlayable)source, entity);
                Generic.AddEnchantmentBlock(game, Cards.FromId("WORK_004e"), (IPlayable)source, entity);
            }
            if (controller.DeckZone.Count > 0)
                new DrawTask(1).Process(game, controller, source, target, stack);
        }

        // Monkey Business: add up to 8 Bananas (EX1_014t) to hand; each Banana that cannot fit is fed to one random
        // friendly minion in play as EX1_014te (+1/+1).
        private static void MonkeyBusiness(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int space = Math.Max(0, 10 - controller.HandZone.Count);
            int added = Math.Min(8, space);
            for (int i = 0; i < added; i++)
                new AddCardTo("EX1_014t", EntityType.HAND).Process(game, controller, source, target, stack);
            for (int i = added; i < 8; i++)
            {
                var minions = controller.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
                if (minions.Length == 0) break;
                Minion pick = minions.Length == 1 ? minions[0] : minions[game.Random.Next(minions.Length)];
                if (minions.Length > 1) game.OnRandomHappened(true);
                Generic.AddEnchantmentBlock(game, Cards.FromId("EX1_014te"), (IPlayable)source, pick);
            }
        }

        // Summon a location card directly into its controller's board through the automatic PlayLocation entry, so
        // Durability/exhaustion reset and its triggers/auras are armed without emitting OnPlay/AfterPlay events.
        private static BoardObject SummonLocation(Game game, Controller owner, IEntity source, Card card, int position = -1)
        {
            var location = (BoardObject)Entity.FromCard(owner, card,
                new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id, [GameTag.CREATOR] = source.Id }, owner.SetasideZone);
            Generic.RemoveFromZone(owner, location);
            Generic.PlayLocation(owner, game, location, position, automatic: true);
            return location;
        }

        // Cruise Captain Lora: summon up to two random collectible implemented locations from the Hand pool.
        private static void CruiseCaptainLora(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            // Locations are board objects rather than playable hand cards, so the hand generation pool can omit them;
            // the live catalog is the source of every collectible, implemented, Wild-legal location printing.
            Card[] locations = Cards.All.Where(c => c != null && c.Type == CardType.LOCATION && c.Collectible &&
                c.Implemented && WildCatalog.IsConstructed(c.Id)).OrderBy(c => c.AssetId).ToArray();
            if (locations.Length == 0) return;
            for (int i = 0; i < 2 && !controller.BoardZone.IsFull; i++)
            {
                Card pick = PickRandom(game, locations);
                SummonLocation(game, controller, source, pick);
            }
        }

        // Scrapbooking Student: summon a copy of the targeted friendly location (current Durability/state copied by
        // the shared Copy BoardObject branch); re-arm the copied location's triggers and auras.
        private static void ScrapbookingStudent(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is BoardObject original) || original.Controller != controller || original.Zone != controller.BoardZone ||
                original.ToBeDestroyed || original.Durability <= 0 || controller.BoardZone.IsFull) return;
            IPlayable copy = Generic.Copy(controller, (IPlayable)source, original, Zone.PLAY);
            if (copy is BoardObject location)
            {
                location.Power?.Trigger?.Activate(location);
                location.Power?.Aura?.Activate(location);
            }
        }

        // Skirting Death: apply VAC_931e (-4 Attack this turn) to the chosen minion, then give the controller's hero
        // one VAC_931e1 (+1 Attack this turn) per Attack point the minion actually lost.
        private static void SkirtingDeath(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion victim) || victim.IsDead || victim.ToBeDestroyed || victim.Zone != victim.Controller.BoardZone) return;
            int before = victim.AttackDamage;
            Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_931e"), (IPlayable)source, victim);
            int stolen = Math.Max(0, before - victim.AttackDamage);
            for (int i = 0; i < stolen; i++)
                Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_931e1"), (IPlayable)source, controller.Hero);
        }

        // Travelmaster Dungar: shuffle the deck's minion groups by printed expansion, pick up to three distinct
        // expansions, and summon one random minion from each (removing the actual deck entity).
        private static void TravelmasterDungar(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Minion[][] groups = controller.DeckZone.OfType<Minion>().Where(m => !m.ToBeDestroyed)
                .GroupBy(m => (int)m.Card.Set).Select(group => group.ToArray()).ToArray();
            int count = Math.Min(3, groups.Length);
            bool randomUsed = false;
            for (int i = 0; i < count && !controller.BoardZone.IsFull; i++)
            {
                int j = i + game.Random.Next(groups.Length - i);
                if (groups.Length - i > 1) randomUsed = true;
                if (j != i)
                {
                    var swap = groups[i];
                    groups[i] = groups[j];
                    groups[j] = swap;
                }
                Minion[] group = groups[i];
                Minion pick = group.Length == 1 ? group[0] : group[game.Random.Next(group.Length)];
                if (group.Length > 1) randomUsed = true;
                controller.DeckZone.Remove(pick);
                Generic.SummonBlock(game, pick, -1, source);
            }
            if (randomUsed) game.OnRandomHappened(true);
        }

        // Cliff Dive: summon up to two random deck minions; each receives Rush this turn and VAC_926e Bungee Jumping.
        private static void CliffDive(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            for (int i = 0; i < 2 && !controller.BoardZone.IsFull; i++)
            {
                var candidates = controller.DeckZone.OfType<Minion>().Where(m => !m.ToBeDestroyed).ToArray();
                if (candidates.Length == 0) break;
                Minion pick = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
                if (candidates.Length > 1) game.OnRandomHappened(true);
                controller.DeckZone.Remove(pick);
                Generic.SummonBlock(game, pick, -1, source);
                if (pick.Zone != controller.BoardZone || pick.IsDead) continue;
                pick[GameTag.RUSH] = 1;
                new Effect(GameTag.RUSH, EffectOperator.SET, 1).ApplyTo(pick);
                Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_926e"), (IPlayable)source, pick);
            }
        }

        // Bungee Jumping: at the end of the controller's turn, the enchanted minion is moved from the board back
        // into its owner's deck (MoveToDeck handles removal, reset and the shuffle).
        private static void BungeeJumpingReturn(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Enchantment enchantment) || !(enchantment.Target is Minion minion)) return;
            if (minion.Zone != minion.Controller.BoardZone || minion.IsDead || minion.ToBeDestroyed) return;
            new MoveToDeck(EntityType.SOURCE).Process(game, minion.Controller, minion, minion, null);
        }

        // Brochure cycle: the two printings of each Brochure flip into one another at the start of the controller's
        // turn while held in hand.
        private static readonly Dictionary<string, string> BrochureFlip = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "WORK_017", "WORK_017t" }, { "WORK_017t", "WORK_017" },
            { "WORK_030", "WORK_030t" }, { "WORK_030t", "WORK_030" },
            { "WORK_050", "WORK_050t" }, { "WORK_050t", "WORK_050" }
        };

        private static Trigger FlipEachTurnTrigger() => new Trigger(TriggerType.TURN_START)
        {
            TriggerActivation = TriggerActivation.HAND,
            TriggerSource = TriggerSource.FRIENDLY,
            OwnerCondition = new SelfCondition(owner => owner is IPlayable held && held.Zone == held.Controller.HandZone),
            SingleTask = new CustomTask(FlipBrochure)
        };

        private static void FlipBrochure(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable held) || held.Zone != controller.HandZone) return;
            if (!BrochureFlip.TryGetValue(held.Card.Id, out string nextId)) return;
            Generic.ChangeEntityBlock(controller, held, Cards.FromId(nextId), true);
        }

        // Icecrown Brochure: 3 spell-damage-scaled damage to the target minion; Freeze its two neighbors (captured
        // before the damage so the neighbors are frozen even if the centre dies).
        private static void IcecrownBrochure(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion centre) || centre.IsDead || centre.Zone?.Type != Zone.PLAY) return;
            var neighbors = new TaskStack();
            new IncludeAdjacentTask(EntityType.TARGET).Process(game, controller, source, target, neighbors);
            new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            if (neighbors.Playables.Count > 0)
                ComplexTask.Freeze(EntityType.STACK).Process(game, controller, source, target, neighbors);
        }

        // Blackrock Brochure: 3 spell-damage-scaled damage to the target minion and 1 to each neighbor.
        private static void BlackrockBrochure(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion centre) || centre.IsDead || centre.Zone?.Type != Zone.PLAY) return;
            var neighbors = new TaskStack();
            new IncludeAdjacentTask(EntityType.TARGET).Process(game, controller, source, target, neighbors);
            new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            if (neighbors.Playables.Count > 0)
                new DamageTask(1, EntityType.STACK, spellDmg: true).Process(game, controller, source, target, neighbors);
        }

        // Draw up to count random cards of the filtered kind from the deck, returning only the ones that reached hand.
        private static List<IPlayable> DrawBrochureCards(Game game, Controller controller, Func<Card, bool> kind, int count)
        {
            var drawnCards = new List<IPlayable>();
            for (int i = 0; i < count; i++)
            {
                var candidates = controller.DeckZone.Where(c => !c.ToBeDestroyed && kind(c.Card)).ToArray();
                if (candidates.Length == 0) break;
                var pick = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
                if (candidates.Length > 1) game.OnRandomHappened(true);
                var drawn = Generic.Draw(controller, pick);
                if (drawn == null) break;
                if (drawn.Zone == controller.HandZone) drawnCards.Add(drawn);
            }
            return drawnCards;
        }

        // Un'Goro Brochure: draw two random minions; each drawn minion gets WORK_050e (+2/+2).
        private static void UngoroBrochure(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            foreach (IPlayable drawn in DrawBrochureCards(game, controller, c => c.Type == CardType.MINION, 2))
                Generic.AddEnchantmentBlock(game, Cards.FromId("WORK_050e"), (IPlayable)source, drawn);
        }

        // Dalaran Brochure: draw two random spells; each drawn spell costs (1) less.
        private static void DalaranBrochure(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            foreach (IPlayable drawn in DrawBrochureCards(game, controller, c => c.Type == CardType.SPELL, 2))
                drawn.Cost = Math.Max(0, drawn.Cost - 1);
        }

        // VAC_919 Lifeguard: true while the controller carries VAC_919e Protection, granting the next friendly spell Lifesteal.
        internal static bool HasGrantedSpellLifesteal(IPlayable source) =>
            source is Spell spell && spell.Controller.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_919e") == true;

        private static void LifeguardBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_919e"), (IPlayable)source, controller);
        }

        // VAC_932 Climbing Hook: true while its controller controls a minion with 5 or more Attack, so Attack.cs skips
        // spending weapon Durability for that attack.
        internal static bool PreventWeaponDurabilityLoss(Weapon weapon, Hero hero)
        {
            if (weapon?.Card.Id != "VAC_932" || hero == null) return false;
            return hero.Controller.BoardZone.Interactable.Any(m => !m.IsDead && !m.ToBeDestroyed && m.AttackDamage >= 5);
        }

        // VAC_442 Lamplighter: base printed value 1 plus one per consecutive turn (ending with the current turn) in
        // which the controller has played an Elemental. The current turn always counts because Lamplighter itself is
        // an Elemental being played now; previous turns come from the recorded play history (Races includes ELEMENTAL).
        private static void Lamplighter(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion lamplighter) || lamplighter.Zone != controller.BoardZone) return;
            var elementalTurns = new HashSet<int>(game.HistoryFacts.Query.Plays()
                .Where(f => f.ControllerId == controller.Id && f.Races.Any(r => r == Race.ELEMENTAL || r == Race.ALL))
                .Select(f => f.Turn));
            // Walk the controller's own turns backwards (TurnStartedFact), skipping the current turn which is counted
            // unconditionally because Lamplighter itself is an Elemental being played right now.
            var ownTurns = game.HistoryFacts.Query.Events<TurnStartedFact>()
                .Where(f => f.ControllerId == controller.Id).OrderBy(f => f.Sequence).Select(f => f.Turn).ToList();
            int streak = 1;
            for (int i = ownTurns.Count - 1; i >= 0; i--)
            {
                int turn = ownTurns[i];
                if (turn == game.Turn) continue;
                if (elementalTurns.Contains(turn)) streak++;
                else break;
            }
            int baseDamage = Math.Max(1, lamplighter.Card[GameTag.TAG_SCRIPT_DATA_NUM_1]);
            int damage = baseDamage + streak;
            new DamageTask(damage, EntityType.TARGET).Process(game, controller, source, target, stack);
        }

        // VAC_946 Terrible Chef: summon a fresh FP1_007 Nerubian Egg tagged with this Chef's entity id as creator.
        private static void TerribleChefBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.BoardZone.IsFull) return;
            var egg = (Minion)Entity.FromCard(controller, Cards.FromId("FP1_007"),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id, [GameTag.CREATOR] = source.Id });
            Generic.SummonBlock(game, egg, -1, source);
        }

        // VAC_946 Terrible Chef: destroy the Egg created by this Chef (matching its creator id), leaving other Eggs alone.
        private static void TerribleChefDeathrattle(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var eggs = controller.BoardZone.Interactable
                .Where(m => m.Card.Id == "FP1_007" && (m[GameTag.CREATOR] == source.Id || m[GameTag.DISPLAYED_CREATOR] == source.Id))
                .ToArray();
            if (eggs.Length == 0) return;
            foreach (var egg in eggs) egg.Destroy();
            game.DeathProcessingAndAuraUpdate();
        }

        // VAC_321 Incindius: shuffle five Eruption tokens into the controller's deck.
        private const string EruptionId = "VAC_321t";

        private static void IncindiusBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new AddCardTo(EruptionId, EntityType.DECK, 5).Process(game, controller, source, target, stack);
        }

        // Incindius end of turn: every Eruption in the controller's deck or hand gains +1 damage in its script tag.
        private static void IncindiusUpgrade(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var eruption = Cards.FromId(EruptionId);
            foreach (var card in controller.DeckZone.Concat(controller.HandZone).Where(c => c.Card.IsSameCardAs(eruption)).ToArray())
                card[GameTag.TAG_SCRIPT_DATA_NUM_1] = Math.Max(1, card[GameTag.TAG_SCRIPT_DATA_NUM_1]) + 1;
        }

        // Eruption: deal its stored damage (spell-damage-scaled) to all enemies.
        private static void EruptionDamage(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int damage = Math.Max(1, source[GameTag.TAG_SCRIPT_DATA_NUM_1]);
            new DamageTask(damage, EntityType.ENEMIES, spellDmg: true).Process(game, controller, source, target, stack);
        }

        // VAC_304 Tidepool Pupil: completed player casts made after this entity's latest hand entry are the spells cast
        // while holding it. When at least three exist, the first three cast spell definitions are offered as a Discover.
        private static void TidepoolPupil(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion pupil) || pupil.Card.Id != "VAC_304") return;
            var entry = game.HistoryFacts.Query.LatestHandEntry(pupil.Id);
            if (entry == null) return;
            var casts = game.HistoryFacts.Query.Casts()
                .Where(f => f.ControllerId == controller.Id && f.CasterKind == HistoryCastKind.Player &&
                    f.Outcome == HistoryCastOutcome.Completed && f.Sequence > entry.Sequence)
                .OrderBy(f => f.Sequence).Take(3).ToList();
            if (casts.Count < 3) return;
            Card[] spells = casts.Select(f => Cards.FromAssetId(f.DbfId)).Where(c => c != null)
                .GroupBy(c => c.Id, StringComparer.Ordinal).Select(group => group.First()).ToArray();
            if (spells.Length == 0) return;
            DiscoverFromPool(game, controller, source, spells);
        }

        // VAC_945 Party Planner Vona: total damage taken by the controller's hero during the controller's own turns
        // (DamageResolvedHistoryFact.Amount, armor plus Health, where active controller == victim controller == caster).
        private static void PartyPlannerVona(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int taken = game.HistoryFacts.Query.Damage()
                .Where(f => f.VictimType == CardType.HERO && f.VictimControllerId == controller.Id && f.ActiveControllerId == controller.Id)
                .Sum(f => f.Amount);
            if (taken >= 8)
                new SummonTask("VAC_945t").Process(game, controller, source, target, stack);
        }

        // VAC_945t Ourobos: Deathrattle gives one random minion in hand VAC_945e Necessary Expenditures.
        private static void OurobosDeathrattle(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var minions = controller.HandZone.OfType<Minion>().Where(m => !m.ToBeDestroyed).ToArray();
            if (minions.Length == 0) return;
            Minion pick = minions.Length == 1 ? minions[0] : minions[game.Random.Next(minions.Length)];
            if (minions.Length > 1) game.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_945e"), (IPlayable)source, pick);
        }

        // VAC_955t Delicious Cheese: in hand at the start of the controller's turn, raise its summoned
        // minion Cost by 1 and keep its own Cost one higher than that (2/1 -> 3/2 -> 4/3 ...).
        private static Trigger CheeseUpgradeTrigger() => new Trigger(TriggerType.TURN_START)
        {
            TriggerActivation = TriggerActivation.HAND,
            TriggerSource = TriggerSource.FRIENDLY,
            OwnerCondition = new SelfCondition(owner => owner is IPlayable held && held.Zone == held.Controller.HandZone),
            SingleTask = new CustomTask(UpgradeCheese)
        };

        private static void UpgradeCheese(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Spell cheese) || cheese.Zone != controller.HandZone || cheese.Card.Id != "VAC_955t") return;
            int next = Math.Min(10, Math.Max(1, cheese[GameTag.TAG_SCRIPT_DATA_NUM_1]) + 1);
            cheese[GameTag.TAG_SCRIPT_DATA_NUM_1] = next;
            cheese.Cost = next + 1;
        }

        private static void DeliciousCheese(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int cost = Math.Max(1, Math.Min(10, source[GameTag.TAG_SCRIPT_DATA_NUM_1]));
            var pool = Cards.RandomPool(game, PoolDestination.Summon, source, controller);
            if (!pool.TryMinionsOfCost(cost, out var bucket)) return;
            IReadOnlyList<Card> candidates = pool.WithoutSource(bucket, source);
            if (candidates.Count == 0) return;
            for (int i = 0; i < 3 && !controller.BoardZone.IsFull; i++)
            {
                Card pick = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
                if (candidates.Count > 1) game.OnRandomHappened(true);
                var minion = (Minion)Entity.FromCard(controller, pick,
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id, [GameTag.CREATOR] = source.Id });
                Generic.SummonBlock(game, minion, -1, source);
            }
        }

        // VAC_511 Dozing Dragon: the while-dormant actor VAC_511e Oversleeping summons a 3/5 Taunt Restless Whelp at the
        // end of its controller's turn while the parent Dragon is still Dormant and the actor is still attached.
        private static void OversleepingSummon(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Enchantment helper) || !(helper.Target is Minion parent) || parent.Controller != controller
                || game.CurrentPlayer != controller || parent.Zone != controller.BoardZone || !parent.IsDormant || parent.IsSilenced // untouchable-ok: VAC_511e while-dormant actor must inspect its own Dormant parent on the board
                || !parent.AppliedEnchantments.Contains(helper) || helper[GameTag.ATTACHED] != parent.Id) return;
            new SummonTask("VAC_511t").Process(game, controller, source, target, stack);
        }

        // Replay a played card definition as a fresh automatic play for its controller through the shared AutoPlayRules
        // engine: spells are cast automatically (auto-targeted when required) and minions/weapons/locations enter play,
        // running Battlecries when the printed card has one.
        private static void ReplayPlayedCard(Game game, Controller controller, IEntity source, Card card, bool preferEnemies = false)
        {
            if (card == null || !card.Implemented || game.State != State.RUNNING) return;
            // AutoPlayRules.Play removes the card from its current zone before entering play / casting, so the fresh
            // copy is staged in the controller's setaside zone (the same staging used by Casts-When-Drawn PlayTask).
            var copy = Entity.FromCard(controller, card, zone: controller.SetasideZone);
            AutoPlayRules.Play(copy, source, preferEnemies: preferEnemies, battlecry: card[GameTag.BATTLECRY] != 0);
        }

        // VAC_406 Sleepy Resident: every other minion currently in play (both sides) falls asleep, modelled as exhausted
        // so it cannot attack; the normal turn-start reset wakes each controller's minions on their next turn.
        private static void SleepyResidentDeathrattle(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Minion[] others = controller.BoardZone.Interactable.Concat(controller.Opponent.BoardZone.Interactable)
                .Where(m => m.Id != source.Id && !m.IsDead && !m.ToBeDestroyed).ToArray();
            foreach (var minion in others) minion.IsExhausted = true;
        }

        // VAC_407 Chatty Macaw: walk the controller's PlayCard player actions backwards, match each to its played card
        // definition (RelatedPlayId -> CardPlayedFact), and replay the most recent implemented Spell whose chosen target
        // was an enemy character, preferring a random enemy target when the automatic play selects targets.
        private static void ChattyMacaw(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var actions = game.HistoryFacts.Query.PlayerActions()
                .Where(a => a.ControllerId == controller.Id && a.Kind == HistoryPlayerActionKind.PlayCard &&
                    a.SourceId != source.Id && a.TargetId != 0)
                .OrderByDescending(a => a.Sequence);
            foreach (var action in actions)
            {
                var play = game.HistoryFacts.Query.Plays().FirstOrDefault(p => p.PlayId == action.RelatedPlayId);
                if (play == null || !play.DefinitionKnown) continue;
                Card card = Cards.FromAssetId(play.DbfId);
                if (card == null || card.Type != CardType.SPELL || !card.Implemented) continue;
                bool enemyTarget = false;
                if (game.IdEntityDic.TryGetValue(action.TargetId, out var targetEntity) && targetEntity is ICharacter charTarget)
                    enemyTarget = charTarget.Controller == controller.Opponent;
                else if (controller.Opponent.GraveyardZone.Concat(controller.Opponent.BoardZone).Any(x => x.Id == action.TargetId && x is ICharacter)) // untouchable-ok: history target classification scans graveyard+board for controller ownership including untouchable/dormant characters
                    enemyTarget = true;
                else if (controller.GraveyardZone.Concat(controller.BoardZone).Any(x => x.Id == action.TargetId && x is ICharacter)) // untouchable-ok: history target classification scans graveyard+board for controller ownership including untouchable/dormant characters
                    enemyTarget = false;
                if (!enemyTarget) continue;
                ReplayPlayedCard(game, controller, source, card, preferEnemies: true);
                return;
            }
        }

        // VAC_443 Surfalopod: attach VAC_443e Ride the Wave to the controller.
        private static void SurfalopodBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_443e"), (IPlayable)source, controller);
        }

        // VAC_443 / Draw.cs hook: if the controller carries VAC_443e Ride the Wave, consume it and tell Draw.cs to
        // cast the just-drawn spell automatically as Cast When Drawn.
        internal static bool TryAutoCastDrawnSpell(Controller controller, Spell spell)
        {
            var ride = controller.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == "VAC_443e");
            if (ride == null) return false;
            ride.Remove();
            return true;
        }

        // VAC_415 Sasquawk: replay every card the controller played during their most recent completed turn, in order.
        private static void Sasquawk(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            HistoryWindow window = game.HistoryFacts.Query.PreviousTurnOf(controller.Id);
            var plays = game.HistoryFacts.Query.Plays(window)
                .Where(f => f.ControllerId == controller.Id)
                .OrderBy(f => f.Sequence).ToArray();
            foreach (var play in plays)
            {
                if (game.State != State.RUNNING) break;
                if (!play.DefinitionKnown) continue;
                ReplayPlayedCard(game, controller, source, Cards.FromAssetId(play.DbfId));
            }
        }

        // VAC_961 Pet Parrot: replay the controller's most recent recorded play paid at Cost 1.
        private static void PetParrot(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var last = game.HistoryFacts.Query.Plays()
                .Where(f => f.ControllerId == controller.Id && f.EntityId != source.Id && f.PaidCost == 1 && f.DefinitionKnown)
                .OrderBy(f => f.Sequence).LastOrDefault();
            if (last == null) return;
            ReplayPlayedCard(game, controller, source, Cards.FromAssetId(last.DbfId));
        }

        // VAC_333 Conniving Conman: replay the most recent controller play whose printed class is another class (neither
        // the hero's class nor Neutral).
        private static void ConnivingConman(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var plays = game.HistoryFacts.Query.Plays()
                .Where(f => f.ControllerId == controller.Id && f.EntityId != source.Id && f.DefinitionKnown)
                .OrderByDescending(f => f.Sequence);
            foreach (var play in plays)
            {
                Card card = Cards.FromAssetId(play.DbfId);
                if (card == null) continue;
                CardClass cls = card.Class;
                if (cls == controller.HeroClass || cls == CardClass.NEUTRAL || cls == CardClass.INVALID) continue;
                ReplayPlayedCard(game, controller, source, card);
                return;
            }
        }

        // VAC_408 Birdwatching: the suspended Discover's continuation receives the chosen physical deck minion in
        // stack.Playables; every copy of that card identity in hand, deck and battlefield gets VAC_408e (+2/+1).
        private static void BirdwatchingBuff(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            IPlayable chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null) return;
            foreach (var copy in controller.HandZone.Concat(controller.DeckZone).Concat(controller.BoardZone.Interactable).ToArray())
            {
                if (!copy.Card.IsSameCardAs(chosen.Card)) continue;
                Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_408e"), (IPlayable)source, copy);
            }
        }

        // VAC_420 Narain Soothfancy: add two independent copies of the top card of the deck to hand.
        private static void NarainSoothfancy(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.DeckZone.Count == 0) return;
            IPlayable top = controller.DeckZone[controller.DeckZone.Count - 1];
            if (top == null) return;
            for (int i = 0; i < 2 && !controller.HandZone.IsFull; i++)
                Generic.Copy(controller, (IPlayable)source, top, Zone.HAND);
        }

        // WORK_026 Burndown: draw three cards; each card that reaches hand is lit on fire (marker + 3-turn timer).
        private static void Burndown(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var lit = new List<IPlayable>();
            for (int i = 0; i < 3; i++)
            {
                var drawn = Generic.Draw(controller);
                if (drawn != null && drawn.Zone == controller.HandZone) lit.Add(drawn);
            }
            foreach (var held in lit)
            {
                Generic.AddEnchantmentBlock(game, Cards.FromId("WORK_026e2"), (IPlayable)source, held);
                Generic.AddEnchantmentBlock(game, Cards.FromId("WORK_026e3"), (IPlayable)source, held, 3);
                held.AppliedEnchantments.Last(e => e.Card.Id == "WORK_026e3")[PayloadRules.Generation] = game.Turn;
            }
        }

        // WORK_026 timer: at the start of each controller turn after the play turn, decrement the 3-turn counter; when
        // it reaches zero, move the still-held card from hand to the graveyard (destroyed from hand, no Deathrattle).
        private static void BurningCardTick(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Enchantment actor) || !(actor.Target is IPlayable held)) return;
            if (held.Zone != held.Controller.HandZone || actor[PayloadRules.Generation] == game.Turn) return;
            int remaining = actor[GameTag.TAG_SCRIPT_DATA_NUM_1] - 1;
            actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = remaining;
            if (remaining > 0) return;
            if (!DrawReplacementRules.DestroyOffboard(held))
                held.Controller.GraveyardZone.Add(held.Controller.HandZone.Remove(held));
        }

        // VAC_558 Sea Shanty cost counter: count the controller's PlayCard player actions whose played card was a Spell
        // (via RelatedPlayId -> CardPlayedFact.CardType) and whose recorded target was a character (hero or minion on either
        // side; non-targeted spells have TargetId 0 and location targets are not characters).
        private static int SpellsCastOnCharacters(Game game, Controller controller)
        {
            var plays = game.HistoryFacts.Query.Plays().ToList();
            int count = 0;
            foreach (var action in game.HistoryFacts.Query.PlayerActions())
            {
                if (action.ControllerId != controller.Id || action.Kind != HistoryPlayerActionKind.PlayCard || action.TargetId == 0) continue;
                var play = plays.FirstOrDefault(p => p.PlayId == action.RelatedPlayId);
                if (play == null || play.CardType != CardType.SPELL) continue;
                bool character = false;
                if (game.IdEntityDic.TryGetValue(action.TargetId, out var targetEntity) && targetEntity is ICharacter) character = true;
                else if (controller.BoardZone.Concat(controller.Opponent.BoardZone).Concat(controller.GraveyardZone).Concat(controller.Opponent.GraveyardZone) // untouchable-ok: VAC_558 historical cast-target resolution includes board/graveyard entities that have since died or become dormant
                    .Any(x => x.Id == action.TargetId && x is ICharacter)) character = true;
                if (character) count++;
            }
            return count;
        }

        // VAC_336 Maestra, Mask Merchant: Discover over implemented collectible Hero cards from another class.
        private static void MaestraMaskMerchant(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Card[] heroes = Cards.All.Where(c => c != null && c.Collectible && c.Implemented && WildCatalog.IsConstructed(c.Id) &&
                    c.Type == CardType.HERO && c.Class != controller.HeroClass && c.Class != CardClass.NEUTRAL && c.Class != CardClass.INVALID)
                .OrderBy(c => c.AssetId).ToArray();
            if (heroes.Length == 0) return;
            DiscoverFromPool(game, controller, source, heroes);
        }

        // VAC_935 Carry-On Grub: move up to two top deck cards into the controller's setaside zone, create a 1-Cost
        // Suitcase card in hand and record the packed entities' ids in its script tags.
        private static void CarryOnGrub(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var packed = new List<IPlayable>();
            for (int i = 0; i < 2 && controller.DeckZone.Count > 0; i++)
            {
                IPlayable top = controller.DeckZone[controller.DeckZone.Count - 1];
                if (top == null) break;
                controller.DeckZone.Remove(top);
                controller.SetasideZone.Add(top);
                packed.Add(top);
            }
            string tokenId = packed.Count >= 2 ? "VAC_935t" : "VAC_935t2";
            var suitcase = Entity.FromCard(controller, Cards.FromId(tokenId));
            if (packed.Count >= 1) suitcase[GameTag.TAG_SCRIPT_DATA_NUM_1] = packed[0].Id;
            if (packed.Count >= 2) suitcase[GameTag.TAG_SCRIPT_DATA_NUM_2] = packed[1].Id;
            Generic.AddHandPhase(controller, suitcase);
        }

        // Carry-On Suitcase: return each still-packed entity (recorded by entity id in the script tags) from setaside to hand.
        private static void CarryOnSuitcase(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable suitcase)) return;
            foreach (GameTag tag in new[] { GameTag.TAG_SCRIPT_DATA_NUM_1, GameTag.TAG_SCRIPT_DATA_NUM_2 })
            {
                int id = suitcase[tag];
                if (id == 0 || !game.IdEntityDic.TryGetValue(id, out var entity) || !(entity is IPlayable packed)) continue;
                if (packed.Zone != controller.SetasideZone) continue;
                controller.SetasideZone.Remove(packed);
                Generic.AddHandPhase(controller, packed);
            }
        }

        // WORK_006 Robocaller: while held in hand at the start of the controller's turn, reroll the three dial tags to
        // independent random Costs in 0..9 (each roll goes through the game RNG).
        private static void RobocallerDial(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion robot) || robot.Zone != controller.HandZone || robot.Card.Id != "WORK_006") return;
            foreach (GameTag dial in new[] { GameTag.TAG_SCRIPT_DATA_NUM_1, GameTag.TAG_SCRIPT_DATA_NUM_2, GameTag.TAG_SCRIPT_DATA_NUM_3 })
            {
                robot[dial] = game.Random.Next(0, 10);
                game.OnRandomHappened(true);
            }
        }

        // WORK_006 Robocaller Battlecry: for each dialed Cost, draw a random card of that Cost from the deck; Costs
        // with no matching card (and any further dials once the deck is empty) draw nothing. Repeated Costs draw again.
        private static void RobocallerBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion robot)) return;
            foreach (GameTag dial in new[] { GameTag.TAG_SCRIPT_DATA_NUM_1, GameTag.TAG_SCRIPT_DATA_NUM_2, GameTag.TAG_SCRIPT_DATA_NUM_3 })
            {
                int cost = Math.Max(0, Math.Min(10, robot[dial]));
                IPlayable[] candidates = controller.DeckZone.Where(c => c.Card.Cost == cost).ToArray();
                if (candidates.Length == 0) continue;
                IPlayable pick = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
                if (candidates.Length > 1) game.OnRandomHappened(true);
                Generic.Draw(controller, pick);
            }
        }

        // VAC_525 The Ryecleaver Deathrattle: add the second Slice of Bread to the right side of hand, then remove every
        // minion card between the first and second Slice. Each packed minion goes to setaside and is recorded by entity id
        // in one VAC_525e Sandwich Tracker enchant on a fresh VAC_525t2 Minion Sandwich added to the right side of hand.
        private static void RyecleaverDeathrattle(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Generic.AddHandPhase(controller, Entity.FromCard(controller, Cards.FromId("VAC_525t1")));
            var hand = controller.HandZone.ToArray();
            int first = Array.FindIndex(hand, c => c.Card.Id == "VAC_525t1");
            int last = Array.FindLastIndex(hand, c => c.Card.Id == "VAC_525t1");
            if (first < 0 || last <= first) return;
            var packed = new List<Minion>();
            for (int i = first + 1; i < last; i++)
                if (hand[i] is Minion m) packed.Add(m);
            if (packed.Count == 0) return;
            foreach (var m in packed)
            {
                controller.HandZone.Remove(m);
                controller.SetasideZone.Add(m);
            }
            var sandwich = Entity.FromCard(controller, Cards.FromId("VAC_525t2"));
            Generic.AddHandPhase(controller, sandwich);
            foreach (var m in packed)
                Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_525e"), (IPlayable)sandwich, sandwich, m.Id);
        }

        // VAC_525t2 Minion Sandwich: summon every still-packed minion recorded on the Sandwich's VAC_525e trackers.
        private static void MinionSandwich(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable sandwich)) return;
            var trackers = sandwich.AppliedEnchantments?.Where(e => e.Card.Id == "VAC_525e").ToArray();
            if (trackers == null) return;
            foreach (var tracker in trackers)
            {
                int id = tracker[GameTag.TAG_SCRIPT_DATA_NUM_1];
                if (id == 0 || !game.IdEntityDic.TryGetValue(id, out var entity) || !(entity is Minion packed)) continue;
                if (packed.Zone != controller.SetasideZone) continue;
                controller.SetasideZone.Remove(packed);
                Generic.SummonBlock(game, packed, -1, source);
            }
        }

        // WORK_042 Carnivorous Cubicle Battlecry: record the chosen friendly minion's definition, then destroy it.
        private static void CubicleBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion cubicle) || !(target is Minion victim) || victim.Controller != controller || victim.Zone != controller.BoardZone) return;
            cubicle[GameTag.TAG_SCRIPT_DATA_NUM_1] = victim.Card.AssetId;
            victim.Destroy();
            game.DeathProcessingAndAuraUpdate();
        }

        // WORK_042 Carnivorous Cubicle end-of-turn trigger: while the Cubicle itself is alive on the board, summon a
        // fresh copy of the minion recorded by its Battlecry.
        private static void CubicleEndTurn(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion cubicle) || cubicle.Zone != controller.BoardZone || cubicle.IsDead || cubicle.ToBeDestroyed) return;
            int asset = cubicle[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (asset == 0 || controller.BoardZone.IsFull) return;
            Card card = Cards.FromAssetId(asset);
            if (card == null) return;
            var copy = (Minion)Entity.FromCard(controller, card,
                new EntityData { [GameTag.CREATOR] = cubicle.Id, [GameTag.DISPLAYED_CREATOR] = cubicle.Id });
            Generic.SummonBlock(game, copy, -1, cubicle);
        }

        // Live catalog filter for Discover pools: collectible, implemented, Wild-legal cards only, so every offer is
        // playable offline. The caller supplies the set / type / tribe / cost predicate.
        private static IEnumerable<Card> DiscoverableCards(Func<Card, bool> filter) =>
            Cards.All.Where(c => c != null && c.Collectible && c.Implemented && WildCatalog.IsConstructed(c.Id) && filter(c));

        // Custom-pool Discover through the shared choice engine (same wiring as WW_411 Stick Up): three distinct
        // identities sampled by DiscoverTask.GetChoices, offered set-aside as a semantic Discover, and delivered to
        // hand by ChoiceAction.HAND when picked. The source card itself is never offered.
        private static void DiscoverFromPool(Game game, Controller controller, IEntity source, IEnumerable<Card> candidates, int count = 3)
        {
            string sourceId = (source as IPlayable)?.Card?.Id;
            Card[] pool = candidates.Where(c => c != null && c.Id != sourceId)
                .GroupBy(c => c.Id, StringComparer.Ordinal).Select(group => group.First())
                .OrderBy(c => c.AssetId).ToArray();
            if (pool.Length == 0) return;
            Card[] offers = DiscoverTask.GetChoices(new[] { pool }, count, game.Random);
            if (offers.Length == 0) return;
            if (!Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, ChoiceAction.HAND, offers, null)) return;
            Choice choice = controller.Choice;
            while (choice?.NextChoice != null) choice = choice.NextChoice;
            if (choice == null) return;
            foreach (int id in choice.Choices) DiscoverRealRules.PrepareDiscover(source, game.IdEntityDic[id]);
        }

        // Felfire Bonfire: deal 4 spell-damage-scaled damage to the chosen minion, settle deaths, and if the target
        // died attach VAC_952e to the controller for the next Deathrattle minion discount.
        private static void FelfireBonfire(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion victim)) return;
            new DamageTask(4, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            game.DeathProcessingAndAuraUpdate();
            if (game.State != State.RUNNING) return;
            if (victim.IsDead || victim.Zone != victim.Controller.BoardZone)
                new AddEnchantmentTask("VAC_952e", EntityType.CONTROLLER).Process(game, controller, source, target, stack);
        }

        // Corpsicle: deal 3 spell-damage-scaled damage to the chosen character; if 3 Corpses are available, spend
        // them and attach VAC_427e so a fresh Corpsicle returns to hand at the end of this turn.
        private static void Corpsicle(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is ICharacter)) return;
            new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            if (game.State != State.RUNNING) return;
            if (CorpseRules.TrySpend(controller, 3, source))
                new AddEnchantmentTask("VAC_427e", EntityType.CONTROLLER).Process(game, controller, source, target, stack);
        }

        // Package Dealer: after a friendly draw, roll one game-RNG 50% chance to draw another card. The extra draw
        // fires the DRAW listener again, so the chain continues until a roll fails or the deck runs out.
        private static void PackageDealer(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.State != State.RUNNING) return;
            if (game.Random.Next(2) != 0) return;
            game.OnRandomHappened(true);
            new DrawTask(1).Process(game, controller, source, target, stack);
        }

        // Fresh token summon through the shared summon block; returns the minion (null-safe check via Zone at callers).
        private static Minion SummonFresh(Game game, Controller owner, IEntity source, string cardId)
        {
            var minion = (Minion)Entity.FromCard(owner, Cards.FromId(cardId));
            Generic.SummonBlock(game, minion, -1, source);
            return minion;
        }

        // Give one summon-and-attack minion a single forced attack on a random living enemy character.
        private static void AttackRandomEnemy(Game game, Controller controller, Minion attacker, TaskStack stack)
        {
            if (attacker.Zone != controller.BoardZone || attacker.IsDead || attacker.ToBeDestroyed || attacker.Untouchable) return;
            var enemies = new List<ICharacter> { controller.Opponent.Hero };
            enemies.AddRange(controller.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed));
            if (enemies.Count == 0) return;
            ICharacter victim = enemies.Count == 1 ? enemies[0] : enemies[game.Random.Next(enemies.Count)];
            if (enemies.Count > 1) game.OnRandomHappened(true);
            new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, attacker, victim, stack);
        }

        // Ghouls' Night: summon up to five 1/1 Ghouls, then each living Ghoul attacks a random enemy.
        private static void GhoulsNight(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var ghouls = new List<Minion>();
            for (int i = 0; i < 5 && !controller.BoardZone.IsFull; i++)
            {
                var ghoul = SummonFresh(game, controller, source, "VAC_445t");
                if (ghoul.Zone == controller.BoardZone) ghouls.Add(ghoul);
            }
            foreach (var ghoul in ghouls) AttackRandomEnemy(game, controller, ghoul, stack);
        }

        // Furious Fowls: summon two 3/3 Angry Birds (Immune while attacking), then each living Bird attacks the chosen
        // enemy. If a minion target dies to the first Bird, the second Bird does not attack a dead target.
        private static void FuriousFowls(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is ICharacter chosen)) return;
            var birds = new List<Minion>();
            for (int i = 0; i < 2 && !controller.BoardZone.IsFull; i++)
            {
                var bird = SummonFresh(game, controller, source, "VAC_410t");
                if (bird.Zone == controller.BoardZone) birds.Add(bird);
            }
            foreach (var bird in birds)
            {
                bool targetAlive = chosen is Hero hero ? hero.Health > 0 && !hero.ToBeDestroyed
                    : chosen is Minion minion && minion.Zone == minion.Controller.BoardZone && !minion.IsDead && !minion.ToBeDestroyed;
                if (!targetAlive || bird.Zone != controller.BoardZone || bird.IsDead || bird.ToBeDestroyed) continue;
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, bird, chosen, stack);
            }
        }

        // Bayfin Bodybuilder: silence the opponent's freshly summoned minion (during our turn) and destroy it.
        private static void BayfinBodybuilder(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion summoned) || summoned.Controller != controller.Opponent ||
                summoned.Zone != controller.Opponent.BoardZone || summoned.IsDead || summoned.ToBeDestroyed) return;
            new SilenceTask(EntityType.TARGET).Process(game, controller, source, target, stack);
            if (summoned.Zone == controller.Opponent.BoardZone && !summoned.ToBeDestroyed)
                new DestroyTask(EntityType.TARGET, true).Process(game, controller, source, target, stack);
        }

        // Coconut Cannoneer: the friendly attacker (event target) must sit immediately next to this minion. The
        // position is read from LastBoardPosition if the attacker died in the combat it just finished.
        private static void CoconutCannoneer(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion self) || self.Zone != controller.BoardZone || self.IsDead || self.ToBeDestroyed || self.Untouchable) return;
            var attacker = target as Minion ?? game.CurrentEventData?.EventSource as Minion;
            if (attacker == null || attacker.Controller != controller) return;
            int position = attacker.Zone == controller.BoardZone ? attacker.ZonePosition : attacker.LastBoardPosition;
            if (Math.Abs(position - self.ZonePosition) != 1) return;
            ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1).Process(game, controller, source, target, stack);
        }

        // Muensterosity: summon a 1-mana 1/1 Cheese Elemental token whose Attack and Health are set to this minion's
        // current stats (same entry-stat pattern as Murloc Growfin's token).
        private static void Muensterosity(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || me.IsDead || me.ToBeDestroyed || controller.BoardZone.IsFull) return;
            var cheese = (Minion)Entity.FromCard(controller, Cards.FromId("VAC_339t"),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = me.Id, [GameTag.CREATOR] = me.Id });
            cheese.AttackDamage = me.AttackDamage;
            cheese.BaseHealth = me.Health;
            Generic.SummonBlock(game, cheese, -1, me);
        }

        // Hamm, the Hungry: eat one random minion from the opponent's deck (removed from the deck and set aside) and
        // gain VAC_340e +2/+2.
        private static void HammTheHungry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || me.IsDead || me.ToBeDestroyed) return;
            var prey = controller.Opponent.DeckZone.OfType<Minion>().Where(m => !m.ToBeDestroyed).ToArray();
            if (prey.Length == 0) return;
            Minion eaten = prey.Length == 1 ? prey[0] : prey[game.Random.Next(prey.Length)];
            if (prey.Length > 1) game.OnRandomHappened(true);
            controller.Opponent.DeckZone.Remove(eaten);
            controller.Opponent.SetasideZone.Add(eaten);
            Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_340e"), me, me);
        }

        // Undercooked Calamari: destroy the targeted enemy minion only when its Attack is <= this minion's Attack.
        private static void UndercookedCalamari(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (source is Minion me && target is Minion enemy && enemy.Controller == controller.Opponent &&
                enemy.Zone == controller.Opponent.BoardZone && !enemy.ToBeDestroyed && enemy.AttackDamage <= me.AttackDamage)
                new DestroyTask(EntityType.TARGET, true).Process(game, controller, source, target, stack);
        }

        // A. F. Kay: every other friendly minion that made no attack this turn receives VAC_446e +2/+2.
        private static void AfkEndTurn(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            foreach (var m in controller.BoardZone.Interactable
                .Where(m => !ReferenceEquals(m, source) && !m.IsDead && !m.ToBeDestroyed && m.NumAttacksThisTurn == 0).ToArray())
                Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_446e"), (IPlayable)source, m);
        }

        // Fearless Flamejuggler: one VAC_942e +1/+1 per point of damage the controller's hero has taken this turn.
        private static void FearlessFlamejuggler(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone) return;
            int damage = controller.Hero.DamageTakenThisTurn;
            for (int i = 0; i < damage; i++)
                Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_942e"), me, me);
        }

        // Dread Deserter: charge only when the card did not start in the controller's deck.
        private static void DreadDeserter(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone) return;
            if (game.HistoryFacts.Query.StartedInDeck(me.Id, controller.Id)) return;
            me[GameTag.CHARGE] = 1;
            if (game.CurrentPlayer == controller && me.NumAttacksThisTurn == 0) me.IsExhausted = false;
        }

        // Location reopen listeners (VAC_425 Horizon's Edge, VAC_929 Dangerous Cliffside): reopen only the live
        // location that owns the trigger; a location retired on its final charge (or no longer registered) is ignored.
        private static void ReopenLocation(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is BoardObject location) || location.Controller != controller || location.Zone != controller.BoardZone ||
                location.ToBeDestroyed || location.Durability <= 0 ||
                !game.IdEntityDic.TryGetValue(location.Id, out var registered) || !ReferenceEquals(registered, location)) return;
            LocationRules.Reopen(location);
        }

        // VAC_956 XB-931 Housekeeper: called by LocationRules.Complete for every completed activation. Each live,
        // unsilenced XB-931 on the activating controller's board grants 3 Armor.
        internal static void OnLocationUsed(Controller controller, BoardObject location)
        {
            if (controller == null) return;
            var game = controller.Game;
            if (game.State != State.RUNNING) return;
            foreach (var housekeeper in controller.BoardZone.Interactable
                .Where(m => !m.IsDead && !m.ToBeDestroyed && !m.IsSilenced && m.Card.Id == "VAC_956").ToArray())
                new ArmorTask(3).Process(game, controller, housekeeper, housekeeper, new TaskStack());
        }

        // Tsunami: summon three 3/6 Water Elementals (or as many as fit), then each surviving one attacks a random
        // enemy character (enemy hero or a living enemy minion). AttackTask runs the ordinary combat pipeline; the
        // tokens' FREEZE tag freezes whatever they damage.
        private static void Tsunami(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var elementals = new List<Minion>();
            for (int i = 0; i < 3 && !controller.BoardZone.IsFull; i++)
            {
                var elemental = (Minion)Entity.FromCard(controller, Cards.FromId("VAC_509t"));
                Generic.SummonBlock(game, elemental, -1, source);
                if (elemental.Zone == controller.BoardZone) elementals.Add(elemental);
            }
            foreach (var elemental in elementals)
            {
                if (elemental.Zone != controller.BoardZone || elemental.IsDead || elemental.Untouchable) continue;
                var enemies = new List<ICharacter> { controller.Opponent.Hero };
                enemies.AddRange(controller.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed));
                if (enemies.Count == 0) break;
                ICharacter victim = enemies.Count == 1 ? enemies[0] : enemies[game.Random.Next(enemies.Count)];
                if (enemies.Count > 1) game.OnRandomHappened(true);
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, elemental, victim, stack);
            }
        }

        private static void RequireSpell(Card card, string id, int cost, CardClass cardClass, Rarity rarity, int school)
        {
            Require(card, id, CardType.SPELL, cost, 0, 0, cardClass, rarity);
            if (card[GameTag.SPELL_SCHOOL] != school)
                throw new InvalidOperationException("Unexpected printed spell school: " + id);
        }

        private static void RequireToken(Card card, string id, CardType type, int cost, int atk, int health, CardClass cardClass, Rarity rarity = Rarity.INVALID)
        {
            if (card.Id != id || card.Type != type || card.Cost != cost || card.Class != cardClass ||
                card.Rarity != rarity || (int)card.Set != SetId || card.Collectible ||
                (type == CardType.MINION && (card.ATK != atk || card.Health != health)))
                throw new InvalidOperationException("Unexpected printed token: " + id);
        }

        private static void Require(Card card, string id, CardType type, int cost, int atk, int health,
            CardClass cardClass, Rarity rarity)
        {
            if (card.Id != id || card.Type != type || card.Cost != cost ||
                card.Class != cardClass || card.Rarity != rarity || (int)card.Set != SetId ||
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
                card.Rarity != Rarity.INVALID || (int)card.Set != SetId || card.Collectible)
                throw new InvalidOperationException("Unexpected printed enchantment: " + id);
        }
    }
}
