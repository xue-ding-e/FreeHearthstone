using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>Submitted selections become controller payloads before any game action.</summary>
    public static class DeckbuildingRules
    {
        public const string Beatrix = "JAIL_397", Underbelly = "JAIL_831", Etc = "ETC_080", Zilliax = "TOY_330";
        public static bool HasSideboard(string source) => source == Beatrix || source == Underbelly || source == Etc || source == Zilliax;
        public static int SlotCount(string source) => source == Beatrix ? 1 : source == Underbelly || source == Etc || source == Zilliax ? 3 : 0;
        public static bool Eligible(string source, Card card, FormatType format) => Eligible(source, card, format, null);
        public static bool Eligible(string source, Card card, FormatType format, CardClass? deckClass)
        {
            // Zilliax Deluxe 3000: the sideboard is the build-a-deck choice of two Modules (tag 3377) and one cosmetic
            // Art Piece (tag 3376). Both are noncollectible Whizbang's Workshop tokens; nothing collectible is eligible.
            // The owner is Wild-only in the installed 37.2 meta, so its selections follow the same format gate.
            if (source == Zilliax)
                return format == FormatType.FT_WILD && card != null && !card.Collectible && card.Implemented
                    && card.Type == CardType.MINION && ZilliaxRules.IsComponent(card);
            if (card == null || !card.Collectible || !card.Implemented || card[GameTag.DECK_RULE_MOD_DECK_SIZE] == 1)
                return false;
            if (format != FormatType.FT_WILD && (format != FormatType.FT_STANDARD || !StandardSets.CollectibleIds.Contains(card.Id))) return false;
            // E.T.C.'s band takes any collectible deck card (minion, spell, weapon, location or hero), never a token,
            // enchantment or hero skin. Class legality follows the deck's own class when the caller knows it.
            if (source == Etc)
                return WildCatalog.IsPrinting(card)
                    && (deckClass == null || CardClassRules.IsAllowedInDeck(card, deckClass.Value));
            if (card.Type != CardType.MINION) return false;
            if (source == Beatrix) return card.Cost == 2 && CardClassRules.IsAllowedInDeck(card, CardClass.PALADIN);
            int mask = card[GameTag.MULTIPLE_CLASSES];
            return source == Underbelly && (card.Races.Contains(Race.BEAST) || card.Races.Contains(Race.ALL))
                && card.Class != CardClass.HUNTER && card.Class != CardClass.NEUTRAL && card.Class != CardClass.INVALID
                && card.MultiClassGroup == 0 && (mask == 0 || (mask & (mask - 1)) == 0);
        }
        public static void Validate(IEnumerable<string> main, IReadOnlyDictionary<string, string[]> sideboards,
            FormatType format, bool complete = true, bool drafted = false, CardClass? deckClass = null)
        {
            var ids = main.ToArray();
            if (format == FormatType.FT_CLASSIC)
            {
                if (ids.Length > 30 || (complete && ids.Length != 30))
                    throw new InvalidOperationException("Classic decks require 30 main-deck cards.");
                if (sideboards != null && sideboards.Count != 0)
                    throw new InvalidOperationException("Classic decks cannot have sideboards.");
                foreach (var copies in ids.GroupBy(id => id, StringComparer.Ordinal))
                {
                    if (copies.Key == null || !copies.Key.StartsWith("VAN_", StringComparison.Ordinal))
                        throw new InvalidOperationException("Invalid Classic card: " + copies.Key);
                    var card = Cards.FromId(copies.Key);
                    if (!Cards.IsFormatLegal(card, format) || (!drafted && copies.Count() > card.MaxAllowedInDeck))
                        throw new InvalidOperationException("Invalid Classic deck entry: " + copies.Key);
                }
                return;
            }
            bool hasEtc = ids.Contains(Etc);
            Dictionary<int, int> mainCopies = null;
            if (hasEtc && sideboards != null && sideboards.ContainsKey(Etc))
                mainCopies = ids.Where(id => id != null && Cards.TryFromId(id, out _))
                    .GroupBy(id => Cards.FromId(id).Identity).ToDictionary(group => group.Key, group => group.Count());
            foreach (var row in sideboards ?? new Dictionary<string, string[]>())
            {
                if (!IsValidSideboard(row.Key, row.Value, ids, format, deckClass))
                    throw new InvalidOperationException("Invalid deckbuilding sideboard.");
                if (row.Key == Etc)
                {
                    // The band's copies count together with the main deck's copies of the same card (reprints included):
                    // one for a Legendary, two otherwise.
                    foreach (var copies in row.Value.GroupBy(id => Cards.FromId(id).Identity))
                    {
                        int inMain = mainCopies != null && mainCopies.TryGetValue(copies.Key, out int count) ? count : 0;
                        if (inMain + copies.Count() > copies.Min(id => Cards.FromId(id).MaxAllowedInDeck))
                            throw new InvalidOperationException("Sideboard exceeds copy limit.");
                    }
                }
                else if (row.Value.GroupBy(id => id).Any(g => g.Count() > (Cards.FromId(g.Key).Rarity == Rarity.LEGENDARY ? 1 : 2)))
                    throw new InvalidOperationException("Sideboard exceeds copy limit.");
                if (row.Key == Beatrix && row.Value.Any(ids.Contains))
                    throw new InvalidOperationException("Beatrix selection cannot also appear in the main deck.");
            }
            if (complete)
                foreach (string source in ids.Where(HasSideboard).Distinct())
                    if (sideboards == null || !sideboards.TryGetValue(source, out var slots) || slots.Length != SlotCount(source))
                        throw new InvalidOperationException("Missing sideboard selections for " + source);
        }
        private static bool IsValidSideboard(string source, string[] slots, string[] main, FormatType format, CardClass? deckClass)
        {
            if (!HasSideboard(source) || !main.Contains(source) || slots == null || slots.Length > SlotCount(source)) return false;
            // Zilliax Deluxe 3000: at most two distinct Modules and at most one Art Piece. Complete decks additionally
            // need exactly three slots (SlotCount / the missing-selection check), which forces two Modules + one Art.
            if (source == Zilliax)
                return ZilliaxRules.ValidSelection(slots, format, out _, out _, out _);
            foreach (string id in slots)
                if (id == null || !Cards.TryFromId(id, out var card) || !Eligible(source, card, format, deckClass)) return false;
            return true;
        }
        internal static void Bind(Controller owner, IReadOnlyDictionary<string, string[]> sideboards, FormatType format, bool drafted)
        {
            Validate(owner.DeckCards.Select(c => c.Id), sideboards, format, drafted: drafted, deckClass: owner.BaseClass);
            if (format == FormatType.FT_CLASSIC &&
                (!Cards.HeroClasses.Contains(owner.BaseClass) ||
                 owner.DeckCards.Any(card => !CardClassRules.IsAllowedInDeck(card, owner.BaseClass))))
                throw new InvalidOperationException("Invalid class for Classic deck.");
            if (sideboards == null) return;
            foreach (var row in sideboards.OrderBy(row => row.Key, StringComparer.Ordinal))
                foreach (string id in row.Value)
                    PayloadRules.StoreCard(owner, Cards.FromId(row.Key).AssetId, Cards.FromId(id), 0);
        }
        public static IPlayable[] Remaining(Controller owner, string source) => PayloadRules.Entries(owner, Cards.FromId(source).AssetId);
        internal static void Prepare(Game game)
        {
            foreach (var owner in new[] { game.Player1, game.Player2 })
            {
                var selected = Remaining(owner, Beatrix).SingleOrDefault();
                if (selected == null || selected[PayloadRules.Value] != 0) continue;
                selected[PayloadRules.Value] = 1;
                var creator = owner.DeckZone.First(p => p.Card.Id == Beatrix);
                for (int i = 0; i < 10; i++)
                    Entity.FromCard(owner, selected.Card, new EntityData {
                        [GameTag.CREATOR] = creator.Id, [GameTag.DISPLAYED_CREATOR] = creator.Id
                    }, owner.DeckZone);
            }
        }
        public static void Receive(Controller owner, IPlayable offer)
            => ReceiveFromBand(owner, Underbelly, offer, 3);
        // E.T.C.'s chosen band card enters the hand at its printed cost; the controller's slot is spent either way.
        public static void ReceiveBand(Controller owner, IPlayable offer)
            => ReceiveFromBand(owner, Etc, offer, 0);
        private static void ReceiveFromBand(Controller owner, string source, IPlayable offer, int discount)
        {
            if (offer == null) return;
            var slot = Remaining(owner, source).FirstOrDefault(p => p.Card.IsSameCardAs(offer.Card));
            if (slot == null) return;
            PayloadRules.Remove(slot);
            var result = Entity.FromCard(owner, offer.Card, new EntityData { [GameTag.ZONE] = (int)Zone.HAND,
                [GameTag.CREATOR] = offer[GameTag.CREATOR], [GameTag.DISPLAYED_CREATOR] = offer[GameTag.DISPLAYED_CREATOR] });
            if (discount > 0)
            {
                // A fresh result retains its additive discount through normal hand-entry and overflow policy.
                SabberStoneCore.Enchants.Effects.ReduceCost(discount).ApplyTo(result);
                result[GameTag.ZONE] = (int)Zone.HAND;
            }
            if (!DrawReplacementRules.RetainOverdraw(owner, result)) Generic.AddHandPhase(owner, result);
        }
    }
}
