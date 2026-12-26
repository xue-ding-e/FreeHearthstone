using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.CardSets.Client
{
    /// <summary>
    /// Card ids referenced from shared engine rule files. The literals live here, under CardSets, so the core
    /// files that mention a card keep one definition site without adding raw card-ID string literals outside
    /// CardSets (CoreCouplingSourceCheck); the coupling remains visible as a named constant reference.
    /// </summary>
    internal static class WildCardIds
    {
        // Frostwolf Warmaster's Razorscale cost floor (WildSampleTailB) and the Alterac Boomkin (WildAlteracBatch).
        internal const string Razorscale = "TTN_924";
        internal const string Boomkin = "ONY_018";
        internal const string Zilliax = "TOY_330";

        // WONDERS C'Thun and its Eyestalk (RitualTask) and the WON_091 basic-totem tokens (LegacyTokenDefinitions).
        internal const string EyestalkOfCthun = "WON_144";
        internal const string StrengthTotem = "CS2_058";
        internal const string StrengthOfEarth = "CS2_058e";

        // TITANS: WildTitanBatch owns the abilities and recipes; these ids let TitanRules stay card-agnostic.
        internal const string AmanThul = "TTN_429";
        internal const string AmanThulStrike = "TTN_429t2";
        internal const string AmanThulVision = "TTN_429t3";
        internal const string Eonar = "TTN_903";
        internal const string EonarGrowth = "TTN_903t";
        internal const string EonarHarvest = "TTN_903t2";
        internal const string EonarFlourish = "TTN_903t3";
        // Remaining TITANS Titans: WildTitanAbilitiesBatch owns the ability scripts and recipes.
        internal const string Khazgoroth = "TTN_415";
        internal const string KhazgorothTitanforge = "TTN_415t";
        internal const string KhazgorothTempering = "TTN_415t2";
        internal const string KhazgorothHeart = "TTN_415t3";
        internal const string Norgannon = "TTN_075";
        internal const string NorgannonPower = "TTN_075t";
        internal const string NorgannonKnowledge = "TTN_075t2";
        internal const string NorgannonPotential = "TTN_075t3";
        internal const string Golganneth = "TTN_800";
        internal const string GolgannethOceans = "TTN_800t";
        internal const string GolgannethSkies = "TTN_800t2";
        internal const string GolgannethWrath = "TTN_800t3";
        internal const string Aggramar = "TTN_092";
        internal const string AggramarOrder = "TTN_092t1";
        internal const string AggramarPresence = "TTN_092t2";
        internal const string AggramarSlash = "TTN_092t3";
        internal const string Voltron = "TTN_721";
        internal const string VoltronCannons = "TTN_721t";
        internal const string VoltronPower = "TTN_721t1";
        internal const string VoltronDefenses = "TTN_721t2";
        internal const string Sargeras = "TTN_960";
        internal const string SargerasVoid = "TTN_960t2";
        internal const string SargerasInferno = "TTN_960t3";
        internal const string SargerasLegion = "TTN_960t4";
        internal const string Amitus = "TTN_858";
        internal const string AmitusReinforced = "TTN_858t1";
        internal const string AmitusEmpowered = "TTN_858t2";
        internal const string AmitusPacified = "TTN_858t3";
        internal const string Primus = "TTN_737";
        internal const string PrimusBlood = "TTN_737t";
        internal const string PrimusUnholy = "TTN_737t1";
        internal const string PrimusFrost = "TTN_737t3";
        internal const string Argus = "TTN_862";
        internal const string ArgusCarving = "TTN_862t1";
        internal const string ArgusForce = "TTN_862t2";
        internal const string ArgusArmy = "TTN_862t3";
        internal const string Yogg = "YOG_516";
        internal const string YoggReign = "YOG_516t";
        internal const string YoggInsanity = "YOG_516t2";
        internal const string YoggSwarm = "YOG_516t3";
        // TTN_718 Starlight Whelp reads the post-mulligan starting hand recorded by TurnQueueRules.
        internal const string StarlightWhelp = "TTN_718";
        // YOG_300 Shadowtouched Kvaldir's one-shot healing-to-damage grant read (and consumed) by HealingRules.Heal.
        internal const string ShadowtouchedKvaldirEnchant = "YOG_300e";
        // SPACE package pending discounts read from CostRules.Memory (SC_751/SC_759/GDB_121).
        internal const string ProtossNextMinionDiscountEnchant = "SC_751e";
        internal const string ProtossNextSpellDiscountEnchant = "SC_759e";
        internal const string DemonOutOfDeckDiscountEnchant = "GDB_121e";
        // BATTLE round-15 hero-power bonuses (ETC_382 Free Spirit / ETC_385 Groovy Cat); accumulated on the controller
        // by WildBattleBatch and read by BasicHeroPowerRules.ApplyDeclaredPowerBonuses.
        internal const GameTag HeroPowerArmorBonusTag = (GameTag)35915;
        internal const GameTag HeroPowerAttackBonusTag = (GameTag)35916;
        // Capsule Unboxing grant actors (CAP_*e) and GDB_136e read by Actions/FollowRules.IsGrantCard.
        internal const string CapsuleGrant002e = "CAP_002e";
        internal const string CapsuleGrant101e = "CAP_101e";
        internal const string CapsuleGrant402e = "CAP_402e";
        internal const string CapsuleGrant802e1 = "CAP_802e1";
        internal const string Gdb136e = "GDB_136e";
        // GDB_131 Velen, Leader of the Exiled (VelenRules replay exclusion; Actions/VelenRules.cs).
        internal const string VelenExiledId = "GDB_131";
        // GDB_854 Uluu, the Everdrifter (UluuRules hand choice/transform actor).
        internal const string UluuId = "GDB_854";
        // Bartender Bob event-choice tokens built in Loader/EventDefinitions.cs (EVENT set 1941, non-collectible).
        internal const string BobToken1 = "BG31_BOBt";
        internal const string BobToken2 = "BG31_BOBt2";
        internal const string BobToken3 = "BG31_BOBt3";
        internal const string BobToken4 = "BG31_BOBt4";
        // TITANS Plague package (TTN_450/454/455/459/736/850): three Casts-When-Drawn Plague spells, the Unholy Plague
        // token and Helya's two actors; read from Actions/PlagueRules and WildTitansBatchG.
        internal const string BloodPlagueId = "TTN_450t";
        internal const string UnholyPlagueId = "TTN_450t2";
        internal const string FrostPlagueId = "TTN_450t3";
        internal const string UndeadPeasantId = "RLK_070t";
        internal const string HelaId = "TTN_850";
        internal const string HelaUnendingId = "TTN_850e1";

        internal static SuspendableTask AmanThulAbilities => WildTitanBatch.AmanThulAbilities;
        internal static SuspendableTask EonarAbilities => WildTitanBatch.EonarAbilities;
        internal static SuspendableTask KhazgorothAbilities => WildTitanAbilitiesBatch.KhazgorothAbilities;
        internal static SuspendableTask NorgannonAbilities => WildTitanAbilitiesBatch.NorgannonAbilities;
        internal static SuspendableTask GolgannethAbilities => WildTitanAbilitiesBatch.GolgannethAbilities;
        internal static SuspendableTask AggramarAbilities => WildTitanAbilitiesBatch.AggramarAbilities;
        internal static SuspendableTask VoltronAbilities => WildTitanAbilitiesBatch.VoltronAbilities;
        internal static SuspendableTask SargerasAbilities => WildTitanAbilitiesBatch.SargerasAbilities;
        internal static SuspendableTask AmitusAbilities => WildTitanAbilitiesBatch.AmitusAbilities;
        internal static SuspendableTask PrimusAbilities => WildTitanAbilitiesBatch.PrimusAbilities;
        internal static SuspendableTask ArgusAbilities => WildTitanAbilitiesBatch.ArgusAbilities;
        internal static SuspendableTask YoggAbilities => WildTitanAbilitiesBatch.YoggAbilities;

        // SPACE Starship tokens owned by WildStarshipPaladin; these ids let StarshipRules stay card-agnostic.
        internal const string StarshipBattlecruiser = "SC_999t";   // Paladin, Shaman, Warrior
        internal const string StarshipNeutral = "GDB_100t2";       // Mage, Priest (The Exile's Hope)
        internal const string StarshipDeathKnight = "GDB_100t4";   // The Spirits' Passage
        internal const string StarshipDemonHunter = "GDB_100t5";   // The Legion's Bane
        internal const string StarshipDruid = "GDB_100t6";         // The Celestial Archive
        internal const string StarshipHunter = "GDB_100t7";        // The Astral Compass
        internal const string StarshipRogue = "GDB_100t8";         // The Scavenger's Will
        internal const string StarshipWarlock = "GDB_100t9";       // The Nether's Eye

        // WILD_WEST Fractured split actors owned by WildWestBatch; CostRules reads WW_422e's script cost cut like TIME_030e1.
        internal const string FracturedCostEnchant = "WW_422e";
    }
}
