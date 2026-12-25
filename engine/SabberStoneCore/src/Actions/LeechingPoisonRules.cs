using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// FreeHearthstone's default is attached to the physical weapon. The selectable
    /// turn-only variant uses the original timed enchantment. Both share the real
    /// spell and attachment identities, legal targets, cost and history.
    /// </summary>
    public static class LeechingPoisonRules
    {
        public const bool DefaultLasting = true;
        public const string SpellId = "ICC_221";
        public const string EnchantmentId = "ICC_221e";
        public const string ReprintId = "CORE_ICC_221";
        public const int SpellDbf = 42665;
        public const int EnchantmentDbf = 42664;
        public const int ReprintDbf = 95721;

        public static bool IsSpell(string id) => id == SpellId || id == ReprintId;
        public static bool IsAffected(string id) => IsSpell(id) || id == EnchantmentId;

        internal static bool StaysOnWeapon(Game game, Card effect, IEntity target) =>
            game.LastingLeechingPoison && target is Weapon &&
            effect.AssetId == EnchantmentDbf && effect.Id == EnchantmentId;

        // Use just the localized text of the historical definitions. Never exchange
        // the card in a deck for a Tavern Brawl object or borrow that object's mana cost.
        public static string TextSource(string id, bool lasting)
        {
            if (IsSpell(id)) return lasting ? "FB_Champs_ICC_221" : SpellId;
            if (id == EnchantmentId) return lasting ? "FB_Champs_ICC_221e" : EnchantmentId;
            return null;
        }

        // Pinned 258741 zhCN entries 55784 / 55783 and 42665 / 42664. The
        // release verifier compares these strings with the public source by DBF+ID.
        public static string ChineseText(string id, bool lasting)
        {
            if (IsSpell(id)) return lasting ? "使你的武器获得<b>吸血</b>。" : "在本回合中，你的武器获得\n<b>吸血</b>。";
            if (id == EnchantmentId) return lasting ? "拥有<b>吸血</b>。" : "在本回合中拥有<b>吸血</b>。";
            return null;
        }
        public static string PlainText(string id, bool lasting) =>
            ChineseText(id, lasting)?.Replace("<b>", "").Replace("</b>", "").Replace("\n", "");

    }
}
