using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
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
    /// Forge tail batch: the remaining collectible TITANS / Showdown in the Badlands Forge cards whose effects are
    /// built from existing engine primitives, plus their official forged tokens and printed support enchantments /
    /// summon tokens. Official DBF, English name/text, stats, classes and tags come from
    /// facts/violet-hold-2026-09.json; names/text were cross-checked against the pinned 37.2.0.258741 zhCN catalog.
    ///
    /// The shared in-hand transform lives in <see cref="Actions.ForgeRules"/> and <see cref="PlayerTasks.ForgeCardTask"/>:
    /// a Forge card (FORGE=2785, FORGES_INTO=3074) spends its printed DECK_ACTION_COST (2 Mana) and becomes its
    /// forged token in the same hand slot, keeping id and enchantments; the ordinary token loses FORGE and
    /// FORGES_INTO and cannot be forged again. This file only registers the definitions and scripts each side:
    ///
    ///   TTN_042 独眼突击者(Cyclopian Crusher) -3-mana Neutral Common 3/3 Rush; Forge: +3/+2 -> TTN_042t 6/5 Rush.
    ///   TTN_724 风暴巨人 (Storm Giant) -8-mana Neutral Epic 8/8 Taunt; Forge: costs (2) less, endlessly ->
    ///     TTN_724t is the printed 6-Cost token that keeps FORGE/FORGES_INTO=itself.
    ///   TTN_039 太阳看护者(Watcher of the Sun) -2-mana Neutral Common 2/3: Battlecry get a random Holy spell;
    ///     forged TTN_039t also restores 6 Health to your hero.
    ///   TTN_076 机械侏儒向导 (Mechagnome Guide) -4-mana Neutral Common 3/4 Mech: Battlecry Discover a spell;
    ///     forged TTN_076t's Discovered spell costs (3) less via the printed TTN_076e "Vacation Time!" enchantment.
    ///   TTN_458 XB-488清理机器人(XB-488 Disposalbot) -5-mana Neutral Common 3/2 Mech: Battlecry deal 5 damage
    ///     randomly split among all enemy minions; forged TTN_458t gains Lifesteal.
    ///   TTN_477 熔火符文 (Molten Rune) -3-mana Mage Common Fire spell: Deal $3 damage. Get a random spell;
    ///     forged TTN_477t1 casts twice (two damage instances, two independent random spells).
    ///   TTN_753 鼓动火焰 (Bellowing Flames) -3-mana Warrior Common Fire spell: Deal $5 damage to a minion;
    ///     forged TTN_753t then deals $5 damage split among all enemy minions.
    ///   TTN_865 举世之重 (Weight of the World) -3-mana Demon Hunter Rare spell: Draw 2 cards; forged TTN_865t
    ///     first draws until your hand matches the opponent's hand size, then draws 2 cards.
    ///   TTN_801 风暴勇士 (Champion of Storms) -4-mana Shaman Epic 3/5 Elemental: After you cast a Nature spell,
    ///     summon a 4/2 Storm Cyclone (TTN_801t1); forged TTN_801t summons the Rush Storm Cyclone (TTN_801t2).
    ///   TTN_730 实验室构筑机 (Lab Constructor) -4-mana Rogue Epic 3/2 Mech: At the end of your turn, summon a
    ///     copy of this; forged TTN_730t gains Magnetic (official merge actor TTN_730e2, printed tag 2787).
    ///   TTN_457 悼词宣诵者(Eulogizer) -3-mana Death Knight Common 3/3 Undead: Battlecry Spend 3 Corpses to deal
    ///     3 damage; forged TTN_457t gains 3 Corpses instead and always deals 3 damage.
    ///   DEEP_024 亮石旋岩虫(Glowstone Gyreworm) -4-mana Priest Rare 4/4 Elemental with Lifesteal: Quickdraw:
    ///     Deal 5 damage; forged DEEP_024t turns it into an unconditional Battlecry: Deal 5 damage.
    ///
    /// Registered by <see cref="WildModules"/> with the other Wild modules and excluded from the frozen legacy random
    /// pools. Every random effect declares its pool through <c>[OfflinePool]</c>, so picks are resolved against the
    /// match's pinned catalog (Standard + implemented Wild extras, source excluded) instead of private lists.
    ///
    /// Facts lag: the frozen 37.0.0.254477 overlay row for TTN_457 prints FORGE=1 and COLLECTION_RELATED_CARD_DATABASE_ID
    /// 102032 (its forged token) but does not yet carry the FORGES_INTO=3074 tag; the official 37.2 catalog still prints
    /// Forge on TTN_457. Registration restores exactly that one printed tag (FORGES_INTO=102032) and asserts the facts row
    /// first, so the shared tag-driven ForgeRules transform accepts Eulogizer like every other Forge card.
    /// </summary>
    internal static class WildForgeTailBatch
    {
        internal const int Titans = 1858;
        internal const int WildWest = 1892;

        // ---- Forge bases and their forged tokens (DBF ids from the official catalog) ----
        internal const string CyclopianCrusherId = "TTN_042";
        internal const int CyclopianCrusherDbf = 95935;
        internal const string ForgedCyclopianCrusherId = "TTN_042t";
        internal const int ForgedCyclopianCrusherDbf = 95936;

        internal const string StormGiantId = "TTN_724";
        internal const int StormGiantDbf = 97726;
        internal const string ForgedStormGiantId = "TTN_724t";
        internal const int ForgedStormGiantDbf = 101596;

        internal const string WatcherOfTheSunId = "TTN_039";
        internal const int WatcherOfTheSunDbf = 95917;
        internal const string ForgedWatcherOfTheSunId = "TTN_039t";
        internal const int ForgedWatcherOfTheSunDbf = 95918;

        internal const string MechagnomeGuideId = "TTN_076";
        internal const int MechagnomeGuideDbf = 96941;
        internal const string ForgedMechagnomeGuideId = "TTN_076t";
        internal const int ForgedMechagnomeGuideDbf = 96943;
        internal const string VacationTimeId = "TTN_076e";
        internal const int VacationTimeDbf = 104891;

        internal const string DisposalbotId = "TTN_458";
        internal const int DisposalbotDbf = 97462;
        internal const string ForgedDisposalbotId = "TTN_458t";
        internal const int ForgedDisposalbotDbf = 97464;

        internal const string MoltenRuneId = "TTN_477";
        internal const int MoltenRuneDbf = 98123;
        internal const string ForgedMoltenRuneId = "TTN_477t1";
        internal const int ForgedMoltenRuneDbf = 98124;

        internal const string BellowingFlamesId = "TTN_753";
        internal const int BellowingFlamesDbf = 98565;
        internal const string ForgedBellowingFlamesId = "TTN_753t";
        internal const int ForgedBellowingFlamesDbf = 98566;

        internal const string WeightOfTheWorldId = "TTN_865";
        internal const int WeightOfTheWorldDbf = 98468;
        internal const string ForgedWeightOfTheWorldId = "TTN_865t";
        internal const int ForgedWeightOfTheWorldDbf = 98471;

        internal const string ChampionOfStormsId = "TTN_801";
        internal const int ChampionOfStormsDbf = 96933;
        internal const string ForgedChampionOfStormsId = "TTN_801t";
        internal const int ForgedChampionOfStormsDbf = 96934;
        internal const string StormCycloneId = "TTN_801t1";
        internal const int StormCycloneDbf = 100098;
        internal const string RushStormCycloneId = "TTN_801t2";
        internal const int RushStormCycloneDbf = 100099;

        internal const string LabConstructorId = "TTN_730";
        internal const int LabConstructorDbf = 97915;
        internal const string ForgedLabConstructorId = "TTN_730t";
        internal const int ForgedLabConstructorDbf = 97919;
        internal const string LabConstructorActorId = "TTN_730e2";
        internal const int LabConstructorActorDbf = 98679;

        internal const string EulogizerId = "TTN_457";
        internal const int EulogizerDbf = 97455;
        internal const string ForgedEulogizerId = "TTN_457t";
        internal const int ForgedEulogizerDbf = 102032;

        internal const string GlowstoneGyrewormId = "DEEP_024";
        internal const int GlowstoneGyrewormDbf = 102424;
        internal const string ForgedGlowstoneGyrewormId = "DEEP_024t";
        internal const int ForgedGlowstoneGyrewormDbf = 102425;

        // Printed tag 2787: dbfId of the enchantment a Magnetic minion merges into its host (TTN_730t -> TTN_730e2).
        internal const int MagneticEnchantmentTag = 2787;

        // ---- official printed texts (English facts rows) ----
        private const string CrusherText = "<b>Rush</b>\n<b>Forge:</b> Gain +3/+2.";
        private const string ForgedCrusherText = "<b>Forged</b>\n<b>Rush</b>";
        private const string GiantText = "<b>Taunt</b>\n<b>Forge:</b> Costs (2) less. Can be <b>Forged</b> endlessly.";
        private const string ForgedGiantText = "<b>Forged</b>, <b>Taunt</b>\n<b>Forge:</b> Costs (2) less. Can be <b>Forged</b> endlessly.";
        private const string WatcherText = "<b>Battlecry:</b> Get a\nrandom Holy spell.\n<b>Forge:</b> Also restore #6\nHealth to your hero.";
        private const string ForgedWatcherText = "<b>Forged</b>\n<b>Battlecry:</b> Get a random Holy spell. Restore 6 Health to your hero.";
        private const string GuideText = "<b>Battlecry:</b> <b>Discover</b> a spell.\n<b>Forge:</b> It costs (3) less.";
        private const string ForgedGuideText = "[x]<b>Forged</b>\n<b>Battlecry:</b> <b>Discover</b> a spell.\nIt costs (3) less.";
        private const string DisposalbotText = "<b>Battlecry:</b> Deal 5 damage randomly split among all enemy minions.\n<b>Forge:</b> Gain <b>Lifesteal</b>.";
        private const string ForgedDisposalbotText = "[x]<b>Forged, Lifesteal</b>\n<b>Battlecry:</b> Deal 5 damage\nrandomly split among all\nenemy minions.";
        private const string MoltenRuneText = "Deal $3 damage.\nGet a random spell.\n<b>Forge:</b> This casts twice.";
        private const string ForgedMoltenRuneText = "<b>Forged</b>\nDeal $3 damage,\ntwice. Get a random\nspell, twice.";
        private const string BellowingFlamesText = "Deal $5 damage to a minion. <b>Forge:</b> Then deal $5 damage split among all enemy minions.";
        private const string ForgedBellowingFlamesText = "<b>Forged</b>\nDeal $5 damage to a minion, then deal $5 damage split among all enemy minions.";
        private const string WeightText = "Draw 2 cards. <b>Forge:</b> Draw cards until you have as many in hand as your opponent first.";
        private const string ForgedWeightText = "<b>Forged.</b> Draw cards until you have as many in hand as your opponent, then draw 2 cards.";
        private const string ChampionText = "After you cast a Nature spell, summon a\n4/2 Elemental.\n<b>Forge:</b> With <b>Rush</b>.";
        private const string ForgedChampionText = "[x]<b>Forged</b>\nAfter you cast a Nature\nspell, summon a 4/2\nElemental with <b>Rush</b>.";
        private const string LabConstructorText = "[x]At the end of your turn,\nsummon a copy of this.\n<b>Forge:</b> Gain <b>Magnetic</b>.";
        private const string ForgedLabConstructorText = "[x]<b>Forged, Magnetic</b>\nAt the end of your turn,\nsummon a copy of this.";
        private const string LabConstructorActorText = "At the end of your turn, summon a copy of this.";
        private const string EulogizerText = "[x]<b>Battlecry:</b> Spend 3 <b>Corpses</b>\nto deal 3 damage.\n<b>Forge:</b> Gain them instead.";
        private const string ForgedEulogizerText = "<b>Forged</b>\n<b>Battlecry:</b> Gain 3 <b>Corpses</b>. Deal 3 damage.";
        private const string GyrewormText = "[x]<b><b>Lifesteal</b>\nQuickdraw:</b> Deal 5 damage.\n<b>Forge:</b> Change <b>Quickdraw</b>\nto <b>Battlecry</b>.";
        private const string ForgedGyrewormText = "<b>Forged</b>, <b>Lifesteal</b>\n<b>Battlecry:</b> Deal 5 damage.";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // ================================================================ TTN_042 / TTN_042t
            // [TTN_042] 独眼突击者(Cyclopian Crusher) -3-mana Neutral Common 3/3 minion with Rush.
            // Forge: Gain +3/+2 -> the forged token is the printed 3-mana 6/5 with Rush (ForgeRules rebases minion stats).
            register(CyclopianCrusherDbf, CyclopianCrusherId, card =>
            {
                RequireMinion(card, CyclopianCrusherId, "Cyclopian Crusher", CardClass.NEUTRAL, Rarity.COMMON, 3, 3, 3, Titans, true, CrusherText);
                Require(card[GameTag.RUSH] == 1 && !card.Taunt
                    && card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedCyclopianCrusherDbf
                    && card[GameTag.DECK_ACTION_COST] == 2 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedCyclopianCrusherDbf,
                    CyclopianCrusherId, "Rush + Forge/ForgesInto/DECK_ACTION_COST=2");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power();
            });
            register(ForgedCyclopianCrusherDbf, ForgedCyclopianCrusherId, card =>
            {
                RequireMinion(card, ForgedCyclopianCrusherId, "Cyclopian Crusher", CardClass.NEUTRAL, Rarity.COMMON, 3, 6, 5, Titans, false, ForgedCrusherText);
                Require(card[GameTag.RUSH] == 1 && card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1
                    && card[GameTag.FORGES_INTO] == 0 && card[GameTag.DECK_ACTION_COST] == 0,
                    ForgedCyclopianCrusherId, "Rush + Forged token without Forge tags");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power();
            });

            // ================================================================ TTN_724 / TTN_724t
            // [TTN_724] 风暴巨人 (Storm Giant) -8-mana Neutral Epic 8/8 Taunt.
            // "Forge: Costs (2) less. Can be Forged endlessly." The (2) reduction is the printed forged token's own
            // 6-Cost; the token keeps FORGE=1 and FORGES_INTO=101596 (itself), which ForgeRules reads as the endless
            // reforge exception. No scripted effect is needed beyond the printed Taunt.
            register(StormGiantDbf, StormGiantId, card =>
            {
                RequireMinion(card, StormGiantId, "Storm Giant", CardClass.NEUTRAL, Rarity.EPIC, 8, 8, 8, Titans, true, GiantText);
                Require(card[GameTag.TAUNT] == 1 && card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0
                    && card[GameTag.FORGES_INTO] == ForgedStormGiantDbf && card[GameTag.DECK_ACTION_COST] == 2
                    && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedStormGiantDbf,
                    StormGiantId, "Taunt + Forge/ForgesInto/DECK_ACTION_COST=2");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power();
            });
            register(ForgedStormGiantDbf, ForgedStormGiantId, card =>
            {
                RequireMinion(card, ForgedStormGiantId, "Storm Giant", CardClass.NEUTRAL, Rarity.EPIC, 6, 8, 8, Titans, false, ForgedGiantText);
                Require(card[GameTag.TAUNT] == 1 && card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 1
                    && card[GameTag.FORGES_INTO] == ForgedStormGiantDbf && card[GameTag.DECK_ACTION_COST] == 2,
                    ForgedStormGiantId, "endless-reforge token keeps FORGE/FORGES_INTO=itself and DECK_ACTION_COST=2");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power();
            });

            // ================================================================ TTN_039 / TTN_039t
            // [TTN_039] 太阳看护者(Watcher of the Sun) -2-mana Neutral Common 2/3:
            // Battlecry: Get a random Holy spell. Forge: Also restore 6 Health to your hero.
            register(WatcherOfTheSunDbf, WatcherOfTheSunId, card =>
            {
                RequireMinion(card, WatcherOfTheSunId, "Watcher of the Sun", CardClass.NEUTRAL, Rarity.COMMON, 2, 2, 3, Titans, true, WatcherText);
                Require(card[GameTag.BATTLECRY] == 1 && card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0
                    && card[GameTag.FORGES_INTO] == ForgedWatcherOfTheSunDbf && card[GameTag.DECK_ACTION_COST] == 2
                    && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedWatcherOfTheSunDbf,
                    WatcherOfTheSunId, "Battlecry + Forge/ForgesInto/DECK_ACTION_COST=2");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask(WatcherBattlecry) };
            });
            register(ForgedWatcherOfTheSunDbf, ForgedWatcherOfTheSunId, card =>
            {
                RequireMinion(card, ForgedWatcherOfTheSunId, "Watcher of the Sun", CardClass.NEUTRAL, Rarity.COMMON, 2, 2, 3, Titans, false, ForgedWatcherText);
                Require(card[GameTag.BATTLECRY] == 1 && card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1
                    && card[GameTag.FORGES_INTO] == 0 && card[GameTag.DECK_ACTION_COST] == 0,
                    ForgedWatcherOfTheSunId, "Forged Battlecry token without Forge tags");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask(ForgedWatcherBattlecry) };
            });

            // ================================================================ TTN_076 机械侏儒向导 (Mechagnome Guide) -4-mana Neutral Common 3/4 Mech:
            // Battlecry: Discover a spell. Forge: It costs (3) less.
            // Base: a single Discover of a spell (your class + Neutral), chosen card enters hand.
            // Forged: the same Discover, then the chosen spell enters hand carrying the printed TTN_076e "Vacation
            // Time!" -3 Cost enchantment (capped at the chosen spell's current Cost). Unlike Reload's excess-budget
            // repeat, Mechagnome Guide always offers exactly one Discover, so the discount is applied explicitly in
            // the recipe's finish step instead of through DiscoverThenContinueTask's reduction budget.
            register(MechagnomeGuideDbf, MechagnomeGuideId, card =>
            {
                RequireMinion(card, MechagnomeGuideId, "Mechagnome Guide", CardClass.NEUTRAL, Rarity.COMMON, 4, 3, 4, Titans, true, GuideText);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1 && card[GameTag.DISCOVER] == 1
                    && card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedMechagnomeGuideDbf
                    && card[GameTag.DECK_ACTION_COST] == 2 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedMechagnomeGuideDbf,
                    MechagnomeGuideId, "Mechanical Battlecry Discover + Forge/ForgesInto/DECK_ACTION_COST=2");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/TTN_076/v1",
                        new DiscoverThenContinueTask(DiscoverSpellPool(), recipeDbfId: MechagnomeGuideDbf),
                        new CustomTask(DiscoverSpellToHand))
                };
            });
            register(ForgedMechagnomeGuideDbf, ForgedMechagnomeGuideId, card =>
            {
                RequireMinion(card, ForgedMechagnomeGuideId, "Mechagnome Guide", CardClass.NEUTRAL, Rarity.COMMON, 4, 3, 4, Titans, false, ForgedGuideText);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1 && card[GameTag.DISCOVER] == 1
                    && card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.DECK_ACTION_COST] == 0,
                    ForgedMechagnomeGuideId, "Forged Mechanical Battlecry Discover token without Forge tags");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power
                {
                    PowerTask = new DecisionBattlecryTask("client/TTN_076t/v1",
                        new DiscoverThenContinueTask(DiscoverSpellPool(), recipeDbfId: ForgedMechagnomeGuideDbf),
                        new CustomTask(DiscountedSpellToHand))
                };
            });
            // [TTN_076e] 开心假日游 (Vacation Time!) -Neutral noncollectible enchantment: "Costs (3) less."
            // The chosen spell's reduction is carried in script tag 1 (the same printed-cost-actor shape as Reload's
            // BE_555e), so the enchantment is a normal cost modifier on the chosen card and persists after the turn.
            register(VacationTimeDbf, VacationTimeId, card =>
            {
                RequireEnchant(card, VacationTimeId, "Vacation Time!", CardClass.NEUTRAL, "Costs (3) less.");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(0)) { UseScriptTag = true } };
            });

            // ================================================================ TTN_458 / TTN_458t
            // [TTN_458] XB-488清理机器人(XB-488 Disposalbot) -5-mana Neutral Common 3/2 Mech:
            // Battlecry: Deal 5 damage randomly split among all enemy minions. Forge: Gain Lifesteal.
            // Five shared 1-damage random enemy-minion hits (SplitHits/ComplexTask.DamageRandomTargets), never hitting
            // heroes, with deaths settling between hits. The printed Lifesteal on TTN_458t lets its Battlecry damage
            // heal the controller's hero through the ordinary damage pipeline.
            register(DisposalbotDbf, DisposalbotId, card =>
            {
                RequireMinion(card, DisposalbotId, "XB-488 Disposalbot", CardClass.NEUTRAL, Rarity.COMMON, 5, 3, 2, Titans, true, DisposalbotText);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1 && card[GameTag.LIFESTEAL] == 0
                    && card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedDisposalbotDbf
                    && card[GameTag.DECK_ACTION_COST] == 2 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedDisposalbotDbf,
                    DisposalbotId, "Mechanical Battlecry without Lifesteal + Forge/ForgesInto/DECK_ACTION_COST=2");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = SplitDisposalbotDamage() };
            });
            register(ForgedDisposalbotDbf, ForgedDisposalbotId, card =>
            {
                RequireMinion(card, ForgedDisposalbotId, "XB-488 Disposalbot", CardClass.NEUTRAL, Rarity.COMMON, 5, 3, 2, Titans, false, ForgedDisposalbotText);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.BATTLECRY] == 1 && card[GameTag.LIFESTEAL] == 1
                    && card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.DECK_ACTION_COST] == 0,
                    ForgedDisposalbotId, "Forged Mechanical Lifesteal Battlecry token without Forge tags");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = SplitDisposalbotDamage() };
            });

            // ================================================================ TTN_477 / TTN_477t1
            // [TTN_477] 熔火符文 (Molten Rune) -3-mana Mage Common Fire spell, targets any character:
            // Deal $3 damage. Get a random spell. Forge: This casts twice.
            // Forged TTN_477t1: Deal $3 damage, twice; get a random spell, twice. Each damage instance is
            // spell-damage-scaled; the second fizzles if the target has already died. Each random spell is an
            // independent draw from any collectible spell (source excluded), added through the ordinary hand path.
            register(MoltenRuneDbf, MoltenRuneId, card =>
            {
                RequireSpell(card, MoltenRuneId, "Molten Rune", CardClass.MAGE, Rarity.COMMON, 3, Titans, 2, true, MoltenRuneText);
                Require(card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedMoltenRuneDbf
                    && card[GameTag.DECK_ACTION_COST] == 2 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedMoltenRuneDbf,
                    MoltenRuneId, "Fire spell + Forge/ForgesInto/DECK_ACTION_COST=2");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask(MoltenRune) };
            });
            register(ForgedMoltenRuneDbf, ForgedMoltenRuneId, card =>
            {
                RequireSpell(card, ForgedMoltenRuneId, "Molten Rune", CardClass.MAGE, Rarity.COMMON, 3, Titans, 2, false, ForgedMoltenRuneText);
                Require(card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.DECK_ACTION_COST] == 0,
                    ForgedMoltenRuneId, "Forged Fire spell token without Forge tags");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask(ForgedMoltenRune) };
            });

            // ================================================================ TTN_753 / TTN_753t
            // [TTN_753] 鼓动火焰 (Bellowing Flames) -3-mana Warrior Common Fire spell, targets any minion:
            // Deal $5 damage to a minion. Forge: Then deal $5 damage split among all enemy minions.
            // Base: one spell-damage-scaled $5 DamageTask. Forged TTN_753t: the same $5 hit, then (5 + Spell Damage)
            // one-damage random hits over living enemy minions, re-rolled with deaths settling between hits (shared
            // SplitHits recipe). TTN_753t prints the ImmuneToSpellpower client hint tag (349); as with WW_427 Sunset
            // Volley that tag is only a client hint and does not block Spell Damage, so the "$5" parts still scale.
            register(BellowingFlamesDbf, BellowingFlamesId, card =>
            {
                RequireSpell(card, BellowingFlamesId, "Bellowing Flames", CardClass.WARRIOR, Rarity.COMMON, 3, Titans, 2, true, BellowingFlamesText);
                Require(card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedBellowingFlamesDbf
                    && card[GameTag.DECK_ACTION_COST] == 2 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedBellowingFlamesDbf
                    && card[GameTag.ImmuneToSpellpower] == 0,
                    BellowingFlamesId, "Fire spell + Forge/ForgesInto/DECK_ACTION_COST=2");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new DamageTask(5, EntityType.TARGET, spellDmg: true) };
            });
            register(ForgedBellowingFlamesDbf, ForgedBellowingFlamesId, card =>
            {
                RequireSpell(card, ForgedBellowingFlamesId, "Bellowing Flames", CardClass.WARRIOR, Rarity.COMMON, 3, Titans, 2, false, ForgedBellowingFlamesText);
                Require(card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.DECK_ACTION_COST] == 0 && card[GameTag.ImmuneToSpellpower] == 1,
                    ForgedBellowingFlamesId, "Forged Fire spell token with the printed ImmuneToSpellpower hint tag");
                card.SetPlayRequirements(new Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
                });
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power
                {
                    PowerTask = ComplexTask.Create(
                        new DamageTask(5, EntityType.TARGET, spellDmg: true),
                        SplitHits.Inline(5, ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 1), deathProcessing: true, spellDmg: true))
                };
            });

            // ================================================================ TTN_865 / TTN_865t
            // [TTN_865] 举世之重 (Weight of the World) -3-mana Demon Hunter Rare spell:
            // Draw 2 cards. Forge: Draw cards until you have as many in hand as your opponent first.
            // Forged TTN_865t: first draw (opponent hand - own hand) cards when positive (overdraw burns; an empty
            // deck still takes fatigue for each missing card, like Divine Favor), then draw 2 cards.
            register(WeightOfTheWorldDbf, WeightOfTheWorldId, card =>
            {
                RequireSpell(card, WeightOfTheWorldId, "Weight of the World", CardClass.DEMONHUNTER, Rarity.RARE, 3, Titans, 0, true, WeightText);
                Require(card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedWeightOfTheWorldDbf
                    && card[GameTag.DECK_ACTION_COST] == 2 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedWeightOfTheWorldDbf,
                    WeightOfTheWorldId, "Demon Hunter spell + Forge/ForgesInto/DECK_ACTION_COST=2");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new DrawTask(2) };
            });
            register(ForgedWeightOfTheWorldDbf, ForgedWeightOfTheWorldId, card =>
            {
                RequireSpell(card, ForgedWeightOfTheWorldId, "Weight of the World", CardClass.DEMONHUNTER, Rarity.RARE, 3, Titans, 0, false, ForgedWeightText);
                Require(card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.DECK_ACTION_COST] == 0,
                    ForgedWeightOfTheWorldId, "Forged Demon Hunter spell token without Forge tags");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask(DrawToOpponentHandThenTwo) };
            });

            // ================================================================ TTN_801 / TTN_801t / TTN_801t1 / TTN_801t2
            // [TTN_801] 风暴勇士 (Champion of Storms) -4-mana Shaman Epic 3/5 Elemental:
            // After you cast a Nature spell, summon a 4/2 Elemental. Forge: With Rush.
            // Base summons TTN_801t1 风暴气旋 (Storm Cyclone, 3-mana 4/2 Elemental) to its right; forged TTN_801t
            // summons TTN_801t2, the same 4/2 with printed Rush. Nature = spell school 4 or a pinned legacy Nature
            // identity, through the shared PrimordialOverseer.IsNatureSpell helper (any class, only the controller's
            // own casts; enemy casts, non-Nature spells and a full board summon nothing).
            register(ChampionOfStormsDbf, ChampionOfStormsId, card =>
            {
                RequireMinion(card, ChampionOfStormsId, "Champion of Storms", CardClass.SHAMAN, Rarity.EPIC, 4, 3, 5, Titans, true, ChampionText);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.TRIGGER_VISUAL] == 1
                    && card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedChampionOfStormsDbf
                    && card[GameTag.DECK_ACTION_COST] == 2,
                    ChampionOfStormsId, "Elemental Nature-cast trigger + Forge/ForgesInto/DECK_ACTION_COST=2");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { Trigger = NatureSpellSummon(StormCycloneId) };
            });
            register(ForgedChampionOfStormsDbf, ForgedChampionOfStormsId, card =>
            {
                RequireMinion(card, ForgedChampionOfStormsId, "Champion of Storms", CardClass.SHAMAN, Rarity.EPIC, 4, 3, 5, Titans, false, ForgedChampionText);
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.TRIGGER_VISUAL] == 1
                    && card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.DECK_ACTION_COST] == 0,
                    ForgedChampionOfStormsId, "Forged Elemental Nature-cast trigger token without Forge tags");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { Trigger = NatureSpellSummon(RushStormCycloneId) };
            });
            // [TTN_801t1] 风暴气旋 (Storm Cyclone) -3-mana Shaman noncollectible 4/2 Elemental token, no keywords.
            register(StormCycloneDbf, StormCycloneId, card =>
            {
                RequireMinion(card, StormCycloneId, "Storm Cyclone", CardClass.SHAMAN, Rarity.INVALID, 3, 4, 2, Titans, false, "");
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.RUSH] == 0 && card[GameTag.TAUNT] == 0,
                    StormCycloneId, "plain 4/2 Elemental token");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power();
            });
            // [TTN_801t2] 风暴气旋 (Storm Cyclone) -the forged-summon 3-mana Shaman noncollectible 4/2 Elemental with Rush.
            register(RushStormCycloneDbf, RushStormCycloneId, card =>
            {
                RequireMinion(card, RushStormCycloneId, "Storm Cyclone", CardClass.SHAMAN, Rarity.INVALID, 3, 4, 2, Titans, false, "<b>Rush</b>");
                Require(card.IsRace(Race.ELEMENTAL) && card[GameTag.RUSH] == 1 && card[GameTag.TAUNT] == 0,
                    RushStormCycloneId, "4/2 Elemental token with Rush");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power();
            });

            // ================================================================ TTN_730 / TTN_730t / TTN_730e2
            // [TTN_730] 实验室构筑机 (Lab Constructor) -4-mana Rogue Epic 3/2 Mech:
            // At the end of your turn, summon a copy of this. Forge: Gain Magnetic.
            // Both sides carry the TURN_END trigger (SummonCopyTask of the source entity, the Grimmer Patron shape).
            // TTN_730t is a printed Magnetic minion (MODULAR=849, tag 2787 -> TTN_730e2): played onto a friendly Mech,
            // PlayCard/MagneticTask attaches the host +3/+2 via the official TTN_730e2 script-stats actor and folds the
            // token's TURN_END trigger onto the host, so the merged Mech summons a copy of itself at end of turn.
            register(LabConstructorDbf, LabConstructorId, card =>
            {
                RequireMinion(card, LabConstructorId, "Lab Constructor", CardClass.ROGUE, Rarity.EPIC, 4, 3, 2, Titans, true, LabConstructorText);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.MODULAR] == 0
                    && card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedLabConstructorDbf
                    && card[GameTag.DECK_ACTION_COST] == 2 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedLabConstructorDbf,
                    LabConstructorId, "Mechanical end-of-turn trigger + Forge/ForgesInto/DECK_ACTION_COST=2");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { Trigger = EndTurnCopySelf() };
            });
            register(ForgedLabConstructorDbf, ForgedLabConstructorId, card =>
            {
                RequireMinion(card, ForgedLabConstructorId, "Lab Constructor", CardClass.ROGUE, Rarity.EPIC, 4, 3, 2, Titans, false, ForgedLabConstructorText);
                Require(card.IsRace(Race.MECHANICAL) && card[GameTag.TRIGGER_VISUAL] == 1
                    && card.Modular && card[GameTag.MODULAR] == 1 && card[(GameTag)MagneticEnchantmentTag] == LabConstructorActorDbf
                    && card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.DECK_ACTION_COST] == 0,
                    ForgedLabConstructorId, "Forged Magnetic Mech token (tag 2787 -> TTN_730e2) with end-of-turn trigger");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power
                {
                    PowerTask = new MagneticTask(),
                    Trigger = EndTurnCopySelf()
                };
            });
            // [TTN_730e2] 实验室构筑机 (Lab Constructor) -Rogue noncollectible Magnetic merge enchantment.
            // MagneticTask.Attach supplies the merged minion's Attack/Health as script values (3/2); WithScriptStats
            // adds them as a normal stat enchantment, and the token's trigger is aggregated onto the host separately.
            register(LabConstructorActorDbf, LabConstructorActorId, card =>
            {
                RequireEnchant(card, LabConstructorActorId, "Lab Constructor", CardClass.ROGUE, LabConstructorActorText);
                Require(card[GameTag.MODULAR] == 1 && card[(GameTag)853] == ForgedLabConstructorDbf,
                    LabConstructorActorId, "Magnetic merge actor linked to TTN_730t");
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { Enchant = new Enchant().WithScriptStats() };
            });

            // ================================================================ TTN_457 / TTN_457t
            // [TTN_457] 悼词宣诵者(Eulogizer) -3-mana Death Knight Common 3/3 Undead:
            // Battlecry: Spend 3 Corpses to deal 3 damage. Forge: Gain them instead.
            // Both sides target any character (the printed targeting arrow; a hero is always a legal target).
            // Base: only with at least 3 available Corpses, spend 3 and deal 3 (no corpses -> the Battlecry does
            // nothing). Forged TTN_457t: gain 3 Corpses (CorpseRules.Gain; doubled by EDR_003's replacement and
            // ignored when corpses are disabled), then deal 3 damage unconditionally. Battlecry damage is not spell
            // damage, so Spell Damage never scales it.
            register(EulogizerDbf, EulogizerId, card =>
            {
                RequireMinion(card, EulogizerId, "Eulogizer", CardClass.DEATHKNIGHT, Rarity.COMMON, 3, 3, 3, Titans, true, EulogizerText);
                // Facts lag: the frozen 37.0.0.254477 row for TTN_457 carries FORGE=1 and COLLECTION_RELATED_CARD_DATABASE_ID
                // 102032 (its forged token) but predates the printed FORGES_INTO=3074 that every other Forge row has; the
                // official 37.2 catalog still prints Forge on TTN_457 and links the same token 102032. Restore the printed
                // ForgesInto tag here so the shared ForgeRules transform accepts the card; every other field stays the row's.
                Require(card[GameTag.FORGE] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedEulogizerDbf,
                    EulogizerId, "37.0 facts lag (FORGE=1, linked token 102032, FORGES_INTO not yet exported)");
                card.Tags[GameTag.FORGES_INTO] = ForgedEulogizerDbf;
                Require(card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1
                    && card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedEulogizerDbf
                    && card[GameTag.DECK_ACTION_COST] == 2 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedEulogizerDbf,
                    EulogizerId, "Undead Battlecry + Forge/ForgesInto/DECK_ACTION_COST=2");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask(EulogizerBattlecry) };
            });
            register(ForgedEulogizerDbf, ForgedEulogizerId, card =>
            {
                RequireMinion(card, ForgedEulogizerId, "Eulogizer", CardClass.DEATHKNIGHT, Rarity.COMMON, 3, 3, 3, Titans, false, ForgedEulogizerText);
                Require(card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1
                    && card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.DECK_ACTION_COST] == 0,
                    ForgedEulogizerId, "Forged Undead Battlecry token without Forge tags");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask(ForgedEulogizerBattlecry) };
            });

            // ================================================================ DEEP_024 / DEEP_024t
            // [DEEP_024] 亮石旋岩虫(Glowstone Gyreworm) -4-mana Priest Rare 4/4 Elemental, Lifesteal, Quickdraw:
            // Deal 5 damage. Forge: Change Quickdraw to Battlecry.
            // Base: the damage target is offered only while Quickdraw is active (entered hand this turn), exactly
            // like WW_434 Sunspot Dragon: without Quickdraw the minion is played untargeted and the Battlecry does
            // nothing. Forged DEEP_024t: Lifesteal + Battlecry: Deal 5 damage, always targeting any character.
            // Neither side carries "$": the damage is not spell damage.
            register(GlowstoneGyrewormDbf, GlowstoneGyrewormId, card =>
            {
                RequireMinion(card, GlowstoneGyrewormId, "Glowstone Gyreworm", CardClass.PRIEST, Rarity.RARE, 4, 4, 4, WildWest, true, GyrewormText);
                Require(card.IsRace(Race.ELEMENTAL) && card.LifeSteal && card[GameTag.LIFESTEAL] == 1
                    && card[GameTag.BATTLECRY] == 0 && card[(GameTag)QuickdrawRules.QuickdrawTagId] == 1
                    && card[GameTag.FORGE] == 1 && card[GameTag.FORGED] == 0 && card[GameTag.FORGES_INTO] == ForgedGlowstoneGyrewormDbf
                    && card[GameTag.DECK_ACTION_COST] == 2 && card[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == ForgedGlowstoneGyrewormDbf
                    && card[(GameTag)1824] == 1, // MINI_SET
                    GlowstoneGyrewormId, "Lifesteal Quickdraw minion + Forge/ForgesInto/DECK_ACTION_COST=2");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
                card.SourceTargetingPredicate = (source, target) => QuickdrawRules.IsActive(source);
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new CustomTask(GyrewormQuickdraw) };
            });
            register(ForgedGlowstoneGyrewormDbf, ForgedGlowstoneGyrewormId, card =>
            {
                RequireMinion(card, ForgedGlowstoneGyrewormId, "Glowstone Gyreworm", CardClass.PRIEST, Rarity.RARE, 4, 4, 4, WildWest, false, ForgedGyrewormText);
                Require(card.IsRace(Race.ELEMENTAL) && card.LifeSteal && card[GameTag.LIFESTEAL] == 1
                    && card[GameTag.BATTLECRY] == 1 && card[(GameTag)QuickdrawRules.QuickdrawTagId] == 0
                    && card[GameTag.FORGE] == 0 && card[GameTag.FORGED] == 1 && card[GameTag.FORGES_INTO] == 0
                    && card[GameTag.DECK_ACTION_COST] == 0,
                    ForgedGlowstoneGyrewormId, "Forged Lifesteal Battlecry token with no Quickdraw/Forge tags");
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                card.Power = new Power { PowerTask = new DamageTask(5, EntityType.TARGET) };
            });
        }

        // ---------------------------------------------------------------- declared offline pools

        /// <summary>Holy spells for TTN_039 / TTN_039t: every collectible Holy spell in the match format, any class.</summary>
        internal static OfflinePoolFilter HolySpellPool() => OfflinePoolFilter.Random(type: CardType.SPELL, spellSchool: 5);

        /// <summary>Random spells for TTN_477 / TTN_477t1: every collectible spell in the match format, any class.</summary>
        internal static OfflinePoolFilter AnySpellPool() => OfflinePoolFilter.Random(type: CardType.SPELL);

        /// <summary>Discover-a-spell for TTN_076 / TTN_076t: spells of the controller's class plus Neutral.</summary>
        internal static OfflinePoolFilter DiscoverSpellPool() => OfflinePoolFilter.Discover(type: CardType.SPELL);

        [OfflinePool(WatcherOfTheSunId, WatcherOfTheSunDbf)]
        internal static PoolRequirement[] WatcherPools() => new[]
        {
            new PoolRequirement("holy-spell", HolySpellPool(), new[] { "NEUTRAL" })
        };

        [OfflinePool(ForgedWatcherOfTheSunId, ForgedWatcherOfTheSunDbf)]
        internal static PoolRequirement[] ForgedWatcherPools() => new[]
        {
            new PoolRequirement("holy-spell", HolySpellPool(), new[] { "NEUTRAL" })
        };

        [OfflinePool(MoltenRuneId, MoltenRuneDbf)]
        internal static PoolRequirement[] MoltenRunePools() => new[]
        {
            new PoolRequirement("random-spell", AnySpellPool(), new[] { "MAGE" })
        };

        [OfflinePool(ForgedMoltenRuneId, ForgedMoltenRuneDbf)]
        internal static PoolRequirement[] ForgedMoltenRunePools() => new[]
        {
            new PoolRequirement("random-spell", AnySpellPool(), new[] { "MAGE" })
        };

        [OfflinePool(MechagnomeGuideId, MechagnomeGuideDbf)]
        internal static PoolRequirement[] MechagnomeGuidePools() => new[]
        {
            new PoolRequirement("discover-spell", DiscoverSpellPool(), new[] { "NEUTRAL" })
        };

        [OfflinePool(ForgedMechagnomeGuideId, ForgedMechagnomeGuideDbf)]
        internal static PoolRequirement[] ForgedMechagnomeGuidePools() => new[]
        {
            new PoolRequirement("discover-spell", DiscoverSpellPool(), new[] { "NEUTRAL" })
        };

        // ---------------------------------------------------------------- scripts

        private static ISimpleTask SplitDisposalbotDamage() =>
            SplitHits.Inline(5, ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 1), deathProcessing: true);

        // TTN_039: "Get a random Holy spell." One uniform draw from the declared Holy-spell pool, added to hand through
        // the normal hand-arrival path (a full hand burns the overflow card).
        private static void WatcherBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var ctx = new EffectContext(game, controller.Id, source.Id, stack: stack);
            Card chosen = ctx.PickRandomCard(HolySpellPool(), recipeDbfId: WatcherOfTheSunDbf);
            if (chosen != null) ctx.AddToHand(chosen.Id);
        }

        // TTN_039t: "Get a random Holy spell. Restore 6 Health to your hero." The heal goes through HealTask's
        // ordinary pipeline (capped at maximum Health, boosted by healing modifiers, blocked by anti-heal effects).
        private static void ForgedWatcherBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var ctx = new EffectContext(game, controller.Id, source.Id, stack: stack);
            Card chosen = ctx.PickRandomCard(HolySpellPool(), recipeDbfId: ForgedWatcherOfTheSunDbf);
            if (chosen != null) ctx.AddToHand(chosen.Id);
            new HealTask(6, EntityType.HERO).Process(game, controller, source, target, stack);
        }

        // TTN_076: chosen Discover offer leaves the SETASIDE zone and enters hand unchanged.
        private static void DiscoverSpellToHand(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            var removed = controller.SetasideZone.Remove(chosen);
            if (removed != null) Generic.AddHandPhase(controller, removed);
            stack.Playables.Clear();
        }

        // TTN_076t: the chosen spell enters hand carrying TTN_076e "Costs (3) less" for min(printed/current Cost, 3),
        // applied as a normal enchantment so the discount persists across turns and stacks with other modifiers.
        private static void DiscountedSpellToHand(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            int reduction = Math.Min(Math.Max(0, chosen.Cost), 3);
            if (reduction > 0)
                Generic.AddEnchantmentBlock(game, Cards.FromId(VacationTimeId), (IPlayable)source, chosen, reduction);
            var removed = controller.SetasideZone.Remove(chosen);
            if (removed != null) Generic.AddHandPhase(controller, removed);
            stack.Playables.Clear();
        }

        // TTN_477: "Deal $3 damage. Get a random spell." Spell Damage scales the $3; the random spell is a separate
        // uniform draw from the declared any-class spell pool (source excluded) into the ordinary hand path.
        private static void MoltenRune(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            AddRandomSpell(game, controller, source, stack, MoltenRuneDbf);
        }

        // TTN_477t1: "Deal $3 damage, twice. Get a random spell, twice." Two separate spell-damage-scaled hits; the
        // second fizzles if the target died to the first. Two independent random-spell draws follow.
        private static void ForgedMoltenRune(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            if (target is ICharacter victim && !victim.IsDead && (victim is Hero || victim.Zone != null))
                new DamageTask(3, EntityType.TARGET, spellDmg: true).Process(game, controller, source, target, stack);
            AddRandomSpell(game, controller, source, stack, ForgedMoltenRuneDbf);
            AddRandomSpell(game, controller, source, stack, ForgedMoltenRuneDbf);
        }

        private static void AddRandomSpell(Game game, Controller controller, IEntity source, TaskStack stack, int recipeDbfId)
        {
            var ctx = new EffectContext(game, controller.Id, source.Id, stack: stack);
            Card chosen = ctx.PickRandomCard(AnySpellPool(), recipeDbfId: recipeDbfId);
            if (chosen != null) ctx.AddToHand(chosen.Id);
        }

        // TTN_865t: "Draw cards until you have as many in hand as your opponent, then draw 2 cards."
        // The deficit is sampled once at resolution (the hand counts after the spell has left the hand); the draw
        // sequence then runs through DrawTask, so overdraw burns, an empty deck takes fatigue, and death stops the rest.
        private static void DrawToOpponentHandThenTwo(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int deficit = controller.Opponent.HandZone.Count - controller.HandZone.Count;
            if (deficit > 0) new DrawTask(deficit).Process(game, controller, source, target, stack);
            if (game.State == State.RUNNING) new DrawTask(2).Process(game, controller, source, target, stack);
        }

        // TTN_801 / TTN_801t: "After you cast a Nature spell, summon a 4/2 Elemental [with Rush]." The trigger watches
        // only the controller's own completed casts and uses the shared Nature predicate (school 4 + pinned legacy
        // identities). The token is summoned to the right of the source; a full board summons nothing.
        private static Trigger NatureSpellSummon(string tokenId) => new Trigger(TriggerType.AFTER_CAST)
        {
            TriggerSource = TriggerSource.FRIENDLY,
            Condition = new SelfCondition(me => PrimordialOverseer.IsNatureSpell(me.Card)),
            SingleTask = new SummonTask(tokenId, SummonSide.RIGHT)
        };

        // TTN_730 / TTN_730t: "At the end of your turn, summon a copy of this." SummonCopyTask clones the source
        // minion (with its current enchantments/stats) once at the controller's end of turn; a full board summons
        // nothing. On the forged token the same trigger is folded onto a Magnetic host by MagneticTask.Attach.
        private static Trigger EndTurnCopySelf() => new Trigger(TriggerType.TURN_END)
        {
            SingleTask = new SummonCopyTask(EntityType.SOURCE)
        };

        // TTN_457: "Spend 3 Corpses to deal 3 damage." With fewer than 3 available Corpses nothing is spent or dealt.
        private static void EulogizerBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is ICharacter)) return;
            if (!game.EnableCorpses || CorpseRules.Available(controller) < 3 || !CorpseRules.TrySpend(controller, 3, source)) return;
            new DamageTask(3, EntityType.TARGET).Process(game, controller, source, target, stack);
        }

        // TTN_457t: "Gain 3 Corpses. Deal 3 damage." The gain happens first (so EDR_003's doubling and the
        // enabled-corpses gate apply) and the damage always resolves on the chosen character.
        private static void ForgedEulogizerBattlecry(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            CorpseRules.Gain(controller, 3);
            if (target is ICharacter)
                new DamageTask(3, EntityType.TARGET).Process(game, controller, source, target, stack);
        }

        // DEEP_024: "Quickdraw: Deal 5 damage." Only an active Quickdraw (entered hand this turn) fires; the damage
        // target is entirely governed by SourceTargetingPredicate, so a non-Quickdraw play has no target and does
        // nothing. A minion's Quickdraw damage is not spell damage.
        private static void GyrewormQuickdraw(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is IPlayable self) || !QuickdrawRules.IsActive(self)) return;
            if (!(target is ICharacter)) return;
            new DamageTask(5, EntityType.TARGET).Process(game, controller, source, target, stack);
        }

        // ---------------------------------------------------------------- printed-data validation

        private static void Require(bool condition, string id, string what)
        {
            if (!condition) throw new InvalidOperationException("Unexpected printed " + what + ": " + id);
        }

        private static void RequireMinion(Card card, string id, string name, CardClass cls, Rarity rarity, int cost,
            int attack, int health, int set, bool collectible, string text)
        {
            Require(card != null && card.AssetId > 0 && card.Id == id && card.Name == name && card.Type == CardType.MINION
                && card.Class == cls && card.Rarity == rarity && card.Cost == cost && card.ATK == attack && card.Health == health
                && (int)card.Set == set && card.Collectible == collectible && card.Text == text,
                id, "minion data (" + name + ", DBF " + (card?.AssetId ?? 0) + ")");
        }

        private static void RequireSpell(Card card, string id, string name, CardClass cls, Rarity rarity, int cost,
            int set, int spellSchool, bool collectible, string text)
        {
            Require(card != null && card.AssetId > 0 && card.Id == id && card.Name == name && card.Type == CardType.SPELL
                && card.Class == cls && card.Rarity == rarity && card.Cost == cost && card.ATK == 0 && card.Health == 0
                && (int)card.Set == set && card.Collectible == collectible && card[GameTag.SPELL_SCHOOL] == spellSchool
                && card.Text == text,
                id, "spell data (" + name + ", DBF " + (card?.AssetId ?? 0) + ")");
        }

        private static void RequireEnchant(Card card, string id, string name, CardClass cls, string text)
        {
            Require(card != null && card.AssetId > 0 && card.Id == id && card.Name == name && card.Type == CardType.ENCHANTMENT
                && card.Class == cls && card.Rarity == Rarity.INVALID && (int)card.Set == Titans && !card.Collectible
                && card[GameTag.SPELL_SCHOOL] == 0 && card.Text == text,
                id, "enchantment data (" + name + ", DBF " + (card?.AssetId ?? 0) + ")");
        }
    }
}
