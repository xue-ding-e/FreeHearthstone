using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    // Evaluate against the equipped physical weapon. A retained enchantment in a hand,
    // graveyard or deck must never listen from there. A copied weapon counts its own
    // attachments, even when the original enchantment actor no longer exists.
    internal static class WeaponAttachmentRules
    {
        private static readonly HashSet<int> DrawAfterHeroAttack=new HashSet<int>();
        private static readonly HashSet<int> Protection=new HashSet<int>();
        internal static void DeclareDraw(int dbf)=>DrawAfterHeroAttack.Add(dbf);
        internal static void DeclareProtection(int dbf)=>Protection.Add(dbf);
        internal static bool Protected(Weapon weapon)=>
            weapon?.AppliedEnchantments?.Any(e=>Protection.Contains(e.Card.AssetId))==true;
        internal static int Draws(Weapon weapon)=>
            weapon?.AppliedEnchantments?.Count(e=>DrawAfterHeroAttack.Contains(e.Card.AssetId))??0;
    }
}
