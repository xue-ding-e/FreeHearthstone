using System.Collections.Generic;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    // Legacy-set tokens missing from the pinned facts file, needed by WON_091 Totally Totems.
    // Numeric public card facts only (no localized strings or client data): CS2_058 Strength Totem
    // (dbfId 62320, Shaman Legacy 1-Cost 0/2 Totem, "At the end of your turn, give another friendly
    // minion +1 Attack.") and its CS2_058e "Strength of Earth" (+1 Attack) enchantment (dbfId 62321).
    internal static class LegacyTokenDefinitions
    {
        internal static IEnumerable<Card> Load()
        {
            yield return Create(62320, WildCardIds.StrengthTotem, CardClass.SHAMAN, CardType.MINION, 1, 0, 2,
                "Strength Totem", "At the end of your turn, give another friendly minion +1 Attack.", Race.TOTEM);
            yield return Create(62321, WildCardIds.StrengthOfEarth, CardClass.SHAMAN, CardType.ENCHANTMENT, 0, 0, 0,
                "Strength of Earth", "+1 Attack.");
        }

        private static Card Create(int dbf, string id, CardClass cls, CardType type, int cost, int attack,
            int health, string name, string text, Race race = Race.INVALID)
        {
            var tags = new List<Tag>
            {
                new Tag(GameTag.CARDNAME, name),
                new Tag(GameTag.CARDTEXT, text),
                new Tag(GameTag.CARD_SET, 1635), // LEGACY
                new Tag(GameTag.CLASS, (int)cls),
                new Tag(GameTag.CARDTYPE, (int)type),
            };
            void Add(GameTag tag, int value) => tags.Add(new Tag(tag, (TagValue)value));
            if (type != CardType.ENCHANTMENT)
            {
                Add(GameTag.RARITY, (int)Rarity.FREE);
                Add(GameTag.COST, cost);
            }
            if (type == CardType.MINION)
            {
                Add(GameTag.ATK, attack);
                Add(GameTag.HEALTH, health);
                Add(GameTag.TRIGGER_VISUAL, 1);
            }
            if (race != Race.INVALID) Add(GameTag.CARDRACE, (int)race);
            return CardLoader.Build(new CardFacts.Entity { Id = id, AssetId = dbf, Tags = tags.ToArray() }, overlay: true);
        }
    }
}
