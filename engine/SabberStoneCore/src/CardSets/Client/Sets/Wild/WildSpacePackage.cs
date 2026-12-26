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
    /// THE_GREAT_DARK_BEYOND (set 1935, SPACE) package: the remaining StarCraft mini-set Zerg/Protoss cards, the two
    /// faction hero cards, and the bounded GDB "The Great Dark Beyond" gaps. Registered by <see cref="WildModules"/>
    /// as Wild effect modules; every collectible is marked implemented and kept out of the frozen legacy random
    /// pools, and all printed tokens/enchantments are registered as non-collectible.
    ///
    /// Zerg / Protoss package:
    ///  - SC_003 Hive Queen (3-mana 2/5 Zerg): At the end of your turn, get a printed SC_003t Larva. Larva's own
    ///    TURN_START (HAND) trigger transforms it into a random collectible Zerg minion; the transformed card keeps the
    ///    printed SC_003te "Transforming Larva" held-form actor (TTN_741 Disguised K'thir precedent), so it transforms
    ///    again each turn while held and the actor expires when the card leaves hand.
    ///  - SC_004 Kerrigan, Queen of Blades (7-mana 30-Health 5-Armor multi-class Zerg hero): Battlecry summons two 2/5
    ///    Hive Queens (the printed SC_003 card itself) and deals 3 damage to all enemies. Hero power SC_004hp Ravage
    ///    (2 mana): three one-damage missiles plus one extra missile for every Zerg minion you control, each at a
    ///    random enemy (Erupting Volcano / Arcane Missiles split-damage recipe; not Spell Damage).
    ///  - SC_011 Creep Tumor (2-mana DH Zerg spell, objective identity 2311, QUEST_PROGRESS_TOTAL 3): timed objective
    ///    (ObjectiveRules, AV_661 Field of Strife precedent). Existing and later friendly Zerg minions receive the
    ///    printed SC_011e "On Creep" (+1 Attack and Rush); the objective expires at the end of the third owner turn
    ///    and removes only its own SC_011e attachments, so overlapping Creep Tumors expire independently.
    ///  - SC_751 Warp Gate (4-mana 3-Durability Protoss Location): activation attaches the printed SC_751e "Warp
    ///    Conduit" controller enchantment. CostRules discounts the next Protoss minion card in hand by (3) and spends
    ///    every pending SC_751e copy on that payment; the pending discount waits across turns.
    ///  - SC_754 Artanis (7-mana 30-Health 5-Armor multi-class Protoss hero): Battlecry summons two 3/4 Zealots with
    ///    Charge (the printed SC_751t already registered in WildSpaceBatch) and attaches two official SC_755e "(1)
    ///    less this game" controller enchantments to give Protoss minions "(2) less this game" (additive, hand/deck/
    ///    future draws). Hero power SC_754p Twin Blades (2 mana, targeted friendly minion): gives the minion and your
    ///    hero +1 Attack this turn (printed SC_754e) and Divine Shield.
    ///  - SC_757 Hallucination (1-mana Priest spell): summons a copy of a friendly Protoss minion (SummonCopyTask
    ///    copies the body and enchantments) and attaches the printed SC_757e "Takes double damage" enchantment to the
    ///    copy. All damage to a carrier of SC_757e is doubled through the shared WildEffectHooks.DamageToMinion chain.
    ///  - SC_759 Shield Battery (2-mana Mage spell): gains 6 Armor and attaches the printed SC_759e "Khalai Ingenuity"
    ///    controller enchantment; CostRules discounts the next Protoss spell card in hand by (2), spent on payment.
    ///
    /// Other SPACE gaps:
    ///  - GDB_841 Rangari Scout (1-mana 1/2 Hunter Draenei): Discover-completion listener (DiscoverRealRules.
    ///    RegisterCompletionListener, VaultBreaker precedent). After you Discover a card, get a copy of it; the copy
    ///    is queued after the current choice delivery so a full hand burns the copy instead of block
    ///    the Discovered card.
    ///  - GDB_843 Parallax Cannon (3-mana 2/3 Hunter weapon): AdaptiveEffect gives +2 Attack while its controller has
    ///    a completed Discover this turn (HistoryFacts.Query.Discoveries(ThisTurn)); Spellburst (shared
    ///    SpellburstRules.AfterSpell, works on an equipped weapon) attaches the printed GDB_843e2 "Immune this turn" to
    ///    your hero.
    ///  - GDB_846 Exarch Naielle (3-mana 3/4 Hunter Legendary Draenei): Battlecry replaces your hero power with the
    ///    printed GDB_846hp Tracking (1-mana Hunter hero power): Discover a card from your deck and draw it
    ///    (DiscoverThenContinueTask Deck -> Draw, suspendable recipe like Thrive in the Shadows).
    ///  - GDB_464 Gravity Lapse (0-mana Priest spell): every interactable minion on both boards has its Attack and
    ///    current Health set to the lower of the two; the printed GDB_464e "Low Gravity" (Attack) and GDB_464e2
    ///    "Intense Gravity" (Health) enchantments carry the reductions as script-tag stat modifiers. Attack is
    ///    reduced only when it is above the lower value; Health only when current Health is above it (so a damaged
    ///    minion is not overhealed by the spell).
    ///  - GDB_472 Talgath (3-mana 3/3 Rogue Legendary Demon): live aura doubles all damage to undamaged enemy
    ///    minions (WildEffectHooks.DamageToMinion chain, evaluated at damage time; a silenced/Dormant/dead Talgath
    ///    gives none). Combo: get a Backstab (CORE_CS2_072, the Core printing used by Valeera's Gift). The printed
    ///    GDB_472e "Talgath's Betrayal" aura enchantment is registered for completeness.
    ///  - GDB_304 Saruun (6-mana 7/6 Mage Legendary Elemental): Battlecry attaches the printed GDB_304e "Heat of
    ///    Saruun" (Fire Spell Damage +1) to every Elemental in your deck. SpellDamageRules.Bonus adds one per friendly
    ///    minion in play carrying GDB_304e, only to Fire-school spells.
    ///  - GDB_125 Healthstone (0-mana Warlock Epic Fel spell, Tradeable): restores Health equal to all damage your
    ///    hero has taken this turn (Hero.DamageTakenThisTurn; HealTask). Tradeable itself is the generic tag rule.
    ///  - GDB_128 Archimonde (6-mana 6/6 Warlock Legendary Demon): Battlecry summons one copy of every Demon you
    ///    played this game that didn't start in your deck, in play order, up to the board limit (HistoryFacts plays
    ///    with known origin; starting-deck Demons excluded).
    ///  - GDB_121 Foreboding Flame (2-mana 2/3 Warlock Common Elemental): Battlecry attaches the printed GDB_121e
    ///    "Burning Legion's Boon" controller enchantment; CostRules discounts Demon minion cards that didn't start in
    ///    your deck by (1) each attachment, wherever they are.
    ///  - GDB_451 Triangulate (2-mana Shaman Rare spell): discovers a spell currently in your deck other than
    ///    Triangulate itself (real deck spells, distinct definitions; genuine Discover marked through
    ///    DiscoverRealRules.PrepareDiscover) and shuffles three fresh copies of the chosen spell into your deck.
    ///  - GDB_127 K'ara, the Dark Star (3-mana 3/3 Warlock Legendary): Spellburst steals 2 Health from a random
    ///    enemy (victim loses up to its current Health through the printed GDB_127eb "Void Consumed" and K'ara gains
    ///    the same through GDB_127e2b "Consuming Void"; HealthLossRules steal rules). Shadow spells trigger the
    ///    effect without spending the Spellburst (SpellburstRules.AfterSpell keepKeyword predicate); any other spell
    ///    spends it as usual.
    ///
    /// Runtime proofs: tests/engine-proof/SpacePackageProof.cs (`--space-package-only`).
    /// </summary>
    internal static class WildSpacePackage
    {
        private const int Space = 1935;
        private const int ZergMultiClass = 8453;
        private const int ProtossMultiClass = 106;

        private const GameTag ZergTag = WildSpaceBatch.ZergTag;
        private const GameTag ProtossTag = WildSpaceBatch.ProtossTag;

        private const string HiveQueenId = "SC_003";
        private const string LarvaId = "SC_003t";
        private const string LarvaActorId = "SC_003te";
        private const string CreepTumorBuffId = "SC_011e";
        private const string HallucinationBuffId = "SC_757e";
        private const string TalgathId = "GDB_472";
        private const string TalgathAuraId = "GDB_472e";
        private const string FireHeatId = "GDB_304e";
        private const string ForebodingAuraId = "GDB_121e";
        private const string BackstabId = "CORE_CS2_072";

        private const int ShadowSchool = 6;
        private const int FireSchool = 2;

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

            // ================================================================ Zerg: Hive Queen / Larva / Kerrigan

            // [SC_003] Hive Queen - 3-mana 2/5 multi-class (DK/Hunter/Warlock/DH) Zerg Common:
            // At the end of your turn, get a Larva that transforms into random Zerg minions.
            Add(112834, "SC_003", card =>
            {
                RequireBody(card, "SC_003", "Hive Queen", CardType.MINION, 3, 2, 5, CardClass.INVALID, Rarity.COMMON, collectible: true);
                Require(card[ZergTag] == 1 && card[(GameTag)476] == ZergMultiClass && card[GameTag.TRIGGER_VISUAL] == 1
                    && card[GameTag.BATTLECRY] == 0 && card.Deathrattle == false, "SC_003", "Zerg end-of-turn body");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new AddCardTo(LarvaId, EntityType.HAND)
                    }
                };
            });

            // [SC_003t] Larva - 1-mana 1/1 multi-class Zerg token:
            // Each turn this is in your hand, transform it into a random Zerg minion. The original shape uses the
            // HAND TURN_START trigger; every transformed shape carries the SC_003te held-form actor (TTN_741 pattern).
            Add(113569, "SC_003t", card =>
            {
                RequireBody(card, "SC_003t", "Larva", CardType.MINION, 1, 1, 1, CardClass.INVALID, Rarity.INVALID, collectible: false);
                Require(card[ZergTag] == 1 && card[(GameTag)476] == ZergMultiClass && card[GameTag.BATTLECRY] == 0
                    && card[GameTag.TRIGGER_VISUAL] == 0, "SC_003t", "Zerg Larva token");
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        TriggerActivation = TriggerActivation.HAND,
                        SingleTask = new CustomTask(LarvaShift)
                    }
                };
            });

            // [SC_003te] Transforming Larva - printed held-form actor (defining enchantment 469 -> SC_003t):
            // "Transforming into random Zerg minions." Retained across the recurring transforms while the card stays in
            // hand and expired when it leaves hand (same lifecycle as TTN_741e Disguise Shift).
            Add(113571, "SC_003te", card =>
            {
                RequireEnchant(card, "SC_003te", CardClass.NEUTRAL, "Transforming Larva", "Transforming into random Zerg minions.");
                Require(card[(GameTag)469] == 113569, "SC_003te", "defining enchantment for SC_003t");
                card.CopyHandTrigger = true;
                card.ExpiresOnHandExit = true;
                card.Power = new Power
                {
                    RetainInHeldForm = true,
                    Trigger = new Trigger(TriggerType.TURN_START)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        TriggerActivation = TriggerActivation.PLAY,
                        SingleTask = new CustomTask(LarvaShift)
                    }
                };
            });

            // [SC_004] Kerrigan, Queen of Blades - 7-mana 30-Health 5-Armor multi-class Zerg Legendary hero:
            // Battlecry: Summon two 2/5 Hive Queens. Deal 3 damage to all enemies.
            Add(112846, "SC_004", card =>
            {
                RequireHero(card, "SC_004", "Kerrigan, Queen of Blades", 7, 30, 5, ZergMultiClass);
                Require(card[ZergTag] == 1 && card[GameTag.BATTLECRY] == 1 && card[GameTag.HERO_POWER] == 112847,
                    "SC_004", "Zerg Battlecry hero with the Ravage hero power");
                card.Power = new Power { PowerTask = new CustomTask(Kerrigan) };
            });
            // [SC_004hp] Ravage - 2-mana multi-class Zerg hero power:
            // Deal 3 damage randomly split among all enemies. (Improved by Zerg minions you control!)
            Add(112847, "SC_004hp", card =>
            {
                RequireHeroPower(card, "SC_004hp", "Ravage", 2, ZergMultiClass);
                card.Power = new Power { PowerTask = new CustomTask(Ravage) };
            });

            // ================================================================ Zerg: Creep Tumor (timed objective)

            // [SC_011] Creep Tumor - 2-mana Demon Hunter Common Zerg spell:
            // Your Zerg minions have +1 Attack and Rush. Lasts 3 turns.
            // Exported objective identity (2311) and three-turn clock (QUEST_PROGRESS_TOTAL 3) drive ObjectiveRules;
            // the printed SC_011e "On Creep" enchantment is attached to each friendly Zerg minion for the duration.
            Add(112869, "SC_011", card =>
            {
                RequireBody(card, "SC_011", "Creep Tumor", CardType.SPELL, 2, 0, 0, CardClass.DEMONHUNTER, Rarity.COMMON, collectible: true);
                Require(card[ZergTag] == 1 && card[GameTag.QUEST_PROGRESS_TOTAL] == 3 && card[(GameTag)2311] == 1
                    && card[GameTag.SPELL_SCHOOL] == 0, "SC_011", "Zerg three-turn objective spell");
                ObjectiveRules.Declare(card, 3, new CustomTask((g, c, s, t, stack) => { }), ownerEnd: true,
                    onInstall: AttachCreepTumor, onExpire: DetachCreepTumor);
                // Later friendly Zerg summons receive SC_011e while the objective is active; non-Zerg summons are skipped.
                card.Power.Trigger = new MultiTrigger(card.Power.Trigger, new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    OwnerCondition = new SelfCondition(p => p is Spell spell && ObjectiveRules.IsActive(spell)),
                    SingleTask = new CustomTask(OnCreepSummon)
                });
            });
            // [SC_011e] On Creep - "Creep Tumor grants +1 Attack and Rush."
            Add(112871, "SC_011e", card =>
            {
                RequireEnchant(card, "SC_011e", CardClass.DEMONHUNTER, "On Creep", "Creep Tumor grants +1 Attack and <b>Rush</b>.");
                // Rush is granted as an additive keyword count (not a SET): two overlapping Creep Tumors both hold Rush,
                // and removing one SC_011e leaves the other's Rush active. +1 Attack stacks additively as usual.
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), new Effect(GameTag.RUSH, EffectOperator.ADD, 1)) };
            });

            // ================================================================ Protoss: Warp Gate / Artanis / Hallucination / Shield Battery

            // [SC_751] Warp Gate - 4-mana 3-Durability multi-class (Druid/Mage/Priest/Rogue) Protoss Common Location:
            // Your next Protoss minion costs (3) less. Each activation attaches one printed SC_751e controller attachment.
            Add(113164, "SC_751", card =>
            {
                RequireBody(card, "SC_751", "Warp Gate", CardType.LOCATION, 4, 0, 3, CardClass.INVALID, Rarity.COMMON, collectible: true);
                Require(card[ProtossTag] == 1 && card[(GameTag)476] == ProtossMultiClass && card[GameTag.BATTLECRY] == 0,
                    "SC_751", "Protoss Location");
                card.Power = new Power
                {
                    LocationActivation = new LocationActivation
                    {
                        Target = LocationTargetKind.None,
                        Task = ComplexTask.Create(
                            new CustomTask(WarpGateActivate),
                            new SetGameTagTask(GameTag.LOCATION_ACTION_COOLDOWN, 1, EntityType.SOURCE))
                    }
                };
            });
            // [SC_751e] Warp Conduit - "Your next Protoss minion costs (3) less." (controller-scoped, waits across turns).
            Add(118200, "SC_751e", card =>
            {
                RequireEnchant(card, "SC_751e", CardClass.NEUTRAL, "Warp Conduit", "Your next Protoss minion costs (3) less.");
                card.Power = new Power { RetainEnchantmentActor = true };
            });

            // [SC_754] Artanis - 7-mana 30-Health 5-Armor multi-class Protoss Legendary hero:
            // Battlecry: Summon two 3/4 Zealots with Charge. Your Protoss minions cost (2) less this game.
            Add(113171, "SC_754", card =>
            {
                RequireHero(card, "SC_754", "Artanis", 7, 30, 5, ProtossMultiClass);
                Require(card[ProtossTag] == 1 && card[GameTag.BATTLECRY] == 1 && card[GameTag.HERO_POWER] == 113172,
                    "SC_754", "Protoss Battlecry hero with the Twin Blades hero power");
                card.Power = new Power { PowerTask = new CustomTask(Artanis) };
            });
            // [SC_754p] Twin Blades - 2-mana multi-class Protoss hero power:
            // Give a friendly minion and your hero +1 Attack this turn and Divine Shield.
            Add(113172, "SC_754p", card =>
            {
                RequireHeroPower(card, "SC_754p", "Twin Blades", 2, ProtossMultiClass);
                Require(card[(GameTag)194] == 0, "SC_754p", "hero power does not print Divine Shield");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                card.Power = new Power { PowerTask = new CustomTask(TwinBlades) };
            });
            // [SC_754e] Twin Blades - "Increased Attack this turn." (+1 Attack, one-turn effect).
            Add(113734, "SC_754e", card =>
            {
                RequireEnchant(card, "SC_754e", CardClass.NEUTRAL, "Twin Blades", "Increased Attack this turn.");
                // The printed $a1 value is script tag 2 = 1; the +1 Attack itself is applied by this script as a one-turn effect.
                Require(card[GameTag.TAG_ONE_TURN_EFFECT] == 1 && card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "SC_754e", "one-turn +1 Attack");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) { IsOneTurnEffect = true } };
            });

            // [SC_757] Hallucination - 1-mana Priest Rare spell:
            // Summon a copy of a friendly Protoss minion. It takes double damage.
            Add(113176, "SC_757", card =>
            {
                RequireBody(card, "SC_757", "Hallucination", CardType.SPELL, 1, 0, 0, CardClass.PRIEST, Rarity.RARE, collectible: true);
                Require(card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.DISCOVER] == 0, "SC_757", "Hallucination spell");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
                });
                // Like ETC_320 Spotlight: without a friendly Protoss minion the spell has no legal target and cannot be cast.
                card.TargetingAvailabilityPredicate = (c, _) => HasFriendlyProtoss(c);
                card.PlayAvailabilityPredicate = (c, _) => HasFriendlyProtoss(c);
                card.SourceTargetingPredicate = (source, target) => target is Minion m && m.Controller == source.Controller
                    && m.Card[ProtossTag] == 1;
                card.Power = new Power { PowerTask = ComplexTask.Create(
                    new SummonCopyTask(EntityType.TARGET, addToStack: true),
                    new CustomTask(MarkHallucinationCopy)) };
            });
            // [SC_757e] Hallucination - "Takes double damage." WildSpacePackage.ModifyDamageToMinion reads this attachment.
            Add(113737, "SC_757e", card =>
            {
                RequireEnchant(card, "SC_757e", CardClass.PRIEST, "Hallucination", "Takes double damage.");
                card.Power = new Power { RetainEnchantmentActor = true };
            });

            // [SC_759] Shield Battery - 2-mana Mage Common Protoss spell:
            // Gain 6 Armor. Your next Protoss spell costs (2) less.
            Add(113178, "SC_759", card =>
            {
                RequireBody(card, "SC_759", "Shield Battery", CardType.SPELL, 2, 0, 0, CardClass.MAGE, Rarity.COMMON, collectible: true);
                Require(card[ProtossTag] == 1 && card[GameTag.SPELL_SCHOOL] == 0, "SC_759", "Protoss spell");
                card.Power = new Power { PowerTask = new CustomTask(ShieldBattery) };
            });
            // [SC_759e] Khalai Ingenuity - "Your next Protoss spell costs (2) less." (controller-scoped, waits across turns).
            Add(118216, "SC_759e", card =>
            {
                RequireEnchant(card, "SC_759e", CardClass.NEUTRAL, "Khalai Ingenuity", "Your next Protoss spell costs (2) less.");
                card.Power = new Power { RetainEnchantmentActor = true };
            });

            // ================================================================ Discover: Rangari Scout / Parallax Cannon / Exarch Naielle / Triangulate

            // [GDB_841] Rangari Scout - 1-mana 1/2 Hunter Common Draenei:
            // After you Discover a card, get a copy of it.
            Add(110869, "GDB_841", card =>
            {
                RequireBody(card, "GDB_841", "Rangari Scout", CardType.MINION, 1, 1, 2, CardClass.HUNTER, Rarity.COMMON, collectible: true);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.BATTLECRY] == 0,
                    "GDB_841", "Draenei Discover listener body");
                // Invoked only by semantic Discover completion (Choose.ChoicePick / DiscoverThenContinueTask.Resolve).
                DiscoverRealRules.RegisterCompletionListener(card);
                card.Power = new Power { PowerTask = new CustomTask(RangariScout) };
            });

            // [GDB_843] Parallax Cannon - 3-mana 2/3 Hunter Epic weapon:
            // Has +2 Attack if you've Discovered this turn. Spellburst: Your hero is Immune this turn.
            Add(111068, "GDB_843", card =>
            {
                RequireBody(card, "GDB_843", "Parallax Cannon", CardType.WEAPON, 3, 2, 3, CardClass.HUNTER, Rarity.EPIC, collectible: true);
                Require(card[GameTag.SPELLBURST] == 1 && card[GameTag.TRIGGER_VISUAL] == 0, "GDB_843", "Spellburst weapon");
                card.ConsumesHistory = true;
                card.Power = new Power
                {
                    // applyAttackToWeapon: the bonus is the equipped weapon's Attack (which the hero then uses),
                    // not a separate hero aura.
                    Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD, p => DiscoveredThisTurn(p.Controller) ? 2 : 0,
                        applyAttackToWeapon: true),
                    Trigger = SpellburstRules.AfterSpell(new AddEnchantmentTask("GDB_843e2", EntityType.HERO))
                };
            });
            // [GDB_843e2] Angular Immunity - "Immune this turn." One-turn effect attached to the controller's hero.
            Add(116252, "GDB_843e2", card =>
            {
                RequireEnchant(card, "GDB_843e2", CardClass.HUNTER, "Angular Immunity", "<b>Immune</b> this turn.");
                Require(card[GameTag.TAG_ONE_TURN_EFFECT] == 1, "GDB_843e2", "one-turn effect");
                card.Power = new Power { Enchant = new Enchant(Effects.Immune) { IsOneTurnEffect = true } };
            });

            // [GDB_846] Exarch Naielle - 3-mana 3/4 Hunter Legendary Draenei:
            // Battlecry: Replace your hero power with Tracking (Discover a card from your deck).
            Add(111074, "GDB_846", card =>
            {
                RequireBody(card, "GDB_846", "Exarch Naielle", CardType.MINION, 3, 3, 4, CardClass.HUNTER, Rarity.LEGENDARY, collectible: true);
                Require(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1 && card[GameTag.TRIGGER_VISUAL] == 0,
                    "GDB_846", "Draenei Battlecry body");
                card.Power = new Power { PowerTask = new ReplaceHeroPower(Cards.FromId("GDB_846hp")) };
            });
            // [GDB_846hp] Tracking - 1-mana Hunter hero power: Discover a card from your deck (and draw it).
            Add(114016, "GDB_846hp", card =>
            {
                Require(card.Id == "GDB_846hp" && card.Type == CardType.HERO_POWER && card.Cost == 1 && card.Class == CardClass.HUNTER
                    && card.Rarity == Rarity.INVALID && (int)card.Set == Space && !card.Collectible && card[GameTag.DISCOVER] == 1
                    && card[GameTag.HERO_POWER] == 0, "GDB_846hp", "Tracking hero power");
                // Bound deck Discover: the chosen physical card is drawn; the other offers stay in the deck. Suspendable
                // StateTaskList recipe so the choice resumes the hero power through the standard resolution scheduler.
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/GDB_846hp/v1",
                        new DiscoverThenContinueTask(DiscoverEntitySource.Deck, DiscoverEntityAction.Draw))
                };
            });

            // [GDB_451] Triangulate - 2-mana Shaman Rare spell:
            // Discover a different spell from your deck. Shuffle 3 copies of it into your deck.
            Add(110968, "GDB_451", card =>
            {
                RequireBody(card, "GDB_451", "Triangulate", CardType.SPELL, 2, 0, 0, CardClass.SHAMAN, Rarity.RARE, collectible: true);
                Require(card[GameTag.DISCOVER] == 1 && card[GameTag.SPELL_SCHOOL] == 0, "GDB_451", "Discover spell");
                card.Power = new Power
                {
                    PowerTask = StateTaskList.Suspendable("wild/GDB_451/v1",
                        new DiscoverThenContinueTask(TriangulateOffers, DiscoverRealRules.PrepareDiscover),
                        new CustomTask(ShuffleTriangulateCopies))
                };
            });

            // ================================================================ Gravity Lapse / Talgath

            // [GDB_464] Gravity Lapse - 0-mana Priest Epic spell:
            // Set EVERY minion's Attack and Health to the lower of the two.
            Add(111424, "GDB_464", card =>
            {
                RequireBody(card, "GDB_464", "Gravity Lapse", CardType.SPELL, 0, 0, 0, CardClass.PRIEST, Rarity.EPIC, collectible: true);
                Require(card[GameTag.SPELL_SCHOOL] == 0 && card[GameTag.DISCOVER] == 0, "GDB_464", "Gravity Lapse spell");
                card.Power = new Power { PowerTask = new CustomTask(GravityLapse) };
            });
            // [GDB_464e] Low Gravity - "Attack reduced." Script-tagged Attack modifier.
            Add(111665, "GDB_464e", card =>
            {
                RequireEnchant(card, "GDB_464e", CardClass.PRIEST, "Low Gravity", "Attack reduced.");
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true } };
            });
            // [GDB_464e2] Intense Gravity - "Health reduced." Script-tagged Health modifier.
            Add(114563, "GDB_464e2", card =>
            {
                RequireEnchant(card, "GDB_464e2", CardClass.PRIEST, "Intense Gravity", "Health reduced.");
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(0)) { UseScriptTag = true } };
            });

            // [GDB_472] Talgath - 3-mana 3/3 Rogue Legendary Demon:
            // Undamaged enemy minions take double damage. Combo: Get a Backstab.
            Add(111925, "GDB_472", card =>
            {
                RequireBody(card, "GDB_472", "Talgath", CardType.MINION, 3, 3, 3, CardClass.ROGUE, Rarity.LEGENDARY, collectible: true);
                Require(card.IsRace(Race.DEMON) && card[GameTag.COMBO] == 1 && card[GameTag.AURA] == 1 && card[GameTag.BATTLECRY] == 0,
                    "GDB_472", "Combo aura Demon body");
                // Combo only: ComboTask replaces PowerTask when another card was played this turn.
                card.Power = new Power { ComboTask = new AddCardTo(BackstabId, EntityType.HAND) };
            });
            // [GDB_472e] Talgath's Betrayal - printed aura enchantment "Undamaged enemy minions take double damage."
            // Registered so the official effect actor exists; the live aura is read from Talgath's board presence in
            // ModifyDamageToMinion (silence/Dormant/death end it without any stale attachment).
            Add(111923, TalgathAuraId, card =>
            {
                RequireEnchant(card, "GDB_472e", CardClass.NEUTRAL, "Talgath's Betrayal", "Undamaged enemy minions take double damage.");
                card.Power = new Power { RetainEnchantmentActor = true };
            });

            // ================================================================ Saruun (Fire Spell Damage)

            // [GDB_304] Saruun - 6-mana 7/6 Mage Legendary Elemental:
            // Battlecry: Give all Elementals in your deck "Fire Spell Damage +1".
            Add(111938, "GDB_304", card =>
            {
                RequireBody(card, "GDB_304", "Saruun", CardType.MINION, 6, 7, 6, CardClass.MAGE, Rarity.LEGENDARY, collectible: true);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1 && card[GameTag.TRIGGER_VISUAL] == 0,
                    "GDB_304", "Elemental Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(Saruun) };
            });
            // [GDB_304e] Heat of Saruun - "<b>Fire Spell Damage +1</b>." Attached to Elementals in deck by GDB_304;
            // FireSpellDamageBonus counts the attachments on friendly minions in play.
            Add(114356, "GDB_304e", card =>
            {
                RequireEnchant(card, "GDB_304e", CardClass.MAGE, "Heat of Saruun", "<b>Fire Spell Damage +1</b>.");
                card.Power = new Power { RetainEnchantmentActor = true };
            });

            // ================================================================ Warlock: Healthstone / Archimonde / Foreboding Flame / K'ara

            // [GDB_125] Healthstone - 0-mana Warlock Epic Fel spell with Tradeable:
            // Restore all damage your hero has taken this turn.
            Add(111177, "GDB_125", card =>
            {
                RequireBody(card, "GDB_125", "Healthstone", CardType.SPELL, 0, 0, 0, CardClass.WARLOCK, Rarity.EPIC, collectible: true);
                Require(card[GameTag.TRADEABLE] == 1 && card[GameTag.SPELL_SCHOOL] == 7 && card[GameTag.DISCOVER] == 0,
                    "GDB_125", "Tradeable Fel spell");
                card.Power = new Power { PowerTask = new CustomTask(Healthstone) };
            });

            // [GDB_128] Archimonde - 6-mana 6/6 Warlock Legendary Demon:
            // Battlecry: Summon every Demon you played this game that didn't start in your deck.
            Add(111301, "GDB_128", card =>
            {
                RequireBody(card, "GDB_128", "Archimonde", CardType.MINION, 6, 6, 6, CardClass.WARLOCK, Rarity.LEGENDARY, collectible: true);
                Require(card.IsRace(Race.DEMON) && card[GameTag.BATTLECRY] == 1 && card[GameTag.TRIGGER_VISUAL] == 0,
                    "GDB_128", "Demon Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(Archimonde) };
            });

            // [GDB_121] Foreboding Flame - 2-mana 2/3 Warlock Common Elemental:
            // Battlecry: Demons that didn't start in your deck cost (1) less this game.
            Add(111133, "GDB_121", card =>
            {
                RequireBody(card, "GDB_121", "Foreboding Flame", CardType.MINION, 2, 2, 3, CardClass.WARLOCK, Rarity.COMMON, collectible: true);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1 && card[GameTag.TRIGGER_VISUAL] == 0,
                    "GDB_121", "Elemental Battlecry body");
                card.Power = new Power { PowerTask = new CustomTask(ForebodingFlame) };
            });
            // [GDB_121e] Burning Legion's Boon - "Demons that didn't start in your deck cost (1) less this game."
            Add(114222, "GDB_121e", card =>
            {
                RequireEnchant(card, "GDB_121e", CardClass.WARLOCK, "Burning Legion's Boon",
                    "Demons that didn't start in your deck cost (1) less this game.");
                card.Power = new Power { RetainEnchantmentActor = true };
            });

            // [GDB_127] K'ara, the Dark Star - 3-mana 3/3 Warlock Legendary:
            // Spellburst: Steal 2 Health from a random enemy. (Shadow spells don't remove this Spellburst.)
            Add(111179, "GDB_127", card =>
            {
                RequireBody(card, "GDB_127", "K'ara, the Dark Star", CardType.MINION, 3, 3, 3, CardClass.WARLOCK, Rarity.LEGENDARY, collectible: true);
                Require(card[GameTag.SPELLBURST] == 1 && card[GameTag.BATTLECRY] == 0 && card[GameTag.TRIGGER_VISUAL] == 0,
                    "GDB_127", "Spellburst body");
                // Shadow spells trigger the steal but keep the Spellburst; any other spell spends it.
                card.Power = new Power
                {
                    Trigger = SpellburstRules.AfterSpell(new CustomTask(KaraSteal),
                        keepKeyword: cast => cast.Card[GameTag.SPELL_SCHOOL] == ShadowSchool)
                };
            });
            // [GDB_127eb] Void Consumed - "Reduced Health." Victim's Health enchantment (script-tagged SUB).
            Add(114252, "GDB_127eb", card =>
            {
                RequireEnchant(card, "GDB_127eb", CardClass.WARLOCK, "Void Consumed", "Reduced Health.");
                // SUB with the script tag: the victim's maximum and current Health fall by the stolen amount (no damage).
                card.Power = new Power { Enchant = new Enchant(Health.Effect(EffectOperator.SUB, 0)) { UseScriptTag = true } };
            });
            // [GDB_127e2b] Consuming Void - "Increased Health." K'ara's gain (script-tagged ADD).
            Add(114250, "GDB_127e2b", card =>
            {
                RequireEnchant(card, "GDB_127e2b", CardClass.WARLOCK, "Consuming Void", "Increased Health.");
                card.Power = new Power { Enchant = new Enchant(Effects.Health_N(0)) { UseScriptTag = true } };
            });
        }

        // ================================================================ registration helpers

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        private static void RequireBody(Card card, string id, string name, CardType type, int cost, int atk, int health,
            CardClass cardClass, Rarity rarity, bool collectible)
        {
            if (card.Id != id || card.Type != type || card.Name != name || card.Cost != cost || card.ATK != atk ||
                card.Health != health || card.Class != cardClass || card.Rarity != rarity || (int)card.Set != Space ||
                card.Collectible != collectible)
                throw new InvalidOperationException("Unexpected printed card: " + id);
        }

        private static void RequireEnchant(Card card, string id, CardClass cardClass, string name, string text)
        {
            if (card.Id != id || card.Type != CardType.ENCHANTMENT || card.Class != cardClass || card.Name != name ||
                card.Rarity != Rarity.INVALID || (int)card.Set != Space || card.Collectible || card.Text != text)
                throw new InvalidOperationException("Unexpected printed enchantment: " + id);
        }

        private static void RequireHero(Card card, string id, string name, int cost, int health, int armor, int multiClass)
        {
            if (card.Id != id || card.Type != CardType.HERO || card.Name != name || card.Cost != cost || card.Health != health ||
                card[GameTag.ARMOR] != armor || card.Class != CardClass.INVALID || card.Rarity != Rarity.LEGENDARY ||
                (int)card.Set != Space || !card.Collectible || card[(GameTag)476] != multiClass || card[GameTag.BATTLECRY] != 1)
                throw new InvalidOperationException("Unexpected printed hero card: " + id);
        }

        private static void RequireHeroPower(Card card, string id, string name, int cost, int multiClass)
        {
            if (card.Id != id || card.Type != CardType.HERO_POWER || card.Name != name || card.Cost != cost ||
                card.Rarity != Rarity.INVALID || (int)card.Set != Space || card.Collectible ||
                card.Class != CardClass.INVALID || card[(GameTag)476] != multiClass)
                throw new InvalidOperationException("Unexpected printed hero power: " + id);
        }

        // ================================================================ Zerg scripts

        // SC_003t / SC_003te: transform a held Larva (or its recurring held form) into a random collectible Zerg
        // minion. The pool is every implemented, constructed-legal collectible Zerg minion card: SC_002 Infestor,
        // SC_003 Hive Queen, SC_008 Hydralisk, SC_009 Lurker, SC_010 Zergling, SC_012 Roach, SC_018 Viper,
        // SC_022 Mutalisk and SC_023 Broodling. Non-collectible tokens (SC_003t Larva itself, SC_006 Ultralisk) and
        // Zerg spells/locations/heroes never appear.
        private static readonly string[] ZergMinionPool = { "SC_002", "SC_003", "SC_008", "SC_009", "SC_010", "SC_012", "SC_018", "SC_022", "SC_023" };

        private static Card[] ZergMinionChoices()
        {
            return ZergMinionPool.Select(Cards.FromId)
                .Where(card => card != null && card.Type == CardType.MINION && card.Collectible && card.Implemented
                    && card[ZergTag] == 1 && WildCatalog.IsConstructed(card.Id))
                .ToArray();
        }

        private static void LarvaShift(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var recurrence = source as Enchantment;
            var card = (recurrence == null ? source : recurrence.Target) as IPlayable;
            if (card == null || card.Zone != controller.HandZone) return;
            if (recurrence == null && card.AppliedEnchantments?.Any(e => e.Card.IsSameCardAs(Cards.FromId(LarvaActorId))) == true) return;
            Card[] pool = ZergMinionChoices();
            if (pool.Length == 0) return;
            Card pick = pool.Length == 1 ? pool[0] : pool[game.Random.Next(pool.Length)];
            if (pool.Length > 1) game.OnRandomHappened(true);
            IPlayable changed = HandProgressRules.TransformHeld(card, pick, recurrence);
            if (changed == null) return;
            if (recurrence == null) HandProgressRules.EnrollHeldForm(changed, LarvaActorId);
        }

        // SC_004 Kerrigan Battlecry: summon two 2/5 Hive Queens (SC_003), then deal 3 damage to all enemies. The Hive
        // Queens are the collectible card itself (the pinned 31.6 patch text calls the token "Hive Queens"); their own
        // end-of-turn trigger works normally.
        private static void Kerrigan(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new SummonTask(HiveQueenId, 2).Process(game, controller, source, target, stack ?? new TaskStack());
            new DamageTask(3, EntityType.ENEMIES).Process(game, controller, source, target, stack ?? new TaskStack());
        }

        // SC_004hp Ravage: 3 one-damage missiles plus one per Zerg minion you control (tag 3457 on the board), each
        // hitting a random enemy character. Same one-at-a-time recipe as Arcane Missiles / Erupting Volcano; spellDmg is
        // false (hero powers never benefit from Spell Damage).
        private static void Ravage(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int zerg = 0;
            foreach (var m in controller.BoardZone.Interactable)
                if (m.Card[ZergTag] == 1 && !m.IsDead && !m.ToBeDestroyed) zerg++;
            int shots = 3 + zerg;
            var shot = ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1);
            for (int i = 0; i < shots; i++)
                shot.Process(game, controller, source, null, new TaskStack());
        }

        // SC_011: attach the printed SC_011e (+1 Attack and Rush) to every friendly Zerg minion currently in play.
        private static void AttachCreepTumor(Spell spell)
        {
            foreach (var m in spell.Controller.BoardZone.Interactable.ToArray())
                AttachCreepBuff(spell, m);
        }

        // SC_011 expiry: remove only the attachments created by this objective actor, so a second overlapping Creep
        // Tumor keeps its own SC_011e copies.
        private static void DetachCreepTumor(Spell spell)
        {
            if (spell.Controller?.BoardZone == null) return;
            foreach (var m in spell.Controller.BoardZone.Interactable.ToArray())
            {
                if (m.AppliedEnchantments == null) continue;
                foreach (var e in m.AppliedEnchantments.Where(e => e.Card.IsSameCardAs(Cards.FromId(CreepTumorBuffId)) && ReferenceEquals(e.Creator, spell)).ToArray())
                    RemoveEnchantmentTask.Task.Process(spell.Game, spell.Controller, e, null, new TaskStack());
            }
        }

        // SC_011 AFTER_SUMMON: later friendly Zerg summons get the same SC_011e attachment while the objective is active.
        private static void OnCreepSummon(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Spell spell) || !ObjectiveRules.IsActive(spell)) return;
            var minion = target as Minion ?? game.CurrentEventData?.EventTarget as Minion;
            if (minion == null || minion.Controller != controller || minion.Zone != controller.BoardZone || minion.IsDead) return;
            AttachCreepBuff(spell, minion);
        }

        private static void AttachCreepBuff(Spell spell, Minion minion)
        {
            if (minion == null || minion.IsDead || minion.Controller != spell.Controller || minion.Zone != spell.Controller.BoardZone
                || minion.Card[ZergTag] != 1) return;
            Generic.AddEnchantmentBlock(spell.Game, Cards.FromId(CreepTumorBuffId), spell, minion);
        }

        // ================================================================ Protoss scripts

        // SC_751 activation: "Your next Protoss minion costs (3) less." One printed SC_751e controller attachment per
        // activation; CostRules spends them on the next Protoss minion card paid from hand and leaves them pending otherwise.
        private static void WarpGateActivate(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is BoardObject location) || location.Controller != controller || location.Zone != controller.BoardZone) return;
            CostRules.GrantProtossNextMinionDiscount(location);
        }

        // SC_754 Artanis Battlecry: summon two 3/4 Zealots with Charge (printed SC_751t, owned by WildSpaceBatch) and
        // give your Protoss minions "(2) less this game" through two official SC_755e controller attachments.
        private static void Artanis(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new SummonTask("SC_751t", 2).Process(game, controller, source, target, stack ?? new TaskStack());
            CostRules.GrantProtossMinionDiscount(source as IPlayable ?? controller.Hero, 2);
        }

        // SC_754p Twin Blades: targeted friendly minion. Both the minion and your hero get the printed SC_754e
        // (+1 Attack this turn, one-turn effect) and Divine Shield. The hero's +1 Attack lasts until end of turn.
        private static void TwinBlades(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.Controller != controller || minion.Zone != controller.BoardZone
                || minion.IsDead || minion.ToBeDestroyed || minion.Untouchable) return;
            IPlayable creator = source as IPlayable ?? minion;
            Card twinBlades = Cards.FromId("SC_754e");
            Generic.AddEnchantmentBlock(game, twinBlades, creator, minion);
            Generic.AddEnchantmentBlock(game, twinBlades, creator, controller.Hero);
            minion.HasDivineShield = true;
            controller.Hero.HasDivineShield = true;
        }

        private static bool HasFriendlyProtoss(Controller controller) =>
            controller?.BoardZone != null && controller.BoardZone.AnyInteractable(m => m.Card[ProtossTag] == 1);

        // SC_757: after SummonCopyTask adds the copy to the stack, attach the printed SC_757e "Takes double damage" to it.
        private static void MarkHallucinationCopy(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (stack?.Playables == null || stack.Playables.Count == 0) return;
            Card hallucination = Cards.FromId(HallucinationBuffId);
            foreach (var summoned in stack.Playables.OfType<Minion>().ToArray())
            {
                if (summoned.Zone != controller.BoardZone || summoned.IsDead || summoned.ToBeDestroyed) continue;
                // A copy that already takes double damage from an earlier Hallucination gains another doubling.
                Generic.AddEnchantmentBlock(game, hallucination, source as IPlayable ?? summoned, summoned);
            }
        }

        // SC_759 Shield Battery: gain 6 Armor, then attach the printed SC_759e "(2) less" controller attachment for the
        // next Protoss spell in hand. The discount waits across turns; CostRules spends it at payment.
        private static void ShieldBattery(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new ArmorTask(6).Process(game, controller, source, target, stack ?? new TaskStack());
            if (source is IPlayable playable) CostRules.GrantProtossNextSpellDiscount(playable);
        }

        // ================================================================ Discover / weapon / hero power scripts

        // GDB_841 Rangari Scout: "After you Discover a card, get a copy of it." Completion listeners are invoked with the
        // chosen offer (possibly a proxy before delivery), so queue the copy behind the current choice resolution: the
        // Discovered card enters hand (or resolves) first, and a full hand then burns the copy rather than the choice.
        private static void RangariScout(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target?.Card == null) return;
            Card discovered = target.Card;
            game.TaskQueue.Enqueue(new CustomTask((g, c, s, t, st) => GiveCopy(g, c, s, discovered)), controller, source, null);
        }

        private static void GiveCopy(Game game, Controller controller, IEntity source, Card definition)
        {
            if (definition == null || controller.HandZone.IsFull) return;
            var copy = Entity.FromCard(controller, definition, new EntityData { [GameTag.DISPLAYED_CREATOR] = source?.Id ?? 0 });
            Generic.AddHandPhase.Invoke(controller, copy);
        }

        private static bool DiscoveredThisTurn(Controller controller)
        {
            if (controller?.Game?.HistoryFacts == null) return false;
            var query = controller.Game.HistoryFacts.Query;
            return query.Discoveries(query.ThisTurn).Any(f => f.ControllerId == controller.Id);
        }

        // GDB_125 Healthstone: restore Health equal to the damage the controller's hero has taken this turn. The engine's
        // Hero.DamageTakenThisTurn ledger accumulates only Health damage actually taken (after Armor) and resets at the
        // start of its owner's turn; HealTask caps the restore at the hero's maximum Health.
        private static void Healthstone(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int taken = controller.Hero.DamageTakenThisTurn;
            if (taken <= 0) return;
            new HealTask(taken, EntityType.HERO).Process(game, controller, source, target, stack ?? new TaskStack());
        }

        // ================================================================ Gravity Lapse / Talgath / Saruun / Archimonde

        // GDB_464 Gravity Lapse: for every interactable minion on both sides, lower = min(current Attack, current Health);
        // reduce Attack to lower when above it (GDB_464e) and current/maximum Health to lower when above it (GDB_464e2).
        // Stats are read before any enchantment is applied. A 0/low stat that reaches 0 Health dies in the next death
        // phase; a damaged minion whose current Health is already the lower value is not overhealed.
        private static void GravityLapse(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Card lowGravity = Cards.FromId("GDB_464e");
            Card intenseGravity = Cards.FromId("GDB_464e2");
            var creator = source as IPlayable ?? controller.Hero;
            var minions = controller.BoardZone.Interactable.Concat(controller.Opponent.BoardZone.Interactable)
                .Where(m => !m.IsDead && !m.ToBeDestroyed && !m.Untouchable).ToArray();
            foreach (var m in minions)
            {
                int attack = m.AttackDamage;
                int health = m.Health;
                int lower = Math.Min(attack, health);
                if (lower < 0) lower = 0;
                if (attack > lower) Generic.AddEnchantmentBlock(game, lowGravity, creator, m, lower - attack);
                if (health > lower) Generic.AddEnchantmentBlock(game, intenseGravity, creator, m, lower - health);
                // A -Health enchantment is not damage: a minion whose Health is reduced to 0 (e.g. a 0-Attack minion
                // whose lower stat is 0) keeps Damage 0, so mark it for the next death phase explicitly.
                HealthLossRules.MarkIfDepleted(m);
            }
        }

        // GDB_304 Saruun: attach the printed GDB_304e "Fire Spell Damage +1" to every Elemental in the controller's deck.
        private static void Saruun(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var creator = source as IPlayable;
            if (creator == null) return;
            Card heat = Cards.FromId(FireHeatId);
            foreach (var minion in controller.DeckZone.OfType<Minion>().Where(m => m.IsRace(Race.ELEMENTAL) && !m.ToBeDestroyed).ToArray())
                Generic.AddEnchantmentBlock(game, heat, creator, minion);
        }

        // GDB_128 Archimonde: summon one copy of every Demon the controller played this game that didn't start in the
        // deck (history play facts in play order). The current Archimonde play is already recorded before its Battlecry
        // resolves, so a generated Archimonde counts itself like any other out-of-deck Demon. Starting-deck Demons are
        // excluded; play facts with unknown origin (fair views) are skipped. Board space is respected in order.
        private static void Archimonde(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var plays = game.HistoryFacts.Query.Plays()
                .Where(f => f.ControllerId == controller.Id && f.DefinitionKnown && f.OriginKnown && !f.StartedInDeck
                    && f.CardType == CardType.MINION && f.Races.Contains(Race.DEMON))
                .ToArray();
            foreach (var play in plays)
            {
                if (controller.BoardZone.IsFull) break;
                Card definition = play.Definition.ReadDefinition();
                if (definition == null || definition.Type != CardType.MINION || !definition.IsRace(Race.DEMON)) continue;
                new SummonTask(card: definition).Process(game, controller, source, null, new TaskStack());
            }
        }

        // GDB_121 Foreboding Flame: attach the printed GDB_121e controller attachment ("Demons that didn't start in your
        // deck cost (1) less this game"). Multiple copies stack; CostRules.DemonOutOfDeckDiscount reads it.
        private static void ForebodingFlame(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (source is IPlayable playable)
                Generic.AddEnchantmentBlock(game, Cards.FromId(ForebodingAuraId), playable, controller);
        }

        // ================================================================ Triangulate / K'ara scripts

        // GDB_451 offers: the distinct spell cards currently in the controller's deck, excluding Triangulate itself
        // ("a different spell"). Up to three uniform offers; a deck with one spell offers that one, none opens no choice.
        private static Card[] TriangulateOffers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            Card[] spells = controller.DeckZone.OfType<Spell>()
                .Where(p => p.Card.Id != "GDB_451" && p.Card.Implemented && !p.ToBeDestroyed)
                .GroupBy(p => p.Card.Identity).Select(g => g.First().Card).ToArray();
            if (spells.Length <= 3) return spells;
            return DiscoverTask.GetChoices(new[] { spells }, 3, game.Random);
        }

        // GDB_451 continuation: shuffle three fresh copies of the chosen spell into the controller's deck. The chosen
        // deck card itself stays in the deck; the copies are new entities credited to Triangulate.
        private static void ShuffleTriangulateCopies(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack?.Playables?.FirstOrDefault();
            if (chosen?.Card == null) return;
            Card definition = chosen.Card;
            for (int i = 0; i < 3; i++)
            {
                if (controller.DeckZone.IsFull) break;
                var copy = Entity.FromCard(controller, definition, new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id });
                Generic.ShuffleIntoDeck(controller, source, copy, revealGenerated: true);
            }
        }

        // GDB_127 K'ara Spellburst: steal 2 Health from one random enemy (enemy hero or an enemy minion). The victim
        // loses up to its current Health via GDB_127eb (a Health enchantment, not damage: damage stays, so a depleted
        // victim is marked for the next death phase), and K'ara gains the same amount via GDB_127e2b.
        private static void KaraSteal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion kara) || kara.Controller != controller || kara.Zone != controller.BoardZone || kara.IsDead) return;
            var candidates = controller.Opponent.BoardZone.Interactable
                .Where(m => !m.IsDead && !m.ToBeDestroyed && !m.Untouchable).Cast<ICharacter>()
                .Append(controller.Opponent.Hero).Where(ch => ch != null && !ch.IsDead).ToArray();
            if (candidates.Length == 0) return;
            var ctx = new EffectContext(game, controller.Id, source.Id, stack: stack);
            ICharacter victim = candidates.Length == 1 ? candidates[0] : ctx.SampleDistinct(candidates, 1)[0];
            int amount = HealthLossRules.StealAmount(victim, 2);
            if (amount <= 0) return;
            ctx.GiveBuff(victim.Id, "GDB_127eb", amount);
            ctx.GiveBuff(kara.Id, "GDB_127e2b", amount);
            HealthLossRules.MarkIfDepleted(victim);
            game.DeathProcessingAndAuraUpdate();
        }

        // ================================================================ shared Wild hook implementations

        /// <summary>
        /// Chained after the Octo-masseuse and Tar Slick modifiers in WildEffectHooks.DamageToMinion. Two independent
        /// "takes double damage" sources live here:
        ///  - SC_757e Hallucination copy: one doubling per printed SC_757e attachment on the target (copying a copy
        ///    stacks another doubling).
        ///  - GDB_472 Talgath: undamaged enemy minions (Damage == 0 at damage time) take double damage while an
        ///    unsilenced, non-Dormant, living Talgath is on the target's opponent's board. Read live, so silence,
        ///    Dormant or death ends the aura; multiple Talgaths do not stack (it is one aura).
        /// Both can apply to the same hit (2x2 = 4x). Heroes are never affected here.
        /// </summary>
        internal static int ModifyDamageToMinion(IPlayable source, Minion target, int damage)
        {
            if (damage <= 0 || target == null) return damage;
            int doublings = 0;
            var applied = target.AppliedEnchantments;
            Card hallucination = Cards.FromId(HallucinationBuffId);
            if (applied != null)
                for (int i = 0; i < applied.Count; i++)
                    if (applied[i].Card.IsSameCardAs(hallucination)) doublings++;
            var owner = target.Controller?.Opponent;
            Card talgath = Cards.FromId(TalgathId);
            if (target.Damage == 0 && owner?.BoardZone != null && owner.BoardZone.AnyInteractable(m =>
                    m.Card.IsSameCardAs(talgath) && m.Zone == owner.BoardZone && !m.IsDead && !m.ToBeDestroyed && !m.IsSilenced))
                doublings++;
            return doublings == 0 ? damage : DamageArithmetic.Double(damage, doublings);
        }

        /// <summary>
        /// GDB_304e Fire Spell Damage: one point per printed Heat of Saruun attachment on a living, unsilenced friendly
        /// minion in play. SpellDamageRules.Bonus adds the total only to Fire-school spells; generic Spell Damage is
        /// unaffected. Read live, so silence or removal of the buffed Elemental ends its bonus immediately.
        /// </summary>
        internal static int FireSpellDamageBonus(Controller controller)
        {
            if (controller?.BoardZone == null) return 0;
            Card heat = Cards.FromId(FireHeatId);
            int bonus = 0;
            foreach (var m in controller.BoardZone.Interactable)
            {
                if (m.IsDead || m.IsSilenced) continue;
                var applied = m.AppliedEnchantments;
                if (applied == null) continue;
                for (int i = 0; i < applied.Count; i++)
                    if (applied[i].Card.IsSameCardAs(heat)) bonus++;
            }
            return bonus;
        }
    }
}
