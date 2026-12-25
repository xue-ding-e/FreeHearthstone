using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    // Collectible additions since the initial expansion facts. Numeric public card facts
    // for 258741, without client data, localized strings or historical booster changes.
    internal static class EventDefinitions
    {
        internal static IEnumerable<Card> Load()
        {
            yield return Create(129818,"BE_EVENT_103",CardClass.WARLOCK,CardType.MINION,2,2,2,demon:true);
            yield return Create(130664,"BE_EVENT_103e",CardClass.NEUTRAL,CardType.ENCHANTMENT);
            yield return Create(132666,"BE_EVENT_104",CardClass.PALADIN,CardType.MINION,3,2,4);
            yield return Create(132665,"BE_EVENT_105",CardClass.MAGE,CardType.MINION,6,6,6);
            yield return Create(132663,"BE_EVENT_106",CardClass.DRUID,CardType.SPELL,4,school:1);
            yield return Create(132533,"BE_EVENT_107",CardClass.WARRIOR,CardType.MINION,3,3,3);
            yield return Create(132536,"BE_EVENT_108",CardClass.ROGUE,CardType.SPELL,4,school:6);
            yield return Create(134972,"BE_EVENT_108e",CardClass.ROGUE,CardType.ENCHANTMENT);
        }

        private static Card Create(int dbf,string id,CardClass cls,CardType type,int cost=0,
            int attack=0,int health=0,int school=0,bool demon=false)
        {
            var tags = new List<Tag> { new Tag(GameTag.CARDNAME,id) };
            void Add(GameTag tag,int value) => tags.Add(new Tag(tag,(TagValue)value));
            Add(GameTag.CARD_SET,1941);
            Add(GameTag.CLASS,(int)cls);
            Add(GameTag.CARDTYPE,(int)type);
            if (type != CardType.ENCHANTMENT)
            {
                Add(GameTag.COLLECTIBLE,1);
                Add(GameTag.RARITY,(int)Rarity.EPIC);
                Add(GameTag.COST,cost);
            }
            if (type == CardType.MINION)
            {
                Add(GameTag.ATK,attack);
                Add(GameTag.HEALTH,health);
                Add(GameTag.BATTLECRY,1);
            }
            if (school!=0) Add(GameTag.SPELL_SCHOOL,school);
            if (demon) Add(GameTag.CARDRACE,(int)Race.DEMON);
            return CardLoader.Build(new CardFacts.Entity {Id=id, AssetId=dbf, Tags=tags.ToArray()},overlay:true);
        }
    }
}
