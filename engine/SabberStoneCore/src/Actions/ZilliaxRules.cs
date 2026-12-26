using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 奇利亚斯豪华版3000型 (TOY_330, Zilliax Deluxe 3000): build-a-deck Modules and the combined card that represents
    /// the configured main-deck minion in every zone.
    ///
    /// The sideboard holds exactly two distinct Modules (tag 3377) and one cosmetic Art Piece (tag 3376, t5..t12).
    /// At game setup <see cref="ComposeDeckCard"/> builds a fresh immutable card definition per configuration:
    ///   Cost = first.Cost + second.Cost, Attack = first.ATK + second.ATK, Health = first.Health + second.Health;
    ///   the two Modules' printed keywords, Battlecry, Deathrattle, triggers and auras are combined;
    ///   MODULAR_ENTITY_PART_1/2 carry the two Module dbfIds (the retail Zilliax SHOW/FULL tags that freeze parts),
    ///   so the pinned client builds the combined Zilliax presentation from the same parts.
    /// The combined definition is the deck entity's Card from creation, so opening draws, mulligans, copies to
    /// hand/deck/board, bounces, resurrections and the Recursive Module's shuffle-back all keep the same Modules and
    /// combined stats. Silence works like any printed minion: keywords/aura/triggers/Deathrattle are silenced while
    /// printed combined stats and cost remain; leaving play restores a fresh combined card.
    /// </summary>
    public static class ZilliaxRules
    {
        public const string Id = WildCardIds.Zilliax;
        public const string ModuleTag = "3377", ArtTag = "3376";
        public const int ModuleTagValue = 3377, ArtTagValue = 3376;

        private static readonly GameTag[] KeywordTags =
        {
            GameTag.TAUNT, GameTag.CHARGE, GameTag.RUSH, GameTag.STEALTH, GameTag.DIVINE_SHIELD, GameTag.WINDFURY,
            GameTag.MEGA_WINDFURY, GameTag.LIFESTEAL, GameTag.POISONOUS, GameTag.REBORN,
            GameTag.CANT_BE_TARGETED_BY_SPELLS, GameTag.CANT_BE_TARGETED_BY_HERO_POWERS, BonusEffects.Elusive,
            GameTag.SPELLPOWER
        };
        private static readonly GameTag[] PowerTags =
        {
            GameTag.BATTLECRY, GameTag.DEATHRATTLE, GameTag.AURA, GameTag.TRIGGER_VISUAL
        };

        /// <summary>A noncollectible Module token (tag 3377=1).</summary>
        public static bool IsModule(Card card) => card != null && card[(GameTag)ModuleTagValue] != 0 && card[(GameTag)ArtTagValue] == 0;
        /// <summary>A noncollectible cosmetic Art Piece token (tag 3376=1).</summary>
        public static bool IsArt(Card card) => card != null && card[(GameTag)ArtTagValue] != 0 && card[(GameTag)ModuleTagValue] == 0;
        public static bool IsComponent(Card card) => IsModule(card) || IsArt(card);

        /// <summary>True for an assembled Zilliax definition (not the printed 0/0 main card or a bare module).</summary>
        public static bool IsComposed(Card card) => card != null && card.Id == Id
            && card[GameTag.MODULAR_ENTITY_PART_1] != 0 && card[GameTag.MODULAR_ENTITY_PART_2] != 0;

        /// <summary>
        /// Structural sideboard check for TOY_330: at most three picks, each an eligible Module or Art Piece, at most two
        /// distinct Modules and at most one Art Piece. Completeness (exactly two Modules + one Art) is enforced by the
        /// caller (the complete-deck check or <see cref="CompleteSelection"/>).
        /// </summary>
        internal static bool ValidSelection(string[] slots, FormatType format, out Card first, out Card second, out Card art)
        {
            first = second = art = null;
            if (slots == null || slots.Length > 3) return false;
            foreach (string id in slots)
            {
                if (id == null || !Cards.TryFromId(id, out Card card) || !DeckbuildingRules.Eligible(Id, card, format)) return false;
                if (IsModule(card))
                {
                    if (first == null) first = card;
                    else if (second == null)
                    {
                        if (first.IsSameCardAs(card)) return false;
                        second = card;
                    }
                    else return false;
                }
                else if (IsArt(card))
                {
                    if (art != null) return false;
                    art = card;
                }
                else return false;
            }
            return true;
        }

        /// <summary>Exactly two distinct Modules plus one Art Piece, all eligible in the active Wild construction pool.</summary>
        public static bool CompleteSelection(IEnumerable<string> slots)
        {
            string[] ids = slots?.ToArray();
            return ids != null && ids.Length == 3 && ValidSelection(ids, FormatType.FT_WILD, out Card first, out Card second, out Card art)
                && first != null && second != null && art != null;
        }

        /// <summary>
        /// The main-deck entity's definition: for a configured TOY_330, the combined card; otherwise the input card.
        /// Invalid or incomplete selections leave the printed 0/0 card so DeckbuildingRules.Bind reports the official
        /// sideboard error during game setup instead of this helper silently repairing the deck.
        /// </summary>
        public static Card ComposeDeckCard(Card card, IReadOnlyDictionary<string, string[]> sideboards)
        {
            if (card == null || card.Id != Id || IsComposed(card)) return card;
            if (sideboards == null || !sideboards.TryGetValue(Id, out string[] slots) || slots == null || slots.Length != 3) return card;
            if (!ValidSelection(slots, FormatType.FT_WILD, out Card first, out Card second, out Card art)
                || first == null || second == null || art == null) return card;
            return Compose(card, first, second);
        }

        /// <summary>Builds the immutable combined card definition for two validated Modules.</summary>
        public static Card Compose(Card main, Card first, Card second)
        {
            if (main == null || main.Id != Id) throw new ArgumentException("Zilliax composition requires the TOY_330 definition.");
            if (!IsModule(first) || !IsModule(second) || first.Id == second.Id)
                throw new ArgumentException("Zilliax composition requires two distinct Module definitions.");
            if (!first.Implemented || !second.Implemented)
                throw new ArgumentException("Zilliax Modules must be installed.");

            var tags = new Dictionary<GameTag, int>(main.Tags)
            {
                [GameTag.COST] = checked(first.Cost + second.Cost),
                [GameTag.ATK] = checked(first.ATK + second.ATK),
                [GameTag.HEALTH] = checked(first.Health + second.Health),
                [GameTag.MODULAR_ENTITY_PART_1] = first.AssetId,
                [GameTag.MODULAR_ENTITY_PART_2] = second.AssetId
            };
            foreach (GameTag tag in KeywordTags)
            {
                int value = tag == GameTag.SPELLPOWER ? first[tag] + second[tag] : Math.Max(first[tag], second[tag]);
                if (value != 0) tags[tag] = value; else tags.Remove(tag);
            }
            foreach (GameTag tag in PowerTags)
            {
                int value = Math.Max(first[tag], second[tag]);
                if (value != 0) tags[tag] = value; else tags.Remove(tag);
            }

            Tag[] raw = tags.Select(pair => new Tag(pair.Key, pair.Value)).Concat(new[]
            {
                new Tag(GameTag.CARDNAME, main.Name),
                new Tag(GameTag.CARDTEXT, first.Text + "\n" + second.Text)
            }).ToArray();
            var result = new Card(main.Id, main.AssetId, raw, new Dictionary<PlayReq, int>(), main.Entourage.ToArray(),
                main.RefTags.Select(pair => new Tag(pair.Key, pair.Value)).ToArray(), preserveText: true)
            {
                Implemented = true,
                ExcludeFromLegacyRandomPools = true,
                Power = ComposePower(first, second)
            };
            // The ctor parses printed keywords from tags; make sure the two Modules' effects agree with the composed Power.
            if ((result.Power?.DeathrattleTask != null && !result.Deathrattle)
                || (result.Power?.PowerTask != null && result[GameTag.BATTLECRY] == 0)
                || result.ATK != first.ATK + second.ATK || result.Health != first.Health + second.Health
                || result.Cost != first.Cost + second.Cost)
                throw new InvalidOperationException("Inconsistent Zilliax composition for " + first.Id + "+" + second.Id);
            return result;
        }

        private static Power ComposePower(Card first, Card second)
        {
            Power a = first.Power ?? new Power();
            Power b = second.Power ?? new Power();
            Trigger[] triggers = new[] { a.Trigger, b.Trigger }.Where(t => t != null).ToArray();
            IAura[] auras = new[] { a.Aura, b.Aura }.Where(x => x != null).ToArray();
            return new Power
            {
                PowerTask = Combine(a.PowerTask, b.PowerTask),
                DeathrattleTask = Combine(a.DeathrattleTask, b.DeathrattleTask),
                Trigger = triggers.Length == 0 ? null : triggers.Length == 1 ? triggers[0] : new MultiTrigger(triggers),
                Aura = auras.Length == 0 ? null : auras.Length == 1 ? auras[0] : new MultiAura(auras)
            };
        }

        private static ISimpleTask Combine(ISimpleTask first, ISimpleTask second)
            => first == null ? second : second == null ? first : StateTaskList.Chain(first, second);
    }
}
