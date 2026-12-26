using System.Collections.Generic;

namespace SabberStoneCore.CardSets.Client
{
    /// <summary>
    /// Showdown in the Badlands Excavation Treasure pools (patch 37.2.0.258741). The card-id literals live here,
    /// under CardSets, so <see cref="Actions.ExcavateRules"/> in the shared Actions folder references the named
    /// tables without adding raw card-ID literals outside CardSets (CoreCouplingSourceCheck).
    /// </summary>
    internal static class ExcavatePools
    {
        internal static readonly string[] CommonPool =
        {
            "WW_001t", "WW_001t2", "WW_001t3", "WW_001t4", "WW_001t18", "DEEP_999t1"
        };

        internal static readonly string[] RarePool =
        {
            "WW_001t5", "WW_001t7", "WW_001t8", "WW_001t9", "WW_001t16", "DEEP_999t2"
        };

        internal static readonly string[] EpicPool =
        {
            "WW_001t11", "WW_001t12", "WW_001t13", "WW_001t14", "WW_001t17", "DEEP_999t3"
        };

        // The fourth Excavate gives the controller's class its unique Legendary treasure (patch 28.4 added the
        // Paladin and Shaman ones). The other classes have no Legendary treasure and reset after the Epic.
        internal static readonly IReadOnlyDictionary<Enums.CardClass, string> LegendaryPool =
            new Dictionary<Enums.CardClass, string>
            {
                { Enums.CardClass.DEATHKNIGHT, "WW_001t26" }, // The Azerite Rat
                { Enums.CardClass.MAGE, "WW_001t24" },        // The Azerite Hawk
                { Enums.CardClass.PALADIN, "DEEP_999t4" },    // The Azerite Dragon
                { Enums.CardClass.ROGUE, "WW_001t23" },       // The Azerite Scorpion
                { Enums.CardClass.SHAMAN, "DEEP_999t5" },     // The Azerite Murloc
                { Enums.CardClass.WARLOCK, "WW_001t25" },     // The Azerite Snake
                { Enums.CardClass.WARRIOR, "WW_001t27" },     // The Azerite Ox
            };
    }
}
