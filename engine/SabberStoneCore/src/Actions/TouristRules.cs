using System;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Actions
{
    /// <summary>The main-deck rule a Tourist list breaks, if any.</summary>
    public enum MainDeckViolation
    {
        None = 0,
        WrongClass = 1,
        TooManyTourists = 2
    }

    /// <summary>
    /// Tourist (Perils in Paradise, set 1905): "Your deck may include {class} cards from Perils in Paradise."
    /// Only the main deck counts: it may contain at most one Tourist, and only a Tourist the hero's own class may
    /// play opens its named class. The allowance covers non-Neutral class cards of that class printed in Perils in
    /// Paradise; cards of the other class from any other set and a second Tourist stay illegal. A Tourist is a
    /// deckbuilding effect only: in a match it is an ordinary minion. A Tourist granting Death Knight also subjects
    /// the deck to the three-rune limit (see <see cref="RuneRules.IsLegalForDeck"/>).
    /// </summary>
    public static class TouristRules
    {
        public const int TouristTag = 3228;
        public const int PerilsInParadise = 1905;

        public static bool IsTourist(Card card) => card != null && card[(GameTag)TouristTag] != 0;

        /// <summary>The extra class a Tourist names, or null when the card is not a Tourist or names no playable class.</summary>
        public static CardClass? GrantedClass(Card card)
        {
            if (card == null) return null;
            int value = card[(GameTag)TouristTag];
            if (value <= 0) return null;
            switch ((CardClass)value)
            {
                case CardClass.DEATHKNIGHT:
                case CardClass.DRUID:
                case CardClass.HUNTER:
                case CardClass.MAGE:
                case CardClass.PALADIN:
                case CardClass.PRIEST:
                case CardClass.ROGUE:
                case CardClass.SHAMAN:
                case CardClass.WARLOCK:
                case CardClass.WARRIOR:
                case CardClass.DEMONHUNTER:
                    return (CardClass)value;
                default:
                    return null;
            }
        }

        /// <summary>True when the card is a class card of <paramref name="grantedClass"/> printed in Perils in Paradise.
        /// Neutral cards are already legal everywhere and never need the Tourist allowance.</summary>
        public static bool IsGrantedClassCard(Card card, CardClass grantedClass) =>
            card != null && (int)card.Set == PerilsInParadise && CardClassRules.IsClassCard(card, grantedClass);

        /// <summary>
        /// The extra class the main deck's single Tourist opens for <paramref name="heroClass"/>, or null when the
        /// deck holds no Tourist, more than one, or only Tourists the hero's base class may not play.
        /// </summary>
        public static CardClass? GrantedClass(IReadOnlyCollection<Card> mainDeck, CardClass heroClass)
        {
            if (mainDeck == null) return null;
            Card tourist = null;
            int count = 0;
            foreach (Card card in mainDeck)
            {
                if (!IsTourist(card)) continue;
                count++;
                if (tourist == null && CardClassRules.IsAllowedInDeck(card, heroClass)) tourist = card;
            }
            return count == 1 && tourist != null ? GrantedClass(tourist) : null;
        }

        /// <summary>Class legality of one card in the context of a whole main deck.</summary>
        public static bool IsAllowedInDeck(Card card, CardClass heroClass, IReadOnlyCollection<Card> mainDeck)
        {
            if (CardClassRules.IsAllowedInDeck(card, heroClass)) return true;
            if (card == null || mainDeck == null) return false;
            CardClass? granted = GrantedClassForValidation(mainDeck, heroClass);
            return granted.HasValue && IsGrantedClassCard(card, granted.Value);
        }

        /// <summary>
        /// Validates the main deck's class and Tourist composition. Class membership is checked before the
        /// one-Tourist limit: a cross-class list with no legal Tourist anchor is a wrong-class deck, not a
        /// Tourist-limit deck. Returns <see cref="MainDeckViolation.None"/> for a legal list.
        /// </summary>
        public static MainDeckViolation ValidateMainDeck(IEnumerable<Card> mainDeck, CardClass heroClass)
        {
            if (mainDeck == null) throw new ArgumentNullException(nameof(mainDeck));
            var cards = mainDeck as IReadOnlyCollection<Card> ?? new List<Card>(mainDeck);
            CardClass? granted = GrantedClassForValidation(cards, heroClass);
            bool wrongClass = false;
            int tourists = 0;
            foreach (Card card in cards)
            {
                if (card == null) { wrongClass = true; continue; }
                if (IsTourist(card)) tourists++;
                if (CardClassRules.IsAllowedInDeck(card, heroClass)) continue;
                if (granted.HasValue && IsGrantedClassCard(card, granted.Value)) continue;
                wrongClass = true;
            }
            if (wrongClass) return MainDeckViolation.WrongClass;
            if (tourists > 1) return MainDeckViolation.TooManyTourists;
            return MainDeckViolation.None;
        }

        // First Tourist the hero may play under the base class rule, even when several Tourists are present.
        // Keeping that anchor for the class pass lets a two-Tourist list report the Tourist limit instead of
        // mislabelling its granted Perils in Paradise cards as wrong class.
        private static CardClass? GrantedClassForValidation(IReadOnlyCollection<Card> mainDeck, CardClass heroClass)
        {
            foreach (Card card in mainDeck)
                if (IsTourist(card) && CardClassRules.IsAllowedInDeck(card, heroClass))
                    return GrantedClass(card);
            return null;
        }
    }
}
