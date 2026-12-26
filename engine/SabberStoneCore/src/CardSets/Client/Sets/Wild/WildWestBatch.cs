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
    /// SHOWDOWN IN THE BADLANDS (WILD_WEST, set 1892) batch: collectible WW/DEEP cards that were still missing an
    /// executable script, together with the tokens and enchantments they create. Every effect is built on an existing
    /// shared engine primitive (Battlecry / Deathrattle / spell tasks, TURN_END triggers, printed keyword rules and the
    /// Quickdraw hand-entry rule in <see cref="QuickdrawRules"/>). Registered by <see cref="WildModules"/> as Wild
    /// effect modules and kept out of the frozen legacy random pools. Runtime proofs: WildWestBatchProof.cs.
    /// </summary>
    internal static class WildWestBatch
    {
        private const int WildWest = 1892;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            ChooseOneOptions.Overrides["WW_821"] = new[] { "WW_821t1", "WW_821t2" };
            void Ready(Card card)
            {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
            }
            void Add(int dbf, string id, Action<Card> configure)
            {
                register(dbf, id, card => { Ready(card); configure?.Invoke(card); });
            }

            // ================================================================ Neutral Battlecry partners

            // [WW_901] Greedy Partner — 2-mana 2/3 Neutral Common: Battlecry: If you're holding another 2-Cost card,
            // get a Coin. "Another" excludes the played minion itself (it is already off the hand at resolution).
            Add(98704, "WW_901", card =>
            {
                Require(card, "WW_901", CardType.MINION, 2, 2, 3, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1, "WW_901", "Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(GreedyPartner) };
            });

            // [WW_906] Rowdy Partner — 4-mana 4/3 Neutral Common: Battlecry: If you're holding another 4-Cost card,
            // deal 4 damage. The damage target (any character) is only offered while the condition holds, so the
            // minion can still be played untargeted when no other 4-Cost card is held (SourceTargetingPredicate).
            Add(98750, "WW_906", card =>
            {
                Require(card, "WW_906", CardType.MINION, 4, 4, 3, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1, "WW_906", "Battlecry");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
                card.SourceTargetingPredicate = (source, target) => HoldsAnotherWithCost(source, 4);
                card.Power = new Power { PowerTask = new CustomTask(RowdyPartner) };
            });

            // ================================================================ Draw / trigger engines

            // [WW_391] Gold Panner — 2-mana 1/2 Neutral Common: At the end of your turn, draw a card.
            Add(101966, "WW_391", card =>
            {
                Require(card, "WW_391", CardType.MINION, 2, 1, 2, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new DrawTask(1) }
                };
            });

            // [WW_344] Hi Ho Silverwing — 2-mana 2/1 Paladin Rare Dragon with Divine Shield:
            // Deathrattle: Draw a Holy spell. SPell school 5 is Holy; a non-spell or another school is not drawn.
            Add(100284, "WW_344", card =>
            {
                Require(card, "WW_344", CardType.MINION, 2, 2, 1, CardClass.PALADIN, Rarity.RARE);
                Require(card.IsRace(Race.DRAGON) && card[GameTag.DIVINE_SHIELD] == 1 && card.Deathrattle,
                    "WW_344", "Dragon Divine Shield Deathrattle");
                card.Power = new Power
                {
                    DeathrattleTask = ComplexTask.DrawFromDeck(1,
                        new SelfCondition(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 5))
                };
            });

            // [DEEP_008] Needlerock Totem — 2-mana 0/2 Shaman/Warrior Common Totem:
            // At the end of your turn, gain 2 Armor and draw a card.
            Add(102172, "DEEP_008", card =>
            {
                Require(card, "DEEP_008", CardType.MINION, 2, 0, 2, CardClass.SHAMAN, Rarity.COMMON);
                Require(card.IsRace(Race.TOTEM), "DEEP_008", "Totem");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        SingleTask = ComplexTask.Create(new ArmorTask(2), new DrawTask(1))
                    }
                };
            });

            // [DEEP_030] Elementium Geode — 2-mana 2/1 Warlock Rare Elemental:
            // Battlecry and Deathrattle: Draw a card. Deal 2 damage to your hero.
            Add(102435, "DEEP_030", card =>
            {
                Require(card, "DEEP_030", CardType.MINION, 2, 2, 1, CardClass.WARLOCK, Rarity.RARE);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1 && card.Deathrattle,
                    "DEEP_030", "Elemental Battlecry Deathrattle");
                ISimpleTask cycle = ComplexTask.Create(new DrawTask(1), new DamageTask(2, EntityType.HERO));
                card.Power = new Power { PowerTask = cycle, DeathrattleTask = cycle };
            });

            // [DEEP_023] Hidden Gem — 2-mana 2/2 Priest/Rogue Common Elemental with Stealth:
            // At the end of your turn, restore 2 Health to all friendly characters (hero and friendly minions).
            Add(102422, "DEEP_023", card =>
            {
                Require(card, "DEEP_023", CardType.MINION, 2, 2, 2, CardClass.PRIEST, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.STEALTH] == 1, "DEEP_023", "Elemental Stealth");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new HealTask(2, EntityType.FRIENDS) }
                };
            });

            // [DEEP_034] Shale Spider — 2-mana 3/2 Neutral Rare Elemental:
            // Battlecry: If you played an Elemental last turn, draw a card. Read from the shared
            // Controller.NumElementalsPlayedLastTurn counter (the same state SelfCondition.ElementalPlayedLastTurn reads).
            Add(102732, "DEEP_034", card =>
            {
                Require(card, "DEEP_034", CardType.MINION, 2, 3, 2, CardClass.NEUTRAL, Rarity.RARE);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "DEEP_034", "Elemental Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(ShaleSpider) };
            });

            // ================================================================ Keyword-only bodies

            // [DEEP_006] Stone Drake — 6-mana 2/8 Neutral Common Dragon:
            // Divine Shield, Taunt, Lifesteal, Elusive. Every keyword is a shared printed rule (Elusive = client tag 1211
            // is mapped by Card to the spell/Hero-Power targeting protection), so the script adds nothing.
            Add(102162, "DEEP_006", card =>
            {
                Require(card, "DEEP_006", CardType.MINION, 6, 2, 8, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.DRAGON) && card[GameTag.DIVINE_SHIELD] == 1 && card[GameTag.TAUNT] == 1 &&
                    card[GameTag.LIFESTEAL] == 1 && card[(GameTag)1211] == 1, "DEEP_006", "Dragon keywords");
                card.Power = new Power();
            });

            // [WW_382] Walking Mountain — 9-mana 4/16 Shaman Epic Elemental:
            // Rush, Lifesteal, Mega-Windfury, Overload: (2). The printed OVERLOAD tag is the boolean (1); the amount
            // lives in the script-set Card.Overload property, so OverloadBlock owes 2 Mana next turn.
            Add(101482, "WW_382", card =>
            {
                Require(card, "WW_382", CardType.MINION, 9, 4, 16, CardClass.SHAMAN, Rarity.EPIC);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.RUSH] == 1 && card[GameTag.LIFESTEAL] == 1 &&
                    card[GameTag.MEGA_WINDFURY] == 1 && card[GameTag.OVERLOAD] == 1, "WW_382", "Elemental keywords");
                card.Overload = 2;
                card.Power = new Power();
            });

            // ================================================================ Summon tokens

            // [WW_806] Sneaky Snakes — 1-mana Hunter Common spell: Summon two 1/1 Snakes with Stealth.
            Add(100171, "WW_806", card =>
            {
                Require(card, "WW_806", CardType.SPELL, 1, 0, 0, CardClass.HUNTER, Rarity.COMMON);
                card.Power = new Power { PowerTask = new SummonTask("WW_806t", 2) };
            });
            // [WW_806t] Sidewinder — 1-mana 1/1 Hunter Beast token with Stealth.
            Add(100185, "WW_806t", card =>
            {
                Require(card, "WW_806t", CardType.MINION, 1, 1, 1, CardClass.HUNTER, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.BEAST) && card[GameTag.STEALTH] == 1,
                    "WW_806t", "non-collectible Stealth Beast");
                card.Power = new Power();
            });

            // [WW_090] Giant Tumbleweed!!! — 7-mana Shaman Rare Nature spell:
            // Deal $6 damage to all minions. Summon a 6/6 Tumbleweed (WW_090t). Spell Damage adds to each hit.
            Add(102059, "WW_090", card =>
            {
                Require(card, "WW_090", CardType.SPELL, 7, 0, 0, CardClass.SHAMAN, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 4, "WW_090", "Nature spell");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(6, EntityType.ALLMINIONS, spellDmg: true),
                        new SummonTask("WW_090t"))
                };
            });
            // [WW_090t] Tumbleweed — 6-mana 6/6 Shaman Elemental token.
            Add(102060, "WW_090t", card =>
            {
                Require(card, "WW_090t", CardType.MINION, 6, 6, 6, CardClass.SHAMAN, Rarity.INVALID);
                Require(!card.Collectible, "WW_090t", "non-collectible token");
                card.Power = new Power();
            });

            // ================================================================ Battlecry / Deathrattle buffs

            // [WW_342] Lawful Longarm — 5-mana 1/5 Paladin Common with Rush and Lifesteal:
            // Battlecry: Gain +1 Attack for each card in your hand. One WW_342e (+1 Attack) per other hand card.
            Add(100230, "WW_342", card =>
            {
                Require(card, "WW_342", CardType.MINION, 5, 1, 5, CardClass.PALADIN, Rarity.COMMON);
                Require(card[GameTag.RUSH] == 1 && card[GameTag.LIFESTEAL] == 1 && card[GameTag.BATTLECRY] == 1,
                    "WW_342", "Rush Lifesteal Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(LawfulLongarm) };
            });
            // [WW_342e] Law Abiding — +1 Attack.
            Add(100233, "WW_342e", card =>
            {
                RequireEnchant(card, "WW_342e", CardClass.PALADIN, "Law Abiding");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
            });

            // [WW_423] Saloon Brewmaster — 2-mana 2/2 Neutral Common:
            // Battlecry: Return a friendly minion to your hand. Give it +2/+2 (WW_423e on the returned hand entity).
            Add(101871, "WW_423", card =>
            {
                Require(card, "WW_423", CardType.MINION, 2, 2, 2, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1, "WW_423", "Battlecry");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(SaloonBrewmaster) };
            });
            // [WW_423e] Order Up! — +2/+2.
            Add(109377, "WW_423e", card =>
            {
                RequireEnchant(card, "WW_423e", CardClass.NEUTRAL, "Order Up!");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
            });

            // [WW_807] Messenger Buzzard — 2-mana 1/2 Hunter Common Beast:
            // Deathrattle: Draw a Beast. Give minions in your hand +1/+1 (WW_807e; the freshly drawn Beast is in hand
            // by then and receives the buff too, spells and non-minion cards are untouched).
            Add(100191, "WW_807", card =>
            {
                Require(card, "WW_807", CardType.MINION, 2, 1, 2, CardClass.HUNTER, Rarity.COMMON);
                Require(card.IsRace(Race.BEAST) && card.Deathrattle, "WW_807", "Beast Deathrattle");
                card.Power = new Power
                {
                    DeathrattleTask = ComplexTask.Create(
                        ComplexTask.DrawFromDeck(1, SelfCondition.IsRace(Race.BEAST)),
                        new CustomTask(BuffHandMinions))
                };
            });
            // [WW_807e] A Message — +1/+1.
            Add(101074, "WW_807e", card =>
            {
                RequireEnchant(card, "WW_807e", CardClass.HUNTER, "A Message");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [WW_367] Unlucky Powderman — 2-mana 2/2 Warrior Rare with Taunt:
            // Deathrattle: Give Taunt minions in your hand and deck +1/+1 (WW_367e).
            Add(101264, "WW_367", card =>
            {
                Require(card, "WW_367", CardType.MINION, 2, 2, 2, CardClass.WARRIOR, Rarity.RARE);
                Require(card[GameTag.TAUNT] == 1 && card.Deathrattle, "WW_367", "Taunt Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(BuffTauntMinionsInHandAndDeck) };
            });
            // [WW_367e] Coal Dust — +1/+1.
            Add(103567, "WW_367e", card =>
            {
                RequireEnchant(card, "WW_367e", CardClass.WARRIOR, "Coal Dust");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // ================================================================ Quickdraw cards

            // [WW_363] Bounty Wrangler — 3-mana 3/4 Rogue Rare: Quickdraw or Combo: Get a Coin.
            // Combo activation replaces PowerTask with ComboTask, so the Combo branch is an unconditional Coin and the
            // Power branch grants it only while Quickdraw is active; holding the card across a turn gives nothing.
            Add(101133, "WW_363", card =>
            {
                Require(card, "WW_363", CardType.MINION, 3, 3, 4, CardClass.ROGUE, Rarity.RARE);
                Require(card[GameTag.COMBO] == 1 && card[(GameTag)QuickdrawRules.QuickdrawTagId] == 1,
                    "WW_363", "Combo Quickdraw");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(QuickdrawCoin),
                    ComboTask = new AddCardTo("GAME_005", EntityType.HAND)
                };
            });

            // [WW_808] Silver Serpent — 3-mana 2/3 Hunter Common Beast with Rush and Poisonous:
            // Quickdraw: Gain Immune this turn (WW_808e, a one-turn enchantment removed when the turn ends).
            Add(100172, "WW_808", card =>
            {
                Require(card, "WW_808", CardType.MINION, 3, 2, 3, CardClass.HUNTER, Rarity.COMMON);
                Require(card.IsRace(Race.BEAST) && card[GameTag.RUSH] == 1 && card[GameTag.POISONOUS] == 1 &&
                    card[(GameTag)QuickdrawRules.QuickdrawTagId] == 1, "WW_808", "Beast Rush Poisonous Quickdraw");
                card.Power = new Power { PowerTask = new CustomTask(SilverSerpent) };
            });
            // [WW_808e] Silver Fangs — Immune this turn.
            Add(101940, "WW_808e", card =>
            {
                RequireEnchant(card, "WW_808e", CardClass.HUNTER, "Silver Fangs");
                Require(card[GameTag.TAG_ONE_TURN_EFFECT] == 1, "WW_808e", "one-turn effect");
                card.Power = new Power { Enchant = new Enchant(Effects.Immune) { IsOneTurnEffect = true } };
            });

            // ================================================================ Spells: damage, discard, steal

            // [DEEP_011] Burning Heart — 1-mana Demon Hunter/Warrior Common Fire spell:
            // Deal $2 damage to a minion. If it survives, give your hero +3 Attack this turn (DEEP_011e).
            Add(102249, "DEEP_011", card =>
            {
                Require(card, "DEEP_011", CardType.SPELL, 1, 0, 0, CardClass.WARRIOR, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 2, "DEEP_011", "Fire spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(BurningHeart) };
            });
            // [DEEP_011e] Heart of Fire — +3 Attack this turn.
            Add(105125, "DEEP_011e", card =>
            {
                RequireEnchant(card, "DEEP_011e", CardClass.NEUTRAL, "Heart of Fire");
                Require(card[GameTag.TAG_ONE_TURN_EFFECT] == 1, "DEEP_011e", "one-turn effect");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3)) { IsOneTurnEffect = true } };
            });

            // [WW_436] Trolley Problem — 3-mana Warlock Epic spell, Quickdraw:
            // Discard your lowest Cost spell. Summon two 3/3 Tram Cars with Rush. Quickdraw: Don't discard.
            Add(103462, "WW_436", card =>
            {
                Require(card, "WW_436", CardType.SPELL, 3, 0, 0, CardClass.WARLOCK, Rarity.EPIC);
                Require(card[GameTag.SPELL_SCHOOL] == 0 && card[(GameTag)QuickdrawRules.QuickdrawTagId] == 1,
                    "WW_436", "Warlock Quickdraw spell");
                card.Power = new Power { PowerTask = new CustomTask(TrolleyProblem) };
            });
            // [WW_437t] Tram Car — 3-mana 3/3 Warlock token with Rush.
            Add(103464, "WW_437t", card =>
            {
                Require(card, "WW_437t", CardType.MINION, 3, 3, 3, CardClass.WARLOCK, Rarity.INVALID);
                Require(!card.Collectible && card[GameTag.RUSH] == 1, "WW_437t", "non-collectible Rush token");
                card.Power = new Power();
            });

            // [DEEP_021] Shadow Word: Steal — 5-mana Priest/Rogue Rare Shadow spell:
            // Return an enemy minion to YOUR hand. The stolen minion is reset like any bounced minion (damage,
            // enchantments and silences removed) and enters the caster's hand; a full hand destroys it instead.
            Add(104537, "DEEP_021", card =>
            {
                Require(card, "DEEP_021", CardType.SPELL, 5, 0, 0, CardClass.PRIEST, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 6, "DEEP_021", "Shadow spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(ShadowWordSteal) };
            });

            // [WW_427] Sunset Volley — 9-mana Mage Common Fire spell:
            // Deal $10 damage randomly split among all enemies. Summon a random 10-Cost minion.
            // Ten one-damage missiles (shared SplitHits/Arcane Missiles recipe, Spell Damage scales the count) followed
            // by the shared random-minion summon. ImmuneToSpellpower is the client hint tag, not a Spell Damage block.
            Add(101876, "WW_427", card =>
            {
                Require(card, "WW_427", CardType.SPELL, 9, 0, 0, CardClass.MAGE, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 2, "WW_427", "Fire spell");
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        SplitHits.Inline(10, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1), deathProcessing: false, spellDmg: true),
                        ComplexTask.SummonRandomMinion(GameTag.COST, 10))
                };
            });

            // ================================================================ Battlecry / Deathrattle bodies

            // [WW_434] Sunspot Dragon — 6-mana 6/6 Neutral Common Dragon, Tradeable, Lifesteal, Quickdraw:
            // Quickdraw: Deal 6 damage. The damage target (any character) is offered only while Quickdraw is active;
            // without Quickdraw the card lands untargeted and the Battlecry does nothing.
            Add(101969, "WW_434", card =>
            {
                Require(card, "WW_434", CardType.MINION, 6, 6, 6, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.DRAGON) && card[GameTag.TRADEABLE] == 1 && card[GameTag.LIFESTEAL] == 1 &&
                    card[(GameTag)QuickdrawRules.QuickdrawTagId] == 1, "WW_434", "Dragon Tradeable Lifesteal Quickdraw");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
                card.SourceTargetingPredicate = (source, target) => QuickdrawRules.IsActive(source);
                card.Power = new Power { PowerTask = new CustomTask(SunspotDragon) };
            });

            // [WW_360] Azerite Chain Gang — 4-mana 2/3 Neutral Rare with Taunt:
            // Battlecry and Quickdraw: Summon a copy of this. Battlecry always summons one copy (the Saronite Chain Gang
            // body); a Quickdraw play triggers the same effect a second time, so the board gets three bodies in total.
            Add(101093, "WW_360", card =>
            {
                Require(card, "WW_360", CardType.MINION, 4, 2, 3, CardClass.NEUTRAL, Rarity.RARE);
                Require(card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1 &&
                    card[(GameTag)QuickdrawRules.QuickdrawTagId] == 1, "WW_360", "Taunt Battlecry Quickdraw");
                card.Power = new Power { PowerTask = new CustomTask(AzeriteChainGang) };
            });

            // [WW_433] Linedance Partner — 3-mana 3/2 Neutral Common: Battlecry: If you're holding another 3-Cost card,
            // summon a random 3-Cost minion. Uses the shared random-minion pool (current Cost bucket, source excluded).
            Add(101968, "WW_433", card =>
            {
                Require(card, "WW_433", CardType.MINION, 3, 3, 2, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1, "WW_433", "Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(LinedancePartner) };
            });

            // [WW_820] Spinetail Drake — 4-mana 5/4 Druid Common Dragon:
            // Battlecry: If you're holding a Dragon, deal 5 damage to an enemy minion. Target is offered only while
            // another Dragon is held; otherwise the minion can be played untargeted with no effect.
            Add(101052, "WW_820", card =>
            {
                Require(card, "WW_820", CardType.MINION, 4, 5, 4, CardClass.DRUID, Rarity.COMMON);
                Require(card.IsRace(Race.DRAGON) && card[GameTag.BATTLECRY] == 1, "WW_820", "Dragon Battlecry");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.SourceTargetingPredicate = (source, target) => HoldsDragon(source);
                card.Power = new Power { PowerTask = new CustomTask(SpinetailDrake) };
            });

            // [WW_822] Dragon Golem — 7-mana 3/4 Druid Epic Dragon with Taunt:
            // Battlecry: Summon a copy of this for each Dragon in your hand (the played Golem is already on the board,
            // so only the other hand cards count).
            Add(101053, "WW_822", card =>
            {
                Require(card, "WW_822", CardType.MINION, 7, 3, 4, CardClass.DRUID, Rarity.EPIC);
                Require(card.IsRace(Race.DRAGON) && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1,
                    "WW_822", "Dragon Taunt Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(DragonGolem) };
            });

            // [WW_814] Spurfang — 5-mana 2/5 Hunter Legendary Beast:
            // Battlecry and Deathrattle: Summon a random Beast with Cost equal to this minion's Attack. The shared
            // match random pool is filtered by race BEAST and the current-cost bucket equal to AttackDamage at
            // resolution (so the Battlecry uses the printed 2 and a buffed Attack changes the Deathrattle's cost).
            Add(100179, "WW_814", card =>
            {
                Require(card, "WW_814", CardType.MINION, 5, 2, 5, CardClass.HUNTER, Rarity.LEGENDARY);
                Require(card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1 && card.Deathrattle,
                    "WW_814", "Beast Battlecry Deathrattle");
                ISimpleTask spurfang = new CustomTask(Spurfang);
                card.Power = new Power { PowerTask = spurfang, DeathrattleTask = spurfang };
            });

            // [WW_332] Snake Oil Seller — 4-mana 4/5 Neutral Rare Naga:
            // Deathrattle: Shuffle 2 Tradeable Snake Oils (WW_331t, registered by WildShadowCards) into the opponent's
            // deck. The shared ShuffleIntoDeck pipeline places each fresh token in the opponent's deck.
            Add(100103, "WW_332", card =>
            {
                Require(card, "WW_332", CardType.MINION, 4, 4, 5, CardClass.NEUTRAL, Rarity.RARE);
                Require(card.IsRace(Race.NAGA) && card.Deathrattle, "WW_332", "Naga Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(SnakeOilSeller) };
            });

            // [WW_440] Thunderbringer — 8-mana 6/6 Neutral Legendary Elemental with Taunt:
            // Deathrattle: Summon an Elemental and Beast from your deck. Two shared RecruitTask pulls, Elemental first.
            Add(102902, "WW_440", card =>
            {
                Require(card, "WW_440", CardType.MINION, 8, 6, 6, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.TAUNT] == 1 && card.Deathrattle,
                    "WW_440", "Elemental Taunt Deathrattle");
                card.Power = new Power
                {
                    DeathrattleTask = ComplexTask.Create(
                        new RecruitTask(1, SelfCondition.IsRace(Race.ELEMENTAL)),
                        new RecruitTask(1, SelfCondition.IsRace(Race.BEAST)))
                };
            });

            // [DEEP_036] Therazane — 7-mana 7/5 Neutral Legendary Elemental with Taunt:
            // Deathrattle: Double the stats of all Elementals in your hand and deck. DEEP_036e is the printed
            // "Doubled Attack and Health." enchantment (script-tag values, same pattern as RLK_601e Last Stand).
            Add(104573, "DEEP_036", card =>
            {
                Require(card, "DEEP_036", CardType.MINION, 7, 7, 5, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.TAUNT] == 1 && card.Deathrattle,
                    "DEEP_036", "Elemental Taunt Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(Therazane) };
            });
            // [DEEP_036e] Earthmother's Boon — Doubled Attack and Health (script-tag values equal to the current stats).
            Add(104574, "DEEP_036e", card =>
            {
                RequireEnchant(card, "DEEP_036e", CardClass.NEUTRAL, "Earthmother's Boon");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true } };
            });

            // ================================================================ Cost / aura

            // [WW_366] Living Horizon — 10-mana 4/6 Paladin Epic Elemental with Taunt and Divine Shield:
            // Costs (1) less for each other card in your hand (same hand-count AdaptiveCostEffect as SW_062
            // Goldshire Gnoll).
            Add(101162, "WW_366", card =>
            {
                Require(card, "WW_366", CardType.MINION, 10, 4, 6, CardClass.PALADIN, Rarity.EPIC);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.TAUNT] == 1 && card[GameTag.DIVINE_SHIELD] == 1,
                    "WW_366", "Elemental Taunt Divine Shield");
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => p.Controller.HandZone.Count - 1) };
            });

            // [WW_435] Bunny Stomper — 2-mana 1/3 Neutral Common Beast: Your Beasts have Rush.
            // BOARD aura with the printed WW_435e "Stomping" enchantment, conditioned on Race.BEAST (the Tundra Rhino
            // aura shape), so it covers itself, later Beasts and drops when the Stomper leaves play.
            Add(101971, "WW_435", card =>
            {
                Require(card, "WW_435", CardType.MINION, 2, 1, 3, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.BEAST) && card[GameTag.AURA] == 1, "WW_435", "Beast aura");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.BOARD, "WW_435e") { Condition = SelfCondition.IsRace(Race.BEAST) }
                };
            });
            // [WW_435e] Stomping — Bunny Stomper grants Rush.
            Add(109376, "WW_435e", card =>
            {
                RequireEnchant(card, "WW_435e", CardClass.HUNTER, "Stomping");
                card.Power = new Power { Enchant = new Enchant(Effects.Rush) };
            });

            // ================================================================ Final wave: attack, draws, tokens

            // [WW_346] Blast Tortoise — 6-mana 2/7 Warrior Rare Beast with Taunt:
            // Battlecry: Deal damage to all enemy minions equal to this minion's Attack (2 at printed stats; read from
            // the Battlecry source at resolution, not spell damage).
            Add(100537, "WW_346", card =>
            {
                Require(card, "WW_346", CardType.MINION, 6, 2, 7, CardClass.WARRIOR, Rarity.RARE);
                Require(card.IsRace(Race.BEAST) && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1,
                    "WW_346", "Beast Taunt Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(BlastTortoise) };
            });

            // [WW_024] Living Prairie — 5-mana 5/4 Shaman Common Elemental:
            // Battlecry: If you played an Elemental last turn, summon two 3/3 Cows with Rush (WW_024t).
            Add(100286, "WW_024", card =>
            {
                Require(card, "WW_024", CardType.MINION, 5, 5, 4, CardClass.SHAMAN, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "WW_024", "Elemental Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(LivingPrairie) };
            });
            // [WW_024t] Startled Cow — 3-mana 3/3 Shaman Beast token with Rush.
            Add(100287, "WW_024t", card =>
            {
                Require(card, "WW_024t", CardType.MINION, 3, 3, 3, CardClass.SHAMAN, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.BEAST) && card[GameTag.RUSH] == 1, "WW_024t", "non-collectible Rush Beast");
                card.Power = new Power();
            });

            // [WW_827] Whelp Wrangler — 2-mana 2/3 Neutral Common: At the end of your turn, get a 1/2 Whelp with Taunt
            // (the official WW_816t Happy Whelp token).
            Add(102001, "WW_827", card =>
            {
                Require(card, "WW_827", CardType.MINION, 2, 2, 3, CardClass.NEUTRAL, Rarity.COMMON);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new AddCardTo("WW_816t", EntityType.HAND) }
                };
            });
            // [WW_816t] Happy Whelp — 1-mana 1/2 Neutral Dragon token with Taunt.
            Add(101977, "WW_816t", card =>
            {
                Require(card, "WW_816t", CardType.MINION, 1, 1, 2, CardClass.NEUTRAL, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.DRAGON) && card[GameTag.TAUNT] == 1, "WW_816t", "non-collectible Taunt Dragon");
                card.Power = new Power();
            });

            // [WW_351] Cattle Rustler — 5-mana 3/4 Neutral Epic: Battlecry: Draw a Beast. It costs (3) less (WW_351e).
            Add(100553, "WW_351", card =>
            {
                Require(card, "WW_351", CardType.MINION, 5, 3, 4, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card[GameTag.BATTLECRY] == 1, "WW_351", "Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(CattleRustler) };
            });
            // [WW_351e] Rustled — Costs (3) less.
            Add(100554, "WW_351e", card =>
            {
                RequireEnchant(card, "WW_351e", CardClass.WARRIOR, "Rustled");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(3)) };
            });

            // [WW_816] Take to the Skies — 3-mana Druid Common spell: Draw two Dragons. Give them +1/+1 (WW_816e).
            Add(101975, "WW_816", card =>
            {
                Require(card, "WW_816", CardType.SPELL, 3, 0, 0, CardClass.DRUID, Rarity.COMMON);
                card.Power = new Power { PowerTask = new CustomTask(TakeToTheSkies) };
            });
            // [WW_816e] Soaaaring, Flyyyying — +1/+1.
            Add(102127, "WW_816e", card =>
            {
                RequireEnchant(card, "WW_816e", CardClass.DRUID, "Soaaaring, Flyyyying");
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
            });

            // [WW_368] Crop Rotation — 3-mana Death Knight Rare spell:
            // Summon four 1/1 Undead with Rush that die at the end of the turn (WW_368t).
            Add(101265, "WW_368", card =>
            {
                Require(card, "WW_368", CardType.SPELL, 3, 0, 0, CardClass.DEATHKNIGHT, Rarity.RARE);
                card.Power = new Power { PowerTask = new SummonTask("WW_368t", 4) };
            });
            // [WW_368t] Gnome on the Range — 1-mana 1/1 Death Knight Undead token with Rush:
            // At the end of your turn, this minion dies.
            Add(102105, "WW_368t", card =>
            {
                Require(card, "WW_368t", CardType.MINION, 1, 1, 1, CardClass.DEATHKNIGHT, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.UNDEAD) && card[GameTag.RUSH] == 1, "WW_368t", "non-collectible Rush Undead");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new DestroyTask(EntityType.SOURCE, true) }
                };
            });

            // [WW_027] Trusty Companion — 2-mana Shaman Epic spell:
            // Give a minion +2/+3 (WW_027e). If it has a minion type, draw one of that type.
            Add(100291, "WW_027", card =>
            {
                Require(card, "WW_027", CardType.SPELL, 2, 0, 0, CardClass.SHAMAN, Rarity.EPIC);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(TrustyCompanion) };
            });
            // [WW_027e] Sidekick's Sidearm — +2/+3.
            Add(100295, "WW_027e", card =>
            {
                RequireEnchant(card, "WW_027e", CardClass.NEUTRAL, "Sidekick's Sidearm");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(3)) };
            });

            // ================================================================ Round 5: weapons, Outcast, bullets, Highlander

            // [WW_431] Gattlesnake — 3-mana 1/5 Neutral Epic Beast:
            // At the end of your turn, load two bullets that deal 1 damage each; Deathrattle: fire at random enemies.
            // The load count lives in TAG_SCRIPT_DATA_NUM_1 (survives into the graveyard where the Deathrattle resolves)
            // and each loaded bullet also attaches the official WW_431e "Loaded Bullet" enchantment for the client.
            Add(101881, "WW_431", card =>
            {
                Require(card, "WW_431", CardType.MINION, 3, 1, 5, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card.IsRace(Race.BEAST) && card.Deathrattle, "WW_431", "Beast Deathrattle");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(GattlesnakeReload) },
                    DeathrattleTask = new CustomTask(GattlesnakeFire)
                };
            });
            // [WW_431e] Loaded Bullet — A bullet has been loaded.
            Add(101882, "WW_431e", card =>
            {
                RequireEnchant(card, "WW_431e", CardClass.NEUTRAL, "Loaded Bullet");
                card.Power = new Power();
            });

            // [WW_397] Dang-Blasted Elemental — 4-mana 3/3 Neutral Common Elemental with Taunt:
            // Deathrattle: Deal 2 damage to all minions except friendly Elementals.
            Add(102129, "WW_397", card =>
            {
                Require(card, "WW_397", CardType.MINION, 4, 3, 3, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.TAUNT] == 1 && card.Deathrattle,
                    "WW_397", "Elemental Taunt Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(DangBlastedElemental) };
            });

            // [WW_354] Fistful of Corpses — 1-mana Death Knight Common spell:
            // Deal damage to a minion equal to your Corpses. Reads CorpseRules.Available at resolution; does not spend.
            Add(100611, "WW_354", card =>
            {
                Require(card, "WW_354", CardType.SPELL, 1, 0, 0, CardClass.DEATHKNIGHT, Rarity.COMMON);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(FistfulOfCorpses) };
            });

            // [WW_813] Starshooter — 4-mana 2/3 Hunter Epic weapon: After your hero attacks, get an Arcane Shot
            // (DS1_185, the official Classic Hunter spell). The weapon's AFTER_ATTACK trigger listens on the hero.
            Add(101953, "WW_813", card =>
            {
                Require(card, "WW_813", CardType.WEAPON, 4, 2, 3, CardClass.HUNTER, Rarity.EPIC);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new AddCardTo("DS1_185", EntityType.HAND)
                    }
                };
            });

            // [WW_326] Minecart Cruiser — 3-mana 4/5 Shaman Rare with Rush and Overload: (2):
            // Battlecry: If you played an Elemental last turn, don't Overload. The printed OVERLOAD tag is boolean; the
            // amount is set on Card.Overload and the shared OverloadBlock hook consults OverloadBlocked(source).
            Add(100016, "WW_326", card =>
            {
                Require(card, "WW_326", CardType.MINION, 3, 4, 5, CardClass.SHAMAN, Rarity.RARE);
                Require(card[GameTag.RUSH] == 1 && card[GameTag.OVERLOAD] == 1 && card[GameTag.BATTLECRY] == 1,
                    "WW_326", "Rush Overload Battlecry");
                card.Overload = 2;
                card.Power = new Power();
            });

            // [WW_410] Triple Sevens — 7-mana Rogue Common spell: Deal $7 damage to a minion. Draw 7 cards.
            Add(100935, "WW_410", card =>
            {
                Require(card, "WW_410", CardType.SPELL, 7, 0, 0, CardClass.ROGUE, Rarity.COMMON);
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(new DamageTask(7, EntityType.TARGET, spellDmg: true), new DrawTask(7))
                };
            });

            // [WW_406] Midnight Wolf — 6-mana 6/6 Demon Hunter Common with Rush:
            // Outcast: Summon a copy of this. Outcast eligibility is the shared OutcastRules.PlayedFromEdge marker.
            Add(100363, "WW_406", card =>
            {
                Require(card, "WW_406", CardType.MINION, 6, 6, 6, CardClass.DEMONHUNTER, Rarity.COMMON);
                Require(card[GameTag.RUSH] == 1 && card[GameTag.OUTCAST] == 1, "WW_406", "Rush Outcast");
                card.Power = new Power { PowerTask = new CustomTask(MidnightWolf) };
            });

            // [WW_347] Battlepickaxe — 3-mana 4/1 Warrior Common weapon:
            // After you play a Taunt minion, gain +1 Durability (WW_347e adds +1 DURABILITY).
            Add(100539, "WW_347", card =>
            {
                Require(card, "WW_347", CardType.WEAPON, 3, 4, 1, CardClass.WARRIOR, Rarity.COMMON);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card.Type == CardType.MINION && p[GameTag.TAUNT] == 1),
                        SingleTask = new AddEnchantmentTask("WW_347e", EntityType.SOURCE)
                    }
                };
            });
            // [WW_347e] Back in the Mine — +1 Durability.
            Add(104460, "WW_347e", card =>
            {
                RequireEnchant(card, "WW_347e", CardClass.NEUTRAL, "Back in the Mine");
                card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1)) };
            });

            // [WW_900] Horseshoe Slinger — 2-mana 1/1 Neutral Common:
            // Battlecry: Deal 2 damage to a random enemy minion. Quickdraw: And one of its neighbors.
            Add(98701, "WW_900", card =>
            {
                Require(card, "WW_900", CardType.MINION, 2, 1, 1, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1 && card[(GameTag)QuickdrawRules.QuickdrawTagId] == 1,
                    "WW_900", "Battlecry Quickdraw");
                card.Power = new Power { PowerTask = new CustomTask(HorseshoeSlinger) };
            });

            // [WW_006] Dart Throw — 2-mana Rogue Epic spell:
            // Throw two $2 damage darts at random enemy minions. (If both hit the same minion, get a Coin!)
            // Darts resolve sequentially against living enemy minions; a Coin is added only when both darts hit the
            // same entity (so a minion that dies to the first dart cannot be hit by both).
            Add(99129, "WW_006", card =>
            {
                Require(card, "WW_006", CardType.SPELL, 2, 0, 0, CardClass.ROGUE, Rarity.EPIC);
                card.Power = new Power { PowerTask = new CustomTask(DartThrow) };
            });

            // [WW_394] Pip the Potent — 3-mana 3/3 Priest Legendary: Battlecry: Copy each 1-Cost card in your hand.
            Add(102052, "WW_394", card =>
            {
                Require(card, "WW_394", CardType.MINION, 3, 3, 3, CardClass.PRIEST, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "WW_394", "Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(PipThePotent) };
            });

            // [WW_398] Gaslight Gatekeeper — 4-mana 3/4 Neutral Common:
            // Battlecry: Shuffle your hand into your deck, then draw that many cards.
            Add(102170, "WW_398", card =>
            {
                Require(card, "WW_398", CardType.MINION, 4, 3, 4, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1, "WW_398", "Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(GaslightGatekeeper) };
            });

            // [DEEP_005] Obsidian Revenant — 6-mana 4/6 Hunter Common Elemental with Taunt:
            // Deathrattle: Summon two random Deathrattle minions that cost (3) or less. Drawn from the shared match
            // random pool filtered to Deathrattle minions of Cost <= 3.
            Add(102161, "DEEP_005", card =>
            {
                Require(card, "DEEP_005", CardType.MINION, 6, 4, 6, CardClass.HUNTER, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.TAUNT] == 1 && card.Deathrattle,
                    "DEEP_005", "Elemental Taunt Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(ObsidianRevenant) };
            });

            // [WW_416] Shell Game — 2-mana Rogue Rare spell:
            // Get a random Epic, Rare, and Common card from other classes (class cards that are not Rogue; no neutrals).
            Add(100943, "WW_416", card =>
            {
                Require(card, "WW_416", CardType.SPELL, 2, 0, 0, CardClass.ROGUE, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(ShellGame) };
            });

            // [WW_392] Elise, Badlands Savior — 8-mana 5/5 Priest Legendary:
            // Battlecry: If your deck started with no duplicates, summon 5/5 copies of 4 random minions in your deck.
            // "Started with no duplicates" is the shared Controller.StartedWithoutDuplicates flag (the Highlander rule
            // already wired to this card's PoweredUpWhen glow by LegacyPoweredUpCards); copies get WW_392e "5/5.".
            Add(101989, "WW_392", card =>
            {
                Require(card, "WW_392", CardType.MINION, 8, 5, 5, CardClass.PRIEST, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "WW_392", "Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(EliseBadlandsSavior) };
            });
            // [WW_392e] Honorary Outlaw — 5/5.
            Add(101990, "WW_392e", card =>
            {
                RequireEnchant(card, "WW_392e", CardClass.PRIEST, "Honorary Outlaw");
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(5), Effects.SetMaxHealth(5)) };
            });

            // ================================================================ Round 5 second wave: Ogre-Gang, Discover, tokens

            // [WW_418] Ogre-Gang Outlaw — 3-mana 4/4 Neutral Common with Rush: 50% chance to attack the wrong enemy.
            // The shared ForgetfulRules attack trigger redirects to another random enemy character when the coin flip
            // fails (the printed FORGETFUL tag is the client hint; the trigger owns the behaviour).
            Add(101549, "WW_418", card =>
            {
                Require(card, "WW_418", CardType.MINION, 3, 4, 4, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card[GameTag.RUSH] == 1, "WW_418", "Rush");
                card.Power = new Power { Trigger = ForgetfulRules.Trigger() };
            });

            // [WW_420] Ogre-Gang Ace — 5-mana 5/4 Neutral Epic with Rush:
            // Whenever this attacks, gain Divine Shield. (50% chance to gain Lifesteal instead.) The ATTACK trigger
            // resolves before combat damage, so the Lifesteal branch heals for the damage of that same attack.
            Add(101551, "WW_420", card =>
            {
                Require(card, "WW_420", CardType.MINION, 5, 5, 4, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card[GameTag.RUSH] == 1, "WW_420", "Rush");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(OgreGangAceAttack)
                    }
                };
            });

            // [WW_812] Saddle Up! — 3-mana Hunter Epic spell:
            // Give your minions "Deathrattle: Summon a random Beast that costs (3) or less." (WW_812e on each).
            Add(100178, "WW_812", card =>
            {
                Require(card, "WW_812", CardType.SPELL, 3, 0, 0, CardClass.HUNTER, Rarity.EPIC);
                card.Power = new Power { PowerTask = new CustomTask(SaddleUp) };
            });
            // [WW_812e] Saddled Up — Deathrattle: Summon a random Beast that costs (3) or less.
            Add(100190, "WW_812e", card =>
            {
                RequireEnchant(card, "WW_812e", CardClass.HUNTER, "Saddled Up");
                card.Power = new Power { DeathrattleTask = new CustomTask(SummonSaddledBeast) };
            });

            // [DEEP_035] Iridescent Gyreworm — 3-mana 4/3 Neutral Epic Elemental:
            // Deathrattle: Give each of your minions a random Bonus Effect (the shared BonusEffects.GiveRandom helper).
            Add(102733, "DEEP_035", card =>
            {
                Require(card, "DEEP_035", CardType.MINION, 3, 4, 3, CardClass.NEUTRAL, Rarity.EPIC);
                Require(card.IsRace(Race.ELEMENTAL) && card.Deathrattle, "DEEP_035", "Elemental Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(IridescentGyreworm) };
            });

            // [WW_387] Thirsty Drifter — 6-mana 4/6 Priest Rare with Taunt:
            // Costs (1) less for each 1-Cost card you've played this game. Counts committed plays with PaidCost 1 from
            // HistoryFacts (the same record SelfCondition.IsPaidCost reads).
            Add(101958, "WW_387", card =>
            {
                Require(card, "WW_387", CardType.MINION, 6, 4, 6, CardClass.PRIEST, Rarity.RARE);
                Require(card[GameTag.TAUNT] == 1, "WW_387", "Taunt");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Plays()
                        .Count(f => f.ControllerId == p.Controller.Id && f.PaidCost == 1))
                };
            });

            // [WW_053] Tram Heist — 4-mana Priest Common spell:
            // Get a copy of each card your opponent played last turn. Reads the opponent's previous-turn plays from
            // HistoryFacts (the Murozond replay history) and adds a fresh copy of each definition to the caster's hand.
            Add(101382, "WW_053", card =>
            {
                Require(card, "WW_053", CardType.SPELL, 4, 0, 0, CardClass.PRIEST, Rarity.COMMON);
                card.ConsumesHistory = true;
                card.Power = new Power { PowerTask = new CustomTask(TramHeist) };
            });

            // [WW_080] Amphibious Elixir — 2-mana Shaman Rare Nature spell:
            // Restore #5 Health. Discover a spell. Heal first, then open a semantic three-offer Discover over the
            // shared spell generation pool (the WW_411 Discover recipe).
            Add(102061, "WW_080", card =>
            {
                Require(card, "WW_080", CardType.SPELL, 2, 0, 0, CardClass.SHAMAN, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 4, "WW_080", "Nature spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(AmphibiousElixir) };
            });

            // [WW_345] The Badlands Bandits — 6-mana Paladin Legendary spell:
            // Get eight 3/2 Bandits with Bonus Effects. Any that can't fit in your hand are summoned instead.
            // The eight official tokens WW_345t1..WW_345t8 each carry one printed Bonus Effect keyword.
            Add(100285, "WW_345", card =>
            {
                Require(card, "WW_345", CardType.SPELL, 6, 0, 0, CardClass.PALADIN, Rarity.LEGENDARY);
                card.Power = new Power { PowerTask = new CustomTask(BadlandsBandits) };
            });
            (int Dbf, string Id, int KeywordTag)[] bandits =
            {
                (102920, "WW_345t1", 194), (102921, "WW_345t2", 190), (102922, "WW_345t3", 791), (102924, "WW_345t4", 189),
                (102926, "WW_345t5", 1211), (102927, "WW_345t6", 363), (102928, "WW_345t7", 685), (102929, "WW_345t8", 1085)
            };
            foreach (var bandit in bandits)
            {
                var entry = bandit;
                Add(entry.Dbf, entry.Id, card =>
                {
                    Require(card, entry.Id, CardType.MINION, 2, 3, 2, CardClass.PALADIN, Rarity.INVALID);
                    Require(!card.Collectible && card[(GameTag)entry.KeywordTag] == 1, entry.Id,
                        "non-collectible 3/2 Bandit with its printed Bonus Effect");
                    card.Power = new Power();
                });
            }

            // [WW_821] Dragon Tales — 2-mana Druid Epic Choose One spell:
            // Get two random Dragons that cost (5) or less; or two that cost more than (5). The parent opens the two
            // official option cards (WW_821t1 Short Stories / WW_821t2 Tall Tales) through ChooseOneOptions.
            Add(101369, "WW_821", card =>
            {
                Require(card, "WW_821", CardType.SPELL, 2, 0, 0, CardClass.DRUID, Rarity.EPIC);
                Require(card.ChooseOne && card[GameTag.CHOOSE_ONE] == 1, "WW_821", "Choose One");
            });
            Add(102003, "WW_821t1", card =>
            {
                Require(card, "WW_821t1", CardType.SPELL, 2, 0, 0, CardClass.DRUID, Rarity.INVALID);
                Require(!card.Collectible, "WW_821t1", "non-collectible Choose One option");
                card.Power = new Power { PowerTask = new CustomTask(ShortStories) };
            });
            Add(102004, "WW_821t2", card =>
            {
                Require(card, "WW_821t2", CardType.SPELL, 2, 0, 0, CardClass.DRUID, Rarity.INVALID);
                Require(!card.Collectible, "WW_821t2", "non-collectible Choose One option");
                card.Power = new Power { PowerTask = new CustomTask(TallTales) };
            });

            // [WW_052] Swarm of Lightbugs — 5-mana Priest Rare spell:
            // Summon 10 1/1 Lightbugs with Lifesteal. Save any excess in a 1-Cost Bottle (WW_052t2) whose play summons
            // the stored excess; the excess count lives in TAG_SCRIPT_DATA_NUM_1 on the bottle entity.
            Add(101110, "WW_052", card =>
            {
                Require(card, "WW_052", CardType.SPELL, 5, 0, 0, CardClass.PRIEST, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(SwarmOfLightbugs) };
            });
            // [WW_052t] Lightbug — 1-mana 1/1 Priest Beast token with Lifesteal.
            Add(102058, "WW_052t", card =>
            {
                Require(card, "WW_052t", CardType.MINION, 1, 1, 1, CardClass.PRIEST, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.BEAST) && card[GameTag.LIFESTEAL] == 1, "WW_052t", "non-collectible Lifesteal Beast");
                card.Power = new Power();
            });
            // [WW_052t2] Bottled Lightbugs — 1-mana Priest spell token: Summon the stored excess 1/1 Lightbugs.
            Add(102057, "WW_052t2", card =>
            {
                Require(card, "WW_052t2", CardType.SPELL, 1, 0, 0, CardClass.PRIEST, Rarity.INVALID);
                Require(!card.Collectible, "WW_052t2", "non-collectible Bottle token");
                card.Power = new Power { PowerTask = new CustomTask(BottledLightbugs) };
            });

            // ================================================================ Round 7: Barrel of Sludge, Bottles, Highlander tails

            // [WW_044t] Barrel of Sludge — 3-mana Neutral spell token: When this is played, discarded, or destroyed,
            // deal $4 damage to the lowest Health enemy. PowerTask covers being played; DeathrattleTask covers being
            // discarded (Generic.DiscardBlock -> OffboardDeathrattle) and destroyed in hand/deck (MoveToGraveYard ->
            // DrawReplacementRules.DestroyOffboard), whose id list now includes WW_044t.
            Add(100963, "WW_044t", card =>
            {
                Require(card, "WW_044t", CardType.SPELL, 3, 0, 0, CardClass.NEUTRAL, Rarity.INVALID);
                Require(!card.Collectible, "WW_044t", "non-collectible Barrel token");
                ISimpleTask barrel = new CustomTask(BarrelOfSludge);
                card.Power = new Power { PowerTask = barrel, DeathrattleTask = barrel };
            });
            // [WW_044] Tram Mechanic — 1-mana 2/1 Neutral Common: Deathrattle: Get a Barrel of Sludge.
            Add(101272, "WW_044", card =>
            {
                Require(card, "WW_044", CardType.MINION, 1, 2, 1, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.Deathrattle, "WW_044", "Deathrattle");
                card.Power = new Power { DeathrattleTask = new AddCardTo("WW_044t", EntityType.HAND) };
            });
            // [WW_041] Disposal Assistant — 2-mana 3/2 Warlock Common:
            // Battlecry and Deathrattle: Put a Barrel of Sludge on the bottom of your deck.
            Add(101269, "WW_041", card =>
            {
                Require(card, "WW_041", CardType.MINION, 2, 3, 2, CardClass.WARLOCK, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1 && card.Deathrattle, "WW_041", "Battlecry Deathrattle");
                ISimpleTask putBarrel = new CustomTask(PutBarrelOnBottom);
                card.Power = new Power { PowerTask = putBarrel, DeathrattleTask = putBarrel };
            });
            // [WW_042] Waste Remover — 4-mana 7/7 Warlock Common: At the end of your turn, destroy the bottom 3 cards of
            // your deck. Destroyed Barrels fire their off-board Deathrattle through MoveToGraveYard(destroy:true).
            Add(101270, "WW_042", card =>
            {
                Require(card, "WW_042", CardType.MINION, 4, 7, 7, CardClass.WARLOCK, Rarity.COMMON);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(DestroyBottomThree) }
                };
            });
            // [WW_043] Sludge on Wheels — 3-mana 2/5 Warlock Rare with Rush: Whenever this takes damage, get a Barrel of
            // Sludge and add one to the bottom of your deck.
            Add(101271, "WW_043", card =>
            {
                Require(card, "WW_043", CardType.MINION, 3, 2, 5, CardClass.WARLOCK, Rarity.RARE);
                Require(card[GameTag.RUSH] == 1, "WW_043", "Rush");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(SludgeOnWheelsDamaged)
                    }
                };
            });

            // [WW_393] Invasive Shadeleaf — 4-mana Priest Rare Shadow spell:
            // Deal $10 damage to an enemy minion. Save any excess in a 1-Cost Bottle (WW_393t, stored in script data).
            Add(102051, "WW_393", card =>
            {
                Require(card, "WW_393", CardType.SPELL, 4, 0, 0, CardClass.PRIEST, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 6, "WW_393", "Shadow spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(InvasiveShadeleaf) };
            });
            // [WW_393t] Bottled Shadeleaf — 1-mana Priest spell token: Deal the stored excess damage to an enemy minion.
            Add(102056, "WW_393t", card =>
            {
                Require(card, "WW_393t", CardType.SPELL, 1, 0, 0, CardClass.PRIEST, Rarity.INVALID);
                Require(!card.Collectible && card[GameTag.SPELL_SCHOOL] == 6, "WW_393t", "non-collectible Shadow Bottle");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(BottledShadeleaf) };
            });

            // [WW_395] Holy Springwater — 2-mana Priest Common Holy spell:
            // Restore #8 Health to a damaged character. Save any excess in a 1-Cost Bottle (WW_395t).
            Add(102054, "WW_395", card =>
            {
                Require(card, "WW_395", CardType.SPELL, 2, 0, 0, CardClass.PRIEST, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 5, "WW_395", "Holy spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_DAMAGED_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(HolySpringwater) };
            });
            // [WW_395t] Bottled Springwater — 1-mana Priest spell token: Restore the stored excess Health.
            Add(102055, "WW_395t", card =>
            {
                Require(card, "WW_395t", CardType.SPELL, 1, 0, 0, CardClass.PRIEST, Rarity.INVALID);
                Require(!card.Collectible && card[GameTag.SPELL_SCHOOL] == 5, "WW_395t", "non-collectible Holy Bottle");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(BottledSpringwater) };
            });

            // [WW_811] Ten Gallon Hat — 2-mana Hunter Rare spell:
            // Draw a minion. Give it +1/+1 and "Deathrattle: Get a Ten Gallon Hat." (WW_811e on the drawn hand card).
            Add(101950, "WW_811", card =>
            {
                Require(card, "WW_811", CardType.SPELL, 2, 0, 0, CardClass.HUNTER, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(TenGallonHat) };
            });
            // [WW_811e] Ten Gallon Hat — +1/+1. Deathrattle: Get a Ten Gallon Hat.
            Add(101951, "WW_811e", card =>
            {
                RequireEnchant(card, "WW_811e", CardClass.HUNTER, "Ten Gallon Hat");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)),
                    DeathrattleTask = new AddCardTo("WW_811", EntityType.HAND)
                };
            });

            // [WW_600] Posse Possession — 4-mana Priest Epic Shadow spell:
            // Summon a 4/4 copy of a random minion in your opponent's hand. The copy gets the printed WW_600e 4/4 buff.
            Add(104999, "WW_600", card =>
            {
                Require(card, "WW_600", CardType.SPELL, 4, 0, 0, CardClass.PRIEST, Rarity.EPIC);
                Require(card[GameTag.SPELL_SCHOOL] == 6, "WW_600", "Shadow spell");
                card.Power = new Power { PowerTask = new CustomTask(PossePossession) };
            });
            // [WW_600e] Possessed, Y'all — 4/4.
            Add(105000, "WW_600e", card =>
            {
                RequireEnchant(card, "WW_600e", CardClass.PRIEST, "Possessed, Y'all");
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(4), Effects.SetMaxHealth(4)) };
            });

            // [WW_825] Fye, the Setting Sun — 9-mana 4/12 Druid Legendary Dragon with Rush, Lifesteal and Taunt:
            // Costs (1) less for each Dragon you've summoned this game. Counts Summons() history facts whose definition
            // has the Dragon race (played, summoned or token).
            Add(101057, "WW_825", card =>
            {
                Require(card, "WW_825", CardType.MINION, 9, 4, 12, CardClass.DRUID, Rarity.LEGENDARY);
                Require(card.IsRace(Race.DRAGON) && card[GameTag.RUSH] == 1 && card[GameTag.LIFESTEAL] == 1 && card[GameTag.TAUNT] == 1,
                    "WW_825", "Dragon Rush Lifesteal Taunt");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Summons()
                        .Count(f => f.ControllerId == p.Controller.Id && f.Definition.ReadDefinition()?.IsRace(Race.DRAGON) == true))
                };
            });

            // [WW_373] Reska, the Pit Boss — 20-mana 6/3 Death Knight Legendary Undead with Rush:
            // Costs (1) less for each minion that died this game. Deathrattle: Take control of a random enemy minion.
            Add(101375, "WW_373", card =>
            {
                Require(card, "WW_373", CardType.MINION, 20, 6, 3, CardClass.DEATHKNIGHT, Rarity.LEGENDARY);
                Require(card.IsRace(Race.UNDEAD) && card[GameTag.RUSH] == 1 && card.Deathrattle, "WW_373", "Undead Rush Deathrattle");
                card.Power = new Power
                {
                    Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Deaths().Count()),
                    DeathrattleTask = new CustomTask(ReskaDeathrattle)
                };
            });

            // [WW_421] Kingpin Pud — 6-mana 6/7 Neutral Legendary:
            // Battlecry: Resurrect your Ogre-Gang. Give them Windfury. Friendly Ogre-Gang deaths (WW_418/419/420) are read
            // from the shared death history; each is resummoned and receives Windfury through ComplexTask.WindFury.
            Add(101555, "WW_421", card =>
            {
                Require(card, "WW_421", CardType.MINION, 6, 6, 7, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "WW_421", "Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(KingpinPud) };
            });

            // [WW_408] Bartend-O-Bot — 2-mana 3/1 Demon Hunter Epic Mech: Battlecry: Draw an Outcast card and slide it to
            // the left side of your hand. The freshly drawn entity is re-inserted at hand position 0 (same hand).
            Add(100367, "WW_408", card =>
            {
                Require(card, "WW_408", CardType.MINION, 2, 3, 1, CardClass.DEMONHUNTER, Rarity.EPIC);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1, "WW_408", "Mech Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(BartendOBot) };
            });

            // [WW_384] Benevolent Banker — 3-mana 2/4 Priest Epic with Quickdraw:
            // Battlecry: Discover a spell from your deck. Quickdraw: Enemy deck instead. Offers are the distinct spell
            // definitions in the chosen deck (three random ones when more than three); the chosen offer is copied to hand
            // while the original stays in the deck.
            Add(101955, "WW_384", card =>
            {
                Require(card, "WW_384", CardType.MINION, 3, 2, 4, CardClass.PRIEST, Rarity.EPIC);
                Require(card[GameTag.BATTLECRY] == 1 && card[(GameTag)QuickdrawRules.QuickdrawTagId] == 1, "WW_384", "Battlecry Quickdraw");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/101955/v1",
                        new DiscoverThenContinueTask(BankerOffers), new CustomTask(BankerPick))
                };
            });

            // [WW_818] Cactus Construct — 1-mana Druid Rare Nature spell:
            // Discover a 2-Cost minion. Summon a 1/2 copy of it (WW_818e sets the summoned copy's stats to 1/2).
            Add(101976, "WW_818", card =>
            {
                Require(card, "WW_818", CardType.SPELL, 1, 0, 0, CardClass.DRUID, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 4 && card[GameTag.DISCOVER] == 1, "WW_818", "Nature Discover spell");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/101976/v1",
                        new DiscoverThenContinueTask(CactusOffers), new CustomTask(CactusPick))
                };
            });
            // [WW_818e] Wittle — Stats set to 1/2.
            Add(101983, "WW_818e", card =>
            {
                RequireEnchant(card, "WW_818e", CardClass.NEUTRAL, "Wittle");
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(1), Effects.SetMaxHealth(2)) };
            });

            // [DEEP_031] Chaos Creation — 6-mana Mage/Warlock Common Fel spell:
            // Deal $6 damage. Summon a random 6-Cost minion. Destroy the bottom 6 cards of your deck.
            Add(102443, "DEEP_031", card =>
            {
                Require(card, "DEEP_031", CardType.SPELL, 6, 0, 0, CardClass.WARLOCK, Rarity.COMMON);
                Require(card[GameTag.SPELL_SCHOOL] == 7, "DEEP_031", "Fel spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(6, EntityType.TARGET, spellDmg: true),
                        ComplexTask.SummonRandomMinion(GameTag.COST, 6),
                        new CustomTask(DestroyBottomSix))
                };
            });

            // [WW_357] Maw and Paw — 4-mana 2/8 Death Knight Legendary Undead:
            // At the end of your turn, gain 5 Corpses. At the start of your turn, spend 5 Corpses to give your hero +5
            // Health (WW_357e +5 Health enchantment on the hero). Both use the shared CorpseRules counters.
            Add(100619, "WW_357", card =>
            {
                Require(card, "WW_357", CardType.MINION, 4, 2, 8, CardClass.DEATHKNIGHT, Rarity.LEGENDARY);
                Require(card.IsRace(Race.UNDEAD), "WW_357", "Undead");
                card.Power = new Power
                {
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(MawAndPawEnd) },
                        new Trigger(TriggerType.TURN_START) { SingleTask = new CustomTask(MawAndPawStart) })
                };
            });
            // [WW_357e] Family Values — Increased Health (+5 Health).
            Add(116984, "WW_357e", card =>
            {
                RequireEnchant(card, "WW_357e", CardClass.DEATHKNIGHT, "Family Values");
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(5)) };
            });

            // ================================================================ Round 8: Highlander tails, Ogre-Gang, Overheal, Discover

            // [DEEP_020] Deepminer Brann — 6-mana 2/4 Warrior Legendary:
            // Battlecry: If your deck started with no duplicates, your Battlecries trigger twice for the rest of the game.
            // DEEP_020e is attached to the hero with a CONTROLLER aura on EXTRA_BATTLECRIES_BASE, so the double
            // Battlecry survives Brann leaving play and reads through Controller.ExtraBattlecry.
            Add(104528, "DEEP_020", card =>
            {
                Require(card, "DEEP_020", CardType.MINION, 6, 2, 4, CardClass.WARRIOR, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "DEEP_020", "Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(DeepminerBrann) };
            });
            // [DEEP_020e] Deepmining — Your Battlecries trigger twice.
            Add(104529, "DEEP_020e", card =>
            {
                RequireEnchant(card, "DEEP_020e", CardClass.WARRIOR, "Deepmining");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.EXTRA_BATTLECRIES_BASE, EffectOperator.SET, 1))
                };
            });

            // [WW_419] Ogre-Gang Rider — 4-mana 3/6 Neutral Rare with Rush:
            // 50% chance to give your hero +3 Attack this turn instead of attacking. The ATTACK trigger rolls the coin;
            // on success it attaches WW_419e to the hero and cancels the attack through DeathContextRules.CancelAttack.
            Add(101550, "WW_419", card =>
            {
                Require(card, "WW_419", CardType.MINION, 4, 3, 6, CardClass.NEUTRAL, Rarity.RARE);
                Require(card[GameTag.RUSH] == 1, "WW_419", "Rush");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(OgreGangRiderAttack)
                    }
                };
            });
            // [WW_419e] It's All Ogre — your hero has +3 Attack this turn.
            Add(101972, "WW_419e", card =>
            {
                RequireEnchant(card, "WW_419e", CardClass.NEUTRAL, "It's All Ogre");
                Require(card[GameTag.TAG_ONE_TURN_EFFECT] == 1, "WW_419e", "one-turn effect");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3)) { IsOneTurnEffect = true } };
            });

            // [WW_010] Doctor Holli'dae — 5-mana 4/5 Shaman Legendary:
            // Battlecry: If your deck started with no duplicates, equip the Staff of the Nine Frogs (WW_010t).
            Add(99961, "WW_010", card =>
            {
                Require(card, "WW_010", CardType.MINION, 5, 4, 5, CardClass.SHAMAN, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "WW_010", "Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(DoctorHollidae) };
            });
            // [WW_010t] Staff of the Nine Frogs — 5-mana 2/9 Shaman weapon token: After your hero attacks, summon a
            // {n}/{n} Frog with Taunt. Each Frog is one bigger than the last (1/1, 2/2, ... up to 9/9).
            Add(103489, "WW_010t", card =>
            {
                Require(card, "WW_010t", CardType.WEAPON, 5, 0, 0, CardClass.SHAMAN, Rarity.INVALID);
                Require(!card.Collectible && card.ATK == 2 && card.Health == 9, "WW_010t", "non-collectible 2/9 weapon");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask(StaffOfNineFrogsAttack)
                    }
                };
            });
            // [WW_010hexfrog] Frog — 1-mana 1/1 Shaman Beast token with Taunt (the summoned size is scaled by the staff).
            Add(109363, "WW_010hexfrog", card =>
            {
                Require(card, "WW_010hexfrog", CardType.MINION, 1, 1, 1, CardClass.SHAMAN, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.BEAST) && card[GameTag.TAUNT] == 1, "WW_010hexfrog", "non-collectible Taunt Beast");
                card.Power = new Power();
            });

            // [WW_300] Trapdoor Spider — 2-mana 1/2 Neutral Common Beast with Stealth and Poisonous:
            // After your opponent plays a minion, attack it. The AFTER_PLAY_MINION enemy trigger runs a forced AttackTask
            // from the Spider (still on the board) against the just-played minion.
            Add(98734, "WW_300", card =>
            {
                Require(card, "WW_300", CardType.MINION, 2, 1, 2, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.BEAST) && card[GameTag.STEALTH] == 1 && card[GameTag.POISONOUS] == 1, "WW_300", "Stealth Poisonous Beast");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        SingleTask = new CustomTask(TrapdoorSpiderAttack)
                    }
                };
            });

            // [WW_381] Injured Hauler — 3-mana 3/7 Priest Common:
            // Battlecry: Deal 4 damage to this minion. Overheal: Deal 2 damage to all enemy minions. The Battlecry uses
            // DamageTask on SOURCE; the shared HealingRules Overheal hook is chained to OnOverheal below.
            Add(101481, "WW_381", card =>
            {
                Require(card, "WW_381", CardType.MINION, 3, 3, 7, CardClass.PRIEST, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1, "WW_381", "Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(InjuredHauler) };
            });

            // [WW_358] Farm Hand — 3-mana 4/3 Death Knight Common Undead with Quickdraw:
            // Battlecry: Discover an Undead. Quickdraw: It costs (2) less (WW_358e). Offers are the implemented Undead
            // minions from the shared generation pool; the chosen offer is added to hand (with the discount on Quickdraw).
            Add(100627, "WW_358", card =>
            {
                Require(card, "WW_358", CardType.MINION, 3, 4, 3, CardClass.DEATHKNIGHT, Rarity.COMMON);
                Require(card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1 && card[(GameTag)QuickdrawRules.QuickdrawTagId] == 1,
                    "WW_358", "Undead Battlecry Quickdraw");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/100627/v1",
                        new DiscoverThenContinueTask(FarmHandOffers), new CustomTask(FarmHandPick))
                };
            });
            // [WW_358e] Handy — Costs (2) less.
            Add(111091, "WW_358e", card =>
            {
                RequireEnchant(card, "WW_358e", CardClass.NEUTRAL, "Handy");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) };
            });

            // [DEEP_002] Elemental Companion — 3-mana Mage Rare spell: Summon a random Elemental Companion.
            // The three official companions are Hiffar (spells cost 1 less), Luekk (Spell Damage +2) and Me'sho (Elusive).
            Add(102152, "DEEP_002", card =>
            {
                Require(card, "DEEP_002", CardType.SPELL, 3, 0, 0, CardClass.MAGE, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(ElementalCompanion) };
            });
            // [DEEP_002t] Hiffar — 3-mana 4/2 Mage Elemental token: Your spells cost (1) less.
            Add(102153, "DEEP_002t", card =>
            {
                Require(card, "DEEP_002t", CardType.MINION, 3, 4, 2, CardClass.MAGE, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.ELEMENTAL), "DEEP_002t", "non-collectible Elemental");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Condition = SelfCondition.IsSpell }
                };
            });
            // [DEEP_002t2] Luekk — 3-mana 2/4 Mage Elemental token: Spell Damage +2. The printed SPELLPOWER tag is the
            // boolean 1; a CONTROLLER aura adds the second point so Controller.CurrentSpellPower sums to +2.
            Add(102154, "DEEP_002t2", card =>
            {
                Require(card, "DEEP_002t2", CardType.MINION, 3, 2, 4, CardClass.MAGE, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.ELEMENTAL) && card[GameTag.SPELLPOWER] == 1, "DEEP_002t2", "non-collectible Spell Damage Elemental");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1))
                };
            });
            // [DEEP_002t3] Me'sho — 3-mana 4/4 Mage Elemental token with Elusive (printed tag 1211).
            Add(102155, "DEEP_002t3", card =>
            {
                Require(card, "DEEP_002t3", CardType.MINION, 3, 4, 4, CardClass.MAGE, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.ELEMENTAL) && card[(GameTag)1211] == 1, "DEEP_002t3", "non-collectible Elusive Elemental");
                card.Power = new Power();
            });

            // [DEEP_022] Fool's Gold — 1-mana Rogue Rare spell:
            // Get a random Golden Pirate and Elemental from other classes (class minions that are not Rogue; PREMIUM=1).
            Add(102421, "DEEP_022", card =>
            {
                Require(card, "DEEP_022", CardType.SPELL, 1, 0, 0, CardClass.ROGUE, Rarity.RARE);
                card.Power = new Power { PowerTask = new CustomTask(FoolsGold) };
            });

            // [WW_399] High Noon Duelist — 3-mana 4/3 Neutral Common:
            // Deathrattle: Both players DRAW! Destroy the card that costs less. Both players draw one card through the
            // ordinary draw pipeline; the drawn card with the lower current Cost is destroyed in its hand (ties survive).
            Add(102171, "WW_399", card =>
            {
                Require(card, "WW_399", CardType.MINION, 3, 4, 3, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.Deathrattle, "WW_399", "Deathrattle");
                card.Power = new Power { DeathrattleTask = new CustomTask(HighNoonDuelist) };
            });

            // [DEEP_004] Mantle Shaper — 5-mana 5/5 Mage Common Elemental:
            // Costs (1) less for each spell you've cast while holding this. Counts completed player casts recorded after
            // the card's latest hand entry (HandEnteredFact.Sequence); a card held from before the game counts all casts.
            Add(102160, "DEEP_004", card =>
            {
                Require(card, "DEEP_004", CardType.MINION, 5, 5, 5, CardClass.MAGE, Rarity.COMMON);
                Require(card.IsRace(Race.ELEMENTAL), "DEEP_004", "Elemental");
                card.Power = new Power { Aura = new AdaptiveCostEffect(p => SpellsCastWhileHolding(p)) };
            });

            // [WW_407] Parched Desperado — 2-mana 3/2 Demon Hunter Rare Naga:
            // Battlecry: If you've cast a spell while holding this, give your hero +3 Attack this turn (WW_407e).
            Add(100365, "WW_407", card =>
            {
                Require(card, "WW_407", CardType.MINION, 2, 3, 2, CardClass.DEMONHUNTER, Rarity.RARE);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "WW_407", "Naga Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(ParchedDesperado) };
            });
            // [WW_407e] *GULP* — +3 Attack this turn.
            Add(100366, "WW_407e", card =>
            {
                RequireEnchant(card, "WW_407e", CardClass.DEMONHUNTER, "*GULP*");
                Require(card[GameTag.TAG_ONE_TURN_EFFECT] == 1, "WW_407e", "one-turn effect");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3)) { IsOneTurnEffect = true } };
            });

            // [WW_335] Holy Cowboy — 3-mana 4/3 Paladin Common:
            // Battlecry: Your next Holy spell costs (2) less. WW_335e is a controller hand aura discounting only Holy
            // spells (school 5) and removing itself after the next Holy spell is played.
            Add(100118, "WW_335", card =>
            {
                Require(card, "WW_335", CardType.MINION, 3, 4, 3, CardClass.PALADIN, Rarity.COMMON);
                Require(card[GameTag.BATTLECRY] == 1, "WW_335", "Battlecry");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("WW_335e", EntityType.CONTROLLER) };
            });
            // [WW_335e] Your next Holy spell costs (2) less.
            Add(100119, "WW_335e", card =>
            {
                if (card.Id != "WW_335e" || card.Type != CardType.ENCHANTMENT || card.Class != CardClass.PALADIN ||
                    card.Rarity != Rarity.INVALID || (int)card.Set != WildWest || card.Collectible)
                    throw new InvalidOperationException("Unexpected printed enchantment: WW_335e");
                var holySpell = new SelfCondition(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 5);
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                    {
                        Condition = holySpell,
                        RemoveTrigger = (TriggerType.AFTER_PLAY_CARD, holySpell)
                    }
                };
            });

            // [WW_409] Load the Chamber — 3-mana Demon Hunter Rare spell:
            // Deal $2 damage. Your next Naga, Fel spell, and weapon cost (1) less. The three official WW_409e/e2/e3
            // controller auras each discount their own card class and remove themselves after that card is played.
            Add(100369, "WW_409", card =>
            {
                Require(card, "WW_409", CardType.SPELL, 3, 0, 0, CardClass.DEMONHUNTER, Rarity.RARE);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(2, EntityType.TARGET, spellDmg: true),
                        new AddEnchantmentTask("WW_409e", EntityType.CONTROLLER),
                        new AddEnchantmentTask("WW_409e2", EntityType.CONTROLLER),
                        new AddEnchantmentTask("WW_409e3", EntityType.CONTROLLER),
                        new CustomTask(MarkLoadTheChamberSource))
                };
            });
            // [WW_409e] Loaded Naga — Your next Naga costs (1) less.
            Add(109428, "WW_409e", card =>
            {
                RequireEnchant(card, "WW_409e", CardClass.DEMONHUNTER, "Loaded Naga");
                Require(card[GameTag.AURA] == 1, "WW_409e", "aura");
                var naga = new SelfCondition(p => p.Card.IsRace(Race.NAGA));
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                    {
                        Condition = naga,
                        RemoveTrigger = (TriggerType.AFTER_PLAY_CARD, naga)
                    }
                };
            });
            // [WW_409e2] Loaded Fel Spell — Your next Fel spell costs (1) less.
            Add(109430, "WW_409e2", card =>
            {
                RequireEnchant(card, "WW_409e2", CardClass.DEMONHUNTER, "Loaded Fel Spell");
                Require(card[GameTag.AURA] == 1, "WW_409e2", "aura");
                var fel = new SelfCondition(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 7);
                // Load the Chamber is itself a Fel spell: the load tag set by MarkLoadTheChamberSource keeps its own
                // AFTER_PLAY_CARD event from consuming the freshly granted Fel discount.
                var felAfterCast = new SelfCondition(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 7 &&
                    p[GameTag.TAG_SCRIPT_DATA_NUM_1] != 1);
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                    {
                        Condition = fel,
                        RemoveTrigger = (TriggerType.AFTER_PLAY_CARD, felAfterCast)
                    }
                };
            });
            // [WW_409e3] Loaded Weapon — Your next weapon costs (1) less.
            Add(109431, "WW_409e3", card =>
            {
                RequireEnchant(card, "WW_409e3", CardClass.DEMONHUNTER, "Loaded Weapon");
                Require(card[GameTag.AURA] == 1, "WW_409e3", "aura");
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                    {
                        Condition = SelfCondition.IsWeapon,
                        RemoveTrigger = (TriggerType.AFTER_PLAY_CARD, SelfCondition.IsWeapon)
                    }
                };
            });

            // [DEEP_000] Summoning Ward — 3-mana Mage Rare Secret:
            // When your turn starts, summon a copy of your highest Cost minion. A TURN_START secret trigger; the shared
            // ComplexTask.Secret wrapper reveals the Secret and the highest-Cost friendly minion (ties random) is copied.
            Add(102149, "DEEP_000", card =>
            {
                Require(card, "DEEP_000", CardType.SPELL, 3, 0, 0, CardClass.MAGE, Rarity.RARE);
                Require(card[GameTag.SECRET] == 1, "DEEP_000", "Secret");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START) { SingleTask = ComplexTask.Secret(new CustomTask(SummoningWard)) }
                };
            });

            // ================================================================ Round 10: Highlander, Discover, triggers, locations

            // [WW_815] Theldurin the Lost — 4-mana 3/4 Hunter Legendary:
            // Battlecry: If your deck started with no duplicates, gain Immune this turn and attack all enemies.
            // WW_815e grants Immune; the Battlecry snapshots every enemy minion plus the enemy hero and runs a forced
            // AttackTask from Theldurin against each still-living target (the Terror of the Wastes multi-attack shape).
            Add(100180, "WW_815", card =>
            {
                Require(card, "WW_815", CardType.MINION, 4, 3, 4, CardClass.HUNTER, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "WW_815", "Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(TheldurinTheLost) };
            });
            // [WW_815e] Theldurin's Rage — Immune this turn.
            Add(103446, "WW_815e", card =>
            {
                RequireEnchant(card, "WW_815e", CardClass.HUNTER, "Theldurin's Rage");
                Require(card[GameTag.TAG_ONE_TURN_EFFECT] == 1, "WW_815e", "one-turn effect");
                card.Power = new Power { Enchant = new Enchant(Effects.Immune) { IsOneTurnEffect = true } };
            });

            // [WW_824] Rheastrasza — 8-mana 8/8 Druid Legendary Dragon:
            // Battlecry: If your deck started with no duplicates, summon a Purified Dragon Nest (WW_824t).
            Add(101055, "WW_824", card =>
            {
                Require(card, "WW_824", CardType.MINION, 8, 8, 8, CardClass.DRUID, Rarity.LEGENDARY);
                Require(card.IsRace(Race.DRAGON) && card[GameTag.BATTLECRY] == 1, "WW_824", "Dragon Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(Rheastrasza) };
            });
            // [WW_824t] Purified Dragon Nest — 11-mana 0/1 Druid token: At the start of your turn, Discover a Dragon.
            // It costs (4) less. The TURN_START trigger opens the shared suspendable Discover; the pick is handed the
            // WW_824e discount.
            Add(101056, "WW_824t", card =>
            {
                Require(card, "WW_824t", CardType.MINION, 11, 0, 1, CardClass.DRUID, Rarity.INVALID);
                Require(!card.Collectible, "WW_824t", "non-collectible token");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        SingleTask = StateTaskList.Suspendable("wild/101056/v1",
                            new DiscoverThenContinueTask(DragonNestOffers), new CustomTask(DragonNestPick))
                    }
                };
            });
            // [WW_824e] Happily Hatched — Costs (4) less.
            Add(109375, "WW_824e", card =>
            {
                RequireEnchant(card, "WW_824e", CardClass.NEUTRAL, "Happily Hatched");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(4)) };
            });

            // [WW_327] Cactus Cutter — 2-mana 2/2 Shaman Common Murloc:
            // Battlecry: Draw a spell. If you cast it this turn, gain +1/+2 and Taunt. The drawn spell's entity id and
            // the turn are stored in the minion's script tags; the AFTER_CAST trigger matches both (OwnerCondition reads
            // the cast spell from the event) and applies the official WW_327e2 buff (WW_327e is the one-turn watcher).
            Add(100019, "WW_327", card =>
            {
                Require(card, "WW_327", CardType.MINION, 2, 2, 2, CardClass.SHAMAN, Rarity.COMMON);
                Require(card.IsRace(Race.MURLOC) && card[GameTag.BATTLECRY] == 1, "WW_327", "Murloc Battlecry");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(CactusCutter),
                    Trigger = new Trigger(TriggerType.AFTER_CAST)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        OwnerCondition = new SelfCondition(me => me.Game.CurrentEventData?.EventSource is IPlayable cast &&
                            me[GameTag.TAG_SCRIPT_DATA_NUM_2] != 0 && cast.Id == me[GameTag.TAG_SCRIPT_DATA_NUM_1] &&
                            me.Game.Turn == me[GameTag.TAG_SCRIPT_DATA_NUM_2]),
                        SingleTask = new CustomTask(CactusCutterCast)
                    }
                };
            });
            // [WW_327e] Cactus Cutter — If cast this turn, give Cactus Cutter +1/+2 and Taunt. (One-turn watcher.)
            Add(100020, "WW_327e", card =>
            {
                RequireEnchant(card, "WW_327e", CardClass.SHAMAN, "Cactus Cutter");
                Require(card[GameTag.TAG_ONE_TURN_EFFECT] == 1, "WW_327e", "one-turn effect");
                card.Power = new Power();
            });
            // [WW_327e2] Cactus Cutter — +1/+2 and Taunt.
            Add(100021, "WW_327e2", card =>
            {
                RequireEnchant(card, "WW_327e2", CardClass.SHAMAN, "Cactus Cutter");
                Require(card[GameTag.TAUNT] == 1, "WW_327e2", "Taunt");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2), new Effect(GameTag.TAUNT, EffectOperator.SET, 1))
                };
            });

            // [WW_383] Dryscale Deputy — 2-mana 2/2 Neutral Common Naga:
            // Battlecry: The next time you draw a spell, get a copy of it. Attaches the official WW_383e controller
            // enchantment whose FRIENDLY DRAW trigger copies the drawn spell and removes itself.
            Add(101483, "WW_383", card =>
            {
                Require(card, "WW_383", CardType.MINION, 2, 2, 2, CardClass.NEUTRAL, Rarity.COMMON);
                Require(card.IsRace(Race.NAGA) && card[GameTag.BATTLECRY] == 1, "WW_383", "Naga Battlecry");
                card.Power = new Power { PowerTask = new AddEnchantmentTask("WW_383e", EntityType.CONTROLLER) };
            });
            // [WW_383e] Dryscale Deputy — The next spell you draw gives you an extra copy.
            Add(103607, "WW_383e", card =>
            {
                RequireEnchant(card, "WW_383e", CardClass.NEUTRAL, "Dryscale Deputy");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DRAW)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = SelfCondition.IsSpell,
                        RemoveAfterTriggered = true,
                        SingleTask = new CustomTask(DryscaleDeputyDraw)
                    }
                };
            });

            // [WW_404] Oasis Outlaws — 1-mana Demon Hunter Common spell:
            // Discover a Naga. If you've played a Naga while holding this, reduce its Cost by (1). The Naga offers come
            // from the implemented Naga pool; the discount checks completed plays of a Naga after this card's latest
            // hand entry and sets the chosen card's persistent Cost.
            Add(100361, "WW_404", card =>
            {
                Require(card, "WW_404", CardType.SPELL, 1, 0, 0, CardClass.DEMONHUNTER, Rarity.COMMON);
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/100361/v1",
                        new DiscoverThenContinueTask(OasisOutlawsOffers), new CustomTask(OasisOutlawsPick))
                };
            });

            // [WW_415] Wishing Well — 5-mana 0/7 Rogue Epic:
            // After you play a Coin, get a random Legendary minion from another class and set its Cost to (1).
            Add(100942, "WW_415", card =>
            {
                Require(card, "WW_415", CardType.MINION, 5, 0, 7, CardClass.ROGUE, Rarity.EPIC);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(p => p.Card.Name == "The Coin"),
                        SingleTask = new CustomTask(WishingWellCoin)
                    }
                };
            });

            // [WW_372] Boomboss Tho'grun — 8-mana 7/7 Warrior Legendary:
            // Battlecry: Shuffle 3 T.N.T. into your opponent's deck. T.N.T. (WW_372t) is a non-collectible spell with the
            // printed CASTSWHENDRAWN flag: the shared Draw pipeline casts it when drawn, and its PowerTask destroys a
            // random non-T.N.T. card in the drawer's hand, deck and board.
            Add(101367, "WW_372", card =>
            {
                Require(card, "WW_372", CardType.MINION, 8, 7, 7, CardClass.WARRIOR, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "WW_372", "Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(BoombossThogrun) };
            });
            // [WW_372t] T.N.T. — 6-mana Warrior token spell: Casts When Drawn. Destroy a random card in your hand, deck,
            // and board (except T.N.T.).
            Add(102028, "WW_372t", card =>
            {
                Require(card, "WW_372t", CardType.SPELL, 6, 0, 0, CardClass.WARRIOR, Rarity.INVALID);
                Require(!card.Collectible && card[GameTag.CASTSWHENDRAWN] == 1, "WW_372t", "non-collectible Casts When Drawn spell");
                // Casts When Drawn is driven by Power.TopdeckTask in the shared Draw pipeline (not PowerTask).
                card.Power = new Power { TopdeckTask = new CustomTask(TntDetonate) };
            });

            // [DEEP_016] Quartzite Crusher — 4-mana 3/3 Death Knight Common weapon with Lifesteal:
            // Freeze any character damaged by your hero. The weapon's DEAL_DAMAGE trigger checks the event's dealer is
            // the controller's hero and freezes the damaged character through ComplexTask.Freeze.
            Add(104523, "DEEP_016", card =>
            {
                Require(card, "DEEP_016", CardType.WEAPON, 4, 0, 0, CardClass.DEATHKNIGHT, Rarity.COMMON);
                Require(card.Collectible && card.ATK == 3 && card.Health == 3 && card[GameTag.LIFESTEAL] == 1, "DEEP_016", "collectible 3/3 Lifesteal weapon");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.DEAL_DAMAGE)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = new CustomTask(QuartziteCrusherDamage)
                    }
                };
            });

            // [DEEP_019] Crimson Expanse — 4-mana Warrior Common Location (2 Durability):
            // Choose a damaged minion. Summon a copy of it that goes Dormant for one turn. The TargetCondition admits
            // damaged living minions; SummonCopyTask adds the copy to a local stack so DormantRules.Make can sleep it
            // for one turn under the official DEEP_019e Crimson Containment helper.
            Add(104530, "DEEP_019", card =>
            {
                Require(card, "DEEP_019", CardType.LOCATION, 4, 0, 0, CardClass.WARRIOR, Rarity.COMMON);
                Require(card.Collectible && card.Health == 2, "DEEP_019", "collectible 2-Durability location");
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Target = LocationTargetKind.Minion,
                        TargetCondition = (c, t) => t is Minion m && m.Damage > 0 && !m.IsDead && !m.ToBeDestroyed && m.Zone == m.Controller.BoardZone,
                        Task = new CustomTask(CrimsonExpanseSleep)
                    }
                };
            });
            // [DEEP_019e] Crimson Containment — Dormant. Awaken in @ turns. (Official helper enchantment for the copy.)
            Add(104991, "DEEP_019e", card =>
            {
                RequireEnchant(card, "DEEP_019e", CardClass.NEUTRAL, "Crimson Containment");
                card.Power = new Power();
            });

            // [WW_425] Stargazing — 2-mana Mage Rare Arcane spell:
            // Draw a different Arcane spell. If you play it this turn, it casts twice. Mirrors the established
            // Efflorescence/Breakout Architect shape: DrawWhere an Arcane spell that is not this card, then
            // RepeatRules.Mark it with the official WW_425e Gazing enchantment. WW_425e is tagged as a one-turn effect so
            // the mark is cleaned up at end of turn when the drawn spell was not played.
            Add(101874, "WW_425", card =>
            {
                Require(card, "WW_425", CardType.SPELL, 2, 0, 0, CardClass.MAGE, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 1, "WW_425", "Arcane spell");
                card.Power = new Power { PowerTask = new CustomTask(StargazingDraw) };
            });
            // [WW_425e] Gazing — Casts twice if played this turn.
            Add(102915, "WW_425e", card =>
            {
                RequireEnchant(card, "WW_425e", CardClass.NEUTRAL, "Gazing");
                card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
                card.Power = new Power();
            });

            // [WW_405] Fan the Hammer — 4-mana Demon Hunter Rare Fel spell:
            // Deal $6 damage split among the lowest Health enemies. Spell damage is folded into the total through
            // SpellDamageRules.Amount; each point picks a random enemy character (minions + enemy hero) tied for the
            // lowest current Health, deals 1 damage, then processes deaths before the next point is assigned.
            Add(100362, "WW_405", card =>
            {
                Require(card, "WW_405", CardType.SPELL, 4, 0, 0, CardClass.DEMONHUNTER, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 7, "WW_405", "Fel spell");
                card.Power = new Power { PowerTask = new CustomTask(FanTheHammer) };
            });

            // [WW_359] Sheriff Barrelbrim — 4-mana 4/4 Neutral Legendary:
            // Battlecry: If you have 20 or less Health, open the Badlands Jail. WW_359t is the official 4-Cost
            // 3-Durability Location token; it is opened directly into play through Generic.PlayLocation. Its activation
            // makes a chosen living, awake minion go Dormant for 3 turns via DormantRules.Make and spends a Durability.
            Add(100641, "WW_359", card =>
            {
                Require(card, "WW_359", CardType.MINION, 4, 4, 4, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "WW_359", "Battlecry");
                card.Power = new Power { PowerTask = new CustomTask(SheriffBarrelbrim) };
            });
            // [WW_359t] Badlands Jail — 4-mana 3-Durability Neutral Location token: Make a minion go Dormant for 3 turns.
            Add(103339, "WW_359t", card =>
            {
                Require(card, "WW_359t", CardType.LOCATION, 4, 0, 0, CardClass.NEUTRAL, Rarity.INVALID);
                Require(card.Health == 3 && !card.Collectible, "WW_359t", "non-collectible 3-Durability location");
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Target = LocationTargetKind.Minion,
                        // untouchable-ok: explicit target-validity check that rejects dormant sleepers.
                        TargetCondition = (c, t) => t is Minion m && !m.IsDead && !m.ToBeDestroyed && !m.IsDormant && m.Zone == m.Controller.BoardZone,
                        Task = ComplexTask.Create(new CustomTask(BadlandsJailSleep),
                            new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE))
                    }
                };
            });

            // ================================================================ Round 11: Camouflage, Bounty Board, secrets, Freeze, Shimmer, Fel Lifesteal, Flint

            // [WW_810] Camouflage Mount — 4-mana Hunter Rare spell:
            // Give a minion +3/+3 and a random Bonus Effect. When it dies, summon a 3/3 Chameleon with that keyword.
            // The eight official WW_810tXe1 enchantments carry +3/+3, the keyword and "Deathrattle: Summon WW_810tX";
            // the Battlecry rolls one of the eight Bonus Effects (same order as BonusEffects.Pool) and attaches its token.
            Add(100174, "WW_810", card =>
            {
                Require(card, "WW_810", CardType.SPELL, 4, 0, 0, CardClass.HUNTER, Rarity.RARE);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(CamouflageMount) };
            });
            var camoBeasts = new (string Id, int Dbf, int Keyword)[]
            {
                ("WW_810t1", 100175, (int)GameTag.DIVINE_SHIELD), ("WW_810t2", 100176, (int)GameTag.TAUNT),
                ("WW_810t3", 100177, (int)GameTag.RUSH), ("WW_810t4", 100183, (int)GameTag.WINDFURY),
                ("WW_810t5", 100184, 1211), ("WW_810t6", 101944, (int)GameTag.POISONOUS),
                ("WW_810t7", 101945, (int)GameTag.LIFESTEAL), ("WW_810t8", 101946, (int)GameTag.REBORN)
            };
            foreach (var b in camoBeasts)
            {
                var beastId = b.Id; var beastDbf = b.Dbf; var keyword = (GameTag)b.Keyword;
                Add(beastDbf, beastId, card =>
                {
                    Require(card, beastId, CardType.MINION, 3, 3, 3, CardClass.HUNTER, Rarity.INVALID);
                    Require(!card.Collectible && card.IsRace(Race.BEAST) && card[keyword] == 1, beastId, "non-collectible 3/3 Beast token with its Bonus Effect keyword");
                    card.Power = new Power();
                });
            }
            var camoEnchants = new (string Id, int Dbf, string Beast, int Keyword)[]
            {
                ("WW_810t1e1", 100187, "WW_810t1", (int)GameTag.DIVINE_SHIELD),
                ("WW_810t2e1", 100188, "WW_810t2", (int)GameTag.TAUNT),
                ("WW_810t3e1", 100189, "WW_810t3", (int)GameTag.RUSH),
                ("WW_810t4e1", 101942, "WW_810t4", (int)GameTag.WINDFURY),
                ("WW_810t5e1", 101943, "WW_810t5", 1211),
                ("WW_810t6e1", 101947, "WW_810t6", (int)GameTag.POISONOUS),
                ("WW_810t7e1", 101948, "WW_810t7", (int)GameTag.LIFESTEAL),
                ("WW_810t8e1", 101949, "WW_810t8", (int)GameTag.REBORN)
            };
            foreach (var e in camoEnchants)
            {
                var enchantId = e.Id; var enchantDbf = e.Dbf; var beastId = e.Beast; var kw = e.Keyword;
                Add(enchantDbf, enchantId, card =>
                {
                    if (card.Id != enchantId || card.Type != CardType.ENCHANTMENT || card.Class != CardClass.HUNTER ||
                        card.Rarity != Rarity.INVALID || (int)card.Set != WildWest || card.Collectible)
                        throw new InvalidOperationException("Unexpected printed enchantment: " + enchantId);
                    card.Power = new Power
                    {
                        Enchant = kw == 1211
                            ? new Enchant(Effects.Attack_N(3), Effects.Health_N(3), Effects.CantBeTargetedBySpellsAndHeroPowers)
                            : new Enchant(Effects.Attack_N(3), Effects.Health_N(3), new Effect((GameTag)kw, EffectOperator.SET, 1)),
                        DeathrattleTask = new SummonTask(beastId, 1)
                    };
                });
            }

            // [WW_003] Bounty Board — 3-mana 0/5 Neutral Rare:
            // Your Excavate, Quickdraw, Tradeable, and Legendary cards cost (1) less. A controller-side hand aura: the
            // printed keyword tags are Excavate 3114, Quickdraw 2905 and Tradeable 1720; Legendary is the rarity.
            Add(98769, "WW_003", card =>
            {
                Require(card, "WW_003", CardType.MINION, 3, 0, 5, CardClass.NEUTRAL, Rarity.RARE);
                var discounted = new SelfCondition(p => p.Card[(GameTag)3114] == 1 || p.Card[(GameTag)QuickdrawRules.QuickdrawTagId] == 1 ||
                    p.Card[(GameTag)1720] == 1 || p.Card.Rarity == Rarity.LEGENDARY);
                card.Power = new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Condition = discounted } };
            });

            // [WW_422] Azerite Vein — 3-mana Mage Epic Secret:
            // When the enemy plays a card on the turn that it entered their hand, get a copy that costs (0). The AFTER_PLAY_CARD
            // enemy trigger checks the played entity's latest HandEnteredFact against the current turn; the Secret copies
            // that played entity into the caster's hand and sets its persistent Cost to 0.
            Add(101849, "WW_422", card =>
            {
                Require(card, "WW_422", CardType.SPELL, 3, 0, 0, CardClass.MAGE, Rarity.EPIC);
                Require(card[GameTag.SECRET] == 1, "WW_422", "Secret");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.ENEMY,
                        Condition = new SelfCondition(p =>
                        {
                            var entry = p.Game.HistoryFacts.Query.LatestHandEntry(p.Id);
                            return entry != null && entry.Turn == p.Game.Turn;
                        }),
                        SingleTask = ComplexTask.Secret(new CustomTask(AzeriteVeinCopy))
                    }
                };
            });
            // [WW_422e] Fractured — Cost broken in half. Official split actor also used by WW_429 Mes'Adune the
            // Fractured: the script value is the cost delta its hand card loses (CostRules reads it like TIME_030e1);
            // the actor expires when the card leaves hand.
            Add(101851, "WW_422e", card =>
            {
                RequireEnchant(card, "WW_422e", CardClass.MAGE, "Fractured");
                Require(card.Text == "Cost broken in half.", "WW_422e", "Fractured cost text");
                card.ExpiresOnHandExit = true;
                card.Power = new Power();
            });
            // [WW_422e2] Fractured — Attack and Health broken in half. Script values 1/2 SET the half's Attack/Health.
            Add(101852, "WW_422e2", card =>
            {
                RequireEnchant(card, "WW_422e2", CardClass.MAGE, "Fractured");
                Require(card.Text == "Attack and Health broken in half.", "WW_422e2", "Fractured stats text");
                card.Power = new Power
                {
                    Enchant = new Enchant(Effects.SetAttackHealth(0)) { UseScriptTag = true }
                };
            });

            // [DEEP_032] Soulfreeze — 1-mana Warlock Rare Frost spell:
            // Freeze a minion and its neighbors. Deal damage to your hero equal to the number Frozen. Target must be a minion;
            // the target and its living board neighbours are frozen through ComplexTask.Freeze, then the controller's hero
            // takes 1 damage for each of the affected minions that is Frozen.
            Add(102724, "DEEP_032", card =>
            {
                Require(card, "DEEP_032", CardType.SPELL, 1, 0, 0, CardClass.WARLOCK, Rarity.RARE);
                Require(card[GameTag.SPELL_SCHOOL] == 3, "DEEP_032", "Frost spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(Soulfreeze) };
            });

            // [DEEP_003] Shimmer Shot — 1-mana Hunter Common spell:
            // Deal $1 damage. Summon a random minion of that Cost. Targets a minion; "that Cost" is the target's Cost
            // before the damage, and the random minion of that Cost is summoned for the spell's controller from the
            // implemented minion pool.
            Add(102158, "DEEP_003", card =>
            {
                Require(card, "DEEP_003", CardType.SPELL, 1, 0, 0, CardClass.HUNTER, Rarity.COMMON);
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
                card.Power = new Power { PowerTask = new CustomTask(ShimmerShot) };
            });

            // [WW_091] Pop'gar the Putrid — 4-mana 2/6 Warlock Legendary:
            // Your Fel spells cost (2) less and have Lifesteal. Battlecry: Get two Barrels of Sludge (WW_044t). The hand aura
            // discounts Fel spells; the CAST_SPELL trigger gives the cast Fel spell Lifesteal for its resolution.
            Add(102144, "WW_091", card =>
            {
                Require(card, "WW_091", CardType.MINION, 4, 2, 6, CardClass.WARLOCK, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1 && card[GameTag.AURA] == 1, "WW_091", "Battlecry and Aura");
                var felSpell = new SelfCondition(p => p.Card.Type == CardType.SPELL && p.Card[GameTag.SPELL_SCHOOL] == 7);
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) { Condition = felSpell },
                    Trigger = new Trigger(TriggerType.CAST_SPELL)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = felSpell,
                        SingleTask = new CustomTask(PopgarFelLifesteal)
                    },
                    PowerTask = new CustomTask(PopgarBattlecry)
                };
            });

            // [WW_379] Flint Firearm — 2-mana 2/3 Neutral Legendary:
            // Battlecry: Get a random Quickdraw card. If you play it this turn, repeat this. The generated quickdraw card's
            // entity id and the turn are stored in Flint's script tags; an AFTER_PLAY_CARD trigger repeats the grant when
            // that exact card is played this turn (the new grant arms the same watch again).
            Add(101476, "WW_379", card =>
            {
                Require(card, "WW_379", CardType.MINION, 2, 2, 3, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "WW_379", "Battlecry");
                card.Power = new Power
                {
                    PowerTask = new CustomTask(FlintFirearmBattlecry),
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        OwnerCondition = new SelfCondition(me => me.Game.CurrentEventData?.EventSource is IPlayable played &&
                            me[GameTag.TAG_SCRIPT_DATA_NUM_2] != 0 && played.Id == me[GameTag.TAG_SCRIPT_DATA_NUM_1] &&
                            me.Game.Turn == me[GameTag.TAG_SCRIPT_DATA_NUM_2]),
                        SingleTask = new CustomTask(FlintFirearmRepeat)
                    }
                };
            });
            // [WW_379e] Flint Firearm — If played this turn, get another Quickdraw card. (One-turn watcher.)
            Add(101478, "WW_379e", card =>
            {
                RequireEnchant(card, "WW_379e", CardClass.NEUTRAL, "Flint Firearm");
                Require(card[GameTag.TAG_ONE_TURN_EFFECT] == 1, "WW_379e", "one-turn effect");
                card.Power = new Power();
            });

            // [WW_364] Velarok Windblade — 3-mana 3/3 Rogue Legendary:
            // While this is in your hand, play a card from another class to reveal Velarok's true form! The card's own
            // TriggerActivation.HAND trigger listens for friendly AFTER_PLAY_CARD events; when the played card is a class
            // card of another class (not Rogue, not Neutral), HandProgressRules.TransformHeld replaces the held card with
            // the official WW_364t Velarok, the Deceiver token.
            Add(101134, "WW_364", card =>
            {
                Require(card, "WW_364", CardType.MINION, 3, 3, 3, CardClass.ROGUE, Rarity.LEGENDARY);
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.FRIENDLY,
                        OwnerCondition = new SelfCondition(me => me.Zone == me.Controller.HandZone && me.Card.Id == "WW_364" &&
                            me.Game.CurrentEventData?.EventSource is IPlayable played && played.Id != me.Id &&
                            played.Card.Class != CardClass.ROGUE && played.Card.Class != CardClass.NEUTRAL && played.Card.Class != CardClass.INVALID),
                        SingleTask = new CustomTask(VelarokReveal)
                    }
                };
            });
            // [WW_364t] Velarok, the Deceiver — 3-mana 3/3 Rogue Legendary Dragon token with Charge:
            // After this attacks, Discover a card from another class. It costs (3) less (WW_364te).
            Add(101135, "WW_364t", card =>
            {
                Require(card, "WW_364t", CardType.MINION, 3, 3, 3, CardClass.ROGUE, Rarity.INVALID);
                Require(!card.Collectible && card.IsRace(Race.DRAGON) && card[GameTag.CHARGE] == 1, "WW_364t", "non-collectible Charge Dragon token");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = StateTaskList.Suspendable("wild/101135/v1",
                            new DiscoverThenContinueTask(VelarokOffers), new CustomTask(VelarokPick))
                    }
                };
            });
            // [WW_364te] Velarok, the Deceiver — Costs (3) less.
            Add(102248, "WW_364te", card =>
            {
                RequireEnchant(card, "WW_364te", CardClass.ROGUE, "Velarok, the Deceiver");
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(3)) };
            });

            // [DEEP_037] Maruut Stonebinder — 7-mana 5/6 Neutral Legendary:
            // Battlecry: If your deck started with no duplicates, Discover an Elemental to summon. Add the others to your hand.
            // The Battlecry is a suspendable Discover over implemented Elemental minions; the chosen offer is summoned
            // and the two rejected offers left in the setaside zone are added to the caster's hand.
            Add(102741, "DEEP_037", card =>
            {
                Require(card, "DEEP_037", CardType.MINION, 7, 5, 6, CardClass.NEUTRAL, Rarity.LEGENDARY);
                Require(card[GameTag.BATTLECRY] == 1, "DEEP_037", "Battlecry");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/102741/v1",
                        new DiscoverThenContinueTask(MaruutOffers), new CustomTask(MaruutPick))
                };
            });
        }

        // ---------------------------------------------------------------- helpers

        // "If you're holding another N-Cost card": any other card in hand whose current Cost equals cost. The played
        // source has already left the hand at Battlecry resolution; the reference check also covers option querying.
        private static bool HoldsAnotherWithCost(IPlayable source, int cost)
        {
            return source.Controller.HandZone.Any(p => !ReferenceEquals(p, source) && p.Cost == cost);
        }

        // WW_901: Battlecry: If you're holding another 2-Cost card, get a Coin.
        private static void GreedyPartner(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!HoldsAnotherWithCost((IPlayable)source, 2)) return;
            new AddCardTo("GAME_005", EntityType.HAND).Process(game, controller, source, target, stack);
        }

        // WW_906: Battlecry: If you're holding another 4-Cost card, deal 4 damage. Targeting only exists while the
        // condition holds (see SourceTargetingPredicate); damage is not spell damage.
        private static void RowdyPartner(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!HoldsAnotherWithCost((IPlayable)source, 4)) return;
            if (!(target is ICharacter)) return;
            new DamageTask(4, EntityType.TARGET).Process(game, controller, source, target, stack);
        }

        // DEEP_034: Battlecry: If you played an Elemental last turn, draw a card.
        private static void ShaleSpider(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.NumElementalsPlayedLastTurn <= 0) return;
            new DrawTask(1).Process(game, controller, source, target, stack);
        }

        // WW_342: Gain +1 Attack for each card in your hand.
        private static void LawfulLongarm(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int count = controller.HandZone.Count;
            if (count <= 0) return;
            var enchant = Cards.FromId("WW_342e");
            for (int i = 0; i < count; i++)
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, (IPlayable)source);
        }

        // WW_423: Return a friendly minion to your hand. Give it +2/+2 (on the returned hand entity).
        private static void SaloonBrewmaster(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.IsDead || minion.Zone != controller.BoardZone) return;
            if (!Generic.ReturnToHandFromEffect((IPlayable)source, minion)) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("WW_423e"), (IPlayable)source, minion);
        }

        // WW_807: Give minions in your hand +1/+1.
        private static void BuffHandMinions(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var enchant = Cards.FromId("WW_807e");
            foreach (var m in controller.HandZone.OfType<Minion>().ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, m);
        }

        // WW_367: Give Taunt minions in your hand and deck +1/+1.
        private static void BuffTauntMinionsInHandAndDeck(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var enchant = Cards.FromId("WW_367e");
            foreach (var m in controller.HandZone.OfType<Minion>().Where(m => m[GameTag.TAUNT] == 1).ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, m);
            foreach (var m in controller.DeckZone.OfType<Minion>().Where(m => m[GameTag.TAUNT] == 1).ToArray())
                Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, m);
        }

        // WW_363: Quickdraw branch of "Quickdraw or Combo: Get a Coin."
        private static void QuickdrawCoin(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!QuickdrawRules.IsActive((IPlayable)source)) return;
            new AddCardTo("GAME_005", EntityType.HAND).Process(game, controller, source, target, stack);
        }

        // WW_808: Quickdraw: Gain Immune this turn (WW_808e) when the minion entered its controller's hand this turn.
        private static void SilverSerpent(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!QuickdrawRules.IsActive((IPlayable)source)) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("WW_808e"), (IPlayable)source, (IPlayable)source);
        }

        // "If you're holding a Dragon": another Dragon card in hand (the played source has left the hand; the
        // reference check also keeps the source itself from answering the condition while options are queried).
        private static bool HoldsDragon(IPlayable source)
        {
            return source.Controller.HandZone.Any(p => !ReferenceEquals(p, source) && p.Card.IsRace(Race.DRAGON));
        }

        // DEEP_011: Deal 2 damage (spell damage applies) to a minion; if it survives, give the hero +3 Attack this turn.
        private static void BurningHeart(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.IsDead) return;
            new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            if (minion.Zone == minion.Controller.BoardZone && !minion.ToBeDestroyed && minion.Health > 0)
                Generic.AddEnchantmentBlock(game, Cards.FromId("DEEP_011e"), (IPlayable)source, controller.Hero);
        }

        // WW_436: Discard the lowest-Cost spell in hand unless Quickdraw is active, then summon two Tram Cars.
        // Ties for the lowest Cost are broken uniformly with the game RNG; no spell in hand discards nothing.
        private static void TrolleyProblem(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!QuickdrawRules.IsActive((IPlayable)source))
            {
                var spells = controller.HandZone.Where(p => p.Card.Type == CardType.SPELL).ToArray();
                if (spells.Length > 0)
                {
                    int min = spells.Min(p => p.Cost);
                    var lowest = spells.Where(p => p.Cost == min).ToArray();
                    if (lowest.Length > 1) game.OnRandomHappened(true);
                    var discard = lowest.Length == 1 ? lowest[0] : lowest[game.Random.Next(lowest.Length)];
                    Generic.DiscardBlock(controller, discard);
                }
            }
            new SummonTask("WW_437t", 2).Process(game, controller, source, target, stack);
        }

        // DEEP_021: Move the targeted enemy minion into the caster's hand. Mirrors Generic.ReturnToHandBlock's bounce
        // cleanup (remove from board, reset damage/enchantments/silence, hand-entry history) but targets the caster's
        // hand instead of the owner's; a full hand destroys the minion, as with any bounce.
        private static void ShadowWordSteal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.IsDead || minion.Zone != controller.Opponent.BoardZone) return;
            if (controller.HandZone.IsFull)
            {
                minion.Destroy();
                return;
            }
            Zone fromZone = minion.Zone.Type;
            if (!Generic.RemoveFromZone.Invoke(minion.Controller, minion)) return;
            minion.Reset();
            minion.Controller = controller;
            minion[GameTag.CONTROLLER] = controller.PlayerId;
            using var historyReturn = game.Facts.HandEntry(minion, HistoryHandEntryKind.Other, fromZone);
            Generic.AddHandPhase.Invoke(controller, minion);
            game.AuraUpdate();
        }

        // WW_434: Quickdraw: Deal 6 damage to the chosen character (not spell damage; a minion's Quickdraw is not a spell).
        private static void SunspotDragon(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!QuickdrawRules.IsActive((IPlayable)source) || !(target is ICharacter)) return;
            new DamageTask(6, EntityType.TARGET).Process(game, controller, source, target, stack);
        }

        // WW_360: Battlecry: Summon a copy of this; Quickdraw triggers the same effect once more.
        private static void AzeriteChainGang(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new SummonCopyTask(EntityType.SOURCE).Process(game, controller, source, target, stack);
            if (QuickdrawRules.IsActive((IPlayable)source))
                new SummonCopyTask(EntityType.SOURCE).Process(game, controller, source, target, stack);
        }

        // WW_433: If you're holding another 3-Cost card, summon a random 3-Cost minion from the shared match pool.
        private static void LinedancePartner(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!HoldsAnotherWithCost((IPlayable)source, 3)) return;
            ComplexTask.SummonRandomMinion(GameTag.COST, 3).Process(game, controller, source, target, stack);
        }

        // WW_820: Battlecry: If you're holding a Dragon, deal 5 damage to an enemy minion.
        private static void SpinetailDrake(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!HoldsDragon((IPlayable)source)) return;
            if (!(target is Minion minion) || minion.IsDead || minion.Zone != controller.Opponent.BoardZone) return;
            new DamageTask(5, EntityType.TARGET).Process(game, controller, source, target, stack);
        }

        // WW_822: Summon a copy of this for each Dragon in hand (the source itself is already on the board).
        private static void DragonGolem(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int dragons = controller.HandZone.Count(p => p.Card.IsRace(Race.DRAGON));
            for (int i = 0; i < dragons && !controller.BoardZone.IsFull; i++)
                new SummonCopyTask(EntityType.SOURCE).Process(game, controller, source, target, stack);
        }

        // WW_814: Summon a random Beast whose Cost equals this minion's current Attack, from the shared match pool.
        private static void Spurfang(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            // The dying minion is already in the graveyard while its Deathrattle resolves; its current AttackDamage is
            // still readable from the entity, so only the controller and board space are checked.
            if (!(source is Minion me) || me.Controller != controller || controller.BoardZone.IsFull) return;
            int cost = Math.Max(0, me.AttackDamage);
            var pool = Cards.RandomPool(game, PoolDestination.Summon, source, controller);
            var candidates = pool.WithoutSource(pool.All
                .Where(p => p.Type == CardType.MINION && p.IsRace(Race.BEAST) && p.Cost == cost).ToArray(), source);
            if (candidates.Count == 0) return;
            var chosen = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
            if (candidates.Count > 1) game.OnRandomHappened(true);
            var summoned = (Minion)Entity.FromCard(controller, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.SummonBlock(game, summoned, -1, source);
        }

        // WW_332: Shuffle two fresh Tradeable Snake Oils (WW_331t) into the opponent's deck.
        private static void SnakeOilSeller(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var opponent = controller.Opponent;
            for (int i = 0; i < 2; i++)
            {
                var oil = Entity.FromCard(opponent, Cards.FromId("WW_331t"), new EntityData { [GameTag.CREATOR] = source.Id });
                Generic.ShuffleIntoDeck(opponent, source, oil, revealGenerated: true);
            }
        }

        // DEEP_036: Double the Attack and Health of every Elemental in the controller's hand and deck by stacking the
        // script-tag DEEP_036e "+current/+current" enchantment on each one.
        private static void Therazane(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var enchant = Cards.FromId("DEEP_036e");
            foreach (var m in controller.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.ELEMENTAL)).ToArray())
                DoubleStats(game, enchant, (IPlayable)source, m);
            foreach (var m in controller.DeckZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.ELEMENTAL)).ToArray())
                DoubleStats(game, enchant, (IPlayable)source, m);
        }

        private static void DoubleStats(Game game, Card enchant, IPlayable creator, Minion minion)
        {
            int attack = Math.Max(0, minion.AttackDamage);
            int health = Math.Max(0, minion.Health);
            if (attack == 0 && health == 0) return;
            Generic.AddEnchantmentBlock(game, enchant, creator, minion, attack, health);
        }

        // WW_346: Deal damage to all enemy minions equal to the Battlecry source's Attack.
        private static void BlastTortoise(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            int attack = Math.Max(0, me.AttackDamage);
            if (attack > 0) new DamageTask(attack, EntityType.OP_MINIONS).Process(game, controller, source, target, stack);
        }

        // WW_024: If you played an Elemental last turn, summon two 3/3 Startled Cows with Rush.
        private static void LivingPrairie(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.NumElementalsPlayedLastTurn <= 0) return;
            new SummonTask("WW_024t", 2).Process(game, controller, source, target, stack);
        }

        // WW_351: Draw a Beast from the deck and apply WW_351e "Costs (3) less" to the drawn card.
        private static void CattleRustler(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var drawn = new EffectContext(game, controller.Id, source.Id, stack: stack)
                .DrawWhere(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.BEAST));
            if (drawn == null) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("WW_351e"), (IPlayable)source, drawn);
        }

        // WW_816: Draw up to two Dragons and give each of them WW_816e +1/+1.
        private static void TakeToTheSkies(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            for (int i = 0; i < 2; i++)
            {
                var drawn = new EffectContext(game, controller.Id, source.Id, stack: stack)
                    .DrawWhere(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.DRAGON));
                if (drawn == null) break;
                Generic.AddEnchantmentBlock(game, Cards.FromId("WW_816e"), (IPlayable)source, drawn);
            }
        }

        // WW_027: Give the target minion +2/+3 (WW_027e); if it has one or more minion types, draw a minion of one
        // of those types from the deck.
        private static void TrustyCompanion(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.IsDead) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("WW_027e"), (IPlayable)source, minion);
            var races = minion.Card.Races;
            if (races == null || races.Count == 0) return;
            new EffectContext(game, controller.Id, source.Id, stack: stack)
                .DrawWhere(p => p.Card.Type == CardType.MINION && races.Any(r => p.Card.IsRace(r)));
        }

        // WW_326: the shared OverloadBlock hook skips the Overload when an Elemental was played last turn.
        internal static bool OverloadBlocked(IPlayable source)
        {
            return source != null && source.Card.Id == "WW_326" && source.Controller.NumElementalsPlayedLastTurn > 0;
        }

        // WW_431: end of turn — load two 1-damage bullets (WW_431e each; count in TAG_SCRIPT_DATA_NUM_1).
        private static void GattlesnakeReload(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            var bullet = Cards.FromId("WW_431e");
            for (int i = 0; i < 2; i++) Generic.AddEnchantmentBlock(game, bullet, me, me);
            me[GameTag.TAG_SCRIPT_DATA_NUM_1] = me[GameTag.TAG_SCRIPT_DATA_NUM_1] + 2;
        }

        // WW_431: Deathrattle — fire every loaded bullet as one damage at a random enemy (heroes and minions).
        private static void GattlesnakeFire(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            int bullets = me[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (bullets <= 0) return;
            ComplexTask.Repeat(ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1), bullets)
                .Process(game, controller, source, target, stack);
        }

        // WW_397: Deal 2 damage to every minion except friendly Elementals.
        private static void DangBlastedElemental(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var victims = controller.BoardZone.GetAll().Concat(controller.Opponent.BoardZone.GetAll())
                .Where(m => !m.IsDead && !(m.Controller == controller && m.IsRace(Race.ELEMENTAL)))
                .Cast<IPlayable>().ToArray();
            if (victims.Length == 0) return;
            var sub = new TaskStack { Playables = victims };
            new DamageTask(2, EntityType.STACK).Process(game, controller, source, target, sub);
        }

        // WW_354: Deal damage to a minion equal to your available Corpses (does not spend them).
        private static void FistfulOfCorpses(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int amount = CorpseRules.Available(controller);
            if (amount > 0) new DamageTask(amount, EntityType.TARGET).Process(game, controller, source, target, stack);
        }

        // WW_406: Outcast: Summon a copy of this.
        private static void MidnightWolf(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!OutcastRules.PlayedFromEdge((IPlayable)source)) return;
            new SummonCopyTask(EntityType.SOURCE).Process(game, controller, source, target, stack);
        }

        // WW_900: Deal 2 damage to a random enemy minion; Quickdraw also deals 2 to one of its neighbors (captured
        // before the first hit so the original board position decides the neighbor).
        private static void HorseshoeSlinger(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable me)) return;
            var candidates = controller.Opponent.BoardZone.GetAll().Where(m => !m.IsDead && !m.Untouchable).ToArray();
            if (candidates.Length == 0) return;
            var chosen = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
            if (candidates.Length > 1) game.OnRandomHappened(true);
            var neighbors = new TaskStack();
            new IncludeAdjacentTask(EntityType.TARGET).Process(game, controller, source, chosen, neighbors);
            new DamageTask(2, EntityType.TARGET).Process(game, controller, source, chosen, stack);
            if (!QuickdrawRules.IsActive(me)) return;
            var adjacent = (neighbors.Playables ?? Array.Empty<IPlayable>()).OfType<Minion>()
                .Where(m => m.Zone == controller.Opponent.BoardZone && !m.IsDead && m.Health > 0).Cast<IPlayable>().ToArray();
            if (adjacent.Length == 0) return;
            var neighbor = adjacent.Length == 1 ? adjacent[0] : adjacent[game.Random.Next(adjacent.Length)];
            if (adjacent.Length > 1) game.OnRandomHappened(true);
            new DamageTask(2, EntityType.TARGET).Process(game, controller, source, neighbor, stack);
        }

        // WW_006: Two sequential $2 darts at random living enemy minions; a Coin when both darts hit the same minion.
        private static void DartThrow(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Minion first = null, second = null;
            for (int dart = 0; dart < 2; dart++)
            {
                var candidates = controller.Opponent.BoardZone.GetAll()
                    .Where(m => !m.IsDead && !m.Untouchable && !m.ToBeDestroyed && m.Health > 0).ToArray();
                if (candidates.Length == 0) break;
                var chosen = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
                if (candidates.Length > 1) game.OnRandomHappened(true);
                new DamageTask(2, EntityType.TARGET, spellDmg: true).Process(game, controller, source, chosen, stack);
                if (dart == 0) first = chosen; else second = chosen;
            }
            if (first != null && ReferenceEquals(first, second))
                new AddCardTo("GAME_005", EntityType.HAND).Process(game, controller, source, target, stack);
        }

        // WW_394: Copy each 1-Cost card in hand once (snapshot first so the new copies are not copied again).
        private static void PipThePotent(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var ones = controller.HandZone.Where(p => !ReferenceEquals(p, source) && p.Cost == 1).ToArray();
            foreach (var card in ones)
                Generic.Copy(controller, (IPlayable)source, card, Zone.HAND);
        }

        // WW_398: Shuffle the current hand into the deck, then draw that many cards.
        private static void GaslightGatekeeper(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var hand = controller.HandZone.ToArray();
            if (hand.Length == 0) return;
            foreach (var card in hand)
                Generic.ShuffleIntoDeck(controller, (IPlayable)source, controller.HandZone.Remove(card));
            new DrawTask(hand.Length).Process(game, controller, source, target, stack);
        }

        // DEEP_005: Summon two random Deathrattle minions that cost (3) or less from the shared match pool.
        private static void ObsidianRevenant(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Summon, source, controller);
            var candidates = pool.WithoutSource(pool.All
                .Where(p => p.Type == CardType.MINION && p.Cost <= 3 && p[GameTag.DEATHRATTLE] == 1).ToArray(), source).ToList();
            for (int i = 0; i < 2 && controller.BoardZone.FreeSpace > 0 && candidates.Count > 0; i++)
            {
                int idx = candidates.Count == 1 ? 0 : game.Random.Next(candidates.Count);
                if (candidates.Count > 1) game.OnRandomHappened(true);
                var card = candidates[idx];
                candidates.RemoveAt(idx);
                var summoned = (Minion)Entity.FromCard(controller, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.SummonBlock(game, summoned, -1, source);
            }
        }

        // WW_416: One random Epic, Rare and Common class card from classes other than Rogue (neutrals excluded).
        private static void ShellGame(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            foreach (Rarity rarity in new[] { Rarity.EPIC, Rarity.RARE, Rarity.COMMON })
            {
                var candidates = RandomCardTask.GetCardList(source, controller: controller)
                    .Where(card => card.Rarity == rarity && card.Class != CardClass.ROGUE &&
                        card.Class != CardClass.NEUTRAL && card.Class != CardClass.INVALID).ToArray();
                if (candidates.Length == 0) continue;
                var card = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
                game.OnRandomHappened(true);
                var generated = Entity.FromCard(controller, card);
                Generic.AddHandPhase.Invoke(controller, generated);
            }
        }

        // WW_392: Highlander Battlecry — summon 5/5 copies of up to four random distinct minions from the deck.
        private static void EliseBadlandsSavior(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!controller.StartedWithoutDuplicates) return;
            var remaining = controller.DeckZone.OfType<Minion>().ToList();
            for (int i = 0; i < 4 && remaining.Count > 0 && !controller.BoardZone.IsFull; i++)
            {
                int idx = remaining.Count == 1 ? 0 : game.Random.Next(remaining.Count);
                if (remaining.Count > 1) game.OnRandomHappened(true);
                var picked = remaining[idx];
                remaining.RemoveAt(idx);
                var copy = (Minion)Entity.FromCard(controller, picked.Card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.SummonBlock(game, copy, -1, source);
                Generic.AddEnchantmentBlock(game, Cards.FromId("WW_392e"), (IPlayable)source, copy);
            }
        }

        // WW_420: 50% Divine Shield, 50% Lifesteal instead, rolled when the Ace attacks (before combat damage).
        private static void OgreGangAceAttack(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            game.OnRandomHappened(true);
            if (game.Random.Next(2) == 0)
                ComplexTask.DivineShield(EntityType.SOURCE).Process(game, controller, source, target, stack);
            else
                ComplexTask.LifeSteal(EntityType.SOURCE).Process(game, controller, source, target, stack);
        }

        // WW_812: Give every current friendly minion the WW_812e "Saddled Up" Deathrattle enchantment.
        private static void SaddleUp(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var saddled = Cards.FromId("WW_812e");
            foreach (var m in controller.BoardZone.Interactable.ToArray())
                Generic.AddEnchantmentBlock(game, saddled, (IPlayable)source, m);
        }

        // WW_812e: Deathrattle — Summon a random Beast costing (3) or less from the shared match pool.
        private static void SummonSaddledBeast(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.BoardZone.IsFull) return;
            var pool = Cards.RandomPool(game, PoolDestination.Summon, source, controller);
            var candidates = pool.WithoutSource(pool.All
                .Where(p => p.Type == CardType.MINION && p.IsRace(Race.BEAST) && p.Cost <= 3).ToArray(), source);
            if (candidates.Count == 0) return;
            var card = candidates.Count == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Count)];
            if (candidates.Count > 1) game.OnRandomHappened(true);
            var summoned = (Minion)Entity.FromCard(controller, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.SummonBlock(game, summoned, -1, source);
        }

        // DEEP_035: Give each friendly minion one random Bonus Effect (shared BonusEffects helper).
        private static void IridescentGyreworm(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            foreach (var m in controller.BoardZone.Interactable.ToArray())
                BonusEffects.GiveRandom(m, (IPlayable)source, 1);
        }

        // WW_053: Get a copy of each card the opponent played on their previous turn.
        private static void TramHeist(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var history = game.HistoryFacts.Query;
            var plays = history.Plays(history.PreviousTurnOf(controller.Opponent.Id))
                .Where(f => f.ControllerId == controller.Opponent.Id && f.DefinitionKnown).ToArray();
            foreach (var fact in plays)
            {
                var card = fact.Definition.ReadDefinition();
                if (card == null) continue;
                var copy = Entity.FromCard(controller, card);
                Generic.AddHandPhase.Invoke(controller, copy);
            }
        }

        // WW_080: Restore 5 Health to the target, then Discover a spell from the shared spell pool.
        private static void AmphibiousElixir(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target is ICharacter) new HealTask(5, EntityType.TARGET).Process(game, controller, source, target, stack);
            Card[] pool = RandomCardTask.GetCardList(source, CardType.SPELL, controller: controller).ToArray();
            if (pool.Length == 0) return;
            Card[] offers = DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
            if (offers.Length == 0) return;
            Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, ChoiceAction.HAND, offers, null);
            Choice choice = controller.Choice;
            while (choice?.NextChoice != null) choice = choice.NextChoice;
            if (choice == null) return;
            foreach (int id in choice.Choices)
                DiscoverRealRules.PrepareDiscover(source, game.IdEntityDic[id]);
        }

        // WW_345: Eight random 3/2 Bonus-Effect Bandits; those that do not fit in hand are summoned instead.
        private static readonly string[] BanditTokens =
        {
            "WW_345t1", "WW_345t2", "WW_345t3", "WW_345t4", "WW_345t5", "WW_345t6", "WW_345t7", "WW_345t8"
        };

        private static void BadlandsBandits(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            for (int i = 0; i < 8; i++)
            {
                var id = BanditTokens[game.Random.Next(BanditTokens.Length)];
                game.OnRandomHappened(true);
                if (!controller.HandZone.IsFull)
                {
                    Generic.AddHandPhase.Invoke(controller, Entity.FromCard(controller, Cards.FromId(id)));
                }
                else if (!controller.BoardZone.IsFull)
                {
                    Generic.SummonBlock(game, (Minion)Entity.FromCard(controller, Cards.FromId(id)), -1, source);
                }
            }
        }

        // WW_821: Short Stories — get two random Dragons costing (5) or less.
        private static void ShortStories(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack) =>
            GetTwoDragons(game, controller, source, maxCost: 5);

        // WW_821: Tall Tales — get two random Dragons costing more than (5).
        private static void TallTales(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack) =>
            GetTwoDragons(game, controller, source, minCost: 6);

        private static void GetTwoDragons(Game game, Controller controller, IEntity source, int? maxCost = null, int? minCost = null)
        {
            var pool = RandomCardTask.GetCardList(source, CardType.MINION, race: Race.DRAGON, controller: controller)
                .Where(card => (maxCost == null || card.Cost <= maxCost) && (minCost == null || card.Cost >= minCost)).ToArray();
            for (int i = 0; i < 2 && pool.Length > 0; i++)
            {
                var card = pool.Length == 1 ? pool[0] : pool[game.Random.Next(pool.Length)];
                game.OnRandomHappened(true);
                Generic.AddHandPhase.Invoke(controller, Entity.FromCard(controller, card));
            }
        }

        // WW_052: Summon up to ten 1/1 Lifesteal Lightbugs; bank any excess beyond the board limit in a Bottle.
        private static void SwarmOfLightbugs(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int slots = Math.Min(10, controller.BoardZone.FreeSpace);
            if (slots > 0) new SummonTask("WW_052t", slots).Process(game, controller, source, target, stack);
            int excess = 10 - slots;
            if (excess <= 0) return;
            var bottle = Entity.FromCard(controller, Cards.FromId("WW_052t2"), new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            bottle[GameTag.TAG_SCRIPT_DATA_NUM_1] = excess;
            Generic.AddHandPhase.Invoke(controller, bottle);
        }

        // WW_052t2: Summon the stored excess Lightbugs (up to the available board space).
        private static void BottledLightbugs(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int stored = source[GameTag.TAG_SCRIPT_DATA_NUM_1];
            int count = Math.Min(stored, controller.BoardZone.FreeSpace);
            if (count > 0) new SummonTask("WW_052t", count).Process(game, controller, source, target, stack);
        }

        // ---------------------------------------------------------------- round 7 helpers

        private static readonly HashSet<string> OgreGangIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "WW_418", "WW_419", "WW_420"
        };

        // WW_044t: Deal $4 damage to the lowest Health enemy (hero or minion); ties are broken uniformly at random.
        private static void BarrelOfSludge(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var enemies = new List<ICharacter>();
            if (!controller.Opponent.Hero.IsDead) enemies.Add(controller.Opponent.Hero);
            enemies.AddRange(controller.Opponent.BoardZone.Interactable.Where(m => !m.IsDead));
            if (enemies.Count == 0) return;
            int lowest = enemies.Min(e => e.Health);
            var candidates = enemies.Where(e => e.Health == lowest).ToArray();
            var chosen = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
            if (candidates.Length > 1) game.OnRandomHappened(true);
            new DamageTask(4, EntityType.TARGET, spellDmg: true).Process(game, controller, source, chosen, stack);
        }

        // WW_041 / WW_044t: Put a fresh Barrel of Sludge on the bottom (DeckZone index 0).
        private static void PutBarrelOnBottom(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.DeckZone.IsFull) return;
            controller.DeckZone.AddGenerated(Cards.FromId("WW_044t"), source, position: 0, reveal: true);
        }

        // WW_042: Destroy the bottom three cards of the deck (the shared MoveToGraveYard(destroy:true) path fires
        // off-board Deathrattles such as Barrels put there by WW_041/WW_043).
        private static void DestroyBottomThree(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var victims = controller.DeckZone.Take(3).Cast<IPlayable>().ToList();
            if (victims.Count == 0) return;
            new MoveToGraveYard(EntityType.STACK, destroy: true)
                .Process(game, controller, source, target, new TaskStack { Playables = victims });
        }

        // WW_043: Whenever this takes damage, get a Barrel of Sludge and add one to the bottom of the deck.
        private static void SludgeOnWheelsDamaged(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new AddCardTo("WW_044t", EntityType.HAND).Process(game, controller, source, target, stack);
            PutBarrelOnBottom(game, controller, source, target, stack);
        }

        // WW_393: Deal $10 (spell-damage scaled) to an enemy minion; store the excess over its current Health in a Bottle.
        private static void InvasiveShadeleaf(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.IsDead || minion.Zone != controller.Opponent.BoardZone) return;
            int amount = 10 + SpellDamageRules.Bonus((IPlayable)source);
            int healthBefore = Math.Max(0, minion.Health);
            bool prevented = minion.IsImmune || minion[GameTag.DIVINE_SHIELD] == 1;
            new DamageTask(10, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            int excess = prevented ? 0 : Math.Max(0, amount - healthBefore);
            if (excess <= 0) return;
            var bottle = Entity.FromCard(controller, Cards.FromId("WW_393t"), new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            bottle[GameTag.TAG_SCRIPT_DATA_NUM_1] = excess;
            Generic.AddHandPhase.Invoke(controller, bottle);
        }

        // WW_393t: Deal the stored excess damage to an enemy minion (fixed stored amount, not spell-damage scaled again).
        private static void BottledShadeleaf(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.IsDead || minion.Zone != controller.Opponent.BoardZone) return;
            int stored = source[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (stored > 0) new DamageTask(stored, EntityType.TARGET).Process(game, controller, source, target, stack);
        }

        // WW_395: Restore 8 Health to a damaged character; store the excess over its missing Health in a Bottle.
        private static void HolySpringwater(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is ICharacter ch) || ch.IsDead) return;
            int missing = Math.Max(0, ch.Damage);
            new HealTask(8, EntityType.TARGET).Process(game, controller, source, target, stack);
            int excess = Math.Max(0, 8 - missing);
            if (excess <= 0) return;
            var bottle = Entity.FromCard(controller, Cards.FromId("WW_395t"), new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            bottle[GameTag.TAG_SCRIPT_DATA_NUM_1] = excess;
            Generic.AddHandPhase.Invoke(controller, bottle);
        }

        // WW_395t: Restore the stored excess Health to the chosen character.
        private static void BottledSpringwater(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is ICharacter ch) || ch.IsDead) return;
            int stored = source[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (stored > 0) new HealTask(stored, EntityType.TARGET).Process(game, controller, source, target, stack);
        }

        // WW_811: Draw a minion and attach WW_811e (+1/+1 and "Deathrattle: Get a Ten Gallon Hat.") to the drawn card.
        private static void TenGallonHat(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var drawn = new EffectContext(game, controller.Id, source.Id, stack: stack)
                .DrawWhere(p => p.Card.Type == CardType.MINION);
            if (drawn == null) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("WW_811e"), (IPlayable)source, drawn);
        }

        // WW_600: Summon a 4/4 copy of a random minion in the opponent's hand.
        private static void PossePossession(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.BoardZone.IsFull) return;
            var handMinions = controller.Opponent.HandZone.OfType<Minion>().ToArray();
            if (handMinions.Length == 0) return;
            var chosen = handMinions.Length == 1 ? handMinions[0] : handMinions[game.Random.Next(handMinions.Length)];
            if (handMinions.Length > 1) game.OnRandomHappened(true);
            var copy = (Minion)Entity.FromCard(controller, chosen.Card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.SummonBlock(game, copy, -1, source);
            Generic.AddEnchantmentBlock(game, Cards.FromId("WW_600e"), (IPlayable)source, copy);
        }

        // WW_373: Deathrattle — take control of a random enemy minion.
        private static void ReskaDeathrattle(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var enemies = controller.Opponent.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
            if (enemies.Length == 0) return;
            var chosen = enemies.Length == 1 ? enemies[0] : enemies[game.Random.Next(enemies.Length)];
            if (enemies.Length > 1) game.OnRandomHappened(true);
            new ControlTask(EntityType.TARGET).Process(game, controller, source, chosen, stack);
        }

        // WW_421: Resurrect every friendly Ogre-Gang minion that died this game and give the resurrected minions Windfury.
        private static void KingpinPud(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var deaths = game.HistoryFacts.Query.FriendlyDeaths(controller.Id)
                .Where(d => OgreGangIds.Contains(d.Definition.ReadDefinition()?.Id)).ToArray();
            if (deaths.Length == 0) return;
            var summoned = new List<IPlayable>();
            foreach (var death in deaths)
            {
                if (controller.BoardZone.IsFull) break;
                var card = death.Definition.ReadDefinition();
                if (card == null) continue;
                var minion = (Minion)Entity.FromCard(controller, card, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.SummonBlock(game, minion, -1, source);
                summoned.Add(minion);
            }
            if (summoned.Count > 0)
                ComplexTask.WindFury(EntityType.STACK)
                    .Process(game, controller, source, target, new TaskStack { Playables = summoned });
        }

        // WW_408: Draw an Outcast card and slide it to the left side (hand position 0) of the controller's hand.
        private static void BartendOBot(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var drawn = new EffectContext(game, controller.Id, source.Id, stack: stack)
                .DrawWhere(p => p.Card[GameTag.OUTCAST] == 1);
            if (drawn == null) return;
            if (drawn.Zone != controller.HandZone || drawn.ZonePosition <= 0) return;
            // Slide the freshly drawn card to the leftmost position of the same hand (HandZone.Add at position 0
            // shifts the other cards right; the mutation scope keeps the hand-count / quest bookkeeping consistent).
            using var mutation = controller.HandZone.BeginCardStateMutation();
            controller.HandZone.Remove(drawn);
            controller.HandZone.Add(drawn, 0);
        }

        // WW_384: Offers — the distinct spell definitions in your deck (or the enemy deck on a Quickdraw play).
        private static Card[] BankerOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            bool quickdraw = QuickdrawRules.IsActive((IPlayable)source);
            var deck = quickdraw ? controller.Opponent.DeckZone : controller.DeckZone;
            var spells = deck.Where(p => p.Card.Type == CardType.SPELL).Select(p => p.Card)
                .GroupBy(c => c.Id, StringComparer.Ordinal).Select(gp => gp.First()).ToArray();
            if (spells.Length == 0) return Array.Empty<Card>();
            return spells.Length <= 3 ? spells : DiscoverTask.GetChoices(new[] { spells }, 3, game.Random);
        }

        // WW_384: The chosen offer moves out of set-aside into the caster's hand; the deck originals stay in place.
        private static void BankerPick(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen == null || chosen.Zone != controller.SetasideZone) return;
            Generic.AddHandPhase.Invoke(controller, controller.SetasideZone.Remove(chosen));
        }

        // WW_818: Offers — three random 2-Cost minions from the shared match generation pool.
        private static Card[] CactusOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            var pool = RandomCardTask.GetCardList(source, CardType.MINION, controller: controller)
                .Where(c => c.Cost == 2).ToArray();
            if (pool.Length == 0) return Array.Empty<Card>();
            return pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
        }

        // WW_818: Summon the chosen offer as a 1/2 copy (WW_818e) and leave it off the hand.
        private static void CactusPick(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen == null || chosen.Zone != controller.SetasideZone) return;
            var minion = (Minion)controller.SetasideZone.Remove(chosen);
            Generic.SummonBlock(game, minion, -1, source);
            Generic.AddEnchantmentBlock(game, Cards.FromId("WW_818e"), (IPlayable)source, minion);
        }

        // DEEP_031: Destroy the bottom six cards of your deck (destroy:true so Barrels and other off-board triggers fire).
        private static void DestroyBottomSix(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var victims = controller.DeckZone.Take(6).Cast<IPlayable>().ToList();
            if (victims.Count == 0) return;
            new MoveToGraveYard(EntityType.STACK, destroy: true)
                .Process(game, controller, source, target, new TaskStack { Playables = victims });
        }

        // WW_357: At the end of your turn, gain 5 Corpses.
        private static void MawAndPawEnd(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            CorpseRules.Gain(controller, 5);
        }

        // WW_357: At the start of your turn, spend 5 Corpses to give your hero +5 Health (WW_357e).
        private static void MawAndPawStart(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!CorpseRules.TrySpend(controller, 5, source)) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("WW_357e"), (IPlayable)source, controller.Hero);
        }

        // ---------------------------------------------------------------- round 8 helpers

        // DEEP_020: Highlander Battlecry — attach the permanent double-Battlecry aura enchantment to the hero.
        private static void DeepminerBrann(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!controller.StartedWithoutDuplicates) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("DEEP_020e"), (IPlayable)source, controller.Hero);
        }

        // WW_409: tag the granting spell so WW_409e2's AFTER_PLAY_CARD removal skips its own cast event.
        private static void MarkLoadTheChamberSource(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (source is IPlayable spell) spell[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
        }

        // WW_419: 50% chance to give the hero +3 Attack this turn and cancel the attack; otherwise the attack proceeds.
        private static void OgreGangRiderAttack(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            game.OnRandomHappened(true);
            if (game.Random.Next(2) != 0) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("WW_419e"), me, controller.Hero);
            me[DeathContextRules.CancelAttack] = 1;
        }

        // WW_010: Highlander Battlecry — equip the Staff of the Nine Frogs.
        private static void DoctorHollidae(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!controller.StartedWithoutDuplicates) return;
            new WeaponTask("WW_010t").Process(game, controller, source, target, stack);
        }

        // WW_010t: After the hero attacks, summon a {NUM_1}/{NUM_2} Frog with Taunt. The weapon's printed script data
        // starts at 1/1 and both values grow by 1 after each summon (1/1, 2/2, ... up to the ninth Frog 9/9).
        private static void StaffOfNineFrogsAttack(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var staff = controller.Hero.Weapon;
            if (staff == null || staff.Card.Id != "WW_010t") return;
            int attack = staff[GameTag.TAG_SCRIPT_DATA_NUM_1];
            int health = staff[GameTag.TAG_SCRIPT_DATA_NUM_2];
            if (attack <= 0 || health <= 0 || attack > 9 || health > 9 || controller.BoardZone.IsFull) return;
            var frog = (Minion)Entity.FromCard(controller, Cards.FromId("WW_010hexfrog"), new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            frog.AttackDamage = attack;
            frog.Health = health;
            Generic.SummonBlock(game, frog, -1, source);
            staff[GameTag.TAG_SCRIPT_DATA_NUM_1] = attack + 1;
            staff[GameTag.TAG_SCRIPT_DATA_NUM_2] = health + 1;
        }

        // WW_300: After the opponent plays a minion, the Spider attacks it (forced AttackTask from the still-living Spider).
        private static void TrapdoorSpiderAttack(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion spider) || spider.Controller != controller || spider.Zone != controller.BoardZone || spider.IsDead || spider.IsSilenced) return;
            if (!(target is Minion played) || played.IsDead || played.Zone != controller.Opponent.BoardZone) return;
            new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, spider, played, stack);
        }

        // WW_381: Battlecry: Deal 4 damage to this minion.
        private static void InjuredHauler(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new DamageTask(4, EntityType.SOURCE).Process(game, controller, source, target, stack);
        }

        // WW_381: Overheal hook — when this minion is healed past full, deal 2 damage to all enemy minions.
        internal static void OnOverheal(IPlayable source, ICharacter target, int heal, int missing)
        {
            if (!(target is Minion hauler) || hauler.IsDead || hauler.IsSilenced || hauler.Card.Id != "WW_381" ||
                hauler.Zone != hauler.Controller.BoardZone) return;
            var game = hauler.Game;
            if (game.State != State.RUNNING) return;
            game.TaskQueue.StartEvent();
            try
            {
                new DamageTask(2, EntityType.OP_MINIONS).Process(game, hauler.Controller, hauler, null, new TaskStack());
                game.ProcessTasks();
            }
            finally { game.TaskQueue.EndEvent(); }
        }

        // WW_358: Offers — three random implemented Undead minions from the shared generation pool.
        private static Card[] FarmHandOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            var pool = RandomCardTask.GetCardList(source, CardType.MINION, race: Race.UNDEAD, controller: controller).ToArray();
            if (pool.Length == 0) return Array.Empty<Card>();
            return pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
        }

        // WW_358: The chosen Undead goes to hand; a Quickdraw play also applies WW_358e "Costs (2) less".
        private static void FarmHandPick(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen == null || chosen.Zone != controller.SetasideZone) return;
            var card = controller.SetasideZone.Remove(chosen);
            Generic.AddHandPhase.Invoke(controller, card);
            if (QuickdrawRules.IsActive((IPlayable)source))
                Generic.AddEnchantmentBlock(game, Cards.FromId("WW_358e"), (IPlayable)source, card);
        }

        // DEEP_002: Summon one random Elemental Companion (Hiffar / Luekk / Me'sho).
        private static void ElementalCompanion(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.BoardZone.IsFull) return;
            string[] companions = { "DEEP_002t", "DEEP_002t2", "DEEP_002t3" };
            game.OnRandomHappened(true);
            var minion = (Minion)Entity.FromCard(controller, Cards.FromId(companions[game.Random.Next(companions.Length)]),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.SummonBlock(game, minion, -1, source);
        }

        // DEEP_022: One random Golden Pirate and one random Golden Elemental from class cards of other classes.
        private static void FoolsGold(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            foreach (Race race in new[] { Race.PIRATE, Race.ELEMENTAL })
            {
                var candidates = RandomCardTask.GetCardList(source, CardType.MINION, race: race, controller: controller)
                    .Where(card => card.Class != CardClass.ROGUE && card.Class != CardClass.NEUTRAL && card.Class != CardClass.INVALID)
                    .ToArray();
                if (candidates.Length == 0) continue;
                var card = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
                game.OnRandomHappened(true);
                Generic.AddHandPhase.Invoke(controller, Entity.FromCard(controller, card, new EntityData { [GameTag.PREMIUM] = 1 }));
            }
        }

        // WW_399: Both players draw one card; destroy the drawn card with the lower Cost (ties are left alone).
        private static void HighNoonDuelist(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var own = Generic.Draw(controller);
            var opp = Generic.Draw(controller.Opponent);
            if (own == null || opp == null || own.Zone != controller.HandZone || opp.Zone != controller.Opponent.HandZone) return;
            IPlayable victim = own.Cost < opp.Cost ? own : opp.Cost < own.Cost ? opp : null;
            if (victim == null) return;
            new MoveToGraveYard(EntityType.TARGET, destroy: true).Process(game, controller, source, victim, stack);
        }

        // DEEP_004: Completed player spell casts recorded after this card's latest hand entry.
        private static int SpellsCastWhileHolding(IPlayable card)
        {
            var query = card.Game.HistoryFacts.Query;
            long since = query.LatestHandEntry(card.Id)?.Sequence ?? 0;
            return query.Casts().Count(f => f.ControllerId == card.Controller.Id && f.CasterKind == HistoryCastKind.Player &&
                f.Outcome == HistoryCastOutcome.Completed && f.Sequence > since);
        }

        // WW_407: If a completed player spell was cast while this was held (since its latest hand entry), give the hero +3 Attack.
        private static void ParchedDesperado(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var me = (IPlayable)source;
            var query = game.HistoryFacts.Query;
            long since = query.LatestHandEntry(me.Id)?.Sequence ?? 0;
            bool cast = query.Casts().Any(f => f.ControllerId == controller.Id && f.CasterKind == HistoryCastKind.Player &&
                f.Outcome == HistoryCastOutcome.Completed && f.Sequence > since);
            if (!cast) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("WW_407e"), me, controller.Hero);
        }

        // DEEP_000: Secret — at your turn start, summon a copy of your highest-Cost minion (ties random).
        private static void SummoningWard(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var minions = controller.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
            if (minions.Length == 0) return;
            int highest = minions.Max(m => m.Cost);
            var best = minions.Where(m => m.Cost == highest).ToArray();
            var chosen = best.Length == 1 ? best[0] : best[game.Random.Next(best.Length)];
            if (best.Length > 1) game.OnRandomHappened(true);
            new SummonCopyTask(EntityType.TARGET).Process(game, controller, source, chosen, stack);
        }

        // ---------------------------------------------------------------- round 10 helpers

        // WW_815: Highlander Battlecry — gain Immune this turn, then attack every enemy minion and the enemy hero.
        private static void TheldurinTheLost(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!controller.StartedWithoutDuplicates || !(source is Minion me) || me.Zone != controller.BoardZone || me.IsDead) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("WW_815e"), me, me);
            var enemies = controller.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).Cast<ICharacter>().ToList();
            enemies.Add(controller.Opponent.Hero);
            foreach (var enemy in enemies)
            {
                if (me.IsDead || me.ToBeDestroyed || me.Zone != controller.BoardZone || game.State != State.RUNNING) break;
                if (enemy is Minion em && (em.IsDead || em.ToBeDestroyed || em.Zone != controller.Opponent.BoardZone)) continue;
                if (enemy is Hero eh && (eh.ToBeDestroyed || eh.Health <= 0)) continue;
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, source, enemy, stack);
            }
        }

        // WW_824: Highlander Battlecry — summon a Purified Dragon Nest.
        private static void Rheastrasza(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!controller.StartedWithoutDuplicates || controller.BoardZone.IsFull) return;
            var nest = (Minion)Entity.FromCard(controller, Cards.FromId("WW_824t"), new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.SummonBlock(game, nest, -1, source);
        }

        // WW_824t: Offers — three random implemented Dragons from the shared generation pool.
        private static Card[] DragonNestOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            var pool = RandomCardTask.GetCardList(source, CardType.MINION, race: Race.DRAGON, controller: controller).ToArray();
            if (pool.Length == 0) return Array.Empty<Card>();
            return pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
        }

        // WW_824t: The chosen Dragon goes to hand with the official WW_824e "Costs (4) less" enchantment.
        private static void DragonNestPick(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen == null || chosen.Zone != controller.SetasideZone) return;
            var card = controller.SetasideZone.Remove(chosen);
            Generic.AddHandPhase.Invoke(controller, card);
            Generic.AddEnchantmentBlock(game, Cards.FromId("WW_824e"), (IPlayable)source, card);
        }

        // WW_327: Battlecry — draw a spell; remember its entity id and the current turn on the minion's script tags.
        private static void CactusCutter(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me)) return;
            var drawn = new EffectContext(game, controller.Id, source.Id, stack: stack).DrawWhere(p => p.Card.Type == CardType.SPELL);
            if (drawn == null || drawn.Zone != controller.HandZone) return;
            me[GameTag.TAG_SCRIPT_DATA_NUM_1] = drawn.Id;
            me[GameTag.TAG_SCRIPT_DATA_NUM_2] = game.Turn;
            Generic.AddEnchantmentBlock(game, Cards.FromId("WW_327e"), me, me);
        }

        // WW_327: AFTER_CAST — the drawn spell was cast this turn: gain +1/+2 and Taunt (WW_327e2) and clear the watch.
        private static void CactusCutterCast(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion me) || me.Zone != controller.BoardZone || me.IsDead || me.ToBeDestroyed) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("WW_327e2"), me, me);
            me[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
            me[GameTag.TAG_SCRIPT_DATA_NUM_2] = 0;
        }

        // WW_383e: FRIENDLY DRAW of a spell — add a copy of the drawn spell to the controller's hand.
        private static void DryscaleDeputyDraw(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Spell drawn)) return;
            if (drawn.Zone == controller.HandZone && !controller.HandZone.IsFull)
                Generic.Copy(controller, source, drawn, Zone.HAND);
            if (source is Enchantment watcher) watcher.Remove();
            else controller.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == "WW_383e")?.Remove();
        }

        // WW_404: Offers — three random implemented Naga minions from the shared generation pool.
        private static Card[] OasisOutlawsOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            var pool = RandomCardTask.GetCardList(source, CardType.MINION, race: Race.NAGA, controller: controller).ToArray();
            if (pool.Length == 0) return Array.Empty<Card>();
            return pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
        }

        // WW_404: The chosen Naga goes to hand; if a Naga was played while holding Oasis Outlaws, its Cost drops by (1).
        private static void OasisOutlawsPick(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen == null || chosen.Zone != controller.SetasideZone) return;
            var card = controller.SetasideZone.Remove(chosen);
            Generic.AddHandPhase.Invoke(controller, card);
            var query = game.HistoryFacts.Query;
            long since = query.LatestHandEntry(((IPlayable)source).Id)?.Sequence ?? 0;
            bool nagaPlayed = query.Plays().Any(f => f.ControllerId == controller.Id && f.Sequence > since &&
                f.Definition.ReadDefinition()?.IsRace(Race.NAGA) == true);
            if (nagaPlayed && card.Cost > 0) card.Cost = Math.Max(0, card.Cost - 1);
        }

        // WW_415: After a friendly Coin is played, get a random Legendary minion from another class and set its Cost to (1).
        private static void WishingWellCoin(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var candidates = RandomCardTask.GetCardList(source, CardType.MINION, rarity: Rarity.LEGENDARY, controller: controller)
                .Where(card => card.Class != CardClass.ROGUE && card.Class != CardClass.NEUTRAL && card.Class != CardClass.INVALID)
                .ToArray();
            if (candidates.Length == 0) return;
            if (candidates.Length > 1) game.OnRandomHappened(true);
            var card = candidates.Length == 1 ? candidates[0] : candidates[game.Random.Next(candidates.Length)];
            var generated = Entity.FromCard(controller, card);
            Generic.AddHandPhase.Invoke(controller, generated);
            generated.Cost = 1;
        }

        // WW_372: Battlecry — shuffle three T.N.T. (WW_372t) into the opponent's deck.
        private static void BoombossThogrun(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            for (int i = 0; i < 3; i++)
            {
                var tnt = Entity.FromCard(controller.Opponent, Cards.FromId("WW_372t"), new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.ShuffleIntoDeck(controller.Opponent, source, tnt, revealGenerated: true);
            }
        }

        // WW_372t: Casts When Drawn — destroy one random non-T.N.T. card in the drawer's hand, deck and board.
        private static void TntDetonate(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var victims = new List<IPlayable>();
            var hand = controller.HandZone.Where(c => c.Card.Id != "WW_372t" && !ReferenceEquals(c, source)).ToArray();
            if (hand.Length > 0) victims.Add(hand[game.Random.Next(hand.Length)]);
            var deck = controller.DeckZone.Where(c => c.Card.Id != "WW_372t").ToArray();
            if (deck.Length > 0) victims.Add(deck[game.Random.Next(deck.Length)]);
            var board = controller.BoardZone.Interactable.Where(m => !m.IsDead && !m.ToBeDestroyed).ToArray();
            if (board.Length > 0) victims.Add(board[game.Random.Next(board.Length)]);
            if (victims.Count > 0) game.OnRandomHappened(true);
            foreach (var victim in victims)
            {
                if (victim is Minion m && m.Zone == controller.BoardZone)
                    new DestroyTask(EntityType.TARGET).Process(game, controller, source, victim, stack);
                else if (victim.Zone == controller.HandZone || victim.Zone == controller.DeckZone)
                    new MoveToGraveYard(EntityType.TARGET, destroy: true).Process(game, controller, source, victim, stack);
            }
            // The draw pipeline does not death-process after a Casts When Drawn TopdeckTask; finish the board kill here.
            // The cast T.N.T. was moved to Setaside by the draw pipeline; a consumed Casts When Drawn spell belongs in the graveyard.
            if (source is IPlayable tnt && tnt.Zone == controller.SetasideZone)
            {
                controller.SetasideZone.Remove(tnt);
                controller.GraveyardZone.Add(tnt);
            }
            game.DeathProcessingAndAuraUpdate();
        }

        // DEEP_016: DEAL_DAMAGE — when this hero deals damage, freeze the damaged character.
        private static void QuartziteCrusherDamage(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var data = game.CurrentEventData;
            if (data == null || !ReferenceEquals(data.EventSource, controller.Hero)) return;
            if (!(data.EventTarget is ICharacter victim) || victim.IsDead || victim.ToBeDestroyed) return;
            if (victim is Minion vm && vm.Zone != vm.Controller.BoardZone) return;
            if (victim is Hero vh && (vh.Health <= 0 || vh.ToBeDestroyed)) return;
            ComplexTask.Freeze(EntityType.TARGET).Process(game, controller, source, victim, stack);
        }

        // DEEP_019: Choose a damaged minion — summon a copy for the location's controller that goes Dormant for one turn.
        private static void CrimsonExpanseSleep(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion victim) || victim.Damage <= 0 || victim.IsDead || victim.ToBeDestroyed || victim.Zone != victim.Controller.BoardZone) return;
            if (controller.BoardZone.IsFull) return;
            var copyStack = new TaskStack();
            new SummonCopyTask(EntityType.TARGET, addToStack: true).Process(game, controller, source, victim, copyStack);
            var copy = copyStack.Playables?.OfType<Minion>().FirstOrDefault(m => m.Zone == controller.BoardZone);
            if (copy != null) DormantRules.Make(copy, 1, "DEEP_019e", source);
        }

        // WW_425: Draw a different Arcane spell and mark it with WW_425e so it casts twice if played this turn.
        private static void StargazingDraw(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var me = (IPlayable)source;
            var drawn = new EffectContext(game, controller.Id, source.Id, stack: stack)
                .DrawWhere(x => x.Card.Type == CardType.SPELL && x.Card[GameTag.SPELL_SCHOOL] == 1 && !x.Card.IsSameCardAs(me.Card));
            if (drawn != null && drawn.Zone == controller.HandZone)
                RepeatRules.Mark(drawn, me, "WW_425e");
        }

        // WW_405: Deal 6 damage (plus Spell Damage) split among the lowest-Health enemies, one point at a time.
        private static void FanTheHammer(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int total = SpellDamageRules.Amount((IPlayable)source, 6);
            for (int hit = 0; hit < total; hit++)
            {
                if (game.State != State.RUNNING) break;
                var pool = new List<ICharacter>();
                foreach (var m in controller.Opponent.BoardZone.Interactable)
                    if (!m.IsDead && !m.ToBeDestroyed) pool.Add(m);
                var enemyHero = controller.Opponent.Hero;
                if (enemyHero != null && !enemyHero.ToBeDestroyed && enemyHero.Health > 0) pool.Add(enemyHero);
                if (pool.Count == 0) break;
                int minHealth = pool.Min(ch => ch.Health);
                var lowest = pool.Where(ch => ch.Health == minHealth).ToArray();
                if (lowest.Length > 1) game.OnRandomHappened(true);
                var victim = lowest[game.Random.Next(lowest.Length)];
                new DamageTask(1, EntityType.TARGET, spellDmg: false).Process(game, controller, source, victim, stack);
                game.DeathProcessingAndAuraUpdate();
            }
        }

        // WW_359: Battlecry — if the controller's hero has 20 or less Health, open the Badlands Jail location into play.
        private static void SheriffBarrelbrim(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.Hero.Health > 20 || controller.BoardZone.IsFull) return;
            var jail = (BoardObject)Entity.FromCard(controller, Cards.FromId("WW_359t"));
            Generic.PlayLocation(controller, game, jail, -1, automatic: true);
        }

        // WW_359t: Badlands Jail activation — make the chosen awake living minion go Dormant for 3 turns.
        private static void BadlandsJailSleep(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            // untouchable-ok: activation only makes an awake, living target minion Dormant (sleepers are already excluded).
            if (target is Minion victim && !victim.IsDead && !victim.ToBeDestroyed && !victim.IsDormant && victim.Zone == victim.Controller.BoardZone)
                DormantRules.Make(victim, 3, "BT_737e", source);
        }

        // ---------------------------------------------------------------- round 11 helpers

        // WW_810: one random Bonus Effect in BonusEffects.Pool order; each official WW_810tXe1 token carries +3/+3, its
        // keyword and the Deathrattle summoning the matching 3/3 token.
        private static readonly (string EnchantId, int Keyword, string BeastId)[] CamouflageVariants =
        {
            ("WW_810t2e1", (int)GameTag.TAUNT, "WW_810t2"),
            ("WW_810t4e1", (int)GameTag.WINDFURY, "WW_810t4"),
            ("WW_810t1e1", (int)GameTag.DIVINE_SHIELD, "WW_810t1"),
            ("WW_810t6e1", (int)GameTag.POISONOUS, "WW_810t6"),
            ("WW_810t5e1", 1211, "WW_810t5"),
            ("WW_810t3e1", (int)GameTag.RUSH, "WW_810t3"),
            ("WW_810t7e1", (int)GameTag.LIFESTEAL, "WW_810t7"),
            ("WW_810t8e1", (int)GameTag.REBORN, "WW_810t8")
        };

        private static void CamouflageMount(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.IsDead || minion.ToBeDestroyed || minion.Zone != minion.Controller.BoardZone) return;
            game.OnRandomHappened(true);
            var variant = CamouflageVariants[game.Random.Next(CamouflageVariants.Length)];
            Generic.AddEnchantmentBlock(game, Cards.FromId(variant.EnchantId), (IPlayable)source, minion);
            if (variant.Keyword == (int)GameTag.REBORN) minion[GameTag.HAS_BEEN_REBORN] = 0;
        }

        // WW_422: Secret — copy the just-played enemy card into the caster's hand and set its persistent Cost to (0).
        private static void AzeriteVeinCopy(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var played = (target as IPlayable) ?? game.CurrentEventData?.EventSource as IPlayable;
            if (played == null || played.Zone == null || played.Card.Type == CardType.INVALID) return;
            var copy = Generic.Copy(controller, (IPlayable)source, played, Zone.HAND);
            if (copy != null && copy.Zone == controller.HandZone) copy.Cost = 0;
        }

        // DEEP_032: Freeze the target minion and its living board neighbours; the controller's hero takes damage equal to
        // the number of affected minions that are Frozen.
        private static void Soulfreeze(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion victim)) return;
            // Interactive minions only: Soulfreeze skips untouchable permanents/sleepers when picking the victim's neighbours.
            var minions = victim.Controller.BoardZone.Interactable.ToArray();
            int idx = Array.IndexOf(minions, victim);
            if (idx < 0) return;
            var affected = new List<Minion> { victim };
            if (idx > 0) affected.Add(minions[idx - 1]);
            if (idx + 1 < minions.Length) affected.Add(minions[idx + 1]);
            foreach (var m in affected)
                if (!m.IsDead && !m.ToBeDestroyed && m.Zone == m.Controller.BoardZone)
                    ComplexTask.Freeze(EntityType.TARGET).Process(game, controller, source, m, stack);
            int frozen = affected.Count(m => m[GameTag.FROZEN] == 1);
            if (frozen > 0)
                new DamageTask(frozen, EntityType.TARGET, spellDmg: false).Process(game, controller, source, controller.Hero, stack);
        }

        // DEEP_003: Deal $1 damage to the target minion, then summon a random implemented minion of the target's Cost.
        private static void ShimmerShot(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion victim)) return;
            int cost = victim.Cost;
            new DamageTask(1, EntityType.TARGET, spellDmg: true).Process(game, controller, source, victim, stack);
            game.DeathProcessingAndAuraUpdate();
            if (controller.BoardZone.IsFull) return;
            var pool = RandomCardTask.GetCardList(source, CardType.MINION, controller: controller).Where(c => c.Cost == cost).ToArray();
            if (pool.Length == 0) return;
            if (pool.Length > 1) game.OnRandomHappened(true);
            var summon = (Minion)Entity.FromCard(controller, pool[game.Random.Next(pool.Length)], new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.SummonBlock(game, summon, -1, source);
        }

        // WW_091: Battlecry — get two Barrels of Sludge (WW_044t).
        private static void PopgarBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new AddCardTo("WW_044t", EntityType.HAND).Process(game, controller, source, target, stack);
            new AddCardTo("WW_044t", EntityType.HAND).Process(game, controller, source, target, stack);
        }

        // WW_091: CAST_SPELL — a friendly Fel spell being cast has Lifesteal for this resolution.
        private static void PopgarFelLifesteal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var spell = (target as IPlayable) ?? game.CurrentEventData?.EventSource as IPlayable;
            if (spell != null && spell.Card.Type == CardType.SPELL && spell.Card[GameTag.SPELL_SCHOOL] == 7)
                spell.HasLifeSteal = true;
        }

        // WW_379: Battlecry / repeated Battlecry — grant a random implemented collectible Quickdraw card and arm the watch.
        private static void FlintFirearmBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
            => GrantFlintQuickdraw(game, controller, source);

        private static void FlintFirearmRepeat(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
            => GrantFlintQuickdraw(game, controller, source);

        private static void GrantFlintQuickdraw(Game game, Controller controller, IEntity source)
        {
            if (!(source is Minion flint) || flint.Zone != controller.BoardZone || flint.IsDead || flint.ToBeDestroyed || controller.HandZone.IsFull) return;
            var pool = Cards.All.Where(c => c.Implemented && c.Collectible && c[(GameTag)QuickdrawRules.QuickdrawTagId] == 1 &&
                c.Type != CardType.INVALID && c.Type != CardType.ENCHANTMENT && c.Type != CardType.HERO && c.Type != CardType.HERO_POWER).ToArray();
            if (pool.Length == 0) return;
            if (pool.Length > 1) game.OnRandomHappened(true);
            var def = pool[game.Random.Next(pool.Length)];
            var granted = Entity.FromCard(controller, def, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.AddHandPhase.Invoke(controller, granted);
            flint[GameTag.TAG_SCRIPT_DATA_NUM_1] = granted.Id;
            flint[GameTag.TAG_SCRIPT_DATA_NUM_2] = game.Turn;
            if (flint.AppliedEnchantments?.Any(e => e.Card.Id == "WW_379e") != true)
                Generic.AddEnchantmentBlock(game, Cards.FromId("WW_379e"), flint, flint);
        }

        // WW_364: held trigger — a card from another class was played: reveal the true form (WW_364t) in the same hand slot.
        private static void VelarokReveal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable held) || held.Zone != controller.HandZone || held.Card.Id != "WW_364") return;
            HandProgressRules.TransformHeld(held, Cards.FromId("WW_364t"));
        }

        // WW_364t: Offers — three random implemented collectible class cards (minions, spells or weapons) of other classes.
        private static Card[] VelarokOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            var pool = Cards.All.Where(c => c.Implemented && c.Collectible &&
                (c.Type == CardType.MINION || c.Type == CardType.SPELL || c.Type == CardType.WEAPON) &&
                c.Class != CardClass.ROGUE && c.Class != CardClass.NEUTRAL && c.Class != CardClass.INVALID).ToArray();
            if (pool.Length == 0) return Array.Empty<Card>();
            return pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
        }

        // WW_364t: The discovered other-class card goes to hand with the official WW_364te "Costs (3) less" enchantment.
        private static void VelarokPick(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen == null || chosen.Zone != controller.SetasideZone) return;
            var card = controller.SetasideZone.Remove(chosen);
            Generic.AddHandPhase.Invoke(controller, card);
            Generic.AddEnchantmentBlock(game, Cards.FromId("WW_364te"), (IPlayable)source, card);
        }

        // DEEP_037: Highlander gate + offers — three random implemented Elemental minions (none when the deck had duplicates).
        private static Card[] MaruutOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            if (!controller.StartedWithoutDuplicates) return Array.Empty<Card>();
            var pool = RandomCardTask.GetCardList(source, CardType.MINION, race: Race.ELEMENTAL, controller: controller).ToArray();
            if (pool.Length == 0) return Array.Empty<Card>();
            return pool.Length <= 3 ? pool : DiscoverTask.GetChoices(new[] { pool }, 3, game.Random);
        }

        // DEEP_037: Summon the chosen Elemental and add the two other offered Elementals to the caster's hand.
        private static void MaruutPick(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen == null || chosen.Zone != controller.SetasideZone) return;
            var rejected = controller.SetasideZone.Where(p => !ReferenceEquals(p, chosen) && p.Card.Type == CardType.MINION &&
                p.Card.IsRace(Race.ELEMENTAL) && p[GameTag.CREATOR] == source.Id).ToArray();
            if (rejected.Length == 0)
                rejected = controller.SetasideZone.Where(p => !ReferenceEquals(p, chosen) && p.Card.Type == CardType.MINION &&
                    p.Card.IsRace(Race.ELEMENTAL)).ToArray();
            controller.SetasideZone.Remove(chosen);
            if (chosen is Minion summon && !controller.BoardZone.IsFull)
                Generic.SummonBlock(game, summon, -1, source);
            foreach (var other in rejected)
            {
                controller.SetasideZone.Remove(other);
                Generic.AddHandPhase.Invoke(controller, other);
            }
        }

        private static void Require(Card card, string id, CardType type, int cost, int atk, int health,
            CardClass cardClass, Rarity rarity)
        {
            if (card.Id != id || card.Type != type || card.Cost != cost || card.Class != cardClass ||
                card.Rarity != rarity || (int)card.Set != WildWest ||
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
                card.Rarity != Rarity.INVALID || (int)card.Set != WildWest || card.Collectible)
                throw new InvalidOperationException("Unexpected printed enchantment: " + id);
        }
    }
}
